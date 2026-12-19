namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Futon(int w){
        int x=w==900?50:180;
        B(x,0,76,w,920,91,dark);
        for(int i=0;i<9;i++)B(x+24+i*(w-48)/9,530,167,(w-48)/9-9,325,21,Tone(cedar,-i*3));
        B(x+28,0,167,w-56,269,2000,walnut);
        B(x-19,269,167,w+38,67,2023,cedar);
        B(x,336,167,w,192,2000,cream,2);
        B(x-5,528,728,w+10,98,1446,teal,2);
        B(x-7,626,723,w+14,48,199,ivory,2);
        for(int i=0;i<3;i++)B(x+11,626,1875+i*55,w-22,6,18,i==1?brass:patina);
        for(int i=0;i<8;i++)for(int j=0;j<4;j++){
            int a=x+w*(2*i+1)/16,z=1013+211*j;
            B(a-23,626,z,46,6,12,patina);B(a-6,626,z+12,12,6,17,patina);
        }
        int n=w==900?1:2;
        for(int i=0;i<n;i++){
            int a=x+w/n*i+84;
            B(a,528,238,w/n-168,118,361,ivory,2);
            B(a+37,646,253,45,5,321,0xc1ae80);
        }
    }
    void Greenery(bool box){
        int x=box?91:279,w=1000-2*x;
        B(x,0,267,w,402,454,box?walnut:patina,2);
        B(x-13,402,255,w+26,48,478,box?cedar:teal,2);
        B(x+21,450,275,w-42,12,431,dark);
        for(int i=0;i<10;i++){
            int a=x+56+(i%5)*(w-118)/4,b=351+i/5*206,h=box?106+i*22:247+(i*137)%585;
            B(a,462,b,16,h,17,leaf);
            uint c=Tone(i%3==0?0x788438u:0x375c3du,i*3);
            B(a-44,462+h,b-49,111,103,115,c,2);
            B(a-73,432+h,b-21,74,57,51,Tone(c,-10),2);
            if(box)B(a-25,565+h,b-30,63,56,71,i%3==0?gold:rust,2);
        }
    }
    void Washroom(string kind){
        if(kind=="neoni-bathtub"){
            B(137,0,105,1726,98,780,walnut);
            B(115,98,95,1770,79,800,0x85a9a3);
            foreach(int z in new[]{95,800})B(115,177,z,1770,416,95,ivory);
            foreach(int x in new[]{115,1790})B(x,177,190,95,416,610,cream);
            for(int i=0;i<14;i++)B(121+i*126,105,895,118,417,22,Tone(cedar,-(i*23)%29));
            B(157,536,895,1690,22,14,brass);
            B(303,593,117,68,165,54,steel);B(303,758,119,66,44,223,brass,2);
            foreach(int x in new[]{1298,1436,1574})B(x,593,91,124,34,812,cedar);
            Jar(1374,627,361,61,130,teal);
            B(1497,627,455,160,72,288,cream,2);B(1500,699,486,148,54,249,indigo,2);
        }else if(kind=="neoni-toilet"){
            B(342,0,251,316,338,514,tile,2);
            B(273,338,164,454,111,704,ivory,2);
            B(297,449,335,406,32,505,walnut,2);B(344,481,391,312,8,391,cream,2);
            B(277,449,93,446,413,230,cream,2);B(266,862,87,468,30,242,ivory,2);
            B(351,755,323,101,26,27,brass);
        }else if(kind=="neoni-bathroom-vanity"){
            Cabinet(85,114,830,0);
            B(76,850,106,848,50,664,tile);
            B(174,900,238,652,88,398,ivory,2);B(214,988,280,572,9,317,0x93b2af,2);
            B(474,900,166,52,259,45,brass);B(476,1159,168,48,34,208,steel);
            B(126,900,106,748,1044,49,dark);B(168,1081,155,664,820,6,0x85a6a8);
            for(int i=0;i<5;i++)B(208+i*31,1400+i*39,161,29,170,3,0x9db7b7);
        }else{
            bool dry=kind=="neoni-clothes-dryer";
            B(156,0,105,688,864,614,dry?tile:cream,2);
            B(156,864,100,688,36,644,steel);
            B(178,703,719,644,120,24,iron);
            B(201,720,743,221,73,9,teal);
            foreach(int x in new[]{602,708})B(x,723,743,64,64,31,brass,2);
            foreach(int j in new[]{0,1,2}){
                int size=474-62*j;
                for(int i=-6;i<=6;i++){
                    int w=(int)(size*Math.Sqrt(1-i*i/46d));
                    B(500-w/2,398+i*(size/13),719+j*19,w,size/13,19,j==0?iron:j==1?steel:0x273940);
                }
            }
            B(310,271,756,44,145,25,patina);B(354,242,764,42,62,19,patina);
            for(int i=0;i<6;i++)B(189+i*33,92,719,14,55,7,iron);
        }
    }
    void Studio(string kind){
        if(kind=="fueled-smithy"){
            B(117,0,101,1368,711,743,soot);
            for(int i=0;i<5;i++)for(int j=0;j<6;j++){
                if(i>0 && i<4 && j>=2 && j<=3)continue;
                B(126+j*224,11+i*140,844,215,131,38+random.Next(29),Tone(0x736359,random.Next(-24,18)),2);
            }
            B(97,711,85,1417,97,831,iron);
            B(183,808,121,1237,118,722,ink);
            for(int i=0;i<9;i++)for(int j=0;j<4;j++){
                int h=random.Next(30,133);
                B(222+i*128,926,201+j*131,118,h,122,Tone((i+j)%3==0?copper:soot,random.Next(-13,29)),2);
            }
            B(597,163,844,408,358,26,0x891f0d);
            for(int i=0;i<7;i++)B(613+i*54,163,870,47,random.Next(140,333),19,i%2==0?0xf27625:gold);
            foreach(int leg in new[]{175,1323})B(leg,926,126,79,766,69,iron);
            for(int j=0;j<7;j++)B(111+j*70,1692+j*73,108,1380-j*140,73,706-j*60,Tone(soot,j*4));
            B(598,2203,112,422,509,303,iron);
            B(2031,0,183,562,594,566,walnut,2);
            B(1954,594,148,716,93,658,iron);B(2128,687,258,372,213,386,soot);
            B(1883,900,251,899,143,401,iron);B(1765,971,328,118,72,241,steel);
            B(2178,1043,467,486,55,53,cedar);B(2033,1043,364,145,129,247,soot,2);
            return;
        }
        int w=kind=="neoni-craft-workbench"?2800:812;
        int x=w==812?94:100;
        foreach(int a in new[]{x+19,x+w-96})foreach(int z in new[]{167,683})B(a,0,z,77,839,79,dark);
        B(x+29,245,170,w-58,49,564,walnut);
        B(x,839,122,w,61,694,cedar);
        if(w==2800){
            B(136,900,142,2728,1196,44,walnut);
            for(int i=0;i<14;i++)B(151+i*193,940,186,183,1108,9,Tone(cedar,random.Next(-27,16)));
            foreach(int y in new[]{1161,1766})B(149,y,195,2700,55,92,dark);
            for(int i=0;i<8;i++){
                int a=279+i*196;
                B(a,1260-i%3*62,287,43,579+i%3*62,41,honey);
                B(a-57,1665,328,165,118+i%3*41,52,i%2==0?steel:iron,2);
                B(a+6,1726,380,16,18,9,gold);
            }
            for(int j=0;j<4;j++)Jar(1941+j*217,1821,238,72,148,j%2==0?teal:copper);
            B(190,900,305,613,49,352,stone);
            B(252,949,341,169,173,241,patina);B(498,949,345,76,167,228,teal);
            B(421,1001,427,77,42,53,steel);
            for(int j=0;j<6;j++)B(1810,900+52*j,257,916,52,388,Tone(honey,j%2*18));
        }else if(kind=="neoni-3d-printer"){
            B(142,900,177,716,182,564,iron);
            B(187,934,741,288,109,9,teal);
            foreach(int a in new[]{182,767})foreach(int z in new[]{205,644})B(a,1082,z,49,621,46,ink);
            B(160,1703,189,680,63,542,iron);
            B(221,1514,637,562,39,44,steel);B(433,1372,589,124,182,94,copper);
            B(317,1082,312,361,124,309,patina,2);B(367,1206,366,260,99,199,teal,2);
        }else{
            B(163,900,201,404,276,356,patina,2);B(204,967,557,322,133,19,ink);
            for(int i=0;i<4;i++)B(247+i*63,990,576,31,78,8,i==0?copper:gold);
            B(639,900,328,164,76,247,iron);B(680,976,382,74,262,79,steel);B(677,1238,375,80,150,86,walnut);
            B(172,900,583,377,19,180,teal);
            for(int i=0;i<5;i++)B(187+i*66,919,591,39,16,119,brass);
        }
    }
}
