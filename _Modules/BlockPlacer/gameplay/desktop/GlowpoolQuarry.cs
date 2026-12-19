namespace BlockPlacer.Workshop;

// Lantern Lane slice (12,0)..(28,14). This is a review space, never a new town save ID.
internal sealed partial class KyotoKitchen
{
    static (string,float,float,float,float)[] PitViews=>[
        ("Haul path",9.32f,14.15f,-.11f,.01f),("Glowpool",8.66f,6.62f,-.04f,-.12f),
        ("Dressing shed",3.41f,9.69f,-.18f,-.32f),("Stone traveller",12.04f,11.58f,.12f,-.12f),
        ("Upper cut stairs",15.59f,9.64f,0,.08f),("Tram",5.69f,11.05f,.96f,-.38f)];
    internal static IEnumerable<Site> PitSites(){
        for(int z=5;z<15;z++)for(int x=1;x<17;x++){
            var (kind,w,d)=(x,z) switch{
                (2,7)=>("dressing-bench",2,1),(4,7)=>("wedge-chest",1,1),
                (1,12)=>("kerbs",2,1),(3,12)=>("split-block",2,2),
                (11,12)=>("slabs",2,2),(13,12)=>("dunnage",2,1),_=>("",1,1)};
            bool keep=x is >=7 and <=9 || z<=6 || x>=15 || z is 10 or 11 || z==14 ||
                x>=10 && z<=9 || x<=1 && z<10 || x==5 && z<10;
            yield return new(30000+z*100+x+12,"grit",kind,0,w,d,["","",keep?"haul-path":"",""]);
        }
    }
    internal static KyotoKitchen StoneYard(){
        var q=Blank();
        q.PitFloor();
        q.RockBank();
        q.Adit();
        q.HighCut();
        q.Tramway();
        q.DressingShed();
        q.Traveller();
        q.Stock();
        var bases=q.Parts.Where(p=>p.Group!="ground" && p.Y<=1 && p.Y+p.H>=0).ToArray();
        q.Parts.RemoveAll(p=>p.Group=="ground" && p.H==3 && bases.Any(b=>
            p.X<b.X+b.W && p.X+p.W>b.X && p.Z<b.Z+b.D && p.Z+p.D>b.Z));
        return q;
    }
    void PitFloor(){
        Anchor("ground");
        // Iron-stained gravel, wheel tracks and a paler band of compacted dust.
        B(0,-86,0,17000,58,15000,0x544b41);
        for(int z=0;z<15000;z+=500)for(int x=0;x<17000;){
            int w=Math.Min(17000-x,random.Next(569,1210));
            float bank=Math.Abs((x+w/2)-8540+MathF.Sin(z*.00051f)*730);
            bool yard=z>10000 && z<12300;
            uint colour=z<4400?0x59595au:bank<2070 || yard?0xb09b7du:bank<3350?0x998467u:0x847560u;
            if(x<5030 && z<10200)colour=0x736658;
            var c=Tone(colour,random.Next(-6,7));
            B(x,-28,z,w,28,500,c);
            if(w>320 && z>=4000)for(int i=0;i<6;i++){
                int a=x+random.Next(12,w-244),b=z+i*81+random.Next(14,45);
                B(a,-2,b,random.Next(23,222),3,random.Next(7,29),Tone(c,random.Next(-33,24)),2);
            }
            x+=w;
        }
    }
    void RockBank(){
        Anchor("quarried-wall");
        // Ledges and the deep, recessed tunnel. Narrow rock joints break up each bench.
        B(0,0,0,17000,3294,853,0x474749);
        B(0,0,853,6750,2992,2810,0x535154);
        B(10250,0,853,6750,2098,1810,0x4b4c50);
        B(6750,2860,853,3500,560,3034,0x434244);
        B(0,2992,853,6750,1188,1167,0x515254);
        B(10250,2098,853,6750,1686,820,0x525559);
        // x boundaries leave a 3.5 m centre opening for the shoring and the two shoulders.
        Crags(0,6750,0,3663,3230,665);
        Crags(0,6750,2992,2020,2110,675);
        Crags(6750,10250,2860,3887,1790,625);
        Crags(10250,17000,2098,1673,2370,687);
        Crags(0,17000,3294,847,2010,352);
        // Irregular broken toes and pockets of growth beside the approach.
        foreach(var (x,z,r) in new[]{(535,4780,466),(1669,4850,579),(5260,4570,499),(6180,4770,400),
            (10970,5640,510),(11980,5360,471),(13200,5560,545),(665,11280,442),(15917,13600,676)})
            Talus(x,z,r);
        foreach(var (x,z,h) in new[]{(980,1720,4180),(3300,1745,4180),(5850,1670,4162),(11120,1310,3784),
            (14320,1310,3784),(16350,1244,3784),(520,5675,0),(16390,11341,0)})
            Pine(x,z,h);
        // Native grass and creeping shrubs on the two benches and in the waste stone.
        foreach(var (x,z,h) in new[]{(314,3194,2992),(1575,3220,2992),(4122,3150,2992),
            (7020,2630,3420),(7590,3402,3420),(9820,3124,3420),(10860,2690,2098),
            (13280,2644,2098),(15580,2684,2098),(503,7228,0),(576,8421,0),(16139,12067,0),
            (5915,5373,0),(658,13765,0),(13746,6642,0)}){
            Anchor("bracken",x,h,z);
            for(int j=0;j<7;j++){
                int a=-280+j*80,b=random.Next(-171,128),t=random.Next(108,419);
                B(a,0,b,73,t,137,Tone(0x405333,random.Next(-8,14)),2);
                B(a+5,t,b-28,61,random.Next(34,133),161,Tone(0x7c8a42,random.Next(-11,14)),2);
            }
        }
    }
    void Crags(int left,int right,int y,int z,int height,int projection){
        uint[] grey=[0x7b7b79,0x797678,0x777b7c,0x8a8177,0x6b6f74,0x888784];
        // Hand-shaped outcrop profile with offset seams, broken caps and quartz flakes.
        for(int x=left;x<right;){
            int w=Math.Min(right-x,random.Next(501,1422));
            if(right-x-w<405)w=right-x;
            int h=height+random.Next(-266,784),toe=random.Next(projection/2,projection);
            uint rock=grey[random.Next(grey.Length)];
            int baseY=y;
            int courses=random.Next(2,5);
            int seam=random.Next(160,w-130),slope=random.Next(-30,31);
            for(int j=0;j<courses;j++){
                int remain=y+h-baseY;
                int piece=j+1==courses?remain:remain/(courses-j)*random.Next(72,124)/100;
                int front=z+toe-j*37+random.Next(31,146);
                int a=x+random.Next(5,52),wide=w-(a-x)-random.Next(6,41);
                var c=Tone(rock,random.Next(-29,16)+j*6);
                B(a,baseY,z,wide,piece,front-z,c,2);
                int layers=Math.Max(3,piece/107);
                for(int k=0;k<layers;k++){
                    int bottom=baseY+piece*k/layers+2;
                    int step=baseY+piece*(k+1)/layers-bottom-3;
                    seam+=slope+random.Next(-12,13);
                    if(seam<145 || seam>wide-111)slope=-slope;
                    seam=Math.Clamp(seam,117,wide-88);
                    int b=a+seam;
                    uint crack=Tone(c,random.Next(-55,-21));
                    B(b,bottom,front-12,random.Next(17,46),step,random.Next(23,56),crack);
                    int shift=random.Next(14,84);
                    B(b-shift,bottom+1,front-21,shift,step-1,random.Next(48,92),Tone(c,random.Next(-9,23)),2);
                    int fleck=random.Next(20,wide-101);
                    if(fleck>seam+52 || fleck<seam-167)
                        B(a+fleck,bottom+15,front,random.Next(27,87),random.Next(6,step-16),14,Tone(c,random.Next(-17,45)),2);
                }
                int span=random.Next(138,wide-105);
                B(a+random.Next(7,wide-span),baseY+piece-54,front-41,span,49,random.Next(77,191),Tone(c,13),2);
                baseY+=piece;
            }
            int cap=Math.Max(96,toe-167);
            B(x+49,baseY,z,w-96,random.Next(36,315),cap,Tone(rock,9),2);
            if(random.Next(3)==0){
                int a=Parts[^1].Y+Parts[^1].H;
                B(x+68,a,z+9,w-139,48,cap-16,0x52603b,2);
                for(int n=0;n<6;n++)B(x+83+n*(w-183)/6,a+48,z+29,27,random.Next(46,198),39,Tone(leaf,n*6));
            }
            x+=w;
        }
    }
    void Talus(int x,int z,int r){
        Anchor("scree",x,0,z);
        var grit=new Random(x+z);
        for(int i=0;i<3;i++)for(int j=0;j<3;j++){
            int a=-r+2*r*i/3,b=-r+2*r*j/3;
            int h=r-Math.Abs(i-1)*r/4-j*r/5+grit.Next(-55,64);
            int w=2*r/3-6;
            B(a,-3,b,w,h,w-7,Tone(0x75716b,grit.Next(-32,32)),2);
            if(j!=2)B(a+27,h-3,b+15,w-54,grit.Next(59,178),w-43,0x9c9585,2);
        }
        for(int i=0;i<7;i++){
            int a=-r+i*2*r/7;
            B(a,-5,r+grit.Next(0,191),2*r/7-3,grit.Next(48,124),grit.Next(122,186),Tone(0x86807a,grit.Next(-34,41)),2);
        }
    }
    void Pine(int x,int z,int y){
        Anchor("pines",x,y,z);
        int h=y==0?3912:random.Next(2360,3581);
        B(-95,-12,-98,190,h+12,196,bark,2);
        for(int i=0;i<6;i++){
            int a=(i%2==0?-1:1)*(6-i)*112,level=h-1586+i*274;
            int b=i%3*143-142;
            B(Math.Min(-32,a),level,-57,Math.Abs(a)+64,86,114,walnut);
            B(a-29,level+28,Math.Min(b,0)-25,63,163,Math.Abs(b)+50,bark);
            int w=random.Next(642,878)-i*68;
            B(a-w,level+191,b-w/2+2,2*w,195,w-4,0x314936,2);
            B(a-w+62,level+386,b-w/2+26,2*w-124,168,w-54,Tone(0x4f693c,i*3),2);
            for(int j=0;j<4;j++)B(a-w+41+w*j/2,level+554,b-random.Next(83,165),w/2-33,random.Next(48,155),257,Tone(0x6b813f,random.Next(-12,12)),2);
        }
    }
}
