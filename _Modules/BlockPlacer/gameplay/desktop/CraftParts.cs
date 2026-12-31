using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool showingParts;
    int partIndex,partFilter;
    bool partExpanded;
    string partQuery="";
    readonly Dictionary<int,Tile> selectedParts=[];
    void ChooseMaterial(int index,Tile kind){
        if(kind!=Air && index<ExplorerState.Recipes[product].Parts.Length && ExplorerState.Recipes[product].Parts[index].Addition==kind)return;
        if(CapacityRack.IsRack(selectedParts.GetValueOrDefault(0)))selectedParts.Clear();
        if(kind==Air)selectedParts.Remove(index);
        else selectedParts[index]=kind;
        CraftPanel();
    }
    void PartTarget(FrameworkElement target,int index){
        DropOn(target,value=>{
            if(CapacityRack.IsRack(selectedParts.GetValueOrDefault(0)))return null;
            var slot=ExplorerState.Recipes[product].Parts[index];
            if(value is MaterialDrag option && option.Part==index)return ()=>ChooseMaterial(index,option.Kind);
            if(value is SlotItem {Carried:true} source && slot.Addition!=source.Kind && slot.Choices.Contains(source.Kind))
                return ()=>ChooseMaterial(index,source.Kind);
            return null;
        });
    }
    void SelectRecipe(Tile item){
        if(item!=product){
            selectedParts.Clear();partQuery="";partFilter=0;partExpanded=true;
            partIndex=Math.Max(0,Array.FindIndex(ExplorerState.Recipes[item].Parts,p=>p.Choices.Length>1));
        }
        product=item;quantity=1;
    }
    internal static FrameworkElement ModeLabel(bool parts){
        var row=Line();
        var label=Compact(parts?"PARTS":"CRAFT",16,bright,true);
        label.Width=55;row.Children.Add(label);
        row.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M1,4 H13 V0 L20,5.5 13,11 V7 H1 Z M19,14 H7 V10 L0,15.5 7,21 V17 H19 Z"),
            Fill=gold,Width=17,Height=17,Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(1,0,4,0)
        });
        return row;
    }
    static Button CraftControl(FrameworkElement visual,string name,string hint,Action action){
        var button=Pick(visual,action);
        button.Padding=new Thickness(2,0,2,0);button.Margin=new Thickness(3,1,3,2);
        button.ToolTip=hint;
        ToolTipService.SetInitialShowDelay(button,240);
        ToolTipService.SetShowOnDisabled(button,true);
        AutomationProperties.SetName(button,name+", "+hint);
        return button;
    }

    static string SlotTitle(Tile material)=>material switch{
        IronGear=>"Gear",Fibre=>"Binding",Glass=>"Flux",
        SoulSpice=>"Spice",RawMeat=>"Meat",Perch=>"Fish",Berries=>"Produce",CrystalApple=>"Infused crop",
        FlintPickHead or FlintAxeHead or Flint or IronIngot=>"Head",Stick=>"Handle",Bark=>"Binding",Log=>"Timber",Planks=>"Fuel",Sand=>"Glass mix",_=>Label(material)
    };
    string PartName(ExplorerState.Ingredient slot){
        if(slot.Heat)return "Fuel";
        var material=slot.Choices[0];
        return (product,material) switch{
            _ when slot.Choices.Length>1 && slot.Choices.All(t=>Items.Has(t,"organic_waste"))=>"Organic waste",
            (Spear,FlintPoint)=>"Point",
            (WateringCan,StandingBucket)=>"Vessel",(WateringCan,CopperIngot)=>"Spout",
            (StandingBucket or RainBarrel,Planks)=>"Staves",
            (Hoe,FlintHoeHead) or (Shovel,IronShovelHead) or (IronPick,IronPickHead)=>"Head",(IronPickHead,IronIngot)=>"Head blank",
            (IronBlade,IronIngot)=>"Blade blank",(SwordGuard,IronIngot)=>"Guard blank",
            (Pommel,IronIngot)=>"Weight",(SwordGrip,Stick)=>"Core",
            (IronSword,IronBlade)=>"Blade",(IronSword,SwordGrip)=>"Grip",
            (IronGear,IronIngot)=>"Gear blank",(MetalPlate,Steel)=>"Plate blank",
            (CopperWire,CopperIngot)=>"Wire stock",(Rivets,IronIngot)=>"Rivet stock",
            (BlankBoard,Glass)=>"Board",(BlankBoard,CopperWire)=>"Copper",(EtchedBoard,Etchant)=>"Acid",
            (BuilderHammer,Pebble)=>"Head",(SolderIron,CopperIngot)=>"Tip",(ChiselBlank,Sand) or (GearCasting,Sand)=>"Mould",
            _ when GroupOf(product)==1 || slot.Choices.Length>1=>SlotTitle(material),
            _=>Label(material)
        };
    }
    // Locked: every crafting station uses the Work Table tree. See chapter 60, Locked Parts tree.
    void PartsList(DockPanel left,StackPanel right,Tile surface,ExplorerState.Sources stock){
        bool upgrade=CapacityRack.IsRack(selectedParts.GetValueOrDefault(0));
        var slots=upgrade?ExplorerState.AtStation(surface,product,selectedParts).Parts:ExplorerState.Recipes[product].Parts;
        partIndex=Math.Clamp(partIndex,0,Math.Max(0,slots.Length-1));
        var (finder,search,hint)=RecipeSearch(partQuery,"Search parts");
        var filters=new UniformGrid{Rows=1};
        foreach(var e in new FrameworkElement[]{finder,filters}){
            DockPanel.SetDock(e,Dock.Top);left.Children.Add(e);
        }
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroll.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
        left.Children.Add(scroll);
        void Refresh(bool filtering=false){
            hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            var term=partQuery.Trim();
            filters.Children.Clear();list.Children.Clear();
            scroll.ScrollToTop();
            RecipeFilters(filters,partFilter,g=>{partFilter=g;Refresh(true);});
            var names=slots.Select(PartName).ToArray();
            bool Contains(string s)=>s.Contains(term,StringComparison.OrdinalIgnoreCase);
            var matches=slots.Select((s,i)=>s.Choices.Where(t=>t!=s.Addition && (partFilter==0 || GroupOf(t)==partFilter)
                && (Contains(names[i]) || Contains(Label(t)))).ToArray()).ToArray();
            // A filter can reveal another branch but never chooses its material.
            int first=Array.FindIndex(matches,m=>m.Length>0);
            if(first>=0 && matches[partIndex].Length==0)partIndex=first;
            if(filtering)partExpanded=true;
            right.Children.Clear();RecipeDetails(right,surface,stock);
            if(first<0){list.Children.Add(Text("No matching parts",14,muted));return;}
            for(int i=0;i<slots.Length;i++){
                if(matches[i].Length==0)continue;
                int slot=i;
                bool open=partIndex==slot && partExpanded;
                var material=selectedParts.GetValueOrDefault(slot,stock.First(slots[slot]));
                var branch=TreeBranch(names[i],ItemArt(material,26),open,false,open,()=>{
                    partIndex=slot;partExpanded=!open;Refresh();
                });
                branch.Height=30;branch.Margin=new Thickness(1,1,1,1);
                branch.Padding=new Thickness(3,0,3,0);
                AutomationProperties.SetName(branch,names[i]+", part slot, "+(open?"expanded":"collapsed"));
                PartTarget(branch,slot);
                list.Children.Add(branch);
                if(!open)continue;
                if(slots[i].Choices.Length>1 && Contains(names[i]) && partFilter==0)Choice(Air);
                foreach(var kind in matches[i])Choice(kind);
            }
        }
        search.TextChanged+=(_,_)=>{partQuery=search.Text;Refresh(true);};
        Refresh();

        void Choice(Tile kind){
            var cost=slots[partIndex];
            int need=cost.Count*quantity;
            var chosenMaterial=selectedParts.GetValueOrDefault(partIndex);
            bool auto=kind==Air;
            var option=auto?cost:cost with{Choices=[kind]};
            int have=stock.Available(option),pack=stock.Carried(option);
            string title=auto?"Auto":Label(kind);
            bool current=chosenMaterial==kind || cost.Choices.Length==1;
            var row=TableLine(42,0,34);
            bool dense=cost.Choices.Length>=4;
            if(auto){
                // Show the ingredients together. The bag and chest only mean source order.
                var mix=new Grid{Height=dense?22:34};
                for(int i=0;i<cost.Choices.Length;i++){
                    var sample=ItemArt(cost.Choices[i],dense?18:27);
                    int dy=dense?2:5;
                    sample.RenderTransform=new TranslateTransform((i-(cost.Choices.Length-1)*.5)*8,i%2==0?-dy:dy);
                    mix.Children.Add(sample);
                }
                At(row,0,mix);
            }else At(row,0,ItemArt(kind,dense?30:34));
            var description=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            description.Children.Add(Compact(title,14,current?gold:bright,true));
            string origin=auto?"Any compatible mix":have==0?WhereFound(kind):
                have==pack?$"{pack} in pack":$"{pack} pack · {have-pack} chest";
            if(origin=="")origin=ExplorerState.Recipes.TryGetValue(kind,out var r)?StationName(r.Station):"Missing";
            if(!auto && cost.Heat)origin=$"{Fuel.Value(kind)} per piece · {have} firings";
            if(!auto && partIndex==0 && ExplorerState.Recipes[product].Yields is { } yields)
                origin=$"Makes {yields[kind]}  ·  {origin}";
            if(!auto || !dense)description.Children.Add(Compact(origin,12,muted));
            At(row,1,description);
            var count=Compact(have.ToString(),14,ChangeColour(have>=need?1:-1),true);
            count.HorizontalAlignment=HorizontalAlignment.Right;At(row,2,count);
            int index=partIndex;
            var choice=Pick(row,()=>{if(!upgrade)ChooseMaterial(index,kind);},current);
            DragFrom(choice,new MaterialDrag(index,kind));
            choice.ToolTip=auto?"Allow mixed materials":$"{title} only   ·   Need {need}";
            if(ToolStats.Modular(product)){
                var preview=new Dictionary<int,Tile>(selectedParts);
                if(auto)preview.Remove(index);else preview[index]=kind;
                var recipe=ExplorerState.AtStation(surface,product,preview);
                if(ExplorerState.PreviewTool(product,recipe,stock) is {} stats)
                    choice.ToolTip+=$"\nStrike   {stats.StrikeMs} ms\nDurability   {stats.Remaining} / {stats.Maximum}";
            }
            choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            choice.Padding=new Thickness(2,1,2,1);choice.Margin=new Thickness(14,1,1,1);
            if(dense){
                choice.Padding=new Thickness(2,0,2,0);
                choice.Margin=new Thickness(14,0,1,1);
            }
            AutomationProperties.SetName(choice,title+", material"+(current?", selected":""));
            list.Children.Add(choice);
        }
    }
}
