using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    readonly Dictionary<Cell,WaterwheelDrive> mills=[];
    readonly HashSet<Cell> blowers=[];
    public WaterwheelDrive? DriveAt(Cell at)=>mills.GetValueOrDefault(at);
    static readonly Cell[] shaft=[new(0,0,1),new(0,0,-1)];
    static readonly Cell[] nozzle=[new(1,0,0),new(-1,0,0)];

    // Pick the outlet along X independently of furnace placement order.
    public Cell? Furnace(Cell blower){
        foreach(var d in nozzle)if(Block(blower+d)==Forge)return blower+d;
        return null;
    }
    public Cell? PowerSource(Cell forge){
        foreach(var d in nozzle){
            var b=forge+d;
            if(blowers.Contains(b) && Furnace(b)==forge && Powered(b))return b;
        }
        return null;
    }
    public string BlowerHint(Cell blower){
        if(Furnace(blower) is not Cell f)return "Place a forge beside the nozzle";
        if(!Powered(blower))return ShaftHint(blower);
        if(PowerSource(f)!=blower)return "Check the waterwheel";
        return OrderAt(f)==null?"Bellows idle":"Powered bellows · "+ForgeHeat(f)+"% heat";
    }
    bool DriveReady(Cell hub){
        if(!Wind(machines[hub]))return Wet(hub);
        // Test above the outboard tip, clear of the hub and its support.
        int rise=WheelRadius(machines[hub])+1;
        var tip=hub+(ShaftAlongX(hub)?new Cell(1,rise,0):new Cell(0,rise,1));
        return !Sheltered(tip);
    }
    public string WheelHint(Cell at){
        var d=mills[at];
        if(!d.Braked){
            if(!DriveReady(at))return Wind(machines[at])?"Expose sails to sky":"Needs water · RMB brake";
            if(d.Engaged && !Powered(at))return ShaftHint(at)+" · RMB brake";
            if(d.WoodLeft==TimeSpan.Zero || d.IronLeft==TimeSpan.Zero)return "Missing gear · RMB brake";
            return (d.Engaged?$"Driving {Demand(links[at].Net)}/{Capacity(machines[at])}":"Freewheeling")+" · RMB brake";
        }
        if(d.Engaged)return "RMB release brake · Shift + RMB disconnect";
        if(d.WoodLeft==TimeSpan.Zero)return "Fit wooden gear · RMB";
        if(d.IronLeft==TimeSpan.Zero)return "Fit iron gear · RMB";
        return "Shift + RMB engage clutch · RMB release brake";
    }

    public bool AtSpout(Cell mould){
        foreach(var dir in nozzle){
            var forge=mould+dir;
            if(Block(forge)==Forge && blowers.Contains(forge+dir) && Furnace(forge+dir)==forge)return true;
        }
        return false;
    }
    public int PoweredPours {get;private set;}
    public long DriveTime {get;private set;}
    public const int CycleMs=5000;
    // One lobe per revolution. The follower rides the pin, then drops to
    // the work face at exactly the wrap counted by RunMachines.
    public static double HammerLift(double turns){
        double t=Math.Abs(turns)%1;
        const double peak=.9375;
        return t<=peak ? (t<.7?0:Math.Max(0,7.5*Math.Cos((t-peak)*2*Math.PI)-4.5))
                       : 3*(1-Math.Pow((t-peak)/(1-peak),2));
    }
    // One revolution takes five seconds at direct speed. The follower
    // descends through the first half turn and draws air on the return.
    public static double Travel(double turns){
        double a=turns*2*Math.PI,s=Math.Sin(a);
        return (1-Math.Cos(a)+4-Math.Sqrt(16-s*s))/2;
    }
    void RunMachines(int ms){
        Connect();
        foreach(var (wheel,drive) in mills){
            if(!drive.Turns(DriveReady(wheel)))continue;
            var net=links[wheel].Net;
            if(!drive.Engaged){drive.Phase=(int)((drive.Phase+(long)ms)%CycleMs);continue;}
            if(net.Conflict || net.Source!=wheel)continue;
            int demand=Demand(net);
            if(demand>Capacity(machines[wheel]))continue;
            int before=drive.Phase;
            int used=demand==0?ms:(int)drive.Advance(TimeSpan.FromMilliseconds(ms),true,true).TotalMilliseconds;
            long end=before+(long)used;
            drive.Phase=(int)(end%CycleMs);
            foreach(var line in net.Belts)
                if(line.Advance(used*links[line.Belt.Start].Sign*links[wheel].Sign))CargoRevision++;
            if(demand==0)continue;
            DriveTime+=used;
            foreach(var machine in net.Machines){
                if(machines[machine]==RotaryQuern){
                    if(!devices[machine].HandTurn)Grind(devices[machine],used);
                    continue;
                }
                if(machines[machine]==PoweredGrinder){Grind(devices[machine],used);continue;}
                if(machines[machine] is MechanicalArm or ProgramBlock)continue;
                if(machines[machine]==TripHammer){
                    if(OrderAt(machine) is {} hammer && hammer.Hits<hammer.Strikes())
                        hammer.Hits=Math.Min(hammer.Strikes(),hammer.Hits+(int)(end/CycleMs));
                    continue;
                }
                if(Furnace(machine) is not Cell at || PowerSource(at)!=machine || OrderAt(at) is not {} job)continue;
                if(job.Recipe().Parts.Any(p=>job.Missing(p)>0))continue;
                double Push(int phase)=>phase>=CycleMs/2?1:Travel(phase/(double)CycleMs);
                int heat=(int)Math.Round(45000*(end/CycleMs+Push(drive.Phase)-Push(before)));
                if(heat>0)fire[at]=Math.Min(playTime+100000,Math.Max(playTime,fire.GetValueOrDefault(at))+heat);
                if(job.Product!=HotCrucible || ForgeHeat(at)<PourHeat)continue;
                var outlet=at+new Cell(at.X-machine.X,0,0);
                if(Block(outlet)!=GearMould)continue;
                SetOrder(at,null);
                Set(outlet,MillCasting);PoweredPours++;
            }
        }
    }
}

public sealed partial class ExplorerState
{
    public string UseWheel(Valley land,Cell at,bool clutch){
        if(Trace(land)?.Target!=at || land.DriveAt(at) is not {} d)return "Out of reach";
        if(clutch){
            if(!d.Clutch(!d.Engaged))return d.Braked?land.WheelHint(at):"Apply the brake first";
        }else if(Held() is WoodGear or CastGear or IronGear && d.Braked && !d.Engaged){
            var part=Held();
            var key=part==WoodGear?GearWork.Wood:GearWork.Iron;
            if(!Creative && Bag.GetValueOrDefault(part)<1)return "Bring a gear";
            if(!d.Install(key))return land.WheelHint(at);
            if(part!=WoodGear)d.Cast=part==CastGear;
            if(!Creative)Spend(part);
        }else d.Brake(!d.Braked);
        return land.WheelHint(at);
    }
}
