namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void StreetStall(int x,int z,bool sweet){
        Anchor("yatai",x,0,z);
        uint dye=sweet?0x93372eu:0x315658u;
        foreach(int a in new[]{-1100,1000})foreach(int b in new[]{-830,670}){
            B(a,150,b,100,2100,100,bark);
            B(a-14,0,b-14,128,150,128,iron,2);
        }
        for(int j=0;j<18;j++){
            int a=-1188+j*132;
            B(a,2250,-960,131,90,1920,j%3==0?ivory:dye);
            B(a,1930+j%3*27,891,131,320-j%3*27,47,j%3==0?ivory:dye);
        }
        B(-981,0,213,1962,815,612,walnut);
        B(-998,815,160,1996,74,705,honey);
        for(int j=0;j<10;j++){
            B(-978+196*j,78,825,193,662,16,Tone(cedar,j%4*4));
            B(-969+198*j,889,386,162,44,331,ivory,2);
            for(int k=0;k<3;k++)B(-942+198*j,933,394+k*109,103,86,93,
                sweet?k==1?0xf0c298u:0xde8476u:k==2?0xc17832u:0x799047u,2);
        }
        foreach(int a in new[]{-985,719}){
            B(a+121,1822,531,20,428,20,ink);
            B(a,1476,409,259,346,259,0xe35435,2);
            B(a+50,1436,457,159,40,159,ink);
        }
    }
    internal static KyotoKitchen Clearing(bool moss){
        var q=Blank();
        if(moss){
            q.Anchor("garden lantern",0,0,0);
            void Course(int y,int w,int h,uint color)=>q.B(-w/2,y,-w/2,w,h,w,color,2);
            Course(0,910,178,0x595443);Course(178,664,384,0x706451);
            Course(562,949,134,0x827e68);Course(696,638,71,0x4a562b);
            Course(767,512,396,0x393c31);
            foreach(int d in Enumerable.Range(0,4)){
                q.Anchor("window",0,0,0,d);
                foreach(int a in new[]{-233,112})q.B(a,767,256,121,396,17,0x968770);
                q.B(-110,858,256,220,197,6,0xe1b768,2);
                q.B(-245,1112,273,490,51,16,0x635844);
            }
            q.Anchor("cap",0,0,0);
            for(int j=0;j<6;j++)Course(1163+49*j,1136-j*129,49,j<2?0x535647u:Tone(0x69813b,j*3));
            Course(1457,265,156,0x999581);
            for(int j=0;j<96;j++){
                int x=-2280+j%12*380+q.random.Next(58),z=-1670+j/12*310+q.random.Next(41);
                if(Math.Abs(x)<810 && Math.Abs(z)<820)continue;
                q.B(x,0,z,q.random.Next(113,313),q.random.Next(32,97),q.random.Next(86,251),Tone(0x52642c,q.random.Next(-18,22)),2);
            }
        }else{
            q.Anchor("cedar stack");
            foreach(int x in new[]{-1059,829})q.B(x,0,-688,230,123,1376,bark);
            for(int j=0;j<3;j++)for(int k=0;k<5-j;k++){
                int y=123+j*248,z=-688+272*k+136*j,len=q.random.Next(2900,3480);
                q.B(-len/2,y,z,len,248,270,Tone(0x614231,q.random.Next(-17,19)),2);
                foreach(int side in new[]{-1,1})for(int l=0;l<4;l++)
                    q.B(side*len/2+(side<0?-4*(l+1):4*l),y+17+24*l,z+27+24*l,4,214-l*48,216-l*48,
                        Tone(0xbe8856,l%2*18),2);
                if(j==2 || k==0 || k==4-j)for(int l=0;l<9;l++){
                    int stripe=j==2?q.random.Next(46,208):k==0?43:202;
                    q.B(-1341+l*296,y+248,z+stripe,q.random.Next(46,251),3,24,0x947045);
                }
            }
        }
        // Keep the growing beds beside the approaches.
        for(int j=0;j<16;j++){
            int a=(j%2==0?-1:1)*(moss?2550:1980)+j%4*15,b=(j/2)*410-1600;
            q.Anchor("ferns",a,0,b);
            foreach(int side in new[]{-1,1})for(int l=side<0?0:1;l<4;l++)
                q.B(side*36*l-29,48*l,l*24,58,55,97,Tone(0x496729,j%5*5+l*3),2);
        }
        for(int j=0;j<11;j++){
            q.Anchor("forest caps",-1320+246*j,0,1120+147*(j%4));
            int h=q.random.Next(88,214);
            q.B(-23,0,-22,46,h,44,0xd4bb89);
            q.B(-79,h,-79,158,47,158,moss?0xb67438u:0xa5422du,2);
            q.B(-51,h+47,-51,102,23,102,0xce9757,2);
        }
        return q;
    }

    internal static KyotoKitchen PaperLight(bool spark){
        var q=Blank();
        q.Anchor("light");
        if(spark)q.B(-68,0,-68,136,164,136,0xffda84,2);
        else{
            for(int j=0;j<7;j++){
                int w=298-15*Math.Abs(3-j);
                q.B(-w/2,61*j,-w/2,w,61,w,j%2==0?0xffbd68u:0xffe1a5u,2);
            }
            q.B(-105,-31,-105,210,31,210,0x923822,2);
            q.B(-99,427,-99,198,24,198,0xff9d48,2);
        }
        return q;
    }
}
