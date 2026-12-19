using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Long vertical highlights on the sheets of water. Both surfaces share
    // the same world-space UV scale as the rock in the shaft.
    static ImageBrush? fallingWater;
    static Material Spray(bool foam){
        const int n=GroveSpan*12;
        var pixels=new uint[n*n];
        var rng=new Random(foam?321:983);
        Array.Fill(pixels,foam?0xC355BAC6u:0x75377B9Au);
        for(int i=0;i<(foam?4900:1550);i++){
            int x=rng.Next(n),y=rng.Next(n);
            int len=foam?rng.Next(1,4):rng.Next(3,46);
            uint colour=rng.Next(4) switch{
                0=>0xBDD5FDFF,1=>0x9758A1BD,2=>0x9092D0D6,_=>0x8891C7CD
            };
            for(int j=0;j<len;j++){
                int a=(x+(foam?j:0))%n,b=(y+(foam?0:j))%n;
                pixels[b*n+a]=colour;
            }
        }
        var image=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
        var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new(0,0,1,1),
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new(0,0,n,n)};
        var result=new DiffuseMaterial(brush);
        if(foam)result.Freeze();
        else{
            image.Freeze();
            brush.TileMode=TileMode.Tile;
            fallingWater=brush;
        }
        return result;
    }

    readonly ModelVisual3D wellShade=new();
    // Looking down from sea level would otherwise reveal the sky colour at
    // the vertical draw limit. Only the top of the shaft needs this fade.
    void WellHaze(){
        var p=camera.Position;
        // Move one shared texture at 12 Hz near the flow. No per-block
        // updates or animation clocks running while the world is closed.
        if(fallingWater!=null && Math.Abs(p.X)<128 && p.Y>=Valley.GroveLake-20 &&
           p.Z<Valley.WellZ+96 && p.Z>Valley.WellZ-Valley.DescentLength-96){
            double offset=Environment.TickCount64/83%64/64d;
            if(fallingWater.Viewport.Y!=offset)fallingWater.Viewport=new(0,offset,1,1);
        }
        if(p.Y<0 || Math.Abs(p.X)>96 || Math.Abs(p.Z-Valley.WellZ)>96){
            wellShade.Content=null;return;
        }
        if(wellShade.Content!=null)return;
        var layers=new Model3DGroup();
        foreach(int y in new[]{-13,-3,4}){
            const int l=-25,r=26,a=Valley.WellZ+l,b=Valley.WellZ+r;
            var sheet=new MeshGeometry3D{
                Positions=new(){new(l,y,a),new(l,y,b),new(r,y,b),new(r,y,a)},
                TextureCoordinates=new(){new(0,0),new(0,1),new(1,1),new(1,0)},
                TriangleIndices=new(){0,1,2,0,2,3}};
            var brush=new RadialGradientBrush{RadiusX=.46,RadiusY=.46};
            brush.GradientStops.Add(new(y==-13?Color.FromRgb(6,14,26):Color.FromArgb(2,90,130,160),0));
            brush.GradientStops.Add(new(y==-13?Color.FromRgb(13,32,46):Color.FromArgb(33,65,129,150),.42));
            brush.GradientStops.Add(new(y==-13?Color.FromRgb(23,54,68):Color.FromArgb(100,169,220,228),.68));
            brush.GradientStops.Add(new(y==-13?Color.FromRgb(30,65,76):Colors.Transparent,1));
            layers.Children.Add(new GeometryModel3D(sheet,new DiffuseMaterial(brush)));
        }
        layers.Freeze();wellShade.Content=layers;
    }
}
