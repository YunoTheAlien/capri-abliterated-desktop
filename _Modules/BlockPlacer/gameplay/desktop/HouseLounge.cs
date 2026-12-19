namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Overall seat dimensions are independent of the grid. The long cushion
    // shares the back and frame with the other two, without an internal arm.
    void Chaise(){
        Anchor("neoni-chaise",100,0,35);
        B(0,148,0,2800,116,947,walnut);
        B(1876,148,947,924,116,683,walnut);
        B(2,188,947,1874,28,3,honey);
        B(1884,188,1630,902,28,4,honey);
        foreach(int x in new[]{47,1360,1952,2675})foreach(int z in new[]{39,x>1800?1508:811}){
            B(x,0,z,78,148,77,dark);B(x-2,23,z-2,82,23,81,brass);
        }
        B(11,264,10,2778,525,90,dark);
        for(int j=0;j<24;j++)B(38+j*114,284,0,91,479,10,Tone(cedar,-19+j%4*5));
        B(11,789,6,2778,41,98,cedar);
        foreach(int a in new[]{0,2660}){
            B(a,264,100,140,294,796,walnut);
            B(a,558,97,140,37,821,cedar,2);
            for(int j=0;j<6;j++)B(a+21,293+j*41,896,98,28,5,Tone(cedar,-j*5));
            B(a+51,513,901,39,28,5,brass);
        }
        for(int j=0;j<3;j++){
            int x=145+j*840,d=j==2?1280:600;
            uint dye=Tone(0x304963,3*j);
            B(x,264,100,832,517,177,dye,2);
            B(x,264,277,832,31,d+71,teal);
            B(x,295,348,832,155,d,dye,2);
            B(x+9,450,277,814,365,71,Tone(dye,6),2);
            B(x+41,493,348,750,9,4,Tone(dye,26));
            B(x+28,323,348+d,776,9,4,0x547587);
            for(int k=0;k<3;k++){
                int a=x+155+k*245;
                B(a,636,348,26,26,7,indigo,2);
                B(a+6,642,355,14,14,3,0x8e886d);
            }
            for(int k=0;k<23;k++)B(x+30+k*34,450,312+d,19,2,6,0x78898a);
        }
        // A folded sashiko throw over the foot of the chaise.
        B(1815,450,1210,862,24,347,0x893f32);
        B(1815,278,1210,10,172,347,0x893f32);
        for(int j=0;j<5;j++){
            int z=1231+j*68;
            B(1825,474,z,840,3,9,j%2==0?cream:honey);
            B(1811,289,z,4,164,9,j%2==0?cream:honey);
        }
        for(int i=0;i<8;i++)B(1815,243,1218+i*43,8,35,11,cream);
        Cushion(162,450,353,0xb0683f);
    }
    void Cushion(int x,int y,int z,uint fabric){
        B(x,y,z,360,329,142,fabric,2);
        for(int j=0;j<9;j++){
            int a=x+34+j*33,b=Math.Abs(j-4);
            B(a,y+65+19*b,z+142,28,13,4,cream);
            B(a,y+236-19*b,z+142,28,13,4,cream);
        }
        B(x+166,y+137,z+142,27,27,6,brass,2);
    }
    void ReadingChair(){
        Anchor("neoni-armchair",85,0,75);
        foreach(int a in new[]{21,738})foreach(int z in new[]{40,704})B(a,0,z,66,211,66,walnut);
        B(0,211,0,830,72,814,cedar);
        B(0,283,0,830,548,112,walnut);
        for(int j=0;j<8;j++)B(46+95*j,304,-11,68,476,11,Tone(cedar,-j*3));
        B(80,283,112,670,578,134,0x883e29,2);
        B(77,283,246,676,167,572,0xad5836,2);
        foreach(int x in new[]{6,758}){
            foreach(int z in new[]{128,724})B(x,283,z,66,296,62,walnut);
            B(x-4,579,112,74,41,718,cedar,2);
            B(x+6,284,786,53,25,4,brass);
        }
        Cushion(206,450,246,teal);
        B(114,341,818,602,8,3,0xd79a61);
    }
    void ReadingLight(){
        Anchor("neoni-side-lamp",203,0,41);
        foreach(int x in new[]{41,451})foreach(int z in new[]{47,351})B(x,0,z,48,539,48,walnut);
        B(0,539,0,536,48,439,cedar,2);
        B(71,143,54,375,32,341,walnut);
        for(int i=0;i<3;i++)B(121+i*13,175+i*51,91,251,51,241,i==1?rust:indigo);
        B(147,587,89,242,48,231,dark,2);B(254,635,185,28,348,33,brass);
        B(95,1007,51,346,339,324,0xffde99,2);
        foreach(int y in new[]{983,1346})B(91,y,43,354,24,343,dark);
        for(int i=0;i<9;i++)B(101,1020+i*37,375,334,4,3,0xd9a266);
    }
}
