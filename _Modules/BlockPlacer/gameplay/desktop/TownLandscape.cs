using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// Paint the low ground in batches. Only actual obstructions need collision cells.
internal sealed partial class TownLandscape
{
    readonly Random rng=new(783);
    readonly Dictionary<uint,MeshGeometry3D> patches=[];
    readonly List<(uint,MeshGeometry3D)> pages=[];
    internal static readonly int[] Crossings=[-4,14,30];
    // Overlapping clearings follow the farm, quarry, river and east ridge.
    // The same contour controls the turf, the treeline and the walking limit.
    static readonly (int x,int z,int rx,int rz)[] Glades=[
        (-48,9,28,35),(-48,30,21,20),(-27,30,35,32),(-17,-8,29,34),
        (8,4,36,43),(35,-10,26,30),(49,16,40,45),(85,14,30,36),
        (93,33,24,23),(74,43,27,29),(37,40,31,34),(2,39,47,34),
        (-60,-54,29,35),(-44,-27,28,33),(-30,-60,25,36),
        (-8,-46,32,34),(9,-66,23,35),(29,-52,24,35),(27,-28,25,30),
        (-58,84,27,33),(-38,94,24,32),(-40,57,29,31),(-8,81,33,37),
        (11,103,26,29),(28,80,27,40)];
    internal static double Inland(double x,double z){
        double u=x+2.6*Math.Sin(.18*z)+1.2*Math.Sin(.39*z+.12*x)+.6*Math.Sin(.83*z-.29*x);
        double v=z+2.3*Math.Sin(.16*x+.09*z)+1.5*Math.Cos(.31*x-.14*z)+.7*Math.Cos(.81*x+.48*z);
        double depth=double.NegativeInfinity;
        foreach(var g in Glades){
            double dx=(u-g.x)/g.rx,dz=(v-g.z)/g.rz;
            depth=Math.Max(depth,(1-Math.Sqrt(dx*dx+dz*dz))*Math.Min(g.rx,g.rz));
        }
        return depth;
    }
    const int Top=-110,Bottom=140;
    // Leave the harbour straight against its piers. Above and below the
    // bridge approaches let both banks turn together.
    internal static int WestBank(int z){
        double t=z< -8?(-8-z)*.139:z>43?(z-43)*.16:0;
        return 46+(int)Math.Round((z<0?-1:1)*(2.6*Math.Sin(t)+2*Math.Sin(.49*t)));
    }
    MeshGeometry3D Page(uint color){
        if(!patches.TryGetValue(color,out var mesh) || mesh.Positions.Count>=16000){
            patches[color]=mesh=new();pages.Add((color,mesh));
        }
        return mesh;
    }
    void Patch(double x,double y,double z,double w,double d,uint color){
        var mesh=Page(color);
        int k=mesh.Positions.Count;
        mesh.Positions.Add(new(x,y,z));mesh.Positions.Add(new(x,y,z+d));
        mesh.Positions.Add(new(x+w,y,z+d));mesh.Positions.Add(new(x+w,y,z));
        foreach(int v in new[]{0,1,2,0,2,3})mesh.TriangleIndices.Add(k+v);
    }
    // The gravel haul road stays west of the mill. Board deliveries leave
    // through the east gate. The pedestrian frontage is a separate loop.
    internal static bool Road(double x,double z)=>
        LaneRoad(x,z) ||
        x>=78 && x<90 && z>=-9 && z< -5 ||
        x>=86 && x<91 && z>=-6 && z<0 ||
        x>=-62 && x< -58 && z>=14 && z<25 ||
        x>=-61 && x< -54 && z>=21 && z<25 ||
        x>=-59 && x< -54 && z>=24 && z<33 ||
        x>=64 && x<68 && z>=-11 && z< -5 ||
        x>=66 && x<80 && z>=-11 && z< -7 ||
        x>=-52 && x< -48 && z>=5 && z<21 ||
        x>=-61 && x< -48 && z>=13 && z<17 ||
        x>=-52 && x< -26 && z>=18 && z<22 ||
        x>=-32 && x< -28 && z>=14 && z<21 ||
        z>=14 && z<18 && x>=-31 && x<44 ||
        z>=-7 && z<40 && (x>=-10 && x< -6 || x>=24 && x<28) ||
        z>=37 && z<41 && x>=-40 && x<46 ||
        z>=41 && z<46 && x>=-20 && x< -16 ||
        z>=41 && z<47 && (x>=-1 && x<3 || x>=16 && x<20 || x>=36 && x<40) ||
        z>=-12 && z< -5 && (x>=4 && x<8 || x>=30 && x<34) ||
        z>=-8 && z< -4 && x>=28 && x<46 ||
        x>=42 && x<46 && z>=-6 && z<41 ||
        x>=64 && x<68 && z>=-6 && z<42 ||
        x>=64 && x<103 && (z>=16 && z<20 || z>=38 && z<42) ||
        x>=74 && x<79 && z>=13 && z<47 ||
        x>=85 && x<89 && z>=16 && z<40 ||
        x>=93 && x<97 && z>=34 && z<40 ||
        x>=42 && x<68 && Crossings.Any(mid=>Math.Abs(z-mid)<2) ||
        z>=18 && z<22 && x>=42 && x<46 ||
        x>=32 && x<39 && z>=36 && z<38 ||
        z>=20 && z<24 && x>=14 && x<26 ||
        z>=17 && z<21 && x>=14 && x<18 ||
        z>=-8 && z< -4 && x>=-21 && x<28 ||
        z>=-12 && z< -5 && x>=-21 && x< -17 ||
        z>=6 && z<10 && x>=-7 && x<26 ||
        z>=10 && z<16 && (x>=-18 && x< -15 || x>=5 && x<9 || x>=14 && x<18 || x>=34 && x<37);
    internal static Model3D Make(Valley land,HashSet<Cell> occupied,List<(int,int)> outline)=>
        new TownLandscape().Build(land,occupied,outline);
    Model3D Build(Valley land,HashSet<Cell> occupied,List<(int,int)> outline){
        var scene=new Model3DGroup();
        Sculpt(land,occupied);
        QuarryBluff();
        Rigging();
        uint[] floor=[0x35462e,0x3f5031,0x394b30,0x4a5733,0x425432,0x344933,0x485835];
        var candidates=new List<(int x,int z)>();
        var scatter=new Random(1881);
        for(int z=Top;z<Bottom;z++)for(int x=-98;x<125;x++){
            double depth=Inland(x+.5,z+.5);
            if(depth<0)continue;
            if(depth<2)outline.Add((x,z));
            if(x>=WestBank(z) && x<Bank(z)){
                Water(x,z);continue;
            }
            if(Shore(x,z) || KyotoKitchen.InCut(x,z) || occupied.Contains(new Cell(x,KyotoKitchen.Floor-1,z)))continue;
            bool road=Road(x+.5,z+.5);
            bool canopy=depth<Thicket(x,z)+rng.Next(-2,3) || Coppice(x,z) || Fringe(x,z);
            if(canopy && !road && depth>=1 && !(x is >=85 and <=101 && z is >=-1 and <=14))
                candidates.Add((x,z));
            Ground(x,-.002,z,1,road?Surface.Trail:canopy?Surface.Shade:Surface.Grass);
            if(!road && !Raised(x,z))Undergrowth(x,z,canopy);
            if(!road)continue;
            if(x is >=-62 and <=-55 && z>=18 || x>=64 && z<=-8){
                // Feather the old trail into the moss while keeping the walk clear.
                for(int j=0;j<9;j++)for(int i=0;i<9;i++){
                    double u=x+i/9d,v=z+j/9d;
                    double distance=x<0?Math.Min(Math.Abs(u+60)+Math.Max(0,v-23),
                        Math.Min(Math.Abs(v-23)+Math.Max(0,u+57),Math.Abs(u+57)+Math.Max(0,23-v))):
                        Math.Min(Math.Abs(v+9)+Math.Max(0,u-77),Math.Abs(u-66));
                    double grain=Math.Sin(u*2.7+v*.85)+Math.Cos(v*3.7-u*.69)+Math.Sin(73*u+123*v)*.67;
                    if(distance>1.09+.24*grain)Patch(u,.0011,v,1d/9,1d/9,floor[Math.Abs((int)(grain*75))%floor.Length]);
                }
                continue;
            }
            Verge(x,z);
        }
        var wood=KyotoKitchen.Blank();
        var trunks=new HashSet<(int x,int z)>();
        void Tree(int x,int z,bool fruit=false,bool grove=false){
            if(KyotoKitchen.InCut(x,z) || x is >=-45 and <=-10 && z is >=-32 and <=-26)return;
            if(x is >=-60 and <=-50 && z is >=25 and <=35 ||
                x is >=-63 and <=-56 && z is >=-5 and <=9 ||
                Raised(x,z) || !Dry(x+.5,z+.5) || Span(x+.5,z+.5,2.6) ||
                x is >=82 and <=93 && z is >=-16 and <=-2 ||
                x is >=73 and <=81 && z is >=-12 and <=-5)return;
            if(Inland(x+.5,z+.5)<1 || x>=WestBank(z) && x<Bank(z) || Road(x+.5,z+.5) ||
                occupied.Contains(new Cell(x,KyotoKitchen.Floor-1,z)) || occupied.Contains(new Cell(x,KyotoKitchen.Floor,z)))return;
            if(grove){
                for(int a=x-1;a<=x+1;a++)for(int b=z-1;b<=z+1;b++)
                    if(trunks.Contains((a,b)) || Road(a+.5,b+.5) || occupied.Contains(new Cell(a,KyotoKitchen.Floor,b)))return;
            }
            if(!trunks.Add((x,z)))return;
            int px=x*1000+rng.Next(248,753),pz=z*1000+rng.Next(248,753);
            if(grove){
                int h=Inland(x,z)>13?rng.Next(3110,5150):rng.Next(3220,7280);
                wood.WoodlandTree(px,pz,h,rng.Next(14));
            }
            else wood.ForestTree(fruit?x*1000+500:px,fruit?z*1000+500:pz,fruit?rng.Next(3750,4150):rng.Next(3110,5670),fruit?2:rng.Next(8),fruit);
            for(int j=0;j<5;j++)Patch(x-.65+j*.34,.002,z-.29+Math.Abs(j-2)*.123,.34,1.79-Math.Abs(j-2)*.25,0x35452d);
        }
        for(int x=87;x<=101;x+=4)for(int z=0;z<14;z+=4)Tree(x,z,true);
        foreach(var (x,z) in new[]{(-25,11),(-23,8),(-13,3),(-4,19),(4,20),(19,20),(28,11),(42,9),(39,20)})Tree(x,z);
        // Sample in a shuffled order so the minimum trunk spacing never
        // turns into rows. Let small groves trail inland between the lots.
        var sites=candidates.ToArray();
        scatter.Shuffle(sites);
        foreach(var (x,z) in sites){
            if(scatter.NextDouble()>.44+.25*Math.Sin(x*.29+z*.17))continue;
            Tree(x,z,grove:true);
        }
        var bank=KyotoKitchen.RiverEdge(Top,Bottom);
        scene.Children.Add(ForestDistrict.Paint(banks.Parts.Where(p=>!Crown(p)),true));
        scene.Children.Add(ForestDistrict.Paint(bank.Parts,true));
        foreach(var (p,d) in wood.Blocks(b=>b.Y==0 && b.H>1000)){
            // Dense crowns are visual. Collision is provided by the trunk.
            if(p.Y==KyotoKitchen.Floor && !occupied.Contains(p))land.SetDesign(p,d);
        }
        scene.Children.Add(ForestDistrict.Paint(wood.Parts.Where(p=>!Crown(p)),true));
        var finish=new DiffuseMaterial(Colours());
        foreach(var mesh in painted)scene.Children.Add(new GeometryModel3D(mesh,finish));
        foreach(var (color,mesh) in pages){
            var brush=new SolidColorBrush(Color.FromRgb((byte)(color>>16),(byte)(color>>8),(byte)color));
            scene.Children.Add(new GeometryModel3D(mesh,new DiffuseMaterial(brush)));
        }
        scene.Freeze();return scene;
    }
    static double Thicket(int x,int z)=>9+3*Math.Sin(.14*x+.28*z)+2.5*Math.Cos(.31*x-.13*z)+1.3*Math.Sin(.55*z);
    // Broken fingers of woodland descend between the work yards and
    // soften the ends of streets. The orchard keeps its cultivated rows.
    static readonly (int x,int z,int rx,int rz)[] Groves=[
        (-34,-2,5,9),(-59,0,5,6),(-53,33,5,8),(-42,44,7,4),
        (-24,4,4,6),(-14,0,4,3),(-16,21,6,3),(-9,48,3,6),
        (1,26,5,6),(5,30,3,3),(20,33,3,4),(19,-19,4,10),
        (33,-1,5,3),(37,22,5,3),(64,51,4,8),(64,3,3,7),
        (91,47,7,4),(101,49,4,5),(80,-6,6,4),(70,-13,5,6)];
    static bool Coppice(int x,int z){
        foreach(var g in Groves){
            double a=(x-g.x)/(double)g.rx,b=(z-g.z)/(double)g.rz;
            if(a*a+b*b<1)return true;
        }
        return false;
    }
    internal static int Bank(int z)=>Math.Max(WestBank(z)+14+(int)Math.Round(Math.Sin(z*.186)*2+Math.Sin(z*.092)),
        64-Math.Max(0,Crossings.Min(mid=>Math.Abs(z-mid))-3));
    void Water(int x,int z){
        bool shallows=x==WestBank(z) || x>=Bank(z)-2;
        uint tint=shallows?0x466d62u:0x255259u;
        Ground(x,-.46,z,1,shallows?Surface.Shallow:Surface.Deep);
        for(int i=0;i<4;i++){
            int shade=rng.Next(21);
            double width=rng.Next(64,614)/1000d;
            Patch(x+rng.Next(4,375)/1000d,-.456,z+.03+i*.24,width,rng.Next(14,101)/1000d,
                shade==0?0x739488u:tint+0x010101u*(uint)(shade/2));
        }
    }
}

internal sealed partial class KyotoKitchen
{
    internal static KyotoKitchen RiverEdge(int top,int bottom){
        var q=Blank();q.Anchor("bank");
        for(int z=top;z<bottom;z++){
            foreach(bool east in new[]{true,false}){
                int bank=east?TownLandscape.Bank(z):TownLandscape.WestBank(z);
                if(!east && TownLandscape.Mouth(z))continue;
                if(TownLandscape.Inland(bank+(east?.5:-.5),z+.5)<0)continue;
                if(east)q.B(bank*1000,-663,z*1000,978,638,1000,0x424333);
                else q.B(bank*1000-250,-616,z*1000,249,591,1000,0x504738);
                if(TownLandscape.Crossings.Any(mid=>z>=mid-2 && z<mid+2))continue;
                if(!east && z is >=18 and <22 or >=37 and <41)continue;
                int x=bank*1000-(east?240:100);
                for(int i=0;i<3;i++){
                    int y=q.random.Next(218,659);
                    q.B(x,-558,z*1000+i*333,413,y,332,Tone(0x716653,q.random.Next(-17,17)),2);
                    if(y<505 || q.random.Next(3)==0)continue;
                    for(int k=0;k<4;k++)q.B(x+84+k*61,y-558,z*1000+94+i*333+q.random.Next(125),
                        38,q.random.Next(164,691),39,Tone(0x65703c,7*k));
                }
            }
        }
        return q;
    }
    // Paint broader, older crowns on the outskirts. Keep the root in one
    // collision cell, with the shade and branches extending past that cell.
    internal void WoodlandTree(int x,int z,int height,int tone){
        Anchor("woodland",x,0,z);
        int first=Parts.Count;
        bool maple=tone<4;
        uint leaf=tone switch{0=>0x964225,1=>0x988039,2=>0x62763c,3=>0x456132,
            4 or 5=>0x2c5440,6 or 7=>0x345336,_=>0x204338};
        int layers=maple?4:6;
        int baseY=Math.Clamp(height/4,905,1660),lift=(height-baseY)/layers;
        B(-163,0,-157,326,baseY+lift,314,0x503726,2);
        int radius=random.Next(1084,1432)+(maple?285:0);
        for(int i=0;i<layers;i++){
            int r=radius-(maple?Math.Abs(i-1)*235:i*151);
            int a=random.Next(-142,143),b=random.Next(-138,139),y=baseY+lift*i;
            B(a-r,y,b-r*2/3,2*r,lift+48,4*r/3,Tone(leaf,7*i-12),2);
            B(a-r*2/3,y+79,b-r,4*r/3,lift+23,2*r,Tone(leaf,7*i-6),2);
            if(maple || i%2==0){
                int side=random.Next(2)==0?1:-1;
                B(a+side*r*3/4-r/3,y+lift/3,b-r/2,2*r/3,lift,5*r/4,Tone(leaf,7*i+3),2);
            }
        }
        if(random.Next(3)==0){
            uint brush=tone<2?0x845134u:0x526832u;
            for(int i=0;i<3;i++)
                B(-595+i*394,0,random.Next(192,487),384,random.Next(207,596),437,Tone(brush,9*i),2);
        }
        RecessFaces(first);
    }
    internal void ForestTree(int x,int z,int height,int tone,bool fruit=false){
        int first=Parts.Count;
        Anchor("cedars",x,0,z);
        B(-145,0,-146,290,height-413,292,0x4c3325,2);
        for(int j=0;j<4;j++)B(-133+j*73,29,146,25,random.Next(942,1510),7,Tone(bark,j*6));
        uint leaves=tone switch{0=>0x954327,1=>0x848137,2=>0x405938,_=>0x26483b};
        for(int j=0;j<6;j++){
            int r=(6-j)*(tone<3?170:139)+167,y=height-2731+j*441;
            int a=random.Next(-83,82),b=random.Next(-104,103);
            B(a-r,y,b-r/2,r*2,479,r,Tone(leaves,6*j-12),2);
            B(a-r/2,y+59,b-r,r,446,2*r,Tone(leaves,6*j-7),2);
            if(fruit && j<4)foreach(int side in new[]{-1,1}){
                B(a-r/3,y+161,b+side*r-63,127,126,128,0xce6b28,2);
                B(a+side*r-61,y+309,b+r/4,131,119,122,0xeb8e37,2);
            }
            for(int i=0;i<4;i++)
                B(a-r+1+i*r/2,y+441,b-r/2+random.Next(-96,7),r/2-13,random.Next(82,193),r/2,Tone(leaves,7*j+10),2);
        }
        RecessFaces(first);
    }
}
