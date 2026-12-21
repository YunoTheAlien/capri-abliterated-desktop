using System.Numerics;
using System.Text.Json.Serialization;

namespace BlockPlacer.Gameplay;

// The village keeps the stall goods between bookings, even if the lanterns
// are cancelled. Each product has room for exactly one complete bundle.
public sealed class FestivalStock
{
    [JsonInclude] internal Dictionary<Tile,int> Goods {get;init;}=[];
    [JsonInclude] public int Till {get;internal set;}=2*FestivalBoard.Reward;
    internal bool Valid()=>Till>=0 && Goods!=null && Goods.All(p=>FestivalBoard.BundleSize(p.Key,p.Value));

    internal int Ready(LanternNight night){
        int ready=0;
        for(int i=0;i<FestivalBoard.Basket;i++){
            var lot=FestivalBoard.LotFor(night.Day,i);
            if(Goods.GetValueOrDefault(lot.Item)==lot.Count)ready|=1<<i;
        }
        return ready&~night.Sold;
    }
}

public sealed partial class Valley
{
    public bool SupplyStall(VillageLot market,int seat,ExplorerState player,Guid booking,int slot){
        if(!Manages(market,seat) || EventAt(market) is not {} night || night.Id!=booking ||
            !VenueClear(market) || Vector3.DistanceSquared(player.Eye(),market.Sign.Centre)>36 ||
            player.Creative || slot is <0 or >=FestivalBoard.Basket || (night.Sold&(1<<slot))!=0)return false;
        var lot=FestivalBoard.LotFor(night.Day,slot);
        var goods=VillageOf(market).Festival.Goods;
        if(player.Bag.GetValueOrDefault(lot.Item)<lot.Count || !goods.TryAdd(lot.Item,lot.Count))return false;
        player.Spend(lot.Item,lot.Count);
        return true;
    }

    public bool RequestStalls(VillageLot market,int seat,Guid booking,bool enabled){
        if(!Manages(market,seat) || EventAt(market) is not {} night || night.Id!=booking ||
            night.SendForStock==enabled || enabled && (!market.Receive || !VenueClear(market)))return false;
        night.SendForStock=enabled;
        return true;
    }

    IEnumerable<FestivalLot> FestivalNeeds(VillageLot market){
        if(!market.Receive || EventAt(market) is not {SendForStock:true} night ||
            !VenueClear(market) || !market.Staff.Exists(t=>AtStall(market,t)))yield break;
        int taken=night.Sold|VillageOf(market).Festival.Ready(night);
        for(int i=0;i<FestivalBoard.Basket;i++)
            if((taken&(1<<i))==0)yield return FestivalBoard.LotFor(night.Day,i);
    }

    bool SupplyFestival(VillageLot home,Tenant worker,VillageLot[] stops){
        foreach(var market in stops)foreach(var lot in FestivalNeeds(market)){
            foreach(var source in stops){
                if(source==market || !source.Pickup || source.Phase!=BuildPhase.Open || Sheltering(source) ||
                    Contents(source.Store) is not {} bin || ShopSurplus(source,lot.Item,bin)<lot.Count ||
                    source.ShopChest && source.Staff.Exists(t=>WaitingForParcel(t) && TownShop.For(t.Look)?.Parcel.Item==lot.Item) ||
                    !TradeRoute(home,source,market,worker.Look+1))continue;
                VillageOf(market).Festival.Goods.Add(lot.Item,lot.Count);
                Debit(bin,lot.Item,lot.Count);
                RecordRun(home,worker,source,market,lot.Item,lot.Count);
                return true;
            }
        }
        return false;
    }
}
