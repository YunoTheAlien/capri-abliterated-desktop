using System.Numerics;

namespace BlockPlacer.Gameplay;

// A receipt for one completed transfer. Never credit these quantities to a
// chest on arrival or restore. Only the nearby 3D view requests a footpath.
public sealed record CourierRun(Cell From,Cell To,Tile Item,int Count)
{
    // The walk takes its path's length: milliseconds on each leg (to the
    // pickup, to the drop, home). Null on old saves: two seconds each. The run
    // lasts the whole work cycles the walk needs, the courier waiting at home
    // for the rest. Done counts the cycles already walked; the courier takes
    // no new run until the walk ends.
    public int[]? Legs {get;init;}
    public int Done {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public int Cycles=>Legs is {Length:3} legs?Math.Max(1,(legs.Sum()+5999)/6000):1;
    [System.Text.Json.Serialization.JsonIgnore]
    public int Span=>Cycles*6000;
    int Bound(int n)=>Legs is {Length:3} legs?legs.Take(n).Sum():n*2000;
    public int Stage(int elapsed)=>elapsed<Bound(1)?0:elapsed<Bound(2)?1:2;
    public (int Start,int Length) LegTime(int stage)=>(Bound(stage),Math.Max(1,Bound(stage+1)-Bound(stage)));
    public (Cell Start,Cell End) Leg(VillageLot home)=>Leg(home,Done*6000+home.WorkTime);
    public (Cell Start,Cell End) Leg(VillageLot home,int elapsed)=>Stage(elapsed) switch{
        0=>(home.Front,From),1=>(From,To),_=>(To,home.Front)
    };
    internal int Walked=-1;
    internal Cell[]? Path;
    // Same trip, same walk; the drawn path is a cache and does not count.
    public bool Equals(CourierRun? other)=>other is not null && From==other.From && To==other.To && Item==other.Item &&
        Count==other.Count && Done==other.Done && (Legs??[]).SequenceEqual(other.Legs??[]);
    public override int GetHashCode()=>HashCode.Combine(From,To,Item,Count,Done);
}

public sealed partial class Valley
{
    // Work and stock advance on whole seconds. Between those pulses, use
    // the same clock's remainder for the walking pose of an awake courier.
    // The lot's own clock in this work cycle.
    public int CourierTime(VillageLot home)=>Math.Min(5999,home.WorkTime+(home.Awake?interval:0));
    // Time along one run's whole walk, which may span several cycles.
    public int CourierTime(VillageLot home,CourierRun run)=>Math.Min(run.Span-1,run.Done*6000+home.WorkTime+(home.Awake?interval:0));
    // On the middle leg a courier carries the parcel.
    public bool Carrying(VillageLot home,CourierRun run)=>run.Stage(CourierTime(home,run))==1;
    const int CourierStepMs=250; // about a walking player's pace
    // Each leg costs its path's length in time, at least the old two seconds.
    // With no path (or past the rescue distance) the straight distance counts.
    int[] CourierLegs(VillageLot home,Cell from,Cell to,int id){
        int Leg(Cell a,Cell b){
            int steps=InRange(a,b,RescueDistance) && CourierPath(home,a,b,id) is {Length:>1} path?path.Length-1:
                (int)MathF.Ceiling(MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z)));
            return Math.Max(2000,steps*CourierStepMs);
        }
        return [Leg(home.Front,from),Leg(from,to),Leg(to,home.Front)];
    }
    // Never cut through another lot. An unfinished site takes supplies
    // just outside its frontage while its footprint is still closed.
    public (Vector3 Centre,double Angle)? CourierPose(VillageLot home,Tenant worker){
        if(DeliveryFor(home,worker) is not {} run)return null;
        int elapsed=CourierTime(home,run);
        var (from,to)=run.Leg(home,elapsed);
        var stage=run.Stage(elapsed);
        var (legStart,legLength)=run.LegTime(stage);
        var id=worker.Look+1;
        bool Clear(Cell p)=>CourierLane(p,from,to,id);
        Cell[]? Find()=>CourierPath(home,from,to,id);
        // A leg past the rescue distance is not walked. The courier stands at
        // the target sign until the leg ends.
        bool far=!InRange(from,to,RescueDistance);
        if(run.Walked!=stage){
            run.Path=far?null:Find();run.Walked=stage;
        }
        // Check the next stride before drawing. An edit can block a street
        // after dispatch. Try a detour once, then stand at the target sign.
        for(int attempt=0;attempt<2 && run.Path is {Length:>1} path;attempt++){
            float progress=Math.Clamp((elapsed-legStart)/(float)legLength,0,1)*(path.Length-1);
            if(progress>=path.Length-1)progress=path.Length-1.001f;
            int i=(int)progress;
            var a=path[i];var b=path[i+1];
            if(Clear(a) && Clear(b) && ClearStep(a,b,id))
                return (ResidentWalk.Stride(a,b,progress-i),Math.Atan2(b.X-a.X,b.Z-a.Z)*180/Math.PI);
            run.Path=attempt==0?Find():null;
        }
        if(Lot(to) is {} target && SignLanding(target,id) is {} landing)return (landing.Centre,0);
        var wait=CourierPorch(from);
        return (Clear(wait)?wait.Centre:home.Front.Centre,0);
    }
    Cell CourierPorch(Cell front)=>Lot(front) is {Phase:not BuildPhase.Open}?
        StreetHeight(front+new Cell(0,0,1)):front;
    bool CourierLane(Cell p,Cell from,Cell to,int id)=>
        (Lot(p) is not {} site || site.Front==p && (p==from || p==to)) && StreetLanding(p,id);
    Cell[]? CourierPath(VillageLot home,Cell from,Cell to,int id){
        bool Clear(Cell p)=>CourierLane(p,from,to,id);
        var town=VillageOf(home);
        var start=CourierPorch(from);var end=CourierPorch(to);
        if(start==end || town.Arrival==null && town.Available.Count==0)
            return StreetWalk(start,end,id,Clear,136);
        // Sample occupied meeting places once per leg, outside the
        // path search. The centre has just one exit through its plot.
        var occupied=new HashSet<Cell>();
        foreach(var resident in town.Available)
            if(BetweenJobs(town,resident,home.Front.Centre) is {} at)occupied.Add(at);
        if(town.Arrival!=null && town.Manager!=null){
            var guest=town.Centre+new Cell(0,0,1);
            occupied.Add(guest);
            if((start==town.Centre || end==town.Centre) && Clear(guest)){
                var apron=StreetHeight(guest+new Cell(0,0,1));
                if(ClearStep(guest,apron,id)){
                    if(start==town.Centre)start=apron;
                    if(end==town.Centre)end=apron;
                }
            }
        }
        return StreetWalk(start,end,id,p=>!occupied.Contains(p) && Clear(p),136);
    }
}
