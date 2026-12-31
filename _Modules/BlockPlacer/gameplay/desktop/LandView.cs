using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    public readonly Viewport3D View=new(){IsHitTestVisible=false,ClipToBounds=false};
    readonly PerspectiveCamera camera=new(){FieldOfView=83,NearPlaneDistance=.03,FarPlaneDistance=75};
    readonly Valley land;
    readonly ModelVisual3D terrainPass=new(),canopyPass=new(),clearPass=new();
    sealed record Layers(Model3DGroup Terrain,Model3DGroup Canopy,Model3DGroup Clear,IReadOnlySet<Cell>? Overhang=null,bool Plots=false);
    sealed class Visible(Layers data)
    {
        // A layer with no models gets no visual, so an empty layer costs nothing in its pass.
        public readonly ModelVisual3D? Terrain=Layer(data.Terrain),Canopy=Layer(data.Canopy),Clear=Layer(data.Clear);
        static ModelVisual3D? Layer(Model3DGroup group)=>group.Children.Count>0?new ModelVisual3D():null;
        readonly Rect3D bounds=Rect3D.Union(Rect3D.Union(data.Terrain.Bounds,data.Canopy.Bounds),data.Clear.Bounds);
        bool active;
        public void Cull(Point3D eye,Vector3D left,Vector3D right){
            // Reject only when the entire region is beyond a side plane.
            // Include height so a steep view never loses the ground underfoot.
            bool Outside(Vector3D n)=>n.X*(bounds.X-eye.X+(n.X>0?bounds.SizeX:0))+
                n.Y*(bounds.Y-eye.Y+(n.Y>0?bounds.SizeY:0))+
                n.Z*(bounds.Z-eye.Z+(n.Z>0?bounds.SizeZ:0)) < -1;
            bool needed=!bounds.IsEmpty && !Outside(left) && !Outside(right);
            if(active==needed)return;
            active=needed;
            if(Terrain!=null)Terrain.Content=needed?data.Terrain:null;
            if(Canopy!=null)Canopy.Content=needed?data.Canopy:null;
            if(Clear!=null)Clear.Content=needed?data.Clear:null;
        }
    }
    readonly Dictionary<(int X,int Y,int Z),Visible> shown=[];
    readonly HashSet<(int X,int Y,int Z)> invalid=[];
    (int X,int Y,int Z)? centre;
    // Keep one spare ring to avoid re-meshing when moving back across a border.
    readonly Dictionary<(int X,int Y,int Z),Layers> cache=[];
    readonly Batch.FaceBuffers regionBuffers=new();
    internal int SpareMeshBytes=>regionBuffers.Bytes;
    readonly Queue<(int X,int Y,int Z)> waiting=[];
    internal bool Streaming=>waiting.Count>0;
    int horizontal,vertical;
    internal bool Loaded(int x,int y,int z)=>shown.ContainsKey((x,y,z));
    internal int RegionCount=>shown.Count;
    internal int CachedRegions=>cache.Count;
    internal Model3DGroup? CachedTerrain((int X,int Y,int Z) key)=>cache.GetValueOrDefault(key)?.Terrain;
    static readonly Cell[] sides=[new(0,1,0),new(0,-1,0),new(1,0,0),new(-1,0,0),new(0,0,1),new(0,0,-1)];
    static readonly Dictionary<string,BitmapImage> pictures=[];
    static readonly Dictionary<string,Material> materials=[];
    internal static BitmapImage Art(string name){
        if(!pictures.TryGetValue(name,out var image)){
            string path=TerrainSheet(name) || name is "end-grain" or "trunk_white_top" or "leaves" or "leaves_aspen"
                || name.StartsWith("spray-",StringComparison.Ordinal)
                || name.StartsWith("shade-",StringComparison.Ordinal)
                || name.StartsWith("grove-",StringComparison.Ordinal) || name.StartsWith("drift-",StringComparison.Ordinal)
                ?"Terrain/":"Land/";
            string source=OreFace(name) is string ore?"Terrain/"+ore:Reviewed(name) is string id?"Terrain/Reviewed/"+id:path+name;
            image=new BitmapImage(new Uri("pack://application:,,,/BlockPlacer;component/"+source+".png"));
            image.Freeze();pictures[name]=image;
        }
        return image;
    }
    static string? OreFace(string name)=>name switch{
        "stone_tin"=>"tin-ore","stone_tin_cool"=>"grove-tin-ore",
        "stone_zinc"=>"zinc-ore","stone_zinc_cool"=>"grove-zinc-ore",
        "stone_silver"=>"silver-ore","stone_silver_cool"=>"grove-silver-ore",
        "stone_nickel"=>"nickel-ore","stone_nickel_cool"=>"grove-nickel-ore",
        _=>null
    };
    static bool TerrainSheet(string name)=>name is "turf" or "loam" or "turf-edge" or "sand" or "limestone"
        or "cobbles" or "brick" or "flagstone" or "gravel_stone" or "clay" or "snow" or "snow-bank" or "ice"
        or "bark" or "trunk_white_side" or "planks" or "stone_coal" or "stone_copper" or "stone_iron" or "stone_gold" or "stone_diamond";
    static int[] Pixels(BitmapSource source){
        var pixels=new int[256];
        new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0).CopyPixels(pixels,64,0);
        return pixels;
    }
    static BitmapSource PixelTile(int[] pixels){
        const int scale=8,side=16*scale;
        var enlarged=new int[side*side];
        for(int i=0;i<enlarged.Length;i++)enlarged[i]=pixels[i/(side*scale)*16+i%side/scale];
        var image=BitmapSource.Create(side,side,96,96,PixelFormats.Bgra32,null,enlarged,side*4);
        image.Freeze();return image;
    }
    // Blend into the resolved local face, never a second copy of a legacy ground atlas.
    internal static int[] FrostPixels(string name,int mask){
        var image=Veined(name)?null:Art(name);
        var floor=image==null?LavaPixels(name[^1]-'A').Rock:
            Pixels(image.PixelWidth==16?image:new CroppedBitmap(image,new(0,0,16,16)));
        var snow=Pixels(Art("snow"));
        for(int i=0;i<256;i++){
            int u=i%16,v=i/16;
            int edge=Math.Min(Math.Min((mask&1)>0?u:16,(mask&2)>0?15-u:16),
                              Math.Min((mask&4)>0?v:16,(mask&8)>0?15-v:16));
            if(edge<2+((u*7+v*13+u*v)%3) || edge==4 && i%5==0)floor[i]=snow[i];
        }
        return floor;
    }
    static BitmapSource CharredWood(bool cut){
        // Keep the reviewed grain, with blackened furrows and warm exposed wood.
        var grain=Pixels(Art(cut?"end-grain":"bark"));
        int Luma(int pixel)=>(((pixel>>16)&255)*3+((pixel>>8)&255)*6+(pixel&255))/10;
        int mid=(int)grain.Average(Luma);
        for(int i=0;i<grain.Length;i++){
            int value=Math.Clamp((cut?66:44)+(Luma(grain[i])-mid)*3/4,20,90);
            grain[i]=unchecked((int)0xff000000)|((value+9)<<16)|(value<<8)|(value-4);
        }
        return PixelTile(grain);
    }
    static ImageBrush TerrainBrush(string name){
        var image=name is "charred-bark" or "charred-end"?CharredWood(name=="charred-end"):
            name.StartsWith("frost/",StringComparison.Ordinal)?PixelTile(FrostPixels(name[8..],name[6]-'A')):
            Reviewed(name)==null && OreFace(name)==null?Art(name):PixelTile(Pixels(Art(name)));
        var brush=new ImageBrush(image){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        return brush;
    }
    static bool Foliage(Tile tile)=>Forest.Crown(tile) || tile is Leaves or Aspen or StarLeaves;
    internal static bool Exposed(Tile tile,Tile next){
        if(tile==next || Foliage(tile) && Foliage(next))return false;
        // Leaves stop movement but must not remove the bark or ground behind them.
        return !Valley.Solid(next) || next is Glass or PrismBase || Foliage(next) || Valley.Model(next);
    }
    // The small shrub model has a solid centre. Trees use open geometry.
    static Brush Shrub(){
        var image=Art("leaves");
        var layers=new DrawingGroup();
        var face=new Rect(0,0,1,1);
        layers.Children.Add(new GeometryDrawing(Brushes.OliveDrab,null,new RectangleGeometry(face)));
        var back=new DrawingGroup{Transform=new ScaleTransform(-1,1,.5,.5)};
        back.Children.Add(new ImageDrawing(image,face));
        layers.Children.Add(back);
        layers.Children.Add(new ImageDrawing(image,face));
        var brush=new DrawingBrush(layers){ViewportUnits=BrushMappingMode.Absolute,Viewport=face};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        return brush;
    }
    static Material Paint(string name){
        if(!materials.TryGetValue(name,out var paint)){
            if(name.StartsWith("yard/",StringComparison.Ordinal)){
                var key=name.Split('/');
                bool smooth=key[2]=="smooth";
                var png=BoundaryParts.Materials[key[1]].Skins[smooth?"bricks":key[2]];
                using var bytes=new System.IO.MemoryStream(Convert.FromBase64String(png));
                var image=BitmapFrame.Create(bytes,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                // WPF filters 3D samplers even on a nearest-neighbour brush.
                // Replicate each texel before upload to retain the small grain.
                var pixels=Pixels(image);
                if(key[1]=="orange-terracotta"){
                    // Shift the clay towards fired red before averaging the smooth trim edges.
                    // Offsets keep the grain and mortar contrast in the shaded faces.
                    for(int i=0;i<pixels.Length;i++){
                        int pixel=pixels[i];
                        int red=Math.Min(255,((pixel>>16)&255)+15);
                        int green=Math.Max(0,((pixel>>8)&255)-27);
                        int blue=Math.Max(0,(pixel&255)-18);
                        pixels[i]=(pixel&unchecked((int)0xff000000))|(red<<16)|(green<<8)|blue;
                    }
                }
                if(smooth){
                    // Match this stone's own colour, without carrying mortar beyond the inlay.
                    int Mean(int shift)=>(int)pixels.Average(pixel=>(pixel>>shift)&255);
                    Array.Fill(pixels,unchecked((int)0xff000000)|(Mean(16)<<16)|(Mean(8)<<8)|Mean(0));
                }
                var tile=PixelTile(pixels);
                var tileBrush=new ImageBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
                RenderOptions.SetBitmapScalingMode(tileBrush,BitmapScalingMode.NearestNeighbor);
                paint=new DiffuseMaterial(tileBrush);paint.Freeze();
                return materials[name]=paint;
            }
            if(Veined(name))return materials[name]=LavaRockPaint(name);
            if(name.StartsWith("mod/",StringComparison.Ordinal))return materials[name]=ModPaint(name);
            if(name==QuartzFaces)return materials[name]=QuartzMaterial();
            if(name==CrystalFoot)return materials[name]=CrystalFootMaterial();
            if(name=="sky-still"){
                var water=new DiffuseMaterial(new ImageBrush(PixelTile(Pixels(new CroppedBitmap(Art("water"),new(0,0,16,16))))));
                water.Freeze();return materials[name]=water;
            }
            if(name is "water" or "subsurface" or "amber" or "turquoise" or "purple" or "deep-water" or "grove-lava"){
                var brush=LiquidBrush(name);
                return materials[name]=name switch{
                    "water" or "subsurface"=>new DiffuseMaterial(brush),
                    "grove-lava"=>new MaterialGroup{Children={new DiffuseMaterial(Brushes.Black),new EmissiveMaterial(brush)}},
                    // A waterline shows both the surface and a side. Pure
                    // additive passes washed out the mineral behind them.
                    _=>new MaterialGroup{Children={new DiffuseMaterial(brush),
                        new EmissiveMaterial(brush){Color=Color.FromRgb(105,115,132)}}}
                };
            }
            if(name is "grove-fall" or "grove-surf")return materials[name]=Spray(name=="grove-surf");
            if(name.StartsWith("grove-") || name=="spray-leaf")return materials[name]=GrovePaint(name);
            if(name.StartsWith("opaque!",StringComparison.Ordinal)){
                // Emissive alone adds colour but has no coverage against a bright sky.
                var glow=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+name[7..]));
                paint=new MaterialGroup{Children={new DiffuseMaterial(Brushes.Black),new EmissiveMaterial(glow)}};
                paint.Freeze();return materials[name]=paint;
            }
            if(name.StartsWith('!')){
                paint=new EmissiveMaterial(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+name[1..])));
                paint.Freeze();return materials[name]=paint;
            }
            paint=new DiffuseMaterial(name=="shrub"?Shrub():TerrainBrush(name));
            paint.Freeze();materials[name]=paint;
        }
        return paint;
    }
    static string Face(Tile t,int side)=>t switch{
        BurntLog=>side<2?"charred-end":"charred-bark",Limestone=>"pale-limestone",
        Mud=>side==0?"mud":"packed-mud",BogTurf=>side==0?"moss-block":"packed-mud",
        DirtPath=>side==0?"dirt-path-top":"packed-mud",
        Farmland=>side==0?"farmland":"loam",
        UnderworldFarmland=>side switch{0=>"underworld-farmland-top",1=>"underworld-farmland-soil",_=>"underworld-farmland-side"},
        >=Terracotta and <=PinkTerracotta=>Pottery(t),
        _ when Forest.Trunk(t)=>"yard/"+Forest.Material(t)+(side<2?"/rings":"/bark"),
        _ when Forest.Crown(t)=>"yard/"+Forest.Material(t)+"/leaves",
        PrismBase=>"grove-prism",GrottoStone=>"grove-stone",GlowSoil=>side==0?"grove-moss":"grove-bank",
        Starwood=>"grove-wood",StarLeaves=>"grove-leaf",
        GlowCap=>"grove-cap",GlowGills=>"grove-gill",GlowRim=>"grove-rim",GlowStem=>"grove-stem",
        Grass=>side==0?"turf":side==1?"loam":"turf-edge",Dirt=>"loam",Sand=>"sand",Stone=>"limestone",
        Cobble=>"cobbles",Planks=>"planks",Log=>side<2?"end-grain":"bark",
        Birch=>side<2?"trunk_white_top":"trunk_white_side",Leaves=>"leaves",Aspen=>"leaves_aspen",
        Brick=>"brick",Shingle=>"shingle",Glass=>"glass",Gravel=>"gravel_stone",Snow=>"snow",Ice=>"ice",
        Coal=>"stone_coal",Copper=>"stone_copper",Iron=>"stone_iron",Gold=>"stone_gold",Diamond=>"stone_diamond",
        Tin=>"stone_tin",Zinc=>"stone_zinc",Silver=>"stone_silver",Nickel=>"stone_nickel",
        Lava=>"grove-lava",Water=>"water",Floor=>"#342F33",ClayBank=>"clay",CopperRoof=>"#98452B",
        _ when Items.IsMod(t)=>ModFace(t,side),_=>"flagstone"
    };
    // A face with no texture of its own, or a missing mod's placeholder, shows one plain colour.
    internal const string ModFallback="#8C6F9E";
    static string ModFace(Tile t,int side)=>ModArt.Face(t,side)!=null?"mod/"+(ushort)t+"/"+ModArt.Group(side)+"/"+Items.Id(t).Hash.ToString("x"):ModFallback;
    static Material ModPaint(string name){
        var key=name.Split('/');
        var art=ModArt.Face((Tile)ushort.Parse(key[1]),int.Parse(key[2]));
        if(art==null)return Paint(ModFallback);
        // Replicated texels, as the yard skins are, so the 16 x 16 grain stays sharp.
        var brush=new ImageBrush(PixelTile(art.Pixels)){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        var paint=new DiffuseMaterial(brush);paint.Freeze();
        return paint;
    }
    sealed partial class Batch
    {
        // Fill plain buffers, then hand each complete mesh to WPF once.
        internal sealed class Faces{
            public readonly List<Point3D> Positions=[];
            public readonly List<Vector3D> Normals=[];
            public readonly List<Point> TextureCoordinates=[];
            public readonly List<int> TriangleIndices=[];
            public int Bytes=>24*(Positions.Capacity+Normals.Capacity)+16*TextureCoordinates.Capacity+4*TriangleIndices.Capacity;
            public MeshGeometry3D Finish()=>new(){
                Positions=new(Positions),Normals=new(Normals),
                TextureCoordinates=new(TextureCoordinates),TriangleIndices=new(TriangleIndices)
            };
        }
        // One view builds its regions serially. WPF copies the four lists in
        // Finish, so the next region may write over these scratch buffers.
        // Never pool the finished geometry, its materials or per-region data.
        internal sealed class FaceBuffers
        {
            const int Limit=4*1024*1024;
            readonly Stack<Faces> available=new();
            internal int Bytes{get;private set;}
            internal Faces Rent(){
                if(!available.TryPop(out var f))return new();
                Bytes-=f.Bytes;
                return f;
            }
            internal void Return(Faces f){
                if(f.Bytes>Limit-Bytes || available.Count>=64)return;
                f.Positions.Clear();f.Normals.Clear();f.TextureCoordinates.Clear();f.TriangleIndices.Clear();
                Bytes+=f.Bytes;available.Push(f);
            }
        }
        internal FaceBuffers? Buffers;
        // Use one palette per batch for solid parts. A field of grain or a
        // smithy should not need a separate material pass for each shade.
        readonly Dictionary<string,int> colours=[];
        internal const int PaletteSide=16;
        const int side=PaletteSide;
        bool hideTexture;
        int cell=>hideTexture?10:4;
        static uint Mottle(uint colour,int x,int y,int index){
            int n=(x*37+y*67+index*29+x*y*13)%17;
            double light=.92+.009*n+.018*(y-x)/8;
            if(x==0 || y==0)light*=.92;
            if(x==7 || y==7)light*=1.06;
            uint Channel(int shift)=>(uint)Math.Min(255,((colour>>shift)&255)*light);
            return 0xff000000|Channel(16)<<16|Channel(8)<<8|Channel(0);
        }
        Material Palette(){
            int size=side*cell;
            var pixels=new uint[size*size];
            foreach(var (hex,index) in colours){
                uint argb=0xff000000|uint.Parse(hex.AsSpan(1),System.Globalization.NumberStyles.HexNumber);
                for(int row=0;row<cell;row++){
                    int first=(index/side*cell+row)*size+index%side*cell;
                    if(!hideTexture)Array.Fill(pixels,argb,first,cell);
                    else for(int i=0;i<cell;i++)pixels[first+i]=Mottle(argb,Math.Clamp(i-1,0,7),Math.Clamp(row-1,0,7),index);
                }
            }
            var image=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
            var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,size,size)};
            RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
            return new DiffuseMaterial(brush);
        }
        internal int light;
        readonly Dictionary<(string Name,int Light),Faces> meshes=[];
        readonly List<((string Name,int Light) Key,Faces Mesh)> full=[];
        Faces Layer(string name,int face,double x,double y,double z,out double u0,out double v0,out double u1,out double v1){
            u0=v0=0;u1=v1=1;
            if(name.StartsWith("grove-",StringComparison.Ordinal) && Reviewed(name)==null){
                // Unwrap in world coordinates. Use matching texel boundaries on
                // either side of every region, including negative positions.
                int span=name switch{
                    "grove-fall" or "grove-surf"=>GroveSpan,
                    _=>8
                };
                int u=(int)Math.Floor(face switch{2=>-z-1,3=>z,5=>-x-1,_=>x});
                int v=(int)Math.Floor(face switch{0=>z,1=>-z-1,_=>-y-1});
                u0=(u&(span-1))/(double)span;u1=u0+1d/span;
                v0=(v&(span-1))/(double)span;v1=v0+1d/span;
            }
            if(name.StartsWith('#')){
                if(!colours.TryGetValue(name,out int swatch)){
                    if(colours.Count>=side*side)throw new InvalidOperationException("Full block palette");
                    colours[name]=swatch=colours.Count;
                }
                name="palette";
                double inset=hideTexture?.14:.35;
                u0=(swatch%side+inset)/side;u1=(swatch%side+1-inset)/side;
                v0=(swatch/side+inset)/side;v1=(swatch/side+1-inset)/side;
            }
            var key=(name,light);
            if(!meshes.TryGetValue(key,out var mesh))meshes[key]=mesh=Buffers?.Rent()??new();
            else if(mesh.Positions.Count>=24000){
                full.Add((key,mesh));meshes[key]=mesh=Buffers?.Rent()??new();
            }
            return mesh;
        }
        public void Quad(string name,int face,double x,double y,double z,double w=1,double h=1,double d=1,bool repeat=false,bool clip=false,bool turnGrain=false){
            var mesh=Layer(name,face,x,y,z,out var u0,out var v0,out var u1,out var v1);
            var n=sides[face];
            if(repeat){u1=n.X==0?w:d;v1=n.Y==0?h:d;}
            if(clip || name.StartsWith("yard/",StringComparison.Ordinal)){
                // Continue one texel grid through the clipped pieces of a pier.
                static double Fraction(double value)=>value-Math.Floor(value);
                u0=Fraction(face switch{2=>-z-d,3=>z,5=>-x-w,_=>x});
                v0=Fraction(face switch{0=>z,1=>-z-d,_=>-y-h});
                u1=u0+(n.X==0?w:d);v1=v0+(n.Y==0?h:d);
            }else if(TerrainSheet(name) && Reviewed(name)==null){
                int col=(int)Math.Floor(face switch{2=>-z-d,3=>z,5=>-x-w,_=>x});
                int row=(int)Math.Floor(face switch{0=>z,1=>-z-d,_=>-y-h});
                u0=(col&15)/16d;v0=(row&15)/16d;
                u1=u0+u1/16;v1=v0+v1/16;
            }
            var normal=new Vector3D(n.X,n.Y,n.Z);
            var mid=new Point3D(x+(n.X+1)*w*.5,y+(n.Y+1)*h*.5,z+(n.Z+1)*d*.5);
            var u=face<2?new Vector3D(w*.5,0,0):new Vector3D(n.Z*w*.5,0,-n.X*d*.5);
            var v=face<2?new Vector3D(0,0,-n.Y*d*.5):new Vector3D(0,h*.5,0);
            int i=mesh.Positions.Count;
            mesh.Positions.Add(mid-u-v);mesh.Positions.Add(mid+u-v);mesh.Positions.Add(mid+u+v);mesh.Positions.Add(mid-u+v);
            for(int j=0;j<4;j++)mesh.Normals.Add(normal);
            if(turnGrain){
                mesh.TextureCoordinates.Add(new(v1,u1));mesh.TextureCoordinates.Add(new(v1,u0));
                mesh.TextureCoordinates.Add(new(v0,u0));mesh.TextureCoordinates.Add(new(v0,u1));
            }else{
                mesh.TextureCoordinates.Add(new(u0,v1));mesh.TextureCoordinates.Add(new(u1,v1));
                mesh.TextureCoordinates.Add(new(u1,v0));mesh.TextureCoordinates.Add(new(u0,v0));
            }
            var a=mesh.TriangleIndices;
            a.Add(i);a.Add(i+1);a.Add(i+2);a.Add(i);a.Add(i+2);a.Add(i+3);
            // Greedy terrain runs already contain only exposed faces.
            if(!repeat)Solid(mesh,i,4,name);
        }
        public void Prop(Tile t,int x,int y,int z,bool charged=false){
            if(t==Litter){FallenLeaves(x,y,z);return;}
            if(t is MarshReed or LilyPad){MarshPlant(t,x,y,z);return;}
            if(Valley.RainCapacity(t)>0){Vessel(t,x,y,z,0);return;}
            if(Valley.Detail(t)){VillageArt(t,x,y,z);return;}
            if(Valley.Device(t)){DeviceArt(t,x,y,z,t==Hopper?4:0);return;}
            void Box(string name,double a,double b,double c,double w,double h,double d){
                for(int i=0;i<6;i++)Quad(name,i,x+a,y+b,z+c,w,h,d);
            }
            if(t is Lightvine or JungleVine or GlowFern or PrismTip or PrismCluster){CaveDetail(t,x,y,z);return;}
            if(Valley.CosmicPlant(t)){CosmicProp(t,x,y,z);return;}
            switch(t){
                case Anvil:case Table:case Spot:case Chest:case ComputerCase:case Oven:
                    Station(t,x,y,z);break;
                case VerticalShaft:case BevelGear:case MillRotor:case TowerRotor:case WindRotor:case Wheel3:case Wheel5:case Wheel7:case Watermill:case DoubleBellows:case TripHammer:case Axle:case WoodGear:case IronGear:case CastGear:break; // Moving assemblies are separate from the chunk.
                case MillCasting:case BuildSite:case EtchingTank:case SandMould:case GearMould:case PouredGear:case Crucible:case HotCrucible:
                    CastArt(t,x*32d+16,y*32d,z*32d+16);break;
                case JoinerBench:case Stonecutter:FinishingBench(t,x,y,z);break;
                case SolderBench:SolderStation(x,y,z);break;
                case HandStone:Grinder(x,y,z,false);break;
                case GlowReed:case Bellcap:case StarQuartz:
                    Grove(t,x,y,z);break;
                case GlowingSeaCucumber:SeaCucumbers(x,y,z);break;
                case Pedestal: SoulDevice(SoulShape.Orrery,x,y,z,charged);break;
                case SoulConverter: SoulDevice(SoulShape.Lantern,x,y,z,charged);break;
                case MatterForge:ArcKiln(x,y,z);break;
                case Forge:case CopperRoof:
                    Masonry(t,x,y,z);break;
                case CarrotTop:case PotatoEye:case RipeCarrots:case RipePotatoes:
                case RipeBush:case BerryBush:case Sprout:case GreenWheat:case RipeWheat:case Cactus:
                case Mushrooms:case Sapling:case BirchSapling:case >=CedarSapling and <=StarSapling:case Apple:
                    Orchard(t,x,y,z);break;
                case Flower:
                    var flower=PlantRamp("plant-wildflower");
                    Box(flower[0],.455,0,.47,.076,.52,.068);
                    Box(flower[1],.315,.14,.45,.15,.1,.10);
                    Box(flower[4],.22,.21,.42,.13,.09,.13);
                    Box(flower[1],.53,.24,.44,.12,.09,.12);
                    Box(flower[4],.64,.31,.42,.11,.08,.14);
                    Box(flower[3],.36,.435,.36,.28,.095,.28);
                    Box(flower[5],.275,.49,.425,.45,.11,.15);
                    Box(flower[5],.425,.49,.275,.15,.11,.45);
                    Box(flower[6],.418,.56,.418,.164,.09,.164);
                    break;
                case Flint:case Rock:
                    // Clip natural stone to whole texels. Keep exposed ledges
                    // separate and leave the shaped knapping tool alone.
                    void Chip(string face,int a,int b,int c,int w,int h,int d){
                        if(((x^z)&1)!=0)a=16-a-w;
                        for(int i=0;i<6;i++)Quad(face,i,x+a/16d,y+b/16d,z+c/16d,w/16d,h/16d,d/16d,clip:true);
                    }
                    if(t==Flint){
                        Chip("grove-basalt",3,0,6,9,2,4);
                        Chip("grove-basalt",5,0,4,6,2,2);
                        Chip("grove-basalt",5,2,5,5,1,4);
                        Chip("limestone",8,2,9,3,1,1);
                    }else{
                        Chip("limestone",2,0,5,6,2,5);
                        Chip("limestone",3,0,4,4,2,1);
                        Chip("limestone",3,2,5,4,1,4);
                        Chip("limestone",10,0,8,4,1,4);
                        Chip("limestone",10,1,9,3,1,2);
                    }
                    break;
                case Branch:
                    Box("bark",.1,0,.42,.81,.1,.11);Box("bark",.35,0,.25,.1,.09,.2);break;
                default:
                    var grass=PlantRamp("plant-meadow-grass");
                    Box(grass[1],.39,0,.51,.09,.44,.11);
                    Box(grass[3],.26,0,.4,.11,.26,.09);
                    Box(grass[2],.56,0,.28,.07,.33,.07);
                    break;
            }
        }
        public Layers Build(){
            ResolveSurfaces();
            var layers=new Layers(new(),new(),new());
            Material? solid=null;
            foreach(var (key,mesh) in meshes)full.Add((key,mesh));
            foreach(var ((name,code),mesh) in full){
                var group=name switch{
                    _ when name.EndsWith("/leaves",StringComparison.Ordinal)=>layers.Canopy,
                    QuartzFaces or CrystalFoot=>layers.Clear,
                    "glass" or "water" or "amber" or "turquoise" or "purple" or "deep-water" or "grove-fall" or "grove-surf"=>layers.Clear,
                    "quiet-leaf" or "grove-vine" or "leaves" or "leaves_aspen" or "shade-leaves" or "shade-aspen" or "shade-leaf" or "grove-leaf"
                        or "spray-leaves" or "spray-aspen" or "spray-leaf"=>layers.Canopy,
                    _=>layers.Terrain
                };
                var material=name=="palette"?(solid??=patches.Count>0?Coat():Palette()):Paint(name);
                if(code!=0)material=Lit(name,material,code);
                var model=new GeometryModel3D(mesh.Finish(),material);
                if(name is "grove-vine" or "quiet-leaf" || name.StartsWith("spray-",StringComparison.Ordinal) || name.EndsWith("/leaves",StringComparison.Ordinal))model.BackMaterial=material;
                if(name is "water" or "grove-fall" or "grove-surf" or "amber" or "turquoise" or "purple" or "deep-water")
                    model.BackMaterial=Paint("subsurface");
                if(name=="grove-lava")model.BackMaterial=model.Material;
                if(model.CanFreeze)model.Freeze();
                else model.Geometry.Freeze();
                // Draw the inset leaves first, then the open outer crown.
                if(name==CrystalFoot || name.StartsWith("shade-",StringComparison.Ordinal))group.Children.Insert(0,model);
                else group.Children.Add(model);
            }
            if(produce!=null)foreach(var fruit in produce)layers.Terrain.Children.Add(fruit);
            if(layers.Terrain.CanFreeze)layers.Terrain.Freeze();
            layers.Canopy.Freeze();
            if(layers.Clear.CanFreeze)layers.Clear.Freeze();
            if(Buffers!=null)for(int i=full.Count-1;i>=0;i--)Buffers.Return(full[i].Mesh);
            return layers;
        }
    }
    static void Light(Viewport3D v){
        v.Children.Add(new ModelVisual3D{Content=new AmbientLight(Color.FromRgb(156,155,164))});
        v.Children.Add(new ModelVisual3D{Content=new DirectionalLight(Color.FromRgb(132,125,110),new Vector3D(-.42,-1,-.23))});
    }
    // The individual placed object for geometry checks. Keep its transparent
    // layers separate just as they are in the field. Drives are attached later.
    internal static Model3D StationaryModel(Tile kind){
        var b=new Batch();
        if(kind is StarQuartz or PrismCluster or PrismBase or PrismTip)b.CrystalBed(kind,0,0,0);
        if(kind is PrismBase or PrismTip)b.Column(0,0,0,true,true,true);
        else if(kind is Water or Glass or Leaves or Aspen or StarLeaves || Forest.Crown(kind)){
            for(int i=0;i<6;i++)b.Quad(Face(kind,i),i,0,0,0);
        }else if(Valley.RainCapacity(kind)>0)b.Vessel(kind,0,0,0,Valley.RainCapacity(kind));
        else b.Prop(kind,0,0,0);
        var parts=b.Build();
        return new Model3DGroup{Children={parts.Terrain,parts.Canopy,parts.Clear}};
    }
    static readonly Dictionary<Tile,Layers> icons=[];
    static Layers Icon(Tile t){
        if(icons.TryGetValue(t,out var model))return model;
        var batch=new Batch();
        if(t is >=Funnel and <=GoldGrit)batch.DeviceArt(t,0,0,0,t==Hopper?4:0,true);
        else if(t==PrismBase)batch.Column(x:0,y:0,z:0,cap:false,bottom:true,lid:true);
        else if(Valley.Model(t) || t is Apple or CopperRoof)batch.Prop(t,0,0,0);
        else for(int i=0;i<6;i++)batch.Quad(Face(t,i),i,0,0,0);
        return icons[t]=batch.Build();
    }
    static Model3D PartMesh(Tile item,BoundaryChoice choice){
        var batch=new Batch();
        foreach(var (at,boxes) in BoundaryParts.Preview(item,choice))
        foreach(var box in boxes){
            var m=box.Min;var s=box.Size;
            for(int f=0;f<6;f++)batch.Quad(f<2?box.Top:box.Skin,f,at.X+(double)m.X,at.Y+(double)m.Y,at.Z+(double)m.Z,s.X,s.Y,s.Z);
        }
        return batch.Build().Terrain;
    }
    public static Viewport3D PartPreview(Tile item,BoundaryChoice choice,int size)=>
        Framed(PartMesh(item,choice),size,item==Gate?new(1,1,5):new(2,2,4));
    public static Viewport3D Cube(Tile t,int size){
        var model=Icon(t);
        var v=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        // Show more rings on regional trunks to distinguish legacy log icons.
        var dir=Forest.Trunk(t)?new Vector3D(-2.2,-3.6,-3.4):new Vector3D(-2.6,-2,-3.6);
        double span=t switch{
            Pedestal or SoulConverter=>1.35,MarshReed=>1.24,LilyPad=>1.1,
            _ when Valley.CosmicStarter(t)=>.93,
            _ when Valley.CosmicPlant(t)=>1.26,
            Flower or Branch or Rock or Sprout or CarrotTop or PotatoEye=>1,Tuft=>.75,
            Apple or Sapling or BirchSapling or >=CedarSapling and <=StarSapling or Mushrooms or BerryBush or RipeBush or GreenWheat or
                RipeWheat or RipeCarrots or RipePotatoes or Cactus or Bellcap or StarQuartz or GlowReed=>1.24,
            _=>1.82
        };
        v.Camera=new OrthographicCamera(new Point3D(.5,t==Spot?.1:Valley.Loose(t)?Valley.PropHeight(t)*.5:.5,.5)-dir,dir,new(0,1,0),span);
        Light(v);
        v.Children.Add(new ModelVisual3D{Content=model.Terrain});
        v.Children.Add(new ModelVisual3D{Content=model.Canopy});
        v.Children.Add(new ModelVisual3D{Content=model.Clear});
        return v;
    }
    public LandView(Valley terrain){
        land=terrain;View.Camera=camera;
        View.Children.Add(new ModelVisual3D{Content=skyLight});View.Children.Add(new ModelVisual3D{Content=sunLight});
        // Finish opaque faces in every chunk before any cutout writes depth.
        View.Children.Add(terrainPass);View.Children.Add(fauna);View.Children.Add(actor);
        View.Children.Add(drops);View.Children.Add(stream);View.Children.Add(canopyPass);View.Children.Add(clearPass);
        if(land.CrystalZone)View.Children.Add(wellShade);
        View.Children.Add(mist);
        View.Children.Add(weather);
        land.PartChanged+=ShowRestingPart;
        land.Collected+=(at,item)=>ShowCollection(at,item,null);
        land.ToolAssembled+=ShowFinishedTool;
        foreach(var work in land.RestingParts)ShowRestingPart(work.Station!.Value);
        RenderOptions.SetEdgeMode(View,EdgeMode.Aliased);
        land.Changed+=p=>{
            LightChanged(p);
            weatherFrame=-1;
            if(land.Storm)foreach(var (k,region) in cache)
                if(region.Plots && k.X==p.Region.X && k.Z==p.Region.Z && k.Y<=p.Region.Y)invalid.Add(k);
            invalid.Add(p.Region);
            foreach(var d in sides)invalid.Add((p+d).Region);
            // A rock just around a corner or above a side face can cast
            // contact shade into the diagonally adjacent region.
            if(land.Profile.WeatherCliffs && p.Y>=RiverProfile.Snow && p.Y<=176){
                for(int x=(p.X-1)>>4;x<=(p.X+1)>>4;x++)
                for(int z=(p.Z-1)>>4;z<=(p.Z+1)>>4;z++)
                for(int y=(p.Y-1)>>4;y<=(p.Y>>4);y++)invalid.Add((x,y,z));
            }
            // A borrowed cell or any face touching it may live in a different mesh.
            if(p.Y>=0 && p.Y<=(land.Relief?176:48) && land.VariedForest){
                for(int x=(p.X-3)>>4;x<=(p.X+3)>>4;x++)
                for(int z=(p.Z-3)>>4;z<=(p.Z+3)>>4;z++)
                for(int y=(p.Y-11)>>4;y<=(p.Y+1)>>4;y++){
                    var key=(x,y,z);
                    if(invalid.Contains(key) || !cache.TryGetValue(key,out var layer) || layer.Overhang is not {} cells)continue;
                    if(cells.Contains(p) || sides.Any(d=>cells.Contains(p+d)))invalid.Add(key);
                }
            }
            // A snow lip can also change the top just below a region corner.
            if((p.Y&15)==0)foreach(var d in sides)
                if(d.Y==0)invalid.Add((p+d+sides[1]).Region);
        };
    }
    internal Model3DGroup RegionTerrain(int cx,int cy,int cz)=>Chunk(cx,cy,cz).Terrain;
    // Mesh a region again and count its layers that hold models, so a check knows what must be attached.
    internal int RegionLayers(int cx,int cy,int cz){
        var made=Chunk(cx,cy,cz);
        return (made.Terrain.Children.Count>0?1:0)+(made.Canopy.Children.Count>0?1:0)+(made.Clear.Children.Count>0?1:0);
    }
    Layers Chunk(int cx,int cy,int cz){
        var data=land.Get(cx,cy,cz);
        var lampsHere=data.Top>=cy*16?LampField(cx,cy,cz):null;
        int Lamp(int x,int y,int z)=>LampCode(lampsHere,x-cx*16,y-cy*16,z-cz*16);
        Tile At(int x,int y,int z)=>(x>>4)==cx && (y>>4)==cy && (z>>4)==cz
            ?data[Valley.ChunkData.Index(x,y,z)]:land.Block(x,y,z);
        bool weather=land.Profile.WeatherCliffs && !land.CrystalZone && !land.Flat;
        static int Occludes(Tile tile)=>tile is Stone or Limestone or Gravel or Dirt or Grass or Snow?1:0;
        bool BesideSnow(int x,int y,int z)=>At(x,y,z)==Snow || At(x,y+1,z)==Snow;
        static bool Ground(Tile t)=>t is Grass or Dirt or Stone or Cobble or Gravel or Brick or Flagstone or Sand;
        var b=new Batch{Buffers=regionBuffers};
        // Faces and vertical neighbours share the column's climate.
        void TreeBlock(Tile t,int x,int y,int z){
            if(t==Lightvine){b.CaveDetail(t,x,y,z);return;}
            if(land.TimberAt(new(x,y,z),t) is {} timber){
                var part=timber.Parts[0];
                var size=part.Size;
                var min=part.Centre-size*.5f;
                int axis=size.Y==1?0:size.X==1?1:2;
                for(int i=0;i<6;i++){
                    var d=sides[i];
                    var at=new Cell(x+d.X,y+d.Y,z+d.Z);
                    var next=At(at.X,at.Y,at.Z);
                    bool end=i/2==axis;
                    // Cull joints and the underside only where the wood actually touches.
                    if(end || i==1){
                        var adjacent=land.TimberAt(at,next);
                        if(adjacent==timber || adjacent==null && !Exposed(t,next))continue;
                    }
                    b.Quad(Face(t,end?0:2),i,x+min.X,y+min.Y,z+min.Z,size.X,size.Y,size.Z,clip:true,
                        turnGrain:!end && (axis==1 || axis==2 && i>=2));
                }
                return;
            }
            var vine=t==JungleTrunk?land.VineFace(new(x,y,z)):default;
            for(int i=0;i<6;i++){
                var d=sides[i];var n=new Cell(x+d.X,y+d.Y,z+d.Z);
                var next=At(n.X,n.Y,n.Z);
                if(!Exposed(t,next) && land.TimberAt(n,next)==null || ColonyBlocks.Shaped(next) && land.DesignAt(n)!.FillsCell)continue;
                string texture=Face(t,i);
                if(Forest.Crown(t))b.Quad(texture,i,x-.28*d.X,y-.28*d.Y,z-.28*d.Z);
                b.Quad(texture,i,x,y,z);
                if(d==vine)b.Climber(land.Profile,x,y,z,d);
            }
        }
        // Draw the complete generated silhouette with the trunk base. The world
        // still owns each voxel in its physical region for picking and collision.
        if(data.Overhang is {} cells)foreach(var c in cells){
            var region=c.Region;
            var neighbour=land.Get(region.X,region.Y,region.Z);
            if(neighbour.TreeOwner(c)==(cx,cy,cz))TreeBlock(land.Block(c),c.X,c.Y,c.Z);
        }
        int rockX=0,rockZ=0;
        (bool Hot,TerrainKind Kind)? rock=null;
        bool dark=false,plots=false;
        Site? ground=null;
        for(int z=cz*16;z<cz*16+16;z++)for(int x=cx*16;x<cx*16+16;x++)
        for(int y=data.Top;y>=cy*16;y--){
            var t=data[Valley.ChunkData.Index(x,y,z)];
            if(t==Air)continue;
            b.light=0;
            if(Forest.Crown(t) || Forest.Trunk(t) || t==Lightvine && y>0 && data.TreeOwner(new(x,y,z))!=null){
                if(data.TreeOwner(new(x,y,z))==null)TreeBlock(t,x,y,z);
                continue;
            }
            if(t==Water && At(x,y-1,z)!=Water && land.BedPlant(new(x,y,z)) is not Air and var plant){
                if(plant==GlowReed)b.Grove(plant,x,y,z,submerged:true);
                else b.SeaCucumbers(x,y,z);
            }
            if(BoundaryParts.Supports(t)){
                foreach(var box in land.BoundaryBoxes(new(x,y,z))){
                    var m=box.Min;var s=box.Size;
                    for(int f=0;f<6;f++)b.Quad(f<2?box.Top:box.Skin,f,x+(double)m.X,y+(double)m.Y,z+(double)m.Z,s.X,s.Y,s.Z);
                }
                continue;
            }
            if(ColonyBlocks.Shaped(t)){
                // A shared snapshot can be skipped in its entirety only when
                // every neighbour closes its side. Leave gaps in frames open.
                BlockDesign? design=null;
                for(int face=0;face<sides.Length;face++){
                    var at=new Cell(x,y,z)+sides[face];
                    var neighbour=land.Block(at);
                    if(ColonyBlocks.Shaped(neighbour)?land.DesignAt(at)!.FillsCell:!Exposed(CustomBlock,neighbour) && neighbour!=CopperRoof && land.TimberAt(at,neighbour)==null)continue;
                    design??=land.DesignAt(new(x,y,z))!;
                    if(lampsHere!=null && design.FillsCell && design.Parts.Count==1){
                        b.WallFace(design,face,Lamp(at.X,at.Y,at.Z),x,y,z);
                        continue;
                    }
                    b.light=Lamp(x,y,z);
                    b.Design(design,x,y,z);break;
                }
                continue;
            }
            if(t==BuildSite && land.SiteAt(new(x,y,z)) is {} site && Valley.WheelRadius(site.Plan)>0)
                b.WheelFrame(x,y,z,Valley.WheelRadius(site.Plan),land.ShaftAlongX(new(x,y,z)));
            if(t==HandStone && spinningAt==new Cell(x,y,z)){b.Grinder(x,y,z,true);continue;}
            if(Valley.Device(t)){b.DeviceArt(t,x,y,z,land.DeviceAt(new(x,y,z))?.Facing??0);continue;}
            if(t==Cactus){
                b.DesertCactus(x,y,z,land.Block(x,y-1,z)==Cactus,land.Block(x,y+1,z)==Cactus);
                continue;
            }
            if(t is StarQuartz or PrismCluster or PrismBase or PrismTip){
                var support=At(x,y-1,z);
                if(Valley.Solid(support) && !Valley.Model(support) && support is not (PrismBase or Glass) && !Foliage(support))
                    b.CrystalBed(t,x,y,z);
            }
            if(t is PrismBase or PrismTip){
                var above=At(x,y+1,z);
                bool open=above==Air;
                b.Column(x,y,z,t==PrismTip || open,At(x,y-1,z)!=PrismBase,above is not (PrismBase or PrismTip));
                continue;
            }
            var cell=new Cell(x,y,z);
            if(Valley.RainCapacity(t)>0){b.Vessel(t,x,y,z,land.RainWater(cell));continue;}
            bool surface=!land.Flat && y>=0 && y<(land.Relief?176:48) && t is Tuft or Grass or Dirt or Snow or Sand or Stone;
            if(t==Tuft && surface && GroundFace(cell,0)=="fern"){b.Fern(x,y,z);continue;}
            if(Valley.Model(t) || t==CopperRoof){b.Prop(t,x,y,z,t is Pedestal or SoulConverter && land.PedestalOccupied(cell));continue;}
            bool plot=t is Farmland or UnderworldFarmland || t is Grass or Dirt or GlowSoil && land.Cultivated(cell,t,At(x,y+1,z));
            plots|=plot;
            bool? muted=null;
            for(int i=0;i<6;i++){
                var a=sides[i];
                int nx=x+a.X,ny=y+a.Y,nz=z+a.Z;
                var next=At(nx,ny,nz);
                if(!Exposed(t,next) && land.TimberAt(new(nx,ny,nz),next)==null ||
                    ColonyBlocks.Shaped(next) && land.DesignAt(new(nx,ny,nz))!.FillsCell)continue;
                if(!Valley.Pool(t)){
                    b.light=Lamp(nx,ny,nz);
                    if(InCave(y))b.light=Stronger(b.light,Radiance(nx,ny,nz));
                }
                if(plot){b.Quad(PlotFace(cell,t,i),i,x,y,z);continue;}
                if(digging is {} dig && dig.At==cell){b.Quad(dig.Name,i,x,y,z);continue;}
                if(i==0 && (next==Air || Valley.Loose(next)) && Ground(t) &&
                    (data.MayHaveSnow || (y&15)==15 || (x&15) is 0 or 15 || (z&15) is 0 or 15)){
                    int mask=(BesideSnow(x-1,y,z)?1:0)|(BesideSnow(x+1,y,z)?2:0)
                        |(BesideSnow(x,y,z-1)?4:0)|(BesideSnow(x,y,z+1)?8:0);
                    if(mask!=0){
                        if(surface && (ground==null || ground.Value.X!=x || ground.Value.Z!=z))ground=Sample(x,z);
                        string face=surface?SurfaceFace(ground!.Value,cell,t,next,i)??Face(t,0):Face(t,0);
                        b.Quad($"frost/{(char)('A'+mask)}/{face}",0,x,y,z);
                        continue;
                    }
                }
                if(t==Snow && i>=2 && Ground(At(x,y-1,z)) && At(x,y+1,z)!=Snow){
                    b.Quad("snow-bank",i,x,y,z);
                    continue;
                }
                bool cave=y<=Valley.GroveRoof+1 && y>=Valley.GroveLake-10;
                if(cave && t is GrottoStone or Water && y<=Valley.GroveLake+10 &&
                   land.GroveSpring(x,z) is {Mineral:true} spring && !land.Edited(cell)){
                    if(t==GrottoStone && y<=spring.Bed && y>=spring.Bed-2){
                        b.Quad(i==0?"pale-limestone":"limestone",i,x,y,z);
                        continue;
                    }
                    if(t==Water && i>=2 && y>spring.Surface && y<=spring.WaterTop){
                        b.Quad("grove-fall",i,x,y,z);
                        continue;
                    }
                }
                if(b.light==0 && weather && i!=0 && y>=RiverProfile.Snow && t is (Stone or Limestone) &&
                    !land.Edited(cell) && !land.ConeAt(x,z)){
                    // Shade only the exposed face. The open side of the same
                    // rock still gets daylight. Sample actual neighbours so
                    // mining a projecting lip also removes its shade.
                    int shade=i==1?3:2*Occludes(At(nx,ny+1,nz))+
                        Occludes(At(nx+a.Z,ny,nz+a.X))+Occludes(At(nx-a.Z,ny,nz-a.X));
                    if(shade>0){
                        b.light=-shade;
                        b.Quad(Face(t,i),i,x,y,z);
                        b.light=0;
                        continue;
                    }
                }
                if(surface){
                    if(ground==null || ground.Value.X!=x || ground.Value.Z!=z)ground=Sample(x,z);
                    if(SurfaceFace(ground.Value,cell,t,At(x,y+1,z),i) is {} soil){b.Quad(soil,i,x,y,z);continue;}
                }
                if(cave && t is Stone or Coal or Copper or Iron or Gold or Diamond or >=Tin and <=Nickel or GrottoStone or StarLeaves or Starwood or GlowCap or GlowRim or GlowGills or GlowSoil or ClayBank){
                    if(rock==null || rockX!=x || rockZ!=z){
                        rock=land.CaveRock(x,z);rockX=x;rockZ=z;
                        dark=!rock.Value.Hot && land.CaveLight(x,z)==CaveHabitat.Dark;
                    }
                    if(t is GrottoStone or ClayBank or Coal && UnderFace(cell,t,i,rock.Value.Hot,rock.Value.Kind,At(x,y+1,z)) is {} lower){
                        b.Quad(lower,i,x,y,z);continue;
                    }
                    if(!rock.Value.Hot && t is Stone or Coal or Copper or Iron or Gold or Diamond or >=Tin and <=Nickel){
                        b.Quad(t==Stone?"muted-rock":Face(t,i)+"_cool",i,x,y,z);
                        continue;
                    }
                }
                // Only opaque cubes with repeating textures can share a rectangle.
                if(b.light==0 && !cave && t is (Grass or Dirt or Sand or Stone or Cobble or Planks or Log or Birch or Brick or
                    Shingle or Gravel or Snow or Coal or Copper or Iron or Gold or Diamond or >=Tin and <=Nickel or Flagstone or ClayBank)){
                    blockFaces.Add(t,i,x,y,z);
                    continue;
                }
                string texture=Face(t,i);
                if(muted==null && y<0 && (cave || land.CrystalZone) &&
                   t is GrottoStone or GlowSoil or StarLeaves or Starwood or GlowCap or GlowRim or GlowGills or ClayBank){
                    muted=!land.Edited(cell) && (!cave || !rock!.Value.Hot) &&
                        land.Profile.GlowPatch(x,y,z)<(cave && dark?.36:.17);
                }
                if(muted==true)texture=t switch{
                    Starwood=>"quiet-wood",StarLeaves=>"quiet-leaf",GlowCap=>"quiet-cap",
                    GlowGills or GlowRim=>"quiet-rim",_=>texture
                };
                if(texture=="quiet-leaf")b.Quad(texture,i,x-.24*a.X,y-.24*a.Y,z-.24*a.Z);
                else if(Foliage(t)){
                    // Offset along the inward normal, retaining the same shared
                    // edges across the plane. No extra faces inside solid crowns.
                    string inner=t switch{StarLeaves=>"shade-leaf",Aspen=>"shade-aspen",_=>"shade-leaves"};
                    b.Quad(inner,i,x-.24*a.X,y-.24*a.Y,z-.24*a.Z);
                    if(i>=2 && next==Air)b.Frond(t,i,x,y,z,At(x,y-1,z)==Air,At(x,y+1,z)==Air);
                }
                bool upper=Valley.Pool(t) && land.Block(x,y+1,z)!=t;
                if(cave){
                    if(t==ClayBank)texture="grove-bank";
                    if(t==Water)texture=land.WaterColour(x,z) switch{
                        PoolColour.Amber=>"amber",PoolColour.Turquoise=>"turquoise",PoolColour.Purple=>"purple",_=>"deep-water"
                    };
                    if(t is GlowSoil or ClayBank && land.WaterColour(x,z)==PoolColour.Amber)texture="grove-violet";
                    if(t==GrottoStone){
                        if(rock!.Value.Hot)texture=y<=Valley.GroveLake+1?"grove-ember":"grove-basalt";
                        else if(y<Valley.GroveLake+16)texture=rock.Value.Kind switch{
                            TerrainKind.Desert=>"grove-shale",TerrainKind.Snow=>"grove-frost",_=>texture
                        };
                    }
                }
                if(muted==true && t is GrottoStone or GlowSoil or ClayBank)
                    texture=i==0?"quiet-floor":"muted-rock";
                else if(i==0 && texture=="grove-stone")texture="grove-floor";
                if(t==GrottoStone && land.CrystalZone && y is <Valley.LandingPool and >Valley.GroveRoof &&
                   Valley.WellZ-z is >=0 and <=Valley.DescentLength && land.DescentAt(Valley.WellZ-z).Pools!=null &&
                   !land.Edited(cell) &&
                   land.DescentShelf(x,z) is {Mineral:true} rim && y>=rim.Bed-2)
                    texture=i==0?"pale-limestone":"limestone";
                if(t==Water && land.CrystalZone && y>=Valley.LandingPool && Math.Abs(x)<24 && Math.Abs(z-Valley.WellZ)<24){
                    if(i>=2 && y>Valley.LandingPool && y<=RiverProfile.Sea)texture="grove-fall";
                    else if(i==0 && upper && land.ByFalls(x,z))texture="grove-surf";
                }
                if(t==Water && y<=Valley.LandingPool && y>Valley.GroveLake &&
                   land.DescentShelf(x,z) is {Wet:true} shelf){
                    if(shelf.Mineral && y<=shelf.Surface)texture="turquoise";
                    if(i>=2 && y>shelf.Surface && y<=shelf.WaterTop)texture="grove-fall";
                    if(i==0 && upper && y==shelf.Surface && shelf.Bed<=y-4 &&
                       land.DescentShelf(x,z+1).WaterTop>y+1)texture="grove-surf";
                }
                b.Quad(texture,i,x,y,z,1,upper?Valley.WaterSurface:1);
            }
        }
        b.light=0;
        blockFaces.Draw(b,cx*16,cy*16,cz*16);
        return b.Build() with {Overhang=data.Overhang,Plots=plots};
    }
    void Attach((int X,int Y,int Z) key){
        if(!cache.TryGetValue(key,out var model)){
            long probe=Probe.Begin();
            cache[key]=model=Chunk(key.X,key.Y,key.Z);
            Probe.End("generate and mesh",probe);
        }
        var item=new Visible(model);
        item.Cull(camera.Position,leftPlane,rightPlane);
        if(item.Terrain!=null)terrainPass.Children.Add(item.Terrain);
        if(item.Canopy!=null)canopyPass.Children.Add(item.Canopy);
        if(item.Clear!=null)clearPass.Children.Add(item.Clear);
        shown.Add(key,item);
    }
    internal int ShownRegions=>shown.Count;
    internal int WaitingRegions=>waiting.Count;
    internal int TerrainModels=>terrainPass.Children.Count+canopyPass.Children.Count+clearPass.Children.Count;
    // Attach waiting regions in queue order until the budget in milliseconds is spent, always at least one.
    // A budget of 0 attaches exactly one region, so a check can count without a clock.
    internal void StreamNext(double budget=0){
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        while(waiting.TryDequeue(out var key)){
            Attach(key);
            if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=budget)break;
        }
    }
    Vector3D leftPlane,rightPlane;
    internal void Look(ExplorerState p,bool? sharedTorch=null){
        FollowTorch(p,sharedTorch);
        var eye=p.Eye();var dir=p.Direction();
        if(p.ThirdPerson)Follow(p,ref eye,ref dir);
        else External=false;
        CameraEye=eye;CameraDirection=dir;
        // Ride updates the seat every frame. Keep its train on that same pose
        // between factory ticks, without refreshing the whole rail network.
        if(p.Driving is {} engine && trackModels.TryGetValue(engine,out var visual))
            visual.PositionCars(engine,engine.Presentation(1));
        SyncGroundDrops();
        camera.Position=new(eye.X,eye.Y,eye.Z);camera.LookDirection=new(dir.X,dir.Y,dir.Z);
        if(land.CrystalZone)WellHaze();
        GroveMist();
        var forward=camera.LookDirection*Math.Tan(camera.FieldOfView*Math.PI/360);
        var lateral=new Vector3D(-dir.Z,0,dir.X);lateral.Normalize();
        leftPlane=forward+lateral;rightPlane=forward-lateral;
        foreach(var item in shown.Values)item.Cull(camera.Position,leftPlane,rightPlane);
        var here=Cell.At(p.Feet).Region;
        // Hysteresis around region seams keeps small jumps from churning the cache.
        if(centre is { } prior && p.Feet.Y>=prior.Y*16-4 && p.Feet.Y<prior.Y*16+20)here.Y=prior.Y;
        if(centre==here && invalid.Count==0 && horizontal==p.HorizontalRegions && vertical==p.VerticalRegions){
            return;
        }
        horizontal=p.HorizontalRegions;vertical=p.VerticalRegions;
        camera.FarPlaneDistance=16*Math.Sqrt(2*Math.Pow(horizontal+1,2)+Math.Pow(vertical+1.3,2));
        bool InRange((int X,int Y,int Z) k,int spare=0)=>
            Math.Abs(k.X-here.X)<=horizontal+spare && Math.Abs(k.Z-here.Z)<=horizontal+spare &&
            Math.Abs(k.Y-here.Y)<=vertical+spare;
        bool first=centre==null;
        foreach(var key in cache.Keys)
            if(invalid.Contains(key) || !InRange(key,1))cache.Remove(key);
        foreach(var (key,model) in shown){
            if(cache.ContainsKey(key) && InRange(key))continue;
            if(model.Terrain!=null)terrainPass.Children.Remove(model.Terrain);
            if(model.Canopy!=null)canopyPass.Children.Remove(model.Canopy);
            if(model.Clear!=null)clearPass.Children.Remove(model.Clear);
            shown.Remove(key);
        }
        centre=here;
        TrimLight(here);
        land.Trim(here.X,here.Z,horizontal+1,here.Y,vertical+1);
        waiting.Clear();
        // Distance orders work. Each radius clips only its own axis.
        for(int layer=0;layer<=Math.Max(horizontal,vertical);layer++){
            int r=Math.Min(layer,horizontal),h=Math.Min(layer,vertical);
            for(int y=here.Y-h;y<=here.Y+h;y++)
            for(int z=here.Z-r;z<=here.Z+r;z++)
            for(int x=here.X-r;x<=here.X+r;x++){
                var key=(x,y,z);
                if(Math.Max(Math.Abs(y-here.Y),Math.Max(Math.Abs(x-here.X),Math.Abs(z-here.Z)))!=layer ||
                   shown.ContainsKey(key) || land.EmptySky(x,y,z))continue;
                if(layer<=1 || first && layer<=2 && y>=0 || cache.ContainsKey(key))Attach(key);
                else waiting.Enqueue(key);
            }
        }
        invalid.Clear();
        ShowMills();
    }
}
