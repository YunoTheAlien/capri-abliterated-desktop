using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public static class CapacityRack
{
    public static bool IsRack(Tile item)=>item is GoldRack or DiamondRack;
    public static int Level(Tile item)=>item switch{DiamondRack=>2,GoldRack=>1,_=>0};
    public static int Pockets(Tile item)=>6*Level(item);
    public static int Freight(Tile item)=>32+16*Level(item);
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
        if((old?.Item??Air)==next)return "Already fitted";
        if(next!=Air && Bag.GetValueOrDefault(next)<1)return "Carry the fitting first";
        if(old!=null && Bag.GetValueOrDefault(old.Item)>=100000000)return "No room for the old fitting";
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
    public string? FitChest(Valley land,Cell at,Tile next){
        if(!land.NearStorage(Eye(),at) || land.Block(at)!=Chest || land.Contents(at) is not {} stock)
            return "Choose a nearby chest";
        if(next!=Air && !CapacityRack.IsRack(next))return "Choose a capacity rack";
        if(stock.Count>Valley.ChestSlots+CapacityRack.Pockets(next))return "Locked · empty more slots";
        return Exchange(land.StoredRack(at),next,part=>land.SetRack(at,part));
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
    public string? FitPack(Tile next){
        if(next!=Air && !CapacityRack.IsRack(next))return "Choose a capacity rack";
        if(Pockets?.Count>CapacityRack.Pockets(next))return "Locked · empty more pockets";
        return Exchange(PackRack,next,part=>PackRack=part);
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
