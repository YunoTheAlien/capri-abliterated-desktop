using BlockPlacer.Gameplay;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // One surface mesh for all nearby swimmers. The water pass tints it
    // with the same colour as the submerged part of the animal.
    static readonly Material wakePaint=PaintWake();
    static Material PaintWake(){
        var paint=new EmissiveMaterial(new SolidColorBrush(Color.FromArgb(126,148,206,228)));
        paint.Freeze();
        return paint;
    }
    readonly ModelVisual3D wake=new();
    double nextRipple;
    internal int RipplePixels=>wake.Content is GeometryModel3D {Geometry:MeshGeometry3D mesh}?mesh.Positions.Count/4:0;

    void ShowRipples(double t){
        if(t<nextRipple && nextRipple-t<=.11)return;
        nextRipple=t+.09;
        MeshGeometry3D? mesh=null;
        foreach(var a in land.Animals.Nearby){
            if(!a.Out || !a.Swimming || !inView.Contains(a.Id) || !visibleAnimals.ContainsKey(a.Id) ||
                (a.Feet-CameraEye).LengthSquared()>14*14)continue;
            var at=Cell.At(a.Feet);
            if(land.Block(at)!=Tile.Water || land.Block(at.X,at.Y+1,at.Z)==Tile.Water)continue;
            double y=at.Y+Valley.WaterSurface+.012,dx=Math.Sin(a.Heading),dz=Math.Cos(a.Heading);
            double radius=Math.Clamp(a.Form.Radius*1.35,.35,1.5);
            // Short broken arcs spread from either flank with alternating strokes.
            for(int side=-1;side<=1;side+=2)for(int row=0;row<2;row++){
                double phase=(t*1.12+(a.Id&15)/16d+row*.5+side*.08+1)%1;
                int count=2+(int)(radius*4);
                for(int i=-count;i<=count;i++){
                    if((i+row*2+side)%5==0)continue;
                    double forward=i*.125-phase*.38;
                    double across=side*(radius*(.94+.5*phase)-.13*i*i/(count*count));
                    double x=a.Feet.X+dx*forward+dz*across,z=a.Feet.Z+dz*forward-dx*across;
                    int u=(int)Math.Floor(x),v=(int)Math.Floor(z);
                    if(land.Block(u,at.Y,v)!=Tile.Water || land.Block(u,at.Y+1,v)==Tile.Water)continue;
                    double half=.0625*(1-phase*.65);
                    double l=Math.Max(u,x-half),r=Math.Min(u+1,x+half);
                    double b=Math.Max(v,z-half),f=Math.Min(v+1,z+half);
                    mesh??=new();
                    int n=mesh.Positions.Count;
                    mesh.Positions.Add(new(l,y,b));mesh.Positions.Add(new(l,y,f));
                    mesh.Positions.Add(new(r,y,f));mesh.Positions.Add(new(r,y,b));
                    var indices=mesh.TriangleIndices;
                    indices.Add(n);indices.Add(n+1);indices.Add(n+2);
                    indices.Add(n);indices.Add(n+2);indices.Add(n+3);
                }
            }
        }
        if(mesh==null){
            if(wake.Content!=null){fauna.Children.Remove(wake);wake.Content=null;}
            return;
        }
        mesh.Freeze();
        if(wake.Content==null)fauna.Children.Add(wake);
        wake.Content=new GeometryModel3D(mesh,wakePaint);
    }
}
