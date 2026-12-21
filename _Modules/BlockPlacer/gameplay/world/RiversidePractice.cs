namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public static double WalkFacing(VillageCall move){
        var travel=move.Trip!;
        int i=move.Elapsed/500;
        int j=Math.Min(i+1,travel.Route.Length-1);
        if(travel.Returning && move.Elapsed%500==0){j=i;i=Math.Max(0,i-1);}
        var a=travel.Route[travel.Returning?j:i];
        var b=travel.Route[travel.Returning?i:j];
        return Math.Atan2(b.X-a.X,b.Z-a.Z)*180/Math.PI;
    }
    public double OutingFacing(Cell spot,OutingKind kind,ExplorerState player){
        if(kind!=OutingKind.Tea){
            foreach(var dir in new[]{new Cell(0,0,1),new Cell(0,0,-1),new Cell(-1,0,0),new Cell(1,0,0)}){
                var near=spot+dir;
                if(kind==OutingKind.Fishing?(Block(near)==Tile.Water || Block(near+new Cell(0,-1,0))==Tile.Water):
                    Block(near) is Tile.StarQuartz or Tile.PrismCluster or Tile.PrismBase or Tile.GlowReed)
                    return Math.Atan2(dir.X,dir.Z)*180/Math.PI;
            }
        }
        var face=player.Feet-spot.Centre;
        return Math.Atan2(face.X,face.Z)*180/Math.PI;
    }
    public DrillOrder? ActiveDrill(VillageLot lot,Tenant worker,ExplorerState[] players){
        if(DrillAt(lot,worker) is not {} order)return null;
        var p=DrillSpot(lot,worker);var lane=p+new Cell(0,0,-1);
        return players.Any(player=>player.Touches(p) || player.Touches(lane))?null:order;
    }
}

public sealed record ResidentMotion(DrillOrder? Drill=null,long? Started=null,OutingKind? Trip=null,Tile Parcel=Tile.Air,
    Tile Product=Tile.Air,bool Casting=false);

public sealed partial class StockRoom
{
    sealed record Demonstration(Guid Who,Cell Direction,DrillOrder Order,long Started);
    ResidentPose PoseOf(Neighbourhood.Candidate peer){
        var pose=ResidentPose.From(peer);
        var land=world.Land;
        var person=peer.Person;
        if(person.Call is {Trip:{} trip} call){
            if(trip.Returning || call.Elapsed!=call.Travel)return pose with{Angle=Valley.WalkFacing(call)};
            if(seats[trip.Seat].Input?.Demo is {} demo && demo.Who==person.Identity){
                if(clock-demo.Started<1650 &&
                    land.PracticeFacing(peer.Home,person,world.Players,trip.Seat,demo.Direction)==demo.Direction)
                    return pose with{Angle=Math.Atan2(demo.Direction.X,demo.Direction.Z)*180/Math.PI,Motion=new(demo.Order,demo.Started)};
                seats[trip.Seat].Input!.Demo=null;
            }
            bool empty=trip.Kind==OutingKind.Fishing && !land.CanHoldRod(peer.Home,person) ||
                trip.Kind==OutingKind.Tea && land.OutingTea(peer.Home,person)==null;
            return pose with{Angle=land.OutingFacing(peer.Cell,trip.Kind,world.Players[trip.Seat]),
                Motion=empty?null:new(Trip:trip.Kind)};
        }
        if(peer.Fishing)return pose with{Motion=new(Casting:true)};
        if(peer.Home is not {} home)return pose;
        if(person.Job==12 && land.ActiveDrill(home,person,world.Players) is {} order)
            return pose with{Angle=180,Motion=new(order)};
        if(peer.Delivery!=null && land.CourierTime(home) is >=2000 and <4000 &&
            home.Deliveries?.GetValueOrDefault(person.Identity) is {} parcel)return pose with{Motion=new(Parcel:parcel.Item)};
        var product=land.ShiftProduct(home,person);
        if(product!=Tile.Air)return pose with{Motion=new(Product:product)};
        var goods=land.CounterParcelAt(home,person);
        return goods==Tile.Air?pose:pose with{Motion=new(Parcel:goods)};
    }
}
