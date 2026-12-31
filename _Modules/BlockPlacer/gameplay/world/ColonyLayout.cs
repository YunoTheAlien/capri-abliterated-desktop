using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// The same local drawing feeds the flatworld, the Hammer and staged construction.
// Keep explicit air cuts in the drawing for the underground mine.
public sealed partial class ColonyLayout
{
    public sealed record Piece(Tile Tile,BlockDesign? Shape=null,bool Side=false);
    readonly int family;
    readonly int tier;
    readonly bool district,wind;
    Cell start;
    readonly Dictionary<Cell,Piece> cells=[];
    public IReadOnlyDictionary<Cell,Piece> Cells=>cells;
    public ColonyLayout(int id,int style,bool district=false,int tier=1,bool access=true,bool wind=true){
        this.wind=wind;
        family=style;this.district=district;this.tier=tier;
        if(district)DistrictPlot(id);else StylePlot(id);
        if(access)ConnectRooms(id);
    }
    // Finish the passages after the shop fittings and district furniture are in place.
    void ConnectRooms(int id){
        switch(id){
            case 0 or 2 when district:
                // Lift the projecting wing's low eave over the aisle behind the bed.
                int back=id==2?-17:-16;
                Open(5,4,back+1);
                Open(5,4,back+2);
                Put(5,7,back+1,"D");Put(5,7,back+2,"D");
                break;
            case 6 when district:
                Open(9,0,-12);Open(9,0,-9);break;
            case 6:
                Open(6,0,-5);break;
            case 9:
                // Keep a continuous quay past the hoist and its two mooring posts.
                Band(2,9,-1,-4,-4,"G");
                Band(3,3,-1,-9,-8,"G");
                Put(2,-1,-8,"G");break;
            case 10:
                Open(-6,0,-5);break;
            case 11 when !district:
                Open(-2,0,-5);Open(2,0,-5);Open(2,0,-11);break;
            case 17:
                Open(6,0,-3);break;
            case 20:
                foreach(int x in new[]{-5,5})Put(x,3,-8,"G");
                break;
            case 21 when !district:
                Open(3,0,-4);break;
            case 22 when district:
                Open(-3,0,-11);break;
            case 26:
                // Side entrances on both sides of the glass furnace.
                Open(2,0,-12);Open(2,0,-7);break;
            case 28:
                Open(-3,4,-14);
                foreach(int x in new[]{-5,5})Put(x,3,-9,"G");
                break;
        }
    }
    public static void FitWheel(WaterwheelDrive drive){
        drive.Fit(GearWork.Wood,new(){[GearWork.Wood]=1});
        drive.Fit(GearWork.Iron,new(){[GearWork.Iron]=1});
        drive.Clutch(true);drive.Brake(false);
    }
    Cell At(int x,int y,int z)=>start+new Cell(x,y,z);
    void Put(int x,int y,int z,string key){
        var choice=ColonyBlocks.ForPlot(key,family);
        if(district)choice=key switch{
            "slateL"=>new("shingles",family,1),"slateR"=>new("shingles",family,3),
            _ when choice.Key=="roofF"=>choice with {Key="shingles"},_=>choice
        };
        cells[At(x,y,z)]=new(CustomBlock,WorkplaceStone.Dress(choice,At(x,y,z).Y,tier));
    }
    void Native(int x,int y,int z,Tile tile)=>cells[At(x,y,z)]=new(tile);
    void Band(int x,int x2,int y,int z,int z2,string key){
        for(int a=x;a<=x2;a++)for(int b=z;b<=z2;b++)Put(a,y,b,key);
    }
    void Post(int x,int z,int bottom,int top,string key="D"){
        for(int y=bottom;y<=top;y++)Put(x,y,z,key);
    }
    void Basin(int x,int x2,int z,int z2){
        for(int i=x;i<=x2;i++)for(int j=z;j<=z2;j++){
            Native(i,-1,j,Water);Native(i,-2,j,Water);
        }
    }
    public void StreetLight(int x,int z){
        Put(x,0,z,"B");Post(x,z,1,3,"pole");Put(x,4,z,"elbow");
        Put(x+1,4,z,"hook");Put(x+1,3,z,"light");
    }
    void Gable(int cx,int w,int back,int front,int y){
        int span=w+1;
        for(int dx=-span;dx<=span;dx++){
            int x=cx+dx,a=Math.Abs(dx),h=y+span-a;
            Band(x,x,h,back-1,front+1,dx==0?"ridge":dx<0?"slateL":"slateR");
            if(dx!=0){
                foreach(int z in new[]{back-1,front+1})Put(x,h-1,z,dx<0?"underL":"underR");
                if(a==span)Band(x,x,h-1,back,front,"D");
            }
            foreach(int z in new[]{back,front}){
                for(int k=y;k<h;k++){
                    string fill=a==0 || k==h-1?"D":a==1 && k<y+2?"pane":
                        k==y+w-a-1?(dx<0?"braceL":"braceR"):"wall";
                    Put(x,k,z,fill);
                }
            }
        }
        if(family==2)foreach(int z in new[]{back-1,front+1}){
            Put(cx,y+span,z,"K");Put(cx,y+span+1,z,"pole");
        }
    }
    // A landing at the back joins the stair to the upper floor. Entrance faces +Z.
    void House(int cx,int w,int back,int front,int floors,bool open=false,bool roof=true,
               bool gallery=false,bool sharedStair=false){
        if(floors>1 && !sharedStair && front-back<7)
            throw new System.ArgumentException("A staircase needs two landings and four treads");
        Band(cx-w,cx+w,-1,back,front,"G");
        int top=4*floors;
        for(int level=0;level<floors;level++){
            int y=level*4;
            if(level>0)Band(cx-w+1,cx+w-1,y-1,back+1,front-1,"G");
            for(int x=-w;x<=w;x++)for(int z=back;z<=front;z++){
                bool side=Math.Abs(x)==w,end=z==back || z==front;
                if(!side && !end)continue;
                int a=Math.Abs(x);
                bool post=side?(end || (front-z)%4==0):a==2 || a>3 && a%4==2;
                bool entry=z==front && (level==0?a==0 || open:gallery && a==0);
                int xx=x+cx;
                if(post){
                    Post(xx,z,y,y+2);
                    if(level==0)Put(xx,0,z,"brick");
                }else if(!entry){
                    bool window=side?(front-z)%4 is 1 or 2:a>=3 || a==1;
                    Put(xx,y,z,level==0?"brick":end?(x<0?"braceL":"braceR"):"E");
                    Post(xx,z,y+1,y+2,window?(end?"pane":"side"):end?"wall":"E");
                    if(window && z==front)Put(xx,y,z+1,"sill");
                }
                Put(xx,y+3,z,"D");
                if(z==front){
                    Put(xx,y+3,z+1,post?"peg":"trim");
                    if(a==2 && !open && w>=4)Post(xx,z+1,y+1,y+2,"shutter");
                }
            }
        }
        if(floors>1 && !sharedStair){
            for(int n=0;n<4;n++){
                int x=cx-w+1,z=back+5-n;
                Native(x,3,z,Air);Put(x,n,z,"step");
            }
        }
        if(roof)Gable(cx,w,back,front,top);
    }
    void Porch(int cx,int w,int front,int depth,bool gallery){
        int end=front+depth;
        foreach(int x in new[]{cx-w,cx+w}){
            Post(x,end,0,2,family==1?"pole":"D");Put(x,0,end,"brick");
            Band(x,x,3,front+1,end,"D");
            Put(x,2,end-1,"light");
        }
        Band(cx-w,cx+w,3,end,end,"D");
        if(gallery){
            Band(cx-w,cx+w,3,front+1,end,"deck");
            Band(cx-w,cx+w,4,end,end,"rail");
            foreach(int x in new[]{cx-w,cx+w})Band(x,x,4,front+1,end-1,"railZ");
        }else{
            for(int z=end;z>front;z--)Band(cx-w-1,cx+w+1,4+(end-z)/2,z,z,(end-z)%2==0?"tile":"roofF");
        }
    }
    void LanternRoof(){
        // Two receding hip roofs around a glazed lantern, with raised corners.
        Hipped(0,-9,6,8);
        for(int z=-11;z<=-7;z++)for(int x=-2;x<=2;x++){
            bool edge=Math.Abs(x)==2 || Math.Abs(z+9)==2;
            if(edge)Post(x,z,12,14,Math.Abs(x)==2?(Math.Abs(z+9)==2?"D":"side"):"pane");
            else Put(x,14,z,"D");
        }
        Hipped(0,-9,3,15);
        Put(0,19,-9,"pole");
        foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1}){
            Put(6*s,9,-9+t*6,"ridge");Put(3*s,16,-9+t*3,"ridge");
            Put(5*s,7,-9+t*5,"peg");
        }
    }
    void Stack(int x,int z,int h){
        Post(x,z,0,h,"brick");
        Put(x,h,z,"C");Put(x,h+1,z,"B");Put(x,h+2,z,"cap");
    }
    // The upper return sits on the existing roof. The lower face looks out to the side.
    void Dormer(int cx,int w,int z,int eave){
        int x=cx+w, y=eave+1;
        for(int t=-1;t<=1;t++){
            Put(x,y,z+t,t==0?"side":"D");
            Put(x,y+1,z+t,t==0?"side":"D");
            Band(x-1,x+1,y+2,z+t,z+t,t==0?"tile":t<0?"roofB":"roofF");
        }
        Band(x-1,x+1,y+3,z,z,"tile");
        Put(x+1,y,z,"cap");
    }
    void LongRoof(int cx,int w,int rear,int front,int y){
        int mid=(rear+front)/2;
        for(int z=rear-1;z<=front+1;z++){
            int h=y+Math.Min(z-rear+1,front-z+1);
            Band(cx-w-1,cx+w+1,h,z,z,z==mid?"tile":z>mid?"roofF":"roofB");
            foreach(int x in new[]{cx-w,cx+w})
                for(int k=y;k<h;k++)Put(x,k,z,k==h-1?"D":z==mid?"side":"E");
        }
    }
    void Hipped(int cx,int cz,int r,int y){
        for(int j=r;j>0;j--,y++){
            Band(cx-j+1,cx+j-1,y,cz-j,cz-j,"roofB");Band(cx-j+1,cx+j-1,y,cz+j,cz+j,"roofF");
            Band(cx-j,cx-j,y,cz-j+1,cz+j-1,"roofL");Band(cx+j,cx+j,y,cz-j+1,cz+j-1,"roofR");
            foreach(int dx in new[]{-j,j})foreach(int dz in new[]{-j,j})
                Put(cx+dx,y,cz+dz,(dz<0?"n":"s")+(dx<0?"w":"e"));
        }
        Put(cx,y,cz,"K");
    }
    void Hoist(int x,int z,int height){
        foreach(int s in new[]{-1,1}){
            Post(x+3*s,z,0,height-1);Put(x+3*s,0,z,"brick");
            Put(x+2*s,height-1,z,s<0?"underR":"underL");
        }
        Band(x-4,x+4,height,z,z,"D");Post(x,z,2,height-1,"rope");
        Put(x,1,z,"crate");Put(x,height,z+1,"peg");
    }
    void Stall(int cx,int z,int w,bool produce){
        House(cx,w,z-5,z,1,true);
        Band(cx-w+1,cx+w-1,0,z,z,"E");
        for(int x=cx-w+1;x<cx+w;x++){
            Put(x,1,z,produce?(x%2==0?"O":"Q"):"crate");
            Put(x,3,z+1,x%2==0?"cloth":"canvas");
        }
        Native(cx,0,z-2,Table);
    }
    void Tower(){
        for(int y=0;y<13;y++)for(int x=-3;x<=3;x++)for(int z=-3;z<=3;z++){
            int a=Math.Abs(x),b=Math.Abs(z);
            if(Math.Max(a,b)!=3 || y<3 && z==3 && a<=1)continue;
            bool corner=a==b;
            bool slit=(a==0 || b==0) && y%5 is 1 or 2;
            Put(x,y,z-8,corner?"C":y%5==4?"A":slit?(a==0?"pane":"side"):z==3?"brick":"B");
        }
        for(int j=-4;j<=4;j++)foreach(int s in new[]{-1,1}){
            if(j%2==0){
                Put(j,12,-8+4*s,"D");Put(4*s,12,-8+j,"D");
            }
            Put(j,14,-8+4*s,"rail");Put(4*s,14,-8+j,"railZ");
        }
        Band(-4,4,13,-12,-4,"G");
        // Alternate flights and end landings inside the 5 by 5 shaft.
        // Keep the entire turn and the last flight clear through the lookout deck.
        for(int x=-2;x<=2;x++)Native(x,13,-6,Air);
        Native(-2,13,-9,Air);Native(-2,13,-8,Air);Native(-2,13,-7,Air);Native(2,13,-7,Air);
        for(int run=0;run<5;run++){
            int side=run%2==0?1:-1;
            int rise=run==4?2:3;
            for(int j=0;j<rise;j++){
                int x=side*2,z=-8+side*(1-j);
                Put(x,3*run+j,z,side>0?"step":"backStep");
            }
            if(run<4)Band(-2,2,3*run+2,-8-2*side,-8-2*side,"G");
        }
        foreach(int x in new[]{-4,0,4})foreach(int z in new[]{-12,-8,-4})
            Post(x,z,14,17,"D");
        Band(-4,4,17,-4,-4,"D");Band(-4,4,17,-12,-12,"D");
        foreach(int x in new[]{-4,4})Band(x,x,17,-11,-5,"D");
        Hipped(0,-8,5,18);Post(0,-8,24,26,"pole");Band(1,3,26,-8,-8,"cloth");Band(1,2,25,-8,-8,"cloth");
        foreach(int x in new[]{-2,2})Post(x,-4,8,11,"cloth");
        Porch(0,2,-5,3,false);
    }
    public static readonly Cell MillBearing=new(0,13,-16);
    void TowerMill(){
        const int core=-10;
        static bool Inside(int x,int z,int r)=>Math.Max(Math.Abs(x),Math.Abs(z))<=r && Math.Abs(x)+Math.Abs(z)<=r+r*2/3;
        static bool Rim(int x,int z,int r)=>Inside(x,z,r) &&
            (!Inside(x+1,z,r) || !Inside(x-1,z,r) || !Inside(x,z+1,r) || !Inside(x,z-1,r));
        // The entrance and loading apron face the street. The sail plane is
        // behind the gallery, with a clear sweep down the field side.
        for(int y=0;y<=14;y++){
            int r=y<5?5:y<10?4:3;
            for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
                if(!Inside(x,z,r))continue;
                if(y==0)Put(x,-1,z+core,Rim(x,z,r)?"C":"G");
                int a=Math.Abs(x),b=Math.Abs(z);
                if(!Rim(x,z,r)){
                    if(y is 5 or 11)Put(x,y,z+core,"G");
                    continue;
                }
                if(z==r && (a<=1 && y<=2 || a==0 && y is 6 or 7))continue;
                bool window=(a==0 || b==0) && y is 1 or 2 or 7 or 8 or 11 or 12;
                bool rib=Math.Max(a,b)==r && Math.Min(a,b)==r*2/3;
                string key=y<=4?(y is 0 or 4?"C":"brick"):
                    y is 5 or 9 or 14 || rib?"D":"wall";
                if(key=="wall" && a==r)key="H";
                if(key=="wall" && z==r && a==1 && y is 6 or 8 or 11 or 13)
                    key=(x<0)==(y is 6 or 11)?"braceR":"braceL";
                if(window)key=a==0?"pane":"side";
                if(z==r && (a==2 && y<4 || a<=2 && y==3))key="D";
                Put(x,y,z+core,key);
            }
        }
        for(int x=-6;x<=6;x++)for(int z=-6;z<=6;z++){
            if(!Inside(x,z,6) || Inside(x,z,4))continue;
            bool joist=Math.Abs(x)>=5 && Math.Abs(z)%3==0 || Math.Abs(z)>=5 && Math.Abs(x)%3==0;
            Put(x,5,z+core,joist?"G":"deck");
            if(Rim(x,z,6))Put(x,6,z+core,Math.Abs(z)>Math.Abs(x)?"rail":"railZ");
            if(joist && (Math.Abs(x)==6 || Math.Abs(z)==6)){
                int turns=x==-6?0:x==6?2:z<0?1:3;
                cells[At(x,4,z+core)]=new(CustomBlock,WorkplaceStone.Dress(new("underL",family,turns),4,tier));
            }
        }
        for(int z=-4;z<=0;z++)Band(-1,1,-1,z,z,"B");
        foreach(int s in new[]{-1,1}){
            Put(2*s,2,-4,"light");Put(2*s,3,-4,"peg");
            Native(3*s,0,-7,Chest);Put(3*s,1,-7,"crate");
        }
        // Two flights per floor with a full-width turning landing.
        for(int run=0;run<4;run++){
            int side=run%2==0?1:-1;
            for(int j=0;j<3;j++){
                int x=side*2,z=core+side*(1-j),y=3*run+j;
                Put(x,y,z,side>0?"step":"backStep");
                for(int h=1;h<=2;h++)Native(x,y+h,z,Air);
            }
            Band(-2,2,3*run+2,core-2*side,core-2*side,"G");
        }
        // Support the stair landings from below without narrowing the centre aisle.
        foreach(int s in new[]{-1,1}){
            Post(2*s,core-2,0,1,"pole");
            Post(2*s,core-2,6,7,"pole");
            Put(3*s,1,core-2,"light");
            Put(3*s,0,core-2,"crate");
            Put(2*s,0,core-3,"Q");
        }
        // Deep eave and a stepped dark cap over the upper bearing.
        for(int y=15;y<=17;y++){
            int r=19-y;
            for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
                if(!Inside(x,z,r))continue;
                if(Rim(x,z,r))Put(x,y,z+core,Math.Abs(x)>Math.Abs(z)?x<0?"roofL":"roofR":z<0?"roofB":"roofF");
                else if(!Inside(x,z,r-1) || Rim(x,z,r-1))Put(x,y,z+core,"shingles");
            }
        }
        // A short, flat cap over the bearing. Three-quarter ridge tiles finish the centre.
        for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)Put(x,18,z+core,x==0?"ridge":"tile");
        Native(0,13,-18,MillRotor);
        for(int z=-16;z<core;z++)Native(0,13,z,Axle);
        Native(0,13,core,BevelGear);
        for(int y=1;y<13;y++)Native(0,y,core,VerticalShaft);
        Native(0,0,core,RotaryQuern);
        Native(-3,0,core,HandStone);
        Native(3,0,core,Table);
    }
    void Mill(){
        if(wind && !district){TowerMill();return;}
        House(0,3,-14,-7,2,false,false);Band(-3,3,7,-14,-14,"D");
        for(int y=8;y<=11;y++){
            foreach(int s in new[]{-1,1}){
                Band(-3,3,y,-10+3*s,-10+3*s,y==11?"D":"wall");
                Band(3*s,3*s,y,-12,-8,y==11?"D":"E");
                foreach(int z in new[]{-13,-7})Put(3*s,y,z,"D");
                Put(s,y,-7,y==9?"pane":"D");
            }
        }
        Band(-4,4,7,-6,-6,"deck");Band(-4,4,8,-6,-6,"rail");
        Hipped(0,-10,4,12);
        Band(0,0,10,-7,-3,"D");Put(0,10,-2,"peg");
        foreach(int s in new[]{-1,1})for(int i=1;i<=8;i++){
            Put(i*s,10,-3,"spar");Put(0,10+i*s,-3,"pole");
            if(i<3)continue;
            for(int j=1;j<=2;j++){
                Put(i*s,10+j*s,-3,i==8?"pole":"canvas");
                Put(-j*s,10+i*s,-3,i==8?"spar":"canvas");
            }
        }
        House(-6,2,-12,-6,1,true);Native(-6,0,-8,HandStone);
        Band(-7,-5,0,-5,-5,"Q");Native(2,0,-5,Chest);
    }
    void Garden(int x,int z){
        for(int a=-1;a<=1;a++){
            Band(x+a,x+a,0,z-4,z,a==0?"P":"O");
            Put(x+a,0,z+1,"rail");
        }
    }
    // Each trade adds a separate working space to the room behind it.
    void Barracks(){
        House(0,5,-16,-8,2,roof:false,gallery:true);
        LongRoof(0,5,-16,-8,8);Porch(0,4,-8,3,true);
        for(int s=-1;s<=1;s+=2){
            int x=7*s;
            House(x,2,-13,-5,1,roof:false);
            Band(x-2,x+2,3,-13,-5,"D");
            for(int y=4;y<7;y++)for(int j=-2;j<=2;j++){
                foreach(int edge in new[]{-2,2})
                    Put(x+j,y,-9+edge,Math.Abs(j)==2?"C":j==0?"pane":"brick");
                Put(x-2,y,-9+j,"B");Put(x+2,y,-9+j,"B");
            }
            Band(x-2,x+2,7,-11,-7,"D");Hipped(x,-9,3,8);
            Post(x,-9,12,13,"pole");Put(x+s,13,-9,"cloth");
            foreach(int z in new[]{-10,-12,-14})Band(s*2,s*2,4,z,z+1,"deck");
            Post(s*4,-3,0,1,"pole");Put(s*4,2,-3,"target");
            Band(s*4-1,s*4+1,0,-4,-4,"Q");
        }
        Native(-2,0,-10,Chest);Native(2,0,-10,Anvil);
    }
    void SawMill(){
        Basin(3,10,-16,-1);
        House(-2,4,-16,-8,2);Dormer(-2,4,-12,8);
        House(-6,3,-7,-3,1,true,roof:false);LongRoof(-6,3,-7,-3,4);
        Band(0,3,0,-6,-6,"D");Band(0,3,0,-3,-3,"D");
        Band(0,3,1,-6,-6,"G");Band(0,3,1,-3,-3,"G");
        for(int x=0;x<=3;x+=2)Band(x,x,1,-5,-4,"E");
        for(int z=-6;z<=-4;z+=2)Put(-5,0,z,"crate");
        SideWheel(2,2,-11,Wheel5);
        Native(-7,0,-5,Table);Native(-1,0,-9,Chest);
    }
    void Glassworks(){
        House(-4,4,-14,-6,1,roof:false);Hipped(-4,-10,5,4);
        Porch(-4,2,-6,3,false);
        House(5,3,-15,-4,1,true);
        for(int x=3;x<=7;x++){
            int height=x is 3 or 7?4:6;
            Post(x,-10,0,height,"brick");
            Put(x,0,-9,"C");Put(x,1,-9,x is 3 or 7?"brick":"M");Put(x,2,-9,"brick");
        }
        Stack(4,-11,11);Stack(6,-11,10);
        Native(5,0,-8,Forge);Native(6,0,-8,Oven);
        Band(-8,-6,0,-3,-3,"E");
        for(int x=-8;x<=-6;x++)Put(x,1,-3,"vials");
        for(int x=-7;x<=-1;x++)if(x!=-4)Post(x,-6,1,2,"pane");
        Native(-2,0,-9,Table);
    }
    void Apiary(){
        House(0,4,-15,-8,1,roof:false);LongRoof(0,4,-15,-8,4);Porch(0,2,-8,2,false);
        Gable(0,2,-10,-7,4);
        foreach(int s in new[]{-1,1}){
            int cx=s*7;
            for(int z=-13;z<=-4;z+=3){
                Band(cx-1,cx+1,0,z,z,"D");
                foreach(int x in new[]{cx-1,cx+1}){Put(x,1,z,"hive");Put(x,2,z,"tile");}
            }
            for(int x=2;x<=4;x++)for(int z=-5;z<=-2;z++)Put(x*s,0,z,"frond");
            Band(s*7-2,s*7+2,0,-2,-2,"rail");
        }
        Native(2,0,-11,Table);Native(-2,0,-10,Chest);
    }
    void Library(){
        House(0,5,-15,-5,2,roof:false,gallery:true);
        Porch(0,4,-5,3,true);
        LongRoof(0,5,-15,-5,8);Gable(0,3,-10,-4,8);
        foreach(int s in new[]{-1,1}){
            int x=7*s;
            House(x,2,-15,-7,2,roof:false,sharedStair:true);
            LongRoof(x,2,-15,-7,8);
            foreach(int h in new[]{0,4}){
                for(int y=h;y<h+3;y++)Native(s*5,y,-9,Air);
                Band(x-1,x+1,h,-14,-14,"bookcase");
                Band(x-1,x+1,h+1,-14,-14,"bookcase");
                Native(x,h,-11,Table);
                for(int j=1;j<=3;j++)Post(j*s,-14,h,h+2,"bookcase");
            }
            Post(s*3,-2,4,7,"D");Put(s*3,7,-3,"light");
        }
        Gable(0,3,-5,-2,8);
        Native(2,0,-8,Table);Native(-2,0,-8,Table);
    }
    void Alchemist(){
        House(0,4,-14,-6,2,roof:false);Hipped(0,-10,5,8);
        // Glazed vent over the still room.
        foreach(int edge in new[]{-2,2})for(int a=-2;a<=2;a++){
            Post(a,-10+edge,11,14,Math.Abs(a)==2?"D":"pane");
            Post(edge,-10+a,11,14,Math.Abs(a)==2?"D":"side");
        }
        Hipped(0,-10,3,15);Post(0,-10,19,20,"pole");Put(0,21,-10,"M");
        Porch(0,2,-6,3,false);
        House(7,2,-13,-5,1,roof:false);LongRoof(7,2,-13,-5,4);
        Stack(8,-10,9);Native(7,0,-10,Oven);
        for(int x=5;x<=9;x++)if(x!=7){Put(x,0,-4,"E");Put(x,1,-4,"vials");}
        Garden(-7,-5);Garden(-7,-11);Native(2,0,-8,Table);Native(2,4,-12,Chest);
    }
    // The bearing sits against the east wall. Run the shaft through the wall into the room.
    void SideWheel(int wallX,int y,int z,Tile kind){
        var hub=At(wallX+1,y,z);
        cells[hub]=new(kind,null,true);
        for(int x=wallX-1;x<=wallX;x++)cells[At(x,y,z)]=new(Axle,null,true);
    }
    void StylePlot(int id){
        int door=id switch{5 or 8=>-5,6 or 12 or 18=>-3,9 or 21 or 25=>-2,26=>-4,_=>0};
        Band(Math.Min(0,door)-1,Math.Max(0,door)+1,-1,-2,0,"B");
        Band(door-1,door+1,-1,-5,-3,"B");
        switch(id){
            case 0:case 2:case 4:
                House(0,5,family==2?-14:-13,-4,2,false,family!=2,gallery:family==1);
                Porch(0,family==1?5:2,-4,3,family==1);
                if(family==0){Gable(0,2,-4,-1,4);Dormer(0,5,-8,8);}
                if(family==1){
                    Dormer(0,5,-7,8);Dormer(0,5,-11,8);
                    foreach(int x in new[]{-4,4})Band(x,x,4,-3,-3,"frond");
                }
                if(family==2){
                    LanternRoof();
                    foreach(int s in new[]{-1,1}){Put(3*s,5,-1,"ridge");Put(3*s,6,-1,"pole");}
                    Band(-2,2,5,-1,-1,"trim");
                }
                if(family!=2)Stack(-3,-10,12);
                Native(3,0,-7,Table);Native(2,4,-10,Chest);
                Garden(8,-5);break;
            case 1:
                House(0,5,-13,-5,2,false,false);LongRoof(0,5,-13,-5,8);Porch(0,4,-5,3,false);Gable(0,2,-8,-4,8);
                foreach(int s in new[]{-1,1}){
                    Band(2*s,2*s,0,-4,-2,"crate");
                    Put(3*s,1,-2,"R");Put(3*s,0,-2,"pole");
                    Native(3*s,0,-6,Chest);
                }
                Band(-1,1,6,-4,-4,"cloth");break;
            case 3:
                House(0,6,-15,-5,2,true,false,gallery:true);LongRoof(0,6,-15,-5,8);Porch(0,6,-5,3,true);Hoist(0,-1,8);
                foreach(int x in new[]{-4,-3,3,4})for(int z=-11;z<=-4;z+=2)Post(x,z,0,(x+z+16)%3,"crate");
                Native(-3,0,-3,Chest);break;
            case 5:
                House(-4,4,-14,-5,1,true);Hoist(5,-5,6);
                for(int i=0;i<3;i++)for(int x=2+i;x<=8-i;x++)
                    Band(x,x,i,-13,-8,"D");
                for(int x=2;x<=8;x++)Put(x,0,-7,"peg");
                Native(-4,0,-6,Table);Native(2,0,-3,Chest);break;
            case 6:
                House(-3,4,-13,-5,2);House(5,3,-12,-4,1,true);Dormer(-3,4,-8,8);
                Porch(-3,3,-5,3,false);
                Stack(3,-9,12);Stack(4,-9,11);
                foreach(int x in new[]{2,5})Post(x,-8,0,3,"brick");
                Band(2,5,3,-8,-8,"C");Band(3,4,1,-8,-8,"M");
                Native(3,0,-8,Forge);Native(5,0,-4,Anvil);Native(-5,0,-7,Chest);
                Band(6,7,0,-6,-5,"N");Band(6,8,0,-3,-3,"brick");Put(7,1,-5,"N");break;
            case 7:
                // Leave a parade apron in front so the lookout and its base fit in one view.
                Band(-2,2,-1,-10,-1,"B");
                var origin=start;
                start=At(0,0,-6);
                Tower();
                start=origin;
                break;
            case 8:
                House(-5,3,-13,-6,1,true);Hoist(3,-4,8);
                for(int x=0;x<=8;x++)for(int z=-14;z<=-8;z++)
                    Post(x,z,0,(-z-8)/2+(x%3==0?1:0),x%2==0?"B":"A");
                Native(-5,0,-7,Table);Native(-6,0,-4,Chest);break;
            case 9:
                Basin(-10,10,-17,-2);
                Band(-6,2,-1,-15,-1,"G");Band(3,9,-1,-7,-5,"G");
                House(-2,3,-13,-7,1,true,false);Hipped(-2,-10,4,4);
                foreach(int x in new[]{-6,2,8})foreach(int z in new[]{-7,-5})Post(x,z,-2,0,"pole");
                Hoist(5,-6,5);Native(-4,0,-5,Chest);Band(-4,-2,0,-8,-8,"crate");
                Band(-6,-6,0,-15,-8,"railZ");break;
            case 10:Mill();break;
            case 11:
                Stall(-5,-3,3,true);Stall(5,-3,3,false);Stall(0,-11,4,true);
                StreetLight(0,-7);break;
            case 12:
                House(-3,5,-14,-6,2,false,false,gallery:true);LongRoof(-3,5,-14,-6,8);House(5,3,-14,-3,2);Dormer(5,3,-9,8);
                Porch(-3,5,-6,3,true);Stack(-5,-9,12);
                Native(-6,0,-9,Oven);Native(-4,0,-2,Table);Native(5,4,-8,Chest);
                Band(2,3,3,-2,-2,"spar");Put(2,2,-2,"cloth");break;
            case 13:
                House(0,4,-15,-5,1,true,false);LongRoof(0,4,-15,-5,4);
                for(int i=0;i<12;i++){
                    int z=-2-i,depth=Math.Min(i,8);
                    for(int x=-2;x<=2;x++){
                        for(int y=-depth;y<0;y++)Native(x,y,z,Air);
                        Put(x,-depth-1,z,"B");
                        if(Math.Abs(x)==2)Post(x,z,-depth,2,i%3==0?"D":"B");
                    }
                    if(i%3==0){Band(-2,2,3,z,z,"D");Put(2,2,z,"light");}
                    if(i>0 && i<=8)Band(-1,1,-depth,z,z,"backStep");
                }
                Gable(0,2,-5,-2,4);Native(4,0,-3,Chest);break;
            case 14:
                House(0,5,-15,-5,2,true);Porch(0,3,-5,3,false);
                foreach(int x in new[]{-3,-2,3,4})for(int z=-9;z<=-4;z++)Post(x,z,0,(x+z+15)%3,"Q");
                Native(0,0,-9,HandStone);Garden(8,-6);Garden(-8,-6);break;
            case 15:
                House(0,4,-12,-4,1,false,false);Hipped(0,-8,5,4);Porch(0,2,-4,3,false);Stack(3,-8,9);
                for(int x=5;x<=8;x++)Band(x,x,0,-9,-5,"brick");
                Native(-5,0,-4,Table);Native(-6,0,-4,Chest);break;
            case 16:
                House(0,5,-16,-8,1,true,false);LongRoof(0,5,-16,-8,4);Hoist(-4,-3,6);
                for(int i=0;i<4;i++)Band(2,7,i,-6,-5,i%2==0?"G":"D");
                Native(3,0,-3,Table);Native(4,0,-3,Chest);break;
            case 17:
                House(0,4,-14,-6,2,gallery:true);Porch(0,4,-6,4,true);
                Stall(7,-3,2,false);Native(-3,0,-3,Chest);
                Band(-4,-4,5,-5,-5,"cloth");break;
            case 18:
                Basin(2,10,-16,0);House(-3,4,-13,-4,2);Dormer(-3,4,-9,8);Porch(-3,2,-4,3,false);
                SideWheel(1,3,-8,Wheel7);
                Native(-1,0,-6,HandStone);break;
            case 19:
                House(0,3,-14,-7,1);Porch(0,2,-7,3,false);
                foreach(int x in new[]{-7,7})foreach(int z in new[]{-12,-5}){
                    Post(x,z,0,3);
                    Band(x-2,x+2,3,z-1,z+1,"O");Band(x-1,x+1,4,z-1,z+1,"O");
                    Put(x,5,z,"O");Put(x+1,2,z,"R");
                }
                Garden(3,-2);Native(-3,0,-4,Chest);break;
            case 20:
                House(0,5,-15,-5,2,gallery:true);Porch(0,4,-5,4,true);
                foreach(int x in new[]{-7,7}){
                    House(x,2,-10,-6,2,roof:false,sharedStair:true);
                    int join=Math.Sign(x)*5;
                    foreach(int h in new[]{0,4})for(int y=h;y<h+3;y++)Native(join,y,-8,Air);
                    for(int i=-2;i<=2;i++)foreach(int s in new[]{-2,2}){
                        Post(x+i,-8+s,8,10,Math.Abs(i)==2?"D":"pane");
                        Post(x+s,-8+i,8,10,Math.Abs(i)==2?"D":"side");
                    }
                    Band(x-2,x+2,10,-10,-6,"D");Hipped(x,-8,3,11);
                    Post(x,-8,15,16,"pole");Put(x+1,16,-8,"cloth");
                }
                foreach(int x in new[]{-2,2})Post(x,-1,4,7,"D");
                Gable(0,2,-5,-1,8);Band(-1,1,9,-4,-4,"cloth");Native(0,0,-9,Table);break;
            case 21:
                House(-2,4,-13,-5,1);Stall(5,-4,3,true);Stack(-5,-8,10);
                Native(-4,0,-7,Oven);Native(-3,0,-7,Oven);Native(-1,0,-6,Table);
                Porch(-2,2,-5,3,false);break;
            case 22:
                House(0,5,-14,-6,2,false,false,gallery:true);LongRoof(0,5,-14,-6,8);Gable(0,2,-8,-5,8);Porch(0,5,-6,4,true);Garden(7,-4);Garden(-7,-4);
                foreach(int x in new[]{-3,3})foreach(int z in new[]{-9,-12}){
                    Band(x,x,0,z,z+1,"cap");Put(x,0,z,"H");
                }
                Band(-1,1,9,-4,-4,"R");Post(0,-4,8,10,"R");break;
            case 23:
                House(0,6,-13,-5,1,true,false);LongRoof(0,6,-13,-5,4);
                foreach(int x in new[]{-6,-2,2,6}){
                    Band(x,x,0,-13,-4,"railZ");Post(x,-4,0,3,"D");
                }
                foreach(int x in new[]{-4,0,4})Band(x-1,x+1,0,-13,-11,"Q");
                Native(-7,0,-4,Chest);break;
            case 24:Barracks();break;
            case 25:SawMill();break;
            case 26:Glassworks();break;
            case 27:Apiary();break;
            case 28:Library();break;
            case 29:Alchemist();break;
        }
    }
}
