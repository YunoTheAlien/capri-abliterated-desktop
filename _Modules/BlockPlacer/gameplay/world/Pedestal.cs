using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.ExplorerState;

namespace BlockPlacer.Gameplay;

[Flags]
public enum Rune { None=0, Vitality=1, Stride=2 }

public sealed record Inscription(string Name,Formula Cost,int Health=0,int SpeedPercent=0)
{
    public string Bonus=>Health>0?$"+{Health} health":$"+{SpeedPercent}% speed";
}

public sealed partial class Animal
{
    [JsonInclude] public Rune Runes {get;internal set;}
    public bool Has(Rune rune)=>(Runes & rune)==rune;
    [JsonIgnore] public int MaxHealth=>Form.Health+(Has(Rune.Vitality)?Wildlife.Inscriptions[Rune.Vitality].Health:0);
    [JsonIgnore] public int SpeedBonus=>Has(Rune.Stride)?Wildlife.Inscriptions[Rune.Stride].SpeedPercent:0;
    public float Pace(bool following)=>(following?Math.Max(2.8f,Form.Speed):Form.Speed)*(1+SpeedBonus/100f);
}

public sealed partial class Wildlife
{
    public static readonly IReadOnlyDictionary<Rune,Inscription> Inscriptions=new Dictionary<Rune,Inscription>{
        [Rune.Vitality]=new("Vitality",new(Pedestal,1,0,new(2,Berries),new(1,Flower)),Health:2),
        [Rune.Stride]=new("Stride",new(Pedestal,1,0,new(1,Feather),new(1,Flint)),SpeedPercent:25)
    };

    // Bound crystals stay outside the stack of empty ones. The creature id
    // distinguishes two homes of the same tier, including after a reload.
    public string? ReturnToCrystal(Expedition game,int seat,long id,Tile home){
        if(game.Land.Animals!=this || seat is <0 or >1 || !kept.TryGetValue(id,out var animal) ||
            animal.Owner!=seat || animal.Soul!=home || !Crystals.ContainsKey(home))return "Crystal changed";
        if(!animal.Out)return animal.Stand!=null?"Take the crystal from its pedestal first":"Already in its crystal";
        return Order(game.Land,game.Players[seat],seat,id,Behaviour.Stored);
    }

    // Resolve both the socket and all ingredient sources again at the moment of use.
    public string? Inscribe(Valley land,ExplorerState p,int seat,long id,Cell at,Rune rune){
        if(!Inscriptions.TryGetValue(rune,out var recipe))return "Choose a rune";
        if(land.Animals!=this || seat is <0 or >1 || !kept.TryGetValue(id,out var a) || a.Owner!=seat ||
            a.Mode!=Behaviour.Display || a.Stand!=at || p.Trace(land) is not {Kind:Pedestal} h || h.Target!=at)
            return "Use the pedestal holding your crystal";
        if(a.Has(rune))return "Already applied";
        if(!p.Creative){
            var supplies=p.Supplies(land);
            foreach(var part in recipe.Cost.Parts)
                if(supplies.Available(part)<part.Count)return "Missing materials";
            supplies.Pay(recipe.Cost,1);
        }
        a.Runes|=rune;
        a.Health+=recipe.Health;
        return null;
    }
}
