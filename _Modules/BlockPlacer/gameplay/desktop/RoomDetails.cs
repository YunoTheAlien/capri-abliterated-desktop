namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Closed storage for the appliances, frequently used dishes on open
    // rails, a towel rail beside the bath and hand tools above the bench.
    void RoomDetails(){
        void Upper(int x,int y,int z,int w,int h,int d,int doors){
            B(x,y,z,w,h,d,dark);
            int a=w/doors;
            for(int i=0;i<doors;i++){
                int l=x+i*a+5;
                B(l,y+7,z+d,a-10,h-14,35,walnut);
                B(l+21,y+34,z+d+35,a-52,h-68,9,cedar);
                for(int j=0;j<6;j++)B(l+29+j*(a-68)/6,y+44,z+d+44,(a-68)/6-9,h-88,6,Tone(walnut,j*4));
                B(l+(i%2==0?a-84:43),y+77,z+d+50,24,109,24,brass);
            }
        }
        Anchor("kitchen-upper",0,0,0);
        Upper(6150,1830,58,780,559,516,2);
        Upper(3069,1571,51,946,816,333,2);
        B(3054,2387,50,969,34,411,walnut);
        for(int j=0;j<2;j++){
            int y=1472+j*393;
            B(4029,y,32,879,48,342,walnut);
            B(4056,y-11,198,834,11,91,0xffd88c);
            for(int i=0;i<3;i++){
                int x=4099+i*245;
                if(j==0 && i==2)Jar(x+102,y+48,202,85,201,teal);
                else for(int k=0;k<3+i;k++)B(x,y+48+k*35,107,211,35,199,k==1?indigo:ivory,2);
            }
        }
        B(3057,936,32,1887,508,33,stone);
        for(int j=0;j<5;j++)for(int i=0;i<16;i++){
            int x=3058+i*118;
            B(x,939+j*101,65,114,97,10,Tone(tile,random.Next(-13,10)));
        }
        Anchor("laundry",10000,0,1000);
        Upper(76,1530,49,1848,694,324,4);
        B(100,1350,44,48,180,281,dark);B(1850,1350,44,48,180,281,dark);
        B(148,1353,290,1702,28,25,brass);
        B(174,945,34,1654,39,361,cedar);
        foreach(int x in new[]{192,612,1032})for(int j=0;j<3;j++)
            B(x,984+j*80,105,406,80,264,(x+j)%2==0?indigo:cream,2);
        Jar(1643,984,238,81,243,patina);
        Anchor("bath",9000,0,-1000);
        B(1422,748,33,404,403,48,stone);
        B(1590,960,81,59,72,92,steel);
        B(1503,980,173,238,39,39,brass);
        B(1613,1032,129,22,979,26,steel);
        B(1599,2011,127,48,35,333,steel);
        B(1522,1976,327,197,35,184,iron,2);
        B(1529,1963,333,183,13,169,brass,2);
        B(1587,1659,30,78,36,99,walnut);
        B(63,1378,32,778,48,42,walnut);
        foreach(int a in new[]{103,434}){
            B(a,809,74,264,605,21,a==103?indigo:cream);
            B(a,856,95,264,16,4,brass);
        }
        // Seat faces into the lounge from the west wall.
        Anchor("shoe-locker",790,0,5140,3);
        B(920,0,336,790,465,345,walnut);B(905,465,328,820,46,373,cedar);
        for(int i=0;i<10;i++)B(945+i*74,67,311,46,360,25,dark);
        Jar(1485,511,491,113,296,teal);
        Anchor("workshop-clamps",12000,0,1000);
        B(94,1810,32,798,53,100,walnut);
        for(int i=0;i<5;i++){
            int x=163+i*137;
            B(x,1073+i%3*143,132,25,841-i%3*143,35,steel);
            B(x-28,1806,167,97,46,69,iron);B(x-22,1198+i%3*143,167,85,47,57,patina);
            B(x+4,1091+i%3*143,184,33,107,32,cedar);
        }
        Anchor("bedside",11000,0,5000);
        B(120,0,189,634,492,543,dark);
        for(int j=0;j<2;j++){
            B(134,49+217*j,732,606,201,36,walnut);B(387,143+217*j,768,99,26,26,brass);
        }
        B(96,492,167,677,48,603,cedar);
        Jar(289,540,361,134,190,teal);
        B(257,750,335,64,161,54,walnut);
        B(128,911,208,324,247,305,0xf9d899,2);
        B(122,1158,204,336,21,313,walnut);
    }
}
