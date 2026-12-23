namespace NeoniWorld;

// Keep the ForestDistrict landmarks and orientations on a wider standalone map.
// Keep the render study independent of live Town saves and simulation assemblies.
record Lot(string Name,int X,int Z,int W,int D,bool North=false,int Tint=0,string? Owner=null){
    public float YardX=>MidX-6;
    public float YardZ=>North?Z+D+2.5f:Z-10.5f;
    public float Side=>North?-1:1;
    public float DoorZ=>North?Z:Z+D;
    public float GateZ=>DoorZ+3.3f*Side;
    public float Half=>W/2f+3.5f;
    public bool Reserved(float x,float z,float r=0){
        if(Owner==null)return Near(x,z,r+2.25f);
        return Abs(x-MidX)<Half+r&&z>(North?GateZ:YardZ-1)-r&&z<(North?YardZ+9:GateZ)+r;
    }
    public float MidX=>X+W*.5f;
    public float MidZ=>Z+D*.5f;
    public bool Near(float x,float z,float r=2)=>Abs(MidX-x)<W*.5f+r&&Abs(MidZ-z)<D*.5f+r;
}
static class District {
    internal const int CherryView=8,KoraView=10;
    public static readonly string[] Views=["Market","Neoni House","Mill","River","East Green","Pine lane","Willow lane","Town map","Cherry","Mines","Kora"];
    // The test map preserves the native household order. Each address has its own rear garden.
    public static readonly Lot[] Lots=[
        new("Cedar mill",0,0,18,10),new("Mulberry joinery",30,3,9,7,false,2),new("Lee’s smithy",-33,1,9,7,false,1),
        new("Lucy’s market",8,25,10,10,false,1),new("River tackle",31,28,9,8),
        new("Vas’s tea house",-34,23,12,10,false,2),new("Anna’s clinic",-38,50,12,12,true,3),
        new("Clover’s garden",34,-32,10,8,false,2,"Clover"),new("Mill cottage",8,-35,10,8,false,3,"Lee"),
        new("Cottage I",-10,50,10,8,true,0,"Vas"),new("Cottage II",10,54,10,8,true,2,"Lucy"),
        new("Cottage III",30,49,10,8,true,1,"Cherry"),new("Cottage IV",-87,24,10,8,true,3,"Anna"),
        new("Town hall",70,-2,14,12),new("Orchard kitchen",96,24,12,11,false,1),
        new("Lantern brewery",75,51,12,12,true,2),new("Neoni House",-62,-1,18,14,false,3,"Neoni"),
        new("Orchard glasshouse",96,-17,6,6,false,2),
        new("Kora",26,-75,10,8,false,0,"Kora"),new("Lex",-2,-87,10,8,false,1,"Lex"),
        new("Fiona",-33,-73,10,8,false,2,"Fiona"),new("Kira",-63,-84,10,8,false,3,"Kira"),
        new("Justin",-97,-75,10,8,false,0,"Justin"),new("Chesa",26,116,10,8,true,2,"Chesa"),
        new("Laura",-1,128,10,8,true,3,"Laura"),new("Ren",-32,113,10,8,true,1,"Ren"),
        new("Sophie",-62,126,10,8,true,0,"Sophie"),new("Luna",-96,116,10,8,true,2,"Luna")
    ];
    public static readonly Lot[] Homes=Lots.Where(h=>h.Owner!=null).ToArray();
    public static readonly P Stage=new(80,27);
    public static readonly P Mine=new(-132,-8);
    public static float Lane(float x,bool south)=>south?99+4.3f*Sin((x+4)*.121f)+1.85f*Sin(x*.22f+.7f):
        -56+4.45f*Sin((x+4)*.113f)+2*Cos(x*.235f);
    public static float Stream(float x)=>81+2.25f*Sin(.161f*x-.5f)+.9f*Cos(.32f*x)+2*Exp(-Pow((x-28)/6,2));
    public static float Canal(float x)=>21.35f+.48f*Sin(x*.55f)+Math.Clamp((x-32)*.34f,0,3.5f);
    public const int North=-209,South=253,EastNorth=-84,EastSouth=127;
    static float Arc(float z)=>Sqrt(Max(0,1-Pow((z-22)/179,2)));
    static float Ease(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    public static float West(float z){
        float delta=Max(-z-26,z-87);
        float bend=46+6*Ease((-z-8)/16);
        float point=-25+Arc(z)*(125+11*Cos(z*.075f)+5*Sin(z*.151f));
        return bend+(point-bend)*Ease(delta/(z<0?43:62))-360*Ease((Abs(z-22)-145)/78);
    }
    public static float FarBank(float z){
        float delta=Max(-z-26,z-87);
        return West(z)+18-6*Ease((-z-8)/16)+Ease(delta/51)*(5+5*Sin(.12f*z));
    }
    public static float WestEdge(float z)=>-550;
    public static float EastEdge(float z){
        float edge=(161+9*Sin(z*.12f)+5*Cos(z*.176f)+2*Cos(.38f*z))*Arc(z);
        float tip=Min(z-EastNorth,EastSouth-z);
        float bank=FarBank(z);
        return bank+Max(10,edge-bank)*Sqrt(Ease(tip/35));
    }
    public static readonly (float x,float z,float w,float d)[] Lakes=[
        (-82,-32,13,9),(-93,81,8,5),(-40,80,9,5),(10,83,10,4),(-2,22,6,3),
        (-55,58,8,11),(-42,-121,21,10),(-27,165,18,8),(126,10,9,17)];
    public static bool Dry(float x,float z,float r=0){
        if(z<North+r||z>South-r)return false;
        foreach(var lake in Lakes)if(Pow((x-lake.x)/(lake.w+r),2)+Pow((z-lake.z)/(lake.d+r),2)<1)return false;
        if(z>EastNorth+r&&z<EastSouth-r&&x>FarBank(z)+r)return x<EastEdge(z)-r;
        return x<West(z)-r&&x>WestEdge(z)+r&&!(x> -95-r&&Abs(z-Stream(x))<2.5f+r)
            &&!(x> -6-r&&Abs(z-Canal(x))<1.6f+r);
    }
    public static bool Clear(float x,float z,float r){
        if(!Dry(x,z,r)||Roads.Near(x,z,r)||x<-104-r)return false;
        foreach(var lot in Lots)if(lot.Reserved(x,z,r))return false;
        if(x>42-r&&x<69+r||x>68-r&&x<114+r&&z<38+r&&z> -21-r)return false;
        if(x< -37&&x> -68&&z> -41&&z<42||x< -6&&x> -40&&z< -18&&z> -39)return false;
        return true;
    }
    public static void Focus(Camera c,int index,float ratio){
        c.Town=true;
        (float x,float y,float z,float size,float spin,float tilt)=index switch {
            1=>(-53,2,4,28,-.41f,.59f),2=>(7,2,9,26,.42f,.6f),
            3=>(48,1,18,35,.58f,.78f),4=>(86,2,24,47,-.38f,.76f),
            5=>(-27,2,-68,57,.16f,.84f),6=>(-27,2,116,57,3.35f,.83f),
            7=>(-18,0,22,337,0,1.315f),8=>(13,1.09f,37.7f,2.7f,.28f,.13f),
            9=>(-132,8,-8,51,1.34f,.53f),
            KoraView=>(13,1.147f,37.7f,2.52f,0,.015f),
            _=>(13,2.14f,33.6f,13.7f,.4f,.48f)
        };
        c.Span=size*Max(1,1.48f/ratio);c.At=new(x,y,z);c.Elevation=tilt;c.Angle=spin;
    }
}
