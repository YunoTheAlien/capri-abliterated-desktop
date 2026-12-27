using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        readonly HashSet<Key> held=[];
        SneakToggle sneak;
        internal bool Sneaking=>sneak.Moving(held.Contains(controls["sneak"]));
        internal void ReleaseKey(Key key){
            if(held.Remove(key) && key==controls["sneak"])sneak.Release();
        }
        readonly Queue<PlayCommand> actions=[];
        readonly CameraPointer pointer=new();
        float yaw,pitch;
        bool mining,primaryPressed,building,placeOnce,stopPending;
        long nextBuild;
        int idle;
        void SetupControls(){
            PreviewKeyDown+=(_,e)=>{
                if(client==null && e.Key==Key.Enter){Join();e.Handled=true;return;}
                if(client==null || !client.Connected)return;
                e.Handled=Press(e.Key,e.IsRepeat);
            };
            PreviewKeyUp+=(_,e)=>ReleaseKey(e.Key);
            world.MouseDown+=(_,e)=>Use(e.ChangedButton,true);
            world.MouseUp+=(_,e)=>Use(e.ChangedButton,false);
            world.LostMouseCapture+=(_,_)=>{if(capture && !Paused && !ending)Pause();};
            world.MouseWheel+=(_,e)=>{
                if(!Paused && Snapshot is {} v)Queue(new(PlayAction.Select,Slot:(v.Selected+(e.Delta>0?9:1))%10));
            };
        }
        internal void Use(MouseButton button,bool down){
            if(down)sneak.Modified();
            if(Paused)return;
            if(Snapshot?.Capture is {} pick){
                if(down && button==MouseButton.Right){
                    var action=held.Contains(controls["sneak"])?GuideAction.UndoCorner:GuideAction.PickCorner;
                    Queue(new(PlayAction.BuildGuide,Guide:new(action,Token:pick.Token)));
                }
                return;
            }
            if(button==MouseButton.Left){
                if(down && !mining)primaryPressed=true;
                mining=down;
            }else if(button==MouseButton.Right){
                if(down && Snapshot is {Self.Held:Tile.ChestTrolley}){
                    building=false;placeOnce=true;nextBuild=0;return;
                }
                if(down && Snapshot?.Guide is {} guide){
                    building=placeOnce=false;
                    if(held.Contains(controls["run"])){RailMenu();return;}
                    if(mirror?.Preview==null)return;
                    bool modifier=held.Contains(controls["sneak"]);
                    if(!guide.Marked || modifier){
                        var action=!guide.Marked?(modifier?GuideAction.Move:GuideAction.Mark):
                            guide.Assigned==null?GuideAction.Help:GuideAction.CancelHelp;
                        Queue(GuideClick(action,guide));return;
                    }
                    if(guide.Assigned==null){building=placeOnce=true;nextBuild=0;}
                    return;
                }
                if(down && Snapshot is {Self.Held:Tile.BreedingBook} reader &&
                    (reader.Creative || reader.Pack.Any(p=>p.Item==Tile.BreedingBook && p.Count>0))){
                    ReadBook();return;
                }
                if(down && Snapshot is {Self.Held:Tile.WateringCan,Companion:{} helper} garden && held.Contains(controls["sneak"])){
                    building=placeOnce=false;
                    if(helper.Garden!=null)Queue(new(PlayAction.Company,Order:CompanyOrder.CancelWater));
                    else if(garden.Target is {} root)Queue(new(PlayAction.Company,At:root,Order:CompanyOrder.WaterPatch));
                    else Hint("Aim at a growing crop");
                    return;
                }
                if(down && Snapshot is {Self.Held:Tile.Air,Speaker:null} && AskCompany())return;
                if(down && Snapshot is {Conveyor:{} belt} view){
                    building=placeOnce=false;
                    if(belt.Port>=0 && view.Self.Held==Tile.Air && held.Contains(controls["sneak"]))
                        BeltClick(belt,BeltOperation.Remove);
                    else if(belt.Closed && belt.Port<0)Hint("Use the input or export pulley");
                    else OpenPack(true);
                    return;
                }
                if(down && Snapshot is {Self.Held:Tile.DriveBelt,Target:{} axle} snap && snap.At(axle)==Tile.Axle){
                    building=placeOnce=false;
                    Queue(new(PlayAction.Conveyor,Tile.DriveBelt,axle,Belt:new(BeltOperation.Fit)));
                    return;
                }
                if(down && Snapshot is {Self.Held:Tile.BuilderHammer} hammer && hammer.Rail?.From==null && held.Contains(controls["run"])){
                    RailMenu();return;
                }
                if(down && Snapshot is {Rail:{} rail} current){
                    building=placeOnce=false;
                    Queue(new(PlayAction.Rail,current.Self.Held,Run:held.Contains(controls["run"]),
                        Sneak:held.Contains(controls["sneak"]),RailToken:rail.Token));
                    return;
                }
                if(down && Snapshot?.Site is {} site){OpenSite(site);return;}
                if(down && Snapshot?.Storage!=null){OpenPack();return;}
                if(down && Snapshot is {Wheel:{} wheel,Target:{} hub} state &&
                    (!wheel.Extend || held.Contains(controls["run"]))){
                    building=placeOnce=false;
                    Queue(new(PlayAction.Wheel,wheel.Kind,hub,Wheel:new(wheel.State,held.Contains(controls["run"]),state.Self.Held)));
                    return;
                }
                building=down;
                if(down){placeOnce=true;nextBuild=0;}
            }
        }
        internal bool Press(Key key,bool repeat=false){
            if(Snapshot?.Guide is {Draft:true} draft){
                if(key!=Key.Escape || Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true})return false;
                if(!repeat)Queue(GuideClick(GuideAction.DiscardDraft,draft));
                return true;
            }
            if(inPack && slots.dragSource!=null){
                if(key==Key.Escape)slots.CancelSlotDrag();
                return true;
            }
            if(directory!=null){
                if(pending!=null)return true;
                if(slots.dragSource!=null){if(key==Key.Escape)slots.CancelSlotDrag();return true;}
                if(key!=Key.Escape)return false;
                if(!repeat)DirectoryBack();
                return true;
            }
            if(repeat)return true;
            if(asking && key==Key.Escape){LeaveConversation();return true;}
            if(asking || sitePending)return true;
            if(siteView!=null){
                if(key==Key.Escape || key==controls["blocks"])Resume();
                return true;
            }
            if(town.Current!=null)return town.KeyPress(key,repeat);
            if(key==Key.Escape || key==controls["blocks"]){
                if(inPack || !Paused)Pause();else Resume();
                return true;
            }
            if(key==controls["inventory"]){
                if(inPack)Resume();else OpenPack();
                return true;
            }
            if(Paused)return false;
            if(key==Key.R && Snapshot?.Guide is {Marked:false} preview){
                Queue(GuideClick(GuideAction.Rotate,preview));return true;
            }
            if(key==controls["talk"] && Snapshot?.Speaker is {} who){
                BeginConversation(who);
                return true;
            }
            if(key==controls["talk"] && AskCompany())return true;
            if(key==controls["save"] && server!=null){Pause();SaveShared(true);return true;}
            if(key==controls["empty"])Queue(new(PlayAction.Select,Slot:ExplorerState.BindingCount));
            else if(Array.FindIndex(rowBindings,k=>controls[k]==key) is >=0 and var slot)
                Queue(new(PlayAction.Select,Slot:slot));
            else if(held.Add(key) && key==controls["sneak"])sneak.Press();
            return true;
        }
        void Queue(PlayCommand cmd){
            if(actions.Count<8)actions.Enqueue(cmd);
        }
        Point Centre(){
            var screen=world.PointToScreen(new(world.ActualWidth*.5,world.ActualHeight*.5));
            return new(Math.Round(screen.X),Math.Round(screen.Y));
        }
        internal void Turn(float x,float y){
            yaw=MathF.IEEERemainder(yaw+x,MathF.Tau);pitch=Math.Clamp(pitch+y,-1.55f,1.55f);
        }
        void ReadLook(){
            if(!world.IsMouseCaptured || !IsActive)return;
            var centre=Centre();
            var delta=world.PointFromScreen(centre+pointer.Read(centre))-world.PointFromScreen(centre);
            Turn((float)delta.X*.0031f,(float)-delta.Y*.0031f);
        }
        void ReleaseInput(){
            held.Clear();sneak=default;mining=primaryPressed=building=placeOnce=false;actions.Clear();stopPending=true;
            world.Cursor=null;pointer.Reset();
            if(world.IsMouseCaptured)world.ReleaseMouseCapture();
        }
        internal void Pause(){
            Menu();ReleaseInput();
            if(IsVisible && !busy)_=UpdateRoom();
        }
        internal void Resume(){
            if(client?.Connected!=true || Snapshot==null || ending)return;
            ClearSite();ClearRoster();inPack=false;shade.Visibility=Visibility.Collapsed;
            if(capture && IsVisible && IsActive && world.ActualWidth>0){
                world.Focusable=true;Keyboard.Focus(world);
                if(world.CaptureMouse()){world.Cursor=Cursors.None;pointer.Centre(Centre());}
            }
        }
        PlayCommand Input(){
            int Axis(string key)=>held.Contains(controls[key])?1:0;
            var primary=primaryPressed?(mining?PrimaryButton.Down:PrimaryButton.Tap):
                mining?PrimaryButton.Held:PrimaryButton.Up;
            primaryPressed=false;
            return new(PlayAction.Input,Right:Axis("right")-Axis("left"),Forward:Axis("forward")-Axis("back"),
                Yaw:yaw,Pitch:pitch,Jump:Axis("previewJump")==1,Run:Axis("run")==1,Sneak:Sneaking,Primary:primary);
        }
        internal async Task UpdateRoom(bool force=false){
            if(ending || busy || client?.Connected!=true || Snapshot is not {} prior)return;
            if(!force && Paused && !stopPending && actions.Count==0 && ++idle<10)return;
            idle=0;busy=true;
            try{
                if(!Paused)ReadLook();
                PlayCommand cmd;
                if(stopPending){stopPending=false;cmd=new(PlayAction.Stop);}
                else if(actions.TryDequeue(out var queued))cmd=queued;
                else if(directory!=null)cmd=new(PlayAction.Roster,Roster:directory);
                else if(Paused)cmd=new(PlayAction.Observe);
                else cmd=Input();
                var reply=await client.Send(cmd with{PackPage=packPage},lifetime.Token);
                if(ending)return;
                if(!Paused && (building || placeOnce) && reply.View.Tick>=nextBuild && cmd.Action==PlayAction.Input){
                    placeOnce=false;
                    nextBuild=reply.View.Tick+260;
                    // The input response can carry part of a design that is
                    // continued by the placement response on this same tick.
                    mirror!.Show(reply.View);
                    cmd=prior.Guide is {Marked:true} guide?GuideClick(GuideAction.Fit,guide):new(PlayAction.Place);
                    reply=await client.Send(cmd,lifetime.Token);
                    if(ending)return;
                }
                var v=reply.View;
                bool travel=cmd.Action is PlayAction.VisitWell or PlayAction.VisitGroves or PlayAction.VisitSurface;
                if(travel && reply.Result.Status==PlayStatus.Applied){
                    yaw=v.Self.Yaw;pitch=v.Self.Pitch;lastSun=null;
                }
                if(cmd is {Action:PlayAction.Company,Order:CompanyOrder.WaterPatch} && reply.Result.Status==PlayStatus.Applied)
                    hintUntil=0;
                Draw(v);
                if(cmd.Action==PlayAction.Input && reply.Result.Message is {} attack)Hint(attack);
                if(v.Guide is {Draft:true} draft && !stopPending){
                    ShowDraft(draft,reply.Result.Message);return;
                }
                if(prior.Guide!=null && v.Guide==null)building=placeOnce=false;
                if(cmd.Action==PlayAction.BuildGuide){
                    GuideResult(cmd.Guide!,reply);return;
                }
                if(travel){
                    actions.Clear();
                    if(reply.Result.Status==PlayStatus.Applied)Resume();
                    else if(Paused)Menu("Landing blocked");
                    else Hint("Landing blocked");
                    return;
                }
                if(cmd.Action==PlayAction.Wheel){
                    if(reply.Result.Status==PlayStatus.Blocked && reply.Result.Message is {} wheelNote)
                        target.Text=WheelHelp(wheelNote);
                    return;
                }
                if(server!=null && (spreadingSave || v.Tick-savedAt>=WorkshopWindow.SaveEvery))SaveTimedShared();
                if(cmd.Action==PlayAction.Converse){
                    // Closing a chat must also discard its late reply, even after reopening with the same person.
                    if(cmd.Choice is {} choice && ReferenceEquals(choice,pendingTalk))Respond(choice,reply.Result);
                    return;
                }
                if(asking || town.Current!=null)return;
                if(cmd.Action==PlayAction.Company){
                    if(Paused && !inPack && directory==null && siteView==null)Menu(reply.Result.Message);
                    else if(!Paused && reply.Result.Message is {} message)Hint(message);
                    return;
                }
                if(directory!=null){
                    if(cmd.Roster!=null)ReceiveRoster(cmd.Roster,reply.Result);
                    return;
                }
                if(siteView!=null){UpdateSite(cmd,reply);return;}
                if(cmd.Action==PlayAction.Rail && cmd.Plan!=null && reply.Result.Status==PlayStatus.Applied){
                    hintUntil=0;return;
                }
                if(cmd.Action is PlayAction.Conveyor or PlayAction.Rail && !inPack && reply.Result.Message is {} note){
                    Hint(note);return;
                }
                if(inPack && (refreshPack || cmd.Action!=PlayAction.Observe || v.Pages!=prior.Pages ||
                    v.Conveyor?.Revision!=prior.Conveyor?.Revision || v.Conveyor?.Port!=prior.Conveyor?.Port ||
                    !v.Tools.AsSpan().SequenceEqual(prior.Tools) ||
                    !v.Pack.SequenceEqual(prior.Pack) || !(v.Storage??[]).SequenceEqual(prior.Storage??[]) ||
                    (v.Storage==null)!=(prior.Storage==null))){
                    refreshPack=slots.dragSource!=null;
                    if(!refreshPack)Inventory(v);
                }
                else if(Paused && !inPack && (v.Other==null)!=(prior.Other==null))Menu();
                if(reply.Result.Status==PlayStatus.Blocked){
                    if(inPack)Message(reply.Result.Message??"Action unavailable. Check your reach, space and supplies.");
                    else target.Text="Out of reach or blocked";
                }
            }catch(Exception e) when(ConnectionError(e)){
                if(ending)return;
                pulse.Stop();busy=false;Menu("Connection lost. Reconnect to restore your place.");ReleaseInput();
            }finally{busy=false;}
        }

        bool beltOpen;
        void OpenPack()=>OpenPack(false);
        void OpenPack(bool onBelt){
            if(Snapshot is not {} v)return;
            beltOpen=onBelt;
            inPack=true;shade.Visibility=Visibility.Visible;ReleaseInput();
            packPage=0;Inventory(v);Queue(new(PlayAction.Observe));
        }
        void Inventory(PlayView v){
            shade.Child=null;
            var belt=!beltOpen || v.Conveyor is {Closed:true,Port:<0}?null:v.Conveyor;
            packPage=Math.Min(packPage,v.Pages-1);
            var body=new StackPanel{Width=v.Storage==null?540:830};
            var top=new DockPanel();
            var back=ButtonFor("Back to game",Resume);
            DockPanel.SetDock(back,Dock.Right);top.Children.Add(back);
            top.Children.Add(Text("INVENTORY",19,bright,true));body.Children.Add(top);
            if(belt!=null)BeltRow(body,belt);
            var panels=Line();
            StackPanel Items(string title,PackCount[] items,bool chest){
                var column=new StackPanel{Width=chest?280:534};
                column.Children.Add(SectionBand(title));
                var grid=new UniformGrid{Columns=chest?1:2};
                foreach(var entry in items){
                    var row=Line();
                    var tool=chest?null:v.Tools?.FirstOrDefault(t=>t.Item==entry.Item);
                    var name=tool==null?Label(entry.Item):ToolName(entry.Item,tool.Head);
                    row.Children.Add(SharedItem(entry.Item,24,tool));
                    var label=Text(name+"  × "+entry.Count,13,bright,true);
                    label.Width=chest?130:v.Storage!=null?110:122;label.TextTrimming=TextTrimming.CharacterEllipsis;
                    label.ToolTip=label.Text;
                    row.Children.Add(label);
                    void Stock(bool all){
                        if(v.Target is {} pos)Queue(new(chest?all?PlayAction.TakeStack:PlayAction.Take:
                            all?PlayAction.StoreStack:PlayAction.Store,entry.Item,pos));
                    }
                    var use=Pick(row,()=>{
                        if(chest)Stock(false);
                        else if(belt!=null)BeltClick(belt,BeltOperation.Load,entry.Item,to:InputSlot(belt));
                        else{Queue(new(PlayAction.Equip,entry.Item));Resume();}
                    },!chest && entry.Item==v.Self.Held);
                    use.ToolTip=(chest?"Take one ":belt!=null?"Load one ":"Equip ")+name;
                    System.Windows.Automation.AutomationProperties.SetName(use,use.ToolTip.ToString());
                    var line=Line();line.Children.Add(use);
                    if(belt!=null){
                        use.IsEnabled=Enumerable.Range(0,belt.Slots.Length).Any(belt.CanLoad);
                        if(use.IsEnabled)slots.DragFrom(use,new SlotItem(entry.Item,SlotOrigin.Pack));
                    }else if(v.Storage!=null){
                        if(!chest)line.Children.Add(ButtonFor("1",()=>Stock(false)));
                        line.Children.Add(ButtonFor("All",()=>Stock(true)));
                    }else if(ExplorerState.Nourishment(entry.Item)>0){
                        line.Children.Add(ButtonFor("Eat",()=>{Queue(new(PlayAction.Equip,entry.Item));Queue(new(PlayAction.Eat));}));
                    }
                    grid.Children.Add(line);
                }
                if(items.Length==0)grid.Children.Add(Text("Empty",14,muted));
                column.Children.Add(grid);
                if(belt!=null && !chest){
                    column.Background=Brushes.Transparent;
                    System.Windows.Automation.AutomationProperties.SetName(column,"Belt to pack");
                    slots.DropOn(column,value=>value is SlotItem {From:SlotOrigin.Belt} source?
                        ()=>BeltClick(belt,BeltOperation.Take,source.Kind,source.Index):null);
                }
                return column;
            }
            panels.Children.Add(Items("YOUR PACK",v.Pack,false));
            if(v.Storage!=null)panels.Children.Add(Items("STORAGE",v.Storage,true));
            body.Children.Add(panels);
            if(v.Pages>1){
                var pages=Line();
                void TurnPage(int n){packPage=Math.Clamp(packPage+n,0,v.Pages-1);Queue(new(PlayAction.Observe));}
                pages.Children.Add(ButtonFor("Previous",()=>TurnPage(-1)));
                pages.Children.Add(Text($"{packPage+1} / {v.Pages}"));
                pages.Children.Add(ButtonFor("Next",()=>TurnPage(1)));body.Children.Add(pages);
            }
            body.Children.Add(Text(belt!=null?BeltHelp(belt):v.Storage==null?"Select an item to equip it.":
                "Select a stored item to take one. Use 1 or All beside a pack item to store it.",13,muted));
            if(status.Parent is Panel old)old.Children.Remove(status);
            status.Visibility=Visibility.Collapsed;body.Children.Add(status);
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(12)};
        }
    }
}
