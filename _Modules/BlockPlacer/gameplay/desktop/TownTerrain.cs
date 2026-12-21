using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static System.Math;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLandscape
{
    // Resident tracks and the painted verges are sampled from one centre line.
    internal static float Lane(double x,bool willow)=>(float)(willow?
        79+3.25*Sin((x+4)*.121)+1.5*Sin(x*.22+.7):
        -44+3.4*Sin((x+4)*.113)+1.6*Cos(x*.235));
    static bool LaneRoad(double x,double z){
        if(z> -5 && z<39)return false;
        bool south=z>=39;
        double path=Lane(x,south);
        if(x>=(south?-63:-65) && x<=34 && Abs(z-path)<2.05)return true;
        if(south?z<=path+1 && (Abs(x+9)<2 || Abs(x-28)<2):
            z>=path-1 && (Abs(x+8)<2 || Abs(x-20)<2))return true;
        foreach(var h in ForestDistrict.Lanes)
            if(h.North==south && Abs(x-h.X-7)<2 && (south?z>=path-1 && z<=h.Z:z<=path+1 && z>=h.Z+12))return true;
        return false;
    }
    // Break up the paint at the edges of the lane without adding obstacles.
    void Verge(int x,int z){
        bool west=!Road(x-.5,z+.5),east=!Road(x+1.5,z+.5);
        bool north=!Road(x+.5,z-.5),south=!Road(x+.5,z+1.5);
        if(!west && !east && !north && !south)return;
        for(int i=0;i<6;i++)for(int j=0;j<6;j++){
            int edge=Min(Min(west?i:6,east?5-i:6),Min(north?j:6,south?5-j:6));
            if(edge>=4)continue;
            double u=x+i/6d,v=z+j/6d;
            double noise=Sin(u*1.92+v*.81)+Cos(v*2.36-u*.84)+.65*Sin(37*u+91*v);
            double border=1.44+.81*noise;
            if(edge>border+.8)continue;
            uint c=edge<border-.5?0x59613au:edge<border?0x716439u:0x816340u;
            Patch(u,.0004,v,1/6d,1/6d,c+0x010101u*(uint)(9+3*noise));
        }
    }
    // Each span has a four metre deck. Its oak rails sit outside three
    // independent paths across the channel. The ground below remains water.
    internal static readonly (float X,int Start,int End)[] Spans=[
        (-9,60,70),(28,62,71),(16.35f,18,23),(26,18,25),(43.5f,22,28)];
    static bool Span(double x,double z,double width){
        foreach(var b in Spans)
            if(z>=b.Start && z<=b.End && Abs(b.X-x)<=width)return true;
        return false;
    }
    static double Oval(double x,double z,double a,double b,double w,double d){
        double u=(x-a)/w,v=(z-b)/d;
        return 1-u*u-v*v;
    }
    // Half-metre banks. Use the identical samples for rendering and walking.
    static bool Channel(double x,double z){
        if(x>=WestBank((int)Floor(z)))return false;
        double r=.24*Sin(2.4*x+z)+.18*Cos(4*z-.65*x);
        if(z is >=57 and <74 && x>=-76){
            double course=67+2.25*Sin(.161*x-.5)+.9*Cos(.32*x)+2*Exp(-Pow((x-28)/6,2));
            return x>=-65 && Abs(z-course)<2.38+.54*Cos(.34*x)+r ||
                Oval(x,z,-64,65,10,5.1)+.25*r>0 || Oval(x,z,-38,65,9,5)+.28*r>0 ||
                Oval(x,z,10,67,10,4.4)+.2*r>0;
        }
        if(z is >=18 and <31 && x>=-6){
            double course=21.35+.48*Sin(x*.55)+Clamp((x-32)*.34,0,3.5)-1.1*Exp(-Pow((x-16)/4,2));
            if(x>=41 && z<22.5)return false;
            if(Abs(x-16.35)<2.6 && (z<18.5 || z>=22.5))return false;
            return x>=1 && Abs(z-course)<1.47+.33*Cos(.75*x)+r ||
                Oval(x,z,2,23,7,3.8)+.23*r>0;
        }
        if(x is >-68 and < -34 && z is >-32 and < -8)
            return Max(Oval(x,z,-54,-18,8.8,6.6),Oval(x,z,-58,-22,6.8,7))+.06*Sin(.8*x+.42*z)+r*.16>0;
        return false;
    }
    static bool Wet(double x,double z)=>Channel((Floor(x*2)+.5)*.5,(Floor(z*2)+.5)*.5);
    internal static bool Mouth(int z)=>Channel(WestBank(z)-.25,z+.25) || Channel(WestBank(z)-.25,z+.75);
    bool Fringe(int x,int z){
        if(x>45 || z is >=-9 and <=42)return false;
        if(Raised(x-2,z) || Raised(x+2,z) || Raised(x,z-2) || Raised(x,z+2))return true;
        if(Wet(x,z-2) || Wet(x,z+2))return true;
        return (z< -27 || z>60) && Sin(x*.29+z*.14)+Cos(z*.32-x*.11)+Sin(z*.57+x*.53)>.78;
    }
    internal static bool Dry(double x,double z){
        if(Span(x,z,1.64))return true;
        return !Wet(x-.29,z-.29) && !Wet(x+.29,z-.29) && !Wet(x-.29,z+.29) && !Wet(x+.29,z+.29);
    }
    readonly KyotoKitchen banks=KyotoKitchen.Blank();
    bool Shore(int x,int z){
        if(!Channel(x+.25,z+.25) && !Channel(x+.75,z+.25) &&
           !Channel(x+.25,z+.75) && !Channel(x+.75,z+.75))return false;
        for(double a=x;a<x+1;a+=.5)for(double b=z;b<z+1;b+=.5){
            double u=a+.25,v=b+.25;
            if(!Channel(u,v)){
                Ground(a,-.002,b,.5,Span(u,v,2.05)?Surface.Trail:Surface.Grass);continue;
            }
            bool edge=false;
            foreach(var (dx,dz) in new[]{(0,1),(0,-1),(1,0),(-1,0)}){
                if(Channel(u+dx*.5,v+dz*.5) || u+dx*.5>=WestBank(z))continue;
                edge=true;
                banks.ReedBank((int)(u*1000)+250*dx,(int)(v*1000)+250*dz,dx,dz,Span(u,v,2.58));
            }
            Ground(a,-.46,b,.5,edge?Surface.Shallow:Surface.Deep);
            if(edge && !Span(u,v,2.3))Marsh(u,v);
            if(rng.Next(4)==0)Patch(a+.03,-.455,b+.12,rng.Next(95,440)*.001,.049,edge?0x699081u:0x397073);
            if(x< -45 && z< -10 && !edge && Abs(Sin(u*.7)+Cos(v*.93))>1.72){
                Patch(u-.28,-.456,v,.58,.034,0x366a69);
                if(rng.Next(3)==0)Patch(u-.12,-.452,v+.06,.23,.03,0x679189);
            }
        }
        return true;
    }

    // Overlapping spurs taper towards the two passes and reach into gaps
    // between the houses. The stack of ridges follows the quarry's seam.
    static readonly (int x,int z,int w,int d,double high)[] Ridges=[
        (-66,-36,15,8,4.8),(-47,-33,20,7,6.5),(-37,-27,9,11,4.7),
        (-26,-34,16,6,5.7),(-17,-32,7,5,3.1),
        (3,-33,11,6,4.1),(11,-32,8,6,5.4),(32,-33,11,6,4.8),
        (-48,-62,7,14,4.6),(-19,-72,7,13,4.1),(23,-79,11,8,3.7),
        (-44,-50,7,4,2.5),(1,-54,6,6,2.8),(18,-55,5,8,3.2),
        (-31,-6,4,16,2.9),(-38,48,13,7,4.3),(-54,55,12,6,2.5),
        (-50,92,6,12,3.9),(-25,107,9,9,4.6),(1,95,5,11,3.7),
        (20,105,4,11,2.6),(-34,89,9,4,2.2),(76,-22,16,5,4.7),
        (105,11,4,13,3.2),(94,51,8,7,3.4)];
    static double Relief(int x,int z){
        double u=x+1.28*Sin(.56*z+.27*x)+.48*Cos(1.2*z-.7*x);
        double v=z+.83*Cos(x*.47+.21*z)+.34*Sin(1.42*x+.53*z);
        double h=0;
        foreach(var r in Ridges){
            if(Abs(r.x-u)>r.w || Abs(r.z-v)>r.d)continue;
            double t=Oval(u,v,r.x,r.z,r.w,r.d);
            if(t>0)h=Max(h,r.high*Pow(t,.69));
        }
        if(h<=0 || Inland(x,z)<3 || x>=WestBank(z)-1 && x<=Bank(z)+1)return 0;
        return Round(h*6)/6;
    }
    readonly Dictionary<(int,int),double> relief=[];
    bool Raised(int x,int z)=>relief.ContainsKey((x,z));
    void Sculpt(Valley land,HashSet<Cell> occupied){
        var vertices=new Dictionary<(int,int),double>();
        foreach(var r in Ridges)for(int z=r.z-r.d-2;z<=r.z+r.d+2;z++)
        for(int x=r.x-r.w-2;x<=r.x+r.w+2;x++){
            if(vertices.ContainsKey((x,z)))continue;
            double h=Relief(x,z);
            if(h==0)continue;
            bool clear=true;
            for(int a=x-2;a<=x+1 && clear;a++)for(int b=z-2;b<=z+1;b++)
                if(KyotoKitchen.InCut(a,b) || Road(a+.5,b+.5) || Channel(a+.5,b+.5) ||
                    occupied.Contains(new Cell(a,KyotoKitchen.Floor,b)) || occupied.Contains(new Cell(a,KyotoKitchen.Floor-1,b))){
                    clear=false;break;
                }
            if(!clear)continue;
            vertices[(x,z)]=h;
            for(int a=x-1;a<=x;a++)for(int b=z-1;b<=z;b++)
                relief[(a,b)]=Max(h,relief.GetValueOrDefault((a,b)));
        }
        var solid=new BlockDesign([new DesignPart(new(.5f,.5f,.5f),new(1,1,1),System.Numerics.Quaternion.Identity,0x62584b,0)]);
        foreach(var ((x,z),h) in relief){
            double A(int a,int b)=>vertices.GetValueOrDefault((a,b))-.002;
            var nw=new Point3D(x,A(x,z),z);var ne=new Point3D(x+1,A(x+1,z),z);
            var sw=new Point3D(x,A(x,z+1),z+1);var se=new Point3D(x+1,A(x+1,z+1),z+1);
            var mid=new Point3D(x+.5,(nw.Y+ne.Y+sw.Y+se.Y)*.25,z+.5);
            Triangle(nw,sw,mid);Triangle(sw,se,mid);Triangle(se,ne,mid);Triangle(ne,nw,mid);
            for(int i=0;i<Ceiling(h);i++)land.SetDesign(new Cell(x,KyotoKitchen.Floor+i,z),solid);
            if(h>1.7 && h-mid.Y<.35 && rng.Next(14)==0)
                banks.CragPine(x*1000+500,(int)(mid.Y*1000),z*1000+500);
        }
    }
    void Triangle(Point3D a,Point3D b,Point3D c){
        if(Max(a.Y,Max(b.Y,c.Y))<=0)return;
        double steep=Max(Abs(a.Y-b.Y),Max(Abs(b.Y-c.Y),Abs(c.Y-a.Y))*1.5);
        Stones(a,b,c,steep<.56?Surface.Moss:Surface.Rock);
    }
}

internal sealed partial class KyotoKitchen
{
    internal void CragPine(int x,int y,int z){
        int n=Parts.Count;
        WoodlandTree(x,z,random.Next(3100,5200),random.Next(3,13));
        for(int i=n;i<Parts.Count;i++)Parts[i]=Parts[i] with{Y=Parts[i].Y+y-130};
    }
    internal void ReedBank(int x,int z,int dx,int dz,bool covered){
        Anchor("waterline",x,0,z,dx>0?3:dx<0?1:dz>0?2:0);
        B(-250,-520,-56,500,517,56,Tone(0x554838,random.Next(-11,9)));
        if(covered || random.Next(4)==0)return;
        int h=random.Next(113,518);
        B(-212,-476,0,random.Next(250,425),h,random.Next(134,311),Tone(0x736d56,random.Next(-21,16)),2);
        if(random.Next(5)>0)return;
        for(int i=0;i<5;i++)B(-202+i*64,h-476,11+random.Next(81),28,random.Next(211,647),33,Tone(0x61713a,7*i));
    }
    internal static KyotoKitchen Footbridges(){
        var q=Blank();
        foreach(var (x,a,b) in TownLandscape.Spans){
            q.Anchor("stream-crossing",(int)Round(x*1000),0,a*1000);
            int length=(b-a)*1000;
            foreach(int u in new[]{-1770,-640,640,1770})q.B(u-69,-244,0,138,187,length,walnut);
            for(int z=0;z<length;z+=200){
                uint plank=Tone(0x9b714a,q.random.Next(-16,16));
                q.B(-2000,-57,z+1,4000,57,198,plank);
                foreach(int u in new[]{-1790,1740})q.B(u,0,z+72,33,4,31,iron);
                for(int k=0;k<5;k++)q.B(-1640+k*664+q.random.Next(230),0,z+q.random.Next(14,155),q.random.Next(167,406),3,10,Tone(plank,-15));
            }
            foreach(int u in new[]{-1890,1890}){
                int posts=(b-a+1)/2;
                for(int k=0;k<=posts;k++){
                    int z=130+k*(length-260)/posts;
                    q.B(u-82,-99,z-80,164,1130,160,bark);
                    q.B(u-94,1031,z-91,188,82,182,patina,2);
                    q.B(u-59,1113,z-57,118,29,114,brass,2);
                }
                foreach(int y in new[]{293,571,871})q.B(u-46,y,61,92,91,length-122,y==871?cedar:walnut);
            }
        }
        return q;
    }
}
