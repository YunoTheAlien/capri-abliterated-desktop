using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // At most eight candidates per meshed region, three live lights per
    // camera. No ticking vegetation, pool scans, shadow maps or per-tile lights.
    readonly record struct Glow(Point3D At,Color Tint,double Reach);
    readonly PointLight[] lamps=[new(),new(),new()];
    readonly ModelVisual3D localLight=new();
    Cell? sample;
    static void Gather(ref Glow[]? sources,Tile tile,int x,int y,int z,PoolColour water=PoolColour.Natural){
        var (tint,reach)=tile switch{
            Lava=>(0xFF7428,17),
            Water when water==PoolColour.Amber=>(0xFF973E,11),
            Water when water==PoolColour.Purple=>(0xC075FF,11),
            Water when water==PoolColour.Turquoise=>(0x42BDB3,8),
            Water=>(0x488BB0,7),
            GlowGills or GlowRim or Starcap=>(0xFF90CC,10),
            Lightvine or GlowReed=>(0x5DDACA,6),
            GlowingSeaCucumber=>(0x4AC8FF,6),
            _=>(0x4FDBFF,10)
        };
        sources??=new Glow[8];
        int i=((x&8)>>3)|((y&8)>>2)|((z&8)>>1);
        if(sources[i].Reach>=reach)return;
        double height=tile is Lava or Water?1.7:tile==GlowGills?-.2:.6;
        sources[i]=new(new(x+.5,y+height,z+.5),
            Color.FromRgb((byte)(tint>>16),(byte)(tint>>8),(byte)tint),reach);
    }
    void Illuminate(){
        var eye=camera.Position;
        if(!land.AtGroves((int)eye.Y)){
            localLight.Content=null;sample=null;return;
        }
        var cell=new Cell((int)Math.Floor(eye.X/3),(int)Math.Floor(eye.Y/3),(int)Math.Floor(eye.Z/3));
        if(cell==sample)return;
        sample=cell;
        var active=new Model3DGroup();
        int count=0;
        foreach(var lamp in lamps){
            Glow next=default;
            double best=1.6;
            foreach(var key in shown.Keys){
                if(cache[key].Sources is not {} candidates)continue;
                foreach(var c in candidates){
                    if(c.Reach==0)continue;
                    double score=(c.At-eye).LengthSquared/(c.Reach*c.Reach);
                    if(score>=best)continue;
                    int j=0;
                    while(j<count && (lamps[j].Position-c.At).LengthSquared>=36)j++;
                    if(j<count)continue;
                    next=c;best=score;
                }
            }
            if(next.Reach==0)break;
            lamp.Position=next.At;lamp.Color=next.Tint;lamp.Range=next.Reach;
            lamp.ConstantAttenuation=.65;lamp.QuadraticAttenuation=6/(next.Reach*next.Reach);
            active.Children.Add(lamp);count++;
        }
        localLight.Content=active;
    }
}
