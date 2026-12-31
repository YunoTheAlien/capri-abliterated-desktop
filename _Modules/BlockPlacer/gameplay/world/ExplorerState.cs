using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public readonly record struct Contact(Cell Target,Cell Before,Tile Kind);
// Combined once when the player's equipped rig changes. No timers per item.
public readonly record struct FlightAssist(int Climb,int Descent){
    public FlightAssist Merge(FlightAssist other)=>new(Math.Max(Climb,other.Climb),
        Descent==0?other.Descent:other.Descent==0?Descent:Math.Min(Descent,other.Descent));
    public float Step(float velocity,float dt){
        if(Climb>0)return Math.Min(Math.Clamp(Climb,1,12),velocity+18*dt);
        return Math.Max(Descent>0?-Math.Clamp(Descent,1,12):-30,velocity-24*dt);
    }
}

public sealed partial class ExplorerState
{
    public Vector3 Feet {get;set;}
    public float Yaw {get;set;}=1.22f;
    public float Pitch {get;set;}=-.39f;
    public double Distance {get;set;}
    public double Seconds {get;set;}
    public const int Full=20;
    public double Food {get;set;}=Full;
    public static int Nourishment(Tile t)=>t switch{
        CosmicMushroom=>5,Carrot or Potato=>3,CrystalCarrot or CrystalPotato=>5,CrystalApple=>6,CrystalBerries=>4,
        Roast=>7,Apple=>4,Berries=>2,Bread=>6,MushroomPie=>8,BerryTart=>8,ApplePie=>10,
        VegetableSoup=>8,MeatStew=>12,_=>0
    };
    internal bool Hungry=>Food<=Full-1;
    public bool Eat(){
        var item=Held();
        int amount=Nourishment(item);
        if(Creative || amount==0 || !Hungry || !Bag.ContainsKey(item))return false;
        Food=Math.Min(Full,Food+Survival.Nutrition(item,amount));
        Spend(item);
        return true;
    }
    public bool ThirdPerson {get;set;}
    public bool Particles {get;set;}=true;
    public const int MaxHorizontal=6,MaxVertical=12;
    public int HorizontalRegions {get;set;}=2;
    public int VerticalRegions {get;set;}=2;
    public int Gathered {get;set;}
    public int Built {get;set;}
    public int Selected {get;set;}
    bool creative;
    public bool Creative {get=>creative;set{creative=value;if(!value)Flight=false;}}
    public bool Flight {get;set;}
    public Dictionary<Tile,int> Bag {get;set;}=[];
    public Vector3 Eye()=>Feet+new Vector3(0,1.58f,0);
    public Vector3 Direction()=>new(MathF.Sin(Yaw)*MathF.Cos(Pitch),MathF.Sin(Pitch),-MathF.Cos(Yaw)*MathF.Cos(Pitch));
    // Feet are the centre of the bottom face. Move one axis at a time
    // so contact with a wall still lets us slide along it.
    const float radius=.30f,height=1.78f;
    static readonly Vector3 low=new(-radius,0,-radius),high=new(radius,height,radius);
    float vertical;
    public bool Falling=>vertical<0;
    public bool MovingVertically()=>vertical!=0;
    public bool Touches(Cell p){
        var a=Feet+low;var b=Feet+high;
        return a.X<p.X+1 && a.Y<p.Y+1 && a.Z<p.Z+1 && b.X>p.X && b.Y>p.Y && b.Z>p.Z;
    }
    static readonly Vector3 half=(high-low)*.5f,offset=(low+high)*.5f;
    static Vector3 FromCell(Vector3 p,Cell c)=>p-new Vector3(c.X,c.Y,c.Z);
    // Keep the inset when a world coordinate's float spacing exceeds it.
    // Otherwise a vertical step can include the next tread in the sweep.
    static Cell BodyCorner(Vector3 p,Vector3 extent,double inset)=>new(
        (int)Math.Floor((double)p.X+extent.X+inset),
        (int)Math.Floor((double)p.Y+extent.Y+inset),
        (int)Math.Floor((double)p.Z+extent.Z+inset));
    static bool Collides(Valley land,Vector3 pos){
        var a=BodyCorner(pos,low,.0001);var b=BodyCorner(pos,high,-.0001);
        for(int z=a.Z;z<=b.Z;z++)for(int y=a.Y;y<=b.Y;y++)for(int x=a.X;x<=b.X;x++){
            var t=land.Block(x,y,z);
            if(!Valley.Solid(t))continue;
            var cell=new Cell(x,y,z);
            if(land.CollisionAt(cell,t) is not {} shape || shape.Overlaps(FromCell(pos,cell)+offset,half-new Vector3(.0001f)))return true;
        }
        float overlap=0;
        return land.RailSweepHit(pos+offset,half-new Vector3(.0001f),default,ref overlap)!=null ||
            land.BaySweep(pos+offset,half-new Vector3(.0001f),default,ref overlap)!=null;
    }
    // Only sweep the cells touched by this axis move. A thin rail must stop
    // the player even if a substep would carry them past its surface.
    static float Travel(Valley land,Vector3 from,int axis,float delta,out bool custom){
        Vector3 ray=default;ray[axis]=Math.Sign(delta);
        var to=from+ray*Math.Abs(delta);
        var a=BodyCorner(Vector3.Min(from,to),low,.0001);
        var b=BodyCorner(Vector3.Max(from,to),high,-.0001);
        float distance=Math.Abs(delta);
        custom=false;
        for(int z=a.Z;z<=b.Z;z++)for(int y=a.Y;y<=b.Y;y++)for(int x=a.X;x<=b.X;x++){
            var t=land.Block(x,y,z);
            if(!Valley.Solid(t))continue;
            var cell=new Cell(x,y,z);
            var relative=FromCell(from,cell);
            if(land.CollisionAt(cell,t) is {} shape){
                var extents=half-new Vector3(.0001f);extents[axis]=half[axis]-.00001f;
                if(shape.Hit(relative+offset,extents,ray,ref distance)){
                    // Leave clearance for float rounding when travelling along a slope.
                    distance=Math.Max(0,distance-.00003f);custom=true;
                }
            }else{
                float gap=delta>0?-relative[axis]-high[axis]:relative[axis]+low[axis]-1;
                if(gap<distance){distance=Math.Max(0,gap);custom=false;}
            }
        }
        bool bay=land.BaySweep(from+offset,half-new Vector3(.0001f),ray,ref distance)!=null;
        if(land.RailSweepHit(from+offset,half-new Vector3(.0001f),ray,ref distance)!=null || bay){
            custom=true;distance=Math.Max(0,distance-.0001f);
        }
        return distance*ray[axis];
    }
    bool MoveAxis(Valley land,int axis,float delta,bool edge){
        if(delta==0)return true;
        var next=Feet;
        float step=Travel(land,Feet,axis,delta,out bool custom);
        bool free=step==delta;
        next[axis]+=step;
        if(!free && axis!=1 && vertical==0 && land.HasDesigns &&
            (custom || OnDesign(land)) && Collides(land,Feet-Vector3.UnitY*.001f)){
            var raised=Feet+Vector3.UnitY*Travel(land,Feet,1,.501f,out _);
            if(Travel(land,raised,axis,delta,out _)==delta){
                raised[axis]+=delta;
                raised.Y+=Travel(land,raised,1,Feet.Y-raised.Y,out _);
                if(raised.Y>Feet.Y && !Collides(land,raised)){next=raised;free=true;}
            }
        }
        if(!edge || Collides(land,next-Vector3.UnitY*.05f))Feet=next;
        return free;
    }
    bool OnDesign(Valley land){
        var a=Cell.At(Feet+low-Vector3.UnitY*.001f);var b=Cell.At(Feet+high);
        for(int x=a.X;x<=b.X;x++)for(int z=a.Z;z<=b.Z;z++)
            if(land.CollisionAt(new(x,a.Y,z),land.Block(x,a.Y,z))!=null)return true;
        return false;
    }
    public void Walk(Valley land,float dt,Vector2 input,bool jump=false,bool run=false,bool sneak=false,FlightAssist held=default,FlightAssist falling=default,bool fly=false,bool collectDrops=false){
        if(Driving is {} engine){land.Drive(engine,Math.Clamp(dt,0,.25f),input);Ride();return;}
        if(Creative){Survival.Descent=0;landing=0;}
        var before=Feet;
        // Test actual grounded movement, including movement within the same cell.
        bool collecting=collectDrops && !Creative && !fly && input!=Vector2.Zero && land.HasDrops;
        if(input.LengthSquared()>1)input=Vector2.Normalize(input);
        var (sin,cos)=MathF.SinCos(Yaw);
        var dir=new Vector2(input.X*cos+input.Y*sin,input.X*sin-input.Y*cos);
        for(float left=Math.Clamp(dt,0,.25f);left>.000001f;left-=.01f){
            float t=Math.Min(left,.01f);
            if(fly && Creative){
                vertical=0;
                float travel=t*(run?16:8);
                MoveAxis(land,0,travel*dir.X,false);
                MoveAxis(land,2,travel*dir.Y,false);
                MoveAxis(land,1,travel*((jump?1:0)-(sneak?1:0)),false);
                continue;
            }
            bool immersed=Valley.Pool(land.Block(Cell.At(Feet+Vector3.UnitY*.45f)));
            bool grounded=vertical<=0 && Collides(land,Feet-Vector3.UnitY*.001f);
            if(Creative || immersed)Survival.Descent=0;
            else if(grounded && Survival.Descent>0)Landed();
            if(immersed)vertical=jump?5.8f:Math.Max(-2.6f,vertical-9*t);
            else if(grounded && !jump)vertical=0;
            else{
                if(grounded && jump)vertical=8.2f;
                var assist=jump?held:default;
                if(vertical<0)assist=assist.Merge(falling);
                vertical=assist.Step(vertical,t);
            }
            var step=dir*((sneak?1.3f:run && (Creative || Food>0)?6.5f:4.3f)*(immersed?.55f:1)*t);
            bool edge=sneak && grounded && !jump;
            var start=Feet;
            MoveAxis(land,0,step.X,edge);MoveAxis(land,2,step.Y,edge);
            float y=Feet.Y;
            bool free=MoveAxis(land,1,vertical*t,false);
            if(!Creative && !immersed && vertical<0){
                if(falling.Descent>0 || jump && held.Descent>0)Survival.Descent=0;
                else Survival.Descent=Math.Min(64,Survival.Descent+Math.Max(0,y-Feet.Y));
                if(!free)Landed();
            }
            if(!free)vertical=0;
            if(collecting && vertical==0 && (Feet.X!=start.X || Feet.Z!=start.Z) &&
               Collides(land,Feet-Vector3.UnitY*.001f))land.TakeNearby(this);
        }
        double walked=new Vector2(Feet.X-before.X,Feet.Z-before.Z).Length();
        Distance+=walked;
        if(!Creative)Food=Math.Max(0,Food-walked*(run && !sneak?2:1)/120);
    }

    public Contact? Trace(Valley land)=>Trace(land,out _);
    public Contact? Trace(Valley land,out float range,bool surface=false)=>Trace(land,Direction(),out range,surface);
    internal Contact? Trace(Valley land,Vector3 dir,out float range,bool surface=false)=>
        TraceFrom(land,Eye(),dir,out range,surface);
    static Contact? TraceFrom(Valley land,Vector3 o,Vector3 dir,out float range,bool surface){
        range=5.5f;
        int sx=Math.Sign(dir.X),sy=Math.Sign(dir.Y),sz=Math.Sign(dir.Z);
        static float First(float p,float v)=>v==0?float.PositiveInfinity:(MathF.Floor(p)+(v>0?1:0)-p)/v;
        float x=First(o.X,dir.X),y=First(o.Y,dir.Y),z=First(o.Z,dir.Z);
        var cell=Cell.At(o);
        if(land.CollisionAt(cell,land.Block(cell)) is {} inside && inside.Hit(FromCell(o,cell),Vector3.Zero,dir,ref range))
            return new(cell,cell,land.Block(cell));
        for(float d=0;d<=5.5f;){
            var previous=cell;
            if(x<=y && x<=z){d=x;x+=Math.Abs(1/dir.X);cell+=new Cell(sx,0,0);}
            else if(y<=z){d=y;y+=Math.Abs(1/dir.Y);cell+=new Cell(0,sy,0);}
            else{d=z;z+=Math.Abs(1/dir.Z);cell+=new Cell(0,0,sz);}
            if(d>5.5f || !Valley.Inside(cell))break;
            var b=land.Block(cell);
            if(b==Water && !surface && land.BedPlant(cell) is not Air and var plant)b=plant;
            if(b==Air || Valley.Pool(b) && !surface)continue;
            if(land.CollisionAt(cell,b) is {} target){
                float until=Math.Min(5.5f,Math.Min(x,Math.Min(y,z))+.0001f);
                if(!target.Hit(FromCell(o,cell),Vector3.Zero,dir,ref until))continue;
                range=until;
                return new(cell,previous,b);
            }
            if(Valley.Loose(b) || b==Spot || Valley.CastingProp(b)){
                float top=cell.Y+Valley.PropHeight(b);
                if(Math.Min(o.Y+d*dir.Y,o.Y+Math.Min(x,Math.Min(y,z))*dir.Y)>top)continue;
            }
            range=d;
            return new(land.Hub(cell),previous,b);
        }
        return null;
    }
    public Contact? PlacementTarget(Valley land)=>
        Trace(land,out _,Held()==WateringCan || Valley.Wheel(Held()) || Held()==BuilderHammer && Valley.Wheel(BuildChoice));
    // Building past a ledge: with nothing in reach and a plain block in hand, the first
    // empty cell along the look that touches a solid face. An aimed block always wins.
    static readonly Cell[] AirFaces=[new(0,-1,0),new(1,0,0),new(-1,0,0),new(0,0,1),new(0,0,-1),new(0,1,0)];
    public bool AirBuilds(Tile item)=>Valley.Solid(item) && Valley.CanPlace(item) && !Valley.Model(item) && !Valley.StorageBlock(item);
    public Contact? AirTarget(Valley land){
        if(!AirBuilds(Held()) || PlacementTarget(land)!=null)return null;
        var o=Eye();var dir=Direction();
        for(float d=.5f;d<=4.5f;d+=.25f){
            var c=Cell.At(o+dir*d);
            if(!Valley.Inside(c) || land.Block(c) is not (Air or Water) || Touches(c))continue;
            foreach(var n in AirFaces){
                var kind=land.Block(c+n);
                if(Valley.Solid(kind))return new(c+n,c,kind);
            }
        }
        return null;
    }
    // Each offset runs from the support to the torch. The bracket turns with the wall.
    static readonly (Cell Offset,int Pose)[] torchMounts=[
        (new(0,1,0),0),(new(0,0,1),4),(new(-1,0,0),5),(new(0,0,-1),6),(new(1,0,0),7)];
    public string? Place(Valley land,bool spot,ExplorerState other,BlockDesign? design=null){
        bool air=false;
        if(PlacementTarget(land) is not Contact found){
            if(spot || AirTarget(land) is not Contact free)return "Out of reach";
            found=free;air=true;
        }
        var h=found;
        if(!spot && Held()==ChestTrolley){
            if(!Creative && !Bag.ContainsKey(ChestTrolley))return "Need a chest trolley";
            if(CarriedChest==null)return land.LiftChest(this,h.Target);
            if(!Valley.Inside(h.Before) || land.Block(h.Before)!=Air || land.Reserved(h.Before) ||
                land.OnTrack(h.Before) || land.InBelt(h.Before) || land.TransportBusy(h.Before) ||
                land.Animals.Occupied(h.Before) || Touches(h.Before) || other.Touches(h.Before))
                return "No room for the chest";
            land.SetDownChest(this,h.Before,CarriedChest);
            return null;
        }
        if(!air && !spot && h.Kind==Gate && Held() is not (Fence or StoneWall))return land.ToggleGate(h.Target,this,other);
        bool extend=!air && ExtendShaft(land,h);
        if(!air && !extend && HandleSite(land,h,out var siteResult))return siteResult;
        if(!air && !extend && land.OrderAt(h.Target) is {} order)return WorkOrder(land,h,order);
        if(!air && !spot && Held() is Hoe or WateringCan && h.Kind!=Chest && !Valley.Station(h.Kind))return Tend(land,h);
        if(!air && Fruit(h.Kind)){
            if(land.Reserved(h.Target))return "Inside a building";
            var (rest,itemDrop)=h.Kind switch{
                StarAppleBush=>(BareStarAppleBush,CrystalApple),StarBerryBush=>(BareStarBerryBush,CrystalBerries),
                _=>(BerryBush,Berries)
            };
            land.Set(h.Target,rest);land.Sow(h.Target,rest);
            if(!Creative){land.Collect(this,h.Target.Centre,itemDrop,Random.Shared.Next(2,itemDrop==Berries?5:4));Gathered++;}
            Committed(PlayerEffectKind.Harvested,h.Target,h.Kind);
            return null;
        }
        if(!air && Ripe(h.Kind))return Harvest(land,h,true)?null:"Cannot harvest";
        if(!air && (Valley.Loose(h.Kind) && !(h.Kind is Lightvine or JungleVine && Held() is Lightvine or JungleVine)
            || land.VineAt(h)))return "Not harvestable";
        Tile item=spot?Spot:Held()==BuilderHammer?BuildChoice:Held();
        if(!air && (!extend && Valley.Station(h.Kind) || h.Kind==Chest))return "Open the work surface";
        if(!spot && Held()==BuilderHammer && !Plans.Contains(item))return "Choose a blueprint";
        if(!Valley.CanPlace(item))return "Choose a block";
        if(BoundaryParts.Supports(item)){
            var error=land.PlaceBoundary(h.Before,item,(int)MathF.Round(Yaw/(MathF.PI/2))&3,this,other,h.Before.Y<h.Target.Y);
            if(error==null){
                Built++;
                Committed(PlayerEffectKind.Placed,h.Before,item);
            }
            return error;
        }
        if(item==Torch){
            if(air || !Valley.Solid(h.Kind) || land.Block(h.Before)!=Air ||
               ColonyBlocks.Shaped(h.Kind) && land.DesignAt(h.Target)?.FillsCell!=true)
                return "Choose a solid floor or wall";
            design=null;
            foreach(var mount in torchMounts)
                if(h.Target+mount.Offset==h.Before)design=ColonyBlocks.Shape(item,mount.Pose);
            if(design==null)return "Choose a floor or wall";
        }
        else if(ColonyBlocks.Decor(item))design=ColonyBlocks.Shape(item,((int)MathF.Round(Yaw/(MathF.PI/2))&3)+(h.Before.Y<h.Target.Y?4:0));
        if(item==CustomBlock && design==null)return "Save a design in Block editor first";
        int radius=Valley.WheelRadius(item);
        bool shaftX=(radius>0 || item is Axle or RotaryQuern or BevelGear) && h.Before.X!=h.Target.X && h.Before.Y==h.Target.Y && h.Before.Z==h.Target.Z;
        if(radius>0){
            if(h.Before.Y>h.Target.Y)h=h with{Before=h.Before+new Cell(0,radius,0)};
            else if(radius>1 && shaftX && h.Before.X<h.Target.X)h=h with{Before=h.Before+new Cell(-1,0,0)};
            else if(radius>1 && h.Before.Z<h.Target.Z)h=h with{Before=h.Before+new Cell(0,0,-1)};
            if(!land.WheelClear(h.Before,item,this,other,shaftX))return "Clear space for "+WorkshopRecipes.Name(item);
        }
        if(land.Reserved(h.Before))return "Reserved building space";
        if(land.OnTrack(h.Before))return "Clear the transport route first";
        if(land.InBelt(h.Before))return "Clear the drive belt first";
        if(!Valley.Inside(h.Before) || land.Block(h.Before) is not (Air or Water or Lava))return "No room";
        bool glow=Valley.CosmicStarter(item) || item==StarSapling;
        bool sow=glow || Forest.Seedling(item) || item is CarrotTop or PotatoEye or Seeds or BerryBush;
        if(item is JungleVine or Lightvine){
            if(air || h.Before.Y>=h.Target.Y || !Valley.Solid(h.Kind) && h.Kind is not (Lightvine or JungleVine))
                return "Hang from above";
        }else if((item is Pedestal or SoulConverter || Valley.CastingProp(item) || Valley.Station(item) || Valley.Loose(item) || sow) && h.Before.Y<=h.Target.Y)return "Choose the top of a block";
        if(sow && (!(Valley.Soil(h.Kind) || glow && h.Kind==GlowSoil) || land.Block(h.Before)!=Air))return glow?"Plant on glow soil, grass or dirt":"Plant on grass or dirt";
        if(item==Cactus && (h.Kind!=Sand || land.Block(h.Before)!=Air))return "Plant on sand";
        if(Valley.Solid(item) && land.Animals.Occupied(h.Before))return "Animal in the way";
        bool Occupied(ExplorerState p)=>ColonyBlocks.Shaped(item)
            ?design!.Overlaps(FromCell(p.Feet,h.Before)+offset,half-new Vector3(.0001f))
            :p.Touches(h.Before);
        if(Valley.Solid(item) && (Occupied(this) || Occupied(other)))return "Someone is in the way";
        var drive=!Creative && Valley.Wheel(item)?Fitted(item)?.Drive:null;
        var assembly=!Creative && (Valley.Device(item) || item is TripHammer or ComputerCase)?Fitted(item):null;
        if(!Creative){
            if(spot){
                if(!Supplies(land,false).Ready(Spot))return "Need 3 pebbles and 4 sticks";
                Supplies(land,false).Pay(Recipes[Spot],1);
            }else if(Bag.ContainsKey(item))Spend(item);
            else if(Held()==BuilderHammer && Plans.Contains(item)){
                land.BeginBuild(h.Before,new(item,[]),shaftX);return null;
            }else return "Out of blocks";
        }
        Tile placed=item==Seeds?Sprout:item;
        if(ColonyBlocks.Shaped(item))land.SetDesign(h.Before,design!,item);
        else land.Set(h.Before,placed,shaftX:shaftX);
        if(drive!=null)land.DriveAt(h.Before)!.Restore(drive);
        if(assembly!=null && item==ComputerCase)land.SetComputer(h.Before,land.ComputerAt(h.Before)! with{Case=assembly});
        else if(assembly!=null)land.DeviceAt(h.Before)!.Assembly=assembly;
        if(sow)land.Sow(h.Before,placed);
        Committed(PlayerEffectKind.Placed,h.Before,placed);
        Built++;return null;
    }
    static bool WoodTarget(Tile t)=>Forest.Trunk(t) || t is BurntLog or JoinerBench or Starwood or Log or Birch or Planks or Table or Chest or Shingle or Axle or WoodGear or IronGear or CastGear or WindRotor or MillRotor or TowerRotor or VerticalShaft or BevelGear or Watermill or Wheel3 or Wheel5 or Wheel7 or DoubleBellows;
    static bool RockTarget(Tile t)=>t is Limestone or >=Tin and <=Nickel or Stonecutter or PrismBase or PrismTip or GrottoStone or Stone or Cobble or Brick or Flagstone or Coal or Copper or Iron or Gold or Diamond or Oven or Forge or MatterForge or Anvil or TripHammer or HandStone or EtchingTank or SolderBench or CopperRoof or Pedestal or SoulConverter;
    bool Digging(Tile source)=>Held()==Shovel && (Valley.Soil(source) ||
        source is Mud or BogTurf or DirtPath or Sand or Gravel or Snow or ClayBank or GlowSoil);
    static bool Fruit(Tile t)=>t is RipeBush or StarAppleBush or StarBerryBush;
    public static bool Ripe(Tile t)=>Fruit(t) || t is RipeWheat or RipeCarrots or RipePotatoes or StarCarrots or StarPotatoes;
    static bool WoodyPlant(Tile t)=>Forest.Trunk(t) || t is BurntLog or Log or Birch or Starwood or Cactus or GlowStem or GlowCap or GlowGills or GlowRim;
    static bool CrystalRock(Tile t)=>t is StarQuartz or PrismCluster or PrismBase or PrismTip;
    // Loose also includes cactus and crystals. Keep instant harvesting opt-in.
    public bool QuickBreak(Valley land,Contact h)=>Held()!=MatterSpewer &&
        (land.VineAt(h) || Forest.Seedling(h.Kind) || Valley.CosmicStarter(h.Kind) ||
         h.Kind is Tuft or Flower or Mushrooms or MarshReed or LilyPad or Litter or Branch or Rock or Flint or
            Sprout or GreenWheat or CarrotTop or PotatoEye or BerryBush or GlowReed or GlowFern or Lightvine or
            JungleVine or Bellcap or Starcap or CosmicMushroom or StarCluster or GlowingSeaCucumber or
            BareStarAppleBush or BareStarBerryBush);
    public int Milliseconds(Tile t){
        if(Valley.Detail(t) && t is not (Ward or AreaFlatten))return 0;
        if(t is BuildSite or HotCrucible)return 0;
        if(Creative)return 110;
        if(Held()==MatterSpewer)return 720;
        return t switch{
            _ when WoodyPlant(t)=>Held()==Hatchet?StrikeTime(Hatchet):t==Cactus?900:1600,
            _ when CrystalRock(t)=>Held() is Pick or IronPick?StrikeTime(Held()):1850,
            var plant when Valley.Loose(plant)=>150, _ when Forest.Crown(t) || t is StarLeaves or Leaves or Aspen=>Held()==Clippers?StrikeTime(Clippers):370,
            _ when Digging(t)=>StrikeTime(Shovel),
            _ when WoodTarget(t)=>Held()==Hatchet?StrikeTime(Hatchet):0,
            _ when RockTarget(t)
                =>Held() switch{IronPick or Pick=>StrikeTime(Held()),_=>0},
            _=>490
        };
    }
    public bool Harvest(Valley land,Contact hit)=>Harvest(land,hit,false);
    bool Harvest(Valley land,Contact hit,bool gathering){
        if(land.Reserved(hit.Target))return false;
        if(land.TransportBusy(hit.Target))return false;
        if(land.Pulley(hit.Target) is {} belt && land.Line(belt).Loaded)return false;
        if(land.OrderAt(hit.Target)!=null || land.OrderAt(hit.Target+new Cell(0,1,0))!=null || land.Block(hit.Target+new Cell(0,1,0))==HotCrucible)return false;
        var source=land.Original(hit.Target);
        var recover=Creative?null:land.BoundaryAt(hit.Target);
        var piece=Creative?null:land.VillagePiece(hit.Target);
        var computer=land.ComputerAt(hit.Target);
        if(computer?.Cards.Any(c=>c!=null)==true)return false;
        var machine=Creative?null:computer?.Case??land.DeviceAt(hit.Target)?.Assembly;
        if(land.PedestalOccupied(hit.Target) || Trace(land)!=hit || Milliseconds(source)==0 || land.ChestRack(hit.Target)!=Air || land.Contents(hit.Target)?.Count>0)return false;
        var tool=Held(); // The strike may use the last point of durability.
        bool stream=!gathering && tool==MatterSpewer;
        if(!Creative && stream && Attack(out _)==0)return false;
        bool strip=land.VineAt(hit);
        bool edge=WoodyPlant(source)?tool==Hatchet:CrystalRock(source)?tool is Pick or IronPick:
            WoodTarget(source) || RockTarget(source) || Digging(source);
        if(!Creative && !stream && !strip && edge && !UseEdge())return false;
        void Award(Cell at,FittedPart part,int count){
            // What the player gathers by hand lands on the ground as its spinning drop, to pick up; the matter stream, and
            // gathering done for Neon or a resident, still pull it straight in.
            var drop=new GroundDrop(at,part,count);
            if((stream || gathering && !HandToGround) && ReceiveDrop(drop,fromHarvest:true))return;
            if(gathering && HandToGround && Ripe(source) && ProduceCell(land,at) is Cell clear)
                land.Leave((drop with{At=clear}).Toss(at.Centre+Vector3.UnitY*.25f));
            else land.Leave((drop with{At=LandingCell(land,at)??at}).Toss(at.Centre));
        }
        if(strip){
            // Only remove the face overlay. Rewriting the natural trunk marks that segment stripped.
            land.Set(hit.Target,JungleTrunk);
            Drop(hit.Target,JungleVine);
            Committed(PlayerEffectKind.Harvested,hit.Target,JungleVine);
            return true;
        }
        if(!Creative && land.DriveAt(hit.Target) is {} drive){
            machine=new FittedPart(source){Drive=drive.Save() with {Braked=true}};
        }
        if(!Creative && land.Pulley(hit.Target)!=null){
            Award(hit.Target,new(DriveBelt),1);
        }
        Cell above=hit.Target+new Cell(0,1,0);
        var extra=land.Block(above);
        if(extra==Cactus){
            int height=1;
            while(height<3 && land.Block(above.X,above.Y+height,above.Z)==Cactus)height++;
            for(int i=height-1;i>0;i--){land.Set(above+new Cell(0,i,0),Air);Drop(hit.Target,Cactus);}
        }
        if(extra==Water && land.BedPlant(above) is not Air and var growth){
            land.Set(above,Water);Drop(hit.Target,growth);
        }
        land.Set(hit.Target,land.Block(hit.Target)==Water?Water:Air);
        land.Damaged(hit.Target);
        foreach(var mount in torchMounts){
            var torch=hit.Target+mount.Offset;
            if(land.Block(torch)!=Torch || ColonyBlocks.Pose(Torch,land.DesignAt(torch)!)!=mount.Pose)continue;
            land.Set(torch,Air);
            Drop(torch,Torch);
        }
        if(recover is {Crafted:true})Award(hit.Target,new(recover.Kind){Finish=recover.Choice},1);
        if(Valley.Loose(extra) && extra is not (Lightvine or JungleVine) ||
            extra is Spot or MillCasting or SandMould or GearMould or PouredGear or Crucible){land.Set(above,Air);Drop(hit.Target,extra);}
        // A village building's block comes back whole, never as harvest parts.
        if(piece is {} whole)Award(hit.Target,machine?.Item==whole?machine:new(whole),1);
        else Drop(hit.Target,source,machine);
        Committed(PlayerEffectKind.Harvested,hit.Target,source);
        return true;

        void Drop(Cell at,Tile kind,FittedPart? assembly=null){
            if(Creative)return;
            Gathered++;
            void Yield(Tile item,int count=1)=>Award(at,assembly?.Item==item?assembly:new(item),count);
            if(kind is Lightvine or JungleVine){Yield(tool==Clippers?kind:VineScraps);return;}
            if(kind is PrismBase or PrismTip || kind is StarQuartz or PrismCluster && !stream && tool is not (Pick or IronPick))return;
            if(tool==Clippers && kind is BerryBush or RipeBush){Yield(BerryBush);return;}
            if(tool==Clippers && (Forest.Crown(kind) || kind is GlowSoil or StarLeaves or Bellcap or GlowReed or Leaves or Aspen or Grass or Flower or Tuft)){
                Yield(kind);return;
            }
            // A mod's block, or its placeholder, comes back as itself.
            if(Items.IsMod(kind)){Yield(kind);return;}
            foreach(var part in HarvestParts[kind])
                if(part.Chance>=1 || Random.Shared.NextDouble()<part.Chance)
                    Yield(part.Item,Random.Shared.Next(part.Min,part.Max+1));
        }
    }
    // Only committed stages change the world. Resume after an interrupted
    // strike from the last threshold, keeping the original material for loot.
    public double Progress(Valley land,Contact h)=>Creative || Held()==MatterSpewer?0:(land.Original(h.Target),h.Kind) switch{
        (Stone,Cobble)=>.30,(Stone,Gravel)=>.60,(Grass,Dirt)=>.50,_=>0
    };
    public Contact Wear(Valley land,Contact h,double progress){
        if(Creative || Held()==MatterSpewer || land.Reserved(h.Target) || land.Block(h.Target)!=h.Kind)return h;
        var source=land.Original(h.Target);
        if(Milliseconds(source)==0 || progress<=Progress(land,h) || Trace(land)!=h)return h;
        var next=source switch{
            Stone when progress>=.60=>Gravel,Stone when progress>=.30=>Cobble,
            Grass when progress>=.50=>Dirt,_=>h.Kind
        };
        if(next!=h.Kind)land.Set(h.Target,next,source);
        return h with {Kind=next};
    }
    public readonly record struct Part(Tile Item,int Min=1,int Max=1,double Chance=1);
    // Native subset of harvest.js. No automatic full-cube fallback for new tiles.
    public static readonly IReadOnlyDictionary<Tile,Part[]> HarvestParts=new Dictionary<Tile,Part[]>{
        [Ward]=[new(Ward)],[AreaFlatten]=[new(AreaFlatten)],
        [Litter]=[new(Litter)],[BurntLog]=[new(Charcoal),new(WoodAsh)],[Limestone]=[new(Limestone)],
        [Mud]=[new(Mud)],[BogTurf]=[new(BogTurf)],[MarshReed]=[new(Fibre,1,2)],[LilyPad]=[new(Litter)],
        [TimberBoards]=[],[TimberLog]=[],[LargeBricks]=[],[BuildingStairs]=[],[BuildingSlab]=[],[StoneWall]=[],
        [Fence]=[],[Gate]=[], // Only paid assemblies return the original fitted piece.
        [GlowingSeaCucumber]=[new(GlowingSeaCucumber)],
        [Funnel]=[new(Funnel)],[Hopper]=[new(Hopper)],[ItemFilter]=[new(ItemFilter)],[PoweredGrinder]=[new(PoweredGrinder)],
        [Splitter]=[new(Splitter)],[MechanicalArm]=[new(MechanicalArm)],[ProgramBlock]=[new(ProgramBlock)],[ComputerCase]=[new(ComputerCase)],
        [Axle]=[new(Axle)],[WoodGear]=[new(Axle),new(WoodGear)],[IronGear]=[new(Axle),new(IronGear)],
        [CastGear]=[new(Axle),new(CastGear)],[TripHammer]=[new(TripHammer)],
        [RotaryQuern]=[new(RotaryQuern)],[WindRotor]=[new(WindRotor)],[MillRotor]=[new(MillRotor)],[TowerRotor]=[new(TowerRotor)],
        [VerticalShaft]=[new(VerticalShaft)],[BevelGear]=[new(BevelGear)],[Watermill]=[new(Watermill)],[Wheel3]=[new(Wheel3)],[Wheel5]=[new(Wheel5)],[Wheel7]=[new(Wheel7)],[DoubleBellows]=[new(DoubleBellows)],[MillCasting]=[new(GearCasting),new(Crucible)],
        [BuildSite]=[],[SandMould]=[new(SandMould)],[GearMould]=[new(SandMould)],
        [PouredGear]=[new(GearCasting)],[Crucible]=[new(Crucible)],[HotCrucible]=[],
        [CustomBlock]=[new(Planks)],
        [Lightvine]=[new(VineScraps)],[JungleVine]=[new(VineScraps)],[GlowFern]=[new(Fibre),new(Seeds,1,1,.2)],
        [PrismCluster]=[new(StarShard,1,3)],[PrismBase]=[],[PrismTip]=[],
        [GrottoStone]=[new(Pebble,2,4),new(StarShard,1,1,.08)],[GlowSoil]=[new(Dirt),new(StarSpores,1,1,.08)],
        [Starwood]=[new(Starwood),new(Bark)],[StarLeaves]=[new(Litter),new(Stick),new(CrystalApple,1,1,.12),new(StarSapling,1,1,.12)],
        [GlowCap]=[new(CosmicMushroom)],[GlowGills]=[new(StarSpores)],[GlowRim]=[new(StarShard)],
        [GlowStem]=[new(Fibre,1,2)],[Starcap]=[new(CosmicMushroom),new(StarSpores)],
        [StarCluster]=[new(CosmicMushroom,2,3),new(StarSpores)],
        [BareStarAppleBush]=[new(StarPip)],[BareStarBerryBush]=[new(StarCutting)],
        [StarAppleBush]=[new(CrystalApple,2,3),new(StarPip)],[StarBerryBush]=[new(CrystalBerries,2,3),new(StarCutting)],
        [StarPotatoes]=[new(CrystalPotato,2,3),new(StarEye)],[StarCarrots]=[new(CrystalCarrot,2,3),new(StarTop)],
        [StarPip]=[new(StarPip)],[StarCutting]=[new(StarCutting)],[StarEye]=[new(StarEye)],[StarTop]=[new(StarTop)],[StarSpores]=[new(StarSpores)],
        [CrystalApple]=[new(CrystalApple)],[CrystalBerries]=[new(CrystalBerries)],
        [CrystalCarrot]=[new(CrystalCarrot)],[CrystalPotato]=[new(CrystalPotato)],[CosmicMushroom]=[new(CosmicMushroom)],
        [Flint]=[new(Flint)], [Rock]=[new(Pebble,2,4),new(Flint,1,1,.1)], [Branch]=[new(Stick,1,2),new(Bark)],
        [Stone]=[new(Pebble,2,4)], [Cobble]=[new(Pebble,2,4)], [Flagstone]=[new(Pebble,2,4)],
        [Gravel]=[new(LooseGravel,2,4),new(Flint,1,1,.15),new(Bone,1,1,.12)],
        [Grass]=[new(Dirt),new(Seeds,1,1,.25),new(Flower,1,1,.1)],
        [Dirt]=[new(Dirt),new(Pebble,1,1,.1)], [Sand]=[new(Sand),new(Shell,1,1,.03)],
        [CarrotTop]=[new(CarrotTop)],[PotatoEye]=[new(PotatoEye)],
        [RipeCarrots]=[new(Carrot,2,3),new(CarrotTop)],[RipePotatoes]=[new(Potato,2,3),new(PotatoEye)],
        [Tuft]=[new(Fibre),new(Seeds,1,1,.5),new(CarrotTop,1,1,.18),new(PotatoEye,1,1,.18)], [Flower]=[new(Flower),new(Seeds,1,1,.25)],
        [Leaves]=[new(Stick,1,2),new(Litter,1,2),new(Apple,1,1,.03),new(Sapling,1,1,.12)],
        [Aspen]=[new(Stick,1,2),new(Litter,1,2),new(BirchSapling,1,1,.12)],
        [Log]=[new(Log),new(Bark,1,1,.2)], [Birch]=[new(Birch),new(Bark,1,1,.2)],
        [Chest]=[new(Chest)], [Planks]=[new(Planks)], [Shingle]=[new(Shingle)], [Brick]=[new(LooseBrick,2,4)],
        [Snow]=[new(Snowball,2,4)], [Ice]=[new(IceShard,1,3)], [Glass]=[new(Shard,2,4)],
        [Iron]=[new(Pebble,1,2),new(RawIron)], [Copper]=[new(Pebble,1,2),new(RawCopper)],
        [Gold]=[new(Pebble,1,2),new(RawGold)], [Diamond]=[new(Pebble,1,2),new(Gem)],
        [Coal]=[new(Pebble,1,2),new(CoalPiece)],
        [Tin]=[new(Pebble,1,2),new(RawTin)], [Zinc]=[new(Pebble,1,2),new(RawZinc)],
        [Silver]=[new(Pebble,1,2),new(RawSilver)], [Nickel]=[new(Pebble,1,2),new(RawNickel)],
        [Sprout]=[new(Seeds)], [GreenWheat]=[new(Seeds)], [RipeWheat]=[new(Wheat,1,2),new(Seeds,1,3)],
        [RipeBush]=[new(Berries,2,4),new(Stick)], [BerryBush]=[new(Stick)],
        [Sapling]=[new(Sapling)], [BirchSapling]=[new(BirchSapling)], [Mushrooms]=[new(Mushroom,1,2)],
        [Bellcap]=[new(Mushroom)],[GlowReed]=[new(Fibre)],[StarQuartz]=[new(Shard),new(StarShard,1,3)],
        [Pedestal]=[new(Pedestal)], [SoulConverter]=[new(SoulConverter)], [ClayBank]=[new(Clay,2,4)], [Cactus]=[new(Cactus)], [Oven]=[new(Oven)], [Forge]=[new(Forge)], [MatterForge]=[new(MatterForge)], [CopperRoof]=[new(CopperRoof)],
        [Spot]=[new(Pebble,3,3),new(Stick,4,4)], [Table]=[new(Planks,2,3),new(Stick,1,2)], [Anvil]=[new(Anvil)],
        [JoinerBench]=[new(JoinerBench)],[Stonecutter]=[new(Stonecutter)],
        [EtchingTank]=[new(EtchingTank)], [HandStone]=[new(HandStone)], [SolderBench]=[new(SolderBench)]
    }.Concat(Forest.Drops()).Concat(ColonyBlocks.Items.Keys.Concat(Enum.GetValues<Tile>().Where(t=>t is >=DirtPath and <=StandingBucket))
        .Select(t=>new KeyValuePair<Tile,Part[]>(t,[new(t)]))).ToDictionary();
}
