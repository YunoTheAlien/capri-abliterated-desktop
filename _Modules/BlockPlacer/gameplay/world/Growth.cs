using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Seconds of active outdoor play. One roll on entry to each stage.
public sealed record GrowthRules(double ShortMin=120,double ShortMax=300,double TallMin=360,double TallMax=900,
    double Rate=1,int Reach=48,int Wake=5,int Budget=32){
    internal bool Valid=>ShortMin>0 && ShortMax>=ShortMin && ShortMax<=86400 &&
        TallMin>0 && TallMax>=TallMin && TallMax<=86400 && Rate is >=0 and <=100 &&
        Reach is >=1 and <=128 && Wake is >=1 and <=300 && Budget is >=1 and <=512;
    internal double Roll(bool taller){
        var (min,max)=taller?(TallMin,TallMax):(ShortMin,ShortMax);
        return min+Random.Shared.NextDouble()*(max-min);
    }
}
public sealed record Plant(Cell Root,Tile Kind,int Stage,double Remaining,double Last,Cell[] Crown,bool Regional=false){
    // A dose lasts for this stage, not for a fixed wall-clock interval.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? WateredAt {get;init;}
}

public sealed partial class Valley
{
    public GrowthRules Growth {get;init;}=new();
    public double GrowingTime {get;private set;}
    readonly Dictionary<Cell,Plant> plants=[];
    readonly Dictionary<Cell,Cell> treeCells=[];
    readonly Queue<Plant> pending=[];
    public IEnumerable<Plant> Growing=>plants.Values;
    public int GrowingCount=>plants.Count;
    static bool Tree(Tile kind)=>Forest.Seedling(kind);
    static Tile Wood(Tile kind)=>kind switch{BirchSapling=>Birch,Sapling=>Log,_=>Forest.Stem(kind)};
    static Tile Leaf(Tile kind)=>kind switch{BirchSapling=>Aspen,Sapling=>Leaves,_=>Forest.LeavesFor(Wood(kind))};
    static int HeightOf(Tile kind,int stage)=>stage switch{
        1=>1,2=>3,3=>5,4=>kind switch{BirchSapling or CherrySapling=>7,JungleSapling or PineSapling=>9,_=>8},_=>0
    };
    static Tile AtRoot(Tile kind,int stage)=>stage==0?kind:kind==Sprout?GreenWheat:Wood(kind);
    public static bool Soil(Tile b)=>b is Grass or Dirt or Farmland or UnderworldFarmland;
    internal void Sow(Cell root,Tile kind)=>Schedule(new(root,kind,0,Growth.Roll(false),GrowingTime,[],
        Tree(kind) && (kind is not (Sapling or BirchSapling) || VariedForest && !CrystalZone)));
    void Schedule(Plant p){
        plants.Add(p.Root,p);
        pending.Enqueue(p);
        if(!Tree(p.Kind))return;
        for(int i=1;i<HeightOf(p.Kind,p.Stage);i++)treeCells[p.Root+new Cell(0,i,0)]=p.Root;
        foreach(var cell in p.Crown)treeCells[cell]=p.Root;
    }
    // Harvesting a growing tree retires it. A later stage must never replace
    // a cut trunk or erase a block that the player put in its place.
    void CancelGrowth(Cell at){
        if(!plants.Remove(treeCells.GetValueOrDefault(at,at),out var p))return;
        if(!Tree(p.Kind))return;
        for(int i=1;i<HeightOf(p.Kind,p.Stage);i++)treeCells.Remove(p.Root+new Cell(0,i,0));
        foreach(var cell in p.Crown)treeCells.Remove(cell);
    }
    internal void RestorePlants(Plant[]? records,double time){
        if(!Growth.Valid || !double.IsFinite(time) || time<0)throw new InvalidDataException("Invalid growth settings");
        GrowingTime=time;
        foreach(var p in records??[]){
            if(p==null || !Inside(p.Root) || !CosmicStarter(p.Kind) && !Tree(p.Kind) && p.Kind is not (Sprout or BerryBush or CarrotTop or PotatoEye or BareStarAppleBush or BareStarBerryBush) ||
                p.Stage<0 || p.Stage>(Tree(p.Kind)?3:p.Kind==Sprout?1:0) ||
                p.WateredAt is double watered && (!double.IsFinite(watered) || watered<0 || watered>time || Tree(p.Kind)) ||
                p.Remaining is not (>=0 and <=86400) || p.Last<0 || p.Last>time || !double.IsFinite(p.Last) ||
                p.Crown==null || p.Crown.Length>75 || plants.ContainsKey(p.Root) || treeCells.ContainsKey(p.Root) ||
                Block(p.Root)!=AtRoot(p.Kind,p.Stage))throw new InvalidDataException("Invalid planted crop");
            int height=HeightOf(p.Kind,p.Stage);
            for(int i=1;i<height;i++){
                var c=p.Root+new Cell(0,i,0);
                if(Block(c)!=Wood(p.Kind) || treeCells.ContainsKey(c))throw new InvalidDataException("Invalid growing trunk");
            }
            foreach(var c in p.Crown)
                if(height<3 || !Inside(c) || !InCrown(p.Root,c,height) || Block(c)!=Leaf(p.Kind) || treeCells.ContainsKey(c))
                    throw new InvalidDataException("Invalid growing crown");
            Schedule(p);
        }
    }
    double Sky(Plant plant){
        double scale=1;
        int start=Math.Max(1,HeightOf(plant.Kind,plant.Stage));
        if(raised.TryGetValue((plant.Root.X,plant.Root.Z),out var heights)){
            foreach(int y in heights){
                if(y<plant.Root.Y+start)continue;
                var c=plant.Root with {Y=y};
                if(treeCells.TryGetValue(c,out var root) && root==plant.Root)continue;
                var cover=Block(c);
                if(Forest.Crown(cover) || cover is Leaves or Aspen or Ice or Water)scale*=.6;
                else if(cover!=Glass)return 0;
            }
        }
        int cap=SurfaceCap(plant.Root.X,plant.Root.Z);
        for(int y=plant.Root.Y+start;y<cap;y++){
            var cell=plant.Root with {Y=y};
            if(treeCells.GetValueOrDefault(cell)==plant.Root && treeCells.ContainsKey(cell))continue;
            var tile=Block(cell);
            if(Forest.Crown(tile) || tile is Leaves or Aspen or Ice or Water)scale*=.6;
            else if(Solid(tile) && tile!=Glass)return 0;
        }
        return scale;
    }
    // Wake a bounded slice of only the planted list. One visible stage per
    // visit, even if a distant field has accumulated a long wait.
    public bool Grow(double seconds,Vector3 eye,ExplorerState[] players,Vector3? secondEye=null){
        if(!double.IsFinite(seconds) || seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        if(plants.Count==0){pending.Clear();return false;}
        GrowingTime+=seconds;
        bool changed=false;
        int budget=Math.Min(Growth.Budget,pending.Count);
        for(int i=0;i<budget;i++){
            var p=pending.Dequeue();
            if(!ReferenceEquals(plants.GetValueOrDefault(p.Root),p))continue;
            if(Vector3.DistanceSquared(p.Root.Centre,eye)>Growth.Reach*Growth.Reach &&
                (secondEye==null || Vector3.DistanceSquared(p.Root.Centre,secondEye.Value)>Growth.Reach*Growth.Reach)){
                pending.Enqueue(p);continue;
            }
            var soil=Block(p.Root+new Cell(0,-1,0));
            bool glow=soil is GlowSoil or UnderworldFarmland && (CosmicStarter(p.Kind) || p.Kind is StarSapling or BareStarAppleBush or BareStarBerryBush);
            if(!glow && !Soil(soil)){CancelGrowth(p.Root);continue;}
            double light=glow?1:Sky(p);
            double elapsed=GrowingTime-p.Last;
            if(!Tree(p.Kind) && soil is Farmland or UnderworldFarmland){
                var plot=p.Root+new Cell(0,-1,0);
                // No retroactive bonus for time before the player watered.
                double wet=p.WateredAt is double from?GrowingTime-Math.Max(p.Last,from):WetPlot(plot)?elapsed:0;
                elapsed=elapsed*1.2+wet*.5;
            }
            double left=Math.Max(0,p.Remaining-elapsed*Growth.Rate*light);
            if(left==0 && light>0 && Growth.Rate>0 && Advance(p,players)){changed=true;continue;}
            var next=p with {Last=GrowingTime,Remaining=left};
            plants[p.Root]=next;
            pending.Enqueue(next);
        }
        return changed;
    }
    static bool InCrown(Cell root,Cell c,int height){
        int x=Math.Abs(c.X-root.X),z=Math.Abs(c.Z-root.Z),y=c.Y-(root.Y+height-1);
        int radius=height==3?1:2;
        return Math.Abs(y)<=1 && x<=radius && z<=radius && x+z+Math.Abs(y)<=radius+1 && (x+z>0 || y>0);
    }
    bool Advance(Plant p,ExplorerState[] players){
        int next=p.Stage+1;
        if(!Tree(p.Kind)){
            Tile result=p.Kind switch{
                StarPip or BareStarAppleBush=>StarAppleBush,StarCutting or BareStarBerryBush=>StarBerryBush,StarTop=>StarCarrots,
                StarEye=>StarPotatoes,StarSpores=>StarCluster,
                BerryBush=>RipeBush,CarrotTop=>RipeCarrots,PotatoEye=>RipePotatoes,
                _=>next==1?GreenWheat:RipeWheat
            };
            Set(p.Root,result);
            if(result==GreenWheat)Schedule(new(p.Root,p.Kind,next,Growth.Roll(false),GrowingTime,[]));
            return true;
        }
        int height=HeightOf(p.Kind,next),old=HeightOf(p.Kind,p.Stage);
        bool mature=next==4 && p.Regional;
        if(p.Root.Y+height+(mature?1:0)>=Ceiling)return false;
        bool Occupied(Cell c)=>Animals.Occupied(c) || players.Any(player=>player.Touches(c));
        for(int i=old;i<height;i++){
            var c=p.Root+new Cell(0,i,0);
            if(Occupied(c) || Reserved(c) || OnTrack(c) || InBelt(c) || i>0 && Block(c)!=Air && !p.Crown.Contains(c))return false;
        }
        CancelGrowth(p.Root);
        foreach(var c in p.Crown)Set(c,Air);
        bool Free(Cell c)=>Inside(c) && Block(c)==Air && !Occupied(c) && !Reserved(c) && !OnTrack(c) && !InBelt(c);
        if(mature){
            var ground=p.Root+new Cell(0,-1,0);
            Forest.Shape(Profile,ground,Forest.Stem(p.Kind),height,(x,y,z,tile)=>{
                var c=ground+new Cell(x,y,z);
                if(x==0 && z==0 && y<=height || Free(c))Set(c,tile);
            });
            return true;
        }
        for(int i=old;i<height;i++)Set(p.Root+new Cell(0,i,0),Wood(p.Kind));
        var crown=new List<Cell>();
        if(height>=3){
            for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)for(int y=height-2;y<=height;y++){
                var c=p.Root+new Cell(x,y,z);
                if(InCrown(p.Root,c,height) && Free(c)){
                    Set(c,Leaf(p.Kind));crown.Add(c);
                }
            }
        }
        if(next<4)Schedule(new(p.Root,p.Kind,next,Growth.Roll(true),GrowingTime,crown.ToArray(),p.Regional));
        return true;
    }
}
