using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// A single reservation per settlement. Store both walks so loading in the
// middle of a conversation never restarts the timer or pays for a second meal.
public sealed record TableVisit(Guid West,Guid East,Cell Table,Cell[] Left,Cell[] Right,bool Meal)
{
    public int Step {get;set;}
    [JsonIgnore] public int Arrival=>Math.Max(Left.Length,Right.Length)-1;
    [JsonIgnore] public int Together=>Step-Arrival;
    public bool Includes(Guid id)=>id==West || id==East;
    public Cell Position(Guid id){
        var path=id==West?Left:Right;
        int index=Together>12?path.Length-1-(Together-12):Step;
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
    // Restrict the search to level public lanes and the two addresses.
    // Never send a resident through another household as a shortcut.
    Cell[]? TableWalk(VillageLot home,Tenant person,VillageLot venue,Cell dest,HashSet<Cell> avoid){
        Cell start=WorkerAt(home,person);
        if(start.Y!=dest.Y || !InRange(start,dest,60))return null;
        int id=person.Look+1;
        bool Clear(Cell p)=>!avoid.Contains(p) && (Lot(p) is not {} lot || lot==home || lot==venue) && Walkway(p,id);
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
            if(cost>=88)continue;
            foreach(var d in directionsToTable){
                var q=p+d;
                if(came.ContainsKey(q) || !Clear(q))continue;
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
    TableVisit? ArrangeTable(Settlement town){
        var members=Members(town).Where(l=>l.Phase==BuildPhase.Open && (!scheduled || l.Awake) && !Sheltering(l)).ToArray();
        var available=members.SelectMany(l=>l.Staff.Where(t=>Leisure(l,t)).Select(t=>(Home:l,Person:t)))
            .OrderBy(a=>a.Person.Identity==town.LastWest || a.Person.Identity==town.LastEast).Take(12).ToArray();
        if(available.Length<2)return null;
        int attempts=0;
        foreach(var venue in members.Where(l=>TableAt(l)!=null).OrderByDescending(l=>l.ShareBread)
            .ThenBy(l=>(l.Parcel.Design-VillagePlan.District) switch{12=>0,11=>1,_=>2})){
            var table=TableAt(venue)!.Value;
            if(!TableOpen(table))continue;
            bool meal=venue.ShareBread && Contents(venue.Store)?.GetValueOrDefault(Bread)>0;
            foreach(var a in available)foreach(var b in available){
                if(a.Person==b.Person || !CommonTrade(a.Person.Job,b.Person.Job) ||
                    a.Home==b.Home && a.Person.Job!=0 || a.Home.Front.X>b.Home.Front.X ||
                    !InRange(a.Home.Front,venue.Front,40) || !InRange(b.Home.Front,venue.Front,40))continue;
                if(++attempts>8)return null;
                var west=TableWalk(a.Home,a.Person,venue,table+directionsToTable[0],[]);
                if(west==null)continue;
                var east=TableWalk(b.Home,b.Person,venue,table+directionsToTable[1],[..west]);
                // A path from the west can cross the other doorway. Try
                // reserving the eastern approach first before abandoning the inn.
                if(east==null){
                    east=TableWalk(b.Home,b.Person,venue,table+directionsToTable[1],[]);
                    if(east!=null)west=TableWalk(a.Home,a.Person,venue,table+directionsToTable[0],[..east]);
                }
                if(east!=null && west!=null)return new(a.Person.Identity,b.Person.Identity,table,west,east,meal);
            }
        }
        return null;
    }
    bool Ready(Settlement town,TableVisit visit,out VillageLot? venue){
        venue=Lot(visit.Table);
        if(venue==null || venue.VillageId!=town.Id || venue.Phase!=BuildPhase.Open || Sheltering(venue) ||
           TableAt(venue)!=visit.Table || !TableOpen(visit.Table) ||
           visit.Together<12 && visit.Meal && (!venue.ShareBread || !(Contents(venue.Store)?.GetValueOrDefault(Bread)>0)))return false;
        bool Route(Guid who,Cell[] cells,int side){
            if(cells is not {Length:>=1 and <=89} || !Inside(cells[0]) || cells[^1]!=visit.Table+new Cell(side,0,0) ||
               Lot(cells[0]) is not {} home || home.VillageId!=town.Id ||
               home.Staff.Find(p=>p.Identity==who) is not {} resident || !Leisure(home,resident))return false;
            for(int i=0;i<cells.Length;i++){
                var cell=cells[i];
                if(cell.Y!=home.Front.Y || !Walkway(cell,resident.Look+1) ||
                    i>0 && !InRange(cell,cells[i-1],1))return false;
            }
            return true;
        }
        return visit.West!=visit.East && Route(visit.West,visit.Left,-1) && Route(visit.East,visit.Right,1) &&
            visit.Step>=0 && visit.Together<12+visit.Arrival;
    }
    public TableVisit? Visiting(VillageLot home,Tenant t)=>settlements.GetValueOrDefault(home.VillageId)?.Visit is {} v &&
        v.Includes(t.Identity) && t.Call==null?v:null;
    bool TableTime(int ms){
        bool changed=false;
        foreach(var town in Villages){
            if(Lot(town.Centre) is not {} centre || scheduled && !centre.Awake)continue;
            town.TableClock+=Math.Min(ms,1000);
            if(town.Visit is not {} visit){
                if(town.TableClock<60000)continue;
                town.TableClock=0;
                if(!Sheltering(centre) && Members(town).Any(l=>TableAt(l)!=null && l.Phase==BuildPhase.Open))
                    town.Visit=ArrangeTable(town);
                changed|=town.Visit!=null;
                continue;
            }
            if(town.TableClock<1000)continue;
            town.TableClock-=1000;changed=true;
            if(Sheltering(centre) || !Ready(town,visit,out var venue)){town.Visit=null;continue;}
            visit.Step++;
            if(visit.Together==12){
                if(visit.Meal)Debit(Contents(venue!.Store)!,Bread,1);
                town.LastWest=visit.West;town.LastEast=visit.East;
                town.SharedTables++;
            }
            if(visit.Together>=12+visit.Arrival)town.Visit=null;
        }
        return changed;
    }
}
