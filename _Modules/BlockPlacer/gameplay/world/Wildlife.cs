using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Gameplay;

public enum Species { Fox, Rabbit, Ferret, Squirrel, Chicken, Duck, Crab, CrestRunner,
    Compy, Raptor, ThreeHorn, ClubTail, PlateBack, CrestGrazer, SailBack, SkyBeak, LongNeck, MothMouse, Prowler, Drake, GiantCrab, Cerbear, Golem, Harpy, Siren, Tyrannosaur, Lamia, Centaur, Arachne, Wolfkin,
    Stag, Goat, Panda, Lynx, Otter, Cinderbell, Ribbonkite,
    Raccoon, Skunk, Badger, Beaver, Moose, Zebra, Elephant, Toucan, Owl, Puffin, BlueJay, Flamingo, Alligator, Monitor,
    Boar, Wolf, Leopard, Grizzly, Bison, Mammoth, Pachy }
public enum Behaviour { Wild, Stored, Follow, Sit, Wander, Display }
public sealed record Breed(string Name,int Mass,int Resistance,int Health,float Height,float Radius,float Speed,Tile Trophy,Tile Coat,int Meat,float GlideSpeed=0);
public sealed record Crystal(string Name,int Power,string Colour,int Sparks);
public sealed partial class Animal
{
    public required long Id {get;init;}
    public required Species Kind {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public CoatPalette Palette {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public CoatPalette? SecondPalette {get;init;}
    [JsonIgnore] public CoatPair Coat=>new(Palette,SecondPalette??Palette);
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long BreedAfter {get;set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Young {get;internal set;}
    public required Vector3 Feet {get;set;}
    public float Heading {get;set;}
    public int Health {get;set;}
    public string Name {get;set;}="";
    public int Owner {get;set;}=-1;
    public Behaviour Mode {get;set;}
    public Tile Soul {get;set;}
    public Cell? Stand {get;set;}
    [JsonIgnore] public bool Mutated {get;internal set;}
    // Absent in older saves: surface animals still use the world's default.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public bool? NativeCrystal {get;init;}
    [JsonIgnore] public Breed Form=>Young?Wildlife.YoungForm(Kind,Mutated):Wildlife.FormOf(Kind,Mutated);
    [JsonIgnore] public Vector3 Centre=>Feet+Vector3.UnitY*(Form.Height*.5f);
    [JsonIgnore] public bool Out=>!Hidden && Mode is not (Behaviour.Stored or Behaviour.Display);
    [JsonIgnore] public float Stride {get;internal set;}
    [JsonIgnore] public bool Walking {get;internal set;}
    internal float Decision,Moving;
    internal bool Hidden,Retreat;
    public Vector3 Home {get;set;}
}

// Only changes to the seeded population, including every caught animal, enter the save.
// A crystal in the roster owns one animal. The stand references that same record.
public sealed partial class Wildlife(bool crystal=false)
{
    public static readonly IReadOnlyDictionary<Species,Breed> Breeds=new Dictionary<Species,Breed>{
        [Compy]=new("Compy",1,1,3,0.76f,0.25f,2.2f,CompySkull,Feather,1),
        [Tyrannosaur]=new("Tyrannosaur",9,3,28,5.85f,1.36f,1.78f,TyrantSkull,Bone,8),
        [Raptor]=new("Feathered raptor",5,2,11,4.95f,0.94f,2.6f,RaptorSkull,Feather,3),
        [ThreeHorn]=new("Triceratops",9,3,23,3.65f,1.1f,1f,ThreeHornSkull,Bone,6),
        [ClubTail]=new("Ankylosaurus",8,3,22,2.38f,1.03f,0.87f,ClubTailSkull,Carapace,5),
        [PlateBack]=new("Stegosaurus",8,2,19,4.18f,1.05f,1.02f,PlateBackSkull,Bone,5),
        [CrestGrazer]=new("Parasaurolophus",6,2,15,4.57f,0.82f,1.35f,CrestGrazerSkull,Bone,4),
        [SailBack]=new("Spinosaurus",9,3,22,5.36f,1.06f,1.45f,SailBackSkull,Bone,6),
        [SkyBeak]=new("Pteranodon",3,1,6,2.06f,0.55f,1.52f,SkyBeakSkull,Feather,2,1.1f),
        [LongNeck]=new("Apatosaurus",10,2,26,8.3f,1.39f,0.85f,LongNeckSkull,Bone,7),
        [MothMouse]=new("Moth mouse",1,0,3,0.53f,0.29f,1.65f,MothMouseSkull,Fur,1,2f),
        [Prowler]=new("Sixfoot prowler",7,3,16,1.3f,0.53f,2.24f,ProwlerSkull,Fur,4),
        [Drake]=new("River drake",7,2,15,2.35f,0.74f,1.8f,DrakeSkull,Shell,4,1.55f),
        [GiantCrab]=new("Giant crab",6,3,15,2.22f,1.03f,1.12f,GiantClaw,Carapace,3),
        [Cerbear]=new("Cerbear",8,3,18,1.8f,0.61f,1.13f,CerbearHorn,Fur,4),
        [Golem]=new("Basalt golem",9,3,24,3.85f,1.02f,0.78f,GolemCore,CoalPiece,0),
        [Lamia]=new("Lamia",5,2,13,2.05f,.53f,1.63f,LamiaScale,Shell,0),
        [Centaur]=new("Centaur",7,2,19,2.78f,.72f,2.5f,CentaurBraid,Fur,0),
        [Arachne]=new("Arachne",6,3,17,2.28f,.83f,1.96f,SilkSpool,Carapace,0),
        [Wolfkin]=new("Wolfkin",4,2,11,1.98f,.43f,2.1f,WolfTuft,Fur,0),
        [Harpy]=new("Harpy",4,2,10,1.88f,0.44f,1.48f,HarpyPlume,Feather,0,1.25f),
        [Siren]=new("Siren",4,2,10,1.56f,0.42f,1.28f,SirenFin,Shell,0),
        [Stag]=new("Orchard stag",6,2,13,2.48f,.56f,1.88f,StagSkull,Fur,4),
        [Goat]=new("Cliff goat",4,1,9,1.49f,.42f,1.54f,GoatSkull,Fur,3),
        [Panda]=new("Red panda",2,1,6,.78f,.35f,1.23f,PandaSkull,Fur,1),
        [Lynx]=new("Highland lynx",4,2,11,1.19f,.45f,2.13f,LynxSkull,Fur,2),
        [Otter]=new("River otter",2,1,5,.46f,.28f,1.62f,OtterSkull,Fur,1),
        [Raccoon]=new("Raccoon",2,1,6,.72f,.32f,1.4f,RaccoonSkull,Fur,1),
        [Skunk]=new("Striped skunk",2,1,5,.77f,.31f,1.23f,SkunkSkull,Fur,1),
        [Badger]=new("Honey badger",3,2,9,.69f,.34f,1.53f,BadgerSkull,Fur,2),
        [Beaver]=new("Beaver",3,1,7,.71f,.37f,1.09f,BeaverSkull,Fur,2),
        [Moose]=new("Moose",7,2,17,2.95f,.71f,1.76f,MooseSkull,Fur,5),
        [Zebra]=new("Plains zebra",5,2,12,1.94f,.57f,2.17f,ZebraSkull,Fur,4),
        [Elephant]=new("Savanna elephant",9,3,26,3.55f,.99f,1.15f,ElephantSkull,Fur,8),
        [Toucan]=new("Toucan",1,1,4,.57f,.24f,1.29f,ToucanSkull,Feather,1,1.42f),
        [Owl]=new("Eagle owl",2,1,5,.73f,.32f,1.13f,OwlSkull,Feather,1,1.06f),
        [Puffin]=new("Puffin",1,1,3,.44f,.24f,1.06f,PuffinSkull,Feather,1,1.72f),
        [BlueJay]=new("Blue jay",1,0,3,.39f,.21f,1.32f,BlueJaySkull,Feather,1,1.25f),
        [Flamingo]=new("Flamingo",3,1,7,1.64f,.35f,1.17f,FlamingoSkull,Feather,2,1.56f),
        [Alligator]=new("Alligator",6,2,15,.87f,.62f,1.27f,AlligatorSkull,Shell,4),
        [Species.Monitor]=new("Komodo dragon",4,2,11,.77f,.48f,1.43f,MonitorSkull,Shell,3),
        [Boar]=new("Wild boar",4,2,11,1.21f,.48f,1.68f,BoarSkull,Fur,4),
        [Wolf]=new("Grey wolf",4,2,10,1.21f,.40f,2.18f,WolfSkull,Fur,2),
        [Leopard]=new("Snow leopard",4,2,12,1.04f,.42f,2.32f,LeopardSkull,Fur,2),
        [Grizzly]=new("Grizzly bear",8,3,21,1.63f,.66f,1.53f,GrizzlySkull,Fur,5),
        [Bison]=new("Plains bison",8,3,20,2.04f,.73f,1.42f,BisonSkull,Fur,6),
        [Mammoth]=new("Woolly mammoth",9,3,29,3.91f,1.05f,1.04f,MammothSkull,Fur,8),
        [Pachy]=new("Pachycephalosaurus",6,2,15,2.15f,.57f,1.95f,PachySkull,Bone,4),
        [Cinderbell]=new("Cinderbell",6,2,16,1.41f,.64f,1.55f,BellSkull,Shell,4,1.86f),
        [Ribbonkite]=new("Ribbonkite",5,2,12,2.03f,.52f,1.93f,KiteSkull,Shell,3,1.16f),
        [Fox]=new("Red fox",2,1,6,.94f,.43f,1.5f,FoxSkull,Fur,2),
        [Rabbit]=new("Cottontail",1,0,3,.65f,.29f,1.3f,RabbitSkull,Fur,1),
        [Ferret]=new("Ferret",1,1,3,.46f,.3f,1.6f,FerretSkull,Fur,1),
        [Squirrel]=new("Red squirrel",1,0,2,.48f,.24f,1.7f,SquirrelSkull,Fur,1),
        [Chicken]=new("Chicken",2,0,4,.65f,.31f,1,ChickenSkull,Feather,1,GlideSpeed:1.65f),
        [Duck]=new("Mallard",2,0,4,.58f,.33f,1.1f,DuckSkull,Feather,1),
        [CrestRunner]=new("Crest runner",5,2,9,1.18f,.49f,2.1f,RunnerSkull,Feather,3),
        [Crab]=new("Shore crab",1,1,3,.32f,.31f,.9f,Carapace,Shell,1)
    };
    public static readonly IReadOnlyDictionary<Tile,Crystal> Crystals=new Dictionary<Tile,Crystal>{
        [SoulCrystal]=new("Soul crystal",2,"85B1C6",8),
        [BlueCrystal]=new("Bright soul crystal",4,"32DBFF",16),
        [RadiantCrystal]=new("Radiant soul crystal",12,"80FFFF",28)
    };
    public static Tile Required(Breed breed)=>Crystals.First(p=>p.Value.Power>=breed.Mass+breed.Resistance).Key;
    // KilledIds and KilledDays: each wild kill and the in-game day of it, so its spot is filled again on a later day.
    public sealed record Archive(long[] Removed,Animal[] Kept,double Time=0,long ActiveTicks=0,long[]? KilledIds=null,long[]? KilledDays=null);
    readonly HashSet<long> removed=[];
    readonly Dictionary<long,long> killedOn=[];
    readonly Dictionary<long,Animal> kept=[];
    readonly Dictionary<(int X,int Z,Band Band),List<Animal>> groups=[];
    readonly List<Animal> active=[];
    public IReadOnlyList<Animal> Nearby=>active;
    public IEnumerable<Animal> Tames(int seat)=>kept.Values.Where(a=>a.Owner==seat);
    public Animal? Displayed(Cell cell)=>kept.Values.FirstOrDefault(a=>a.Stand==cell);
    public bool Occupied(Cell cell)=>active.Any(a=>a.Out &&
        cell.Y<a.Feet.Y+a.Form.Height && cell.Y+1>a.Feet.Y &&
        Math.Abs(cell.X+.5f-a.Feet.X)<a.Form.Radius+.5f && Math.Abs(cell.Z+.5f-a.Feet.Z)<a.Form.Radius+.5f);
    public Archive Save()=>new(removed.ToArray(),kept.Values.ToArray(),Time,activeTicks,killedOn.Keys.ToArray(),killedOn.Values.ToArray());
    internal void Restore(Valley land,Archive? archive){
        if(archive==null)return;
        if(archive.Removed==null || archive.Kept==null)throw new InvalidDataException("Invalid wildlife");
        if(archive.Time is not (>=0 and <CycleSeconds))throw new InvalidDataException("Invalid world time");
        if(archive.ActiveTicks is <0 or >long.MaxValue/2)throw new InvalidDataException("Invalid wildlife clock");
        activeTicks=archive.ActiveTicks;
        Time=archive.Time;
        removed.UnionWith(archive.Removed);
        if(archive.KilledIds!=null && archive.KilledDays?.Length==archive.KilledIds.Length)
            for(int i=0;i<archive.KilledIds.Length;i++)
                if(removed.Contains(archive.KilledIds[i]) && archive.KilledDays[i]>=0)killedOn[archive.KilledIds[i]]=archive.KilledDays[i];
        var stands=new HashSet<Cell>();
        foreach(var a in archive.Kept){
            if(a!=null)a.Mutated=a.NativeCrystal??crystal;
            if(a==null || !removed.Contains(a.Id) || !kept.TryAdd(a.Id,a) || !Breeds.ContainsKey(a.Kind) ||
                !Enum.IsDefined(a.Mode) || !Enum.IsDefined(a.Palette) ||
                a.SecondPalette is CoatPalette other && (!Enum.IsDefined(other) || other<=a.Palette) ||
                a.BreedAfter<0 || a.BreedAfter>activeTicks+CycleSeconds*10 || a.Owner is <-1 or >1 || (a.Mode==Behaviour.Wild)!=(a.Owner<0) ||
                (a.Mode==Behaviour.Display)!=a.Stand.HasValue ||
                a.Stand is Cell stand && (!stands.Add(stand) || land.Block(stand)!=Pedestal) ||
                a.Name is not {Length:>0 and <=24} || a.Health<1 || a.Health>a.MaxHealth ||
                (a.Runes & ~(Rune.Vitality|Rune.Stride))!=0 || a.Owner<0 && (a.Runes!=Rune.None || a.Fed || a.HasTreat) ||
                !float.IsFinite(a.Feet.X+a.Feet.Y+a.Feet.Z+a.Heading) || !Valley.Inside(Cell.At(a.Feet)) ||
                (a.Owner==-1?a.Soul!=Air:!Crystals.TryGetValue(a.Soul,out var tier) || tier.Power<a.Form.Mass+a.Form.Resistance))
                throw new InvalidDataException("Invalid animal");
            if(a.Home==default || !Valley.Inside(Cell.At(a.Home)))a.Home=a.Feet;
        }
    }
    static bool Clear(Tile t)=>t is Air or Litter or Tuft or Flower or Mushrooms or GlowFern or Lightvine;
    static bool Ground(Tile t)=>t is Grass or Snow or Sand or ClayBank or Dirt;
    static bool Free(Valley land,int x,int y,int z)=>Valley.Inside(new(x,y,z)) && Clear(land.Block(x,y,z));
    static bool Nest(Valley land,int x,int z,Species kind,out Vector3 feet){
        if(land.Flat){feet=default;return false;}
        int top=land.Top(x,z);
        feet=new(x+.5f,top+1,z+.5f);
        var floor=land.Block(x,top,z);
        if(!Ground(floor) || !Free(land,x,top+1,z))return false;
        if(ShoreKind(kind)){
            if(top>RiverProfile.Sea+(kind is Crab or Duck?1:2))return false;
            if(kind==Crab && floor is not (Sand or ClayBank))return false;
            for(int d=1;d<=3;d++)
                if(land.Block(x+d,RiverProfile.Sea,z)==Water || land.Block(x-d,RiverProfile.Sea,z)==Water ||
                   land.Block(x,RiverProfile.Sea,z+d)==Water || land.Block(x,RiverProfile.Sea,z-d)==Water)return true;
            return false;
        }
        return floor==Grass || floor==Snow && kind is Fox or Rabbit;
    }
    static readonly Species[] meadow=[Rabbit,Chicken,Squirrel,Ferret,Rabbit,Chicken];
    // Use a separate stream per spawn slot. Moving, choosing another valid
    // nest, or changing the number of siblings cannot change an existing coat.
    static CoatPalette CoatFor(Valley land,int cx,int slot,int cz){
        double roll=land.Profile.Hash(cx,slot,cz,572981);
        return roll switch{<.40=>CoatPalette.Original,<.60=>CoatPalette.Warm,
            <.80=>CoatPalette.Cool,_=>CoatPalette.Muted};
    }
    List<Animal> Populate(Valley land,int cx,int cz){
        List<Animal> animals=[];
        bool start=(cx,cz)==firstChunk;
        bool beyondStart=firstChunk is { } spawn && (Math.Abs(cx-spawn.X)>1 || Math.Abs(cz-spawn.Z)>1);
        // Owner (row 119): a wild animal not tamed lasts one in-game day. Beyond the start area each day rolls its own
        // families, so an area left and come back to on a later day has new ones; a wild kill's spot is free again then.
        long day=beyondStart?land.MarketDay:0;
        int daySalt=(int)(day%100000)*7919;
        double Roll(int n)=>land.Profile.Hash(cx,n,cz,90311+daySalt);
        // Independent site rolls keep some meadows and banks quiet. Retain each
        // family's old ID range so reduced density cannot duplicate a saved catch.
        // core: the leader stands in the chunk's 4 by 4 corner nearest its 32-block patch's centre, so families of
        // neighbouring patches stand about 25 to 40 blocks apart.
        void Family(int group,Species kind,int count,int startIndex=0,bool core=false){
            int firstX=0,firstZ=0;
            var form=FormOf(kind,crystal);
            for(int member=0;member<count;member++){
                int n=10000*group+(startIndex+member)*200;
                long id=((((long)cx&0xfffffff)<<28)|((long)cz&0xfffffff))*32+group*8+startIndex+member+1;
                for(int i=0;i<40;i++){
                    int x=member==0?cx*16+(core?((cx&1)==0?12:0)+(int)(Roll(n+i*2)*4):(int)(Roll(n+i*2)*16)):firstX+(int)(Roll(n+i*2)*7)-3;
                    int z=member==0?cz*16+(core?((cz&1)==0?12:0)+(int)(Roll(n+i*2+1)*4):(int)(Roll(n+i*2+1)*16)):firstZ+(int)(Roll(n+i*2+1)*7)-3;
                    // A big one never lands inside another: bodies a block apart at least.
                    if((x>>4)!=cx || (z>>4)!=cz || !Nest(land,x,z,kind,out var pos) || !Fits(land,pos,form) ||
                       animals.Any(a=>Vector3.DistanceSquared(a.Feet,pos)<MathF.Max(a.Form.Radius>.5 || form.Radius>.5?8:2,
                           MathF.Pow(a.Form.Radius+form.Radius+1,2))))continue;
                    if(member==0){firstX=x;firstZ=z;}
                    animals.Add(new(){Id=id,Kind=kind,Feet=pos,Home=pos,Mutated=crystal,Health=FormOf(kind,crystal).Health,Name=FormOf(kind,crystal).Name,
                        Palette=CoatFor(land,cx,group*8+startIndex+member,cz),Heading=(float)Roll(n+89)*MathF.Tau,Decision=(float)Roll(n+94)*3});
                    break;
                }
                if(member==0 && !animals.Any(a=>a.Id==id))break;
            }
        }
        // Owner (row 119): families 25 to 50 blocks or more apart, small groups, rarer kinds rarer. One family at most per
        // 32-block patch, in one of its four chunks chosen by the patch's seed, and three patches in ten left empty. Each
        // kind keeps its old ID group (the everyday ones 0, 1 and 2, the rest 3), so a saved catch is never duplicated.
        int px=cx>>1,pz=cz>>1;
        double Patch(int n)=>land.Profile.Hash(px,n,pz,57719+daySalt);
        int host=(int)(Patch(1)*4);
        if(beyondStart && (cx&1)==(host&1) && (cz&1)==(host>>1) && Patch(2)<.7){
            var family=Encounter(land,cx,cz,Patch(3),Patch(4));
            int size=family.Low+(int)(Patch(5)*(family.High-family.Low+1));
            int group=family.Kind switch{Fox=>1,Duck or Crab=>2,Rabbit or Chicken or Squirrel or Ferret=>0,_=>3};
            Family(group,family.Kind,size,group==3?2:0,true);
        }
        // The start area (its chunk and the eight round it) keeps its everyday animals as before: the lone fox, a few small
        // meadow groups and the shore's ducks and crabs.
        if(!beyondStart){
            if(Roll(726)<.36)Family(0,meadow[(int)(Roll(710)*meadow.Length)],2+(Roll(712)<.22?1:0));
            if(start)Family(1,Fox,1);
            if(Roll(743)<.35)Family(2,Roll(715)<.5?Duck:Crab,2+(Roll(716)<.4?1:0));
            if(crystal && start)Family(3,CrestRunner,2);
        }
        animals.RemoveAll(a=>removed.Contains(a.Id) && !(killedOn.TryGetValue(a.Id,out long killed) && killed<day && !kept.ContainsKey(a.Id)));
        return animals;
    }
    (int X,int Z)? firstChunk;
    (int X,int Z)? centre;
    (int X,int Z,Band Band)? secondCentre;
    public void Survey(Valley land,Vector3 feet,Vector3? other=null){
        var cell=Cell.At(feet);
        var here=cell.Chunk;
        var band=BandAt(land,cell);
        (int X,int Z,Band Band)? second=null;
        if(other is {} p){
            var guest=Cell.At(p);
            second=(guest.Chunk.X,guest.Chunk.Z,BandAt(land,guest));
        }
        if(here==centre && surveyed==band && second==secondCentre)return;
        secondCentre=second;
        surveyed=band;
        if(band==Band.Surface || second?.Band==Band.Surface)firstChunk??=Cell.At(land.Start()).Chunk;
        centre=here;
        active.Clear();
        bool First(int x,int z,Band b)=>b==band && Math.Abs(x-here.X)<=1 && Math.Abs(z-here.Z)<=1;
        foreach(var key in groups.Keys){
            if(First(key.X,key.Z,key.Band))continue;
            if(second is not {} s || key.Band!=s.Band || Math.Abs(key.X-s.X)>1 || Math.Abs(key.Z-s.Z)>1)groups.Remove(key);
        }
        void Include(int cx,int cz,Band b,bool skipShared){
            if(b==Band.Rock)return;
            for(int z=cz-1;z<=cz+1;z++)for(int x=cx-1;x<=cx+1;x++){
                if(skipShared && First(x,z,b))continue;
                if(!groups.TryGetValue((x,z,b),out var list))groups[(x,z,b)]=list=b==Band.Surface
                    ?Populate(land,x,z):CaveFamily(land,x,z,b==Band.Slope);
                active.AddRange(list);
            }
        }
        Include(here.X,here.Z,band,false);
        if(second is {} next)Include(next.X,next.Z,next.Band,true);
        foreach(var a in kept.Values)
            if(a.Owner>=0 || Vector3.DistanceSquared(a.Feet,feet)<36*36 ||
                other is {} guest && Vector3.DistanceSquared(a.Feet,guest)<36*36)active.Add(a);
        if(crystal)SetHabitats(land);
    }
    static bool Walkable(Valley land,Vector3 pos,Breed form,out float y,bool swim=false){
        var c=Cell.At(pos);
        for(int d=1;d>=-1;d--){
            int h=c.Y+d;
            var below=land.Block(c.X,h-1,c.Z);
            if(!(Valley.Solid(below) || swim && below==Water) ||
                Forest.Crown(below) || Forest.Trunk(below) || below is StarLeaves or Starwood or GlowCap or GlowGills or GlowRim or GlowStem or Leaves or Aspen or Log or Birch or Chest or Pedestal || Valley.Station(below))continue;
            if(Fits(land,pos with {Y=h},form) && (d<=0 || Free(land,c.X,h+1,c.Z))){y=h;return true;}
        }
        y=0;return false;
    }
    bool Landing(Valley land,ExplorerState p,Animal a,out Vector3 target){
        var origin=Cell.At(p.Feet);
        for(int r=1;r<=3;r++)for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
            target=new(origin.X+x+.5f,origin.Y,origin.Z+z+.5f);
            if(!Walkable(land,target,a.Form,out var y))continue;
            target.Y=y;
            float clearance=a.Form.Radius+.4f;
            if(Math.Abs(target.X-p.Feet.X)<clearance && Math.Abs(target.Z-p.Feet.Z)<clearance)continue;
            if(!p.Touches(Cell.At(target)) && !Occupied(Cell.At(target)))return true;
        }
        target=default;return false;
    }
    // Shared 10 Hz simulation. Distant families get one turn in four.
    int turn;
    public void Advance(Valley land,ExplorerState p,int seat,ExplorerState? other=null){
        Survey(land,p.Feet,other?.Feet);
        bool wasNight=Night;
        if(crystal){
            Time=(Time+.1)%CycleSeconds;
            if(wasNight!=Night)SetHabitats(land,true);
        }
        activeTicks++;
        if(activeTicks%10==0)land.CollectRain();
        turn++;
        var first=p;int firstSeat=seat;
        foreach(var a in active){
            if(other!=null){
                bool guest=a.Owner>=0?a.Owner!=firstSeat:
                    Vector3.DistanceSquared(other.Feet,a.Feet)<Vector3.DistanceSquared(first.Feet,a.Feet);
                p=guest?other:first;seat=guest?1-firstSeat:firstSeat;
            }
            // Only recheck an obstructed youngster once per active second.
            if(a.Young && activeTicks>=a.BreedAfter && (activeTicks==a.BreedAfter || activeTicks%10==a.Id%10) &&
                (!a.Out || Vector3.DistanceSquared(p.Feet,a.Feet)<28*28 && !a.Falling && a.Climb==null &&
                 ClearFlight(land,a.Feet,FormOf(a.Kind,a.Mutated),p)))a.Young=false;
            if(crystal && a.Owner<0 && a.Home.Y>=0){
                if(a.Route!=null || a.Descending || a.Surfacing){Travel(land,a,Night);continue;}
                if(!Night || a.Retreat)continue;
            }
            if(!a.Out)continue;
            float distance=Vector3.DistanceSquared(p.Feet,a.Feet);
            bool following=a.Mode==Behaviour.Follow && a.Owner==seat;
            if(distance>28*28){a.Walking=false;continue;}
            // Gravity and an active climb keep their 10 Hz clock even when distant
            // decisions are staggered. Only an explicit Call can relocate a follower.
            if(VerticalMove(land,a,p))continue;
            bool far=distance>12*12;
            if(far && ((turn+a.Id)&3)!=0)continue;
            float dt=far?.4f:.1f;
            a.Walking=false;
            if(a.Mode==Behaviour.Sit)continue;
            if(following){
                if(distance<2.3f)continue;
                var to=p.Feet-a.Feet;
                a.Heading=MathF.Atan2(to.X,to.Z);
            }else{
                if(a.Response==Reaction.Interested && !OffersMeal(p,a)){
                    a.Forget();a.Moving=0;a.Decision=.55f;
                }
                a.Decision-=dt;
                if(a.Decision<=0){
                    var home=a.Home-a.Feet;
                    a.Heading=home.LengthSquared()>25?MathF.Atan2(home.X,home.Z):Random.Shared.NextSingle()*MathF.Tau;
                    a.Moving=.6f+Random.Shared.NextSingle()*1.8f;
                    a.Decision=a.Moving+1+Random.Shared.NextSingle()*3;
                    if(a.Owner<0 && a.Mode==Behaviour.Wild && home.LengthSquared()<=25)
                        Notice(land,p,a,distance);
                    else a.Forget();
                }
                if((a.Moving-=dt)<=0)continue;
            }
            if(!StrideAcross(land,p,a,a.Pace(following)*dt)){
                if(!following){a.Moving=0;a.Decision=a.Response==Reaction.None?0:.8f;continue;}
                // Try a sidestep at the lip instead of dropping off or warping to the owner.
                a.Heading+=((a.Id&1)==0?1:-1)*MathF.PI*.5f;
                StrideAcross(land,p,a,a.Pace(true)*dt);
            }
        }
    }

    public readonly record struct Hit(Animal? Target,float Distance);
    static float ClearRange(Valley land,Vector3 origin,Vector3 direction,float reach){
        float limit=reach;
        // Traverse the same cell boundaries as block interaction. Ground stops a
        // throw even when the target's centre is within range behind a wall.
        var cell=Cell.At(origin);
        Vector3 gap=new(MathF.Abs(1/direction.X),MathF.Abs(1/direction.Y),MathF.Abs(1/direction.Z));
        float First(int axis,int c)=>direction[axis]==0?float.PositiveInfinity:
            (c+(direction[axis]>0?1:0)-origin[axis])/direction[axis];
        Vector3 edge=new(First(0,cell.X),First(1,cell.Y),First(2,cell.Z));
        while(true){
            int axis=edge.X<=edge.Y && edge.X<=edge.Z?0:edge.Y<=edge.Z?1:2;
            if(edge[axis]>limit)break;
            int sign=Math.Sign(direction[axis]);
            cell+=axis==0?new Cell(sign,0,0):axis==1?new Cell(0,sign,0):new Cell(0,0,sign);
            if(Valley.Solid(land.Block(cell))){limit=edge[axis];break;}
            edge[axis]+=gap[axis];
        }
        return limit;
    }
    public Hit Aim(Valley land,Vector3 origin,Vector3 direction,float reach){
        float limit=ClearRange(land,origin,direction,reach);
        Animal? target=null;
        foreach(var a in active){
            if(!a.Out || a.Burrow>0)continue;
            var delta=a.Centre-origin;
            float near=0,far=limit;
            for(int j=0;j<3;j++){
                float radius=j==1?a.Form.Height*.5f:a.Form.Radius;
                if(Math.Abs(direction[j])<.00001f){
                    if(Math.Abs(delta[j])>radius){far=-1;break;}
                }else{
                    float start=(delta[j]-radius)/direction[j],end=(delta[j]+radius)/direction[j];
                    near=Math.Max(near,Math.Min(start,end));far=Math.Min(far,Math.Max(start,end));
                }
            }
            if(near<=far && near<limit){target=a;limit=near;}
        }
        return new(target,limit);
    }
    public void AddStarterTame(int seat,Species kind,string name,CoatPalette coat,Cell at,bool stored){
        var feet=at.Centre-new Vector3(0,.5f,0);
        var form=FormOf(kind,crystal);
        var pet=new Animal{Id=NextAnimalId(),Owner=seat,Kind=kind,Name=name,Palette=coat,
            Mutated=crystal,Health=form.Health,Soul=Required(form),Feet=feet,Home=feet,
            Mode=stored?Behaviour.Stored:Behaviour.Sit};
        Remember(pet);
        active.Add(pet);
    }
    void Remember(Animal a){
        if(!removed.Add(a.Id))return;
        a.Mutated=a.NativeCrystal??crystal;
        foreach(var family in groups.Values)family.Remove(a);
        kept[a.Id]=a;
    }
    public string Strike(Valley land,ExplorerState p){
        var a=Aim(land,p.Eye(),p.Direction(),WeaponReach(p.Held())).Target;
        if(a==null)return "Out of reach";
        return Strike(land,p,a);
    }
    internal string Strike(Valley land,ExplorerState p,Animal a){
        if(a.Owner>=0)return a.Name+" is tame";
        int damage=p.Attack(out var reason);
        if(damage==0)return reason;
        Remember(a);
        a.Health=Math.Max(0,a.Health-damage);
        Startle(land,p,a);
        if(a.Health>0)return $"{a.Name}   {a.Health} / {a.Form.Health}";
        kept.Remove(a.Id);active.Remove(a);
        killedOn[a.Id]=land.MarketDay;
        if(!p.Creative){
            foreach(var drop in Drops(a.Kind,a.Young))land.Collect(p,a.Feet,drop.Item,drop.Count);
            p.Gathered++;
        }
        return a.Name+"   ·   Collected";
    }
    public const float Reach=10,HandReach=3.5f;
    public static float WeaponReach(Tile item)=>item switch{MatterSpewer=>Reach,Spear=>5f,_=>HandReach};
    public Animal? Bound(ExplorerState p,int seat,int slot)=>p.SoulAt(slot) is long id &&
        kept.TryGetValue(id,out var pet) && pet.Owner==seat && pet.Stand==null?pet:null;
    public sealed record Cast(Vector3 From,Vector3 Direction,Tile Item,int Owner,float Range,long? Occupant=null,bool Recall=false);
    public Cast? Throw(Valley land,ExplorerState p,int seat){
        if(Bound(p,seat,p.Selected) is {} pet){
            float range=ClearRange(land,p.Eye(),p.Direction(),Reach);
            return new(p.Eye(),p.Direction(),pet.Soul,seat,range,pet.Id,pet.Out);
        }
        var item=p.Held();
        if(!Crystals.ContainsKey(item) || !p.Creative && !p.Bag.ContainsKey(item))return null;
        return new(p.Eye(),p.Direction(),item,seat,Aim(land,p.Eye(),p.Direction(),Reach).Distance);
    }
    public string Resolve(Valley land,ExplorerState p,int seat,Cast cast,ExplorerState? other=null){
        if(cast.Occupant is long id){
            if(seat!=cast.Owner || land.Animals!=this || Bound(p,seat,p.Selected) is not {} pet ||
                pet.Id!=id || pet.Soul!=cast.Item || cast.Recall!=pet.Out)return "Throw cancelled";
            if(cast.Recall)return Order(land,p,seat,id,Behaviour.Stored)??pet.Name+" returned";
            if(cast.Range>=Reach || Math.Abs(ClearRange(land,cast.From,cast.Direction,Reach)-cast.Range)>.001f)
                return "Aim at clear ground";
            var spot=Cell.At(cast.From+cast.Direction*Math.Max(0,cast.Range-.002f));
            var feet=spot.Centre-new Vector3(0,.5f,0);
            bool Overlap(Vector3 pos,float r,float h)=>Math.Abs(feet.X-pos.X)<pet.Form.Radius+r &&
                Math.Abs(feet.Z-pos.Z)<pet.Form.Radius+r && pos.Y<feet.Y+pet.Form.Height && feet.Y<pos.Y+h;
            if(!Valley.Inside(spot) || !Walkable(land,feet,pet.Form,out float y) || y!=spot.Y ||
                Overlap(p.Feet,.4f,1.9f) || other!=null && Overlap(other.Feet,.4f,1.9f) ||
                active.Any(b=>b.Out && Overlap(b.Feet,b.Form.Radius,b.Form.Height)))return "No room here";
            pet.StopStep();pet.Forget();pet.Home=pet.Feet=feet;pet.Mode=Behaviour.Sit;
            pet.Walking=false;pet.Moving=pet.Decision=0;
            return pet.Name+" placed";
        }
        if(seat!=cast.Owner || p.Held()!=cast.Item || !Crystals.TryGetValue(cast.Item,out var power) ||
            !p.Creative && !p.Bag.ContainsKey(cast.Item))return "Throw cancelled";
        var a=Aim(land,cast.From,cast.Direction,Math.Min(Reach,cast.Range+.45f)).Target;
        if(a==null)return "Missed   ·   Crystal returned";
        if(a.Owner>=0)return "Already tame";
        if(a.Form.Mass+a.Form.Resistance>power.Power)return "Needs a "+Crystals[Required(a.Form)].Name.ToLowerInvariant();
        if(!p.Creative)p.Spend(cast.Item);
        Remember(a);a.StopTrip();a.StopStep();a.Forget();a.Owner=seat;a.Soul=cast.Item;a.Mode=Behaviour.Stored;
        a.Health=a.Form.Health;a.Walking=false;
        return a.Name+"   ·   Added to Tames";
    }
    public string? Order(Valley land,ExplorerState p,int seat,long id,Behaviour order,Cell? stand=null,bool call=false){
        if(land.Animals!=this || !kept.TryGetValue(id,out var a) || seat!=a.Owner || a.Owner<0 || !Enum.IsDefined(order))return "Choose your tame";
        if(a.Stand is Cell current && (current!=stand || p.Trace(land)?.Target!=current))return "Take the crystal from its pedestal first";
        if(order==Behaviour.Display){
            if(stand is not Cell at || p.Trace(land) is not {Kind:Pedestal} h || h.Target!=at)return "Choose a pedestal";
            if(Displayed(at)!=null)return "Pedestal occupied";
            p.UnbindSoul(id);a.Stand=at;
        }else{
            if(order is not Behaviour.Stored && (!a.Out || call)){
                if(!Landing(land,p,a,out var next))return "No space nearby";
                a.Feet=next;
            }
            a.Stand=null;
        }
        if(order==Behaviour.Wild){
            p.UnbindSoul(id);
            a.Owner=-1;a.Soul=Air;a.Name=a.Form.Name;a.Fed=false;a.HasTreat=false;
            a.Runes=Rune.None;a.Health=Math.Min(a.Health,a.MaxHealth);
        }
        a.StopStep();a.Forget();a.Mode=order;a.Home=a.Feet;
        if(order==Behaviour.Wild && crystal && !Night && a.Home.Y>=0)BeginTravel(land,a,false);
        a.Walking=false;a.Moving=a.Decision=0;
        return null;
    }
    public bool Rename(int seat,long id,string name){
        name=name.Trim();
        if(name.Length is <1 or >24 || name.Any(char.IsControl) || !kept.TryGetValue(id,out var a) || a.Owner!=seat || a.Owner<0)return false;
        a.Name=name;return true;
    }
}
