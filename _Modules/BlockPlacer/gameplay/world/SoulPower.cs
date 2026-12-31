using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed record ChargedStand(Cell At,double Charge);
    readonly Dictionary<Cell,double> pedestalCharge=[];
    public double PedestalCharge(Cell at)=>pedestalCharge.GetValueOrDefault(at);
    public bool PedestalOccupied(Cell at)=>pedestalCharge.ContainsKey(at) || Animals.HoldsCrystal(at);

    void SetCharge(Cell at,double charge){
        if(charge>=MinCharge)pedestalCharge[at]=charge;
        else pedestalCharge.Remove(at);
        CargoRevision++;
        Changed?.Invoke(at);
    }

    static bool UsingStand(Valley land,ExplorerState player,Cell at)=>
        player.Trace(land) is {Kind:Pedestal} hit && hit.Target==at;

    internal static string? GiveCrystal(ExplorerState player,double charge){
        if(player.Bag.GetValueOrDefault(ChargedCrystal)>=100000000)return "Inventory full";
        FittedStock.Append(player.Bag,ChargedCrystal,[new(new(ChargedCrystal){Charge=charge},1)]);
        player.Give(ChargedCrystal);
        return null;
    }

    public string? InsertCrystal(ExplorerState player,Cell at){
        if(!UsingStand(this,player,at))return "Move closer";
        if(PedestalOccupied(at))return "Pedestal occupied";
        if(player.Bag.GetValueOrDefault(ChargedCrystal)<1 ||
            player.Fitted(ChargedCrystal) is not {Charge:>=MinCharge and <=CrystalCapacity} part)return "Carry a charged crystal";
        player.Spend(ChargedCrystal);
        SetCharge(at,part.Charge);
        return null;
    }
    public string? TakeCrystal(ExplorerState player,Cell at){
        if(player.Trace(this) is not {Kind:Pedestal or SoulConverter} hit || hit.Target!=at)return "Move closer";
        if(!pedestalCharge.TryGetValue(at,out var charge))return "No charge";
        if(GiveCrystal(player,charge) is {} error)return error;
        SetCharge(at,0);
        return null;
    }

    // Check the two outer socket edges only, at ground or counter height.
    // The freight clock calls this for a stationary train even without a fuel chest.
    void ChargeTrain(Route train,FreightStop stop){
        if(pedestalCharge.Count==0 || train.Kit.Soul==null || train.Kit.Battery is not {} battery)return;
        double room=BatteryCapacity(battery.Item)-battery.Charge;
        if(room<=0)return;
        var outside=stop.Fuel+FlowDirections[stop.Side];
        for(int i=0;i<2;i++,outside+=FlowDirections[(stop.Side+1)%4])
        for(int y=-1;y<=0;y++){
            var at=outside+new Cell(0,y,0);
            if(!pedestalCharge.TryGetValue(at,out double source) || Block(at)!=Pedestal)continue;
            double take=Math.Min(source,room);
            train.Kit=train.Kit with{Battery=battery with{Charge=battery.Charge+take}};
            SetCharge(at,source-take);
            return;
        }
    }
}
