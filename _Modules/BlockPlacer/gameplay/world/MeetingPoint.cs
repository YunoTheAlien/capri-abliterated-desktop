using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Use the same spot for rendering, targeting, the roster and the first
    // step of an outing. Never move a settled owner around a blocked door.
    public Cell? BetweenJobs(Settlement town,Tenant person,Vector3? observer=null){
        if(!person.Named || !town.Available.Any(t=>ReferenceEquals(t,person)))return null;
        if(person.Call is {} call)return call.Position;
        if(town.Visit is {} visit && visit.Includes(person.Identity))return visit.Position(person.Identity);
        if(OwnedHouse(town,person) is {Phase:BuildPhase.Open} home){
            if(Sheltering(home) || home.Staff.Any(t=>WorkerAt(home,t)==home.Front))return null;
            return home.Front;
        }
        // A village can outlive its last packed building. Its recorded centre
        // is still the reference for a replacement home and a new settlement.
        if(observer is {} eye && Vector3.DistanceSquared(eye,town.Centre.Centre)>44*44)return null;
        if(Lot(town.Centre) is {} centre && (centre.VillageId!=town.Id || Sheltering(centre)))return null;
        // The middle stays free for arrivals. Give each of the 16 Town
        // identities its own street positions, independent of roster order.
        int index=person.Look%16,side=index%2==0?-1:1;
        int x=side*(1+index%8/2*2),z=1+index/8*2;
        ReadOnlySpan<int> rows=[z,z+1,z+4,z+5];
        foreach(int row in rows)
        for(int offset=0;offset<2;offset++){
            var target=town.Centre+new Cell(x+side*offset,0,row);
            var at=StreetHeight(target);
            if(Lot(at)!=null || !StreetLanding(at,person.Look+1))continue;
            if(town.Available.Any(t=>t.Call is {} c && (c.Position==at || c.To==at)))continue;
            if(Members(town).Any(l=>l.Staff.Any(t=>t.Call is {} c && (c.Position==at || c.To==at))))continue;
            return at;
        }
        return null;
    }

    // A home under construction is an address, but cannot host a meeting.
    VillageLot? SocialVenue(VillageLot? post,Tenant person){
        if(post!=null)return post;
        if(HomeOf(null,person) is {Phase:BuildPhase.Open} home)return home;
        if(ResidentTown(person.Identity) is not {} town || Lot(town.Centre) is not {} centre ||
           centre.VillageId!=town.Id || centre.Phase!=BuildPhase.Open)return null;
        return centre;
    }
}
