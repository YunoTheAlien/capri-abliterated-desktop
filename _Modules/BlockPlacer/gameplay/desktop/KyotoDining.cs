namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Shelves(){
        Anchor("Crockery",0,0,2300,1);
        foreach(int y in new[]{1420,1800}){
            B(0,y,172,1550,45,345,cedar);
            B(0,y+4,517,1550,29,8,honey);
            foreach(int x in new[]{94,1350}){
                B(x,y-150,173,45,150,46,dark);
                B(x,y-46,219,45,46,205,walnut);
            }
        }
        for(int i=0;i<8;i++){
            int x=100+i*187;
            Jar(x,1845,347,58,152+i%3*40,i%3==0?patina:i%3==1?cream:copper);
            for(int j=0;j<2+i%3;j++)B(x-81,1465+j*33,270,162,33,162,(j+i)%3==0?indigo:ivory,2);
        }
        B(990,1202,95,493,23,116,brass);
        for(int i=0;i<3;i++){
            int x=1050+i*155;
            B(x,1073,211,22,150,21,walnut);
            B(x-46,1010,212,114,102,24,i==0?steel:copper,2);
        }
        Anchor("Tea chest",0,0,4640,1);
        B(0,0,193,1500,78,357,ink);
        B(0,78,190,1500,1660,33,dark);
        foreach(int x in new[]{0,740,1458})B(x,112,223,42,1626,322,walnut);
        foreach(int y in new[]{78,696,1030,1360,1738})B(4,y,229,1492,34,342,cedar);
        for(int i=0;i<4;i++){
            int x=19+i*368;
            B(x,120,537,350,546,49,walnut);
            for(int j=0;j<6;j++)B(x+26+j*51,146,586,30,495,9,Tone(cedar,j-16));
            B(x+142,376,595,75,66,23,brass,2);
        }
        B(38,138,495,1419,48,42,dark);
        uint[] colours=[patina,rust,cream,indigo,walnut,leaf,0x966047];
        for(int j=0;j<3;j++){
            int y=new[]{730,1064,1394}[j];
            for(int i=0;i<2;i++){
                int start=57+i*740;
                if(i==j%2){
                    int x=start;
                    while(x<start+577){
                        int w=random.Next(32,71),h=random.Next(173,272);
                        B(x,y,321,w,h,198,colours[random.Next(colours.Length)]);
                        B(x+4,y+h-37,519,w-8,9,2,gold);
                        B(x+5,y+19,519,w-10,4,2,cream);
                        x+=w+5;
                    }
                }else for(int k=0;k<3;k++)Jar(start+103+203*k,y,399,78,183+27*(k%2),k==1?teal:ivory);
            }
        }
        Anchor("Plant",388,1772,3440);
        B(-96,0,-97,192,173,194,patina,2);
        B(-103,173,-105,206,25,210,teal,2);
        for(int j=0;j<12;j++){
            int x=-77+41*(j%4),z=-61+56*(j/4)+j%4*4,h=64+14*j;
            B(x,198,z,9,h,8,leaf);
            B(x-28,198+h,z-23,62,46,68,Tone(leaf,random.Next(-16,37)),2);
        }
        Anchor("Spice rail",2830,1430,184);
        B(0,0,0,543,33,180,walnut);
        for(int i=0;i<4;i++)Jar(76+i*126,33,78,47,118,i==1?copper:teal);
        Anchor("Sill",930,1035,180);
        for(int j=0;j<3;j++){
            int x=80+j*160;
            B(x,0,0,117,110,106,j==1?ivory:rust,2);
            for(int i=0;i<4;i++)B(x+17+i*20,110,32+random.Next(-18,22),17,random.Next(69,197),28,Tone(leaf,random.Next(-21,32)),2);
        }
        Anchor("Tenugui",1160,0,840);
        foreach(int x in new[]{0,282})B(x,711,-55,20,17,73,brass);
        B(-8,706,18,319,29,22,brass,2);
        B(36,334,40,228,402,12,indigo);
        for(int i=0;i<6;i++)B(43+i*38,334,52,12,402,4,0x394c63);
        for(int i=0;i<3;i++)B(36,359+i*16,56,228,6,3,cream);
        Anchor("Mat",1020,0,979);
        B(0,0,0,1580,10,495,0x9f7349);
        for(int i=0;i<2;i++)for(int j=0;j<3;j++)B(31+i*1450+j*23,10,2,13,2,490,indigo);
    }
    void Chair(string name,int x,int z,int yaw){
        Anchor(name,x,0,z,yaw);
        foreach(int a in new[]{-202,160})foreach(int b in new[]{-205,163}){
            B(a,0,b,42,b<0?849:392,42,walnut);
            B(a+2,6,b+2,38,34,38,brass);
        }
        B(-210,392,-163,420,33,382,cedar);
        B(-190,425,-156,380,25,361,indigo,2);
        B(-206,791,-212,412,55,43,cedar);
        B(-163,528,-201,326,36,31,cedar);
        for(int j=0;j<5;j++)B(-133+61*j,564,-193,22,227,19,walnut);
        foreach(int a in new[]{-199,163})B(a,164,-163,34,32,326,walnut);
        B(-160,188,169,320,29,30,dark);
    }
    void Dining(){
        Anchor("Dining",2120,0,2570);
        foreach(int a in new[]{86,1336})foreach(int b in new[]{87,674}){
            B(a,0,b,77,702,77,walnut);
            B(a+1,30,b+1,75,44,75,brass);
        }
        foreach(int z in new[]{105,689})B(163,581,z,1173,121,40,dark);
        foreach(int x in new[]{98,1346})B(x,581,164,44,121,510,walnut);
        B(5,699,4,1490,15,832,dark);
        for(int i=0;i<4;i++){
            B(0,714,i*210,1500,36,208,Tone(0xb27443,i*4-8));
            for(int j=0;j<9;j++)B(random.Next(10,1070),750,i*210+11+j*21,random.Next(35,414),1,random.Next(2,5),Tone(cedar,random.Next(6,25)));
        }
        Chair("Seat north",2880,2300,0);
        Chair("Seat south",2880,3670,2);
        Chair("Seat west",1840,2970,1);
        Chair("Seat east",3890,2970,3);
        Anchor("Runner",2680,751,2500);
        B(0,0,66,394,7,848,indigo);
        foreach(int z in new[]{57,914}){
            B(0,-171,z,394,178,9,indigo);
            for(int i=0;i<4;i++)B(0,-139+i*17,z==57?54:923,394,7,3,i%2==0?gold:cream);
            for(int i=0;i<22;i++)B(7+i*17,-196,z+2,8,25,5,cream);
        }
        Anchor("Tea",2870,758,2969);
        B(-146,0,-142,292,24,284,walnut,2);
        B(-92,24,-82,168,115,172,patina,2);B(-66,139,-56,117,24,120,teal,2);
        B(-27,163,-15,37,22,37,brass,2);
        B(-145,85,-16,53,31,33,patina);B(76,77,-14,53,27,24,teal);
        foreach(int x in new[]{-417,410}){
            B(x-105,-7,-103,210,18,206,ivory,2);
            B(x-74,11,-69,148,39,138,rust,2);
            B(x-60,50,-57,120,4,114,cream,2);
            foreach(int i in new[]{139,159})B(x+i,-7,-115,9,10,226,dark);
        }
        foreach(int z in new[]{-251,232}){
            B(-49,0,z-48,98,90,96,cream,2);
            B(-40,90,z-39,80,3,78,walnut,2);
        }
        Anchor("Pendant",2870,0,2990);
        B(-100,2624,-98,200,106,196,dark,2);
        B(-11,2190,-10,22,434,20,ink);
        B(-94,2132,-98,188,58,196,walnut);
        for(int j=0;j<9;j++){
            int r=188-(j-4)*(j-4)*3,y=1840+j*32;
            B(-r,y,-r,2*r,27,2*r,0xffcf78);
            B(-r-1,y+27,-r-1,2*r+2,5,2*r+2,0x92502c);
        }
        B(-110,2128,-110,220,4,220,brass);
        B(-131,1805,-130,262,35,260,dark,2);
        B(-96,1799,-95,192,6,190,0xffdb8f);
    }
}
