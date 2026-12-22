using System.Reflection;
namespace CozyTing;

// Exercise the production form in memory. It is never shown and no discovery is started.
internal static class LayoutCheck
{
    public static int Run()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var stop=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var open=new EventWaitHandle(false,EventResetMode.AutoReset);
        var a=new Speaker("127.0.0.2","Xiaomi 智能家庭屏 10","客厅");
        var b=new Speaker("127.0.0.3","Xiaomi 智能家庭屏 10","卧室");
        var config=new Settings {Master=45};
        config.Select([a,b]);
        config.SaveLevel(a,45);config.SaveLevel(b,30);
        config.SetTrim(b,120);
        config.Save();
        using var form=new MainForm(stop,open,false);
        var hwnd=form.Handle;
        const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        var formType=typeof(MainForm);
        T Field<T>(string name)=>(T)formType.GetField(name,hidden)!.GetValue(form)!;
        void Call(string method,params object?[] args)=>formType.GetMethod(method,hidden)!.Invoke(form,args);
        Field<List<Speaker>>("destinations").AddRange([a,b]);
        Call("Observe");Call("DisplayList");Call("UpdateUi");
        var lines=Field<List<SpeakerLine>>("lines");
        if(lines.Count!=2 || !lines.All(l=>l.Pick.Checked)) throw new InvalidOperationException("Selection");
        var list=Field<Panel>("list");
        if(lines.Any(l=>l.Bottom>list.ClientSize.Height || l.Right>list.ClientSize.Width))
            throw new InvalidOperationException("Room list does not fit");
        int Dip(int value)=>(int)Math.Round(value*form.DeviceDpi/96d);
        Call("FitWorkspace",new Rectangle(0,0,Dip(1920),Dip(1200)));
        using var image=new Bitmap(form.Width,form.Height);
        static void Realize(Control parent){
            _=parent.Handle;
            foreach(Control c in parent.Controls) Realize(c);
        }
        Realize(form);
        var preset=Field<ComboBox>("preset");
        var delay=Field<NumericUpDown>("delay");
        foreach(var ms in new[]{800,250,150,50,400}){
            delay.Value=ms;
            if(preset.SelectedIndex!=PlaybackDelay.Preset(ms) || string.IsNullOrWhiteSpace(preset.Text) ||
               preset.Bounds.IntersectsWith(delay.Bounds)) throw new InvalidOperationException("Delay controls");
        }
        Console.WriteLine("PASS delay presets follow custom input and fit in the desktop panel");
        form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
        // DrawToBitmap skips the selected text for native drop-downs on a hidden form.
        // Use the control's real value and metrics in the off-screen test preview.
        using(var g=Graphics.FromImage(image)){
            var origin=preset.PointToScreen(Point.Empty);
            var area=new Rectangle(origin.X-form.Left+Dip(4),origin.Y-form.Top+2,
                preset.Width-SystemInformation.VerticalScrollBarWidth-Dip(9),preset.Height-4);
            TextRenderer.DrawText(g,preset.Text,preset.Font,area,preset.ForeColor,preset.BackColor,
                TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
        }
        image.Save(Path.Combine(Settings.Folder,"layout.png"));
        var collaboration=Field<LinkPanel>("linkView");
        var desktop=Field<Panel>("desktop");
        var columns=Field<FlowLayoutPanel>("columns");
        if(collaboration.Parent!=columns || desktop.Parent!=columns || collaboration.Left<desktop.Right ||
            collaboration.Top!=desktop.Top || collaboration.Right>form.ClientSize.Width || collaboration.Bottom>form.ClientSize.Height)
            throw new InvalidOperationException($"Desktop must contain both panels: {desktop.Bounds} {collaboration.Bounds} {form.ClientSize}");
        var tiles=(ActionButton[])typeof(LinkPanel).GetField("choices",hidden)!.GetValue(collaboration)!;
        if(tiles.Length!=4 || tiles.Any(t=>t.Left<0 || t.Right>t.Parent!.ClientSize.Width ||
            t.Bottom>t.Parent.ClientSize.Height || tiles.Any(k=>k!=t && k.Bounds.IntersectsWith(t.Bounds))))
            throw new InvalidOperationException("Route buttons");
        var phone=collaboration.Controls.OfType<Card>().Single(c=>c.AccessibleName=="遥控手机");
        var playback=phone.Controls.OfType<ActionButton>().OrderBy(b=>b.Left).ToArray();
        if(!playback.Select(b=>b.Text).SequenceEqual(["上一曲","播放 / 暂停","下一曲"]) ||
            playback.Max(b=>b.Width)-playback.Min(b=>b.Width)>1 || playback.Last().Right>phone.ClientSize.Width ||
            playback.Any(b=>playback.Any(other=>other!=b && other.Bounds.IntersectsWith(b.Bounds))))
            throw new InvalidOperationException("Phone player actions");
        Console.WriteLine("PASS remote phone has three equal media keys and no duplicate cast actions");
        if(!tiles.Select(t=>t.AccessibleName).SequenceEqual(new[]{
            "双端投送 · 手机和电脑到音箱","仅电脑投送 · 手机本机播放","仅手机投送 · 电脑本机播放","各自本地 · 停止音箱投送"}))
            throw new InvalidOperationException("Home route wording changed");
        var tray=Field<ContextMenuStrip>("menu");
        if(Field<NotifyIcon>("tray").Visible)throw new InvalidOperationException("Test tray entry");
        Console.WriteLine("PASS layout checks do not register a notification icon");
        foreach(var connected in new[]{true,false}){
            Call("RefreshTray",connected);
            var trayRoutes=tray.Items.OfType<ToolStripMenuItem>().Where(x=>x.Tag!=null && x.Available).ToList();
            if(trayRoutes.Count!=(connected?4:2) || trayRoutes.Any(r=>(r.Tag is OutputChoice)!=connected))
                throw new InvalidOperationException("Wrong tray entries");
            Console.WriteLine("PASS tray and home choices, connected="+connected);
        }
        if(list.Height<Dip(260) || desktop.Controls.OfType<Card>().Any(x=>x.Controls.OfType<ActionButton>()
           .Any(b=>b.Text is "虚拟声卡" or "系统回环")))throw new InvalidOperationException("Desktop not simplified");
        Console.WriteLine("PASS one-line output and expanded room list");
        using(var prefsWindow=new MainForm.PreferencesWindow(form)){
            Realize(prefsWindow);
            var content=prefsWindow.Controls.OfType<Panel>().Single();
            var tabs=new[]{"常规","音频","音量与保护","高级设置","关于"};
            for(int i=0;i<tabs.Length;i++){
                prefsWindow.Navigate(i);
                var page=content.Controls.OfType<Card>().First();
                if(page.AccessibleName!=tabs[i] || page.Bottom>content.Height || page.Right>content.Width ||
                    page.Controls.OfType<Control>().Any(c=>c.Bottom>page.Height || c.Right>page.Width))
                    throw new InvalidOperationException("Settings layout "+tabs[i]);
                using var preview=new Bitmap(prefsWindow.Width,prefsWindow.Height);
                prefsWindow.DrawToBitmap(preview,new Rectangle(Point.Empty,preview.Size));
                preview.Save(Path.Combine(Settings.Folder,$"settings-{i}.png"));
                Console.WriteLine("PASS settings "+i);
            }
            prefsWindow.Navigate(1);
            var radios=content.Controls.OfType<Card>().First().Controls.OfType<RadioButton>().OrderBy(r=>r.Top).ToArray();
            if(radios.Length!=3 || !radios[0].Checked)throw new Exception("capture defaults");
            radios[2].Checked=true;
            if(Settings.Load().Capture!=CapturePreference.Loopback)throw new Exception("save");
            radios[0].Checked=true;
            if(Settings.Load().Capture!=CapturePreference.Automatic)throw new Exception("restore");
            Console.WriteLine("PASS settings persist automatic and loopback choice");
        }
        using var snapshot=new Bitmap(collaboration.Width,collaboration.Height);
        collaboration.DrawToBitmap(snapshot,new Rectangle(Point.Empty,snapshot.Size));
        snapshot.Save(Path.Combine(Settings.Folder,"link-panel.png"));
        Console.WriteLine("PASS four distinct output buttons embedded in main window");
        foreach (var area in new[]{new Rectangle(0,0,Dip(960),Dip(660)),new Rectangle(0,0,Dip(1366),Dip(720)),new Rectangle(0,0,Dip(1920),Dip(1040))}) {
            Call("FitWorkspace",area);
            columns.PerformLayout();
            if(!area.Contains(form.Bounds) || desktop.Bounds.IntersectsWith(collaboration.Bounds) ||
                (area.Width<Dip(1000) && collaboration.Top<desktop.Bottom) ||
                (area.Width>Dip(1200) && collaboration.Left<desktop.Right) ||
                (collaboration.Bottom>columns.ClientSize.Height && columns.DisplayRectangle.Height<collaboration.Bottom))
                throw new InvalidOperationException($"Panel overflow in {area} {form.Bounds} {desktop.Bounds} {collaboration.Bounds} {columns.DisplayRectangle}");
            Console.WriteLine($"PASS screen {area.Size} stacked={collaboration.Top>=desktop.Bottom}");
        }
        lines[1].Pick.Checked=false;
        if(Settings.Load().Targets?.Count!=1) throw new InvalidOperationException("Uncheck");
        lines[1].Pick.Checked=true;
        Call("ChangeVolume",null,42);
        Call("ChangeVolume",b.Id,27);
        var prefs=Settings.Load();
        if(prefs.Master!=42 || prefs.SavedLevel(a)!=42 || prefs.SavedLevel(b)!=27 || prefs.Trim(b)!=120)
            throw new InvalidOperationException("Room edits");
        Call("ChangeVolume",null,38);
        prefs=Settings.Load();
        if(prefs.Targets?.Count!=2 || prefs.SavedLevel(a)!=38 || prefs.SavedLevel(b)!=38)
            throw new InvalidOperationException("Master");
        Console.WriteLine("PASS form layout, multi-select, per-room edit, independent timing and second master change");
        return 0;
    }
}
