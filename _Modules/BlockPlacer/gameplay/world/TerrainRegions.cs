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
        double away=Math.Clamp((bank-40)/80,0,1);
        double belt=Math.Clamp(Profile.GroveNoise(x/1300d,z/1300d,6101)/.45,0,1);
        double ridge=1-Math.Abs(Profile.GroveNoise(x/420d,z/420d,6102));
        double rise=away*belt*belt*(3-2*belt)*ridge*ridge;
        // Don't mistake the surface river for open sea.
        bool ocean=top<RiverProfile.Sea && bank>0;
        return new(host,ocean,rise,VolcanicCentre(x,z));
    }

    double VolcanicCentre(int x,int z){
        const int step=900;
        double result=0;
        // At most four candidates can reach the column, including below zero.
        for(int i=(int)Math.Floor((x-184d)/step);i<=(int)Math.Floor((x+184d)/step);i++)
        for(int j=(int)Math.Floor((z-184d)/step);j<=(int)Math.Floor((z+184d)/step);j++){
            if(Profile.Hash(i,10,j,6111)>.35)continue;
            long a=(long)i*step+(int)(step*Profile.Hash(i,10,j,6112));
            long b=(long)j*step+(int)(step*Profile.Hash(i,10,j,6113));
            if(Math.Abs(a-x)>184 || Math.Abs(b-z)>184)continue;
            var section=Profile.Section((int)b);
            if(Math.Abs(a-section.Centre)-section.Width<120)continue;
            double radius=130+50*Profile.Hash(i,10,j,6114);
            double distance=Math.Sqrt((a-x)*(a-x)+(b-z)*(b-z))+3*Profile.GroveNoise(x/12d,z/12d,6116);
            result=Math.Max(result,1-distance/radius);
        }
        return result;
    }
}
