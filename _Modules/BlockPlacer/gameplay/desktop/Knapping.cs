using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static bool Knapping(CraftWork w)=>w.Product is FlintAxeHead or FlintPickHead;

    // Each break runs along one shoulder of the blank. Use the same vertices
    // for the recessed crack, the hammerstone and the screen-space hit test.
    internal static (int from,int to) FlakeSpan(CraftWork w,int i)=>i switch{
        0=>(0,6),1=>(6,13),
        _ when (i==3)==(w.Product==FlintAxeHead)=>(0,8),
        _=>(8,13)
    };
    internal static Point3D Fracture(CraftWork w,int i,int k){
        double x=2*k-13;
        double r=Math.Sin(w.Seed%83+2.58*k+i*7);
        double edge=Math.Abs(x);
        var (start,end)=FlakeSpan(w,i);
        double z=Math.Clamp(Math.Abs(w.Sites[i].Z)+r*.72,4.5,9.25-Math.Max(0,edge-9)*.78);
        // Branch the fault to the rim between neighbouring flakes.
        if(k==start || k==end)z=k==0?7.3:k==13?5.9:9.1;
        double h=2.65+.32*Math.Cos(k*1.45+i*4)-Math.Max(0,edge-8)*.28;
        return new(x,h,i<2?-z:z);
    }

    sealed partial class Batch
    {
        // Angular rings give the cortex an uneven shoulder and the struck
        // surface a lighter fracture plane. Also used by the ground pickup.
        public void Nodule(double x,double y,double z,double rx,double h,double rz,int seed,bool stone=false){
            const int count=9;
            Point3D P(int j,double r,double height){
                double a=(j%count)*Math.Tau/count+.19;
                r*=1+.135*Math.Sin(3*a+seed);
                return new(x+rx*r*Math.Cos(a),y+h*height,z+rz*r*Math.Sin(a));
            }
            var middle=new Point3D(x-rx*.17,y+h,z+rz*.08);
            for(int j=0;j<count;j++){
                var a=P(j,1,.35);var b=P(j+1,1,.35);
                var c=P(j,.66,.79+.075*Math.Sin(j+seed));
                var d=P(j+1,.66,.79+.075*Math.Sin((j+1)%count+seed));
                var foot=P(j,.68,0);var next=P(j+1,.68,0);
                var basePoint=new Point3D(x,y,z);
                Facet(stone?"#62442E":"#353846",a,b,next,foot);
                Facet(stone?"#C29B6C":"#575A64",foot,next,basePoint,basePoint);
                Facet(stone?j%2==0?"#B88F6B":"#917054":j%3==0?"#908675":"#61616B",a,c,d,b);
                Facet(stone?j%3==1?"#D8B78D":"#A98060":j%3==1?"#C4B69D":"#978D81",c,middle,d,d);
            }
        }

        // The head on the haft is the same mesh as the bare part. Leave the
        // heel thick enough for the socket and step down to a pale cutting edge.
        public void FlintHead(Tile part,CraftWork? work=null){
            bool axe=part==FlintAxeHead;
            int[] back=axe?[6,7,7,6,5,5,4,4,4,4,4,3,2]:[0,2,3,4,5,5,5,5,5,4,3,2,0];
            int[] front=axe?[7,9,9,8,6,5,4,3,3,3,3,3,2]:[7,6,4,3,2,2,2,2,2,3,4,6,7];
            // A single blank spans both sides of the ridge. A strike removes
            // the excess all the way to that section of the cutting profile.
            int[] roughBack=[8,10,11,11,11,10,11,10,10,10,9,8,7];
            int[] roughFront=[9,10,11,11,10,10,10,10,9,10,9,8,7];
            int Left(int i)=>work?.Left(i)??0;
            double Ridge(int k)=>Math.Min(2.8,.58+.61*(axe?k:Math.Min(k,13-k)))+.15*Math.Sin(4*k);
            double Spine(int k)=>axe?.45*Math.Sin(k*2.4):Math.Max(-1,4.5-1.8*Math.Min(k,13-k));
            for(int k=0;k<back.Length;k++){
                int x=2*k-12;
                int upper=k<6?0:1,lower=k<8?(axe?3:2):(axe?2:3);
                int top=Left(upper),bottom=Left(lower);
                double Trim(int size,int rough,int n)=>n==0?size:rough+(n-1)*1.2+.32*Math.Sin((work!.Seed%37)+k);
                double a=Trim(back[k],roughBack[k],top),b=Trim(front[k],roughFront[k],bottom);
                if(top>0)a=Math.Max(a,Math.Max(-Fracture(work!,upper,k).Z,-Fracture(work!,upper,k+1).Z)+.55);
                if(bottom>0)b=Math.Max(b,Math.Max(Fracture(work!,lower,k).Z,Fracture(work!,lower,k+1).Z)+.55);
                double height=Math.Min(Ridge(k),Ridge(k+1))*.67;
                C(k==0 || !axe && k==12?"#A4B0B8":"#343744",x,-height,(b-a)/2,2,height*2,b+a);
                var left=new Point3D(x-1,Ridge(k),Spine(k));
                var right=new Point3D(x+1,Ridge(k+1),Spine(k+1));
                void Side(int sign,double width,int remaining){
                    var l=sign<0?left:right;
                    var r=sign<0?right:left;
                    var outerL=new Point3D(l.X,height,sign*width);
                    var outerR=new Point3D(r.X,height,sign*width);
                    if(remaining>0){
                        int site=sign<0?upper:lower;
                        var u=Fracture(work!,site,sign<0?k:k+1);
                        var v=Fracture(work!,site,sign<0?k+1:k);
                        var lip=new Vector3D(0,.12,sign*.24);
                        var cut=new Vector3D(0,-.28,sign*.13);
                        var rim=new Vector3D(0,.12,sign*.39);
                        // Broken planes run down to a shadow and catch the
                        // light on the raised rind that comes away on impact.
                        Facet(k%3==0?"#62606A":"#706C69",l,r,v,v);
                        Facet(k%2==0?"#82786B":"#716B64",l,v,u,u);
                        Facet("#29222A",u,v,v+cut,u+cut);
                        Facet("#382F33",u+cut,v+cut,v+lip,u+lip);
                        Facet(k%3==0?"#C6A67E":"#E5CC9E",u+lip,v+lip,v+rim,u+rim);
                        Facet(k%2==0?"#B1997E":"#AB9278",u+rim,v+rim,outerR,outerR);
                        Facet(k%3==0?"#8F7866":"#A48B70",u+rim,outerR,outerL,outerL);
                        Facet("#4A4547",l,u,outerL,outerL);
                        Facet("#4A4547",outerR,v,r,r);
                        Facet("#4A4547",u,u+rim,outerL,outerL);
                        Facet("#4A4547",outerR,v+rim,v,v);
                        Facet("#383944",l,outerL,new(l.X,height,l.Z),new(l.X,height,l.Z));
                        Facet("#383944",r,new(r.X,height,r.Z),outerR,outerR);
                        return;
                    }
                    var p=new Point3D(l.X,height+(l.Y-height)*.82,sign*width*.68+l.Z*.32);
                    var q=new Point3D(r.X,height+(r.Y-height)*.82,sign*width*.68+r.Z*.32);
                    string body=sign<0?"#616877":"#484F60";
                    Facet(body,l,r,q,q);
                    Facet(k%3==0?body:sign<0?"#555E71":"#525969",l,q,p,p);
                    Facet(k%3==0?"#879198":"#778496",p,q,outerR,outerL);
                    Facet("#383944",l,p,outerL,outerL);
                    Facet("#383944",outerR,q,r,r);
                    Facet("#383944",l,outerL,new(l.X,height,l.Z),new(l.X,height,l.Z));
                    Facet("#383944",r,new(r.X,height,r.Z),outerR,outerR);
                }
                Side(-1,a,top);Side(1,b,bottom);
            }
        }

        public void HaftedHead(Tile kind){
            var b=new Batch();
            bool axe=kind==Hatchet;
            b.FlintHead(axe?FlintAxeHead:FlintPickHead);
            var m=Matrix3D.Identity;
            m.Rotate(new Quaternion(new(1,0,0),90));
            if(axe)m.Scale(new(.6,.65,.89));
            m.Translate(new(axe?-3.5/32:0,20.1/32,0));
            (produce??=[]).Add(new Model3DGroup{Children={b.Build().Terrain},Transform=new MatrixTransform3D(m)});
        }
    }
}
