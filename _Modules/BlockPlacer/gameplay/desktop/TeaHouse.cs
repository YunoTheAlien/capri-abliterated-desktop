namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen TeaHouse(){
        var q=Blank();
        q.StreetFrame(12000,10000,3500,3600,0x74452c,true);
        q.TeaFront();
        q.TeaKitchen();
        q.TeaBooth(278,4265,81417);
        q.TeaBooth(10240,7035,81422);
        q.TeaPair(1925,8415,81617);
        q.TeaPair(8480,8135,81622);
        q.TeaPair(3520,6942,1);
        q.StreetPlant(364,9465);q.StreetPlant(11537,6716);
        q.StreetPlant(3542,10515);q.StreetPlant(8400,10509);
        q.CleanBoards();
        return q;
    }
    void TeaKitchen(){
        var run=Blank();run.Kitchen();
        string? Work(Part p)=>p.Group switch{
            "Tea chest" or "Plant" or "Mat" or "Fridge" or "Larder"=>null,
            "Crockery"=>"west","Hood" or "Spice rail" or "Sill"=>"north",
            _=>"tea-"+p.Group};
        InstallFittings(run,-72,-68,Work);
        Anchor("west");
        foreach(int y in new[]{1420,1800})B(58,y+2,686,42,39,1536,walnut);
        Anchor("north");
        B(882,989,21,572,46,229,cedar);
        B(2764,1431,23,523,31,93,walnut);
        InstallFittings(run,-267,-68,p=>p.Group=="Fridge"?"tea-fridge":null);
        InstallFittings(run,-330,-68,p=>p.Group=="Larder"?"tea-pantry":null);
        StockShelf(81218,5490,158,0);
        // A low pass and a return leave the eastern aisle open for service.
        Anchor("tea-pass:81320",144,0,2684);
        B(19,0,83,5572,113,707,ink);
        B(4,113,40,5602,763,760,walnut);
        for(int j=0;j<36;j++){
            int x=19+j*155;
            B(x,128,800,150,731,27,Tone(0x85472a,random.Next(-13,14)));
            B(x+93,random.Next(177,265),827,7,random.Next(194,509),3,cedar);
        }
        B(0,876,0,5620,58,905,0xb77d48);
        B(5,891,905,5609,14,9,honey);
        // The pass opens into the kitchen. Menu slats hang above the till.
        Anchor("divider",0,0,3500);
        B(100,934,-38,91,2046,76,walnut);
        B(5581,934,-46,94,2046,92,bark);
        B(191,2171,-55,5390,809,110,0xc1ac87);
        B(191,2040,-71,5390,131,142,walnut);
        for(int i=0;i<9;i++){
            int a=3328+i*241;
            B(a,1886,71,202,458,22,Tone(0xc28e54,random.Next(-9,12)));
            B(a+54,1926,93,94,34,5,rust);
            for(int j=0;j<4;j++)B(a+58,2014+j*74,93,random.Next(46,101),25,6,ink);
        }
        Anchor("tea-till",144,934,2684);
        B(4639,0,223,531,108,447,indigo);
        B(4681,108,491,446,212,123,soot);
        B(4715,145,614,378,128,6,patina);
        for(int j=0;j<5;j++)B(4686+83*j,108,289,71,19,96,cream);
        B(322,0,179,2030,39,464,walnut);
        for(int j=0;j<9;j++)Jar(456+j*216,39,393,90,264-j%3*31,j%2==0?teal:cream);
        for(int k=0;k<3;k++){
            int d=2596+k*540;
            B(d,0,123,511,22,585,walnut);
            for(int j=0;j<3;j++){
                B(d+31+j*154,22,218,137,16,137,ivory,2);
                B(d+55+j*154,38,247,89,82,79,teal,2);
                B(d+67+j*154,120,256,65,3,58,0x837d3a,2);
            }
            B(d+42,22,429,417,17,198,cream);
            for(int j=0;j<4;j++)B(d+62+j*95,39,489,77,47,83,(k+j)%2==0?0xb48a67u:0x9eaf6bu,2);
        }
        // Unisex washroom with a sliding screen and a separate hand basin.
        Anchor("office-west",8900,0,0);B(-100,1,57,200,2978,43,bark);
        ShopPost("office-west",8900,3500);
        ShopBay("office-west",8900,0,3,3500);
        ServiceDoor(9000,11900,3500);
        Anchor("wc",9068,0,29);Washroom("neoni-toilet");
        Anchor("wash",11802,0,684,3);Washroom("neoni-bathroom-vanity");
        Anchor("office-west",8916,0,903,1);
        B(0,642,63,241,62,29,brass);
        B(12,524,92,217,145,134,ivory,2);
        B(0,669,92,241,21,152,steel);
    }
}
