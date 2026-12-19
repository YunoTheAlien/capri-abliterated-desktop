using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly bool practice;
    Cell practiceBench;
    static readonly Tile[] featured=[
        CopperIngot,Etchant,BlankBoard,EtchedBoard,SandMould,HotCrucible,WoodWheel,WoodGear,IronGear,CastGear,
        IronBlade,IronSword,GraphicsCard,Motherboard,ComputerCase,IronPickHead,
        IronPick,IronChisel,Tongs,Planks,Clutch,SwordGrip,ChiselBlank
    ];
    internal static readonly Tile[] PracticeItems=featured.Concat(ExplorerState.Recipes.Keys
        .Where(t=>!ExplorerState.Plans.Contains(t)).OrderBy(Label)).Distinct().ToArray();

    void PreparePractice(){
        var at=Cell.At(Walker.Feet);
        Walker.Feet=at.Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Pitch=-.69f;Walker.Yaw=0;
        for(int x=-3;x<=3;x++)for(int z=-4;z<=1;z++){
            Land.Set(at+new Cell(x,-1,z),Grass);
            for(int y=0;y<4;y++)Land.Set(at+new Cell(x,y,z),Air);
        }
        practiceBench=at+new Cell(0,0,-2);
        Land.Set(practiceBench,Spot);
        panel=PanelId.Craft;
        SelectRecipe(CopperIngot);
    }

    static Tile PracticeStation(Tile item)=>item!=BlankBoard && ExplorerState.AnvilPart(item)?Anvil:ExplorerState.Recipes[item].Station;

    // Supply just this run. Replacing the practice pack also drops the previous
    // run's fitted-part history. Use the same recipe, equipment and payment code.
    internal void StartPractice(Tile item,int count){
        if(!practice || ActiveWork!=null || !State.Focused || !PracticeItems.Contains(item) ||
           count is <1 or >CraftWork.ManualLimit)return;
        var recipe=ExplorerState.Recipes[item];
        Walker.Feet=(practiceBench+new Cell(0,0,2)).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Pitch=item==Etchant?-.53f:-.69f;Walker.Yaw=0;
        Walker.Bag=[];Array.Clear(Walker.Slots);Walker.Selected=9;Walker.SelectPage(0);
        foreach(var page in Walker.ExtraSlots)Array.Clear(page);
        foreach(var tool in recipe.Tools)Walker.Give(tool);
        foreach(var part in recipe.Parts)Walker.Give(part.Choices[0],part.Count*count);
        var side=practiceBench+new Cell(1,0,0);
        Land.Set(practiceBench,Air);Land.Set(side,Air);
        var left=practiceBench+new Cell(-1,0,0);
        Land.Set(left,Air);
        if(item==Etchant){
            // An entire board run from the first ingredient. The table is
            // reused for the blank, then the two adjoining stations take over.
            Walker.Give(Glass,count);Walker.Give(CopperWire,4*count);
            Walker.Give(MagiChip,2*count);Walker.Give(SolderIron);
            Land.Set(left,EtchingTank);Land.Set(side,SolderBench);

        }
        if(item==HotCrucible)Walker.Give(Tongs);
        if(item==SandMould){
            Land.Set(side,Forge);Walker.Give(WoodGear);Walker.Give(Tongs);
            Walker.Give(IronIngot,count);Walker.Give(Crucible);
        }
        if(recipe.Station==Air){
            if(!Walker.Make(Land,item,count))return;
            Walker.Equip(item);
        }else{
            Land.Set(practiceBench,PracticeStation(item));
            if(!Walker.CraftAt(Land,item,count)){Notice("Cannot start "+Label(item));return;}
            if(item==HotCrucible)Walker.Equip(Tongs);
        }
        Keyboard.ClearFocus();down.Clear();product=item;quantity=count;
        Send(ActionId.Resume);Rebuild();
        if(PracticeNext(item) is string guide)Notice(guide);
    }

    bool PracticeStep(Tile station,out string? message){
        message=null;
        var next=(product,station) switch{
            (Etchant,Table)=>BlankBoard,(Etchant,EtchingTank)=>EtchedBoard,
            (Etchant,SolderBench)=>Motherboard,(SandMould,Forge)=>HotCrucible,_=>Air
        };
        if(next==Air)return false;
        if(!Walker.CraftAt(Land,next,next==HotCrucible?1:quantity)){
            message="Missing materials for "+Label(next);return true;
        }
        if(next==HotCrucible)Walker.Equip(Tongs);
        else message=PracticeNext(next)??Label(next)+" in pack";
        return true;
    }

    string? PracticeNext(Tile finished){
        if(product==SandMould && finished==SandMould)return "Place mould on left · Press wooden gear · Forge on right";
        if(product!=Etchant)return null;
        switch(finished){
            case Etchant:
                return "Right-click the work table for a blank";
            case BlankBoard:
                Walker.Equip(BlankBoard);return "Take the blank to the tank on the left";
            case EtchedBoard:
                Walker.Equip(EtchedBoard);return "Take the PCB to the soldering bench on the right";
            default:return null;
        }
    }

    void BackToPractice(){
        down.Clear();StopWork();remaining=0;jobItem=Air;
        Send(ActionId.Home);Rebuild();
    }

    bool PracticeKey(Key code,bool repeat){
        if(!State.Focused)return false;
        if(State.Page==BlockPlacer.Gameplay.Page.Play){
            if(code==Key.Escape){if(!repeat)BackToPractice();return true;}
            return OutdoorKey(code);
        }
        if(Keyboard.FocusedElement is TextBox input){
            if(code==Key.Escape){input.Clear();Keyboard.ClearFocus();return true;}
            if(code!=Key.Enter)return false;
        }
        if(repeat)return true;
        if(code==Key.Escape)Close();
        else if(code==Key.Enter && PracticeMatches().Contains(product))StartPractice(product,quantity);
        else return false;
        return true;
    }

    IEnumerable<Tile> PracticeMatches()=>PracticeItems.Where(t=>(filter==0 || GroupOf(t)==filter)
        && Label(t).Contains(query.Trim(),StringComparison.OrdinalIgnoreCase));

    void PracticeMenu(){
        var body=new StackPanel{Width=670};
        var head=new DockPanel{Margin=new Thickness(4,0,4,6)};
        var close=PictureButton(Sprite("common-actions",7,19),"Close",Close);
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var unlimited=Compact("Unlimited supplies",14,gold,true);
        DockPanel.SetDock(unlimited,Dock.Right);head.Children.Add(unlimited);
        head.Children.Add(Text("CRAFTING PRACTICE",18,bright,true));body.Children.Add(head);
        var (left,right)=StationColumns(body);
        var (finder,search,hint)=RecipeSearch(query);
        DockPanel.SetDock(finder,Dock.Top);left.Children.Add(finder);
        var tabs=new UniformGrid{Rows=1};
        DockPanel.SetDock(tabs,Dock.Top);left.Children.Add(tabs);
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroll.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
        left.Children.Add(scroll);
        scroll.ScrollChanged+=(_,_)=>{if(scroll.IsLoaded)offset=scroll.VerticalOffset;};
        void Details(){
            right.Children.Clear();
            var recipe=ExplorerState.Recipes[product];
            string task=recipe.Station==Air?"Place":recipe.Station==Forge && PracticeStation(product)==Forge?"Heat":"Craft";
            RecipePreview(right,Label(product),(quantity*recipe.Output).ToString(),BuildArt(product,81),
                UseOf(product),("Station",StationName(PracticeStation(product))),
                ("Action",task),("Batch",quantity.ToString()));
            RecipeCaption(right,"SUPPLIED");
            var parts=new StackPanel();
            foreach(var tool in recipe.Tools)parts.Children.Add(Plate(ReusableTool(ItemArt(tool,32),Label(tool),1),1));
            foreach(var part in recipe.Parts){
                var kind=part.Choices[0];
                parts.Children.Add(Plate(RequiredRow(ItemArt(kind,32),Label(kind),"× "+(part.Count*quantity),true),1));
            }
            var items=new ScrollViewer{Height=137,Content=parts,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            items.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
            right.Children.Add(items);
            int limit=product==HotCrucible?1:CraftWork.ManualLimit;
            var controls=TableLine(40,40,0,40,40,110);
            void Adjust(int column,string label,int n,Geometry icon){
                var art=new System.Windows.Shapes.Path{Data=icon,Fill=gold,Width=17,Height=16,Stretch=Stretch.Uniform,
                    RenderTransformOrigin=new Point(.5,.5)};
                if(column==4)art.RenderTransform=new ScaleTransform(-1,1);
                var b=CraftControl(art,label,label,()=>{quantity=n;Details();});
                b.IsEnabled=n>=1 && n<=limit && n!=quantity;At(controls,column,b);
            }
            Adjust(0,"Minimum",1,Studio.jumpShape);Adjust(1,"Decrease",quantity-1,minusShape);
            var value=Compact(quantity.ToString(),16,bright,true);
            value.HorizontalAlignment=HorizontalAlignment.Center;At(controls,2,value);
            Adjust(3,"Increase",quantity+1,plusShape);Adjust(4,"Maximum",limit,Studio.jumpShape);
            var craft=CraftControl(ItemArt(BuilderHammer,25),"Craft "+quantity,"Craft  ·  Enter",()=>StartPractice(product,quantity));
            craft.BorderBrush=gold;At(controls,5,craft);right.Children.Add(controls);
            RecipeCaption(right,"CONTROLS");
            right.Children.Add(Text(product==Etchant?"Acid → blank → tank on left → soldering bench on right":
                product==SandMould?"Make the mould · Press the gear · Use the forge on the right":"Enter to craft   ·   Esc for recipes",13,muted));
        }
        void Refresh(bool reset){
            var target=reset?0:offset;
            hint.Visibility=query.Length==0?Visibility.Visible:Visibility.Hidden;
            tabs.Children.Clear();list.Children.Clear();right.Children.Clear();
            RecipeFilters(tabs,filter,n=>{filter=n;Refresh(true);});
            var choices=PracticeMatches().ToArray();
            if(choices.Length==0){list.Children.Add(Text("No matching recipes",14,muted));return;}
            if(!choices.Contains(product))SelectRecipe(choices[0]);
            foreach(var item in choices){
                var station=PracticeStation(item);
                string name=station switch{Spot=>"Spot",Table=>"Table",SolderBench=>"Solder",_=>StationName(station)};
                var row=RecipeButton(BuildArt(item,34),Label(item),Compact(name,12,muted),item==product,
                    ()=>{SelectRecipe(item);Refresh(false);});
                AutomationProperties.SetName(row,Label(item)+", recipe");
                list.Children.Add(row);
            }
            scroll.ScrollToVerticalOffset(target);
            Details();
        }
        search.TextChanged+=(_,_)=>{query=search.Text;Refresh(true);};
        Refresh(false);FitPanel(body);
    }
}
