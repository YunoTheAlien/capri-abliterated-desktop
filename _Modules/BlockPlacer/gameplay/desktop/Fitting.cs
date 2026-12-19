using System.Numerics;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;
using Quaternion=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

// One client-side preview, scheduled by the existing window clock.
internal sealed class Fitting
{
    readonly Dictionary<string,MatrixTransform3D> transforms=[];
    readonly Dictionary<string,List<int>> ends=[];
    readonly Dictionary<string,Quaternion> pose=[];
    readonly JointMotion motion;
    readonly bool hasSprings;
    readonly Viewport3D surface;
    readonly IReadOnlyDictionary<string,JointDrive> drives;
    readonly Explorer.Bone[] moving;
    int idleMs;
    readonly Dictionary<string,Quaternion> stance=[];
    Vector3 origin;
    Vector2 gait;
    float heading,phase;
    const int flightSteps=62,recoverySteps=20;
    int jumpStep=-1;
    internal Vector2 Input {get;set;}
    internal bool Jumping=>jumpStep>=0;
    internal void Jump(){
        if(!Jumping)jumpStep=0;
        Wake();
    }

    // Use the selected frame as the resting pose. Movement only changes
    // the display matrices, never the document or a world actor.
    internal void StartTest(double angle,AnimationClip clip,int frame,AnimationClip? backdrop){
        heading=(float)angle;
        gait=Input=Vector2.Zero;phase=0;remainder=0;jumpStep=-1;
        origin=clip.Evaluate("anchor",frame,backdrop).Translation();
        stance.Clear();pose.Clear();
        foreach(var id in motion.Transforms.Keys)
            pose[id]=stance[id]=clip.Evaluate(id,frame,backdrop).Rotation();
        motion.ResetSprings();
        Wake();
    }
    int remainder;
    Matrix4x4 inverse=Matrix4x4.Identity;
    AnimationClip? trigger;
    double frame;
    internal void Trigger(AnimationClip clip){
        trigger=clip;frame=1;Wake();Seek(clip,frame);
    }
    public bool Active(bool walking){
        if(trigger!=null)return true;
        if(walking || Input!=Vector2.Zero || gait!=Vector2.Zero || Jumping)return true;
        if(!hasSprings)return false;
        if(idleMs<3500)return true;
        foreach(var b in moving)
            if((drives.TryGetValue(b.Name,out var change)?change.Wave:b.Rule!.Wave)>0)return true;
        return false;
    }
    public void Wake()=>idleMs=0;

    public (string Joint,int Block)? Pick(System.Windows.Point point,bool wholeBody=false)
    {
        (string,int)? selected=null;
        System.Windows.Media.VisualTreeHelper.HitTest(surface,null,hit=>{
            if(hit is RayMeshGeometry3DHitTestResult ray && ray.VisualHit is ModelVisual3D model){
                foreach(var (id,transform) in transforms)
                    if(transform==model.Transform && (wholeBody || moving.Any(b=>b.Name==id)))
                        selected=(id,ends[id].FindIndex(stop=>ray.VertexIndex1<stop));
                return System.Windows.Media.HitTestResultBehavior.Stop;
            }
            return System.Windows.Media.HitTestResultBehavior.Continue;
        },new System.Windows.Media.PointHitTestParameters(point));
        return selected;
    }
    internal JointMotion Motion=>motion;
    internal Action? Updated;

    public Fitting(Viewport3D view,List<Explorer.Box> parts,double angle,IReadOnlyDictionary<string,JointDrive> drives,IReadOnlyList<Explorer.Bone> bones,int selected=-1)
    {
        this.drives=drives;surface=view;
        heading=(float)angle;
        foreach(var (id,model) in ExplorerModel.Bake(parts,true,selected,ends)){
            var transform=new MatrixTransform3D();
            transforms.Add(id,transform);
            view.Children.Add(new ModelVisual3D{Content=model,Transform=transform});
        }
        var visible=transforms.Keys.ToHashSet();
        foreach(var b in bones)if(b.Rule?.Reach==Vector3.Zero)visible.Add(b.Name);
        moving=bones.Where(b=>b.Rule!=null && visible.Contains(b.Name)).ToArray();
        hasSprings=moving.Length>0;
        motion=new(bones,visible,drives);
    }

    public void Seek(AnimationClip clip,double frame,AnimationClip? backdrop=null)
    {
        inverse=Matrix4x4.Identity;
        motion.Seek(clip,frame,backdrop);
        foreach(var (id,transform) in transforms)
            transform.Matrix=Drawing.Matrix(motion.Transforms[id]);
        Updated?.Invoke();
    }

    public void Advance(int ms,double angle,bool walking)
    {
        if(trigger!=null){
            frame+=ms*trigger.Fps/1000d;
            Seek(trigger,Math.Min(frame,trigger.Frames));
            if(frame>=trigger.Frames){trigger=null;motion.ResetSprings();Wake();}
            return;
        }
        var goal=Input;
        if(goal==Vector2.Zero && walking)goal=Vector2.UnitY;
        if(goal.LengthSquared()>1)goal=Vector2.Normalize(goal);
        idleMs=goal!=Vector2.Zero || gait!=Vector2.Zero || Jumping?0:Math.Min(3500,idleMs+ms);
        remainder+=Math.Clamp(ms,0,100)*120;
        int steps=remainder/1000;
        if(steps==0)return;
        remainder%=1000;
        float turn=MathF.IEEERemainder((float)angle-heading,360)/steps;
        for(int i=0;i<steps;i++){
            heading+=turn;
            float yaw=heading*MathF.PI/180;
            var diff=goal-gait;
            const float ramp=JointMotion.StepSeconds*5;
            gait=diff.LengthSquared()<=ramp*ramp?goal:gait+Vector2.Normalize(diff)*ramp;
            phase+=JointMotion.StepSeconds*6;
            float speed=gait.Length(),stride=MathF.Sin(phase),lift=MathF.Cos(phase);
            var (rise,tuck,land)=JumpPose();
            float swing=stride*(1-tuck),bend=tuck+.55f*land;
            float blend=Math.Max(speed,Math.Max(tuck,land));
            Limb("leftHip",.42f*swing*gait.Y-.49f*bend,.38f*swing*gait.X,blend);
            Limb("rightHip",-.42f*swing*gait.Y-.38f*bend,-.38f*swing*gait.X,blend);
            Limb("leftShoulder",-.32f*swing*gait.Y-.47f*tuck,.33f*tuck-.20f*swing*gait.X,blend);
            Limb("rightShoulder",.32f*swing*gait.Y-.47f*tuck,-.33f*tuck+.20f*swing*gait.X,blend);
            Limb("leftKnee",.45f*Math.Max(0,-lift)*speed+.8f*bend,0,blend);
            Limb("rightKnee",.45f*Math.Max(0,lift)*speed+.73f*bend,0,blend);
            var bob=new Vector3(.014f*stride*speed-.045f*gait.X,
                rise-.054f*land-.031f*stride*stride*speed,.045f*gait.Y);
            // The solver feels the entire jump and yaw. Follow the jump with
            // the view so the ears stay in frame, and undo the camera orbit.
            motion.Step(Matrix4x4.CreateTranslation(origin+bob)*Matrix4x4.CreateRotationY(-yaw),pose);
            inverse=Matrix4x4.CreateRotationY(yaw)*Matrix4x4.CreateTranslation(0,-rise*.8f,0);
        }
        foreach(var (id,transform) in transforms)
            transform.Matrix=Drawing.Matrix(motion.Transforms[id]*inverse);
        Updated?.Invoke();
    }
    (float Rise,float Tuck,float Land) JumpPose(){
        if(!Jumping)return default;
        int step=jumpStep++;
        if(jumpStep>flightSteps+recoverySteps)jumpStep=-1;
        if(step>=flightSteps)return (0,0,MathF.Sin(MathF.PI*(step-flightSteps)/recoverySteps));
        float t=(float)step/flightSteps;
        const float duration=flightSteps*JointMotion.StepSeconds;
        return (.5f*9.81f*duration*duration*t*(1-t),MathF.Sin(MathF.PI*t),0);
    }

    void Limb(string id,float pitch,float roll,float weight){
        var target=Quaternion.CreateFromYawPitchRoll(0,pitch,roll);
        pose[id]=weight<1 && stance.TryGetValue(id,out var rest)?Quaternion.Slerp(rest,target,weight):target;
    }
    public Matrix4x4 Display(string name)=>motion.Transforms[name]*inverse;
}
