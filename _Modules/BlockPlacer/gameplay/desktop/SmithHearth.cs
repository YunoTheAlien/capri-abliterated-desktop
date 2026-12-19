namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Hearth(){
        Anchor("hearth",1160,0,1030);
        // Ash pit, firebrick bed and two cheeks. Darker refractory courses at the fire.
        B(0,0,0,1930,105,990,ash);
        B(0,105,0,1930,596,946,0x372929);
        B(0,701,0,1930,907,171,0x483533);
        for(int j=0;j<12;j++){
            for(int i=0;i<8;i++){
                int x=4+240*i;
                if(j<5 && i is 3 or 4)continue;
                B(x,108+125*j,j<5?946:171,235,120,39,Tone(j<5?0x884531u:0x633831u,random.Next(-14,15)));
            }
        }
        foreach(int x in new[]{0,1660}){
            B(x,701,210,270,405,761,0x3b2f2a);
            for(int j=0;j<3;j++)for(int i=0;i<3;i++)
                B(x+2,706+133*j,212+i*256,265,128,251,Tone(0x865341,random.Next(-9,16)));
            B(x-7,1106,205,284,65,786,ash);
            B(x+73,1171,768,80,437,73,iron);
        }
        B(721,133,946,478,501,48,ink);
        B(748,202,994,424,378,21,iron);
        for(int i=0;i<5;i++)B(799+66*i,246,1015,37,187,4,ink);
        B(854,475,1015,206,38,55,steel,2);
        B(270,701,210,1390,65,779,soot);
        B(264,653,986,1402,116,42,iron);
        B(283,746,1028,1364,16,6,steel);
        for(int x=310;x<1650;x+=147)B(x,682,1028,29,29,8,brass,2);
        // Coal bed with a white-hot centre, clinker, luminous cracks and tongues of flame.
        for(int i=0;i<18;i++)for(int j=0;j<8;j++){
            int x=322+70*i,z=253+76*j;
            double r=Math.Pow((i-8.5)/6,2)+Math.Pow((j-3.5)/3,2);
            uint colour=r<.21?0xffef92u:r<.51?0xffaa22u:r<.91?0xf6410eu:r<1.28?0x942411u:soot;
            int h=random.Next(47,113)+(int)(110*Math.Max(0,1.3-r));
            B(x,766,z,69,h,74,Tone(colour,random.Next(-14,16)),2);
            if(r<.75){
                int flame=random.Next(44,283);
                B(x+13,766+h,z+9,42,flame,47,r<.4?0xffbb27u:0xe85219u,2);
                B(x+19,766+h+flame,z+18,23,random.Next(31,99),29,0xff7014,2);
            }
        }
        B(-66,1608,-2,2060,137,1053,soot);
        B(-78,1620,1051,2084,59,25,0x684137);
        for(int i=0;i<14;i++)B(-25+149*i,1633,1076,30,30,9,0xc38952,2);
        for(int i=0;i<12;i++){
            int a=65*i;
            B(-42+a,1745+59*i,7+18*i,2012-a*2,59,1012-36*i,Tone(slate,-i));
            foreach(int x in new[]{145+a,1744-a})
                B(x,1745+59*i,1019-18*i,48,59,16,0x726a60);
        }
        B(659,2453,202,610,407,617,iron);
        Anchor("stack",1819,2860,1232);
        B(0,0,0,610,1530,617,soot);
        foreach(int y in new[]{845,1320})B(-21,y,-21,652,66,659,steel);
        foreach(int x in new[]{17,536})foreach(int z in new[]{18,534})B(x,1530,z,53,182,54,iron);
        B(-70,1712,-70,750,86,757,slate,2);
    }

    void ForgeTools(){
        Anchor("anvil:91418",2500,0,3500);
        // Bound end-grain stump, heel and hardy hole to the left, horn to the right.
        B(-222,0,-218,444,550,436,0x70402b,2);
        foreach(int z in new[]{-220,218})for(int i=0;i<13;i++)
            B(-185+30*i,21,z,random.Next(5,15),random.Next(270,518),2,Tone(bark,random.Next(-8,18)));
        // The upper hoop shields the lower one from the automatic 501 mm step.
        foreach(int y in new[]{58,474}){
            B(-229,y,-225,458,52,450,iron,2);
            B(-29,y+3,225,58,46,14,ash);
            B(-9,y+16,239,19,19,7,steel,2);
        }
        B(-202,550,-142,364,42,284,slate,2);
        B(-155,592,-106,270,38,212,iron,2);
        B(-113,630,-82,181,97,164,slate,2);
        B(-152,727,-86,260,35,172,iron,2);
        B(-263,762,-88,399,51,176,0x555762);
        B(-263,813,-88,399,17,176,0xa2a5ac);
        B(-226,830,-24,48,2,48,ink);
        for(int j=0;j<9;j++){
            int r=64-7*j;
            B(136+23*j,783-r/2,-r,j==8?27:23,r,2*r,Tone(0x787983,j*3),2);
        }
        B(-102,654,82,159,43,6,0x857468);
        // Water tank with metal straps, a rolled lip and reflected light.
        Anchor("quench:91417",1230,0,3110);
        B(0,0,0,575,584,780,0x363d3e,2);
        for(int j=0;j<12;j++)B(575,33,25+60*j,6,529,52,Tone(patina,random.Next(-33,7)));
        foreach(int y in new[]{84,490})B(-9,y,-9,593,36,798,steel,2);
        foreach(int x in new[]{0,547})B(x,584,0,28,56,780,iron);
        foreach(int z in new[]{0,752})B(28,584,z,519,56,28,iron);
        B(28,584,28,519,23,724,0x324e52);
        for(int i=0;i<12;i++)B(random.Next(52,361),607,66+54*i,random.Next(50,174),2,9,Tone(patina,random.Next(-10,57)));

        // Tools hang by the head beside the fire, with both reins visible.
        Anchor("hanging",3200,0,1020);
        B(0,1410,-53,750,91,96,bark);
        for(int i=0;i<5;i++){
            int x=54+143*i;
            B(x,1441,43,23,22,133,brass);
            foreach(int u in new[]{-28,23}){
                B(x+u,887+i*36,94,25,526-i*36,27,Tone(iron,i*6));
                B(x+u,1413,91,29,108,31,steel);
            }
            B(x-30,1378,121,80,44,15,ash);
            B(x-3,1385,136,27,27,9,copper,2);
        }
    }
}
