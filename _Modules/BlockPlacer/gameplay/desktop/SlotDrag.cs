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
    SlotDrag Slots=>drag??=new(this,root,BuildArt){Outside=DragOut,StackOf=StackOf};
    // A bag or hotbar stack let go outside the open screen and the hotbar lands on the ground in front, as Q drops it.
    Action? DragOut(object value,Point point){
        if(value is not SlotItem {Carried:true} item || Walker.Creative || !Walker.Bag.ContainsKey(item.Kind) || OverScreen(point))return null;
        return ()=>{
            if(!Walker.DropOut(Land,item.Kind,Math.Min(Held,Walker.Bag.GetValueOrDefault(item.Kind)))){Notice("No room to drop it");return;}
            Changed();DrawBelt();Rebuild();
        };
    }
    bool OverScreen(Point point){
        foreach(var part in new FrameworkElement?[]{panelFrame,belt})
            if(part!=null && root.IsAncestorOf(part) && part.ActualWidth>0 && part.TransformToAncestor(root).TransformBounds(new Rect(part.RenderSize)).Contains(point))return true;
        return false;
    }
    Button? dragSource=>Slots.dragSource;
    void ConnectSlotDrag()=>Slots.ConnectSlotDrag();
    void DropOn(FrameworkElement target,Func<object,Action?> accept)=>Slots.DropOn(target,accept);
    void DragFrom(Button button,object value)=>Slots.DragFrom(button,value);
    internal void StartSlotDrag(Button source)=>StartSlotDrag(source,false);
    // A drag begun as ctrl and a press begins it (a split), and a wheel turned while it is held; for the window checks.
    internal void StartSlotDrag(Button source,bool split){Slots.Split=split;Slots.StartSlotDrag(source);}
    internal void WheelSlotDrag(int delta)=>Slots.Wheel(delta);
    internal int SlotDragAmount=>Slots.Amount;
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
        // What a drag released over no slot does with its payload at that point, if anything: a carried stack let go
        // outside the open screen drops to the ground.
        internal Func<object,Point,Action?>? Outside;
        // How many of a stack the drag holds: the stack, half of it when ctrl was down at the press (a split), then up
        // or down one a wheel notch. Zero for a drag that carries no amount; kept after release for the drop to read.
        internal Func<object,int>? StackOf;
        internal int Amount;
        int most;
        internal bool Split;
        readonly TextBlock count=new(){Foreground=Brushes.White,FontWeight=FontWeights.Bold,FontSize=13,Padding=new Thickness(3,0,3,0),
            Background=earth,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom};
        internal void DropOn(FrameworkElement target,Func<object,Action?> accept)=>slotTargets.Add(target,accept);
        internal void DragFrom(Button button,object value){
            slotSources.Add(button,value);
            Point press=default;
            button.PreviewMouseLeftButtonDown+=(_,e)=>{press=e.GetPosition(root);Split=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);};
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
            root.PreviewMouseWheel+=(_,e)=>{
                if(dragSource==null)return;
                e.Handled=true;Wheel(e.Delta);
            };
            window.Deactivated+=(_,_)=>CancelSlotDrag();
        }
        internal void Wheel(int delta){
            if(dragSource==null || most<2 || delta==0)return;
            Amount=Math.Clamp(Amount+Math.Sign(delta),1,most);count.Text=Amount.ToString();
        }
        internal void StartSlotDrag(Button source){
            if(!source.IsEnabled || !slotSources.TryGetValue(source,out var value))throw new InvalidOperationException("No item to drag");
            dragSource=source;
            most=StackOf?.Invoke(value)??0;
            Amount=most<1?0:Split?Math.Max(1,(most+1)/2):most;
            if(value is SlotItem item){
                dragImage.Width=dragImage.Height=44;
                (count.Parent as Panel)?.Children.Remove(count);
                var held=new Grid();held.Children.Add(art(item.Kind,42));
                if(Amount>0){count.Text=Amount.ToString();held.Children.Add(count);}
                dragImage.Child=held;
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
            if(drop==null && dragSource!=null && slotSources.TryGetValue(dragSource,out var value))drop=Outside?.Invoke(value,point);
            CancelSlotDrag();
            drop?.Invoke();
            return drop!=null;
        }
    }
}
