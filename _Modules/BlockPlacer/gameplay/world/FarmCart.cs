using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// DiveTown starts with four seed bundles, two lunches and three herb bundles.
// Both explorers share one cart in this village. Restocking never moves a
// player's planting or changes a crop in the terrain.
public enum CartLine { None, Seed, Meal, Herb }
public sealed record FarmCart(int Seed=4,int Meal=2,int Herb=3,long SeedDay=-1,long MealDay=-1,long HerbDay=-1)
{
    internal const int Limit=100000000;
    internal bool Valid()=>Seed is >=0 and <=Limit && Meal is >=0 and <=Limit && Herb is >=0 and <=Limit &&
        SeedDay>=-1 && MealDay>=-1 && HerbDay>=-1;
    internal int Stock(CartLine line)=>line switch{
        CartLine.Seed=>Seed,CartLine.Meal=>Meal,CartLine.Herb=>Herb,_=>-1
    };
    internal FarmCart Change(CartLine line,int amount)=>line switch{
        CartLine.Seed=>this with{Seed=Seed+amount},CartLine.Meal=>this with{Meal=Meal+amount},
        CartLine.Herb=>this with{Herb=Herb+amount},_=>this
    };
    internal FarmCart? Delivery(CartLine line,long day,bool shelf=false)=>line switch{
        CartLine.Seed when Seed<(shelf?10:6) && SeedDay<day=>this with{Seed=Seed+1,SeedDay=day},
        CartLine.Meal when Meal<6 && MealDay<day=>this with{Meal=Meal+1,MealDay=day},
        CartLine.Herb when Herb<6 && HerbDay<day=>this with{Herb=Herb+3,HerbDay=day},
        _=>null
    };
}

// Include only the two regular offers at this counter. The third slot uses
// the explorer's own completed requests, even when it also contains bread.
public sealed record CropOffer(int Carrots,int Potatoes,int Fruit,int First,int Second)
{
    public const int Price=3;
    internal bool Valid(TownShop shop)=>Carrots is >=0 and <=FarmCart.Limit && Potatoes is >=0 and <=FarmCart.Limit &&
        Fruit is >=0 and <=FarmCart.Limit && ValidStock(shop.Supply(0),First) && ValidStock(shop.Supply(1),Second);
    static bool ValidStock(CartLine line,int stock)=>line==CartLine.None?stock==-1:stock is >=0 and <=FarmCart.Limit;
    public int Held(Tile item)=>item switch{Carrot=>Carrots,Potato=>Potatoes,Berries=>Fruit,_=>0};
    public int Stock(int slot)=>slot switch{0=>First,1=>Second,_=>-1};
    public static Tile Crop(CounterAction action)=>action switch{
        CounterAction.SellCarrot=>Carrot,CounterAction.SellPotato=>Potato,CounterAction.SellBerries=>Berries,_=>Air
    };
}

public sealed partial class Valley
{
    // The inn can receive the same village supplies without a second
    // market. A visit to either counter uses the same daily allowance.
    CartLine CartSupply(VillageLot lot,Tenant worker,int slot){
        if(worker.Job==5 && TownShop.For(worker.Look) is {} shop)return shop.Supply(slot);
        if(slot!=0 || !worker.Named || worker.Job is not (2 or 5) ||
            !BenchClear(lot) || WorkWarded(lot,worker.Look+1))return CartLine.None;
        return TownNames[worker.Look%16] switch{
            "Fiona"=>CartLine.Meal,"Kira"=>CartLine.Herb,_=>CartLine.None
        };
    }

    // Use a spare courier shift after construction, kitchen and warehouse
    // orders. Only a working field with pickup enabled can supply the cart.
    bool SupplyCart(VillageLot home,Tenant worker,VillageLot[] stops){
        var village=VillageOf(home);
        int id=worker.Look+1;
        foreach(var dest in stops){
            if(!dest.Receive || dest.Phase!=BuildPhase.Open || Sheltering(dest) || Warded(dest.Store,1,id))continue;
            foreach(var trader in dest.Staff){
                if(trader.Job is not (2 or 5) || !trader.Named || AwayFromWork(dest,trader)!=null)continue;
                for(int slot=0;slot<2;slot++){
                    var line=CartSupply(dest,trader,slot);
                    if(village.Cart.Delivery(line,MarketDay,trader.ShopShelf==DecorOakBookcase && ShelfRoom(dest)) is not {} filled)continue;
                    Tile item=line switch{CartLine.Seed=>Carrot,CartLine.Meal=>Potato,_=>Berries};
                    foreach(var src in stops){
                        if(src==dest || src.Phase!=BuildPhase.Open || !src.Pickup || Sheltering(src) ||
                            src.FieldSeed==Air || !src.Staff.Any(t=>t.Job==1) || Contents(src.Store) is not {} bin ||
                            Spare(src,item,bin)<1 || !SafeTrip(home.Front,src.Front,id) ||
                            !SafeTrip(src.Front,dest.Front,id) || !SafeTrip(dest.Front,home.Front,id) ||
                            Warded(src.Store,1,id))continue;
                        Debit(bin,item,1);
                        village.Cart=filled;
                        RecordRun(home,worker,src,dest,item,1);
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
