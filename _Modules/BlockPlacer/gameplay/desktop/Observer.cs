using System.Numerics;
using System.Windows;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using Quaternion=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal Vector3 CameraEye{get;private set;}
    internal Vector3 CameraDirection{get;private set;}
    internal bool External{get;private set;}
    readonly ModelVisual3D actor=new();
    internal ModelVisual3D Actor=>actor;

    // Follow the eye ray to its actual contact, even when the camera has to
    // slide forward to clear a wall. Keep the lens on the player's side of water.
    void Follow(ExplorerState p,ref Vector3 eye,ref Vector3 direction){
        External=false;
        if(Math.Abs(direction.Y)>.96f)return;
        var side=new Vector3(MathF.Cos(p.Yaw),0,MathF.Sin(p.Yaw));
        var offset=-direction*3.55f+side*1.55f+Vector3.UnitY*.47f;
        var water=land.Submersion(eye)>0;
        Vector3 last=eye;
        for(int i=1;i<=32;i++){
            var point=eye+offset*(i/32f);
            if(Valley.Solid(land.Block(Cell.At(point))) || (land.Submersion(point)>0)!=water)break;
            last=point;
        }
        if(Vector3.DistanceSquared(last,eye)<1.25f*1.25f)return;
        p.Trace(land,out float distance);
        var target=eye+direction*distance;
        eye=last-offset/16;
        direction=Vector3.Normalize(target-eye);
        External=true;
    }
}

public sealed partial class WorkshopWindow
{
    Observer? observer;
    internal (Vector3 Hand,float Length) ArmPose=>observer!.ArmPose;
    void UpdateObserver(int ms){
        var scene=TerrainView;
        if(CraftRunning){
            scene.Actor.Children.Clear();
            heldArt.Visibility=toolHand.View.Visibility=Visibility.Hidden;return;
        }
        bool show=scene.External;
        toolHand.View.Visibility=show || toolHand.Kind==Tile.Air?Visibility.Collapsed:Visibility.Visible;
        if(throwing==null)heldArt.Visibility=show?Visibility.Hidden:Visibility.Visible;
        if(!show){
            if(scene.Actor.Children.Count>0)scene.Actor.Children.Clear();
            return;
        }
        var look=Appearance();
        if(observer==null || observer.Look!=look){
            var off=Invisible();
            observer=new Observer(look,settings,off,toolHand);
            scene.Actor.Children.Clear();
        }
        if(scene.Actor.Children.Count==0){
            if(System.Windows.Media.VisualTreeHelper.GetParent(observer.Root) is ModelVisual3D old)old.Children.Remove(observer.Root);
            scene.Actor.Children.Add(observer.Root);
        }
        observer.Update(Walker,toolHand,ms,gearActions,jumpHeld);
    }
}

// Camera-independent body pose. The tool inherits the full hand transform.
// The only action applied to the arm during use is a small shoulder rotation.
sealed class Observer
{
    public bool Moving=>gait>0;
    public readonly GeometryModel3D Look;
    public readonly ModelVisual3D Root=new();
    readonly JointMotion rig;
    readonly Dictionary<string,MatrixTransform3D> parts=[];
    readonly Dictionary<string,Quaternion> pose=[];
    readonly ModelVisual3D tool=new(),body=new(),blade=new();
    readonly MatrixTransform3D grip=new();
    Tile equipped,edge;
    double lastDistance;
    float gait;
    int remainder;
    public Observer(GeometryModel3D look,WearSettings settings,HashSet<string> hidden,ToolSwing swing){
        Look=look;
        foreach(var (name,mesh) in ExplorerModel.Bake(settings.Parts(hidden),true)){
            var matrix=new MatrixTransform3D();
            parts[name]=matrix;
            Root.Children.Add(new ModelVisual3D{Content=mesh,Transform=matrix});
        }
        var bones=settings.Bones(hidden);
        var visible=parts.Keys.ToHashSet();
        foreach(var bone in bones)if(bone.Rule?.Reach==Vector3.Zero)visible.Add(bone.Name);
        rig=new(bones,visible,settings.Drives);
        tool.Transform=grip;
        body.Transform=swing.LeftJaw;blade.Transform=swing.RightJaw;
        tool.Children.Add(body);tool.Children.Add(blade);Root.Children.Add(tool);
    }
    internal (Vector3 Hand,float Length) ArmPose{
        get{
            var hand=rig.Mount(Explorer.ToolGrip).Translation;
            var pivot=Explorer.Bones.First(b=>b.Name=="rightShoulder").Pivot;
            return (hand,Vector3.Distance(hand,Vector3.Transform(pivot,rig.Transforms["rightShoulder"])));
        }
    }
    public void Update(ExplorerState p,ToolSwing swing,int ms,ActivePoint[] actions,bool jumpHeld){
        bool changed=equipped!=swing.Kind || edge!=swing.Head;
        if(changed){
            edge=swing.Head;
            equipped=swing.Kind;
            if(equipped==Tile.Air)body.Content=blade.Content=null;
            else{
                var model=LandView.Tool(equipped,head:edge);
                body.Content=model.Body;blade.Content=model.Jaw;
            }
        }
        var world=Matrix4x4.CreateRotationY(MathF.PI-p.Yaw)*Matrix4x4.CreateTranslation(p.Feet);
        // Look can run more than once per frame. Only the game clock advances springs.
        if(ms==0 && !changed && rig.Time>0)return;
        if(ms>0){
            float speed=(float)Math.Clamp((p.Distance-lastDistance)*250/ms,0,1);
            gait=Math.Clamp(speed,gait-ms*.009f,gait+ms*.009f);
        }
        if(ms>0 || rig.Time==0)lastDistance=p.Distance;
        float step=gait*MathF.Sin((float)(p.Distance*2.9));
        static Quaternion Pitch(float radians)=>Quaternion.CreateFromAxisAngle(Vector3.UnitX,radians);
        pose["neck"]=Pitch(-p.Pitch*.62f);
        pose["leftHip"]=Pitch(.42f*step);pose["rightHip"]=Pitch(-.42f*step);
        pose["leftShoulder"]=Pitch(-.32f*step);
        pose["rightShoulder"]=Pitch(equipped==Tile.Air?.32f*step:-.67f+swing.SwingAngle);
        pose["rightElbow"]=Pitch(equipped==Tile.Air?0:-.38f);
        remainder+=Math.Min(ms,100)*120;
        int steps=remainder/1000;
        remainder%=1000;
        if(rig.Time==0 || changed)steps=Math.Max(1,steps);
        foreach(var action in actions)action.Apply(pose,jumpHeld,p.Falling,ms);
        for(int i=0;i<steps;i++)rig.Step(world,pose);
        foreach(var action in actions)action.Clear(pose);
        if(steps==0)return;
        foreach(var (name,transform) in parts)transform.Matrix=Drawing.Matrix(rig.Transforms[name]);
        if(equipped!=Tile.Air){
            var mount=Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateRotationY(MathF.PI/2)*Matrix4x4.CreateRotationX(1.62f);
            var wrist=rig.Mount(Explorer.ToolGrip);
            grip.Matrix=Drawing.Matrix(ExplorerState.LoadOf(equipped)==Tile.Air?mount*wrist:
                Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateRotationY(-p.Yaw)*Matrix4x4.CreateTranslation(wrist.Translation));
        }
    }
}
