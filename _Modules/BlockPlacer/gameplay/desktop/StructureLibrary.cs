using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    StructurePrint? draftPrint,chosenPrint,originalPrint;
    int printTurn;
    static string Dimensions(StructurePrint print,int turn){
        var s=print.Size(turn);
        return $"{s.X} × {s.Y} × {s.Z}   ·   {print.Blocks.Length} blocks";
    }
    ScrollViewer PrintMaterials(StructurePrint print,bool capture=false,Valley.Unbuilt[]? missing=null)=>
        MaterialList(print,capture || Walker.Creative?null:Walker,missing);
    static ScrollViewer MaterialList(StructurePrint print,ExplorerState? builder,Valley.Unbuilt[]? missing=null){
        var parts=new StackPanel();
        var kinds=missing?.Select(e=>e.Kind)??print.Blocks.Select(b=>b.Kind);
        foreach(var group in kinds.GroupBy(k=>k).OrderByDescending(g=>g.Count())){
            var row=TableLine(32,0,66);var count=group.Count();var have=builder?.Bag.GetValueOrDefault(group.Key)??0;
            At(row,0,ItemArt(group.Key,21));At(row,1,Compact(Label(group.Key),13,bright));
            bool free=builder==null;
            At(row,2,Compact(free?$"× {count}":$"{Math.Min(have,count)} / {count}",13,free || have>=count?bright:gold,true));
            row.ToolTip=Label(group.Key);parts.Children.Add(row);
        }
        return new(){Content=parts,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    }
    void ShowPrints(){
        buildBranch=BuildBranch.Structures;blueprintCategory="Saved";blueprintQuery="";planTreeOpen=true;
        planOwner=Seat+1;printTurn=0;OpenPanel(PanelId.Build);
    }
    void PrintEditor(){
        var body=new StackPanel{Width=648};
        var head=new DockPanel();var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        head.Children.Add(Heading("BLUEPRINTING","Blueprinting"));body.Children.Add(head);
        var columns=TableLine(0,300);columns.Height=304;body.Children.Add(columns);
        var left=new DockPanel();var right=new StackPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(right));
        void Explain(string line){
            var t=Text(line,15,bright);t.TextWrapping=TextWrapping.Wrap;t.Margin=new(8);right.Children.Add(t);
        }
        var print=draftPrint;
        if(print==null){
            var bar=SectionBand(NeonSeat?"HER STRUCTURES":"MY STRUCTURES",$"{Walker.Prints.Count} / {StructurePrint.Limit}");
            DockPanel.SetDock(bar,Dock.Top);left.Children.Add(bar);
            var actions=TableLine(0,118);
            At(actions,0,VillageButton("Open in Build",ShowPrints));
            var import=VillageButton("Import file",()=>ChoosePrint());
            import.IsEnabled=Walker.Prints.Count<StructurePrint.Limit;
            At(actions,1,import);
            DockPanel.SetDock(actions,Dock.Bottom);left.Children.Add(actions);
            var list=new StackPanel();
            foreach(var entry in Walker.Prints.AsEnumerable().Reverse()){
                var pick=VillageButton(entry.Name,()=>{chosenPrint=entry;ShowPrints();},false,LandView.PrintPicture(entry,0,42));
                var row=TableLine(0,84,72);
                pick.ToolTip=Dimensions(entry,0);At(row,0,pick);
                var edit=VillageButton("Edit copy",()=>{
                    draftPrint=originalPrint=entry with{Name=Walker.CopyName(entry.Name)};PrintEditor();
                });
                edit.IsEnabled=Walker.Prints.Count<StructurePrint.Limit;
                At(row,1,edit);At(row,2,VillageButton("Export",()=>ChoosePrint(entry)));
                list.Children.Add(row);
            }
            if(Walker.Prints.Count==0)list.Children.Add(ItemArt(Tile.BuilderHammer,154));
            left.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            right.Children.Add(SectionBand("CAPTURE A STRUCTURE"));
            Explain(!Walker.Creative?"Import a plan or browse your library. Switch to Creative to capture a build.":
                captureHeight==0?"Right-click opposite blocks from base to roof. For open corners, set a height below.":
                "Right-click two ground corners around your build. Capture starts above the first block.");
            var levels=TableLine(44,0,44);
            void Adjust(int add){captureHeight=Math.Clamp(captureHeight+add,0,24);PrintEditor();}
            At(levels,0,VillageButton("−",()=>Adjust(-1)));
            At(levels,1,Compact(captureHeight==0?"Corner blocks":$"Height   ·   {captureHeight}",14,bright,true));
            At(levels,2,VillageButton("+",()=>Adjust(1)));
            if(Walker.Creative)right.Children.Add(levels);
            Explain(Walker.Creative?"Plain blocks only. Keep clear of machines, wards and village sites.":
                "Bring a builder hammer and the listed materials to place a structure.");
            right.Children.Add(Compact("24 per side   ·   2,048 blocks",14,muted));
            var mark=VillageButton("Mark a structure",()=>BeginPrint(null),true,ItemArt(Tile.BuilderHammer,24));
            mark.IsEnabled=Walker.Creative && Walker.Prints.Count<StructurePrint.Limit;
            right.Children.Add(mark);
            if(Walker.Prints.Count==StructurePrint.Limit)right.Children.Add(Compact("Library full",13,gold));
        }else{
            var (name,_)=DraftPreview(print,left,right,()=>{draftPrint=null;PrintEditor();},Save);
            name.TextChanged+=(_,_)=>draftPrint=print with{Name=name.Text};
            void Save(string title,TextBlock note){
                var saved=print with{Name=title};
                if(Walker.SavePrint(saved) is {} issue){note.Text=issue;return;}
                chosenPrint=saved;draftPrint=null;Changed();ShowPrints();
            }
            void Edit(StructurePrint updated){draftPrint=updated with{Name=name.Text};PrintEditor();}
            body.Children.Add(DraftTools(print,()=>Edit(print.TurnRight()),()=>Edit(print.Mirror()),
                ()=>Edit(originalPrint!), (from,to)=>Edit(print.Replace(from,to)!)));
        }
        FitPanel(body,true);
    }
    void PrintChoices(WrapPanel items,DockPanel details){
        items.Children.Clear();details.Children.Clear();
        var plans=journey!.Players.SelectMany((p,i)=>p.Prints.AsEnumerable().Reverse().Select(s=>(Owner:i+1,Plan:s)))
            .Where(s=>(planOwner==0 || s.Owner==planOwner) && s.Plan.Name.Contains(blueprintQuery.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        if(plans.Length==0){
            items.Children.Add(Text("No matching structures",14,muted));
            var help=Text("Save a structure in Home → Blueprinting.",14,bright);help.TextWrapping=TextWrapping.Wrap;
            details.Children.Add(help);return;
        }
        if(!plans.Any(s=>s.Plan==chosenPrint)){chosenPrint=plans[0].Plan;printTurn=0;}
        var current=chosenPrint!;
        void Refresh()=>PrintChoices(items,details);
        var active=Walker.Construction;
        var building=active?.Resolve(journey.Players);
        if(building!=null && plans.Any(e=>e.Plan==building)){
            var site=new StackPanel{Width=336};
            var pos=active!.Origin;
            site.Children.Add(SectionBand("WORK SITE",$"{pos.X}, {pos.Y}, {pos.Z}"));
            var controls=TableLine(0,116);
            var view=VillageButton(building.Name,()=>{chosenPrint=building;Refresh();},building==current);
            view.ToolTip="Show remaining materials";
            At(controls,0,view);
            var clear=VillageButton("Clear guide",()=>{Walker.RemoveGuide();Changed();Refresh();});
            clear.ToolTip="Keep every placed block and remove the guide";
            At(controls,1,clear);site.Children.Add(controls);items.Children.Add(site);
        }
        foreach(var (owner,print) in plans){
            var card=new StackPanel();
            card.Children.Add(LandView.PrintPicture(print,0,68));
            var name=Compact(print.Name,13,bright,true);name.TextTrimming=TextTrimming.CharacterEllipsis;
            name.TextAlignment=TextAlignment.Center;card.Children.Add(name);
            card.Children.Add(Compact(owner==1?"Mine":"Hers",12,muted));
            var tile=OptionButton(card,()=>{chosenPrint=print;printTurn=0;Refresh();},print==current);
            tile.Width=110;tile.Padding=new(2);tile.Margin=new(2);tile.ToolTip=print.Name;
            items.Children.Add(tile);
        }
        var pending=building==current?Land.Remaining(journey.Players,active!).ToArray():null;
        var place=Placement(pending!=null?VillageButton("Resume build",ResumeGuide,true,ItemArt(Tile.BuilderHammer,21)):
            VillageButton("Place with hammer",()=>BeginPrint(current),true,ItemArt(Tile.BuilderHammer,21)));
        DockPanel.SetDock(place,Dock.Bottom);details.Children.Add(place);
        if(active==null){
            var stage=Placement(VillageButton("Build in stages",()=>BeginPrint(current,true)));
            if(stage.IsEnabled)stage.ToolTip="Save a guide and fit blocks as you collect the materials";
            DockPanel.SetDock(stage,Dock.Bottom);details.Children.Add(stage);
        }
        var summary=new StackPanel();DockPanel.SetDock(summary,Dock.Top);details.Children.Add(summary);
        summary.Children.Add(SectionBand("SELECTED"));
        int angle=pending!=null?active!.Turn:printTurn;
        summary.Children.Add(LandView.PrintPicture(current,angle,active==null?62:72));
        summary.Children.Add(Compact(Dimensions(current,angle),14,bright,true));
        if(pending!=null)summary.Children.Add(Compact($"{pending.Length} left   ·   {90*angle}°",14,gold,true));
        else summary.Children.Add(VillageButton($"Rotate   ·   {90*printTurn}°",()=>{printTurn=(printTurn+1)%4;Refresh();}));
        summary.Children.Add(SectionBand(Walker.Creative?"MATERIALS":"IN BAG / REQUIRED"));
        details.Children.Add(PrintMaterials(current,missing:pending));
    }
}

sealed partial class LandView
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StructurePrint,Model3D> printModels=new();
    internal static Viewport3D PrintPicture(StructurePrint print,int turn,int size){
        var model=printModels.GetValue(print,entry=>{
            var b=new Batch();
            foreach(var at in entry.Blocks)b.C(Face(at.Kind,2),at.X*6,at.Y*6,at.Z*6,6,6,6);
            var layers=b.Build();
            return new Model3DGroup{Children={layers.Terrain,layers.Clear}};
        });
        // Orbit the same model so typing and turning never rebuild the block meshes.
        return Framed(model,size,turn switch{
            1=>new(5,2.5,-3),2=>new(-3,2.5,-5),3=>new(-5,2.5,3),_=>new(3,2.5,5)
        });
    }
}
