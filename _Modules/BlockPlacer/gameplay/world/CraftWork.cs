using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum Operation { Bind, Split, Chip, Join, Shape, Mix, Stoke, Solder, Rivet, Hammer, Sand, Trim, Cut, Grind, File }

// One piece represents a whole manual batch. The simulation owns the sites and
// counts, so rendering or inspecting another recipe cannot reroll the work.
public sealed partial class CraftWork
{
    public const int ManualLimit=16;
    public const int GearTeeth=14;
    public static int Actions(int single,int batch){
        if(batch is <1 or >ManualLimit)throw new ArgumentOutOfRangeException(nameof(batch));
        return single+(single*(batch-1)+ManualLimit-2)/(ManualLimit-1);
    }
    public readonly record struct Site(double X,double Z);
    public Tile Product {get;}
    public int Count {get;}
    public int Seed {get;}
    public Operation Task {get;private set;}
    public IReadOnlyList<Site> Sites {get;private set;}=[];
    public int Required {get;private set;}
    public int Remaining=>gear?.Remaining??left.Sum();
    public int Left(int i)=>gear is {Step:BenchStep.Ready}?0:gear?.Left(i)??left[i];
    public bool Complete=>Remaining==0;
    public bool Hot=>Task==Operation.Hammer;
    public int Heat=>gear?.HeatLeft(time)??(int)Math.Max(0,hotUntil-time);
    public long Time=>time;
    readonly Tile[] tools;
    // Station implements handle the starter recipes. A carried tool takes
    // precedence and stays selected for its operation, including held input.
    public Tile RequiredTool=>Task switch{
        Operation.Hammer or Operation.Rivet when tools.Contains(SmithHammer)=>SmithHammer,
        Operation.Solder=>SolderIron,
        Operation.Sand=>Product==SandMould?Air:Flint,
        Operation.Grind=>Air,
        Operation.Cut or Operation.Trim or Operation.File when Product!=CastGear=>tools.Contains(IronChisel)?IronChisel:StoneChisel,
        Operation.File when Product==CastGear=>Air,
        _=>tools.FirstOrDefault()
    };
    public string StationTool=>ProvidedTool(Product,Task);
    public static string ProvidedTool(Tile product,Operation task)=>task switch{
        Operation.Grind or Operation.File when product is IronChisel or CastGear=>"Grindstone",
        Operation.Mix=>"Pestle",Operation.Stoke=>"Poker",Operation.Bind=>"Awl",
        Operation.Split when product is Planks or Shingle or Axle=>"Saw",
        Operation.Split=>"Wedge",Operation.Hammer=>"Forge hammer",Operation.Chip=>"Hammerstone",
        Operation.Join when product==Spot=>"Pebble",Operation.Join=>"Mallet",_=>"Shaping stone"
    };
    readonly GearWork? gear;
    readonly ExplorerState owner;
    readonly Valley world;
    readonly Dictionary<int,Tile>? selections;
    readonly bool chestsFirst;
    public Cell? Station {get;}
    readonly Tile surface;
    readonly Random random;
    int[] left=[];
    long time,next,hotUntil;
    bool paid;
    public static CraftWork? Start(ExplorerState player,Valley land,Tile item,int count,bool nearbyFirst=false,
        IReadOnlyDictionary<int,Tile>? selected=null){
        if(ExplorerState.Plans.Contains(item) || player.Creative || count is <1 or >ManualLimit || ExplorerState.Resolve(item,selected) is not {} formula)return null;
        var hit=player.Trace(land);
        if(!ExplorerState.Supports(hit?.Kind??Air,formula.Station,item) ||
           player.Supplies(land,true,nearbyFirst).Capacity(item,formula)<count)return null;
        var work=new CraftWork(player,land,item,count,nearbyFirst,selected,formula.Station==Air?null:hit?.Target);
        return work.surface==Anvil && !land.RestPart(work)?null:work;
    }
    CraftWork(ExplorerState player,Valley land,Tile item,int count,bool nearbyFirst,
        IReadOnlyDictionary<int,Tile>? selected,Cell? at,int? seed=null){
        owner=player;world=land;Product=item;Count=count;Station=at;chestsFirst=nearbyFirst;
        surface=at is Cell pos?land.Block(pos):Air;
        var bag=player.Supplies(land,false);
        tools=ExplorerState.Recipes[item].Tools.Select(t=>bag.ToolFor(item,t)).ToArray();
        selections=selected?.ToDictionary();
        Seed=seed??Random.Shared.Next();random=new(Seed);
        GearJob? job=item switch{
            WoodWheel or WoodGear=>GearJob.Wood,IronGear=>GearJob.ForgedIron,
            CastGear=>GearJob.CastIron,ChiselBlank or IronChisel=>GearJob.Chisel,_=>null
        };
        if(job!=null){
            gear=new(job.Value,item==IronGear || player.Bag.ContainsKey(IronChisel),0,count,random,item);
            Phase();
        }else{
            Task=For(item);
            int normal=Task switch{
                _ when item is ChipCore or IronPick or Shovel or Hoe or Spear or WateringCan or Pick or Hatchet=>1,
                _ when item is FlintPickHead or FlintAxeHead=>4,
                _ when item==IronPickHead=>2,
                _ when item==MagiChip=>2,
                Operation.Rivet or Operation.Solder or Operation.Hammer=>3,
                _ when item is Stick or Flour or Bone or Planks=>1,
                _=>2
            };
            int n=Actions(item==IronBlade?8:normal,count);
            if(item==IronBlade){
                left=[2,2,2,2];
                for(int i=8;i<n;i++)left[i%4]++;
                hotUntil=GearWork.HeatMs;
                Layout(4);return;
            }
            left=Enumerable.Repeat(1,n).ToArray();
            if(Task==Operation.Hammer)hotUntil=GearWork.HeatMs;
            Layout(n);
        }
    }

    public static Operation For(Tile item)=>item switch{
        IronBlade or SwordGuard or Pommel=>Operation.Hammer,
        IronChisel or CastGear=>Operation.Grind,ChiselBlank or SandMould=>Operation.Sand,
        SwordGrip=>Operation.Bind,IronSword=>Operation.Join,
        Motherboard or GraphicsCard or MagiChip=>Operation.Solder,
        ComputerCase or Clutch=>Operation.Rivet,
        Anvil or MetalPlate or Rivets or CopperWire or IronPickHead or BlankBoard=>Operation.Hammer,
        Pick or IronPick or Shovel or Hoe or Spear or WateringCan or Hatchet or SmithHammer or BuilderHammer or Clippers or FishingRod or SolderIron or DriveBelt or StoneChisel or BreedingBook=>Operation.Bind,
        FlintPickHead or FlintAxeHead or Cobble or Flagstone or HandStone or Gravel or Bone or FishingHook=>Operation.Chip,
        Planks or Stick or Shingle or Axle=>Operation.Split,
        JoinerBench or Stonecutter or SolderBench or Table or Chest or Oven or Forge or Spot or Pedestal or SoulConverter or CopperRoof=>Operation.Join,
        _ when AnimalFood.Recipes.ContainsKey(item) || item is Flour or Clay or Snow=>Operation.Mix,
        _ when ExplorerState.Recipes[item].Station is Oven or Forge=>Operation.Stoke,
        _=>Operation.Shape
    };

    void Phase(){
        if(gear!.Step==BenchStep.Ready)return;
        Task=gear.Step switch{
            BenchStep.PackSand=>Operation.Sand,BenchStep.Trim=>Operation.Trim,BenchStep.Hammer=>Operation.Hammer,
            BenchStep.Grind=>Operation.Grind,BenchStep.Cut=>Operation.Cut,_=>Operation.File
        };
        Layout(gear.Targets);
    }
    void Layout(int n){
        Required=Remaining;
        double J(double span)=>(random.NextDouble()-.5)*span;
        // Positions in the local model's 32-unit grid. Keep sockets, edge
        // connectors and rivet rails clear of one another.
        Site[] sites;
        if(Product is FlintAxeHead or FlintPickHead){
            left=[1,1,1,1];
            for(int i=4;i<n;i++)left[i-4]++;
            sites=Product==FlintAxeHead
                ?[new(-9+J(1),-8),new(7+J(2),-7),new(8+J(1),6),new(-2+J(2),7)]
                :[new(-9,-6+J(1)),new(9,-6+J(1)),new(-5+J(1),5),new(5+J(1),5)];
        }else if(Product==IronPickHead){
            // Draw one end at a time. Bigger batches need a second blow per end.
            left=[(n+1)/2,n/2];
            sites=[new(-7+J(1.5),J(1)),new(7+J(1.5),J(1))];
        }else if(Product is IronPick or Shovel or Hoe or Spear or WateringCan or Pick or Hatchet){
            sites=n==1?[new(0,-7)]:[new(-1.4,-7),new(1.4,-7)];
        }else if(Product==IronBlade)sites=[new(-9,0),new(-3,0),new(3,0),new(9,0)];
        else if(Product==IronSword){
            sites=[new(-5,0),new(-13,0)];
            left=[(n+1)/2,n/2];
        }
        else if(Product==Pommel)sites=Enumerable.Range(0,n).Select(i=>new Site(3*Math.Cos(i*Math.Tau/n),3*Math.Sin(i*Math.Tau/n))).ToArray();
        else if(Product==SwordGuard)sites=Enumerable.Range(0,n).Select(i=>new Site(22*(i+.5)/n-11,0)).ToArray();
        else if(Task==Operation.Solder){
            sites=Product==MagiChip?[new(-6,-3),new(6,3),new(-6,3),new(6,-3)]:
                Product==GraphicsCard?[new(-10,-4),new(0,3),new(10,-4),new(10,3),new(-10,3),new(0,-4)]:
                [new(-7,-6),new(5,1),new(-7,6),new(4,-6),new(-6,0),new(4,7)];
            random.Shuffle(sites);
            sites=sites.Take(n).Select(p=>new Site(p.X+J(2.6),p.Z+J(1.6))).ToArray();
        }else if(Task==Operation.Rivet){
            sites=[new(-10,-8),new(0,-8),new(10,-8),new(10,8),new(0,8),new(-10,8)];
            random.Shuffle(sites);
            sites=sites.Take(n).Select(p=>new Site(p.X+J(3),p.Z)).ToArray();
        }else if(Product==IronChisel && Task==Operation.Grind){
            sites=[new(-3,-6),new(0,-6),new(3,-6)];
        }else if(Task is Operation.Trim or Operation.File or Operation.Cut or Operation.Grind or Operation.Mix ||
            Product==IronGear && Task==Operation.Hammer){
            double start=random.NextDouble()*Math.Tau;
            sites=Enumerable.Range(0,n).Select(i=>{
                double a=start+i*Math.Tau/n,r=Task switch{
                    Operation.Mix=>6,Operation.Hammer=>10.6+J(1.4),_=>12};
                if(Task==Operation.Hammer)a+=J(.44);
                if(Task is Operation.Grind or Operation.File && Product is IronGear or CastGear or WoodGear)
                    a=start+Math.Round((double)i*GearTeeth/n)*Math.Tau/GearTeeth;
                return new Site(Math.Cos(a)*r,Math.Sin(a)*r);
            }).ToArray();
        }else if(Task is Operation.Bind or Operation.Split || Product==ChiselBlank){
            sites=Enumerable.Range(0,n).Select(i=>new Site((i-(n-1)*.5)*23/n+J(2),J(2))).ToArray();
        }else{
            sites=[new(-8,-4),new(8,4),new(0,-3),new(-8,4),new(8,-4),new(0,4)];
            random.Shuffle(sites);
            sites=sites.Take(n).Select(p=>new Site(p.X+J(2),p.Z+J(2))).ToArray();
        }
        Sites=sites;
    }

    public void Advance(int ms){if(ms>0 && !Complete)time+=ms;}
    public bool Reheat(){
        if(!Hot || Complete)return false;
        if(gear!=null)return gear.Reheat(time);
        hotUntil=time+GearWork.HeatMs;
        return true;
    }
    bool Has(string key)=>key switch{
        GearWork.Wood=>owner.Bag.ContainsKey(WoodGear),
        GearWork.Chisel=>owner.Bag.ContainsKey(IronChisel),
        "cross_peen_hammer"=>owner.Bag.ContainsKey(SmithHammer),
        "flint"=>owner.Bag.ContainsKey(Flint),"stone_chisel"=>owner.Bag.ContainsKey(StoneChisel),_=>false
    };
    public bool Act(int target,bool held=false){
        if(tools.Any(t=>owner.Bag.GetValueOrDefault(t)<=0))return false;
        if(surface==Anvil && (!Accessible() || Remaining==1 && !StockReady()))return false;
        return Contact(target,held,Has);
    }
    bool Contact(int target,bool held,Func<string,bool> has){
        if(Complete || (uint)target>=(uint)Sites.Count || Left(target)==0 || (Hot && Heat==0))return false;
        if(gear!=null){
            var before=gear.Step;
            if(!gear.Apply(before,target,time,has,held))return false;
            if(before!=gear.Step)Phase();
        }else{
            if(held && time<next)return false;
            next=time+210;left[target]--;
        }
        if(surface==Anvil)contacts.Add(target);
        return true;
    }
    // The top of a part can sit above the block hitbox. Check sight to the
    // supporting surface independently of the final contact on a raised pad.
    public bool Accessible(){
        if(owner.Creative)return false;
        if(Station is not Cell pos)return true;
        if(world.Block(pos)!=surface || surface==Anvil && world.RestingPart(pos)!=this)return false;
        var delta=pos.Centre+Vector3.UnitY*(surface==Spot?-.43f:.4f)-owner.Eye();
        return delta.LengthSquared()<=5.5f*5.5f &&
            owner.Trace(world,Vector3.Normalize(delta),out _)?.Target==pos;
    }
    public bool Finish(){
        if(paid || !Complete || !Accessible() || tools.Any(t=>owner.Bag.GetValueOrDefault(t)<=0) ||
           ExplorerState.Resolve(Product,selections) is not {} recipe)return false;
        paid=owner.Produce(world,Product,Count,chestsFirst,recipe,out var tool);
        if(!paid)return false;
        Cancel();
        if(Station is Cell at)world.FinishedTool(at,Product,tool);
        return true;
    }
}
