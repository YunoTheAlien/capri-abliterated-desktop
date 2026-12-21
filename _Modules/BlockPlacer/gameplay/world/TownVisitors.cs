using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public bool CarriesHome(Tenant person)=>FittedStock.Letterboxes(Bag).Any(p=>p.HomeOwner==person.Identity);
    public bool TakePlan(int design,int style,int level){
        var plan=new Parcel{Design=design,Style=style,Level=level};
        return FitPlan(plan);
    }
    internal bool FitPlan(Parcel plan){
        if(!plan.Valid() || Bag.GetValueOrDefault(Letterbox)>=100000000)return false;
        FittedStock.Append(Bag,Letterbox,[new(new(Letterbox){Building=plan},1)]);
        Give(Letterbox);FittedStock.SelectPlan(Bag,plan);Equip(Letterbox);return true;
    }
}

public sealed partial class Valley
{
    // One bit per original Neoni neighbour travelling inside a letterbox.
    internal ushort Travellers;
    void TrackTravellers(Parcel parcel,bool leaving){
        foreach(var t in parcel.Previous.Where(t=>t.Named)){
            int bit=1<<(t.Look%16);
            Travellers=(ushort)(leaving?Travellers|bit:Travellers&~bit);
        }
    }
    public HashSet<int> KnownCast()=>ResidentsAndFormer().Where(t=>t.Named).Select(t=>t.Look%16)
        .Concat(Enumerable.Range(0,16).Where(i=>(Travellers&(1<<i))!=0)).ToHashSet();
    IEnumerable<Parcel> PackedPlans(ExplorerState[] players){
        foreach(var bag in players.Select(p=>p.Bag).Concat(chests.Values))
            if(bag.ContainsKey(Letterbox))foreach(var plan in FittedStock.Letterboxes(bag))yield return plan;
        foreach(var drop in GroundDrops)if(drop.Part.Building is {} plan)yield return plan;
        foreach(var line in lines.Values)if(line.Loaded)
            for(int i=0;i<line.Capacity;i++)if(line.At(i)?.Building is {} plan)yield return plan;
    }
    internal void RestoreArrivals(ExplorerState[] players){
        // Wait for inventories, belts and drops before inferring an older address.
        foreach(var lot in lots.Where(l=>l.Phase==BuildPhase.Open && l.Parcel.HomeImprovements &&
            l.Parcel.HomeOwner==null && Housing(l))){
            if(lot.Staff.Where(t=>t.Named).ToArray() is [var owner] &&
                !lots.Any(l=>l.Parcel.HomeOwner==owner.Identity) && !HomePacked(owner,players))
                lot.Parcel.HomeOwner=owner.Identity;
        }
        // Old saves had no origin on guest plans. Only link an unambiguous pair.
        var waiting=Villages.Where(v=>v.ReceivedVisitor && v.Arrival==null &&
            v.NextArrivalDay==null && v.MovingGuest==null).ToArray();
        if(waiting is [var origin]){
            var pending=PackedPlans(players).Concat(lots.Select(l=>l.Parcel))
                .Where(p=>p.MoveIn).Select(p=>p.Previous[0].Identity)
                .Where(id=>!Villages.Any(v=>v.MovingGuest==id)).Take(2).ToArray();
            if(pending is [var guest])origin.MovingGuest=guest;
        }
        foreach(var town in waiting)if(town.MovingGuest==null)town.NextArrivalDay=MarketDay+1;
        foreach(var town in Villages)if(!town.ReceivedVisitor && town.Manager!=null)Welcome(town);
    }
    bool Welcome(Settlement town){
        if(town.Manager==null || town.Arrival!=null || town.MovingGuest!=null ||
            Lot(town.Centre) is not {} centre || centre.VillageId!=town.Id)return false;
        if(town.ReceivedVisitor && (centre.Phase!=BuildPhase.Open || scheduled && !centre.Awake || Sheltering(centre)))return false;
        var known=KnownCast();
        if(known.Count==16){
            town.ReceivedVisitor=true;town.NextArrivalDay=MarketDay+1;
            return false;
        }
        var choices=Enumerable.Range(0,16).Except(known);
        if(town.ReceivedVisitor){
            var meeting=town.Centre+new Cell(0,0,1);
            choices=choices.Where(i=>StreetLanding(meeting,i+1));
        }
        var guests=choices.ToArray();
        if(guests.Length==0)return false;
        town.ReceivedVisitor=true;
        town.NextArrivalDay=null;
        town.Arrival=Visitor(centre,0,guests[Random.Shared.Next(guests.Length)]);
        return true;
    }
    public string ArrivalStatus(Settlement town){
        if(town.MovingGuest is {} guest){
            var site=lots.Find(l=>l.Parcel.MoveIn && l.Parcel.Previous[0].Identity==guest);
            if(site==null || site.Phase==BuildPhase.Packed)return "Place the new letterbox";
            if(MoveInBlocked(site))return "Allow the guest through the ward";
            return site.Phase==BuildPhase.Supplies?"Supply the new home":"Building the new home";
        }
        var known=KnownCast();
        if(known.Count==16)return "All 16 neighbours accounted for";
        if(town.NextArrivalDay>MarketDay || UntilDusk==0)return "Expected after dawn";
        if(Lot(town.Centre) is not {Phase:BuildPhase.Open} centre || Sheltering(centre))return "Waiting for a safe centre";
        return Enumerable.Range(0,16).Except(known).Any(i=>StreetLanding(town.Centre+new Cell(0,0,1),i+1))?
            "Meet at the village centre":"Clear the meeting point";
    }
    public int GuestHome(Settlement town,Tenant guest){
        int type=guest.Look%16/3;
        return Lot(town.Centre)?.Parcel.Design>=VillagePlan.District?VillagePlan.District+2*(type%3):VillagePlan.Home(type);
    }
    public bool TakeHouse(Settlement town,ExplorerState[] players,int seat,Tenant? expected=null){
        if(!Known(town) || !town.ManagedBy(seat) || seat>=players.Length || town.Arrival is not {} guest ||
           expected!=null && !ReferenceEquals(expected,guest))return false;
        int design=GuestHome(town,guest);
        var home=new Parcel{Design=design,Style=VillageStyle(town),MoveIn=true,Previous=[guest]};
        if(!players[seat].FitPlan(home))return false;
        TrackTravellers(home,true);town.Arrival=null;town.MovingGuest=guest.Identity;
        return true;
    }
    static readonly string[] First=["Arden","Kit","Sage","Marlow","Rue","Winter","Brook","Ash","Jules","Indigo","Ari","Emery","Quinn","Rowan","Finch","River",
        "Briar","Linden","Robin","Reese","Oakley","Kai","Blair","Ellis","Rio","Ember","Rory","Lark","Storm","Reed","Perry","August"];
    public static Tenant NewNeighbour(int job,ISet<int> used){
        int look=Random.Shared.Next(Tenant.Generated,Tenant.LookLimit);
        while(used.Contains(look))look=look+1==Tenant.LookLimit?Tenant.Generated:look+1;
        string[] places=["bay","field","hill","wood","well","ford","side","vale","by","brook","ley","water"];
        int n=(look-Tenant.Generated)/16;
        return new(First[n%First.Length]+" "+Family[n/32%Family.Length]+places[n/256%places.Length],job,look);
    }
    public Tenant Visitor(VillageLot lot,int job,int? appearance=null){
        var known=KnownCast();
        if(appearance==null && known.Count<16){
            int start=(int)((uint)HashCode.Combine(Seed,lot.Front,known.Count)%16);
            appearance=Enumerable.Range(0,16).Select(i=>(start+i)%16).First(n=>!known.Contains(n));
        }
        if(appearance is >=0 and <16 && !known.Contains(appearance.Value)){
            int i=appearance.Value;
            return new(TownNames[i]+" "+Family[Random.Shared.Next(Family.Length)],job,i);
        }
        return NewNeighbour(job,ResidentsAndFormer().Select(t=>t.Look).ToHashSet());
    }
}
