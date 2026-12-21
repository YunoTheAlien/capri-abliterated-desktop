using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        void MarshPlant(Tile plant,int x,int y,int z){
            uint bits=unchecked((uint)(x*73856093 ^ z*19349663));
            bits=unchecked((bits^(bits>>16))*0x7feb352d);
            int variation=(int)(bits^(bits>>15));
            int dx=x==0 && z==0?0:((variation>>8)&7)-3;
            int dz=x==0 && z==0?0:((variation>>11)&7)-3;
            void Box(string colour,int a,double b,int c,int w,int h,int d){
                a+=dx;c+=dz;
                if((variation&1)!=0)a=32-a-w;
                if((variation&2)!=0)c=32-c-d;
                if((variation&4)!=0)Part(x,y,z,colour,c,b,a,d,h,w);
                else Part(x,y,z,colour,a,b,c,w,h,d);
            }
            if(plant==MarshReed){
                int rise=(variation>>3)&7;
                Box("#566E35",9,0,11,2,18+rise,2);
                Box("#784529",8,18+rise,10,4,6,4);
                Box("#A9763B",8,24+rise,10,4,1,4);
                Box("#788B3D",20,0,19,2,23-rise,2);
                Box("#895632",20,23-rise,19,3,5,3);
                Box("#95A64A",13,0,12,2,14+rise,3);
                Box("#496C37",7,0,15,2,10-rise,3);
                Box("#578239",6,10-rise,15,2,6,3);
                Box("#6C963F",17,0,18,3,12+rise,2);
                Box("#93AC54",23,0,20,2,10-rise,3);
                Box("#93AC54",24,10-rise,20,2,5,3);
                return;
            }
            // Root the pad at the visible water surface below its picking cell.
            double line=(Valley.WaterSurface-1)*32+.08;
            Box((variation&64)==0?"#487641":"#537D40",6,line,9,19,1,12);
            Box("#628C42",9,line,5,13,1,4);
            Box("#56873E",9,line,21,12,1,(variation&128)==0?4:6);
            Box("#71974B",25,line,11,3,1,7);
            Box("#709943",3,line,10,3,1,4);
            Box("#588039",3,line,17,3,1,3);
            if((variation&24)!=0)return;
            Box("#FFE0DA",12,line+1,12,8,2,6);
            Box("#FFF4E2",14,line+1,10,4,3,10);
            Box("#F2BB57",15,line+4,14,2,1,2);
        }
    }
}
