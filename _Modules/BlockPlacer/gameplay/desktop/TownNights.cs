using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Roll-away shikibuton, with a quilt over the shoulders. Positive Z
    // runs from the pillow towards the foot of either kind of bed.
    internal static KyotoKitchen Bedding(bool roll,int id){
        var kit=Blank();
        kit.Anchor("night");
        uint cloth=(id%4) switch{0=>indigo,1=>teal,2=>0x844138,_=>0x674863};
        if(roll){
            kit.B(-462,18,-362,924,34,2094,0x90744b);
            for(int j=0;j<20;j++)kit.B(-455,52,-355+104*j,910,7,102,Tone(0xada465,j%4*4));
            kit.B(-449,59,-341,898,89,2051,cream,2);
            kit.B(-309,148,-174,618,102,348,ivory,2);
            kit.B(-459,148,293,918,143,1424,cloth,2);
        }
        int y=roll?291:675;
        if(!roll)kit.B(-339,626,512,678,49,1121,cloth,2);
        kit.B(-347,y,262,694,73,1372,cloth,2);
        kit.B(-365,y+73,255,730,50,137,ivory,2);
        for(int j=0;j<8;j++){
            int a=-327+j*82;
            kit.B(a,y+73,403,76,11,1198,Tone(cloth,j%2*7),2);
            kit.B(a,y+84,1500,76,5,14,honey);
        }
        return kit;
    }
}

internal sealed partial class TownPaths
{
    internal sealed record Bed(Place Approach,float X,float Z,int Direction,bool Roll);
    internal readonly Bed[] Berths=new Bed[16];
    internal readonly Dictionary<Place,(Vector3 Seat,float Facing)> Chairs=[];
    void PrivateHomes(){
        Chain("north","pine",-8,TownLandscape.Lane(-8,false));
        Chain("orchard","pineEast",20,TownLandscape.Lane(20,false),(20,-6));
        Connect("pine","pineEast");
        Chain("tea","willow",-9,TownLandscape.Lane(-9,true),(-9,39));
        Chain("lane","willowEast",28,TownLandscape.Lane(28,true),(28,39));
        Connect("willow","willowEast");
        for(int i=6;i<16;i++){
            var (id,x,z,north,_)=ForestDistrict.Lanes[i-6];
            float X(float a)=>x+(north?14-a:a);
            float Z(float a)=>z+(north?12-a:a);
            string room="room"+i,lane=north?"willow":"pine";
            float road=TownLandscape.Lane(X(7),north);
            if(x>0)lane+="East";
            if(x+7==Points[lane].Feet.X)Chain(lane,room,X(7),Z(6.7f));
            else Chain(lane,room,X(7),Z(6.7f),(X(7),road));
            float cx=(id switch{12=>11.095f,14=>11.931f,_=>11.417f})+(id==16?0:.41f);
            float side=id==13?12.4f:13.3f;
            // bed6..15 and their turns remain traversable for old checkpoints.
            string key="private"+i;
            Chain(room,"door"+i,X(13.3f),Z(4.28f),(X(13.3f),Z(6.7f)));
            if(id==13)Chain("door"+i,"chair"+i,X(side),Z(4.28f));
            Chain((id==13?"chair":"door")+i,key,X(cx),Z(2.7f),(X(side),Z(2.7f)));
            Berths[i]=new(Points[key],X(cx),Z(.465f),north?-1:1,false);
            float mid=2.805f+(id is 10 or 13 or 15?0:.326f);
            Chain(room,"table"+i,X(4.94f),Z(1.85f),(X(4.94f),Z(6.7f)));
            for(int j=0;j<2;j++){
                string chair=$"tea{i}/{j}";
                float row=j==0?2.69f:4.33f;
                Chain("table"+i,chair,X(mid+.93f),Z(row),(X(4.94f),Z(row)));
                Chairs.Add(Points[chair],(new(X(mid),KyotoKitchen.RaisedFloor,Z(j==0?2.84f:4.21f)),north==(j==0)?180:0));
            }
        }
    }
    void Lodgings(){
        // Add after the original junctions so a saved trip keeps its keys.
        for(int i=0;i<6;i++){
            var (id,x,z,north)=ForestDistrict.Homes[i];
            float X(float a)=>x+(north?14-a:a);
            float Z(float a)=>z+(north?12-a:a);
            int sign=north?-1:1;
            float cx=(id switch{12=>11.095f,14=>11.931f,_=>11.417f})+(id==16?0:.41f);
            string lane="home"+i;
            if(id==13){Chain(lane,"by-chair",X(12.4f),Z(4.28f));lane="by-chair";}
            Chain(lane,"bed"+i,X(cx),Z(2.7f),(X(id==13?12.4f:13.3f),Z(2.7f)));
            Berths[i]=new(Points["bed"+i],X(cx),Z(.465f),sign,false);
            for(int j=0;j<(i<4?2:1);j++){
                float a=9.025f+1.01f*j;
                int k=i+6*(j+1);
                Chain("room"+i,"bed"+k,X(a),Z(7.89f),(X(a),Z(6.7f)));
                Berths[k]=new(Points["bed"+k],X(a),Z(10.19f),-sign,true);
            }
            // Dining chairs on opposing sides. Walk up beside the chair.
            float mid=2.805f+(id is 10 or 13 or 15?0:.326f);
            for(int j=0;j<2;j++){
                string key=$"tea{i}/{j}";
                float row=j==0?2.84f:4.21f;
                Chain("home"+(i+6),key,X(mid+.93f),Z(j==0?2.69f:4.33f),(X(4.94f),Z(j==0?2.69f:4.33f)));
                Chairs.Add(Points[key],(new(X(mid),KyotoKitchen.RaisedFloor,Z(row)),(north==(j==0))?180:0));
            }
            if(i<4){
                string key=$"tea{i}/2";
                Chain("home"+(i+6),key,X(4.94f),Z(3.51f));
                Chairs.Add(Points[key],(new(X(mid+1.01f),KyotoKitchen.RaisedFloor,Z(3.51f)),north?90:-90));
            }
        }
        Chairs.Add(Points["coffee1"],(new(-20.48f,KyotoKitchen.RaisedFloor,31.231f),0));
        Chairs.Add(Points["coffee2"],(new(-20.48f,KyotoKitchen.RaisedFloor,32.653f),180));
        Chairs.Add(Points["guest"],(new(-15.52f,KyotoKitchen.RaisedFloor,32.424f),180));
    }
}

internal sealed partial class ForestWalk
{
    internal bool BedBlocked(Vector3 from,Vector3 to){
        foreach(var p in Life.People){
            if(!p.Sleeping || !p.Berth.Roll)continue;
            var bed=p.Berth;
            bool Inside(Vector3 v)=>Math.Abs(v.X-bed.X)<.73f &&
                (v.Z-bed.Z)*bed.Direction is >-.62f and <2f;
            if(Inside(to) && !Inside(from))return true;
        }
        return false;
    }
    Model3D Sleeping(TownLife.Resident p){
        if(frames.TryGetValue((p.Id,6),out var model))return model;
        var bed=p.Berth;
        var kit=KyotoKitchen.Bedding(bed.Roll,p.Id);
        var tenant=new Tenant(p.Name,0,Array.IndexOf(Valley.TownNames,p.Name));
        var parts=NeighbourModel.Parts(tenant).Where(b=>b.Joint=="neck");
        var head=ExplorerModel.Bake(parts,false,small:true)[""];
        var bounds=head.Bounds;
        var face=new Model3DGroup{Children={head}};
        var m=Matrix3D.Identity;
        m.Rotate(new System.Windows.Media.Media3D.Quaternion(new(1,0,0),-90));
        m.Translate(new(0,(bed.Roll?.25:.646)-bounds.Z,bounds.Y+bounds.SizeY*.62));
        face.Transform=new MatrixTransform3D(m);
        var group=new Model3DGroup{Children={ForestDistrict.Paint(kit.Parts),face}};
        group.Freeze();return frames[(p.Id,6)]=group;
    }
}
