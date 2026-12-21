using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        void ShowDeliveries(VillageEntry village,DeliveryPage routes,RosterQuery query){
            var body=new StackPanel{Width=836};
            body.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
            var head=new DockPanel();
            Docked(head,VillageButton("Back to game",Resume),Dock.Right);
            Docked(head,VillageButton("Residents",DirectoryBack),Dock.Right);
            head.Children.Add(Text("DELIVERY ROUTES   ·   "+village.Name,18,bright,true));body.Children.Add(head);
            var columns=TableLine(244,297,0);columns.Height=404;body.Children.Add(columns);
            var left=new DockPanel();var centre=new StackPanel();var right=new DockPanel();
            At(columns,0,WornPanel(left));At(columns,1,WornPanel(centre));At(columns,2,WornPanel(right));
            Docked(left,SectionBand("BUILDINGS",village.Mine?"Manager":"View only"));
            void Browse(DeliveryQuery route)=>RequestRoster(query with{Routes=route});
            if(routes.Pages>1)Docked(left,Pager(routes.Page,routes.Pages,n=>Browse(new(Page:n))),Dock.Bottom);
            var buildings=new StackPanel();left.Children.Add(buildings);
            foreach(var post in routes.Buildings)
                buildings.Children.Add(ChoiceRow(ItemArt(VillagePlan.Beam(post.Style),36),VillagePlan.Names[post.Design],
                    $"{post.Front.X}, {post.Front.Z}   ·   Level {post.Level}",post.Front==routes.Front,()=>Browse(new(post.Front))));
            if(routes.Front==null)buildings.Children.Add(Text("No open buildings",14,muted));
            else{
                var current=routes.Buildings.Single(p=>p.Front==routes.Front);
                centre.Children.Add(SectionBand("DISPATCH",$"{current.Front.X}, {current.Front.Z}"));
                Button Setting(DeliverySetting setting,bool on,string label){
                    var button=VillageButton(label,()=>RequestRoster(query with{
                        Action=RosterAction.Delivery,Slot=(int)setting,Value=on?1:0}),on);
                    button.IsEnabled=village.Mine;return button;
                }
                var actions=new UniformGrid{Rows=1};
                actions.Children.Add(Setting(DeliverySetting.Pickup,routes.Pickup,routes.Pickup?"Pickup on":"Pickup off"));
                actions.Children.Add(Setting(DeliverySetting.Receive,routes.Receive,routes.Receive?"Delivery on":"Delivery off"));
                centre.Children.Add(actions);
                if(routes.ShopChest is {} shareStock){
                    var shop=Setting(DeliverySetting.Shop,shareStock,ShopLabel(shareStock));
                    VillageHelp(shop,ShopHelp);centre.Children.Add(shop);
                }
                if(routes.Bread is {} share)centre.Children.Add(Setting(DeliverySetting.Bread,share,
                    share?"Share 1 bread per visit":"Bread sharing off"));
                if(routes.Fishing is {} fish){
                    var toggle=Setting(DeliverySetting.Fishing,fish,FishingLabel(fish));
                    VillageHelp(toggle,FishingHelp);centre.Children.Add(toggle);
                    centre.Children.Add(Compact(routes.BreakStatus??"",13,gold));
                }
                if(routes.Field!="")centre.Children.Add(Compact(routes.Field,13,gold));
                centre.Children.Add(SectionBand("ON THE ROAD",routes.Couriers.Length.ToString()));
                foreach(var run in routes.Couriers){
                    centre.Children.Add(Compact(run.Name+"   ·   "+run.Stage,13,bright,true));
                    if(run.Item!=Tile.Air)centre.Children.Add(WithIcon(ItemArt(run.Item,20),Compact($"{run.Count} × {Label(run.Item)}",13,gold)));
                    centre.Children.Add(Compact($"{run.From.X}, {run.From.Z}  →  {run.To.X}, {run.To.Z}",13,muted));
                }
                if(routes.Couriers.Length==0)centre.Children.Add(Compact("No couriers on a trip",13,muted));
                centre.Children.Add(SectionBand("LAST DELIVERY"));
                if(routes.LastTrip=="")centre.Children.Add(Compact("No deliveries yet",13,muted));
                else LastDelivery(centre,routes.LastTrip);
            }
            Docked(right,SectionBand("REQUESTS","Within 40 blocks"));
            if(routes.NearbyPages>1)Docked(right,Pager(routes.Nearby,routes.NearbyPages,
                n=>Browse(new(routes.Front,routes.Page,n))),Dock.Bottom);
            var stops=new StackPanel();right.Children.Add(VillageRows(stops));
            foreach(var stop in routes.Stops){
                var title=Text(stop.Address,14,stop.Front==routes.Front?gold:bright,true);
                title.TextWrapping=TextWrapping.Wrap;stops.Children.Add(title);
                var status=(stop.Pickup?"Pickup on   ·   ":"")+
                    (!stop.Receive?"Delivery off":stop.Needs.Length==0?"No requests":"Needs");
                stops.Children.Add(Compact(status,13,muted));
                var needs=new WrapPanel();
                foreach(var part in stop.Needs)
                    needs.Children.Add(WithIcon(ItemArt(part.Item,18),Compact($"{part.Count} {SupplyLabel(part.Item)}",13,bright)));
                needs.Margin=new Thickness(0,0,0,9);stops.Children.Add(needs);
            }
            if(rosterMessage!=null)body.Children.Add(Text(rosterMessage,14,gold));
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,10),Margin=new Thickness(12)};
        }
    }
}
