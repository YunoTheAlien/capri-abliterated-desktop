using System.IO;
using BlockPlacer.Rendering;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static ToolStats? FirstTool(ExplorerState player,Tile item)=>!player.Creative && ToolStats.Modular(item)?player.Fitted(item)?.Tool:null;
    ToolStats? FirstTool(Tile item)=>FirstTool(Walker,item);
    string CarriedName(Tile item)=>item==Tile.WateringCan?$"{Label(item)} · {Walker.CanWater}/{ExplorerState.CanCapacity}":FirstTool(item) is {} edge?ToolName(item,edge):
        !Walker.Creative && Walker.Fitted(item)?.Finish is {} choice?FinishName(item,choice):Label(item);
    static string FinishName(Tile item,BoundaryChoice choice){
        var mat=BoundaryParts.Materials[choice.Material];
        string metal=!mat.Wood && (item==Tile.Fence || (item==Tile.Gate?!(choice.Panel && choice.Plain):choice.Inlay))
            ?" · "+choice.Metal:"";
        string size=item==Tile.Gate?$" · {choice.Width} wide"+(!mat.Wood && choice.Panel?" · panel":""):
            item==Tile.Fence && !mat.Wood && choice.Tall?" · double":"";
        return mat.Name+" "+Label(item).ToLowerInvariant()+metal+size;
    }
    static string ToolName(Tile item,ToolStats stats)=>ToolName(item,stats.Head);
    internal static string ToolName(Tile item,Tile head)=>head switch{
        Tile.CopperBlade=>"Copper sword",Tile.SteelBlade=>"Steel sword",Tile.RunedBlade=>"Runed sword",
        Tile.FlintPoint=>"Flint spear",Tile.CopperPoint=>"Copper spear",Tile.IronPoint=>"Iron spear",
        Tile.SteelPoint=>"Steel spear",Tile.RunedPoint=>"Runed spear",
        Tile.FlintHoeHead=>"Flint hoe",Tile.CopperHoeHead=>"Copper hoe",Tile.IronHoeHead=>"Iron hoe",
        Tile.CopperShovelHead=>"Copper shovel",Tile.IronShovelHead=>"Iron shovel",
        Tile.SteelShovelHead=>"Steel shovel",Tile.RunedShovelHead=>"Runed shovel",
        Tile.CopperPickHead=>"Copper pick",Tile.SteelPickHead=>"Steel pick",Tile.RunedPickHead=>"Runed pick",
        Tile.IronAxeHead=>"Iron hatchet",Tile.SteelAxeHead=>"Steel hatchet",Tile.RunedAxeHead=>"Runed hatchet",
        _=>Label(item)
    };
    FrameworkElement CarriedArt(Tile item,int size)=>BoundaryParts.Supports(item) && HeldFinish(Walker,item) is {} choice
        ?LandView.PartPreview(item,choice,size):StockArt(item,size,FirstTool(item));
    FrameworkElement StockArt(Tile item,int size,ToolStats? tool)=>tool is {} stats
        ?LandView.ToolIcon(item,size,stats.Head,stats.Hilt):BuildArt(item,size);
    static string FittingNote(FittedPart? part){
        if(part?.Finish is {} choice)return "\n"+FinishName(part.Item,choice);
        if(part?.Drive is {} d){
            string Life(long ticks)=>ticks==0?"Empty":Math.Ceiling(TimeSpan.FromTicks(ticks).TotalHours)+"h";
            return $"\nWood {Life(d.Wood)} · Iron {Life(d.Iron)}";
        }
        if(part?.Inputs==null)return "";
        string names=string.Join(" · ",part.Inputs.GroupBy(i=>i.Item).Select(g=>
            Label(g.Key)+(g.Count()>1?" × "+g.Count():"")));
        return "\n"+names+(part.StrikeMs>0?$"\nStrike   {part.StrikeMs} ms":"")+
            (part.Tool is {} stats?$"\nDurability   {stats.Remaining} / {stats.Maximum}":"")+
            (part.Tool is {Damage:>0} weapon?$"\nDamage   {weapon.Damage}":"");
    }
    bool byAmount;
    Tile? pending;
    Cell? mapKey;
    const int compassSize=41;
    readonly RotateTransform heading=new();
    readonly WriteableBitmap riverMap=new(compassSize,compassSize,96,96,PixelFormats.Bgr32,null);
    readonly int[] villageMap=new int[compassSize*compassSize];
    long lastVillagePulse;
    void CompassVillagers(Cell p){
        lastVillagePulse=Land.VillagePulse;
        Array.Copy(colours,villageMap,colours.Length);
        if(chart.Mobs)foreach(var lot in Land.Lots){
            if(Math.Abs(p.X-lot.Front.X)>61 || Math.Abs(p.Z-lot.Front.Z)>61 || ChartAt(p)!=ChartAt(lot.Front))continue;
            if(Valley.Threat(lot)){
                var raid=Valley.RaiderAt(lot);
                int dx=raid.X-p.X+compassSize/2,dz=raid.Z-p.Z+compassSize/2;
                if(dx>=0 && dz>=0 && dx<compassSize && dz<compassSize)villageMap[dz*compassSize+dx]=0xFF3B26;
            }
            foreach(var person in lot.Staff){
                var at=Land.WorkerAt(lot,person);
                int x=at.X-p.X+compassSize/2,z=at.Z-p.Z+compassSize/2;
                if(x<0 || z<0 || x>=compassSize || z>=compassSize || Land.Warded(at,2,person.Look+1))continue;
                int i=z*compassSize+x;
                if(z>0)villageMap[i-compassSize]=0xFFDE92;
                villageMap[i]=person.CarriesSupplies?0x45F3E2:0xFFE736;
            }
        }
        if(chart.Mobs && Land.OutingFor(Walker,Seat) is {Company:not null,Stop:{} meeting}){
            int x=meeting.X-p.X+compassSize/2,z=meeting.Z-p.Z+compassSize/2;
            if(x>=0 && z>=0 && x<compassSize && z<compassSize)villageMap[z*compassSize+x]=0xFF91C4;
        }
        riverMap.WritePixels(new(0,0,compassSize,compassSize),villageMap,compassSize*4,0);
    }
    int[] colours=new int[compassSize*compassSize],priorMap=new int[compassSize*compassSize];
    readonly TextBlock coordinates=Compact("",11);
    void Visit(bool crystal){
        if(crystal==Land.CrystalZone){Navigate(ActionId.Resume);return;}
        if(Save())ReloadLand(crystal);
    }
    void ReloadLand(bool? crystal=null){
        try{
            var load=Expedition.Load(saveDirectory,crystal??Land.CrystalZone);
            InstallWorld(load);
            Navigate(ActionId.Resume);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){
            Notice("Could not read the save. Still playing the current world.");
        }
    }
    void InstallWorld(Expedition load){
        dialogue.ResetHistory();
        CancelOutdoorTasks();
        terrain.Children.Remove(field!.View);
        mapKey=null;journey=load;field=new(Land);terrain.Children.Insert(0,field.View);
        Title=WindowTitle;beacon=null;selectedAnimal=null;lastVitals=null;lastSky=-1;
    }
    void FollowMap(){
        var p=Cell.At(Walker.Feet);
        heading.Angle=Walker.Yaw*180/Math.PI;
        if(p==mapKey)return;
        if(compassBox.Child==null){
            var map=new StackPanel();
            map.Children.Add(MapPanel(riverMap,133,heading));
            coordinates.HorizontalAlignment=HorizontalAlignment.Center;
            map.Children.Add(coordinates);
            compassBox.Child=Plate(map,3);
        }
        if(mapKey is not Cell last || last.X!=p.X || last.Z!=p.Z || ChartAt(last)!=ChartAt(p)){
            // Reuse overlapping samples. Walking a block only exposes one new edge.
            (priorMap,colours)=(colours,priorMap);
            FillMap(colours,compassSize,p,mapKey);
            CompassVillagers(p);
        }
        coordinates.Text=$"N ↑    {p.X}, {p.Y}, {p.Z}";
        mapKey=p;
    }
    enum ChartLevel { Surface,Descent,Groves }
    ChartLevel ChartAt(Cell p){
        if(Land.AtGroves(p.Y))return ChartLevel.Groves;
        if(!Land.CrystalZone || p.Y>Valley.LandingPool+35)return ChartLevel.Surface;
        var shelf=Land.DescentShelf(p.X,p.Z);
        return shelf.Roof!=0 && p.Y>=shelf.Bed-8 && p.Y<=shelf.Roof+8?ChartLevel.Descent:ChartLevel.Surface;
    }
    internal static int HeightTint(int colour,int y){
        int brightness=Math.Clamp(y-12,-7,8)*2;
        int Channel(int shift)=>Math.Clamp(((colour>>shift)&255)+brightness,0,255)<<shift;
        return Channel(16)|Channel(8)|Channel(0);
    }
    void FillMap(int[] pixel,int side,Cell p,Cell? from=null){
        var layer=ChartAt(p);
        if(from is Cell centre && ChartAt(centre)!=layer)from=null;
        for(int z=0;z<side;z++)for(int x=0;x<side;x++){
            int a=x+p.X-side/2,b=z+p.Z-side/2;
            if(from is Cell origin){
                int u=x+p.X-origin.X,v=z+p.Z-origin.Z;
                if(u>=0 && u<side && v>=0 && v<side){pixel[z*side+x]=priorMap[v*side+u];continue;}
            }
            if(layer!=ChartLevel.Surface){
                var shelf=Land.DescentShelf(a,b);
                if(shelf.Roof!=0 && (layer==ChartLevel.Descent || Land.AtGroves(shelf.Bed))){
                    pixel[z*side+x]=shelf.Wet?0x278FC6:(shelf.Soil==Tile.Grass?0x52863A:0x225754)
                        +Math.Clamp(shelf.Rise,0,10)*0x040505;
                    continue;
                }
                if(layer==ChartLevel.Descent){pixel[z*side+x]=0x17152F;continue;}
                if(Land.GroveSpring(a,b) is {Mineral:true} spring){
                    pixel[z*side+x]=spring.Wet?0x61CDCA:0xB6AF9F;
                    continue;
                }
                var (floor,roof)=Land.GroveColumn(a,b);
                pixel[z*side+x]=roof==0?0x17152F:Land.Volcanic(a,b)?(floor<Valley.GroveLake?0xEE641A:0x492E39):
                    floor<Valley.GroveLake?0x2077A0:
                    roof-floor<10?0x423956:0x225754+Math.Clamp(floor-Valley.GroveLake,0,12)*0x030404;
                continue;
            }
            int y=Land.Top(a,b);
            if(Land.AtGroves(y)){pixel[z*side+x]=0x101226;continue;}
            var t=Land.Block(a,y,b);
            int colour=t switch{
                Tile.Water=>0x347EB0,Tile.Sand=>0xD6C086,Tile.Grass=>0x65953C,Tile.Leaves or Tile.Aspen=>0x315928,
                Tile.Snow=>0xE6ECF0,Tile.Lava=>0xE75F21,Tile.BurntLog=>0x413538,Tile.Limestone=>0xBBB7A9,
                Tile.Stone when Land.ConeAt(a,b)=>0x534956,Tile.Log or Tile.Planks or Tile.Birch=>0x9B6236,Tile.Brick=>0xAB6044,_=>0x847866};
            pixel[z*side+x]=HeightTint(colour,y);
        }
    }
    FrameworkElement MapImage(int side,int size,Cell focus){
        var pixel=new int[side*side];
        FillMap(pixel,side,focus);
        var bitmap=BitmapSource.Create(side,side,96,96,PixelFormats.Bgr32,null,pixel,side*4);
        var player=Cell.At(Walker.Feet);
        var delta=new Vector((player.X-focus.X)*(double)size/side,(player.Z-focus.Z)*(double)size/side);
        return MapPanel(bitmap,size,new RotateTransform(Walker.Yaw*180/Math.PI),delta);
    }
    static FrameworkElement MapPanel(BitmapSource bitmap,int size,RotateTransform rotation,Vector delta=default){
        var image=new Image{Source=bitmap};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
        var world=new Grid{Width=size,Height=size,ClipToBounds=true};
        world.Children.Add(image);
        world.Children.Add(new System.Windows.Shapes.Polygon{Points=new([new Point(7,0),new Point(14,18),new Point(7,14),new Point(0,18)]),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Stroke=Brushes.Black,StrokeThickness=1.5,Fill=gold,Width=15,Height=19,RenderTransformOrigin=new(.5,.5),
            RenderTransform=new TransformGroup{Children={rotation,new TranslateTransform(delta.X,delta.Y)}}});
        return world;
    }
    Grid OccupiedIcon(Animal pet,int size){
        var icon=new Grid{Width=size,Height=size,ClipToBounds=true,IsHitTestVisible=false};
        var crystal=ItemArt(pet.Soul,size*4/5);
        crystal.HorizontalAlignment=HorizontalAlignment.Left;
        crystal.VerticalAlignment=VerticalAlignment.Top;
        icon.Children.Add(crystal);
        int side=size*2/3;
        var animal=LandView.Portrait(pet.Kind,side,side,32,pet.Mutated,palette:pet.Coat,look:LookFor(pet));
        animal.HorizontalAlignment=HorizontalAlignment.Right;
        animal.VerticalAlignment=VerticalAlignment.Bottom;
        icon.Children.Add(animal);
        return icon;
    }
    Grid InventoryIcon(Tile item,Animal? pet=null){
        var box=new Grid{Width=40,Height=40};
        box.Children.Add(pet==null?CarriedArt(item,43):OccupiedIcon(pet,43));return box;
    }
    void HoldCrystal(Animal pet,int? slot=null){
        if(!Walker.EquipSoul(pet,Seat,slot))return;
        pending=null;Changed();OutdoorStorage();DrawBelt();
    }
    Button HomeSlot(Animal pet){
        var btn=InventoryCell(InventoryIcon(pet.Soul,pet),()=>HoldCrystal(pet),pet.Out);
        BindRecall(btn,pet,error=>{Changed();OutdoorStorage();if(error!="")Notice(error);});
        if(!pet.Out)StorageRightClick(btn,()=>HoldCrystal(pet));
        string tip=$"{pet.Name} · {pet.Form.Name} · {ModeName(pet.Mode)}\n"+(pet.Out?"Right-click to recall":"Equip · Right-click ground to place");
        btn.ToolTip=tip;
        System.Windows.Automation.AutomationProperties.SetName(btn,pet.Name+", occupied crystal");
        System.Windows.Automation.AutomationProperties.SetHelpText(btn,tip);
        DragFrom(btn,new SoulDrag(pet));return btn;
    }

    Cell? storageChest,storageComputer;
    Valley.BeltContact? storageBelt;
    bool catalogue;
    string storageQuery="";
    bool RetrieveStock(SlotItem source)=>source.From switch{
        SlotOrigin.Chest when storageChest is Cell at=>Walker.MoveStock(Land,at,source.Kind,true,Held),
        SlotOrigin.Belt when storageBelt is {} hit=>Walker.TakeBelt(Land,hit,source.Index),
        _=>false
    };
    // A click moves one, ctrl+click half the stack (a split), shift+click the stack.
    static int ClickShare(int have)=>Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?Math.Max(1,(have+1)/2):
        Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?int.MaxValue:1;
    // How many a dragged bag or chest stack holds on the cursor: what it holds there, else the whole stack.
    int StackOf(object value)=>value switch{
        SlotItem {Carried:true} item when !Walker.Creative=>Walker.Bag.GetValueOrDefault(item.Kind),
        SlotItem {From:SlotOrigin.Chest} item when storageChest is Cell at=>Land.Contents(at)?.GetValueOrDefault(item.Kind)??0,
        _=>0
    };
    int Held=>Slots.Amount>0?Slots.Amount:int.MaxValue;
    void DropStock(bool moved,int? bind=null,Tile kind=Tile.Air){
        if(!moved){Notice("No room");return;}
        if(bind is int slot)Walker.Assign(slot,kind);
        pending=null;Changed();
        if(State.Page==BlockPlacer.Gameplay.Page.Storage && panel!=PanelId.Build)OutdoorStorage();
        else DrawBelt();
    }
    Action? PackDrop(object value)=>value switch{
        StoredStack stack=>stack.Take,
        InstalledUpgrade source=>source.Remove,
        SoulDrag {Slot:>=0} soul=>()=>MenuSlot(soul.Slot,Tile.Air),
        SlotItem {From:SlotOrigin.Bar} bar=>()=>MenuSlot(bar.Index,Tile.Air),
        SlotItem {Carried:false} source=>()=>DropStock(RetrieveStock(source)),
        _=>null
    };
    void ChestDrop(FrameworkElement target,Cell at){
        DropOn(target,value=>!Walker.Creative && value is SlotItem {Carried:true} source && Land.Contents(at) is {} contents &&
            (contents.Count<Land.StorageSlots(at) || contents.ContainsKey(source.Kind))
            ?()=>DropStock(Walker.MoveStock(Land,at,source.Kind,false,Held)):null);
    }
    // Opening storage on mouse-down can put a slot under the pointer before
    // release. Only a new right click that starts on this slot may act on it.
    static void StorageRightClick(FrameworkElement slot,Action action){
        bool pressed=false;
        slot.PreviewMouseRightButtonDown+=(_,e)=>{pressed=true;e.Handled=true;};
        slot.MouseLeave+=(_,_)=>pressed=false;
        slot.Unloaded+=(_,_)=>pressed=false;
        slot.PreviewMouseRightButtonUp+=(_,e)=>{
            if(!pressed)return;
            pressed=false;e.Handled=true;action();
        };
    }

    static Button StorageRow(FrameworkElement art,string name,Action open,bool selected=false){
        var row=TableLine(44,0);
        At(row,0,art);
        var title=Compact(name,14,bright,true);
        title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=name;
        title.VerticalAlignment=VerticalAlignment.Center;
        At(row,1,title);
        var entry=OptionButton(row,open,selected);
        entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return entry;
    }
    static StackPanel SearchHint(string label){
        var hint=Line();
        hint.Children.Add(Sprite("build-directory",8,18));
        hint.Children.Add(Compact(label,13,muted));
        hint.Margin=new Thickness(9,0,0,0);hint.IsHitTestVisible=false;
        return hint;
    }
    sealed record StorageRename(Action Cancel);
    (TextBox,StackPanel) StorageHeader(StackPanel body,string current,string fallback,
        Func<string?,bool>? renameItem,Action refresh){
        var header=new DockPanel();body.Children.Add(header);
        void Right(FrameworkElement button){DockPanel.SetDock(button,Dock.Right);header.Children.Add(button);}
        Right(CloseScreen());
        if(renameItem!=null){
            var rename=new ContentControl{VerticalAlignment=VerticalAlignment.Center};
            var pencil=PictureButton(Sprite("common-actions",0,23),"Rename storage",()=>{
                var input=new TextBox{Tag="storage-name",Text=current,MaxLength=24,Width=158,Padding=new Thickness(5),
                    Background=earth,Foreground=bright,CaretBrush=gold,VerticalAlignment=VerticalAlignment.Center};
                void Confirm(){
                    string? value=input.Text.Trim();
                    if(value.Length==0 || value==fallback)value=null;
                    if(!Valley.ValidLabel(value) || !renameItem(value))return;
                    Changed();refresh();
                }
                input.PreviewKeyDown+=(_,e)=>{
                    if(e.Key==Key.Enter){e.Handled=true;Confirm();}
                    if(e.Key==Key.Escape){e.Handled=true;refresh();}
                };
                var editRow=Line();editRow.Children.Add(input);
                editRow.Children.Add(PictureButton(Sprite("common-actions",6,20),"Save storage name",Confirm));
                var cancel=PictureButton(new System.Windows.Shapes.Path{Data=Studio.undoShape,Width=19,Height=17,
                    Stretch=Stretch.Uniform,Fill=bright},"Cancel rename",refresh);
                editRow.Children.Add(cancel);
                if(panelFrame!=null)panelFrame.Tag=new StorageRename(refresh);
                rename.Content=editRow;rename.UpdateLayout();input.Focus();input.SelectAll();
            });
            rename.Content=pencil;Right(rename);
        }
        var search=new TextBox{Text=storageQuery,Width=155,Foreground=bright,Background=earth,CaretBrush=gold,
            Margin=new Thickness(4),VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(6),ToolTip="Search items"};
        var boxSearch=new Grid();
        System.Windows.Automation.AutomationProperties.SetName(search,"Search items");
        var hint=SearchHint("Search items");
        boxSearch.Children.Add(search);boxSearch.Children.Add(hint);Right(boxSearch);
        header.Children.Add(Heading("STORAGE","Storage"));
        return (search,hint);
    }
    void OutdoorStorage(){
        if(panel==PanelId.Build){Blueprints();return;}
        if(storageComputer is Cell pc && !Land.NearComputer(Walker.Eye(),pc))storageComputer=null;
        if(storageChest is Cell found && !Land.Nearby(Walker.Eye()).Contains(found))storageChest=null;
        bool all=Walker.Creative && catalogue;
        var body=new StackPanel{Width=828};
        string DefaultTitle(Cell at)=>Valley.Cabinet(Land.Block(at))?ColonyBlocks.Label(Land.Block(at)):"Wooden chest";
        string ChestTitle(Cell at)=>Land.ChestName(at)??DefaultTitle(at);
        string packTitle=Walker.InventoryName??"Inventory";
        bool Rename(string? value){
            if(storageChest is Cell at)return Land.Nearby(Walker.Eye()).Contains(at) && Land.NameChest(at,value);
            Walker.InventoryName=value;
            return true;
        }
        var (search,hint)=StorageHeader(body,storageChest is Cell pos?ChestTitle(pos):packTitle,
            storageChest is Cell store?DefaultTitle(store):"Inventory",
            !all && storageBelt==null && storageComputer==null?Rename:null,OutdoorStorage);
        var columns=TableLine(192,0,169);columns.Height=494;body.Children.Add(columns);
        var rail=new DockPanel();var pack=new DockPanel();var detail=new StackPanel();
        At(columns,0,WornPanel(rail));At(columns,1,WornPanel(ListOf(pack)));At(columns,2,WornPanel(ListOf(detail)));
        void Top(DockPanel col,FrameworkElement child){DockPanel.SetDock(child,Dock.Top);col.Children.Add(child);}
        void SelectChest(Cell? at,bool creative=false){catalogue=creative;storageComputer=null;storageChest=at;storageBelt=null;pending=null;OutdoorStorage();}
        Top(rail,SectionBand("CARRIED"));
        Appearance();
        Top(rail,StorageRow(CoatIcon(settings.Coat,39),"Body",()=>OpenPanel(PanelId.Player),false));
        var carried=StorageRow(LandView.FittingIcon("Pack",1,39),packTitle,()=>SelectChest(null),storageChest==null && storageComputer==null && storageBelt==null && !all);
        DropOn(carried,PackDrop);Top(rail,carried);
        Top(rail,SectionBand("NEARBY"));
        if(Walker.Creative){
            var open=OptionButton("All blocks",()=>SelectChest(null,true),all);
            DockPanel.SetDock(open,Dock.Bottom);rail.Children.Add(open);
        }
        var nearby=new StackPanel();
        foreach(var at in Land.NearbyComputers(Walker.Eye())){
            var entry=StorageRow(ItemArt(Tile.ComputerCase,37),"Computer",()=>{
                catalogue=false;storageChest=null;storageBelt=null;storageComputer=at;pending=null;OutdoorStorage();
            },storageComputer==at);
            nearby.Children.Add(entry);
        }
        if(Land.AimBelt(Walker) is {} target && (target.Port!=null || !Land.Line(target.Belt).Closed)){
            var belt=Land.Line(target.Belt);
            var beltRow=StorageRow(ItemArt(Tile.DriveBelt,37),belt.Closed?"Closed belt":"Open belt",
                ()=>{catalogue=false;storageChest=null;storageComputer=null;storageBelt=target;pending=null;OutdoorStorage();},storageBelt==target);
            if(!Walker.Creative && (!belt.Closed || target.Port==belt.Intake) && belt.At(belt.Input)==null)
                DropOn(beltRow,value=>value is SlotItem {Carried:true} source?()=>DropStock(Walker.LoadBelt(Land,target,source.Kind)):null);
            nearby.Children.Add(beltRow);
        }
        foreach(var at in Land.Nearby(Walker.Eye())){
            var entry=StorageRow(ItemArt(Land.Block(at),37),ChestTitle(at),
                ()=>SelectChest(at),storageChest==at);
            ChestDrop(entry,at);
            entry.ToolTip=$"{at.X}, {at.Y}, {at.Z}";entry.IsEnabled=!Walker.Creative;nearby.Children.Add(entry);
        }

        ScrollViewer ListOf(UIElement rows)=>new(){Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        rail.Children.Add(ListOf(nearby));
        void MoveAll(Cell? target,bool take){
            int n=Walker.MoveStacks(Land,target,take);
            if(n>0){pending=null;Changed();OutdoorStorage();}
            Notice(n==0?"No matching stacks or no room":$"Moved {n} stacks");
        }
        var sources=new List<WrapPanel>();
        if(!all && storageBelt==null){
            var upgrades=new StackPanel();
            if(storageComputer is Cell computer)ComputerUpgrades(upgrades,computer);
            else StorageUpgrades(upgrades,storageChest);
            Top(pack,upgrades);
        }
        if(storageBelt is {} connection)BeltStorage(connection,pack,detail);
        if(storageChest is Cell atChest && Land.Contents(atChest) is { } chest){
            var title=SectionBand(ChestTitle(atChest).ToUpperInvariant(),$"{chest.Count} / {Land.StorageSlots(atChest)}");
            ChestDrop(title,atChest);Top(pack,title);
            var upper=new WrapPanel();sources.Add(upper);
            foreach(var kind in byAmount?chest.Keys.OrderByDescending(t=>chest[t]):chest.Keys.OrderBy(Label)){
                var stored=ExplorerState.StoredPart(Land,atChest,kind);
                var fitting=stored?.Tool;
                string titleText=fitting is {} stats?ToolName(kind,stats):Label(kind);
                var cell=new Grid{Width=40,Height=40};
                cell.Children.Add(stored?.Finish is {} choice?LandView.PartPreview(kind,choice,40):StockArt(kind,40,fitting));
                var amount=Compact(chest[kind].ToString(),13,bright,true);
                amount.VerticalAlignment=VerticalAlignment.Bottom;amount.HorizontalAlignment=HorizontalAlignment.Right;
                amount.Background=earth;cell.Children.Add(amount);
                var take=InventoryCell(cell,()=>MoveOne(kind,true,ClickShare(chest.GetValueOrDefault(kind))));
                take.Tag=titleText;take.ToolTip=titleText+"  /  Take"+FittingNote(stored);take.Padding=new Thickness(1);
                StorageRightClick(take,()=>MoveOne(kind,true,int.MaxValue));
                DragFrom(take,new SlotItem(kind,SlotOrigin.Chest));
                System.Windows.Automation.AutomationProperties.SetName(take,titleText+", take");upper.Children.Add(take);
            }
            FillCells(upper,Land.StorageSlots(atChest));
            upper.Background=Brushes.Transparent;
            ChestDrop(upper,atChest);Top(pack,upper);
        }
        void MoveOne(Tile kind,bool take,int count){
            if(storageBelt is {} port){
                if(!Walker.LoadBelt(Land,port,kind))Notice("Input unavailable");
                else{pending=null;Changed();OutdoorStorage();}
            }else if(storageChest is Cell at && Walker.MoveStock(Land,at,kind,take,count)){
                pending=null;Changed();OutdoorStorage();
            }else Notice("No room");
        }
        var packHeading=SectionBand(all?"ALL BLOCKS":packTitle.ToUpperInvariant());
        DropOn(packHeading,PackDrop);Top(pack,packHeading);
        var shown=all?Enum.GetValues<Tile>().Where(Valley.CreativeItem).Where(t=>t!=Tile.CustomBlock || SavedDesign!=null):Walker.Bag.Keys.AsEnumerable();
        var available=(byAmount?shown.OrderByDescending(t=>Walker.Bag.GetValueOrDefault(t)):shown.OrderBy(Label)).ToArray();
        var items=new WrapPanel();
        Button CellButton(Tile t){
            var box=InventoryIcon(t);
            if(t!=Tile.Air && !Walker.Creative){
                var n=Compact(Walker.Bag[t].ToString(),13,bright,true);n.VerticalAlignment=VerticalAlignment.Bottom;
                n.Background=Ink("BF150E0A");n.HorizontalAlignment=HorizontalAlignment.Right;box.Children.Add(n);
            }
            var button=InventoryCell(box,()=>{
                if(storageChest!=null || storageBelt!=null)MoveOne(t,false,ClickShare(Walker.Bag.GetValueOrDefault(t)));
                else if(pending==t){Walker.Equip(t);pending=null;Changed();OutdoorStorage();}
                else{pending=t;OutdoorStorage();}
            },pending==t);
            string tip=CarriedName(t);
            if(!Walker.Creative && !BoundaryParts.Supports(t))tip+=FittingNote(Walker.Fitted(t));
            if(ExplorerState.Nourishment(t)>0)tip+="\nHunger +"+ExplorerState.Nourishment(t);
            if(t==Tile.StarSapling)tip+="\nPlant on glow soil, grass or dirt";
            else if(Forest.Seedling(t) || t is Tile.Seeds or Tile.BerryBush)tip+="\nPlant on grass or dirt";
            if(t==Tile.Cactus)tip+="\nPlant on sand";
            if(ExplorerState.HarvestParts.TryGetValue(t,out var parts) && parts.Length!=0){
                tip+="\nWhen broken   ·   "+string.Join(", ",parts.Select(p=>Label(p.Item)+(p.Chance<1?" "+p.Chance.ToString("0%"):"")));
                if(t==Tile.Stone)tip+="\nWhole stone needs a quarry";
            }
            button.Tag=CarriedName(t);
            if(storageBelt is {} contact){
                var line=Land.Line(contact.Belt);
                if(!Walker.Creative && (!line.Closed || contact.Port==line.Intake) && line.At(line.Input)==null)tip+="  /  Load one";
            }else if(storageChest!=null){
                tip+="  /  Store";
                StorageRightClick(button,()=>MoveOne(t,false,int.MaxValue));
            }
            button.ToolTip=tip;button.Padding=new Thickness(1);
            System.Windows.Automation.AutomationProperties.SetName(button,CarriedName(t)+", storage");
            OfferBinding(button,t);
            return button;
        }
        if(!all)foreach(var animal in Land.Animals.Tames(Seat).Where(a=>a.Stand==null).OrderBy(a=>a.Name)){
            var home=HomeSlot(animal);home.Tag=animal.Name;items.Children.Add(home);
        }
        foreach(var t in available)items.Children.Add(CellButton(t));
        if(!all)FillCells(items,RowsOfEight(items.Children.Count));
        var inventory=items;inventory.Background=Brushes.Transparent;
        DropOn(inventory,PackDrop);sources.Add(items);pack.Children.Add(inventory);
        void Filter(){
            storageQuery=search.Text;hint.Visibility=storageQuery.Length==0?Visibility.Visible:Visibility.Collapsed;
            foreach(var view in sources)foreach(FrameworkElement item in view.Children)
                item.Visibility=item.Tag is string name && !name.Contains(storageQuery.Trim(),StringComparison.OrdinalIgnoreCase)
                    ?Visibility.Collapsed:Visibility.Visible;
        }
        search.TextChanged+=(_,_)=>Filter();Filter();
        if(storageChest!=null){
            detail.Children.Add(SectionBand("TRANSFER"));
            detail.Children.Add(OptionButton("Take all",()=>MoveAll(storageChest,true)));
            detail.Children.Add(OptionButton("Dump all",()=>MoveAll(storageChest,false)));
        }
        detail.Children.Add(SectionBand("SORTING"));
        var order=new UniformGrid{Rows=1};
        void Sort(bool count){byAmount=count;OutdoorStorage();}
        order.Children.Add(OptionButton("Name",()=>Sort(false),!byAmount));
        order.Children.Add(OptionButton("Count",()=>Sort(true),byAmount));
        detail.Children.Add(order);
        if(!Walker.Creative){
            var sort=OptionButton("Sort to nearby",()=>MoveAll(null,false));
            sort.ToolTip="Store matching items in nearby chests";sort.IsEnabled=Land.Nearby(Walker.Eye()).Any();detail.Children.Add(sort);
        }
        if(storageComputer==null && pending is Tile item){
            detail.Children.Add(SectionBand("SELECTED"));
            bool boundary=Walker.Creative && BoundaryParts.Supports(item);
            var label=Text(CarriedName(item),14,gold,true);label.TextWrapping=TextWrapping.Wrap;detail.Children.Add(label);
            if(boundary)BoundaryOptions(detail,item);
            var fitted=Walker.Creative && item!=Tile.Letterbox?null:Walker.Fitted(item);
            if(fitted?.Finish!=null){
                var choices=Walker.Finishes(item).DistinctBy(c=>FinishName(item,c)).ToArray();
                if(choices.Length>1){
                    var picker=new ComboBox{Style=(Style)Resources["BoundaryPicker"],ToolTip="Choose a carried finish",
                        ItemsSource=choices.Select(c=>FinishName(item,c)).ToArray(),SelectedIndex=0,MaxDropDownHeight=240};
                    picker.SelectionChanged+=(_,_)=>{
                        if(picker.SelectedIndex<=0)return;
                        Walker.SelectFinish(item,choices[picker.SelectedIndex]);Changed();OutdoorStorage();
                    };
                    detail.Children.Add(picker);
                }
            }
            if(fitted?.Tool is {} stats){
                if(stats.Damage>0)detail.Children.Add(Compact($"Damage   {stats.Damage}",13,bright));
                detail.Children.Add(Compact($"Strike   {stats.StrikeMs} ms",13,bright));
                detail.Children.Add(Compact($"Durability   {stats.Remaining} / {stats.Maximum}",13,bright));
            }
            if(item==Tile.MatterSpewer && !Walker.Creative)
                detail.Children.Add(Compact($"Charges   {Walker.Bag.GetValueOrDefault(Tile.MatterCharge)}",13,bright));
            if(fitted?.Building is Parcel parcel){
                detail.Children.Add(Text(VillagePlan.Names[parcel.Design],13,bright,true));
                detail.Children.Add(OptionButton("Deploy",()=>{
                    Walker.Equip(item);pending=null;Changed();Navigate(ActionId.Resume);
                },true));
            }
            if(fitted?.Inputs is {} inputs){
                var strip=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
                foreach(var pair in inputs.GroupBy(input=>input.Item)){
                    var icon=new Grid{Width=31,Height=30,ToolTip=Label(pair.Key)+FittingNote(pair.First())};
                    icon.Children.Add(ItemArt(pair.Key,25));
                    if(pair.Count()>1){
                        var count=Compact(pair.Count().ToString(),12,bright,true);
                        count.HorizontalAlignment=HorizontalAlignment.Right;
                        count.VerticalAlignment=VerticalAlignment.Bottom;count.Background=earth;
                        icon.Children.Add(count);
                    }
                    strip.Children.Add(icon);
                }
                detail.Children.Add(strip);
            }
            if(!Walker.Creative && (item is Tile.Spot or Tile.BuilderHammer || fitted?.Removable==true))
                detail.Children.Add(OptionButton("Dismantle",()=>{
                    if(Walker.Dismantle(item)){pending=null;Changed();OutdoorStorage();}else Notice("No room");
                }));
        }
        DrawBelt();FitPanel(body);
    }
}
