using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // One authority for both favourite gifts and supplies. Only ordinary stack
    // goods can change hands here. Fitted rods stay in the local chest.
    static bool CanHandOver(Tenant person,ExplorerState player,Tile item)=>
        item!=Air && player.Bag.GetValueOrDefault(item)>0 &&
        (person.Belongings?.GetValueOrDefault(item)??0)<100000000;
    static void HandOver(Tenant person,ExplorerState player,Tile item){
        player.Spend(item);
        var bag=person.Belongings??=[];
        bag[item]=bag.GetValueOrDefault(item)+1;
    }

    public bool CanHoldRod(VillageLot? post,Tenant person){
        if(SocialVenue(post,person) is not {} home || Warded(home.Store) || Contents(home.Store) is not {} bin)return false;
        return bin.GetValueOrDefault(FishingRod)>0 &&
            (bin.GetValueOrDefault(FishingHook)>0 || person.Belongings?.GetValueOrDefault(FishingHook)>0);
    }

    // Recompute on approach, on arrival and at payment. Never reserve a copy
    // of an item in the dialogue or trust the guest's choice of item.
    string? StoryIssue(VillageLot? post,Tenant person,Idea idea,out Tile need){
        need=Air;
        if(!idea.Tea && idea.Material==Air && idea.Product==Air)return null;
        var home=SocialVenue(post,person);
        if(home==null || Sheltering(home))return "I need somewhere to work first.";
        if(idea.Tea)return ReadyTea(VillageOf(home))
            ?null:"We’ll need a cup of tea ready in the village pot.";
        var bin=Warded(home.Store)?null:Contents(home.Store);
        bool Have(Tile item)=>person.Belongings?.GetValueOrDefault(item)>0 || bin?.GetValueOrDefault(item)>0;
        if(idea.Fishing && !Have(FishingHook)){
            need=FishingHook;
            return "I need a fishing hook. You can carve one from bone at a stone spot.";
        }
        if(idea.Material!=Air && !Have(idea.Material)){
            need=idea.Material;
            return need==Seeds && idea.Fishing?"I need a wheat seed for bait.":
                "I still need "+AnimalFood.Label(need).ToLowerInvariant()+".";
        }
        if(idea.Product==Air)return null;
        if(bin==null)return "I can’t get to my chest.";
        if(idea.Fishing && bin.GetValueOrDefault(FishingRod)<1)return "Could you leave a fishing rod in my chest?";
        return CanCredit(bin,idea.Product,1)?null:"Could you make room in my chest?";
    }

    bool SettleStory(VillageLot home,Tenant person,Idea idea){
        if(StoryIssue(home,person,idea,out _)!=null)return false;
        if(idea.Tea)PourTea(VillageOf(home));
        if(idea.Material!=Air){
            var source=person.Belongings is {} bag && bag.GetValueOrDefault(idea.Material)>0?bag:Contents(home.Store)!;
            Debit(source,idea.Material,1);
        }
        if(idea.Product!=Air){
            Credit(Contents(home.Store)!,idea.Product,1);
            Practise(person,idea.Fishing?ResidentSkill.Fishing:ResidentSkill.Crafting);
        }
        RestAfterStory(person);
        return true;
    }
}
