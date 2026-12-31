using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// Build one frozen textured mesh per appearance. Bake contact shade in bind pose so
// turning the portrait costs one camera change and no light or material updates.
internal static partial class ExplorerModel
{
    static readonly Vector3[] axes=[Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ];
    readonly record struct Solid(Vector3 Size,Matrix4x4 Inverse,Vector3 Centre,Vector3 Span);
    static Solid Bounds(Explorer.Box box)
    {
        Matrix4x4.Invert(box.Pose,out var inverse);
        var half=box.Size*.5f;
        var span=Vector3.Zero;
        for(int axis=0;axis<3;axis++)
            span+=Vector3.Abs(Vector3.TransformNormal(axes[axis]*half[axis],box.Pose));
        return new(half,inverse,box.Pose.Translation,span);
    }

    // Only solid cuboids on the same joint stay fixed relative to one another.
    // Test the entire face and a thin outward slab in the neighbour's local
    // space. A frame, partial overlap or coplanar outside skin must stay visible.
    static bool Buried(Explorer.Box[] parts,Solid[] solids,int index,Vector3 mid,Vector3 u,Vector3 v,Vector3 normal){
        for(int i=0;i<parts.Length;i++){
            if(i==index || parts[i].Joint!=parts[index].Joint || parts[i].Layer!="block" ||
                parts[i].Shape!=BlockShape.Box)continue;
            var other=solids[i];
            Vector3 Local(Vector3 d)=>Vector3.Abs(Vector3.TransformNormal(d,other.Inverse));
            var span=(Local(u)+Local(v))*.5f;
            var start=Vector3.Transform(mid,other.Inverse);
            var end=start+Vector3.TransformNormal(normal*.0001f,other.Inverse);
            var limit=Vector3.Max(Vector3.Abs(start),Vector3.Abs(end))+span-other.Size;
            if(limit.X<=1e-6f && limit.Y<=1e-6f && limit.Z<=1e-6f)return true;
        }
        return false;
    }

    public static GeometryModel3D Make(IEnumerable<Explorer.Box> parts,bool finish=false)=>Bake(parts,false,finish:finish)[""];

    // Reserve the vertex buffers once for a street model. DetailShapes emits
    // three vertices per cap triangle and four per quad. Block builds can
    // discard buried faces, so leave those on the variable-size path.
    static MeshGeometry3D StreetGeometry(Explorer.Box[] boxes){
        int vertices=0,indices=0;
        foreach(var box in boxes){
            var (points,triangles)=box.Shape switch{
                BlockShape.Box=>(24,12),
                BlockShape.Wedge=>(18,8),
                BlockShape.Frame=>(64,32),
                _=>(132,60)
            };
            vertices+=points;
            indices+=triangles*3;
        }
        return new(){
            Positions=new Point3DCollection(vertices),Normals=new Vector3DCollection(vertices),
            TextureCoordinates=new PointCollection(vertices),TriangleIndices=new Int32Collection(indices)
        };
    }

    // Each joint gets an independently movable mesh. All share the single baked texture.
    public static Dictionary<string,GeometryModel3D> Bake(IEnumerable<Explorer.Box> parts,bool rigged,int selected=-1,Dictionary<string,List<int>>? ends=null,bool small=false,bool finish=false)
    {
        var boxes=parts.ToArray();
        bool street=small && !rigged && !boxes.Any(box=>box.Layer=="block");
        var solids=street?Array.Empty<Solid>():boxes.Select(Bounds).ToArray();
        var geometries=new Dictionary<string,MeshGeometry3D>();
        if(street)geometries[""]=StreetGeometry(boxes);
        ReadOnlySpan<int> quad=[0,1,2,0,2,3];
        int cell=0;
        int tile=finish?18:small?4:boxes.Length is >0 and <=16 && boxes[0].Layer=="block"?60:14;
        int columns=(int)Math.Ceiling(Math.Sqrt(boxes.Length*6)),size=tile*columns;
        var pixels=new int[size*size];
        var near=new List<Solid>();
        for(int b=0;b<boxes.Length;b++){
            var box=boxes[b];
            string id=rigged?box.Joint:"";
            if(!geometries.TryGetValue(id,out var geometry))geometries[id]=geometry=new();
            if(box.Shape!=BlockShape.Box)Carve(geometry,box,cell,columns,size,tile);
            var centre=box.Pose.Translation;
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2){
                Vector3 Edge(int k)=>Vector3.TransformNormal(axes[k]*box.Size[k],box.Pose);
                var normal=Vector3.TransformNormal(sign*axes[axis],box.Pose);
                var mid=centre+.5f*sign*Edge(axis);
                var u=Edge((axis+1)%3);
                var v=sign*Edge((axis+2)%3);
                var corner=mid-.5f*(u+v);
                int index=geometry.Positions.Count,x=(cell%columns)*tile,y=(cell/columns)*tile;
                cell++;
                if(box.Layer=="block" && box.Shape==BlockShape.Box && Buried(boxes,solids,b,mid,u,v,normal))continue;
                void Vertex(Vector3 point,int i,int j){
                    geometry.Positions.Add(new(point.X,point.Y,point.Z));
                    geometry.Normals.Add(new(normal.X,normal.Y,normal.Z));
                    geometry.TextureCoordinates.Add(new((x+1.5+i*(tile-3))/size,(y+1.5+j*(tile-3))/size));
                }
                if(box.Shape==BlockShape.Box){
                    Vertex(corner,0,0);Vertex(corner+u,1,0);Vertex(corner+u+v,1,1);Vertex(corner+v,0,1);
                    foreach(int i in quad)geometry.TriangleIndices.Add(index+i);
                }
                near.Clear();
                var span=.5f*(Vector3.Abs(u)+Vector3.Abs(v));
                for(int k=0;!small && k<solids.Length;k++){
                    if(b==k)continue;
                    var other=solids[k];
                    var dist=other.Centre-mid;
                    if(Vector3.Dot(dist,normal)+Vector3.Dot(other.Span,Vector3.Abs(normal))<.001f)continue;
                    var gap=Vector3.Abs(dist)-other.Span-span;
                    if(gap.X<.06f && gap.Y<.06f && gap.Z<.06f)near.Add(other);
                }
                var colour=box.Colour;
                float key=.90f+.22f*normal.Y-.09f*normal.X+.08f*Math.Abs(normal.Z);
                for(int j=0;j<tile;j++)for(int i=0;i<tile;i++){
                    float s=Math.Clamp((i-1f)/(tile-3),0,1),t=Math.Clamp((j-1f)/(tile-3),0,1);
                    var p=corner+u*s+v*t+normal*.008f;
                    float shade=0;
                    foreach(var other in near){
                        var delta=Vector3.Max(Vector3.Abs(Vector3.Transform(p,other.Inverse))-other.Size,Vector3.Zero);
                        shade=Math.Max(shade,1/(1+delta.LengthSquared()*2600));
                    }
                    float rim=s==0 || s==1 || t==0 || t==1?.045f:0;
                    float occlusion=box.Joint=="neck" && box.Layer==""?.16f:.41f;
                    float light=key*(1-occlusion*shade)+rim+.036f*(s+t-1);
                    if(box.Layer=="block" && colour==0xa46b3e){
                        float grain=MathF.Floor(37*t+.58f*MathF.Sin(6*s+7*t));
                        light+=.044f*MathF.Sin(grain*2.61f)+.022f*MathF.Sin(grain*35+s*7);
                    }
                    if(finish){
                        // Sample in block space. A half-height riser uses eight rows of
                        // the same course as its neighbour, never a compressed tile.
                        var sample=corner+u*((Math.Clamp(i-1,0,15)+.5f)/16)+v*((Math.Clamp(j-1,0,15)+.5f)/16);
                        static int Texel(float value)=>Math.Clamp((int)(value*16),0,15);
                        int horizontal=Texel(axis==0?sample.Z:sample.X);
                        if(axis==0 && sign>0 || axis==2 && sign<0)horizontal=15-horizontal;
                        int vertical=Texel(axis==1?sample.Z:1-sample.Y);
                        light=key*(1-.28f*shade)*FinishTone(colour,horizontal,vertical,axis);
                    }
                    int Channel(int shift)=>(int)Math.Min(255,((colour>>shift)&255)*light);
                    pixels[(y+j)*size+x+i]=b==selected && rim>0?unchecked((int)0xffffce53):unchecked((int)0xff000000)|(Channel(16)<<16)|(Channel(8)<<8)|Channel(0);
                }
            }
            if(ends!=null){
                if(!ends.TryGetValue(id,out var stops))ends[id]=stops=[];
                stops.Add(geometry.Positions.Count);
            }
        }
        var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
        var brush=new ImageBrush(bitmap){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,size,size)};
        var material=new DiffuseMaterial(brush);
        material.Freeze();
        var result=new Dictionary<string,GeometryModel3D>();
        foreach(var (id,geometry) in geometries){
            var model=new GeometryModel3D(LandView.JoinedModel(geometry,ends?.GetValueOrDefault(id)),material);
            model.Freeze();
            result.Add(id,model);
        }
        return result;
    }
}
