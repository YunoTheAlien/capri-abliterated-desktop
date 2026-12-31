namespace BlockPlacer.Gameplay;

public sealed partial class RiverProfile
{
    public bool StackedSpans {get;internal set;}=true;
    public bool MountainWindows {get;internal set;}=true;
    // Each site is wholly inside its search square. A small bounded cache also
    // serves the map and tree queries that do not have a loaded relief map.
    public readonly record struct Pass(int X,int Z,int Dx,int Dz,int Floor,int Height,int Width,bool Stacked=false);
    sealed record District(int I,int J,Pass? Site);
    readonly District?[] districts=new District?[256];
    public Pass? MountainPass(int i,int j){
        if(!Eroded || !MountainWindows)return null;
        int key=(i*37+j*91)&255;
        var cached=Volatile.Read(ref districts[key]);
        if(cached!=null && cached.I==i && cached.J==j)return cached.Site;
        var found=FindPass(i,j);
        Volatile.Write(ref districts[key],new(i,j,found));
        return found;
    }
    Pass? FindPass(int i,int j){
        // Find a high rib with dry, lower ground on both sides. Exclude the
        // volcanic apron and keep the full span away from the spawn river.
        Pass? best=null;
        double score=0;
        for(int a=0;a<8;a++)for(int b=0;b<8;b++){
            int x=i*512+108+40*a+(int)(16*Hash(i,a*8+b,j,6410));
            int z=j*512+108+40*b+(int)(16*Hash(i,a*8+b,j,6411));
            if(Math.Abs((long)x-64)<200 || Uplift(x,z,1)<.4)continue;
            var peak=Uncut(x,z);
            if(peak.Top<70 || peak.Volcanic || VentAt(x,z).Strength>0)continue;
            foreach(var (dx,dz) in Axes){
                int Height(int along,int across=0){
                    var col=Uncut(x+along*dx-across*dz,z+along*dz+across*dx);
                    return col.Volcanic?0:col.Top;
                }
                int front=Height(-58),back=Height(58);
                int floor=Math.Max(front,back);
                int rise=peak.Top-floor;
                if(Math.Min(front,back)<=Sea+1 || floor>48 || rise<39)continue;
                int sides=Math.Min(Height(0,-19),Height(0,19));
                if(sides<floor+26)continue;
                int span=Math.Min(peak.Top,Math.Min(Height(-6),Height(6)))-floor;
                if(span<40 || Math.Abs(front-back)>16)continue;
                double rank=rise+.4*(sides-floor)-Math.Abs(front-back)*.75;
                if(rank<=score)continue;
                bool dry=true;
                for(int n=-56;n<=56;n+=8)if(Height(n)<=Sea+1){dry=false;break;}
                // Keep a continuous crown from one bank to the other.
                for(int n=-25;dry && n<=25;n++)if(Height(0,n)<floor+10)dry=false;
                if(!dry)continue;
                score=rank;
                best=new(x,z,dx,dz,floor,Math.Min(52,span-10),dx*dz==0?21:16);
            }
        }
        if(StackedSpans && WaterfallValleys && best is {Height:>=46} site && SupportsSpan(site))
            return site with{Stacked=true};
        return best;
    }

    // A shelf is a surviving layer of the ridge. Never add material across
    // empty ground. Include neighbouring columns for the diagonal crossings.
    bool SupportsSpan(Pass p){
        bool High(int x,int z,int minimum){
            var column=Uncut(x,z);
            return !column.Volcanic && column.Top>=minimum;
        }
        for(int v=-p.Width;v<=p.Width;v++){
            int minimum=p.Floor+(Math.Abs(v)<=8?39:27);
            for(int u=-2;u<=2;u++){
                int x=p.X+u*p.Dx-v*p.Dz,z=p.Z+u*p.Dz+v*p.Dx;
                if(!High(x,z,minimum))return false;
                if(p.Dx*p.Dz!=0 && v<p.Width && !High(x-p.Dz,z,minimum))return false;
            }
        }
        return true;
    }
    static readonly (int X,int Z)[] Axes=[(0,1),(1,0),(1,1),(1,-1)];

    // Cut the softer layer all the way to daylight. Keep the existing summit,
    // the water table and deep caves. A narrow path flattens into a wider
    // landing under the middle of the arch, with a sloping apron on each side.
    SurfaceColumn OpenPass(int x,int z,SurfaceColumn rock){
        if(rock.Volcanic || rock.Top<=Sea+1 || MountainPass(x>>9,z>>9) is not {} site)return rock;
        int dx=x-site.X,dz=z-site.Z;
        if(Math.Abs(dx)>96 || Math.Abs(dz)>96)return rock;
        double k=site.Dx*site.Dz==0?1:.5;
        double along=(site.Dx*dx+site.Dz*dz)*k,across=(site.Dx*dz-site.Dz*dx)*k;
        if(Math.Abs(along)>=72 || Math.Abs(across)>33)return rock;
        double lip=GroveNoise(x/22d,z/22d,6412);
        double chip=GroveNoise(x/8d,z/8d,6413);
        double bank=GroveNoise(x/36d,z/36d,6414);
        double side=Math.Abs(across+4*lip+1.5*chip)/(site.Width+3*bank);
        if(side>=1.3)return rock;
        double margin=Math.Clamp((72-Math.Abs(along))/18,0,1);
        double apron=Math.Clamp((Math.Abs(along)-12)/46,0,1);
        double slope=Math.Max(0,side-.35);
        double foot=Math.Clamp((Math.Abs(across)-4)/9,0,1);
        double bar=Math.Clamp((Math.Abs(along)-6)/20,0,1);
        double bed=site.Floor+apron*Math.Min(0,rock.Top-site.Floor)+bar*bank*2+
            foot*(slope*slope*20+4*bank+2*lip+chip);
        int floor=(int)Math.Round(rock.Top+(bed-rock.Top)*margin);
        if(floor>=rock.Top)return rock;
        // Hard ribs interrupt the arch and softer seams cut shallow side bays.
        double rib=Math.Max(0,GroveNoise(x/15d,z/15d,6415)-.12);
        double opening=1-side*side*(.84+.14*lip);
        int roof=site.Floor+(int)Math.Round(site.Height*opening+lip*4+chip*2-rib*9);
        // A narrow upper throat must have room to walk even where a
        // diagonal rib bends into the path. The crown cap below still wins.
        if(site.Stacked && Math.Abs(along)<=5){
            double shoulder=Math.Max(0,Math.Abs(across)-5);
            roof=Math.Max(roof,site.Floor+35-(int)(shoulder*shoulder*.5));
        }
        // An uneven crest may dip below both sampled shoulders. Keep the
        // central rib attached even where the local cut would graze the sky.
        if(Math.Abs(along+bank*3+chip)<=6)roof=Math.Min(roof,rock.Top-6);
        if(roof<=floor+3)return rock;
        if(rock.Top<=roof+4)return rock with{Top=floor};
        var cut=rock with{Bed=floor,Roof=roof,Verge=Math.Abs(across)>6 && side<.81};
        if(!site.Stacked)return cut;

        // The upper window sits off centre. Harder rock widens the feet
        // while the exposed middle weathers down to a thinner crossing.
        double offset=across/site.Width;
        double bend=1.9*lip+.9*bank+offset*1.5;
        double edge=Math.Abs(along-bend);
        double root=Math.Clamp((Math.Abs(offset)-.26)/.59,0,1);
        double width=4.4+root*(4.5+2*lip)+1.35*chip+.85*bank;
        double spur=Math.Max(0,1-Math.Abs(offset+.26+bank*.17)*3);
        if(along<0)width+=spur*5;
        if(edge>width && Math.Abs(along)>2)return cut;
        double grain=GroveNoise(x/6d,z/6d,6420);
        int layer=(int)Math.Round(4*GroveNoise(site.X/93d,site.Z/93d,6421));
        int grade=site.Floor+Math.Clamp(site.Height/2+layer+
            (int)Math.Round(bank*1.7+lip+grain*.55+offset*1.5),22,29);
        int sill=site.Floor+layer+(int)Math.Round(.39*site.Height-16*root*root+1.7*lip+grain+chip);
        if(Math.Abs(across)<5)sill=Math.Max(sill,site.Floor+18);
        int top=roof-grade<4?roof:grade;
        if(sill>=roof)return cut;
        return cut with{SpanBase=Math.Max(floor+1,Math.Min(top-3,sill)),SpanTop=top};
    }
}
