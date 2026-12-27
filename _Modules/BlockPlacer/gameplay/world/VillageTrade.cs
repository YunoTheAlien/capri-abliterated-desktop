using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Raw materials only, of any kind: never a finished piece (planks, brick, stairs).
    static readonly Tile[] TimberStock=Items.Of("-:wood:-:- #raw"),RockStock=Items.Of("-:stone:-:- #raw"),DirtStock=Items.Of("-:dirt:-:- #raw");
    static bool CourierItem(Tile item)=>item is DecorOakBookcase or IronIngot or Planks or Seeds or Dirt || TimberStock.Contains(item) || RockStock.Contains(item) ||
        LanternMaterials.Any(m=>m.Kind==item) || item!=Air && FieldChoices.Contains(item) ||
        item is Wheat or Flour or Bread or Berries or Apple or Mushroom or RawMeat or Carrot or Potato || OvenFuel.Contains(item) ||
        SmithChoices.Skip(1).Any(product=>ExplorerState.Recipes[product].Tools.Contains(item) || ExplorerState.Recipes[product].Parts.Any(p=>p.Choices.Contains(item)));
    public bool CanEnter(int x,int z,VisitorKind kind)=>!plots.TryGetValue((x,z),out var lot) || lot.Admits(kind);
    public IEnumerable<VillageLot> Directory(VillageLot home)=>lots.Where(l=>(l.Admits(VisitorKind.Resident) || l.Phase==BuildPhase.Supplies) &&
        l.VillageId==home.VillageId);
    public string Address(VillageLot l)=>$"{(l.Use==""?VillagePlan.Names[l.Parcel.Design]:l.Use)}  {l.Front.X}, {l.Front.Z}";
    // The condition display and the couriers use the same material targets.
    IEnumerable<(Tile[] Types,int Have,int Target)> BuildingGoals(VillageLot l){
        var parcel=l.Parcel;
        if(l.Phase==BuildPhase.Supplies){
            yield return (TimberStock,parcel.PaidWood,parcel.Plan.Timber);
            yield return (RockStock,parcel.PaidStone,l.StoneNeeded);
            if(l.DirtNeeded>0)yield return (DirtStock,DirtHeld(l),l.DirtNeeded);
        }else if((BusyWorkplace(l) || parcel.HomeImprovements && PersonalHome(l)) && HallReady(l) && Contents(l.Store) is {} stock){
            var (wood,rock)=UpgradeCost(parcel);
            if(wood>0)yield return (TimberStock,TimberStock.Sum(t=>stock.GetValueOrDefault(t)),wood);
            if(rock>0)yield return (RockStock,RockStock.Sum(t=>stock.GetValueOrDefault(t)),rock);
        }
    }
    public IEnumerable<(Tile[] Types,int Have,int Target)> SupplyGoals(VillageLot l){
        foreach(var goal in BuildingGoals(l))yield return goal;
        if(l.Phase==BuildPhase.Open && Contents(l.Store) is {} stock){
            bool Does(int job)=>l.Staff.Any(t=>t.Job==job);
            if(EventAt(l) is {Pattern:0})
                foreach(var (kind,count) in LanternMaterials)yield return ([kind],stock.GetValueOrDefault(kind),count);
            int bait=l.FishingBreaks && VillageOf(l).LastFishingDay!=MarketDay?1:0;
            if(bait>0 && (!Does(1) || l.FieldSeed!=Seeds))
                yield return ([Seeds],stock.GetValueOrDefault(Seeds),bait);
            if(Does(1) && l.FieldSeed!=Air){
                int empty=0;
                var farmer=l.Staff.First(t=>t.Job==1);
                for(int i=0;i<6;i++){
                    var task=FieldTask(l,farmer,stock,i);
                    if(task.State==BedState.Empty)empty++;
                }
                if(l.FieldSeed==Seeds)empty+=bait;
                if(empty>0)yield return ([l.FieldSeed],stock.GetValueOrDefault(l.FieldSeed),empty);
            }
            if(Does(4) && (!Does(1) || l.FieldSeed is not (Air or Seeds)))yield return ([Wheat],stock.GetValueOrDefault(Wheat),8);
            if(Does(2)){
                // Bread remains the basic flour-only shift. For other meals request
                // each ingredient separately, with one shared fuel allowance.
                foreach(var part in ExplorerState.Recipes[l.Bake].Parts){
                    var item=part.Choices[0];
                    if(item==Flour && Does(4))continue;
                    if(item==Planks){
                        if(l.Bake!=Bread)yield return (OvenFuel,part.Available(stock),4);
                    }else yield return ([item],stock.GetValueOrDefault(item),8);
                }
            }
            if(Does(3) && l.Smelt!=Air){
                foreach(var tool in ExplorerState.Recipes[l.Smelt].Tools)
                    yield return ([tool],stock.GetValueOrDefault(tool),1);
                foreach(var part in ExplorerState.Recipes[l.Smelt].Parts){
                    int have=part.Available(stock);
                    if(part.Heat && Does(2) && l.Bake!=Bread)
                        have=Math.Max(0,have-Math.Max(0,4-stock.GetValueOrDefault(Planks)));
                    yield return (part.Choices,have,SmithBatches*part.Count);
                }
            }
            if(Does(9)){
                foreach(var types in new Tile[][]{TimberStock,RockStock,[Wheat],[Flour]})
                    yield return (types,types.Sum(t=>stock.GetValueOrDefault(t)),16);
            }
        }
    }
    public IEnumerable<(Tile[] Types,int Need)> Requests(VillageLot l){
        foreach(var request in Requests(l,false))yield return request;
        // The public route list also includes the low-priority shop run.
        // Dispatch checks it separately after production and the farm cart.
        if(l.ShopChest)foreach(var (item,count) in CounterNeeds(l))yield return ([item],count);
        foreach(var lot in FestivalNeeds(l))yield return ([lot.Item],lot.Count);
    }
    IEnumerable<(Tile[] Types,int Need)> Requests(VillageLot l,bool buildingOnly){
        if(!l.Receive)yield break;
        foreach(var (types,have,target) in buildingOnly?BuildingGoals(l):SupplyGoals(l))
            if(have<target)yield return (types,target-have);
    }
    public (int Have,int Target) UpgradeStock(VillageLot lot){
        var parcel=lot.Parcel;
        if(parcel.Level>=VillagePlan.MaxLevel(parcel.Design) || lot.Phase!=BuildPhase.Open)return (0,0);
        var (wood,rock)=UpgradeCost(parcel);
        var stock=Contents(lot.Store);
        int Available(Tile[] types)=>types.Sum(t=>stock?.GetValueOrDefault(t)??0);
        return (Math.Min(wood,Available(TimberStock))+Math.Min(rock,Available(RockStock)),wood+rock);
    }
    public int MissingBlocks(VillageLot lot){
        int missing=0;
        var steps=lot.Parcel.Plan.Steps;
        for(int i=0;i<lot.Completed;i++){
            var step=steps[i];
            if(!lot.Openings.Contains(step.Key) && Block(lot.Front+step.Key)!=step.Value)missing++;
        }
        return missing;
    }
    bool SafeTrip(Cell a,Cell b,int id){
        if(wards.Count==0)return true;
        int n=Math.Max(1,Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Z-b.Z))*2);
        for(int i=0;i<=n;i++){
            var c=Cell.At(System.Numerics.Vector3.Lerp(a.Centre,b.Centre,i/(float)n));
            if(Warded(c,2,id))return false;
        }
        return true;
    }
    static void Debit(Dictionary<Tile,int> stock,Tile kind,int n){
        FittedStock.Remove(stock,kind,n);
        if((stock[kind]-=n)==0)stock.Remove(kind);
    }
    static bool CanCredit(Dictionary<Tile,int> stock,Tile kind,int n)=>
        (stock.ContainsKey(kind) || stock.Count<((stock as ChestStock)?.Slots??ChestSlots)) && stock.GetValueOrDefault(kind)<=64-n;
    static bool Credit(Dictionary<Tile,int> stock,Tile kind,int n){
        if(!CanCredit(stock,kind,n))return false;
        stock[kind]=stock.GetValueOrDefault(kind)+n;return true;
    }
    int Spare(VillageLot src,Tile item,Dictionary<Tile,int> stock)=>stock.GetValueOrDefault(item)-
        ReservedForLantern(src,item)-ReservedForHome(src,item,stock)-ProductionReserve(src,item,stock);
    void RecordRun(VillageLot home,Tenant worker,VillageLot src,VillageLot dest,Tile item,int count){
        home.LastTrip=$"{count} × {item}   {src.Front.X}, {src.Front.Z} → {dest.Front.X}, {dest.Front.Z}";
        if(worker.CarriesSupplies)
            (home.Deliveries??=[])[worker.Identity]=new(src.Front,dest.Front,item,count){Legs=CourierLegs(home,src.Front,dest.Front,worker.Look+1)};
    }
    // A dispatch is one atomic delivery. There is no second, in-flight copy
    // of an item to lose on a save, eviction, sign removal or route change.
    bool Dispatch(VillageLot home,Tenant worker,bool live){
        int id=worker.Look+1;
        var stops=Directory(home).ToArray();
        for(int i=0;i<stops.Length;i++){
            int next=(home.NextStop%stops.Length+i)%stops.Length;
            var dest=stops[next];
            if(Sheltering(dest))continue;
            bool build=dest.Phase==BuildPhase.Supplies;
            if(build && (MoveInBlocked(dest) || SiteWarded(dest,id)))continue;
            // Builders take only the outstanding construction bill or the
            // next personal upgrade, even when a warehouse asks for logs.
            foreach(var (types,need) in Requests(dest,worker.Job==11))foreach(var src in stops){
                bool local=build && dest.Community==src.Front && home==src;
                if(src==dest || src.Phase!=BuildPhase.Open || !(local || src.Pickup) || Sheltering(src) ||
                    (!local && !worker.CarriesSupplies) || Contents(src.Store) is not {} bin ||
                    src.Staff.Any(t=>t.Job==9) && dest.Staff.Any(t=>t.Job==9))continue;
                foreach(var t in types){
                    int units=types.Contains(FuelPortion)?Fuel.Pieces(t,need):need;
                    int n=Math.Min(8,Math.Min(units,Spare(src,t,bin)));
                    if(n<1 || !SafeTrip(home.Front,src.Front,id) || !SafeTrip(src.Front,dest.Front,id) ||
                        !SafeTrip(dest.Front,home.Front,id) || Warded(src.Store,1,id) || Warded(dest.Store,1,id))continue;
                    if(build){
                        CreditSite(dest,types==TimberStock,n,types==DirtStock);
                        Debit(bin,t,n);
                    }else if(!DeliverStock(src,dest,bin,t,ref n))continue;
                    if(worker.Job==11)Practise(worker,ResidentSkill.Building);
                    home.NextStop=(next+1)%stops.Length;
                    RecordRun(home,worker,src,dest,t,n);
                    return true;
                }
            }
        }
        return worker.Job is 8 or 10 && (SupplyCart(home,worker,stops) || SupplyCounter(home,worker,stops) ||
            live && (CarryShelf(home,worker,stops) || SupplyFestival(home,worker,stops)));
    }
    // Old headframes have two raised treads. Their blocks and construction
    // order are part of existing saves; stand on them, never carve them away.
    static Cell WorkLane(VillageLot lot,int side,int depth){
        if(lot.Parcel.Design==VillagePlan.Quarry)
            return lot.Front+new Cell(side,depth switch{0=>0,2 when !lot.Parcel.AccessPlan=>2,_=>1},-depth);
        // Stop on the apron where the path drops into the mine.
        if(depth==3 && lot.Parcel.Plan.Tunnel.Contains(new(side,-1,-depth)))depth=2;
        // Walk through the centre of a narrow doorway before turning to the bench.
        if(depth>0 && lot.Parcel.Plan.Blocks.ContainsKey(new(side,0,-1)))
            return lot.Front+new Cell(depth==3?side:0,0,-Math.Min(depth,2));
        return lot.Front+new Cell(side,0,-depth);
    }
    static Cell WorkStand(VillageLot lot)=>lot.Front+new Cell(-1,lot.Parcel.Design==VillagePlan.Quarry?(lot.Parcel.AccessPlan?1:2):0,-2);
    public Cell WorkerAt(VillageLot lot,Tenant worker){
        int id=worker.Look+1;
        int slot=lot.Staff.IndexOf(worker);
        int side=slot==1?1:-1;
        if(Sheltering(lot))return WorkLane(lot,side,worker.Job==12?0:3);
        if(worker.Call is {} call)return call.Position;
        if(Visiting(lot,worker) is {} visit)return visit.Position(worker.Identity);
        if(TrainingGuard(lot,worker))return DrillSpot(lot,worker);
        if(TalkAt(lot,worker) is {} speaking)return speaking.Cell;
        if(worker.Job==1 && lot.FieldSeed!=Air && lot.WorkTime>=1000 && lot.WorkTime<5000 &&
            FieldRoute(lot,worker,lot.Bed) && !WorkWarded(lot,id) && BenchClear(lot)){
            int step=Math.Min(lot.Bed/2,(Math.Min(lot.WorkTime,5999-lot.WorkTime)-1000)/660);
            return FieldCell(lot,step*2+lot.Bed%2,true);
        }
        if(DeliveryFor(lot,worker) is {} run){
            int elapsed=CourierTime(lot,run);
            var (start,end)=run.Leg(lot,elapsed);
            var (legStart,legLength)=run.LegTime(run.Stage(elapsed));
            return Cell.At(System.Numerics.Vector3.Lerp(start.Centre,end.Centre,Math.Clamp((elapsed-legStart)/(float)legLength,0,1)));
        }
        // Keep the trader within speaking distance during a festival purchase.
        if(slot>=2){
            var stand=lot.Front+new Cell(VillagePlan.BenchX[slot-2],0,0);
            return StreetLanding(stand,id)?stand:lot.Front;
        }
        int z=worker.Job==5 && EventAt(lot) is {Pattern:>0}?2:Math.Abs(lot.WorkTime/1000-3);
        var lane=WorkLane(lot,side,z);
        // The view checks footing after its distance test. Do not load remote terrain here.
        return CanEnter(lane.X,lane.Z,VisitorKind.Resident) && !Warded(lane,2,id)?lane:lot.Front;
    }
    internal static bool ValidProduct(Tile item)=>item is Air or Wheat or Carrot or Potato or Berries or Flour or
        Stone or Log or Pebble || KitchenChoices.Contains(item) || SmithChoices.Contains(item);
    public Tile ShiftProduct(VillageLot lot,Tenant worker){
        var item=lot.ResultFor(worker);
        if(item==Air || lot.Phase!=BuildPhase.Open || worker.Call!=null || Sheltering(lot) ||
            Visiting(lot,worker)!=null || !lot.Staff.Contains(worker) ||
            Contents(lot.Store)?.GetValueOrDefault(item) is not >0)return Air;
        return item;
    }
    public bool BenchClear(VillageLot lot){
        var work=WorkStand(lot);
        return Station(Block(lot.Front+new Cell(-2,0,-2))) && Block(work)==Air && Block(work+new Cell(0,1,0))==Air;
    }
    public CourierRun? DeliveryFor(VillageLot lot,Tenant worker){
        if(!worker.CarriesSupplies || worker.Call!=null || Sheltering(lot) || lot.Phase!=BuildPhase.Open)return null;
        bool employed=false;
        foreach(var t in lot.Staff)if(ReferenceEquals(t,worker)){employed=true;break;}
        if(!employed)return null;
        var run=lot.Deliveries?.GetValueOrDefault(worker.Identity);
        // Old saves retained one pair of stops per building and no parcel
        // details. Show the trip on one carrier until the next shift.
        if(run==null && lot.From is Cell a && lot.To is Cell b &&
           ReferenceEquals(lot.Staff.FirstOrDefault(t=>t.Job is 8 or 10),worker))
            run=lot.LegacyRun??=new(a,b,Air,0);
        if(run==null)return null;
        int id=worker.Look+1;
        return SafeTrip(lot.Front,run.From,id) && SafeTrip(run.From,run.To,id) && SafeTrip(run.To,lot.Front,id)?run:null;
    }
    bool WorkWarded(VillageLot lot,int id)=>
        Warded(lot.Front+new Cell(-2,0,-2),1,id) || Warded(WorkStand(lot),2,id);
    readonly record struct JobOutput(Tile Item,int Count,string Task,Tile Input=Air){
        public bool LacksInput(Dictionary<Tile,int> stock)=>Input!=Air && stock.GetValueOrDefault(Input)<1;
        public string? Blocked(Dictionary<Tile,int> stock){
            if(LacksInput(stock))return Input==Wheat?"Needs wheat":"Needs flour";
            return CanCredit(stock,Item,Count)?null:"Storage full";
        }
        public void Apply(Dictionary<Tile,int> stock){
            Credit(stock,Item,Count);
            if(Input!=Air)Debit(stock,Input,1);
        }
    }
    static readonly JobOutput[] farm=[new(Wheat,2,"Growing wheat")],bakery=[new(Bread,1,"Baking bread",Flour)],
        milling=[new(Flour,1,"Milling flour",Wheat)],quarry=[new(Stone,4,"Quarrying stone")],digging=[new(Dirt,4,"Digging dirt")],
        gathering=[new(Log,4,"Gathering"),new(Pebble,2,"Gathering")];
    static JobOutput[] Outputs(int job)=>job switch{1=>farm,2=>bakery,4=>milling,6=>quarry,7=>gathering,_=>[]};
    // A quarry digs dirt instead of stone only while a site in its village is short of dirt.
    JobOutput[] Outputs(VillageLot lot,int job)=>job==6 && DirtWanted(lot)?digging:Outputs(job);
    bool DirtWanted(VillageLot quarry){
        var members=Members(VillageOf(quarry)).ToArray();
        int shortfall=members.Where(l=>l.Phase==BuildPhase.Supplies).Sum(l=>Math.Max(0,l.DirtNeeded-DirtHeld(l)));
        return shortfall>0 && members.Where(l=>l.Phase==BuildPhase.Open).Sum(l=>Contents(l.Store)?.GetValueOrDefault(Dirt)??0)<shortfall;
    }
    string? AwayFromWork(VillageLot lot,Tenant worker){
        if(Sheltering(lot))return worker.Job==12?"Guarding":"Sheltering";
        if(worker.Call?.HomeTask is {} task)return task;
        if(worker.Call?.Trip is {} outing)return outing.Returning?"Returning home":OutingName(outing.Kind);
        if(worker.Call is {} call)return call.Elapsed<call.Travel?"On the way":call.ToPlayer?"Arrived":"At meeting point";
        if(Visiting(lot,worker) is {Company:not null} stop)return stop.Watching?"Counting trout":"Trading stories";
        if(Visiting(lot,worker) is {Watching:true,Together:>=0 and <12})return "Watching the water";
        if(Visiting(lot,worker) is {Fishing:true} fishing)return fishing.Together switch{
            <0=>"Walking to the wharf",>=12=>"Returning from fishing",_=>"Fishing together"
        };
        if(Visiting(lot,worker) is {} visit)return visit.Together switch{
            <0=>"Walking to the table",>=12=>"Returning home",_=>visit.Lantern?"Lantern night":visit.Meal?"Sharing bread":"Talking at the table"
        };
        if(DeliveryFor(lot,worker) is {} trip)return trip.Stage(CourierTime(lot,trip)) switch{0=>"Going to pickup",1=>"Delivery route",_=>"Returning"};
        int id=worker.Look+1;
        if(Warded(lot.Store,1,id) || Warded(lot.Front,2,id))return "Ward blocked";
        if(TrainerAt(lot,worker)){
            var pet=Animals.Handling(worker).FirstOrDefault(a=>a.ForSale && a.Lessons<Animal.Trained);
            if(pet!=null)return $"Lesson {pet.Lessons}/{Animal.Trained} · {AnimalFood.Label(AnimalFood.Meal(pet.Kind,pet.Mutated))}";
            return Animals.Handling(worker).Any(a=>a.ForSale)?"Trained creatures available":"Waiting for wildlife and crystals";
        }
        if(TrainingGuard(lot,worker))return DrillAt(lot,worker) switch{
            DrillOrder.Sword=>"Sword drill",DrillOrder.Magic=>"Spell practice",_=>"Training lane blocked"
        };
        return null;
    }
    string? WorkPause(VillageLot lot,Tenant worker){
        if(AwayFromWork(lot,worker) is {} reason)return reason;
        if(worker.Job is 8 or 10)return "Awaiting delivery";
        if(worker.Job==5 && TownShop.For(worker.Look)!=null)return "Serving customers";
        if(worker.Job==11)return "Checking plans";
        if(worker.Job==3 && lot.Smelt==Air)return "Forge off";
        if(worker.Job!=3 && Outputs(worker.Job).Length==0)return worker.Job==12?"On guard":"Idle";
        if(WorkWarded(lot,worker.Look+1))return "Ward blocked";
        return BenchClear(lot)?null:"Bench blocked";
    }
    // Forecast one work cycle in staff order. No dispatch, clock changes or reservations.
    public string Production(VillageLot lot,Func<Tile,string> label){
        var output=WorkQueue(lot).Where(q=>q.Item!=Air && q.Count>0)
            .GroupBy(q=>q.Item).Select(g=>$"{g.Sum(q=>q.Count)} × {label(g.Key)}").ToArray();
        return output.Length!=0?string.Join(" · ",output):
            lot.Staff.Any(t=>TrainerAt(lot,t))?"Trained creatures":lot.Staff.Count==0?"No tenants":"No goods queued";
    }
    public IEnumerable<(Tenant Worker,Tile Item,int Count,string Task,bool Ready,Tile Missing)> WorkQueue(VillageLot lot){
        if(lot.Phase!=BuildPhase.Open || Contents(lot.Store) is not {} actual)yield break;
        var stock=new ChestStock(actual);
        int bed=lot.Bed;
        foreach(var worker in lot.Staff){
            var reason=WorkPause(lot,worker);
            if(reason==null && worker.Order is {} order && ShelfShift(lot,worker,order)){
                yield return (worker,order.Done+1==order.Shifts?DecorOakBookcase:Planks,order.Done+1==order.Shifts?1:2,
                    "Making a market shelf",true,Air);
                continue;
            }
            if(worker.Job==1 && lot.FieldSeed!=Air || worker.Job==2 && lot.Bake!=Bread || worker.Job==3){
                var work=reason!=null?new FarmTask(reason):worker.Job==1?
                    FieldTask(lot,worker,stock,bed):ProduceBatch(worker.Job==3?lot.Smelt:lot.Bake,stock);
                if(worker.Job==1 && reason==null){
                    if(work.Item==lot.FieldSeed)Debit(stock,work.Item,1);
                    else if(work.Count>0)Credit(stock,work.Item,work.Count);
                    bed=(bed+1)%6;
                }
                yield return (worker,work.Item,work.Count,work.Name,work.Count>0,work.Missing);
                continue;
            }
            var outputs=Outputs(lot,worker.Job);
            if(outputs.Length==0)yield return (worker,Air,0,reason??"Idle",false,Air);
            foreach(var output in outputs){
                var blocked=reason??output.Blocked(stock);
                var missing=reason==null && blocked!=null && output.LacksInput(stock)?output.Input:Air;
                if(blocked==null)output.Apply(stock);
                yield return (worker,output.Item,output.Count,blocked??output.Task,blocked==null,missing);
            }
        }
    }
    public (string Task,Tile Item) TenantTask(VillageLot lot,Tenant worker){
        var task=WorkQueue(lot).Where(q=>q.Worker==worker).OrderByDescending(q=>q.Ready).FirstOrDefault();
        return (task.Task??"Idle",task.Ready?task.Item:task.Missing);
    }
    // Job clocks run independently of terrain visibility. Only a job boundary
    // touches storage. Benches never start machine orders or demand shaft power.
    bool VillageWork(int ms,ExplorerState[] players,VillageLot? only=null){
        bool changed=false;
        if(only==null && UntilDusk==0 && MarketTime%Wildlife.CycleSeconds<Wildlife.CycleSeconds-120)
            foreach(var town in Villages)foreach(var owner in town.Available){
                if(owner.Social==null || owner.Call!=null || owner.LastHomeDay>=MarketDay ||
                    !owner.Social.Any(m=>m?.Personal is {Choice:>=0,Done:-1} idea && idea.Planned<MarketDay) ||
                    town.Visit?.Includes(owner.Identity)==true || conversations.Any(c=>ReferenceEquals(c?.Person,owner)) ||
                    players.Any(p=>p.Outing is {} date && date.Who==owner.Identity && date.Day==MarketDay) ||
                    SocialVenue(null,owner) is not {} home || scheduled && !home.Awake || Sheltering(home) ||
                    EventAt(home)!=null || BetweenJobs(town,owner) is not {} start)continue;
                changed|=TryStoryWalk(home,owner,start) || owner.LastHomeDay==MarketDay;
            }
        foreach(var lot in lots){
            if(only!=null && lot!=only || scheduled && !lot.Awake)continue;
            if(lot.Phase!=BuildPhase.Open || lot.Staff.Count==0 || Sheltering(lot))continue;
            int bonus=VillagePlan.Workplace(lot.Parcel.Design) && lot.Parcel.TierPlan?lot.Parcel.Level-1:0;
            int elapsed=Math.Min(ms,6000);
            lot.WorkTime+=Math.Min(6000,elapsed+elapsed*bonus/10);
            if(lot.WorkTime<6000)continue;
            lot.WorkTime-=6000;lot.From=lot.To=null;
            // A walk still under way keeps its run into the next cycle.
            if(lot.Deliveries is {} walks)
                foreach(var key in walks.Keys.ToArray()){
                    var walk=walks[key];
                    if(++walk.Done>=walk.Cycles)walks.Remove(key);
                }
            lot.LegacyRun=null;lot.ClearResults();
            var stock=Contents(lot.Store)!;
            bool missed=false,baked=false;
            foreach(var worker in lot.Staff){
                if(worker.Call!=null || Visiting(lot,worker)!=null)continue;
                int id=worker.Look+1;
                if(Warded(lot.Store,1,id) || Warded(lot.Front,2,id))continue;
                if(TrainerAt(lot,worker)){
                    if(only==null)changed|=TrainAnimal(lot,worker,stock);
                    continue;
                }
                if(TrainingGuard(lot,worker)){
                    changed|=TrainGuard(lot,worker,players);continue;
                }
                if((worker.CarriesSupplies || lot.Grow && worker==lot.Staff[0]) && lot.Deliveries?.ContainsKey(worker.Identity)!=true)
                    changed|=Dispatch(lot,worker,only==null);
                if(only==null && worker.Order is {} order){
                    if(order.Due<MarketDay){
                        long next=ShelfDue(MarketDay-1,Math.Max(1,order.Shifts-order.Done));
                        worker.Order=order=order with{Due=next};changed=true;
                    }
                    if(WorkShelf(lot,worker,order)){changed=true;continue;}
                }
                if(!BenchClear(lot) || WorkWarded(lot,id))continue;
                int slot=lot.Staff.IndexOf(worker);
                if(slot>=2){
                    var bench=lot.Front+new Cell(VillagePlan.BenchX[slot-2],0,-1);
                    if(!Station(Block(bench)) || Warded(bench,1,id) || !StreetLanding(bench+new Cell(0,0,1),id))continue;
                }
                changed|=MorningBrew(lot,worker);
                if(worker.Job==1 && lot.FieldSeed!=Air){
                    changed|=TendField(lot,worker,stock,players);continue;
                }
                if(worker.Job==3){
                    if(lot.Smelt!=Air && ProduceBatch(lot.Smelt,stock).Count>0){
                        lot.Finished(worker,lot.Smelt);Practise(worker,ResidentSkill.Smithing);changed=true;
                    }
                    continue;
                }
                if(worker.Job==2 && lot.Bake!=Bread){
                    var meal=ProduceBatch(lot.Bake,stock);
                    if(meal.Missing==Flour)missed=true;
                    if(meal.Count>0){lot.Finished(worker,meal.Item);Practise(worker,ResidentSkill.Cooking);baked=changed=true;}
                    continue;
                }
                bool produced=false;
                foreach(var output in Outputs(lot,worker.Job)){
                    if(output.Input==Flour && output.LacksInput(stock) && CanCredit(stock,output.Item,output.Count))missed=true;
                    if(output.Blocked(stock)!=null)continue;
                    if(output.Input==Flour)baked=true;
                    output.Apply(stock);lot.Finished(worker,output.Item);produced=changed=true;
                }
                if(produced)Practise(worker,worker.Job switch{
                    1=>ResidentSkill.Farming,2=>ResidentSkill.Cooking,4=>ResidentSkill.Crafting,
                    6=>ResidentSkill.Mining,7=>ResidentSkill.Foraging,_=>null});
            }
            // Production and dispatch have first claim on stock and workers.
            foreach(var worker in lot.Staff){
                if(worker.Requests==null || worker.Call!=null || Visiting(lot,worker)!=null ||
                    TrainingGuard(lot,worker) || DeliveryFor(lot,worker)!=null)continue;
                int id=worker.Look+1;
                if(!Warded(lot.Store,1,id) && !Warded(lot.Front,2,id) && BenchClear(lot) && !WorkWarded(lot,id))
                    changed|=PackCounterParcels(lot,worker);
            }
            // One observation per working shift, even with two innkeepers sharing the same bin.
            int shortage=lot.Receive && missed && !baked && stock.GetValueOrDefault(Flour)==0
                ?Math.Min(VillageLot.FlourThreshold,lot.FlourMisses+1):0;
            if(lot.FlourMisses!=shortage){lot.FlourMisses=shortage;changed=true;}
            if(only==null && UntilDusk==0)
                foreach(var worker in lot.Staff)changed|=LeaveWork(lot,worker,players);
        }
        return changed;
    }
}
