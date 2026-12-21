namespace BlockPlacer.Workshop;

// Finished examples of six distinct addresses. The movable cottage rooms
// still start empty in DivePlanning.BuildCottage.
internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen Cottage(int area){
        var q=Blank();
        var source=Blank();
        source.Kitchen();source.Dining();
        q.StreetFrame(14000,12000,5000,3600,area switch{
            10=>0x815036,12=>0x875c3a,13=>0x775337,14=>0x89553a,15=>0x74503c,_=>0x855638},false);
        q.CottageRooms(area,source);
        q.CottageSitting(area,source);
        q.CottagePorch(area);
        q.CottageEaves(area);
        q.CleanBoards();
        return q;
    }
    void CottageRooms(int area,KyotoKitchen kit){
        foreach(var (x,group) in new[]{(5786,"office-west"),(9040,"bath-screen")}){
            ShopPost(group,x,5000);
            ShopBay(group,x,0,3,5000);
            Anchor(group,x,0,0);B(-94,1,58,188,2969,42,bark);
        }
        ServiceDoor(5886,8940,5000);ServiceDoor(9140,13900,5000);
        // Return at the outer wall. The stove, refrigerator and pantry
        // have 6 and 13 mm clearances between their cases.
        InstallFittings(kit,-72,-68,p=>p.Group switch{
            "Bench" or "Return" or "Soapstone" or "Sink" or "Chopping board" or "Bottles" or "Oven" or "Kettle" or "Tenugui"=>p.Group,
            "Hood" or "Spice rail" or "Sill"=>"north","Crockery"=>"west",_=>null});
        InstallFittings(kit,-267,-68,p=>p.Group=="Fridge"?"Fridge":null);
        InstallFittings(kit,-330,-68,p=>p.Group=="Larder"?"Larder":null);
        Anchor("west");
        foreach(int y in new[]{1420,1800})B(58,y+2,686,42,39,1536,walnut);
        Anchor("north");
        B(882,989,21,572,46,229,cedar);B(2764,1431,23,523,31,93,walnut);
        Anchor("bath",5915,0,21);Washroom("neoni-bathtub");
        Anchor("wc",7865,0,36);Washroom("neoni-toilet");
        Anchor("laundry",5769,0,4326,1);Washroom("neoni-washing-machine");
        Anchor("wash",5782,0,2950,1);Washroom("neoni-bathroom-vanity");
        // Keep the back wall clear for a two metre mattress and bedside
        // lighting. A desk or a low tansu occupies the opposite wall.
        bool single=area==16;
        int cx=area switch{12=>11095,14=>11931,_=>11417};
        Anchor(single?"bed:161217":area==10?"bed:101417":"bed",cx-(single?500:1000),0,46);
        Futon(single?900:1640);
        Anchor("lamp",cx-(single?1195:1660),0,24);Table("neoni-bedside-table");
        if(!single){Anchor("second-lamp",cx+663,0,24);Table("neoni-bedside-table");}
        if(area is 12 or 15 or 10){
            // Desk faces the bed. The seat faces the desk.
            Anchor("writing",11739,0,4925,2);Table("neoni-desk");
            Chair("writing-seat",10739,3742,2);
        }else{
            Anchor("library",11464,0,4976,2);LowLibrary(false);
        }
        Anchor("bedside-mat",cx,0,2690);
        B(-1210,0,-313,2420,12,626,patina);
        for(int i=0;i<2;i++)foreach(int a in new[]{-1174,1114})B(a+i*31,12,-297,11,3,594,cream);
    }
    void CottageSitting(int area,KyotoKitchen kit){
        // Place each piece using its native authored anchor, then rotate
        // the whole fitting including loose attachments.
        void Put(string kind,int x,int z,int turn,int site=0){
            Anchor(kind,x,0,z,turn);
            foreach(var p in kit.Item("neoni-"+kind,site).Parts)
                B(p.X,p.Y,p.Z,p.W,p.H,p.D,p.Paint,p.Form);
        }
        bool byWall=area is 10 or 13 or 15;
        int shift=byWall?0:326;
        InstallFittings(kit,shift-75,540,p=>p.Group is "Dining" or "Seat north" or "Seat south" or "Seat east" or "Seat west" or "Runner" or "Tea"?p.Group:null);
        if(area==13)Put("armchair",13752,3721,2);
        Anchor("woven",9296,0,8357);
        B(0,-2,0,3470,13,2322,0x73503a);
        for(int j=0;j<12;j++)B(7,11,7+192*j,3456,3,186,Tone(0x9a7048,j%3*5));
        foreach(int a in new[]{50,3273})for(int j=0;j<3;j++)B(a+j*46,14,13,26,3,2296,j==1?cream:indigo);
        if(area==16){
            Put("armchair",13890,9054,3);
            Put("armchair",13890,10533,3);
            Put("coffee-table",11800,9114,3,1);
            Anchor("mill-books:161222",11100,0,11995,2);LowLibrary(false);
        }else if(byWall){
            Put(area==15?"three-seat-sofa":"chaise",13920,8500,3);
            Put("coffee-table",11851,8549,3,1);
            Anchor("books",11094,0,11995,2);LowLibrary(false);
        }else{
            Put(area==12?"three-seat-sofa":"chaise",12692,11903,2);
            Put("coffee-table",area==12?12260:11996,9722,2,1);
            Anchor("books",13980,0,8332,3);LowLibrary(false);
        }
        if(area==10){
            // Clover serves seeds by the entrance, away from the stove.
            Anchor("seed-desk:101320",3645,0,10667,1);
            Cabinet(0,0,1315,3);B(0,850,0,1315,42,642,honey);
            for(int j=0;j<6;j++){
                int a=62+j*203;
                B(a,892,186,171,236,117,Tone(bark,j*6));
                B(a+3,935,303,165,163,12,ivory);
                B(a+72,971,315,31,97,8,leaf);
                B(a+40,1026,323,97,43,6,j%2==0?copper:gold);
            }
            Anchor("pots",153,0,10982,1);
            Cabinet(0,0,1920,3);B(0,850,0,1920,42,642,walnut);
            for(int i=0;i<5;i++){
                int a=156+i*386;
                B(a-121,892,188,242,216,256,copper,2);
                B(a-126,1108,181,252,43,270,0xba6742,2);
                for(int j=0;j<3;j++){
                    int h=248+(i+j)%4*93;
                    B(a-87+j*75,1151,230+j*41,38,h,38,leaf);
                    B(a-116+j*75,1151+h,199+j*41,99,82,92,Tone(j==0?gold:rust,i*7),2);
                }
            }
            StreetPlant(584,8367);StreetPlant(1649,11445);StreetPlant(2660,11448);
            Put("armchair",2327,10453,2);
        }else if(area==12 || area==15){
            Put("desk",3285,11983,2,1);Put("office-chair",2771,11154,2);
            Anchor("books",128,0,10772,1);LowLibrary(false);
            if(area==15)Put("armchair",4249,8773,3);
            StreetPlant(481,11542);StreetPlant(3602,11519);
        }else if(area==16){
            Anchor("mill-counter:161517",134,0,10804,1);
            Cabinet(0,0,1000,3);Cabinet(1000,0,1000,0);
            B(0,850,0,2000,51,648,stone);
            for(int i=0;i<5;i++)Jar(221+316*i,901,213,111,248+37*i,patina);
            Anchor("mill-stock",1556,0,11843,2);
            for(int i=0;i<3;i++){
                int x=-2107+i*717;
                B(x,0,0,672,481,712,cedar);
                for(int j=0;j<6;j++)B(x+3,12+j*77,712,666,69,26,Tone(honey,3*j));
                B(x+89,481,93,493,134,488,cream,2);
                B(x+129,615,139,417,110,378,ivory,2);
            }
        }else{
            Put("armchair",1248,10015,1);
            Put("armchair",4224,9010,3);
            Put("coffee-table",2454,10575,1,1);
            Anchor("library",3801,0,11973,2);LowLibrary(false);
            StreetPlant(512,11444);
            if(area==14){Anchor("library",115,0,11211,1);LowLibrary(false);}
        }
    }
    void CottagePorch(int area){
        uint tone=area switch{10=>0x4a653b,12=>0x455061,13=>0x8e4428,14=>0x867038,15=>0x6a3649,_=>0x385758};
        Anchor("south",7000,0,12000);
        // Open sliding lattice doors parked over the two side panels.
        foreach(int s in new[]{-1,1}){
            int a=s<0?-3514:1876;
            B(a,21,124,1638,2214,51,Tone(tone,-13));
            for(int j=0;j<21;j++)B(a+17+j*77,23,175,41,2207,21,Tone(cedar,j%5*4-18));
            foreach(int h in new[]{95,890,2102})B(a+3,h,196,1631,77,29,bark);
            B(a+(s<0?1518:85),957,225,39,302,31,brass);
        }
        B(-3670,2250,100,7340,84,164,dark);
        B(-3668,0,100,7336,21,154,bark);
        foreach(int a in new[]{-712,641})B(a,2468,56,71,308,64,bark);
        B(-982,2448,120,1964,394,92,walnut);
        B(-963,2465,212,1926,356,18,tone);
        for(int i=0;i<5;i++){
            int x=-176+84*i;
            B(x,2535+Math.Abs(2-i)*32,230,72,140,11,cream);
        }
        int boxes=area==10?4:area==16?1:area-11;
        for(int k=0;k<boxes;k++){
            int x=k%2==0?1137+k*550:13010-k*501;
            StreetPlant(x,12507);
        }
        Anchor("threshold",7000,0,12513);
        B(-1420,0,0,2840,17,731,tone);
        for(int i=0;i<3;i++)foreach(int a in new[]{-1398,1286})B(a+i*31,17,6,14,3,717,cream);
    }
    void CottageEaves(int area){
        int weather=area switch{10=>-4,12=>-14,13=>8,14=>-9,15=>3,_=>-17};
        for(int i=0;i<Parts.Count;i++){
            var p=Parts[i];
            if(p.Group=="kawara" && p.Paint!=walnut)Parts[i]=p with{Paint=Tone(p.Paint,weather)};
        }
        // Keep the entry clear by mounting short lean-tos over the side
        // windows. A lattice over the seed boxes marks the garden keeper.
        int left=area is 10 or 12 or 16?104:9480;
        int w=area==15?3615:4320;
        Anchor("south",left,0,12000);
        foreach(int u in new[]{175,w-253}){
            B(u,1956,73,87,374,125,walnut);
            B(u+1,2330,107,85,97,1203,bark);
            for(int j=0;j<6;j++)B(u+9,2046+j*41,198+j*99,67,284-j*41,99,walnut);
        }
        B(45,2427,170,w-90,95,1128,cedar);
        for(int i=0;i<6;i++){
            int y=2522+(5-i)*45;
            B(0,2522,169+i*224,w,y-2522+43,224,0x41403c);
            for(int j=0;j<w-103;j+=197)B(j+24,y+43,169+i*224,56,28,224,0x5a5950,2);
        }
        if(area is 10 or 14){
            foreach(int a in new[]{144,w-214})B(a,0,1104,71,2330,82,cedar);
            B(124,157,1090,w-220,72,108,walnut);
            B(124,1594,1090,w-220,71,108,walnut);
            for(int a=282;a<w-240;a+=146){
                B(a,229,1110,32,1365,39,cedar);
                int h=random.Next(1,10);
                for(int i=0;i<h;i++){
                    B(a-12,305+i*128,1149,71,87,53,Tone(leaf,random.Next(-17,23)),2);
                    if(i%3==1)B(a+8,338+i*128,1202,41,45,32,area==10?0xd67d42u:0x9879adu,2);
                }
            }
        }
    }
}
