using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using BlockPlacer.Gameplay;
using Vector3=System.Numerics.Vector3;
using Route=BlockPlacer.Gameplay.Valley.Route;
using Kind=BlockPlacer.Gameplay.Valley.FittingKind;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Defer every left-click until release, including clicks on tracks and
    // map markers. Once a pan starts it stays a pan even if it returns home.
    internal sealed class RailCanvas:Canvas
    {
        Point? grab;
        Action? pending;
        internal bool Pressed=>grab!=null;
        internal Action? Deselect;
        internal Action<Vector>? Pan;
        internal Action<Point>? Order,Hover,Place;
        internal void Begin(Point position,Action? select=null){
            grab=position;pending=Place is {} place?()=>place(position):select??Deselect;
        }
        internal void Drag(Point position){
            if(grab==null)return;
            var delta=position-grab.Value;
            if(pending!=null && delta.Length<4)return;
            pending=null;grab=position;Pan?.Invoke(delta);
        }
        internal void Cancel(){grab=null;pending=null;}
        internal void End(Point position){
            var act=pending;
            bool click=grab is {} start && (position-start).Length<4;
            Cancel();ReleaseMouseCapture();
            if(click)act?.Invoke();
        }
        internal void Press(MouseButtonEventArgs e,Action? select=null){
            Begin(e.GetPosition(this),select);CaptureMouse();e.Handled=true;
        }
        internal RailCanvas(){
            MouseLeftButtonDown+=(_,e)=>Press(e);
            MouseMove+=(_,e)=>{if(IsMouseCaptured)Drag(e.GetPosition(this));};
            LostMouseCapture+=(_,_)=>Cancel();
            MouseLeftButtonUp+=(_,e)=>End(e.GetPosition(this));
            MouseRightButtonDown+=(_,e)=>{
                if(Pressed)return;
                Order?.Invoke(e.GetPosition(this));e.Handled=true;
            };
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetDoubleClickTime();
    UIElement? railSheet;
    bool chartFromMap;
    Cell? railDock;
    Route? railFocus;
    double railZoom=1;
    Vector railPan;
    float railScale;
    Valley.LegUse railUse=Valley.LegUse.Both;

    void CloseRailSheet(){
        railSheet=null;
        if(chartFromMap)MapScreen();else Blueprints();
    }

    void ExpandedRailMap(bool fromMap){
        chartFromMap=fromMap;
        var body=new DockPanel();
        body.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
        var bar=new DockPanel();
        DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);
        var back=VillageButton(fromMap?"World map":"Back to Build",CloseRailSheet);
        DockPanel.SetDock(back,Dock.Right);bar.Children.Add(back);
        bar.Children.Add(Heading("TRAIN MAP","Map"));
        var frame=TableLine(0,240);
        var chart=new DockPanel();var controls=new DockPanel();
        At(frame,0,WornPanel(chart));At(frame,1,WornPanel(controls));body.Children.Add(frame);
        RailChart(chart,controls,true);
        railSheet=Plate(body,8);
        overlay.Child=railSheet;
    }

    static string RailState(Valley.TrainWait reason)=>reason switch{
        Valley.TrainWait.OutOfFuel=>"Out of fuel",Valley.TrainWait.EngineOff=>"Engine off",Valley.TrainWait.Held=>"Departure held",
        Valley.TrainWait.Loading=>"Loading",Valley.TrainWait.NoStation=>"No open stop",
        Valley.TrainWait.NoRoute=>"No route",Valley.TrainWait.Signal=>"Signal red",
        Valley.TrainWait.Junction=>"Exit blocked",Valley.TrainWait.Block=>"Block occupied",
        Valley.TrainWait.Queue=>"In queue",Valley.TrainWait.WayRound=>"Waiting for return route",
        Valley.TrainWait.Unloading=>"Unloading",_=>"Clear"
    };

    void RailChart(DockPanel host,DockPanel details,bool wide){
        var board=new RailCanvas{Background=Ink("21190E"),ClipToBounds=true};
        var routes=Land.Routes.Where(r=>r.Rail).ToList();
        bool district=Land.TrunkFleet!=0;
        var fleet=district?Land.FreightEngines.ToList():routes.Where(Land.ListedEngine).ToList();
        Route Current(Route train)=>district || train.Fleet?train:Land.Outbound(train.From)??train;
        bool roster=false,placing=false,placeLeft=false,guide=false;
        // 0 regular, 1 chain, 2 freight bay. Keep the selected segment locked
        // while panning, even when the engine moves onto a different route.
        int item=0;
        Point? pointer=null;
        var ghost=new Canvas{IsHitTestVisible=false};
        Panel.SetZIndex(ghost,6);
        Kind? Post()=>item==2?null:item==1?
            placeLeft?Kind.FollowerReturn:Kind.Follower:placeLeft?Kind.Return:Kind.Signal;
        bool sharedView=wide && chartFromMap;
        var startView=sharedView?mapCentre:null;
        var single=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(GetDoubleClickTime())};
        Route? deferred=null;
        string Mode(Route r)=>r.EngineOff?"Engine off":!r.CanRun?"Out of fuel":r.MapTarget!=null?r.Speed==0?"Waiting":"En route":r.Parked?"Parked":r.InCab?"Driving":r.Recalling?"Rejoining":ScheduleStatus(r);
        var nodes=Land.RailNodes().ToArray();
        var junctions=nodes.Select(n=>Cell.At(n.Point-Vector3.UnitY)).ToHashSet();
        bool Terminal(Cell p)=>Land.StationName(p) is {} name && !name.EndsWith(" queue");
        IEnumerable<Route> Branches(Valley.RailNode n){
            if(district && n.Kind==Valley.RailJoin.Split && n.First.From==n.Second.From)
                return routes.Where(r=>r.From==n.First.From);
            if(district && n.Kind==Valley.RailJoin.Merge && n.First.To==n.Second.To)
                return routes.Where(r=>r.To==n.First.To);
            return [n.First,n.Second];
        }
        int Waiting(string name)=>fleet.Count(r=>r.ThroughName==name && r.Waiting && r.Count>0 &&
            r.CurrentTarget is Cell c && Land.StationName(c)==r.Via && Land.WhyWaiting(r)==Valley.TrainWait.Queue);
        var occupancy=Compact("",13,gold,true);
        var rows=new Dictionary<Route,TextBlock>();
        var points=routes.SelectMany(r=>r.Path).Concat(Land.FreightStops.Select(Valley.Dock));
        var min=new Vector3(float.MaxValue);var max=new Vector3(float.MinValue);
        foreach(var p in points){min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
        var centre=(min+max)*.5f;
        double factor=1,previousFit=0;
        void CentreOn(Vector3 p,bool yard=false){
            double scale=factor/railZoom;
            railZoom=Math.Clamp((yard?(board.ActualHeight-55)/380:2.4)/scale,1,32);
            railPan=new((centre.X-p.X)*scale*railZoom,(centre.Z-p.Z)*scale*railZoom);
            Draw();
        }
        var paired=nodes.GroupBy(n=>n.Point).Where(g=>g.Any(n=>n.Kind==Valley.RailJoin.Split) &&
            g.Any(n=>n.Kind==Valley.RailJoin.Merge)).Select(g=>g.Key).ToHashSet();
        Valley.RailNode? junction=null;
        string JoinName(Valley.RailNode n)=>n.Kind switch{
            Valley.RailJoin.Crossing=>"Crossing · no turn", Valley.RailJoin.Passing=>"Passing loop",
            Valley.RailJoin.Merge=>"Merge",Valley.RailJoin.Split=>"Split",_=>"Switch"};
        var docks=routes.SelectMany(r=>new[]{r.From,r.To}).Concat(Land.FreightStops).Distinct().ToArray();
        if(railFocus!=null && !routes.Contains(railFocus))railFocus=null;
        if(railDock is not Cell active || !docks.Contains(active))railDock=docks.OrderByDescending(Terminal).Cast<Cell?>().FirstOrDefault();
        string Place(Cell p)=>Land.StationName(p) is string name?"@"+name:$"{p.X}, {p.Y}, {p.Z}";
        string Title(Route r)=>fleet.Contains(r)?$"Train {fleet.IndexOf(r)+1:00}":district?$"Track {routes.IndexOf(r)+1}":$"{(r.Heavy?"Ore train":"Cart")} {routes.IndexOf(r)+1}";
        var bar=new DockPanel();
        DockPanel.SetDock(bar,Dock.Top);host.Children.Add(bar);
        void Tool(string name,Action act){
            var b=VillageButton(name,act);DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);
        }
        var live=Compact("",12,gold,true);

        var note=Compact("",12,muted);DockPanel.SetDock(note,Dock.Bottom);host.Children.Add(note);
        host.Children.Add(board);
        var feedback=Text("",12,gold);feedback.TextWrapping=TextWrapping.Wrap;
        DockPanel.SetDock(feedback,Dock.Bottom);details.Children.Add(feedback);
        var controls=new StackPanel();
        var scroll=new ScrollViewer{Content=controls,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        details.Children.Add(scroll);
        var status=Compact("",13,gold,true);
        var range=Compact("",13,bright);
        var platformStock=Compact("",12,bright);
        var inventory=Compact("",12,bright);
        void Message(string? error,string success){
            feedback.Text=error??success;
            if(error==null){Changed();DrawBelt();Inspector();Draw();}
        }
        void Select(Cell dock,Route? route=null){
            placing=guide=false;pointer=null;
            single.Stop();deferred=null;
            roster=false;junction=null;railDock=dock;railFocus=route;feedback.Text="";Inspector();scroll.ScrollToTop();Draw();
        }
        void ShowRoster(){
            placing=guide=false;pointer=null;
            single.Stop();deferred=null;
            roster=true;junction=null;railFocus=null;feedback.Text="";
            Inspector();scroll.ScrollToTop();Draw();
        }
        Action? cargoView=null;
        var destination=Compact("",13,bright);
        void Inspector(){
            cargoView=null;
            board.Place=placing?Drop:null;
            controls.Children.Clear();rows.Clear();
            if(railDock is not Cell at){
                controls.Children.Add(SectionBand("RAIL"));
                controls.Children.Add(Text("Connect two stops or flagstones with rail.",13,muted));return;
            }
            var line=railFocus??Land.Outbound(at);
            void Add(UIElement item)=>controls.Children.Add(item);
            void Button(string label,Action act,bool selected=false){
                var b=VillageButton(label,act,selected);
                if(!CanBind(Tile.BuilderHammer)){b.IsEnabled=false;b.ToolTip="Carry a builder hammer";}
                Add(b);
            }
            TextBox Field(string label,string? value){
                Add(Compact(label,12,muted));
                var field=new TextBox{Text=value??"",MaxLength=Valley.StationNameLimit,Foreground=bright,
                    Background=earth,CaretBrush=gold,Padding=new(5),Margin=new(2),ToolTip=label};
                System.Windows.Automation.AutomationProperties.SetName(field,label);Add(field);return field;
            }
            string? Value(TextBox f)=>string.IsNullOrWhiteSpace(f.Text)?null:f.Text.Trim();
            void TrainList(){
                Add(SectionBand("TRAINS"));
                if(roster && fleet.Any(t=>t.Schedule!=null))cargoView=RailPerformance(controls,fleet,Title,Select);
                foreach(var train in fleet){
                    var label=Compact(Title(train),12,bright);
                    rows[train]=label;
                    // A real first click must leave the row under the mouse
                    // long enough for the second click. Keyboard is immediate.
                    bool mouse=false;
                    var link=OptionButton(label,()=>{
                        if(!mouse){Select(train.From,Current(train));return;}
                        mouse=false;deferred=train;single.Stop();single.Start();
                    },train==railFocus);
                    link.PreviewMouseLeftButtonDown+=(_,e)=>mouse=e.ClickCount==1;
                    link.PreviewMouseDoubleClick+=(_,e)=>{
                        if(e.ChangedButton!=MouseButton.Left)return;
                        e.Handled=true;mouse=false;
                        var current=Current(train);
                        Select(current.From,current);
                        CentreOn(current.TrainPoint(current.Centre));
                    };
                    System.Windows.Automation.AutomationProperties.SetName(link,Title(train));
                    Add(link);
                }
            }
            if(roster){TrainList();return;}
            if(junction is {} node){
                Add(SectionBand(JoinName(node).ToUpperInvariant()));
                Add(Text(Branches(node).Count()>2?$"{Branches(node).Count()} tracks":node.Kind switch{
                    Valley.RailJoin.Crossing=>"Trains cross in turn.",
                    Valley.RailJoin.Passing=>"Opposing trains stay on their own branches.",
                    Valley.RailJoin.Merge=>"Two approaches share one track.",
                    Valley.RailJoin.Split=>"One track branches in two.",
                    _=>"Trains can change lines here."},13,muted));
                foreach(var branch in Branches(node)){
                    Add(Text(Place(branch.From)+" → "+Place(branch.To),12,branch==node.First?Ink("71D7CC"):Ink("FFAC74")));
                    Button("Inspect "+Title(branch),()=>Select(branch.From,branch));
                }
                Button("Back to network",()=>Select(at));
                return;
            }
            Add(SectionBand(railFocus!=null?Title(railFocus).ToUpperInvariant():"STATION"));
            var caption=Compact(Place(at),14,gold,true);caption.TextWrapping=TextWrapping.NoWrap;
            caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.ToolTip=Place(at);Add(caption);
            Add(inventory);
            if(district && Terminal(at) && railFocus==null){
                Add(occupancy);
                Add(VillageButton("View yard",()=>CentreOn(Valley.Dock(at)+new Vector3(0,0,at.Z<0?128:-128),true)));
            }
            if(railFocus is {} track){
                Add(SectionBand("TRACK TOOLS"));
                var tools=TableLine(0,0,0);
                void Pick(int i){
                    if(!CanBind(Tile.BuilderHammer)){feedback.Text="Carry a builder hammer";return;}
                    item=i;placing=true;guide=false;feedback.Text="";
                    Inspector();Draw();
                }
                foreach(var (label,i) in new[]{("Regular",0),("Chain",1),("Station",2)})
                    At(tools,i,OptionButton(label,()=>Pick(i),placing && item==i));
                Add(tools);
                if(placing){
                    var sides=TableLine(0,0);
                    foreach(var (label,left,col) in new[]{("Left",true,0),("Right",false,1)})
                        At(sides,col,OptionButton(label,()=>{placeLeft=left;Pick(item);},placeLeft==left));
                    Add(sides);
                    Add(Compact(item==2?"Freight bay · 5 flagstone":placeLeft?"Left · Return":"Right · Forward",12,gold));
                    Add(Text(Place(track.From)+" → "+Place(track.To),12,muted));
                    Add(VillageButton("Done",()=>Select(track.From,track)));
                    return;
                }
            }
            if(railFocus!=null && fleet.Contains(railFocus)){
                var train=railFocus;
                Add(destination);
                Button("Schedule",()=>{
                    feedback.Text="";
                    cargoView=ScheduleMenu(train,docks,controls,scroll,Place,Title,()=>Select(at,train),Message);
                });
                if(!train.InCab){
                    if(!train.Remote)Add(VillageButton("Manual",()=>Message(Land.SelectManual(train)?null:"Train unavailable","")));
                    else{
                        Add(VillageButton("Resume automatic",()=>{Land.ResumeTrain(train);Message(null,"");}));
                        Add(VillageButton("Cancel order",()=>{Land.StopManual(train);Message(null,"");}));
                    }
                    Add(VillageButton("Call here",()=>Message(Land.CallTrain(train,Walker.Feet),"")));
                }
                Add(VillageButton("Locate train",()=>CentreOn(train.TrainPoint(train.Centre))));
                Add(SectionBand("FUEL"));Add(range);
                var fuels=new UniformGrid{Columns=2};
                foreach(var (item,title) in new[]{(Tile.CoalPiece,"Coal"),(Tile.Charcoal,"Charcoal"),(Tile.Coke,"Coke"),(Tile.FuelPortion,"Portion")}){
                    int count=Walker.Bag.GetValueOrDefault(item);
                    int gain=Valley.FuelDistance(item);
                    var button=VillageButton(title,
                        ()=>Message(Walker.RefuelTrain(Land,Current(train),item),$"+{gain:N0} blocks"),false,ItemArt(item,16));
                    button.ToolTip=$"Add 1 {Label(item)} · +{gain:N0} blocks · Carrying {count}";
                    button.IsEnabled=count>0;
                    fuels.Children.Add(button);
                }
                Add(fuels);
                Add(VillageButton(train.EngineOff?"Start engine":"Stop engine",()=>{
                    var engine=Current(train);
                    Message(Land.SetEngineOff(engine,!engine.EngineOff)?null:"Select a train","");
                }));
            }
            if(line!=null && (!district || railFocus!=null || fleet.Contains(line))){
                Add(status);
                Add(VillageButton(railFocus!=null?"Station settings":"Train & signals",()=>Select(at,railFocus==null?line:null)));
            }
            if(railFocus==null){
                if(Land.StopAt(at) is {} platform){
                    Add(SectionBand("PLATFORM"));
                    void Socket(Cell cell,bool fuel){
                        string name=fuel?"fuel":"cargo";
                        bool installed=Land.Contents(cell)!=null;
                        var b=VillageButton((installed?"Open ":"Add ")+name+" chest",()=>{
                            if(!installed){Message(Land.FitStopChest(Walker,at,fuel),"Chest installed");return;}
                            if(!Land.Nearby(Walker.Eye()).Contains(cell)){feedback.Text="Move closer";return;}
                            Navigate(ActionId.Storage);
                            storageChest=cell;storageBelt=null;catalogue=false;OutdoorStorage();
                        },false,ItemArt(installed?Tile.Chest:Tile.Flagstone,18));
                        Add(b);
                    }
                    Socket(platform.Fuel,true);Socket(platform.Cargo,false);
                    Add(platformStock);
                    Add(SectionBand("CARGO"));
                    foreach(var (flow,label) in new[]{(Valley.CargoFlow.Load,"Load train"),(Valley.CargoFlow.Unload,"Unload train"),(Valley.CargoFlow.Both,"Both ways")})
                        Add(VillageButton(label,()=>Message(Land.SetCargoFlow(at,flow),""),platform.Flow==flow));
                    if(!routes.Any(r=>r.From==at || r.To==at))Add(Compact($"{RailKey("sneak")} + hammer to release",12,muted));
                }
                var name=Field("Station name",Land.StationName(at));
                Button("Save station",()=>Message(Land.NameStation(at,Value(name)),"Station saved"),true);
                if(Land.StationName(at)!=null){
                    bool open=Land.StationLimit(at)>0;
                    Button(open?"Close platform":"Open platform",()=>Message(Land.SetStationLimit(at,open?0:1),open?"Platform closed":"Platform open"));
                }
                if(line is {Rail:true,Fleet:false} && (!district || fleet.Contains(line))){
                    Add(SectionBand("DELIVERY"));
                    var stop=Field("Destination",line.ThroughName);
                    var via=Field("Queue name (optional)",line.Via);
                    bool turn=line.RoundRobin;
                    var turnButton=OptionButton(turn?"Round robin":"Nearest",()=>{});
                    turnButton.Click+=(_,_)=>{turn=!turn;turnButton.Content=turn?"Round robin":"Nearest";};Add(turnButton);
                    Button("Set delivery",()=>Message(Land.SetDelivery(at,Value(stop),Value(via),turn),"Delivery saved"),true);
                }
            }else if(line!=null){
                Add(Compact(line.RunsBack?line.RunsForward?"Both directions":"Left · Return only":"Right · Forward only",13,bright));
                Button(line.Hold?"Release train":"Hold departure",()=>Message(Land.HoldSignal(line,!line.Hold)?null:"Select a track","Departure updated"));
                if(line.Locomotive && (!district || fleet.Contains(line)))cargoView=TrainInventory(controls,line,Message);
                Add(VillageButton("Use as scale",()=>{railScale=2*line.HalfLength;Draw();feedback.Text=$"Scale · {railScale:0.#} blocks";}));
                Button(guide?"Hide guide":"Auto signal guide",()=>{guide=!guide;Inspector();Draw();},guide);
                if(guide){
                Add(SectionBand("SIGNAL GUIDE"));
                var legs=TableLine(0,0,0);
                foreach(var (label,use,col) in new[]{("In",Valley.LegUse.In,0),("Out",Valley.LegUse.Out,1),("Both",Valley.LegUse.Both,2)})
                    At(legs,col,OptionButton(label,()=>{railUse=use;Inspector();Draw();},railUse==use));
                Add(legs);
                var plan=Land.PlanSignals(line,railUse,railScale);
                Add(Compact($"{plan.Posts.Count} suggested · {plan.Gaps.Count} short",12,plan.Gaps.Count==0?muted:ChangeColour(-1)));
                Button("Set signals",()=>{
                    int placed=Land.PlaceSignals(line,railUse,railScale);
                    Message(null,$"{placed} of {plan.Posts.Count} added");
                },true);
                }
                if(line.Schedule==null && !line.Fleet && (!district || fleet.Contains(line))){
                    Add(SectionBand("ORDERS"));
                    var group=Field("Train group",line.Group);
                    Button("Set group",()=>Message(Land.SetTrainGroup(at,Value(group)),"Group updated"));
                    Button("Any load",()=>Message(Land.SetDeparture(at,Valley.LeaveWhen.Any),"Leave with cargo"),line.Leave==Valley.LeaveWhen.Any);
                    Button("Full load",()=>Message(Land.SetDeparture(at,Valley.LeaveWhen.Full),"Wait for full load"),line.Leave==Valley.LeaveWhen.Full);
                    var wait=Field("Full or wait (seconds)",(line.LeaveAfter>0?line.LeaveAfter:60).ToString());
                    Button("Set wait",()=>Message(Land.SetDeparture(at,Valley.LeaveWhen.Timer,int.TryParse(wait.Text,out int n)?n:0),"Wait updated"),line.Leave==Valley.LeaveWhen.Timer);
                }
            }
            if(!roster)TrainList();
            Add(SectionBand(district?"STATIONS":"NETWORK"));
            foreach(var dock in docks.Where(d=>!district || Terminal(d)).OrderBy(Place)){
                var text=Compact(Place(dock),12,bright);
                text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
                var b=OptionButton(text,()=>Select(dock),dock==at);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=Place(dock);
                System.Windows.Automation.AutomationProperties.SetName(b,Place(dock));Add(b);
            }
        }
        Point Map(Vector3 p)=>new((p.X-centre.X)*factor+board.ActualWidth/2+railPan.X,
            (p.Z-centre.Z)*factor+board.ActualHeight/2+railPan.Y);
        void Reset(){railZoom=1;railPan=default;Draw();}
        void Zoom(double amount,Point? cursor=null){
            var old=railZoom;railZoom=Math.Clamp(old*amount,1,32);
            var offset=cursor is Point p?p-new Point(board.ActualWidth/2,board.ActualHeight/2):default;
            railPan=railZoom==1?default:offset+(railPan-offset)*(railZoom/old);Draw();
        }
        board.MouseWheel+=(_,e)=>{Zoom(e.Delta>0?1.3:1/1.3,e.GetPosition(board));e.Handled=true;};
        Valley.TrackSite? Site(Point p){
            if(railFocus is not {} line || !placing || factor<=0)return null;
            var d=p-Map(centre);
            var along=Valley.ProjectTrack(line,centre.X+(float)(d.X/factor),centre.Z+(float)(d.Y/factor));
            return Land.NearestSite(line,along,Post(),placeLeft,Walker);
        }
        void Ghost(){
            ghost.Children.Clear();
            if(!placing || railFocus is not {} line || pointer is not Point p)return;
            if(Site(p) is not {} site){
                note.Text="No clear space · Check junctions, occupied track and obstacles";return;
            }
            var rail=Map(line.Along(site.Along));
            var axis=line.Axis(site.Along);
            var side=new Vector(-axis.Z,axis.X);side.Normalize();
            var mark=rail+side*(placeLeft?-1:1)*Math.Max(18,factor*line.PostOffset);
            var tint=Ink("9EFADE");
            void Lead(Point a,Point b,Brush ink)=>ghost.Children.Add(new System.Windows.Shapes.Line{
                X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,StrokeThickness=2,Stroke=ink});
            Lead(p,rail,gold);Lead(rail,mark,tint);
            var tag=new Border{Width=22,Height=22,CornerRadius=new(item==2?3:11),Background=earth,BorderBrush=tint,
                BorderThickness=new(2),Child=new TextBlock{Text=item==2?"B":item==1?"C":"R",Foreground=tint,
                FontWeight=FontWeights.Bold,TextAlignment=TextAlignment.Center}};
            Canvas.SetLeft(tag,mark.X-11);Canvas.SetTop(tag,mark.Y-11);ghost.Children.Add(tag);
            note.Text=$"{site.Along:0.#} / {line.Length:0.#} blocks · Click to place · Drag to pan · Right-click to cancel";
        }
        void Drop(Point p){
            if(railFocus is not {} line || !placing || !CanBind(Tile.BuilderHammer))return;
            if(Site(p) is not {} site){feedback.Text="No clear space on this track";return;}
            if(site.Post is Kind kind){
                int waiting=line.PendingPosts.Count;
                var postError=Land.SnapPost(line,new(site.Along,kind));
                Message(postError,line.PendingPosts.Count>waiting?"Queued until track clears":"Signal placed");
                return;
            }
            if(Land.AddTrackBay(Walker,line,site.Along,placeLeft,out var at) is {} error){feedback.Text=error;return;}
            docks=[..docks,at];Changed();DrawBelt();Select(at);
            feedback.Text="Bay placed · Fit chests at the stop";
        }
        board.Hover=p=>{if(placing && !board.Pressed){pointer=p;Ghost();}};
        board.MouseMove+=(_,e)=>board.Hover(e.GetPosition(board));
        board.MouseLeave+=(_,_)=>{pointer=null;ghost.Children.Clear();};
        board.Deselect=ShowRoster;
        board.Pan=delta=>{railPan+=delta;Draw();};
        board.Order=position=>{
            if(placing && railFocus is {} track){Select(track.From,track);return;}
            if(railFocus is not {Remote:true} train || factor<=0)return;
            var offset=position-Map(centre);
            Message(Land.SendTrain(train,centre.X+(float)(offset.X/factor),centre.Z+(float)(offset.Y/factor),Math.Clamp(14/(float)factor,2,48)),"");
        };
        void Put(FrameworkElement el,Point p,double x,double y){
            double left=p.X-x,top=p.Y-y;
            double width=el is TextBlock?el.DesiredSize.Width:el.Width;
            double height=el is TextBlock?el.DesiredSize.Height:el.Height;
            if(left<0 || top<0 || left+width>board.ActualWidth || top+height>board.ActualHeight)return;
            Canvas.SetLeft(el,left);Canvas.SetTop(el,top);board.Children.Add(el);
        }
        void Clickable(FrameworkElement el,string label,Action act){
            el.Cursor=Cursors.Hand;
            el.MouseEnter+=(_,_)=>note.Text=label;
            System.Windows.Automation.AutomationProperties.SetName(el,label);
            el.MouseLeftButtonDown+=(_,e)=>board.Press(e,act);
        }
        void Draw(){
            double w=board.ActualWidth,h=board.ActualHeight;
            if(w<5 || h<5)return;
            // A non-fleet source owns one engine even when the scheduler
            // switches its primary route while the map is open.
            if(!district){
                bool refresh=false;
                for(int i=0;i<fleet.Count;i++){
                    var before=fleet[i];var current=Current(before);
                    if(current==before)continue;
                    fleet[i]=current;
                    if(!placing && railFocus==before){railFocus=current;refresh=true;}
                    if(rows.Remove(before,out var row))rows[current]=row;
                }
                if(refresh)Inspector();
            }
            cargoView?.Invoke();
            board.Children.Clear();
            int moving=routes.Count(r=>r.Schedule?.EnRoute==true || !r.Home || r.InCab || r.MapTarget!=null || r.Recalling);
            live.Text=Land.NextFreightSeconds is int seconds?$"{moving} active · {seconds}s":$"{moving} active";
            if(district){
                live.Text=$"{moving}/{fleet.Count} active · {Land.NextFreightSeconds}s";
                if(railDock is Cell station && Land.StationName(station) is {} name)
                    occupancy.Text=$"{Waiting(name)} / {Land.Stations(name+" queue").Count()} waiting";
            }
            foreach(var (r,row) in rows){
                string state=Mode(r);
                if(state=="")state=r.Home?"Home":r.Returning?"Return":r.Waiting?RailState(Land.WhyWaiting(r)):r.ThroughName??"Hauling";
                row.Text=$"{fleet.IndexOf(r)+1:00}   {state}"+(!district && Land.StationName(r.From) is {} origin?" · "+origin:"");
                row.TextTrimming=TextTrimming.CharacterEllipsis;row.TextWrapping=TextWrapping.NoWrap;
            }
            if(docks.Length==0){note.Text="Connect two stops or flagstones.";return;}
            note.Text=railFocus is {Remote:true}?"Right-click track to move · Drag to pan · Click empty map to deselect":wide?"Drag to pan · Scroll to zoom · Select a junction, train or stop · C chain · R regular":"Select a stop or train · Scroll to zoom";
            if(railDock is Cell dock && junction==null){
                var stock=Land.Contents(Land.CargoAt(dock));
                if(Land.StopAt(dock) is {} stop){
                    long reserve=Land.Contents(stop.Fuel)?.Sum(p=>(long)p.Value*Valley.FuelDistance(p.Key))??0;
                    platformStock.Text=$"Fuel → train · {reserve:N0} blocks";
                }
                inventory.Text=railFocus is {} engine?
                    engine.CargoItem is Tile cargo?$"Aboard · {engine.Count} {Label(cargo)}":"Aboard · Empty":
                    stock is {Count:>0}?string.Join(", ",stock.Take(2).Select(p=>$"{p.Value} {Label(p.Key)}")):"Empty";
                if((railFocus??Land.Outbound(dock)) is {} r){
                    destination.Text=r.Schedule is {} s?Place(s.Platform):r.ThroughName!=null?"To "+r.ThroughName:Place(r.To);
                    destination.TextTrimming=TextTrimming.CharacterEllipsis;
                    destination.ToolTip=destination.Text;
                    range.Text=$"Range · {Math.Floor(r.FuelRange):N0} blocks";
                    var why=Land.WhyWaiting(r);
                    status.Text=Mode(r)!=""?Mode(r):why==Valley.TrainWait.None?r.Home?"At platform":r.Returning?"Returning":$"Hauling {r.Count}":RailState(why);
                }
            }
            double fit=Math.Max(.01,Math.Min((w-60)/Math.Max(1,max.X-min.X),(h-54)/Math.Max(1,max.Z-min.Z)));
            if(previousFit>0 && previousFit!=fit)railPan*=fit/previousFit;
            if(startView is {} location){
                startView=null;
                railZoom=Math.Clamp((mapScale??fit)/fit,1,32);
                railPan=new((centre.X-location.X)*fit*railZoom,(centre.Z-location.Z)*fit*railZoom);
            }
            previousFit=fit;factor=railZoom*fit;
            if(sharedView){
                mapCentre=new(centre.X-(float)(railPan.X/factor),Walker.Feet.Y,centre.Z-(float)(railPan.Y/factor));
                mapScale=factor;
            }
            bool overview=district && factor<1.1;
            var grid=Ink("382B18");
            void Segment(Point a,Point b,Brush brush,double thick){
                board.Children.Add(new System.Windows.Shapes.Line{X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,
                    Stroke=brush,StrokeThickness=thick,IsHitTestVisible=false});
            }
            for(double x=(w/2+railPan.X)%32;x<w;x+=32)Segment(new(x,0),new(x,h),grid,1);
            for(double y=(h/2+railPan.Y)%32;y<h;y+=32)Segment(new(0,y),new(w,y),grid,1);
            void Arrow(Vector3 p,Vector3 axis,Brush colour,double size,string label,Action select){
                var arrow=new Polygon{Points=[new(0,0),new(size*2,0),new(size*3,size/2),new(size*2,size),new(0,size)],
                    Fill=colour,Stroke=earth,StrokeThickness=1,RenderTransformOrigin=new(.5,.5),
                    RenderTransform=new RotateTransform(Math.Atan2(axis.Z,axis.X)*180/Math.PI)};
                Clickable(arrow,label,select);Put(arrow,Map(p),size*1.5,size*.5);
            }
            foreach(var line in routes.OrderBy(r=>r==railFocus)){
                var stroke=line==junction?.First?Ink("71D7CC"):line==junction?.Second?Ink("FFAC74"):
                    junction is {} activeNode && Branches(activeNode).Contains(line)?Ink("FFAC74"):
                    line==railFocus?gold:Ink("BEA77D");
                var path=new Polyline{Points=new PointCollection((district?line.Path.Where((_,i)=>i%8==0 || i==line.Path.Count-1):line.Path).Select(Map)),Stroke=stroke,StrokeThickness=overview?2:line==junction?.First?9:wide?5:4};
                Clickable(path,Title(line)+" · "+Place(line.From)+" → "+Place(line.To),()=>Select(line.From,line));
                board.Children.Add(path);
                void Direction(float t,int sign){
                    var d=line.Axis(t)*sign;
                    var pos=Map(line.Along(t));
                    if(district && line.Length*factor<180)return;
                    if(nodes.Any(n=>(pos-Map(n.Point)).Length<26) || docks.Any(p=>(pos-Map(Valley.Dock(p))).Length<17))return;
                    Arrow(line.Along(t),d,Ink("FFE2A5"),5,sign>0?"Forward":"Return",()=>Select(line.From,line));
                }
                if(line.Length*factor<60 || nodes.Any(n=>n.First==line || n.Second==line) && factor<2.2)continue;
                if(line.RunsForward)Direction(line.Length*.68f,1);
                if(line.RunsBack)Direction(line.Length*.32f,-1);
            }
            // Use the same source and live aspect as the physical posts. At
            // district scale use compact dots. Offset crowded heads on leaders
            // instead of omitting signals beside another marker or junction.
            var lamps=new HashSet<(int,int)>();
            var detailed=new List<Point>();
            int pitch=factor<.65?5:factor<1.8?9:16;
            foreach(var line in routes.OrderByDescending(r=>r==railFocus)){
                void Post(float at,Kind kind,Brush paint,bool proposed){
                    bool left=Valley.LeftPost(kind);
                    Vector3 dir=line.Axis(at)*(left?-1:1);
                    var side=new Vector(-dir.Z,dir.X);side.Normalize();
                    var rail=Map(line.Along(at));
                    if(rail.X < -40 || rail.Y < -40 || rail.X>w+40 || rail.Y>h+40)return;
                    var pos=rail+side*Math.Max(pitch*.85,line.PostOffset*factor);
                    bool detail=pitch>=16 || line==railFocus;
                    int size=detail?15:pitch-1;
                    double half=size*.5;
                    if(detail && pitch<16)pos=rail+side*16;
                    if(w<size || h<size)return;
                    for(int i=0;i<24;i++){
                        var q=pos+side*(i/3*pitch)+new Vector(side.Y,-side.X)*((i%3==0?0:i%3==1?1:-1)*pitch);
                        q=new(Math.Clamp(q.X,half,w-half),Math.Clamp(q.Y,half,h-half));
                        var key=((int)Math.Round(q.X/pitch),(int)Math.Round(q.Y/pitch));
                        if(lamps.Contains(key) || detail && detailed.Any(p=>(p-q).Length<15))continue;
                        if(detail && i<18 && (docks.Any(p=>(Map(Valley.Dock(p))-q).Length<16) ||
                            nodes.Any(n=>(Map(n.Point)-q).Length<18)))continue;
                        lamps.Add(key);pos=q;break;
                    }
                    if(detail)detailed.Add(pos);
                    if(detail || (pos-rail).Length>pitch*1.5)Segment(rail,pos,proposed?gold:Ink("947D6743"),1);
                    string letter=kind is Kind.Follower or Kind.FollowerReturn?"C":"R";
                    var head=new Border{Width=size,Height=size,CornerRadius=new(letter=="R"?8:2),BorderBrush=proposed?paint:earth,
                        BorderThickness=new(1),Background=proposed?earth:paint,Child=detail?new TextBlock{Text=letter,FontSize=10,
                            FontWeight=FontWeights.Bold,Foreground=proposed?gold:Brushes.Black,TextAlignment=TextAlignment.Center}:null};
                    System.Windows.Automation.AutomationProperties.SetAutomationId(head,proposed?"suggested-post":"rail-post");
                    Clickable(head,(proposed?"Suggested · ":"")+(left?"Return":"Forward")+" · "+kind,()=>Select(line.From,line));
                    Put(head,pos,half,half);
                }
                var pose=line.Presentation(Land.PulseFraction);
                foreach(var head in line.SignalHeads()){
                    var kind=head.Mount?.Part.Kind??(head.Back?Kind.Return:Kind.Signal);
                    Post(head.Along,kind,line.HeadAspect(head,pose) switch{
                        Valley.RailLight.Clear=>Ink("98CC79"),Valley.RailLight.Reserved=>gold,_=>Ink("F17259")},false);
                }
                foreach(var pending in line.PendingPosts)Post(pending.Part.Along,pending.Part.Kind,gold,true);
                if(line!=railFocus || !guide)continue;
                var plan=Land.PlanSignals(line,railUse,railScale);
                foreach(var post in plan.Posts)Post(post.Along,post.Kind,gold,true);
                foreach(var gap in plan.Gaps)Segment(Map(line.Along(gap.From)),Map(line.Along(gap.To)),Ink("FF6755"),3);
            }
            foreach(var node in nodes){
                var at=Map(node.Point);
                if(district && (factor<.32 || !paired.Contains(node.Point) && Terminal(Cell.At(node.Point-Vector3.UnitY))))continue;
                bool compact=factor<(district?1.1:1.7);
                double size=compact?district?14:11:19;
                var letter=node.Kind switch{
                    Valley.RailJoin.Merge=>"M",Valley.RailJoin.Split=>"S",Valley.RailJoin.Passing=>"Y",
                    Valley.RailJoin.Crossing=>"×",_=>"Y"};
                var colour=node.Kind==Valley.RailJoin.Crossing?Ink("E9AE63"):Ink("79DDD3");
                var pin=new Border{Width=size,Height=size,CornerRadius=new(size/2),BorderThickness=new(1.5),
                    BorderBrush=junction==node?bright:earth,Background=colour,
                    Child=new Viewbox{Child=new TextBlock{Text=letter,FontWeight=FontWeights.Bold,FontSize=12,
                        Foreground=Brushes.Black,TextAlignment=TextAlignment.Center}}};
                string pointId=node.Kind.ToString().ToLowerInvariant();
                System.Windows.Automation.AutomationProperties.SetAutomationId(pin,"point-"+pointId);
                if(paired.Contains(node.Point)){
                    bool split=node.Kind==Valley.RailJoin.Split;
                    var axis=node.First.Axis(split?0:node.First.Length);
                    var direction=new Vector(axis.X,axis.Z);
                    direction.Normalize();
                    at+=direction*((split?1:-1)*(size/2+1));
                    System.Windows.Automation.AutomationProperties.SetAutomationId(pin,split?"paired-split":"paired-merge");
                }
                Clickable(pin,JoinName(node)+" · "+Title(node.First)+" / "+Title(node.Second),()=>{
                    junction=node;railFocus=null;feedback.Text="";Inspector();scroll.ScrollToTop();Draw();
                });
                Put(pin,at,size/2,size/2);
                if(junction==node)Panel.SetZIndex(pin,1);
            }
            foreach(var p in docks){
                if(district && Land.StopAt(p)==null && !Terminal(p) && (overview || junctions.Contains(p)))continue;
                var at=Map(Valley.Dock(p));
                var pin=new Border{Width=12,Height=12,CornerRadius=new(2),BorderBrush=bright,BorderThickness=new(1),
                    Background=p==railDock?gold:Land.StationLimit(p)==0?Ink("C34F40"):Ink("966238")};
                Clickable(pin,Place(p),()=>Select(p));Put(pin,at,6,6);
                if((wide && (factor>=1.65 && !district || district && Terminal(p) && factor>.24) || p==railDock) && Land.StationName(p) is string label){
                    if(district && Terminal(p))label+=$"  {Waiting(label)}/{Land.Stations(label+" queue").Count()}";
                    var name=new TextBlock{Text=label,FontSize=12,Foreground=p==railDock?gold:bright,Background=Ink("EC251A0E"),
                        Padding=new(3,1,3,1),MaxWidth=108,TextTrimming=TextTrimming.CharacterEllipsis};
                    name.Measure(new Size(108,22));Clickable(name,Place(p),()=>Select(p));
                    if(district){
                        double shift=Math.Min(48*factor+5,110);
                        Put(name,at,at.X+name.DesiredSize.Width>w?name.DesiredSize.Width:4,p.Z>0?-shift:shift+name.DesiredSize.Height);
                    }else Put(name,at,at.X+name.DesiredSize.Width>w?name.DesiredSize.Width:4,26);
                }
            }
            void Marker(Vector3 location,Brush colour,string label){
                var ring=new Ellipse{Width=18,Height=18,StrokeThickness=3,Stroke=colour,IsHitTestVisible=false};
                System.Windows.Automation.AutomationProperties.SetName(ring,label);
                Put(ring,Map(location),9,9);
            }
            Marker(Walker.Feet,Ink("75DCFE"),"You");
            if(railFocus?.MapTarget is {} goal)Marker(goal,gold,"Destination");
            foreach(var line in routes){
                if(!Land.ListedEngine(line) || district && !fleet.Contains(line))continue;
                var why=Land.WhyWaiting(line);
                var axis=line.TrainAxis(line.Centre)*(line.Backing?-1:1);
                Arrow(line.TrainPoint(line.Centre),axis,line==railFocus?gold:why==Valley.TrainWait.None?Ink("62BAEA"):Ink("F16C51"),
                    overview?4:wide?10:7,Title(line)+" · "+RailState(why)+" · "+line.Count,()=>Select(line.From,line));
            }
            if(placing){board.Children.Add(ghost);Ghost();}
        }
        single.Tick+=(_,_)=>{
            single.Stop();
            if(deferred is {} train)Select(train.From,Current(train));
        };
        Tool("Trains",ShowRoster);
        Tool(wide?"Fit":"Expand",()=>{if(wide)Reset();else ExpandedRailMap(false);});
        Tool("+",()=>Zoom(1.35));Tool("−",()=>Zoom(1/1.35));
        if(!wide)Tool("Fit",Reset);
        if(wide){
            DockPanel.SetDock(live,Dock.Left);bar.Children.Add(live);
            var key=Compact("M  Merge     S  Split     Y  Points     ×  Crossing only",12,Ink("93E1D8"),true);
            key.Margin=new(20,0,4,0);key.VerticalAlignment=VerticalAlignment.Center;
            key.TextWrapping=TextWrapping.NoWrap;key.TextTrimming=TextTrimming.CharacterEllipsis;bar.Children.Add(key);
        }else bar.Children.Add(live);
        Inspector();
        board.SizeChanged+=(_,_)=>Draw();
        // Play's animal timer sleeps in menus. Advance only the factory clock here.
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        long lastTick=0;
        timer.Tick+=(_,_)=>{
            long now=clock.ElapsedMilliseconds;
            int dt=(int)Math.Clamp(now-lastTick,0,1000);lastTick=now;
            if(!State.Focused || !board.IsVisible || State.Page==BlockPlacer.Gameplay.Page.Play || routes.Count==0)return;
            long pulse=now/500;
            Land.AdvanceForges(dt);SaveLater(now);
            if(!board.Pressed && pulse!=(now-dt)/500)Draw();
        };
        board.Loaded+=(_,_)=>{lastTick=clock.ElapsedMilliseconds;timer.Start();Draw();};
        board.Unloaded+=(_,_)=>{single.Stop();timer.Stop();};
    }
}
