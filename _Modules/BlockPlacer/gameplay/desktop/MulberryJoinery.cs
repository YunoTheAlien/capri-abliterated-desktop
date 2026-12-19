namespace BlockPlacer.Workshop;

// Area 19. Origins in the existing east-road shop plan are (16,11).
internal sealed partial class KyotoKitchen
{
    const uint mulberry=0x744038, elm=0xbb8152, pinewood=0xd8ab71, sumi=0x27262a, moss=0x536c52;
    static (string,float,float,float,float)[] JoineryViews=>[
        ("Entrance",4.50f,7.52f,0,-.21f),("Planing",2.76f,2.75f,-.12f,-.35f),
        ("Lattice fitting",3.24f,5.74f,-.19f,-.73f),("Clock repair",5.38f,3.10f,.44f,-.41f),
        ("Pendulum",7.26f,3.31f,.12f,-.12f),("Stock",2.34f,2.74f,-1.74f,-.16f),
        ("Street",4.45f,13.55f,0,.08f)];
    internal static bool JoineryAisle(int x,int z)=>x==4 && z>=2 || z==2 && x is 2 or 3 or 5 or 7 ||
        z==5 && x>=2 && x<=6;
    internal static IEnumerable<Site> JoinerySites(){
        for(int z=1;z<=6;z++)for(int x=1;x<=7;x++){
            var (kind,w,d)=(x,z) switch{
                (1,1)=>("planing",3,1),(4,1)=>("fittings",1,1),(5,1)=>("repair",2,1),
                (7,1)=>("regulator",1,1),(6,2)=>("swivel",1,1),(1,2)=>("boards",1,3),
                (2,3)=>("lattice",2,2),(7,4)=>("maple",1,1),(1,5)=>("offcuts",1,1),
                (5,6)=>("display",2,1),_=>("",1,1)};
            yield return new(190000+(z+11)*100+x+16,"cedar",kind,0,w,d,["","","",""]);
        }
    }
    internal static KyotoKitchen WoodShop(){
        var q=Blank();
        q.JoineryShell();
        q.ShopFront();
        q.RoofTiles();
        q.Carpentry();
        q.FineJoinery();
        q.ClockRepair();
        q.SampleChest();
        // Stop wear marks at the feet and edges of floor coverings.
        var pads=q.Parts.Where(p=>p.Y==0).ToArray();
        q.Parts.RemoveAll(p=>p.Group=="floorboards" && p.H==3 && pads.Any(b=>
            p.X<b.X+b.W && p.X+p.W>b.X && p.Z<b.Z+b.D && p.Z+p.D>b.Z));
        return q;
    }
    internal KyotoKitchen JoineryCut(int mode){
        if(mode==1)return this;
        var scene=Blank();
        foreach(var p in Parts){
            if(p.Group=="tiles" || mode==0 && (p.Group=="drain" || p.Y>0 && p.Group is "street" or "right-side"))continue;
            scene.Parts.Add(p);
        }
        return scene;
    }
    void JoineryShell(){
        Anchor("floorboards");
        B(0,-100,0,9000,70,8000,0x48352d);
        for(int j=0;j<40;j++)for(int i=0;i<9;i++){
            int x=i*1000,z=j*200;
            bool room=i>=1 && i<8 && j>=5 && j<35;
            uint c=room?Tone(0x99633e,random.Next(-11,12)):Tone(0x726b60,random.Next(-9,9));
            B(x+1,-30,z+1,998,30,198,c);
            if(!room)continue;
            for(int n=0;n<4;n++){
                int start=random.Next(15,515);
                B(x+start,-2,z+16+44*n,random.Next(77,452),3,random.Next(2,7),Tone(c,random.Next(-21,15)));
            }
        }
        // Timber on stone footings. Wall sections stop at the adjacent post.
        foreach(var (name,x,z,yaw,len) in new[]{("rear",850,850,0,7300),("left-side",850,7000,1,6000),("right-side",8150,1000,3,6000)}){
            Anchor(name,x,0,z,yaw);
            B(0,0,0,len,154,150,stone);
            B(0,2700,0,len,188,150,dark);
            int pitch=(len-148)/4;
            for(int n=0;n<5;n++){
                int u=n*pitch;
                B(u+1,154,-9,146,2546,159,bark);
                if(name!="rear" || n is >0 and <4){
                    B(u+12,212,150,118,85,5,iron);
                    B(u+53,236,155,34,32,6,brass,2);
                }
                if(n==4)continue;
                int span=pitch-148;
                B(u+147,154,9,span+2,2546,123,0xc2a681);
                for(int k=0;k<12;k++){
                    int a=u+148+span*k/12,w=(k+1)*span/12-k*span/12;
                    B(a,159,132,w-1,734,18,Tone(walnut,random.Next(-17,13)));
                    B(a+8,200,150,6,random.Next(337,657),2,dark);
                    B(a,158,0,w-1,1002,9,Tone(bark,random.Next(-9,15)));
                    for(int m=0;m<4;m++)
                        B(a+11,981+m*391+random.Next(223),132,random.Next(21,w-17),random.Next(4,18),2,Tone(0xc2a681,random.Next(-18,9)));
                }
                B(u+148,893,132,span,61,23,walnut);
                B(u+148,2412,132,span,96,18,bark);
            }
        }
        // Paper-light windows run above the work surfaces.
        Clerestory("rear",6085,1000,0,1730,1406,887);
        Clerestory("left-side",1000,3515,1,2210,1830,545);
        Clerestory("right-side",8000,3660,3,2298,1368,962);
        Anchor("rear");
        B(1140,1112,990,2740,1244,53,0x513324);
        for(int j=0;j<20;j++)B(1146+j*136,1119,1043,133,1230,21,Tone(cedar,random.Next(-22,23)));
        foreach(int y in new[]{1240,1730}){
            B(1186,y,1064,1470,46,158,walnut);
            for(int i=0;i<12;i++){
                int a=1215+i*119,w=66+(i%5)*10,h=212+12*i;
                B(a,y+46,1086,w,h,83,Tone(elm,random.Next(-38,21)),2);
                B(a+4,y+81,1169,w-8,64,22,iron);
                B(a+8,y+145,1169,w-16,9,18,steel);
            }
        }
        for(int j=0;j<7;j++){
            int a=2790+j*147;
                B(a,1643,1064,84,35,132,walnut);
            if(j<3){
                B(a+20,1510,1137,41,354,43,honey,2);
                B(a-16,1159,1140,118,351,11,Tone(steel,j*8));
                for(int k=0;k<21;k++)B(a+102,1163+k*16,1141,8,9,9,cream);
            }else{
                B(a+17,1298+j*17,1134,46,383-j*17,42,cedar,2);
                B(a-27,1681,1128,137,71,62,iron,2);
            }
        }
    }
    void Clerestory(string name,int x,int z,int yaw,int w,int y,int h){
        Anchor(name,x,y,z,yaw);
        B(-w/2,0,-17,w,h,42,bark);
        B(26-w/2,31,25,w-52,h-62,12,0xdbc797);
        for(int i=1;i<12;i++)B(-w/2+w*i/12,32,37,14,h-65,17,walnut);
        for(int i=1;i<4;i++)B(22-w/2,h*i/4,54,w-44,17,21,walnut);
        B(-w/2-18,-41,-11,w+36,56,130,cedar);
    }
    void ShopFront(){
        Anchor("street");
        // Open double sliding entrance with the leaves stacked behind the lattice.
        foreach(int x in new[]{850,3550,5290,7990}){
            B(x,0,7000,160,194,178,ash);
            B(x,194,7000,160,2136,171,bark);
            B(x+14,229,7171,9,1871,3,walnut);
            B(x+2,2118,7171,156,83,12,iron);
        }
        foreach(int x in new[]{1010,5450}){
            B(x,0,7000,2540,178,156,stone);
            B(x,178,7005,2540,664,110,bark);
            for(int j=0;j<20;j++)B(x+3+j*127,188,7115,121,646,27,Tone(cedar,random.Next(-29,-5)));
            B(x,842,7000,2540,76,189,walnut);
            B(x,918,7065,2540,1412,12,0xd9c194);
            for(int i=0;i<4;i++){
                int a=x+i*635;
                B(a,918,7077,42,1412,91,bark);
                B(a+593,918,7077,42,1412,91,bark);
                for(int j=0;j<6;j++){
                    int b=a+82+86*j;
                    B(b,918,7077,22,1412,49,walnut);
                    B(b,918,7020,22,1412,45,walnut);
                }
                foreach(int y in new[]{969,1464,1749,2206}){
                    B(a+42,y,7126,551,43,32,cedar);
                    B(a+42,y,6997,551,43,23,bark);
                }
            }
        }
        B(850,2330,7000,7300,558,153,dark);
        for(int j=0;j<42;j++)B(900+j*172,2524,7153,159,296,24,Tone(cedar,random.Next(-28,-9)));
        B(791,2335,7153,7418,156,109,walnut);
        // Dyed teal fabric over the central passage. A stepped white joiner's square.
        B(3370,2276,7190,2260,49,88,bark);
        foreach(int x in new[]{3510,5440})B(x,2255,7142,53,71,119,iron);
        for(int j=0;j<4;j++){
            int x=3420+548*j;
            B(x,1962+j%2*16,7278,514,365-j%2*16,18,Tone(teal,j*5));
            B(x+19,1999+j%2*16,7296,476,8,5,0x93aca0);
            B(x+154,2075,7296,43,174,4,cream);
            B(x+197,2075,7296,173,43,4,cream);
            B(x+236,2157,7296,104,39,4,gold);
            B(x+301,2196,7296,39,53,4,gold);
        }
        // Carved shop board, with a wooden hand plane in profile and a brass clock.
        B(1403,1667,7168,1549,513,65,dark);
        B(1430,1694,7233,1495,459,32,mulberry);
        B(1540,1801,7265,788,123,16,pinewood);
        B(1753,1924,7265,93,122,17,steel);
        B(1846,1924,7265,98,49,17,brass);
        Dial(2640,1922,7265,157);
        foreach(int x in new[]{1117,7883}){
            B(x-36,2250,7105,72,54,548,walnut);
            B(x-36,2304,7200,72,31,44,bark);
            B(x-12,2013,7528,24,237,24,iron);
            B(x-84,1493,7456,168,520,168,ink,2);
            for(int j=0;j<12;j++){
                int r=131-Math.Max(0,Math.Abs(6-j)-3)*12;
                B(x-r,1537+j*36,7540-r,2*r,34,2*r,Tone(0xe59b51,random.Next(-12,28)),2);
            }
        }
        // The gutter discharges through a chain of copper rain cups into a stone basin.
        Anchor("drain");
        B(490,2958,7781,8020,82,112,0x655044);
        for(int j=0;j<17;j+=2)B(594+483*j,3040,7812,70,21,53,iron);
        B(591,2808,7804,19,150,16,copper);
        for(int i=0;i<16;i++){
            int y=2808-i*155;
            B(534,y-43,7746,133,43,131,0xb67446,2);
            B(556,y-87,7765,89,44,92,patina,2);
            B(590,y-155,7802,22,68,21,brass);
        }
        B(361,0,7567,478,268,432,ash,2);
        B(386,268,7588,428,60,397,stone,2);
        B(426,326,7634,343,6,315,0x446970,2);
    }
    void RoofTiles(){
        Anchor("tiles");
        foreach(int z in new[]{854,7001})B(857,2891,z,7286,638,148,0x5d392b);
        foreach(int x in new[]{866,8012})B(x,2889,872,119,307,6241,bark);
        foreach(int z in new[]{916,3740,7033})B(793,2888,z,7414,173,182,bark);
        for(int i=0;i<17;i++)B(567+i*483,3061,160,123,134,7710,walnut);
        // Stepped ceramic courses with a ridge cap and scalloped eave ends.
        for(int i=0;i<16;i++){
            int y=3195+i*83;
            int inset=Math.Max(0,i-3)*248;
            foreach(int x in new[]{872,8015})B(x,y+1,873+inset,118,83,6254-inset*2,0x79543b);
            foreach(int z in new[]{250*i,7750-i*250}){
                B(320,y,z,8360,88,250,0x2b3031);
                for(int j=0;j<38;j++){
                    int x=320+j*220;
                    B(x,y+88,z,220,54,250,Tone(0x485054,random.Next(-8,9)));
                    B(x+4,y+142,z,58,38,250,0x646e6e,2);
                    if(z==7750)B(x+9,y+29,8000,97,103,35,0x485155,2);
                }
            }
        }
        B(290,4532,3830,8420,118,340,slate);
        B(246,4650,3812,8508,92,376,0x656e6d,2);
        foreach(int x in new[]{319,8410})B(x,4742,3822,262,109,356,slate,2);
    }
}
