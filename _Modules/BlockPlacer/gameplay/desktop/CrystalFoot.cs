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
        // Keep each growth centred on the actual shaft. One continuous,
        // irregular surface joins the three roots without intersecting
        // skirts or a fringe of evenly spaced spikes.
        static readonly (double X,double Z,double Radius)[] quartzRoots=[(.48,.45,.21),(.74,.59,.15),(.23,.48,.13)];
        static readonly (double X,double Z,double Radius)[] prismRoots=[(.47,.42,.23),(.70,.62,.18),(.25,.65,.14)];
        static readonly (double X,double Z,double Radius)[] columnRoots=[(.5,.5,.42)];

        public void CrystalBed(Tile kind,int x,int y,int z){
            var mesh=Layer(CrystalFoot,0,x,y,z,out _,out _,out _,out _);
            var roots=kind switch{StarQuartz=>quartzRoots,PrismCluster=>prismRoots,_=>columnRoots};
            int seed=unchecked(x*73856093^z*19349663^y*83492791);
            const int steps=10,stride=steps+1;
            int start=mesh.Positions.Count;
            Span<double> heights=stackalloc double[stride*stride];
            for(int j=0;j<=steps;j++)for(int i=0;i<=steps;i++){
                int k=j*stride+i;
                double u=.025+.95*i/steps,v=.025+.95*j/steps;
                int hash=unchecked((seed^(i*3547+j*1151))*16908799);
                double grit=((hash>>15)&255)/255d-.5;
                double h=0;
                foreach(var root in roots){
                    double dx=Math.Abs(u-root.X),dz=Math.Abs(v-root.Z);
                    double distance=Math.Max(dx,dz)+.55*Math.Min(dx,dz);
                    double shoulder=distance-root.Radius;
                    h=Math.Max(h,Math.Min(.20,root.Radius*.89)-shoulder*1.18+grit*.095);
                }
                heights[k]=i==0 || i==steps || j==0 || j==steps?0:Math.Max(0,h);
                mesh.Positions.Add(new(x+u,y+.003+heights[k],z+v));
                mesh.TextureCoordinates.Add(new(.07+.73*u+.15*v,Math.Clamp(.999-heights[k]*4.4,.04,.999)));
            }
            for(int j=0;j<=steps;j++)for(int i=0;i<=steps;i++){
                int k=j*stride+i;
                var normal=new Vector3D(heights[i==0?k:k-1]-heights[i==steps?k:k+1],.19,
                    heights[j==0?k:k-stride]-heights[j==steps?k:k+stride]);
                normal.Normalize();
                mesh.Normals.Add(normal);
                if(i==steps || j==steps)continue;
                if(heights[k]+heights[k+1]+heights[k+stride]+heights[k+stride+1]==0)continue;
                int a=start+k,b=a+stride;
                mesh.TriangleIndices.Add(a);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(a+1);
                mesh.TriangleIndices.Add(a+1);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(b+1);
            }
        }
    }
}
