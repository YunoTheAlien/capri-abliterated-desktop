using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    string BeltLabel(Valley.BeltContact hit){
        var line=Land.Line(hit.Belt);
        if(line.Closed && hit.Port==null)return "Closed belt · Use either end";
        string title=!line.Closed?"Open belt":hit.Port==line.Intake?"Belt input":"Belt export";
        string remove=hit.Port!=null && Walker.Held()==Tile.Air && !line.Loaded?
            " · "+(keys["sneak"]==Key.LeftCtrl?"Ctrl":keys["sneak"].ToString())+" + RMB remove":"";
        return $"{title} · {line.Count}/{line.Capacity} · RMB storage{remove}";
    }

    void BeltStorage(Valley.BeltContact hit,DockPanel pack,StackPanel detail){
        var line=Land.Line(hit.Belt);
        bool input=hit.Port==line.Intake;
        var panel=new StackPanel();
        DockPanel.SetDock(panel,Dock.Top);pack.Children.Add(panel);
        panel.Children.Add(SectionBand(!line.Closed?"OPEN BELT":input?"BELT INPUT":"BELT EXPORT",
            $"{line.Count} / {line.Capacity}"));
        int pitch=Math.Min(60,408/line.Capacity);
        var row=new UniformGrid{Rows=1,Columns=line.Capacity,Width=line.Capacity*pitch,Height=pitch,
            Margin=new Thickness(0,6,0,6),HorizontalAlignment=HorizontalAlignment.Center};
        for(int i=0;i<line.Capacity;i++){
            int slot=line.Reverse?line.Capacity-1-i:i;
            var item=line.At(slot);
            bool port=line.Closed && slot==(input?line.Input:line.Output);
            bool locked=Walker.Creative || line.Closed && (!port || item!=null && (input || !line.Ready));
            var box=new Grid{Margin=new Thickness(3),SnapsToDevicePixels=true,Background=Brushes.Transparent};
            var face=new Grid();
            var fitting=locked?null:item?.Tool;
            if(item!=null && !locked)face.Children.Add(StockArt(item.Item,pitch-12,fitting));
            else if(item!=null)face.Children.Add(Text("◆",16,gold,true));
            var take=Pick(face,()=>{
                if(Walker.TakeBelt(Land,hit,slot)){Changed();OutdoorStorage();}
                else Notice("Cannot take that item");
            });
            take.Margin=new Thickness(0);take.Padding=new Thickness(1);
            take.HorizontalContentAlignment=HorizontalAlignment.Center;
            take.IsEnabled=item!=null && !locked;
            string label=locked?item==null?"Locked":"In transit":item==null?"Empty":
                fitting is {} stats?ToolName(item.Item,stats):Label(item.Item);
            take.ToolTip=label+(item==null || locked?"":"  /  Take"+FittingNote(item));
            ToolTipService.SetShowOnDisabled(take,true);
            System.Windows.Automation.AutomationProperties.SetName(take,$"{label}, belt slot {i+1}");
            box.Children.Add(take);
            if(take.IsEnabled)DragFrom(take,new SlotItem(item!.Item,SlotOrigin.Belt,slot));
            if(!locked && item==null && (!line.Closed || input)){
                DropOn(box,value=>value is SlotItem source && (source.Carried || !line.Closed && source.From==SlotOrigin.Belt)
                    ?()=>DropStock(source.Carried?Walker.LoadBelt(Land,hit,source.Kind,slot):
                        Walker.MoveBeltItem(Land,hit,source.Index,slot)):null);
            }
            if(!locked && (port || item==null))box.Children.Add(new Border{IsHitTestVisible=false,
                BorderBrush=port?gold:wornEdge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5)});
            if(locked){
                var mark=Sprite("common-actions",7,13);
                mark.Name="BeltLock";mark.HorizontalAlignment=HorizontalAlignment.Right;
                mark.VerticalAlignment=VerticalAlignment.Top;mark.Margin=new Thickness(0,4,4,0);
                box.Children.Add(mark);
            }
            row.Children.Add(box);
        }
        panel.Children.Add(row);
        if(hit.Port!=null){
            detail.Children.Add(SectionBand("BELT"));
            var cover=OptionButton(line.Closed?"Open belt":"Close belt",()=>{
                if(Walker.ChangeCover(Land,hit)){Changed();OutdoorStorage();}
            });
            cover.IsEnabled=!line.Loaded;
            cover.ToolTip="Change the cover when empty";
            detail.Children.Add(cover);
        }
    }
}
