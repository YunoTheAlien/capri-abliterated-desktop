namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // 450 mm seat, 735 mm table. Guests slide in from the open aisle.
    void TeaBooth(int x,int z,int id){
        foreach(bool rear in new[]{true,false}){
            Anchor("booth:"+id,rear?x:x+1480,0,rear?z:z+2370,rear?0:2);
            B(23,0,18,1434,99,615,ink);
            B(0,99,0,1480,265,661,walnut);
            B(0,364,0,1480,668,126,walnut);
            B(11,1032,7,1458,36,151,honey);
            B(29,364,126,1422,598,99,0x435748,2);
            B(32,364,225,1416,86,447,0x53684e,2);
            for(int j=0;j<11;j++)B(61+127*j,483,225,82,446,14,Tone(0x566855,j%3*3),2);
            B(44,421,672,1392,8,5,brass);
            for(int j=0;j<12;j++)B(40+117*j,133,661,106,203,17,Tone(cedar,j%4*5));
        }
        TeaTable(x+740,z+1185,1372,"booth-table:"+id);
    }
    void TeaPair(int x,int z,int id){
        Chair("tea-chair:"+id,x,z-711,0);
        Chair("tea-chair:"+id,x,z+711,2);
        TeaTable(x,z,880,"tea-table:"+id);
    }
    void TeaTable(int x,int z,int width,string label){
        Anchor(label,x,0,z);
        foreach(int a in width>900?new[]{-394,394}:new[]{0}){
            B(a-189,0,-253,378,32,506,iron,2);
            B(a-52,32,-52,104,617,104,ink,2);
            B(a-126,649,-122,252,47,244,iron);
        }
        B(-width/2,696,-365,width,39,730,cedar);
        for(int i=0;i<6;i++)B(-width/2+4,735,-363+i*121,width-8,5,120,Tone(0xb98350,random.Next(-7,8)));
        foreach(int s in new[]{-1,1}){
            int a=s*(width/2-194);
            B(a-118,740,-189,236,17,378,walnut,2);
            B(a-82,757,-131,164,14,164,ivory,2);
            B(a-53,771,-102,106,77,106,s<0?teal:indigo,2);
            B(a-41,848,-90,82,4,82,0x8e862c,2);
            B(a-76,757,61,152,21,104,cream,2);
            B(a-33,778,84,66,51,63,s<0?0xde9a7cu:0xb1b277u,2);
        }
        B(-76,740,-39,152,91,146,0x4b6150,2);
        B(-49,831,-12,98,27,92,patina,2);
        B(-15,858,18,30,22,31,brass,2);
        B(76,783,19,61,33,28,dark);
        B(-121,786,24,45,27,25,patina);
    }
    void TeaFront(){
        Anchor("south",6000,0,10000);
        // Split matcha-dyed panels with a pale cup and steam motif.
        foreach(int a in new[]{-1800,1800})B(a-39,2253,100,78,79,428,bark);
        B(-1902,2274,528,3804,46,51,brass);
        for(int j=0;j<5;j++){
            int x=-1704+j*687;
            B(x,2014,535,659,260,27,Tone(0x41523b,3*j));
            B(x+3,2024,562,653,13,5,cream);
            for(int k=0;k<4;k++)B(x+276-12*k,2070+19*k,562,106+24*k,19,6,ivory);
            foreach(int dx in new[]{283,324,365}){
                B(x+dx,2167,562,15,33,7,cream);B(x+dx+7,2200,562,14,34,7,cream);
            }
        }
        foreach(int x in new[]{-5250,4830}){
            B(x+126,114,162,116,841,113,walnut);
            B(x+62,0,103,244,114,238,stone,2);
            B(x-3,955,27,374,83,389,bark);
            B(x+12,1038,42,344,514,359,0xf3bd6c,2);
            B(x-13,1552,12,394,68,403,walnut);
            B(x+34,1620,59,300,58,309,iron);
            foreach(int a in new[]{30,172,311})B(x+a,1040,401,24,510,19,dark);
            B(x+15,1274,420,340,23,19,dark);
        }
    }
}
