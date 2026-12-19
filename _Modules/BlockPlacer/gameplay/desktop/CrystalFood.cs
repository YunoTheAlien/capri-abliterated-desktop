using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static Tile FoodBase(Tile item){
        if(item==CrystalTreat)return WildTreat;
        if(AnimalFood.Infuse.TryGetValue(item,out var fruit))return fruit;
        if(AnimalFood.Feeds.TryGetValue(item,out var feed) && feed.Crystal)
            return AnimalFood.Feeds.Values.Single(f=>!f.Crystal && f.Size==feed.Size && f.Diet==feed.Diet).Item;
        return item;
    }

    // Share the frozen triangles, UVs and camera. Only the little colour
    // atlas changes. Keep bark and any other textured parts as they were.
    static Model3DGroup InfusedModel(Tile item,Model3DGroup original){
        var variant=new Model3DGroup();
        foreach(GeometryModel3D part in original.Children){
            if(part.Material is DiffuseMaterial {Brush:ImageBrush {ViewboxUnits:BrushMappingMode.Absolute,ImageSource:BitmapSource atlas}}){
                variant.Children.Add(new GeometryModel3D(part.Geometry,InfusedPalette(item,atlas)));
            }else variant.Children.Add(part);
        }
        variant.Freeze();
        return variant;
    }

    static Material InfusedPalette(Tile item,BitmapSource atlas){
        bool bowl=AnimalFood.Feeds.TryGetValue(item,out var ration);
        bool fruit=AnimalFood.Infuse.ContainsKey(item);
        var ramp=item switch{
            CrystalApple=>new CoatColours.Ramp(0x091441,0x087D9F,0x68FFF9),
            CrystalCarrot=>new(0x06184E,0x0289A9,0x3EFFE9),
            CrystalPotato=>new(0x161250,0x365CB1,0x62F5FF),
            CrystalBerries=>new(0x0F0C50,0x1247C1,0x47DAFF),
            CrystalTreat=>new(0x382053,0x764890,0xF6C78A),
            _=>ration!.Diet switch{
                Diet.Greens=>new CoatColours.Ramp(0x053D4C,0x0DAD86,0x96FFBD),
                Diet.Meat=>new(0x54153E,0xCB2869,0xFFB89C),
                _=>new(0x222B61,0x266BD3,0x83E6FF)
            }
        };
        var leaves=new CoatColours.Ramp(0x123750,0x0D9483,0x70EDC5);
        var ceramic=new CoatColours.Ramp(0x171B37,0x3B4063,0xCAA573);
        int old=atlas.PixelWidth;
        var pixels=new uint[old*old];
        atlas.CopyPixels(pixels,old*4,0);
        // The apple uses the narrower UV inset of world props.
        int cell=item==CrystalApple?64:bowl || item==CrystalTreat?16:32,size=Batch.PaletteSide*cell;
        var dyed=new uint[size*size];var light=new uint[size*size];
        for(int j=0;j<size;j++)for(int i=0;i<size;i++){
            int pos=j*size+i;
            uint rgb=pixels[j*old/size*old+i*old/size];
            if(rgb==0)continue;
            int r=(int)(rgb>>16&255),g=(int)(rgb>>8&255),b=(int)(rgb&255);
            bool green=g>r;
            bool pot=bowl && r>g && g>b && g*2>r && (ration!.Diet!=Diet.Meat || g-b>=r/6);
            var pigment=pot?ceramic:green && !bowl?leaves:ramp;
            int tone=Math.Clamp((Math.Max(r,Math.Max(g,b))*2+r+g+b)/4-135,-100,100);
            dyed[pos]=0xFF000000|pigment.At(tone);
            int swatch=i/cell+j/cell*Batch.PaletteSide;
            if(fruit){
                // Glazed edges, inclusions and a pale reflection are baked into
                // the palette once. Overlapping voxel faces stay depth-opaque.
                double inset=item==CrystalApple?.35:.14;
                double u=((i%cell+.5)/cell-inset)/(1-2*inset);
                double v=((j%cell+.5)/cell-inset)/(1-2*inset);
                double edge=Math.Min(Math.Min(u,1-u),Math.Min(v,1-v));
                double line=Math.Abs(u*.52+v-.32);
                double rim=Math.Clamp(1-edge*15,0,1);
                uint hash=unchecked((uint)((i*73856093)^(j*19349663)^(swatch*83492791))*2654435761u);
                double star=hash%97<2?1:0;
                double beam=Math.Max(0,1-line*19);
                double gleam=Math.Max(0,1-5*Math.Abs(u+v*.3-.64));
                double intensity=Math.Clamp(.05+rim*.68+star*.88+beam*.45+.1*gleam+v*v*.15,0,1);
                uint red=(uint)(intensity*intensity*165),blue=(uint)(intensity*242);
                uint jade=(uint)(intensity*(item==CrystalBerries && !green?155:239));
                light[pos]=0xFF000000|red<<16|jade<<8|blue;
                continue;
            }
            if(pot || green && !bowl || Math.Max(r,Math.Max(g,b))<137)continue;
            if(swatch%3==1 || bowl && swatch%2!=0)continue;
            int dx=i%cell-(cell/2+(swatch*7%5)-2);
            int dy=j%cell-(cell/2+(swatch*11%5)-2);
            int d=dx*dx+dy*dy;
            light[pos]=d switch{0=>0xFF96FFFF,1=>0xFF33BEC4,<=3=>0xFF0D5264,<=7=>0xFF051933,_=>0};
        }
        ImageBrush Swatch(uint[] data){
            var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,data,size*4);
            var brush=new ImageBrush(bitmap){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,size,size)};
            RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
            return brush;
        }
        return new MaterialGroup{Children={new DiffuseMaterial(Swatch(dyed)),new EmissiveMaterial(Swatch(light))}};
    }
}
