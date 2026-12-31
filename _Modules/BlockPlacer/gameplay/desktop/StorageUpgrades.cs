using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    sealed record InstalledUpgrade(int Index,Action Remove);
    sealed record StoredStack(Action Take);
    static Button InventoryCell(Grid art,Action click,bool selected=false){
        var button=Pick(art,click,selected);
        button.Width=46;button.Height=46;button.Padding=new(1);button.Margin=new(2);
        return button;
    }
    Grid StackArt(Tile item,int count=0){
        var art=new Grid{Width=40,Height=40};
        if(item!=Air)art.Children.Add(ItemArt(item,37));
        if(count>0){
            var n=Compact(count.ToString(),13,bright,true);
            n.Background=earth;n.HorizontalAlignment=HorizontalAlignment.Right;n.VerticalAlignment=VerticalAlignment.Bottom;
            art.Children.Add(n);
        }
        return art;
    }
    void FillCells(Panel grid,int total,Action? click=null){
        while(grid.Children.Count<total)grid.Children.Add(InventoryCell(StackArt(Air),click??(()=>{})));
    }
    static int RowsOfEight(int count)=>Math.Max(24,8*((count+7)/8));
    void UpgradeGrid(StackPanel panel,UpgradeSupport support,Tile[] slots,bool locked,
        Action<int,Tile,int> change,Tile selected=Air,bool tankLocked=false){
        int rack=Array.FindIndex(slots,CapacityRack.IsRack);
        var grade=rack<0?Air:slots[rack];
        string tier=grade==Air?"":CapacityRack.Name(grade)+" · ";
        panel.Children.Add(SectionBand("UPGRADES",$"{tier}{slots.Count(t=>t!=Air)} / {slots.Length}"));
        var row=new WrapPanel();panel.Children.Add(row);
        bool Accept(Tile kind)=>UpgradeItems.Accepts(support,kind) && Walker.Bag.GetValueOrDefault(kind)>0;
        for(int i=0;i<slots.Length;i++){
            int index=i;
            var item=slots[i];
            bool held=index==rack && locked || item==TrainTank && tankLocked;
            var art=StackArt(item);
            if(held){
                var tag=Compact("LOCK",9,gold,true);
                tag.VerticalAlignment=VerticalAlignment.Bottom;tag.Background=earth;art.Children.Add(tag);
            }
            void Remove()=>change(index,Air,-1);
            var slot=InventoryCell(art,()=>{
                if(Accept(selected))change(index,selected,-1);
                else if(item!=Air)Remove();
            });
            slot.ToolTip=item==Air?"Upgrade":Label(item)+(held?" · Locked":"");
            System.Windows.Automation.AutomationProperties.SetName(slot,$"Upgrade slot {index+1}, {(item==Air?"empty":Label(item))}");
            if(item!=Air)DragFrom(slot,new InstalledUpgrade(index,Remove));
            DropOn(slot,value=>value switch{
                SlotItem {Carried:true} stack when Accept(stack.Kind)=>()=>change(index,stack.Kind,-1),
                InstalledUpgrade source when source.Index!=index=>()=>change(index,Air,source.Index),
                _=>null
            });
            row.Children.Add(slot);
        }
    }

    void ComputerUpgrades(StackPanel panel,Cell at){
        var sockets=Valley.Sockets;
        int used=Enumerable.Range(0,sockets.Count).Count(i=>Land.Card(at,i)!=Air);
        panel.Children.Add(SectionBand("UPGRADES",$"{used} / {sockets.Count}"));
        var grid=new WrapPanel();panel.Children.Add(grid);
        string[] ratings=["4 cores","16 GB","16 GB VRAM · 48 CUDA","4 slots",""];
        for(int i=0;i<sockets.Count;i++){
            int index=i;
            var item=Land.Card(at,i);var type=sockets[i];
            void Apply(Tile next){
                if(Walker.FitComputer(Land,at,index,next) is string error){Notice(error);return;}
                pending=null;Changed();DrawBelt();OutdoorStorage();
            }
            var cell=InventoryCell(StackArt(item),()=>{
                if(pending==type){Apply(type);return;}
                foreach(Button other in grid.Children)other.ClearValue(Control.BorderBrushProperty);
                ((Button)grid.Children[index]).BorderBrush=gold;
            });
            cell.ToolTip=Label(type)+(item!=Air && ratings[i]!=""?" · "+ratings[i]:"");
            System.Windows.Automation.AutomationProperties.SetName(cell,$"Component {index+1}, {Label(type)}");
            if(item!=Air){
                cell.PreviewMouseDoubleClick+=(_,e)=>{e.Handled=true;Apply(Air);};
                DragFrom(cell,new StoredStack(()=>Apply(Air)));
            }
            DropOn(cell,value=>value is SlotItem {Carried:true} s && s.Kind==type?()=>Apply(type):null);
            grid.Children.Add(cell);
        }
    }
    void StorageUpgrades(StackPanel panel,Cell? at){
        void Apply(string? error){
            if(error!=null){Notice(error);return;}
            pending=null;Changed();DrawBelt();OutdoorStorage();
        }
        if(at is Cell block && Land.Block(block)!=Tile.Chest)return;
        var current=at is Cell chest?Land.ChestRack(chest):Walker.PackRack?.Item??Air;
        var used=Walker.Pockets?.Count??0;
        var locked=at is Cell c?Land.Contents(c)?.Count>Valley.ChestSlots:used>0;
        var slots=new Tile[1+CapacityRack.Level(current)];
        int position=at is Cell p?Land.RackIndex(p):Walker.PackIndex;
        slots[position]=current;
        UpgradeGrid(panel,UpgradeItems.Storage,slots,locked,(index,item,from)=>{
            if(from>=0)item=current;
            Apply(at is Cell box?Walker.FitChest(Land,box,item,index):Walker.FitPack(item,index));
        },pending??Air);
        if(at!=null || current==Air)return;
        int capacity=CapacityRack.Pockets(current);
        panel.Children.Add(SectionBand("BACKPACK",$"{used} / {capacity}"));
        var grid=new WrapPanel{Background=Brushes.Transparent};
        DropOn(grid,value=>value is SlotItem {Carried:true} source?()=>Apply(Walker.PocketStack(source.Kind,false)):null);
        foreach(var (kind,n) in Walker.Pockets??[]){
            void Take()=>Apply(Walker.PocketStack(kind,true));
            var button=InventoryCell(StackArt(kind,n),Take);
            button.ToolTip=Label(kind);DragFrom(button,new StoredStack(Take));grid.Children.Add(button);
        }
        FillCells(grid,capacity,()=>{if(pending is Tile t)Apply(Walker.PocketStack(t,false));});
        panel.Children.Add(grid);
    }

    WrapPanel TrainInventory(StackPanel panel,Valley.Route line,Action<string?,string> message,Func<bool> present){
        var kit=line.Kit;
        var slots=kit.Slots()[..(1+CapacityRack.Level(kit.Grade))];
        void Change(int index,Tile item,int from){
            if(!present() || !line.Kit.SameFittings(kit)){message("Check train","");return;}
            if(!CanBind(BuilderHammer)){message("Carry a builder hammer","");return;}
            message(Walker.FitTrainSlot(Land,line,index,item,from),"");
        }
        if(line.Locomotive)UpgradeGrid(panel,UpgradeItems.Locomotive,slots,
            kit.Used>0 || line.Count>CapacityRack.Freight(Air),Change,tankLocked:line.TankRequired);
        void Fuel(Tile item)=>message(present()?Walker.SlotFuel(Land,line,item):"Out of reach","");
        var band=SectionBand("FUEL","");
        var timer=(TextBlock)((DockPanel)band.Child).Children[0];
        timer.ToolTip="Est. driving time";
        panel.Children.Add(band);
        var fuel=InventoryCell(StackArt(Air),()=>Fuel(Air));
        fuel.HorizontalAlignment=HorizontalAlignment.Left;
        System.Windows.Automation.AutomationProperties.SetName(fuel,"Fuel slot");
        void Battery(Tile item)=>message(present()?Walker.SlotBattery(Land,line,item):"Out of reach","");
        var row=new WrapPanel();row.Children.Add(fuel);
        Button? socket=null;
        if(kit.Soul!=null){
            socket=InventoryCell(StackArt(Air),()=>Battery(Air));
            System.Windows.Automation.AutomationProperties.SetName(socket,"Battery slot");
            if(kit.Battery!=null)DragFrom(socket,new StoredStack(()=>Battery(Air)));
            DropOn(socket,value=>value is SlotItem {Carried:true} s && Valley.BatteryCapacity(s.Kind)>0?()=>Battery(s.Kind):null);
            socket.ToolTip="Battery";
            row.Children.Add(socket);
        }
        void Refresh(){
            var time=line.FuelTime;
            if(socket!=null && !Equals(socket.Tag,line.Kit.Battery)){
                socket.Tag=line.Kit.Battery;
                var art=StackArt(line.Kit.Battery?.Item??Air);
                socket.Content=art;socket.ToolTip="Battery";
                if(line.Kit.Battery is {} part){
                    int capacity=Valley.BatteryCapacity(part.Item);
                    socket.ToolTip=$"{Label(part.Item)}   {part.Charge:0} / {capacity}";
                    art.Children.Add(new Border{Width=36,Height=6,Background=Brushes.Black,
                        VerticalAlignment=VerticalAlignment.Bottom,Padding=new Thickness(1),IsHitTestVisible=false,
                        Child=new Border{HorizontalAlignment=HorizontalAlignment.Left,
                            Width=34*part.Charge/capacity,Background=Brushes.Turquoise}});
                }
            }
            timer.Text=$"~{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";
            if(Equals(fuel.Tag,line.Reserve))return;
            fuel.Tag=line.Reserve;
            fuel.Content=StackArt(line.Reserve?.Item??Air,line.Reserve?.Count??0);
            fuel.ToolTip=line.Reserve is {} stack?Label(stack.Item):"Fuel";
        }
        Refresh();
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        tick.Tick+=(_,_)=>Refresh();
        fuel.Loaded+=(_,_)=>tick.Start();fuel.Unloaded+=(_,_)=>tick.Stop();
        if(line.Reserve!=null)DragFrom(fuel,new StoredStack(()=>Fuel(Air)));
        DropOn(fuel,value=>value is SlotItem {Carried:true} s && Valley.FuelDistance(s.Kind)>0?()=>Fuel(s.Kind):null);
        panel.Children.Add(row);
        int capacity=line.Liquid?Valley.TankSize:line.Capacity;
        panel.Children.Add(SectionBand(line.Liquid?"WATER":"CARGO",$"{line.Count} / {capacity}"));
        var cargo=new WrapPanel{Background=Brushes.Transparent};
        void Move(Tile kind,bool take,bool all=false)=>message(present()?Walker.TransferCargo(Land,line,kind,take,all):"Out of reach","");
        foreach(var kind in line.Cargo){
            var cell=InventoryCell(StackArt(kind),()=>Move(kind,true));
            cell.ToolTip=Label(kind);
            DragFrom(cell,new StoredStack(()=>Move(kind,true)));cargo.Children.Add(cell);
        }
        DropOn(cargo,value=>value is SlotItem {Carried:true} s?()=>Move(s.Kind,false):null);
        FillCells(cargo,capacity);
        panel.Children.Add(new ScrollViewer{Content=cargo,MaxHeight=150,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        panel.Children.Add(SectionBand("INVENTORY"));
        var items=new WrapPanel{Background=Brushes.Transparent};
        DropOn(items,PackDrop);
        var carried=byAmount?Walker.Bag.Keys.OrderByDescending(t=>Walker.Bag[t]):Walker.Bag.Keys.OrderBy(Label);
        foreach(var kind in carried){
            var button=InventoryCell(StackArt(kind,Walker.Bag[kind]),()=>{
                if(kit.Soul!=null && Valley.BatteryCapacity(kind)>0){Battery(kind);return;}
                if(Valley.FuelDistance(kind)>0){Fuel(kind);return;}
                if(!line.Locomotive || !UpgradeItems.Accepts(UpgradeItems.Locomotive,kind)){Move(kind,false);return;}
                int index=Array.FindIndex(slots,t=>UpgradeItems.Needs(t)==UpgradeItems.Needs(kind));
                if(index<0)index=Array.IndexOf(slots,Air);
                if(index<0){Notice("No free slot");return;}
                Change(index,kind,-1);
            });
            button.ToolTip=Label(kind);
            System.Windows.Automation.AutomationProperties.SetName(button,$"{kind}, inventory");
            DragFrom(button,new SlotItem(kind,SlotOrigin.Pack));items.Children.Add(button);
        }
        FillCells(items,RowsOfEight(items.Children.Count));
        panel.Children.Add(new ScrollViewer{Content=items,MaxHeight=150,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        return items;
    }
}
