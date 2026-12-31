using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public static readonly IReadOnlyList<Tile> Sockets=[CpuCard,MemoryCard,GraphicsCard,MagiDrive,Motherboard];
    public sealed record Hardware(FittedPart? Case,FittedPart?[] Cards);
    readonly Dictionary<Cell,Hardware> computers=[];
    internal Hardware? ComputerAt(Cell at)=>computers.GetValueOrDefault(at);
    public Tile Card(Cell at,int slot)=>ComputerAt(at)?.Cards[slot]?.Item??Air;
    public bool NearComputer(Vector3 eye,Cell at)=>Block(at)==ComputerCase &&
        Vector3.DistanceSquared(at.Centre,eye)<=ChestRange*ChestRange && !ConstructionAt(at);
    public IEnumerable<Cell> NearbyComputers(Vector3 eye)=>computers.Keys.Where(c=>NearComputer(eye,c))
        .OrderBy(c=>Vector3.DistanceSquared(c.Centre,eye));
    internal void SetComputer(Cell at,Hardware hardware){
        if(Block(at)!=ComputerCase || hardware.Case is {} frame && (frame.Item!=ComputerCase || !frame.Valid()) ||
           hardware.Cards==null || hardware.Cards.Length!=Sockets.Count ||
           hardware.Cards.Where((card,i)=>card!=null && (card.Item!=Sockets[i] || !card.Valid())).Any())
            throw new InvalidDataException("Invalid computer components");
        computers[at]=hardware;CargoRevision++;Changed?.Invoke(at);
    }
}

public sealed partial class ExplorerState
{
    public string? FitComputer(Valley land,Cell at,int index,Tile item){
        if(!land.NearComputer(Eye(),at) || land.ComputerAt(at) is not {} hardware)return "Out of reach";
        if((uint)index>=Valley.Sockets.Count || item!=Air && Valley.Sockets[index]!=item)return "Wrong component";
        return Exchange(hardware.Cards[index],item,part=>{
            var cards=hardware.Cards.ToArray();cards[index]=part;
            land.SetComputer(at,hardware with{Cards=cards});
        });
    }
}
