using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly ModelVisual3D villagers=new();
    double nextResidents;
    internal void ShowNeighbours(ExplorerState player,double time){
        if(time<nextResidents)return;
        nextResidents=time+.25;
        if(!fauna.Children.Contains(villagers))fauna.Children.Add(villagers);
        villagers.Children.Clear();
        void Draw(Tenant person,Cell cell,double angle){
            if(villagers.Children.Count>=16 || System.Numerics.Vector3.DistanceSquared(player.Feet,cell.Centre)>32*32 ||
               land.Warded(cell,2,person.Look+1) || Valley.Solid(land.Block(cell)) ||
               Valley.Solid(land.Block(cell+new Cell(0,1,0))) || !Valley.Solid(land.Block(cell+new Cell(0,-1,0))))return;
            var pose=Matrix3D.Identity;
            pose.Rotate(new Quaternion(new Vector3D(0,1,0),angle));
            pose.Translate(new Vector3D(cell.X+.5,cell.Y,cell.Z+.5));
            villagers.Children.Add(new ModelVisual3D{Content=NeighbourModel.Mesh(person,true),Transform=new MatrixTransform3D(pose)});
        }
        foreach(var lot in land.Lots){
            if(villagers.Children.Count>=16)break;
            foreach(var person in lot.Staff){
                double facing=person.Call!=null || lot.WorkTime<3000?0:180;
                if(land.Visiting(lot,person) is {Together:>=0 and <=12} v)facing=v.West==person.Identity?90:-90;
                Draw(person,land.WorkerAt(lot,person),facing);
            }
        }
        foreach(var town in land.Villages)
            if(town.Arrival is {} guest && town.Manager!=null && villagers.Children.Count<16)Draw(guest,town.Centre+new Cell(0,0,1),0);
    }
    sealed partial class Batch
    {
        public void VillageArt(Tile kind,int x,int y,int z){
            const string oak="#6A3825",edge="#AB6940",honey="#F5C96B",cream="#F7E5BC",teal="#216371",iron="#333043";
            void B(string colour,double a,double b,double c,double w,double h,double d,double roll=0)=>
                C(colour,x*32d+16+a,y*32d+b,z*32d+16+c,w,h,d,0,roll);
            if(kind is Letterbox or VillageSign){
                B(oak,0,0,0,6,23,6);B(edge,0,0,0,10,4,10);B(honey,0,12,0,7,2,7);
                if(kind==Letterbox){
                    B(teal,0,15,0,17,12,22);B(iron,0,18,11,12,2,1);B(cream,0,22,11,8,2,1);
                    B(edge,0,27,0,20,2,25);B(honey,0,29,0,14,2,25);B(honey,0,15,0,18,2,23);
                    B(iron,10,19,3,2,13,2);B("#D94229",10,28,5,2,5,8);
                }else{
                    B(oak,0,14,0,30,17,4);B(edge,0,16,0,27,13,5);
                    B(honey,0,26,0,12,1.5,6);
                    for(int i=0;i<3;i++)B(cream,0,18+i*2.5,0,18-i*3,1,6);
                    foreach(int s in new[]{-1,1})B(honey,s*12,20,0,1.5,2,6);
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
    internal void HideWards(){
        if(boundaries.Content==null)return;
        View.Children.Remove(boundaries);boundaries.Content=null;
    }
    internal void ShowWards(ExplorerState player){
        if(player.Held()!=Ward || !land.Wards.Any()){HideWards();return;}
        if(boundaries.Content!=null)return;
        var batch=new Batch();
        foreach(var w in land.Wards){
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
