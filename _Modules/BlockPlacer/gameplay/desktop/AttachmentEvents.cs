using System.Numerics;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// Prepare only active points on a visible branch. No per-frame node lookup,
// file reads or world timers for items in storage.
internal sealed class ActivePoint(InputEvent when,AnimationClip clip,string[] tracks)
{
    double time;
    public void Apply(Dictionary<string,Quaternion> pose,bool jump,bool falling,int ms){
        if(!(when==InputEvent.JumpHeld?jump:falling)){time=0;return;}
        time+=ms*.001*clip.Fps;
        double frame=clip.Loop?1+time%clip.Frames:Math.Min(clip.Frames,1+time);
        foreach(var key in tracks)pose[key]=clip.Evaluate(key,frame,null).Rotation();
    }
    public void Clear(Dictionary<string,Quaternion> pose){
        foreach(var key in tracks)pose.Remove(key);
    }
}

public sealed partial class WorkshopWindow
{
    ActivePoint[] gearActions=[];
    internal FlightAssist heldAssist,fallAssist;
    bool jumpHeld;
    void PrepareAttachments(){
        Appearance();
        heldAssist=fallAssist=default;jumpHeld=false;gearActions=[];
        if(!settings.Nodes.Any(n=>n.Interaction is {Event:not InputEvent.Interact,Action:not PartAction.None}))return;
        var bones=settings.Bones(Invisible());
        var live=new List<ActivePoint>();
        AnimationClip[]? clips=null;
        foreach(var point in settings.Nodes){
            if(point.Interaction is not {} rule || rule.Action==PartAction.None ||
                rule.Event==InputEvent.Interact || !bones.Any(b=>b.Name==point.Id))continue;
            var speed=rule.Action switch{
                PartAction.Thrust=>new FlightAssist(rule.Speed,0),
                PartAction.Glide=>new FlightAssist(0,rule.Speed),
                _=>default};
            if(rule.Event==InputEvent.JumpHeld)heldAssist=heldAssist.Merge(speed);
            else fallAssist=fallAssist.Merge(speed);
            if(rule.Clip!=null)clips??=ClipLibrary(false);
            if(settings.Resolve(point,clips) is not {} clip)continue;
            // A clip attached to a pack must not hijack the walk cycle or another accessory.
            string root=settings.RootOf(point.Id);
            var tracks=bones.Where(b=>b.Rule!=null && clip.Tracks.ContainsKey(b.Name) &&
                settings.RootOf(b.Name)==root).Select(b=>b.Name).ToArray();
            if(tracks.Length>0)live.Add(new(rule.Event,clip,tracks));
        }
        gearActions=live.ToArray();
    }
}
