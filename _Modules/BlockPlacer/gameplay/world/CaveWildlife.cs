using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Gameplay;

public enum CaveHabitat { Rock, Forest, Crystal, Dark, Volcanic }

public sealed partial class Valley
{
    // Use the terrain's source fields, not player-placed lights. A torch
    // should not reroll a family, and a dry ledge is not a lava tile.
    public CaveHabitat CaveSite(int x,int z,bool slope,out int bed){
        var shelf=DescentShelf(x,z);
        if(shelf.Roof!=0 && (slope || AtGroves(shelf.Bed))){
            bed=shelf.Bed;
            return shelf.Wet || shelf.Soil==GrottoStone?CaveHabitat.Rock:
                shelf.Soil==Grass?CaveHabitat.Forest:CaveHabitat.Crystal;
        }
        bed=0;
        if(slope)return CaveHabitat.Rock;
        if(GroveSpring(x,z) is {Mineral:true} spring){
            bed=spring.Bed;
            return CaveHabitat.Rock;
        }
        var (floor,roof)=Chamber(x,z,out double heat,out var region);
        bed=floor;
        if(roof==0 || floor<GroveLake || roof-floor<4)return CaveHabitat.Rock;
        return CaveLight(x,z,region.Surface,heat);
    }
}

public sealed partial class Wildlife
{
    enum Band { Surface, Slope, Cavern, Rock }
    Band surveyed;
    static Band BandAt(Valley land,Cell at){
        if(at.Y>=0)return Band.Surface;
        if(at.Y>=Valley.GroveLake-16 && land.AtGroves(at.Y))return Band.Cavern;
        if(land.CrystalZone && at.Y>=Valley.GroveRoof && at.Y<=Valley.LandingPool+36 &&
           Valley.WellZ-at.Z is >=-32 and <=Valley.DescentLength && Math.Abs((long)at.X)<96)return Band.Slope;
        return at.Y>=-8?Band.Surface:Band.Rock;
    }

    // The base kinds of the lava pool, in pick order (spawn table region cave_lava).
    public static Species[] lavaFamilies=>Creatures.Kinds("cave_lava");
    // Check only a wild cavern animal crossing a column boundary. Darkness
    // is a shared corridor. A captured companion can follow through any zone.
    static bool CanRoam(Valley land,Animal a,Cell from,Cell to){
        if(a.Owner>=0 || a.Mode!=Behaviour.Wild || !land.AtGroves((int)a.Home.Y) ||
           from.X==to.X && from.Z==to.Z)return true;
        var shelf=land.DescentShelf(to.X,to.Z);
        if(shelf.Roof!=0 && land.AtGroves(shelf.Bed))return a.Mutated;
        var zone=land.CaveLight(to.X,to.Z);
        return zone==CaveHabitat.Dark || a.Mutated==(zone==CaveHabitat.Crystal);
    }

    static bool CaveFooting(Valley land,int x,int y,int z,Breed form,bool slope,CaveHabitat site,bool bank){
        int r=(int)MathF.Floor(form.Radius+.5f);
        for(int u=x-r;u<=x+r;u++)for(int v=z-r;v<=z+r;v++){
            var below=land.Block(u,y,v);
            if(u!=x || v!=z){
                if(bank && below==Water && land.CaveLight(u,v)!=CaveHabitat.Volcanic && !land.GroveSpring(u,v).Mineral)continue;
                if(land.CaveSite(u,v,slope,out _)!=site)return false;
            }
            if(below is not (Grass or GlowSoil or GrottoStone or ClayBank))return false;
        }
        return true;
    }

    // Keep the centre on land, with space to paddle into open water.
    static bool LakeAccess(Valley land,int x,int z,Breed form,int start,out float heading){
        heading=0;
        for(int i=0;i<4;i++){
            var (dx,dz)=cardinal[(start+i)%4];
            int u=x+dx,v=z+dz;
            if(land.GroveColumn(u,v).Bed>=Valley.GroveLake || land.GroveSpring(u,v).Mineral ||
               land.CaveLight(u,v)==CaveHabitat.Volcanic || land.Block(u,Valley.GroveLake,v)!=Water)continue;
            var water=new Vector3(u+.5f,Valley.GroveLake+1,v+.5f);
            if(!Fits(land,water,form))continue;
            heading=MathF.Atan2(dx,dz);
            return true;
        }
        return false;
    }

    // A cave site's light for spawn rules, 0 to 15: lit forest 10, crystal glow 7, lava 12, the dark 0.
    static int CaveGlow(CaveHabitat site)=>site switch{CaveHabitat.Forest=>10,CaveHabitat.Crystal=>7,CaveHabitat.Volcanic=>12,_=>0};
    public static Species WeightedPick(Species[] pool,double roll){
        int total=pool.Sum(RarityWeight),mark=(int)(roll*total);
        foreach(var kind in pool){mark-=RarityWeight(kind);if(mark<0)return kind;}
        return pool[^1];
    }
    List<Animal> CaveFamily(Valley land,int cx,int cz,bool slope){
        List<Animal> family=[];
        int salt=slope?281071:386951;
        double Roll(int key)=>land.Profile.Hash(cx,key,cz,salt);
        // One prospective home per 32 by 32 patch. Decide by seed before
        // testing terrain, so an empty or captured home never pulls in a
        // replacement when the player approaches from a different side.
        double rank=Roll(1);
        bool bank=!slope && rank>.34;
        if(slope && rank>.46)return family;
        int west=cx&~1,north=cz&~1;
        for(int v=north;v<=north+1;v++)for(int u=west;u<=west+1;u++){
            double other=land.Profile.Hash(u,1,v,salt);
            if(other<rank || other==rank && (v<cz || v==cz && u<cx))return family;
        }
        // The surface's 56 coordinate bits plus five slot bits stop at 2^61.
        // Leave the high end of the positive range for births and town tames.
        long idBase=(slope?1L<<61:1L<<62) | (((long)cx&0xfffffff)<<32) | (((long)cz&0xfffffff)<<4);
        int target=1;
        CaveHabitat patch=CaveHabitat.Rock;
        Species kind=default;
        Creatures.Pick? pick=null;
        bool variant=false;
        for(int n=0;n<target;n++){
            // A narrow shore can cross just a few cells of the usable 12x12
            // square. Walk a seeded permutation so no probe is wasted.
            int offset=bank?(int)(Roll(43+n)*144):0;
            for(int i=0;i<(bank?144:24);i++){
                int x,z;
                if(bank){
                    int slot=(offset+53*i)%144;
                    x=cx*16+((cx&1)==0?4:0)+slot%12;
                    z=cz*16+((cz&1)==0?4:0)+slot/12;
                    if(n!=0 && Vector3.DistanceSquared(family[0].Home,new(x+.5f,Valley.GroveLake+1,z+.5f))>25)continue;
                }else{
                    int k=120*n+i*2;
                    x=n==0?cx*16+(int)(Roll(20+k)*16):(int)MathF.Floor(family[0].Feet.X)+(int)(Roll(20+k)*9)-4;
                    z=n==0?cz*16+(int)(Roll(21+k)*16):(int)MathF.Floor(family[0].Feet.Z)+(int)(Roll(21+k)*9)-4;
                }
                if((x>>4)!=cx || (z>>4)!=cz)continue;
                // Four clear blocks on both sides of every patch boundary.
                if((x&31) is <4 or >27 || (z&31) is <4 or >27)continue;
                if(land.CrystalZone && Valley.WellZ-z is >=0 and <=Valley.DescentLength){
                    var row=land.DescentAt(Valley.WellZ-z);
                    if((slope || land.AtGroves(row.Floor)) && row.Path(x))continue;
                }
                var site=land.CaveSite(x,z,slope,out int y);
                if(site==CaveHabitat.Rock || n>0 && site!=patch)continue;
                if(land.AtGroves(y+1)==slope)continue;
                // Only use the previously empty patches. Never reroll an
                // existing cavern ID when a family is removed or a lake drains.
                if(bank && (y!=Valley.GroveLake || site is not (CaveHabitat.Crystal or CaveHabitat.Dark)))continue;
                if(n==0){
                    patch=site;
                    variant=bank || site==CaveHabitat.Crystal || site==CaveHabitat.Dark && Roll(2)<.5;
                    var region=bank?"cave_lake":site==CaveHabitat.Forest?"cave_forest":variant?"cave_crystal":"cave_lava";
                    // Owner (row 119): rarer kinds turn up less often underground too, by the same tier weights.
                    pick=Creatures.Choose(region,bank?Roll(569):Roll(3),NightNow(land),CaveGlow(site));
                    if(pick==null)return family;
                    kind=pick.Creature.Look;
                }
                var form=FormOf(kind,variant,pick!.Saved);
                var pos=new Vector3(x+.5f,y+1,z+.5f);
                float heading=(float)Roll(8+n)*MathF.Tau;
                if(bank && !LakeAccess(land,x,z,form,(int)(Roll(8+n)*4),out heading))continue;
                if(!CaveFooting(land,x,y,z,form,slope,site,bank) || !Fits(land,pos,form) ||
                   family.Any(a=>Math.Abs(a.Feet.Y-pos.Y)>1 || Vector3.DistanceSquared(a.Feet,pos)<9))continue;
                if(n==0){
                    int size=pick.Spawn.Low+(int)(Roll(4)*(pick.Spawn.High-pick.Spawn.Low+1));
                    target=form.Mass>=5?1:Math.Min(2,size);
                }
                family.Add(new(){Id=idBase+n+1,Kind=kind,Creature=pick.Saved,Feet=pos,Home=pos,Mutated=variant,NativeCrystal=variant,
                    Health=form.Health,Name=form.Name,Palette=CoatFor(land,cx,40+n,cz),
                    Heading=heading,Moving=bank?2.3f:0,Decision=bank?3+(float)Roll(12+n):(float)Roll(12+n)*3});
                break;
            }
        }
        family.RemoveAll(a=>removed.Contains(a.Id));
        return family;
    }
}
