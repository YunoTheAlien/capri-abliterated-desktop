using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Solo rendering and the host use identical crowd selection and sight lines.
// A caller owns its scratch list until the next scan.
public sealed class Neighbourhood(Valley land)
{
    public readonly record struct Candidate(Tenant Person,Cell Cell,double Angle,VillageLot? Home,Settlement? Town,float Distance,int Order,Vector3? Delivery){
        public Vector3? VisitCentre {get;init;}
        public bool Fishing {get;init;}
        public Vector3 Centre=>Person.Call is {Trip:{} travel} move && move.Elapsed!=move.Travel?
            travel.CentreAt(move.Elapsed):VisitCentre??Delivery??Cell.Centre;
    }
    readonly List<Candidate> candidates=[];
    public IReadOnlyList<Candidate> Scan(ExplorerState player){
        candidates.Clear();
        Guid? expected=land.Plans(player) is {} plan && plan.Day==land.MarketDay?plan.Who:null;
        void Consider(Tenant person,Cell cell,double angle,VillageLot? home,Settlement? town){
            float distance=Vector3.DistanceSquared(player.Feet,cell.Centre);
            Vector3? delivery=null;
            var talking=home==null?null:land.TalkAt(home,person);
            if(talking!=null){
                angle=talking.Angle;delivery=talking.OnRoute;
            }else if(distance<=40*40 && home!=null && person.CarriesSupplies && land.CourierPose(home,person) is {} trip){
                angle=trip.Angle;delivery=trip.Centre;
                cell=Cell.At(trip.Centre);
                distance=Vector3.DistanceSquared(player.Feet,trip.Centre);
            }
            if(distance>32*32)return;
            var visit=land.VisitPose(home,person,town);
            candidates.Add(new(person,cell,visit?.Angle??angle,home,town,talking!=null?-2:person.Identity==expected?-1:distance,candidates.Count,delivery){
                VisitCentre=visit?.Centre,Fishing=visit?.Fishing==true});
        }
        var lots=land.Lots;
        for(int i=0;i<lots.Count;i++){
            var lot=lots[i];
            // The furthest ordinary shift position is a drill lane ten
            // blocks from the front. Calls, visits and couriers can leave
            // the building entirely, so use their actual positions.
            float frontDistance=Vector3.DistanceSquared(player.Feet,lot.Front.Centre);
            foreach(var person in lot.Staff){
                if(frontDistance>(person.Job==12?42*42:38*38) && person.Call==null &&
                    !person.CarriesSupplies && land.Visiting(lot,person)==null)continue;
                double facing=person.Call!=null || lot.WorkTime<3000?0:180;
                var position=land.WorkerAt(lot,person);
                if(person.Job==1 && lot.FieldSeed!=Air && person.Call==null && position.Z>lot.Front.Z &&
                    lot.WorkTime is >=2400 and <=3600)facing=lot.Bed%2==0?-90:90;
                Consider(person,position,facing,lot,null);
            }
        }
        foreach(var town in land.Villages){
            foreach(var person in town.Available){
                if(person.Call is {Trip:not null} call)Consider(person,call.Position,0,null,town);
                else if(land.BetweenJobs(town,person,player.Feet) is {} spot)
                    Consider(person,spot,0,null,town);
            }
            if(town.Arrival is {} guest && town.Manager!=null)Consider(guest,town.Centre+new Cell(0,0,1),0,null,town);
        }
        // Keep today's meeting in view. Nearby residents then get first
        // choice of the remaining slots, with stable ties along a street.
        candidates.Sort(static (a,b)=>a.Distance==b.Distance?a.Order.CompareTo(b.Order):a.Distance.CompareTo(b.Distance));
        int count=0;
        for(int i=0;i<candidates.Count && count<16;i++){
            var item=candidates[i];
            var cell=item.Cell;
            if(land.Warded(cell,2,item.Person.Look+1) || Valley.Solid(land.Block(cell)) ||
               Valley.Solid(land.Block(cell+new Cell(0,1,0))) || item.Delivery==null && !Valley.Solid(land.Block(cell+new Cell(0,-1,0))))continue;
            candidates[count++]=item;
        }
        candidates.RemoveRange(count,candidates.Count-count);
        return candidates;
    }

    public static bool Available(Valley land,Tenant person,Vector3 centre,VillageLot? lot,Settlement? village,int seat){
        if(lot is {} home){
            if(home.Phase!=BuildPhase.Open || Valley.Sheltering(home) ||
                !home.Staff.Any(t=>ReferenceEquals(t,person)))return false;
        }else if(village is not {} town)return false;
        else if(ReferenceEquals(town.Arrival,person)){
            if(!town.ManagedBy(seat))return false;
        }else{
            if(!town.Available.Any(t=>ReferenceEquals(t,person)))return false;
            if(person.Call?.Trip is {} walk){
                if(walk.Returning || walk.Seat!=seat)return false;
            }else if((land.VisitPose(null,person,town)?.Centre??land.BetweenJobs(town,person)?.Centre)!=centre)return false;
        }
        return true;
    }

    public static bool Aimed(Vector3 eye,Vector3 aim,Vector3 centre,ref float limit){
        var offset=centre+Vector3.UnitY*.45f-eye;
        float distance=Vector3.Dot(offset,aim);
        if(distance<=0 || distance>=limit)return false;
        var gap=offset-aim*distance;
        if(gap.X*gap.X+gap.Z*gap.Z>.38f*.38f || Math.Abs(gap.Y)>.85f)return false;
        limit=distance;return true;
    }
}
