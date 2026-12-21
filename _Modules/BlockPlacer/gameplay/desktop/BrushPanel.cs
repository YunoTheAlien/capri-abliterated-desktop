using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool brushing,selectFleck;
    BrushShape brushShape;
    int brushHeight=1,brushMix=25;
    Tile brushMain=Flagstone,brushSecond=Cobble;
    Cell? brushStart,brushHover;
    Valley.BrushStroke? sketch;
    readonly Valley.BrushStroke?[] previousBrush=new Valley.BrushStroke?[2];

    void BrushChoices(WrapPanel items,DockPanel details){
        items.Children.Clear();details.Children.Clear();
        void Refresh()=>BrushChoices(items,details);
        var tools=new StackPanel{Width=342};
        items.Children.Add(tools);
        var shapes=new UniformGrid{Columns=3};
        foreach(var (kind,icon) in new[]{(BrushShape.Platform,Planks),(BrushShape.Walls,Brick),(BrushShape.Oval,Grass),
            (BrushShape.Ring,Cobble),(BrushShape.Steps,DecorOakStairs),(BrushShape.Paint,DirtPath)}){
            var button=VillageButton(kind.ToString(),()=>{brushShape=kind;Refresh();},kind==brushShape,ItemArt(icon,21));
            AutomationProperties.SetName(button,kind+" shape");shapes.Children.Add(button);
        }
        tools.Children.Add(shapes);
        tools.Children.Add(SectionBand(selectFleck?"SECOND MATERIAL":"MAIN MATERIAL","Select a block"));
        var blocks=new WrapPanel();
        foreach(var t in Enum.GetValues<Tile>().Where(Valley.BrushMaterial)
            .Where(t=>Label(t).Contains(blueprintQuery.Trim(),StringComparison.OrdinalIgnoreCase))){
            var button=OptionButton(ItemArt(t,37),()=>{
                if(selectFleck)brushSecond=t;else brushMain=t;Refresh();
            },t==(selectFleck?brushSecond:brushMain));
            button.Width=51;button.Height=48;button.Padding=new Thickness(2);button.Margin=new Thickness(2);
            button.ToolTip=Label(t);AutomationProperties.SetName(button,"Brush "+Label(t));
            blocks.Children.Add(button);
        }
        if(blocks.Children.Count==0)blocks.Children.Add(Text("No matching materials",14,muted));
        tools.Children.Add(blocks);
        var apply=VillageButton("Mark corners",()=>{
            StartPlacement();
            brushing=true;OutdoorAim();
        },true,ItemArt(BuilderHammer,21));
        DockPanel.SetDock(apply,Dock.Bottom);details.Children.Add(apply);
        if(previousBrush[Seat] is {} last && Land.CanUndoStroke(last,Walker)){
            var undo=VillageButton("Undo last brush",()=>{
                if(Land.ApplyStroke(last,journey!.Players,Seat,true) is {} problem){Notice(problem);return;}
                previousBrush[Seat]=null;mapKey=null;Changed();Navigate(ActionId.Resume);Notice("Brush undone");
            });
            DockPanel.SetDock(undo,Dock.Bottom);details.Children.Add(undo);
        }
        var side=new StackPanel();details.Children.Add(side);
        side.Children.Add(SectionBand("BRUSH",brushShape.ToString()));
        void Pick(bool second,Tile kind){
            var choice=VillageButton(Label(kind),()=>{selectFleck=second;Refresh();},selectFleck==second,ItemArt(kind,24));
            AutomationProperties.SetName(choice,second?"Choose second material":"Choose main material");side.Children.Add(choice);
        }
        Pick(false,brushMain);Pick(true,brushSecond);
        void Step(string name,string label,Action<int> change){
            var line=TableLine(38,0,38);
            Button Adjust(string sign,int direction){
                var button=VillageButton(sign,()=>{change(direction);Refresh();});
                AutomationProperties.SetName(button,name+(direction>0?" up":" down"));return button;
            }
            At(line,0,Adjust("−",-1));At(line,1,Compact(label,13,bright,true));At(line,2,Adjust("+",1));
            side.Children.Add(line);
        }
        Step("Mix","Second "+brushMix+"%",i=>brushMix=Math.Clamp(brushMix+5*i,0,100));
        if(brushShape!=BrushShape.Paint)Step("Height","Height "+brushHeight,i=>brushHeight=Math.Clamp(brushHeight+i,1,8));
        var help=Text(brushShape switch{
            BrushShape.Paint=>"Recolour exposed ground on one level.",
            BrushShape.Steps=>"Rise towards the far corner on the longer side.",
            _=>"Set two corners, then check the marked area."
        },13,muted);
        help.TextWrapping=TextWrapping.Wrap;
        side.Children.Add(help);
    }
    void EndBrush(){
        brushing=false;sketch=null;brushStart=brushHover=null;
        TerrainView.BrushMarks(null,null,null);
    }
    Cell? BrushPoint(Contact? hit){
        if(hit is not {} h)return null;
        var p=brushShape==BrushShape.Paint?h.Target:h.Before;
        return brushStart is {} start?p with {Y=start.Y}:p;
    }
    string BrushHint(Contact? hit){
        if(sketch!=null)return $"{sketch.Cells.Count} blocks · RMB apply · Ctrl + RMB back · Esc cancel";
        var hover=BrushPoint(hit);
        if(brushHover!=hover){
            brushHover=hover;TerrainView.BrushMarks(brushStart,hover,null);
        }
        string size="";
        if(brushStart is {} start && hover is {} end)
            size=$" {Math.Abs((long)end.X-start.X)+1} × {Math.Abs((long)end.Z-start.Z)+1}";
        return brushShape+size+" · RMB "+(brushStart==null?"first corner":"second corner")+" · Esc cancel";
    }
    void BrushClick(Contact? hit,bool back){
        if(back){
            if(sketch!=null)sketch=null;
            else if(brushStart!=null)brushStart=null;
            else{EndBrush();return;}
            brushHover=null;TerrainView.BrushMarks(brushStart,null,null);return;
        }
        if(sketch!=null){
            if(Land.ApplyStroke(sketch,journey!.Players,Seat) is {} issue){Notice(issue);return;}
            previousBrush[Seat]=sketch;
            int count=sketch.Cells.Count;
            mapKey=null;EndBrush();toolHand.Start();Animate();Notice(count+" blocks · Undo in Build → Terrain");
            return;
        }
        if(BrushPoint(hit) is not {} at){Notice("Choose a nearby block");return;}
        if(brushStart is not {} start){
            brushStart=at;TerrainView.BrushMarks(at,at,null);return;
        }
        if(Land.Sketch(journey!.Players,Seat,start,at,brushShape,brushHeight,brushMain,brushSecond,brushMix,out sketch) is {} error){
            Notice(error);return;
        }
        TerrainView.BrushMarks(start,at,sketch);
    }
}

sealed partial class LandView
{
    readonly ModelVisual3D brushOverlay=new();
    internal void BrushMarks(Cell? first,Cell? end,Valley.BrushStroke? stroke,bool structure=false,
        Valley.Unbuilt[]? missing=null,Cell? assigned=null){
        View.Children.Remove(brushOverlay);brushOverlay.Content=null;
        if(first==null && end==null)return;
        var b=new Batch();
        if(missing!=null)foreach(var entry in missing){
            var p=entry.At;
            var size=structure?28:p==assigned?22:14;
            b.C(p==assigned?"#5AE5CB":Face(entry.Kind,2),p.X*32d+16,p.Y*32d+16-size*.5,p.Z*32d+16,size,size,size);
        }
        if(stroke!=null){
            foreach(var e in stroke.Cells){
                var p=e.At;
                if(structure){
                    b.C(Face(e.After,2),p.X*32d+16,p.Y*32d+2,p.Z*32d+16,28,28,28);
                    continue;
                }
                double level=e.Before==Air?12:32.3;
                b.C(Face(e.After,0),p.X*32d+16,p.Y*32d+level,p.Z*32d+16,19,e.Before==Air?12:2,19);
            }
        }
        void Pin(Cell p,string ink){
            double x=p.X*32d+16,y=p.Y*32d,z=p.Z*32d+16;
            b.C(ink,x,y,z,2,47,2);b.C(ink,x,y+43,z,9,7,9);
        }
        if(first is {} a)Pin(a,"#FFD576");
        if(end is {} c && end!=first)Pin(c,"#68F0C6");
        var layers=b.Build();
        brushOverlay.Content=new Model3DGroup{Children={layers.Terrain,layers.Clear}};
        View.Children.Add(brushOverlay);
    }
}
