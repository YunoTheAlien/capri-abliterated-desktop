using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// One invitation authorises one natural stem. Never persist a pending swing,
// retarget a replacement block or spend a tool from the leader's pack.
public sealed partial class TreeHelp
{
    readonly Expedition world;
    readonly ExplorerState leader,friend;
    readonly Cell root;
    readonly Tile wood;
    readonly int height;
    Tile held;
    int elapsed,work;
    bool reached;
    readonly DesktopNeon.Choices.SeedExample<Cell> example=new();
    Guid attempt;
    Cell? shown;
    Cell approach;
    public bool HasExample=>Stalled && shown.HasValue;
    public bool NeedsNewPosition {get;private set;}
    public bool VerifiedExample=>example.Read(out _);
    public bool BelongsTo(Expedition game)=>world==game && leader==game.Players[0] && friend==game.Players[1];
    public int Cut {get;private set;}
    public bool Active {get;private set;}=true;
    public bool Completed=>collect?Collected>0 && Collected>=height:Cut==height;
    public bool Stalled {get;private set;}
    public bool Swinging=>Active && work>0;
    public Cell Target=>PickingUp?root:root+new Cell(0,Cut,0);
    public string Status {get;private set;}="I'm walking to the tree.";

    TreeHelp(Expedition game,Cell stem,Tile kind,int size){
        world=game;leader=game.Players[0];friend=game.Players[1];
        root=stem;wood=kind;height=size;
    }

    static string? Ready(ExplorerState owner,ExplorerState helper){
        if(!helper.Joined || helper.WaitHere || Vector3.DistanceSquared(owner.Feet,helper.Feet)>32*32)
            return "Invite me to follow you nearby first.";
        if(helper.Creative || helper.Driving!=null || owner.Driving!=null)
            return "I need to be on foot in Survival, with you nearby.";
        if(helper.Food<=0 || helper.Health(10)<=1)return "I need food or care before I can chop.";
        return null;
    }

    static bool Timber(Tile t)=>Forest.Trunk(t) || t is Log or Birch;
    static bool Wild(Valley land,Cell p,Tile t)=>!land.Edited(p) && land.Block(p)==t &&
        land.Lot(p)==null && !land.Warded(p) && !land.OnTrack(p) && !land.InBelt(p);

    static TreeHelp? Inspect(Expedition game,int x,int z,Cell? aimed){
        var land=game.Land;
        var down=new Cell(0,-1,0);
        var stem=aimed??new Cell(x,land.Profile.Surface(x,z)+1,z);
        if(aimed!=null){
            // Shelves and wetlands can put the visible tree away from the
            // nominal surface. Never jump a gap or follow a different trunk.
            var trunk=land.Block(stem);
            if(!Timber(trunk))return null;
            for(int i=1;i<8 && land.Block(stem+down)==trunk;i++)stem+=down;
        }
        var soil=stem+down;
        if(Vector3.DistanceSquared(game.Players[1].Feet,stem.Centre)>12*12 ||
            Vector3.DistanceSquared(game.Players[0].Feet,stem.Centre)>16*16)return null;
        var kind=land.Block(stem);
        if(!Timber(kind) || land.Edited(soil) || land.Block(soil) is not (Dirt or Sand or Snow or Mud or BogTurf))return null;
        int count=0;
        var p=stem;
        while(land.Block(p)==kind){
            if(count>=8 || !Wild(land,p,kind))return null;
            count++;
            p+=new Cell(0,1,0);
        }
        if(count<3 || aimed is {} hit && (hit.Y<stem.Y || hit.Y>=p.Y) || !ClearAbove(land,p))return null;
        return new(game,stem,kind,count);
    }
    static bool ClearAbove(Valley land,Cell p)=>!land.Edited(p) &&
        (land.Block(p) is Air or Leaves or Aspen || Forest.Crown(land.Block(p)));

    // The player can point higher or lower on the same unedited trunk. No
    // coordinates, player identity or world ID need to enter the desktop.
    public sealed class AimOffer
    {
        readonly record struct Stem(Expedition Game,ExplorerState Owner,ExplorerState Helper,Cell Root,Tile Wood,int Height);
        readonly DesktopNeon.Choices.SeedTarget<Stem> target=new(3000);

        static Stem? Read(Expedition game){
            if(game.Land.Flat || game.Land.CrystalZone || Ready(game.Players[0],game.Players[1])!=null ||
                game.Players[0].Trace(game.Land) is not {} hit || !Timber(hit.Kind) ||
                Inspect(game,hit.Target.X,hit.Target.Z,hit.Target) is not {} tree)return null;
            return new(game,tree.leader,tree.friend,tree.root,tree.wood,tree.height);
        }

        public string Advertise(Expedition game,long now){
            var id=target.Offer(Read(game),now);
            return id.Length==0?"target":"target_"+id;
        }

        public bool Take(Expedition game,string verb,long now)=>
            target.Take(verb.StartsWith("target_",StringComparison.Ordinal)?verb[7..]:"",Read(game),now);
        public void Clear()=>target.Clear();
    }

    public static string? Request(Expedition game,out TreeHelp? order,bool requireAim=false){
        order=null;
        var owner=game.Players[0];var helper=game.Players[1];
        if(Ready(owner,helper) is {} problem)return problem;
        if(game.Land.Flat || game.Land.CrystalZone)return "I need a natural tree in Riverside.";
        if(owner.Trace(game.Land) is {} hit && Timber(hit.Kind)){
            order=Inspect(game,hit.Target.X,hit.Target.Z,hit.Target);
            if(order==null)return "That isn't a clear natural trunk. Please point me at another tree.";
        }else{
            if(requireAim)return "Please point at the trunk of the tree you mean.";
            var pos=Cell.At(helper.Feet);
            float best=12*12;
            for(int dx=-12;dx<=12;dx++)for(int dz=-12;dz<=12;dz++){
                if(dx*dx+dz*dz>144 || Inspect(game,pos.X+dx,pos.Z+dz,null) is not {} tree)continue;
                float distance=Vector3.DistanceSquared(helper.Feet,tree.root.Centre);
                if(distance>=best)continue;
                order=tree;best=distance;
            }
            if(order==null)return "I can't find a clear natural tree nearby. Can you show me one?";
        }
        // Use an owned hatchet when possible. The running game decides whether
        // a hand strike works and how long it takes. Never use the matter stream.
        if(helper.Held()!=Hatchet && helper.Bag.GetValueOrDefault(Hatchet)>0){
            if(!helper.Slots.Contains(Hatchet) && !helper.ExtraSlots.Any(row=>row.Contains(Hatchet)) &&
                !Enumerable.Range(0,ExplorerState.BindingCount).Any(i=>helper.Bar()[i]==Air && helper.SoulAt(i)==null)){
                order=null;return "Please put my hatchet on my hotbar.";
            }
            helper.Equip(Hatchet);
        }
        order.held=helper.Held();
        if(order.held==MatterSpewer || order.held==Hatchet && helper.Bag.GetValueOrDefault(Hatchet)<1 ||
            helper.Milliseconds(order.wood)<=0){
            order=null;return "I need a working hatchet in my pack to chop that.";
        }
        helper.ResetPath();
        return null;
    }

    void Stop(string note){
        Active=false;friend.ResetPath();
        if(attempt!=Guid.Empty){
            if(Completed)example.Confirm(attempt);
            else ForgetExample();
        }
        Status=Cut>0 && !Completed?$"I cut {Cut} of {height} trunk blocks. "+note:note;
    }
    public void Cancel(){if(Active)Stop(collect?"I stopped collecting wood.":"I stopped chopping.");}

    // Recheck the original object after the approach has stopped. A waiting
    // question never makes a fresh selection or equips a tool.
    public bool CanReview(Expedition game){
        if(!Stalled || game!=world || game.Players[0]!=leader || game.Players[1]!=friend ||
            Ready(leader,friend)!=null || friend.Held()!=held ||
            held==Hatchet && friend.Bag.GetValueOrDefault(Hatchet)<1 ||
            Vector3.DistanceSquared(leader.Feet,root.Centre)>24*24)return false;
        var land=game.Land;
        if(land.Edited(root+new Cell(0,-1,0)) || !ClearAbove(land,root+new Cell(0,height,0)))return false;
        for(int i=0;i<height;i++)if(!Wild(land,root+new Cell(0,i,0),wood))return false;
        return true;
    }

    // A shown position is evidence about the current target. No movement,
    // tool change or automatic retry occurs until a separate player order.
    public bool ShowPosition(Expedition game,Guid key){
        if(!CanReview(game) || leader.MovingVertically() || leader.Trace(game.Land) is not {} hit ||
            hit.Target!=root || hit.Kind!=wood)return false;
        return Offer(game,Cell.At(leader.Feet),key);
    }

    public bool OfferPrevious(Expedition game,TreeHelp previous,Guid key){
        if(NeedsNewPosition || previous==this || previous.world!=game || previous.friend!=friend || previous.leader!=leader ||
            !previous.example.Read(out var offset) || !CanReview(game))return false;
        // Compare the two failed approaches, before normal following can
        // move the helper. Rotate only on an exact horizontal bearing match.
        var from=previous.approach;
        for(int i=0;i<4;i++){
            if(from.X*approach.Z==from.Z*approach.X && from.X*approach.X+from.Z*approach.Z>0)
                return Offer(game,root+offset,key);
            from=new Cell(-from.Z,0,from.X);
            offset=new Cell(-offset.Z,offset.Y,offset.X);
        }
        return false;
    }

    bool Offer(Expedition game,Cell spot,Guid key){
        if(!ExplorerState.ExampleView(game.Land,spot,root) ||
            !example.Offer(key,new Cell(spot.X-root.X,spot.Y-root.Y,spot.Z-root.Z)))return false;
        shown=spot;
        return true;
    }

    // Keep the goal. A player correction withdraws this proposal first, even
    // when the newly shown position cannot be verified. Do not recall the
    // discarded approach on this job or change another job's verified result.
    public bool CorrectPosition(Expedition game,Guid key,bool replace,out Guid next){
        next=key;
        if(!HasExample || !CanReview(game) || !example.Reject(key))return false;
        shown=null;
        NeedsNewPosition=true;
        next=Guid.NewGuid();
        if(replace)ShowPosition(game,next);
        return true;
    }

    public bool RequestPosition(Expedition game,Guid key,out Guid next){
        next=Guid.NewGuid();
        if(TryPosition(game,key))return true;
        if(!example.Renew(key,next))next=key;
        return false;
    }

    internal bool TryPosition(Expedition game,Guid key){
        // The player may have moved during the question. Reapply the original
        // admission radius and exact stem inspection without retargeting.
        if(!CanReview(game) || shown is not {} spot || leader.Touches(spot) ||
            Inspect(game,root.X,root.Z,root) is not {} current || current.root!=root ||
            current.wood!=wood || current.height!=height || friend.Milliseconds(wood)<=0 ||
            !example.TryStart(key,ExplorerState.ExampleView(game.Land,spot,root),out var offset))return false;
        shown=root+offset;
        attempt=key;
        Stalled=false;Active=true;elapsed=work=0;
        friend.ResetPath();
        Status="I'm trying the position you showed me.";
        return true;
    }

    public void ForgetExample(){
        if(Active)return;
        example.Forget();shown=null;attempt=Guid.Empty;
    }

    // Report a change only for a committed native harvest. The same tool wear,
    // range, line of sight and ground drops apply as for the controlled explorer.
    public bool Advance(Expedition game,int ms){
        if(!Active)return false;
        if(game!=world || game.Players[0]!=leader || game.Players[1]!=friend){Cancel();return false;}
        if(Ready(leader,friend) is {} problem){Stop(problem);return false;}
        if(PickingUp)return ms>0 && AdvancePickup(game.Land,ms);
        if(friend.Held()!=held || held==Hatchet && friend.Bag.GetValueOrDefault(Hatchet)<1){
            Stop("My held tool changed.");return false;
        }
        if(ms<=0)return false;
        var land=game.Land;
        var target=Target;
        if(Vector3.DistanceSquared(leader.Feet,root.Centre)>24*24){
            Stop("I stopped because we moved too far from the tree.");return false;
        }
        if(land.Edited(root+new Cell(0,-1,0)) || !ClearAbove(land,root+new Cell(0,height,0))){
            Stop("The tree or its surroundings changed.");return false;
        }
        for(int i=0;i<height;i++){
            var block=root+new Cell(0,i,0);
            if(i<Cut?land.Block(block)!=Air:!Wild(land,block,wood)){
                Stop("The trunk changed. I left the rest alone.");return false;
            }
        }
        if((elapsed+=ms)>24000){
            // An expired approach leaves a question for the caller. A partial
            // harvest is progress and never a request to repeat the same work.
            Stalled=!reached;
            if(Stalled){
                var at=Cell.At(friend.Feet);
                approach=new Cell(at.X-root.X,0,at.Z-root.Z);
            }
            Stop(Stalled?"I tried to reach the tree to chop it, but I didn't get close enough to cut the trunk.":
                "I ran out of time to finish the trunk.");
            return false;
        }
        // The helper's solid-target approach uses the same trace as an aimed crop.
        // From that footing the higher blocks can be reached with normal tool range.
        if(Cut==0){
            if(shown is {} spot){
                if(leader.Touches(spot) || !ExplorerState.ExampleView(land,spot,target)){
                    Stop("That position is no longer clear.");return false;
                }
                if(!friend.ApproachExample(land,spot,ms*.001f)){work=0;return false;}
            }else if(!friend.ApproachWork(land,target,ms*.001f,crop:true)){
                work=0;return false;
            }
        }
        if(Cut>0)friend.Walk(land,Math.Min(ms,100)*.001f,Vector2.Zero);
        var delta=target.Centre-friend.Eye();
        friend.Yaw=MathF.Atan2(delta.X,-delta.Z);
        friend.Pitch=MathF.Atan2(delta.Y,MathF.Sqrt(delta.X*delta.X+delta.Z*delta.Z));
        if(friend.MovingVertically() || friend.Trace(land) is not {} hit || hit.Target!=target || hit.Kind!=wood || land.VineAt(hit)){
            Stop("I can't reach the trunk from here.");return false;
        }
        reached=true;
        int duration=friend.Milliseconds(wood);
        if(duration<=0){Stop("I need a working hatchet.");return false;}
        if(work==0)Status=$"I'm chopping trunk block {Cut+1} of {height}.";
        work+=Math.Min(ms,100);
        if(work<duration)return false;
        int before=land.DropRevision;
        if(!friend.Harvest(land,hit) || land.Block(target)!=Air){
            Stop("I couldn't cut that block.");return false;
        }
        Cut++;work=0;
        if(PickingUp){
            elapsed=0;
            Status="The trunk is down. I'm picking up the wood.";
        }else if(Completed)Stop($"I cut the trunk into {Cut} blocks."+
            (land.DropRevision!=before?" The wood dropped on the ground.":""));
        return true;
    }
}
