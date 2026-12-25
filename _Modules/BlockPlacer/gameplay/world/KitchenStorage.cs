using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public static bool Cabinet(Tile t)=>t is DecorOakCabinet or DecorBirchCabinet or DecorStarCabinet;
    public static bool StorageBlock(Tile t)=>t==Chest || Cabinet(t) || t==AreaFlatten;

    // Adjacent cabinets form one run at an oven. Keep the normal eight-block
    // reach, lot boundary and ordering. Never copy, pool or reserve stacks.
    static readonly Cell[] kitchenSides=[new(1,0,0),new(-1,0,0),new(0,1,0),new(0,-1,0),new(0,0,1),new(0,0,-1)];
    internal HashSet<Cell> Kitchen(Cell oven,Vector3 eye){
        HashSet<Cell> linked=[];
        if(Block(oven)!=Oven || ConstructionAt(oven))return linked;
        var address=Lot(oven);
        Queue<Cell> queue=new();
        queue.Enqueue(oven);
        while(queue.TryDequeue(out var p)){
            foreach(var step in kitchenSides){
                var next=p+step;
                if(!chests.ContainsKey(next) || linked.Contains(next) || !Cabinet(Block(next)) ||
                   Lot(next)!=address || Vector3.DistanceSquared(next.Centre,eye)>ChestRange*ChestRange)continue;
                linked.Add(next);
                queue.Enqueue(next);
            }
        }
        return linked;
    }
}
