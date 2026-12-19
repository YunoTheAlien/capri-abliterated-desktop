using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

internal static partial class ExplorerModel
{
    // Local half-extents. Keep the six lighting tiles of the original block,
    // choosing the nearest face for slopes. Sections run counterclockwise from +Z.
    static void Carve(MeshGeometry3D mesh,Explorer.Box box,int cell,int columns,int size,int tile){
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3? d=null){
            var n=Vector3.Normalize(Vector3.Cross((b-a)*box.Size,(c-a)*box.Size));
            int axis=Math.Abs(n.X)>=Math.Abs(n.Y)?0:1;
            if(Math.Abs(n.Z)>Math.Abs(n[axis]))axis=2;
            int location=cell+2*axis+(n[axis]>0?1:0);
            var normal=Vector3.TransformNormal(n,box.Pose);
            int index=mesh.Positions.Count;
            void Vertex(Vector3 v,double i,double j){
                var p=Vector3.Transform(v*box.Size*.5f,box.Pose);
                mesh.Positions.Add(new(p.X,p.Y,p.Z));
                mesh.Normals.Add(new(normal.X,normal.Y,normal.Z));
                mesh.TextureCoordinates.Add(new((location%columns*tile+1.5+i*(tile-3))/size,
                    (location/columns*tile+1.5+j*(tile-3))/size));
            }
            void Triangle(int i,int j){
                mesh.TriangleIndices.Add(index);
                mesh.TriangleIndices.Add(index+i);
                mesh.TriangleIndices.Add(index+j);
            }
            if(box.Shape==BlockShape.Chamfer && d==null){
                void Cap(Vector3 p)=>Vertex(p,.5+p.X*.6,.5+p.Y*.6);
                Cap(a);Cap(b);Cap(c);
            }else{
                Vertex(a,0,0);Vertex(b,1,0);Vertex(c,1,1);
            }
            Triangle(1,2);
            if(d is {} other){Vertex(other,0,1);Triangle(2,3);}
        }
        void Join(Vector3[] back,Vector3[] front){
            for(int i=0;i<back.Length;i++){
                int j=(i+1)%back.Length;
                Face(back[i],back[j],front[j],front[i]);
            }
        }
        if(box.Shape==BlockShape.Wedge){
            Vector3[] left=[new(-1,-1,-1),new(-1,1,-1),new(-1,-1,1)];
            var right=left.Select(v=>v with {X=1}).ToArray();
            Join(left,right);
            Face(left[2],left[1],left[0]);Face(right[0],right[1],right[2]);
        }else if(box.Shape==BlockShape.Frame){
            Vector3[] Square(float r,float z)=>[new(-r,-r,z),new(r,-r,z),new(r,r,z),new(-r,r,z)];
            var a=Square(1,-1);var b=Square(1,1);
            var c=Square(.61f,1);var d=Square(.61f,-1);
            Join(a,b);Join(b,c);Join(c,d);Join(d,a);
        }else{
            Vector3[] Rim(float r,float z){
                float w=r-.23f;
                return [new(-w,-r,z),new(w,-r,z),new(r,-w,z),new(r,w,z),
                        new(w,r,z),new(-w,r,z),new(-r,w,z),new(-r,-w,z)];
            }
            var a=Rim(.83f,-1);var b=Rim(1,-.83f);
            var c=Rim(1,.83f);var d=Rim(.83f,1);
            Join(a,b);Join(b,c);Join(c,d);
            for(int j=1;j<7;j++){
                Face(a[0],a[j+1],a[j]);Face(d[0],d[j],d[j+1]);
            }
        }
    }
}
