using System.Windows.Media.Media3D;
using static System.Math;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Crown is a model study only. It has no world id, recipe or inventory.
    internal enum SoulShape { Crown, Orrery, Lantern }
    internal static Model3D SoulPreview(SoulShape form,bool active){
        var batch=new Batch();
        batch.SoulDevice(form,0,0,0,active);
        return batch.Build().Terrain;
    }

    sealed partial class Batch
    {
        // All coordinates are in 32nds. The largest orbit and finial stay inside the cell.
        public void SoulDevice(SoulShape form,int x,int y,int z,bool active){
            const string slate="#373A46",edge="#565765",deep="#181D29",ink="#202431",
                gold="#BF8B43",shine="#F1CA70",bronze="#80512B",mint="!78FFE6",ice="!D7FFFB";
            var o=new Point3D(x*32d+16,y*32d,z*32d+16);
            Vector3D up=new(0,1,0),right=new(1,0,0),front=new(0,0,1);
            Vector3D Rad(double a)=>new(Sin(a),0,Cos(a));
            Point3D At(double a,double r,double h)=>o+Rad(a)*r+up*h;
            void Face(string c,Point3D p,Point3D q,Point3D s,Point3D t)=>Facet(c,p,q,s,t);
            // A closed profile along a ring. The axes also support tilted brass hoops.
            void Turn(Point3D centre,Vector3D u,Vector3D v,int n,params (double R,double H,string Finish)[] profile){
                var axis=Vector3D.CrossProduct(u,v);
                for(int i=0;i<n;i++){
                    Vector3D Ray(int j)=>u*Cos(Tau*(j-.5)/n)+v*Sin(Tau*(j-.5)/n);
                    var a=Ray(i);var b=Ray(i+1);
                    Point3D P(int j,Vector3D ray)=>centre+ray*profile[j].R+axis*profile[j].H;
                    for(int j=1;j<profile.Length;j++){
                        var c=profile[j].Finish;
                        if(profile[j-1].R==0){
                            var point=P(j-1,a);
                            Face(c,point,P(j,b),P(j,a),P(j,a));
                        }else Face(c,P(j-1,a),P(j-1,b),P(j,b),P(j,a));
                    }
                }
            }
            void Body(params (double R,double H,string Finish)[] profile)=>Turn(o,front,right,10,profile);
            // Closed tapered strokes for filigree, curved uprights, runes and trails.
            void Stroke(Point3D a,Point3D b,double w,double end,string c,int sides=4){
                var dir=b-a;dir.Normalize();
                var u=Vector3D.CrossProduct(dir,Abs(dir.Y)>.93?front:up);u.Normalize();
                var v=Vector3D.CrossProduct(dir,u);
                Turn(a,u,v,sides,(0,0,c),(w,0,c),(end,(b-a).Length,c),(0,(b-a).Length,c));
            }
            void Gem(Point3D p,double r,double h,bool violet=false){
                string[] cuts=violet?["#7958BD","!C195FF","#543696","#A478DC","!DAC3FF","#7243AB"]:
                    ["#188D90","!67EED6","#126476","#44C9B1","!A4FFDE","#209E99"];
                Point3D Belt(int i,bool high)=>p+Rad(i*Tau/6+.2)*(r*(high?.86:1))+up*((high?.23:-.18)*h);
                var top=p+up*h*.55;var tip=p-up*h*.45;
                for(int i=0;i<6;i++){
                    var a=Belt(i,false);var b=Belt(i+1,false);var d=Belt(i,true);var e=Belt(i+1,true);
                    Face(cuts[(i+2)%6],tip,b,a,a);
                    Face(cuts[i],a,b,e,d);
                    Face(i==0?ice:cuts[(i+1)%6],d,e,top,top);
                }
            }

            // Layered basalt, rubbed brass bevels, and ten separate inset lancet panels.
            Body((0,.03,deep),(12,.03,deep),(12.4,.42,slate),(12.4,1.03,deep),(11.9,1.42,edge),
                (11.1,1.42,slate),(10.7,1.72,shine),(10.7,1.97,gold),(10,2.15,bronze),
                (9.45,2.57,edge),(9.45,6.78,ink),(10,7,slate),(10.55,7.18,gold),
                (10.55,7.52,bronze),(10.1,7.83,shine),(9.87,8.2,edge),(8.4,8.2,slate),
                (8.1,8.34,gold),(7.83,8.34,shine),(7.52,8.1,bronze),(0,8.1,deep));
            for(int i=0;i<10;i++){
                double a=i*Tau/10;
                var side=Rad(a+PI/2);
                Point3D Panel(double w,double h,double inset=0)=>At(a,9.45*Cos(PI/10)+.025+inset,h)+side*w;
                var l=Panel(-2.18,2.7);var r=Panel(2.18,2.7);
                var s=Panel(-2.18,5.56);var t=Panel(2.18,5.56);var k=Panel(0,6.64);
                Face(deep,l,r,t,s);Face(slate,s,t,k,k);
                Stroke(l,s,.095,.095,bronze);Stroke(r,t,.095,.095,bronze);
                Stroke(s,k,.1,.1,gold);Stroke(k,t,.1,.1,gold);Stroke(l,r,.1,.1,gold);
                // A miniature recessed brass stud on every seam.
                var seam=Rad(a+PI/10);
                var pin=At(a+PI/10,9.37,4.4);
                Stroke(pin,pin+seam*.28,.32,.23,gold,6);
                Stroke(pin+seam*.28,pin+seam*.36,.13,.1,shine,6);
                void Mark(double x0,double y0,double x1,double y1)=>
                    Stroke(Panel(x0,y0,.1),Panel(x1,y1,.1),.085,.085,active?ice:mint);
                Mark(0,3.38,0,4.43);
                double sign=i%2==0?1:-1;
                Mark(0,4.43,.73*sign,5.12);Mark(.73*sign,5.12,0,5.79);
                if(i%3==0){Mark(0,5.79,-.73,5.12);Mark(-.73,5.12,0,4.43);}
                else if(i%3==1){Mark(0,5.79,0,4.43);Mark(0,4.43,-.7*sign,5.1);}
                else{Mark(0,5.79,-.68*sign,5.79);Mark(-.69*sign,3.91,.69*sign,3.91);}
            }
            void Socket(double a,double r,bool filled,bool purple,double size=1){
                var p=At(a,r,8.08);
                Turn(p,front,right,6,(1.04*size,0,bronze),(1.67*size,.52,gold),(1.7*size,1.28,bronze),
                    (1.56*size,1.55,shine),(1.28*size,1.55,gold),(1*size,.62,deep),(0,.62,ink));
                foreach(int s in new[]{-1,1}){
                    var lateral=Rad(a+PI/2)*s*size;
                    Stroke(p+lateral*1.25+up*.97,p+lateral*1.07+up*2.4,.28,.13,gold);
                }
                if(filled)Gem(p+up*(1.03+1.5*size),1.18*size,3.82*size,purple);
            }
            void Arm(double a,params (double R,double H,double W)[] path){
                var side=Rad(a+PI/2);
                for(int j=1;j<path.Length;j++){
                    Point3D P(int n,double depth,double width)=>At(a,path[n].R+depth*path[n].W,path[n].H)+side*(width*path[n].W);
                    void Strip(double d,double w,double e,double v,string c)=>
                        Face(c,P(j-1,d,w),P(j-1,e,v),P(j,e,v),P(j,d,w));
                    Strip(.6,-1,.6,1,slate);Strip(.6,1,-.6,1,bronze);Strip(-.6,1,-.6,-1,deep);Strip(-.6,-1,.6,-1,gold);
                    Strip(.62,-1,.62,-.7,gold);Strip(.62,.7,.62,1,shine);
                    Strip(.64,-.12,.64,.12,j==path.Length-1?shine:mint);
                }
            }
            // Engraved compass rose and stepped mount visible between the crystal sockets.
            for(int i=0;i<20;i++){
                double a=Tau*i/20;
                var p=At(a,8.02,8.36);
                Stroke(p,At(a,i%2==0?7.23:7.6,8.38),.085,.06,i%2==0?shine:bronze);
            }
            if(form==SoulShape.Crown){
                Body((0,8.12,deep),(4.55,8.12,bronze),(4.55,9,gold),(4,9.3,shine),(2.9,9.3,slate),(0,9.3,ink));
                for(int i=0;i<8;i++)Socket(Tau*i/8,7.17,active || i%3!=0,i%2==0,1.19);
                for(int i=0;i<4;i++)Arm(PI/8+i*PI/2,(9,7.94,1.35),(10.1,11,1.32),(10.2,14,.97),(9.25,17,.64),(7.1,19,.01));
                Gem(o+up*19.2,4.54,16.4);
            }else if(form==SoulShape.Orrery){
                Body((0,8.11,deep),(4.2,8.11,slate),(4,8.54,gold),(3.4,8.54,shine),(3,8.28,ink),(0,8.28,active?mint:slate));
                for(int i=0;i<8;i++)Socket((i+.5)*Tau/8,7.22,true,!active,.83);
                foreach(int s in new[]{-1,1}){
                    Arm(s*PI/2,(9,7.9,1.23),(9.23,11,1.13),(11.2,13.4,.98),(11.44,16.5,.79),(10,19,.04));
                }
                var core=o+up*20.9;
                void Orbit(Vector3D a,Vector3D b,double radius){
                    Turn(core,a,b,40,(radius-.51,-.38,deep),(radius+.24,-.38,bronze),(radius+.48,-.21,shine),
                        (radius+.48,.22,gold),(radius+.23,.39,shine),(radius-.51,.39,gold),(radius-.51,-.38,bronze));
                    if(active)Turn(core,a,b,40,(radius+.5,-.075,mint),(radius+.5,.075,mint));
                    for(int j=0;j<4;j++){
                        var radial=a*Cos(PI*.5*j)+b*Sin(PI*.5*j);
                        var p=core+radial*radius;
                        Stroke(p-radial*.62,p+radial*.64,.88,.88,gold,8);
                        Stroke(p+radial*.64,p+radial*.87,.65,.52,bronze,8);
                        Stroke(p+radial*.87,p+radial*.98,.37,.31,mint,6);
                    }
                }
                Orbit(Rad(PI/2-.09),up,9.47);
                Orbit(Rad(.43),Rad(.43+PI/2)*Cos(.38)+up*Sin(.38),7.92);
                Orbit(Rad(-.82),Rad(-.82+PI/2)*Cos(-.58)+up*Sin(-.58),6.48);
                Gem(core,2.97,10.6);
            }else{
                // The cap and inverted focus leave a clear sightline through the chamber.
                for(int i=0;i<3;i++)Arm(PI+(i-1)*PI/2,(9.19,7.9,1.41),(8.5,10,1.14),(8.22,20,.75),(9,22.9,.81),(8.45,25.5,.53),(6.55,27.36,.02));
                for(int i=0;i<6;i++)Socket(i*Tau/6,4.93,active || i%2==0,false,.88);
                Body((0,21.6,deep),(4.38,21.6,deep),(5.08,22.18,bronze),(5.08,22.58,gold),(4.38,22.84,shine),
                    (4.38,23.46,deep),(5.76,23.8,bronze),(6.58,24.14,gold),(6.58,24.5,shine),(5.98,24.88,gold),
                    (4.47,25.62,slate),(3.49,25.95,edge),(3.49,26.46,ink),(4.27,26.8,bronze),(4.27,27.11,shine),
                    (2.08,27.71,gold),(1.14,28,bronze),(1.14,28.47,shine),(0,31.76,gold));
                Body((0,8.11,deep),(3.15,8.11,bronze),(3.15,8.51,gold),(2.68,8.78,shine),(2.2,8.78,ink),(0,8.33,mint));
                for(int i=0;i<10;i++){
                    double a=Tau*i/10;
                    Stroke(At(a,4.42,23),At(a,4.42,23.43),.23,.23,active?mint:gold);
                    Stroke(At(a,5.72,24.98),At(a,3.5,26),.12,.09,gold);
                }
                Gem(o+up*19.85,1.76,4.9,true);
                for(int j=0;j<(active?3:1);j++){
                    // Sweep a continuous tapered ribbon. Shared cross sections prevent gaps on bends.
                    Point3D Trail(int i,int k){
                        double t=i/44d,a=2.1*j+t*Tau*1.17;
                        var centre=At(a,Sin(PI*t)*(2.08+.43*Cos(PI*t))+.06,8.54+t*9.42);
                        double width=(j==0?.44:.21)*(.08+Sin(PI*t));
                        return centre+width*(Rad(a)*Cos(Tau*k/5)+up*Sin(Tau*k/5));
                    }
                    for(int i=0;i<44;i++)for(int k=0;k<5;k++)
                        Face(j==0?k==1?ice:mint:"!28BBBE",Trail(i,k),Trail(i+1,k),Trail(i+1,k+1),Trail(i,k+1));
                }
                if(active)for(int i=0;i<21;i++)Gem(At(i*2.41,2.1+i%4,10+i*.51),.12,.42,i%5==0);
            }
        }
    }
}
