namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static readonly string[] Rooms=["Study","Bedroom","Bath","Workshop","Houseplants","Porch","Garden","Festival"];
    internal static readonly string[] Pieces=[
        "Map drawers","Manuscript stand","Scroll pigeonholes","Ink grinder","Writing chest","Atlas lectern",
        "Quilt ladder","Kimono stand","Pillow chest","Vanity mirror","Andon lamp","Bed warmer",
        "Hinoki pail","Towel horse","Bath screen","Linen baskets","Soap cabinet","Slatted stool",
        "Wheel grinder","Parts drawers","Saw trestle","Clamp bench","Spool tower","Chisel roll",
        "Black pine","Bamboo vase","Scarlet maple","Moss bowl","White orchid","Sword fern",
        "Geta rack","Umbrella crock","Parcel locker","Porch light","Boot scraper","Water jar",
        "Rain chain","Stone basin","Shrub trellis","Garden lantern","Seedling trays","Bee boxes",
        "Drum stand","Ribbon pole","Goldfish tub","Fortune rack","Lantern tower","Offering table"];
    // Coordinates are about the centre of a single metre tile. Every piece
    // includes its own support, feet or stand so it can move as one unit.
    internal static KyotoKitchen Piece(int id,int turn=0){
        var q=Blank();q.Anchor(Pieces[id],0,0,0,turn);q.Decor(id);return q;
    }
    void Decor(int id){
        void Box(int x,int y,int z,int w,int h,int d,uint c,byte form=0)=>B(x-w/2,y,z-d/2,w,h,d,c,form);
        void Legs(int h,int w=648,int d=356){
            foreach(int x in new[]{-w/2,w/2})foreach(int z in new[]{-d/2,d/2}){
                Box(x,0,z,52,44,52,ink);Box(x,44,z,46,h-44,46,walnut);
            }
        }
        void Top(int h){
            Legs(h);Box(0,h,0,762,46,462,cedar);
            Box(0,h+6,232,728,22,2,honey);
        }
        void Cabinet(int rows,int cols,int step,uint paint){
            int h=rows*step;
            Legs(91);Box(0,91,0,724,h+40,414,dark);Box(0,131+h,0,758,41,454,walnut);
            for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
                int w=684/cols,x=-342+i*w+w/2,y=111+j*step;
                Box(x,y,218,w-6,step-6,22,Tone(paint,(i*5+j*8)%17));
                Box(x,y+step/2-15,232,68,23,6,ink);
                Box(x,y+step/2-10,243,52,12,16,brass);
            }
        }
        void Frame(int h,int width){
            foreach(int side in new[]{-1,1}){
                int a=side*width/2;
                Box(a,0,0,103,62,421,dark);Box(a,62,0,46,h-62,52,walnut);
                Box(a,h,0,58,31,64,brass);
            }
        }
        void Slats(int h,int n){
            for(int j=0;j<n;j++)Box(0,h,-174+j*348/(n-1),722,34,336/n,Tone(honey,-j*6));
        }
        void Pot(int x,int y,int z,int w,int h,uint c){
            Box(x,y,z,w*3/4,26,w*3/4,dark,2);
            Box(x,y+26,z,w-24,h-58,w-24,c,2);
            Box(x,y+h-32,z,w,32,w,Tone(c,26),2);
            Box(x,y+h,z,w-52,6,w-52,ink,2);
        }
        void Light(int y,int w,int h,uint c){
            Box(0,y,0,w+48,37,w+48,dark);
            for(int k=0;k<6;k++)Box(0,y+38+k*h,0,w,h-2,w,Tone(c,4*(k%3)),2);
            foreach(int a in new[]{-w/2,w/2})foreach(int b in new[]{-w/2,w/2})Box(a,y+37,b,21,h*6,21,walnut);
            Box(0,y+37+h*6,0,w+48,37,w+48,ink);
        }
        switch(id){
            case 0:Cabinet(6,1,87,cedar);break;
            case 1:
                Top(730);
                for(int i=0;i<8;i++){
                    int x=-280+80*i,h=258+(i*37)%116;
                    Box(x,776,-27,71,h,232,i%3==0?teal:i%3==1?rust:indigo);
                    Box(x,776+h-74,91,43,52,4,cream);
                    Box(x,813,92,66,9,6,gold);
                }
                break;
            case 2:
                Legs(87);Box(0,87,-191,740,894,36,dark);
                for(int j=0;j<=5;j++)Box(0,87+j*173,14,747,29,374,walnut);
                for(int j=0;j<5;j++)for(int i=0;i<4;i++){
                    int x=-358+179*i,y=116+j*173;
                    Box(x,y,14,25,144,374,cedar);
                    if((i+j)%4==0)continue;
                    Box(x+91,y,21,110,110,376,cream,2);
                    Box(x+91,y+32,211,46,46,4,honey,2);
                }
                for(int j=0;j<5;j++)Box(358,116+j*173,14,25,144,374,cedar);
                break;
            case 3:
                Top(502);Box(0,548,0,565,66,331,stone,2);Box(0,614,0,430,6,250,ink,2);
                Box(92,620,0,78,152,48,soot);Box(92,772,0,79,34,49,brass);break;
            case 4:Cabinet(3,2,154,0x7e3324);break;
            case 5:
                Top(858);
                for(int i=0;i<6;i++){
                    int z=140-60*i;
                    Box(0,904,z,616,41+i*24,60,walnut);
                    foreach(int sign in new[]{-1,1}){
                        Box(sign*139,945+i*24,z,272,16,60,cream);
                        Box(sign*139,961+i*24,z,224,3,6,walnut);
                    }
                }
                break;
            case 6:case 13:
                Frame(id==6?1510:900,666);
                for(int j=0;j<(id==6?5:3);j++)Box(0,270+277*j,0,620,29,32,cedar);
                for(int i=0;i<2;i++){
                    int y=id==6?1407:853;
                    Box(-148+i*296,y-507,41,267,507,44,i==1?teal:cream,2);
                    Box(-148+i*296,y-472,65,265,30,4,i==1?cream:indigo);
                }
                break;
            case 7:
                Frame(1580,774);Box(0,1493,0,728,49,33,cedar);
                Box(0,279,41,363,1274,49,indigo);
                foreach(int s in new[]{-1,1}){
                    Box(s*263,1041,41,163,512,49,indigo);Box(s*161,950,68,20,589,5,cream);
                }
                Box(0,791,70,375,159,9,rust);Box(0,847,77,381,27,5,gold);break;
            case 8:
                Cabinet(1,1,298,walnut);
                for(int j=0;j<3;j++)Box(0,470+j*102,0,620-j*29,102,348,j==2?teal:ivory,2);break;
            case 9:
                Top(684);Box(0,730,-126,511,689,64,walnut,2);Box(0,761,-91,454,624,6,0x829b9c,2);
                Box(0,730,90,361,76,132,rust);Box(0,806,90,367,19,144,iron);break;
            case 10:Legs(195,256,256);Light(195,302,88,0xeabd72);break;
            case 11:
                Top(171);Box(0,217,0,392,103,303,copper,2);
                for(int j=-2;j<=2;j++)Box(j*61,320,0,33,7,207,iron);
                Box(0,307,169,92,32,36,brass);break;
            case 12:case 35:case 44:{
                int w=id==12?344:id==35?544:786,h=id==12?239:id==35?704:322;
                Pot(0,0,0,w,h,id==35?patina:cedar);
                Box(0,h+6,0,w-60,4,w-60,0x527578,2);
                if(id==12)Box(0,h+10,0,w+12,32,43,honey);
                if(id==44)for(int j=-1;j<=1;j++){
                    Box(j*185,h+10,j*107,54,17,93,rust,2);Box(j*185,h+10,j*107-63,72,11,33,gold,2);
                }
                break;
            }
            case 14:
                Frame(1673,762);
                for(int i=0;i<14;i++)Box(i*51-330,140,0,45,1495,39,Tone(cedar,i%4*5));
                foreach(int y in new[]{227,1430})Box(0,y,-37,716,59,31,walnut);break;
            case 15:
                Legs(720);foreach(int y in new[]{100,720}){
                    Slats(y,7);Box(0,y+34,0,528,243,289,honey,2);
                    for(int j=0;j<6;j++)Box(0,y+50+j*39,146,499,11,3,walnut);
                    Box(0,y+277,0,471,52,244,ivory,2);
                }
                break;
            case 16:Cabinet(4,3,224,patina);break;
            case 17:Legs(343);Slats(343,6);break;
            case 18:
                Top(584);Box(0,630,0,468,450,131,steel,2);Box(0,799,0,136,117,212,iron,2);
                Box(0,832,117,72,55,22,brass,2);break;
            case 19:Cabinet(8,5,119,0x654031);break;
            case 20:
                Legs(706);
                foreach(int z in new[]{-178,178})Box(0,252,z,602,56,42,bark);
                Box(0,706,0,883,104,408,walnut);Box(0,810,0,867,34,97,honey);break;
            case 21:
                Top(811);Box(163,857,14,256,84,310,iron);
                foreach(int z in new[]{-119,125})Box(163,941,z,236,106,44,steel);
                Box(163,887,187,56,53,41,brass);Box(163,792,217,24,233,19,iron);break;
            case 22:
                Frame(1287,653);
                for(int j=0;j<4;j++){
                    Box(0,182+j*279,0,607,28,38,iron);
                    for(int i=0;i<3;i++)Box((i-1)*177,100+j*279,0,152,191,178,(i+j)%2==0?copper:teal,2);
                }
                break;
            case 23:
                Top(740);Box(0,786,0,632,15,342,0x764334);
                for(int j=0;j<6;j++){
                    int x=-260+j*104;Box(x,801,-63,39+j*4,18,173,steel);
                    Box(x,801,93,56,47,139,walnut,2);Box(x,848,49,53,5,31,brass);
                }
                break;
            case >=24 and <=29:
                int rim=new[]{314,660,388,136,284,456}[id-24];
                Pot(0,0,0,id==27?554:375,rim,id%2==0?indigo:0x8b4b31);
                if(id==27){
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                        int h=52+13*(j+1)+7*(i+1);
                        Box(i*141,rim+6,j*141,136,h,136,Tone(leaf,7*i-11*j),2);
                        if(j==i)Box(i*141,rim+6+h,j*141,74,46+9*i,78,stone,2);
                    }
                    break;
                }
                for(int j=-1;j<=1;j++){
                    int x=86*j,y=rim+6,rise=id switch{25=>880,29=>145,_=>487};
                    int height=rise+rise/5*j;
                    Box(x,y,0,29,height,29,id==25?leaf:bark);
                    for(int k=0;k<5;k++){
                        int a=x+((k&1)==0?58:-58),b=y+height*(6+k)/10;
                        uint c=id==26?0xb44928u:id==28 && k>2?ivory:Tone(leaf,k*9-22);
                        int depth=id==29?317:127;
                        int width=id switch{24=>205-17*k,25=>68,28=>93,29=>64,_=>136};
                        Box(a+k*3,b,53*j+11*k-20,width,34+k*7,depth,c,2);
                    }
                }
                break;
            case 30:
                Legs(569);
                for(int k=0;k<3;k++){
                    int y=89+k*240;Slats(y,6);
                    for(int j=0;j<4;j++){
                        int x=-214+j*143;Box(x,y+34,0,107,44,257,honey);
                        Box(x,y+78,33,115,41,39,k==0?rust:indigo,2);
                    }
                }
                break;
            case 31:
                Pot(0,0,0,302,486,patina);
                for(int i=-1;i<=1;i++){
                    int x=i*73;Box(x,492,0,62,370+i*52,81,i==1?rust:indigo,2);
                    Box(x,862+i*52,0,26,145,26,cedar);
                    Box(x,1007+i*52,0,64,28,28,walnut);
                }
                break;
            case 32:Cabinet(2,1,386,0x536353);break;
            case 33:
                Box(0,0,0,341,124,341,stone);Box(0,124,0,122,974,122,walnut);
                Light(1098,252,66,0xe6c681);Box(0,1568,0,431,67,431,soot);break;
            case 34:
                Slats(0,8);
                for(int i=0;i<19;i++)Box(i*33-297,34,0,26,68,278,i%2==0?walnut:bark);break;
            case 36:
                Frame(1763,492);Box(0,1689,0,446,47,60,walnut);
                for(int i=0;i<8;i++){
                    Box(0,1549-i*189,0,14,140,14,iron);
                    Box(0,1500-i*189,0,117,49,117,copper,2);
                }
                Box(0,0,0,346,177,346,stone,2);break;
            case 37:
                Pot(0,0,0,639,438,stone);Box(0,444,0,552,3,552,patina,2);
                Box(0,447,0,669,42,48,honey,2);break;
            case 38:
                Frame(1496,731);
                for(int k=-2;k<=2;k++)Box(k*122,120,0,27,1329,26,cedar);
                for(int j=0;j<7;j++)Box(0,166+j*202,31,765,36,36,honey);
                break;
            case 39:
                Box(0,0,0,526,166,526,stone,2);Box(0,166,0,236,489,236,steel,2);
                Light(655,360,48,0xf4bd67);
                for(int j=0;j<4;j++)Box(0,1017+j*62,0,696-136*j,62,696-136*j,stone,2);
                Box(0,1265,0,127,171,127,steel,2);break;
            case 40:
                Top(508);Box(0,554,0,709,86,363,walnut);
                for(int i=0;i<6;i++)for(int j=0;j<3;j++){
                    Box(-284+111*i,640,109*j-109,92,12,92,dark,2);
                    Box(-284+111*i,652,109*j-109,58,51,68,leaf,2);
                }
                break;
            case 41:
                Legs(246);
                for(int i=0;i<4;i++){
                    Box(0,246+i*183,0,744,182,464,Tone(honey,i*6));
                    Box(0,299+i*183,241,179,27,18,dark);
                }
                Box(0,978,0,824,74,537,steel);break;
            case 42:
                Top(445);Box(0,491,0,561,562,443,rust,2);
                foreach(int s in new[]{-1,1}){
                    Box(0,520,s*231,512,501,19,ivory,2);
                    for(int j=0;j<8;j++)Box(-187+j*53,559,s*245,19,19,9,ink,2);
                }
                break;
            case 43:
                Box(0,0,0,393,126,393,stone);Box(0,126,0,65,1832,65,walnut);
                for(int i=0;i<4;i++)Box(0,1883-97*i,41,723-i*84,83,16,i%2==1?ivory:rust);
                Box(0,1966,0,111,84,111,brass,2);break;
            case 45:
                Frame(1521,768);
                for(int j=0;j<3;j++){
                    int y=566+356*j;Box(0,y,0,722,37,31,cedar);
                    for(int i=0;i<7;i++)Box(-299+100*i,y-178,24,76,227,17,(i+j)%3==0?rust:cream);
                }
                break;
            case 46:
                Box(0,0,0,443,96,443,stone);
                for(int i=0;i<3;i++)Light(96+i*464,316,65,i%2==0?rust:ivory);break;
            case 47:
                Top(679);Box(0,725,0,740,27,430,rust);
                for(int j=0;j<3;j++)for(int i=0;i<3-j;i++)
                    Box(-149+74*j+i*149,752+j*124,0,142,124,156,ivory,2);
                break;
        }
    }
}
