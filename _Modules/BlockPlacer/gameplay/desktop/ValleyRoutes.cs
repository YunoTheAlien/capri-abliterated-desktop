using System.Numerics;

namespace BlockPlacer.Workshop;

// Coordinates relative to the original map bounds. Three metres per cave
// cell leaves room for the three-abreast path through the narrowest channel.
// Mirror of DiveCaves.Caverns. The walk has no reference to live saves.
internal sealed class ValleyRoute
{
    static readonly string[][] Maps=[
        [
            "###########################",
            "###m...s.#######..s.#######",
            "##.b.s....m####..o..l#D#.##",
            "#..s...@...###....p......##",
            "#.....##...........##...m##",
            "##..o.##..s...@..#####...##",
            "##...@.....mwwwwm..##..s.##",
            "###.......wwwwwwww......###",
            "####m...wwwwwwwwwww...@.###",
            "###...s.wwwwwwwwwww....####",
            "##..##..wwwwwwwwwwm..o..###",
            "##..o.....mwwwwww......s.##",
            "#.....m......wwm...##....##",
            "#..s..###.......s..###..###",
            "##...######.s.....m########",
            "##########U#....lo..#######",
            "##########.........########",
            "###########.....###########",
            "###########################"
        ],
        [
            "###########################",
            "######...s.###...o...######",
            "###.s...o...#...s...l#D####",
            "##......................###",
            "##==t==##...@..###=t====###",
            "###...###.....####...s.####",
            "##...s####...######...#####",
            "##...####....#.bv##.....###",
            "###......l..##...s#..o..###",
            "##.===t=============t==..##",
            "##...@...##.............###",
            "###.....####..##..s...#####",
            "####..o..##...##...@..#####",
            "##....s.....s..#v......####",
            "#####..l.@....##...o..#####",
            "###U#.#####..####....######",
            "##....######....s...#######",
            "###.s.#######......########",
            "###########################"
        ],
        [
            "###########################",
            "##########....#####...#####",
            "#####...#..o...###..o.b.###",
            "####..s...v..@......c...###",
            "###..@...###...###.....####",
            "##..o..####.....###..s.####",
            "##.....###...c...##...#####",
            "###.....v..ccccc.....v#####",
            "####..s...cccccvc...@...###",
            "####..##...ccccc..s...o..##",
            "###..###.....c....###....##",
            "##....##..s.....v####...###",
            "#..s......##...###.....####",
            "##...v..####...##....######",
            "#####.###.o..s..#..s.######",
            "###U#.l........@....#######",
            "##......s..........########",
            "####..#####...#############",
            "###########################"
        ]
    ];
    internal static readonly string[] Names=["Glowpool","Lost railway","Crystal heart","Tidebell Beach"];
    internal readonly int Id;
    internal bool Beach=>Id==3;
    internal readonly int Width,Depth;
    internal readonly float Unit;
    internal readonly List<Slime> Slimes=[];
    internal readonly HashSet<int> Removed=[];
    internal readonly int Entrance,Descent;
    internal sealed class Slime(int cell,int life){
        internal int Cell=cell,Hp=life,Target=cell;
        internal float Wait=.9f+(cell%7)*.13f,Air;
        internal Vector3 Position(ValleyRoute route){
            float t=Math.Clamp(Air/.37f,0,1);
            return Vector3.Lerp(route.Center(Target),route.Center(Cell),t)+new Vector3(0,1.92f*t*(1-t),0);
        }
    }
    internal ValleyRoute(int id){
        Id=id;Width=Beach?30:27;Depth=Beach?20:19;Unit=Beach?2:3;
        Entrance=Descent=-1;
        for(int k=0;k<Width*Depth;k++)switch(Tile(k)){
            case 'U':Entrance=k;break;
            case 'D':Descent=k;break;
            case '@':Slimes.Add(new(k,2+id));break;
        }
        if(Beach)Entrance=14;
    }
    internal char Tile(int at){
        if(at<0 || at>=Depth*Width)return '#';
        int x=at%Width+1,z=at/Width+1;
        if(Beach){
            if(x is 15 or 16 && z<=17)return z>9?'j':'.';
            return z==5 && x is >=5 and <=26 || z is >=6 and <=9 && x is >=2 and <=29?'.':'w';
        }
        return Maps[Id][z-1][x-1];
    }
    internal bool Free(int at)=>Removed.Contains(at) || Tile(at) is '.' or 'j' or '=' or '@';
    internal Vector3 Center(int at)=>new((at%Width+.5f)*Unit,KyotoKitchen.Floor,(at/Width+.5f)*Unit);
    internal int Cell(Vector3 pos)=>pos.X<0 || pos.Z<0 || pos.X>=Width*Unit || pos.Z>=Depth*Unit?
        -1:(int)(pos.Z/Unit)*Width+(int)(pos.X/Unit);
    internal int Landing(bool fromBelow)=>(fromBelow?Descent:Entrance)+Width;
    internal int Facing(float heading){
        double a=heading*Math.PI/180;
        return Math.Abs(Math.Sin(a))>.707107?Math.Sign(Math.Sin(a)):Width*Math.Sign(Math.Cos(a));
    }
    internal Vector3 Walk(Vector3 from,Vector3 d){
        bool Safe(Vector3 p){
            for(int i=0;i<4;i++){
                var corner=p+new Vector3(i%2==0?-.30f:.30f,0,i<2?-.30f:.30f);
                if(!Free(Cell(corner)))return false;
            }
            return !Slimes.Any(s=>Vector3.DistanceSquared(p,s.Position(this))<.77f);
        }
        var x=from+new Vector3(d.X,0,0);
        if(Safe(x))from=x;
        var z=from+new Vector3(0,0,d.Z);
        return Safe(z)?z:from;
    }
    internal Dictionary<int,int> Field(int at){
        Dictionary<int,int> dist=new(){{at,0}};
        Queue<int> fringe=new();fringe.Enqueue(at);
        while(fringe.TryDequeue(out int k)){
            foreach(int n in new[]{k-1,k+1,k-Width,k+Width})
                if(Free(n) && dist.TryAdd(n,dist[k]+1))fringe.Enqueue(n);
        }
        return dist;
    }
    internal bool Pulse(Vector3 p,float heading,int damage=1){
        int at=Cell(p),dir=Facing(heading);
        for(int i=0;i<=2;i++,at+=dir){
            if(!Free(at))break;
            var hit=Slimes.Find(s=>Cell(s.Position(this))==at);
            if(hit==null)continue;
            hit.Hp-=damage;
            if(hit.Hp<=0)Slimes.Remove(hit);
            hit.Wait=1.15f;
            return true;
        }
        return false;
    }
    internal bool Advance(Vector3 feet,float dt){
        if(Slimes.Count==0)return false;
        int at=Cell(feet);
        Dictionary<int,int>? field=null;
        bool damage=false;
        foreach(var s in Slimes){
            if(s.Air>0){
                s.Air=Math.Max(0,s.Air-dt);
                if(s.Air==0){s.Cell=s.Target;s.Wait=1.2f;}
                continue;
            }
            if((s.Wait-=dt)>0)continue;
            s.Wait=1.2f;
            field??=Field(at);
            if(!field.TryGetValue(s.Cell,out int distance) || distance>6)continue;
            if(distance<=1){damage=true;continue;}
            foreach(int k in new[]{s.Cell+1,s.Cell-1,s.Cell-Width,s.Cell+Width}){
                if(field.GetValueOrDefault(k,99)>=distance || k==Landing(false) || Descent>=0 && k==Landing(true)
                    || Slimes.Any(o=>o.Target==k || o.Cell==k))continue;
                s.Target=k;s.Air=.37f;break;
            }
        }
        return damage;
    }
}
