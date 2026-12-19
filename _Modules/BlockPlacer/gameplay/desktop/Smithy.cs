namespace BlockPlacer.Workshop;

// Lee's shop occupies Town area 9. The review origin is tile (16,11).
// Dimensions are mm. Only the painting and cell splitting primitives are shared.
internal sealed partial class KyotoKitchen
{
    static (string,float,float,float,float)[] SmithViews=>[
        ("Threshold",4.5f,7.52f,0,-.18f),("Hearth",3.36f,4.27f,-.46f,-.29f),
        ("Finishing bench",4.54f,2.88f,.03f,-.27f),("Stock",5.66f,3.21f,1.34f,-.29f),
        ("Orders",3.34f,6.45f,-.38f,-.54f),("Front",4.51f,12.9f,0,.061f)];
    internal static IEnumerable<Site> SmithSites(){
        for(int z=1;z<=6;z++)for(int x=1;x<=7;x++){
            var (kind,w,d)=(x,z) switch{
                (2,3)=>("anvil",1,1),(1,3)=>("quench",1,1),(1,5)=>("orders",3,1),
                (7,5)=>("seat",1,2),(7,2)=>("iron-stock",1,2),(4,1)=>("bench",2,1),
                (6,1)=>("drawers",2,1),_=>("",1,1)};
            string edge=(x,z)==(4,6)?"open-sliding-doorway":"";
            yield return new(90000+(z+11)*100+x+16,"stone",kind,0,w,d,["","",edge,""]);
        }
    }
    internal static KyotoKitchen Smithy(){
        var shop=Blank();
        shop.SmithShell();
        shop.SmithFront();
        shop.SmithRoof();
        shop.Hearth();
        shop.ForgeTools();
        shop.ShopFittings();
        // Keep scoring on exposed surfaces, clear of plinths and uprights.
        var feet=shop.Parts.Where(p=>p.Y==0 && p.H>1).ToArray();
        var posts=shop.Parts.Where(p=>p.H==2491).ToArray();
        static bool Across(Part a,Part b)=>a.X<b.X+b.W && a.X+a.W>b.X && a.Z<b.Z+b.D && a.Z+a.D>b.Z;
        shop.Parts.RemoveAll(p=>p.Y==-1 && feet.Any(b=>Across(p,b)) ||
            p.Group is "back" or "west" or "east" && p.H<22 && posts.Any(b=>Across(p,b)));
        return shop;
    }
    internal KyotoKitchen SmithCut(int mode){
        if(mode==1)return this;
        var cut=Blank();
        foreach(var p in Parts){
            if(p.Group=="roof" || mode==0 && p.Y>0 && p.Group is "front" or "east" or "stack")continue;
            cut.Parts.Add(p);
        }
        return cut;
    }
    const uint clay=0xb49c78,bark=0x503327,lacquer=0x7d3524,ash=0x605957,slate=0x37414a;
    void SmithShell(){
        Anchor("paving");
        // Worn stone setts. The grout supports the full walking surface.
        B(0,-50,0,9000,46,8000,0x393331);
        for(int z=0;z<8000;z+=400)
        for(int x=0;x<9000;){
            int w=Math.Min(9000-x,x==0 && z%800!=0?300:600);
            uint c=Tone(z>=7000?0x77716au:x<3300 && z<4300?0x655d56u:0x867668u,random.Next(-12,12));
            B(x+2,-4,z+2,w-4,4,396,c);
            for(int j=0;j<4;j++)
                B(x+random.Next(6,w-120),-1,z+6+90*j+random.Next(70),random.Next(21,114),2,random.Next(4,14),Tone(c,random.Next(-13,13)));
            x+=w;
        }
        // Plaster on dark sills, charred vertical boards and exposed tie beams.
        foreach(var (name,x,z,yaw,length) in new[]{("back",850,850,0,7300),("west",850,7000,1,6000),("east",8150,1000,3,6000)}){
            Anchor(name,x,0,z,yaw);
            B(0,0,0,length,178,150,ash);
            B(0,178,15,length,2482,118,clay);
            B(0,2660,0,length,200,150,bark);
            for(int a=0;a<length;a+=125){
                int w=Math.Min(length-a,125);
                B(a,182,133,w,697,17,Tone(walnut,random.Next(-14,7)));
                B(a,181,0,w,1177,15,Tone(bark,random.Next(-9,12)));
                for(int j=0;j<3;j++){
                    int y=960+540*j+random.Next(508);
                    B(a+random.Next(2,13),y,133,random.Next(12,w-13),random.Next(4,21),2,Tone(clay,random.Next(-19,8)));
                }
            }
            B(145,879,133,length-290,56,24,oakTrim);
            B(145,2260,132,length-290,92,21,walnut);
            for(int a=0;a<=length-148;a+= (length-148)/4){
                if(name=="back" && (a==0 || a==length-148)){
                    B(a+2,179,-8,144,2480,157,bark);continue;
                }
                B(a+2,174,-8,144,2491,176,bark);
                B(a+17,280,168,8,2290,3,walnut);
                B(a+6,191,168,136,86,7,iron);
                B(a+59,217,175,26,27,6,steel,2);
            }
        }
        // High lights above the bench and stock.
        foreach(var (x,z,yaw) in new[]{(4690,1003,0),(7980,2740,3),(7980,4750,3)}){
            Anchor(yaw==0?"back":"east",x,1490,z,yaw);
            B(-715,0,-34,1430,702,53,bark);
            for(int a=-685;a<680;a+=171){
                B(a,34,19,155,622,11,0xa3b3a6);
                B(a+3,39,30,149,159,4,0x748e89);
            }
            B(-690,337,30,1380,22,14,walnut);
            B(-743,-37,-14,1486,59,112,cedar);
        }
    }
    const uint oakTrim=0x613927;
    void SmithFront(){
        Anchor("front");
        B(850,2310,7000,7300,550,150,clay);
        B(842,2604,7150,7316,124,40,bark);
        B(821,2180,6985,7358,162,207,bark);
        foreach(int x in new[]{850,3840,5000,7990}){
            B(x,0,7000,160,206,192,ash);
            B(x,206,7000,160,1974,186,oakTrim);
            B(x+15,240,7186,10,1904,4,cedar);
            B(x-8,2075,7001,176,99,199,dark);
        }
        foreach(int x in new[]{1010,5160}){
            B(x,0,7000,2830,161,144,ash);
            B(x,161,7016,2830,618,104,bark);
            B(x,779,7000,2830,94,185,walnut);
            B(x,873,7038,2830,1307,30,0xc49b64);
            for(int j=0;j<28;j++){
                int a=x+23+j*100;
                B(a,164,7120,93,609,26,Tone(cedar,random.Next(-29,0)));
                B(a+18,873,7068,31,1307,72,Tone(bark,random.Next(-12,12)));
                B(a+18,873,7003,31,1307,35,walnut);
            }
            foreach(int y in new[]{905,1450,2044}){
                B(x,y,7140,2830,63,23,oakTrim);
                B(x,y,6990,2830,63,13,bark);
            }
        }
        // Indigo noren with a dyed split-diamond crest above the clear doorway.
        B(3500,2500,7190,2000,43,45,walnut);
        foreach(int x in new[]{3620,5310})B(x,2460,7150,68,62,95,iron);
        for(int j=0;j<4;j++){
            int x=3600+455*j;
            B(x,1990+j%2*17,7235,438,553-j%2*17,14,Tone(indigo,j*3));
            B(x+12,2012+j%2*17,7249,415,9,3,0x7f9694);
            for(int i=0;i<7;i++){
                int w=32+Math.Min(i,6-i)*48;
                B(x+219-w/2,2170+i*28,7249,w,28,4,cream);
            }
            B(x+194,2241,7253,50,52,4,indigo);
        }
        foreach(int x in new[]{3430,5570}){
            B(x-31,2161,7192,62,53,412,ink);
            B(x-18,2020,7492,36,141,41,iron);
            B(x-100,1540,7412,200,480,200,ink,2);
            for(int i=0;i<13;i++){
                int r=136-Math.Max(0,Math.Abs(i-6)-3)*11;
                B(x-r,1570+32*i,7512-r,r*2,30,r*2,Tone(0xdb502c,random.Next(-14,19)),2);
            }
            B(x-21,1640,7648,42,269,8,ink);
            B(x-77,1850,7656,154,45,8,ink);
        }
    }
    void SmithRoof(){
        Anchor("roof");
        // Two tiled pitches carried by the side gables, with a capped ridge.
        for(int i=0;i<20;i++){
            int y=2860+68*i;
            foreach(int x in new[]{852,8002})B(x,y+3,999+Math.Max(0,i-5)*200,146,68,6002-Math.Max(0,i-5)*400,bark);
            foreach(int z in new[]{i*200,7800-i*200}){
                B(382,y,z,8236,80,200,0x24282c);
                for(int j=0;j<41;j++){
                    int x=400+j*200;
                    B(x,y+80,z,200,46,200,Tone(slate,random.Next(-9,10)));
                    B(x+5,y+126,z,53,28,200,0x57606a,2);
                }
            }
        }
        B(340,4233,3880,8320,153,240,slate);
        B(301,4386,3848,8398,76,304,0x545e68,2);
        foreach(int z in new[]{80,7750})B(440,2710,z,8120,150,166,bark);
        for(int x=530;x<8450;x+=450)B(x,2730,160,84,132,7660,walnut);
        foreach(int z in new[]{894,7010})B(847,2860,z,7306,345,120,bark);
        foreach(int x in new[]{932,3400,5600,7984}){
            B(x,2696,923,139,167,6180,bark);
            B(x+13,2860,3940,113,1292,120,walnut);
        }
    }
}
