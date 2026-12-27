using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// One sealed load per carrier. Ordinary inventory operations only see the reusable tool.
public sealed record ChestLoad(string? Name,Dictionary<Tile,int> Stock,FittedPart? Rack,
    Dictionary<Tile,PartRun[]>? Fittings)
{
    internal void Validate(){
        if(!Valley.ValidLabel(Name) || !CapacityRack.Valid(Rack) || Stock==null ||
            Stock.Count>Valley.ChestSlots+CapacityRack.Pockets(Rack?.Item??Air) ||
            Stock.Any(e=>!Items.Known(e.Key) || e.Key is Air or Floor || e.Value is <=0 or >100000000))
            throw new InvalidDataException("Invalid trolley load");
        FittedStock.Load(Stock,Fittings);
    }
}

public sealed partial class ExplorerState
{
    public ChestLoad? CarriedChest {get;set;}
}

public sealed partial class Valley
{
    internal string? LiftChest(ExplorerState player,Cell at){
        if(Block(at)!=Chest || Contents(at) is not {} stock)return "Aim at a chest";
        if(Reserved(at) || TransportBusy(at) || InBelt(at) || OnTrack(at) ||
           OrderAt(at+new Cell(0,1,0))!=null || Block(at+new Cell(0,1,0))==HotCrucible)
            return "Chest in use";
        // Detach the complete storage record before clearing the cell. No ordinary
        // mining, item generation or transfer through the player's loose stacks.
        player.CarriedChest=new(ChestName(at),stock,StoredRack(at),FittedStock.Save(stock));
        chests.Remove(at);
        Set(at,Air);
        return null;
    }

    internal void SetDownChest(ExplorerState player,Cell at,ChestLoad load){
        var stock=new ChestStock(load.Stock){Rack=load.Rack};
        FittedStock.Load(stock,load.Fittings);
        chests.Add(at,stock);
        NameChest(at,load.Name);
        player.CarriedChest=null;
        Set(at,Chest);
    }
}
