using System.Windows;
using System.Windows.Media.Media3D;
using N=System.Numerics;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal record Placement(int Id,int Turn,int X,int Z,int Floor){
        internal float Height=>Floor==2?0:.54f+3*Floor;
        internal bool Contains(N.Vector3 v)=>Math.Abs(v.Y-KyotoKitchen.Floor-Height)<1.65 &&
            Math.Abs(v.X-X-.5)<.78 && Math.Abs(v.Z-Z-.5)<.78;
        internal bool Same(Placement other)=>other.X==X && other.Z==Z && other.Floor==Floor;
    }
    internal List<Placement> Furniture=[];
    internal bool Fits(Placement p)=>p.Id is >=0 and <48 && p.Turn is >=0 and <=3 &&
        p.X is >=-62 and <=-37 && p.Z is >=-6 and <=10 && p.Floor is >=-1 and <=2 && Roads.ClearFloor(p);
    internal string Furnish(Placement p,bool lift){
        var old=Furniture.Find(item=>item.Same(p));
        var target=new N.Vector3(p.X+.5f,KyotoKitchen.Floor+p.Height,p.Z+.5f);
        if(PlayerArea!=-1 || Math.Abs(Player.Y-target.Y)>.19 ||
            N.Vector3.DistanceSquared(Player,target)>25 || !Roads.Visible(Player,target,-1))return "Stand closer on this floor.";
        if(lift){
            if(old==null)return "No movable piece here.";
            Furniture.Remove(old);Boards++;return "Lifted "+KyotoKitchen.Pieces[old.Id]+" · board returned.";
        }
        if(old!=null || !Fits(p) || p.Contains(Player))return "Keep the route and fittings clear.";
        if(Boards<1)return "Bring one board from the mill.";
        Furniture.Add(p);Boards--;return KyotoKitchen.Pieces[p.Id]+" placed.";
    }
}

internal sealed partial class TownPaths
{
    internal bool ClearFloor(TownLife.Placement p){
        if(p.Floor==2){
            if(p.X is < -62 or > -57 || p.Z is < -4 or >8 || TownLandscape.Road(p.X+.5,p.Z+.5))return false;
            for(int y=0;y<3;y++)if(town.Land.DesignAt(new Cell(p.X,KyotoKitchen.Floor+y,p.Z))!=null)return false;
            return true;
        }
        var house=town.Lots.Single(l=>l.Home);
        int x=(p.X-house.X)*1000,z=(p.Z-house.Z)*1000,y0=p.Floor*3000;
        if(x>=12000 && z>=6000 || x is >=4000 and <7000 && z>=6000 ||
            z is >=5000 and <8000 && x>=6000 || p.Floor==0 && x is >=4000 and <7000)return false;
        bool supported=false;
        foreach(var b in house.Kit.Parts){
            if(b.X==x && b.Z==z && b.Y==y0-75 && b.Group.StartsWith("floor:"))supported=true;
            if(b.Y>=y0+2260 || b.Y+b.H<=y0+1 || b.X>=x+954 || b.X+b.W<=x+46 || b.Z>=z+954 || b.Z+b.D<=z+46)continue;
            return false;
        }
        return supported;
    }
}

internal sealed partial class ForestWalk
{
    readonly ModelVisual3D furniture=new(),sample=new();
    int room,item,turn,shownLevel=int.MinValue;
    bool decorating;
    TownLife.Placement? cursorPiece;
    readonly Dictionary<(int,int),Model3D> pieces=[];
    Model3D Design(TownLife.Placement p){
        if(!pieces.TryGetValue((p.Id,p.Turn),out var mesh))
            pieces[(p.Id,p.Turn)]=mesh=ForestDistrict.Paint(KyotoKitchen.Piece(p.Id,p.Turn).Parts);
        return mesh;
    }
    static TranslateTransform3D Locate(TownLife.Placement p)=>new(p.X+.5,p.Height+.002,p.Z+.5);
    void DrawRoom(int level,bool hide){
        int at=hide?9:level;
        if(at==shownLevel)return;
        shownLevel=at;furniture.Children.Clear();
        if(hide)return;
        foreach(var p in Life.Furniture)
            if(p.Floor==level || p.Floor==2 && level!=-1)
                furniture.Children.Add(new ModelVisual3D{Content=Design(p),Transform=Locate(p)});
    }
    void PreviewPiece(Point point,int action=0){
        if(!decorating || view.ActualWidth<=0)return;
        var feet=world.Player.Feet;
        int floor=feet.Y<KyotoKitchen.Floor-.3?-1:feet.Y>KyotoKitchen.Floor+2?1:feet.Y>KyotoKitchen.Floor+.35?0:2;
        double y=floor==2?0:.54+3*floor;
        double scale=camera.Width/view.ActualWidth;
        double u=(point.X-view.ActualWidth*.5)*scale;
        double v=(point.Y-view.ActualHeight*.5)*Math.Sqrt(2)*scale-.9-(feet.Y-KyotoKitchen.Floor)+y;
        int x=(int)Math.Floor(feet.X+u*Math.Cos(yaw)+v*Math.Sin(yaw));
        int z=(int)Math.Floor(feet.Z-u*Math.Sin(yaw)+v*Math.Cos(yaw));
        var p=new TownLife.Placement(item,turn,x,z,floor);
        if(action!=0){
            if(action==2 && Life.Furniture.Find(d=>d.Same(p)) is {} old){item=old.Id;turn=old.Turn;room=item/6;}
            Say(Life.Furnish(p,action==2));sample.Content=null;cursorPiece=null;
            shownLevel=int.MinValue;Orders();UpdateView(false);return;
        }
        if(cursorPiece==p)return;
        cursorPiece=p;
        var target=new N.Vector3(x+.5f,KyotoKitchen.Floor+p.Height,z+.5f);
        bool ok=!p.Contains(feet) && Life.Fits(p) && !Life.Furniture.Any(d=>d.Same(p)) &&
            N.Vector3.DistanceSquared(feet,target)<=25 && Life.Roads.Visible(feet,target,-1);
        sample.Content=ok?Design(p):null;sample.Transform=Locate(p);
        location.Text=ok?"Click to place":Life.Furniture.Any(d=>d.Same(p))?"Right click to lift":"No clear floor";
    }
}
