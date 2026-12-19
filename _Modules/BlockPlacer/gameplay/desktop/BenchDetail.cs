using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Use the actual station, with a short orthographic camera over its working face.
    // Coordinates below are in 32nds of a block, before scaling to an anvil.
    double sine=.43;
    double cosine=>Math.Sqrt(1-sine*sine);
    TextBlock cross=null!;
    readonly OrthographicCamera closeCamera=new(){NearPlaneDistance=.025,FarPlaneDistance=4};
    Camera? normalCamera;
    readonly ModelVisual3D implement=new();
    readonly TranslateTransform3D placeTool=new();
    readonly AxisAngleRotation3D swingTool=new(new Vector3D(0,0,1),0);
    readonly Dictionary<(ExplorerState,Cell?),CraftWork> suspended=[];
    double scale=1;
    Point3D origin;
    bool grinding;
    readonly ModelVisual3D crank=new();
    readonly AxisAngleRotation3D spinStone=new(new Vector3D(1,0,0),0);
    TranslateTransform3D stockPosition=new();
    // An oblique view shows both the upright stone and the cutting edge.
    static readonly Vector3D grinderRight=new(.8,0,-.6),grinderUp=new(-.36,.8,-.48);
    static readonly Vector3D grinderEye=new(.48,.6,.64);
    Point projectionOffset;
    Point pointer;
    double travel,stroke,impact;
    Point3D lastContact;
    long nextFlake;
    // Test only the workpiece. The implement, bench and effects must never
    // count as material. The pick ray follows the same camera as FrameDetail.
    readonly ModelVisual3D contactModel=new();
    bool OnPiece(){
        if(contactModel.Content==null)return false;
        var eye=grinding?grinderEye:new Vector3D(0,cosine,sine);
        var up=grinding?grinderUp:new Vector3D(0,sine,-cosine);
        var right=grinding?grinderRight:new Vector3D(1,0,0);
        var start=(Point3D)(eye+(pointer.X*right-pointer.Y*up)/32);
        if(grinding)start.Z-=(stockPosition.OffsetZ-origin.Z)/scale;
        var inv=Matrix3D.Identity;
        inv.Rotate(new Quaternion(new(0,1,0),-turn.Angle));
        var ray=new System.Windows.Media.Media3D.RayHitTestParameters(inv.Transform(start),-inv.Transform(eye));
        bool hit=false;
        System.Windows.Media.VisualTreeHelper.HitTest(contactModel,null,_=>{
            hit=true;return System.Windows.Media.HitTestResultBehavior.Stop;
        },ray);
        return hit;
    }
    static bool Striking(CraftWork w)=>w.Task is Operation.Chip or Operation.Hammer or Operation.Rivet or Operation.Join;
    int working=-1;
    int reveal;
    static int NextSite(CraftWork w)=>Enumerable.Range(0,w.Sites.Count).First(i=>w.Left(i)>0);
    void LeaveBench(){
        if(ActiveWork is {Complete:false} w && (w.Station is not Cell cell || Land.RestingPart(cell)!=w))
            suspended[(Walker,w.Station)]=w;
        Navigate(ActionId.Resume);
    }
    void OpenDetail(CraftWork w){
        normalCamera=TerrainView.View.Camera;
        TerrainView.View.Camera=closeCamera;
        outdoorHud.Children.Add(feedback);
        TerrainView.View.SizeChanged+=SizeDetail;
        cross.Visibility=heldArt.Visibility=toolHand.View.Visibility=Visibility.Hidden;
        var t=new Transform3DGroup();
        t.Children.Add(new RotateTransform3D(swingTool));
        t.Children.Add(new ScaleTransform3D(scale,scale,scale));
        t.Children.Add(placeTool);
        implement.Transform=t;
        TerrainView.View.Children.Add(implement);
        if(grinding){
            var m=new Transform3DGroup();
            TerrainView.SpinAt(w.Station,Walker);
            m.Children.Add(new RotateTransform3D(spinStone,0,16.5/32,.5));
            m.Children.Add(new TranslateTransform3D(bench.X-.5,bench.Y-19d/32,bench.Z-.5));
            crank.Content=LandView.StoneWheel;crank.Transform=m;
            TerrainView.View.Children.Add(crank);
        }
        nextFlake=0;pointer=practice?new(0,0):new(14,7);
        FrameDetail();SetImplement(w);
        PoseTool(w);
    }
    void SizeDetail(object sender,SizeChangedEventArgs e){
        FrameDetail();
        if(ActiveWork is {} w){DrawGuides(w);AdvanceDebris(0);}
    }
    void FrameDetail(){
        if(normalCamera==null)return;
        var view=TerrainView.View;
        double width=Math.Max(1,view.ActualWidth),height=Math.Max(1,view.ActualHeight);
        double span=Math.Max(41,36*width/Math.Max(1,height-132));
        var eye=grinding?grinderEye:new Vector3D(0,cosine,sine);
        var up=grinding?grinderUp:new Vector3D(0,sine,-cosine);
        closeCamera.LookDirection=-eye;closeCamera.UpDirection=up;
        var target=grinding?new Point3D(bench.X+2d/32,bench.Y-2.5/32,bench.Z+6d/32)
            :onAnvil?origin-new Vector3D(3d/32,0,0):origin;
        projectionOffset=Project((Point3D)((origin-target)*(32/scale)));
        closeCamera.Width=span*(grinding?1.14:onAnvil?.68:scale)/32;
        double shift=span*Math.Min(.22*height,61)/width;
        closeCamera.Position=target+eye*(grinding?1.3:Math.Max(.66,.85*scale))-up*(shift*closeCamera.Width/span);
    }
    void CloseDetail(){
        if(normalCamera==null)return;
        TerrainView.View.Camera=normalCamera;normalCamera=null;
        ClearFeedback();
        TerrainView.View.SizeChanged-=SizeDetail;
        TerrainView.View.Children.Remove(implement);
        TerrainView.View.Children.Remove(crank);
        if(grinding)TerrainView.SpinAt(null,Walker);
        implement.Content=null;cross.Visibility=Visibility.Visible;
        ReleaseTool();impact=0;turn.Angle=0;reveal=0;
    }
    void SetImplement(CraftWork w){
        implement.Content=grinding?null:LandView.WorkTool(w);
        PoseTool(w);
    }
    static double ToTop(CraftWork.Site p)=>Math.Atan2(p.Z,p.X)*180/Math.PI+90;
    void AlignPart(CraftWork w){
        if(w.Task==Operation.Cut)turn.Angle=ToTop(w.Sites[0])+360d*LandView.CutSlots(w)/LandView.GearTeeth;
        // Only the upright stone needs a particular contact orientation.
        // Bring the next burr to it automatically, without a turning gesture.
        else if(w.Product==CastGear && !w.Complete)turn.Angle=ToTop(w.Sites[NextSite(w)]);
        else if(w.Task!=Operation.Rivet)turn.Angle=0;
    }
    Point3D SitePoint(CraftWork w,int i){
        var p=w.Sites[i];
        if(w.Task==Operation.Cut)return new(0,.18,-12);
        if(w.Product==IronChisel && w.Task==Operation.Grind)
            return new(p.X*.9,.5,p.Z+.3+(stockPosition.OffsetZ-origin.Z)*32/scale);
        if(w.Product==IronSword)return new(p.X-w.Left(0)*.72-(i==0?0:w.Left(1)*.96),.88,0);
        double a=turn.Angle*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
        return new(p.X*c+p.Z*s,LandView.ContactHeight(w,i),p.Z*c-p.X*s);
    }
    Point Project(Point3D p)=>grinding?
        new(Vector3D.DotProduct((Vector3D)p,grinderRight),-Vector3D.DotProduct((Vector3D)p,grinderUp))
        :new(p.X,p.Z*cosine-p.Y*sine);
    void MoveTool(double dx,double dy){
        double unit=32*closeCamera.Width/(scale*Math.Max(1,TerrainView.View.ActualWidth));
        AimTool(pointer+new Vector(dx*unit,dy*unit));
    }
    internal Point ToolTarget(int i)=>Project(SitePoint(ActiveWork!,i));
    internal void AimTool(Point p){
        if(ActiveWork is not {} w || normalCamera==null)return;
        var last=pointer;
        pointer=new(Math.Clamp(p.X,-19,19),Math.Clamp(p.Y,-16,16));
        if(pressingWork){
            var d=pointer-last;
            if(working>=0 && (pointer-ToolTarget(working)).Length<6)
                travel+=w.Task switch{
                    Operation.Cut or Operation.File or Operation.Grind=>Math.Abs(d.Y),
                    Operation.Split or Operation.Bind=>Math.Abs(d.X),_=>d.Length};
        }
        PoseTool(w);
    }
    Point3D AimContact(CraftWork w,int i){
        if(!LandView.Knapping(w))return SitePoint(w,i);
        var (from,to)=LandView.FlakeSpan(w,i);
        var a=LandView.Fracture(w,i,from);
        var hit=a;
        double best=double.PositiveInfinity;
        for(int k=from+1;k<=to;k++){
            var b=LandView.Fracture(w,i,k);
            var line=Project(b)-Project(a);
            double fraction=Math.Clamp(Vector.Multiply(pointer-Project(a),line)/line.LengthSquared,0,1);
            var candidate=a+(b-a)*fraction;
            double d=(pointer-Project(candidate)).LengthSquared;
            if(d<best){hit=candidate;best=d;}
            a=b;
        }
        return hit;
    }
    int Near(CraftWork w)=>OnPiece()?ClosestSite(w):-1;
    int ClosestSite(CraftWork w){
        if(w.Product==CastGear)return NextSite(w);
        double best=double.PositiveInfinity;
        int found=-1;
        for(int i=0;i<w.Sites.Count;i++){
            if(w.Left(i)==0)continue;
            double dist=(pointer-Project(AimContact(w,i))).Length;
            if(dist<best){best=dist;found=i;}
        }
        return found;
    }
    void PoseTool(CraftWork w){
        if(normalCamera==null)return;
        if(grinding){
            stockPosition.OffsetZ=origin.Z+(pressingWork && working>=0?0:.5/32);
            DrawGuides(w);return;
        }
        if(w.Complete)return;
        int i=working>=0?working:Near(w);
        bool follow=!pressingWork || Striking(w);
        var at=i>=0 && !follow?AimContact(w,i):new Point3D(pointer.X,0,pointer.Y/cosine);
        double feed=stroke>0?Math.Sin(stroke*Math.PI*2)*1.6:0;
        if(Striking(w)){
            // Leave the marked face visible until contact. Rebound from the
            // actual strike, including after the last flake breaks free.
            double recovery=1-impact;
            var rest=follow?at+new Vector3D(0,6,6*sine/cosine):at+new Vector3D(2.3,6,.4);
            PlaceImplement(lastContact+(rest-lastContact)*recovery,(w.Task==Operation.Chip?-8:-24)*recovery);
            DrawGuides(w,i);return;
        }
        double lift=impact>0?3*(1-impact):i<0?1.3:pressingWork?.12:1.2;
        if(i<0 || follow)at.Z+=lift*sine/cosine;
        if(w.Task is Operation.File or Operation.Grind or Operation.Cut)at.Z+=feed;
        else if(w.Task is Operation.Mix or Operation.Bind or Operation.Split or Operation.Sand)at.X+=feed;
        PlaceImplement(at+new Vector3D(0,lift,0),impact>0?16*(1-impact):0);
        DrawGuides(w,i);
    }
    void PlaceImplement(Point3D at,double angle){
        var tip=origin+(Vector3D)at*(scale/32);
        placeTool.OffsetX=tip.X;placeTool.OffsetY=tip.Y;placeTool.OffsetZ=tip.Z;
        swingTool.Angle=angle;
    }
    string Gesture(CraftWork w)=>w.Task switch{
        _ when grinding=>"Hold against stone",
        Operation.File=>"Hold to file",
        Operation.Cut=>"Drag or hold",Operation.Solder=>"Hold to solder",
        Operation.Join when w.Product==IronSword=>"Seat the fittings",
        Operation.Chip when LandView.Knapping(w)=>"Click or hold on flint",
        Operation.Bind=>"Hold to bind",
        Operation.Chip or Operation.Join=>"Click or hold on part",
        Operation.Hammer=>"Hold to hammer",Operation.Sand=>"Pack the mould",
        Operation.Rivet=>"Hold to rivet",Operation.Trim=>"Pare the rim",_=>"Drag or hold"
    };
    void ReleaseTool(){
        pressingWork=false;working=-1;travel=stroke=0;
    }
    void BeginStroke(CraftWork w){
        if(!w.Accessible() || w.RequiredTool!=Air && Walker.Held()!=w.RequiredTool){ShowWork(w);return;}
        working=Near(w);
        if(working<0)return;
        pressingWork=true;
        if(Striking(w))ApplyStroke(w,false);
        else PoseTool(w);
    }
    void AdvanceTool(CraftWork w,int ms){
        AdvanceDebris(ms);
        if(grinding)spinStone.Angle=(spinStone.Angle+ms*(pressingWork?.55:.18))%360;
        if(w.Complete){
            reveal-=ms;
            if(implement.Content!=null){
                double t=Math.Clamp((540-reveal)/310d,0,1);
                PlaceImplement(lastContact+new Vector3D(7*t*t,9*t,0),-35*t);
                if(t>=1)implement.Content=null;
            }
            if(reveal<=0)EndReveal();
            return;
        }
        impact=Math.Max(0,impact-ms/260d);
        if(pressingWork){
            if(!OnPiece()){working=-1;stroke=travel=0;}
            else{
                if(working<0 && w.Time>=nextFlake)working=ClosestSite(w);
                if(working>=0){
                    if(Striking(w))ApplyStroke(w,true);
                    else{
                        double duration=w.Task switch{Operation.Cut=>560,Operation.Sand=>590,Operation.Solder=>370,_=>350};
                        stroke+=ms/duration+Math.Min(.35,travel/13);travel=0;
                        if(stroke>=1)ApplyStroke(w,false);
                    }
                }
            }
        }
        if(ActiveWork==w)PoseTool(w);
    }
    void ApplyStroke(CraftWork w,bool held){
        if(!w.Accessible() || w.RequiredTool!=Air && Walker.Held()!=w.RequiredTool){ReleaseTool();return;}
        var phase=w.Task;
        var hit=AimContact(w,working);
        var source=Project(hit);
        if(!w.Act(working,held)){
            if(!held && !w.StockReady())Notice("Check required tools, materials and pack space");
            if(w.Hot && w.Heat==0)ReleaseTool();
            return;
        }
        lastContact=hit;
        Scatter(phase,w.Product,source);AdvanceDebris(1);
        Changed();impact=1;travel=stroke=0;
        if(w.Complete){FinishBatch(w);if(implement.Content!=null)PlaceImplement(hit,0);return;}
        if(w.Task!=phase){
            ReleaseTool();SelectWorkTool(w);DrawBelt();UpdateObserver(0);SetImplement(w);
        }else if(w.Left(working)==0){
            if(LandView.Knapping(w))nextFlake=w.Time+380;
            working=-1;
        }
        RefreshPiece(w);PoseTool(w);
    }
}
