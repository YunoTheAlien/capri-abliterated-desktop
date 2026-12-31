using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

internal sealed partial class LandmarkPlan
{
    enum SupplyKind { Watch, Shrine, Explorer, Vault }
    // A plan holds only the initial contents. A player never receives a
    // reference to this data, even after the district has been evicted.
    internal readonly Dictionary<Cell,(Tile Item,int Count)[]> SuppliesAt=[];

    void Supplies(int x,int y,int z,SupplyKind kind){
        if(!profile.SurfaceLandmarks || !profile.SiteSupplies)return;
        var p=site.At(x,y,z);
        int Count(int maximum)=>(int)(profile.Hash(p.X,p.Y,p.Z,6621)*maximum)+1;
        bool alternate=profile.Hash(p.X,p.Y,p.Z,6622)<.5;
        SuppliesAt.Add(p,kind switch{
            SupplyKind.Watch=>[(Flint,Count(3)),(alternate?Fibre:Charcoal,2)],
            SupplyKind.Shrine=>[(Torch,Count(3)),(alternate?CopperIngot:TinIngot,1)],
            SupplyKind.Explorer=>[(Torch,2+Count(2)),(alternate?Bread:Charcoal,2)],
            _=>[(SilverIngot,Count(2)),(alternate?GoldIngot:Gem,1)]
        });
        Put(x,y,z,Chest);
    }
}

public sealed partial class Valley
{
    internal bool AllowDiscovery {get;set;}=true;

    // Tracing the block has loaded its plan. Keep passive views read-only
    // so looking at a chest cannot register it for automatic crafting.
    (Tile Item,int Count)[]? InitialSupplies(Cell at){
        if(!AllowDiscovery || !SiteSupplies || !SurfaceLandmarks ||
            !districts.TryGetValue((at.X>>9,at.Z>>9),out var district) ||
            district.Plan is not {} plan || !plan.SuppliesAt.TryGetValue(at,out var items) ||
            Touched(at) || Block(at)!=Chest)return null;
        return items;
    }

    internal PackCount[]? PreviewStock(System.Numerics.Vector3 eye,Cell at){
        if(System.Numerics.Vector3.DistanceSquared(at.Centre,eye)>ChestRange*ChestRange)return null;
        if(chests.TryGetValue(at,out var bin))
            return ConstructionAt(at)?null:bin.Take(bin.Slots).Select(e=>new PackCount(e.Key,e.Value)).ToArray();
        return InitialSupplies(at)?.Select(e=>new PackCount(e.Item,e.Count)).ToArray();
    }

    // Promotion to a saved edit is permanent, including after emptying or lifting.
    ChestStock? DiscoverSupplies(Cell at){
        if(InitialSupplies(at) is not {} items)return null;
        Set(at,Chest);
        var bin=chests[at];
        foreach(var (item,count) in items)bin.Add(item,count);
        return bin;
    }
}
