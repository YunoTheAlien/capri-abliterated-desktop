using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Stable slots for the seven unbooked activities from DiveFestival.Outings.
// Tea, fishing and cave echoes keep their existing invitations and memories.
public enum TownActivity { Birds,Kite,Cups,Lantern,Fireworks,Blend,Lunch }
public enum ActivitySource { None,Pack,Storage,Pot,Missing,Full }
public sealed record ActivityOffer(Guid Who,int Seat,long Day,TownActivity Kind,Cell Venue,
    ActivitySource Source=ActivitySource.None,GardenPot? Tea=null){
    public Tile Need=>Kind switch{
        TownActivity.Birds or TownActivity.Lantern=>BarkPaper,TownActivity.Kite=>RiverKite,
        TownActivity.Cups=>CupGame,TownActivity.Lunch=>Bread,_=>Air};
    public Tile Product=>Kind switch{TownActivity.Birds=>PaperBird,TownActivity.Lantern=>LanternShade,_=>Air};
    public bool Ready=>Source is not (ActivitySource.Missing or ActivitySource.Full);
    internal bool Valid()=>Enum.IsDefined(Kind) && Enum.IsDefined(Source) && Who!=Guid.Empty &&
        Seat is 0 or 1 && Day>=0 && Valley.Inside(Venue) &&
        (Tea==null || Kind==TownActivity.Blend && Tea.Valid(long.MaxValue/2)) &&
        (Kind switch{
            TownActivity.Blend=>Source==ActivitySource.Missing || Source==ActivitySource.Pot && Tea is {Cups:>0},
            TownActivity.Fireworks=>Source==ActivitySource.None,
            TownActivity.Lunch=>Source==ActivitySource.Storage,
            _=>Source is ActivitySource.Pack or ActivitySource.Storage or ActivitySource.Missing ||
                Source==ActivitySource.Full && Product!=Air});
}

public sealed partial class Valley
{
    public ActivityOffer? OfferActivity(VillageLot? lot,Tenant person,ExplorerState[] players,int seat){
        if(!CanTalk(lot,person,seat) || seat>=players.Length || person.ChatDay[seat]!=MarketDay ||
            person.Call is {} call && (call.Trip!=null || call.Elapsed<call.Travel) ||
            lot!=null && (DeliveryFor(lot,person)!=null || TrainingGuard(lot,person)))return null;
        for(int i=0;i<Tenant.MomentCount;i++)
            if(person.Moment(seat,(TownActivity)i)?.Day==MarketDay)return null;
        var venue=SocialVenue(lot,person);
        if(venue==null || venue.Phase!=BuildPhase.Open || Sheltering(venue))return null;
        if((lot==null?BetweenJobs(VillageOf(venue),person):WorkerAt(lot,person)) is not {} spot)return null;
        if(Warded(spot,2,person.Look+1) || !BesideOuting(players[seat],spot))return null;
        var town=VillageOf(venue);
        var visit=Visiting(venue,person);
        // Quote the source as well as the object. If a guest moves the last
        // sheet, an old reply cannot silently spend a different stack.
        ActivityOffer Offer(TownActivity kind){
            var offer=new ActivityOffer(person.Identity,seat,MarketDay,kind,venue.Front);
            if(kind==TownActivity.Blend)return offer with{Tea=town.Pot,
                Source=ReadyTea(town)?ActivitySource.Pot:ActivitySource.Missing};
            if(kind==TownActivity.Lunch)return offer with{Source=ActivitySource.Storage};
            if(offer.Need==Air)return offer;
            var player=players[seat];
            if(offer.Product!=Air && player.Bag.GetValueOrDefault(offer.Product)>=100000000)
                return offer with{Source=ActivitySource.Full};
            if(player.Bag.GetValueOrDefault(offer.Need)>0)return offer with{Source=ActivitySource.Pack};
            if(!Warded(venue.Store) && Contents(venue.Store)?.GetValueOrDefault(offer.Need)>0 &&
                (offer.Product==Air || NearStorage(player.Eye(),venue.Store)))return offer with{Source=ActivitySource.Storage};
            return offer with{Source=ActivitySource.Missing};
        }
        if(visit!=null){
            if(visit.Together is <0 or >=12 || !Ready(town,visit,out var host) || host==null)return null;
            venue=host;
            if(visit.Lantern)return Offer(TownActivity.Lantern);
        }
        bool table=(lot!=null || visit!=null) && person.Call==null && TableAt(venue) is {} dining && TableOpen(dining);
        if(table && (visit!=null || person.Job==2)){
            // The two seated residents have first claim on their own loaf.
            int reserved=town.Visit is {Meal:true,Together:<12} meal && Lot(meal.Table)==venue?1:0;
            if(players[seat].Hungry && venue.ShareBread && !Warded(venue.Store) && Contents(venue.Store)?.GetValueOrDefault(Bread)>reserved &&
                players[seat].Bag.GetValueOrDefault(Bread)<100000000)return Offer(TownActivity.Lunch);
            return Offer(TownActivity.Cups);
        }
        if(visit!=null)return null;
        if(person.Call==null && lot!=null){
            if(EventAt(venue)!=null && UntilDusk==0)return Offer(TownActivity.Lantern);
            if(person.Job is 2 or 5)return Offer(TownActivity.Blend);
        }
        var open=!Storm && !Sheltered(spot+new Cell(0,1,0));
        if(open && UntilDusk==0 && MarketDay%2==1)return Offer(TownActivity.Fireworks);
        // Town rotates outdoor activities in three windows each day. Never
        // offer the indoor cup game without a physical table.
        long window=MarketTime%Wildlife.CycleSeconds*3/Wildlife.CycleSeconds;
        return Offer(open && (MarketDay+window)%3==1?TownActivity.Kite:TownActivity.Birds);
    }

    bool ReadyTea(Settlement town)=>town.Pot is {Cups:>0} pot && pot.Wait(Animals.ActiveTicks)==0;
    static void PourTea(Settlement town){
        var pot=town.Pot!;
        town.Pot=pot with{Cups=pot.Cups-1};
    }

    public bool JoinActivity(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,ActivityOffer offer,int reply){
        if(reply is <0 or >1 || OfferActivity(lot,person,players,seat) is not {} current || current!=offer ||
            !current.Ready || Lot(current.Venue) is not {} venue)return false;
        var player=players[seat];
        if(offer.Product!=Air){
            if(offer.Source==ActivitySource.Pack)player.Spend(offer.Need);
            else Debit(Contents(venue.Store)!,offer.Need,1);
            player.Give(offer.Product);
            Practise(person,ResidentSkill.Crafting);
        }else if(offer.Kind==TownActivity.Blend){
            PourTea(VillageOf(venue));
        }else if(offer.Kind==TownActivity.Lunch && reply==0){
            if(Contents(venue.Store) is not {} stock)return false;
            Debit(stock,Bread,1);
            Collect(player,venue.Store.Centre,Bread);
        }
        person.Remember(seat,offer,reply);
        return true;
    }
}
