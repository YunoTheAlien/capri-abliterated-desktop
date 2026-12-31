using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly ModelVisual3D mist=new();
    readonly MatrixTransform3D mistPose=new();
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
                mesh.Freeze();
                var mat=new EmissiveMaterial(mistTint){Color=Color.FromArgb(alpha,255,255,255)};
                layers.Children.Add(new GeometryModel3D(mesh,mat){BackMaterial=mat});
            }
            mist.Content=layers;mist.Transform=mistPose;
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
            var mesh=Layer(bottom?"grove-root":"grove-prism",0,x,y,z,out _,out _,out _,out _);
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
            void Plane(Point3D a,Point3D b,Point3D c,Point3D? d){
                int start=mesh.Positions.Count;
                var normal=Vector3D.CrossProduct(b-a,c-a);normal.Normalize();
                void Vertex(Point3D p,double s){
                    mesh.Positions.Add(p);mesh.Normals.Add(normal);
                    mesh.TextureCoordinates.Add(new(s,1-(p.Y-y)));
                }
                Vertex(a,0);Vertex(b,d==null?.5:0);Vertex(c,1);
                mesh.TriangleIndices.Add(start);mesh.TriangleIndices.Add(start+1);mesh.TriangleIndices.Add(start+2);
                if(d is {} far){
                    Vertex(far,1);
                    mesh.TriangleIndices.Add(start+2);mesh.TriangleIndices.Add(start+1);mesh.TriangleIndices.Add(start+3);
                }
            }
            for(int i=0;i<4;i++){
                var a=Corner(i,0);var b=Corner(i+1,0);
                var c=Corner(i,Cut(i));var d=Corner(i+1,Cut(i+1));
                Plane(a,c,b,d);
                if(cap)Plane(c,apex,d,null);
                else if(lid)Plane(c,new(x+.5,y+1,z+.5),d,null);
                if(bottom)Plane(b,new(x+.5,y,z+.5),a,null);
            }
        }
        public void CaveDetail(Tile kind,int x,int y,int z){
            int seed=unchecked(x*37+z*29+y*13)&15;
            void Box(string c,int a,int h,int b,int w,int r,int d)=>Part(x,y,z,c,a,h,b,w,r,d);
            if(kind is Lightvine or JungleVine){Vine(x,y,z,kind==JungleVine);return;}
            if(kind==GlowFern){
                var fern=PlantRamp("plant-glow-fern");
                for(int i=0;i<6;i++){
                    int a=3+(i*13+seed)%23,b=4+(i*7+seed)%22,h=5+(i*5+seed)%12;
                    Box(fern[i%3],a,0,b,3,h,3);Box(fern[3+i%2],a-2,h/2,b,2,5,3);
                    Box(fern[i==1?6:5],a,h,b,3,3,3);
                }
                return;
            }
            // Join both triangles along the same facet. The shaft and its
            // angled crown share the mineral grain at the shoulder.
            void Spike(double a,double b,double height,double r,double lean,double bend=0){
                Point3D Pt(int i,double h,double size)=>
                    new(x+a+lean*h+size*Math.Cos(i*Math.Tau/4),y+h,z+b+bend*h+size*Math.Sin(i*Math.Tau/4));
                for(int i=0;i<4;i++){
                    var one=Pt(i,0,r);var two=Pt(i+1,0,r);
                    Point3D Shoulder(int k)=>kind==StarShard
                        ?Pt(k,height*((k&3) switch{0=>.51,1=>.75,2=>.61,_=>.58}),r*.83)
                        :Pt(k,height*.65,r*.9);
                    var three=Shoulder(i);var four=Shoulder(i+1);
                    var top=Pt(i,height,0);
                    void FacePoint(string colour,Point3D p,Point3D q,Point3D s,
                        System.Windows.Point u,System.Windows.Point v,System.Windows.Point w){
                        var mesh=Layer(kind is StarShard or StarQuartz?QuartzFaces:"opaque"+colour,0,x,y,z,out _,out _,out _,out _);
                        int at=mesh.Positions.Count;
                        var normal=Vector3D.CrossProduct(q-p,s-p);normal.Normalize();
                        mesh.Positions.Add(p);mesh.Positions.Add(q);mesh.Positions.Add(s);
                        mesh.Normals.Add(normal);mesh.Normals.Add(normal);mesh.Normals.Add(normal);
                        mesh.TextureCoordinates.Add(u);mesh.TextureCoordinates.Add(v);mesh.TextureCoordinates.Add(w);
                        mesh.TriangleIndices.Add(at);mesh.TriangleIndices.Add(at+1);mesh.TriangleIndices.Add(at+2);
                    }
                    string hue=i switch{0=>"!1878F3",1=>"!263EBB",2=>"!15B6DE",_=>"!3465D4"};
                    double u=(i+((seed+(int)(a*10))&1)*4)/8d;
                    double l=u+.5/128,rim=u+15.5/128;
                    FacePoint(hue,one,three,two,new(l,1),new(l,.33),new(rim,1));
                    FacePoint(hue,two,three,four,new(rim,1),new(l,.33),new(rim,.33));
                    FacePoint(i%2==0?"!70FAFF":"!318DEF",three,top,four,new(l,.33),new((l+rim)*.5,0),new(rim,.33));
                }
            }
            if(kind==StarShard){
                Spike(-.09,-.10,.83,.18,.34,-.09);
                Spike(-.10,.08,.61,.145,-.42,.03);
                Spike(.06,.12,.37,.13,.73,.19);
            }
            else if(kind==PrismTip)Column(x,y,z,true,true,false);
            else{
                bool quartz=kind==StarQuartz;
                var roots=quartz?quartzRoots:prismRoots;
                void Sprout(int i,double height,double lean){
                    var root=roots[i];
                    Spike(root.X,root.Z,height,root.Radius,lean);
                }
                Sprout(0,quartz?.95:1,quartz?.03:.08);
                Sprout(1,quartz?.56+seed*.013:.69,quartz?.13:.16);
                Sprout(2,quartz?.43:.53,quartz?-.17:-.14);
            }
        }
    }
}
