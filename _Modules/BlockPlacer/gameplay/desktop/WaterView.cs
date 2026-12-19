using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Share one four-block ripple pattern. Use a separate, lighter underside so
    // looking up from the river shows the boundary even with dark terrain behind it.
    static Brush WaterBrush(bool below,PoolColour tint=PoolColour.Natural){
        const int size=128;
        var pixels=new uint[size*size];
        uint baseColour=below?0x884AB5CF:0x962382AB;
        Array.Fill(pixels,baseColour);
        var random=new Random(715);
        for(int i=0;i<160;i++){
            int x=random.Next(size),z=random.Next(size),width=random.Next(3,16);
            uint colour=(i%5) switch{
                0=>0x732FA6BE,1=>0x90237F9C,2=>0x87256088,3=>0x90439FBB,_=>0x6E68CCD8
            };
            for(int u=0;u<width;u++)for(int v=0;v<2;v++)
                pixels[((z+v+(u>width*.6?1:0))%size)*size+(x+u)%size]=colour;
            if(i%7==0)for(int u=0;u<width/2;u++)
                pixels[((z+1)%size)*size+(x+u)%size]=below?0xCEE1FFFF:0xB5BCEFFF;
        }
        if(tint!=PoolColour.Natural){
            for(int i=0;i<pixels.Length;i++){
                uint alpha=pixels[i]&0xFF000000;
                bool glint=alpha>=0xB5000000;
                pixels[i]=alpha|(tint==PoolColour.Amber
                    ?glint?0xFFF9BBu:0x40FF8010u
                    :tint==PoolColour.Purple?glint?0xFFE9FFu:0x409F4AFFu
                    :glint?0xC0F9F1u:0x10BCB6u);
            }
        }
        var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
        var brush=new ImageBrush(bitmap);
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        brush.Freeze();return brush;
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
        depthPlate.Visibility=immersion.Visibility=tenths==0?Visibility.Collapsed:Visibility.Visible;
        if(tenths>0)depthLabel.Text="≋   Underwater   ·   "+(tenths>=320?"32+":(tenths*.1).ToString("0.0"))+" m";
    }
}
