namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen OrchardKitchen(){
        var q=Blank();q.StreetFrame(12000,11000,5000,3600,0x925838,true);
        q.PreserveRoom();
        q.TeaPair(2415,9550,201517);
        q.TeaPair(9324,9550,201522);
        q.Anchor("barrel:201522",11134,0,9748);
        q.CooperedCask();
        q.VegStand(201222,11812,2110,3,2);
        q.StockShelf(201220,6213,158,0);
        q.StreetPlant(397,10388);q.StreetPlant(11284,10421);
        q.StreetPlant(3621,11513);q.StreetPlant(8377,11513);
        q.Anchor("south",6000,0,11000);
        foreach(int a in new[]{-1800,1800}){
            q.B(a-53,2351,100,106,132,714,dark);
            q.B(a-24,1837,670,48,514,41,iron);
            q.B(a-164,1646,512,328,325,348,0xd3672e,2);
            q.B(a-19,1971,580,38,106,77,bark);
            q.B(a+19,2022,595,139,38,58,leaf,2);
        }
        q.CleanBoards();return q;
    }
    void PreserveRoom(){
        var run=Blank();run.Kitchen();
        InstallFittings(run,-72,-68,p=>p.Group switch{
            "Tea chest" or "Plant" or "Mat" or "Fridge" or "Larder"=>null,
            "Crockery"=>"west","Hood" or "Spice rail" or "Sill"=>"north",
            _=>"orchard-"+p.Group});
        InstallFittings(run,-267,-68,p=>p.Group=="Fridge"?"cold":null);
        InstallFittings(run,-330,-68,p=>p.Group=="Larder"?"storage":null);
        Anchor("west");
        foreach(int y in new[]{1420,1800})B(58,y+2,686,42,39,1536,walnut);
        Anchor("north");B(882,989,21,572,46,229,cedar);B(2764,1431,23,523,31,93,walnut);
        foreach(int x in new[]{1522,8094}){
            Anchor("jam-table",x,0,2851);
            foreach(int a in new[]{52,2364})foreach(int b in new[]{42,743}){
                B(a,0,b,73,94,73,iron,2);
                B(a+11,94,b+9,51,751,55,steel);
            }
            B(110,224,93,2262,41,643,steel);
            B(0,845,0,2490,57,864,0xabab9d);
            for(int j=0;j<4;j++){
                B(194+j*504,265,158,469,221,432,Tone(cedar,5*j));
                B(214+j*504,336,590,422,66,15,honey);
            }
            B(71,902,124,883,51,551,honey);
            for(int j=0;j<6;j++)B(105+131*j,953,219+j%2*32,121,134,126,j%2==0?copper:0xb4b557,2);
            for(int i=0;i<5;i++)for(int j=0;j<3;j++)
                Jar(1161+i*267,902,156+j*234,97,161,i%2==0?0xaf552au:0x923439u);
        }
        Anchor("divider");
        foreach(int a in new[]{106,7784}){
            B(a,0,4884,4110,867,195,walnut);
            B(a-4,867,4811,4118,79,350,birch);
            for(int i=0;i<25;i++)B(a+22+i*162,85,5079,139,751,14,Tone(cedar,random.Next(-13,12)));
            for(int j=0;j<12;j++)Jar(a+185+j*334,946,4982,95,178,j%2==0?copper:0x965243u);
        }
        // Accessible fruit shelves face the public aisle.
        VegStand(201217,192,6889,1,2);
        VegStand(201218,11808,5369,3,0);
    }
    void CooperedCask(){
        B(-355,0,-324,710,139,648,dark);
        for(int i=0;i<19;i++){
            int t=Math.Min(i,18-i),r=348+11*t;
            uint c=i is 1 or 5 or 13 or 17?iron:Tone(cedar,2*t);
            B(-r,139+i*49,-r,2*r,49,2*r,c,2);
        }
        B(-333,1070,-332,666,34,664,birch,2);
        B(-35,1104,-29,70,56,58,walnut);
        B(-36,469,389,72,68,215,brass);
        B(-31,402,551,62,67,53,brass);
        B(-19,537,507,38,74,31,iron);
        B(-75,611,496,150,37,53,bark);
    }
}
