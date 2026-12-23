using System.Numerics;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Gameplay;

public sealed partial class Wildlife
{
    // Preferred terrain influences which family takes an existing site. It
    // never creates a new site or adds a second pack to a busy sector.
    enum Habitat { Meadow, Wetland, Woodland, Highland, Riverbank }
    readonly record struct FamilyRule(Species Kind,int Low,int High,Habitat Home);
    static readonly FamilyRule[] landKinds=[
        new(Compy,3,4,Habitat.Wetland),new(CrestRunner,2,2,Habitat.Meadow),
        new(Raptor,2,3,Habitat.Highland),new(ThreeHorn,2,3,Habitat.Meadow),
        new(ClubTail,1,2,Habitat.Woodland),new(PlateBack,2,3,Habitat.Woodland),
        new(CrestGrazer,2,3,Habitat.Wetland),new(SkyBeak,2,2,Habitat.Highland),
        new(LongNeck,2,3,Habitat.Wetland),new(MothMouse,2,4,Habitat.Woodland),
        new(Prowler,1,1,Habitat.Woodland),new(Tyrannosaur,1,1,Habitat.Meadow),
        new(Cerbear,1,1,Habitat.Woodland),new(Golem,1,1,Habitat.Highland),
        new(Harpy,1,2,Habitat.Highland),new(Centaur,1,2,Habitat.Meadow),
        new(Arachne,1,1,Habitat.Wetland),new(Wolfkin,1,2,Habitat.Woodland),
        new(Stag,2,3,Habitat.Woodland),new(Goat,2,3,Habitat.Highland),
        new(Panda,1,2,Habitat.Woodland),new(Lynx,1,1,Habitat.Highland),
        new(Cinderbell,1,1,Habitat.Highland),new(Ribbonkite,1,1,Habitat.Highland),
        new(Raccoon,1,2,Habitat.Woodland),new(Skunk,1,2,Habitat.Woodland),
        new(Badger,1,1,Habitat.Meadow),new(Moose,1,2,Habitat.Wetland),
        new(Zebra,2,4,Habitat.Meadow),new(Elephant,2,3,Habitat.Meadow),
        new(Toucan,2,3,Habitat.Woodland),new(Owl,1,1,Habitat.Woodland),
        new(BlueJay,2,4,Habitat.Woodland),new(Species.Monitor,1,1,Habitat.Highland),
        new(Boar,2,3,Habitat.Woodland),new(Wolf,2,3,Habitat.Woodland),
        new(Leopard,1,1,Habitat.Highland),new(Grizzly,1,1,Habitat.Highland),
        new(Bison,2,4,Habitat.Meadow),new(Mammoth,2,3,Habitat.Highland),
        new(Pachy,2,3,Habitat.Meadow)
    ];
    static readonly FamilyRule[] riverKinds=[
        new(SailBack,1,1,Habitat.Riverbank),new(Drake,1,1,Habitat.Riverbank),
        new(GiantCrab,1,1,Habitat.Riverbank),new(Siren,1,2,Habitat.Riverbank),
        new(Lamia,1,1,Habitat.Riverbank),new(Otter,2,3,Habitat.Riverbank),
        new(Beaver,1,2,Habitat.Riverbank),new(Puffin,2,4,Habitat.Riverbank),
        new(Flamingo,2,4,Habitat.Riverbank),new(Alligator,1,1,Habitat.Riverbank)
    ];
    // How often a kind turns up on the surface, as a share of a common kind's chance (owner, row 119: common 100,
    // uncommon 75, rare 50, epic 25, unique 10, legendary 5). Dinosaurs live by the underworld's lava; on the surface
    // the small ones near a player's height are rare, the rest epic and the tyrant legendary.
    public enum Rarity { Common, Uncommon, Rare, Epic, Unique, Legendary }
    static readonly int[] rarityWeight=[100,75,50,25,10,5];
    public static Rarity RarityOf(Species kind)=>kind switch{
        Wolf or Badger or Moose or Panda or Lynx or Species.Monitor or Alligator or Elephant or Leopard=>Rarity.Uncommon,
        Grizzly or Cinderbell or Ribbonkite or Compy or CrestRunner=>Rarity.Rare,
        // Owner (question 975): "mammoth is more dino like move that more so to epic, larger dino era species are rarer."
        Mammoth or Raptor or Pachy or ThreeHorn or PlateBack or ClubTail or CrestGrazer or SkyBeak or LongNeck or SailBack or Drake=>Rarity.Epic,
        Centaur or Harpy or Wolfkin or Siren or Lamia or Arachne or Cerbear or Golem or Prowler or GiantCrab=>Rarity.Unique,
        Tyrannosaur=>Rarity.Legendary,
        _=>Rarity.Common
    };
    public static int RarityWeight(Species kind)=>rarityWeight[(int)RarityOf(kind)];
    public static string HabitatHint(Species kind){
        if(ShoreKind(kind))return "Riverbank";
        foreach(var rule in landKinds)if(rule.Kind==kind)return "Favours "+rule.Home.ToString().ToLowerInvariant();
        return "Open ground";
    }
    // The everyday families: small meadow animals, the fox and the shore's ducks and crabs, all common.
    static readonly FamilyRule[] everyday=[
        new(Rabbit,2,3,Habitat.Meadow),new(Chicken,2,3,Habitat.Meadow),new(Squirrel,2,3,Habitat.Woodland),
        new(Ferret,2,3,Habitat.Meadow),new(Fox,1,1,Habitat.Woodland)];
    static readonly FamilyRule[] everydayShore=[new(Duck,2,3,Habitat.Riverbank),new(Crab,2,3,Habitat.Riverbank)];
    // A site's family, every kind that can live there weighted by its rarity and three times over where it favours the
    // ground.
    static FamilyRule Encounter(Valley land,int cx,int cz,double bankRoll,double choice){
        int x=cx*16+8,z=cz*16+8;
        var profile=land.Profile;
        var site=profile.Surface(x,z)>=RiverProfile.Snow-7?Habitat.Highland:
            profile.Wet(x,z)>.28?Habitat.Wetland:profile.Heat(x,z)<-.1?Habitat.Woodland:Habitat.Meadow;
        var pool=bankRoll<.5 && NearBank(land,cx,cz)?everydayShore.Concat(riverKinds).ToArray():everyday.Concat(landKinds).ToArray();
        const int preference=3;
        int Weight(FamilyRule rule)=>RarityWeight(rule.Kind)*(rule.Home==site || rule.Home==Habitat.Riverbank?preference:1);
        int total=pool.Sum(Weight);
        int ticket=(int)(choice*total);
        foreach(var rule in pool){
            ticket-=Weight(rule);
            if(ticket<0)return rule;
        }
        throw new InvalidOperationException("Invalid site roll");
    }
    public static bool ShoreKind(Species kind)=>kind is Duck or Crab or Siren or Lamia or SailBack or GiantCrab or Drake or Otter
        or Beaver or Puffin or Flamingo or Alligator;
    public static bool HasPrimaries(Species kind)=>kind is Toucan or Owl or Puffin or BlueJay or Flamingo;
    static bool NearBank(Valley land,int cx,int cz){
        for(int x=2;x<16;x+=5)for(int z=2;z<16;z+=5)
            if(land.Top(cx*16+x,cz*16+z)<=RiverProfile.Sea+1)return true;
        return false;
    }

    // Use the destination to restore the form for existing captured creatures.
    // Keep established IDs, crystal tiers, names given by players and health.
    static class BasinForms
    {
        internal static readonly Dictionary<Species,Breed> All=Breeds.ToDictionary(b=>b.Key,b=>{
            var (kind,form)=b;
            var name=kind switch{
                Fox=>"Forktail fox",Rabbit=>"Sail hare",Ferret=>"Dusk glider",Squirrel=>"Fan squirrel",
                Chicken=>"Veil hen",Duck=>"Reed diver",Crab=>"Tide crab",CrestRunner=>"Tide runner",
                Compy=>"Glasswing compy",
                Raptor=>"Veil raptor",Tyrannosaur=>"Rift tyrant",
                ThreeHorn=>"Crown grazer",
                ClubTail=>"Shieldback",
                PlateBack=>"Ribbonback",
                CrestGrazer=>"Chime grazer",
                SailBack=>"Tide sail",
                SkyBeak=>"Lantern wing",
                LongNeck=>"Moon grazer",
                MothMouse=>"Aurora mouse",
                Prowler=>"Deep prowler",
                Drake=>"Reef drake",
                Stag=>"Starbough stag",Goat=>"Moonhorn goat",Panda=>"Orchid panda",
                Lynx=>"Frostveil lynx",Otter=>"Tideglow otter",
                Raccoon=>"Duskmask",Skunk=>"Comet skunk",Badger=>"Pumice badger",Beaver=>"Reed beaver",
                Moose=>"Canopy moose",Zebra=>"Prism zebra",Elephant=>"Opal elephant",
                Toucan=>"Prism toucan",Owl=>"Star owl",Puffin=>"Glacier puffin",BlueJay=>"Dusk jay",
                Flamingo=>"Glass flamingo",Alligator=>"Glowjaw",Species.Monitor=>"Slate monitor",
                Boar=>"Copper boar",Wolf=>"Mist wolf",Leopard=>"Nebula leopard",Grizzly=>"Amber bear",
                Bison=>"Storm bison",Mammoth=>"Moon mammoth",Pachy=>"Glass dome",
                Cinderbell=>"Roseglass bell",Ribbonkite=>"Aurora kite",
                GiantCrab=>"Abyss crab",
                Cerbear=>"Night cerbear",
                Golem=>"Fault walker",
                Harpy=>"Wind harpy",
                Siren=>"Reef siren",Lamia=>"Tide lamia",Centaur=>"Starlit centaur",
                Arachne=>"Glassweaver",Wolfkin=>"Frost wolfkin",
                _=>throw new ArgumentOutOfRangeException()
            };
            return form with {Name=name,Height=kind==Panda?.84f:form.Height,Speed=form.Speed*(ShoreKind(kind)?1.18f:1.09f),
                GlideSpeed=kind switch{Rabbit or Squirrel or Ferret or Compy=>2.35f,
                    _=>form.GlideSpeed*.7f}};
        });
    }
    public static Breed FormOf(Species kind,bool mutated)=>mutated?BasinForms.All[kind]:Breeds[kind];

    // Check the torso and head, including the edges of a large animal.
    static bool Fits(Valley land,Vector3 feet,Breed form){
        int y=(int)MathF.Floor(feet.Y),top=(int)MathF.Ceiling(feet.Y+form.Height);
        float r=form.Radius>.5f?form.Radius:0;
        for(int z=(int)MathF.Floor(feet.Z-r);z<=(int)MathF.Floor(feet.Z+r);z++)
        for(int x=(int)MathF.Floor(feet.X-r);x<=(int)MathF.Floor(feet.X+r);x++)
        for(int h=y;h<top;h++)
            if(!Free(land,x,h,z) && !(h==y && feet.Y>h && land.Block(x,h,z)==Tile.Water))return false;
        return true;
    }
}
