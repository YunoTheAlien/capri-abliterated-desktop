using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Animals move continuously through the cell-centred light field. Mix the
    // colour as well as the strength when two different sources trade places.
    internal Color AnimalLight(Vector3 point){
        if(!InCave((int)Math.Floor(point.Y)))return Colors.Black;
        var corner=Cell.At(point-new Vector3(.5f));
        var offset=point-corner.Centre;
        double r=0,g=0,b=0;
        for(int z=0;z<=1;z++)for(int y=0;y<=1;y++)for(int x=0;x<=1;x++){
            double weight=(x==1?offset.X:1-offset.X)*(y==1?offset.Y:1-offset.Y)*(z==1?offset.Z:1-offset.Z);
            if(weight<=0)continue;
            var tint=LightTint(Radiance(corner.X+x,corner.Y+y,corner.Z+z));
            r+=tint.R*weight;g+=tint.G*weight;b+=tint.B*weight;
        }
        return Color.FromRgb((byte)Math.Round(r),(byte)Math.Round(g),(byte)Math.Round(b));
    }

    sealed partial class Puppet
    {
        Color lastLight=Colors.Black;
        List<EmissiveMaterial>? reflected;

        public void Shade(Color tint){
            if(tint==lastLight)return;
            if(reflected==null){
                reflected=[];
                Attach(Root);
            }
            foreach(var layer in reflected)layer.Color=tint;
            lastLight=tint;
        }

        // Only the material wrapper belongs to the live animal. The cached
        // rig, textures and geometry remain shared with portraits and other coats.
        void Attach(ModelVisual3D node){
            if(node.Content!=null)node.Content=Wrap(node.Content);
            foreach(ModelVisual3D child in node.Children)Attach(child);
        }
        Model3D Wrap(Model3D model){
            if(model is Model3DGroup group){
                var result=new Model3DGroup{Transform=group.Transform};
                foreach(var part in group.Children)result.Children.Add(Wrap(part));
                return result;
            }
            if(model is not GeometryModel3D mesh || mesh.Material is not DiffuseMaterial coat)return model;
            var layer=new EmissiveMaterial(coat.Brush);
            reflected!.Add(layer);
            var material=new MaterialGroup{Children={coat,layer}};
            return new GeometryModel3D(mesh.Geometry,material){Transform=mesh.Transform,
                BackMaterial=mesh.BackMaterial==coat?material:mesh.BackMaterial};
        }
    }
}
