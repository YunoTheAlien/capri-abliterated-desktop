namespace BlockPlacer.Workshop;

// The log deck, carriage, blade and takeaway rolls share a single feed line.
// +X runs from the forest gate to the seasoning stack. All dimensions in mm.
internal sealed partial class KyotoKitchen
{
    const uint machine=0x3d6960, enamel=0x719787, sap=0xddad74, heart=0xb96a42;
    internal static KyotoKitchen Sawmill(){
        var q=Blank();
        q.MillFrame();
        q.SawLine();
        q.MillStock();
        q.TallyRoom();
        q.MillWear();
        return q;
    }
    void MillFrame(){
        Anchor("mill-floor");
        B(-6000,-97,0,30000,68,13000,0x53463a);
        for(int z=0;z<13000;z+=500)for(int x=-6000;x<24000;x+=1000){
            bool yard=x<0 || x>=18000 || z>=10000;
            uint c=yard?0x8a7457u:z<5000 && x>=13500?0x9c6239u:0x776351u;
            B(x+1,-29,z+1,998,29,498,Tone(c,random.Next(-12,12)));
            for(int n=0;n<3;n++)B(x+random.Next(42,560),-1,z+45+n*151,random.Next(76,381),2,
                yard?29:7,Tone(c,random.Next(-21,22)));
        }
        for(int x=0;x<=18000;x+=4500)foreach(int z in new[]{0,10000})MillPost(x,z,z==0?"north":"south");
        foreach(int x in new[]{0,18000}){
            MillPost(x,3200,x==0?"west":"east");
            MillPost(x,6460,x==0?"west":"east");
        }
        for(int i=0;i<4;i++){
            MillBay("north",i*4500,0,0,4500,false);
            MillBay("south",4500+i*4500,10000,2,4500,i is 1 or 3);
        }
        foreach(bool east in new[]{false,true}){
            int x=east?18000:0;
            int[] bays=east?[0,3200,5000,6460,10000]:[0,3200,6460,10000];
            for(int j=0;j<bays.Length-1;j++)
                MillBay(east?"east":"west",x,bays[east?j:j+1],east?3:1,bays[j+1]-bays[j],bays[j]>=(east?5000:3200));
        }
        // Enclosed tally room overlooks the finished end of the line.
        MillPost(13500,5000,"office-west");
        MillPost(18000,5000,"office-south");
        MillBay("office-west",13500,0,3,5000,false);
        MillBay("office-south",18000,5000,2,4500,true);
        Anchor("rafters");
        foreach(int x in new[]{4500,9000}){
            B(x-84,3650,86,168,193,9828,dark);
            for(int i=0;i<5;i++)B(x-63,3843,206+i*2220,126,157,665,walnut);
        }
        Roof(-106,4000,-106,18212,10212,667,853);
        Anchor("south",4550,0,10000);
        B(74,3098,87,4252,121,312,bark);
        for(int j=0;j<6;j++){
            int a=137+691*j;
            B(a,2512,357,668,586,32,Tone(teal,j*2));
            B(a+18,2543,389,632,14,9,cream);
            for(int i=0;i<5;i++)B(a+301-42*i,2944-i*66,389,65+i*84,39,12,sap);
            B(a+321,2624,389,25,56,12,sap);
        }
        foreach(int a in new[]{-259,4672}){
            B(a,2690,64,87,118,451,walnut);
            B(a+29,2478,391,29,212,31,iron);
            B(a-107,1983,256,301,495,303,0xd47537,2);
            foreach(int y in new[]{1925,2468})B(a-66,y,279,219,58,257,ink);
            for(int i=0;i<7;i++)B(a-112,2024+i*62,251,311,9,313,0x8e4029);
        }
    }
    void MillPost(int x,int z,string side){
        Anchor(side,x,0,z);
        B(-157,0,-157,314,172,314,ash,2);
        B(-105,172,-105,210,3828,210,bark);
        foreach(int h in new[]{217,3426}){
            B(-113,h,-113,226,132,226,iron);
            B(-25,h+41,113,50,50,12,brass,2);
        }
        foreach(int a in new[]{-77,-12,71})B(a,490,104,8,random.Next(924,2418),6,walnut);
    }
    void MillBay(string side,int x,int z,int turn,int length,bool open){
        Anchor(side,x,0,z,turn);
        int span=length-210;
        B(105,3610,-95,span,390,190,dark);
        B(107,3260,-66,span-4,350,132,0xa48967);
        for(int i=0;i<18;i++)B(131+i*(span-74)/18,3269,66,33,332,18,walnut);
        B(106,3101,-91,span-2,159,182,walnut);
        if(open)return;
        B(157,0,-61,span-104,295,122,stone);
        B(105,295,-63,span,2806,126,0xb18d64);
        int count=span/141;
        for(int j=0;j<count;j++){
            int a=105+j*span/count,w=(j+1)*span/count-j*span/count;
            uint c=Tone(0x653928,random.Next(-18,23));
            B(a+2,296,-76,w-4,1372,13,c);
            B(a+2,296,63,w-4,1372,19,c);
            B(a+27,402+random.Next(219),82,7,random.Next(341,861),3,Tone(c,16));
        }
        foreach(int h in new[]{1612,2820})B(110,h,-84,span-10,116,168,walnut);
        B(260,1794,63,span-310,883,29,0xdbc897);
        for(int j=0;j<12;j++)B(261+j*(span-341)/11,1795,92,29,881,19,bark);
        for(int j=0;j<3;j++)B(258,1927+j*267,111,span-306,27,15,cedar);
        B(236,1744,64,span-262,50,114,walnut);
        for(int j=0;j<24;j++)B(179+j*(span-155)/24,1776,-107,51,974,44,dark);
    }
    void TallyRoom(){
        Anchor("ledger",14015,0,2130);
        foreach(int a in new[]{64,2640})foreach(int b in new[]{53,778})B(a,0,b,81,725,81,dark);
        B(83,538,84,2629,185,748,walnut);
        for(int i=0;i<3;i++)B(0,725,i*304,2800,58,302,Tone(cedar,i*5));
        for(int i=0;i<4;i++){
            B(141+i*626,557,832,612,149,29,cedar);
            B(397+i*626,621,861,112,20,32,brass);
        }
        B(142,783,192,684,52,474,teal);
        foreach(int x in new[]{157,484}){
            B(x,835,204,325,15,450,ivory);
            for(int i=0;i<10;i++)B(x+30,850,240+i*39,random.Next(120,261),2,6,soot);
        }
        for(int j=0;j<4;j++)B(1993,783+j*58,120,602,58,380,j%2==0?indigo:mulberry);
        Jar(1743,783,652,71,125,patina);
        Anchor("tally-stool",14932,0,1408);
        foreach(int x in new[]{0,360})foreach(int z in new[]{0,332})B(x,0,z,39,402,39,walnut);
        B(-38,402,-43,468,61,461,cedar,2);
        Anchor("register-shelf",18008,0,554,3);
        LowLibrary(false);
        Anchor("order-tags",14238,0,0);
        B(0,1094,64,2798,482,38,bark);
        for(int i=0;i<13;i++){
            int a=34+i*210;
            B(a,1137,102,174,406,17,i%4==0?honey:cream);
            B(a+68,1484,119,35,36,10,brass,2);
            for(int j=0;j<4;j++)B(a+42,1185+j*63,119,random.Next(46,108),14,4,ink);
        }
    }
}
