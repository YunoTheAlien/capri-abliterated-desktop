using System.Numerics;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

// A private Creative profile, in metres. +X east, +Z south. Furniture
// dimensions and attachment offsets are authored in integer millimetres.
internal sealed partial class KyotoKitchen
{
    internal const int Floor=Valley.FlatGround+1;
    internal static bool House {get;}=Environment.GetCommandLineArgs().Contains("--neoni-house");
    internal static bool Smith {get;}=Environment.GetCommandLineArgs().Contains("--neoni-smithy");
    internal static bool Quarry {get;}=Environment.GetCommandLineArgs().Contains("--neoni-quarry");
    internal static bool Joinery {get;}=Environment.GetCommandLineArgs().Contains("--neoni-joinery");
    internal static bool Active {get;}=House || Smith || Quarry || Joinery || Environment.GetCommandLineArgs().Contains("--kyoto-kitchen");
    internal static readonly (string Label,float X,float Z,float Yaw,float Pitch)[] Views=
        House?HomeViews:Smith?SmithViews:Quarry?PitViews:Joinery?JoineryViews:[
        ("Entry",4.15f,4.43f,-.37f,-.24f),("Wash and prepare",2.17f,1.80f,-.49f,-.46f),
        ("Cook",3.83f,1.75f,.14f,-.42f),("Tea table",1.28f,3.87f,1.04f,-.42f),
        ("Larder",4.96f,2.13f,-.12f,-.23f),("Shelf",1.61f,3.75f,-1.63f,-.20f)
    ];
    internal static void Look(ExplorerState p,int index){
        var v=Views[index];
        // Enter above the weave and edging, then let normal gravity settle.
        p.Feet=new(v.X,(House?RaisedFloor+ViewRise(index):Floor)+.02f,v.Z);p.Yaw=v.Yaw;p.Pitch=v.Pitch;
    }
    internal static void Seed(Expedition save){
        var room=House?Home():Smith?Smithy():Quarry?StoneYard():Joinery?WoodShop():new KyotoKitchen();
        if(House)room.ClearCellar(save.Land,0,0);
        foreach(var (cell,design) in room.Blocks())save.Land.SetDesign(cell,design);
        foreach(var p in save.Players){
            p.Creative=true;p.Palette=House || Smith || Quarry || Joinery?new Tile[ExplorerState.BindingCount]:[Log,Planks,Cobble,Flagstone,Shingle,Glass,Chest,Hatchet,BuilderHammer];
            p.Selected=9;p.HorizontalRegions=2;Look(p,0);
        }
    }

    const uint ink=0x251e1d,soot=0x343036,iron=0x464346,steel=0x858683,
        patina=0x476863,brass=0xc18a48,gold=0xf0bf71,copper=0xad5531,
        dark=0x442922,walnut=0x70402a,cedar=0x995932,honey=0xc48449,
        cream=0xe2d4ab,ivory=0xf2e6c5,teal=0x285054,indigo=0x293e56,
        stone=0x484b49,tile=0xb4beac,rust=0x983b25,leaf=0x567348;
    readonly Random random=new(419);
    internal readonly record struct Part(string Group,int X,int Y,int Z,int W,int H,int D,uint Paint,byte Form);
    internal readonly List<Part> Parts=[];
    internal readonly Dictionary<string,(int X,int Y,int Z)> Spots=[];
    string group="Floor";
    int ox,oy,oz,rotation;
    // Local positive Z is always the front of a fitting.
    internal void ClearCellar(Valley land,int x,int z){
        foreach(var p in Parts.Where(p=>p.Group.StartsWith("floor:") && p.Y==-3075))
            for(int y=Floor-3;y<Floor;y++)land.Set(new Cell(x+p.X/1000,y,z+p.Z/1000),Air);
    }
    void Anchor(string name,int x=0,int y=0,int z=0,int yaw=0){
        group=name;ox=x;oy=y;oz=z;rotation=yaw;
        Spots.TryAdd(name,(x,y,z));
    }
    static uint Tone(uint c,int amount){
        uint Channel(int n)=>(uint)Math.Clamp((int)(c>>n&255)+amount,0,255);
        return Channel(16)<<16|Channel(8)<<8|Channel(0);
    }
    void B(int x,int y,int z,int w,int h,int d,uint c,byte form=0){
        (int a,int b,int width,int depth)=rotation switch{
            1=>(z,-x-w,d,w),2=>(-x-w,-z-d,w,d),3=>(-z-d,x,d,w),_=>(x,z,w,d)};
        if(w<1 || h<1 || d<1)throw new ArgumentException(group);
        Parts.Add(new(group,ox+a,oy+y,oz+b,width,h,depth,c,form));
    }
    // No shape extends outside its owning world cell. A long rail is
    // divided at the grid planes, never scaled down to fit one cell.
    internal Dictionary<Cell,BlockDesign> Blocks(Func<Part,bool>? include=null){
        Dictionary<Cell,List<DesignPart>> cells=[];
        static int Grid(int i)=>(int)Math.Floor(i/1000d);
        foreach(var local in Parts){
            var p=local with{Y=local.Y+Lift};
            if(include!=null && !include(p))continue;
            for(int x=Grid(p.X);x<=Grid(p.X+p.W-1);x++)
            for(int y=Grid(p.Y);y<=Grid(p.Y+p.H-1);y++)
            for(int z=Grid(p.Z);z<=Grid(p.Z+p.D-1);z++){
                var key=new Cell(x,Floor+y,z);
                if(!cells.TryGetValue(key,out var list))cells[key]=list=[];
                Vector3 lo=Vector3.Max(Vector3.Zero,new Vector3(p.X-x*1000,p.Y-y*1000,p.Z-z*1000));
                Vector3 hi=Vector3.Min(new Vector3(1000),new Vector3(p.X+p.W-x*1000,p.Y+p.H-y*1000,p.Z+p.D-z*1000));
                var form=p.Form;
                if(hi-lo!=new Vector3(p.W,p.H,p.D))form=0;
                list.Add(new((lo+hi)/2000,(hi-lo)/1000,Quaternion.Identity,p.Paint,form));
            }
        }
        return cells.ToDictionary(e=>e.Key,e=>new BlockDesign(e.Value.ToArray()));
    }

    internal KyotoKitchen(){
        Shell();
        Kitchen();
        Dining();
        Trim();
        // Wear marks belong to exposed boards only. Footings bear directly
        // on the boards, without a second layer of wood under a leg.
        var feet=Parts.Where(p=>p.Group!="Floor" && p.Y==0).ToArray();
        Parts.RemoveAll(p=>p.Group=="Floor" && p.Y==-1 && feet.Any(q=>
            p.X<q.X+q.W && q.X<p.X+p.W && p.Z<q.Z+q.D && q.Z<p.Z+p.D));
    }

    void Shell(){
        Anchor("Floor");
        B(0,-120,0,6000,94,5000,ink);
        for(int i=0;i<25;i++){
            int x=0,z=200*i;
            while(x<6000){
                int w=Math.Min(6000-x,x==0 ? 670+(i*613)%1700 : 1950+(i*277)%500);
                if(6000-x-w<310)w=6000-x;
                uint wood=Tone(0x935c39,random.Next(-16,14));
                B(x+2,-26,z+2,w-4,26,196,wood);
                for(int j=0;j<6;j++){
                    int n=random.Next(41,Math.Min(620,w-40));
                    B(x+random.Next(15,w-n-12)+3,-1,z+16+j*30,n,2,random.Next(2,7),Tone(wood,random.Next(-20,19)));
                }
                foreach(int a in new[]{x+18,x+w-24})foreach(int b in new[]{z+29,z+163})B(a,-1,b,6,2,6,dark);
                x+=w;
            }
        }
        Anchor("North");
        // Plaster is set behind the timber cheeks. Window and transom
        // sit in actual openings with return boards on the deep sill.
        B(0,0,0,6000,1000,100,0xb8966c);
        B(0,1000,0,800,1290,100,0xd5b784);
        B(2720,1000,0,3280,1290,100,0xcead7d);
        B(0,2290,0,6000,440,100,0xc5a477);
        B(800,1010,15,1920,1260,16,0xffe7ae);
        B(810,970,100,1890,65,225,walnut);
        for(int i=0;i<=12;i++)B(800+i*157,1035,56,i%6==0?34:17,1255,46,i%6==0?dark:walnut);
        for(int i=1;i<=6;i++)B(800,1035+i*175,102,1920,15,25,cedar);
        foreach(int x in new[]{0,680,2720,4240,5690})B(x,0,100,126,2510,57,dark);
        B(0,2290,157,6000,130,38,walnut);
        B(0,2510,100,6000,220,118,dark);
        for(int i=0;i<15;i++)B(2920+i*184,2440,101,28,70,25,cedar);
        // A splashback of individually glazed, imperfect hand-fired tiles.
        B(2740,896,157,1540,817,17,0x554d41);
        for(int j=0;j<7;j++)for(int i=0;i<13;i++){
            int x=2750+i*117;
            B(x,908+j*114,174,113,110,10,Tone(j==5?patina:tile,random.Next(-15,14)));
        }
        Wall("West",0,5000,1,4782);
        Wall("East",6000,218,3,4782);
        Anchor("Entry");
        B(177,0,4890,2983,2690,105,0xb58e65);
        B(4720,0,4890,1100,2690,105,0xb58e65);
        B(3160,2170,4890,1560,520,105,cream);
        foreach(int x in new[]{182,1500,3040,4720,5710})B(x,0,4810,110,2440,80,dark);
        B(160,2440,4770,5680,250,120,walnut);
        B(2990,2090,4777,1900,80,103,dark);
        // A slid-back paper door leaves 1.56 m of clear entry.
        B(1688,0,4770,1322,20,47,walnut);
        B(1690,20,4785,1320,2020,24,cream);
        for(int i=0;i<9;i++)B(1698+159*i,20,4752,26,2020,33,walnut);
        for(int i=0;i<11;i++)B(1692,28+192*i,4725,1312,25,27,cedar);
        Anchor("Ceiling");
        for(int i=0;i<10;i++)B(i*600,2730,0,598,65,5000,Tone(walnut,i%3*6));
        foreach(int z in new[]{1110,2410,4080})B(170,2510,z,5660,220,152,dark);
        B(173,2690,4890,5654,40,110,dark);
    }

    void Wall(string name,int x,int z,int yaw,int length){
        Anchor(name,x,0,z,yaw);
        B(0,0,0,length,2730,96,0xc9a677);
        B(0,0,96,length,910,19,ink);
        for(int i=0;i+86<length;i+=90)B(i+1,20,115,86,860,12,Tone(walnut,random.Next(-16,12)));
        B(0,884,115,length,58,30,dark);
        B(0,0,127,length,66,20,walnut);
        foreach(int a in new[]{130,1740,3340,length-145})B(a,0,147,110,2510,26,dark);
        B(0,2510,96,length,220,73,walnut);
        B(0,2275,96,length,104,51,walnut);
        // Two part wall band with a worn lower edge above the wainscot.
        B(12,951,96,length-24,32,34,cedar);
        B(12,981,130,length-24,5,6,honey);
    }
}
