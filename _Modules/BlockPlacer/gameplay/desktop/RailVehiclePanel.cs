using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    Valley.RailHit railSelection;
    bool RailShift=>Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || down.Contains(keys["run"]);
    void OpenVehicle(Valley.RailHit hit){
        storageQuery="";railSelection=hit;OpenPanel(PanelId.RailVehicle);
    }
    void RecoverVehicle(Valley.RailHit hit){
        string? error=Walker.DropRail(Land,hit);
        if(error!=null){Notice(error);return;}
        if(railFocus==hit.Line)railFocus=null;
        Changed();DrawBelt();TerrainView.ShowMills();
        if(panel==PanelId.RailVehicle && State.Page!=BlockPlacer.Gameplay.Page.Play)Navigate(ActionId.Resume);
        Notice(hit.Train?"Vehicle dropped":"Track dropped");
    }
    bool RailInteraction(MouseButton button){
        if(Land.RailTarget(Walker) is not {} hit)return false;
        bool editing=hammerRail!=null || programAt!=null || routeStart!=null || brushing || printActor!=null;
        if(editing)return button==MouseButton.Left;
        bool station=!hit.Train && Walker.Trace(Land) is {} pad && Land.StopAt(pad.Target)!=null;
        if(button==MouseButton.Left){
            if(!station)RecoverVehicle(hit);
            return true;
        }
        if(station)return false;
        if(!hit.Train && !RailShift && Walker.Held() is PackedCart or PackedTrain){
            if(Walker.PlaceVehicle(Land) is {} issue)Notice(issue);
            else{Changed();DrawBelt();TerrainView.ShowMills();Notice("Vehicle placed");}
            return true;
        }
        if(RailShift){OpenVehicle(hit);return true;}
        if(!hit.Train)return false;
        if(!Walker.BoardTrain(Land))Notice("Train in use");
        else{railFocus=hit.Line;railDock=hit.Line.From;Changed();OutdoorAim();}
        return true;
    }

    void VehiclePanel(){
        var hit=railSelection;
        var line=hit.Line;
        bool vehicle=hit.Train || line.StoredEngine;
        var body=new StackPanel{Width=828};
        if(!vehicle){
            var header=new DockPanel();var close=CloseScreen();
            DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
            header.Children.Add(Heading("TRACK","Storage"));body.Children.Add(header);
        }
        var columns=TableLine(192,0,169);columns.Height=vehicle?550:344;
        StackPanel Column(int index){
            var slot=new StackPanel();
            At(columns,index,WornPanel(new ScrollViewer{Content=slot,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}));
            return slot;
        }
        var nav=Column(0);var centre=Column(1);var actions=Column(2);
        var note=Compact("",13,gold);
        void Update(string? error,string text){
            if(error!=null){note.Text=error;return;}
            Changed();DrawBelt();TerrainView.ShowMills();VehiclePanel();
        }
        bool Present()=>Land.HasRoute(line) && (Walker.Driving==line || Land.RailTarget(Walker)==hit);
        string name=line.Heavy?"Locomotive":"Rail cart";
        string fallback=line.Body?.Plan.Name??name;
        string title=line.VehicleName??fallback;

        nav.Children.Add(SectionBand("CARRIED"));
        Appearance();
        nav.Children.Add(StorageRow(CoatIcon(settings.Coat,39),"Body",()=>OpenPanel(PanelId.Player)));
        var inventory=StorageRow(LandView.FittingIcon("Pack",1,39),"Inventory",()=>{storageComputer=null;storageChest=null;storageBelt=null;catalogue=false;Navigate(ActionId.Storage);});
        DropOn(inventory,PackDrop);nav.Children.Add(inventory);
        nav.Children.Add(SectionBand("NEARBY"));
        nav.Children.Add(StorageRow(ItemArt(!vehicle?FreightRail:line.Heavy?PackedTrain:PackedCart,37),
            vehicle?title:"Track",VehiclePanel,true));
        if(!hit.Train)actions.Children.Add(SectionBand("TRACK",$"{line.Cost} rails"));
        if(vehicle){
            var (search,hint)=StorageHeader(body,title,fallback,
                value=>Present() && (hit.Train || line.StoredEngine) && Land.NameVehicle(line,value),VehiclePanel);
            body.Children.Add(columns);body.Children.Add(note);
            var carried=TrainInventory(centre,line,Update,()=>Present() && (hit.Train || line.StoredEngine));
            void Filter(){
                storageQuery=search.Text;
                hint.Visibility=storageQuery.Length==0?Visibility.Visible:Visibility.Hidden;
                foreach(FrameworkElement item in carried.Children)
                    item.Visibility=item.ToolTip is string label && !label.Contains(storageQuery.Trim(),StringComparison.OrdinalIgnoreCase)
                        ?Visibility.Collapsed:Visibility.Visible;
            }
            search.TextChanged+=(_,_)=>Filter();Filter();
            void Transfer(bool take){
                var kind=line.CargoItem??Air;
                if(kind==Air && !take)kind=Walker.Held();
                Update(Present()?Walker.TransferCargo(Land,line,kind,take,true):"Out of reach","");
            }
            actions.Children.Add(SectionBand("TRANSFER"));
            var take=OptionButton("Take all",()=>Transfer(true));
            var dump=OptionButton("Dump all",()=>Transfer(false));
            take.IsEnabled=line.CanEditCargo && line.Count>0 && !line.Liquid;
            dump.IsEnabled=line.CanEditCargo && line.Count<line.Capacity && !line.Liquid;
            if(!line.CanEditCargo)take.ToolTip=dump.ToolTip="Park on a free line or use a station";
            actions.Children.Add(take);actions.Children.Add(dump);
            actions.Children.Add(SectionBand("SORTING"));
            var sort=new UniformGrid{Rows=1};
            sort.Children.Add(OptionButton("Name",()=>{byAmount=false;VehiclePanel();},!byAmount));
            sort.Children.Add(OptionButton("Count",()=>{byAmount=true;VehiclePanel();},byAmount));
            actions.Children.Add(sort);
            actions.Children.Add(OptionButton("Sort to nearby",()=>{Walker.MoveStacks(Land,null,false);Update(null,"");}));
            actions.Children.Add(SectionBand(name.ToUpperInvariant()));
            if(line.Heavy)actions.Children.Add(OptionButton(line.Body==null?"Build train":"Edit train",()=>{
                centre.Children.Clear();BodyPlans(centre,line,Update,line.Body!=null);
            }));
            actions.Children.Add(OptionButton(line.EngineOff?"Start engine":"Stop engine",
                ()=>Update(Present() && Land.SetEngineOff(line,!line.EngineOff)?null:"Out of reach","")));
        }else{
            body.Children.Add(columns);body.Children.Add(note);
            centre.Children.Add(SectionBand(line.Heavy?"HEAVY RAIL":"CART RAIL",$"{line.Length:0.#} m"));
            centre.Children.Add(LandView.Framed(LandView.RailSample("kit"),180,new(4,3,5)));
        }
        var drop=OptionButton("Drop",()=>RecoverVehicle(hit));
        drop.IsEnabled=!line.InCab && Present();
        actions.Children.Add(drop);
        FitPanel(body,true);
    }

    void BodyPlans(StackPanel panel,Valley.Route line,Action<string?,string> update,bool editing=false){
        panel.Children.Add(SectionBand("BLUEPRINTS"));
        var installed=line.Body;
        if(!editing && installed is {} body){
            panel.Children.Add(Compact(body.Plan.Name));
            panel.Children.Add(LandView.BodyPreview(body));
            panel.Children.Add(Compact($"Frame · {body.Length} blocks",13,muted));
            panel.Children.Add(VillageButton("Edit train",()=>{panel.Children.Clear();BodyPlans(panel,line,update,true);},true));
            return;
        }
        var plans=Walker.Prints.Select(p=>p.Size(0).X<p.Size(0).Z?p.TurnRight():p)
            .Where(p=>p.Size(0) is {X:<=TrainBody.MaxLength,Y:<=3,Z:<=3}).ToArray();
        if(installed!=null)plans=[installed.Plan,..plans.Where(p=>!p.Blocks.SequenceEqual(installed.Plan.Blocks))];
        if(plans.Length==0){
            panel.Children.Add(LandView.Framed(LandView.StandingStock(false,true),145,new(3,2,5)));
            panel.Children.Add(Compact("Save a body in Blueprinting."));
            panel.Children.Add(Compact("Up to 10 × 3 × 3 blocks",13,muted));return;
        }
        var tools=new StackPanel();
        int index=0;
        var menu=TableLine(36,0,36);
        var name=Compact("",13,bright,true);
        name.TextTrimming=TextTrimming.CharacterEllipsis;
        void Cycle(int by){index=(index+plans.Length+by)%plans.Length;Select();}
        var prev=VillageButton("‹",()=>Cycle(-1));var next=VillageButton("›",()=>Cycle(1));
        prev.IsEnabled=next.IsEnabled=plans.Length>1;
        At(menu,0,prev);At(menu,1,name);At(menu,2,next);
        panel.Children.Add(menu);
        panel.Children.Add(tools);
        void Select(){
            var plan=plans[index];name.Text=plan.Name;name.ToolTip=plan.Name;
            int min=Math.Max(plan.Size(0).X,4);
            int length=Math.Max(min,installed?.Length??0);
            var draft=new TrainBody(plan,length,installed?.Rear??0,installed?.Front??(length-1));
            void Draw(){
                tools.Children.Clear();
                tools.Children.Add(LandView.BodyPreview(draft));
                void Step(string title,int n,int lo,int hi,Action<int> change){
                    var row=TableLine(36,0,36);
                    void Add(int col,string label,int next){
                        var button=VillageButton(label,()=>{change(next);Draw();});
                        button.IsEnabled=next>=lo && next<=hi;At(row,col,button);
                    }
                    Add(0,"−",n-1);At(row,1,Compact($"{title}  {n}",13,bright,true));Add(2,"+",n+1);
                    tools.Children.Add(row);
                }
                Step("Length",draft.Length,min,TrainBody.MaxLength,n=>draft=draft with{Length=n,Front=Math.Min(n-1,draft.Front),Rear=Math.Min(n-3,draft.Rear)});
                Step("Rear axle",draft.Rear+1,1,draft.Front-1,n=>draft=draft with{Rear=n-1});
                Step("Front axle",draft.Front+1,draft.Rear+3,draft.Length,n=>draft=draft with{Front=n-1});
                var actions=TableLine(0,0);
                At(actions,0,VillageButton("Turn body",()=>{draft=draft with{Plan=draft.Plan.Mirror()};Draw();}));
                At(actions,1,VillageButton(editing?"Save train":"Build train",()=>update(Walker.BuildTrain(Land,line,draft,installed),""),true));
                tools.Children.Add(actions);
                if(!editing)tools.Children.Add(PrintMaterials(draft.Plan));
                else{
                    tools.Children.Add(VillageButton("Cancel",VehiclePanel));
                    if(!Walker.Creative)foreach(var (kind,count) in draft.ChangesFrom(installed)){
                        if(count==0)continue;
                        tools.Children.Add(Compact($"{(count>0?"Need":"Return")} {Math.Abs(count)} × {Label(kind)}",13,
                            count>Walker.Bag.GetValueOrDefault(kind)?gold:bright));
                    }
                }
            }
            Draw();
        }
        Select();
    }
}

sealed partial class LandView
{
    static Model3D Chassis(TrainBody body){
        var b=new Batch();
        int length=body.Length*32;
        b.C("#292931",0,23,0,length-2,6,72);
        b.C("#855234",0,29,0,length,3,76);
        foreach(int z in new[]{-36,36}){
            b.C("#BD8443",0,24,z,length-6,2,2);
            foreach(int x in new[]{-1,1})b.C("#D5AA64",x*(length/2-5),26,z,3,3,3);
        }
        var size=body.Plan.Size(0);
        int width=size.Z;
        foreach(var block in body.Plan.Blocks)
            b.C(Face(block.Kind,2),length*.5-(size.X-block.X-.5)*32,
                32+block.Y*25.6,(block.Z-(width-1)*.5)*25.6,32,25.6,25.6);
        var layers=b.Build();
        return new Model3DGroup{Children={layers.Terrain,layers.Clear}};
    }
    internal static Viewport3D BodyPreview(TrainBody body){
        var group=new Model3DGroup{Children={Chassis(body)}};
        foreach(int i in new[]{body.Rear,body.Front})
            group.Children.Add(new Model3DGroup{Children={Wheelset(false)},
                Transform=new TranslateTransform3D(body.Axle(i),(4+Radius(false))/32d,0)});
        var preview=Framed(group,204,new(1.6,1.5,6));
        preview.Height=86;
        return preview;
    }
}
