namespace BlockPlacer.Gameplay;

public enum Landmark { Ruin, Temple, Catacombs }

// X and Z locate the survey centre. Ground is the first landing's floor block.
// Every plan, including its buffer, fits inside its own 512-block district.
public readonly record struct HeritageSite(Landmark Kind,int X,int Ground,int Z,int Quarter,int Radius)
{
    public Cell At(int u,int height,int v){
        var (dx,dz)=Quarter switch{1=>(-v,u),2=>(-u,-v),3=>(v,-u),_=>(u,v)};
        return new(X+dx,Ground+height,Z+dz);
    }
    public bool Contains(int x,int z)=>Math.Abs(x-X)<=Radius && Math.Abs(z-Z)<=Radius;
}

public sealed partial class RiverProfile
{
    public HeritageSite? SurveyDistrict(int i,int j){
        if(!RegionalSites || !Fields || Math.Abs((long)i)>4194301 || Math.Abs((long)j)>4194301)return null;
        double roll=Hash(i,0,j,6601);
        if(roll<.24)return null;
        var kind=roll<.48?Landmark.Ruin:roll<.70?Landmark.Temple:Landmark.Catacombs;
        int radius=kind switch{Landmark.Ruin=>14,Landmark.Temple=>25,_=>38};
        // A buried street needs considerably more dry cover than a surface lot.
        int attempts=kind==Landmark.Catacombs?112:24;
        for(int trial=0;trial<attempts;trial++){
            int x=(i<<9)+64+(int)(384*Hash(i,trial,j,6602));
            int z=(j<<9)+64+(int)(384*Hash(i,trial,j,6603));
            if(Math.Abs(x-64)<180 || VentAt(x,z).Strength>0)continue;
            var site=new HeritageSite(kind,x,0,z,(int)(4*Hash(i,trial,j,6604)),radius);
            var gate=site.At(0,0,kind==Landmark.Catacombs?26:0);
            int g=Surface(gate.X,gate.Z);
            if(g<Sea+4 || g>34)continue;
            site=site with{Ground=g};
            if(Suitable(site))return site;
        }
        return null;
    }

    bool Suitable(HeritageSite s){
        bool Dry(Cell p,int below,int above){
            var c=Landform(p.X,p.Z);
            return c.Top>=Sea+2 && c.Top>=s.Ground-below && c.Top<=s.Ground+above &&
                !c.Volcanic && c.Roof==0 && c.CoveRoof==0 && c.WaterY==0 &&
                !BurnZone(p.X,p.Z,VentAt(p.X,p.Z));
        }
        int r=s.Radius-4;
        for(int a=-r;a<=r;a+=Math.Max(1,r/4))
            for(int b=-r;b<=r;b+=Math.Max(1,r/4))
                if(!Dry(s.At(a,0,b),4,10))return false;
        if(s.Kind!=Landmark.Catacombs){
            if(!SurfaceLandmarks)return true;
            // Let the site search find a natural approach. Never fill a
            // stream, bury the steps in a bank or lower a surrounding hill.
            int width=s.Kind==Landmark.Temple?10:8;
            int front=s.Kind==Landmark.Temple?15:9;
            if(!Dry(s.At(0,0,front),0,0))return false;
            if(s.Kind==Landmark.Ruin){
                if(!Dry(s.At(0,0,-9),1,1))return false;
            }else for(int x=-2;x<=2;x++)if(!Dry(s.At(x,0,15),2,0))return false;
            for(int x=-width;x<=width;x++)for(int z=-width;z<front;z++){
                if(z>width && Math.Abs(x)>3)continue;
                if(!Dry(s.At(x,0,z),3,z>width || s.Kind==Landmark.Ruin && z==8?0:1))return false;
            }
            return true;
        }
        // Keep a walkable approach and intact natural cover over
        // the buried street. Reject wet floors rather than filling a river.
        if(!Dry(s.At(0,0,31),1,1))return false;
        for(int a=-5;a<=5;a++)for(int b=14;b<=31;b++)
            if(!Dry(s.At(a,0,b),1,3))return false;
        for(int a=-23;a<=23;a++)for(int b=-33;b<=-3;b++)
            if(!Dry(s.At(a,0,b),1,12))return false;
        return true;
    }
}

public sealed partial class Valley
{
    sealed class District(HeritageSite? site)
    {
        internal readonly HeritageSite? Site=site;
        internal LandmarkPlan? Plan;
    }
    readonly Dictionary<(int X,int Z),District> districts=[];
    District DistrictFor(int x,int z){
        var key=(x>>9,z>>9);
        if(!districts.TryGetValue(key,out var district))
            districts[key]=district=new(Profile.SurveyDistrict(key.Item1,key.Item2));
        return district;
    }
    public HeritageSite? ReservedSite(int x,int z)=>Relief && RegionalSites &&
        DistrictFor(x,z).Site is {} site && site.Contains(x,z)?site:null;

    // Look up only nearby source cells. Loading surrounding terrain solely to
    // find a lamp would turn every dark region into dozens of chunk requests.
    public IEnumerable<Cell> LampsIn(int cx,int cy,int cz){
        if(changes.TryGetValue((cx,cy,cz),out var edits))
            foreach(var (p,t) in edits)if(t is Tile.DecorLantern or Tile.Torch)yield return p;
        if(SitePlan(cx,cy,cz) is {} plan)
            foreach(var p in plan.Lamps)
                if(p.Region==(cx,cy,cz) && !Touched(p))yield return p;
    }

    LandmarkPlan? SitePlan(int cx,int cy,int cz){
        if(!Relief || !RegionalSites || cy is < -3 or >2)return null;
        var district=DistrictFor(cx<<4,cz<<4);
        if(district.Site is not {} s || s.Kind!=Landmark.Catacombs && !SurfaceLandmarks ||
           Math.Abs((cx<<4)+8-s.X)>s.Radius+8 || Math.Abs((cz<<4)+8-s.Z)>s.Radius+8 ||
           (cy<<4)>s.Ground+16 || (cy<<4)+15<s.Ground-(s.Kind==Landmark.Catacombs?51:6))return null;
        return district.Plan??=new(Profile,s);
    }
}
