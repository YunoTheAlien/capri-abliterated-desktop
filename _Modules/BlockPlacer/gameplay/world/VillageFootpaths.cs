using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    static readonly Cell headStep=new(0,1,0),below=new(0,-1,0);

    // A route stores standing cells, including height. A single stair changes
    // one horizontal coordinate and at most one vertical block.
    internal static bool AdjacentStep(Cell a,Cell b)=>
        Math.Abs((long)a.Y-b.Y)<=1 && Math.Abs((long)a.X-b.X)+Math.Abs((long)a.Z-b.Z)==1;

    static bool FootSpace(Tile tile)=>tile is Air or Litter or Tuft or Flower or Branch or Rock or Mushrooms or Lightvine;
    bool HeadSpace(Cell p)=>Inside(p) && Block(p) is Air or Lightvine && !OnTrack(p) && !InBelt(p);
    bool StreetLanding(Cell p,int id){
        if(!Inside(p) || !FootSpace(Block(p)) || !HeadSpace(p+headStep) ||
            OnTrack(p) || InBelt(p) || Warded(p,2,id) || !CanEnter(p.X,p.Z,VisitorKind.Resident))return false;
        var ground=Block(p+below);
        if(!Solid(ground))return false;
        // Authored market aisles include plank decks made of multiple parts.
        // Match the installed footing to the plan before accepting it.
        if(Model(ground)){
            if(DesignAt(p+below) is not {} shape)return false;
            if(!shape.FillsCell && !(Lot(p) is {} site && p.Y==site.Front.Y &&
                site.Parcel.Plan.Shapes.TryGetValue(Relative(p+below,site.Front),out var deck) && shape.Equals(deck)))return false;
        }
        // Stay at doorway height inside a building. A quarry's existing
        // work lane has raised treads behind its apron.
        return Lot(p) is not {} lot || p.Y==lot.Front.Y ||
            lot.Parcel.Design==VillagePlan.Quarry && (p==WorkLane(lot,-1,lot.Front.Z-p.Z) ||
                p==WorkLane(lot,1,lot.Front.Z-p.Z));
    }
    // A sign keeps a clear patch in front of it. Rings widen to four blocks,
    // straight ahead first, then beside, never behind the sign's own row.
    static readonly Cell[] signRings=Enumerable.Range(1,4).SelectMany(r=>
        from dx in Enumerable.Range(-r,2*r+1) from dz in Enumerable.Range(0,r+1)
        where Math.Max(Math.Abs(dx),dz)==r orderby Math.Abs(dx),-dz select new Cell(dx,0,dz)).ToArray();
    public Cell? SignLanding(VillageLot lot,int id){
        foreach(var d in signRings){
            var at=StreetHeight(lot.Sign+d);
            if(StreetLanding(at,id))return at;
        }
        return null;
    }
    public const int RescueDistance=100;
    Cell StreetHeight(Cell beside){
        if(Solid(Block(beside)))return beside+headStep;
        return Solid(Block(beside+below))?beside:beside+below;
    }
    bool ClearStep(Cell a,Cell b,int id){
        if(!AdjacentStep(a,b))return false;
        if(a.Y==b.Y)return true;
        // The lower square needs a third clear cell while the body is
        // crossing the lip, in either direction.
        var crown=(a.Y<b.Y?a:b)+headStep+headStep;
        return HeadSpace(crown) && !Warded(crown,1,id);
    }
}

public sealed partial record ResidentWalk
{
    // Lift before crossing the rise. On the reverse walk the same position
    // brings the feet clear of the edge before dropping.
    public Vector3 CentreAt(int ms){
        int i=ms/500;
        if(i+1==Route.Length)return Route[i].Centre;
        return Stride(Route[i],Route[i+1],ms%500/500f);
    }
    internal static Vector3 Stride(Cell start,Cell end,float t){
        var a=start.Centre;var b=end.Centre;
        if(a.Y==b.Y)return Vector3.Lerp(a,b,t);
        bool rising=b.Y>a.Y;
        float across=Math.Clamp((t-(rising?.4f:0))/.6f,0,1);
        float lift=Math.Clamp((t-(rising?0:.6f))/.4f,0,1);
        return Vector3.Lerp(a,b,across) with {Y=a.Y+(b.Y-a.Y)*lift};
    }
}
