using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Keep the user's scale in content units. Window constraints only affect
    // this layout pass, never the stored preference.
    sealed class PlacementState { public Vector Shift; public double Scale; }
    readonly Dictionary<string,PlacementState> placements=[];
    FrameworkElement Floating(UIElement content,string key,bool right=false){
        if(!placements.TryGetValue(key,out var pos))placements[key]=pos=new(){Scale=display.Menus.GetValueOrDefault(key)};
        var shell=new Grid{ClipToBounds=true};
        var transform=new MatrixTransform();
        content.RenderTransform=transform;
        shell.Children.Add(content);
        Rect box=Rect.Empty;
        void Layout(){
            if(!content.IsArrangeValid || shell.ActualWidth<1)return;
            var inner=content is Viewbox vb?vb.Child:content;
            if(inner.RenderSize.Width<1 || inner.RenderSize.Height<1)return;
            var at=inner==content?new Rect(inner.RenderSize):inner.TransformToAncestor(content).TransformBounds(new Rect(inner.RenderSize));
            if(at.Width<1 || at.Height<1)return;
            var w=shell.ActualWidth;var h=shell.ActualHeight;
            double fit=at.Width/inner.RenderSize.Width;
            double preferred=pos.Scale>0?pos.Scale/fit:1;
            double z=Math.Min(preferred*GuiScale,Math.Min(w/at.Width,h/at.Height));
            double x=Math.Clamp((right?w-at.Width*z:(w-at.Width*z)/2)+pos.Shift.X,0,Math.Max(0,w-at.Width*z));
            double y=Math.Clamp((h-at.Height*z)/2+pos.Shift.Y,0,Math.Max(0,h-at.Height*z));
            box=new Rect(x,y,at.Width*z,at.Height*z);
            var offset=VisualTreeHelper.GetOffset(content);
            var m=new Matrix(z,0,0,z,x-at.Left*z-offset.X,y-at.Top*z-offset.Y);
            if(transform.Matrix!=m)transform.Matrix=m;
        }
        var grip=new TextBlock{Text="◢",FontSize=15,Foreground=gold,Cursor=Cursors.SizeNWSE,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Width=20,Height=20,Opacity=0,ToolTip="Resize"};
        shell.Children.Add(grip);
        void Position(){
            Layout();
            if(!box.IsEmpty)grip.RenderTransform=new TranslateTransform(box.Right-19,box.Bottom-21);
        }
        shell.SizeChanged+=(_,_)=>Position();
        if(content is FrameworkElement element)element.SizeChanged+=(_,_)=>Position();
        shell.Loaded+=(_,_)=>Position();
        shell.Tag=(Action)Position;
        shell.MouseEnter+=(_,_)=>{Position();grip.Opacity=.85;};
        shell.MouseLeave+=(_,_)=>grip.Opacity=0;
        bool sizing=false;Point start=default;Rect before=default;double scale=1;
        shell.PreviewMouseLeftButtonDown+=(_,e)=>{
            Position();
            var p=e.GetPosition(shell);
            if(box.IsEmpty || !box.Contains(p))return;
            sizing=p.X>=box.Right-23 && p.Y>=box.Bottom-24;
            if(!sizing){
                if(p.Y>box.Top+Math.Min(56,box.Height*.14))return;
                for(DependencyObject? a=e.OriginalSource as DependencyObject;a!=null && a!=shell;a=VisualTreeHelper.GetParent(a))
                    if(a is ButtonBase or TextBoxBase or Slider or ComboBox)return;
            }
            if(e.ClickCount==2){
                pos.Shift=default;pos.Scale=0;display.Menus.Remove(key);SaveDisplay();
                Position();e.Handled=true;return;
            }
            start=p;before=box;
            var inner=content is Viewbox vb?vb.Child:content;
            scale=box.Width/inner.RenderSize.Width;
            shell.CaptureMouse();shell.Cursor=sizing?Cursors.SizeNWSE:Cursors.SizeAll;e.Handled=true;
        };
        shell.PreviewMouseMove+=(_,e)=>{
            if(!shell.IsMouseCaptured)return;
            var delta=e.GetPosition(shell)-start;
            double w=shell.ActualWidth,h=shell.ActualHeight;
            double ratio=sizing?Math.Clamp(1+(delta.X*before.Width+delta.Y*before.Height)/
                (before.Width*before.Width+before.Height*before.Height),Math.Min(.55/scale,1),
                Math.Max(1,Math.Min(w/before.Width,h/before.Height))):1;
            if(sizing)pos.Scale=scale*ratio/GuiScale;
            pos.Shift=new(before.X+(sizing?0:delta.X)-(w-before.Width*ratio)/(right?1:2),
                before.Y+(sizing?0:delta.Y)-(h-before.Height*ratio)/2);
            Position();e.Handled=true;
        };
        shell.LostMouseCapture+=(_,e)=>{
            if(e.OriginalSource!=shell)return;
            shell.Cursor=null;
            if(sizing && pos.Scale>0){display.Menus[key]=pos.Scale;SaveDisplay();}
            sizing=false;
        };
        shell.PreviewMouseLeftButtonUp+=(_,e)=>{
            if(!shell.IsMouseCaptured)return;
            shell.ReleaseMouseCapture();e.Handled=true;
        };
        return shell;
    }
}
