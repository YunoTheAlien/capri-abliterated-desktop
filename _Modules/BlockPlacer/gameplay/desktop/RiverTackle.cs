namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen TackleShop(){
        var q=Blank();
        q.RiverHouse();
        q.RodRack(197,7310,1);
        q.RodRack(8816,3130,3);
        q.Lures(5020,149,0);
        q.Lures(8816,5520,3);
        q.ReelCounter();
        q.RepairTable();
        q.StreetPlant(6215,8488);
        q.StreetPlant(336,8552);
        var feet=q.Parts.Where(p=>p.Group!="river-ground" && p.Y==0).ToArray();
        q.Parts.RemoveAll(p=>p.Group=="river-ground" && p.Y==-1 && feet.Any(b=>
            p.X<b.X+b.W && p.X+p.W>b.X && p.Z<b.Z+b.D && p.Z+p.D>b.Z));
        return q;
    }
    void RiverHouse(){
        Anchor("river-ground");
        B(-1000,-142,-1000,11000,96,11000,stone);
        for(int x=-1000;x<10000;x+=1000)for(int z=-1000;z<10000;z+=1000){
            bool outside=x<0 || x>=9000 || z<0 || z>=8000;
            if(outside){
                for(int k=0;k<2;k++)B(x+1,-46,z+1+k*500,998,46,498,Tone(0x88705b,random.Next(-9,10)));
            }else{
                for(int i=0;i<5;i++){
                    uint c=Tone(0x865636,random.Next(-9,11));
                    B(x+1+i*200,-46,z+1,198,46,998,c);
                    B(x+76+i*200,-1,z+random.Next(26,370),7,2,random.Next(159,587),Tone(c,9));
                }
            }
        }
        int[] xs=[0,2780,6220,9000];
        foreach(int a in xs){
            ShopPost("south",a,8000);ShopPost("north",a,0);
        }
        for(int j=0;j<3;j++){
            ShopBay("south",xs[j+1],8000,2,xs[j+1]-xs[j],j==1,true);
            ShopBay("north",xs[j],0,0,xs[j+1]-xs[j],false,j==0);
        }
        foreach(var (x,name) in new[]{(0,"west"),(9000,"east")}){
            ShopPost(name,x,3000);
            ShopBay(name,x,x==0?3000:0,x==0?1:3,3000,false,true);
            ShopBay(name,x,x==0?8000:3000,x==0?1:3,5000);
        }
        // A screened repair bay. Leave the east end open to carry long rods.
        ShopPost("divider",3370,3000);
        ShopBay("divider",0,3000,0,3370);
        Roof(-100,2980,-100,9200,8200,567,967);
        Anchor("south",4500,0,8000);
        foreach(int s in new[]{-1720,1720})B(s-41,2390,100,82,74,451,bark);
        B(-1880,2401,551,3760,43,54,brass,2);
        for(int j=0;j<6;j++){
            int a=-1652+j*554;
            B(a,2032,565,532,369,27,Tone(indigo,3*j));
            B(a+5,2048,592,522,16,7,cream);
            for(int k=0;k<7;k++){
                int r=78-19*Math.Abs(k-3);
                B(a+146+41*k,2212-r,592,41,r*2,9,cream);
            }
            B(a+370,2221,601,14,14,6,ink);
            for(int k=0;k<4;k++)B(a+58+k*22,2135+13*k,592,22,154-26*k,8,cream);
        }
        // Two mooring lamps either side of the sliding front.
        foreach(int dx in new[]{-1720,1720}){
            B(dx-54,2100,100,108,63,298,iron);
            B(dx-19,1956,320,38,144,39,brass);
            B(dx-153,1893,186,306,63,305,patina);
            B(dx-111,1573,226,222,320,223,0xf0bd62,2);
            foreach(int a in new[]{-96,79})B(dx+a,1574,449,17,318,15,iron);
            B(dx-128,1519,211,256,54,254,iron);
        }
        // A low, drained boot step outside the sliding screen.
        Anchor("mat",3050,0,8220);
        for(int j=0;j<2;j++)B(26,0,67+j*607,2840,29,84,walnut);
        for(int j=0;j<26;j++)B(5+111*j,29,12,100,23,796,Tone(cedar,random.Next(-16,16)));
    }
    void RodRack(int x,int z,int turn){
        Anchor("rod-rack",x,0,z,turn);
        foreach(int a in new[]{0,2290}){
            B(a,0,0,72,1504,129,walnut);
            B(a+2,0,129,68,94,424,cedar);
        }
        B(72,21,1,2218,126,484,cedar);
        B(72,1287,49,2218,87,158,walnut);
        B(74,1320,207,2214,33,27,brass);
        for(int i=0;i<12;i++){
            int a=168+i*183,h=1832+random.Next(595);
            uint color=(i%4) switch{0=>copper,1=>indigo,2=>teal,_=>soot};
            B(a-44,147,197,88,53,84,ink,2);
            B(a-28,200,210,56,376,57,honey,2);
            B(a-24,576,214,48,128,48,ink);
            B(a-24,704,215,48,133,46,honey,2);
            B(a-14,837,224,28,590,29,color);
            B(a-8,1427,230,16,h-1427,16,soot);
            B(a-34,638,262,68,29,99,iron);
            B(a-57,552,361,114,138,93,color,2);
            B(a-37,690,374,74,51,71,steel,2);
            B(a-43,741,368,86,18,84,brass,2);
            B(a+57,601,390,33,25,28,steel);
            B(a+90,591,391,17,76,25,ink);
            for(int k=0;k<4;k++){
                int b=936+k*(h-1006)/3;
                B(a-16,b,221,32,16,36,brass);
                B(a-7,b+2,257,14,12,24,steel);
            }
        }
    }
    void Lures(int x,int z,int turn){
        Anchor("tackle-board",x,0,z,turn);
        foreach(int a in new[]{0,2263})B(a,0,0,60,2012,385,walnut);
        B(60,41,19,2203,494,362,teal);
        B(60,535,5,2203,55,436,cedar);
        B(60,590,27,2203,1411,51,0x474643);
        for(int j=0;j<17;j++)B(97+j*132,593,78,8,1393,6,steel);
        for(int i=0;i<11;i++)B(62,640+i*129,84,2199,8,6,steel);
        for(int i=0;i<11;i++)for(int j=0;j<5;j++){
            int a=97+i*195,b=650+j*264;
            uint c=((i+j)%4) switch{0=>rust,1=>teal,2=>honey,_=>indigo};
            B(a+72,b+199,76,18,18,130,steel);
            B(a,b,150,163,201,34,cream);
            B(a+1,b+147,184,161,52,9,c);
            B(a+39,b+37,184,32,101,19,c,2);
            B(a+89,b+42,184,26,84,16,Tone(c,29),2);
            B(a+49,b+108,203,10,11,4,ink);
            B(a+90,b+28,184,35,14,9,iron);
        }
        B(-4,2012,-3,2331,66,439,cedar);
        for(int i=0;i<4;i++){
            int a=87+i*541;
            B(a,117,381,496,347,28,Tone(patina,i*5));
            B(a+149,349,409,191,26,37,brass);
        }
    }
}
