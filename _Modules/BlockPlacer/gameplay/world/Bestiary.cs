using System.Numerics;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Gameplay;

public sealed partial class Wildlife
{
    // How often a kind turns up on the surface, as a share of a common kind's chance (owner, row 119: common 100,
    // uncommon 75, rare 50, epic 25, unique 10, legendary 5). Dinosaurs live by the underworld's lava; on the surface
    // the small ones near a player's height are rare, the rest epic and the tyrant legendary.
    public enum Rarity { Common, Uncommon, Rare, Epic, Unique, Legendary }
    static readonly int[] rarityWeight=[100,75,50,25,10,5];
    // Each creature's tier is in the creature table. Owner (question 975): "mammoth is more dino like move that more so
    // to epic, larger dino era species are rarer."
    public static Rarity RarityOf(Species kind)=>Creatures.Of(kind).Rarity;
    public static int RarityWeight(Species kind)=>rarityWeight[(int)RarityOf(kind)];
    public static string HabitatHint(Species kind)=>ShoreKind(kind)?"Riverbank":
        Creatures.Of(kind).Habitat is {} home?"Favours "+home:"Open ground";
    // A site's family from the spawn table (Creatures.cs): the riverbank's pool on half the sites near a bank, else the
    // pool of the site's ground. Spawns limited by time or light count only when they fit.
    static Creatures.Pick? Encounter(Valley land,int cx,int cz,double bankRoll,double choice){
        int x=cx*16+8,z=cz*16+8;
        var profile=land.Profile;
        var site=profile.Surface(x,z)>=RiverProfile.Snow-7?"highland":
            profile.Wet(x,z)>.28?"wetland":profile.Heat(x,z)<-.1?"woodland":"meadow";
        bool night=NightNow(land);
        return Creatures.Choose(bankRoll<.5 && NearBank(land,cx,cz)?"riverbank":site,choice,night,night?4:15);
    }
    static bool NightNow(Valley land)=>land.UntilDusk==0;
    public static bool ShoreKind(Species kind)=>Creatures.Shore(kind);
    public static bool HasPrimaries(Species kind)=>kind is Toucan or Owl or Puffin or BlueJay or Flamingo;
    static bool NearBank(Valley land,int cx,int cz){
        for(int x=2;x<16;x+=5)for(int z=2;z<16;z+=5)
            if(land.Top(cx*16+x,cz*16+z)<=RiverProfile.Sea+1)return true;
        return false;
    }

    // Crystal forms come from the table: crystal_name, crystal_height and crystal_glide, with speed times 1.18 on the
    // shore and 1.09 elsewhere, and glide times 0.7 unless set.
    public static Breed FormOf(Species kind,bool mutated)=>Creatures.Form(kind,mutated,false,null);
    public static Breed FormOf(Species kind,bool mutated,string? creature)=>Creatures.Form(kind,mutated,false,creature);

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
