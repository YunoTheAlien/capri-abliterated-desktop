using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        SiteView? siteView;
        bool sitePending;
        TextBlock? progress;
        void ClearSite(){
            siteView=null;sitePending=false;progress=null;shade.IsHitTestVisible=true;
        }
        void OpenSite(SiteView site){
            shade.Visibility=Visibility.Visible;ReleaseInput();
            hintUntil=0;siteView=site;Building(site.Plan);
        }
        void UpdateSite(PlayCommand cmd,PlayReply reply){
            if(cmd.Action is PlayAction.Deploy or PlayAction.Deposit or PlayAction.Market or PlayAction.EditBuilding or PlayAction.SaveBuilding){
                sitePending=false;shade.IsHitTestVisible=true;
                if(reply.Result.Status==PlayStatus.Applied && cmd.Action==PlayAction.Deploy){
                    // As solo: a new building that another village can take opens All villages to pick one.
                    if(reply.View.Site is {Connectable:true} placed && cmd.Site is {} sent && placed.Plan.Front==sent.Front){
                        OpenDirectory(connect:placed.Plan.Front);return;
                    }
                    Resume();Hint(reply.Result.Message??"Right-click the letterbox");return;
                }
            }
            if(siteView is not {} old || reply.View.Site is not {} current ||
                old.Plan.Front!=current.Plan.Front || old.Plan.Owner!=current.Plan.Owner ||
                (old.Phase==null)!=(current.Phase==null)){
                actions.Clear();Menu("The site has changed. Look at it again to continue.");return;
            }
            siteView=current;
            if(cmd.Action is PlayAction.Deploy or PlayAction.Deposit or PlayAction.Market or PlayAction.EditBuilding or PlayAction.SaveBuilding)
                Building(cmd.Site??current.Plan,reply.Result.Message);
            else if(current.Phase!=null && old!=current){
                if(progress!=null && (old with{Completed=current.Completed,Grading=current.Grading,StoneNeeded=current.StoneNeeded})==current)
                    progress.Text=ProgressText(current);
                else Building(current.Plan);
            }
        }
        static string ProgressText(SiteView site){
            var pick=site.Plan;
            var plan=VillagePlan.For(pick.Design,pick.Style,pick.Level,site.TierPlan,site.AccessPlan,site.FinishPlan,site.WindPlan);
            return $"{site.Completed} / {plan.Steps.Length} blocks";
        }
        void Building(SiteChoice pick,string? message=null){
            if(siteView is not {} site)return;
            bool placing=site.Phase==null;
            var plan=VillagePlan.For(pick.Design,pick.Style,pick.Level,placing || site.TierPlan,placing || site.AccessPlan,placing || site.FinishPlan,
                Parcel.UseWindPlan(pick.Design,site.Plan.Design,site.WindPlan));
            var body=new StackPanel{Width=668};
            var head=new DockPanel();
            var back=ButtonFor("Back to game",Resume);
            DockPanel.SetDock(back,Dock.Right);head.Children.Add(back);
            head.Children.Add(Text(placing?"DEPLOY":"BUILDING",19,bright,true));body.Children.Add(head);
            var columns=TableLine(266,0);
            var left=new StackPanel();var right=new StackPanel();
            At(columns,0,WornPanel(left));At(columns,1,WornPanel(right));body.Children.Add(columns);
            left.Children.Add(SectionBand(VillagePlan.Names[pick.Design].ToUpperInvariant()));
            var preview=PortraitStage();
            var rotation=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
            preview.Children.Add(LandView.HouseView(plan,230,174,rotation));
            TurnControls(preview,d=>rotation.Angle-=d);
            left.Children.Add(preview);
            if(site.Resident is {} resident){
                left.Children.Add(SectionBand(site.MovingIn?"MOVING IN":"HOME FOR"));
                left.Children.Add(Text(resident,15,gold,true));
            }
            right.Children.Add(SectionBand("FRONT EDGE",$"{pick.Front.X}, {pick.Front.Y}, {pick.Front.Z}"));
            void SendSite(PlayAction action){
                if(sitePending || siteView==null)return;
                sitePending=true;shade.IsHitTestVisible=false;
                Queue(new(action,Site:pick));
            }
            progress=null;
            if(placing){
                right.Children.Add(VillageButton(VillagePlan.Names[pick.Design]+"   ▾",()=>{
                    int design=NextDesign(pick.Design,pick.Owner!=null);
                    Building(pick with{Design=design,Level=Math.Min(pick.Level,VillagePlan.MaxLevel(design))});
                }));
                StyleButtons(right,pick.Design,pick.Style,pick.Level,(style,level)=>Building(pick with{Style=style,Level=level}));
                right.Children.Add(SectionBand("ADDITIONAL MATERIALS"));
                Materials(right,plan,site.PaidWood,site.PaidStone,plan.StoneCost);
                right.Children.Add(Text("Extends north   ·   Fixtures   "+site.Fixtures,13,muted));
                right.Children.Add(VillageButton("Deploy",()=>SendSite(PlayAction.Deploy),true));
            }else{
                right.Children.Add(BuildingStyle(pick.Style,$"{VillagePlan.Styles[pick.Style]}   ·   Level {pick.Level}"));
                if(site.VillageName is {} name)left.Children.Add(SectionBand("VILLAGE",name));
                if(site.Products is {} products){
                    left.Children.Add(SectionBand("PRODUCTION","Next cycle"));
                    var summary=Compact(products,13,bright);summary.ToolTip=products;left.Children.Add(summary);
                }
                var links=Line();
                if(site.Disconnectable && site.Village is {} current)
                    links.Children.Add(ConfirmAction("Disconnect","Confirm",()=>{
                        ClearSite();ClearRoster();RequestRoster(new(current,Action:RosterAction.Disconnect,Post:pick.Front));
                    }));
                else if(site.Connectable)links.Children.Add(VillageButton("Connect",()=>OpenDirectory(connect:site.Plan.Front)));
                if(site.Editable)links.Children.Add(VillageButton(site.Editing?"Save":"Edit",
                    ()=>SendSite(site.Editing?PlayAction.SaveBuilding:PlayAction.EditBuilding),site.Editing));
                if(links.Children.Count>0)left.Children.Add(links);
                if(site.Phase==BuildPhase.Supplies){
                    right.Children.Add(SectionBand("MATERIALS NEEDED"));
                    Materials(right,plan,site.PaidWood,site.PaidStone,site.StoneNeeded);
                    if(site.Grading!=0)right.Children.Add(Text($"Level ground   ·   {site.Grading} blocks",13,muted));
                    var materials=Line();
                    materials.Children.Add(ItemArt(Tile.Log,18));materials.Children.Add(ItemArt(Tile.Pebble,18));
                    right.Children.Add(VillageButton("Supply logs & stone",()=>SendSite(PlayAction.Deposit),true,materials));
                }else{
                    right.Children.Add(SectionBand(site.Phase!.Value.ToString().ToUpperInvariant()));
                    if(site.Phase==BuildPhase.Building){
                        progress=Text(ProgressText(site));right.Children.Add(progress);
                    }else if(site.Phase==BuildPhase.Open && site.Village is {} village){
                        right.Children.Add(VillageButton("Tenants",()=>OpenDirectory(village,tenants:site.Plan.Front)));
                        right.Children.Add(VillageButton("Delivery routes",()=>OpenDirectory(village,new(site.Plan.Front))));
                        if(site.Market is {} market){
                            void Send(MarketAction action,int slot=-1){
                                if(sitePending || siteView?.Market!=market)return;
                                sitePending=true;shade.IsHitTestVisible=false;
                                Queue(new(PlayAction.Market,Site:pick,Market:new(action,market.Day,market.Booking,slot)));
                            }
                            right.Children.Add(SectionBand("LANTERN NIGHT",market.Dusk==0?"After dusk":$"Dusk in {market.Dusk/60}:{market.Dusk%60:00}"));
                            right.Children.Add(Text(market.Status,14,gold,true));
                            if(market.Trader!=null)right.Children.Add(Text($"Stalls   ·   {market.Trader}   ·   T, Y, 3, C",14,bright));
                            if(market.Pattern==0)right.Children.Add(Text($"Fibre   {market.Fibre} / 2      Framed lantern   {market.Lamps} / 1",14,bright));
                            if(market.Ready>0)right.Children.Add(Text(ProjectCount(market),14,gold));
                            if(market.Manager && market.Pattern==0){
                                if(market.Booking==null)right.Children.Add(VillageButton("Book lantern night",()=>Send(MarketAction.Book),true));
                                else{
                                    if(market.CanCut){
                                        var buttons=TableLine(180,0);
                                        At(buttons,0,VillageButton("Cut a star",()=>Send(MarketAction.Star),false,BlockArt(LandView.PaperLantern(1),36)));
                                        At(buttons,1,VillageButton("Cut a leaf",()=>Send(MarketAction.Leaf),false,BlockArt(LandView.PaperLantern(2),36)));
                                        right.Children.Add(buttons);
                                    }else right.Children.Add(VillageButton("Bring missing supplies",()=>Send(MarketAction.Supply)));
                                    right.Children.Add(VillageButton("Cancel gathering",()=>Send(MarketAction.Cancel)));
                                }
                            }
                            StallPanel(right,market,Send);
                        }
                    }
                }
            }
            if(!string.IsNullOrEmpty(message)){
                var line=Text(message,14,gold,true);line.TextWrapping=TextWrapping.Wrap;body.Children.Add(line);
            }
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(12)};
        }
    }
}
