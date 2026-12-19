using System.IO.Compression;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Exported from the full drawing grid. Keep the same frozen mesh for placed
    // stations, inventory art and the finished object in the work camera.
    static readonly Lazy<Dictionary<string,Model3D>> stock=new(()=>{
        using var file=typeof(LandView).Assembly.GetManifestResourceStream("StationStock.gz")!;
        using var gzip=new GZipStream(file,CompressionMode.Decompress);
        return JsonSerializer.Deserialize<Dictionary<string,double[]>>(gzip)!
            .ToDictionary(row=>row.Key,row=>StockModel(row.Value));
    });
    internal static string? StockName(Tile tile)=>tile switch{
        TripHammer=>"waterwheel_trip_hammer",Wheel3 or Wheel5 or Wheel7 or Watermill=>"watermill",DoubleBellows=>"double_bellows",WoodGear=>"large_gear_study",IronGear or CastGear=>"gear_study",
        Anvil=>"anvil",Table=>"table",Chest=>"wood_chest",Spot=>"stone_spot",Oven=>"oven",
        ComputerCase=>"computer_case",GraphicsCard=>"gpu_card",BlankBoard=>"circuit_board",
        CopperWire=>"metal_wire",MagiChip=>"magi_chip",Crucible=>"crucible",_=>null
    };
    internal static Viewport3D StockIcon(string name,int size,bool cast=false){
        var model=stock.Value[name];var b=model.Bounds;
        var mid=new Point3D(b.X+b.SizeX/2,b.Y+b.SizeY/2,b.Z+b.SizeZ/2);
        var dir=cast?new Vector3D(2,-1.2,-5):new Vector3D(-2,-2.6,-4);
        var v=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false,
            Camera=new OrthographicCamera(mid-dir,dir,new(0,1,0),Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ))*1.65)};
        Light(v);v.Children.Add(new ModelVisual3D{Content=model});
        return v;
    }
    static ToolShape SmithingTool(){
        var move=new Transform3DGroup();
        move.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),180)));
        move.Children.Add(new TranslateTransform3D(0,10d/32,0));
        var shape=new Model3DGroup{Children={stock.Value["held_cross_peen_hammer"]},Transform=move};
        shape.Freeze();
        return new(shape,null,new(-8.75f/32,20.8f/32,0));
    }
    sealed partial class Batch
    {
        void Station(Tile tile,int x,int y,int z){
            var instance=new Model3DGroup{Children={stock.Value[StockName(tile)!]},Transform=new TranslateTransform3D(x,y,z)};
            (produce??=[]).Add(instance);
        }
    }
}
