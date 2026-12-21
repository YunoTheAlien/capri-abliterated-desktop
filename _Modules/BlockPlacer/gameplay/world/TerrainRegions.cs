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
    internal Vent VentAt(int x,int z){
        const int step=900;
        Vent result=default;
        // At most four candidates can reach the column, including below zero.
        for(int i=(int)Math.Floor((x-184d)/step);i<=(int)Math.Floor((x+184d)/step);i++)
        for(int j=(int)Math.Floor((z-184d)/step);j<=(int)Math.Floor((z+184d)/step);j++){
            if(Hash(i,10,j,6111)>.35)continue;
            long a=(long)i*step+(int)(step*Hash(i,10,j,6112));
            long b=(long)j*step+(int)(step*Hash(i,10,j,6113));
            if(Math.Abs(a-x)>184 || Math.Abs(b-z)>184)continue;
            var section=Section((int)b);
            if(Math.Abs(a-section.Centre)-section.Width<120)continue;
            double radius=130+50*Hash(i,10,j,6114);
            double distance=Math.Sqrt((a-x)*(a-x)+(b-z)*(b-z))+3*GroveNoise(x/12d,z/12d,6116);
            double strength=1-distance/radius;
            if(strength>result.Strength)result=new(strength,distance,radius,75+35*Hash(i,10,j,6115));
        }
        return result;
    }
}
