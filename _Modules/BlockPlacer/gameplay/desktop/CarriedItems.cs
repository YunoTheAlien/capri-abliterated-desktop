using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal readonly record struct HandLoad(Tile Kind,BoundaryChoice? Finish=null,BlockDesign? Design=null);

public sealed partial class WorkshopWindow
{
    internal Observer? ExternalBody=>observer;
    internal Observer? CompanionBody=>company;
    HandLoad HeldLoad(ExplorerState player,int seat){
        if(seat==Seat && throwing!=null)return default;
        var item=player.Held();
        if(item==Air && player.SoulAt(player.Selected)!=null)
            item=Land.Animals.Bound(player,seat,player.Selected)?.Soul??Air;
        if(item is Air or Floor || LandView.IsTool(item))return default;
        if(item==CustomBlock)return new(item,Design:DesignFor(seat==1));
        if(!BoundaryParts.Supports(item))return new(item);
        return new(item,HeldFinish(player,item));
    }
    static BoundaryChoice? HeldFinish(ExplorerState player,Tile item)=>
        (player.Creative?player.Yard:player.Fitted(item)?.Finish)?.For(item);
}

sealed partial class LandView
{
    // Use the original geometry without its icon camera, lights or framing.
    // Only the current hand retains an assembled finish or custom design.
    internal static Model3D CarryModel(HandLoad load){
        var item=load.Kind;
        if(load.Design!=null)return DesignModel(load.Design);
        if(item==DecorOakBookcase)return DesignModel(ColonyBlocks.Shape(item));
        if(load.Finish!=null)return PartMesh(item,load.Finish);
        if(item is >=CopperPickHead and <=RunedAxeHead)return MetalEdge(item);
        if(item is >=FoxSkull and <=Carapace or RunnerSkull || HasRemains(item))return TrophyShape(item);
        if(item is not (Wheel3 or Wheel5 or Wheel7 or CastGear) && StockName(item) is {} stockId)
            return stock.Value[stockId];
        if(BlockDrop(item) && item!=CustomBlock)return DropModel(item);
        if(PartShape(item) is {} part)return part;
        if(InventoryShape(item) is {} find)return find;
        if(AnimalFood.Feeds.ContainsKey(item) || AnimalFood.Infuse.ContainsKey(item) || AnimalFood.Grind.ContainsKey(item) ||
            item is StarShard or Carrot or Potato or >=Perch and <=PrimeMeat or >=WildTreat and <=CrystalTreat
                or GlowingSeaCucumber or Snowball or Seeds or Litter or VineScraps or WoodAsh or Chalk or Berries or Apple)return GatheredModel(item);
        if(item is >=CoveredRun and <=GoldGrit || Valley.CanPlace(item) || Valley.WorldTile(item))return BlockMiniature(item);
        if(InventoryPixels.Items.Contains(item))return DropModel(item);
        throw new ArgumentOutOfRangeException(nameof(load),item,"Missing carried model");
    }
}
