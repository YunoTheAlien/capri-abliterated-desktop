namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Local joinery sized for a standing worker, with a thick replaceable top.
    void Trestle(int w,int h,int d){
        foreach(int x in new[]{34,w-139})foreach(int z in new[]{35,d-140}){
            B(x,0,z,105,h-84,105,bark);
            B(x-3,18,z-3,111,66,111,iron);
        }
        foreach(int z in new[]{51,d-117})B(139,h-223,z,w-278,139,66,walnut);
        B(91,154,55,w-182,76,d-110,walnut);
        for(int i=0;i<4;i++)B(0,h-84,d*i/4,w,84,d/4,Tone(cedar,random.Next(-12,8)));
        for(int i=0;i<27;i++)
            B(random.Next(16,w-354),h-1,10+i*(d-24)/27,random.Next(106,324),2,3,Tone(cedar,random.Next(-33,21)));
        foreach(int x in new[]{60,w-117})B(x,h-84,d,57,84,7,iron);
    }
    void ShopFittings(){
        Anchor("bench:91220",4040,0,1140);
        Trestle(1910,865,804);
        // Two low slatted bins under the sharpening stones, open at the top.
        foreach(int x in new[]{243,1004}){
            B(x,230,138,632,42,496,bark);
            foreach(int a in new[]{x,x+591})B(a,272,138,41,301,496,walnut);
            for(int j=0;j<3;j++)foreach(int z in new[]{141,599})
                B(x+41,272+105*j,z,550,89,29,Tone(cedar,-13*j));
            B(x+214,506,628,204,44,6,cream);
            B(x+227,522,634,173,13,4,ash);
            for(int j=0;j<9;j++)B(x+61+56*j,272,208,44,239+(j*61)%160,317,Tone(steel,-j*6));
        }
        // Screw vise clamped around the lip, with two jaws and sliding tommy bar.
        B(177,865,397,301,62,350,slate,2);
        B(211,927,507,225,123,271,iron);
        B(231,952,778,180,69,155,slate);
        foreach(int z in new[]{708,858}){
            B(178,1021,z,295,76,75,iron);
            B(178,1097,z,295,26,75,steel);
        }
        B(278,936,933,93,94,59,iron,2);
        B(311,763,992,24,390,26,steel);
        foreach(int y in new[]{730,1153})B(302,y,987,42,33,36,iron,2);
        foreach(int i in new[]{0,1,2}){
            int x=726+i*317;
            B(x,865,140,266,48,143,bark);
            B(x+8,913,145,250,53,133,Tone(0x928779,22*i));
        }
        for(int i=0;i<5;i++){
            int z=394+71*i;
            B(1008,865,z,394,19,41,Tone(steel,i*9));
            B(1402,865,z+4,58,22,33,brass);
            B(1460,865,z,203,26,41,Tone(walnut,i*12),2);
        }
        // Racked blades are on a wall rail, independent of the trestle.
        Anchor("rack",4010,0,1010);
        B(0,1270,-44,1880,74,83,walnut);
        for(int i=0;i<10;i++){
            int x=75+185*i;
            B(x+3,1312,39,20,20,108,brass);
            B(x+79,1312,39,20,20,108,brass);
            int grip=211+27*(i%4);
            B(x+25,1332-grip,73,52,grip,28,Tone(i%3==0?lacquer:cedar,i*3));
            B(x+17,1332,68,73,23,37,brass);
            if(i<4){
                B(x-18,1355,61,132,61,58,iron,2);
                B(x-26,1358,65,11,55,49,steel);
                B(x+114,1367,73,24,40,29,steel,2);
            }else{
                int w=34+15*(i-4);
                B(x+51-w/2,1355,71,w,71,31,Tone(steel,7*i));
                B(x+51-w/2,1426,73,w,13,26,cream);
            }
        }
        Anchor("drawers:91222",6060,0,1120);
        B(12,0,22,1810,106,631,dark);
        B(0,106,0,1840,742,690,bark);
        B(-9,848,-6,1858,56,712,cedar);
        for(int j=0;j<4;j++)for(int i=0;i<5;i++){
            int x=21+i*361,y=122+180*j;
            B(x,y,690,350,168,27,Tone(walnut,random.Next(-9,23)));
            B(x+137,y+104,717,77,39,6,brass);
            B(x+143,y+109,723,65,28,2,cream);
            foreach(int a in new[]{100,227})B(x+a,y+55,717,22,27,32,ink);
            B(x+93,y+46,749,161,25,14,iron);
        }
        // Cubbies with colour-coded abrasives, folded cloth and handles.
        B(0,904,0,1840,1060,62,bark);
        foreach(int x in new[]{0,449,898,1347,1796})B(x,904,62,44,1060,366,walnut);
        foreach(int y in new[]{1406,1964})B(-2,y,-5,1844,41,444,cedar);
        for(int i=0;i<8;i++){
            int x=91+449*(i%4),y=i<4?904:1447;
            if(i%3==0){
                B(x,y,89,290,210,298,0x453331);
                for(int j=0;j<5;j++)B(x+16+j*52,y+210,random.Next(129,280),44,random.Next(110,269),49,Tone(honey,-j*13),2);
            }else{
                for(int j=0;j<4;j++){
                    int a=x+random.Next(-13,18);
                    B(a,y+78*j,83,303,78,304,Tone(i%2==0?indigo:patina,random.Next(-17,29)),2);
                    B(a+24,y+78*j+22,387,49,34,4,cream);
                }
            }
        }
        Anchor("iron-stock:91323",7960,0,2070,3);
        // East rack faces west. Long bar stock rests on pairs of iron brackets.
        foreach(int x in new[]{172,1540}){
            B(x,0,18,95,1900,91,iron);
            B(x-36,0,109,166,75,406,soot);
            for(int i=0;i<5;i++)B(x+5,210+325*i,109,85,56,404,iron);
        }
        for(int i=0;i<5;i++)for(int j=0;j<6;j++){
            int y=266+325*i,z=122+62*j;
            B(27+j*13,y,z,1770-j*31,39,52,Tone(i==1?copper:steel,random.Next(-49,12)),2);
        }
        Anchor("seat:91623",7960,0,5190,3);
        foreach(int x in new[]{91,1419})foreach(int z in new[]{34,370})B(x,0,z,93,379,83,bark);
        B(105,179,84,1390,67,68,walnut);
        for(int i=0;i<4;i++)B(0,379,i*123,1600,61,121,Tone(lacquer,i*4));
        foreach(int x in new[]{97,858}){
            B(x,440,34,631,76,429,indigo,2);
            B(x+27,516,52,574,5,9,0x819895);
        }
        Anchor("orders:91617",1100,0,5092);
        Trestle(2770,925,756);
        // Customer face toward the entrance. Wrapping shelf and recessed boards.
        B(140,68,649,2490,634,69,oakTrim);
        for(int i=0;i<23;i++)B(145+i*108,98,718,98,624,26,Tone(cedar,random.Next(-32,2)));
        B(106,705,744,2558,57,13,walnut);
        B(106,93,744,2558,51,13,walnut);
        // Indigo display tray with a graduated set of finished kitchen knives.
        B(201,925,92,1302,31,590,bark);
        B(227,956,117,1250,11,540,indigo);
        for(int j=0;j<6;j++){
            int x=301+j*199,z=169+18*j;
            B(x,967,z,91-j*5,13,273-18*j,steel);
            B(x,980,z,16,3,273-18*j,ivory);
            B(x+23,967,442,46,34,37,brass);
            B(x+25,967,479,42,33,141,Tone(lacquer,j*9),2);
        }
        B(1857,925,174,474,20,325,lacquer);
        foreach(int x in new[]{1864,2094}){
            B(x,945,179,227,23,312,cream);
            for(int j=0;j<6;j++)B(x+22,968,211+41*j,random.Next(100,183),2,5,ash);
        }
        B(2424,925,171,119,156,126,patina,2);
        for(int i=0;i<3;i++)B(2436+i*33,1081,220+i*14,17,102+i*17,17,Tone(cedar,i*23));
        // A split leather apron on a wooden wall peg, just behind the sales desk.
        Anchor("apron",1013,0,5010,1);
        B(0,1790,-48,740,90,81,bark);
        B(341,1802,33,58,48,117,brass,2);
        foreach(int x in new[]{313,399})B(x,1550,83,28,300,15,walnut);
        B(313,1850,83,114,21,15,walnut);
        B(176,1269,68,393,293,37,0x864126);
        B(84,956,62,571,313,49,0x793920);
        foreach(int x in new[]{84,377})B(x,545,65,278,411,43,0x74371e);
        foreach(int x in new[]{118,406}){
            B(x,986,111,215,174,18,cedar);
            B(x,1142,129,215,18,8,honey);
            B(x+9,1138,137,14,14,5,brass);
        }
        B(80,1212,111,579,43,21,walnut);
        B(306,1204,132,129,61,22,brass);
        // Hammer maker's mark, painted on a hanging cedar sign.
        Anchor("front",1635,0,7163);
        foreach(int x in new[]{84,605}){
            B(x,2094,-42,51,53,372,iron);
            B(x+11,1883,244,29,211,33,iron);
        }
        B(0,1272,214,740,611,95,bark);
        B(28,1300,309,684,555,17,0x693020);
        B(57,1329,326,626,497,9,0x263639);
        B(346,1383,335,61,268,17,honey);
        B(194,1651,335,370,108,17,cream);
        B(158,1637,335,36,136,17,cream);
        for(int i=0;i<4;i++)B(564+i*18,1655+11*i,335,18,99-i*22,17,cream);
    }
}
