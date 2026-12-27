using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    static readonly Tile[] FieldChoices=[Air,Seeds,CarrotTop,PotatoEye,BerryBush];
    static readonly Tile[] KitchenChoices=[Bread,BerryTart,ApplePie,MushroomPie,Roast,VegetableSoup,MeatStew];
    static readonly Tile[] OvenFuel=Fuel.Oven().Choices;
    static readonly Tile[] SmithChoices=[Air,IronIngot,CopperIngot,GoldIngot,Glass,
        TinIngot,ZincIngot,SilverIngot,NickelIngot,Bronze,Brass,Electrum,Cupronickel,NickelSilver,RoseGold];
    const int SmithBatches=4;
    static int SmithReserve(VillageLot lot,Tile item,Dictionary<Tile,int> bin){
        if(lot.Smelt==Air || !lot.Staff.Any(t=>t.Job==3))return 0;
        if(ExplorerState.Recipes[lot.Smelt].Tools.Contains(item))return 1;
        foreach(var part in ExplorerState.Recipes[lot.Smelt].Parts){
            if(part.Heat)continue;
            int keep=SmithBatches*part.Count;
            foreach(var kind in part.Choices){
                if(kind==item)return Math.Max(0,keep);
                keep-=bin.GetValueOrDefault(kind);
            }
        }
        return 0;
    }
    public bool NextProduction(VillageLot lot,int seat,int job){
        if(!Manages(lot,seat) || lot.Phase!=BuildPhase.Open || !lot.Staff.Any(t=>t.Job==job))return false;
        static Tile Next(Tile[] options,Tile item)=>options[(Array.IndexOf(options,item)+1)%options.Length];
        if(job==1)lot.FieldSeed=Next(FieldChoices,lot.FieldSeed);
        else if(job==2){
            lot.Bake=Next(KitchenChoices,lot.Bake);
            if(!KitchenUses(lot.Bake,Flour))lot.FlourMisses=0;
        }
        else if(job==3)lot.Smelt=Next(SmithChoices,lot.Smelt);
        else if(job==12 && lot.Parcel.Design==VillagePlan.TrainingGround)
            lot.Training=(DrillOrder)(((int)lot.Training+1)%3);
        else return false;
        return true;
    }
    // Keep the next batch on site. Otherwise two kitchens requesting the
    // same ingredient can spend every shift sending it back and forth.
    int ProductionReserve(VillageLot lot,Tile item,Dictionary<Tile,int> bin){
        int bait=item==Seeds && lot.FishingBreaks && VillageOf(lot).LastFishingDay!=MarketDay?1:0;
        if(lot.FieldSeed!=Air && lot.FieldSeed==item && lot.Staff.Any(t=>t.Job==1))return 6+bait;
        if(bait>0)return bait;
        int smith=SmithReserve(lot,item,bin);
        bool cooking=lot.Bake!=Bread && lot.Staff.Any(t=>t.Job==2);
        if(!OvenFuel.Contains(item))return smith+(cooking && KitchenUses(lot.Bake,item)?8:0);
        if(item==Planks)return cooking?4:0;
        int heat=cooking?Math.Max(0,4-bin.GetValueOrDefault(Planks)):0;
        if(lot.Smelt!=Air && lot.Staff.Any(t=>t.Job==3))heat+=SmithBatches;
        foreach(var kind in Fuel.Forge().Choices){
            if(kind==item)return smith+Fuel.Pieces(item,heat);
            heat-=bin.GetValueOrDefault(kind)*Fuel.Value(kind);
            if(heat<=0)break;
        }
        return smith;
    }
    static bool KitchenUses(Tile product,Tile item)=>
        ExplorerState.Recipes[product].Parts.Any(part=>part.Choices.Contains(item));
    static Tile Seedling(Tile seed)=>seed==Seeds?Sprout:seed;
    static Tile HarvestOf(Tile ripe)=>ripe switch{
        RipeWheat=>Wheat,RipeCarrots=>Carrot,RipePotatoes=>Potato,RipeBush=>Berries,_=>Air
    };
    static Cell FieldCell(VillageLot lot,int bed,bool lane=false)=>
        lot.Front+new Cell((bed%2==0?-1:1)*(lane?1:2),0,1+bed/2);

    // Two short rows flank the public approach. Never route across another
    // address, a rail or a ward. Workers only reach one bed per shift.
    bool FieldRoute(VillageLot lot,Tenant person,int bed){
        for(int i=bed;i>=0;i-=2){
            var at=FieldCell(lot,i,true);
            if(Lot(at)!=null || !Walkway(at,person.Look+1))return false;
        }
        return true;
    }
    enum BedState { Blocked,Empty,Growing,Ripe }
    readonly record struct FarmTask(string Name,Tile Item=Air,int Count=0,Tile Missing=Air,BedState State=BedState.Blocked);
    FarmTask FieldTask(VillageLot lot,Tenant worker,Dictionary<Tile,int> stock,int bed,ExplorerState[]? players=null){
        var at=FieldCell(lot,bed);
        var soil=at+new Cell(0,-1,0);
        if(!FieldRoute(lot,worker,bed) || Lot(at)!=null || !Inside(soil) || !Inside(at) ||
           Warded(soil,2,worker.Look+1) || OnTrack(soil) || InBelt(soil) || OnTrack(at) || InBelt(at) ||
           TransportBusy(at) || TransportBusy(soil) || Animals.Occupied(at) || players?.Any(p=>p.Touches(at))==true)
            return new("Field blocked");
        var ground=Block(soil);
        bool till=ground is Grass or Dirt && !Touched(soil);
        if(!till && ground!=Farmland)return new("Needs tilled soil");
        var plant=Block(at);
        if(plant==Air){
            if(stock.GetValueOrDefault(lot.FieldSeed)<1)return new("Needs planting stock",Missing:lot.FieldSeed,State:BedState.Empty);
            return new("Planting",lot.FieldSeed,1,State:BedState.Empty);
        }
        if(till)return new("Occupied bed");
        var harvest=HarvestOf(plant);
        if(harvest==Air)return plants.TryGetValue(at,out var crop) && crop.Kind is Sprout or BerryBush or CarrotTop or PotatoEye?
            new("Growing",State:BedState.Growing):new("Occupied bed");
        if(!CanCredit(stock,harvest,2))return new("Storage full",State:BedState.Ripe);
        return new("Harvesting",harvest,2,State:BedState.Ripe);
    }
    public string FieldStatus(VillageLot lot,Tenant farmer){
        if(lot.FieldSeed==Air || Contents(lot.Store) is not {} stock)return "";
        int open=0,growing=0,ripe=0;
        for(int i=0;i<6;i++){
            var task=FieldTask(lot,farmer,stock,i);
            if(task.State==BedState.Empty)open++;
            else if(task.State==BedState.Growing)growing++;
            else if(task.State==BedState.Ripe)ripe++;
        }
        int available=open+growing+ripe;
        return available==0?"No beds · clear or till the front rows":
            $"{available}/6 beds   ·   {growing} growing   ·   {ripe} ripe";
    }
    bool TendField(VillageLot lot,Tenant worker,Dictionary<Tile,int> stock,ExplorerState[] players){
        int bed=lot.Bed;
        var task=FieldTask(lot,worker,stock,bed,players);
        lot.Bed=(bed+1)%6;
        if(task.Count==0)return true;
        var root=FieldCell(lot,bed);
        var soil=root+new Cell(0,-1,0);
        // Retain one cutting or seed at harvest. When changing crops, finish
        // the old harvest first and leave the bed clear for new seed.
        if(task.Item==lot.FieldSeed){
            Debit(stock,task.Item,1);
            if(Block(soil)!=Farmland)Set(soil,Farmland);
        }else{
            Credit(stock,task.Item,2);
            lot.Finished(worker,task.Item);
            Practise(worker,ResidentSkill.Farming);
            Tile seed=task.Item switch{Wheat=>Seeds,Berries=>BerryBush,Carrot=>CarrotTop,_=>PotatoEye};
            if(lot.FieldSeed!=seed){Set(root,Air);return true;}
        }
        var starter=Seedling(lot.FieldSeed);
        Set(root,starter);Sow(root,starter);
        return true;
    }

    // The oven and forge recipes have disjoint ingredient groups. Verify
    // all groups before spending. Glass can combine sand with glass shards.
    static FarmTask ProduceBatch(Tile product,Dictionary<Tile,int> stock){
        var recipe=ExplorerState.Recipes[product];
        foreach(var tool in recipe.Tools)
            if(stock.GetValueOrDefault(tool)<1)return new(tool==Crucible?"Needs crucible":"Needs tool",Missing:tool);
        foreach(var part in recipe.Parts){
            int need=part.Count-part.Available(stock);
            if(need<=0)continue;
            var missing=part.Choices[0];
            return new(missing switch{
                Flour=>"Needs flour",RawMeat when product==MeatStew=>"Needs stew meat",RawMeat=>"Needs meat",
                Carrot or Potato=>"Needs vegetables",Planks=>"Needs oven fuel",CoalPiece or FuelPortion=>"Needs fuel",
                Sand=>"Needs glass materials",RawIron or RawCopper or RawGold or >=RawTin and <=RawNickel=>"Needs ore",
                GoldIngot or CopperIngot or >=TinIngot and <=NickelIngot=>"Needs ingots",_=>"Needs filling"
            },Missing:missing);
        }
        // Test the final slot count, including any stacks emptied by this shift.
        // Keep fitted items in the real store until both credits fit.
        var after=new ChestStock(stock);
        var debits=new List<(Tile Item,int Count)>();
        int change=0;
        foreach(var part in recipe.Parts){
            int need=part.Count;
            foreach(var item in part.Heat?Fuel.Priority(part.Choices):part.Choices){
                int take=Math.Min(part.Heat?Fuel.Pieces(item,need):need,after.GetValueOrDefault(item));
                if(take==0)continue;
                debits.Add((item,take));
                if((after[item]-=take)==0)after.Remove(item);
                need-=take*part.Units(item);
                if(need<=0)break;
            }
            change-=need;
        }
        if(!Credit(after,product,recipe.Output) || change>0 && !Credit(after,FuelPortion,change))return new("Storage full");
        foreach(var (item,count) in debits)Debit(stock,item,count);
        Credit(stock,product,recipe.Output);
        if(change>0)Credit(stock,FuelPortion,change);
        string task=product switch{
            Roast=>"Roasting",VegetableSoup or MeatStew=>"Simmering",Glass=>"Making glass",
            IronIngot or CopperIngot or GoldIngot or >=TinIngot and <=RoseGold=>"Smelting",_=>"Baking"
        };
        return new(task,product,recipe.Output);
    }
}
