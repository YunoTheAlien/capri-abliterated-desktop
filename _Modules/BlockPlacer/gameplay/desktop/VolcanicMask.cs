using System.Windows.Media.Media3D;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    const string LavaRock="lava-rock/";
    static readonly string[] cinder=Enumerable.Range(0,4).Select(i=>LavaRock+(char)('A'+i)).ToArray();
    static bool Veined(string name)=>name.StartsWith(LavaRock,StringComparison.Ordinal);

    string VolcanicFace(Cell at){
        var (x,y,z)=at;
        var profile=land.Profile;
        // Select whole blocks in small groups. A cool stretch can run right
        // up to the lava. The exposed face never decides whether a block cracks.
        double heat=profile.GroveNoise((x+.41*y)/6d,(z-.37*y)/6d,9745);
        if(heat<.39 || !land.NearCraterLava(at))return "grove-basalt";
        return cinder[(int)(profile.Hash(x,y,z,9746)*4)];
    }

    internal static (int[] Rock,int[] Light) LavaPixels(int turn){
        var stone=Pixels(Art("grove-basalt"));
        var vein=Pixels(Art("grove-cinder-vein"));
        var light=new int[256];
        var sparks=Emission("cinder-vein");
        // The reviewed Cinder Vein palette has a cool host rock and a warm
        // crack, including the dim crust around the original glowing pixels.
        for(int i=0;i<vein.Length;i++){
            int pixel=vein[i];
            if(((pixel>>16)&255)<=(pixel&255))continue;
            int x=i%16,y=i/16;
            int j=turn switch{0=>i,1=>16*x+15-y,2=>255-i,_=>16*(15-x)+y};
            stone[j]=pixel;
            if(sparks.Contains((byte)i))light[j]=pixel;
        }
        return (stone,light);
    }

    static Material LavaRockPaint(string name){
        var (rock,glow)=LavaPixels(name[^1]-'A');
        static ImageBrush Brush(int[] pixels){
            var brush=new ImageBrush(PixelTile(pixels));
            RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
            return brush;
        }
        var paint=new MaterialGroup{Children={new DiffuseMaterial(Brush(rock)),new EmissiveMaterial(Brush(glow))}};
        paint.Freeze();
        return paint;
    }
}
