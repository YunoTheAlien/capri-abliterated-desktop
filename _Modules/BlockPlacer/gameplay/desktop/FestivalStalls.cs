using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string FestivalAmount(FestivalLot lot)=>lot.Count+" "+(lot.Item switch{
        Tile.Bread=>"loaves",Tile.IronIngot=>"iron ingots",Tile.Potato=>"potatoes",
        Tile.Carrot=>"carrots",Tile.Apple=>"apples",_=>Label(lot.Item).ToLowerInvariant()});

    // One conversation for the local player and both shared explorers.
    static SocialKeys FestivalKeys(FestivalBoard board,Action back,Action<FestivalOrder> trade,
        Action<string,string,bool,Action,Response[]> show){
        const int basket=FestivalBoard.Basket;
        string funds=$"{board.Coins} festival coins";
        string? waiting=!board.BasketRoom?"Our market chest is full. I’ll need room for your basket.":
            board.Till<FestivalBoard.Reward?"I need a few more sales before I can pay for supper.":null;
        void Page(bool more){
            Action here=()=>Page(more);
            Response Item(int slot){
                var lot=board.Bundle(slot);
                bool delivery=slot==basket;
                string item=Label(lot.Item);
                string amount=FestivalAmount(lot);
                if(delivery?board.Delivered:(board.Sold&(1<<slot))!=0)
                    return new(delivery?"Basket delivered":item+" sold out",null);
                if(!delivery && (board.Stock&(1<<slot))==0)return new(item+" · no stock",null);
                string price=delivery?$"+{lot.Price}":lot.Price.ToString();
                void Confirm(){
                    bool ready=board.CanTrade(slot);
                    string line=delivery?ready?
                        $"Can I put your {amount} on the supper table? I'll pay you {lot.Price} festival coins.":
                        waiting??(board.Held<lot.Count?$"We need {amount} for supper. You've brought {board.Held} so far.":"Spend some coins first so I can pay you."):
                        ready?$"I'll wrap up {amount} for {lot.Price} festival coins. Shall we trade?":
                        (board.Full&(1<<slot))!=0?"Make a little room in your pack first.":
                        board.Till>int.MaxValue-lot.Price?"I can’t fit any more coins in the till.":
                        $"That bundle costs {lot.Price} festival coins. You've got {board.Coins}.";
                    show(line,funds,false,here,ready?
                        [new(delivery?"Deliver basket":"Buy bundle",()=>trade(new(board.Booking,slot))),new("Keep looking",here)]:
                        [new("Keep looking",here)]);
                }
                return new($"{amount}   ·   {price}",Confirm);
            }
            show(more?"These are the last bundles until dawn.":board.Delivered?
                "Thanks for filling the supper basket. What can I get you?":
                waiting??$"Bring me {FestivalAmount(board.Bundle(basket))} for supper and I'll pay you {FestivalBoard.Reward} coins.",
                funds,true,more?()=>Page(false):back,more?
                [Item(2),Item(3),Item(4),new("First stalls",()=>Page(false))]:
                [Item(basket),Item(0),Item(1),new("More stalls",()=>Page(true))]);
        }
        return new(null,Service:new("Festival stalls",()=>Page(false)));
    }

    static string FestivalReceipt(FestivalBoard board,int slot){
        var lot=board.Bundle(slot);
        return slot==FestivalBoard.Basket?$"I’ve stowed the {FestivalAmount(lot)} for supper. Here are your {lot.Price} festival coins.":
            $"Here you go. That's {FestivalAmount(lot)} for {lot.Price} festival coins.";
    }
}
