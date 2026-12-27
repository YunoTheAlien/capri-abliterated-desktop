using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    Guid? selectedVillage;
    Guid? selectedVillager;
    double villageOffset,villagerOffset;

    static FrameworkElement VillagerIcon(Tenant person,int size,int facing=0)=>person.Named?
        TownPicture(person.Look,size,facing):NeighbourModel.Marker(person,size,facing);
    Border ResidentPortrait(Tenant person,bool compact=false)=>
        ResidentPortrait(person,residentDirection,d=>residentDirection=d,compact);
    static Border ResidentPortrait(Tenant person,int facing,Action<int> remember,bool compact=false){
        var stage=PortraitStage();stage.Height=compact?222:246;
        double direction=facing*90;
        var model=NeighbourModel.Mesh(person);
        var view=Showcase(model,208,stage.Height,direction);
        stage.Children.Add(view);
        TurnControls(stage,delta=>{
            direction=(direction+delta%360+360)%360;
            remember((int)Math.Floor((direction+45)/90)%4);
            var eye=new System.Windows.Media.Media3D.Vector3D(Math.Sin(direction*Math.PI/180),.03,Math.Cos(direction*Math.PI/180));
            var camera=(System.Windows.Media.Media3D.OrthographicCamera)view.Camera;
            camera.Position=new System.Windows.Media.Media3D.Point3D(0,.876,0)+eye*4;camera.LookDirection=-eye;
        });
        return WornPanel(stage,2);
    }
    static Button ConfirmAction(string title,string confirmation,Action action){
        bool pending=false;
        var button=VillageButton(title,()=>{if(pending)action();});
        button.Click+=(_,_)=>{
            pending=true;button.Content=confirmation;
            System.Windows.Automation.AutomationProperties.SetName(button,confirmation);
        };
        return button;
    }
    string ManagerName(Settlement town)=>town.Manager==null?"Independent":town.ManagedBy(Seat)?"Yours":
        town.Manager==1?"Neon":"Explorer";
    Button ManageButton(Settlement town,Action refresh){
        if(town.Manager==null)return VillageButton("Claim village",()=>{Land.Claim(town,Seat);refresh();},true);
        if(town.ManagedBy(Seat))return ConfirmAction("Stop managing","Confirm stop",()=>{Land.StopManaging(town,Seat);refresh();});
        var owner=VillageButton("Managed by "+ManagerName(town),()=>{});
        owner.IsEnabled=false;return owner;
    }
    static string IsolationHelp(bool isolated)=>isolated?
        "Rejoin the main Neoni Town group. Friendships are remembered.":
        "Only visit other isolated Neoni residents and local villagers. Home and work continue.";
    Button DismissButton(Settlement town,Tenant person,Action refresh){
        if(person.Named){
            bool isolate=!person.Isolated;
            var toggle=VillageButton(isolate?"Isolate":"Rejoin",()=>{
                if(Land.SetIsolation(town,person,isolate,Seat)){Changed();refresh();}
            });
            VillageHelp(toggle,IsolationHelp(person.Isolated));
            return toggle;
        }
        var dismiss=ConfirmAction("Dismiss","Remove?",()=>{
            Land.Dismiss(town,person,journey!.Players,Seat);refresh();
        });
        if(journey!.Players.Any(p=>p.Spouse==person.Identity)){
            dismiss.IsEnabled=false;ToolTipService.SetShowOnDisabled(dismiss,true);
            VillageHelp(dismiss,"Separate before removing a spouse");
        }
        return dismiss;
    }
    sealed record Resident(Settlement Town,Tenant Person);
    enum VillageView {Directory,Management,Structures,Tenants,Residents,Equipment}
    enum StructureTab {Building,Stats,Tenants}
    StructureTab structureTab;
    VillageView villageView;
    VillageView gearParent=VillageView.Residents;
    string residentQuery="";
    Cell? chosenSite;
    // The structure stays pinned while the destination village changes.
    VillageLot? connecting;
    Settlement? linkParent;
    void StructureOverview(VillageLot lot){
        connecting=null;linkParent=null;selectedVillage=lot.VillageId;chosenSite=lot.Front;
        activeLot=lot;selectedVillager=null;residentQuery="";visiting=null;
        structureTab=StructureTab.Building;villageView=VillageView.Structures;
        villageOffset=villagerOffset=0;OpenPanel(PanelId.Villages);
    }
    internal void ConnectVillage(VillageLot lot){activeLot=lot;OpenVillages(lot);}
    void ChooseStructure(Settlement town,VillageLot? building=null){
        connecting=building;linkParent=town;selectedVillage=town.Id;
        VillageRoster();
    }
    void OpenVillages()=>OpenVillages(null);
    void OpenVillages(VillageLot? connect){
        connecting=connect;linkParent=connect==null?null:Land.VillageOf(connect);
        structureTab=StructureTab.Building;
        selectedVillage=null;selectedVillager=null;chosenSite=null;residentQuery="";
        villageView=VillageView.Directory;residentDirection=0;villageOffset=villagerOffset=0;siteMessage="";
        choosingJob=dispatchList=false;
        OpenPanel(PanelId.Villages);
    }
    void OpenManagement(Settlement town){
        connecting=null;linkParent=null;
        if(selectedVillage!=town.Id){
                structureTab=StructureTab.Building;
                selectedVillager=null;chosenSite=null;residentQuery="";villagerOffset=villageOffset=0;
        }
        selectedVillage=town.Id;villageView=VillageView.Management;siteMessage="";
        OpenPanel(PanelId.Villages);
    }
    void ShowVillage(VillageView view){
        choosingJob=dispatchList=false;
        villageView=view;siteMessage="";VillageRoster();
    }
    void VillageBack(){
        ShowVillage(villageView switch{
            VillageView.Tenants=>VillageView.Structures,
            VillageView.Equipment=>gearParent,
            VillageView.Residents or VillageView.Structures=>VillageView.Management,
            _=>VillageView.Directory
        });
    }
    void OpenTenants(VillageLot site,Tenant? person=null,bool recruit=false,bool assign=false){
        if(site.Phase!=BuildPhase.Open)return;
        chosenSite=site.Front;activeLot=site;signMenu=true;deployAt=null;visiting=person;
        hiring=VillagePlan.Suggested(site.Parcel.Design);dispatchList=choosingResident=choosingJob=false;
        residentDirection=0;residentScroll=0;choosingResident=recruit || assign;
        returning=assign?Land.VillageOf(site).Available.FirstOrDefault():null;
        ShowVillage(VillageView.Tenants);
    }
    void OpenResidentEquipment(Settlement town,Tenant person,bool tenants){
        selectedVillage=town.Id;selectedVillager=person.Identity;
        gearParent=tenants?VillageView.Tenants:VillageView.Residents;
        residentGear=new();villageView=VillageView.Equipment;choosingJob=dispatchList=false;
        OpenPanel(PanelId.Villages);
    }
    static void Docked(DockPanel panel,UIElement item,Dock dock=Dock.Top){
        DockPanel.SetDock(item,dock);panel.Children.Add(item);
    }
    static ScrollViewer VillageRows(StackPanel items,double offset=0){
        var view=new ScrollViewer{Content=items,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        view.ScrollToVerticalOffset(offset);return view;
    }
    double VillageDistance(Cell at){
        var delta=at.Centre-Walker.Feet;
        return Math.Sqrt(delta.X*delta.X+delta.Z*delta.Z);
    }
    void VillageRoster(){
        var towns=Land.Villages.OrderBy(v=>VillageDistance(v.Centre)).ToList();
        var town=towns.FirstOrDefault(v=>v.Id==selectedVillage)??towns.FirstOrDefault();
        if(town==null)villageView=VillageView.Directory;
        if(town!=null && villageView==VillageView.Tenants){
            if(activeLot is {Phase:BuildPhase.Open} lot && lot.VillageId==town.Id && Land.Lot(lot.Front)==lot){
                BuildingPanel();return;
            }
            villageView=VillageView.Structures;
        }
        if(town!=null && villageView==VillageView.Equipment){
            var home=Land.Members(town).FirstOrDefault(l=>l.Staff.Any(p=>p.Identity==selectedVillager));
            var person=(home?.Staff??town.Available).FirstOrDefault(p=>p.Identity==selectedVillager);
            if(person!=null){EquipmentScreen(new(town,person));return;}
            villageView=VillageView.Residents;
        }
        if(linkParent is {} parent && connecting==null && towns.Contains(parent)){
            var bodyList=SiteFrame("ADD STRUCTURE",584,village:parent,leaf:"Add structure");
            var found=Land.DiscoveredSites(parent,Seat).ToArray();
            bodyList.Children.Add(SectionBand("UNLINKED STRUCTURES",found.Length.ToString()));
            var list=new StackPanel();
            foreach(var building in found)list.Children.Add(ChoiceRow(ItemArt(Tile.Letterbox,32),
                VillagePlan.Names[building.Parcel.Design],$"{building.Front.X}, {building.Front.Z}",false,
                ()=>ChooseStructure(parent,building),compact:true));
            if(found.Length==0)list.Children.Add(Text("Enter a plot to discover it.",14,muted));
            var scroll=VillageRows(list);scroll.MaxHeight=330;bodyList.Children.Add(WornPanel(scroll));
            FitPanel(bodyList,true);return;
        }
        if(connecting is {} source && Land.Lot(source.Front)==source && towns.Count!=0){
            var picker=SiteFrame("CONNECT TO VILLAGE",848,village:linkParent,leaf:"Connect to village");
            var entries=towns.Where(v=>!v.Detached).Select(v=>new VillageEntry(v.Id,v.Name,v.Centre,v.Manager,v.ManagedBy(Seat),
                v.Available.Count+Land.Members(v).Sum(l=>l.Staff.Count),Land.Members(v).Count(),Land.HallLevel(v.Id))).ToArray();
            var p=source.Parcel;
            LinkPanel(picker,new(source.Front,p.Design,p.Style,p.Level),p.Plan,entries,source.VillageId,selectedVillage,
                at=>(int)Math.Round(VillageDistance(at)),id=>{selectedVillage=id;VillageRoster();},id=>{
                    if(Land.Connect(source,towns.Single(v=>v.Id==id),Seat)){Changed();StructureOverview(source);return;}
                    VillageRoster();
                });
            FitPanel(picker,true);return;
        }
        if(villageView==VillageView.Directory || town==null){
            var directory=SiteFrame("ALL VILLAGES",646,leaf:"All villages");
            var grid=TableLine(318,0);grid.Height=338;directory.Children.Add(grid);
            for(int col=0;col<2;col++){
                var group=towns.Where(v=>v.ManagedBy(Seat)==(col==0)).ToList();
                var dock=new DockPanel();At(grid,col,WornPanel(dock));
                Docked(dock,SectionBand(col==0?"YOUR VILLAGES":"OTHER VILLAGES",group.Count.ToString()));
                var entries=new StackPanel();dock.Children.Add(VillageRows(entries));
                foreach(var v in group){
                    int count=Land.Members(v).Sum(l=>l.Staff.Count)+v.Available.Count;
                    entries.Children.Add(ChoiceRow(ItemArt(Tile.Letterbox,36),v.Name,
                        $"{VillageDistance(v.Centre):0} blocks · {count} {(count==1?"resident":"residents")} · {ManagerName(v)}",false,()=>OpenManagement(v),compact:true));
                }
                if(group.Count==0)entries.Children.Add(Text(col==0?"No villages claimed":"No other villages",14,muted));
            }
            FitPanel(directory,true);return;
        }
        selectedVillage=town.Id;
        var leaf=villageView==VillageView.Management?town.Name:villageView.ToString();
        var body=SiteFrame(leaf.ToUpperInvariant(),808,village:town,leaf:leaf);
        var columns=TableLine(249,284,0);columns.Height=394;body.Children.Add(columns);
        var left=new DockPanel();var centre=new StackPanel();var right=new DockPanel();
        var middle=new DockPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(middle));At(columns,2,WornPanel(right));
        var sites=Land.Members(town).ToList();
        if(villageView==VillageView.Management){
            var workers=sites.SelectMany(s=>s.Staff).ToList();
            int population=workers.Count+town.Available.Count;
            var open=sites.Where(l=>l.Phase==BuildPhase.Open).ToList();
            var actions=new StackPanel();left.Children.Add(VillageRows(actions));
            actions.Children.Add(SectionBand("VILLAGE"));
            actions.Children.Add(ChoiceRow(ItemArt(Tile.BuilderHammer,36),"Structures",sites.Count+(sites.Count==1?" building":" buildings"),false,()=>ShowVillage(VillageView.Structures)));
            actions.Children.Add(ChoiceRow(Sprite("navigation",1,36),"Residents",population+(population==1?" villager":" villagers"),false,()=>ShowVillage(VillageView.Residents)));
            actions.Children.Add(SectionBand("POPULATION"));
            RosterStat(actions,"Employed",workers.Count.ToString(),width:108);
            RosterStat(actions,"Unassigned",town.Available.Count.ToString(),width:108);
            RosterStat(actions,"Open jobs",(open.Sum(l=>l.Parcel.Capacity)-workers.Count).ToString(),width:108);
            if(town.ManagedBy(Seat) && town.Arrival is {} guest){
                actions.Children.Add(SectionBand("NEW ARRIVAL"));
                actions.Children.Add(ChoiceRow(TownPicture(guest.Look,42,0),guest.Name,"Choose a home site",false,
                    ()=>HouseOffer(town,guest),compact:true));
            }else if(town.ManagedBy(Seat)){
                actions.Children.Add(SectionBand("NEXT ARRIVAL"));
                actions.Children.Add(Text(Land.ArrivalStatus(town),14,muted));
            }
            centre.Children.Add(SectionBand("MANAGEMENT",ManagerName(town)));
            if(sites.FirstOrDefault(l=>l.Front==town.Centre) is {} main)
                centre.Children.Add(WornPanel(LandView.HouseView(main.Parcel.Plan,237,203),2));
            centre.Children.Add(SectionBand("MEETING POINT",$"{town.Centre.X}, {town.Centre.Z}"));
            centre.Children.Add(ManageButton(town,()=>{Changed();VillageRoster();}));
            var found=Land.DiscoveredSites(town,Seat).ToArray();
            if(!town.Detached && (town.Manager==null || town.ManagedBy(Seat))){
                actions.Children.Add(SectionBand("ADD STRUCTURE",found.Length.ToString()));
                var list=new StackPanel();
                foreach(var building in found)list.Children.Add(ChoiceRow(ItemArt(Tile.Letterbox,28),
                    VillagePlan.Names[building.Parcel.Design],$"{building.Front.X}, {building.Front.Z}",false,()=>{
                        ChooseStructure(town,building);
                    },compact:true));
                if(found.Length==0){
                    var hint=Text("Enter a plot to discover it.",13,muted);
                    hint.TextWrapping=TextWrapping.Wrap;list.Children.Add(hint);
                }
                var choices=VillageRows(list);choices.Height=100;actions.Children.Add(choices);
            }
            var facts=new StackPanel();right.Children.Add(facts);
            void Stat(string label,string value)=>RosterStat(facts,label,value,width:118);
            facts.Children.Add(SectionBand("DEFENCE"));
            Stat("Guards",workers.Count(p=>p.Job==12).ToString());
            Stat("Doors closed",$"{open.Count(l=>!l.DoorsOpen)} / {open.Count}");
            Stat("Raids enabled",$"{open.Count(l=>l.Raids)} / {open.Count}");
            Stat("Under attack",open.Count(Valley.Threat).ToString());
            Stat("Recovering",open.Count(l=>l.Recovery>0).ToString());
            Stat("Raids repelled",open.Sum(l=>l.Defences).ToString());
            facts.Children.Add(SectionBand("VILLAGE WORK"));
            Stat("Construction",sites.Count(l=>l.Phase==BuildPhase.Building).ToString());
            Stat("Need supplies",sites.Count(l=>Land.SupplyGoals(l).Any(q=>q.Have<q.Target)).ToString());
            Stat("Growth sites",open.Count(l=>l.Grow).ToString());
            Stat("Treasury · 5%",town.Treasury+" coins");
        }else if(villageView==VillageView.Structures)VillageStructures(town,sites,left,middle,centre,right);
        else VillageResidents(town,sites,left,centre,right);
        if(centre.Parent==null)middle.Children.Add(centre);
        if(siteMessage!="")body.Children.Add(Text(siteMessage,14,gold,true));
        FitPanel(body,true);
    }
    void VillageStructures(Settlement town,List<VillageLot> sites,DockPanel left,DockPanel middle,StackPanel centre,DockPanel right){
        Docked(left,SectionBand("STRUCTURES",sites.Count.ToString()));
        var current=sites.FirstOrDefault(l=>l.Front==chosenSite)??sites.FirstOrDefault();
        if(current==null)return;
        if(!town.Detached && (town.Manager==null || town.ManagedBy(Seat)))
            Docked(left,VillageButton("Add structure",()=>{activeLot=current;ChooseStructure(town);}),Dock.Bottom);
        var entries=new StackPanel();var scroll=VillageRows(entries,villageOffset);left.Children.Add(scroll);
        foreach(var lot in sites){
            string name=VillagePlan.Names[lot.Parcel.Design];
            var shortage=Land.SupplyGoals(lot).FirstOrDefault(q=>q.Have<q.Target);
            bool idle=lot.Phase==BuildPhase.Open && (lot.Staff.Count==0 || lot.Staff.All(p=>p.Call!=null));
            bool blocked=lot.Phase==BuildPhase.Open && !Land.BenchClear(lot);
            string status=Valley.Sheltering(lot)?"Sheltering":blocked?"Bench blocked":shortage.Target>0?
                $"Needs {shortage.Target-shortage.Have} {Label(shortage.Types[0])}":idle?"Idle":lot.Phase.ToString();
            FrameworkElement badge=Valley.Sheltering(lot)?StatIcon(1,21):blocked?Sprite("common-actions",7,20):
                shortage.Target>0?ItemArt(shortage.Types[0],23):idle?Text("Ⅱ",17,gold,true):
                lot.Phase==BuildPhase.Open?Text("✓",17,ChangeColour(1),true):ItemArt(Tile.BuilderHammer,23);
            var row=RosterEntry(ItemArt(Tile.Letterbox,38),name,status,$"{VillageDistance(lot.Front):0} blocks",
                badge,status,lot==current,()=>{chosenSite=lot.Front;residentDirection=0;villageOffset=scroll.VerticalOffset;ShowVillage(VillageView.Structures);});
            if(lot==current && villageOffset==0)row.Loaded+=(_,_)=>row.BringIntoView();
            VillageHelp(row,status);entries.Children.Add(row);
        }
        var parcel=current.Parcel;
        var tabs=BottomTabs(middle);
        void Refresh(){villageOffset=scroll.VerticalOffset;VillageRoster();}
        void Tab(StructureTab page,FrameworkElement icon){
            tabs.Children.Add(PanelTab(icon,page.ToString(),structureTab==page,()=>{
                if(page==StructureTab.Tenants){villageOffset=scroll.VerticalOffset;OpenTenants(current);return;}
                structureTab=page;siteMessage="";Refresh();
            },compact:true));
        }
        Tab(StructureTab.Building,ItemArt(Tile.BuilderHammer,18));
        Tab(StructureTab.Stats,Sprite("common-actions",2,18));
        if(current.Phase==BuildPhase.Open)Tab(StructureTab.Tenants,Sprite("navigation",1,18));
        centre.Children.Add(SectionBand(VillagePlan.Names[parcel.Design].ToUpperInvariant(),VillagePlan.Tier(parcel.Design,parcel.Level)));
        bool open=current.Phase==BuildPhase.Open;
        int missing=0,required=0,filled=0;
        if(structureTab==StructureTab.Stats){
            missing=Land.MissingBlocks(current);
            foreach(var goal in Land.SupplyGoals(current)){
                required+=goal.Target;
                filled+=Math.Min(goal.Have,goal.Target);
            }
            // Keep the tab strip and upgrade controls separate from the queue.
            // Give the remaining height to the scrollable queue.
            Docked(middle,centre);
            var condition=new StackPanel();
            if(open)StructureUpgrade(condition,current);
            Docked(middle,condition,Dock.Bottom);
            middle.Children.Add(StructureQueue(centre,current));
        }else{
            centre.Children.Add(PlanThumbnail(parcel.Plan,parcel.Design,Refresh,237,175));
            {
                string products=Land.Production(current,t=>Label(t));
                centre.Children.Add(SectionBand("PRODUCTION","Next cycle"));
                var summary=Compact(products,13,bright);summary.ToolTip=products;summary.TextTrimming=TextTrimming.CharacterEllipsis;centre.Children.Add(summary);
                var links=new UniformGrid{Rows=1};
                if(Land.CanDisconnect(current,Seat))links.Children.Add(ConfirmAction("Disconnect","Confirm",()=>{
                    if(Land.Disconnect(current,Seat)){Changed();StructureOverview(current);}
                }));
                else if(Land.CanConnect(current,Seat))links.Children.Add(VillageButton("Connect",()=>ConnectVillage(current)));
                if(Land.CanEditBuilding(current,Seat)){
                    bool editing=current.Editing;
                    var edit=VillageButton(editing?"Save":"Edit",()=>{
                        if(Land.EditBuilding(current,Seat,!editing))Changed();
                        Refresh();
                    },editing);
                    VillageHelp(edit,editing?"Keep openings and resume repairs":"Pause repairs while you build");
                    links.Children.Add(edit);
                }
                if(!open)links.Children.Add(VillageButton("Building site",()=>{activeLot=current;OpenPanel(PanelId.Building);}));
                if(links.Children.Count>0)centre.Children.Add(links);
            }
        }
        var facts=new StackPanel();right.Children.Add(VillageRows(facts));
        void Stat(string label,string value)=>RosterStat(facts,label,value,width:95);
        if(structureTab==StructureTab.Stats){
            facts.Children.Add(SectionBand("CONDITION",current.Phase.ToString()));
            static string Progress(int have,int total)=>total==0?"None":$"{have} / {total}  ·  {100L*have/total}%";
            Stat("Intact blocks",Progress(current.Completed-missing,current.Completed));
            if(open){
                var (have,total)=Land.UpgradeStock(current);
                Stat("Upgrade",parcel.Level>=VillagePlan.MaxLevel(parcel.Design)?"Max":total==0?"Ready":Progress(have,total));
            }else Stat("Built",Progress(current.Completed,parcel.Plan.Steps.Length));
            Stat("Requests",Progress(filled,required));
            if(missing>0)Stat("Missing",missing+(missing==1?" block":" blocks"));
            if(!open){
                if(current.Phase==BuildPhase.Supplies)Materials(facts,parcel.Plan,parcel,current.StoneNeeded);
                return;
            }
            Stat("Doors",current.DoorsOpen?"Open":"Closed");
            Stat("Raids",Valley.Threat(current)?"Under attack":current.Recovery>0?"Recovering":current.Raids?"Enabled":"Off");
            Stat("Storage",$"{Land.Contents(current.Store)?.Count??0} / {Land.StorageSlots(current.Store)}");
            Stat("Logistics",(current.Pickup,current.Receive) switch{
                (true,true)=>"Pickup + delivery",(true,false)=>"Pickup only",(false,true)=>"Delivery only",_=>"Off"});
            var account=parcel.Account;
            facts.Children.Add(SectionBand("ACCOUNTS",account.Balance+" coins"));
            Stat("Sales",account.Sales.ToString());
            Stat("Tax paid",account.Tax.ToString());
            Stat("Upkeep",account.Upkeep.ToString());
            Stat("Till funding",account.OperatingCash.ToString());
            Stat("Materials",account.Purchases.ToString());
            if(parcel.Level<VillagePlan.MaxLevel(parcel.Design))Stat("Still needed",Land.UpgradeQuote(current)+" coins");
            return;
        }
        facts.Children.Add(SectionBand("VILLAGE",town.Detached?"Unlinked":town.Name));
        Stat("Position",$"{current.Front.X}, {current.Front.Y}, {current.Front.Z}");
        bool tiled=parcel.Design is 1 or 5 && parcel.TierPlan && parcel.AccessPlan;
        facts.Children.Add(WithIcon(ItemArt(tiled?Tile.OrangeTerracotta:VillagePlan.Beam(parcel.Style),16),
            Compact(tiled?"Timber & clay":VillagePlan.Styles[parcel.Style],13,muted)));
        if(!open)return;
        facts.Children.Add(SectionBand("TENANTS",current.Staff.Count+" / "+parcel.Capacity));
        foreach(var p in current.Staff)facts.Children.Add(ChoiceRow(VillagerIcon(p,44,0),p.Name,VillagePlan.Roles[p.Job],
            false,()=>OpenTenants(current,p),compact:true));
        if(!town.ManagedBy(Seat))return;
        bool called=current.Staff.Any(p=>p.Call!=null);
        var call=VillageButton(called?"Send back":"Call",()=>{
            siteMessage="";
            if(called){foreach(var p in current.Staff)Land.EndCall(current,p,Seat);}
            else if(Land.CallTenants(current,Seat,Walker)==0)siteMessage="No tenants can reach you";
            Changed();Refresh();
        });
        call.IsEnabled=current.Staff.Count>0;
        VillageHelp(call,called?"Return these tenants to work":"Call these tenants to you");
        centre.Children.Add(call);
    }
    ScrollViewer StructureQueue(StackPanel centre,VillageLot lot){
        var rows=new StackPanel();
        void Row(FrameworkElement icon,string name,string detail,Tile missing=Tile.Air){
            var line=TableLine(40,0);
            At(line,0,icon);
            var words=new StackPanel();
            words.Children.Add(Compact(name,14,bright,true));
            var note=Compact(detail,13,gold);note.TextWrapping=TextWrapping.Wrap;
            if(missing==Tile.Air)words.Children.Add(note);
            else{
                var status=new DockPanel();
                Docked(status,ItemArt(missing,16),Dock.Right);
                status.Children.Add(note);words.Children.Add(status);
            }
            At(line,1,words);rows.Children.Add(Plate(line,3));
        }
        foreach(var entry in Land.WorkQueue(lot)){
            bool output=entry.Item!=Tile.Air;
            Row(output?ItemArt(entry.Item,30):VillagerIcon(entry.Worker,34,0),
                output?$"{entry.Count} × {Label(entry.Item)}":VillagePlan.Roles[entry.Worker.Job],
                entry.Worker.Name+" · "+entry.Task,entry.Missing);
        }
        foreach(var goal in Land.SupplyGoals(lot).Where(g=>g.Have<g.Target)){
            Row(ItemArt(goal.Types[0],30),Label(goal.Types[0])+" · "+goal.Have+" / "+goal.Target,
                lot.Receive?"Supply request":"Deliveries off");
        }
        var caption=lot.Phase!=BuildPhase.Open?lot.Phase.ToString():Valley.Sheltering(lot)?"Paused":"Next cycle";
        centre.Children.Add(SectionBand("WORK QUEUE",caption));
        if(rows.Children.Count==0)rows.Children.Add(Compact(lot.Staff.Count==0?"No tenants":"No work queued",14,muted));
        var queue=VillageRows(rows);
        System.Windows.Automation.AutomationProperties.SetName(queue,"Work queue");
        return queue;
    }
    void StructureUpgrade(StackPanel centre,VillageLot current){
        var parcel=current.Parcel;
        centre.Children.Add(SectionBand("NEXT UPGRADE"));
        var status=Text(Land.UpgradeStatus(current),14,gold);
        status.TextWrapping=TextWrapping.Wrap;centre.Children.Add(status);
        if(!Land.PersonalHome(current) || !Land.Manages(current,Seat))return;
        var toggle=VillageButton($"Home upgrades {(parcel.HomeImprovements?"on":"off")}",()=>{
            parcel.HomeImprovements=!parcel.HomeImprovements;Changed();VillageRoster();
        },parcel.HomeImprovements);
        toggle.Height=29;
        VillageHelp(toggle,"Use materials in this home's chest for the next level. Leave new building space clear.");
        centre.Children.Add(toggle);
    }
    void VillageResidents(Settlement town,List<VillageLot> sites,DockPanel left,StackPanel centre,DockPanel right){
        var residents=sites.SelectMany(l=>l.Staff.Select(p=>(Lot:(VillageLot?)l,Person:p)))
            .Concat(town.Available.Select(p=>(Lot:(VillageLot?)null,Person:p))).ToList();
        Docked(left,SectionBand("RESIDENTS",residents.Count.ToString()));
        var (finder,search,hint)=RecipeSearch(residentQuery,"Search villagers");
        Docked(left,finder);
        var people=new StackPanel();var list=VillageRows(people,villagerOffset);
        void Refresh(){
            villagerOffset=list.VerticalOffset;Changed();VillageRoster();
        }
        if(town.ManagedBy(Seat) && residents.Any(r=>r.Lot!=null)){
            var calls=new UniformGrid{Rows=1};
            calls.Children.Add(VillageButton("Call all",()=>{
                siteMessage=Land.CallVillagers(town,Seat)==0?"Unable to reach the meeting point":"";Refresh();
            }));
            if(residents.Any(r=>r.Person.Call!=null))calls.Children.Add(VillageButton("Send all back",()=>{
                foreach(var (lot,person) in residents)if(lot!=null)Land.EndCall(lot,person,Seat);
                siteMessage="";Refresh();
            }));
            Docked(left,calls,Dock.Bottom);
        }
        left.Children.Add(list);
        var info=new StackPanel();right.Children.Add(info);
        void Filter(){
            hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            people.Children.Clear();centre.Children.Clear();info.Children.Clear();
            string Role(VillageLot? lot,Tenant person)=>lot==null?"Unassigned":VillagePlan.Roles[person.Job];
            var matches=residents.Where(r=>(r.Person.Name+" "+Role(r.Lot,r.Person)).Contains(residentQuery.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
            if(matches.Count==0){people.Children.Add(Text("No matching villagers",14,muted));return;}
            var selected=matches.FirstOrDefault(r=>r.Person.Identity==selectedVillager);
            if(selected.Person==null)selected=matches[0];
            var current=selected.Person;selectedVillager=current.Identity;
            foreach(var (lot,person) in matches){
                var at=lot==null?Land.BetweenJobs(town,person,Walker.Feet)??Land.HomeOf(null,person)?.Front??town.Centre:Land.WorkerAt(lot,person);
                people.Children.Add(ChoiceRow(VillagerIcon(person,44,0),person.Name,$"{VillageDistance(at):0} blocks · {Role(lot,person)}",
                    person==current,()=>{selectedVillager=person.Identity;choosingJob=dispatchList=false;residentDirection=0;siteMessage="";Filter();},compact:true));
            }
            ResidentProfile(centre,info,town,selected.Lot,current,false,Refresh,()=>villagerOffset=list.VerticalOffset);
        }
        search.TextChanged+=(_,_)=>{residentQuery=search.Text;choosingJob=dispatchList=false;list.ScrollToTop();Filter();};
        Filter();
    }
}
