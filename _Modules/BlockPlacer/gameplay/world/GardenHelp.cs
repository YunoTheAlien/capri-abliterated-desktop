using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public readonly record struct GardenProgress(int Watered,int Total,Cell? Target=null,int PourMs=0)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool Pouring=>Target!=null;
}

// One request snapshots a patch. Never scan the world or reopen a finished
// bed when wheat changes stage. Only successful pours survive a save.
public sealed class GardenHelp
{
    readonly (Cell Root,Tile Crop)[] beds;
    int index,elapsed,approach,pour,watered;
    GardenHelp((Cell Root,Tile Crop)[] beds)=>this.beds=beds;
    public const int PourTime=550;
    public GardenProgress Progress=>new(watered,beds.Length,pour>0?beds[index].Root:null,pour);
    public string Summary=>$"Watered {watered} of {beds.Length} beds";
    public static bool CanAim(Tile kind)=>kind is Farmland or UnderworldFarmland or Sprout or GreenWheat or
        CarrotTop or PotatoEye or BerryBush || Valley.CosmicStarter(kind);
    static bool Dry(Valley land,Cell root){
        var soil=root+new Cell(0,-1,0);
        return Valley.Inside(root) && Valley.Inside(soil) && land.GrowingBed(root) &&
            !land.WetPlot(soil) && !land.Warded(soil,2) && !land.ConstructionAt(root) &&
            land.CanEnter(root.X,root.Z,VisitorKind.Friendly) && !land.InBelt(root) && !land.OnTrack(root);
    }
    public static string? Request(Valley land,ExplorerState[] players,Cell target,out GardenHelp? work){
        work=null;
        var leader=players[0];var friend=players[1];
        if(!friend.Joined || friend.WaitHere || Vector3.DistanceSquared(friend.Feet,leader.Feet)>32*32)
            return "Ask a nearby following companion";
        if(leader.Held()!=WateringCan || leader.CanWater==0)return "Hold a filled watering can";
        if(leader.PlacementTarget(land) is not {} hit || hit.Target!=target || !CanAim(hit.Kind))
            return "Aim at a growing crop";
        var centre=hit.Kind is Farmland or UnderworldFarmland?target+new Cell(0,1,0):target;
        if(!land.GrowingBed(centre) || land.Warded(centre+new Cell(0,-1,0),2))return "Choose an open planted bed";
        var beds=new List<(Cell Root,Tile Crop)>(9);
        for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
            var root=centre+new Cell(x,0,z);
            if(Dry(land,root))beds.Add((root,land.Block(root)));
        }
        if(beds.Count==0)return "No dry crops in this patch";
        work=new(beds.OrderBy(b=>Vector3.DistanceSquared(b.Root.Centre,centre.Centre))
            .ThenBy(b=>Vector3.DistanceSquared(b.Root.Centre,friend.Feet)).ToArray());
        friend.ResetPath();
        return null;
    }
    public bool Advance(Valley land,ExplorerState[] players,int ms,out string? note){
        var leader=players[0];var friend=players[1];
        note=null;
        if(!friend.Joined || friend.WaitHere || leader.Held()!=WateringCan ||
            Vector3.DistanceSquared(friend.Feet,leader.Feet)>32*32 ||
            Vector3.DistanceSquared(beds[index].Root.Centre,leader.Feet)>32*32){
            note="Watering stopped";return true;
        }
        if(leader.CanWater==0 || (elapsed+=ms)>30000){
            note=Summary+(leader.CanWater==0?" · Can empty":" · Check the path");return true;
        }
        var (root,crop)=beds[index];
        if(land.Block(root)==crop && Dry(land,root) && (approach+=ms)<=6500){
            if(!friend.ApproachWork(land,root,ms*.001f,crop:true)){pour=0;return false;}
            if((pour+=ms)<PourTime)return false;
            if(leader.Pour(land,root+new Cell(0,-1,0))==null)watered++;
        }
        friend.ResetPath();approach=pour=0;
        if(++index<beds.Length && leader.CanWater>0)return false;
        note=Summary+(leader.CanWater==0?" · Can empty":"");
        return true;
    }
}
