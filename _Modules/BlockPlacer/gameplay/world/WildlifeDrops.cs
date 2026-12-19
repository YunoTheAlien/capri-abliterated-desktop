using static BlockPlacer.Gameplay.Species;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Wildlife
{
    // The Field Guide and the player both read this list. Keep the existing
    // trophy, coat and food amounts independent of extra crafting materials.
    public static IEnumerable<(Tile Item,int Count)> Drops(Species kind,bool young=false){
        var form=Breeds[kind];
        if(kind is not (Crab or GiantCrab or Golem))yield return (AnimalBone,1);
        yield return (form.Trophy,1);
        yield return (form.Coat,1);
        if(form.Meat>0)yield return (RawMeat,form.Meat);
        if(AnimalFood.HasPrimeCut(form))yield return (PrimeMeat,1);

        if(young)yield break;
        // These are raw materials. Higher tiers of processing belong at a station.
        if(kind is Duck or Chicken or Fox or Cerbear or Prowler or CrestRunner or ThreeHorn or
            ClubTail or PlateBack or CrestGrazer or LongNeck or SailBack or Tyrannosaur or Stag or Goat or
            Beaver or Moose or Zebra or Elephant or Alligator or Boar or Grizzly or Bison or Mammoth or Pachy)
            yield return (AnimalFat,form.Mass>=8?2:1);
        if(kind is Fox or Ferret or Cerbear or Prowler or Raptor or Tyrannosaur or SailBack or Drake or Lynx or Otter or Cinderbell or Ribbonkite
            or Raccoon or Skunk or Badger or Beaver or Alligator or Species.Monitor or Boar or Wolf or Leopard or Grizzly or Mammoth)
            yield return (AnimalTooth,1);
        if(kind is Compy or Raptor or Prowler or Cerbear or Drake or Lynx or Cinderbell or Ribbonkite
            or Badger or Owl or Alligator or Species.Monitor or Wolf or Leopard or Grizzly)
            yield return (AnimalClaw,1);
    }
}
