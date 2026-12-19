using System.Numerics;

namespace BlockPlacer.Rendering;

// Frames are numbered from one in the file, the timeline and the inspector.
// A key controls the interval on its right, including the seam of a loop.
public enum Interpolation { Linear, Smooth, EaseIn, EaseOut, Hold }

public readonly record struct PoseKey(int Frame,float Pitch=0,float Yaw=0,float Roll=0,
    Interpolation Ease=Interpolation.Smooth,float X=0,float Y=0,float Z=0)
{
    public Quaternion Rotation()=>Quaternion.CreateFromYawPitchRoll(Yaw*MathF.PI/180,Pitch*MathF.PI/180,Roll*MathF.PI/180);
    public Vector3 Translation()=>new Vector3(X,Y,Z)/Explorer.Units;
    public PoseKey Turn(Vector3 axis,float radians){
        var q=Quaternion.CreateFromAxisAngle(axis,radians)*Rotation();
        return FromRotation(q);
    }
    public PoseKey FromRotation(Quaternion q){
        var m=Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q));
        // Inverse of CreateFromYawPitchRoll (YXZ). At a vertical pitch
        // yaw and roll share an axis, so resolve the remaining turn as yaw.
        const float deg=180/MathF.PI;
        bool vertical=MathF.Abs(m.M32)>.999999f;
        return this with{
            Pitch=deg*MathF.Asin(Math.Clamp(-m.M32,-1,1)),
            Yaw=deg*(vertical?MathF.Atan2(-m.M13,m.M11):MathF.Atan2(m.M31,m.M33)),
            Roll=vertical?0:deg*MathF.Atan2(m.M12,m.M22)};
    }
    public PoseKey Mirror()=>this with{Yaw=-Yaw,Roll=-Roll,X=-X};
    internal bool Valid(int frames)=>Frame>=1 && Frame<=frames && Enum.IsDefined(Ease) &&
        Math.Abs(Pitch)<=180 && Math.Abs(Yaw)<=180 && Math.Abs(Roll)<=180 &&
        Math.Abs(X)<=512 && Math.Abs(Y)<=512 && Math.Abs(Z)<=512;
}

public sealed record AnimationClip(string Name,int Frames,int Fps,bool Loop,Dictionary<string,PoseKey[]> Tracks)
{
    // Labels survive a missing part. Only the track key can bind to a joint.
    public Dictionary<string,string>? TrackLabels {get;init;}
    public const int MaxFrames=600;
    public bool Valid(){
        if(string.IsNullOrWhiteSpace(Name) || Name.Length>40 || Name.Any(char.IsControl) ||
            Frames is <2 or >MaxFrames || Fps is <1 or >60 || Tracks==null || Tracks.Count>128)return false;
        if(TrackLabels!=null && (TrackLabels.Count>128 || TrackLabels.Any(p=>
            !Tracks.ContainsKey(p.Key) || string.IsNullOrWhiteSpace(p.Value) ||
            p.Value.Length>64 || p.Value.Any(char.IsControl))))return false;
        foreach(var (name,keys) in Tracks){
            if(string.IsNullOrWhiteSpace(name) || name.Length>64 || name.Any(char.IsControl) ||
                keys==null || keys.Length==0 || keys.Length>Frames)return false;
            int last=0;
            foreach(var key in keys){
                if(!key.Valid(Frames) || key.Frame<=last)return false;
                last=key.Frame;
            }
        }
        return true;
    }
    public bool Has(string bone,int frame)=>Tracks.TryGetValue(bone,out var row) && Array.Exists(row,k=>k.Frame==frame);

    public PoseKey Sample(string bone,double time)
    {
        int frame=(int)Math.Floor(time);
        if(!Tracks.TryGetValue(bone,out var row))return new(frame);
        int lo=0,hi=row.Length;
        while(lo<hi){
            int mid=(lo+hi)/2;
            if(row[mid].Frame<=time)lo=mid+1;else hi=mid;
        }
        if(row.Length==1 || (!Loop && (lo==0 || lo==row.Length)))
            return row[lo==0?0:^1] with{Frame=frame};
        var a=lo==0?row[^1]:row[lo-1];
        var b=lo==row.Length?row[0]:row[lo];
        int start=a.Frame-(lo==0?Frames:0),end=b.Frame+(lo==row.Length?Frames:0);
        float u=(float)((time-start)/(end-start));
        u=a.Ease switch{
            Interpolation.Hold=>0,Interpolation.EaseIn=>u*u,Interpolation.EaseOut=>u*(2-u),
            Interpolation.Smooth=>u*u*(3-2*u),_=>u};
        // Interpolate authored angles so an intentional full turn stays a full turn.
        float Mix(float x,float y)=>x+(y-x)*u;
        return new(frame,Mix(a.Pitch,b.Pitch),Mix(a.Yaw,b.Yaw),Mix(a.Roll,b.Roll),a.Ease,
            Mix(a.X,b.X),Mix(a.Y,b.Y),Mix(a.Z,b.Z));
    }

    // Copy only changed rows. Undo revisions share every unedited track.
    public AnimationClip Edit(IEnumerable<string> names,int frame,Func<string,PoseKey,PoseKey?> change)
    {
        var tracks=new Dictionary<string,PoseKey[]>(Tracks);
        foreach(var name in names){
            var row=Tracks.GetValueOrDefault(name)??[];
            var next=change(name,Sample(name,frame));
            if(next is {} key){
                var list=row.Where(k=>k.Frame!=frame).ToList();
                list.Add(key with{Frame=frame});list.Sort((a,b)=>a.Frame.CompareTo(b.Frame));
                tracks[name]=list.ToArray();
            }else{
                var rest=row.Where(k=>k.Frame!=frame).ToArray();
                if(rest.Length==0)tracks.Remove(name);else tracks[name]=rest;
            }
        }
        var labels=TrackLabels;
        if(labels!=null && labels.Keys.Any(id=>!tracks.ContainsKey(id)))
            labels=labels.Where(p=>tracks.ContainsKey(p.Key)).ToDictionary();
        return this with{Tracks=tracks,TrackLabels=labels};
    }

    public AnimationClip? Move(IEnumerable<string> names,int from,int to){
        var keyed=names.Where(n=>Has(n,from)).ToArray();
        if(to<1 || to>Frames || from==to || keyed.Length==0 || keyed.Any(n=>Has(n,to)))return null;
        return Edit(keyed,from,(_,_)=>null).Edit(keyed,to,(id,_)=>Sample(id,from)) with{TrackLabels=TrackLabels};
    }

    // Layer preview is sparse. A keyed track takes over the joint for
    // the clip, and every other joint continues to follow the base clock.
    public PoseKey Evaluate(string bone,double time,AnimationClip? backdrop){
        if(backdrop==null || Tracks.ContainsKey(bone))return Sample(bone,time);
        double elapsed=(time-1)*backdrop.Fps/Fps;
        double at=backdrop.Loop?1+elapsed%backdrop.Frames:Math.Min(1+elapsed,backdrop.Frames);
        return backdrop.Sample(bone,at) with{Frame=(int)time};
    }

    public static string Opposite(string name)=>name switch{
        "ear_left"=>"ear_right","ear_right"=>"ear_left",
        _ when name.StartsWith("left")=>"right"+name[4..],
        _ when name.StartsWith("right")=>"left"+name[5..],_=>name};

    public static AnimationClip[] Defaults(){
        PoseKey[] Swing(float n)=>[new(1,n),new(7),new(13,-n),new(19)];
        PoseKey[] Bend(int start)=>[new(start),new(start+5,37),new(start+10)];
        return [
            new("Walk",24,24,true,new(){
                ["anchor"]=[new(1,Y:-6),new(7,Y:4),new(13,Y:-6),new(19,Y:4)],
                ["spine"]=[new(1,4,-7),new(13,4,7)],
                ["leftShoulder"]=Swing(-26),["rightShoulder"]=Swing(26),
                ["leftElbow"]=[new(1,-21),new(13,-9)],["rightElbow"]=[new(1,-9),new(13,-21)],
                ["leftHip"]=Swing(27),["rightHip"]=Swing(-27),["leftKnee"]=Bend(1),["rightKnee"]=Bend(13)}),
            new("Wave",36,24,false,new(){
                ["neck"]=[new(1),new(11,0,-10,6),new(30,0,-10,6),new(36)],
                ["rightShoulder"]=[new(1),new(10,-10,0,-110),new(29,-10,0,-110),new(36)],
                ["rightElbow"]=[new(1),new(10,0,0,-28),new(15,0,0,-65),new(20,0,0,-28),
                    new(25,0,0,-65),new(29,0,0,-28),new(36)]}),
            new("Breathe",60,24,true,new(){
                ["anchor"]=[new(1),new(31,Y:3)],["spine"]=[new(1,2),new(31,-2)],["neck"]=[new(1,-1),new(31,2)]})];
    }
}
