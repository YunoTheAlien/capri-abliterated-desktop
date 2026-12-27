using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly ModelVisual3D villagers=new();
    ModelVisual3D? trout;
    internal void ShowTrout(OutingCue? cue){
        if(cue is not {Company.Watching:true,Stop:{} dock} || cue.Together%2500 is <350 or >1650){
            if(trout!=null)trout.Content=null;
            return;
        }
        trout??=new();
        if(!fauna.Children.Contains(trout))fauna.Children.Add(trout);
        trout.Content??=CarryModel(new(Trout));
        // Jump inside one of the two verified water cells. The mesh has
        // no collision, pickup or wildlife record.
        double t=(cue.Together%2500-350)/1300d;
        int side=cue.Together/2500==1?-1:1;
        var centre=trout.Content.Bounds;
        var pose=Matrix3D.Identity;
        pose.Translate(new(-centre.X-centre.SizeX/2,-centre.Y-centre.SizeY/2,-centre.Z-centre.SizeZ/2));
        double scale=.43/centre.SizeX;
        pose.Scale(new(scale,scale,scale));
        pose.Rotate(new Quaternion(new(0,0,1),60-120*t));
        pose.Rotate(new Quaternion(new(0,1,0),90));
        pose.Translate(new(dock.X-.65,dock.Y-.18+3.6*t*(1-t),dock.Z+.5+side*.78+.32*(.5-t)));
        trout.Transform=new MatrixTransform3D(pose);
    }
    internal readonly record struct Neighbour(Tenant Person,System.Numerics.Vector3 Centre,VillageLot? Home,Settlement? Town);
    readonly List<Neighbour> visibleNeighbours=[];
    internal IReadOnlyList<Neighbour> VisibleNeighbours=>visibleNeighbours;
    internal Neighbour? Speaker(ExplorerState player,float range,int seat){
        var eye=player.Eye();var aim=player.Direction();
        Neighbour? found=null;
        float limit=Math.Min(4,range);
        foreach(var peer in visibleNeighbours){
            if(!peer.Person.Named || !Neighbourhood.Available(land,peer.Person,peer.Centre,peer.Home,peer.Town,seat))continue;
            if(Neighbourhood.Aimed(eye,aim,peer.Centre,ref limit))found=peer;
        }
        return found;
    }
    double nextResidents;
    Neighbourhood? street;
    internal void ShowNeighbours(ExplorerState player,double time){
        foreach(var trainee in drills.Values)trainee.Drill(time);
        if(practice!=null && !practice.Animate(land,player,time,time>=nextResidents)){
            practice=null;nextResidents=0;
        }
        if(time<nextResidents){
            // Move residents already on screen between crowd scans.
            for(int i=0;i<visibleNeighbours.Count;i++){
                var peer=visibleNeighbours[i];
                if(land.VisitPose(peer.Home,peer.Person,peer.Town) is {} visit){
                    visibleNeighbours[i]=peer with{Centre=visit.Centre};
                    var walker=(ModelVisual3D)villagers.Children[i];
                    PlaceNeighbour(i,walker.Content,visit.Centre,visit.Angle);
                    continue;
                }
                if(!peer.Person.CarriesSupplies || peer.Home is not {} post ||
                    land.CourierPose(post,peer.Person) is not {} stride)continue;
                visibleNeighbours[i]=peer with{Centre=stride.Centre};
                var model=(ModelVisual3D)villagers.Children[i];
                PlaceNeighbour(i,model.Content,stride.Centre,stride.Angle);
            }
            return;
        }
        nextResidents=time+.25;
        if(!fauna.Children.Contains(villagers))fauna.Children.Add(villagers);
        var models=villagers.Children;
        visibleNeighbours.Clear();
        void Draw(Neighbourhood.Candidate candidate){
            var (person,cell,angle,home,town,_,_,delivery)=candidate;
            var feet=candidate.Centre;
            Model3D mesh;
            if(practice is {} drill && drill.Person==person){
                mesh=drill.Body;
                angle=Math.Atan2(drill.Direction.X,drill.Direction.Z)*180/Math.PI;
            }else if(candidate.Fishing){
                mesh=HoldingPose(person,null,casting:true);
            }else if(home!=null && person.Job==12 && land.DrillAt(home,person) is {} order &&
                !player.Touches(cell) && !player.Touches(cell+new Cell(0,0,-1))){
                bool magic=order==DrillOrder.Magic;
                if(!drills.TryGetValue(person.Identity,out var trainee) || !ReferenceEquals(trainee.Person,person) ||
                    trainee.Gear!=NeighbourModel.Gear(person) || trainee.Magic!=magic){
                    drills[person.Identity]=trainee=new(person,magic);
                    trainee.Drill(time);
                }
                trainee.Seen=time;mesh=trainee.Body;angle=180;
            }else if(person.Call is {Trip:{Returning:false} walk} call && call.Elapsed==call.Travel){
                mesh=walk.Kind==OutingKind.Fishing && !land.CanHoldRod(home,person) ||
                    walk.Kind==OutingKind.Tea && land.OutingTea(home,person)==null
                    ?NeighbourModel.Mesh(person,true):HoldingPose(person,walk.Kind);
                angle=land.OutingFacing(cell,walk.Kind,player);
            }else if(delivery!=null && home!=null && home.Deliveries?.GetValueOrDefault(person.Identity) is {} parcel &&
                land.Carrying(home,parcel)){
                mesh=HoldingPose(person,null,parcel.Item);
            }else if(home!=null && land.ShiftProduct(home,person) is not Air and var product){
                mesh=HoldingPose(person,null,product);
            }else if(home!=null && land.CounterParcelAt(home,person) is not Air and var orderItem){
                mesh=HoldingPose(person,null,orderItem);
            }else{
                mesh=NeighbourModel.Mesh(person,true);
                if(person.Call is {Trip:{} travel} move){
                    feet=travel.CentreAt(move.Elapsed);
                    angle=Valley.WalkFacing(move);
                }
            }
            visibleNeighbours.Add(new(person,feet,home,town));
            PlaceNeighbour(visibleNeighbours.Count-1,mesh,feet,angle);
        }
        street??=new(land);
        foreach(var item in street.Scan(player))Draw(item);
        while(models.Count>visibleNeighbours.Count)models.RemoveAt(models.Count-1);
        if(drills.Count>0)foreach(var id in drills.Where(x=>x.Value.Seen!=time).Select(x=>x.Key).ToArray())drills.Remove(id);
        int props=0;
        if(land.DisplayShelf(player.Feet) is {} shelf)PlaceProp(props++,ColonyBlocks.Shape(DecorOakBookcase),shelf);
        foreach(var town in land.Villages)if(land.LightsAt(town,player.Feet) is {} display)ShowLanterns(display,ref props);
        FinishMarkets(props);
    }
    // Poses arrive in distance order and can change slots on every packet.
    // Keep only the visible identities. A change of outfit refreshes the
    // model, while carried goods and drill motion are still read each time.
    Dictionary<Guid,Tenant> sharedResidents=[],nextResidentsById=[];
    internal void ShowResidents(ResidentPose[] nearby,long tick,MarketLights[]? markets=null,Cell? shelf=null){
        if(!fauna.Children.Contains(villagers))fauna.Children.Add(villagers);
        for(int i=0;i<nearby.Length;i++){
            var pose=nearby[i];
            if(!sharedResidents.TryGetValue(pose.Id,out var person) || person.Look!=pose.Look ||
                person.Job!=pose.Job || person.Dye!=pose.Dye || !person.Armour.AsSpan().SequenceEqual(pose.Armour))
                person=pose.Model();
            nextResidentsById[pose.Id]=person;
            Model3D mesh;
            if(pose.Motion is {Drill:{} order} motion){
                bool magic=order==DrillOrder.Magic;
                if(!drills.TryGetValue(pose.Id,out var trainee) || trainee.Magic!=magic ||
                    trainee.Person.Look!=person.Look || trainee.Gear!=NeighbourModel.Gear(person))
                    drills[pose.Id]=trainee=new(person,magic);
                if(motion.Started is {} start)trainee.Pose(Math.Clamp((tick-start)/1650f,0,1));
                else trainee.Drill(tick*.001);
                trainee.Seen=tick;mesh=trainee.Body;
            }else if(pose.Motion is {} task)mesh=HoldingPose(person,task.Trip,task.Product!=Air?task.Product:task.Parcel,task.Casting);
            else mesh=NeighbourModel.Mesh(person,true);
            PlaceNeighbour(i,mesh,new(pose.X,pose.Y,pose.Z),pose.Angle);
        }
        sharedResidents.Clear();
        (sharedResidents,nextResidentsById)=(nextResidentsById,sharedResidents);
        if(drills.Count>0)foreach(var id in drills.Where(x=>x.Value.Seen!=tick).Select(x=>x.Key).ToArray())drills.Remove(id);
        var models=villagers.Children;
        while(models.Count>nearby.Length)models.RemoveAt(models.Count-1);
        int props=0;
        if(shelf is {} at)PlaceProp(props++,ColonyBlocks.Shape(DecorOakBookcase),at);
        if(markets!=null)foreach(var display in markets)ShowLanterns(display,ref props);
        FinishMarkets(props);
    }
    void PlaceNeighbour(int slot,Model3D mesh,System.Numerics.Vector3 feet,double angle){
        var models=villagers.Children;
        var pose=Matrix3D.Identity;
        pose.Rotate(new Quaternion(new Vector3D(0,1,0),angle));
        pose.Translate(new Vector3D(feet.X,feet.Y-.5,feet.Z));
        if(slot==models.Count)models.Add(new ModelVisual3D{Content=mesh,Transform=new MatrixTransform3D(pose)});
        else{
            var model=(ModelVisual3D)models[slot];
            if(model.Content!=mesh)model.Content=mesh;
            var transform=(MatrixTransform3D)model.Transform;
            if(transform.Matrix!=pose)transform.Matrix=pose;
        }
    }
    sealed partial class Batch
    {
        public void VillageArt(Tile kind,int x,int y,int z){
            const string oak="#6A3825",edge="#AB6940",honey="#F5C96B",cream="#F7E5BC",teal="#216371",iron="#333043";
            void B(string colour,double a,double b,double c,double w,double h,double d,double roll=0)=>
                C(colour,x*32d+16+a,y*32d+b,z*32d+16+c,w,h,d,0,roll);
            if(kind is Letterbox or VillageSign){
                // Each layer keeps its own depth. A shared face plane z-fights.
                B(oak,0,0,0,6,kind==Letterbox?23:15,6);B(edge,0,0,0,10,4,10);B(honey,0,12,0,7,2,7);
                if(kind==Letterbox){
                    B(teal,0,15,0,17,12,22);B(iron,0,18,11,12,2,1);B(cream,0,22,11,8,2,1);
                    B(edge,0,27,0,20,2,25);B(honey,0,29,0,14,2,25);B(honey,0,14.6,0,18,2,23);
                    B(iron,10,19,3,2,13,2);B("#D94229",10,28,5,2.4,5,8);
                }else{
                    B(oak,0,14,0,30,17,4);B(edge,0,16,0,27,13,5);
                    B(honey,0,26,0,12,1.5,5.8);
                    for(int i=0;i<3;i++)B(cream,0,18+i*2.5,0,18-i*3,1,5.4);
                    foreach(int s in new[]{-1,1})B(honey,s*12,20,0,1.5,2,5.8);
                }
            }else if(kind==MarketShade){
                for(int i=0;i<4;i++){
                    string hue=i%2==0?cream:"#A5382A";
                    C(hue,x*32+i*8+4,y*32+15,z*32+16,8,4,34,18);
                    B(hue,i*8-12,7,31-16,8,6,2);B(honey,i*8-12,6,15,8,1,2);
                }
            }else if(kind is TimberFrame or ShopWindow){
                bool pane=kind==ShopWindow;
                B(pane?"#426D7A":"#EAC58F",0,0,0,30,32,30);
                foreach(int s in new[]{-1,1}){
                    B(oak,15*s,0,0,2,32,32);B(oak,0,0,15*s,32,32,2);
                    B(pane?"#629399":"#EDD19D",0,2,16*s,27,28,1);
                    B(pane?"#629399":"#EDD19D",16*s,2,0,1,28,27);
                    if(pane){
                        B(oak,0,0,16.5*s,2,32,2);B(oak,16.5*s,0,0,2,32,2);
                        B(edge,0,15,0,34,2,34);B(cream,-9,20,17*s,1.4,8,1);
                    }else B(edge,0,-3,16.5*s,3,38,1.5,41*s*((x&1)==0?1:-1));
                }
                B(edge,0,0,0,34,3,34);B(oak,0,30,0,33,2,33);
            }else if(kind==MillFront){
                B(iron,0,11,0,8,9,29);
                for(int i=0;i<12;i++){
                    double a=i*Math.PI/6;
                    B(oak,0,14,0,82,4,7,i*30);
                    B(edge,39*Math.Cos(a),14+39*Math.Sin(a),0,8,5,26,i*30);
                    foreach(int side in new[]{-1,1})B(oak,35*Math.Cos(a),14+35*Math.Sin(a),side*10,21,5,4,i*30+90);
                }
                B(honey,0,12,15,8,8,2);
            }else{
                B(iron,0,0,0,30,30,30);B("#62536A",0,3,0,31,23,31);
                B(honey,0,27,0,32,2,32);B(iron,0,29,0,32,3,32);
                for(int i=0;i<12;i++){
                    double a=i*Math.PI/6;
                    B(honey,8*Math.Cos(a),14+8*Math.Sin(a),0,5,2,32,i*30+90);
                }
                B(cream,0,5,0,2,20,32,-32);
            }
        }
    }

    static readonly Dictionary<VillagePlan,Layers> plans=[];
    // The Hammer can filter out a whole row at once. Keep the scrolling list
    // to flat images. The selected building still opens the rotatable model.
    static readonly Dictionary<VillagePlan,BitmapSource> thumbnails=[];
    internal static Image PlanCard(VillagePlan plan){
        const int width=102,height=62;
        if(!thumbnails.TryGetValue(plan,out var image)){
            var view=HouseView(plan,width*2,height*2);
            view.Measure(new(width*2,height*2));view.Arrange(new(0,0,width*2,height*2));
            view.UpdateLayout();
            var bitmap=new RenderTargetBitmap(width*2,height*2,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(view);bitmap.Freeze();
            thumbnails[plan]=image=bitmap;
        }
        return new Image{Source=image,Width=width,Height=height,IsHitTestVisible=false};
    }
    internal static Viewport3D HouseView(VillagePlan plan,int width,int height,AxisAngleRotation3D? turn=null){
        if(!plans.TryGetValue(plan,out var model)){
            var batch=new Batch();
            foreach(var (p,t) in plan.Steps){
                if(p.Y<0)continue;
                if(plan.Shapes.TryGetValue(p,out var shape)){batch.Design(shape,p.X,p.Y,p.Z);continue;}
                if(Valley.Wheel(t)){batch.WheelFrame(p.X,p.Y,p.Z,Valley.WheelRadius(t),plan.Across.Contains(p));continue;}
                if(Valley.Model(t) || t==CopperRoof)batch.Prop(t,p.X,p.Y,p.Z);
                else for(int i=0;i<6;i++)if(Exposed(t,plan.Blocks.GetValueOrDefault(p+sides[i])))batch.Quad(Face(t,i),i,p.X,p.Y,p.Z);
            }
            foreach(var (p,t) in plan.Furniture){
                if(ColonyBlocks.Decor(t))batch.Design(ColonyBlocks.Shape(t,plan.FurniturePose[p]),p.X,p.Y,p.Z);
                else batch.Prop(t,p.X,p.Y,p.Z);
            }
            batch.Prop(Letterbox,-2,0,0);batch.Prop(VillageSign,2,0,0);
            if(plan.Styled)PlotEdges(batch,default,plan);
            model=batch.Build();
            if(!plan.Styled)plans.Add(plan,model);
        }
        var view=new Viewport3D{Width=width,Height=height,IsHitTestVisible=false};
        var dir=new Vector3D(-10,-8,-22);
        var centre=new Point3D(.5,plan.Height*.43,.5-plan.Depth*.5);
        double span=Math.Max(2*plan.Radius+plan.Depth*.52+2,(plan.Height+plan.Depth*.34+1)*width/height);
        if(turn!=null)span=Math.Max(span,Math.Sqrt(Math.Pow(plan.Radius*2+1,2)+Math.Pow(plan.Depth+1,2))+3);
        view.Camera=new OrthographicCamera(centre-dir,dir,new(0,1,0),span);
        Light(view);
        var root=new ModelVisual3D();
        if(turn!=null)root.Transform=new RotateTransform3D(turn,centre);
        foreach(var layer in new[]{model.Terrain,model.Canopy,model.Clear})root.Children.Add(new ModelVisual3D{Content=layer});
        view.Children.Add(root);
        return view;
    }
    readonly ModelVisual3D boundaries=new();
    readonly ModelVisual3D plotGuide=new();
    (Cell,VillagePlan)? shownPlot;
    static void PlotEdges(Batch batch,Cell front,VillagePlan plan){
        const string colour="#F1C15F";
        double x=front.X+.5,z=front.Z+.5-plan.Depth*.5,y=front.Y+.08;
        double w=2*plan.Radius+1,d=plan.Depth+1;
        foreach(int sign in new[]{-1,1}){
            batch.C(colour,32*x,32*y,32*z+16*d*sign,32*w,3,3);
            batch.C(colour,32*x+16*w*sign,32*y,32*z,3,3,32*d);
        }
    }
    internal void ShowPlot(ExplorerState player,VillagePlan? plan){
        if(plan!=null && player.Trace(land) is {} hit && hit.Before.Y==hit.Target.Y+1 &&
            hit.Kind is not (VillageSign or Letterbox)){
            if(shownPlot==(hit.Before,plan))return;
            var batch=new Batch();PlotEdges(batch,hit.Before,plan);
            if(shownPlot==null)View.Children.Add(plotGuide);
            plotGuide.Content=batch.Build().Terrain;shownPlot=(hit.Before,plan);
        }else if(shownPlot!=null){
            View.Children.Remove(plotGuide);plotGuide.Content=null;shownPlot=null;
        }
    }
    bool shownFlatten;
    internal void HideWards(){
        if(boundaries.Content==null)return;
        View.Children.Remove(boundaries);boundaries.Content=null;
    }
    internal void ShowWards(ExplorerState player){
        bool flatten=player.Held()==AreaFlatten;
        if(player.Held()!=Ward && !flatten || !land.Wards.Any(w=>w.Flatten==flatten)){HideWards();return;}
        if(boundaries.Content!=null && shownFlatten==flatten)return;
        HideWards();shownFlatten=flatten;
        var batch=new Batch();
        foreach(var w in land.Wards.Where(w=>w.Flatten==flatten)){
            var c=w.Centre.Centre;
            double radius=w.Radius+.5;
            foreach(double y in new[]{c.Y-w.Down-.5,c.Y-.35,c.Y+w.Up+.5}){
                const string gold="#FFDB37";
                if(w.Square){
                    foreach(int s in new[]{-1,1}){
                        batch.C(gold,c.X*32,y*32,(c.Z+radius*s)*32,64*radius,2,2);
                        batch.C(gold,(c.X+radius*s)*32,y*32,c.Z*32,2,2,64*radius);
                    }
                }else for(int i=0;i<64;i++){
                    double a=i*Math.PI/32;
                    batch.C(gold,(c.X+radius*Math.Cos(a))*32,y*32,(c.Z+radius*Math.Sin(a))*32,
                        64*radius*Math.Tan(Math.PI/64)+1,2,2,0,0,90-i*360d/64);
                }
            }
        }
        boundaries.Content=batch.Build().Terrain;View.Children.Add(boundaries);
    }
}
