namespace NeoniWorld;
enum Tool { Select, Wall, Window, Door, Erase }
sealed class Studio {
    public Plan Home=Plan.Start();
    public Camera Cam=new();
    public int Walls,Mode,View;
    public bool Grid,Evening,Routes;
    public Item? Held;
    public bool Fresh,Okay;
    public Tool Tool;
    public P? From;
    public Edge[]? Line;
    public string Message="";
    public readonly Stack<Plan> Undo=new(),Redo=new();
    public string SnapName=>new[]{"Tiles","Half tile","Quarter","Free"}[Mode];
    public string WallName=>new[]{"Cutaway","Full walls","Walls off"}[Walls];
    public float Spacing=>new[]{1f,.5f,.25f,0f}[Mode];
    public void Cancel(){
        Held=null;From=null;Line=null;Fresh=false;Okay=false;Message="";Tool=Tool.Select;
    }
    public void Commit(Plan after,string message){
        Undo.Push(Home);Redo.Clear();
        Home=after;Cancel();Message=message;
    }
    public bool History(bool undo){
        Cancel();
        var stack=undo?Undo:Redo;
        if(!stack.TryPop(out Plan? p))return false;
        (undo?Redo:Undo).Push(Home); Home=p; Message=undo?"Undone":"Redone";return true;
    }
    public void Choose(Kind k){
        Cancel();
        Fresh=true;
        var spec=Library.Get(k);
        Held=new(Home.Next,k,-4,-4,0,spec.Base);
        Message="Move over the room";
    }
    public void Pick(Item item){
        Cancel();Held=item;Okay=true;
    }
    public void Delete(Item item){
        var next=Home.Copy();next.Drop(item.Id);
        foreach(Item c in Home.Items.Where(i=>i.K==Kind.Counter&&Home.Elbow(i)&&i.Id!=item.Id))
            if(!next.Elbow(c))next.Put(c with {K=Kind.Corner});
        if(!next.Sound()){Cancel();Message="Move the neighbouring items first";return;}
        Commit(next,item.S.Name+" removed");
    }
    public void CopyItem(){
        if(Held==null||Fresh)return;
        Held=Held with {Id=Home.Next};Fresh=true;Okay=false;
    }
    public bool Visible(Item a){
        if(!Library.Wall(a.K))return true;
        if(Walls==2)return false;
        if(Walls==1)return true;
        var p=a.Pos-Library.Face(a.R)*a.S.D*.5f;
        return !(p.X<.001f&&Cam.Direction.X<-.03f||p.X>Home.Width-.001f&&Cam.Direction.X>=-.03f||
            p.Y<.001f&&Cam.Direction.Z<0||p.Y>Home.Depth-.001f&&Cam.Direction.Z>=0);
    }
    public Item? PickAt(Point mouse){
        var src=Cam.World(mouse,-1);
        V d=-Cam.Direction;
        float near=float.PositiveInfinity;
        Item? hit=null;
        foreach(var a in Home.Items){
            if(!Visible(a)||a.K==Kind.Pendant&&View is 1 or 4)continue;
            var lo=new V(a.L,a.Y,a.T); var hi=lo+new V(a.W,a.S.H,a.D);
            float min=0,max=60;
            for(int i=0;i<3;i++){
                if(Abs(d[i])<.00001f){ if(src[i]<lo[i]||src[i]>hi[i])max=-1;continue;}
                float u=(lo[i]-src[i])/d[i],v=(hi[i]-src[i])/d[i];
                min=Max(min,Min(u,v));max=Min(max,Max(u,v));
            }
            if(min<=max&&min<near){hit=a;near=min;}
        }
        return hit;
    }
    static float Snap(float v,float step,float origin)=>step==0?v:origin+Round((v-origin)/step)*step;
    static float SnapAxis(float q,float size,float step,int length){
        float origin=size<1?.5f:size/2;
        return Math.Clamp(Snap(q,step,origin),size/2,length-size/2);
    }
    public void Position(Point mouse,bool free=false){
        if(Held==null)return;
        Item a=Held;
        P q=Cam.Plane(mouse,a.S.Base);
        float spacing=free?0:Spacing;
        if(a.W>Home.Width||a.D>Home.Depth){Okay=false;Message="Too large for this room";return;}
        if(Library.Prop(a.K)){
            Item? target=null;
            foreach(var b in Home.Items.Where(o=>Library.Surface(o.K)).OrderByDescending(o=>o.S.H)){
                var at=Cam.Plane(mouse,b.S.H);
                if(!b.Contains(at,.09f)||b.W<a.W||b.D<a.D)continue;
                target=b;q=at;break;
            }
            if(target!=null){
                float step=Min(.125f,spacing);
                float x=Math.Clamp(Snap(q.X,step,target.X),target.L+a.W/2,target.L+target.W-a.W/2);
                float z=Math.Clamp(Snap(q.Y,step,target.Z),target.T+a.D/2,target.T+target.D-a.D/2);
                a=a with {X=x,Z=z,Y=target.S.H,Parent=target.Id};
            }else a=a with {X=q.X,Z=q.Y,Y=0,Parent=0};
        }else if(Library.Wall(a.K)){
            float best=float.MaxValue;
            foreach(var e in Home.Walls.Where(e=>e.Type==WallType.Solid)){
                bool outer=e.Vertical?e.X==0||e.X==Home.Width:e.Z==0||e.Z==Home.Depth;
                var m=new P(e.X+(e.Vertical?0:.5f),e.Z+(e.Vertical?.5f:0));
                var center=Cam.Screen(new(m.X,a.Y+a.S.H*.5f,m.Y));
                float dst=P.Distance(new(center.X,center.Y),new(mouse.X,mouse.Y));
                if(dst>=best)continue;
                int turn=e.Vertical?(e.X==Home.Width?3:1):(e.Z==Home.Depth?2:0);
                if(!outer && P.Dot(Cam.Direction.XZ(),Library.Face(turn))<0)turn=(turn+2)&3;
                P at=m+Library.Face(turn)*a.S.D/2;
                Item b=a with {X=at.X,Z=at.Y,R=turn};
                if(!Visible(b))continue;
                best=dst; a=b;
            }
            if(best>Cam.Height/Cam.Span*1.35f){Okay=false;Message="Point at a visible wall";Held=a;return;}
        }else{
            float x=SnapAxis(q.X,a.W,spacing,Home.Width),z=SnapAxis(q.Y,a.D,spacing,Home.Depth);
            a=a with {X=x,Z=z};
            if(a.K is Kind.Chair or Kind.Stool && !free){
                float nearest=.46f;
                foreach(var table in Home.Items){
                    if(a.K==Kind.Stool?table.K!=Kind.Bar:table.K is not (Kind.Table or Kind.Bistro))continue;
                    for(int i=0;i<4;i++){
                        if(table.K==Kind.Bar&&i!=table.R)continue;
                        P f=Library.Face(i);
                        float radius=(i%2==0?table.D:table.W)/2;
                        bool pair=table.K==Kind.Table&&(i-table.R)%2==0;
                        foreach(float offset in pair?new[]{-.5f,.5f}:new[]{0f}){
                            P at=table.Pos+f*(radius+a.S.D/2+.065f)+Library.Right(i)*offset;
                            float d=P.Distance(q,at);
                            Item dock=a with {R=(i+2)%4,X=at.X,Z=at.Y};
                            if(d<nearest&&Home.Valid(dock)){a=dock;nearest=d;}
                        }
                    }
                }
            }
            if(Library.Slab(a.K)&&!free){
                float best=.225f;
                foreach(Item b in Home.Items.Where(v=>Library.Slab(v.K)&&v.Id!=a.Id)){
                    foreach(P d in new[]{P.UnitX,-P.UnitX,P.UnitY,-P.UnitY}){
                        var t=b.Pos+d;
                        float dist=P.Distance(t,q);
                        if(dist>=best)continue;
                        var m=a with {X=t.X,Z=t.Y};
                        if(Home.Valid(m)){a=m;best=dist;}
                    }
                }
            }
        }
        Held=a;
        var temp=Home.Copy();temp.Put(a);
        Okay=temp.Valid(a)&&temp.Items.Where(it=>it.Parent==a.Id).All(temp.Valid);
        string problem=Access.Conflict(temp);
        if(problem!=""){Okay=false;Message=problem;return;}
        Message=Okay?$"{a.S.Name}   {a.W:0.##} × {a.D:0.##}":Library.Prop(a.K)&&a.Parent==0?"Place on a clear surface":"Space occupied";
    }
    public bool Place(bool repeat=false){
        if(!Okay||Held==null)return false;
        var a=Held;
        Plan p=Home.Copy();p.Put(a);
        if(!p.Sound()){Okay=false;Message="Check space around the item";return false;}
        bool again=repeat&&Fresh;
        Commit(p,a.S.Name+" placed");
        if(again){Choose(a.K);Held=Held! with {R=a.R,Tint=a.Tint};}
        return true;
    }
    public void Trace(P q){
        var p=From??q;
        bool vertical=Abs(q.Y-p.Y)>Abs(q.X-p.X);
        if((q-p).Length()<.35f)vertical=Abs(p.X-Round(p.X))<Abs(p.Y-Round(p.Y));
        float a=vertical?p.Y:p.X,b=vertical?q.Y:q.X;
        int n=(int)Round(vertical?p.X:p.Y);
        int start=(int)Floor(Min(a,b)+.0001f),end=(int)Floor(Max(a,b)-.0001f);
        end=Math.Max(start,end);
        if(n<0||n>(vertical?Home.Width:Home.Depth)||start<0||end>=(vertical?Home.Depth:Home.Width)){
            Line=null;Okay=false;Message="Outside the floor";return;
        }
        var e=new Edge(vertical?n:start,vertical?start:n,vertical,Tool==Tool.Door?WallType.Door:Tool==Tool.Window?WallType.Window:WallType.Solid);
        Line=Enumerable.Range(start,end-start+1).Select(i=>e with{X=vertical?n:i,Z=vertical?i:n}).ToArray();
        var tmp=Home.Copy();tmp.Line(e,Line.Length,Tool==Tool.Erase);Okay=tmp.Sound();
        Message=Okay?$"{Tool}  ·  {Line.Length} edge(s)":"Move furniture or wall fittings first";
        if(!Okay&&Access.Conflict(tmp) is {Length:>0} conflict)Message=conflict;
    }
    public void ApplyLine(){
        var use=Tool;
        if(Okay&&Line is {Length:>0}){
            Plan tmp=Home.Copy();tmp.Line(Line[0],Line.Length,Tool==Tool.Erase);
            if(tmp.Sound())Commit(tmp,"Wall updated");
        }
        Line=null;From=null;Tool=use;
    }
    public string Save(string folder){
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"layout.json");
        if(!Home.Sound())throw new InvalidDataException("This layout has conflicts.");
        string tmp=Path.Combine(folder,Guid.NewGuid()+".tmp");
        File.WriteAllText(tmp,Home.Encode());
        if(File.Exists(file)){
            string backup=Path.Combine(folder,"history");Directory.CreateDirectory(backup);
            File.Replace(tmp,file,Path.Combine(backup,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+".json"));
        }else File.Move(tmp,file);
        return file;
    }
}
static class Points { public static P XZ(this V v)=>new(v.X,v.Z); }
