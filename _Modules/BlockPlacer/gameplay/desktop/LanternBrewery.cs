namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen Brewery(){
        var q=Blank();
        q.StreetFrame(12000,12000,6000,3600,0x76472f,true,false);
        q.BrewRoom();q.Taps();q.CleanBoards();return q;
    }
    void BrewRoom(){
        foreach(int x in new[]{1550,3740,5930,8120,10310}){
            Anchor("fermenter",x,0,1364);
            foreach(int a in new[]{-567,493})foreach(int b in new[]{-552,468}){
                B(a-14,0,b-13,112,71,111,iron,2);
                B(a,71,b,78,982,82,steel);
            }
            for(int j=0;j<14;j++){
                int r=90+j*52;
                CurvedTank(r,250+j*55,55,Tone(0x899396,j*3));
            }
            CurvedTank(774,1020,18,0xa4a8a4);
            CurvedTank(774,1084,1103,0xa4a8a4);
            CurvedTank(774,2233,53,0xa4a8a4);
            for(int j=0;j<4;j++){
                int r=774-j*103;
                CurvedTank(r,2286+j*53,53,Tone(0x999e9f,-j*5));
            }
            B(-301,2498,-301,602,132,602,steel,2);
            B(-338,2630,-338,676,67,676,0xbcb8a8,2);
            foreach(int y in new[]{1038,2187})CurvedTank(788,y,46,steel);
            B(-347,1437,705,298,307,110,iron,2);
            B(-322,1462,815,248,257,24,ivory,2);
            for(int i=0;i<4;i++)B(-288+i*45,1674,839,12,21,4,ink);
            B(-210,1514,839,24,113,8,rust);
            B(137,1124,730,111,97,221,steel);
            B(159,706,886,61,418,59,iron);
            B(143,655,873,97,51,89,brass);
            B(88,864,876,207,49,88,0x24587c);
            B(-42,83,-44,84,167,88,steel);
            B(-41,82,44,82,83,671,steel);
            B(-76,76,715,152,98,96,brass);
        }
        Anchor("trench");
        for(int i=0;i<103;i++){
            int a=283+i*111;
            B(a,0,2895,83,7,316,iron);
            B(a+12,7,2907,29,3,286,steel);
        }
        foreach(int a in new[]{1108,2258,3398,8530,9672,10813}){
            Anchor("cask",a,0,5053);CooperedCask();
        }
        Anchor("divider");
        foreach(int a in new[]{106,7610}){
            B(a,0,5947,4284,790,105,walnut);
            B(a,790,5941,4284,108,117,birch);
            for(int i=0;i<5;i++)B(a+i*1052,898,5952,76,1796,96,walnut);
            B(a,2694,5908,4284,286,184,walnut);
        }
    }
    void CurvedTank(int r,int y,int height,uint paint){
        for(int i=-14;i<=14;i++){
            int left=r*(2*i-1)/29,right=r*(2*i+1)/29;
            int extent=(int)Math.Round(r*Math.Sqrt(1-Math.Pow((2*i)/29d,2)));
            B(left,y,-extent,right-left,height,extent*2,Tone(paint,(int)(17*Math.Sin(i*.71)-Math.Abs(i))));
        }
    }
    void Taps(){
        // The timber service bar faces the aisle. Returns and glasses sit
        // behind the taps, along the staff side.
        Anchor("taps",2875,0,11194,1);
        B(27,0,31,3446,104,766,bark);
        B(0,104,0,3500,913,811,walnut);
        for(int i=0;i<26;i++)B(21+i*133,129,811,126,836,26,Tone(cedar,random.Next(-15,14)));
        B(-41,1017,-41,3582,77,945,honey);
        B(719,1094,62,1831,37,277,iron);
        for(int i=0;i<26;i++)B(745+i*68,1131,79,35,7,245,steel);
        foreach(int a in new[]{811,2340}){
            B(a,1147,407,124,518,145,steel,2);
            B(a-26,1094,388,176,53,183,brass,2);
        }
        B(786,1665,387,1717,143,184,0xababa0,2);
        for(int j=0;j<6;j++){
            int a=934+j*267;
            B(a,1697,117,79,78,270,steel);
            B(a+11,1597,121,57,100,51,brass);
            B(a+19,1775,223,41,91,46,iron);
            B(a-3,1866,198,88,211,87,j%2==0?cedar:walnut,2);
        }
        B(2768,1094,253,559,38,273,walnut);
        for(int i=0;i<3;i++){
            B(2827+i*164,1132,302,119,197,119,Tone(0xa55822,i*12),2);
            B(2824+i*164,1329,299,125,27,125,cream,2);
        }
        StockShelf(0,148,10511,1);
        foreach(int z in new[]{7514,10248})TeaPair(9796,z,z);
        Anchor("south",6000,0,12000);
        foreach(int x in new[]{-1800,1800}){
            B(x-86,2237,100,172,137,728,bark);
            B(x-24,1934,643,48,303,48,brass);
            for(int j=0;j<9;j++){
                int w=175+34*(4-Math.Abs(j-4));
                B(x-w,1367+63*j,661-w,w*2,63,w*2,Tone(0x59643c,j*4),2);
            }
            B(x-29,1106,634,58,261,56,honey);
        }
        StreetPlant(645,11405);StreetPlant(11585,11379);
    }
}
