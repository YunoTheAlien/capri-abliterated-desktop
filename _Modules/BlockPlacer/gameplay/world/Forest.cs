using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Generated trunks alone own the narrower hull. Replacing the cell with
    // a building log clears the shape, even when its tile ID stays the same.
    public BlockDesign? TimberAt(Cell p,Tile t)=>t is DeadTrunk or BurntLog && Profile.Eroded
        ?Get(p.X>>4,p.Y>>4,p.Z>>4).Timber(p):null;
    internal BlockDesign? CollisionAt(Cell p,Tile t)=>ColonyBlocks.Shaped(t)?DesignAt(p):TimberAt(p,t);

    // Each natural jungle stem carries one climber. Keep its direction through
    // vertical region boundaries and use the same face for clipping and drawing.
    public Cell VineFace(Cell p){
        if(!JungleGrowth || !VariedForest || !ForestEdges || CrystalZone || Flat ||
            Edited(p) || Block(p)!=JungleTrunk)return default;
        return (int)(Profile.Hash(p.X,0,p.Z,5482)*4) switch{
            0=>new(1,0,0),1=>new(-1,0,0),2=>new(0,0,1),_=>new(0,0,-1)
        };
    }
    public bool VineAt(Contact hit)=>hit.Kind==JungleTrunk && hit.Before!=hit.Target &&
        hit.Target+VineFace(hit.Target)==hit.Before;
}

public static class Forest
{
    static readonly BlockDesign upright=new([new(new(.5f),new(.5f,1,.5f),System.Numerics.Quaternion.Identity,0,0)]);
    static readonly BlockDesign alongX=new([new(new(.5f,.25f,.5f),new(1,.5f,.5f),System.Numerics.Quaternion.Identity,0,0)]);
    static readonly BlockDesign alongZ=new([new(new(.5f,.25f,.5f),new(.5f,.5f,1),System.Numerics.Quaternion.Identity,0,0)]);
    // Matching offsets in the appended trunk and crown ranges. Dead trees have no leaves.
    static readonly string[] woods=["oak","birch","cedar","aspen","pine","ironwood","rubber-tree",
        "cherry-blossom","jungle","spring-myrtle","ironbark","desert-dead-tree"];
    public static bool Trunk(Tile t)=>t is >=OakTrunk and <=DeadTrunk;
    public static bool Crown(Tile t)=>t is >=OakCrown and <=IronbarkCrown;
    public static bool Seedling(Tile t)=>t is Sapling or BirchSapling or >=CedarSapling and <=StarSapling;
    public static string Material(Tile t)=>t switch{
        StarSapling=>"starwood",Sapling=>"oak",BirchSapling=>"birch",
        >=CedarSapling and <=IronbarkSapling=>woods[2+(int)t-(int)CedarSapling],
        _=>woods[(int)t-(int)(Trunk(t)?OakTrunk:OakCrown)]
    };
    internal static Tile Stem(Tile t)=>t switch{
        Sapling=>OakTrunk,BirchSapling=>BirchTrunk,StarSapling=>Starwood,
        _=>(Tile)((int)CedarTrunk+(int)t-(int)CedarSapling)
    };
    internal static Tile LeavesFor(Tile trunk)=>trunk==Starwood?StarLeaves:(Tile)((int)OakCrown+(int)trunk-(int)OakTrunk);
    public static Tile Timber(string id)=>id switch{
        "oak"=>Log,"birch"=>Birch,"starwood"=>Starwood,
        _=>Array.IndexOf(woods,id) is >=0 and var i?(Tile)((int)OakTrunk+i):throw new ArgumentException("Unknown timber")
    };
    public static readonly Tile[] Logs=[Log,Birch,Starwood,..woods.Skip(2).Select(Timber)];
    internal static IEnumerable<KeyValuePair<Tile,ExplorerState.Part[]>> Drops(){
        foreach(var t in Enum.GetValues<Tile>().Where(Trunk))
            yield return new(t,[new(Timber(Material(t))),new(Bark,1,1,.2)]);
        foreach(var t in Enum.GetValues<Tile>().Where(t=>t is >=CedarSapling and <=StarSapling))
            yield return new(t,[new(t)]);
        foreach(var t in Enum.GetValues<Tile>().Where(Crown)){
            ExplorerState.Part[] parts=t switch{
                OakCrown=>[new(Stick,1,2),new(Litter,1,2),new(Apple,1,1,.03),new(Sapling,1,1,.12)],
                BirchCrown=>[new(Stick,1,2),new(Litter,1,2),new(BirchSapling,1,1,.12)],
                _=>[new(Stick,1,2),new(Litter,1,2),new((Tile)((int)CedarSapling+(int)t-(int)CedarCrown),1,1,.12)]
            };
            yield return new(t,parts);
        }
    }

    // Vary the vegetation across a climate boundary without moving the river,
    // changing the wildlife habitat or using a chunk-local random sequence.
    public readonly record struct Stand(TerrainKind Kind,bool Tropical,double ExtraTrees,double Understory);
    public static Stand Fringe(RiverProfile profile,int x,int z,double heat,double moisture){
        static double Fade(double t){
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        double wet=Fade((moisture-.13)/.30),warm=Fade((heat-.01)/.26);
        double cool=Fade((.02-heat)/.24);
        if(profile.DistrictAt(x,z)){
            // Small connected fingers of woodland at a boundary. Keep interiors
            // stable and let dry pockets interrupt the densest tropical stands.
            double bank=profile.GroveNoise(x/23d,z/23d,5461);
            double canopy=profile.GroveNoise(x/34d,z/34d,5464);
            double damp=Fade((moisture-.11+.12*bank)/.34);
            double wood=Fade((.04-heat+.09*canopy)/.27);
            var habitat=damp>.5?TerrainKind.Wetland:wood>.5?TerrainKind.Woodland:TerrainKind.Meadow;
            double density=Fade(.55+canopy+.25*bank);
            return new(habitat,heat>.14-.08*bank,
                (damp*(.01+.028*warm)+(1-damp)*wood*.011)*(.12+1.04*density),
                damp*(.035+.12*(1-density)));
        }
        bool marsh=profile.Hash(x,0,z,5461)<wet;
        bool woods=!marsh && profile.Hash(x,0,z,5462)<cool;
        var kind=marsh?TerrainKind.Wetland:woods?TerrainKind.Woodland:TerrainKind.Meadow;
        double shade=wet*(.009+.025*warm)+(1-wet)*cool*.009;
        if(shade==0)return new(kind,false,0,0);
        double patch=Fade(.55+profile.GroveNoise(x/19d,z/19d,5464));
        return new(kind,marsh && profile.Hash(x,0,z,5463)<warm,
            shade*(.28+.84*patch),wet*(.035+.12*(1-patch)));
    }

    // Compare world-coordinate priorities, including roots beyond the tree halo.
    // No load-order dependence or regularly spaced planting rows.
    internal static bool Isolated(RiverProfile p,int x,int z,int salt){
        double rank=p.Hash(x,0,z,salt);
        int gap=salt==5472?5:7;
        for(int a=-gap;a<=gap;a++)for(int b=-gap;b<=gap;b++){
            if(a*a+b*b==0 || a*a+b*b>gap*gap)continue;
            double other=p.Hash(x+a,0,z+b,salt);
            if(other<rank || other==rank && (a<0 || a==0 && b<0))return false;
        }
        return true;
    }
    internal static bool Spaced(RiverProfile profile,int x,int z,int salt,int y){
        double rank=profile.Hash(x,y,z,salt);
        for(int dz=-2;dz<=2;dz++)
        for(int dx=-2;dx<=2;dx++){
            int d=dx*dx+dz*dz;
            if(d is 0 or >4)continue;
            double other=profile.Hash(x+dx,y,z+dz,salt);
            if(other<rank || other==rank && (dz<0 || dz==0 && dx<0))return false;
        }
        return true;
    }

    // Climate sets the species pool. A shared stand crosses chunk borders,
    // with smaller pockets of companion trees along its edges.
    internal static Tile StandTree(RiverProfile profile,int x,int z,TerrainKind terrain,double heat,bool? tropical=null){
        double n=profile.GroveNoise(x/49d,z/49d,5401)+.23*profile.GroveNoise(x/13d,z/13d,5402)
            +.10*(profile.Hash(x,0,z,9151)-.5);
        return terrain switch{
            TerrainKind.Desert=>DeadTrunk,TerrainKind.Snow=>PineTrunk,
            TerrainKind.Woodland=>n<-.33?PineTrunk:n<-.04?CedarTrunk:n<.36?BirchTrunk:AspenTrunk,
            TerrainKind.Wetland when tropical??(heat>.14)=>n<-.22?RubberTrunk:n<.39?JungleTrunk:IronwoodTrunk,
            TerrainKind.Wetland=>n<-.08?MyrtleTrunk:n<.32?AspenTrunk:IronwoodTrunk,
            _ when heat>.25=>IronbarkTrunk,
            _=>n<-.54?CherryTrunk:OakTrunk
        };
    }

    internal static Tile Species(RiverProfile profile,int x,int z,TerrainKind terrain,double heat,bool? tropical=null){
        // Large stands share a species, with a few individual trees mixed in.
        double n=profile.GroveNoise(x*.032,z*.032,5401)+.44*(profile.Hash(x,0,z,9151)-.5);
        return terrain switch{
            TerrainKind.Desert=>DeadTrunk,TerrainKind.Snow=>PineTrunk,
            TerrainKind.Woodland=>n<-.33?PineTrunk:n<-.04?CedarTrunk:n<.36?BirchTrunk:AspenTrunk,
            TerrainKind.Wetland when tropical??(heat>.14)=>n<-.2?RubberTrunk:n<.3?JungleTrunk:IronwoodTrunk,
            TerrainKind.Wetland=>n<-.1?MyrtleTrunk:n<.25?AspenTrunk:IronwoodTrunk,
            _ when heat>.25=>n<.2?IronbarkTrunk:RubberTrunk,
            _=>n<-.47?CherryTrunk:n>.54?MyrtleTrunk:OakTrunk
        };
    }

    internal static int Height(Tile trunk,int height)=>height+(trunk switch{
        JungleTrunk=>3,PineTrunk=>2,AspenTrunk or CedarTrunk=>1,DeadTrunk or CherryTrunk=>-1,_=>0});

    // Each region evaluates the same two-cell halo. Never read another region
    // while generating a crown, and never replace solid ground with a branch.
    internal static void Grow(Valley.ChunkData data,RiverProfile profile,Cell origin,Cell root,Tile trunk,int height,bool forestEdges){
        int h=Height(trunk,height);
        if(root.Y+h+2<origin.Y || root.Y>=origin.Y+15)return;
        var owner=(root+new Cell(0,1,0)).Region;
        bool local=owner==origin.Region;
        BlockDesign? timber=profile.Eroded && trunk is BurntLog or DeadTrunk?upright:null;
        void Put(int dx,int y,int dz,Tile tile){
            int x=root.X+dx,z=root.Z+dz,t=root.Y+y;
            if((uint)(x-origin.X)>=16 || (uint)(z-origin.Z)>=16 || (uint)(t-origin.Y)>=16){
                if(local && Valley.Inside(new(x,t,z)))data.Extend(new(x,t,z));
                return;
            }
            int index=Valley.ChunkData.Index(x,t,z);
            var old=data[index];
            if(old!=Air && !(tile==trunk && Crown(old)) && !(forestEdges && old==Lightvine && tile!=Lightvine))return;
            data.Put(x,t,z,tile);
            if(timber!=null)data.AddTimber(index,timber);
            if(!local)data.AssignTree(index,owner);
        }
        Shape(profile,root,trunk,h,Put,axis=>{if(timber!=null)timber=axis==1?alongX:alongZ;});
        if(!forestEdges || trunk!=JungleTrunk)return;
        // The inner ring always has a leaf at h-2. Keep each strand inside
        // the same generation halo as its crown, even along a region seam.
        for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++){
            if(dx==0 && dz==0)continue;
            double strand=profile.Hash(root.X,dx+3*dz,root.Z,5481);
            if(strand>=.27)continue;
            int length=1+(int)(strand*14);
            for(int i=0;i<length;i++)Put(dx,h-3-i,dz,Lightvine);
        }
    }
    internal static void Shape(RiverProfile profile,Cell root,Tile trunk,int h,Action<int,int,int,Tile> Put,Action<int>? fallen=null){
        if(profile.Fields && trunk is BurntLog or DeadTrunk){
            // Fallen timber needs three supported cells. Stay in the tree halo.
            if(profile.Hash(root.X,root.Y,root.Z,6271)<.32){
                int dx=profile.Hash(root.X,0,root.Z,6282)<.5?1:0,dz=1-dx;
                if(profile.Surface(root.X-dx,root.Z-dz)==root.Y && profile.Surface(root.X+dx,root.Z+dz)==root.Y){
                    fallen?.Invoke(dx);
                    for(int i=-1;i<=1;i++)Put(i*dx,1,i*dz,trunk);
                    return;
                }
            }
            int tall=2+(int)(profile.Hash(root.X,0,root.Z,6284)*3);
            for(int i=1;i<=tall;i++)Put(0,i,0,trunk);
            return;
        }
        bool pine=trunk==PineTrunk,cedar=trunk==CedarTrunk,slim=trunk is AspenTrunk or BirchTrunk;
        for(int i=1;i<=h;i++)Put(0,i,0,trunk);
        int sign=profile.Hash(root.X,h,root.Z,551)<.5?-1:1;
        if(trunk==DeadTrunk){
            Put(sign,h-1,0,trunk);Put(sign,h,0,trunk);Put(0,h-2,-sign,trunk);return;
        }
        if(trunk is JungleTrunk or IronwoodTrunk or CherryTrunk){
            Put(sign,h-1,0,trunk);Put(0,h,-sign,trunk);
        }
        Tile leaf=LeavesFor(trunk);
        int bottom=pine?-4:cedar?-3:trunk==CherryTrunk?-1:-2;
        for(int y=bottom;y<=(pine || slim?2:1);y++){
            int radius=pine?y switch{-4 or -2=>5,-3 or -1 or 0=>2,1=>1,_=>0}:
                cedar?y switch{-3 or -1=>5,-2 or 0=>2,_=>1}:
                slim?y switch{-2 or 1=>1,2=>0,_=>2}:
                trunk==CherryTrunk?y==1?2:6:y==1?1:y==0?4:6;
            for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++){
                int r=x*x+z*z;
                if(r>radius || r>=4 && profile.Hash(root.X+x,root.Y+h+y,root.Z+z,233)<.16)continue;
                Put(x,h+y,z,leaf);
            }
        }
    }
}
