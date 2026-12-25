using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // A crossing is not a switch. Only connect aligned end docks or a
    // deliberately snapped guide on the same gauge. Edges stay directed.
    internal readonly record struct Leg(Route Line,int Begin,int End){
        public float Start=>Line.DistanceAt(Begin);
        public float Span=>Line.DistanceAt(End)-Start;
    }
    readonly record struct Turn(int Leave,Route Next,int Enter);
    readonly record struct Entry(Route Line,int At);
    readonly Dictionary<Route,List<Turn>> switches=[];
    long railChange;
    void TrackChanged()=>railChange++;

    public sealed partial class Route
    {
        public Cell? ThroughTo {get;internal set;}
        // A station name instead of one chest: any open station of it.
        public string? ThroughName {get;internal set;}
        public bool RoundRobin {get;internal set;}
        // A waiting line: stations of this name are visited first. A train
        // holds its queue spot until it can claim the station named above.
        public string? Via {get;internal set;}
        // Loading chests of one group share these orders.
        public string? Group {get;internal set;}
        internal int Turn;
        public bool Bound=>ThroughTo!=null || ThroughName!=null;
        public LeaveWhen Leave {get;internal set;}
        public int LeaveAfter {get;internal set;}
        internal int Waited;
        internal Journey? Trip;
        internal Route? Carrier;
        internal HashSet<Journey>? Services;
        public int ThroughUsers=>Services?.Count??0;
        // A newly booked section can obstruct only its line or one of
        // its crossing partners. Leave trains elsewhere on the cheap path.
        internal void CheckTraffic(Journey owner){
            if(Carrier?.Trip is {} trip && trip!=owner)trip.CheckAhead=true;
            if(Services!=null)foreach(var other in Services)if(other!=owner)other.CheckAhead=true;
        }
        internal bool Scheduled=>Carrier!=null || ThroughUsers>0;
        internal Section? Whole;
        internal Section SingleTrack=>Whole??=new(this,-HalfLength-.35f){End=Length+HalfLength+.35f};
        // On a sufficiently straight trunk, distance along the centreline
        // bounds physical separation. Keep both bodies and the survey margin
        // clear even if the leading engine loses power between pulses.
        internal float Spacing=>2*(HalfLength+Width)+1;
        Section? entrance,exit;
        internal Section Entrance=>entrance??=new(this,-HalfLength-.35f){End=Spacing};
        internal Section Exit=>exit??=new(this,Length-Spacing){End=Length+HalfLength+.35f};
        bool? straight;
        internal bool AllowsFollowing(){
            if(Length<=2*Spacing+4)return false;
            if(straight.HasValue)return straight.Value;
            var axis=Vector3.Normalize(Path[^1]-Path[0]);
            for(int i=1;i<Path.Count;i++){
                var direction=Vector3.Normalize(Path[i]-Path[i-1]);
                if(!(Vector3.Dot(direction,axis)>=.99f)){straight=false;return false;}
            }
            straight=true;return true;
        }
        internal Action? Notify;
        internal long NoPathAt=-1;
        public float Speed=>Home?0:Trip?.Speed*2 ?? Length*2/Travel;
        public bool Waiting=>Trip?.Waiting??false;
        public int Legs=>Trip?.Legs.Length??0;
        internal int Last=>Path.Count-1;
        internal bool SnapAt(int i)=>guides.Any(g=>g.Tangent()!=Vector3.Zero &&
            Vector3.DistanceSquared(g.Point(),Path[i])<.0001f);
        public Vector3 TrainPoint(float at)=>Trip?.Point(at)??Along(at);
        public Vector3 TrainAxis(float at)=>Trip==null?Axis(at):
            Vector3.Normalize(TrainPoint(at+.2f)-TrainPoint(at-.2f));
    }

    static bool Aligned(Route source,int exit,Route next,int enter){
        var a=Vector3.Normalize(source.Path[exit]-source.Path[exit-1]);
        var b=Vector3.Normalize(next.Path[enter+1]-next.Path[enter]);
        // Bound the change of heading at the seam just as at a curve sample.
        return Vector3.Dot(a,b)>=(source.Heavy?.99988f:.9986f);
    }

    List<Turn> Turns(Route line){
        if(switches.TryGetValue(line,out var found))return found;
        List<Turn> result=[];
        if(stops.TryGetValue(line.To,out var onward))
            foreach(var next in onward)
                if(next.Rail && next.Heavy==line.Heavy && Aligned(line,line.Last,next,0))
                    result.Add(new(line.Last,next,0));
        foreach(var link in line.Crossings){
            var next=link.Opposite.Zone.Owner;
            if(next.Heavy!=line.Heavy)continue;
            // Each sweep can cover a whole common alignment. Index its
            // intentional joins once, not every nearby sample every pulse.
            for(int i=1;i<line.Last;i++){
                if(line.DistanceAt(i)<link.Start || line.DistanceAt(i)>link.End)continue;
                var point=line.Path[i];
                foreach(var (rail,j) in railGrid[Bin(point)]){
                    if(rail!=next || j==0 || j==next.Last || Vector3.DistanceSquared(point,next.Path[j])>.0001f ||
                        !line.SnapAt(i) && !next.SnapAt(j) || !Aligned(line,i,next,j))continue;
                    var turn=new Turn(i,next,j);
                    if(!result.Contains(turn))result.Add(turn);
                }
            }
        }
        return switches[line]=result;
    }

    // Search by distance. First try unused lines, then consider sharing
    // complete intermediate spans. Keep both berths private for the round trip.
    // A moving train starts its search on the last committed leg. The
    // distance on that line includes its nose and the braking margin.
    sealed record Continuation(Leg[] Path,int Index,float KeepUntil,float Passed){
        internal Route Engine=>Path[0].Line;
        internal Leg First=>Path[Index];
    }
    Leg[]? FindPath(Cell from,Cell to,bool dispatch,bool share=false,Continuation? moving=null,Route? departure=null,Route? engine=null){
        var queue=new PriorityQueue<Entry,(float Cost,int Order)>();
        Dictionary<Entry,(float Cost,Entry? Parent,int Exit)> reached=[];
        int order=0;
        void Offer(Entry entry,float cost,Entry? parent,int exit){
            if(moving!=null && parent!=null){
                // Never re-enter the part we need for the return journey.
                for(int i=0;i<=moving.Index;i++)if(moving.Path[i].Line==entry.Line)return;
            }
            // A one-way line serving only the way back is never run forward.
            if((parent!=null || moving==null) && !entry.Line.RunsForward)return;
            if(dispatch && (parent!=null || moving==null) &&
                (!entry.Line.Home || entry.Line.Carrier!=null && entry.Line.Carrier!=moving?.Engine ||
                entry.Line.Stopped || entry.Line.Drain || entry.Line.ThroughUsers>0 &&
                (!share || parent==null || entry.At!=0 || moving!=null && entry.Line.SingleTrack.BlockedFor(moving.Engine))))return;
            if(reached.TryGetValue(entry,out var old) && old.Cost<=cost)return;
            reached[entry]=(cost,parent,exit);
            queue.Enqueue(entry,(cost,order++));
        }
        if(moving!=null)Offer(new(moving.First.Line,moving.First.Begin),0,null,0);
        else if(departure!=null)Offer(new(departure,0),0,null,0);
        else if(stops.TryGetValue(from,out var departing))foreach(var line in departing)Offer(new(line,0),0,null,0);
        float best=float.MaxValue;
        Entry? goal=null;
        while(queue.TryDequeue(out var here,out var score)){
            if(score.Cost>=best)break;
            if(reached[here].Cost!=score.Cost)continue;
            var line=here.Line;
            bool anchor=moving?.First.Line==line;
            bool Available(Leg leg)=>!dispatch || !line.Sections.Any(s=>
                s.End>=leg.Start && s.Start<=line.DistanceAt(leg.End) &&
                (!anchor || s.End>=moving!.Passed) && s.BlockedFor(moving?.Engine??engine));
            if(line.To==to && (!dispatch || line.ThroughUsers==0)){
                var last=new Leg(line,here.At,line.Last);
                float total=score.Cost+last.Span;
                if(total<best && Available(last)){best=total;goal=here;}
            }
            foreach(var turn in Turns(line)){
                if(turn.Leave<=here.At || turn.Next.From==from || anchor && line.DistanceAt(turn.Leave)<=moving!.KeepUntil ||
                    dispatch && line.ThroughUsers>0 && turn.Leave!=line.Last)continue;
                var leg=new Leg(line,here.At,turn.Leave);
                if(Available(leg))Offer(new(turn.Next,turn.Enter),score.Cost+leg.Span,here,turn.Leave);
            }
        }
        if(goal==null)return null;
        List<Leg> legs=[];
        int end=goal.Value.Line.Last;
        while(goal is Entry step){
            legs.Add(new(step.Line,step.At,end));
            var record=reached[step];end=record.Exit;goal=record.Parent;
        }
        if(moving!=null)for(int i=moving.Index-1;i>=0;i--)legs.Add(moving.Path[i]);
        legs.Reverse();
        return legs.ToArray();
    }

    public string? SetRailDestination(Cell from,Cell? to){
        if(HomeTrain(from) is string issue)return issue;
        return ForGroup(from,c=>HomeTrain(c)??(to is Cell target && (c==target || Contents(target)==null || FindPath(c,target,false)==null)?
                "No aligned route to that chest":null),
            c=>{foreach(var line in stops[c]){line.ThroughTo=to;if(to!=null){line.ThroughName=null;line.RoundRobin=false;line.Via=null;}}});
    }

    // A fleet destination belongs to the selected track even after the
    // primary marker rotates. Only the continuation can take a diversion.
    public string? SetFleetDestination(Route line,Cell? to){
        if(!line.Fleet || !HasRoute(line))return "Choose a fleet track";
        if(!line.Home || line.Scheduled)return "Wait for this track to clear";
        if(to is Cell target && (target==line.From || Contents(target)==null ||
            FindPath(line.From,target,false,departure:line)==null))return "No aligned route from this track";
        line.ThroughTo=to==line.To?null:to;
        TrackChanged();CargoRevision++;
        return null;
    }

    // Select the engine at departure. It stays owned by the loading chest
    // even if a later junction changes the route to the final destination.
    Route? ThroughDeparture(Route source,Cell target){
        var stock=Contents(source.From)!;
        if(!source.Home || !Running(source) || stock.Count==0)return null;
        var item=stock.Keys.First();
        if(!ReadyToLeave(source,Math.Min(source.Capacity,stock[item])))return null;
        // A named station's limit holds back trains sent to it directly too.
        if(stationNames.ContainsKey(target) && Claimed(target,source))return null;
        if(Contents(target)==null || !QueueStop(source,target) && !Accepts(target,item,Math.Min(source.Capacity,stock[item])))return null;
        if(source.NoPathAt==railChange)return null;
        // Prefer a clear alternate even when the shorter trunk allows a queue.
        var departure=source.Fleet?source:null;
        var path=FindPath(source.From,target,true,departure:departure)??
            FindPath(source.From,target,true,true,departure:departure);
        if(path==null){source.NoPathAt=railChange;return null;}
        var first=path[0].Line;
        var trip=new Journey(path);
        if(!trip.Free || trip.Range<=0 || !trip.Locate())return null;
        SelectLine(source,first);
        trip.Start();
        Departed(source,target);
        return first;
    }

    // An empty train cannot back along a one-way line: it goes home forward
    // by another way from the far stop. With no way round at all it backs as
    // before. Null: a way round exists but is busy, so wait at the stop.
    Journey? RoundHome(Route run,Journey trip){
        var at=trip.Target;
        bool any=false;
        Leg[]? best=null;
        foreach(var line in OnFrom(trip)){
            if(FindPath(at,run.From,false,departure:line)==null)continue;
            any=true;
            var path=FindPath(at,run.From,true,departure:line,engine:run);
            if(path!=null && (best==null || path.Sum(l=>l.Span)<best.Sum(l=>l.Span)))best=path;
        }
        if(!any)return trip;
        if(best!=null && trip.Onwards(best) is {} next)return next;
        trip.Waiting=true;
        return null;
    }

    // Lines a train can run straight on to from where its journey ends.
    IEnumerable<Route> OnFrom(Journey trip){
        var end=trip.Legs[^1].Line;
        return Turns(end).Where(t=>t.Leave==end.Last && t.Enter==0).Select(t=>t.Next);
    }

    void SelectLine(Route current,Route next){
        if(current==next)return;
        current.Siding=true;
        next.Siding=false;
        routes[current.From]=next;
    }
}
