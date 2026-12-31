using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed record SlotOrder(Tile A,Tile B,Tile C,Tile D=Air,Tile E=Air);
    public sealed record TrainKit(FittedPart? Rack=null,FittedPart? Motor=null,FittedPart? Tank=null,
        FittedPart? Saver=null,SlotOrder? Order=null,FittedPart? Soul=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        FittedPart? Battery=null){
        [System.Text.Json.Serialization.JsonIgnore] public Tile Grade=>Rack?.Item??Air;
        [System.Text.Json.Serialization.JsonIgnore] public int Used=>(Motor!=null?1:0)+(Tank!=null?1:0)+(Saver!=null?1:0)+(Soul!=null?1:0);
        public FittedPart? Part(Tile kind)=>kind switch{
            TrainMotor=>Motor,TrainTank=>Tank,FuelSaver=>Saver,SoulEngine=>Soul,_=>CapacityRack.IsRack(kind)?Rack:null
        };
        // Saves predating free placement have the fittings but no slot order.
        IEnumerable<Tile> Items()=>new[]{Grade,Motor?.Item??Air,Tank?.Item??Air,Saver?.Item??Air,Soul?.Item??Air}.Where(t=>t!=Air);
        public Tile[] Slots(){
            if(Order is {} o)return [o.A,o.B,o.C,o.D,o.E];
            var items=new Tile[5];int i=0;
            foreach(var kind in Items())items[i++]=kind;
            return items;
        }
        internal TrainKit Replace(Tile old,Tile next,FittedPart? part,Tile[] slots){
            var updated=this;
            foreach(var kind in new[]{old,next}){
                var value=kind==next?part:null;
                updated=kind switch{
                    Air=>updated,TrainMotor=>updated with{Motor=value},TrainTank=>updated with{Tank=value},
                    FuelSaver=>updated with{Saver=value},SoulEngine=>updated with{Soul=value},_=>updated with{Rack=value}
                };
            }
            // Preserve chosen positions, closing holes only when a slot disappears.
            int count=1+CapacityRack.Level(updated.Grade);
            for(int i=count;i<slots.Length;i++)if(slots[i]!=Air){
                slots[Array.IndexOf(slots,Air)]=slots[i];slots[i]=Air;
            }
            return updated with{Order=updated.Rack==null?null:new(slots[0],slots[1],slots[2],slots[3],slots[4])};
        }
        // Driving or charging can change the meter while the inventory stays open.
        public bool SameFittings(TrainKit other)=>this==other || Battery!=null && other.Battery!=null &&
            (this with{Battery=Battery with{Charge=other.Battery.Charge}})==other;
        internal bool Valid()=>CapacityRack.Valid(Rack) && Used<=CapacityRack.Level(Grade) &&
            (Motor==null || Motor.Item==TrainMotor && Motor.Valid()) &&
            (Tank==null || Tank.Item==TrainTank && Tank.Valid()) &&
            (Saver==null || Saver.Item==FuelSaver && Saver.Valid()) &&
            (Soul==null || Soul.Item==SoulEngine && Soul.Valid()) &&
            (Battery==null || Soul!=null && BatteryCapacity(Battery.Item)>0 && Battery.Valid()) &&
            (Order==null || Rack!=null && Slots().Skip(1+CapacityRack.Level(Grade)).All(i=>i==Air) &&
                Slots().Where(t=>t!=Air).Order().SequenceEqual(Items().Order()));
    }
    public sealed partial class Route
    {
        public TrainKit Kit {get;internal set;}=new();
        public bool Locomotive=>!Vacant && Heavy && (!Siding || Fleet);
        internal float Pace=>Kit.Motor==null?2f:2.5f;
        // Legacy journeys encode progress in their cargo and return clock.
        // A suspended timetable has its own position and can be loaded safely.
        public bool CanEditCargo=>Rail && !Vacant && Manual!=null && !OnSchedule && !Recalling &&
            Speed==0 && MapTarget==null && !Returning && Trip==null && (Schedule!=null || !Bound && Sections.Count==0 && CartPosition==0);
        public IEnumerable<Tile> Cargo=>Freight.Select(s=>s.Part.Item);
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
    public string? TransferCargo(Valley land,Valley.Route train,Tile kind,bool take,bool all=false){
        // Automatic routes derive progress from freight and due times. Only edit
        // the queue while a stopped manual cab owns its position.
        if(!land.HasRoute(train) || !train.CanEditCargo)return "Park on a free line or use a station";
        if(train.Liquid)return "Use a water stop";
        if(train.Freight.Any(s=>s.Part.Item!=kind))return "Check cargo";
        if(kind is Air or Floor or Letterbox || train.CargoItem is {} cargo && cargo!=kind)return "Check cargo";
        if(take){
            int n=all?train.Count:1;
            if(train.Count==0 || Bag.GetValueOrDefault(kind)>100000000-n)return "Check cargo";
            var moved=new List<PartRun>(n);
            for(int i=0;i<n;i++)moved.Add(new(train.Freight.Dequeue().Part,1));
            FittedStock.Append(Bag,kind,moved);
            Give(kind,n);
        }else{
            int n=Math.Min(train.Capacity-train.Count,Math.Min(Bag.GetValueOrDefault(kind),all?int.MaxValue:1));
            if(n<=0)return "Check capacity";
            for(int i=0;i<n;i++){
                train.Freight.Enqueue(new(FittedStock.First(Bag,kind)??new(kind),train.Clock+train.Travel));
                Spend(kind);
            }
        }
        land.Refit(train,train.Kit);
        return null;
    }

    public string? FitTrain(Valley land,Valley.Route train,Tile socket,Tile next){
        if(!UpgradeItems.Accepts(UpgradeItems.Locomotive,socket) ||
            next!=Air && UpgradeItems.Needs(next)!=UpgradeItems.Needs(socket))return "Wrong fitting";
        var slots=train.Kit.Slots();
        var index=Array.IndexOf(slots,train.Kit.Part(socket)?.Item??Air);
        return FitTrainSlot(land,train,index,next);
    }

    public string? SlotBattery(Valley land,Valley.Route train,Tile next){
        if(!land.HasRoute(train) || !train.Locomotive || train.Kit.Soul==null)return "Fit a soul engine";
        if(next!=Air && Valley.BatteryCapacity(next)==0)return "Choose a battery";
        return Exchange(train.Kit.Battery,next,part=>land.Refit(train,train.Kit with{Battery=part}));
    }

    public string? FitTrainSlot(Valley land,Valley.Route train,int index,Tile next,int moveFrom=-1){
        if(!land.HasRoute(train) || !train.Locomotive)return "Select a locomotive";
        if(train.Manual!=null && !train.OnSchedule)return "Return to automatic first";
        var kit=train.Kit;
        var slots=kit.Slots();
        if(index<0 || index>CapacityRack.Level(kit.Grade))return "Upgrade capacity first";
        Tile old=slots[index];
        if(moveFrom>=0){
            if(moveFrom>CapacityRack.Level(kit.Grade) || moveFrom==index || slots[moveFrom]==Air)return "Check slot";
            (slots[index],slots[moveFrom])=(slots[moveFrom],slots[index]);
            land.Refit(train,kit with{Order=new(slots[0],slots[1],slots[2],slots[3],slots[4])});return null;
        }
        if(next!=Air && !UpgradeItems.Accepts(UpgradeItems.Locomotive,next))return "Wrong fitting";
        if(next!=Air && kit.Part(next) is {} duplicate && duplicate.Item!=old)return "Already fitted";
        if(old==SoulEngine && kit.Battery!=null)return "Take the battery first";
        if(old==TrainTank && train.TankRequired)return train.Liquid?"Locked · unload water first":"Locked · change water orders first";
        if((old==TrainMotor || next==TrainMotor) && (!train.Home || train.Schedule is {Index:not 0} or {EnRoute:true}))
            return "Hold departure and wait for return";
        slots[index]=next;
        var grade=slots.FirstOrDefault(CapacityRack.IsRack);
        if(train.Count>CapacityRack.Freight(grade) || slots.Count(t=>t!=Air && !CapacityRack.IsRack(t))>CapacityRack.Level(grade))
            return "Locked · unload cargo or fittings";
        return Exchange(kit.Part(old),next,part=>land.Refit(train,kit.Replace(old,next,part,slots)));
    }
}
