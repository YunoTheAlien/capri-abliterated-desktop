using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using System.Numerics;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Dictionary<(RailPlan,bool),Model3D> railPictures=[];
    internal static Viewport3D RailPreview(RailPlan plan,int size,bool chain=false){
        chain&=plan==RailPlan.Signal;
        if(!railPictures.TryGetValue((plan,chain),out var model)){
            var b=new Batch();
            if(plan is RailPlan.Train or RailPlan.Fleet)model=StandingStock(RouteVisual.Armoured,true);
            else if(plan==RailPlan.Through)model=RailSample("track",true);
            else{
                if(plan==RailPlan.Stop){
                    return LoadingBay.Preview(size);
                }else if(plan==RailPlan.Cart)b.Cart();
                else if(plan==RailPlan.Pylon)b.Trestle(new(Vector3.Zero,Vector3.UnitX),-2,true);
                else if(plan==RailPlan.Stock)b.DeviceArt(Tile.ProgramBlock,0,0,0,0,true);
                else{
                    var pos=b.SignalPost(new(Vector3.Zero,-Vector3.UnitX),.8f,1.35f,chain:chain)*32;
                    b.SignalLens("!FF4625",pos,chain?0:1);
                }
                model=b.Build().Terrain;
            }
            railPictures[(plan,chain)]=model;
        }
        return Framed(model,size,plan==RailPlan.Signal?new(5,1.6,2):new(3,2,5));
    }
}

public sealed partial class WorkshopWindow
{
    bool returnPost,chainPost;
    RailPlan selectedRail;
    RailPlan? hammerRail;
    Valley.Route? fleetTrack;
    static readonly (RailPlan Plan,string Title,string Group,string Terms)[] railDesigns=[
        (RailPlan.Cart,"Cart rail","Tracks","minecart narrow"),
        (RailPlan.Train,"Train rail","Tracks","heavy freight ore hauler"),
        (RailPlan.Stop,"Freight stop","Tracks","station fuel cargo loading unloading platform chest"),
        (RailPlan.Pylon,"Pylon","Tracks","pier support trestle"),
        (RailPlan.Through,"Through route","Tracks","destination route junction switch service stops"),
        (RailPlan.Fleet,"Dock fleet","Tracks","multiple trains carts local branches sidings"),
        (RailPlan.Signal,"Rail signal","Signals","post indicator chain follower"),
        (RailPlan.Hold,"Manual hold","Signals","stop release"),
        (RailPlan.Stock,"Stock signal","Signals","chest assembly controller link")
    ];

    void RailChoices(WrapPanel items,DockPanel details){
        noticePanel.Visibility=Visibility.Collapsed;
        items.Children.Clear();details.Children.Clear();
        var choices=railDesigns.Where(d=>planOwner==0 && (blueprintCategory=="" || d.Group==blueprintCategory) &&
            (d.Title+" "+d.Group+" "+d.Terms).Contains(blueprintQuery.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        if(choices.Length==0){
            items.Children.Add(Text("No matching plans",14,muted));return;
        }
        var chosen=choices.FirstOrDefault(d=>d.Plan==selectedRail,choices[0]);
        selectedRail=chosen.Plan;
        foreach(var d in choices){
            var card=new StackPanel();
            card.Children.Add(LandView.RailPreview(d.Plan,62,chainPost));
            var text=Compact(d.Title,12,bright,true);text.TextAlignment=TextAlignment.Center;
            text.Margin=new Thickness(0);
            card.Children.Add(text);
            var tile=OptionButton(card,()=>{selectedRail=d.Plan;RailChoices(items,details);},d.Plan==selectedRail);
            tile.Width=111;tile.Height=86;tile.Padding=new Thickness(1);
            System.Windows.Automation.AutomationProperties.SetName(tile,d.Title);
            items.Children.Add(tile);
        }
        bool track=chosen.Plan is RailPlan.Cart or RailPlan.Train,heavy=chosen.Plan==RailPlan.Train;
        string action=chosen.Plan switch{
            RailPlan.Cart or RailPlan.Train=>"Build",RailPlan.Hold=>"Set hold",
            RailPlan.Stop=>"Place stop",RailPlan.Stock=>"Link signal",RailPlan.Through=>"Set route",RailPlan.Fleet=>"Set fleet",_=>"Fit to rail"
        };
        var apply=VillageButton(action,()=>{
            StartPlacement();
            hammerRail=chosen.Plan;
            OutdoorAim();
        },true,ItemArt(Tile.BuilderHammer,20));
        DockPanel.SetDock(apply,Dock.Bottom);details.Children.Add(Placement(apply));
        var side=new StackPanel();details.Children.Add(side);
        side.Children.Add(SectionBand("SELECTED"));
        side.Children.Add(WithIcon(LandView.RailPreview(chosen.Plan,57,chainPost),Compact(chosen.Title,15,gold,true)));
        void Row(Tile icon,string value)=>side.Children.Add(WithIcon(ItemArt(icon,26),Compact(value,13,bright)));
        if(track){
            side.Children.Add(SectionBand("REQUIRED","16 blocks"));
            Row(Tile.FreightRail,heavy?"3 rail kits":"1 rail kit");
            Row(Tile.Flagstone,"Stops or flagstone");
            Row(Tile.CoalPiece,"Fuel on train map");
            side.Children.Add(SectionBand("TRACK",heavy?"1.5 blocks":"0.75 blocks"));
            side.Children.Add(WithIcon(LandView.RailPreview(RailPlan.Signal,27),Compact("Automatic signals",13,bright)));
        }else if(chosen.Plan==RailPlan.Stop){
            side.Children.Add(SectionBand("LOADING BAY","4 × 2"));
            Row(Tile.Flagstone,"5 flagstone");
            Row(Tile.Chest,"2 chest slots");
            side.Children.Add(Text("Face along the track.\nHoist and bins on right.",13,muted));
            side.Children.Add(Text("RMB base to manage",13,bright));
        }else if(chosen.Plan==RailPlan.Fleet){
            side.Children.Add(SectionBand("DOCK SERVICE"));
            Row(Tile.Chest,"One loading bay");
            Row(Tile.FreightRail,"Two or more tracks");
            side.Children.Add(Text("Drain and wait for all returns.",13,muted));
            side.Children.Add(Text($"RMB for one per track\n{RailKey("sneak")} + RMB for one train",13,bright));
            side.Children.Add(Text("Use Through route to set stops.",13,muted));
        }else if(chosen.Plan==RailPlan.Through){
            side.Children.Add(SectionBand("STOPS"));
            Row(Tile.Chest,"Start at loading bay");
            Row(Tile.FreightRail,"For fleets, pick track");
            Row(Tile.Chest,"Delivery bay");
            side.Children.Add(Text($"{RailKey("sneak")} + RMB source to clear",13,muted));
        }else if(chosen.Plan is RailPlan.Pylon or RailPlan.Signal){
            side.Children.Add(SectionBand("MOUNT"));
            Row(Tile.FreightRail,"Snap to track");
            if(chosen.Plan==RailPlan.Signal){
                side.Children.Add(VillageButton(chainPost?"Type: chain":"Type: regular",()=>{
                    chainPost=!chainPost;RailChoices(items,details);
                }));
                side.Children.Add(VillageButton(returnPost?"Side: return":"Side: outbound",()=>{
                    returnPost=!returnPost;RailChoices(items,details);
                }));
                side.Children.Add(Compact(returnPost?"Left · Return":"Right · Forward",13,gold));
                side.Children.Add(Text("Solar by day.\nInternal battery by night.",13,muted));
            }else Row(Tile.Stone,"Ground below");
            side.Children.Add(Text($"{RailKey("sneak")} + RMB remove",13,muted));
        }else if(chosen.Plan==RailPlan.Hold){
            side.Children.Add(SectionBand("DEPARTURES"));
            Row(Tile.FreightRail,"Hold or release");
            side.Children.Add(Text("Select track",13,muted));
        }else{
            side.Children.Add(SectionBand("LINK","6 blocks"));
            Row(Tile.ProgramBlock,"Assembly controller");
            Row(Tile.Chest,"Watched chest");
            Row(Tile.FreightRail,"Hold when stocked");
        }
    }

    string RailKey(string action)=>keys[action] switch{
        System.Windows.Input.Key.LeftCtrl=>"Ctrl",System.Windows.Input.Key.LeftShift=>"Shift",var key=>key.ToString()
    };
    string HammerRailHint(RailPlan plan)=>plan switch{
        RailPlan.Cart or RailPlan.Train=>"Select stop or flagstone",
        RailPlan.Stop=>"RMB place stop · Chests on right",
        RailPlan.Through=>programAt==null?"Select loading bay or fleet track":"Select delivery bay",
        RailPlan.Fleet=>$"Loading bay · RMB fleet · {RailKey("sneak")} + RMB one train",
        RailPlan.Pylon=>"Pylon · Select track",
        RailPlan.Signal=>returnPost?"Return signal · Select track":"Outbound signal · Select track",
        RailPlan.Hold=>"Hold or release · Select track",
        _=>programAt==null?"Select controller":readAt==null?"Select chest":"Select track"
    };

    void RailPress(RailPlan plan,Contact? hit,float range,bool remove){
        if(plan==RailPlan.Stop){
            if(hit is not {} ground || ground.Before.Y<=ground.Target.Y){Notice("Aim at level ground");return;}
            var d=Walker.Direction();
            int side=Math.Abs(d.Z)>=Math.Abs(d.X)?(d.Z<0?2:0):(d.X>0?3:1);
            if(Land.BuildStop(Walker,ground.Before,side) is {} problem){Notice(problem);return;}
            Changed();DrawBelt();CancelProgramming();Notice("Freight stop · RMB base");return;
        }
        if(plan!=RailPlan.Stock)hit=Land.StopContact(hit);
        if(plan==RailPlan.Fleet){
            if(hit is not {Kind:Tile.Chest} dock){Notice("Select stop or flagstone");return;}
            var failure=Land.SetRailFleet(dock.Target,!remove);
            if(failure!=null){Notice(failure);return;}
            Notice(remove?"One train for all tracks":"One train per track");
            CancelProgramming();return;
        }
        if(plan==RailPlan.Through){
            if((programAt==null || remove) && hit is not {Kind:Tile.Chest} &&
                Land.AimRail(Walker.Eye(),Walker.Direction(),range,true) is {} track && track.Line.Fleet){
                if(remove){
                    var error=Land.SetFleetDestination(track.Line,null);
                    if(error!=null){Notice(error);return;}
                    Notice("Track set to local deliveries");CancelProgramming();return;
                }
                fleetTrack=track.Line;
                programAt=track.Line.From;
                var end=track.Line.ThroughTo??track.Line.To;
                Notice($"Current stop · {end.X}, {end.Y}, {end.Z}");
                return;
            }
            if(hit is not {Kind:Tile.Chest} stop){Notice("Select a chest");return;}
            if(!remove && programAt==null){
                if(Land.Outbound(stop.Target) is not {Rail:true} engine){Notice("Choose a rail loading chest");return;}
                if(engine.Fleet){Notice("Select the fleet track instead");return;}
                programAt=stop.Target;
                return;
            }
            var failure=!remove && fleetTrack!=null?Land.SetFleetDestination(fleetTrack,stop.Target):
                Land.SetRailDestination(remove?stop.Target:programAt!.Value,remove?null:stop.Target);
            if(failure!=null){Notice(failure);return;}
            Notice(remove || fleetTrack?.To==stop.Target?"Local deliveries":"Through route set");
            CancelProgramming();return;
        }
        if(plan is RailPlan.Cart or RailPlan.Train){
            if(hit is not {Kind:Tile.Chest} start || !Land.RailFoundation(start.Target)){Notice("Select stop or flagstone");return;}
            wideRail=plan==RailPlan.Train;
            if(Land.Outbound(start.Target) is {} source && (!source.Rail || source.Heavy!=wideRail)){
                Notice("Match the existing track");return;
            }
            routeStart=start.Target;kit=Tile.FreightRail;
            TerrainView.Preview(routeStart,guides);
            return;
        }
        if(plan==RailPlan.Stock){
            if(programAt==null){
                if(hit is {Kind:Tile.ProgramBlock} controller)programAt=controller.Target;
                else Notice("Select controller");
                return;
            }
            if(readAt==null){
                if(hit is {Kind:Tile.Chest} chest)readAt=chest.Target;
                else Notice("Select chest");
                return;
            }
        }
        if(Land.AimRail(Walker.Eye(),Walker.Direction(),range,true) is not {} snap){
            Notice("Select track");return;
        }
        if(plan==RailPlan.Stock){
            if(!Land.BindSignal(snap.Line,new(programAt!.Value,readAt!.Value,Tile.Air))){
                Notice("Keep chest and track within six blocks");return;
            }
            Notice("Stock signal linked");CancelProgramming();return;
        }
        if(plan==RailPlan.Hold){
            Land.HoldSignal(snap.Line,!snap.Line.Hold);
            Notice(snap.Line.Hold?"Signal held":"Signal released");
            CancelProgramming();return;
        }
        var kind=plan==RailPlan.Pylon?Valley.FittingKind.Pylon:
            chainPost?(returnPost?Valley.FittingKind.FollowerReturn:Valley.FittingKind.Follower):
            returnPost?Valley.FittingKind.Return:Valley.FittingKind.Signal;
        string? issue=Land.SnapPost(snap.Line,new(snap.Along,kind),remove);
        Notice(issue??(remove?"Fitting removed":plan==RailPlan.Pylon?"Pylon added":"Signal added"));
    }
}
