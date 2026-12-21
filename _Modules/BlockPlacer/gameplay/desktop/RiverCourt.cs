namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen Bridges(){
        var q=Blank();
        foreach(int mid in TownLandscape.Crossings)q.RiverSpan(mid);
        return q;
    }
    void RiverSpan(int mid){
        Anchor("span"+mid,0,0,mid*1000);
        uint cap=mid switch{-4=>0x4c3930,14=>0x913924,_=>0x42625b};
        foreach(int x in new[]{256,6070,11930,17744}){
            foreach(int z in new[]{-1650,-650,650,1650})
                B(x-122,-1070,z-130,244,730,260,0x473b31,2);
            B(x-158,-340,-1941,316,130,3882,bark);
        }
        foreach(int z in new[]{-1800,-929,0,929,1800})B(0,-210,z-76,18000,152,152,walnut);
        for(int j=0;j<90;j++){
            int x=j*200;
            uint colour=Tone(0x997452,random.Next(-14,15));
            B(x+1,-58,-2000,198,58,4000,colour);
            for(int k=0;k<5;k++)B(x+random.Next(18,164),0,k*693-1730,8,2,random.Next(165,654),Tone(colour,-13));
            foreach(int z in new[]{-1770,1750})B(x+89,0,z,21,4,19,iron);
        }
        foreach(int z in new[]{-1890,1890}){
            for(int j=0;j<11;j++){
                int x=150+1770*j;
                B(x-84,-77,z-81,168,1159,162,bark);
                B(x-95,1082,z-94,190,103,188,cap,2);
                B(x-79,1185,z-75,158,22,150,brass);
                if(j==10)continue;
                for(int k=0;k<4;k++)B(x+320+376*k,239,z-24,49,658,48,walnut);
                B(x+84,173,z-44,1602,66,88,cap);
                B(x+84,897,z-52,1602,94,104,cap);
                B(x+85,991,z-54,1600,11,108,Tone(cap,21));
            }
        }
    }

    internal static KyotoKitchen Festival(){
        var q=Blank();
        q.Anchor("court");
        for(int i=0;i<14;i++)for(int j=0;j<14;j++){
            uint c=Tone(i is 0 or 13 || j is 0 or 13?0x88765bu:0xb29267u,q.random.Next(-7,7));
            q.B(i*1000,-86,j*1000,1000,86,1000,c);
            for(int k=0;k<8;k++)q.B(i*1000+q.random.Next(32,791),-1,j*1000+47+111*k,
                q.random.Next(29,172),3,18,Tone(c,-16));
        }
        q.DrumStage();
        q.StreetStall(3030,4610,false);
        q.StreetStall(10970,4610,true);
        foreach(int a in new[]{900,13100})foreach(int b in new[]{2820,11320}){
            q.Anchor("bench",a,0,b,a==900?1:3);
            foreach(int x in new[]{-972,862}){
                q.B(x,69,-216,110,333,432,bark);
                q.B(x-45,0,-248,200,69,498,iron,2);
            }
            for(int i=0;i<4;i++)q.B(-1190,402,i*126-249,2380,48,120,Tone(cedar,i*4));
            q.StreetPlant(a,b-1510);
        }
        return q;
    }
    void DrumStage(){
        Anchor("yagura",7000,0,5450);
        B(-1780,0,-1780,3560,611,3560,bark);
        for(int j=0;j<20;j++){
            B(-1819+j*182,611,-1816,180,69,3632,Tone(cedar,random.Next(-10,11)));
            for(int d=0;d<4;d++){
                Anchor("curtain",7000,0,5450,d);
                B(-1780+j*178,43,1780,178,561,18,j%2==0?ivory:0xb53228);
            }
            Anchor("yagura",7000,0,5450);
        }
        for(int j=0;j<3;j++){
            B(-741,0,1816+j*307,1482,510-j*170,307,walnut);
            B(-742,472-j*170,2123+j*307,1484,37,12,cedar);
        }
        for(int d=0;d<4;d++){
            Anchor("frame",7000,0,5450,d);
            B(-1694,680,1546,148,3091,148,bark);
            if(d!=0)B(-1546,1532,1588,3092,94,64,0xa34327);
            B(-1546,3512,1566,3092,138,108,walnut);
            if(d==0){
                foreach(int x in new[]{-1546,792}){
                    B(x,1532,1588,754,94,64,0xa34327);
                    B(x==-1546?-864:792,680,1581,72,852,78,bark);
                }
            }
            for(int i=0;i<7;i++){
                int x=i*431-1293;
                B(x-14,3274,1602,28,238,37,iron);
                B(x-109,3224,1510,218,50,220,ink);
                B(x-159,2828,1463,318,396,314,i%2==0?0xd94827u:0xf7c777u,2);
                B(x-121,2776,1502,242,52,236,ink);
                for(int k=0;k<5;k++)B(x-134,2879+k*69,1777,268,7,5,i%2==0?0x9a361du:0xb77f40u);
            }
        }
        Anchor("taiko",7000,0,5450);
        foreach(int x in new[]{-346,257})B(x,680,-335,89,326,670,bark);
        for(int j=0;j<11;j++){
            int r=409-Math.Abs(5-j)*13;
            uint c=j is 0 or 10?ivory:j is 1 or 9?ink:0xa54e25;
            B(-r,1006+j*74,-r,2*r,74,2*r,c,2);
        }
        for(int j=0;j<2;j++)B(-165+j*232,1820,-278,33,38,543,birch,2);
    }
}
