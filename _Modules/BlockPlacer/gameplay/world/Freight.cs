using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct Guide(float X,float Y,float Z,float Dx=0,float Dy=0,float Dz=0){
        public Guide(Vector3 p):this(p.X,p.Y,p.Z){}
        public Vector3 Point()=>new(X,Y,Z);
        public Vector3 Tangent()=>new(Dx,Dy,Dz);
    }
    public sealed record Shipment(FittedPart Part,long Due,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Liquid=false);
    public sealed record RouteSave(Cell From,Cell To,bool Rail,Guide[] Guides,bool Drain,long Clock,long ReturnAt,Shipment[] Freight,
        int Gauge=0,bool Siding=false,bool Hold=false,SignalRule? Rule=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        RailFitting[]? Fittings=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Cell? Destination=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        JourneySave? Journey=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Fleet=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? Station=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        LeaveWhen Leave=LeaveWhen.Any,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        int LeaveAfter=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool RoundRobin=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? Via=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? Group=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        TrainKit? Equipment=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        DrivenSpan[]? Driven=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        CabOrder? Order=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Rejoin=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        double? FuelRange=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool EngineOff=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        int Waited=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ScheduleSave? Schedule=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        TrainStop[]? QueuedStops=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        RailFitting[]? PendingPosts=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        int BareKits=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        TrainBody? Body=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Vacant=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        FuelStack? Reserve=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? VehicleName=null);
    public sealed partial class Route(Cell from,Cell to,bool rail,Guide[] guides,Vector3[] points,float[] distance)
    {
        public Cell From=>from;
        public Cell To=>to;
        public bool Rail=>rail;
        public IReadOnlyList<Vector3> Path=>points;
        public float Length=>distance[^1];
        public int Cost=>(int)Math.Ceiling(Length/16)*(Heavy?3:1);
        public int Capacity=>rail?(Heavy?CapacityRack.Freight(Kit.Grade):8):(int)Math.Ceiling(Length);
        public int Travel=>rail?(int)Math.Ceiling(Length/Pace):Capacity*5; // half-second pulses
        public bool Drain {
            get;
            set{if(field!=value){field=value;Notify?.Invoke();}}
        }
        public long Clock {get;internal set;}
        public long ReturnAt {get;internal set;}
        internal readonly Queue<Shipment> Freight=new();
        public int Count=>Freight.Count;
        public Tile? CargoItem=>Freight.TryPeek(out var cargo)?cargo.Part.Item:null;
        public float CartPosition=>Trip is {} trip?trip.Distance/trip.Range:FractionAt(Clock);
        internal float FractionAt(long clock)=>Count>0?Math.Clamp(1-(Freight.Peek().Due-clock)/(float)Travel,0,1):
            Math.Clamp((ReturnAt-clock)/(float)Travel,0,1);
        // Drawing only: the cart glides from its place before the last pulse to its true place,
        // so it is never shown ahead of where it has been. Not saved. Nothing in play reads it.
        float before=float.NaN;
        internal void Mark()=>before=CartPosition;
        public float DrawnCart(float pulse)=>Glide(before,CartPosition,pulse,Trip==null?Travel:1);
        public static float Glide(float before,float now,float pulse,int travel)=>
            float.IsNaN(before) || Math.Abs(now-before)*travel>1.001f?now:before+(now-before)*Math.Clamp(pulse,0,1);
        public Vector3 OnPath(float fraction){
            float target=Math.Clamp(fraction,0,1)*Length;
            int i=Array.BinarySearch(distance,target);
            if(i>=0)return points[i];
            i=~i;
            return Vector3.Lerp(points[i-1],points[i],(target-distance[i-1])/(distance[i]-distance[i-1]));
        }
        internal RouteSave Save(Dictionary<Route,int> ids)=>new(from,to,rail,guides,Drain,Clock,ReturnAt,Freight.ToArray(),Gauge,Siding,Hold,Rule,
            Extras.Count==0?null:Extras.Select(f=>f.Part).ToArray(),Siding && !Fleet?null:ThroughTo,Trip?.Save(ids),Fleet,
            Siding && !Fleet?null:ThroughName,Leave,LeaveAfter,!Siding || Fleet?RoundRobin:false,
            Siding && !Fleet?null:Via,Siding && !Fleet?null:Group,Kit.Rack==null?null:Kit,Manual?.Save(ids),SaveGoal(ids),Recalling || InCab && HasSchedule,Rail?FuelRange:null,EngineOff,Leave==LeaveWhen.Timer && Home?Waited:0,SaveSchedule(ids),QueuedStops,Pending.Count==0?null:Pending.Select(m=>m.Part).ToArray(),BareKits,Body,Vacant,Reserve,VehicleName);
    }
    readonly Dictionary<Cell,Route> routes=[];
    readonly Dictionary<Cell,List<Route>> stops=[];
    readonly Dictionary<Cell,int> reservedTrack=[];
    public IEnumerable<Route> Routes=>stops.Values.SelectMany(lines=>lines);
    public Route? Outbound(Cell at)=>routes.GetValueOrDefault(at);
    public IReadOnlyList<Route> Departures(Cell at)=>stops.TryGetValue(at,out var lines)?lines:[];
    public bool OnTrack(Cell at)=>reservedTrack.ContainsKey(at) || sockets.Contains(at) && Block(at)==Air;
    public static Vector3 Dock(Cell chest)=>chest.Centre+Vector3.UnitY;
    public static string? Curve(Cell from,Cell to,bool rail,Guide[] guides,out Route? route){
        route=null;
        if(!Inside(from) || !Inside(to) || from==to || guides==null || guides.Length>32)return "Choose separate stops and at most 32 guides";
        Vector3[] knots=[Dock(from),..guides.Select(g=>g.Point()),Dock(to)];
        var points=new List<Vector3>{knots[0]};
        var distance=new List<float>{0};
        var turns=new Queue<(float At,float Angle)>();
        float sweep=0,radius=rail?6:2,clear=rail?3:1.5f;
        for(int i=1;i<knots.Length;i++){
            var a=knots[i-1];var b=knots[i];
            float gap=Vector3.Distance(a,b);
            if(!float.IsFinite(gap) || gap<1 || gap>256 || distance[^1]+gap>256)return "Space guides at least 1 apart · limit 256 blocks";
            var m=i==1?b-a:(b-knots[i-2])*.5f;
            var n=i+1==knots.Length?b-a:(knots[i+1]-a)*.5f;
            Vector3 Match(Vector3 tangent,Vector3 fallback){
                if(!rail || tangent==Vector3.Zero)return fallback;
                var axis=Vector3.Normalize(tangent);
                return axis*(Vector3.Dot(axis,b-a)<0?-gap:gap);
            }
            if(i>1)m=Match(guides[i-2].Tangent(),m);
            if(i<knots.Length-1)n=Match(guides[i-1].Tangent(),n);
            if(!float.IsFinite(m.LengthSquared()+n.LengthSquared()))return "Invalid rail direction";
            // A straight 1:8 rail can round above the limit when two
            // interpolated world positions are subtracted. Use the full rise
            // and run there. Curved spans still need every local grade.
            bool straightRail=rail && m==b-a && n==b-a;
            int steps=(int)Math.Ceiling(gap*4);
            for(int j=1;j<=steps;j++){
                float t=j/(float)steps,u=1-t;
                var p=a+(b-a)*(t*t*(3-2*t))+m*(t*u*u)-n*(t*t*u);
                var d=p-points[^1];float size=d.Length();
                if(size<.001f || size>.55f || !Inside(Cell.At(p)))return "Space the guides more evenly";
                var grade=straightRail?b-a:d;
                if(Math.Abs(grade.Y)>(rail?.125f:.35f)*MathF.Sqrt(grade.X*grade.X+grade.Z*grade.Z))return "Grade too steep";
                float s=distance[^1]+size;
                if(s>256)return "Limit 256 blocks per run";
                if(points.Count>1){
                    var e=points[^1]-points[^2];
                    float angle=MathF.Atan2(e.X*d.Z-e.Z*d.X,e.X*d.X+e.Z*d.Z);
                    float bend=MathF.Abs(MathF.Sin(angle));
                    if(MathF.Abs(angle)>3 || 2*radius*bend>Vector3.Distance(p,points[^2]))return "Bend too tight";
                    turns.Enqueue((s,angle));sweep+=angle;
                    while(turns.Peek().At<s-Math.Max(24,5*radius))sweep-=turns.Dequeue().Angle;
                    if(MathF.Abs(sweep)>(rail?175:240)*MathF.PI/180)return "Too much turn in one stretch";
                }
                for(int k=0;k<points.Count && s-distance[k]>clear*1.67f;k++)
                    if(Vector3.DistanceSquared(points[k],p)<clear*clear)return "Route doubles back or crosses itself";
                points.Add(p);distance.Add(s);
            }
        }
        if(Vector3.Distance(points[0],points[^1])<clear)return "Separate the ends";
        route=new(from,to,rail,guides.ToArray(),points.ToArray(),distance.ToArray());
        return null;
    }
    static IEnumerable<Cell> TrackCells(Route route){
        foreach(var p in route.Path){
            var cell=Cell.At(p);
            if(route.Heavy){
                // Allow for the cab roof, wheels, rods and overhang on curves.
                for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++){
                    if(x*x+z*z>6)continue;
                    for(int y=0;y<5;y++)yield return cell+new Cell(x,y,z);
                }
                continue;
            }
            yield return cell;
            if(route.Rail)yield return cell+new Cell(0,1,0);
        }
    }
    public bool Running(Route run)=>run.Rail?run.CanRun:FlowDirections.Any(d=>Powered(run.From+d));
    bool AdvanceRoute(Route run){
        if(run.Manual!=null || ApproachingCab(run) || !Running(run) || run.ThroughUsers>0 || run.Carrier!=null && run.Carrier!=run)return false;
        bool changed=false;
        if(!run.Home){
            if(run.Trip is {} trip){
                if(run.Returning && !trip.Onward && trip.Distance>=trip.Range && !trip.Reversible){
                    if(RoundHome(run,trip) is not {} round){trip.Held=TrainWait.WayRound;return false;}
                    trip=round;
                }
                // Distance, not the original due tick, gates unloading.
                var onward=trip.Reconsider(this);
                if(!onward.Step())return onward.Speed>0 || onward!=trip;
                if(run.Returning){
                    run.Clock=run.ReturnAt;
                    onward.Finish();
                    return true;
                }
                // A queue spot is not the end: wait there to go on, cargo aboard.
                if(QueueStop(run,onward.Target)){
                    if(GoOn(run,onward) is not null)return true;
                    onward.Waiting=true;onward.Held=TrainWait.Queue;
                    return onward!=trip;
                }
                run.Clock=run.Freight.Peek().Due;
            }else{
                // A signal can be added mid-trip to a previously unposted local line.
                if(run.Rail && !(run.Returning?run.RunsBack:run.RunsForward))return false;
                float start=run.Rail?run.Centre:0;
                run.Clock++;
                if(run.Rail)run.Burn(run.Centre-start);
                // A direct, unsignalled service has no Journey.Finish to wake
                // through trains that saw this local line away from home.
                if(run.Rail && run.Home)TrackChanged();
            }
            changed=true;
        }
        while(run.Freight.TryPeek(out var front) && front.Due<=run.Clock){
            var target=run.Trip?.Target??run.To;
            if(run.Rail){
                ServiceTrain(run,target);
                if(!MayUnload(target)){run.Clock=front.Due;return changed;}
            }
            if(!(front.Liquid?Pump(target,true):PutPort(CargoAt(target),front.Part))){run.Clock=front.Due;return changed;}
            if(run.Rail && !front.Liquid && run.Count==1)ShowHandoff(target,run.Trip?.Legs[^1].Line??run,false);
            run.Freight.Dequeue();
            if(run.Rail && run.Count==0)run.ReturnAt=run.Clock+run.Travel;
            if(!run.Rail)break;
        }
        if(run.Drain || run.Stopped || run.Count>=run.Capacity || run.Clock<run.ReturnAt || run.Rail && run.Count!=0 ||
            !run.Rail && run.Clock%5!=0)return changed;
        if(run.Rail && (!run.CanRun || run.Trip==null && !MayUnload(run.To)))return changed;
        var store=Contents(CargoAt(run.From))!;
        int n=Available(run,out var item,out bool liquid);
        if(n==0 || run.Rail && !ReadyToLeave(run,n,liquid))return changed;
        if(!run.Rail)n=1;
        if(liquid && run.Trip==null && !Accepts(run.To,item,n,true))return changed;
        if(run.Rail && !run.RunsForward)return changed; // posts on the left only: the way back
        if(run.Rail && run.Trip==null){
            if(run.Bound)return changed;
            if((stops[run.From].Count>1 || destinations[run.To]>1) &&
                (changed || !Accepts(run.To,item,n,liquid) || run.Sections.Any(s=>s.Blocked)))return changed;
            if(run.Sections.Count!=0 || !run.RunsBack){
                var journey=new Journey([new(run,0,run.Last)]);
                if(!journey.Locate())return changed;
                journey.Start();
            }
        }
        if(liquid){
            for(int i=0;i<n && Pump(run.From,false);i++)run.Freight.Enqueue(new(new(Water),run.Clock+run.Travel,true));
            return true;
        }
        for(int i=0;i<n;i++){
            run.Freight.Enqueue(new(FittedStock.First(store,item)??new(item),run.Clock+run.Travel));
            FittedStock.Remove(store,item,1);
        }
        if((store[item]-=n)==0)store.Remove(item);
        if(run.Rail)ShowHandoff(run.From,run,true);
        return true;
    }
    Route RestoreRoute(RouteSave data){
        if(data==null || data.Clock<0 || data.Clock>long.MaxValue/2 || data.Freight==null ||
            data.Gauge is <0 or >2 || !data.Rail && (data.Gauge!=0 || data.Siding || data.Hold) ||
            data.Fleet && !data.Rail ||
            data.Siding && !data.Fleet && (data.Freight.Length>0 || data.ReturnAt>data.Clock) ||
            !data.Siding && routes.ContainsKey(data.From) ||
            Lay(data.From,data.To,data.Rail,data.Guides,int.MaxValue,data.Gauge,false,data,out var restored)!=null)
            throw new InvalidDataException("Invalid route");
        var run=restored!;run.Clock=data.Clock;run.ReturnAt=data.ReturnAt;run.Drain=data.Drain;run.Hold=data.Hold;
        if(!Enum.IsDefined(data.Leave) || (data.Leave==LeaveWhen.Timer?data.LeaveAfter is <1 or >LeaveLimitSeconds:data.LeaveAfter!=0) ||
           data.Leave!=LeaveWhen.Any && !data.Rail)throw new InvalidDataException("Invalid departure");
        if(!run.Rail && (data.FuelRange!=null || data.EngineOff) ||
            data.FuelRange is double range && !(range>=0 && range<=MaxTrainRange))
            throw new InvalidDataException("Invalid train fuel");
        run.FuelRange=data.FuelRange??0;run.EngineOff=data.EngineOff;
        if(data.Reserve!=null && (!run.Rail || !data.Reserve.Valid(run.FuelRange)))throw new InvalidDataException("Invalid fuel stack");
        run.Reserve=data.Reserve;
        if(data.BareKits<0 || data.BareKits>run.Cost || !data.Vacant && data.BareKits==run.Cost || !run.Rail && data.BareKits!=0 || data.Vacant &&
            (data.BareKits==0 || data.FuelRange>0 || !run.Home || data.Freight.Length!=0 || data.Equipment!=null ||
             data.Driven!=null || data.Schedule!=null || data.QueuedStops!=null || data.Journey!=null || data.Body!=null))
            throw new InvalidDataException("Invalid empty track");
        run.BareKits=data.BareKits;run.Vacant=data.Vacant;
        if(data.Body!=null && (!run.Locomotive || !data.Body.Valid()))throw new InvalidDataException("Invalid custom train");
        run.Body=data.Body;
        if(data.VehicleName!=null && (!run.Rail || run.Vacant || !ValidLabel(data.VehicleName)))
            throw new InvalidDataException("Invalid vehicle name");
        run.VehicleName=data.VehicleName;
        if(data.Waited<0 || data.Waited>data.LeaveAfter*(1000/PulseMs))throw new InvalidDataException("Invalid elapsed wait");
        run.Leave=data.Leave;run.LeaveAfter=data.LeaveAfter;run.Waited=data.Waited;
        if(data.Fittings!=null){
            if(data.Fittings.Length>MaxFittings)throw new InvalidDataException("Too many rail fittings");
            foreach(var part in data.Fittings)
                if(FitRail(run,part) is string failure)throw new InvalidDataException(failure);
        }
        if(data.PendingPosts is {} pending){
            foreach(var part in pending)
                if(!run.Circuit || part.Kind==FittingKind.Pylon || MountRail(run,part,false,false,true)!=null)
                    throw new InvalidDataException("Invalid queued signal");
        }
        if(data.Rule is {} rule && !BindSignal(run,rule))throw new InvalidDataException("Invalid rail controller");
        if(data.Equipment is {} kit){
            if(!run.Locomotive || !kit.Valid())throw new InvalidDataException("Invalid train fittings");
            run.Kit=kit;
        }
        if(data.Freight.Any(s=>s?.Liquid==true) && (run.Kit.Tank==null || data.Freight.Length>TankSize ||
            data.Freight.Any(s=>s?.Liquid!=true || s.Part?.Item!=Water)))throw new InvalidDataException("Invalid train tank");
        if(data.Freight.Length>run.Capacity || data.ReturnAt<0 || data.ReturnAt>run.Clock+run.Travel ||
            data.Freight.Length>0 && data.ReturnAt>run.Clock)throw new InvalidDataException("Invalid freight capacity");
        long last=0;
        foreach(var load in data.Freight){
            if(load?.Part==null || !load.Part.Valid() || load.Part.Item==Floor || load.Due<run.Clock ||
                load.Due>run.Clock+run.Travel || load.Due<last)throw new InvalidDataException("Invalid freight");
            run.Freight.Enqueue(load);last=load.Due;
        }
        return run;
    }
}
