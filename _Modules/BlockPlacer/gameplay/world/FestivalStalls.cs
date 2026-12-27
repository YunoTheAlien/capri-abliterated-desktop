using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    // Belongs to this explorer in this world, independent of the Town save.
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int FestivalCoins {get;internal set;}
}

public sealed record FestivalOrder(Guid Booking,int Slot);
public sealed record FestivalLot(Tile Item,int Count,int Price);
public sealed record FestivalBoard(Guid Booking,long Day,int Coins,int Sold,bool Delivered,int Held,int Full,
    int Stock,int Till,bool BasketRoom)
{
    public const int Basket=5,Reward=9,MaxCoins=100000000;
    // DiveFestival's four markets, in two-day windows. Use local harvests
    // and keep the original five bundle sizes and prices.
    static readonly Tile[] crops=[Carrot,Berries,Wheat,Potato];
    static readonly FestivalLot[] produce=[new(Seeds,8,2),new(Apple,3,3),new(Potato,4,4),new(Carrot,3,3)];
    static readonly FestivalLot[] goods=[new(Bread,3,2),new(IronIngot,2,5),new(Planks,6,3),new(Berries,3,3)];
    int Season=>(int)(Day/2%4);
    static readonly string[] themes=["Spring blossoms","Summer fireflies","Autumn harvest","Winter lanterns"];
    [JsonIgnore] public string Name=>themes[Season];
    public static bool IsFestival(string place)=>themes.Contains(place);
    public FestivalLot Bundle(int slot)=>LotFor(Day,slot);
    public static FestivalLot LotFor(long day,int slot)=>slot switch{
        0=>produce[day/2%4],Basket=>new(crops[day/2%4],2,Reward),_=>goods[slot-1]};
    internal static bool BundleSize(Tile item,int count)=>produce.Concat(goods).Any(l=>l.Item==item && l.Count==count);
    public bool CanTrade(int slot)=>slot==Basket?
        !Delivered && BasketRoom && Till>=Reward && Held>=2 && Coins<=MaxCoins-Reward:
        slot is >=0 and <Basket && (Stock&~(Sold|Full)&(1<<slot))!=0 &&
        Coins>=Bundle(slot).Price && Till<=int.MaxValue-Bundle(slot).Price;
    internal bool Valid()=>Booking!=Guid.Empty && Day>=0 && Coins is >=0 and <=MaxCoins &&
        Stock is >=0 and <32 && (Sold&Stock)==0 && Till>=0 &&
        Sold is >=0 and <32 && Full is >=0 and <32 && Held is >=0 and <=100000000;
}

public sealed partial class Valley
{
    bool AtStall(VillageLot lot,Tenant worker)=>worker.Job==5 && worker.Named && worker.Call==null &&
        Visiting(lot,worker)==null && Walkway(WorkerAt(lot,worker),worker.Look+1);

    public FestivalBoard? StallsAt(VillageLot lot,Tenant worker,ExplorerState player,int seat){
        if(seat is not (0 or 1) || worker.Job!=5 || player.Creative || !lot.Staff.Contains(worker) ||
           EventAt(lot) is not {Pattern:1 or 2} night || UntilDusk!=0 || !VenueClear(lot) ||
           !AtStall(lot,worker) || !BesideOuting(player,WorkerAt(lot,worker)))return null;
        var festival=VillageOf(lot).Festival;
        var basket=FestivalBoard.LotFor(night.Day,FestivalBoard.Basket);
        var board=new FestivalBoard(night.Id,night.Day,player.FestivalCoins,night.Sold,
            (night.Baskets&(1<<seat))!=0,player.Bag.GetValueOrDefault(basket.Item),0,
            festival.Ready(night),festival.Till,Contents(lot.Store) is {} bin && CanCredit(bin,basket.Item,basket.Count));
        int full=0;
        for(int i=0;i<FestivalBoard.Basket;i++){
            var bundle=board.Bundle(i);
            if(player.Bag.GetValueOrDefault(bundle.Item)>100000000-bundle.Count)full|=1<<i;
        }
        return board with{Full=full};
    }

    public bool FestivalTrade(VillageLot lot,Tenant worker,ExplorerState[] players,int seat,FestivalOrder order){
        if(seat is not (0 or 1) || !CanTalk(lot,worker,seat) || seat>=players.Length || EventAt(lot) is not {} night ||
           StallsAt(lot,worker,players[seat],seat) is not {} board || board.Booking!=order.Booking ||
           !board.CanTrade(order.Slot))return false;
        var player=players[seat];
        var bundle=board.Bundle(order.Slot);
        var festival=VillageOf(lot).Festival;
        if(order.Slot==FestivalBoard.Basket){
            if(!Credit(Contents(lot.Store)!,bundle.Item,bundle.Count))return false;
            player.Spend(bundle.Item,bundle.Count);
            festival.Till-=bundle.Price;
            night.Baskets|=1<<seat;
            player.FestivalCoins+=bundle.Price;
        }else{
            Debit(festival.Goods,bundle.Item,bundle.Count);
            Sale(lot,bundle.Price,stall:festival);
            player.FestivalCoins-=bundle.Price;
            night.Sold|=1<<order.Slot;
            Collect(player,WorkerAt(lot,worker).Centre,bundle.Item,bundle.Count);
        }
        return true;
    }
}
