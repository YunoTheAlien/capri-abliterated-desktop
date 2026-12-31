namespace BlockPlacer.Gameplay;

public sealed partial class RiverProfile
{
    public bool CoastalSpires {get;internal set;}=true;
    public bool WeatheredRanges {get;internal set;}=true;
    public readonly record struct StackSite(int X,int Z,double Cos,double Sin,int Height,double Spread);
    sealed record Coast(int I,int J,StackSite? Site,Lazy<SurfaceColumn[]>? Erosion);
    readonly Coast?[] shores=new Coast?[256];

    // One candidate group per district, wholly inside it. Sample the original
    // waterline so chunk order and other stacks cannot influence placement.
    public StackSite? CoastalSite(int i,int j)=>Shore(i,j)?.Site;
    Coast? Shore(int i,int j){
        if(!Eroded || !MountainWindows || !CoastalSpires)return null;
        int key=(i*79+j*43)&255;
        var slot=Volatile.Read(ref shores[key]);
        if(slot!=null && slot.I==i && slot.J==j)return slot;
        var site=FindCoast(i,j);
        // Delay the shoreline survey until a column actually touches the group.
        Lazy<SurfaceColumn[]>? erosion=WeatheredRanges && StackedSpans && WaterfallValleys && site is {} s
            ?new(()=>WeatherShore(s)):null;
        slot=new(i,j,site,erosion);
        Volatile.Write(ref shores[key],slot);
        return slot;
    }
    StackSite? FindCoast(int i,int j){
        // Require at least fourteen of sixteen soundings in open water.
        int best=13;
        StackSite? site=null;
        for(int a=0;a<12;a++)for(int b=0;b<12;b++){
            int x=i*512+84+31*a,z=j*512+84+31*b;
            if(Math.Abs((long)x)<270 || Basin(x,z)>-.63 || Uncut(x,z).Top>=Sea)continue;
            if(Crater((int)Math.Floor((double)x/VentStep),(int)Math.Floor((double)z/VentStep)) is {} cone &&
                Math.Abs(x-cone.X)<240 && Math.Abs(z-cone.Z)<240)continue;
            if(MountainPass(i,j) is {} pass &&
                Math.Abs(x-pass.X)<150 && Math.Abs(z-pass.Z)<150)continue;
            int wet=0;
            for(int k=0;k<16 && wet+16-k>best;k++){
                var (s,c)=Math.SinCos(k*Math.PI/8);
                if(Uncut(x+(int)(34*c),z+(int)(34*s)).Top<Sea)wet++;
            }
            if(wet<=best)continue;
            best=wet;
            var (sin,cos)=Math.SinCos(2*Math.PI*Hash(x,0,z,6450));
            site=new(x,z,cos,sin,46+(int)(Hash(x,0,z,6451)*26),.82+.28*Hash(x,0,z,6452));
            if(wet==16)return site;
        }
        return site;
    }
    const int Reach=50,Width=Reach*2+1;
    SurfaceColumn ShoreRock(int x,int z,SurfaceColumn rock){
        if(rock.Volcanic || Shore(x>>9,z>>9) is not {Site:{} site} coast)return rock;
        int dx=x-site.X,dz=z-site.Z;
        if(Math.Abs(dx)>Reach || Math.Abs(dz)>Reach)return rock;
        if(coast.Erosion is {} map)return map.Value[(dz+Reach)*Width+dx+Reach];
        return LegacyShore(site,x,z,rock);
    }
    // Preserve the original coastline only for saves without WeatheredRanges.
    SurfaceColumn LegacyShore(StackSite site,int x,int z,SurfaceColumn rock){
        int dx=x-site.X,dz=z-site.Z;
        double grain=GroveNoise(x/6d,z/6d,6453);
        double fold=GroveNoise(x/17d,z/17d,6454);
        double u=(dx*site.Cos+dz*site.Sin)/site.Spread+fold*3+grain;
        double v=dz*site.Cos-dx*site.Sin+GroveNoise(x/12d,z/12d,6455)*2;
        // The summit, split shoulder and low apron share a fracture direction.
        // Wider feet and steep beds leave short, plantable shelves in between.
        double Rib(double a,double b,double width,double depth,double strength){
            double du=(u-a)/width,dv=(v-b)/depth;
            double d=Math.Sqrt(du*du+dv*dv);
            if(d>=1)return 0;
            double t=Math.Clamp((1-d)*1.81,0,1);
            return strength*t*t*(3-2*t);
        }
        double twist=Hash(site.X,0,site.Z,6456);
        double split=Hash(site.X,0,site.Z,6457);
        double baseRock=Math.Max(Rib(0,0,24,20,.29),Rib(3,10,18,13,.16));
        double ridge=Math.Max(Rib(-6,0,13,11,1),Rib(6+5*split,-4,10,8,.52+.31*twist));
        double spur=Math.Max(Rib(-12,5,10,8,.46),Rib(12,4,10,8,.31+.11*split));
        double stack=Rib(29,-9+12*twist,6,5,.19+.33*split);
        double ledge=Rib(-2,2,17,14,.56);
        double mass=Math.Max(Math.Max(baseRock,ridge),Math.Max(spur,Math.Max(ledge,stack)));
        if(mass<=0)return rock;
        int level=Sea-1+(int)Math.Round(mass*(site.Height+fold*3)+grain*.85);
        if(level<=rock.Top || level<=Sea)return rock;
        return rock with{Top=level};
    }

    // The inherited district survey bounds the work. Inside, intersecting
    // fault fields decide the number, height and orientation of high faces.
    int ReliefHeight(int x,int z,double margin,int uplift){
        double shear=GroveNoise(x/32d,z/32d,6496);
        double crack=GroveNoise(x/13d,z/13d,6497);
        double a=x+4*shear+crack,b=z-4*shear+crack;
        double ridge=GroveNoise(a/37,b/37,6498);
        double joints=Math.Abs(GroveNoise(a/29,b/29,6499));
        double strength=.66+.56*ridge+.23*shear-.31*joints+.09*crack;
        double exposure=Math.Clamp((strength+margin-1)*1.54,0,1);
        double mass=exposure*exposure*(3-2*exposure);
        // Differential weathering leaves wider benches where a resistant
        // layer reaches the surface. Its elevation drifts with the fold.
        double shelf=.31+.065*shear;
        double worn=mass-shelf;
        double wear=Math.Min(1,Math.Abs(worn)/Math.Min(.29,shelf));
        mass=shelf+worn*wear*wear;
        return Sea-1+(int)Math.Round(mass*(uplift+shear*6+crack*2));
    }

    // Flood from open lake water. Wave energy travels further through soft
    // beds. No axis, opening, water source or number of cavities is specified.
    SurfaceColumn[] WeatherShore(StackSite site){
        var land=new SurfaceColumn[Width*Width];
        var resistance=new double[land.Length];
        var energy=new double[land.Length];
        var waves=new PriorityQueue<int,double>();
        int left=site.X-Reach,near=site.Z-Reach;
        double fetch=Math.Clamp(.66+GroveNoise(site.X/310d,site.Z/310d,6507),0,1);
        for(int n=0;n<land.Length;n++){
            int x=left+n%Width,z=near+n/Width;
            var bed=Uncut(x,z);
            land[n]=bed;
            if(bed.Volcanic || bed.Top>=Sea)continue;
            double distance=Math.Sqrt((x-site.X)*(x-site.X)+(z-site.Z)*(z-site.Z));
            double margin=Math.Clamp((Reach-2-distance)/37,0,1);
            if(margin>0){
                int height=ReliefHeight(x,z,margin,site.Height);
                if(height>Sea)land[n]=bed with{Top=height};
            }
            if(land[n].Top<Sea){
                if(n%Width is 0 or Width-1 || n/Width is 0 or Width-1){
                    energy[n]=fetch;
                    if(fetch>0)waves.Enqueue(n,-fetch);
                }
                continue;
            }
            double joint=GroveNoise(x/19d,z/19d,6490)+.36*GroveNoise(x/6d,z/6d,6491);
            resistance[n]=Math.Clamp(.15-.17*joint,.045,.48);
        }
        ReadOnlySpan<int> steps=[-Width,-1,1,Width];
        while(waves.TryDequeue(out int n,out double cost)){
            if(-cost<energy[n])continue;
            foreach(int step in steps){
                int k=n+step;
                if((uint)k>=land.Length || Math.Abs(k%Width-n%Width)>1)continue;
                if(land[k].Top>=Sea && resistance[k]==0 || land[k].Volcanic)continue;
                double remaining=-cost-resistance[k];
                if(resistance[n]==0 && resistance[k]>0){
                    int x=left+k%Width,z=near+k/Width;
                    remaining-=Math.Max(0,.28-.94*GroveNoise(x/44d,z/44d,6500));
                }
                if(remaining<=energy[k])continue;
                energy[k]=remaining;
                waves.Enqueue(k,-remaining);
            }
        }

        var supported=new bool[land.Length];
        var anchors=new Queue<int>();
        for(int n=0;n<land.Length;n++){
            var rock=land[n];
            if(rock.Top<=Sea)continue;
            if(energy[n]<=0){
                supported[n]=true;anchors.Enqueue(n);
                continue;
            }
            int x=left+n%Width,z=near+n/Width;
            double seams=GroveNoise(x/11d,z/11d,6492)+.37*GroveNoise(x/4d,z/4d,6493);
            int roof=Sea+3+(int)Math.Round(energy[n]*(16+8*seams));
            // Thin lips collapse into the water. Thick ones retain their
            // original crown and a ceiling that follows the exposed seam.
            land[n]=rock.Top<roof+4?new(Sea-2,Bare:true,WaterY:Sea):rock with{CoveRoof=roof};
        }
        // A remaining roof needs a continuous rock path back to solid land.
        while(anchors.TryDequeue(out int n)){
            foreach(int step in steps){
                int k=n+step;
                if((uint)k>=land.Length || Math.Abs(k%Width-n%Width)>1 || supported[k] || land[k].CoveRoof==0)continue;
                if(Math.Min(land[n].Top,land[k].Top)-Math.Max(land[n].CoveRoof,land[k].CoveRoof)<2)continue;
                supported[k]=true;anchors.Enqueue(k);
            }
        }
        for(int n=0;n<land.Length;n++){
            int roof=land[n].CoveRoof;
            if(roof==0)continue;
            if(!supported[n]){land[n]=new(Sea-2,Bare:true,WaterY:Sea);continue;}
            // Only groundwater meeting a permeable fracture can seep through
            // an exposed ceiling. Most undercuts are dry above the waterline.
            int x=left+n%Width,z=near+n/Width;
            double saturation=GroveNoise(x/31d,z/31d,6494);
            double fracture=GroveNoise(x/5d,z/5d,6495);
            if(roof>=Sea+7 && saturation+fracture*.62-resistance[n]>1.06)
                land[n]=land[n] with{CoveRoof=0,Bed=Sea-2,Roof=roof,WaterY=roof-1};
        }
        return land;
    }
}
