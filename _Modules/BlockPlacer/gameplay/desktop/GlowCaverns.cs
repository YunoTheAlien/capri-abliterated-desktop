namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen Grotto(ValleyRoute r){
        var q=Blank();
        if(r.Beach){q.Shore(r);return q;}
        for(int k=0;k<r.Width*r.Depth;k++){
            int x=k%r.Width*3000,z=k/r.Width*3000;
            char t=r.Tile(k);
            uint stone=r.Id switch{0=>0x505654,1=>0x584d49,_=>0x49455b};
            if(t=='#'){
                if(!new[]{1,-1,r.Width,-r.Width}.Any(d=>r.Tile(k+d)!='#'))continue;
                q.Anchor("bank",x,0,z);
                q.B(0,-381,0,3000,673,3000,Tone(stone,-12));
                q.Anchor("wall"+k,x,0,z);
                q.RockFace(stone);
                continue;
            }
            q.Anchor("ground",x,0,z);
            if(t=='w'){q.Pool(false);continue;}
            q.B(0,-355,0,3000,355,3000,Tone(stone,q.random.Next(-8,8)));
            for(int i=0;i<12 && t is '.' or '@';i++){
                int a=i%4*728+q.random.Next(18,188),b=i/4*954+q.random.Next(36,548);
                q.B(a,-2,b,q.random.Next(73,522),q.random.Next(5,16),q.random.Next(29,248),Tone(stone,q.random.Next(-14,14)),2);
            }
            q.Anchor("props",x+1500,0,z+1500);
            switch(t){
                case 'U':case 'D':q.PortalFrame(t=='U');break;
                case 't':case '=':q.Tracks(t=='t');break;
                case 'c':case 'v':q.Gems(t=='c'?0x776ac1u:0x338b98u,k==8*27+13);break;
                case 'b':q.Supplies();break;
                case 'l':q.PitLamp();break;
                case 'o':case 's':
                    q.Anchor("dig"+k,x+1500,0,z+1500);
                    q.Outcrop(stone,t=='o'?0xd98a42u:0);break;
                case 'p':case 'm':q.Outcrop(stone,0x489388);break;
            }
        }
        return q;
    }

    void RockFace(uint stone){
        // Fractured strata and a weathered cap, with the dark foot left
        // in place when the camera looks through the near wall.
        int first=Parts.Count,y=292;
        for(int j=0;j<5;j++){
            int a=random.Next(58,192),h=random.Next(434,663);
            B(a,y,a-20,3000-2*a,h,3010-2*a,Tone(stone,j*6-19),2);
            for(int k=0;k<4;k++){
                int x=random.Next(259,1054),z=random.Next(247,894),w=random.Next(817,1543);
                int lo=random.Next(76,164);
                B(x+k,y+lo+k,k==0?14:k==1?2553:z,w,h-lo-33+k*7,k<2?437:1263,Tone(stone,random.Next(-14,17)),2);
            }
            foreach(int x in new[]{8,2447})B(x,y+12,random.Next(113,628),543,h-22,2121,Tone(stone,6*j-16),2);
            y+=h;
        }
        for(int i=0;i<6;i++){
            int a=183+i%3*837+random.Next(53),b=210+i/3*1203+random.Next(85);
            int h=random.Next(72,475);
            B(a,y,b,random.Next(603,779),h,random.Next(713,1104),Tone(stone,random.Next(-8,30)),2);
            for(int v=0;v<4;v++)B(a+105+v*113,y+h,b+random.Next(111,326),random.Next(39,102),11,233,Tone(stone,random.Next(-19,8)));
        }
        for(int i=0;i<6;i++){
            int a=32+i*471,b=random.Next(121,358);
            B(a,281,7,413,b,387,Tone(stone,random.Next(-9,31)),2);
            B(a+4,282,2631,392,b+79,366,Tone(stone,random.Next(-12,24)),2);
        }
        RecessFaces(first);
    }
    void RecessFaces(int first){
        // Recess only matching outward planes of intersecting fragments.
        // Leave flush supports and the underside of each stratum intact.
        for(int i=first;i<Parts.Count;i++){
            var p=Parts[i];
            for(int j=first;j<i;j++){
                var q=Parts[j];
                if(p.X>=q.X+q.W || q.X>=p.X+p.W || p.Y>=q.Y+q.H || q.Y>=p.Y+p.H ||
                    p.Z>=q.Z+q.D || q.Z>=p.Z+p.D)continue;
                if(p.X==q.X || p.X+p.W==q.X+q.W)p=p with{X=p.X+1,W=p.W-2};
                else if(p.Y==q.Y || p.Y+p.H==q.Y+q.H)p=p with{Y=p.Y+1,H=p.H-2};
                else if(p.Z==q.Z || p.Z+p.D==q.Z+q.D)p=p with{Z=p.Z+1,D=p.D-2};
                else continue;
                j=first-1;
            }
            Parts[i]=p;
        }
    }
    void Pool(bool sea){
        uint water=sea?0x255f69u:0x135359u;
        int n=sea?2000:3000;
        int surface=sea?-460:-278;
        B(0,surface-141,0,n,141,n,Tone(water,random.Next(6)));
        for(int j=0;j<9;j++)B(random.Next(18,n-668),surface,61+j*n/10,random.Next(103,645),7,random.Next(19,82),
            j==3?0x79b7aau:Tone(water,random.Next(13,41)));
    }
    void Outcrop(uint tone,uint vein){
        int offset=random.Next(-215,185);
        B(-1227,0,-1217,2454,171,2434,Tone(tone,-12),2);
        for(int j=0;j<4;j++){
            int a=(j%2==0?-1131:25)+offset,b=j/2*1092-1067+random.Next(36);
            int h=random.Next(292,1157);
            B(a,171,b,1055,h,1027,Tone(tone,random.Next(-11,31)),2);
            B(a+41,171+h,b+59,954,125,874,Tone(tone,40),2);
            for(int k=0;k<4;k++)B(a+110+221*k,230,b+1027,93,random.Next(116,h-64),27,Tone(tone,random.Next(-17,1)));
            if(vein==0)continue;
            for(int i=0;i<4;i++){
                int x=a+112+i*198,z=b+103+98*i+random.Next(169),rise=random.Next(41,201);
                B(x,h+296,z,174,rise,291,Tone(vein,9*i-19),2);
                B(x+13,h+296+rise,z+37,136,27,203,Tone(vein,14*i+19),2);
            }
        }
    }
    void Gems(uint c,bool heart){
        if(heart)c=0xe16486;
        for(int i=0;i<9;i++){
            int x=i%3*963-1443,z=i/3*966-1421,h=i==4?(heart?4685:random.Next(1304,3151)):random.Next(92,1458);
            int rise=random.Next(71,466);
            B(x,0,z,950,rise,951,Tone(0x373348,random.Next(-15,22)),2);
            if(i!=4 && random.Next(3)==0)continue;
            int w=i==4?816:random.Next(286,663),d=w/11;
            x+=random.Next(55,940-w);z+=random.Next(42,940-w);
            uint hue=Tone(c,random.Next(-24,31));
            B(x,rise,z,w,h,w,hue,2);
            B(x+d,rise+20,z+w,d,h-44,5,Tone(c,58));
            B(x+w,rise+33,z+d,4,h-74,d*5,Tone(c,-20));
            for(int j=0;j<5;j++)B(x+d*j,rise+h+105*j,z+d*j,w-2*d*j,105,w-2*d*j,Tone(c,18*j),2);
        }
    }
    void PortalFrame(bool up){
        B(-1440,0,-1430,2880,2920,324,ink);
        for(int j=0;j<9;j++)B(-1002,0,965-j*224,2004,165+j*159,224,Tone(0x675c50,5*j));
        foreach(int a in new[]{-1190,1190}){
            B(a-123,0,886,246,2744,249,walnut);
            foreach(int y in new[]{132,2330,2510})B(a-134,y,875,268,85,271,iron);
            B(a-111,1775,1135,222,386,227,0xffb845,2);
            foreach(int y in new[]{1716,2161})B(a-131,y,1116,262,59,264,bark);
        }
        B(-1420,2744,843,2840,265,338,cedar);
        B(-311,2392,1022,622,352,177,walnut);
        for(int j=0;j<5;j++)B(-191+j*79,2511+(up?-1:1)*Math.Abs(2-j)*53,1199,64,87,7,honey);
    }
    void Tracks(bool cart){
        for(int j=0;j<5;j++)B(-1440+j*600,0,-1022,232,103,2044,Tone(walnut,j*5));
        foreach(int z in new[]{-711,611}){
            B(-1500,103,z,3000,77,100,iron);
            B(-1500,180,z-9,3000,26,118,steel);
            for(int j=0;j<5;j++){
                B(-1341+600*j,103,z-56,51,33,41,rust);
                B(-1343+600*j,103,z+114,56,41,44,iron);
                if(!cart || j is 0 or 2 or 4)B(-1398+600*j,206,z+64,171,3,19,0xb2a48a);
            }
        }
        if(!cart)return;
        foreach(int x in new[]{-596,596}){
            B(x-48,361,-787,96,96,1574,iron);
            foreach(int z in new[]{-733,594}){
                B(x-209,206,z,418,424,139,iron,2);
                B(x-86,331,z-22,172,161,183,rust,2);
            }
        }
        B(-1094,630,-788,2188,141,1576,iron);
        for(int j=0;j<4;j++){
            int r=807+j*44;
            B(-1117,771+j*193,-r,2234,193,2*r,Tone(0x713e2a,j*9));
            for(int k=0;k<6;k++)B(-967+384*k,843+j*193,r,48,48,21,steel,2);
        }
        B(-1160,1543,-988,2320,86,1976,iron);
        for(int i=0;i<8;i++)B(-1004+511*(i%4),1629,-790+814*(i/4),487,random.Next(104,386),741,0x675c55,2);
    }
    void PitLamp(){
        B(-163,0,-162,326,2043,324,walnut);
        B(-347,2043,-343,694,108,686,bark);
        B(-261,2151,-265,522,618,530,0xffb643,2);
        foreach(int x in new[]{-303,262})foreach(int z in new[]{-307,266})B(x,2151,z,41,618,42,iron);
        B(-335,2769,-338,670,106,676,iron,2);
    }
    void Supplies(){
        B(-733,0,-414,1466,811,828,walnut);
        B(-754,811,-434,1508,267,868,cedar,2);
        foreach(int a in new[]{-621,505}){
            B(a,0,414,116,811,28,brass);
            B(a,811,434,116,217,28,brass);
            B(a,1078,-361,116,23,722,brass);
        }
        B(-105,677,399,210,247,89,iron);
        B(-31,727,488,62,81,10,honey);
    }
}
