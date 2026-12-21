using System.Numerics;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// The same paths serve every agenda. A change of plan keeps the current
// segment until the next junction. Only boats and stairs change regions.
internal sealed partial class TownPaths
{
    internal sealed class Place(string key,Vector3 feet,int area){
        internal readonly string Key=key;
        internal readonly int Area=area;
        internal readonly Vector3 Feet=feet;
        internal readonly List<Leg> Ways=[];
    }
    internal sealed record Leg(Place From,Place To,Vector3[] Track,float Length){
        internal Vector3 At(float distance){
            float t=Math.Clamp(distance/Length,0,1)*(Track.Length-1);
            int i=Math.Min((int)t,Track.Length-2);
            return Vector3.Lerp(Track[i],Track[i+1],t-i);
        }
    }
    internal readonly Dictionary<string,Place> Points=[];
    internal readonly ValleyRoute[] Areas;
    readonly ForestDistrict town;
    internal bool Visible(Vector3 a,Vector3 b,int area){
        var d=b-a;
        float length=d.Length();
        if(length<.01f)return true;
        if(area>=0){
            var route=Areas[area];
            for(float u=.1f;u<length;u+=.1f)
                if(!route.Free(route.Cell(a+u/length*d)))return false;
            return true;
        }
        // A narrow sight line straddles both faces at a grid seam.
        var half=new Vector3(.012f);
        a.Y+=1.48f;b.Y+=1.48f;
        var low=Cell.At(Vector3.Min(a,b)-half);var high=Cell.At(Vector3.Max(a,b)+half);
        float range=length-.01f;
        for(int z=low.Z;z<=high.Z;z++)for(int y=low.Y;y<=high.Y;y++)for(int x=low.X;x<=high.X;x++)
            if(town.Land.DesignAt(new(x,y,z)) is {} block &&
                block.Hit(a-new Vector3(x,y,z),half,d/length,ref range))return false;
        return true;
    }
    internal TownPaths(ForestDistrict town){
        this.town=town;
        Areas=town.Areas;
        Points.Add("mill",new("mill",new(6.7f,KyotoKitchen.Floor,16),-1));
        Chain("mill","smith",-16.5f,16);
        Chain("smith","bend",-30,16);
        Chain("bend","farm",-49.5f,15,(-30,20),(-49.5f,20));
        Chain("farm","beds",-56,14,(-56,15));
        Chain("farm","house",-49.5f,-.5f);
        Chain("farm","trail",-60,15);
        Chain("trail","cedar",-57,28,(-60,23),(-57,23));
        Chain("cedar","cedar2",-55.5f,28);
        Chain("cedar","lumber",-57,31);
        Chain("smith","forge",-16.5f,10.44f);
        Chain("mill","carriage",6.7f,8);
        Chain("carriage","tally",15.7f,4,(15.7f,8));
        Chain("carriage","west",-8,8);
        Chain("west","north",-8,-6);
        Chain("north","quarry",-17.5f,-19.5f,(-17.5f,-6));
        Chain("quarry","mine",-18.5f,-22.5f,(-18.5f,-19.5f));
        Chain("north","orchard",26,-6);
        Chain("orchard","ford",43.5f,-6);
        Chain("orchard","cross",26,16);
        Connect("mill","cross");
        Chain("cross","joinery",35.5f,16);
        Chain("joinery","bench",35.5f,10.45f);
        Chain("bench","clock",35.5f,11.72f);
        Chain("joinery","river",43.5f,16);
        Chain("river","wharf",43.5f,20);
        Chain("wharf","pier",51,20);
        Chain("wharf","south",43.5f,39);
        Chain("south","boat",51,39);
        Chain("boat","fish1",51,38);
        Chain("boat","fish2",51,40);
        Chain("south","lane",26,39);
        Connect("cross","lane");
        Chain("lane","market",13,39);
        Chain("market","aisle",13,32);
        Chain("aisle","produce",9.87f,29.4f,(9.87f,32));
        Chain("produce","stock",16.35f,26.9f,(16.35f,29.4f));
        Chain("stock","delivery",16.35f,16);
        Connect("delivery","mill");
        Chain("south","tackle",35.5f,33,(35.5f,39));
        Chain("tackle","paper",33.48f,28.8f,(37.9f,33),(37.9f,30.7f),(35.5f,30.7f),(35.5f,28.8f));
        Chain("market","tea",-18,39);
        Chain("tea","foyer",-18,29.43f);
        Chain("foyer","kettle",-22.21f,26.86f,(-16.91f,29.43f),(-16.91f,26.86f));
        Chain("foyer","tray",-21.52f,30.51f,(-21.52f,29.43f));
        Chain("foyer","coffee1",-19.46f,31.23f,(-19.46f,29.43f));
        Chain("coffee1","coffee2",-19.46f,32.65f);
        Chain("foyer","guest",-16.58f,32.42f,(-16.58f,29.43f));
        Chain("tea","clinic",-18,51.7f);
        Chain("clinic","nurse",-14.57f,57.8f,(-17.3f,52),(-17.3f,54.9f),(-14.57f,54.9f));
        Chain("clinic","vet",-20.57f,57.8f,(-23.3f,52),(-23.3f,54.9f),(-20.57f,54.9f));
        for(int i=0;i<6;i++){
            var (id,x,z,n)=ForestDistrict.Homes[i];
            float X(float a)=>x+(n?14-a:a);
            float Z(float a)=>z+(n?12-a:a);
            string room="room"+i;
            Chain(i switch{0 or 1=>"orchard",2 or 5=>"tea",_=>"lane"},room,X(7),Z(6.7f),(X(7),i<2?-6:39));
            Chain(room,"home"+i,X(13.3f),Z(4.28f),(X(13.3f),Z(6.7f)));
            Chain(room,"home"+(i+6),X(4.94f),Z(1.85f),(X(4.94f),Z(6.7f)));
            if(i<4)Chain(room,"home"+(i+12),X(1.65f),Z(6.7f));
        }
        Chain("orchard","garden",32,-10,(32,-6));
        Chain("garden","seed",33.25f,-10);
        Chain("river","east",66,14,(43.5f,14));
        Chain("ford","ridge",66,-4,(43.5f,-4));
        Connect("ridge","east");
        Chain("ridge","moss",76,-9,(66,-9));
        Chain("moss","moss2",77.5f,-9);
        Chain("east","green",66,17);
        Chain("green","hall",76,17);
        Chain("hall","mayor",76,8.6f);
        Chain("hall","fruit",89.5f,9,(89.5f,17));
        Chain("green","bank",66,30);
        Chain("wharf","southSpan",43.5f,30);
        Connect("southSpan","bank");
        Chain("bank","stage",77,31,(66,31));
        Chain("stage","square",77,40);
        Chain("square","brew",76,51.6f,(76,40));
        Chain("square","kitchen",95,29.6f,(95,40));
        Chain("square","grove",87,17,(87,40));
        Connect("grove","hall");
        (float x,float z)[] crowd=[(72.8f,30),(74,30.5f),(75,31.5f),(75.85f,32.2f),
            (78.35f,31.6f),(79.6f,31.05f),(80.5f,30.2f),(81.7f,29.9f),
            (72.4f,32.2f),(73.45f,32),(74.7f,33.65f),(75.8f,33.45f),
            (78.55f,33.35f),(79.75f,33.8f),(80.9f,32.5f),(81.68f,31.7f)];
        for(int j=0;j<16;j++){
            Chain("stage","court"+j,crowd[j].x,crowd[j].z);
            Chain("bank","watch"+j,65.2f+1.6f*(j/8)+.35f*MathF.Sin(2*j),19.25f+1.28f*(j%8)+.38f*(j/8));
        }
        Excursions();
        Lodgings();
        Chain("moss2","orchardGate",88,-7,(77.5f,-7));
        for(int i=0;i<6;i++){
            float row=-13.604f+1.608f*(i%3);
            Chain("orchardGate","mint"+i,i<3?86.93f:89.07f,row,(88,row));
        }
        Chain("orchardGate","fruitLane",89.5f,-7);
        Connect("fruitLane","fruit");
        Chain("brew","still",76,56.04f);
        PrivateHomes();
    }
    void Chain(string from,string to,float x,float z,params (float x,float z)[] turns){
        foreach(var p in turns){
            string k="#"+Points.Count;
            Chain(from,k,p.x,p.z);from=k;
        }
        var a=Points[from];
        var path=Trace(a.Feet,new(x,z));
        var b=new Place(to,path[^1],-1);
        Points.Add(to,b);
        Link(a,b,path);
    }
    void Connect(string from,string to){
        var a=Points[from];var b=Points[to];
        Link(a,b,Trace(a.Feet,new(b.Feet.X,b.Feet.Z)));
    }
    Vector3[] Trace(Vector3 start,Vector2 end){
        var walker=new ExplorerState{Creative=true,Yaw=0,Feet=start};
        var delta=end-new Vector2(start.X,start.Z);
        // Follow the same bend as the gravel without inserting junctions
        // into old saved routes. Approach ramps remain straight.
        bool south=start.Z>70;
        bool bend=delta.X!=0 && Math.Abs(start.Z-TownLandscape.Lane(start.X,south))<.001f &&
            Math.Abs(end.Y-TownLandscape.Lane(end.X,south))<.001f;
        int count=Math.Max(1,(int)Math.Ceiling(delta.Length()/(bend?.13f:.17f)));
        var track=new Vector3[count+1];track[0]=start;
        var previous=new Vector2(start.X,start.Z);
        for(int i=1;i<=count;i++){
            var target=end-delta*((count-i)/(float)count);
            if(bend)target.Y=TownLandscape.Lane(target.X,south);
            var step=target-previous;
            previous=target;
            walker.Walk(town.Land,step.Length()/4.3f,Vector2.Normalize(new(step.X,-step.Y)));
            var p=walker.Feet;
            var pos=new Vector2(p.X,p.Z);
            if(Vector2.Distance(pos,target)>.085f || !ForestDistrict.OnLand(p))
                throw new InvalidOperationException($"Blocked path {start} to {end} at {p}");
            track[i]=p;
        }
        walker.Walk(town.Land,.25f,default);
        track[count]=new(end.X,walker.Feet.Y,end.Y);
        return track;
    }
    static void Link(Place a,Place b,Vector3[] track){
        float d=a.Area!=b.Area?2:Vector3.Distance(a.Feet,b.Feet);
        if(a.Area<0 && b.Area<0 && a.Feet.X!=b.Feet.X && a.Feet.Z!=b.Feet.Z){
            float distance=0;
            for(int i=1;i<track.Length;i++)distance+=Vector3.Distance(track[i-1],track[i]);
            d=Math.Max(d,distance);
        }
        a.Ways.Add(new(a,b,track,d));
        b.Ways.Add(new(b,a,track.Reverse().ToArray(),d));
    }
    void Excursions(){
        foreach(var r in Areas){
            Place Node(int k){
                string key=$"{r.Id}/{k}";
                if(!Points.TryGetValue(key,out var p))Points[key]=p=new(key,r.Center(k),r.Id);
                return p;
            }
            var start=Node(r.Landing(false));
            var from=Points[r.Beach?"boat":r.Id==0?"mine":"down"+(r.Id-1)];
            Link(from,start,[from.Feet,start.Feet]);
            var field=r.Field(r.Landing(false));
            void Visit(string key,int cell){
                Points.Add(key,Node(cell));
                while(field[cell]>0){
                    int next=new[]{cell-1,cell+1,cell-r.Width,cell+r.Width}.First(n=>field.GetValueOrDefault(n,-1)==field[cell]-1);
                    var a=Node(cell);var b=Node(next);
                    if(a.Ways.Any(w=>w.To==b))break;
                    Link(a,b,[a.Feet,b.Feet]);
                    cell=next;
                }
            }
            if(r.Beach){
                Visit("jetty",16*r.Width+14);Visit("ferry",15*r.Width+15);Visit("dive",8*r.Width+11);
            }else{
                if(r.Descent>=0)Visit("down"+r.Id,r.Landing(true));
                var banks=field.Keys.Where(k=>r.Tile(k)=='o' || new[]{k-1,k+1,k-r.Width,k+r.Width}.Any(n=>r.Tile(n)=='o'))
                    .OrderBy(k=>field[k]).Take(2).ToArray();
                for(int i=0;i<2;i++)Visit($"seam{r.Id}/{i}",banks[i]);
            }
        }
    }
    internal void Check(){
        foreach(var a in Points.Values.Distinct())foreach(var way in a.Ways){
            var b=way.To;
            if(a.Area!=b.Area)continue;
            if(a.Area<0){
                var finish=Trace(a.Feet,new(b.Feet.X,b.Feet.Z))[^1];
                if(Math.Abs(finish.Y-b.Feet.Y)>.03f)throw new InvalidOperationException("Height at "+b.Key);
            }else if(!Areas[a.Area].Free(Areas[a.Area].Cell(b.Feet)))throw new InvalidOperationException(b.Key);
        }
        Console.WriteLine($"Checked {Points.Values.Distinct().Sum(p=>p.Ways.Count)} directed paths");
    }
    internal bool Safe(int depth)=>depth==3 || depth<0 || Areas.Take(depth+1).All(r=>r.Slimes.Count==0);
    internal Queue<Leg> Route(Place start,Place end){
        Dictionary<Place,float> best=new(){{start,0}};
        Dictionary<Place,Leg> back=[];
        PriorityQueue<Place,float> q=new();
        q.Enqueue(start,0);
        while(q.TryDequeue(out var at,out float d)){
            if(at==end)break;
            if(d>best[at])continue;
            foreach(var leg in at.Ways){
                var to=leg.To;
                if(!Safe(to.Area) || d+leg.Length>=best.GetValueOrDefault(to,float.MaxValue))continue;
                back[to]=leg;best[to]=d+leg.Length;q.Enqueue(to,best[to]);
            }
        }
        Stack<Leg> path=new();
        for(var p=end;p!=start;p=back[p].From)path.Push(back[p]);
        return new(path);
    }
}
