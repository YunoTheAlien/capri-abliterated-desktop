using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// One rigid car. X points towards the cab. The rolling frame is supplied by
// the locomotive and the blocks above it come from a saved structure.
public sealed record TrainBody(StructurePrint Plan,int Length,int Rear,int Front)
{
    public const int MaxLength=10;
    public bool Valid(){
        if(Plan==null || !Plan.Valid() || Length is <4 or >MaxLength ||
            Rear<0 || Rear>=Length || Front<0 || Front>=Length || Rear>Front-2)return false;
        var size=Plan.Size(0);
        return size.X<=Length && size.Z<=3 && size.Y<=3;
    }
    public Dictionary<Tile,int> ChangesFrom(TrainBody? previous){
        var bill=Plan.Blocks.GroupBy(b=>b.Kind).ToDictionary(g=>g.Key,g=>g.Count());
        if(previous!=null)foreach(var block in previous.Plan.Blocks)
            bill[block.Kind]=bill.GetValueOrDefault(block.Kind)-1;
        return bill;
    }
    public float Axle(int index)=>index+.5f-Length*.5f;
}

public sealed record PackedVehicle(Valley.TrainKit Kit,double Fuel,bool Off,TrainBody? Body,Valley.FuelStack? Reserve=null,string? VehicleName=null)
{
    internal bool Valid(Tile item)=>Valley.ValidLabel(VehicleName) && Fuel>=0 && Fuel<=Valley.MaxTrainRange && (Reserve==null || Reserve.Valid(Fuel)) && Kit!=null &&
        (item==PackedCart?Kit==new Valley.TrainKit() && Body==null:
         item==PackedTrain && Kit.Valid() && (Body==null || Body.Valid()));
}

public sealed partial class Valley
{
    public sealed partial class Route
    {
        public bool Vacant {get;internal set;}
        public string? VehicleName {get;internal set;}
        public bool StoredEngine=>Stabled && Locomotive;
        internal int BareKits;
        public TrainBody? Body {get;internal set;}

        // A rigid body follows the chord between its trucks. Sample travelled
        // spans at a junction so the rear truck stays on the actual approach.
        internal CarPose RigidPose(float along,TrainBody body){
            Vector3 Sample(float offset){
                if(Manual is {} cab){
                    var here=cab.Here;
                    if(cab.SpanStart is {} start && cab.Approach is {} approach){
                        float back=offset+(here.At-start.At)*start.Facing;
                        float span=(approach.End-approach.Start.At)*approach.Start.Facing;
                        if(back*span<0 && Math.Abs(back)<=Math.Abs(span))
                            return approach.Start.Line.Along(approach.End+approach.Start.Facing*back);
                    }
                    // At an ordered turnout, the leading axle reaches the next
                    // leg before the centre does. Manual steering stays live.
                    if(cab.Moves.TryPeek(out var move) && move.Start.Line==here.Line){
                        float ahead=offset-(move.End-here.At)*here.Facing;
                        if(ahead*(move.End-here.At)*here.Facing>0 && cab.Moves.Count>1){
                            var next=cab.Moves.ElementAt(1);
                            if(Math.Abs(ahead)<=Math.Abs(next.End-next.Start.At))
                                return next.Start.Line.Along(next.Start.At+ahead*next.Start.Facing);
                        }
                    }
                }
                return TrainPoint(along+offset);
            }
            float rear=body.Axle(body.Rear),front=body.Axle(body.Front);
            var a=Sample(rear);var b=Sample(front);
            var delta=b-a;
            var heading=delta.LengthSquared()>.001f?Vector3.Normalize(delta):TrainAxis(along);
            return new((a+b)*.5f-heading*((front+rear)*.5f),heading);
        }
    }

    public bool NameVehicle(Route line,string? name){
        if(!HasEngine(line) || !ValidLabel(name))return false;
        line.VehicleName=name;
        VehicleChanged();
        return true;
    }

    void VehicleChanged(){
        mobileDirty=true;CargoRevision++;TrackChanged();
    }

    internal string? RecoverRail(RailHit hit,Cell ground){
        var line=hit.Line;
        if(!line.Rail || !HasRoute(line))return "Track has changed";
        if(!hit.Train){
            if(line.VehicleName!=null || line.FuelRange>0 || line.Body!=null || line.Kit.Rack!=null)return "Pick up the vehicle first";
            if(!Unlink(line))return "Clear trains, stops and orders first";
            if(line.BareKits>0)Leave(new(ground,new(FreightRail){BareRail=true},line.BareKits));
            if(line.Cost>line.BareKits)Leave(new(ground,new(FreightRail),line.Cost-line.BareKits));
            return null;
        }
        if(!HasEngine(line) || line.Stabled)return "Vehicle has moved";
        if(line.InCab)return "Driver aboard";
        if(line.Liquid)return "Unload water first";
        var vehicle=new PackedVehicle(line.Kit,line.FuelRange,line.EngineOff,line.Body,line.Reserve,line.VehicleName);
        var part=new FittedPart(line.Heavy?PackedTrain:PackedCart){Vehicle=vehicle};
        if(!part.Valid())return "Check vehicle fittings";
        // Detach the actual service, including any shared junction claims.
        line.QueuedStops=null;line.Schedule=null;
        if(line.Manual!=null)ReleaseCab(line);
        line.Trip?.Finish();
        while(line.Freight.TryDequeue(out var shipment))Leave(new(ground,shipment.Part,1));
        line.ReturnAt=line.Clock;line.Waited=0;line.Mark();
        line.Vacant=true;line.BareKits++;
        line.Kit=new();line.Reserve=null;line.FuelRange=0;line.EngineOff=false;line.Body=null;line.VehicleName=null;
        Leave(new(ground,part,1));
        VehicleChanged();
        return null;
    }

    internal string? SetVehicle(Route line,float position,FittedPart part){
        if(!line.Rail || !HasRoute(line) || !line.Vacant || line.BareKits<1 || line.Siding && !line.Fleet)
            return "Select an empty vehicle track";
        if(part.Vehicle is not {} vehicle || part.Item!=(line.Heavy?PackedTrain:PackedCart) || !part.Valid())
            return line.Heavy?"Needs a locomotive":"Needs a rail cart";
        if(!float.IsFinite(position) || line.Length<2*line.HalfLength)return "Not enough track";
        float at=Math.Clamp(position,line.HalfLength,line.Length-line.HalfLength);
        var point=line.Along(at);
        foreach(var other in Routes){
            if(other==line || !other.Rail || other.Stabled)continue;
            if(Vector3.Distance(other.TrainPoint(other.Centre),point)<line.HalfLength+other.HalfLength+1)
                return "Another train is too close";
        }
        if(line.Scheduled || line.Visitors?.Count>0)return "Track reserved";
        line.Kit=vehicle.Kit;line.Reserve=vehicle.Reserve;line.FuelRange=vehicle.Fuel;line.EngineOff=vehicle.Off;line.Body=vehicle.Body;line.VehicleName=vehicle.VehicleName;
        line.Vacant=false;line.BareKits--;
        var home=line.Anchor();
        line.Manual=new(){Here=home};
        line.Manual.Record(home,at);
        driven.Add(line);Relocate(line,home);
        VehicleChanged();
        return null;
    }

    internal void FitBody(Route line,TrainBody body){
        line.Body=body;VehicleChanged();
    }
}

public sealed partial class ExplorerState
{
    public string? DropRail(Valley land,Valley.RailHit selected){
        if(Driving!=null || land.RailTarget(this)!=selected)return "Aim at the vehicle or track";
        if(DropCell(land) is not Cell ground)return "No room to drop";
        return land.RecoverRail(selected,ground);
    }
    public string? PlaceVehicle(Valley land){
        if(Driving!=null || land.RailTarget(this) is not {Train:false} hit)return "Aim at an empty track";
        var item=Held();
        if(item is not (PackedTrain or PackedCart) || Bag.GetValueOrDefault(item)<1 || Fitted(item) is not {} part)
            return "Select a packed vehicle";
        Trace(land,out float reach);
        var aim=land.AimRail(Eye(),Direction(),reach,true);
        if(aim==null || aim.Value.Line!=hit.Line)return "Aim between the rails";
        if(land.SetVehicle(hit.Line,aim.Value.Along,part) is {} issue)return issue;
        Spend(item);return null;
    }
    public string? BuildTrain(Valley land,Valley.Route line,TrainBody body,TrainBody? previous=null){
        if(land.RailTarget(this) is not {} hit || hit.Line!=line || !line.Locomotive ||
            !hit.Train && !line.StoredEngine ||
            line.InCab || line.Body!=previous || !body.Valid())return "Check locomotive and frame";
        if(!Creative){
            if(!Bag.ContainsKey(BuilderHammer))return "Carry a builder hammer";
            var bill=body.ChangesFrom(previous);
            foreach(var (item,count) in bill){
                int remaining=Bag.GetValueOrDefault(item)-count;
                if(remaining<0)return "Missing blueprint materials";
                if(remaining>100000000)return "No room for returned blocks";
            }
            foreach(var (item,count) in bill)if(count>0)Spend(item,count);
            foreach(var (item,count) in bill)if(count<0)Give(item,-count);
        }
        land.FitBody(line,body);return null;
    }
}
