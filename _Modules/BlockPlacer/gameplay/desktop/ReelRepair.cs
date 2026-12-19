namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void ReelCounter(){
        Anchor("reel-case",2517,0,4364);
        B(47,0,75,3126,110,618,dark);
        B(11,110,22,3192,325,699,walnut);
        B(11,435,22,3192,32,699,0x486960);
        for(int j=0;j<9;j++)B(24+j*351,115,721,330,307,17,Tone(cedar,random.Next(-12,12)));
        foreach(int x in new[]{21,1088,2117,3150})foreach(int z in new[]{27,675})
            B(x,467,z,40,421,40,brass);
        for(int i=0;i<8;i++){
            int a=197+i*372;
            uint c=i%2==0?steel:brass;
            B(a-97,467,221,194,39,278,indigo);
            B(a-24,506,262,48,107,56,iron);
            B(a-81,613,201,162,116,154,c,2);
            B(a-66,615,355,132,112,73,soot,2);
            B(a-78,610,428,156,126,23,c,2);
            B(a+81,657,256,55,28,24,steel);
            B(a+136,590,256,16,96,22,steel);
            B(a+152,585,247,42,32,46,bark,2);
            PriceCard(a-74,467,513,320+i*50);
        }
        B(0,888,0,3220,64,774,0x9f6441);
        B(5,911,774,3210,15,9,brass);
        B(151,952,123,601,157,459,0x374441);
        B(175,1109,277,547,154,222,iron);
        B(243,1152,499,414,82,8,0x182725);
        for(int i=0;i<4;i++)B(227+i*122,1109,165,99,29,62,ivory);
        B(1138,952,54,1280,63,611,indigo);
        for(int i=0;i<6;i++){
            B(1191+i*191,1015,204,132,174,181,Tone(teal,i*5));
            B(1184+i*191,1189,190,145,32,209,cream);
            B(1224+i*191,1060,385,74,52,7,honey);
        }
        // Bait coolers by the waterside entrance.
        Anchor("bait",6647,0,6873);
        for(int i=0;i<2;i++){
            int a=833*i;
            B(a,0,0,805,514,582,0x30586a,2);
            B(a-6,514,-14,817,89,610,ivory,2);
            foreach(int j in new[]{137,593})B(a+j,442,582,81,115,32,steel);
            B(a+216,164,582,368,147,10,cream);
            for(int j=0;j<5;j++)B(a+272+j*51,184,592,22,90,4,indigo);
        }
    }
    void RepairTable(){
        Anchor("rod-service",308,0,192);
        foreach(int a in new[]{34,2950})foreach(int b in new[]{34,701})B(a,0,b,91,816,91,dark);
        B(69,580,145,2987,236,542,walnut);
        B(0,816,0,3100,63,831,cedar);
        for(int i=0;i<4;i++){
            B(158+i*696,589,687,687,201,52,honey);
            B(410+i*696,691,739,168,37,26,brass);
        }
        // Rod wrapping jig, two padded rests and the winding spool.
        B(277,879,258,1954,41,402,iron);
        foreach(int a in new[]{341,2138}){
            B(a,920,421,47,199,138,soot);
            B(a-4,1119,434,55,19,111,ink);
        }
        B(33,1138,475,2738,25,26,ink);
        B(2466,1131,471,361,42,39,honey,2);
        for(int i=0;i<7;i++)B(452+287*i,1134,471,17,34,35,copper);
        B(1169,920,419,31,94,64,ink);
        B(1200,945,398,146,102,106,indigo,2);
        B(1346,920,404,24,117,108,iron);
        B(1288,1047,489,4,91,4,copper);
        for(int j=0;j<4;j++){
            int a=2426+j*146;
            B(a,879,138,122,17,119,cream);
            B(a+13,896,148,96,143,99,j%2==0?rust:patina,2);
            B(a,1039,138,122,21,119,ivory);
        }
        Anchor("repair-seat",1462,0,1431);
        foreach(int x in new[]{0,372})foreach(int z in new[]{0,369})B(x,0,z,41,419,41,walnut);
        B(-31,419,-31,475,52,474,cedar,2);
        B(-17,471,-17,448,57,449,0x574332,2);
    }
}
