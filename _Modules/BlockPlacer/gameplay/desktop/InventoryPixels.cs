using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

// Inventory sprites live on their own grid. Paint once, then share the frozen
// source between the hotbar, recipes, Storage and the offline reviewer.
internal sealed partial class InventoryPixels
{
    const int N=48;
    readonly uint[] pixels=new uint[N*N];
    static readonly Dictionary<(Tile,Tile,SwordHilt),BitmapSource> cache=[];
    internal static readonly Tile[] Items=[
        Charcoal,Coke,FuelPortion,Retort,SealingPitch,ChestTrolley,
        CoalPiece,Flint,Pebble,RawIron,RawCopper,RawGold,
        RawTin,TinIngot,RawZinc,ZincIngot,RawSilver,SilverIngot,RawNickel,NickelIngot,
        Bronze,Brass,Electrum,Cupronickel,NickelSilver,RoseGold,IronIngot,CopperIngot,GoldIngot,Steel,
        Snowball,IronBlade,CopperBlade,SteelBlade,RunedBlade,SwordGuard,SweptGuard,SwordGrip,BraidedGrip,
        Pommel,HeavyPommel,IronSword,Hatchet,SmithHammer,BuilderHammer,FishingRod,FishingHook,
        PressedMint,StripedShell,PeachRibbon,SunflowerPacket,HandwrittenChorus,SailorKnot,KiteBolt,FoldedBlossom,
        Dedication,BrassFeather,OakPlectrum,InitialledJar,SeaGlass,WatchPendant,PaperStars,PaintedCup,
        BarkPaper,PaperBird,RiverKite,CupGame,LanternShade,LanternFrame,PaperCutting,PaperBookmark,
        AnnaNote,CherryNote,ChesaNote,CloverNote,FionaNote,JustinNote,KiraNote,KoraNote,
        LauraNote,LeeNote,LexNote,LucyNote,LunaNote,RenNote,SophieNote,VasNote,
        BreedingBook,
        SolderIron,Tongs,CrucibleTongs,PouringTongs,
        Pick,IronPick,StoneChisel,IronChisel,Clippers,ChiselBlank,
        Hoe,FlintHoeHead,CopperHoeHead,IronHoeHead,WateringCan,Spear,FlintPoint,CopperPoint,IronPoint,SteelPoint,RunedPoint,
        Shovel,CopperShovelHead,IronShovelHead,SteelShovelHead,RunedShovelHead,
        FlintPickHead,CopperPickHead,IronPickHead,SteelPickHead,RunedPickHead,
        FlintAxeHead,IronAxeHead,SteelAxeHead,RunedAxeHead,
        Wheat,PrimeMeat,Carrot,Potato,Berries,Apple,MatterSpewer,MatterChamber,MatterCharge
    ];
    internal static Image Icon(Tile item,int size,Tile head=Air,SwordHilt hilt=default){
        var image=new Image{Width=size,Height=size,Source=Source(item,head,hilt),IsHitTestVisible=false,SnapsToDevicePixels=true};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
        return image;
    }
    internal static BitmapSource Source(Tile item,Tile head=Air,SwordHilt hilt=default){
        if(head==Air)head=item switch{
            IronSword=>IronBlade,Hatchet=>FlintAxeHead,Pick=>FlintPickHead,IronPick=>IronPickHead,Hoe=>FlintHoeHead,Spear=>FlintPoint,Shovel=>IronShovelHead,_=>Air};
        if(cache.TryGetValue((item,head,hilt),out var known))return known;
        var sprite=new InventoryPixels();
        sprite.Paint(item,head,hilt);
        if(item is Hatchet or SmithHammer or BuilderHammer or FishingRod or SolderIron or Tongs or CrucibleTongs or PouringTongs
            or IronSword or IronBlade or CopperBlade or SteelBlade or RunedBlade)
            sprite.Thickness(item);
        var source=BitmapSource.Create(N,N,96,96,PixelFormats.Bgra32,null,sprite.pixels,N*4);
        source.Freeze();
        return cache[(item,head,hilt)]=source;
    }

    void Sheaf(){
        // Five bowed stems, paired husks and a bound cut end.
        foreach(var (x,y,lean) in new[]{(12,14,-2),(32,10,1),(23,6,0),(39,17,2),(18,16,-1)}){
            int root=22+lean*3;
            Line(0x54311e,root,43,x,y);Line(0xba7629,root+1,42,x+1,y);
            Line(0xf4bb4e,root+2,42,x+2,y);
            for(int i=4;i>=0;i--){
                int u=x+i*(23-x)/11,v=y+3*i;
                int side=i%2==0?1:-1;
                Line(0xbd7d31,u+side*3,v-2,u+side*5+lean,v-8);
                Face(0x754124,(u,v+4),(u+side*4,v+1),(u+side*4,v-4),(u+side,v-2));
                Line(0xe59629,u,v+2,u+side*3,v-2);
                Line(0xffcf55,u,v+1,u+side*3,v-3);
                Line(0xffeb96,u+side,v,u+side*2,v-2);
            }
        }
        Face(0x63321c,(13,32),(32,30),(31,36),(14,38));
        for(int i=0;i<3;i++)Line(i==1?0xa74c26:0xeb9343,15,33+i,30,31+i);
        Line(0xf7c068,17,33,23,32);Line(0x65341e,24,31,27,38);
        Line(0xc57535,24,31,30,40);
    }
    void TrolleyArt(){
        // Painted steel upright frame, worn grips, toe plate and a pair of rubber tyres.
        void Tyre(int x,int y){
            for(int a=-5;a<=5;a++)for(int b=-6;b<=6;b++){
                int r=a*a*3+b*b*2;
                if(r<=78)Dot(x+a,y+b,r>51?0x151624:r>25?0x414054:r>13?0x929caa:0x282637);
            }
            Line(0xffcf77,x-1,y-1,x,y+1);
        }
        Tyre(25,32);
        Face(0x191826,(12,35),(27,31),(44,34),(44,38),(25,43),(12,40));
        Face(0x67758a,(14,36),(28,32),(43,35),(25,40));
        Line(0xc3d3d9,26,40,43,35);
        Line(0xa1b1bb,20,36,30,33);Line(0x434962,24,37,34,34);Line(0x434962,28,38,38,35);
        foreach(int y in new[]{12,21,30}){
            Face(0x331c24,(10,y+3),(26,y-1),(27,y+4),(11,y+8));
            for(int i=0;i<3;i++)Line(i==0?0xffc45a:0xb2471d,11,y+4+i,25,y+i);
        }
        foreach(var (x,y) in new[]{(20,4),(6,8)}){
            Face(0x251922,(x-4,y),(x+4,y),(x+6,y+3),(x+11,y+29),(x+5,y+30),(x,y+5),(x-4,y+5));
            for(int i=0;i<4;i++)Line(i==3?0xffdb76:i==0?0xa93c1d:0xf58628,x+1+i,y+2,x+6+i,y+28);
            Line(0x72788b,x-3,y+1,x+1,y+1);
            Line(0x744239,x-3,y+2,x+1,y+2);
            Dot(x-2,y+1,0xd68b4f);Dot(x,y+1,0xd68b4f);
            for(int i=0;i<3;i++){
                int a=x+4+i*2,b=y+8+i*9;
                Dot(a,b,0x5b352f);Dot(a,b-1,0xfde4af);
                Line(0xb9471f,a-2,b+1,a-2,b+3);
            }
        }
        Tyre(13,38);
    }

    void Dot(int x,int y,int colour){
        if((uint)x<N && (uint)y<N)pixels[y*N+x]=0xff000000|(uint)colour;
    }
    void Line(int ink,int x,int y,int u,int v){
        int n=Math.Max(1,Math.Max(Math.Abs(u-x),Math.Abs(v-y)));
        for(int i=0;i<=n;i++)Dot(x+(u-x)*i/n,y+(v-y)*i/n,ink);
    }
    // Scanline fill with hard edges, including at the native 1:1 size.
    void Face(int ink,params (int X,int Y)[] corners){
        Span<int> crossings=stackalloc int[corners.Length];
        for(int y=0;y<N;y++){
            int n=0;
            var a=corners[^1];
            foreach(var b in corners){
                if((a.Y>y)!=(b.Y>y))
                    crossings[n++]=a.X+(b.X-a.X)*(y-a.Y)/(b.Y-a.Y);
                a=b;
            }
            crossings[..n].Sort();
            for(int j=0;j<n;j+=2)for(int x=crossings[j];x<=crossings[j+1];x++)Dot(x,y,ink);
        }
    }

    static readonly int[] iron=[0x191c2b,0x35384a,0x576276,0x8290a1,0xb4c2c9,0xe1e7e2,0xfffff1];
    static readonly int[] copper=[0x361b20,0x6a2f23,0xa54a29,0xce6532,0xed904b,0xffbb75,0xffedb5];
    static readonly int[] gold=[0x39211d,0x7d421d,0xb96a16,0xe29419,0xffc539,0xffe574,0xffffc9];
    static readonly int[] steel=[0x111726,0x1e2b3a,0x324359,0x4a6581,0x7197b0,0xabc8d6,0xe0f3ff];
    static readonly int[] rune=[0x181536,0x28275c,0x43478f,0x596dc6,0x6fa5fa,0x4cf5fc,0xdfffff];
    static readonly int[] coal=[0x0f0d18,0x1d1b27,0x2b2a34,0x41404a,0x636370,0x8e92a1,0xbcc4cc];
    static readonly int[] stone=[0x30222a,0x4d4041,0x736263,0x97857d,0xb6a79b,0xe1ceae,0xffefd4];
    static readonly int[] snow=[0x3e567c,0x6688ac,0x8caace,0xb3cce4,0xd2e6f4,0xeef9ff,0xffffff];
    // Scale a chipped stone facet cluster, with asymmetric cleavage planes.
    void Nugget(int x,int y,int width,int height,int[] p,bool flip=false){
        (int,int) Pt(int a,int b)=>(x+(flip?20-a:a)*width/20,y+b*height/18);
        void F(int i,params (int,int)[] path)=>Face(p[i],path.Select(q=>Pt(q.Item1,q.Item2)).ToArray());
        F(0,(0,9),(3,4),(12,0),(17,1),(20,6),(19,13),(14,17),(5,18),(1,15));
        F(1,(1,10),(5,4),(16,2),(19,7),(18,13),(11,17),(4,16));
        F(3,(1,9),(4,4),(12,1),(16,2),(12,6),(6,9));
        F(5,(4,4),(12,1),(15,2),(8,4),(5,6));
        F(4,(1,9),(5,5),(7,8),(3,12));
        F(2,(2,11),(6,8),(10,10),(8,16),(4,15));
        F(4,(6,8),(10,5),(16,2),(14,8),(10,11));
        F(5,(6,8),(12,5),(10,7),(7,9));
        F(2,(16,2),(19,7),(17,12),(14,8));
        F(3,(10,11),(14,8),(16,11),(13,14),(9,15));
        F(2,(13,14),(18,11),(14,15),(10,16));
        var (a,b)=Pt(9,3);Line(p[6],a,b,a+width/8,b);
        (a,b)=Pt(2,9);Dot(a,b,p[5]);
    }
    void Minerals(Tile item,int[] p){
        if(item==Flint){
            Face(0x201c2b,(3,44),(7,27),(18,14),(31,10),(44,3),(42,20),(35,31),(16,39));
            Face(0x554d59,(5,41),(8,27),(18,15),(32,11),(43,5),(38,24),(27,31));
            Face(0xb9a894,(5,40),(8,27),(18,15),(31,11),(43,5),(32,15),(18,21),(11,32));
            Face(0x797581,(8,39),(16,26),(24,17),(32,14),(43,5),(35,20),(22,29));
            Face(0x39323e,(9,40),(22,29),(35,20),(41,10),(39,22),(32,30),(19,36));
            Face(0xa6a0a4,(14,30),(23,19),(28,17),(30,22),(22,27));
            Face(0x635966,(20,36),(25,29),(32,25),(33,29));
            Face(0x514b59,(19,17),(27,15),(23,20),(15,24));
            Face(0xdcd3c7,(26,18),(42,6),(32,17));
            Line(0xffedc5,7,32,8,27);Line(0xffedc5,12,23,18,16);
            Line(0xfef1d4,30,12,42,5);Line(0xe4d8c6,9,38,19,30);
            Line(0xb1a6a4,19,30,30,23);Line(0x908896,33,26,38,22);
            return;
        }
        if(item==Pebble){
            Nugget(11,7,26,21,stone);Nugget(3,23,20,16,stone,true);
            Nugget(26,17,18,17,stone);Nugget(21,30,16,12,stone,true);
            return;
        }
        if(item==CoalPiece){
            Nugget(4,16,27,22,coal);Nugget(14,6,25,24,coal,true);
            Nugget(22,19,23,20,coal);Nugget(9,24,21,18,coal,true);
            return;
        }
        Ore(item,p);
    }

    void Bar(int[] p){
        Face(p[0],(3,24),(26,8),(41,12),(45,27),(20,41),(3,35));
        Face(p[2],(6,24),(39,13),(43,26),(19,39),(4,34));
        Face(p[3],(6,24),(19,28),(19,39),(4,34));
        Face(p[4],(5,22),(26,9),(40,13),(18,29));
        Face(p[5],(9,22),(27,11),(37,14),(18,26));
        Face(p[4],(14,23),(24,13),(27,11),(31,12),(20,23),(18,26));
        Face(p[3],(22,28),(29,23),(31,31),(23,36));
        Face(p[1],(37,18),(40,15),(43,26),(36,30));
        Line(p[6],6,23,18,27);Line(p[6],18,27,39,14);
        Line(p[6],18,28,19,36);Line(p[5],6,24,5,30);
        Line(p[4],22,37,40,27);Line(p[4],10,32,15,34);
        Line(p[0],28,29,30,27);Line(p[4],29,30,31,28);
    }

    void Ball(){
        Face(snow[0],(3,21),(11,9),(22,5),(36,9),(44,20),(43,33),(31,42),(14,41),(4,32));
        Face(snow[2],(4,21),(14,8),(32,8),(43,21),(41,32),(30,40),(15,39),(5,30));
        Face(snow[4],(4,20),(13,9),(22,6),(35,9),(40,23),(33,33),(22,37),(9,31));
        Face(snow[5],(6,20),(16,8),(25,6),(34,11),(36,21),(28,29),(13,29),(6,25));
        Face(snow[6],(9,19),(15,10),(24,7),(30,12),(21,20),(12,23));
        Line(snow[1],32,36,37,32);Line(snow[2],14,31,18,32);
        Line(snow[6],30,19,32,18);Line(snow[3],32,26,34,25);Dot(11,26,snow[3]);
    }
    internal static readonly Tile[] Variants=[CopperBlade,SteelBlade,RunedBlade];

    void Hilt(Tile part){
        bool grip=part is SwordGrip or BraidedGrip;
        int[] trim=part is SwordGuard or SwordGrip?iron:gold;
        // The swept tips project farther to the upper right than a straight guard.
        int cx=part==SweptGuard?19:24,cy=part==SweptGuard?26:23;
        double scale=grip?1.86:1.51;
        int offset=grip?8:0;
        void Strip(int y,int a,int b,int colour,int h=1){
            (int,int) Pt(int x,int v)=>((int)Math.Round(cx+(v+offset+x)*scale),(int)Math.Round(cy+(x-v-offset)*scale));
            Face(colour,Pt(a,y),Pt(a,y+h),Pt(b,y+h),Pt(b,y));
        }
        if(grip){
            Strip(-16,-3,3,0x211522,16);
            for(int i=0;i<5;i++){
                Strip(-15+i*3,-2,2,part==BraidedGrip?0x824733:0x623124,2);
                Strip(-15+i*3,-2,0,part==BraidedGrip?0xf9bd74:0xb76c3d,2);
                Strip(-14+i*3,0,2,0x97502b);
            }
            foreach(int h in new[]{-16,-2}){
                Strip(h,-3,3,trim[2],2);
                Strip(h,-3,1,trim[4],2);
                Strip(h,-2,0,trim[6]);
            }
            for(int i=0;i<4;i++){
                int x=13+i*5,y=34-i*5;
                Line(0x331e22,x-4,y-3,x+4,y);
                Line(0xc18049,x-4,y-4,x,y-2);
                if(part==BraidedGrip){
                    Line(0x542412,x,y-4,x+2,y+4);
                    Line(0xffcd84,x-1,y-4,x+1,y+3);
                }
            }
        }
        else{
            for(int i=-10;i<11;i++){
                int y=(part==SweptGuard?1:-1)*Math.Abs(i)/4;
                Strip(y-2,i,i+1,trim[0],6);
                Strip(y-1,i,i+1,trim[2],4);
                Strip(y+1,i,i+1,trim[4],2);
                Strip(y+2,i,i+1,trim[5]);
                if(Math.Abs(i)==9)Strip(y-1,i,i+1,trim[6],4);
            }
            Strip(-3,-4,4,trim[1],8);Strip(-2,-3,3,trim[5],6);
            Strip(-1,-2,2,0x155472,4);Strip(0,-1,1,0x65efef,2);
        }
    }

    void Counterweight(bool heavy){
        int[] p=heavy?steel:iron;
        // Tang socket and flared, bevelled butt cap.
        Face(p[0],(20,13),(29,4),(40,8),(44,17),(34,27));
        Face(p[3],(23,13),(30,6),(40,10),(32,20));
        Line(p[5],25,12,31,6);
        Face(p[1],(30,8),(36,9),(40,14),(37,16),(32,13));
        Face(p[0],(5,22),(17,11),(28,9),(41,21),(38,32),(26,43),(14,42),(4,33));
        Face(p[2],(6,22),(18,12),(27,11),(39,22),(36,32),(24,41),(15,40),(6,32));
        Face(p[4],(7,22),(18,13),(27,11),(35,18),(22,18),(13,26));
        Face(p[3],(22,18),(32,14),(39,22),(35,31),(28,26));
        Face(p[1],(23,39),(28,30),(38,23),(35,32),(25,40));
        Line(p[6],7,22,18,13);Line(p[5],19,13,26,12);
        Line(p[4],14,39,22,40);
        int[] rim=heavy?gold:steel;
        Nugget(7,17,24,23,rim);
        Face(rim[0],(11,26),(18,20),(25,22),(28,29),(21,36),(14,34));
        Nugget(12,21,15,14,heavy?copper:rune,true);
        Line(0xffffff,15,26,19,23);
        foreach(var (x,y) in new[]{(10,33),(28,16),(33,22),(20,38)}){
            Dot(x,y,p[6]);Dot(x+1,y,p[5]);Dot(x,y+1,p[1]);Dot(x+1,y+1,p[0]);
        }
    }

    void Paint(Tile item,Tile blade,SwordHilt hilt){
        var p=(item==IronSword?blade:item) switch{
            RawTin or TinIngot=>new[]{0x232330,0x454351,0x706f81,0x9795a4,0xb9b9cb,0xdbd8e9,0xf6f3ff},
            RawZinc or ZincIngot=>new[]{0x152e3b,0x284957,0x396676,0x558b9e,0x7fb6c2,0xa8d8dc,0xe7fbf6},
            RawSilver or SilverIngot=>new[]{0x1c2941,0x364761,0x607696,0x8cadd2,0xc0dcf4,0xe5f6ff,0xffffff},
            RawNickel or NickelIngot=>new[]{0x2a2c24,0x434533,0x62684f,0x83896e,0xaab293,0xced7b2,0xf6ffe0},
            Bronze=>new[]{0x371f1b,0x63381c,0x925527,0xb57235,0xd28d47,0xebb565,0xffe1ae},
            Brass=>new[]{0x372610,0x654015,0xa46b22,0xc49534,0xdcb650,0xe8d77c,0xfff1c8},
            Electrum=>new[]{0x39321e,0x786737,0xa59a5a,0xc3b976,0xe8df9a,0xfcf5b9,0xfffff2},
            Cupronickel=>new[]{0x232834,0x484353,0x746474,0x99838b,0xbfaaa5,0xe3ccc4,0xffeee1},
            NickelSilver=>new[]{0x162b2c,0x375355,0x597677,0x819e9d,0xa5c6be,0xcde2d9,0xf6fff8},
            RoseGold=>new[]{0x3b1823,0x6f3041,0xa34c5d,0xc66d77,0xe49699,0xf9beb1,0xffe1d7},
            RawGold or GoldIngot=>gold,RawCopper or CopperIngot or CopperBlade=>copper,
            Steel or SteelBlade=>steel,RunedBlade=>rune,_=>iron
        };
        switch(item){
            case >=PressedMint and <=PaintedCup:Keepsake(item);break;
            case >=BarkPaper and <=VasNote:LeisureArt(item);break;
            case ChestTrolley:TrolleyArt();break;
            case >=Charcoal and <=SealingPitch:FuelArt(item);break;
            case BreedingBook:BoundBook();break;
            case FishingHook:
                // Carved bone shank, barb and an open eye wrapped in cord.
                Face(0x483633,(8,18),(20,25),(15,26),(16,33),(22,37),(29,34),(31,28),(31,10),
                    (38,10),(38,31),(34,39),(26,44),(17,43),(10,37),(8,31));
                Face(0xc19464,(9,20),(17,24),(13,25),(14,34),(22,39),(30,35),(33,29),(33,11),
                    (36,11),(36,31),(32,38),(25,42),(18,41),(11,36),(9,30));
                Line(0xffefbf,34,16,34,30);Line(0xffefbf,34,30,31,37);Line(0xffefbf,31,37,24,40);
                Line(0xffefbf,10,22,11,32);Line(0xffefbf,11,32,16,38);
                foreach(int shade in new[]{0x483633,0xe8c88f,0xffefbf}){
                    int r=shade==0x483633?6:shade==0xe8c88f?5:4;
                    for(int i=0;i<64;i++)Dot(34+(int)Math.Round(r*Math.Cos(i*.1)),9+(int)Math.Round(r*Math.Sin(i*.1)),shade);
                }
                for(int y=15;y<=19;y+=2){Line(0x493436,30,y,38,y-1);Line(0x8bc3ab,31,y+1,37,y);}
                break;
            case >=RawTin and <=RawNickel:
            case CoalPiece:case Flint:case Pebble:case RawIron:case RawGold:case RawCopper:Minerals(item,p);break;
            case >=Bronze and <=RoseGold:
                Bar(p);Line(p[1],23,30,28,27);Line(p[1],23,33,28,30);break;
            case >=TinIngot and <=NickelIngot:
            case IronIngot:case GoldIngot:case CopperIngot:case Steel:Bar(p);break;
            case Wheat:Sheaf();break;
            case Snowball:Ball();break;
            case Pommel:case HeavyPommel:Counterweight(item==HeavyPommel);break;
            case IronSword:case IronBlade:case CopperBlade:case SteelBlade:case RunedBlade:BladeArt(item==IronSword,p,hilt);break;
            case SwordGuard:case SweptGuard:case SwordGrip:case BraidedGrip:Hilt(item);break;
            case Hatchet:case SmithHammer:case BuilderHammer:case FishingRod:HandTool(item,blade);break;
            case SolderIron:case Tongs:case CrucibleTongs:case PouringTongs:WorkshopTool(item);break;
            case Hoe:case FlintHoeHead:case CopperHoeHead:case IronHoeHead:
                HoeArt(item==Hoe?blade:item,item==Hoe);Thickness(item);break;
            case Spear:case FlintPoint:case CopperPoint:case IronPoint:case SteelPoint:case RunedPoint:
                SpearArt(item==Spear?blade:item,item==Spear);Thickness(item);break;
            case WateringCan:CanArt();Thickness(item);break;
            case Shovel:case CopperShovelHead:case IronShovelHead:case SteelShovelHead:case RunedShovelHead:
                SpadeArt(item==Shovel?blade:item,item==Shovel);Thickness(item);break;
            case Pick:case IronPick:PickArt(blade,true);Thickness(item);break;
            case FlintPickHead:case CopperPickHead:case IronPickHead:case SteelPickHead:case RunedPickHead:
                PickArt(item,false);Thickness(item);break;
            case FlintAxeHead:case IronAxeHead:case SteelAxeHead:case RunedAxeHead:
                AxeBit(item);Thickness(item);break;
            case StoneChisel:case IronChisel:case ChiselBlank:ChiselArt(item);Thickness(item);break;
            case Clippers:Snips();Thickness(item);break;
            case PrimeMeat:case Carrot:case Potato:case Berries:case Apple:Pantry(item);break;
            case MatterSpewer:case MatterChamber:case MatterCharge:MatterArt(item);break;
            default:throw new ArgumentOutOfRangeException(nameof(item));
        }
    }
}
