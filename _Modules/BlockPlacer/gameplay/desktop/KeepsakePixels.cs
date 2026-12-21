using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    // One silhouette per resident. Draw on the inventory grid so a dropped
    // memento and a close-up of the same item share every pixel.
    void Keepsake(Tile item){
        const int ink=0x39263a,paper=0xffedc1,fold=0xd79c69,red=0xc3455a,pink=0xff988c,
            pine=0x175559,mint=0x71d097,sea=0x4caeba,sky=0xb6eff0,blue=0x345384;
        void Stroke(int c,int x,int y,int u,int v,int width=2){
            for(int i=0;i<width;i++)for(int j=0;j<width;j++)Line(c,x+i,y+j,u+i,v+j);
        }
        void Star(int x,int y,int c){
            Face(ink,(x,y-12),(x+4,y-4),(x+12,y-3),(x+6,y+3),(x+7,y+11),(x,y+7),
                (x-8,y+11),(x-7,y+3),(x-13,y-3),(x-4,y-4));
            Face(c,(x,y-9),(x+3,y-3),(x+9,y-2),(x+4,y+2),(x+5,y+8),(x,y+5),
                (x-6,y+8),(x-5,y+2),(x-10,y-2),(x-3,y-3));
            Face(paper,(x,y-9),(x,y+1),(x-10,y-2),(x-3,y-3));
        }
        switch(item){
            case PressedMint:case HandwrittenChorus:case Dedication:case SunflowerPacket:
                Face(ink,(5,8),(36,3),(43,38),(11,44));
                Face(fold,(7,9),(35,5),(41,37),(12,42));
                Face(paper,(7,9),(35,5),(39,34),(12,39));
                if(item==PressedMint){
                    Stroke(pine,17,36,29,10);
                    Face(pine,(23,25),(13,22),(10,13),(19,15),(24,21));
                    Face(mint,(22,24),(12,15),(18,16),(22,20));
                    Face(pine,(20,31),(26,21),(35,19),(31,28));
                    Face(mint,(22,29),(26,22),(34,20));
                    Face(pine,(25,19),(24,12),(30,8),(32,13));
                }else if(item==SunflowerPacket){
                    Stroke(fold,9,14,34,10);Stroke(pine,25,26,26,35);
                    Star(23,23,gold[4]);Nugget(19,19,9,9,copper);
                }else{
                    for(int i=0;i<4;i++)Line(fold,12,17+i*5,34,13+i*5);
                    if(item==HandwrittenChorus){
                        Stroke(blue,18,16,30,11,3);Stroke(blue,18,16,18,29);Stroke(blue,30,12,30,24);
                        Nugget(12,26,9,7,steel);Nugget(24,22,9,7,steel);
                    }else{
                        Stroke(ink,12,13,28,10);Stroke(ink,14,21,32,18);Stroke(ink,16,26,23,25);
                        Nugget(25,22,14,14,copper);Stroke(red,28,27,34,29);
                    }
                }
                break;
            case StripedShell:
                Face(blue,(5,22),(9,12),(20,6),(34,7),(43,19),(34,36),(29,41),(17,41));
                Face(sky,(7,22),(11,13),(21,8),(33,9),(41,19),(28,37),(18,38));
                foreach(int x in new[]{11,18,27,35})Stroke(steel[3],x,14,23,36);
                Stroke(snow[6],12,23,35,20,3);Stroke(steel[4],18,38,28,38);
                break;
            case PeachRibbon:case SailorKnot:
                int a=item==PeachRibbon?red:blue,b=item==PeachRibbon?pink:sky;
                foreach(int side in new[]{-1,1}){
                    int edge=22+side*15;
                    Stroke(ink,21,18,edge,33,6);Stroke(a,22,19,edge+1,34,4);
                    Stroke(ink,21,18,edge,8,6);Stroke(ink,edge,8,edge,21,6);Stroke(ink,edge,21,21,18,6);
                    Stroke(b,22,19,edge+1,9,4);Stroke(a,edge+1,9,edge+1,22,4);Stroke(b,edge+1,22,22,19,4);
                }
                Nugget(17,14,14,14,item==PeachRibbon?copper:steel);
                if(item==PeachRibbon)Nugget(18,25,13,17,copper,true);
                break;
            case KiteBolt:
                Face(ink,(23,4),(40,4),(28,20),(40,20),(11,45),(19,28),(7,28));
                Face(gold[4],(24,6),(36,6),(25,22),(35,22),(16,39),(22,26),(10,26));
                Face(paper,(24,6),(36,6),(10,26));
                break;
            case FoldedBlossom:
                foreach(var (x,y) in new[]{(16,5),(5,16),(26,15),(10,27),(22,26)}){
                    Face(ink,(24,24),(x,y+9),(x+5,y),(x+15,y+3),(x+16,y+13),(x+8,y+17));
                    Face(red,(24,24),(x+1,y+9),(x+6,y+2),(x+14,y+4),(x+14,y+12),(x+8,y+15));
                    Face(pink,(24,24),(x+6,y+2),(x+14,y+4));
                }
                Nugget(18,18,12,12,gold);break;
            case BrassFeather:
                Face(ink,(11,35),(12,19),(24,8),(42,4),(38,21),(26,32));
                Face(gold[3],(13,33),(14,20),(25,10),(40,6),(36,20),(25,30));
                Face(gold[5],(13,33),(14,20),(25,10),(40,6));
                Stroke(copper[1],5,40,36,9);Stroke(gold[6],6,41,37,10);
                foreach(int x in new[]{19,25,31})Line(ink,x,44-x,x+8,42-x);
                break;
            case OakPlectrum:
                Face(ink,(6,16),(12,7),(30,5),(42,13),(37,27),(23,44),(12,32));
                Face(copper[3],(8,16),(13,9),(30,7),(40,14),(35,26),(23,41),(14,31));
                Face(copper[4],(8,16),(13,9),(30,7),(39,14),(14,31));
                Stroke(copper[1],11,21,32,10);Stroke(fold,16,28,36,16);Nugget(18,11,9,8,coal);
                break;
            case InitialledJar:
                Face(ink,(12,10),(36,10),(40,19),(40,38),(34,43),(13,43),(8,38),(8,19));
                Face(red,(14,12),(34,12),(38,20),(38,37),(33,41),(14,41),(10,37),(10,20));
                Stroke(gold[2],11,6,32,6,6);Stroke(gold[5],12,7,34,7);Stroke(pink,13,17,13,34);
                Face(paper,(16,20),(35,20),(35,35),(16,35));
                Stroke(ink,19,23,19,30);Stroke(ink,19,30,23,30);Stroke(red,27,24,31,29);Stroke(red,31,24,27,29);
                break;
            case SeaGlass:
                Nugget(5,6,38,36,[0x153445,pine,0x217788,sea,0x7be6d2,sky,0xeefffa],true);break;
            case WatchPendant:
                Stroke(gold[4],8,5,21,24);Stroke(gold[5],37,5,22,24);
                Nugget(11,18,25,25,gold);Nugget(15,21,18,18,steel);
                Stroke(paper,22,30,22,23);Stroke(gold[4],22,30,28,33);break;
            case PaperStars:Star(30,17,red);Star(16,30,gold[4]);break;
            case PaintedCup:
                Stroke(blue,30,14,39,14,5);Stroke(blue,39,14,39,25,5);Stroke(blue,39,25,29,31,5);
                Face(blue,(4,11),(36,11),(33,32),(28,40),(12,40),(7,32));
                Face(sky,(6,13),(34,13),(31,31),(27,37),(13,37),(9,31));
                Face(snow[6],(6,13),(30,13),(25,34),(12,34));
                Stroke(copper[2],8,12,29,12,4);Stroke(gold[4],6,16,32,16);
                Stroke(blue,11,26,19,22);Stroke(blue,19,22,28,28);Stroke(sea,13,30,27,30);break;
        }
    }
}
