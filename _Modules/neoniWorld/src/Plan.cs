global using System.Numerics;
global using static System.MathF;
global using V=System.Numerics.Vector3;
global using P=System.Numerics.Vector2;
global using M=System.Numerics.Matrix4x4;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NeoniWorld;

enum Kind {
    Counter, Corner, Drawers, Sink, Dishwasher, Oven, Fridge, Pantry, Bin, Bar,
    Table, Bistro, Chair, Stool, Bench, Pendant,
    Sofa, Loveseat, Armchair, CoffeeTable, EndTable, Television, Bookshelf, FloorLamp, Rug, Plant, Sideboard,
    Cupboard, GlassCabinet, Shelf, Hood, Print, Clock, Sconce,
    Espresso, Kettle, Toaster, Microwave, CuttingBoard, Fruit, Plates, Herbs, Vase, Books, Lamp, Radio
}
record Spec(string Name, float W=1, float D=1, float H=1.16f, float Base=0);
static class Library {
    public static Spec Get(Kind k)=>k switch {
        Kind.Counter=>new("Cabinet"), Kind.Corner=>new("Corner"), Kind.Drawers=>new("Drawers"),
        Kind.Sink=>new("Sink",1,1,1.77f), Kind.Dishwasher=>new("Dishwasher"), Kind.Oven=>new("Range"),
        Kind.Fridge=>new("Fridge",1,1,2.52f),Kind.Pantry=>new("Pantry",1,1,2.72f),
        Kind.Bin=>new("Pedal bin",.55f,.55f,.85f),Kind.Bar=>new("Island"),
        Kind.Table=>new("Oak table",2.5f,1.25f,.96f), Kind.Bistro=>new("Round table",1.25f,1.25f,.96f),
        Kind.Chair=>new("Chair",.68f,.70f,1.16f),Kind.Stool=>new("Bar stool",.61f,.61f,1.04f),
        Kind.Bench=>new("Bench",1.8f,.55f,.59f),Kind.Pendant=>new("Pendant",.7f,.7f,1.05f,2.58f),
        Kind.Sofa=>new("Sofa",3.5f,1.38f,1.14f),Kind.Loveseat=>new("Loveseat",2.16f,1f,1.06f),
        Kind.Armchair=>new("Armchair",1.23f,1.24f,1.07f),Kind.CoffeeTable=>new("Coffee table",1.9f,.93f,.53f),
        Kind.EndTable=>new("Side table",.8f,.8f,.72f),Kind.Television=>new("TV console",3.15f,.6f,2.08f),
        Kind.Bookshelf=>new("Bookcase",1.5f,.5f,2.72f),Kind.FloorLamp=>new("Floor lamp",.73f,.73f,2.2f),
        Kind.Rug=>new("Woven rug",5,3.8f,.018f),Kind.Plant=>new("Indoor tree",.84f,.84f,2.1f),
        Kind.Sideboard=>new("Sideboard",2,.72f,1.05f),Kind.Cupboard=>new("Wall cabinet",1,.53f,.95f,1.95f),
        Kind.GlassCabinet=>new("Glass hutch",1,.53f,.95f,1.95f),Kind.Shelf=>new("Open shelves",1,.46f,.92f,1.97f),
        Kind.Hood=>new("Range hood",1,.74f,1.42f,2.05f),Kind.Print=>new("Art print",1.22f,.09f,1.56f,1.4f),
        Kind.Clock=>new("Clock",.68f,.1f,.68f,2.22f),Kind.Sconce=>new("Wall light",.4f,.3f,.6f,2.34f),
        Kind.Espresso=>new("Coffee maker",.51f,.57f,.57f),Kind.Kettle=>new("Kettle",.38f,.4f,.42f),
        Kind.Toaster=>new("Toaster",.48f,.33f,.32f),Kind.Microwave=>new("Microwave",.81f,.62f,.48f),
        Kind.CuttingBoard=>new("Prep board",.68f,.46f,.2f),Kind.Fruit=>new("Fruit bowl",.53f,.53f,.34f),
        Kind.Plates=>new("Place setting",.51f,.41f,.16f),Kind.Herbs=>new("Herbs",.34f,.34f,.48f),
        Kind.Vase=>new("Flowers",.42f,.42f,.64f),Kind.Books=>new("Books",.48f,.35f,.2f),
        Kind.Lamp=>new("Table lamp",.47f,.47f,.69f),Kind.Radio=>new("Radio",.54f,.28f,.33f),
        _=>throw new InvalidDataException()
    };
    public static bool Slab(Kind k)=>k<=Kind.Dishwasher||k==Kind.Bar;
    public static bool Surface(Kind k)=>k is Kind.Counter or Kind.Corner or Kind.Drawers or Kind.Bar or Kind.Dishwasher
        or Kind.Table or Kind.Bistro or Kind.EndTable or Kind.CoffeeTable or Kind.Sideboard;
    public static bool Wall(Kind k)=>k is >=Kind.Cupboard and <=Kind.Sconce;
    public static bool Prop(Kind k)=>k>=Kind.Espresso;
    public static int Layer(Kind k)=>k switch {Kind.Rug=>-1,Kind.Pendant=>3,>=Kind.Espresso=>2,>=Kind.Cupboard=>1,_=>0};
    public static P Right(int r)=> (r&3) switch {0=>new(1,0),1=>new(0,-1),2=>new(-1,0),_=>new(0,1)};
    public static P Face(int r)=>Right(r+3);
    public static P Rotate(P p,int r)=>Right(r)*p.X+Face(r)*p.Y;
}
record Item(int Id,Kind K,float X,float Z,int R=0,float Y=0,int Parent=0,int Tint=0) {
    [JsonIgnore] public P Pos=>new(X,Z);
    [JsonIgnore] public Spec S=>Library.Get(K);
    [JsonIgnore] public float W=>(R&1)==0?S.W:S.D;
    [JsonIgnore] public float D=>(R&1)==0?S.D:S.W;
    [JsonIgnore] public float L=>X-W/2;
    [JsonIgnore] public float T=>Z-D/2;
    public bool Contains(P p,float border=0)=>Abs(p.X-X)<=W/2+border && Abs(p.Y-Z)<=D/2+border;
    public bool Overlap(Item b)=>Abs(X-b.X)<(W+b.W)*.5f-.002f && Abs(Z-b.Z)<(D+b.D)*.5f-.002f;
}
enum WallType {Solid,Window,Door}
record struct Edge(int X,int Z,bool Vertical,WallType Type=WallType.Solid) {
    public bool Same(Edge e)=>e.X==X&&e.Z==Z&&Vertical==e.Vertical;
    public bool Cross(Item b)=>Vertical ? X>b.L+.001f&&X<b.L+b.W-.001f&&Z<b.T+b.D-.001f&&Z+1>b.T+.001f :
        Z>b.T+.001f&&Z<b.T+b.D-.001f&&X<b.L+b.W-.001f&&X+1>b.L+.001f;
}
class Plan {
    public int Width {get;set;}=15;
    public int Depth {get;set;}=9;
    public int Style {get;set;}
    public int Floor {get;set;}
    public List<Item> Items {get;set;}=[];
    public List<Edge> Walls {get;set;}=[];
    [JsonIgnore] public int Next=>Items.Select(v=>v.Id).DefaultIfEmpty().Max()+1;
    public Plan Copy()=>new(){ Width=Width,Depth=Depth,Style=Style,Floor=Floor,Items=[..Items],Walls=[..Walls]};
    public static Plan Start(bool tiny=false,bool empty=false){
        var p=new Plan{Width=tiny?8:15,Depth=tiny?3:11};
        for(int x=0;x<p.Width;x++){
            p.Walls.Add(new(x,0,false,(tiny?x==1:x is 1 or 2 or 3 or 9)?WallType.Window:(!tiny&&x==8)?WallType.Door:WallType.Solid));
            p.Walls.Add(new(x,p.Depth,false,x==(tiny?3:7)?WallType.Door:WallType.Solid));
        }
        for(int z=0;z<p.Depth;z++){
            p.Walls.Add(new(0,z,true,z is 5 or 6 or 7?WallType.Window:WallType.Solid));
            p.Walls.Add(new(p.Width,z,true,z is 2 or 3 or 4 or 6 or 7?WallType.Window:WallType.Solid));
        }
        if(empty)return p;
        int add(Kind k,float x,float z,int r=0,int tint=0){
            var it=new Item(p.Next,k,x,z,r,Library.Get(k).Base,0,tint);
            if(Library.Prop(k)) it=p.Attach(it);
            p.Items.Add(it);
            return it.Id;
        }
        add(Kind.Corner,.5f,.5f);
        add(Kind.Counter,.5f,1.5f,1);
        add(Kind.GlassCabinet,.265f,1.5f,1);
        add(Kind.Sink,tiny?1.5f:2.5f,.5f);
        add(Kind.Oven,tiny?2.5f:4.5f,.5f);
        add(Kind.Hood,tiny?2.5f:4.5f,.37f);
        add(Kind.CuttingBoard,.51f,.55f);
        if(tiny){
            add(Kind.Fridge,3.5f,.5f);
            add(Kind.Espresso,.55f,1.5f,1);
            add(Kind.Bar,4.5f,.5f); add(Kind.Bar,5.5f,.5f);
            add(Kind.Shelf,4.5f,.23f);
            add(Kind.Shelf,5.5f,.23f);
            foreach(float x in new[]{4.5f,5.5f}){ add(Kind.Plates,x,.63f); add(Kind.Stool,x,1.39f,2); }
            add(Kind.Pendant,5,.94f);add(Kind.Loveseat,7.5f,1.5f,3);
            add(Kind.Print,7.955f,1.5f,3);
            add(Kind.Bin,.42f,2.54f);
            return p;
        }
        add(Kind.Drawers,1.5f,.5f); add(Kind.Herbs,1.28f,.34f); add(Kind.Kettle,1.75f,.6f);
        add(Kind.Dishwasher,3.5f,.5f);
        add(Kind.Counter,5.5f,.5f);add(Kind.Fridge,6.5f,.5f);add(Kind.Pantry,7.5f,.5f);
        add(Kind.GlassCabinet,5.5f,.265f);add(Kind.Shelf,.23f,2.5f,1);
        add(Kind.Cupboard,.265f,3.5f,1);
        add(Kind.Microwave,.5f,1.5f,1);add(Kind.Drawers,.5f,2.5f,1);add(Kind.Counter,.5f,3.5f,1);
        add(Kind.Espresso,.48f,3.42f,1);add(Kind.Toaster,5.55f,.4f);
        add(Kind.Bin,.42f,4.56f,1);
        for(int i=0;i<3;i++){add(Kind.Bar,3.5f+i,3.5f);add(Kind.Stool,3.5f+i,4.46f,2);}
        add(Kind.Fruit,4.5f,3.45f);add(Kind.Pendant,3.75f,3.5f);add(Kind.Pendant,5.25f,3.5f);
        add(Kind.Table,4,8.35f); add(Kind.Vase,4,8.35f);
        foreach(float x in new[]{3.5f,4.5f})foreach(int t in new[]{-1,1}){
            add(Kind.Chair,x,8.35f+t*1.04f,t==1?2:0);add(Kind.Plates,x,8.35f+t*.32f,t==1?2:0);
        }
        add(Kind.Chair,2.32f,8.35f,1);add(Kind.Chair,5.68f,8.35f,3);
        add(Kind.Plates,3.015f,8.35f,1);add(Kind.Plates,4.985f,8.35f,3);
        add(Kind.Plant,.63f,9.55f);
        add(Kind.Bookshelf,14.1f,.28f);add(Kind.Television,11.43f,.38f);
        add(Kind.Clock,11.5f,.05f);add(Kind.Sconce,10.5f,.15f);add(Kind.Sconce,12.5f,.15f);
        add(Kind.Plant,9.425f,.59f); add(Kind.Rug,11.55f,3.55f);
        add(Kind.Sofa,11.5f,5.52f,2);add(Kind.CoffeeTable,11.5f,3.19f);add(Kind.Books,11.1f,3.17f);
        add(Kind.Herbs,12.05f,3.14f);add(Kind.Armchair,8.88f,3.12f,1);
        add(Kind.EndTable,9.19f,5.52f);add(Kind.Lamp,9.19f,5.52f);add(Kind.FloorLamp,13.94f,5.4f);
        add(Kind.Sideboard,14.6f,7.45f,3);add(Kind.Radio,14.6f,7.06f,3);add(Kind.Vase,14.55f,7.88f);
        add(Kind.Print,14.955f,5.48f,3);add(Kind.Plant,13.41f,9.4f);
        return p;
    }
    public static Plan Compact(){
        var p=new Plan{Width=7,Depth=6,Style=2};
        for(int x=0;x<p.Width;x++){
            p.Walls.Add(new(x,0,false,x is 1 or 2 or 5?WallType.Window:WallType.Solid));
            p.Walls.Add(new(x,6,false,x==4?WallType.Door:WallType.Solid));
        }
        for(int z=0;z<p.Depth;z++){
            p.Walls.Add(new(0,z,true));
            p.Walls.Add(new(7,z,true,z is 2 or 3?WallType.Window:WallType.Solid));
        }
        void add(Kind k,float x,float z,int r=0){
            var i=new Item(p.Next,k,x,z,r,Library.Get(k).Base);
            p.Items.Add(Library.Prop(k)?p.Attach(i):i);
        }
        add(Kind.Counter,.5f,.5f); add(Kind.Drawers,1.5f,.5f);add(Kind.Sink,2.5f,.5f);
        add(Kind.Counter,3.5f,.5f);add(Kind.Oven,4.5f,.5f);add(Kind.Hood,4.5f,.37f);
        add(Kind.Counter,.5f,1.5f,1);add(Kind.Dishwasher,.5f,2.5f,1);add(Kind.Fridge,.5f,3.5f,1);
        add(Kind.GlassCabinet,.265f,1.5f,1);add(Kind.Shelf,.23f,2.5f,1);
        add(Kind.Microwave,.5f,1.5f,1);add(Kind.Espresso,.55f,2.48f,1);
        add(Kind.Herbs,.44f,.42f);add(Kind.Kettle,3.6f,.41f);add(Kind.CuttingBoard,1.5f,.48f);
        add(Kind.Bar,2.5f,3.5f);add(Kind.Bar,3.5f,3.5f);
        add(Kind.Stool,2.5f,4.4f,2);add(Kind.Stool,3.5f,4.4f,2);add(Kind.Fruit,2.5f,3.5f);
        add(Kind.Bin,.44f,4.49f);add(Kind.Plant,5.66f,.47f);add(Kind.Bistro,5.94f,3.4f);
        add(Kind.Vase,5.94f,3.4f);add(Kind.Chair,5.94f,2.36f);add(Kind.Chair,5.94f,4.44f,2);
        add(Kind.Pendant,5.94f,3.4f);add(Kind.Clock,6.5f,.05f);
        return p;
    }
    public Item Attach(Item i){
        var host=Items.LastOrDefault(v=>Library.Surface(v.K)&&v.Contains(i.Pos));
        return i with {Parent=host?.Id??0,Y=host?.S.H??0};
    }
    public bool EdgeBetween(Item a,Item b){
        return Walls.Any(e=>e.Vertical?
            Abs(e.X-(a.X+b.X)*.5f)<.001f&&a.Z>e.Z-.001f&&a.Z<e.Z+1.001f&&Abs(a.Z-b.Z)<.001f:
            Abs(e.Z-(a.Z+b.Z)*.5f)<.001f&&a.X>e.X-.001f&&a.X<e.X+1.001f&&Abs(a.X-b.X)<.001f);
    }
    public bool Elbow(Item a){
        if(a.K==Kind.Corner)return true;
        if(a.K!=Kind.Counter)return false;
        bool axis=false,cross=false;
        foreach(Item b in Items){
            if(a.Id==b.Id||!Library.Slab(b.K))continue;
            P d=b.Pos-a.Pos;
            if(Abs(d.LengthSquared()-1)>.0001f||Abs(P.Dot(d,Library.Right(b.R)))<.99999f||EdgeBetween(a,b))continue;
            if(Abs(d.X)>.999f)axis=true;else cross=true;
        }
        return axis&&cross;
    }
    public Item? Join(Item a,P direction){
        var b=Items.FirstOrDefault(b=>Library.Slab(b.K)&&P.DistanceSquared(a.Pos+direction,b.Pos)<1e-6f);
        if(b==null||EdgeBetween(a,b))return null;
        bool End(Item i,P d)=>Elbow(i)||Abs(P.Dot(Library.Right(i.R),d))>.9f;
        return End(a,direction)&&End(b,-direction)?b:null;
    }
    public bool Valid(Item a){
        if(!Enum.IsDefined(a.K)||a.Id<=0||a.R is <0 or >3||a.Tint is <0 or >5||!float.IsFinite(a.X+a.Z+a.Y)||
            a.L<-.001f||a.T<-.001f||a.L+a.W>Width+.001f||a.T+a.D>Depth+.001f)return false;
        int layer=Library.Layer(a.K);
        if(layer==2){
            var host=Items.FirstOrDefault(i=>i.Id==a.Parent);
            if(host==null||!Library.Surface(host.K)||Abs(host.S.H-a.Y)>.001f||
               Abs(a.X-host.X)+(a.W-host.W)/2>.002f||Abs(a.Z-host.Z)+(a.D-host.D)/2>.002f)return false;
        }else if(a.Parent!=0||Abs(a.Y-a.S.Base)>.001f)return false;
        if(layer==1){
            var back=a.Pos-Library.Face(a.R)*a.S.D/2;
            if(!Walls.Any(e=>e.Vertical==((a.R&1)!=0)&&e.Type==WallType.Solid&&
                (e.Vertical?Abs(e.X-back.X)<.005f && Abs(e.Z+.5f-back.Y)<=.5f:Abs(e.Z-back.Y)<.005f && Abs(e.X+.5f-back.X)<=.5f)))return false;
        }
        if(layer>=0&&Walls.Any(e=>e.Cross(a)))return false;
        foreach(var b in Items){
            if(b.Id==a.Id||b.Id==a.Parent||b.Parent==a.Id||!a.Overlap(b))continue;
            int other=Library.Layer(b.K);
            if(layer==other)return false;
            if(layer<0||other<0)continue;
            if(a.Y<b.Y+b.S.H-.002f && b.Y<a.Y+a.S.H-.002f)return false;
        }
        return true;
    }
    public bool Sound()=>Width is >=3 and <=30&&Depth is >=3 and <=30&&Floor is >=0 and <3&&Style is >=0 and <3&&
        Items.Count<=1200&&Items.Select(v=>v.Id).Distinct().Count()==Items.Count&&Items.All(Valid)&&
        Walls.Count<=2000&&Walls.All(e=>Enum.IsDefined(e.Type)&&e.X>=0&&e.Z>=0&&e.X+(e.Vertical?0:1)<=Width&&e.Z+(e.Vertical?1:0)<=Depth)&&
        Walls.DistinctBy(e=>(e.X,e.Z,e.Vertical)).Count()==Walls.Count&&Access.Conflict(this)=="";
    public void Put(Item a){
        int index=Items.FindIndex(b=>b.Id==a.Id);
        if(index<0){Items.Add(a);return;}
        var old=Items[index];Items[index]=a;
        for(int j=0;j<Items.Count;j++){
            var b=Items[j];if(b.Parent!=a.Id)continue;
            var at=a.Pos+Library.Rotate(b.Pos-old.Pos,a.R-old.R);
            Items[j]=b with {X=at.X,Z=at.Y,R=(b.R+a.R-old.R)&3};
        }
    }
    public void Drop(int id)=>Items.RemoveAll(i=>i.Id==id||i.Parent==id);
    public void Line(Edge first,int length,bool erase){
        for(int i=0;i<length;i++){
            Edge edge=first with {X=first.X+(first.Vertical?0:i),Z=first.Z+(first.Vertical?i:0)};
            Walls.RemoveAll(e=>e.Same(edge));
            if(!erase)Walls.Add(edge);
        }
    }
    public string Encode()=>JsonSerializer.Serialize(this);
    public static Plan Decode(string data){
        var p=JsonSerializer.Deserialize<Plan>(data);
        if(p==null||!p.Sound())throw new InvalidDataException("Invalid home layout");
        return p;
    }
}
