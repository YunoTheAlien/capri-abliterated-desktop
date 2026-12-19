using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

internal sealed partial class HousePlan
{
    const string orbitHelp="Drag to orbit    ·    Right drag to pan    ·    Wheel to zoom    ·    ←  →  quarter turn";
    readonly Button edit=new();
    readonly TextBlock hints=new();
    readonly Dictionary<int,KyotoKitchen.Site> layout=KyotoKitchen.Layout();
    readonly Dictionary<int,KyotoKitchen> originals=[];
    readonly Dictionary<int,Location> placed=[];
    readonly Stack<(int key,Location before)> history=[];
    readonly record struct Location(int X,int Z,int Turns);
    bool editing;
    int selected;
    Point start;
    internal void Edit(){
        if(level is 3 or 7)return;
        editing=!editing;selected=0;
        edit.Content=editing?"Done":"Arrange";
        hints.Text=editing?"Pick furniture, then floor    ·    R rotate    ·    Z undo    ·    Preview only":orbitHelp;
        showGrid=editing;Overlay();Person();
        resident.Content=editing?null:resident.Content;
    }
    static string Group(KyotoKitchen.Site s)=>s.Kind+":"+s.Key;
    KyotoKitchen PlacedHome(int level){
        if(!originals.TryGetValue(level,out var source)){
            source=level switch{4=>KyotoKitchen.Smithy(),5=>KyotoKitchen.StoneYard(),6=>KyotoKitchen.WoodShop(),_=>KyotoKitchen.Home(level)};
            originals[level]=source;
            foreach(var s in layout.Values.Where(s=>s.Interior && s.Level==level && s.Kind!="" && s.Kind is not ("up" or "down")))
                placed[s.Key]=new(s.X,s.Z,0);
        }
        var home=KyotoKitchen.Blank();
        var moved=placed.Where(kv=>layout[kv.Key].Level==level).ToDictionary(kv=>Group(layout[kv.Key]),kv=>kv.Key);
        foreach(var part in source.Parts)
            home.Parts.Add(moved.TryGetValue(part.Group,out int k)?At(part,layout[k],placed[k]):part);
        return home;
    }
    static KyotoKitchen.Part At(KyotoKitchen.Part p,KyotoKitchen.Site s,Location l){
        int x=p.X-s.X*1000,z=p.Z-s.Z*1000,w=p.W,d=p.D,depth=s.D,width=s.W;
        for(int j=0;j<l.Turns;j++){
            (x,z)=(depth*1000-z-d,x);(w,d)=(d,w);(width,depth)=(depth,width);
        }
        return p with{X=x+l.X*1000,Z=z+l.Z*1000,W=w,D=d};
    }
    static bool Covers(KyotoKitchen.Site s,Location l,int x,int z){
        int w=l.Turns%2==0?s.W:s.D,d=l.Turns%2==0?s.D:s.W;
        int a=x-l.X,b=z-l.Z;
        if(a<0 || b<0 || a>=w || b>=d)return false;
        if(s.Kind!="neoni-chaise")return true;
        for(int j=0;j<l.Turns;j++){
            (a,b)=(b,w-1-a);(w,d)=(d,w);
        }
        return a==0 || b==0;
    }
    internal int Selection=>selected;
    internal void Pick(Point mouse){
        if(VisualTreeHelper.HitTest(stage,mouse) is not RayMeshGeometry3DHitTestResult hit)return;
        int x=(int)Math.Floor(hit.PointHit.X),z=(int)Math.Floor(hit.PointHit.Z);
        int k=placed.Keys.FirstOrDefault(key=>layout[key].Level==level && Covers(layout[key],placed[key],x,z));
        if(k!=0){
            selected=selected==k?0:k;
            caption.Text=selected==0?"Select an item":layout[k].Kind.Replace("neoni-","").Replace('-',' ');
        }else if(selected!=0)MoveFurniture(selected,x,z,0);
    }
    internal bool MoveFurniture(int k,int x,int z,int turns){
        if(!placed.TryGetValue(k,out var orig) || layout[k].Level!=level)return false;
        var s=layout[k];Location candidate=new(x,z,(orig.Turns+turns)%4);
        bool Blocked(){caption.Text="No clearance";return false;}
        int w=candidate.Turns%2==0?s.W:s.D,d=candidate.Turns%2==0?s.D:s.W;
        for(int a=x;a<x+w;a++)for(int b=z;b<z+d;b++){
            if(!Covers(s,candidate,a,b))continue;
            if(level==6 && KyotoKitchen.JoineryAisle(a,b))return Blocked();
            if(level<3 && KyotoKitchen.HomeAisle(level,a,b))return Blocked();
            var tile=layout.Values.FirstOrDefault(q=>q.Level==level && q.X==a && q.Z==b && q.Interior);
            if(tile==null || tile.Kind is "up" or "down" || tile.Edges.Contains("open-sliding-doorway") || tile.Edges.Contains("haul-path") ||
                a>x && tile.Edges[3]!="" || b>z && tile.Edges[0]!="")return Blocked();
            if(placed.Keys.Any(key=>key!=k && layout[key].Level==level && Covers(layout[key],placed[key],a,b)))return Blocked();
        }
        var rest=PlacedHome(level).Parts.Where(p=>p.Group!=Group(s) && p.Y+p.H>10 &&
            p.X<(x+w)*1000+200 && p.X+p.W>x*1000-200 && p.Z<(z+d)*1000+200 && p.Z+p.D>z*1000-200).ToArray();
        foreach(var p in originals[level].Parts.Where(p=>p.Group==Group(s))){
            var a=At(p,s,candidate);
            if(rest.Any(b=>a.X<b.X+b.W && b.X<a.X+a.W && a.Y<b.Y+b.H && b.Y<a.Y+a.H &&
                a.Z<b.Z+b.D && b.Z<a.Z+a.D))return Blocked();
        }
        history.Push((k,orig));placed[k]=candidate;
        caption.Text=$"{s.Kind.Replace("neoni-","").Replace('-',' ')}   {w} × {d}";
        RefreshLayout();return true;
    }
    internal void Undo(){
        if(history.Count==0)return;
        var (key,before)=history.Pop();
        placed[key]=before;selected=0;
        InvalidateFloor(layout[key].Level);
        Scene();caption.Text="Undone";
    }
    void RefreshLayout(){
        InvalidateFloor(level);
        Scene();
    }
    void InvalidateFloor(int floor){
        for(int j=0;j<3;j++){
            scenes.Remove((floor,j));
            if(floor<3)scenes.Remove((7,j));
        }
        if(floor<3)scenes.Remove((7,3));
    }
}
