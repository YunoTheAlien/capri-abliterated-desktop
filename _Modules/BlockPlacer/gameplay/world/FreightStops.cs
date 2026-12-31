using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public enum CargoFlow { Load, Unload, Both }
    // At is the rail endpoint. Two adjacent chest sockets run parallel to the
    // track just outside the heavy train's two-block clearance on this side.
    public sealed record FreightStop(Cell At,int Side,CargoFlow Flow,Cell? From=null,Cell? To=null,float Along=0)
    {
        internal Cell Pad(int i)=>At+new Cell(FlowDirections[Side].X*i,0,FlowDirections[Side].Z*i);
        internal Cell[] Base()=>[At,Pad(1),Pad(2),Pad(3),Pad(3)+FlowDirections[(Side+1)%4]];
        [System.Text.Json.Serialization.JsonIgnore] public Cell Fuel=>Pad(3)+new Cell(0,1,0);
        [System.Text.Json.Serialization.JsonIgnore] public Cell Cargo=>Fuel+FlowDirections[(Side+1)%4];
    }
    // The mechanism follows successful item transfers. Its pose is transient,
    // never an inventory, a second transfer or an extra wait in the timetable.
    public readonly record struct Handoff(Route Line,bool Loading,long Started);
    readonly Dictionary<Cell,Handoff> handoffs=[];
    public long FreightTime=>playTime;
    public Handoff? Handling(Cell at)=>handoffs.TryGetValue(at,out var h) && playTime-h.Started<4800?h:null;
    void ShowHandoff(Cell at,Route line,bool loading){
        if(freightStops.ContainsKey(at))handoffs[at]=new(line,loading,playTime);
    }

    readonly Dictionary<Cell,FreightStop> freightStops=[];
    readonly Dictionary<Cell,Cell> stopPads=[];
    readonly HashSet<Cell> sockets=[];
    readonly HashSet<Cell> fuelSockets=[];
    internal bool AcceptsStock(Cell at,Tile item)=>!fuelSockets.Contains(at) || FuelDistance(item)>0;
    public IEnumerable<Cell> FreightStops=>freightStops.Keys;
    public FreightStop? StopAt(Cell at)=>stopPads.TryGetValue(at,out var key)?freightStops[key]:null;
    // A click anywhere on the platform selects the same track endpoint.
    public Contact? StopContact(Contact? hit)=>hit is {} h && StopAt(h.Target) is {} stop
        ?h with{Target=stop.At,Kind=Chest}:hit is {Kind:Flagstone} stone?stone with{Kind=Chest}:hit;

    // Old saves may still contain a chest endpoint. New construction needs
    // a masonry bed. Freight is handled exclusively through the side sockets.
    public bool RailFoundation(Cell at)=>Block(at)==Flagstone && (StopAt(at)==null || StopAt(at) is {From:null} bay && bay.At==at);
    public Cell CargoAt(Cell dock)=>freightStops.TryGetValue(dock,out var stop)?stop.Cargo:dock;
    bool MayUnload(Cell dock)=>!freightStops.TryGetValue(dock,out var stop) ||
        stop.Flow!=CargoFlow.Load && Contents(stop.Cargo)!=null;
    bool MayLoad(Cell dock)=>!freightStops.TryGetValue(dock,out var stop) || stop.Flow!=CargoFlow.Unload;

    void RegisterStop(FreightStop stop){
        freightStops.Add(stop.At,stop);
        foreach(var cell in stop.Base())stopPads.Add(cell,stop.At);
        sockets.Add(stop.Fuel);sockets.Add(stop.Cargo);fuelSockets.Add(stop.Fuel);
    }
    void RestoreStops(FreightStop[]? saved){
        if(saved==null)return;
        foreach(var stop in saved){
            if(stop==null || stop.Side is <0 or >3 || !Enum.IsDefined(stop.Flow) ||
                stop.Base().Any(p=>!Inside(p) || Block(p)!=Flagstone || stopPads.ContainsKey(p)) ||
                new[]{stop.Fuel,stop.Cargo}.Any(p=>!Inside(p) || Block(p) is not (Air or Chest) || sockets.Contains(p)))
                throw new InvalidDataException("Invalid freight stop");
            RegisterStop(stop);
        }
    }
    public string? BuildStop(ExplorerState player,Cell at,int side){
        if(side is <0 or >3)return "Choose a platform side";
        if(System.Numerics.Vector3.DistanceSquared(player.Eye(),at.Centre)>ChestRange*ChestRange)return "Move closer";
        var stop=new FreightStop(at,side,CargoFlow.Both);
        var floor=stop.Base();
        var mast=Enumerable.Range(1,7).Select(i=>stop.Pad(2)+new Cell(0,i,0));
        foreach(var p in floor.Append(stop.Fuel).Append(stop.Cargo).Concat(mast)
            .Append(stop.Fuel+new Cell(0,1,0)).Append(stop.Cargo+new Cell(0,1,0)).Append(stop.Cargo+new Cell(0,2,0))){
            if(!Inside(p) || Block(p)!=Air || Reserved(p) || OnTrack(p) || InBelt(p) || TransportBusy(p) ||
                wheelCells.ContainsKey(p) || player.Touches(p) || Animals.Occupied(p))return "Clear the stop area";
        }
        if(!player.Creative && player.Bag.GetValueOrDefault(Flagstone)<floor.Length)return "Need 5 flagstone";
        foreach(var p in floor)Set(p,Flagstone);
        if(!player.Creative)player.Spend(Flagstone,floor.Length);
        RegisterStop(stop);CargoRevision++;
        return null;
    }
    public string? RemoveStop(Cell at){
        if(!freightStops.TryGetValue(at,out var stop))return "Select a stop";
        if(stop.From==null && RailStop(at))return "Disconnect tracks first";
        if(Routes.Any(r=>r.Schedule?.Berth==at || r.Schedule?.Stops.Any(s=>s.At==at)==true || r.QueuedStops?.Any(s=>s.At==at)==true))
            return "Remove from schedules first";
        if(Block(stop.Fuel)!=Air || Block(stop.Cargo)!=Air)return "Remove both chests first";
        handoffs.Remove(at);freightStops.Remove(at);
        foreach(var p in stop.Base())stopPads.Remove(p);
        sockets.Remove(stop.Fuel);sockets.Remove(stop.Cargo);fuelSockets.Remove(stop.Fuel);
        stationNames.Remove(at);stationLimits.Remove(at);CargoRevision++;
        return null; // All five flagstones remain mineable.
    }
    public string? FitStopChest(ExplorerState player,Cell at,bool fuel){
        if(!freightStops.TryGetValue(at,out var stop))return "Select a stop";
        var p=fuel?stop.Fuel:stop.Cargo;
        if(System.Numerics.Vector3.DistanceSquared(player.Eye(),p.Centre)>ChestRange*ChestRange)return "Move closer";
        if(Block(p)!=Air || player.Touches(p) || Animals.Occupied(p) || reservedTrack.ContainsKey(p) || InBelt(p) || Reserved(p) ||
            wheelCells.ContainsKey(p))return "Clear the chest slot";
        if(!player.Creative && player.Bag.GetValueOrDefault(Chest)<1)return "Carry a chest";
        sockets.Remove(p);
        try{Set(p,Chest);}finally{sockets.Add(p);}
        if(!player.Creative)player.Spend(Chest);
        NameChest(p,fuel?"Train fuel":"Station cargo");CargoRevision++;
        return null;
    }
    public string? SetCargoFlow(Cell at,CargoFlow flow){
        if(!freightStops.TryGetValue(at,out var stop) || !Enum.IsDefined(flow))return "Select a stop";
        freightStops[at]=stop with{Flow=flow};
        TrackChanged();CargoRevision++;
        return null;
    }

    // Top up a working reserve, leaving the rest in the dock for other trains.
    // Never use the cargo chest, even when the consignment is coal.
    void ServiceTrain(Route train,Cell at){
        if(train.Vacant || !freightStops.TryGetValue(at,out var stop))return;
        ChargeTrain(train,stop);
        if(train.FuelRange>=4096 || Contents(stop.Fuel) is not {} bin)return;
        foreach(var item in new[]{FuelPortion,Charcoal,CoalPiece,Coke}){
            int count=Math.Min(bin.GetValueOrDefault(item),(int)Math.Ceiling((4096-train.FuelRange)/train.RangePerFuel(item)));
            if(count<=0 || AddTrainFuel(train,item,count)!=null)continue;
            FittedStock.Remove(bin,item,count);
            if((bin[item]-=count)==0)bin.Remove(item);
            if(train.FuelRange>=4096)break;
        }
    }
    void DockService(Route train){
        if(train.Siding && !train.Fleet)return;
        if(train.Manual is {} cab){
            if(cab.Velocity!=0)return;
            var dock=Cell.At(cab.Here.Point-System.Numerics.Vector3.UnitY);
            if(freightStops.TryGetValue(dock,out var bay) && bay.From==cab.Here.Line.From &&
                bay.To==cab.Here.Line.To && Math.Abs(bay.Along-cab.Here.At)<=.5f)ServiceTrain(train,dock);
            else if(cab.Here.At<=train.HalfLength+.01f)ServiceTrain(train,cab.Here.Line.From);
            else if(cab.Here.At>=cab.Here.Line.Length-train.HalfLength-.01f)ServiceTrain(train,cab.Here.Line.To);
        }else if(train.Home || train.Trip==null && !train.Returning && train.CartPosition==0){
            // A fractional charge can load a direct service without paying for its first full pulse.
            ServiceTrain(train,train.From);
        }else if(train.Trip is {} trip){
            if(!trip.Onward && trip.Distance==trip.Range)ServiceTrain(train,trip.Target);
        }else if(train.Returning && train.ReturnAt==train.Clock+train.Travel ||
            train.Freight.TryPeek(out var front) && front.Due==train.Clock)ServiceTrain(train,train.To);
    }
}
