using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    void BuildingControls(StackPanel right,VillageLot lot,Action refresh){
        bool manage=Land.Manages(lot,Seat);
        var switches=new UniformGrid{Columns=2};
        switches.Children.Add(VillageButton(lot.Grow?"Growth on":"Growth off",()=>{lot.Grow=!lot.Grow;refresh();},lot.Grow));
        switches.Children.Add(VillageButton(lot.Raids?"Raids on":"Raids off",()=>{Land.SetRaids(lot,!lot.Raids);refresh();},lot.Raids));
        if(manage)right.Children.Add(switches);
        if(manage)right.Children.Add(VillageButton(lot.DoorsOpen?"Doors open":"Doors closed",()=>{lot.DoorsOpen=!lot.DoorsOpen;refresh();},lot.DoorsOpen));
        if(lot.Raids || lot.Recovery>0)right.Children.Add(Text(RaidStatus(lot),13,gold));
    }
    void BuildingStorage(StackPanel right,VillageLot lot,Action refresh){
        var store=Land.Contents(lot.Store)!;
        right.Children.Add(SectionBand("STORAGE",store.Count+" / "+Land.StorageSlots(lot.Store),Glyph("Storage")));
        var stock=new WrapPanel();
        foreach(var pair in store){
            var row=Line();row.Children.Add(ItemArt(pair.Key,22));row.Children.Add(Text(pair.Value.ToString(),13));stock.Children.Add(row);
        }
        bool spoil=Land.Manages(lot,Seat) && lot.Parcel.Spoil.Count>0;
        right.Children.Add(new ScrollViewer{Content=stock,MaxHeight=spoil?28:58,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        if(spoil)right.Children.Add(VillageButton($"Take excavated materials  ·  {lot.Parcel.Spoil.Values.Sum()}",()=>{
            if(!Land.TakeSpoil(lot,Walker))siteMessage="Check inventory space";
            refresh();
        }));
    }
    static ScrollViewer RoleMenu(int selected,Action<int> choose){
        var jobs=new StackPanel();
        for(int i=0;i<VillagePlan.Roles.Length;i++){
            int job=i;
            var option=VillageButton(VillagePlan.Roles[job],()=>choose(job),selected==job);
            option.Height=32;
            System.Windows.Automation.AutomationProperties.SetName(option,"Choose "+VillagePlan.Roles[job]+", role");
            jobs.Children.Add(option);
        }
        var options=new ScrollViewer{Content=jobs,Height=246,CanContentScroll=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        options.ScrollToVerticalOffset(Math.Max(0,selected-3));return options;
    }
    void ProfilePortrait(StackPanel centre,Tenant person,VillageLot? lot,bool manage,bool tenants,Action refresh,bool recruit=false){
        centre.Children.Add(SectionBand(person.Name.ToUpperInvariant()));
        if(choosingJob && manage && lot!=null){
            centre.Children.Add(RoleMenu(person.Job,job=>{
                if(recruit)hiring=job;
                else{
                    int spot=lot.Staff.IndexOf(person);
                    var assigned=person with{Job=job};lot.Staff[spot]=assigned;
                    if(tenants)visiting=assigned;
                }
                choosingJob=false;refresh();
            }));
        }else{
            centre.Children.Add(ResidentPortrait(person,tenants));
        }
        if(lot==null)centre.Children.Add(SectionBand("Unassigned"));
        else if(manage)centre.Children.Add(VillageButton(VillagePlan.Roles[person.Job]+"   ▾",()=>{
            choosingJob=!choosingJob;refresh();
        }));
        else centre.Children.Add(SectionBand(VillagePlan.Roles[person.Job]));
    }

    void ResidentProfile(StackPanel centre,StackPanel info,Settlement town,VillageLot? lot,Tenant person,
        bool tenants,Action refresh,Action remember){
        bool manage=town.ManagedBy(Seat);
        ProfilePortrait(centre,person,lot,manage,tenants,refresh);
        if(manage){
            var actions=new UniformGrid{Rows=1};
            if(lot!=null)actions.Children.Add(ConfirmAction("Fire","End job?",()=>{
                choosingJob=false;Land.Fire(lot,person,Seat);refresh();
            }));
            actions.Children.Add(DismissButton(town,person,refresh));
            centre.Children.Add(actions);
        }
        if(tenants && lot!=null && !choosingJob){
            var (task,item)=Land.TenantTask(lot,person);
            var row=Line();row.Children.Add(Compact("Task",13,muted));
            if(item!=Tile.Air)row.Children.Add(ItemArt(item,18));
            row.Children.Add(Compact(task,13,bright,true));centre.Children.Add(row);
        }
        if(lot!=null && dispatchList){
            DispatchPanel(lot,info,refresh);
            info.Children.Add(VillageButton("Back",()=>{dispatchList=false;refresh();}));
            return;
        }
        if(tenants && lot!=null){
            if(Land.PetStock(lot,person) is {} pets)PetRows(info,pets,quote=>{
                if(Land.BuyPet(lot,person,Walker,Seat,quote)){Changed();siteMessage=quote.Name+" joined your tames";}
                else siteMessage=Walker.FestivalCoins<quote.Price?"Not enough coins":"Pet unavailable";
                refresh();
            });
            info.Children.Add(VillageButton("View resident",()=>{
                remember();selectedVillage=town.Id;selectedVillager=person.Identity;residentQuery="";villagerOffset=0;
                chosenSite=lot.Front;villageView=VillageView.Residents;OpenPanel(PanelId.Villages);
            }));
        }else{
        info.Children.Add(SectionBand("BUILDING",town.Name));
        if(lot==null){
            info.Children.Add(Compact("Unassigned",14,muted));
            if(Land.BetweenJobs(town,person,Walker.Feet) is {} meet)
                info.Children.Add(Compact($"Meet   {meet.X}, {meet.Y}, {meet.Z}",13,gold));
        }else{
            var parcel=lot.Parcel;
            var overview=TableLine(103,0);
            At(overview,0,PlanThumbnail(parcel.Plan,parcel.Design,refresh,96,60));
            var title=VillagePlan.Names[parcel.Design];
            var details=new StackPanel();
            var name=Compact(title,14,bright,true);name.TextWrapping=TextWrapping.Wrap;
            details.Children.Add(name);
            details.Children.Add(BuildingStyle(parcel.Style,VillagePlan.Styles[parcel.Style]+" · Level "+parcel.Level));
            details.Children.Add(Compact($"{lot.Front.X}, {lot.Front.Z}",12,muted));
            var building=OptionButton(details,()=>{
                remember();selectedVillage=town.Id;chosenSite=lot.Front;villageView=VillageView.Structures;
                choosingJob=dispatchList=false;siteMessage="";OpenPanel(PanelId.Villages);
            });
            building.Padding=new Thickness(1);
            System.Windows.Automation.AutomationProperties.SetName(building,title);
            VillageHelp(building,"Open in Structures");
            At(overview,1,building);info.Children.Add(overview);
        }
        }
        var equipment=VillageButton("Equipment",()=>{
            remember();OpenResidentEquipment(town,person,tenants);
        });
        VillageHelp(equipment,manage?"Manage equipment":"View equipment");
        info.Children.Add(equipment);
        int n=person.Hearts[Seat];
        bool married=Walker.Spouse==person.Identity;
        info.Children.Add(SectionBand("RELATIONSHIP",married?"Married":person.Dates[Seat]>0?"Dating":n>=4?"Close friends":n>=2?"Friends":"Acquaintances"));
        var relationship=TableLine(person.Named?136:99,0);
        At(relationship,0,new Viewbox{StretchDirection=StretchDirection.DownOnly,
            Child=Text(new string('♥',n)+new string('♡',person.HeartLimit-n),18,gold,true)});
        if(married && person.Named)
            At(relationship,1,VillageButton("Separate",()=>Talk(lot,person,refresh,"Separate")));
        else if(married)At(relationship,1,ConfirmAction("Separate","Confirm",()=>{Walker.Separate();refresh();}));
        else if(lot!=null || person.Named){
            bool propose=n>=Tenant.ProposalHearts && Walker.Spouse==null && !journey!.Players.Any(p=>p.Spouse==person.Identity);
            int wait=person.NextVisit[Seat];
            var visit=VillageButton(propose?"Propose":wait>0?person.Named?"Talk":$"Visit in {(wait+999)/1000}s":person.Named && n>=2?"Visit":"Say hello",()=>{
                if(person.Named){Talk(lot,person,refresh,propose?"Propose":null);return;}
                if(propose?Land.Marry(lot,person,journey!.Players,Seat):Land.VisitTenant(lot,person,Seat))refresh();
            },propose);
            visit.IsEnabled=(person.Named || propose || wait==0) && (lot==null || !Valley.Sheltering(lot));
            At(relationship,1,visit);
        }
        info.Children.Add(relationship);
        if(person.Named && (married || n>=Tenant.ProposalHearts) && (lot==null || !Valley.Sheltering(lot)))
            info.Children.Add(VillageButton("Spend time",()=>Talk(lot,person,refresh)));
        var call=VillageButton(person.Call is {Evening:null}?"Send back":"Call",()=>{
            if(!manage || lot==null)return;
            siteMessage="";
            if(person.Call is {Evening:null})Land.EndCall(lot,person,Seat);
            else if(Land.CallVillagers(town,Seat,person)==0)siteMessage="Unable to reach the meeting point";
            refresh();
        });
        call.IsEnabled=manage && lot!=null;
        if(!call.IsEnabled){
            VillageHelp(call,manage?"Assign a building first":"Claim this village to call");
            ToolTipService.SetShowOnDisabled(call,true);
        }
        if(person.Call is {} summons){
            var meeting=TableLine(116,0);
            string state=summons.HomeTask??(summons.Elapsed>=summons.Travel?(summons.ToPlayer?"Arrived":"At meeting point"):"On the way");
            At(meeting,0,Compact(state,13,gold));At(meeting,1,call);
            info.Children.Add(meeting);
        }else info.Children.Add(call);
        if(lot!=null && lot.Phase==BuildPhase.Open){
            BuildingStorage(info,lot,refresh);
            info.Children.Add(VillageButton("Requests & deliveries",()=>{dispatchList=true;refresh();}));
        }
    }
}
