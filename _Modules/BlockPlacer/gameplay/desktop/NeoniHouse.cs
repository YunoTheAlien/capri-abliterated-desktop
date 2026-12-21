using System.IO;

namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Keep the exported coordinates for per-floor edits. Stack the same parts for walking.
    // The source is a fresh DiveWorld export.
    static (string,float,float,float,float)[] HomeViews=>[
        ("Entry",5.52f,9.45f,-.20f,-.22f),("Kitchen",4.57f,3.93f,-.42f,-.35f),
        ("Dining",1.36f,4.63f,.82f,-.39f),("Lounge",5.36f,8.43f,-.81f,-.35f),
        ("Bathroom",9.29f,.72f,.41f,-.43f),("Laundry",9.6f,2.62f,.65f,-.36f),
        ("Bedroom",9.43f,9.38f,.39f,-.34f),("Studio",14.46f,5.53f,-.07f,-.31f),
        ("Basement",12.62f,7.51f,-.24f,-.23f),("Upper room",12.5f,5.48f,.49f,-.21f),
        ("Stair hall",14.5f,7.7f,MathF.PI,-.22f),("Cellar landing",14.5f,14.21f,.33f,-.19f),
        ("Upper landing",13.56f,14.21f,-.32f,-.2f),("Study",11.46f,3.99f,-1.02f,-.25f),
        ("Sitting room",11.42f,6.51f,-1.62f,-.34f)];
    internal static int ViewRise(int index)=>index switch{8 or 11=>-3,9 or 12 or 13 or 14=>3,_=>0};
    internal record Site(int Key,string Finish,string Kind,int Turn,int W,int D,string[] Edges){
        internal int Level=>(Key/10000) switch{9=>4,3=>5,19=>6,var level=>level};
        internal int X=>Key%100+(Level switch{0=>-14,1=>5,4 or 6=>-16,5=>-12,_=>14});
        internal int Z=>Level==0 && X>=7 && Key<1100
            ?Key/100-(Key<700?3:Key<800?8:9):Key/100%100-(Level switch{0=>7,5=>0,_=>11});
        internal bool Interior=>Kind is not ("wall" or "open-oak-door");
    }
    internal static Dictionary<int,Site> Layout(){
        var source=DesktopNeon.Residents.ResidentAssets.FileFor("World","NeoniHouse.txt");
        using var reader=new StreamReader(File.Exists(source)
            ?File.OpenRead(source)
            :typeof(KyotoKitchen).Assembly.GetManifestResourceStream("NeoniHouse.txt")!);
        var map=new Dictionary<int,Site>();
        while(reader.ReadLine() is string line){
            var a=line.Split('|');
            int k=int.Parse(a[0]);
            map.Add(k,new Site(k,a[1],a[2],int.Parse(a[3]),int.Parse(a[4]),int.Parse(a[5]),a[6..10]));
        }
        // This is a presentation layout over a fresh export. No saved
        // furniture is removed from Neoni Town. The open side of the L
        // takes the low table, with a separate chair across the tea tray.
        foreach(int key in new[]{1214,1216,1414,1416})
            map[key]=map[key] with{Kind="",W=0,D=0,Turn=0};
        map[1215]=map[1215] with{Kind="neoni-chaise",W=2,D=3,Turn=3};
        map[1217]=map[1217] with{Kind="neoni-armchair",W=1,D=1,Turn=0};
        map[1316]=map[1316] with{Kind="neoni-coffee-table",W=1,D=2,Turn=3};
        map[1515]=map[1515] with{Kind="neoni-side-lamp",W=1,D=1,Turn=0};
        for(int k=1526;k<=1530;k++)map[k].Edges[2]="";
        map[21820]=map[21820] with{Kind="wall"};
        map[21822]=map[21822] with{Kind="open-oak-door"};
        // Back the headboard onto the art wall. The bookcase now faces
        // west from the east wall, leaving the passage at the foot clear.
        map[21325]=map[21325] with{Kind="neoni-low-bookshelf",W=1,D=2,Turn=1};
        map[21122]=map[21122] with{Kind="neoni-queen-bed",W=2,D=2};
        map[21124]=map[21124] with{Kind="neoni-bedside-table",W=1,D=1};
        foreach(int k in new[]{21322,21324})map[k]=map[k] with{Kind="",W=0,D=0};
        WidenHalls(map);
        return map;
    }
    KyotoKitchen(IEnumerable<Part> parts){Parts.AddRange(parts);}
    internal static KyotoKitchen Blank()=>new(Array.Empty<Part>());
    internal static KyotoKitchen Home(int level=-1){
        if(level<0){
            var house=StackHouse(Home);
            house.Ceilings();
            house.Machiya();
            house.HouseFoundation();
            return house;
        }
        var kit=new KyotoKitchen();
        var build=Blank();
        var map=Layout();
        var walls=new HashSet<(int,int,int)>();
        var posts=new HashSet<(int,int)>();
        foreach(var s in map.Values){
            if(!s.Interior || s.Level!=level)continue;
            int x=s.X*1000,z=s.Z*1000;
            build.Anchor("floor:"+s.Key,x,0,z);
            build.Board(s.Level==1 && s.X<23 && s.Z<2?"hearth":s.Finish);
            for(int f=0;f<4;f++){
                if(f==2 && ThroughOpening(s))continue;
                int delta=new[]{-100,1,100,-1}[f];
                string edge=s.Edges[f];
                if(s.Level!=0 && map.TryGetValue(s.Key+delta,out var next) && !next.Interior)
                    edge=next.Kind=="wall"?(f==0 && s.X%3==0?"long-window":"apartment-outer"):"open-sliding-doorway";
                if(edge=="" || !walls.Add((x+(f==1?1000:0),z+(f==2?1000:0),f%2)))continue;
                if(f==0 && s.Level==1)edge="apartment-outer";
                if(f==0 && s.Level==2)edge=s.X is 33 or 38?"long-window":"apartment-outer";
                int tx=x+(f%3==0?0:1000),tz=z+(f>1?1000:0);
                build.Anchor("wall"+f+":"+s.Key,tx,0,tz,(4-f)%4);
                build.Panel(edge);
                if(edge!="deck-railing")foreach(int i in new[]{0,1000}){
                    int px=tx+(f==0?i:f==2?-i:0),pz=tz+(f==1?i:f==3?-i:0);
                    if(!posts.Add((px,pz)))continue;
                    build.Anchor("post:"+s.Key,px,0,pz);
                    build.B(-64,0,-64,128,2730,128,walnut);
                }
            }
            if(s.Kind is "" or "up" or "down")continue;
            var fitting=kit.Item(s.Kind,s.Key);
            int t=Facing(s);
            build.Anchor(s.Kind+":"+s.Key,x+((t==1 || t==2)?s.W*1000:0),0,z+(t>=2?s.D*1000:0),(4-t)%4);
            foreach(var p in fitting.Parts)build.B(p.X,p.Y,p.Z,p.W,p.H,p.D,p.Paint,p.Form);
        }
        build.Dress(level);
        build.HallBeams(level);
        build.StairHall(level);
        var feet=build.Parts.Where(p=>!p.Group.StartsWith("floor:") && p.Y<=0 && p.Y+p.H>0).ToArray();
        build.Parts.RemoveAll(p=>p.Group.StartsWith("floor:") && p.Y==-1 && feet.Any(q=>
            p.X<q.X+q.W && q.X<p.X+p.W && p.Z<q.Z+q.D && q.Z<p.Z+p.D));
        return build;
    }
    internal static int Facing(Site s)=>s.Kind switch{
        "neoni-low-bookshelf" when s.Edges[2]!="" || s.Level==1 && s.Z==6=>2,
        "neoni-television-west"=>1,"neoni-television-north"=>2,"neoni-television-east"=>3,
        "neoni-office-chair"=>(s.Turn+2)%4,_=>s.Turn};
    void Board(string finish){
        B(0,-75,0,1000,55,1000,ink);
        bool wood=finish is "wood-planks" or "floor-wood-floor";
        uint baseCoat=finish switch{
            "floor-sterile-tile"=>0xb7bcab,"floor-steel-tile"=>0x70675c,
            "floor-slate-tile"=>0x806851,"floor-wood-floor"=>0x965b35,"hearth"=>0x615955,_=>0x845234};
        int n=wood?5:2;
        for(int i=0;i<n;i++)for(int j=0;j<(wood?1:2);j++){
            int x=j*500,z=i*1000/n,width=wood?1000:500;
            uint c=Tone(baseCoat,random.Next(-11,12));
            B(x+2,-20,z+2,width-4,20,1000/n-4,c);
            for(int k=0;k<4;k++){
                int a=x+random.Next(16,width-155);
                B(a,-1,z+23+k*(wood?46:121),random.Next(23,146),2,random.Next(3,10),Tone(c,random.Next(-20,17)));
            }
            if(wood)foreach(int a in new[]{18,973})B(a,-1,z+96,7,2,7,dark);
        }
    }
    void Panel(string edge){
        bool door=edge=="open-sliding-doorway",window=edge=="long-window";
        if(edge=="deck-railing"){
            B(56,869,-41,888,71,82,walnut);
            for(int i=0;i<7;i++)B(72+i*136,0,-24,46,869,48,cedar);
            return;
        }
        B(64,2450,-48,872,280,96,dark);
        B(71,2420,48,858,64,21,cedar);
        if(door){B(64,2100,-41,872,350,82,dark);B(64,2095,41,872,34,21,honey);return;}
        B(64,0,-34,872,980,68,0x573429);
        for(int i=0;i<8;i++)B(68+i*108,70,34,102,835,11,Tone(cedar,random.Next(-27,5)));
        B(64,910,34,872,69,27,walnut);
        B(64,0,34,872,70,25,dark);
        B(64,980,-34,872,1470,66,window?0xe6c798u:0xc5a275u);
        if(!window){
            B(64,2180,32,872,49,22,walnut);
            B(64,2168,54,872,17,5,honey);
            return;
        }
        for(int j=0;j<5;j++)B(92+j*193,1032,32,31,1358,22,walnut);
        for(int i=0;i<7;i++)B(64,1040+208*i,54,872,22,12,cedar);
        B(64,983,32,872,49,79,walnut);
        for(int j=0;j<3;j++){
            int a=75+j*286;
            B(a,2068+j%2*28,66,272,311-j%2*28,16,indigo);
            for(int k=0;k<5;k++)B(a+33+41*k,2140+Math.Abs(k-2)*16,82,35,14,5,gold);
        }
    }
}
