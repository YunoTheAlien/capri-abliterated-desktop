using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public static IReadOnlyList<Tile> BuildingProducts(Tile station)=>station switch{
        JoinerBench=>[TimberBoards,TimberLog,BuildingStairs,Fence,Gate],
        Stonecutter=>[LargeBricks,BuildingStairs,StoneWall,Fence,Gate],
        _=>[]
    };

    // One unit of a finish is a physical item, even when it shares a stack
    // with a different material. Nothing is debited until the full bill fits.
    public static Formula? BuildingRecipe(Tile station,Tile item,BoundaryChoice choice){
        if(!BuildingProducts(station).Contains(item) || !choice.Valid)return null;
        bool timber=BoundaryParts.Materials[choice.Material].Wood;
        if(timber!=(station==JoinerBench))return null;
        var parts=new List<Ingredient>();
        int width=item==Gate?choice.Width:1;
        int output=item switch{
            BuildingStairs=>4,TimberBoards or LargeBricks or StoneWall=>2,Fence when timber=>2,_=>1
        };
        if(timber){
            parts.Add(new(width,Forest.Timber(choice.Material)));
            if(item==Gate)parts.Add(new(1,IronIngot));
        }else{
            string material=choice.Material;
            Tile basis=material.EndsWith("terracotta",StringComparison.Ordinal) || material=="brick"?Brick:
                material=="flagstone"?Flagstone:Cobble;
            parts.Add(new(item==Gate?2+(choice.Panel?width:0):1,basis));
            Tile accent=material switch{
                "sandstone" or "pale-limestone" or "sandy-jadestone"=>Sand,
                "basalt_side" or "burnt-tuff" or "coal-crust"=>CoalPiece,
                "ice-spar"=>IceShard,
                "prism" or "prism-base" or "violet-spar" or "star-quartz" or "cinder-vein" or "ember-slag" or "underworld-red-rock"=>StarShard,
                _ when material.Contains("grotto")=>StarShard,
                _ when material.EndsWith("coal-ore")=>CoalPiece,
                _ when material.EndsWith("diamond-ore")=>Gem,
                _ when material.EndsWith("gold-ore")=>RawGold,
                _ when material.EndsWith("iron-ore")=>RawIron,
                _ when material.EndsWith("copper-ore")=>RawCopper,
                _=>Air
            };
            if(accent!=Air)parts.Add(new(1,accent));
            if(item is Gate or Fence || choice.Inlay){
                var finish=choice.Metal switch{"copper"=>CopperIngot,"steel"=>Steel,"gold"=>GoldIngot,_=>IronIngot};
                bool hingesOnly=item==Gate && choice.Panel && choice.Plain;
                parts.Add(hingesOnly?new(1,IronIngot):new(item==Fence && choice.Tall?2:width,finish));
            }
        }
        return new(station,output,0,parts.ToArray());
    }

    public bool MakeBuildingPart(Valley land,Tile item,BoundaryChoice choice,bool nearbyFirst=false){
        if(Creative || Trace(land) is not Contact hit || land.OrderAt(hit.Target)!=null ||
           land.RestingPart(hit.Target)!=null || BuildingRecipe(hit.Kind,item,choice) is not {} recipe)return false;
        var supplies=Supplies(land,true,nearbyFirst);
        if(supplies.Capacity(item,recipe)<1)return false;
        supplies.Pay(recipe,1);
        GiveBuildingPart(item,choice,recipe.Output);
        SelectFinish(item,choice);
        Equip(item);
        return true;
    }
    internal void GiveBuildingPart(Tile item,BoundaryChoice choice,int count){
        FittedStock.Append(Bag,item,[new(new(item){Finish=choice},count)]);
        Give(item,count);
    }
}
