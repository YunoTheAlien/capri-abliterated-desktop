using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public static bool IsShaft(Tile t)=>t is VerticalShaft or BevelGear or Axle or WoodGear or IronGear or CastGear;
    static bool Cog(Tile t)=>t is WoodGear or IronGear or CastGear;
    readonly Dictionary<Cell,Tile> machines=[];
    public IReadOnlyDictionary<Cell,Tile> Mechanisms=>machines;
    sealed class Circuit
    {
        public Cell? Source;
        public bool Conflict;
        public readonly List<Cell> Machines=[];
        public readonly List<BeltLine> Belts=[];
    }
    readonly Dictionary<Cell,(Circuit Net,int Sign)> links=[];
    static readonly Cell[] radial=[new(1,0,0),new(-1,0,0),new(0,1,0),new(0,-1,0)];
    void IndexDrive(Cell at,Tile kind){
        if(InBelt(at)){
            if(kind!=Axle && Pulley(at) is {} belt)UnfitBelt(belt);
            links.Clear();
        }
        if(IsShaft(kind) || Wheel(kind) || kind is RotaryQuern or DoubleBellows or TripHammer or PoweredGrinder or MechanicalArm or ProgramBlock){
            if(machines.GetValueOrDefault(at)==kind)return;
            machines[at]=kind;
        }else if(!machines.Remove(at))return;
        machineRegions=null;
        links.Clear();
    }
    // Open belts keep direction between parallel shafts. Meshing gears reverse it.
    // Rebuild on edits, without scanning terrain during rotation.
    void Connect(){
        if(links.Count!=0)return;
        var queue=new Queue<Cell>();
        foreach(var start in machines.Keys){
            if(links.ContainsKey(start))continue;
            var net=new Circuit();
            void Join(Cell at,int direction){
                if(links.TryAdd(at,(net,direction)))queue.Enqueue(at);
                else if(links[at].Sign!=direction)net.Conflict=true;
            }
            Join(start,1);
            while(queue.TryDequeue(out var at)){
                var tile=machines[at];int sign=links[at].Sign;
                if(Wheel(tile)){
                    if(net.Source!=null)net.Conflict=true;
                    net.Source=at;
                }
                if(tile is RotaryQuern or DoubleBellows or TripHammer or PoweredGrinder or MechanicalArm or ProgramBlock)net.Machines.Add(at);
                bool alongX=ShaftAlongX(at);
                // A crown gear turns the horizontal axle downwards. A vertical
                // shaft can only meet a runner below or a drive above.
                if(tile is BevelGear or VerticalShaft){
                    var below=at+new Cell(0,-1,0);
                    if(machines.GetValueOrDefault(below) is VerticalShaft or RotaryQuern)
                        Join(below,tile==BevelGear?-sign:sign);
                }
                if(tile is RotaryQuern or VerticalShaft){
                    var above=at+new Cell(0,1,0);
                    if(machines.GetValueOrDefault(above) is BevelGear or VerticalShaft)
                        Join(above,machines[above]==BevelGear?-sign:sign);
                }
                if(tile==VerticalShaft)continue;
                foreach(var d in shaft){
                    var delta=alongX?new Cell(d.Z,0,0):d;
                    var next=at+delta;
                    if(d.Z>0 && WheelRadius(tile)>1)next+=delta;
                    next=Hub(next);
                    // A paddle cell resolves to the hub. Only a coaxial neighbour can take power.
                    if(machines.ContainsKey(next) && machines[next]!=VerticalShaft && ShaftAlongX(next)==alongX && next.Y==at.Y &&
                       (alongX?next.Z==at.Z:next.X==at.X))Join(next,sign);
                }
                if(Pulley(at) is {} belt && BeltClear(belt)){
                    if(at==belt.Start)net.Belts.Add(Line(belt));
                    Join(belt.Other(at),sign);
                }
                if(Cog(tile))foreach(var d in radial)
                    if(Cog(machines.GetValueOrDefault(at+d)))Join(at+d,-sign);
            }
            if(!net.Conflict && net.Source is Cell wheel)
                foreach(var line in net.Belts)line.Direction(links[line.Belt.Start].Sign==links[wheel].Sign);
        }
    }
    // Game load units. One hammer and one blower share a ten-unit drive.
    public const int HammerLoad=8,BlowerLoad=2;
    public static int Capacity(Tile t)=>t switch{Watermill or Wheel3=>10,Wheel5=>20,Wheel7 or WindRotor or MillRotor or TowerRotor=>40,_=>0};
    int Demand(Circuit c){
        int load=0;
        foreach(var at in c.Machines){
            if(machines[at]==PoweredGrinder){if(devices[at].Work>0)load+=4;}
            else if(machines[at]==RotaryQuern){if(devices[at].Work>0 && !devices[at].HandTurn)load+=2;}
            else if(machines[at] is MechanicalArm or ProgramBlock){
                if(devices[at].Steps.Count>0 || signalPorts.ContainsKey(at))load++;
            }
            else if(machines[at]==TripHammer){
                if(OrderAt(at) is {} job && job.Hits<job.Strikes())load+=HammerLoad;
            }else if(Furnace(at) is Cell f && OrderAt(f)!=null)load+=BlowerLoad;
        }
        return load;
    }
    public bool Powered(Cell at,int extra=0){
        Connect();
        return links.TryGetValue(at,out var link) && !link.Net.Conflict && link.Net.Source is Cell m &&
            mills[m].Engaged && mills[m].Turns(DriveReady(m)) && Demand(link.Net)+extra<=Capacity(machines[m]);
    }
    public string ShaftHint(Cell at){
        Connect();
        if(Pulley(at) is {} belt && !BeltClear(belt))return "Blocked drive belt";
        if(!links.TryGetValue(at,out var link) || link.Net.Source==null)return "Connect a shaft";
        if(link.Net.Conflict)return "Conflicting drives";
        var source=link.Net.Source.Value;
        int load=Demand(link.Net),capacity=Capacity(machines[source]);
        if(load>capacity)return $"Overloaded shaft · {load}/{capacity}";
        if(mills[source].Braked)return $"Brake on · {load}/{capacity}";
        return Powered(at)?$"12 rpm · {load}/{capacity}":Wind(machines[source])?"Expose sails to sky":"Check the waterwheel";
    }
    public double ShaftTurns(Cell at){
        if(DeviceAt(at) is {HandTurn:true,Work:>0} manual)return 1-manual.Work/(double)HandCycle;
        if(displayedMotors!=null)return displayedMotors.GetValueOrDefault(at)/(double)CycleMs;
        Connect();
        var link=links[at];
        if(link.Net.Source is not Cell m)return 0;
        var drive=mills[m];
        if(at!=m && !drive.Engaged)return 0;
        return link.Sign*links[m].Sign*(drive.Phase/(double)CycleMs);
    }
}
