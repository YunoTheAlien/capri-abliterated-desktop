using System.Numerics;

namespace BlockPlacer.Gameplay;

// Save the actual street, including changes in height. Going back over
// the same cells also works when a new obstruction cuts the visit short.
public sealed record EveningWalk(Cell[] Route)
{
    internal const int Rest=12000;
    public int AdviceSeat {get;init;}=-1;
    public int AtDoor {get;set;}
    public bool Returning {get;set;}
    internal bool Valid(VillageCall call){
        if(AdviceSeat is <-1 or >1 || call.Trip!=null || call.ToPlayer || Route is not {Length:>=2 and <=89} ||
            Route[0]!=call.From || !Valley.Inside(call.To) || !Returning && Route[^1]!=call.To ||
            call.Travel!=(Route.Length-1)*500 ||
            call.Elapsed<0 || call.Elapsed>call.Travel || AtDoor is <0 or >Rest ||
            !Returning && AtDoor>0 && call.Elapsed!=call.Travel)return false;
        for(int i=0;i<Route.Length;i++)
            if(!Valley.Inside(Route[i]) || i>0 && !Valley.AdjacentStep(Route[i-1],Route[i]))return false;
        return true;
    }
    internal (Vector3 Centre,double Angle,bool Fishing) Pose(int elapsed){
        int i=elapsed/500;
        if(!Returning && i==Route.Length-1)return (Route[i].Centre,0,false);
        if(Returning && elapsed%500==0)i=Math.Max(0,i-1);
        var a=Route[i];var b=Route[i+1];
        var turn=Returning?a:b;
        var from=Returning?b:a;
        return (ResidentWalk.Stride(a,b,(elapsed-i*500)/500f),
            Math.Atan2(turn.X-from.X,turn.Z-from.Z)*180/Math.PI,false);
    }
}

public sealed partial class Valley
{
    bool HomeLane(VillageLot post,VillageLot house,Cell at,int id){
        if(Lot(at) is {} plot && plot!=post && plot!=house)return false;
        var town=VillageOf(post);
        if(town.Arrival!=null && town.Manager!=null && at==town.Centre+new Cell(0,0,1))return false;
        return StreetLanding(at,id);
    }
    // Start at a real shift boundary, never during offline catch-up.
    // Spread departures across dusk and leave the last two minutes free.
    bool LeaveWork(VillageLot post,Tenant person,ExplorerState[] players){
        if(!person.Named || person.CarriesSupplies || person.Job==12 || person.Call!=null ||
           person.LastHomeDay>=MarketDay || MarketTime%Wildlife.CycleSeconds-Dusk<person.Look%16*4 ||
           MarketTime%Wildlife.CycleSeconds>=Wildlife.CycleSeconds-120 ||
           post.Grow && post.Staff[0]==person || Visiting(post,person)!=null || TalkAt(post,person)!=null ||
           EventAt(post)!=null)return false;
        foreach(var p in players)
            if(p.Outing is {} date && date.Who==person.Identity && date.Day==MarketDay)return false;
        var town=VillageOf(post);
        if(town.Lantern is {} night && (night.West==person.Identity || night.East==person.Identity))return false;
        int id=person.Look+1;
        var start=WorkerAt(post,person);
        if(TryStoryWalk(post,person,start))return true;
        if(OwnedHouse(town,person) is not {Phase:BuildPhase.Open} house || house==post || Sheltering(house))
            return person.LastHomeDay==MarketDay;
        // A blocked street gets one search per evening, even if the mill
        // runs dozens of shifts before nightfall.
        person.LastHomeDay=MarketDay;
        var route=StreetWalk(start,house.Front,id,p=>HomeLane(post,house,p,id),88);
        if(route is not {Length:>=2})return true;
        person.Call=new(start,house.Front,(route.Length-1)*500){Evening=new(route)};
        walkingOut=true;
        return true;
    }
    bool HomeOpen(VillageLot post,Tenant person,VillageCall call)=>post.Phase==BuildPhase.Open &&
        !Sheltering(post) && (call.Evening is {AdviceSeat:>=0} story
        ?person.Social?[story.AdviceSeat]?.Personal is {Choice:>=0}
        :Lot(call.To) is {Phase:BuildPhase.Open} house && house.Front==call.To &&
        house!=post && house.VillageId==post.VillageId && house.Parcel.HomeOwner==person.Identity &&
        Housing(house) && !Sheltering(house));

    void WalkHome(VillageLot post,Tenant person,VillageCall call,EveningWalk walk,int ms){
        if(!HomeOpen(post,person,call)){person.Call=null;return;}
        if(TalkAt(post,person)!=null || conversations.Any(c=>ReferenceEquals(c?.Person,person)))return;
        if(person.LastHomeDay!=MarketDay){person.Call=null;return;}
        bool story=walk.AdviceSeat>=0;
        var house=Lot(call.To);
        if(scheduled && !post.Awake && house?.Awake!=true)return;
        if(story && !walk.Returning && !StorySite(post,person,call))walk.Returning=true;
        int id=person.Look+1;
        bool Open(Cell at)=>story?OutingLane(at,id,post):HomeLane(post,house!,at,id);
        int next=Math.Clamp(call.Elapsed+(walk.Returning?-ms:ms),0,call.Travel);
        int first=Math.Min(call.Elapsed,next)/500,last=(Math.Max(call.Elapsed,next)+499)/500;
        for(int i=first;i<=last;i++){
            if(Open(walk.Route[i]) &&
                (i==first || ClearStep(walk.Route[i-1],walk.Route[i],id)))continue;
            if(!walk.Returning && call.Elapsed>0){walk.Returning=true;return;}
            // A new porch can cover part of the old approach. Keep To as
            // the owner's address, but rebuild the return leg from the last
            // safe landing. The stored route always starts at the workplace.
            var safe=walk.Route[(call.Elapsed+499)/500];
            var detour=StreetWalk(call.From,safe,id,Open,88);
            if(detour is not {Length:>=2}){person.Call=null;return;}
            int travel=(detour.Length-1)*500;
            person.Call=new(call.From,call.To,travel){
                Elapsed=travel,Evening=new(detour){Returning=true,AtDoor=walk.AtDoor,AdviceSeat=walk.AdviceSeat}
            };
            return;
        }
        if(walk.Returning && next==0){person.Call=null;return;}
        if(!walk.Returning && next==call.Travel){
            walk.AtDoor=Math.Min(EveningWalk.Rest,walk.AtDoor+call.Elapsed+ms-next);
            if(walk.AtDoor==EveningWalk.Rest){
                if(story)FinishStory(post,person,walk.AdviceSeat);
                else Practise(person,null,true);
                walk.Returning=true;
            }
        }
        call.Elapsed=next;
    }
}
