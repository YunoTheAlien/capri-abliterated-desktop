using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    void BoundaryOptions(StackPanel detail,Tile item,Tile bench=Tile.Air){
        var player=Walker;
        bool crafting=bench!=Tile.Air,wood=bench==Tile.JoinerBench;
        var current=player.Yard.For(item);
        if(BoundaryParts.Hidden(BoundaryParts.Materials[current.Material]))current=current with{Material="siltstone"};
        if(crafting && BoundaryParts.Materials[current.Material].Wood!=wood)
            current=current with{Material=wood?"oak":"siltstone"};
        var materials=BoundaryParts.Materials.Values.Where(m=>!BoundaryParts.Hidden(m) && BoundaryParts.Allows(item,m) && (!crafting || m.Wood==wood))
            .OrderByDescending(m=>m.Wood).ThenBy(m=>m.Name).ToArray();
        var preview=new ContentControl();
        var bill=new StackPanel();
        if(crafting){
            var head=new DockPanel();
            head.Children.Add(preview);
            head.Children.Add(Compact(Label(item),16,bright,true));
            detail.Children.Add(head);
        }
        var metals=BoundaryParts.Metals.Keys.ToArray();
        bool canTrim=item is Tile.StoneWall or Tile.BuildingStairs or Tile.BuildingSlab or Tile.LargeBricks;
        ComboBox Menu(string name,string[] rows,int selected){
            var menu=new ComboBox{Style=(Style)Resources["BoundaryPicker"],ItemsSource=rows,SelectedIndex=selected,ToolTip=name,MaxDropDownHeight=260,
                FontSize=13,Margin=new Thickness(0,3,0,0),IsTextSearchEnabled=true};
            System.Windows.Automation.AutomationProperties.SetName(menu,name);
            detail.Children.Add(menu);return menu;
        }
        var family=Menu("Material",materials.Select(m=>m.Name).ToArray(),Array.FindIndex(materials,m=>m.Id==current.Material));
        var finishes=metals.Select(m=>char.ToUpperInvariant(m[0])+m[1..]).ToArray();
        int metal=Array.IndexOf(metals,current.Metal);
        var finish=canTrim?Menu("Trim",["Plain",..finishes.Select(f=>f+" trim")],current.Inlay?metal+1:0):
            Menu("Metal",finishes,metal);
        var widths=item==Tile.Gate?Menu("Opening width",["1 block","2 blocks","3 blocks","4 blocks"],player.Yard.Width-1):null;
        var height=item==Tile.Fence?Menu("Fence height",["Single","2 blocks"],player.Yard.Tall?1:0):null;
        var panel=widths==null?null:Menu("Gate style",["Bars","Stone panels","Plain stone"],player.Yard.Panel?(player.Yard.Plain?2:1):0);
        void Sync(){
            var mat=materials[family.SelectedIndex];
            if(height!=null)height.Visibility=mat.Wood?Visibility.Collapsed:Visibility.Visible;
            if(panel!=null)panel.Visibility=mat.Wood?Visibility.Collapsed:Visibility.Visible;
            finish.Visibility=mat.Wood || panel?.SelectedIndex==2?Visibility.Collapsed:Visibility.Visible;
            int selectedMetal=finish.SelectedIndex-(canTrim?1:0);
            var next=new BoundaryChoice(mat.Id,selectedMetal<0?player.Yard.Metal:metals[selectedMetal],widths==null?player.Yard.Width:widths.SelectedIndex+1,
                panel==null?player.Yard.Panel:panel.SelectedIndex!=0,panel==null?player.Yard.Plain:panel.SelectedIndex==2,
                height==null?player.Yard.Tall:height.SelectedIndex==1,canTrim?selectedMetal>=0:player.Yard.Inlay);
            if(next!=player.Yard){player.Yard=next;Changed();}
            if(!crafting)return;
            preview.Content=LandView.PartPreview(item,next,78);
            var recipe=ExplorerState.BuildingRecipe(bench,item,next)!;
            var stock=player.Supplies(Land,true,chestsFirst);
            bill.Children.Clear();
            RecipeCaption(bill,"REQUIRED");
            foreach(var cost in recipe.Parts){
                var raw=cost.Choices[0];int have=stock.Available(cost);
                bill.Children.Add(RequiredRow(ItemArt(raw,33),Label(raw),$"{have} / {cost.Count}",have>=cost.Count));
            }
            var craft=OptionButton($"Craft {recipe.Output}   ·   In bag across all finishes {player.Bag.GetValueOrDefault(item)}",()=>{
                if(player.MakeBuildingPart(Land,item,next,chestsFirst)){
                    Changed();DrawBelt();CraftPanel();
                }else Notice("Check your materials and station");
            },true);
            craft.IsEnabled=stock.Capacity(item,recipe)>0;
            System.Windows.Automation.AutomationProperties.SetName(craft,"Make building part");
            bill.Children.Add(craft);
        }
        Sync();
        family.SelectionChanged+=(_,_)=>Sync();
        finish.SelectionChanged+=(_,_)=>Sync();
        if(widths!=null)widths.SelectionChanged+=(_,_)=>Sync();
        if(height!=null)height.SelectionChanged+=(_,_)=>Sync();
        if(panel!=null)panel.SelectionChanged+=(_,_)=>Sync();
        if(crafting){detail.Children.Add(bill);return;}
        var guide=Text(item switch{
            Tile.Gate=>"Place the left post. Use the gate to swing it.",
            Tile.BuildingStairs=>"Face uphill. Place underneath a block for inverted stairs.",
            Tile.BuildingSlab=>"Place underneath a block for an upper slab.",
            Tile.Fence or Tile.StoneWall=>"Joins adjacent posts and solid blocks.",
            Tile.TimberLog=>"Vertical log with exposed end grain.",
            Tile.TimberBoards=>"Choose a wood for the planks.",
            _=>"Choose plain bricks or inset metal bands."
        },12,muted);
        guide.TextWrapping=TextWrapping.Wrap;detail.Children.Add(guide);
        detail.Children.Add(OptionButton("Equip",()=>{player.Equip(item);pending=null;Changed();OutdoorStorage();},true));
    }
}
