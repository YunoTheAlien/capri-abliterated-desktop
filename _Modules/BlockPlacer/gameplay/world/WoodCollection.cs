using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class TreeHelp
{
    bool collect;
    bool PickingUp=>collect && Cut==height;
    public int Collected {get;private set;}

    // One wood request chooses one loose pile or one natural tree. Never
    // upgrade a failed pickup into permission to cut a replacement tree.
    public static string? Gather(Expedition game,out TreeHelp? order,bool looseOnly=false){
        order=null;
        var owner=game.Players[0];var helper=game.Players[1];
        if(Ready(owner,helper) is {} problem)return problem;
        var land=game.Land;
        if(land.Flat || land.CrystalZone)return "I can gather wood in Riverside.";
        var pile=land.NearbyDrops(Cell.At(helper.Feet),12)
            .Where(d=>Forest.Logs.Contains(d.Part.Item) && Nearby(owner,helper,d.At))
            .OrderBy(d=>Vector3.DistanceSquared(helper.Feet,d.At.Centre)).FirstOrDefault();
        if(pile!=null){
            if(!CanCollect(land,pile.At))return "The loose wood is in a restricted area. I'll leave it there.";
            order=new(game,pile.At,pile.Part.Item,0){collect=true,Status="I'm picking up the loose wood."};
            helper.ResetPath();
            return null;
        }
        if(looseOnly)return "I didn't find any loose wood nearby.";
        var result=Request(game,out order);
        if(order!=null){
            order.collect=true;
            order.Status="I found no loose wood nearby. I'll cut one tree and collect the wood.";
        }
        return result;
    }

    public void CollectAfterCut(){
        if(!Active || collect)return;
        collect=true;
        Status="I'll pick up the wood from this tree when I'm done cutting.";
    }

    static bool Nearby(ExplorerState owner,ExplorerState helper,Cell at)=>
        Vector3.DistanceSquared(helper.Feet,at.Centre)<=12*12 && Vector3.DistanceSquared(owner.Feet,at.Centre)<=16*16;

    static bool CanCollect(Valley land,Cell at)=>land.Lot(at)==null && !land.Warded(at,2) &&
        !land.OnTrack(at) && !land.InBelt(at) && land.CanEnter(at.X,at.Z,VisitorKind.Friendly);

    bool AdvancePickup(Valley land,int ms){
        if((elapsed+=ms)>12000 || !Nearby(leader,friend,root) || !CanCollect(land,root)){
            Stop("I couldn't reach the wood to collect it.");return false;
        }
        var item=Forest.Trunk(wood)?Forest.Timber(Forest.Material(wood)):wood;
        long Ground()=>land.NearbyDrops(root,0).Where(d=>d.At==root && d.Part.Item==item).Sum(d=>(long)d.Count);
        long pile=Ground();
        if(pile==0){Stop("The wood is gone. I didn't pick it up.");return false;}
        // Measure only this helper's own native action. Walking can also
        // pick up a pile, so check both the pack and the selected cell.
        int before=friend.Bag.GetValueOrDefault(item);
        if(!friend.TakeDrops(land,root))friend.ApproachWork(land,root,ms*.001f,crop:true);
        int gained=friend.Bag.GetValueOrDefault(item)-before;
        if(gained<=0 || pile-Ground()!=gained)return false;
        Collected=gained;
        Stop(Completed?$"I picked up {gained} {(gained==1?"log":"logs")}. The wood is in my pack.":
            $"I got {gained} of the {height} logs into my pack.");
        return true;
    }
}
