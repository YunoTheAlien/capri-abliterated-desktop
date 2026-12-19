using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

// The keys are pigments from the model, before any face lighting. A swatch
// can sit anywhere between dark (-100), neutral (0) and bright (+100).
// Only listed materials take dye. Adjacent feather tips, fur flecks and
// secondary accents follow the same palette choice as the whole animal.
internal static class CoatColours
{
    internal readonly record struct Ramp(uint Dark,uint Neutral,uint Bright){
        internal uint At(int tone){
            uint end=tone<0?Dark:Bright;
            int step=Math.Abs(tone);
            uint neutral=Neutral;
            uint Channel(int n)=>(((neutral>>n)&255)*(uint)(100-step)+((end>>n)&255)*(uint)step+50)/100;
            return Channel(16)<<16|Channel(8)<<8|Channel(0);
        }
    }
    readonly record struct Options(uint Warm,uint Cool,uint Muted,uint Pearl){
        public uint For(CoatPalette shade,uint original)=>shade switch{
            CoatPalette.Warm=>Warm,CoatPalette.Cool=>Cool,CoatPalette.Muted=>Muted,
            CoatPalette.Pearl=>Pearl,_=>original
        };
    }
    static readonly Dictionary<(Species,bool,uint),Options> colours=[];
    // Key by actual pigment values so all identical patches share the conversion.
    static readonly Dictionary<(uint,uint),uint> blends=[];
    internal static bool Variable(Species kind,bool basin,uint pigment)=>colours.ContainsKey((kind,basin,pigment));
    internal static uint Dye(Species kind,bool basin,uint pigment,CoatPair palette){
        if(palette==default || !colours.TryGetValue((kind,basin,pigment),out var choices))return pigment;
        uint a=choices.For(palette.First,pigment);
        if(palette.First==palette.Second)return a;
        uint b=choices.For(palette.Second,pigment);
        if(blends.TryGetValue((a,b),out uint cached))return cached;
        // Average matching pigments in linear light, before face shading and markings.
        uint Channel(int shift){
            double x=((a>>shift)&255)/255d,y=((b>>shift)&255)/255d;
            double linear=(Linear(x)+Linear(y))*.5;
            double value=linear<=.0031308?12.92*linear:1.055*Math.Pow(linear,1/2.4)-.055;
            return (uint)Math.Round(255*value);
        }
        static double Linear(double c)=>c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
        return blends[(a,b)]=Channel(16)<<16|Channel(8)<<8|Channel(0);
    }

    static CoatColours(){
        bool basin=false;
        void Set(Species[] kinds,Ramp warm,Ramp cool,Ramp muted,params (uint pigment,int tone)[] swatches){
            Ramp pearl=basin?new(0x4B4479,0xABAAE6,0xE6FCFF):new(0x665770,0xCDC3D3,0xFFF8E2);
            foreach(var kind in kinds)foreach(var (pigment,tone) in swatches)
                colours.Add((kind,basin,pigment),new(warm.At(tone),cool.At(tone),muted.At(tone),pearl.At(tone)));
        }
        Ramp honey=new(0x87411C,0xD68738,0xFFCC71),silver=new(0x38404C,0x697680,0xACB6BA),
            sable=new(0x502B24,0x86513A,0xC88958),ash=new(0x484042,0x827773,0xBBADA0),
            sand=new(0x8C5D37,0xC79B6B,0xF9D9A3),umber=new(0x473027,0x724936,0xAD7C54),
            rust=new(0x743224,0xB5552B,0xEB9652),moss=new(0x253C36,0x546F50,0xA5B477),
            slate=new(0x1F3246,0x3B657A,0x84ACBA),reed=new(0x443B32,0x756650,0xBCAC81);
        Set([Stag],honey,silver,sable,(0x67311F,-100),(0x74381F,-60),(0xAB5728,0),(0xD68A4C,65));
        Set([Goat],sand,slate,ash,(0x80634B,-75),(0xAE906C,-30),(0xE7D7B5,51),(0xFCEBC9,97));
        Set([Panda],rust,silver,sable,(0x753121,-75),(0xBB4824,0),(0xD8662A,40),(0xF58F38,90));
        Set([Lynx],honey,slate,reed,(0x91623D,-69),(0x92613F,-55),(0xBC8855,0),(0xE8B768,75));
        Set([Otter],sable,silver,ash,(0x503026,-95),(0x603B2E,-59),(0x784934,0),(0xA77A51,75));
        Set([Raccoon],sable,silver,ash,(0x403735,-82),(0x716760,0),(0xD3CABB,76));
        Set([Skunk],sable,silver,ash,(0x211D29,-82),(0x343044,0),(0xF5EDDA,76));
        Set([Badger],sable,silver,ash,(0x262330,-82),(0x40393D,0),(0xBFB7A7,76));
        Set([Beaver],sable,silver,ash,(0x5B301F,-82),(0x8D4B2D,0),(0xB87B46,76));
        Set([Moose],sable,silver,ash,(0x37272C,-82),(0x604133,0),(0xA88057,76));
        Set([Zebra],sand,slate,ash,(0xA8947F,-82),(0xE3D9BF,0),(0xEFE8D4,76));
        Set([Elephant],sand,slate,ash,(0x57586A,-82),(0x7F8089,0),(0xBCB5AD,76));
        Set([Toucan],rust,slate,reed,(0x171628,-82),(0x242135,0),(0xFB9A23,76));
        Set([Owl],sable,silver,ash,(0x493025,-82),(0x94603A,0),(0xC59B63,76));
        Set([Puffin],rust,slate,reed,(0x201C2F,-82),(0x302E41,0),(0xF98C2F,76));
        Set([BlueJay],rust,slate,reed,(0x243359,-82),(0x3970AC,0),(0x81C8EE,76));
        Set([Flamingo],rust,slate,reed,(0x9F4868,-82),(0xF08489,0),(0xF6A79A,76));
        Set([Alligator],reed,moss,ash,(0x2A3A2D,-82),(0x506043,0),(0x82915A,76));
        Set([Species.Monitor],reed,moss,ash,(0x504532,-82),(0x84785D,0),(0xB2A67A,76));
        Set([Bison],sable,silver,ash,(0x412926,-82),(0x7B4829,0),(0x9E693A,76));
        Set([Boar],sable,silver,ash,(0x422C30,-82),(0x754553,0),(0xB47951,76));
        Set([Grizzly],sable,silver,ash,(0x50312A,-82),(0x855234,0),(0xB47B46,76));
        Set([Leopard],sable,silver,ash,(0x89878A,-82),(0xBCB7AA,0),(0xD7D3C5,76));
        Set([Wolf],sable,silver,ash,(0x44424D,-82),(0x777881,0),(0xB9B4AA,76));
        Set([Mammoth],sable,silver,ash,(0x522B23,-82),(0x7B3D23,0),(0xC3894C,76));
        Set([Pachy],sable,silver,ash,(0x365053,-82),(0x597476,0),(0xDFA144,76));
        Set([Cinderbell],honey,slate,umber,(0x402530,-100),(0x9F3830,-55),(0xD96337,0),(0xFFB14D,90));
        Set([Ribbonkite],sand,slate,moss,(0x1E3444,-100),(0x22665E,-23),(0x4CA78A,40),(0xAAF0BE,90));
        Set([Fox],honey,silver,sable,(0xAC3C19,-100),(0xBC501D,-64),(0xD86221,0),
            (0xD47027,9),(0xDF6E22,16),(0xE17526,28),(0xEA792A,45),(0xEA7A2B,48),
            (0xF27A29,57),(0xF98834,79),(0xFA9039,88),(0xF79B3D,95),(0xFA9E48,100),(0xFFBB56,100));
        Set([Rabbit],sable,new(0x828790,0xC4CBD1,0xF7F4ED),ash,(0x8A634A,-100),(0xB88F6C,0),(0xDDB28A,100));
        Set([Ferret],sand,silver,new(0x38252B,0x503734,0x835B47),(0x432D29,-100),(0x694836,0),(0x9D7550,100));
        Set([Squirrel],honey,ash,umber,(0x75341E,-100),(0xAA4A20,0),(0xD96D2C,100));
        Set([Chicken],new(0x904220,0xCA732E,0xF2AC54),new(0x273043,0x464C5C,0x717888),sand,
            (0xDEC49F,-100),(0xFFE5BA,0),(0xFFF1D6,100));
        Set([Duck],rust,slate,moss,(0x135B4B,-55),(0x247A59,20));
        Set([Duck],sand,silver,ash,(0x594C3D,-100),(0x746960,-35),(0xB1A590,60));
        Set([Crab],honey,slate,rust,(0x9F291C,-100),(0xAD3222,-87),(0xCF3821,-54),(0xE0522B,-21),
            (0xF3592B,0),(0xF16A33,15),(0xF97140,30),(0xFF8051,62),(0xFF8A41,79),(0xFC9852,100));
        Set([GiantCrab],rust,slate,reed,(0x905536,-30),(0xD58B45,90));
        Set([MothMouse],rust,new(0x403062,0x7564BB,0xD0A6FF),sand,(0xE68A30,0),(0xFFB639,100));
        Set([SkyBeak],honey,slate,moss,(0x904736,-12),(0x905536,26));
        Set([Prowler,Cerbear],sable,slate,reed,(0x683D32,-59),(0x4B3658,-63),(0xA86338,55),(0xBF7640,74));
        Set([Golem],rust,slate,moss,(0x38323C,-100),(0x544B49,-30),(0x917D66,70));
        Set([Siren],new(0x64313A,0xBD5760,0xEB9981),new(0x302354,0x6753AC,0xACA0E5),moss,
            (0x18445F,-88),(0x219B8F,37));
        Set([CrestRunner,Compy,CrestGrazer],rust,slate,reed,(0x3A9278,0),(0x819949,22),(0xB5723E,0),
            (0x905536,-52),(0xD77834,57),(0xE5C454,100));
        Set([ThreeHorn,ClubTail,PlateBack],sable,slate,reed,(0xA54D36,-9),(0x61564A,-36),(0x567458,-16),
            (0x967B56,51),(0xC96333,83));
        Set([Tyrannosaur,SailBack],rust,moss,ash,(0x49322B,-100),(0x31545B,-80),(0x643D2D,-56),
            (0x425E65,-48),(0x865338,0),(0x608682,12),(0xBC8052,86),(0x97AEA0,100));
        Set([LongNeck],sable,slate,reed,(0x24443E,-100),(0x3A6358,-40),(0x597F67,23),(0xBCAC71,95));
        Set([Raptor],sable,moss,ash,(0x183849,-100),(0x425C65,-37),(0x317282,-20),(0x638182,16),(0xA3AC92,100));
        Set([Drake],moss,new(0x192F57,0x325EB1,0x69D8EA),new(0x382945,0x705279,0xCFA1B6),
            (0x11495A,-100),(0x137279,-28),(0x31988E,23),(0x54CAB4,100));
        Set([Drake],honey,rust,sand,(0x782F22,-100),(0xBD5427,-35),(0xE2813D,24),(0xF69B4F,100));

        // Hair, feathers or animal coat. Keep skin, eyes and clothing colours.
        Set([Harpy],rust,silver,umber,(0x422B27,-100),(0x684334,-27),(0xCB915D,100));
        Set([Centaur],honey,ash,umber,(0x552320,-100),(0xA44225,0),(0xD57539,100));
        Set([Arachne],rust,slate,ash,(0x291B35,-100),(0x46285D,-43),(0x9F76C0,94),(0xE0C3EA,100));
        Set([Lamia],rust,slate,moss,(0x102B35,-100),(0x185051,-39),(0x237573,16),(0x27A778,82));
        Set([Wolfkin],sand,new(0x343950,0x626A84,0xBAC2DB),ash,(0x6384A4,-100),(0xB6D1E0,0),(0xEDF8FF,100));

        // Basin pigments have a separate range. Glow is an emissive material
        // and never enters the dye map, even where its RGB matches a swatch.
        basin=true;
        Ramp coral=new(0x492441,0xA44972,0xFFAC97),tide=new(0x163255,0x197C91,0x7BE3D3),
            dusk=new(0x302549,0x635584,0xAD9ECA);
        void Reef(Species[] kinds,params (uint,int)[] swatches)=>Set(kinds,coral,tide,dusk,swatches);
        Reef([Stag],(0x172938,-100),(0x223348,-53),(0x284C62,-15),(0x5CA8B2,57));
        Reef([Goat],(0x32234C,-94),(0x373158,-71),(0x574979,-12),(0xA99CEC,67));
        Reef([Panda],(0x482E69,-85),(0x7A427D,-21),(0x9E5387,17),(0xF69BA6,80));
        Reef([Lynx],(0x294B78,-76),(0x304464,-73),(0x53709B,9),(0x88AECD,58));
        Reef([Otter],(0x1C374C,-90),(0x1C4F65,-34),(0x30636C,0),(0x358896,57));
        Reef([Raccoon,Moose,Elephant,Puffin,Species.Monitor,Wolf],(0x27365C,-80),(0x38537C,0),(0x63BADA,78));
        Reef([Skunk,BlueJay,Bison,Mammoth],(0x46264F,-80),(0x6B437E,0),(0xE689C9,78));
        Reef([Badger,Toucan,Flamingo,Boar,Grizzly,Pachy],(0x153650,-80),(0x256571,0),(0x4DC9B2,78));
        Reef([Beaver,Zebra,Owl,Alligator,Leopard],(0x2A315C,-80),(0x544C98,0),(0x698BE0,78));
        Reef([Cinderbell],(0x242347,-97),(0x503664,-45),(0x9E508A,23));
        Reef([Ribbonkite],(0x1F1C4A,-91),(0x254880,-38),(0x328BBA,30));
        Reef([Harpy,Centaur,Arachne,Lamia,Wolfkin],(0x262453,-100),(0x43457E,-32),(0x879CDD,80));
        Reef([Fox,Rabbit,Ferret,Squirrel,MothMouse],(0x4D3863,-56),(0x685DA7,-12),(0x384E71,-51),
            (0x176D77,-21),(0xC25770,39),(0xC68ACF,84),(0x348BB4,48),(0xFFB639,100));
        Reef([Chicken,Duck,SkyBeak],(0x10627C,-23),(0x5C4F9A,-33),(0x3A7EAD,30));
        Reef([Crab,GiantCrab],(0x3A7EAD,0),(0x81C0DE,100));
        Reef([Cerbear,Prowler],(0x375485,-54),(0xA35E99,36));
        Reef([Golem],(0x252138,-100),(0x433862,-58),(0x5D5683,0),(0x917CB6,77));
        Reef([Siren],(0x352D62,-83),(0xA568C3,51));
        Reef([CrestRunner,Compy,CrestGrazer],(0x127181,-24),(0x375484,-40),(0xC35298,46));
        Reef([ThreeHorn,ClubTail,PlateBack],(0x365C83,-36),(0xA0599D,45));
        Reef([Tyrannosaur,SailBack],(0x29375E,-100),(0x38375D,-81),(0x446794,-13),(0x60AEBC,85));
        Reef([LongNeck],(0x342C67,-100),(0x415A8C,-12),(0x415491,-38),(0x75B8C4,85));
        Reef([Raptor],(0x50358A,-76),(0x49477E,-51),(0x265378,-37),(0x6299AD,43),(0x7395BD,84));
        Reef([Drake],(0x322857,-100),(0x475394,-37),(0x746FC5,20),(0x9476DC,64));
        Set([Drake],honey,dusk,slate,(0x3F285E,-100),(0x824A95,-28),(0xC05CB1,38),(0xD378B4,86));
    }
}
