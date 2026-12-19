namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Kitchen(){
        Anchor("Bench");
        B(180,0,190,627,850,620,dark);
        Cabinet(810,190,570,3);
        Cabinet(1380,190,800,0);
        Cabinet(2180,190,650,3);
        Cabinet(2830,190,640,2);
        Anchor("Return",0,0,2340,1);
        Cabinet(0,190,760,0);Cabinet(760,190,770,3);
        Anchor("Soapstone");
        B(180,850,820,640,50,1520,stone);
        B(180,850,187,1260,50,633,stone);
        B(1440,850,187,680,50,113,stone);
        B(1440,850,733,680,50,87,stone);
        B(2120,850,187,1350,50,633,stone);
        B(183,890,821,631,6,5,0x72746b);
        B(182,854,818,3286,6,4,0x777668);
        B(818,854,823,3,6,1515,0x777668);
        for(int i=0;i<32;i++){
            int x=random.Next(220,3320);
            if(x>870 && x<2180)continue;
            B(x,899,random.Next(270,778),random.Next(15,99),2,random.Next(2,6),Tone(stone,random.Next(-17,24)));
        }
        Anchor("Sink",1440,900,300);
        // The sink is a recess. Four rim pieces surround a dropped bowl.
        B(0,-189,0,680,189,24,steel);B(0,-189,409,680,189,24,steel);
        B(0,-189,24,26,189,385,steel);B(654,-189,24,26,189,385,steel);
        B(26,-189,24,628,9,385,0x586563);
        B(290,-180,177,76,5,76,iron,2);
        for(int j=0;j<3;j++)B(308+j*15,-175,194,5,2,42,ink);
        B(300,0,-68,80,22,60,brass,2);B(323,22,-56,34,301,31,brass,2);
        B(323,323,-55,34,31,220,brass,2);B(324,283,130,32,40,33,steel);
        foreach(int x in new[]{186,440}){B(x,0,-62,48,65,48,brass,2);B(x-14,65,-52,76,18,27,steel,2);}
        for(int i=0;i<6;i++)B(-390+i*54,0,36,12,5,340,steel,2);
        Anchor("Chopping board",2430,900,382);
        B(0,0,0,455,38,307,honey,2);
        for(int j=0;j<4;j++)B(66,38,53+j*17,221,1,3,cedar);
        B(104,38,192,197,12,53,steel);B(301,38,197,117,17,30,dark,2);
        foreach(int x in new[]{69,148,225})B(x,39,74,67,68,69,x==148?0xe09a29:rust,2);
        Anchor("Bottles",2910,900,257);
        Jar(80,0,46,69,218,patina);Jar(237,0,51,57,270,0x713e25);Jar(389,0,82,59,150,cream);
        Range();Fridge();Shelves();
    }

    void Cabinet(int x,int z,int w,int drawers){
        B(x+34,0,z+12,w-68,94,492,ink);
        B(x,94,z,w-4,w==800?617:756,557,dark);
        int n=drawers==0?2:drawers;
        for(int i=0;i<n;i++){
            int width=drawers==0?w/2-12:w-18,height=drawers==0?729:738/n-9;
            int a=x+7+(drawers==0?i*w/2:0),b=105+(drawers==0?0:i*(height+9));
            B(a,b,z+557,width,height,34,Tone(walnut,i*6));
            B(a+18,b+18,z+591,width-36,height-36,9,Tone(cedar,i*4-9));
            for(int j=0;j<5;j++){
                int k=random.Next(54,width-68);
                B(a+31,b+35+j*(height-140)/5,z+600,k,3,2,Tone(cedar,random.Next(-26,12)));
            }
            int cx=a+width/2,cy=b+height-77;
            B(cx-67,cy-22,z+600,134,40,9,ink,2);
            B(cx-54,cy-12,z+609,108,19,30,brass,2);
            foreach(int off in new[]{10,width-19})B(a+off,b+9,z+591,9,9,3,gold);
        }
    }
    void Jar(int cx,int y,int cz,int radius,int h,uint c){
        int r=radius;
        B(cx-r,y,cz-r,2*r,h*2/3,2*r,c,2);
        B(cx-r/2,y+h*2/3,cz-r/2,r,h-h*2/3,r,c,2);
        B(cx-r/2-4,y+h,cz-r/2-4,r+8,20,r+8,brass,2);
        B(cx-r/2,y+h/4,cz+r,r,h/5,3,ivory);
    }
    void Range(){
        Anchor("Oven",3475,0,188);
        B(25,0,25,704,85,520,ink);
        B(0,85,0,754,790,608,soot);
        B(0,875,0,754,25,632,iron);
        B(20,121,608,714,504,22,iron);
        B(61,171,630,632,378,24,0x151b1f);
        for(int i=0;i<4;i++)B(94,237+i*42,654,563,6,2,Tone(0x563423,i*6));
        B(100,569,630,34,32,60,brass);B(620,569,630,34,32,60,brass);
        B(79,565,690,596,40,29,steel,2);
        B(9,649,608,736,191,18,ink);
        for(int i=0;i<5;i++){
            int x=58+i*141;
            B(x,707,626,78,78,32,brass,2);B(x+28,723,658,15,48,4,cream);
        }
        for(int i=0;i<15;i++)B(47+i*45,858,608,31,9,5,steel);
        foreach(int x in new[]{175,562})foreach(int z in new[]{161,451}){
            B(x-101,900,z-100,202,14,200,ink,2);
            B(x-60,914,z-60,120,13,120,iron,2);
            foreach(int a in new[]{-120,69})B(x+a,914,z-8,51,27,16,ink);
            foreach(int a in new[]{-116,65})B(x-8,914,z+a,16,27,51,ink);
        }
        Anchor("Kettle",3650,941,639);
        B(-109,0,-109,218,138,218,copper,2);
        B(-78,138,-78,156,24,156,brass,2);B(-23,162,-23,46,28,46,ink,2);
        foreach(int x in new[]{-101,85})B(x,135,-10,16,147,20,iron);
        B(-101,282,-15,202,24,30,dark,2);
        B(-172,68,-27,63,54,54,copper);B(-198,101,-23,38,66,46,copper,2);
        Anchor("Hood",3420,1650,190);
        B(0,0,0,830,90,593,soot);B(10,19,593,810,15,5,brass);
        for(int j=0;j<6;j++)B(35+j*32,90+j*44,0,760-j*64,44,546-j*38,Tone(iron,-j*2));
        B(210,354,0,409,706,308,soot);
        for(int j=0;j<6;j++)B(245+j*52,450,308,28,97,6,ink);
    }
    void Fridge(){
        Anchor("Fridge",4430,0,212);
        foreach(int x in new[]{62,615})foreach(int z in new[]{30,515})B(x,0,z,55,54,55,iron);
        B(0,54,0,744,1746,609,0xb3ab8c);
        B(12,70,609,720,1712,22,iron);
        B(4,79,631,736,1161,62,cream);
        B(4,1255,631,736,536,62,ivory);
        foreach(int y in new[]{770,1388}){
            B(52,y,693,41,39,50,iron);B(52,y+221,693,41,39,50,iron);
            B(53,y,743,39,260,29,brass,2);
        }
        B(479,1584,693,171,56,10,patina,2);
        for(int i=0;i<4;i++)B(501+i*32,1600,703,18,21,3,cream);
        B(374,915,693,205,242,5,0xe8dbba);
        for(int i=0;i<4;i++)B(399,959+i*34,698,119-i*11,6,3,walnut);
        B(434,1113,698,49,50,14,rust,2);
        for(int i=0;i<17;i++)B(44+i*39,149,693,18,67,3,0x8a7959);
        foreach(int y in new[]{223,1064,1420})B(718,y,693,18,105,10,steel);
        Anchor("Larder",5250,0,175);
        B(0,0,0,545,2070,508,dark);
        for(int i=0;i<2;i++){
            int y=84+i*964;
            B(21,y,508,503,943,35,walnut);
            for(int j=0;j<9;j++)B(45+j*52,y+36,543,28,867,13,cedar);
            B(55,y+453,556,40,134,19,brass,2);
        }
        B(-10,2070,-8,566,52,585,walnut);
    }
}
