namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // A stepped enamel dial and two blued hands. Local +Z is the face.
    void Dial(int x,int y,int z,int r){
        void Disc(int radius,int front,int depth,uint c){
            for(int j=-12;j<=12;j++){
                int w=(int)(radius*Math.Sqrt(1-j*j/156.25));
                int a=(int)Math.Round((j-.5)*radius/12.5);
                int b=(int)Math.Round((j+.5)*radius/12.5);
                B(x-w,y+a,front,w*2,b-a,depth,c);
            }
        }
        Disc(r,z,17,brass);
        Disc(r-17,z+17,6,cream);
        for(int j=0;j<12;j++){
            double t=j*Math.PI/6;
            int a=(int)((r-38)*Math.Sin(t)),b=(int)((r-38)*Math.Cos(t));
            B(x+a-6,y+b-7,z+23,12,14,4,sumi);
        }
        for(int i=0;i<6;i++)B(x+i*14,y+i*9,z+23,14,14,8,slate);
        for(int i=0;i<4;i++)B(x-(i+1)*13,y+i*10,z+23,13,17,8,ink);
        B(x-13,y-10,z+31,26,24,7,copper,2);
    }
    void ClockRepair(){
        Anchor("repair:191221",5005,0,1140);
        // Narrow parts cabinet beside a 1,220 x 610 mm repair bench. Knee space stays open.
        B(12,0,23,421,91,490,dark);
        B(0,91,0,448,1084,553,bark);
        for(int j=0;j<9;j++)for(int i=0;i<2;i++){
            int x=14+i*214,y=110+j*117;
            B(x,y,553,205,106,19,Tone(cedar,random.Next(-26,18)));
            B(x+57,y+48,572,92,37,5,cream);
            B(x+73,y+19,572,63,21,22,iron);
        }
        B(0,1175,0,448,45,572,elm);
        B(489,0,38,283,872,532,walnut);
        B(1433,0,38,244,872,532,walnut);
        B(772,171,58,661,143,65,bark);
        for(int i=0;i<6;i++){
            foreach(int x in new[]{501,1445}){
                int w=x==501?259:220;
                B(x,135+i*119,570,w,108,23,Tone(elm,-i*4));
                B(x+w/2-37,190+i*119,593,74,24,22,brass);
            }
        }
        B(477,872,0,1220,81,610,elm);
        B(477,953,0,1220,17,610,0x406352);
        B(477,970,0,1220,19,16,cedar);
        foreach(int x in new[]{477,1681})B(x,970,16,16,19,594,cedar);
        foreach(int x in new[]{679,1301}){
            B(x,906,610,184,44,188,walnut);
            B(x-8,950,606,200,47,203,sumi,2);
        }
        // Linen shade, brass stem, driver stand and movement on the mat.
        B(522,970,85,194,51,201,brass,2);
        B(587,1021,148,51,529,52,iron);
        B(638,1504,151,344,46,46,brass);
        B(896,1420,82,172,84,183,teal,2);
        B(841,1354,39,285,66,267,teal,2);
        B(872,1341,69,219,13,207,0xffe394);
        B(1272,970,115,335,85,136,walnut,2);
        for(int j=0;j<7;j++){
            int a=1300+j*43;
            B(a,1055,162,15,97,15,steel);
            B(a-6,1152,155,27,42,29,Tone(mulberry,8*j),2);
        }
        B(881,970,218,358,18,314,0x28433d);
        foreach(var (x,z,r) in new[]{(961,315,49),(1072,412,57),(1176,295,40)}){
            B(x-r,988,z-r,2*r,13,2*r,brass,2);
            B(x-r+13,1001,z-r+13,2*r-26,7,2*r-26,iron,2);
            B(x-12,1008,z-12,24,18,24,gold,2);
        }
        // Padded stool pulled up to the middle of the bench, facing north.
        Anchor("swivel:191322",6250,0,2390);
        foreach(int x in new[]{-242,169})foreach(int z in new[]{-214,157})B(x,0,z,73,65,57,ink,2);
        foreach(int x in new[]{-222,177})B(x,65,-203,45,38,405,iron);
        B(-199,103,-39,398,72,78,iron);
        B(-53,175,-53,106,301,106,steel,2);
        B(-201,247,-153,402,29,66,brass,2);
        B(-26,249,-87,52,24,46,iron);
        B(-243,476,-222,486,44,444,walnut,2);
        B(-235,520,-216,470,74,432,teal,2);
        B(-43,426,222,86,457,48,iron);
        B(-218,738,183,436,202,39,0x365e5c,2);
        // Open pendulum case on the right, with face at eye height.
        Anchor("regulator:191223",7123,0,1127);
        B(18,0,24,627,145,446,dark);
        B(0,145,12,663,72,491,cedar);
        B(41,217,39,581,1060,76,mulberry);
        foreach(int x in new[]{41,551}){
            B(x,217,115,71,1060,312,walnut);
            B(x+9,248,427,52,996,24,elm);
            B(x+3,259,451,64,63,12,brass);
        }
        foreach(int x in new[]{205,446}){
            B(x,702,157,9,575,9,brass);
            B(x-28,489,127,65,213,64,0xb98037,2);
        }
        B(317,487,267,29,790,32,brass);
        B(201,353,245,261,234,72,gold,2);
        B(253,395,317,157,147,19,0xb27a37,2);
        B(15,1277,0,634,69,489,cedar);
        B(45,1346,19,575,612,436,walnut);
        B(73,1371,455,519,551,18,mulberry);
        Dial(331,1647,473,231);
        B(0,1958,0,663,74,504,cedar);
        for(int i=0;i<5;i++)B(48+i*44,2032+i*47,23,566-i*88,47,445,mulberry);
        B(293,2267,151,76,91,92,brass,2);
    }
}
