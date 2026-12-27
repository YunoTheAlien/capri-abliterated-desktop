using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    Tenant? visiting;
    Tenant? returning;
    Tenant? randomRecruit;
    bool choosingResident;
    bool choosingJob;
    int residentDirection,castChoice;
    double residentScroll;
    static readonly Dictionary<int,BitmapSource> townSheets=[];
    static readonly Dictionary<(int,int),BitmapSource> townFrames=[];
    internal static Image TownPicture(int look,int size,int direction){
        int index=look%Valley.TownNames.Length;
        if(!townFrames.TryGetValue((index,direction),out var frame)){
            string name=Valley.TownNames[index].ToLowerInvariant();
            if(!townSheets.TryGetValue(index,out var sheet)){
                using var file=BlockPlacer.Rendering.TownSheets.Open(name);
                var art=new BitmapImage();
                art.BeginInit();
                art.StreamSource=file;
                art.DecodePixelWidth=640;art.CacheOption=BitmapCacheOption.OnLoad;
                art.EndInit();art.Freeze();
                townSheets[index]=sheet=art;
            }
            // The four original poses share one scale and transparent margins.
            // Sophie's second row begins slightly higher on her source sheet.
            int w=sheet.PixelWidth/2,split=name=="sophie"?(int)Math.Round(sheet.PixelHeight*620d/1254):sheet.PixelHeight/2;
            int y=direction<2?0:split;
            frame=new CroppedBitmap(sheet,new Int32Rect(direction%2*w,y,w,direction<2?split:sheet.PixelHeight-split));
            frame.Freeze();townFrames[(index,direction)]=frame;
        }
        double unit=(double)size/Math.Max(frame.PixelWidth,Math.Max(frame.PixelHeight,
            townSheets[index].PixelHeight-frame.PixelHeight));
        var picture=new Image{Source=frame,Width=frame.PixelWidth*unit,Height=frame.PixelHeight*unit,
            Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,
            IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
        return picture;
    }
    static string RaidStatus(VillageLot lot)=>Valley.Threat(lot)?$"Taking shelter   ·   {(300999-lot.RaidClock)/1000}s":
        lot.Recovery>0?$"Recovering   ·   {(lot.Recovery+999)/1000}s":
        (lot.LastRaid==""?"Watch posted":lot.LastRaid)+$"   ·   Defences {lot.Defences}";

    Button PlanThumbnail(VillagePlan plan,int design,Action back,int width=105,int height=66){
        var button=OptionButton(LandView.HouseView(plan,width,height),()=>{
            var body=SiteFrame(VillagePlan.Names[design].ToUpperInvariant(),440);
            var stage=PortraitStage();
            var turn=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
            stage.Children.Add(LandView.HouseView(plan,394,310,turn));
            TurnControls(stage,d=>turn.Angle-=d);
            body.Children.Add(WornPanel(stage,2));
            body.Children.Add(VillageButton("Back",back));
            FitPanel(body,true);
        });
        button.Padding=new Thickness(1);button.ToolTip="View building";
        System.Windows.Automation.AutomationProperties.SetName(button,"View building, "+VillagePlan.Names[design]);return button;
    }
    static Grid PortraitStage()=>new(){Background=new RadialGradientBrush(Color.FromRgb(77,51,31),Color.FromArgb(0,23,16,11))};
    void PackSite(VillageLot lot){
        if(lot.Staff.Count>0 && lot.Parcel.Previous.Skip(lot.Parcel.Capacity-lot.Staff.Count).Any(t=>journey!.Players.Any(p=>p.Spouse==t.Identity))){
            siteMessage="Recall your previous partner before packing again";BuildingPanel();return;
        }
        if(Land.Pack(lot) is string issue){siteMessage=issue;BuildingPanel();return;}
        Changed();Navigate(ActionId.Resume);
    }
    void TownPanel(VillageLot lot){
        var parcel=lot.Parcel;
        var manage=Land.Manages(lot,Seat);
        if(!manage)choosingJob=choosingResident=false;
        var body=SiteFrame(VillagePlan.Names[parcel.Design].ToUpperInvariant(),808,lot);
        var columns=TableLine(249,284,0);columns.Height=394;body.Children.Add(columns);
        var left=new DockPanel();var centre=new StackPanel();var right=new StackPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(centre));At(columns,2,WornPanel(VillageRows(right)));
        var entries=new StackPanel();
        var scroll=new ScrollViewer{Content=entries,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        void Refresh(){
            residentScroll=scroll.VerticalOffset;Changed();BuildingPanel();
        }
        void Browse(bool roster){
            choosingResident=roster;choosingJob=dispatchList=false;residentDirection=0;residentScroll=0;siteMessage="";
            returning=roster?Land.VillageOf(lot).Available.FirstOrDefault():null;BuildingPanel();
        }
        var used=Land.KnownCast();
        if(choosingResident && used.Contains(castChoice))castChoice=Enumerable.Range(0,16).FirstOrDefault(n=>!used.Contains(n),-1);
        if(choosingResident && castChoice<0)randomRecruit??=Land.Visitor(lot,hiring,-1);
        if(visiting==null || !lot.Staff.Contains(visiting))visiting=lot.Staff.FirstOrDefault();
        var available=Land.VillageOf(lot).Available;
        var person=choosingResident?(returning is {} villager?villager with{Job=hiring}:
            castChoice<0?randomRecruit! with{Job=hiring}:Land.Visitor(lot,hiring,castChoice)):visiting;
        var title=SectionBand(choosingResident?"RECRUIT":"TENANTS",choosingResident?(16+available.Count).ToString():$"{lot.Staff.Count} / {lot.Parcel.Capacity}");
        DockPanel.SetDock(title,Dock.Top);left.Children.Add(title);
        var lower=new StackPanel();DockPanel.SetDock(lower,Dock.Bottom);left.Children.Add(lower);
        left.Children.Add(scroll);
        if(choosingResident){
            foreach(var resident in available){
                entries.Children.Add(ChoiceRow(VillagerIcon(resident,43,0),resident.Name,"Unassigned",resident==returning,()=>{
                    returning=resident;residentDirection=0;Refresh();
                }));
            }
            for(int i=0;i<16;i++){
                int look=i;
                bool taken=used.Contains(i);
                var tile=ChoiceRow(TownPicture(look,43,0),Valley.TownNames[look],taken?"In village":"Available",returning==null && castChoice==look,()=>{
                    returning=null;castChoice=look;residentDirection=0;Refresh();
                });
                tile.IsEnabled=!taken;if(taken)tile.Opacity=.6;
                entries.Children.Add(tile);
            }
            lower.Children.Add(VillageButton("Random recruit",()=>{
                returning=null;castChoice=-1;randomRecruit=Land.Visitor(lot,hiring,-1);residentDirection=0;Refresh();
            },returning==null && castChoice<0,Glyph("Residents")));
            lower.Children.Add(VillageButton("Back",()=>Browse(false)));
        }else{
            if(lot.Parcel.Design==Valley.MarketDesign)
                entries.Children.Add(VillageButton("Lantern night",()=>MarketPanel(lot),Land.EventAt(lot)!=null,ItemArt(Tile.DecorLantern,18)));
            foreach(var resident in lot.Staff){
                var row=ChoiceRow(VillagerIcon(resident,44,0),resident.Name,
                    $"{VillageDistance(Land.WorkerAt(lot,resident)):0} blocks · {VillagePlan.Roles[resident.Job]}",resident==person,()=>{
                    visiting=resident;residentDirection=0;choosingJob=dispatchList=false;Refresh();
                },compact:true);
                entries.Children.Add(row);
            }
            if(manage && lot.Staff.Count<parcel.Capacity){
                foreach(var former in parcel.Previous)
                    entries.Children.Add(VillageButton("Recall "+former.Name,()=>{
                        siteMessage=Land.Recruit(lot,former)?"":"Tenant unavailable";Refresh();
                    }));
                entries.Children.Add(VillageButton("Recruit",()=>Browse(true)));
            }
            if(manage && lot.Staff.Count<parcel.Capacity && available.Count>0)
                lower.Children.Add(VillageButton("Assign",()=>Browse(true)));
            BuildingControls(lower,lot,Refresh);
            if(manage)lower.Children.Add(VillageButton("Pack / remodel",()=>PackSite(lot)));
            if(manage && signMenu)lower.Children.Add(VillageButton(lot.Hidden?"Show letterbox":"Hide letterbox",()=>{
                Land.ShowMail(lot,lot.Hidden);Refresh();
            }));
        }
        scroll.ScrollToVerticalOffset(residentScroll);
        if(!choosingResident && person!=null){
            ResidentProfile(centre,right,Land.VillageOf(lot),lot,person,true,Refresh,()=>residentScroll=scroll.VerticalOffset);
        }else{
            if(person!=null){
                ProfilePortrait(centre,person,lot,manage,true,Refresh,recruit:true);
                centre.Children.Add(VillageButton(returning==null?"Hire":"Assign",()=>{
                    bool hired=returning==null?Land.Recruit(lot,person):Land.Assign(lot,returning,hiring,Seat);
                    if(!hired){siteMessage="Tenant unavailable";Refresh();return;}
                    visiting=lot.Staff[^1];randomRecruit=null;Changed();Browse(false);
                },true));
            }else{
                centre.Children.Add(SectionBand("SUGGESTED"));
                centre.Children.Add(Text(VillagePlan.Roles[VillagePlan.Suggested(parcel.Design)],15,gold,true));
                centre.Children.Add(PlanThumbnail(parcel.Plan,parcel.Design,BuildingPanel));
            }
            if(dispatchList)DispatchPanel(lot,right,Refresh);
            else{
                if(person!=null){
                    int n=person.Hearts[Seat];
                    var label=Walker.Spouse==person.Identity?"Married":n>=4?"Close friends":n>=2?"Friends":"Acquaintances";
                    right.Children.Add(SectionBand("RELATIONSHIP",returning==null?"Visitor":label));
                    right.Children.Add(Text(new string('♥',n)+new string('♡',person.HeartLimit-n),18,gold,true));
                }
                right.Children.Add(SectionBand("VILLAGE",Land.VillageOf(lot).Name));
                if(Land.CanConnect(lot,Seat))right.Children.Add(VillageButton("All villages",()=>ConnectVillage(lot)));
                else if(!manage)right.Children.Add(VillageButton("All villages",OpenVillages));
                if(choosingResident)BuildingControls(right,lot,Refresh);
                BuildingStorage(right,lot,Refresh);
            }
            right.Children.Add(VillageButton(dispatchList?"Village":"Requests & deliveries",()=>{dispatchList=!dispatchList;Refresh();},dispatchList));
        }
        if(siteMessage!="")body.Children.Add(Text(siteMessage,14,gold,true));
        FitPanel(body,true);
    }
}
