using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string BundleLabel(Tile item,int count)=>item==Tile.Air?"Full recovery":$"{count} × {Label(item)}";
    static string ParcelContents(Tile item)=>item switch{
        Tile.Apple=>"an apple",Tile.Bread=>"a loaf of bread",Tile.Seeds=>"two wheat seeds",
        Tile.Berries=>"a handful of berries",Tile.CoalPiece=>"a piece of coal",
        _=>Label(item).ToLowerInvariant()
    };

    // Both windows render the same counter. Only the world can apply a choice.
    static void RequestMenu(CounterOffer offer,Action back,Action<CounterChoice> choose,
        Action<string,string,bool,Action,SocialKeys?,Response[]> show,Action? sellBack){
        var shop=offer.Shop;var order=offer.Order;var book=offer.Book;
        string goods=BundleLabel(order.Item,order.Count);
        string funds=$"{offer.Coins} festival coins";
        string pay=$"{offer.Pay} coins"+(offer.Bonus?" including 1 for friendship":"");
        void Confirm(CounterAction action,string line,string label,Action cancel){
            show(line,funds,false,cancel,null,[new(label,()=>choose(new(offer,action))),new("Keep looking",cancel)]);
        }
        SocialKeys SellLink(Action backTo)=>new(null,Service:new("Sell crops",()=>Sell(backTo)));
        void Sell(Action backTo){
            Response Crop(CounterAction action){
                var item=CropOffer.Crop(action);
                int slot=shop.RestockSlot(item);
                string refill=slot<0?"":$" That restocks {Label(shop.Stock[slot].Item).ToLowerInvariant()} for the village.";
                string label=$"{Label(item)}   ·   {offer.Crops.Held(item)}";
                return new(label,offer.Can(action)?()=>Confirm(action,
                    $"Sell {BundleLabel(item,1)} for {CropOffer.Price} festival coins?"+refill,"Sell one",()=>Sell(backTo)):null);
            }
            show(offer.Coins>FestivalBoard.MaxCoins-CropOffer.Price?"Your coin purse is full.":
                $"I'll pay {CropOffer.Price} coins per crop. What would you like to sell?",
                funds+"   ·   Counts show your pack",true,backTo,null,
                [Crop(CounterAction.SellCarrot),Crop(CounterAction.SellPotato),Crop(CounterAction.SellBerries),new("Back",backTo)]);
        }
        void Stock(){
            Response Bundle(int i){
                var lot=shop.Stock[i];
                var action=CounterAction.First+i;
                var label=BundleLabel(lot.Item,lot.Count);
                if(offer.Sold(i))return new(i==2?"Complete a request":"Sold today",null);
                if(offer.Goods.Line(i)==ShopSource.Empty)return new(Label(lot.Item)+" sold out",null,Item:lot.Item);
                if(lot.Item==Tile.Air && offer.Wounds==0)return new("Full health",null);
                if((offer.Full&(1<<i))!=0)return new("Pack full",null);
                string text=$"{label}   ·   {lot.Price} coins";
                string where=offer.Goods.Line(i)==ShopSource.Chest?" from the work chest":"";
                return new(text,offer.Can(action)?()=>Confirm(action,lot.Item==Tile.Air?
                    $"I can tend your wounds for {lot.Price} coins. Ready?":
                    $"Would you like {label}{where} for {lot.Price} coins?",lot.Item==Tile.Air?"Get treatment":"Buy bundle",Stock):null,
                    Item:lot.Item);
            }
            int left=book.Done-book.Specials;
            var crops=offer.Crops;
            string stock=crops.First<0?"One of each regular offer per day, while supplies last. Each delivery unlocks a special.":
                crops.Second<0?$"Seed bundles   ·   {crops.First} left in town. One per day. Sell a crop to restock.":
                $"Bread   ·   {crops.First} left. Berries   ·   {crops.Second} left. One of each per day.";
            show(stock,funds+"   ·   "+(left==1?"1 special available":$"{left} specials available"),true,Menu,SellLink(Stock),
                [Bundle(0),Bundle(1),Bundle(2),new("Back",Menu)]);
        }
        void Menu(){
            Response next;
            if(offer.Prize && offer.Goods.Prize==ShopSource.Empty)next=new("Waiting for "+Label(shop.Prize),null,Item:shop.Prize);
            else if(!book.Accepted)next=new("Accept request",offer.Can(CounterAction.Accept)?
                ()=>choose(new(offer,CounterAction.Accept)):null);
            else if(!offer.Goods.CanReceive(0))next=new("No room at the shop",null);
            else if(offer.Can(CounterAction.Deliver))next=new("Deliver order",()=>Confirm(CounterAction.Deliver,
                $"Trade {goods} for {pay}?"+(offer.Prize?$" I'll give you a {Label(shop.Prize).ToLowerInvariant()} too.":""),
                "Hand over supplies",Menu));
            else next=new(offer.Held<order.Count?"Bring "+goods:offer.Prize && (offer.Full&8)!=0?"Make room for prize":"Coin purse full",null);
            bool waiting=book.Done>0 && !book.Ready && book.Collected!=offer.Day && offer.Goods.Parcel==ShopSource.Empty;
            string line=order.Line;
            if(waiting)line+=" I need "+ParcelContents(shop.Parcel.Item)+" to pack your parcel."+
                (offer.Goods.ChestOpen?" I’ll check the work chest next shift.":" The manager can allow spare stock in Delivery routes.");
            else if(book.Ready)line+=" I’ve packed "+ParcelContents(book.Cargo)+" for you.";
            var parcel=offer.Can(CounterAction.Parcel)?
                new Response("Collect parcel",()=>choose(new(offer,CounterAction.Parcel)),Item:book.Cargo):
                new Response(book.Ready?offer.Goods.Hungry?"Make room for parcel":"Come back hungry":
                    book.Done==0?"Parcel locked":book.Collected==offer.Day?"Collected today":waiting?"Waiting for stock":"Packing next shift",null);
            show(line,$"{goods}   ·   {offer.Held} in pack   ·   {pay}",true,back,SellLink(Menu),
                [next,new("Shop",Stock),parcel,new("Back",back)]);
        }
        if(sellBack!=null)Sell(sellBack);else Menu();
    }

    static string CounterReceipt(CounterChoice choice){
        var offer=choice.Quote;var shop=offer.Shop;
        switch(choice.Action){
            case CounterAction.Accept:return $"Thank you! Bring me {BundleLabel(offer.Order.Item,offer.Order.Count)} here at work.";
            case CounterAction.Deliver:
                return $"Thanks! You've earned {offer.Pay} coins and unlocked a special."+
                    (offer.Prize?$" This {Label(shop.Prize).ToLowerInvariant()} is yours for finishing all three requests.":
                    offer.Book.Done==0?" I’ll pack your parcel on shift when I have supplies.":"");
            case CounterAction.Parcel:return $"I saved you {ParcelContents(offer.Book.Cargo)}. Here you go.";
            case CounterAction.SellCarrot or CounterAction.SellPotato or CounterAction.SellBerries:
                var item=CropOffer.Crop(choice.Action);
                int slot=shop.RestockSlot(item);
                int count=offer.Crops.Stock(slot)+1;
                return $"Thanks for the {Label(item).ToLowerInvariant()}! Here are your {CropOffer.Price} coins."+
                    (slot<0?"":$" We now have {count} {(count==1?"bundle":"bundles")} of {Label(shop.Stock[slot].Item).ToLowerInvariant()}.");
            default:
                var lot=shop.Stock[choice.Action-CounterAction.First];
                return lot.Item==Tile.Air?"That takes care of your wounds. Get some rest before heading out.":
                    $"Here you go. That's {BundleLabel(lot.Item,lot.Count)} for {lot.Price} coins.";
        }
    }
}
