using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Only the walk belongs to the resident. The next-day booking and the
// friendship it earns belong to the explorer who made it.
public sealed partial record ResidentWalk(int Seat,long Day,OutingKind Kind,Cell[] Route)
{
    public const int SharedTime=12000;
    public const int WaitLimit=90000;
    public int Together {get;set;}
    public int Waiting {get;set;}
    public bool Returning {get;set;}
    [JsonIgnore] public bool Ready=>Together==SharedTime && !Returning;
    internal bool Valid(VillageCall call){
        if(Seat is <0 or >1 || Day<1 || !Enum.IsDefined(Kind) || Route is not {Length:>=1 and <=65} ||
            Route[0]!=call.From || Route[^1]!=call.To || call.Travel!=(Route.Length-1)*500 ||
            call.Elapsed<0 || call.Elapsed>call.Travel || Together is <0 or >SharedTime ||
            Waiting is <0 or >WaitLimit || call.ToPlayer || call.Evening!=null || !Returning && Together>0 && call.Elapsed<call.Travel)return false;
        for(int i=0;i<Route.Length;i++){
            var p=Route[i];
            if(!Valley.Inside(p))return false;
            if(i>0 && !Valley.AdjacentStep(p,Route[i-1]))return false;
        }
        return true;
    }
}

public sealed record OutingCue(int Look,OutingKind Kind,Cell? Stop=null,bool Travelling=false,int Together=0,EveningOffer? Company=null);

public sealed partial class Valley
{
    public OutingCue? OutingFor(ExplorerState player,int seat){
        if(company[seat] is {} c)return new(c.Speaker.Look,c.Visit.Watching?OutingKind.Fishing:OutingKind.Tea,
            c.Visit.Table,false,c.Elapsed,c.Offer);
        if(player.Outing is not {} plan || plan.Day!=MarketDay ||
           ResidentsAndFormer().FirstOrDefault(t=>t.Identity==plan.Who) is not {} person)return null;
        if(person.Call is {Trip:{Returning:false} walk} call &&
            walk.Seat==seat && walk.Day==plan.Day && walk.Kind==plan.Kind)
            return new(person.Look,plan.Kind,call.To,call.Elapsed<call.Travel,walk.Together);
        return new(person.Look,plan.Kind);
    }
    public static string OutingName(OutingKind kind)=>kind switch{
        OutingKind.Tea=>"Tea at home",OutingKind.Fishing=>"Fishing pier",_=>"Glowpool mine"
    };
    // The work address stays the start and return point. Tea takes place
    // at the owner's front walk even after they change jobs.
    Cell? TeaStop(VillageLot origin,Tenant person){
        var house=HomeOf(origin,person) is {Phase:BuildPhase.Open} ready?ready:origin;
        int id=person.Look+1;
        if(house.Phase!=BuildPhase.Open || Sheltering(house) || !StreetLanding(house.Front,id))return null;
        var step=StreetHeight(house.Front+new Cell(0,0,1));
        if(!ClearStep(house.Front,step,id) || !OutingLane(step,id,origin))return null;
        var town=VillageOf(house);
        if(town.Centre!=house.Front || town.Arrival==null || !town.Available.Contains(person))return step;
        // The visitor stands on the first flagstone. Meet just beyond it.
        var next=StreetHeight(step+new Cell(0,0,1));
        return ClearStep(step,next,id) && OutingLane(next,id,origin)?next:null;
    }
    bool Rendezvous(Cell p,OutingKind kind,VillageLot home,Tenant person){
        if(kind==OutingKind.Tea)return TeaStop(home,person)==p;
        if(Lot(p) is {} site && site.VillageId==home.VillageId && site.Phase==BuildPhase.Open &&
            !Sheltering(site) && InRange(site.Front,p,2)){
            int design=site.Parcel.Design;
            if(kind==OutingKind.Fishing && design is VillagePlan.Colony+7 or VillagePlan.District+9)return true;
            if(kind==OutingKind.Glowpool && design is VillagePlan.Mine or VillagePlan.Colony+11 or VillagePlan.District+13)return true;
        }
        foreach(var d in directionsToTable){
            var near=p+d;
            if(kind==OutingKind.Fishing && (Block(near+below)==Water || Block(near)==Water))return true;
            if(kind==OutingKind.Glowpool && Block(near) is StarQuartz or PrismCluster or PrismBase or GlowReed)return true;
        }
        return false;
    }
    bool OutingLane(Cell p,int id,VillageLot home){
        if(!StreetLanding(p,id))return false;
        if(Lot(p) is not {} lot || lot==home)return true;
        return lot.VillageId==home.VillageId && lot.Phase==BuildPhase.Open &&
            !Sheltering(lot) && (p.Z>=lot.Front.Z || lot.Parcel.Design is VillagePlan.Mine or
                VillagePlan.Colony+7 or VillagePlan.Colony+11 or VillagePlan.District+9 or VillagePlan.District+13);
    }
    Cell[]? FindOuting(VillageLot home,Tenant person,Cell start,OutingKind kind){
        int id=person.Look+1;
        if(!InRange(start,home.Front,48) || !OutingLane(start,id,home))return null;
        if(kind==OutingKind.Tea)return TeaStop(home,person) is {} stop?
            StreetWalk(start,stop,id,p=>OutingLane(p,id,home),64):null;
        return Excursion(home,start,id,p=>Rendezvous(p,kind,home,person));
    }
    Cell[]? Excursion(VillageLot home,Cell start,int id,Func<Cell,bool> destination){
        var queue=new Queue<(Cell At,int Steps)>();
        var seen=new Dictionary<Cell,Cell>{{start,start}};
        queue.Enqueue((start,0));
        while(queue.TryDequeue(out var row)){
            var (at,steps)=row;
            if(destination(at)){
                List<Cell> path=[at];
                while(at!=start){at=seen[at];path.Add(at);}
                path.Reverse();return path.ToArray();
            }
            if(steps>=64 || seen.Count>=3072)continue;
            foreach(var d in directionsToTable){
                var q=StreetHeight(at+d);
                if(seen.ContainsKey(q) || !OutingLane(q,id,home) || !ClearStep(at,q,id))continue;
                seen[q]=at;queue.Enqueue((q,steps+1));
                if(seen.Count>=3072)break;
            }
        }
        return null;
    }
    public string? StartOuting(VillageLot? lot,Tenant person,ExplorerState[] players,int seat){
        if(!CanTalk(lot,person,seat) || players[seat].Outing is not {} plan || plan.Day!=MarketDay ||
            plan.Who!=person.Identity)return "Let's check the day we agreed on.";
        var home=SocialVenue(lot,person);
        if(home==null || Sheltering(home))return "Let's wait until the village is safe.";
        if(person.Call!=null || Visiting(home,person)!=null)return "I'm still on my way somewhere. Try again in a moment.";
        if((lot==null?BetweenJobs(VillageOf(home),person):WorkerAt(home,person)) is not {} start)
            return "Let's clear a place to meet first.";
        if(!InRange(start,Cell.At(players[seat].Feet),32))return "Come closer to the village before we set off.";
        var path=FindOuting(home,person,start,plan.Kind);
        if(path==null)return plan.Kind switch{
            OutingKind.Fishing=>"I need a safe path to the water or a fishing wharf. I can climb one block at a time.",
            OutingKind.Glowpool=>"I need a safe path to a crystal patch or a mine entrance. I can climb one block at a time.",
            _=>"Let's clear a path to the front of the house first."
        };
        person.Call=new(start,path[^1],(path.Length-1)*500){Trip=new(seat,plan.Day,plan.Kind,path)};
        walkingOut=true;
        return null;
    }
    bool BesideOuting(ExplorerState player,Cell spot){
        Vector3 from=player.Eye(),to=spot.Centre+Vector3.UnitY*.55f;
        if(Vector3.DistanceSquared(from,to)>16)return false;
        for(int i=1;i<16;i++)if(Solid(Block(Cell.At(Vector3.Lerp(from,to,i/16f)))))return false;
        return true;
    }
    // Like Town's PracticeFacing, this is an exhibition in empty space.
    // It borrows the current meeting without advancing or spending it.
    public Cell? PracticeFacing(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,Cell? keep=null){
        if(!CanTalk(lot,person,seat) || seat>=players.Length ||
           person.Call is not {Trip:{Kind:OutingKind.Glowpool,Returning:false} walk} call ||
           call.Elapsed!=call.Travel || walk.Seat!=seat || walk.Day!=MarketDay ||
           Plans(players[seat]) is not {Kind:OutingKind.Glowpool} plan || plan.Day!=walk.Day || plan.Who!=person.Identity ||
           SocialVenue(lot,person) is not {} home || Sheltering(home) ||
           !BesideOuting(players[seat],call.To) || !OutingLane(call.To,person.Look+1,home) ||
           !Rendezvous(call.To,walk.Kind,home,person))return null;
        var spot=call.To;
        bool Occupied(Cell at){
            bool Near(Vector3 feet,float radius){
                var delta=feet-at.Centre;
                return Math.Abs(delta.Y)<2 && delta.X*delta.X+delta.Z*delta.Z<radius*radius;
            }
            if(players.Any(p=>Near(p.Feet,.85f)) || Animals.Nearby.Any(a=>a.Health>0 && Near(a.Feet,a.Form.Radius+.55f)))return true;
            foreach(var site in lots)foreach(var worker in site.Staff)
                if(!ReferenceEquals(worker,person) && WorkerAt(site,worker)==at)return true;
            foreach(var town in Villages){
                if(town.Arrival!=null && town.Centre+new Cell(0,0,1)==at)return true;
                if(town.Available.Any(other=>!ReferenceEquals(other,person) && BetweenJobs(town,other,at.Centre)==at))return true;
            }
            return false;
        }
        Cell? facing=null;
        float best=float.PositiveInfinity;
        var viewer=players[seat].Feet-spot.Centre;
        foreach(var dir in directionsToTable){
            if(keep!=null && keep!=dir)continue;
            // Prefer a side view of the blade over pointing it at the guest.
            float score=Math.Abs(viewer.X*dir.X+viewer.Z*dir.Z);
            var at=spot+dir;
            if(score>=best || !OutingLane(at,person.Look+1,home) || Occupied(at))continue;
            facing=dir;best=score;
        }
        return facing;
    }
    // Move at the same cadence as the neighbourhood view. Production and
    // catch-up remain on their own clocks and cannot advance shared time.
    bool walkingOut;
    int outingMs;
    bool AdvanceOutings(int ms,ExplorerState[] players,ExplorerState? active=null){
        bool companyChanged=AdvanceCompany(ms,players,active);
        if(!walkingOut)return companyChanged;
        outingMs+=Math.Min(ms,1000);
        if(active!=null && outingMs<250)return companyChanged;
        int elapsed=outingMs;
        outingMs=0;
        walkingOut=false;
        void Step(VillageLot? home,Tenant person){
            WalkTogether(home,person,players,active,elapsed);
            walkingOut|=person.Call?.Trip!=null;
        }
        foreach(var village in Villages)
            foreach(var t in village.Available){
                if(t.Call is {Evening:{} walk} call){
                    if(SocialVenue(null,t) is {} home)WalkHome(home,t,call,walk,elapsed);
                    else t.Call=null;
                    walkingOut|=t.Call?.Evening!=null;
                }else if(t.Call?.Trip!=null)Step(SocialVenue(null,t),t);
            }
        foreach(var site in lots)
            foreach(var t in site.Staff){
                if(t.Call is {Evening:{} walk} call){
                    WalkHome(site,t,call,walk,elapsed);
                    walkingOut|=t.Call?.Evening!=null;
                }else if(t.Call?.Trip!=null)Step(site,t);
            }
        return true;
    }
    void WalkTogether(VillageLot? home,Tenant person,ExplorerState[] players,ExplorerState? active,int ms){
        if(person.Call is not {Trip:{} walk} call)return;
        if(home==null || home.Phase!=BuildPhase.Open || Sheltering(home) || walk.Seat>=players.Length){
            person.Call=null;return;
        }
        var player=players[walk.Seat];
        if(player.Outing is not {} plan || plan.Who!=person.Identity || plan.Kind!=walk.Kind ||
            plan.Day!=walk.Day || walk.Day!=MarketDay || walk.Waiting>=ResidentWalk.WaitLimit)walk.Returning=true;
        int elapsed=Math.Min(1000,ms);
        int step=Math.Clamp(call.Elapsed+(walk.Returning?-elapsed:elapsed),0,call.Travel);
        int first=Math.Min(step,call.Elapsed)/500,last=(Math.Max(step,call.Elapsed)+499)/500;
        for(int i=first;i<=last;i++){
            if(!OutingLane(walk.Route[i],person.Look+1,home) ||
                i>first && !ClearStep(walk.Route[i-1],walk.Route[i],person.Look+1)){
                person.Call=null;return;
            }
        }
        if(walk.Returning && step==0){person.Call=null;return;}
        int standing=Math.Max(0,call.Elapsed+elapsed-call.Travel);
        call.Elapsed=step;
        if(walk.Returning || standing==0)return;
        if(!Rendezvous(call.To,walk.Kind,home,person)){walk.Returning=true;return;}
        bool near=(active==null || player==active) && BesideOuting(player,call.To);
        walk.Together=near?Math.Min(ResidentWalk.SharedTime,walk.Together+standing):0;
        walk.Waiting=near && !walk.Ready?0:Math.Min(ResidentWalk.WaitLimit,walk.Waiting+standing);
        if(walk.Waiting==ResidentWalk.WaitLimit)walk.Returning=true;
    }
}
