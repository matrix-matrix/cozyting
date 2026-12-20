using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;
using System.ComponentModel;

namespace CozyTing;

internal static class Maintenance
{
    const string ToolPath=@"Software\CozyTing.Windows";
    public static bool Network(string? ip,bool phone=false)
    {
        if(ip!=null) ip=string.Join(",",MiPlay.Members(ip.Split(',')));
        var p=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
            UseShellExecute=true, Verb="runas", WindowStyle=ProcessWindowStyle.Hidden,
            WorkingDirectory=AppContext.BaseDirectory
        };
        p.ArgumentList.Add("-NoProfile");
        p.ArgumentList.Add("-NonInteractive");
        p.ArgumentList.Add("-File");
        p.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"Network.ps1"));
        if(ip==null) p.ArgumentList.Add(phone?"-RemovePhone":"-Cleanup");
        else{ p.ArgumentList.Add(phone?"-Phone":"-Speaker");p.ArgumentList.Add(ip); }
        using var task=Process.Start(p)!;
        task.WaitForExit();
        return task.ExitCode==0;
    }

    static bool HasRules()
    {
        using var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules");
        if(k==null) return false;
        string app="|App="+Environment.ProcessPath+"|";
        return k.GetValueNames().Any(name=>(name.StartsWith("CozyTing.Windows.") || name.Contains("Query User",StringComparison.OrdinalIgnoreCase))
            && k.GetValue(name) is string text && text.Contains(app,StringComparison.OrdinalIgnoreCase));
    }

    public static void Driver(bool uninstall)
    {
        try {
            using var key=Registry.CurrentUser.OpenSubKey(ToolPath);
            string? file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"VB","CABLE","VBCABLE_Setup_x64.exe");
            if(!File.Exists(file)) file=key?.GetValue("DriverTool") as string;
            bool trusted=false;
            if(file!=null && File.Exists(file) && Path.GetFileName(file).Equals("VBCABLE_Setup_x64.exe",StringComparison.OrdinalIgnoreCase)){
                using var source=File.OpenRead(file);
                trusted=Convert.ToHexString(SHA256.HashData(source))=="734C35DFA6D98F48782A451633CEB471166EC70D60482FD89A1123D0EE3C4F41";
            }
            bool installed=Devices.Active().Any(d=>d.IsCable);
            if(uninstall && !installed) return;
            string action=installed?"Remove Driver":"Install Driver";
            var message=installed?"VB-CABLE 是共享虚拟声卡，其他程序也可能依赖它。移除会影响这些程序。":"VB-CABLE 为独立的第三方虚拟声卡，需要管理员权限。";
            if(!trusted) {
                MessageBox.Show(message+$"\n\n请解压原厂 VB-CABLE 压缩包，以管理员身份打开 VBCABLE_Setup_x64.exe，点击 {action}。","虚拟声卡管理");
                return;
            }
            string next=installed?"要打开原厂工具来移除声卡吗？选择“否”将保留声卡。":"要打开单独的原厂安装工具吗？";
            if(MessageBox.Show(message+$"\n\n{next}\n请在原厂窗口点击 {action}，并按提示决定重启时间。","VB-CABLE",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            using var helper=Process.Start(new ProcessStartInfo(file!) {UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(file!)!});
        } catch(Win32Exception w) when(w.NativeErrorCode==1223) {}
        catch(Exception ex) {MessageBox.Show(ex.Message,"虚拟声卡管理");}
    }

    public static void Uninstall()
    {
        try {
            if(HasRules()) {
                var yes=MessageBox.Show("要一并清理此程序的 Windows 防火墙规则吗？需要确认一次管理员请求。","窝爱听卸载",MessageBoxButtons.YesNo,MessageBoxIcon.Question);
                if(yes==DialogResult.Yes && !Network(null)) MessageBox.Show("网络规则未清理，请在高级防火墙中检查 CozyTing 的规则。");
            }
        } catch { MessageBox.Show("网络规则可能保留，请在高级防火墙中检查 CozyTing 的规则。"); }
        Driver(true);
    }
}
