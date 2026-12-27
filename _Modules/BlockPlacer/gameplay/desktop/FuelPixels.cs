using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    void FuelArt(Tile item){
        if(item==Charcoal){
            // Split billets, silvery grain along the char and dark end cracks.
            void Billet(int x,int y){
                Face(0x110f19,(x,y),(x+14,y-19),(x+23,y-20),(x+28,y-14),(x+27,y-8),(x+12,y+10),(x+4,y+10),(x,y+6));
                Face(0x454352,(x+1,y),(x+15,y-18),(x+23,y-18),(x+10,y+1));
                Face(0x292737,(x+10,y+1),(x+23,y-18),(x+26,y-14),(x+11,y+6));
                Face(0x625966,(x+1,y),(x+9,y),(x+11,y+6),(x+6,y+9),(x+2,y+6));
                Line(0xa29b9f,x+3,y-2,x+15,y-18);Line(0x191621,x+8,y-1,x+17,y-13);
                Line(0x777385,x+11,y,x+23,y-17);Line(0x171624,x+2,y+2,x+6,y+4);
                Line(0x221c26,x+6,y+4,x+7,y+8);Line(0x898293,x+2,y,x+8,y);
            }
            Billet(3,25);Billet(16,32);Billet(11,23);
        }else if(item==Coke){
            int[] ash=[0x14131b,0x292637,0x454154,0x605d75,0x847e91,0xaca6aa,0xd9cdbd];
            Nugget(8,4,31,26,ash);Nugget(2,22,23,19,ash,true);Nugget(20,19,25,24,ash);
            foreach(var (x,y) in new[]{(17,13),(25,9),(29,15),(12,28),(7,32),(17,34),(32,26),(37,32),(28,35)}){
                Face(0x201927,(x-2,y),(x,y-2),(x+2,y),(x+1,y+2),(x-2,y+1));
                Line(0xb0a497,x-2,y+2,x,y+3);Dot(x+2,y-2,0x322634);
            }
        }else if(item==FuelPortion){
            // One pressed briquette with two narrow grooves.
            Face(0x14101b,(5,21),(16,8),(36,11),(43,20),(42,30),(31,40),(11,37),(5,31));
            Face(0x363443,(7,21),(27,24),(31,38),(12,35),(7,30));
            Face(0x565260,(27,24),(40,18),(41,29),(31,38));
            Face(0x807a81,(7,20),(17,10),(35,13),(40,18),(29,28),(12,26));
            for(int i=0;i<2;i++){
                int x=13+i*8;Line(0x242132,x,22,x+10,12);Line(0x393343,x+1,23,x+11,13);
                Line(0xc1b8a6,x+2,24,x+12,14);
            }
            Line(0xb1a39a,12,26,29,28);Line(0x99919c,29,28,39,19);
        }else if(item==Retort){
            // Banded firebrick box, raised iron lid and loop handle.
            Face(0x271821,(3,14),(25,6),(44,13),(43,35),(23,44),(4,36));
            Face(0xb05a32,(6,19),(23,25),(23,41),(6,35));
            Face(0x753828,(23,25),(41,18),(41,34),(23,41));
            for(int y=22;y<=32;y+=5){
                Line(0x582d26,6,y,23,y+6);Line(0x422323,23,y+6,41,y-1);
                Line(0xe88d4c,7,y+2,21,y+7);
            }
            Line(0x603125,14,25,14,30);Line(0x402026,33,24,33,29);
            foreach(int x in new[]{6,21,39}){
                int y=x==21?24:18;
                for(int i=0;i<4;i++)Line(iron[i==1?4:1],x+i,y,x+i,y+17);
                Dot(x+1,y+3,0xffde97);Dot(x+1,y+14,0xffde97);
            }
            Face(iron[1],(3,14),(25,7),(44,13),(44,18),(23,26),(3,19));
            Face(iron[3],(3,14),(25,6),(44,13),(23,21));
            Face(iron[2],(8,14),(25,8),(39,13),(23,19));
            Line(iron[5],4,14,23,21);Line(iron[4],23,21,43,13);
            for(int i=0;i<3;i++){
                int c=iron[i==1?4:0];
                Line(c,17+i,14,17+i,7);Line(c,17+i,7,28+i,3);Line(c,28+i,3,28+i,11);
            }
        }else{
            // Pitch in a shallow copper pot, with a resin-coated paddle.
            Face(0x301c1d,(5,21),(12,15),(33,13),(43,19),(39,36),(30,42),(17,42),(8,36));
            Face(copper[2],(7,23),(41,21),(37,35),(29,40),(18,40),(10,35));
            Face(copper[4],(11,25),(20,27),(21,40),(14,37));
            Face(copper[5],(5,21),(12,15),(33,13),(43,19),(39,25),(27,29),(14,28));
            Face(0x231623,(8,21),(14,17),(32,15),(40,19),(37,23),(26,27),(15,26));
            Line(0x89647b,12,21,20,18);Line(0xeeb286,13,22,17,20);
            Face(0x794320,(23,23),(35,4),(39,5),(28,24));
            Line(0xf9c176,23,22,35,4);Line(0x361822,22,24,29,22);
            Face(0x251829,(24,25),(36,21),(32,29),(31,35),(28,34),(28,29));
            Line(0xa47689,30,28,30,32);
        }
    }
}
