using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    sealed record MapPin(string Name,int X,int Y,int Z);
    sealed record MapOptions(int Zoom,bool Mobs,bool Pins,MapPin[] Places);
    MapOptions chart=new(1,true,true,[]);
    bool mapTools,mapPins;
    System.Numerics.Vector3? mapCentre;
    double? mapScale;
    internal Cell MapFocus=>Cell.At(mapCentre??Walker.Feet) with{Y=Cell.At(Walker.Feet).Y};
    Cell? marker;
    string PinFile=>$"map-{Land.Seed}-{Land.CrystalZone}-{Seat}.json";
    void OpenChart(){
        mapTools=mapPins=false;marker=null;
        mapCentre=Walker.Feet;mapScale=null;
        var saved=LoadLocal<MapOptions>(PinFile);
        chart=saved is {Zoom:>=0 and <=3,Places.Length:<=100} && saved.Places.All(p=>p is {Name.Length:>0 and <=24})?
            saved:new(1,true,true,[]);
    }
    void MapScreen(){
        var focus=MapFocus;
        var player=Cell.At(Walker.Feet);
        int side=new[]{181,121,81,41}[chart.Zoom];
        const int size=483;
        var layers=new Grid();overlay.Child=layers;
        var main=new StackPanel{Width=749};
        var head=new DockPanel();main.Children.Add(head);
        var closeMap=CloseScreen();DockPanel.SetDock(closeMap,Dock.Right);head.Children.Add(closeMap);
        void Tools(bool pins){mapTools=true;mapPins=pins;MapScreen();}
        var railway=VillageButton("Train map",()=>{mapScale??=(double)size/side;ExpandedRailMap(true);},false,ItemArt(Tile.FreightRail,18));
        DockPanel.SetDock(railway,Dock.Right);head.Children.Add(railway);
        head.Children.Add(Heading("MAP","Map"));
        var board=new Grid{Height=size};
        var image=MapImage(side,size,focus);
        image.HorizontalAlignment=HorizontalAlignment.Left;
        var marks=new Canvas{Width=size,Height=size,HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false,ClipToBounds=true};
        void Mark(int x,int z,string glyph,Brush colour,string name=""){
            double a=(x-(double)focus.X)*size/side+size*.5,b=(z-(double)focus.Z)*size/side+size*.5;
            if(a<0 || b<0 || a>=size || b>=size)return;
            TextBlock Tag(string text){
                var tag=Compact(text,14,colour,true);
                tag.Background=Ink("BE201808");tag.Margin=new Thickness(0);
                tag.TextTrimming=TextTrimming.CharacterEllipsis;
                tag.Measure(new Size(size,size));
                Canvas.SetTop(tag,Math.Clamp(b-tag.DesiredSize.Height/2,0,size-tag.DesiredSize.Height));
                marks.Children.Add(tag);
                return tag;
            }
            // Name length must never move the marker. Flip only its caption.
            var icon=Tag(glyph.TrimEnd());
            var width=icon.DesiredSize.Width;
            double left=Math.Clamp(a-width/2,0,size-width),right=left+width;
            Canvas.SetLeft(icon,left);Panel.SetZIndex(icon,1);
            if(name.Length==0)return;
            var label=Tag(name);
            bool before=label.DesiredSize.Width>size-right && left>size-right;
            label.MaxWidth=before?left:size-right;
            Canvas.SetLeft(label,before?Math.Max(0,left-label.DesiredSize.Width):right);
        }
        if(chart.Mobs)foreach(var creature in Land.Animals.Nearby.Where(a=>a.Out)){
            var point=Cell.At(creature.Feet);
            if(ChartAt(point)==ChartAt(focus))Mark(point.X,point.Z,"●",creature.Owner==Seat?gold:bright);
        }
        if(chart.Mobs)foreach(var site in Land.Lots){
            if(ChartAt(site.Front)!=ChartAt(focus))continue;
            if(Valley.Threat(site)){
                var raider=Valley.RaiderAt(site);Mark(raider.X,raider.Z,"⚔",Ink("FF604B"));
            }
            foreach(var person in site.Staff){
                var at=Land.WorkerAt(site,person);
                if(Land.Warded(at,2,person.Look+1))continue;
                if(side>81){Mark(at.X,at.Z,"•",person.CarriesSupplies?Ink("45F3E2"):gold);continue;}
                double x=(at.X-(double)focus.X)*size/side+size*.5,z=(at.Z-(double)focus.Z)*size/side+size*.5;
                if(x<0 || z<0 || x>=size || z>=size)continue;
                int facing=site.WorkTime<3000?0:1;
                if(person.Call is {} call){
                    var target=call.Evening is {Returning:true}?call.From:call.To;
                    int dx=target.X-at.X,dz=target.Z-at.Z;
                    facing=Math.Abs(dx)>Math.Abs(dz)?dx<0?2:3:dz<0?1:0;
                }else if(Land.DeliveryFor(site,person) is {} run){
                    var (a,b)=run.Leg(site,Land.CourierTime(site,run));
                    facing=Math.Abs(a.X-b.X)>Math.Abs(a.Z-b.Z)?b.X<a.X?2:3:b.Z<a.Z?1:0;
                }
                var sprite=VillagerIcon(person,side==41?42:25,facing);
                Canvas.SetLeft(sprite,x-sprite.Width*.5);Canvas.SetTop(sprite,z-sprite.Height*.85);marks.Children.Add(sprite);
            }
        }
        if(chart.Mobs)foreach(var town in Land.Villages){
            if(town.Available.Count==0 || Land.AtGroves(town.Centre.Y)!=Land.AtGroves(focus.Y))continue;
            int group=town.Available.Count;
            if(side<=81)foreach(var person in town.Available){
                if(Land.BetweenJobs(town,person,Walker.Feet) is not {} at || ChartAt(at)!=ChartAt(focus) ||
                    Land.Warded(at,2,person.Look+1))continue;
                Mark(at.X,at.Z,"●",gold);
                group--;
            }
            if(group>0)Mark(town.Centre.X,town.Centre.Z,"● ",gold,group.ToString());
        }
        if(chart.Pins)foreach(var pin in chart.Places)
            if(ChartAt(new(pin.X,pin.Y,pin.Z))==ChartAt(focus))Mark(pin.X,pin.Z,"⚑ ",gold,pin.Name);
        if(marker is Cell pinAt)Mark(pinAt.X,pinAt.Z,"✚",gold);
        image.Cursor=Cursors.Cross;
        var layerView=new Grid{Width=size,Height=size,ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left};
        layerView.Children.Add(image);layerView.Children.Add(marks);board.Children.Add(layerView);
        var pan=new TranslateTransform();
        image.RenderTransform=marks.RenderTransform=pan;
        Point? pressed=null;
        bool moved=false;
        image.MouseLeftButtonDown+=(_,e)=>{
            pressed=e.GetPosition(layerView);moved=false;image.CaptureMouse();e.Handled=true;
        };
        image.MouseMove+=(_,e)=>{
            if(pressed is not {} start || !image.IsMouseCaptured)return;
            var shift=e.GetPosition(layerView)-start;
            if(!moved && shift.Length<4)return;
            moved=true;pan.X=shift.X;pan.Y=shift.Y;
        };
        image.LostMouseCapture+=(_,_)=>{pressed=null;pan.X=pan.Y=0;};
        image.MouseLeftButtonUp+=(_,e)=>{
            if(pressed is not {} start)return;
            var pos=e.GetPosition(layerView);
            var delta=pos-start;
            image.ReleaseMouseCapture();e.Handled=true;
            if(moved || delta.Length>=4){
                mapCentre=focus.Centre-new System.Numerics.Vector3((float)(delta.X*side/size),0,(float)(delta.Y*side/size));
                MapScreen();return;
            }
            int x=focus.X+(int)(pos.X*side/size)-side/2,z=focus.Z+(int)(pos.Y*side/size)-side/2;
            var layer=ChartAt(focus);
            var shelf=Land.DescentShelf(x,z);
            int y=layer==ChartLevel.Surface?Land.Top(x,z):
                shelf.Roof!=0 && (layer==ChartLevel.Descent || Land.AtGroves(shelf.Bed))?shelf.Bed:
                layer==ChartLevel.Descent?focus.Y:Land.GroveColumn(x,z).Item1;
            marker=new Cell(x,y,z);
            e.Handled=true;Tools(true);
        };
        void Change(MapOptions next){
            if(!SaveLocal(PinFile,next))return;
            chart=next;MapScreen();
        }
        void Zoom(int delta){mapScale=null;Change(chart with{Zoom=Math.Clamp(chart.Zoom+delta,0,3)});}
        image.MouseWheel+=(_,e)=>{Zoom(Math.Sign(e.Delta));e.Handled=true;};
        var legend=new StackPanel{Margin=new Thickness(size+8,0,0,0)};
        legend.Children.Add(SectionBand(Region.ToUpperInvariant(),"N ↑"));
        legend.Children.Add(Text($"X {focus.X}   Y {focus.Y}   Z {focus.Z}",14,bright,true));
        legend.Children.Add(SectionBand("RANGE",$"{side} blocks"));
        var tools=new UniformGrid{Columns=2};
        tools.Children.Add(OptionButton("Map settings",()=>Tools(false),mapTools && !mapPins));
        tools.Children.Add(OptionButton("Waypoints",()=>Tools(true),mapTools && mapPins));
        legend.Children.Add(tools);
        image.ToolTip="Drag to pan · Click for a waypoint";
        if(focus!=player){
            var home=VillageButton("Find me",()=>{mapCentre=Walker.Feet;MapScreen();});
            DockPanel.SetDock(home,Dock.Right);head.Children.Insert(2,home);
        }
        legend.Children.Add(SectionBand("WAYPOINTS",chart.Places.Length.ToString()));
        var saved=new StackPanel();
        foreach(var p in chart.Places){
            var line=TableLine(0,81);
            var name=Compact(p.Name,14,gold,true);name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=p.Name;At(line,0,name);
            int range=(int)Math.Min(int.MaxValue,Math.Sqrt(Math.Pow(player.X-(double)p.X,2)+Math.Pow(player.Z-(double)p.Z,2)));
            At(line,1,Compact(range+" m",13,muted));
            saved.Children.Add(OptionButton(line,()=>{marker=new Cell(p.X,p.Y,p.Z);mapCentre=marker.Value.Centre;Tools(true);}));
        }
        legend.Children.Add(new ScrollViewer{Content=saved,Height=306,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        board.Children.Add(legend);main.Children.Add(WornPanel(board,3));
        FrameworkElement Sheet(FrameworkElement content,string name,bool right=false){
            content.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
            var view=new Viewbox{Child=Plate(content),MaxWidth=right?420:980,
                VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            var sheet=Floating(view,name,right);
            if(right)sheet.SizeChanged+=(_,e)=>view.MaxWidth=Math.Clamp(e.NewSize.Width*.39,305,420);
            return sheet;
        }
        layers.Children.Add(Sheet(main,"World map"));
        if(!mapTools)return;
        var card=new StackPanel{Width=398};
        var bar=new DockPanel();
        var close=PictureButton(Sprite("common-actions",7,19),"Close map settings",()=>{mapTools=false;marker=null;MapScreen();});
        DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);bar.Children.Add(Text("MAP SETTINGS",16,bright,true));
        card.Children.Add(bar);
        var panes=TableLine(112,0);panes.Height=288;card.Children.Add(panes);
        var nav=new StackPanel();var editor=new StackPanel();
        At(panes,0,WornPanel(nav,1));At(panes,1,WornPanel(editor,3));
        nav.Children.Add(OptionButton("Display",()=>Tools(false),!mapPins));
        nav.Children.Add(OptionButton("Waypoints",()=>Tools(true),mapPins));
        if(!mapPins){
            editor.Children.Add(SectionBand("ZOOM"));
            var zoom=Line();editor.Children.Add(zoom);
            var less=OptionButton("−",()=>Zoom(-1));less.Width=56;less.IsEnabled=chart.Zoom>0;zoom.Children.Add(less);
            zoom.Children.Add(Text($"{side} blocks",14,bright,true));
            var more=OptionButton("+",()=>Zoom(1));more.Width=56;more.IsEnabled=chart.Zoom<3;zoom.Children.Add(more);
            editor.Children.Add(SectionBand("SHOW"));
            editor.Children.Add(OptionButton(chart.Mobs?"✓  Mobs":"Mobs",()=>Change(chart with{Mobs=!chart.Mobs}),chart.Mobs));
            editor.Children.Add(OptionButton(chart.Pins?"✓  Markers":"Markers",()=>Change(chart with{Pins=!chart.Pins}),chart.Pins));
        }else{
            var at=marker??focus;
            editor.Children.Add(SectionBand("NEW POINT",$"{at.X}, {at.Y}, {at.Z}"));
            var input=new TextBox{MaxLength=24,Background=earth,Foreground=bright,CaretBrush=gold,Padding=new Thickness(5),
                Margin=new Thickness(3),ToolTip="Waypoint name"};
            editor.Children.Add(input);
            void Add(){
                string name=input.Text.Trim();
                if(name=="" || chart.Places.Length>=100 || chart.Places.Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase))){
                    Notice("Choose a unique name   ·   100 points per world");return;
                }
                Change(chart with{Places=[..chart.Places,new(name,at.X,at.Y,at.Z)]});
            }
            input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Add();}};
            editor.Children.Add(OptionButton("Add waypoint",Add));
            var entries=new StackPanel();
            foreach(var p in chart.Places){
                var row=new DockPanel();
                var remove=OptionButton("×",()=>Change(chart with{Places=chart.Places.Where(x=>x!=p).ToArray()}));
                remove.ToolTip="Remove "+p.Name;DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                var info=new StackPanel();
                var name=Compact(p.Name,13,gold,true);name.TextWrapping=TextWrapping.Wrap;
                info.Children.Add(name);
                info.Children.Add(Compact($"{p.X}, {p.Y}, {p.Z}",12,muted));row.Children.Add(info);entries.Children.Add(row);
            }
            editor.Children.Add(new ScrollViewer{Content=entries,Height=155,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        }
        layers.Children.Add(Sheet(card,"Map options",true));
    }
}
