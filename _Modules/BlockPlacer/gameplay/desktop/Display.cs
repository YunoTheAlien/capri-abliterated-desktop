using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    const string DisplayFile="display.json";
    enum ScreenMode { Windowed,Borderless,Full }
    sealed class DisplayPreferences
    {
        public ScreenMode Mode {get;set;}
        public int Resolution {get;set;}
        public int Percent {get;set;}=100;
        public Dictionary<string,double> Menus {get;set;}=[];
    }
    static readonly (int W,int H)[] sizes=[(1180,760),(1280,720),(1366,768),(1600,900),(1920,1080),(2560,1440),(3840,2160),(960,600)];
    DisplayPreferences display=new();
    internal double GuiScale=>display.Percent*.01;
    WindowChrome? normalChrome;
    Rect restoreBounds;
    bool wasMaximized;
    void SaveDisplay()=>SaveLocal(DisplayFile,display);
    void LoadDisplay(){
        normalChrome=WindowChrome.GetWindowChrome(this);
        if(LoadLocal<DisplayPreferences>(DisplayFile) is not {} saved)return;
        if(!Enum.IsDefined(saved.Mode) || (uint)saved.Resolution>=sizes.Length || saved.Percent is <65 or >165 ||
            saved.Menus==null || saved.Menus.Values.Any(n=>!double.IsFinite(n) || n<=0 || n>20))return;
        display=saved;
        if(display.Resolution!=0 || display.Mode!=ScreenMode.Windowed)
            Loaded+=(_,_)=>ApplyScreen();
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorBounds {
        public int Size,Left,Top,Right,Bottom,WorkLeft,WorkTop,WorkRight,WorkBottom,Flags;
    }
    [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint nearest);
    [DllImport("user32.dll")]static extern bool GetMonitorInfoW(IntPtr monitor,ref MonitorBounds info);
    void ApplyScreen(){
        var dpi=VisualTreeHelper.GetDpi(this);
        var info=new MonitorBounds{Size=Marshal.SizeOf<MonitorBounds>()};
        var monitor=MonitorFromWindow(new WindowInteropHelper(this).Handle,2);
        if(!GetMonitorInfoW(monitor,ref info))return;
        var screen=new Rect(info.Left/dpi.DpiScaleX,info.Top/dpi.DpiScaleY,
            (info.Right-info.Left)/dpi.DpiScaleX,(info.Bottom-info.Top)/dpi.DpiScaleY);
        var work=new Rect(info.WorkLeft/dpi.DpiScaleX,info.WorkTop/dpi.DpiScaleY,
            (info.WorkRight-info.WorkLeft)/dpi.DpiScaleX,(info.WorkBottom-info.WorkTop)/dpi.DpiScaleY);
        bool windowed=display.Mode==ScreenMode.Windowed;
        var frame=(Grid)Content;
        var host=(Border)frame.Children[1];
        if(!windowed && restoreBounds.Width==0){
            wasMaximized=WindowState==WindowState.Maximized;
            restoreBounds=RestoreBounds;
            if(restoreBounds.IsEmpty || !double.IsFinite(restoreBounds.Left))
                restoreBounds=new Rect(work.Left,work.Top,Width,Height);
        }
        WindowState=WindowState.Normal;
        WindowChrome.SetWindowChrome(this,windowed?normalChrome:null);
        ResizeMode=windowed?ResizeMode.CanResize:ResizeMode.NoResize;
        frame.Children[0].Visibility=frame.Children[2].Visibility=windowed?Visibility.Visible:Visibility.Collapsed;
        host.Margin=windowed?new Thickness(7,48,7,7):new Thickness(0);
        var (w,h)=sizes[display.Resolution];
        if(host.Child is Viewbox box){box.Child=null;host.Child=root;}
        root.Width=root.Height=double.NaN;
        if(display.Mode==ScreenMode.Full){
            // A fixed game canvas, scaled to fit without changing the desktop
            // mode. Borderless instead lays out at the monitor's native size.
            host.Child=null;root.Width=w;root.Height=h;
            host.Child=new Viewbox{Child=root,Stretch=Stretch.Uniform};
        }
        if(windowed){
            bool restoring=restoreBounds.Width>0;
            double width=restoring?restoreBounds.Width:w/dpi.DpiScaleX;
            double height=restoring?restoreBounds.Height:h/dpi.DpiScaleY;
            Width=Math.Max(MinWidth,Math.Min(width,work.Width));
            Height=Math.Max(MinHeight,Math.Min(height,work.Height));
            Left=restoring?restoreBounds.Left:work.Left+(work.Width-Width)*.5;
            Top=restoring?restoreBounds.Top:work.Top+(work.Height-Height)*.5;
            if(restoring && wasMaximized)WindowState=WindowState.Maximized;
            restoreBounds=default;
        }else{
            Left=screen.Left;Top=screen.Top;Width=screen.Width;Height=screen.Height;
        }
    }
    void DisplayRows(StackPanel body){
        var group=new StackPanel();
        var modes=TableLine(114,0,119);
        void Mode(int index,string label,ScreenMode mode){
            var button=OptionButton(label,()=>{
                if(display.Mode==mode)return;
                display.Mode=mode;ApplyScreen();SaveDisplay();DrawSettings();
            },display.Mode==mode);
            At(modes,index,button);
        }
        Mode(0,"Windowed",ScreenMode.Windowed);
        Mode(1,"Windowed full screen",ScreenMode.Borderless);
        Mode(2,"Full screen",ScreenMode.Full);
        group.Children.Add(modes);
        var res=TableLine(105,42,0,42);
        At(res,0,Text("Resolution",14,bright,true));
        var size=sizes[display.Resolution];
        var value=Text(display.Mode==ScreenMode.Borderless?"Desktop":$"{size.W} × {size.H}",14,gold,true);
        value.HorizontalAlignment=HorizontalAlignment.Center;
        At(res,2,value);
        void Step(int column,int direction){
            var button=OptionButton(direction<0?"‹":"›",()=>{
                display.Resolution=(display.Resolution+direction+sizes.Length)%sizes.Length;
                ApplyScreen();SaveDisplay();DrawSettings();
            });
            button.IsEnabled=display.Mode!=ScreenMode.Borderless;
            AutomationProperties.SetName(button,direction<0?"Previous resolution":"Next resolution");
            At(res,column,button);
        }
        Step(1,-1);Step(3,1);
        group.Children.Add(res);
        var row=TableLine(105,0,54);row.Height=34;
        At(row,0,Text("GUI scale",14,bright,true));
        var percent=Text(display.Percent+"%",14,gold,true);
        var slider=new Slider{Minimum=70,Maximum=160,Value=display.Percent,TickFrequency=5,
            VerticalAlignment=VerticalAlignment.Center,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(6)};
        AutomationProperties.SetName(slider,"GUI scale");
        slider.ValueChanged+=(_,_)=>{
            display.Percent=(int)Math.Round(slider.Value);
            percent.Text=display.Percent+"%";ArrangeVitals();
            // Avoid moving the slider under the cursor mid-drag.
            if(!slider.IsMouseCaptureWithin)Finish();
        };
        void Finish(){
            SaveDisplay();
            if(overlay.Child is FrameworkElement{Tag:Action position})position();
        }
        slider.LostMouseCapture+=(_,_)=>Finish();
        At(row,1,slider);At(row,2,percent);group.Children.Add(row);
        body.Children.Add(WornPanel(group,2));
    }
    void ResetDisplay(){
        display=new();placements.Clear();ApplyScreen();SaveDisplay();ArrangeVitals();
    }
}
