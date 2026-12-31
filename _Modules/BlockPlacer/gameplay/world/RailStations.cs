namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // A station is a named stop: a chest at a rail end with a name of the
    // player's own (shown as @name). Several stations may share a name, such
    // as a row of waiting bays. A train sent to a name claims one open station
    // of it at departure; a station already claimed by another train on its
    // way there is taken, so no two trains head for the same spot.
    public const int StationNameLimit=64;

    // When a train leaves its loading stop: with anything aboard (as always),
    // only full, or full or after a wait in seconds, whichever comes first.
    // A program block's hold on a watched chest still stops it on top.
    public enum LeaveWhen { Any, Full, Timer }
    public const int LeaveLimitSeconds=3600;
    public string? SetDeparture(Cell from,LeaveWhen when,int seconds=0){
        if(Outbound(from) is not {Rail:true})return "Select a loading chest";
        if(!Enum.IsDefined(when) || when==LeaveWhen.Timer && seconds is <1 or >LeaveLimitSeconds)return "Choose a wait";
        return ForGroup(from,c=>Outbound(c) is not {Rail:true}?"Select a loading chest":null,
            c=>{foreach(var line in stops[c]){line.Leave=when;line.LeaveAfter=when==LeaveWhen.Timer?seconds:0;line.Waited=0;}},false);
    }

    // Train groups share their orders: a loading chest that joins takes the
    // group's orders, and a change to any member is checked for every member
    // first, then made for all.
    string? HomeTrain(Cell at)=>Outbound(at) is not {Rail:true} train?"Select a loading chest":
        train.Fleet?"Select the fleet track instead":train.Manual!=null || !train.Home?"Wait for the train to return":null;
    IEnumerable<Cell> Members(string group)=>stops.Where(p=>p.Value.Count>0 &&
        string.Equals(p.Value[0].Group,group,StringComparison.OrdinalIgnoreCase)).Select(p=>p.Key);
    IEnumerable<Cell> GroupOf(Cell from)=>Outbound(from)?.Group is string group?Members(group):[from];
    string? ForGroup(Cell from,Func<Cell,string?> check,Action<Cell> apply,bool track=true){
        var all=GroupOf(from).ToList();
        foreach(var c in all)if(check(c) is string issue)return c==from?issue:"Group: "+issue;
        foreach(var c in all)apply(c);
        if(track)TrackChanged();
        CargoRevision++;
        return null;
    }
    public string? SetTrainGroup(Cell from,string? name){
        if(HomeTrain(from) is string issue)return issue;
        string? clean=null;
        Route? lead=null;
        if(name!=null){
            clean=CleanStationName(name);
            if(clean==null)return "Name the group";
            lead=Members(clean).Where(c=>c!=from).Select(c=>Outbound(c)!).FirstOrDefault();
            if(lead!=null){
                clean=lead.Group!;
                if(lead.ThroughTo is Cell to && (to==from || FindPath(from,to,false)==null) ||
                   lead.ThroughName is string station && !Stations(station).Any(s=>s!=from && Contents(CargoAt(s))!=null && FindPath(from,s,false)!=null))
                    return "No route to the group's stop";
            }
        }
        foreach(var line in stops[from]){
            line.Group=clean;
            if(lead==null)continue;
            line.ThroughTo=lead.ThroughTo;line.ThroughName=lead.ThroughName;line.RoundRobin=lead.RoundRobin;line.Turn=0;
            line.Via=lead.Via;line.Leave=lead.Leave;line.LeaveAfter=lead.LeaveAfter;line.Waited=0;
        }
        TrackChanged();CargoRevision++;
        return null;
    }
    static bool ReadyToLeave(Route line,int aboard,bool liquid)=>line.Leave switch{
        LeaveWhen.Full=>aboard>=(liquid?TankSize:line.Capacity),
        LeaveWhen.Timer=>aboard>=(liquid?TankSize:line.Capacity) || line.Waited>=line.LeaveAfter*(1000/PulseMs),
        _=>true};
    // Pulses a loaded-up train has waited at home for its condition.
    void CountWaits(List<Route> lines){
        foreach(var line in lines){
            if(!line.Home)line.Waited=0;
            else if(line.Leave==LeaveWhen.Timer && line.Waited<line.LeaveAfter*(1000/PulseMs) && Available(line,out _,out _)>0)line.Waited++;
        }
    }
    public sealed record StationSave(Cell At,string Name,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        int? Limit=null);
    readonly Dictionary<Cell,int> stationLimits=[];
    readonly Dictionary<Cell,string> stationNames=[];

    public string? StationName(Cell at)=>stationNames.GetValueOrDefault(at);
    public IEnumerable<Cell> Stations(string name)=>stationNames.Where(p=>
        string.Equals(p.Value,name,StringComparison.OrdinalIgnoreCase)).Select(p=>p.Key).OrderBy(c=>c.X).ThenBy(c=>c.Y).ThenBy(c=>c.Z);

    static string? CleanStationName(string? name){
        name=name?.Trim();
        if(name!=null && name.StartsWith('@'))name=name[1..].Trim();
        return string.IsNullOrEmpty(name) || name.Length>StationNameLimit || name.Any(char.IsControl)?null:name;
    }
    bool RailStop(Cell at)=>destinations.ContainsKey(at) || stops.ContainsKey(at);

    public string? NameStation(Cell at,string? name){
        if(!RailPort(at) || !RailStop(at) && !freightStops.ContainsKey(at))return "Choose a chest at a rail stop";
        if(Routes.Any(r=>r.Trip?.Target==at && r.ThroughName!=null ||
            r.Schedule is {Berth:{} berth} plan && plan.Current.Action!=StopAction.Pass && (berth==at || plan.Current.At==at)))
            return "Station in use";
        if(name==null){
            stationLimits.Remove(at);
            if(stationNames.Remove(at)){TrackChanged();CargoRevision++;}
            return null;
        }
        if(CleanStationName(name) is not string clean)return "Name the station";
        stationNames[at]=clean;
        TrackChanged();CargoRevision++;
        return null;
    }

    // Send a loading chest's trains to any station of a name, nearest by
    // track first, or each in turn.
    public string? SetRailStation(Cell from,string? name,bool roundRobin=false){
        if(HomeTrain(from) is string issue)return issue;
        string? clean=null;
        if(name!=null){
            clean=CleanStationName(name);
            if(clean==null)return "Name the station";
            if(!Stations(clean).Any())return "No station by that name on this line";
            clean=stationNames[Stations(clean).First()];
        }
        return ForGroup(from,c=>HomeTrain(c)??(clean!=null &&
            !Stations(clean).Any(s=>s!=c && Contents(CargoAt(s))!=null && FindPath(c,s,false)!=null)?"No station by that name on this line":null),
            c=>{
                foreach(var line in stops[c]){
                    line.ThroughName=clean;
                    line.RoundRobin=clean!=null && roundRobin;
                    line.Turn=0;
                    if(clean==null || string.Equals(clean,line.Via,StringComparison.OrdinalIgnoreCase))line.Via=null;
                    if(clean!=null)line.ThroughTo=null;
                }
            });
    }

    // Validate both names for all group members before editing any order.
    public string? SetDelivery(Cell from,string? target,string? via,bool rotate){
        if(via==null)return SetRailStation(from,target,rotate) is string error?error:SetRailQueue(from,null);
        var name=CleanStationName(target);var queue=CleanStationName(via);
        if(name==null || queue==null || string.Equals(name,queue,StringComparison.OrdinalIgnoreCase))
            return "Choose a destination and a different queue";
        foreach(var c in GroupOf(from)){
            if(HomeTrain(c) is string issue)return issue;
            if(!Stations(queue).Any(q=>CanQueue(c,q,name)))return "No connected waiting bay";
        }
        return SetRailStation(from,name,rotate)??SetRailQueue(from,queue);
    }
    bool CanQueue(Cell from,Cell q,string name){
        if(q==from || !RailPort(q) || FindPath(from,q,false) is not {} inbound)return false;
        var end=inbound[^1].Line;
        return Turns(end).Any(t=>t.Leave==end.Last && t.Enter==0 &&
            Stations(name).Any(s=>s!=q && s!=from && FindPath(q,s,false,departure:t.Next)!=null));
    }

    // A waiting line before the named station: a train first claims an open
    // station of the queue name, waits there, and goes on once it can claim
    // the station it is sent to; leaving frees its queue spot.
    public string? SetRailQueue(Cell from,string? name){
        if(HomeTrain(from) is string issue)return issue;
        string? clean=null;
        if(name!=null){
            if(Outbound(from)!.ThroughName is not string target)return "Send the train to a station first";
            clean=CleanStationName(name);
            if(clean==null)return "Name the station";
            if(string.Equals(clean,target,StringComparison.OrdinalIgnoreCase))return "Choose another name for the queue";
            if(!Stations(clean).Any())return "No queue by that name on this line";
            clean=stationNames[Stations(clean).First()];
        }
        return ForGroup(from,c=>HomeTrain(c)??(clean!=null && (Outbound(c)!.ThroughName is not string target ||
            !Stations(clean).Any(q=>CanQueue(c,q,target)))?"No queue by that name on this line":null),
            c=>{foreach(var line in stops[c])line.Via=clean;});
    }
    bool QueueStop(Route line,Cell at)=>line.Via is string queue &&
        string.Equals(StationName(at),queue,StringComparison.OrdinalIgnoreCase);

    // At its queue spot: claim the nearest open station of the train's name
    // reachable straight on, or each in turn, and carry on. Null: wait.
    Journey? GoOn(Route run,Journey trip){
        if(run.ThroughName is not string name || !run.Freight.TryPeek(out var front))return null;
        var at=trip.Target;
        var all=Stations(name).ToList();
        Leg[]? best=null;Cell? chosen=null;
        float shortest=float.PositiveInfinity;
        for(int k=0;k<all.Count;k++){
            var c=all[run.RoundRobin?(run.Turn+k)%all.Count:k];
            if(c==at || c==run.From || Contents(CargoAt(c))==null || Claimed(c,run) || !Accepts(c,front.Part.Item,run.Count,front.Liquid))continue;
            foreach(var line in OnFrom(trip)){
                var path=FindPath(at,c,true,departure:line,engine:run)??FindPath(at,c,true,true,departure:line,engine:run);
                if(path==null)continue;
                float length=path.Sum(l=>l.Span);
                if(length<shortest){shortest=length;best=path;chosen=c;}
            }
            if(run.RoundRobin && best!=null)break;
        }
        if(best==null || trip.Onwards(best,false) is not {} next)return null;
        Departed(run,chosen!.Value);
        return next;
    }

    // Why a train is not moving, for the train map. Home: why it has not
    // left. Out: what held it on the last pulse, or a full stop to unload at.
    public enum TrainWait { None, OutOfFuel, Held, Loading, NoStation, NoRoute, Signal, Junction, Block, Queue, WayRound, Unloading, EngineOff }
    public TrainWait WhyWaiting(Route line){
        if(!line.Rail || line.Drain && line.Home)return TrainWait.None;
        if(line.EngineOff)return TrainWait.EngineOff;
        if(!Running(line))return TrainWait.OutOfFuel;
        if(line.OnSchedule)return line.Schedule!.Wait;
        if(line.Returning && line.Trip==null && !line.RunsBack)return TrainWait.WayRound;
        if(line.Home){
            int n=Available(line,out _,out bool liquid);
            if(n==0)return TrainWait.None;
            if(line.Stopped)return TrainWait.Held;
            if(!line.RunsForward)return TrainWait.NoRoute;
            if(!ReadyToLeave(line,n,liquid))return TrainWait.Loading;
            if(!line.Bound)return TrainWait.None;
            if(line.NoPathAt==railChange)return TrainWait.NoRoute;
            return Through(line)==null?TrainWait.NoStation:TrainWait.None;
        }
        if(line.Trip is not {} trip)return TrainWait.None;
        if(trip.Waiting && trip.Held!=TrainWait.None)return trip.Held;
        if(trip.Distance>=trip.Range && line.Count>0 && !QueueStop(line,trip.Target))return TrainWait.Unloading;
        return TrainWait.None;
    }

    // How many trains may head for a station at once. A station is the end of
    // its line and one train stands there at a time, so the track holds one;
    // 0 closes it to new trains while the ones on their way still arrive.
    public int StationRoom(Cell at)=>1;
    public int StationLimit(Cell at)=>stationLimits.TryGetValue(at,out int limit)?limit:StationRoom(at);
    public string? SetStationLimit(Cell at,int? limit){
        if(!stationNames.ContainsKey(at))return "Name the station first";
        if(limit is int n && (n<0 || n>StationRoom(at)))return "More than the track holds";
        if(limit==null || limit==StationRoom(at))stationLimits.Remove(at);else stationLimits[at]=limit.Value;
        TrackChanged();CargoRevision++;
        return null;
    }

    // A station is taken once as many loaded trains as its limit head for it.
    internal bool Claimed(Cell station,Route? except)=>
        Routes.Count(r=>r!=except && (r.Trip is {} trip && !r.Returning && trip.Target==station ||
            r.Schedule is {} plan && plan.Platform==station))>=StationLimit(station);

    // Where a bound train goes this departure, or null to wait at home.
    Cell? Through(Route line){
        if(line.ThroughTo is Cell fixedTarget)return fixedTarget;
        if(line.ThroughName is not string name)return null;
        int n=Available(line,out var item,out bool liquid);
        if(n==0)return null;
        if(line.Via is string queue){
            Cell? spot=null;float nearest=float.PositiveInfinity;
            foreach(var q in Stations(queue)){
                // A train parked on another's way would block it for good.
                if(!CanQueue(line.From,q,name) || Claimed(q,line) || Routes.Any(r=>r!=line && r.Trip is {} t && t.Passes(q)) ||
                   (FindPath(line.From,q,true)??FindPath(line.From,q,true,true)) is not {} path)continue;
                float length=path.Sum(l=>l.Span);
                if(length<nearest){nearest=length;spot=q;}
            }
            return spot;
        }
        var all=Stations(name).ToList();
        bool Open(Cell c)=>c!=line.From && Contents(CargoAt(c))!=null && !Claimed(c,line) && Accepts(c,item,n,liquid);
        if(line.RoundRobin){
            for(int k=0;k<all.Count;k++){
                var c=all[(line.Turn+k)%all.Count];
                if(Open(c) && FindPath(line.From,c,false)!=null)return c;
            }
            return null;
        }
        Cell? best=null;float shortest=float.PositiveInfinity;
        foreach(var c in all){
            // Measure the way it would leave by: a clear path, else one sharing a line.
            if(!Open(c) || (FindPath(line.From,c,true)??FindPath(line.From,c,true,true)) is not {} path)continue;
            float length=path.Sum(l=>l.Span);
            if(length<shortest){shortest=length;best=c;}
        }
        return best;
    }

    void Departed(Route source,Cell target){
        if(source.RoundRobin && source.ThroughName is string name && !QueueStop(source,target))
            source.Turn=Stations(name).ToList().IndexOf(target)+1;
    }

    StationSave[]? SaveStations()=>stationNames.Count==0?null:
        stationNames.Where(p=>RailStop(p.Key) || freightStops.ContainsKey(p.Key)).Select(p=>new StationSave(p.Key,p.Value,
            stationLimits.TryGetValue(p.Key,out int limit)?limit:null)).ToArray();

    void RestoreStations(StationSave[]? saved){
        if(saved==null)return;
        foreach(var one in saved){
            if(one==null || CleanStationName(one.Name) is not string clean || clean!=one.Name ||
               !RailPort(one.At) || one.Limit is <0 || one.Limit>StationRoom(one.At) || !stationNames.TryAdd(one.At,clean))
                throw new InvalidDataException("Invalid station");
            if(one.Limit is int limit)stationLimits[one.At]=limit;
        }
    }
}
