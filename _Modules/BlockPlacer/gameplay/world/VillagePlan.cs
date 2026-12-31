using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public enum TownReply { None,Accept,Talk,Date,Friends,Daily }
public sealed record Tenant(string Name,int Job,int Look)
{
    public Guid Identity {get;init;}=Guid.NewGuid();
    public const int Generated=1024,LookLimit=Generated+16*24*24*6*5*4;
    [System.Text.Json.Serialization.JsonIgnore] public bool Named=>Look<Generated;
    [System.Text.Json.Serialization.JsonIgnore] public bool CarriesSupplies=>Job is 8 or 10 or 11;
    [System.Text.Json.Serialization.JsonInclude] public bool Isolated {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Guid,Friendship>? Friends {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude] public int Conversations {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LanternWork? Lantern {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RequestBook[]? Requests {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Tile,int>? Merchandise {get;internal set;}=TownShop.For(Look)?.Opening();
    // Keep an empty till explicit. A carpenter receives starting capital once.
    [System.Text.Json.Serialization.JsonInclude]
    public int Till {get;internal set;}=Valley.Carpenter(Look)?ShelfOrder.Cost:0;
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ShelfOrder? Order {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    public Tile ShopShelf {get;internal set;}
    public bool CanSocialiseWith(Tenant other)=>Identity!=other.Identity &&
        (!Named || !other.Named || Isolated==other.Isolated);
    public long[] GiftDay {get;init;}=[-1,-1];
    public long[] ChatDay {get;init;}=[-1,-1];
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveningMemory?[]? Evenings {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DailyAnswer?[]? DailyChats {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SocialMemory?[]? Social {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Tile,int>? Belongings {get;internal set;}
    // A single personal slot, shared by both seats. Air is saved explicitly
    // after transfer. Older worlds without the slot start with the resident's own item.
    public static Tile Memento(int look)=>look is >=0 and <Generated?(Tile)((int)PressedMint+look%16):Air;
    [System.Text.Json.Serialization.JsonInclude]
    public Tile Keepsake {get;internal set;}=Memento(Look);
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ResidentPractice? Practice {get;internal set;}
    [System.Text.Json.Serialization.JsonInclude]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OutingMemory?[]? Moments {get;private set;}
    internal const int MomentCount=(int)TownActivity.Lunch+1;
    public OutingMemory? Moment(int seat,TownActivity kind)=>seat is 0 or 1 && Enum.IsDefined(kind)
        ?Moments?[seat*MomentCount+(int)kind]:null;
    internal void Remember(int seat,ActivityOffer offer,int reply){
        Moments??=new OutingMemory?[2*MomentCount];
        Moments[seat*MomentCount+(int)offer.Kind]=new(offer.Day,reply);
    }
    public int[] Dates {get;init;}=[0,0];
    public int Dye {get;set;}
    // Legacy saves start full. Village damage and recovery remain separate.
    public const int MaxHealth=10;
    public int Health {get;set;}=MaxHealth;
    public int SwordDrills {get;set;}
    public int SpellDrills {get;set;}
    public const int DrillsPerRank=5,DrillLimit=3*DrillsPerRank;
    [System.Text.Json.Serialization.JsonIgnore] public int GuardRange=>40+4*(SwordDrills/DrillsPerRank+SpellDrills/DrillsPerRank);
    public VillageCall? Call {get;set;}
    [System.Text.Json.Serialization.JsonInclude] public long LastHomeDay {get;internal set;}=-1;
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
    public const int ProposalHearts=5,TownHearts=10;
    [System.Text.Json.Serialization.JsonIgnore] public int HeartLimit=>Named?TownHearts:ProposalHearts;
    public int[] Hearts {get;init;}=[0,0];
    internal void GainHeart(int seat)=>Hearts[seat]=Math.Min(HeartLimit,Hearts[seat]+1);
    public int[] NextVisit {get;init;}=[0,0];
    public TownReply[] Replies {get;init;}=[TownReply.None,TownReply.None];
    // Each explorer keeps their last reply for each kind of outing. Old
    // saves and residents without a shared outing have no memory array.
    internal const int Activities=(int)OutingKind.Glowpool+1;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonInclude]
    public OutingMemory?[]? Memories {get;private set;}
    public OutingMemory? Memory(int seat,OutingKind kind)=>seat is 0 or 1 && Enum.IsDefined(kind)
        ?Memories?[seat*Activities+(int)kind]:null;
    internal void Remember(int seat,TownOuting date,int reply){
        Memories??=new OutingMemory?[2*Activities];
        Memories[seat*Activities+(int)date.Kind]=new(date.Day,reply);
    }
}
public sealed record PackedBlock(Cell Offset,Tile Kind,Dictionary<Tile,int>? Stock=null,
    Dictionary<Tile,PartRun[]>? Parts=null,string? Name=null,int Pose=0);

public sealed class Parcel : System.Text.Json.Serialization.IJsonOnDeserializing
{
    // Old saves can be part way through the old construction order. Keep
    // that exact plan until the first successful renovation.
    public bool TierPlan {get;set;}=true;
    public bool AccessPlan {get;set;}=true;
    public bool FinishPlan {get;set;}=true;
    public bool WindPlan {get;set;}=true;
    // A packed mill carries the furnishing positions of its own drawing.
    public static bool UseWindPlan(int design,int? original,bool? version)=>
        design!=VillagePlan.Windmill || original!=design || version!=false;
    [System.Text.Json.Serialization.JsonIgnore] internal bool Relocating {get;init;}
    void System.Text.Json.Serialization.IJsonOnDeserializing.OnDeserializing()=>TierPlan=AccessPlan=FinishPlan=WindPlan=false;
    [System.Text.Json.Serialization.JsonIgnore]
    public int Capacity=>TierPlan && VillagePlan.Workplace(Design)?Math.Min(5,Level+1):2;
    public int Design {get;set;}
    public int Style {get;set;}
    public int Level {get;set;}=1;
    [System.Text.Json.Serialization.JsonInclude] public BuildingAccount Account {get;internal set;}=new();
    [System.Text.Json.Serialization.JsonInclude] public long PackedTreasury {get;internal set;}
    public int PaidWood {get;set;}
    public int PaidStone {get;set;}
    public int PaidDirt {get;set;}
    public Dictionary<Tile,int> Spoil {get;set;}=[];
    public Tenant[] Previous {get;set;}=[];
    public bool MoveIn {get;set;}
    // The owner can work at a different lot. Keep the resident record only
    // in the workplace, available list or moving parcel.
    [System.Text.Json.Serialization.JsonInclude] public Guid? HomeOwner {get;internal set;}
    public bool HomeImprovements {get;set;}
    public bool Furnished {get;set;}
    public List<PackedBlock> Contents {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore]
    public VillagePlan Plan=>VillagePlan.For(Design,Style,Level,TierPlan,AccessPlan,FinishPlan,WindPlan);
    internal bool Valid(){
        if(Design<0 || Design>=VillagePlan.Names.Length || Style is <0 or >2 || Level<1 || Level>(TierPlan?VillagePlan.MaxLevel(Design):3) ||
           Account?.Valid()!=true || PackedTreasury is <0 or >1000000000000000 || PaidWood is <0 or >1000 || PaidStone is <0 or >1000 || Previous==null || Previous.Length>Capacity ||
           Previous.Any(t=>!VillagePlan.ValidTenant(t)) || HomeOwner==Guid.Empty ||
           MoveIn && (Previous.Length!=1 || !Previous[0].Named || HomeOwner!=null && HomeOwner!=Previous[0].Identity) ||
           Contents==null || Contents.Count>512 ||
           Spoil==null || Spoil.Any(e=>!Valley.ValidSpoil(e.Key) || e.Value is <=0 or >100000000))return false;
        foreach(var b in Contents){
            if(b==null || !VillagePlan.Portable(b.Kind) || !Valley.ValidLabel(b.Name) ||
                b.Pose is <0 or >7 || b.Pose!=0 && !ColonyBlocks.Decor(b.Kind) ||
                b.Offset.Y<0 || !Plan.Contains(b.Offset))return false;
            // Before fitted kitchens a packed cabinet had no stock record.
            if(!Valley.StorageBlock(b.Kind) || Valley.Cabinet(b.Kind) && b.Stock==null){
                if(b.Stock!=null || b.Name!=null || b.Parts!=null)return false;
            }else{
                if(b.Stock==null || b.Stock.Count>Valley.ChestSlots ||
                   b.Stock.Any(p=>p.Key is Air or Floor or Letterbox || !Items.Known(p.Key) || p.Value is <=0 or >100000000))return false;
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
    public int SeenBy {get;set;}
    public bool RecruitPaused {get;set;}
    public Parcel Parcel {get;init;}=new();
    public BuildPhase Phase {get;set;}
    public int Completed {get;set;}
    public int Installed {get;set;}
    public List<SiteCut> Grade {get;init;}=[];
    public int Graded {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public int StoneNeeded=>Parcel.Plan.StoneCost+Grade.Skip(Graded).Count(c=>c.After==Cobble);
    [System.Text.Json.Serialization.JsonIgnore] public int DirtNeeded=>Grade.Skip(Graded).Count(c=>c.After==Tile.Dirt);
    public bool Hidden {get;set;}
    public List<Tenant> Staff {get;init;}=[];
    public bool Grow {get;set;}
    public bool Pickup {get;set;}
    public bool Receive {get;set;}=true;
    public bool ShareBread {get;set;}
    [System.Text.Json.Serialization.JsonInclude] public bool ShopChest {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore] public bool HasShop=>Staff.Any(t=>TownShop.For(t.Look)!=null);
    [System.Text.Json.Serialization.JsonInclude] public bool FishingBreaks {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanFish=>Parcel.Design is VillagePlan.Colony+7 or VillagePlan.District+9;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanShareBread=>Parcel.Design-VillagePlan.District is 0 or 2 or 4 or 11 or 12;
    public bool DoorsOpen {get;set;}
    public bool Raids {get;set;}
    public int RaidClock {get;set;}
    public int Recovery {get;set;}
    public int Defences {get;set;}
    public string LastRaid {get;set;}="";
    public bool Admits(VisitorKind kind)=>Phase==BuildPhase.Open && (DoorsOpen || kind!=VisitorKind.Enemy);
    public int WorkTime {get;set;}
    public DrillOrder Training {get;set;}
    public int HomeTime {get;set;}
    public int UpgradeTicks {get;set;}
    public long? UpgradeSample {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public int UpgradeDuration=>Parcel.Level*Wildlife.CycleSeconds*10;
    public Tile FieldSeed {get;set;}
    public int Bed {get;set;}
    public Tile Bake {get;set;}=Bread;
    public bool Editing {get;set;}
    public HashSet<Cell> Openings {get;init;}=[];
    // Gaps in an open building, as offsets from Front; found again after a load.
    [System.Text.Json.Serialization.JsonIgnore] internal HashSet<Cell> Damage {get;}=[];
    [System.Text.Json.Serialization.JsonIgnore] internal bool DamageChecked {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] internal int Calm {get;set;}
    public Tile Smelt {get;set;}=Air;
    // Display the result of the last paid shift on the walk back to the
    // porch. These references carry no inventory and are never saved.
    (Tenant Worker,Tile Item)[]? results;
    internal void ClearResults(){if(results!=null)Array.Clear(results);}
    internal void Finished(Tenant worker,Tile item){
        results??=new (Tenant,Tile)[5];
        int slot=Staff.IndexOf(worker);
        if(slot<0)return;
        if(results[slot].Worker==null)results[slot]=(worker,item);
    }
    internal Tile ResultFor(Tenant worker){
        if(results!=null && WorkTime<3000)
            foreach(var entry in results)if(ReferenceEquals(entry.Worker,worker))return entry.Item;
        return Air;
    }
    // Bolt the crane to the existing headframe. These are plan-local cells,
    // including the three-block porch offset on the two larger sites.
    [System.Text.Json.Serialization.JsonIgnore]
    public Cell? CraneMount {
        get {
            if(Phase!=BuildPhase.Open || Parcel.Level<2)return null;
            return Parcel.Design switch{
                6=>Front+new Cell(-4,Parcel.Plan.Height-1,0),
                VillagePlan.Quarry=>Front+new Cell(-4,8+Parcel.Level,0),
                VillagePlan.Colony+6=>Front+new Cell(6,8,-7),
                VillagePlan.District+8=>Front+new Cell(8,6,-9),
                _=>null
            };
        }
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CraneWorking=>results!=null && results.Any(r=>r.Item is Stone or Tile.Dirt && Staff.Contains(r.Worker));
    public const int FlourThreshold=3;
    public int FlourMisses {get;set;}
    public long Epoch {get;set;}
    public int Owed {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool Awake {get;set;}
    public Cell? From {get;set;}
    public Cell? To {get;set;}
    public Dictionary<Guid,CourierRun>? Deliveries {get;set;}
    internal CourierRun? LegacyRun;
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
    public const int TownHall=Colony+18,CouncilHall=District+20;
    public static bool Hall(int id)=>id is TownHall or CouncilHall;
    public const int TrainingGround=District+30;
    public const int TrainerFarm=District+31,Trainer=13;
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
        ("Reading hall",0),("Apothecary",0),("Training ground",12),("Trainer farm",Trainer)
    ];
    public static readonly string[] Names=catalogue.Select(item=>item.Name).ToArray();
    public static int Suggested(int design)=>catalogue[design].Job;
    public static int Home(int index)=>(index%3) switch{1=>PorchHouse,2=>LoftHouse,_=>0};
    public static bool Residential(int design)=>design is 0 or PorchHouse or LoftHouse or Colony or District or District+2 or District+4;
    public static readonly string[] Roles=["Resident","Farmer","Innkeeper","Smith","Miller","Trader","Quarry worker",
        "Gatherer","Courier","Warehouse","Post office","Builder","Guard","Trainer"];
    public static readonly string[] Styles=["Oak","Birch","Starwood"];
    public static Tile Beam(int style)=>style==1?Birch:style==2?Starwood:Log;
    public static readonly Cell Mail=new(-2,0,0),Sign=new(2,0,0),Store=new(2,0,-2);
    public static bool ValidTenant(Tenant t)=>t!=null && t.Look is >=0 and <Tenant.LookLimit && t.Job>=0 && t.Job<Roles.Length &&
        t.GiftDay is {Length:2} && t.GiftDay.All(n=>n>=-1) &&
        t.ChatDay is {Length:2} && t.ChatDay.All(n=>n>=-1) &&
        t.Till>=0 && (t.ShopShelf==Air || Valley.Grocer(t.Look) && t.ShopShelf==DecorOakBookcase) &&
        (t.Order==null || Valley.Carpenter(t.Look) && t.Order.Valid() && t.Order.Buyer!=t.Identity) &&
        (t.Evenings==null || t.Named && t.Evenings.Length==2 &&
            t.Evenings.All(m=>m==null || m.Day>=0 && m.Friend!=Guid.Empty && m.Friend!=t.Identity)) &&
        (t.Moments==null || t.Named && t.Moments.Length==2*Tenant.MomentCount &&
            t.Moments.All(m=>m is null or {Day:>=0,Reply:0 or 1})) &&
        (!t.Isolated || t.Named) && (t.LastHomeDay==-1 || t.Named && t.LastHomeDay>=0) &&
        t.Conversations is >=0 and <=5 && (t.Lantern==null || t.Lantern.Valid(t)) &&
        (t.Social==null || t.Named && t.Social.Length==2 && t.Social.All(m=>m==null || m.Valid())) &&
        (t.Belongings==null || t.Named && t.Belongings.All(p=>p.Value is >0 and <=100000000 &&
            (p.Key is PaperBookmark || LanternDesign.AddressedTo(p.Key,t.Look) ||
                p.Key==Valley.Favourite(t) || StoryFork.For(t.Look).Accepts(p.Key)))) &&
        (t.Practice==null || t.Named && t.Practice.Valid()) &&
        (t.Keepsake==Air || t.Keepsake==Tenant.Memento(t.Look)) &&
        (TownShop.For(t.Look) is {} shop?shop.ValidStock(t.Merchandise) &&
            (t.Requests==null || t.Requests.Length==2 && t.Requests.All(b=>b!=null && b.Valid(shop))):
            t.Merchandise==null && t.Requests==null) &&
        (t.Friends==null || t.Named && t.Friends.Count<Valley.TownNames.Length &&
            t.Friends.All(p=>p.Key!=Guid.Empty && p.Key!=t.Identity && p.Value is {Bond:>=1 and <=10,Day:>=0} &&
                Enum.IsDefined(p.Value.First) && Enum.IsDefined(p.Value.Recent))) &&
        t.Dye is >=0 and <4 && t.Dates is {Length:2} && t.Dates.All(n=>n is >=0 and <=5) &&
        t.Health is >=0 and <=Tenant.MaxHealth &&
        t.SwordDrills is >=0 and <=Tenant.DrillLimit && t.SpellDrills is >=0 and <=Tenant.DrillLimit &&
        t.Armour is {Length:Tenant.SlotCount} && !t.Armour.Where((item,slot)=>!t.AllowsFitting(slot,item)).Any() &&
        t.Name!=null && Valley.ValidLabel(t.Name) && t.Identity!=Guid.Empty &&
        t.Hearts is {Length:2} && t.Hearts.All(n=>n>=0 && n<=t.HeartLimit) &&
        t.NextVisit is {Length:2} && t.NextVisit.All(n=>n is >=0 and <=60000) &&
        t.Replies is {Length:2} && t.Replies.All(Enum.IsDefined) && DailyQuestion.Valid(t) &&
        (t.Replies[0]!=TownReply.Daily || t.DailyChats?[0]!=null) &&
        (t.Replies[1]!=TownReply.Daily || t.DailyChats?[1]!=null) &&
        (t.Memories==null || t.Named && t.Memories.Length==2*Tenant.Activities &&
            t.Memories.Select((m,i)=>m is null or {Day:>=1,Reply:0 or 1} ||
                m is {Day:>=1,Reply:2} && (OutingKind)(i%Tenant.Activities) is OutingKind.Fishing or OutingKind.Tea).All(ok=>ok));
    public static bool Portable(Tile t)=>ColonyBlocks.Decor(t) || t is Chest or Planks or Birch or Log or Stone or Flagstone or Brick or Glass or Cobble or Shingle or
        Table or HandStone or JoinerBench or Stonecutter or SolderBench or Oven or Forge or Anvil or EtchingTank or CopperRoof or Starwood;
    static readonly Dictionary<(int,int,int,bool,bool,bool,bool),VillagePlan> cache=[];
    public static VillagePlan For(int design,int style,int level,bool tierPlan=true,bool accessPlan=true,bool finishPlan=true,bool windPlan=true){
        bool workplace=tierPlan && Workplace(design);
        bool finish=finishPlan && accessPlan && tierPlan && design<Colony;
        bool wind=windPlan && design==Windmill;
        var key=(design,style,level,workplace,accessPlan && tierPlan,finish,wind);
        lock(cache){
            if(!cache.TryGetValue(key,out var plan))cache[key]=plan=new(design,style,level,workplace,accessPlan && tierPlan,finish,wind);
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
    VillagePlan(int design,int style,int level,bool workplace,bool access,bool finish,bool wind){
        int w=design switch{0=>3,2 or 5=>5,_=>4},d=design switch{0=>5,1 or 2=>9,5=>7,_=>6};
        int h=(design is 1 or 2?5:4)+(level==3?1:0);
        Radius=w+1;Depth=d+1;
        bool tiled=access && design is 1 or 5;
        Tile beam=Beam(style);
        Tile boards=finish?Boards(style):Planks;
        // Keep the original block identities for in-progress builds from older worlds.
        Tile roof=finish?Shingle:style==1?Brick:style==2?CopperRoof:Shingle;
        Tile baseTile=design is 3 or 6?Brick:Flagstone;
        var blocks=new Dictionary<Cell,Tile>();
        void B(int x,int y,int z,Tile tile){
            Cell p=new(x,y,z);blocks[p]=tile;
            if(tile!=CustomBlock)Shapes.Remove(p);
        }
        void Finish(int x,int y,int z,BlockDesign shape){
            Cell p=new(x,y,z);blocks[p]=CustomBlock;Shapes[p]=shape;
        }
        void Frame(int x,int y,int z,string key)=>Finish(x,y,z,ColonyBlocks.Design(new(key,style)));
        void Post(int x,int z,int height){
            for(int y=0;y<height;y++)B(x,y,z,y==0?baseTile:beam);
        }
        if(design>=Colony){
            Styled=true;RestoreGround=Plot(design)!=13;
            var drawing=new ColonyLayout(Plot(design),style,design>=District,workplace?level:1,access,wind);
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
                    blocks[p]=CustomBlock;Shapes[p]=workplace && y==0?WorkplaceStone.Facing(level):ColonyBlocks.Design(new(key,style));
                }
                if(level>=2){Place(0,-1,"C");Place(1,-1,"pole");Place(2,-1,"pole");Place(3,-1,"peg");}
                if(workplace && level>=2){
                    var flag=new Cell(x,2,0);
                    blocks[flag]=CustomBlock;Shapes[flag]=WorkplaceStone.Mark(level);
                }
                if(level>=3){Place(4,-1,"elbow");Place(4,0,"hook");Place(3,0,"light");}
            }
            Radius=blocks.Keys.Concat(Sweep).Concat(Furniture.Select(e=>e.Key)).Max(p=>Math.Abs(p.X));
            Depth=-blocks.Keys.Concat(Furniture.Select(e=>e.Key)).Min(p=>p.Z);
            if(workplace){
                Radius=Math.Max(5,Radius);
                for(int i=0;i<level-1;i++)B(BenchX[i],0,-1,Bench(design,i));
            }
        }else if(design>=PorchHouse){
            (Radius,Depth)=ColonyHouse(design,level,beam,roof,blocks,access,style,finish);
        }else if(design is Quarry or Mine){
            // A small headframe, winding drum, cribbing and two open work bays.
            Depth=design==Mine?12:6;
            foreach(int s in new[]{-1,1}){
                for(int z=-1;z>=-6;z--){
                    B(4*s,0,z,Brick);
                    if(finish && level>1)Frame(4*s,1,z,"brick");
                    else B(4*s,1,z,level>1?TimberFrame:boards);
                    B(3*s,4,z,beam);
                    if(z is -1 or -4 or -6){
                        Post(3*s,z,5);Post(2*s,z,4);
                        // Carry the side bays on the inner posts and outer wall,
                        // leaving a clear aisle past the table and supply chest.
                        if(access && z!=-6)for(int y=0;y<3;y++)blocks.Remove(new(3*s,y,z));
                    }
                }
                for(int i=0;i<4;i++)for(int z=-6;z<=0;z++)B((i+1)*s,6-i/2,z,roof);
                B(s*2,3,0,beam);B(s*3,3,0,Flagstone);
            }
            for(int z=-6;z<=0;z++){
                if(finish)Frame(0,6,z,"ridge");
                else B(0,6,z,beam);
            }
            for(int x=-3;x<=3;x++)foreach(int z in new[]{-1,-4,-6})B(x,4,z,beam);
            for(int x=-2;x<=2;x++)B(x,5,-1,x==0?ShopWindow:TimberFrame);
            if(design==Quarry){
                Post(-4,0,8+level);Post(-3,-3,8+level);
                if(access)for(int y=0;y<3;y++)blocks.Remove(new(-2,y,-4));
                for(int x=-4;x<=1;x++)B(x,8+level,0,beam);
                for(int i=0;i<3;i++)B(1,7+level-i,0,Flagstone);
                for(int x=-2;x<=2;x++)for(int y=0;y<4;y++)B(x,y,-6,Brick);
                // Raised lip and descending steps suggest the cutting without excavating a pit.
                for(int x=-1;x<=1;x++)for(int z=-3;z<=-1;z++)
                    for(int y=0;y<=(z==-2?1:0);y++)B(x,y,z,y==0?Cobble:Flagstone);
                for(int x=-1;x<=1;x++)B(x,4,-1,beam);
                for(int x=-1;x<=1;x++)blocks.Remove(new(x,4,-2));
                if(access)for(int x=-1;x<=1;x++){
                    // A level crest between the two ramps keeps the quarry walk reversible.
                    foreach(var (z,turn) in new[]{(-1,0),(-3,2)}){
                        Cell p=new(x,0,z);
                        blocks[p]=CustomBlock;Shapes[p]=ColonyBlocks.Design(new("stoneStep",0,turn));
                    }
                    blocks.Remove(new(x,1,-2));
                }
            }else{
                // Three-wide decline with four blocks of headroom and branching galleries.
                for(int z=-3;z>=-12;z--){
                    int floor=Math.Max(-6,z+2);
                    if(access && z>=-8)for(int x=-1;x<=1;x++){
                        Cell p=new(x,floor,z);
                        blocks[p]=CustomBlock;Shapes[p]=ColonyBlocks.Design(new("stoneStep",0,2));
                    }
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
        int deck=access && design is 0 or 1?3+design:h-1;
        if(access && (design==2 || level==3))h+=2;
        for(int z=-d;z<=-1;z++)for(int x=-w;x<=w;x++){
            bool edge=Math.Abs(x)==w,front=z==-1;
            if(!edge && !front && z!=-d)continue;
            bool post=edge?(front || z==-d || z%3==0):Math.Abs(x)==1;
            for(int y=0;y<h;y++){
                Tile t=y==0?baseTile:y==h-1 || post?beam:y==1?ShopWindow:level>=2?TimberFrame:boards;
                if(front && (x==0 || design==1 && Math.Abs(x)<2) && y<3)continue;
                if(design==5 && front && Math.Abs(x)>1 && !edge && y is 1 or 2)continue;
                if(tiled && y>0 && (post || y==h-1 || front && design==1 && Math.Abs(x)==2))Frame(x,y,z,"D");
                else if(tiled && y>1 && !post)Frame(x,y,z,design==1?"E":"H");
                else B(x,y,z,t);
            }
        }
        int ridge=h+w;
        for(int x=-w-1;x<=w+1;x++){
            int top=ridge-Math.Abs(x);
            if(tiled){
                for(int z=-d-1;z<=0;z++)Finish(x,top,z,WorkplaceStone.Roof(x));
                foreach(int z in new[]{-1,-d})for(int y=h;y<top;y++){
                    if(y==h+1 && x==0)B(x,y,z,ShopWindow);
                    else Frame(x,y,z,y==top-1 || x==0 || Math.Abs(x)==2 && y<=h+1?"D":
                        y==h && Math.Abs(x)==1?x<0?"braceL":"braceR":design==1?"E":"H");
                }
                continue;
            }
            for(int z=-d-1;z<=0;z++){
                if(finish && x==0)Frame(x,top,z,"ridge");
                else B(x,top,z,x==0?beam:roof);
            }
            foreach(int z in new[]{-1,-d})for(int y=h;y<top;y++)
                B(x,y,z,x==0 && y==h+1?ShopWindow:Math.Abs(x)==top-y?beam:TimberFrame);
        }
        if(design is 0 or 2 or 3){
            for(int y=0;y<=ridge;y++)B(w-1,y,-d+1,y==ridge-1?Flagstone:Brick);
            B(w-1,ridge+1,-d+1,Flagstone);
        }
        if(design==1){
            if(tiled){
                for(int x=-3;x<=3;x++)Frame(x,h-1,0,"D");
                foreach(int x in new[]{-3,3}){
                    B(x,0,0,Flagstone);
                    for(int y=1;y<h-1;y++)Frame(x,y,0,"D");
                }
                for(int x=-3;x<=3;x++)Frame(x,h,0,"tile");
            }else{
                for(int x=-2;x<=2;x++)B(x,h,0,beam);
                Post(-3,0,4);Post(3,0,4);B(0,h+1,0,Shingle);
            }
            if(!access || level<3)
                for(int z=-d+1;z<-d+4;z++)for(int x=-w+1;x<w;x++)B(x,3,z,Planks);
            if(access && level<3)StraightFlight(blocks,style,-2,-7,4);
        }
        if(design==2 || level==3){
            for(int z=-d+1;z<=-2;z++)for(int x=-w+1;x<w;x++)
                if(access || x!=1 || z<=-5)B(x,deck,z,Planks);
            if(access){
                if(design is 0 or 2 or 3)
                    for(int y=deck;y<=deck+2;y++)B(w-1,y,-d+1,Brick);
                if(design==0){
                    CottageStair(blocks,style);
                    B(2,0,-3,Brick);
                }
                else StraightFlight(blocks,style,-(deck+1)/2,2-d,deck+1);
            }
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
        if(design is 2 or 5 || level>=2 && !(tiled && design==1)){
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
        if(finish)FinishTimber(blocks,style);
        if(access && !Styled){
            // Use milled posts in the frame. Raw logs belong in the supply chest.
            foreach(var p in blocks.Where(b=>b.Value==beam).Select(b=>b.Key).ToArray())
                Frame(p.X,p.Y,p.Z,"D");
        }
        blocks.Remove(Mail);blocks.Remove(Sign);blocks.Remove(Store);
        B(-2,0,-2,Table);
        Blocks=blocks;Steps=blocks.OrderBy(b=>b.Value==Table?0:1).ThenBy(b=>b.Key.Y).ThenBy(b=>b.Key.Z).ThenBy(b=>b.Key.X).ToArray();
        Height=Steps.Max(s=>s.Key.Y)+1;
        if(wind)Height=Math.Max(Height,Sweep.Max(p=>p.Y)+1);
        if(Styled){
            int rock=Shapes.Values.Count(v=>ColonyBlocks.Stonework(v));
            Timber=(Steps.Length-rock+Furniture.Count*4+5)/6;
            StoneCost=(rock+2)/3+4+(workplace?8*(level-1):0);
            return;
        }
        // Charge for shaped roofing at the colony stone rate. Original plans retain their exact bills.
        int stoneParts=finish?Shapes.Values.Count(ColonyBlocks.Stonework):0;
        Timber=(Steps.Length-stoneParts+5)/6;
        StoneCost=(Steps.Count(b=>b.Value is Flagstone or Brick or Cobble)+1)/2+(stoneParts+2)/3+4;
    }
}
