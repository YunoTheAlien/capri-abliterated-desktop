using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Both wharf plans share the same west deck. The middle cell anchors
    // the booking. Leave one empty space between the two casting lanes.
    static Cell Jetty(VillageLot port)=>port.Front+new Cell(-6,0,-6);
    static Cell BreakSpot(Cell anchor,bool fishing,int side)=>
        anchor+(fishing?new Cell(0,0,-side):new Cell(side,0,0));

    public bool SetFishingBreaks(VillageLot port,int seat,bool enabled){
        if(!Manages(port,seat) || !port.CanFish || port.Phase!=BuildPhase.Open ||
            port.FishingBreaks==enabled)return false;
        port.FishingBreaks=enabled;
        var town=VillageOf(port);
        if(!enabled && town.Visit is {Fishing:true} v && (v.Watching || v.Together<12) && v.Table==Jetty(port))EndVisit(town);
        return true;
    }

    bool CastingLanes(VillageLot port){
        var dock=Jetty(port);
        for(int side=-1;side<=1;side+=2){
            var at=BreakSpot(dock,true,side);
            var water=at+new Cell(-1,-1,0);
            if(!StreetLanding(at,0) || Block(water)!=Water || !HeadSpace(water+headStep) ||
                !HeadSpace(water+headStep+headStep) || Warded(water,3))return false;
        }
        return true;
    }
    bool CanWatch(VillageLot port)=>port.CanFish && port.FishingBreaks && !Storm && UntilDusk==0 && CastingLanes(port);
    string? FishingIssue(VillageLot port,Settlement town){
        if(!port.CanFish || !port.FishingBreaks || port.Phase!=BuildPhase.Open || Sheltering(port))return "Fishing closed";
        if(town.LastFishingDay==MarketDay)return "Catch landed today";
        if(Storm || UntilDusk==0)return "Waiting for a clear day";
        if(Warded(port.Store) || Contents(port.Store) is not {} bin)return "Check the wharf chest";
        if(bin.GetValueOrDefault(FishingRod)<2)return "Store two fishing rods here";
        if(bin.GetValueOrDefault(Seeds)<1)return "Needs one wheat seed for bait";
        if(!CanCredit(bin,Perch,1))return "Make room for a perch";
        return CastingLanes(port)?null:"Clear the west deck and water";
    }

    public string FishingStatus(VillageLot port){
        var town=VillageOf(port);
        if(!port.FishingBreaks)return "Two reusable rods · One seed per catch";
        if(town.Visit is {Watching:true} watch && watch.Table==Jetty(port))
            return watch.Together<0?"Walking to the wharf":watch.Company!=null || watch.Together<12?"Counting trout":"Returning home";
        if(FishingIssue(port,town) is {} issue)return issue;
        return town.Visit is {Fishing:true} visit && visit.Table==Jetty(port)?
            visit.Together<0?"Walking to the wharf":$"Fishing together   {visit.Together} / 12 s":
            "Waiting for two free residents";
    }
    public string? BreakPartner(VillageLot home,Tenant worker){
        if(Visiting(home,worker) is not {} v)return null;
        Guid other=v.West==worker.Identity?v.East:v.West;
        foreach(var friend in Neighbours(VillageOf(home)))
            if(friend.Identity==other && friend.CanSocialiseWith(worker))return friend.Name;
        return null;
    }
}
