using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        readonly SlotDrag slots;
        internal void StartSlotDrag(Button source)=>slots.StartSlotDrag(source);
        internal bool DropOnSlot(FrameworkElement target)=>slots.FinishSlotDrag(slots.SlotCentre(target));
        RosterQuery? directory;
        Guid? linkTarget;
        internal RosterPage? Residents {get;private set;}
        RosterQuery? pending;
        bool equipment,jobs,assigning;
        Guid? selected;
        Guid? speaker;
        int direction;
        double offset;
        Cell? vacancy;
        string? rosterMessage;
        GearSelection gear=new();
        void ClearRoster(){
            slots.CancelSlotDrag();
            directory=null;Residents=null;pending=null;shade.IsHitTestVisible=true;
            ResetSelection();
        }
        void ResetSelection(){
            selected=null;direction=0;offset=0;gear=new();
            equipment=jobs=assigning=false;vacancy=null;rosterMessage=null;applicant=null;
        }
        // Keep the source fixed while paging through destinations.
        void OpenDirectory(Guid village=default,DeliveryQuery? routes=null,Cell? connect=null,Cell? tenants=null){
            linkTarget=null;
            ClearSite();ReleaseInput();stopPending=false;ClearRoster();
            shade.Visibility=Visibility.Visible;
            RequestRoster(new(village,Routes:routes,Connect:connect,TenantsAt:tenants));
        }
        void RequestRoster(RosterQuery query){
            if(pending!=null || ending)return;
            pending=query;shade.IsHitTestVisible=false;
            directory=new(query.Village,query.Page,query.Search,query.BuildingPage,Routes:query.Routes,Connect:query.Connect,Discover:query.Discover,TenantsAt:query.TenantsAt);
            Queue(new(PlayAction.Roster,Roster:query));
        }
        void Manage(RosterAction action,StaffEntry? person=null,int value=0,int slot=-1,Cell? target=null){
            if(directory==null)return;
            RequestRoster(directory with{Action=action,Who=person?.Id??default,Post=person?.Post?.Front,
                Job=person?.Job??-1,Value=value,Slot=slot,Target=target});
        }
        void ReceiveRoster(RosterQuery query,PlayResult result){
            if(directory==null)return;
            if(query.Action==RosterAction.Disconnect && ReferenceEquals(pending,query) && Snapshot?.Site is {} sign &&
                query.Post==sign.Plan.Front){
                ClearRoster();OpenSite(sign);return;
            }
            var page=result.Roster;
            if(page==null){Menu("The village list is unavailable.");return;}
            if(pending==null){
                if(query!=directory || slots.dragSource!=null || Keyboard.FocusedElement is TextBox)return;
                // Keep the search, drag, scroll and comparison state while waiting for other players.
                if(Residents is {} prior && speaker==Snapshot?.Speaker && SameDirectory(prior,page))return;
            }else if(!ReferenceEquals(pending,query))return;
            pending=null;shade.IsHitTestVisible=true;
            if(page.Town==null && query.Village!=default)ResetSelection();
            directory=page.Routes is {} routes?
                new(query.Village,query.Page,query.Search,query.BuildingPage,Routes:new(routes.Front,routes.Page,routes.Nearby),Connect:query.Connect):
                new(page.Town?.Id??default,page.Page,page.Town==null?"":query.Search,page.BuildingPage,
                    Connect:page.Linked==null?null:query.Connect,Discover:page.Discovered!=null,TenantsAt:query.TenantsAt);
            if(result.Status==PlayStatus.Applied && query.Action==RosterAction.Connect){OpenDirectory(query.Village);return;}
            Residents=page;rosterMessage=result.Message;
            if(page.Town?.Mine!=true){jobs=assigning=false;vacancy=null;applicant=null;}
            if(page.Preview is {} offer){
                if(applicant==null){
                    ResetSelection();
                    candidateOffset=0;
                    var post=page.Vacancies.FirstOrDefault(p=>p.Front==query.Target);
                    vacancy=post?.Front;offeredRole=post==null?0:VillagePlan.Suggested(post.Design);
                }
                applicant=offer;direction=0;jobs=false;
            }
            if(query.Action==RosterAction.Hire){
                ResetSelection();
                if(result.Status==PlayStatus.Applied)selected=query.Who;
                else rosterMessage=result.Message;
            }
            ShowDirectory();
        }
        static bool SameDirectory(RosterPage a,RosterPage b){
            if(a.Linked!=b.Linked || a.Linking!=b.Linking || !(a.Discovered??[]).SequenceEqual(b.Discovered??[]))return false;
            if(a.Routes!=null || b.Routes!=null)return a.Town==b.Town && a.Routes!=null && b.Routes!=null && a.Routes.Matches(b.Routes);
            if(a.Town!=b.Town || a.Pages!=b.Pages || a.Page!=b.Page || a.BuildingPage!=b.BuildingPage ||
                a.BuildingPages!=b.BuildingPages || !a.Villages.SequenceEqual(b.Villages) ||
                !a.Vacancies.SequenceEqual(b.Vacancies) || a.People.Length!=b.People.Length)return false;
            for(int i=0;i<a.People.Length;i++){
                var x=a.People[i];var y=b.People[i];
                if(x.Meeting && x.Position!=y.Position)return false;
                if(!(x.Pets??[]).SequenceEqual(y.Pets??[]) || (x with{Pets=y.Pets,Armour=y.Armour,Position=y.Position})!=y || !x.Armour.SequenceEqual(y.Armour))return false;
            }
            return true;
        }
        void DirectoryBack(){
            if(directory?.Discover==true)OpenDirectory(directory.Village);
            else if(directory?.Routes!=null)RequestRoster(directory with{Routes=null});
            else if(applicant!=null){ResetSelection();ShowDirectory();}
            else if(equipment || jobs || assigning){equipment=jobs=assigning=false;vacancy=null;ShowDirectory();}
            else if(directory?.Village!=Guid.Empty)OpenDirectory(connect:directory?.Connect);
            else Menu();
        }
        int Distance(Cell at){
            var eye=Snapshot!.Self;
            double x=at.X+.5-eye.X,z=at.Z+.5-eye.Z;
            return (int)Math.Round(Math.Sqrt(x*x+z*z));
        }
        static UniformGrid Pager(int page,int pages,Action<int> change){
            var row=new UniformGrid{Rows=1};
            var prev=Small("Previous",()=>change(page-1));prev.IsEnabled=page>0;
            var next=Small("Next",()=>change(page+1));next.IsEnabled=page+1<pages;
            row.Children.Add(prev);row.Children.Add(Text($"{page+1} / {pages}",13,gold));row.Children.Add(next);
            return row;
        }
        void ShowDirectory(){
            if(Residents is not {} page || directory is not {} query)return;
            speaker=Snapshot?.Speaker;
            var village=page.Town;
            if(page.Routes is {} routes && village!=null){ShowDeliveries(village,routes,query);return;}
            var person=page.People.FirstOrDefault(e=>e.Id==selected);
            if(person==null){
                if(selected!=null)ResetSelection();
                person=page.People.FirstOrDefault();selected=person?.Id;
            }
            var body=new StackPanel{Width=page.Linking!=null?848:village==null?646:equipment?698:808};
            body.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
            var head=new DockPanel();
            Docked(head,VillageButton("Back to game",Resume),Dock.Right);
            bool detail=equipment || applicant!=null;
            Docked(head,VillageButton(detail?"Residents":village==null?"Menu":"All villages",
                ()=>{if(detail)DirectoryBack();else if(village==null)Menu();else OpenDirectory(connect:query.Connect);}),Dock.Right);
            if(village!=null && !detail && page.Discovered==null){
                if(village.Mine || village.Manager==null)
                    Docked(head,VillageButton("Add structure",()=>RequestRoster(new(village.Id,Discover:true))),Dock.Right);
                Docked(head,VillageButton("Delivery routes",()=>RequestRoster(query with{Routes=new(person?.Post?.Front)})),Dock.Right);
                var manage=village.Manager==null?VillageButton("Claim village",()=>Manage(RosterAction.Claim),true):
                    village.Mine?ConfirmAction("Stop managing","Confirm stop",()=>Manage(RosterAction.Release)):
                    VillageButton("Managed by "+(village.Manager==1?"Neon":"Explorer"),()=>{});
                manage.IsEnabled=village.Mine || village.Manager==null;
                Docked(head,manage,Dock.Right);
            }
            if(equipment && village?.Mine==true && person!=null && folder!=null){
                ResidentOutfits(head,folder,person.Model(),ok=>{
                    rosterMessage=ok?"Outfit saved":"Could not save changes";ShowDirectory();
                },(set,dye)=>{
                    gear=new();
                    RequestRoster(query with{Action=RosterAction.Outfit,Who=person.Id,Post=person.Post?.Front,
                        Job=person.Job,Outfit=new(set),Value=dye});
                });
            }
            head.Children.Add(Text(page.Linking!=null?"CONNECT TO VILLAGE":village==null?"ALL VILLAGES":equipment?"EQUIPMENT":village.Name.ToUpperInvariant(),19,bright,true));
            body.Children.Add(head);
            if(village!=null && page.Discovered is {} found){
                body.Children.Add(SectionBand("ADD STRUCTURE",village.Name));
                var rows=new StackPanel();
                foreach(var option in found){
                    rows.Children.Add(ChoiceRow(ItemArt(Tile.Letterbox,32),VillagePlan.Names[option.Design],
                        $"{option.Front.X}, {option.Front.Z}",false,()=>{
                            linkTarget=village.Id;RequestRoster(new(village.Id,Connect:option.Front));
                        },compact:true));
                }
                if(found.Length==0)rows.Children.Add(Text("Enter a plot to discover it.",14,muted));
                var scroll=VillageRows(rows);scroll.Height=310;body.Children.Add(WornPanel(scroll));
                if(page.BuildingPages>1)body.Children.Add(Pager(page.BuildingPage,page.BuildingPages,n=>RequestRoster(query with{BuildingPage=n})));
                body.Children.Add(VillageButton("Back",DirectoryBack));
            }else if(page.Linking is {} building && page.Linked is {} current){
                LinkPanel(body,building,VillagePlan.For(building.Design,building.Style,building.Level,building.TierPlan,building.AccessPlan,building.FinishPlan,building.WindPlan),page.Villages,
                    current,linkTarget,Distance,id=>{linkTarget=id;ShowDirectory();},
                    id=>RequestRoster(query with{Village=id,Action=RosterAction.Connect}));
                if(page.Pages>1)body.Children.Add(Pager(page.Page,page.Pages,n=>RequestRoster(new(Page:n,Connect:query.Connect))));
            }else if(village==null){
                var grid=TableLine(318,0);grid.Height=338;body.Children.Add(grid);
                for(int col=0;col<2;col++){
                    var group=page.Villages.Where(v=>v.Mine==(col==0)).ToList();
                    var dock=new DockPanel();At(grid,col,WornPanel(dock));
                    Docked(dock,SectionBand(col==0?"YOUR VILLAGES":"OTHER VILLAGES",group.Count.ToString()));
                    var entries=new StackPanel();dock.Children.Add(VillageRows(entries));
                    foreach(var v in group){
                        var manager=v.Manager==null?"Independent":v.Mine?"Yours":v.Manager==1?"Neon":"Explorer";
                        entries.Children.Add(ChoiceRow(ItemArt(Tile.Letterbox,36),v.Name,
                            $"{Distance(v.Centre)} blocks · {v.Count} {(v.Count==1?"resident":"residents")} · {manager}",
                            false,()=>OpenDirectory(v.Id,connect:query.Connect),compact:true));
                    }
                    if(group.Count==0)entries.Children.Add(Text(col==0?"No villages claimed":"No other villages",14,muted));
                }
                if(page.Pages>1)body.Children.Add(Pager(page.Page,page.Pages,n=>RequestRoster(new(Page:n,Connect:query.Connect))));
            }else if(applicant!=null){
                RecruitmentPanel(body,page,query,applicant);
            }else if(equipment && person!=null){
                var model=person.Model();
                var kit=new ResidentKit(model,person.Hearts,!village.Mine,()=>ResidentPortrait(model,direction,d=>direction=d),
                    (slot,item)=>Manage(RosterAction.Fit,person,item,slot),id=>Manage(RosterAction.Dye,person,id));
                DrawFittings(body,null,slots,gear,kit,ShowDirectory);
            }else ListResidents(body,page,village,person,query);
            if(rosterMessage!=null)body.Children.Add(Text(rosterMessage,14,gold));
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,10),Margin=new Thickness(12)};
        }
        void ListResidents(StackPanel body,RosterPage page,VillageEntry village,StaffEntry? person,RosterQuery query){
            var columns=TableLine(249,284,0);columns.Height=394;body.Children.Add(columns);
            var left=new DockPanel();var centre=new StackPanel();var right=new StackPanel();
            At(columns,0,WornPanel(left));At(columns,1,WornPanel(centre));At(columns,2,WornPanel(VillageRows(right)));
            Docked(left,query.TenantsAt!=null?SectionBand("TENANTS",page.People.Length.ToString()):SectionBand("RESIDENTS",village.Count.ToString()));
            var (finder,search,hint)=RecipeSearch(query.Search,"Search villagers");
            search.MaxLength=64;
            void Hint()=>hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            void Search(){ResetSelection();RequestRoster(new(village.Id,Search:search.Text,TenantsAt:query.TenantsAt));}
            Hint();search.TextChanged+=(_,_)=>Hint();
            search.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Search();}};
            var bar=new DockPanel();Docked(bar,Small("Find",Search),Dock.Right);bar.Children.Add(finder);Docked(left,bar);
            if(village.Mine && village.Count!=0){
                var calls=TableLine(97,0);
                At(calls,0,VillageButton("Call all",()=>Manage(RosterAction.CallAll)));
                At(calls,1,VillageButton("Send all back",()=>Manage(RosterAction.ReturnAll)));
                Docked(left,calls,Dock.Bottom);
            }
            if(village.Mine && page.Vacancies.Length!=0)
                Docked(left,VillageButton("Recruit",()=>RequestRoster(query with{Action=RosterAction.Recruit,
                    Target=page.Vacancies[0].Front,Value=-2}),true,Glyph("Residents")),Dock.Bottom);
            if(page.Pages>1)Docked(left,Pager(page.Page,page.Pages,n=>{ResetSelection();RequestRoster(query with{Page=n});}),Dock.Bottom);
            var rows=new StackPanel();var list=VillageRows(rows,offset);left.Children.Add(list);
            list.ScrollChanged+=(_,_)=>{if(list.IsDescendantOf(shade))offset=list.VerticalOffset;};
            foreach(var entry in page.People)
                rows.Children.Add(ChoiceRow(VillagerIcon(entry.Model(),44),entry.Name,$"{Distance(entry.Position)} blocks · {entry.Role}",
                    entry.Id==selected,()=>{ResetSelection();offset=list.VerticalOffset;selected=entry.Id;ShowDirectory();},compact:true));
            right.Children.Add(SectionBand("TREASURY · 5%",village.Treasury+" coins"));
            if(person==null){rows.Children.Add(Text("No matching villagers",14,muted));return;}
            var model=person.Model();
            centre.Children.Add(SectionBand(person.Name.ToUpperInvariant()));
            if(jobs)centre.Children.Add(RoleMenu(person.Job,job=>{
                jobs=assigning=false;
                Manage(person.Post==null?RosterAction.Assign:RosterAction.Role,person,job,target:vacancy);vacancy=null;
            }));
            else centre.Children.Add(ResidentPortrait(model,direction,d=>direction=d));
            if(village.Mine){
                centre.Children.Add(VillageButton(person.Post==null?assigning?"Cancel assignment":"Assign":person.Role+"   ▾",()=>{
                    if(person.Post==null){assigning=!assigning;jobs=false;vacancy=null;}
                    else jobs=!jobs;
                    ShowDirectory();
                }));
                var buttons=new UniformGrid{Rows=1};
                if(person.Post!=null)buttons.Children.Add(ConfirmAction("Fire","End job?",()=>{jobs=false;Manage(RosterAction.Fire,person);}));
                if(model.Named){
                    var isolate=VillageButton(person.Isolated?"Rejoin":"Isolate",
                        ()=>Manage(person.Isolated?RosterAction.Rejoin:RosterAction.Isolate,person));
                    VillageHelp(isolate,IsolationHelp(person.Isolated));
                    buttons.Children.Add(isolate);
                }else{
                    var remove=ConfirmAction("Dismiss","Remove?",()=>Manage(RosterAction.Dismiss,person));
                    remove.IsEnabled=!person.Spouse;buttons.Children.Add(remove);
                }
                centre.Children.Add(buttons);
            }else centre.Children.Add(SectionBand(person.Role));
            if(assigning){
                right.Children.Add(SectionBand("ASSIGN BUILDING"));
                var places=new StackPanel();
                foreach(var option in page.Vacancies)places.Children.Add(ChoiceRow(ItemArt(VillagePlan.Beam(option.Style),30),
                    VillagePlan.Names[option.Design],$"{option.Front.X}, {option.Front.Z}",option.Front==vacancy,
                    ()=>{jobs=true;vacancy=option.Front;ShowDirectory();},compact:true));
                if(places.Children.Count==0)places.Children.Add(Text("No open jobs",14,muted));
                var scroll=VillageRows(places);scroll.Height=275;right.Children.Add(scroll);
                if(page.BuildingPages>1)right.Children.Add(Pager(page.BuildingPage,page.BuildingPages,n=>{
                    jobs=false;vacancy=null;RequestRoster(query with{BuildingPage=n});
                }));
                return;
            }
            right.Children.Add(SectionBand("BUILDING",village.Name));
            if(person.Post is {} post){
                right.Children.Add(Compact(VillagePlan.Names[post.Design],15,bright,true));
                right.Children.Add(BuildingStyle(post.Style,$"{VillagePlan.Styles[post.Style]} · Level {post.Level}"));
                right.Children.Add(Compact($"{post.Front.X}, {post.Front.Z}",13,muted));
            }else right.Children.Add(Compact("Unassigned",14,muted));
            if(person.Pets is {} pets)PetRows(right,pets,quote=>RequestRoster(query with{
                Action=RosterAction.Adopt,Who=person.Id,Post=person.Post?.Front,Pet=quote
            }));
            if(person.Meeting)right.Children.Add(Compact($"Meet   {person.Position.X}, {person.Position.Y}, {person.Position.Z}",13,gold));
            if(person.Home is {} home)right.Children.Add(Compact($"{person.HomeTask??"Home"}   {home.X}, {home.Z}",13,gold));
            if(person.Order is {} order){
                var name=OrderLabel(person.Job,order.Setting);
                if(village.Mine){
                    var cycle=VillageButton(name,()=>Manage(RosterAction.Production,person,order.Setting));
                    if(person.Job==3)VillageHelp(cycle,SmithHelp);
                    right.Children.Add(cycle);
                }
                else right.Children.Add(Compact(name,14,gold));
                if(person.Job==12){
                    right.Children.Add(Compact($"Sword {order.Sword}/{Tenant.DrillLimit}   Magic {order.Spells}/{Tenant.DrillLimit}",13,gold));
                    right.Children.Add(Compact($"Guard range   {order.Range} blocks",13,muted));
                }
            }
            right.Children.Add(VillageButton("Equipment",()=>{jobs=false;equipment=true;gear=new();ShowDirectory();}));
            right.Children.Add(SectionBand("RELATIONSHIP",person.Married?"Married":person.Dates>0?"Dating":
                person.Hearts>=4?"Close friends":person.Hearts>=2?"Friends":"Acquaintances"));
            right.Children.Add(Text(new string('♥',person.Hearts)+new string('♡',model.HeartLimit-person.Hearts),18,gold,true));
            if(model.Named)right.Children.Add(Compact(person.Isolated?"Isolated":"Social visits on",14,muted));
            if(village.Mine && person.Post!=null)right.Children.Add(VillageButton(person.Called?"Send back":"Call",
                ()=>Manage(person.Called?RosterAction.Return:RosterAction.Call,person)));
            if(model.Named && speaker==person.Id)
                right.Children.Add(VillageButton("Talk",()=>{
                    if(Snapshot?.Speaker!=person.Id){ShowDirectory();return;}
                    ClearRoster();BeginConversation(person.Id);
                }));
            else if(model.Named)right.Children.Add(Compact($"Face them and press {controls["talk"]} to talk.",13,muted));
        }
    }
}
