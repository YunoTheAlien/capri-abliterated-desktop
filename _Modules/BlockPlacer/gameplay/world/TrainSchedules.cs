using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public enum StopAction { Load, Unload, Both, Pass, Refuel }
    public enum Departure { Ready, AnyLoad, Full, Empty, Seconds, Idle, Quantity, WaterLevel, Stock, Signal, Reserve }
    public sealed record Condition(Departure Rule=Departure.Ready,int Value=0);
    public sealed record TrainStop(Cell At,StopAction Action,Condition Leave,Tile Filter=Air,Condition? Also=null,bool Either=false);
    public sealed record ScheduleSave(Guid Id,TrainStop[] Stops,int Index,bool EnRoute,int Elapsed,int Idle,bool Unloaded,
        int Track,float Position,int Facing,bool Suspended,Cell? Berth=null,Tile Delivered=Air);

    // The locomotive keeps its own position and cargo while using a sequence
    // of physical tracks. Its original loading line still owns its fittings.
    public sealed class Timetable
    {
        public Guid Id {get;internal init;}=Guid.NewGuid();
        public required IReadOnlyList<TrainStop> Stops {get;init;}
        public int Index {get;internal set;}
        public TrainStop Current=>Stops[Index];
        public Cell Platform=>Berth??Current.At;
        public bool EnRoute {get;internal set;}
        public int Elapsed {get;internal set;}
        public int Idle {get;internal set;}
        public bool Suspended {get;internal set;}
        public TrainWait Wait {get;internal set;}
        // Live observations since this timetable started or was restored.
        public Route? BlockedBy {get;internal set;}
        public long UnitsDelivered {get;internal set;}
        public long StopsServed {get;internal set;}
        public long DwellMs {get;internal set;}
        public bool Gridlocked(Route train){
            if(BlockedBy==null)return false;
            var seen=new HashSet<Route>();
            for(var r=BlockedBy;r!=null && r.OnSchedule && seen.Add(r);r=r.Schedule!.BlockedBy)
                if(r==train)return true;
            return false;
        }
        internal bool Unloaded;
        internal Cell? Berth;
        internal Tile Delivered;
        internal RailExit Anchor;
    }
    public sealed partial class Route
    {
        public Timetable? Schedule {get;internal set;}
        internal TrainStop[]? QueuedStops;
        public bool OrdersPending=>QueuedStops!=null;
        public bool TankRequired=>Liquid || Schedule?.Stops.Any(NeedsTank)==true || QueuedStops?.Any(NeedsTank)==true;
        public bool OnSchedule=>Schedule is {Suspended:false};
        internal ScheduleSave? SaveSchedule(Dictionary<Route,int> ids)=>Schedule is {} s?
            new(s.Id,s.Stops.ToArray(),s.Index,s.EnRoute,s.Elapsed,s.Idle,s.Unloaded,ids[s.Anchor.Line],
                s.Anchor.At,s.Anchor.Facing,s.Suspended,s.Berth,s.Delivered):null;
    }

    public const int MaxStops=32;
    static bool ValidCondition(Condition? c)=>c!=null && Enum.IsDefined(c.Rule) && c.Rule switch{
        Departure.Seconds or Departure.Idle=>c.Value is >=1 and <=LeaveLimitSeconds,
        Departure.Quantity=>c.Value is >=1 and <=64,
        Departure.WaterLevel=>c.Value is >=1 and <=TankSize,
        Departure.Stock=>c.Value is >=1 and <=100000000,
        Departure.Reserve=>c.Value is >=1 and <=MaxTrainRange,
        _=>c.Value==0
    };
    static bool ValidStops(IReadOnlyList<TrainStop> stops,Cell home)=>
        stops.Count is >=2 and <=MaxStops && stops.All(s=>s!=null && Inside(s.At) && Enum.IsDefined(s.Action) &&
        ValidCondition(s.Leave) && (s.Also==null || ValidCondition(s.Also)) && Items.Known(s.Filter) && s.Filter!=Floor)
        && stops[0].At==home;
    void RestoreSchedule(Route train,ScheduleSave s,Route[] lines,RouteSave data){
        if(!train.Rail || train.Siding && !train.Fleet || data.Driven==null || data.Journey!=null ||
            !s.Suspended && (data.Order!=null || data.Rejoin || data.Driven.Length!=0) ||
            !Items.Known(s.Delivered) || s.Id==Guid.Empty || lines.Any(t=>t.Schedule?.Id==s.Id) ||
            s.Stops==null || !ValidStops(s.Stops,train.From) || (uint)s.Index>=s.Stops.Length ||
            s.Elapsed is <0 or >3600000 || s.Idle<0 || s.Idle>s.Elapsed ||
            (uint)s.Track>=lines.Length || s.Facing is not (1 or -1))throw new InvalidDataException("Invalid schedule");
        var rail=lines[s.Track];
        if(!rail.Rail || rail.Heavy!=train.Heavy || !(s.Position>=0 && s.Position<=rail.Length) ||
            s.Berth is Cell berth && (!SchedulePlatform(berth) || s.Stops[s.Index].Action!=StopAction.Pass &&
                (s.Stops[s.Index].At==train.From || berth==train.From || s.Stops[s.Index].Action==StopAction.Refuel ||
                 StationName(berth) is not string name || !string.Equals(name,StationName(s.Stops[s.Index].At),StringComparison.OrdinalIgnoreCase))) ||
            !s.EnRoute && !AtPlatform(rail,s.Position,s.Berth??s.Stops[s.Index].At))
            throw new InvalidDataException("Invalid train position");
        train.Schedule=new(){Id=s.Id,Stops=Array.AsReadOnly(s.Stops),Index=s.Index,EnRoute=s.EnRoute,
            Elapsed=s.Elapsed,Idle=s.Idle,Unloaded=s.Unloaded,Delivered=s.Delivered,Berth=s.Berth,Anchor=new(rail,s.Position,s.Facing),Suspended=s.Suspended};
    }

    bool SchedulePlatform(Cell at)=>RailStop(at) || freightStops.TryGetValue(at,out var stop) && stop.From!=null;
    bool AtPlatform(Route line,float pos,Cell at){
        if(freightStops.TryGetValue(at,out var bay) && bay.From!=null)
            return line.From==bay.From && line.To==bay.To && Math.Abs(pos-bay.Along)<.001f;
        float inset=line.Heavy?line.HalfLength:0;
        return line.From==at && Math.Abs(pos-inset)<.001f || line.To==at && Math.Abs(pos-line.Length+inset)<.001f;
    }
    // A stop may have more than one approach. Choose the shortest permitted
    // one, including the last leg back to the starting berth.
    sealed record RunPath(RailExit End,Stack<Move> Steps,float Length);
    RunPath? PathTo(RailExit here,Cell target){
        RunPath? best=null;
        freightStops.TryGetValue(target,out var bay);
        foreach(var line in Routes){
            if(!line.Rail || line.Heavy!=here.Line.Heavy)continue;
            if(bay?.From!=null){
                if(line.From!=bay.From || line.To!=bay.To)continue;
                foreach(int sign in new[]{1,-1})Consider(new(line,bay.Along,sign));
                continue;
            }
            if(line.From!=target && line.To!=target)continue;
            float inset=line.Heavy?line.HalfLength:0;
            var goal=new RailExit(line,line.From==target?inset:line.Length-inset,line.From==target?-1:1);
            Consider(goal);
        }
        void Consider(RailExit goal){
            var path=DrivePath(here,goal,true);
            if(path==null || path.Count is 0 or >8192)return;
            float length=path.Sum(m=>Math.Abs(m.End-m.Start.At));
            if(best==null || length<best.Length)best=new(goal,path,length);
        }
        return best;
    }
    public TrainStop[] ScheduleDraft(Route train){
        if(train.QueuedStops is {Length:>0} next)return next.ToArray();
        if(train.Schedule is {} plan)return plan.Stops.ToArray();
        var result=new List<TrainStop>();
        var leave=train.Leave==LeaveWhen.Any?Departure.AnyLoad:Departure.Full;
        result.Add(new(train.From,StopAction.Load,new(leave),Air,
            train.Leave==LeaveWhen.Timer?new(Departure.Seconds,train.LeaveAfter):null,train.Leave==LeaveWhen.Timer));
        var target=train.ThroughTo??train.To;
        if(train.ThroughName is string name){
            var here=new RailExit(train,train.Heavy?train.HalfLength:0,1);
            Cell? Nearest(string key)=>Stations(key).Select(c=>(Cell:c,Path:PathTo(here,c)))
                .Where(x=>x.Path!=null).OrderBy(x=>x.Path!.Length).Select(x=>(Cell?)x.Cell).FirstOrDefault();
            if(train.Via is string queue && Nearest(queue) is Cell bay)result.Add(new(bay,StopAction.Pass,new()));
            if(Nearest(name) is Cell chosen)target=chosen;
        }
        result.Add(new(target,StopAction.Unload,new(Departure.Empty)));
        return result.ToArray();
    }

    public Route[] ScheduleMembers(Route train)=>train.Fleet?[train]:GroupOf(train.From).Select(c=>Outbound(c)!).ToArray();
    static bool NeedsTank(TrainStop stop)=>stop.Filter==Water || stop.Leave.Rule==Departure.WaterLevel ||
        stop.Also?.Rule==Departure.WaterLevel;
    public string? CheckSchedule(Route train,IReadOnlyList<TrainStop> stops,out float distance){
        distance=0;
        if(!HasEngine(train) || !ListedEngine(train))return "Choose a train";
        if(!ValidStops(stops,train.From))return "Check stops and values";
        var here=new RailExit(train,train.Heavy?train.HalfLength:0,1);
        for(int i=0;i<stops.Count;i++){
            var stop=stops[i];
            if(!SchedulePlatform(stop.At) || !RailPort(stop.At))return $"Stop {i+1} missing";
            if(stop.Action is StopAction.Load or StopAction.Both && (!MayLoad(stop.At) || Contents(CargoAt(stop.At))==null) ||
               stop.Action is StopAction.Unload or StopAction.Both && !MayUnload(stop.At))return $"Check cargo bay {i+1}";
            if(stop.Action==StopAction.Refuel && (!freightStops.TryGetValue(stop.At,out var dock) || Contents(dock.Fuel)==null))
                return $"Fit fuel chest at {i+1}";
            if(NeedsTank(stop) && train.Kit.Tank==null)return "Fit water tank";
            var next=(i+1)%stops.Count;
            if(stop.At==stops[next].At)return "Duplicate adjacent stops";
            if(PathTo(here,stops[next].At) is not {} path)return $"No route {i+1} → {next+1}";
            distance+=path.Length;here=path.End;
        }
        return null;
    }

    void ApplyOrders(Route member,TrainStop[]? copy,int index){
        var old=member.Schedule;
        member.Waited=0;member.QueuedStops=null;
        if(copy==null){
            member.Schedule=null;ReleaseCab(member);
            return;
        }
        var anchor=old?.Anchor??member.Anchor();
        bool same=old?.Current==copy[index];
        member.Schedule=new(){Id=old?.Id??Guid.NewGuid(),Stops=Array.AsReadOnly(copy),Index=index,
            Anchor=anchor,Delivered=same?old!.Delivered:Air,Berth=same?old!.Berth:null,Elapsed=same?old!.Elapsed:0,Idle=same?old!.Idle:0,Unloaded=same && old!.Unloaded};
        if(old==null){
            member.Manual=new(){Here=anchor};driven.Add(member);Relocate(member,anchor);
        }
    }

    void ApplyPending(Route train){
        if(train.QueuedStops is not {} next || train.Count!=0)return;
        if(train.Schedule is {} old){
            if(old.Suspended || old.Index!=0 || old.EnRoute)return;
        }else if(!train.Home || train.Manual!=null || train.Scheduled)return;
        ApplyOrders(train,next.Length==0?null:next,0);
        TrackChanged();CargoRevision++;
    }

    // Validate every member before changing any. Each train retains its own
    // starting platform. Revisions preserve the active berth and cargo.
    public string? SetSchedule(Route train,IReadOnlyList<TrainStop>? stops){
        if(!HasEngine(train) || !ListedEngine(train))return "Choose a train";
        var changes=new List<(Route Train,TrainStop[]? Stops,int Index)>();
        foreach(var member in ScheduleMembers(train)){
            var old=member.Schedule;
            if(old==null && member.Manual!=null || old is {Suspended:true})return "Return to automatic";
            if(stops==null){
                changes.Add((member,null,0));continue;
            }
            if(!ValidStops(stops,train.From))return "Check stops and values";
            var copy=stops.ToArray();
            copy[0]=copy[0] with{At=member.From};
            // Each loading spur has its own waiting berth in Freight Valley.
            if(member!=train && train.Via!=null && StationName(copy[1].At)==train.Via &&
                StationName(member.To)==member.Via && copy[1].Action==StopAction.Pass)
                copy[1]=copy[1] with{At=member.To};
            if(CheckSchedule(member,copy,out _) is {} issue)return issue;
            int index=old==null?0:old.Index<copy.Length && copy[old.Index].At==old.Current.At?
                old.Index:Array.FindIndex(copy,s=>s.At==old.Current.At);
            if(old==null && member.Stabled && Routes.Any(r=>r!=member && r.Rail && !r.Stabled &&
                Vector3.Distance(member.Anchor().Point,r.TrainPoint(r.Centre))<member.HalfLength+r.HalfLength+1))
                return "Platform occupied";
            changes.Add((member,copy,index));
        }
        foreach(var (member,copy,index) in changes){
            var old=member.Schedule;
            member.QueuedStops=null;
            if(copy==null && old==null)continue;
            if(old==null && (!member.Home || member.Scheduled) || index<0 ||
                old!=null && (old.EnRoute || old.Berth!=null && copy?[index]!=old.Current ||
                copy==null && (old.Index!=0 || member.Count!=0))){
                member.QueuedStops=copy??[];
                continue;
            }
            ApplyOrders(member,copy,index);
        }
        TrackChanged();CargoRevision++;
        return null;
    }
}
