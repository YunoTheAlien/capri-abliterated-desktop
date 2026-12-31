using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Valley;
namespace BlockPlacer.Gameplay;

public enum RailPlan { Cart,Train,Pylon,Signal,Hold,Stock,Through,Fleet,Return,Stop }

public sealed record RailFocus(long Token,Cell? From,bool Heavy,Guide[] Guides,bool OnTrack,bool Held,bool Dock,bool Drain,
    RailPlan? Plan,int Step){
    internal bool Valid()=>Token>0 && Guides is {Length:<=32} && (From is Cell start?Inside(start):Guides.Length==0) &&
        Step is >=0 and <=2 && (Plan==null || Enum.IsDefined(Plan.Value)) &&
        Guides.All(g=>float.IsFinite(g.X+g.Y+g.Z) && Inside(Cell.At(g.Point())));
}

// Keep construction selections private to the seat. The client can request a
// click but cannot supply a path, signal identity, kit price or arbitrary end.
internal sealed class RiversideRailKit
{
    readonly record struct Aim(Tile Kit,Contact? Hit,Route? Line,bool Hold,bool Drain,Cell? Start,int Guides,
        bool Fleet,Cell? Destination,int Fittings,SignalRule? Rule);
    static long serial;
    long token;
    Aim previous;
    internal Route? FocusedLine=>previous.Line;
    Cell? from;
    Tile kit;
    bool heavy;
    readonly List<Guide> guides=[];
    RailPlan? plan;
    Cell? origin,readAt;
    Route? departure;
    bool choseFleet;
    Cell? previousStop;
    Tile Material=>kit==BuilderHammer?FreightRail:kit;
    internal void Cancel(){
        from=origin=readAt=previousStop=null;departure=null;guides.Clear();heavy=false;plan=null;previous=default;
    }
    Aim Target(Valley land,ExplorerState p,Contact? hit,float range,out float along){
        along=0;
        var item=p.Held();
        if(Material==FreightRail && plan!=RailPlan.Stock)hit=land.StopContact(hit);
        Route? line=null;
        if(FuelDistance(item)>0){
            if(land.RailTarget(p) is {Train:true} train)line=train.Line;
            else if(hit is {} target)line=land.Departures(land.StopAt(target.Target)?.At??target.Target)
                .Where(r=>r.Rail && r.Home && r.Stabled && (r.Fleet || !r.Siding))
                .OrderBy(r=>r.FuelRange).FirstOrDefault();
        }else if(hit is {Kind:Chest} chest && from==null && plan is null or RailPlan.Cart or RailPlan.Train or RailPlan.Fleet or RailPlan.Through)
            line=land.Outbound(chest.Target);
        else if(Material==FreightRail && land.AimRail(p.Eye(),p.Direction(),range,from!=null || plan!=null) is {} track){
            line=track.Line;along=track.Along;
        }
        return new(item,hit,line,line?.Hold??false,line?.Drain??false,from,guides.Count,line?.Fleet??false,
            line?.ThroughTo,line?.FittingRevision??0,line?.Rule);
    }
    public RailFocus? Focus(Valley land,ExplorerState p,Contact? hit,float range){
        if(p.Held()!=kit){kit=p.Held();Cancel();}
        if(kit==BuilderHammer && plan==null)return null;
        bool refuel=FuelDistance(kit)>0;
        if(!refuel && kit is not (FreightRail or CoveredRun or BuilderHammer))return null;
        var aim=Target(land,p,hit,range,out _);
        if(refuel && aim.Line==null){previous=default;return null;}
        if(aim!=previous){token=Interlocked.Increment(ref serial);previous=aim;}
        bool dock=from==null && aim.Hit is {Kind:Chest} && aim.Line!=null;
        return new(token,from,heavy,guides.ToArray(),!dock && aim.Line!=null,aim.Hold,dock,aim.Drain,
            plan,readAt!=null?2:origin!=null?1:0);
    }
    static PlayResult No(string why)=>new(PlayStatus.Blocked,Message:why);
    static PlayResult Ok(string note)=>new(PlayStatus.Applied,Message:note);
    PlayResult Hammer(Valley land,RailPlan mode,Aim aim,float along,bool remove){
        PlayResult Done(string? error,string message){
            if(error!=null)return No(error);
            Cancel();return Ok(message);
        }
        var dock=aim.Hit is {Kind:Chest} chest?chest.Target:(Cell?)null;
        var line=aim.Line;
        if(mode==RailPlan.Fleet){
            if(dock==null)return No("Choose a loading chest");
            return Done(land.SetRailFleet(dock.Value,!remove),remove?"One train for the dock":"One train per track");
        }
        if(mode==RailPlan.Through){
            if(origin==null || remove){
                if(line is not {Rail:true})return No("Choose a loading chest or fleet track");
                if(line.Fleet!=(dock==null))return No(line.Fleet?"Choose the fleet track":"Choose the loading chest");
                if(remove)return Done(line.Fleet?land.SetFleetDestination(line,null):land.SetRailDestination(line.From,null),
                    "Local deliveries");
                origin=line.From;departure=line;choseFleet=line.Fleet;previousStop=line.ThroughTo;previous=default;
                var stop=line.ThroughTo??line.To;
                return Ok($"Current stop · {stop.X}, {stop.Y}, {stop.Z}");
            }
            if(dock==null)return No("Choose the final chest");
            if(departure==null || !land.HasRoute(departure) || departure.Fleet!=choseFleet || departure.ThroughTo!=previousStop){
                Cancel();return No("Route changed. Select the track again.");
            }
            return Done(departure.Fleet?land.SetFleetDestination(departure,dock):
                land.SetRailDestination(origin.Value,dock),"Destination set");
        }
        if(mode is RailPlan.Train or RailPlan.Cart){
            if(dock==null)return No("Choose a loading chest");
            if(line!=null && (!line.Rail || line.Heavy!=(mode==RailPlan.Train)))return No("Match the existing track");
            heavy=mode==RailPlan.Train;from=dock;
            return Ok(heavy?"Train rail started":"Cart rail started");
        }
        if(mode==RailPlan.Stock){
            if(origin==null){
                if(aim.Hit is not {Kind:ProgramBlock} controller)return No("Choose the signal controller");
                origin=controller.Target;previous=default;return Ok("Choose the stock chest");
            }
            if(readAt==null){
                if(dock==null)return No("Choose the stock chest");
                readAt=dock;previous=default;return Ok("Choose the track");
            }
        }
        if(line is not {Rail:true})return No("Choose a track");
        if(mode==RailPlan.Stock)return Done(land.BindSignal(line,new(origin!.Value,readAt!.Value,Air))?
            null:"Check controller, chest and track reach","Stock signal linked");
        if(mode==RailPlan.Hold)return Done(land.HoldSignal(line,!line.Hold)?null:"Choose a track",
            line.Hold?"Signal held":"Signal released");
        var kind=mode==RailPlan.Pylon?FittingKind.Pylon:mode==RailPlan.Return?FittingKind.Return:FittingKind.Signal;
        var issue=land.SnapPost(line,new(along,kind),remove);
        return issue!=null?No(issue):Ok(remove?"Fitting removed":"Fitting installed");
    }
    public PlayResult Click(Valley land,ExplorerState p,PlayCommand cmd){
        if(cmd.Plan is {} choice){
            if(choice==RailPlan.Stop)return No("Place the stop in solo play");
            if(p.Held()!=BuilderHammer || cmd.Item!=BuilderHammer || !Enum.IsDefined(choice))return No("Equip the Builder Hammer");
            Cancel();kit=BuilderHammer;plan=choice;
            return Ok("Rail plan selected");
        }
        var hit=p.Trace(land,out var reach);
        if(Material==FreightRail && plan!=RailPlan.Stock)hit=land.StopContact(hit);
        var aim=Target(land,p,hit,reach,out float along);
        if(cmd.RailToken!=token || token==0 || p.Held()!=cmd.Item || aim!=previous || land.AimBelt(p)!=null)
            return No("Track or aim changed");
        if(FuelDistance(kit)>0 && aim.Line is {} train){
            previous=default;
            return p.RefuelTrain(land,train,kit) is {} failure?No(failure):Ok("Train refuelled");
        }
        if(Material is not (FreightRail or CoveredRun))return No("Select a rail kit");
        if(plan is {} mode && from==null)return Hammer(land,mode,aim,along,cmd.Sneak);
        if(from is Cell start){
            if(cmd.Sneak){
                if(guides.Count==0){Cancel();return Ok("Route cancelled");}
                guides.RemoveAt(guides.Count-1);return Ok("Last guide removed");
            }
            if(cmd.Run && Material==FreightRail){
                if(guides.Count>=32 || aim.Line==null)return No("Aim at a track with room for another guide");
                guides.Add(aim.Line.SnapGuide(along,heavy));
                return Ok(aim.Line.Heavy==heavy?"Turnout aligned":"Crossing aligned");
            }
            if(hit is not {} end)return No("Aim at a guide or destination chest");
            if(end.Kind==Chest){
                if(Material==FreightRail && (!land.RailFoundation(start) || !land.RailFoundation(end.Target)))
                    return No("Choose a stop or flagstone");
                int stock=p.Creative?int.MaxValue:p.Bag.GetValueOrDefault(Material);
                if(land.BuildRoute(start,end.Target,Material==FreightRail,guides.ToArray(),stock,heavy) is string issue)return No(issue);
                var run=land.Departures(start)[^1];
                if(!p.Creative)p.PayRoute(Material,run);
                Cancel();return Ok($"{run.Length:0.0} blocks · {run.Capacity} slots");
            }
            if(guides.Count>=32 || land.Block(end.Before)!=Air)return No("Choose clear space for a guide");
            var point=p.Eye()+p.Direction()*reach;
            guides.Add(new(point.X,end.Before.Y+.5f,point.Z));
            return Ok("Guide added");
        }
        if(aim.Line is {} line && (cmd.Sneak || cmd.Run)){
            if(cmd.Sneak){
                var part=line.Rail?FreightRail:CoveredRun;
                if(!p.Creative && p.Bag.GetValueOrDefault(part)>100000000-line.Cost)return No("Pack full");
                if(line.Rail && line.FuelRange>0)return No("Pick up the vehicle first");
                if(land.ThroughStop(line))return No("Clear the through destination first");
                if(!land.Unlink(line))return No("Drain and wait for trains to return");
                if(!p.Creative){
                    if(line.BareKits>0)FittedStock.Append(p.Bag,part,[new(new(part){BareRail=true},line.BareKits)]);
                    p.Give(part,line.Cost);
                }
                return Ok("Route removed");
            }
            if(hit is {Kind:Chest}){
                bool drain=!line.Drain;
                foreach(var branch in land.Departures(line.From))branch.Drain=drain;
                return Ok(drain?"Draining":"Feed open");
            }
            if(!land.HoldSignal(line,!line.Hold))return No("Choose a rail signal");
            return Ok(line.Hold?"Signal held":"Signal released");
        }
        if(hit is not {Kind:Chest} target)return No("Choose a loading chest");
        if(land.TransportBusy(target.Target) && land.StopAt(target.Target)==null && !(kit==FreightRail && (aim.Line is {Rail:true} ||
            land.Routes.Any(r=>r.To==target.Target && r.Rail))))return No("Choose a loading chest");
        from=target.Target;heavy=kit==FreightRail && (aim.Line?.Heavy??cmd.Run);
        return Ok(heavy?"Train rail started":kit==FreightRail?"Cart rail started":"Covered conveyor started");
    }
}
