using System.ComponentModel;
using System.Diagnostics;
using NAudio.CoreAudioApi;
using static CozyTing.Theme;

namespace CozyTing;

internal sealed partial class MainForm : Form
{
    readonly Settings config=Settings.Load();
    readonly System.Windows.Forms.Timer pulse=new() { Interval=180 };
    readonly EventWaitHandle stop,open;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu=new();
    readonly ToolStripMenuItem launch=new("登录 Windows 时启动"),toggle=new("开始投送");
    readonly Panel list;
    readonly FlowLayoutPanel columns;
    readonly Panel desktop;
    readonly LinkPanel linkView;
    readonly Fader master;
    readonly ActionButton guardButton;
    readonly ToolStripMenuItem guard=new("高音量保护"),thresholdMenu=new("保护阈值");
    readonly List<SpeakerLine> lines=new();
    readonly HashSet<string> authorizedHigh=new();
    readonly Dictionary<string,int> applied=new();
    readonly Dictionary<string,Remote> reports=new();
    readonly ToolTip tips=new();
    RoomMix mix=new();
    bool volumeDialog,readingStats,masterAuthorized;
    TimingDialog? timing;
    readonly HashSet<string> joined=new();
    readonly ActionButton refresh,cable,mirror,cast,test,more,details;
    readonly Label status,route,hint,deviceText,levelText,info;
    readonly CheckBox follow;
    readonly NumericUpDown delay;
    readonly ComboBox preset;
    readonly Label latencyDetail;
    void DisplayPreset() {
        int index=PlaybackDelay.Preset(config.Delay);
        if(preset.SelectedIndex!=index)preset.SelectedIndex=index;
        if(session==null)latencyDetail.Text=PlaybackDelay.Hint(config.Delay);
    }
    readonly LevelBar meter;
    Streamer? session;
    Endpoint? current,cableDevice;
    string? lastDevice,failed;
    bool busy,scanning,closing,finishing,testing,started;
    int tick,delayTicks,emptyTicks;
    readonly bool hidden;
    List<Speaker> destinations=new();

    static T At<T>(Control parent,T child,int x,int y,int w,int h) where T:Control
    {
        child.SetBounds(x,y,w,h);
        parent.Controls.Add(child);
        return child;
    }
    static Label TextAt(Control p,string s,int x,int y,int w,int h,float size=9.5f,bool bold=false,Color? color=null)
        => At(p,new Label {Text=s,Font=Face(size,bold),ForeColor=color??Secondary,TextAlign=ContentAlignment.MiddleLeft,
            AutoSize=false,AutoEllipsis=true,UseMnemonic=false},x,y,w,h);
    static ActionButton Btn(Control p,string s,int x,int y,int w,int h,float pt=9.5f)
        => At(p,new ActionButton {Text=s,Font=Face(pt,true)},x,y,w,h);

    public MainForm(EventWaitHandle stop,EventWaitHandle open,bool hidden)
    {
        this.stop=stop;this.open=open;this.hidden=hidden;
        SuspendLayout();
        Text="窝爱听  ·  CozyTing";
        Font=Face();
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        BackColor=Canvas;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new(1226,753);
        columns=new FlowLayoutPanel {
            Dock=DockStyle.Fill, FlowDirection=FlowDirection.LeftToRight,
            WrapContents=false, AutoScroll=true, Margin=Padding.Empty, Padding=Padding.Empty
        };
        Controls.Add(columns);
        desktop=new Panel {Size=new(618,753),Margin=Padding.Empty,AccessibleName="电脑投送"};
        columns.Controls.Add(desktop);
        linkView=new LinkPanel(this,link,config.Link) {Margin=Padding.Empty};
        columns.Controls.Add(linkView);
        DoubleBuffered=true;
        At(desktop,new PictureBox {Image=new Icon(Icon!,64,64).ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},22,16,44,44);
        TextAt(desktop,"窝爱听",76,10,94,35,16,true,Primary);
        TextAt(desktop,"Windows 全局投音",78,39,206,22,9,false,Muted);
        status=TextAt(desktop,"未连接",290,19,230,34,10,true,Secondary);
        status.TextAlign=ContentAlignment.MiddleRight;
        more=Btn(desktop,"设置",540,19,78,34);
        more.Click+=(_,_)=>menu.Show(more,new Point(more.Width-menu.PreferredSize.Width,more.Height));

        var a=At(desktop,new Card(),22,74,596,318);
        TextAt(a,"输出设备",16,9,99,32,11,true,Primary);
        deviceText=TextAt(a,"正在搜索…",119,10,345,30,9.2f,false,Muted);
        refresh=Btn(a,"重新搜索",485,10,92,31,9);
        refresh.Click+=async(_,_)=>await Discover(true);
        list=At(a,new Panel {BackColor=White,AutoScroll=true,AccessibleName="音箱列表"},17,49,563,199);
        At(a,new Panel {BackColor=Edge},18,249,558,1);
        TextAt(a,"总音量",16,261,80,41,10.5f,true,Primary);
        master=At(a,new Fader("总音量",338),93,266,338,34);
        master.Committed+=v=>ChangeVolume(null,v);
        guardButton=Btn(a,"保护 60%",448,264,128,34,9.3f);
        guardButton.Click+=(_,_)=>menu.Show(guardButton,new Point(0,guardButton.Height));
        tips.SetToolTip(guardButton,"打开设置，调整高音量保护阈值或关闭保护。");
        var b=At(desktop,new Card(),22,404,596,148);
        TextAt(b,"电脑声音",16,9,145,28,11,true,Primary);
        details=Btn(b,"声音设置",485,9,92,30,9);
        details.Click+=(_,_)=>Process.Start(new ProcessStartInfo("ms-settings:sound"){ UseShellExecute=true });
        cable=Btn(b,"虚拟声卡",18,45,274,37,10);
        mirror=Btn(b,"系统回环",303,45,274,37,10);
        cable.Click+=(_,_)=>Mode(true);
        mirror.Click+=(_,_)=>Mode(false);
        route=TextAt(b,"",16,85,555,26,9.3f);
        follow=At(b,new CheckBox { Text="在 Windows 中选中虚拟声卡时自动投送",Font=Face(9.2f),ForeColor=Secondary,Checked=config.Follow },19,111,550,27);
        follow.CheckedChanged+=(_,_)=>{config.Follow=follow.Checked;config.Save();};
        hint=TextAt(b,"跟随当前默认输出，电脑也会出声。",16,111,552,27,9.2f,false,Muted);
        var c=At(desktop,new Card(),22,564,596,83);
        TextAt(c,"延迟",16,10,48,29,10,true,Primary);
        preset=At(c,new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Font=Face(9.3f),
            AccessibleName="全组延迟档位",IntegralHeight=true},65,12,109,30);
        preset.Items.AddRange(["标准","均衡","低延迟","极速","自定义"]);
        delay=At(c,new NumericUpDown {Minimum=PlaybackDelay.Minimum,Maximum=3000,Increment=10,Value=config.Delay,
            AccessibleName="全组缓冲毫秒数",Font=Face(10),TextAlign=HorizontalAlignment.Center},183,12,84,30);
        TextAt(c,"ms",273,11,42,28);
        latencyDetail=TextAt(c,"",16,43,310,28,9,false,Muted);
        tips.SetToolTip(preset,"标准 800 ms（较慢网络可填 1000） · 均衡 400 · 低延迟 250 · 极速 150。混音时只设置一次。");
        tips.SetToolTip(delay,"50–3000 毫秒。低于 150 毫秒为实验设置。出现卡顿或断音时请调高。");
        tips.SetToolTip(latencyDetail,"发送端估算从 AAC 入队到计划播放时刻。另计手机传输和混音等待，不含音箱内部缓冲。");
        DisplayPreset();
        preset.SelectionChangeCommitted+=(_,_)=>{
            int chosen=PlaybackDelay.Value(preset.SelectedIndex);
            if(chosen>0)delay.Value=chosen;
            else { delay.Focus();delay.Select(0,delay.Text.Length); }
            DisplayPreset();
        };
        delay.ValueChanged+=(_,_)=>{
            config.Delay=(int)delay.Value;config.Save();delayTicks=3;DisplayPreset();RenderLevels();
            latencyDetail.Text=PlaybackDelay.Hint(config.Delay);
        };
        meter=At(c,new LevelBar(),337,50,238,10);
        levelText=TextAt(c,"等待投送",333,10,246,29,9.3f,false,Muted);
        test=Btn(desktop,"测试音",22,661,152,45,11);
        test.Click+=async(_,_)=>await Chimes();
        cast=Btn(desktop,"开始投送",186,661,432,45,11);
        cast.Click+=async(_,_)=>await Toggle();
        info=TextAt(desktop,"",21,710,598,36,9,false,Secondary);
        info.TextAlign=ContentAlignment.MiddleCenter;
        tray=new NotifyIcon {Icon=Icon,Text="窝爱听 · 未连接",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left) ShowApp();};
        menu.Font=Face(9.5f);
        menu.Items.Add("打开窝爱听",null,(_,_)=>ShowApp());
        menu.Items.Add(toggle);toggle.Click+=async(_,_)=>await Toggle();
        menu.Items.Add("手机协同与混音…",null,(_,_)=>OpenLink());
        var quickMix=new ToolStripMenuItem("双端投送",null,async(_,_)=>await ChooseOutput(OutputChoice.Both));
        var giveBack=new ToolStripMenuItem("仅手机投送",null,async(_,_)=>await ChooseOutput(OutputChoice.Phone));
        var hush=new ToolStripMenuItem("手机出声时压低电脑音量",null,(_,_)=>{config.Link.Duck=!config.Link.Duck;LinkChanged();});
        menu.Items.AddRange(new ToolStripItem[]{quickMix,giveBack,hush});
        menu.Opening+=(_,_)=>{
            quickMix.Enabled=AllowOutput(OutputChoice.Both) && OutputNow!=OutputChoice.Both;
            giveBack.Enabled=AllowOutput(OutputChoice.Phone) && OutputNow!=OutputChoice.Phone;
            hush.Checked=config.Link.Duck;
        };
        menu.Items.Add(new ToolStripSeparator());
        launch.Checked=Program.LaunchOnLogin;
        launch.Click+=(_,_)=>{Program.LaunchOnLogin=!launch.Checked;launch.Checked=Program.LaunchOnLogin;};
        menu.Items.Add(launch);
        menu.Items.Add(guard);
        menu.Items.Add(thresholdMenu);
        guard.Click+=(_,_)=>{config.Protect=!config.Protect;SaveGuard();};
        for(int t=30;t<=90;t+=5){
            int value=t;
            var item=new ToolStripMenuItem($"{value}%"){Tag=value};
            item.Click+=(_,_)=>{config.Threshold=value;SaveGuard();};
            thresholdMenu.DropDownItems.Add(item);
        }
        ApplyGuard();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("允许所选音箱回连…",null,async(_,_)=>await Network());
        menu.Items.Add("将 CABLE Input 命名为小米妙播",null,(_,_)=>{
            try {
                if(!Devices.RenameCable()) MessageBox.Show(this,"未找到原名为 CABLE Input 的 VB-CABLE 播放设备，已有的自定义名称保持不变。","虚拟声卡");
                Observe();UpdateUi();
            } catch(Exception ex) { MessageBox.Show(this,ex.Message,"虚拟声卡"); }
        });
        menu.Items.Add("管理虚拟声卡…",null,(_,_)=>Maintenance.Driver(false));
        menu.Items.Add("检查更新…",null,(_,_)=>CheckWindowsUpdate());
        menu.Items.Add("使用说明",null,(_,_)=>Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"使用说明.txt")) {UseShellExecute=true}));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出窝爱听",null,(_,_)=>ExitApp());
        Load+=(_,_)=>FitWorkspace(Screen.FromControl(this).WorkingArea);
        DpiChanged+=(_,e)=>BeginInvoke((Action)(()=>FitWorkspace(Screen.FromRectangle(e.SuggestedRectangle).WorkingArea)));
        Shown+=async(_,_)=>{
            if(hidden) Hide();
            WindowsUpdates.CleanDownloads();
            InitializeLink();
            linkView.Start();
            config.Restore();
            Observe();
            if(cableDevice==null) config.Virtual=false;
            lastDevice=current?.Id;
            mix=new(config.Master is int m?SafeRestore(null,m):null);
            DisplayList();
            UpdateUi();
            pulse.Start();
            await Discover(false);
            started=true;
        };
        pulse.Tick+=(_,_)=>Tick();
        volumeTick.Tick+=(_,_)=>PollSystemVolume();
        FormClosed+=(_,_)=>{StopSystemVolume();volumeTick.Dispose();};
        FormClosing+=ClosingApp;
        FormClosed+=(_,_)=>{pulse.Stop();CloseLink();tray.Visible=false;tray.Dispose();tips.Dispose();menu.Dispose();pulse.Dispose();};
        ResumeLayout(true);
    }

    // Fit both columns at the current DPI. A narrow desktop gets a single scrollable
    // page with the same controls and live connection, never a second form.
    void FitWorkspace(Rectangle area)
    {
        if(IsDisposed || Disposing)return;
        var chrome=Size-ClientSize;
        int maxWidth=Math.Max(1,area.Width-chrome.Width);
        int maxHeight=Math.Max(1,area.Height-chrome.Height);
        int full=desktop.Width+linkView.Width;
        int bar=SystemInformation.VerticalScrollBarWidth+4;
        int required=full+(desktop.Height>maxHeight?bar:0);
        bool narrow=required>maxWidth;
        int width=narrow?Math.Max(desktop.Width,linkView.Width)+bar:required;
        int height=narrow?desktop.Height+linkView.Height:desktop.Height;
        columns.AutoScrollPosition=Point.Empty;
        columns.FlowDirection=narrow?FlowDirection.TopDown:FlowDirection.LeftToRight;
        ClientSize=new Size(Math.Min(width,maxWidth),Math.Min(height,maxHeight));
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
    }

    void ShowApp()
    {
        Show();
        WindowState=FormWindowState.Normal;
        Activate();
    }
    void ExitApp()
    {
        closing=true;
        timing?.Close();
        if(busy || testing) { status.Text="正在退出";return; }
        if(session!=null) { _=Disconnect();return; }
        finishing=true;
        Close();
    }
    void ClosingApp(object? sender,FormClosingEventArgs e)
    {
        if(finishing) return;
        if(e.CloseReason==CloseReason.WindowsShutDown){
            StopSystemVolume();
            try {config.Restore();} catch {}
            return;
        }
        e.Cancel=true;
        Hide();
    }
    void Mode(bool virtualMode)
    {
        config.Virtual=virtualMode;
        config.Save();
        failed=null;
        UpdateUi();
    }
    void Observe()
    {
        current=Devices.Default();
        cableDevice=current?.IsCable==true?current:Devices.Cable();
        if(current is {IsCable:false} && current.Id!=config.Previous && !config.Routed) {
            config.Remember();
            config.Save();
        }
    }


    List<Speaker> Selected => config.Targets??[];
    bool Chosen(Speaker d)=>Selected.Contains(d);
    Speaker[] Available=>Selected.Where(s=>destinations.Contains(s) || joined.Contains(s.Id)).ToArray();
    bool Online=>Available.Length>0;
    void ApplyGuard()
    {
        guard.Checked=config.Protect;
        guard.Text=config.Protect?"高音量保护（已开启）":"高音量保护（已关闭）";
        thresholdMenu.Text=$"保护阈值    {config.Threshold}%";
        foreach(ToolStripMenuItem item in thresholdMenu.DropDownItems) item.Checked=(int)item.Tag! == config.Threshold;
        guardButton.Text=config.Protect?$"保护阈值 {config.Threshold}%":"保护已关闭";
        guardButton.Style(config.Protect?Soft:White,config.Protect?Blue:Secondary,config.Protect?Soft:Edge);
        MiPlay.Guard(config.Protect,config.Threshold);
    }
    void SaveGuard()
    {
        authorizedHigh.Clear();
        masterAuthorized=false;
        ApplyGuard();config.Save();RenderLevels();
        info.Text=config.Protect?$"调高音量跨过 {config.Threshold}% 时需确认。":"已关闭高音量保护，音量可以直接调到 100%。";
    }
    int SafeRestore(Speaker? d,int value)
    {
        bool confirmed=d==null?masterAuthorized:authorizedHigh.Contains(d.Id);
        return config.Protect && !confirmed?Math.Min(value,config.Threshold):value;
    }
    void DisplayList()
    {
        list.SuspendLayout();
        foreach(var old in lines) old.Dispose();
        lines.Clear();
        var display=destinations.Concat(Selected).DistinctBy(d=>d.Id).ToList();
        float scale=DeviceDpi/96f;
        foreach(var d in display) {
            var line=new SpeakerLine(d,Chosen(d));
            if(scale!=1) line.Scale(new SizeF(scale,scale));
            line.Location=new Point(0,(int)Math.Round(lines.Count*65*scale));
            line.Pick.CheckedChanged+=(_,_)=>ChangeSelection(line);
            line.Gain.Committed+=v=>ChangeVolume(d.Id,v);
            line.Timing.Click+=(_,_)=>AdjustRoom(d);
            tips.SetToolTip(line.Pick,$"{d}\n{d.Id}");
            tips.SetToolTip(line.Timing,"单独调整这台设备的播放时间，正值延后，负值提前。");
            lines.Add(line);
            list.Controls.Add(line);
        }
        list.ResumeLayout(true);
        list.Invalidate();
    }
    void ChangeSelection(SpeakerLine row)
    {
        if(busy||closing||testing)return;
        var d=row.Device;
        bool add=row.Pick.Checked;
        try {
            if(add && Selected.Count>=MiPlay.Capacity) throw new InvalidOperationException("已达到设备数量上限。");
            if(session!=null){
                if(add){
                    session.Adjust(d.Id,config.Trim(d));
                    session.Join(d.Id);
                    joined.Add(d.Id);
                } else {
                    if(joined.Count>1 && joined.Contains(d.Id)) session.Leave(d.Id);
                    joined.Remove(d.Id);health.Remove(d.Id);
                    reports.Remove(d.Id);
                    applied.Remove(d.Id);
                }
            }
            config.Select(add?Selected.Append(d):Selected.Where(s=>s.Id!=d.Id));
            config.Save();
            failed=null;
            if(session!=null && joined.Count==0){_=Disconnect();return;}
        } catch(Exception ex){
            failed=Nice(ex);
            DisplayList();
        }
        UpdateUi();
    }
    void AdjustRoom(Speaker d)
    {
        if(busy || testing || timing!=null) return;
        using var dialog=new TimingDialog(d,config.Delay,config.Trim(d),ms=>{
            if(session!=null && joined.Contains(d.Id)) session.Adjust(d.Id,ms);
            config.SetTrim(d,ms);
            config.Save();RenderLevels();
        },session!=null && joined.Contains(d.Id)?()=>Chimes():null);
        timing=dialog;
        try {dialog.ShowDialog(this);}
        finally {timing=null;}
    }
    void ChangeVolume(string? ip,int target) => ApplyVolume(ip,target,fromSystem:false);
    void ApplyVolume(string? ip,int target,bool fromSystem)
    {
        if(busy || testing || closing || volumeDialog) return;
        var currentSession=session;
        bool Confirm(Gain[] changes){
            string names=string.Join("、",changes.Select(g=>Selected.Find(s=>s.Id==g.Ip)?.ToString()??"音箱").Take(4));
            string question=ip==null?$"将所选 {Selected.Count} 台设备的音量统一调到 {target}%？":$"将{names}音量调到 {target}%？";
            volumeDialog=true;
            try{
                return MessageBox.Show(this,question+$"\n\n这会超过 {config.Threshold}% 的保护阈值，请先确认音量合适。",
                    "高音量保护",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            } finally {volumeDialog=false;}
        }
        try {
            if(fromSystem && SystemVolume.SafeTarget(target,mix,config.Protect,config.Threshold)!=target){
                target=config.Threshold;
                tray.ShowBalloonTip(2200,"高音量保护","请在窝爱听中确认更高音量。",ToolTipIcon.Info);
            }
            bool sent=mix.Apply(ip,target,config.Protect,config.Threshold,Confirm,(device,value,confirmed)=>{
                if(currentSession!=session || closing) throw new InvalidOperationException("投送已结束。");
                if(session==null || (device!="" && !joined.Contains(device))) return value;
                return session.Volume(device,value,confirmed);
            });
            if(!sent) return;
            if(ip==null) {
                config.Master=mix.Master;
                masterAuthorized=config.Protect && mix.Master>config.Threshold;
                if(!fromSystem && systemVolume!=null && mix.Master is int value){
                    try {systemVolume.Mirror(value);UpdateVolumeLabel();}
                    catch {VolumeLinkFailed();}
                }
            }
            foreach(var d in Selected.Where(s=>ip==null || s.Id==ip)) {
                if(!mix.Levels.TryGetValue(d.Id,out var v)) continue;
                config.SaveLevel(d,v);
                if(config.Protect && v>config.Threshold)authorizedHigh.Add(d.Id);
                else authorizedHigh.Remove(d.Id);
            }
            config.Save();
            failed=null;
            if(session==null) info.Text="音量已保存，下次投送时生效。";
        } catch(Exception ex){failed=Nice(ex);info.Text=failed;}
        finally {RenderLevels();}
    }
    void RenderLevels()
    {
        int? threshold=config.Protect?config.Threshold:null;
        var rooms=Selected;
        mix.Load(rooms.Select(d=>{
            var r=reports.GetValueOrDefault(d.Id);
            int desired=SafeRestore(d,config.SavedLevel(d)??config.Master??35);
            return (d.Id,r is {Streaming:true,Volume:not null}?r.Volume.Value:desired);
        }));
        bool editable=!busy && !testing && !scanning && !closing;
        master.Display(mix.Master,editable && rooms.Count>0,threshold);
        foreach(var row in lines){
            var d=row.Device;
            bool selected=Chosen(d);
            bool online=destinations.Contains(d)||joined.Contains(d.Id);
            var r=reports.GetValueOrDefault(d.Id);
            row.Pick.Enabled=editable && (online||selected);
            row.Pick.ForeColor=selected?Blue:Primary;
            string mode=!online?"离线":!selected?"可加入":session==null?"已选择":r?.Streaming==true?"播放中":
                r?.Phase=="failed"?"连接失败":r?.Phase=="reconnecting"?"重连中":"连接中";
            row.State.Text=$"{mode}  ·  {d.Id}";
            row.State.ForeColor=r?.Streaming==true?Green:r?.Phase=="failed"?Danger:Muted;
            int? level=mix.Levels.TryGetValue(d.Id,out int v)?v:config.SavedLevel(d);
            row.Gain.Display(level,editable && selected,threshold);
            int trim=config.Trim(d);
            row.Timing.Text=$"延迟 {trim:+0;-0;0} ms";
            row.Timing.Style(trim==0?White:Soft,Blue,Edge);
            row.Timing.Enabled=editable;
        }
    }
    async Task Discover(bool manual)
    {
        if(scanning || busy || testing) return;
        scanning=true;failed=null;UpdateUi();
        try {
            var devices=await Task.Run(MiPlay.Discover);
            if(IsDisposed || closing) return;
            foreach(var d in Selected.Where(d=>joined.Contains(d.Id))) {
                devices.RemoveAll(x=>x.Id==d.Id);
                devices.Add(d);
            }
            destinations=devices.OrderBy(d=>d.Room).ThenBy(d=>d.Name).ThenBy(d=>d.Id).ToList();
            RoomSelection.Match(config,destinations);
            config.Save();DisplayList();
            if(destinations.Count==0 && manual)failed="未发现设备，请确认电脑与音箱在同一局域网。";
        } catch(Exception ex) {failed=Nice(ex);}
        finally {scanning=false;if(!IsDisposed)UpdateUi();}
    }


    void UpdateUi()
    {
        bool live=session!=null && !busy;
        bool available=!busy && !testing && !scanning && !closing;
        bool ready=available && Online;
        int playing=reports.Values.Count(x=>x.Streaming);
        cable.Style(config.Virtual?Soft:White,config.Virtual?Blue:Secondary,config.Virtual?Blue:Edge);
        mirror.Style(!config.Virtual?Soft:White,!config.Virtual?Blue:Secondary,!config.Virtual?Blue:Edge);
        refresh.Enabled=available;
        cable.Enabled=mirror.Enabled=available && !live;
        details.Enabled=guardButton.Enabled=!busy;
        refresh.Text=scanning?"搜索中…":"重新搜索";
        deviceText.Text=scanning?"正在搜索局域网设备…":lines.Count==0?"未找到可用的妙播设备":
            live?$"正在播放 {playing} / {joined.Count} 台   ·   可随时勾选或移除":$"已选 {Selected.Count} 台   ·   在线 {destinations.Count} 台   ·   可多选";
        route.Text=config.Virtual?cableDevice==null?"未检测到 VB-CABLE，可从设置中查看安装方法。":$"仅音箱出声   ·   {cableDevice.Name.Replace(" (VB-Audio Virtual Cable)","")}":$"当前输出   ·   {current?.Name??"未连接"}";
        if(live)UpdateVolumeLabel();
        follow.Visible=config.Virtual;
        follow.Enabled=cableDevice!=null && !busy;
        hint.Visible=!config.Virtual;
        hint.Text=current?.IsCable==true?"当前输出为虚拟声卡，切换前请确认系统输出。":"跟随默认播放设备，电脑和音箱都会出声。";
        string verb=busy?closing?"正在退出…":session==null?"正在连接…":"正在停止…":live?"停止投送":"开始投送";
        status.Text=busy?"处理中":live?(playing>0?$"●   {playing} 台播放中":"正在连接"):scanning?"搜索设备":Online?"设备就绪":"未连接";
        status.ForeColor=live && playing>0?Green:Secondary;
        cast.Text=toggle.Text=verb;
        cast.Style(live?White:Blue,live?Danger:White,live?Edge:Blue);
        cast.Enabled=toggle.Enabled=available && (live || (ready && (config.Virtual?cableDevice!=null:current!=null)));
        test.Text=testing?"播放中…":"测试音";
        test.Enabled=ready;
        delay.Enabled=preset.Enabled=!busy && !testing;
        if(!live)DisplayPreset();
        if(!live){levelText.Text="等待投送";meter.Signal=0;meter.Invalidate();}
        tray.Text=live?$"窝爱听 · {playing} 台播放中":"窝爱听 · 未连接";
        info.ForeColor=failed==null?Secondary:Danger;
        info.Text=failed??(testing?"正在发送三声提示音…":busy?"正在更新音箱连接…":live?"关闭窗口后继续投送。可在系统托盘停止或退出。":
            config.Virtual?"按 Win + Ctrl + V 选择「小米妙播」即可开始投送。":"全局投送包含系统提示音。测试音只发送三声提示音。");
        RenderLevels();
    }
    async Task Network()
    {
        var members=Available;
        if(busy || session!=null || !Online || scanning) {
            MessageBox.Show(this,"请先停止投送，勾选已发现的音箱。","音箱回连");return;
        }
        var names=string.Join("\n",members.Select(d=>$"{d}（{d.Id}）"));
        if(MessageBox.Show(this,$"仅允许已选的 {members.Length} 台在线音箱在专用网络中回连本程序。当前放行列表会被替换，需要确认管理员请求。\n\n{names}","设置防火墙",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        try {
            busy=true;UpdateUi();status.Text="设置网络";
            string addresses=string.Join(",",members.Select(d=>d.Id));
            bool ok=await Task.Run(()=>Maintenance.Network(addresses));
            failed=ok?null:"未完成网络设置，请检查管理员授权和专用网络连接。";
        } catch(Exception ex){ failed=Nice(ex); }
        finally {busy=false;UpdateUi();if(failed==null) info.Text="已允许所选音箱回连。现在可以开始投送。";if(closing)ExitApp();}
    }

    async Task Toggle()
    {
        if(busy || testing) return;
        if(session!=null) await Disconnect();
        else await Connect();
    }
    static string Nice(Exception ex)
    {
        if(ex is Win32Exception w && w.NativeErrorCode==1223) return "已取消管理员授权。";
        if(ex.Message.Contains("timeout: reverse") || ex.Message.Contains("RTSP"))
            return "家庭屏回连超时。请在设置中允许所选音箱回连，然后重试。";
        if(ex.Message.Contains("no receiver")||ex.Message.Contains("reset by peer"))
            return "未能连接音箱，请停止其他投送并重新搜索。";
        return ex.Message.Length>105?ex.Message[..104]+"…":ex.Message;
    }
    async Task Connect(bool tone=false)
    {
        var chosen=Available;
        if(!Online || session!=null || busy || scanning || suspending) return;
        busy=true;failed=null; UpdateUi();
        Streamer? pending=null;
        try {
            if(!await CoordinateStart(tone)){
                RestoreOutput();
                return;
            }
            if(closing)return;
            Observe();
            var dest=config.Virtual?cableDevice:current;
            if(!tone && dest==null) throw new InvalidOperationException("所选输出不可用，请重新选择。");
            // Do not forward any unrelated audio during an isolated test.
            mixer.Clear();
            mixer.Incoming.Tune(config.Delay);
            pending=new Streamer(tone?null:dest?.Id,config.Delay,mixer:tone?null:mixer);
            foreach(var d in chosen) pending.Adjust(d.Id,config.Trim(d));
            var report=await pending.Connect(chosen.Select(s=>s.Id).ToArray(),config.Delay);
            if(!report.Receivers.Any(r=>r.Streaming)) throw new InvalidOperationException("音箱尚未就绪，请停止其他投送后重试。");
            if(!tone && config.Virtual){
                config.Route(dest!);
                if(Devices.Default()?.Id!=dest!.Id) throw new InvalidOperationException("Windows 未能选择虚拟声卡。");
            }
            if(!tone && !config.Virtual && Devices.Default()?.Id!=dest?.Id)
                throw new InvalidOperationException("连接时默认输出已更改，请重新开始投送。");
            session=pending;pending=null;
            joined.Clear();applied.Clear();reports.Clear();health.Clear();
            foreach(var d in chosen) joined.Add(d.Id);
            mix=new(config.Master is int m?SafeRestore(null,m):null);
            delayTicks=0;emptyTicks=0;
            lastDevice=dest?.Id;
            ShowStats(report);
            if(!tone && dest!=null)StartSystemVolume(dest.Id,session);
        } catch(Exception ex) {
            StopSystemVolume();
            failed=Nice(ex);
            pending??=session;
            session=null;joined.Clear();applied.Clear();reports.Clear();
            if(pending!=null) await Task.Run(pending.Dispose);
            RestoreOutput();
            if(!Visible) tray.ShowBalloonTip(5000,"投送未能开始",failed,ToolTipIcon.Warning);
        } finally {
            busy=false;UpdateUi();
            if(closing && !testing) ExitApp();
        }
    }
    void RestoreOutput()
    {
        try { config.Restore();Observe(); lastDevice=current?.Id; }
        catch { failed="请按 Win + Ctrl + V 切回原来的电脑扬声器。"; }
    }
    async Task Disconnect(string? error=null)
    {
        if(session==null || busy) return;
        busy=true;failed=error;UpdateUi();
        var old=session;
        bool endRelay=feeding || relayWindow.Session!="";
        TraceRoute($"stop relay={feeding} error={error!=null} closing={closing}");
        relayWindow.Clear();
        health.Clear();
        feeding=false;phoneStartedHost=false;
        session=null;joined.Clear();applied.Clear();reports.Clear();
        try { await Task.Run(old.Dispose); }
        catch(Exception ex) {failed=Nice(ex);}
        finally {
            StopSystemVolume();
            RestoreOutput();busy=false;UpdateUi();
            if(endRelay && link.Online) {
                link.Send(new{op="endRelay"});
                if(closing)await Task.Delay(200);
            }
            if(!Visible && failed!=null) tray.ShowBalloonTip(4500,"已停止投送",failed,ToolTipIcon.Info);
            if(closing && !testing) ExitApp();
        }
    }
    async Task Chimes()
    {
        if(busy || testing || !Online) return;
        testing=true;
        bool once=session==null;
        try {
            if(once) await Connect(true);
            if(session!=null) {
                UpdateUi();
                if(once) await Task.Delay(900);
                await session.TestSound();
                await Task.Delay(config.Delay+Math.Max(0,Available.Select(config.Trim).DefaultIfEmpty().Max())+700);
            }
        } catch(Exception ex){failed=Nice(ex);}
        finally {
            if(once && session!=null) await Disconnect(failed);
            testing=false;UpdateUi();
            if(closing) ExitApp();
        }
    }



    void ShowStats(Report report)
    {
        if(session==null) return;
        var before=reports.Values.Count(x=>x.Streaming);
        reports.Clear();
        foreach(var r in report.Receivers.Where(x=>joined.Contains(x.Ip))) {
            if(!health.TryGetValue(r.Ip,out var monitor))health[r.Ip]=monitor=new();
            var status=monitor.Observe(r,Environment.TickCount64);
            if(status!=Ownership.Normal)
                TraceRoute($"seize status={status} pcFrames={r.Written} timers={r.Timers} acks={r.Acks} relay={feeding} phoneDirect={Phone.Yes("direct")} peer={link.Online}");
            if(status==Ownership.Released) {
                health.Remove(r.Ip);
                if(joined.Count<=1) throw new InvalidOperationException("音箱通知接管且传输中断，已停投。请确认音箱空闲后重新选择。");
                session.Leave(r.Ip);
                joined.Remove(r.Ip);
                applied.Remove(r.Ip);
                config.Select(Selected.Where(s=>s.Id!=r.Ip));
                config.Save();DisplayList();
                failed="有一台音箱已被其他播放接管，其他房间继续播放。";
                continue;
            }
            reports[r.Ip]=r;
            if(r.Streaming && (!applied.TryGetValue(r.Ip,out var generation) || generation!=r.Reconnects)){
                applied[r.Ip]=r.Reconnects;
                var speaker=Selected.Find(s=>s.Id==r.Ip);
                if(!testing && speaker!=null && (config.SavedLevel(speaker)??config.Master) is int desired) {
                    int level=SafeRestore(speaker,desired);
                    if(r.Volume!=level) session.Volume(r.Ip,level,authorizedHigh.Contains(r.Ip));
                }
            }
        }
        var playing=reports.Values.Where(r=>r.Streaming).ToArray();
        if(playing.Length==0 && reports.Count>0 && reports.Values.All(r=>r.Phase=="failed"))
            throw new InvalidOperationException("所有音箱均已断开，请检查音箱回连设置。");
        if(before!=playing.Length) UpdateUi();else RenderLevels();
        ObservePlayback(playing);
        levelText.Text=$"48 kHz   ·   AAC   ·   {(session.Level>.0003?"有声音":"静音")}";
        if(!testing && failed==null) {
            info.Text=playing.Length<joined.Count
                ? $"播放中 {playing.Length}/{joined.Count} 台。如新设备无法加入，请在设置中允许所选音箱回连。"
                : $"已发送 {playing.Select(x=>x.Written).DefaultIfEmpty().Max():N0} 帧    ·    计时请求 {playing.Sum(x=>x.Timers):N0}    ·    重连 {playing.Sum(x=>x.Reconnects)}";
        }
        emptyTicks=playing.Length>0 && playing.All(r=>r.Written==0)?emptyTicks+1:0;
        if(emptyTicks>18) throw new InvalidOperationException("没有音频送达，请检查网络并重新连接。");
    }
    void Tick()
    {
        if(stop.WaitOne(0)) { ExitApp();return; }
        if(open.WaitOne(0)) ShowApp();
        LinkTick();
        if(busy || closing || !started || volumeDialog) return;
        try {
            tick++;
            if(session!=null) {
                meter.Signal=session.Level;
                meter.Invalidate();
                if(delayTicks>0 && --delayTicks==0) {
                    mixer.Incoming.Tune(config.Delay);
                    session.Delay(config.Delay);
                    Share();
                }
                if(tick%5==0 && !readingStats) _=RefreshStats(session);
            }
            if(testing || scanning || tick%5!=0) return;
            var oldVirtual=cableDevice;
            Observe();
            if(oldVirtual?.Id!=cableDevice?.Id) UpdateUi();
            if(lastDevice==current?.Id) return;
            lastDevice=current?.Id;
            if(session!=null) {
                if(config.Virtual) _=Disconnect();
                else if(current!=null) _=SwitchLoop(current.Id);
                else _=Disconnect("电脑音频输出已断开。");
                return;
            }
            UpdateUi();
            if(current?.IsCable==true && config.Follow && config.Virtual && Online) {
                config.Routed=true;config.Save();_=Connect();
            }
        } catch(Exception ex) {
            if(session!=null) _=Disconnect(Nice(ex));
            else {failed=Nice(ex);UpdateUi();}
        }
    }
    async Task RefreshStats(Streamer active)
    {
        readingStats=true;
        try {
            var snapshot=await Task.Run(active.Stats);
            if(session==active && !busy && !volumeDialog && !closing && !IsDisposed) ShowStats(snapshot);
        } catch(Exception ex) {
            if(session==active && !busy && !closing) await Disconnect(Nice(ex));
        } finally {readingStats=false;}
    }
    async Task SwitchLoop(string id)
    {
        // Restart capture on a different endpoint without routing any other application individually.
        await Disconnect();
        if(!closing && !IsDisposed && current?.Id==id) await Connect();
    }
}
