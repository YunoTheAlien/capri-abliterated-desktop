using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed record Tenant(string Name,int Job,int Look)
{
    public Guid Identity {get;init;}=Guid.NewGuid();
    public const int Generated=1024,LookLimit=Generated+16*24*24*6*5*4;
    [System.Text.Json.Serialization.JsonIgnore] public bool Named=>Look<Generated;
    public int[] Dates {get;init;}=[0,0];
    public int Dye {get;set;}
    public VillageCall? Call {get;set;}
    public const int ArmourCount=6,SlotCount=11;
    // Keep saved armour indices stable. Older residents have no accessories.
    public int[] Armour {
        get;
        init=>field=value is {Length:ArmourCount}?[..value,-1,-1,-1,-1,-1]:value;
    }=Enumerable.Repeat(-1,SlotCount).ToArray();
    public bool HasSlot(int slot){
        string cast=Valley.TownNames[Look%Valley.TownNames.Length];
        return slot switch{
            >=0 and <8=>true,
            8=>cast is "Kira" or "Vas",
            9=>cast is "Anna" or "Cherry" or "Chesa" or "Clover" or "Justin" or "Kora" or "Laura" or "Lee" or "Lucy" or "Luna" or "Sophie" or "Vas",
            10=>cast=="Vas",
            _=>false
        };
    }
    public bool AllowsFitting(int slot,int item)=>slot is >=0 and <SlotCount &&
        (item==-1 || HasSlot(slot) && item>=0 && item<(slot is 6 or 7?1:5));
    [System.Text.Json.Serialization.JsonIgnore]
    public int Protection=>Armour.Take(ArmourCount).Sum(item=>item switch{0=>1,1=>2,2 or 3 or 4=>3,_=>0});
    public int[] Hearts {get;init;}=[0,0];
    public int[] NextVisit {get;init;}=[0,0];
}
public sealed record PackedBlock(Cell Offset,Tile Kind,Dictionary<Tile,int>? Stock=null,
    Dictionary<Tile,PartRun[]>? Parts=null,string? Name=null,int Pose=0);

public sealed class Parcel
{
    public int Design {get;set;}
    public int Style {get;set;}
    public int Level {get;set;}=1;
    public int PaidWood {get;set;}
    public int PaidStone {get;set;}
    public Dictionary<Tile,int> Spoil {get;set;}=[];
    public Tenant[] Previous {get;set;}=[];
    public bool MoveIn {get;set;}
    public bool Furnished {get;set;}
    public List<PackedBlock> Contents {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore]
    public VillagePlan Plan=>VillagePlan.For(Design,Style,Level);
    internal bool Valid(){
        if(Design<0 || Design>=VillagePlan.Names.Length || Style is <0 or >2 || Level is <1 or >3 ||
           PaidWood is <0 or >1000 || PaidStone is <0 or >1000 || Previous==null || Previous.Length>2 ||
           Previous.Any(t=>!VillagePlan.ValidTenant(t)) || MoveIn && (Previous.Length!=1 || !Previous[0].Named) ||
           Contents==null || Contents.Count>512 ||
           Spoil==null || Spoil.Any(e=>!Valley.ValidSpoil(e.Key) || e.Value is <=0 or >100000000))return false;
        foreach(var b in Contents){
            if(b==null || !VillagePlan.Portable(b.Kind) || !Valley.ValidLabel(b.Name) ||
                b.Pose is <0 or >7 || b.Pose!=0 && !ColonyBlocks.Decor(b.Kind) ||
                b.Offset.Y<0 || !Plan.Contains(b.Offset))return false;
            if(b.Kind!=Chest){
                if(b.Stock!=null || b.Name!=null || b.Parts!=null)return false;
            }else{
                if(b.Stock==null || b.Stock.Count>Valley.ChestSlots ||
                   b.Stock.Any(p=>p.Key is Air or Floor or Letterbox || !Enum.IsDefined(p.Key) || p.Value is <=0 or >100000000))return false;
                FittedStock.Load(new(b.Stock),b.Parts);
            }
        }
        return true;
    }
}

public enum BuildPhase { Supplies,Building,Open,Packing,Packed }
public enum VisitorKind { Owner,Resident,Friendly,Neutral,Enemy }
public sealed class VillageLot
{
    public Cell Front {get;init;}
    public Guid VillageId {get;set;}
    public bool RecruitPaused {get;set;}
    public Parcel Parcel {get;init;}=new();
    public BuildPhase Phase {get;set;}
    public int Completed {get;set;}
    public int Installed {get;set;}
    public List<SiteCut> Grade {get;init;}=[];
    public int Graded {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public int StoneNeeded=>Parcel.Plan.StoneCost+Grade.Skip(Graded).Count(c=>c.After==Cobble);
    public bool Hidden {get;set;}
    public List<Tenant> Staff {get;init;}=[];
    public bool Grow {get;set;}
    public bool Pickup {get;set;}
    public bool Receive {get;set;}=true;
    public bool ShareBread {get;set;}
    public bool DoorsOpen {get;set;}
    public bool Raids {get;set;}
    public int RaidClock {get;set;}
    public int Recovery {get;set;}
    public int Defences {get;set;}
    public string LastRaid {get;set;}="";
    public bool Admits(VisitorKind kind)=>Phase==BuildPhase.Open && (DoorsOpen || kind!=VisitorKind.Enemy);
    public int WorkTime {get;set;}
    public const int FlourThreshold=3;
    public int FlourMisses {get;set;}
    public long Epoch {get;set;}
    public int Owed {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool Awake {get;set;}
    public Cell? From {get;set;}
    public Cell? To {get;set;}
    public int NextStop {get;set;}
    public string LastTrip {get;set;}="";
    public Cell? Community {get;set;}
    public int Progress {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public Cell Mail=>Front+VillagePlan.Mail;
    [System.Text.Json.Serialization.JsonIgnore] public Cell Sign=>Front+VillagePlan.Sign;
    [System.Text.Json.Serialization.JsonIgnore] public Cell Store=>Front+VillagePlan.Store;
    [System.Text.Json.Serialization.JsonIgnore] public string Use=>string.Join(" + ",Staff.Select(t=>VillagePlan.Roles[t.Job]).Distinct());
}

public sealed partial class VillagePlan
{
    public const int Quarry=7,Mine=8;
    // Parcel IDs are saved in worlds and letterboxes. Append new entries.
    public const int PorchHouse=9,LoftHouse=10,WoodLodge=11,WayStation=12,Warehouse=13,PostOffice=14,BuilderYard=15,Watchtower=16;
    public const int Colony=17,Windmill=25;
    public const int District=45;
    static readonly (string Name,int Job)[] catalogue=[
        ("Gable cottage",0),("Orchard barn",1),("Crossroads inn",2),("Hearth smithy",3),("River mill",4),
        ("Market hall",5),("Quarry lodge",6),("Quarry entrance",6),("Mineshaft",6),
        ("Porch house",0),("Loft house",0),("Wood lodge",7),("Way station",8),
        ("Warehouse",9),("Post office",10),("Builder yard",11),("Watchtower",12),
        ("Hall house",0),("Post hall",10),("Storehouse",9),("Timber yard",7),
        ("Blacksmith",3),("Guard tower",12),("Stone quarry",6),("Fishing port",1),
        ("Windmill",4),("Open market",5),("Coaching inn",2),("Mine works",6),
        ("Grain barn",1),("Stone lodge",6),("Works yard",11),("Relay station",8),
        ("Water mill",4),("Orchard farm",1),("Town hall",11),("Bakery",1),
        ("Infirmary",0),("Stables",0),("Barracks",12),("Sawmill",7),
        ("Glassworks",3),("Apiary",1),("Library",0),("Alchemist",0),
        // District plans keep their own IDs. Never reinterpret an existing
        // parcel, including the construction cursor in a partially built lot.
        ("Courtyard home",0),("Mail court",10),("Studio home",0),("Freight hall",9),("Garden home",0),
        ("Joinery",7),("Power forge",3),("Watch post",12),("Stone yard",6),("Fish wharf",1),
        ("Wind gristmill",4),("Lantern market",5),("Tea inn",2),("Drift mine",6),
        ("Threshing barn",1),("Mason home",6),("Works depot",11),("Coach yard",8),
        ("Flour mill",4),("Fruit farm",1),("Council hall",11),("Bread shop",2),("Clinic",0),
        ("Livery",0),("Guard house",12),("Timber mill",7),("Glass shop",3),("Honey farm",1),
        ("Reading hall",0),("Apothecary",0)
    ];
    public static readonly string[] Names=catalogue.Select(item=>item.Name).ToArray();
    public static int Suggested(int design)=>catalogue[design].Job;
    public static int Home(int index)=>(index%3) switch{1=>PorchHouse,2=>LoftHouse,_=>0};
    public static readonly string[] Roles=["Resident","Farmer","Innkeeper","Smith","Miller","Trader","Quarry worker",
        "Gatherer","Courier","Warehouse","Post office","Builder","Guard"];
    public static readonly string[] Styles=["Oak","Birch","Starwood"];
    public static Tile Beam(int style)=>style==1?Birch:style==2?Starwood:Log;
    public static readonly Cell Mail=new(-2,0,0),Sign=new(2,0,0),Store=new(2,0,-2);
    public static bool ValidTenant(Tenant t)=>t!=null && t.Look is >=0 and <Tenant.LookLimit && t.Job>=0 && t.Job<Roles.Length &&
        t.Dye is >=0 and <4 && t.Dates is {Length:2} && t.Dates.All(n=>n is >=0 and <=5) &&
        t.Armour is {Length:Tenant.SlotCount} && !t.Armour.Where((item,slot)=>!t.AllowsFitting(slot,item)).Any() &&
        t.Name!=null && Valley.ValidLabel(t.Name) && t.Identity!=Guid.Empty &&
        t.Hearts is {Length:2} && t.Hearts.All(n=>n is >=0 and <=5) &&
        t.NextVisit is {Length:2} && t.NextVisit.All(n=>n is >=0 and <=60000);
    public static bool Portable(Tile t)=>ColonyBlocks.Decor(t) || t is Chest or Planks or Birch or Log or Stone or Flagstone or Brick or Glass or Cobble or Shingle or
        Table or HandStone or JoinerBench or Stonecutter or SolderBench or Oven or Forge or Anvil or EtchingTank or CopperRoof or Starwood;
    static readonly Dictionary<(int,int,int),VillagePlan> cache=[];
    public static VillagePlan For(int design,int style,int level){
        lock(cache){
            if(!cache.TryGetValue((design,style,level),out var plan))cache[(design,style,level)]=plan=new(design,style,level);
            return plan;
        }
    }
    public readonly int Radius,Depth,Height,Timber,StoneCost;
    public readonly HashSet<Cell> Tunnel=[];
    public readonly bool Styled,RestoreGround;
    public readonly Dictionary<Cell,BlockDesign> Shapes=[];
    public readonly List<KeyValuePair<Cell,Tile>> Furniture=[];
    public readonly Dictionary<Cell,int> FurniturePose=[];
    public readonly HashSet<Cell> Across=[];
    public readonly HashSet<Cell> Sweep=[];
    public static int Plot(int id)=>id>=District?id-District:(id-Colony) switch{0=>0,1=>1,2=>3,var i=>i+2};
    public readonly KeyValuePair<Cell,Tile>[] Steps;
    public readonly IReadOnlyDictionary<Cell,Tile> Blocks;
    public bool Contains(Cell p)=>p.Y<0?Tunnel.Contains(p):p.X>=-Radius && p.X<=Radius &&
        p.Z>=(Styled || Tunnel.Count==0?-Depth:-6) && p.Z<=0 && p.Y<Height;

    // Front is the centre of the porch. Keep the two-block doorway and the
    // service chest in the same position across every remodel.
    VillagePlan(int design,int style,int level){
        int w=design switch{0=>3,2 or 5=>5,_=>4},d=design switch{0=>5,1 or 2=>9,5=>7,_=>6};
        int h=(design is 1 or 2?5:4)+(level==3?1:0);
        Radius=w+1;Depth=d+1;
        Tile beam=Beam(style);
        Tile roof=style==1?Brick:style==2?CopperRoof:Shingle;
        Tile baseTile=design is 3 or 6?Brick:Flagstone;
        var blocks=new Dictionary<Cell,Tile>();
        void B(int x,int y,int z,Tile tile)=>blocks[new(x,y,z)]=tile;
        void Post(int x,int z,int height){
            for(int y=0;y<height;y++)B(x,y,z,y==0?baseTile:beam);
        }
        if(design>=Colony){
            Styled=true;RestoreGround=Plot(design)!=13;
            var drawing=new ColonyLayout(Plot(design),style,design>=District);
            // Leave room for the sign, letterbox and shared storage in front of the porch.
            foreach(var (where,piece) in drawing.Cells){
                var p=where+new Cell(0,0,-3);
                if(p.Y<0)Tunnel.Add(p);
                if(piece.Tile==Air)continue;
                if(ColonyBlocks.Decor(piece.Tile)){
                    Furniture.Add(new(p,piece.Tile));
                    FurniturePose[p]=ColonyBlocks.Pose(piece.Tile,piece.Shape!);
                    continue;
                }
                if(piece.Tile==Chest || piece.Tile!=TripHammer && Valley.Station(piece.Tile)){
                    var fixture=(Plot(design),piece.Tile) switch{
                        (5 or 16 or 25,Table)=>JoinerBench,
                        (8 or 15,Table)=>Stonecutter,
                        _=>piece.Tile
                    };
                    Furniture.Add(new(p,fixture));continue;
                }
                blocks[p]=piece.Tile;
                if(piece.Shape is {} shape)Shapes[p]=shape;
                if(piece.Side)Across.Add(p);
                if(Valley.Wheel(piece.Tile))Sweep.UnionWith(Valley.Sweep(p,piece.Tile,piece.Side));
            }
            // Larger sites get paired entrance posts, then lamps and a pair of projecting brackets.
            foreach(int x in new[]{-4,4}){
                void Place(int y,int z,string key){
                    Cell p=new(x,y,z);
                    blocks[p]=CustomBlock;Shapes[p]=ColonyBlocks.Design(new(key,style));
                }
                if(level>=2){Place(0,-1,"C");Place(1,-1,"pole");Place(2,-1,"pole");Place(3,-1,"peg");}
                if(level>=3){Place(4,-1,"elbow");Place(4,0,"hook");Place(3,0,"light");}
            }
            Radius=blocks.Keys.Concat(Furniture.Select(e=>e.Key)).Max(p=>Math.Abs(p.X));
            Depth=-blocks.Keys.Concat(Furniture.Select(e=>e.Key)).Min(p=>p.Z);
        }else if(design>=PorchHouse){
            (Radius,Depth)=ColonyHouse(design,level,beam,roof,blocks);
        }else if(design is Quarry or Mine){
            // A small headframe, winding drum, cribbing and two open work bays.
            Depth=design==Mine?12:6;
            foreach(int s in new[]{-1,1}){
                for(int z=-1;z>=-6;z--){
                    B(4*s,0,z,Brick);B(4*s,1,z,level>1?TimberFrame:Planks);
                    B(3*s,4,z,beam);
                    if(z is -1 or -4 or -6){Post(3*s,z,5);Post(2*s,z,4);}
                }
                for(int i=0;i<4;i++)for(int z=-6;z<=0;z++)B((i+1)*s,6-i/2,z,roof);
                B(s*2,3,0,beam);B(s*3,3,0,Flagstone);
            }
            for(int z=-6;z<=0;z++)B(0,6,z,beam);
            for(int x=-3;x<=3;x++)foreach(int z in new[]{-1,-4,-6})B(x,4,z,beam);
            for(int x=-2;x<=2;x++)B(x,5,-1,x==0?ShopWindow:TimberFrame);
            if(design==Quarry){
                Post(-4,0,8+level);Post(-3,-3,8+level);
                for(int x=-4;x<=1;x++)B(x,8+level,0,beam);
                for(int i=0;i<3;i++)B(1,7+level-i,0,Flagstone);
                for(int x=-2;x<=2;x++)for(int y=0;y<4;y++)B(x,y,-6,Brick);
                // Raised lip and descending steps suggest the cutting without excavating a pit.
                for(int x=-1;x<=1;x++)for(int z=-3;z<=-1;z++)
                    for(int y=0;y<=(z==-2?1:0);y++)B(x,y,z,y==0?Cobble:Flagstone);
                for(int x=-1;x<=1;x++)B(x,4,-1,beam);
                for(int x=-1;x<=1;x++)blocks.Remove(new(x,4,-2));
            }else{
                // Three-wide decline with four blocks of headroom and branching galleries.
                for(int z=-3;z>=-12;z--){
                    int floor=Math.Max(-6,z+2);
                    int span=z is -10 or -11?4:z==-12?2:1;
                    for(int x=-span;x<=span;x++)for(int y=floor;y<Math.Min(0,floor+4);y++)
                        Tunnel.Add(new(x,y,z));
                    if(z is -5 or -8 or -12){
                        for(int x=-1;x<=1;x++){
                            if(floor+4<0)Tunnel.Add(new(x,floor+4,z));
                            B(x,floor+4,z,beam);
                        }
                        foreach(int s in new[]{-1,1})for(int y=floor;y<=floor+4;y++){
                            if(y<0)Tunnel.Add(new(s*2,y,z));
                            B(s*2,y,z,y==floor?Brick:beam);
                        }
                    }
                }
            }
        }else{
        for(int z=-d;z<=-1;z++)for(int x=-w;x<=w;x++){
            bool edge=Math.Abs(x)==w,front=z==-1;
            if(!edge && !front && z!=-d)continue;
            bool post=edge?(front || z==-d || z%3==0):Math.Abs(x)==1;
            for(int y=0;y<h;y++){
                Tile t=y==0?baseTile:y==h-1 || post?beam:y==1?ShopWindow:level>=2?TimberFrame:Planks;
                if(front && (x==0 || design==1 && Math.Abs(x)<2) && y<3)continue;
                if(design==5 && front && Math.Abs(x)>1 && !edge && y is 1 or 2)continue;
                B(x,y,z,t);
            }
        }
        int ridge=h+w;
        for(int x=-w-1;x<=w+1;x++){
            int top=ridge-Math.Abs(x);
            for(int z=-d-1;z<=0;z++)B(x,top,z,x==0?beam:roof);
            foreach(int z in new[]{-1,-d})for(int y=h;y<top;y++)
                B(x,y,z,x==0 && y==h+1?ShopWindow:Math.Abs(x)==top-y?beam:TimberFrame);
        }
        if(design is 0 or 2 or 3){
            for(int y=0;y<=ridge;y++)B(w-1,y,-d+1,y==ridge-1?Flagstone:Brick);
            B(w-1,ridge+1,-d+1,Flagstone);
        }
        if(design==1){
            for(int x=-2;x<=2;x++)B(x,h,0,beam);
            Post(-3,0,4);Post(3,0,4);B(0,h+1,0,Shingle);
            for(int z=-d+1;z<-d+4;z++)for(int x=-w+1;x<w;x++)B(x,3,z,Planks);
        }
        if(design==2 || level==3){
            for(int z=-d+1;z<=-2;z++)for(int x=-w+1;x<w;x++)
                if(x!=1 || z<=-5)B(x,h-1,z,Planks);
            for(int x=-2;x<=2;x++)B(x,h-1,0,beam);
            B(-1,h,0,ShopWindow);B(1,h,0,ShopWindow);
        }
        if(design==3){
            for(int x=-w;x<-1;x++){
                blocks.Remove(new(x,1,-1));blocks.Remove(new(x,2,-1));
                B(x,3,-1,Brick);B(x,0,-1,Cobble);
            }
            B(-w,1,-1,beam);B(-w,2,-1,beam);
        }
        if(design==4){
            B(-w+1,1,0,MillFront);B(-w,0,0,Flagstone);
            for(int y=0;y<4;y++)for(int x=-w;x<=-2;x++)B(x,y,-1,y==0?Cobble:beam);
        }
        if(design is 2 or 5 || level>=2){
            for(int x=-w;x<=w;x++)if(design!=4 || x>0)B(x,3,0,MarketShade);
            if(design!=4)Post(-w,0,3);
            Post(w,0,3);
        }
        if(design==6){
            Post(-w,0,ridge+2);
            for(int x=-w;x<=0;x++)B(x,ridge+1,0,beam);
            B(0,ridge,0,Flagstone);B(0,ridge-1,0,TimberFrame);
        }
        if(level>1)for(int z=-d;z<=-1;z+=2)foreach(int x in new[]{-w-1,w+1})Post(x,z,3);
        }
        blocks.Remove(Mail);blocks.Remove(Sign);blocks.Remove(Store);
        B(-2,0,-2,Table);
        Blocks=blocks;Steps=blocks.OrderBy(b=>b.Value==Table?0:1).ThenBy(b=>b.Key.Y).ThenBy(b=>b.Key.Z).ThenBy(b=>b.Key.X).ToArray();
        Height=Steps.Max(s=>s.Key.Y)+1;
        if(Styled){
            int rock=Shapes.Values.Count(v=>ColonyBlocks.Stonework(v));
            Timber=(Steps.Length-rock+Furniture.Count*4+5)/6;
            StoneCost=(rock+2)/3+4;
            return;
        }
        Timber=(Steps.Length+5)/6;StoneCost=(Steps.Count(b=>b.Value is Flagstone or Brick or Cobble)+1)/2+4;
    }
}
