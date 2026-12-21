using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // One possible spring per four-by-four group of chunks. Only cache the
    // mineral columns, and remember rejected sites until the area unloads.
    readonly Dictionary<(int X,int Z),Dictionary<(int,int),Shelf>?> shoreSprings=new();

    public Shelf GroveSpring(int x,int z){
        var key=(X:x>>6,Z:z>>6);
        if(!shoreSprings.TryGetValue(key,out var cells))
            shoreSprings[key]=cells=FindSpring(key.X,key.Z);
        return cells!=null && cells.TryGetValue((x,z),out var shelf)?shelf:default;
    }

    Dictionary<(int,int),Shelf>? FindSpring(int cx,int cz){
        if(Flat || Profile.Hash(cx,0,cz,2952)>.48)return null;
        int left=cx<<6,near=cz<<6;
        // Don't intersect the well, entrance gallery or the descent.
        if(CrystalZone && left is >=-128 and <128 && near<=64 && near+63>=WellZ-DescentLength)return null;
        var random=new Random(unchecked(cx*73856093^cz*19349663^Seed^2953));
        for(int attempt=0;attempt<16;attempt++){
            int x=left+random.Next(15,49),z=near+random.Next(15,49);
            var (bed,roof)=Chamber(x,z,out double heat,out _);
            if(heat<CoolEdge || bed<GroveLake || bed>GroveLake+6 || roof-bed<9)continue;
            // Look across an open dry shelf to real lava. Orient the
            // spillway downhill toward it without cutting into the lake.
            int first=random.Next(4);
            for(int side=0;side<4;side++){
                var (dx,dz)=((side+first)%4) switch{0=>(1,0),1=>(0,1),2=>(-1,0),_=>(0,-1)};
                for(int r=1;r<=20;r++){
                    var (floor,top)=Chamber(x-r*dx,z-r*dz,out double h,out _);
                    if(top==0 || top<bed+4 || floor>bed+2)break;
                    if(floor>=GroveLake)continue;
                    if(r>=8 && h>=HotEdge && FitSpring(x,z,dx,dz,bed) is {} cells)return cells;
                    break;
                }
            }
        }
        return null;
    }

    Dictionary<(int,int),Shelf>? FitSpring(int x,int z,int dx,int dz,int bed){
        var spring=new Spring(x,z,Profile.Hash(x,0,z,2954)<.5?-1:1);
        ShapeSpring(spring,null);
        spring.Fill(6);
        var cells=new Dictionary<(int,int),Shelf>();
        int feeds=0;
        for(int u=1;u<=36;u++)for(int v=-19;v<=19;v++){
            int level=spring.Level(u,v);
            if(level==0)continue;
            int a=x+dx*(u-6)-dz*v,b=z+dz*(u-6)+dx*v;
            if((a>>6)!=(x>>6) || (b>>6)!=(z>>6))return null;
            int surface=bed+level;
            var (ground,roof)=Chamber(a,b);
            if(ground<GroveLake || Math.Abs(ground-surface)>5 || roof<surface+5)return null;
            bool wet=spring.Wet(u,v);
            if(wet && (spring.Level(u-1,v)==0 || spring.Level(u+1,v)==0 ||
                spring.Level(u,v-1)==0 || spring.Level(u,v+1)==0))return null;
            int top=surface;
            if(wet && spring.Channel(u,v) && spring.Wet(u+1,v)){
                top=Math.Max(top,bed+spring.Level(u+1,v));
                if(top>surface)feeds|=1<<level;
            }
            int floor=wet?surface-(Profile.Glow(a,b)>.1?2:1):surface;
            cells[(a,b)]=new(floor,roof,floor-GroveLake,wet,GrottoStone){
                Mineral=true,Surface=surface,WaterTop=top
            };
        }
        if(!cells.TryGetValue((x,z),out var centre) || !centre.Wet ||
            System.Numerics.BitOperations.PopCount((uint)feeds)!=spring.Tiers)return null;
        return cells;
    }
}
