
namespace BlockPlacer.Gameplay;

public sealed partial class Wildlife
{
    // The Field Guide and the player both read this list, from the creature table's drop lines; adult drops skip the young.
    public static IEnumerable<(Tile Item,int Count)> Drops(Species kind,bool young=false,string? creature=null)=>Creatures.Drops(kind,young,creature);
}
