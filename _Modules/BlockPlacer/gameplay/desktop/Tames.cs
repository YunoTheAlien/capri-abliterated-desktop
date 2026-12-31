using BlockPlacer.Gameplay;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Numerics;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    long? selectedAnimal,confirmRelease;
    string tameQuery="";
    bool sortByName;
    Cell? openStand;
    double rosterScroll;
    string tameMessage="";
    void OpenTames(long? id=null,Cell? stand=null){
        noticePanel.Visibility=Visibility.Collapsed;
        openStand=stand;tameQuery="";
        selectedAnimal=stand is Cell cell?Land.Animals.Displayed(cell)?.Id:id;
        confirmRelease=null;rosterScroll=0;tameMessage="";
        OpenPanel(PanelId.Tames);
    }
    static string ModeName(Behaviour b)=>b switch{
        Behaviour.Display=>"On display",Behaviour.Stored=>"In crystal",Behaviour.Follow=>"Following",
        Behaviour.Sit=>"Sitting",Behaviour.Wander=>"Wandering",_=>"Wild"
    };
    static Button RosterEntry(FrameworkElement portrait,string name,string detail,string range,FrameworkElement icon,
        string status,bool selected,Action choose){
        var row=TableLine(51,0,29);At(row,0,portrait);
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var label=Compact(name,14,bright,true);label.TextTrimming=TextTrimming.CharacterEllipsis;
        names.Children.Add(label);
        if(detail.Length>0)names.Children.Add(Compact(detail,12,muted));
        names.Children.Add(Compact(range,12,muted));
        At(row,1,names);
        var badge=new Border{Child=icon,VerticalAlignment=VerticalAlignment.Center,Background=Ink("9B1D1006"),
            CornerRadius=new CornerRadius(4),BorderBrush=wornEdge,BorderThickness=new Thickness(1),Height=30,ToolTip=status};
        At(row,2,badge);
        var pick=OptionButton(row,choose,selected);
        System.Windows.Automation.AutomationProperties.SetName(pick,name+", "+status);
        pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;pick.Padding=new Thickness(2);
        return pick;
    }
    void TamePanel(){
        if(openStand is Cell converter && Land.Block(converter)==Tile.SoulConverter){ConverterPanel(converter);return;}
        var animals=Land.Animals;
        var display=openStand is Cell socket?animals.Displayed(socket):null;
        var list=animals.Tames(Seat).OrderBy(a=>!sortByName && a.Out?Vector3.DistanceSquared(a.Feet,Walker.Feet):float.MaxValue)
            .ThenBy(a=>a.Name).ToArray();
        var current=list.FirstOrDefault(a=>a.Id==selectedAnimal)??list.FirstOrDefault();
        selectedAnimal=current?.Id;
        bool roster=current!=null && openStand==null;
        var body=new StackPanel{Width=roster?808:665};
        var head=new DockPanel();
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var search=new TextBox{Text=tameQuery,Width=153,Foreground=bright,CaretBrush=gold,Padding=new Thickness(6,4,4,4),
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3),Background=Ink("AE110C07"),BorderBrush=rim};
        if(roster){
            var order=OptionButton(sortByName?"Name   ▾":"Closest first   ▾",()=>{sortByName=!sortByName;rosterScroll=0;TamePanel();});
            order.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(order,Dock.Right);head.Children.Add(order);
            var box=new Grid();box.Children.Add(search);
            System.Windows.Automation.AutomationProperties.SetName(search,"Search tames");
            var hint=SearchHint("Search tames");
            void RefreshHint()=>hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            RefreshHint();search.TextChanged+=(_,_)=>RefreshHint();box.Children.Add(hint);
            DockPanel.SetDock(box,Dock.Right);head.Children.Add(box);
        }
        string leaf=openStand==null?"Tames":"Rune pedestal";
        head.Children.Add(Heading(leaf.ToUpperInvariant(),leaf,openStand!=null));
        body.Children.Add(head);
        var grid=roster?TableLine(249,284,0):TableLine(240,0);grid.Height=roster?394:362;body.Children.Add(grid);
        var left=new DockPanel();
        var title=SectionBand("YOUR TAMES",list.Length.ToString());
        DockPanel.SetDock(title,Dock.Top);left.Children.Add(title);
        var rows=new StackPanel();
        var scroller=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        left.Children.Add(scroller);At(grid,0,WornPanel(left));
        void Again(string message=""){
            rosterScroll=scroller.VerticalOffset;tameMessage=message;RefreshAnimals();Changed();TamePanel();
        }
        var entries=new List<(Animal pet, Button row)>();
        foreach(var a in list){
            FrameworkElement icon=a.Out?Sprite("tame-actions",a.Mode switch{Behaviour.Sit=>2,Behaviour.Wander=>3,_=>4},22):ItemArt(a.Soul,25);
            var pick=RosterEntry(LandView.Portrait(a.Kind,48,48,32,a.Mutated,palette:a.Coat,look:LookFor(a)),
                a.Name,a.Name!=a.Form.Name?a.Form.Name:"",a.Out?Math.Round(Vector3.Distance(Walker.Feet,a.Feet))+" blocks":ModeName(a.Mode),
                icon,ModeName(a.Mode),a==current,()=>{selectedAnimal=a.Id;confirmRelease=null;Again();});
            pick.ToolTip=$"{a.Form.Name}   ·   {ModeName(a.Mode)}   ·   {a.Coat}";
            rows.Children.Add(pick);entries.Add((a,pick));
        }
        scroller.ScrollToVerticalOffset(rosterScroll);
        if(roster){
            var empty=Compact("No matches",13,muted);rows.Children.Add(empty);
            void Filter(){
                int count=0;
                foreach(var (animal,item) in entries){
                    bool match=animal.Name.Contains(tameQuery,StringComparison.OrdinalIgnoreCase) ||
                        animal.Form.Name.Contains(tameQuery,StringComparison.OrdinalIgnoreCase);
                    item.Visibility=match?Visibility.Visible:Visibility.Collapsed;
                    if(match)count++;
                }
                empty.Visibility=count==0?Visibility.Visible:Visibility.Collapsed;
                // A filtered-out pet must never receive an order intended for a search result.
                bool visible=entries.Any(e=>e.pet==current && e.row.Visibility==Visibility.Visible);
                foreach(FrameworkElement element in grid.Children)
                    if(Grid.GetColumn(element)>0)element.IsEnabled=visible;
            }
            CompanionCard(grid,current!,msg=>Again(msg));Filter();
            search.TextChanged+=(_,_)=>{tameQuery=search.Text;Filter();scroller.ScrollToTop();};
            FitPanel(body,true);
            return;
        }
        var right=new StackPanel();At(grid,1,WornPanel(right));
        if(list.Length==0){
            rows.Children.Add(ItemArt(Tile.Pedestal,139));
            rows.Children.Add(Text("No tames yet",15,gold,true));
            var help=Text("Right-click a wild animal with a soul crystal. Aim for its body.",14,bright);
            help.TextWrapping=TextWrapping.Wrap;rows.Children.Add(help);
            right.Children.Add(Text("SOUL CRYSTALS",16,bright,true));
            foreach(var (kind,power) in Wildlife.Crystals){
                var line=Line();line.Children.Add(ItemArt(kind,67));
                var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                words.Children.Add(Compact(power.Name,15,gold,true));
                words.Children.Add(Compact(kind switch{
                    Tile.SoulCrystal=>"Stone spot   ·   Small wildlife",
                    Tile.BlueCrystal=>"Work table   ·   Foxes and smaller",
                    _=>"Forge   ·   Highest power"
                },13,bright));
                line.Children.Add(words);right.Children.Add(Plate(line,3));
            }
            right.Children.Add(Text("First crystal   ·   2 flint, 1 clay, 1 berry",14,bright));
        }else if(current is Animal pet){
            var nameRow=TableLine(0,88);
            var name=new TextBox{Text=pet.Name,MaxLength=24,FontSize=16,Foreground=bright,CaretBrush=gold,
                Padding=new Thickness(6,3,6,3),Background=Ink("95160B04"),BorderBrush=wornEdge,Margin=new Thickness(3)};
            At(nameRow,0,name);At(nameRow,1,Pick("Rename",()=>Again(animals.Rename(Seat,pet.Id,name.Text)?"":"Choose a name")));
            right.Children.Add(nameRow);
            bool docked=display==pet;
            var preview=TableLine(199,0);preview.Height=docked?132:166;
            At(preview,0,LandView.Portrait(pet.Kind,195,preview.Height-6,42,pet.Mutated,palette:pet.Coat,look:LookFor(pet)));
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(Compact((pet.Young?"Young ":"")+pet.Form.Name,15,gold,true));
            info.Children.Add(Compact($"Coat   {pet.Coat}",13,bright));
            info.Children.Add(Compact($"{ModeName(pet.Mode)}   ·   {pet.Temper}",13,bright));
            info.Children.Add(Compact($"Health   {pet.Health} / {pet.MaxHealth}",13,pet.Has(Rune.Vitality)?ChangeColour(1):bright));
            if(pet.SpeedBonus>0)info.Children.Add(Compact($"Speed   +{pet.SpeedBonus}%",13,ChangeColour(1)));
            var power=Line();power.Children.Add(ItemArt(pet.Soul,35));
            power.Children.Add(Compact(Wildlife.Crystals[pet.Soul].Name,12,bright));
            info.Children.Add(power);
            if(!docked){
                var food=AnimalFood.Meal(pet.Kind,pet.Mutated);
                var line=Line();line.Children.Add(ItemArt(food,22));
                line.Children.Add(Compact(pet.Fed?"Fed · shorter rest":Label(food),12,pet.Fed?ChangeColour(1):gold));
                line.ToolTip=Label(food)+" · Feed in the world to halve rest after the next birth.";
                info.Children.Add(line);
            }
            if(pet.Out || pet.Stand!=null && !docked){
                var at=pet.Stand??Cell.At(pet.Feet);
                info.Children.Add(Compact($"X {at.X}    Y {at.Y}    Z {at.Z}",12,muted));
            }
            At(preview,1,info);right.Children.Add(preview);
            void Order(Behaviour mode,bool call=false){
                confirmRelease=null;
                var error=animals.Order(Land,Walker,Seat,pet.Id,mode,openStand,call);
                Again(error??"");
            }
            if(openStand is Cell standAt){
                if(docked)RunePanel(right,pet,standAt,Again);
                else{
                    var stand=Pick(display!=null?"Pedestal occupied":"Display crystal",()=>Order(Behaviour.Display));
                    stand.IsEnabled=display==null && pet.Stand==null;
                    right.Children.Add(stand);
                    right.Children.Add(Text("Display a companion to add runes.",13,muted));
                }
                if(docked)right.Children.Add(Pick("Take crystal",()=>Order(Behaviour.Stored)));
                right.Children.Add(Compact(tameMessage.Length!=0?tameMessage:docked?
                    "Uses your pack, then nearby chests.":"",13,gold));
                FitPanel(body,true);
                return;
            }
        }
        FitPanel(body,true);
    }

    void BindRecall(FrameworkElement icon,Animal animal,Action<string> refresh){
        var home=animal.Soul;
        if(!animal.Out)return;
        icon.Cursor=System.Windows.Input.Cursors.Hand;
        icon.ToolTip=animal.Name+"  ·  Right-click to return to crystal";
        StorageRightClick(icon,()=>{
            var error=Land.Animals.ReturnToCrystal(journey!,Seat,animal.Id,home);
            if(error==null && beacon==animal.Id)beacon=null;
            refresh(error??"");
        });
    }
    static void RosterStat(Panel facts,string label,string value,Brush? ink=null,int width=76){
        var row=TableLine(width,0);row.Height=21;
        At(row,0,Compact(label,13,muted));At(row,1,Compact(value,13,ink??bright,true));
        facts.Children.Add(row);
    }
    void CompanionCard(Grid grid,Animal pet,Action<string> refresh){
        var centre=new StackPanel();var facts=new StackPanel();
        At(grid,1,WornPanel(centre));At(grid,2,WornPanel(facts));
        var nameRow=TableLine(0,74);
        var name=new TextBox{Text=pet.Name,MaxLength=24,FontSize=15,Foreground=bright,CaretBrush=gold,
            Padding=new Thickness(5,4,4,3),Background=Ink("95160B04"),BorderBrush=wornEdge,Margin=new Thickness(2)};
        At(nameRow,0,name);At(nameRow,1,OptionButton("Rename",()=>refresh(Land.Animals.Rename(Seat,pet.Id,name.Text)?"":"Choose a name")));
        centre.Children.Add(nameRow);
        var portrait=WornPanel(LandView.Portrait(pet.Kind,237,203,42,pet.Mutated,palette:pet.Coat,look:LookFor(pet)),2);
        var stage=new Grid();stage.Children.Add(portrait);
        var gear=BeltControl(new Border(),"Tame equipment, "+pet.Name,()=>OpenFitting(pet));
        gear.Opacity=0;
        stage.Children.Add(gear);centre.Children.Add(stage);
        void Order(Behaviour mode,bool call=false){
            confirmRelease=null;
            var error=Land.Animals.Order(Land,Walker,Seat,pet.Id,mode,null,call);
            if(error==null && mode==Behaviour.Wild)tameLooks.Remove(pet);
            if(!pet.Out && beacon==pet.Id)beacon=null;
            refresh(error??"");
        }
        Button Action(int icon,string label,Action act,bool selected=false){
            var line=Line();line.Children.Add(Sprite("tame-actions",icon,20));line.Children.Add(Compact(label,12));
            var b=OptionButton(line,act,selected);
            b.Padding=new Thickness(1,4,1,4);
            b.IsEnabled=pet.Stand==null;
            return b;
        }
        var modes=new UniformGrid{Columns=3};
        foreach(var (mode,icon) in new[]{(Behaviour.Sit,2),(Behaviour.Wander,3),(Behaviour.Follow,4)})
            modes.Children.Add(Action(icon,mode.ToString(),()=>Order(mode),pet.Mode==mode));
        centre.Children.Add(modes);
        var shortcuts=new UniformGrid{Columns=2};
        var ping=OptionButton("Highlight",()=>{
            beacon=pet.Id;beaconUntil=clock.ElapsedMilliseconds+20000;
            refresh("Marked for 20 seconds");
        });
        ping.ToolTip="Ping for 20 seconds within 100 blocks";ping.IsEnabled=pet.Out;
        shortcuts.Children.Add(ping);
        shortcuts.Children.Add(OptionButton("Field guide",()=>OpenGuide(pet.Kind)));
        centre.Children.Add(shortcuts);
        var hint=Compact(tameMessage.Length>0?tameMessage:pet.Stand!=null?"Take the crystal from its pedestal.":"",12,gold);
        hint.TextWrapping=TextWrapping.Wrap;centre.Children.Add(hint);

        facts.Children.Add(Text((pet.Young?"Young ":"")+pet.Form.Name,16,gold,true));
        facts.Children.Add(Compact(ModeName(pet.Mode)+"  ·  "+pet.Temper,13,muted));
        facts.Children.Add(SectionBand("CONDITION"));
        void Stat(string label,string value,Brush? ink=null)=>RosterStat(facts,label,value,ink);
        Stat("Health",$"{pet.Health} / {pet.MaxHealth}",ChangeColour(1));
        Stat("Hunger",pet.Fed?"Fed":"Unfed");
        Stat("Armour","None");
        if(pet.SpeedBonus>0)Stat("Speed",$"+{pet.SpeedBonus}%",ChangeColour(1));
        Stat("Coat",pet.Coat.ToString());
        if(pet.Out || pet.Stand!=null){
            var at=pet.Stand??Cell.At(pet.Feet);
            Stat("Position",$"{at.X}, {at.Y}, {at.Z}");
        }
        facts.Children.Add(SectionBand("CRYSTAL AND FOOD"));
        void Item(Tile type,string label,string note){
            var line=Line();line.ToolTip=note;line.Background=Brushes.Transparent;line.Children.Add(ItemArt(type,30));line.Children.Add(Compact(label,13,gold));facts.Children.Add(line);
        }
        Item(pet.Soul,Wildlife.Crystals[pet.Soul].Name,"One animal per crystal");
        BindRecall((FrameworkElement)facts.Children[^1],pet,refresh);
        var food=AnimalFood.Meal(pet.Kind,pet.Mutated);
        Item(food,Label(food),"Restore health and halve rest after the next birth");
        var treat=AnimalFood.Treat(pet.Kind,pet.Mutated);
        Item(treat,pet.HasTreat?"Ready for a partner":Label(treat),"Give one treat to each of two nearby fully grown animals");
        var commands=new UniformGrid{Columns=2,Margin=new Thickness(0,5,0,0)};
        commands.Children.Add(Action(0,"Call",()=>Order(Behaviour.Follow,true)));
        commands.Children.Add(Action(1,confirmRelease==pet.Id?"Confirm":"Release",()=>{
            if(confirmRelease==pet.Id)Order(Behaviour.Wild);
            else{confirmRelease=pet.Id;refresh(pet.Runes==Rune.None?"Spend crystal and release?":"Spend crystal and remove runes?");}
        },confirmRelease==pet.Id));
        facts.Children.Add(commands);
    }

    void RunePanel(StackPanel right,Animal pet,Cell at,Action<string> refresh){
        var sources=Walker.Supplies(Land);
        foreach(var (rune,rule) in Wildlife.Inscriptions){
            var row=TableLine(0,131,97);
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            words.Children.Add(Compact(rule.Name,14,bright,true));
            words.Children.Add(Compact(rule.Bonus,13,ChangeColour(1)));
            At(row,0,words);
            if(pet.Has(rune)){
                At(row,2,Compact("✓ Applied",13,ChangeColour(1),true));
            }else{
                var costs=Line();
                bool ready=true;
                foreach(var part in rule.Cost.Parts){
                    var kind=part.Choices[0];
                    int available=sources.Available(part);
                    bool enough=available>=part.Count || Walker.Creative;
                    var count=Compact(part.Count.ToString(),14,enough?bright:ChangeColour(-1),true);
                    var art=ItemArt(kind,30);
                    count.ToolTip=art.ToolTip=$"{Label(kind)}  ·  {available} / {part.Count}";
                    costs.Children.Add(art);costs.Children.Add(count);
                    ready&=enough;
                }
                At(row,1,costs);
                var apply=Pick("Apply",()=>{
                    string? error=Land.Animals.Inscribe(Land,Walker,Seat,pet.Id,at,rune);
                    DrawBelt();
                    refresh(error??rule.Name+" applied");
                },ready);
                apply.IsEnabled=ready;apply.ToolTip=rule.Name+"  ·  "+rule.Bonus;
                System.Windows.Automation.AutomationProperties.SetName(apply,"Apply "+rule.Name+", "+rule.Bonus);
                At(row,2,apply);
            }
            row.Height=37;right.Children.Add(Plate(row,2));
        }
    }
}
