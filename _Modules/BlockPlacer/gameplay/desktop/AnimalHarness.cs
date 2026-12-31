using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// The guide baker stores each point once, in millionths of a block in the
// adult bind pose. A face is a palette index and four point indices.
static class AnimalHarness
{
    sealed record Pattern(int[] Colours,int[] Points,int[] Faces);
    static readonly Lazy<Dictionary<string,Pattern>> patterns=new(()=>{
        using var file=typeof(AnimalHarness).Assembly.GetManifestResourceStream("AnimalHarness.json")!;
        return JsonSerializer.Deserialize<Dictionary<string,Pattern>>(file)!;
    });

    // Append only. The index is the saved visual choice, independent of Body.
    internal sealed record Skin(string Name,int Icon,int Lining,int Buckle,int Pin);
    internal static readonly List<Skin> Skins=[
        new("Base",0,0,0,0),new("Leather",1,0xA96035,0xC48536,0xFFDA81),
        new("Iron grey",2,0x78818E,0xADB8C4,0xEAF1FA),new("Forest",5,0x617D3D,0xA7BC6F,0xE4F1BC)
    ];

    internal static bool Fits(Species kind)=>kind is Species.Stag or Species.Goat or Species.Moose or
        Species.Zebra or Species.Elephant or Species.Boar or Species.Wolf or Species.Bison or Species.Mammoth;

    internal static void Attach(LandView.Joint[] rig,Species kind,bool basin,bool merged,TameLook look){
        var pattern=patterns.Value[kind+(basin?"-Basin":"-River")];
        int index=merged?0:Array.FindIndex(rig,j=>j.Name=="Spine");
        var spine=rig[index];
        var group=new Model3DGroup{Children={spine.Mesh}};
        var meshes=pattern.Colours.Select(_=>new MeshGeometry3D()).ToArray();
        Point3D Point(int i){
            int p=i*3;
            return new(pattern.Points[p]*1e-6,pattern.Points[p+1]*1e-6,pattern.Points[p+2]*1e-6);
        }
        var f=pattern.Faces;
        for(int i=0;i<f.Length;i+=5){
            var mesh=meshes[f[i]];
            int start=mesh.Positions.Count;
            for(int j=1;j<=4;j++)mesh.Positions.Add(Point(f[i+j]));
            var indices=mesh.TriangleIndices;
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);
            indices.Add(start);indices.Add(start+2);indices.Add(start+3);
        }
        for(int i=0;i<meshes.Length;i++){
            int rgb=Finish(i,pattern.Colours[i],look);
            var colour=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            var material=new DiffuseMaterial(new SolidColorBrush(colour));
            group.Children.Add(new GeometryModel3D(meshes[i],material){BackMaterial=material});
        }
        group.Freeze();
        rig[index]=spine with {Mesh=group};
    }

    static int Finish(int ink,int original,TameLook look){
        // Preserve the leather edges and keepers. Match the lining, hardware
        // and pin highlights to the visible Body finish.
        if(look.Skin>0){
            var skin=Skins[look.Skin];
            return ink switch{2=>skin.Lining,3=>skin.Buckle,4=>skin.Pin,_=>original};
        }
        return (look[TameSlot.Body],ink) switch{
            (1,2)=>0xA96035,
            (2,2)=>0x536071,(2,3)=>0xA8B3BF,(2,4)=>0xE7EFF8,
            (3,2)=>0x975424,(3,3)=>0xF4B536,(3,4)=>0xFFECA5,
            (4,2)=>0x19597C,(4,3)=>0x43D7E7,(4,4)=>0xC9FFFF,
            _=>original
        };
    }
}
