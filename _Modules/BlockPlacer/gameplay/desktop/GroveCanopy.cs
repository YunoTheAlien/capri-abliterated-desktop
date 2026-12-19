using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly ModelVisual3D mist=new();
    readonly MatrixTransform3D mistPose=new();
    bool emberMist,darkMist;
    // A few depth-tested, camera-facing layers give the tunnels a distance
    // cue. No particle systems or local lights per block.
    void GroveMist(){
        if(camera.Position.Y>=-3 || !land.CrystalZone && !land.AtGroves((int)Math.Floor(camera.Position.Y))){
            mist.Content=null;return;
        }
        if(mist.Content==null){
            var layers=new Model3DGroup();
            foreach(int depth in new[]{64,50,38,28,19,12}){
                var mesh=new MeshGeometry3D{
                    Positions=new(){new(-depth,-depth,depth),new(depth,-depth,depth),new(depth,depth,depth),new(-depth,depth,depth)},
                    TriangleIndices=new(){0,2,1,0,3,2}
                };
                byte alpha=(byte)(depth<20?12:58);
                var colour=darkMist?Color.FromArgb(alpha,3,3,9):
                    emberMist?Color.FromArgb(alpha,42,18,26):Color.FromArgb(alpha,26,31,77);
                var mat=new EmissiveMaterial(new SolidColorBrush(colour));
                layers.Children.Add(new GeometryModel3D(mesh,mat){BackMaterial=mat});
            }
            layers.Freeze();mist.Content=layers;mist.Transform=mistPose;
        }
        var d=camera.LookDirection;d.Normalize();
        var right=Vector3D.CrossProduct(new(0,1,0),d);right.Normalize();
        var up=Vector3D.CrossProduct(d,right);
        var p=camera.Position;
        mistPose.Matrix=new(right.X,right.Y,right.Z,0,up.X,up.Y,up.Z,0,d.X,d.Y,d.Z,0,p.X,p.Y,p.Z,1);
    }
    sealed partial class Batch
    {
        // A small cutout angles away from the crown. It is part of the static
        // canopy mesh, sharing a material with all other tips in this region.
        public void Frond(Tile tile,int face,int x,int y,int z,bool lower,bool upper){
            int seed=unchecked(x*37+z*79+y*13+face*7)&31;
            if(seed%4==0)return;
            string name=tile switch{StarLeaves=>"spray-leaf",Aspen=>"spray-aspen",_=>"spray-leaves"};
            var mesh=Layer(name,face,x,y,z,out _,out _,out _,out _);
            int i=mesh.Positions.Count;
            var side=sides[face];
            var outwards=new Vector3D(side.X,0,side.Z);
            var across=new Vector3D(side.Z,0,-side.X);
            bool rise=upper && (!lower || (seed&4)!=0);
            double size=.54+.055*(seed%7);
            double start=rise?.76:lower?.33+.035*(seed%5):.9;
            var root=new Point3D(x+.5,y+start,z+.5)+outwards*.44+across*((seed%9-4)*.06);
            var tip=root+outwards*(.24+.025*(seed%8))+new Vector3D(0,(rise?.72:-.92)*size,0);
            var half=across*(size*.56);
            mesh.Positions.Add(tip-half);mesh.Positions.Add(tip+half);
            mesh.Positions.Add(root+half);mesh.Positions.Add(root-half);
            for(int j=0;j<4;j++)mesh.Normals.Add(outwards);
            // Inset the UVs to keep the solid root from wrapping onto the
            // transparent fringe after the image is filtered at a distance.
            double flip=(seed&1)==0?.04:.96;
            mesh.TextureCoordinates.Add(new(flip,.94));mesh.TextureCoordinates.Add(new(1-flip,.94));
            mesh.TextureCoordinates.Add(new(1-flip,.04));mesh.TextureCoordinates.Add(new(flip,.04));
            var indices=mesh.TriangleIndices;
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        // Match every ring by column position alone. Chunk boundaries, edits
        // and vertical stacking must never change the rotation of a join.
        public void Column(int x,int y,int z,bool cap,bool bottom,bool lid){
            int seed=unchecked(x*43+z*71)&15;
            var mesh=Layer("grove-prism",0,x,y,z,out _,out var v,out _,out _);
            // A thin kite section with a sharp ridge, varying the long axis
            // and tip direction separately. No cylindrical cross sections.
            int lean=(seed&1)==0?1:-1;
            double width=.78+.03*(seed%7);
            double depth=.54+.085*((seed>>1)%5);
            Point3D Corner(int i,double h){
                (double dx,double dz)=(i&3) switch{
                    0=>(.49,-.26*lean),1=>(.17*lean,.47),
                    2=>(-.49,.26*lean),_=>(-.07*lean,-.44)
                };
                return new(x+.5+width*dx,y+h,z+.5+depth*dz);
            }
            double Cut(int i)=>!cap?1:((i+seed)&3) switch{0=>.64,1=>.16,2=>.015,_=>.28};
            var apex=new Point3D(x+.5+lean*(.27+.055*(seed%4)),y+1,z+.5+((seed&2)==0?.26:-.31));
            void Plane(Point3D a,Point3D b,Point3D c,Point3D? d,double u,double w){
                int start=mesh.Positions.Count;
                var normal=Vector3D.CrossProduct(b-a,c-a);normal.Normalize();
                void Vertex(Point3D p,double s){
                    mesh.Positions.Add(p);mesh.Normals.Add(normal);
                    mesh.TextureCoordinates.Add(new(s/256,v+(1-(p.Y-y))/8));
                }
                Vertex(a,u);Vertex(b,d==null?31:u);Vertex(c,w);
                mesh.TriangleIndices.Add(start);mesh.TriangleIndices.Add(start+1);mesh.TriangleIndices.Add(start+2);
                if(d is {} far){
                    Vertex(far,w);
                    mesh.TriangleIndices.Add(start+2);mesh.TriangleIndices.Add(start+1);mesh.TriangleIndices.Add(start+3);
                }
            }
            for(int i=0;i<4;i++){
                var a=Corner(i,0);var b=Corner(i+1,0);
                var c=Corner(i,Cut(i));var d=Corner(i+1,Cut(i+1));
                double shade=i switch{0=>18,1=>3,2=>14,_=>6};
                Plane(a,c,b,d,shade,shade+9);
                if(cap)Plane(c,apex,d,null,shade+8,shade+12);
                else if(lid)Plane(c,new(x+.5,y+1,z+.5),d,null,shade,shade+9);
                if(bottom)Plane(b,new(x+.5,y,z+.5),a,null,shade,shade+9);
            }
        }
        void CaveDetail(Tile kind,int x,int y,int z){
            int seed=unchecked(x*37+z*29+y*13)&15;
            void Box(string c,int a,int h,int b,int w,int r,int d)=>Part(x,y,z,c,a,h,b,w,r,d);
            if(kind==Lightvine){
                int u=8+(unchecked(x*27+z*17)&15);
                Box("#176174",u,0,12,2,32,2);
                Box("!187587",u+1,0,13,1,32,1);
                for(int i=0;i<3;i++){
                    int side=(i+seed)%2==0?-1:1;
                    int h=3+9*i;
                    Box(i==0?"#23636B":"#219997",u+side*3-2,h,11,6,7,4);
                    Box(i==1 && seed%4==0?"!FFAA52":"!42DBBA",u+side*5-1,h-2,12,3,4,3);
                }
                return;
            }
            if(kind==GlowFern){
                for(int i=0;i<6;i++){
                    int a=3+(i*13+seed)%23,b=4+(i*7+seed)%22,h=5+(i*5+seed)%12;
                    Box("#12605A",a,0,b,3,h,3);Box("#16898A",a-2,h/2,b,2,5,3);
                    Box(i==1?"!B583EF":"!3DCBB2",a,h,b,3,3,3);
                }
                return;
            }
            // Four sloping planes meet at a point. Colour bands follow the
            // faces so that a tip stays readable from every direction.
            void Spike(double a,double b,double height,double r,double lean){
                Point3D Pt(int i,double h,double size)=>
                    new(x+a+lean*h+size*Math.Cos(i*Math.Tau/4),y+h,z+b+size*Math.Sin(i*Math.Tau/4));
                for(int i=0;i<4;i++){
                    var one=Pt(i,0,r);var two=Pt(i+1,0,r);
                    var three=Pt(i,height*.65,r*.9);var four=Pt(i+1,height*.65,r*.9);
                    var top=Pt(i,height,0);
                    void FacePoint(string colour,Point3D p,Point3D q,Point3D s){
                        var mesh=Layer(colour,0,x,y,z,out _,out _,out _,out _);
                        int at=mesh.Positions.Count;
                        var normal=Vector3D.CrossProduct(q-p,s-p);normal.Normalize();
                        mesh.Positions.Add(p);mesh.Positions.Add(q);mesh.Positions.Add(s);
                        mesh.Normals.Add(normal);mesh.Normals.Add(normal);mesh.Normals.Add(normal);
                        mesh.TextureCoordinates.Add(new(0,0));mesh.TextureCoordinates.Add(new(1,0));mesh.TextureCoordinates.Add(new(.5,1));
                        mesh.TriangleIndices.Add(at);mesh.TriangleIndices.Add(at+1);mesh.TriangleIndices.Add(at+2);
                    }
                    string hue=i switch{0=>"!1878F3",1=>"!263EBB",2=>"!15B6DE",_=>"!3465D4"};
                    FacePoint(hue,one,three,two);FacePoint(hue,two,three,four);
                    FacePoint(i%2==0?"!70FAFF":"!318DEF",three,top,four);
                }
            }
            if(kind==PrismTip)Column(x,y,z,true,true,false);
            else if(kind==StarQuartz){
                Spike(.48,.45,.95,.21,.03);
                Spike(.74,.59,.56+seed*.013,.15,.13);
                Spike(.23,.48,.43,.13,-.17);
            }
            else{
                Spike(.47,.42,1,.23,.08);Spike(.7,.62,.69,.18,.16);Spike(.25,.65,.53,.14,-.14);
            }
        }
    }
}
