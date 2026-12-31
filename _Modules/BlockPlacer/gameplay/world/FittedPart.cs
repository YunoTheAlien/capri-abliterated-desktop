using System.Runtime.CompilerServices;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// A stack can contain different bindings, gears or boards. Keep the same order
// for inspection, moving one, and paying for the next assembly.
public sealed record FittedPart(Tile Item,FittedPart[]? Inputs=null,int StrikeMs=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int RackIndex {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Wear {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int WaterUnits {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double Charge {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public ToolStats? Tool=>Item==IronSword && Inputs is [{} blade,{} guard,{} grip,{} pommel]
        ?ToolStats.Sword(blade,guard.Item,grip.Item,pommel.Item)
        :Inputs is [{ } head,{ } binding,{ } handle]
        ?ToolStats.For(Item,head,binding.Item,handle.Item):null;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PackedVehicle? Vehicle {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BareRail {get;init;}
    internal bool Recorded=>Charge!=0 || Vehicle!=null || BareRail || Inputs!=null || Drive!=null || Building!=null || WaterUnits!=0 || Wear!=0 || Finish!=null;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BoundaryChoice? Finish {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WaterwheelDrive.State? Drive {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Parcel? Building {get;init;}
    internal static bool Track(Tile t)=>t is ChargedCrystal or ComputerCase or PackedTrain or PackedCart || Valley.Device(t) || t==TripHammer || BoundaryParts.Supports(t) || t==Letterbox || Valley.Wheel(t) || t is Axle or Crucible or GearCasting or ChiselBlank or FlintAxeHead or FlintPickHead or Pick or Hatchet or Clippers or BuilderHammer or FishingRod or IronPick or Spear or Hoe or Shovel ||
        WorkshopRecipes.Parts.TryGetValue(t,out var recipe) && recipe.Output==1 && !Valley.CanPlace(t);

    // Only undo mechanical assembly. A cast gear cannot turn back into sand
    // and an ingot, and shaped steel cannot turn back into ore.
    public bool Removable=>Inputs!=null && (Valley.Device(Item) || Item is TripHammer or Pick or IronPick or Shovel or Spear or Hoe or WateringCan or Hatchet or Clippers or BuilderHammer or
        StoneChisel or SmithHammer or SwordGrip or BraidedGrip or IronSword or Clutch or ComputerCase or MatterSpewer);

    internal static int Strike(Tile item)=>item switch{
        Pick=>870,IronPick=>465,Spear=>ToolStats.Edge(FlintPoint).Time,Hoe=>ToolStats.Edge(FlintHoeHead).Time,Shovel=>ToolStats.Edge(IronShovelHead).Time,Hatchet=>680,Clippers=>120,_=>0
    };
    internal bool Valid(int depth=0){
        if(Item==ChargedCrystal && (Charge==0 || Inputs!=null))return false;
        if(Charge!=0 && !(Charge>=Valley.MinCharge &&
            Charge<=(Item==ChargedCrystal?Valley.CrystalCapacity:Valley.BatteryCapacity(Item))))return false;
        if(RackIndex<0 || RackIndex>CapacityRack.Level(Item))return false;
        if(Vehicle!=null || Item is PackedTrain or PackedCart || BareRail){
            if(Inputs!=null || Finish!=null || Drive!=null || Building!=null || WaterUnits!=0 || Wear!=0 || StrikeMs!=0)return false;
            return BareRail?Item==FreightRail && Vehicle==null:Vehicle!=null && Vehicle.Valid(Item);
        }
        if(WaterUnits!=0 && (Item!=WateringCan || WaterUnits<0 || WaterUnits>ExplorerState.CanCapacity))return false;
        if(depth>12 || !Items.Known(Item) || Item==Air)return false;
        if(Finish!=null)return BoundaryParts.Supports(Item) && Finish.Valid && Finish.For(Item)==Finish &&
            StrikeMs==0 && Inputs==null && Drive==null && Building==null && Wear==0;
        if(Wear!=0 && (Wear<0 || Wear>=ToolStats.Edge(Item).Life))return false;
        if(Item==Letterbox || Building!=null)return Item==Letterbox && Inputs==null && Drive==null && StrikeMs==0 && Building?.Valid()==true;
        if(Drive!=null)return Valley.Wheel(Item) && Inputs==null && StrikeMs==0 && Drive.Valid();
        if(BoundaryParts.Supports(Item))return Inputs==null && StrikeMs==0 && Wear==0;
        if(Inputs==null)return StrikeMs==0;
        // Swords fitted before combat stats retained these four parts with no strike time.
        bool legacy=Item==IronSword && StrikeMs==0 && Inputs is
            [{Item:IronBlade},{Item:SwordGuard},{Item:SwordGrip},{Item:Pommel}];
        if(!Track(Item) || !legacy && StrikeMs!=(Tool?.StrikeMs??Strike(Item)))return false;
        if(CapacityRack.IsRack(Item) && Inputs is [{ } lower,..] && CapacityRack.IsRack(lower.Item)){
            var cost=CapacityRack.Cost(lower.Item,Item);
            return cost.Length>0 && Inputs.Skip(1).Select(p=>p?.Item).SequenceEqual(cost.Cast<Tile?>()) &&
                Inputs.All(p=>p.Valid(depth+1));
        }
        // Pre-mould saves stored raw stock on the finished part.
        if(Inputs.Length==2 && Inputs[0] is {Inputs:null,StrikeMs:0} a && Inputs[1] is {Inputs:null,StrikeMs:0} b &&
           ((Item==WoodGear && a.Item==Planks && b.Item==Stick) ||
            (Item is GearCasting or ChiselBlank && a.Item==Sand && b.Item==IronIngot)))return true;
        if(Item==GearCasting)return false;
        if(Item==BlankBoard && Inputs.Length==4)
            return Inputs.Select(p=>p?.Item).SequenceEqual(new Tile?[]{Steel,CopperWire,CopperWire,MagiChip}) &&
                Inputs.All(p=>p.Valid(depth+1));
        int index=0;
        foreach(var part in ExplorerState.Recipes[Item].Parts){
            for(int i=0;i<part.Count;i++){
                if(index>=Inputs.Length || Inputs[index] is not {} child || !child.Valid(depth+1))return false;
                // Earlier picks and hatchets were bound directly to raw flint.
                bool oldHead=index==0 && (Item is Pick or Hatchet) && child.Item==Flint;
                bool oldBoard=index==0 && Item is Motherboard or GraphicsCard && child.Item==BlankBoard;
                if(!oldBoard && !oldHead && !part.Choices.Contains(child.Item))return false;
                index++;
            }
        }
        return index==Inputs.Length;
    }
    internal bool Same(FittedPart other){
        if(Charge!=other.Charge || Vehicle!=other.Vehicle || BareRail!=other.BareRail || WaterUnits!=other.WaterUnits || Finish!=other.Finish || Wear!=other.Wear || Building!=other.Building || Drive!=other.Drive || Item!=other.Item || StrikeMs!=other.StrikeMs)return false;
        if(Inputs==null || other.Inputs==null)return Inputs==other.Inputs;
        return Inputs.Length==other.Inputs.Length && Inputs.Zip(other.Inputs).All(p=>p.First.Same(p.Second));
    }
}

public sealed class PartRun(FittedPart part,int count){
    public FittedPart Part {get;internal set;}=part;
    public int Count {get;set;}=count;
}

// Keep counts in the existing bag/chest dictionaries. The optional detail
// follows that particular inventory and expires with it, including on reload.
internal static class FittedStock
{
    static readonly ConditionalWeakTable<Dictionary<Tile,int>,Dictionary<Tile,Queue<PartRun>>> inventories=new();
    public static FittedPart? First(Dictionary<Tile,int> store,Tile item)=>
        inventories.TryGetValue(store,out var all) && all.TryGetValue(item,out var q) &&
        q.TryPeek(out var first) && first.Part.Recorded?first.Part:null;
    internal static IEnumerable<Parcel> Letterboxes(Dictionary<Tile,int> store){
        if(!inventories.TryGetValue(store,out var all) || !all.TryGetValue(Letterbox,out var runs))yield break;
        foreach(var run in runs)if(run.Part.Building is {} plan)yield return plan;
    }

    // Split a freshly used tool off its batch once, never rotate it to the back.
    public static void UpdateFirst(Dictionary<Tile,int> store,FittedPart tool){
        var all=inventories.GetOrCreateValue(store);
        if(!all.TryGetValue(tool.Item,out var runs)){
            all[tool.Item]=new([new PartRun(tool,1)]);
            return;
        }
        var first=runs.Peek();
        if(first.Count==1){first.Part=tool;return;}
        first.Count--;
        all[tool.Item]=new(runs.Prepend(new PartRun(tool,1)));
    }

    public static Dictionary<Tile,PartRun[]>? Save(Dictionary<Tile,int>? stock){
        if(stock==null || !inventories.TryGetValue(stock,out var data) || data.Count==0)return null;
        return data.ToDictionary(e=>e.Key,e=>e.Value.ToArray());
    }
    public static void Load(Dictionary<Tile,int> stock,Dictionary<Tile,PartRun[]>? saved){
        if(saved==null)return;
        foreach(var (item,runs) in saved){
            if(runs==null || !FittedPart.Track(item) ||
                runs.Any(r=>r?.Part==null || r.Part.Item!=item || r.Count<=0 || !r.Part.Valid()) ||
                runs.Sum(r=>(long)r.Count)>stock.GetValueOrDefault(item))
                throw new InvalidDataException("Invalid fitted parts");
            if(runs.Length>0)inventories.GetOrCreateValue(stock)[item]=new(runs);
        }
    }
    // Unrecorded units from older saves can coexist with crafted ones. They
    // have no recoverable components. Append before increasing the count.
    public static void Append(Dictionary<Tile,int> store,Tile item,List<PartRun> runs){
        if(runs.All(r=>!r.Part.Recorded))return;
        var all=inventories.GetOrCreateValue(store);
        if(!all.TryGetValue(item,out var q))all[item]=q=new();
        int gap=store.GetValueOrDefault(item)-q.Sum(r=>r.Count);
        if(gap>0)q.Enqueue(new(new(item),gap));
        foreach(var r in runs)q.Enqueue(r);
    }
    public static IEnumerable<BoundaryChoice> Finishes(Dictionary<Tile,int> store,Tile item){
        if(inventories.TryGetValue(store,out var all) && all.TryGetValue(item,out var q))
            foreach(var run in q)if(run.Part.Finish is {} choice)yield return choice;
    }
    public static void SelectFinish(Dictionary<Tile,int> store,Tile item,BoundaryChoice choice){
        if(!inventories.TryGetValue(store,out var all) || !all.TryGetValue(item,out var q))return;
        for(int i=0;i<q.Count && q.Peek().Part.Finish!=choice;i++)q.Enqueue(q.Dequeue());
    }
    public static void SelectPlan(Dictionary<Tile,int> store,Parcel plan){
        if(!inventories.TryGetValue(store,out var all) || !all.TryGetValue(Letterbox,out var q))return;
        for(int i=0;i<q.Count && q.Peek().Part.Building!=plan;i++)q.Enqueue(q.Dequeue());
    }
    public static void Remove(Dictionary<Tile,int> store,Tile item,int n,List<PartRun>? taken=null){
        if(inventories.TryGetValue(store,out var all) && all.TryGetValue(item,out var q)){
            while(n>0 && q.TryPeek(out var first)){
                int units=Math.Min(n,first.Count);
                taken?.Add(new(first.Part,units));n-=units;
                if(units==first.Count)q.Dequeue();
                else first.Count-=units;
            }
            if(q.Count==0)all.Remove(item);
        }
        if(n>0) taken?.Add(new(new(item),n));
    }

    // Each row is one ingredient in actual payment order. Split at changes of
    // source material, so even a machine order needn't allocate per output.
    public static List<PartRun> Assemble(Tile item,ExplorerState.Formula formula,int count,List<PartRun>[] rows){
        var result=new List<PartRun>();
        int[] index=new int[rows.Length];
        while(count>0){
            int batch=count;
            for(int slot=0;slot<rows.Length;slot++)
                batch=Math.Min(batch,Math.Max(1,rows[slot][index[slot]].Count/formula.Parts[slot].Count));
            var fitted=new List<FittedPart>();
            for(int slot=0;slot<rows.Length;slot++){
                var row=rows[slot];
                int needed=formula.Parts[slot].Count;
                while(needed>0){
                    int j=index[slot];
                    var run=row[j];
                    int use=Math.Min(needed,run.Count);
                    for(int k=0;k<use;k++)fitted.Add(run.Part);
                    needed-=use;
                    if(use*batch==run.Count)index[slot]++;
                    else run.Count-=use*batch;
                }
            }
            var output=new FittedPart(item,fitted.ToArray(),FittedPart.Strike(item));
            // Upgrading a battery moves its stored energy once. The casing contributes no second charge.
            if(item==RadiantBattery && fitted[0].Charge>0){
                output=output with{Charge=fitted[0].Charge};
                output.Inputs![0]=fitted[0] with{Charge=0};
            }
            if(output.Tool is {} stats)output=output with {StrikeMs=stats.StrikeMs};
            // Etching adds capacity, it does not reset an edge to factory new.
            if(item is RunedPickHead or RunedAxeHead or RunedShovelHead or RunedBlade or RunedPoint)
                output=output with {Wear=fitted[0].Wear};
            if(result.Count>0 && result[^1].Part.Same(output))
                result[^1]=new(output,result[^1].Count+batch);
            else result.Add(new(output,batch));
            count-=batch;
        }
        return result;
    }
}

public sealed partial class ExplorerState
{
    public FittedPart? Fitted(Tile item)=>FittedStock.First(Bag,item);
    public IEnumerable<BoundaryChoice> Finishes(Tile item)=>FittedStock.Finishes(Bag,item).Distinct();
    public void SelectFinish(Tile item,BoundaryChoice choice)=>FittedStock.SelectFinish(Bag,item,choice);
    public static FittedPart? StoredPart(Valley land,Cell at,Tile item)=>
        land.Contents(at) is {} chest?FittedStock.First(chest,item):null;
    int StrikeTime(Tile item)=>Fitted(item) is {StrikeMs:>0} part?part.StrikeMs:FittedPart.Strike(item);
    bool RecoverParts(Tile item,FittedPart[] inputs){
        foreach(var group in inputs.GroupBy(part=>part.Item))
            if(Bag.GetValueOrDefault(group.Key)>100000000-group.Count())return false;
        Spend(item);
        foreach(var part in inputs){
            if(part.Recorded)FittedStock.Append(Bag,part.Item,[new(part,1)]);
            Give(part.Item);
        }
        return true;
    }
}
