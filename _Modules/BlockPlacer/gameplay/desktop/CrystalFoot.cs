using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    const string CrystalFoot="crystal-foot";

    // A single strip from mineral to scree to clear. The supporting face
    // stays visible through the fringe, including snow lips and cave variants.
    static Material CrystalFootMaterial(){
        const int w=64,h=16;
        var pixels=new uint[w*h];
        var rng=new Random(3278);
        for(int x=0;x<w;x++){
            double seam=rng.NextDouble()-.5;
            for(int y=0;y<h;y++){
                double grain=rng.NextDouble()-.5;
                double t=Math.Clamp((y+seam*2+grain*3)/15,0,1);
                double core=Math.Max(0,1-t*1.7);
                double fleck=grain>.39 && y<11?45:0;
                double value=grain*29+seam*19+fleck;
                uint r=(uint)(65-19*core+value);
                uint g=(uint)(62+45*core+value);
                uint b=(uint)(73+88*core+value);
                uint alpha=y==h-1?0:(uint)(250*(1-t*t*(3-2*t)));
                pixels[y*w+x]=(alpha<<24)|(r<<16)|(g<<8)|b;
            }
        }
        var strip=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        var brush=new ImageBrush(strip){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,w,h)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        var material=new DiffuseMaterial(brush);
        material.Freeze();
        return material;
    }

    sealed partial class Batch
    {
        public void CrystalBed(Tile kind,int x,int y,int z){
            var mesh=Layer(CrystalFoot,0,x,y,z,out _,out _,out _,out _);
            bool tall=kind is PrismBase or PrismTip;
            int seed=unchecked(x*43^z*71^y*17)&31;
            const int sides=16;
            int start=mesh.Positions.Count;
            for(int i=0;i<=sides;i++){
                int k=i%sides;
                double theta=Math.Tau*k/sides+seed*.13;
                double dx=Math.Cos(theta),dz=Math.Sin(theta);
                double chip=((seed*13+k*19+k*k*7)&31)/32d;
                // Broader shoulders reach under the outlying points, not
                // just the tallest spike in the middle of a cluster.
                double spread=(1-.055*chip)/Math.Pow(dx*dx*dx*dx+dz*dz*dz*dz,.25);
                void Vertex(double radius,double height,double v){
                    double u=dx*radius*spread,d=dz*radius*spread*(tall?1:.93);
                    mesh.Positions.Add(new(x+.5+u,y+height,z+.5+d));
                    mesh.Normals.Add(new(dx*.36,.92,dz*.36));
                    mesh.TextureCoordinates.Add(new(i/(double)sides,v));
                }
                Vertex(0,tall?.21:.14,0);
                Vertex(.35+chip*.055,(tall?.095:.036)+chip*.068,.26+chip*.09);
                Vertex(.498,.004,.999);
                if(i==0)continue;
                int j=start+3*(i-1);
                void Tri(int a,int b,int c){
                    mesh.TriangleIndices.Add(j+a);mesh.TriangleIndices.Add(j+b);mesh.TriangleIndices.Add(j+c);
                }
                Tri(0,4,1);Tri(1,4,5);Tri(1,5,2);
            }
            // Small cleavage planes crop out between the points. Keep the
            // jagged crest in the same batch as its translucent skirt.
            for(int i=0;i<10;i++){
                int key=(seed*11+i*17+i*i*3)&31;
                double angle=i*Math.Tau/10+seed*.32+key*.008;
                double dx=Math.Cos(angle),dz=Math.Sin(angle);
                double radius=.34+key*.002;
                double size=.028+.0018*key;
                double u=(key+1)/34d;
                double cx=x+.5+dx*radius,cz=z+.5+dz*radius;
                var peak=new Point3D(cx+dx*.023,y+.085+size,cz+dz*.023);
                Point3D Base(int n)=>new(cx+size*Math.Cos(angle+n*Math.PI*.5),y+.017,
                    cz+size*Math.Sin(angle+n*Math.PI*.5));
                for(int j=0;j<4;j++){
                    var a=Base(j);var b=Base(j+1);
                    var normal=Vector3D.CrossProduct(peak-a,b-a);normal.Normalize();
                    int index=mesh.Positions.Count;
                    mesh.Positions.Add(a);mesh.Positions.Add(peak);mesh.Positions.Add(b);
                    mesh.TextureCoordinates.Add(new(u,.51));mesh.TextureCoordinates.Add(new(u+.027,.025));
                    mesh.TextureCoordinates.Add(new(u+.042,.39));
                    for(int n=0;n<3;n++){mesh.Normals.Add(normal);mesh.TriangleIndices.Add(index+n);}
                }
            }
        }
    }
}
