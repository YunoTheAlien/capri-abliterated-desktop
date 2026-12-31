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
    const int DropGrid=48;
    internal const double ItemDepth=2d/32,ItemSpan=16d/32,BlockSpan=12d/32;
    // Owner selection 3296, first tile: one uniform layer on the work
    // surface. Keep the cached two-layer drop and the held tool untouched.
    internal const double BenchItemDepth=1d/32;
    internal static readonly Matrix3D BenchFace=FlatTool();
    static Matrix3D FlatTool(){
        var m=Matrix3D.Identity;
        m.Scale(new(1,1,BenchItemDepth/ItemDepth));
        m.Translate(new(0,-ItemSpan/2,0));
        m.Rotate(new Quaternion(new(0,0,1),-35));
        return m;
    }
    static readonly Dictionary<(Tile,Tile,SwordHilt),Model3D> dropArt=[];
    readonly ModelVisual3D drops=new();
    sealed class Pickup(ModelVisual3D visual,System.Numerics.Vector3 origin,double angle,double offset,bool onBench)
    {
        public readonly ModelVisual3D Visual=visual;
        public readonly System.Numerics.Vector3 Origin=origin;
        public readonly double Angle=angle,Offset=offset;
        public readonly bool OnBench=onBench;
        public int Age;
    }
    readonly List<Pickup> pickups=[];
    readonly List<ModelVisual3D> groundModels=[];
    // Where each ground drop sits and faces: it turns slowly about its spot and bobs, as the drops of 3D block games do.
    readonly List<(Point3D At,double Yaw,GroundDrop Drop,long Start)> groundPlaces=[];
    long groundTime;
    double groundSpin;
    int groundRevision=-1;
    Cell groundEye;
    internal int GroundModelCount=>groundModels.Count;
    internal Point3D GroundPosition(Cell cell){
        int i=groundPlaces.FindIndex(place=>place.Drop.At==cell);
        return groundModels[i].Transform.Transform(new Point3D());
    }
    // Static loot only needs rebuilding on a cell change or a pile edit.
    // Keep distant piles in the world without keeping their WPF models alive.
    void SyncGroundDrops(){
        var eye=Cell.At(CameraEye);
        if(groundRevision==land.DropRevision && groundEye==eye)return;
        // Keep only active flights across a camera or pile rebuild. A fresh local
        // drop gets its first frame even when producing the art took a long time.
        var previous=groundRevision;
        Dictionary<GroundDrop,long>? flights=null;
        foreach(var place in groundPlaces)
            if(groundTime-place.Start<GroundDrop.HopMs)
                (flights??=new(ReferenceEqualityComparer.Instance))[place.Drop]=place.Start;
        groundRevision=land.DropRevision;
        groundEye=eye;
        foreach(var model in groundModels)drops.Children.Remove(model);
        groundModels.Clear();groundPlaces.Clear();
        foreach(var pile in land.NearbyDrops(eye,24).GroupBy(d=>d.At)){
            var pos=pile.Key.Centre;
            var delta=CameraEye-pos;
            if(delta.LengthSquared()>24*24)continue;
            double angle=Math.Atan2(delta.X,delta.Z);
            int n=0;
            foreach(var d in pile){
                double offset=(n%2==0?-1:1)*((n+1)/2)*.34;
                var at=new Point3D(pos.X+Math.Cos(angle)*offset,pos.Y-.43,pos.Z-Math.Sin(angle)*offset);
                var model=ShowDrop(d.Part.Item,Air,at,angle*180/Math.PI+12,finish:d.Part.Finish);
                long start=groundTime-GroundDrop.HopMs;
                if(d.Launch.HasValue){
                    if(flights!=null && flights.TryGetValue(d,out long active))start=active;
                    else if(previous>=0 && d.LaunchRevision>previous)start=groundTime;
                    else if(d.LaunchRevision==0)start=groundTime-(Environment.TickCount64-d.Started);
                }
                groundModels.Add(model);groundPlaces.Add((at,angle*180/Math.PI+12,d,start));
                if(++n==3)break;
            }
        }
        SpinGroundDrops(0);
    }
    internal bool ShowingDrops=>pickups.Count!=0 || chips.Count!=0 || groundModels.Count!=0 || StreamingMatter;
    internal static Point3D HopPosition(Point3D from,Point3D to,double t){
        // Accelerate the fall so even loot from a high block rises at first.
        var pos=from+(to-from)*t;
        pos.Y=from.Y+(to.Y-from.Y)*t*t+2.1*t*(1-t);
        return pos;
    }
    void SpinGroundDrops(int ms){
        if(groundModels.Count==0)return;
        groundTime+=ms;
        groundSpin=(groundSpin+ms*.09)%360;
        double bob=.05+.05*Math.Sin(groundSpin*Math.PI/90);
        for(int i=0;i<groundModels.Count;i++){
            var (at,yaw,drop,launched)=groundPlaces[i];
            if(drop.Launch is {} start && groundTime-launched is >=0 and <GroundDrop.HopMs and var elapsed){
                double t=elapsed/(double)GroundDrop.HopMs;
                var from=new Point3D(start.X,start.Y,start.Z);
                // A straight vertical hop disappears when looking down at the
                // ground. Kick same-cell loot sideways, then return to its cell.
                bool vertical=Math.Abs(from.X-at.X)<.01 && Math.Abs(from.Z-at.Z)<.01;
                // Close ground finds start at the feet of the model. Launching
                // from the block centre sends them above the first-person view.
                if(vertical && from.Y-at.Y is >0 and <.5)at.Y+=1.55*t*(1-t);
                else at=HopPosition(from,at,t);
                if(vertical){
                    double angle=(yaw-12)*Math.PI/180;
                    double kick=.24*4*t*(1-t);
                    at.X+=Math.Cos(angle)*kick;
                    at.Z-=Math.Sin(angle)*kick;
                }
                yaw+=180*(1-t);
            }
            var m=Matrix3D.Identity;
            m.Rotate(new Quaternion(new Vector3D(0,1,0),yaw+groundSpin));
            m.Translate(new(at.X,at.Y+bob,at.Z));
            ((MatrixTransform3D)groundModels[i].Transform).Matrix=m;
        }
    }
    readonly List<ModelVisual3D> chips=[];
    Cell broken;
    int elapsed;
    internal void BreakChips(Cell at,Tile source){
        if(!BlockDrop(source) || source==CustomBlock)return;
        MoveChips(350);
        broken=at;elapsed=0;
        for(int i=0;i<7;i++)chips.Add(ShowDrop(source,Air,new(),0));
        MoveChips(0);
    }
    void MoveChips(int ms){
        if(chips.Count==0)return;
        elapsed+=ms;
        if(elapsed>=340){
            foreach(var chip in chips)drops.Children.Remove(chip);
            chips.Clear();return;
        }
        double t=elapsed/340d;
        var p=broken.Centre;
        for(int i=0;i<chips.Count;i++){
            var m=Matrix3D.Identity;
            double s=(.21+.06*(i%3))*(1-t*t),a=i*2.4,r=.1+t*.54;
            m.Scale(new(s,s*.7,s));
            m.Rotate(new Quaternion(new(1,2,0),i*75+t*173));
            m.Translate(new(p.X+r*Math.Cos(a),p.Y+(.36+i*.1)*t-1.18*t*t,p.Z+r*Math.Sin(a)));
            ((MatrixTransform3D)chips[i].Transform).Matrix=m;
        }
    }
    void RemovePickup(int index){
        drops.Children.Remove(pickups[index].Visual);
        pickups.RemoveAt(index);
    }
    void ShowFinishedTool(Cell station,Tile item,ToolStats tool){
        var at=station.Centre;
        var kind=land.Block(station);
        if(StockName(kind) is {} id && stock.Value.TryGetValue(id,out var model)){
            var b=model.Bounds;
            at.Y=station.Y+(float)(b.Y+b.SizeY);
        }else at.Y+=.5f;
        if(kind==Anvil)at.X+=2f/32; // centre the tool on the face, not the horn
        ShowCollection(at,item,tool);
    }
    // Short previews are only for deliberate collections and bench work.
    void ShowCollection(System.Numerics.Vector3 at,Tile item,ToolStats? tool){
        var delta=CameraEye-at;
        if(delta.LengthSquared()>12*12)return;
        if(pickups.Count>=24)RemovePickup(0);
        double angle=Math.Atan2(delta.X,delta.Z);
        int sibling=pickups.Count(p=>p.Origin==at);
        double offset=(sibling%2==0?-1:1)*((sibling+1)/2)*.39;
        try{
            var visual=ShowDrop(item,tool?.Head??Air,new(at.X,at.Y,at.Z),angle*180/Math.PI,tool?.Hilt??default);
            var pop=new Pickup(visual,at,angle,offset,tool.HasValue);
            pickups.Add(pop);
            if(pop.OnBench)PosePickup(pop);
        }catch(InvalidOperationException e){
            // A failed WPF readback must not interrupt the other stack
            // awards. No blank model is cached; retry on the next pickup.
            System.Diagnostics.Trace.TraceWarning("Drop preview {0}: {1}",item,e.Message);
        }
    }
    internal void AdvanceDrops(int ms){
        MoveChips(ms);
        SpinGroundDrops(ms);
        for(int i=pickups.Count-1;i>=0;i--){
            var pop=pickups[i];
            pop.Age+=ms;
            if(pop.Age>=900){RemovePickup(i);continue;}
            PosePickup(pop);
        }
    }
    static void PosePickup(Pickup pop){
        double t=pop.Age/900d,slide=Math.Clamp((t-.64)/.36,0,1);
        double spread=pop.Offset*Math.Min(1,t*5),rise=Math.Sin(Math.PI*t);
        var p=pop.Origin;
        var m=pop.OnBench?BenchFace:Matrix3D.Identity;
        if(pop.OnBench)
            m.Rotate(new Quaternion(new(1,0,0),-90+25*rise));
        m.Scale(new(1-slide,1-slide,1-slide));
        m.Rotate(new Quaternion(new(0,1,0),pop.Angle*180/Math.PI+(pop.OnBench?0:33*t-12)));
        double lift=pop.OnBench?BenchItemDepth/2+.002+.1*rise:.08+.35*rise+slide*.55;
        m.Translate(new(p.X+Math.Cos(pop.Angle)*spread,p.Y+lift,p.Z-Math.Sin(pop.Angle)*spread));
        ((MatrixTransform3D)pop.Visual.Transform).Matrix=m;
    }
    internal ModelVisual3D ShowDrop(Tile item,Tile head,Point3D at,double yaw,SwordHilt hilt=default,BoundaryChoice? finish=null){
        var transform=Matrix3D.Identity;
        transform.Rotate(new Quaternion(new Vector3D(0,1,0),yaw));
        transform.Translate(new(at.X,at.Y,at.Z));
        var art=finish==null?DropModel(item,head,hilt):BlockMiniature(item,finish);
        var view=new ModelVisual3D{Content=art,Transform=new MatrixTransform3D(transform)};
        drops.Children.Add(view);
        return view;
    }

    // Moving machinery is an inventory part, not a chunk of terrain.
    internal static bool BlockDrop(Tile item)=>item==Cactus || Valley.WorldTile(item) && Valley.Solid(item) &&
        !Valley.IsShaft(item) && !Valley.Wheel(item) && item is not (Floor or TripHammer or DoubleBellows or MillFront);
    internal static Model3D DropModel(Tile item,Tile head=Air,SwordHilt hilt=default){
        var key=(item,head,hilt);
        if(dropArt.TryGetValue(key,out var cached))return cached;
        var model=BlockDrop(item) || item is PackedTrain or PackedCart?BlockMiniature(item):ItemCutout(item,head,hilt);
        model.Freeze();
        return dropArt[key]=model;
    }
    // Anchor on the lowest occupied point. Terrain keeps its real six faces,
    // and shaped/placeable blocks retain their original proportions.
    static Model3D BlockMiniature(Tile item,BoundaryChoice? finish=null){
        var model=new Model3DGroup();
        if(item==PackedTrain)model.Children.Add(StandingStock(false,true));
        else if(item==PackedCart)model.Children.Add(RailSample("cart"));
        else if(finish!=null)model.Children.Add(PartMesh(item,finish));
        else if(BoundaryParts.Supports(item))model.Children.Add(DesignModel(BoundaryParts.Icon(item)));
        else if(ColonyBlocks.Decor(item))model.Children.Add(DesignModel(ColonyBlocks.Shape(item)));
        else {
            var layers=Icon(item);
            model.Children.Add(layers.Terrain);model.Children.Add(layers.Canopy);model.Children.Add(layers.Clear);
        }
        var b=model.Bounds;
        if(b.IsEmpty)throw new InvalidOperationException("Empty block drop: "+item);
        var move=Matrix3D.Identity;
        move.Translate(new(-b.X-b.SizeX/2,-b.Y,-b.Z-b.SizeZ/2));
        double scale=BlockSpan/Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ));
        move.Scale(new(scale,scale,scale));
        model.Transform=new MatrixTransform3D(move);
        return model;
    }

    // Atlas cells and miniatures without authored sprites get the very same
    // inventory projection, rasterised once per variant on the UI thread.
    static uint[] DropPixels(Tile item,Tile head,SwordHilt hilt){
        const int n=DropGrid;
        var pixels=new uint[n*n];
        if(InventoryPixels.Items.Contains(item)){
            InventoryPixels.Source(item,head,hilt).CopyPixels(pixels,n*4,0);
            return pixels;
        }
        var visual=head!=Air && IsTool(item)?ToolIcon(item,n,head,hilt):WorkshopWindow.ItemArt(item,n);
        visual.Measure(new(n,n));visual.Arrange(new(0,0,n,n));visual.UpdateLayout();
        var target=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);
        target.Render(visual);
        // WPF's emissive-only triangles contribute RGB without alpha. Keep
        // their colour before converting the premultiplied buffer.
        target.CopyPixels(pixels,n*4,0);
        if(!pixels.Any(c=>c!=0)){
            target.Render(visual);
            target.CopyPixels(pixels,n*4,0);
        }
        for(int i=0;i<pixels.Length;i++){
            uint c=pixels[i],a=c>>24;
            if(c==0 || a==255)continue;
            if(Math.Max(c&255,Math.Max((c>>8)&255,(c>>16)&255))>a){
                pixels[i]=c|0xff000000;
                continue;
            }
            uint Channel(int shift)=>((c>>shift)&255)*255/a;
            pixels[i]=a<<24|Channel(16)<<16|Channel(8)<<8|Channel(0);
        }
        return pixels;
    }

    // Run-length faces rather than a box per pixel. Empty pixels (including
    // holes inside a handle) have no triangles and cannot mask terrain.
    static Model3D ItemCutout(Tile item,Tile head,SwordHilt hilt){
        const int n=DropGrid;
        const double z=ItemDepth/2;
        var pixels=DropPixels(item,head,hilt);
        bool Ink(int x,int y)=>x>=0 && y>=0 && x<n && y<n && pixels[y*n+x]>=0x60000000u;
        int left=n,right=0,top=n,bottom=0;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)if(Ink(x,y)){
            left=Math.Min(left,x);right=Math.Max(right,x+1);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
        }
        if(left>=right)throw new InvalidOperationException("Empty drop: "+item);
        double step=ItemSpan/Math.Max(right-left,bottom-top);
        Point3D At(int x,int y,double d)=>new((x-(left+right)*.5)*step,(bottom-y)*step,d);
        var points=new List<Point3D>();
        var uv=new List<Point>();
        var indices=new List<int>();
        void Quad(Point3D a,Point3D b,Point3D c,Point3D d,Point ua,Point ub,Point uc,Point ud){
            int i=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            uv.Add(ua);uv.Add(ub);uv.Add(uc);uv.Add(ud);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        static Point Tex(double x,double y)=>new(x/n,y/n);
        for(int y=top;y<bottom;y++){
            for(int x=left;x<right;){
                if(!Ink(x,y)){x++;continue;}
                int a=x++;
                while(x<right && Ink(x,y))x++;
                var tl=Tex(a,y);var tr=Tex(x,y);var bl=Tex(a,y+1);var br=Tex(x,y+1);
                Quad(At(a,y,z),At(a,y+1,z),At(x,y+1,z),At(x,y,z),tl,bl,br,tr);
                Quad(At(x,y,-z),At(x,y+1,-z),At(a,y+1,-z),At(a,y,-z),tr,br,bl,tl);
            }
        }
        // Trace only exposed sides. Sample just inside the edge so even a
        // one-pixel fishing line has a coloured wall when viewed end-on.
        void Rim(int x,int y,int u,int v,double dx,double dy){
            var a=Tex(x+dx,y+dy);var b=Tex(u+dx,v+dy);
            Quad(At(x,y,z),At(u,v,z),At(u,v,-z),At(x,y,-z),a,b,b,a);
        }
        for(int i=0;i<n;i++)foreach(int side in new[]{-1,1}){
            for(int j=0;j<n;){
                if(!Ink(j,i) || Ink(j,i+side)){j++;continue;}
                int a=j++;
                while(Ink(j,i) && !Ink(j,i+side))j++;
                if(side<0)Rim(a,i,j,i,0,.5);else Rim(j,i+1,a,i+1,0,-.5);
            }
            for(int j=0;j<n;){
                if(!Ink(i,j) || Ink(i+side,j)){j++;continue;}
                int a=j++;
                while(Ink(i,j) && !Ink(i+side,j))j++;
                if(side<0)Rim(i,j,i,a,.5,0);else Rim(i+1,a,i+1,j,-.5,0);
            }
        }
        var image=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
        var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,n,n)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        var mesh=new MeshGeometry3D{Positions=new(points),TextureCoordinates=new(uv),TriangleIndices=new(indices)};
        return new GeometryModel3D(mesh,new DiffuseMaterial(brush));
    }
}
