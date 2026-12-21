using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // One WPF clock per displayed liquid material. All faces share its frame.
    // Decode once at the reviewer cadence, without advancing simulation time.
    internal static ImageBrush LiquidBrush(string name)=>LiquidBrush(name,out _);
    internal static ImageBrush LiquidBrush(string name,out System.Windows.Media.Animation.AnimationClock clock){
        bool below=name=="subsurface";
        var source=Art(below?"water":name);
        if(source.PixelWidth!=16 || source.PixelHeight!=384)throw new InvalidOperationException(name);
        var frames=new System.Windows.Media.Animation.ObjectAnimationUsingKeyFrames{
            Duration=TimeSpan.FromMilliseconds(24*130),
            RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever
        };
        var brush=new ImageBrush{TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new(0,0,1,1)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        for(int i=0;i<24;i++){
            var frame=new CroppedBitmap(source,new Int32Rect(0,i*16,16,16));
            var bitmap=PixelTile(Pixels(frame));
            if(i==0)brush.ImageSource=bitmap;
            frames.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteObjectKeyFrame(bitmap,
                System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i*130))));
        }
        if(below)brush.Opacity=.82;
        else if(name is "amber" or "turquoise" or "purple" or "deep-water")brush.Opacity=.56;
        clock=frames.CreateClock();
        brush.ApplyAnimationClock(ImageBrush.ImageSourceProperty,clock);
        return brush;
    }
}

public sealed partial class WorkshopWindow
{
    readonly Border immersion=new(){Visibility=Visibility.Collapsed,Background=new RadialGradientBrush{
        GradientOrigin=new Point(.5,.4),Center=new Point(.5,.45),RadiusX=.71,RadiusY=.77,
        GradientStops=new GradientStopCollection{new(Color.FromArgb(58,8,131,154),0),
            new(Color.FromArgb(122,5,81,115),.69),new(Color.FromArgb(197,3,36,67),1)}}};
    readonly TextBlock depthLabel=Text("",14,Ink("C7F6FF"),true);
    Border depthPlate=null!;
    internal bool Underwater=>immersion.Visibility==Visibility.Visible;
    int lastDepth=-1;
    void WaterHud(){
        outdoorHud.Children.Add(immersion);
        depthPlate=Plate(depthLabel,4);depthPlate.Visibility=Visibility.Collapsed;
        depthPlate.HorizontalAlignment=HorizontalAlignment.Left;
        depthPlate.VerticalAlignment=VerticalAlignment.Top;
        depthPlate.Margin=new Thickness(12);
        outdoorHud.Children.Add(depthPlate);
    }
    void WaterLevel(){
        var depth=Land.Submersion(Walker.Eye());
        int tenths=depth>0?Math.Max(1,(int)Math.Round(depth*10)):0;
        if(tenths==lastDepth)return;
        lastDepth=tenths;
        outingLabel.Margin=new Thickness(8,tenths>0?52:10,8,0);
        depthPlate.Visibility=immersion.Visibility=tenths==0?Visibility.Collapsed:Visibility.Visible;
        if(tenths>0)depthLabel.Text="≋   Underwater   ·   "+(tenths>=320?"32+":(tenths*.1).ToString("0.0"))+" m";
    }
}
