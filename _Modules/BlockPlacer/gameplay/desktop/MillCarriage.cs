namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Logs run along +X. The section is stepped at the bark and both cut
    // ends have concentric heartwood and a small painted tally stroke.
    void CedarLog(int x,int y,int z,int len,int radius){
        int n=radius/19;
        for(int j=-n;j<n;j++){
            int h=j*radius/n,k=(j+1)*radius/n;
            int r=(int)Math.Sqrt(radius*radius-Math.Pow((h+k)*.5,2));
            uint c=Tone(bark,random.Next(-18,31));
            B(x,y+radius+h,z-r,len,k-h,2*r,c);
            foreach(int side in new[]{-1,1}){
                int a=x+random.Next(39,211);
                while(a<x+len-427){
                    int w=Math.Min(random.Next(190,978),x+len-a-32);
                    B(a,y+radius+h+3,z+(side<0?-r-6:r),w,k-h-6,6,Tone(c,random.Next(-18,25)));
                    a+=w+random.Next(22,136);
                }
            }
        }
        for(int i=0;i<6;i++){
            int r=radius-9-i*(radius-32)/6;
            for(int j=-4;j<4;j++){
                int h=j*r/4,k=(j+1)*r/4;
                int half=(int)Math.Sqrt(r*r-Math.Pow((h+k)*.5,2));
                uint c=i%2==0?sap:Tone(heart,34-i*4);
                foreach(int end in new[]{x-3*(i+1),x+len+3*i})
                    B(end,y+radius+h,z-half,3,k-h,half*2,c);
            }
        }
        B(x+len+18,y+radius-17,z-5,5,34,10,ink);
    }
    void SawLine(){
        Anchor("mill-rails");
        foreach(int z in new[]{4354,5524}){
            B(618,0,z,7480,116,173,soot);
            B(624,116,z+33,7468,70,107,steel);
            for(int j=0;j<23;j++)B(710+j*317,186,z+47,90,11,81,iron);
        }
        for(int i=0;i<8;i++){
            int a=2706+i*623;
            B(a,197,4217,332,128,1576,machine);
            foreach(int z in new[]{4325,5501}){
                B(a+48,188,z,207,126,190,ink,2);
                B(a+89,216,z+190,128,79,20,brass,2);
            }
        }
        B(2583,325,4215,5024,239,1601,machine);
        B(2589,357,5816,5012,94,23,0x28483e);
        B(2597,564,4236,4996,31,1559,enamel);
        foreach(int a in new[]{2930,4630,6330}){
            B(a,595,4368,338,93,1381,iron);
            B(a+43,688,5327,252,887,183,machine);
            B(a+97,798,5510,144,703,46,enamel);
            B(a+124,849,5556,93,599,18,steel);
            B(a+54,1386,4991,230,121,336,iron);
            B(a+39,1531,5287,260,96,253,patina);
            for(int j=0;j<4;j++)B(a+86+j*48,507,5795,29,41,23,brass);
        }
        CedarLog(2890,688,4890,4180,346);
        // Painted cast housing, lower wheel box, narrow blade and guide.
        Anchor("headrig",7260,0,3030);
        B(-525,0,-40,1076,240,1171,iron);
        B(-448,240,2,928,705,1134,machine);
        B(-399,945,26,793,1424,728,patina);
        B(-283,2369,111,578,823,514,machine);
        B(-425,2247,66,860,699,1876,machine,2);
        B(-382,2094,135,787,153,1747,iron);
        B(-172,1673,1426,375,421,422,enamel);
        B(-143,1581,1487,318,92,311,iron);
        B(-13,491,1640,27,1090,144,steel);
        for(int i=0;i<22;i++)B(-9,591+i*43,1784,19,18,16,ivory);
        foreach(int s in new[]{-1,1}){
            int face=s<0?-470:435;
            B(face,2341,408,45,504,1164,0x37605a,2);
            B(s<0?-492:480,2452,835,22,248,248,iron,2);
            B(s<0?-505:502,2515,900,13,131,131,brass,2);
        }
        B(-391,2387,1942,775,331,55,0xa05c33);
        for(int j=0;j<6;j++)B(-338+j*119,2440,1997,61,216,9,soot);
        Anchor("feed-controls",7640,0,5770);
        B(0,0,0,494,68,421,iron);
        B(172,68,114,150,827,188,machine);
        B(-50,895,-11,589,360,387,enamel);
        B(2,945,376,493,259,26,ink);
        B(22,1026,402,139,153,10,0xa6ca9b);
        for(int i=0;i<3;i++)for(int j=0;j<2;j++)
            B(205+94*i,986+97*j,402,57,57,29,i==2?rust:j==0?gold:patina,2);
        Anchor("outfeed",8410,0,4274);
        foreach(int x in new[]{0,1830,3660})foreach(int z in new[]{0,1080})
            B(x,0,z+6,139,622,122,machine);
        foreach(int z in new[]{-10,1080})B(-44,500,z,3890,182,142,patina);
        for(int i=0;i<15;i++){
            int a=36+i*255;
            B(a,543,132,161,162,948,steel,2);
            B(a+46,594,1222,69,70,26,iron,2);
        }
        for(int i=0;i<3;i++)B(80+i*73,705,194+i*259,3478,74,246,Tone(sap,i*6));
    }
    void MillStock(){
        Anchor("log-deck",-5630,0,2730);
        foreach(int x in new[]{452,3468}){
            B(x,0,0,226,412,3393,walnut);
            B(x+9,412,-6,208,25,3405,iron);
            foreach(int z in new[]{67,3240})B(x+61,437,z,103,633,82,iron);
        }
        for(int i=0;i<5;i++)CedarLog(i%2*171,437,470+i*620,4241-i*27,286);
        Anchor("air-drying",19130,0,2185);
        foreach(int z in new[]{0,2220})BoardStack(0,z,14);
        Anchor("stock",503,0,456);
        BoardStack(0,0,9);
        Anchor("mill-tools",8642,0,0);
        B(0,1510,77,3871,149,82,bark);
        for(int i=0;i<6;i++){
            int a=204+i*589;
            B(a+26,1552,159,65,49,158,brass);
            B(a,624+i%3*94,188,94,998-i%3*94,96,Tone(cedar,i*5));
            B(a-74,913+i%3*56,174,383,118,126,iron);
            B(a+253,866+i%3*56,180,112,196,111,steel);
        }
        Anchor("mill-bench",8802,0,202);
        foreach(int a in new[]{113,3173})foreach(int z in new[]{72,667})B(a,0,z,136,796,138,walnut);
        B(121,168,112,3180,84,566,cedar);
        B(0,796,0,3445,127,852,elm);
        for(int i=0;i<5;i++)B(252,923+i*62,433,2311-i*118,62,203,Tone(pinewood,-i*6));
        B(2885,923,210,319,182,366,iron);
        B(2942,1105,305,179,131,151,machine);
        B(2811,1236,349,412,39,53,brass);
    }
    void MillWear(){
        Anchor("mill-dust");
        // Chips on the offcut side. Keep them out of the carriage track.
        for(int j=0;j<15;j++)for(int i=0;i<22;i++){
            int x=3030+i*171+random.Next(51),z=2871+j*81+random.Next(19);
            if(random.Next(14)<Math.Abs(j-10)+Math.Abs(i-13)/2)continue;
            if(x<6590)B(x,0,z,random.Next(42,117),random.Next(3,12),random.Next(12,54),Tone(sap,random.Next(-53,12)));
        }
        foreach(int z in new[]{7060,8875})for(int i=0;i<32;i++){
            int x=-5721+i*917;
            B(x,0,z+random.Next(28),random.Next(346,888),3,random.Next(38,74),Tone(0x63493a,random.Next(-7,8)));
        }
        var feet=Parts.Where(p=>p.Group!="mill-floor" && p.Y==0).ToArray();
        Parts.RemoveAll(p=>p.Group=="mill-floor" && p.Y==-1 && feet.Any(b=>
            p.X<b.X+b.W && p.X+p.W>b.X && p.Z<b.Z+b.D && p.Z+p.D>b.Z));
    }
    void BoardStack(int x,int z,int rows){
        foreach(int s in new[]{208,3060})B(x+s,0,z,249,170,1478,dark);
        for(int j=0;j<rows;j++){
            int y=170+j*107;
            foreach(int a in new[]{241,1578,3070})B(x+a,y,z+4,88,35,1470,walnut);
            for(int i=0;i<6;i++){
                int start=x+random.Next(0,61);
                uint c=Tone(sap,random.Next(-32,18));
                B(start,y+35,z+12+i*243,3470,72,237,c);
                B(start-3,y+44,z+28+i*243,3,46,193,Tone(c,-17));
                if(i==5)B(start+random.Next(114,1814),y+64,z+1464,937,8,3,Tone(c,-34));
            }
        }
    }
}
