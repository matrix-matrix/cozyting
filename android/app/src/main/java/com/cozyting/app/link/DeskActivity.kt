package com.cozyting.app.link

import android.app.*
import android.content.*
import android.graphics.Typeface
import android.os.*
import android.text.InputType
import android.view.*
import android.widget.*
import com.cozyting.app.*
import com.cozyting.app.ui.*
import com.cozyting.app.compat.WindowInsetsApplyCompat
import org.json.JSONObject

class DeskActivity:Activity() {
    private val main=Handler(Looper.getMainLooper())
    private lateinit var root:LinearLayout
    private lateinit var scroll:ScrollView
    private lateinit var palette:UiPalette
    private val prefs by lazy{linkPrefs()}
    private val discovery by lazy{PhoneDiscovery(this)}
    private var signature=""
    private var requested: OutputChoice? = null
    private var waitUntil = 0L
    private var editing=false
    private var lastEdit=0L
    private val code by lazy { EditText(this).apply {
        inputType=InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_VARIATION_PASSWORD
        hint="6 位配对码";isSingleLine=true
        setTextColor(palette.textPrimary);setHintTextColor(palette.textSecondary)
        filters=arrayOf(android.text.InputFilter.LengthFilter(6)); isSaveEnabled=false
        importantForAutofill=View.IMPORTANT_FOR_AUTOFILL_NO
    } }
    private val update=object:Runnable{
        override fun run(){
            val state=DeskLink.state
            if (requested != null && (!DeskLink.online || selectedOutput() == requested ||
                        SystemClock.elapsedRealtime() > waitUntil)) {
                if (requested != selectedOutput() && DeskLink.online)
                    Toast.makeText(this@DeskActivity, R.string.route_failed, Toast.LENGTH_LONG).show()
                requested = null
                signature = ""
            }
            val sig=listOf(DeskLink.online,DeskLink.host,DeskLink.status,DeskLink.invitation,DeskLink.relay,
                DeskLink.suspended,DeskLink.recovering,CastService.running.get(),DeskLink.paired(this@DeskActivity),
                state.optString("rooms"),state.optInt("master"),state.optInt("delay"),state.optBoolean("accept"),
                state.optBoolean("control"),state.optBoolean("active"),state.optBoolean("duck"),state.optBoolean("limit"),
                state.optBoolean("hasPc"),state.optBoolean("hasPhone"),state.optInt("mode"),state.optInt("pc"),
                state.optBoolean("busy"),state.optBoolean("receiving"),state.optBoolean("ready"),state.optInt("mobile"),state.optInt("dpc"),state.optInt("dmobile"),state.optInt("idle"),DeskLink.service!=null).joinToString("/")
            if(sig!=signature && !editing && SystemClock.elapsedRealtime()-lastEdit>600){
                signature=sig;render()
            }
            main.postDelayed(this,600)
        }
    }
    override fun onCreate(bundle:Bundle?){
        super.onCreate(bundle)
        val dark=PrefsCastSettingsStore(this).isDark(this)
        palette=UiPalette.forMode(dark)
        WindowInsetsApplyCompat.applyEdgeToEdge(this,dark)
        root=LinearLayout(this).apply{orientation=LinearLayout.VERTICAL;setPadding(dp(16),dp(16),dp(16),dp(26))}
        scroll=ScrollView(this).apply{setBackgroundColor(palette.bgCanvas);addView(root)}
        WindowInsetsApplyCompat.applySystemBarsPadding(scroll)
        setContentView(scroll)
        if(!DeskLink.paired(this)||prefs.getBoolean("enabled",false))DeskLink.start(this,true)
        render()
    }
    override fun onResume(){super.onResume();discovery.start();main.post(update)}
    override fun onPause(){discovery.stop();main.removeCallbacks(update);super.onPause()}
    override fun onDestroy(){
        if(isFinishing && !DeskLink.paired(this) && !DeskLink.online)DeskLink.service?.disconnect(false)
        super.onDestroy()
    }
    private fun dp(n:Int)=UiComponents.dp(this,n)
    private fun label(p:LinearLayout,t:String,size:Float=14f,bold:Boolean=false):TextView=TextView(this).apply{
        text=t;textSize=size;setTextColor(if(bold)palette.textPrimary else palette.textSecondary)
        if(bold)setTypeface(null,Typeface.BOLD)
        setPadding(0,dp(5),0,dp(6))
        p.addView(this)
    }
    private fun card(title:String):LinearLayout{
        val p=UiComponents.panelCard(this,palette,15)
        root.addView(p,LinearLayout.LayoutParams(-1,-2).apply{topMargin=dp(12)})
        label(p,title,16f,true)
        return p
    }
    private fun button(p:LinearLayout,name:String,primary:Boolean=false,act:()->Unit){
        val b=UiComponents.tonalButton(this,palette,name,primary){act()}
        p.addView(b,LinearLayout.LayoutParams(if(p.orientation==LinearLayout.HORIZONTAL)0 else -1,-2).apply{
            if(p.orientation==LinearLayout.HORIZONTAL){weight=1f;marginEnd=dp(4)}
            topMargin=dp(6)
        })
    }
    private fun row(p:LinearLayout)=LinearLayout(this).apply{orientation=LinearLayout.HORIZONTAL;p.addView(this)}
    private fun toggle(p:LinearLayout,title:String,on:Boolean,act:(Boolean)->Unit){
        p.addView(UiComponents.switchRow(this,palette,title,null,on,true){v->act(v);lastEdit=SystemClock.elapsedRealtime()})
    }
    private fun slider(p:LinearLayout,label:String,v:Int,minVal:Int=0,maxVal:Int=100,unit:String="%",act:(Int)->Unit){
        val caption=label(p,"$label    $v$unit",14f,true)
        val seek=SeekBar(this).apply{
            max=maxVal-minVal;progress=v-minVal;contentDescription=label
            setOnSeekBarChangeListener(object:SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(bar:SeekBar?,progress:Int,user:Boolean){
                    caption.text="$label    "+(progress+minVal)+unit
                }
                override fun onStartTrackingTouch(bar:SeekBar?){editing=true}
                override fun onStopTrackingTouch(bar:SeekBar?){
                    editing=false;lastEdit=SystemClock.elapsedRealtime()
                    act(progress+minVal);signature=""
                }
            })
        }
        p.addView(seek,LinearLayout.LayoutParams(-1,dp(38)))
    }
    private fun command(op:String,vararg fields:Pair<String,Any?>){
        if(!DeskLink.send(packet(op,*fields))) Toast.makeText(this,"电脑未连接",Toast.LENGTH_SHORT).show()
    }
    private fun selectedOutput() = OutputChoice.current(
        CastService.running.get(), DeskLink.pcLive, DeskLink.relay,
        DeskLink.state.optBoolean("receiving")
    )

    private fun beginPhone(mix: Boolean) {
        if (isFinishing || isDestroyed || !hasWindowFocus() || !DeskLink.canControl) return
        val expiry = SystemClock.elapsedRealtime() + 8000
        DeskLink.mixGestureUntil = if (mix) expiry else -expiry
        startActivity(Intent(this, MainActivity::class.java)
            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP or Intent.FLAG_ACTIVITY_SINGLE_TOP))
        finish()
    }

    private fun chooseOutput(choice: OutputChoice) {
        if (isFinishing || !hasWindowFocus() || !DeskLink.canControl || requested != null) return
        val from = selectedOutput() ?: return
        if (DeskLink.state.optBoolean("busy") || DeskLink.recovering || choice == from) return
        if (choice == OutputChoice.BOTH && (!DeskLink.canMix || DeskLink.mode == 2)) return
        if (choice == OutputChoice.PC && !DeskLink.pcLive && !DeskLink.state.optBoolean("ready",true)) {
            Toast.makeText(this, R.string.route_pc_no_sink, Toast.LENGTH_LONG).show()
            return
        }
        if (from == OutputChoice.PHONE && choice == OutputChoice.BOTH && CastService.paused) {
            Toast.makeText(this, R.string.route_paused, Toast.LENGTH_LONG).show()
            return
        }
        requested = choice
        waitUntil = SystemClock.elapsedRealtime() + 18000
        DeskLink.invitation = ""
        DeskLink.service?.refreshNotice()
        signature = ""
        when (from.transitionTo(choice)) {
            OutputChoice.Transition.KEEP -> Unit
            OutputChoice.Transition.START_PC -> command("start")
            OutputChoice.Transition.STOP_PC -> command("output","virtual" to false)
            OutputChoice.Transition.START_PHONE -> beginPhone(false)
            OutputChoice.Transition.RELEASE_TO_PHONE -> DeskLink.requestRelease { beginPhone(false) }
            OutputChoice.Transition.YIELD_TO_PC -> DeskLink.castAction?.invoke("yield")
            OutputChoice.Transition.STOP_PHONE -> stopPhone()
            OutputChoice.Transition.JOIN -> {
                if (CastService.running.get()) DeskLink.castAction?.invoke("mix") else beginPhone(true)
            }
            OutputChoice.Transition.HAND_BACK -> DeskLink.castAction?.invoke("requestBack")
            OutputChoice.Transition.KEEP_PC -> DeskLink.castAction?.invoke("pcOnly")
            OutputChoice.Transition.STOP_BOTH -> {
                DeskLink.castAction?.invoke("bothLocal")
                if (!DeskLink.state.optBoolean("routes")) command("output","virtual" to false)
            }
        }
    }

    private fun stopPhone() {
        startService(Intent(this, CastService::class.java).setAction(CastService.ACTION_STOP))
    }

    private fun trimDialog(room:JSONObject,delay:Int){
        val v=EditText(this).apply{
            inputType=InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
            setText(room.optInt("trim").toString());selectAll()
        }
        AlertDialog.Builder(this).setTitle("单台延迟补偿 · 毫秒").setMessage("先响就增加，后响就减少。输入 0 可归零。")
            .setView(v).setNegativeButton("取消",null).setPositiveButton("应用"){_,_->
                v.text.toString().toIntOrNull()?.let{
                    command("trim","id" to room.optString("id"),"v" to it.coerceIn(200-delay,5000-delay))
                }
            }.show()
    }
    private fun render(){
        val pos=scroll.scrollY
        root.removeAllViews()
        val top=row(root)
        top.gravity=Gravity.CENTER_VERTICAL
        top.addView(UiComponents.iconCircleButton(this,palette,R.drawable.ic_ui_back,getString(R.string.common_back)){finish()})
        label(top,"  电脑协同",21f,true)
        val host=DeskLink.host
        val paired=DeskLink.paired(this)
        val s=DeskLink.state
        val current=card(if (paired) getString(R.string.route_heading) else "局域网连接")
        label(current, DeskLink.status + (if (paired) "" else host?.let{"  ·  "+it.address}.orEmpty()),13f)
        if(!paired) {
            val ip=LinkWire.wifiIp(this)
            label(current,"本机 Wi-Fi 地址    "+ip.ifBlank{"请接入家庭 Wi-Fi"},13f)
            label(current,"保持此页打开，电脑「手机协同」会自动搜索并选择手机。核对两端指纹一致后输入电脑显示的配对码。找不到时可在电脑手动填写上方地址。")
            if(host!=null){
                label(current,"电脑指纹    "+host.fingerprint.take(12).chunked(4).joinToString("  "),15f,true)
                (code.parent as? ViewGroup)?.removeView(code);current.addView(code)
                button(current,"确认指纹一致并配对",true){
                    val pin=code.text.toString()
                    if(pin.length==6 && host==DeskLink.host){code.text.clear();DeskLink.service?.pair(host,pin)}
                    else code.error="请输入电脑上的 6 位配对码"
                }
            }
            if(DeskLink.service==null)button(current,"搜索电脑",true){DeskLink.start(this,true)}
        }else{
            if(!DeskLink.online && DeskLink.service==null)
                button(current,"重新连接",true){DeskLink.start(this,true)}
            if(DeskLink.invitation.isNotEmpty())label(current,DeskLink.invitation,15f,true)
            if(DeskLink.online && DeskLink.canControl){
                val selected = selectedOutput()
                val waiting = requested != null || DeskLink.recovering || s.optBoolean("busy") || selected == null
                val allowMix = DeskLink.canMix && DeskLink.mode != 2
                current.addOutputChoices(palette, selected, waiting, allowMix, ::chooseOutput)
                val hint = when {
                    requested != null -> R.string.route_busy
                    waiting -> R.string.route_wait
                    !allowMix -> R.string.route_block
                    selected == OutputChoice.BOTH -> R.string.route_both_hint
                    else -> R.string.route_local_tip
                }
                label(current,getString(hint),12f)
                if (DeskLink.relay) {
                    button(current, if(DeskLink.suspended) "恢复传输" else "暂停传输") {
                        DeskLink.castAction?.invoke("suspend")
                    }
                }
                val play=row(card(getString(R.string.route_win_controls)))
                button(play,"上一曲"){command("media","key" to "prev")}
                button(play,"播放 / 暂停"){command("media","key" to "toggle")}
                button(play,"下一曲"){command("media","key" to "next")}
                val mix=card(getString(R.string.route_mix_controls))
                label(mix,"电脑"+(if(s.optBoolean("hasPc"))"有声音" else "静音")+"   ·   手机"+(if(s.optBoolean("hasPhone"))"有声音" else "静音"),13f)
                slider(mix,"电脑",s.optInt("pc",100)){command("mix","k" to "pc","v" to it)}
                slider(mix,"手机",s.optInt("mobile",85)){command("mix","k" to "mobile","v" to it)}
                toggle(mix,"手机出声时压低电脑声音",s.optBoolean("duck")){command("mix","k" to "duck","v" to if(it)1 else 0)}
                toggle(mix,"混音限幅",s.optBoolean("limit")){command("mix","k" to "limit","v" to if(it)1 else 0)}
                for((key,title) in listOf("dpc" to "电脑音源延迟","dmobile" to "手机音源延迟"))
                    slider(mix,title,s.optInt(key),0,1000," ms"){command("mix","k" to key,"v" to it)}
                slider(mix,"空闲停投 · 0 为关闭",s.optInt("idle"),0,60," 分钟"){command("mix","k" to "idle","v" to it)}
                button(mix,getString(R.string.route_policy,listOf("智能","混音","独占","手动")[DeskLink.mode.coerceIn(0,3)])){
                    AlertDialog.Builder(this).setTitle("有其他设备正在投送时").setItems(arrayOf("智能 · 主动开始时协商","混音 · 主动开始时加入","独占 · 不加入混音","手动 · 每次询问")){_,which->
                        command("mix","k" to "mode","v" to which)
                    }.show()
                }
                val rooms=card("电脑输出设备")
                val delay=s.optInt("delay",400)
                slider(rooms,"总音量",s.optInt("master")){command("volume","id" to "","v" to it)}
                slider(rooms,"全组缓冲",delay,200,3000," ms"){command("delay","v" to it)}
                for(d in s.rooms()){
                    val id=d.optString("id")
                    toggle(rooms,d.optString("name")+" · "+(if(d.optString("phase")=="streaming")"播放中" else id),d.optBoolean("on")){
                        command("room","id" to id,"on" to it)
                    }
                    if(d.optBoolean("on")){
                        slider(rooms,"设备音量",d.optInt("volume")){command("volume","id" to id,"v" to it)}
                        button(rooms,"延迟补偿    "+d.optInt("trim")+" ms"){trimDialog(d,delay)}
                    }
                }
                button(rooms,"重新搜索音箱"){command("discover")}
            }
            if (DeskLink.online && !DeskLink.canControl) label(current,getString(R.string.route_no_control),13f)
            val privacy=card("授权与连接")
            label(privacy,"Wi-Fi   "+LinkWire.wifiIp(this)+"   ·   PC   "+host?.address.orEmpty(),12f)
            toggle(privacy,"允许电脑控制手机播放",prefs.getBoolean("control",false)){
                prefs.edit().putBoolean("control",it).apply()
            }
            label(privacy,"允许电脑查看已授权音源与设备，控制播放器、音量及已有投送。手机声音仅在你选择混音后发送。",12f)
            if(DeskLink.online){
                toggle(privacy,"遥控电脑时使用手机音量键",prefs.getBoolean("keys",false)){
                    prefs.edit().putBoolean("keys",it).apply()
                    if(it)DeskLink.service?.armRemoteKeys()
                }
                label(privacy,"仅遥控时不打开录音或无线调试。启用时如电脑正在播放且你允许按需开启辅助，将临时使用音量键辅助。",12f)
            }
            if(DeskLink.service!=null)button(privacy,"断开协同"){DeskLink.service?.disconnect(false);signature=""}
            button(privacy,"解除配对"){
                AlertDialog.Builder(this).setTitle("解除此电脑的配对？").setNegativeButton("取消",null).setPositiveButton("解除"){_,_->
                    DeskLink.service?.disconnect(true)?:run{prefs.edit().clear().apply();LinkWire.erase()}
                    signature=""
                }.show()
            }
        }
        scroll.post{scroll.scrollTo(0,pos)}
    }
}
