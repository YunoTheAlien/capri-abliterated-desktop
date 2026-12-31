using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed class StationOrder
{
    public Tile Product {get;init;}
    public int Count {get;init;}
    public int Hits {get;set;}
    public int Strikes()=> (Product is CopperWire or Rivets?2:3)*(Count>1?2:1);
    public Dictionary<int,Tile>? Choices {get;init;}
    // Stock aggregates identical items. Remember the first, second, etc. head,
    // binding and handle separately when a batch draws from multiple sources.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Tile[][]? ToolRows {get;set;}
    public Dictionary<Tile,int> Stock {get;init;}=[];
    public ExplorerState.Formula Recipe()=>ExplorerState.Resolve(Product,Choices)!;
    public int Missing(ExplorerState.Ingredient slot)=>Math.Max(0,Count*slot.Count-slot.Available(Stock));
    internal bool Valid(Tile station){
        if(Hits<0 || Hits>(station==TripHammer?Strikes():0) || Product==HotCrucible && Count!=1 || Choices?.Count>16 || Count is <1 or >CraftWork.ManualLimit || Stock==null ||
           ExplorerState.Plans.Contains(Product) || ExplorerState.Resolve(Product,Choices) is not {} r ||
           !Valley.Station(station) || r.Station==Air || !ExplorerState.Supports(station,r.Station,Product))return false;
        if(!Stock.All(s=>s.Value is >0 and <=10000 && r.Parts.Any(p=>p.Choices.Contains(s.Key))) ||
           !r.Parts.All(p=>(p.Addition==Air || Stock.GetValueOrDefault(p.Addition)<=Count) && p.Choices.Sum(t=>Stock.GetValueOrDefault(t))<=p.Count*Count))return false;
        if(ToolRows==null)return true;
        if(!ToolStats.Modular(Product) || ToolRows.Length!=r.Parts.Length)return false;
        for(int i=0;i<ToolRows.Length;i++){
            var row=ToolRows[i];var slot=r.Parts[i];
            if(row==null || slot.Count!=1 || row.Length!=Count || Missing(slot)!=0 ||
               row.Any(t=>!slot.Choices.Contains(t)) ||
               row.GroupBy(t=>t).Any(g=>g.Count()!=Stock.GetValueOrDefault(g.Key)))return false;
        }
        return true;
    }
}

public sealed partial class Valley
{
    readonly Dictionary<Cell,StationOrder> orders=[];
    public StationOrder? OrderAt(Cell pos)=>orders.GetValueOrDefault(pos);
    internal void SetOrder(Cell pos,StationOrder? order){
        if(order==null){orders.Remove(pos);return;}
        if(!order.Valid(Block(pos)) || orders.ContainsKey(pos) || RestingPart(pos)!=null)
            throw new InvalidDataException("Invalid station order");
        // Procedural and newly placed stations both need a save entry.
        Set(pos,Block(pos));orders[pos]=order;
    }
}

public sealed partial class ExplorerState
{
    public static bool OfferedAt(Tile station,Tile product)=>
        Recipes.TryGetValue(product,out var r) && !Plans.Contains(product) &&
        (r.Station==Air?station==Air:Supports(station,r.Station,product));

    // Pay in full before starting a batch. Only physical work in progress
    // at a forge or trip hammer can remain at the station.
    public bool CraftAt(Valley land,Tile item,int count,bool nearbyFirst=false,IReadOnlyDictionary<int,Tile>? selected=null){
        if(Creative || Trace(land) is not Contact h || land.OrderAt(h.Target)!=null ||
           land.RestingPart(h.Target)!=null)return false;
        var order=new StationOrder{Product=item,Count=count,Choices=selected?.ToDictionary()};
        if(!order.Valid(h.Kind) || h.Kind==TripHammer && !land.Powered(h.Target,Valley.HammerLoad))return false;
        var supplies=Supplies(land,true,nearbyFirst);
        var recipe=AtStation(h.Kind,item,selected);
        if(supplies.Capacity(item,recipe)<count || !supplies.CanReturnFuel(recipe,count))return false;
        if(count>1 && ToolStats.Modular(item))order.ToolRows=new Tile[recipe.Parts.Length][];
        for(int i=0;i<recipe.Parts.Length;i++){
            var part=recipe.Parts[i];
            var stacks=supplies.Take(part,part.Count*count).ToArray();
            if(order.ToolRows!=null)order.ToolRows[i]=stacks.SelectMany(s=>Enumerable.Repeat(s.Item,s.Count)).ToArray();
            foreach(var (store,kind,n) in stacks)
                supplies.TransferToOrder(store,order.Stock,kind,n,[]);
        }
        if(item==HotCrucible && order.Stock.Remove(CrucibleTongs)){
            order.Stock[Crucible]=1;
            order.Choices?.Remove(0);
            Give(Tongs);Equip(Tongs);
        }
        land.SetOrder(h.Target,order);
        WorkOrder(land,h,order,false);
        return true;
    }

    static void Put(Dictionary<Tile,int> to,Tile item,int count,List<PartRun> rows){
        FittedStock.Append(to,item,rows);
        to[item]=to.GetValueOrDefault(item)+count;
    }
    public bool CancelOrder(Valley land){
        if(Trace(land) is not Contact h || land.OrderAt(h.Target) is not {} job ||
           job.Stock.Any(p=>Bag.GetValueOrDefault(p.Key)>100000000-p.Value))return false;
        foreach(var (item,n) in job.Stock){
            var runs=new List<PartRun>();
            FittedStock.Remove(job.Stock,item,n,runs);
            FittedStock.Append(Bag,item,runs);Give(item,n);
        }
        land.SetOrder(h.Target,null);return true;
    }

    public string? WorkOrder(Valley land,Contact h,StationOrder job,bool interact=true){
        if(Creative || Trace(land)!=h || land.OrderAt(h.Target)!=job)return "No active order";
        var recipe=AtStation(h.Kind,job.Product,job.Choices);
        // Earlier versions allowed partly loaded orders. Return the deposits
        // on first use, preserving fitted parts, so the station is free again.
        if(recipe.Parts.Any(p=>job.Missing(p)>0))
            return CancelOrder(land)?"Previous order cleared":"Make room in your pack";
        if(h.Kind==TripHammer && job.Hits<job.Strikes())return land.Powered(h.Target)?"Hammer running":"Check the shaft";
        if(h.Kind==Forge && land.ForgeHeat(h.Target)<Valley.PourHeat)return "Use the bellows";
        if(job.Product==HotCrucible){
            if(!interact || Held()!=Tongs || !SwapTongs(PouringTongs))return "Take the crucible with empty tongs";
            land.SetOrder(h.Target,null);
            return null;
        }
        var stock=new Sources(this,[job.Stock]);
        if(stock.Capacity(job.Product,recipe)<job.Count || !stock.CanReturnFuel(recipe,job.Count,true))return "Check tools and pack space";
        int n=checked((int)stock.OutputFor(recipe,job.Count));
        var tool=stock.Pay(recipe,job.Count,job.Product,job.ToolRows,true);
        Give(job.Product,n);
        land.SetOrder(h.Target,null);
        if(Valley.CanPlace(job.Product) || WorkshopRecipes.Tool(job.Product) ||
           job.Product is Pick or Hatchet or IronPick or Shovel or Hoe or Spear or WateringCan or BuilderHammer or FishingRod or Clippers)Equip(job.Product);
        land.FinishedTool(h.Target,job.Product,tool);
        return null;
    }
}
