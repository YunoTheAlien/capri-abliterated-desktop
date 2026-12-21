using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // The fluid remains Water for swimming, breath, fauna and meshing.
    // An explicit water edit at the root records a harvested patch in the
    // ordinary sparse edit stream, including across region eviction.
    public Tile BedPlant(Cell p){
        if(Block(p)!=Water || changes.TryGetValue(p.Region,out var edits) && edits.ContainsKey(p))return Air;
        var (x,y,z)=p;
        if(y<=GroveRoof && GroveSpring(x,z).Mineral)return Air;
        if(CrystalZone && y<LandingPool && y>GroveLake && DescentShelf(x,z).Mineral)return Air;
        var floor=Block(x,y-1,z);
        if(floor is not (Sand or ClayBank or Gravel or Stone or Dirt or GrottoStone or GlowSoil))return Air;
        bool glow=floor is GlowSoil or GrottoStone || y<=GroveRoof || CrystalZone && Profile.Glow(x,z)>-.12;
        double patch=Profile.GroveNoise(x*.116,z*.116,82541);
        if(patch<-.12 || Profile.Hash(x,y,z,82542)>(glow?.23:.13)+.24*patch)return Air;
        // Probe only the minimum cover, never scan the column to sea level.
        int depth=glow?2:4;
        for(int i=1;i<depth;i++)if(Block(x,y+i,z)!=Water)return Air;
        return Profile.Hash(x,y,z,82543)<.55?GlowingSeaCucumber:GlowReed;
    }
}
