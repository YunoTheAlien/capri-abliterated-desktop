using System.Diagnostics;

namespace BlockPlacer.Gameplay;

// Time totals per named system, off unless a check or the counter view turns them on.
public static class Probe
{
    public sealed class Meter(string name)
    {
        public string Name=>name;
        public long Calls {get;internal set;}
        public double Total {get;internal set;}
        public double Worst {get;internal set;}
    }
    static readonly Dictionary<string,Meter> meters=[];
    public static bool On {get;set;}
    public static long Begin()=>On?Stopwatch.GetTimestamp():0;
    public static void End(string name,long start){
        if(!On || start==0)return;
        double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if(!meters.TryGetValue(name,out var m))meters[name]=m=new(name);
        m.Calls++;m.Total+=ms;
        if(ms>m.Worst)m.Worst=ms;
    }
    public static IReadOnlyCollection<Meter> Read()=>meters.Values;
    public static void Reset()=>meters.Clear();
}
