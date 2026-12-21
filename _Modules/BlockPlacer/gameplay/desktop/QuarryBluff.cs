using System.Windows.Media.Media3D;
using static System.Math;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLandscape
{
    void Panel(uint colour,Point3D a,Point3D b,Point3D c,Point3D d){
        var mesh=Page(colour);
        int k=mesh.Positions.Count;
        mesh.Positions.Add(a);mesh.Positions.Add(b);mesh.Positions.Add(c);mesh.Positions.Add(d);
        foreach(int i in new[]{0,1,2,0,2,3})mesh.TriangleIndices.Add(k+i);
    }
    // Stations wrap the hewn face around the end of the ridge. Heights
    // above the rail tunnel leave the original timber sets exposed.
    void QuarryBluff(){
        // Dust and worn barrow runs sit below the scattered chips on the bed.
        var grit=new Random(301);
        for(int j=0;j<49;j++)for(int i=0;i<42;i++){
            double x=-40+i*.25,z=-26+j*.22;
            double track=x+34.6+1.34*Sin(.6*z);
            double t=Abs(Abs(track)-.39);
            bool edge=i<7 || i>=38 || j<4 || j>=44;
            if(!edge && t>.16 && grit.Next(3)==0)continue;
            uint ink=edge?0x4a423au:t<.16?0x91816bu:0x706354u;
            Patch(x,-4.198,z,.249,.219,ink+0x010101u*(uint)grit.Next(13));
        }
        for(int i=0;i<120;i++){
            double x=-36.7+grit.NextDouble()*2.42,z=-23.53+grit.NextDouble()*1.44;
            Patch(x,-4.197+i*.000004,z,.117,.113,0x52473b);
        }
        (double x,double z,double toe,double top,double back)[] stations=[
            (-46,-30,-.11,.16,-35),(-44,-28.8,-.1,3.5,-35),(-42,-28.6,-.1,4.55,-36),
            (-39,-28.2,-.1,5.3,-36),(-36,-28.4,-.1,5.6,-35),(-33,-28.1,-.1,5.4,-35),
            (-30,-28.4,-.1,6.1,-36),(-28,-27.8,-.1,6.25,-36),(-27.25,-26.4,-.1,6.4,-36),
            (-27,-23.6,-.1,6.35,-36),(-26.7,-23.28,2.86,6.3,-36),(-24,-23.49,2.86,6.2,-36),
            (-21,-23.2,2.86,5.95,-36),(-20.2,-23,3.38,5.68,-36),(-19.7,-21.65,3.38,5.71,-35),
            (-17.3,-21.7,3.38,5.34,-35),(-16.9,-22.18,3.38,5.46,-35),(-16.7,-23.68,2.04,5.35,-35),
            (-15,-23.55,2.04,5.12,-35),(-13,-23.7,2.04,4.7,-35),(-11,-23.82,2.04,4.3,-34),
            (-10.27,-24,2.04,3.67,-33),(-10,-24.4,-.08,3.46,-32),(-9.68,-25.5,-.09,2.36,-31),
            (-9.54,-26.8,-.1,.14,-30)];
        uint[] bed=[0x615c58,0x807770,0x867f76,0x665f59,0x79726a,0x989087,0x736f66,0x615e53,0x727246,0x637243,0x58663c,0x555d3c,0x716854];
        Point3D[]? prev=null;
        for(int i=0;i<stations.Length;i++){
            var (x,z,low,top,back)=stations[i];
            double lip=Min(.9,(top-low)*.21);
            double[] lift=[0,.19,.245,.26,.42,.58,.62,.83,.96,1,1.02,.92,.65,0];
            double[] retreat=[0,.09,.12,.32,.28,.34,.5,.48,.72,1,1.48,2.8,4,5];
            var next=new Point3D[lift.Length];
            for(int j=0;j<next.Length;j++){
                double v=lift[j]+.024*Sin(1.32*x+.8*j)*Sin(PI*lift[j]);
                double depth=j>=11?back+(13-j)*1.39:z-lip*retreat[j]+.056*Sin(x*2+j);
                next[j]=new(x,j==13?-.082:low+(top-low)*v,depth);
                if(prev!=null && j>0){
                    if(j is 3 or 6)Panel(bed[j-1],prev[j-1],next[j-1],next[j],prev[j]);
                    else PaintQuad(j>=9?Surface.Moss:Surface.Rock,i*17+j,next[j-1],next[j],prev[j],prev[j-1]);
                    if(j==10 && i is >1 and <22){
                        var p=prev[j]+.5*(next[j]-prev[j]);
                        if(i is 3 or 6 or 10 or 12 or 16 or 19 or 21)
                            banks.CragPine((int)(p.X*1000),(int)(p.Y*1000)-117,(int)(p.Z*1000));
                        for(int k=0;k<12;k++){
                            double u=k/12d;
                            var t=prev[j]+u*(next[j]-prev[j]);
                            Tuft(t.X,t.Y-.085,t.Z,.45+.19*Sin(k+i),false);
                        }
                    }
                }
            }
            prev=next;
        }
        // Curve the exposed return down to the lane beside the stair landing.
        for(int i=0;i<10;i++){
            double a=-26+i*.52,b=a+.52;
            double Rise(double z)=>z< -24.6?3.38:z< -21.5?2.09:Max(0,(-20.8-z)*2.95);
            Point3D Rim(double z,int k)=>new(-10.05+.55*Sin(k*PI/10),Rise(z)*(1-k/6d)-.006,z);
            for(int k=0;k<6;k++)Panel(bed[1+k],Rim(a,k),Rim(b,k),Rim(b,k+1),Rim(a,k+1));
        }
    }
    // Octagonal spars, iron straps and separate rope falls. Everything here
    // is above the crib or inside the footprint of the stationary winch.
    void Rigging(){
        void Spar(Point3D a,Point3D b,double r,uint tone,int sides=8){
            var axis=b-a;axis.Normalize();
            var u=Vector3D.CrossProduct(axis,Abs(axis.Y)<.95?new(0,1,0):new(1,0,0));u.Normalize();
            var v=Vector3D.CrossProduct(axis,u);
            Vector3D Ring(int i)=>r*(Cos(i*2*PI/sides)*u+Sin(i*2*PI/sides)*v);
            for(int i=0;i<sides;i++){
                Panel(tone+0x010101u*(uint)(i%3*5),a+Ring(i),a+Ring(i+1),b+Ring(i+1),b+Ring(i));
                if(r<.07)continue;
                Panel(tone,a,a+Ring(i+1),a+Ring(i),a);
                Panel(tone,b,b+Ring(i),b+Ring(i+1),b);
            }
        }
        Point3D P(double x,double y,double z=6.11)=>new(x-43,y,z-29);
        const uint rope=0xb4935f, metal=0x413d37;
        foreach(double z in new[]{4.7,7.77})Spar(P(.65,.43,z),P(2.34,6.77),.139,0x68452e);
        var foot=P(2.34,.91);var tip=P(7.45,4.94);
        Spar(foot,tip,.174,0x865332);
        foreach(double t in new[]{.08,.49,.91,.98})
            Spar(foot+t*(tip-foot),foot+(t+.02)*(tip-foot),.193,metal);
        foreach(double z in new[]{5.99,6.23}){
            Spar(P(2.34,7.11,z),P(7.41,5.12,z),.031,metal);
            Spar(P(7.45,4.98,z),P(7.45,-1.87,z),.029,rope);
        }
        Spar(P(1.58,1.37),P(2.11,7.23),.034,rope);
        Spar(P(2.11,7.23),P(7.53,5.19),.034,rope);
        foreach(var (x,y) in new[]{(2.29,7.17),(7.45,5.03),(7.45,-1.91)}){
            Spar(P(x,y,5.93),P(x,y,6.29),.216,metal,12);
            Spar(P(x,y,5.89),P(x,y,6.33),.086,0xb9864c);
        }
        foreach(double x in new[]{6.83,8.09})foreach(double z in new[]{5.56,6.66})
            Spar(P(7.45,-1.94),P(x,-2.56,z),.037,0x8a482c);
        for(int i=0;i<16;i++){
            Point3D Rim(int k)=>P(1.58+.54*Cos(k*PI/8),1.22+.54*Sin(k*PI/8),6.89);
            Spar(Rim(i),Rim(i+1),.044,metal);
            if(i%4==0)Spar(P(1.58,1.22,6.89),Rim(i),.037,metal);
        }
    }
}
