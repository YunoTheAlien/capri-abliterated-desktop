namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Trim(){
        // Four split panels hung from the transom. Each line of brass
        // stitches steps along the hem instead of sharing its front plane.
        Anchor("Noren",816,0,176);
        B(-84,2215,-26,32,27,29,brass);B(1930,2215,-27,32,27,30,brass);
        B(-84,2215,3,2030,33,34,walnut,2);
        for(int i=0;i<4;i++){
            int x=18+i*461,h=228+17*(i%3);
            uint dye=Tone(indigo,5*i);
            B(x,2240-h,37,444,h,10,dye);
            for(int j=0;j<6;j++){
                B(x+8+j*74,2240-h,47,15,h,5,Tone(dye,-7));
                B(x+13+j*74,2240-h+23,52,48,7,2,cream);
            }
            for(int j=0;j<7;j++){
                int n=Math.Abs(3-j);
                B(x+109+33*j,2240-h+76+12*n,46,32,14,10,gold);
                B(x+109+33*j,2240-h+101+12*n,46,32,7,10,cream);
            }
        }
        Anchor("Rice crock",536,900,1835);
        B(-173,0,-144,346,26,288,dark,2);
        B(-190,26,-155,380,163,310,teal,2);
        B(-197,189,-160,394,21,320,brass,2);
        B(-170,210,-151,340,38,302,patina,2);
        B(-47,248,-38,94,41,76,dark,2);
        foreach(int a in new[]{-221,190})B(a,128,-62,31,32,124,walnut,2);
        Anchor("Rice scoop",345,900,1210);
        B(-60,0,-65,120,117,130,cream,2);
        for(int j=0;j<6;j++)B(-53+j*19,117,-42+j*11,10,126+j*16,8,j%2==0?cedar:honey);
        // A small washitsu print and key rail on the wall by the entrance.
        Anchor("Scroll",6000,0,2520,3);
        B(90,1040,95,766,1090,76,0x726144);
        B(132,1195,171,680,795,22,ivory);
        B(506,1679,193,189,192,8,0xb04327,2);
        for(int j=0;j<16;j++){
            int ridge=42*System.Math.Abs(j-6),x=140+j*41;
            B(x,1270,193,41,408-ridge,6,Tone(0x566361,j*2));
            B(x,1678-ridge,193,41,56,6,cream);
            B(x,1202,199,41,108+System.Math.Abs(j-11)*9,5,0x263f47);
        }
        foreach(int y in new[]{1006,2130})B(43,y,157,869,34,50,dark);
        Anchor("Hooks",6000,0,3890,3);
        B(70,1510,96,649,94,123,walnut);
        for(int i=0;i<4;i++){
            B(131+145*i,1532,219,24,35,82,brass);
            B(132+145*i,1567,280,22,22,21,gold);
        }
        B(103,1140,239,92,415,18,rust);
        B(408,1121,228,134,442,22,indigo);
        Anchor("Clock",0,0,3040,1);
        B(45,1670,96,409,419,160,dark,2);
        B(80,1705,256,339,349,14,cream,2);
        B(245,1875,270,13,137,5,ink);B(166,1867,275,91,13,6,ink);
        for(int i=0;i<12;i++){
            double a=System.Math.PI*i/6;
            B(243+(int)(143*System.Math.Sin(a)),1873+(int)(146*System.Math.Cos(a)),270,13,12,4,walnut);
        }
    }
}
