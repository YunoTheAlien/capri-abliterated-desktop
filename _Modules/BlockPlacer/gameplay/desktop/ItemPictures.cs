using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Inventory only. Keep the 3D held, placed and station models independent.
    // These are the active atlas cells from immediately before 6b893c97abd.
    internal static readonly IReadOnlyDictionary<Tile,(string Sheet,int Index,int Columns)> ItemPictures=
        new Dictionary<Tile,(string,int,int)>{
        [Tile.MatterChamber]=("containers-matter",7,3),
        [Tile.MatterSpewer]=("containers-matter",8,3),
        [Tile.MatterCharge]=("containers-matter",5,3),
        [Tile.MetalPlate]=("metal-scraps-stock",6,3),
        [Tile.Rivets]=("hardware-mechanical",1,3),
        [Tile.Steel]=("metal-ingots",2,3),
        [Tile.DriveBelt]=("machine-motion",8,3),
        [Tile.Clutch]=("machine-motion",1,3),
        [Tile.Flint]=("common-drops",1,3),
        [Tile.Stick]=("wood-stone-basics",0,3),
        [Tile.Bark]=("wood-stone-basics",2,3),
        [Tile.Pebble]=("wood-stone-basics",6,3),
        [Tile.CoalPiece]=("raw-ore-gems",0,3),
        [Tile.RawIron]=("raw-ore-gems",1,3),
        [Tile.RawCopper]=("raw-ore-gems",3,3),
        [Tile.RawGold]=("raw-ore-gems",6,3),
        [Tile.Gem]=("raw-ore-gems",7,3),
        [Tile.Fibre]=("common-drops",2,3),
        [Tile.Shard]=("common-drops",3,3),
        [Tile.IceShard]=("common-drops",4,3),
        [Tile.LooseBrick]=("common-drops",6,3),
        [Tile.Shell]=("common-drops",7,3),
        [Tile.LooseGravel]=("mineral-construction",8,3),
        [Tile.Clay]=("mineral-construction",0,3),
        [Tile.RawMeat]=("protein-dairy",6,3),
        [Tile.Roast]=("protein-dairy",7,3),
        [Tile.Fur]=("animal-materials",2,3),
        [Tile.Feather]=("animal-materials",4,3),
        [Tile.AnimalFat]=("creature-drops",0,3),
        [Tile.AnimalTooth]=("creature-drops",4,3),
        [Tile.AnimalClaw]=("creature-drops",5,3),
        [Tile.Bone]=("creature-drops",2,3),
        [Tile.AnimalBone]=("animal-materials",5,3),
        [Tile.Wheat]=("grains-legumes",0,3),
        [Tile.Flour]=("pantry",0,3),
        [Tile.Mushroom]=("herbs-fungi",0,3),
        [Tile.Bread]=("savoury",0,3),
        [Tile.VegetableSoup]=("savoury",1,3),
        [Tile.MeatStew]=("savoury",2,3),
        [Tile.MushroomPie]=("savoury",5,3),
        [Tile.BerryTart]=("baking-desserts",2,3),
        [Tile.ApplePie]=("baking-desserts",3,3),
        [Tile.IronIngot]=("metal-ingots",0,3),
        [Tile.CopperIngot]=("metal-ingots",1,3),
        [Tile.GoldIngot]=("metal-ingots",4,3),
        [Tile.Axle]=("machine-motion",0,3),
        [Tile.CrystalApple]=("cosmic-produce",8,4),
        [Tile.CrystalBerries]=("cosmic-produce",9,4),
        [Tile.CrystalPotato]=("cosmic-produce",10,4),
        [Tile.CrystalCarrot]=("cosmic-produce",11,4)
    };
}
