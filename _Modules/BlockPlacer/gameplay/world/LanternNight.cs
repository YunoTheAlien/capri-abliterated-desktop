using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// The market bin is always the sole owner of its supplies. Reserving a
// cutout changes courier requests, never the number of items in the world.
public sealed record LanternNight(Cell Front,long Day)
{
    public Guid Id {get;init;}=Guid.NewGuid();
    [JsonInclude] public int Pattern {get;internal set;}
    [JsonInclude] public int Sold {get;internal set;}
    [JsonInclude] public int Baskets {get;internal set;}
    [JsonInclude] public bool SendForStock {get;internal set;}
    [JsonInclude] public byte[] Designs {get;internal set;}=[];
    [JsonInclude] public Guid West {get;internal set;}
    [JsonInclude] public Guid East {get;internal set;}
}

public sealed partial class Valley
{
    public const int MarketDesign=VillagePlan.District+11;
    const int Dusk=Wildlife.CycleSeconds/2;
    // Riverside has no sky cycle. Use the same ten-minute day as Crystal
    // Groves, offsetting that world's first dusk to its existing ten seconds.
    long MarketTimeAt(long ticks)=>ticks/10+(CrystalZone?Dusk-10:0);
    long MarketTime=>MarketTimeAt(Animals.ActiveTicks);
    public long MarketDay=>MarketTime/Wildlife.CycleSeconds;
    public int UntilDusk=>Math.Max(0,Dusk-(int)(MarketTime%Wildlife.CycleSeconds));
    public static readonly (Tile Kind,int Count)[] LanternMaterials=[(Fibre,2),(DecorLantern,1)];
    static bool Hosts(VillageLot lot)=>lot.Parcel.Design==MarketDesign && lot.Phase==BuildPhase.Open &&
        !Sheltering(lot) && lot.Staff.Any(t=>t.Job==5 && t.Call==null);
    bool VenueClear(VillageLot lot){
        if(!Hosts(lot) || TableAt(lot) is not {} table || !TableOpen(table) ||
            Block(lot.Sign)!=VillageSign || Block(lot.Store)!=Chest || Warded(lot.Store))return false;
        for(int i=0;i<=8;i++)
            if(!Walkway(lot.Front+new Cell(0,0,-i),0))return false;
        for(int i=-1;i<=1;i++)if(Block(lot.Front+new Cell(i,2,-6))!=Air)return false;
        return true;
    }
    public LanternNight? EventAt(VillageLot lot)=>settlements.GetValueOrDefault(lot.VillageId)?.Lantern is {} e &&
        e.Front==lot.Front && e.Day==MarketDay?e:null;
    int ReservedForLantern(VillageLot lot,Tile kind)=>EventAt(lot) is {Pattern:0}
        ?LanternMaterials.FirstOrDefault(m=>m.Kind==kind).Count:0;
    bool Supplied(VillageLot market)=>Contents(market.Store) is {} store &&
        LanternMaterials.All(m=>store.GetValueOrDefault(m.Kind)>=m.Count);
    bool HasGuests(Settlement town,LanternNight e)=>town.Visit is {Lantern:true} v &&
        v.East==e.East && v.West==e.West && v.Table==e.Front+new Cell(0,0,-9);
    public string MarketStatus(VillageLot lot){
        var town=VillageOf(lot);
        if(EventAt(lot) is {Pattern:>0} done)return (done.Pattern==1?"Star":"Leaf")+" lanterns until dawn";
        if(town.LastLanternDay==MarketDay)return "Next booking at dawn";
        if(town.Lantern is {} other && other.Day==MarketDay && other.Front!=lot.Front)return "Booked at another market";
        if(!Hosts(lot))return "A trader must be on duty";
        if(!VenueClear(lot))return "Clear the aisle and shelter the table";
        if(EventAt(lot) is not {} e)return "Book the market for dusk";
        if(!Supplied(lot))return "Waiting for supplies";
        if(UntilDusk>0)return "The walk starts at dusk";
        if(!HasGuests(town,e))return town.Visit!=null?"Waiting for the current visit":"Need two free guests with clear routes";
        return town.Visit!.Together<0?"Guests on their way":"Choose a paper cutout";
    }
    public bool BookMarket(VillageLot lot,int seat){
        if(!Manages(lot,seat) || !VenueClear(lot))return false;
        var town=VillageOf(lot);
        if(town.Lantern?.Day==MarketDay || town.LastLanternDay==MarketDay)return false;
        var e=new LanternNight(lot.Front,MarketDay);
        town.Lantern=e;
        InviteGuests(town,lot,e);
        return true;
    }
    public bool CallOffMarket(VillageLot lot,int seat){
        if(!Manages(lot,seat) || EventAt(lot) is not {Pattern:0})return false;
        ClearMarket(VillageOf(lot));return true;
    }
    static void ClearMarket(Settlement town){
        if(town.Visit is {Lantern:true})town.Visit=null;
        town.Lantern=null;
    }
    public bool BringLanternSupplies(VillageLot lot,int seat,ExplorerState player){
        if(!Manages(lot,seat) || EventAt(lot) is not {Pattern:0} || !VenueClear(lot) ||
            Vector3.DistanceSquared(player.Eye(),lot.Sign.Centre)>36 || Contents(lot.Store) is not {} bin)return false;
        bool changed=false;
        foreach(var (kind,count) in LanternMaterials){
            int take=Math.Min(count-bin.GetValueOrDefault(kind),player.Bag.GetValueOrDefault(kind));
            if(take<=0 || !Credit(bin,kind,take))continue;
            player.Spend(kind,take);changed=true;
        }
        return changed;
    }
    void InviteGuests(Settlement town,VillageLot market,LanternNight e){
        if(town.Visit!=null || !VenueClear(market) || ArrangeTable(town,market) is not {} pair)return;
        e.West=pair.West;e.East=pair.East;
        if(UntilDusk!=0 || !Supplied(market))return;
        town.Visit=pair;town.TableClock=0;
    }
    public bool CutLantern(VillageLot market,int seat,ExplorerState player,int pattern){
        if(pattern is not (1 or 2) || !Manages(market,seat) || EventAt(market) is not {Pattern:0} e ||
            Vector3.DistanceSquared(player.Eye(),market.Sign.Centre)>36 || UntilDusk!=0)return false;
        var town=VillageOf(market);
        if(town.LastLanternDay==MarketDay || !HasGuests(town,e) || town.Visit is not {Together:0} visit ||
            !Ready(town,visit,out _) || !Supplied(market))return false;
        var bin=Contents(market.Store)!;
        foreach(var (kind,count) in LanternMaterials)Debit(bin,kind,count);
        foreach(var person in Neighbours(town).Where(t=>visit.Includes(t.Identity)))
            person.GainHeart(seat);
        e.Pattern=pattern;town.LastLanternDay=e.Day;
        RememberPair(town,visit,pattern==1?SharedMoment.Star:SharedMoment.Leaf);
        LightProjects(town,e);
        visit.Step=visit.Arrival+12;
        return true;
    }
    bool CheckMarket(Settlement town){
        if(town.Lantern is not {} e)return false;
        if(e.Day==MarketDay && e.Pattern is >=0 and <=2 && e.Designs is {Length:<=16} &&
            e.Sold is >=0 and <32 && e.Baskets is >=0 and <4 && (e.Pattern!=0 || (e.Sold|e.Baskets)==0) &&
            e.Designs.All(d=>d<32) && (e.Pattern!=0 || e.Designs.Length==0) && Lot(e.Front) is {} market &&
            market.Front==e.Front && market.VillageId==town.Id && market.Phase==BuildPhase.Open &&
            market.Parcel.Design==MarketDesign && (e.Pattern!=0?town.LastLanternDay==e.Day:
                town.Manager!=null && town.LastLanternDay!=e.Day && Hosts(market) &&
                Lot(town.Centre) is {} centre && !Sheltering(centre)))return false;
        ClearMarket(town);return true;
    }
}
