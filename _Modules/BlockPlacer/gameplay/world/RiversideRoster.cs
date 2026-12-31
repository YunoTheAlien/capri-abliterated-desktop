namespace BlockPlacer.Gameplay;

// A retry deserializes a fresh array. Compare slot values so the host can
// return the original result for the same command after a lost reply.
public sealed record OutfitChoice(int[]? Slots){
    public bool Equals(OutfitChoice? other)=>other!=null &&
        (Slots==null?other.Slots==null:other.Slots!=null && Slots.AsSpan().SequenceEqual(other.Slots));
    public override int GetHashCode(){
        var hash=new HashCode();
        if(Slots!=null)foreach(int part in Slots)hash.Add(part);
        return hash.ToHashCode();
    }
}
public enum RosterAction { Read,Claim,Release,Isolate,Rejoin,Fit,Dye,Role,Fire,Assign,Dismiss,Call,Return,CallAll,ReturnAll,Production,Recruit,Hire,Outfit,Delivery,Connect,Disconnect,Adopt }
public sealed record RosterQuery(Guid Village=default,int Page=0,string Search="",int BuildingPage=0,
    RosterAction Action=RosterAction.Read,Guid Who=default,Cell? Post=null,int Job=-1,int Value=0,int Slot=-1,Cell? Target=null,
    OutfitChoice? Outfit=null,DeliveryQuery? Routes=null,Cell? Connect=null,bool Discover=false,PetOffer? Pet=null,Cell? TenantsAt=null);
public sealed record VillageEntry(Guid Id,string Name,Cell Centre,int? Manager,bool Mine,int Count,int Buildings=0,int HallLevel=1,long Treasury=0);
public sealed record Workplace(Cell Front,int Design,int Style,int Level,bool TierPlan=true,bool AccessPlan=true,bool FinishPlan=true,bool WindPlan=true){
    internal static Workplace At(VillageLot lot)=>new(lot.Front,lot.Parcel.Design,lot.Parcel.Style,lot.Parcel.Level,lot.Parcel.TierPlan,lot.Parcel.AccessPlan,lot.Parcel.FinishPlan,lot.Parcel.WindPlan);
    internal bool Valid=>(uint)Design<VillagePlan.Names.Length && Style is >=0 and <3 && Level>=1 && Level<=VillagePlan.MaxLevel(Design);
}
public sealed record WorkOrder(int Setting,int Sword=0,int Spells=0,int Range=0){
    internal static WorkOrder? Current(VillageLot? lot,Tenant worker){
        if(lot?.Phase!=BuildPhase.Open)return null;
        return worker.Job switch{
            1=>new((int)lot.FieldSeed),
            2=>new((int)lot.Bake),
            3=>new((int)lot.Smelt),
            12 when lot.Parcel.Design==VillagePlan.TrainingGround=>
                new((int)lot.Training,worker.SwordDrills,worker.SpellDrills,worker.GuardRange),
            _=>null
        };
    }
}
public sealed record StaffEntry(Guid Id,string Name,int Job,int Look,int Dye,int[] Armour,bool Isolated,
    int Hearts,int Dates,bool Married,bool Spouse,bool Called,Cell Position,Workplace? Post,Cell? Home,WorkOrder? Order,bool Meeting=false,string? HomeTask=null,PetOffer[]? Pets=null,
    int Health=Tenant.MaxHealth,int SwordDrills=0,int SpellDrills=0){
    public Tenant Model()=>new(Name,Job,Look){Identity=Id,Dye=Dye,Armour=[..Armour],Isolated=Isolated,Hearts=[Hearts,0],
        Health=Health,SwordDrills=SwordDrills,SpellDrills=SpellDrills};
    public string Role=>Post==null?"Unassigned":VillagePlan.Roles[Job];
}
public sealed record RecruitPreview(Guid Id,string Name,int Look,ushort Taken){
    public Tenant Model(int job)=>new(Name,job,Look){Identity=Id};
    public bool Unavailable(int look)=>(Taken&(1<<look))!=0;
}
public sealed record RosterPage(int Page,int Pages,VillageEntry[] Villages,VillageEntry? Town,StaffEntry[] People,
    int BuildingPage,int BuildingPages,Workplace[] Vacancies,RecruitPreview? Preview=null,DeliveryPage? Routes=null,Guid? Linked=null,Workplace? Linking=null,
    Workplace[]? Discovered=null){
    public const int Size=8;
    internal bool Valid()=>Villages is {Length:<=Size} && People is {Length:<=Size} && Vacancies is {Length:<=Size} &&
        Villages.All(v=>v!=null && v.Buildings>=0 && v.Treasury>=0 && v.HallLevel is >=1 and <=5) && (Linking==null || Linking.Valid) &&
        Vacancies.All(p=>p!=null && p.Valid) && (Discovered==null || Discovered.Length<=Size && Discovered.All(s=>s!=null && s.Valid)) &&
        (Preview==null || Town?.Mine==true && VillagePlan.ValidTenant(Preview.Model(0))) &&
        (Routes==null || Town!=null && Routes.Valid()) &&
        People.All(p=>p!=null && p.Armour?.Length==Tenant.SlotCount &&
            VillagePlan.ValidTenant(p.Model()) && (p.Pets==null || p.Pets.Length<=3 && p.Pets.All(a=>a!=null && a.Valid)) && (p.Post==null || p.Post.Valid));
}

public sealed partial class StockRoom
{
    // Match the solo directory. Read only the requested page, never the other seat's relationships.
    PlayResult Roster(int seat,RosterQuery? request){
        if(request is not {} q || !Enum.IsDefined(q.Action) || q.Search is not {Length:<=64} ||
            q.Page<0 || q.BuildingPage<0)return new(PlayStatus.Invalid);
        var land=world.Land;
        var player=world.Players[seat];
        VillageEntry Summary(Settlement v)=>new(v.Id,v.Name,v.Centre,v.Manager,v.ManagedBy(seat),
            v.Available.Count+land.Members(v).Sum(l=>l.Staff.Count),land.Members(v).Count(),land.HallLevel(v.Id),v.Treasury);
        static int Pages(int n)=>Math.Max(1,(n+RosterPage.Size-1)/RosterPage.Size);
        var town=q.Village==Guid.Empty?null:land.Villages.FirstOrDefault(v=>v.Id==q.Village);
        if(q.Routes is {} routes && town!=null)return Deliveries(town,Summary(town),q,routes,seat);
        RecruitPreview? preview=null;
        bool applied=q.Action==RosterAction.Read || town!=null && (q.Action is RosterAction.Recruit or RosterAction.Hire?
            Recruitment(town,q,seat,out preview):Manage(town,q,seat));
        // While a building picks its village, every page names the village it is in now.
        var linked=q.Connect is {} at && land.Lot(at) is {} joining && joining.Front==at &&
            land.VillageOf(joining) is var current && (current.Manager==null || current.ManagedBy(seat))?
            joining.VillageId:(Guid?)null;
        PlayResult Result(RosterPage page)=>new(applied?PlayStatus.Applied:PlayStatus.Blocked,
            Message:applied?null:"That change is unavailable. Check the manager, job and building.",Roster:page with{
                Linked=linked,Linking=linked!=null && q.Connect is {} source && land.Lot(source) is {} site?Workplace.At(site):null});
        if(q.Discover && town!=null && q.Action==RosterAction.Read){
            var found=land.DiscoveredSites(town,seat).ToArray();
            int pageCount=Pages(found.Length),offset=Math.Min(q.BuildingPage,pageCount-1);
            return Result(new(0,1,[],Summary(town),[],offset,pageCount,[],
                Discovered:found.Skip(offset*RosterPage.Size).Take(RosterPage.Size).Select(Workplace.At).ToArray()));
        }
        if(town==null || !land.Villages.Contains(town) || q.Connect!=null){
            var all=land.Villages.Where(v=>linked==null || !v.Detached && v.Id!=linked).OrderBy(t=>System.Numerics.Vector3.DistanceSquared(t.Centre.Centre,player.Feet)).ToArray();
            int pages=Pages(all.Length),page=Math.Min(pages-1,q.Page);
            if(linked!=null && town!=null && Array.IndexOf(all,town) is int n && n>=0)page=n/RosterPage.Size;
            return Result(new(page,pages,all.Skip(page*RosterPage.Size).Take(RosterPage.Size).Select(Summary).ToArray(),null,[],0,1,[]));
        }
        var sites=land.Members(town).ToArray();
        var people=sites.SelectMany(l=>l.Staff.Select(t=>(Post:(VillageLot?)l,Person:t)))
            .Concat(town.Available.Select(t=>(Post:(VillageLot?)null,Person:t)))
            .Where(x=>q.TenantsAt==null || x.Post?.Front==q.TenantsAt)
            .Where(x=>(x.Person.Name+" "+(x.Post==null?"Unassigned":VillagePlan.Roles[x.Person.Job]))
                .Contains(q.Search.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        int count=Pages(people.Length),index=Math.Min(count-1,q.Page);
        if(applied && q.Action==RosterAction.Hire){
            int hired=Array.FindIndex(people,x=>x.Person.Identity==q.Who);
            if(hired>=0)index=hired/RosterPage.Size;
        }
        var rows=people.Skip(index*RosterPage.Size).Take(RosterPage.Size).Select(x=>{
            var (lot,t)=x;
            var home=land.HomeOf(lot,t)?.Front;
            var meet=lot==null?land.BetweenJobs(town,t,player.Feet):null;
            return new StaffEntry(t.Identity,t.Name,t.Job,t.Look,t.Dye,[..t.Armour],t.Isolated,t.Hearts[seat],t.Dates[seat],
                player.Spouse==t.Identity,world.Players.Any(p=>p.Spouse==t.Identity),t.Call is {Evening:null},
                lot!=null?land.WorkerAt(lot,t):meet??home??town.Centre,lot==null?null:Workplace.At(lot),home,
                WorkOrder.Current(lot,t),meet!=null && meet!=home,t.Call?.HomeTask,lot==null?null:land.PetStock(lot,t),
                t.Health,t.SwordDrills,t.SpellDrills);
        }).ToArray();
        var free=sites.Where(l=>town.ManagedBy(seat) && l.Phase==BuildPhase.Open && l.Staff.Count<l.Parcel.Capacity).ToArray();
        int options=Pages(free.Length),start=Math.Min(options-1,q.BuildingPage);
        return Result(new(index,count,[],Summary(town),rows,start,options,
            free.Skip(start*RosterPage.Size).Take(RosterPage.Size).Select(Workplace.At).ToArray(),preview));
    }

    bool Recruitment(Settlement town,RosterQuery q,int seat,out RecruitPreview? preview){
        preview=null;
        var land=world.Land;
        if(!town.ManagedBy(seat) || q.Target is not {} at || land.Lot(at) is not {} lot ||
            lot.Front!=at || lot.VillageId!=town.Id || lot.Phase!=BuildPhase.Open || lot.Staff.Count>=lot.Parcel.Capacity)return false;
        var input=seats[seat].Input!;
        var used=land.KnownCast();
        if(q.Action==RosterAction.Recruit){
            // -2 opens the first free Town portrait. -1 rolls a generated neighbour.
            if(q.Value is <-2 or >=16 || used.Contains(q.Value))return false;
            int look=q.Value==-2?Enumerable.Range(0,16).FirstOrDefault(n=>!used.Contains(n),-1):q.Value;
            var candidate=land.Visitor(lot,VillagePlan.Suggested(lot.Parcel.Design),look);
            input.Applicant=(town.Id,candidate);
            ushort taken=0;
            foreach(int n in used)taken|=(ushort)(1<<n);
            preview=new(candidate.Identity,candidate.Name,candidate.Look,taken);
            return true;
        }
        // Only a preview from this manager's current connection can be hired.
        if(input.Applicant is not {} offer || offer.Town!=town.Id || offer.Person.Identity!=q.Who ||
            (uint)q.Job>=VillagePlan.Roles.Length || offer.Person.Named && used.Contains(offer.Person.Look) ||
            !land.Recruit(lot,offer.Person with{Job=q.Job}))return false;
        input.Applicant=null;
        return true;
    }

    bool Manage(Settlement town,RosterQuery q,int seat){
        var land=world.Land;
        if(q.Action==RosterAction.Claim)return land.Claim(town,seat);
        if(q.Action==RosterAction.Connect)
            return q.Connect is {} front && land.Lot(front) is {} building && building.Front==front && land.Connect(building,town,seat);
        if(q.Action==RosterAction.Disconnect)
            return q.Post is {} anchor && land.Lot(anchor) is {} plot && plot.Front==anchor && plot.VillageId==town.Id && land.Disconnect(plot,seat);
        if(q.Action==RosterAction.Adopt)
            return q.Pet is {Valid:true} quote && q.Post is {} where && land.Lot(where) is {} farm && farm.Front==where &&
                farm.VillageId==town.Id && farm.Staff.FirstOrDefault(t=>t.Identity==q.Who) is {} trainer &&
                land.BuyPet(farm,trainer,world.Players[seat],seat,quote);
        if(!town.ManagedBy(seat))return false;
        switch(q.Action){
            case RosterAction.Release:
                seats[seat].Input!.Applicant=null;
                return land.StopManaging(town,seat);
            case RosterAction.CallAll:return land.CallVillagers(town,seat)>0;
            case RosterAction.ReturnAll:
                foreach(var post in land.Members(town))foreach(var t in post.Staff)
                    if(t.Call!=null)land.EndCall(post,t,seat);
                return true;
        }
        var lot=q.Post is {} at?land.Lot(at):null;
        if(q.Post!=null && (lot==null || lot.Front!=q.Post || lot.VillageId!=town.Id))return false;
        var person=(lot?.Staff??town.Available).FirstOrDefault(t=>t.Identity==q.Who);
        if(person==null || person.Job!=q.Job)return false;
        switch(q.Action){
            case RosterAction.Isolate:
            case RosterAction.Rejoin:return land.SetIsolation(town,person,q.Action==RosterAction.Isolate,seat);
            case RosterAction.Fit:return land.FitArmour(town,person,q.Slot,q.Value,seat);
            case RosterAction.Outfit:return land.FitOutfit(town,person,q.Outfit?.Slots,q.Value,seat);
            case RosterAction.Dye:
                if(q.Value is <0 or >3)return false;
                person.Dye=q.Value;return true;
            case RosterAction.Role:
                if(lot==null || (uint)q.Value>=VillagePlan.Roles.Length)return false;
                lot.Staff[lot.Staff.IndexOf(person)]=person with{Job=q.Value};return true;
            case RosterAction.Production:return lot!=null && WorkOrder.Current(lot,person)?.Setting==q.Value &&
                land.NextProduction(lot,seat,person.Job);
            case RosterAction.Fire:return lot!=null && land.Fire(lot,person,seat);
            case RosterAction.Assign:return lot==null && (uint)q.Value<VillagePlan.Roles.Length &&
                q.Target is {} front && land.Lot(front) is {} target && target.Front==front &&
                target.VillageId==town.Id && land.Assign(target,person,q.Value,seat);
            case RosterAction.Dismiss:return land.Dismiss(town,person,world.Players,seat);
            case RosterAction.Call:return lot!=null && person.Call is not {Evening:null} && land.CallVillagers(town,seat,person)>0;
            case RosterAction.Return:return lot!=null && land.EndCall(lot,person,seat);
            default:return false;
        }
    }
}
