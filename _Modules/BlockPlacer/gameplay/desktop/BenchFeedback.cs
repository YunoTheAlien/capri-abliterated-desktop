using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Guides and transient debris use the same projection as the tool. Nothing
    // from this canvas is stored in the world or the resting workpiece mesh.
    readonly Canvas feedback=new(){IsHitTestVisible=false,ClipToBounds=true};
    sealed record Fleck(Shape Shape,Point Source,Vector Velocity,double Rise,int Life){
        public int Age;
    }
    readonly List<Fleck> flecks=[];
    readonly Random debris=new();
    double Pixels=>TerrainView.View.ActualWidth*scale/(32*closeCamera.Width);
    Point ScreenPoint(Point p)=>new(TerrainView.View.ActualWidth*.5+(p.X+projectionOffset.X)*Pixels,
        TerrainView.View.ActualHeight*.5-Math.Min(61,TerrainView.View.ActualHeight*.22)+(p.Y+projectionOffset.Y)*Pixels);
    // A glint follows the actual fracture, joint or working edge. It previews
    // where the tool will land, and never participates in picking.
    readonly Polyline glint=new(){
        Stroke=new SolidColorBrush(Color.FromRgb(255,234,167)),StrokeLineJoin=PenLineJoin.Round,
        StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
        Effect=new System.Windows.Media.Effects.DropShadowEffect{
            Color=Colors.Gold,ShadowDepth=0,BlurRadius=8,Opacity=.78}
    };
    readonly Polygon grindCursor=new(){Points=[new(0,0),new(8,4),new(0,8),new(2,4)],Fill=Brushes.Ivory,Stroke=Brushes.Black};
    void ClearFeedback(){
        outdoorHud.Children.Remove(feedback);
        feedback.Children.Clear();flecks.Clear();
    }
    internal int LitSite {get;private set;}=-1;
    void DrawGuides(CraftWork w,int? focus=null){
        if(normalCamera==null || Pixels<=0)return;
        if(w.Complete || !grinding)feedback.Children.Remove(grindCursor);
        else{
            if(grindCursor.Parent==null)feedback.Children.Add(grindCursor);
            var cursor=ScreenPoint(pointer);
            Canvas.SetLeft(grindCursor,cursor.X-8);Canvas.SetTop(grindCursor,cursor.Y-4);
        }
        if(w.Complete || w.Hot && w.Heat==0){
            LitSite=-1;feedback.Children.Remove(glint);return;
        }
        int i=focus??(working>=0?working:Near(w));
        bool active=i>=0;
        if(!active)i=NextSite(w);
        LitSite=i;
        if(glint.Parent==null)feedback.Children.Insert(0,glint);
        glint.Opacity=active?.87:.43;
        glint.StrokeThickness=Math.Clamp(Pixels*.29,1.7,5);
        var points=glint.Points;
        points.Clear();
        void Add(Point3D p)=>points.Add(ScreenPoint(Project(p)));
        if(LandView.Knapping(w)){
            var (start,end)=LandView.FlakeSpan(w,i);
            for(int k=start;k<=end;k++)Add(LandView.Fracture(w,i,k));
            return;
        }
        var centre=SitePoint(w,i);
        void Edge(double x,double z)=>Add(centre+new Vector3D(x,0,z));
        if(w.Product is Hatchet or Tile.Pick or IronPick){
            // Trace the neck across the shaft, below the seated head.
            double y=w.Product==Hatchet?-8.2:-6.1;
            Add(new(-1.92,.1,y));Add(new(1.92,.1,y));
        }else if(w.Task==Operation.Solder){
            Edge(-2.5,0);Edge(-2,0);Edge(-1.5,-.45);Edge(1.5,-.45);Edge(2,0);Edge(2.5,0);
        }else if(w.Task==Operation.Bind || w.Task==Operation.Split){
            Edge(-.16,-1.65);Edge(.17,-.15);Edge(-.12,1.65);
        }else if(w.Task==Operation.Cut){
            Edge(0,-1.65);Edge(0,1.65);
        }else if(w.Task is Operation.Trim or Operation.File or Operation.Grind){
            double angle=w.Product==IronChisel?0:Math.Atan2(centre.Z,centre.X)+Math.PI/2;
            double half=w.Product==IronChisel?1.05:1.48;
            Edge(-half*Math.Cos(angle),-half*Math.Sin(angle));
            Edge(half*Math.Cos(angle),half*Math.Sin(angle));
        }else{
            double r=w.Task==Operation.Rivet?.74:1.37;
            Edge(-r,.05);Edge(-r*.55,-.48*r);Edge(.34*r,-.6*r);Edge(r,-.18*r);
        }
    }
    void Scatter(Operation action,Tile product,Point site){
        bool wood=product==WoodGear || action is Operation.Split or Operation.Bind;
        bool fire=action is Operation.Hammer or Operation.Rivet or Operation.Solder or Operation.Stoke ||
            !wood && action is Operation.Grind or Operation.File;
        bool small=action==Operation.Solder;
        for(int i=0;i<(small?5:fire?15:9);i++){
            double t=debris.NextDouble()*Math.Tau;
            double speed=(.35+debris.NextDouble())*(small?9:fire?22:12);
            var velocity=new Vector(speed*Math.Cos(t),speed*Math.Sin(t)*.62);
            Shape particle=fire?new System.Windows.Shapes.Line{Stroke=small?Brushes.LightCyan:i%3==0?Brushes.OrangeRed:Brushes.LightGoldenrodYellow,
                StrokeThickness=small?1.1:1.65,StrokeEndLineCap=PenLineCap.Round}:
                new Polygon{Points=[new(0,0),new(5,1),new(2,wood?4:2)],Fill=wood?i%2==0?Brushes.BurlyWood:Brushes.Peru:Brushes.Silver};
            if(action==Operation.Chip && i<4)
                particle=new Polygon{Points=[new(0,0),new(12,2),new(16,8),new(6,11),new(1,7)],
                    Fill=i%2==0?Brushes.SlateGray:Brushes.Tan,Stroke=Brushes.LightSteelBlue,StrokeThickness=.8};
            feedback.Children.Add(particle);
            flecks.Add(new(particle,site,velocity,small?6:7+debris.NextDouble()*12,debris.Next(250,510)));
        }
    }
    void AdvanceDebris(int ms){
        for(int i=flecks.Count-1;i>=0;i--){
            var f=flecks[i];f.Age+=ms;
            if(f.Age>=f.Life){feedback.Children.Remove(f.Shape);flecks.RemoveAt(i);continue;}
            double t=f.Age*.001;
            var p=ScreenPoint(f.Source+f.Velocity*t+new Vector(0,50*t*t-f.Rise*t));
            Canvas.SetLeft(f.Shape,p.X);Canvas.SetTop(f.Shape,p.Y);
            f.Shape.Opacity=1-Math.Pow(f.Age/(double)f.Life,3);
            if(f.Shape is System.Windows.Shapes.Line line){
                line.X2=-Pixels*.032*f.Velocity.X;
                line.Y2=-Pixels*.032*(f.Velocity.Y+100*t-f.Rise);
            }else f.Shape.RenderTransform=new RotateTransform(t*720);
        }
    }
}
