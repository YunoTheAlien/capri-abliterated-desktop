using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Amounts are whole coins. Compute deductions cumulatively so twenty single
// sales pay exactly the same as a single sale of twenty. Never tick a debt.
public sealed record BuildingAccount(long Sales=0,long Taxable=0,long OperatingCash=0,long Purchases=0){
    [JsonIgnore] public long Tax=>Taxable/20;
    [JsonIgnore] public long Upkeep=>(Sales-Tax)/10;
    [JsonIgnore] public long Balance=>Sales-Tax-Upkeep-OperatingCash-Purchases;
    internal bool Valid()=>Sales is >=0 and <=1000000000000000 && Taxable>=0 && Taxable<=Sales &&
        OperatingCash>=0 && OperatingCash<=Sales && Purchases>=0 && Purchases<=Sales && Balance>=0;
}

public sealed partial class Valley
{
    // Basic replacement values for stock. Counter offers and contracts keep
    // their agreed bundle prices. Do not recurse through reversible recipes.
    public static int UnitPrice(Tile item){
        if(item==Air || !Items.Known(item))return 0;
        if(TimberStock.Contains(item) || DirtStock.Contains(item))return 1;
        if(RockStock.Contains(item))return 2;
        if(!ExplorerState.Recipes.TryGetValue(item,out var recipe))return 1;
        long inputs=0;
        foreach(var part in recipe.Parts)
            inputs+=(long)part.Count*(part.Choices.All(RockStock.Contains)?2:1);
        return (int)Math.Clamp((inputs+recipe.Output-1)/Math.Max(1,recipe.Output),1,1000000);
    }
    public static int MaterialValue(int timber,int stone,int earth=0)=>
        Math.Max(0,timber)*UnitPrice(Log)+Math.Max(0,stone)*UnitPrice(Pebble)+Math.Max(0,earth)*UnitPrice(Dirt);

    public int UpgradeQuote(VillageLot lot){
        if(lot.Phase!=BuildPhase.Open || lot.Parcel.Level>=VillagePlan.MaxLevel(lot.Parcel.Design) ||
            Contents(lot.Store) is not {} stock)return 0;
        var (wood,stone)=UpgradeCost(lot.Parcel);
        return MaterialValue(wood-TimberStock.Sum(t=>stock.GetValueOrDefault(t)),
            stone-RockStock.Sum(t=>stock.GetValueOrDefault(t)));
    }

    // Committed sales only. Existing traders need working change for shelf
    // orders, resident purchases and festival buybacks. That cash cannot
    // simultaneously fund a second purchase from the building account.
    void Sale(VillageLot lot,int price,Tenant? clerk=null,FestivalStock? stall=null){
        var village=VillageOf(lot);
        var old=lot.Parcel.Account;
        var next=old with{Sales=old.Sales+price,Taxable=old.Taxable+(village.Detached?0:price)};
        village.Treasury+=next.Tax-old.Tax;
        int room=stall!=null?3*FestivalBoard.Reward-stall.Till:clerk!=null?6-clerk.Till:0;
        int change=(int)Math.Min(Math.Max(0,room),next.Balance-old.Balance);
        if(clerk!=null)clerk.Till+=change;
        if(stall!=null)stall.Till+=change;
        lot.Parcel.Account=next with{OperatingCash=next.OperatingCash+change};
    }

    // Called only after the courier has checked the route, stock, reservations
    // and wards. Personal homes, first builds and donated stock remain in kind.
    bool DeliverStock(VillageLot source,VillageLot dest,Dictionary<Tile,int> bin,Tile item,ref int count){
        if(Contents(dest.Store) is not {} stock)return false;
        int price=0;
        if(BusyWorkplace(dest) && HallReady(dest) && (TimberStock.Contains(item) || RockStock.Contains(item))){
            var (wood,stone)=UpgradeCost(dest.Parcel);
            bool woodOrder=TimberStock.Contains(item);
            var types=woodOrder?TimberStock:RockStock;
            int missing=(woodOrder?wood:stone)-types.Sum(t=>stock.GetValueOrDefault(t));
            if(missing>0){
                if(dest.Editing)return false;
                price=UnitPrice(item);
                count=(int)Math.Min(Math.Min(count,missing),dest.Parcel.Account.Balance/price);
                if(count==0)return false;
            }
        }
        if(!Credit(stock,item,count))return false;
        Debit(bin,item,count);
        if(price>0){
            var account=dest.Parcel.Account;
            int cost=price*count;
            dest.Parcel.Account=account with{Purchases=account.Purchases+cost};
            Sale(source,cost);
        }
        return true;
    }
}
