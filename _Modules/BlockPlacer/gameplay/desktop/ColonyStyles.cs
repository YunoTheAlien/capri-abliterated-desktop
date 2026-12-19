using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

internal sealed partial class ColonyYard
{
    // Adjacent pairs share a timber yard. Keep the three houses on the same street.
    static string[] StyleNames(){
        string[] roles=["House","Post hall","House","Storehouse","House","Timber yard",
            "Blacksmith","Guard tower","Quarry","Fishing port","Windmill","Market",
            "Inn","Mineshaft","Grain barn","Quarry lodge","Builder yard","Way station",
            "River mill","Orchard farm","Town hall","Bakery","Infirmary","Stables",
            "Barracks","Sawmill","Glassworks","Apiary","Library","Alchemist"];
        return roles.Select((role,i)=>VillagePlan.Styles[i%6/2]+" "+role).ToArray();
    }
    void StylePlot(int id){
        var plot=new ColonyLayout(id,id%6/2);
        plot.StreetLight(-9,4);
        foreach(var (offset,piece) in plot.Cells){
            var cell=start+offset;
            if(piece.Shape is {} design)land.SetDesign(cell,design);
            else land.Set(cell,piece.Tile,shaftX:piece.Side);
            if(Valley.Wheel(piece.Tile))ColonyLayout.FitWheel(land.DriveAt(cell)!);
        }
    }
}
