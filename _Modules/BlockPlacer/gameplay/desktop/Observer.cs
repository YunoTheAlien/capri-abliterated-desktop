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
    internal Vector3? ExternalMuzzle=>TerrainView.External?observer?.Muzzle:null;
    void UpdateObserver(int ms){
        var scene=TerrainView;
        if(CraftRunning){
            scene.Actor.Children.Clear();
            heldArt.Visibility=toolHand.View.Visibility=Visibility.Hidden;return;
        }
        bool show=scene.External;
        toolHand.View.Visibility=show || projection!=null || assignment!=null || toolHand.Kind==Tile.Air?Visibility.Collapsed:Visibility.Visible;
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
        observer.Update(Walker,toolHand,ms,gearActions,jumpHeld,HeldLoad(Walker,Seat));
    }
}

// Camera-independent body pose. The tool inherits the full hand transform.
// The only action applied to the arm during use is a small shoulder rotation.
sealed class Observer
{
    internal Vector3? Muzzle{get;private set;}
    public bool Moving=>gait>0;
    public readonly GeometryModel3D Look;
    public readonly ModelVisual3D Root=new();
    readonly JointMotion rig;
    readonly Dictionary<string,MatrixTransform3D> parts=[];
    readonly Dictionary<string,Quaternion> pose=[];
    readonly ModelVisual3D tool=new(),body=new(),blade=new();
    readonly MatrixTransform3D grip=new();
    readonly MatrixTransform3D carryPose=new();
    internal readonly ModelVisual3D Cargo=new();
    internal HandLoad Carried{get;private set;}
    Matrix4x4 inPalm;
    LandView.ToolShape? shown;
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
        Cargo.Transform=carryPose;Root.Children.Add(Cargo);
    }
    internal (Vector3 Hand,float Length) ArmPose{
        get{
            var hand=rig.Mount(Explorer.ToolGrip).Translation;
            var pivot=Explorer.Bones.First(b=>b.Name=="rightShoulder").Pivot;
            return (hand,Vector3.Distance(hand,Vector3.Transform(pivot,rig.Transforms["rightShoulder"])));
        }
    }
    void Carry(HandLoad load){
        Carried=load;
        Cargo.Content=load.Kind==Tile.Air?null:LandView.CarryModel(load);
        if(Cargo.Content==null)return;
        var b=Cargo.Content.Bounds;
        double span=Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ));
        float size=load.Kind==Tile.Gate ? .45f : LandView.BlockDrop(load.Kind) || load.Design!=null ? .31f : .235f;
        inPalm=Matrix4x4.CreateTranslation(-(float)(b.X+b.SizeX/2),-(float)b.Y,-(float)(b.Z+b.SizeZ/2))*
            Matrix4x4.CreateScale(size/(float)span);
    }
    public void Update(ExplorerState p,ToolSwing swing,int ms,ActivePoint[] actions,bool jumpHeld,HandLoad load=default,
        GardenProgress? garden=null){
        var equipped=swing.Kind;
        if(garden?.Pouring!=true && spray!=null)spray.Content=null;
        bool changed=!ReferenceEquals(shown,swing.Shape);
        if(changed){
            shown=swing.Shape;
            body.Content=shown?.Body;blade.Content=shown?.Jaw;
        }
        if(load!=Carried){Carry(load);changed=true;}
        bool carrying=Cargo.Content!=null;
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
        pose["neck"]=Pitch(garden?.Pouring==true?.36f:-p.Pitch*.62f);
        pose["leftHip"]=Pitch(.42f*step);pose["rightHip"]=Pitch(-.42f*step);
        pose["leftShoulder"]=Pitch(-.32f*step);
        bool aim=equipped is Tile.MatterSpewer or Tile.Spear;
        pose["rightShoulder"]=Pitch(carrying?-.56f+.09f*step:equipped==Tile.Air?.32f*step:
            (aim?-1.02f-p.Pitch*.85f:-.67f)+swing.SwingAngle);
        pose["rightElbow"]=Pitch(carrying?-.73f:equipped==Tile.Air?0:-.38f);
        remainder+=Math.Min(ms,100)*120;
        int steps=remainder/1000;
        remainder%=1000;
        if(rig.Time==0 || changed)steps=Math.Max(1,steps);
        foreach(var action in actions)action.Apply(pose,jumpHeld,p.Falling,ms);
        for(int i=0;i<steps;i++)rig.Step(world,pose);
        foreach(var action in actions)action.Clear(pose);
        if(steps==0)return;
        foreach(var (name,transform) in parts)transform.Matrix=Drawing.Matrix(rig.Transforms[name]);
        Muzzle=null;
        if(carrying){
            var palm=rig.Mount(Explorer.ToolGrip).Translation;
            carryPose.Matrix=Drawing.Matrix(inPalm*Matrix4x4.CreateRotationY(-.42f-p.Yaw)*
                Matrix4x4.CreateTranslation(palm+Vector3.UnitY*.045f));
        }
        if(equipped!=Tile.Air){
            var mount=Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateRotationY(MathF.PI/2)*Matrix4x4.CreateRotationX(1.62f);
            var wrist=rig.Mount(Explorer.ToolGrip);
            if(equipped==Tile.WateringCan && garden is {Target:{} bed} job){
                Pour(wrist.Translation,bed.Centre-Vector3.UnitY*.39f,job.PourMs);
                return;
            }
            if(aim){
                var axis=p.Direction();
                var rotation=equipped==Tile.MatterSpewer?ToolSwing.BoreRotation(axis):
                    Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero,
                        Vector3.Cross(axis,new Vector3(MathF.Cos(p.Yaw),0,MathF.Sin(p.Yaw))),axis));
                var held=Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateFromQuaternion(rotation)*
                    Matrix4x4.CreateTranslation(wrist.Translation);
                grip.Matrix=Drawing.Matrix(held);
                if(equipped==Tile.MatterSpewer)Muzzle=Vector3.Transform(shown!.Tip,held);
                return;
            }
            grip.Matrix=Drawing.Matrix(ExplorerState.LoadOf(equipped)==Tile.Air?mount*wrist:
                Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateRotationY(-p.Yaw)*Matrix4x4.CreateTranslation(wrist.Translation));
        }
    }

    ModelVisual3D? spray;
    readonly TranslateTransform3D[] drops=new TranslateTransform3D[12];
    Model3DGroup? water;
    internal bool Pouring=>spray?.Content!=null;
    void Pour(Vector3 hand,Vector3 bed,int ms){
        // The rose lies on the negative X axis of the hand model. Rotate it
        // about the grip before tracing the falling droplets in world space.
        var aim=bed-hand;
        float turn=MathF.Atan2(aim.Z,-aim.X);
        float tilt=Math.Clamp(Math.Min(ms,GardenHelp.PourTime-ms)/115f,0,1);
        var held=Matrix4x4.CreateScale(.70f)*Matrix4x4.CreateRotationZ(.18f+.65f*tilt)*
            Matrix4x4.CreateRotationY(turn)*Matrix4x4.CreateTranslation(hand);
        grip.Matrix=Drawing.Matrix(held);
        if(spray==null){
            spray=new();Root.Children.Add(spray);
            water=new();
            for(int i=0;i<drops.Length;i++){
                drops[i]=new();
                water.Children.Add(new Model3DGroup{Transform=drops[i],Children={LandView.RainDrop(i%3)}});
            }
        }
        spray.Content=ms is >=90 and <=470?water:null;
        if(spray.Content==null)return;
        var rose=Vector3.Transform(shown!.Tip,held);
        for(int i=0;i<drops.Length;i++){
            float t=(ms+i*73)%310/310f;
            var point=Vector3.Lerp(rose,bed,t)+Vector3.UnitY*(.46f*t*(1-t));
            float spread=.035f+.12f*t;
            drops[i].OffsetX=point.X+spread*MathF.Sin(i*2.4f);
            drops[i].OffsetY=point.Y;
            drops[i].OffsetZ=point.Z+spread*MathF.Cos(i*2.4f);
        }
    }
}
