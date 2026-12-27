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
    internal bool HasDrops=>piles.Count!=0;
    public IEnumerable<GroundDrop> NearbyDrops(Cell centre,int radius){
        if(piles.Count==0)yield break;
        for(int x=(centre.X-radius)>>4;x<=(centre.X+radius)>>4;x++)
        for(int z=(centre.Z-radius)>>4;z<=(centre.Z+radius)>>4;z++)
            if(piles.TryGetValue((x,z),out var list))
                foreach(var d in list)if(Math.Abs(d.At.Y-centre.Y)<=radius)yield return d;
    }
    // Skip empty sky without generating every intervening chunk. An edited
    // platform below the drop takes precedence over the natural surface.
    internal Cell BelowOpenSky(Cell at){
        int cap=Math.Max(48,SurfaceCap(at.X,at.Z));
        if(at.Y<=cap)return at;
        if(raised.TryGetValue((at.X,at.Z),out var heights)){
            var below=heights.GetViewBetween(cap,at.Y-1);
            if(below.Count>0)cap=below.Max+1;
        }
        return at with{Y=cap};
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
            Leave(d with{At=ExplorerState.LandingCell(this,d.At)??d.At});
        }
    }
    // A support can be mined out from under an existing pile.
    internal void SettleAbove(Cell at){
        if(!piles.TryGetValue(at.Chunk,out var list))return;
        var above=at+new Cell(0,1,0);
        for(int i=0;i<list.Count;i++){
            var drop=list[i];
            if(drop.At!=above || ExplorerState.LandingCell(this,above) is not Cell ground || ground==above)continue;
            list[i]=drop with{At=ground};
            DropRevision++;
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

    // Set only while a player's own right-click or held use runs: what that gathers lands on the ground, not in the bag.
    public bool HandToGround {get;set;}

    // Where a dropped or gathered item lands: the open cell in front of the eye, else the feet's own, settled down onto
    // the first solid block below, never inside one.
    internal Cell? DropCell(Valley land){
        var aim=Direction();
        var flat=new Vector3(aim.X,0,aim.Z);
        var ahead=flat.LengthSquared()>1e-6f?Cell.At(Feet+Vector3.Normalize(flat)*2.2f+Vector3.UnitY*.5f):Cell.At(Feet);
        return LandingCell(land,Open(land,ahead)?ahead:Cell.At(Feet+Vector3.UnitY*.5f));
    }
    static bool Open(Valley land,Cell at)=>Valley.Inside(at) && !Valley.Solid(land.Block(at)) && land.Block(at)!=Lava;
    internal static Cell? LandingCell(Valley land,Cell at){
        if(!Open(land,at))return null;
        at=land.BelowOpenSky(at);
        while(Open(land,at+new Cell(0,-1,0)))at+=new Cell(0,-1,0);
        return at;
    }

    // Puts count of an item from the bag on the ground in front: its recorded parts (a fitted tool, a plan) as they are.
    public bool DropOut(Valley land,Tile item,int count){
        if(Creative || item==Air || count<=0 || Bag.GetValueOrDefault(item)<count || DropCell(land) is not Cell at)return false;
        var taken=new List<PartRun>();
        Spend(item,count,taken);
        foreach(var run in taken)land.Leave(new GroundDrop(at,run.Part,run.Count));
        int plain=count-taken.Sum(run=>run.Count);
        if(plain>0)land.Leave(new GroundDrop(at,new(item),plain));
        return true;
    }
    // Q: one of the held item, or with stack its whole stack.
    public bool DropHeld(Valley land,bool stack)=>DropOut(land,Held(),stack?Bag.GetValueOrDefault(Held()):1);
}
