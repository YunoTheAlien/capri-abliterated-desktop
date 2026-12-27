using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed record WardZone(Cell At)
{
    public Cell Offset {get;set;}
    public int Radius {get;set;}=64;
    public int Up {get;set;}=64;
    public int Down {get;set;}=64;
    public bool Square {get;set;}
    // An area flatten: its zone lets sites grade deep and protects nothing.
    public bool Flatten {get;set;}
    public HashSet<int> Allowed {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore] public Cell Centre=>At+Offset;
    public bool Valid()=>Radius is >=1 and <=256 && Up is >=0 and <=256 && Down is >=0 and <=256 &&
        Offset.X is >=-256 and <=256 && Offset.Y is >=-256 and <=256 && Offset.Z is >=-256 and <=256 &&
        Allowed!=null && Allowed.Count<=128 && Allowed.All(id=>id>0) && Valley.Inside(Centre);
    public bool Covers(Cell cell,int height=1,int id=0){
        if(Allowed.Contains(id))return false;
        long dx=Math.Abs((long)cell.X-Centre.X),dz=Math.Abs((long)cell.Z-Centre.Z),dy=(long)cell.Y-Centre.Y;
        return dy<=Up && dy+height-1>=-Down && dx<=Radius && dz<=Radius &&
            (Square || dx*dx+dz*dz<=Radius*Radius);
    }
}

public sealed partial class Valley
{
    readonly Dictionary<Cell,WardZone> wards=[];
    public IEnumerable<WardZone> Wards=>wards.Values;
    public WardZone? WardAt(Cell at)=>wards.GetValueOrDefault(at);
    public bool Warded(Cell at,int height=1,int id=0){
        foreach(var ward in wards.Values)if(!ward.Flatten && ward.Covers(at,height,id))return true;
        return false;
    }
    internal void RestoreWards(WardZone[]? saved){
        foreach(var w in saved??[]){
            if(w==null || !wards.TryGetValue(w.At,out var placed) || placed.Flatten!=w.Flatten || !w.Valid())throw new InvalidDataException("Invalid ward");
            wards[w.At]=w;
        }
    }
    public static readonly string[] TownNames=["Anna","Cherry","Chesa","Clover","Fiona","Justin","Kira","Kora",
        "Laura","Lee","Lex","Lucy","Luna","Ren","Sophie","Vas"];
    static readonly string[] Family=["Alder","Brooks","Moss","Hollow","Cedar","Stone","Bell","Hale"];
    public bool Recruit(VillageLot lot,Tenant candidate){
        if(lot.Phase!=BuildPhase.Open || lot.Staff.Count>=lot.Parcel.Capacity || !VillagePlan.ValidTenant(candidate) ||
            Warded(lot.Front,2,candidate.Look+1) || lots.Any(l=>l.Staff.Any(t=>t.Identity==candidate.Identity)))return false;
        if(ResidentsAndFormer().Any(t=>t.Identity!=candidate.Identity &&
            (candidate.Named && t.Named?t.Look%16==candidate.Look%16:t.Look==candidate.Look)))return false;
        lot.Staff.Add(candidate);lot.RecruitPaused=false;
        lot.Parcel.Previous=lot.Parcel.Previous.Where(t=>t.Identity!=candidate.Identity).ToArray();
        return true;
    }
    // A staffed centre budgets one project at a time. Supplies are debited
    // by the dispatch loop, never credited by the planning clock.
    bool GrowVillages(int ms,ExplorerState[] players,VillageLot? only=null){
        bool changed=false;
        for(int index=0;index<lots.Count;index++){
            var centre=lots[index];
            if(only!=null && centre!=only || scheduled && !centre.Awake)continue;
            changed|=ImproveBuilding(centre,ms,players);
            if(!centre.Grow || centre.Phase!=BuildPhase.Open || centre.Staff.Count==0 || centre.Staff[0].Call!=null || Sheltering(centre))continue;
            int builder=centre.Staff[0].Look+1;
            if(Warded(centre.Front,1,builder))continue;
            centre.Progress+=Math.Min(ms,60000);
            if(centre.Progress<30000)continue;
            centre.Progress-=30000;changed=true;
            var village=lots.Where(l=>l.VillageId==centre.VillageId && InRange(centre.Front,l.Front,40)).ToArray();
            if(village.Any(l=>l.Phase is BuildPhase.Building or BuildPhase.Packing || l.Phase==BuildPhase.Supplies && l.Community!=null))continue;
            var empty=village.FirstOrDefault(l=>l.Community==centre.Front && !l.RecruitPaused && l.Phase==BuildPhase.Open && l.Staff.Count==0);
            if(empty!=null){
                if(!Warded(empty.Front)){
                    Recruit(empty,Visitor(empty,VillagePlan.Suggested(empty.Parcel.Design),-1));empty.Pickup=true;
                    if(empty.Parcel.Design is 1 or VillagePlan.District+19)Recruit(empty,Visitor(empty,8,-1));
                    if(VillagePlan.Suggested(empty.Parcel.Design)==0 &&
                       !village.Any(l=>l.Staff.Any(t=>t.Job==7)))Recruit(empty,Visitor(empty,7,-1));
                }
                continue;
            }
            if(village.Length>=7)continue;
            int people=village.Sum(l=>l.Staff.Count);
            bool Worker(int job)=>village.Any(l=>l.Staff.Any(t=>t.Job==job));
            int beds=2+village.Count(l=>l.Staff.Any(t=>t.Job is 0 or 2))*3;
            // Count people by their assigned jobs, even in a remodelled house.
            // The first farmer normally brings a courier. A custom farm may
            // need its own dispatch building instead.
            int homes=village.Count(l=>l.Staff.Any(t=>t.Job==0));
            bool NeedsMill()=>!Worker(4) && village.Any(l=>l.FlourMisses==VillageLot.FlourThreshold &&
                l.Phase==BuildPhase.Open && l.Receive && !Sheltering(l) && l.Staff.Any(t=>t.Job==2) &&
                Contents(l.Store)?.GetValueOrDefault(Flour)==0);
            int design=!Worker(1)?1:
                !Worker(7)?VillagePlan.WoodLodge:
                !Worker(8) && !Worker(10)?VillagePlan.PostOffice:
                people>=beds?VillagePlan.Home(homes):
                !Worker(9) && village.Any(l=>l.Pickup && Contents(l.Store)?.Values.Any(n=>n>=64)==true)?VillagePlan.Warehouse:
                !Worker(5)?5:!Worker(3)?3:!Worker(2)?2:!Worker(4)?4:6;
            if(Worker(1) && people>=4+village.Sum(l=>l.Staff.Count(t=>t.Job==1))*8)continue;
            // Keep essential jobs and beds first. A large mill may not fit any nearby plot.
            if(design is 5 or 3 or 4 && NeedsMill() && PlanNeighbour(centre,VillagePlan.Windmill,builder,players))continue;
            PlanNeighbour(centre,design,builder,players);
        }
        return changed;
    }
    bool PlanNeighbour(VillageLot centre,int design,int builder,ExplorerState[] players){
        // Only an explicitly selected district centre opts into larger lots.
        // Keep the demand order, delivery limits and shore test of the original jobs.
        bool district=centre.Parcel.Design>=VillagePlan.District;
        bool waterfront=design==4;
        if(district)design=VillagePlan.District+(design switch{
            0=>0,VillagePlan.PorchHouse=>2,VillagePlan.LoftHouse=>4,1=>19,2=>12,3=>6,4=>18,
            5=>11,6=>8,VillagePlan.WoodLodge=>5,VillagePlan.PostOffice=>1,
            VillagePlan.Warehouse=>3,VillagePlan.Windmill=>10,_=>throw new InvalidDataException("Unknown district job")
        });
        var next=new Parcel{Design=design,Style=VillageStyle(VillageOf(centre))};
        var plan=next.Plan;
        // Keep two whole street cells between the final lot boundaries.
        int side=Math.Max(15,centre.Parcel.Plan.Radius+plan.Radius+3);
        int back=Math.Max(15,centre.Parcel.Plan.Depth+3),ahead=Math.Max(15,plan.Depth+3);
        if(district){
            side=Math.Max(25,side);
            ahead=back=Math.Max(27,Math.Max(ahead,back));
        }
        Cell[] sites=[new(side,0,0),new(-side,0,0),new(0,0,-back),new(side,0,-back),new(-side,0,-back),
            new(0,0,ahead),new(side,0,ahead),new(-side,0,ahead)];
        // Put noisy yards on the back lane, orchards and homes on the sunny side.
        if(district)sites=sites.OrderBy(d=>Math.Abs(d.Z-(VillagePlan.Plot(design) switch{
            3 or 5 or 6 or 8 or 10 or 18=>-back,0 or 2 or 4 or 19=>ahead,_=>0
        }))).ToArray();
        foreach(var d in sites){
            var front=centre.Front+d;
            if(lots.Any(other=>Math.Abs(other.Front.X-front.X)<=other.Parcel.Plan.Radius+plan.Radius+2 &&
                front.Z>=other.Front.Z-other.Parcel.Plan.Depth-2 && other.Front.Z>=front.Z-plan.Depth-2))continue;
            if(district && !InRange(centre.Front,front,40))continue;
            if(wards.Count!=0 && Ground(front,plan).Any(c=>Warded(c+new Cell(0,-1,0),plan.Height+1,builder)))continue;
            if(waterfront && !Enumerable.Range(-plan.Radius,2*plan.Radius+1)
                .Any(x=>Block(front+new Cell(x,-1,1))==Water))continue;
            if(StartLot(front,next,players,autonomous:true,parent:centre)!=null)continue;
            lots[^1].Community=centre.Front;return true;
        }
        return false;
    }
}
