using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// A placed anvil owns one job. Removing it invalidates the old handle even
// if somebody places a new anvil at exactly the same coordinates.
public sealed partial class Valley
{
    readonly Dictionary<Cell,CraftWork> resting=[];
    public CraftWork? RestingPart(Cell at)=>resting.GetValueOrDefault(at);
    public IEnumerable<CraftWork> RestingParts=>resting.Values;
    public event Action<Cell>? PartChanged;
    internal bool RestPart(CraftWork work){
        if(work.Station is not Cell at || Block(at)!=Anvil || !resting.TryAdd(at,work))return false;
        PartChanged?.Invoke(at);return true;
    }
    internal void RemoveWork(Cell at){
        if(resting.Remove(at))PartChanged?.Invoke(at);
    }
}

public sealed partial class CraftWork
{
    readonly List<int> contacts=[];
    public bool BelongsTo(ExplorerState player)=>owner==player;
    public bool NearbyFirst=>chestsFirst;
    public IReadOnlyDictionary<int,Tile>? Choices=>selections;
    public bool StockReady()=>ExplorerState.Resolve(Product,selections) is {} r &&
        owner.Supplies(world,true,chestsFirst).Capacity(Product,r)>=Count;
    public void Cancel(){
        if(Station is Cell at && world.RestingPart(at)==this)world.RemoveWork(at);
    }

    // Persist only recipe inputs and accepted touches. Replaying these on a
    // seeded blank validates every patch without paying or granting anything.
    // Gauge is retained for old save files. Deburring no longer consults inventory.
    internal sealed record SavedPart(int Seat,Tile Product,int Count,bool NearbyFirst,
        Dictionary<int,Tile>? Choices,int Seed,int[] Contacts,int Heat,bool Gauge);

    internal SavedPart? SavePart(ExplorerState[] players){
        if(Complete)return null;
        int seat=Array.IndexOf(players,owner);
        if(seat<0)throw new InvalidDataException("Unknown anvil owner");
        return new(seat,Product,Count,chestsFirst,selections,Seed,contacts.ToArray(),Heat,false);
    }
    internal static void Restore(SavedPart saved,Cell at,ExplorerState[] players,Valley land){
        if((uint)saved.Seat>=(uint)players.Length || land.Block(at)!=Anvil ||
           !ExplorerState.AnvilPart(saved.Product) || saved.Count is <1 or >ManualLimit ||
           saved.Seed<0 || saved.Heat is <0 or >GearWork.HeatMs || saved.Contacts is not {Length:<44} ||
           ExplorerState.Resolve(saved.Product,saved.Choices)==null)
            throw new InvalidDataException("Invalid anvil job");
        var w=new CraftWork(players[saved.Seat],land,saved.Product,saved.Count,saved.NearbyFirst,saved.Choices,at,saved.Seed);
        foreach(int target in saved.Contacts)
            if(!w.Contact(target,false,static _=>true))throw new InvalidDataException("Invalid anvil stroke");
        if(w.Complete || !w.Hot && saved.Heat!=0 || saved.Gauge && w.Task!=Operation.File || !land.RestPart(w))
            throw new InvalidDataException("Invalid unfinished part");
        if(w.Hot)w.Advance(GearWork.HeatMs-saved.Heat);
    }
}
