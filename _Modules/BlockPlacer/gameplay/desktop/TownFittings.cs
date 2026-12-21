namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Narrow raised laying barn inside the existing run. Leave the full
    // approach from the west gate and the working side of the trough clear.
    internal void LayingBarn(){
        Anchor("nest-house",15760,0,426);
        foreach(int x in new[]{85,1250,2415})foreach(int z in new[]{85,1395}){
            B(x-82,0,z-82,164,139,164,stone,2);
            B(x-52,139,z-52,104,420,104,walnut,2);
        }
        B(0,559,0,2500,104,1480,bark);
        for(int i=0;i<14;i++)B(4+i*178,663,4,176,32,1468,Tone(cedar,i%3*7));
        for(int i=0;i<16;i++)B(4+i*156,695,5,154,1040,45,Tone(walnut,(i*31)%20));
        foreach(int x in new[]{7,786,1642,2421}){
            B(x,695,50,72,1040,1296,cedar);
            B(x-4,695,1346,80,1040,82,dark);
        }
        for(int i=0;i<3;i++){
            int x=i*819+87;
            B(x,695,1428,681,134,45,honey);
            for(int j=0;j<9;j++)B(x+27+j*68,695,961+j%3*39,63,66,376,Tone(0xbaa35c,j%4*6),2);
        }
        for(int i=0;i<4;i++)B(980,519-130*i,1480+154*i,540,84,154,Tone(cedar,i*6));
        foreach(int x in new[]{1020,1420})for(int j=0;j<4;j++)B(x,390-j*130,1480+154*j,80,129,154,bark);
        B(-41,1735,-32,2582,111,1510,dark);
        for(int j=0;j<8;j++)for(int i=0;i<13;i++)
            B(-148+i*215,1846+Math.Min(j,7-j)*84,-96+j*211,213,86,211,Tone(0x4c4540,(i*11+j*3)%17));
        B(-181,2184,701,2862,86,94,walnut,2);
    }
    internal static KyotoKitchen Hen(int n){
        var q=Blank();q.Anchor("hen");
        uint coat=n==0?0xaf5330u:0xd7c69cu;
        foreach(int x in new[]{-46,34}){
            q.B(x,12,-19,13,106,19,honey);
            q.B(x-9,0,-20,31,12,68,brass);
        }
        q.B(-89,118,-137,178,157,254,coat,2);
        foreach(int x in new[]{-119,89})q.B(x,148,-128,30,93,181,Tone(coat,-26),2);
        q.B(-51,179,-179,102,124,42,ink,2);
        q.B(-62,212,117,124,140,104,Tone(coat,17),2);
        q.B(-18,352,148,36,38,69,rust,2);
        q.B(-23,264,221,46,24,39,honey);
        q.B(-17,229,221,34,32,14,rust,2);
        foreach(int x in new[]{-51,36})q.B(x,301,221,15,14,6,ink);
        return q;
    }
    internal static KyotoKitchen Pipes(){
        var q=Blank();q.Anchor("drip",-59000,0,11000);
        q.B(6,65,18,30,22,1964,patina,2);
        foreach(int z in new[]{414,1414}){
            q.B(36,65,z,5876,21,26,patina,2);
            for(int i=0;i<6;i++)q.B(459+i*1000,86,z-6,64,17,38,brass);
        }
        return q;
    }
    internal static readonly (int x,int z)[] Yards=[(1050,11100),(-15700,-9900),(31600,13200),(-14700,13200)];
    internal static KyotoKitchen Extension(int site,int stage){
        var q=Blank();var (x,z)=Yards[site];q.Anchor("counter",x,0,z);
        uint wood=site%2==0?cedar:walnut;
        foreach(int a in new[]{48,1082})foreach(int b in new[]{53,528})
            q.B(a,0,b,80,850,82,dark);
        for(int a=0;a<6;a++)q.B(128+a*159,133,538,157,717,39,Tone(wood,a%2*8));
        q.B(0,850,0,1210,66,672,site%2==0?honey:steel);
        q.B(63,916,152,258,47,345,indigo);q.B(71,963,158,241,9,328,cream);
        for(int i=0;i<7;i++)q.B(92,972,198+31*i,128+i*7,3,4,ink);
        if(stage>=2){
            foreach(int a in new[]{28,1117})q.B(a,916,8,65,915,61,bark);
            foreach(int y in new[]{1290,1718})q.B(93,y,8,1024,49,291,wood);
            for(int j=0;j<2;j++)for(int i=0;i<3;i++){
                int a=113+i*331,y=1339+j*428;
                q.B(a,y,28,294,133,244,Tone(wood,12*i));q.B(a+76,y+47,272,142,52,6,cream);
                q.B(a+101,y+65,278,92,13,4,ink);
            }
        }
        if(stage>=3){
            q.B(1210,850,1,891,88,670,walnut);
            foreach(int b in new[]{51,522})q.B(1932,0,b,107,850,109,wood);
            q.B(1281,938,51,712,44,562,iron);
            for(int i=0;i<4;i++)q.B(1300+166*i,982,95,147,61,318,site switch{0=>cedar,1=>stone,2=>honey,_=>steel},2);
            q.B(1539,748,671,229,184,97,iron);q.B(1634,653,768,39,330,34,brass,2);
        }
        return q;
    }
    internal static KyotoKitchen HandTool(string tool){
        var q=Blank();q.Anchor("grip");
        q.B(-21,-137,-23,42,354,46,walnut,2);
        if(tool=="rod"){
            q.B(-13,217,-16,26,1250,32,honey);
            q.B(21,28,-53,57,97,106,patina,2);
            for(int i=0;i<4;i++)q.B(-21,333+i*317,-19,42,18,38,ink);
            q.B(-5,1455,16,10,9,401,cream);
        }else if(tool=="blade"){
            q.B(-113,217,-31,226,44,62,brass,2);
            q.B(-39,261,-14,78,659,28,steel);
            q.B(39,261,-9,12,652,18,ivory);
            q.B(-19,920,-9,38,63,18,steel,2);
        }else{
            q.B(-16,217,-17,32,401,34,cedar);
            q.B(-195,618,-46,390,97,92,iron,2);
            foreach(int x in new[]{-294,195})q.B(x,571,-32,99,86,64,steel,2);
        }
        return q;
    }
}
