namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Home tile (14,3) is the datum. The plot starts four metres west
    // and sixteen south of it. The pen starts fourteen metres farther east.
    internal static KyotoKitchen Farm(){
        var q=Blank();q.Anchor("beds");
        for(int j=0;j<2;j++)for(int i=0;i<6;i++){
            int a=1000*i,b=1000*j;
            q.B(a,-84,b,1000,94,1000,0x50392a);
            q.B(a+36,10,b+36,928,31,928,Tone(0x72452c,q.random.Next(-9,11)),2);
            for(int k=0;k<4;k++){
                q.B(a+58,41,b+76+219*k,884,23,171,Tone(0x875032,q.random.Next(-8,6)),2);
                for(int t=0;t<8;t++)q.B(a+82+101*t,64,b+102+219*k+q.random.Next(87),q.random.Next(18,78),8,24,0x643b29);
            }
        }
        q.Anchor("pen",14000);
        for(int i=0;i<2;i++){
            for(int j=0;j<=5;j++){
                int x=j*1950+125,z=i*5750+125;
                q.FarmPost(x,z);
                if(j<5)foreach(int y in new[]{345,815})q.B(x+78,y,z-33,1794,136,66,cedar);
            }
            int a=i*9750+125;
            foreach(int z in new[]{2025,3975})q.FarmPost(a,z);
            foreach(int y in new[]{345,815}){
                q.B(a-37,y,203,74,136,1744,cedar);
                if(i==1)q.B(a-37,y,2103,74,136,1794,cedar);
                q.B(a-37,y,4053,74,136,1744,cedar);
            }
        }
        q.Anchor("trough",21000,0,550);
        foreach(int x in new[]{89,1870})q.B(x,0,104,161,179,496,bark);
        q.B(0,179,0,2120,87,710,0x64594a);
        foreach(int x in new[]{0,2030})q.B(x,266,0,90,314,710,0x82776b);
        foreach(int z in new[]{0,638})q.B(90,266,z,1940,314,72,0x938775);
        q.B(90,266,72,1940,226,566,0x3c6769);
        for(int j=0;j<15;j++)q.B(181+108*j,492,106+q.random.Next(419),93,3,21,0x719997);
        q.LayingBarn();
        return q;
    }
    void FarmPost(int a,int b){
        B(a-78,0,b-78,156,1084,156,bark);
        B(a-89,1084,b-89,178,51,178,iron,2);
        foreach(int y in new[]{411,881}){
            if(a is 125 or 9875)B(a==125?a-84:a+78,y,b-15,6,30,30,iron);
            else B(a-15,y,b+78,30,30,6,iron);
        }
    }

    internal static KyotoKitchen Crop(int index,int phase,int plant=-1){
        var q=Blank();
        int a=-59000+index%6*1000,b=11000+index/6*1000;
        q.Anchor("bed"+index,a,0,b);
        if(phase<0){
            foreach(int x in new[]{12,951})q.B(x,76,12,37,13,976,0xffdb69);
            foreach(int z in new[]{12,951})q.B(49,76,z,902,13,37,0xffdb69);
            return q;
        }
        foreach(int x in new[]{256,731})foreach(int z in new[]{187,636}){
            int top=64+phase*86;
            q.B(x-11,64,z-11,22,top-64,22,0x748339);
            for(int j=0;j<4;j++){
                q.Anchor("greens",a+x,top-69,b+z,j);
                q.B(-26,17,10,52,32,44*phase,Tone(leaf,14*j),2);
                q.B(-42,49,30*phase,84,49,23*phase,Tone(leaf,16*j+9),2);
            }
            q.Anchor("bed"+index,a,0,b);
            if(phase==3){
                uint[] fruits=[0xe58037,0x9cb554,0x659445,0xe8d6ac,0x457145,0xc5431f,0xbc8651,0xf2b43d,0xa92f25];
                q.B(x-72,top,z-74,144,114,148,fruits[plant<0?index<6?5:7:plant],2);
                q.B(x-19,top+114,z-19,38,21,38,leaf);
            }
        }
        return q;
    }
}
