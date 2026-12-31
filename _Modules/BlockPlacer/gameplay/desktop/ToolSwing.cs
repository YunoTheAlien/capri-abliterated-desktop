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
    // The model's -X axis runs down the barrel. Preserve a vertical grip.
    internal static Quaternion BoreRotation(Vector3 axis)=>
        Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero,Vector3.Cross(axis,Vector3.UnitY),
            Vector3.UnitY-axis*axis.Y));
    void Pose(float t){
        previous=t;
        if(Shape==null)return;
        bool snip=Kind==Tile.Clippers;
        float edge=View.ActualWidth>0 && View.ActualHeight>0?(float)(View.ActualHeight/View.ActualWidth):.625f;
        // At unit depth the lower edge is -height/width. Size the tool by
        // screen height, keeping the wrist on the right even on wide screens.
        float unit=Math.Min(.65f,edge);
        float side=Math.Clamp(.55f+.42f*(unit-.53f),.50f,.63f);
        float lift=MathF.Sin(Math.Min(1,t/.52f)*MathF.PI);
        float reach=Ease((t-.18f)/.36f)*(1-Ease((t-.57f)/.43f));
        float Inward(float rest,float active)=>float.Lerp(rest,active,reach);
        static Quaternion Tilt(float yaw,float pitch,float roll)=>Quaternion.CreateFromRotationMatrix(
            Matrix4x4.CreateRotationY(yaw)*Matrix4x4.CreateRotationX(pitch)*Matrix4x4.CreateRotationZ(roll));
        SwingAngle=.21f*reach-.105f*lift;
        // Long pick tails and the float swing toward the near plane on
        // wind-up. Bring the elbow in on narrow windows to keep them visible.
        float narrow=Math.Clamp((unit-.50f)/.15f,0,1);
        Grip=new(Inward(side,unit*.52f)+unit*(.06f-.29f*narrow)*lift,-edge-unit*(.036f-.025f*lift),-1);
        float scale=unit*1.38f;
        var turn=Tilt(Inward(-.80f,-1.04f),Inward(-.17f,-.48f)+.17f*lift,Inward(.31f,.50f)-.11f*lift);
        if(Kind==Tile.Torch){
            scale=unit*1.08f;
            turn=Tilt(-.32f,-.14f-.25f*reach,.14f+.2f*reach);
        }else if(Kind==Tile.ChestTrolley){
            // Look over the two grips along the direction of travel. Anchor the
            // upper crossbar in camera space so both hands lead in from below.
            scale=unit*1.30f;
            turn=Tilt(0,.76f,0);
            Grip=new Vector3(0,-edge*.34f,-1)-Vector3.Transform(new Vector3(0,1.28f,0)*scale,turn);
        }else if(Kind==Tile.MatterSpewer){
            // Sight along the chamber. Its rear stays low at the shoulder
            // and the bore converges on the centre of the view.
            scale=unit*1.22f;
            float kick=lift*.058f;
            var rear=new Vector3(side+.035f,-edge+unit*.415f,-1);
            var axis=Vector3.Normalize(new Vector3(0,0,-2.95f)-rear);
            turn=BoreRotation(axis);
            Grip=rear-Vector3.Transform(new Vector3(0,9f/32*scale,0),turn)-axis*kick;
            SwingAngle=-kick;
        }else if(Kind==Tile.Spear){
            // Translate the pole along its shaft for a thrust.
            scale=unit*1.25f;
            var axis=Vector3.Normalize(new Vector3(-side*.78f,unit*.68f,-1));
            turn=Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero,
                Vector3.Normalize(Vector3.Cross(axis,Vector3.UnitX)),axis));
            Grip=new Vector3(side,-edge*.99f,-1)+axis*unit*(reach*.41f-lift*.15f);
        }else if(Kind==Tile.IronSword){
            scale=unit*1.27f;
            turn=Tilt(Inward(-.55f,-1.06f),Inward(-.14f,-.46f)+lift*.14f,Inward(.28f,.91f)-lift*.24f);
            Grip=new(Inward(side+.04f,unit*.64f)+lift*.09f,-edge+unit*(.08f+.07f*reach),-1);
        }else if(Kind==Tile.FishingRod){
            scale=unit*1.38f;
            Grip=new(Inward(side,unit*.53f)-unit*.17f*narrow*lift,-edge+unit*.06f,-1);
            turn=Tilt(-.38f,Inward(-.32f,-.94f)+lift*.46f,Inward(.25f,.45f)-lift*.15f);
        }else if(Kind==Tile.WateringCan){
            scale=unit*1.21f;
            turn=Quaternion.CreateFromAxisAngle(Vector3.UnitZ,.05f+.68f*reach)*
                 Quaternion.CreateFromAxisAngle(Vector3.UnitY,-.93f);
            Grip=new(Inward(side*1.08f,unit*.85f),-edge+unit*(.19f+.15f*reach),-1);
        }else if(ExplorerState.LoadOf(Kind)!=Tile.Air){
            scale=unit*1.13f;
            turn=Quaternion.CreateFromYawPitchRoll(.42f,.18f+.14f*reach,0);
            Grip=new(Inward(side,unit*.66f),-edge+unit*.04f,-1);
        }else if(Kind==Tile.Tongs || snip){
            scale=unit*(snip?1.53f:1.25f);
            turn=Tilt(-.32f,Inward(-.44f,-.73f),Inward(.39f,.52f));
            Grip=new(Inward(side,unit*.56f),-edge+unit*(.04f+.09f*reach),-1);
        }else if(Kind is Tile.Shovel or Tile.Hoe){
            bool shovel=Kind==Tile.Shovel;
            float scoop=MathF.Sin(Math.Clamp((t-.55f)/.45f,0,1)*MathF.PI);
            scale=unit*(shovel?1.24f:1.33f);
            turn=Tilt(shovel?-.33f:-.73f,Inward(-.25f,-.75f)+lift*.14f,Inward(.37f,.54f)-lift*.15f);
            Grip=new(Inward(side,unit*.50f)+unit*.32f*scoop,-edge+unit*(.14f*scoop+.04f*reach),-1);
        }else if(Kind is Tile.SolderIron or Tile.IronChisel or Tile.StoneChisel || borrowed){
            scale=unit*(Kind==Tile.StoneChisel?1.58f:1.33f);
            turn=Tilt(-.29f,Inward(-.48f,-.83f),Inward(.47f,.55f));
            Grip=new(Inward(side,unit*.55f),-edge+unit*(.06f+.13f*reach),-1);
        }
        var pose=Matrix4x4.CreateScale(scale)*Matrix4x4.CreateFromQuaternion(turn)*Matrix4x4.CreateTranslation(Grip);
        Tip=Vector3.Transform(Shape.Tip,pose);
        toolPose.Matrix=Drawing.Matrix(pose);
        Closure=snip?reach:0;
        left.Matrix=snip?LandView.ClipperTurn(-1,reach):Matrix3D.Identity;
        right.Matrix=snip?LandView.ClipperTurn(1,reach):Matrix3D.Identity;
    }
}
