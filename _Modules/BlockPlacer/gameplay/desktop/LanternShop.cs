namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Continuous street frontage. 100 mm either side of the post centre
    // belongs to the post. The reveal and transom share its edges.
    void ShopBay(string side,int x,int z,int turn,int span,bool open=false,bool glass=false){
        Anchor(side,x,0,z,turn);
        int w=span-200;
        B(100,2720,-86,w,260,172,dark);
        B(100,2360,-60,w,360,120,cream);
        for(int i=128;i<span-152;i+=98)B(i,2362,60,19,356,42,walnut);
        B(100,2250,-87,w,110,174,bark);
        if(open)return;
        int baseHeight=glass?820:2250;
        B(100,0,-63,w,baseHeight,126,0xae8860);
        foreach(int face in new[]{-1,1}){
            int z0=face<0?-79:63;
            int n=w/154;
            for(int i=0;i<n;i++){
                int a=100+w*i/n,b=100+w*(i+1)/n;
                B(a+1,26,z0,b-a-2,758,16,Tone(0x603825,random.Next(-12,14)));
                B(a+32,48+random.Next(231),face<0?-83:79,9,random.Next(181,416),4,walnut);
            }
            B(101,784,face<0?-87:63,w-2,36,24,walnut);
        }
        if(!glass)return;
        B(101,853,-25,w-2,1397,50,0x647877);
        for(int i=0;i<4;i++)B(102,864+i*362,-26,w-4,34,52,0x83928a);
        for(int i=110;i<span-132;i+=157)B(i,821,-66,22,1428,132,dark);
        B(112,820,-105,w-24,33,210,cedar);
        B(100,1960,-75,w,52,150,walnut);
    }
    void ShopPost(string side,int x,int z){
        Anchor(side,x,0,z);
        B(-100,0,-100,200,2980,200,bark);
        B(-112,4,-112,224,138,224,stone);
        for(int j=0;j<4;j++){
            int y=223+random.Next(342),h=random.Next(754,1640);
            if(side is "east" or "west" || x is 0 or 9000 or 10000 or 12000 or 14000)B(x==0?-104:100,y,-85+47*j,4,h,9,walnut);
            else B(-85+47*j,y,100,9,h,4,walnut);
        }
    }
    // The rear hygiene and receiving strip has a washable tile floor.
    void MarketHouse(){
        Anchor("shop-ground");
        B(-1000,-142,-1000,12000,112,13000,stone);
        for(int z=-1000;z<12000;z+=500)for(int x=-1000;x<11000;x+=500){
            bool sales=z>=3500 && z<10000 && x>=0 && x<10000;
            if(sales){
                for(int i=0;i<3;i++){
                    int a=z+500*i/3,d=500*(i+1)/3-500*i/3;
                    uint color=Tone(0x8e5636,random.Next(-14,14));
                    B(x+1,-30,a+1,498,30,d-2,color);
                    B(x+random.Next(21,156),-1,a+random.Next(27,117),random.Next(140,304),2,5,Tone(color,15));
                }
            }else B(x+2,-30,z+2,496,30,496,Tone(z<3500 && z>=0 && x>=0 && x<10000?0x918a79u:0x73634fu,random.Next(-9,10)));
        }
        int[] bays=[0,3300,6700,10000];
        foreach(int x in bays){
            ShopPost("north",x,0);
            ShopPost("south",x,10000);
        }
        for(int i=0;i<3;i++){
            int w=bays[i+1]-bays[i];
            ShopBay("north",bays[i],0,0,w,i==2,i==1);
            ShopBay("south",bays[i+1],10000,2,w,i==1,true);
        }
        foreach(bool east in new[]{false,true}){
            int x=east?10000:0;
            string side=east?"east":"west";
            int[] cuts=[0,3500,6600,10000];
            for(int i=0;i<3;i++){
                if(i>0)ShopPost(side,x,cuts[i]);
                ShopBay(side,x,cuts[east?i:i+1],east?3:1,cuts[i+1]-cuts[i],false,i==2);
            }
        }
        ShopPost("divider",6700,3500);
        ShopBay("divider",0,3500,0,6700);
        // Hide the lintel spanning the open transfer aisle with its rafters.
        ShopBay("rafters",6700,3500,0,3300,true);
        Roof(-100,2980,-100,10200,10200,559,1058);
        Anchor("south",0,0,10000);
        // Persimmon shop curtain with ivory radish crest, old bronze hangers.
        foreach(int a in new[]{3300,6700})B(a-46,2470,100,92,105,395,walnut);
        B(3125,2512,495,3750,50,50,brass,2);
        for(int i=0;i<5;i++){
            int a=3356+i*663;
            B(a,2079,514,636,433,29,Tone(rust,3*i));
            B(a+14,2093,543,608,12,7,cream);
            for(int j=0;j<5;j++)B(a+297-j*16,2131+j*37,543,40+32*j,37,8,ivory);
            B(a+303,2316,543,28,104,9,cream);
            foreach(int dx in new[]{-79,79})B(a+dx+286,2332,543,63,66,10,cream,2);
        }
        foreach(int u in new[]{0,10000}){
            B(u-39,2215,100,78,87,521,dark);
            B(u-17,1976,545,34,239,31,iron);
            B(u-82,1932,476,164,44,169,ink);
            B(u-151,1548,409,302,384,302,0xe9ad58,2);
            foreach(int y in new[]{1571,1670,1769,1868})B(u-155,y,403,310,17,314,copper,2);
            B(u-79,1501,474,158,47,172,ink);
        }
    }
    internal static KyotoKitchen Market(){
        var m=Blank();
        m.MarketHouse();
        m.SalesFloor();m.Receiving();
        var feet=m.Parts.Where(p=>p.Group!="shop-ground" && p.Y==0).ToArray();
        m.Parts.RemoveAll(p=>p.Group=="shop-ground" && p.Y==-1 && feet.Any(q=>
            p.X<q.X+q.W && p.X+p.W>q.X && p.Z<q.Z+q.D && p.Z+p.D>q.Z));
        return m;
    }
}
