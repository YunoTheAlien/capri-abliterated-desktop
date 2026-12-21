using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct Belt(Cell Start,Cell End)
    {
        public bool Vertical=>Start.X==End.X;
        public int Length=>Vertical?End.Y-Start.Y:End.X-Start.X;
        public Cell At(int i)=>Start+(Vertical?new Cell(0,i,0):new Cell(i,0,0));
        public Cell Other(Cell at)=>at==Start?End:Start;
    }

    // Index the whole span so crossings and obstructions are local checks.
    readonly Dictionary<Cell,Belt> spans=[];
    readonly Dictionary<Belt,BeltLine> lines=[];
    public bool HasBelts=>spans.Count!=0;
    public IEnumerable<Belt> Belts=>lines.Keys;
    public BeltLine Line(Belt belt)=>lines[belt];
    public bool InBelt(Cell at)=>spans.ContainsKey(at);
    public Belt? Pulley(Cell at)=>spans.TryGetValue(at,out var b) && (b.Start==at || b.End==at)?b:null;
    public bool BeltClear(Belt b){
        for(int i=1;i<b.Length;i++)if(Block(b.At(i))!=Air)return false;
        return true;
    }
    public string? FitBelt(Cell a,Cell b)=>FitBelt(a,b,false);
    internal string? FitBelt(Cell a,Cell b,bool restoring){
        if(!Inside(a) || !Inside(b) || a==b || a.Z!=b.Z || a.X!=b.X && a.Y!=b.Y)
            return "Line up two axles horizontally or vertically";
        const int reach=8;
        if(Math.Abs((long)a.X-b.X)>reach || Math.Abs((long)a.Y-b.Y)>reach)return "Keep axles within 8 blocks";
        if(Block(a)!=Axle || Block(b)!=Axle)return "Choose two bare axles";
        if(ShaftAlongX(a) || ShaftAlongX(b))return "Choose north-south axles for this belt";
        var belt=a.X>b.X || a.Y>b.Y?new Belt(b,a):new Belt(a,b);
        for(int i=0;i<=belt.Length;i++)if(InBelt(belt.At(i)) || OnTrack(belt.At(i)) || Reserved(belt.At(i)))return "Another route is in the way";
        if(!restoring && !BeltClear(belt))return "Clear the belt path";
        for(int i=0;i<=belt.Length;i++)spans.Add(belt.At(i),belt);
        lines.Add(belt,new(belt));
        beltRegions=null;
        links.Clear();
        return null;
    }
    internal void UnfitBelt(Belt belt){
        if(lines[belt].Loaded)throw new InvalidOperationException("Unload the belt first");
        lines.Remove(belt);
        beltRegions=null;
        for(int i=0;i<=belt.Length;i++)spans.Remove(belt.At(i));
        links.Clear();
    }
}

public sealed partial class ExplorerState
{
    // A first click is a selection only. Never save or charge for it.
    Cell? beltStart;
    internal Cell? BeltAnchor=>beltStart;
    internal void CancelBelt()=>beltStart=null;
    public string BeltHint(Cell at)=>beltStart==at?"RMB cancel belt":
        beltStart==null?"RMB start drive belt":"RMB connect belt · Straight run up to 8 blocks";
    internal string UseBelt(Valley land,Cell at){
        if(land.Pulley(at) is {} belt){
            if(land.Line(belt).Loaded)return "Take the items off first";
            if(Held()!=Air)return "Use an empty hand to remove the belt";
            if(!Creative && Bag.GetValueOrDefault(DriveBelt)>=100000000)return "Pack full";
            land.UnfitBelt(belt);
            if(!Creative)Give(DriveBelt);
            beltStart=null;
            return "Drive belt removed";
        }
        if(!Creative && Bag.GetValueOrDefault(DriveBelt)<1)return "Bring a drive belt";
        if(beltStart is not Cell start || land.Block(start)!=Axle || land.InBelt(start)){
            beltStart=at;
            return "Choose the second axle · RMB here to cancel";
        }
        if(start==at){beltStart=null;return "Belt cancelled";}
        if(land.FitBelt(start,at) is string issue)return issue;
        if(!Creative)Spend(DriveBelt);
        beltStart=null;
        return "Drive belt connected";
    }
}
