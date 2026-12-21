using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum ShopSource { Empty,Merchant,Chest,Cart,Treatment }

// A quote names a source for each offer. Never spend the explorer's coins
// against a different source if someone empties a shelf during the conversation.
public sealed record CounterStock(ShopSource First,ShopSource Second,ShopSource Special,
    ShopSource Prize,ShopSource Parcel,int Receiving,bool Hungry,bool ChestOpen){
    public ShopSource Line(int slot)=>slot switch{0=>First,1=>Second,2=>Special,_=>ShopSource.Empty};
    public bool CanReceive(int slot)=>(Receiving&(1<<slot))!=0;
    internal bool Valid(TownShop shop){
        bool Goods(ShopSource source)=>source is ShopSource.Empty or ShopSource.Merchant ||
            source==ShopSource.Chest && ChestOpen;
        for(int i=0;i<3;i++){
            var source=Line(i);
            if(shop.Stock[i].Item==Air?source!=ShopSource.Treatment:
                shop.Supply(i)!=CartLine.None?source is not (ShopSource.Empty or ShopSource.Cart):!Goods(source))return false;
        }
        return Goods(Prize) && Goods(Parcel) && Receiving is >=0 and <16;
    }
}

public sealed partial record TownShop
{
    // One finite shelf per resident, including old saves without a shelf.
    // Two furnishings cover the two independent third-order rewards.
    internal Dictionary<Tile,int> Opening(){
        Dictionary<Tile,int> goods=new(){[Prize]=2};
        for(int i=0;i<Stock.Length;i++){
            var lot=Stock[i];
            if(Supply(i)==CartLine.None && lot.Item!=Air)goods[lot.Item]=goods.GetValueOrDefault(lot.Item)+lot.Count;
        }
        return goods;
    }

    internal bool ValidStock(Dictionary<Tile,int>? goods)=>goods!=null && goods.All(p=>
        p.Value is >0 and <=FarmCart.Limit && p.Key!=Air && (p.Key==Prize || p.Key==Parcel.Item ||
        p.Key is Carrot or Potato or Berries || Orders.Any(o=>o.Item==p.Key) || Stock.Any(l=>l.Item==p.Key)));
}

public sealed partial class Valley
{
    public bool SetShopChest(VillageLot lot,int seat,bool enabled){
        if(!Manages(lot,seat) || lot.Phase!=BuildPhase.Open || !lot.HasShop || lot.ShopChest==enabled)return false;
        lot.ShopChest=enabled;return true;
    }

    // Respect the original work orders, booked festival and seated pair.
    int ShopSurplus(VillageLot lot,Tile item,Dictionary<Tile,int> bin){
        int meal=item==Bread && VillageOf(lot).Visit is {Meal:true,Together:<12} visit && Lot(visit.Table)==lot?1:0;
        return Spare(lot,item,bin)-meal;
    }

    ShopSource ShopGoods(VillageLot lot,Tenant worker,Tile item,int count){
        if(worker.Merchandise!.GetValueOrDefault(item)>=count)return ShopSource.Merchant;
        if(!lot.ShopChest || Warded(lot.Store,1,worker.Look+1) || Contents(lot.Store) is not {} bin)return ShopSource.Empty;
        return ShopSurplus(lot,item,bin)>=count?ShopSource.Chest:ShopSource.Empty;
    }

    CounterStock QuoteStock(VillageLot lot,Tenant worker,TownShop shop,TownErrand order,ExplorerState player){
        var cart=VillageOf(lot).Cart;
        ShopSource Source(int i){
            var line=shop.Stock[i];
            if(line.Item==Air)return ShopSource.Treatment;
            if(shop.Supply(i)!=CartLine.None)return cart.Stock(shop.Supply(i))>0?ShopSource.Cart:ShopSource.Empty;
            return ShopGoods(lot,worker,line.Item,line.Count);
        }
        bool Room(Tile item,int count)=>worker.Merchandise!.GetValueOrDefault(item)<=FarmCart.Limit-count;
        int receiving=Room(order.Item,order.Count)?1:0;
        for(int i=0;i<3;i++){
            var crop=CropOffer.Crop(CounterAction.SellCarrot+i);
            if(shop.RestockSlot(crop)>=0 || Room(crop,1))receiving|=2<<i;
        }
        return new(Source(0),Source(1),Source(2),ShopGoods(lot,worker,shop.Prize,1),
            ShopGoods(lot,worker,shop.Parcel.Item,shop.Parcel.Count),receiving,
            ExplorerState.Nourishment(shop.Parcel.Item)==0 || player.Hungry,lot.ShopChest);
    }

    static void ReceiveGoods(Tenant worker,ExplorerState player,Tile item,int count){
        player.Spend(item,count);
        var goods=worker.Merchandise!;
        goods[item]=goods.GetValueOrDefault(item)+count;
    }

    void SellGoods(VillageLot lot,Tenant worker,ExplorerState player,ShopSource source,Tile item,int count){
        if(source==ShopSource.Chest){
            var bin=Contents(lot.Store)!;
            List<PartRun> parts=[];
            FittedStock.Remove(bin,item,count,parts);
            FittedStock.Append(player.Bag,item,parts);
            if((bin[item]-=count)==0)bin.Remove(item);
        }else if(source==ShopSource.Merchant)Debit(worker.Merchandise!,item,count);
        else throw new InvalidOperationException("Missing counter stock");
        Collect(player,WorkerAt(lot,worker).Centre,item,count);
    }

    bool WaitingForParcel(Tenant worker)=>worker.Requests?.Any(b=>b.Done>0 && !b.Ready && b.Collected<MarketDay)==true;

    public Tile CounterParcelAt(VillageLot lot,Tenant worker){
        if(worker.Job!=5 || worker.Requests==null || lot.Phase!=BuildPhase.Open ||
            !lot.Staff.Any(t=>ReferenceEquals(t,worker)) || AwayFromWork(lot,worker)!=null)return Air;
        foreach(var book in worker.Requests)if(book.Ready)return book.Cargo;
        return Air;
    }

    IEnumerable<PackCount> CounterNeeds(VillageLot dest){
        if(!dest.ShopChest || !dest.Receive || dest.Phase!=BuildPhase.Open || Contents(dest.Store) is not {} store)yield break;
        foreach(var worker in dest.Staff){
            if(!WaitingForParcel(worker) || AwayFromWork(dest,worker)!=null || !BenchClear(dest) ||
                WorkWarded(dest,worker.Look+1) || TownShop.For(worker.Look) is not {} shop)continue;
            var (item,count)=shop.Parcel;
            if(worker.Merchandise!.GetValueOrDefault(item)>=count)continue;
            int spare=ShopSurplus(dest,item,store);
            if(spare>=0 && spare<count && CanCredit(store,item,count-spare))yield return new(item,count-spare);
        }
    }

    // This is the last priority on a postal round. The delivery moves real
    // goods into the work chest. Only a later counter shift can wrap them.
    bool SupplyCounter(VillageLot home,Tenant courier,VillageLot[] stops){
        int id=courier.Look+1;
        foreach(var dest in stops){
            if(!dest.ShopChest || !dest.Receive || dest.Phase!=BuildPhase.Open ||
                Warded(dest.Store,1,id) || Contents(dest.Store) is not {} store)continue;
            foreach(var (item,need) in CounterNeeds(dest)){
                foreach(var src in stops){
                    if(src==dest || src.Phase!=BuildPhase.Open || !src.Pickup || Sheltering(src) ||
                        Warded(src.Store,1,id) || Contents(src.Store) is not {} bin || ShopSurplus(src,item,bin)<need ||
                        src.ShopChest && src.Staff.Any(t=>WaitingForParcel(t) && TownShop.For(t.Look)?.Parcel.Item==item) ||
                        !SafeTrip(home.Front,src.Front,id) || !SafeTrip(src.Front,dest.Front,id) ||
                        !SafeTrip(dest.Front,home.Front,id))continue;
                    Debit(bin,item,need);Credit(store,item,need);
                    RecordRun(home,courier,src,dest,item,need);
                    return true;
                }
            }
        }
        return false;
    }

    // The packed items travel in the request book through job changes.
    // A legacy date alone promises a parcel but cannot be collected.
    bool PackCounterParcels(VillageLot lot,Tenant worker){
        if(worker.Requests is not {} books || TownShop.For(worker.Look) is not {} shop)return false;
        var parcel=shop.Parcel;
        bool changed=false;
        for(int i=0;i<books.Length;i++){
            int seat=(int)((MarketDay+i)%books.Length);
            var book=books[seat];
            if(book.Done==0 || book.Ready || book.Collected>=MarketDay)continue;
            var source=ShopGoods(lot,worker,parcel.Item,parcel.Count);
            if(source==ShopSource.Empty)break;
            Debit(source==ShopSource.Merchant?worker.Merchandise!:Contents(lot.Store)!,parcel.Item,parcel.Count);
            books[seat]=book with{Packed=MarketDay,Cargo=parcel.Item,Units=parcel.Count};
            changed=true;
        }
        return changed;
    }
}
