using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    // Green cloth boards, a sewn leather spine and a gilt paw on the cover.
    void BoundBook(){
        const int edge=0x291e29,gilt=0xffda73;
        Face(edge,(4,9),(33,2),(43,32),(43,39),(14,46),(8,42),(4,16));
        Face(0x743c2e,(6,11),(33,5),(41,37),(14,44),(10,41));
        Face(0xffedb5,(12,37),(39,30),(40,36),(14,42));
        Line(0xc69b6b,16,39,39,33);
        Face(0xbf4737,(29,34),(34,33),(36,43),(33,41),(31,44));
        Face(edge,(5,10),(33,3),(43,31),(12,39));
        Face(0x24605a,(7,11),(32,5),(41,30),(13,37));
        Face(0x378074,(11,10),(31,6),(34,16),(15,29));
        Face(0x93492e,(5,11),(11,9),(18,36),(12,38));
        Line(0xd48246,7,12,13,35);
        Line(gilt,7,15,12,14);Line(gilt,12,33,16,32);
        Line(0xe4ac4d,14,11,30,7);Line(0xe4ac4d,20,33,38,28);
        Face(gilt,(21,25),(23,20),(26,19),(31,22),(31,25),(27,25),(23,28),(21,27));
        foreach(var (x,y) in new[]{(17,19),(20,15),(25,14),(30,16)})
            Face(gilt,(x,y),(x+2,y-1),(x+3,y+2),(x+1,y+3));
    }

    void LeisureArt(Tile item){
        const int edge=0x392136,light=0xffefbf,cream=0xf5c78d,ochre=0xc8804b,
            deep=0x78364b,red=0xda5051,coral=0xff967e,teal=0x267983,aqua=0x80e0cf;
        void Cup(int x,int y){
            Face(edge,(x,y+18),(x+2,y+2),(x+7,y),(x+14,y+2),(x+17,y+18),(x+9,y+20));
            Face(ochre,(x+2,y+16),(x+4,y+3),(x+11,y+2),(x+14,y+16),(x+9,y+18));
            Face(cream,(x+3,y+15),(x+4,y+3),(x+9,y+2),(x+8,y+16));
            Face(teal,(x+2,y+10),(x+13,y+10),(x+14,y+14),(x+2,y+14));
            Line(aqua,x+4,y+11,x+7,y+11);Line(light,x+5,y+4,x+5,y+8);
        }
        switch(item){
            case PaperCutting:
                Face(edge,(7,11),(36,4),(43,32),(30,24),(26,41),(17,31),(10,40));
                Face(cream,(9,13),(35,6),(40,28),(29,21),(25,37),(17,28),(11,36));
                Face(light,(10,13),(34,7),(27,20),(12,26));
                Line(red,15,16,24,14);Line(red,15,17,24,15);break;
            case PaperBookmark:
                Face(edge,(20,4),(40,11),(26,44),(19,34),(6,37));
                Face(teal,(21,6),(38,12),(26,40),(20,32),(9,35));
                Face(aqua,(22,8),(26,9),(16,30),(11,33));
                Face(light,(28,12),(26,20),(31,23),(24,23),(20,29),(21,21),(16,18),(24,18));
                Line(cream,21,6,36,12);Line(ochre,20,7,36,13);break;
            case BarkPaper:
                Face(edge,(4,9),(35,3),(44,37),(12,44));
                Face(ochre,(6,10),(34,5),(42,36),(13,42));
                Face(cream,(6,10),(34,5),(39,32),(12,39));
                Face(light,(7,11),(33,6),(36,22),(28,31),(12,37));
                Face(ochre,(28,31),(35,22),(39,32));
                Line(cream,12,16,24,14);Line(cream,22,19,32,17);Line(cream,15,28,21,27);
                break;
            case >=AnnaNote and <=VasNote:case PaperBird:
                Face(edge,(2,17),(12,9),(19,23),(34,3),(32,24),(46,16),(34,34),(15,39),(8,16));
                Face(cream,(5,16),(12,11),(19,26),(31,26),(15,36),(10,15));
                Face(light,(14,30),(32,7),(30,28),(16,36));
                Face(ochre,(16,36),(26,26),(43,19),(33,32));
                Face(coral,(26,26),(43,19),(30,31));
                Line(edge,12,13,16,24);Dot(11,13,edge);
                if(item!=PaperBird){
                    Face(deep,(20,25),(25,21),(32,24),(31,31),(26,34),(20,31));
                    Face(red,(21,26),(25,23),(30,25),(30,30),(26,32),(21,30));
                    Line(cream,23,26,27,25);Line(cream,23,27,26,30);
                }
                break;
            case RiverKite:
                Line(edge,24,32,34,41);Line(cream,24,33,34,42);Line(cream,34,42,41,38);
                Face(edge,(4,15),(22,2),(41,15),(23,37));
                Face(red,(7,15),(22,5),(38,15),(23,34));
                Face(aqua,(7,15),(22,5),(22,15));Face(teal,(23,34),(23,15),(38,15));
                Line(light,22,5,23,34);Line(light,7,15,38,15);
                Face(coral,(24,42),(31,32),(33,39),(25,36));
                Face(aqua,(34,38),(43,45),(42,38),(34,45));break;
            case CupGame:
                Cup(5,9);Cup(25,14);Nugget(12,29,14,12,stone);break;
            case LanternFrame:case LanternShade:
                if(item==LanternShade){
                    Face(edge,(8,8),(39,8),(43,24),(38,40),(9,40),(5,24));
                    Face(deep,(10,10),(37,10),(41,24),(37,38),(10,38),(7,24));
                    Face(red,(11,10),(31,10),(33,25),(29,38),(11,38),(8,24));
                    Face(coral,(14,10),(20,10),(19,38),(14,38),(12,24));
                    Face(light,(23,14),(26,21),(34,24),(26,27),(23,34),(20,27),(13,24),(20,21));
                }else{
                    for(int i=0;i<4;i++){
                        int x=9+i*9;
                        for(int j=0;j<3;j++)Line(j==1?cream:edge,x+j,10,x+j,39);
                    }
                }
                foreach(int y in new[]{7,36}){
                    Face(edge,(6,y),(42,y),(41,y+6),(7,y+6));
                    Face(ochre,(8,y+1),(40,y+1),(39,y+4),(9,y+4));
                    Line(light,10,y+1,36,y+1);
                }
                break;
        }
    }
}
