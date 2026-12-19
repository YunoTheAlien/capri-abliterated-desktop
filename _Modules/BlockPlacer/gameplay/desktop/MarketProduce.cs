namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void PriceCard(int x,int y,int z,int price){
        B(x,y,z,164,87,8,ivory);
        int[] digits=[119,36,93,109,46,107,123,37,127,111];
        for(int k=0;k<3;k++){
            int value=digits[price%10];price/=10;
            int u=x+106-39*k,v=y+17;
            for(int b=0;b<7;b++)if((value&(1<<b))!=0){
                if(b%3==0)B(u,v+48-8*b,z+8,30,6,3,rust);
                else B(u+(b%3==2?24:0),v+(b>3?6:30),z+8,6,18,3,rust);
            }
        }
    }
    // A stepped stand, with three removable shallow cedar trays per tier.
    void VegStand(int id,int x,int z,int yaw,int variety){
        Anchor("produce:"+id,x,0,z,yaw);
        foreach(int a in new[]{42,1429})foreach(int b in new[]{28,718})B(a,0,b,70,522,70,bark);
        B(15,218,27,1510,33,727,cedar);
        for(int i=0;i<6;i++){
            int a=31+i*249;
            B(a,251,211,241,201,443,Tone(0x996538,random.Next(-16,18)));
            B(a+93,252,654,40,199,3,honey);
        }
        B(0,522,0,1540,47,842,walnut);
        B(7,569,8,1526,279,389,cedar);
        for(int j=0;j<2;j++)for(int i=0;i<3;i++){
            int a=i*510+9,v=569+279*j,t=414-412*j;
            uint c=Tone(0xae7242,random.Next(-18,22));
            B(a,v,t,502,22,400,c);
            foreach(int u in new[]{a,a+485})B(u,v+22,t,17,149,400,walnut);
            foreach(int d in new[]{t,t+384})foreach(int h in new[]{22,103})B(a+17,v+h,d,468,60,16,c);
            PriceCard(a+128,v+67,t+400,110+20*((variety+i+j*3)%9));
            int kind=(variety+i+3*j)%6;
            uint color=kind switch{0=>0xc64021,1=>0x7e9b45,2=>0xe38c24,3=>0x5b3752,4=>0xe1d6b0,_=>0x3a6238};
            for(int r=0;r<3;r++)for(int k=0;k<4;k++){
                int u=a+72+k*117+random.Next(-6,6),s=t+78+122*r;
                var skin=Tone(color,random.Next(-14,18));
                if(kind is 3 or 4){
                    // Two layers of long daikon and aubergines with green tops.
                    if(r==2)continue;
                    s=t+106+r*182;
                    for(int n=0;n<2;n++){
                        int y=v+22+n*68;
                        B(u-38,y,s-65,76,68,114,skin,2);
                        B(u-24,y+12,s+49,48,43,29,skin,2);
                        B(u-30,y+9,s-82,60,48,17,leaf,2);
                        B(u-9,y+26,s-89,18,18,7,0x8aa455);
                    }
                    continue;
                }
                B(u-49,v+22,s-49,98,99,98,skin,2);
                B(u-37,v+121,s-35,74,22,70,Tone(skin,11),2);
                B(u-6,v+143,s-7,12,26,14,walnut);
                B(u+6,v+154,s-9,31,12,22,leaf,2);
                if((k+r)%2==0)B(u-24,v+99,s+49,18,12,3,Tone(skin,36));
            }
        }
    }
    void StockShelf(int id,int x,int z,int turn){
        Anchor("pantry:"+id,x,0,z,turn);
        foreach(int a in new[]{38,1104})B(a,69,0,1028,1870,38,walnut);
        foreach(int a in new[]{0,1066,2132})B(a,0,0,38,1976,454,bark);
        for(int j=0;j<5;j++){
            int y=76+j*384;
            B(38,y,38,1028,40,421,cedar);
            B(1104,y,38,1028,40,421,cedar);
            for(int side=0;side<2;side++){
                int u=59+side*1066;
                uint c=((j+side)%4) switch{0=>teal,1=>rust,2=>honey,_=>indigo};
                for(int k=0;k<5;k++){
                    int a=u+198*k;
                    if((j+side)%2==0){
                        Jar(a+90,y+40,286,79,225+random.Next(34),Tone(c,k*5));
                    }else{
                        B(a,y+40,124,184,263,274,Tone(c,k*6));
                        B(a+13,y+303,130,158,14,244,cream);
                        B(a+11,y+115,398,162,133,5,ivory);
                        for(int n=0;n<3;n++)B(a+42,y+149+29*n,403,101-14*n,11,4,c);
                    }
                }
                PriceCard(u+407,y-21,459,130+j*60);
            }
        }
        B(-14,1976,-2,2198,53,493,walnut);
        // A timber end panel faces the aisle whatever the viewing angle.
        foreach(int end in new[]{-9,2170}){
            for(int i=0;i<5;i++)B(end,76,8+i*88,9,1868,84,Tone(cedar,i*3));
            foreach(int h in new[]{166,973,1823})B(end<0?-21:2179,h,7,12,61,439,bark);
        }
    }
    void StreetPlant(int x,int z){
        Anchor("market-planter",x,0,z);
        B(-177,0,-165,354,317,330,0x945335,2);
        B(-185,317,-174,370,57,348,copper,2);
        B(-148,374,-135,296,18,270,bark);
        for(int j=0;j<8;j++){
            int a=(int)(Math.Cos(j*.7854)*119),b=(int)(Math.Sin(j*.7854)*119),h=random.Next(191,532);
            B(a-8,392,b-8,16,h,16,leaf);
            B(a-40,h+392,b-36,80,143,72,Tone(leaf,j*4),2);
            B(a-19,h+535,b-18,38,56,36,0x91a54f,2);
        }
    }
    void SalesFloor(){
        StockShelf(71417,152,6052,1);StockShelf(71422,9848,3900,3);
        VegStand(71617,157,8348,1,0);
        VegStand(71622,9843,6655,3,2);VegStand(71722,9843,8207,3,4);
        // Fresh arrivals beside the timber door jamb, facing out to the lane.
        VegStand(30910,1293,10119,0,3);
        StreetPlant(3056,10432);StreetPlant(7137,10427);
        StreetPlant(417,9404);StreetPlant(1306,3884);
        Anchor("baskets",7057,0,9170);
        foreach(int a in new[]{0,708})foreach(int b in new[]{0,387})B(a,0,b,47,371,47,walnut);
        B(-27,371,-31,808,51,513,cedar);
        B(33,422,9,688,179,402,teal);
        for(int i=0;i<6;i++){
            int y=601+i*48;
            B(32,y,8,690,23,404,Tone(teal,i*4));
            B(8,y+23,-9,739,25,441,patina);
            B(102,y+1,-1,550,12,9,ink);
        }
        foreach(int a in new[]{22,703})B(a,889,21,26,176,383,teal);
        foreach(int b in new[]{17,379})B(48,889,b,655,177,25,teal);
        B(18,1066,18,710,21,28,honey);
        Anchor("store-board",7503,0,10417);
        foreach(int a in new[]{0,734}){
            B(a,63,0,51,1120,56,walnut);
            B(a-24,0,-239,99,63,454,bark);
        }
        B(51,179,1,683,1004,49,0x293d35);
        foreach(int h in new[]{120,1183})B(-15,h,-13,815,59,78,cedar);
        for(int i=0;i<5;i++){
            B(121,294+i*145,50,random.Next(138,269),28,5,cream);
            PriceCard(487,265+i*145,50,120+40*i);
        }
        B(155,1031,50,472,56,6,0xd5a463);
        Anchor("counter:71320",3020,0,5164);
        B(78,0,55,3544,106,702,ink);
        B(45,106,36,3610,748,756,walnut);
        for(int i=0;i<26;i++)B(60+i*138,109,792,132,741,28,Tone(cedar,random.Next(-17,13)));
        B(0,854,0,3700,64,852,0xbc723c);
        B(5,868,852,3690,21,8,honey);
        // Cash drawer, raised register display facing the keeper and receipt.
        B(762,918,75,640,115,551,soot);
        B(826,1033,143,512,68,399,steel);
        B(859,1101,441,438,252,69,ink);
        B(890,1134,437,376,188,4,patina);
        for(int k=0;k<6;k++)for(int r=0;r<4;r++)B(865+72*k,1101,169+59*r,60,23,48,k==5?rust:ivory);
        B(1482,918,201,232,152,247,iron);
        B(1514,1070,288,162,83,11,ivory);
        // Customer scale with shallow stainless weighing tray.
        B(2651,918,153,542,111,494,teal,2);
        B(2680,932,647,219,79,9,ink);
        B(2711,949,656,143,44,5,0x8dac82);
        B(2810,1029,249,224,66,270,steel);
        B(2630,1095,104,584,41,573,0xafb3ad,2);
        foreach(int a in new[]{2632,3193})B(a,1136,106,19,48,569,steel);
        for(int i=0;i<4;i++)B(1896,918+i*18,186,495,18,372,Tone(0xcba16c,i*5));
    }
}
