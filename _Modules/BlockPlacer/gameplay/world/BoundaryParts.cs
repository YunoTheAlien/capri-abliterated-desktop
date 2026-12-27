using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed record BoundaryChoice(string Material="oak",string Metal="iron",int Width=3,bool Panel=false,bool Plain=false,bool Tall=false,bool Inlay=false)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid=>Width is >=1 and <=4 && Material!=null && Metal!=null &&
        BoundaryParts.Materials.ContainsKey(Material) && BoundaryParts.Metals.ContainsKey(Metal);
    public BoundaryChoice For(Tile kind)=>BoundaryParts.Allows(kind,BoundaryParts.Materials[Material])?this:
        this with{Material=kind is TimberBoards or TimberLog?"oak":"siltstone"};
}
public sealed record Boundary(Cell At,Tile Kind,BoundaryChoice Choice,int Turns=0,bool Open=false,bool Inverted=false,bool Crafted=false)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Cell Across=>Turns switch{0=>new(1,0,0),1=>new(0,0,1),2=>new(-1,0,0),_=>new(0,0,-1)};
    [System.Text.Json.Serialization.JsonIgnore]
    public Cell End=>At+new Cell(Across.X*(Choice.Width+1),0,Across.Z*(Choice.Width+1));
    public bool Post(Cell p)=>At==p || Kind==Gate && End==p;
    public bool Connects(Cell p,Cell from)=>Post(p) && (Kind!=BuildingStairs || from==At+new Cell(Across.Z,0,-Across.X));
}
public readonly record struct BoundaryBox(Vector3 Min,Vector3 Size,string Skin,string Top)
{
    public DesignPart Part=>new(Min+Size/2,Size,Quaternion.Identity,0,0);
}

// Geometry and PNGs come from the same catalogue used in the terrain reviewer.
public static class BoundaryParts
{
    public static bool Supports(Tile item)=>item is Fence or Gate or TimberBoards or TimberLog or LargeBricks or BuildingStairs or BuildingSlab or StoneWall;
    public static bool Allows(Tile item,Family material)=>item switch{
        TimberBoards or TimberLog=>material.Wood,LargeBricks or StoneWall=>!material.Wood,_=>true
    };
    // Ore bricks stay in the stock so saved worlds still load them, but they are hidden.
    // Nothing should use these, village buildings included.
    public static bool Hidden(Family material)=>material.Id.EndsWith("-ore",StringComparison.Ordinal);
    public sealed record Family(string Id,string Name,bool Wood,Dictionary<string,string> Skins);
    sealed record Piece(float X,float Y,float Z,float W,float H,float D,string Skin,string Top,int Hinge);
    sealed record Stock(Family[] Materials,Dictionary<string,string[]> Metals,Dictionary<string,Piece[]> Shapes);
    static readonly Stock stock;
    public static IReadOnlyDictionary<string,Family> Materials {get;}
    public static IReadOnlyDictionary<string,string[]> Metals=>stock.Metals;
    static BoundaryParts(){
        string path=DesktopNeon.Residents.ResidentAssets.FileFor("World","BoundaryStock.gz");
        using var stream=File.Exists(path)?File.OpenRead(path):typeof(BoundaryParts).Assembly.GetManifestResourceStream("BoundaryStock.gz")!;
        using var gzip=new GZipStream(stream,CompressionMode.Decompress);
        stock=JsonSerializer.Deserialize<Stock>(gzip,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        stock.Metals["diamond"]=["317e8a","7fe6ef"];
        foreach(string finish in new[]{"wood","plain","iron"})
            stock.Shapes[finish+"slab"]=stock.Shapes[finish+"stairs"].Where(p=>p.Y+p.H<=8).ToArray();
        Materials=stock.Materials.ToDictionary(m=>m.Id);
    }
    static Piece[] Pieces(Boundary b,int mask){
        bool wood=Materials[b.Choice.Material].Wood;
        string finish=wood?"wood":b.Choice.Inlay?"iron":"plain";
        if(b.Kind==TimberBoards)return stock.Shapes["woodplanks"];
        if(b.Kind==TimberLog)return stock.Shapes["woodlog"];
        if(b.Kind==LargeBricks)return stock.Shapes[finish+"bricks"];
        if(b.Kind==BuildingStairs)return stock.Shapes[finish+"stairs"];
        if(b.Kind==BuildingSlab)return stock.Shapes[finish+"slab"];
        if(b.Kind==StoneWall)return stock.Shapes[finish+"wall"+mask];
        string kind=wood?"wood":b.Kind==Fence && b.Choice.Tall?"tall":"stone";
        string style=!wood && b.Choice.Panel?(b.Choice.Plain?"plain":"panel"):kind+"gate";
        return stock.Shapes[b.Kind==Fence?kind+mask:style+b.Choice.Width];
    }
    public static BlockDesign Icon(Tile item){
        var parts=Pieces(new(default,item,new BoundaryChoice(Width:1,Inlay:true).For(item)),item==StoneWall?2:10);
        float scale=item==Gate?1f/32:item is Fence or StoneWall?1f/24:1f/16;
        return new(parts.Select(p=>new DesignPart(new Vector3(.5f,0,.5f)+
            new Vector3(p.X+p.W/2,p.Y+p.H/2,p.Z+p.D/2)*scale,new Vector3(p.W,p.H,p.D)*scale,
            Quaternion.Identity,p.Skin switch{"bar"=>0x333841u,"trim"=>0xd9be80u,"bark"=>0x805334u,"bricks"=>0x797879u,_=>0xc49059u},0)).ToArray());
    }

    static string Paint(Boundary b,string key){
        bool plain=b.Kind==Gate && b.Choice.Panel && b.Choice.Plain;
        var finish=Metals[Materials[b.Choice.Material].Wood || plain?"iron":b.Choice.Metal];
        return key switch{
            "bar"=>"#"+finish[0],"trim"=>"#"+finish[1],_=>"yard/"+b.Choice.Material+"/"+key
        };
    }

    // Keep the smooth reveal continuous where a wall meets a gate pier.
    static bool Smooth(Boundary b,Piece p)=>b.Kind is LargeBricks or BuildingStairs or BuildingSlab or StoneWall &&
        !Materials[b.Choice.Material].Wood && b.Choice.Inlay && (p.Y==0 || p.Y>=15);

    // Use the east arm as a profile, including its finial and trim. Fit the
    // remaining pickets from the last regular upright to the near pier face.
    internal static void Join(Dictionary<Cell,List<BoundaryBox>> result,Boundary gate,Boundary fence,
                              Cell post,Cell inward,Cell side,bool bridge){
        bool wall=fence.Kind==StoneWall;
        var arm=wall?Pieces(fence,10).AsSpan():Pieces(fence,2).AsSpan(Pieces(fence,0).Length);
        var centre=new Vector3(8,0,8);
        var direction=new Vector3(-side.X,0,-side.Z);
        var edge=centre-direction*8;
        bool corner=side.X*inward.X+side.Z*inward.Z==0;
        bool timber=Materials[gate.Choice.Material].Wood;
        float inset=timber?4:.5f;
        float run=corner?8:8+inset;
        var stem=arm[^1];
        float previous=stem.X+stem.W/2-8;
        float pitch=-2*previous;
        float last=run-(Materials[fence.Choice.Material].Wood?4:2.85f);
        int count=wall?0:(int)MathF.Ceiling((last-previous)/pitch);
        foreach(var piece in arm){
            string colour=Paint(fence,Smooth(fence,piece)?"smooth":piece.Skin);
            void Add(Vector3 a,Vector3 b,float width){
                var half=new Vector3(a.X==b.X?width/2:0,0,a.Z==b.Z?width/2:0);
                var min=Vector3.Min(a,b)-half+Vector3.UnitY*piece.Y;
                var max=Vector3.Max(a,b)+half+Vector3.UnitY*(piece.Y+piece.H);
                Cut(result,post,min/16,max/16,colour,colour);
            }
            if(piece.W>piece.D){
                // Terminate a tall metal rail at its own last bar when meeting
                // a shorter timber gate. The other rails still reach the post.
                bool above=timber && piece.Y>=23;
                Add(edge,edge+direction*(above?last:run),piece.D);
                if(corner && bridge && !above)Add(centre,centre+new Vector3(inward.X,0,inward.Z)*inset,piece.D);
            }else{
                for(int i=1;i<=count;i++){
                    var point=edge+direction*(previous+(last-previous)*i/count);
                    Add(point,point,piece.W);
                }
                // A narrow wooden pier leaves another quarter block past the bend.
                if(corner && bridge && timber)Add(centre,centre,piece.W);
            }
        }
    }

    // Work in local sixteenths, then cut at cell boundaries for chunk meshing,
    // ray picking and collision. Large world coordinates stay out of float math.
    public static IReadOnlyDictionary<Cell,List<BoundaryBox>> Preview(Tile item,BoundaryChoice choice)=>
        Build(new(default,item,choice),10);
    internal static Dictionary<Cell,List<BoundaryBox>> Build(Boundary b,int mask){
        var result=new Dictionary<Cell,List<BoundaryBox>>();
        int half=b.Choice.Width*8;
        foreach(var p in Pieces(b,mask)){
            float x=p.X+p.W/2,z=p.Z+p.D/2,w=p.W,d=p.D;
            if(b.Open && p.Hinge!=0){
                // Set the pin into the jamb by the same amount as its rear
                // offset. A folded latch must clear a centred 0.6-block body.
                float pivot=p.Hinge*(half+1.7f);
                (x,z,w,d)=(pivot-p.Hinge*(z+1.7f),p.Hinge*(x-pivot)-1.7f,d,w);
            }
            x+=b.Kind==Gate?half+16:8;
            z+=8;
            for(int i=0;i<b.Turns;i++)(x,z,w,d)=(16-z,x,d,w);
            var min=new Vector3(x-w/2,b.Inverted?16-p.Y-p.H:p.Y,z-d/2)/16;
            var max=min+new Vector3(w,p.H,d)/16;
            bool lip=Smooth(b,p);
            Cut(result,b.At,min,max,Paint(b,lip?"smooth":p.Skin),Paint(b,lip?"smooth":p.Top));
        }
        return result;
    }
    static void Cut(Dictionary<Cell,List<BoundaryBox>> result,Cell at,Vector3 min,Vector3 max,string skin,string top){
        var lo=Cell.At(min);var hi=Cell.At(max);
        for(int k=lo.Z;k<=hi.Z;k++)for(int j=lo.Y;j<=hi.Y;j++)for(int i=lo.X;i<=hi.X;i++){
            var origin=new Vector3(i,j,k);
            var a=Vector3.Max(Vector3.Zero,min-origin);
            var size=Vector3.Min(Vector3.One,max-origin)-a;
            if(size.X<.00001f || size.Y<.00001f || size.Z<.00001f)continue;
            Cell cell=at+new Cell(i,j,k);
            if(!result.TryGetValue(cell,out var list))result[cell]=list=[];
            list.Add(new(a,size,skin,top));
        }
    }
}
