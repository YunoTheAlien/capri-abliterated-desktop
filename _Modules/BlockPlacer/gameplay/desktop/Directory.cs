using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    int Experience=>Walker.Gathered+Walker.Built;
    FrameworkElement ProgressLine(){
        var line=TableLine(79,0,74);line.Height=30;
        var level=Line();level.Children.Add(Sprite("stats-condition",7,19));
        level.Children.Add(Compact("Level "+(1+Experience/80),13,bright,true));At(line,0,level);
        var bar=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        bar.Children.Add(Compact($"EXP  {Experience%80} / 80",12));
        bar.Children.Add(new ProgressBar{Maximum=80,Value=Experience%80,Height=6,Foreground=gold,
            BorderBrush=rim,Background=Ink("241805"),Margin=new Thickness(4,2,4,1)});
        At(line,1,bar);
        At(line,2,Compact("★ Skills "+Experience/80,12,gold));
        return Plate(line,2);
    }
    // A single thin annular segment, rotated about the exact centre. Avoid
    // rounding individual rectangle positions on smaller displays.
    static readonly Geometry segment=Geometry.Parse("M 27.3,1 A 26,26 0 0 1 39.3,4.1 L 36.6,8.7 A 20.7,20.7 0 0 0 27.3,6.3 Z");
    static FrameworkElement Ring(string name,int sprite,string value,double amount,string colour,bool hud,FrameworkElement? icon=null){
        var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var plate=new Grid{Width=54,Height=54,UseLayoutRounding=false,SnapsToDevicePixels=false};
        plate.Children.Add(new Ellipse{Fill=Ink("DA1B110B"),Stroke=Ink("180F07"),StrokeThickness=1});
        int count=(int)Math.Round(Math.Clamp(amount,0,1)*12);
        var ink=Ink(colour);
        for(int i=0;i<12;i++){
            plate.Children.Add(new System.Windows.Shapes.Path{Data=segment,Fill=i<count?ink:Ink("584A3E"),
                Stretch=Stretch.None,Width=54,Height=54,RenderTransform=new RotateTransform(i*30,27,27)});
        }
        var centre=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        centre.Children.Add(icon??Sprite("hotbar-hud",sprite,16));
        var v=Text(value,11,bright,true);v.Margin=new Thickness(0);v.HorizontalAlignment=HorizontalAlignment.Center;
        centre.Children.Add(v);plate.Children.Add(centre);stack.Children.Add(plate);
        if(!hud){
            var caption=Compact(name,12);caption.HorizontalAlignment=HorizontalAlignment.Center;
            stack.Children.Add(caption);
        }
        return stack;
    }
    int FoodShown=>(int)Math.Ceiling(Walker.Food);
    static FrameworkElement ResidentCondition(int armour,int hearts,int limit){
        var rings=new UniformGrid{Rows=1};
        rings.Children.Add(Ring("Friendship",0,$"{hearts}/{limit}",hearts/(double)limit,"6CCF54",false));
        rings.Children.Add(Ring("Armour",2,armour.ToString(),Math.Min(1,armour/20d),"4CB5FF",false));
        return ConditionPanel(rings);
    }
    FrameworkElement ConditionRings(int[] stats,bool hud=false){
        var rings=new UniformGrid{Rows=1};
        int health=Walker.Health(stats[0]);
        rings.Children.Add(Ring("Health",0,health+"/"+stats[0],health/(double)stats[0],health*4<=stats[0]?"F55747":"6CCF54",hud));
        rings.Children.Add(Ring("Hunger",1,$"{FoodShown}/{ExplorerState.Full}",FoodShown/(double)ExplorerState.Full,"F8BA37",hud));
        rings.Children.Add(Ring("Armour",2,stats[1].ToString(),Math.Min(1,stats[1]/20d),"4CB5FF",hud));
        if(hud && AirShown>=0){
            var bubbles=new Path{Width=17,Height=16,Stroke=Ink("C2F8FF"),StrokeThickness=1.5,
                Data=Geometry.Parse("M 11,10 A 5,5 0 1 1 1,10 A 5,5 0 1 1 11,10 M 16,4 A 3,3 0 1 1 10,4 A 3,3 0 1 1 16,4 M 3,10 Q 3,8 5,8")};
            rings.Children.Add(Ring("Breath",0,AirShown+"s",AirShown/10d,AirShown<=2?"F55747":"52DBEB",true,bubbles));
        }
        return rings;
    }
    FrameworkElement Condition(int[] stats)=>ConditionPanel(ConditionRings(stats));
    static FrameworkElement ConditionPanel(FrameworkElement rings){
        var column=new StackPanel();column.Children.Add(Compact("CONDITION",11,muted,true));
        column.Children.Add(rings);return Plate(column,3);
    }
    // The open screen's plate: a stack dragged out past it drops to the ground.
    FrameworkElement? panelFrame;
    void FitPanel(UIElement content,bool enlarge=false,double reserveHeight=0){
        if(content is FrameworkElement panelBody)
            panelBody.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
        var framed=Plate(content,8);
        panelFrame=framed;
        if(reserveHeight>0)framed.Margin=new Thickness(3,3,3,3+reserveHeight);
        var view=new Viewbox{Child=framed,Stretch=Stretch.Uniform,StretchDirection=enlarge?StretchDirection.Both:StretchDirection.DownOnly,MaxWidth=enlarge?875:944,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        string key=State.Page==BlockPlacer.Gameplay.Page.Storage?"Storage":panel switch{
            PanelId.Video or PanelId.PlayerSettings or PanelId.Keys or PanelId.Sound or PanelId.Skins or PanelId.Company or PanelId.Creative or PanelId.Checkpoint=>"Settings",
            _=>panel.ToString()};
        overlay.Child=Floating(view,key);
    }
    void DirectoryPanel(){
        var body=new StackPanel{Width=870};
        bool home=panel==PanelId.Home,status=panel==PanelId.Status;
        var header=new DockPanel{Margin=new Thickness(4,0,4,6)};
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var results=new List<(Button Button,string Title)>();
        var search=new TextBox{Width=200,Background=Ink("A5120D09"),Foreground=bright,BorderBrush=rim,
            Padding=new Thickness(7,5,5,5),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Search screens"};
        var placeholder=Text("⌕   Search screens",14,muted);placeholder.IsHitTestVisible=false;
        var fieldBox=new Grid{Margin=new Thickness(4,3,5,3)};
        fieldBox.Children.Add(search);fieldBox.Children.Add(placeholder);
        if(home){DockPanel.SetDock(fieldBox,Dock.Right);header.Children.Add(fieldBox);}
        string leaf=panel switch{PanelId.Status=>"Player",PanelId.Map=>"Map",PanelId.Worlds=>"Worlds",
            PanelId.Checkpoint=>"Save & load",_=>"Home"};
        header.Children.Add(Heading(leaf.ToUpperInvariant(),leaf));
        body.Children.Add(header);
        var columns=new UniformGrid{Rows=1};body.Children.Add(columns);
        StackPanel Section(string caption){
            var col=new StackPanel();var head=Text(caption,17,bright,true);
            col.Children.Add(head);
            col.Children.Add(new Border{Height=1,Background=wornEdge,Margin=new Thickness(3,0,3,4)});
            columns.Children.Add(Plate(col,6));return col;
        }
        void Entry(StackPanel col,int icon,string label,Action? action=null){
            var line=new DockPanel();line.Children.Add(label switch{
                "Field guide"=>Sprite("navigation",2,34),"Crafting"=>ItemArt(Tile.Table,34),
                "Build"=>ItemArt(Tile.BuilderHammer,34),_=>Sprite("directory-icons",icon,34,5)});
            var arrow=Text("›",18,muted);DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
            line.Children.Add(Text(label,15,bright,true));
            var b=Pick(line,()=>action?.Invoke());
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(6,2,6,2);
            b.Margin=new Thickness(3,2,3,2);
            if(action==null){b.IsEnabled=false;b.ToolTip="Planned for the native game";ToolTipService.SetShowOnDisabled(b,true);}
            col.Children.Add(b);results.Add((b,label));
        }
        void Fact(StackPanel col,string label,string value,int icon){
            var line=new DockPanel{Height=33};
            line.Children.Add(Sprite("directory-icons",icon,26,5));
            var val=Compact(value,14,gold,true);DockPanel.SetDock(val,Dock.Right);line.Children.Add(val);
            line.Children.Add(Compact(label,14));col.Children.Add(line);
        }
        if(home || status){
            Appearance();
            var left=Section("PLAYER");
            var card=new DockPanel();
            card.Children.Add(Showcase(Appearance(),91,86,19,true));
            var who=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            who.Children.Add(Text(NeonSeat?"Neon":"Explorer",17,bright,true));
            who.Children.Add(Compact("Level "+(Experience/80+1),13));
            who.Children.Add(Compact($"EXP   {Experience%80} / 80",12,muted));
            who.Children.Add(new ProgressBar{Height=7,Maximum=80,Value=Experience%80,Background=Ink("261909"),BorderBrush=rim,Foreground=gold,Margin=new Thickness(4)});
            card.Children.Add(who);
            var profile=Pick(card,()=>OpenPanel(PanelId.Status));
            profile.Padding=new Thickness(2);profile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            profile.ToolTip="Player status";left.Children.Add(profile);
            if(home)left.Children.Add(Condition(Totals()));
            else Entry(left,3,"Status",()=>OpenPanel(PanelId.Status));
            Entry(left,0,"Equipment",()=>OpenPanel(PanelId.Player));
            Entry(left,1,"Storage",()=>Navigate(ActionId.Storage));
            Entry(left,2,"Tames",()=>OpenTames());
            if(home)Entry(left,2,"Field guide",OpenGuide);
            Entry(left,3,"Advancements");
            var cell=Cell.At(Walker.Feet);
            if(status){
                var mid=Section("STATUS");mid.Children.Add(Condition(Totals()));
                mid.Children.Add(Text("PROGRESSION",13,muted,true));
                mid.Children.Add(ProgressLine());
                mid.Children.Add(Text("CURRENT",13,muted,true));
                Fact(mid,Region,Walker.Creative?"Creative":"Survival",7);
                Fact(mid,"Position",$"{cell.X}, {cell.Y}, {cell.Z}",11);
                Fact(mid,"In hand",Label(Walker.Held()),4);
                var right=Section("TIME IN WORLD");
                Fact(right,"Time played",TimeSpan.FromSeconds(Walker.Seconds).ToString(@"hh\:mm\:ss"),9);
                Fact(right,"Distance",$"{Walker.Distance:N0} m",11);
                Fact(right,"Gathered",Walker.Gathered.ToString(),1);
                Fact(right,"Built",Walker.Built.ToString(),4);
                Fact(right,"Seed",Land.Seed.ToString(),7);
                Fact(right,"Tames",Land.Animals.Tames(Seat).Count().ToString(),2);
                Entry(right,11,"Map",()=>OpenPanel(PanelId.Map));
            }else{
                var mid=Section("CREATE");
                Entry(mid,8,"Build",()=>OpenPanel(PanelId.Build));
                Entry(mid,4,"Crafting",()=>OpenCraft());
                Entry(mid,6,"Skin library");Entry(mid,7,"Block editor",EnterBlockEditor);
                Entry(mid,8,"Blueprinting",()=>{draftPrint=null;noticePanel.Visibility=Visibility.Collapsed;OpenPanel(PanelId.Blueprinting);});
                Entry(mid,5,"Animation Maker",()=>StartStudio(false));
                mid.Children.Add(Text("RECENT",13,muted,true));
                var recent=Walker.Bag.Keys.Reverse().Take(3).ToList();
                if(recent.Count==0)Fact(mid,Region,"Seed "+Land.Seed,11);
                foreach(var item in recent){
                    var line=Line();line.Children.Add(ItemArt(item,28));line.Children.Add(Text(Label(item),14));
                    if(!CanBind(item)){mid.Children.Add(line);continue;}
                    var recentItem=BeltControl(line,Label(item)+", recent",()=>{Walker.Equip(item);Changed();DrawBelt();});
                    recentItem.HorizontalContentAlignment=HorizontalAlignment.Left;
                    OfferBinding(recentItem,item);mid.Children.Add(recentItem);
                }
                var right=Section("WORLD & SYSTEM");
                Entry(right,9,"Continue",()=>Navigate(ActionId.Resume));
                Entry(right,10,"Save & load",()=>OpenPanel(PanelId.Checkpoint));
                Entry(right,11,"Worlds",()=>OpenPanel(PanelId.Worlds));
                Entry(right,4,"All villages",()=>OpenVillages());
                Entry(right,11,"Map",()=>OpenPanel(PanelId.Map));
                Entry(right,12,"Mods");Entry(right,13,"Settings",()=>OpenPanel(PanelId.Keys));
                right.Children.Add(Text("PLAY AS",13,muted,true));
                var pair=new UniformGrid{Rows=1};
                pair.Children.Add(Pick("You",()=>{if(NeonSeat)SwitchPlayer();},!NeonSeat));
                pair.Children.Add(Pick("Neon",()=>{if(!NeonSeat)SwitchPlayer();},NeonSeat));
                right.Children.Add(pair);
            }
        }else{
            body.Width=412;
            var menu=Section("DESTINATIONS");
            {
                Entry(menu,7,"Riverside",()=>Visit(false));
                Entry(menu,11,"Crystal Basin",()=>Visit(true));
                if(Land.CrystalZone)Entry(menu,11,"Ocean well",()=>{
                    if(!Walker.VisitWell(Land,journey!.Players[1-Seat])){Notice("Landing blocked");return;}
                    mapKey=null;lastSky=-1;Changed();Navigate(ActionId.Resume);
                });
                if(Land.CrystalZone)Entry(menu,11,Walker.Feet.Y<0?"Basin surface":"Crystal Groves",()=>{
                    if(!Walker.VisitGroves(Land,journey!.Players[1-Seat])){Notice("Landing blocked");return;}
                    mapKey=null;lastSky=-1;Changed();Navigate(ActionId.Resume);
                });
                menu.Children.Add(Compact("Separate packs and tames   ·   Crystal wildlife at night",13,muted));
                if(!FlatTour && !stationTest && !practice && !reviewYard){
                    menu.Children.Add(SectionBand("PLAY TOGETHER","Local and LAN"));
                    Entry(menu,11,"Host "+Region,()=>OpenShared(true));
                    Entry(menu,9,"Join game",()=>OpenShared(false));
                    var hint=Text("Play on this PC or invite someone on your network. The guest uses the host’s Neon position and inventory.",13,muted);
                    hint.TextWrapping=TextWrapping.Wrap;menu.Children.Add(hint);
                }
            }
        }
        search.TextChanged+=(_,_)=>{
            string query=search.Text.Trim();
            placeholder.Visibility=query.Length==0?Visibility.Visible:Visibility.Hidden;
            foreach(var (button,label) in results)
                button.Opacity=label.Contains(query,StringComparison.OrdinalIgnoreCase)?1:.26;
        };
        search.KeyDown+=(_,e)=>{
            if(e.Key!=System.Windows.Input.Key.Enter || search.Text.Trim().Length==0)return;
            results.FirstOrDefault(t=>t.Button.IsEnabled && t.Button.Opacity==1).Button?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            e.Handled=true;
        };
        FitPanel(body);
    }
}
