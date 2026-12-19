using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlockPlacer.Workshop;

// The workshop shares the same hand-worn frame art as the original directory.
// Keep corners at native scale and repeat the uneven strips along long edges.
public sealed class Patina : Border
{
    static ImageBrush[] Frame(string name)
    {
        var image=new BitmapImage(new Uri("pack://application:,,,/BlockPlacer;component/Art/"+name+".png"));
        const int c=10;
        int w=image.PixelWidth,h=image.PixelHeight;
        int[] x=[0,c,w-c,w],y=[0,c,h-c,h];
        var result=new ImageBrush[9];
        for(int j=0;j<3;j++)for(int i=0;i<3;i++){
            if(i==1 && j==1)continue;
            int width=x[i+1]-x[i],height=y[j+1]-y[j];
            var brush=new ImageBrush(new CroppedBitmap(image,new Int32Rect(x[i],y[j],width,height))){
                TileMode=TileMode.FlipXY,ViewportUnits=BrushMappingMode.Absolute,
                Viewport=new Rect(0,0,width*.72,height*.72)};
            brush.Freeze();result[j*3+i]=brush;
        }
        return result;
    }
    static readonly ImageBrush[] panels=Frame("panel-rim"),slots=Frame("slot-rim");
    static readonly Brush tint=new SolidColorBrush(Color.FromArgb(99,14,9,5));
    public bool Distressed {get;set;}
    static readonly Brush shine=new SolidColorBrush(Color.FromArgb(93,236,192,117));
    static readonly Brush scuff=new SolidColorBrush(Color.FromArgb(180,29,15,5));
    // Keep the worn metal on the rim, away from lettering. Use stable chips at each size.
    static void Wear(DrawingContext dc,double length,int seed){
        for(double x=9;x<length-12;){
            seed=unchecked(seed*1664525+1013904223);
            double run=Math.Min(length-7-x,2+((seed>>8)&15));
            var light=(seed&1)==0;
            dc.DrawRectangle(light?shine:scuff,null,new Rect(x,.4,run,light ? .85 : 1.4));
            if((seed&4)>0)dc.DrawRectangle(scuff,null,new Rect(x+1,1.25,1.5,1));
            x+=run+2+((seed>>16)&7);
        }
    }
    static void WeatherEdges(DrawingContext dc,double w,double h){
        Wear(dc,w,31);
        dc.PushTransform(new MatrixTransform(-1,0,0,-1,w,h));Wear(dc,w,17);dc.Pop();
        dc.PushTransform(new MatrixTransform(0,1,1,0,0,0));Wear(dc,h,61);dc.Pop();
        dc.PushTransform(new MatrixTransform(0,-1,-1,0,w,h));Wear(dc,h,13);dc.Pop();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w=RenderSize.Width,h=RenderSize.Height;
        if(Math.Min(w,h)<18)return;
        var art=h<80?slots:panels;
        dc.DrawRoundedRectangle(tint,null,new Rect(RenderSize),6,6);
        const double c=7.2;
        // TileBrush's absolute viewport is local to the drawing context.
        for(int j=0;j<3;j++)for(int i=0;i<3;i++){
            if(i==1 && j==1)continue;
            dc.PushTransform(new TranslateTransform(i==0?0:i==1?c:w-c,j==0?0:j==1?c:h-c));
            dc.DrawRectangle(art[3*j+i],null,new Rect(0,0,i==1?w-c*2:c,j==1?h-c*2:c));
            dc.Pop();
        }
        if(Distressed)WeatherEdges(dc,w,h);
    }
}
