using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    const string QuartzFaces="star-facets";
    // Two cuts, each with four faces in a single cached material. Embedded
    // cloudy streaks follow the grain, not the triangle split or camera.
    static Material QuartzMaterial(){
        const int width=128,height=32;
        var pixels=new uint[width*height];
        var ramp=PlantRamp("plant-star-quartz").Select(s=>Convert.ToUInt32(s[1..],16)).ToArray();
        var random=new Random(3271);
        for(int face=0;face<8;face++){
            double light=(face%4) switch{0=>.13,1=>-.16,2=>.03,_=>-.08};
            var inclusions=new double[6,10];
            for(int x=0;x<6;x++)for(int y=0;y<10;y++)inclusions[x,y]=random.NextDouble()-.5;
            for(int y=0;y<height;y++)for(int x=0;x<16;x++){
                double u=x/4d,v=y/4d;
                int a=(int)u,b=(int)v;
                double Row(int k)=>inclusions[a,k]*(1-u+a)+inclusions[a+1,k]*(u-a);
                double cloud=Row(b)*(1-v+b)+Row(b+1)*(v-b);
                double grit=random.NextDouble()-.5;
                double edge=x is 0 or 15?.25:x==1?.08:0;
                double vein=Math.Abs(y-19+x*.52+cloud*3-(face%3)*3);
                double flash=vein<.56?.27:vein<1.7?.095:0;
                if(random.NextDouble()<.016)flash+=.31;
                double tip=y<11?.17:0;
                double value=Math.Clamp(.59+light+tip+edge+flash+.44*cloud+.13*grit-y*.011,0,1);
                // Slate inclusions at the root, clear blue sides, milky tips.
                uint tint=ramp[Math.Clamp((int)(value*ramp.Length),0,ramp.Length-1)];
                uint alpha=(uint)Math.Clamp(155+1.7*y+cloud*62+grit*26+(edge+flash+tip)*140,112,245);
                pixels[y*width+face*16+x]=alpha<<24|tint;
            }
        }
        var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
        var brush=new ImageBrush(bitmap){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        var sheen=brush.Clone();
        sheen.Opacity=.22;
        var material=new MaterialGroup{Children={new DiffuseMaterial(brush),new EmissiveMaterial(sheen)}};
        material.Freeze();
        return material;
    }

    // Reuse the atlas silhouette and highlights. Break up transmitted light
    // with thin ripples in glass and cloudier, less transparent inclusions in ice.
    static ImageBrush? glassVeil,iceVeil;
    internal static ImageBrush ShardVeil(bool ice){
        ref var cached=ref (ice?ref iceVeil:ref glassVeil);
        if(cached!=null)return cached;
        const int n=48;
        var random=new Random(ice?628:829);
        var pixels=new uint[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            double fleck=random.NextDouble()-.5;
            double band=Math.Sin((x+.78*y+fleck)*.92);
            double cloud=Math.Cos(x*.41+Math.Sin(y*.67)*1.3);
            uint a=(uint)Math.Clamp((ice?198:176)+band*18+cloud*(ice?26:12)+fleck*56,112,240);
            pixels[n*y+x]=(a<<24)|0xffffff;
        }
        var map=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,4*n);
        var veil=new ImageBrush(map);
        veil.Freeze();
        return cached=veil;
    }
}
