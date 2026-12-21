using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum MarketAction { Book,Supply,Cancel,Star,Leaf,Stock,Request,Stop }
public sealed record MarketOrder(MarketAction Action,long Day,Guid? Booking,int Slot=-1);
public sealed record MarketBoard(string Status,bool Manager,long Day,Guid? Booking,int Pattern,bool CanCut,
    int Fibre,int Lamps,int Ready,int Dusk,string? Trader=null,int Stock=0,int Sold=0,int Till=0,
    bool Requested=false,bool Receive=false);
public sealed record MarketLights(Cell Front,int Style,byte[] Lamps,int Beams)
{
    // One market emblem in the middle. Fill its sides first, then the
    // adjacent strings. Every cell must be clear in the actual host world.
    public static readonly Cell[] Hooks=(from z in new[]{-6,-4,-8,-2,-10,-12,-14}
        from x in new[]{0,-1,1} select new Cell(x,2,z)).ToArray();
    public bool Valid()=>Style is >=0 and <=2 && Lamps is {Length:>=3} && Lamps.Length<=Hooks.Length &&
        Lamps.All(i=>i<=34) && Lamps[0] is 1 or 2;
}

public sealed partial class Valley
{
    public MarketBoard MarketBoardFor(VillageLot lot,int seat){
        var town=VillageOf(lot);
        var night=EventAt(lot);
        var stock=Contents(lot.Store);
        return new(MarketStatus(lot),Manages(lot,seat),MarketDay,night?.Id,night?.Pattern??0,
            night is {Pattern:0} && town.Visit is {Lantern:true,Together:0},
            stock?.GetValueOrDefault(Fibre)??0,stock?.GetValueOrDefault(DecorLantern)??0,
            night is {Pattern:>0}?night.Designs.Length:Makers(town).Count(t=>t.Lantern?.Stage==LanternStage.Ready),UntilDusk,
            night is {Pattern:>0} && VenueClear(lot)?lot.Staff.FirstOrDefault(t=>AtStall(lot,t))?.Name:null,
            night==null?0:town.Festival.Ready(night),night?.Sold??0,town.Festival.Till,night?.SendForStock??false,lot.Receive);
    }
    public MarketLights? LightsAt(Settlement town,Vector3 feet){
        if(town.Lantern is not {Pattern:1 or 2} night || night.Day!=MarketDay ||
            Vector3.DistanceSquared(night.Front.Centre,feet)>32*32 || Lot(night.Front) is not {} market)return null;
        int beams=0,used=0;
        var lamps=new List<byte>(3);
        foreach(var hook in MarketLights.Hooks){
            int index=lamps.Count;
            if(index>=3 && used==night.Designs.Length)break;
            var at=night.Front+hook;
            if(Block(at)!=Air){
                if(index<3)return null;
                lamps.Add(0);continue;
            }
            if(Block(at+headStep)==Air)beams|=1<<index;
            lamps.Add(index==0 || used==night.Designs.Length?(byte)night.Pattern:(byte)(3+night.Designs[used++]));
        }
        return new(night.Front,market.Parcel.Style,lamps.ToArray(),beams);
    }
    internal MarketLights[]? MarketScenes(Vector3 feet){
        List<MarketLights>? result=null;
        foreach(var town in Villages)
            if(LightsAt(town,feet) is {} display){
                (result??=[]).Add(display);
                if(result.Count==8)break;
            }
        return result?.ToArray();
    }
}

public sealed partial class StockRoom
{
    PlayResult Market(int seat,PlayCommand cmd){
        var player=world.Players[seat];var land=world.Land;
        var view=Site(player,player.Trace(land));
        if(cmd.Market is not {} order || view?.Market is not {Manager:true} board ||
            view.Plan!=cmd.Site || order.Day!=board.Day || order.Booking!=board.Booking ||
            land.Lot(view.Plan.Front) is not {} lot)return new(PlayStatus.Blocked,Message:"Check the market sign again.");
        bool ok=order.Action switch{
            MarketAction.Book=>land.BookMarket(lot,seat),
            MarketAction.Supply=>land.BringLanternSupplies(lot,seat,player),
            MarketAction.Cancel=>land.CallOffMarket(lot,seat),
            MarketAction.Stock when order.Booking is {} id=>land.SupplyStall(lot,seat,player,id,order.Slot),
            MarketAction.Request or MarketAction.Stop when order.Booking is {} id=>
                land.RequestStalls(lot,seat,id,order.Action==MarketAction.Request),
            MarketAction.Star or MarketAction.Leaf=>land.CutLantern(lot,seat,player,order.Action==MarketAction.Star?1:2),
            _=>false
        };
        return ok?new(PlayStatus.Applied):new(PlayStatus.Blocked,Message:"Check the trader, guests and supplies at the sign.");
    }
}
