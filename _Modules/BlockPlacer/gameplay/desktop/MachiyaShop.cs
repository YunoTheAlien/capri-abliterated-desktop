namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Three-bay town houses. Keep the same joints, while choosing the
    // depth of the service rooms and frontage for each business.
    void StreetFrame(int width,int depth,int service,int door,uint timber,bool tileRear,bool rearLight=true){
        Anchor("shop-base");
        B(-1000,-158,-1000,width+2000,112,depth+3000,0x463b31);
        for(int x=-1000;x<width+1000;x+=1000)for(int z=-1000;z<depth+2000;z+=500){
            bool outside=x<0 || x>=width || z<0 || z>=depth;
            if(outside || tileRear && z<service){
                for(int i=0;i<2;i++)B(x+500*i+1,-46,z+1,498,46,498,Tone(outside?0x796852u:0x998e7bu,random.Next(-9,9)));
            }else{
                for(int i=0;i<3;i++){
                    int t=z+i*500/3;
                    uint c=Tone(timber,random.Next(-17,12));
                    B(x+1,-46,t+1,998,46,z+(i+1)*500/3-t-2,c);
                    for(int j=0;j<2;j++)B(x+random.Next(33,414),-1,t+24+j*60,random.Next(74,472),2,6,Tone(c,13));
                }
            }
        }
        int[] front=[0,(width-door)/2,(width+door)/2,width];
        foreach(int x in front){
            ShopPost("north",x,0);ShopPost("south",x,depth);
        }
        for(int j=0;j<3;j++){
            ShopBay("north",front[j],0,0,front[j+1]-front[j],false,rearLight && j==0);
            ShopBay("south",front[j+1],depth,2,front[j+1]-front[j],j==1,true);
        }
        foreach(int x in new[]{0,width}){
            string name=x==0?"west":"east";
            int[] z=[0,service,(service+depth)/2,depth];
            for(int j=0;j<3;j++){
                if(j!=0)ShopPost(name,x,z[j]);
                ShopBay(name,x,x==0?z[j+1]:z[j],x==0?1:3,z[j+1]-z[j],false,j==2);
            }
        }
        Anchor("rafters");
        foreach(int x in front[1..3])B(x-91,2783,100,182,195,depth-200,bark);
        Roof(-100,2980,-100,width+200,depth+200,640,1340);
    }
    void CleanBoards(){
        var feet=Parts.Where(p=>p.Group!="shop-base" && p.Y<=0 && p.Y+p.H>0).ToArray();
        Parts.RemoveAll(p=>p.Group=="shop-base" && p.Y==-1 && feet.Any(b=>
            p.X<b.X+b.W && p.X+p.W>b.X && p.Z<b.Z+b.D && p.Z+p.D>b.Z));
    }
    // Reuse the hand-built Neoni fittings at their measured sizes.
    void InstallFittings(KyotoKitchen src,int x,int z,Func<Part,string?> groupOf){
        foreach(var p in src.Parts)if(groupOf(p) is string g)
            Parts.Add(p with{Group=g,X=x+p.X,Z=z+p.Z});
    }
    void ServiceDoor(int start,int end,int z){
        // Open sliding panel sits behind the plaster return.
        Anchor("divider",start,0,z);
        int w=end-start;
        B(0,0,-54,w-1290,2350,108,0xad8c67);
        B(0,2350,-76,w,291,152,walnut);
        B(0,2641,-52,w,339,104,cream);
        B(w-1290,0,-69,90,2350,138,bark);
        B(w-2500,6,-113,1275,2334,44,cedar);
        B(w-2487,1024,-68,1193,1245,11,ivory);
        for(int i=0;i<10;i++)B(w-2482+i*123,1036,-57,27,1210,9,walnut);
        B(14,0,54,w-1322,913,21,walnut);
        for(int i=0;i<w-1482;i+=129)B(24+i,12,75,121,881,13,Tone(bark,random.Next(-7,9)));
        B(10,913,54,w-1318,43,41,cedar);
    }
}
