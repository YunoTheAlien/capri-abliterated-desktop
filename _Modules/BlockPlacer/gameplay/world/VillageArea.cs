namespace BlockPlacer.Gameplay;

// A village's area: each member's footprint grown by AreaReach in every direction, joined.
public sealed partial class Valley
{
    public const int AreaReach=50;
    public bool InVillageArea(Settlement village,Cell at)=>Members(village).Any(l=>InArea(l,at));
    public Settlement? AreaVillage(Cell at)=>Villages.FirstOrDefault(v=>InVillageArea(v,at));
    static bool InArea(VillageLot lot,Cell at){
        var plan=lot.Parcel.Plan;int x=at.X-lot.Front.X,y=at.Y-lot.Front.Y,z=at.Z-lot.Front.Z;
        return x>=-plan.Radius-AreaReach && x<=plan.Radius+AreaReach &&
            z>=-plan.Depth-AreaReach && z<=AreaReach && y>=-1-AreaReach && y<=plan.Height+AreaReach;
    }
}
