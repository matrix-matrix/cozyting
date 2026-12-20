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
        using var image=new Bitmap(form.Width,form.Height);
        static void Realize(Control parent){
            _=parent.Handle;
            foreach(Control c in parent.Controls) Realize(c);
        }
        Realize(form);
        form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
        image.Save(Path.Combine(Settings.Folder,"layout.png"));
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
