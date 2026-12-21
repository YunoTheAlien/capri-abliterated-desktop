using System.Numerics;

namespace BlockPlacer.Gameplay;

// A receipt for one completed transfer. Never credit these quantities to a
// chest on arrival or restore. Only the nearby 3D view requests a footpath.
public sealed record CourierRun(Cell From,Cell To,Tile Item,int Count)
{
    public (Cell Start,Cell End) Leg(VillageLot home)=>Leg(home,home.WorkTime);
    public (Cell Start,Cell End) Leg(VillageLot home,int elapsed)=>elapsed switch{
        <2000=>(home.Front,From),<4000=>(From,To),_=>(To,home.Front)
    };
    internal int Stage=-1;
    internal Cell[]? Path;
}

public sealed partial class Valley
{
    // Work and stock advance on whole seconds. Between those pulses, use
    // the same clock's remainder for the walking pose of an awake courier.
    public int CourierTime(VillageLot home)=>Math.Min(5999,home.WorkTime+(home.Awake?interval:0));
    // Never cut through another lot. An unfinished site takes supplies
    // just outside its frontage while its footprint is still closed.
    public (Vector3 Centre,double Angle)? CourierPose(VillageLot home,Tenant worker){
        if(DeliveryFor(home,worker) is not {} run)return null;
        int elapsed=CourierTime(home);
        var (from,to)=run.Leg(home,elapsed);
        var stage=elapsed/2000;
        var id=worker.Look+1;
        bool Clear(Cell p)=>CourierLane(p,from,to,id);
        Cell[]? Find()=>CourierPath(home,from,to,id);
        if(run.Stage!=stage){
            run.Path=Find();run.Stage=stage;
        }
        // Check the next stride before drawing. An edit can block a street
        // after dispatch. Try a detour once, then wait at the porch.
        for(int attempt=0;attempt<2 && run.Path is {Length:>1} path;attempt++){
            float progress=elapsed%2000*(path.Length-1)/2000f;
            int i=(int)progress;
            var a=path[i];var b=path[i+1];
            if(Clear(a) && Clear(b) && ClearStep(a,b,id))
                return (ResidentWalk.Stride(a,b,progress-i),Math.Atan2(b.X-a.X,b.Z-a.Z)*180/Math.PI);
            run.Path=attempt==0?Find():null;
        }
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
