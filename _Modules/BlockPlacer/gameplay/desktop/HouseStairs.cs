namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // The studio's south wall is the datum for all three landings.
    static (int x,int y,int z) Offset(int level)=>level switch{
        1=>(-11000,-3000,1000),2=>(-23000,3000,1000),_=>(0,0,0)};
    internal static bool StairSection(Part p)=>p.X>=12000 && p.Group!="ceiling" &&
        (p.Z>=8000 || p.Z>=6000 && p.Y is >=-75 and <=0 && p.Group.StartsWith("floor:"));
    internal static KyotoKitchen StackHouse(Func<int,KyotoKitchen> floor){
        var house=Blank();
        for(int i=0;i<3;i++){
            var (x,y,z)=Offset(i);
            foreach(var p in floor(i).Parts)
                house.Parts.Add(p with{X=p.X+x,Y=p.Y+y,Z=p.Z+z});
        }
        return house;
    }
    // The walk profile closes only exposed rooms. The boards of the
    // level above already form the ceiling over the rest of the plan.
    void Ceilings(){
        var covered=new Dictionary<(int x,int z),int>();
        foreach(var s in Layout().Values.Where(s=>s.Interior && (s.Level==2 || s.Level==0 && s.Z<10))){
            var (x,y,z)=Offset(s.Level);
            var tile=(s.X*1000+x,s.Z*1000+z);
            covered[tile]=Math.Max(y,covered.GetValueOrDefault(tile));
        }
        for(int x=12000;x<18000;x+=1000)for(int z=8000;z<15000;z+=1000)covered[(x,z)]=3000;
        foreach(var ((x,z),y) in covered){
            Anchor("ceiling",x,y,z);
            B(0,2939,0,1000,61,1000,dark);
            for(int j=0;j<5;j++)B(1,2925,j*200+1,998,14,197,Tone(0x956442,random.Next(-8,9)));
        }
    }
    // In a single-floor cutaway include the adjoining flight once. Its
    // geometry belongs to the ground storey in the assembled walk model.
    internal void ShowFlight(int level){
        if(level is not (1 or 2))return;
        var (dx,dy,dz)=Offset(level);
        bool up=level==2;
        Anchor(up?"stair-up":"stair-down",(up?16500:12000)-dx,(up?0:-3000)-dy,8000-dz);
        Flight(up);
    }
    void StairHall(int level){
        var (dx,_,dz)=Offset(level);
        int x=12000-dx,z=8000-dz;
        // Carry the plates up to the underside of the next storey's boards.
        foreach(var p in Parts.Where(p=>p.Y+p.H==2730 && (p.Group.StartsWith("post:") || p.Group.StartsWith("wall"))).ToArray())
            Parts.Add(p with{Y=2730,H=195,Paint=dark});
        for(int j=0;j<7;j++)for(int i=0;i<6;i++){
            int left=0,right=1000;
            if(j<4 && level==0)left=Math.Clamp(1500-i*1000,0,1000);
            if(j<4 && level==2)right=Math.Clamp(4500-i*1000,0,1000);
            if(left==right)continue;
            Anchor($"floor:hall-{level}-{i}-{j}",x+i*1000,0,z+j*1000);
            if(right-left==1000)Board("wood-planks");
            else{
                B(left,-75,0,500,55,1000,ink);
                for(int k=0;k<5;k++)B(left+2,-20,k*200+2,496,20,196,Tone(cedar,random.Next(-18,6)));
            }
        }
        if(level!=0){
            Anchor("wall0:hall",x+5000,0,z);
            Panel("apartment-outer");
            B(64,2730,-48,872,195,96,dark);
            B(936,0,-64,128,2925,128,walnut);
        }
        // The existing bedroom partition already closes the first west bay.
        foreach(bool east in new[]{false,true}){
            int a=x+(east?6000:0);
            int first=!east && level==0?2:0;
            for(int i=first;i<7;i++){
                Anchor("wall-hall-side",a,0,z+(east?i:i+1)*1000,east?3:1);
                Panel(level!=1 && i is 2 or 4?"long-window":"apartment-outer");
                B(64,2730,-48,872,195,96,dark);
                if(i==first)continue;
                Anchor("post:hall",a,0,z+i*1000);
                B(-64,0,-64,128,2925,128,walnut);
            }
        }
        for(int i=0;i<=6;i++){
            Anchor("post:hall",x+i*1000,0,z+7000);
            B(-64,0,-64,128,2925,128,walnut);
            if(i==6)break;
            Anchor("wall-hall-end",x+(i+1)*1000,0,z+7000,2);
            Panel(level!=1 && i is >0 and <4?"long-window":"apartment-outer");
            B(64,2730,-48,872,195,96,dark);
        }
        if(level==0){
            Anchor("wall-hall-beam",x,0,z);
            B(64,2530,-61,5872,395,122,dark);
            B(75,2512,-49,5850,18,98,cedar);
            Anchor("gallery",x,0,z);
            Guard(1500,false);
            Anchor("stair-up",x+4500,0,z);
            Flight(true);
            Anchor("stair-down",x,-3000,z);
            Flight(false);
            Anchor("stair-chest",x+4500,0,z+1170,3);
            StairChest();
        }else if(level==2){
            UpperRooms(x,z);
            Anchor("gallery",x,0,z);
            Guard(4500,true);
            Anchor("reading-shelf",x,0,z+2350,1);
            LowLibrary(true);
            Anchor("window-seat",x,0,z+4720,1);
            WindowSeat();
        }else{
            Anchor("cellar-store",x+6000,0,z+410,3);
            CellarStore();
        }
        Anchor("hall-lantern",x+2500,848,z+7000,2);
        B(-45,1690,31,90,110,314,walnut);
        B(-13,1490,299,26,200,26,brass);
        foreach(int y in new[]{1170,1450})B(-114,y,198,228,40,228,dark);
        B(-99,1210,213,198,240,198,0xffd991);
        for(int k=0;k<4;k++)B(-104,1231+61*k,208,208,7,208,copper);
    }
    void UpperRooms(int x,int z){
        // The bed opens into a small passage. Keep a clear metre beside
        // the sliding screen and a separate route to the writing desk.
        Anchor("wall-study",x,0,z-3000,1);
        B(0,0,-43,3936,2925,86,0xc49e73);
        for(int i=0;i<4;i++)B(i*1000+38,106,-62,58,2634,124,walnut);
        foreach(int h in new[]{0,2130,2737})B(3,h+1,-54,3929,108,108,dark);
        Anchor("wall-shoji",x,0,z-3000);
        B(43,2120,-55,4893,805,110,walnut);
        B(52,2156,-61,4871,520,122,0xb58d61);
        for(int i=0;i<4;i++){
            int a=1000+i*984;
            B(a,0,-39,984,2120,78,dark);
            B(a+41,283,-42,902,1780,84,cream);
            foreach(int face in new[]{-53,42}){
                for(int j=1;j<=3;j++)B(a+27+j*227,283,face,23,1780,11,walnut);
                for(int j=1;j<=6;j++)B(a+41,269+j*255,face<0?-64:53,902,24,11,walnut);
            }
            B(a+10,794,39,24,155,8,brass);
        }
        Anchor("study-screen",x-5910,0,z-3420);
        B(0,0,-65,2810,119,130,dark);
        B(0,119,-41,2810,587,82,cedar);
        for(int i=0;i<32;i++)B(26+87*i,706,-28,34,790,56,walnut);
        B(-4,1496,-63,2818,62,126,dark);
    }
    void Flight(bool up){
        // Fifteen intermediate treads, with the landing itself as the sixteenth.
        B(103,0,99,1294,5,3802,ink);
        for(int i=0;i<15;i++){
            int a=i*4000/15,b=(i+1)*4000/15,h=(up?i+1:15-i)*3000/16;
            int left=up?0:27;
            B(left,1,a,1473,h-42,b-a,dark);
            B(left,h-41,a,1473,41,b-a,Tone(cedar,random.Next(-14,14)));
            B(up?1473:7,3,a,20,h+64,b-a,walnut);
            B(85,h-9,up?a+6:b-24,1330,11,18,honey);
            for(int j=0;j<5;j++)
                B(random.Next(141,954),h-1,a+39+j*37,random.Next(116,337),2,6,Tone(walnut,random.Next(-9,30)));
            int rail=up?94:1406;
            B(rail-15,h,a+25,30,up?832:970,30,walnut);
            B(rail-15,h,a+159,30,up?924:878,30,walnut);
            for(int j=0;j<4;j++){
                int u=a+j*(b-a)/4,v=a+(j+1)*(b-a)/4;
                B(rail-32,h+901+(up?j:3-j)*46-69,u,64,65,v-u,cedar);
            }
        }
    }
    void Guard(int edge,bool upper){
        int line=edge+(upper?-65:65);
        for(int i=0;i<=4;i++){
            int z=68+i*970;
            B(line-44,0,z,88,1000,88,walnut);
            B(line-51,1000,z-7,102,33,102,brass);
            if(i==4)break;
            B(line-34,908,z+88,68,67,882,cedar);
            B(line-24,64,z+88,48,48,882,dark);
            for(int j=0;j<7;j++)B(line-14,112,z+132+j*122,28,796,28,walnut);
        }
        if(upper)return;
        B(66,908,4008,1466,67,68,cedar);
        for(int j=0;j<11;j++)B(106+j*131,0,4027,30,908,30,walnut);
    }
    void StairChest(){
        // Drawer faces step down with the usable height under the stringer.
        for(int i=0;i<5;i++){
            int x=i*522;
            for(int j=0;j<i+2;j++){
                int y=j*339+40;
                B(x,y,0,518,335,27,walnut);
                B(x+24,y+23,27,470,289,15,Tone(cedar,random.Next(-19,6)));
                foreach(int s in new[]{37,434})B(x+s,y+42,42,45,52,6,iron);
                B(x+200,y+188,42,118,60,9,ink);
                B(x+217,y+206,51,84,19,34,brass);
            }
        }
    }
    void WindowSeat(){
        B(0,0,84,2020,365,545,walnut);
        B(-8,365,80,2036,40,567,cedar);
        for(int i=0;i<2;i++){
            int x=1010*i;
            B(x+7,405,92,996,67,541,teal,2);
            B(x+37,52,629,936,264,19,dark);
            for(int j=0;j<12;j++)B(x+52+j*76,65,648,49,238,12,cedar);
            foreach(int a in new[]{47,950})B(x+a,472,118,9,2,493,cream);
        }
        B(123,472,138,431,328,140,rust,2);
        for(int i=0;i<5;i++)B(249+i*36,598+Math.Abs(i-2)*24,278,30,33,6,gold);
    }
    void CellarStore(){
        foreach(int x in new[]{0,1176,2352,3528})B(x,0,100,62,2010,450,walnut);
        for(int i=0;i<3;i++)for(int j=0;j<5;j++){
            int x=62+1176*i,y=102+j*397;
            B(x,y,100,1114,50,450,cedar);
            B(x+4,y+14,550,1106,17,7,honey);
            for(int k=0;k<4;k++){
                uint c=((k+j+i)%4) switch{0=>patina,1=>copper,2=>cream,_=>indigo};
                Jar(x+134+273*k,y+50,342,109,214+27*((k+i)%3),c);
            }
        }
    }
}
