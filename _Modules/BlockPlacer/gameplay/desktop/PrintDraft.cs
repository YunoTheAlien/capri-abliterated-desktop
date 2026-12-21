using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static (TextBox Name,TextBlock Notice) DraftPreview(StructurePrint print,DockPanel left,StackPanel right,
        Action discard,Action<string,TextBlock> save){
        var bar=SectionBand("PREVIEW",Dimensions(print,0));
        DockPanel.SetDock(bar,Dock.Top);left.Children.Add(bar);
        left.Children.Add(LandView.PrintPicture(print,0,244));
        right.Children.Add(SectionBand("STRUCTURE NAME"));
        var name=new TextBox{Text=print.Name,ToolTip="Structure name",MaxLength=24,Padding=new(6),
            Margin=new(4),Background=earth,Foreground=bright,CaretBrush=gold};
        right.Children.Add(name);right.Children.Add(SectionBand("MATERIALS"));
        var materials=MaterialList(print,null);materials.Height=111;right.Children.Add(materials);
        var note=Compact("Save a new plan to your library",13,gold);right.Children.Add(note);
        var actions=TableLine(0,130);right.Children.Add(actions);
        At(actions,0,VillageButton("Discard",discard));
        At(actions,1,VillageButton("Save plan",()=>save(name.Text.Trim(),note),true));
        return (name,note);
    }

    static StackPanel DraftTools(StructurePrint plan,Action rotate,Action mirror,Action reset,Action<Tile,Tile> replace){
        var tools=new StackPanel();
        var buttons=TableLine(0,0,0);
        At(buttons,0,VillageButton("Rotate 90°",rotate));
        At(buttons,1,VillageButton("Mirror",mirror));
        At(buttons,2,VillageButton("Reset",reset));
        tools.Children.Add(buttons);
        tools.Children.Add(SectionBand("REPLACE MATERIAL","All matching blocks"));
        var row=TableLine(28,0,28,28,0,120);
        var source=plan.Blocks.GroupBy(b=>b.Kind).OrderByDescending(g=>g.Count()).Select(g=>g.Key).ToArray();
        var choices=Enum.GetValues<Tile>().Where(StructurePrint.Material).OrderBy(k=>Label(k)).ToArray();
        ComboBox PickMaterial(Tile[] kinds,string tip,int column){
            var box=new ComboBox{Margin=new(4),ToolTip=tip,VerticalAlignment=VerticalAlignment.Center,
                ItemsSource=kinds.Select(k=>Label(k)).ToArray(),MaxDropDownHeight=260};
            box.SetResourceReference(StyleProperty,"BoundaryPicker");
            var icon=new Border();
            box.SelectionChanged+=(_,_)=>icon.Child=box.SelectedIndex<0?null:ItemArt(kinds[box.SelectedIndex],22);
            At(row,column,icon);At(row,column+1,box);
            box.SelectedIndex=0;
            return box;
        }
        var from=PickMaterial(source,"Original material",0);
        var to=PickMaterial(choices,"Replacement material",3);
        to.SelectedIndex=Array.IndexOf(choices,source[0]==Tile.Planks?Tile.Brick:Tile.Planks);
        var apply=VillageButton("Replace",()=>replace(source[from.SelectedIndex],choices[to.SelectedIndex]));
        void Update()=>apply.IsEnabled=from.SelectedIndex>=0 && to.SelectedIndex>=0 && source[from.SelectedIndex]!=choices[to.SelectedIndex];
        from.SelectionChanged+=(_,_)=>Update();to.SelectionChanged+=(_,_)=>Update();
        At(row,2,Compact("→",18,gold,true));At(row,5,apply);
        tools.Children.Add(row);
        return tools;
    }

    internal sealed partial class SharedWindow
    {
        long draftVersion;
        TextBox? draftName;
        TextBlock? draftNotice;
        string CaptureHint(CaptureCursor cursor,Cell? target){
            string ctrl=controls["sneak"]==System.Windows.Input.Key.LeftCtrl?"Ctrl":controls["sneak"].ToString();
            if(cursor.First is not {} a)return (cursor.Height==0?"RMB first block":$"RMB ground corner · {cursor.Height} layers")+" · Esc cancel";
            string size="";
            if(target is {} at){
                var b=cursor.Corner(at);
                size=$"{Math.Abs(a.X-b.X)+1} × {Math.Abs(a.Y-b.Y)+1} × {Math.Abs(a.Z-b.Z)+1}   ·   ";
            }
            return size+"RMB opposite corner   ·   "+ctrl+" + RMB undo";
        }
        void ShowDraft(GuideFrame frame,string? issue){
            if(!Paused){shade.Visibility=Visibility.Visible;ReleaseInput();stopPending=false;}
            if(mirror!.Preview is not {} plan){
                shade.Child=Plate(Text("Loading structure…",16,bright));return;
            }
            if(draftVersion==frame.Token){
                if(issue!=null && draftNotice!=null)draftNotice.Text=issue;
                return;
            }
            draftVersion=frame.Token;
            void Send(GuideAction action,string? title=null,Tile from=Tile.Air,Tile to=Tile.Air)=>
                Queue(new(PlayAction.BuildGuide,Guide:new(action,Token:frame.Token,Name:title,From:from,To:to)));
            var body=new StackPanel{Width=648};
            body.Children.Add(Text("BLUEPRINTING",19,bright,true));
            var columns=TableLine(0,300);columns.Height=304;body.Children.Add(columns);
            var left=new DockPanel();var right=new StackPanel();
            At(columns,0,WornPanel(left));At(columns,1,WornPanel(right));
            (draftName,draftNotice)=DraftPreview(plan with{Name=draftName?.Text??plan.Name},left,right,
                ()=>Send(GuideAction.DiscardDraft),(title,_)=>Send(GuideAction.SaveDraft,title));
            if(issue!=null)draftNotice.Text=issue;
            body.Children.Add(DraftTools(plan,()=>Send(GuideAction.TurnDraft),()=>Send(GuideAction.MirrorDraft),
                ()=>Send(GuideAction.ResetDraft),(a,b)=>Send(GuideAction.ReplaceMaterial,from:a,to:b)));
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(16)};
        }
    }
}
