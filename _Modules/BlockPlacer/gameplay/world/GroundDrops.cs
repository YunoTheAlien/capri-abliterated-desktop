using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed record GroundDrop(Cell At,FittedPart Part,int Count);

public sealed partial class Valley
{
    // Keep piles outside the terrain cache. Two players see and consume
    // the same pile, and eviction never rerolls its contents.
    readonly Dictionary<(int X,int Z),List<GroundDrop>> piles=[];
    public IEnumerable<GroundDrop> GroundDrops=>piles.Values.SelectMany(list=>list);
    public int DropRevision {get;private set;}
    public IEnumerable<GroundDrop> NearbyDrops(Cell centre,int radius){
        if(piles.Count==0)yield break;
        for(int x=(centre.X-radius)>>4;x<=(centre.X+radius)>>4;x++)
        for(int z=(centre.Z-radius)>>4;z<=(centre.Z+radius)>>4;z++)
            if(piles.TryGetValue((x,z),out var list))
                foreach(var d in list)if(Math.Abs(d.At.Y-centre.Y)<=radius)yield return d;
    }
    internal void Leave(GroundDrop drop){
        var key=drop.At.Chunk;
        if(!piles.TryGetValue(key,out var list))piles[key]=list=[];
        int i=list.FindIndex(d=>d.At==drop.At && d.Part.Same(drop.Part) && d.Count<=100000000-drop.Count);
        if(i<0)list.Add(drop);
        else list[i]=drop with {Count=drop.Count+list[i].Count};
        DropRevision++;
    }
    internal void RestoreDrops(GroundDrop[]? saved){
        if(saved==null)return;
        foreach(var d in saved){
            if(d==null || !Inside(d.At) || d.Part==null || d.Part.Item is Floor or Water or Lava ||
                !d.Part.Valid() || d.Count is <=0 or >100000000)throw new InvalidDataException("Invalid ground drop");
            Leave(d);
        }
    }
    internal bool TakePile(ExplorerState player,Cell at){
        if(!piles.TryGetValue(at.Chunk,out var list))return false;
        bool taken=false;
        for(int i=0;i<list.Count;){
            var d=list[i];
            if(d.At!=at || !player.ReceiveDrop(d)){i++;continue;}
            list.RemoveAt(i);taken=true;
        }
        if(list.Count==0)piles.Remove(at.Chunk);
        if(taken)DropRevision++;
        return taken;
    }
}

public sealed partial class ExplorerState
{
    internal bool ReceiveDrop(GroundDrop drop){
        var item=drop.Part.Item;
        if(Bag.GetValueOrDefault(item)>100000000-drop.Count)return false;
        if(drop.Part.Recorded)FittedStock.Append(Bag,item,[new(drop.Part,drop.Count)]);
        Give(item,drop.Count);
        return true;
    }

    bool ReachDrop(Valley land,Cell at){
        var delta=at.Centre-Eye();
        float distance=delta.Length();
        if(distance>5.5f)return false;
        if(distance<.01f)return true;
        var hit=Trace(land,delta/distance,out float range);
        return hit==null || hit.Value.Target==at || range>=distance;
    }

    public GroundDrop? AimedDrop(Valley land){
        var eye=Eye();var aim=Direction();
        GroundDrop? best=null;
        float score=float.MaxValue;
        foreach(var d in land.NearbyDrops(Cell.At(eye),7)){
            var delta=d.At.Centre-Vector3.UnitY*.21f-eye;
            float along=Vector3.Dot(delta,aim);
            float miss=(delta-aim*along).LengthSquared();
            float near=Vector3.DistanceSquared(Feet,d.At.Centre);
            float rank=along>=0 && miss<.55f?miss+.012f*along:near<2.25f?1+near:float.MaxValue;
            if(rank>=score || !ReachDrop(land,d.At))continue;
            best=d;score=rank;
        }
        return best;
    }
    public bool TakeDrops(Valley land,Cell at)=>!Creative && ReachDrop(land,at) && land.TakePile(this,at);
}
