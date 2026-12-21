namespace BlockPlacer.Gameplay;

public sealed record EveningStop(Guid Id,long Day)
{
    public int Left {get;set;}=30;
    internal bool Valid()=>Id!=Guid.Empty && Day>=0 && Left is >0 and <=30;
}
public sealed record EveningMemory(long Day,Guid Friend,bool Watching,bool First,bool Told=false);
public sealed record EveningOffer(Guid Id,long Day,int Seat,Guid Friend,int Look,bool Watching,bool First,bool Recall)
{
    public const int Duration=8000;
    public bool Valid()=>Id!=Guid.Empty && Friend!=Guid.Empty && Day>=0 && Seat is 0 or 1 && Look is >=0 and <Tenant.Generated;
    public string Name=>Valley.TownNames[Look%16];
    public string Action=>Watching?"Count trout":"Trade stories";
    public string Retelling()=>Watching?
        First?$"I was sure it was three different trout. {Name} says the same one jumped three times. What do you think?":
            $"{Name} thinks there were three. I saw the same nick in its tail each time. I should’ve pointed it out to you.":
        First?$"You know that story I told last night? {Name} knew the ending and still let me finish.":
            $"I almost gave the ending away last night. {Name} tells it so much better than I do.";
}

public sealed partial class Valley
{
    // The residents' pause survives a save. The explorer has to be present
    // continuously and cannot earn time from a reload or an offline shift.
    sealed record CompanyVisit(Settlement Town,TableVisit Visit,Tenant Speaker,Tenant Friend,EveningOffer Offer)
    {
        public int Elapsed;
    }
    readonly CompanyVisit?[] company=new CompanyVisit?[2];
    internal void LeaveCompany(int seat)=>company[seat]=null;
    bool EveningTime(int seconds)=>UntilDusk==0 && MarketTime%Wildlife.CycleSeconds+seconds<Wildlife.CycleSeconds;
    bool Welcoming(Tenant t,int seat)=>t.Named && t.Call==null && (t.Practice?.StressAt(MarketDay)??0)<5 &&
        (t.Social?[seat]?.Rapport??0)>=0 && (t.Evenings?[seat]?.Day??-1)<MarketDay;
    bool WelcomePair(Tenant a,Tenant b,int seat)=>a.CanSocialiseWith(b) &&
        Math.Max(a.Hearts[seat],b.Hearts[seat])>=4 && Welcoming(a,seat) && Welcoming(b,seat);
    void OfferCompany(Settlement town,TableVisit v){
        if(!EveningTime(9) || v.Fishing && !v.Watching || v.Arrival==0 || town.Lantern!=null)return;
        var a=Neighbours(town).FirstOrDefault(t=>t.Identity==v.West);
        var b=Neighbours(town).FirstOrDefault(t=>t.Identity==v.East);
        if(a!=null && b!=null && (WelcomePair(a,b,0) || WelcomePair(a,b,1)))v.Company=new(Guid.NewGuid(),MarketDay);
    }
    bool BesidePair(ExplorerState p,TableVisit v)=>BesideOuting(p,v.Left[^1]) && BesideOuting(p,v.Right[^1]);
    bool Booked(ExplorerState[] players,TableVisit v)=>players.Any(p=>Plans(p) is {} plan && plan.Day==MarketDay && v.Includes(plan.Who));
    public EveningOffer? CompanyAt(VillageLot? lot,Tenant speaker,ExplorerState[] players,int seat){
        if(!CanTalk(lot,speaker,seat))return null;
        var town=lot==null?Villages.FirstOrDefault(v=>v.Available.Contains(speaker)):VillageOf(lot);
        if(town==null)return null;
        var p=players[seat];
        if(town.Visit is {Company:{} stop} v && v.Includes(speaker.Identity) && stop.Day==MarketDay &&
            stop.Left>8 && EveningTime(9) && town.Lantern==null && company[seat]==null &&
            !company.Any(c=>ReferenceEquals(c?.Visit,v)) && !Booked(players,v) && Plans(p)?.Day!=MarketDay &&
            (speaker.Hearts[seat]>0 || speaker.Social?[seat]!=null) && BesidePair(p,v) && Ready(town,v,out _) &&
            Neighbours(town).FirstOrDefault(t=>v.Includes(t.Identity) && t!=speaker) is {} other && WelcomePair(speaker,other,seat))
            return new(stop.Id,MarketDay,seat,other.Identity,other.Look,v.Watching,v.West==speaker.Identity,false);
        if(speaker.Evenings?[seat] is {Told:false} memory && memory.Day==MarketDay-1 &&
            Neighbours(town).FirstOrDefault(t=>t.Identity==memory.Friend) is {Named:true} friend && speaker.CanSocialiseWith(friend))
            return new(speaker.Identity,MarketDay,seat,friend.Identity,friend.Look,memory.Watching,memory.First,true);
        return null;
    }
    public bool JoinCompany(VillageLot? lot,Tenant speaker,ExplorerState[] players,int seat,EveningOffer offer){
        if(offer==null || CompanyAt(lot,speaker,players,seat)!=offer)return false;
        if(offer.Recall){
            speaker.Evenings![seat]=speaker.Evenings[seat]! with{Told=true};
            return true;
        }
        var town=Villages.First(v=>v.Visit?.Company?.Id==offer.Id && v.Visit.Includes(speaker.Identity));
        var friend=Neighbours(town).First(t=>t.Identity==offer.Friend);
        company[seat]=new(town,town.Visit!,speaker,friend,offer);
        return true;
    }
    bool AdvanceCompany(int ms,ExplorerState[] players,ExplorerState? active){
        bool changed=false;
        for(int seat=0;seat<company.Length;seat++){
            if(company[seat] is not {} c)continue;
            var (town,v,a,b,offer)=c;
            var p=players[seat];
            if(active!=null && p!=active || !ReferenceEquals(town.Visit,v) || v.Company?.Id!=offer.Id ||
                MarketDay!=offer.Day || !EveningTime(0) || town.Lantern!=null || !BesidePair(p,v) ||
                !WelcomePair(a,b,seat) || Booked(players,v) || Plans(p)?.Day==MarketDay){
                LeaveCompany(seat);continue;
            }
            c.Elapsed+=Math.Min(ms,1000);
            if(c.Elapsed<EveningOffer.Duration)continue;
            LeaveCompany(seat);
            if(!Ready(town,v,out _) || Lot(town.Centre) is not {} centre || Sheltering(centre))continue;
            void Remember(Tenant person,Tenant other){
                (person.Evenings??=new EveningMemory?[2])[seat]=new(MarketDay,other.Identity,v.Watching,person.Identity==v.West);
                person.GainHeart(seat);
            }
            Remember(a,b);Remember(b,a);
            v.Company=null;
            changed=true;
        }
        return changed;
    }
}
