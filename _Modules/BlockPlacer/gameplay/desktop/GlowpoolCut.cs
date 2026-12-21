using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // West of the old tram. The yard and its saved stops stay at street level.
    internal static bool InCut(int x,int z)=>x is >=-43 and <-27 && z is >=-29 and <-12;
    internal static void Excavate(Valley land){
        for(int x=-43;x< -27;x++)for(int z=-29;z< -12;z++)
            for(int y=Floor-5;y<Floor;y++)land.Set(new Cell(x,y,z),Tile.Air);
    }
    internal static KyotoKitchen GlowpoolCut(){
        var q=StoneYard();
        // Keep the adit sets, low hewn benches and work surfaces. The continuous
        // ridge replaces the freestanding upper rows of fractured stone.
        q.Parts.RemoveAll(p=>p.Group=="quarried-wall" && (p.Y>=2992 || p.X>=10250 && p.Y>=2098) ||
            p.Group=="pines" && p.Y>3500 && p.Z<2600 ||
            p.Group=="bracken" && p.Y>=2992 ||
            p.Group=="scree" && p.X<1500 && p.Z>10000);
        int start=q.Parts.Count;
        q.Anchor("ridge-core");
        q.B(0,2992,853,6750,1082,774,0x635d58);
        q.B(10250,2098,853,5900,1364,270,0x635d58);
        q.B(-16000,0,-4530,16000,3050,1400,0x605953);
        q.B(0,0,-4720,16350,3370,4720,0x605953);
        q.CutBeds();
        q.StoneFlight();
        q.Derrick();
        q.RecessFaces(start);
        return q;
    }
    void CutAnchor(string group)=>Anchor(group,-16000,0,-3000);
    void CutBeds(){
        CutAnchor("quarry-bed");
        B(0,-4370,0,16000,170,17000,0x695f53);
        // Broken lines of old wedge cuts, muddy barrow tracks and discarded spalls.
        for(int i=0;i<440;i++){
            int x=random.Next(3000,12600),z=random.Next(3200,13000);
            uint c=i%4==0?0x938370u:0x776958u;
            B(x,-4200,z,random.Next(31,247),random.Next(3,20),random.Next(18,108),Tone(c,random.Next(-20,28)),2);
        }
        for(int j=0;j<3;j++){
            int y=-4200+j*1400;
            void Ledge(int x,int z,int w,int d,bool across){
                uint c=Tone(j switch{0=>0x706969u,1=>0x837a72u,_=>0x958878u},random.Next(-13,11));
                B(x,y,z,w,1400,d,c);
                // Drill scores fade out at different depths. The bore line
                // continues onto the top of each stepped granite bench.
                int face=z>11000 && across?z-17:z+d;
                for(int k=0;k<5;k++){
                    int a=75+k*185+random.Next(-21,30),h=random.Next(297,1228);
                    int u=across?x+a:x+w,v=across?face:z+a;
                    B(u,y+1400-h,v,across?41:17,h,across?17:41,Tone(c,-22),2);
                    B(u+(across?5:17),y+1427-h,v+(across?17:4),across?15:8,h-51,across?8:15,Tone(c,9));
                }
                int shelf=random.Next(128,336);
                B(across?x+11:x+w,y+36,across?(z>11000?z-74:z+d):z+13,
                    across?962:74,shelf,across?74:966,Tone(c,-15),2);
                for(int k=0;k<6;k++){
                    int a=random.Next(50,(across?w:d)-208);
                    int t=random.Next(45,187);
                    B(x+(across?a:120),y+1400,z+(across?119:a),across?t:61,12,across?46:t,Tone(c,-22));
                }
            }
            int inset=(2-j)*650;
            for(int z=0;z<17000;z+=1000){
                int widen=(int)(Math.Pow(Math.Abs(z-8200)/8200d,4)*2190);
                int w=1170+inset+widen+random.Next(33,245);
                if(z>=4000 && z<9000)w=Math.Max(w,3280+inset/2);
                Ledge(0,z,w,1000,false);
            }
            for(int x=1000;x<16000;x+=1000){
                int d=1130+inset+random.Next(28,234);
                Ledge(x,0,1000,d,true);
                if(x>=13000)continue;
                int edge=1780+inset+(int)(Math.Pow(Math.Abs(x-8300)/8300d,3)*1480);
                Ledge(x,17000-edge,1000,edge,true);
            }
        }
        // Foot of the dressed face along the east wall.
        for(int z=0;z<14000;z+=700)
            for(int j=0;j<4;j++)B(15660+j*48,-4200+j*1050,z,340-j*48,1050,700,
                Tone(0x776d64,random.Next(-14,21)));
        for(int i=0;i<28;i++){
            int z=random.Next(3910,12415);
            Talus(-16000+random.Next(2711,4432),-3000+z,random.Next(177,406));
            for(int k=Parts.Count-1;k>=0 && Parts[k].Group=="scree" && Parts[k].Y>=-5;k--)
                Parts[k]=Parts[k] with{Y=Parts[k].Y-4200};
        }
        CutAnchor("wedge-seam");
        foreach(var (x,z,w,h) in new[]{(4970,3250,2620,1320),(5420,4260,2320,692),(9100,10550,2160,841),(9500,11620,1610,521)}){
            B(x,-4200,z,w,h,997,0x938981,2);
            for(int i=95;i<w-100;i+=184){
                B(x+i,-4200+h,z+328,57,8,87,soot,2);
                B(x+i+10,-4192+h,z+354,34,random.Next(34,102),27,iron);
                B(x+i,-4200+h-314,z+997,38,314,13,0x665d59,2);
            }
        }
    }
    void StoneFlight(){
        CutAnchor("pit-flight");
        B(13000,-4200,14000,3000,4200,3000,0x756862);
        B(13000,-4200,9200,3000,2100,1200,0x726960);
        for(int i=1;i<=24;i++){
            int z=14000-i*300-(i>12?1200:0),y=-175*i;
            if(i<24)B(13000,-4200,z,3000,4200+y,300,Tone(0x938577,i%3*6));
            if(i<24)B(13021,y,z,2580,8,59,0xb4a690);
            foreach(int x in new[]{13045,15435}){
                B(x,y+872,z,96,89,300,walnut);
                if(i%3==1 || i==12 || i==24)B(x+8,y,z+103,80,872,95,bark);
            }
        }
        foreach(int x in new[]{13045,15435})B(x,-1228,9200,96,89,1200,walnut);
        // Guard the rim. The landing opens into the existing haul aisle.
        void Rail(int x,int z,int len,bool along){
            for(int j=0;j<=len/1800;j++){
                int t=(len-110)*j/(len/1800);
                B(x+(along?t:0),0,z+(along?0:t),110,1036,110,bark);
            }
            foreach(int y in new[]{431,913})B(x+8,y,z+8,along?len-16:94,81,along?94:len-16,cedar);
        }
        Rail(571,846,15285,false);
        Rail(681,16021,15250,true);
        foreach(int y in new[]{431,913})B(623,y+4,16033,92,73,84,iron);
        Rail(15720,3500,10500,false);
        Rail(12440,14200,1800,false);
        CutAnchor("landing-chips");
        for(int i=0;i<74;i++)
            B(random.Next(13600,15720),0,random.Next(14200,15820),random.Next(18,122),5,random.Next(23,62),Tone(0x8a7966,random.Next(-32,23)),2);
        // Polished tram-side landing and row of holes along the old split.
        Anchor("dressed-ledge");
        for(int i=0;i<39;i++){
            int x=10635+i*147;
            B(x,2098,4205+random.Next(51,119),42,6,88,0x463f39,2);
            for(int j=0;j<4;j++)
                B(x+random.Next(-33,45),2098,random.Next(2934,4027),random.Next(36,124),4,random.Next(17,53),Tone(0x867e70,random.Next(-37,23)),2);
        }
    }
    void Derrick(){
        CutAnchor("hand-derrick");
        foreach(int z in new[]{4520,7590}){
            B(356,0,z,2770,274,368,walnut);
            B(468,274,z+24,371,207,320,iron);
        }
        B(1922,0,4910,876,292,2620,ash);
        B(2054,292,5790,586,310,630,iron,2);
        B(2164,602,5924,365,6620,362,bark,2);
        foreach(int y in new[]{620,1231,4250,6580,6970})
            B(2140,y,5892,414,147,426,iron,2);
        foreach(int z in new[]{5490,6550}){
            B(1435,292,z,288,1040,186,walnut);
            B(1416,1144,z-12,326,175,210,iron,2);
        }
        B(1521,1168,5361,120,113,1630,steel,2);
        for(int j=0;j<16;j++)B(1360,1008,5701+j*51,455,433,48,Tone(0xab8651,j%3*7),2);
        B(1537,751,6960,82,493,56,iron);
        B(1502,723,7016,146,141,300,cedar,2);
        // A split block on two slings, just clear of the timber crib.
        foreach(int x in new[]{6650,8000})B(x,-4200,5370,243,253,1440,walnut);
        B(6450,-3500,5580,2050,931,1060,0x9b8d7e,2);
        foreach(int x in new[]{6790,8050}){
            B(x,-3543,5543,77,43,1134,rust);
            foreach(int z in new[]{5543,6640})B(x,-3500,z,77,961,37,rust);
        }
    }
}
