using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum PoolColour { Natural, Amber, Turquoise, Purple }

public sealed partial class Valley
{
    // One world, two ecology layers. Never ask for a loaded surface chunk:
    // an underground region must give the same answer when generated first.
    public TerrainBiome BiomeAt(int x,int y,int z){
        var region=RegionAt(x,z);
        if(y<=GroveRoof)return Understory(x,z,region.Surface,Thermal(x,z,region)).Biome;
        return region.Surface;
    }

    // Keep the original Basin gallery and well. Elsewhere, let glow spill
    // past the edges of a grove and fade back into the host terrain.
    double Gallery(int x,int z)=>CrystalZone?Math.Clamp((104-Math.Min(
        Math.Sqrt((double)x*x+(double)z*z),WellDistance(x,z)+12))/24,0,1):0;

    readonly record struct UnderstorySite(TerrainBiome Biome,double Light){
        public TerrainKind Kind=>Biome.Kind;
        public Tile Ground=>Kind switch{
            TerrainKind.Desert or TerrainKind.Snow=>GrottoStone,
            TerrainKind.Wetland when Light<.33=>ClayBank,
            TerrainKind.Woodland=>GlowSoil,
            _=>Light>.22?GlowSoil:GrottoStone
        };
    }

    // Broad volcanic districts cut across the host climates. The river
    // and the Basin's arrival gallery stay cool on every seed.
    double Thermal(int x,int z,TerrainRegion region){
        double bend=Profile.GroveNoise(x/102d,z/102d,8711);
        double field=Profile.GroveNoise((x+21*bend)/236,(z-25*bend)/236,8712);
        double away=Math.Clamp((Math.Abs(x-RiverAxis(z))-12)/34,0,1);
        return Math.Clamp(.46+.95*field+.16*bend+.94*region.Vent+.13*region.Uplift,0,1)*away*(1-Gallery(x,z));
    }

    // Give the two liquids a dry divide, even across a region boundary.
    const double CoolEdge=.46,HotEdge=.64;
    public bool Volcanic(int x,int z)=>Thermal(x,z,RegionAt(x,z))>=HotEdge;
    public CaveHabitat CaveLight(int x,int z){
        var region=RegionAt(x,z);
        return CaveLight(x,z,region.Surface,Thermal(x,z,region));
    }
    CaveHabitat CaveLight(int x,int z,TerrainBiome surface,double heat){
        if(heat>=HotEdge)return CaveHabitat.Volcanic;
        return Understory(x,z,surface,heat).Light>=.45?CaveHabitat.Crystal:CaveHabitat.Dark;
    }
    public (bool Hot,TerrainKind Kind) CaveRock(int x,int z){
        var region=RegionAt(x,z);
        double heat=Thermal(x,z,region);
        return heat>=HotEdge?(true,region.Surface.Kind):(false,Understory(x,z,region.Surface,heat).Kind);
    }
    public Tile GrovePool(int x,int z,int bed)=>GroveSpring(x,z) is {Mineral:true} s?
        s.Wet?Water:Air:bed>=GroveLake?Air:Volcanic(x,z)?Lava:Water;
    public PoolColour WaterColour(int x,int z){
        if(GroveSpring(x,z).Wet)return PoolColour.Turquoise;
        if(Gallery(x,z)>0)return PoolColour.Natural;
        double tint=Profile.GroveNoise(x/390d,z/390d,8314);
        if(tint is >=-.14 and <=.16 && Profile.GroveNoise(x/153d,z/153d,8320)>.28)return PoolColour.Purple;
        return tint>.16?PoolColour.Amber:tint<-.14?PoolColour.Turquoise:PoolColour.Natural;
    }

    UnderstorySite Understory(int x,int z,TerrainBiome host,double heat){
        double warp=Profile.GroveNoise(x/74d,z/74d,3094);
        double field=Profile.GroveNoise((x+13*warp)/108,(z-18*warp)/108,3095);
        double fringe=Profile.Glow(x+517,z-133);
        double light=Math.Max(Gallery(x,z),Math.Clamp(.42+.88*field+.24*fringe,0,1));
        if(heat>CoolEdge)light*=Math.Clamp((HotEdge-heat)/(HotEdge-CoolEdge),0,1);
        else if(heat<.25)light=Math.Max(light,.53-heat);
        if(light>=.84)return new(new(TerrainKind.Grove,true),light);
        return new(host with{Underworld=true},light);
    }

    static Tile GroundCover(UnderstorySite site,double r,double patch){
        if(site.Kind!=TerrainKind.Grove){
            // The same light field feeds the floor, crowns and hanging roots.
            // Leave room for wildlife in the dim stretches between colonies.
            if(r>.012+.24*site.Light)return Air;
            return site.Kind switch{
                TerrainKind.Desert=>patch<-.15?PrismCluster:StarQuartz,
                TerrainKind.Snow=>patch>.16?Starcap:PrismCluster,
                TerrainKind.Wetland=>patch>0?GlowReed:Bellcap,
                TerrainKind.Woodland=>patch<-.18?Starcap:GlowFern,
                _=>patch<-.35?StarQuartz:GlowFern
            };
        }
        Tile plant=r switch{
            <.018=>Starcap,<.029=>StarQuartz,<.038=>Bellcap,<.052=>GlowReed,
            <.055=>StarAppleBush,<.058=>StarBerryBush,<.061=>StarCarrots,<.064=>StarPotatoes,_=>Air
        };
        if(plant==Air && patch>.15 && r<.34)plant=GlowFern;
        if(patch<-.27 && r<.21)plant=PrismCluster;
        if(patch>.38 && r<.12)plant=Starcap;
        return plant;
    }
}
