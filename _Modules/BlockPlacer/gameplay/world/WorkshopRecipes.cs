using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.ExplorerState;

namespace BlockPlacer.Gameplay;

// Carried tooling is checked for each batch. Only the listed stock is spent.
// A wooden pattern survives casting. A hand stone needs no geared power.
public static class WorkshopRecipes
{
    // Unattended pressing has one unambiguous default per feedstock.
    // Other shapes still need an explicit order at the bench.
    static Formula Alloy(int a,Tile first,int b,Tile second)=>
        new(Forge,a+b,2300,new(a,first),new(b,second),Fuel.Forge()){Tools=[Crucible]};
    static readonly Tile[] Pressed=[CopperWire,Rivets,MetalPlate];
    public static Tile Press(Tile stock){
        foreach(var product in Pressed)
            if(Parts[product].Parts is [{Count:1} part] && part.Choices.Contains(stock))return product;
        return Air;
    }
    public static int PressYield(Tile product)=>Pressed.Contains(product)?Parts[product].Output:0;

    public static readonly IReadOnlyDictionary<Tile,Formula> Parts=new Dictionary<Tile,Formula>{
        [IronPickHead]=new(Forge,1,2000,new Ingredient(2,IronIngot)),
        [CopperPickHead]=new(Forge,1,1500,new Ingredient(2,CopperIngot)),
        [IronAxeHead]=new(Forge,1,1800,new Ingredient(2,IronIngot)){Tools=[SmithHammer]},
        [SteelPickHead]=new(Anvil,1,2100,new Ingredient(2,Steel)){Tools=[SmithHammer]},
        [SteelAxeHead]=new(Anvil,1,2100,new Ingredient(2,Steel)){Tools=[SmithHammer]},
        [MatterForge]=new(Table,1,2600,new(2,Brick),new(2,MetalPlate),new(1,EtchedBoard),new(2,MagiChip)),
        [RunedPickHead]=new(MatterForge,1,2200,new(1,SteelPickHead),new(1,StarShard),new(1,CopperWire)),
        [RunedAxeHead]=new(MatterForge,1,2200,new(1,SteelAxeHead),new(1,StarShard),new(1,CopperWire)),
        [FlintPoint]=new(Spot,1,720,new Ingredient(1,Flint)),
        [CopperPoint]=new(Forge,1,1200,new Ingredient(1,CopperIngot)),
        [IronPoint]=new(Forge,1,1500,new Ingredient(1,IronIngot)),
        [SteelPoint]=new(Anvil,1,1700,new Ingredient(1,Steel)){Tools=[SmithHammer]},
        [RunedPoint]=new(MatterForge,1,2200,new(1,SteelPoint),new(1,StarShard),new(1,CopperWire)),
        [FlintHoeHead]=new(Spot,1,800,new Ingredient(1,Flint)),
        [CopperHoeHead]=new(Forge,1,1250,new Ingredient(1,CopperIngot)),
        [IronHoeHead]=new(Forge,1,1600,new Ingredient(1,IronIngot)),
        [WateringCan]=new(Table,1,900,new(1,StandingBucket),new(1,CopperIngot,IronIngot),new(1,Stick,SwordGrip)),
        [CopperShovelHead]=new(Forge,1,1500,new Ingredient(2,CopperIngot)),
        [IronShovelHead]=new(Forge,1,2000,new Ingredient(2,IronIngot)),
        [SteelShovelHead]=new(Anvil,1,2100,new Ingredient(2,Steel)){Tools=[SmithHammer]},
        [RunedShovelHead]=new(MatterForge,1,2200,new(1,SteelShovelHead),new(1,StarShard),new(1,CopperWire)),
        [IronBlade]=new(Anvil,1,1400,new Ingredient(2,IronIngot)){Tools=[SmithHammer]},
        [SwordGuard]=new(Anvil,1,800,new Ingredient(1,IronIngot)){Tools=[SmithHammer]},
        [Pommel]=new(Anvil,1,650,new Ingredient(1,IronIngot)){Tools=[SmithHammer]},
        [SwordGrip]=new(Table,1,650,new(1,Stick),new(1,Bark,Fibre,Litter)),
        [CopperBlade]=new(Anvil,1,1050,new Ingredient(2,CopperIngot)){Tools=[SmithHammer]},
        [SteelBlade]=new(Anvil,1,1700,new Ingredient(2,Steel)){Tools=[SmithHammer]},
        [RunedBlade]=new(MatterForge,1,2200,new(1,SteelBlade),new(1,StarShard),new(1,CopperWire)),
        [SweptGuard]=new(Anvil,1,950,new(1,Steel),new(1,CopperWire)){Tools=[SmithHammer]},
        [BraidedGrip]=new(Table,1,800,new(1,Stick),new(2,Fibre),new(1,Fur)),
        [HeavyPommel]=new(Anvil,1,850,new Ingredient(1,Steel)){Tools=[SmithHammer]},
        [IronSword]=new(Anvil,1,1200,new(1,IronBlade,CopperBlade,SteelBlade,RunedBlade),
            new(1,SwordGuard,SweptGuard),new(1,SwordGrip,BraidedGrip),new(1,Pommel,HeavyPommel)){Tools=[SmithHammer]},
        [MatterChamber]=new(Table,1,1250,new(2,Glass),new(2,CopperIngot),new(1,CopperWire)),
        [MatterCharge]=new(MatterForge,4,850,new Ingredient(1,StarShard)),
        [MatterSpewer]=new(Table,1,2000,new(1,MatterChamber),new(2,MetalPlate),new(1,MagiChip),new(1,SwordGrip)),
        [SmithHammer]=new(Spot,1,850,new(1,Flint),new(1,Stick),new(1,Fibre,Bark,Litter)),
        [Anvil]=new(Forge,1,1900,new(3,IronIngot),new(1,Log,Birch,Starwood)){Tools=[SmithHammer]},
        [StoneChisel]=new(Spot,1,650,new(1,Flint),new(1,Stick),new(1,Bark,Fibre,Litter)),
        [HandStone]=new(Table,1,1100,new(1,Cobble),new(1,Stick),new(1,Planks)){Tools=[Flint]},
        [Crucible]=new(Oven,1,1600,new(2,Clay),Fuel.Oven()),
        [HotCrucible]=new(Forge,1,1000,new(1,Crucible,CrucibleTongs),new(1,IronIngot)),
        [WoodWheel]=new(Table,1,600,new(1,Planks),new(1,Stick)){Tools=[StoneChisel]},
        [WoodGear]=new(Table,1,500,new Ingredient(1,WoodWheel)){Tools=[StoneChisel]},
        [SandMould]=new(Table,1,450,new(1,Planks),new(1,Sand)),
        [Tongs]=new(Anvil,1,700,new Ingredient(1,IronIngot)){Tools=[SmithHammer]},
        [ChiselBlank]=new(Forge,1,1100,new(1,SandMould),new(1,IronIngot)){Tools=[Flint,SmithHammer,Crucible]},
        [IronChisel]=new(HandStone,1,500,new(1,ChiselBlank),new(1,Stick)),
        [IronGear]=new(Forge,1,1600,new Ingredient(1,IronIngot)){Tools=[SmithHammer,IronChisel]},
        [CastGear]=new(HandStone,1,500,new Ingredient(1,GearCasting)),
        [Axle]=new(Table,1,900,new(1,Planks),new(1,Stick)){Tools=[Hatchet]},
        [DriveBelt]=new(Table,1,750,new(2,Stick),new(2,Fibre,Bark,Litter)),
        [Funnel]=new(Table,1,700,new(2,Planks),new(1,CopperIngot,Brass)),
        [Ward]=new(Table,1,900,new(6,Pebble),new(1,Log,Birch,Starwood),new(1,StarShard)),
        [AreaFlatten]=new(Table,1,900,new(6,Pebble),new(1,Log,Birch,Starwood),new(1,Chest)),
        [Hopper]=new(Table,1,900,new(1,Funnel),new(1,IronIngot,Bronze)),
        [PoweredGrinder]=new(Table,1,1400,new(1,HandStone),new(1,Axle),new(1,IronGear,CastGear)),
        [ItemFilter]=new(Table,1,800,new(1,Funnel),new(1,Glass),new(1,CopperWire)),
        [Splitter]=new(Table,1,850,new(2,Funnel),new(1,WoodGear)),
        [MechanicalArm]=new(Table,1,1600,new(1,Tongs),new(1,Axle),new(1,IronGear,CastGear),new(2,CopperWire)),
        [ProgramBlock]=new(Table,1,1800,new(1,Motherboard),new(1,MechanicalArm),new(1,ComputerCase)),
        [CoveredRun]=new(Table,1,1200,new(2,DriveBelt),new(4,Planks),new(2,Axle)),
        [ChestTrolley]=new(Table,1,1250,new(2,IronIngot),new(1,Axle),new(2,WoodWheel)),
        [FuelSaver]=new(Table,1,1800,new(2,Brass),new(1,MetalPlate),new(2,CopperWire)),
        [GoldRack]=new(Table,1,1600,new(4,GoldIngot),new(2,IronIngot,NickelSilver,RoseGold),new(1,Chest)),
        [DiamondRack]=new(Table,1,2200,new(4,Gem),new(4,GoldIngot),new(1,Chest)),
        [SoulBattery]=new(Table,1,1600,new(1,BlueCrystal),new(2,CopperIngot),new(1,CopperWire)),
        [RadiantBattery]=new(Table,1,2200,new(1,SoulBattery),new(1,RadiantCrystal),new(2,GoldIngot)),
        [SoulEngine]=new(Table,1,2400,new(1,TrainMotor),new(1,RadiantCrystal),new(1,MagiChip),new(2,CopperWire)),
        [TrainMotor]=new(Table,1,1800,new(2,IronGear),new(2,CopperWire),new(1,Axle)),
        [TrainTank]=new(Table,1,1700,new(1,RainBarrel),new(2,CopperIngot,Cupronickel),new(1,Funnel)),
        [FreightRail]=new(Table,1,1600,new(4,IronIngot),new(4,Planks),new(2,Axle),new(1,Chest)),
        [Clutch]=new(Table,1,1050,new(1,IronGear,CastGear),new(1,Axle),new(1,IronIngot)){Tools=[SmithHammer]},
        // Whole ingots in and out. The crucible is reusable, coal is consumed.
        [Bronze]=Alloy(3,CopperIngot,1,TinIngot),
        [Brass]=Alloy(2,CopperIngot,1,ZincIngot),
        [Electrum]=Alloy(1,GoldIngot,1,SilverIngot),
        [Cupronickel]=Alloy(3,CopperIngot,1,NickelIngot),
        [RoseGold]=Alloy(3,GoldIngot,1,CopperIngot),
        [NickelSilver]=new(Forge,4,2500,new(2,CopperIngot),new(1,NickelIngot),new(1,ZincIngot),Fuel.Forge()){Tools=[Crucible]},
        [Steel]=new(Forge,2,2100,new(2,IronIngot),new(1,Glass,Shard),new(1,Bone,Shell),Fuel.Forge()){Tools=[Crucible]},
        [MetalPlate]=new(Forge,1,1250,new Ingredient(1,Steel)){Tools=[SmithHammer]},
        [CopperWire]=new(Forge,4,1050,new Ingredient(1,CopperIngot)){Tools=[SmithHammer]},
        [Rivets]=new(Forge,6,900,new Ingredient(1,IronIngot)){Tools=[SmithHammer]},
        [SolderIron]=new(Table,1,1000,new(1,CopperIngot,Electrum),new(1,Stick)),
        [SolderBench]=new(Table,1,1250,new(2,IronIngot),new(1,Flagstone),new(1,CopperWire)){Tools=[SmithHammer]},
        [ChipCore]=new(Forge,2,700,new(1,Gem),new(1,Glass),Fuel.Forge()){Tools=[Crucible]},
        [MagiChip]=new(SolderBench,2,650,new(2,ChipCore),new(1,CopperWire)){Tools=[SolderIron]},
        [SailSheet]=new(Table,1,850,new Ingredient(6,Fibre)),
        [SailFrame]=new(Table,1,1100,new(3,Planks),new(4,Stick),new(1,Rivets)),
        [WindRotor]=new(Table,1,2800,new(4,SailSheet),new(4,SailFrame),new(2,Axle),new(1,Clutch)),
        [MillRotor]=new(Table,1,4000,new(12,SailSheet),new(8,SailFrame),new(3,Axle),new(1,Clutch)),
        [TowerRotor]=new(Table,1,4800,new(16,SailSheet),new(12,SailFrame),new(4,Axle),new(1,Clutch)),
        [VerticalShaft]=new(Table,1,600,new Ingredient(1,Axle)),
        [BevelGear]=new(Table,1,1200,new(1,WoodGear),new(1,IronGear),new(1,Axle)),
        [RotaryQuern]=new(Table,1,1300,new(2,Cobble),new(2,Planks),new(1,Stick)),
        [Wheel3]=new(Table,1,1800,new(12,Planks),new(1,Axle),new(1,Clutch)),
        [Wheel5]=new(Table,1,2400,new(24,Planks),new(2,Axle),new(1,Clutch),new(4,Rivets)),
        [Wheel7]=new(Table,1,3000,new(36,Planks),new(3,Axle),new(1,Clutch),new(8,Rivets)),
        [Watermill]=new(Table,1,1800,new(6,Planks),new(1,Axle),new(1,Clutch)),
        [DoubleBellows]=new(Table,1,1200,new(3,Planks),new(1,DriveBelt),new(1,CopperIngot),new(1,Axle)),
        [TripHammer]=new(Table,1,1800,new(1,Anvil),new(1,SmithHammer),new(1,Axle),new(1,IronGear,CastGear)),
        [EtchingTank]=new(Table,1,900,new(2,Glass),new(2,Clay),new(1,CopperWire)),
        [Etchant]=new(Table,2,450,new(1,Berries),new(1,StarShard)),
        [BlankBoard]=new(Table,1,650,new(1,Glass),new(2,CopperWire)),
        [EtchedBoard]=new(EtchingTank,1,900,new(1,BlankBoard),new(1,Etchant)),
        [Motherboard]=new(SolderBench,1,1400,new(1,EtchedBoard),new(2,MagiChip),new(2,CopperWire)){Tools=[SolderIron]},
        [GraphicsCard]=new(SolderBench,1,1300,new(1,EtchedBoard),new(1,MagiChip),new(1,IronGear,CastGear)){Tools=[SolderIron]},
        [CpuCard]=new(SolderBench,1,1200,new(1,EtchedBoard),new(2,MagiChip)){Tools=[SolderIron]},
        [MemoryCard]=new(SolderBench,1,900,new(1,EtchedBoard),new(1,MagiChip),new(1,CopperWire)){Tools=[SolderIron]},
        [MagiDrive]=new(Table,1,1400,new(1,EtchedBoard),new(2,MagiChip),new(1,Steel)),
        [ComputerCase]=new(Table,1,1400,new(2,MetalPlate),new(4,CopperWire),new(3,Rivets)){Tools=[SmithHammer]}
    };

    static WorkshopRecipes(){
        var recipes=(Dictionary<Tile,Formula>)Parts;
        foreach(var tier in CapacityRack.Tiers)
            if(!recipes.ContainsKey(tier.Item))
                recipes.Add(tier.Item,new(Table,1,1600,new(tier.Units,tier.Material),new(2,Rivets),new(1,Chest)));
    }

    public static bool Tool(Tile item)=>item is Tongs or CrucibleTongs or PouringTongs or SmithHammer or Crucible or IronChisel or StoneChisel or SolderIron or IronSword or Spear or MatterSpewer;
    public static string Name(Tile item)=>item switch{
        Spear=>"Spear",FlintPoint=>"Flint point",CopperPoint=>"Copper point",IronPoint=>"Iron point",
        SteelPoint=>"Steel point",RunedPoint=>"Runed point",
        Hoe=>"Hoe",FlintHoeHead=>"Flint hoe head",CopperHoeHead=>"Copper hoe head",IronHoeHead=>"Iron hoe head",
        WateringCan=>"Watering can",StandingBucket=>"Standing bucket",RainBarrel=>"Rain barrel",
        CopperShovelHead=>"Copper shovel head",IronShovelHead=>"Iron shovel head",
        SteelShovelHead=>"Steel shovel head",RunedShovelHead=>"Runed shovel head",
        Ward=>"Ward",AreaFlatten=>"Area flatten",
        Funnel=>"Funnel",Hopper=>"Hopper",PoweredGrinder=>"Powered grinder",ItemFilter=>"Item filter",
        Splitter=>"Splitter",MechanicalArm=>"Mechanical arm",ProgramBlock=>"Assembly controller",
        Bronze=>"Bronze",Brass=>"Brass",Electrum=>"Electrum",Cupronickel=>"Cupronickel",
        NickelSilver=>"Nickel silver",RoseGold=>"Rose gold",
        PackedTrain=>"Locomotive",PackedCart=>"Rail cart",ChestTrolley=>"Chest trolley",_ when CapacityRack.IsRack(item)=>CapacityRack.Name(item)+" capacity rack",FuelSaver=>"Fuel economiser",SoulEngine=>"Soul engine",ChargedCrystal=>"Charged soul crystal",
        SoulBattery=>"Soul battery",RadiantBattery=>"Radiant battery",TrainMotor=>"Train motor",TrainTank=>"Train water tank",
        CoveredRun=>"Covered conveyor",FreightRail=>"Freight rail",CopperGrit=>"Copper grit",IronGrit=>"Iron grit",GoldGrit=>"Gold grit",
        WindRotor=>"Wind rotor 7×7",MillRotor=>"Mill rotor 17×17",TowerRotor=>"Tower rotor 21×21",
        VerticalShaft=>"Vertical shaft",BevelGear=>"Bevel gears",SailFrame=>"Wooden sail frame",SailSheet=>"Sail sheet",RotaryQuern=>"Rotary quern",
        TripHammer=>"Trip hammer",Wheel3=>"Wheel 3×3",Wheel5=>"Wheel 5×5",Wheel7=>"Wheel 7×7",Watermill=>"Waterwheel",DoubleBellows=>"Double bellows",EtchingTank=>"Etching tank",Etchant=>"Etching acid",EtchedBoard=>"Etched PCB",IronPickHead=>"Iron pick head",Anvil=>"Anvil",ChipCore=>"Chip core",
        IronBlade=>"Iron blade",SwordGuard=>"Crossguard",SwordGrip=>"Wrapped grip",Pommel=>"Pommel",IronSword=>"Iron sword",
        CopperBlade=>"Copper blade",SteelBlade=>"Steel blade",RunedBlade=>"Runed blade",
        SweptGuard=>"Swept guard",BraidedGrip=>"Braided grip",HeavyPommel=>"Heavy pommel",
        MatterChamber=>"Matter chamber",MatterCharge=>"Matter charge",MatterSpewer=>"Matter spewer",
        CopperPickHead=>"Copper pick head",SteelPickHead=>"Steel pick head",RunedPickHead=>"Runed pick head",
        IronAxeHead=>"Iron axe head",SteelAxeHead=>"Steel axe head",RunedAxeHead=>"Runed axe head",MatterForge=>"Matter forge",
        SmithHammer=>"Smithing hammer",HandStone=>"Grindstone",
        SolderBench=>"Soldering bench",ChiselBlank=>"Chisel blank",GearCasting=>"Gear casting",Crucible=>"Clay crucible",StoneChisel=>"Stone chisel",
        HotCrucible=>"Molten iron",WoodWheel=>"Wooden wheel",SandMould=>"Sand mould",Tongs=>"Tongs",
        WoodGear=>"Wooden gear",IronChisel=>"Iron chisel",IronGear=>"Forged gear",CastGear=>"Cast gear",
        Axle=>"Wooden axle",DriveBelt=>"Drive belt",Clutch=>"Dog clutch",Steel=>"Steel ingot",
        MetalPlate=>"Steel plate",CopperWire=>"Copper wire",Rivets=>"Iron rivets",SolderIron=>"Soldering iron",
        MagiChip=>"Magi-chip",BlankBoard=>"Blank board",Motherboard=>"Motherboard",GraphicsCard=>"Graphics card",
        CpuCard=>"Processor",MemoryCard=>"Memory",MagiDrive=>"Magi-drive",
        ComputerCase=>"Computer case",_=>throw new ArgumentOutOfRangeException(nameof(item))
    };
}
