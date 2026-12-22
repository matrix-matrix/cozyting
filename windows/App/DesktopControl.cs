using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Win32;
namespace CozyTing;

internal sealed partial class MainForm
{
    readonly LinkServer link=new();
    internal JsonObject? Phone {get;private set;}
    internal bool Mixing=>feeding;
    readonly AudioMix mixer=new();
    bool feeding {get=>mixer.Enabled;set{mixer.Enabled=value;if(!value)mixer.Clear();}}
    bool pendingJoin;
    bool phoneStartedHost,awaitingYield;
    long inviteExpiry;
    long idleSince;
    bool suspending;
    int linkClock;
    internal string SignalSummary=>feeding?$"手机 {mixer.Incoming.Buffered} ms   ·   {(mixer.PhonePeak>.0005f?"有声":"静音")}":link.Online?"已连接，等待混音":"手机未连接";
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr wnd,int msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    static void MediaKey(string action){
        var command=action switch{"prev"=>12,"next"=>11,"toggle"=>14,_=>0};
        if(command!=0) SendMessageTimeout(GetShellWindow(),0x0319,GetShellWindow(),(IntPtr)(command<<16),2,650,out _);
    }
    void OnUi(Action call){
        try{if(IsHandleCreated && !IsDisposed)BeginInvoke((Action)(()=>{if(!IsDisposed)call();}));}
        catch(InvalidOperationException){}
    }
    void InitializeLink(){
        SystemEvents.PowerModeChanged+=PowerEvent;
        mixer.Set(config.Link);
        link.Pcm+=data=>{if(feeding)mixer.Incoming.Push(data);};
        link.Message+=msg=>OnUi(()=>Receive(msg));
        link.Connection+=connected=>OnUi(()=>{
            if(!connected){
                Phone=null;awaitingYield=false;pendingJoin=false;requestedOutput=null;
                ClearRemote();
                routeMessage="";
                // A phone leaving Wi-Fi must not stop ongoing PC playback.
                if(feeding){
                    relayWindow.Lost(Environment.TickCount64);
                    TraceRoute("relay-link-lost");
                    feeding=false;
                }
            }
            linkView.RefreshState();
            Share();
        });
        link.Restore();
    }
    void CloseLink(){
        SystemEvents.PowerModeChanged-=PowerEvent;
        link.Dispose();
    }
    void PowerEvent(object sender,PowerModeChangedEventArgs e){
        if(e.Mode==PowerModes.Suspend)OnUi(()=>{
            suspending=true;
            if(feeding)link.Send(new{op="suspending"});
            if(session!=null && !busy)_=Disconnect();
        });
        if(e.Mode==PowerModes.Resume)OnUi(()=>{suspending=false;_=Discover(false);});
    }
    async Task<bool> CoordinateStart(bool tone){
        if(pendingJoin || !link.Online)return true;
        if(Phone==null) {
            for(int i=0;i<12 && link.Online && Phone==null;i++)await Task.Delay(110);
            if(link.Online && Phone==null){failed="正在同步手机状态，请稍后再试。";return false;}
        }
        if(!Phone.Yes("direct"))return true;
        if(tone || !Phone.Yes("control") || !config.Link.Control) {
            failed="手机正在投送。请先允许双向控制，或在手机上停止投送。";return false;
        }
        bool allowMix=config.Link.Accept && config.Link.Mode!=2;
        if(config.Link.Mode==1 && allowMix){InvitePhone();failed="已请求手机加入混音，请在手机确认。";return false;}
        ShowApp();
        if(config.Link.Mode==0 && allowMix) {
            var pick=MessageBox.Show(this,"手机正在投送。是否邀请手机加入混音？\n\n选“是”向手机发送邀请，选“否”交给电脑独占，选“取消”保持原样。",
                "投送协商",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
            if(pick==DialogResult.Cancel)return false;
            if(pick==DialogResult.Yes){InvitePhone();failed="已邀请手机，请在手机确认。";return false;}
        }else if(config.Link.Mode==3 && allowMix){
            var pick=MessageBox.Show(this,"手机正在投送。选“是”邀请混音，选“否”请求接管，选“取消”仅遥控。","手动选择",
                MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
            if(pick==DialogResult.Cancel){OpenLink();return false;}
            if(pick==DialogResult.Yes){InvitePhone();return false;}
        }else if(MessageBox.Show(this,"将停止手机当前的音箱投送，并改用电脑播放。继续吗？","独占接管",MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return false;
        awaitingYield=true; inviteExpiry=Environment.TickCount64+10000;
        link.Send(new{op="yield"});failed="正在等待手机释放音箱…";
        return false;
    }
    void OpenLink(){
        ShowApp();
        linkView.FocusSection(columns);
    }
    internal void LinkChanged(){
        config.Link.Normalize();config.Save();mixer.Set(config.Link);
        if(!config.Link.Control || !config.Link.Accept || config.Link.Mode==2){
            relayWindow.Clear();
            if(feeding){link.Send(new{op="endRelay"});feeding=false;phoneStartedHost=false;}
        }
        Share();
    }
    void LinkTick(){
        RouteTick();
        if(awaitingYield && inviteExpiry<Environment.TickCount64){
            awaitingYield=false;failed="手机未确认交接，已取消电脑接管。";UpdateUi();
        }
        if(session!=null && !busy && !testing && config.Link.IdleMinutes>0 && mixer.PcPeak<.0004 && mixer.PhonePeak<.0004){
            if(idleSince==0)idleSince=Environment.TickCount64;
            else if(Environment.TickCount64-idleSince>config.Link.IdleMinutes*60000L){
                if(feeding)link.Send(new{op="idle"});
                feeding=false;idleSince=0;_=Disconnect();
            }
        }else idleSince=0;
        if(++linkClock%5==0 && link.Online) Share();
    }
    void Share(){
        if(!link.Online)return;
        var set=config.Link;
        var rooms=destinations.Concat(Selected).DistinctBy(d=>d.Id).Take(63).Select(d=>new{
            id=d.Id,name=d.ToString(),on=Chosen(d),trim=config.Trim(d),
            volume=reports.GetValueOrDefault(d.Id)?.Volume??config.SavedLevel(d)??config.Master??35,
            estimate=reports.GetValueOrDefault(d.Id)?.Estimate,
            phase=reports.GetValueOrDefault(d.Id)?.Phase=="streaming"?"streaming":joined.Contains(d.Id)?"connecting":"idle"
        }).ToArray();
        link.Send(new{op="state",routes=true,directRoutes=true,canRediscover=Selected.Count>0,ready=Online,control=set.Control,accept=set.Accept,active=session!=null && !testing,virt=config.Virtual,
            busy,receiving=feeding,mixSession=relayWindow.Session,standard=config.Delay is 800 or 1000,pc=set.Pc,mobile=set.Phone,dpc=set.PcDelay,dmobile=set.PhoneDelay,idle=set.IdleMinutes,
            duck=set.Duck,limit=set.Limit,mode=set.Mode,master=mix.Master??config.Master??35,delay=config.Delay,
            hasPc=mixer.PcPeak>.0003f,hasPhone=mixer.PhonePeak>.0003f,rooms=set.Control?rooms:[]});
    }
    internal async Task RevokePeer(bool local){
        if(feeding){link.Send(new{op="endRelay"});feeding=false;phoneStartedHost=false;}
        relayWindow.Clear();
        link.Forget();
        config.Link.Control=config.Link.Accept=false;config.Save();
        if(!local && MessageBox.Show(this,"手机已解除配对。是否清理专用网络中的手机回连规则？","电脑协同",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        try{if(!await Task.Run(()=>Maintenance.Network(null,true)))throw new IOException();}
        catch{MessageBox.Show(this,"已解除配对，手机防火墙规则未清理。可在 Windows 防火墙中移除 CozyTing - Phone Link。");}
    }
    internal void InvitePhone(){
        if(!link.Online || !config.Link.Accept || !config.Link.Control || config.Link.Mode==2)return;
        if(!Phone.Yes("control")){MessageBox.Show(this,"请先在手机协同页允许电脑控制手机播放。");return;}
        link.Send(new{op=Phone.Yes("direct")?"invite":"ask"});
        tray.ShowBalloonTip(3000,"手机协同","请在手机的电脑协同页面确认加入混音。",ToolTipIcon.Info);
    }
    internal void Handback()=>_=ReleaseHost(true);
    async Task ReleaseHost(bool notify){
        if(busy){return;}
        relayWindow.Clear();
        feeding=false;pendingJoin=false;
        if(session!=null)await Disconnect();
        if(notify)link.Send(new{op="handback",@explicit=true});
        Share();
    }
    async void Receive(JsonObject msg){
        if(!link.Online || closing)return;
        try{
            string op=msg.Text("op");
            if(op=="state"){Phone=msg;return;}
            if(op=="resumeMix"){ResumeRelay(msg.Text("mixSession"));return;}
            if(op=="routeResult"){await CompletePhoneRoute(msg.Number("request"),msg.Text("result"));return;}
            if(op=="chooseComputer"){await SetComputerFromPhone(msg);return;}
            if(op=="forget"){await RevokePeer(false);return;}
            if(op=="leave"){
                relayWindow.Clear();
                bool finish=RoutePolicy.StopOnLeave(msg.Text("next"),config.Link.Control,phoneStartedHost,feeding,mixer.PcPeak<.0004f);
                phoneStartedHost=false;feeding=false;pendingJoin=false;
                if(finish && session!=null && !busy)await Disconnect();
                Share();return;
            }
            if(!config.Link.Control || testing){if(op=="join")link.Send(new{op="reject"});return;}
            if(op=="release"){
                if(msg.ContainsKey("request")){
                    var idToRelease=msg.Number("request");
                    if(!LinkedRoutes.CanRelease(phoneRequest,idToRelease,phoneSource,phoneGoal,
                        config.Link.Control && Phone.Yes("control"),OutputBusy) || session==null || releasedForPhone)return;
                    releasedForPhone=true;
                    await ReleaseHost(false);
                    if(phoneRequest==idToRelease) link.Send(new{op="releaseOK",request=idToRelease});
                    return;
                }
                if(busy)return;
                requestedOutput=null;
                await ReleaseHost(false);
                link.Send(new{op="releaseOK"});return;
            }
            if(op=="join"){await JoinPhone(msg);return;}
            if(op=="yielded" && !busy){
                if(msg.Yes("requested") && (!awaitingYield || Environment.TickCount64>inviteExpiry))return;
                awaitingYield=false;
                if(Phone!=null)Phone["direct"]=false;
                if(session==null && Online)await Connect();
                return;
            }
            if(busy||volumeDialog)return;
            int v=msg.Number("v",-1);string id=msg.Text("id");
            var row=lines.Find(r=>r.Device.Id==id);
            var o=config.Link;
            switch(op){
                case "media":MediaKey(msg.Text("key"));break;
                case "output":
                    if(msg.Yes("virtual") && Devices.Cable()!=null && !Phone.Yes("direct")){
                        if(!config.Virtual && session!=null)await Disconnect();
                        if(config.Capture==CapturePreference.Loopback)config.Capture=CapturePreference.Cable;
                        Observe();config.Save();UpdateUi();
                        if(session==null && Online)await Connect();
                    }else if(!msg.Yes("virtual")) {
                        if(session!=null)await Disconnect();
                        RestoreOutput();
                    }
                    break;
                case "start": if(!Phone.Yes("direct") && session==null && Online)await Connect();break;
                case "stop": if(session!=null)await Disconnect();break;
                case "discover":await Discover(true);break;
                case "delay" when v is >=50 and <=3000:delay.Value=v;break;
                case "room" when row!=null && row.Pick.Enabled:row.Pick.Checked=msg.Yes("on");break;
                case "volume" when v is >=0 and <=100:
                    if(id=="" || (row!=null && Chosen(row.Device)))ChangeVolume(id==""?null:id,v);
                    break;
                case "trim" when row!=null && v is >=-2950 and <=4950:
                    int ms=Math.Clamp(v,50-config.Delay,5000-config.Delay);
                    if(joined.Contains(id))session?.Adjust(id,ms);
                    config.SetTrim(row.Device,ms);config.Save();RenderLevels();break;
                case "mix":
                    switch(msg.Text("k")){
                        case "pc":o.Pc=v;break;
                        case "mobile":o.Phone=v;break;
                        case "dpc":o.PcDelay=v;break;
                        case "dmobile":o.PhoneDelay=v;break;
                        case "duck":o.Duck=v==1;break;
                        case "limit":o.Limit=v==1;break;
                        case "mode":o.Mode=v;break;
                        case "idle":o.IdleMinutes=v;break;
                        default:return;
                    }
                    LinkChanged();break;
            }
            Share();
        }catch(Exception ex){failed=Nice(ex);UpdateUi();}
    }
    async Task JoinPhone(JsonObject msg){
        if(!config.Link.Accept || !config.Link.Control || config.Link.Mode==2 || busy || scanning || pendingJoin){
            link.Send(new{op="reject"});return;
        }
        pendingJoin=true;
        bool startHere=session==null;
        try{
            if(session==null){
                var selection=msg["rooms"] as JsonArray;
                if(selection!=null){
                    var known=selection.OfType<JsonObject>().Select(j=>destinations.Find(d=>d.Id==j.Text("id"))).OfType<Speaker>().DistinctBy(d=>d.Id).ToList();
                    if(known.Count==0){link.Send(new{op="reject"});return;}
                    config.Select(known);
                    foreach(var item in selection.OfType<JsonObject>()){
                        if(known.Find(d=>d.Id==item.Text("id")) is not Speaker d)continue;
                        config.SetTrim(d,item.Number("trim"));
                        config.SaveLevel(d,Math.Clamp(item.Number("volume",35),0,config.Protect?config.Threshold:100));
                    }
                    config.Master=Math.Clamp(msg.Number("master",35),0,config.Protect?config.Threshold:100);
                    config.Save();DisplayList();UpdateUi();
                }
                if(Online)await Connect();
            }
            if(session==null || !link.Online || !pendingJoin || !config.Link.Accept || !config.Link.Control){
                link.Send(new{op="reject"});return;
            }
            phoneStartedHost=startHere; requestedOutput=null; mixer.Incoming.Clear();
            relayWindow.Join();feeding=true;TraceRoute("mix-joined");Share();
        } finally{pendingJoin=false;}
    }
}
