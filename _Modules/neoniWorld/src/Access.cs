namespace NeoniWorld;

// Sample a visitor's clearance through the plan in quarter tiles.
static class FloorAccess {
    internal static HashSet<P> Reachable(Plan p){
        var free=new HashSet<P>();
        var doors=p.Walls.Where(e=>e.Type==WallType.Door).ToArray();
        var solids=p.Walls.Where(e=>e.Type!=WallType.Door).ToArray();
        var objects=p.Items.Where(i=>Library.Layer(i.K)==0).ToArray();
        for(int z=1;z<4*p.Depth;z++)for(int x=1;x<4*p.Width;x++){
            P q=new(.25f*x,.25f*z);
            if(objects.Any(v=>v.Contains(q,.22f)))continue;
            if(solids.Any(e=>Abs(e.X+(e.Vertical?0:.5f)-q.X)<(e.Vertical?.23f:.72f)&&
                             Abs(e.Z+(e.Vertical?.5f:0)-q.Y)<(e.Vertical?.72f:.23f)))continue;
            free.Add(q);
        }
        var found=new HashSet<P>();
        if(free.Count==0)return found;
        P entry=doors.Length>0?new(doors[^1].X+(doors[^1].Vertical?0:.5f),doors[^1].Z+(doors[^1].Vertical?.5f:0)):new(0,0);
        var todo=new Queue<P>();todo.Enqueue(free.MinBy(v=>P.DistanceSquared(entry,v)));
        while(todo.TryDequeue(out var v)){
            if(!found.Add(v))continue;
            for(int j=0;j<4;j++){
                P n=v+Library.Right(j)*.25f;
                if(free.Contains(n)&&!found.Contains(n))todo.Enqueue(n);
            }
        }
        return found;
    }
}

// Floor reservations may share an aisle, never a hard footprint. A dining chair
// facing its table is used from behind. Undocked seats need clear space ahead.
readonly record struct Access(P Center,float W,float D,string Label,int Owner=0){
    public bool Blocked(Plan p){
        if(Center.X<W/2-.001f||Center.Y<D/2-.001f||Center.X+W/2>p.Width+.001f||Center.Y+D/2>p.Depth+.001f)return true;
        foreach(var b in p.Items){
            if(b.Id==Owner||Library.Layer(b.K)!=0)continue;
            if(Abs(b.X-Center.X)<(b.W+W)/2-.001f&&Abs(b.Z-Center.Y)<(b.D+D)/2-.001f)return true;
        }
        foreach(var e in p.Walls){
            if(Abs(e.X+(e.Vertical?0:.5f)-Center.X)<(W+(e.Vertical?0:1))*.5f-.001f&&
               Abs(e.Z+(e.Vertical?.5f:0)-Center.Y)<(D+(e.Vertical?1:0))*.5f-.001f)return true;
        }
        return false;
    }
    public static IEnumerable<Access> Zones(Plan p){
        foreach(var e in p.Walls){
            if(e.Type!=WallType.Door)continue;
            P at=new(e.X+(e.Vertical?0:.5f),e.Z+(e.Vertical?.5f:0));
            for(int sign=-1;sign<=1;sign+=2){
                var c=at+(e.Vertical?P.UnitX:P.UnitY)*(.5f*sign);
                if(c.X>0&&c.X<p.Width&&c.Y>0&&c.Y<p.Depth)yield return new(c,1,1,"Door");
            }
        }
        foreach(var a in p.Items){
            var f=Library.Face(a.R);
            float w=Max(1,a.S.W),d=a.S.D/2;
            string label=a.S.Name;
            switch(a.K){
                case Kind.Chair: case Kind.Stool:
                    bool dining=false;
                    foreach(var t in p.Items){
                        if(a.K==Kind.Stool?t.K!=Kind.Bar:t.K is not (Kind.Bistro or Kind.Table))continue;
                        if(t.Contains(a.Pos+f*(d+.19f))&&(t.K!=Kind.Bar||(t.R+2)%4==a.R)){dining=true;break;}
                    }
                    if(dining){f=-f;label+=" pull-out";}
                    break;
                case Kind.Sofa:case Kind.Loveseat:case Kind.Bench:case Kind.Armchair:
                case Kind.Drawers:case Kind.Sink:case Kind.Dishwasher:case Kind.Oven:case Kind.Pantry:
                case Kind.Fridge:case Kind.Sideboard:case Kind.Television:break;
                case Kind.Counter: if(p.Elbow(a))continue;break;
                case Kind.Microwave:case Kind.Cupboard:case Kind.GlassCabinet:
                    var host=p.Items.FirstOrDefault(b=>Library.Layer(b.K)==0 && b.Contains(a.Pos));
                    if(host!=null)d=P.Dot(host.Pos-a.Pos,f)+(f.X==0?host.D:host.W)/2;
                    break;
                default:continue;
            }
            yield return new(a.Pos+f*(d+.5f),f.X==0?w:1,f.X==0?1:w,label,a.Id);
        }
    }
    public static string Conflict(Plan p){
        foreach(var a in Zones(p))if(a.Blocked(p))return a.Label+" needs one clear tile";
        return "";
    }
}
