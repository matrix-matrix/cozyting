package com.cozyting.app.link

import android.app.*
import android.content.*
import android.media.session.MediaSessionManager
import android.os.*
import android.widget.Toast
import com.cozyting.app.*
import com.cozyting.app.cast.PrefsDiscoveredDeviceStore
import com.cozyting.app.cast.CastVolumeSession
import com.cozyting.app.cast.SessionNotice
import com.cozyting.app.cast.CastLevels
import com.cozyting.app.cast.VolumeKeyCastSession
import com.cozyting.app.cast.VolumeKeyServiceControl
import com.cozyting.app.capture.PrefsTargetAppStore
import com.cozyting.app.capture.CaptureScopeMode
import com.cozyting.app.ui.PrefsCastSettingsStore
import org.json.JSONArray
import org.json.JSONObject
import java.net.*
import java.io.*
import kotlin.concurrent.thread

internal fun packet(op:String,vararg fields:Pair<String,Any?>)=JSONObject().apply{
    put("op",op);fields.forEach{put(it.first,it.second)}
}
internal fun JSONObject.rooms():List<JSONObject>{
    val list=optJSONArray("rooms")?:return emptyList()
    return (0 until minOf(63,list.length())).mapNotNull {list.optJSONObject(it)}
}
internal fun Context.linkPrefs()=getSharedPreferences(LinkWire.PREF,Context.MODE_PRIVATE)

internal object DeskLink {
    @Volatile var service:DeskService?=null
    @Volatile var online=false
    @Volatile var host:LinkWire.Host?=null
    @Volatile var status="未连接"
    @Volatile var state=JSONObject()
    @Volatile var invitation=""
    @Volatile var relay=false
    @Volatile var suspended=false
    @Volatile var recovering=false
    @Volatile var mixSession=""
    @Volatile var receivedAt=0L
    @Volatile var requestAt=0L
    var mixGestureUntil=0L
    val pcLive get()=online && state.optBoolean("active")
    val canControl get()=online && state.optBoolean("control")
    val canMix get()=canControl && state.optBoolean("accept")
    val mode get()=state.optInt("mode",0)
    val main=Handler(Looper.getMainLooper())
    var castAction:((String)->Unit)?=null
    var afterRelease:(()->Unit)?=null
    fun paired(c:Context)=c.linkPrefs().contains("secret")
    fun open(c:Context){c.startActivity(Intent(c,DeskActivity::class.java))}
    fun start(c:Context,explicit:Boolean=false){
        if(service!=null || (!explicit && (!paired(c)||!c.linkPrefs().getBoolean("enabled",false))))return
        runCatching{c.startForegroundService(Intent(c,DeskService::class.java))}.onFailure{status="请在前台重新连接"}
    }
    fun send(msg:JSONObject)=service?.send(msg)==true
    fun setComputer(on: Boolean): Boolean {
        if (state.optBoolean("directRoutes")) return service?.routes?.setComputer(on) == true
        return if (on) send(packet("start")) else send(packet("output", "virtual" to false))
    }
    fun audio(buf:ByteArray,n:Int){
        if(online && relay && !suspended && state.optBoolean("receiving"))service?.audio(buf,n)
    }
    fun roomVolume(ip:String,level:Int)=send(packet("volume","id" to ip,"v" to level))
    fun clearAudio(){ service?.clearAudio() }
    fun invite(c:Context,text:String){
        invitation=text
        service?.refreshNotice()
        Toast.makeText(c,text,Toast.LENGTH_LONG).show()
    }
    fun roomTrim(c:Context,id:String)=c.linkPrefs().getInt("trim_$id",0)
    fun setTrim(c:Context,id:String,ms:Int){c.linkPrefs().edit().putInt("trim_$id",ms.coerceIn(-2950,4950)).apply()}
    fun sendJoin(){
        val c=service?:return
        val levels=PrefsCastSettingsStore(c)
        val entries=JSONArray()
        CastService.activeReceiverIps().forEach{entries.put(JSONObject().put("id",it).put("trim",roomTrim(c,it))
            .put("volume",levels.loadSpeakerVolumes()[it]?:levels.loadMasterVolume(35)))}
        requestAt=SystemClock.elapsedRealtime()
        send(packet("join","rooms" to entries,"master" to levels.loadMasterVolume(35)))
    }
    fun desktopStats():String {
        val s=state
        val a=JSONArray()
        if(online && s.optBoolean("active")) s.rooms().filter{it.optBoolean("on")}.forEach{
            a.put(JSONObject().put("ip",it.optString("id")).put("volume_now",it.optInt("volume"))
                .put("phase",it.optString("phase")).put("ui_state",it.optString("phase"))
                .put("display_latency_ms",it.optInt("estimate",s.optInt("delay")+it.optInt("trim"))))
        }
        return JSONObject().put("receivers",a).put("latency",JSONObject().put("playback_delay_ms",s.optInt("delay",400))).toString()
    }
    fun requestRelease(onReady:()->Unit){
        if(!canControl)return
        afterRelease=onReady
        send(packet("release"))
        main.postDelayed({if(afterRelease===onReady){afterRelease=null;status="电脑未确认交接，请检查连接"}},9000)
    }
    fun offerRoute(activity:Activity,choice:(Boolean)->Unit){
        if(!pcLive){choice(false);return}
        if(mode==1 && canMix){choice(true);return}
        val options=mutableListOf("只遥控电脑")
        if(canMix && mode!=2)options.add("加入混音并发送手机声音")
        if(canControl)options.add("手机独占接管")
        AlertDialog.Builder(activity).setTitle("电脑正在投送").setItems(options.toTypedArray()){_,i->
            when(options[i]){
                "只遥控电脑"->open(activity)
                "手机独占接管"->requestRelease {if(!activity.isFinishing && !activity.isDestroyed)choice(false)}
                else->choice(true)
            }
        }.setNegativeButton("取消",null).show()
    }
}

internal class DeskService:Service(){
    val routes = LinkedRoutes(this)
    private val main=Handler(Looper.getMainLooper())
    private val prefs by lazy{linkPrefs()}
    private val store by lazy {PrefsCastSettingsStore(this)}
    private val deviceStore by lazy{PrefsDiscoveredDeviceStore(this)}
    private val targetStore by lazy{PrefsTargetAppStore(this)}
    @Volatile private var live=true
    @Volatile private var socket:Socket?=null
    @Volatile private var queue:TransmitQueue?=null
    @Volatile private var pairing:Pair<LinkWire.Host,String>?=null
    private var peerSince=0L
    private var task:Thread?=null
    private var remoteKeys:CastVolumeSession?=null
    private var keysSession:VolumeKeyCastSession?=null
    private var unwatch:(()->Unit)?=null
    private fun usingRemoteKeys()=live && DeskLink.pcLive && DeskLink.canControl && !CastService.running.get() &&
        store.remoteKeys && prefs.getBoolean("keys",false)
    fun hasTemporaryKeys() = keysSession != null
    fun armRemoteKeys(){
        if(!usingRemoteKeys() || !store.volumeKeysOnDemand || keysSession!=null)return
        runCatching {
            val temp=VolumeKeyServiceControl.newSession(applicationContext)
            unwatch=VolumeKeyServiceControl.observe(applicationContext,temp)
            keysSession=temp
            temp.onStreaming(true)
        }
    }
    private fun releaseRemoteKeys(){
        remoteKeys?.release();remoteKeys=null
        runCatching { unwatch?.invoke() };unwatch=null
        runCatching { keysSession?.finish() };keysSession=null
    }
    private fun updateRemoteKeys(){
        if(!usingRemoteKeys()){releaseRemoteKeys();return}
        val output=remoteKeys?:CastVolumeSession(this,::usingRemoteKeys){current,wanted,levels->
            val safe=CastLevels.safe(current,levels.values,wanted,store.volumeGuardPolicy())
            if(DeskLink.roomVolume("",safe))safe else null
        }.also{remoteKeys=it}
        output.sync(JSONObject(DeskLink.desktopStats()),true,DeskLink.state.optInt("master",35))
    }
    override fun onBind(intent:Intent?)=null
    override fun onCreate(){
        super.onCreate()
        DeskLink.service=this
        SessionNotice.shared.startDesktop(this, android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE, desktopNotice())
        main.post(pulse)
        task=thread(name="cozy-desktop"){runLink()}
    }
    override fun onStartCommand(intent:Intent?,flags:Int,id:Int):Int{
        when(intent?.action){
            "disconnect"->disconnect(false)
            "toggle"->if(DeskLink.canControl) send(packet(if(DeskLink.pcLive)"stop" else "start"))
            "back"->DeskLink.castAction?.invoke("requestBack")
            "suspend"->DeskLink.castAction?.invoke("suspend")
            "resumeTransfer"->if(DeskLink.relay && DeskLink.suspended)DeskLink.castAction?.invoke("suspend")
        }
        return START_NOT_STICKY
    }
    private fun desktopNotice() = SessionNotice.Desktop(
        online = DeskLink.online,
        canControl = DeskLink.canControl,
        pcLive = DeskLink.pcLive,
        mixing = DeskLink.relay,
        suspended = DeskLink.suspended,
        recovering = DeskLink.recovering,
        invitation = DeskLink.invitation,
        connectionStatus = DeskLink.status,
        receiving = DeskLink.state.optBoolean("receiving"),
        mixAllowed = DeskLink.canMix && DeskLink.mode != 2,
        busy = DeskLink.state.optBoolean("busy"),
        pcReady = DeskLink.state.optBoolean("ready", true) || DeskLink.state.optBoolean("canRediscover"),
        routeStatus = routes.status(),
        roomNames = if (DeskLink.pcLive && DeskLink.canControl) DeskLink.state.rooms()
            .filter { it.optBoolean("on") && it.optString("phase") != "idle" }
            .sortedBy { it.optString("phase") != "streaming" }
            .map { it.optString("name").takeUnless { name -> name == it.optString("id") }.orEmpty() }
        else emptyList(),
    )
    fun refreshNotice(force: Boolean = false){
        if (!live) return
        if (Looper.myLooper() != Looper.getMainLooper()) {
            main.post { refreshNotice(force) }
            return
        }
        SessionNotice.shared.updateDesktop(this, desktopNotice(), force, CastService.running.get())
    }
    fun pair(host:LinkWire.Host,code:String){
        if(DeskLink.paired(this)||!code.matches(Regex("[0-9]{6}")))return
        pairing=host to code;DeskLink.status="正在验证电脑…"
    }
    fun disconnect(forget:Boolean){
        if(forget)send(packet("forget"))
        if(forget){prefs.edit().clear().apply();LinkWire.erase()}else prefs.edit().putBoolean("enabled",false).apply()
        DeskLink.invitation=""
        if(DeskLink.relay)DeskLink.castAction?.invoke("endRelay")
        main.postDelayed({stopSelf()},if(DeskLink.relay)2500 else 220)
    }
    fun send(msg:JSONObject):Boolean{
        val tx=queue?:return false
        if(tx.control(msg))return true
        runCatching{socket?.close()}; return false
    }
    fun audio(data:ByteArray,n:Int){queue?.push(data,n)}
    fun clearAudio(){queue?.clearAudio()}
    private fun runLink(){
        while(live){
            try{
                val saved=prefs.getString("fingerprint","").orEmpty()
                var connection:LinkWire.Host?=null
                var code:String?=null
                if(saved.isNotEmpty() && prefs.getString("address","").orEmpty().isNotBlank())
                    connection=LinkWire.Host(prefs.getString("address","")!!,saved)
                if(connection==null){
                    DatagramSocket(LinkWire.PORT).use{ d->
                        d.soTimeout=600
                        while(live && connection==null){
                            val req=pairing
                            if(req!=null){connection=req.first;code=req.second;pairing=null;break}
                            val p=DatagramPacket(ByteArray(128),128)
                            try { d.receive(p) } catch(e:SocketTimeoutException){continue}
                            val host=LinkWire.readBeacon(p.data.copyOf(p.length),p.address)?:continue
                            if(saved.isNotBlank() && host.fingerprint!=saved)continue
                            DeskLink.host=host
                            if(saved.isNotEmpty())connection=host
                            else if(!DeskLink.status.contains("失败"))DeskLink.status="发现电脑，请核对设备指纹"
                        }
                    }
                }
                val host=connection?:break
                if(!live)break
                LinkWire.connect(this,host).use{s->
                    socket=s
                    val input=DataInputStream(BufferedInputStream(s.inputStream))
                    val out=DataOutputStream(BufferedOutputStream(s.outputStream))
                    val hello=if(code!=null)packet("pair","code" to code,"name" to Build.MODEL.take(32))
                        else packet("hello","token" to LinkWire.recover(prefs.getString("secret","")!!))
                    LinkWire.write(out,hello.put("version",1).toString().toByteArray())
                    val welcome=LinkWire.read(input)
                    check(welcome.optString("op")=="ok")
                    if(!live)return@use
                    if(code!=null){
                        val secret=welcome.getString("token")
                        require(secret.length in 32..128)
                        check(prefs.edit().putString("fingerprint",host.fingerprint).putString("secret",LinkWire.protect(secret)).putBoolean("enabled",true).commit())
                    }
                    prefs.edit().putString("address",host.address).apply()
                    val tx=TransmitQueue()
                    queue=tx;DeskLink.host=host;DeskLink.online=true;DeskLink.status="已连接";peerSince=SystemClock.elapsedRealtime()
                    val writer=thread(name="cozy-audio-tx"){
                        runCatching{
                            while(live && queue===tx && !s.isClosed){
                                val p=tx.next()?:continue
                                if(!p.pcm || (DeskLink.relay && !DeskLink.suspended))LinkWire.write(out,p.bytes,p.pcm)
                            }
                        }
                        runCatching{s.close()}
                    }
                    try {
                        while(live && !s.isClosed){
                            val msg=LinkWire.read(input)
                            main.post {if(live && queue===tx) handle(msg)}
                        }
                    }finally{writer.interrupt()}
                }
            }catch(e:Exception){
                if(live){
                    if(!DeskLink.paired(this))DeskLink.status="配对失败，请核对地址、指纹和配对码"
                    else{
                        DeskLink.status="正在等待电脑重新连接"
                        prefs.edit().remove("address").apply()
                    }
                }
            }finally{
                socket=null;queue=null
                val was=DeskLink.online
                DeskLink.online=false;DeskLink.state=JSONObject()
                if(was)main.post{if(live)lost()}
            }
            if(live)runCatching{Thread.sleep(1100)}
        }
    }
    private fun lost(){
        routes.clear()
        DeskLink.afterRelease=null;DeskLink.invitation=""
        if(DeskLink.relay)DeskLink.castAction?.invoke("lost")
        refreshNotice()
    }
    private fun localState():JSONObject{
        val direct=CastService.running.get() && !DeskLink.relay
        val stats=runCatching{JSONObject(CastService.lastStats)}.getOrNull()
        val reported=stats?.optJSONArray("receivers")
        val states=mutableMapOf<String,JSONObject>()
        for(i in 0 until (reported?.length()?:0))reported?.optJSONObject(i)?.let{states[it.optString("ip")]=it}
        val master=store.loadMasterVolume(35)
        val volumes=store.loadSpeakerVolumes()
        val rooms=JSONArray()
        val control=prefs.getBoolean("control",false)
        val active=CastService.activeReceiverIps()
        if(control)deviceStore.loadDevices().filter{it.isCastSink}.take(63).forEach{d->
            rooms.put(JSONObject().put("id",d.id).put("name",d.name.take(72)).put("on",active.contains(d.id))
                .put("trim",DeskLink.roomTrim(this,d.id)).put("volume",states[d.id]?.optInt("volume_now",volumes[d.id]?:master)?:volumes[d.id]?:master))
        }
        val sources=JSONArray()
        if(control && CastService.running.get() && CastService.activeScopeMode==CaptureScopeMode.SINGLE_APP){
            targetStore.loadFavoriteSources().take(30).forEach{
                val label=runCatching {packageManager.getApplicationLabel(packageManager.getApplicationInfo(it.packageName,0)).toString()}.getOrDefault(it.packageName)
                sources.put(JSONObject().put("id",it.packageName).put("name",label.take(50)))
            }
        }
        return packet("state","routes" to true,"directRoutes" to true,"direct" to direct,"relay" to DeskLink.relay,"suspended" to DeskLink.suspended,
            "paused" to CastService.paused,"control" to control,"rooms" to rooms,"sources" to sources,
            "source" to if(!control || !CastService.running.get())"" else if(CastService.activeScopeMode==CaptureScopeMode.SINGLE_APP)CastService.targetLabel.take(64) else "全局媒体",
            "master" to master,"delay" to (stats?.optJSONObject("latency")?.optInt("playback_delay_ms",store.delayMs)?:store.delayMs))
    }
    private val pulse=object:Runnable{
        override fun run(){
            if(!live)return
            if(DeskLink.online){
                routes.tick()
                send(localState())
                if(SystemClock.elapsedRealtime()-maxOf(DeskLink.receivedAt,peerSince)>7000)runCatching{socket?.close()}
            }
            runCatching{updateRemoteKeys()}.onFailure{releaseRemoteKeys()}
            refreshNotice()
            main.postDelayed(this,1000)
        }
    }
    private fun handle(msg:JSONObject){
        DeskLink.receivedAt=SystemClock.elapsedRealtime()
        when(msg.optString("op")){
            "state"->{
                DeskLink.state=msg
                if (DeskLink.relay && msg.optBoolean("receiving")) {
                    DeskLink.mixSession = msg.optString("mixSession").take(64)
                }
                if(DeskLink.relay)DeskLink.castAction?.invoke("sync")
                refreshNotice()
                return
            }
            "choosePhone"->{routes.request(msg);return}
            "computerResult"->{routes.computerResult(msg);return}
            "releaseOK"->{
                if (msg.has("request")) { routes.released(msg.optInt("request")); return }
                val go=DeskLink.afterRelease;DeskLink.afterRelease=null;go?.invoke();return
            }
            "idle"->{
                if(DeskLink.relay)startService(Intent(this,CastService::class.java).setAction(CastService.ACTION_STOP))
                return
            }
            "suspending"->{if(DeskLink.relay)DeskLink.castAction?.invoke("lost");return}
            "handback"->{
                if(DeskLink.relay) DeskLink.castAction?.invoke(if (msg.optBoolean("explicit")) "direct" else "endRelay")
                return
            }
            "endRelay"->{
                if (DeskLink.relay) DeskLink.castAction?.invoke("endRelay")
                return
            }
            "reject"->{
                if(DeskLink.relay) DeskLink.castAction?.invoke("endRelay")
                return
            }
            "forget"->{prefs.edit().clear().apply();LinkWire.erase();stopSelf();return}
        }
        if(!prefs.getBoolean("control",false))return
        val command=msg.optString("op")
        when(command){
            "askPhone"->{DeskLink.invite(this,getString(R.string.route_invite_phone));return}
            "invite","ask"->{DeskLink.invite(this,getString(R.string.route_invite_mix));return}
            "yield"->{DeskLink.castAction?.invoke("remoteYield");return}
            "media"->{media(msg.optString("key"));return}
            "suspend"->{if(DeskLink.relay)DeskLink.castAction?.invoke("suspend");return}
        }
        if(!CastService.running.get())return
        val id=msg.optString("id")
        val v=msg.optInt("v",-1)
        val active=CastService.activeReceiverIps()
        fun action(op:String,configure:Intent.()->Unit={}){
            runCatching{startService(Intent(this,CastService::class.java).setAction(op).apply(configure))}
        }
        if(command=="source" && CastService.activeScopeMode==CaptureScopeMode.SINGLE_APP &&
            targetStore.loadFavoriteSources().any{it.packageName==id}){
            action(CastService.ACTION_SWITCH_SOURCE){putExtra(CastService.EXTRA_TARGET_PACKAGE,id)}
            return
        }
        if(command=="stopPhone"){action(CastService.ACTION_STOP);return}
        if(DeskLink.relay)return
        when(command){
            "volume"->if((id.isEmpty()||active.contains(id)) && v in 0..100){
                val permitted=if(store.volumeGuardEnabled)minOf(v,store.volumeGuardSafeLimit)else v
                if(id.isEmpty())store.saveMasterVolume(permitted)
                store.saveSpeakerVolumes(store.loadSpeakerVolumes()+active.filter{id.isEmpty()||it==id}.associateWith{permitted})
                CastService.levelsChanged()
                action(CastService.ACTION_VOLUME){putExtra(CastService.EXTRA_VOLUME,permitted);putExtra(CastService.EXTRA_IP,id)}
            }
            "delay"->if(v in 50..3000){store.delayMs=v;action(CastService.ACTION_SET_DELAY){putExtra(CastService.EXTRA_DELAY,v)}}
            "trim"->if(active.contains(id) && v in -2950..4950){
                DeskLink.setTrim(this,id,v);NativeBridge.adjustRoom(CastService.handle,id,v)
            }
            "room"->if(deviceStore.loadDevices().any{it.id==id && it.isCastSink}){
                if(msg.optBoolean("on") || active.size>1)
                    action(if(msg.optBoolean("on"))CastService.ACTION_ADD else CastService.ACTION_REMOVE){putExtra(CastService.EXTRA_IP,id)}
            }
            "pause"->action(if(CastService.paused)CastService.ACTION_RESUME else CastService.ACTION_PAUSE)
        }
    }
    private fun media(key:String){
        runCatching{
            val m=getSystemService(MediaSessionManager::class.java)
            val sessions=m.getActiveSessions(ComponentName(this,NowPlayingNotificationListener::class.java))
                .filter{it.packageName!=packageName}
            val c=sessions.firstOrNull{it.playbackState?.state==android.media.session.PlaybackState.STATE_PLAYING}?:sessions.firstOrNull()?:return
            when(key) {
                "next"->c.transportControls.skipToNext()
                "prev"->c.transportControls.skipToPrevious()
                "toggle"->if(c.playbackState?.state==android.media.session.PlaybackState.STATE_PLAYING)c.transportControls.pause() else c.transportControls.play()
            }
        }
    }
    override fun onDestroy(){
        live=false
        SessionNotice.shared.finish(this)
        releaseRemoteKeys()
        runCatching{socket?.close()};task?.interrupt();main.removeCallbacks(pulse)
        if(DeskLink.service===this){
            DeskLink.online=false;DeskLink.service=null;DeskLink.host=null;DeskLink.state=JSONObject()
            DeskLink.status="未连接";lost()
        }
        super.onDestroy()
    }
}
