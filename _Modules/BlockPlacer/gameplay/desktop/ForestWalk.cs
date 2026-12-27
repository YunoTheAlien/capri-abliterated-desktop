using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using N=System.Numerics;

namespace BlockPlacer.Workshop;

// A raised, player-relative camera. A rotate only swaps the affected wall
// layers. The body and wall collision shapes remain in world coordinates.
internal sealed partial class ForestWalk:Window
{
    readonly ForestDistrict world;
    readonly OrthographicCamera camera=new(){UpDirection=new(0,1,0),NearPlaneDistance=.1,FarPlaneDistance=300};
    readonly ModelVisual3D hero=new();
    readonly ModelVisual3D ground=new();
    readonly Viewport3D view=new();
    readonly TextBlock location=new(),angle=new(),mode=new();
    readonly ComboBox places=new(){Width=184,Margin=new(12,13,0,13),Focusable=false};
    readonly HashSet<Key> held=[];
    readonly List<(int index,ForestDistrict.Face face,int floor,ModelVisual3D visual,Model3D model)> layers=[];
    readonly ModelVisual3D marker=new();
    readonly ModelVisual3D[] crops=new ModelVisual3D[12];
    readonly byte[] growth;
    readonly byte[] visibleBeds=new byte[12];
    int selected=-1;
    readonly Model3D[] gait=Stride();
    readonly Stopwatch clock=new();
    double yaw=.28,span=22,heading=180,distance;
    int walls,stop;
    bool map;
    Point drag;
    readonly bool linked;
    internal ForestWalk(ForestDistrict world,string? file=null,string? link=null){
        this.world=world;
        var roads=new TownPaths(world);
        checkpoint=file;
        linked=link!=null;
        if(link!=null)Life=TownLife.Unpack(link,roads);
        else try{Life=file!=null && System.IO.File.Exists(file)?TownLife.Read(file,roads):new TownLife(roads);}
        catch(Exception e) when(e is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException
            or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or NullReferenceException){
            checkpoint=null;Life=new TownLife(roads);message="Town save unreadable. This session leaves it untouched.";timeout=14;
        }
        growth=Life.Beds;
        Title="Neoni Town   /   Timber Road"+(linked?"   /   F5 saves to Neoni Town":"");
        Width=Math.Min(1480,SystemParameters.WorkArea.Width);
        Height=Math.Min(960,SystemParameters.WorkArea.Height);
        MinWidth=820;MinHeight=530;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Segoe UI");Background=Brush("#162123");
        var page=new DockPanel{Background=Background};Content=page;
        var top=new DockPanel{Height=57,LastChildFill=false};
        DockPanel.SetDock(top,Dock.Top);page.Children.Add(top);
        static SolidColorBrush Brush(string color)=>new((Color)ColorConverter.ConvertFromString(color));
        void Label(Panel bar,TextBlock b,string title,int size,string color,bool wrap=false){
            if(wrap)b.TextWrapping=TextWrapping.Wrap;
            b.Text=title;b.FontSize=size;b.Foreground=Brush(color);b.VerticalAlignment=VerticalAlignment.Center;
            b.Margin=new(17,0,10,0);bar.Children.Add(b);
        }
        void Button(string label,Action action){
            var b=new Button{Content=label,Foreground=Brush("#eee7d5"),Background=Brush("#344643"),
                BorderThickness=new(0),Padding=new(12,3,12,3),Margin=new(3,10,3,10),Focusable=false};
            b.Click+=(_,_)=>action();top.Children.Add(b);
        }
        Label(top,new(),"NEONI",18,"#edba72");
        Label(top,location,"",16,"#f0e3cc");Label(top,angle,"",14,"#b9c5bc");
        Button("↶   Q",()=>Rotate(-Math.PI/2));Button("↷   E",()=>Rotate(Math.PI/2));
        Button("Walls   C",Cycle);Label(top,mode,"",14,"#ebbf80");
        Button("Map   M",Overview);
        foreach(var s in ForestDistrict.Stops)places.Items.Add(s.Label);
        places.DropDownClosed+=(_,_)=>{if(places.SelectedIndex>=0)FocusStop(places.SelectedIndex);};
        top.Children.Add(places);
        top.SizeChanged+=(_,_)=>angle.Visibility=top.ActualWidth>=955?Visibility.Visible:Visibility.Collapsed;
        var bottom=new Grid{MinHeight=32};
        DockPanel.SetDock(bottom,Dock.Bottom);page.Children.Add(bottom);
        Label(bottom,new(),"WASD  walk    F  use    B  work & trade    Y  talk    K  calendar    T  speed    P  pause    I  bag    F5  save    Space  strike    Drag  rotate    Wheel  zoom    PgUp  PgDn  places",13,"#dfdfce",wrap:true);
        var strip=new DockPanel{MinHeight=38,Background=Brush("#253732")};
        notes.TextWrapping=TextWrapping.Wrap;
        DockPanel.SetDock(strip,Dock.Bottom);page.Children.Add(strip);
        Label(strip,dayLabel,"",14,"#f7cb89");Label(strip,notes,"",14,"#e8e6d2");
        ledger.Content=desk;ledger.Background=Brush("#233432");
        DockPanel.SetDock(ledger,Dock.Right);page.Children.Add(ledger);
        page.Children.Add(view);view.Camera=camera;
        var lights=new Model3DGroup();
        lights.Children.Add(sky);
        lights.Children.Add(new DirectionalLight(Color.FromRgb(111,101,89),new(-.43,-1,-.61)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(34,33,32),new(.68,-.42,.9)));
        view.Children.Add(new ModelVisual3D{Content=lights});
        view.Children.Add(ground);
        for(int i=0;i<world.Lots.Count;i++)foreach(var (face,floor,mesh) in world.Lots[i].Layers){
            var visual=new ModelVisual3D();
            layers.Add((i,face,floor,visual,mesh));view.Children.Add(visual);
        }
        for(int i=0;i<crops.Length;i++){
            view.Children.Add(crops[i]=new());
            Grow(i,growth[i]);
        }
        view.Children.Add(marker);
        view.Children.Add(excursion);
        view.Children.Add(hero);
        view.Children.Add(crowd);
        view.Children.Add(mintBeds);
        view.Children.Add(sparks);
        view.Children.Add(works);view.Children.Add(birds);view.Children.Add(tool);
        view.Children.Add(furniture);view.Children.Add(sample);
        KeyDown+=(_,e)=>{
            if(e.IsRepeat)return;
            if(LifeKey(e.Key)){e.Handled=true;return;}
            switch(e.Key){
                case Key.Q:case Key.Left:Rotate(-Math.PI/2);break;
                case Key.E:case Key.Right:Rotate(Math.PI/2);break;
                case Key.C:Cycle();break;
                case Key.M:Overview();break;
                case Key.F:Use();break;
                case Key.Space:Strike();break;
                case Key.Home:FocusStop(0);break;
                case Key.PageDown:FocusStop((stop+1)%ForestDistrict.Stops.Length);break;
                case Key.PageUp:FocusStop((stop+ForestDistrict.Stops.Length-1)%ForestDistrict.Stops.Length);break;
                case >=Key.D1 and <=Key.D9 when e.Key-Key.D1<ForestDistrict.Stops.Length:FocusStop(e.Key-Key.D1);break;
                case Key.Escape:Close();break;
                default:held.Add(e.Key);break;
            }
        };
        KeyUp+=(_,e)=>{held.Remove(e.Key);if(held.Count==0)UpdateView(false);};
        Deactivated+=(_,_)=>{held.Clear();UpdateView(false);};
        view.MouseLeftButtonDown+=(_,e)=>{
            if(decorating){PreviewPiece(e.GetPosition(view),1);return;}
            drag=e.GetPosition(view);view.CaptureMouse();
        };
        view.MouseLeftButtonUp+=(_,_)=>view.ReleaseMouseCapture();
        view.MouseMove+=(_,e)=>{
            if(decorating){PreviewPiece(e.GetPosition(view));return;}
            SelectBed(e.GetPosition(view));
            if(!view.IsMouseCaptured)return;
            var next=e.GetPosition(view);Rotate((drag.X-next.X)*.009);drag=next;
        };
        view.MouseRightButtonDown+=(_,e)=>{
            if(decorating){PreviewPiece(e.GetPosition(view),2);return;}
            if(ledger.Visibility==Visibility.Visible)return;
            SelectBed(e.GetPosition(view));Tend();
        };
        view.MouseLeave+=(_,_)=>{sample.Content=null;cursorPiece=null;SelectBed(new(-1,-1));};
        view.MouseWheel+=(_,e)=>Zoom(Math.Pow(.82,e.Delta/120d));
        view.SizeChanged+=(_,_)=>UpdateView(false);
        Loaded+=(_,_)=>{clock.Start();CompositionTarget.Rendering+=Tick;};
        Closed+=(_,_)=>CompositionTarget.Rendering-=Tick;
        FocusStop(0);
    }
    void Grow(int index,byte phase){
        visibleBeds[index]=growth[index]=phase;
        crops[index].Content=phase==0?null:ForestDistrict.Paint(KyotoKitchen.Crop(index,phase,Life.Field.Types[index]).Parts);
    }
    void Tend(){
        if(selected>=0){Say(Life.Tend(selected));Grow(selected,growth[selected]);}
    }
    internal int SelectBed(Point cursor){
        int next=-1;
        var feet=world.Player.Feet;
        if(Route==null && !map && cursor.X>=0 && view.ActualWidth>0){
            double scale=camera.Width/view.ActualWidth;
            double u=(cursor.X-view.ActualWidth*.5)*scale;
            double v=(cursor.Y-view.ActualHeight*.5)*Math.Sqrt(2)*scale-.9-(feet.Y-KyotoKitchen.Floor)+.064;
            int a=(int)Math.Floor(feet.X+u*Math.Cos(yaw)+v*Math.Sin(yaw))+59;
            int b=(int)Math.Floor(feet.Z-u*Math.Sin(yaw)+v*Math.Cos(yaw))-11;
            if(a is >=0 and <6 && b is >=0 and <2 && Math.Pow(feet.X+58.5-a,2)+Math.Pow(feet.Z-11.5-b,2)<=16)
                next=6*b+a;
        }
        if(selected!=next){
            selected=next;
            marker.Content=next<0?null:ForestDistrict.Paint(KyotoKitchen.Crop(next,-1).Parts);
            if(next>=0)location.Text=$"Bed {next+1}   /   F tend";
            else {int at=world.AtLot();location.Text=at>=0?world.Lots[at].Name:"Timber Road";}
        }
        return next;
    }
    internal void FocusStop(int id){
        ledger.Visibility=Visibility.Collapsed;
        decorating=false;sample.Content=null;cursorPiece=null;
        tool.Content=null;swing=0;
        if(timeout<=5)timeout=0;
        Life.Seated=false;talking=null;
        if(id is >=24 and <=27){yaw=.28;Enter(id-24);return;}
        if(Route!=null)Leave();
        map=false;stop=id;world.Jump(id);walls=0;
        yaw=.28+(id is 10 or 19 || id>=11 && id<11+ForestDistrict.Homes.Length && ForestDistrict.Homes[id-11].North ||
            id>=35 && id<35+ForestDistrict.Lanes.Length && ForestDistrict.Lanes[id-35].North?Math.PI:0);
        span=id==0?34:id==22?43:id is 1 or 2 or 23 or 45 or 46?13:id>=11?27:22;
        places.SelectedIndex=id;
        heading=180;distance=0;UpdateView(false);
    }
    internal void Rotate(double by){yaw+=by;UpdateView(false);}
    internal void Zoom(double factor){map=false;span=Math.Clamp(span*factor,5,81);UpdateView(false);}
    internal void Overview(){
        map=!map;UpdateView(false);
    }
    internal void Cycle(){walls=(walls+1)%3;UpdateView(false);}
    internal bool Showing(int index,ForestDistrict.Face face)=>layers.Any(l=>l.index==index && l.face==face && l.visual.Content!=null);
    partial void PracticeStep(float dt,bool manual);
    void Tick(object? sender,EventArgs e){
        float dt=Math.Min(.1f,(float)clock.Elapsed.TotalSeconds);clock.Restart();
        TownTick(dt);
        if(Life.Seated && (Life.Time>=490 || Life.Booked<0)){Life.Seated=false;UpdateView(false);}
        AnimateTool(dt);
        if(talking!=null || ledger.Visibility==Visibility.Visible)return;
        int Down(Key k)=>held.Contains(k)?1:0;
        var input=new N.Vector2(Down(Key.D)-Down(Key.A),Down(Key.W)-Down(Key.S));
        if(Route!=null && !paused)Advance(dt);
        PracticeStep(dt,input.LengthSquared()>0);
        if(input.LengthSquared()>0)Move(dt,input);
        else if(Route is {Beach:false} && !map)UpdateView(false);
    }
    internal void Move(float dt,N.Vector2 input){
        map=false;
        Life.Seated=false;
        var before=world.Player.Feet;
        if(Route is {} r){
            var v=N.Vector2.Transform(N.Vector2.Normalize(input),N.Matrix3x2.CreateRotation((float)yaw));
            var step=new N.Vector3(v.X,0,-v.Y)*(dt*3.5f);
            world.Player.Feet=r.Walk(before,step);
            heading=Math.Atan2(step.X,step.Z)*180/Math.PI;
        }else{
            world.Step(dt,(float)-yaw,input);
            if(BedBlocked(before,world.Player.Feet) || YardBlocked(before,world.Player.Feet) ||
                Life.Furniture.Any(p=>p.Contains(world.Player.Feet) && !p.Contains(before)))world.Player.Feet=before;
        }
        var d=world.Player.Feet-before;
        double travel=Math.Sqrt(d.X*d.X+d.Z*d.Z);
        if(travel>.00001){heading=Math.Atan2(d.X,d.Z)*180/Math.PI;distance+=travel;}
        UpdateView(travel>.00001);
    }
    void UpdateView(bool moving){
        var p=world.Player.Feet;
        double height=p.Y-KyotoKitchen.Floor;
        var direction=new Vector3D(Math.Sin(yaw),1,Math.Cos(yaw));
        var aim=new Point3D(p.X,.9+height,p.Z);
        double aspect=view.ActualWidth/Math.Max(1,view.ActualHeight);
        camera.Width=span*Math.Max(1,aspect*.61);
        if(map && Route is {} region){
            aim=new(region.Width*region.Unit/2,0,region.Depth*region.Unit/2);
            double c=Math.Abs(direction.Z),s=Math.Abs(direction.X);
            double w=region.Width*region.Unit+3,d=region.Depth*region.Unit+5;
            camera.Width=Math.Max(w*c+d*s,(d*c+w*s)*.78*aspect);
        }else if(map){
            // Project the actual outline at this yaw. Include crown height
            // on the far side and a little space for overhanging branches.
            double c=direction.Z,s=direction.X;
            double left=double.MaxValue,right=double.MinValue,top=left,bottom=right;
            foreach(var (x,z) in world.Outline){
                double u=x*c-z*s,v=x*s+z*c;
                left=Math.Min(left,u);right=Math.Max(right,u);
                top=Math.Min(top,v);bottom=Math.Max(bottom,v);
            }
            double mid=(left+right)*.5,depth=(top+bottom)*.5;
            aim=new(mid*c+depth*s+.5,3.6,depth*c-mid*s+.5);
            camera.Width=Math.Max(right-left+12,(bottom-top+18)*aspect/Math.Sqrt(2));
        }
        camera.Position=aim+direction*105;camera.LookDirection=-direction;
        int inside=Route==null?world.AtLot():-1;
        double localHeight=height-(inside>=0?world.Lots[inside].Kit.Lift/1000d:0);
        int level=map?0:localHeight<-.25?-1:localHeight>1.6?1:0;
        DrawRoom(level,Route!=null);
        bool below=level<0 && inside>=0 && world.Lots[inside].Home && walls!=2;
        bool hideTown=below || Route!=null;
        var terrain=hideTown?null:world.Landscape;
        if(ground.Content!=terrain)ground.Content=terrain;
        foreach(var crop in crops){
            if(hideTown && crop.Content!=null)crop.Content=null;
        }
        if(!hideTown)for(int i=0;i<crops.Length;i++)if(growth[i]>0 && crops[i].Content==null)Grow(i,growth[i]);
        // Only submit layers whose projected bounds touch the viewport.
        // Keep the map uncropped. Hidden layers still participate in Walk.
        bool InView(Rect3D b){
            if(map)return true;
            double dx=b.X+b.SizeX*.5-aim.X,dz=b.Z+b.SizeZ*.5-aim.Z;
            double s=Math.Abs(direction.X),c=Math.Abs(direction.Z);
            if(Math.Abs(dx*direction.Z-dz*direction.X)*2>camera.Width+c*b.SizeX+s*b.SizeZ)return false;
            double h=camera.Width*Math.Max(1,view.ActualHeight)/Math.Max(1,view.ActualWidth);
            return Math.Abs(dx*direction.X+dz*direction.Z-b.Y-b.SizeY*.5+aim.Y)*2<=
                h*Math.Sqrt(2)+s*b.SizeX+c*b.SizeZ+b.SizeY;
        }
        foreach(var (index,face,floor,visual,model) in layers){
            if(Route!=null){if(visual.Content!=null)visual.Content=null;continue;}
            var lot=world.Lots[index];
            bool cut=walls==1 || walls==0 && !map && (inside==index || lot.Inside(p.X+Math.Sin(yaw)*3,p.Z+Math.Cos(yaw)*3));
            bool lower=lot.Home && (floor<level && face!=ForestDistrict.Face.Roof &&
                (face!=ForestDistrict.Face.LowerRoof || level>0));
            bool storey=(!below || lot.Home) && (!lot.Home || !cut || floor==level || lower);
            var next=storey && (inside==index || InView(model.Bounds)) && ForestDistrict.Lot.Visible(face,cut && !lower,yaw,p,model.Bounds)?model:null;
            if(visual.Content!=next)visual.Content=next;
        }
        int frame=moving?1+(int)(distance*10)%16:0;
        var pose=Life.Seated?Pose(Life.People[9],-5):gait[frame];hero.Content=pose;
        var anchor=Life.Seated?TownLife.GuestSeat:p;
        var transform=new Transform3DGroup();
        transform.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),Life.Seated?180:heading)));
        transform.Children.Add(new TranslateTransform3D(anchor.X,anchor.Y-KyotoKitchen.Floor-pose.Bounds.Y,anchor.Z));
        hero.Transform=transform;
        location.Text=inside<0?"Timber Road":world.Lots[inside].Name;
        if(selected>=0)SelectBed(Mouse.GetPosition(view));
        if(selected>=0)location.Text=$"Bed {selected+1}   /   F tend";
        else if(p.X is >=-62 and <=-51 && p.Z is >=8 and <=16)location.Text="Hover bed   /   F tend";
        mode.Text=walls switch{0=>"Automatic",1=>"Cutaway",_=>"Exterior"};
        angle.Text=$"45° raised    /    {(yaw*180/Math.PI%360+360)%360:0}°";
        if(Route is {} r)RegionView(r);
        else if(ActionHint() is {Length:>0} hint)location.Text=hint;
        LifeView();
    }
    static Model3D[] Stride(){
        var t=new Tenant("Kira",0,6);
        var parts=HouseResident.Workwear(t);
        var poses=new Model3D[17];poses[0]=HouseResident.Mesh(t);
        var bind=Explorer.JointTransforms().ToDictionary(k=>k.Key,k=>{N.Matrix4x4.Invert(k.Value,out var m);return m;});
        for(int i=0;i<16;i++){
            float phase=i*MathF.PI/8;
            var turns=new Dictionary<string,N.Quaternion>();
            foreach(int side in new[]{1,-1}){
                string prefix=side==1?"left":"right";
                var swing=side*MathF.Sin(phase);
                turns[prefix+"Hip"]=N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitX,.51f*swing-.10f);
                turns[prefix+"Knee"]=N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitX,.58f*Math.Max(0,side*MathF.Cos(phase)));
                turns[prefix+"Shoulder"]=N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitX,-.36f*swing);
                turns[prefix+"Elbow"]=N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitX,-.12f);
            }
            var rig=Explorer.JointTransforms(turns);
            poses[i+1]=ExplorerModel.Make(parts.Select(b=>b with{Pose=b.Pose*bind[b.Joint]*rig[b.Joint]}));
        }
        return poses;
    }
}
