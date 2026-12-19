namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // The home map (area 0) starts at tile 1,1. Keep the south approach
    // facing 2220 and stop the furthest eave before the pen on row 19.
    internal const int LotX=14,LotZ=3;
    internal void Machiya(){
        // Main ridge, adjoining stair wing, lower living room and lean-tos.
        Roof(6000,6000,1000,11000,7000,540,0);
        Roof(12000,6000,8000,6000,7000,0,611);
        Roof(0,3000,0,5936,10000,542,713,false,true);
        Roof(7000,3000,-1000,5000,1936,493,0,true);
        Roof(5936,3000,8175,6000,1825,0,728,true,true);
        Anchor("flashing",5936,3000,8000);
        B(7,2,35,5986,1050,143,0x353b40);
        Roof(17064,3000,1000,936,6936,521,0,true);
        Front(0,0,10000,4);
        Front(7000,0,10000,5);
        Front(6000,3000,8000,6);
        Front(12000,3000,15000,6);
        Front(12000,0,15000,6);
        Anchor("street-entry",4000,0,10000);
        B(-69,2320,53,3138,196,163,dark);
        B(-74,2516,45,3148,39,194,cedar);
        for(int j=0;j<5;j++){
            int x=91+j*568;
            B(x,2120,117,543,200,27,indigo);
            B(x+12,2137,144,519,9,5,0xaf9570);
            for(int a=0;a<5;a++)B(x+211+a*24,2201+Math.Abs(a-2)*16,144,21,21,6,cream);
        }
        foreach(int x in new[]{-204,3204}){
            B(x-47,2348,34,94,71,427,walnut);
            B(x-19,2165,339,38,183,38,iron);
            B(x-121,1680,237,242,430,242,0xde763e,2);
            foreach(int y in new[]{1625,2110})B(x-102,y,256,204,55,204,ink);
            for(int i=0;i<7;i++)B(x-123,1708+i*60,235,246,8,246,rust);
        }
    }
    void Front(int x,int y,int z,int bays){
        Anchor("street-lattice",x,y,z);
        for(int j=0;j<bays;j++){
            int a=1000*j;
            B(a+62,80,28,876,2260,40,0xc9ae86);
            B(a+64,20,68,872,810,54,dark);
            B(a+60,830,64,880,72,111,walnut);
            B(a+57,2290,68,886,86,103,dark);
            if(j==0 || j==bays-1){
                for(int k=0;k<7;k++)B(a+79+121*k,68,122,111,742,19,Tone(walnut,k*3-17));
                continue;
            }
            B(a+74,902,68,852,1388,22,y==0?0x43332cu:0xe4bc83u);
            for(int k=0;k<10;k++)B(a+83+k*88,902,90,39,1388,42,Tone(dark,k%3*4));
            foreach(int h in new[]{951,1347,2131})B(a+76,h,132,848,42,25,walnut);
        }
        for(int j=0;j<=bays;j++)B(1000*j-52,12,63,104,2895,85,0x3c2723);
        B(-67,2750,148,bays*1000+134,115,102,dark);
    }
    // A roof course has a stepped solid core, a tile bed and raised rolls.
    // The end faces follow the same slope as the tiles.
    void Roof(int x,int y,int z,int width,int depth,int north,int south,bool shed=false,bool flushEast=false){
        Anchor("kawara",x,y,z);
        int left=shed?0:-516,right=flushEast?width:width+507;
        int length=depth+north+south,n=(length+229)/230;
        for(int i=0;i<n;i++){
            int a=i*length/n-north,b=(i+1)*length/n-north;
            int k=shed?(north>0?i:n-1-i):Math.Min(i,n-1-i);
            int h=112+k*81;
            int start=Math.Max(0,a),end=Math.Min(depth,b);
            if(end>start)B(0,0,start,width,h,end-start,walnut);
            B(left,h,a,right-left,86,b-a,0x333639);
            B(left+6,h+86,a+1,right-left-12,14,b-a-2,Tone(0x485057,random.Next(-6,5)));
            for(int j=left+41;j<right-63;j+=246){
                B(j,h+100,a,53,39,b-a,Tone(0x44494c,random.Next(-11,10)),2);
                B(j+9,h+139,a+4,33,8,b-a-8,0x646967);
            }
            if(i==0 || i==n-1){
                B(left+7,h-62,i==0?a+21:b-97,right-left-14,66,76,dark);
                B(left+8,h-37,i==0?a+4:b-21,right-left-16,22,17,cedar);
            }
        }
        if(shed)return;
        int ridge=112+(n-1)/2*81+147;
        int center=length/2-north;
        for(int j=0;j<3;j++)B(left+13-j*13,ridge+j*62,center-125+j*16,right-left-26+j*26,62,250-j*32,0x383e42);
        foreach(int a in new[]{left,right-152})B(a,ridge+186,center-127,152,126,254,0x545758,2);
    }
}
