namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen AssemblyHall(){
        var q=Blank();q.StreetFrame(14000,12000,5500,4200,0x8c5f3e,false);
        q.CouncilRoom();q.HallLobby();q.CleanBoards();return q;
    }
    void CouncilRoom(){
        // Two adjoining 2400 x 750 tables on each side, clear chair backs,
        // separate tatami room for smaller gatherings.
        Anchor("office-west",8160,0,0);B(-93,1,56,186,2978,44,bark);
        ShopPost("office-west",8160,5500);ShopBay("office-west",8160,0,3,5500);
        ServiceDoor(100,8060,5500);ServiceDoor(8260,13900,5500);
        for(int row=0;row<2;row++)for(int i=0;i<2;i++){
            Anchor("council",1430+i*2404,0,1810+row*754);
            foreach(int a in new[]{72,2264})foreach(int b in new[]{77,606})B(a,0,b,64,681,64,walnut);
            B(136,555,96,2128,126,48,bark);
            B(0,681,0,2400,47,750,birch);
            B(3,697,750,2394,12,4,honey);
            for(int j=0;j<3;j++){
                int a=198+791*j,b=192+row*164;
                B(a,728,b,364,19,256,indigo);
                B(a+23,747,b+7,311,12,229,ivory);
                for(int k=0;k<6;k++)B(a+71,759,b+40+29*k,random.Next(94,221),2,8,steel);
                B(a+425,728,b+19,94,93,99,patina,2);
            }
        }
        for(int j=0;j<6;j++){
            Chair("council-north",1820+804*j,1465,0);
            Chair("council-south",1820+804*j,3688,2);
        }
        Chair("chair",1038,2581,1);Chair("clerk",6626,2581,3);
        Anchor("north",5015,0,64);
        B(0,1210,0,2920,1234,54,walnut);
        B(38,1243,54,2844,1166,36,0x314843);
        for(int j=0;j<10;j++){
            B(122,1367+j*94,90,random.Next(210,1269),21,7,cream);
            B(1608,1367+j*94,90,random.Next(131,916),33,6,j%3==0?honey:tile);
        }
        Anchor("tatami",8394,0,290);
        for(int i=0;i<3;i++)for(int j=0;j<5;j++){
            int a=1800*i,b=960*j;
            B(a,0,b,1798,38,958,Tone(0xccac71,(i+j)%3*6));
            foreach(int z in new[]{b+3,b+901})B(a+1,38,z,1796,6,54,teal);
            for(int k=0;k<30;k++)B(a+4,38,b+62+k*28,1790,2,4,0xba975f);
        }
        foreach(int x in new[]{1862,3145})foreach(int z in new[]{1824,2425})B(x,36,z,73,278,73,bark);
        B(1716,314,1723,1604,48,916,walnut,2);
        foreach(int x in new[]{2122,2814})foreach(int z in new[]{967,2930}){
            B(x-291,40,z,579,92,551,indigo,2);
            B(x-242,132,z+54,484,9,449,teal,2);
        }
        B(2183,362,1945,690,29,482,cedar,2);
        Jar(2529,391,2162,111,165,teal);
        foreach(int a in new[]{2304,2743})B(a,391,2162,88,75,91,ivory,2);
    }
    void HallLobby(){
        Anchor("desk:181219",2867,0,11139,1);Table("neoni-desk");
        B(384,750,225,594,67,431,teal);
        foreach(int a in new[]{405,687}){
            B(a,817,247,274,11,386,cream);
            for(int i=0;i<10;i++)B(a+22,828,279+i*32,188-i*7,2,7,ink);
        }
        Jar(1376,750,375,86,157,patina);
        for(int j=0;j<6;j++)B(1345+12*j,927,363,9,89+j*9,12,bark);
        Chair("seat:181319",2361,10143,1);
        Anchor("archive:181217",105,0,11183,1);LowLibrary(false);
        Anchor("archive:181222",13986,0,9120,3);LowLibrary(false);
        Anchor("waiting:181517",12377,0,11865,2);
        Settle(0,3,0,true,true);
        StreetPlant(465,11578);StreetPlant(13278,11538);
        Anchor("south",7000,0,12000);
        foreach(int a in new[]{-2100,2100}){
            B(a-100,0,1380,200,2600,200,walnut);
            B(a-127,1,1354,254,184,252,stone,2);
            B(a-121,2290,100,242,156,1280,walnut);
            B(a-282,2361,1328,564,203,297,bark);
            B(a-119,246,1361,238,94,238,iron);
            B(a-37,1478,1580,74,453,232,iron);
            B(a-129,1233,1631,258,310,215,0xd68738,2);
        }
        B(-2560,2600,1333,5120,176,298,cedar);
        B(-2543,2776,138,5086,91,1782,walnut);
        for(int j=0;j<8;j++){
            int h=(7-j)*37;
            B(-2644,2867,136+225*j,5288,77+h,225,0x343238);
            for(int i=0;i<23;i++)B(-2612+i*228,2944+h,136+225*j,64,42,225,0x55545a,2);
        }
        B(-770,2216,1631,1540,602,71,dark);
        for(int j=-4;j<=4;j++)B(109*j-48,2453-Math.Abs(j)*42,1702,96,196,13,brass);
    }
}
