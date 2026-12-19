using System.Numerics;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// A named socket hosts an event and one bounded action. It never runs user code.
// Each branch is addressed by immutable part IDs, even after renaming.
internal enum InputEvent { Interact, JumpHeld, Falling }
internal enum PartAction { None, PlayClip, Grip, Glide, Thrust }
internal sealed record PointRule(InputEvent Event=InputEvent.Interact,PartAction Action=PartAction.None,
    string? Clip=null,int Speed=4)
{
    public bool Valid()=>Enum.IsDefined(Event) && Enum.IsDefined(Action) && Speed is >=1 and <=12 &&
        (Clip==null || Clip.Length is >0 and <=40 && !Clip.Any(char.IsControl));
}

internal sealed partial class WearSettings
{
    public string AddPoint(string parent){
        var id=Add(parent,true);
        int i=1;
        while(InUse("Point "+i))i++;
        Nodes[^1]=Nodes[^1] with{Interaction=new(),Title="Point "+i};
        return id;
    }
    public string[] Split(string parent){
        // Spread across the long axis of the supporting limb, even through a socket.
        var bones=Bones(new HashSet<string>());
        var support=bones.First(b=>b.Name==parent);
        while(support.Rule?.Reach==Vector3.Zero && support.Parent!=null)
            support=bones.First(b=>b.Name==support.Parent);
        var axis=support.Rule!.Reach;
        bool roll=Math.Abs(axis.Y)>=Math.Abs(axis.Z);
        var branches=new[]{Add(parent,false),Add(parent,false)};
        foreach(var id in branches){
            int spread=id==branches[0]?30:-30;
            int index=Nodes.FindIndex(n=>n.Id==id);
            Nodes[index]=Nodes[index] with{Side=Math.Sign(spread)};
            var drive=new JointDrive(60,1,0,Weight:0);
            Drives[id]=roll?drive with{Roll=spread}:drive with{Yaw=spread};
        }
        return branches;
    }

    // Starter shape only. Each nozzle is an ordinary joint with editable cuboids.
    // Power comes from the rule on its parent, independently of the chosen design.
    public void AddJets(string point){
        if(Nodes.Count>30 || Nodes.Any(n=>n.Parent==point) ||
            !Nodes.Any(n=>n.Id==point && n.Parent=="pack" && n.Interaction?.Action==PartAction.Thrust))return;
        foreach(int side in new[]{-1,1}){
            string id=Add(point,false);
            Rename(id,side<0?"Left jet":"Right jet");
            Drives[id]=Drives[id] with{X=side*12,Z=-12,Roll=side*5,RollMax=18};
            // Stock pack links are .11 blocks wide. Sizes below are in Explorer units.
            BlockChange Part(int y,int z,int w,int h,int d,uint tint,BlockShape cut=BlockShape.Box)=>
                new(0,side*24,y,z,w-28,h-28,d-28,Shape:cut,Tint:tint);
            Blocks[id]=[
                Part(38,-12,26,50,24,0x394352),
                Part(38,-25,31,55,29,0x637580,BlockShape.Chamfer),
                Part(61,-25,28,8,27,0xd08e3a,BlockShape.Chamfer),
                Part(38,-40,13,28,4,0x26313a),
                Part(38,-43,5,20,2,0x67efff),
                Part(16,-25,32,8,30,0xe09c42,BlockShape.Chamfer),
                Part(8,-25,21,8,21,0x293041),
                Part(1,-25,28,6,28,0x81929a,BlockShape.Chamfer),
                Part(-4,-25,22,4,22,0x67efff,BlockShape.Chamfer)
            ];
        }
    }

    public AnimationClip[] PointClips(Node point,AnimationClip[]? clips){
        if(clips==null)return [];
        if(IsBlock)return clips;
        // A named gear socket only controls tracks on its own branch.
        string root=RootOf(point.Id);
        var matching=new List<AnimationClip>();
        foreach(var clip in clips){
            var tracks=clip.Tracks.Where(t=>RootOf(t.Key)==root).ToDictionary();
            if(tracks.Count>0)matching.Add(clip with{Tracks=tracks});
        }
        return matching.ToArray();
    }

    public AnimationClip? Resolve(Node point,AnimationClip[]? clips){
        if(point.Interaction is not {} rule || rule.Action==PartAction.None)return null;
        if(rule.Action!=PartAction.Grip)return clips?.FirstOrDefault(c=>c.Name==rule.Clip);
        // The point may be the shared pivot or another socket on that pivot.
        string pivot=Nodes.Any(n=>n.Parent==point.Id && !n.Anchor)?point.Id:point.Parent;
        var fingers=Nodes.Where(n=>n.Parent==pivot && !n.Anchor).ToArray();
        if(fingers.Length<2)return null;
        var tracks=new Dictionary<string,PoseKey[]>();
        foreach(var finger in fingers){
            var rest=Drives.GetValueOrDefault(finger.Id);
            var close=new PoseKey(10,Yaw:-(rest?.Yaw??0),Roll:-(rest?.Roll??0));
            tracks[finger.Id]=[new(1),close,close with{Frame=18},new(27)];
        }
        return new AnimationClip("Grip",27,24,false,tracks);
    }
}
