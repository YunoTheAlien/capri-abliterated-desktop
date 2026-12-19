using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // One static material per block type. The glow is in the texture so the
    // number of mushrooms and leaves never changes the number of lights.
    const int GroveSpan=16;
    static Material GrovePaint(string name){
        if(name=="grove-lava"){
            var lake=new EmissiveMaterial(TerrainBrush(name));
            lake.Freeze();
            return lake;
        }
        var face=TerrainBrush(name);
        ImageBrush light;
        if(Reviewed(name) is string id){
            // The approved review stores the glowing pixels as row-major offsets.
            // Build this once per material so light and silhouette use the same tile.
            ReadOnlySpan<byte> lit=id switch{
                "bloom-bark"=>[76,100,171,187,198],
                "glow-moss"=>[51,52,53,92,93,102,103,168,169,170,194,195,220,221],
                "grotto-floor"=>[34,50,51,94,109,151,167,168,205],
                "grotto-wall"=>[54,55,109,110,152,179,194,235],
                "lantern-crown"=>[21,59,75,81,118,119,173,178,179,201],
                "orchid-cap"=>[40,41,51,94,118,146,171,172,198,213,237],
                _=>throw new InvalidOperationException(id)
            };
            var pixels=new int[256];
            var emission=new int[256];
            new FormatConvertedBitmap(Art(name),PixelFormats.Bgra32,null,0).CopyPixels(pixels,64,0);
            foreach(int i in lit)emission[i]=pixels[i];
            light=face.Clone();
            light.ImageSource=BitmapSource.Create(16,16,96,96,PixelFormats.Bgra32,null,emission,64);
        }else light=TerrainBrush(name+"-lit");
        var result=new MaterialGroup{Children={new DiffuseMaterial(face),new EmissiveMaterial(light)}};
        result.Freeze();
        return result;
    }

    sealed partial class Batch
    {
        List<Model3D>? produce;
        void CosmicProp(Tile kind,int x,int y,int z){
            void Box(string c,int a,int h,int b,int w,int r,int d)=>Part(x,y,z,c,a,h,b,w,r,d);
            void Fruit(Tile fruit,double a,double h,double b,double scale){
                double baseY=fruit switch{CrystalApple=>3,CrystalPotato=>4,CrystalCarrot=>2,_=>0};
                double offset=fruit==CrystalApple?-.5:0;
                var m=Matrix3D.Identity;
                m.Translate(new(offset,-baseY/32,offset));m.Scale(new(scale,scale,scale));
                m.Translate(new(x+a/32,y+h/32,z+b/32));
                var copy=new Model3DGroup{Transform=new MatrixTransform3D(m)};
                copy.Children.Add(GatheredModel(fruit));
                (produce??=[]).Add(copy);
            }
            void Cap(int a,int h,int b,int w){
                int r=w/2;
                Box("grove-stem",a-2,0,b-2,4,h,4);
                Box("grove-gill",a-r+2,h-2,b-r+2,w-4,3,w-4);
                Box("grove-rim",a-r,h,b-r,w,2,w);
                Box("grove-cap",a-r+1,h+2,b-r+1,w-2,4,w-2);
                Box("grove-cap",a-r+3,h+6,b-r+3,w-6,2,w-6);
                Box("!9CFEFF",a-r+4,h+8,b-2,3,1,3);
                Box("!FFD193",a+1,h+4,b+r-1,2,2,1);
            }
            if(kind is Starcap or StarCluster or CosmicMushroom){
                if(kind==CosmicMushroom)Cap(16,14,16,24);
                else{
                    Cap(18,kind==Starcap?15:19,12,20);
                    Cap(8,8,22,12);
                    if(kind==StarCluster)Cap(24,9,24,12);
                }
                return;
            }
            if(Valley.CosmicFood(kind)){Fruit(kind,16,0,16,1);return;}
            if(kind==StarSpores){Cap(13,3,15,9);return;}
            if(Valley.CosmicStarter(kind)){
                int count=(int)kind-(int)StarPip+1;
                for(int i=0;i<count;i++){
                    int a=7+i*5,b=12+7*(i%2);
                    Box("grove-wood",a,0,b,2,6,2);
                    Box("grove-leaf",a-1,4,b-3,5,3,5);
                    Box("!5AFFF3",a-3,6,b-2,3,2,3);
                }
                return;
            }
            if(kind is StarAppleBush or StarBerryBush){
                Box("grove-wood",13,0,12,5,22,5);
                Box("grove-leaf",3,7,3,25,10,18);
                Box("grove-leaf",6,16,3,19,7,13);
                Box("grove-leaf",10,21,7,11,5,10);
                var fruit=kind==StarAppleBush?CrystalApple:CrystalBerries;
                Fruit(fruit,8,5,23,.51);Fruit(fruit,23,12,21,.58);Fruit(fruit,12,20,16,.46);
            }else{
                var fruit=kind==StarPotatoes?CrystalPotato:CrystalCarrot;
                Fruit(fruit,9,0,20,.64);Fruit(fruit,23,0,12,.68);
                for(int i=0;i<3;i++){
                    int a=4+i*7;
                    Box("grove-leaf",a,4,5,6,12+i*2,6);Box("!58DDD2",a+1,15+i*2,6,4,2,3);
                }
            }
        }
    }
}
