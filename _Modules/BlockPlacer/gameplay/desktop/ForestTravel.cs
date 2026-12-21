using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

internal sealed partial class ForestWalk
{
    readonly ModelVisual3D excursion=new();
    readonly List<(ModelVisual3D slot,Model3D mesh,int tile,bool wall)> cliffs=[];
    readonly List<(ModelVisual3D slot,ValleyRoute.Slime foe)> foes=[];
    Model3D? calm,warning;
    internal ValleyRoute? Route {get;private set;}
    int hearts=6;
    float cooldown,flash;
    string notice="";
    void Report(string text){notice=text;flash=.65f;}
    void Leave(){
        Route=null;cliffs.Clear();foes.Clear();excursion.Children.Clear();
        flash=0;cooldown=0;
    }
    internal void Enter(int id,bool back=false){
        Leave();map=false;walls=0;span=24;heading=back || id==3?0:180;
        var r=Route=world.Areas[id];
        world.Player.Feet=r.Center(r.Landing(back));
        places.SelectedIndex=24+id;stop=24+id;
        var kit=KyotoKitchen.Grotto(r);
        foreach(var g in kit.Parts.GroupBy(p=>p.Group)){
            var mesh=ForestDistrict.Paint(g,g.Key is "bank" or "ground" or "beach" || g.Key.StartsWith("wall"));
            var slot=new ModelVisual3D{Content=mesh};excursion.Children.Add(slot);
            if(g.Key.StartsWith("wall"))cliffs.Add((slot,mesh,int.Parse(g.Key[4..]),true));
            if(g.Key.StartsWith("dig"))cliffs.Add((slot,mesh,int.Parse(g.Key[3..]),false));
        }
        calm=ForestDistrict.Paint(KyotoKitchen.CaveSlime(id,false).Parts);
        warning=ForestDistrict.Paint(KyotoKitchen.CaveSlime(id,true).Parts);
        foreach(var s in r.Slimes){
            var slot=new ModelVisual3D();foes.Add((slot,s));excursion.Children.Add(slot);
        }
        UpdateView(false);
    }
    internal string ActionHint(){
        var p=world.Player.Feet;
        if(Route is not {} r){
            if(Math.Abs(p.X+18.5f)<1.55 && p.Z is >-25 and < -21.8f)return "F  Glowpool";
            if(p.X>50 && p.Z is >=37.3f and <=40.7f)return "F  Tidebell";
            return "";
        }
        int at=r.Cell(p);
        if(r.Beach){
            if(at/r.Width<=1 || at%r.Width==15 && at/r.Width is >=11 and <=14)return "F  Return";
            return at/r.Width>=15?"Fishing jetty":"Tidebell Beach";
        }
        if(at==r.Landing(false))return r.Id==0?"F  Town":"F  Ascend";
        if(r.Descent>=0 && at==r.Landing(true))return "F  Descend";
        int next=at+r.Facing((float)heading);
        return !r.Removed.Contains(next) && r.Tile(next) is 's' or 'o'?"F  Mine":r.Tile(next)=='b'?"Supplies":ValleyRoute.Names[r.Id];
    }
    internal void Use(){
        if(map)return;
        if(selected>=0){Tend();return;}
        var p=world.Player.Feet;
        if(Route is not {} r){
            if(Math.Abs(p.X+18.5f)<1.55 && p.Z is >-25 and < -21.8f)Enter(0);
            else if(p.X>50 && p.Z is >=37.3f and <=40.7f)Enter(3);
            else if(Life.UsePlace() is {Length:>0} message){UpdateView(false);Say(message);}
            else if(Life.Near()!=null)Talk();
            return;
        }
        int at=r.Cell(p);
        if(r.Beach){
            if(at/r.Width<=1 || at%r.Width==15 && at/r.Width is >=11 and <=14)ReturnTown(true);
        }else if(at==r.Landing(false)){
            if(r.Id==0)ReturnTown(false);else Enter(r.Id-1,true);
        }else if(r.Descent>=0 && at==r.Landing(true))Enter(r.Id+1);
        else{
            int next=at+r.Facing((float)heading);
            if(r.Tile(next) is 'o' or 's' && r.Removed.Add(next)){
                if(r.Tile(next)=='o')Life.Ore++;else Life.Goods.Stone++;
                Swing("pick");
                Report(r.Tile(next)=='o'?"Ore":"Stone");UpdateView(false);
            }
        }
    }
    void ReturnTown(bool beach){
        Leave();stop=beach?28:5;places.SelectedIndex=stop;
        world.Player.Feet=beach?new(51,KyotoKitchen.Floor,39):new(-18.5f,KyotoKitchen.Floor,-22.5f);
        heading=beach?-90:0;map=false;walls=0;UpdateView(false);
    }
    internal void Strike(){
        if(map || cooldown>0 || Route is not {Beach:false} r)return;
        cooldown=.32f;
        if(Life.Blades>0)Swing("blade");
        Report(r.Pulse(world.Player.Feet,(float)heading,Math.Max(1,Life.Goods.Blade))?"Pulse hit":"Pulse");
        UpdateView(false);
    }
    void Advance(float dt){
        if(map || Route is not {} r)return;
        cooldown=Math.Max(0,cooldown-dt);flash=Math.Max(0,flash-dt);
        if(r.Advance(world.Player.Feet,dt)){
            Report("Slime hit");
            if(--hearts<=0){hearts=6;ReturnTown(false);return;}
        }
    }
    void RegionView(ValleyRoute r){
        var p=world.Player.Feet;
        foreach(var (slot,mesh,k,wall) in cliffs){
            var d=r.Center(k)-p;
            double a=d.X*Math.Sin(yaw)+d.Z*Math.Cos(yaw),b=d.X*Math.Cos(yaw)-d.Z*Math.Sin(yaw);
            bool show=wall?walls==2 || walls==0 && (map || a<0 || a>6 || Math.Abs(b)>2.7):!r.Removed.Contains(k);
            if(slot.Content!=(show?mesh:null))slot.Content=show?mesh:null;
        }
        foreach(var (slot,s) in foes){
            if(s.Hp<=0){slot.Content=null;continue;}
            var v=s.Position(r);
            slot.Content=s.Wait<.46f && s.Air==0?warning:calm;
            var m=Matrix3D.Identity;
            m.Rotate(new Quaternion(new(0,1,0),Math.Atan2(p.X-v.X,p.Z-v.Z)*180/Math.PI));
            m.Translate(new(v.X,v.Y-KyotoKitchen.Floor,v.Z));
            slot.Transform=new MatrixTransform3D(m);
        }
        location.Text=flash>0?notice:ActionHint();
        if(!r.Beach)angle.Text=$"♥ {hearts}    /    {r.Slimes.Count} slimes";
    }
}
