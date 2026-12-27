using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// This order travels with the carpenter through job changes and packing.
// It owns the buyer's deposit and either the boards or the finished piece.
public sealed record ShelfOrder(Guid Buyer,long Accepted,long Due,int Shifts,int Done,long Last,
    int Deposit,Tile Cargo,int Count)
{
    public const int Price=5,Cost=4;
    internal bool Valid()=>Buyer!=Guid.Empty && Accepted>=0 && Last>=Accepted && Due>=Last && Due-Accepted>=Shifts &&
        Shifts is 1 or 2 && Done>=0 && Done<=Shifts && Last-Accepted>=Done && (Done!=0 || Last==Accepted) &&
        Deposit==Price && (Done==Shifts?Cargo==DecorOakBookcase && Count==1:Cargo==Planks && Count==2);
}

public sealed record ShelfNews(string Title,string Words,Tile Cargo=Air)
{
    internal bool Valid()=>Title is {Length:>0 and <=72} && Words is {Length:>0 and <=256} &&
        !Title.Any(char.IsControl) && !Words.Any(char.IsControl) && Cargo is Air or Planks or DecorOakBookcase;
}

public sealed partial class Valley
{
    internal static bool Carpenter(int look)=>look is >=0 and <Tenant.Generated && TownNames[look%16]=="Lex";
    internal static bool Grocer(int look)=>look is >=0 and <Tenant.Generated && TownNames[look%16]=="Lucy";
    static bool MakesShelf(Tenant t)=>t.Job==7 && Carpenter(t.Look);
    static bool SellsProduce(Tenant t)=>t.Job==5 && Grocer(t.Look);
    static Cell ShelfSite(VillageLot market)=>market.Front+new Cell(-2,1,-2);
    bool ShelfRoom(VillageLot market){
        var spot=ShelfSite(market);
        return Station(Block(spot+below)) && Block(spot)==Air && !OnTrack(spot) && !InBelt(spot);
    }
    // The fitting belongs to Lucy. Rendering it on the shop counter must
    // never install a second, harvestable terrain block in the player's lot.
    public Cell? DisplayShelf(System.Numerics.Vector3 feet){
        foreach(var lot in lots)
            if(lot.Phase==BuildPhase.Open && System.Numerics.Vector3.DistanceSquared(lot.Front.Centre,feet)<=32*32 &&
                lot.Staff.Exists(t=>t.ShopShelf==DecorOakBookcase && SellsProduce(t)) && ShelfRoom(lot))
                return ShelfSite(lot);
        return null;
    }
    // Town's duty indices are 12 and 0, and its first day is numbered one.
    static bool WorksOn(long day,int index)=>(day+1+index)%5!=0;
    static long ShelfDue(long start,int shifts){
        do{
            start++;
            if(WorksOn(start,12) && (shifts>1 || WorksOn(start,0)))shifts--;
        }while(shifts>0);
        return start;
    }
    bool AtTrade(VillageLot lot,Tenant worker){
        int id=worker.Look+1;
        return lot.Phase==BuildPhase.Open && (!scheduled || lot.Awake) && !Sheltering(lot) &&
            AwayFromWork(lot,worker)==null && EventAt(lot)==null && !WorkWarded(lot,id) &&
            BenchClear(lot) && !Warded(lot.Store,1,id) && !Warded(lot.Front,2,id);
    }
    bool TradeRoute(VillageLot home,VillageLot from,VillageLot to,int id){
        if(!from.Pickup || !to.Receive || from==to || Warded(from.Store,1,id) || Warded(to.Store,1,id))return false;
        bool Leg(Cell a,Cell b)=>SafeTrip(a,b,id) && CourierPath(home,a,b,id)!=null;
        return Leg(home.Front,from.Front) && Leg(from.Front,to.Front) && Leg(to.Front,home.Front);
    }

    // A real postal pickup accepts the quote, pays the supplier and
    // transfers the boards in one transaction. No second in-flight copy.
    bool CarryShelf(VillageLot home,Tenant courier,VillageLot[] stops){
        if(UntilDusk==0 || !WorksOn(MarketDay,0) || !WorksOn(MarketDay,12))return false;
        int id=courier.Look+1;
        foreach(var market in stops){
            if(!market.ShopChest || !market.Receive || market.Staff.Find(SellsProduce) is not {} lucy || !ShelfRoom(market) ||
                lucy.ShopShelf!=Air || !lucy.CanSocialiseWith(courier) || !AtTrade(market,lucy))continue;
            foreach(var shop in stops){
                if(shop==market || !shop.Pickup || shop.Staff.Find(MakesShelf) is not {} lex ||
                    !lucy.CanSocialiseWith(lex) || !lex.CanSocialiseWith(courier) || !AtTrade(shop,lex))continue;
                if(lex.Order is {} order){
                    if(order.Buyer!=lucy.Identity || order.Cargo!=DecorOakBookcase ||
                        lex.Till>int.MaxValue-order.Deposit || !TradeRoute(home,shop,market,id))return false;
                    lucy.ShopShelf=order.Cargo;
                    Sale(shop,order.Deposit,lex);lex.Order=null;
                    RecordRun(home,courier,shop,market,order.Cargo,order.Count);
                    return true;
                }
                if(lucy.Till<ShelfOrder.Price || lex.Till<ShelfOrder.Cost || !shop.Receive)return false;
                foreach(var source in stops){
                    if(source==shop || source==market || !source.Pickup || Contents(source.Store) is not {} bin ||
                        Spare(source,Planks,bin)<2 ||
                        source.Staff.Find(t=>t.Job is 4 or 7 or 9 && t.Till<=int.MaxValue-ShelfOrder.Cost &&
                            t.CanSocialiseWith(lex) && t.CanSocialiseWith(courier) && AtTrade(source,t)) is not {} supplier ||
                        !TradeRoute(home,source,shop,id) || !TradeRoute(home,shop,market,id))continue;
                    int shifts=shop.Parcel.Level>=3?1:2;
                    lucy.Till-=ShelfOrder.Price;
                    lex.Till-=ShelfOrder.Cost;
                    Sale(source,ShelfOrder.Cost,supplier);
                    Debit(bin,Planks,2);
                    lex.Order=new(lucy.Identity,MarketDay,ShelfDue(MarketDay,shifts),shifts,0,MarketDay,ShelfOrder.Price,Planks,2);
                    RecordRun(home,courier,source,shop,Planks,2);
                    return true;
                }
            }
        }
        return false;
    }

    bool ShelfShift(VillageLot shop,Tenant lex,ShelfOrder order){
        if(!MakesShelf(lex) || order.Cargo!=Planks || order.Last>=MarketDay || UntilDusk==0 ||
            !WorksOn(MarketDay,12) || !AtTrade(shop,lex))return false;
        bool final=order.Done+1==order.Shifts;
        foreach(var market in Members(VillageOf(shop))){
            if(!market.ShopChest || !market.Receive || market.Staff.Find(SellsProduce) is not {} lucy ||
                lucy.Identity!=order.Buyer || lucy.ShopShelf!=Air || !lucy.CanSocialiseWith(lex))continue;
            return !final || WorksOn(MarketDay,0) && AtTrade(market,lucy);
        }
        return false;
    }
    bool WorkShelf(VillageLot shop,Tenant lex,ShelfOrder order){
        if(!ShelfShift(shop,lex,order))return false;
        int done=order.Done+1;
        lex.Order=order with{Done=done,Last=MarketDay,Due=Math.Max(order.Due,MarketDay),
            Cargo=done==order.Shifts?DecorOakBookcase:Planks,Count=done==order.Shifts?1:2};
        Practise(lex,ResidentSkill.Crafting);
        return true;
    }

    public ShelfNews? MarketShelf(VillageLot lot,Tenant speaker){
        bool buyer=SellsProduce(speaker);
        if(!buyer && !MakesShelf(speaker) || AwayFromWork(lot,speaker)!=null)return null;
        var town=VillageOf(lot);
        var market=Members(town).FirstOrDefault(l=>l.Staff.Exists(SellsProduce));
        var shop=Members(town).FirstOrDefault(l=>l.Staff.Exists(MakesShelf));
        var lucy=market?.Staff.Find(SellsProduce);
        var lex=shop?.Staff.Find(MakesShelf);
        if(buyer && lucy?.ShopShelf==DecorOakBookcase && !ShelfRoom(lot))
            return new("Market shelf   ·   Counter blocked","I’ve put the shelf away. Can you clear the space above my workbench?",DecorOakBookcase);
        if(buyer && lucy?.ShopShelf==DecorOakBookcase)return new("Market shelf   ·   Installed",
            $"I can take four more deliveries now. There’s room for ten seed bundles here. We have {town.Cart.Seed}.",DecorOakBookcase);
        if(lucy==null || lex==null || !lex.CanSocialiseWith(lucy) || lucy.Till==0 && lex.Order==null && lucy.ShopShelf==Air)return null;
        if(lucy.ShopShelf==DecorOakBookcase)return new("Market shelf   ·   Delivered",
            "Lucy’s shelf is up. Four coins went to the timber supplier. I kept one for the work.",DecorOakBookcase);
        if(!ShelfRoom(market!))return new("Market shelf   ·   Counter blocked",buyer?
            "I need a clear space on the workbench for the shelf.":"Lucy needs space on her counter before I can send it over.");
        if(lex.Order is {} order){
            if(lucy.Identity!=order.Buyer)return null;
            string title=$"Market shelf   ·   Due day {order.Due+1}   ·   {order.Done} / {order.Shifts} shifts";
            if(!market!.Receive || !market.ShopChest || !shop!.Pickup || market==shop)
                return new(title,buyer?"My order’s on hold. We need shop stock, delivery here and pickup at Lex’s workshop.":
                    "I’m waiting for pickup at the workshop and delivery at Lucy’s counter. Her payment is safe.",order.Cargo);
            if(order.Cargo==DecorOakBookcase)return new(title,buyer?
                "The shelf is ready. I’ll pay Lex when the courier brings it here.":
                "It’s finished. I’m waiting for a courier and a clear road to Lucy’s shop.",order.Cargo);
            return new(title,buyer?
                "I’ve set five coins aside. Lex has the boards and will do the work between shifts.":
                "I paid four coins for two boards. Lucy’s five stay set aside until she gets the shelf.",order.Cargo);
        }
        if(lucy.Till<ShelfOrder.Price)return new($"Market shelf   ·   Saved {lucy.Till} / 5",buyer?
            "I’m saving the takings for a shelf. I’d like somewhere to put the extra seed deliveries.":
            "Lucy asked how much a new shelf would cost. I quoted five coins.");
        if(!market!.ShopChest || !market.Receive || !shop!.Pickup || !shop.Receive || shop==market)
            return new("Market shelf   ·   Delivery routes",buyer?
                "I need shop stock and deliveries open here. Lex needs a separate workshop with pickup and delivery.":
                "I need pickup and delivery at my workshop. Lucy needs shop stock and deliveries at her own counter.");
        return new("Market shelf   ·   Waiting for pickup",buyer?
            "I’ve saved five coins. A courier can collect two spare planks from a staffed mill, warehouse or wood lodge.":
            "I need a courier with clear roads to the supplier, my workshop and Lucy’s shop. Two spare planks will do.");
    }
}
