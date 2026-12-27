using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed record TrainKit(FittedPart? Rack=null,FittedPart? Motor=null,FittedPart? Tank=null){
        [System.Text.Json.Serialization.JsonIgnore] public Tile Grade=>Rack?.Item??Air;
        [System.Text.Json.Serialization.JsonIgnore] public int Used=>(Motor!=null?1:0)+(Tank!=null?1:0);
        internal bool Valid()=>CapacityRack.Valid(Rack) && Used<=CapacityRack.Level(Grade) &&
            (Motor==null || Motor.Item==TrainMotor && Motor.Valid()) &&
            (Tank==null || Tank.Item==TrainTank && Tank.Valid());
    }
    public sealed partial class Route
    {
        public TrainKit Kit {get;internal set;}=new();
        public bool Locomotive=>Heavy && (!Siding || Fleet);
        internal float Pace=>Kit.Motor==null?2f:2.5f;
        public bool Liquid=>Freight.TryPeek(out var unit) && unit.Liquid;
    }
    internal void Refit(Route line,TrainKit kit){
        line.Kit=kit;CargoRevision++;TrackChanged();
    }

    // One tank holds a barrel. Dry freight takes priority. With an empty
    // loading chest, pump from a neighbouring vessel instead of minting items.
    public const int TankSize=12;
    IEnumerable<Cell> Vessels(Cell dock){
        foreach(var step in FlowDirections){
            var p=dock+step;
            if(rainStores.ContainsKey(p))yield return p;
        }
    }
    int Available(Route line,out Tile item,out bool liquid){
        if(!MayLoad(line.From) || Contents(CargoAt(line.From)) is not {} stock){item=Air;liquid=false;return 0;}
        liquid=stock.Count==0 && line.Kit.Tank!=null;
        item=liquid?Water:stock.Keys.FirstOrDefault();
        return liquid?Math.Min(TankSize,Vessels(line.From).Sum(RainWater)):
            Math.Min(line.Capacity,stock.GetValueOrDefault(item));
    }
    bool Pump(Cell dock,bool fill){
        foreach(var at in Vessels(dock)){
            int level=RainWater(at);
            if(fill?level>=RainCapacity(Block(at)):level==0)continue;
            rainStores[at]=level+(fill?1:-1);RainRevision++;Changed?.Invoke(at);return true;
        }
        return false;
    }
}

public sealed partial class ExplorerState
{
    // Air is an explicit request to clear this socket.
    public string? FitTrain(Valley land,Valley.Route train,Tile socket,Tile next){
        if(!land.HasRoute(train) || !train.Locomotive)return "Select a locomotive";
        if(train.Manual!=null && !train.OnSchedule)return "Return to automatic first";
        var kit=train.Kit;
        bool rack=CapacityRack.IsRack(socket);
        if(!rack && socket is not (TrainTank or TrainMotor) ||
            next!=Air && (rack?!CapacityRack.IsRack(next):socket!=next))return "Wrong fitting";
        if(rack){
            if(train.Count>CapacityRack.Freight(next) || kit.Used>CapacityRack.Level(next))
                return "Locked · unload cargo or fittings";
            return Exchange(kit.Rack,next,part=>land.Refit(train,kit with{Rack=part}));
        }
        if(next!=Air && kit.Used>=CapacityRack.Level(kit.Grade))return "Upgrade capacity first";
        if(socket==TrainTank){
            if(train.Liquid)return "Locked · unload water first";
            return Exchange(kit.Tank,next,part=>land.Refit(train,kit with{Tank=part}));
        }
        if(!train.Home || train.Schedule is {Index:not 0} or {EnRoute:true})return "Hold departure and wait for return";
        return Exchange(kit.Motor,next,part=>land.Refit(train,kit with{Motor=part}));
    }
}
