using System.Numerics;

namespace BlockPlacer.Gameplay;

public enum ConversationAction { Greet,Reply,Gift,Supply,Activity,Invite,Cancel,Meet,Finish,Welcome,TakeHome,SelectHome,HelpHome,Demonstrate,Propose,Separate,Commission,Neighbours,Lantern,Stall,Counter,Daily,Brew,Special,SmallTalk,AfterWork,Joinery,Adopt }
public sealed record TownChoice(Guid Who,ConversationAction Action,TownReply Reply=TownReply.None,
    Tile Supply=Tile.Air,int Count=0,ActivityOffer? Offer=null,int Option=0,OutingKind Kind=OutingKind.Tea,
    TownOuting? Plan=null,Cell? Address=null,ServiceOffer? Service=null,LanternTalk? Lantern=null,FestivalOrder? Trade=null,
    ConstructionBill? Bill=null,CounterChoice? Purchase=null,DailyQuestion? Question=null,BrewOffer? Cup=null,
    TownSpecial? Order=null,SocialRequest? Social=null,GardenPot? Tea=null,EveningOffer? Evening=null,PetOffer? Pet=null);
public sealed record ResidentPose(Guid Id,int Look,int Job,int Dye,int[] Armour,float X,float Y,float Z,double Angle,ResidentMotion? Motion=null){
    internal static ResidentPose From(Neighbourhood.Candidate peer){
        var t=peer.Person;var p=peer.Centre;
        return new(t.Identity,t.Look,t.Job,t.Dye,[..t.Armour],p.X,p.Y,p.Z,peer.Angle);
    }
    public Tenant Model()=>new("",Job,Look){Identity=Id,Dye=Dye,Armour=Armour};
}
public sealed record ShiftReport(string Task,Tile Item,bool Receive,Tile Needed,int Count,string Place,
    string Town,string? Parcel,int ParcelCount,int Range,OutingKind? Trip,bool Returning,ServiceOffer? Service=null,
    string? Friend=null,FestivalBoard? Stalls=null,CounterOffer? Counter=null,BrewOffer? Tea=null,TownSpecial? Special=null,
    ShelfNews? Joinery=null,PetOffer[]? Pets=null);
public sealed record TownVisit(Guid Id,string Name,int Job,int Look,bool Isolated,int Hearts,int Dates,int Wait,
    TownReply Last,bool Married,bool Date,bool Gifted,bool CanGive,long Day,bool Festival,ActivityOffer? Offer,
    ShiftReport? Work,TownOuting? Plan,string? Companion,bool Walking,bool Ready,string? Reason,int[] Memories,HomeReport? Home,bool CanPractise,
    TownFriend[]? Friends=null,LanternTalk? Lantern=null,DailyAnswer? Chat=null,DailyQuestion? Topic=null,
    LaneGreeting Greeting=LaneGreeting.Everyday,SocialBreak? Break=null,SocialView? Social=null,string? Spoken=null,
    Tile Received=Tile.Air,bool CanCast=false,GardenPot? Tea=null,EveningOffer? Evening=null){
    // Construct a view for the Town panel containing only this seat's relationship.
    public Tenant Portrait(){
        var t=new Tenant(Name,Job,Look){Identity=Id,Isolated=Isolated};
        t.Hearts[0]=Hearts;t.Dates[0]=Dates;t.NextVisit[0]=Wait;t.GiftDay[0]=Gifted?Day:-1;
        return t;
    }
}

public sealed partial class Valley
{
    internal bool BesideSpeaker(ExplorerState player,Neighbourhood.Candidate person){
        var offset=person.Centre+Vector3.UnitY*.45f-player.Eye();
        float length=offset.Length();
        if(length>4 || length<.001f)return false;
        player.Trace(this,offset/length,out var range);
        return length<range;
    }
    public static bool CanDate(Tenant person,ExplorerState[] players,int seat)=>person.Hearts[seat]>=2 &&
        (players[seat].Spouse==person.Identity || players[seat].Spouse==null && !players.Any(p=>p.Spouse==person.Identity));

    public ShiftReport Report(VillageLot lot,Tenant person,ExplorerState player,int seat=0,ExplorerState? companion=null){
        var (task,item)=TenantTask(lot,person);
        var (need,n)=WorkOffer(lot,person,player);
        string? parcel=null;int quantity=0;
        if(task is "Going to pickup" or "Delivery route" or "Returning" && DeliveryFor(lot,person) is {Count:>0} run){
            string Place(Cell stop)=>Lot(stop) is {} site && site.Front==stop?
                site.Phase==BuildPhase.Open?VillagePlan.Names[site.Parcel.Design].ToLowerInvariant():"building site":"drop point";
            parcel=Place(task=="Going to pickup"?run.From:run.To);
            item=run.Item;quantity=run.Count;
        }
        var walk=person.Call?.Trip;
        var place=Visiting(lot,person) is {} visit && Lot(visit.Table) is {} venue?venue:lot;
        if(person.Call is {Evening:{Returning:false}} call && call.Elapsed==call.Travel && Lot(call.To) is {} house)place=house;
        return new(task,item,lot.Receive,need,n,VillagePlan.Names[place.Parcel.Design],VillageOf(lot).Name,
            parcel,quantity,person.GuardRange,walk?.Kind,walk?.Returning??false,ServiceAt(lot,person,player),
            BreakPartner(lot,person),StallsAt(lot,person,player,seat),CounterAt(lot,person,player,seat),
            BrewAt(lot,person,player,seat),SpecialAt(lot,person,player,seat,companion),MarketShelf(lot,person),PetStock(lot,person));
    }
}

public sealed partial class StockRoom
{
    readonly Neighbourhood neighbourhood=new(world.Land);

    Neighbourhood.Candidate? Speaker(IReadOnlyList<Neighbourhood.Candidate> nearby,int seat,float range){
        var p=world.Players[seat];
        float limit=Math.Min(4,range);
        Neighbourhood.Candidate? result=null;
        foreach(var peer in nearby){
            if(!peer.Person.Named ||
                !Neighbourhood.Available(world.Land,peer.Person,peer.Centre,peer.Home,peer.Town,seat))continue;
            if(Neighbourhood.Aimed(p.Eye(),p.Direction(),peer.Centre,ref limit))result=peer;
        }
        return result;
    }

    PlayResult Converse(int seat,Controls input,TownChoice? choice){
        var blocked=new PlayResult(PlayStatus.Blocked);
        if(choice==null || !Enum.IsDefined(choice.Action))return new(PlayStatus.Invalid);
        var players=world.Players;var p=players[seat];var land=world.Land;
        var nearby=neighbourhood.Scan(p);
        var peer=nearby.FirstOrDefault(c=>c.Person.Identity==choice.Who);
        var t=peer.Person;var lot=peer.Home;
        if(t==null || !t.Named ||
            !Neighbourhood.Available(land,t,peer.Centre,lot,peer.Town,seat))return blocked;
        bool arrival=ReferenceEquals(peer.Town?.Arrival,t);
        if(arrival && choice.Action is not (ConversationAction.Greet or ConversationAction.Welcome))return blocked;
        if(choice.Action==ConversationAction.Greet){
            p.Trace(land,out float reach);
            if(Speaker(nearby,seat,reach)?.Person!=t)return blocked;
            input.Release();land.BeginTalk(seat,peer,p);
        }else if(!land.TalkingTo(seat,peer) || !land.BesideSpeaker(p,peer))return blocked;
        string? reason=null;
        string? spoken=null;
        Tile received=Tile.Air;
        bool guest=seats[1].Input!=null;
        var plan=land.Plans(p);
        switch(choice.Action){
            case ConversationAction.Greet:
            case ConversationAction.Neighbours:break;
            case ConversationAction.Adopt:
                if(lot==null || choice.Pet==null || !land.BuyPet(lot,t,p,seat,choice.Pet))return blocked;
                break;
            case ConversationAction.Joinery:
                if(lot==null || land.MarketShelf(lot,t)==null)return blocked;
                break;
            case ConversationAction.AfterWork:
                if(choice.Evening is not {} offer || !land.JoinCompany(lot,t,players,seat,offer))return blocked;
                if(offer.Recall)spoken=offer.Retelling();
                else land.EndTalk(seat);
                break;
            case ConversationAction.SmallTalk:
                if(choice.Social==null || (spoken=land.RespondSocial(lot,t,seat,choice.Social,p))==null)return blocked;
                break;
            case ConversationAction.Special:
                if(lot==null || land.SpecialAt(lot,t,p,seat,guest?null:players[1])==null)return blocked;
                if(choice.Order is {} order && !land.TakeSpecial(lot,t,players,seat,guest,order))return blocked;
                break;
            case ConversationAction.Brew:
                if(lot==null || land.BrewAt(lot,t,p,seat)==null)return blocked;
                if(choice.Cup is {} cup && !land.ServeBrew(lot,t,players,seat,cup))return blocked;
                break;
            case ConversationAction.Counter:
                if(lot==null || choice.Purchase==null || !land.AtCounter(lot,t,players,seat,choice.Purchase))return blocked;
                break;
            case ConversationAction.Stall:
                if(lot==null || choice.Trade==null || !land.FestivalTrade(lot,t,players,seat,choice.Trade))return blocked;
                break;
            case ConversationAction.Lantern:
                if(choice.Lantern is {} quote && !land.AnswerLantern(lot,t,players,seat,quote,choice.Option))return blocked;
                break;
            case ConversationAction.Propose:
                if(!land.Marry(lot,t,players,seat))return blocked;
                break;
            case ConversationAction.Separate:
                if(p.Spouse!=t.Identity)return blocked;
                p.Separate();
                break;
            case ConversationAction.Welcome:
                if(!arrival || !land.TakeHouse(peer.Town!,players,seat,t))return blocked;
                land.EndTalk(seat);return new(PlayStatus.Applied);
            case ConversationAction.TakeHome:
            case ConversationAction.SelectHome:
                if(choice.Action==ConversationAction.TakeHome?!land.TakeResidentPlan(lot,t,players,seat):
                    !land.SelectResidentPlan(lot,t,p,seat))return blocked;
                land.EndTalk(seat);return new(PlayStatus.Applied);
            case ConversationAction.HelpHome:
                if(land.HomeOf(lot,t) is not {} home || home.Front!=choice.Address ||
                    !land.HelpHome(lot,t,home,players,seat,choice.Supply,choice.Count,choice.Bill))return blocked;
                break;
            case ConversationAction.Daily:
                if(choice.Question==null || !land.AnswerDaily(lot,t,seat,choice.Question,choice.Option))return blocked;
                break;
            case ConversationAction.Reply:
                if(!land.AnswerVisit(lot,t,players,seat,choice.Reply,out received))return blocked;
                break;
            case ConversationAction.Gift:
                if(!land.GiveFavourite(lot,t,players,seat))return blocked;
                break;
            case ConversationAction.Commission:
                if(lot==null || choice.Service==null || !land.RequestService(lot,t,players,seat,choice.Service))return blocked;
                break;
            case ConversationAction.Supply:
                if(lot==null || !land.HelpResident(lot,t,players,seat,choice.Supply,choice.Count))return blocked;
                break;
            case ConversationAction.Activity:
                if(choice.Offer==null || !land.JoinActivity(lot,t,players,seat,choice.Offer,choice.Option))return blocked;
                break;
            case ConversationAction.Invite:
                if(!land.Invite(lot,t,players,seat,choice.Kind))return blocked;
                break;
            case ConversationAction.Cancel:
            case ConversationAction.Finish:
                if(plan==null || choice.Plan!=plan || !land.ResolveOuting(lot,t,players,seat,
                    choice.Action==ConversationAction.Finish,choice.Option,choice.Tea))return blocked;
                break;
            case ConversationAction.Demonstrate:
                if(plan==null || choice.Plan!=plan || choice.Option is not (0 or 1) ||
                    land.PracticeFacing(lot,t,players,seat) is not {} direction)return blocked;
                input.Demo=new(t.Identity,direction,choice.Option==1?DrillOrder.Magic:DrillOrder.Sword,clock);
                land.EndTalk(seat);return new(PlayStatus.Applied);
            case ConversationAction.Meet:
                if(plan==null || choice.Plan!=plan || plan.Who!=t.Identity)return blocked;
                reason=land.StartOuting(lot,t,players,seat);
                break;
        }
        plan=land.Plans(p);
        var trip=t.Call?.Trip is {Returning:false} walk && walk.Seat==seat?walk:null;
        bool given=t.GiftDay[seat]>=land.MarketDay;
        var memories=Enum.GetValues<OutingKind>().Select(kind=>t.Memory(seat,kind)?.Reply??-1)
            .Concat(Enum.GetValues<TownActivity>().Select(kind=>t.Moment(seat,kind)?.Reply??-1)).ToArray();
        return new(PlayStatus.Applied,Visit:new(t.Identity,t.Name,t.Job,t.Look,t.Isolated,t.Hearts[seat],t.Dates[seat],
            t.NextVisit[seat],t.Replies[seat],p.Spouse==t.Identity,Valley.CanDate(t,players,seat),given,
            !given && p.Bag.GetValueOrDefault(Valley.Favourite(t))>0,land.MarketDay,
            land.Villages.Any(v=>v.Visit is {Lantern:true} visit && visit.Includes(t.Identity)),
            land.OfferActivity(lot,t,players,seat),lot==null?null:land.Report(lot,t,p,seat,guest?null:players[1]),plan,
            plan==null?null:land.ResidentsAndFormer().FirstOrDefault(w=>w.Identity==plan.Who)?.Name,
            trip!=null,trip?.Ready??false,reason,memories,land.DescribeHome(lot,t,players,seat,peer.Town),
            trip?.Kind==OutingKind.Glowpool && land.PracticeFacing(lot,t,players,seat)!=null,
            choice.Action==ConversationAction.Neighbours?land.FriendsOf(lot,t):null,
            choice.Action==ConversationAction.Lantern?land.LanternQuestion(lot,t,players,seat):null,
            t.DailyChats?[seat],DailyQuestion.Next(t.Look,seat,land.MarketDay,t.DailyChats?[seat]),land.GreetingAt(lot,t,p),
            lot==null?land.FreeTime(t):null,arrival?null:land.SocialStatus(lot,t,seat,p),spoken,received,
            trip!=null && land.CanCastTogether(t,p),trip is {Ready:true}?land.OutingTea(lot,t):null,
            arrival?null:land.CompanyAt(lot,t,players,seat)));
    }
}
