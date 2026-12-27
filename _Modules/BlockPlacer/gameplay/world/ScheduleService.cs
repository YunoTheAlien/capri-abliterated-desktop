using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    bool OrderClear(Route train,RailExit start,float end){
        var line=start.Line;
        var schedule=train.OnSchedule?train.Schedule:null;
        if(schedule!=null)schedule.BlockedBy=null;
        if(!(end>start.At?line.RunsForward:line.RunsBack)){
            if(schedule!=null)schedule.Wait=TrainWait.NoRoute;
            train.Manual!.Moves.Clear();train.Manual.Goal=null;
            return false;
        }
        if(line.Stopped || train.Stopped){
            if(schedule!=null)schedule.Wait=TrainWait.Signal;
            return false;
        }
        float edge=start.At+Math.Sign(end-start.At)*(train.HalfLength+.5f);
        foreach(var zone in line.Sections){
            if(zone.End<Math.Min(edge,start.At) || zone.Start>Math.Max(edge,start.At))continue;
            if(zone.Blocker(train) is {} other){
                if(schedule!=null){schedule.BlockedBy=other;schedule.Wait=TrainWait.Block;}
                return false;
            }
        }
        if(schedule!=null)schedule.Wait=TrainWait.None;
        return true;
    }
    bool PlanHop(Route train,int next){
        var plan=train.Schedule!;
        var cab=train.Manual!;
        var target=plan.EnRoute?plan.Platform:plan.Stops[next].At;
        RunPath? route=null;
        if(Claimed(target,train)){
            // Named queues may use another connected waiting road.
            if(!plan.EnRoute && plan.Stops[next].Action==StopAction.Pass &&
                train.Via is string name && StationName(target)==name){
                foreach(var alternate in Stations(name)){
                    if(Claimed(alternate,train) || PathTo(cab.Here,alternate) is not {} path ||
                        PathTo(path.End,plan.Stops[(next+1)%plan.Stops.Count].At)==null)continue;
                    route=path;target=alternate;break;
                }
            }
            if(route==null){
                plan.Wait=TrainWait.Queue;
                if(StationLimit(target)>0)plan.BlockedBy=Routes.FirstOrDefault(t=>t!=train && t.CurrentTarget==target);
                return false;
            }
        }
        route??=PathTo(cab.Here,target);
        if(route==null){plan.Wait=TrainWait.NoRoute;return false;}
        if(!plan.EnRoute){plan.StopsServed++;plan.DwellMs+=plan.Elapsed;}
        cab.Moves=new(route.Steps);cab.Goal=route.End;
        plan.Index=next;plan.EnRoute=true;plan.Berth=target==plan.Current.At?null:target;
        plan.Elapsed=plan.Idle=0;plan.Unloaded=false;plan.Delivered=Air;plan.Wait=TrainWait.None;
        CargoRevision++;
        return true;
    }
    void AdvanceSchedule(Route train){
        var plan=train.Schedule!;
        var cab=train.Manual!;
        if(plan.EnRoute){
            if(cab.Goal!=null)return;
            if(!AtPlatform(cab.Here.Line,cab.Here.At,plan.Platform)){
                PlanHop(train,plan.Index);
                return;
            }
            // Arrival is a distinct state. A stop timer starts with the
            // first full pulse spent at the platform, never in transit.
            plan.EnRoute=false;plan.Wait=TrainWait.None;CargoRevision++;
            return;
        }
        plan.BlockedBy=null;
        var stop=plan.Current;
        var at=plan.Platform;
        if(train.EngineOff || train.Drain){plan.Wait=TrainWait.Held;return;}
        var stock=Contents(CargoAt(at));
        bool transfer=false;
        if(stop.Action is StopAction.Unload or StopAction.Both && !plan.Unloaded){
            if(!MayUnload(at)){plan.Wait=TrainWait.Unloading;return;}
            while(train.Freight.TryPeek(out var unit) && (stop.Action==StopAction.Both || stop.Filter==Air || unit.Part.Item==stop.Filter)){
                if(!(unit.Liquid?Pump(at,true):PutPort(CargoAt(at),unit.Part)))break;
                train.Freight.Dequeue();plan.UnitsDelivered++;plan.Delivered=unit.Part.Item;transfer=true;
                if(!unit.Liquid)ShowHandoff(at,cab.Here.Line,false);
            }
            plan.Unloaded=train.Count==0 || stop.Action==StopAction.Unload && stop.Filter!=Air && train.CargoItem!=stop.Filter;
        }
        // The first empty moment may be between unloading and reloading.
        if(train.OrdersPending && plan.Index==0 && train.Count==0){
            ApplyPending(train);
            return;
        }
        if(train.CanRun && (stop.Action==StopAction.Load || stop.Action==StopAction.Both && plan.Unloaded) &&
            MayLoad(at) && stock!=null){
            // A wagon carries one commodity at a time. Fitted items keep
            // their individual contents when transferred at another stop.
            var item=stop.Filter!=Air?stop.Filter:train.CargoItem??stock.Keys.FirstOrDefault(t=>t!=plan.Delivered);
            if(item==Water || item==Air && train.Kit.Tank!=null && plan.Delivered!=Water){
                if(train.Kit.Tank!=null && (train.Count==0 || train.Liquid))
                    while(train.Count<TankSize && Pump(at,false)){
                        train.Freight.Enqueue(new(new(Water),train.Clock+train.Travel,true));transfer=true;
                    }
            }else if(!train.Liquid && (train.Count==0 || train.CargoItem==item)){
                int n=Math.Min(train.Capacity-train.Count,stock.GetValueOrDefault(item));
                for(int i=0;i<n;i++){
                    train.Freight.Enqueue(new(FittedStock.First(stock,item)??new(item),train.Clock+train.Travel));
                    FittedStock.Remove(stock,item,1);
                }
                if(n>0){
                    if((stock[item]-=n)==0)stock.Remove(item);
                    ShowHandoff(at,cab.Here.Line,true);transfer=true;
                }
            }
        }
        if(transfer)CargoRevision++;
        if(train.Stopped){plan.Wait=TrainWait.Held;return;}
        if(!train.CanRun){plan.Wait=TrainWait.OutOfFuel;return;}
        bool Match(Condition rule)=>rule.Rule switch{
            Departure.AnyLoad=>train.Count>0,
            Departure.Full=>train.Count>=(train.Liquid?TankSize:train.Capacity),
            Departure.Empty=>train.Count==0,
            Departure.Seconds=>plan.Elapsed>=rule.Value*1000,
            Departure.Idle=>plan.Idle>=rule.Value*1000,
            Departure.Quantity=>train.Count>=rule.Value,
            Departure.WaterLevel=>train.Liquid && train.Count>=rule.Value,
            Departure.Stock=>stock!=null && (stop.Filter==Air?stock.Values.Sum(n=>(long)n):stock.GetValueOrDefault(stop.Filter))>=rule.Value,
            Departure.Reserve=>train.FuelRange>=rule.Value,
            Departure.Signal=>!cab.Here.Line.Stopped,
            _=>stop.Action switch{
                StopAction.Load=>train.Count>0,
                StopAction.Unload or StopAction.Both=>plan.Unloaded,
                _=>true
            }
        };
        plan.Elapsed=Math.Min(3600000,plan.Elapsed+PulseMs);
        plan.Idle=transfer?0:Math.Min(3600000,plan.Idle+PulseMs);
        bool go=Match(stop.Leave);
        if(stop.Also!=null)go=stop.Either?go || Match(stop.Also):go && Match(stop.Also);
        if(!go){plan.Wait=stop.Action==StopAction.Unload?TrainWait.Unloading:TrainWait.Loading;return;}
        PlanHop(train,(plan.Index+1)%plan.Stops.Count);
    }
}
