using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public int HallLevel(Guid village){
        int level=1;
        foreach(var site in lots)
            if(site.VillageId==village && site.Phase==BuildPhase.Open && VillagePlan.Hall(site.Parcel.Design))
                level=Math.Max(level,site.Parcel.Level);
        return level;
    }
    public bool HallReady(VillageLot lot)=>VillagePlan.Hall(lot.Parcel.Design) || HallLevel(lot.VillageId)>lot.Parcel.Level;
    public string UpgradeStatus(VillageLot lot){
        var p=lot.Parcel;
        if(p.Level>=VillagePlan.MaxLevel(p.Design))return "Maximum level";
        if(lot.Editing)return "Editing building";
        if(!HallReady(lot))return $"Hall level {p.Level+1} required";
        if(!Housing(lot) && lot.Staff.Count<2)return "Needs two workers";
        if(Housing(lot) && !p.HomeImprovements)return "Home upgrades off";
        var (have,need)=UpgradeStock(lot);
        if(have<need)return $"Supplies {have} / {need}";
        if(lot.UpgradeTicks>=lot.UpgradeDuration)return "Ready for a clear site";
        int day=lot.UpgradeTicks/(Wildlife.CycleSeconds*10)+1;
        return $"Day {day} of {p.Level} · {100*lot.UpgradeTicks/lot.UpgradeDuration}%";
    }
    static bool Housing(VillageLot lot)=>VillagePlan.Residential(lot.Parcel.Design);
    Settlement? ResidentTown(Guid owner){
        var post=lots.Find(l=>l.Staff.Any(t=>t.Identity==owner));
        return post!=null?VillageOf(post):Villages.FirstOrDefault(v=>v.Available.Any(t=>t.Identity==owner));
    }
    public Settlement? HomeRequest(VillageLot? post,Tenant person,int seat){
        if(!CanTalk(post,person,seat) || ResidentTown(person.Identity) is not {} town ||
            !town.ManagedBy(seat) || lots.Any(l=>l.Parcel.HomeOwner==person.Identity))return null;
        return town;
    }
    public bool HomePacked(Tenant person,ExplorerState[] players)=>PackedPlans(players).Any(p=>p.HomeOwner==person.Identity);
    public bool SelectResidentPlan(VillageLot? post,Tenant person,ExplorerState player,int seat){
        if(HomeRequest(post,person,seat)==null || FittedStock.Letterboxes(player.Bag)
            .FirstOrDefault(p=>p.HomeOwner==person.Identity) is not {} plan)return false;
        FittedStock.SelectPlan(player.Bag,plan);player.Equip(Letterbox);return true;
    }
    public bool TakeResidentPlan(VillageLot? post,Tenant person,ExplorerState[] players,int seat){
        if(seat>=players.Length || HomeRequest(post,person,seat) is not {} town || HomePacked(person,players))return false;
        // The worker stays on the payroll. Only the address travels in this letterbox.
        return players[seat].FitPlan(new(){Design=GuestHome(town,person),Style=VillageStyle(town),
            HomeOwner=person.Identity,HomeImprovements=true});
    }
    public VillageLot? HomeOf(VillageLot? work,Tenant person){
        if(!person.Named || work!=null && Lot(work.Front)!=work)return null;
        var town=work!=null?VillageOf(work):Villages.FirstOrDefault(v=>v.Available.Any(t=>ReferenceEquals(t,person)));
        return town==null?null:OwnedHouse(town,person);
    }
    VillageLot? OwnedHouse(Settlement town,Tenant person)=>
        Members(town).FirstOrDefault(l=>l.Parcel.HomeOwner==person.Identity && Housing(l));
    (Tenant? Owner,VillageLot? Post) Householder(VillageLot lot){
        if(lot.Parcel.HomeOwner is not {} id)return (lot.Staff.FirstOrDefault(t=>t.Named),lot);
        var town=VillageOf(lot);
        foreach(var post in Members(town)){
            if(post.Phase==BuildPhase.Open && post.Staff.Find(t=>t.Named && t.Identity==id) is {} worker)
                return (worker,post);
        }
        return (town.Available.Find(t=>t.Named && t.Identity==id),null);
    }
    public bool PersonalHome(VillageLot lot)=>lot.Phase==BuildPhase.Open && lot.Parcel.Level<3 &&
        Housing(lot) && Householder(lot).Owner!=null;

    static (int Wood,int Rock) UpgradeCost(Parcel parcel){
        var plan=VillagePlan.For(parcel.Design,parcel.Style,parcel.Level+1,windPlan:parcel.WindPlan);
        if(!VillagePlan.Residential(parcel.Design))
            return (Math.Max(2,plan.Timber-parcel.PaidWood),Math.Max(8,plan.StoneCost-parcel.PaidStone));
        return (Math.Max(0,plan.Timber-parcel.PaidWood),Math.Max(0,plan.StoneCost-parcel.PaidStone));
    }
    // Use the same building materials and chest limits as couriers.
    public (int Wood,int Rock) HomeNeeds(VillageLot home){
        if(!home.Parcel.HomeImprovements || !PersonalHome(home) || !HallReady(home) || Contents(home.Store) is not {} stock)return default;
        var (wood,rock)=UpgradeCost(home.Parcel);
        return (Math.Max(0,wood-TimberStock.Sum(t=>stock.GetValueOrDefault(t))),
            Math.Max(0,rock-RockStock.Sum(t=>stock.GetValueOrDefault(t))));
    }
    public (Tile Kind,int Count) HomeOffer(VillageLot home,ExplorerState player,bool timber){
        if(!home.Receive || Sheltering(home) || Warded(home.Store) || Contents(home.Store) is not {} stock ||
            Householder(home) is not ({} owner,var post) ||
            post!=null && (Sheltering(post) || !SafeTrip(post.Front,home.Front,owner.Look+1)))return default;
        var needs=HomeNeeds(home);
        int limit=Math.Min(4,timber?needs.Wood:needs.Rock);
        foreach(var kind in timber?TimberStock:RockStock){
            int count=Math.Min(limit,Math.Min(player.Bag.GetValueOrDefault(kind),64-stock.GetValueOrDefault(kind)));
            if(count>0 && CanCredit(stock,kind,count))return (kind,count);
        }
        return default;
    }
    // Before the sign goes up, supplies belong to the letterbox. There is
    // no usable house chest yet. Only accept a handoff beside the owner.
    PackCount? SiteOffer(VillageLot home,VillageLot? work,Tenant person,ExplorerState player,ConstructionBill bill,bool timber){
        int need=timber?bill.Wood:bill.Rock;
        if(need<=0 || !home.Receive || person.Call!=null || Sheltering(home) ||
            work!=null && (Sheltering(work) || Visiting(work,person)!=null || DeliveryFor(work,person)!=null))return null;
        var at=work==null?BetweenJobs(VillageOf(home),person):WorkerAt(work,person);
        int id=person.Look+1;
        if(at is not {} spot || !BesideOuting(player,spot) || !SafeTrip(spot,home.Front,id) ||
            SiteWarded(home,id) || Warded(home.Mail))return null;
        foreach(var kind in timber?TimberStock:RockStock){
            int amount=Math.Min(4,Math.Min(need,player.Bag.GetValueOrDefault(kind)));
            if(amount>0)return new(kind,amount);
        }
        return null;
    }
    public bool HelpHome(VillageLot? work,Tenant person,VillageLot home,ExplorerState[] players,int seat,Tile kind,int count,
        ConstructionBill? bill=null){
        if(count<=0 || !CanTalk(work,person,seat) || seat>=players.Length || HomeOf(work,person)!=home)return false;
        bool timber=TimberStock.Contains(kind);
        if(bill!=null){
            if(home.Phase!=BuildPhase.Supplies || ConstructionBill.At(home)!=bill ||
                SiteOffer(home,work,person,players[seat],bill,timber)!=new PackCount(kind,count))return false;
            CreditSite(home,timber,count);
        }else if(HomeOffer(home,players[seat],timber)!=(kind,count) ||
                 !Credit(Contents(home.Store)!,kind,count))return false;
        players[seat].Spend(kind,count);
        return true;
    }
    // Reserve only the part of each stack that would actually be used, in
    // deposit order. A courier may still take the surplus to another site.
    int ReservedForHome(VillageLot lot,Tile kind,Dictionary<Tile,int> bin){
        if(!BusyWorkplace(lot) && (!lot.Parcel.HomeImprovements || !PersonalHome(lot)) || !HallReady(lot))return 0;
        var (wood,rock)=UpgradeCost(lot.Parcel);
        int Reserve(Tile[] types,int left){
            foreach(var t in types){
                if(t==kind)return Math.Min(left,bin.GetValueOrDefault(t));
                left-=Math.Min(left,bin.GetValueOrDefault(t));
            }
            return 0;
        }
        return Reserve(TimberStock,wood)+Reserve(RockStock,rock);
    }

    static bool BusyWorkplace(VillageLot lot)=>lot.Phase==BuildPhase.Open && !Housing(lot) &&
        lot.Parcel.Level<VillagePlan.MaxLevel(lot.Parcel.Design) && lot.Staff.Count>=2;
    bool ImproveBuilding(VillageLot lot,int ms,ExplorerState[] players){
        var parcel=lot.Parcel;
        bool workshop=BusyWorkplace(lot);
        if(lot.Editing)return false;
        if(!workshop && (!parcel.HomeImprovements || lot.Phase!=BuildPhase.Open || parcel.Level>=3 || !Housing(lot)) || Sheltering(lot))return false;
        lot.HomeTime+=Math.Min(30000,ms);
        if(lot.HomeTime<30000)return false;
        lot.HomeTime-=30000;
        // Village catch-up and sleep cannot mint work days. Sample at most one
        // inspection interval of the world's saved ten-Hz clock.
        var now=Animals.ActiveTicks;
        int elapsed=(int)Math.Clamp(now-(lot.UpgradeSample??now),0,300);
        lot.UpgradeSample=now;
        if(!HallReady(lot))return false;
        var (owner,post)=workshop?(lot.Staff.FirstOrDefault(t=>t.Call==null && Visiting(lot,t)==null),lot):Householder(lot);
        if(!workshop && parcel.HomeOwner==null)owner=lot.Staff.FirstOrDefault(t=>t.Named && t.Call==null && Visiting(lot,t)==null);
        bool atDoor=owner?.Call is {Evening:{Returning:false}} walk && walk.Elapsed==walk.Travel && walk.To==lot.Front;
        if(owner==null || owner.Call!=null && !atDoor || Visiting(lot,owner)!=null || post!=null && (Sheltering(post) ||
            post!=lot && !atDoor && !SafeTrip(post.Front,lot.Front,owner.Look+1)) ||
            Contents(lot.Store) is not {} stock || Warded(lot.Store,1,owner.Look+1))return false;
        var (have,needed)=UpgradeStock(lot);
        if(have<needed)return false;
        lot.UpgradeTicks=Math.Min(lot.UpgradeDuration,lot.UpgradeTicks+elapsed);
        if(lot.UpgradeTicks<lot.UpgradeDuration)return elapsed>0;
        var old=parcel.Plan;
        var next=VillagePlan.For(parcel.Design,parcel.Style,parcel.Level+1,windPlan:parcel.WindPlan);
        if(old.Radius!=next.Radius || old.Depth!=next.Depth || !Inside(lot.Front+new Cell(0,next.Height,0)) ||
            workshop && (DamageOf(lot)>0 || SiteWarded(lot,owner.Look+1)))return false;

        // Only replace the parts belonging to the existing plan. A failed
        // survey leaves the old roof, sign, fixtures and all supplies intact.
        var edits=new List<Cell>();
        foreach(var p in old.Blocks.Keys.Union(next.Blocks.Keys)){
            var before=old.Blocks.GetValueOrDefault(p);
            var after=next.Blocks.GetValueOrDefault(p);
            var shape=old.Shapes.GetValueOrDefault(p);
            if(before==after && Equals(shape,next.Shapes.GetValueOrDefault(p)))continue;
            var at=lot.Front+p;
            if(Block(at)!=before || !Equals(DesignAt(at),shape) || Warded(at,1,owner.Look+1) ||
               Contents(at)!=null || OrderAt(at)!=null || RestingPart(at)!=null || PedestalOccupied(at) ||
               wheelCells.ContainsKey(at) || InBelt(at) || OnTrack(at) || TransportBusy(at) ||
               Animals.Occupied(at) || players.Any(player=>player.Touches(at)) ||
               workshop && before==Air && lot.Staff.Any(w=>WorkerAt(lot,w)==at))return false;
            edits.Add(p);
        }
        var (wood,rock)=UpgradeCost(parcel);
        void Pay(Tile[] types,int left){
            foreach(var t in types){
                int n=Math.Min(left,stock.GetValueOrDefault(t));
                if(n>0){Debit(stock,t,n);left-=n;}
            }
        }
        lot.Openings.RemoveWhere(c=>!next.Blocks.ContainsKey(c));
        Pay(TimberStock,wood);Pay(RockStock,rock);
        foreach(var p in edits){
            if(next.Shapes.TryGetValue(p,out var shape))SetDesign(lot.Front+p,shape);
            else Set(lot.Front+p,next.Blocks.GetValueOrDefault(p));
        }
        parcel.PaidWood=Math.Min(1000,parcel.PaidWood+wood);parcel.PaidStone=Math.Min(1000,parcel.PaidStone+rock);parcel.Level++;
        parcel.TierPlan=true;
        parcel.AccessPlan=true;
        parcel.FinishPlan=true;
        lot.UpgradeTicks=0;lot.UpgradeSample=now;
        lot.Completed=next.Steps.Length;
        Practise(owner,ResidentSkill.Building);
        return true;
    }
}
