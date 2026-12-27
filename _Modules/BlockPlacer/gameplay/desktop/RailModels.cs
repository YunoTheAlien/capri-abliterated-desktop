using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Same 32 parts per block as the station models. X follows the track;
    // Y=0 is the rail foot. Both gauges run on the same +4 wheel plane.
    readonly struct RailFrame(Vector3 point,Vector3 direction)
    {
        public readonly Vector3 Centre=point*32;
        public readonly Vector3 Side=Vector3.Normalize(new(-direction.Z,0,direction.X));
        public readonly Vector3 Along=Vector3.Normalize(direction);
        public double Yaw=>Math.Atan2(-Along.Z,Along.X)*180/Math.PI;
        public double Rise=>Math.Asin(Along.Y)*180/Math.PI;
        public Vector3 At(double x,double y,double z)=>Centre+Along*(float)x+Side*(float)z+Vector3.UnitY*(float)y;
    }

    // Isolated samples for the crafting reviewer. Call the yard's builders;
    // there is no second set of railway models to keep in sync.
    internal static Model3D RailSample(string part,bool heavy=false,string? aspect=null){
        var b=new Batch();
        void Run(Vector3 direction,bool wide){
            RailFrame Frame(float at)=>new(direction*at,direction);
            b.Span(Frame(-2),Frame(2),wide,true,true);
            for(int i=0;i<4;i++){
                var f=Frame(i-1.5f);
                b.Sleeper(f,wide,i,false);
                b.Sleeper(f,wide,i,true);
            }
        }
        switch(part){
            case "kit":b.RailKit();break;
            case "cart":b.Cart();break;
            case "pylon":b.Trestle(new(Vector3.Zero,Vector3.UnitX),-2,heavy);break;
            case "crossing":Run(Vector3.UnitX,true);Run(Vector3.UnitZ,false);break;
            case "track":Run(Vector3.UnitX,heavy);break;
            case "signal":
            case "chain":
                Run(Vector3.UnitX,heavy);
                var p=b.SignalPost(new(Vector3.Zero,Vector3.UnitX),heavy?3.15f:1.37f,heavy?3:1.5f,heavy,part=="chain")*32;
                b.SignalLens(aspect??"!FF4625",p,part=="chain" || aspect=="!FFC636"?0:aspect=="!47FF79"?-1:1);
                break;
            default:throw new ArgumentOutOfRangeException(nameof(part));
        }
        return b.Build().Terrain;
    }

    sealed partial class Batch
    {
        // Distance from centre to running surface, shared by rails, seats and wheels.
        public static int Gauge(bool heavy)=>(int)(Valley.RailOffset(heavy)*32);

        const string railBase="#252632",web="#474551",mill="#797D83",head="#C8C5AE",
            oak="#925128",endGrain="#6C3B1E",grain="#C0834C",bronze="#AD6F32";

        // Sweep each flange between shared end sections. Overlapping rectangular
        // strips leave gaps on the outside of curves and flicker on the inside.
        public void Span(RailFrame start,RailFrame end,bool heavy,bool first,bool last){
            hideTexture=true;
            void Edge(string colour,Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                var mesh=Layer(colour,0,0,0,0,out var u,out var v,out var r,out var t);
                int i=mesh.Positions.Count;
                var n=Vector3.Normalize(Vector3.Cross(b-a,d-a));
                void Vertex(Vector3 p,double x,double y){
                    mesh.Positions.Add(new(p.X/32,p.Y/32,p.Z/32));
                    mesh.Normals.Add(new(n.X,n.Y,n.Z));
                    mesh.TextureCoordinates.Add(new(x,y));
                }
                Vertex(a,u,t);Vertex(b,r,t);Vertex(c,r,v);Vertex(d,u,v);
                var tri=mesh.TriangleIndices;
                tri.Add(i);tri.Add(i+1);tri.Add(i+2);tri.Add(i);tri.Add(i+2);tri.Add(i+3);
            }
            void Bar(double z,double y,double width,double height,string side,string top,bool bottom=false){
                double l=z-width/2,r=z+width/2;
                var a=start.At(0,y,l);var b=start.At(0,y,r);
                var c=end.At(0,y,l);var d=end.At(0,y,r);
                var lift=Vector3.UnitY*(float)height;
                Edge(side,a,a+lift,c+lift,c);
                Edge(side,b,d,d+lift,b+lift);
                Edge(top,b+lift,d+lift,c+lift,a+lift);
                if(bottom)Edge(railBase,a,c,d,b);
                if(first)Edge(side,a,b,b+lift,a+lift);
                if(last)Edge(side,c,c+lift,d+lift,d);
            }

            for(int s=-1;s<=1;s+=2){
                int z=s*Gauge(heavy);
                // The sleepers sit on two continuous riveted stringers, not
                // empty air. The narrow gauge keeps a slimmer beam.
                double foot=heavy?12:7;
                Bar(z,-14,foot,1.5,web,steelRim,true);
                Bar(z,-12.5,foot*.55,6.5,railBase,railBase);
                Bar(z,-6,foot,1.5,steelRim,web);
                Bar(z,0,heavy?9:5,.9,railBase,web,true);
                Bar(z,.9,heavy?3:1.55,1.5,steelRim,mill);
                Bar(z,2.4,heavy?6:3,1.6,mill,head,true);
            }
        }

        public void Sleeper(RailFrame f,bool heavy,int index,bool detail){
            var yaw=f.Yaw;var roll=f.Rise;
            void B(string colour,double x,double y,double z,double w,double h,double d){
                var p=f.At(x,y,z);
                C(colour,p.X,p.Y,p.Z,w,h,d,0,roll,yaw);
            }
            int half=heavy?40:22,width=heavy?13:9;
            if(!detail){
                string timber=(index*13%7) switch{1 or 5=>"#804F32",0 or 4=>"#A16037",_=>oak};
                B(timber,0,-4.5,0,width,4,half*2);
                for(int s=-1;s<=1;s+=2){
                    int z=s*Gauge(heavy);
                    B(steelRim,0,-.5,z,width+1,.75,heavy?19:11);
                }
                return;
            }
            // Short cuts, not another full-size box over every board.
            int shift=index*7%5-2;
            double flip=index%2==0?1:-1;
            B(grain,-width*.30*flip,-.53,half*.22*shift,1,.17,half*(.69+.07*(index%5)));
            B(endGrain,width*.26*flip,-.53,half*.32*flip,1.25,.16,half*(.8+.14*shift));
            B(grain,width*.11*flip,-.53,-half*.49*flip,1,.15,half*(.35+.08*shift));
            for(int s=-1;s<=1;s+=2){
                int z=s*Gauge(heavy);
                // End cut, through bolt and steel band like the table's vice end.
                double band=s*(half-(heavy?5:1.75));
                B(endGrain,0,-4.55,s*half,width,4,.4);
                B(bronze,0,-4,s*(half+.22),width-1,2.8,.35);
                B(grain,shift,-3.4,s*(half+.42),width*.38,1.25,.25);
                B(web,0,-4.8,band,width+.6,4.65,heavy?4:2.5);
                B(mill,0,-3.55,band,width+1.6,2.2,2);
                B(head,0,-.15,band,2.2,.65,1.9);
                B(endGrain,width*.32*s,-.52,s*half*.29,1,.17,half*.3);
                B(grain,-width*.04*s,-.53,s*half*.47,1.3,.16,half*.16);
                foreach(int dir in new[]{-1,1}){
                    double seat=z+dir*(heavy?6.6:4.1);
                    B(railBase,0,.25,seat,width*.8,1.1,heavy?4.5:2.55);
                    B(bronze,0,1.35,seat,width*.54,.7,heavy?4:2.4);
                    B(head,0,2.05,seat,heavy?3:2,.85,heavy?3:1.75);
                }
                if(index%3==0){
                    B(steelRim,0,-13,z,width*.6,7.1,heavy?9:5.5);
                    B(bronze,0,-11,z,width*.31,3,heavy?10:6);
                }
            }
        }

        // A station still needs a transverse bearing over its chest when
        // firm ground is directly below it and the survey returns no pier.
        public void Abutment(RailFrame f,bool heavy){
            double span=heavy?68:38;
            void B(string colour,double y,double z,double w,double h,double d){
                var p=f.At(0,y,z);
                C(colour,p.X,p.Y,p.Z,w,h,d,0,0,f.Yaw);
            }
            B(railBase,-20,0,22,6,26);
            B(steelRim,-17,0,16,3,span);
            B(web,-22,0,10,5,span-4);
            B(steelRim,-24,0,13,2,span-6);
            for(int s=-1;s<=1;s+=2){
                int z=s*Gauge(heavy);
                B(bronze,-22,z,15,5,5);
                B(railBase,-14,z,5,14,heavy?14:7);
                B(mill,0,z,3,4,heavy?10:5.5);
            }
        }

        public void Trestle(RailFrame f,int bottom,bool heavy){
            double h=f.Centre.Y-bottom*32;
            if(h<=14)return;
            var yaw=f.Yaw;
            void B(string colour,double y,double z,double w,double height,double depth,double angle=0){
                var p=f.At(0,y,z);
                C(colour,p.X,p.Y,p.Z,depth,height,w,0,angle,yaw-90);
            }
            int half=heavy?36:20,foot=heavy?34:19;

            B(railBase,-17,0,14,3,half*2);
            B(steelRim,-22,0,11,5,half*2-4);
            B(web,-25,0,14,3,half*2);
            if(h<=35){
                if(h>25)B(web,-h,0,foot,h-25,foot);
                return;
            }
            B("#665955",-h,0,foot+10,7,foot+10);
            B("#95816A",-h+6,0,foot+4,4,foot+4);
            B(web,-h+10,0,foot,h-35,foot);
            for(int s=-1;s<=1;s+=2){
                double k=s*(foot*.5-2);
                B(steelRim,-h+8,k,foot+3,h-28,5);
                B(bronze,-23,s*(half-5),16,7,3);
                if(h<44)continue;
                double dz=half-foot*.46-4,dy=Math.Min(h-36,heavy?42:16);
                double angle=s*Math.Atan2(dy,dz)*180/Math.PI;
                B(oak,-26-dy*.5,s*(half-4-dz*.5),7,8,Math.Sqrt(dy*dy+dz*dz)+4,angle);
                B(bronze,-25,s*(half-6),15,4,7);
            }
            for(double y=-28;y>-h+9;y-=92){
                B(railBase,y,0,foot+5,6,foot+5);
                B(bronze,y+2,0,foot+6,2,foot+6);
            }
        }

        // The mast and dark lenses stay fixed. Only the lit face changes.
        public Vector3 SignalPost(RailFrame f,float offset,float height,bool heavy=false,bool chain=false){
            double side=offset*32,h=height*32,arm=side-Gauge(heavy);
            var yaw=f.Yaw;
            void B(string colour,double x,double y,double z,double w,double a,double d){
                var p=f.At(x,y,side+z);
                C(colour,p.X,p.Y,p.Z,w,a,d,0,0,yaw);
            }
            B(web,0,-12,-arm/2,9,6,arm+11);
            B(bronze,0,-7,-arm/2,10,1.4,arm+13);
            B(railBase,0,-6,-arm,8,6,8);
            B(railBase,0,-6,0,12,8,12);
            B(mill,0,2,0,5,h,5);
            B(web,0,2,0,6,h-3,3);
            B("#D7C49C",0,3,0,11,15,11);
            B(steelRim,0,16,0,12,1.5,12);
            for(int s=-1;s<=1;s+=2){
                B(bronze,s*5,5,0,1.5,10,12);
                for(int i=0;i<3;i++){
                    B(railBase,0,7+i*2.5,s*5.5,7,1.25,.4);
                    B(railBase,s*5.6,7+i*2.5,0,.4,1.25,7);
                }
            }
            foreach(double y in new[]{1,17,h-7}){
                B(railBase,0,y,0,8,4,8);
                B(lightEdge,0,y+1,0,9,1.65,9);
            }
            double middle=h+(chain?6:-4),span=chain?0:14;
            B(web,0,middle-span-9,0,13,span*2+18,18);
            B(railBase,-6,middle-span-8,0,5,span*2+16,17);
            B(bronze,0,middle-span-10,0,15,2,19);
            B(railBase,-3,middle+span+8,0,22,2,20);
            B(mill,-3,middle+span+10,0,20,1.5,18);
            for(int i=chain?0:-1;i<=(chain?0:1);i++){
                double y=middle+i*14;
                B("#161C21",-8,y-6,0,3,12,13);
                string tint=chain?"#233137":i==1?"#51272A":i==0?"#50422A":"#163D36";
                B(tint,-10,y-5,0,2,10,7);
                B(tint,-10,y-3.5,0,2,7,10);
                B(railBase,-11,y+5.5,0,9,1.5,15);
                for(int s=-1;s<=1;s+=2)B(steelRim,-9,y+2,s*7,6,4,1);
            }
            return f.At(-11,middle,side)/32;
        }

        public void SignalLens(string colour,Vector3 point,int level){
            if(colour.StartsWith('!'))colour="opaque"+colour;
            float y=point.Y+level*14;
            C(colour,point.X,y-5,point.Z,2.6,10,7);
            C(colour,point.X,y-3.5,point.Z,2.7,7,10);
        }


        public void RailKit(){
            RailFrame At(float x)=>new(new Vector3(x,.41f,.5f),Vector3.UnitX);
            Span(At(-.08f),At(1.08f),false,true,true);
            for(int i=0;i<2;i++){
                var frame=At(.2f+.6f*i);
                Sleeper(frame,false,i,false);
                Sleeper(frame,false,i,true);
            }
        }
    }
}
