using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// DiveTown.Request, Stockrooms, Prizes and Parcels use a different cast order.
// Associate each counter with its owner even after a job or address change.
public sealed record TownErrand(Tile Item,int Count,int Pay,string Line);
public sealed partial record TownShop(TownErrand[] Orders,Tile Prize,PackCount Parcel,FestivalLot[] Stock)
{
    static readonly TownShop Lucy=new([
        new(Carrot,2,9,"Two carrots for the lunch baskets."),
        new(Stick,4,6,"My price signs need new stakes."),
        new(Apple,3,14,"Can you fill my last apple crate?")],
        Chest,new(Apple,1),[new(Seeds,4,2),new(Stone,3,4),new(RawIron,2,3)]);
    static readonly TownShop Vas=new([
        new(Berries,2,10,"I'm testing a fresh berry tea."),
        new(Bread,3,8,"The courier crew is staying for lunch."),
        new(BrightSpice,2,12,"A pinch of heat for the winter menu.")],
        DecorOakCabinet,new(Bread,1),[new(Bread,3,4),new(Berries,1,4),new(Bread,5,3)]);
    static readonly TownShop Lee=new([
        new(CoalPiece,3,8,"The hearth is down to embers."),
        new(Flint,2,10,"I need new edges for my chisels."),
        new(IronGear,1,13,"One gear will get the clock ticking.")],
        DecorOakTable,new(CoalPiece,1),[new(IronIngot,1,6),new(CoalPiece,3,4),new(IronGear,1,4)]);
    static readonly TownShop Clover=new([
        new(Bark,4,8,"The garden paths need fresh mulch."),
        new(Carrot,3,12,"I promised salad for the picnic."),
        new(WoodGear,2,12,"Can we fix my watering wheel?")],
        Fence,new(Seeds,2),[new(Planks,4,4),new(Bark,4,3),new(WoodGear,2,2)]);
    static readonly TownShop Anna=new([
        new(Mushroom,2,11,"I'm cooking a big pot of mushroom broth."),
        new(Potato,3,13,"The volunteers asked for baked potatoes."),
        new(Bread,4,12,"Will you pack food for the night shift?")],
        DecorLantern,new(Berries,1),[new(Air,0,2),new(Bread,2,3),new(Seeds,10,2)]);
    public static TownShop? For(int look)=>look is <0 or >=Tenant.Generated?null:Valley.TownNames[look%16] switch{
        "Lucy"=>Lucy,"Vas"=>Vas,"Lee"=>Lee,"Clover"=>Clover,"Anna"=>Anna,_=>null
    };
    public CartLine Supply(int slot)=>this==Lucy && slot==0?CartLine.Seed:
        this==Vas && slot==0?CartLine.Meal:this==Vas && slot==1?CartLine.Herb:CartLine.None;
    public int RestockSlot(Tile crop)=>this==Lucy?0:this==Vas?crop==Berries?1:0:-1;
}

public sealed record RequestBook(int Done=0,bool Accepted=false,int Specials=0,long StockDay=-1,int Sold=0,
    long Packed=-1,long Collected=-1,Tile Cargo=Air,int Units=0){
    internal bool Valid(TownShop shop)=>Done>=0 && Specials>=0 && Specials<=Done && Sold is >=0 and <=3 &&
        StockDay>=-1 && (StockDay>=0 || Sold==0) && Collected>=-1 && Packed>=Collected && (Done>0 || Packed==-1) &&
        (Cargo==Air?Units==0:Packed>Collected && Cargo==shop.Parcel.Item && Units==shop.Parcel.Count);
    [JsonIgnore] public bool Ready=>Packed>Collected && Cargo!=Air && Units>0;
}

public enum CounterAction { Accept,Deliver,Parcel,First,Second,Special,SellCarrot,SellPotato,SellBerries }
public sealed record CounterChoice(CounterOffer Quote,CounterAction Action);
// Send only the workplace coordinates. Cell's computed vectors would take a
// nested purchase beyond the six-level command limit.
public sealed record CounterOffer(Guid Who,int Look,int Job,int X,int Y,int Z,int Seat,long Day,RequestBook Book,
    int Coins,int Held,bool Bonus,int Full,int Wounds,CropOffer Crops,CounterStock Goods)
{
    [JsonIgnore] public TownShop Shop=>TownShop.For(Look)!;
    [JsonIgnore] public TownErrand Order=>Shop.Orders[Book.Done%3];
    [JsonIgnore] public int Pay=>Order.Pay+(Bonus?1:0);
    [JsonIgnore] public bool Prize=>Book.Done==2;
    public bool Sold(int slot)=>slot==2?Book.Specials==Book.Done:Book.StockDay==Day && (Book.Sold&(1<<slot))!=0;
    internal bool Valid()=>Who!=Guid.Empty && TownShop.For(Look)!=null && (uint)Job<VillagePlan.Roles.Length &&
        Valley.Inside(new(X,Y,Z)) && Seat is 0 or 1 && Day>=0 && Book!=null && Book.Valid(Shop) && Goods!=null && Goods.Valid(Shop) &&
        Coins is >=0 and <=FestivalBoard.MaxCoins && Held is >=0 and <=100000000 && Full is >=0 and <32 && Wounds is >=0 and <19 &&
        Crops!=null && Crops.Valid(Shop);
    public bool Can(CounterAction action){
        switch(action){
            case CounterAction.Accept:return !Book.Accepted && Book.Done<int.MaxValue &&
                (!Prize || Goods.Prize!=ShopSource.Empty);
            case CounterAction.Deliver:return Book.Accepted && Book.Done<int.MaxValue && Held>=Order.Count &&
                Goods.CanReceive(0) && Coins<=FestivalBoard.MaxCoins-Pay && (!Prize || Goods.Prize!=ShopSource.Empty && (Full&8)==0);
            case CounterAction.Parcel:return Book.Ready && Goods.Hungry && (Full&16)==0;
            case CounterAction.SellCarrot or CounterAction.SellPotato or CounterAction.SellBerries:
                var crop=CropOffer.Crop(action);
                return Goods.CanReceive(1+(action-CounterAction.SellCarrot)) && Crops.Held(crop)>0 && Coins<=FestivalBoard.MaxCoins-CropOffer.Price &&
                    Crops.Stock(Shop.RestockSlot(crop))<FarmCart.Limit;
            case CounterAction.First or CounterAction.Second or CounterAction.Special:
                int i=action-CounterAction.First;
                var lot=Shop.Stock[i];
                return !Sold(i) && Goods.Line(i)!=ShopSource.Empty && Coins>=lot.Price && (Full&(1<<i))==0 && (lot.Item!=Air || Wounds>0);
            default:return false;
        }
    }
}

public sealed partial class Valley
{
    public CounterOffer? CounterAt(VillageLot lot,Tenant worker,ExplorerState player,int seat){
        if(TownShop.For(worker.Look) is not {} shop || player.Creative || !CanTalk(lot,worker,seat) ||
           worker.Call!=null || Visiting(lot,worker)!=null || DeliveryFor(lot,worker)!=null ||
           TrainingGuard(lot,worker) || Warded(lot.Front,2,worker.Look+1))return null;
        var at=WorkerAt(lot,worker);
        if(Warded(at,2,worker.Look+1) || !BesideOuting(player,at))return null;
        var book=worker.Requests?[seat]??new RequestBook();
        int Held(Tile item)=>player.Bag.GetValueOrDefault(item);
        int full=Held(shop.Prize)>=100000000?8:0;
        if(Held(shop.Parcel.Item)>100000000-shop.Parcel.Count)full|=16;
        for(int i=0;i<shop.Stock.Length;i++){
            var line=shop.Stock[i];
            if(line.Item!=Air && Held(line.Item)>100000000-line.Count)full|=1<<i;
        }
        var cart=VillageOf(lot).Cart;
        return new(worker.Identity,worker.Look,worker.Job,lot.Front.X,lot.Front.Y,lot.Front.Z,seat,MarketDay,book,player.FestivalCoins,
            Held(shop.Orders[book.Done%3].Item),worker.Hearts[seat]>=5,full,player.Survival.Wounds,
            new(Held(Carrot),Held(Potato),Held(Berries),cart.Stock(shop.Supply(0)),cart.Stock(shop.Supply(1))),
            QuoteStock(lot,worker,shop,shop.Orders[book.Done%3],player));
    }

    public bool AtCounter(VillageLot lot,Tenant worker,ExplorerState[] players,int seat,CounterChoice choice){
        if((uint)seat>=players.Length || CounterAt(lot,worker,players[seat],seat) is not {} offer ||
            offer!=choice.Quote || !offer.Can(choice.Action))return false;
        var player=players[seat];var book=offer.Book;var shop=offer.Shop;
        var village=VillageOf(lot);
        var at=WorkerAt(lot,worker).Centre;
        switch(choice.Action){
            case CounterAction.Accept:book=book with{Accepted=true};break;
            case CounterAction.Deliver:
                ReceiveGoods(worker,player,offer.Order.Item,offer.Order.Count);
                player.FestivalCoins+=offer.Pay;
                if(book.Done<2)worker.GainHeart(seat);
                if(offer.Prize)SellGoods(lot,worker,player,offer.Goods.Prize,shop.Prize,1);
                book=book with{Accepted=false,Done=book.Done+1};
                break;
            case CounterAction.Parcel:
                Collect(player,at,book.Cargo,book.Units);
                book=book with{Collected=MarketDay,Packed=MarketDay,Cargo=Air,Units=0};
                break;
            case CounterAction.SellCarrot or CounterAction.SellPotato or CounterAction.SellBerries:
                var crop=CropOffer.Crop(choice.Action);
                if(shop.RestockSlot(crop)<0)ReceiveGoods(worker,player,crop,1);
                else{
                    player.Spend(crop);
                    village.Cart=village.Cart.Change(shop.Supply(shop.RestockSlot(crop)),1);
                }
                player.FestivalCoins+=CropOffer.Price;
                return true;
            default:
                int i=choice.Action-CounterAction.First;
                var lotItem=shop.Stock[i];
                if(Grocer(worker.Look)){
                    if(worker.Till>int.MaxValue-lotItem.Price)return false;
                    worker.Till+=lotItem.Price;
                }
                player.FestivalCoins-=lotItem.Price;
                if(offer.Goods.Line(i)==ShopSource.Cart){
                    village.Cart=village.Cart.Change(shop.Supply(i),-1);
                    Collect(player,at,lotItem.Item,lotItem.Count);
                }else if(lotItem.Item==Air){
                    player.Survival.Wounds=0;player.Survival.RecoveryMs=0;
                }else SellGoods(lot,worker,player,offer.Goods.Line(i),lotItem.Item,lotItem.Count);
                book=i==2?book with{Specials=book.Specials+1}:
                    book with{StockDay=MarketDay,Sold=(book.StockDay==MarketDay?book.Sold:0)|(1<<i)};
                break;
        }
        (worker.Requests??=[new(),new()])[seat]=book;
        return true;
    }
}
