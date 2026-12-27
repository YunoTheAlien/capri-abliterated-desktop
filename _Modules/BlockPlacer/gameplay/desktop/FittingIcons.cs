using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly string[] finishes=["padded-cloth","leather","iron","gold","diamond"];
    static readonly Dictionary<(string,int),BitmapSource> fittingArt=[];

    // Use the same plate in the zone list, worn slot, comparison and review export.
    // Only cache frozen artwork. A WPF control belongs to a single visual tree.
    internal static Image FittingIcon(string slot,int finish,int size){
        if(!fittingArt.TryGetValue((slot,finish),out var art)){
            BitmapSource Cell(string sheet,int index)=>(BitmapSource)WorkshopWindow.Sprite(sheet,index,size).Source;
            const string tack="extra-zones-tame-gear";
            art=slot switch{
                "trail_helm"=>Cell(finishes[finish],0),
                "padded_tunic"=>Cell(finishes[finish],1),
                "trail_pack"=>Cell(finishes[finish],2),
                "trail_bracers"=>Cell(finishes[finish],4),
                "trail_gloves"=>Cell(finishes[finish],5),
                "trail_trousers"=>Cell(finishes[finish],6),
                "trail_boots"=>Cell(finishes[finish],7),
                "Head"=>Barding(1,finish),"Neck"=>Barding(2,finish),
                "Body"=>Barding(3,finish),"Back"=>Barding(4,finish),
                "Front legs"=>Barding(5,finish),"Hind legs"=>Barding(6,finish),"Feet"=>Barding(7,finish),
                "Collar"=>Cell(tack,2),"Charm"=>Cell(tack,3),"Harness"=>Cell(tack,4),
                "Pack"=>Cell(tack,5),"Saddle"=>Cell(tack,6),
                "fox_tail"=>Finish(Cell(tack,0),finish,false),
                "wings"=>Finish(Cell(tack,1),finish,false),
                "horns" or "trail_scarf"=>Finish(Accessory(slot),finish,false),
                "leather dye"=>Finish(Cell(finishes[finish],1),1,false),
                "iron dye"=>Finish(Cell(finishes[finish],1),2,false),
                "forest dye"=>Finish(Cell(finishes[finish],1),5,false),
                _=>throw new ArgumentOutOfRangeException(nameof(slot),slot,"Unknown fitting")
            };
            fittingArt[(slot,finish)]=art;
            BitmapSource Barding(int cell,int material)=>
                Finish(Cell("tame-zones-gear",cell),material,cell!=4);
        }
        var image=new Image{Width=size,Height=size,Source=art,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }

    // Paint the plates, keeping the original linework, leather straps and brass fastenings.
    static BitmapSource Finish(BitmapSource source,int finish,bool keepStraps){
        (int shadow,int mid,int light)=finish switch{
            0=>(0x512d20,0xbc8652,0xffebbb),1=>(0x391721,0x9e4624,0xffac60),
            2=>(0x232234,0x808da2,0xf8f9ff),3=>(0x613011,0xf2a51a,0xfff7a2),
            4=>(0x112046,0x139fcb,0xadffff),5=>(0x1c2d23,0x638040,0xd2eb92),
            _=>throw new ArgumentOutOfRangeException(nameof(finish))
        };
        var pixels=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
        int w=pixels.PixelWidth,h=pixels.PixelHeight;
        var bytes=new byte[w*h*4];
        pixels.CopyPixels(bytes,w*4,0);
        for(int i=0;i<bytes.Length;i+=4){
            int b=bytes[i],g=bytes[i+1],r=bytes[i+2];
            // The painted iron has a warm reflected light, especially on the collar.
            if(bytes[i+3]==0 || keepStraps && (g-b>13 || r-b>39 || g<46))continue;
            int l=(r*3+g*6+b)/10;
            int low=l<128?shadow:mid,high=l<128?mid:light,t=l%128;
            for(int c=0;c<3;c++){
                int a=(low>>(8*c))&255,z=(high>>(8*c))&255;
                bytes[i+c]=(byte)((a*(127-t)+z*t)/127);
            }
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);
        result.Freeze();
        return result;
    }

    static BitmapSource Accessory(string slot){
        var drawing=new DrawingVisual();
        using(var context=drawing.RenderOpen()){
            void Shape(Brush fill,string path)=>context.DrawGeometry(fill,new Pen(Brushes.Black,1.6),Geometry.Parse(path));
            if(slot=="horns"){
                for(int side=0;side<2;side++){
                    if(side==1)context.PushTransform(new MatrixTransform(-1,0,0,1,64,0));
                    Shape(Brushes.Gray,"M 28,52 L 12,53 Q -1,29 17,6 Q 10,25 29,39 Z");
                    Shape(Brushes.Silver,"M 10,36 L 21,30 L 27,37 L 12,44 Z");
                    Shape(Brushes.White,"M 12,22 L 15,17 L 17,25 L 11,29 Z");
                    if(side==1)context.Pop();
                }
            }else{
                Shape(Brushes.Gray,"M 30,25 L 51,27 L 56,57 L 42,53 L 36,59 Z");
                Shape(Brushes.DimGray,"M 4,14 Q 32,1 60,14 L 57,31 Q 33,45 6,31 Z");
                Shape(Brushes.Silver,"M 5,14 Q 29,24 59,14 L 58,23 Q 24,33 5,21 Z");
                Shape(Brushes.White,"M 36,23 L 45,21 L 45,32 L 37,34 Z");
            }
        }
        var bitmap=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);
        bitmap.Render(drawing);bitmap.Freeze();
        return bitmap;
    }
}
