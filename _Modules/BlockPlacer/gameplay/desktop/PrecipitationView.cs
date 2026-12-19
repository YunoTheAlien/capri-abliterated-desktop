using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly ModelVisual3D weather=new();
    long weatherFrame=-1;
    bool raining;
    internal int WeatherCount {get;private set;}
    static readonly Material dropsMaterial=WeatherTint(130,159,207,244),flakesMaterial=WeatherTint(229,237,248,255);
    static Material WeatherTint(byte a,byte r,byte g,byte b){
        var material=new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(a,r,g,b)));
        material.Freeze();return material;
    }
    internal void ShowWeather(ExplorerState viewer){
        bool storm=land.Storm;
        if(storm!=raining){
            raining=storm;
            foreach(var (key,value) in cache)if(value.Plots)invalid.Add(key);
        }
        if(invalid.Count!=0)Look(viewer);
        if(!storm || !viewer.Particles || camera.Position.Y<=Valley.GroveRoof){
            weather.Content=null;WeatherCount=0;weatherFrame=-1;return;
        }
        long ticks=land.Animals.ActiveTicks;
        if(ticks==weatherFrame)return;
        weatherFrame=ticks;WeatherCount=0;
        var rain=new MeshGeometry3D();var snow=new MeshGeometry3D();
        var eye=camera.Position;
        int cx=(int)Math.Floor(eye.X),cy=(int)Math.Floor(eye.Y),cz=(int)Math.Floor(eye.Z);
        var right=new Vector3D(-camera.LookDirection.Z,0,camera.LookDirection.X);
        if(right.LengthSquared<1e-9)right=new(1,0,0);else right.Normalize();
        for(int z=cz-12;z<=cz+12;z++)for(int x=cx-12;x<=cx+12;x++){
            double dx=x+.5-eye.X,dz=z+.5-eye.Z;
            if(dx*dx+dz*dz>144 || dx*dx+dz*dz<.45)continue;
            int stop=land.RainStop(x,z);
            if(stop>cy+9)continue;
            bool flake=land.Climate(x,z)==Precipitation.Snow;
            var mesh=flake?snow:rain;
            var width=right*(flake?.031:.011);
            double height=flake?.062:.35;
            for(int n=0;n<2;n++){
                // Keep each track within its own column and clip the entire
                // streak at the highest closed layer, even beside an opening.
                double phase=land.Profile.Hash(x,n,z,38712)*16-(ticks%1600)*(flake?.12:.70);
                double y=phase+16*Math.Floor((cy+10-phase)/16);
                if(y<=stop)continue;
                double a=.15+.70*land.Profile.Hash(x,n,z,14944);
                double b=.15+.70*land.Profile.Hash(x,n,z,22913);
                if(flake)a+=.09*Math.Sin(phase*.9+b*20);
                var top=new Point3D(x+a,y,z+b);
                var foot=new Point3D(top.X,Math.Max(stop,y-height),top.Z);
                int i=mesh.Positions.Count;WeatherCount++;
                mesh.Positions.Add(top-width);mesh.Positions.Add(foot-width);
                mesh.Positions.Add(foot+width);mesh.Positions.Add(top+width);
                var indices=mesh.TriangleIndices;
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
        }
        var group=new Model3DGroup();
        void Add(MeshGeometry3D mesh,Material material){
            if(mesh.Positions.Count>0)group.Children.Add(new GeometryModel3D(mesh,material){BackMaterial=material});
        }
        Add(rain,dropsMaterial);Add(snow,flakesMaterial);
        group.Freeze();weather.Content=group;
    }
}
