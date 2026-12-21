using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        bool refreshPack;
        static int InputSlot(BeltPack belt)=>belt.Reverse?belt.Slots.Length-1:0;
        static bool Intake(BeltPack belt)=>belt.Port==(belt.Reverse?1:0);
        static string BeltTitle(BeltPack belt)=>!belt.Closed?"Open belt":Intake(belt)?"Belt input":"Belt export";
        string BeltHint(BeltPack belt,Tile heldItem){
            if(belt.Closed && belt.Port<0)return "Closed belt · Use either end";
            int count=belt.Slots.Count(t=>t!=Tile.Air);
            var remove=belt.Port>=0 && count==0 && heldItem==Tile.Air?
                " · "+(controls["sneak"]==System.Windows.Input.Key.LeftCtrl?"Ctrl":controls["sneak"].ToString())+" + RMB remove":"";
            return $"{BeltTitle(belt)} · {count}/{belt.Slots.Length} · RMB storage{remove}";
        }
        static string BeltHelp(BeltPack belt)=>!belt.Closed?
            "Click to load or take one item. Drag to choose an empty slot.":
            Intake(belt)?"Choose an item to load at the input. Collect at the other end.":
            "Take items here when they reach the export pulley.";
        void BeltClick(BeltPack belt,BeltOperation op,Tile item=Tile.Air,int from=-1,int to=-1)=>
            Queue(new(PlayAction.Conveyor,item,belt.Start,Belt:new(op,belt.Revision,belt.Port,from,to)));

        void BeltRow(StackPanel body,BeltPack belt){
            int count=belt.Slots.Count(t=>t!=Tile.Air);
            body.Children.Add(SectionBand(BeltTitle(belt).ToUpperInvariant(),$"{count} / {belt.Slots.Length}"));
            var row=new UniformGrid{Rows=1,Width=62*belt.Slots.Length,Height=62,
                Margin=new Thickness(0,6,0,6),HorizontalAlignment=HorizontalAlignment.Center};
            for(int i=0;i<belt.Slots.Length;i++){
                int slot=belt.Reverse?belt.Slots.Length-1-i:i;
                var kind=belt.Slots[slot];
                bool take=belt.CanTake(slot),load=belt.CanLoad(slot);
                var box=new Grid{Margin=new Thickness(3),Background=Brushes.Transparent};
                var face=new Grid();
                var fitted=belt.Fittings?[slot];
                if(take)face.Children.Add(fitted==null?ItemArt(kind,42):LandView.ToolIcon(kind,42,fitted.Head,fitted.Hilt));
                else if(kind==Tile.Floor)face.Children.Add(Text("◆",16,gold,true));
                if(!take && !load){
                    var padlock=Sprite("common-actions",7,13);
                    padlock.HorizontalAlignment=HorizontalAlignment.Right;padlock.VerticalAlignment=VerticalAlignment.Top;
                    face.Children.Add(padlock);
                }
                var button=Pick(face,()=>BeltClick(belt,BeltOperation.Take,kind,slot));
                button.Padding=new Thickness(0);button.Margin=new Thickness(0);button.IsEnabled=take;
                string label=take?"Take "+(fitted==null?Label(kind):ToolName(kind,fitted.Head)):
                    load?"Empty":kind==Tile.Floor?"In transit":"Locked";
                button.ToolTip=label;ToolTipService.SetShowOnDisabled(button,true);
                AutomationProperties.SetName(button,$"{label}, belt slot {i+1}");
                AutomationProperties.SetName(box,$"Belt slot {i+1}");
                box.Children.Add(button);
                if(take)slots.DragFrom(button,new SlotItem(kind,SlotOrigin.Belt,slot));
                if(load){
                    slots.DropOn(box,value=>value is SlotItem source?source.Carried?
                        ()=>BeltClick(belt,BeltOperation.Load,source.Kind,to:slot):
                        source.From==SlotOrigin.Belt && !belt.Closed?
                            ()=>BeltClick(belt,BeltOperation.Move,source.Kind,source.Index,slot):null:null);
                    box.Children.Add(new Border{IsHitTestVisible=false,BorderBrush=i==0?gold:wornEdge,
                        BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5)});
                }
                row.Children.Add(box);
            }
            body.Children.Add(row);
            if(belt.Port>=0){
                var cover=ButtonFor(belt.Closed?"Open belt":"Close belt",()=>BeltClick(belt,BeltOperation.Cover));
                cover.IsEnabled=count==0;cover.HorizontalAlignment=HorizontalAlignment.Center;
                cover.ToolTip="Change the cover when empty";body.Children.Add(cover);
            }
        }
    }
}
