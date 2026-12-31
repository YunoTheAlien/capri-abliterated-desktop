using System.Numerics;
using Region=(int X,int Y,int Z);
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum Tile:ushort {
    Air,Grass,Dirt,Sand,Stone,Cobble,Planks,Log,Birch,Leaves,Aspen,Brick,Shingle,Glass,Gravel,
    Snow,Ice,Coal,Copper,Iron,Gold,Diamond,Spot,Water,Rock,Branch,Tuft,Flower,Floor,
    Pebble,Stick,Bark,Litter,Flint,Hatchet,Pick,Clippers,
    // Append new ids only. Existing v1 packs and edits store the numeric values.
    Table,Flagstone,LooseGravel,CoalPiece,RawIron,RawGold,RawCopper,Gem,Shard,IceShard,
    LooseBrick,Snowball,Clay,Fibre,Bone,Shell,Apple,Seeds,Chest,
    Sprout,GreenWheat,RipeWheat,Wheat,BerryBush,RipeBush,Berries,Mushrooms,Mushroom,
    Sapling,BirchSapling,Cactus,Oven,Forge,Flour,Bread,BerryTart,ApplePie,
    IronIngot,CopperIngot,GoldIngot,IronPick,CopperRoof,MushroomPie,ClayBank,
    SoulCrystal,BlueCrystal,RadiantCrystal,Pedestal,RawMeat,Roast,Fur,Feather,
    FoxSkull,RabbitSkull,FerretSkull,SquirrelSkull,ChickenSkull,DuckSkull,Carapace,AnimalBone,RunnerSkull,Bellcap,GlowReed,StarQuartz,
    CompySkull,RaptorSkull,ThreeHornSkull,ClubTailSkull,PlateBackSkull,CrestGrazerSkull,SailBackSkull,SkyBeakSkull,LongNeckSkull,MothMouseSkull,ProwlerSkull,DrakeSkull,GiantClaw,CerbearHorn,GolemCore,HarpyPlume,SirenFin,TyrantSkull,
    LamiaScale,CentaurBraid,SilkSpool,WolfTuft,
    StarShard,CarrotTop,PotatoEye,RipeCarrots,RipePotatoes,Carrot,Potato,
    FishingRod,Perch,Trout,SilverEel,PrimeMeat,
    CrystalApple,CrystalBerries,CrystalPotato,CrystalCarrot,
    SoulSpice,BrightSpice,RadiantSpice,WildTreat,DinoTreat,RiverTreat,CrystalTreat,
    SmallVeg,MediumVeg,LargeVeg,SmallMeat,MediumMeat,LargeMeat,SmallFish,MediumFish,LargeFish,
    CrystalSmallVeg,CrystalMediumVeg,CrystalLargeVeg,CrystalSmallMeat,CrystalMediumMeat,CrystalLargeMeat,
    CrystalSmallFish,CrystalMediumFish,CrystalLargeFish,
    GrottoStone,GlowSoil,Starwood,StarLeaves,GlowStem,GlowGills,GlowCap,GlowRim,
    CosmicMushroom,Starcap,StarPip,StarCutting,StarEye,StarTop,StarSpores,
    StarAppleBush,StarBerryBush,StarPotatoes,StarCarrots,StarCluster,Lightvine,GlowFern,PrismCluster,PrismBase,PrismTip,BuilderHammer,
    SmithHammer,HandStone,Crucible,WoodGear,IronChisel,IronGear,CastGear,Axle,DriveBelt,Clutch,
    Steel,MetalPlate,CopperWire,Rivets,SolderIron,MagiChip,BlankBoard,Motherboard,GraphicsCard,ComputerCase,
    StoneChisel,Anvil,
    AnimalFat,AnimalTooth,AnimalClaw,
    IronBlade,SwordGuard,SwordGrip,Pommel,IronSword,
    SolderBench,ChiselBlank,GearCasting,ChipCore,CustomBlock,
    StagSkull,GoatSkull,PandaSkull,LynxSkull,OtterSkull,BellSkull,KiteSkull,
    IronPickHead,FlintAxeHead,FlintPickHead,
    WoodWheel,SandMould,GearMould,BuildSite,Tongs,CrucibleTongs,PouringTongs,HotCrucible,PouredGear,EtchingTank,Etchant,EtchedBoard,Watermill,DoubleBellows,MillCasting,TripHammer,Wheel3,Wheel5,Wheel7,
    RaccoonSkull,SkunkSkull,BadgerSkull,BeaverSkull,MooseSkull,ZebraSkull,ElephantSkull,
    ToucanSkull,OwlSkull,PuffinSkull,BlueJaySkull,FlamingoSkull,AlligatorSkull,MonitorSkull,
    Funnel,Hopper,PoweredGrinder,ItemFilter,Splitter,MechanicalArm,ProgramBlock,CoveredRun,FreightRail,CopperGrit,IronGrit,GoldGrit,
    Letterbox,VillageSign,ShopWindow,MarketShade,MillFront,TimberFrame,Ward,
    BoarSkull,WolfSkull,LeopardSkull,GrizzlySkull,BisonSkull,MammothSkull,PachySkull,
    Lava,
    CopperPickHead,SteelPickHead,RunedPickHead,IronAxeHead,SteelAxeHead,RunedAxeHead,MatterForge,
    JoinerBench,Stonecutter,
    // Permanent item IDs. New finishes are appended after this set.
    DecorOakFrame,DecorBirchFrame,DecorStarFrame,DecorOakBoards,
    DecorBirchBoards,DecorStarBoards,DecorOakEndGrain,DecorBirchEndGrain,
    DecorStarEndGrain,DecorOakFloor,DecorBirchFloor,DecorStarFloor,
    DecorOakInfill,DecorBirchInfill,DecorStarInfill,DecorOakPlaster,
    DecorBirchPlaster,DecorStarPlaster,DecorOakLeftBrace,DecorBirchLeftBrace,
    DecorStarLeftBrace,DecorOakRightBrace,DecorBirchRightBrace,DecorStarRightBrace,
    DecorOakStairs,DecorBirchStairs,DecorStarStairs,DecorOakSlab,
    DecorBirchSlab,DecorStarSlab,DecorOakPost,DecorBirchPost,
    DecorStarPost,DecorOakBeam,DecorBirchBeam,DecorStarBeam,
    DecorOakBeamEnd,DecorBirchBeamEnd,DecorStarBeamEnd,DecorOakTrim,
    DecorBirchTrim,DecorStarTrim,DecorOakRail,DecorBirchRail,
    DecorStarRail,DecorOakShutter,DecorBirchShutter,DecorStarShutter,
    DecorOakPlanter,DecorBirchPlanter,DecorStarPlanter,DecorOakWindow,
    DecorBirchWindow,DecorStarWindow,DecorOakCasement,DecorBirchCasement,
    DecorStarCasement,DecorOakLeftSlate,DecorBirchLeftSlate,DecorStarLeftSlate,
    DecorOakRightSlate,DecorBirchRightSlate,DecorStarRightSlate,DecorOakRoofStair,
    DecorBirchRoofStair,DecorStarRoofStair,DecorOakRoofCorner,DecorBirchRoofCorner,
    DecorStarRoofCorner,DecorOakRidge,DecorBirchRidge,DecorStarRidge,
    DecorOakRoofSlab,DecorBirchRoofSlab,DecorStarRoofSlab,DecorOakVerge,
    DecorBirchVerge,DecorStarVerge,DecorOakCorbel,DecorBirchCorbel,
    DecorStarCorbel,DecorMasonry,DecorStone,DecorFieldstone,
    DecorFooting,DecorStoneSlab,DecorOakBracket,DecorBirchBracket,
    DecorStarBracket,DecorOakHook,DecorBirchHook,DecorStarHook,
    DecorLantern,DecorFirelight,DecorIronTrim,DecorRope,
    DecorOakSailcloth,DecorBirchSailcloth,DecorStarSailcloth,DecorOakPennant,
    DecorBirchPennant,DecorStarPennant,DecorOakBanner,DecorBirchBanner,
    DecorStarBanner,DecorOakCrate,DecorBirchCrate,DecorStarCrate,
    DecorOakBookcase,DecorBirchBookcase,DecorStarBookcase,DecorOakBottles,
    DecorBirchBottles,DecorStarBottles,DecorOakTarget,DecorBirchTarget,
    DecorStarTarget,DecorOakHive,DecorBirchHive,DecorStarHive,
    DecorFoliage,DecorOakFlowers,DecorBirchFlowers,DecorStarFlowers,
    DecorGrain,DecorStraw,DecorStoneStairs,
    CopperBlade,SteelBlade,RunedBlade,SweptGuard,BraidedGrip,HeavyPommel,
    MatterChamber,MatterCharge,MatterSpewer,
    GlowingSeaCucumber,
    Fence,Gate,
    TimberBoards,TimberLog,LargeBricks,BuildingStairs,StoneWall,
    OakTrunk,BirchTrunk,CedarTrunk,AspenTrunk,PineTrunk,IronwoodTrunk,RubberTrunk,CherryTrunk,JungleTrunk,MyrtleTrunk,IronbarkTrunk,DeadTrunk,
    OakCrown,BirchCrown,CedarCrown,AspenCrown,PineCrown,IronwoodCrown,RubberCrown,CherryCrown,JungleCrown,MyrtleCrown,IronbarkCrown,
    CedarSapling,AspenSapling,PineSapling,IronwoodSapling,RubberSapling,CherrySapling,JungleSapling,MyrtleSapling,IronbarkSapling,StarSapling,
    DirtPath,Terracotta,WhiteTerracotta,LightGrayTerracotta,GrayTerracotta,BlackTerracotta,
    BrownTerracotta,RedTerracotta,OrangeTerracotta,YellowTerracotta,LimeTerracotta,GreenTerracotta,
    CyanTerracotta,LightBlueTerracotta,BlueTerracotta,PurpleTerracotta,MagentaTerracotta,PinkTerracotta,
    Farmland,UnderworldFarmland,RainBarrel,Cauldron,StandingBucket,
    Shovel,CopperShovelHead,IronShovelHead,SteelShovelHead,RunedShovelHead,
    DecorOakCabinet,DecorBirchCabinet,DecorStarCabinet,
    DecorOakDresser,DecorBirchDresser,DecorStarDresser,
    DecorOakTable,DecorBirchTable,DecorStarTable,
    DecorOakSeat,DecorBirchSeat,DecorStarSeat,
    DecorOakSofa,DecorBirchSofa,DecorStarSofa,
    DecorOakBed,DecorBirchBed,DecorStarBed,
    DecorOakLattice,DecorBirchLattice,DecorStarLattice,
    DecorOakShingles,DecorBirchShingles,DecorStarShingles,
    DecorOakRunner,DecorBirchRunner,DecorStarRunner,
    Hoe,FlintHoeHead,CopperHoeHead,IronHoeHead,WateringCan,
    Spear,FlintPoint,CopperPoint,IronPoint,
    Mud,BogTurf,MarshReed,LilyPad,
    VegetableSoup,MeatStew,
    SteelPoint,RunedPoint,
    FishingHook,
    PressedMint,StripedShell,PeachRibbon,SunflowerPacket,HandwrittenChorus,SailorKnot,KiteBolt,FoldedBlossom,
    Dedication,BrassFeather,OakPlectrum,InitialledJar,SeaGlass,WatchPendant,PaperStars,PaintedCup,
    BarkPaper,PaperBird,RiverKite,CupGame,LanternShade,LanternFrame,
    PaperCutting,PaperBookmark,
    AnnaNote,CherryNote,ChesaNote,CloverNote,FionaNote,JustinNote,KiraNote,KoraNote,
    LauraNote,LeeNote,LexNote,LucyNote,LunaNote,RenNote,SophieNote,VasNote,
    BreedingBook,
    AreaFlatten,
    ScreenWeave,ScreenPetal,ScreenLozenge,ScreenSquare,
    BuildingSlab,
    DecorMasonrySlab,DecorMasonryStairs,
    ScreenFan,ScreenKey,ScreenReed,ScreenStar,ScreenKnot,ScreenWave,ScreenBloom,ScreenCross,
    CarvedWeave,CarvedPetal,CarvedLozenge,CarvedSquare,CarvedFan,CarvedKey,CarvedReed,CarvedStar,CarvedKnot,CarvedWave,CarvedBloom,CarvedCross,
    LatticeWeave,LatticePetal,LatticeLozenge,LatticeSquare,LatticeFan,LatticeKey,LatticeReed,LatticeStar,LatticeKnot,LatticeWave,LatticeBloom,LatticeCross,
    LatticeSlabWeave,LatticeSlabPetal,LatticeSlabLozenge,LatticeSlabSquare,LatticeSlabFan,LatticeSlabKey,LatticeSlabReed,LatticeSlabStar,LatticeSlabKnot,LatticeSlabWave,LatticeSlabBloom,LatticeSlabCross,
    GoldRack,DiamondRack,TrainMotor,TrainTank,
    Tin,Zinc,Silver,Nickel,RawTin,RawZinc,RawSilver,RawNickel,
    TinGrit,ZincGrit,SilverGrit,NickelGrit,TinIngot,ZincIngot,SilverIngot,NickelIngot,
    Bronze,Brass,Electrum,Cupronickel,NickelSilver,RoseGold,
    Charcoal,Coke,FuelPortion,Retort,SealingPitch,ChestTrolley,PackedTrain,PackedCart,
    CopperRack,IronRack,TinRack,ZincRack,BronzeRack,BrassRack,SteelRack,SilverRack,NickelRack,CupronickelRack,NickelSilverRack,ElectrumRack,RoseGoldRack,FuelSaver,
    CpuCard,MemoryCard,MagiDrive,SoulEngine,ChargedCrystal,SoulBattery,RadiantBattery,SoulConverter,VineScraps,JungleVine,BareStarAppleBush,BareStarBerryBush,
    BurntLog,WoodAsh,Limestone,Chalk,
    SailSheet,SailFrame,WindRotor,RotaryQuern,MillRotor,TowerRotor,BevelGear,VerticalShaft,Torch,
}
public readonly record struct Cell(int X,int Y,int Z){
    public static Cell At(Vector3 p)=>new((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y),(int)MathF.Floor(p.Z));
    public static Cell operator +(Cell a,Cell b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public (int X,int Y,int Z) Region=>(X>>4,Y>>4,Z>>4);
    public (int X,int Z) Chunk=>(X>>4,Z>>4);
    public Vector3 Centre=>new(X+.5f,Y+.5f,Z+.5f);
}
public sealed partial class Valley(int seed,bool crystal=false,bool relief=false)
{
    // Reserve arithmetic headroom for neighbour reads. No gameplay floor or sky cap.
    public const int Limit=int.MaxValue-512,Bottom=-Limit,Ceiling=Limit;
    public readonly RiverProfile Profile=new(seed,relief && !crystal);
    public bool Relief=>Profile.Relief && !Flat;
    public int Seed=>seed;
    public bool Flat {get;init;}
    public bool VariedForest {get;init;}=true;
    public bool ForestEdges {get;init;}=true;
    public bool Wetlands {get;init;}=true;
    public bool JungleGrowth {get;init;}=true;
    public bool RegionalTerrain {get=>Profile.RegionalTerrain;init=>Profile.RegionalTerrain=value;}
    public bool VolcanicBiome {get=>Profile.VolcanicBiome;init=>Profile.VolcanicBiome=value;}
    public bool ErodedCliffs {get=>Profile.ErodedCliffs;init=>Profile.ErodedCliffs=value;}
    public bool MountainWindows {get=>Profile.MountainWindows;init=>Profile.MountainWindows=value;}
    public bool StackedSpans {get=>Profile.StackedSpans;init=>Profile.StackedSpans=value;}
    public bool WeatheredRanges {get=>Profile.WeatheredRanges;init=>Profile.WeatheredRanges=value;}
    public bool SurfaceLandmarks {get=>Profile.SurfaceLandmarks;init=>Profile.SurfaceLandmarks=value;}
    public bool SiteSupplies {get=>Profile.SiteSupplies;init=>Profile.SiteSupplies=value;}
    public bool RegionalSites {get=>Profile.RegionalSites;init=>Profile.RegionalSites=value;}
    public bool CliffWeathering {get=>Profile.CliffWeathering;init=>Profile.CliffWeathering=value;}
    public bool WaterfallValleys {get=>Profile.WaterfallValleys;init=>Profile.WaterfallValleys=value;}
    public bool CoastalSpires {get=>Profile.CoastalSpires;init=>Profile.CoastalSpires=value;}
    public const int FlatGround=15;
    public static bool Inside(Cell p)=>p.X is >=-Limit and <Limit && p.Z is >=-Limit and <Limit && p.Y is >Bottom and <Ceiling;
    public static bool CastingProp(Tile b)=>b is SandMould or GearMould or PouredGear or MillCasting or Crucible or HotCrucible;
    public static bool Pool(Tile b)=>b is Water or Lava;
    public static bool Solid(Tile b)=>!CastingProp(b) && b is not (Air or Spot) && !Pool(b) && !Loose(b);
    public static bool Loose(Tile b)=>CosmicPlant(b) || b is JungleVine or MarshReed or LilyPad or CarrotTop or PotatoEye or RipeCarrots or RipePotatoes or Flint or Rock or Branch or Tuft or Flower or Sprout or GreenWheat or RipeWheat
        or Litter or BerryBush or RipeBush or Mushrooms or Cactus or Bellcap or GlowReed or StarQuartz or GlowingSeaCucumber || Forest.Seedling(b);
    public static bool Station(Tile b)=>b is JoinerBench or Stonecutter or Spot or Table or Oven or Forge or MatterForge or Anvil or SolderBench or HandStone or EtchingTank or TripHammer;
    public static bool Device(Tile b)=>b is RotaryQuern or >=Funnel and <=ProgramBlock;
    public static bool Detail(Tile b)=>b is >=Letterbox and <=Ward or AreaFlatten;
    public static bool Model(Tile b)=>BoundaryParts.Supports(b) || ColonyBlocks.Decor(b) || Detail(b) || Device(b) || CastingProp(b) || b==PrismTip || Loose(b) || Station(b) || IsShaft(b) || Wheel(b) || b is >=RainBarrel and <=StandingBucket or Chest or ComputerCase or Pedestal or SoulConverter or CustomBlock or BuildSite or DoubleBellows;
    public static bool CanPlace(Tile b)=>b is BurntLog or Limestone or ComputerCase or >=Tin and <=Nickel or Mud or BogTurf || Forest.Trunk(b) || Forest.Crown(b) || BoundaryParts.Supports(b) || ColonyBlocks.Decor(b) || b is JoinerBench or Stonecutter or Ward || Device(b) || Wheel(b) || b is TripHammer or Axle or BevelGear or VerticalShaft or SandMould or Crucible or DoubleBellows || b is >=GrottoStone and <=GlowRim or GlowFern or PrismCluster or PrismBase or PrismTip || CosmicStarter(b) || CosmicFood(b) || b>Air && b<Water || b is CustomBlock or Table or Chest or Flagstone or Tuft or Flower
        or CarrotTop or PotatoEye or BerryBush or Seeds or Cactus or Oven or Forge or MatterForge or Anvil or SolderBench or EtchingTank or HandStone or CopperRoof or Pedestal or SoulConverter or Lightvine or JungleVine or Bellcap or GlowReed or StarQuartz
        or >=DirtPath and <=StandingBucket || Forest.Seedling(b) || ModArt.Block(b);
    public static bool CreativeItem(Tile t)=>UpgradeItems.IsUpgrade(t) || CanPlace(t) || t is BreedingBook or BuilderHammer or Pick or Hatchet or IronPick or Shovel or Hoe or Spear or WateringCan or Clippers or DriveBelt or CoveredRun or FreightRail or ChestTrolley || Wildlife.Crystals.ContainsKey(t);
    public bool CrystalZone {get;}=crystal;
    public Wildlife Animals {get;}=new(crystal);
    // A placeholder stands where a missing mod's block was, so the world keeps it until the mod returns.
    public static bool WorldTile(Tile b)=>Items.IsMod(b)?ModArt.Block(b) || Items.Placeholder(b):b==Lava || Detail(b) || IsShaft(b) || CastingProp(b) || b==BuildSite || b<Floor || b==ClayBank || b is not (Seeds or GlowingSeaCucumber) && (CanPlace(b) || Loose(b));
    public static float PropHeight(Tile b)=>b switch{
        MarshReed=>1f,LilyPad=>.13f,Litter=>.1f,
        StarPip or StarCutting or StarEye or StarTop or StarSpores=>.32f,
        StarAppleBush or StarBerryBush or BareStarAppleBush or BareStarBerryBush or StarCluster=>1f,StarPotatoes or StarCarrots or Starcap=>.84f,
        CrystalApple or CrystalBerries or CrystalCarrot or CosmicMushroom=>.86f,CrystalPotato=>.5f,
        Crucible or HotCrucible=>.52f,SandMould or GearMould or PouredGear or MillCasting=>.21f,
        Lightvine or JungleVine or PrismCluster or PrismTip=>1f,GlowFern=>.63f,CarrotTop or PotatoEye or Sprout=>.3f,RipeCarrots or RipePotatoes=>.7f,Tuft or Flower or Mushrooms or Sapling or BirchSapling or >=CedarSapling and <=StarSapling=>.65f,
        GreenWheat or BerryBush or RipeBush=>.8f,GlowingSeaCucumber=>27f/32,RipeWheat or Cactus or GlowReed or Bellcap or StarQuartz=>1f,_=>.31f
    };
    public sealed class ChunkData(int y0)
    {
        // Most new IDs are inventory items. Keep generated terrain byte-sized
        // until the first actual high-ID block is put in this region.
        readonly byte[] low=new byte[16*16*16];
        byte[]? high;
        // Only generated trees crossing a region boundary need an extra draw owner.
        Dictionary<int,(int X,int Y,int Z)>? owners;
        Dictionary<int,BlockDesign>? timber;
        internal void AddTimber(int index,BlockDesign shape)=>(timber??=[])[index]=shape;
        internal BlockDesign? Timber(Cell p)=>timber?.GetValueOrDefault(Index(p.X,p.Y,p.Z));
        HashSet<Cell>? overhang;
        public IReadOnlySet<Cell>? Overhang=>overhang;
        internal void Extend(Cell at)=>(overhang??=[]).Add(at);
        internal void AssignTree(int index,(int X,int Y,int Z) root)=>(owners??=[])[index]=root;
        public (int X,int Y,int Z)? TreeOwner(Cell c)=>owners!=null && owners.TryGetValue(Index(c.X,c.Y,c.Z),out var region)?region:null;
        public Tile this[int i]=>high==null?(Tile)low[i]:(Tile)(low[i]|high[i]<<8);
        public Tile[] Snapshot(){
            var cells=new Tile[low.Length];
            for(int i=0;i<cells.Length;i++)cells[i]=this[i];
            return cells;
        }
        public int Top=y0-1;
        // A conservative hint for the renderer. Removing the last snow block
        // can leave this true until eviction, but can never hide a new drift.
        public bool MayHaveSnow{get;private set;}
        public static int Index(int x,int y,int z)=>((y&15)<<8)|((z&15)<<4)|(x&15);
        public void Put(int x,int y,int z,Tile t){
            if(y<y0 || y>=y0+16)return;
            if(t==Snow)MayHaveSnow=true;
            int i=Index(x,y,z);
            // Stripping a vine records bare bark without moving the trunk to a new mesh.
            if(t!=JungleTrunk || this[i]!=JungleTrunk)owners?.Remove(i);
            timber?.Remove(i);
            low[i]=(byte)((int)t&255);
            if(high!=null || (int)t>255)(high??=new byte[low.Length])[i]=(byte)((int)t>>8);
            if(y>Top && t!=Air)Top=y;
        }
    }
    readonly Dictionary<(int X,int Y,int Z),ChunkData> terrain=[];
    readonly Dictionary<(int X,int Y,int Z),Dictionary<Cell,Tile>> changes=[];
    // Sparse lids allow the surface map and plant lighting to skip empty sky,
    // even when a player builds thousands of blocks above a field.
    readonly Dictionary<(int X,int Z),SortedSet<int>> raised=[];
    public IEnumerable<KeyValuePair<Cell,Tile>> Edits=>changes.Values.SelectMany(d=>d);
    // The edits in one square column of whole chunks, x0 and z0 on chunk lines, for a region file.
    public IEnumerable<KeyValuePair<Cell,Tile>> EditsIn(int x0,int z0,int size)=>changes.Where(p=>
        p.Key.X>=x0>>4 && p.Key.X<(x0+size)>>4 && p.Key.Z>=z0>>4 && p.Key.Z<(z0+size)>>4).SelectMany(p=>p.Value);
    public event Action<Cell>? Changed;
    public event Action<Vector3,Tile>? Collected;
    public event Action<Cell,Tile,ToolStats>? ToolAssembled;
    internal void FinishedTool(Cell station,Tile item,ToolStats? tool){
        if(tool is {} stats)ToolAssembled?.Invoke(station,item,stats);
    }
    // Berries or fibre a player's own right-click gathers land on the ground as their spinning drop, to pick up: where they
    // came from, else at the player's feet. Anything else collected, and with nowhere open, goes straight to the bag.
    internal void Collect(ExplorerState player,Vector3 at,Tile item,int count=1){
        if(player.HandToGround && !player.Creative && player.ProduceCell(this,Cell.At(at)) is Cell ground){
            Leave(new GroundDrop(ground,new(item),count).Toss(at+Vector3.UnitY*.28f));
            return;
        }
        player.Give(item,count);
        Collected?.Invoke(at,item);
    }
    public bool EmptySky(int x,int y,int z)=>y>=3 && (y>=11 || y>=SurfaceCap(x<<4,z<<4)>>4) && !changes.ContainsKey((x,y,z));
    public int CachedRegions=>terrain.Count;
    public void Trim(int cx,int cz,int keep,int cy=0,int? vertical=null)=>
        TrimAround((cx,cy,cz),null,keep,vertical??keep);
    // Keep each traveller's neighbourhood independently, including their
    // surface columns for sky and weather queries at depth.
    internal void TrimAround(Region first,Region? second,int keep,int vertical){
        bool Near(int x,int z,Region c)=>Math.Abs(x-c.X)<=keep && Math.Abs(z-c.Z)<=keep;
        bool Keep(int x,int z)=>Near(x,z,first) || second is {} b && Near(x,z,b);
        bool Spring(int x,int z,Region c)=>Math.Abs(x-(c.X>>2))<=1+(keep>>2) && Math.Abs(z-(c.Z>>2))<=1+(keep>>2);
        bool Volume(Region k,Region c)=>Near(k.X,k.Z,c) && (k.Y is >=0 and <=2 || Math.Abs(k.Y-c.Y)<=vertical);
        foreach(var k in shoreSprings.Keys)
            if(!Spring(k.X,k.Z,first) && !(second is {} b && Spring(k.X,k.Z,b)))shoreSprings.Remove(k);
        bool Nearby((int X,int Z) d,Region c)=>Math.Abs(d.X-(c.X>>5))<=1+(keep>>5) &&
            Math.Abs(d.Z-(c.Z>>5))<=1+(keep>>5);
        foreach(var d in districts.Keys)
            if(!Nearby(d,first) && !(second is {} b && Nearby(d,b)))districts.Remove(d);
        foreach(var k in landforms.Keys)
            if(!Keep(k.X,k.Z))landforms.Remove(k);
        foreach(var c in weatherStops.Keys)
            if(!Keep(c.X>>4,c.Z>>4))weatherStops.Remove(c);
        foreach(var c in climate.Keys)
            if(!Keep(c.X>>4,c.Z>>4))climate.Remove(c);
        foreach(var k in terrain.Keys)
            if(!Volume(k,first) && !(second is {} other && Volume(k,other)))terrain.Remove(k);
    }
    public ChunkData Get(int cx,int cy,int cz){
        var key=(cx,cy,cz);
        if(terrain.TryGetValue(key,out var data))return data;
        var site=SitePlan(cx,cy,cz);
        data=Generate(cx*16,cy*16,cz*16,site);
        site?.Apply(data,key);
        if(changes.TryGetValue(key,out var edits))
            foreach(var (p,value) in edits)data.Put(p.X,p.Y,p.Z,value);
        terrain.Add(key,data);
        return data;
    }
    public Tile Block(int x,int y,int z){
        if(wheelCells.Count!=0 && wheelCells.TryGetValue(new(x,y,z),out var hub))return RawBlock(hub.X,hub.Y,hub.Z);
        return RawBlock(x,y,z);
    }
    Tile RawBlock(int x,int y,int z){
        if(!Inside(new(x,y,z)))return Floor;
        if(y>=48 && EmptySky(x>>4,y>>4,z>>4))return Air;
        return Get(x>>4,y>>4,z>>4)[ChunkData.Index(x,y,z)];
    }
    public Tile Block(Cell p)=>Block(p.X,p.Y,p.Z);
    public const float WaterSurface=.92f;
    // Bound reads in a player-built shaft. The HUD reports 32+ for deeper water.
    public float Submersion(Vector3 eye){
        var c=Cell.At(eye);
        if(Block(c)!=Water)return 0;
        int top=c.Y;
        while(top-c.Y<=32 && Block(c.X,top+1,c.Z)==Water)top++;
        return Math.Clamp((top-c.Y)+WaterSurface-(eye.Y-c.Y),0,32);
    }
    public const int ChestSlots=12,ChestRange=8;
    readonly Dictionary<Cell,ChestStock> chests=[];
    readonly Dictionary<Cell,string> labels=[];
    public string? ChestName(Cell at)=>labels.GetValueOrDefault(at);
    public static bool ValidLabel(string? name)=>name==null || name.Length is >0 and <=24 &&
        name.Trim()==name && !name.Any(char.IsControl);
    public bool NameChest(Cell at,string? name){
        if(!chests.ContainsKey(at) || !ValidLabel(name))return false;
        if(name==null)labels.Remove(at);else labels[at]=name;
        return true;
    }
    public Dictionary<Tile,int>? Contents(Cell at){
        if(!chests.TryGetValue(at,out var bin))return DiscoverSupplies(at);
        return ConstructionAt(at)?null:bin;
    }
    internal bool NearStorage(Vector3 eye,Cell at)=>
        Vector3.DistanceSquared(at.Centre,eye)<=ChestRange*ChestRange && Contents(at)!=null;
    public IEnumerable<Cell> Nearby(Vector3 eye)=>chests.Keys
        .Where(c=>Vector3.DistanceSquared(c.Centre,eye)<=ChestRange*ChestRange && !ConstructionAt(c))
        .OrderBy(c=>Vector3.DistanceSquared(c.Centre,eye)).ThenBy(c=>c.X).ThenBy(c=>c.Y).ThenBy(c=>c.Z);
    readonly Dictionary<Cell,Tile> worn=[];
    public Tile Original(Cell p){
        if(worn.TryGetValue(p,out var original))return original;
        var t=RawBlock(p.X,p.Y,p.Z);
        return t==Water && BedPlant(p) is not Air and var plant?plant:t;
    }
    public void Set(Cell p,Tile value,Tile original=Air,bool shaftX=false){
        if(shaftX && value is not (Axle or RotaryQuern or BevelGear) && WheelRadius(value==BuildSite?SiteAt(p)?.Plan??Air:value)==0)
            throw new ArgumentException("Only a sized wheel or axle can run east-west");
        if(!Inside(p) || !WorldTile(value) || (original!=Air &&
            !(original==Stone && value is Cobble or Gravel) && !(original==Grass && value==Dirt)))
            throw new ArgumentOutOfRangeException(nameof(p));
        if(wheelCells.ContainsKey(p))throw new InvalidDataException("Waterwheel occupies this cell");
        if(BoundaryParts.Supports(value) && BoundaryAt(p)?.Kind!=value)throw new InvalidDataException("Missing building part");
        if(value==BuildSite && !sites.ContainsKey(p))throw new ArgumentException("Missing building plan");
        if(value==CustomBlock && !designs.ContainsKey(p))throw new ArgumentException("Missing block design");
        if(PedestalOccupied(p) && value!=Block(p))throw new InvalidOperationException("Take the crystal first");
        if(TransportBusy(p) && Block(p)!=value)throw new InvalidOperationException("Empty or disconnect transport first");
        if(value!=Chest && ChestRack(p)!=Air)throw new InvalidOperationException("Remove the capacity rack first");
        if(value!=ComputerCase && ComputerAt(p)?.Cards.Any(c=>c!=null)==true)
            throw new InvalidOperationException("Remove computer components first");
        if(StorageBlock(value))chests.TryAdd(p,new ChestStock());
        else{
            if(chests.GetValueOrDefault(p)?.Count>0)throw new InvalidOperationException("Empty the chest first");
            chests.Remove(p);labels.Remove(p);
        }
        if(shaftX && InBelt(p))throw new InvalidOperationException("Remove the belt before turning the axle");
        ReserveWheel(p,value==BuildSite?sites[p].Plan:value,shaftX);
        if(!BoundaryParts.Supports(value) && yard.TryGetValue(p,out var assembly))RemoveBoundary(assembly,p);
        if(value==ComputerCase)computers.TryAdd(p,new(null,new FittedPart?[Sockets.Count]));
        else computers.Remove(p);
        if(shaftX?eastWestShafts.Add(p):eastWestShafts.Remove(p))links.Clear();
        if(ColonyBlocks.Decor(value))designs[p]=ColonyBlocks.Shape(value);
        else if(value!=CustomBlock && !BoundaryParts.Supports(value))designs.Remove(p);
        if(value!=BuildSite)sites.Remove(p);
        if(value!=Forge)fire.Remove(p);
        IndexDrive(p,value);
        IndexDevice(p,value);
        if(value!=SoulConverter)Animals.DisableDrain(p);
        if(value==Ward)wards.TryAdd(p,new(p));
        else if(value==AreaFlatten)wards.TryAdd(p,new(p){Radius=16,Up=16,Down=16,Square=true,Flatten=true});
        else wards.Remove(p);
        if(Wheel(value))mills.TryAdd(p,new());
        else mills.Remove(p);
        if(value==DoubleBellows)blowers.Add(p);
        else blowers.Remove(p);
        if(orders.ContainsKey(p) && Block(p)!=value)orders.Remove(p);
        CancelGrowth(p);
        if(value!=Anvil)RemoveWork(p);
        if(original==Air)worn.Remove(p);
        else worn[p]=original;
        if(!changes.TryGetValue(p.Region,out var overrides))changes[p.Region]=overrides=[];
        overrides[p]=value;
        TrackReceiver(p,value);
        weatherStops.Remove((p.X,p.Z));
        if(p.Y>=48 && p.Y>=SurfaceCap(p.X,p.Z)){
            var column=(p.X,p.Z);
            if(Solid(value) || Pool(value)){
                if(!raised.TryGetValue(column,out var heights))raised[column]=heights=[];
                heights.Add(p.Y);
            }else if(raised.TryGetValue(column,out var heights)){
                heights.Remove(p.Y);if(heights.Count==0)raised.Remove(column);
            }
        }
        if(terrain.TryGetValue(p.Region,out var data)){
            data.Put(p.X,p.Y,p.Z,value);
            // Bank plants and their support share the lowland chunk. An edited
            // support suppresses the wild plant both now and on regeneration.
            if(Wetlands && p.Y is >=RiverProfile.Sea and <=RiverProfile.Sea+3 &&
                data[ChunkData.Index(p.X,p.Y+1,p.Z)] is LilyPad or MarshReed)
                data.Put(p.X,p.Y+1,p.Z,Air);
        }
        if(JungleGrowth && p.Y>RiverProfile.Sea && p.Y<(RegionalTerrain && Relief?96:RiverProfile.Snow)){
            var above=p+new Cell(0,1,0);
            if(terrain.TryGetValue(above.Region,out var cover) &&
                cover[ChunkData.Index(above.X,above.Y,above.Z)]==Litter && !Touched(above)){
                cover.Put(above.X,above.Y,above.Z,Air);
                Changed?.Invoke(above);
            }
        }
        if(value==Air && HasDrops)SettleAbove(p);
        Changed?.Invoke(p);
        if(!BoundaryParts.Supports(value))RefreshNeighbours(p);
    }
    public int Top(int x,int z){
        if(raised.TryGetValue((x,z),out var heights))return heights.Max;
        for(int cy=(SurfaceCap(x,z)>>4)-1;cy>=Bottom>>4;cy--){
            // Skip the open throat above the first landing, but
            // never skip a bridge or platform placed in the well.
            if(CrystalZone && cy<0 && cy>(LandingPool>>4) && WellDistance(x,z)<8 &&
                !changes.ContainsKey((x>>4,cy,z>>4)))continue;
            var data=Get(x>>4,cy,z>>4);
            for(int y=data.Top;y>=cy*16;y--){
                var b=data[ChunkData.Index(x,y,z)];
                if(Solid(b) || Pool(b))return y;
            }
        }
        return Bottom;
    }
    public Vector3 Start(){
        if(Flat)return new(.5f,FlatGround+1,.5f);
        // Look east over the floodplain. Leave clearance for arms and the camera.
        for(int z=0;z<120;z++){
            var r=Profile.Section(z);
            int x=(int)(r.Centre-r.Width)-9,y=Profile.Surface(x,z);
            if(y<=RiverProfile.Sea || Block(x,y,z)!=Grass)continue;
            bool open=true;
            for(int i=-1;i<6;i++)for(int j=-1;j<=1;j++)
                if(Solid(Block(x+i,y+1,z+j)) || Solid(Block(x+i,y+2,z+j)))open=false;
            if(open)return new(x+.5f,y+1,z+.5f);
        }
        return new(.5f,Top(0,0)+1,.5f);
    }
    Tile Deep(int x,int y,int z,int depth){
        if(depth>4 && Profile.Cave(x,y,z))return Air;
        double ore=Profile.Hash(x,y,z,11)/Math.Min(1,depth/40d+.4);
        if(ore<.02)return Coal;
        if(ore<.032)return Iron;
        if(ore<.043 && depth>=6)return Copper;
        // Use only the former stone band. Existing metal and gem rolls stay put.
        if(ore>=.043 && ore<.066){
            if(ore<.051 && depth>=5)return Tin;
            if(ore>=.051 && ore<.058 && depth>=8)return Zinc;
            if(ore>=.058 && ore<.062 && depth>=10)return Silver;
            if(ore>=.062 && depth>=16)return Nickel;
        }
        if(ore<.070 && ore>=.066 && depth>=14)return Gold;
        if(ore<.0725 && ore>=.070 && depth>=20)return Diamond;
        return Profile.Hash(x,y,z,17)<.01?Gravel:Stone;
    }

    ChunkData Generate(int x0,int y0,int z0,LandmarkPlan? sitePlan){
        var data=new ChunkData(y0);
        if(Flat){
            for(int y=y0;y<=FlatGround && y<y0+16;y++)
                for(int z=z0;z<z0+16;z++)for(int x=x0;x<x0+16;x++)
                    data.Put(x,y,z,y==FlatGround?Grass:y>FlatGround-4?Dirt:Stone);
            return data;
        }
        if(y0>=48 && (y0>=176 || y0>=SurfaceCap(x0,z0)))return data;
        if(y0<0){
            for(int z=z0;z<z0+16;z++)for(int x=x0;x<x0+16;x++){
                int surface=NaturalHeight(x,z);
                for(int y=y0;y<y0+16;y++){
                    var t=Deep(x,y,z,surface-y);
                    if(t==Air && CrystalZone && Profile.Hash(x,y,z,5173)<.18 &&
                        !Profile.Cave(x,y-1,z) && Profile.Cave(x,y+1,z))t=StarQuartz;
                    if(t!=Air)data.Put(x,y,z,t);
                }
            }
            if(y0+15>=BottomOfGrove-1 && y0<=GroveRoof+1)CarveGroves(data,x0,y0,z0);
            if(CrystalZone){
                OceanWell(data,x0,y0,z0);
                CarveDescent(data,x0,y0,z0);
            }
            return data;
        }
        bool Own(int x,int z)=>x>=x0 && x<x0+16 && z>=z0 && z<z0+16;
        // Include trees rooted on the neighbouring edges. Recreating one
        // column never grows back blocks that were removed on the other side.
        var terrainMap=Relief?MapAt(x0,z0):null;
        bool stands=RegionalTerrain && VariedForest && ForestEdges && !CrystalZone;
        bool scatter=JungleGrowth && VariedForest && ForestEdges && !CrystalZone && y0<=(RegionalTerrain && Relief?96:RiverProfile.Snow);
        Span<byte> grass=scatter?stackalloc byte[256]:default;
        grass.Clear();
        // Record the same two-block border as the tree pass, including across chunk seams.
        Span<GroundSite> sites=stackalloc GroundSite[20*20];
        var trees=new List<(int X,int Z,int Top,int Height,bool Birch,Tile Trunk)>();
        for(int z=z0-2;z<z0+18;z++)
        for(int x=x0-2;x<x0+18;x++){
            var rock=terrainMap?.At(x,z)??default;
            int top=terrainMap==null?Profile.Surface(x,z):rock.Top;
            if(CrystalZone)top=OceanBed(x,z,top);
            double hot=Profile.Heat(x,z),r=Profile.Hash(x,0,z,23);
            var biome=Profile.SurfaceBiome(x,z,top,hot,out double moisture);
            bool dry=biome.Kind==TerrainKind.Desert;
            Tile skin=top<=RiverProfile.Sea || dry?Sand:biome.Kind==TerrainKind.Snow?Snow:Grass;
            bool varied=VariedForest && !CrystalZone;
            bool blend=varied && ForestEdges && skin==Grass && r<.28;
            var stand=blend?Forest.Fringe(Profile,x,z,hot,moisture):default;
            bool tree=skin==Grass && r<Math.Max(top>=RiverProfile.Snow-8?.03:.012,.012+stand.ExtraTrees);
            // The same irregular stand controls the grass face, stem and clearing.
            bool edge=stands && Profile.DistrictAt(x,z) && blend;
            if(edge){
                double sparse=stand.Kind==TerrainKind.Meadow?.006:.011;
                tree=r<sparse+stand.ExtraTrees;
            }else if(stands && tree && biome.Kind==TerrainKind.Meadow)tree=r<.008;
            if(varied && top>RiverProfile.Sea && (dry && r<.0025 || skin==Snow && r<.009))tree=true;
            if(rock.Bare){skin=Stone;tree=false;}
            if(Relief && top>85+11*Profile.GroveNoise(x/97d,z/97d,6259))tree=false;
            var cap=terrainMap?.Shelf(x,z)??default;
            if(cap.Turf>0){
                if(cap.Pillar || cap.Foot>0 || cap.Roof-top<10)tree=false;
                else if(skin==Grass && r<.04)tree=true;
                bool crown=Profile.Hash(x,cap.Turf,z,6260)<.034;
                if(stands && crown)crown=Forest.Spaced(Profile,x,z,6260,cap.Turf);
                if(crown)trees.Add((x,z,cap.Turf,5,hot<-.1,hot<-.1?BirchTrunk:OakTrunk));
                if(Own(x,z)){
                    int start=cap.Pillar?top+1:Math.Max(top+1,cap.Roof);
                    for(int y=start;y<cap.Turf;y++)data.Put(x,y,z,y==cap.Turf-1?Dirt:Stone);
                    data.Put(x,cap.Turf,z,crown?Dirt:Grass);
                    if(!crown && r<.18)data.Put(x,cap.Turf+1,z,Tuft);
                    for(int y=top+1;y<=top+cap.Foot && y<start;y++)data.Put(x,y,z,Stone);
                    if(!tree && !cap.Pillar)for(int n=1;n<=cap.Vines && cap.Roof-n>top+cap.Foot+2;n++)
                        data.Put(x,cap.Roof-n,z,Lightvine);
                }
            }
            bool grove=rock.Verge && (rock.SpanBase>0?rock.SpanBase:rock.Roof)-rock.Bed>11 && Profile.GroveNoise(x/23d,z/23d,6418)>.08;
            bool sapling=grove && varied && Profile.Hash(x,0,z,6417)<.024 && Forest.Spaced(Profile,x,z,6417,0);
            if(sapling)trees.Add((x,z,rock.Bed,4,hot<-.1,hot<-.1?BirchTrunk:OakTrunk));
            int naturalTop=top;
            Tile marshPlant=Air;
            if(rock.WaterY==0 && Wetlands && varied && ForestEdges && cap.Turf==0 && skin is Grass or Sand && !dry)
                marshPlant=Marsh(x,z,moisture,hot,ref top,ref skin,ref tree);
            if(stands && tree){
                bool bankTree=skin is Mud or BogTurf;
                if(Relief && !bankTree){
                    // Wide, irregular clearings and a treeline below the local snowline.
                    double cover=Profile.GroveNoise(x/112d,z/112d,5489);
                    int limit=Profile.SnowLine(x,z,hot)-6+(int)(cover*6);
                    if(top>=limit || cover<-.58 && r>.002)tree=false;
                }
                if(tree)tree=Forest.Spaced(Profile,x,z,bankTree?5472:23,0);
            }
            bool burnt=biome.Kind==TerrainKind.Volcanic;
            if(burnt){
                // Barren rim, broken woodland on the cooler outer slopes.
                tree=top<RiverProfile.Sea+40 && rock.Lava==0 && Profile.Hash(x,0,z,6267)<.014 &&
                    Profile.GroveNoise(x/48d,z/48d,6268)>-.24 && Forest.Isolated(Profile,x,z,6267);
            }else if(tree && Profile.Fields && (dry || skin is Mud or BogTurf))
                tree=Forest.Isolated(Profile,x,z,skin is Mud or BogTurf?5472:23);
            if(tree && sitePlan!=null && sitePlan.OpenSky(x,z))tree=false;
            int site=(z-z0+2)*20+x-x0+2;
            sites[site]=new(top,tree,rock.Bare,cap.Roof>0 && !cap.Pillar);
            if(tree){
                int height=4+(int)(Profile.Hash(x,0,z,31)*2);
                var trunk=burnt?BurntLog:skin is Mud or BogTurf?DeadTrunk:
                    stands?Forest.StandTree(Profile,x,z,edge?stand.Kind:biome.Kind,hot,edge?stand.Tropical:null):
                    varied?Forest.Species(Profile,x,z,blend?stand.Kind:biome.Kind,hot,blend?stand.Tropical:null):Air;
                trees.Add((x,z,top,height,hot<-.1,trunk));
                if(trunk is not (DeadTrunk or BurntLog))sites[site]=sites[site] with{
                    CrownY=top+Forest.Height(trunk,height),Narrow=trunk is AspenTrunk or BirchTrunk};
            }
            if(!Own(x,z))continue;
            int weatherFloor=terrainMap!=null && !CrystalZone && Profile.WeatherCliffs &&
                !rock.Volcanic && rock.WaterY==0 && rock.CoveRoof==0 && top>=RiverProfile.Snow+6 &&
                y0+15>=RiverProfile.Snow && y0<=top-5?terrainMap.ExposureFloor(x,z):int.MaxValue;
            // The sheltered sill can hold soil a little above the exposed
            // snowline. Keep the colder and more exposed patches as rock.
            bool spanTurf=rock.SpanBase>0 && rock.Roof-rock.SpanTop>5 &&
                rock.SpanTop<Profile.SnowLine(x,z,hot)+6 && Profile.GroveNoise(x/13d,z/13d,6422)>-.35;
            for(int y=y0;y<top && y<y0+16;y++){
                if(rock.SpanBase>0 && y>=rock.SpanBase && y<=rock.SpanTop){
                    data.Put(x,y,z,spanTurf && y==rock.SpanTop?Grass:spanTurf && y==rock.SpanTop-1?Dirt:Stone);
                    continue;
                }
                if(rock.CoveRoof>0 && y>=RiverProfile.Sea-3 && y<=rock.CoveRoof+1){
                    if(y<=RiverProfile.Sea-2 || y>=rock.CoveRoof)data.Put(x,y,z,Stone);
                    else if(y<=RiverProfile.Sea)data.Put(x,y,z,Water);
                    continue;
                }
                if(rock.Roof>0 && y>=rock.Bed-2 && y<=rock.Roof+2){
                    // Preserve a solid walking floor and lining even where a
                    // deep cave would otherwise cut through the passage.
                    if(y<=rock.Bed)data.Put(x,y,z,rock.WaterY>0 || rock.CoveRoof>0?Stone:y==rock.Bed && !sapling?Grass:Dirt);
                    else if(y>=rock.Roof)data.Put(x,y,z,Stone);
                    else if(spanTurf && y==rock.SpanTop+1 && r<.13)data.Put(x,y,z,Tuft);
                    else if(y==rock.Bed+1 && grove && !sapling && r<.19)data.Put(x,y,z,Tuft);
                    continue;
                }
                if(y>=weatherFloor && y<=top-5 && (rock.Roof==0 || y>rock.Roof+4) &&
                    terrainMap!.Recess(Profile,x,y,z))continue;
                var layer=top-y<=3?(rock.Bare?Stone:dry?Sand:Dirt):Deep(x,y,z,naturalTop-y);
                if(Profile.Fields && !burnt && layer==Stone && y>=RiverProfile.Snow && top-y<=7 &&
                   Profile.LimestoneBed(x,y,z))layer=Limestone;
                data.Put(x,y,z,layer);
            }
            if(Profile.Fields && !burnt && skin==Stone && top>=RiverProfile.Snow && Profile.LimestoneBed(x,top,z))
                skin=Limestone;
            bool bank=!dry && skin==Sand && top==RiverProfile.Sea;
            if(bank && Profile.Hash(x,top,z,3434)<.28)skin=ClayBank;
            data.Put(x,top,z,tree && skin==Grass?Dirt:skin);
            if(rock.WaterY>0){
                int bottom=rock.Roof>0?rock.Bed:top;
                for(int y=Math.Max(bottom+1,y0);y<=rock.WaterY && y<y0+16;y++)data.Put(x,y,z,Water);
                if(rock.Roof==0)continue;
            }
            if(rock.Bare){
                for(int y=top+1;y<=rock.Lava;y++)data.Put(x,y,z,Lava);
                double gravel=Profile.Hash(x,0,z,117);
                if(!tree && top>rock.Lava && gravel<.072)data.Put(x,top+1,z,gravel<.048?Rock:Flint);
                continue;
            }
            if(cap.Pillar)continue;
            for(int y=top+cap.Foot+1;y<=RiverProfile.Sea && (cap.Turf==0 || y<cap.Roof);y++)data.Put(x,y,z,Water);
            if(skin is Mud or BogTurf){
                int support=Math.Max(top,RiverProfile.Sea);
                if(marshPlant!=Air && !Touched(new(x,support,z)))data.Put(x,support+1,z,marshPlant);
                continue;
            }
            if(tree || top<RiverProfile.Sea || cap.Foot>0 || cap.Turf>0 && cap.Roof<=top+1)continue;
            var loose=Profile.Hash(x,0,z,117);
            var prop=loose<.048?Rock:loose>.957?Branch:skin==Grass && r<.115?(r<.033?Flower:Tuft):Air;
            // Thin loose finds after choosing vegetation so an omitted rock never rerolls as flint.
            if(prop==Air && top>RiverProfile.Sea && top+1<Ceiling){
                double wild=Profile.Hash(x,top,z,7817);
                if(skin==Grass){
                    if(wild<.032 && top<=RiverProfile.Sea+3)prop=RipeWheat;
                    else if(wild is >=.032 and <.045)prop=RipeBush;
                    else if(wild is >=.045 and <.054)prop=Mushrooms;
                }else if(dry && wild<.027 && (!Profile.DistrictAt(x,z) ||
                        hot>.32 && moisture<-.18))prop=Cactus;
                if(CrystalZone && prop==Air){
                    double field=Profile.Glow(x,z);
                    if(field>-.12 && wild<.33 && top<=RiverProfile.Sea+2)prop=GlowReed;
                    else if(field>.1 && wild<.28)prop=Bellcap;
                    else if(field<-.2 && wild<.19)prop=StarQuartz;
                }
                if(prop==Air && loose<.072)prop=Flint;
                // Keep the existing rolls for crops, flint and Basin plants. Extra
                // woodland candidates can only use unclaimed grass after those rolls.
                if(skin==Grass && wild>=.045 && wild<(RegionalTerrain?.150:.105) && (prop==Mushrooms || prop==Air) &&
                    (uint)(top+1-y0)<16 && !Touched(new(x,top,z)))
                    sites[site]=sites[site] with{MushroomRoll=(float)(wild-.045)};
                if(prop!=Air && changes.TryGetValue((x>>4,top>>4,z>>4),out var prior) && prior.TryGetValue(new(x,top,z),out var baseTile) && !Soil(baseTile))
                    prop=Air;
            }
            if(prop==Air && r<.115+stand.Understory && stand.Understory>0 && !Touched(new(x,top,z)))prop=Tuft;
            if(prop!=Air)data.Put(x,top+1,z,prop);
            if(scatter && skin==Grass && prop==Air && (uint)(top+1-y0)<16)
                grass[(z-z0)*16+x-x0]=(byte)top;
            if(prop==Cactus){
                int height=1+(int)(Profile.Hash(x,top,z,9683)*3);
                // Check the whole column even when its tip is in another chunk.
                for(int dy=2;dy<=height && top+dy<Ceiling;dy++){
                    if(Touched(new(x,top+dy-1,z)) || Touched(new(x,top+dy,z)))break;
                    data.Put(x,top+dy,z,Cactus);
                }
            }
        }
        ThinGroundItems(data,x0,y0,z0,sites);
        foreach(var (x,z,top,h,birch,trunk) in trees){
            if(trunk!=Air){
                Forest.Grow(data,Profile,new(x0,y0,z0),new(x,top,z),trunk,h,ForestEdges);
                continue;
            }
            if(Own(x,z))for(int y=1;y<=h;y++)data.Put(x,top+y,z,birch?Birch:Log);
            for(int y=-2;y<=1;y++)for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++){
                int a=x+dx,b=z+dz,t=top+h+y;
                if(t<y0 || t>=y0+16 || !Own(a,b) || dx*dx+dz*dz>(y>=0?2:6))continue;
                if(data[ChunkData.Index(a,t,b)]==Air)data.Put(a,t,b,birch?Aspen:Leaves);
            }
        }
        // Use the same two-cell halo as the crown. Give existing wild plants and
        // hanging vines first choice of the space directly above the soil.
        if(scatter){
            foreach(var (x,z,_,_,_,trunk) in trees){
                if(trunk!=JungleTrunk)continue;
                for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++){
                    int a=x+dx,b=z+dz,r2=dx*dx+dz*dz;
                    if(r2 is 0 or >5 || !Own(a,b) || Profile.Hash(a,0,b,5483)>.58-.064*r2)continue;
                    int ground=grass[(b-z0)*16+a-x0];
                    if(ground==0 || Touched(new(a,ground,b)) || data[ChunkData.Index(a,ground+1,b)]!=Air)continue;
                    data.Put(a,ground+1,b,Litter);
                }
            }
        }
        if(CrystalZone)OceanWell(data,x0,y0,z0);
        return data;
    }
}
