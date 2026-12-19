using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    enum BuildBranch { Blocks,Structures,Rail }
    BuildBranch buildBranch;
    bool planTreeOpen=true;
    int planOwner;
    string blueprintQuery="",blueprintCategory="";
    Tile plan=Tile.Table;
    static Button TreeBranch(string label,FrameworkElement picture,bool selected,bool child,bool expanded,Action click){
        var line=TableLine(27,0,15);
        At(line,0,picture);At(line,1,Compact(label,14,bright,true));
        At(line,2,new System.Windows.Shapes.Path{
            Data=System.Windows.Media.Geometry.Parse(expanded?"M1 2 L6 7 11 2":"M2 1 L7 6 2 11"),
            Stroke=selected?gold:bright,StrokeThickness=2,HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center});
        var button=OptionButton(line,click,selected);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Margin=new Thickness(child?14:1,2,1,2);button.Padding=new Thickness(3,2,3,2);
        button.Height=34;
        return button;
    }
    void Blueprints(){
        var body=new StackPanel{Width=792};
        var head=new DockPanel();
        var close=CloseScreen();DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var search=new TextBox{Text=blueprintQuery,Width=180,Padding=new Thickness(7),Margin=new Thickness(4),ToolTip="Find a blueprint",
            Background=earth,Foreground=bright,CaretBrush=gold,VerticalAlignment=VerticalAlignment.Center};
        var find=new Grid();find.Children.Add(search);
        var hint=Line();hint.Margin=new Thickness(10,0,0,0);hint.IsHitTestVisible=false;
        hint.Children.Add(Sprite("build-directory",8,18));hint.Children.Add(Compact("Search plans",13,muted));
        find.Children.Add(hint);DockPanel.SetDock(find,Dock.Right);head.Children.Add(find);
        head.Children.Add(Heading("BUILD","Build"));body.Children.Add(head);
        var columns=TableLine(170,0,226);columns.Height=340;body.Children.Add(columns);
        var groups=new StackPanel();var items=new WrapPanel();var details=new DockPanel();
        var catalogue=new DockPanel();
        At(columns,0,WornPanel(groups));At(columns,1,WornPanel(catalogue));At(columns,2,WornPanel(details));
        groups.Children.Add(SectionBand("CATEGORIES"));
        var owners=Line();owners.HorizontalAlignment=HorizontalAlignment.Right;
        DockPanel.SetDock(owners,Dock.Top);catalogue.Children.Add(owners);
        string[] labels=["All","Mine","Hers"];
        for(int i=0;i<labels.Length;i++){
            int id=i;
            var line=Line();line.Children.Add(Sprite("build-directory",i+3,23));
            line.Children.Add(Compact(labels[i],13,bright,true));
            var owner=OptionButton(line,()=>{planOwner=id;Blueprints();},i==planOwner);
            owners.Children.Add(owner);
        }
        var scroll=new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        catalogue.Children.Add(scroll);
        void Branch(string label,FrameworkElement picture,bool selected,bool child,bool expanded,Action click)=>
            groups.Children.Add(TreeBranch(label,picture,selected,child,expanded,click));
        void Expand(BuildBranch branch){
            planTreeOpen=buildBranch!=branch || !planTreeOpen;
            if(buildBranch!=branch){blueprintCategory="";blueprintQuery="";}
            buildBranch=branch;Blueprints();
        }
        bool blocks=buildBranch==BuildBranch.Blocks,structures=buildBranch==BuildBranch.Structures;
        bool rail=buildBranch==BuildBranch.Rail;
        Branch("Multiblocks",Sprite("build-directory",1,24),blocks,false,blocks && planTreeOpen,()=>Expand(BuildBranch.Blocks));
        if(blocks && planTreeOpen){
            void Category(string title,FrameworkElement icon,string value){
                Branch(title,icon,blueprintCategory==value,true,false,()=>{
                    blueprintCategory=value;blueprintQuery="";Blueprints();
                });
            }
            Category("All",Sprite("build-directory",3,23),"");
            Category("Stations",ItemArt(Tile.Table,26),"Stations");
            Category("Machinery",ItemArt(Tile.Wheel3,26),"Machinery");
        }
        Branch("Structures",Sprite("build-directory",2,24),structures,false,structures && planTreeOpen,()=>Expand(BuildBranch.Structures));
        if(structures && planTreeOpen){
            void Group(string name,int first,Tile icon){
                bool active=StructureFirst==first;
                Branch(name,ItemArt(icon,26),active,true,false,()=>{
                    structureDesign=first;blueprintQuery="";Blueprints();
                });
            }
            Group("Village",0,Tile.Letterbox);
            Group("Colony",VillagePlan.Colony,Tile.VillageSign);
            Group("District",VillagePlan.District,Tile.DecorOakShingles);
        }
        Branch("Rail",ItemArt(Tile.FreightRail,24),rail,false,rail && planTreeOpen,()=>Expand(BuildBranch.Rail));
        if(rail && planTreeOpen){
            void RailGroup(string name,FrameworkElement icon,string category)=>
                Branch(name,icon,blueprintCategory==category,true,false,()=>{
                    blueprintCategory=category;blueprintQuery="";Blueprints();
                });
            RailGroup("All",Sprite("build-directory",3,23),"");
            RailGroup("Tracks",ItemArt(Tile.FreightRail,26),"Tracks");
            RailGroup("Signals",LandView.RailPreview(RailPlan.Signal,26),"Signals");
        }
        void Filter(){
            blueprintQuery=search.Text;
            hint.Visibility=blueprintQuery.Length==0?Visibility.Visible:Visibility.Collapsed;
            if(rail){RailChoices(items,details);return;}
            foreach(FrameworkElement b in items.Children)
                b.Visibility=planOwner==0 && ((string)b.Tag).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)
                    ?Visibility.Visible:Visibility.Collapsed;
            if(!items.Children.OfType<FrameworkElement>().Any(b=>b.Visibility==Visibility.Visible))
                details.Visibility=Visibility.Hidden;
            else{
                details.Visibility=Visibility.Visible;
                if(structures && items.Children[structureDesign-StructureFirst].Visibility!=Visibility.Visible){
                    // A filtered-out building must never be the placement target.
                    structureDesign=StructureFirst+items.Children.IndexOf(items.Children.OfType<Button>().First(b=>b.Visibility==Visibility.Visible));
                    items.Children.Clear();StructureChoices(items,details);
                    Filter();return;
                }
            }
        }
        search.TextChanged+=(_,_)=>Filter();
        void TileButton(Tile item,string title,bool active,Action select){
            var card=new StackPanel();card.Children.Add(BuildArt(item,43));
            var text=Compact(title,12,bright,true);text.Margin=new Thickness(0);text.TextAlignment=TextAlignment.Center;
            text.TextTrimming=TextTrimming.CharacterEllipsis;card.Children.Add(text);
            var tile=OptionButton(card,select,active);
            tile.Width=70;tile.Height=68;tile.Margin=new Thickness(2);tile.Padding=new Thickness(1);
            tile.ToolTip=title;tile.Tag=title;items.Children.Add(tile);
            OfferBinding(tile,item);
        }
        if(structures){
            StructureChoices(items,details);
            items.SizeChanged+=(_,_)=>{
                var active=(FrameworkElement)items.Children[structureDesign-StructureFirst];
                if(active.Visibility!=Visibility.Visible)return;
                double top=active.TranslatePoint(new Point(),items).Y;
                if(top<scroll.VerticalOffset || top+active.ActualHeight>scroll.VerticalOffset+scroll.ViewportHeight)
                    scroll.ScrollToVerticalOffset(Math.Max(0,top-active.ActualHeight));
            };
        }else if(blocks){
            var plans=ExplorerState.Plans.Where(t=>t is not (Tile.Watermill or Tile.Chest or Tile.Pedestal)).Where(kind=>blueprintCategory=="" ||
                (blueprintCategory=="Stations")==Valley.Station(kind)).ToArray();
            if(!plans.Contains(plan))plan=plans[0];
            foreach(var kind in plans)TileButton(kind,Label(kind),plan==kind,()=>{plan=kind;Blueprints();});
            var action=Line();
            action.Children.Add(ItemArt(Tile.BuilderHammer,23));
            action.Children.Add(Compact("Build",14,bright,true));
            var choose=OptionButton(action,()=>{
                placeStructure=false;Walker.BuildChoice=plan;Changed();Navigate(ActionId.Resume);
            },true);
            System.Windows.Automation.AutomationProperties.SetName(choose,"Build");
            DockPanel.SetDock(choose,Dock.Bottom);details.Children.Add(choose);
            var summary=new StackPanel();details.Children.Add(summary);
            summary.Children.Add(SectionBand("SELECTED"));
            var row=Line();row.Children.Add(BuildArt(plan,52));row.Children.Add(Text(Label(plan),14,gold,true));
            summary.Children.Add(row);
            int count=Walker.Bag.GetValueOrDefault(plan);
            summary.Children.Add(SectionBand("REQUIRED",count>0?$"{count} built":null));
            var stock=Walker.Supplies(Land);
            if(count==0)foreach(var tool in ExplorerState.Recipes[plan].Tools){
                var line=Line();line.Children.Add(ItemArt(tool,32));
                var info=new StackPanel();
                info.Children.Add(Compact(Label(tool),13,bright));
                bool have=stock.HasTool(tool);
                info.Children.Add(Compact(have?"Reusable":"Missing",12,ChangeColour(have?1:-1)));
                line.Children.Add(info);summary.Children.Add(line);
            }
            foreach(var cost in ExplorerState.Recipes[plan].Parts){
                var line=Line();line.Children.Add(ItemArt(cost.Choices[0],32));
                int have=stock.Available(cost);
                line.Children.Add(Compact(Label(cost.Choices[0]),13,bright));
                line.Children.Add(Compact($"{have} / {cost.Count}",13,Walker.Creative || have>=cost.Count?gold:muted,true));
                line.ToolTip=string.Join(" or ",cost.Choices.Select(Label));summary.Children.Add(line);
            }
        }
        Filter();FitPanel(body,true);
    }
}
