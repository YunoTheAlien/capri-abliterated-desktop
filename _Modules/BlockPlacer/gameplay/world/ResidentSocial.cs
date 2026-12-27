using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public enum OutingKind { Tea,Fishing,Glowpool }
public sealed record OutingMemory(long Day,int Reply);
public sealed record TownOuting(Guid Who,long Day,OutingKind Kind);
public sealed partial class ExplorerState
{
    [System.Text.Json.Serialization.JsonInclude] public TownOuting? Outing {get;internal set;}
}

public sealed partial class Valley
{
    // Lantern Lane favourites by character, not Town's different save order.
    // Berries, apples and bread stand in for herbs, tomatoes and meals.
    public static Tile Favourite(Tenant person)=>TownNames[person.Look%16] switch{
        "Anna" or "Vas"=>Berries,"Chesa"=>Bread,"Clover" or "Kora"=>Seeds,
        "Justin"=>Planks,"Kira"=>Bark,"Laura"=>IronGear,"Lee"=>RawIron,
        "Lex"=>Log,"Lucy"=>Apple,"Ren"=>IronIngot,_=>DecorLantern
    };
    bool CanVisit(VillageLot? lot,Tenant person,int seat)=>seat is 0 or 1 && (lot==null?
        person.Named && Villages.Any(v=>v.Available.Any(t=>ReferenceEquals(t,person))):
        Lot(lot.Front)==lot && lot.Phase==BuildPhase.Open && !Sheltering(lot) &&
        lot.Staff.Any(t=>ReferenceEquals(t,person)));
    bool CanTalk(VillageLot? lot,Tenant person,int seat)=>person.Named && CanVisit(lot,person,seat);
    public bool GiveFavourite(VillageLot? lot,Tenant person,ExplorerState[] players,int seat){
        if(!CanTalk(lot,person,seat) || person.GiftDay[seat]>=MarketDay)return false;
        var player=players[seat];
        Tile gift=Favourite(person);
        if(!CanHandOver(person,player,gift))return false;
        HandOver(person,player,gift);person.GiftDay[seat]=MarketDay;
        person.GainHeart(seat);
        return true;
    }
    public TownOuting? Plans(ExplorerState player)=>player.Outing is {} date && date.Day>=MarketDay?date:null;
    public bool Invite(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,OutingKind kind){
        if(!CanTalk(lot,person,seat) || Plans(players[seat])!=null || !Enum.IsDefined(kind) ||
           UntilDusk==0 && Villages.Any(v=>v.Visit is {Lantern:false} pair && pair.Includes(person.Identity)) ||
           players.Any(p=>p.Outing is {} plan && plan.Who==person.Identity && plan.Day==MarketDay+1))return false;
        players[seat].Outing=new(person.Identity,MarketDay+1,kind);
        return true;
    }
    public bool CanCastTogether(Tenant person,ExplorerState player){
        if(person.Call is not {Trip:{Ready:true,Kind:OutingKind.Fishing}} call || Storm || player.Creative ||
            player.Bag.GetValueOrDefault(FishingRod)<1 || player.Bag.GetValueOrDefault(Seeds)<1 ||
            player.Bag.GetValueOrDefault(Perch)>=100000000 ||
            player.Bag.GetValueOrDefault(FishingHook)<1 && !(person.Belongings?.GetValueOrDefault(FishingHook)>0))return false;
        foreach(var d in directionsToTable){
            var at=call.To+d;
            if(Block(at)!=Water)at+=below;
            if(Block(at)==Water && Block(at+headStep)==Air && !Warded(at,3))return true;
        }
        return false;
    }
    public GardenPot? OutingTea(VillageLot? lot,Tenant person){
        if(person.Call is not {Trip:{Returning:false,Kind:OutingKind.Tea}} call || call.Elapsed!=call.Travel ||
            SocialVenue(lot,person) is not {} home || Sheltering(home))return null;
        var town=VillageOf(home);
        return ReadyTea(town)?town.Pot:null;
    }
    public bool ResolveOuting(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,bool attend,int reply=0,
        GardenPot? tea=null){
        if(!CanTalk(lot,person,seat) || Plans(players[seat]) is not {} date)return false;
        if(attend){
            if(reply is <0 or >2 || date.Who!=person.Identity || date.Day!=MarketDay || person.Call is not {Trip:{Ready:true} walk} call ||
                walk.Seat!=seat || walk.Day!=date.Day || walk.Kind!=date.Kind || !BesideOuting(players[seat],call.To) ||
                SocialVenue(lot,person) is not {} home || Sheltering(home) || !OutingLane(call.To,person.Look+1,home) ||
                !Rendezvous(call.To,walk.Kind,home,person))return false;
            if(reply==2 && date.Kind==OutingKind.Tea){
                if(tea==null || tea!=OutingTea(lot,person))return false;
                PourTea(VillageOf(home));
            }else if(reply==2){
                var player=players[seat];
                if(!CanCastTogether(person,player))return false;
                player.Spend(Seeds);
                player.Give(Perch);
                Practise(person,ResidentSkill.Fishing);
            }
            person.Remember(seat,date,reply);
            person.GainHeart(seat);
        }
        if(ResidentsAndFormer().FirstOrDefault(t=>t.Identity==date.Who)?.Call?.Trip is {} trip && trip.Seat==seat)
            trip.Returning=true;
        players[seat].Outing=null;
        return true;
    }
    // Help uses the actual requested ingredients. Never bypass the supply
    // switch, wards, a full chest or a change of job since opening the menu.
    public (Tile Item,int Count) WorkOffer(VillageLot lot,Tenant person,ExplorerState player){
        if(!lot.Receive || Warded(lot.Store) || Contents(lot.Store) is not {} stock)return default;
        foreach(var task in WorkQueue(lot)){
            if(task.Worker!=person || task.Missing==Air)continue;
            // Match the kitchen's accepted fuels, including a player who
            // only has coal. Each offer still fits in the actual store.
            (Tile Item,int Count) Offer(Tile item){
                int count=Math.Min(4,Math.Min(player.Bag.GetValueOrDefault(item),64-stock.GetValueOrDefault(item)));
                return count>0 && CanCredit(stock,item,count)?(item,count):default;
            }
            if(task.Missing==Planks && person.Job==2){
                foreach(var fuel in OvenFuel)if(Offer(fuel) is {Count:>0} option)return option;
            }else if(person.Job==3 && lot.Smelt!=Air){
                var recipe=ExplorerState.Recipes[lot.Smelt];
                if(recipe.Tools.Contains(task.Missing) && Offer(task.Missing).Count>0)return (task.Missing,1);
                foreach(var part in recipe.Parts)
                    if(part.Choices[0]==task.Missing)
                        foreach(var material in part.Choices)
                            if(Offer(material) is {Count:>0} option)return option;
            }else if(Offer(task.Missing) is {Count:>0} needed)return needed;
        }
        return default;
    }
    public bool HelpResident(VillageLot lot,Tenant person,ExplorerState[] players,int seat,Tile item,int count){
        if(!CanTalk(lot,person,seat) || count<=0 || WorkOffer(lot,person,players[seat])!=(item,count) ||
            !Credit(Contents(lot.Store)!,item,count))return false;
        players[seat].Spend(item,count);
        return true;
    }
}
