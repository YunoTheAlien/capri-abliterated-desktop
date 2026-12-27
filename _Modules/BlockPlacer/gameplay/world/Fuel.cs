using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.ExplorerState;

namespace BlockPlacer.Gameplay;

// FuelPortion denotes one firing. Only a heat slot measures the items in
// firings. Three coal lumps for coke, for example, always mean three lumps.
public static class Fuel
{
    public static int Value(Tile t)=>t switch{Charcoal=>4,CoalPiece=>6,Coke=>12,_=>1};
    public static int Pieces(Tile t,int heat)=>heat<=0?0:1+(heat-1)/Value(t);
    public static Ingredient Oven()=>new(1,Planks,FuelPortion,Charcoal,CoalPiece,Coke);
    public static Ingredient Forge()=>new(1,FuelPortion,Charcoal,CoalPiece,Coke);
    public static IEnumerable<Tile> Priority(Tile[] choices){
        if(choices.Contains(FuelPortion))yield return FuelPortion;
        foreach(var t in choices)if(t!=FuelPortion)yield return t;
    }
}
