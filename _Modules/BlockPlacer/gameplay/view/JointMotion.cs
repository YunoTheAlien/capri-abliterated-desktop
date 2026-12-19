using System.Numerics;

namespace BlockPlacer.Rendering;

// Reach is the vector to the next pivot in the bind pose. Limits are local degrees.
// Programmed rotations can take direct control by setting the pendulum weight to zero.
public sealed record JointRule(string Name,Vector3 Reach,float Limit,float Strength,float Wave=0,float Phase=0,float Gravity=1,float Weight=1);
public sealed record JointDrive(float Limit,float Strength,float Wave,float Pitch=0,float Yaw=0,float Roll=0,
    float Weight=1,float X=0,float Y=0,float Z=0,float PitchMax=60,float YawMax=60,float RollMax=60,float Speed=0,
    string? Follow=null,bool Mirror=false)
{
    public static JointDrive From(JointRule rule)=>new(rule.Limit,rule.Strength,rule.Wave,Weight:rule.Weight);
    public JointDrive Bounded()=>new(Math.Clamp(Limit,0,60),Math.Clamp(Strength,0,1),Math.Clamp(Wave,0,40),
        Math.Clamp(Pitch,-60,60),Math.Clamp(Yaw,-60,60),Math.Clamp(Roll,-60,60),Math.Clamp(Weight,0,1),
        Math.Clamp(X,-12,12),Math.Clamp(Y,-12,12),Math.Clamp(Z,-12,12),
        Math.Clamp(PitchMax,0,60),Math.Clamp(YawMax,0,60),Math.Clamp(RollMax,0,60),Math.Clamp(Speed,0,360),
        Follow,Follow!=null && Mirror);
}

// Native counterpart of makeAnimator.limp in figure.js. Keep the direction in world
// space so both pivot acceleration and parent rotation are felt by each child.
public sealed class JointMotion
{
    public const float StepSeconds=1f/120;
    const float rad=MathF.PI/180;
    sealed class Swing
    {
        public bool Started;
        public Swing? Source;
        public Quaternion Local;
        public PoseKey Last;
        public Vector3 Direction,Velocity,Pivot,Previous;
    }

    readonly record struct Link(Explorer.Bone Bone,Matrix4x4 BindInverse,Matrix4x4 Bind,Swing? Swing,JointDrive? Default);
    readonly List<Link> links=[];
    readonly Dictionary<string,Matrix4x4> poses=[],delta=[];
    readonly IReadOnlyDictionary<string,JointDrive> drives;
    public IReadOnlyDictionary<string,Matrix4x4> Transforms=>delta;
    public float Time {get;private set;}
    public Matrix4x4 Mount(Explorer.Socket socket)=>Matrix4x4.CreateTranslation(socket.At)*poses[socket.Joint];

    public JointMotion(IEnumerable<Explorer.Bone> bones,IReadOnlySet<string> visible,
        IReadOnlyDictionary<string,JointDrive> drives)
    {
        this.drives=drives;
        foreach(var b in bones){
            if(b.Rule!=null && (!visible.Contains(b.Name) || (b.Parent!=null && !poses.ContainsKey(b.Parent))))continue;
            var local=About(b.Pivot,Quaternion.CreateFromAxisAngle(Vector3.UnitZ,b.RestAngle));
            var bind=local*(b.Parent==null?Matrix4x4.Identity:poses[b.Parent]);
            Matrix4x4.Invert(bind,out var inverse);
            links.Add(new(b,inverse,local,b.Rule==null?null:new(),b.Rule==null?null:JointDrive.From(b.Rule)));
            poses[b.Name]=bind;delta[b.Name]=Matrix4x4.Identity;
        }
        // Resolve once, not on every spring step. A pair shares a parent, so
        // moving the driver earlier cannot disturb parent-before-child order.
        foreach(var (id,drive) in drives){
            if(drive.Follow is not {} source || source==id || drives.GetValueOrDefault(source)?.Follow!=null)continue;
            int to=links.FindIndex(l=>l.Bone.Name==id),from=links.FindIndex(l=>l.Bone.Name==source);
            if(to<0 || from<0)continue;
            var follower=links[to];var leader=links[from];
            if(follower.Swing==null || leader.Swing==null || follower.Bone.Parent!=leader.Bone.Parent)continue;
            follower.Swing.Source=leader.Swing;
            if(from>to){links.RemoveAt(from);links.Insert(to,leader);}
        }
    }

    // Rotate an on-screen handle about the camera normal in the joint's
    // parent frame, before multiplying by the authored rest transform.
    public Vector3 LocalAxis(Explorer.Bone bone,Vector3 eye)
    {
        var parent=bone.Parent==null?Matrix4x4.Identity:poses[bone.Parent];
        var axes=Matrix4x4.CreateRotationZ(bone.RestAngle)*parent;
        return Vector3.Normalize(Vector3.TransformNormal(eye,Matrix4x4.Transpose(axes)));
    }

    static Matrix4x4 About(Vector3 pivot,Quaternion q)=>Matrix4x4.CreateTranslation(-pivot)*
        Matrix4x4.CreateFromQuaternion(q)*Matrix4x4.CreateTranslation(pivot);

    static Quaternion ClampRotation(Quaternion q,float max)
    {
        q=Quaternion.Normalize(q);
        if(q.W<0)q=-q;
        var axis=new Vector3(q.X,q.Y,q.Z);
        if(axis.LengthSquared()<1e-12f || max<=0)return Quaternion.Identity;
        if(q.W>=MathF.Cos(max*.5f))return q;
        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis),max);
    }

    static Quaternion Align(Vector3 from,Vector3 to)
    {
        float w=1+Vector3.Dot(from,to);
        if(w>1e-5f)return Quaternion.Normalize(new Quaternion(Vector3.Cross(from,to),w));
        var side=Math.Abs(from.X)<.9f?Vector3.UnitX:Vector3.UnitY;
        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(from,side)),MathF.PI);
    }

    static Quaternion SwingPose(Swing state,JointRule rule,JointDrive drive,Vector3 pivot,
        Matrix4x4 parent,Quaternion target)
    {
        if(rule.Reach.LengthSquared()<1e-10f)return Quaternion.Identity;
        var rest=Vector3.Normalize(rule.Reach);
        var goal=Vector3.TransformNormal(Vector3.Transform(rest,target),parent);
        if(!state.Started || drive.Weight<=0){
            state.Started=true;state.Pivot=pivot;state.Direction=goal;
            state.Velocity=state.Previous=Vector3.Zero;
            return target;
        }
        var velocity=(pivot-state.Pivot)/StepSeconds;
        var acc=(velocity-state.Previous)/StepSeconds;
        if(acc.LengthSquared()>1600)acc=Vector3.Normalize(acc)*40;
        state.Pivot=pivot;state.Previous=velocity;
        float strength=drive.Strength;
        var d=state.Direction;
        // A short link already inherits the parent's rotation. Limit how much a
        // change at that pivot can drive it again, especially near a long tip.
        float lever=Math.Max(.05f,rule.Reach.Length());
        var acceleration=Vector3.Cross(d,new Vector3(0,-9.8f*rule.Gravity/lever,0)-acc/Math.Max(.25f,lever))
            +Vector3.Cross(d,goal)*(400*strength*strength);
        var spin=(state.Velocity+acceleration*StepSeconds)*MathF.Exp(-(2+22*strength)*StepSeconds);
        spin-=d*Vector3.Dot(spin,d);
        float speed=spin.Length();
        if(speed>1e-6f)d=Vector3.Normalize(Vector3.Transform(d,Quaternion.CreateFromAxisAngle(spin/speed,speed*StepSeconds)));
        // For a rigid parent the transpose takes a direction back to local space.
        var local=Vector3.TransformNormal(d,Matrix4x4.Transpose(parent));
        var correction=Align(Vector3.Transform(rest,target),local);
        var limited=ClampRotation(correction*target,drive.Limit*rad);
        state.Direction=Vector3.TransformNormal(Vector3.Transform(rest,limited),parent);
        state.Velocity=Vector3.Dot(d,state.Direction)<.99995f?spin*.3f:spin;
        return Quaternion.Slerp(target,limited,drive.Weight);
    }

    // Sample the ordinary passive joint at rest once for a cached pose.
    // The origin stays fixed. Contact with the floor is resolved by the rig.
    public static float RestPitch(JointRule rule){
        var state=new Swing();
        var drive=JointDrive.From(rule);
        var q=Quaternion.Identity;
        for(int i=0;i<120;i++)
            q=SwingPose(state,rule,drive,Vector3.Zero,Matrix4x4.Identity,Quaternion.Identity);
        return 2*MathF.Atan2(q.X,q.W)/rad;
    }

    public void ResetSprings(){
        Time=0;
        foreach(var link in links)if(link.Swing!=null)link.Swing.Started=false;
    }

    // One fixed step. A world actor can supply its own rigid transform and local animation.
    public void Step(Matrix4x4 world,IReadOnlyDictionary<string,Quaternion>? animation=null)
        =>Apply(world,animation,null,0,null);

    // Scrubbing must produce the same pose from either direction. Use the
    // mount, rest angles and limits, with no history-dependent spring or wave.
    public void Seek(AnimationClip clip,double frame,AnimationClip? backdrop=null)
    {
        var offset=clip.Evaluate("anchor",frame,backdrop).Translation();
        Apply(Matrix4x4.CreateTranslation(offset),null,clip,frame,backdrop);
    }

    void Apply(Matrix4x4 world,IReadOnlyDictionary<string,Quaternion>? animation,AnimationClip? clip,double frame,AnimationClip? backdrop)
    {
        if(clip==null)Time+=StepSeconds;
        foreach(var link in links){
            var bone=link.Bone;
            var parent=bone.Parent==null?world:poses[bone.Parent];
            var q=clip?.Evaluate(bone.Name,frame,backdrop).Rotation()??animation?.GetValueOrDefault(bone.Name,Quaternion.Identity)??Quaternion.Identity;
            var offset=Vector3.Zero;
            if(bone.Rule is {} rule){
                var drive=drives.GetValueOrDefault(bone.Name,link.Default!);
                offset=new Vector3(drive.X,drive.Y,drive.Z)/Explorer.Units;
                var state=link.Swing!;
                bool running=state.Started;
                if(state.Source is {} source){
                    // Reflect the resolved local rotation across X. Keep this
                    // pivot, rest transform and safety stops, without a second spring.
                    var r=source.Local;
                    q=ClampRotation(drive.Mirror?new(r.X,-r.Y,-r.Z,r.W):r,drive.Limit*rad);
                    state.Started=clip==null;
                }else{
                    float yaw=drive.Yaw+(clip==null?drive.Wave*MathF.Sin(Time*3.4f+rule.Phase):0);
                    var target=ClampRotation(q*Quaternion.CreateFromYawPitchRoll(yaw*rad,drive.Pitch*rad,drive.Roll*rad),drive.Limit*rad);
                    var pivot=Vector3.Transform(bone.Pivot+offset,parent);
                    q=clip==null?SwingPose(state,rule,drive,pivot,parent,target):target;
                }
                if(drive.PitchMax<60 || drive.YawMax<60 || drive.RollMax<60 || drive.Speed>0){
                    // Limit after secondary motion too. Scrubbing has no previous frame.
                    float Clamp(float v,float max,float old){
                        float step=drive.Speed*StepSeconds;
                        if(clip==null && running && step>0)v=Math.Clamp(v,old-step,old+step);
                        return Math.Clamp(v,-max,max);
                    }
                    var angles=new PoseKey(1).FromRotation(q);
                    var last=state.Last;
                    state.Last=new(1,Clamp(angles.Pitch,drive.PitchMax,last.Pitch),
                        Clamp(angles.Yaw,drive.YawMax,last.Yaw),Clamp(angles.Roll,drive.RollMax,last.Roll));
                    q=ClampRotation(state.Last.Rotation(),drive.Limit*rad);
                }
                state.Local=q;
            }
            var pose=About(bone.Pivot,q)*link.Bind*Matrix4x4.CreateTranslation(offset)*parent;
            poses[bone.Name]=pose;
            delta[bone.Name]=link.BindInverse*pose;
        }
    }
}
