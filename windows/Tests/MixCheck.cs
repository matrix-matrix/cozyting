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
        var once = new Remote("test","streaming",null,["123ms seize=2"],40,40,140,20,10,1,0,0);
        var guard = new StreamHealth();
        Check(guard.Observe(once,100)==Ownership.Checking,"one seize is not a disconnect");
        Check(guard.Observe(once with {Written=190,Timers=15},1650)==Ownership.Continuing,"advancing clock and media retain session");
        Check(guard.Observe(once with {Written=250,Timers=21},4600)==Ownership.Normal,"history cannot trigger the same event again");
        Check(guard.Observe(once with {Notifies=["700ms seize=2"]},5000)==Ownership.Checking,"new seize has a new window");
        Check(guard.Observe(once with {Notifies=["700ms seize=2"],Phase="reconnecting"},5400)==Ownership.Released,"stop before reconnecting into a takeover");
        var noClock=new StreamHealth();
        noClock.Observe(once,0);
        Check(noClock.Observe(once with {Written=400},3000)==Ownership.Released,"writes alone cannot prove a live receiver");
        var slow=new StreamHealth();
        slow.Observe(once with {Timers=0},0);
        Check(slow.Observe(once with {Timers=0,Written=321},4100)==Ownership.Checking,"allow a heartbeat on a non-timer speaker");
        Check(slow.Observe(once with {Timers=0,Written=385,Acks=21},5300)==Ownership.Continuing,"heartbeats can confirm continued playback");
        var clear=new StreamHealth();clear.Observe(once,0);
        Check(clear.Observe(once with {Notifies=["123ms seize=2","510ms seize=0"]},2800)==Ownership.Normal,"new clear supersedes stale indication");
        var relay=new RelayWindow();
        relay.Join();var token=relay.Session;
        relay.Lost(0);
        Check(!relay.Resume("another",1200,true,true),"stale mix cannot attach");
        Check(!relay.Resume(token,2200,false,true),"stopped host cannot be restarted by a reconnect");
        Check(!relay.Resume(token,2600,true,false),"revoked permission refuses reconnect");
        Check(relay.Resume(token,6000,true,true),"existing mix survives a six second gap");
        Check(!relay.Resume(token,6500,true,true),"resume is one-shot");
        relay.Lost(8000);
        Check(!relay.Resume(token,24500,true,true),"expired mix cannot be revived");
        relay.Clear();Check(!relay.Resume(token,8500,true,true),"handoff clears the resume window");
        for(int i=0;i<4;i++)Check(PlaybackDelay.Preset(PlaybackDelay.Value(i))==i,"preset round trip "+i);
        Check(PlaybackDelay.Value(3)==150 && PlaybackDelay.Preset(50)==4 && PlaybackDelay.Blocks(150)==2,"ultra low delay and custom range");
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
        var fast=new NetworkAudio();fast.Tune(150);
        fast.Push(frame);fast.Read(f);
        Check(f.All(v=>v==0),"ultra waits for a second block");
        fast.Push(frame);fast.Read(f);
        Check(f.All(v=>Math.Abs(v-.5f)<.001f),"ultra starts with two blocks");
        fast.Tune(250);
        Check(fast.Buffered>0 && fast.TargetMs==64,"retune retains queued audio");
        fast.Read(f);
        Check(f.All(v=>Math.Abs(v-.5f)<.001f),"no forced silent block when changing preset");
        fast.Read(f);
        Check(fast.Underruns==1 && fast.TargetMs==85 && fast.WaitMs==-1,"starvation grows the phone buffer only");
        for(int i=0;i<3;i++)fast.Push(frame);
        fast.Read(f);Check(f.All(v=>v==0),"wait for the adaptive buffer");
        fast.Push(frame);fast.Read(f);
        Check(f.All(v=>Math.Abs(v-.5f)<.001f),"speech resumes after jitter");
        for(int i=0;i<2200;i++){fast.Push(frame);fast.Read(f);}
        Check(fast.TargetMs==64 && fast.Underruns==1,"stable audio relaxes extra buffering");
        for(int i=0;i<6;i++){
            for(int k=0;k<7;k++)fast.Push(frame);
            for(int k=0;k<14;k++)fast.Read(f);
        }
        Check(fast.TargetMs==128,"repeated jitter has a bounded wait");
        fast.Clear();Check(fast.Buffered==0 && fast.WaitMs<0 && fast.TargetMs==64,"new session resets adaptive buffer");
        fast.Tune(150);
        fast.Push(frame);fast.Push(frame);fast.Read(f);fast.Read(f);
        long prior=fast.Underruns;
        fast.Push(frame.AsSpan(0,frame.Length-32));fast.Read(f);
        Check(fast.Underruns==prior && f.All(v=>Math.Abs(v-.5f)<.001f),"short clock-adjusted block still plays");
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
