using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// The orbit camera never rewrites furniture facing or the player's save.
internal sealed partial class HousePlan:Window
{
    readonly Viewport3D stage=new();
    readonly OrthographicCamera lens=new(){UpDirection=new(0,1,0),FarPlaneDistance=150};
    readonly ModelVisual3D room=new(),resident=new(),lines=new();
    readonly Dictionary<(int,int),Model3D> scenes=[];
    Model3DGroup? quarryBank,quarryRoof;
    readonly TextBlock caption=new(),readout=new();
    readonly Button wall=new(),grid=new(),person=new();
    readonly List<Button> levels=[];
    readonly Grid frame=new();
    int level,wallMode,look=6;
    bool showGrid,detail=true;
    double yaw,pitch,span;
    Point3D focus;
    Point last;
    static SolidColorBrush Paint(string colour)=>new((Color)ColorConverter.ConvertFromString(colour));
    internal HousePlan(int initial=0){
        foreach(var site in KyotoKitchen.SmithSites())layout.Add(site.Key,site);
        foreach(var site in KyotoKitchen.PitSites())layout.Add(site.Key,site);
        foreach(var site in KyotoKitchen.JoinerySites())layout.Add(site.Key,site);
        Background=Paint("#171D1F");Foreground=Paint("#EEE6D6");FontFamily=new FontFamily("Segoe UI");
        Title="Neoni House   /   BlockPlacer";Width=1470;Height=948;MinWidth=940;MinHeight=640;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        var page=new DockPanel();Content=page;
        StackPanel Bar(Dock dock){
            var strip=new StackPanel{Orientation=Orientation.Horizontal,Background=Paint("#222A2B"),Height=dock==Dock.Top?64:48};
            DockPanel.SetDock(strip,dock);page.Children.Add(strip);return strip;
        }
        void Label(StackPanel bar,TextBlock t,string title,int size){
            t.Text=title;t.Margin=new(20,0,16,0);t.VerticalAlignment=VerticalAlignment.Center;
            t.FontSize=size;t.Foreground=Paint(size>15?"#F1C786":"#D0D6CD");bar.Children.Add(t);
        }
        void ActionButton(StackPanel bar,Button btn,string text,Action action){
            btn.Content=text;btn.Margin=new(3,9,3,9);btn.Padding=new(7,1,7,1);
            btn.BorderThickness=new(0);btn.Background=Paint("#354243");btn.Foreground=Paint("#FAEEDB");
            btn.FontSize=13;btn.Cursor=Cursors.Hand;btn.Focusable=false;
            btn.Click+=(_,_)=>action();bar.Children.Add(btn);
        }
        var top=Bar(Dock.Top);Label(top,new(),"NEONI",18);
        foreach(string name in new[]{"Ground","Basement","Upper room","Residents","Smithy","Quarry","Joinery","House"}){
            int i=levels.Count;var btn=new Button();levels.Add(btn);
            ActionButton(top,btn,name,()=>ShowLevel(i));
        }
        ActionButton(top,wall,"Cutaway",CycleWalls);
        ActionButton(top,new(),"Plot",OpenPlot);
        ActionButton(top,grid,"Grid",ToggleGrid);
        ActionButton(top,person,"Kira",()=>Choose(1));
        ActionButton(top,new(),"Reset",Reset);
        ActionButton(top,edit,"Arrange",Edit);
        ActionButton(top,new(),"Town",()=>{var town=ForestWalk.OpenTown();town.Owner=this;town.Show();});
        var bottom=Bar(Dock.Bottom);
        Label(bottom,caption,"",14);
        Label(bottom,hints,orbitHelp,13);
        Label(bottom,readout,"",13);
        frame.Background=Background;page.Children.Add(frame);frame.Children.Add(stage);
        stage.Camera=lens;
        var light=new Model3DGroup();
        light.Children.Add(new AmbientLight(Color.FromRgb(145,136,130)));
        light.Children.Add(new DirectionalLight(Color.FromRgb(104,99,93),new(-.4,-1,-.52)));
        light.Children.Add(new DirectionalLight(Color.FromRgb(49,48,45),new(.61,-.43,.92)));
        stage.Children.Add(new ModelVisual3D{Content=light});
        stage.Children.Add(room);stage.Children.Add(lines);stage.Children.Add(resident);
        frame.SizeChanged+=(_,_)=>Camera();
        frame.MouseDown+=(_,e)=>{start=last=e.GetPosition(frame);frame.CaptureMouse();};
        frame.MouseUp+=(_,e)=>{
            frame.ReleaseMouseCapture();
            if(editing && e.ChangedButton==MouseButton.Left && (start-e.GetPosition(frame)).Length<4)Pick(e.GetPosition(stage));
        };
        frame.MouseMove+=(_,e)=>{
            if(!frame.IsMouseCaptured)return;
            Point p=e.GetPosition(frame);var delta=p-last;last=p;
            if(e.LeftButton==MouseButtonState.Pressed)Orbit(-delta.X*.009,delta.Y*.008);
            else{
                var right=new Vector3D(Math.Cos(yaw),0,-Math.Sin(yaw));
                var up=Vector3D.CrossProduct(right,lens.LookDirection);up.Normalize();
                focus+=(up*delta.Y-right*delta.X)*(lens.Width/Math.Max(1,frame.ActualWidth));Camera();
            }
        };
        frame.MouseWheel+=(_,e)=>Zoom(Math.Pow(.83,e.Delta/120d));
        KeyDown+=(_,e)=>{
            switch(e.Key){
                case Key.Left:Orbit(-Math.PI/2,0);break;case Key.Right:Orbit(Math.PI/2,0);break;
                case Key.Up:Orbit(0,.15);break;case Key.Down:Orbit(0,-.15);break;
                case Key.Home:Reset();break;case Key.G:ToggleGrid();break;case Key.W:CycleWalls();break;
                case Key.K:detail=!detail;look=6;Person();break;
                case Key.PageUp:Choose(-1);break;case Key.PageDown:Choose(1);break;
                case >=Key.D1 and <=Key.D8:ShowLevel(e.Key-Key.D1);break;
                case Key.M:Edit();break;
                case Key.P:OpenPlot();break;
                case Key.R:if(editing && selected!=0)MoveFurniture(selected,placed[selected].X,placed[selected].Z,1);break;
                case Key.Z:if(editing)Undo();break;
                case Key.Escape:if(editing)Edit();else Close();break;
            }
        };
        ShowLevel(initial);
    }
    internal void Choose(int by){
        look=(look+by+16)%16;Person();Camera();
    }
    void Person(){
        var name=Valley.TownNames[look];person.Content=name+"   ›";
        var t=new Tenant(name,0,look);var mesh=HouseResident.Mesh(t,detail);
        var (x,z)=level switch{0=>(5.49,2.19),1=>(23.56,2.33),2=>(34.26,4.68),4=>(3.42,3.16),
            5=>(9.44,8.5),6=>(4.54,3.18),7 when wallMode==2=>(15,7.45),7 when wallMode==3=>(5.5,11.48),7=>(15,14.1),_=>(0d,0d)};
        resident.Content=mesh;resident.Transform=new TranslateTransform3D(x,-mesh.Bounds.Y,z);
        int count=look==6 && detail?HouseResident.Workwear(t).Count:NeighbourModel.Parts(t).Count;
        caption.Text=level==3?$"{name}   /   {count} parts   ·   K   Kira outfit":new[]{"Neoni House","Basement forge","Upper room","","Lee’s smithy","Glowpool quarry","Mulberry joinery","Neoni House   /   Three floors"}[level];
    }
    internal void ShowLevel(int i){
        if(editing)Edit();
        if(i>=4 || level>=4){
            look=i switch{4=>Array.IndexOf(Valley.TownNames,"Lee"),6=>Array.IndexOf(Valley.TownNames,"Lex"),_=>6};
            wallMode=0;
        }
        Title=i switch{4=>"Neoni Town   /   Lee’s smithy",5=>"Neoni Town   /   Glowpool quarry",
            6=>"Neoni Town   /   Mulberry joinery",_=>"Neoni House   /   BlockPlacer"};
        level=i;wall.IsEnabled=i!=3;grid.IsEnabled=edit.IsEnabled=i is not (3 or 7);
        grid.Visibility=edit.Visibility=i==7?Visibility.Collapsed:Visibility.Visible;
        for(int j=0;j<levels.Count;j++)levels[j].Background=Paint(i==j?"#845537":"#354243");
        Scene();Person();Reset();
    }
    internal void CycleWalls(){
        if(level==3)return;
        wallMode=(wallMode+1)%(level==7?4:3);
        Scene();
        if(level==7)Person();
        if(level>=4)Reset();
    }
    internal void ToggleGrid(){if(level is 3 or 7)return;showGrid=!showGrid;Overlay();}
    void Overlay(){
        grid.Content=showGrid?"Grid on":"Grid off";
        if(level is 3 or 7 || !showGrid){lines.Content=null;return;}
        var tiles=KyotoKitchen.Blank();
        foreach(var s in layout.Values.Where(s=>s.Interior && s.Level==level)){
            int x=s.X*1000,z=s.Z*1000;
            tiles.Parts.Add(new("grid",x,12,z,1000,2,10,0xdfb573,0));
            tiles.Parts.Add(new("grid",x,12,z+10,10,2,990,0xdfb573,0));
        }
        lines.Content=Mesh(tiles);
    }
    void Scene(){
        wall.Content=(level switch{4 or 6=>new[]{"Cutaway","Exterior","Full walls"},7=>new[]{"Section","Full walls","Stairs","Exterior"},5=>new[]{"Yard","Roof off","Plan"},_=>new[]{"Cutaway","Full walls","Walls off"}})[wallMode];
        if(level==3)room.Content=null;
        else{
            if(!scenes.TryGetValue((level,wallMode),out var model)){
                var home=level==7?KyotoKitchen.StackHouse(PlacedHome):PlacedHome(level);
                home.ShowFlight(level);
                if(level==7 && wallMode==3){
                    home.Machiya();
                    home.Parts.RemoveAll(p=>p.Y< -75);
                    home.HouseFoundation();
                }
                if(level==7 && wallMode is 0 or 2)home.Parts.RemoveAll(p=>p.Group=="wall-hall-end" ||
                    p.Group=="wall-hall-side" || p.Group=="post:hall" || p.Group=="hall-lantern" ||
                    (wallMode==2?!KyotoKitchen.StairSection(p):
                        p.Group.StartsWith("wall2") && p.Z>=7900 || p.Group.StartsWith("post:") && p.Z>=7900 ||
                        p.Group=="wall-shoji"));
                if(level!=7 && wallMode==2)home.Parts.RemoveAll(p=>p.Group.StartsWith("wall") || p.Group.StartsWith("post:") ||
                    p.Group is "masonry" or "kitchen-upper" or "kitchen-tiles" or "range-hood" or "condiments"
                    or "tongs" or "workshop-clamps" or "bedside-art" or "laundry" or "bath");
                model=level switch{
                    7=>Mesh(home),4=>Mesh(home.SmithCut(wallMode)),5=>QuarryScene(home),6=>Mesh(home.JoineryCut(wallMode)),
                    _=>Mesh(wallMode==0?home.Cutaway():home)};
                if(level==4 && wallMode!=1){
                    model=new Model3DGroup{Children={model,ForgeLight()}};
                    model.Freeze();
                }
                scenes[(level,wallMode)]=model;
            }
            room.Content=model;
        }
        Overlay();
    }
    // Only rebuild the movable stock and tools after a placement. The bank
    // and shed account for most of the geometry and never change on undo.
    Model3DGroup QuarryScene(KyotoKitchen yard){
        var movable=placed.Keys.Where(k=>layout[k].Level==5).Select(k=>Group(layout[k])).ToHashSet();
        Model3DGroup Layer(Func<KyotoKitchen.Part,bool> keep){
            var layer=KyotoKitchen.Blank();
            layer.Parts.AddRange(yard.Parts.Where(keep));
            return Mesh(layer);
        }
        quarryBank??=Layer(p=>p.Group!="canopy" && !movable.Contains(p.Group));
        var model=new Model3DGroup{Children={quarryBank,Layer(p=>movable.Contains(p.Group))}};
        if(wallMode==0)model.Children.Add(quarryRoof??=Layer(p=>p.Group=="canopy"));
        model.Freeze();return model;
    }
    internal static PointLight ForgeLight()=>new(Color.FromRgb(248,105,29),new(2.12,1.24,1.89)){
        Range=2.4,ConstantAttenuation=.62,QuadraticAttenuation=1.85};
    internal static Model3DGroup Mesh(KyotoKitchen house){
        var model=new Model3DGroup();
        foreach(var (pos,d) in house.Blocks())
            model.Children.Add(new Model3DGroup{Children={LandView.DesignModel(d)},
                Transform=new TranslateTransform3D(pos.X,pos.Y-KyotoKitchen.Floor,pos.Z)});
        model.Freeze();return model;
    }
    internal void Reset(){
        if(level==7){
            if(wallMode==3){focus=new(9,3.32,7.25);yaw=-.38;pitch=.36;span=25;Camera();return;}
            bool stairs=wallMode==2;
            focus=stairs?new(15,.45,10.8):new(9,1.1,7.2);
            yaw=stairs?3.62:-.34;pitch=stairs?.36:.32;
            span=stairs?15.5:24.2;Camera();return;
        }
        if(level==5){
            focus=new(8.5,wallMode==2?0:1.81,wallMode==2?7.5:6.7);
            yaw=wallMode==2?0:.20;pitch=wallMode==2?1.569:.63;
            span=wallMode==1?22.5:24.8;Camera();return;
        }
        if(level is 4 or 6){
            bool street=wallMode==1;
            focus=new(4.5,street?1.78:1.04,4);yaw=street?-.26:.29;pitch=street?.31:.83;
            span=street?12.4:13.6;Camera();return;
        }
        focus=level switch{0=>new(9,.85,6.65),1=>new(24.5,.91,6.7),2=>new(35,.86,6.7),_=>new(0,.91,0)};
        yaw=level==3?.4:.13;pitch=level==3?.12:.88;
        span=level switch{0=>25,1=>21,2=>21,_=>2.67};Camera();
    }
    internal void Orbit(double angle,double lift){
        yaw+=angle;pitch=Math.Clamp(pitch+lift,level==3?-.28:.025,1.569);Camera();
    }
    internal void Zoom(double factor){span=Math.Clamp(span*factor,.32,55);Camera();}
    void Camera(){
        var dir=new Vector3D(Math.Sin(yaw)*Math.Cos(pitch),Math.Sin(pitch),Math.Cos(yaw)*Math.Cos(pitch));
        lens.Position=focus+dir*52;lens.LookDirection=-dir;
        lens.Width=span*Math.Max(1,frame.ActualWidth/Math.Max(frame.ActualHeight,1)*.65);
        readout.Text=$"{(yaw*180/Math.PI%360+360)%360:0}°   /   {pitch*180/Math.PI:0}°    ·    {lens.Width:0.0} m";
    }
}
