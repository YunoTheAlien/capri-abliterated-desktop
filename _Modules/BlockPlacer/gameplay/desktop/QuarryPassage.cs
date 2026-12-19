namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Adit(){
        Anchor("adit");
        B(6750,0,853,3500,2860,180,0x171b22);
        B(6750,0,1033,112,2860,2990,slate);
        B(10138,0,1033,112,2860,2990,slate);
        // The inner sets recede towards the dark loading end of the adit.
        foreach(int z in new[]{1238,2550,3912,4710}){
            uint timber=z<3000?0x3e302bu:0x69402bu;
            foreach(int x in new[]{6721,9835}){
                B(x-15,-8,z-9,310,262,314,ash);
                B(x,254,z,280,2246,283,timber);
                foreach(int y in new[]{310,2034,2297}){
                    B(x-9,y,z-10,298,88,303,iron);
                    B(x+109,y+22,z+293,46,46,16,steel,2);
                }
                for(int j=0;j<4;j++)B(x+45+53*j,517+j*24,z+283,9,random.Next(678,1322),5,Tone(timber,-15));
            }
            B(6850,2500,z-23,3300,341,329,timber);
            B(6832,2841,z+18,3336,96,244,dark);
            foreach(int x in new[]{6801,9935}){
                B(x,2506,z+306,94,326,19,iron);
                B(x+25,2655,z+325,42,41,14,steel,2);
            }
            for(int i=0;i<4;i++)foreach(int x in new[]{7001,9835-83*(i+1)})
                B(x,2140+90*i,z+42,83*(i+1),90,191,timber);
        }
        // Blue mineral streaks recede into the rock beyond the last frame.
        for(int i=0;i<12;i++){
            int x=7050+i*234;
            for(int j=0;j<6;j++)B(x+j*18,300+244*j+(i*107)%610,1033,random.Next(27,99),221,53,
                Tone(i%3==0?0x398e94u:0x293c49u,random.Next(-16,22)),2);
        }
        foreach(int x in new[]{6835,9955}){
            B(x-23,1951,4993,48,51,410,iron);
            B(x-12,1818,5311,24,133,25,brass);
            Lamp(x,1470,5324);
        }
        // Indigo crest with a pair of ochre mountains over the lintel.
        B(7940,2428,5016,1120,518,48,bark);
        B(7974,2459,5064,1052,453,22,indigo);
        for(int i=0;i<7;i++){
            int w=48+i*56;
            B(8330-w/2,2793-i*44,5086,w,44,11,gold);
            if(i>=2)B(8760-w/2,2793-i*44,5086,w-80,44,11,cream);
        }
    }
    void Lamp(int x,int y,int z){
        B(x-83,y,z-84,166,348,168,ink,2);
        B(x-101,y+52,z-100,202,243,200,0xffb44e,2);
        foreach(int a in new[]{-99,81})foreach(int b in new[]{-97,80})
            B(x+a,y+30,z+b,18,288,17,iron);
        foreach(int h in new[]{23,288})B(x-116,y+h,z-114,232,33,228,soot,2);
    }
    void HighCut(){
        Anchor("upper-cut");
        B(10250,0,2663,6750,2098,2337,0x646264);
        for(int i=0;i<9;i++){
            int x=10265+i*480;
            B(x,12,5000,465,2071,random.Next(71,181),Tone(0x877e75,random.Next(-14,18)));
            for(int j=0;j<4;j++)B(x+45+j*112,1648,5053,33,437,161,0x514f50,2);
        }
        // Landing and ten 190 mm rises. Handrails return along the exposed ledge.
        for(int j=0;j<10;j++){
            int y=(j+1)*190,z=7800-j*311;
            B(14720,0,z,1760,y-39,311,0x6b6460);
            B(14699,y-39,z,1802,39,311,Tone(0xada9a0,random.Next(-12,10)));
            B(14740,y-33,z+311,1704,24,7,ash);
            foreach(int x in new[]{14610,16509}){
                B(x,y+861,z,112,106,311,bark);
                if(j<9)B(x+12,y+967,z,88,84,92,cedar);
                if(j%2==0 || j==9)B(x+13,0,z+106,86,y+861,88,walnut);
            }
        }
        foreach(int x in new[]{10338,11740,13142,14544}){
            B(x,2098,4635,126,1060,135,bark);
            B(x-14,3158,4621,154,61,163,iron);
        }
        foreach(int y in new[]{2485,3030})B(10343,y,4770,4320,91,80,walnut);
        foreach(int z in new[]{2635,3053,3471,3889,4307})B(10355,2098,z,115,957,118,bark);
        B(10470,2971,2572,67,91,2100,walnut);
        foreach(int z in new[]{2664,3622,4580})B(16517,2098,z,113,977,139,bark);
        B(16630,2965,2614,83,86,2386,walnut);
    }
    void Tramway(){
        // Seat the ties in gravel with 4 mm showing, below every bookmark.
        Anchor("tram",0,-45);
        for(int j=0;j<21;j++){
            int z=1123+595*j;
            B(7030,-5,z,1320,54,175,Tone(bark,random.Next(-10,14)));
            foreach(int x in new[]{7220,8080}){
                B(x-133,49,z+10,266,14,155,iron);
                foreach(int d in new[]{-111,77})B(x+d,63,z+67,34,28,32,0x9e6944,2);
            }
        }
        foreach(int x in new[]{7220,8080}){
            B(x-63,63,1056,126,21,12456,0x53433c);
            B(x-19,84,1056,38,58,12456,0x773f29);
            B(x-33,142,1056,66,25,12456,steel);
            B(x-79,167,13179,158,195,204,iron);
        }
        B(6985,362,13159,1330,182,244,walnut);
        // Narrow gauge tip wagon. Flanged wheels sit over both rails.
        Anchor("wagon",7650,122,9065);
        foreach(int z in new[]{-376,376}){
            B(-530,141,z-36,1060,74,72,ink);
            foreach(int x in new[]{-430,430}){
                for(int i=0;i<9;i++){
                    int half=(int)Math.Sqrt(178*178-Math.Pow((i-4)*38,2));
                    B(x-56,7+i*38,z-half,112,38,2*half,iron);
                }
                B(x-46,0,z-48,92,7,96,steel);
                B(x-72,110,z-68,144,136,136,0x815435,2);
                B(x-64,246,z-79,128,123,158,soot);
            }
        }
        B(-538,369,-720,1076,127,1440,bark);
        foreach(int z in new[]{-828,720})B(-209,391,z,418,76,108,iron);
        for(int i=0;i<5;i++){
            int w=464+i*32;
            B(-w,496+i*112,-661,w*2,112,1322,Tone(0x82472d,i*6));
            foreach(int x in new[]{-w-17,w})foreach(int z in new[]{-551,-41,469}){
                B(x,496+i*112,z,17,112,82,iron);
                B(x-5,531+i*112,z+25,27,34,32,steel,2);
            }
        }
        B(-631,1056,-688,1262,70,1376,slate);
        for(int i=0;i<5;i++)for(int j=0;j<6;j++)
            B(-584+i*232,1126,-633+j*209,224,random.Next(81,272),201,Tone(0x817e78,random.Next(-39,44)),2);
    }
}
