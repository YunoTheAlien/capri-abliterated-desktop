using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // By default one consist works the sidings of a source. Fleet mode gives
    // each direct line its own train and keeps the idle ones off the platform.
    public enum RailLight { Clear, Stop, Reserved, Occupied }
    public readonly record struct Pier(Vector3 Top,int Base);
    public sealed partial class Route
    {
        internal int Gauge;
        internal bool Circuit;
        internal readonly List<Section> Blocks=[];
        internal void SetCircuitBlocks(){
            Blocks.Clear();
            if(!Circuit || !RunsForward || RunsBack)return;
            float start=-HalfLength-.35f;
            foreach(var post in Fittings.OrderBy(m=>m.Part.Along)){
                float pos=post.Part.Along;
                if(post.Part.Kind!=FittingKind.Signal || pos-start<Spacing+6 || Length-pos<Spacing+5 ||
                    Signals.Any(s=>s.Start-Spacing<pos && s.End+Spacing>pos))continue;
                Blocks.Add(new(this,start){End=pos});
                start=pos;
            }
            if(Blocks.Count!=0)Blocks.Add(new(this,start){End=Length+HalfLength+.35f});
        }
        public bool Heavy=>Gauge==2;
        public bool Siding {get;internal set;}
        public bool Fleet {get;internal set;}
        public bool Relay {get;internal set;}
        // An idle relay train waits off the shared platform, not across the approach.
        public bool Stabled=>Vacant || Manual==null && Home && (Fleet || Siding || Relay);
        public bool Hold {get;internal set;}
        public SignalRule? Rule {get;internal set;}
        internal bool Red;
        public bool Stopped=>Hold || Red;
        public bool Home=>Count==0 && Clock>=ReturnAt;
        public bool Returning=>Count==0 && !Home;
        public float HalfLength=>Heavy?5:.75f;
        public float Width=>Heavy?2.5f:.72f;
        public float TrainCentre(float fraction)=>(Heavy?HalfLength:0)+fraction*
            (Trip?.Range??(Heavy?Length-2*HalfLength:Length));
        public float Centre=>TrainCentre(CartPosition);
        public readonly List<Pier> Piers=[];
        internal readonly HashSet<Cell> Space=[];
        internal readonly HashSet<Cell> Feet=[];
        internal readonly List<Conflict> Crossings=[];
        internal readonly List<Section> Sections=[];
        public IReadOnlyList<Section> Signals=>Sections;
        public Vector3 Along(float s)=>OnPath(s/Length);
        public Vector3 Axis(float s)=>Vector3.Normalize(Along(s+.2f)-Along(s-.2f));
        internal float DistanceAt(int sample)=>distance[sample];
        internal void Split(){
            Sections.Clear();
            foreach(var c in Crossings.OrderBy(c=>c.Start)){
                // Chain adjacent fouling limits. Never wait between junctions
                // unless a whole consist and a braking step fit in the gap.
                if(Sections.Count==0 || c.Start>Sections[^1].End+4)
                    Sections.Add(new(this,c.Start));
                var zone=Sections[^1];
                c.Zone=zone;
                zone.End=Math.Max(zone.End,c.End);
                zone.Links.Add(c);
            }
            SetCircuitBlocks();
        }
    }

    internal sealed class Conflict(float start,float end)
    {
        public readonly float Start=start,End=end;
        public Conflict Opposite=null!;
        public Section Zone=null!;
    }
    public sealed class Section(Route line,float start)
    {
        internal readonly List<Conflict> Links=[];
        internal byte? DisplayLights;
        internal Route Owner=>line;
        internal bool BlockEntry=>start>0 && line.Blocks.Contains(this);
        public float Start=>start;
        public float End {get;internal set;}
        internal bool Contains(float at)=>at>=Start && at<=End;
        internal Route? Claim;
        internal bool Inside;
        Route? PilotInside(Route? train){
            if(line.Visitors!=null)foreach(var engine in line.Visitors)
                if(engine!=train && engine.Manual!.Here.At+engine.HalfLength>=Start &&
                    engine.Manual.Here.At-engine.HalfLength<=End)return engine;
            return null;
        }
        internal Route? Blocker(Route? train){
            if(Claim!=null && Claim!=train)return Claim;
            if(PilotInside(train) is {} here)return here;
            foreach(var link in Links){
                var zone=link.Opposite.Zone;
                if(zone.Claim is {} other && other!=train)return other;
                if(zone.PilotInside(train) is {} visitor)return visitor;
            }
            return null;
        }
        internal bool BlockedFor(Route? train)=>Blocker(train)!=null;
        internal bool Blocked=>BlockedFor(null);
        public RailLight Aspect(bool reverse){
            if(DisplayLights is byte lights)return (RailLight)((lights>>(reverse?2:0))&3);
            if(Claim!=null)return Inside?RailLight.Occupied:RailLight.Reserved;
            if(Blocked || !reverse && line.Home && line.Stopped)return RailLight.Stop;
            return RailLight.Clear;
        }
    }

    // The spatial index is changed by building and removing track, not by
    // moving a train. Only inspect samples in neighbouring horizontal bins.
    readonly Dictionary<(int X,int Z),List<(Route Line,int Sample)>> railGrid=[];
    readonly Dictionary<Cell,int> bearing=[];
    readonly Dictionary<Cell,int> destinations=[];
    static (int X,int Z) Bin(Vector3 p)=>((int)MathF.Floor(p.X/8),(int)MathF.Floor(p.Z/8));
    static void Ref(Dictionary<Cell,int> cells,Cell at,int amount){
        int count=cells.GetValueOrDefault(at)+amount;
        if(count==0)cells.Remove(at);else cells[at]=count;
    }
    public bool HasRoute(Route run)=>stops.TryGetValue(run.From,out var lines) && lines.Contains(run);

    sealed class RailSweep(Route other)
    {
        public readonly Route Other=other;
        public float First=float.MaxValue,Last,TheirFirst=float.MaxValue,TheirLast;
        public void Touch(float a,float b){
            First=Math.Min(First,a); Last=Math.Max(Last,a);
            TheirFirst=Math.Min(TheirFirst,b); TheirLast=Math.Max(TheirLast,b);
        }
        public void Link(Route run){
            // A corner of the long vehicle can lead its centre through a curve.
            // Include the ends, plus a little room for sampling and rounding.
            var here=new Conflict(First-run.HalfLength-.35f,Last+run.HalfLength+.35f);
            var there=new Conflict(TheirFirst-Other.HalfLength-.35f,TheirLast+Other.HalfLength+.35f);
            here.Opposite=there;there.Opposite=here;
            run.Crossings.Add(here);Other.Crossings.Add(there);
            Other.Split();
        }
    }

    string? SurveyRail(Route line,List<RailSweep> links,bool loading){
        if(line.Heavy && line.Length<12)return "Allow 12 blocks for the train";
        Dictionary<Route,RailSweep> overlap=[];
        List<RailSweep> encounters=[];
        for(int i=0;i<line.Path.Count;i++){
            var p=line.Path[i];var (x,z)=Bin(p);
            if(i>0 && line.Heavy){
                var d=p-line.Path[i-1];
                var flat=new Vector2(d.X,d.Z);
                if(MathF.Abs(d.Y)*16>flat.Length()+.0005f)return "Train grade exceeds 1 in 16";
                if(i>1){
                    var e=line.Path[i-1]-line.Path[i-2];
                    var prev=new Vector2(e.X,e.Z);
                    float sin=Math.Abs(e.X*d.Z-e.Z*d.X)/(flat.Length()*prev.Length());
                    if(36*sin>(flat+prev).Length()+.001f)return "Train needs a wider bend";
                }
            }
            for(int bx=x-1;bx<=x+1;bx++)for(int bz=z-1;bz<=z+1;bz++){
                if(!railGrid.TryGetValue((bx,bz),out var samples))continue;
                foreach(var (other,j) in samples){
                    var d=p-other.Path[j];
                    float width=line.Width+other.Width+.56f;
                    if(d.X*d.X+d.Z*d.Z>width*width)continue;
                    if(d.Y>(other.Heavy?6:3) || -d.Y>(line.Heavy?6:3))continue;
                    if(line.Gauge==0 && other.Gauge==0)continue;
                    if(Math.Abs(d.Y)>1)return "Raise the bridge for train clearance";
                    // Samples on the new line arrive in travel order. Two
                    // remote diamonds are not one continuous shared track.
                    // Split() still chains them independently on either side
                    // if that vehicle has no safe waiting space.
                    float here=line.DistanceAt(i);
                    if(!overlap.TryGetValue(other,out var hit) || here>hit.Last+2){
                        overlap[other]=hit=new(other);
                        encounters.Add(hit);
                    }
                    hit.Touch(here,other.DistanceAt(j));
                }
            }
        }
        foreach(var hit in encounters){
            var other=hit.Other;
            // Through trains may now use different branches of one source.
            if(other.From==line.From){
                if(!loading && other.Scheduled)return "Wait for the junction to clear";
                links.Add(hit);continue;
            }
            if((Contents(line.From)!=null || freightStops.ContainsKey(line.From)) && hit.First<=line.TrainCentre(0)+line.HalfLength+.35f && other.To!=line.From ||
               (Contents(other.From)!=null || freightStops.ContainsKey(other.From)) && hit.TheirFirst<=other.TrainCentre(0)+other.HalfLength+.35f && line.To!=other.From)
                return "Leave room for a parked train";
            if(!loading && (!other.Home || other.Scheduled))return "Wait for the other train to return";
            links.Add(hit);
        }
        return null;
    }

    readonly Dictionary<Cell,int> railSpace=[];
    string? SurveySupports(Route line){
        // The platform carries the terminal. Seek a firm bed
        // beneath a suspended terminal, and skip water but not machinery.
        for(int n=0;;n++){
            float s=Math.Min(line.Length,n*20);
            bool terminal=n==0 || s==line.Length;
            var top=line.Along(s);
            var cell=Cell.At(top);
            if(terminal)cell=cell with{Y=cell.Y-2};
            else cell=cell with{Y=cell.Y-1};
            if(!terminal && line.Length-s<.75f)continue;
            if(ProbePier(cell,line.Feet,out int floor) is string issue)return issue;
            if(floor<top.Y-(terminal?1.5f:0))line.Piers.Add(new(top,floor));
            if(s==line.Length)break;
        }
        return null;
    }

    string? ProbePier(Cell cell,ICollection<Cell> feet,out int floor,bool manual=false){
        floor=0;
        for(int depth=0;depth<512;depth++){
            if(!Inside(cell))break;
            if(OnTrack(cell) && (manual || !bearing.ContainsKey(cell)) || Reserved(cell) || InBelt(cell))
                return "Pier crosses another route";
            var kind=Block(cell);
            if(kind==Lava || Device(kind) || kind is Chest or Pedestal or SoulConverter or TripHammer ||
                IsShaft(kind) || Wheel(kind) || Station(kind))return "Pier blocked";
            feet.Add(cell);
            if(Solid(kind)){floor=cell.Y+1;return null;}
            if(kind!=Air && kind!=Water && !Loose(kind))return "Pier blocked";
            cell=cell with{Y=cell.Y-1};
        }
        return "No bearing in reach";
    }

    void Register(Route line,List<RailSweep> links){
        if(line.Rail){
            switches.Clear();physicalPoints.Clear();fixturesDirty=true;TrackChanged();
            line.Notify=TrackChanged;
        }
        if(!stops.TryGetValue(line.From,out var lines))stops[line.From]=lines=[];
        lines.Add(line);
        line.Circuit=TrunkFleet!=0 && line.Heavy;
        Ref(destinations,line.To,1);
        line.Relay=destinations.ContainsKey(line.From);
        if(stops.TryGetValue(line.To,out var next))
            foreach(var onward in next)onward.Relay=true;
        if(!line.Siding)routes.Add(line.From,line);
        foreach(var cell in line.Space){
            Ref(reservedTrack,cell,1);
            if(line.Rail)Ref(railSpace,cell,1);
        }
        foreach(var foot in line.Feet){
            Ref(reservedTrack,foot,1);
            Ref(bearing,foot,1);
        }
        if(line.Rail){
            for(int i=0;i<line.Path.Count;i++){
                var bin=Bin(line.Path[i]);
                if(!railGrid.TryGetValue(bin,out var bucket))railGrid[bin]=bucket=[];
                bucket.Add((line,i));
            }
            foreach(var hit in links)hit.Link(line);
            line.Split();
        }
        CargoRevision++;
    }

    public bool ThroughStop(Route line)=>destinations.GetValueOrDefault(line.To)==1 &&
        Routes.Any(other=>other!=line && (other.ThroughTo==line.To ||
            StationName(line.To) is string here && new[]{other.ThroughName,other.Via}.Any(name=>name!=null &&
            string.Equals(name,here,StringComparison.OrdinalIgnoreCase) && Stations(name).Count()==1)));
    public bool Unlink(Route line){
        if(line.Pending.Count!=0 || freightStops.Values.Any(s=>s.From==line.From && s.To==line.To))return false;
        // Removing a sibling can demote a fleet to one train and hide a
        // parked engine. Preserve its home, current path and return path.
        if(Routes.Any(t=>t.QueuedStops?.Any(s=>s.At==line.From || s.At==line.To)==true))return false;
        if(driven.Any(t=>t.Schedule is {} plan && (plan.Anchor.Line==line || plan.Berth==line.From || plan.Berth==line.To ||
            plan.Stops.Any(s=>s.At==line.From || s.At==line.To))))return false;
        if(driven.Any(t=>t.From==line.From || t.Manual!.Here.Line==line ||
            t.Manual.Trail.Any(s=>s.Start.Line==line) || t.Manual.Goal?.Line==line ||
            t.Manual.Moves.Any(m=>m.Start.Line==line)))return false;
        if(line.VehicleName!=null || line.Kit.Rack!=null || line.Body!=null || ThroughStop(line))return false;
        if(!HasRoute(line) || !line.Home || !routes[line.From].Home || line.Scheduled ||
            line.Crossings.Any(c=>!c.Opposite.Zone.Owner.Home || c.Opposite.Zone.Owner.Scheduled))return false;
        if(line.Rail){
            switches.Clear();physicalPoints.Clear();fixturesDirty=true;TrackChanged();line.Notify=null;
            foreach(var at in handoffs.Where(p=>p.Value.Line==line).Select(p=>p.Key).ToArray())handoffs.Remove(at);
        }
        var lines=stops[line.From];
        foreach(var fitting in line.Extras)ReserveFitting(fitting,-1);
        if(line.Rule!=null)BindSignal(line,null);
        lines.Remove(line);
        if(lines.Count==0){
            stops.Remove(line.From);routes.Remove(line.From);
        }else if(!line.Siding){
            routes[line.From]=lines[0];lines[0].Siding=false;
        }
        if(lines.Count==1)lines[0].Fleet=false;
        Ref(destinations,line.To,-1);
        if(!destinations.ContainsKey(line.To) && stops.TryGetValue(line.To,out var next))
            foreach(var onward in next)onward.Relay=false;
        foreach(var c in line.Space){
            Ref(reservedTrack,c,-1);
            if(line.Rail)Ref(railSpace,c,-1);
        }
        foreach(var foot in line.Feet){
            Ref(reservedTrack,foot,-1);Ref(bearing,foot,-1);
        }
        if(line.Rail){
            foreach(var bin in line.Path.Select(Bin).Distinct()){
                var bucket=railGrid[bin];
                bucket.RemoveAll(s=>s.Line==line);
                if(bucket.Count==0)railGrid.Remove(bin);
            }
            foreach(var link in line.Crossings){
                var other=link.Opposite.Zone.Owner;
                other.Crossings.Remove(link.Opposite);
                other.Split();
            }
        }
        CargoRevision++;return true;
    }

    public string? BuildRoute(Cell from,Cell to,bool rail,Guide[] guides,int kits,bool heavy=false)=>
        Lay(from,to,rail,guides,kits,heavy?2:rail?1:0,false,null,out _);

    public string? PreviewRail(Cell from,Cell to,Guide[] guides,bool heavy,out Route? run)=>
        Lay(from,to,true,guides,int.MaxValue,heavy?2:1,true,null,out run);

    string? Lay(Cell from,Cell to,bool rail,Guide[] guides,int kits,int gauge,bool preview,RouteSave? save,out Route? result){
        result=null;
        if(!Inside(from) || !Inside(to) || (rail?!RailPort(from) || !RailPort(to):Contents(from)==null || Contents(to)==null))
            return "Choose separate loading and delivery chests";
        if(destinations.ContainsKey(from) || stops.ContainsKey(to)){
            if(!rail || Routes.Any(r=>(r.To==from || r.From==to) && (!r.Rail || r.Heavy!=(gauge==2))))
                return "Use matching rails at a relay";
        }
        bool loading=save!=null;
        if(rail && !loading && stops.TryGetValue(to,out var arrivals) && arrivals.Any(r=>r.Manual!=null))
            return "Return the train to automatic before adding a relay";
        bool branch=stops.TryGetValue(from,out var lines);
        if(lines!=null){
            if(!rail || lines.Any(r=>!r.Rail || r.Heavy!=(gauge==2)))return "Use the same rail gauge";
            if(!loading && (!routes[from].Home || lines.Any(r=>r.Manual!=null)))return "Wait for the train to return";
            if(!loading && linksBusy(lines))return "Wait for the junction to clear";
        }
        static bool linksBusy(List<Route> routes)=>routes.Any(r=>r.Scheduled ||
            r.Crossings.Any(c=>!c.Opposite.Zone.Owner.Home || c.Opposite.Zone.Owner.Scheduled));
        if(destinations.ContainsKey(to) && (!rail || Routes.Any(r=>r.To==to && (!r.Rail || r.Heavy!=(gauge==2)))))
            return "Choose a matching terminal";
        if(Curve(from,to,rail,guides,out var run) is string issue)return issue;
        var line=run!;
        line.Gauge=gauge;
        line.Siding=save?.Siding??branch;
        line.Fleet=save?.Fleet??(branch && lines![0].Fleet);
        if(line.Cost>kits)return $"Need {line.Cost} kits";
        if(lines!=null && lines.Any(r=>r.To==to && r.Path.SequenceEqual(line.Path)))return "Route already connected";
        line.Space.UnionWith(TrackCells(line));
        if(line.Space.Any(c=>!Inside(c) || Reserved(c) || InBelt(c) || Block(c)!=Air ||
            OnTrack(c) && (!rail || !railSpace.ContainsKey(c) || bearing.ContainsKey(c))))
            return "Clear the route first";
        List<RailSweep> links=[];
        if(rail){
            if(!loading){
                var issueAtPoint=CheckPoints(line);
                physicalPoints.Remove(line);
                if(issueAtPoint!=null)return issueAtPoint;
            }
            if(SurveyRail(line,links,loading) is string fault)return fault;
            if(gauge!=0 && SurveySupports(line) is string problem)return problem;
            if(branch && !loading){
                line.Drain=lines![0].Drain;
                line.Leave=lines[0].Leave;line.LeaveAfter=lines[0].LeaveAfter;
                if(!line.Fleet){line.ThroughTo=lines[0].ThroughTo;line.ThroughName=lines[0].ThroughName;line.RoundRobin=lines[0].RoundRobin;line.Via=lines[0].Via;line.Group=lines[0].Group;}
            }
        }
        if(!preview)Register(line,links);
        result=line;
        return null;
    }

    public sealed record SignalRule(Cell Controller,Cell Chest,Tile Match);
    readonly HashSet<Route> controlled=[];
    readonly Dictionary<Cell,int> signalPorts=[];
    public bool BindSignal(Route line,SignalRule? rule){
        if(!line.Rail || !HasRoute(line))return false;
        if(rule!=null){
            if(!Inside(rule.Controller) || !Inside(rule.Chest) || Block(rule.Controller)!=ProgramBlock ||
                Contents(rule.Chest)==null || !Items.Known(rule.Match) || rule.Match==Floor ||
                !InRange(rule.Controller,rule.Chest,6) || !line.Path.Any(p=>InRange(rule.Controller,Cell.At(p),6)))
                return false;
            controlled.Add(line);
        }else controlled.Remove(line);
        if(line.Rule is {} old){Ref(signalPorts,old.Controller,-1);Ref(signalPorts,old.Chest,-1);}
        if(rule!=null){Ref(signalPorts,rule.Controller,1);Ref(signalPorts,rule.Chest,1);}
        line.Rule=rule;
        ReadSignal(line);CargoRevision++;return true;
    }

    void ReadSignal(Route line){
        bool red=false;
        if(line.Rule is {} rule){
            var stock=Contents(rule.Chest);
            red=stock==null || DeviceAt(rule.Controller) is not {Paused:false} ||
                (rule.Match==Air?stock.Count>0:stock.ContainsKey(rule.Match));
        }
        if(red!=line.Red){line.Red=red;TrackChanged();CargoRevision++;}
    }

    public bool HoldSignal(Route line,bool stop){
        if(!line.Rail || !HasRoute(line))return false;
        line.Hold=stop;TrackChanged();CargoRevision++;return true;
    }

    bool Accepts(Cell target,Tile item,int count,bool liquid=false){
        if(!MayUnload(target))return false;
        if(liquid)return Vessels(target).Sum(at=>RainCapacity(Block(at))-RainWater(at))>=count;
        target=CargoAt(target);
        if(Contents(target) is not {} store)return false;
        return (store.Count<StorageSlots(target) || store.ContainsKey(item)) &&
            store.GetValueOrDefault(item)<=100000000-count;
    }

    public string? SetRailFleet(Cell from,bool enabled){
        if(Outbound(from) is not {Rail:true} source)return "Choose a rail loading chest";
        var lines=stops[from];
        if(enabled && lines.Count<2)return "Add a second track from this chest";
        if(source.Fleet==enabled)return null;
        if(lines.Any(r=>r.Vacant || r.Siding && r.Body!=null))return "Replace the missing train or remove its body first";
        if(!enabled && lines.Any(r=>r.Siding && r.VehicleName!=null))return "Clear other train names first";
        if(!enabled && lines.Any(r=>r.Siding && r.Kit.Rack!=null))return "Remove other train upgrades first";
        if(lines.Any(r=>r.Bound))return "Clear through routes first";
        if(lines.Any(r=>!r.Home || r.Manual!=null || r.Scheduled))return "Drain and wait for trains to return";
        foreach(var line in lines)line.Fleet=enabled;
        TrackChanged();CargoRevision++;
        return null;
    }

    // Give each service one pulse. The primary line remembers the last launch
    // so short, busy branches cannot take every load from the same chest.
    void AdvanceFleet(List<Route> lines){
        var last=routes[lines[0].From];
        int start=lines.IndexOf(last)+1;
        for(int i=0;i<lines.Count;i++){
            var line=lines[(start+i)%lines.Count];
            if(line.Schedule!=null)continue;
            line.Mark();
            bool home=line.Home;
            if(home && line.Bound && (Through(line) is not Cell target || ThroughDeparture(line,target)==null))continue;
            if(!AdvanceRoute(line))continue;
            if(home && !line.Home){SelectLine(last,line);last=line;}
            CargoRevision++;
        }
    }

    // Pick the locomotive at home. A loaded train stays with its source
    // even when Reconsider changes an upcoming junction.
    Route? Dispatch(List<Route> lines){
        var current=routes[lines[0].From];
        if(current.Home && current.Bound)return Through(current) is Cell target?ThroughDeparture(current,target):null;
        if(lines.Count==1 || !current.Rail || !current.Home || !Running(current))return current;
        int n=Available(current,out var item,out bool liquid);
        if(n==0)return current;
        int start=lines.IndexOf(current);
        for(int i=0;i<lines.Count;i++){
            var choice=lines[(start+i+(current.ReturnAt>0?1:0))%lines.Count];
            if(choice.Vacant || !choice.RunsForward || choice.Scheduled || choice.Stopped || choice.Drain || choice.Sections.Any(s=>s.Blocked) ||
                !Accepts(choice.To,item,n,liquid))continue;
            SelectLine(current,choice);
            return choice;
        }
        return current;
    }

    public (Route Line,float Along)? AimRail(Vector3 eye,Vector3 direction,float reach,bool includeStrips=false){
        if(!float.IsFinite(reach) || reach<=0 || railGrid.Count==0)return null;
        float best=.45f*.45f;
        (Route,float)? found=null;
        var (x,z)=Bin(eye);
        int radius=(int)Math.Ceiling((Math.Min(reach,16)+1.2f)/8);
        for(int i=x-radius;i<=x+radius;i++)for(int j=z-radius;j<=z+radius;j++){
            if(!railGrid.TryGetValue((i,j),out var samples))continue;
            foreach(var (line,k) in samples){
                var delta=line.Path[k]-eye;
                Test(delta);
                if(includeStrips){
                    var side=line.SideAt(line.DistanceAt(k))*line.HalfGauge;
                    Test(delta+side);Test(delta-side);
                }
                void Test(Vector3 v){
                    float t=Vector3.Dot(v,direction);
                    if(t<0 || t>reach)return;
                    float d=(v-t*direction).LengthSquared();
                    if(d<best){best=d;found=(line,line.DistanceAt(k));}
                }
            }
        }
        return found;
    }
}
