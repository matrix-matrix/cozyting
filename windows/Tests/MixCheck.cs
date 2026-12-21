using System.Net;
using System.Runtime.InteropServices;
using System.Text;
namespace CozyTing;

internal static class MixCheck
{
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine($"PASS {name}");
    }
    public static int Run(){
        Check(LinkedRoutes.CanRelease(8,8,OutputChoice.Computer,OutputChoice.Phone,true,false),"matching phone release");
        Check(!LinkedRoutes.CanRelease(8,7,OutputChoice.Computer,OutputChoice.Phone,true,false),"stale release");
        Check(!LinkedRoutes.CanRelease(0,0,OutputChoice.Computer,OutputChoice.Phone,true,false),"no transaction");
        Check(!LinkedRoutes.CanRelease(8,8,OutputChoice.Computer,OutputChoice.Both,true,false),"mix never releases PC");
        Check(!LinkedRoutes.CanRelease(8,8,OutputChoice.Computer,OutputChoice.Phone,false,false),"revoked release");
        Check(!LinkedRoutes.CanRelease(8,8,OutputChoice.Computer,OutputChoice.Phone,true,true),"busy release");
        Check(LinkedRoutes.Failure("projection")!=null && LinkedRoutes.Failure("ok")==null,"projection consent feedback");
        Check(RoutePolicy.Current(false,false,false,false)==OutputChoice.Local,"local output");
        Check(RoutePolicy.Current(true,false,false,false)==OutputChoice.Phone,"phone output");
        Check(RoutePolicy.Current(false,false,true,false)==OutputChoice.Computer,"PC output");
        Check(RoutePolicy.Current(false,true,true,true)==OutputChoice.Both,"dual output");
        Check(RoutePolicy.Current(false,true,true,false)==null,"pending mix not shown as active");
        Check(!RoutePolicy.StopOnLeave("pc",true,true,true,true),"silent PC kept after explicit switch");
        Check(RoutePolicy.StopOnLeave("local",true,false,true,false),"both local stops even a non-silent PC");
        Check(!RoutePolicy.StopOnLeave("local",false,false,true,false),"denied host control respected");
        Check(RoutePolicy.StopOnLeave("",true,true,true,true),"legacy quiet host cleanup");
        var choices=new[]{OutputChoice.Both,OutputChoice.Computer,OutputChoice.Phone,OutputChoice.Local};
        var expected=new RouteStep[,]{
            { RouteStep.None,RouteStep.DropPhone,RouteStep.HandBack,RouteStep.StopBoth },
            { RouteStep.InviteMix,RouteStep.None,RouteStep.InvitePhone,RouteStep.StopComputer },
            { RouteStep.InviteMix,RouteStep.YieldComputer,RouteStep.None,RouteStep.StopPhone },
            { RouteStep.InviteMix,RouteStep.StartComputer,RouteStep.InvitePhone,RouteStep.None }
        };
        for(int i=0;i<4;i++)for(int k=0;k<4;k++)
            Check(RoutePolicy.Next(choices[i],choices[k])==expected[i,k],$"route {choices[i]} to {choices[k]}");
        var net=new NetworkAudio();
        var f=new float[Aac.Samples];
        var pcm=new short[Aac.Samples];
        Array.Fill(pcm,(short)16384);
        byte[] frame=MemoryMarshal.AsBytes(pcm.AsSpan()).ToArray();
        net.Push(frame);net.Read(f);
        Check(f.All(v=>v==0) && net.Buffered==21,"network prebuffer");
        for(int i=0;i<25;i++)net.Push(frame);
        Check(net.Buffered<=342 && net.Trims>0,"bounded jitter queue");
        net.Read(f);Check(f.All(v=>Math.Abs(v-.5f)<.001f),"network stereo decode");
        net.Clear();
        var m=new AudioMix{Enabled=true};
        var options=new LinkSettings{Pc=50,Phone=70,Limit=true};
        m.Set(options);
        for(int i=0;i<4;i++)m.Incoming.Push(frame);
        Array.Fill(f,.2f);m.Process(f);
        Check(Math.Abs(f[100]-.45f)<.0001f && m.Both==1,"two source gain sum");
        options.Pc=100;options.Phone=100;
        m.Set(options);
        Array.Fill(f,1f);m.Process(f);
        Check(f.All(v=>v<=.961f && v>.9f),"sum limiter");
        options.Duck=true;m.Set(options);
        for(int i=0;i<48;i++){
            m.Incoming.Push(frame);Array.Fill(f,.03f);m.Process(f);
        }
        Check(m.BackgroundGain is >.31f and <.33f,"automatic background reduction");
        for(int i=0;i<120;i++){Array.Fill(f,.03f);m.Process(f);}
        Check(m.BackgroundGain>.99f,"smooth recovery from ducking");
        m.Clear();options.Duck=false;options.PcDelay=15;options.PhoneDelay=0;m.Set(options);
        Array.Clear(f);f[0]=.25f;m.Process(f);
        Check(f[0]==0 && f[1440]==.25f,"15ms PC offset");
        m.Clear();options.PcDelay=0;options.PhoneDelay=10;m.Set(options);
        for(int i=0;i<4;i++)m.Incoming.Push(frame);
        Array.Clear(f);f[0]=.2f;m.Process(f);
        Check(f[0]==.2f && f[959]==0 && f[960]==.5f,"10ms independent phone offset");
        string challenge=new('A',24);
        byte[] reply=Encoding.UTF8.GetBytes($"CozyTingPhone/1 {challenge} Test handset");
        Check(FindPhone.Parse(reply,challenge,IPAddress.Parse("10.1.2.3"))?.Name=="Test handset","matching discovery response");
        Check(FindPhone.Parse(reply,"other",IPAddress.Parse("10.1.2.3"))==null,"stale discovery response ignored");
        Check(FindPhone.Parse(reply,challenge,IPAddress.Parse("192.0.2.2"))==null,"non-private peer excluded");
        return 0;
    }
}
