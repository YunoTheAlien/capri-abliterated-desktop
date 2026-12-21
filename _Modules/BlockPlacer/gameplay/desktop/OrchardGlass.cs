namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen TeaCarrier(){
        var q=Blank();
        q.Anchor("delivery");
        q.B(-235,927,221,470,47,291,walnut);
        foreach(int x in new[]{-230,215})q.B(x,974,228,15,33,274,honey);
        foreach(int x in new[]{-135,0,135}){
            q.B(x-49,974,322,98,124,98,teal,2);
            q.B(x-51,1098,320,102,18,102,ivory,2);
            q.B(x-23,1116,348,46,24,46,brass,2);
        }
        return q;
    }
    // A level cart entry, two working-height beds and a clear central aisle.
    internal static KyotoKitchen HerbHouse(){
        var q=Blank();
        q.Anchor("gravel");
        for(int i=0;i<12;i++)for(int j=0;j<12;j++){
            q.B(i*500,-78,j*500,500,78,500,Tone(0x766953,q.random.Next(-14,15)));
            if(i is 0 or 11 || j is 0 or 11)continue;
            for(int a=0;a<5;a++)q.B(i*500+q.random.Next(27,360),0,j*500+a*90+28,
                q.random.Next(17,92),3,22,Tone(0x907f60,a*4),2);
        }
        foreach(int d in Enumerable.Range(0,4)){
            q.Anchor(d switch{0=>"south",1=>"east",2=>"north",_=>"west"},3000,0,3000,d);
            foreach(int a in new[]{-3000,-1450,0,1450}){
                if(d==0 && a is -1450 or 0)continue;
                int w=a==-3000?1550:a==1450?1430:1450;
                q.B(a,0,2880,124,2500,120,bark);
                int left=a+124;
                q.B(left,0,2886,w-124,261,109,stone);
                q.B(left,261,2890,w-124,93,98,cedar);
                q.B(left,354,2936,w-124,2050,16,0x779190);
                for(int j=0;j<12;j++){
                    int u=left+27+j*105;
                    q.B(u,354,2952,26,2050,4,0x8ea39d);
                    q.B(u,354,2932,26,2050,4,0x9da89d);
                }
                q.B(left,2404,2891,w-124,96,96,walnut);
                q.B(left,1190,2957,w-124,63,37,cedar);
            }
        }
        q.Anchor("south");
        q.B(1550,0,5880,124,2500,120,walnut);
        q.B(1674,2404,5893,2776,96,96,walnut);
        q.Anchor("rafters");
        for(int j=0;j<12;j++){
            int y=2500+Math.Min(j,11-j)*140;
            q.B(-120,y,j*500,6240,54,500,Tone(0x758e89,j%3*4));
            if(j!=5 && j!=11)q.B(-113,Math.Min(y,y+(j<5?140:-140))+54,j*500+488,6226,86,12,0x6c8884);
            foreach(int a in new[]{0,1440,2940,4440,5880})q.B(a,y+54,j*500+1,111,61,487,cedar);
        }
        foreach(int x in new[]{218,4712}){
            q.Anchor("planting bed",x,0,508);
            foreach(int a in new[]{44,893})foreach(int z in new[]{53,1620,3180,4750})
                q.B(a,4,z,114,508,128,walnut);
            q.B(0,512,0,1070,64,4984,cedar);
            q.B(51,576,51,968,201,4882,0x493628);
            foreach(int a in new[]{0,1019})for(int j=0;j<3;j++)
                q.B(a,576+j*101,0,51,99,4984,Tone(cedar,j*7));
            foreach(int z in new[]{0,4933})q.B(51,576,z,968,301,51,walnut);
            for(int j=0;j<4;j++)q.B(51,777,55+1608*j,968,100,43,honey);
        }
        return q;
    }
    internal static KyotoKitchen Mint(int slot,int phase){
        var q=Blank();
        int x=slot<3?750:5244,z=1396+1608*(slot%3);
        q.Anchor("mint",x,777,z);
        for(int j=0;j<12;j++){
            int px=(j%3-1)*278+q.random.Next(-32,32),pz=(j/3)*319-484+q.random.Next(-38,38);
            int h=65+phase*101+q.random.Next(12,67);
            q.B(px,0,pz,21,h,23,leaf);
            for(int k=0;k<phase+1;k++){
                int a=k%2==0?-91:22;
                q.B(px+a,h-32-k*86,pz-26,90,45,84,Tone(0x547537,5*j-7*k),2);
            }
            if(phase==3)q.B(px-9,h,pz-8,37,55,41,0xc7baea,2);
        }
        return q;
    }
}
