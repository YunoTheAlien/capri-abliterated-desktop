namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Shore(ValleyRoute r){
        for(int k=0;k<r.Width*r.Depth;k++){
            int x=k%r.Width*2000,z=k/r.Width*2000;
            Anchor("beach",x,0,z);
            if(r.Tile(k)=='w'){Pool(true);continue;}
            if(r.Tile(k)=='j')continue;
            B(0,-341,0,2000,341,2000,Tone(0xc8a472,random.Next(-6,7)));
            for(int j=0;j<18;j++){
                int a=random.Next(45,1648),b=58+106*j;
                B(a,0,b,random.Next(41,305),random.Next(3,32),62,Tone(0xc8a472,random.Next(-22,28)),2);
            }
        }
        Anchor("jetty",28000,0,18000);
        foreach(int x in new[]{193,1740,3552})B(x,-262,0,174,190,16000,walnut);
        for(int j=0;j<80;j++){
            B(0,-72,j*200,4000,72,198,Tone(0xa38156,random.Next(-14,12)));
            foreach(int x in new[]{246,1791,3610})B(x,0,j*200+39,28,8,29,iron);
        }
        foreach(int z in new[]{334,3756,7724,11829,15451})foreach(int x in new[]{-133,3957}){
            B(x,-983,z,176,1541,241,bark,2);
            B(x-19,558,z-16,214,76,273,steel,2);
            for(int j=0;j<4;j++)B(x-16,187+j*39,z-11,208,38,263,birch,2);
        }
        Rowboat(26883,21473,0x60372a);
        Rowboat(26832,26738,0x32667c);
        Anchor("ferry",33941,0,21760);
        for(int j=0;j<20;j++){
            int w=1542-Math.Max(0,j-13)*186-Math.Max(0,2-j)*114,z=414*j;
            B(-w,-760,z,2*w,684,414,0x224364,2);
            B(-w-21,-76,z,2*w+42,163,414,cream);
            B(-w-32,87,z,2*w+64,73,414,0xb64c2a);
            B(-w+29,160,z,2*w-58,34,412,0x82614a);
        }
        foreach(int x in new[]{-1280,1178})for(int j=0;j<5;j++)B(x,194,817+1180*j,102,1957,95,iron);
        B(-1410,2151,528,2820,101,5441,0xf3dfbc,2);
        B(-1377,2252,563,2754,41,5370,0x40737d,2);
        foreach(int z in new[]{1328,2419,3510,4601}){
            foreach(int x in new[]{-1032,938})B(x,194,z,94,445,356,bark);
            B(-1103,639,z-73,2206,78,521,walnut);
            B(-1102,717,z-69,2204,57,513,0x376071,2);
        }
        B(-884,194,5781,1768,1092,563,ivory);
        B(-851,1286,5816,1702,431,88,0x487478);
        foreach(int z in new[]{516,5150})foreach(int x in new[]{-1693,1518}){
            for(int j=0;j<4;j++)B(x,-214+j*103,z+Math.Abs(2-j)*19,175,103,319,0xdd8c21,2);
        }
        for(int z=-6;z<16;z++)for(int x=-6;x<21;x++){
            if(x>=0 && x<15 && z>=0 && z<10)continue;
            Anchor("open-water",4000*x,0,4000*z);
            B(0,-601,0,4000,141,4000,Tone(0x265c66,random.Next(-5,4)));
            for(int j=0;j<9;j++)B(random.Next(61,2501)/10*10,-460,31+j*425,random.Next(182,1111)/10*10,7,random.Next(18,92),0x396c78);
        }
        Headland();
    }
    void Headland(){
        // Carry the two-tile trail through a break in a pine-covered
        // headland. Its footing extends below the wave layer.
        for(int x=-5;x<=34;x++){
            int a=x*2000;
            int last=x is <1 or >28?random.Next(6,10):x is <4 or >25?4:3;
            if(x is 14 or 15)last=-1;
            for(int z=-6;z<=last;z++){
                int b=z*2000,h=random.Next(629,1651)+Math.Min(5,last-z)*563;
                if(x is 14 or 15)h=602+(-1-z)*421;
                Anchor("cape",a,0,b);
                B(1,-634,2,1997,h,1996,Tone(0x575448,random.Next(-9,9)));
                B(34,h-634,43,1932,118,1901,Tone(0x536539,random.Next(-11,8)),2);
                if(z==last && x is not (14 or 15)){
                    for(int i=0;i<3;i++){
                        int u=i*621+53;
                        B(u,-581,1500,614,random.Next(414,h),491,Tone(0x81715f,random.Next(-22,12)),2);
                    }
                }
                if(x is 14 or 15 || random.Next(5)>=3)continue;
                int first=Parts.Count;
                ForestTree(a+random.Next(693,1251),b+random.Next(675,1083),random.Next(3523,5891),random.Next(2,8));
                // Tree geometry starts on the stone cap.
                for(int i=first;i<Parts.Count;i++){
                    var p=Parts[i];Parts[i]=p with{Y=p.Y+h-516};
                }
            }
        }
        for(int x=2;x<58;x++){
            if(x is >=28 and <32)continue;
            int run=random.Next(225,1017);
            Anchor("tideline",x*1000,0,18000);
            B(1,-547,-3,998,504,run+3,0xb7966a);
            B(11,-534,run,978,307,364,0x987b57,2);
            for(int j=0;j<5;j++){
                int u=23+j*191;
                B(u,-453,run+379+random.Next(142),172,31,random.Next(84,248),0x83b7ad,2);
                B(u+5,-3,-random.Next(216,1703),95,random.Next(39,104),133,Tone(0x877157,random.Next(-21,43)),2);
            }
        }
    }

    internal static KyotoKitchen CaveSlime(int level,bool warn){
        var q=Blank();q.Anchor("slime");
        uint c=level switch{0=>0x48c78d,1=>0xe38b45,_=>0x9872dc};
        if(warn)c=0xf56846;
        q.B(-474,0,-428,948,36,856,0x24202d,2);
        for(int j=0;j<9;j++){
            int r=512-6*(j-2)*(j-2);
            q.B(-r,36+j*92,-r+28,2*r,92,2*r-56,Tone(c,9*j-41),2);
        }
        foreach(int a in new[]{-191,191}){
            q.B(a-78,359,391,156,229,117,ink,2);
            q.B(a-41,498,508,61,69,11,ivory);
            q.B(a-51,302,477,102,29,27,0xfa937f);
        }
        q.B(-81,301,481,162,61,35,bark,2);
        q.B(-301,720,244,152,77,102,Tone(c,51),2);
        for(int j=0;j<4;j++)q.B(-58+j*21,864+j*73,-59+j*9,116-j*17,73,112-j*18,honey,2);
        return q;
    }
}
