using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public void WheelFrame(int x,int y,int z,int radius,bool shaftX){
            // Show the full extent of the reserved site before timber is paid.
            double cx=x*32d+16,cy=y*32d+16,r=radius*32+14;
            double back=z*32d+3,front=back+(radius>1?58:26);
            void Lumber(string colour,double px,double py,double pz,double w,double h,double d,double roll=0){
                if(shaftX)C(colour,cx+pz-z*32-16,py,z*32+16+cx-px,w,h,d,0,roll,90);
                else C(colour,px,py,pz,w,h,d,0,roll);
            }
            foreach(double plane in new[]{front,back}){
                for(int i=0;i<16;i++){
                    double angle=i*Math.PI/8;
                    Lumber(i%2==0?"#BC8C53":"#84522D",cx-r*Math.Sin(angle),cy+r*Math.Cos(angle)-1,plane,
                        r*.39,2,3,i*22.5);
                }
                Lumber("#885329",cx,cy-r,plane,3,2*r,3);
                Lumber("#885329",cx,cy-1.5,plane,2*r,3,3);
            }
            Lumber("#533E29",cx,cy-3,(front+back)/2,6,6,front-back);
        }
    }

    // Reuse frozen layers. Only their pivots change during a stroke.
    sealed class MillVisual
    {
        public readonly ModelVisual3D Root=new();
        public double Degrees=>rotor.Angle;
        readonly AxisAngleRotation3D rotor=new(new(0,0,1),0),beam=new(new(1,0,0),0);
        readonly AxisAngleRotation3D rod=new(new(0,0,1),0);
        readonly ScaleTransform3D folds=new(1,1,1,0,.25,0);
        readonly AxisAngleRotation3D input=new(new(0,0,1),0);
        readonly ScaleTransform3D shoe=new(1,1,1,26d/32,0,0);
        readonly TranslateTransform3D cap=new(),pin=new(),follower=new();
        public readonly Tile Kind;
        public readonly bool Reverse;
        public readonly bool ShaftX;
        public MillVisual(Cell at,Tile kind,bool reverse,bool shaftX){
            Kind=kind;Reverse=reverse;ShaftX=shaftX;
            var pose=new Transform3DGroup();
            if(shaftX)pose.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),90),.5,.5,.5));
            if(reverse)pose.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),180),.5,.5,.5));
            pose.Children.Add(new TranslateTransform3D(at.X,at.Y,at.Z));
            Root.Transform=pose;
            void Layer(Model3D shape,Transform3D? transform=null){
                var layer=new ModelVisual3D{Content=shape};
                if(transform!=null)layer.Transform=transform;
                Root.Children.Add(layer);
            }
            var spin=new RotateTransform3D(rotor,.5,.5,.5);
            const string iron="#424956",oak="#935630",edge="#BDB8A9",brass="#E8A548";
            var shaft=new Batch();
            int radius=Valley.WheelRadius(kind);
            double length=kind==DoubleBellows?27:radius>1?64:32;
            shaft.C(oak,16,14,length/2,4,4,length);
            foreach(int z in kind==DoubleBellows?new[]{2}:new[]{2,(int)length-2}){
                shaft.C(iron,16,13,z,6,6,2);
                shaft.C(brass,16,15,z,2,2,3);
            }
            Layer(shaft.Build().Terrain,kind==TripHammer?new RotateTransform3D(input,.5,.5,.5):spin);
            if(radius>0){
                double diameter=2*radius+1,scale=diameter*16/16.28;
                // The bearing frame sits behind the rotor. Keep the paddle
                // corners inside the reserved sweep at every angle.
                Layer(stock.Value["watermill_base"],new ScaleTransform3D(diameter*.76,diameter,.32,.5,.5,0));
                var drum=new Transform3DGroup();
                drum.Children.Add(new ScaleTransform3D(scale,scale,(length-8)/17,.5,.5,15d/32));
                drum.Children.Add(new TranslateTransform3D(0,0,-7d/32));
                drum.Children.Add(spin);
                Layer(stock.Value["watermill_rotor"],drum);
            }else if(kind==Watermill){
                Layer(stock.Value["watermill_base"]);
                var turn=new Transform3DGroup();
                turn.Children.Add(new ScaleTransform3D(1.24,1.24,1,.5,.5,.5));
                turn.Children.Add(spin);Layer(stock.Value["watermill_rotor"],turn);
            }else if(kind==DoubleBellows){
                // Separate planes for leather, crank disc and connecting rod.
                var shorten=new ScaleTransform3D(1,1,.86);
                Layer(stock.Value["double_bellows_base"],shorten);
                Layer(stock.Value["double_bellows_folds"],new Transform3DGroup{Children={shorten,folds}});
                Layer(stock.Value["double_bellows_cap"],new Transform3DGroup{Children={shorten,cap}});
                var crank=new Batch();
                for(int a=0;a<180;a+=45)crank.C(iron,16,12,28,5,8,2,0,a);
                crank.C(brass,16,15,29,2,4,1);
                crank.C(edge,16,17.5,30,2,2,2);
                Layer(crank.Build().Terrain,spin);
                var link=new Batch();
                link.C(oak,16,18.5,31,2,10,1.6);
                link.C(edge,16,19,31.8,.75,9,.25);
                link.C(brass,16,17.5,31.7,2,2,.6);
                link.C(brass,16,27.5,30.75,2,2,2.5);
                Layer(link.Build().Terrain,new Transform3DGroup{Children={
                    new RotateTransform3D(rod,.5,18.5/32,31d/32),pin}});
                var cross=new Batch();cross.C(iron,16,27.5,25,2,2,10);
                Layer(cross.Build().Terrain,cap);
            }else if(kind==TripHammer){
                Layer(stock.Value["waterwheel_trip_hammer_base"]);
                Layer(stock.Value["waterwheel_trip_hammer_rotor"],new RotateTransform3D(beam,.5,27d/32,7d/32));
                // The offset cam drives a vertical follower against the side of the beam.
                var cam=new Batch();
                foreach(int cx in new[]{16,26}){
                    var pinion=new Batch();
                    for(int i=0;i<8;i++){
                        double a=i*45+(cx==16?22.5:0),r=a*Math.PI/180;
                        pinion.C(cx==16?oak:iron,cx,12,30,4,8,2,0,a);
                        pinion.C(brass,cx-4.55*Math.Sin(r),15+4.55*Math.Cos(r),30,1.6,2,2,0,a);
                    }
                    Layer(pinion.Build().Terrain,new RotateTransform3D(cx==16?input:rotor,cx/32d,.5,.5));
                }
                for(int a=0;a<180;a+=45)cam.C(iron,26,12,26,5,8,4,0,a);
                cam.C(oak,26,14,27,4,4,10);
                cam.C(brass,26,16,26,3,7,4);
                cam.C(edge,26,22,26,1.5,1.5,4);
                cam.C(edge,26,15,29,2,2,2);
                Layer(cam.Build().Terrain,new RotateTransform3D(rotor,26d/32,.5,.5));
                var lift=new Batch();
                // End the shoe at the axle centreline so the departing
                // lobe clears it on the drop. Mirror it for a reversed shaft.
                var foot=new Batch();
                foot.C("#8D929B",23,20.5,26,6,1,4);
                foot.C(iron,24,21.5,26,2,4,2);
                foot.C(brass,25,25,26,3,1.5,2);
                Layer(foot.Build().Terrain,new Transform3DGroup{Children={shoe,follower}});
                lift.C(brass,26,25,21,2,1.5,12);
                lift.C(iron,23,25,16,6,1.5,2);
                Layer(lift.Build().Terrain,follower);
            }else if(Valley.Device(kind)){
                var part=new Batch();part.Rotor(kind);
                Layer(part.Build().Terrain,kind==MechanicalArm?new RotateTransform3D(arm,.5,.5,.5):spin);
            }else if(kind!=Axle){
                var gear=new Transform3DGroup();
                gear.Children.Add(new ScaleTransform3D(1.15,1.15,1,.5,.5,.5));
                gear.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,0,1),((at.X&1)!=0?180d/14:0)),.5,.5,.5));
                gear.Children.Add(spin);
                Layer(stock.Value[StockName(kind)!],gear);
            }
        }
        readonly AxisAngleRotation3D arm=new(new(0,1,0),0);
        public void Reach(double degrees)=>arm.Angle=degrees;
        public void Turn(double turns){
            double a=turns*2*Math.PI;
            rotor.Angle=turns*360;
            if(Kind==DoubleBellows){
                double travel=Valley.Travel(turns)*5;
                folds.ScaleY=1-travel/15;
                cap.OffsetY=-travel/32;
                pin.OffsetX=-2.5*Math.Sin(a)/32;
                pin.OffsetY=2.5*(Math.Cos(a)-1)/32;
                rod.Angle=-Math.Asin(.25*Math.Sin(a))*180/Math.PI;
            }
            if(Kind==TripHammer){
                // Lift on the approaching lobe and fall after it clears the follower.
                double phase=Math.Abs(turns);
                input.Angle=turns*360;
                rotor.Angle=-Math.CopySign(phase*360+22.5,turns);
                shoe.ScaleX=Math.CopySign(1,turns);
                double lift=Valley.HammerLift(turns);
                follower.OffsetY=lift/32;
                beam.Angle=-Math.Asin(lift/9)*180/Math.PI;
            }
        }
    }
    readonly Dictionary<Cell,MillVisual> machinery=[];
    internal double? RotorDegrees(Cell at)=>machinery.GetValueOrDefault(at)?.Degrees;
    internal void ShowMills(){
        ShowRoutes();
        if(machinery.Count==0 && !land.Mechanisms.Any() && driveBelts.Count==0)return;
        bool VisibleAt(Cell at)=>shown.ContainsKey(at.Region) &&
            (camera.Position-new Point3D(at.X,at.Y,at.Z)).LengthSquared<camera.FarPlaneDistance*camera.FarPlaneDistance;
        foreach(var (at,model) in machinery.ToArray()){
            if(VisibleAt(at) && land.Block(at)==model.Kind && model.ShaftX==land.ShaftAlongX(at) &&
                (model.Kind!=DoubleBellows || model.Reverse==(land.Furnace(at)?.X<at.X)))continue;
            View.Children.Remove(model.Root);machinery.Remove(at);
        }
        foreach(var (at,tile) in land.Mechanisms){
            if(!VisibleAt(at))continue;
            if(!machinery.TryGetValue(at,out var model)){
                machinery[at]=model=new(at,tile,tile==DoubleBellows && land.Furnace(at)?.X<at.X,land.ShaftAlongX(at));
                View.Children.Insert(2,model.Root);
            }
            if(tile==MechanicalArm)model.Reach(land.ArmHeading(at));
            else model.Turn(land.ShaftTurns(at));
        }
        ShowBelts();
    }
}
