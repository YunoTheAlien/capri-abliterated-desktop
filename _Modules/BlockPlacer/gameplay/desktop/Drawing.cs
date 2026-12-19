using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// One indexed WPF surface per object. Texels at the centre of each palette tile keep colours
// separate at edges. The same frozen geometry can be used in the world, hotbar and menus.
internal static class Drawing
{
    public static MatrixTransform3D Transform(Matrix4x4 m)=>new(Matrix(m));
    public static Matrix3D Matrix(Matrix4x4 m)=>new(
        m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
        m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44);

    public static GeometryModel3D Model(Mesh mesh)
    {
        var palette=new Dictionary<uint,int>();
        foreach(var v in mesh.Vertices.Span)palette.TryAdd(v.Argb,palette.Count);
        int side=(int)Math.Ceiling(Math.Sqrt(palette.Count)),size=side*8;
        var pixels=new int[size*size];
        foreach(var (key,index) in palette){
            for(int y=0;y<8;y++)Array.Fill(pixels,(int)(key|0xff000000),((index/side)*8+y)*size+index%side*8,8);
        }
        var image=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,4*size);
        var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,size,size)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        var geometry=new MeshGeometry3D();
        int n=0;
        foreach(var v in mesh.Vertices.Span){
            var p=v.Position;
            var normal=v.Normal;
            geometry.Positions.Add(new(p.X,p.Y,p.Z));
            geometry.Normals.Add(new(normal.X,normal.Y,normal.Z));
            int cell=palette[v.Argb],corner=n++%4;
            geometry.TextureCoordinates.Add(new((cell%side+(corner is 1 or 2?.65:.35))/side,
                (cell/side+(corner>=2?.65:.35))/side));
        }
        geometry.TriangleIndices=new Int32Collection(mesh.Indices.ToArray());
        var model=new GeometryModel3D(geometry,new DiffuseMaterial(brush));
        model.Freeze();
        return model;
    }

    public static Model3DGroup Light()
    {
        var lights=new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(119,118,133)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(168,157,123),new Vector3D(.6,-1,-.55)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(58,73,103),new Vector3D(-.4,-.35,1)));
        lights.Freeze();
        return lights;
    }
}
