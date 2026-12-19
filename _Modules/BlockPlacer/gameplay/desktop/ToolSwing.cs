using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using Quaternion=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

// One camera-space rig. Geometry is frozen and shared with inventory previews.
// First person shows only the tool. The character rig owns all body geometry.
internal sealed class ToolSwing
{
    internal readonly Viewport3D View=new(){IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    readonly ModelVisual3D root=new(),body=new(),jaw=new();
    readonly MatrixTransform3D toolPose=new(),left=new(),right=new();
    internal Tile Kind{get;private set;}
    internal Tile Head{get;private set;}
    internal Vector3 Tip{get;private set;}
    internal Vector3 Grip{get;private set;}
    internal double Closure{get;private set;}
    internal float SwingAngle{get;private set;}
    internal Transform3D LeftJaw=>left;
    internal Transform3D RightJaw=>right;
    internal bool Active=>elapsed<period;
    int elapsed,period;
    float previous;
    internal LandView.ToolShape? Shape {get;private set;}
    SwordHilt hilt;
    bool borrowed;
    public ToolSwing(){
        View.Camera=new PerspectiveCamera(new(),new(0,0,-1),new(0,1,0),90){NearPlaneDistance=.04,FarPlaneDistance=4};
        View.Children.Add(new ModelVisual3D{Content=Drawing.Light()});
        root.Transform=toolPose;body.Transform=left;jaw.Transform=right;
        root.Children.Add(body);root.Children.Add(jaw);
        View.Children.Add(root);
        View.SizeChanged+=(_,_)=>Pose(previous);
    }
    public void Equip(Tile t,Tile head=Tile.Air,SwordHilt fittings=default){
        if(!LandView.IsTool(t))t=Tile.Air;
        if(t==Kind && Head==head && hilt==fittings && !borrowed)return;
        Head=head;hilt=fittings;
        borrowed=false;
        Kind=t;View.Visibility=t==Tile.Air?Visibility.Collapsed:Visibility.Visible;
        Shape=t==Tile.Air?null:LandView.Tool(t,head:Head,hilt:hilt);
        body.Content=Shape?.Body;jaw.Content=Shape?.Jaw;
        Reset();
    }
    public void Borrow(string name){
        borrowed=true;
        Shape=LandView.StationImplement(name);
        Head=Tile.Air;
        Kind=Tile.Stick;
        View.Visibility=Visibility.Visible;
        body.Content=Shape.Body;jaw.Content=null;
        Reset();
    }
    public void Reset(){elapsed=period=0;Pose(0);}
    public void Start(int duration=340){
        if(Kind==Tile.Air)return;
        period=Math.Clamp(duration/Math.Max(1,(int)Math.Round(duration/315d)),215,410);
        elapsed=0;Pose(0);
    }
    public void Tick(int ms,bool repeat){
        if(!Active)return;
        elapsed+=ms;
        if(elapsed>=period){
            if(!repeat){Reset();return;}
            elapsed%=period;
        }
        Pose((float)elapsed/period);
    }
    static float Ease(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    void Pose(float t){
        previous=t;
        if(Shape==null)return;
        bool snip=Kind==Tile.Clippers;
        float edge=View.ActualWidth>0 && View.ActualHeight>0?(float)(View.ActualHeight/View.ActualWidth):.625f;
        float unit=Math.Min(.635f,edge);
        bool tongs=ExplorerState.IsTongs(Kind);
        float scale=unit*(tongs?.92f:snip?1.41f:1.25f);
        float lift=MathF.Sin(Math.Min(1,t/.52f)*MathF.PI);
        float reach=Ease((t-.18f)/.36f)*(1-Ease((t-.57f)/.43f));
        SwingAngle=.21f*reach-.105f*lift;
        bool dig=Kind==Tile.Shovel;
        var ready=Matrix4x4.CreateRotationY(dig?-.46f:-.92f)*Matrix4x4.CreateRotationX(tongs?.23f:-.26f+lift*.17f)*
            Matrix4x4.CreateRotationZ(.20f-.115f*lift);
        float yaw=Kind switch{Tile.Shovel=>-.21f,Tile.Clippers=>-.48f,Tile.Hatchet=>-.55f,_=>-.97f};
        var hit=Matrix4x4.CreateRotationY(yaw)*Matrix4x4.CreateRotationX(snip?-.44f:-.36f)*
            Matrix4x4.CreateRotationZ(snip?.59f:.61f);
        var turn=Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(ready),Quaternion.CreateFromRotationMatrix(hit),reach);

        // Keep the grip below the lower edge. Aiming and harvest distance belong to the
        // world ray, so even a distant hit stays a short swing near the camera.
        float x=float.Lerp(tongs?.64f:.53f,unit*(snip?.65f:.34f),reach);
        Grip=new Vector3(x,-edge-unit*((tongs?-.16f:.03f)-.020f*reach-.015f*lift),-1);
        if(dig){
            // Push the edge down, then lift the scoop on the return stroke.
            float scoop=MathF.Sin(Math.Clamp((t-.55f)/.45f,0,1)*MathF.PI);
            Grip+=new Vector3(.055f+unit*.44f*reach,unit*(.085f*scoop-.07f*reach),0);
        }else if(snip){
            // Keep the hinge beside the target label during the squeeze.
            Grip+=new Vector3(0,unit*(.06f+.095f*reach),0);
        }else if(Kind==Tile.IronSword){
            Grip+=new Vector3(.11f,.12f*unit,0);
        }else if(Kind==Tile.MatterSpewer){
            // Pull back along the sight line instead of chopping like a pick.
            scale=unit*.96f;
            turn=Quaternion.CreateFromYawPitchRoll(-.77f,.1f+lift*.08f,-.08f);
            Grip=new(.72f+.04f*lift,-edge+unit*.165f,-1+.09f*lift);
        }else if(ExplorerState.LoadOf(Kind)!=Tile.Air){
            turn=Quaternion.CreateFromAxisAngle(Vector3.UnitY,.4f);
            Grip=new(x,-edge+unit*(.24f+.06f*lift),-1);
        }
        var pose=Matrix4x4.CreateScale(scale)*Matrix4x4.CreateFromQuaternion(turn)*Matrix4x4.CreateTranslation(Grip);
        Tip=Vector3.Transform(Shape.Tip,pose);
        toolPose.Matrix=Drawing.Matrix(pose);
        Closure=snip?reach:0;
        left.Matrix=snip?LandView.ClipperTurn(-1,reach):Matrix3D.Identity;
        right.Matrix=snip?LandView.ClipperTurn(1,reach):Matrix3D.Identity;
    }
}
