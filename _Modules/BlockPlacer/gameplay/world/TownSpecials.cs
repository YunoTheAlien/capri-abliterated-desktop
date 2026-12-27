using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// DiveTown.WorkOffer and AcceptWork use the town's cast order. Match by
// name here. The travelling companion is explorer two, never a human guest.
public enum SpecialKind { Lunch,Care }
public sealed record TownSpecial(Guid Who,Guid Village,Cell Workplace,int Seat,int Job,long Day,SpecialKind Kind,
    int Coins,int Meals,bool Full,int Wounds)
{
    public const int Price=2;
    public bool Ready=>Coins>=Price && (Kind==SpecialKind.Lunch?Meals>0 && !Full:Wounds>0);
    internal bool Valid(int look)=>Village!=Guid.Empty && Valley.Inside(Workplace) && Seat is 0 or 1 && Day>=0 &&
        Coins is >=0 and <=FestivalBoard.MaxCoins && look is >=0 and <Tenant.Generated &&
        Kind switch{
            SpecialKind.Lunch=>Valley.TownNames[look%16]=="Fiona" && Job is 2 or 5 &&
                Meals is >=0 and <=FarmCart.Limit && Wounds==0,
            SpecialKind.Care=>Valley.TownNames[look%16]=="Chesa" && Job is 0 or 5 &&
                Seat==0 && Meals==0 && !Full && Wounds is >=-1 and <19,
            _=>false
        };
}

public sealed partial class Valley
{
    bool ServingAt(VillageLot lot,Tenant person,ExplorerState player,int seat){
        if(player.Creative || !CanTalk(lot,person,seat) || AwayFromWork(lot,person)!=null ||
           !BenchClear(lot) || WorkWarded(lot,person.Look+1))return false;
        var at=WorkerAt(lot,person);
        return !Warded(at,2,person.Look+1) && BesideOuting(player,at);
    }

    public TownSpecial? SpecialAt(VillageLot lot,Tenant person,ExplorerState player,int seat,ExplorerState? companion){
        if(!person.Named)return null;
        string name=TownNames[person.Look%16];
        bool lunch=name=="Fiona" && person.Job is 2 or 5;
        bool care=name=="Chesa" && seat==0 && companion!=null && companion!=player &&
            (person.Job==5 || person.Job==0 && VillagePlan.Names[lot.Parcel.Design] is "Clinic" or "Infirmary");
        if(!(lunch || care) || !ServingAt(lot,person,player,seat))return null;
        var town=VillageOf(lot);
        if(lunch)return new(person.Identity,town.Id,lot.Front,seat,person.Job,MarketDay,SpecialKind.Lunch,
            player.FestivalCoins,town.Cart.Meal,player.Bag.GetValueOrDefault(Bread)>=FarmCart.Limit,0);
        int wounds=companion!.Joined && BesideOuting(companion,WorkerAt(lot,person))?companion.Survival.Wounds:-1;
        return new(person.Identity,town.Id,lot.Front,seat,person.Job,MarketDay,SpecialKind.Care,player.FestivalCoins,0,false,wounds);
    }

    public bool TakeSpecial(VillageLot lot,Tenant person,ExplorerState[] players,int seat,bool guest,TownSpecial order){
        if((uint)seat>=players.Length)return false;
        var player=players[seat];
        var companion=seat==0 && !guest && players.Length>1?players[1]:null;
        if(SpecialAt(lot,person,player,seat,companion) is not {} current || current!=order || !current.Ready)return false;
        player.FestivalCoins-=TownSpecial.Price;
        Sale(lot,TownSpecial.Price);
        if(current.Kind==SpecialKind.Lunch){
            var town=VillageOf(lot);
            town.Cart=town.Cart.Change(CartLine.Meal,-1);
            Collect(player,WorkerAt(lot,person).Centre,Bread);
        }else{
            var health=companion!.Survival;
            health.Wounds=Math.Max(0,health.Wounds-4);
            if(health.Wounds==0)health.RecoveryMs=0;
        }
        return true;
    }
}
