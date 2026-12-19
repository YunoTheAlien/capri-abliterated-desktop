using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    // Old room bookmarks could intersect a thin rug. Only move a trapped
    // player when there is room directly above, then settle on the surface.
    public bool ClearFloorOverlap(Valley land,float clearance){
        if(!Collides(land,Feet))return false;
        var raised=Feet+Vector3.UnitY*clearance;
        if(Collides(land,raised))return false;
        raised.Y+=Travel(land,raised,1,-clearance,out _);
        if(Collides(land,raised))return false;
        Feet=raised;
        vertical=0;
        return true;
    }
}
