using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// DiveTown uses 50 steps of 8 frames at 32ms. Keep the same 12.8 seconds
// on the saved expedition clock, including across dusk and reconnects.
public sealed record GardenPot(long Started,int Cups)
{
    internal const int SteepTicks=128;
    internal bool Valid(long now)=>Started>=0 && Started<=now && Cups is >=0 and <=3;
    internal int Wait(long now)=>(int)(Math.Max(0,Started+SteepTicks-now)+9)/10;
}

public sealed record BrewOffer(Guid Who,Guid Village,int Seat,int Job,long Day,GardenPot? Pot,
    int Seconds,bool HasFruit,int Wounds)
{
    public bool Empty=>Pot is not {Cups:>0};
    public bool CanServe=>Empty?HasFruit:Seconds==0 && Wounds>0;
    internal bool Valid()=>Village!=Guid.Empty && Seat is 0 or 1 && Job is 2 or 5 && Day>=0 &&
        Wounds is >=0 and <19 && (Pot==null || Pot.Valid(long.MaxValue/2)) &&
        (Empty?Seconds==0:Seconds is >=0 and <=13);
}

public sealed partial class Valley
{
    internal static bool Bartender(int look,int job)=>job is 2 or 5 && look is >=0 and <Tenant.Generated &&
        TownNames[look%16]=="Kira";

    // One village pot. Keep the empty pot's timestamp so finishing a
    // batch doesn't trigger another automatic order on the same day.
    bool MorningBrew(VillageLot lot,Tenant worker){
        if(!Bartender(worker.Look,worker.Job))return false;
        var town=VillageOf(lot);
        if(town.Cart.Herb<2 || town.Pot is {Cups:>0} || town.Pot is {} last &&
            MarketTimeAt(last.Started)/Wildlife.CycleSeconds==MarketDay)return false;
        town.Cart=town.Cart.Change(CartLine.Herb,-1);
        town.Pot=new(Animals.ActiveTicks,3);
        return true;
    }

    public BrewOffer? BrewAt(VillageLot lot,Tenant person,ExplorerState player,int seat){
        if(!Bartender(person.Look,person.Job) || !ServingAt(lot,person,player,seat))return null;
        var town=VillageOf(lot);
        return new(person.Identity,town.Id,seat,person.Job,MarketDay,town.Pot,
            town.Pot is {Cups:>0} pot?pot.Wait(Animals.ActiveTicks):0,
            player.Bag.GetValueOrDefault(Berries)>0,player.Survival.Wounds);
    }

    public bool ServeBrew(VillageLot lot,Tenant person,ExplorerState[] players,int seat,BrewOffer order){
        if((uint)seat>=players.Length || BrewAt(lot,person,players[seat],seat) is not {} offer ||
            offer!=order || !offer.CanServe)return false;
        var town=VillageOf(lot);
        var player=players[seat];
        if(offer.Empty){
            player.Spend(Berries);
            town.Pot=new(Animals.ActiveTicks,3);
        }else{
            PourTea(town);
            player.Survival.Wounds=Math.Max(0,offer.Wounds-3);
            if(player.Survival.Wounds==0)player.Survival.RecoveryMs=0;
        }
        return true;
    }
}
