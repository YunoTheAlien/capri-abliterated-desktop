using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    string LookFile=>NeonSeat?"Neon.look.json":"Explorer.look.json";
    string? activeLook;
    internal Fitting? fitting;
    bool walking;
    sealed class GearSelection {
        public string Zone=Chest;
        public GearPage Page;
        public int? Candidate;
        public readonly Dictionary<string,double> Offsets=new();
    }
    readonly GearSelection playerGear=new();
    GearSelection residentGear=new();
    string zone { get=>playerGear.Zone;set=>playerGear.Zone=value; }
    static readonly string[] armourZones=["trail_helm",Chest,"trail_bracers","trail_gloves","trail_trousers","trail_boots"];
    static readonly string[] residentSlots=[..armourZones,"trail_pack","trail_scarf","horns","fox_tail","wings"];
    HashSet<string> Invisible()=>hidden.Concat(settings.Muted).ToHashSet();
    WearSettings settings=new();
    string SettingsFile=>NeonSeat?"Neon.parts.json":"Explorer.parts.json";
    readonly HashSet<string> hidden=[];
    readonly Dictionary<string,GeometryModel3D> looks=new();
    GeometryModel3D? figure;
    internal double PlayerAngle {get;set;}=18;

    GeometryModel3D Appearance()
    {
        if(activeLook!=LookFile){
            activeLook=LookFile;
            settings=WearSettings.Read(LoadLocal<WearSettings>(SettingsFile));
            looks.Clear();
            hidden.Clear();
            var off=LoadLocal<string[]>(LookFile);
            hidden.UnionWith(Explorer.Outfit.Where(p=>off==null?!p.Default:off.Contains(p.Id)).Select(p=>p.Id));
            figure=null;
        }
        return figure??=ExplorerModel.Make(settings.Parts(Invisible()));
    }

    internal static Viewport3D Showcase(GeometryModel3D model,double width,double height,double bearing,bool portrait=false,bool item=false)
    {
        var view=new Viewport3D{Width=width,Height=height,IsHitTestVisible=false,ClipToBounds=true};
        view.Children.Add(new ModelVisual3D{Content=new AmbientLight(Colors.White)});
        view.Children.Add(new ModelVisual3D{Content=model});
        var b=model.Bounds;
        double span=item?Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ))*1.34:portrait?.81:1.94*width/height;
        var centre=item?new Point3D(b.X+b.SizeX*.5,b.Y+b.SizeY*.5,b.Z+b.SizeZ*.5):
            new Point3D(0,portrait?1.38:.876,0);
        var eye=new Vector3D(Math.Sin(bearing*Math.PI/180),item?.38:portrait?.07:.03,Math.Cos(bearing*Math.PI/180));
        view.Camera=new OrthographicCamera(centre+eye*4,-eye,new Vector3D(0,1,0),span);
        return view;
    }

    Button PlayerCard()
    {
        var card=new DockPanel();
        card.Children.Add(Showcase(Appearance(),82,76,18,true));
        var arrow=Text("›",23,gold);DockPanel.SetDock(arrow,Dock.Right);card.Children.Add(arrow);
        card.Children.Add(Text(NeonSeat?"Neon":"Explorer",18,bright,true));
        var open=Pick(card,()=>OpenPanel(PanelId.Player));
        open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        open.Padding=new Thickness(5,0,8,0);
        AutomationProperties.SetName(open,"Player");
        open.ToolTip="Player";
        return open;
    }

    Viewbox CharacterView()
    {
        var figureView=Showcase(Appearance(),267,364,PlayerAngle);
        figureView.Children.RemoveAt(1);
        fitting=new Fitting(figureView,settings.Parts(Invisible()),PlayerAngle,settings.Drives,settings.Bones(Invisible()));
        if(fitting.Active(walking))Animate();
        var showcase=new Grid{Background=new RadialGradientBrush(Color.FromRgb(77,51,31),Color.FromArgb(0,23,16,11))};
        var shade=new System.Windows.Shapes.Ellipse{Width=179,Height=18,VerticalAlignment=VerticalAlignment.Bottom,
            Fill=new RadialGradientBrush(Color.FromArgb(225,9,4,1),Color.FromArgb(0,9,4,1)),Margin=new Thickness(0,0,0,9)};
        showcase.Children.Add(shade);showcase.Children.Add(figureView);
        void Turn(double degrees){
            PlayerAngle=(degrees+360)%360;
            fitting?.Wake();Animate();
            var eye=new Vector3D(Math.Sin(PlayerAngle*Math.PI/180),.03,Math.Cos(PlayerAngle*Math.PI/180));
            var cam=(OrthographicCamera)figureView.Camera;
            cam.Position=new Point3D(0,.876,0)+eye*4;cam.LookDirection=-eye;
        }
        TurnControls(showcase,delta=>Turn(PlayerAngle+delta));
        showcase.Width=267;showcase.Height=364;
        return new Viewbox{Child=showcase,Stretch=Stretch.Uniform};
    }

    static void TurnControls(Grid showcase,Action<double> turnBy){
        double last=0;
        showcase.Cursor=System.Windows.Input.Cursors.SizeWE;
        showcase.MouseLeftButtonDown+=(_,e)=>{last=e.GetPosition(showcase).X;showcase.CaptureMouse();};
        showcase.MouseMove+=(_,e)=>{
            if(!showcase.IsMouseCaptured)return;
            var x=e.GetPosition(showcase).X;turnBy(last-x);last=x;
        };
        showcase.MouseLeftButtonUp+=(_,_)=>showcase.ReleaseMouseCapture();
        foreach(int s in new[]{-1,1}){
            var turn=Pick(s==1?"›":"‹",()=>turnBy(s*45));
            turn.HorizontalAlignment=s==1?HorizontalAlignment.Right:HorizontalAlignment.Left;
            turn.VerticalAlignment=VerticalAlignment.Center;
            turn.ToolTip=s==1?"Turn right":"Turn left";
            turn.Padding=new Thickness(8,0,8,0);turn.FontSize=22;
            showcase.Children.Add(turn);
        }
    }

    sealed record ResidentKit(Gameplay.Tenant Person,int Hearts,bool ReadOnly,Func<Border> Portrait,Action<int,int> Fit,Action<int> Dye);
    void DrawPlayer(StackPanel body,Resident? resident){
        if(resident==null)Appearance();
        ResidentKit? kit=resident==null?null:new(resident.Person,resident.Person.Hearts[Seat],!resident.Town.ManagedBy(Seat),
            ()=>ResidentPortrait(resident.Person),(slot,item)=>{
                if(!Land.FitArmour(resident.Town,resident.Person,slot,item,Seat))return;
                Changed();Rebuild();
            },colour=>{
                if(!resident.Town.ManagedBy(Seat))return;
                resident.Person.Dye=colour;Changed();Rebuild();
            });
        DrawFittings(body,this,Slots,resident==null?playerGear:residentGear,kit,()=>Rebuild());
    }
    static void DrawFittings(StackPanel body,WorkshopWindow? player,SlotDrag slots,GearSelection selection,
        ResidentKit? resident,Action Rebuild){
        WorkshopWindow Local()=>player??throw new InvalidOperationException("Player equipment needs a local explorer.");
        bool readOnly=resident?.ReadOnly??false;
        var settings=player?.settings??new WearSettings();
        var looks=player?.looks??new Dictionary<string,GeometryModel3D>();
        var zone=selection.Zone;
        int Slot(string id)=>Array.IndexOf(residentSlots,id);
        static Explorer.Part Part(string id)=>id switch{
            "horns"=>new("horns","Horns"),"wings"=>new("wings","Wings"),
            _=>Explorer.Outfit.First(p=>p.Id==id)
        };
        bool Wearing(string id)=>resident==null?!Local().hidden.Contains(id):resident.Person.Armour[Slot(id)]>=0;
        void FitResident(int slot,int item){
            if(resident==null)return;
            selection.Candidate=null;
            if(selection.Page==GearPage.Compare)selection.Page=GearPage.Gear;
            resident.Fit(slot,item);
        }
        void Stow(string id){
            if(resident==null)Store(new(Local().hidden){id},settings.Copy());
            else FitResident(Slot(id),-1);
        }
        var layout=TableLine(151,0,176);layout.Height=396;
        void Put(UIElement el,int col){
            var plate=WornPanel(el,5);Grid.SetColumn(plate,col);layout.Children.Add(plate);
        }
        var left=new DockPanel();
        var heading=Text("ZONES",15,bright,true);
        DockPanel.SetDock(heading,Dock.Top);left.Children.Add(heading);
        var list=new StackPanel();
        left.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        Put(left,0);
        var invisible=resident==null?Local().Invisible():new HashSet<string>();
        var covered=resident==null?Explorer.Covered(invisible):[];
        var active=Part(zone);
        int Count(string id)=>id is "trail_pack" or "trail_scarf"?1:
            resident!=null || id==Chest?coats.Length:id=="fox_tail"?Enum.GetValues<TailStyle>().Length:1;
        string Variant(Explorer.Part p,TailStyle type)=>p.Id switch{
            "fox_tail"=>type.ToString(),"drake_head"=>"Dragonkin","fox_ears"=>"Fox ears","trail_helm"=>"Trail helm",
            "padded_tunic"=>"Padded tunic","trail_trousers"=>"Trail trousers","adventurer_hair"=>"Trail hair",_=>"Trail "+p.Name.ToLowerInvariant()};
        FrameworkElement Icon(Explorer.Part part,TailStyle type,int size){
            if(armourZones.Contains(part.Id) || part.Id is "trail_pack" or "trail_scarf")
                return LandView.FittingIcon(part.Id,part.Id=="trail_scarf"?3:1,size);
            var key=part.Id+(part.Id=="fox_tail"?type.ToString():"");
            if(!looks.TryGetValue(key,out var model)){
                var alone=Explorer.Outfit.Where(p=>p!=part).Select(p=>p.Id).ToHashSet();
                var sample=settings.Copy();sample.Tail=type;
                var group=sample.Parts(alone).Where(p=>p.Layer==part.Id &&
                    (part.Id=="padded_tunic" || !p.Joint.StartsWith("right")));
                looks[key]=model=ExplorerModel.Make(group);
            }
            return Showcase(model,size,size,part.Id=="trail_pack" || (part.Id=="fox_tail" && type==TailStyle.Bunny)?146:24,item:true);
        }
        void Store(HashSet<string> next,WearSettings options){
            var owner=Local();
            if(!owner.StoreSettings(options) || !owner.SaveLocal(owner.LookFile,next.ToArray()))return;
            owner.hidden.Clear();owner.hidden.UnionWith(next);
            owner.candidate=null;if(owner.gearPage==GearPage.Compare)owner.gearPage=GearPage.Gear;owner.walking=false;
            Rebuild();
        }
        void Group(string title,params string[] ids){
            ZoneGroup(list,title);
            foreach(string id in ids){
                var p=Part(id);
                FrameworkElement icon=resident!=null && Count(id)>1?LandView.FittingIcon(id,Math.Max(0,resident.Person.Armour[Slot(id)]),18):
                    id==Chest?CoatIcon(settings.Coat,18):Icon(p,settings.Tail,18);
                icon.Opacity=Wearing(id)?1:.58;
                var select=slots.ZoneButton(icon,p.Name,Count(id),id==zone,covered.Contains(id),()=>{
                    if(id==zone)return;
                    selection.Zone=id;selection.Candidate=null;
                    if(selection.Page==GearPage.Compare)selection.Page=GearPage.Gear;
                    if(resident==null){
                        if(id=="fox_tail" || id=="trail_pack")Local().PlayerAngle=145;
                        if(id is "fox_ears" or "drake_head" or "trail_helm" or "adventurer_hair")Local().PlayerAngle=18;
                    }
                    Rebuild();
                });
                AutomationProperties.SetName(select,p.Name+", equipment slot");
                if(!readOnly && Wearing(id))slots.GearAction(select,true,()=>Stow(id));
                list.Children.Add(select);
            }
        }
        Group("ARMOUR",armourZones);
        Group("GEAR","trail_pack","trail_scarf");
        if(resident==null){
            Group("WEARABLES","adventurer_hair","fox_ears","fox_tail","drake_head");
        }else{
            var extras=residentSlots.Skip(8).Where(id=>resident.Person.HasSlot(Slot(id))).ToArray();
            if(extras.Length>0)Group("WEARABLES",extras);
        }
        body.Children.Add(layout);
        bool worn=Wearing(zone);
        int current=resident!=null?resident.Person.Armour[Slot(zone)]:zone switch{Chest=>settings.Coat,"fox_tail"=>(int)settings.Tail,_=>0};
        string FullName(int index)=>zone==Chest?coats[index].Name:resident!=null && Count(zone)>1?
            coats[index].Material+" "+active.Name.ToLowerInvariant():Variant(active,(TailStyle)index);
        string ShortName(int index)=>resident!=null && Count(zone)>1 || zone==Chest?coats[index].Material:FullName(index);
        FrameworkElement ImageAt(int index,int size)=>resident!=null && Count(zone)>1?LandView.FittingIcon(zone,index,size):
            zone==Chest?CoatIcon(index,size):Icon(active,(TailStyle)index,size);
        if(selection.Candidate>=Count(zone) || (worn && selection.Candidate==current))selection.Candidate=null;
        if(selection.Candidate==null && selection.Page==GearPage.Compare)selection.Page=GearPage.Gear;

        var middle=new DockPanel();
        Put(middle,1);
        EquipmentTabs(middle,selection.Page,selection.Candidate.HasValue,page=>{
            if(resident==null)Local().walking=false;
            selection.Page=page;Rebuild();
        });
        if(selection.Page==GearPage.Gear && resident!=null){
            var portrait=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            portrait.Children.Add(Compact(resident.Person.Name,15,bright,true));
            portrait.Children.Add(resident.Portrait());
            middle.Children.Add(portrait);
        }else if(selection.Page==GearPage.Gear){
            var stage=new Grid();
            stage.Children.Add(Local().CharacterView());
            var step=Small(Local().walking?"Stand":"Walk",()=>{Local().walking=!Local().walking;Rebuild();});
            step.HorizontalAlignment=HorizontalAlignment.Right;
            step.VerticalAlignment=VerticalAlignment.Top;
            stage.Children.Add(step);
            middle.Children.Add(stage);
        }else{
            var totals=new StackPanel();
            Values(player,totals,selection,worn?current:null,ShortName,ImageAt,resident);
            middle.Children.Add(totals);
        }

        // The same rows stay at the same coordinates in all three views.
        var rail=new DockPanel();
        var choices=new ScrollViewer{Content=rail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        choices.ScrollToVerticalOffset(selection.Offsets.GetValueOrDefault(zone));
        choices.ScrollChanged+=(_,e)=>{
            if(e.OriginalSource==choices && choices.IsVisible)selection.Offsets[zone]=choices.VerticalOffset;
        };
        Put(choices,2);
        var title=Text(active.Name.ToUpperInvariant()+"  ·  "+Count(zone),15,bright,true);
        DockPanel.SetDock(title,Dock.Top);rail.Children.Add(title);
        var entry=new DockPanel{Height=50};
        if(worn){
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(Compact(ShortName(current),13,bright,true));
            if(resident==null){
                var show=new CheckBox{Content="Show",Foreground=bright,FontSize=13,
                    Margin=new Thickness(5,2,0,0),IsChecked=!settings.Muted.Contains(zone),IsEnabled=!covered.Contains(zone)};
                show.Click+=(_,_)=>{
                    var next=settings.Copy();
                    if(show.IsChecked==true)next.Muted.Remove(zone);else next.Muted.Add(zone);
                    if(Local().StoreSettings(next))Rebuild();
                };
                info.Children.Add(show);
            }
            var item=slots.WornChoice(ImageAt(current,43),FullName(current),ClearComparison,()=>Stow(zone));
            if(readOnly)item.IsEnabled=false;
            item.Margin=new Thickness(1,0,5,0);
            entry.Children.Add(item);entry.Children.Add(info);
        }else entry.Children.Add(Text("Empty slot",14,muted));
        var card=Plate(entry,2);
        if(!readOnly)slots.GearTarget(card);
        DockPanel.SetDock(card,Dock.Top);rail.Children.Add(card);
        if(readOnly){
            rail.Children.Add(Compact("View only",13,muted));
            return;
        }
        if(worn){
            var stow=Small("Stow",()=>Stow(zone));
            VillageHelp(stow,"Remove "+FullName(current));
            DockPanel.SetDock(stow,Dock.Top);rail.Children.Add(stow);
        }
        if(covered.Contains(zone)){
            var blocker=Explorer.Outfit.Last(p=>!invisible.Contains(p.Id) && !covered.Contains(p.Id) && p.Hides?.Contains(zone)==true);
            var reason=Text("Hidden by "+Variant(blocker,settings.Tail),12,muted);reason.TextWrapping=TextWrapping.Wrap;
            DockPanel.SetDock(reason,Dock.Top);rail.Children.Add(reason);
        }
        if(resident==null && worn && !invisible.Contains(zone) && !covered.Contains(zone) && zone is "fox_tail" or "fox_ears" or "trail_pack"){
            var edit=Pick("Edit",()=>Local().EnterEditor(zone),true);
            DockPanel.SetDock(edit,Dock.Bottom);rail.Children.Add(edit);
        }
        var offers=new StackPanel{Background=Brushes.Transparent};
        slots.GearTarget(offers,true);
        DockPanel.SetDock(offers,Dock.Top);rail.Children.Add(offers);
        if(zone==Chest){
            var shelf=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
            shelf.Children.Add(Compact("SKINS",11,muted,true));
            var dyes=new UniformGrid{Columns=2};
            string[] names=["Base","Leather","Iron grey","Forest"];
            for(int i=0;i<names.Length;i++){
                int id=i;
                var sample=resident==null?settings.Copy():new WearSettings{Coat=Math.Max(0,current)};
                sample.Dye=id;
                var icon=LandView.FittingIcon(id switch{1=>"leather dye",2=>"iron dye",3=>"forest dye",_=>Chest},sample.Coat,30);
                var button=Pick(icon,()=>{
                    if(resident==null){if(Local().StoreSettings(sample))Rebuild();return;}
                    resident.Dye(id);
                },(resident?.Person.Dye??settings.Dye)==id);
                button.ToolTip=names[id];button.Padding=new Thickness(1);button.Margin=new Thickness(2);
                AutomationProperties.SetName(button,resident==null?names[id]+", chest skin":"Chest skin, "+names[id]);
                dyes.Children.Add(button);
            }
            shelf.Children.Add(dyes);
            rail.Children.Add(shelf);
        }
        for(int i=0;i<Count(zone);i++){
            int index=i;
            if(worn && index==current)continue;
            bool selected=selection.Candidate==index;
            var button=GearChoice(ImageAt(index,32),ShortName(index),FullName(index),selected,()=>{
                selection.Candidate=index;
                // Selection previews the change. Only an explicit equip action writes a look.
                selection.Page=GearPage.Compare;
                if(resident==null)Local().walking=false;
                Rebuild();
            });
            slots.GearAction(button,false,()=>{
                if(resident!=null){FitResident(Slot(zone),index);return;}
                var next=settings.Copy();
                if(zone=="fox_tail")next.Tail=(TailStyle)index;
                if(zone==Chest)next.Coat=index;
                next.Muted.Remove(zone);
                var wornNext=new HashSet<string>(Local().hidden);wornNext.Remove(zone);
                Store(wornNext,next);
            });
            offers.Children.Add(button);
        }
        void ClearComparison(){
            if(selection.Candidate==null)return;
            selection.Candidate=null;
            if(selection.Page==GearPage.Compare)selection.Page=GearPage.Gear;
            Rebuild();
        }
    }

    static void DoubleAction(Button button,Action change){
        button.PreviewMouseDoubleClick+=(_,e)=>{
            if(e.ChangedButton!=MouseButton.Left)return;
            e.Handled=true;change();
        };
        button.PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.Enter)return;
            e.Handled=true;if(!e.IsRepeat)change();
        };
    }
}
