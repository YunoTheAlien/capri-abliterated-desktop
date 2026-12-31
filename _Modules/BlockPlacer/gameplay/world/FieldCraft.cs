using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public string? InventoryName {get;set;}
    public sealed record Ingredient(int Count,params Tile[] Choices){
        // Keep the unit when the player narrows a fuel slot to one material.
        public bool Heat {get;init;}=Choices.Contains(FuelPortion);
        public int Units(Tile t)=>Heat?Fuel.Value(t):1;
        // One optional mineral addition per batch. Count it across the
        // whole supply, so splitting ash between chests cannot bypass the limit.
        public Tile Addition {get;init;}
        public int Available(Dictionary<Tile,int> stock)=>Available([stock]);
        internal int Available(IEnumerable<Dictionary<Tile,int>> stores){
            long baseUnits=0,added=0;
            foreach(var store in stores)foreach(var t in Choices){
                int n=store.GetValueOrDefault(t);
                if(t==Addition)added+=n;
                else baseUnits+=(long)Units(t)*n;
            }
            if(Addition!=Air)baseUnits+=Math.Min(added,baseUnits/(Count-1));
            return (int)Math.Min(100000000L,baseUnits);
        }
    }
    public sealed record Formula(Tile Station,int Output,int Milliseconds,params Ingredient[] Parts){
        // Reusable tools must be carried. Only Parts participate in payment.
        public Tile[] Tools {get;init;}=[];
        // Variable batches always use one unit of the first ingredient per craft.
        public IReadOnlyDictionary<Tile,int>? Yields {get;init;}
    }
    // Each ingredient uses a disjoint pool. The same order drives the preview
    // and the payment, including binding assembled from more than one stack.
    // Mods add or replace recipes through RecipeTable; none is ever removed.
    public static IReadOnlyDictionary<Tile,Formula> Recipes=>recipes;
    internal static void SetRecipe(Tile output,Formula recipe)=>recipes[output]=recipe;
    static readonly Dictionary<Tile,Formula> recipes=new Dictionary<Tile,Formula>{
        [Spot]=new(Air,1,650,new(3,Pebble),new(4,Stick)),
        [FlintAxeHead]=new(Spot,1,850,new Ingredient(1,Flint)),
        [FlintPickHead]=new(Spot,1,850,new Ingredient(1,Flint)),
        [Pick]=HandTool(Spot,350,FlintPickHead),
        [Hatchet]=HandTool(Spot,350,FlintAxeHead,IronAxeHead,SteelAxeHead,RunedAxeHead),
        [Spear]=HandTool(Spot,640,FlintPoint,CopperPoint,IronPoint,SteelPoint,RunedPoint),
        [Hoe]=HandTool(Spot,420,FlintHoeHead,CopperHoeHead,IronHoeHead),
        [Charcoal]=new(Oven,2,2000,new Ingredient(2,Forest.Logs),new(1,Planks,FuelPortion,CoalPiece,Coke)),
        [Retort]=new(Table,1,1600,new(2,Brick),new(1,IronIngot),new(2,Rivets)),
        // Feed coal stays separate from the firing fuel.
        [Coke]=new(Forge,2,3200,new(3,CoalPiece),new(1,Planks,FuelPortion,Charcoal)){Tools=[Retort]},
        [SealingPitch]=new(Oven,3,1700,new(2,Bark),Fuel.Oven()){Tools=[Retort]},
        [StandingBucket]=new(Table,1,800,new(3,Planks),new(1,Bark,Fibre,SealingPitch)),
        [RainBarrel]=new(Table,1,1200,new(6,Planks),new(2,Bark,Fibre,SealingPitch)),
        [Clippers]=new(Spot,1,1100,new(2,Flint),new(1,Bark,Fibre,Litter),new(2,Stick)),
        [Planks]=new(Spot,2,700,new Ingredient(1,Forest.Logs)),
        [Stick]=new(Spot,4,480,new Ingredient(1,Planks)),
        [CustomBlock]=new(Table,1,650,new Ingredient(1,Planks)),
        [Table]=new(Spot,1,1400,new(4,Planks),new(4,Stick)),
        [Cobble]=new(Spot,1,650,new Ingredient(8,Pebble)),
        [Gravel]=new(Spot,1,440,new Ingredient(4,LooseGravel)),
        [Snow]=new(Spot,1,440,new Ingredient(4,Snowball)),
        [Chest]=new(Table,1,1200,new(4,Planks),new(2,Bark,Fibre,Litter)),
        [Flagstone]=new(Table,1,1250,new(1,Cobble),new(1,Flint)),
        [Dirt]=new(Table,1,850,new Ingredient(4,[..Items.Of("@organic_waste"),WoodAsh]){Addition=WoodAsh}),
        [Chalk]=new(Table,2,750,new(1,Limestone),new(1,WoodAsh)),
        [Clay]=new(Table,1,750,new(3,Dirt),new(1,LooseGravel)),
        [Brick]=new(Table,1,900,new(4,LooseBrick),new(1,Clay)),
        [Shingle]=new(Table,2,850,new Ingredient(2,Planks)),
        [Oven]=new(Spot,1,1800,new(1,Cobble),new(3,Clay)),
        [Flour]=new(Spot,2,800,new Ingredient(2,Wheat)),
        [Bread]=new(Oven,1,1900,new(1,Flour),Fuel.Oven()),
        [BerryTart]=new(Oven,1,2100,new(1,Flour),new(2,Berries),Fuel.Oven()),
        [ApplePie]=new(Oven,1,2300,new(1,Flour),new(2,Apple),Fuel.Oven()),
        [MushroomPie]=new(Oven,1,2200,new(1,Flour),new(2,Mushroom),Fuel.Oven()),
        [LooseBrick]=new(Oven,4,1700,new(2,Clay),Fuel.Oven()),
        [Forge]=new(Table,1,2600,new(2,Brick),new(1,Cobble),new(2,Clay)),
        [Glass]=new(Forge,1,2400,new(3,Sand,Shard),Fuel.Forge()),
        [IronIngot]=new(Forge,1,2300,new(1,RawIron,IronGrit),Fuel.Forge()),
        [CopperIngot]=new(Forge,1,1800,new(1,RawCopper,CopperGrit),Fuel.Forge()),
        [TinIngot]=new(Forge,1,1650,new(1,RawTin,TinGrit),Fuel.Forge()),
        [ZincIngot]=new(Forge,1,1850,new(1,RawZinc,ZincGrit),Fuel.Forge()),
        [SilverIngot]=new(Forge,1,2000,new(1,RawSilver,SilverGrit),Fuel.Forge()),
        [NickelIngot]=new(Forge,1,2450,new(1,RawNickel,NickelGrit),Fuel.Forge()),
        [GoldIngot]=new(Forge,1,2000,new(1,RawGold,GoldGrit),Fuel.Forge()),
        [IronPick]=HandTool(Forge,800,IronPickHead,CopperPickHead,SteelPickHead,RunedPickHead),
        [Shovel]=HandTool(Table,800,IronShovelHead,CopperShovelHead,SteelShovelHead,RunedShovelHead),
        [SoulCrystal]=new(Spot,1,950,new(2,Flint),new(1,Clay),new(1,Berries)),
        [BlueCrystal]=new(Table,1,1400,new(1,SoulCrystal),new(2,Flint),new(1,Flower)),
        [RadiantCrystal]=new(Forge,1,2200,new(1,BlueCrystal),new(1,Gem),new(1,GoldIngot)),
        [Pedestal]=new(Table,1,1500,new(1,Flagstone),new(2,Clay),new(1,Flint)),
        [SoulConverter]=new(Table,1,2600,new(2,Flagstone),new(2,Brass),new(1,BlueCrystal),new(1,MagiChip)),
        [Bone]=new(Spot,3,500,new Ingredient(1,AnimalBone)),
        [BuilderHammer]=new(Spot,1,850,new(2,Pebble),new(1,Bark,Fibre,Litter),new(1,Stick)),
        [FishingRod]=new(Spot,1,900,new(3,Stick),new(2,Fibre)),
        [FishingHook]=new(Spot,1,600,new Ingredient(1,Bone)),
        [BarkPaper]=new(Spot,2,650,new(1,Bark),new(1,Fibre)),
        [BreedingBook]=new(Spot,1,950,new(2,BarkPaper),new(1,Fibre)),
        [RiverKite]=new(Table,1,1000,new(1,BarkPaper),new(2,Stick),new(1,Fibre)),
        [CupGame]=new(Oven,1,1300,new(2,Clay),new(1,Pebble),Fuel.Oven()),
        [LanternFrame]=new(Table,1,850,new(2,Stick),new(1,Fibre)),
        [Roast]=new(Oven,1,1800,new(1,RawMeat),Fuel.Oven()),
        [VegetableSoup]=new(Oven,1,2000,new(1,Carrot),new(1,Potato),Fuel.Oven()),
        [MeatStew]=new(Oven,1,2600,new(1,RawMeat),new(1,Carrot),new(1,Potato),Fuel.Oven()),
        [CopperRoof]=new(Table,3,1200,new(1,CopperIngot),new(2,Planks)),
        [JoinerBench]=new(Table,1,950,new(4,Planks),new(2,Stick),new(1,Flint)),
        [Stonecutter]=new(Table,1,1100,new(3,Cobble),new(2,Planks),new(1,IronIngot)),
    }.Concat(ColonyBlocks.Recipes()).Concat(AnimalFood.Recipes).Concat(WorkshopRecipes.Parts).ToDictionary();
    // An unset slot keeps the normal mixed-stack recipe. A selected material
    // narrows only that slot and may change the yield.
    public static Formula? Resolve(Tile item,IReadOnlyDictionary<int,Tile>? selected=null){
        if(!Recipes.TryGetValue(item,out var recipe))return null;
        if(selected==null || selected.Count==0)return recipe;
        // A loose rack can replace the frame in a normal worktable recipe.
        if(CapacityRack.IsRack(item) && selected.TryGetValue(0,out var lower) && CapacityRack.IsRack(lower)){
            var cost=CapacityRack.Cost(lower,item);
            if(selected.Count!=1 || cost.Length==0 || recipe.Station!=Table)return null;
            return recipe with {Parts=[new Ingredient(1,lower),
                ..cost.GroupBy(t=>t).Select(g=>new Ingredient(g.Count(),g.Key))]};
        }
        var parts=recipe.Parts.ToArray();
        foreach(var (slot,material) in selected){
            if(slot<0 || slot>=parts.Length || !parts[slot].Choices.Contains(material))return null;
            if(parts[slot].Addition==material)return null;
            parts[slot]=parts[slot] with{Choices=[material],Addition=Air};
        }
        return recipe with {Parts=parts,Output=recipe.Yields?[parts[0].Choices[0]]??recipe.Output};
    }
    public static Formula AtStation(Tile station,Tile item,IReadOnlyDictionary<int,Tile>? selected){
        var recipe=Resolve(item,selected)!;
        return station==TripHammer?recipe with {Tools=recipe.Tools.Where(t=>t!=SmithHammer).ToArray()}:recipe;
    }
    public static bool AnvilPart(Tile item)=>item is Tongs or IronPickHead or IronGear or CopperWire or MetalPlate or Rivets or BlankBoard or IronBlade or SwordGuard or Pommel or IronSword;
    public static bool Supports(Tile station,Tile required,Tile item=Air)=>required==Air ||
        station==TripHammer && item is IronGear or CopperWire or Rivets or MetalPlate or IronBlade or SwordGuard or Pommel ||
        station==required || station==Table && (required==Spot || item==IronPick) || station==Anvil && AnvilPart(item);

    public bool Transfer(Valley land,Cell at,Tile item,bool take,bool stack){
        if(Trace(land)?.Target!=at)return false;
        return MoveStock(land,at,item,take,stack);
    }
    public bool MoveStock(Valley land,Cell at,Tile item,bool take,bool stack)=>MoveStock(land,at,item,take,stack?int.MaxValue:1);
    // So many of a stack moved, at most what the side it leaves holds: a split or a wheel-set amount on the cursor.
    public bool MoveStock(Valley land,Cell at,Tile item,bool take,int count){
        if(count<1 || Creative || !land.NearStorage(Eye(),at) || land.Contents(at) is not { } store)return false;
        var from=take?store:Bag;var to=take?Bag:store;
        if(!take && !land.AcceptsStock(at,item))return false;
        if(!take && store.Count>=land.StorageSlots(at) && !store.ContainsKey(item))return false;
        if(!from.TryGetValue(item,out int n))return false;
        n=Math.Min(n,count);
        if(to.GetValueOrDefault(item)+n>100000000)return false;
        List<PartRun>? moved=FittedPart.Track(item)?[]:null;
        if(take){
            FittedStock.Remove(store,item,n,moved);
            if((store[item]-=n)==0)store.Remove(item);
        }else Spend(item,n,moved);
        if(moved!=null)FittedStock.Append(to,item,moved);
        if(take)Give(item,n);
        else store[item]=store.GetValueOrDefault(item)+n;
        return true;
    }
    // A nearby sort tops up matching stacks and never assigns a new kind to a chest.
    public int MoveStacks(Valley land,Cell? target,bool take){
        if(Creative || take && target==null)return 0;
        var moved=0;
        foreach(var at in land.Nearby(Eye()).Where(c=>target==null || c==target).ToArray()){
            var stock=land.Contents(at)!;
            foreach(var kind in (take?stock:Bag).Keys.ToArray()){
                if(target==null && !stock.ContainsKey(kind))continue;
                if(MoveStock(land,at,kind,take,true))moved++;
            }
        }
        return moved;
    }
    public static readonly Tile[] Plans=[Table,Chest,Oven,Forge,Anvil,HandStone,SolderBench,EtchingTank,Watermill,Wheel3,Wheel5,Wheel7,DoubleBellows,TripHammer,MatterForge];
    public bool Dismantle(Tile item){
        if(Creative || !Bag.ContainsKey(item))return false;
        if(Fitted(item) is {Removable:true,Inputs:{} inputs})return RecoverParts(item,inputs);
        if(item is not (Spot or BuilderHammer))return false;
        // Recover a common binding rather than upgrading a mixed recipe to rare materials.
        var parts=Recipes[item].Parts;
        if(parts.Any(p=>Bag.GetValueOrDefault(p.Choices[0])>100000000-p.Count))return false;
        Spend(item);
        foreach(var part in parts)Give(part.Choices[0],part.Count);
        return true;
    }
    // Resolve stores only on menu access or a completed craft. Never tick chests.
    public Sources Supplies(Valley land,bool nearby=true,bool chestsFirst=false){
        List<Dictionary<Tile,int>> stores=[];
        HashSet<Cell>? kitchen=null;
        if(nearby)foreach(var cell in land.Nearby(Eye())){
            if(Valley.Cabinet(land.Block(cell))){
                kitchen??=Trace(land) is {Kind:Oven} hit?land.Kitchen(hit.Target,Eye()):[];
                if(!kitchen.Contains(cell))continue;
            }
            stores.Add(land.Contents(cell)!);
        }
        stores.Insert(chestsFirst?stores.Count:0,Bag);
        return new(this,stores){CabinetCount=kitchen?.Count??0};
    }
    public sealed class Sources(ExplorerState owner,List<Dictionary<Tile,int>> stores){
        public int CabinetCount {get;init;}
        public int NearbyCount=>stores.Count-1;
        public int Carried(Ingredient part)=>part.Available(owner.Bag);
        public int Available(Ingredient part)=>part.Available(stores);
        // Walk stacks in payment order for both the preview and the actual craft.
        internal IEnumerable<(Dictionary<Tile,int> Store,Tile Item,int Count)> Take(Ingredient part,int units){
            int limit=units/part.Count;
            foreach(var store in stores)foreach(var t in part.Heat?Fuel.Priority(part.Choices):part.Choices){
                int n=Math.Min(part.Heat?Fuel.Pieces(t,units):units,store.GetValueOrDefault(t));
                if(t==part.Addition){n=Math.Min(n,limit);limit-=n;}
                if(n<=0)continue;
                yield return (store,t,n);
                units-=n*part.Units(t);
                if(units<=0)yield break;
            }
        }
        // A saved order owns its entire deposit, including older orders
        // loaded before whole lumps were worth multiple firings.
        internal bool CanReturnFuel(Formula recipe,int count,bool deposited=false){
            foreach(var part in recipe.Parts){
                if(!part.Heat)continue;
                int needed=part.Count*count;
                long returned=deposited?Available(part):Take(part,needed).Sum(s=>s.Count*part.Units(s.Item));
                long spent=deposited?0:Take(part,needed).Where(s=>s.Store==owner.Bag && s.Item==FuelPortion).Sum(s=>s.Count);
                if(owner.Bag.GetValueOrDefault(FuelPortion)-spent+returned-needed>100000000)return false;
            }
            return true;
        }
        public Tile First(Ingredient part){
            foreach(var stack in Take(part,1))return stack.Item;
            return part.Choices[0];
        }
        public long OutputFor(Formula recipe,int count){
            if(recipe.Yields==null)return (long)count*recipe.Output;
            long result=0;
            foreach(var (_,item,n) in Take(recipe.Parts[0],count)){
                result+=(long)n*recipe.Yields[item];count-=n;
            }
            return result+(long)count*recipe.Output;
        }
        public bool HasTool(Tile tool)=>owner.Bag.GetValueOrDefault(tool)>0;
        public Tile ToolFor(Tile item,Tile tool)=>item is WoodGear or WoodWheel && tool==StoneChisel && HasTool(IronChisel)?IronChisel:tool;
        public int Capacity(Tile item,Formula recipe){
            foreach(var tool in recipe.Tools)if(!HasTool(ToolFor(item,tool)))return 0;
            int max=recipe.Parts.Min(p=>Available(p)/p.Count);
            int room=100000000-owner.Bag.GetValueOrDefault(item);
            if(recipe.Yields==null)return Math.Min(max,room/recipe.Output);
            if(max==0)return 0;
            int fit=0;
            foreach(var (_,kind,n) in Take(recipe.Parts[0],max)){
                int amount=recipe.Yields[kind];
                if(room/amount<n)return fit+room/amount;
                fit+=n;room-=n*amount;
            }
            return fit;
        }
        internal void TransferToOrder(Dictionary<Tile,int> from,Dictionary<Tile,int> to,Tile item,int n,List<PartRun> moved){
            if(from==owner.Bag)owner.Spend(item,n,moved);
            else{
                FittedStock.Remove(from,item,n,moved);
                if((from[item]-=n)==0)from.Remove(item);
            }
            Put(to,item,n,moved);
        }
        public bool Ready(Tile item)=>Recipes.TryGetValue(item,out var r) && Capacity(item,r)>0;
        // Preview the first unit of this batch, not the oldest tool in the bag.
        internal ToolStats? Pay(Formula recipe,int count,Tile output=Air,Tile[][]? order=null,bool deposited=false){
            var rows=FittedPart.Track(output)?new List<PartRun>[recipe.Parts.Length]:null;
            for(int i=0;i<recipe.Parts.Length;i++){
                var part=recipe.Parts[i];
                List<PartRun>? paid=rows==null?null:rows[i]=[];
                int heat=0;
                var stacks=order==null?Take(part,deposited && part.Heat?Available(part):count*part.Count):
                    order[i].Select(t=>(Store:stores[0],Item:t,Count:1));
                foreach(var (store,t,n) in stacks){
                    if(part.Heat)heat+=n*part.Units(t);
                    if(store==owner.Bag)owner.Spend(t,n,paid);
                    else{
                        FittedStock.Remove(store,t,n,paid);
                        if((store[t]-=n)==0)store.Remove(t);
                    }
                }
                if(part.Heat){
                    int used=count*part.Count;
                    if(heat>used)owner.Give(FuelPortion,heat-used);
                    // Fitted items record the portions spent, never a whole lump per item.
                    if(rows!=null)rows[i]=[new(new(FuelPortion),used)];
                }
            }
            if(rows==null)return null;
            var made=FittedStock.Assemble(output,recipe,count,rows);
            FittedStock.Append(owner.Bag,output,made);
            return made[0].Part.Tool;
        }
    }
    public bool Make(Valley land,Tile item,int count=1,bool chestsFirst=false,IReadOnlyDictionary<int,Tile>? selected=null){
        if(Creative || count<=0 || Resolve(item,selected) is not { } recipe)return false;
        var hit=Trace(land);
        if(!Supports(hit?.Kind??Air,recipe.Station,item) ||
           !Produce(land,item,count,chestsFirst,recipe,out var tool))return false;
        if(recipe.Station!=Air && hit is {} station)land.FinishedTool(station.Target,item,tool);
        return true;
    }
    internal bool Produce(Valley land,Tile item,int count,bool chestsFirst,Formula recipe,out ToolStats? tool){
        tool=null;
        var sources=Supplies(land,true,chestsFirst);
        if(count>sources.Capacity(item,recipe) || !sources.CanReturnFuel(recipe,count))return false;
        int output=checked((int)sources.OutputFor(recipe,count));
        tool=sources.Pay(recipe,count,item);
        Give(item,output);
        return true;
    }
}
