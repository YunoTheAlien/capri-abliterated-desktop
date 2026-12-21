using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // The first ocean feeds the river that threads the underground forest.
    // Coordinates are in world space. Every vertical region can reconstruct
    // its part of the well without opening the surface or the caverns.
    public const int WellZ=-104;
    const int Sea=RiverProfile.Sea;
    static double WellDistance(int x,int z){
        double b=(double)z-WellZ;
        return Math.Sqrt((double)x*x+b*b);
    }

    int OceanBed(int x,int z,int dry){
        double d=WellDistance(x,z);
        if(d>96)return dry;
        double shore=d+11*Profile.GroveNoise(x/49d,z/49d,42);
        if(shore>=85)return dry;
        double basin=Sea-6+2*Profile.Glow(x,z);
        return Math.Min(dry,(int)Math.Round(basin+(dry-basin)*Math.Clamp((shore-57)/28,0,1)));
    }
    // Sparse fins break the lip into separate falls. A pool catches them
    // below. Never ask the water simulation to walk five hundred cells.
    (double Lip,int Peak) Rim(int x,int z){
        double d=WellDistance(x,z);
        double lip=d-16-2.6*Profile.GroveNoise(x*.082,z*.082,32)-1.1*Profile.Glow(x,z);
        double tooth=Profile.GroveNoise(x*.117,z*.117,117);
        int peak=(int)Math.Floor(Sea+11*tooth-1.8*Math.Abs(lip-1)-1.3);
        return (lip,peak);
    }
    public bool ByFalls(int x,int z)=>Rim(x,z).Lip is >=-1.4 and <=2.5;
    void OceanWell(ChunkData data,int x0,int y0,int z0){
        const int reach=31;
        if(y0+15<LandingPool+1 || y0>Sea+12 || x0>reach || x0+15< -reach ||
            z0>WellZ+reach || z0+15<WellZ-reach)return;
        for(int z=z0;z<z0+16;z++)for(int x=x0;x<x0+16;x++){
            double d=WellDistance(x,z);
            if(d>reach)continue;
            var (lip,peak)=Rim(x,z);
            bool falls=d<=19 && lip>=0 && lip<1.4 && peak<Sea;
            for(int y=Math.Max(y0,LandingPool+1);y<=Math.Min(y0+15,Sea+11);y++){
                if(y>Sea){
                    if(y<=peak && lip>=0)data.Put(x,y,z,GrottoStone);
                    continue;
                }
                if(falls){data.Put(x,y,z,Water);continue;}
                if(y>Sea-6 && lip>=0){
                    data.Put(x,y,z,peak>=y?GrottoStone:Water);
                    continue;
                }
                // Let the walls bulge and narrow. The lip, centre and the
                // mouth at the bottom stay connected even at a region seam.
                double extra=Math.Clamp((Sea-y-5)/14d,0,1);
                if(lip>14*extra+3)continue;
                double width=extra*(6+4.1*Profile.GroveNoise((x+z)*.056,y*.036,275)
                    +2.7*Profile.GroveNoise(x*.17+z*.026,y*.093,76));
                double edge=lip-width;
                if(lip>=0 && peak>=Sea && y>=Sea-14 && lip>=(Sea-y)*.12-.6)
                    data.Put(x,y,z,GrottoStone);
                else if(lip<0 || edge<0)data.Put(x,y,z,Air);
                else if(edge<=2 && y>GroveRoof && (y<Sea-8 || y<=peak))
                    data.Put(x,y,z,GrottoStone);
            }
        }
    }
    public bool AtGroves(int y)=>y<=GroveRoof+3;
    public (int Bed,int Roof) GroveColumn(int x,int z)=>GroveSpring(x,z) is {Mineral:true} s?
        (s.Bed,s.Roof):Chamber(x,z);

    public Vector3? WellLanding(ExplorerState other){
        // A naturally dry outcrop. Check actual blocks, including edits.
        for(int k=0;k<4;k++)
        for(int a=-18;a<=18;a++)for(int b=12;b<=24;b++){
            int x=k switch{0=>a,1=>b,2=>-a,_=>-b};
            int z=WellZ+(k switch{0=>b,1=>-a,2=>-b,_=>a});
            int y=Rim(x,z).Peak;
            var feet=new Cell(x,y+1,z);var head=feet+new Cell(0,1,0);
            if(y<Sea+2 || Block(x,y,z)!=GrottoStone || Block(feet)!=Air || Block(head)!=Air ||
                other.Touches(feet) || other.Touches(head) || Animals.Occupied(feet) || Animals.Occupied(head))continue;
            return new Vector3(x+.5f,y+1,z+.5f);
        }
        return null;
    }
}

public sealed partial class ExplorerState
{
    public bool VisitWell(Valley land,ExplorerState other){
        if(!land.CrystalZone || land.WellLanding(other) is not Vector3 at)return false;
        Feet=at;vertical=0;
        Yaw=MathF.Atan2(.5f-at.X,at.Z-Valley.WellZ-.5f);Pitch=-.67f;
        return true;
    }
}
