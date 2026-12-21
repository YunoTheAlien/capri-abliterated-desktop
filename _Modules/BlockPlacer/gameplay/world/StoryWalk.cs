using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    static bool ValidStoryWalk(Tenant person,EveningWalk walk)=>walk.AdviceSeat<0 ||
        person.Social?[walk.AdviceSeat]?.Personal is {Choice:>=0} plan && plan.Planned<person.LastHomeDay &&
        (plan.Done<0 || plan.Done==person.LastHomeDay);
    bool CanConfide(VillageLot? post,Tenant person,int seat,int rapport,int stress)=>
        person.Hearts[seat]>=4 && rapport>=0 && stress<4 &&
        (SocialVenue(post,person) is not {} venue || EventAt(venue)==null);

    AdviceStage AdviceAt(VillageLot? post,Tenant person,int seat,int rapport,int stress){
        if(person.Social?[seat]?.Personal is not {Told:false} story || story.Heard>=MarketDay ||
            !CanConfide(post,person,seat,rapport,stress))return AdviceStage.None;
        if(story.Choice<0)return AdviceStage.Question;
        if(story.Done>=0)return story.Shared?AdviceStage.Shared:AdviceStage.Result;
        if(person.Call is {Evening:{Returning:false} walk} call && walk.AdviceSeat==seat &&
            person.LastHomeDay==MarketDay && SocialVenue(post,person) is {} home && StorySite(home,person,call)){
            if(call.Elapsed==call.Travel)return AdviceStage.Join;
            return AdviceStage.Walking;
        }
        return AdviceStage.Planned;
    }

    // A personal evening is a visit, not a production shift. Earlier suggestions
    // have priority. If a route disappears the same suggestion can run another day.
    bool TryStoryWalk(VillageLot home,Tenant person,Cell start){
        if(person.Social==null || person.Practice?.StressAt(MarketDay)>=5 ||
            !OutingLane(start,person.Look+1,home))return false;
        var plans=Enumerable.Range(0,2).Where(i=>person.Social[i]?.Personal is {Done:-1,Choice:>=0} story &&
            story.Planned<MarketDay).OrderBy(i=>person.Social[i]!.Personal!.Planned);
        HashSet<Cell>? reserved=null;
        foreach(int seat in plans){
            person.LastHomeDay=MarketDay;
            var idea=StoryFork.For(person.Look).Pick(person.Social[seat]!.Personal!.Choice);
            if(Storm && idea.Interest!=1 || StoryIssue(home,person,idea,out _)!=null)continue;
            reserved??=ResidentsAndFormer().Where(t=>t.Call?.Evening is {Returning:false,AdviceSeat:>=0})
                .Select(t=>t.Call!.To).ToHashSet();
            var route=Excursion(home,start,person.Look+1,p=>p!=start && !reserved.Contains(p) && StoryStop(home,p,idea));
            if(route==null)continue;
            person.Call=new(start,route[^1],(route.Length-1)*500){Evening=new(route){AdviceSeat=seat}};
            walkingOut=true;
            return true;
        }
        return false;
    }

    bool StorySite(VillageLot home,Tenant person,VillageCall call){
        if(call.Evening is not {AdviceSeat:0 or 1} walk ||
            person.Social?[walk.AdviceSeat]?.Personal is not {Choice:>=0} story ||
            !OutingLane(call.To,person.Look+1,home))return false;
        var idea=StoryFork.For(person.Look).Pick(story.Choice);
        return (idea.Interest==1 || !Storm) && EventAt(home)==null && StoryStop(home,call.To,idea) &&
            StoryIssue(home,person,idea,out _)==null;
    }

    bool StoryStop(VillageLot home,Cell at,Idea idea){
        // Use the actual door of the matching local business, or a feature
        // still present at the edge of a safe standing cell in the live world.
        var site=Lot(at);
        int design=site!=null && site.Front==at && site.VillageId==home.VillageId &&
            site.Phase==BuildPhase.Open && !Sheltering(site)?site.Parcel.Design:-1;
        const int c=VillagePlan.Colony,d=VillagePlan.District;
        if(idea.Stop is "coffee1" or "coffee2" or "foyer")return design is 2 or c+10 or d+12;
        if(idea.Stop=="square")return design is 5 or c+9 or c+18 or d+11 or d+20 ||
            at==VillageOf(home).Centre && VillageOf(home).Arrival==null;
        if(idea.Stop=="tackle")return design is c+7 or d+9;
        if(idea.Stop=="quarry")return design is 6 or VillagePlan.Quarry or VillagePlan.Mine or c+6 or c+11 or d+8 or d+13;
        if(idea.Stop is "fruit" or "orchard" && design is 1 or c+17 or d+19)return true;
        if(idea.Stop=="ridge")return at.Y>=home.Front.Y+3 && Block(at+below) is Grass or Dirt or Stone or Gravel;
        foreach(var direction in directionsToTable){
            var near=at+direction;
            if(idea.Stop is "fruit" or "orchard"){
                if(Block(near) is BerryBush or RipeBush || Block(near+headStep) is Leaves or Aspen)return true;
            }else if(idea.Interest==4){
                if(Block(near) is not (Log or Birch) || Block(at+below) is not (Grass or Dirt))continue;
                for(int h=1;h<=6;h++)
                    if(Block(near+new Cell(0,h,0)) is Leaves or Aspen)return true;
            }else{
                var water=Block(near)==Water?near:near+below;
                if(Block(water)!=Water || Block(water+headStep)!=Air)continue;
                if(idea.Stop is "fish1" or "fish2"){
                    var far=water+direction;
                    if(Block(far)!=Water || Block(far+headStep)!=Air || Warded(water,3) || Warded(far,3))continue;
                }
                return true;
            }
        }
        return false;
    }

    void RestAfterStory(Tenant person){
        if(person.Practice is {} practice)practice.Stress=Math.Max(0,practice.StressAt(MarketDay)-1);
        if(person.Practice!=null)person.Practice.Day=MarketDay;
    }
    void FinishStory(VillageLot home,Tenant person,int seat){
        if(person.Social?[seat] is not {Personal:{Done:-1} story} memory ||
            !SettleStory(home,person,StoryFork.For(person.Look).Pick(story.Choice)))return;
        int rapport=memory.Rapport-Math.Sign(memory.Rapport)*(int)Math.Clamp(MarketDay-memory.Day,0,Math.Abs(memory.Rapport));
        person.Social[seat]=memory with{Personal=story with{Done=MarketDay},Day=MarketDay,Rapport=rapport};
    }
}
