// MIT License
//
// Copyright(c) 2023 Jordan Peck (jordan.me2@gmail.com)
// Copyright(c) 2023 Contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files(the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and / or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions :
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

// 2D OpenSimplex2 and the riverside-v1 surface from the bundled
// vendor/FastNoiseLite.js and js/world.js. Preserve JS signed 32-bit hashes.
namespace BlockPlacer.Gameplay;

public enum TerrainKind { Meadow, Woodland, Desert, Snow, Wetland, Grove, Volcanic }
public readonly record struct TerrainBiome(TerrainKind Kind,bool Underworld);

public sealed partial class RiverProfile(int seed,bool relief=false)
{
    public const int Sea=10,Snow=26;
    public bool SurfaceLandmarks {get;internal set;}=true;
    public bool SiteSupplies {get;internal set;}=true;
    public bool RegionalSites {get;internal set;}=true;
    // Keep the original starter bank and its tree halo clear of new growth.
    internal bool DistrictAt(int x,int z)=>RegionalSites && Fields &&
        (z is < -16 or >135 || Math.Abs(x-Section(z).Centre)>64);
    public bool RegionalTerrain {get;internal set;}=true;
    public bool VolcanicBiome {get;internal set;}=true;
    public bool ErodedCliffs {get;internal set;}=true;
    internal bool Eroded=>Fields && ErodedCliffs;
    internal bool Fields=>relief && RegionalTerrain && VolcanicBiome;
    readonly int ground=Child(seed,"ground"),hills=Child(seed,"hills"),river=Child(seed,"river-course"),
        heat=Child(seed,"heat"),wet=Child(seed,"wet"),caves=Child(seed,"caves");
    static int Child(int s,string tag){
        foreach(char c in tag)s=unchecked((s^c)*16777619);
        return s;
    }
    public double Hash(int x,int y,int z,int salt)=>unchecked((uint)(x*73856093^y*19349663^z*83492791^salt^seed)*2654435761u)/4294967296d;
    static readonly (double X,double Z)[] gradients=Enumerable.Range(0,128).Select(i=>{
        double angle=(i<120?7.5+15*(i%24):22.5+45*(i-120))*Math.PI/180;
        return Math.SinCos(angle);
    }).ToArray();

    static double Noise(int s,double x,double z){
        double skew=(x+z)*.36602540378443865;
        x+=skew;z+=skew;
        int i=(int)Math.Floor(x),j=(int)Math.Floor(z);
        const double g=.21132486540518712;
        x-=i;z-=j;
        double unskew=(x+z)*g;
        x-=unskew;z-=unskew;
        double Corner(int a,int b,double dx,double dz){
            double t=.5-dx*dx-dz*dz;
            if(t<=0)return 0;
            int hash=unchecked((s^a*501125321^b*1136930381)*0x27d4eb2d);
            var grad=gradients[((hash^(hash>>15))>>1)&127];
            return t*t*t*t*(grad.X*dx+grad.Z*dz);
        }
        return (Corner(i,j,x,z)+Corner(i+1,j+1,x+2*g-1,z+2*g-1)+
            (x>z?Corner(i+1,j,x+g-1,z+g):Corner(i,j+1,x+g,z+g-1)))*99.83685446303647;
    }
    public (double Centre,double Width) Section(int z)=>(64+34*Noise(river,0,z*.009)+9*Noise(river,0,z*2.7*.009),
        5.5+1.8*Noise(river,182*.009,z*.009));

    public int Surface(int x,int z)=>relief?Landform(x,z).Top:Lowland(x,z);
    double Basin(int x,int z)=>Noise(ground+71,x/288d,z/288d)+.19*Noise(ground+72,x/86d,z/86d);
    int Lowland(int x,int z){
        var r=Section(z);
        double bank=Math.Abs(x-r.Centre)-r.Width;
        if(bank<0)return Sea-1-(int)Math.Min(3,-bank*.65);
        double n=0,f=.012;
        for(int i=0;i<4;i++,f*=2)n+=Noise(ground+i,x*f,z*f)/(1<<i);
        n/=1.875;
        double high=Sea+2+n*7+Math.Max(0,Noise(hills,x*.004,z*.004))*14;
        if(relief && RegionalTerrain && bank>44){
            // Broad depressions decide where a lake belongs. Fade small scale
            // surface detail near the waterline so it cannot pepper a plain.
            double basin=Basin(x,z);
            double margin=Sea+(basin+.55)*6;
            double shore=margin+Math.Max(0,high-Sea-6)*.35;
            double dry=Math.Max(high,Sea+2+(n+.5)*2);
            double t0=Math.Clamp((shore-Sea-1)/5,0,1);
            double inland=shore+(dry-shore)*t0*t0*(3-2*t0);
            high+=(inland-high)*Math.Clamp((bank-44)/26,0,1);
        }
        double meadow=Sea+Math.Min(4,bank*.25)+n*Math.Min(2,bank*.12);
        double t=Math.Min(1,bank/29),blend=t*t*(3-2*t);
        return (int)Math.Floor(.5+meadow*(1-blend)+high*blend);
    }
    public double GroveNoise(double x,double z,int salt)=>Noise(caves^salt,x,z);
    // World-space mineral bands. Two skewed planes keep a continuous edge
    // over steps and around corners without projecting stripes down walls.
    public double GlowPatch(int x,int y,int z){
        double a=x+.59*y,b=z-.41*y;
        return .62*GroveNoise(a/17,b/17,7391)+.31*GroveNoise((x-y)/11d,(z+y)/11d,7392)
            +.12*GroveNoise((x+.3*z)/5,(z-.4*x+.5*y)/5,7393);
    }
    public double Glow(int x,int z)=>Noise(seed^0x49a15c,x*.064,z*.064);
    public double Heat(int x,int z)=>Noise(heat,x*.006,z*.006);
    public double Wet(int x,int z)=>Noise(wet,x*.008,z*.008);
    // Keep the sand and snow rules used by riverside-v1. The grassland
    // split follows the habitat boundaries in Bestiary, not region edges.
    public int SnowLine(int x,int z,double heat){
        if(!RegionalTerrain || !relief)return Snow;
        double cold=Noise(hills+79,x/590d,z/590d);
        return (int)Math.Round(63+18*cold+7*heat);
    }
    public TerrainBiome SurfaceBiome(int x,int z,int top,double heat)=>SurfaceBiome(x,z,top,heat,out _);
    internal TerrainBiome SurfaceBiome(int x,int z,int top,double heat,out double moisture){
        moisture=0;
        if(Fields && top>Sea && BurnZone(x,z,VentAt(x,z)))return new(TerrainKind.Volcanic,false);
        if(top>=SnowLine(x,z,heat))return new(TerrainKind.Snow,false);
        moisture=Wet(x,z);
        if(heat>.25 && moisture<-.1 && top<Snow-3)return new(TerrainKind.Desert,false);
        if(top<=Sea || moisture>.28)return new(TerrainKind.Wetland,false);
        return new(heat<-.1?TerrainKind.Woodland:TerrainKind.Meadow,false);
    }
    public bool Cave(int x,int y,int z)=>Math.Abs(Noise(caves,x*.06+y*.042,z*.06-y*.045))<.08 &&
        Math.Abs(Noise(caves+1,x*.038+z*.02,y*.096))<.39;
}
