using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using N=System.Numerics;

namespace BlockPlacer.Workshop;

internal sealed partial class ForestWalk
{
    internal readonly TownLife Life;
    readonly TextBlock dayLabel=new(),notes=new();
    readonly AmbientLight sky=new(Color.FromRgb(151,143,137));
    readonly ModelVisual3D crowd=new(),sparks=new();
    readonly ModelVisual3D mintBeds=new(){Transform=new TranslateTransform3D(85,0,-15)};
    readonly Dictionary<(int,byte),Model3D> mintModels=[];
    readonly Dictionary<(int,int),Model3D> frames=[];
    readonly Model3D paper=Lit(false),spark=Lit(true);
    static Model3D Lit(bool small){
        var group=ForestDistrict.Paint(KyotoKitchen.PaperLight(small).Parts).Clone();
        foreach(var part in group.Children.OfType<GeometryModel3D>()){
            var light=new EmissiveMaterial(new SolidColorBrush(small?Color.FromRgb(214,137,66):Color.FromRgb(121,64,23)));
            part.Material=new MaterialGroup{Children={part.Material,light}};
        }
        group.Freeze();return group;
    }
    TownLife.Resident? talking;
    int rate=1;
    bool paused;
    float timeout;
    string message="";
    void Say(string s){message=s;timeout=5;LifeView();}
    void Talk(){
        if(talking!=null){talking=null;timeout=0;LifeView();return;}
        talking=Life.Near();
        if(talking==null)Say("Walk up to a neighbour first.");
        else{
            var reply=Life.Ask(talking);
            Say(talking.HeartLabel+"   /   "+reply+"    B  story    G  gift    H  help    Y  close");
        }
    }
    internal bool LifeKey(Key key){
        if(ledger.Visibility==System.Windows.Visibility.Visible){
            if(key is Key.Escape or Key.B)OpenOrders();
            else if(key==Key.R && decorating){turn=(turn+1)%4;Orders();PreviewPiece(Mouse.GetPosition(view));}
            else if(key==Key.F5)Record();
            return true;
        }
        if(key==Key.B && talking==null && !map){OpenOrders();return true;}
        if(map && key is Key.Y or Key.G or Key.H)return true;
        if(talking is {} p){
            if(key is Key.Y or Key.Escape){Talk();return true;}
            if(key==Key.B){Say(p.HeartLabel+"   /   "+Life.Story(p)+"    Y  close");return true;}
            if(key is Key.Enter or Key.N or Key.G or Key.H or Key.J){
                talking=null;
                var reply=Life.Answer(p,key==Key.Enter?'A':key.ToString()[0]);
                Say(p.HeartLabel+"   /   "+reply);
            }
            return true;
        }
        switch(key){
            case Key.F5:Record();break;
            case Key.K:Say(Life.Calendar());break;
            case Key.T:rate=rate==1?4:rate==4?16:1;paused=false;break;
            case Key.P:paused=!paused;break;
            case Key.Y:Talk();break;
            case Key.I:
                Say($"Flowers {Life.Flowers}    Cedar birds {Life.Carvings}    Food {Life.Snacks}    Tokens {Life.Tokens}    Blades {Life.Blades}    Rods {Life.Rods}    Cedar {Life.Boards}    Ore {Life.Ore}");break;
            default:return false;
        }
        LifeView();return true;
    }
    internal void TownTick(float dt){
        if(talking!=null || ledger.Visibility==System.Windows.Visibility.Visible)return;
        timeout-=dt;
        if(!paused)Life.Advance(dt*rate);
        if(Life.Notice!=""){Say(Life.Notice);Life.Notice="";}
        LifeView();
    }
    internal void LifeView(){
        WorkView();
        var player=Life.Player=Life.Seated?TownLife.GuestSeat:world.Player.Feet;
        Life.PlayerArea=Route?.Id??-1;
        int t=Life.Time;
        var pace=paused || talking!=null?"paused":rate+"×";
        int minutes=300+t*3/2;
        dayLabel.Text=$"Day {Life.Day}    {minutes/60%24:00}:{minutes%60:00}    {Life.Light}    {pace}";
        var nearby=map?null:Life.Near();
        var use=map?"":Life.LocalAction();
        var line=Life.EventOpen?Life.Tonight:t<560?"19:00   /   "+Life.Tonight:"The evening gathering has ended.";
        if(Life.Booked>=0 && t<490)line=Life.Plan+" · "+TownLife.Names[Life.Booked]+
            (Life.Joined==12?" · Shared":Life.Booking=="guest" && !Life.Seated?" · F sit at the right table":"");
        if(nearby!=null)line="Y  Talk   /   "+nearby.Name+"     ·     "+line;
        if(use.Length>0)line="F  "+use+"     ·     "+line;
        notes.Text=talking!=null || timeout>0?message:line;
        if(notes.ToolTip as string!=notes.Text)notes.ToolTip=notes.Text;
        double dark=Route is {Beach:false}?0:t<65?.39*(65-t)/65:Math.Clamp((t-520)/92d,0,1)*.68;
        sky.Color=Color.FromRgb((byte)(151-119*dark),(byte)(143-122*dark),(byte)(137-65*dark));
        for(int i=0;i<12;i++)if(visibleBeds[i]!=growth[i] && Route==null)Grow(i,growth[i]);
        for(int i=0;i<6;i++){
            if(mintBeds.Children.Count<=i)mintBeds.Children.Add(new ModelVisual3D());
            var slot=(ModelVisual3D)mintBeds.Children[i];
            var k=(i,Life.Mint[i]);
            if(!mintModels.TryGetValue(k,out var plant))
                mintModels[k]=plant=ForestDistrict.Paint(KyotoKitchen.Mint(i,Life.Mint[i]).Parts);
            slot.Content=Route==null && player.Y>=KyotoKitchen.Floor-.3?plant:null;
        }
        while(crowd.Children.Count<Life.People.Length)crowd.Children.Add(new ModelVisual3D());
        foreach(var person in Life.People){
            var node=(ModelVisual3D)crowd.Children[person.Id];
            var v=person.Feet;
            if(person.Area!=Life.PlayerArea || !map && N.Vector3.DistanceSquared(player,v)>span*span*2 ||
                player.Y<KyotoKitchen.Floor-.3){
                node.Content=null;continue;
            }
            if(person.Sleeping){
                var bed=person.Berth;
                node.Content=Sleeping(person);
                var transform=Matrix3D.Identity;
                if(bed.Direction<0)transform.Rotate(new Quaternion(new(0,1,0),180));
                transform.Translate(new(bed.X,KyotoKitchen.Plinth/1000d,bed.Z));
                node.Transform=new MatrixTransform3D(transform);continue;
            }
            var seat=Life.Roads.Chairs.GetValueOrDefault(person.At);
            bool sit=person.Arrived && seat.Seat!=default;
            int frame=sit?5:person.Arrived || map?0:1+(int)(person.Distance*3)%4;
            if(person.Activity=="Delivering tea")frame+=8;
            var model=Pose(person,frame);
            if(sit)v=seat.Seat;
            node.Content=model;
            var m=Matrix3D.Identity;
            m.Rotate(new Quaternion(new(0,1,0),sit?seat.Facing:person.Facing));
            m.Translate(new(v.X,v.Y-KyotoKitchen.Floor-model.Bounds.Y,v.Z));
            node.Transform=new MatrixTransform3D(m);
        }
        Lights();
    }
    Model3D Pose(TownLife.Resident p,int frame){
        if(frames.TryGetValue((p.Id,frame),out var model))return model;
        int look=Array.IndexOf(Valley.TownNames,p.Name);
        var who=new Tenant(p.Name,0,look);
        if(frame==0)return frames[(p.Id,frame)]=NeighbourModel.Mesh(who,true);
        bool sit=frame is 5 or -5,carry=frame>=8;
        Dictionary<string,N.Quaternion> joints=[];
        foreach(int s in new[]{-1,1}){
            string side=s==1?"left":"right";
            float swing=s*MathF.Sin(frame*MathF.PI/2);
            void Bend(string joint,float angle)=>joints[side+joint]=N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitX,angle);
            Bend("Hip",sit?-1.5f:swing*.46f-.09f);
            Bend("Knee",sit?1.54f:Math.Max(0,s*MathF.Cos(frame*MathF.PI/2))*.55f);
            Bend("Shoulder",carry?-.23f:sit?-.32f:-swing*.34f);
            Bend("Elbow",carry?-1.21f:sit?-.81f:-.14f);
        }
        var rest=Explorer.JointTransforms();
        var pose=Explorer.JointTransforms(joints);
        var parts=frame==-5?HouseResident.Workwear(who):NeighbourModel.Parts(who);
        var boxes=parts.Select(b=>{
            N.Matrix4x4.Invert(rest[b.Joint],out var inverse);
            return b with{Pose=b.Pose*inverse*pose[b.Joint]};
        });
        Model3D mesh=ExplorerModel.Bake(boxes,false,small:true)[""];
        if(carry){
            var set=new Model3DGroup{Children={mesh,ForestDistrict.Paint(KyotoKitchen.TeaCarrier().Parts)}};
            set.Freeze();mesh=set;
        }
        return frames[(p.Id,frame)]=mesh;
    }
    void Lights(){
        bool river=Life.Festival<0;
        int count=Route!=null || !Life.EventOpen?0:river?72:Life.Festival==3 && Life.Time>=600?16:0;
        while(sparks.Children.Count<count)sparks.Children.Add(new ModelVisual3D());
        for(int j=0;j<sparks.Children.Count;j++){
            var node=(ModelVisual3D)sparks.Children[j];
            if(j>=count){node.Content=null;continue;}
            double a=j*2.39996;
            double t=((Life.Clock-560+j*11)%34)/34d;
            node.Content=river?spark:paper;
            if(river){
                double phase=((Life.Clock+j/24*2)%6)/6d;
                double b=j*Math.PI/12;
                double radius=(j%2==0?4.6:3.3)*Math.Sqrt(phase);
                node.Transform=new TranslateTransform3D(57+j/24+Math.Cos(b)*radius*.4,
                    4+Math.Sin(b)*radius+5*phase*(1-phase),19+5*(j/24)+Math.Cos(b)*radius);
            }else{
                node.Transform=new TranslateTransform3D(77+Math.Sin(a)*5,1.7+t*8,27.5+Math.Cos(a)*4.5);
            }
        }
    }
}
