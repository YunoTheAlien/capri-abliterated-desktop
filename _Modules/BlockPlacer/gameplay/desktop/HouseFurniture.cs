namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // All members use the same floor datum. One metre of space is reserved
    // per grid square. The actual depth of a worktop is only 650 mm.
    internal KyotoKitchen Item(string kind,int site=0){
        var item=Blank();
        item.Anchor(kind);
        void Use(string tag,int x,int y,int z){
            foreach(var p in Parts.Where(p=>p.Group==tag))
                item.B(p.X+x,p.Y+y,p.Z+z,p.W,p.H,p.D,p.Paint,p.Form);
        }
        switch(kind){
            case "neoni-starter-refrigerator":Use("Fridge",site==720?-4249:-4302,0,-97);break;
            case "neoni-starter-stove":
                Use("Oven",site==719?-3475:-3352,0,-71);Use("Kettle",site==719?-3475:-3352,0,-71);
                break;
            case "neoni-pantry-cabinet":
                if(site==718){
                    item.Cabinet(0,99,1000,3);item.B(0,850,99,1000,50,650,stone);
                    Use("Bottles",-2825,0,-30);
                }else if(site==914){
                    item.Cabinet(0,95,1000,0);item.B(0,850,95,1000,50,650,stone);
                }else Use("Larder",-5023,0,-74);
                break;
            case "neoni-low-bookshelf":
                if(site is 1614 or 1616)item.LowLibrary(site==1614);
                else foreach(var p in Parts.Where(p=>p.Group is "Tea chest" or "Plant"))
                    item.B(4890-p.Z-p.D,p.Y,p.X-88,p.D,p.H,p.W,p.Paint,p.Form);
                break;
            case "neoni-trailing-houseplant":case "neoni-porch-planter":
                item.Greenery(kind=="neoni-porch-planter");break;
            case "neoni-dining-set":
                foreach(string key in new[]{"Dining","Runner","Tea","Seat north","Seat south"})Use(key,-1870,0,-1985);
                break;
            case "neoni-dining-chair":Use("Seat north",-2380,0,-1800);break;
            case "neoni-office-chair":
                item.B(204,441,218,592,93,561,teal,2);
                item.B(430,102,422,120,339,95,iron);
                item.B(235,112,443,514,41,66,steel);
                item.B(467,111,237,63,43,527,iron);
                foreach(int x in new[]{205,699})item.B(x,0,424,80,112,94,ink,2);
                foreach(int z in new[]{193,706})item.B(454,0,z,93,112,92,ink,2);
                item.B(446,372,160,112,541,58,iron);
                item.B(233,583,170,534,475,119,indigo,2);
                item.B(272,713,289,456,36,13,teal);break;
            case "neoni-bathroom-bin":case "neoni-kitchen-bin":
                item.B(324,0,286,352,417,352,patina,2);item.B(315,417,276,370,34,372,brass,2);
                item.B(462,451,415,80,41,55,dark,2);item.B(438,21,638,120,37,72,iron);break;
            case "neoni-corner-counter":
                item.B(95,0,99,650,850,646,dark);
                item.Cabinet(745,99,1255,3);
                item.B(95,850,99,1905,50,650,stone);
                item.Anchor(kind,0,0,2000,1);
                item.Cabinet(0,95,1251,0);item.B(0,850,95,1251,50,650,stone);
                item.Anchor(kind);
                if(site==714){Use("Rice crock",-115,0,-482);Use("Rice scoop",67,0,-329);}
                break;
            case "neoni-counter":case "neoni-straight-counter":case "neoni-sink-counter":
                int n=kind=="neoni-counter"?1:2;
                bool wash=kind=="neoni-sink-counter" || site==716 || site==11119;
                for(int j=0;j<n;j++)item.Cabinet(j*1000,99,1000,wash && j==0?0:3);
                if(!wash)item.B(0,850,99,n*1000,50,650,stone);
                else{
                    item.Parts.RemoveAll(p=>p.X==0 && p.Y==94);
                    item.B(0,94,99,996,617,557,dark);
                    item.B(0,850,99,160,50,650,stone);item.B(840,850,99,1160,50,650,stone);
                    item.B(160,850,99,680,50,113,stone);item.B(160,850,645,680,50,104,stone);
                    foreach(var p in Parts.Where(p=>p.Group=="Sink" && p.X>=1440))
                        item.B(p.X-1280,p.Y,p.Z-88,p.W,p.H,p.D,p.Paint,p.Form);
                    for(int j=0;j<6;j++)item.B(891+52*j,900,229,11,6,351,steel);
                    Use("Chopping board",-1140,0,-87);
                }
                break;
            case "neoni-desk":case "neoni-coffee-table":case "neoni-bedside-table":
                item.Table(kind);
                if(kind=="neoni-desk" && site>0)item.Monitor();
                if(kind=="neoni-coffee-table" && site>0){
                    item.B(772,438,348,451,30,293,walnut,2);
                    item.Jar(908,468,498,85,132,teal);item.Jar(1121,468,533,57,77,cream);
                }
                if(site==1316){
                    for(int i=0;i<item.Parts.Count;i++){
                        var p=item.Parts[i];
                        item.Parts[i]=p with {Z=p.Z+176};
                    }
                    item.B(403,438,341,112,6,566,indigo);
                    foreach(int a in new[]{421,489})item.B(a,444,345,6,3,552,gold);
                }
                break;
            case "neoni-television-west":case "neoni-television-south":
                if(site==1320){
                    item.B(564,891,33,872,410,46,iron);
                    item.B(323,748,79,1354,787,79,ink,2);
                    item.B(354,782,158,1292,719,15,0x26343c);
                    for(int j=0;j<6;j++)item.B(392+j*57,1011+j*53,173,55,188,3,Tone(0x354a51,-j*3));
                    item.B(1435,759,158,24,11,3,copper);
                    item.B(183,547,44,1634,49,170,walnut);
                    foreach(int a in new[]{279,1664})item.B(a,467,33,57,80,133,iron);
                    break;
                }
                item.Cabinet(215,155,1570,3);
                item.Parts.RemoveAll(p=>p.Y>473);
                for(int i=0;i<item.Parts.Count;i++){
                    var p=item.Parts[i];
                    if(p.H>500)item.Parts[i]=p with {H=403};
                }
                item.B(191,497,151,1618,43,649,walnut);
                item.B(693,540,295,614,46,320,ink,2);item.B(937,586,365,126,162,88,iron);
                item.B(323,748,319,1354,787,94,ink,2);item.B(354,782,413,1292,719,15,0x26343c);
                for(int j=0;j<6;j++)item.B(392+j*57,1011+j*53,428,55,188,3,Tone(0x354a51,-j*3));
                item.B(1435,759,413,24,11,3,copper);break;
            case "neoni-corner-sofa":
                item.Settle(0,2,0,false,false,77);
                item.Anchor(kind,0,0,2000,1);item.Settle(0,1,0,true,false);break;
            case "neoni-three-seat-sofa":item.Settle(0,3,0,site!=1216,true);break;
            case "neoni-armchair":item.ReadingChair();break;
            case "neoni-chaise":item.Chaise();break;
            case "neoni-side-lamp":item.ReadingLight();break;
            case "neoni-queen-bed":case "neoni-single-bed":item.Futon(kind=="neoni-single-bed"?900:1640);break;
            case "neoni-bathtub":case "neoni-toilet":case "neoni-bathroom-vanity":
            case "neoni-washing-machine":case "neoni-clothes-dryer":item.Washroom(kind);break;
            case "neoni-3d-printer":case "neoni-soldering-station":case "neoni-craft-workbench":case "fueled-smithy":
                item.Studio(kind);break;
            case "neoni-sink":
                foreach(var p in Parts.Where(p=>p.Group=="Sink" && p.X>=1440 && p.Y>=900))
                    item.B(p.X-1280,p.Y-900,p.Z-88,p.W,p.H,p.D,p.Paint,p.Form);
                item.B(160,0,212,680,23,433,steel);item.B(185,23,237,630,6,383,iron);
                item.B(208,29,249,584,3,357,0x566767);break;
            case "neoni-monitor":item.Monitor(0);break;
            default:throw new ArgumentException(kind);
        }
        item.Fitted(site);
        return item;
    }
    void Settle(int x,int n,int z,bool left,bool right,int inset=0){
        int a=x+(left?76:inset),b=x+1000*n-(right?76:0);
        B(a+19,0,z+142,b-a-38,141,671,dark);
        B(a,141,z+105,b-a,184,760,teal);
        B(a,325,z+105,b-a,512,186,indigo,2);
        for(int i=0;i<n;i++){
            int lo=i==0?a:x+i*1000,hi=i==n-1?b:x+i*1000+1000;
            B(lo+4,325,z+291,hi-lo-8,121,559,Tone(indigo,10+i*3),2);
            B(lo+13,453,z+291,hi-lo-26,343,74,Tone(indigo,17-i*5),2);
            B(lo+33,778,z+365,hi-lo-66,6,5,0x977758);
            B(lo+9,384,z+850,hi-lo-18,9,5,0x516c80);
            for(int j=0;j<3;j++)B(lo+(hi-lo)*(j+1)/4,628,z+365,18,18,5,teal,2);
        }
        foreach(int side in new[]{left?a:-1,right?b-93:-1})if(side>=0){
            B(side,446,z+372,93,156,497,walnut);B(side-5,602,z+365,103,34,504,cedar,2);
        }
    }
    void Table(string kind){
        int h=kind=="neoni-desk"?750:kind=="neoni-coffee-table"?438:595;
        int w=kind=="neoni-desk"?1680:kind=="neoni-coffee-table"?1280:562;
        int x=w==562?219:1000-w/2;
        foreach(int a in new[]{x+48,x+w-110})foreach(int z in new[]{177,677})B(a,0,z,62,h-51,62,walnut);
        B(x+15,h-51,129,w-30,15,650,dark);
        for(int i=0;i<4;i++)B(x,h-36,122+i*166,w,36,164,Tone(cedar,i*6));
        if(w==562){
            B(x+35,163,166,w-70,345,574,walnut);B(x+50,218,740,w-100,264,25,cedar);
            B(444,370,765,112,20,24,brass);
            B(366,h,291,268,32,225,dark,2);B(484,h+32,397,32,284,31,brass);
            B(341,h+316,259,318,193,307,cream,2);B(334,h+509,256,332,21,313,walnut);
        }
    }
    void Monitor(int y=750){
        int x=y==0?500:1000;
        B(x-178,y,243,356,27,185,iron);B(x-38,y+27,276,76,150,46,steel);
        B(x-342,y+177,246,684,403,76,ink,2);B(x-319,y+197,322,638,361,9,teal);
        for(int j=0;j<6;j++)B(x-270,y+466-j*39,331,327-j*39,11,4,j%2==0?patina:tile);
        B(x-222,y,524,444,23,144,iron,2);
        for(int j=0;j<4;j++)B(x-203,y+23,533+j*33,404,5,17,ink);
    }
}
