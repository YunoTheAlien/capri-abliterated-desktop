using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Species;
using Formula=BlockPlacer.Gameplay.ExplorerState.Formula;
using Ingredient=BlockPlacer.Gameplay.ExplorerState.Ingredient;

namespace BlockPlacer.Gameplay;

public enum Diet { Greens, Meat, Fish }
public sealed record Ration(Tile Item,Diet Diet,int Size,bool Crystal);

public static class AnimalFood
{
    public static readonly IReadOnlyDictionary<Tile,Tile> Grind=new Dictionary<Tile,Tile>{
        [SoulSpice]=SoulCrystal,[BrightSpice]=BlueCrystal,[RadiantSpice]=RadiantCrystal
    };
    public static readonly IReadOnlyDictionary<Tile,Tile> Infuse=new Dictionary<Tile,Tile>{
        [CrystalApple]=Apple,[CrystalBerries]=Berries,[CrystalCarrot]=Carrot,[CrystalPotato]=Potato
    };
    public static readonly IReadOnlyDictionary<Tile,string> Names=new Dictionary<Tile,string>{
        [JungleVine]="Jungle vine",[VineScraps]="Vine scraps",[Lightvine]="Lightvine",[GlowFern]="Glow fern",[PrismCluster]="Prism cluster",
        [PrismBase]="Prism column",[PrismTip]="Prism point",
        [GrottoStone]="Grove stone",[GlowSoil]="Glow soil",[StarLeaves]="Star leaves",[Starwood]="Starwood",
        [GlowCap]="Giant cap",[GlowGills]="Glow gills",[GlowStem]="Glow stem",[GlowRim]="Glow rim",
        [Starcap]="Cosmic cap",[CosmicMushroom]="Cosmic mushroom",[StarPip]="Crystal pip",
        [StarCutting]="Crystal cutting",[StarEye]="Crystal potato eye",[StarTop]="Crystal carrot top",
        [BareStarAppleBush]="Crystal apple bush",[BareStarBerryBush]="Crystal berry bush",
        [StarSpores]="Cosmic spores",[StarAppleBush]="Crystal apples",[StarBerryBush]="Crystal berry bush",
        [StarCarrots]="Crystal carrots",[StarPotatoes]="Crystal potatoes",[StarCluster]="Cosmic cluster",
        [StarShard]="Star quartz shard",[CarrotTop]="Carrot top",[PotatoEye]="Potato eye",
        [RipeCarrots]="Ripe carrots",[RipePotatoes]="Ripe potatoes",[FishingRod]="Fishing rod",
        [FishingHook]="Fishing hook",
        [BreedingBook]="Breeding book",
        [BarkPaper]="Bark paper",[PaperBird]="Paper bird",[RiverKite]="River kite",
        [CupGame]="Cup game",[LanternShade]="Lantern shade",[LanternFrame]="Lantern frame",
        [PaperCutting]="Lantern cutting",[PaperBookmark]="Paper bookmark",
        [AnnaNote]="Anna’s thank-you bird",[CherryNote]="Cherry’s thank-you bird",
        [ChesaNote]="Chesa’s thank-you bird",[CloverNote]="Clover’s thank-you bird",
        [FionaNote]="Fiona’s thank-you bird",[JustinNote]="Justin’s thank-you bird",
        [KiraNote]="Kira’s thank-you bird",[KoraNote]="Kora’s thank-you bird",
        [LauraNote]="Laura’s thank-you bird",[LeeNote]="Lee’s thank-you bird",
        [LexNote]="Lex’s thank-you bird",[LucyNote]="Lucy’s thank-you bird",
        [LunaNote]="Luna’s thank-you bird",[RenNote]="Ren’s thank-you bird",
        [SophieNote]="Sophie’s thank-you bird",[VasNote]="Vas’s thank-you bird",
        [PressedMint]="Pressed mint",[StripedShell]="Silver-striped shell",[PeachRibbon]="Peach stone ribbon",
        [SunflowerPacket]="Sunflower seed packet",[HandwrittenChorus]="Handwritten chorus",[SailorKnot]="Sailor’s knot",
        [KiteBolt]="Kite paper bolt",[FoldedBlossom]="Folded blossom",[Dedication]="Broadcast dedication",
        [BrassFeather]="Brass feather",[OakPlectrum]="Oak pick",[InitialledJar]="Initialled jar",
        [SeaGlass]="Sea glass",[WatchPendant]="Watch hand pendant",[PaperStars]="Paper stars",[PaintedCup]="Painted cup",
        [PrimeMeat]="Prime meat",[SilverEel]="Silver eel",[CrystalApple]="Crystal apple",
        [CrystalBerries]="Crystal berries",[CrystalPotato]="Crystal potato",[CrystalCarrot]="Crystal carrot",
        [SoulSpice]="Soul Spice",[BrightSpice]="Bright Soul Spice",[RadiantSpice]="Radiant Soul Spice",
        [WildTreat]="Wildlife treat",[DinoTreat]="Dinosaur treat",[RiverTreat]="Aquatic treat",[CrystalTreat]="Crystal treat"
    };
    public static readonly IReadOnlyDictionary<Tile,Ration> Feeds=BuildFeeds();
    static Dictionary<Tile,Ration> BuildFeeds(){
        var feeds=new Dictionary<Tile,Ration>();
        void Series(Diet diet,bool crystal,params Tile[] items){
            for(int i=0;i<items.Length;i++)feeds.Add(items[i],new(items[i],diet,i+1,crystal));
        }
        Series(Diet.Greens,false,SmallVeg,MediumVeg,LargeVeg);
        Series(Diet.Meat,false,SmallMeat,MediumMeat,LargeMeat);
        Series(Diet.Fish,false,SmallFish,MediumFish,LargeFish);
        Series(Diet.Greens,true,CrystalSmallVeg,CrystalMediumVeg,CrystalLargeVeg);
        Series(Diet.Meat,true,CrystalSmallMeat,CrystalMediumMeat,CrystalLargeMeat);
        Series(Diet.Fish,true,CrystalSmallFish,CrystalMediumFish,CrystalLargeFish);
        return feeds;
    }
    public static string Label(Tile t){
        if(!Feeds.TryGetValue(t,out var feed))return Names.GetValueOrDefault(t)??(Items.IsMod(t)?Items.Label(t):t.ToString());
        string size=feed.Size switch{1=>"Small",2=>"Medium",_=>"Large"};
        string kind=feed.Diet switch{Diet.Greens=>"veg",Diet.Fish=>"fish",_=>"meat"};
        return size+(feed.Crystal?" crystal ":" ")+kind+" feed";
    }
    public static Diet Eats(Species kind)=>kind switch{
        Duck or Crab or Siren or GiantCrab or Drake or Otter or Ribbonkite or SailBack or SkyBeak or
            Puffin or Flamingo or Alligator=>Diet.Fish,
        Rabbit or Squirrel or Chicken or ThreeHorn or ClubTail or PlateBack or LongNeck or
            CrestGrazer or CrestRunner or MothMouse or Centaur or Golem or Stag or Goat or Panda or
            Beaver or Moose or Zebra or Elephant or Toucan or BlueJay or Raccoon or
            Boar or Bison or Mammoth or Pachy=>Diet.Greens,
        _=>Diet.Meat
    };
    public static bool HasPrimeCut(Breed b)=>b.Meat>=4;
    static int Portion(Species kind)=>Wildlife.Breeds[kind].Mass switch{<=2=>1,<=6=>2,_=>3};
    public static bool MatchesMeal(Species kind,bool basin,Tile item)=>
        Feeds.TryGetValue(item,out var ration) && ration.Crystal==basin &&
        ration.Diet==Eats(kind) && ration.Size==Portion(kind);
    public static Tile Meal(Species kind,bool basin)=>
        Feeds.Keys.Single(item=>MatchesMeal(kind,basin,item));
    public static Tile Treat(Species kind,bool basin)=>basin?CrystalTreat:kind switch{
        Compy or CrestRunner or Raptor or ThreeHorn or ClubTail or PlateBack or CrestGrazer or
            SailBack or SkyBeak or LongNeck or Tyrannosaur or Pachy=>DinoTreat,
        _=>Eats(kind)==Diet.Fish?RiverTreat:WildTreat
    };

    // Only loose inventory crystals participate. A bound soul or a pedestal
    // isn't an inventory stack and cannot be ground into an ingredient.
    public static readonly IReadOnlyDictionary<Tile,Formula> Recipes=BuildRecipes();
    static Dictionary<Tile,Formula> BuildRecipes(){
        var recipes=new Dictionary<Tile,Formula>();
        foreach(var (spice,source) in Grind)recipes.Add(spice,new(Spot,1,700,new Ingredient(1,source)));
        foreach(var (fruit,source) in Infuse)recipes.Add(fruit,new(Spot,1,520,new(1,source),new(1,StarShard)));
        foreach(var (seed,source) in new[]{(StarPip,CrystalApple),(StarCutting,CrystalBerries),
                (StarEye,CrystalPotato),(StarTop,CrystalCarrot),(StarSpores,CosmicMushroom)})
            recipes.Add(seed,new(Spot,1,460,new Ingredient(1,source)));
        var spicePower=Grind.ToDictionary(p=>p.Key,p=>Wildlife.Crystals[p.Value].Power);
        var meatYield=new Dictionary<Tile,int>{{RawMeat,1},{Roast,2},{PrimeMeat,3}};
        var fishYield=new Dictionary<Tile,int>{{Perch,1},{Trout,2},{SilverEel,3}};
        Tile[] produce=[Berries,Apple,Carrot,Potato];
        Tile[] crystal=[..Infuse.Keys,CosmicMushroom];
        Formula TreatWith(params Tile[] choices)=>new(Table,spicePower[SoulSpice],980,
            new(1,spicePower.Keys.ToArray()),new(1,choices)){Yields=spicePower};
        recipes[WildTreat]=TreatWith(produce);
        recipes[DinoTreat]=TreatWith(Wheat);
        recipes[RiverTreat]=TreatWith(fishYield.Keys.ToArray());
        recipes[CrystalTreat]=TreatWith(crystal);
        foreach(var (item,feed) in Feeds){
            var extras=new Ingredient(feed.Size,Wheat);
            if(feed.Diet==Diet.Greens){
                recipes[item]=feed.Crystal?new(Spot,1,600,new(1,crystal),extras,new(1,StarShard))
                    :new(Spot,1,600,new(1,produce),extras);
                continue;
            }
            var yields=feed.Diet==Diet.Fish?fishYield:meatYield;
            var main=new Ingredient(1,yields.Keys.ToArray());
            Ingredient[] parts=feed.Crystal?[main,extras,new(1,StarShard)]:[main,extras];
            recipes[item]=new(Spot,1,600,parts){Yields=yields};
        }
        return recipes;
    }
}

public sealed partial class ExplorerState
{
    public string Fish(Valley land){
        if(Creative || Held()!=FishingRod || !Bag.ContainsKey(FishingRod))return "Hold a fishing rod in survival.";
        if(Trace(land,out _,true) is not {Kind:Water} hit || land.Block(hit.Target+new Cell(0,1,0))!=Air ||
            hit.Before.Y<=hit.Target.Y)return "Aim at open water.";
        if(Bag.GetValueOrDefault(Seeds)<1)return "Need wheat seeds for bait.";
        var kind=Random.Shared.Next(10) switch{<6=>Perch,<9=>Trout,_=>SilverEel};
        if(Bag.GetValueOrDefault(kind)>=100000000)return "No room for fish.";
        Spend(Seeds);land.Collect(this,hit.Target.Centre+Vector3.UnitY*(Valley.WaterSurface-.5f),kind);Gathered++;
        return "Caught "+AnimalFood.Label(kind).ToLowerInvariant();
    }
}

public sealed partial class Animal
{
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Fed {get;internal set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasTreat {get;internal set;}
}

public sealed partial class Wildlife
{
    public string Feed(Expedition game,int seat,long id){
        if(game.Land.Animals!=this || seat is <0 or >1 ||
            !kept.TryGetValue(id,out var a) || a.Owner!=seat || !a.Out)return "Choose your tame in the world.";
        var p=game.Players[seat];
        if(Aim(game.Land,p.Eye(),p.Direction(),HandReach).Target!=a)return "Move closer and face your tame.";
        var expected=AnimalFood.Treat(a.Kind,a.Mutated);
        if(p.Held() is >=Tile.WildTreat and <=Tile.CrystalTreat){
            if(p.Creative || p.Held()!=expected || p.Bag.GetValueOrDefault(expected)<1)
                return "Needs "+AnimalFood.Label(expected).ToLowerInvariant();
            if(a.Young || a.Falling || a.Climb!=null)return "Wait for a fully grown animal on the ground.";
            if(a.BreedAfter>activeTicks)return $"Resting   ·   {(a.BreedAfter-activeTicks+9)/10} s left";
            // Only inspect neighbours when an owner offers a treat. Pair the nearest
            // eligible animal and leave the second treat in the pack on failure.
            var radius=4+2*a.Form.Radius;
            var candidates=active.Where(b=>b!=a && b.Owner==seat && b.Out && b.Kind==a.Kind && b.HasTreat &&
                Vector3.DistanceSquared(a.Feet,b.Feet)<=radius*radius)
                .OrderBy(b=>Vector3.DistanceSquared(a.Feet,b.Feet)).ThenBy(b=>b.Id);
            string? issue=null;
            foreach(var b in candidates){
                var result=Breed(game,seat,a.Id,b.Id,out var child);
                if(result==null)return "Young "+child!.Form.Name+"   ·   "+child.Coat;
                issue??=result;
            }
            if(issue!=null)return issue;
            if(a.HasTreat)return a.Name+" already has a treat.";
            p.Spend(expected);
            a.HasTreat=true;
            return a.Name+" is ready for a nearby partner.";
        }
        var food=AnimalFood.Meal(a.Kind,a.Mutated);
        if(p.Creative || p.Held()!=food || p.Bag.GetValueOrDefault(food)<1)return "Needs "+AnimalFood.Label(food).ToLowerInvariant();
        if(a.Fed && a.Health>=a.MaxHealth)return a.Name+" is already fed.";
        p.Spend(food);
        a.Health=a.MaxHealth;
        a.Fed=true;
        return a.Name+" is fed. Shorter rest after the next birth.";
    }
}
