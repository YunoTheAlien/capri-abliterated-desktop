using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public const int LandingPool=RiverProfile.Sea-64;
    public const int DescentLength=1680;
    public const int BasinSeed=81725;
    // A side trail wraps around the bluff. Both arms meet on the same
    // landing, even when the drop is an odd number of blocks.
    public readonly record struct Bluff(int Origin,int Top,int Bottom,int Span,int Offset){
        public uint Landings {get;init;}
        public int Reach=>(Top-Bottom+1)/2+System.Numerics.BitOperations.PopCount(Landings);
        public int Steps(int u){
            u=Math.Clamp(u,0,Reach);
            return u-System.Numerics.BitOperations.PopCount(Landings&((1u<<u)-1));
        }
        public int Arm(int u)=>Span-(Span-5)*Math.Clamp(u,0,Reach)/Reach;
        public int Edge=>Origin-Reach-9;
        public bool Trail(int x){
            int u=Origin-x;
            return u<=Reach+2 && (Math.Abs(Math.Abs(Offset)-Arm(u))<=2 ||
                u>=Reach && Math.Abs(Offset)<=5);
        }
        public int Ground(int x,double noise){
            int u=Math.Clamp(Origin-x,0,Reach);
            int steps=Steps(u);
            int upper=Top-Math.Min(steps,(Top-Bottom)/2),lower=Bottom+steps;
            int arm=Arm(u);
            if(Offset< -arm-2)return Math.Min(Top,upper+(-Offset-arm-2)*5);
            if(Offset>arm+2)return Math.Max(Bottom,lower-(Offset-arm-2)*5);
            // Leave a broken stone face between the two walkable ledges.
            return Offset<Math.Round(2*noise)?upper:lower;
        }
    }

    // Follow the same river downstream in five lanes. Each side has an
    // inner shelf and an outer one with its own erosion front and height.
    public readonly record struct Banks(int OuterLeft,int Left,int Right,int OuterRight){
        public int High=>Math.Max(Math.Max(OuterLeft,Left),Math.Max(Right,OuterRight));
        public int Low=>Math.Min(Math.Min(OuterLeft,Left),Math.Min(Right,OuterRight));
        public int Bed(int river,bool left,double distance){
            double t=Math.Clamp(distance*2,0,2);
            int inside=left?Left:Right,outside=left?OuterLeft:OuterRight;
            int a=t<1?river:inside,b=t<1?inside:outside;
            if(t>=1)t--;
            return a+(int)Math.Round((b-a)*t*t*(3-2*t));
        }
    }
    public readonly record struct Passage(int X,int Z,int Floor,int Radius,int Height){
        public int Stream=>Floor;
        public int Depth {get;init;}
        public int Run {get;init;}
        public bool MainLip {get;init;}
        public Bluff? Cliff {get;init;}
        public Banks Shelves {get;init;}
        public Spring? Pools {get;init;}
        public int Bank {get;init;}
        public double Bend {get;init;}
        public int High=>Math.Max(Math.Max(Floor,Shelves.High),Cliff?.Top??Floor);
        public int Low=>Math.Min(Math.Min(Floor-Depth,Shelves.Low),Cliff?.Bottom??Floor);
        public bool Channel(int x)=>x>=X+2 && x<=X+Bank;
        public bool Beach(int x)=>Run>=4 && x>X+Bank && x<=X+Bank+2;
        public bool Path(int x)=>Math.Abs(x-X)<=4 || Beach(x) || x<=X && Cliff is {} bluff && bluff.Trail(x);
        public int WaterDepth(int x){
            // The deep thread follows the outside of a bend. Keep the
            // impact pool deep under the entire incoming sheet.
            double across=(x-X-2d)/(Bank-2);
            double cut=.5+.31*Bend;
            int shallow=(int)Math.Round((Depth-1)*Math.Pow(Math.Abs(across-cut)*1.55,2));
            return Math.Max(Run is >=0 and <=5?5:1,Depth-shallow);
        }
    }
    Passage[]? descent;
    public Passage DescentAt(int distance)=>(descent??=MakeDescent())[distance];

    readonly record struct Fall(int Lip,int Top,int Bottom,int Reach){
        public int Drop=>Top-Bottom;
    }

    Fall[] RiverFalls(){
        // Start from an irregular layout. Keep the main flats and the gentle
        // first crossing while moving the shorter runs and falls between them.
        int[] runs=[69,28,50,34,120,42,26,90,25,54,66,250,46,24,65,31,39,350,29,50,30,36];
        int[] drops=[12,21,15,28,22,29,23,17,27,16,30,19,25,20,14,24,13,18,31,20,32,26];
        int[] major=[0,2,4,7,11,14,17];
        int lip=0,shift=0;
        for(int i=0;i<runs.Length;i++){
            lip+=runs[i];
            int reach=Array.IndexOf(major,i);
            if(reach<0 || reach==0 || Seed==BasinSeed)continue;
            int offset=(int)Math.Round(6*Profile.GroveNoise(lip/65d,reach*.77,2033));
            runs[i]+=offset-shift;
            shift=offset;
        }
        // A blind shuffle can produce matching steps. Only keep exchanges
        // that preserve both neighbouring contrasts and the total head/run.
        void Vary(int[] values,int contrast,int salt){
            bool Fits(int i)=>(i==0 || Math.Abs(values[i]-values[i-1])>=contrast) &&
                (i==values.Length-1 || Math.Abs(values[i]-values[i+1])>=contrast);
            for(int pass=0;pass<3;pass++)
            for(int i=1;i<values.Length;i++){
                int j=1+(int)(Profile.Hash(i,pass,0,salt)*(values.Length-1));
                if(i==j || values==runs && (major.Contains(i) || major.Contains(j)))continue;
                (values[i],values[j])=(values[j],values[i]);
                if(!Fits(i) || !Fits(j))(values[i],values[j])=(values[j],values[i]);
            }
        }
        Vary(runs,6,2031);
        Vary(drops,4,2032);
        var falls=new Fall[runs.Length];
        int top=LandingPool;
        lip=0;
        for(int i=0;i<falls.Length;i++){
            lip+=runs[i];
            int bottom=top-drops[i];
            falls[i]=new(lip,top,bottom,Array.IndexOf(major,i));
            top=bottom;
        }
        return falls;
    }

    int[] SideProfile(Fall[] falls,int lane){
        var beds=new int[DescentLength+1];
        int start=0,level=LandingPool;
        for(int i=0;i<falls.Length;i++){
            var f=falls[i];
            int before=f.Lip-(i==0?0:falls[i-1].Lip);
            int after=(i+1==falls.Length?DescentLength:falls[i+1].Lip)-f.Lip;
            // Cut into the outside wall first, leaving a resistant shoulder
            // opposite. The two outer cuts can migrate further upstream.
            int direction=Profile.GroveNoise(f.Lip/91d,0,2721)<0?-1:1;
            bool early=lane*direction<0;
            double retreat=(Math.Abs(lane)==2?.28:.11)+.08*Profile.Hash(i,lane,0,2722);
            int edge=f.Lip+(int)Math.Round((early?-before:after)*retreat);
            int shoulder=5+(int)(10*Profile.Hash(i,lane,0,2723));
            int bed=f.Bottom+((lane is -2 or 1)^(i%2==0)?shoulder:-shoulder);
            bed=Math.Max(GroveLake,bed);
            int half=Math.Min(Math.Min(before,after)/8,4+(int)(9*Profile.Hash(i,lane,0,2724)));
            for(int d=start;d<=edge+half;d++){
                double t=Math.Clamp((d-edge+half)/(2d*half),0,1);
                beds[d]=level+(int)Math.Round((bed-level)*t*t*(3-2*t));
            }
            start=edge+half+1;level=bed;
        }
        for(int d=start;d<=DescentLength;d++){
            double t=Math.Clamp((DescentLength-d)/45d,0,1);
            beds[d]=GroveLake+(int)Math.Round((level-GroveLake)*t);
        }
        return beds;
    }

    Passage[] MakeDescent(){
        var route=new Passage[DescentLength+1];
        var falls=RiverFalls();
        var outerLeft=SideProfile(falls,-2);var left=SideProfile(falls,-1);
        var right=SideProfile(falls,1);var outerRight=SideProfile(falls,2);
        int outlet=(int)Math.Round(RiverAxis(WellZ-DescentLength))-3;
        var axis=new int[route.Length];
        for(int d=0;d<=DescentLength;d++){
            double bend=Profile.GroveNoise(d/148d,0,7283)*38+Profile.GroveNoise(0,d/54d,7284)*7;
            double exit=Math.Clamp((d-DescentLength+100)/100d,0,1);
            int x=(int)Math.Round(bend*Math.Clamp((d-24)/86d,0,1)*(1-exit)+outlet*exit);
            axis[d]=d==0?0:Math.Clamp(x,axis[d-1]-1,axis[d-1]+1);
        }
        // Do not let a tight last bend miss the outlet by one column.
        axis[DescentLength]=outlet;
        for(int d=DescentLength-1;d>=0;d--)axis[d]=Math.Clamp(axis[d],axis[d+1]-1,axis[d+1]+1);
        int passed=0;
        for(int d=0;d<=DescentLength;d++){
            if(passed<falls.Length && d==falls[passed].Lip)passed++;
            var previous=passed==0?default:falls[passed-1];
            int floor=passed==0?LandingPool:previous.Bottom;
            int run=passed==0?DescentLength:d-previous.Lip;
            int ahead=passed==falls.Length?DescentLength:falls[passed].Lip-d;
            double bend=Math.Clamp((2*axis[d]-axis[Math.Max(0,d-9)]-axis[Math.Min(DescentLength,d+9)])/6d,-1,1);
            double throat=Math.Clamp(1-ahead/14d,0,1);
            // A narrow lip opens to a scoured bowl, then a shallow tail.
            int length=19+previous.Drop/7;
            double scour=Math.Clamp((length-run)/(double)(length-5),0,1);
            double flare=scour*Math.Min(1,(run+1)/6d);
            double grain=Profile.GroveNoise(d/32d,0,2036);
            int bank=(int)Math.Round(7+grain*2+Math.Abs(bend)*2+flare*8-throat*3);
            bank=Math.Clamp(bank,4,17);
            int depth=(int)Math.Round(2.4+Math.Abs(bend)*1.8+scour*(3+previous.Drop/32d)-throat);
            int width=(int)Math.Round(30+grain*6+flare*9+Math.Abs(bend)*4-throat*3);
            var banks=new Banks(outerLeft[d],left[d],right[d],outerRight[d]);
            int height=19+(int)(11*flare+9*Profile.GroveNoise(d/62d,0,2037));
            height+=Math.Max(0,(int)Math.Round(previous.Drop*Math.Clamp((42-run)/22d,0,1)));
            route[d]=new(axis[d],WellZ-d,floor,Math.Max(bank+14,width),height){
                Run=run<length?run:-1,MainLip=run==0 && previous.Reach>=0,
                Depth=Math.Clamp(depth,1,9),Bank=bank,Bend=bend,Shelves=banks
            };
        }
        // Fit the existing dry trails after the full river is known. Short
        // reaches can contain the tail of one pool and the next approach.
        for(int i=0;i<falls.Length;i++){
            var f=falls[i];
            int before=f.Lip-(i==0?0:falls[i-1].Lip);
            int after=(i+1==falls.Length?DescentLength:falls[i+1].Lip)-f.Lip;
            // Adjacent turns need separate landings. Each arm can move
            // at most one row per block of its horizontal run.
            int span=Math.Min(Math.Min(before,after)/2-4,Math.Min(5+(f.Drop+1)/2,
                14+(int)(Profile.Hash(i+1,0,0,2034)*6)));
            int first=f.Lip-span-3,last=f.Lip+span+3;
            int origin=int.MaxValue;
            for(int d=first;d<=last;d++)origin=Math.Min(origin,route[d].X-3);
            // Uneven stretches of flat trail between drops. Keep both arms
            // connected and leave the landing itself level across its full width.
            uint rests=0;
            if(RegionalTerrain){
                int half=(f.Drop+1)/2;
                for(int u=1,leg=0;u<half;leg++){
                    u+=1+(int)(4*Profile.Hash(i,leg,0,2731));
                    if(u>=half)break;
                    int length=1+(int)(3*Profile.Hash(i,leg,0,2732));
                    int at=u+System.Numerics.BitOperations.PopCount(rests);
                    if(at+length+half-u>30)break;
                    rests|=((1u<<length)-1)<<at;
                }
            }
            for(int d=first;d<=last;d++)
                route[d]=route[d] with {Cliff=new Bluff(origin,f.Top,f.Bottom,span,d-f.Lip){Landings=rests}};
        }
        PlaceSprings(route,falls);
        return route;
    }

    // The map and the generator sample the same shelf, without loading
    // unvisited regions to find the water or the height of a waypoint.
    public readonly record struct Shelf(int Bed,int Roof,int Rise,bool Wet,Tile Soil){
        public int Surface {get;init;}
        public int WaterTop {get;init;}
        public bool Mineral {get;init;}
    }
    public Shelf DescentShelf(int x,int z){
        int d=WellZ-z;
        if(!CrystalZone || d is < -32 or >DescentLength)return default;
        var p=DescentAt(Math.Max(0,d));
        double side=Math.Abs(x-p.X);
        double noise=Profile.Glow(x,z);
        bool bluff=p.Cliff.HasValue && x<p.X;
        var cliff=p.Cliff.GetValueOrDefault();
        int width=bluff?Math.Max(p.Radius,p.X-cliff.Edge):p.Radius;
        double jag=RegionalTerrain && d>32 && side>width-9 && !p.Path(x)?
            Profile.GroveNoise(x/5d,z/8d,2781)*2.4+Profile.GroveNoise(x/3d,z/3d,2782):0;
        double r=side/(width+2*noise+jag);
        double distance=WellDistance(x,z);
        if(d<32)r=Math.Min(d<0?2:r,distance/(30+2*noise));
        if(r>=1)return default;
        bool path=p.Path(x);
        bool bowl=distance<=19;
        bool stream=d>=12 && p.Channel(x);
        // The banks divide into two galleries per side. Carry the low-water
        // line through the middle and warp each bank with the local rock.
        int bank=x<p.X?3:p.Bank+2;
        double across=Math.Clamp((side-bank)/(width-bank-2d),0,1);
        double lane=Math.Clamp(across+.09*noise*Math.Sin(across*Math.PI),0,1);
        double rock=Profile.GroveNoise(x/22d,z/51d,2772);
        int floor=p.Shelves.Bed(p.Floor,x<p.X,lane);
        if(!path && across>0){
            double pits=RegionalTerrain?Math.Max(0,Profile.GroveNoise(x/6d,z/9d,2783)-.26)*4:0;
            int ripple=(int)Math.Round((noise*2+rock*4-pits)*Math.Min(1,across*5));
            floor=Math.Max(GroveLake,floor+ripple);
        }
        if(bluff && x<=cliff.Origin){
            int ledge=cliff.Ground(x,noise);
            int u=cliff.Origin-x;
            int gap=Math.Abs(Math.Abs(cliff.Offset)-cliff.Arm(u));
            double weight=cliff.Trail(x)?1:Math.Clamp((7-gap)/5d,0,1)*Math.Clamp((cliff.Reach+6-u)/4d,0,1);
            floor+=(int)Math.Round((ledge-floor)*weight);
        }
        if(path && (!bluff || x>=cliff.Origin))floor=p.Floor;
        if(bowl)floor=LandingPool-1-(int)((19-distance)*.26);
        if(stream)floor=Math.Min(floor,p.Stream-p.WaterDepth(x));
        if(p.Pools is {} spring && x>p.X+p.Bank)
            return SpringShelf(p,spring,x,d,floor,noise);

        // Leave occasional limestone ribs between the inner and outer
        // passages. Cross-cuts open again where the rock is less resistant.
        double ridge=Math.Clamp(1-Math.Abs(lane-.73)*10,0,1);
        double rib=path || stream || bowl || d<45?0:ridge*Math.Clamp((rock+.1)*2,0,1);
        if(rib>.74)return default;
        int rise=floor-p.Floor;
        int roof=p.Floor+p.Height+(int)(4*noise);
        if(across>0){
            double headroom=13+8*Profile.GroveNoise(x/31d,z/45d,2773)+3*noise;
            double slot=Math.Max(0,Profile.GroveNoise(x/16d,z/26d,2774)-.43);
            headroom+=100*slot*slot;
            int arch=Math.Min(-9,floor+(int)Math.Clamp(headroom,6,53));
            roof+=(int)Math.Round((arch-roof)*Math.Min(1,across*2.5));
        }
        roof=Math.Min(-9,Math.Max(roof,floor+6));
        if(rib>0)roof=floor+Math.Max(3,(int)((roof-floor)*(1-rib)));
        if(stream && p.Run==0)roof=Math.Max(roof,DescentAt(d-1).Floor+8);
        if(roof-floor<3)return default;
        bool night=GlowingBank(x,z,d);
        Tile soil=!path && (rib>.3 || Math.Abs(rise)>17)?GrottoStone:night?GlowSoil:Grass;
        int top=p.Stream;
        if(stream && d>12){
            var prior=DescentAt(d-1);
            if(prior.Channel(x))top=prior.Stream;
        }
        return new(floor,roof,rise,bowl || stream,soil){Surface=p.Stream,WaterTop=top};
    }

    // Cut blind pockets from the exposed face. Each depth samples the
    // same mouth, so a pocket cannot begin as a sealed void in solid rock.
    void CutRecess(ChunkData data,int x,int y0,int z,Passage row,Shelf here){
        int sx=here.Roof==0?Math.Sign(row.X-x):0;
        int sz=sx==0?-1:0;
        for(int depth=1;depth<=3;depth++){
            int a=x+depth*sx,b=z+depth*sz;
            var mouth=DescentShelf(a,b);
            if(mouth.Roof==0 || here.Roof!=0 && mouth.Bed>=here.Bed-4)continue;
            if(mouth.Wet || mouth.Mineral || mouth.Roof<=y0+1)return;
            int bottom=Math.Max(y0,mouth.Bed+2);
            int top=Math.Min(y0+15,mouth.Roof-2);
            if(here.Roof!=0)top=Math.Min(top,here.Bed-3);
            for(int y=bottom;y<=top;y++){
                double pocket=Profile.GroveNoise((a+b*.47)/6d,(y-b*.23)/4d,2784)
                    +.39*Profile.GroveNoise((b-a*.31)/3d,(y+a*.19)/2d,2785);
                if(pocket>.12+.23*(depth-1))data.Put(x,y,z,Air);
            }
            return;
        }
    }

    bool GlowingBank(int x,int z,int d){
        if(d<=94)return false;
        const int deep=DescentLength*73/100;
        if(d>=deep)return true;
        return (d-94)/(double)(deep-94)>.5+.44*Profile.GroveNoise(x/19d,z/22d,213)+.22*Profile.Glow(x,z);
    }

    void CarveDescent(ChunkData data,int x0,int y0,int z0){
        if(y0>LandingPool+48 || y0+15<GroveLake-12 || x0>128 || x0+15< -136 ||
           z0>WellZ+32 || z0+15<WellZ-DescentLength)return;
        for(int z=z0;z<z0+16;z++){
            int d=WellZ-z;
            if(d is < -32 or >DescentLength)continue;
            var p=DescentAt(Math.Max(0,d));
            int lining=p.Low-7;
            int ceiling=Math.Max(p.Floor+p.Height+6,p.High+61);
            int border=RegionalTerrain?10:2;
            if(y0>ceiling || y0+15<lining-7 || x0>p.X+p.Radius+border ||
               x0+15<Math.Min(p.X-p.Radius,p.Cliff?.Edge??p.X)-border)continue;
            for(int x=x0;x<x0+16;x++){
                var shelf=DescentShelf(x,z);
                var (floor,roof,rise,wet,soil)=shelf;
                if(roof==0){
                    if(RegionalTerrain && d>32 && Math.Abs(p.X-x)<=p.Radius+10)
                        CutRecess(data,x,y0,z,p,shelf);
                    continue;
                }
                double distance=WellDistance(x,z);
                bool opening=distance<=30 && Rim(x,z).Lip<0;
                bool waterfall=distance<=19 && Rim(x,z) is (>=0 and <1.4,<RiverProfile.Sea);
                bool path=p.Path(x) && d>=18 || shelf.Mineral;
                bool night=soil==GlowSoil;
                double r1=Profile.Hash(x,0,z,2134);
                Tile sprout=path || wet || soil==GrottoStone || rise>5?Air:night?r1 switch{
                    <.007=>StarAppleBush,<.014=>StarBerryBush,<.021=>StarPotatoes,<.028=>StarCarrots,
                    <.056=>Starcap,<.12=>GlowFern,<.15=>PrismCluster,_=>Air
                }:r1<.15?Tuft:r1<.17?Flower:Air;
                int baseY=Math.Min(floor-2,lining-2);
                for(int y=Math.Max(y0,baseY);y<=Math.Min(y0+15,roof+1);y++){
                    if((opening || waterfall) && y>LandingPool)continue;
                    if(y>=roof && roof<=GroveRoof)continue;
                    Tile t=y<floor?GrottoStone:y==floor?wet?GrottoStone:soil:
                        wet && y<=shelf.WaterTop?Water:y==floor+1?sprout:y>=roof?GrottoStone:Air;
                    // Project irregular ribs from the high bank towards the
                    // plunge pool. Leave space below and never bridge a stream.
                    if(RegionalTerrain && t==Air && !wet && !shelf.Mineral && p.Run is >=0 and <4 &&
                        y>=floor+5 && y<roof-1 && p.Cliff is {} edge && y<edge.Top-1){
                        int lip=z+p.Run+1;
                        double rib=Profile.GroveNoise(x/7d,(y+lip*.17)/5d,2786)
                            +.46*Profile.GroveNoise((x+y*.24)/3d,(y-lip*.21)/3d,2787);
                        if(rib>.02+.24*p.Run){
                            var back=DescentShelf(x,lip);
                            if(back.Bed>=y+1 && back.Roof!=0 && !back.Wet && !back.Mineral)t=GrottoStone;
                        }
                    }
                    data.Put(x,y,z,t);
                }
                // Excavate after the lining pass so the solid bank cannot refill its pockets.
                if(RegionalTerrain && d>32 && !shelf.Mineral && !wet && floor>=y0+3 && floor<y0+56)
                    CutRecess(data,x,y0,z,p,shelf);
            }
        }
        DescentTrees(data,x0,y0,z0);
    }

    // Shared damp patches favour clusters, with a separate roll per trunk.
    bool Trailing(int x,int z,double density)=>Profile.Hash(x,0,z,4401)<
        Math.Clamp(.09+.45*density+.5*Profile.GroveNoise(x/48d,z/48d,4402),.06,.72);

    // Roots outside the current region can still overhang its edge.
    void DescentTrees(ChunkData data,int x0,int y0,int z0){
        for(int d=Math.Max(0,WellZ-z0-18);d<=Math.Min(DescentLength,WellZ-z0+3);d++){
            var p=DescentAt(d);
            if(p.High+24<y0 || p.Low-6>=y0+16 || p.Radius<16)continue;
            for(int x=x0-3;x<=x0+18;x++){
                int side=Math.Abs(x-p.X);
                if(side<6 || (x>p.X && side<=7) || side>p.Radius*.61 || WellDistance(x,p.Z)<22 ||
                   Profile.Hash(x,0,p.Z,312)>.032)continue;
                if(p.Pools is {} pools && x>=pools.X-5 && Math.Abs(d-pools.Distance)<15)continue;
                var root=DescentShelf(x,p.Z);
                if(root.Roof==0 || root.Wet || root.Mineral || p.Path(x) || root.Soil==GrottoStone || root.Roof-root.Bed<12)continue;
                bool glow=root.Soil==GlowSoil;
                bool trailing=Trailing(x,p.Z,Math.Clamp((p.Radius-16)/20d,0,1));
                int h=5+(int)(4*Profile.Hash(x,0,p.Z,611));
                for(int u=Math.Max(x-3,x0);u<=Math.Min(x+3,x0+15);u++)
                for(int v=Math.Max(p.Z-3,z0);v<=Math.Min(p.Z+3,z0+15);v++){
                    var row=DescentAt(Math.Clamp(WellZ-v,0,DescentLength));
                    if(row.Path(u) || row.Channel(u))continue;
                    int dist=(x-u)*(x-u)+(v-p.Z)*(v-p.Z);
                    for(int j=1;j<=h+2;j++){
                        int y=root.Bed+j;
                        if(y<y0 || y>=y0+16)continue;
                        var old=data[ChunkData.Index(u,y,v)];
                        if(trailing && dist is >=7 and <=10 && j<h && j>=h-3 &&
                           old==Air && Profile.Hash(u,h,v,4403)<.24)
                            data.Put(u,y,v,Lightvine);
                        if(dist==0 && j<h){
                            if(old!=Water && old!=GrottoStone)data.Put(u,y,v,glow?Starwood:Log);
                        }else if(j>=h-2 && dist+(j-h)*(j-h)*2<=10 && old==Air)
                            data.Put(u,y,v,glow?StarLeaves:Leaves);
                    }
                }
            }
        }
    }
}
