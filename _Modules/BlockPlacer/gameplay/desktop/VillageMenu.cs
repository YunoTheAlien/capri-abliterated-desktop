using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    int structureDesign,structureStyle,structureLevel=1,hiring;
    bool placeStructure,dispatchList,signMenu;
    Cell? deployAt;
    VillageLot? activeLot;
    WardZone? editingWard;
    string siteMessage="";
    VillagePlan HousePlan=>VillagePlan.For(structureDesign,structureStyle,structureLevel);
    static StackPanel WithIcon(FrameworkElement icon,TextBlock text){
        var row=Line();
        row.Children.Add(icon);row.Children.Add(text);
        return row;
    }
    static StackPanel BuildingStyle(int style,string text)=>WithIcon(ItemArt(VillagePlan.Beam(style),16),Compact(text,12,gold));
    static Button VillageButton(string name,Action use,bool selected=false,FrameworkElement? icon=null){
        icon??=name switch{
            "Equipment" or "All villages"=>Glyph(name),
            "View resident" or "Recruit"=>Glyph("Residents"),
            "Call" or "Call all"=>Sprite("tame-actions",0,18),
            "Send back" or "Send all back"=>Glyph("Home"),
            "Place with hammer" or "Pack / remodel"=>ItemArt(Tile.BuilderHammer,18),
            "Open sign"=>ItemArt(Tile.VillageSign,18),
            "Village" or "Requests & deliveries" or "Hide letterbox" or "Show letterbox" or
                "Pick up" or "Deploy"=>ItemArt(Tile.Letterbox,18),
            _=>null
        };
        var b=OptionButton(icon==null?name:WithIcon(icon,new TextBlock{
            Text=name,Margin=new Thickness(4,0,0,0),VerticalAlignment=VerticalAlignment.Center}),use,selected);
        System.Windows.Automation.AutomationProperties.SetName(b,name);
        var help=name switch{
            "Call"=>"Meet at the village centre",
            "Send back"=>"Return to work",
            "Call all"=>"Gather workers at the village centre",
            "Send all back"=>"Return everyone to work",
            "Fire"=>"End job and keep in village",
            "Dismiss"=>"Remove from village",
            "Hire"=>"Join village and start job",
            "Assign"=>"Start the selected job",
            "Recruit"=>"Choose a villager or new recruit",
            "Claim village"=>"Manage this village",
            "Stop managing"=>"Leave jobs and supplies intact",
            "All villages"=>"View villages and residents",
            _=>null
        };
        if(help!=null)VillageHelp(b,help);
        return b;
    }
    static void VillageHelp(Button button,string help){
        button.ToolTip=help;
        System.Windows.Automation.AutomationProperties.SetHelpText(button,help);
    }
    StackPanel SiteFrame(string heading,int width,VillageLot? lot=null,Settlement? village=null,string? leaf=null){
        var body=new StackPanel{Width=width};
        var head=new DockPanel();var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        if(lot!=null){village=Land.VillageOf(lot);leaf=lot.Phase==BuildPhase.Open?"Tenants":"Structures";}
        head.Children.Add(Heading(heading,leaf??heading,village:village));body.Children.Add(head);
        return body;
    }
    int StructureFirst=>structureDesign>=VillagePlan.District?VillagePlan.District:structureDesign>=VillagePlan.Colony?VillagePlan.Colony:0;
    void StructureChoices(WrapPanel items,DockPanel details){
        int end=StructureFirst switch{0=>VillagePlan.Colony,VillagePlan.Colony=>VillagePlan.District,_=>VillagePlan.Names.Length};
        for(int i=StructureFirst;i<end;i++){
            int id=i;
            var card=new StackPanel();
            string title=VillagePlan.Names[i];
            card.Children.Add(LandView.PlanCard(VillagePlan.For(id,structureStyle,structureLevel)));
            var text=Compact(title,12,bright,true);text.TextAlignment=TextAlignment.Center;
            text.Margin=new Thickness(0);card.Children.Add(text);
            var button=OptionButton(card,()=>{structureDesign=id;Blueprints();},id==structureDesign);
            string role=VillagePlan.Roles[VillagePlan.Suggested(id)];
            button.Width=111;button.Height=86;button.Padding=new Thickness(1);button.Tag=title+" "+role;
            VillageHelp(button,title+" · Suggested job · "+role);
            System.Windows.Automation.AutomationProperties.SetName(button,title);items.Children.Add(button);
        }
        StructureDetails(details);
    }
    void StructureDetails(DockPanel details){
        details.Children.Clear();
        var side=new StackPanel();details.Children.Add(side);
        side.Children.Add(SectionBand(VillagePlan.Names[structureDesign].ToUpperInvariant()));
        side.Children.Add(PlanThumbnail(HousePlan,structureDesign,Blueprints));
        StyleButtons(side,Blueprints);
        Materials(side,HousePlan,null);
        side.Children.Add(VillageButton("Take placement block",()=>{
            if(Walker.TakePlan(structureDesign,structureStyle,structureLevel)){Changed();Navigate(ActionId.Resume);}
        },false,ItemArt(Tile.Letterbox,18)));
        side.Children.Add(VillageButton("Place with hammer",()=>{
            placeStructure=true;Walker.Equip(Tile.BuilderHammer);Navigate(ActionId.Resume);
        },true));
    }
    void StyleButtons(StackPanel panel,Action refresh){
        var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        row.Children.Add(VillageButton(VillagePlan.Styles[structureStyle]+"   ▾",()=>{
            structureStyle=(structureStyle+1)%VillagePlan.Styles.Length;refresh();
        },icon:ItemArt(VillagePlan.Beam(structureStyle),18)));
        row.Children.Add(VillageButton("Level "+structureLevel+"   ▾",()=>{structureLevel=structureLevel%3+1;refresh();}));
        panel.Children.Add(row);
    }
    static void Materials(StackPanel panel,VillagePlan plan,Parcel? paid,int? stone=null){
        panel.Children.Add(Text($"{plan.Radius*2+1} × {plan.Depth+1}   ·   {plan.Height} high",13,gold,true));
        var row=Line();
        void Cost(Tile t,int n){
            row.Children.Add(ItemArt(t,24));row.Children.Add(Text(n.ToString(),14,bright,true));
        }
        Cost(Tile.Log,Math.Max(0,plan.Timber-(paid?.PaidWood??0)));
        Cost(Tile.Pebble,Math.Max(0,(stone??plan.StoneCost)-(paid?.PaidStone??0)));
        panel.Children.Add(row);
    }
    string? VillageHint(Contact hit){
        if(hit.Kind==Tile.Ward)return "Ward · RMB move zone";
        if(hit.Kind is Tile.Letterbox or Tile.VillageSign && Land.Lot(hit.Target) is {} l)
            return VillagePlan.Names[l.Parcel.Design]+" · "+(l.Phase==BuildPhase.Open?l.Use==""?"Vacant":l.Use:l.Phase)+(Land.Manages(l,Seat)?" · RMB manage":" · RMB visit");
        if(Walker.Held()==Tile.Letterbox)return "RMB ground · Deploy";
        if(Walker.Held()==Tile.BuilderHammer && placeStructure)return VillagePlan.Names[structureDesign]+" · RMB front edge · Extends north";
        return null;
    }
    internal bool VillagePress(Contact hit){
        var held=Walker.Held();
        if(held==Tile.BuilderHammer && down.Contains(keys["run"]))return false;
        siteMessage="";dispatchList=false;deployAt=null;visiting=null;choosingResident=choosingJob=false;
        residentDirection=0;residentScroll=0;
        if(hit.Kind==Tile.Ward && Land.WardAt(hit.Target) is {} ward){
            editingWard=ward;OpenPanel(PanelId.WardZone);return true;
        }
        if(hit.Kind is Tile.Letterbox or Tile.VillageSign && Land.Lot(hit.Target) is {} lot){
            signMenu=hit.Kind==Tile.VillageSign;activeLot=lot;hiring=VillagePlan.Suggested(lot.Parcel.Design);
            chosenSite=lot.Front;
            OpenPanel(PanelId.Building);return true;
        }
        if(Land.ConstructionAt(hit.Target)){Notice("Building work in progress");return true;}
        bool packed=held==Tile.Letterbox;
        if(!packed && !(held==Tile.BuilderHammer && placeStructure))return false;
        if(hit.Before.Y!=hit.Target.Y+1){Notice("Point at level ground");return true;}
        if(packed){
            if(Walker.Fitted(held)?.Building is not Parcel parcel){Notice("Select a packed letterbox");return true;}
            structureDesign=parcel.Design;structureStyle=parcel.Style;structureLevel=parcel.Level;
            deployAt=hit.Before;activeLot=null;OpenPanel(PanelId.Building);
        }else PlaceLot(hit.Before,false);
        return true;
    }
    void PlaceLot(Cell front,bool packed){
        var issue=Walker.Deploy(Land,front,journey!.Players,structureDesign,structureStyle,structureLevel,packed);
        if(issue!=null){
            if(packed){siteMessage=issue;BuildingPanel();}else Notice(issue);
            return;
        }
        placeStructure=false;Changed();
        if(packed)Navigate(ActionId.Resume);
        Notice("Right-click the letterbox");
    }
    void BuildingPanel(){
        if(activeLot is {Phase:BuildPhase.Open} opened){TownPanel(opened);return;}
        var body=SiteFrame(deployAt.HasValue?"DEPLOY":"BUILDING",668,activeLot);
        var columns=TableLine(256,0);var left=new StackPanel();var right=new StackPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(right));body.Children.Add(columns);
        var lot=activeLot;
        var parcel=lot?.Parcel??Walker.Fitted(Tile.Letterbox)!.Building!;
        int design=lot==null?structureDesign:parcel.Design;
        left.Children.Add(SectionBand(VillagePlan.Names[design].ToUpperInvariant()));
        left.Children.Add(PlanThumbnail(lot==null?HousePlan:parcel.Plan,design,BuildingPanel));
        void Refresh(){Changed();BuildingPanel();}
        void Act(StackPanel group,string title,Action use,bool selected=false)=>group.Children.Add(VillageButton(title,use,selected));
        if(deployAt is Cell front){
            if(parcel.Previous.Length>0){
                left.Children.Add(SectionBand(parcel.MoveIn?"MOVING IN":"PREVIOUS TENANTS"));
                foreach(var tenant in parcel.Previous){
                    var row=Line();
                    row.Children.Add(VillagerIcon(tenant,36,0));
                    row.Children.Add(Compact(tenant.Name,13,bright,true));left.Children.Add(row);
                }
            }
            Act(right,VillagePlan.Names[design]+"   ▾",()=>{structureDesign=(design+1)%VillagePlan.Names.Length;siteMessage="";BuildingPanel();});
            StyleButtons(right,BuildingPanel);
            right.Children.Add(SectionBand("ADDITIONAL MATERIALS"));
            Materials(right,HousePlan,parcel);
            right.Children.Add(Text("Fixtures   "+parcel.Contents.Count,14,muted));
            Act(right,"Deploy",()=>PlaceLot(front,true),true);
        }else if(lot!=null){
            left.Children.Add(BuildingStyle(parcel.Style,$"{VillagePlan.Styles[parcel.Style]}   ·   Level {parcel.Level}"));
            if(Land.Manages(lot,Seat) && lot.Phase==BuildPhase.Supplies)Act(left,"Pack / remodel",()=>PackSite(lot));
            if(lot.Phase==BuildPhase.Packed){
                right.Children.Add(SectionBand("READY TO MOVE"));
                if(Land.Manages(lot,Seat))Act(right,"Pick up",()=>{
                    if(!Land.PickUp(lot,Walker)){siteMessage="No room";BuildingPanel();return;}
                    Walker.Equip(Tile.Letterbox);Changed();Navigate(ActionId.Resume);
                },true);
            }else if(lot.Phase==BuildPhase.Supplies){
                right.Children.Add(SectionBand("MATERIALS NEEDED"));
                Materials(right,parcel.Plan,parcel,lot.StoneNeeded);
                if(lot.Grade.Count!=0)right.Children.Add(Text($"Level ground   ·   {lot.Grade.Count} blocks",13,muted));
                var materials=Line();
                materials.Children.Add(ItemArt(Tile.Log,18));materials.Children.Add(ItemArt(Tile.Pebble,18));
                right.Children.Add(VillageButton("Supply logs & stone",()=>{Land.Deposit(lot,Walker);Refresh();},true,materials));
                if(Land.Manages(lot,Seat))Act(right,lot.Receive?"Accept deliveries":"Deliveries off",()=>{lot.Receive=!lot.Receive;Refresh();},lot.Receive);
            }else right.Children.Add(SectionBand(lot.Phase.ToString().ToUpperInvariant(),$"{lot.Completed} / {parcel.Plan.Steps.Length}"));
        }
        if(siteMessage!="")body.Children.Add(Text(siteMessage,14,gold,true));
        FitPanel(body,true);
    }
    void DispatchPanel(VillageLot home,StackPanel body,Action refresh){
        body.Children.Add(SectionBand("DELIVERY ROUTES"));
        var controls=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        controls.Children.Add(VillageButton(home.Pickup?"Pickup on":"Pickup off",()=>{home.Pickup=!home.Pickup;refresh();},home.Pickup));
        controls.Children.Add(VillageButton(home.Receive?"Delivery on":"Delivery off",()=>{home.Receive=!home.Receive;refresh();},home.Receive));
        if(Land.Manages(home,Seat))body.Children.Add(controls);
        if(Land.Manages(home,Seat) && home.Parcel.Design-VillagePlan.District is 0 or 2 or 4 or 11 or 12)
            body.Children.Add(VillageButton(home.ShareBread?"Share 1 bread per visit":"Bread sharing off",()=>{
                home.ShareBread=!home.ShareBread;refresh();
            },home.ShareBread));
        var list=new StackPanel();
        foreach(var stop in Land.Directory(home)){
            var address=Text(Land.Address(stop),14,stop==home?gold:bright,true);
            address.TextWrapping=TextWrapping.Wrap;list.Children.Add(address);
            var needs=Land.Requests(stop).ToArray();
            var status=new WrapPanel();
            status.Children.Add(Text((stop.Pickup?"Pickup   ":"")+(needs.Length>0?"Needs":stop.Receive?"No requests":"Closed"),13,muted));
            foreach(var request in needs){
                var item=request.Types[0];
                status.Children.Add(WithIcon(ItemArt(item,18),Compact($"{request.Need} {Label(item)}",13,bright)));
            }
            list.Children.Add(status);
        }
        body.Children.Add(new ScrollViewer{Content=list,Height=208,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        if(home.LastTrip!=""){
            var trip=Text(home.LastTrip,13,gold,true);
            // Older saves record the last delivery only as "count × Tile   origin → destination".
            var fields=home.LastTrip.Split(' ',4,StringSplitOptions.RemoveEmptyEntries);
            if(fields.Length==4 && fields[1]=="×" && Enum.TryParse<Tile>(fields[2],out var item) &&
                item!=Tile.Air && Enum.IsDefined(item)){
                trip.Text=$"{fields[0]} × {Label(item)}   {fields[3]}";
                var line=new DockPanel();line.Children.Add(ItemArt(item,18));line.Children.Add(trip);body.Children.Add(line);
            }else body.Children.Add(trip);
        }
    }
}
