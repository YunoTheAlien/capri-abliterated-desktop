using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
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
        bool marsh=profile.Hash(x,0,z,5461)<wet;
        bool woods=!marsh && profile.Hash(x,0,z,5462)<cool;
        var kind=marsh?TerrainKind.Wetland:woods?TerrainKind.Woodland:TerrainKind.Meadow;
        double shade=wet*(.009+.025*warm)+(1-wet)*cool*.009;
        if(shade==0)return new(kind,false,0,0);
        double patch=Fade(.55+profile.GroveNoise(x/19d,z/19d,5464));
        return new(kind,marsh && profile.Hash(x,0,z,5463)<warm,
            shade*(.28+.84*patch),wet*(.035+.12*(1-patch)));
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

    // Each region evaluates the same two-cell halo. Never read another region
    // while generating a crown, and never replace solid ground with a branch.
    internal static void Grow(Valley.ChunkData data,RiverProfile profile,Cell origin,Cell root,Tile trunk,int height,bool forestEdges){
        int h=height+(trunk switch{JungleTrunk=>3,PineTrunk=>2,AspenTrunk or CedarTrunk=>1,DeadTrunk or CherryTrunk=>-1,_=>0});
        if(root.Y+h+2<origin.Y || root.Y>=origin.Y+15)return;
        var owner=(root+new Cell(0,1,0)).Region;
        bool local=owner==origin.Region;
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
            if(!local)data.AssignTree(index,owner);
        }
        Shape(profile,root,trunk,h,Put);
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
    internal static void Shape(RiverProfile profile,Cell root,Tile trunk,int h,Action<int,int,int,Tile> Put){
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
