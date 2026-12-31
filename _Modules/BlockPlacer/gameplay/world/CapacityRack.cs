using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

[Flags]
public enum UpgradeSupport { None=0, Inventory=1, Drive=2, Fluids=4, Fuel=8, Soul=16 }

public static class UpgradeItems
{
    public const UpgradeSupport Storage=UpgradeSupport.Inventory;
    public const UpgradeSupport Locomotive=Storage | UpgradeSupport.Drive | UpgradeSupport.Fluids | UpgradeSupport.Fuel | UpgradeSupport.Soul;
    public static UpgradeSupport Needs(Tile item)=>item switch{
        TrainMotor=>UpgradeSupport.Drive,TrainTank=>UpgradeSupport.Fluids,FuelSaver=>UpgradeSupport.Fuel,SoulEngine=>UpgradeSupport.Soul,
        _=>CapacityRack.IsRack(item)?UpgradeSupport.Inventory:UpgradeSupport.None
    };
    public static bool IsUpgrade(Tile item)=>Needs(item)!=UpgradeSupport.None;
    public static bool Accepts(UpgradeSupport device,Tile item)=>(device & Needs(item))!=0;
}

public static class CapacityRack
{
    public sealed record Tier(Tile Item,string Name,Tile Material,int Band,int Units,string Colour);
    // See Valley's ore rolls and WorkshopRecipes alloy yields. Common metals
    // and copper-rich alloys take more stock than precious metals and gems.
    public static readonly IReadOnlyList<Tier> Tiers=[
        new(CopperRack,"Copper",CopperIngot,1,6,"#C37643"),
        new(IronRack,"Iron",IronIngot,1,6,"#9DAAB1"),
        new(TinRack,"Tin",TinIngot,1,5,"#CBD3D0"),
        new(ZincRack,"Zinc",ZincIngot,1,5,"#9BAA90"),
        new(BronzeRack,"Bronze",Bronze,2,6,"#C58946"),
        new(BrassRack,"Brass",Brass,2,6,"#CEAA56"),
        new(SteelRack,"Steel",Steel,2,5,"#8099AC"),
        new(SilverRack,"Silver",SilverIngot,2,4,"#DAF0FB"),
        new(NickelRack,"Nickel",NickelIngot,2,4,"#ADA798"),
        new(GoldRack,"Gold",GoldIngot,2,4,"#F9B735"),
        new(CupronickelRack,"Cupronickel",Cupronickel,3,6,"#C79B82"),
        new(NickelSilverRack,"Nickel Silver",NickelSilver,3,6,"#D3CDB3"),
        new(ElectrumRack,"Electrum",Electrum,3,4,"#F1DD8A"),
        new(RoseGoldRack,"Rose Gold",RoseGold,3,4,"#EE9786"),
        new(DiamondRack,"Diamond",Gem,4,4,"#59E6DE"),
    ];
    static readonly Dictionary<Tile,Tier> tiers=Tiers.ToDictionary(t=>t.Item);
    public static Tier? Find(Tile item)=>tiers.GetValueOrDefault(item);
    public static string Name(Tile item)=>Find(item)?.Name??"Base";
    public static bool IsRack(Tile item)=>tiers.ContainsKey(item);
    static int Band(Tile item)=>Find(item)?.Band??0;
    public static int Level(Tile item)=>Band(item);
    public static int Pockets(Tile item)=>3*Band(item);
    public static int Freight(Tile item)=>32+8*Band(item);
    public static Tile[] Cost(Tile current,Tile next){
        if(Find(current) is not {} start || Find(next) is not {} end || start.Band>=end.Band)return [];
        // Reuse the frame. Skipping a grade needs more new stock. A precious
        // metal frame also supplies the gold backing for a diamond upgrade.
        int gap=end.Band-start.Band;
        int units=Math.Min(end.Units-1,(end.Units+1)/2+gap-1);
        var bill=Enumerable.Repeat(end.Material,units).ToList();
        if(next==DiamondRack){
            if(current==GoldRack)bill.RemoveAt(0);
            else if(current is not (ElectrumRack or RoseGoldRack))bill.AddRange(Enumerable.Repeat(GoldIngot,gap));
        }
        return bill.ToArray();
    }
    internal static bool Valid(FittedPart? rack)=>rack==null || IsRack(rack.Item) && rack.Valid();
}

public sealed partial class Valley
{
    sealed class ChestStock : Dictionary<Tile,int>
    {
        public FittedPart? Rack;
        public int Slots=>ChestSlots+CapacityRack.Pockets(Rack?.Item??Air);
        public ChestStock(){}
        public ChestStock(Dictionary<Tile,int> source):base(source){Rack=(source as ChestStock)?.Rack;}
    }
    internal FittedPart? StoredRack(Cell at)=>chests.GetValueOrDefault(at)?.Rack;
    public int RackIndex(Cell at)=>StoredRack(at)?.RackIndex??0;
    public Tile ChestRack(Cell at)=>StoredRack(at)?.Item??Air;
    public int StorageSlots(Cell at)=>chests.GetValueOrDefault(at)?.Slots??ChestSlots;
    internal void RestoreRack(Cell at,FittedPart rack){
        if(Block(at)!=Chest || !CapacityRack.Valid(rack) || !chests.TryGetValue(at,out var bin) || bin.Rack!=null)
            throw new InvalidDataException("Invalid chest rack");
        bin.Rack=rack;
    }
    internal void SetRack(Cell at,FittedPart? rack){
        chests[at].Rack=rack;
        CargoRevision++;TrackChanged();Changed?.Invoke(at);
    }
}

public sealed partial class ExplorerState
{
    // Validate the proposed final state. In particular, a locked removal
    // must never prevent a larger replacement, or spend the incoming part.
    string? Exchange(FittedPart? old,Tile next,Action<FittedPart?> install){
        // Two batteries of the same tier can have different remaining charge.
        if((old?.Item??Air)==next && Valley.BatteryCapacity(next)==0)return "Already fitted";
        if(next!=Air && Bag.GetValueOrDefault(next)<1)return "Carry the fitting first";
        if(old!=null && old.Item!=next && Bag.GetValueOrDefault(old.Item)>=100000000)return "No room for the old fitting";
        var incoming=next==Air?null:FittedStock.First(Bag,next)??new FittedPart(next);
        if(next!=Air)Spend(next);
        if(old!=null){
            // Give auto-binds empty hotbar slots. A returned part belongs in storage.
            FittedStock.Append(Bag,old.Item,[new(old,1)]);
            Bag[old.Item]=Bag.GetValueOrDefault(old.Item)+1;
        }
        install(incoming);
        return null;
    }
    string? PlaceRack(FittedPart? old,Tile next,int? index,Action<FittedPart?> install){
        if(index<0 || index>CapacityRack.Level(old?.Item??Air))return "Check slot";
        int position=Math.Min(index??old?.RackIndex??0,CapacityRack.Level(next));
        if(old!=null && old.Item==next && old.RackIndex!=position){
            install(old with{RackIndex=position});return null;
        }
        return Exchange(old==null?null:old with{RackIndex=0},next,
            incoming=>install(incoming==null?null:incoming with{RackIndex=position}));
    }
    public string? FitChest(Valley land,Cell at,Tile next,int? index=null){
        if(!land.NearStorage(Eye(),at) || land.Block(at)!=Chest || land.Contents(at) is not {} stock)
            return "Choose a nearby chest";
        if(next!=Air && !UpgradeItems.Accepts(UpgradeItems.Storage,next))return "Choose a capacity rack";
        if(stock.Count>Valley.ChestSlots+CapacityRack.Pockets(next))return "Locked · empty more slots";
        return PlaceRack(land.StoredRack(at),next,index,part=>land.SetRack(at,part));
    }

    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FittedPart? PackRack {get;private set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Tile,int>? Pockets {get;private set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Tile,PartRun[]>? PocketParts {
        get=>FittedStock.Save(Pockets);
        set=>loadedPockets=value;
    }
    Dictionary<Tile,PartRun[]>? loadedPockets;
    internal bool ValidPockets(){
        if(!CapacityRack.Valid(PackRack))return false;
        if(Pockets==null)return loadedPockets==null;
        if(Pockets.Count>CapacityRack.Pockets(PackRack?.Item??Air) ||
            Pockets.Any(p=>!Items.Known(p.Key) || p.Key is Air or Floor or Letterbox || p.Value is <=0 or >100000000))return false;
        FittedStock.Load(Pockets,loadedPockets);loadedPockets=null;
        return true;
    }
    [JsonIgnore] public int PackIndex=>PackRack?.RackIndex??0;
    public string? FitPack(Tile next,int? index=null){
        if(next!=Air && !UpgradeItems.Accepts(UpgradeItems.Storage,next))return "Choose a capacity rack";
        if(Pockets?.Count>CapacityRack.Pockets(next))return "Locked · empty more pockets";
        return PlaceRack(PackRack,next,index,part=>PackRack=part);
    }
    public string? PocketStack(Tile item,bool take){
        if(PackRack==null || item is Air or Floor or Letterbox)return "Choose a stack";
        var pockets=Pockets??[];
        var source=take?pockets:Bag;
        var target=take?Bag:pockets;
        if(!source.TryGetValue(item,out int n))return "Choose a stack";
        if(!take && !pockets.ContainsKey(item) && pockets.Count>=CapacityRack.Pockets(PackRack.Item) ||
            target.GetValueOrDefault(item)>100000000-n)return "No room";
        List<PartRun> parts=[];
        if(take){FittedStock.Remove(pockets,item,n,parts);pockets.Remove(item);}
        else Spend(item,n,parts);
        FittedStock.Append(target,item,parts);
        target[item]=target.GetValueOrDefault(item)+n;
        Pockets=pockets.Count==0?null:pockets;
        return null;
    }
}
