using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static SolidColorBrush Ink(string colour)=>new((Color)ColorConverter.ConvertFromString("#"+colour));
    static readonly Brush bright=Ink("FFE8BD"),gold=Ink("FFCE53"),muted=Ink("CFB796"),rim=Ink("916833");
    readonly Grid terrain=new(),root=new();
    readonly Border overlay=new(){Background=Ink("800D0805"),Padding=new Thickness(18)};
    readonly TextBlock notice=Text("",15);
    readonly Border noticePanel=new();
    static StackPanel Line()=>new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    static TextBlock Text(string s,double size=15,Brush? colour=null,bool bold=false)=>new(){
        Text=s,FontSize=size,Foreground=colour??bright,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,3,5,3)};
    static readonly Brush earth=Earth("panel",482,156),chosen=Earth("selected",188,144);
    static readonly Brush wornEdge=new LinearGradientBrush(new GradientStopCollection{
        new(Ink("A98551").Color,0),new(Ink("60472D").Color,.09),new(Ink("423421").Color,.16),
        new(Ink("937653").Color,.27),new(Ink("553D21").Color,.44),new(Ink("AE905B").Color,.55),
        new(Ink("5B432D").Color,.63),new(Ink("42301F").Color,.85),new(Ink("A97B3E").Color,1)},107);
    static Brush Earth(string file,int w,int h)
    {
        var bitmap=new System.Windows.Media.Imaging.BitmapImage(new Uri(
            "pack://application:,,,/BlockPlacer;component/Art/"+file+".png"));
        var texture=new ImageBrush(bitmap){TileMode=TileMode.FlipXY,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,w,h)};
        texture.Freeze();
        return texture;
    }
    static Border Plate(UIElement item,int pad=6)=>new Patina{
        Background=earth,
        BorderBrush=wornEdge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),
        Padding=new Thickness(pad),Margin=new Thickness(3),Child=item};
    static Button Pick(object content,Action onClick,bool selected=false)
    {
        var b=new Button{Content=content,FontSize=14};
        if(selected){b.BorderBrush=gold;b.Background=chosen;b.Foreground=gold;}
        b.Click+=(_,_)=>onClick();
        return b;
    }

    void CreateLayout()
    {
        Resources=new ResourceDictionary{Source=new Uri("/BlockPlacer;component/Tiles.xaml",UriKind.Relative)};
        // WPF puts automatic tooltips in a separate popup tree.
        Application.Current.Resources[typeof(ToolTip)]=Resources[typeof(ToolTip)];
        FontFamily=new FontFamily("Segoe UI");
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        Content=MasterFrame.Wrap(this,root);
        terrain.Background=new LinearGradientBrush(Color.FromRgb(98,163,196),Color.FromRgb(249,207,137),90);
        var vignette=new RadialGradientBrush{RadiusX=.74,RadiusY=.78};
        vignette.GradientStops.Add(new GradientStop(Color.FromArgb(0,25,10,3),.32));
        vignette.GradientStops.Add(new GradientStop(Color.FromArgb(99,25,10,3),1));
        terrain.Children.Add(new Border{Background=vignette,IsHitTestVisible=false});
        root.Children.Add(terrain);
        root.Children.Add(overlay);
        noticePanel.Child=Plate(notice,6);noticePanel.Visibility=Visibility.Collapsed;
        noticePanel.VerticalAlignment=VerticalAlignment.Top;noticePanel.HorizontalAlignment=HorizontalAlignment.Center;
        noticePanel.IsHitTestVisible=false;noticePanel.Margin=new Thickness(0,56,0,0);root.Children.Add(noticePanel);
    }

    void Rebuild()
    {
        CloseScene();
        if(field!=null)field.View.Visibility=outdoorHud.Visibility=Visibility.Visible;
        OutdoorLayout();
    }

}
