namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Model furniture and rooms from finished floor level. Move everything
    // together at installation, including collision, stairs and basement.
    internal const int Riser=180,Going=340,Plinth=3*Riser;
    internal const float RaisedFloor=Floor+Plinth/1000f;
    internal int Lift {get;private set;}

    internal void HouseFoundation(){
        if(Lift!=0)return;
        Lift=Plinth;
        var boards=Parts.Where(p=>p.Group.StartsWith("floor:") && p.Y==-75).ToArray();
        var cellar=Parts.Where(p=>p.Group.StartsWith("floor:") && p.Y==-3075)
            .Select(p=>(p.X/1000,p.Z/1000)).ToHashSet();
        Anchor("foundation");
        foreach(var p in boards){
            if(cellar.Contains((p.X/1000,p.Z/1000)))continue;
            Footing(p.X,p.Z,p.W,p.D,-75);
        }
        PorchStairs(5500,12000,3000);
    }

    // The existing paved apron is the landing. Include the stock entrance
    // before the finished kit is turned to suit its side of the street.
    internal KyotoKitchen ShopFoundation(int entryWidth,bool receiving=false){
        if(Lift!=0)return this;
        var basePlate=Parts.First(p=>p.Group is "shop-base" or "shop-ground" or "river-ground");
        Lift=Plinth;
        Anchor("foundation");
        Footing(basePlate.X,basePlate.Z,basePlate.W,basePlate.D,basePlate.Y);
        PorchStairs(basePlate.X+basePlate.W/2,basePlate.Z+basePlate.D,entryWidth);
        if(receiving)PorchStairs(8350,basePlate.Z,3120,true);
        return this;
    }

    void Footing(int x,int z,int w,int d,int underside){
        // Recess the wearing course under the sill and darken the damp foot.
        B(x,-Plinth-18,z,w,103,d,0x514c43);
        B(x+8,-Plinth+85,z+8,w-16,Plinth+underside-138,d-16,0x897f6f);
        B(x+2,underside-53,z+2,w-4,55,d-4,0x696157);
        if(w<1000)return;
        foreach(bool rear in new[]{false,true})for(int a=0;a<w;a+=1000){
            int face=rear?z+3:z+d-8;
            B(x+a+9,-Plinth+86,face,982,Plinth+underside-141,5,Tone(0x8f8676,random.Next(-11,12)));
            for(int j=0;j<6;j++)B(x+a+24+j*149,-Plinth+random.Next(101,242),rear?face-2:face+5,
                random.Next(11,114),random.Next(3,17),2,Tone(0x827764,random.Next(-17,20)));
        }
    }

    void PorchStairs(int x,int z,int width,bool rear=false){
        Anchor("porch-stairs",x,-Plinth,z,rear?2:0);
        for(int j=0;j<2;j++){
            int start=j*Going,h=(2-j)*Riser;
            B(-width/2,0,start,width,h-50,Going,Tone(0x746958,-11*j));
            for(int i=0;i<4;i++){
                int a=-width/2+i*width/4;
                B(a+1,h-50,start+1,width/4-2,50,Going-2,Tone(0xa3977e,random.Next(-8,8)));
                B(a+2,h-9,start+Going-1,width/4-4,8,5,0xdec69c);
                for(int k=0;k<4;k++)B(a+41+k*161,h,start+random.Next(28,279),random.Next(23,119),2,11,0x827664);
            }
        }
    }
}
