using System.Windows.Media.Media3D;
using System.Numerics;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        const string steelRim="#525961",darkIron="#302D35",copperTrim="#C37942",lightEdge="#E5AE62",
            woodCase="#884B2C",signal="#62D4BF";
        public void QuernRunner(bool driven=false){
            // Same 32-cell profile and grain as grinderStudy in tools/crafting/refinements.mjs,
            // laid flat with a feed eye. Only emit the exposed faces of the solid stone.
            static string? Stone(int x,int z){
                double r2=(x-15.5)*(x-15.5)+(z-16)*(z-16);
                if(r2>169 || r2<6.25)return null;
                if(r2>144)return "#C6BBA5";
                return ((x*7+z*19+x*z*3)%17) switch{2=>"#8D8173",5=>"#B2A896",_=>"#A69985"};
            }
            for(int z=3;z<=29;z++)for(int x=3;x<=28;x++){
                if(Stone(x,z) is not {} stone)continue;
                var tint=Shades(stone);
                int end=x+1;
                while(Stone(end,z)==stone)end++;
                for(int face=0;face<2;face++)
                    Quad(tint[face],face,x/32d,14/32d,(z-.5)/32,(end-x)/32d,6/32d,1/32d);
                for(;x<end;x++)for(int face=2;face<6;face++){
                    var n=sides[face];
                    if(Stone(x+n.X,z+n.Z)==null)
                        Quad(tint[face],face,x/32d,14/32d,(z-.5)/32,1/32d,6/32d,1/32d);
                }
                x--;
            }
            if(driven)return;
            C(steelRim,25,20,16,4,2,4);C(woodCase,25,22,16,3,6,3);
            C(lightEdge,25,28,16,3.5,1.5,3.5);
        }
        public void DeviceArt(Tile kind,int x,int y,int z,int facing,bool icon=false){
            double cx=x*32d+16,cy=y*32d,cz=z*32d+16;
            void B(string colour,double a,double b,double c,double w,double h,double d,double roll=0)=>
                C(colour,cx+a,cy+b,cz+c,w,h,d,0,roll);
            if(kind is CopperGrit or IronGrit or GoldGrit or >=TinGrit and <=NickelGrit){
                string colour=kind switch{GoldGrit=>"#FFCA41",IronGrit=>"#A89C98",TinGrit=>"#B9B9CB",
                    ZincGrit=>"#7FB6C2",SilverGrit=>"#C0DCF4",NickelGrit=>"#AAB293",_=>"#DA7345"};
                for(int i=0;i<14;i++)B(i%4==0?lightEdge:colour,i*7%19-9,6+i%4*3,i*13%17-8,6,6,6,i*33);
                return;
            }
            if(Valley.BatteryCapacity(kind)>0){
                bool radiant=kind==RadiantBattery;
                string metal=radiant?"#EDAC47":copperTrim;
                B(darkIron,0,3,0,18,4,15);
                B(steelRim,0,7,0,15,19,12);
                B("#0B2A3F",0,8,5,13,18,4);
                B(radiant?"#5D44AE":"#13697C",0,9,7,10,16,2);
                for(int i=0;i<3;i++)B(radiant?"#D7A4FF":"#62F4E7",0,10+i*5,8.5,7,3,1);
                foreach(int side in new[]{-1,1}){
                    B(metal,side*8,8,0,3,18,15);
                    B(lightEdge,side*4,29,0,4,4,6);
                }
                foreach(int h in new[]{5,25})B(metal,0,h,0,20,4,17);
                return;
            }
            if(UpgradeItems.IsUpgrade(kind)){
                string trim=CapacityRack.Find(kind)?.Colour ?? (kind==TrainMotor?copperTrim:"#459BD1");
                B(darkIron,0,3,0,26,4,20);
                if(kind==SoulEngine){
                    // Twin copper coils flank a bright crystal inside the steel cage.
                    B(steelRim,0,6,0,24,4,18);
                    foreach(int side in new[]{-1,1}){
                        B(darkIron,side*9,9,0,5,18,13);
                        for(int j=0;j<4;j++)B(copperTrim,side*9,10+j*4,0,7,2,16);
                        B(lightEdge,side*9,25,0,6,2,14);
                    }
                    B("#235190",0,9,2,10,17,11);
                    B("#46E7EA",0,12,8,7,10,3);
                    B("#CEFFFA",-1,15,10,3,6,1);
                    B("#66DCEB",0,24,2,6,3,7);
                    B(steelRim,0,27,0,20,3,10);
                }else if(kind==FuelSaver){
                    B(steelRim,0,5,0,22,18,15);
                    for(int j=-1;j<=1;j++)B(copperTrim,0,12+j*5,0,24,2,18);
                    B(darkIron,0,12,10,13,12,4);B("#FFAA45",0,12,13,7,6,3);
                    B(lightEdge,0,24,0,12,3,10);
                }else if(kind==TrainTank){
                    B(steelRim,0,6,0,18,19,16);B(trim,0,7,0,12,14,18);
                    B(lightEdge,0,23,0,20,3,18);B(darkIron,0,26,0,8,4,7);
                }else if(kind==TrainMotor){
                    B(steelRim,0,7,0,22,15,14);
                    for(int j=-1;j<=1;j++)B(trim,j*7,6,0,4,18,17);
                    B(darkIron,0,10,10,12,10,5);B(lightEdge,0,12,14,6,6,5);
                }else{
                    B(woodCase,0,7,0,22,17,14);
                    foreach(int side in new[]{-1,1})B(trim,side*10,5,0,4,22,18);
                    for(int j=0;j<3;j++)B(trim,0,6+9*j,0,24,3,18);
                    B(lightEdge,0,13,10,6,7,3);
                }
                return;
            }
            if(kind==RotaryQuern){
                B(woodCase,0,0,0,28,6,28);B(copperTrim,0,6,0,29,1.5,29);
                B(darkIron,0,7.5,0,26,2,26);B("#706A63",0,9.5,0,25,4.5,25);
                B(darkIron,0,6,13,8,4,3);B(lightEdge,0,5,13,10,1,5);
                foreach(int s in new[]{-1,1})B(steelRim,10*s,0,0,2,6,29);
                if(icon)QuernRunner();
                return;
            }
            if(kind==FreightRail){RailKit();return;}
            if(kind==CoveredRun){Covered(new(-.05f,.4f,.5f),new(1.05f,.4f,.5f),true);return;}
            B(darkIron,0,0,0,28,3,28);B(woodCase,0,3,0,24,5,24);
            B(copperTrim,0,7,0,26,2,26);
            foreach(int side in new[]{-1,1}){
                B(steelRim,side*10,3,11,3,7,3);
                B(lightEdge,side*10,5,13,1.8,2,1);
            }
            if(kind==PoweredGrinder){
                B(steelRim,0,9,-3,26,15,16);B(darkIron,0,22,-3,29,4,20);
                B(woodCase,0,26,-3,24,3,14);B(darkIron,0,29,-3,18,1,10);
                foreach(int side in new[]{-1,1})B(copperTrim,side*12,8,2,3,16,6);
            }else if(kind==MechanicalArm){
                B(steelRim,0,9,0,17,5,17);B(lightEdge,0,14,0,13,2,13);B(darkIron,0,16,0,9,7,9);
            }else if(kind==ProgramBlock){
                B(woodCase,0,8,0,26,20,22);B(steelRim,0,26,0,29,4,26);
                B(darkIron,0,12,11,23,12,2);
                for(int i=0;i<3;i++)B(i==0?signal:lightEdge,6*i-6,20,12,3,2,2);
                foreach(int side in new[]{-1,1})B(copperTrim,side*13,10,0,2,16,15);
            }else{
                string plate=kind==ItemFilter?"#457A78":kind==Splitter?"#95673C":kind==Hopper?"#6A717C":"#AE6036";
                for(int i=0;i<4;i++)B(i==2?steelRim:plate,0,9+4*i,0,12+i*4,4,12+i*4);
                B(darkIron,0,25,0,28,3,28);B(copperTrim,0,28,0,27,1,27);B("#1D2027",0,29,0,22,1,22);
                if(kind==ItemFilter)for(int i=-2;i<=2;i++)B(signal,i*4,29.3,0,1,1,21);
                if(kind==Splitter)B(lightEdge,0,29,0,2,2,21);
                void Spout(Cell d){
                    B(steelRim,d.X*12,12+d.Y*12,d.Z*12,11,9,11);
                    B(lightEdge,d.X*15,14+d.Y*13,d.Z*15,Math.Abs(d.X)*-7+10,5,Math.Abs(d.Z)*-7+10);
                    for(int i=0;i<3;i++)B(signal,d.X*(3+i*3),30,d.Z*(3+i*3),d.Z!=0?7-i*2:2,1.5,d.X!=0?7-i*2:2);
                }
                Spout(Valley.FlowDirections[facing]);
                if(kind==Splitter)Spout(Valley.FlowDirections[(facing+1)%4]);
            }
            if(icon && kind is PoweredGrinder or MechanicalArm or ProgramBlock)Rotor(kind);
        }
        public void Rotor(Tile kind){
            if(kind==MechanicalArm){
                C(copperTrim,16,21,16,8,7,8);C(lightEdge,23,25,16,16,4,5);
                // Straddle the input bearing when the arm turns over the axle.
                C(darkIron,30,20,16,4,7,10);
                foreach(int s in new[]{-1,1})C(steelRim,30,13,16+s*4.25,3,8,2);
                return;
            }
            double r=kind==PoweredGrinder?9:4;
            for(int i=0;i<12;i++){
                double a=i*Math.PI/6;
                C(kind==PoweredGrinder?(i%2==0?"#998F82":"#787373"):copperTrim,
                    16+r*.59*Math.Cos(a),16-r*.52+r*.59*Math.Sin(a),27,r,r*1.04,5,0,i*30);
            }
            C(lightEdge,16,14,30,4,4,2);C(darkIron,16+r*.7,15,30,2,2,1);
        }
        public void Covered(Vector3 a,Vector3 b,bool tie){
            var v=b-a;var p=(a+b)*16;
            double yaw=Math.Atan2(-v.Z,v.X)*180/Math.PI,roll=Math.Asin(v.Y/v.Length())*180/Math.PI;
            var across=Vector3.Normalize(new Vector3(-v.Z,0,v.X));
            void Bar(string tone,double shift,double lift,double width,double height,double? length=null){
                var q=p+across*(float)shift;
                C(tone,q.X,q.Y+lift,q.Z,length??(v.Length()*32+1.25),height,width,0,roll,yaw);
            }
            Bar(woodCase,0,-10,23,19);
            Bar(copperTrim,0,9,26,2);
            Bar(darkIron,0,-11,25,3);
            if(tie)Bar(steelRim,0,-12,28,25,3);
        }
        public void Cart(){
            C(darkIron,0,4,0,38,5,30);C(woodCase,0,9,0,36,13,28);
            C(copperTrim,0,20,0,38,3,30);C(darkIron,0,23,0,32,1,25);
            foreach(int x in new[]{-13,13})foreach(int z in new[]{-13,13}){
                C(steelRim,x,3,z,8,8,5);C(lightEdge,x,6,z*1.22,3,3,2);
                C(steelRim,x,10,z,3,11,4);
            }
        }
    }

    sealed class RouteVisual
    {
        public readonly ModelVisual3D Root=new();
        readonly List<(ModelVisual3D Model,MatrixTransform3D Pose,bool Wagon)> cars=[];
        public Vector3? CarAt(int index){
            var (model,pose,_)=cars[index];
            var m=pose.Matrix;
            return Root.Children.Contains(model) || index==0 && custom!=null && Root.Children.Contains(custom)?new((float)m.OffsetX,(float)m.OffsetY,(float)m.OffsetZ):null;
        }
        public bool Shows(Valley.RailLight aspect)=>lamps.Any(l=>l.Lamp.Content==(l.Head.Chain?singles:lenses)[(int)aspect]);
        readonly List<(ModelVisual3D Lamp,Valley.RailHead Head)> lamps=[];
        bool relay;
        Valley.Section? first;
        int sectionCount=-1;
        readonly AxisAngleRotation3D spin=new(new(0,0,1),0),drivers=new(new(0,0,1),0);
        readonly TranslateTransform3D crank=new();
        readonly ModelVisual3D freight=new();
        TrainBody? body;
        ModelVisual3D? custom;
        void CustomTrain(TrainBody? next){
            if(body==next)return;
            if(custom!=null)Root.Children.Remove(custom);
            body=next;custom=null;
            if(next==null)return;
            custom=new ModelVisual3D{Content=Chassis(next),Transform=cars[0].Pose};
            foreach(int i in new[]{next.Rear,next.Front}){
                var placement=new Transform3DGroup();
                placement.Children.Add(new RotateTransform3D(spin));
                placement.Children.Add(new TranslateTransform3D(next.Axle(i),(4+Radius(false))/32d,0));
                custom.Children.Add(new ModelVisual3D{Content=Wheelset(false),Transform=placement});
            }
        }
        internal static readonly bool Armoured=Environment.GetCommandLineArgs().Contains("--armoured-hauler");
        static Model3D[] Lenses(bool chain)=>new[]{"!48FF89","!FF3024","!FFB326","!FF3024"}.Select((colour,i)=>{
            var b=new Batch();
            b.SignalLens(colour,Vector3.Zero,chain || i==2?0:i==0?-1:1);
            return (Model3D)b.Build().Terrain;
        }).ToArray();
        static readonly Model3D[] lenses=Lenses(false),singles=Lenses(true);

        public RouteVisual(Valley.Route route){
            var b=new Batch();int count=(int)Math.Ceiling(route.Length*2);
            if(!route.Rail){
                for(int i=0;i<count;i++)b.Covered(route.OnPath(i/(float)count),route.OnPath((i+1f)/count),i%2==0);
                Root.Content=b.Build().Terrain;
                return;
            }
            RailFrame Frame(float at)=>new(route.Along(at),route.Axis(at));
            var prev=Frame(0);
            for(int i=1;i<=count;i++){
                var next=Frame(route.Length*i/count);
                b.Span(prev,next,route.Heavy,i==1,i==count);
                prev=next;
            }
            int ties=(int)Math.Ceiling(route.Length);
            for(int i=0;i<ties;i++){
                var f=Frame((i+.5f)*route.Length/ties);
                b.Sleeper(f,route.Heavy,i,false);
                if(i%12==0)fittings.Add(new(i,Math.Min(12,ties-i),route.Length/ties,route));
            }
            b.Abutment(Frame(0),route.Heavy);
            b.Abutment(Frame(route.Length),route.Heavy);
            foreach(var pier in route.Piers){
                int sample=0;
                for(int i=1;i<route.Path.Count;i++)
                    if(Vector3.DistanceSquared(pier.Top,route.Path[i])<Vector3.DistanceSquared(pier.Top,route.Path[sample]))sample=i;
                var axis=route.Path[Math.Min(sample+1,route.Path.Count-1)]-route.Path[Math.Max(0,sample-1)];
                bool terminal=sample==0 || sample==route.Path.Count-1;
                var support=terminal?pier.Top-Vector3.UnitY*(34f/32):pier.Top;
                b.Trestle(new(support,axis),pier.Base,route.Heavy);
            }
            Root.Content=b.Build().Terrain;
            // 10 blocks total, with room for drawgear and the two ends to swing.
            if(route.Heavy)AddCar(true);
            AddCar(false);
            void AddCar(bool cab){
                var pose=new MatrixTransform3D();
                var model=new ModelVisual3D{Transform=pose};
                if(route.Heavy){
                    bool big=cab && Armoured;
                    model.Content=TrainPart(Armoured,cab);
                    foreach(int x in Axles(cab,big)){
                        var group=new Transform3DGroup();
                        group.Children.Add(new RotateTransform3D(big?drivers:spin));
                        group.Children.Add(new TranslateTransform3D(x/32d,(4+Radius(big))/32d,0));
                        model.Children.Add(new ModelVisual3D{Content=Wheelset(big),Transform=group});
                    }
                    if(big)model.Children.Add(new ModelVisual3D{Content=Rods(),Transform=crank});
                    if(!cab)model.Children.Add(freight);
                }else{
                    var cart=new Batch();cart.Cart();model.Content=cart.Build().Terrain;
                }
                cars.Add((model,pose,route.Heavy && !cab));
                Root.Children.Add(model);
            }
        }

        void Posts(Valley.Route route){
            foreach(var lamp in lamps)Root.Children.Remove(lamp.Lamp);
            lamps.Clear();
            if(posts!=null)Root.Children.Remove(posts);
            var b=new Batch();
            relay=route.Relay;
            foreach(var mount in route.Fittings){
                float at=mount.Part.Along;
                if(mount.Part.Kind==Valley.FittingKind.Pylon)
                    b.Trestle(new(route.Along(at),route.Axis(at)),mount.Floor,route.Heavy);
            }
            foreach(var head in route.SignalHeads())Place(head);
            fittingRevision=route.FittingRevision;
            posts=new ModelVisual3D{Content=b.Build().Terrain};
            Root.Children.Add(posts);
            first=route.Signals.FirstOrDefault();sectionCount=route.Signals.Count;

            void Place(Valley.RailHead head){
                float at=head.Along;bool reverse=head.Back;
                var p=route.Along(at);var dir=route.Axis(at)*(reverse?-1:1);
                var frame=new RailFrame(p,dir);
                var bulb=b.SignalPost(frame,route.PostOffset,route.PostHeight,route.Heavy,head.Chain);
                var pose=Matrix3D.Identity;
                pose.Rotate(new(new(0,1,0),frame.Yaw));
                pose.Translate(new(bulb.X,bulb.Y,bulb.Z));
                var lamp=new ModelVisual3D{Transform=new MatrixTransform3D(pose)};
                Root.Children.Add(lamp);
                lamps.Add((lamp,head));
            }
        }
        int fittingRevision;
        ModelVisual3D? posts;
        // Build bolts and timber cuts once, and only for spans visited up
        // close. A moving train never needs to rebuild the fixed track.
        sealed class RailFittings(int start,int count,float spacing,Valley.Route route)
        {
            readonly Vector3 centre=route.Along((start+count*.5f)*spacing);
            ModelVisual3D? model;
            bool visible;
            public void Show(ModelVisual3D parent,Vector3 eye){
                float limit=visible?34:30;
                bool close=Vector3.DistanceSquared(eye,centre)<limit*limit;
                if(close==visible)return;
                visible=close;
                if(!close){parent.Children.Remove(model!);return;}
                if(model==null){
                    var batch=new Batch();
                    for(int i=start;i<start+count;i++){
                        float s=(i+.5f)*spacing;
                        batch.Sleeper(new(route.Along(s),route.Axis(s)),route.Heavy,i,true);
                    }
                    model=new(){Content=batch.Build().Terrain};
                }
                parent.Children.Add(model);
            }
        }
        readonly List<RailFittings> fittings=[];
        Vector3 lastEye=new(float.PositiveInfinity);
        public void Position(Valley.Route route,float pulse,Point3D eye){
            var pEye=new Vector3((float)eye.X,(float)eye.Y,(float)eye.Z);
            if(Vector3.DistanceSquared(pEye,lastEye)>1){
                foreach(var detail in fittings)detail.Show(Root,pEye);
                lastEye=pEye;
            }
            if(relay!=route.Relay || fittingRevision!=route.FittingRevision || sectionCount!=route.Signals.Count ||
                first!=route.Signals.FirstOrDefault())Posts(route);
            var train=route.Presentation(pulse);
            foreach(var (lamp,head) in lamps){
                var lens=(head.Chain?singles:lenses)[(int)route.HeadAspect(head,train)];
                if(lamp.Content!=lens)lamp.Content=lens;
            }
            PositionCars(route,train);
        }

        public void PositionCars(Valley.Route route,Valley.TrainPose train){
            CustomTrain(route.Body);
            if(custom!=null){
                if(train.Stabled)Root.Children.Remove(custom);
                else if(!Root.Children.Contains(custom))Root.Children.Add(custom);
            }
            float along=train.Along;
            if(route.Heavy && !train.Stabled){
                spin.Angle=-along*32/Radius(false)*180/Math.PI;
                freight.Content=train.Loaded?Load(Armoured):null;
                if(Armoured){
                    double phase=-along*32/Radius(true);
                    drivers.Angle=phase*180/Math.PI;
                    crank.OffsetX=Math.Cos(phase)*9/32;
                    crank.OffsetY=(4+Radius(true)+Math.Sin(phase)*9)/32;
                }
            }
            foreach(var (model,pose,wagon) in cars){
                if(train.Stabled){
                    if(Root.Children.Contains(model))Root.Children.Remove(model);
                    continue;
                }
                if(custom!=null){
                    if(Root.Children.Contains(model))Root.Children.Remove(model);
                    if(wagon)continue;
                }else if(!Root.Children.Contains(model))Root.Children.Add(model);
                var (p,v)=wagon?train.Wagon:train.Front;
                var m=Matrix3D.Identity;
                m.Rotate(new(new(0,0,1),Math.Asin(Math.Clamp(v.Y,-1,1))*180/Math.PI));
                m.Rotate(new(new(0,1,0),Math.Atan2(-v.Z,v.X)*180/Math.PI));
                m.Translate(new(p.X,p.Y,p.Z));pose.Matrix=m;
            }
        }
    }
    readonly Dictionary<Valley.Route,RouteVisual> trackModels=[];
    readonly ModelVisual3D previewTrack=new();
    public void Preview(Cell? from,List<Valley.Guide> guides,Valley.Route? route=null){
        View.Children.Remove(previewTrack);
        if(from==null)return;
        var b=new Batch();var prev=Valley.Dock(from.Value);
        b.C("#FFBA50",prev.X*32,prev.Y*32,prev.Z*32,6,8,6);
        if(route!=null){
            for(float s=0;s<route.Length;s+=.5f){
                var at=route.Along(s);
                b.C("#76E9C0",at.X*32,at.Y*32,at.Z*32,5,3,5);
            }
            foreach(var pier in route.Piers){
                var p=pier.Top;
                b.C("#FFA84C",p.X*32,pier.Base*32,p.Z*32,5,(p.Y-pier.Base)*32,5);
            }
            previewTrack.Content=b.Build().Terrain;View.Children.Add(previewTrack);return;
        }
        foreach(var guide in guides){
            var p=guide.Point();
            b.C("#6CEACB",p.X*32,p.Y*32-4,p.Z*32,6,9,6);
            if(Vector3.DistanceSquared(prev,p)>.01f && Vector3.Distance(prev,p)<260){
                int n=(int)Math.Ceiling(Vector3.Distance(prev,p)*2);
                for(int i=1;i<n;i++){
                    var q=Vector3.Lerp(prev,p,i/(float)n);
                    b.C("#FFBA50",q.X*32,q.Y*32,q.Z*32,2,2,2);
                }
            }
            prev=p;
        }
        previewTrack.Content=b.Build().Terrain;View.Children.Add(previewTrack);
    }
    internal IReadOnlyCollection<Valley.Route>? SharedTracks;
    internal Vector3? RailCar(Valley.Route line,int index)=>trackModels[line].CarAt(index);
    internal bool RailLamp(Valley.Route line,Valley.RailLight light)=>trackModels[line].Shows(light);
    void ShowRoutes(){
        ShowLoadingBays();
        ShowQuarryCranes();
        var routes=SharedTracks??land.Routes;
        if(trackModels.Count==0 && !routes.Any())return;
        foreach(var (route,visual) in trackModels.ToArray()){
            if(SharedTracks?.Contains(route)??land.HasRoute(route))continue;
            View.Children.Remove(visual.Root);trackModels.Remove(route);
        }
        foreach(var route in routes){
            if(!trackModels.TryGetValue(route,out var visual)){
                trackModels.Add(route,visual=new(route));View.Children.Insert(2,visual.Root);
            }
            if(route.Rail)visual.Position(route,land.PulseFraction,camera.Position);
        }
    }
}
