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
        if(connecting is {} lot && Land.Lot(lot.Front)==lot){
            if(lot.VillageId==town.Id){var done=VillageButton("Connected",()=>{});done.IsEnabled=false;return done;}
            var join=VillageButton("Connect to village",()=>{if(Land.Connect(lot,town,Seat))Changed();refresh();},true);
            join.IsEnabled=town.Manager==null || town.ManagedBy(Seat);return join;
        }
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
    // Set while a building picks its village: the claim button reads "Connect to village".
    VillageLot? connecting;
    internal void ConnectVillage(VillageLot lot){OpenVillages(lot);}
    void OpenVillages()=>OpenVillages(null);
    void OpenVillages(VillageLot? connect){
        connecting=connect;
        structureTab=StructureTab.Building;
        selectedVillage=null;selectedVillager=null;chosenSite=null;residentQuery="";
        villageView=VillageView.Directory;residentDirection=0;villageOffset=villagerOffset=0;siteMessage="";
        choosingJob=dispatchList=false;
        OpenPanel(PanelId.Villages);
    }
    void OpenManagement(Settlement town){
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
            var actions=new StackPanel();left.Children.Add(actions);
            actions.Children.Add(SectionBand("VILLAGE"));
            actions.Children.Add(ChoiceRow(ItemArt(Tile.BuilderHammer,36),"Structures",sites.Count+(sites.Count==1?" building":" buildings"),false,()=>ShowVillage(VillageView.Structures)));
            actions.Children.Add(ChoiceRow(Sprite("navigation",1,36),"Residents",population+(population==1?" villager":" villagers"),false,()=>ShowVillage(VillageView.Residents)));
            actions.Children.Add(SectionBand("POPULATION"));
            RosterStat(actions,"Employed",workers.Count.ToString(),width:108);
            RosterStat(actions,"Unassigned",town.Available.Count.ToString(),width:108);
            RosterStat(actions,"Open jobs",(2*open.Count-workers.Count).ToString(),width:108);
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
            Stat("Taxes","Not collected");
        }else if(villageView==VillageView.Structures)VillageStructures(town,sites,left,middle,centre,right);
        else VillageResidents(town,sites,left,centre,right);
        middle.Children.Add(centre);
        if(siteMessage!="")body.Children.Add(Text(siteMessage,14,gold,true));
        FitPanel(body,true);
    }
    void VillageStructures(Settlement town,List<VillageLot> sites,DockPanel left,DockPanel middle,StackPanel centre,DockPanel right){
        Docked(left,SectionBand("STRUCTURES",sites.Count.ToString()));
        var current=sites.FirstOrDefault(l=>l.Front==chosenSite)??sites.FirstOrDefault();
        if(current==null)return;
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
            VillageHelp(row,status);entries.Children.Add(row);
        }
        var parcel=current.Parcel;
        var tabs=BottomTabs(middle);
        void Refresh(){villageOffset=scroll.VerticalOffset;VillageRoster();}
        void Tab(StructureTab page,FrameworkElement icon){
            tabs.Children.Add(PanelTab(icon,page.ToString(),structureTab==page,()=>{
                structureTab=page;siteMessage="";Refresh();
            },compact:true));
        }
        Tab(StructureTab.Building,ItemArt(Tile.BuilderHammer,18));
        Tab(StructureTab.Stats,Sprite("common-actions",2,18));
        Tab(StructureTab.Tenants,Sprite("navigation",1,18));
        centre.Children.Add(SectionBand(VillagePlan.Names[parcel.Design].ToUpperInvariant(),"Level "+parcel.Level));
        int missing=Land.MissingBlocks(current);
        var goals=Land.SupplyGoals(current).ToArray();
        int required=goals.Sum(q=>q.Target),filled=goals.Sum(q=>Math.Min(q.Have,q.Target));
        bool open=current.Phase==BuildPhase.Open;
        bool tenants=structureTab==StructureTab.Tenants;
        var person=current.Staff.FirstOrDefault(p=>p.Identity==visiting?.Identity)??current.Staff.FirstOrDefault();
        if(structureTab==StructureTab.Stats){
            StructureQueue(centre,current);
            StructureCondition(centre,current,missing,filled,required);
        }else if(tenants && open && person!=null){
            centre.Children.Add(ResidentPortrait(person,true));
            centre.Children.Add(SectionBand(person.Name.ToUpperInvariant(),VillagePlan.Roles[person.Job]));
            var (task,item)=Land.TenantTask(current,person);
            var row=Line();
            row.Children.Add(Compact("Task",13,muted));
            if(item!=Tile.Air)row.Children.Add(ItemArt(item,18));
            row.Children.Add(Compact(task,13,bright,true));centre.Children.Add(row);
        }else{
            centre.Children.Add(PlanThumbnail(parcel.Plan,parcel.Design,Refresh,237,220));
            if(tenants)centre.Children.Add(Compact(open?"No tenants":current.Phase.ToString(),14,muted));
        }
        var facts=new StackPanel();right.Children.Add(facts);
        void Stat(string label,string value)=>RosterStat(facts,label,value,width:95);
        facts.Children.Add(Text(town.Name,16,gold,true));
        facts.Children.Add(WithIcon(ItemArt(VillagePlan.Beam(parcel.Style),16),
            Compact($"{VillagePlan.Styles[parcel.Style]} · {parcel.Plan.Steps.Length} blocks",13,muted)));
        if(!tenants || !open){
            facts.Children.Add(SectionBand("CONDITION",current.Phase.ToString()));
            Stat("Position",$"{current.Front.X}, {current.Front.Y}, {current.Front.Z}");
            Stat("Missing",missing+(missing==1?" block":" blocks"));
            if(!open){
                Stat("Built",$"{current.Completed} / {parcel.Plan.Steps.Length}");
                if(current.Phase==BuildPhase.Supplies)Materials(facts,parcel.Plan,parcel,current.StoneNeeded);
                return;
            }
            Stat("Doors",current.DoorsOpen?"Open":"Closed");
            Stat("Raids",Valley.Threat(current)?"Under attack":current.Recovery>0?"Recovering":current.Raids?"Enabled":"Off");
            Stat("Storage",$"{Land.Contents(current.Store)?.Count??0} / {Valley.ChestSlots}");
            Stat("Logistics",(current.Pickup,current.Receive) switch{
                (true,true)=>"Pickup + delivery",(true,false)=>"Pickup only",(false,true)=>"Delivery only",_=>"Off"});
            Stat("Requests",required==0?"None":$"{filled} / {required}");
        }
        facts.Children.Add(SectionBand("TENANTS",current.Staff.Count+" / 2"));
        foreach(var p in current.Staff)facts.Children.Add(ChoiceRow(VillagerIcon(p,44,0),p.Name,VillagePlan.Roles[p.Job],tenants && p==person,()=>{
            if(!tenants){OpenTenants(current,p);return;}
            visiting=p;residentDirection=0;Refresh();
        },compact:true));
        if(tenants){
            if(town.ManagedBy(Seat) && current.Staff.Count<2){
                var add=new UniformGrid{Rows=1};
                if(town.Available.Count>0)add.Children.Add(VillageButton("Assign",()=>OpenTenants(current,assign:true)));
                add.Children.Add(VillageButton("Recruit",()=>OpenTenants(current,recruit:true)));
                facts.Children.Add(add);
            }
            if(person!=null)facts.Children.Add(VillageButton("View resident",()=>{
                selectedVillager=person.Identity;residentQuery="";villagerOffset=0;chosenSite=current.Front;
                villageOffset=scroll.VerticalOffset;ShowVillage(VillageView.Residents);
            }));
            facts.Children.Add(VillageButton("Open sign",()=>OpenTenants(current,person)));
        }
        if(!town.ManagedBy(Seat) || structureTab==StructureTab.Stats)return;
        bool called=current.Staff.Any(p=>p.Call!=null);
        var call=VillageButton(called?"Send back":"Call",()=>{
            siteMessage="";
            if(called){foreach(var p in current.Staff)Land.EndCall(current,p,Seat);}
            else if(Land.CallTenants(current,Seat,Walker)==0)siteMessage="No tenants can reach you";
            Changed();Refresh();
        });
        call.IsEnabled=current.Staff.Count>0;
        VillageHelp(call,called?"Return these tenants to work":"Call these tenants to you");
        (tenants?facts:centre).Children.Add(call);
    }
    void StructureQueue(StackPanel centre,VillageLot lot){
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
        var queue=VillageRows(rows);queue.Height=145;
        System.Windows.Automation.AutomationProperties.SetName(queue,"Work queue");
        centre.Children.Add(queue);
    }
    void StructureCondition(StackPanel centre,VillageLot current,int missing,int filled,int required){
        var parcel=current.Parcel;
        var condition=new UniformGrid{Rows=1};
        void Gauge(string name,int have,int total,string colour,string help,FrameworkElement? image=null,string empty="—"){
            double fraction=total==0?0:(double)have/total;
            string value=total==0?empty:(int)Math.Floor(100*fraction)+"%";
            var ring=Ring(name,0,value,fraction,colour,false,image);
            ring.ToolTip=help;condition.Children.Add(ring);
        }
        Gauge("Health",current.Completed-missing,current.Completed,missing>0?"FF8774":"6CCF54",$"{missing} missing blocks");
        var (have,total)=Land.UpgradeStock(current);
        if(current.Phase==BuildPhase.Open){
            bool max=parcel.Level==3;
            Gauge("Upgrade",max?0:total==0?1:have,max?0:Math.Max(1,total),"4CB5FF",
                max?"Maximum level":$"{have} / {total} additional raw materials in storage",Sprite("stats-condition",7,16),"Max");
        }else Gauge("Built",current.Completed,parcel.Plan.Steps.Length,"4CB5FF","Construction progress",ItemArt(Tile.BuilderHammer,16));
        Gauge("Requests",filled,required,"F8BA37",required==0?"No supply requests":$"{filled} / {required} supplies ready",ItemArt(Tile.Chest,16));
        RosterStat(centre,"Intact blocks",$"{current.Completed-missing} / {current.Completed}",width:150);
        if(current.Phase==BuildPhase.Open){
            if(Land.PersonalHome(current) && Land.Manages(current,Seat)){
                var toggle=VillageButton($"Home upgrades {(parcel.HomeImprovements?"on":"off")}   {have} / {total}",()=>{
                    parcel.HomeImprovements=!parcel.HomeImprovements;Changed();VillageRoster();
                },parcel.HomeImprovements);
                toggle.Height=29;
                VillageHelp(toggle,"Use materials in this home's chest for the next level. Leave new building space clear.");
                centre.Children.Add(toggle);
            }else RosterStat(centre,"Upgrade stock",parcel.Level==3?"Max":$"{have} / {total}",width:150);
        }else RosterStat(centre,"Construction",$"{current.Completed} / {parcel.Plan.Steps.Length}",width:150);
        centre.Children.Add(Plate(condition,3));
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
