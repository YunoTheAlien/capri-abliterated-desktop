using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public BoundaryChoice Yard {get;set;}=new(Tall:true);
    internal bool Intersects(Cell at,BlockDesign design)=>Touches(at) &&
        design.Overlaps(FromCell(Feet,at)+offset,half-new Vector3(.0001f));
}

public sealed partial class Valley
{
    static readonly Cell[] horizontal=[new(0,0,-1),new(1,0,0),new(0,0,1),new(-1,0,0)];
    sealed record Assembly(Boundary Item,Dictionary<Cell,List<BoundaryBox>> Boxes);
    readonly Dictionary<Cell,Assembly> yard=[];
    public Boundary? BoundaryAt(Cell at)=>yard.GetValueOrDefault(at)?.Item;
    public IReadOnlyList<BoundaryBox> BoundaryBoxes(Cell at)=>yard[at].Boxes[at];
    public IEnumerable<Boundary> Boundaries=>yard.Where(p=>p.Value.Item.At==p.Key).Select(p=>p.Value.Item);
    public int FenceMask(Cell at){
        int mask=0;
        for(int i=0;i<4;i++){
            var p=at+horizontal[i];
            if(!Inside(p))continue;
            var t=Block(p);
            if(BoundaryAt(p) is {} neighbour?neighbour.Connects(p,at):
                Solid(t) && (!Model(t) || t==Chest || DesignAt(p)?.FillsCell==true))mask|=1<<i;
        }
        return mask;
    }

    // A straight connection owns the centre-to-pier section. At a corner the
    // first side takes it instead, so a T junction never draws it twice.
    void JoinPier(Assembly gate,Cell post,Cell inward){
        var outside=new Cell(-inward.X,0,-inward.Z);
        bool bridge=true;
        void Join(Cell side){
            if(BoundaryAt(post+side) is not {Kind:Fence or StoneWall} fence || fence.At!=post+side)return;
            BoundaryParts.Join(gate.Boxes,gate.Item,fence,post,inward,side,bridge);
            bridge=false;
        }
        Join(outside);
        foreach(var side in horizontal){
            if(side!=inward && side!=outside)Join(side);
        }
    }
    Assembly Shape(Boundary item){
        var a=new Assembly(item,BoundaryParts.Build(item,item.Kind is Fence or StoneWall?FenceMask(item.At):0));
        if(item.Kind==Gate){
            JoinPier(a,item.At,item.Across);
            JoinPier(a,item.End,new(-item.Across.X,0,-item.Across.Z));
        }
        return a;
    }
    static BlockDesign HullOf(List<BoundaryBox> boxes)=>new(boxes.Select(b=>b.Part).ToArray());

    void RefreshNeighbours(Cell changed){
        if(yard.Count==0)return;
        foreach(var side in horizontal){
            Cell p=changed+side;
            if(BoundaryAt(p) is not {Kind:Fence or Gate or StoneWall} item || !item.Post(p))continue;
            var updated=Shape(item);
            foreach(var (cell,boxes) in updated.Boxes){
                yard[cell]=updated;
                designs[cell]=HullOf(boxes);
                Changed?.Invoke(cell);
            }
        }
    }

    // Validate the entire next pose before touching edits. A failed swing must
    // leave both the current leaves and every unrelated block in place.
    internal static bool ValidBoundary(Boundary item)=>BoundaryParts.Supports(item.Kind) && item.Choice?.Valid==true &&
        item.Choice.For(item.Kind)==item.Choice && item.Turns is >=0 and <=3 &&
        (item.Kind is Gate or BuildingStairs || item.Turns==0) && (!item.Open || item.Kind==Gate) &&
        (!item.Inverted || item.Kind is BuildingStairs or BuildingSlab) && Inside(item.At);
    string? Install(Boundary item,Assembly? old,ExplorerState? player,ExplorerState? other){
        if(!ValidBoundary(item))return "Invalid building part";
        var next=Shape(item);
        var hulls=new Dictionary<Cell,BlockDesign>();
        foreach(var (p,boxes) in next.Boxes){
            if(!Inside(p) || (old==null || !old.Boxes.ContainsKey(p)) && Block(p)!=Air ||
               Reserved(p) || OnTrack(p) || InBelt(p) || TransportBusy(p))return "Clear space for this building part";
            var hull=hulls[p]=HullOf(boxes);
            if(player?.Intersects(p,hull)==true || other?.Intersects(p,hull)==true)return "Someone is in the way";
            if(Animals.Occupied(p))return "Animal in the way";
        }
        if(old!=null)RemoveBoundary(old);
        foreach(var (p,hull) in hulls){
            yard[p]=next;
            designs[p]=hull;
            Set(p,item.Kind);
        }
        foreach(var p in hulls.Keys)RefreshNeighbours(p);
        return null;
    }
    void RemoveBoundary(Assembly old,Cell? replacing=null){
        foreach(var p in old.Boxes.Keys)yard.Remove(p);
        foreach(var p in old.Boxes.Keys)if(p!=replacing)Set(p,Air);
    }
    public string? PlaceBoundary(Cell at,Tile kind,int turns,ExplorerState player,ExplorerState other,bool underside=false){
        var choice=player.Creative?player.Yard:player.Fitted(kind)?.Finish;
        if(choice==null || !player.Creative && player.Bag.GetValueOrDefault(kind)<1)return "Out of building parts";
        if(!choice.Valid)return "Invalid building material";
        if(BoundaryParts.Hidden(BoundaryParts.Materials[choice.Material]))return "Choose a building material without ore";
        var error=Install(new(at,kind,choice.For(kind),kind is Gate or BuildingStairs?turns:0,
            Inverted:kind is BuildingStairs or BuildingSlab && underside,Crafted:!player.Creative),null,player,other);
        if(error==null && !player.Creative)player.Spend(kind);
        return error;
    }
    public string? ToggleGate(Cell hit,ExplorerState player,ExplorerState other)=>
        yard.TryGetValue(hit,out var a) && a.Item.Kind==Gate?
            Install(a.Item with{Open=!a.Item.Open},a,player,other):"No gate here";
    internal void RestoreBoundary(Boundary b){
        if(b==null || Install(b,null,null,null)!=null)throw new InvalidDataException("Invalid building part");
    }
}
