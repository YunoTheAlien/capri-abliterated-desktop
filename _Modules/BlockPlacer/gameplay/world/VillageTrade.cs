using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    static readonly Tile[] TimberStock=[Log,Birch,Starwood],RockStock=[Pebble,Stone,LooseGravel];
    public bool CanEnter(int x,int z,VisitorKind kind)=>!plots.TryGetValue((x,z),out var lot) || lot.Admits(kind);
    public IEnumerable<VillageLot> Directory(VillageLot home)=>lots.Where(l=>(l.Admits(VisitorKind.Resident) || l.Phase==BuildPhase.Supplies) &&
        l.VillageId==home.VillageId && InRange(home.Front,l.Front,40));
    public string Address(VillageLot l)=>$"{(l.Use==""?VillagePlan.Names[l.Parcel.Design]:l.Use)}  {l.Front.X}, {l.Front.Z}";
    // The condition display and the couriers use the same material targets.
    public IEnumerable<(Tile[] Types,int Have,int Target)> SupplyGoals(VillageLot l){
        var parcel=l.Parcel;
        if(l.Phase==BuildPhase.Supplies){
            yield return (TimberStock,parcel.PaidWood,parcel.Plan.Timber);
            yield return (RockStock,parcel.PaidStone,l.StoneNeeded);
        }else if(l.Phase==BuildPhase.Open && Contents(l.Store) is {} stock){
            bool Does(int job)=>l.Staff.Any(t=>t.Job==job);
            if(Does(4) && !Does(1))yield return ([Wheat],stock.GetValueOrDefault(Wheat),8);
            if(Does(2) && !Does(4))yield return ([Flour],stock.GetValueOrDefault(Flour),8);
            if(Does(9)){
                foreach(var types in new Tile[][]{TimberStock,RockStock,[Wheat],[Flour]})
                    yield return (types,types.Sum(t=>stock.GetValueOrDefault(t)),16);
            }
        }
    }
    public IEnumerable<(Tile[] Types,int Need)> Requests(VillageLot l){
        if(!l.Receive)yield break;
        foreach(var (types,have,target) in SupplyGoals(l))
            if(have<target)yield return (types,target-have);
    }
    public (int Have,int Target) UpgradeStock(VillageLot lot){
        var parcel=lot.Parcel;
        if(parcel.Level>=3 || lot.Phase!=BuildPhase.Open)return (0,0);
        var plan=VillagePlan.For(parcel.Design,parcel.Style,parcel.Level+1);
        int wood=Math.Max(0,plan.Timber-parcel.PaidWood),rock=Math.Max(0,plan.StoneCost-parcel.PaidStone);
        var stock=Contents(lot.Store);
        int Available(Tile[] types)=>types.Sum(t=>stock?.GetValueOrDefault(t)??0);
        return (Math.Min(wood,Available(TimberStock))+Math.Min(rock,Available(RockStock)),wood+rock);
    }
    public int MissingBlocks(VillageLot lot){
        int missing=0;
        var steps=lot.Parcel.Plan.Steps;
        for(int i=0;i<lot.Completed;i++){
            var step=steps[i];
            if(Block(lot.Front+step.Key)!=step.Value)missing++;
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
        (stock.ContainsKey(kind) || stock.Count<ChestSlots) && stock.GetValueOrDefault(kind)<=64-n;
    static bool Credit(Dictionary<Tile,int> stock,Tile kind,int n){
        if(!CanCredit(stock,kind,n))return false;
        stock[kind]=stock.GetValueOrDefault(kind)+n;return true;
    }
    // A dispatch is one atomic delivery. There is no second, in-flight copy
    // of an item to lose on a save, eviction, sign removal or route change.
    bool Dispatch(VillageLot home,Tenant worker){
        int id=worker.Look+1;
        var stops=Directory(home).ToArray();
        for(int i=0;i<stops.Length;i++){
            int next=(home.NextStop+i)%stops.Length;
            var dest=stops[next];
            if(Sheltering(dest))continue;
            bool build=dest.Phase==BuildPhase.Supplies;
            if(build && wards.Count!=0 && Ground(dest.Front,dest.Parcel.Plan).Any(c=>Warded(c,dest.Parcel.Plan.Height,id)))continue;
            foreach(var (types,need) in Requests(dest))foreach(var src in stops){
                bool local=build && dest.Community==src.Front && home==src;
                if(src==dest || src.Phase!=BuildPhase.Open || !(local || src.Pickup) || Sheltering(src) ||
                    (!local && worker.Job is not (8 or 10)) || Contents(src.Store) is not {} bin ||
                    src.Staff.Any(t=>t.Job==9) && dest.Staff.Any(t=>t.Job==9))continue;
                foreach(var t in types){
                    int n=Math.Min(8,Math.Min(need,bin.GetValueOrDefault(t)));
                    if(n<1 || !SafeTrip(home.Front,src.Front,id) || !SafeTrip(src.Front,dest.Front,id) ||
                        !SafeTrip(dest.Front,home.Front,id) || Warded(src.Store,1,id) || Warded(dest.Store,1,id))continue;
                    if(build){
                        if(types==TimberStock)dest.Parcel.PaidWood+=n;else dest.Parcel.PaidStone+=n;
                        if(Paid(dest))dest.Phase=BuildPhase.Building;
                    }else if(!Credit(Contents(dest.Store)!,t,n))continue;
                    Debit(bin,t,n);
                    home.NextStop=(next+1)%stops.Length;
                    home.LastTrip=$"{n} × {t}   {src.Front.X}, {src.Front.Z} → {dest.Front.X}, {dest.Front.Z}";
                    home.From=src.Front;home.To=dest.Front;
                    return true;
                }
            }
        }
        return false;
    }
    public Cell WorkerAt(VillageLot lot,Tenant worker){
        int id=worker.Look+1;
        if(Sheltering(lot))return lot.Front+new Cell(lot.Staff.IndexOf(worker)==1?1:-1,0,worker.Job==12?0:-3);
        if(worker.Call is {} call)return call.Position;
        if(Visiting(lot,worker) is {} visit)return visit.Position(worker.Identity);
        if(lot.From is Cell a && lot.To is Cell b && OnRoute(lot,worker)){
            int leg=Math.Clamp(lot.WorkTime/2000,0,2);
            return Cell.At(System.Numerics.Vector3.Lerp((leg==0?lot.Front:leg==1?a:b).Centre,
                (leg==0?a:leg==1?b:lot.Front).Centre,lot.WorkTime%2000/2000f));
        }
        int z=Math.Abs(lot.WorkTime/1000-3);
        var lane=lot.Front+new Cell(lot.Staff.IndexOf(worker)==1?1:-1,0,-z);
        return CanEnter(lane.X,lane.Z,VisitorKind.Resident) && !Warded(lane,2,id)?lane:lot.Front;
    }
    public bool BenchClear(VillageLot lot){
        var work=lot.Front+new Cell(-1,0,-2);
        return Station(Block(lot.Front+new Cell(-2,0,-2))) && Block(work)==Air && Block(work+new Cell(0,1,0))==Air;
    }
    bool OnRoute(VillageLot lot,Tenant worker){
        int id=worker.Look+1;
        return worker.Job is 8 or 10 && lot.From is Cell a && lot.To is Cell b &&
            SafeTrip(lot.Front,a,id) && SafeTrip(a,b,id) && SafeTrip(b,lot.Front,id);
    }
    bool WorkWarded(VillageLot lot,int id)=>
        Warded(lot.Front+new Cell(-2,0,-2),1,id) || Warded(lot.Front+new Cell(-1,0,-2),2,id);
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
        milling=[new(Flour,1,"Milling flour",Wheat)],quarry=[new(Stone,4,"Quarrying stone")],
        gathering=[new(Log,4,"Gathering"),new(Pebble,2,"Gathering")];
    static JobOutput[] Outputs(int job)=>job switch{1=>farm,2=>bakery,4=>milling,6=>quarry,7=>gathering,_=>[]};
    string? WorkPause(VillageLot lot,Tenant worker){
        if(Sheltering(lot))return worker.Job==12?"Guarding":"Sheltering";
        if(worker.Call is {} call)return call.Elapsed<call.Travel?"On the way":call.ToPlayer?"Arrived":"At meeting point";
        if(Visiting(lot,worker) is {} visit)return visit.Together switch{
            <0=>"Walking to the table",>=12=>"Returning home",_=>visit.Meal?"Sharing bread":"Talking at the table"
        };
        if(OnRoute(lot,worker))return lot.WorkTime switch{<2000=>"Going to pickup",<4000=>"Delivery route",_=>"Returning"};
        int id=worker.Look+1;
        if(Warded(lot.Store,1,id) || Warded(lot.Front,2,id))return "Ward blocked";
        if(worker.Job is 8 or 10)return "Awaiting delivery";
        if(Outputs(worker.Job).Length==0)return worker.Job==12?"On guard":"Idle";
        if(WorkWarded(lot,id))return "Ward blocked";
        return BenchClear(lot)?null:"Bench blocked";
    }
    // Forecast one work cycle in staff order. No dispatch, clock changes or reservations.
    public IEnumerable<(Tenant Worker,Tile Item,int Count,string Task,bool Ready,Tile Missing)> WorkQueue(VillageLot lot){
        if(lot.Phase!=BuildPhase.Open || Contents(lot.Store) is not {} actual)yield break;
        var stock=new Dictionary<Tile,int>(actual);
        foreach(var worker in lot.Staff){
            var reason=WorkPause(lot,worker);
            var outputs=Outputs(worker.Job);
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
    bool VillageWork(int ms,VillageLot? only=null){
        bool changed=false;
        foreach(var lot in lots){
            if(only!=null && lot!=only || scheduled && !lot.Awake)continue;
            if(lot.Phase!=BuildPhase.Open || lot.Staff.Count==0 || Sheltering(lot))continue;
            lot.WorkTime+=Math.Min(ms,6000);
            if(lot.WorkTime<6000)continue;
            lot.WorkTime-=6000;lot.From=lot.To=null;
            var stock=Contents(lot.Store)!;
            bool missed=false,baked=false;
            foreach(var worker in lot.Staff){
                if(worker.Call!=null || Visiting(lot,worker)!=null)continue;
                int id=worker.Look+1;
                if(Warded(lot.Store,1,id) || Warded(lot.Front,2,id))continue;
                if(worker.Job is 8 or 10 || lot.Grow && worker==lot.Staff[0])changed|=Dispatch(lot,worker);
                if(!BenchClear(lot) || WorkWarded(lot,id))continue;
                foreach(var output in Outputs(worker.Job)){
                    if(output.Input==Flour && output.LacksInput(stock) && CanCredit(stock,output.Item,output.Count))missed=true;
                    if(output.Blocked(stock)!=null)continue;
                    if(output.Input==Flour)baked=true;
                    output.Apply(stock);changed=true;
                }
            }
            // One observation per working shift, even with two innkeepers sharing the same bin.
            int shortage=lot.Receive && missed && !baked && stock.GetValueOrDefault(Flour)==0
                ?Math.Min(VillageLot.FlourThreshold,lot.FlourMisses+1):0;
            if(lot.FlourMisses!=shortage){lot.FlourMisses=shortage;changed=true;}
        }
        return changed;
    }
}
