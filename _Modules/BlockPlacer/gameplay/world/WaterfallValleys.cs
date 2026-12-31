namespace BlockPlacer.Gameplay;

public sealed partial class RiverProfile
{
    public bool WaterfallValleys {get;internal set;}=true;
    public readonly record struct Spring(int X,int Z,int Dx,int Dz,int Level,int Run,int Spill,int Shelf,int Offset);
    sealed record Catchment(int I,int J,Spring? Site);
    readonly Catchment?[] streams=new Catchment?[256];

    public Spring? SpringAt(int i,int j){
        if(!Eroded || !MountainWindows || !CoastalSpires || !WaterfallValleys)return null;
        int key=(i*31+j*73)&255;
        var slot=Volatile.Read(ref streams[key]);
        if(slot!=null && slot.I==i && slot.J==j)return slot.Site;
        var site=FindSpring(i,j);
        Volatile.Write(ref streams[key],new(i,j,site));
        return site;
    }

    // Follow a natural drop into an existing basin. Only sample the uncut
    // surface here so neither the order of chunks nor this cut can move a site.
    Spring? FindSpring(int i,int j){
        Spring? best=null;
        var pass=MountainPass(i,j);
        var stack=CoastalSite(i,j);
        for(int a=0;a<10;a++)for(int b=0;b<10;b++){
            int x=i*512+108+32*a+(int)(10*Hash(i,a*10+b,j,6480));
            int z=j*512+108+32*b+(int)(10*Hash(i,a*10+b,j,6481));
            if(Math.Abs((long)x)<310 || Uplift(x,z,1)<.28)continue;
            if(pass is {} p && Math.Abs(p.X-x)<196 && Math.Abs(p.Z-z)<196 ||
                stack is {} s && Math.Abs(s.X-x)<150 && Math.Abs(s.Z-z)<150)continue;
            if(Crater((int)Math.Floor((double)x/VentStep),(int)Math.Floor((double)z/VentStep)) is {} cone &&
                Math.Abs(x-cone.X)<300 && Math.Abs(z-cone.Z)<300)continue;
            int top=Uncut(x,z).Top;
            if(top<Sea+41 || top-11<=(best?.Level??0))continue;
            foreach(var (dx,dz) in Directions){
                int Height(int u,int v)=>Uncut(x+dx*u-dz*v,z+dz*u+dx*v).Top;
                int run=48;
                while(run<=88 && Height(run,0)>=Sea)run+=8;
                if(run>88)continue;
                int low=top;
                for(int u=-14;u<=0;u+=2)
                    for(int v=-4;v<=4;v+=2)low=Math.Min(low,Height(u,v));
                int level=low-11;
                if(level<Sea+26 || level<=(best?.Level??0))continue;
                if(Math.Min(Height(12,-22),Height(12,22))<Sea+15)continue;
                // Only a solid ledge can carry a second, offset fall.
                int spill=6+(int)(Hash(x,0,z,6486)*6);
                int shelf=Sea+(int)((level-Sea)*(.28+.18*Hash(x,0,z,6487)));
                if(level-Sea<45)spill=0;
                for(int u=0;u<spill;u++)for(int v=-6;v<=6;v++)
                    if(Height(u,v)<shelf+1){spill=0;break;}
                best=new(x,z,dx,dz,level,run,spill,spill==0?Sea:shelf,
                    spill==0?0:Hash(x,0,z,6488)<.5?-2:2);
            }
        }
        return best;
    }
    static readonly (int X,int Z)[] Directions=[(1,0),(-1,0),(0,1),(0,-1)];

    SurfaceColumn CarveFalls(int x,int z,SurfaceColumn rock){
        if(rock.Volcanic || rock.Roof>0 || SpringAt(x>>9,z>>9) is not {} s)return rock;
        int u=(x-s.X)*s.Dx+(z-s.Z)*s.Dz,v=(z-s.Z)*s.Dx-(x-s.X)*s.Dz;
        if(u< -25 || u>=s.Run+10 || Math.Abs(v)>49)return rock;
        double fold=GroveNoise(x/14d,z/14d,6482),chip=GroveNoise(x/5d,z/5d,6483);
        var cut=CutOutlet(s,u,v,x,z,rock,fold,chip);
        // Spray scours a second, flooded recess behind the falling water.
        // Keep a solid lip below the upper stream, even at the thinnest point.
        int back=s.Spill-u;
        if(back is <1 or >10)return cut;
        double side=(v-s.Offset+fold*2+back*.34)/9;
        double hollow=1-side*side-back*back/95d;
        int cap=(cut.Roof>0?cut.Bed:cut.Top)-4;
        int ceiling=Math.Min(cap,Sea+(int)Math.Round(13*hollow+fold+2*chip));
        return ceiling>=Sea+3?cut with{CoveRoof=ceiling}:cut;
    }

    SurfaceColumn CutOutlet(Spring s,int u,int v,int x,int z,SurfaceColumn rock,double fold,double chip){
        if(u<0 && Math.Abs(v)<=1){
            if(u< -14)return rock;
            // A shallow stream in a recessed gallery. The original surface
            // remains above it, with solid stone at the foot and ceiling.
            int roof=Math.Min(rock.Top-3,s.Level+7+(int)Math.Round(2*fold+chip));
            return rock with{Bed=s.Level-1,Roof=roof,WaterY=s.Level};
        }
        double t=Math.Clamp((double)u/s.Run,0,1);
        double bend=GroveNoise((s.X+s.Dx*u)/24d,(s.Z+s.Dz*u)/24d,6484);
        double centre=7*bend*4*t*(1-t);
        double side=Math.Abs(v-centre);
        double pool=Math.Max(0,1-Math.Abs(u-s.Spill-5)/11d);
        double width=2.7+pool*4+fold+.55*chip;
        double fade=Math.Clamp((s.Run+10-u)/10d,0,1);
        if(u>=0 && u<s.Spill){
            double along=(double)u/s.Spill;
            double spread=1.65+2*Math.Sin(along*Math.PI)+.48*chip;
            double distance=Math.Abs(v-along*s.Offset);
            if(distance<=spread || u==0 && Math.Abs(v)<=1){
                int fill=u==0 && Math.Abs(v)<=1?s.Level:s.Shelf;
                return rock with{Top=s.Shelf-(distance<1.2?2:1),WaterY=fill,Bare=true};
            }
            if(Math.Abs(v)<=6){
                int bank=s.Shelf+(int)Math.Max(0,(distance-spread)*1.6+fold+chip);
                return rock with{Top=Math.Min(rock.Top,bank)};
            }
        }
        if(u==s.Spill && Math.Abs(v-s.Offset)<=1)
            return rock with{Top=Math.Min(rock.Top,Sea-3),WaterY=s.Spill==0?s.Level:s.Shelf,Bare=true};
        if(u>=s.Spill && side<=width*fade){
            // Keep a continuous water column at the lip. The widening plunge
            // pool shallows into the winding outlet and meets the lake at grade.
            int depth=1+(int)Math.Round(Math.Max(0,1-side/width)*(1+pool*3));
            return rock with{Top=Math.Min(rock.Top,Sea-depth),WaterY=Sea,Bare=true};
        }

        // Curve the headwall around the spring. Differential erosion leaves
        // broad, broken ledges between the steep faces of resistant strata.
        double rib=GroveNoise(x/8d,z/8d,6485);
        double meadow=v>centre?Math.Clamp(1-Math.Abs(t-.46)*3,0,1):0;
        double shelf=(v>centre?17:10)+meadow*6+fold*4+chip*1.5;
        double head=side*.67-u-1+rib*3+fold*3;
        double edge=Math.Max(side-width-shelf,head);
        double depthRatio=Math.Clamp(edge/(19+fold*3)+.045*chip,0,1);
        if(u<0)depthRatio=Math.Max(depthRatio,Math.Clamp((-u+1d)/15,0,1));
        if(depthRatio>=1)return rock;
        static double Rise(double d,double start,double end){
            double h=Math.Clamp((d-start)/(end-start),0,1);
            return h*h*(3-2*h);
        }
        double rise=.21*Rise(depthRatio,0,.18)+.35*Rise(depthRatio,.29,.48)+
                    .27*Rise(depthRatio,.62,.78)+.17*Rise(depthRatio,.8,1);
        // Keep a dry alluvial bench above marsh erosion at the wider bend.
        int bench=Sea+1+(int)Math.Clamp((side-width)/4+.8*fold,0,2);
        if(v>centre && u>s.Spill+4)bench=Math.Max(bench,Sea+(int)Math.Round(4*Rise(side-width+fold,0,6)));
        double target=bench+rise*(s.Level+9-bench)+fold*rise*4;
        double height=target+(rock.Top-target)*Rise(depthRatio,.78,1);
        if(s.Spill>0 && u>=0 && u<s.Spill){
            double skirt=1-Rise(Math.Abs(v)+u*.3+chip,8,18);
            height=Math.Max(height,bench+(s.Shelf+4-bench)*skirt);
        }
        if(u<0){
            // Keep the source embedded in a flared rock shoulder. Dry ledges
            // frame the mouth and a shallower skirt extends into the pool.
            double ribWidth=side+u*.55+fold*2+chip;
            double shoulder=1-Rise(ribWidth,3,15);
            double ledge=1-Rise(ribWidth,5,10);
            height=Math.Max(height,bench+(s.Level-bench)*(.42*shoulder+.58*ledge));
            if(side<=5+fold && u>=-14){
                int roof=Math.Min(rock.Top-3,s.Level+8+(int)Math.Round(2*fold+chip-v*v*.14));
                if(roof>=s.Level+3)return rock with{Bed=s.Level,Roof=roof};
                height=Math.Max(height,s.Level);
            }
        }
        int floor=(int)Math.Round(rock.Top+(height-rock.Top)*fade);
        return floor<rock.Top?rock with{Top=floor}:rock;
    }
}
