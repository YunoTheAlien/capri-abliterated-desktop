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
        internal Journey? Trip;
        internal Route? Carrier;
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

    // Cost is actual distance, not number of stations. A held branch, busy
    // span or occupied exit is not a departure option. No replanning in flight.
    Leg[]? FindPath(Cell from,Cell to,bool dispatch){
        var queue=new PriorityQueue<Entry,(float Cost,int Order)>();
        Dictionary<Entry,(float Cost,Entry? Parent,int Exit)> reached=[];
        int order=0;
        void Offer(Entry entry,float cost,Entry? parent,int exit){
            if(dispatch && (entry.Line.Carrier!=null || entry.Line.Stopped || entry.Line.Drain))return;
            if(reached.TryGetValue(entry,out var old) && old.Cost<=cost)return;
            reached[entry]=(cost,parent,exit);
            queue.Enqueue(entry,(cost,order++));
        }
        foreach(var line in stops[from])Offer(new(line,0),0,null,0);
        float best=float.MaxValue;
        Entry? goal=null;
        while(queue.TryDequeue(out var here,out var score)){
            if(score.Cost>=best)break;
            if(reached[here].Cost!=score.Cost)continue;
            var line=here.Line;
            bool Available(Leg leg)=>!dispatch || !line.Sections.Any(s=>
                s.End>=leg.Start && s.Start<=line.DistanceAt(leg.End) && s.Blocked);
            if(line.To==to){
                var last=new Leg(line,here.At,line.Last);
                float total=score.Cost+last.Span;
                if(total<best && Available(last)){best=total;goal=here;}
            }
            foreach(var turn in Turns(line)){
                if(turn.Leave<=here.At || turn.Next.From==from)continue;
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
        legs.Reverse();
        return legs.ToArray();
    }

    public string? SetRailDestination(Cell from,Cell? to){
        if(Outbound(from) is not {Rail:true} train)return "Select a loading chest";
        if(!train.Home)return "Wait for the train to return";
        if(to is Cell target && (from==target || Contents(target)==null || FindPath(from,target,false)==null))
            return "No aligned route to that chest";
        foreach(var line in stops[from])line.ThroughTo=to;
        TrackChanged();
        CargoRevision++;
        return null;
    }

    // Select once at departure. The selected engine stays owned by the
    // loading chest, even while the train traverses somebody else's rail.
    Route? ThroughDeparture(Route source,Cell target){
        var stock=Contents(source.From)!;
        if(!source.Home || !Running(source) || stock.Count==0)return null;
        var item=stock.Keys.First();
        if(Contents(target)==null || !Accepts(target,item,Math.Min(source.Capacity,stock[item])))return null;
        if(source.NoPathAt==railChange)return null;
        var path=FindPath(source.From,target,true);
        if(path==null){source.NoPathAt=railChange;return null;}
        var first=path[0].Line;
        var trip=new Journey(path);
        if(!trip.Free || trip.Range<=0 || !trip.Locate())return null;
        SelectLine(source,first);
        trip.Start();
        return first;
    }

    void SelectLine(Route current,Route next){
        if(current==next)return;
        current.Siding=true;
        next.Siding=false;
        routes[current.From]=next;
    }
}
