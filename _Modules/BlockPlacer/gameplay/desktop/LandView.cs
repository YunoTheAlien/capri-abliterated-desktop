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
    sealed record Layers(Model3DGroup Terrain,Model3DGroup Canopy,Model3DGroup Clear,Glow[]? Sources=null);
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
    readonly Queue<(int X,int Y,int Z)> waiting=[];
    internal bool Streaming=>waiting.Count>0;
    int horizontal,vertical;
    internal bool Loaded(int x,int y,int z)=>shown.ContainsKey((x,y,z));
    internal int RegionCount=>shown.Count;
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
            string source=Reviewed(name) is string id?"Terrain/Reviewed/"+id:path+name;
            image=new BitmapImage(new Uri("pack://application:,,,/BlockPlacer;component/"+source+".png"));
            image.Freeze();pictures[name]=image;
        }
        return image;
    }
    // Keep confirmed native tiles separate from LandTiles sheets, which span a region.
    static string? Reviewed(string name)=>name switch{
        "leaves"=>"spring-myrtle","turf"=>"grass-block-top","loam"=>"dry-loam",
        "sand"=>"shell-sand","gravel_stone"=>"creek-gravel","snow"=>"wind-snow",
        "bark"=>"ironbark","clay"=>"clay","grove-leaf"=>"lantern-crown",
        "grove-floor"=>"grotto-floor","grove-stone"=>"grotto-wall","grove-cap"=>"orchid-cap",
        "grove-moss"=>"glow-moss","grove-wood"=>"bloom-bark",_=>null
    };
    static bool TerrainSheet(string name)=>name is "turf" or "loam" or "turf-edge" or "sand" or "limestone"
        or "cobbles" or "brick" or "flagstone" or "gravel_stone" or "clay" or "snow" or "snow-bank" or "ice"
        or "bark" or "trunk_white_side" or "planks" or "stone_coal" or "stone_copper" or "stone_iron" or "stone_gold" or "stone_diamond";
    static ImageBrush TerrainBrush(string name){
        var brush=new ImageBrush(Art(name)){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        return brush;
    }
    static bool Foliage(Tile tile)=>tile is Leaves or Aspen or StarLeaves;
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
            if(name is "amber" or "turquoise" or "purple" or "deep-water"){
                paint=new EmissiveMaterial(WaterBrush(false,name switch{
                    "amber"=>PoolColour.Amber,"purple"=>PoolColour.Purple,"turquoise"=>PoolColour.Turquoise,_=>PoolColour.Natural}));
                paint.Freeze();return materials[name]=paint;
            }
            if(name is "grove-fall" or "grove-surf")return materials[name]=Spray(name=="grove-surf");
            if(name.StartsWith("grove-") || name=="spray-leaf")return materials[name]=GrovePaint(name);
            if(name.StartsWith('!')){
                paint=new EmissiveMaterial(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+name[1..])));
                paint.Freeze();return materials[name]=paint;
            }
            Brush brush=name is "water" or "subsurface"?WaterBrush(name=="subsurface"):name=="shrub"?Shrub():TerrainBrush(name);
            paint=new DiffuseMaterial(brush);
            paint.Freeze();materials[name]=paint;
        }
        return paint;
    }
    static string Face(Tile t,int side)=>t switch{
        PrismBase=>"grove-prism",GrottoStone=>"grove-stone",GlowSoil=>side==0?"grove-moss":"grove-bank",
        Starwood=>"grove-wood",StarLeaves=>"grove-leaf",
        GlowCap=>"grove-cap",GlowGills=>"grove-gill",GlowRim=>"grove-rim",GlowStem=>"grove-stem",
        Grass=>side==0?"turf":side==1?"loam":"turf-edge",Dirt=>"loam",Sand=>"sand",Stone=>"limestone",
        Cobble=>"cobbles",Planks=>"planks",Log=>side<2?"end-grain":"bark",
        Birch=>side<2?"trunk_white_top":"trunk_white_side",Leaves=>"leaves",Aspen=>"leaves_aspen",
        Brick=>"brick",Shingle=>"shingle",Glass=>"glass",Gravel=>"gravel_stone",Snow=>"snow",Ice=>"ice",
        Coal=>"stone_coal",Copper=>"stone_copper",Iron=>"stone_iron",Gold=>"stone_gold",Diamond=>"stone_diamond",
        Lava=>"grove-lava",Water=>"water",Floor=>"#342F33",ClayBank=>"clay",CopperRoof=>"#98452B",_=>"flagstone"
    };
    sealed partial class Batch
    {
        // Fill plain buffers, then hand each complete mesh to WPF once.
        sealed class Faces{
            public readonly List<Point3D> Positions=[];
            public readonly List<Vector3D> Normals=[];
            public readonly List<Point> TextureCoordinates=[];
            public readonly List<int> TriangleIndices=[];
            public MeshGeometry3D Finish()=>new(){
                Positions=new(Positions),Normals=new(Normals),
                TextureCoordinates=new(TextureCoordinates),TriangleIndices=new(TriangleIndices)
            };
        }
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
        readonly Dictionary<string,Faces> meshes=[];
        readonly List<(string Name,Faces Mesh)> full=[];
        Faces Layer(string name,int face,double x,double y,double z,out double u0,out double v0,out double u1,out double v1){
            u0=v0=0;u1=v1=1;
            if(name.StartsWith("grove-",StringComparison.Ordinal) && Reviewed(name)==null){
                // Unwrap in world coordinates. Use matching texel boundaries on
                // either side of every region, including negative positions.
                int span=name switch{
                    "grove-fall" or "grove-surf"=>GroveSpan,
                    "grove-lava"=>128,"grove-ember"=>64,_=>8
                };
                int u=(int)Math.Floor(face switch{2=>-z-1,3=>z,5=>-x-1,_=>x});
                int v=(int)Math.Floor(face switch{0=>z,1=>-z-1,_=>-y-1});
                u0=(u&(span-1))/(double)span;u1=u0+1d/span;
                v0=(v&(span-1))/(double)span;v1=v0+1d/span;
            }
            if(name is "water" or "amber" or "turquoise" or "purple" or "deep-water"){
                u0=((int)x&3)*.25;u1=u0+.25;
                v0=((int)(face<2?z:y)&3)*.25;v1=v0+.25;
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
            if(!meshes.TryGetValue(name,out var mesh))meshes[name]=mesh=new();
            else if(mesh.Positions.Count>=24000){
                full.Add((name,mesh));meshes[name]=mesh=new();
            }
            return mesh;
        }
        public void Quad(string name,int face,double x,double y,double z,double w=1,double h=1,double d=1,bool repeat=false,int drift=0){
            var mesh=Layer(name,face,x,y,z,out var u0,out var v0,out var u1,out var v1);
            var n=sides[face];
            if(repeat){u1=n.X==0?w:d;v1=n.Y==0?h:d;}
            if(drift!=0){
                u0=(drift&3)*.25;v0=(drift>>2)*.25;u1=u0+.25;v1=v0+.25;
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
            mesh.TextureCoordinates.Add(new(u0,v1));mesh.TextureCoordinates.Add(new(u1,v1));
            mesh.TextureCoordinates.Add(new(u1,v0));mesh.TextureCoordinates.Add(new(u0,v0));
            var a=mesh.TriangleIndices;
            a.Add(i);a.Add(i+1);a.Add(i+2);a.Add(i);a.Add(i+2);a.Add(i+3);
        }
        public void Prop(Tile t,int x,int y,int z){
            if(Valley.Detail(t)){VillageArt(t,x,y,z);return;}
            if(Valley.Device(t)){DeviceArt(t,x,y,z,t==Hopper?4:0);return;}
            void Box(string name,double a,double b,double c,double w,double h,double d){
                for(int i=0;i<6;i++)Quad(name,i,x+a,y+b,z+c,w,h,d);
            }
            if(t is Lightvine or GlowFern or PrismTip or PrismCluster){CaveDetail(t,x,y,z);return;}
            if(Valley.CosmicPlant(t)){CosmicProp(t,x,y,z);return;}
            switch(t){
                case Anvil:case Table:case Spot:case Chest:case Oven:
                    Station(t,x,y,z);break;
                case Wheel3:case Wheel5:case Wheel7:case Watermill:case DoubleBellows:case TripHammer:case Axle:case WoodGear:case IronGear:case CastGear:break; // Moving assemblies are separate from the chunk.
                case MillCasting:case BuildSite:case EtchingTank:case SandMould:case GearMould:case PouredGear:case Crucible:case HotCrucible:
                    CastArt(t,x*32d+16,y*32d,z*32d+16);break;
                case JoinerBench:case Stonecutter:FinishingBench(t,x,y,z);break;
                case SolderBench:SolderStation(x,y,z);break;
                case HandStone:Grinder(x,y,z,false);break;
                case GlowReed:case Bellcap:case StarQuartz:
                    Grove(t,x,y,z);break;
                case Pedestal:
                    Box("#22202B",.04,0,.04,.92,.13,.92);
                    Box("#927350",.08,.12,.08,.84,.07,.84);
                    Box("#413846",.15,.19,.15,.7,.14,.7);
                    Box("#272638",.23,.33,.23,.54,.34,.54);
                    Box("#776044",.14,.67,.14,.72,.08,.72);
                    Box("#292B3F",.08,.75,.08,.84,.12,.84);
                    Box("#B79256",.1,.87,.1,.8,.046,.8);
                    Box("#246070",.18,.915,.18,.64,.03,.64);
                    Box("#62E5FA",.29,.945,.29,.42,.025,.42);
                    for(int i=0;i<4;i++){
                        double u=i%2==0?.15:.76,v=i<2?.15:.76;
                        Box("#9E703D",u,.86,v,.09,.14,.09);
                        double rune=.30+i*.12;
                        foreach(double edge in new[]{.209,.764}){
                            Box("#48E1FD",rune,.43,edge,.04,.17,.027);
                            Box("#48E1FD",edge,.43,rune,.027,.17,.04);
                        }
                    }
                    break;
                case MatterForge:ArcKiln(x,y,z);break;
                case Forge:case CopperRoof:
                    Masonry(t,x,y,z);break;
                case CarrotTop:case PotatoEye:case RipeCarrots:case RipePotatoes:
                case RipeBush:case BerryBush:case Sprout:case GreenWheat:case RipeWheat:case Cactus:
                case Mushrooms:case Sapling:case BirchSapling:case Apple:
                    Orchard(t,x,y,z);break;
                case Flower:
                    Box("#42713C",.455,0,.47,.076,.52,.068);
                    Box("#739E39",.315,.14,.45,.15,.1,.10);
                    Box("#89B83A",.22,.21,.42,.13,.09,.13);
                    Box("#558539",.53,.24,.44,.12,.09,.12);
                    Box("#95C64A",.64,.31,.42,.11,.08,.14);
                    Box("#FA8E29",.36,.435,.36,.28,.095,.28);
                    Box("#FFD65B",.275,.49,.425,.45,.11,.15);
                    Box("#FFB332",.425,.49,.275,.15,.11,.45);
                    Box("#FFF09D",.418,.56,.418,.164,.09,.164);
                    break;
                case Flint:
                    Nodule(x*32d+16,32d*y,z*32d+16,9,7,6,x%17+z%23);break;
                case Rock:
                    Box("limestone",.19,0,.31,.38,.19,.32);
                    Box("flagstone",.61,0,.51,.23,.13,.26);break;
                case Branch:
                    Box("bark",.1,0,.42,.81,.1,.11);Box("bark",.35,0,.25,.1,.09,.2);break;
                default:
                    Box("#619638",.39,0,.51,.09,.44,.11);
                    Box("#84AF32",.26,0,.4,.11,.26,.09);
                    Box("#57872D",.56,0,.28,.07,.33,.07);
                    break;
            }
        }
        public Layers Build(){
            var layers=new Layers(new(),new(),new());
            Material? solid=null;
            foreach(var (name,mesh) in meshes)full.Add((name,mesh));
            foreach(var (name,mesh) in full){
                var group=name switch{
                    "glass" or "water" or "amber" or "turquoise" or "purple" or "deep-water" or "grove-fall" or "grove-surf"=>layers.Clear,
                    "leaves" or "leaves_aspen" or "shade-leaves" or "shade-aspen" or "shade-leaf" or "grove-leaf"
                        or "spray-leaves" or "spray-aspen" or "spray-leaf"=>layers.Canopy,
                    _=>layers.Terrain
                };
                var material=name=="palette"?(solid??=patches.Count>0?Coat():Palette()):Paint(name);
                var model=new GeometryModel3D(mesh.Finish(),material);
                if(name.StartsWith("spray-",StringComparison.Ordinal))model.BackMaterial=material;
                if(name is "water" or "grove-fall" or "grove-surf")model.BackMaterial=Paint("subsurface");
                if(name is "grove-lava" or "amber" or "turquoise" or "purple" or "deep-water")model.BackMaterial=model.Material;
                if(name=="grove-fall")model.Geometry.Freeze();
                else if(group==layers.Clear)model.Freeze();
                // Draw the inset leaves first, then the open outer crown.
                if(name.StartsWith("shade-",StringComparison.Ordinal))group.Children.Insert(0,model);
                else group.Children.Add(model);
            }
            if(produce!=null)foreach(var fruit in produce)layers.Terrain.Children.Add(fruit);
            layers.Terrain.Freeze();layers.Canopy.Freeze();
            if(!meshes.ContainsKey("grove-fall"))layers.Clear.Freeze();
            return layers;
        }
    }
    static void Light(Viewport3D v){
        v.Children.Add(new ModelVisual3D{Content=new AmbientLight(Color.FromRgb(156,155,164))});
        v.Children.Add(new ModelVisual3D{Content=new DirectionalLight(Color.FromRgb(132,125,110),new Vector3D(-.42,-1,-.23))});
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
    public static Viewport3D Cube(Tile t,int size){
        var model=Icon(t);
        var v=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        var dir=new Vector3D(-2.6,-2,-3.6);
        double span=t switch{
            _ when Valley.CosmicStarter(t)=>.93,
            _ when Valley.CosmicPlant(t)=>1.26,
            Flower or Branch or Rock or Sprout or CarrotTop or PotatoEye=>1,Tuft=>.75,
            Apple or Sapling or BirchSapling or Mushrooms or BerryBush or RipeBush or GreenWheat or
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
        View.Children.Add(localLight);
        // Finish opaque faces in every chunk before any cutout writes depth.
        View.Children.Add(terrainPass);View.Children.Add(fauna);View.Children.Add(actor);View.Children.Add(canopyPass);View.Children.Add(clearPass);
        if(land.CrystalZone)View.Children.Add(wellShade);
        View.Children.Add(mist);
        land.PartChanged+=ShowRestingPart;
        foreach(var work in land.RestingParts)ShowRestingPart(work.Station!.Value);
        RenderOptions.SetEdgeMode(View,EdgeMode.Aliased);
        land.Changed+=p=>{
            invalid.Add(p.Region);
            foreach(var d in sides)invalid.Add((p+d).Region);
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
        Tile At(int x,int y,int z)=>(x>>4)==cx && (y>>4)==cy && (z>>4)==cz
            ?data[Valley.ChunkData.Index(x,y,z)]:land.Block(x,y,z);
        bool BesideSnow(int x,int y,int z)=>At(x,y,z)==Snow || At(x,y+1,z)==Snow;
        static bool Ground(Tile t)=>t is Grass or Dirt or Stone or Cobble or Gravel or Brick or Flagstone or Sand;
        var b=new Batch();
        // Faces and vertical neighbours share the column's climate.
        int rockX=0,rockZ=0;
        (bool Hot,TerrainKind Kind)? rock=null;
        Glow[]? sources=null;
        for(int z=cz*16;z<cz*16+16;z++)for(int x=cx*16;x<cx*16+16;x++)
        for(int y=data.Top;y>=cy*16;y--){
            var t=data[Valley.ChunkData.Index(x,y,z)];
            if(t==Air)continue;
            if(y<=Valley.GroveRoof && t is PrismCluster or PrismTip or Lightvine or Starcap or GlowGills)
                Gather(ref sources,t,x,y,z);
            if(ColonyBlocks.Shaped(t)){
                // A shared snapshot can be skipped in its entirety only when
                // every neighbour closes its side. Leave gaps in frames open.
                foreach(var side in sides){
                    var at=new Cell(x,y,z)+side;
                    var neighbour=land.Block(at);
                    if(ColonyBlocks.Shaped(neighbour)?land.DesignAt(at)!.FillsCell:!Exposed(CustomBlock,neighbour) && neighbour!=CopperRoof)continue;
                    b.Design(land.DesignAt(new(x,y,z))!,x,y,z);break;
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
            if(t is PrismBase or PrismTip){
                var above=At(x,y+1,z);
                bool open=above==Air;
                b.Column(x,y,z,t==PrismTip || open,At(x,y-1,z)!=PrismBase,above is not (PrismBase or PrismTip));
                continue;
            }
            if(Valley.Model(t) || t==CopperRoof){b.Prop(t,x,y,z);continue;}
            for(int i=0;i<6;i++){
                var a=sides[i];
                int nx=x+a.X,ny=y+a.Y,nz=z+a.Z;
                var next=At(nx,ny,nz);
                if(!Exposed(t,next) || ColonyBlocks.Shaped(next) && land.DesignAt(new(nx,ny,nz))!.FillsCell)continue;
                if(i==0 && (next==Air || Valley.Loose(next)) && Ground(t) &&
                    (data.MayHaveSnow || (y&15)==15 || (x&15) is 0 or 15 || (z&15) is 0 or 15)){
                    int mask=(BesideSnow(x-1,y,z)?1:0)|(BesideSnow(x+1,y,z)?2:0)
                        |(BesideSnow(x,y,z-1)?4:0)|(BesideSnow(x,y,z+1)?8:0);
                    if(mask!=0){
                        b.Quad("drift-"+Face(t,0),0,x,y,z,drift:mask);
                        continue;
                    }
                }
                if(t==Snow && i>=2 && Ground(At(x,y-1,z)) && At(x,y+1,z)!=Snow){
                    b.Quad("snow-bank",i,x,y,z);
                    continue;
                }
                bool cave=y<=Valley.GroveRoof+1 && y>=Valley.GroveLake-10;
                // Only opaque cubes with repeating textures can share a rectangle.
                if(t is Grass or Dirt or Sand or Stone or Cobble or Planks or Log or Birch or Brick or
                    Shingle or Gravel or Snow or Coal or Copper or Iron or Gold or Diamond or Flagstone || t==ClayBank && !cave){
                    blockFaces.Add(t,i,x,y,z);
                    continue;
                }
                string texture=Face(t,i);
                if(Foliage(t)){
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
                    if(i==0 && upper)Gather(ref sources,t,x,y,z,land.WaterColour(x,z));
                    if(t is GlowSoil or ClayBank && land.WaterColour(x,z)==PoolColour.Amber)texture="grove-violet";
                    if(t==GrottoStone){
                        if(rock==null || rockX!=x || rockZ!=z){
                            rock=land.CaveRock(x,z);rockX=x;rockZ=z;
                        }
                        if(rock.Value.Hot)texture=y<=Valley.GroveLake+1?"grove-ember":"grove-basalt";
                        else if(y<Valley.GroveLake+16)texture=rock.Value.Kind switch{
                            TerrainKind.Desert=>"grove-shale",TerrainKind.Snow=>"grove-frost",_=>texture
                        };
                    }
                }
                if(i==0 && texture=="grove-stone")texture="grove-floor";
                if(t==Water && land.CrystalZone && y>=Valley.LandingPool && Math.Abs(x)<24 && Math.Abs(z-Valley.WellZ)<24){
                    if(i>=2 && y>Valley.LandingPool && y<=RiverProfile.Sea)texture="grove-fall";
                    else if(i==0 && upper && land.ByFalls(x,z))texture="grove-surf";
                }
                if(t==Water && i>=2 && y<Valley.LandingPool && y>Valley.GroveLake &&
                   land.DescentShelf(x,z) is {Wet:true} shelf && y==shelf.Bed+2)texture="grove-fall";
                b.Quad(texture,i,x,y,z,1,upper?Valley.WaterSurface:1);
            }
        }
        blockFaces.Draw(b,cx*16,cy*16,cz*16);
        return b.Build() with {Sources=sources};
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
    internal void Look(ExplorerState p){
        var eye=p.Eye();var dir=p.Direction();
        if(p.ThirdPerson)Follow(p,ref eye,ref dir);
        else External=false;
        CameraEye=eye;CameraDirection=dir;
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
            Illuminate();return;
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
        sample=null;Illuminate();
        ShowMills();
    }
}
