namespace BlockPlacer.Gameplay;

public enum GearJob { Wood, Chisel, ForgedIron, CastIron }
public enum BenchStep { PackSand, Trim, Hammer, Cut, Grind, Refine, Ready, Collected }

// A workpiece belongs to the station. The host supplies its stock and monotonic
// simulation time in milliseconds. Target numbers are local to the workpiece.
public sealed class GearWork
{
    public const string Wood="large_gear",Iron="gear",Chisel="iron_chisel";
    public const int HeatMs=9000;
    public GearJob Job {get;}
    public BenchStep Step {get;private set;}
    public string Output=>Job switch {GearJob.Wood=>Wood,GearJob.Chisel=>Chisel,_=>Iron};
    public int Targets=>work.Length;
    public int Left(int target)=>work[target];
    public int Remaining=>work.Sum();
    public int HeatLeft(long now)=>Step==BenchStep.Hammer && now>=0 ?
        (int)Math.Clamp(hotUntil-now,0,HeatMs):0;

    int[] work=[];
    long hotUntil,lastTime,nextRepeat;
    readonly bool fineEdge;

    readonly int batch;
    readonly bool roughOnly;
    readonly bool wheelOnly;
    internal GearWork(GearJob job,bool fine,long now,int count=1,Random? random=null,Tile product=Tile.Air){
        wheelOnly=product==Tile.WoodWheel;
        roughOnly=product is Tile.ChiselBlank or Tile.GearCasting;
        batch=count;
        Job=job;fineEdge=fine;lastTime=now;
        switch(job){
            case GearJob.CastIron or GearJob.Chisel when product is Tile.IronChisel or Tile.CastGear:
                Set(BenchStep.Grind,[1,1,1]);break;
            case GearJob.Wood when product==Tile.WoodGear:Set(BenchStep.Cut,[6]);break;
            case GearJob.Wood: Set(BenchStep.Trim,fine?[1,1,1]:[2,2,2]);break;
            case GearJob.ForgedIron:
                int[] blows=[4,2,3,1,3];
                (random??Random.Shared).Shuffle(blows);
                Set(BenchStep.Hammer,blows);
                hotUntil=now+HeatMs;
                break;
            default:Set(BenchStep.PackSand,[1]);break;
        }
    }

    // The same stock keys as the station host. Pay only after checking the
    // whole recipe. Patterns, edge tools and hammers stay in the player's kit.
    public static GearWork? Start(GearJob job,Dictionary<string,int> stock,long now){
        if(!Enum.IsDefined(job) || now<0 || now>long.MaxValue-HeatMs)return null;
        bool Has(string item)=>stock.GetValueOrDefault(item)>0;
        var parts=job switch{
            GearJob.Wood=>new[]{"planks","stick"},
            GearJob.Chisel=>["stick","sand","iron_ingot"],
            GearJob.CastIron=>["sand","iron_ingot"],
            _=>["iron_ingot"]
        };
        bool equipped=job switch{
            GearJob.Wood=>Has("stone_chisel") || Has(Chisel),
            GearJob.Chisel=>Has("flint") && Has("cross_peen_hammer"),
            GearJob.CastIron=>Has(Wood),
            _=>Has(Chisel) && Has("cross_peen_hammer")
        };
        if(!equipped || !parts.All(Has))return null;
        foreach(var item in parts)if(--stock[item]==0)stock.Remove(item);
        return new(job,Has(Chisel),now);
    }

    void Set(BenchStep step,int[] targets){
        Step=step;work=targets;
        if(targets.Length>0){
            int extra=CraftWork.Actions(work.Sum(),batch)-work.Sum();
            for(int i=0;i<extra;i++)work[i%work.Length]++;
        }
        // A held action never crosses into a new operation without a new press.
        nextRepeat=long.MaxValue;
    }

    public bool Reheat(long now){
        if(Step!=BenchStep.Hammer || now<lastTime || now>long.MaxValue-HeatMs)return false;
        lastTime=now;hotUntil=now+HeatMs;nextRepeat=long.MaxValue;
        return true;
    }

    // One completed action per press or repeat. The caller resolves the 3D
    // contact to a target and checks access before applying any station work.
    public bool Apply(BenchStep action,int target,long now,IReadOnlyDictionary<string,int> carried,
        bool held=false){
        return Apply(action,target,now,item=>carried.GetValueOrDefault(item)>0,held);
    }

    internal bool Apply(BenchStep action,int target,long now,Func<string,bool> Has,bool held){
        if(now<lastTime || now>long.MaxValue-HeatMs || action!=Step ||
           (uint)target>=(uint)work.Length || work[target]==0)return false;
        lastTime=now;
        if(held && now<nextRepeat)return false;
        if(Step==BenchStep.Hammer && (HeatLeft(now)==0 || !Has("cross_peen_hammer")))return false;
        if(Step==BenchStep.PackSand && !Has(Job==GearJob.CastIron?Wood:"flint"))return false;
        if(Step is BenchStep.Trim or BenchStep.Cut &&
           !Has(fineEdge?Chisel:"stone_chisel"))return false;
        nextRepeat=now+(Step==BenchStep.Cut?550:265);
        if(--work[target]>0 || Remaining>0)return true;
        switch(Step){
            case BenchStep.PackSand when Job==GearJob.Chisel:
                Set(BenchStep.Hammer,[2,2,2]);hotUntil=now+HeatMs;break;
            case BenchStep.PackSand:
            case BenchStep.Hammer when Job==GearJob.Chisel:
                if(roughOnly){Set(BenchStep.Ready,[]);break;}
                Set(BenchStep.Grind,[1,1,1]);break;
            case BenchStep.Trim when wheelOnly:Set(BenchStep.Ready,[]);break;
            case BenchStep.Trim:
            case BenchStep.Hammer:
                Set(BenchStep.Cut,[6]);break;
            case BenchStep.Grind when Job==GearJob.Chisel:
            case BenchStep.Refine:
                Set(BenchStep.Ready,[]);break;
            case BenchStep.Grind:
            case BenchStep.Cut:
                Set(BenchStep.Refine,Job==GearJob.CastIron?[1]:[1,1,1]);
                break;
        }
        return true;
    }

    public bool Collect(Dictionary<string,int> stock){
        int count=stock.GetValueOrDefault(Output);
        if(Step!=BenchStep.Ready || count is <0 or >=100000000)return false;
        stock[Output]=count+1;
        Set(BenchStep.Collected,[]);
        return true;
    }
}

// One shaft with the brake upstream of a sliding dog clutch. A new assembly
// has no gears. Runtime is charged only while power reaches a working load.
public sealed class WaterwheelDrive
{
    public static readonly TimeSpan WoodLife=TimeSpan.FromHours(48);
    public static readonly TimeSpan IronLife=TimeSpan.FromHours(168);
    public TimeSpan WoodLeft {get;private set;}
    public TimeSpan IronLeft {get;private set;}
    public bool Braked {get;private set;}=true;
    public bool Engaged {get;private set;}
    public bool Cast {get;internal set;}
    public int Phase {get;internal set;}
    public sealed record State(long Wood,long Iron,bool Braked,bool Engaged,bool Cast,int Phase=0){
        internal bool Valid()=>Phase is >=0 and <Valley.CycleMs && Wood>=0 && Wood<=WoodLife.Ticks && Iron>=0 && Iron<=IronLife.Ticks &&
            (!Engaged || Wood>0 && Iron>0);
    }
    public State Save()=>new(WoodLeft.Ticks,IronLeft.Ticks,Braked,Engaged,Cast,Phase);
    internal void Restore(State state){
        if(!state.Valid())throw new InvalidDataException("Invalid wheel drive");
        WoodLeft=TimeSpan.FromTicks(state.Wood);IronLeft=TimeSpan.FromTicks(state.Iron);
        Braked=state.Braked;Engaged=state.Engaged;Cast=state.Cast;Phase=state.Phase;
    }
    public bool Turns(bool flowing)=>flowing && !Braked;
    public void Brake(bool applied)=>Braked=applied;
    public bool Clutch(bool engage){
        if(engage && !Engaged && (!Braked || WoodLeft==TimeSpan.Zero || IronLeft==TimeSpan.Zero))
            return false;
        Engaged=engage;
        return true;
    }

    public bool Fit(string part,Dictionary<string,int> stock){
        if(stock.GetValueOrDefault(part)<=0 || !Install(part))return false;
        if(--stock[part]==0)stock.Remove(part);
        return true;
    }
    internal bool Install(string part){
        if(!Braked || Engaged)return false;
        switch(part){
            case GearWork.Wood when WoodLeft==TimeSpan.Zero:WoodLeft=WoodLife;break;
            case GearWork.Iron when IronLeft==TimeSpan.Zero:IronLeft=IronLife;break;
            default:return false;
        }
        return true;
    }

    // Return productive time for the downstream machine. A catch-up interval
    // ends at the first failure even if several days passed between updates.
    public TimeSpan Advance(TimeSpan elapsed,bool flowing,bool loaded){
        if(elapsed<=TimeSpan.Zero || !Turns(flowing) || !Engaged || !loaded)return TimeSpan.Zero;
        var used=TimeSpan.FromTicks(Math.Min(elapsed.Ticks,Math.Min(WoodLeft.Ticks,IronLeft.Ticks)));
        WoodLeft-=used;IronLeft-=used;
        if(WoodLeft==TimeSpan.Zero || IronLeft==TimeSpan.Zero)Engaged=false;
        return used;
    }
}
