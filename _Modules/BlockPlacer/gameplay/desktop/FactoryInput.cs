using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;
using System.Windows.Input;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    Cell? programAt,readAt,routeStart;
    Tile sample,kit;
    bool wideRail;
    Cell? costTarget;
    string costHint="";
    readonly List<Valley.Guide> guides=[];
    bool CancelProgramming(){
        if(printActor!=null){StopPrint();return true;}
        if(brushing){EndBrush();return true;}
        if(programAt==null && routeStart==null && hammerRail==null)return false;
        hammerRail=null;fleetTrack=null;
        programAt=readAt=routeStart=costTarget=null;guides.Clear();
        TerrainView.Preview(null,guides);
        return true;
    }
    static string FlowName(int direction)=>direction switch{0=>"West",1=>"North",2=>"East",3=>"South",4=>"Down",_=>"Up"};
    Valley.RailHit? RailUnderPointer(out Cell? bay){
        bay=null;
        if(hammerRail!=null || programAt!=null || routeStart!=null || brushing || printActor!=null ||
            down.Contains(keys["sneak"]) || Walker.Held()==FreightRail)return null;
        return Land.RailTarget(Walker,out bay);
    }
    string? FactoryHint(Contact? hit){
        if(Walker.Driving is {CanRun:false} cab)return (cab.EngineOff?"Engine off":"Out of fuel")+" · Open train map · RMB exit";
        if(Walker.Driving!=null)return $"{RailKey("forward")}/{RailKey("back")} drive · {RailKey("left")}/{RailKey("right")} steer · RMB exit";
        if(kit==FreightRail && routeStart!=null)hit=Land.StopContact(hit);
        var pointer=RailUnderPointer(out var bay);
        if(bay!=null)return "RMB freight stop";
        if(pointer is {} railHit){
            if(!railHit.Train && Walker.Held() is PackedCart or PackedTrain)return "RMB place vehicle";
            if(!railHit.Train && hit is {} pad && Land.StopAt(pad.Target)!=null)return "RMB freight stop";
            return railHit.Train?"RMB board · Shift + RMB inventory · Hit to drop":"RMB map · Shift + RMB track · Hit to drop";
        }
        if(hit is {} baseHit && Land.StopAt(baseHit.Target)!=null && hammerRail==null && routeStart==null && Walker.Held()!=FreightRail)return "RMB freight stop";
        if(printActor!=null){
            if(PrintActive())return PrintHint(hit);
            StopPrint();
        }
        if(brushing){
            if(Walker.Held()==BuilderHammer && Walker.Creative)return BrushHint(hit);
            EndBrush();
        }
        if(hammerRail!=null && Walker.Held()!=BuilderHammer)CancelProgramming();
        if(hit is not {Kind:Tile.Chest} && programAt==null && routeStart==null &&
            (hammerRail==RailPlan.Through || Walker.Held()==FreightRail)){
            Walker.Trace(Land,out float reach);
            if(Land.AimRail(Walker.Eye(),Walker.Direction(),reach,true) is {} track && track.Line.Fleet){
                var line=track.Line;
                var end=line.ThroughTo??line.To;
                string kind=line.ThroughTo==null?"Local":"Through";
                string action=hammerRail==RailPlan.Through?$"RMB set · {RailKey("sneak")} + RMB clear":
                    line.Returning?"Returning":line.Stopped?"Held":line.Waiting?"Waiting":$"{line.Count}/{line.Capacity}";
                return $"Dock fleet · {kind} → {end.X}, {end.Y}, {end.Z} · {action}";
            }
        }
        if(hammerRail is {} plan && routeStart==null)return HammerRailHint(plan);
        if(hammerRail==null && hit is Contact block && VillageHint(block) is string label)return label;
        if(programAt!=null)return readAt==null?"Select source · Esc cancel":
            Land.Block(programAt.Value)==ProgramBlock?"Select destination · Shift + rail to hold":"Select destination · Esc cancel";
        if(routeStart is Cell start && kit==FreightRail){
            string title=wideRail?"Heavy rail":"Cart rail";
            if(hit is not {Kind:Tile.Chest} end || end.Target==start){
                if(costTarget!=null)TerrainView.Preview(start,guides);
                costTarget=null;
                return $"{title} · {guides.Count} guides · {RailKey("run")} to snap";
            }
            if(costTarget!=end.Target){
                costTarget=end.Target;
                var issue=Land.PreviewRail(start,end.Target,guides.ToArray(),wideRail,out var preview);
                costHint=issue??$"{title} · {preview!.Cost} kits · {preview.Length:0.#} blocks · {preview.Piers.Count} piers";
                TerrainView.Preview(start,guides,preview);
            }
            return costHint;
        }
        if(routeStart!=null && kit==FreightRail)return $"Rail · {guides.Count} guides · RMB guide or stop · Esc cancel";
        if(routeStart!=null)return $"{Label(kit)} · {guides.Count} guides · RMB guide or end chest · Esc cancel";
        if(hit is not {} h)return null;
        var held=Walker.Held();
        if(h.Kind==Tile.Chest){
            if(held==FreightRail && Land.Outbound(h.Target) is {Rail:true} rail){
                if(rail.Fleet){
                    var lines=Land.Departures(rail.From);
                    int moving=lines.Count(r=>!r.Home);
                    string stateText=rail.Drain?"Draining":$"{lines.Count(r=>r.CanRun)} ready";
                    return $"Dock fleet · {moving}/{lines.Count} away · {stateText} · RMB add siding";
                }
                string destination=rail.ThroughTo is {} to?$" → {to.X}, {to.Y}, {to.Z}":"";
                string status=rail.ThroughUsers>0?$"{rail.ThroughUsers} through service"+(rail.ThroughUsers==1?"":"s"):
                    rail.EngineOff?"Engine off":!Land.Running(rail)?"Out of fuel":rail.Waiting?"Waiting":!rail.Home?$"{rail.Speed:0.#} blocks/s":
                    rail.Stopped?"Held":rail.Drain?"Draining":"Ready";
                return $"{(rail.Heavy?"Train":"Cart")}{destination} · {rail.Count}/{rail.Capacity} · {status} · RMB add siding";
            }
            if(held==FreightRail)return "RMB cart · Shift + RMB heavy rail";
            if(Land.Outbound(h.Target) is {} r)
                return $"{Label(r.Rail?FreightRail:CoveredRun)} · {r.Count}/{r.Capacity} · "+
                    (r.Drain?"Draining":Land.Running(r)?"Running":!r.Rail?"Needs adjacent shaft":r.EngineOff?"Engine off":"Out of fuel")+" · Shift pause feed · Ctrl remove";
            if(held is FreightRail or CoveredRun)return "RMB start route";
        }
        var state=Land.DeviceAt(h.Target);
        if(state==null)return null;
        if(state.Left>0)return state.Work>0?$"Grinding · {(state.Work+999)/1000}s · {Land.ShaftHint(h.Target)}":
            $"RMB collect {state.Left} × {Label(state.Output)}";
        if(h.Kind==TripHammer)return null;
        if(h.Kind==RotaryQuern)return "Rotary quern · Wheat";
        if(h.Kind==PoweredGrinder)return "Powered grinder · RMB feed · "+Land.ShaftHint(h.Target);
        if(h.Kind is MechanicalArm or ProgramBlock)return Label(h.Kind)+" · "+(state.Paused?"Paused":Land.ShaftHint(h.Target))+
            $" · {state.Steps.Count}/{Valley.LinkLimit(h.Kind)} links · RMB teach · Shift pause · Ctrl undo";
        string name=state.Filter==Air?Label(h.Kind):Label(state.Filter);
        return name+" · "+(state.Paused?"Paused":FlowName(state.Facing))+
            (held!=Air?" · RMB set filter":h.Kind==Hopper?"":" · RMB turn")+" · Shift pause · Ctrl clear";
    }
    bool FactoryPress(){
        bool undo=down.Contains(keys["sneak"]),shift=down.Contains(keys["run"]);
        var held=Walker.Held();
        var trace=Walker.Trace(Land,out float range);
        if(hammerRail!=null && held!=BuilderHammer)CancelProgramming();
        if(printActor!=null){
            if(!PrintActive())StopPrint();
            else if(shift){StopPrint();OpenPanel(PanelId.Build);}
            else PrintClick(trace,undo);
            return true;
        }
        if(held==BuilderHammer && shift && routeStart==null && trace is not {Kind:BuildSite}){
            CancelProgramming();pending=null;OpenPanel(PanelId.Build);return true;
        }
        if(brushing && held==BuilderHammer && Walker.Creative){BrushClick(trace,undo);return true;}
        if(hammerRail is {} plan && routeStart==null){
            RailPress(plan,trace,range,undo);return true;
        }
        if(held==FreightRail || routeStart!=null && kit==FreightRail)trace=Land.StopContact(trace);
        var pointer=RailUnderPointer(out var bay);
        if(bay is Cell mount)trace=new Contact(mount,mount,Flagstone);
        if(pointer is not {Train:true} && trace is {} pad && Land.StopAt(pad.Target) is {} stop && held!=FreightRail && routeStart==null && programAt==null){
            if(undo && held==BuilderHammer){
                var issue=Land.RemoveStop(stop.At);
                if(issue==null)Changed();
                Notice(issue??"Stop released");return true;
            }
            railDock=stop.At;railFocus=null;buildBranch=BuildBranch.Rail;blueprintCategory="Train map";
            pending=null;OpenPanel(PanelId.Build);return true;
        }
        if(pointer is {} hit){
            if(hit.Train){
                if(!Walker.BoardTrain(Land))Notice("Train in use");
                else{railFocus=hit.Line;railDock=hit.Line.From;}
                return true;
            }
            railDock=hit.Line.From;railFocus=hit.Line;
            buildBranch=BuildBranch.Rail;blueprintCategory="Train map";
            pending=null;OpenPanel(PanelId.Build);
            return true;
        }
        if(programAt==null && routeStart==null && trace is Contact target && VillagePress(target))return true;
        if(programAt is Cell at){
            if(shift && readAt is Cell sensor && Land.Block(at)==ProgramBlock){
                if(Land.AimRail(Walker.Eye(),Walker.Direction(),range) is not {} signal ||
                   !Land.BindSignal(signal.Line,new(at,sensor,sample))){
                    Notice("Choose a chest and track within six blocks");return true;
                }
                Notice(sample==Air?"Hold on stock":"Hold on "+Label(sample));CancelProgramming();return true;
            }
            var port=Land.AimBelt(Walker)?.Port??trace?.Target;
            if(port is not Cell p || !Land.TransferPort(p)){Notice("Select a chest, pulley, hammer or grinder");return true;}
            if(readAt==null){readAt=p;return true;}
            var step=new Valley.TransferStep(readAt.Value,p,sample);
            var kind=Land.Block(at);
            if(kind==MechanicalArm && Land.DeviceAt(at)!.Steps.Contains(step)){
                Notice("Already linked");CancelProgramming();return true;
            }
            if(!Land.Program(at,step)){Notice("Check reach, ports and program length");return true;}
            Notice($"Link {Land.DeviceAt(at)!.Steps.Count}/{Valley.LinkLimit(kind)} saved");CancelProgramming();return true;
        }
        if(routeStart is Cell from){
            costTarget=null;
            if(held!=(hammerRail==null?kit:BuilderHammer)){CancelProgramming();Notice("Route cancelled");return true;}
            if(undo){
                if(guides.Count==0)CancelProgramming();
                else{guides.RemoveAt(guides.Count-1);TerrainView.Preview(from,guides);}
                return true;
            }
            if(shift && kit==FreightRail){
                if(guides.Count>=32){Notice("Limit 32 guides");return true;}
                if(Land.AimRail(Walker.Eye(),Walker.Direction(),range,true) is not {} snap){
                    Notice("Aim at the track centre");return true;
                }
                guides.Add(snap.Line.SnapGuide(snap.Along,wideRail));
                TerrainView.Preview(from,guides);
                Notice(snap.Line.Heavy==wideRail?"Turnout aligned":"Crossing aligned · 90°");return true;
            }
            if(trace is not Contact end)return true;
            if(end.Kind==Tile.Chest){
                if(kit==FreightRail && (!Land.RailFoundation(from) || !Land.RailFoundation(end.Target))){
                    Notice("Choose a stop or flagstone");return true;
                }
                int stock=Walker.Creative?int.MaxValue:Walker.Bag.GetValueOrDefault(kit);
                if(Land.BuildRoute(from,end.Target,kit==FreightRail,guides.ToArray(),stock,wideRail) is string issue){Notice(issue);return true;}
                var run=Land.Routes.Last(r=>r.From==from);
                if(!Walker.Creative)Walker.PayRoute(kit,run);
                Notice($"{run.Length:0.0} blocks · {run.Capacity} slots");CancelProgramming();return true;
            }
            if(guides.Count>=32 || Land.Block(end.Before)!=Air){Notice("Choose clear space");return true;}
            // Keep the exact horizontal crosshair position, including fractions of a block.
            var point=Walker.Eye()+Walker.Direction()*range;
            guides.Add(new(point.X,end.Before.Y+.5f,point.Z));TerrainView.Preview(from,guides);
            return true;
        }
        if(held==FreightRail && (undo || shift) && trace is not {Kind:Tile.Chest} &&
            Land.AimRail(Walker.Eye(),Walker.Direction(),range) is {} track){
            if(undo)RemoveRoute(track.Line);
            else{
                Land.HoldSignal(track.Line,!track.Line.Hold);
                Notice(track.Line.Hold?"Signal held":"Signal released");
            }
            return true;
        }
        if(trace is not Contact h || Land.AimBelt(Walker)!=null)return false;
        if(h.Kind==Tile.Chest){
            if(Land.Outbound(h.Target) is {} run && (undo || shift)){
                if(undo)RemoveRoute(run);
                else{
                    bool drain=!run.Drain;
                    foreach(var line in Land.Departures(run.From))line.Drain=drain;
                    Notice(drain?"Draining":"Feed open");
                }
                return true;
            }
            if(held is not (CoveredRun or FreightRail))return false;
            if(held==FreightRail && !Land.RailFoundation(h.Target)){Notice("Choose a stop or flagstone");return true;}
            var source=Land.Outbound(h.Target);
            if(Land.TransportBusy(h.Target) && Land.StopAt(h.Target)==null && !(held==FreightRail &&
                (source is {Rail:true} || Land.Routes.Any(r=>r.To==h.Target && r.Rail)))){
                Notice("Choose a loading chest");return true;
            }
            wideRail=held==FreightRail && (source?.Heavy??shift);
            routeStart=h.Target;kit=held;TerrainView.Preview(routeStart,guides);return true;
        }
        var state=Land.DeviceAt(h.Target);
        if(state==null)return false;
        if(state.Left>0){
            if(!Land.CollectOutput(h.Target,Walker))Notice(state.HandTurn?"Grinding":state.Work>0?Land.ShaftHint(h.Target):"Check pack space and mode");
            return true;
        }
        if(h.Kind==TripHammer)return false;
        if(h.Kind==RotaryQuern){
            if(!Walker.FeedGrinder(Land,h.Target))Notice("Use wheat");
            return true;
        }
        if(h.Kind==PoweredGrinder){
            if(!Walker.FeedGrinder(Land,h.Target))Notice("Use a powered shaft and stone, rubble, raw ore or wheat");
            return true;
        }
        if(shift){state.Paused=!state.Paused;return true;}
        if(h.Kind is MechanicalArm or ProgramBlock){
            if(undo){
                if(h.Kind==ProgramBlock && Land.Routes.LastOrDefault(r=>r.Rule?.Controller==h.Target) is {} controlled){
                    Land.BindSignal(controlled,null);Notice("Signal disconnected");return true;
                }
                if(state.Steps.Count>0)state.Steps.RemoveAt(state.Steps.Count-1);
                if(state.Next>=state.Steps.Count)state.Next=0;
                Notice($"{state.Steps.Count} links");
            }else if(h.Kind==MechanicalArm && state.Steps.Count==Valley.LinkLimit(h.Kind)){
                Notice("Arm full · Ctrl undo");
            }else{
                programAt=h.Target;sample=held;readAt=null;
                Notice(held==Air?"Any item":"Only "+Label(held));
            }
        }else if(undo)state.Filter=Air;
        else if(held!=Air)state.Filter=held;
        else if(h.Kind!=Hopper){
            state.Facing=(state.Facing+1)%6;Land.Set(h.Target,h.Kind);
        }
        return true;
    }
    void RemoveRoute(Valley.Route run){
        if(run.Rail){RecoverVehicle(new(run,false));return;}
        var part=CoveredRun;
        if(!Walker.Creative && Walker.Bag.GetValueOrDefault(part)>100000000-run.Cost)Notice("Pack full");
        else if(Land.ThroughStop(run))Notice("Clear the through destination first");
        else if(!Land.Unlink(run))Notice("Drain and wait for trains to return");
        else if(!Walker.Creative)Walker.Give(part,run.Cost);
    }
}
