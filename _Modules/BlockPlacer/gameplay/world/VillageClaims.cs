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
    [JsonInclude] public TableVisit? Visit {get;internal set;}
    [JsonInclude] public int TableClock {get;internal set;}
    [JsonInclude] public Guid LastWest {get;internal set;}
    [JsonInclude] public Guid LastEast {get;internal set;}
    [JsonInclude] public long SharedTables {get;internal set;}
    [JsonInclude] public Cell Centre {get;internal set;}
    [JsonInclude] public int? Manager {get;internal set;}
    public bool ManagedBy(int seat)=>seat is 0 or 1 && Manager==seat;
}

public sealed record VillageCall(Cell From,Cell To,int Travel)
{
    public bool ToPlayer {get;init;}
    public int Elapsed {get;set;}
    [JsonIgnore] public Cell Position=>Cell.At(Vector3.Lerp(From.Centre,To.Centre,Math.Min(1,Elapsed/(float)Travel)));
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
    void JoinVillage(VillageLot lot,VillageLot? parent=null,int? builder=null){
        // Resolve once, never rebuild groups from proximity when claiming.
        var village=parent!=null?VillageOf(parent):Villages
            .Where(v=>InRange(v.Centre,lot.Front,40) && (builder==null || v.Manager==null || v.Manager==builder))
            .MinBy(v=>Vector3.DistanceSquared(lot.Front.Centre,v.Centre.Centre));
        if(village!=null && Lot(village.Centre)?.VillageId!=village.Id)village.Centre=lot.Front;
        lot.VillageId=(village??Found(lot.Front)).Id;
    }
    void Depart(VillageLot lot){
        var village=VillageOf(lot);
        if(village.Centre!=lot.Front)return;
        var next=Members(village).OrderByDescending(l=>l.Grow).ThenByDescending(l=>l.Phase==BuildPhase.Open).FirstOrDefault();
        if(next==null){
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
        foreach(var village in saved){
            if(village==null || village.Id==Guid.Empty || village.Manager is <0 or >1 ||
               village.TableClock is <0 or >=60000 || village.SharedTables<0 ||
               string.IsNullOrWhiteSpace(village.Name) || !ValidLabel(village.Name) ||
               village.Arrival is {} guest && (!VillagePlan.ValidTenant(guest) || !guest.Named || !known.Add(guest.Identity)) ||
               village.Available==null || village.Available.Any(t=>!VillagePlan.ValidTenant(t) || t.Call!=null || !known.Add(t.Identity)) ||
               !Inside(village.Centre) ||
               ((Lot(village.Centre) is not {} centre || centre.Front!=village.Centre || centre.VillageId!=village.Id) &&
                   (village.Available.Count==0 || Members(village).Any())) ||
               !settlements.TryAdd(village.Id,village))throw new InvalidDataException("Invalid village");
        }
        foreach(var lot in lots){
            if(!settlements.TryGetValue(lot.VillageId,out var village))throw new InvalidDataException("Unknown village");
            foreach(var t in lot.Staff)if(t.Call is {} c && (village.Manager==null || c.Travel is <1 or >120000 ||
                c.Elapsed<0 || c.Elapsed>=c.Travel+30000 || !Inside(c.To) ||
                !c.ToPlayer && !InRange(village.Centre,c.To,4) || !InRange(c.From,c.To,240)))
                throw new InvalidDataException("Invalid village call");
        }
        foreach(var town in Villages)
            if(town.Visit is {} visit && (town.TableClock>=1000 || !Ready(town,visit,out _)))town.Visit=null;
    }
    public bool Claim(Settlement village,int seat){
        if(!Known(village) || seat is not (0 or 1) || village.Manager!=null)return false;
        village.Manager=seat;Welcome(village);return true;
    }
    public bool StopManaging(Settlement village,int seat){
        if(!Known(village) || !village.ManagedBy(seat))return false;
        foreach(var l in Members(village)){
            l.RecruitPaused=false;
            foreach(var t in l.Staff)t.Call=null;
        }
        village.Manager=null;return true;
    }
    public bool Fire(VillageLot lot,Tenant person,int seat){
        if(!Manages(lot,seat) || !lot.Staff.Remove(person))return false;
        VillageOf(lot).Available.Add(person);
        lot.RecruitPaused=lot.Staff.Count==0;
        person.Call=null;return true;
    }
    public bool FitArmour(Settlement village,Tenant person,int slot,int item,int seat){
        if(!Known(village) || !village.ManagedBy(seat) || !person.AllowsFitting(slot,item) ||
           !(village.Available.Contains(person) || Members(village).Any(l=>l.Staff.Contains(person))))return false;
        person.Armour[slot]=item;return true;
    }
    public bool Dismiss(Settlement village,Tenant person,ExplorerState[] players,int seat){
        if(!Known(village) || !village.ManagedBy(seat) || players.Any(p=>p.Spouse==person.Identity))return false;
        var lot=Members(village).FirstOrDefault(l=>l.Staff.Contains(person));
        if(lot!=null && !Fire(lot,person,seat))return false;
        if(!village.Available.Remove(person))return false;
        if(village.Available.Count==0 && !Members(village).Any())settlements.Remove(village.Id);
        return true;
    }
    public bool Assign(VillageLot lot,Tenant person,int job,int seat){
        if(!Manages(lot,seat) || !VillageOf(lot).Available.Contains(person) ||
            !Recruit(lot,person with{Job=job}))return false;
        VillageOf(lot).Available.Remove(person);return true;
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
        var from=WorkerAt(lot,person);
        if(!Inside(target) || !InRange(from,target,240) || !SafeTrip(from,target,person.Look+1))return false;
        if(Visiting(lot,person)!=null)VillageOf(lot).Visit=null;
        person.Call=new(from,target,Math.Max(1000,(int)Math.Ceiling(500*Vector3.Distance(from.Centre,target.Centre)))){ToPlayer=toPlayer};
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
