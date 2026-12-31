using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Rendering;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    enum GearPage {Gear,Stats,Compare}
    GearPage gearPage { get=>playerGear.Page;set=>playerGear.Page=value; }
    int? candidate { get=>playerGear.Candidate;set=>playerGear.Candidate=value; }
    const string Chest="padded_tunic";
    // Native fitting samples. Padded, leather and iron use wear.js values.
    static readonly (string Name,string Material,int Health,int Armour,int Warmth,int Speed,bool CoversChest)[] coats=[
        ("Padded tunic","Padded",2,2,4,0,true),("Leather tunic","Leather",3,4,3,0,true),
        ("Iron breastplate","Iron",8,9,6,-6,true),("Gold coat","Gold",8,9,6,-6,true),("Diamond coat","Diamond",8,9,6,-6,true)];
    static readonly string[] stats=["Max health","Armour","Warmth","Speed","Carry","Ward","Weight","Poison resist","Melee"];
    static readonly int[] baseline=[10,0,0,100,12,0,0,0,0];
    static readonly Dictionary<(string,int,int),CroppedBitmap> spriteCells=[];
    internal static Image Sprite(string name,int index,int size,int columns=3){
        if(!spriteCells.TryGetValue((name,index,columns),out var cut)){
            var bmp=LandView.Art(name);
            int w=bmp.PixelWidth/columns,h=bmp.PixelHeight/3;
            cut=new CroppedBitmap(bmp,new Int32Rect(w*(index%columns),h*(index/columns),w,h));
            cut.Freeze();
            spriteCells[(name,index,columns)]=cut;
        }
        var image=new Image{Width=size,Height=size,Source=cut,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }
    static Image StatIcon(int i,int size=17)=>i<6?Sprite("stats-condition",i,size):Sprite("stats-secondary",i-6,size);
    internal static bool CoversTameChest(int item)=>item>=0 && item<coats.Length && coats[item].CoversChest;
    static Image CoatIcon(int i,int size)=>LandView.FittingIcon(Chest,i,size);
    int[] Totals(int? change=null)=>OutfitTotals(hidden,zone==Chest?change??settings.Coat:settings.Coat,change==null?null:zone);
    static int[] OutfitTotals(HashSet<string> hidden,int coat,string? preview=null){
        var result=(int[])baseline.Clone();
        foreach(var p in Explorer.Outfit){
            if(hidden.Contains(p.Id) && p.Id!=preview)continue;
            switch(p.Id){
                case Chest:
                    var c=coats[coat];
                    result[0]+=c.Health;result[1]+=c.Armour;result[2]+=c.Warmth;result[3]+=c.Speed;
                    break;
                case "trail_bracers":result[1]++;break;
                case "trail_gloves":result[1]++;result[2]++;break;
                case "trail_scarf":result[2]+=2;break;
                case "trail_trousers":result[1]+=2;result[2]+=2;break;
                case "trail_boots":result[1]+=2;result[2]++;break;
                case "trail_pack":result[0]++;break;
            }
        }
        return result;
    }
    static Grid TableLine(params int[] widths){
        var row=new Grid();
        foreach(int w in widths)row.ColumnDefinitions.Add(new(){Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
        return row;
    }
    static void At(Grid row,int col,UIElement what){
        Grid.SetColumn(what,col);row.Children.Add(what);
    }
    static TextBlock Compact(string label,int size=13,Brush? ink=null,bool bold=false){
        var t=Text(label,size,ink,bold);t.Margin=new Thickness(4,0,4,0);return t;
    }
    static Brush ChangeColour(int n)=>n>0?Ink("A3E862"):n<0?Ink("FF8774"):muted;
    static string Signed(int n)=>n>0?"+"+n:n.ToString();
    static void Values(WorkshopWindow? player,StackPanel right,GearSelection selection,int? worn,Func<int,string> name,Func<int,int,FrameworkElement> icon,ResidentKit? resident){
        bool compare=selection.Page==GearPage.Compare;
        if(resident!=null && !compare){
            ResidentStats(right,resident);
            return;
        }
        var candidate=selection.Candidate;
        int[] Scores(int? item){
            if(resident==null)return player!.Totals(item);
            var person=resident.Person;
            if(item.HasValue){
                person=person with{Armour=[..person.Armour]};
                person.Armour[Array.IndexOf(residentSlots,selection.Zone)]=item.Value;
            }
            return [0,person.Protection];
        }
        var now=Scores(null);var after=Scores(candidate);
        int delta=after[0]-now[0]+after[1]-now[1];
        var heading=Line();heading.Children.Add(Text(compare?"COMPARING":"CURRENT",17,bright,true));
        if(compare){
            var score=Text(Signed(delta),17,ChangeColour(delta),true);
            score.ToolTip=resident==null?"Change in health and armour":"Change in armour";heading.Children.Add(score);
        }
        right.Children.Add(heading);
        GearTable(right,compare,worn,candidate,name,icon,now,after,baseline,resident==null?(compare?stats.Length:6):2,"equipment",resident==null?0:1);
        if(resident==null){
            right.Children.Add(player!.ProgressLine());
            if(!compare)right.Children.Add(player.Condition(now));
        }
    }

    static void ResidentStats(StackPanel right,ResidentKit kit){
        var person=kit.Person;
        right.Children.Add(Text("CURRENT",17,bright,true));
        var header=StatRow(false,-1);
        At(header,0,Compact("STAT",11,bright,true));
        StatNumber(header,1,"CURRENT",true);
        StatNumber(header,2,"BONUS",true);
        right.Children.Add(header);
        int index=0;
        void Row(string label,Image icon,string value,string? bonus=null){
            var row=StatRow(false,index++);
            var line=Line();line.Children.Add(icon);line.Children.Add(Compact(label,14));
            At(row,0,line);StatNumber(row,1,value);
            if(bonus!=null)StatNumber(row,2,bonus,false,muted);
            right.Children.Add(row);
        }
        Row("Health",StatIcon(0),$"{person.Health}/{Tenant.MaxHealth}");
        int armour=person.Protection;
        Row("Armour",StatIcon(1),armour.ToString(),armour>0?$"+{armour} equipment":null);
        Row("Friendship",Sprite("hotbar-hud",0,17),$"{kit.Hearts}/{person.HeartLimit}");
        Row("Sword training",StatIcon(8),$"{person.SwordDrills}/{Tenant.DrillLimit}");
        Row("Magic training",StatIcon(5),$"{person.SpellDrills}/{Tenant.DrillLimit}");
    }


    static Grid StatRow(bool compare,int index){
        var row=compare?TableLine(0,69,18,70,63):TableLine(0,73,118);
        row.Height=compare?22:25;
        row.Background=index<0?Ink("794F361B"):index%2==0?Ink("3E120B04"):Ink("4F301E0E");
        return row;
    }
    static void StatNumber(Grid row,int col,string label,bool header=false,Brush? colour=null){
        var n=Compact(label,header?11:14,colour??bright,header);
        n.HorizontalAlignment=HorizontalAlignment.Right;At(row,col,n);
    }
    static void GearTable(StackPanel right,bool compare,int? worn,int? candidate,Func<int,string> name,
        Func<int,int,FrameworkElement> icon,int[] now,int[] after,int[] basis,int count,string source,int firstStat=0){
        if(compare){
            var pair=new UniformGrid{Rows=1};
            foreach(bool next in new[]{false,true}){
                int? index=next?candidate:worn;
                var line=new DockPanel();
                if(index.HasValue)line.Children.Add(icon(index.Value,36));
                var box=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                box.Children.Add(Compact(next?"SELECTED":"CURRENT",11,next?gold:muted,true));
                box.Children.Add(Compact(index.HasValue?name(index.Value):"Empty",13,bright,true));
                line.Children.Add(box);
                var card=Plate(line,2);if(next)card.BorderBrush=gold;pair.Children.Add(card);
            }
            right.Children.Add(pair);
        }
        for(int i=-1;i<count;i++){
            if(i>=0 && i<firstStat)continue;
            var row=StatRow(compare,i);
            string unit=i is 3 or 7?"%":"";
            void Number(int col,string label,Brush? colour=null)=>StatNumber(row,col,label,i<0,colour);
            if(i<0){
                At(row,0,Compact("STAT",11,bright,true));Number(1,"CURRENT");
                if(compare){Number(3,"SELECTED");Number(4,"CHANGE");}else Number(2,"BONUS");
            }else{
                var stat=Line();stat.Children.Add(StatIcon(i));stat.Children.Add(Compact(stats[i],14));
                At(row,0,stat);Number(1,now[i]+unit);
                if(compare){
                    int change=after[i]-now[i];var ink=ChangeColour(i==6?-change:change);
                    At(row,2,Compact("›",14,muted));Number(3,after[i]+unit,change==0?bright:ink);
                    Number(4,Signed(change)+unit,ink);
                }else if(now[i]!=basis[i])Number(2,Signed(now[i]-basis[i])+unit+" "+source,muted);
            }
            right.Children.Add(row);
        }
    }

    static void ZoneGroup(StackPanel list,string title){
        var header=Text(title,12,gold,true);header.Background=Ink("634E381D");
        header.Margin=new Thickness(3,1,0,1);list.Children.Add(header);
    }
    sealed partial class SlotDrag
    {
        internal void GearTarget(FrameworkElement target,bool stow=false)=>
            DropOn(target,value=>value is GearDrag move && move.Worn==stow?move.Apply:null);
        internal void GearAction(Button button,bool worn,Action apply){
            DoubleAction(button,apply);
            DragFrom(button,new GearDrag(worn,apply));
        }
        internal Button ZoneButton(FrameworkElement icon,string name,int count,bool selected,bool covered,Action choose){
            var row=new DockPanel();
            var n=Text(count.ToString(),12,gold,true);
            n.Margin=new Thickness(0);n.HorizontalAlignment=HorizontalAlignment.Center;
            var badge=new Border{Child=n,Background=selected?chosen:sectionLeather,Width=26,Height=18,
                BorderBrush=selected?gold:wornEdge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4)};
            DockPanel.SetDock(badge,Dock.Right);row.Children.Add(badge);row.Children.Add(icon);
            var txt=Text(name,14,covered?muted:bright);
            txt.Margin=new Thickness(4,0,0,0);row.Children.Add(txt);
            var select=Small("",choose,selected);
            select.Padding=new Thickness(4,0,4,0);select.MinHeight=23;
            select.Margin=new Thickness(0,0,0,1);
            select.Content=row;select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            select.ToolTip=name+" · "+count+" available";
            if(selected)GearTarget(select);
            return select;
        }
        // The current slot owns the worn item. Only alternatives belong in the list
        // so switching tabs cannot move a row between the two clicks of a double-click.
        internal Button WornChoice(FrameworkElement icon,string full,Action choose,Action stow){
            var button=Pick(icon,choose);
            button.Padding=new Thickness(0);button.Margin=new Thickness(0);
            button.ToolTip=full+" · Worn · Double-click to stow";
            AutomationProperties.SetName(button,full+", worn");
            GearAction(button,true,stow);
            return button;
        }
    }
    static Button GearChoice(FrameworkElement icon,string name,string full,bool selected,Action choose){
        var choice=new DockPanel();
        icon.Margin=new Thickness(1,0,7,0);
        choice.Children.Add(icon);
        choice.Children.Add(Compact(name,14,selected?gold:bright));
        var button=Pick(choice,choose,selected);
        button.Padding=new Thickness(4,1,4,1);button.Margin=new Thickness(2,1,2,1);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.ToolTip=full+" · Click to compare · Double-click to wear";
        AutomationProperties.SetName(button,full+", available");
        return button;
    }
    static UniformGrid BottomTabs(DockPanel middle){
        var tabs=new UniformGrid{Rows=1};
        DockPanel.SetDock(tabs,Dock.Bottom);middle.Children.Add(tabs);
        return tabs;
    }
    static Button PanelTab(FrameworkElement icon,string name,bool selected,Action select,bool compact=false){
        var label=Line();
        label.Children.Add(icon);
        var title=Compact(name,compact?13:14,bright,true);
        if(compact)title.Margin=new Thickness(2,0,0,0);
        label.Children.Add(title);
        var tab=Pick(label,()=>{if(!selected)select();},selected);
        tab.Padding=new Thickness(3,2,3,2);
        AutomationProperties.SetName(tab,name);
        return tab;
    }
    static void EquipmentTabs(DockPanel middle,GearPage activePage,bool canCompare,Action<GearPage> switchTo){
        var tabs=BottomTabs(middle);
        foreach(var page in Enum.GetValues<GearPage>()){
            var icon=Sprite("common-actions",page switch{GearPage.Gear=>5,GearPage.Stats=>2,_=>3},18);
            var tab=PanelTab(icon,page.ToString(),activePage==page,()=>switchTo(page));
            tab.IsEnabled=page!=GearPage.Compare || canCompare;
            if(!tab.IsEnabled){
                tab.ToolTip="Choose another item on the right";
                ToolTipService.SetShowOnDisabled(tab,true);
            }
            tabs.Children.Add(tab);
        }
    }

    sealed record SavedOutfit(string[] Off,string[] Muted,int Coat,int Dye,TailStyle Tail);
    string SetFile=>NeonSeat?"Neon.outfit.json":"Explorer.outfit.json";
    static void ResidentOutfits(DockPanel title,string directory,Gameplay.Tenant person,Action<bool> saved,Action<int[],int> wear){
        string key=$"resident-{person.Identity:N}.outfit.json";
        var savedSet=LoadLocal<int[]>(directory,key);
        int tint=0;
        if(savedSet?.Length==residentSlots.Length+1){
            tint=Math.Clamp(savedSet[^1],0,3);savedSet=savedSet[..^1];
        }
        if(savedSet?.Length!=residentSlots.Length || savedSet.Where((item,slot)=>!person.AllowsFitting(slot,item)).Any())savedSet=null;
        var saveSet=PictureButton(Sprite("common-actions",6,23),"Save current",()=>
            saved(SaveLocal(directory,key,(int[])[..person.Armour,person.Dye])));
        OutfitControls(title,saveSet,Enumerable.Repeat(-1,residentSlots.Length).ToArray(),savedSet,"Saved",
            set=>wear(set,set==savedSet?tint:0));
    }
    void SetActions(DockPanel title,Resident? resident){
        if(resident!=null){
            if(!resident.Town.ManagedBy(Seat))return;
            ResidentOutfits(title,saveDirectory,resident.Person,ok=>{
                if(ok)Rebuild();
                Notice(ok?"Outfit saved":"Could not save changes");
            },(set,tint)=>{
                if(!Land.FitOutfit(resident.Town,resident.Person,set,tint,Seat))return;
                residentGear=new();Changed();Rebuild();
            });
            return;
        }
        var stored=LoadLocal<SavedOutfit>(SetFile);
        bool saved=stored is {Off:not null,Muted:not null,Coat:>=0,Dye:>=0 and <4} &&
            stored.Coat<coats.Length && Enum.IsDefined(stored.Tail);
        var starter=new SavedOutfit(Explorer.Outfit.Where(p=>!p.Default).Select(p=>p.Id).ToArray(),[],0,0,TailStyle.Fox);
        var save=PictureButton(Sprite("common-actions",6,23),"Save current",()=>{
            if(SaveLocal(SetFile,new SavedOutfit(hidden.ToArray(),settings.Muted.ToArray(),settings.Coat,settings.Dye,settings.Tail))){
                Rebuild();Notice("Outfit saved");
            }
        });
        OutfitControls(title,save,starter,saved?stored:null,NeonSeat?"Neon":"Explorer",selected=>{
            var next=settings.Copy();next.Muted=new(selected.Muted);
            next.Coat=selected.Coat;next.Dye=selected.Dye;next.Tail=selected.Tail;
            if(StoreSettings(next) && SaveLocal(LookFile,selected.Off)){
                hidden.Clear();hidden.UnionWith(selected.Off);candidate=null;
                gearPage=GearPage.Gear;walking=false;Rebuild();
            }
        });
    }
    static void OutfitControls<T>(DockPanel title,Button save,T starter,T? stored,string savedName,Action<T> apply) where T:class{
        bool saved=stored!=null;
        var popup=new Popup{Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
        var preset=Small("",()=>popup.IsOpen=true);
        popup.PlacementTarget=preset;
        var menu=new StackPanel{MinWidth=134};
        var selected=saved?stored!:starter;
        void Choose(string label,T set){
            preset.Content=label+"   ▾";selected=set;popup.IsOpen=false;
        }
        Choose(saved?savedName:"Starter",selected);
        if(saved)menu.Children.Add(Pick(savedName,()=>Choose(savedName,stored!)));
        menu.Children.Add(Pick("Starter",()=>Choose("Starter",starter)));
        popup.Child=Plate(menu,2);
        preset.Unloaded+=(_,_)=>popup.IsOpen=false;
        preset.ToolTip="Choose an outfit";
        AutomationProperties.SetName(preset,"Outfit preset");
        var wear=Small("Wear set",()=>apply(selected));
        foreach(var b in new[]{save,wear,preset}){DockPanel.SetDock(b,Dock.Right);title.Children.Add(b);}
    }
}
