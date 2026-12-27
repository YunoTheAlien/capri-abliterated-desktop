using System.Numerics;
using System.Text.Json.Serialization;

namespace BlockPlacer.Gameplay;

public sealed class Settlement
{
    public Guid Id {get;init;}=Guid.NewGuid();
    public required string Name {get;init;}
    public List<Tenant> Available {get;init;}=[];
    public Tenant? Arrival {get;set;}
    public bool ReceivedVisitor {get;set;}
    // A detached plot retains its own staff and inventory until the player links it again.
    [JsonInclude] public long Treasury {get;internal set;}
    [JsonInclude] public bool Detached {get;internal set;}
    [JsonInclude] public Guid? MovingGuest {get;internal set;}
    [JsonInclude] public long? NextArrivalDay {get;internal set;}
    [JsonInclude] public TableVisit? Visit {get;internal set;}
    [JsonInclude] public LanternNight? Lantern {get;internal set;}
    [JsonInclude] public long? LastLanternDay {get;internal set;}
    [JsonInclude] public int TableClock {get;internal set;}
    [JsonInclude] public Guid LastWest {get;internal set;}
    [JsonInclude] public Guid LastEast {get;internal set;}
    [JsonInclude] public long SharedTables {get;internal set;}
    [JsonInclude] public long? LastFishingDay {get;internal set;}
    [JsonInclude] public FarmCart Cart {get;internal set;}=new();
    [JsonInclude] public FestivalStock Festival {get;internal set;}=new();
    [JsonInclude] public GardenPot? Pot {get;internal set;}
    [JsonInclude] public Cell Centre {get;internal set;}
    [JsonInclude] public int? Manager {get;internal set;}
    public bool ManagedBy(int seat)=>seat is 0 or 1 && Manager==seat;
}

public sealed record VillageCall(Cell From,Cell To,int Travel)
{
    public bool ToPlayer {get;init;}
    public int Elapsed {get;set;}
    public ResidentWalk? Trip {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveningWalk? Evening {get;init;}
    [JsonIgnore] public string? HomeTask=>Evening==null?null:Evening.Returning?"Back to work":
        Evening.AdviceSeat>=0?Elapsed==Travel?"Personal time":"Evening plans":
        Elapsed==Travel?"At home":"Walking home";
    [JsonIgnore] public Cell Position=>Trip!=null?Trip.Route[Elapsed/500]:
        Evening!=null?Evening.Route[Elapsed/500]:
        Cell.At(Vector3.Lerp(From.Centre,To.Centre,Math.Min(1,Elapsed/(float)Travel)));
}

public sealed partial class Valley
{
    readonly Dictionary<Guid,Settlement> settlements=[];
    public IEnumerable<Settlement> Villages=>settlements.Values;
    public IEnumerable<Tenant> ResidentsAndFormer()=>lots.SelectMany(l=>l.Staff.Concat(l.Parcel.Previous))
        .Concat(Villages.SelectMany(v=>v.Available))
        .Concat(Villages.Select(v=>v.Arrival).OfType<Tenant>());
    public Settlement VillageOf(VillageLot lot)=>settlements[lot.VillageId];
    // A worker's appearance and a satellite workshop's remodel must not change the town palette.
    public int VillageStyle(Settlement village)=>Lot(village.Centre)?.Parcel.Style??0;
    public IEnumerable<VillageLot> Members(Settlement village)=>lots.Where(l=>l.VillageId==village.Id);
    bool Known(Settlement village)=>settlements.GetValueOrDefault(village.Id)==village;
    public bool Manages(VillageLot lot,int seat)=>Lot(lot.Front)==lot &&
        settlements.TryGetValue(lot.VillageId,out var village) && village.ManagedBy(seat);

    Settlement Found(Cell front){
        string[] names=["Riverside","Alder Hollow","Birch Hill","Copperford","Millbrook","Westmere","Pine Reach","Orchard Vale"];
        string name=names.FirstOrDefault(n=>!Villages.Any(v=>v.Name==n))??"";
        for(int i=names.Length+1;name=="";i++)
            if(!Villages.Any(v=>v.Name=="Village "+i))name="Village "+i;
        var village=new Settlement{Name=name,Centre=front};
        settlements.Add(village.Id,village);
        return village;
    }
    Settlement? Destination(Cell front,VillageLot? parent,int? builder,Settlement? homeTown)=>
        homeTown??(parent!=null?VillageOf(parent):Villages
            .Where(v=>!v.Detached && (InRange(v.Centre,front,40) || InVillageArea(v,front)) && (builder==null || v.Manager==null || v.Manager==builder))
            .MinBy(v=>Vector3.DistanceSquared(front.Centre,v.Centre.Centre)));
    void JoinVillage(VillageLot lot,VillageLot? parent=null,int? builder=null,Settlement? homeTown=null){
        // Resolve once, never rebuild groups from proximity when claiming.
        var village=Destination(lot.Front,parent,builder,homeTown);
        if(village!=null && Lot(village.Centre)?.VillageId!=village.Id)village.Centre=lot.Front;
        if(village!=null)village.Detached=false;
        village??=Found(lot.Front);
        lot.VillageId=village.Id;
        village.Treasury+=lot.Parcel.PackedTreasury;
        lot.Parcel.PackedTreasury=0;
    }
    // A building joins any village by choice, at any distance. Only an independent
    // village or the player's own can take it or give it up.
    public bool CanConnect(VillageLot lot,int seat)=>Lot(lot.Front)==lot && Joinable(VillageOf(lot),seat) && Villages.Any(v=>!v.Detached && v.Id!=lot.VillageId && Joinable(v,seat));
    public bool CanDisconnect(VillageLot lot,int seat)=>seat is 0 or 1 && Lot(lot.Front)==lot &&
        lot.Phase==BuildPhase.Open && VillageOf(lot) is {Detached:false} village && Joinable(village,seat) &&
        Members(village).Skip(1).Any();
    public bool Disconnect(VillageLot lot,int seat){
        if(!CanDisconnect(lot,seat))return false;
        var separate=Found(lot.Front);
        if(!Connect(lot,separate,seat)){settlements.Remove(separate.Id);return false;}
        separate.Detached=true;
        return true;
    }
    // A building outside town starts as a one-site settlement. Discovery belongs
    // to the plot, so a new building on the same ground starts undiscovered.
    public IEnumerable<VillageLot> DiscoveredSites(Settlement destination,int seat){
        if(seat is <0 or >1 || !Known(destination) || !Joinable(destination,seat))yield break;
        var singles=lots.GroupBy(l=>l.VillageId).Where(g=>g.Key!=destination.Id && g.Count()==1);
        foreach(var group in singles){
            var site=group.First();
            if((site.SeenBy & (1<<seat))!=0 && site.Phase==BuildPhase.Open && VillageOf(site).Manager==null &&
                site.Community==null && !VillagePlan.Hall(site.Parcel.Design))yield return site;
        }
    }
    bool Joinable(Settlement village,int seat)=>village.Manager==null || village.ManagedBy(seat);
    public bool Connect(VillageLot lot,Settlement village,int seat){
        if(seat is <0 or >1 || Lot(lot.Front)!=lot || !Known(village) || village.Detached || lot.VillageId==village.Id)return false;
        var old=VillageOf(lot);
        if(!Joinable(old,seat) || !Joinable(village,seat))return false;
        if(Lot(village.Centre)?.VillageId!=village.Id)village.Centre=lot.Front;
        lot.VillageId=village.Id;
        if(lot.Community!=null)lot.Community=lot.Front==village.Centre?null:village.Centre;
        foreach(var t in lot.Staff)t.Call=null;
        if(old.Centre!=lot.Front)return true;
        var next=Members(old).OrderByDescending(l=>l.Grow).ThenByDescending(l=>l.Phase==BuildPhase.Open).FirstOrDefault();
        if(next==null){
            // As when the last building is taken down: a village without buildings is kept only
            // for its residents. An arriving guest alone cannot hold it, and would not load.
            village.Treasury+=old.Treasury;old.Treasury=0;
            if(old.Available.Count==0)settlements.Remove(old.Id);
            return true;
        }
        old.Centre=next.Front;
        foreach(var l in Members(old)){
            if(l.Community==lot.Front)l.Community=l==next?null:next.Front;
            foreach(var t in l.Staff)t.Call=null;
        }
        return true;
    }
    void Depart(VillageLot lot){
        var village=VillageOf(lot);
        if(village.Centre!=lot.Front)return;
        var next=Members(village).OrderByDescending(l=>l.Grow).ThenByDescending(l=>l.Phase==BuildPhase.Open).FirstOrDefault();
        if(next==null){
            lot.Parcel.PackedTreasury=village.Treasury;village.Treasury=0;
            if(village.Available.Count==0)settlements.Remove(village.Id);
            return;
        }
        village.Centre=next.Front;
        foreach(var l in Members(village)){
            if(l.Community==lot.Front)l.Community=l==next?null:next.Front;
            foreach(var t in l.Staff)t.Call=null;
        }
    }
    internal void RestoreVillages(Settlement[]? saved){
        if(saved==null){
            // Older worlds have growth centres and child addresses only.
            foreach(var l in lots.Where(l=>l.Grow))l.VillageId=Found(l.Front).Id;
            foreach(var l in lots.Where(l=>l.VillageId==Guid.Empty && l.Community!=null)){
                var parent=Lot(l.Community!.Value);
                if(parent!=null && parent.Front==l.Community){
                    if(parent.VillageId==Guid.Empty)parent.VillageId=Found(parent.Front).Id;
                    JoinVillage(l,parent);
                }
            }
            foreach(var l in lots.Where(l=>l.VillageId==Guid.Empty))JoinVillage(l);
            return;
        }
        var known=lots.SelectMany(l=>l.Staff).Select(t=>t.Identity).ToHashSet();
        var moving=new HashSet<Guid>();
        foreach(var village in saved){
            if(village==null || village.Treasury is <0 or >1000000000000000 || village.Id==Guid.Empty || village.Manager is <0 or >1 ||
               village.NextArrivalDay<0 || village.MovingGuest is {} id && (id==Guid.Empty || !moving.Add(id) || village.NextArrivalDay!=null) ||
               (village.MovingGuest!=null || village.NextArrivalDay!=null) && (!village.ReceivedVisitor || village.Arrival!=null) ||
               village.TableClock is <0 or >=60000 || village.SharedTables<0 || village.LastFishingDay<0 ||
               village.Cart==null || !village.Cart.Valid() || village.Festival?.Valid()!=true ||
               string.IsNullOrWhiteSpace(village.Name) || !ValidLabel(village.Name) ||
               village.Arrival is {} guest && (!VillagePlan.ValidTenant(guest) || guest.Call!=null || !guest.Named || !known.Add(guest.Identity)) ||
               village.Available==null || village.Available.Any(t=>!VillagePlan.ValidTenant(t) ||
                   t.Call is {} visit && (!t.Named || (visit.Evening is {} walk
                       ?walk.AdviceSeat<0 || !walk.Valid(visit) || !ValidStoryWalk(t,walk)
                       :visit.Trip?.Valid(visit)!=true)) || !known.Add(t.Identity)) ||
               !Inside(village.Centre) ||
               ((Lot(village.Centre) is not {} centre || centre.Front!=village.Centre || centre.VillageId!=village.Id) &&
                   (village.Available.Count==0 || Members(village).Any())) ||
               !settlements.TryAdd(village.Id,village))throw new InvalidDataException("Invalid village");
        }
        foreach(var lot in lots){
            if(!settlements.TryGetValue(lot.VillageId,out var village))throw new InvalidDataException("Unknown village");
            foreach(var t in lot.Staff)if(t.Call is {} c && (c.Evening is {} walk?!t.Named || t.LastHomeDay<0 || !walk.Valid(c) || !ValidStoryWalk(t,walk):
                c.Trip is {} trip?!t.Named || !trip.Valid(c):
                village.Manager==null || c.Travel is <1 or >120000 ||
                c.Elapsed<0 || c.Elapsed>=c.Travel+30000 || !Inside(c.To) ||
                !c.ToPlayer && !InRange(village.Centre,c.To,4) || !InRange(c.From,c.To,240)))
                throw new InvalidDataException("Invalid village call");
        }
    }
    internal void RestoreVisits(){
        foreach(var post in lots)foreach(var person in post.Staff)
            if(person.Call is {Evening:not null} call && !HomeOpen(post,person,call))person.Call=null;
        walkingOut=ResidentsAndFormer().Any(t=>t.Call is {Trip:not null} or {Evening:not null});
        // A visit also depends on the restored wards, weather and market day.
        foreach(var town in Villages){
            CheckMarket(town);
            if(town.Visit is {} visit && (town.TableClock>=1000 || !Ready(town,visit,out _)))EndVisit(town);
        }
    }
    public bool Claim(Settlement village,int seat){
        if(!Known(village) || seat is not (0 or 1) || village.Manager!=null)return false;
        village.Detached=false;village.Manager=seat;
        if(!village.ReceivedVisitor)Welcome(village);
        return true;
    }
    public bool StopManaging(Settlement village,int seat){
        if(!Known(village) || !village.ManagedBy(seat))return false;
        foreach(var l in Members(village)){
            l.RecruitPaused=false;l.ShopChest=false;
            l.FieldSeed=Tile.Air;l.Bake=Tile.Bread;l.Smelt=Tile.Air;
            if(l.FishingBreaks)SetFishingBreaks(l,seat,false);
            foreach(var t in l.Staff)t.Call=null;
        }
        if(village.Lantern is {Pattern:0})ClearMarket(village);
        village.Manager=null;return true;
    }
    public bool Fire(VillageLot lot,Tenant person,int seat){
        if(!Manages(lot,seat) || !lot.Staff.Remove(person))return false;
        if(!lot.HasShop)lot.ShopChest=false;
        lot.Deliveries?.Remove(person.Identity);
        VillageOf(lot).Available.Add(person);
        if(Visiting(lot,person)!=null)EndVisit(VillageOf(lot));
        CheckMarket(VillageOf(lot));
        lot.RecruitPaused=lot.Staff.Count==0;
        person.Call=null;return true;
    }
    bool CanDress(Settlement village,Tenant person,int seat)=>Known(village) && village.ManagedBy(seat) &&
        (village.Available.Any(t=>ReferenceEquals(t,person)) || Members(village).Any(l=>l.Staff.Any(t=>ReferenceEquals(t,person))));
    public bool FitArmour(Settlement village,Tenant person,int slot,int item,int seat){
        if(!CanDress(village,person,seat) || !person.AllowsFitting(slot,item))return false;
        person.Armour[slot]=item;return true;
    }
    public bool FitOutfit(Settlement village,Tenant person,int[]? items,int dye,int seat){
        if(items?.Length!=Tenant.SlotCount || dye is <0 or >3 || !CanDress(village,person,seat))return false;
        for(int i=0;i<items.Length;i++)if(!person.AllowsFitting(i,items[i]))return false;
        items.CopyTo(person.Armour,0);person.Dye=dye;
        return true;
    }
    public bool Dismiss(Settlement village,Tenant person,ExplorerState[] players,int seat){
        if(person.Named || !Known(village) || !village.ManagedBy(seat) || players.Any(p=>p.Spouse==person.Identity))return false;
        var lot=Members(village).FirstOrDefault(l=>l.Staff.Contains(person));
        if(lot!=null && !Fire(lot,person,seat))return false;
        if(!village.Available.Remove(person))return false;
        if(village.Available.Count==0 && !Members(village).Any())settlements.Remove(village.Id);
        return true;
    }
    public bool SetIsolation(Settlement town,Tenant person,bool isolated,int seat){
        if(!Known(town) || !town.ManagedBy(seat) || !person.Named || person.Isolated==isolated ||
            !town.Available.Any(t=>ReferenceEquals(t,person)) &&
            !Members(town).Any(l=>l.Staff.Any(t=>ReferenceEquals(t,person))))return false;
        person.Isolated=isolated;
        // Recheck both confirmed walks and pending invitations. The event and
        // its stock still belong to the market, even when it needs new guests.
        if(town.Visit is {} visit && PairSplit(town,visit.West,visit.East))town.Visit=null;
        if(town.Lantern is {Pattern:0} pending && PairSplit(town,pending.West,pending.East))
            pending.West=pending.East=Guid.Empty;
        return true;
    }
    public bool Assign(VillageLot lot,Tenant person,int job,int seat){
        if(!Manages(lot,seat) || !VillageOf(lot).Available.Contains(person) ||
            !Recruit(lot,person with{Job=job,Call=null}))return false;
        var town=VillageOf(lot);
        if(town.Visit?.Includes(person.Identity)==true)EndVisit(town);
        town.Available.Remove(person);return true;
    }
    public int CallTenants(VillageLot lot,int seat,ExplorerState player){
        if(!Manages(lot,seat) || Sheltering(lot))return 0;
        var target=Cell.At(player.Feet);
        int n=0;
        foreach(var person in lot.Staff){
            var at=target+new Cell(n==0?-1:1,0,0);
            if(StartCall(lot,person,at,true))n++;
        }
        return n;
    }
    bool StartCall(VillageLot lot,Tenant person,Cell target,bool toPlayer){
        if(person.Call?.Trip!=null)return false;
        var from=WorkerAt(lot,person);
        if(!Inside(target))return false;
        // Past the rescue distance a resident arrives at once rather than
        // crossing terrain in a straight line.
        bool far=!InRange(from,target,RescueDistance);
        if(!far && !SafeTrip(from,target,person.Look+1) || far && Warded(target,2,person.Look+1))return false;
        if(Visiting(lot,person)!=null)EndVisit(VillageOf(lot));
        person.Call=far?new(target,target,1000){Elapsed=1000,ToPlayer=toPlayer}:
            new(from,target,Math.Max(1000,(int)Math.Ceiling(500*Vector3.Distance(from.Centre,target.Centre)))){ToPlayer=toPlayer};
        return true;
    }
    public int CallVillagers(Settlement village,int seat,Tenant? only=null){
        if(!Known(village) || !village.ManagedBy(seat) || Lot(village.Centre) is not {} centre || Sheltering(centre))return 0;
        int n=0,index=0;
        foreach(var lot in Members(village)){
            foreach(var person in lot.Staff){
                int place=index++%10;
                if(only!=null && person!=only || Sheltering(lot))continue;
                var target=village.Centre+new Cell(place%5-2,0,1+place/5);
                if(StartCall(lot,person,target,false))n++;
            }
        }
        return n;
    }
    public bool EndCall(VillageLot home,Tenant person,int seat){
        if(!Manages(home,seat) || !home.Staff.Contains(person) || person.Call==null)return false;
        if(person.Call.Evening is {} walk){walk.Returning=true;return true;}
        person.Call=null;return true;
    }
    bool AdvanceCall(VillageLot lot,Tenant person,int ms){
        if(person.Call is not {} call)return false;
        call.Elapsed+=Math.Min(ms,60000);
        if(call.Elapsed<call.Travel+30000 && !Sheltering(lot) && (call.ToPlayer || !Sheltering(Lot(VillageOf(lot).Centre)!)) &&
            SafeTrip(call.From,call.To,person.Look+1))return false;
        person.Call=null;return true;
    }
}
