namespace CozyTing;

internal record RoomDelay(Speaker Device,int Ms);
internal record RoomLevel(Speaker Device,int Volume);

internal static class RoomSelection
{
    // Prefer the exact device. After a DHCP change, reuse a room only when unambiguous.
    public static void Match(Settings prefs, IReadOnlyList<Speaker> online)
    {
        if(prefs.Targets==null) {
            if(online.Count>0) prefs.Select(online.Take(1));
            return;
        }
        var mapped=new List<Speaker>();
        foreach(var old in prefs.Targets) {
            var same=online.Where(d=>d.Name==old.Name && d.Room==old.Room).ToList();
            var found=same.Find(d=>d.Id==old.Id);
            if(found==null && same.Count==1 && prefs.Targets.Count(d=>d.Name==old.Name && d.Room==old.Room)==1)
                found=same[0];
            if(found==null) { mapped.Add(old);continue; }
            if(found.Id!=old.Id && prefs.Corrections.Any(c=>c.Device.Id==old.Id && c.Device.Name==old.Name)) {
                int v=prefs.Trim(old);
                prefs.SetTrim(old,0);
                prefs.SetTrim(found,v);
            }
            if(found.Id!=old.Id && prefs.SavedLevel(old) is int volume) {
                prefs.Volumes.RemoveAll(v=>v.Device.Id==old.Id);
                prefs.SaveLevel(found,volume);
            }
            mapped.Add(found);
        }
        prefs.Select(mapped);
    }
}

internal record Gain(string Ip,int From,int To)
{
    public bool Crosses(bool enabled,int threshold) => MiPlay.NeedsConfirmation(enabled,threshold,From,To);
}


// Mirrors the Android controls. A master operation sends one group command and
// overwrites all selected levels. A per-room operation never changes the master.
internal sealed class RoomMix(int? initial=null)
{
    readonly Dictionary<string,(int Level,long Until)> pending=new();
    readonly Dictionary<string,int> levels=new();
    public IReadOnlyDictionary<string,int> Levels=>levels;
    public int? Master {get;private set;}=initial;
    public void Update(IEnumerable<Remote> devices)
        => Load(devices.Where(r=>r.Streaming && r.Volume.HasValue).Select(r=>(r.Ip,r.Volume!.Value)));
    public void Load(IEnumerable<(string Ip,int Volume)> devices)
    {
        levels.Clear();
        foreach(var r in devices){
            int v=Math.Clamp(r.Volume,0,100);
            if(pending.TryGetValue(r.Ip,out var p) && p.Until>Environment.TickCount64 && p.Level!=v)
                v=p.Level;
            else pending.Remove(r.Ip);
            levels[r.Ip]=v;
        }
        foreach(var id in pending.Keys.Except(levels.Keys).ToArray()) pending.Remove(id);
        if(levels.Count!=0) Master??=levels.Values.First();
    }
    public bool Apply(string? ip,int target,bool protect,int threshold,
        Func<Gain[],bool> approve,Func<string,int,bool,int> send)
    {
        target=Math.Clamp(target,0,100);
        var changes=levels.Where(kv=>ip==null || ip==kv.Key).Select(kv=>new Gain(kv.Key,kv.Value,target)).ToArray();
        if(changes.Length==0) return false;
        var high=changes.Where(c=>c.Crosses(protect,threshold)).ToArray();
        bool groupCross=ip==null && MiPlay.NeedsConfirmation(protect,threshold,Master??0,target);
        if((groupCross || high.Length!=0) && !approve(high.Length==0?changes:high)) return false;
        // The engine may not yet know the initial levels reported by a receiver.
        // Only authorize above-threshold commands after the full crossing check.
        int applied=send(ip??"",target,protect && target>threshold);
        foreach(var g in changes) {
            levels[g.Ip]=applied;
            pending[g.Ip]=(applied,Environment.TickCount64+2400);
        }
        if(ip==null) Master=applied;
        return true;
    }
}
