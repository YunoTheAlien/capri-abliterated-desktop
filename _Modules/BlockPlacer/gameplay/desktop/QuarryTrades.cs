namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void DressingShed(){
        Anchor("shed");
        foreach(int x in new[]{1160,5450})foreach(int z in new[]{6010,9610}){
            B(x-44,0,z-44,284,273,284,ash);
            B(x,273,z,196,2407,196,walnut);
            foreach(int y in new[]{332,2400}){
                B(x-7,y,z-9,210,93,214,iron);
                B(x+76,y+23,z+205,44,41,14,brass,2);
            }
            for(int i=0;i<5;i++)
                B(x==1160?1356:x-104*(i+1),2160+i*104,z+34,104*(i+1),104,128,bark);
        }
        foreach(int z in new[]{5986,9586})B(932,2680,z,4960,217,241,bark);
        foreach(int x in new[]{1117,5421})B(x,2897,5692,251,209,4424,bark);
        for(int i=0;i<30;i++){
            int x=1360+i*136;
            B(x,203,6040,127,2030,79,Tone(0x66432f,random.Next(-19,13)));
            B(x+16,268,6119,11,random.Next(1010,1815),5,walnut);
        }
        foreach(int y in new[]{250,1060,2185})B(1359,y,6124,4088,103,74,bark);
        // Pegboard. Drifts and mallets hang by their heads above the low splitting bed.
        foreach(int x in new[]{1790,2040,2290,2540,2790,3040,3290,3540,3790,4040,4290,4540}){
            B(x+7,1500,6100,102,101,201,cedar);
            B(x+26,1160+x%211,6301,49,441-x%211,52,x<3000?steel:honey,2);
            B(x-25,1601,6236,160,86,123,x<3000?iron:ash,2);
        }
        foreach(int x in new[]{1380,4660}){
            B(x,2325,6066,528,67,379,bark);
            B(x+241,2153,6369,32,172,33,iron);
            Lamp(x+257,1805,6386);
        }
        Anchor("canopy");
        for(int j=0;j<12;j++)B(912+444*j,3106,5480,128,142,4793,walnut);
        for(int i=0;i<10;i++)foreach(int z in new[]{5420+i*244,10056-i*244}){
            int y=3248+81*i;
            B(590,y,z,5712,102,244,0x23282e);
            for(int j=0;j<24;j++){
                int x=590+j*238;
                B(x,y+102,z,238,49,244,Tone(0x434c54,random.Next(-10,12)));
                B(x+6,y+151,z,56,35,244,0x5a6365,2);
            }
        }
        B(547,4092,7718,5798,126,282,slate);
        B(530,4218,7689,5832,78,340,0x626567,2);
        // Short indigo valance only over the tool end, with the front left open.
        B(4110,2592,9792,1474,66,96,cedar);
        for(int i=0;i<4;i++){
            int x=4124+366*i;
            B(x,2125,9850,342,467,22,indigo);
            B(x+21,2166,9872,301,12,5,cream);
            for(int j=0;j<5;j++)B(x+79+38*j,2316+Math.Min(j,4-j)*32,9872,34,49,5,ivory);
        }
        Anchor("dressing-bench:30714",2075,0,7048);
        foreach(int x in new[]{77,1513}){
            B(x,0,0,237,179,890,walnut);
            foreach(int z in new[]{51,645})B(x+16,179,z,205,435,195,bark);
            B(x-21,614,12,279,126,866,cedar);
        }
        B(212,241,151,1371,141,220,walnut);
        B(0,740,17,1840,105,853,0x885336);
        B(85,845,165,1187,235,506,0x999891,2);
        for(int j=0;j<7;j++){
            B(174+j*156,1080,400,48,19,54,soot);
            B(184+j*156,1099,410,27,63+j*7,35,steel);
        }
        B(1411,845,202,314,150,148,iron,2);
        B(1520,868,350,62,68,464,honey,2);
        Anchor("wedge-chest:30716",4090,0,7180);
        foreach(int z in new[]{63,480})B(0,0,z,805,105,114,bark);
        for(int j=0;j<5;j++)B(0,105+97*j,0,805,97,650,Tone(cedar,-j*6));
        B(-12,590,-13,829,82,676,walnut);
        foreach(int x in new[]{62,683}){
            B(x,115,650,58,475,17,iron);
            B(x,672,5,58,7,647,iron);
            B(x+17,433,667,26,25,8,brass,2);
        }
        B(352,510,663,96,117,36,brass);
        B(382,533,699,36,41,8,ink);
    }
    void Traveller(){
        Anchor("traveller",10410,0,8650);
        // Timber span over the stone bed. Twin runners carry a winding drum.
        foreach(int x in new[]{0,3500}){
            B(x,0,-267,421,207,2374,ash);
            foreach(int z in new[]{0,1540}){
                B(x+86,207,z,249,3190,249,bark);
                foreach(int y in new[]{216,2870,3215}){
                    B(x+72,y,z-9,277,132,267,iron);
                    foreach(int a in new[]{106,263})B(x+a,y+45,z+258,35,35,9,steel,2);
                }
                for(int i=0;i<6;i++)
                    B(x==0?335:x+86-107*(i+1),2755+i*107,z+58,107*(i+1),107,133,walnut);
            }
            B(x+61,3397,-128,299,201,2047,cedar);
        }
        foreach(int z in new[]{-52,1488}){
            B(-180,3598,z,4281,312,353,bark);
            B(-204,3910,z+42,4329,59,271,iron);
            for(int j=0;j<11;j++)B(168+j*341,3676,z+353,55,55,16,0xb97841,2);
        }
        foreach(int x in new[]{1370,2310}){
            B(x,3969,-195,187,134,2180,0x754534);
            B(x+23,3240,820,141,729,163,iron);
        }
        B(1357,3410,734,1188,261,326,soot,2);
        for(int j=0;j<13;j++)B(1587+53*j,3322,678,50,431,436,Tone(0xaa7e4c,j%2*12),2);
        foreach(int x in new[]{1694,2138})B(x,2048,921,41,1274,44,honey);
        B(1642,1886,856,631,162,171,iron,2);
        B(1861,1636,893,76,250,93,steel);
        B(1873,1576,892,223,76,93,steel,2);
        B(2038,1652,899,58,87,84,steel);
        // Red slings sit on the stone while the empty hook hangs clear.
        foreach(int x in new[]{980,2420})B(x,0,280,354,241,1288,walnut);
        B(811,241,311,2193,976,1236,0x8a8983);
        foreach(int x in new[]{1260,2570}){
            B(x,241,1547,113,976,13,rust);
            B(x,1217,302,113,16,1258,rust);
            B(x,241,298,113,976,13,rust);
        }
        for(int i=0;i<12;i++){
            if(i is 2 or 3 or 9 or 10)continue;
            B(859+i*178,1003,1547,46,214,23,ash);
            for(int j=0;j<4;j++)B(911+i*178,320+j*151,1547,random.Next(38,103),random.Next(8,38),5,Tone(0x97968d,j*7));
        }
    }
    void Stock(){
        Anchor("kerbs:31213",1086,0,12048);
        foreach(int x in new[]{161,1412})B(x,0,0,175,159,901,walnut);
        for(int i=0;i<3;i++)for(int j=0;j<4;j++)B(0,159+i*188,11+j*222,1829,188,209,Tone(0x908f89,random.Next(-21,18)),2);
        Anchor("split-block:31215",3132,0,12130);
        B(0,0,0,1652,863,1444,0x706e6a);
        for(int i=0;i<2;i++)B(i*841,863,23,811,253,1382,Tone(0x848488,16*i),2);
        for(int j=0;j<7;j++){
            B(805,881,145+j*185,53,246,39,iron);
            B(793,1127,140+j*185,79,27,49,steel);
        }
        Anchor("slabs:31223",11040,0,12111);
        for(int i=0;i<4;i++){
            foreach(int x in new[]{190,1528})B(x,294*i,0,152,76,1726,walnut);
            B(0,294*i+76,37,1900,218,1657,Tone(0x999897,-i*7),2);
        }
        Anchor("dunnage:31225",13075,0,12087);
        for(int i=0;i<4;i++)for(int j=0;j<5;j++)
            B(j*6,151*i,158*j,1787,151,149,Tone(0x75492e,random.Next(-15,26)));
        foreach(int x in new[]{371,1394}){
            B(x,604,0,72,11,781,iron);
            B(x,0,781,72,615,13,iron);
        }
    }
}
