using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Valley;
using Condition=BlockPlacer.Gameplay.Valley.Condition;
using Route=BlockPlacer.Gameplay.Valley.Route;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    TrainStop[]? copiedStops;
    static string RuleName(Departure rule)=>rule switch{
        Departure.Ready=>"Ready",Departure.AnyLoad=>"Any load",Departure.WaterLevel=>"Water level",
        Departure.Seconds=>"Time at stop",Departure.Idle=>"Inactive",Departure.Quantity=>"Cargo count",
        Departure.Stock=>"Station stock",Departure.Reserve=>"Fuel range",Departure.Signal=>"Clear signal",_=>rule.ToString()
    };
    static string RuleText(Condition c)=>RuleName(c.Rule)+(c.Value==0?"":" "+c.Value+
        (c.Rule is Departure.Seconds or Departure.Idle?"s":""));
    // Evaluate queued paths on hover only, never for the entire roster each frame.
    void ArrivalTip(FrameworkElement target,TextBlock label,Func<Route?> current){
        var tip=new ToolTip();
        tip.Opened+=(_,_)=>{
            var train=current();
            tip.Content=train is {Waiting:true} && Land.ArrivalSeconds(train) is int seconds?
                $"{label.Text} · ETA {seconds}s":label.Text;
        };
        target.ToolTip=tip;
    }
    string ScheduleStatus(Route train){
        if(train.OrdersPending)return "Changes at home";
        if(train.Schedule is not {} plan)return "";
        if(plan.Gridlocked(train))return "Gridlock";
        if(plan.Suspended)return train.InCab?"Driving":train.Recalling?"Rejoining":"Manual";
        string prefix=$"{plan.Index+1}/{plan.Stops.Count} · ";
        if(plan.Wait is TrainWait.Queue or TrainWait.NoRoute or TrainWait.Signal or TrainWait.Block or TrainWait.Held)
            return prefix+RailState(plan.Wait);
        if(plan.EnRoute && Land.ArrivalSeconds(train) is int seconds)return prefix+$"ETA {seconds}s";
        if(plan.EnRoute)return prefix+(train.Speed==0?"Departing":"En route");
        return prefix+plan.Current.Action+" · "+plan.Elapsed/1000+"s";
    }

    Action RailPerformance(StackPanel controls,List<Route> fleet,Func<Route,string> title,Action<Cell,Route?> select){
        var summary=Text("",12,bright);controls.Children.Add(summary);
        var held=VillageButton("Locate blocker",()=>{});
        Route? blocker=null;
        held.Click+=(_,_)=>{if(blocker!=null)select(blocker.From,blocker);};
        controls.Children.Add(held);
        return ()=>{
            var active=fleet.Where(t=>t.OnSchedule).ToArray();
            long served=active.Sum(t=>t.Schedule!.StopsServed);
            double dwell=active.Sum(t=>t.Schedule!.DwellMs)/1000d/Math.Max(1,served);
            int queues=active.Count(t=>t.Waiting);
            int locks=active.Count(t=>t.Schedule!.Gridlocked(t));
            summary.Text=$"Schedules · {active.Length} active\n{active.Sum(t=>t.Schedule!.UnitsDelivered):N0} delivered · {dwell:0.#}s avg stop\n{queues} queued · {locks} gridlocked";
            summary.ToolTip="Since load or schedule change";
            blocker=active.Select(t=>t.Schedule!.BlockedBy).FirstOrDefault(b=>b!=null && fleet.Contains(b));
            held.Visibility=blocker==null?Visibility.Collapsed:Visibility.Visible;
            if(blocker!=null)held.Content="Blocking · "+title(blocker);
        };
    }

    // Reuse the map inspector and its scrolling column. A draft stays local
    // until every member's round trip passes validation.
    Action ScheduleMenu(Route train,Cell[] docks,StackPanel controls,
        Func<Cell,string> place,Func<Route,string> title,Action back,Action<string?,string> report){
        var draft=Land.ScheduleDraft(train).ToList();
        var members=Land.ScheduleMembers(train);
        var progress=Compact("",13,gold,true);
        ArrivalTip(progress,progress,()=>train);
        var markers=new List<(int Row,TextBlock Text)>();
        void Update(){
            progress.Text=train.Schedule is {BlockedBy:{} blocker}? "Held by "+title(blocker):
                train.Schedule==null && !train.OrdersPending?"Current delivery":ScheduleStatus(train);
            foreach(var (row,label) in markers)
                label.Text=(train.Schedule?.Index==row?"▶ ":"")+(row+1).ToString("00");
        }
        void Add(UIElement item)=>controls.Children.Add(item);
        void Start(string caption,Action action){
            controls.Children.Clear();markers.Clear();
            Add(VillageButton("‹ "+caption,action));
        }
        Button Button(string label,Action click,bool selected=false){
            var b=VillageButton(label,click,selected);Add(b);return b;
        }
        void Pair(string left,Action first,string right,Action second){
            var row=new UniformGrid{Columns=2};
            row.Children.Add(VillageButton(left,first));row.Children.Add(VillageButton(right,second));Add(row);
        }
        void ListStops(){
            Start(title(train),back);
            Add(SectionBand("SCHEDULE"));Add(progress);
            for(int i=0;i<draft.Count;i++){
                int row=i;
                var stop=draft[i];
                var index=Compact("",13,gold,true);
                markers.Add((row,index));
                var detail=stop.Action+" · "+RuleText(stop.Leave);
                if(stop.Also!=null)detail+=(stop.Either?" or ":" and ")+RuleText(stop.Also);
                var b=ChoiceRow(index,place(stop.At),detail,false,()=>Edit(row),true,false);
                b.ToolTip=place(stop.At)+" · "+detail;
                System.Windows.Automation.AutomationProperties.SetName(b,"Edit stop "+(i+1));Add(b);
            }
            Update();
            if(draft.Count<MaxStops)Button("+ Add stop",()=>Stations(draft.Count));
            var issue=Land.CheckSchedule(train,draft,out float distance);
            if(issue!=null)Add(Text(issue,13,gold));
            else{
                Add(Compact($"Round trip · {Math.Ceiling(distance):N0} blocks",12,muted));
                if(distance>train.TotalRange)Add(Text("Check fuel on route",12,gold));
            }
            if(members.Length>1){
                Add(SectionBand("GROUP · "+members.Length));
                Add(Text(string.Join(", ",members.Select(title)),12,muted));
            }
            Button(members.Length>1?"Save group schedule":"Save schedule",()=>{
                var error=Land.SetSchedule(train,draft);
                report(error,members.Any(m=>m.OrdersPending)?"Applies at home":"Schedule saved");
            },true).IsEnabled=issue==null;
            Pair("Copy",()=>{copiedStops=draft.ToArray();ListStops();},"Paste",()=>{
                if(copiedStops==null)return;
                draft=copiedStops.ToList();draft[0]=draft[0] with{At=train.From};ListStops();
            });
            if(train.Schedule!=null || train.OrdersPending)Button("Restore delivery",()=>report(Land.SetSchedule(train,null),
                members.Any(m=>m.OrdersPending)?"Restores at home":"Delivery restored"));
        }
        void Stations(int row){
            Start("Schedule",ListStops);Add(SectionBand("SELECT STOP"));
            foreach(var p in docks.OrderBy(place)){
                var label=place(p);
                if(Land.StationName(p) is string name && Land.Stations(name).Skip(1).Any())label+=$" · {p.X}, {p.Z}";
                var b=OptionButton(Compact(label,13,bright),()=>{
                    if(row==draft.Count)draft.Add(new(p,StopAction.Pass,new()));
                    else draft[row]=draft[row] with{At=p};
                    Edit(row);
                });
                b.ToolTip=label;
                System.Windows.Automation.AutomationProperties.SetName(b,label);Add(b);
            }
        }
        void Edit(int row){
            Start("Schedule",ListStops);
            var stop=draft[row];
            void Change(TrainStop next){draft[row]=next;Edit(row);}
            Add(SectionBand("STOP "+(row+1)));
            if(row==0)Add(Text(place(stop.At),13,gold));
            else Button(place(stop.At),()=>Stations(row));
            Add(Compact("Action",12,muted));
            var actions=new UniformGrid{Columns=2};
            foreach(var action in Enum.GetValues<StopAction>())
                actions.Children.Add(VillageButton(action.ToString(),()=>Change(stop with{Action=action}),action==stop.Action));
            Add(actions);
            Button(stop.Filter==Tile.Air?"All cargo":Label(stop.Filter),()=>{
                Start("Stop "+(row+1),()=>Edit(row));Add(SectionBand("CARGO FILTER"));
                Button("All cargo",()=>Change(stop with{Filter=Tile.Air}));
                var choices=docks.SelectMany(p=>Land.Contents(Land.CargoAt(p))?.Keys.AsEnumerable()??[])
                    .Concat(Walker.Bag.Keys).Append(train.CargoItem??Tile.Air).Append(stop.Filter);
                if(train.Kit.Tank!=null)choices=choices.Append(Tile.Water);
                foreach(var item in choices.Where(t=>t!=Tile.Air && t!=Tile.Floor).Distinct().OrderBy(Label))
                    Add(VillageButton(Label(item),()=>Change(stop with{Filter=item}),stop.Filter==item,ItemArt(item,18)));
            });
            Add(SectionBand("LEAVE WHEN"));
            void Choose(bool extra){
                Start("Stop "+(row+1),()=>Edit(row));Add(SectionBand("CONDITION"));
                foreach(var rule in Enum.GetValues<Departure>()){
                    int value=rule switch{
                        Departure.Seconds=>60,Departure.Idle=>5,Departure.Reserve=>256,
                        Departure.Quantity or Departure.Stock or Departure.WaterLevel=>1,_=>0
                    };
                    Button(RuleName(rule),()=>Change(extra?stop with{Also=new(rule,value)}:stop with{Leave=new(rule,value)}));
                }
                if(extra && stop.Also!=null)Button("Remove condition",()=>Change(stop with{Also=null,Either=false}));
            }
            void ConditionRow(Condition condition,bool extra){
                Button(RuleName(condition.Rule),()=>Choose(extra),true);
                if(condition.Value==0 && condition.Rule is not (Departure.Seconds or Departure.Idle or Departure.Reserve or
                    Departure.Quantity or Departure.Stock or Departure.WaterLevel))return;
                var label=condition.Rule switch{
                    Departure.Seconds or Departure.Idle=>"Seconds",Departure.Reserve=>"Blocks",_=>"Units"
                };
                Add(Compact(label,12,muted));
                var field=new TextBox{Text=condition.Value.ToString(),MaxLength=9,Foreground=bright,Background=earth,
                    CaretBrush=gold,Padding=new(4),Margin=new(2)};
                System.Windows.Automation.AutomationProperties.SetName(field,label);
                field.TextChanged+=(_,_)=>{
                    int.TryParse(field.Text,out int n);
                    var edited=condition with{Value=n};
                    stop=extra?stop with{Also=edited}:stop with{Leave=edited};
                    draft[row]=stop;
                };
                Add(field);
            }
            ConditionRow(stop.Leave,false);
            if(stop.Also==null)Button("+ Condition",()=>Choose(true));
            else{
                Pair(stop.Either?"AND":"✓ AND",()=>Change(stop with{Either=false}),
                    stop.Either?"✓ OR":"OR",()=>Change(stop with{Either=true}));
                ConditionRow(stop.Also,true);
            }
            Button("Done",ListStops,true);
            if(row==0)return;
            void Move(int to){
                if(to<=0 || to>=draft.Count)return;
                (draft[row],draft[to])=(draft[to],draft[row]);Edit(to);
            }
            Pair("Up",()=>Move(row-1),"Down",()=>Move(row+1));
            if(draft.Count>2)Button("Remove stop",()=>{draft.RemoveAt(row);ListStops();});
        }
        ListStops();
        return Update;
    }
}
