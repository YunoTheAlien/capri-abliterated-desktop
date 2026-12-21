using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        bool projectionDirty;
        int missing;
        static PlayCommand GuideClick(GuideAction action,GuideFrame guide)=>
            new(PlayAction.BuildGuide,Guide:new(action,Token:guide.Token));
        void Shelf(int page)=>Queue(new(PlayAction.BuildGuide,Guide:new(GuideAction.Library,page)));
        void PrintMenu(PrintShelf shelf,bool confirm=false){
            var body=new StackPanel{Width=560};
            var top=new DockPanel();
            var back=ButtonFor("Back to game",Resume);
            DockPanel.SetDock(back,Dock.Right);top.Children.Add(back);
            top.Children.Add(Text("SAVED STRUCTURES",19,bright,true));body.Children.Add(top);
            void Send(GuideOrder order)=>Queue(new(PlayAction.BuildGuide,Guide:order));
            if(!shelf.CanSave)body.Children.Add(Text("Your library is full.",14,gold));
            else if(Snapshot?.Creative==true){
                body.Children.Add(SectionBand("CAPTURE A STRUCTURE","24 per side   ·   2,048 blocks"));
                var row=TableLine(0,200);
                var height=new ComboBox{Style=(Style)Resources["BoundaryPicker"],MaxDropDownHeight=260,
                    Margin=new(4),VerticalAlignment=VerticalAlignment.Center};
                height.Items.Add("Opposite blocks, base to roof");
                for(int h=1;h<=24;h++)height.Items.Add("Ground corners   ·   Height "+h);
                height.SelectedIndex=0;
                At(row,0,height);
                At(row,1,ButtonFor("Mark a structure",()=>Send(new(GuideAction.BeginCapture,height.SelectedIndex)),true));
                body.Children.Add(row);
                body.Children.Add(Compact("Plain blocks only. Keep clear of machines, wards and village sites.",14,muted));
            }
            if(shelf.Saved is {} saved){
                var p=saved.Origin;
                body.Children.Add(SectionBand("BUILD IN PROGRESS",saved.Name));
                body.Children.Add(Text($"Guide at {p.X}, {p.Y}, {p.Z}",15,muted));
                if(confirm){
                    body.Children.Add(Text("Keep the blocks already fitted and clear the guide?",15,bright));
                    body.Children.Add(ButtonFor("Clear guide",()=>Send(new(GuideAction.Remove,Saved:saved))));
                    body.Children.Add(ButtonFor("Keep guide",()=>PrintMenu(shelf)));
                }else{
                    body.Children.Add(ButtonFor("Resume guide",()=>Send(new(GuideAction.Resume)),true));
                    body.Children.Add(ButtonFor("Remove guide",()=>PrintMenu(shelf,true)));
                }
            }
            if(shelf.Total==0){
                if(Snapshot?.Creative!=true)body.Children.Add(Text("Capture in Creative or import a plan in solo play.",15,muted));
            }else{
                body.Children.Add(SectionBand(shelf.Saved==null?"PREVIEW AT CROSSHAIR":"SAVED PLANS",shelf.Total+" saved"));
                for(int i=0;i<shelf.Entries.Length;i++){
                    var row=shelf.Entries[i];
                    string owner=row.Owner==0?"Explorer":CompanionName;
                    var line=TableLine(0,112);
                    var preview=ButtonFor($"{row.Name}   ·   {row.Blocks} blocks   ·   {owner}",
                        ()=>Send(new(GuideAction.Preview,Entry:row)));
                    preview.IsEnabled=shelf.Saved==null;At(line,0,preview);
                    var edit=ButtonFor("Edit copy",()=>Send(new(GuideAction.EditCopy,Entry:row)));
                    edit.IsEnabled=shelf.CanSave;At(line,1,edit);body.Children.Add(line);
                }
                var pages=Line();
                if(shelf.Page>0)pages.Children.Add(ButtonFor("Previous",()=>Shelf(shelf.Page-1)));
                if((shelf.Page+1)*PrintShelf.PageSize<shelf.Total)pages.Children.Add(ButtonFor("Next",()=>Shelf(shelf.Page+1)));
                body.Children.Add(pages);
            }
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(16)};
        }
        void GuideResult(GuideOrder order,PlayReply reply){
            if(reply.Result.Shelf is {} shelf){if(Paused)PrintMenu(shelf);return;}
            if(reply.Result.Status!=PlayStatus.Applied){
                if(reply.View.Guide==null)building=placeOnce=false;
                if(reply.Result.Message is {} issue){
                    if(Paused)Menu(issue);else Hint(issue);
                }
                return;
            }
            hintUntil=0;
            if(order.Action is GuideAction.SaveDraft or GuideAction.DiscardDraft){
                draftName=null;actions.Clear();Shelf(0);return;
            }
            if(order.Action is GuideAction.Preview or GuideAction.Resume or GuideAction.Remove or GuideAction.BeginCapture)Resume();
            if(order.Action==GuideAction.Fit)hand.Start();
            if(reply.View.Guide==null)building=placeOnce=false;
            if(reply.Result.Message is {} note && order.Action!=GuideAction.Mark)Hint(note);
        }
        void CheckProjection(Cell at){
            if(drawn?.Guide is not {} g || projectionDirty)return;
            var p=g.Origin;
            if((uint)(at.X-p.X)<24 && (uint)(at.Y-p.Y)<24 && (uint)(at.Z-p.Z)<24)projectionDirty=true;
        }
        void ProjectGuide(PlayView v){
            var last=drawn?.Guide;
            if(v.Capture is {} pick){
                if(drawn?.Capture!=pick || drawn.Target!=v.Target)
                    landscape!.BrushMarks(pick.First,v.Target is {} at?pick.Corner(at):null,null);
                return;
            }
            if(v.Guide is not {Draft:false} g || mirror!.Preview is not {} print){
                if(last is {Draft:false} || drawn?.Capture!=null)landscape!.BrushMarks(null,null,null);
                return;
            }
            if(!projectionDirty && last?.Token==g.Token && last.Assigned==g.Assigned &&
                last.Marked==g.Marked && g.Blocks.Length==0)return;
            var end=g.Origin+print.Size(g.Turn)+new Cell(-1,-1,-1);
            var unbuilt=print.Layout(g.Turn).Select(t=>new Valley.Unbuilt(g.Origin+t.Offset,t.Kind))
                .Where(t=>mirror.Land.Block(t.At)!=t.Kind).ToArray();
            missing=unbuilt.Length;
            landscape!.BrushMarks(g.Origin,end,null,structure:!g.Marked,missing:unbuilt,assigned:g.Assigned);
            projectionDirty=false;
        }
        string SharedGuideHint(PlayView view,GuideFrame guide){
            string ctrl=controls["sneak"]==Key.LeftCtrl?"Ctrl":controls["sneak"].ToString();
            if(mirror!.Preview==null)return "Loading "+guide.Name;
            if(!guide.Marked)return $"{guide.Name}   ·   R rotate   ·   {ctrl} + RMB move   ·   RMB mark";
            if(guide.Assigned!=null)return $"{CompanionName}   ·   {ctrl} + RMB cancel help";
            string help=view.Companion is {Waiting:false}?$"   ·   {ctrl} + RMB ask for help":"";
            return $"{guide.Name}   ·   {missing} left   ·   Hold RMB to fit"+help;
        }
    }
}
