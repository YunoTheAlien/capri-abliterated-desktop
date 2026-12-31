using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public bool FeedGrinder(Valley land,Cell at){
        var item=Held();
        if(Creative || Bag.GetValueOrDefault(item)<1 || Trace(land)?.Target!=at || !land.FeedGrinder(at,item,byHand:true))return false;
        Spend(item);return true;
    }
    public void PayRoute(Tile kit,Valley.Route route){
        if(kit!=FreightRail){PayRoute(kit,route.Cost);return;}
        if(!route.Rail || Bag.GetValueOrDefault(kit)<route.Cost)throw new InvalidOperationException("Missing rail kits");
        List<PartRun> parts=[];
        Spend(kit,route.Cost,parts);
        route.BareKits=parts.Where(p=>p.Part.BareRail).Sum(p=>p.Count);
        route.Vacant=route.BareKits>0;
    }
    public void PayRoute(Tile kit,int count){
        if(kit is not (FreightRail or CoveredRun) || count<1 || Bag.GetValueOrDefault(kit)<count)
            throw new InvalidOperationException("Missing route kits");
        Spend(kit,count);
    }
}

public sealed partial class Valley
{
    // A transfer is a single operation. Only consume the source after the
    // receiving slot accepts the exact fitted item. World updates are serial.
    public sealed record TransferStep(Cell From,Cell To,Tile Match=Air);
    public sealed class DeviceState
    {
        // Paid materials travel with the machine. Port targets belong to the site.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public FittedPart? Assembly {get;set;}
        public int Facing {get;set;}
        public bool Alternate {get;set;}
        public Tile Filter {get;set;}
        public List<TransferStep> Steps {get;set;}=[];
        public int Next {get;set;}
        // Visual only. A stroke represents a committed transfer, never cargo in transit.
        [System.Text.Json.Serialization.JsonIgnore] public TransferStep? Stroke {get;internal set;}
        [System.Text.Json.Serialization.JsonIgnore] public Cell? PreviousDrop {get;internal set;}
        public Tile Output {get;set;}
        public int Left {get;set;}
        public int Work {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool HandTurn {get;set;}
        public bool Paused {get;set;}
    }
    readonly Dictionary<Cell,DeviceState> devices=[];
    public DeviceState? DeviceAt(Cell at)=>devices.GetValueOrDefault(at);
    public static readonly Cell[] FlowDirections=[new(-1,0,0),new(0,0,-1),new(1,0,0),new(0,0,1),new(0,-1,0),new(0,1,0)];
    public static Cell Behind(Cell p,Cell d)=>new(p.X-d.X,p.Y-d.Y,p.Z-d.Z);
    void IndexDevice(Cell at,Tile kind){
        if(!Device(kind) && kind!=TripHammer){devices.Remove(at);return;}
        if(!devices.ContainsKey(at) || Block(at)!=kind)devices[at]=new(){Facing=kind==Hopper?4:0};
    }
    public bool TransportBusy(Cell p)=>stopPads.ContainsKey(p) || sockets.Contains(p) && Block(p)==Air ||
        DeviceAt(p)?.Left>0 || stops.ContainsKey(p) || destinations.ContainsKey(p) ||
        bearing.ContainsKey(p) || signalPorts.ContainsKey(p);
    public bool TransferPort(Cell p)=>Contents(p)!=null || Pulley(p)!=null || Block(p) is RotaryQuern or PoweredGrinder or TripHammer;
    static bool InRange(Cell p,Cell q,int range){
        double x=p.X-(double)q.X,y=p.Y-(double)q.Y,z=p.Z-(double)q.Z;
        return x*x+y*y+z*z<=range*range;
    }
    static bool StepFits(Cell at,Tile kind,TransferStep step){
        int reach=kind==MechanicalArm?3:6;
        return step!=null && Inside(step.From) && Inside(step.To) && step.From!=step.To &&
            InRange(at,step.From,reach) && InRange(at,step.To,reach) &&
            Items.Known(step.Match) && step.Match!=Floor;
    }
    public static int LinkLimit(Tile kind)=>kind switch{MechanicalArm=>4,ProgramBlock=>8,_=>0};
    public bool Program(Cell at,TransferStep step){
        var kind=Block(at);
        if(kind is not (MechanicalArm or ProgramBlock) || !StepFits(at,kind,step) ||
            !TransferPort(step.From) || !TransferPort(step.To))return false;
        var state=devices[at];
        if(state.Steps.Count>=LinkLimit(kind) || kind==MechanicalArm && state.Steps.Contains(step))return false;
        state.Steps.Add(step);
        return true;
    }
    static (Tile Item,int Count) GrindResult(Tile t)=>t switch{
        Stone or Cobble=>(LooseGravel,2),Gravel or LooseGravel=>(Sand,1),Pebble=>(Sand,1),
        RawIron=>(IronGrit,2),RawGold=>(GoldGrit,2),RawCopper=>(CopperGrit,2),
        RawTin=>(TinGrit,2),RawZinc=>(ZincGrit,2),RawSilver=>(SilverGrit,2),RawNickel=>(NickelGrit,2),
        Wheat=>(Flour,1),_=>(Air,0)
    };
    void Grind(DeviceState node,int ms){
        if(node.Work==0 || ms<=0)return;
        node.Work=Math.Max(0,node.Work-ms);
        if(node.Work==0)node.HandTurn=false;
        CargoRevision++;
    }
    const int HandCycle=1600;
    public bool FeedGrinder(Cell at,Tile item,bool byHand=false){
        if(Block(at)==RotaryQuern){
            var quern=devices[at];
            if(item!=Wheat || quern.Left!=0)return false;
            bool powered=Powered(at,2);
            if(!powered && !byHand)return false;
            quern.Output=Flour;quern.Left=1;quern.HandTurn=!powered;
            quern.Work=powered?CycleMs:HandCycle;CargoRevision++;return true;
        }
        if(Block(at)!=PoweredGrinder || devices[at].Left!=0 || !Powered(at,4))return false;
        var result=GrindResult(item);
        if(result.Count==0)return false;
        var node=devices[at];
        node.Output=result.Item;node.Left=result.Count;node.Work=CycleMs;
        CargoRevision++;return true;
    }
    public bool CollectOutput(Cell at,ExplorerState p){
        if(p.Creative || DeviceAt(at) is not {Left:>0,Work:0} node ||
            p.Bag.GetValueOrDefault(node.Output)>100000000-node.Left)return false;
        p.Give(node.Output,node.Left);node.Left=0;node.Output=Air;CargoRevision++;return true;
    }
    bool PutPort(Cell target,FittedPart item){
        Tile t=item.Item;
        if(!AcceptsStock(target,item.Item))return false;
        if(Contents(target) is {} chest){
            if(chest.Count>=StorageSlots(target) && !chest.ContainsKey(t) || chest.GetValueOrDefault(t)>=100000000)return false;
            FittedStock.Append(chest,t,[new(item,1)]);chest[t]=chest.GetValueOrDefault(t)+1;
            return true;
        }
        if(Pulley(target) is {} belt){
            var line=Line(belt);
            return line.Intake==target && Powered(target) && BeltClear(belt) && line.Add(item,line.Input);
        }
        if(Block(target) is RotaryQuern or PoweredGrinder)return FeedGrinder(target,t);
        if(Block(target)!=TripHammer || OrderAt(target)!=null || RestingPart(target)!=null || devices[target].Left!=0)
            return false;
        var product=WorkshopRecipes.Press(t);
        if(product==Air || !Powered(target,HammerLoad))return false;
        SetOrder(target,new(){Product=product,Count=1,Stock={[t]=1}});
        return true;
    }
    bool Transfer(Cell from,Cell to,Tile match){
        if(from==to)return false;
        bool Send(FittedPart part)=> (match==Air || part.Item==match) && PutPort(to,part);
        if(Contents(from) is {} chest){
            foreach(var kind in chest.Keys){
                if(!Send(FittedStock.First(chest,kind)??new(kind)))continue;
                FittedStock.Remove(chest,kind,1);
                if(--chest[kind]==0)chest.Remove(kind);
                return true;
            }
            return false;
        }
        if(Pulley(from) is {} belt){
            var line=Line(belt);
            if(from!=line.Export || !line.Ready || !Powered(from) || !BeltClear(belt) ||
                line.At(line.Output) is not {} part || !Send(part))return false;
            line.Remove(line.Output);return true;
        }
        if(DeviceAt(from) is not {Work:0} source)return false;
        if(source.Left==0){
            if(Block(from)!=TripHammer || OrderAt(from) is not {} job || job.Hits<job.Strikes() ||
                WorkshopRecipes.PressYield(job.Product)==0 || job.Recipe().Parts.Any(part=>job.Missing(part)!=0) ||
                !Send(new(job.Product)))return false;
            source.Output=job.Product;source.Left=job.Count*job.Recipe().Output;
            SetOrder(from,null);
        }else if(!Send(new(source.Output)))return false;
        if(--source.Left==0)source.Output=Air;
        return true;
    }
    bool Execute(Cell pos,DeviceState state){
        if(state.Stroke is {} last){
            state.PreviousDrop=last.To;
            state.Stroke=null;
        }
        if(state.Paused)return false;
        var kind=Block(pos);
        if(kind==RotaryQuern){
            if(state.Work>0)return false;
            // A mill's loft shaft serves its existing grain store. Standalone
            // querns use the same physical transfer ports as hoppers.
            if(Lot(pos) is {Phase:BuildPhase.Open} mill && mill.Parcel.Design==VillagePlan.Windmill &&
               mill.Parcel.Plan.Blocks.GetValueOrDefault(Relative(pos,mill.Front))==RotaryQuern){
                if(state.Left>0)return Transfer(pos,mill.Store,Flour);
                return Transfer(mill.Store,pos,Wheat);
            }
            return false;
        }
        if(kind is MechanicalArm or ProgramBlock){
            if(state.Steps.Count==0 || !Powered(pos))return false;
            // An assembly program waits for its next input. Arm links are
            // independent: bypass blocked links, but only one load per stroke.
            int tries=kind==MechanicalArm?state.Steps.Count:1;
            for(int i=0;i<tries;i++){
                int index=(state.Next+i)%state.Steps.Count;
                var step=state.Steps[index];
                if(!Transfer(step.From,step.To,step.Match))continue;
                if(kind==MechanicalArm)state.Stroke=step;
                state.Next=(index+1)%state.Steps.Count;
                return true;
            }
            return false;
        }
        if(kind is not (Funnel or Hopper or ItemFilter or Splitter))return false;
        if(kind==ItemFilter && state.Filter==Air)return false;
        var d=FlowDirections[state.Facing];
        var from=Behind(pos,d);
        if(kind!=Splitter)return Transfer(from,pos+d,state.Filter);
        var side=FlowDirections[(state.Facing+1)%4];
        bool alternate=state.Alternate;
        if(!Transfer(from,pos+(alternate?side:d),state.Filter)){
            alternate=!alternate;
            if(!Transfer(from,pos+(alternate?side:d),state.Filter))return false;
        }
        state.Alternate=!alternate;return true;
    }
    const int PulseMs=500;
    int pulse;
    public float PulseFraction=>pulse/(float)PulseMs;
    void AdvanceFactory(int ms){
        while(ms>0){
            int dt=Math.Min(ms,PulseMs-pulse);
            RecallTrains(dt*.001f);
            playTime+=dt;ms-=dt;pulse+=dt;
            foreach(var device in devices.Values)if(device.HandTurn)Grind(device,dt);
            if(mills.Count!=0)RunMachines(dt);
            if(pulse!=PulseMs)continue;
            pulse=0;
            if(freightPulses.HasValue && --freightPulses==0){
                LoadDepots();freightPulses=FreightPeriod;
            }
            foreach(var (pos,state) in devices)
                if(Execute(pos,state))CargoRevision++;
            if(pendingSignals.Count>0)ActivateSignals();
            foreach(var line in controlled)ReadSignal(line);
            foreach(var lines in stops.Values){
                if(freightStops.Count!=0)foreach(var train in lines)if(train.Rail)DockService(train);
                CountWaits(lines);
                bool restored=false;
                foreach(var engine in lines){
                    bool active=engine.OnSchedule;
                    if(engine.OrdersPending)ApplyPending(engine);
                    if(engine.OnSchedule)AdvanceSchedule(engine);
                    if(active && engine.Schedule==null)restored=true;
                }
                // A service restored at the berth has already run this pulse.
                if(restored)continue;
                if(lines[0].Fleet){AdvanceFleet(lines);continue;}
                if(driven.Count!=0 && lines.Any(r=>r.Manual!=null))continue;
                var route=Dispatch(lines);
                if(route==null){
                    routes[lines[0].From].Mark();
                    continue;
                }
                route.Mark();
                if(AdvanceRoute(route))CargoRevision++;
            }
        }
    }

    public sealed record SavedDevice(Cell At,DeviceState State);
    public sealed record FactorySave(int Pulse,SavedDevice[] Devices,RouteSave[] Routes,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        StationSave[]? Stations=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        int? FreightPulses=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        int TrunkFleet=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        FreightStop[]? FreightStops=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ChargedStand[]? ChargedStands=null);
    internal FactorySave? SaveFactory(){
        if(devices.Count==0 && routes.Count==0 && freightStops.Count==0 && pedestalCharge.Count==0)return null;
        var lines=Routes.ToArray();
        var ids=lines.Select((line,index)=>(line,index)).ToDictionary(p=>p.line,p=>p.index);
        return new(pulse,devices.Select(p=>new SavedDevice(p.Key,p.Value)).ToArray(),lines.Select(r=>r.Save(ids)).ToArray(),SaveStations(),freightPulses,TrunkFleet,freightStops.Count==0?null:freightStops.Values.ToArray(),
            pedestalCharge.Count==0?null:pedestalCharge.Select(p=>new ChargedStand(p.Key,p.Value)).ToArray());
    }
    internal void RestoreFactory(FactorySave? save){
        if(save==null)return;
        if(save.Pulse is <0 or >=PulseMs || save.Devices==null || save.Routes==null)throw new InvalidDataException("Invalid factory");
        if(save.FreightPulses is <=0 or >FreightPeriod)throw new InvalidDataException("Invalid freight clock");
        if(save.TrunkFleet is not (0 or 12 or 30))throw new InvalidDataException("Invalid fleet size");
        foreach(var stand in save.ChargedStands??[])
            if(stand==null || !(stand.Charge>=MinCharge && stand.Charge<=CrystalCapacity) || !Inside(stand.At) ||
                Block(stand.At) is not (Pedestal or SoulConverter) || !pedestalCharge.TryAdd(stand.At,stand.Charge))
                throw new InvalidDataException("Invalid charged pedestal");
        TrunkFleet=save.TrunkFleet;
        freightPulses=save.FreightPulses;
        pulse=save.Pulse;
        var seen=new HashSet<Cell>();
        foreach(var entry in save.Devices){
            if(entry==null || entry.State is not {} s || !devices.ContainsKey(entry.At) || !seen.Add(entry.At))
                throw new InvalidDataException("Missing device");
            Tile kind=Block(entry.At);
            if(s.Assembly is {} assembly && (assembly.Item!=kind || assembly.Inputs==null || !assembly.Valid()))
                throw new InvalidDataException("Invalid machine parts");
            if(s.Facing is <0 or >5 || kind==Hopper && s.Facing!=4 || !Items.Known(s.Filter) || s.Filter==Floor ||
               s.Steps==null || s.Steps.Count>LinkLimit(kind) ||
               kind==MechanicalArm && s.Steps.Distinct().Count()!=s.Steps.Count ||
               s.Steps.Any(step=>!StepFits(entry.At,kind,step)) || s.Next<0 || s.Next>=Math.Max(1,s.Steps.Count) ||
               s.Work is <0 or >CycleMs || s.HandTurn && (kind!=RotaryQuern || s.Work is <=0 or >HandCycle) ||
               s.Work>0 && (kind is not (PoweredGrinder or RotaryQuern) || s.Left==0) ||
               s.Left<0 || s.Left==0 && s.Output!=Air || s.Left>0 && !(kind==TripHammer && OrderAt(entry.At)==null &&
                 s.Left<=CraftWork.ManualLimit*WorkshopRecipes.PressYield(s.Output) ||
                 kind==RotaryQuern && s.Left==1 && s.Output==Flour ||
                 kind==PoweredGrinder && s.Left<=2 && s.Output is >=TinGrit and <=NickelGrit or IronGrit or CopperGrit or GoldGrit or Sand or LooseGravel or Flour))
                throw new InvalidDataException("Invalid device");
            devices[entry.At]=s;
        }
        RestoreStops(save.FreightStops);
        if(freightPulses.HasValue || TrunkFleet!=0)UpgradeTrialDocks(save.Routes);
        RestoreStations(save.Stations);
        RestoreTraffic(save.Routes);
        foreach(var bay in freightStops.Values)
            if(bay.From!=null && !Routes.Any(r=>r.Rail && r.From==bay.From && r.To==bay.To &&
                bay.Along>0 && bay.Along<r.Length && Cell.At(r.Along(bay.Along)-System.Numerics.Vector3.UnitY)==bay.At))
                throw new InvalidDataException("Invalid track platform");
    }
}
