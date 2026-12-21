using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// A single reservation per settlement. Store both walks so loading in the
// middle of a conversation never restarts the timer or pays for a second meal.
public sealed record TableVisit(Guid West,Guid East,Cell Table,Cell[] Left,Cell[] Right,bool Meal)
{
    public int Step {get;set;}
    public bool Lantern {get;init;}
    public bool Fishing {get;init;}
    public bool Watching {get;init;}
    public EveningStop? Company {get;set;}
    [JsonIgnore] public int Arrival=>Math.Max(Left.Length,Right.Length)-1;
    [JsonIgnore] public int Together=>Step-Arrival;
    public bool Includes(Guid id)=>id==West || id==East;
    public Cell Position(Guid id)=>PositionAt(id,Step);
    internal Cell PositionAt(Guid id,int step){
        var path=id==West?Left:Right;
        int index=step>Arrival+12?path.Length-1-(step-Arrival-12):step;
        return path[Math.Clamp(index,0,path.Length-1)];
    }
}

public sealed partial class Valley
{
    static readonly Cell[] directionsToTable=[new(-1,0,0),new(1,0,0),new(0,0,1),new(0,0,-1)];
    static bool TableTile(Tile t)=>t is DecorOakTable or DecorBirchTable or DecorStarTable;
    bool TableOpen(Cell table)=>TableTile(Block(table)) && (!Storm ||
        Sheltered(table+new Cell(-1,1,0)) && Sheltered(table+new Cell(1,1,0)));
    static bool Leisure(VillageLot lot,Tenant t)=>lot.Phase==BuildPhase.Open && !Sheltering(lot) &&
        t.Call==null && !(lot.Grow && lot.Staff[0]==t) && t.Job is not (8 or 10 or 11 or 12)
        && (t.Job==0 || lot.Staff.Any(other=>other!=t && other.Job==t.Job && other.Call==null));
    bool Walkway(Cell p,int identity)=>Inside(p) && CanEnter(p.X,p.Z,VisitorKind.Resident) &&
        !Warded(p,2,identity) && !OnTrack(p) && !InBelt(p) && Block(p)==Air &&
        Block(p+new Cell(0,1,0))==Air && Solid(Block(p+new Cell(0,-1,0)));
    // Restrict the search to public lanes and the two addresses.
    // Never send a resident through another household as a shortcut.
    Cell[]? TableWalk(Guest guest,VillageLot venue,Cell dest,HashSet<Cell> avoid){
        var (home,person,job)=guest;
        Cell start=job==null?home.Front:WorkerAt(home,person);
        if(!InRange(start,dest,60))return null;
        int id=person.Look+1;
        bool Clear(Cell p)=>!avoid.Contains(p) && (Lot(p) is not {} lot || lot==home || lot==venue) && StreetLanding(p,id);
        return StreetWalk(start,dest,id,Clear,88);
    }
    Cell[]? StreetWalk(Cell start,Cell dest,int id,Func<Cell,bool> Clear,int limit){
        if(!Clear(start) || !Clear(dest))return null;
        var came=new Dictionary<Cell,Cell>{{start,start}};
        var queue=new PriorityQueue<(Cell At,int Cost),int>();
        queue.Enqueue((start,0),0);
        while(came.Count<=1500 && queue.TryDequeue(out var current,out _)){
            var (p,cost)=current;
            if(p==dest){
                List<Cell> result=[p];
                while(p!=start){p=came[p];result.Add(p);}
                result.Reverse();return result.ToArray();
            }
            if(cost>=limit)continue;
            foreach(var d in directionsToTable){
                if(came.Count>=1500)break;
                var q=StreetHeight(p+d);
                if(came.ContainsKey(q) || !Clear(q) || !ClearStep(p,q,id))continue;
                came[q]=p;
                queue.Enqueue((q,cost+1),cost+1+Math.Abs(q.X-dest.X)+Math.Abs(q.Z-dest.Z));
            }
        }
        return null;
    }
    static Cell? TableAt(VillageLot lot)=>(lot.Parcel.Design-VillagePlan.District) switch{
        11=>lot.Front+new Cell(0,0,-9),12=>lot.Front+new Cell(-2,0,-12),
        0 or 2 or 4=>lot.Front+new Cell(3,0,-13),_=>null
    };
    static bool CommonTrade(int job,int other)=>job==other || job is 1 or 2 or 4 && other is 1 or 2 or 4;
    IEnumerable<Tenant> Neighbours(Settlement town)=>Members(town).SelectMany(l=>l.Staff).Concat(town.Available);
    bool PairSplit(Settlement town,Guid west,Guid east)=>
        Neighbours(town).FirstOrDefault(t=>t.Identity==west) is {} a &&
        Neighbours(town).FirstOrDefault(t=>t.Identity==east) is {} b && !a.CanSocialiseWith(b);
    // A former job has no shift to cover. Only the resident's own completed
    // house can act as a departure point and a return address for a visit.
    readonly record struct Guest(VillageLot Home,Tenant Person,int? Job);
    static Tenant? AtHome(Settlement town,VillageLot house)=>house.Parcel.HomeOwner is {} id &&
        Housing(house) && house.Phase==BuildPhase.Open && !Sheltering(house)
        ?town.Available.Find(t=>t.Named && t.Identity==id && t.Call==null):null;
    IEnumerable<Guest> Guests(Settlement town,VillageLot[] members){
        foreach(var lot in members){
            foreach(var worker in lot.Staff)
                if(Leisure(lot,worker) && TalkAt(lot,worker)==null)yield return new(lot,worker,worker.Job);
            if(AtHome(town,lot) is {} owner && !conversations.Any(t=>ReferenceEquals(t?.Person,owner)) &&
                BetweenJobs(town,owner)==lot.Front)yield return new(lot,owner,null);
        }
    }
    TableVisit? ArrangeTable(Settlement town,VillageLot? host=null){
        var members=Members(town).Where(l=>l.Phase==BuildPhase.Open && (!scheduled || l.Awake) && !Sheltering(l)).ToArray();
        var available=Guests(town,members).ToArray();
        if(available.Length<2)return null;
        int tables=8,casts=4;
        foreach(var venue in members.Where(l=>host==null?TableAt(l)!=null || l.FishingBreaks:l==host && TableAt(l)!=null)
            .OrderByDescending(l=>l.FishingBreaks).ThenByDescending(l=>l.ShareBread)
            .ThenBy(l=>(l.Parcel.Design-VillagePlan.District) switch{12=>0,11=>1,_=>2})){
            bool fishing=venue.FishingBreaks;
            var table=fishing?Jetty(venue):TableAt(venue)!.Value;
            bool watching=fishing && UntilDusk==0;
            if(fishing?(casts==0 || (watching?!CanWatch(venue):FishingIssue(venue,town)!=null)):!TableOpen(table))continue;
            bool meal=!fishing && host==null && venue.ShareBread && Contents(venue.Store)?.GetValueOrDefault(Bread)>0;
            var left=BreakSpot(table,fishing,-1);var right=BreakSpot(table,fishing,1);
            var nearby=available.Where(a=>InRange(a.Home.Front,venue.Front,40)).ToArray();
            foreach(var (i,j,_) in GuestPairs(town,nearby,fishing,host!=null,fishing?casts:tables)){
                var a=nearby[i];var b=nearby[j];
                if(fishing)casts--;else tables--;
                var west=TableWalk(a,venue,left,[]);
                if(west==null)continue;
                var east=TableWalk(b,venue,right,[..west]);
                // A path from the west can cross the other doorway. Try
                // reserving the eastern approach first before abandoning the inn.
                if(east==null){
                    east=TableWalk(b,venue,right,[]);
                    if(east!=null)west=TableWalk(a,venue,left,[..east]);
                }
                if(east!=null && west!=null)return new(a.Person.Identity,b.Person.Identity,table,west,east,meal){
                    Lantern=host!=null,Fishing=fishing,Watching=watching};
            }
            if(tables==0)break;
        }
        return null;
    }
    bool Ready(Settlement town,TableVisit visit,out VillageLot? venue){
        venue=Lot(visit.Table);
        if(venue==null || venue.VillageId!=town.Id || venue.Phase!=BuildPhase.Open || Sheltering(venue) ||
            visit.Left==null || visit.Right==null)return false;
        if(visit.Company is {} stop && (visit.Lantern || visit.Together!=12 || !stop.Valid()) ||
            visit.Watching && !visit.Fishing)return false;
        if(visit.Fishing){
            if(visit.Lantern || visit.Meal || !venue.CanFish || Jetty(venue)!=visit.Table ||
                (visit.Watching?!CanWatch(venue):visit.Together<12 && FishingIssue(venue,town)!=null))return false;
        }else if(TableAt(venue)!=visit.Table || !TableOpen(visit.Table) ||
           visit.Together<12 && visit.Meal && (!venue.ShareBread || !(Contents(venue.Store)?.GetValueOrDefault(Bread)>0)))return false;
        if(visit.Lantern && (visit.Meal || EventAt(venue) is not {} night || !HasGuests(town,night) ||
            !VenueClear(venue) || night.Pattern==0 && !Supplied(venue)))return false;
        var address=venue;
        bool Route(Guid who,Cell[] cells,int side){
            if(cells is not {Length:>=1 and <=89} || !Inside(cells[0]) || cells[^1]!=BreakSpot(visit.Table,visit.Fishing,side) ||
               Lot(cells[0]) is not {} home || home.VillageId!=town.Id)return false;
            var resident=home.Staff.Find(p=>p.Identity==who);
            if(resident!=null){
                if(!Leisure(home,resident))return false;
            }else{
                resident=AtHome(town,home);
                if(resident==null || resident.Identity!=who || cells[0]!=home.Front)return false;
            }
            for(int i=0;i<cells.Length;i++){
                var cell=cells[i];
                if(!StreetLanding(cell,resident.Look+1) ||
                    Lot(cell) is {} lot && lot!=home && lot!=address ||
                    i>0 && !ClearStep(cells[i-1],cell,resident.Look+1))return false;
            }
            return true;
        }
        return visit.West!=visit.East && !PairSplit(town,visit.West,visit.East) &&
            Route(visit.West,visit.Left,-1) && Route(visit.East,visit.Right,1) &&
            visit.Step>=0 && visit.Together<12+visit.Arrival;
    }
    public TableVisit? Visiting(VillageLot home,Tenant t)=>settlements.GetValueOrDefault(home.VillageId)?.Visit is {} v &&
        v.Includes(t.Identity) && t.Call==null?v:null;
    public (System.Numerics.Vector3 Centre,double Angle,bool Fishing)? VisitPose(VillageLot? home,Tenant person,Settlement? town=null){
        if(person.Call is {Evening:{} walk} call && (home==null || !Sheltering(home))){
            if(home!=null && TalkAt(home,person) is {OnRoute:{} feet} stop)return (feet,stop.Angle,false);
            var pose=walk.Pose(call.Elapsed);
            if(walk.AdviceSeat>=0 && !walk.Returning && call.Elapsed==call.Travel &&
                person.Social?[walk.AdviceSeat]?.Personal is {} plan &&
                StoryFork.For(person.Look).Pick(plan.Choice).Fishing && CanHoldRod(home,person)){
                foreach(var d in directionsToTable)if(Block(call.To+d+below)==Tile.Water || Block(call.To+d)==Tile.Water)
                    return (pose.Centre,Math.Atan2(d.X,d.Z)*180/Math.PI,true);
            }
            return pose;
        }
        if(home!=null){
            if(Sheltering(home))return null;
            town=settlements.GetValueOrDefault(home.VillageId);
        }
        if(person.Call!=null || town?.Visit is not {} visit || !visit.Includes(person.Identity))return null;
        var a=visit.Position(person.Identity);
        var b=visit.Company==null?visit.PositionAt(person.Identity,visit.Step+1):a;
        if(a==b)return (a.Centre,visit.Fishing?-90:person.Identity==visit.West?90:-90,
            visit.Fishing && !visit.Watching && visit.Together is >=0 and <12);
        float progress=Math.Min(1,(town.TableClock+interval)/1000f);
        return (ResidentWalk.Stride(a,b,progress),Math.Atan2(b.X-a.X,b.Z-a.Z)*180/Math.PI,false);
    }
    static void EndVisit(Settlement town){
        if(town.Visit is {Lantern:true} && town.Lantern is {Pattern:0})town.Lantern=null;
        town.Visit=null;
    }
    bool TableTime(int ms){
        bool changed=false;
        foreach(var town in Villages){
            if(town.Lantern!=null)changed|=CheckMarket(town);
            if(Lot(town.Centre) is not {} centre || scheduled && !centre.Awake)continue;
            town.TableClock+=Math.Min(ms,1000);
            if(town.Visit is not {} visit){
                if(town.Lantern is {Pattern:0} pending && Lot(pending.Front) is {} market){
                    if(town.TableClock>=10000){
                        town.TableClock=0;
                        if(!VenueClear(market)){ClearMarket(town);changed=true;continue;}
                        var before=(pending.West,pending.East);
                        InviteGuests(town,market,pending);
                        changed|=town.Visit!=null || before!=(pending.West,pending.East);
                    }
                    continue;
                }
                if(town.TableClock<60000)continue;
                town.TableClock=0;
                if(!Sheltering(centre) && Members(town).Any(l=>(TableAt(l)!=null || l.FishingBreaks) && l.Phase==BuildPhase.Open))
                    town.Visit=ArrangeTable(town);
                changed|=town.Visit!=null;
                continue;
            }
            if(town.TableClock<1000)continue;
            town.TableClock-=1000;changed=true;
            if(Sheltering(centre) || !Ready(town,visit,out var venue)){EndVisit(town);continue;}
            if(visit.Lantern && visit.Together==0)continue;
            if(visit.Company is {} stop){
                if(stop.Day==MarketDay && --stop.Left>0)continue;
                visit.Company=null;
            }
            visit.Step++;
            if(!visit.Lantern && visit.Together==12){
                if(visit.Meal)Debit(Contents(venue!.Store)!,Bread,1);
                if(visit.Fishing && !visit.Watching){
                    var bin=Contents(venue!.Store)!;
                    Debit(bin,Seeds,1);Credit(bin,Perch,1);
                    town.LastFishingDay=MarketDay;
                }else if(!visit.Watching)town.SharedTables++;
                RememberPair(town,visit,visit.Watching?SharedMoment.Trout:visit.Fishing?SharedMoment.Fishing:
                    visit.Meal?SharedMoment.Bread:SharedMoment.Table);
                OfferCompany(town,visit);
            }
            if(visit.Together>=12+visit.Arrival)town.Visit=null;
        }
        return changed;
    }
}
