using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    enum SlotOrigin { Pack,Bar,Chest,Belt }
    sealed record SlotItem(Tile Kind,SlotOrigin From,int Index=-1){
        public bool Carried=>From is SlotOrigin.Pack or SlotOrigin.Bar;
    }
    sealed record GearDrag(bool Worn,Action Apply);
    sealed record SoulDrag(Animal Pet,int Slot=-1);
    sealed record MaterialDrag(int Part,Tile Kind);

    bool CanBind(Tile kind)=>kind!=Tile.Air && (Walker.Creative && kind!=Tile.Letterbox?Valley.CreativeItem(kind):Walker.Bag.ContainsKey(kind));
    void OfferBinding(Button button,Tile kind){
        if(CanBind(kind))
            DragFrom(button,new SlotItem(kind,SlotOrigin.Pack));
    }
    Action? BindDrop(object value,int index)=>value switch{
        SoulDrag crystal when crystal.Slot!=index=>()=>HoldCrystal(crystal.Pet,index),
        SlotItem {Carried:false} source=>()=>DropStock(RetrieveStock(source),index,source.Kind),
        SlotItem source when source.Index!=index && CanBind(source.Kind)=>()=>DropStock(true,index,source.Kind),
        MaterialDrag option when CanBind(option.Kind)=>()=>DropStock(true,index,option.Kind),
        _=>null
    };
    SlotDrag? drag;
    SlotDrag Slots=>drag??=new(this,root,BuildArt);
    Button? dragSource=>Slots.dragSource;
    void ConnectSlotDrag()=>Slots.ConnectSlotDrag();
    void DropOn(FrameworkElement target,Func<object,Action?> accept)=>Slots.DropOn(target,accept);
    void DragFrom(Button button,object value)=>Slots.DragFrom(button,value);
    internal void StartSlotDrag(Button source)=>Slots.StartSlotDrag(source);
    internal void CancelSlotDrag()=>Slots.CancelSlotDrag();
    internal Point SlotCentre(FrameworkElement element)=>Slots.SlotCentre(element);
    internal Action? MoveSlotDrag(Point point)=>Slots.MoveSlotDrag(point);
    internal bool FinishSlotDrag(Point point)=>Slots.FinishSlotDrag(point);

    sealed partial class SlotDrag(Window window,Panel root,Func<Tile,int,FrameworkElement> art)
    {
        // Keep the payload inside this window. A drop resolves again at release,
        // before any stock, binding or equipment selection changes.
        readonly ConditionalWeakTable<Button,object> slotSources=new();
        readonly ConditionalWeakTable<FrameworkElement,Func<object,Action?>> slotTargets=new();
        readonly Canvas dragLayer=new(){IsHitTestVisible=false};
        readonly Border dragOutline=new(){BorderBrush=gold,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(5)};
        readonly Border dragImage=new(){Opacity=.86};
        internal Button? dragSource;
        internal void DropOn(FrameworkElement target,Func<object,Action?> accept)=>slotTargets.Add(target,accept);
        internal void DragFrom(Button button,object value){
            slotSources.Add(button,value);
            Point press=default;
            button.PreviewMouseLeftButtonDown+=(_,e)=>press=e.GetPosition(root);
            button.PreviewMouseMove+=(_,e)=>{
                if(!button.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
                var point=e.GetPosition(root);
                if((point-press).Length<=6)return;
                // ButtonBase releases its pressed state on capture loss, suppressing Click.
                if(!root.CaptureMouse())return;
                e.Handled=true;
                StartSlotDrag(button);MoveSlotDrag(point);
            };
        }
        internal void ConnectSlotDrag(){
            Panel.SetZIndex(dragLayer,10);
            dragLayer.Children.Add(dragOutline);dragLayer.Children.Add(dragImage);
            root.LostMouseCapture+=(_,e)=>{if(e.OriginalSource==root)CancelSlotDrag();};
            root.PreviewMouseMove+=(_,e)=>{
                if(dragSource==null)return;
                if(e.LeftButton==MouseButtonState.Pressed)MoveSlotDrag(e.GetPosition(root));
                else CancelSlotDrag();
                e.Handled=true;
            };
            root.PreviewMouseLeftButtonUp+=(_,e)=>{
                if(dragSource==null)return;
                e.Handled=true;FinishSlotDrag(e.GetPosition(root));
            };
            root.PreviewMouseWheel+=(_,e)=>{if(dragSource!=null)e.Handled=true;};
            window.Deactivated+=(_,_)=>CancelSlotDrag();
        }
        internal void StartSlotDrag(Button source){
            if(!source.IsEnabled || !slotSources.TryGetValue(source,out var value))throw new InvalidOperationException("No item to drag");
            dragSource=source;
            if(value is SlotItem item){
                dragImage.Width=dragImage.Height=44;
                dragImage.Child=art(item.Kind,42);
            }else{
                double scale=Math.Min(1,130/Math.Max(1,source.ActualWidth));
                dragImage.Width=source.ActualWidth*scale;dragImage.Height=source.ActualHeight*scale;
                dragImage.Background=new VisualBrush(source);
            }
            dragOutline.Visibility=Visibility.Hidden;
            root.Children.Add(dragLayer);
        }
        internal void CancelSlotDrag(){
            if(dragSource==null)return;
            dragSource=null;dragImage.Background=null;dragImage.Child=null;root.Children.Remove(dragLayer);
            if(root.IsMouseCaptured)root.ReleaseMouseCapture();
        }
        internal Point SlotCentre(FrameworkElement element)=>
            element.TranslatePoint(new Point(element.ActualWidth/2,element.ActualHeight/2),root);
        internal Action? MoveSlotDrag(Point point){
            Canvas.SetLeft(dragImage,point.X+10);Canvas.SetTop(dragImage,point.Y+8);
            dragOutline.Visibility=Visibility.Hidden;
            if(dragSource==null || !root.IsAncestorOf(dragSource) || !slotSources.TryGetValue(dragSource,out var value))return null;
            // Walk visual parents even for disabled buttons inside an empty slot.
            // Ignore the drag image and decoration, including non-interactive 3D art.
            DependencyObject? top=null;
            VisualTreeHelper.HitTest(root,
                node=>node is UIElement el && (!el.IsHitTestVisible || el.Visibility!=Visibility.Visible)
                    ?HitTestFilterBehavior.ContinueSkipSelfAndChildren:HitTestFilterBehavior.Continue,
                result=>{top=result.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(point));
            for(var hit=top;hit!=null && hit!=root;hit=VisualTreeHelper.GetParent(hit)){
                if(hit is not FrameworkElement el || !slotTargets.TryGetValue(el,out var accept))continue;
                var action=el.IsEnabled?accept(value):null;
                if(action==null)return null;
                var bounds=el.TransformToAncestor(root).TransformBounds(new Rect(el.RenderSize));
                Canvas.SetLeft(dragOutline,bounds.X);Canvas.SetTop(dragOutline,bounds.Y);
                dragOutline.Width=bounds.Width;dragOutline.Height=bounds.Height;
                dragOutline.Visibility=Visibility.Visible;
                return action;
            }
            return null;
        }
        internal bool FinishSlotDrag(Point point){
            var drop=MoveSlotDrag(point);
            CancelSlotDrag();
            drop?.Invoke();
            return drop!=null;
        }
    }
}
