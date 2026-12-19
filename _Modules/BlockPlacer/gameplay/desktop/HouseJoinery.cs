namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void LowLibrary(bool leftWall){
        int width=leftWall?1930:2000;
        B(0,0,112,width,101,391,dark);
        B(0,101,112,width,787,34,walnut);
        foreach(int y in new[]{101,471,841})B(0,y,146,width,47,361,cedar);
        B(0,888,104,width,38,418,walnut);
        foreach(int a in new[]{0,width/2-21,width-42})foreach(int y in new[]{148,518})B(a,y,146,42,323,354,dark);
        uint[] covers=[teal,cream,rust,walnut,indigo,patina,0x8f582b];
        for(int i=0;i<4;i++){
            int x=58+i%2*(width/2),y=i<2?148:518;
            if(i==(leftWall?0:3)){
                for(int j=0;j<4;j++)Jar(x+95+j*208,y,328,77,178+26*(j%3),j%2==0?ivory:patina);
                continue;
            }
            int end=x+width/2-142;
            while(x<end-81){
                int h=random.Next(192,302),w=random.Next(42,80);
                B(x,y,232,w,h,243,covers[random.Next(covers.Length)]);
                foreach(int b in new[]{26,h-33})B(x+4,y+b,475,w-8,9,3,gold);
                x+=w+4;
            }
        }
    }
    void Fitted(int site){
        // Infill belongs to the site. The machines keep their own width.
        void Pullout(int x,int w,int z=99){
            B(x,0,z,w,850,592,dark);
            B(x+5,87,z+592,w-10,747,38,walnut);
            B(x+14,112,z+630,w-28,697,9,cedar);
            B(x+w/2-10,563,z+639,20,144,23,brass);
            B(x,850,z,w,50,650,stone);
        }
        if(site==1014){
            B(0,0,95,1000,84,6,ink);
            B(0,84,95,1000,1986,6,dark);
            B(0,0,609,1000,84,34,ink);
            B(0,84,647,20,1986,31,walnut);
            B(980,84,647,20,1986,31,walnut);
            B(0,2122,91,1000,31,596,cedar);
            B(0,2153,89,1000,22,610,dark);
            for(int j=0;j<7;j++)B(-9,119,120+67*j,9,1884,46,Tone(cedar,-19-2*j));
            foreach(int h in new[]{170,1878})B(-15,h,113,6,50,489,walnut);
            foreach(int x in new[]{0,772}){
                int w=x==0?227:228;
                B(x,0,101,w,2070,507,dark);
                B(x+5,84,608,w-10,1907,39,walnut);
                for(int i=0;i<3;i++)B(x+36+i*52,109,647,27,1857,14,cedar);
                B(x+76,968,661,25,155,27,brass);
            }
            B(0,2070,93,217,52,585,walnut);B(783,2070,93,217,52,585,walnut);
        }
        // A single 419 mm landing ends 8 mm before the cold appliance.
        if(site==719)Pullout(754,419);
        if(site is 1024 or 1025){
            Pullout(site==1024?70:0,site==1024?86:156,105);
            Pullout(844,site==1024?156:86,105);
        }
        if(site==1027){
            B(0,839,122,100,61,694,cedar);
            B(2900,839,122,100,61,694,cedar);
        }
    }
    void Dress(int level){
        void Mat(int x,int z,int w,int d,uint c){
            Anchor("rug:"+x+"-"+z,x,0,z);
            B(0,-3,0,w,10,d,c);
            foreach(int a in new[]{19,53,w-36,w-70})B(a,7,8,17,3,d-16,Tone(c,39));
            foreach(int b in new[]{21,d-39})B(86,7,b,w-172,3,18,0xb79765);
            int count=Math.Min(10,(w-250)/92);
            for(int j=0;j<2;j++)for(int i=0;i<count;i++)
                B(147+i*(w-300)/count,7,65+j*(d-157),64,3,27,Tone(c,22));
        }
        if(level is -1 or 0){
            RoomDetails();
            Mat(1091,1021,2510,632,0x8a5234);Mat(1391,5290,2980,2820,0x774832);
            Mat(9402,6031,533,2340,0x445654);Mat(9894,104,1858,551,0x537875);
            Mat(4321,9068,2199,710,0x363e50);
            Mat(7310,2860,4360,1290,0x435958);
            Mat(13066,2112,2870,796,0x584338);
            Anchor("range-hood",4877,0,0);
            B(85,1650,52,830,90,593,soot);B(95,1669,645,810,15,5,brass);
            for(int j=0;j<6;j++)B(120+j*32,1740+j*44,52,760-j*64,44,546-j*38,Tone(iron,-j*2));
            B(295,2004,52,409,706,308,soot);
            for(int j=0;j<6;j++)B(330+j*52,2100,360,28,97,6,ink);
            Anchor("condiments",76,0,0);
            foreach(int y in new[]{1450,1800}){
                B(0,y,31,1854,52,308,walnut);
                foreach(int a in new[]{63,1644})B(a,y-128,41,51,128,213,cedar);
                for(int i=0;i<9;i++)Jar(108+204*i,y+52,186,78,156+i%3*42,(i+y/50)%3==0?cream:i%2==0?copper:teal);
            }
            Anchor("towels",1105,0,745);
            B(0,692,-61,28,18,115,brass);B(430,692,-61,28,18,115,brass);
            B(-7,686,54,471,29,22,brass);B(63,307,76,334,404,14,indigo);
            for(int i=0;i<3;i++)B(63,342+i*23,90,334,7,4,cream);
            Anchor("kitchen-tiles",4967,0,0);
            B(-2,927,31,824,706,34,stone);
            for(int j=0;j<6;j++)for(int i=0;i<7;i++)
                B(i*117,931+j*116,65,114,113,17,Tone(j==4?teal:tile,random.Next(-12,14)));
        }
        if(level is -1 or 1){
            Anchor("tongs",21815,0,0);
            B(0,1550,52,908,38,97,walnut);
            for(int i=0;i<6;i++){
                int a=57+i*145;
                B(a,1555,149,28,26,66,brass);
                foreach(int j in new[]{-11,27})B(a+j,1100+i%3*63,215,15,507-i%3*63,28,iron);
                B(a-15,1367,243,61,39,15,copper,2);
            }
            Mat(20686,2398,2000,1497,0x5c554e);
            Anchor("masonry",20077,0,0);
            B(-1,1,33,2897,2709,37,iron);
            for(int j=0;j<14;j++){
                int x=0;
                while(x<2890){
                    int w=Math.Min(2890-x,random.Next(219,461));
                    B(x,j*193+4,70,w,186,random.Next(17,29),Tone(0x695951,random.Next(-34,23)),2);
                    x+=w+6;
                }
            }
        }
        if(level is -1 or 2){
            Anchor("bedside-art",36200,0,0);
            B(0,1251,37,1612,768,66,walnut);B(52,1303,103,1508,664,9,cream);
            B(1030,1667,112,216,217,8,rust,2);
            for(int i=0;i<24;i++){
                int h=457-Math.Abs(i-9)*24;
                B(85+i*60,1334,120,60,h,6,Tone(teal,i*2));
                B(85+i*60,1334+h,120,60,69,6,ivory);
            }
            Mat(29291,5010,3502,1747,0x3b5962);
            Mat(35102,227,820,2821,0x8a4d35);
        }
    }
    internal KyotoKitchen Cutaway(){
        var cut=Blank();
        var rear=Parts.Where(p=>(p.Group.StartsWith("wall0") || p.Group is "wall2:924" or "wall2:925") && p.Y==2450)
            .SelectMany(p=>new[]{(p.X-128,p.Z-16),(p.X+p.W,p.Z-16)}).ToHashSet();
        foreach(var p in Parts){
            if(p.Group=="hall-lantern")continue;
            int cap=p.Group is "stair-up" or "stair-down"?4200:2730;
            if(p.Group.StartsWith("wall") && !p.Group.StartsWith("wall0") && p.Group is not ("wall2:924" or "wall2:925"))cap=316;
            if(p.Group.StartsWith("post:") && !rear.Contains((p.X,p.Z)))cap=316;
            if(p.Y<cap)cut.Parts.Add(p with{H=Math.Min(p.H,cap-p.Y)});
        }
        return cut;
    }
}
