using System.Text.Json;
namespace NeoniWorld;

enum GardenKind { Flowers,Tree,Seat,Light,Path,Coop,Crops,Erase,Move }
record Planting(string Owner,int X,int Z,GardenKind Kind,int Turn=0){
    public P Tile=>new(X,Z);
    public P Approach=>Tile+Library.Face(Turn);
    public IEnumerable<P> Cells(){
        yield return Tile;
        if(Kind is not (GardenKind.Coop or GardenKind.Crops))yield break;
        P side=Library.Right(Turn),back=-Library.Face(Turn);
        yield return Tile+side;
        yield return Tile+back;
        yield return Tile+side+back;
        if(Kind==GardenKind.Crops){
            yield return Tile+2*back;
            yield return Tile+side+2*back;
        }
    }
}
sealed class Yards {
    public List<Planting> Items {get;set;}=[];
    public Yards Copy()=>new(){Items=[..Items]};
    public static Yards Start(){
        var y=new Yards();
        for(int i=0;i<District.Homes.Length;i++){
            Lot h=District.Homes[i];string name=h.Owner!;
            int edge=h.North?6:1,step=h.North?-1:1;
            int x=i%2==0?10:1;
            int facing=h.North?2:0;
            if(i%3!=1)y.Items.Add(new(name,h.North?4:3,h.North?3:4,GardenKind.Coop,facing));
            if(i%4!=3)y.Items.Add(new(name,h.North?8:7,h.North?2:5,GardenKind.Crops,facing));
            y.Items.Add(new(name,x,edge,GardenKind.Tree));
            y.Items.Add(new(name,x,edge+step*3,GardenKind.Seat,x==10?3:1));
            y.Items.Add(new(name,11-x,edge,GardenKind.Light));
            for(int j=0;j<3+i%3;j++)y.Items.Add(new(name,x==1?4+j:7-j,edge,GardenKind.Flowers));
            for(int j=0;j<2+i%3;j++)y.Items.Add(new(name,j,h.North?0:7,GardenKind.Path));
        }
        return y;
    }
    public bool Valid(){
        if(Items==null||Items.Count>96*District.Homes.Length)return false;
        foreach(var p in Items)if(p==null||p.Kind is <0 or >=GardenKind.Erase||p.Turn is <0 or >3||
            !Inside(p.Tile)||!District.Homes.Any(h=>h.Owner==p.Owner))return false;
        foreach(var h in District.Homes){
            var group=Items.Where(p=>p.Owner==h.Owner).ToArray();
            var cells=new HashSet<P>();
            foreach(var item in group)foreach(var tile in item.Cells())if(!Inside(tile)||!cells.Add(tile))return false;
            var blocked=group.Where(p=>p.Kind!=GardenKind.Path).SelectMany(p=>p.Cells()).ToHashSet();
            // The side passage meets the first tile at the house end of each lawn.
            var gate=new P(0,h.North?0:7);
            if(blocked.Contains(gate))return false;
            HashSet<P> visited=[gate];
            Queue<P> frontier=new();frontier.Enqueue(gate);
            while(frontier.TryDequeue(out var pos))for(int r=0;r<4;r++){
                P next=pos+Library.Face(r);
                if(Inside(next)&&!blocked.Contains(next)&&visited.Add(next))frontier.Enqueue(next);
            }
            foreach(var p in group){
                if(p.Kind is GardenKind.Seat or GardenKind.Coop&&!visited.Contains(p.Approach))return false;
                if(p.Kind==GardenKind.Crops&&!p.Cells().Any(c=>Enumerable.Range(0,4).Any(r=>visited.Contains(c+Library.Face(r)))))return false;
            }
        }
        return true;
    }
    static bool Inside(P p)=>p.X>=0&&p.X<12&&p.Y>=0&&p.Y<8;
    public Planting? At(string owner,P tile)=>Items.FirstOrDefault(p=>p.Owner==owner&&p.Cells().Contains(tile));
    public Yards? TryEdit(Planting item,Planting? move=null){
        if(!Inside(item.Tile))return null;
        var y=Copy();
        if(move!=null&&(move.Owner!=item.Owner||!y.Items.Remove(move)))return null;
        var old=y.At(item.Owner,item.Tile);
        if(item.Kind==GardenKind.Erase){
            if(old==null)return null;
            y.Items.Remove(old);
        }else{
            if(old!=null)return null;
            y.Items.Add(item);
        }
        return y.Valid()?y:null;
    }
    public static Yards Decode(string json){
        var y=JsonSerializer.Deserialize<Yards>(json);
        if(y==null||!y.Valid())throw new InvalidDataException("Invalid plot");
        return y;
    }
}

partial class Scene {
    void Property(Lot h,Yards yards,bool grid){
        float x=h.MidX,z=h.YardZ+4,back=z-h.Side*4.85f,front=h.GateZ,half=h.Half-.28f;
        int colour=h.Tint switch {1=>Plum,2=>0x336d5f,3=>Walnut,_=>Cedar};
        void Fence(float a,float b,float c,float d){
            int count=(int)Ceiling(Abs(c-a)+Abs(d-b));
            for(int k=0;k<=count;k+=2){
                float u=(float)k/count;
                Box(a+(c-a)*u,.445f,b+(d-b)*u,.139f,.88f,.139f,colour);
                Box(a+(c-a)*u,.89f,b+(d-b)*u,.17f,.063f,.17f,Oak);
            }
            foreach(float y in new[]{.32f,.67f})Box((a+c)/2,y,(b+d)/2,Abs(c-a)+.09f,.116f,Abs(d-b)+.09f,colour,0,Wood);
        }
        Fence(x-half,back,x+half,back);
        foreach(int j in Signs){
            Fence(x+j*half,front,x+j*half,back);
            Fence(x+j*half,front,x+j*1.62f,front);
        }
        float walk=x-half+1.09f,entry=z+3.5f*h.Side,turn=front-h.Side*.96f;
        Box(walk,.021f,(entry+turn)/2,1.31f,.022f,Abs(entry-turn)+1.32f,0xddc69a,0,13);
        Box((x+walk)/2,.023f,turn,x-walk,.026f,1.33f,0xddc69a,0,13);
        Box((walk+h.YardX)/2,.02f,entry,h.YardX-walk,.03f,1,0xddc69a,0,13);
        Box(x,.017f,z,12,.028f,8,grid?0xb5c97d:0x96b264,0,12);
        if(grid){
            for(int j=0;j<=12;j++)Box(h.YardX+j,.036f,z,.025f,.009f,8,0xf5ebca);
            for(int j=0;j<=8;j++)Box(x,.036f,h.YardZ+j,12,.009f,.025f,0xf5ebca);
        }
        foreach(var p in yards.Items.Where(p=>p.Owner==h.Owner)){
            float a=h.YardX+p.X+.5f,b=h.YardZ+p.Z+.5f;
            switch(p.Kind){
                case GardenKind.Coop:Local(a,.035f,b,p.Turn*PI/2,()=>Coop(grid,colour));break;
                case GardenKind.Crops:Local(a,.035f,b,p.Turn*PI/2,()=>Crops(h.Tint+p.X));break;
                case GardenKind.Tree:Tree(a,b,2.1f,(int)x+60,true);break;
                case GardenKind.Flowers:
                    Box(a,.14f,b,.98f,.214f,.91f,Oak,.035f,Wood);
                    Box(a,.25f,b,.87f,.035f,.8f,Walnut);
                    for(int j=0;j<6;j++){
                        float px=a+(j%3-1)*.286f,pz=b+(j/3-.5f)*.38f;
                        Ball(px,.356f,pz,.182f,.163f,.185f,Moss,6);
                        Ball(px,.5f+Noise(p.X+j)*.11f,pz,.116f,.123f,.127f,(j+h.Tint)%3==0?0xffdb70:h.Tint==1?0xffede5:0xee8f87,7);
                    }
                    break;
                case GardenKind.Seat:
                    Local(a,.03f,b,p.Turn*PI/2,()=>{
                        foreach(int j in Signs){
                            Box(j*.352f,.48f,-.292f,.087f,.96f,.089f,colour);
                            Box(j*.352f,.22f,.26f,.087f,.44f,.089f,colour);
                        }
                        for(int j=-1;j<=1;j++){
                            Box(0,.45f,j*.199f,.923f,.087f,.179f,Oak,.018f,Wood);
                            Box(0,.766f+j*.14f,-.249f,.912f,.116f,.069f,Oak,.012f,Wood);
                        }
                        if(grid)Box(0,.079f,1,.952f,.018f,.952f,0x68d9c5);
                    });
                    break;
                case GardenKind.Light:Lantern(a,b);break;
                case GardenKind.Path:Box(a,.058f,b,.971f,.042f,.97f,0xe7d2aa,.02f,Stone);break;
            }
        }
    }
}
