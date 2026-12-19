using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace BlockPlacer.Workshop;

internal enum JointDisplay { Off,Vanish,On }

public sealed partial class WorkshopWindow
{
    const string jointFile="Workshop.joint-view.json";
    JointDisplay jointMode=JointDisplay.Vanish;

    // One bone in three states. Mirror its outline so a half-dotted tip
    // remains recognisable even when the stage is at its minimum width.
    sealed class JointIcon:FrameworkElement
    {
        static readonly Geometry half=Geometry.Parse(
            "M16,13.4 H8.6 C8,9 3,8.6 1.6,11.7 Q0.5,14.1 3,16 "+
            "Q0.5,17.9 1.6,20.3 C3,23.4 8,23 8.6,18.6 H16");
        static readonly Brush ivory=Ink("FFEBC4"),inlay=Ink("A77F50");
        static readonly Pen solid=new(ivory,2.1){LineJoin=PenLineJoin.Round};
        static readonly Pen dots=new(ivory,2.05){DashStyle=new DashStyle([.1,1.6],0),
            DashCap=PenLineCap.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        internal JointDisplay Mode;
        protected override void OnRender(DrawingContext dc){
            dc.PushTransform(new ScaleTransform(ActualWidth/32,ActualHeight/32));
            dc.PushTransform(new RotateTransform(-45,16,16));
            bool off=Mode==JointDisplay.Off,on=Mode==JointDisplay.On;
            dc.DrawGeometry(off?null:inlay,off?dots:solid,half);
            dc.PushTransform(new ScaleTransform(-1,1,16,16));
            dc.DrawGeometry(on?inlay:null,on?solid:dots,half);
            dc.Pop();dc.Pop();dc.Pop();
        }
    }

    // Two offset cells, with the current frame always in front.
    sealed class OnionIcon:FrameworkElement
    {
        static readonly Pen back=new(Ink("BEA989"),1.7),front=new(bright,2.1),
            blueBack=new(Ink("234C61"),1.7),blueFront=new(Ink("091F2C"),2.1);
        static readonly Brush shade=Ink("573E29"),blueShade=Ink("3682A7");
        internal bool Active;
        protected override void OnRender(DrawingContext dc){
            dc.DrawEllipse(null,Active?blueBack:back,new(9,14),7,7);
            dc.DrawEllipse(Active?blueShade:shade,Active?blueFront:front,new(14,9),7,7);
        }
    }

    sealed class MovementIcon:FrameworkElement
    {
        static readonly Geometry runner=Geometry.Parse(
            "M3,10 L7,6 12,7 16,12 21,11 M12,7 L9,14 14,17 13,22 M9,14 L5,18 1,17");
        static readonly Pen stroke=new(bright,2.35){LineJoin=PenLineJoin.Round,
            StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        protected override void OnRender(DrawingContext dc){
            dc.DrawEllipse(bright,null,new(15,3),2.55,2.55);
            dc.DrawGeometry(null,stroke,runner);
        }
    }

    // One shared input surface owns the pointer capture and the one-shot delay.
    // No polling while the pointer rests over the character or away from it.
    internal sealed class RigField:Grid
    {
        readonly WorkshopWindow host;
        readonly Fitting fit;
        readonly Links links;
        readonly Studio? maker;
        readonly Viewport3D viewport;
        readonly DispatcherTimer hide=new(){Interval=TimeSpan.FromSeconds(2)};
        internal readonly Button Toggle;
        internal readonly StackPanel Tools=new(){Orientation=Orientation.Horizontal,Margin=new Thickness(6),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
        readonly Button? onionButton;
        readonly OnionIcon onionIcon=new(){Width=23,Height=23};
        static readonly Brush onionActive=new LinearGradientBrush(Ink("84D8FF").Color,Ink("3493C7").Color,90);
        static readonly Brush onionEdge=Ink("A2DFFF");
        internal Action Camera=null!;
        readonly JointIcon icon=new(){Width=28,Height=28};

        Button AddTool(FrameworkElement image,Action click){
            var b=Pick(image,click);
            b.Padding=new Thickness(0);b.Width=b.Height=34;b.Margin=new Thickness(2);
            b.HorizontalContentAlignment=HorizontalAlignment.Center;
            ToolTipService.SetInitialShowDelay(b,260);
            ToolTipService.SetShowOnDisabled(b,true);
            Tools.Children.Add(b);
            return b;
        }
        void UpdateOnion(){
            if(maker==null || onionButton==null)return;
            onionButton.IsEnabled=!maker.Testing && host.jointMode!=JointDisplay.Off;
            bool on=maker.Onion;
            onionIcon.Active=on;onionIcon.InvalidateVisual();
            if(on){
                onionButton.Background=onionActive;onionButton.BorderBrush=onionEdge;
            }else{
                onionButton.ClearValue(BackgroundProperty);onionButton.ClearValue(Button.BorderBrushProperty);
            }
            AutomationProperties.SetName(onionButton,on?"Onion, On":"Onion, Off");
            onionButton.ToolTip=maker.Testing?"Onion skin · Stop movement preview first":
                !onionButton.IsEnabled?"Onion skin · Show joints first":
                on?"Onion skin · On\nHide the neighbouring poses":"Onion skin · Off\nShow poses two frames before and after";
        }
        bool held,dragging;
        MouseButton button;
        Point start,previous;
        Action<Point>? turn;

        internal RigField(WorkshopWindow host,Fitting fit,Links links,Viewport3D viewport,Studio? maker){
            this.host=host;this.fit=fit;this.links=links;this.maker=maker;this.viewport=viewport;
            Background=Ink("1C150F");ClipToBounds=true;
            Children.Add(new GridLines());Children.Add(viewport);Children.Add(links);
            fit.Updated=()=>{if(Shown)links.InvalidateVisual();};
            Toggle=AddTool(icon,Cycle);
            if(maker!=null)onionButton=AddTool(onionIcon,()=>{
                maker.ToggleOnion();UpdateOnion();
                if(host.jointMode==JointDisplay.Vanish){
                    hide.Stop();Show(true);Away();
                }
            });
            if(maker!=null){
                var movement=AddTool(new MovementIcon{Width=23,Height=23},maker.ToggleTest);
                maker.TestChanged=()=>{
                    UpdateOnion();
                    bool active=maker.Testing;
                    if(active){movement.Background=chosen;movement.BorderBrush=gold;}
                    else{movement.ClearValue(BackgroundProperty);movement.ClearValue(Button.BorderBrushProperty);}
                    AutomationProperties.SetName(movement,active?"Movement preview, On":"Movement preview, Off");
                    var k=host.keys;
                    movement.ToolTip=(active?"Stop movement preview":"Test movement")+
                        $"\n{k["forward"]} {k["left"]} {k["back"]} {k["right"]} to move · {k["previewJump"]} to jump";
                };
                maker.TestChanged();
            }
            hide.Tick+=(_,_)=>{
                hide.Stop();
                if(!held && host.jointMode==JointDisplay.Vanish)Show(false);
            };
            Loaded+=(_,_)=>{if(IsMouseOver)Hover(Mouse.GetPosition(this));else Away();};
            Unloaded+=(_,_)=>hide.Stop();
            Apply();
        }
        internal bool Shown=>links.Visibility==Visibility.Visible;
        void Show(bool show){
            if(show==Shown)return;
            links.Visibility=show?Visibility.Visible:Visibility.Hidden;
            if(show)links.InvalidateVisual();
        }
        void Apply(){
            hide.Stop();
            icon.Mode=host.jointMode;icon.InvalidateVisual();
            AutomationProperties.SetName(Toggle,"Bones, "+host.jointMode);
            Toggle.ToolTip=host.jointMode switch{
                JointDisplay.Off=>"Show bones · Off\nClick for Vanish",
                JointDisplay.Vanish=>"Show bones · Vanish\nHide after two seconds away. Click to keep them on.",
                _=>"Show bones · On\nClick to turn them off"};
            UpdateOnion();
            Show(host.jointMode!=JointDisplay.Off);
            Away();
        }
        void Cycle(){
            host.jointMode=host.jointMode switch{
                JointDisplay.Off=>JointDisplay.Vanish,JointDisplay.Vanish=>JointDisplay.On,_=>JointDisplay.Off};
            host.SaveLocal(jointFile,host.jointMode.ToString());
            Apply();
        }
        void Away(){
            if(!held && host.jointMode==JointDisplay.Vanish && Shown && IsLoaded && !hide.IsEnabled)hide.Start();
        }
        void Hover(Point p){
            var joint=Shown?links.At(p):null;
            if(maker!=null)Cursor=!maker.Testing && joint!=null?Cursors.Hand:Cursors.Arrow;
            if(host.jointMode!=JointDisplay.Vanish)return;
            if(joint!=null || fit.Pick(p,true)!=null){
                hide.Stop();Show(true);
            }else Away();
        }
        protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);Away();}
        protected override void OnMouseDown(MouseButtonEventArgs e){
            base.OnMouseDown(e);
            if(!held && CaptureMouse())Begin(e.GetPosition(this),e.ChangedButton);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);MovePointer(e.GetPosition(this));
        }
        protected override void OnMouseUp(MouseButtonEventArgs e){
            base.OnMouseUp(e);
            if(held && button==e.ChangedButton)End(e.GetPosition(this),Keyboard.Modifiers);
        }
        protected override void OnLostMouseCapture(MouseEventArgs e){
            base.OnLostMouseCapture(e);
            if(turn!=null)maker!.Doc.EndDrag();
            turn=null;held=false;Away();
        }
        internal void Begin(Point p,MouseButton mouseButton){
            start=previous=p;dragging=false;held=true;button=mouseButton;
            hide.Stop();Hover(p);
        }
        internal void MovePointer(Point here){
            if(!held){Hover(here);return;}
            if(!dragging && (here-start).Length<4)return;
            if(!dragging && maker!=null && button==MouseButton.Left && viewport.Camera is OrthographicCamera camera){
                var eye=-camera.LookDirection;
                turn=maker.BeginTurn(start,new((float)eye.X,(float)eye.Y,(float)eye.Z));
            }
            dragging=true;
            if(turn!=null){turn(here);return;}
            Vector move=here-previous;previous=here;
            if(button==MouseButton.Right || button==MouseButton.Middle)host.pan+=move;
            else{
                host.PlayerAngle=(host.PlayerAngle-move.X*.65+360)%360;
                host.tilt=Math.Clamp(host.tilt+move.Y*.45,-89.9,89.9);
                if(maker==null || maker.Testing){fit.Wake();host.Animate();}
            }
            Camera();
        }
        internal void End(Point p,ModifierKeys keys){
            ReleaseMouseCapture();
            Hover(p);
            if(dragging || maker?.Testing==true || button!=MouseButton.Left)return;
            var bone=Shown && (maker!=null || !host.blockMode)?links.At(p):null;
            var hit=bone==null?fit.Pick(p,maker!=null):(bone,0);
            if(hit is {} choice){
                if(maker!=null)maker.Select(choice.Item1,keys);
                else host.SelectFromEditor(choice.Item1,choice.Item2);
            }
        }
    }
}
