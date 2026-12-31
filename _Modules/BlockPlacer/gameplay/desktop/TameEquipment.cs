using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Cosmetic fittings. Compare remains a sample and grants no equipment stats.
    static readonly string[] tameZones=["Head","Neck","Body","Back","Front legs","Hind legs","Feet","Collar","Charm","Harness","Pack","Saddle"];
    const int armourSlots=7;
    int[] fittingSet=[];
    int[]? savedFitting;
    int tameZone=2;
    GearPage tameTab;
    int? tameSample;
    bool tameWalking;
    double tameAngle;
    string Loadout(long id)=>$"tame-outfit-{Land.Seed}-{Seat}-{id}.json";
    readonly Dictionary<int,double> tameOffsets=new();
    // Twelve fittings, then optional visibility mask and non-base skin.
    // Keep old files byte-compatible until a separate skin is selected.
    const int maskIndex=12;
    int BodySkin=>fittingSet.Length==14?fittingSet[13]:0;
    static int[] SavedChoices(int[] set)=>set.Length==13 && set[maskIndex]==0?set[..maskIndex]:set;
    static int[] EmptyFitting()=>[..Enumerable.Repeat(-1,tameZones.Length),0];
    internal static int[]? ReadFitting(int[]? saved){
        int count=tameZones.Length;
        if(saved==null || saved.Length<count || saved.Length>count+2)return null;
        if(saved.Length==count+2 && (saved[^1]<=0 || saved[^1]>=AnimalHarness.Skins.Count))return null;
        for(int i=0;i<count;i++)if(saved[i]<-1 || saved[i]>=TameCount(i))return null;
        if(saved.Length==count)return [..saved,0];
        return saved[count]>=0 && saved[count]<(1<<count)?saved:null;
    }
    sealed class AppearanceState(Species kind,int[] set){
        public readonly int[] Set=set;
        public readonly TameLook Look=TameLook.For(kind,set);
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Animal,AppearanceState> tameLooks=new();
    internal TameLook LookFor(Animal pet){
        if(pet.Owner<0 || pet.Owner!=Seat || !TameLook.HasOutfit(pet.Kind))return default;
        if(!tameLooks.TryGetValue(pet,out var state)){
            state=new(pet.Kind,ReadFitting(LoadLocal<int[]>(Loadout(pet.Id)))??EmptyFitting());
            tameLooks.Add(pet,state);
        }
        return state.Look;
    }
    static int TameCount(int zone)=>zone<armourSlots?coats.Length:1;
    void OpenFitting(Animal pet){
        tameOffsets.Clear();
        savedFitting=ReadFitting(LoadLocal<int[]>(Loadout(pet.Id)));
        fittingSet=tameLooks.TryGetValue(pet,out var active)?[..active.Set]:
            savedFitting==null?EmptyFitting():[..savedFitting];
        tameZone=2;tameTab=GearPage.Gear;tameSample=null;tameWalking=false;tameAngle=0;
        OpenPanel(PanelId.TameGear);
    }
    void TameEquipment(){
        var pet=Land.Animals.Tames(Seat).FirstOrDefault(a=>a.Id==selectedAnimal);
        if(pet==null){OpenTames();return;}
        var look=TameLook.For(pet.Kind,fittingSet);
        var left=new DockPanel();var centre=new DockPanel();var rail=new DockPanel();
        var choices=new ScrollViewer{Content=rail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        int zoneId=tameZone;
        choices.ScrollToVerticalOffset(tameOffsets.GetValueOrDefault(zoneId));
        choices.ScrollChanged+=(_,e)=>{
            if(e.OriginalSource==choices && choices.IsVisible)tameOffsets[zoneId]=choices.VerticalOffset;
        };
        var body=new StackPanel{Width=698};
        var head=new DockPanel{Margin=new Thickness(0,0,0,6)};body.Children.Add(head);
        var close=CloseScreen();DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var save=PictureButton(Sprite("common-actions",6,23),"Save current",()=>{
            if(!SaveLocal(Loadout(pet.Id),SavedChoices(fittingSet)))return;
            savedFitting=[..fittingSet];TameEquipment();Notice("Outfit saved");
        });
        OutfitControls(head,save,EmptyFitting(),savedFitting,"Saved",set=>{
            fittingSet=[..set];tameTab=GearPage.Gear;tameWalking=false;ApplyChoice();
        });
        head.Children.Add(Heading("EQUIPMENT","Equipment",true));
        var columns=TableLine(151,0,176);columns.Height=396;body.Children.Add(columns);
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(centre));At(columns,2,WornPanel(choices));
        void Top(DockPanel panel,UIElement element){DockPanel.SetDock(element,Dock.Top);panel.Children.Add(element);}
        Top(left,Text("ZONES",15,bright,true));
        var zones=new StackPanel();
        left.Children.Add(new ScrollViewer{Content=zones,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        static Image Art(int i,int finish,int size)=>LandView.FittingIcon(tameZones[i],i<armourSlots?finish:1,size);
        void ApplyChoice(){
            if(TameLook.HasOutfit(pet.Kind))tameLooks.AddOrUpdate(pet,new(pet.Kind,[..fittingSet]));
            ClearChoice();
        }
        void Fit(int slot,int item){
            fittingSet[slot]=item;
            fittingSet[maskIndex]&=~(1<<slot);
            ApplyChoice();
        }
        void ClearChoice(){
            tameOffsets[zoneId]=choices.VerticalOffset;
            tameSample=null;
            if(tameTab==GearPage.Compare)tameTab=GearPage.Gear;
            TameEquipment();
        }
        for(int i=0;i<tameZones.Length;i++){
            int id=i;
            if(i==0 || i==armourSlots)ZoneGroup(zones,i==0?"ARMOUR":"GEAR");
            var icon=Art(id,fittingSet[id]<0?2:fittingSet[id],18);
            if(fittingSet[id]<0)icon.Opacity=.58;
            var row=Slots.ZoneButton(icon,tameZones[id],TameCount(id),id==tameZone,false,()=>{
                if(tameZone==id)return;
                tameZone=id;ClearChoice();
            });
            if(fittingSet[id]>=0)Slots.GearAction(row,true,()=>Fit(id,-1));
            zones.Children.Add(row);
        }
        EquipmentTabs(centre,tameTab,tameSample.HasValue,page=>{
            tameTab=page;tameWalking=false;TameEquipment();
        });
        bool armour=tameZone<armourSlots;
        string Name(int i)=>armour?coats[i].Material:tameZones[tameZone];
        FrameworkElement ImageAt(int i,int size)=>Art(tameZone,i,size);
        int current=fittingSet[tameZone];
        if(tameTab==GearPage.Gear){
            var stage=new Grid{Background=new RadialGradientBrush(Color.FromRgb(77,51,31),Color.FromArgb(0,23,16,11))};
            var turn=new AxisAngleRotation3D(new Vector3D(0,1,0),tameAngle);
            var portrait=LandView.Portrait(pet.Kind,330,278,54,pet.Mutated,palette:pet.Coat,spin:turn,look:look);
            if(tameWalking)LandView.WalkPreview(portrait,pet,pet.Mutated,look);
            stage.Children.Add(portrait);
            TurnControls(stage,delta=>turn.Angle=tameAngle=(tameAngle-delta+360)%360);
            var line=new DockPanel{VerticalAlignment=VerticalAlignment.Top};
            var step=Small(tameWalking?"Stand":"Walk",()=>{tameWalking=!tameWalking;TameEquipment();});
            DockPanel.SetDock(step,Dock.Right);line.Children.Add(step);
            line.Children.Add(Text(pet.Name,15,bright,true));stage.Children.Add(line);
            centre.Children.Add(stage);
        }else if(tameTab==GearPage.Stats)centre.Children.Add(TameStats(pet));
        else{
            var compare=new StackPanel();
            compare.Children.Add(Text("COMPARING",17,bright,true));
            int[] Preview(int item){
                int[] values=[pet.MaxHealth,0,0,100+pet.SpeedBonus];
                for(int i=0;i<armourSlots;i++){
                    int slot=i==tameZone?item:fittingSet[i];
                    if(slot<0)continue;
                    var sample=coats[slot];
                    values[0]+=sample.Health;values[1]+=sample.Armour;
                    values[2]+=sample.Warmth;values[3]+=sample.Speed;
                }
                return values;
            }
            GearTable(compare,true,current<0?null:current,tameSample,Name,ImageAt,
                Preview(current),Preview(tameSample!.Value),[],armour?4:0,"");
            compare.Children.Add(Compact("Fitting preview",12,muted));
            centre.Children.Add(compare);
        }
        Top(rail,Text(tameZones[tameZone].ToUpperInvariant()+"  \u00b7  "+TameCount(tameZone),15,bright,true));
        var entry=new DockPanel{Height=50};
        void ClearComparison(){if(tameSample!=null)ClearChoice();}
        void Stow()=>Fit(tameZone,-1);
        if(current>=0){
            var item=Slots.WornChoice(ImageAt(current,43),Name(current),ClearComparison,Stow);
            item.Margin=new Thickness(1,0,5,0);
            entry.Children.Add(item);
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(Compact(Name(current),13,bright,true));
            if(TameLook.HasVisual(pet.Kind,(TameSlot)tameZone)){
                var show=new CheckBox{Content="Show",Foreground=bright,FontSize=13,
                    Margin=new Thickness(5,2,0,0),IsChecked=(fittingSet[maskIndex] & 1<<tameZone)==0};
                show.Click+=(_,_)=>{fittingSet[maskIndex]^=1<<tameZone;ApplyChoice();};
                info.Children.Add(show);
            }
            entry.Children.Add(info);
        }else entry.Children.Add(Text("Empty slot",14,muted));
        var card=Plate(entry,2);Slots.GearTarget(card);Top(rail,card);
        if(current>=0)Top(rail,Small("Stow",Stow));
        var offers=new StackPanel{Background=Brushes.Transparent};
        Slots.GearTarget(offers,true);Top(rail,offers);
        bool skins=tameZone==(int)TameSlot.Body && AnimalHarness.Fits(pet.Kind);
        if(skins){
            var shelf=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
            shelf.Children.Add(Compact("SKINS",11,muted,true));
            var dyes=new UniformGrid{Columns=2};
            for(int i=0;i<AnimalHarness.Skins.Count;i++){
                int id=i;
                var skin=AnimalHarness.Skins[id];
                var icon=Art(tameZone,id==0?Math.Max(0,current):skin.Icon,30);
                var button=Pick(icon,()=>{
                    fittingSet=id==0?fittingSet[..13]:[..fittingSet[..13],id];
                    ApplyChoice();
                },BodySkin==id);
                button.ToolTip=skin.Name;button.Padding=new Thickness(1);button.Margin=new Thickness(2);
                System.Windows.Automation.AutomationProperties.SetName(button,skin.Name+", body skin");
                dyes.Children.Add(button);
            }
            shelf.Children.Add(dyes);
            rail.Children.Add(shelf);
        }
        for(int i=0;i<TameCount(tameZone);i++){
            int item=i;
            if(item==current)continue;
            var option=GearChoice(ImageAt(item,skins?32:36),Name(item),Name(item),tameSample==item,()=>{
                tameSample=item;tameTab=GearPage.Compare;tameWalking=false;TameEquipment();
            });
            Slots.GearAction(option,false,()=>Fit(tameZone,item));
            offers.Children.Add(option);
        }
        FitPanel(body,true);
    }

    static StackPanel TameStats(Animal pet){
        var panel=new StackPanel();
        panel.Children.Add(Text("CURRENT",17,bright,true));
        var header=StatRow(false,-1);
        At(header,0,Compact("STAT",11,bright,true));
        StatNumber(header,1,"CURRENT",true);StatNumber(header,2,"BONUS",true);
        panel.Children.Add(header);
        int index=0;
        void Stat(Image icon,string label,string value,string bonus="",string? tip=null){
            var row=StatRow(false,index++);
            var key=Line();key.Children.Add(icon);key.Children.Add(Compact(label,14));At(row,0,key);
            StatNumber(row,1,value);StatNumber(row,2,bonus,false,muted);
            row.ToolTip=tip;panel.Children.Add(row);
        }
        int vitality=pet.MaxHealth-pet.Form.Health;
        string stride=pet.SpeedBonus==0?"":Signed(pet.SpeedBonus)+"% Stride";
        Stat(StatIcon(0),"Max health",pet.MaxHealth.ToString(),vitality==0?"":Signed(vitality)+" Vitality");
        Stat(StatIcon(1),"Armour","None");
        Stat(StatIcon(3),"Speed",$"{pet.Pace(false):0.##}",stride,"Blocks per second");
        Stat(StatIcon(3),"Follow speed",$"{pet.Pace(true):0.##}",stride,"Blocks per second while following");
        Stat(StatIcon(6),"Mass",pet.Form.Mass.ToString());
        Stat(StatIcon(5),"Resistance",pet.Form.Resistance.ToString(),"","Capture resistance");
        var details=new DockPanel{Height=24};
        var mode=Compact(ModeName(pet.Mode),13,gold,true);
        DockPanel.SetDock(mode,Dock.Right);details.Children.Add(mode);
        var name=Compact(pet.Name+"  \u00b7  "+pet.Temper,14,bright,true);
        name.TextTrimming=TextTrimming.CharacterEllipsis;details.Children.Add(name);
        panel.Children.Add(Plate(details,2));
        var condition=new StackPanel();condition.Children.Add(Compact("CONDITION",11,muted,true));
        var rings=new UniformGrid{Rows=1};
        rings.Children.Add(Ring("Health",0,$"{pet.Health}/{pet.MaxHealth}",(double)pet.Health/pet.MaxHealth,"6CCF54",false));
        rings.Children.Add(Ring("Hunger",1,pet.Fed?"Fed":"Unfed",pet.Fed?1:0,"F8BA37",false));
        rings.Children.Add(Ring("Armour",2,"0",0,"4CB5FF",false));
        condition.Children.Add(rings);panel.Children.Add(Plate(condition,3));
        return panel;
    }
}

sealed partial class LandView
{
    // Animate an independent skeleton around the same pivot as the static portrait.
    internal static void WalkPreview(Viewport3D view,Animal pet,bool crystal,TameLook look=default){
        var figure=(ModelVisual3D)view.Children[1];
        var model=new Puppet(pet.Kind,crystal:crystal,palette:pet.Coat,look:look,individual:pet);
        figure.Content=null;figure.Children.Add(model.Root);
        var span=CreatureMotion.Span(pet.Kind,CreatureMove.Walk);
        var watch=new System.Diagnostics.Stopwatch();
        void Frame(object? sender,EventArgs args){
            if(view.IsVisible && Window.GetWindow(view)?.IsActive==true)
                model.WalkPose(watch.Elapsed.TotalSeconds/span);
        }
        view.Loaded+=(_,_)=>{watch.Start();CompositionTarget.Rendering+=Frame;};
        view.Unloaded+=(_,_)=>{watch.Stop();CompositionTarget.Rendering-=Frame;};
    }
}
