using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using BlockPlacer.Gameplay;
using V=System.Numerics.Vector3;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly AmbientLight skyLight=new();
    readonly DirectionalLight sunLight=new(){Direction=new(-.42,-1,-.23)};
    readonly LinearGradientBrush skyGradient=new(Colors.Black,Colors.Black,90);
    readonly SolidColorBrush mistTint=new(Color.FromRgb(26,31,77));
    static void Blend(Animatable target,DependencyProperty property,Color colour,bool gradual){
        var prior=(Color)target.GetValue(property);
        target.BeginAnimation(property,null);
        target.SetValue(property,colour);
        if(gradual && prior!=colour)
            target.BeginAnimation(property,new ColorAnimation(prior,colour,TimeSpan.FromMilliseconds(600)){
                AccelerationRatio=.25,DecelerationRatio=.45,FillBehavior=FillBehavior.Stop});
    }
    public Brush Daylight(double f,bool volcanic=false,bool dark=false,bool gradual=false,double depth=0){
        Color Fade(int r,int g,int b,int dayR,int dayG,int dayB)=>Color.FromRgb(
            (byte)(r+(dayR-r)*f),(byte)(g+(dayG-g)*f),(byte)(b+(dayB-b)*f));
        var (ambient,sun,top,bottom,haze)=dark?
            (Color.FromRgb(17,17,28),Colors.Black,Colors.Black,Colors.Black,Color.FromRgb(3,3,9)):
            volcanic?(Color.FromRgb(30,21,30),Colors.Black,Color.FromRgb(8,5,13),Color.FromRgb(42,14,10),Color.FromRgb(42,18,26)):
            f<0?(Color.FromRgb(93,101,145),Color.FromRgb(105,118,131),Color.FromRgb(6,8,23),Color.FromRgb(12,18,39),Color.FromRgb(26,31,77)):
            (Fade(47,62,108,156,155,164),Fade(59,69,108,132,125,110),Fade(7,12,35,98,163,196),
                Fade(65,72,132,249,207,137),Color.FromRgb(26,31,77));
        if(depth>0){
            Color Mix(Color a,Color b)=>Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*depth),
                (byte)Math.Round(a.G+(b.G-a.G)*depth),(byte)Math.Round(a.B+(b.B-a.B)*depth));
            ambient=Mix(ambient,Color.FromRgb(17,17,28));sun=Mix(sun,Colors.Black);
            top=Mix(top,Colors.Black);bottom=Mix(bottom,Colors.Black);haze=Mix(haze,Color.FromRgb(3,3,9));
        }
        Blend(skyLight,System.Windows.Media.Media3D.Light.ColorProperty,ambient,gradual);
        Blend(sunLight,System.Windows.Media.Media3D.Light.ColorProperty,sun,gradual);
        Blend(skyGradient.GradientStops[0],GradientStop.ColorProperty,top,gradual);
        Blend(skyGradient.GradientStops[1],GradientStop.ColorProperty,bottom,gradual);
        Blend(mistTint,SolidColorBrush.ColorProperty,haze,gradual);
        return skyGradient;
    }
    static readonly Dictionary<Tile,Model3D> trophies=[];
    static Model3D TrophyShape(Tile t){
        if(!trophies.TryGetValue(t,out var mesh)){
            var b=new Batch();
            if(HasRemains(t))Remains(b,t);
            else if(t==Tile.Carapace){
                b.C("#973A22",0,7,0,24,6,16);b.C("#CA532D",0,12,0,20,4,14);
                b.C("#F48045",0,16,0,14,2,10);
            }else{
                bool bird=t is Tile.ChickenSkull or Tile.DuckSkull;
                var (width,height,snout,depth)=t switch{
                    Tile.FoxSkull=>(18,12,12,15),Tile.FerretSkull=>(13,9,9,18),
                    Tile.RabbitSkull=>(14,15,6,14),Tile.SquirrelSkull=>(17,12,4,13),
                    Tile.ChickenSkull=>(13,12,7,13),Tile.DuckSkull=>(15,10,12,15),
                    Tile.RunnerSkull=>(17,11,11,16),_=>throw new ArgumentOutOfRangeException(nameof(t))
                };
                bool runner=t==Tile.RunnerSkull,rodent=t is Tile.RabbitSkull or Tile.SquirrelSkull;
                double top=6+height;
                b.C("#E4C99E",0,6,5-depth*.5,width,height,depth);
                b.C("#FFF0D3",0,top,4-depth*.5,width-3,2,depth-4);
                b.C("#F1DAB4",0,top-4,4.7,width-1,4,3);
                int bill=t==Tile.DuckSkull?10:6;
                b.C("#B59774",0,6,5+snout*.5,bird?bill:9,bird?2:4,snout);
                b.C("#F8E6C1",0,8,5+snout*.5,bird?bill-1:7,bird?2:4,snout);
                foreach(int sign in new[]{-1,1}){
                    b.C("#372B2A",sign*width*.29,10,5.8,bird?4:5,height*.36,2);
                    b.C("#43302A",sign*(width*.5),10,2,1,height*.37,5);
                    b.C("#332526",sign*1.32,9,5+snout,1,2,.7);
                    if(!bird)b.C("#FFF8D8",sign*(rodent?1.35:3),rodent?1:3,4+snout,rodent?2.4:1.7,rodent?6:4,2);
                    if(t==Tile.FoxSkull)b.C("#FFEBC8",sign*7,14,3,6,2,6);
                    if(runner){
                        b.C("#437C92",sign*6,top-1,-4,4,5,9);
                        b.C("#65E5EB",sign*6,top+3,-7,3,5,7);
                        b.C("#ABFFFF",sign*6,top+7,-10,2,3,4);
                    }
                }
                if(t==Tile.ChickenSkull)b.C("#EAD0AA",0,5,12,4,4,3);
                if(t==Tile.SquirrelSkull)b.C("#EDDBBB",0,4,5,15,3,5);
            }
            trophies[t]=mesh=b.Build().Terrain;
        }
        return mesh;
    }
    public static Viewport3D Trophy(Tile t,int size){
        var mesh=TrophyShape(t);
        var v=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        v.Camera=new OrthographicCamera(new(1,1,2),new(-1,-.65,-2),new(0,1,0),t==Tile.RunnerSkull || t>=Tile.CompySkull?1.18:.99);
        Light(v);v.Children.Add(new ModelVisual3D{Content=mesh});return v;
    }
}

public sealed partial class WorkshopWindow
{
    int Seat=>NeonSeat?1:0;
    readonly DispatcherTimer animalTimer=new(){Interval=TimeSpan.FromMilliseconds(32)};
    double wildlifeTime;
    long lastAnimalTick;
    double animalDebt;
    internal double AnimalSeconds=>wildlifeTime;
    readonly Canvas wildEffects=new(){IsHitTestVisible=false,ClipToBounds=true};
    Wildlife.Cast? throwing;
    internal bool ThrowInFlight=>throwing!=null;
    Animal? HeldPet=>Land.Animals.Bound(Walker,Seat,Walker.Selected);
    int flight;
    long? beacon;
    long beaconUntil;
    internal long RemainingPingMs=>beacon==null?0:Math.Max(0,beaconUntil-clock.ElapsedMilliseconds);
    static Grid CrystalIcon(Crystal tier,int size){
        var grid=new Grid{Width=size,Height=size,ToolTip=tier.Name};
        var colour=Ink(tier.Colour).Color;
        grid.Background=new RadialGradientBrush(Color.FromArgb((byte)(tier.Power>2?176:55),colour.R,colour.G,colour.B),Colors.Transparent);
        var item=LandView.InventoryModel(tier.Power switch{2=>Tile.SoulCrystal,4=>Tile.BlueCrystal,_=>Tile.RadiantCrystal},size);
        grid.Children.Add(item);
        return grid;
    }
    int lastSky=-1;
    V? lastSkyEye;
    void RefreshSky(){
        var cell=Cell.At(Walker.Feet);
        bool deep=Land.AtGroves(cell.Y);
        bool underground=deep || (Land.CrystalZone && cell.Y<0);
        // Habitat still controls spawning. Brightness belongs to the lit
        // faces in each region and does not switch as the player crosses it.
        int depth=underground?(int)Math.Clamp(Math.Round((Valley.GroveRoof+28-Walker.Feet.Y)*4),0,100):0;
        int sun=underground?-2-depth:(int)Math.Round((Land.Storm?16:20)*Land.Animals.Sunlight);
        if(lastSky!=sun){
            lastSky=sun;
            bool walking=lastSkyEye is {} prev && V.DistanceSquared(prev,Walker.Feet)<64;
            terrain.Background=TerrainView.Daylight(sun/20.0,gradual:walking,depth:depth*.01);
        }
        lastSkyEye=Walker.Feet;
    }
    // Milliseconds of animal model building a world tick: the plain budget, and the larger one while animals
    // with no model are still to be built. A crowd is spread over a few ticks. Other callers build all at once.
    internal static double PuppetBudget {get;set;}=3;
    internal static double CrowdBudget {get;set;}=12;
    void RefreshAnimals(double budget=double.PositiveInfinity,double crowd=0){
        RefreshSky();
        long probe=Probe.Begin();
        Land.Animals.Survey(Land,Walker.Feet);
        Probe.End("animals survey",probe);
        TerrainView.ShowAnimals(Walker,wildlifeTime,this,budget,crowd);
    }
    void AnimalTick(){
        if(!State.Focused || State.Page!=Page.Play || !IsVisible){animalTimer.Stop();return;}
        long now=clock.ElapsedMilliseconds;
        long whole=Probe.Begin(),probe=whole;
        int elapsed=(int)Math.Clamp(now-lastAnimalTick,0,1000);
        ConditionTick(now);
        UpdateCompany(elapsed);
        int casts=Land.PoweredPours;
        long drive=Land.DriveTime,cargo=Land.CargoRevision;
        Land.AdvanceForges(elapsed);
        bool villageChanged=Land.UpdateVillage(elapsed,Walker,journey!.Players,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        if(villageChanged || showingPair || outingDay!=Land.MarketDay)OutingHint();
        if(villageChanged){
            SaveLater(now);
            TerrainView.Look(Walker);
        }
        if(lastVillagePulse!=Land.VillagePulse && mapKey is Cell focus)CompassVillagers(focus);
        TerrainView.ShowWards(Walker);
        TerrainView.ShowPlot(Walker,Walker.Held() switch{
            Tile.BuilderHammer when placeStructure=>HousePlan,
            Tile.Letterbox=>Walker.Fitted(Tile.Letterbox)?.Building?.Plan,
            _=>null
        });
        Probe.End("forges and village",probe);
        if(Land.PoweredPours!=casts){Changed();OutdoorAim();}
        // Running wear waits for the timed save like any other change.
        else if(drive!=Land.DriveTime || cargo!=Land.CargoRevision)SaveLater(now);
        probe=Probe.Begin();
        TerrainView.ShowMills();
        Probe.End("mills and belts",probe);
        double dt=Math.Min(.125,(now-lastAnimalTick)*.001);
        lastAnimalTick=now;wildlifeTime+=dt;animalDebt+=dt;
        bool moved=animalDebt>=.1;
        probe=Probe.Begin();
        int rainBefore=Land.RainRevision;
        while(animalDebt>=.1){
            Land.Animals.Advance(Land,Walker,Seat);
            animalDebt-=.1;
        }
        Probe.End("animals simulate",probe);
        if(rainBefore!=Land.RainRevision)Changed();
        TerrainView.ShowWeather(Walker);
        probe=Probe.Begin();
        RefreshAnimals(PuppetBudget,CrowdBudget);
        Probe.End("animals draw",probe);
        if(moved && !reviewYard)AimLabel(Walker.Trace(Land,out float reach),reach);
        Probe.End("world tick",whole);
    }
    Animal? LookingAt()=>Land.Animals.Aim(Land,Walker.Eye(),Walker.Direction(),
        Wildlife.Crystals.ContainsKey(Walker.Held())?Wildlife.Reach:Wildlife.WeaponReach(Walker.Held())).Target;
    void AnimalLabel(Contact? block){
        if(CraftRunning && ActiveWork is {} w){ShowWork(w);return;}
        var a=LookingAt();
        targetLabel.Text=HeldPet is {} pet?pet.Name+(pet.Out?" · RMB recall":" · RMB place"):
            mining is {} hit?Label(Land.Original(hit.Target)):
            !Walker.Creative && Walker.AimedDrop(Land) is {} loot?
                $"{Label(loot.Part.Item)} × {loot.Count}":
            FactoryHint(block) is {} hint?hint:Land.AimBelt(Walker) is {} cargo?BeltLabel(cargo):
            a!=null?$"{a.Name}   ·   {a.Health}/{a.MaxHealth}   ·   "+
            (a.Owner>=0?"Tame":Wildlife.Crystals[Wildlife.Required(a.Form)].Name):block.HasValue?FieldHint(block.Value):"";
        targetLabel.Visibility=targetLabel.Text.Length==0?Visibility.Hidden:Visibility.Visible;
        if(throwing==null && (beacon!=null || wildEffects.Children.Count!=0))DrawBeacon();
    }
    bool AnimalInput(MouseButton button,bool hold=false){
        if(throwing!=null)return true;
        if(button==MouseButton.Right && Walker.Trace(Land)?.Kind is Tile target && (Valley.Station(target) || target is Tile.Pedestal or Tile.SoulConverter or Tile.Chest) &&
            HeldPet==null && LookingAt()==null)return false;
        if(button==MouseButton.Right && Land.Animals.Throw(Land,Walker,Seat) is { } cast){
            throwing=cast;flight=0;heldArt.Visibility=Visibility.Hidden;Animate();return true;
        }
        var a=LookingAt();
        if(a==null)return false;
        if(button==MouseButton.Right){
            if(a.Owner==Seat && (AnimalFood.Feeds.ContainsKey(Walker.Held()) || Walker.Held() is >=Tile.WildTreat and <=Tile.CrystalTreat)){
                Notice(Land.Animals.Feed(journey!,Seat,a.Id));RefreshAnimals();DrawBelt();OutdoorAim();Changed();
            }else if(a.Owner==Seat)OpenTames(a.Id);
            else Notice(a.Owner>=0?"Already tame":"Needs a "+Wildlife.Crystals[Wildlife.Required(a.Form)].Name.ToLowerInvariant());
        }else if(button==MouseButton.Left){
            if(hold && a.Owner<0 && Walker.Held() is Tile.IronSword or Tile.Spear)Hold(WorkAction.Melee,0);
            int before=a.Health;
            Notice(Land.Animals.Strike(Land,Walker));
            if(a.Health<before && Walker.Held() is Tile.MatterSpewer or Tile.Spear or Tile.IronSword){
                toolHand.Start(Walker.Fitted(Walker.Held())?.Tool?.StrikeMs??340);Animate();
                if(Walker.Held()==Tile.MatterSpewer)PulseAt(a.Centre);
            }
            if(a.Health<=0)TerrainView.ShowFall(a,wildlifeTime);
            RefreshAnimals();Changed();DrawBelt();OutdoorAim();
        }
        return true;
    }
    Point? Project(V pos){
        var dir=TerrainView.CameraDirection;
        var delta=pos-TerrainView.CameraEye;
        double z=V.Dot(delta,dir);
        if(z<=.04)return null;
        var side=V.Normalize(new V(-dir.Z,0,dir.X));
        var up=V.Cross(side,dir);
        double x=outdoorHud.ActualWidth*.5,y=outdoorHud.ActualHeight*.5,scale=x/(Math.Tan(83*Math.PI/360)*z);
        return new Point(x+V.Dot(delta,side)*scale,y-V.Dot(delta,up)*scale);
    }
    void DrawBeacon(){
        wildEffects.Children.Clear();
        if(beacon==null)return;
        var a=Land.Animals.Tames(Seat).FirstOrDefault(a=>a.Id==beacon);
        if(a==null || !a.Out || RemainingPingMs==0){beacon=null;return;}
        var range=V.Distance(Walker.Feet,a.Feet);
        if(range>100)return;
        var centre=Project(a.Feet+V.UnitY*(a.Form.Height+.28f));
        double w=Math.Max(140,outdoorHud.ActualWidth),h=Math.Max(120,outdoorHud.ActualHeight);
        var text=Compact($"◆  {a.Name}   {Math.Round(range)} m",13,gold,true);
        text.Background=Ink("CC24180C");text.MaxWidth=180;
        Canvas.SetLeft(text,Math.Clamp((centre?.X??w*.5)-53,6,w-116));
        Canvas.SetTop(text,Math.Clamp(centre?.Y??h-110,6,h-105));wildEffects.Children.Add(text);
    }
    void AdvanceThrow(int ms){
        var cast=throwing!;
        flight+=ms;
        var tier=Wildlife.Crystals[cast.Item];
        double duration=165+cast.Range*31;
        double f=Math.Min(1,flight/duration);
        var pos=Project(cast.From+cast.Direction*(float)(Math.Max(.2,cast.Range)*f));
        wildEffects.Children.Clear();
        if(pos is Point dest){
            double r=outdoorHud.ActualWidth*.5,b=outdoorHud.ActualHeight*.5;
            double x=r*1.7*(1-f)+dest.X*f,y=b*1.63*(1-f)+dest.Y*f-72*Math.Sin(f*Math.PI);
            if(f<1){
                int size=58-(int)(f*31);
                var item=CrystalIcon(tier,size);
                Canvas.SetLeft(item,x-size*.5);Canvas.SetTop(item,y-size*.5);wildEffects.Children.Add(item);
            }
            if(Walker.Particles){
                var brush=Ink(tier.Colour);
                double sweep=Math.Clamp((flight-duration+60)/240,0,1);
                double radius=8+Math.Sin(Math.PI*sweep)*52;
                var net=new Polyline{Stroke=brush,StrokeThickness=1.25,Opacity=.74};
                var mesh=new Polyline{Stroke=Brushes.LightCyan,StrokeThickness=1.45,Opacity=.82};
                for(int i=0;i<=tier.Sparks;i++){
                    double angle=i*2*Math.PI/tier.Sparks+f*3;
                    var dot=new Point(x+Math.Cos(angle)*radius,y+Math.Sin(angle)*radius*.8);
                    net.Points.Add(dot);
                    double inner=(i%2==0?.46:1)*radius;
                    mesh.Points.Add(new(x+Math.Cos(angle)*inner,y+Math.Sin(angle)*inner*.8));
                    var flash=new Rectangle{Width=4,Height=4,Fill=brush,RenderTransform=new RotateTransform(45)};
                    Canvas.SetLeft(flash,dot.X);Canvas.SetTop(flash,dot.Y);wildEffects.Children.Add(flash);
                }
                wildEffects.Children.Add(net);wildEffects.Children.Add(mesh);
            }
        }
        if(flight<duration+150)return;
        Notice(Land.Animals.Resolve(Land,Walker,Seat,cast,journey!.Players[1-Seat]));
        if(cast.Recall && beacon==cast.Occupant)beacon=null;
        throwing=null;heldArt.Visibility=Visibility.Visible;
        DrawBeacon();RefreshAnimals();DrawBelt();OutdoorAim();Changed();
    }
}
