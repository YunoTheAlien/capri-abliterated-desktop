namespace BlockPlacer.Gameplay;

// Shared horizontal geography. These are the range, ridge and volcanic
// centre fields from surface-relief 3104, not a second map for the caves.
public readonly record struct TerrainRegion(TerrainBiome Surface,bool Ocean,double Uplift,double Vent);

public sealed partial class Valley
{
    public TerrainRegion RegionAt(int x,int z){
        int top=Profile.Surface(x,z);
        if(CrystalZone)top=OceanBed(x,z,top);
        var host=Profile.SurfaceBiome(x,z,top,Profile.Heat(x,z));
        var section=Profile.Section(z);
        double bank=Math.Abs(x-section.Centre)-section.Width;
        double rise=Profile.Uplift(x,z,Math.Clamp((bank-40)/80,0,1));
        // Don't mistake the surface river for open sea.
        bool ocean=top<RiverProfile.Sea && bank>0;
        return new(host,ocean,rise,Profile.VentAt(x,z).Strength);
    }
}

public sealed partial class RiverProfile
{
    internal double Uplift(int x,int z,double away){
        double belt=Math.Clamp(GroveNoise(x/1300d,z/1300d,6101)/.45,0,1);
        double ridge=1-Math.Abs(GroveNoise(x/420d,z/420d,6102));
        return away*belt*belt*(3-2*belt)*ridge*ridge;
    }
    internal readonly record struct Vent(double Strength,double Distance,double Radius,double Height);
    // Leave room for forest, settlements and other landmarks. Even the two
    // closest adjacent cells leave 4000 blocks between their crater centres.
    public int VentStep=>Fields?8192:relief && RegionalTerrain?1600:900;
    (long X,long Z)? Candidate(int i,int j){
        int step=VentStep;
        if(Fields){
            // One site per cell prevents empty runs. Orthogonal neighbours
            // differ by at most 12383 and 4191, under 15000 even on a diagonal offset.
            long Offset(int n,int salt){
                uint h=unchecked((uint)(i*73856093^j*83492791^seed^salt));
                h=unchecked((h^(h>>16))*0x7feb352du);
                h=unchecked((h^(h>>15))*0x846ca68bu);
                return (long)n*step+2000+(h^(h>>16))%(step-4000);
            }
            return (Offset(i,13461),Offset(j,75610));
        }
        if(Hash(i,10,j,6111)>.35)return null;
        double margin=relief && RegionalTerrain?.27:0;
        long a=(long)i*step+(int)(step*(margin+(1-2*margin)*Hash(i,10,j,6112)));
        long b=(long)j*step+(int)(step*(margin+(1-2*margin)*Hash(i,10,j,6113)));
        return (a,b);
    }
    bool OnBank(long x,long z){
        var section=Section((int)z);
        return Math.Abs(x-section.Centre)-section.Width<120;
    }
    public (int X,int Z)? Crater(int i,int j){
        if(Candidate(i,j) is not {} c || Math.Abs(c.X)>=Valley.Limit || Math.Abs(c.Z)>=Valley.Limit ||
           OnBank(c.X,c.Z))return null;
        return ((int)c.X,(int)c.Z);
    }
    internal bool BurnZone(int x,int z,Vent vent)=>vent.Strength>0 &&
        (vent.Strength>.28 || vent.Strength>.14+.095*GroveNoise(x/42d,z/42d,6230)+.04*GroveNoise(x/13d,z/13d,6231));
    internal Vent VentAt(int x,int z){
        int step=VentStep;
        Vent result=default;
        // At most four candidates can reach the column, including below zero.
        for(int i=(int)Math.Floor((x-184d)/step);i<=(int)Math.Floor((x+184d)/step);i++)
        for(int j=(int)Math.Floor((z-184d)/step);j<=(int)Math.Floor((z+184d)/step);j++){
            if(Candidate(i,j) is not {} c)continue;
            var (a,b)=c;
            if(Math.Abs(a-x)>184 || Math.Abs(b-z)>184 || OnBank(a,b))continue;
            double radius=130+50*Hash(i,10,j,6114);
            double distance=Math.Sqrt((a-x)*(a-x)+(b-z)*(b-z))+3*GroveNoise(x/12d,z/12d,6116);
            double strength=1-distance/radius;
            if(strength>result.Strength)result=new(strength,distance,radius,75+35*Hash(i,10,j,6115));
        }
        return result;
    }
}
