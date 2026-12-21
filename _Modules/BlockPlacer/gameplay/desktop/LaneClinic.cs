namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    const uint birch=0xc69765,linen=0xece2c4,eucalyptus=0x496963;
    internal static KyotoKitchen Clinic(){
        var q=Blank();
        q.StreetFrame(12000,12000,5500,3600,0x96765b,true,false);
        q.ShopPost("office-west",6000,5500);
        q.ShopBay("office-west",6000,0,3,5500);
        q.Anchor("office-west",6000,0,0);q.B(-94,1,58,188,2969,42,bark);
        q.ServiceDoor(100,5900,5500);
        q.ServiceDoor(6100,11900,5500);
        q.ExamRoom(0,111417,111418);
        q.ExamRoom(6000,111422,111423);
        q.Reception();
        q.StreetPlant(497,11409);q.StreetPlant(11724,11406);
        q.StreetPlant(3662,12526);q.StreetPlant(8430,12536);
        q.CleanBoards();
        return q;
    }
    // Reorient a finished plan together with its fixtures, plate, roof and
    // collision. Relative furniture facing never depends on the camera.
    internal KyotoKitchen NorthFacing(int width,int depth){
        var q=Blank();
        q.Lift=Lift;
        foreach(var p in Parts){
            string g=p.Group switch{"east"=>"west","west"=>"east","south"=>"north","north"=>"south",_=>p.Group};
            q.Parts.Add(p with{X=width-p.X-p.W,Z=depth-p.Z-p.D,Group=g});
        }
        return q;
    }
    void ExamRoom(int start,int bed,int cabinet){
        Anchor("examination:"+bed,start+824,0,1450);
        foreach(int x in new[]{54,630})foreach(int z in new[]{95,1772}){
            B(x,0,z,73,87,106,ink,2);
            B(x+12,87,z+22,51,413,60,steel);
            B(x+5,119,z+9,65,39,87,iron);
        }
        foreach(int x in new[]{62,637})B(x,353,178,59,66,1616,steel);
        B(0,500,0,760,79,1960,eucalyptus,2);
        B(5,579,4,750,126,1952,0x839d8c,2);
        B(13,705,28,734,14,1878,linen);
        B(108,719,96,543,93,318,cream,2);
        B(9,719,1454,742,44,406,teal,2);
        for(int j=0;j<6;j++)B(42,763,1476+63*j,666,3,11,patina);
        // Step with nonslip treads.
        foreach(int a in new[]{814,1101})foreach(int d in new[]{888,1348})B(a,0,d,32,191,34,iron);
        B(793,191,861,361,33,535,steel);
        for(int j=0;j<8;j++)B(807+j*43,224,875,22,8,510,ink);
        Anchor("medicine:"+cabinet,start+1904,0,151);
        foreach(int i in new[]{0,1,2}){
            int a=i*757;
            B(a+25,0,21,691,76,476,stone);
            B(a,76,0,749,768,568,birch);
            for(int j=0;j<2;j++){
                B(a+6+j*369,92,568,363,735,24,Tone(0xcda775,i*3));
                B(a+311+j*82,574,592,29,147,27,brass);
            }
            B(a,844,0,754,56,613,linen);
            Anchor("north",start+1904,0,151);
            B(a+2,1325,-88,745,729,418,0xac865d);
            for(int j=0;j<2;j++){
                int u=a+11+364*j;
                B(u,1336,330,352,701,37,cream);
                B(u+34,1447,367,282,552,11,eucalyptus);
                for(int k=0;k<3;k++){
                    B(u+41,1470+k*164,378,264,15,5,birch);
                    for(int r=0;r<3;r++){
                        B(u+49+r*81,1485+k*164,378,63,107,6,Tone(j==1?tile:ivory,r*4));
                        B(u+52+r*81,1537+k*164,384,57,21,3,k==2?indigo:teal);
                    }
                }
                B(u+98,1372,367,154,19,26,iron);
            }
            Anchor("medicine:"+cabinet,start+1904,0,151);
        }
        B(9,900,0,2249,121,58,tile);
        B(85,900,107,543,29,445,steel,2);
        B(123,929,136,466,8,381,patina,2);
        B(347,900,68,34,322,32,steel);
        B(347,1222,68,34,34,239,steel);
        Jar(827,900,184,74,175,teal);
        for(int j=0;j<3;j++)B(1546,900+j*106,95,436,106,357,j==0?ivory:tile,2);
        Anchor("consult",start+5850,0,1266,3);
        foreach(int x in new[]{26,1604})foreach(int z in new[]{36,561})B(x,0,z,61,706,61,walnut);
        B(0,706,0,1706,47,674,birch,2);
        B(296,753,105,367,27,239,iron);
        B(464,780,180,48,167,54,steel);
        B(194,947,143,579,381,59,ink);
        B(216,971,202,535,331,9,0x3f635c);
        for(int j=0;j<7;j++)B(251,1004+j*37,211,119+random.Next(270),11,3,0xb4cfb5);
        B(227,753,394,482,24,183,soot);
        for(int i=0;i<13;i++)for(int j=0;j<4;j++)B(238+i*35,777,410+j*41,26,8,27,steel);
        B(936,753,157,535,52,378,teal);B(954,805,168,503,17,348,ivory);
        Chair("consult-seat",start+4610,1740,1);
        Chair("guest-seat",start+3890,2398,1);
        Anchor("trolley",start+275,0,3762);
        foreach(int a in new[]{25,472})foreach(int d in new[]{15,682}){
            B(a,0,d,68,78,68,iron,2);
            B(a+19,78,d+19,30,783,30,steel);
        }
        B(7,170,7,547,53,750,steel);
        B(20,516,16,521,244,732,start==0?patina:0xb59269u);
        for(int j=0;j<2;j++){
            B(541,523+j*117,24,26,111,715,linen);
            B(567,581+j*117,288,24,16,182,iron);
        }
        B(0,861,0,564,37,766,steel);
        for(int j=0;j<3;j++)B(106,223+j*77,74,340,77,341,j%2==0?cream:tile,2);
        if(start==0){
            B(86,898,62,378,78,277,ivory);
            B(114,976,84,305,38,229,teal);
            Jar(153,898,496,78,159,patina);Jar(384,898,534,72,170,cream);
        }else{
            B(96,898,74,336,232,428,linen);
            B(432,927,104,15,175,368,teal);
            for(int j=0;j<3;j++)B(447,945+j*46,139,8,13,145+j*43,ivory);
            B(338,898,563,123,107,154,indigo,2);
        }
        // Wall-mounted observation panel and cuff beside the pillow.
        Anchor(start==0?"west":"office-west",start+63,0,2212,1);
        B(0,909,0,676,483,123,ivory,2);B(46,963,123,423,334,17,ink);
        for(int i=0;i<23;i++){
            int h=(i%8) switch{3=>83,4=>-61,_=>0};
            B(65+17*i,1114+h,140,17,14,6,0x92ba74);
        }
        for(int j=0;j<3;j++)B(503,990+j*89,123,94,52,19,j==0?rust:teal,2);
    }
    void Reception(){
        // Rounded end facing the entry. Staff sit between the return and
        // the wall files, with an open route out beside the hallway.
        Anchor("check-in:111320",3074,0,11332,1);
        B(22,0,62,2252,86,654,walnut,2);
        B(0,86,0,2296,843,735,birch,2);
        B(-26,929,-21,2348,67,796,cream,2);
        for(int j=0;j<22;j++)B(114+j*95,117,735,77,767,14,Tone(0x926140,j%4*3));
        B(331,996,117,484,45,332,teal);
        B(354,1041,164,439,8,246,ivory);
        for(int i=0;i<8;i++)B(387,1049,193+i*25,188+i%3*36,2,7,steel);
        B(1434,996,123,461,27,232,ink);B(1625,1023,213,67,144,64,steel);
        B(1398,1167,235,548,353,49,soot);
        B(1432,1195,229,480,298,6,teal);
        Chair("reception-seat",2447,10641,1);
        Anchor("records",179,0,11121,1);
        B(0,0,0,1971,1734,413,walnut);
        for(int i=0;i<4;i++)for(int j=0;j<6;j++){
            int a=i*484+22,b=j*278+33;
            B(a,b,413,465,258,27,Tone(cedar,random.Next(-10,15)));
            B(a+87,b+103,440,238,71,6,ivory);
            B(a+131,b+42,440,162,21,36,brass);
        }
        foreach(int z in new[]{9002,10422}){
            Anchor("waiting:"+(z==9002?111717:111722),11870,0,z,3);
            foreach(int a in new[]{36,1250})foreach(int b in new[]{31,438})B(a,0,b,62,368,64,walnut);
            B(0,368,0,1360,47,538,birch);
            for(int j=0;j<2;j++){
                int a=8+677*j;
                B(a,415,49,664,63,483,patina,2);
                B(a+314,415,6,37,363,43,walnut);
                B(a+37,673,49,591,207,65,eucalyptus,2);
            }
        }
        // Low reading table parallel to the waiting seats, off the main aisle.
        Anchor("reading",9245,0,9404);
        foreach(int a in new[]{24,517})foreach(int b in new[]{19,1612})B(a,0,b,44,408,44,walnut);
        B(0,408,0,588,53,1684,birch,2);
        B(34,129,36,520,32,1590,cedar);
        for(int i=0;i<3;i++){
            int v=106+i*419;
            B(109,461,v,314,26,244,ivory);
            B(108,487,v-1,316,7,246,i==0?teal:i==1?rust:indigo);
            B(174,494,v+27,188,4,76,cream);
            for(int j=0;j<3;j++)B(207,494,v+133+j*28,148-j*17,5,9,ivory);
        }
        B(114,461,1394,316,107,156,patina);
        B(179,568,1436,184,81,39,ivory);
        Anchor("south",6000,0,12000);
        foreach(int x in new[]{-1760,1840}){
            B(x-124,1392,99,248,881,85,walnut);
            B(x-105,1431,184,210,792,25,cream);
            B(x-34,1974,209,68,181,9,teal);
            foreach(int dx in new[]{-89,34})B(x+dx,2031,209,55,67,9,teal);
            for(int j=0;j<4;j++)B(x-52,1490+j*104,209,104,44,9,indigo);
        }
        B(-2249,2517,127,4498,138,991,0x294b47);
        B(-2227,2458,1090,4454,59,35,brass);
        foreach(int a in new[]{-1800,1800})B(a-57,2273,100,114,244,429,walnut);
    }
}
