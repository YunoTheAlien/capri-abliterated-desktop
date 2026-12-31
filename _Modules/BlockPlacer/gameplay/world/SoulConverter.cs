using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Animal
{
    // TODO (unfinished, 54): owner will choose hostile creatures later. No current spawn opts in.
    // Only explicitly hostile mobs qualify. Neither species nor a startled reaction implies hostility.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hostile {get;init;}

    // Keep the bound animal itself. No copy of the creature or its capture crystal enters a chest.
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Cell? Converter {get;internal set;}
}

public sealed partial class Wildlife
{
    public const int ConverterSlots=6;
    public IEnumerable<Animal> CrystalsAt(Cell at)=>kept.Values.Where(a=>a.Converter==at);
    internal bool HoldsCrystal(Cell at)=>kept.Values.Any(a=>a.Converter==at || a.Stand==at);

    public string? MoveCrystal(Expedition game,int seat,Cell at,long id,bool intoDevice){
        if(!AtConverter(game,seat,at) || !kept.TryGetValue(id,out var a) || a.Owner!=seat ||
            a.Mode!=Behaviour.Stored || a.Stand!=null || a.Handler!=null || a.Health<=0 ||
            a.Converter!=(intoDevice?(Cell?)null:at))return "Check crystal";
        if(intoDevice && CrystalsAt(at).Count()>=ConverterSlots)return "Slots full";
        game.Players[seat].UnbindSoul(id);
        a.Converter=intoDevice?at:null;
        game.Land.ConverterChanged(at);
        return null;
    }

    bool AtConverter(Expedition game,int seat,Cell at)=>game.Land.Animals==this && seat is 0 or 1 &&
        game.Players[seat].Trace(game.Land) is {Kind:SoulConverter} hit && hit.Target==at;

    // Called only for an individually confirmed occupant. Revalidate the device,
    // output space, identity and ownership after the confirmation prompt.
    public string? ConvertCrystal(Expedition game,int seat,Cell at,long id){
        if(!AtConverter(game,seat,at) || !kept.TryGetValue(id,out var a) || a.Owner!=seat ||
            a.Converter!=at || a.Mode!=Behaviour.Stored || a.Young || a.Handler!=null || a.Health<=0)
            return "Check adult crystal";
        if(game.Land.PedestalCharge(at)>0)return "Take the output first";
        game.Players[seat].UnbindSoul(id);
        Consume(game.Land,at,a);
        return null;
    }

    readonly HashSet<Cell> drains=[];
    public bool AreaDrain(Cell at)=>drains.Contains(at);
    internal void DisableDrain(Cell at)=>drains.Remove(at);
    public string? SetAreaDrain(Expedition game,int seat,Cell at,bool enabled){
        if(!AtConverter(game,seat,at))return "Move closer";
        if(enabled)drains.Add(at);else drains.Remove(at);
        game.Land.ConverterChanged(at);
        return null;
    }

    void DrainNearby(Valley land){
        foreach(var at in drains){
            if(land.PedestalCharge(at)>0)continue;
            Animal? target=null;
            float best=36;
            foreach(var a in active){
                if(!a.Hostile || a.Owner!=-1 || a.Handler!=null || a.Mode!=Behaviour.Wild ||
                    !a.Out || a.Burrow>0 || a.Health<=0 || a.Young)continue;
                float distance=Vector3.DistanceSquared(at.Centre,a.Centre);
                if(distance>best || !OpenBetween(land,at.Centre,a.Centre))continue;
                best=distance;target=a;
            }
            if(target!=null)Consume(land,at,target);
        }
    }

    void Consume(Valley land,Cell at,Animal a){
        Remember(a);
        a.Health=0;a.Converter=null;
        active.Remove(a);kept.Remove(a.Id);
        killedOn[a.Id]=land.MarketDay;
        land.FillConverter(at);
    }
}

public sealed partial class Valley
{
    internal void ConverterChanged(Cell at){
        CargoRevision++;
        Changed?.Invoke(at);
    }
    internal void FillConverter(Cell at)=>SetCharge(at,CrystalCapacity);
}
