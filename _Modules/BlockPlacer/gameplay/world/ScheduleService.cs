using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Report the active leg only. A closed station or an unbounded loading
    // condition has no useful countdown. Never claim track while estimating.
    public int? ArrivalSeconds(Route train){
        if(train.Schedule is not {Suspended:false} plan || !train.CanRun || train.Stopped ||
            train.Manual==null || plan.Gridlocked(train))return null;
        double? Travel(Route engine){
            if(engine.Manual is not {Goal:not null} driver || engine.Schedule?.Wait!=TrainWait.None)return null;
            double distance=0;
            bool first=true;
            foreach(var move in driver.Moves){
                var start=move.Start;
                if(start.Line.Stopped)return null;
                float at=first && driver.Here.Line==start.Line?driver.Here.At:start.At;
                distance+=Math.Abs(move.End-at);
                first=false;
            }
            return distance<=engine.TotalRange?distance/(engine.Pace*2):null;
        }
        if(plan.EnRoute)return Travel(train) is double seconds?(int)Math.Ceiling(seconds):null;
        if(plan.Wait!=TrainWait.Queue || plan.BlockedBy is not {} ahead || !ahead.CanRun || ahead.Stopped ||
            ahead.Schedule is not {Suspended:false} busy || busy.Wait is not (TrainWait.None or TrainWait.Loading or TrainWait.Unloading))
            return null;
        var target=plan.Stops[(plan.Index+1)%plan.Stops.Count].At;
        if(busy.Platform!=target || StationLimit(target)==0 || ahead.Drain)return null;
        var dwell=ServiceSeconds(ahead,busy.Current,busy,target);
        double? travel=busy.EnRoute?Travel(ahead):0;
        if(dwell==null || travel==null)return null;
        double wait=dwell.Value+travel.Value;
        // Contenders are dispatched in the same order as AdvanceFactory.
        // Each one holds the destination for its approach as well as its stop.
        foreach(var lines in stops.Values)foreach(var engine in lines){
            if(engine!=train && (!engine.Waiting || !engine.OnSchedule))continue;
            var orders=engine.Schedule!;
            var next=orders.Stops[(orders.Index+1)%orders.Stops.Count];
            if(next.At!=target)continue;
            if(!engine.CanRun || engine.Manual==null || engine.Stopped ||
                PathTo(engine.Manual.Here,target) is not {} approach || approach.Length>engine.TotalRange ||
                approach.Steps.Any(m=>m.Start.Line.Stopped))return null;
            wait+=approach.Length/(engine.Pace*2);
            if(engine==train)return (int)Math.Ceiling(wait);
            if(ServiceSeconds(engine,next,null,target) is not double duration)return null;
            wait+=duration;
        }
        return null;
    }

    double? ServiceSeconds(Route engine,TrainStop stop,Timetable? active,Cell target){
        double? Remaining(Condition rule)=>rule.Rule switch{
            Departure.Seconds=>Math.Max(PulseMs,rule.Value*1000-(active?.Elapsed??0))/1000d,
            Departure.Idle=>Math.Max(PulseMs,rule.Value*1000-(active?.Idle??0))/1000d,
            Departure.Ready when stop.Action==StopAction.Pass=>PulseMs/1000d,
            Departure.Ready or Departure.Empty when stop.Action==StopAction.Unload &&
                (engine.Count==0 || engine.CargoItem is Tile item &&
                 (stop.Filter==Air || item==stop.Filter) && Accepts(target,item,engine.Count,engine.Liquid))=>PulseMs/1000d,
            _=>null
        };
        double? dwell=Remaining(stop.Leave);
        if(stop.Also is not {} condition)return dwell;
        double? other=Remaining(condition);
        if(dwell==null || other==null)return stop.Either?dwell??other:null;
        return stop.Either?Math.Min(dwell.Value,other.Value):Math.Max(dwell.Value,other.Value);
    }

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
    static Tile LoadItem(Route train,TrainStop stop,Dictionary<Tile,int> stock,Tile delivered,Tile? carried){
        var item=stop.Filter!=Air?stop.Filter:carried??stock.Keys.FirstOrDefault(t=>t!=delivered);
        return item==Air && train.Kit.Tank!=null && delivered!=Water?Water:item;
    }
    bool CanServeFreight(Route train,TrainStop stop,Cell at){
        if(!SchedulePlatform(at) || Contents(CargoAt(at)) is not {} store)return false;
        if(stop.Action is StopAction.Unload or StopAction.Both){
            if(!MayUnload(at))return false;
            if(train.CargoItem is {} cargo && (stop.Action==StopAction.Unload && stop.Filter!=Air && stop.Filter!=cargo ||
                !Accepts(at,cargo,train.Count,train.Liquid)))return false;
        }
        if(stop.Action is StopAction.Load or StopAction.Both){
            if(!MayLoad(at))return false;
            var carried=stop.Action==StopAction.Load?train.CargoItem:null;
            var delivered=stop.Action==StopAction.Both?train.CargoItem??Air:Air;
            var item=LoadItem(train,stop,store,delivered,carried);
            if(carried.HasValue && carried!=item)return false;
            if(item==Water)return train.Kit.Tank!=null && Vessels(at).Any(p=>RainWater(p)>0);
            bool needsWater=stop.Leave.Rule==Departure.WaterLevel;
            if(stop.Also is {} other){
                bool second=other.Rule==Departure.WaterLevel;
                needsWater=stop.Either?needsWater && second:needsWater || second;
            }
            if(needsWater)return false;
            return item!=Air && store.GetValueOrDefault(item)>0;
        }
        return stop.Action==StopAction.Unload;
    }

    bool PlanHop(Route train,int next){
        var plan=train.Schedule!;
        var cab=train.Manual!;
        var target=plan.EnRoute?plan.Platform:plan.Stops[next].At;
        RunPath? route=null;
        // A saved in-flight reservation survives closing a station to new arrivals.
        if(!plan.EnRoute && Claimed(target,train)){
            var stop=plan.Stops[next];
            if(target!=train.From && StationName(target) is string name &&
                stop.Action is StopAction.Pass or StopAction.Load or StopAction.Unload or StopAction.Both){
                var onward=plan.Stops[(next+1)%plan.Stops.Count].At;
                foreach(var alternate in Stations(name)){
                    if(alternate==stop.At || alternate==train.From || alternate==plan.Platform || alternate==onward ||
                        Claimed(alternate,train) || stop.Action!=StopAction.Pass && !CanServeFreight(train,stop,alternate) ||
                        PathTo(cab.Here,alternate) is not {} path || route!=null && path.Length>=route.Length ||
                        PathTo(path.End,onward)==null)continue;
                    route=path;target=alternate;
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
            var item=LoadItem(train,stop,stock,plan.Delivered,train.CargoItem);
            if(item==Water){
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
            Departure.Reserve=>train.TotalRange>=rule.Value,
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
