using System.Numerics;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // The same meshes are used by the hammer and the yard. Local +Z faces
    // the public side of the counter. The track runs along local X.
    enum BayPiece { Platform,Turntable,Jib,Winch,Cables,Grab,Jaw,Bundle,Rock,Mount,Chute,Sample }
    sealed partial class Batch
    {
        public void Bay(BayPiece piece){
            const string blue="#334854",shadow="#202C36",edge="#66818B",mid="#465E6A",
                yellow="#E89A24",gold="#FFC24B",ochre="#A45818",pale="#E2D5A1";
            if(piece==BayPiece.Sample){
                for(int x=-1;x<=0;x++)for(int z=x<0?3:0;z<=3;z++){
                    for(int f=0;f<6;f++)Quad(Face(Tile.Flagstone,f),f,x,0,z);
                    if(z==3)Prop(Tile.Chest,x,1,z);
                }
                return;
            }
            if(piece==BayPiece.Mount){
                Panel(shadow,0,160,0,36,5,36,3);
                Panel(blue,0,165,0,28,16,28,4);
                for(int i=0;i<3;i++)Panel(i==1?yellow:mid,0,166+6*i,0,31,3,31,5);
                Panel(shadow,0,181,0,34,6,34,5);
                Panel(edge,0,184,0,27,3,27,7);return;
            }
            if(piece==BayPiece.Chute){
                Panel(blue,0,-22,0,25,26,23,2,11,8,open:true);
                Panel(shadow,0,4,0,43,-26,35,2,-11,-8,open:true);
                Panel(yellow,0,2,0,49,4,41,2,open:true);
                Panel(mid,0,-34,0,24,12,24,3);
                for(int s=-1;s<=1;s+=2)C(ochre,12*s,-26,-16,4,6,34);
                return;
            }
            if(piece==BayPiece.Platform){
                // The two fitted chests occupy X -48..16, Y -16..9 and Z 82..111.
                // Keep the open sill in front and the posts outside that envelope.
                C(shadow,-16,-16,95,78,2,36);
                for(int k=0;k<8;k++)C(k%3==0?grain:oak,-16,-14,81+k*4,64,1.5,3.8);
                C(blue,-16,-16,113,64,4,3);
                foreach(int s in new[]{-1,1}){
                    double x=-16+s*36;
                    // Inset side skin, vents on its outer face and a separate
                    // front jamb. The vents no longer pass through the casing.
                    C(blue,x,-14,93,6,40,34);
                    C(mid,x+s*3.25,-12,93,.5,36,31);
                    for(int j=0;j<4;j++)C(shadow,x+s*3.875,-7+j*8,93,.75,2,23);
                    C(shadow,x,-16,112.5,7,10,5);
                    C(yellow,x,-6,112,5.5,29,4);
                    C(nickel,x,-12,115.375,2,2,.75);
                    for(int y=2;y<=14;y+=12)C(nickel,x,y,114.375,2,2,.75);
                    C(blue,x,23,112.5,7,3,5);
                    // Mount the light on the front of the roof beam.
                    C(lamp,x,26.5,116.75,5,2,1.5);
                }
                C(shadow,-16,26,94,81,4,44);
                C(ochre,-16,30,94,84,2,45);
                C(yellow,-16,30,117.5,85,2,2);
                for(int i=0;i<14;i++)C(i%2==0?brick:rust,-55+i*6,32,94,5.9,2,45);
                // Different pictograms for bulk freight and fuel.
                C(shadow,-16,15,110,65,11,3);
                for(int i=0;i<3;i++)C(pale,-37+i*5,17,112,3.5,6,1);
                C(amber,0,17,112,7,4,1);C(gold,1,21,112,3,3,1);C(lamp,0,17,113,3,3,1);
                // Ribbed receiving hopper and throat above the cargo slot.
                C(shadow,-31,34,96,24,9,24);
                for(int i=0;i<3;i++)C(mid,-31,35+i*3,96,26,1.5,26);
                Panel(blue,-31,42,96,23,26,22,2,12,8,open:true);
                Panel(shadow,-31,68,96,42,-25,34,2,-12,-8,open:true);
                Panel(yellow,-31,66,96,49,4,40,2,open:true);
                C(tar,-31,42,96,20,2,18);
                for(int s=-1;s<=1;s+=2){
                    for(int i=-1;i<=1;i++)C(edge,-31+i*11,43,96+s*15,2,24,2,17*s);
                    C(mid,-31+s*17,43,96,2,24,3,0,-24*s);
                }
                // Metered fuel tank and two metal retaining bands.
                Panel(blue,4,34,96,17,19,23,3);
                for(int y=37;y<54;y+=11)Panel(edge,4,y,96,18,3,24,3);
                C(tar,4,53,96,11,3,16);C(amber,4,55,96,8,2,12);
                C(shadow,4,38,109,8,10,2);C("!6AD3B8",4,40,110,4,6,1);
                // Four lattice legs, bolted feet and an access ladder.
                Panel(shadow,0,-16,64,30,7,29,3);
                Panel(yellow,0,-9,64,28,5,27,3);
                for(int s=-1;s<=1;s+=2){
                    for(int t=-1;t<=1;t+=2){
                        C(blue,9*s,-4,64+9*t,5,181,5);
                        C(edge,11*s,-2,64+11*t,1.6,179,1.6);
                    }
                    for(int j=0;j<6;j++){
                        int angle=j%2==0?32:-32;
                        C(mid,0,-5+j*30,64+9*s,3,34,3,0,angle);
                        C(mid,9*s,-5+j*30,64,3,34,3,angle);
                    }
                }
                for(int j=0;j<7;j++)Panel(j==0 || j==6?yellow:blue,0,-4+j*30,64,26,4,26,2);
                for(int s=-1;s<=1;s+=2)C(yellow,14,0,64+s*5,2,177,2);
                for(int j=0;j<22;j++)C(nickel,14,3+j*8,64,1.5,1.5,8);
                Panel(shadow,0,178,64,32,6,32,6);
                Panel(edge,0,184,64,27,3,27,7);
                return;
            }
            // The rotating parts are relative to the mast axis.
            if(piece==BayPiece.Turntable){
                Panel(ochre,0,187,0,30,5,30,7);
                Panel(yellow,0,192,0,35,9,34,5);
                C(blue,-17,186,0,20,22,28);
                for(int j=0;j<4;j++)C(j==3?yellow:mid,-19,187+j*5,0,20,4,30);
                for(int s=-1;s<=1;s+=2){
                    C(yellow,0,198,s*9,8,36,5);
                    Drum(iron,0,232,s*10,6,6);
                    Drum(gold,0,232,s*14,2,3);
                    C(blue,-10,200,s*9,4,35,4,0,-33);
                }
                C(shadow,0,235,0,14,3,26);
                C("!FF9933",0,238,0,5,6,5);
                return;
            }
            if(piece==BayPiece.Jib){
                // Size the stationary girder once for this berth. The
                // trolley runs on the underside of its two steel rails.
                C(ochre,16,194,0,32,4,14);
                C(gold,16,211,0,32,3,16);
                for(int s=-1;s<=1;s+=2){
                    C(yellow,16,197,s*7,32,3,3);
                    // Wheel treads bottom at 193. Seat them on the rail top.
                    C(nickel,16,191,s*8,32,2,4);
                    C(ochre,16,193,s*6.5,32,4,2);
                    for(int j=0;j<8;j++)C(yellow,2+4*j,199,s*6,1.25,13,2,0,j%2==0?18:-18);
                    C(iron,16,205,s*6,1.2,37,1.4,0,60);
                }
                return;
            }
            if(piece==BayPiece.Winch){
                C(blue,0,180,0,28,11,23);
                for(int s=-1;s<=1;s+=2){
                    C(yellow,0,183,s*12,30,14,3);
                    for(int axle=-9;axle<=9;axle+=18){
                        Drum(shadow,axle,198,s*10,5,5);
                        Drum(nickel,axle,198,s*14,3,3);
                    }
                    C(ochre,0,188,s*13,27,10,2);
                    Drum(shadow,0,187,s*14,6,3);
                    Drum(gold,0,187,s*16,3,2);
                }
                C(lamp,10,178,0,5,3,10);return;
            }
            if(piece==BayPiece.Cables){
                for(int s=-1;s<=1;s+=2)C(soot,0,0,s*8,1.4,32,1.4);
                return;
            }
            if(piece==BayPiece.Grab){
                C(blue,0,18,0,11,9,21);
                for(int s=-1;s<=1;s+=2){
                    // One common hinge pin instead of two intersecting caps per side.
                    Drum(nickel,0,8,s*11,2,3);
                    Drum(shadow,0,23,s*10,5,3);
                    Drum(gold,0,23,s*12,2.5,2);
                }
                C(iron,0,8,0,5,11,6);C(yellow,0,8,0,9,6,15);
                return;
            }
            if(piece==BayPiece.Rock){
                Panel("#726D62",0,-16,0,18,13,17,4);
                Panel("#9C9583",-3,-9,2,13,8,12,3);
                C("#565757",3,-20,-2,10,7,11,0,-18);return;
            }
            if(piece==BayPiece.Bundle){
                C(oak,0,-13,0,16,15,15);
                for(int s=-1;s<=1;s+=2)C(nickel,s*5,-13,0,2,15.5,15.5);
                return;
            }
            // One half of the grab, hinged at its upper pin.
            C(ochre,7.5,-20,0,13.5,4,22,0,16);
            C(yellow,13,-15,0,4,11,22,0,12);
            for(int s=-1;s<=1;s+=2){
                C(yellow,8,-13,s*10,4,16,3,0,54);
                C(ochre,3.75,-12,s*8,3,12,2,0,20);
                C(blue,7,-15,s*8,3,10,2,0,-24);
            }
            for(int j=-2;j<=2;j++)C(edge,3.5,-23,j*4,5,5,3,0,25);
        }
    }

    internal const double ParkHeight=4.25;
    internal sealed class LoadingBay
    {
        static readonly Dictionary<BayPiece,Model3D> meshes=[];
        static Model3D Part(BayPiece part){
            if(meshes.TryGetValue(part,out var model))return model;
            var b=new Batch();b.Bay(part);
            return meshes[part]=b.Build().Terrain;
        }
        readonly Model3DGroup model=new();
        public readonly ModelVisual3D Root=new();
        readonly MatrixTransform3D turn=new(),jib=new(),winch=new(),ropes=new(),grab=new(),bundle=new(),left=new(),right=new();
        internal Rect3D JawBounds=>left.TransformBounds(Part(BayPiece.Jaw).Bounds);
        internal double ArmLength=>Math.Sqrt(jib.Matrix.M11*jib.Matrix.M11+jib.Matrix.M13*jib.Matrix.M13);
        internal double TrolleyDistance=>Math.Sqrt(Math.Pow(winch.Matrix.OffsetX,2)+Math.Pow(winch.Matrix.OffsetZ-2,2));
        public LoadingBay(bool quarry=false){
            void Add(BayPiece piece,Transform3D pose)=>model.Children.Add(new Model3DGroup{
                Children={Part(piece)},Transform=pose});
            if(quarry){
                Add(BayPiece.Mount,new TranslateTransform3D(0,0,2));
                Add(BayPiece.Chute,new TranslateTransform3D(0,2.4,3.4));
            }else model.Children.Add(Part(BayPiece.Platform));
            Add(BayPiece.Turntable,turn);Add(BayPiece.Jib,jib);Add(BayPiece.Winch,winch);
            Add(BayPiece.Cables,ropes);Add(BayPiece.Grab,grab);
            Add(quarry?BayPiece.Rock:BayPiece.Bundle,bundle);Add(BayPiece.Jaw,left);Add(BayPiece.Jaw,right);
            Root.Content=model;
        }
        public static Viewport3D Preview(int size){
            var bay=new LoadingBay();
            bay.model.Children.Add(new Model3DGroup{Children={Part(BayPiece.Sample)},Transform=new TranslateTransform3D(-.5,-1.5,-.5)});
            bay.Pose(2.1,-2,3.75,24,4.25);
            return Framed(bay.model,size,new(5,2,9),.98);
        }
        internal void Pose(double x,double z,double height,double open,double span,double? freight=null){
            double yaw=Math.Atan2(-z,x)*180/Math.PI,reach=Math.Sqrt(x*x+z*z);
            void Place(MatrixTransform3D pose,double at=0,double y=0,double length=1,double rise=1,double roll=0,bool reverse=false){
                var m=Matrix3D.Identity;
                m.Scale(new(length,rise,1));
                if(reverse)m.Rotate(new(new(0,1,0),180));
                if(roll!=0)m.Rotate(new(new(0,0,1),roll));
                m.Translate(new(at,y,0));
                m.Rotate(new(new(0,1,0),yaw));
                m.Translate(new(0,0,2));
                if(pose.Matrix!=m)pose.Matrix=m;
            }
            Place(turn);Place(jib,length:span);Place(winch,reach);
            double hook=height+23/32d;
            Place(ropes,reach,hook,rise:5.65-hook);
            Place(grab,reach,height);
            if(freight is double y)Place(bundle,reach,y);
            else if(bundle.Matrix.M22!=0)bundle.Matrix=new Matrix3D{M44=1};
            Place(left,reach,height+8/32d,roll:-open,reverse:true);
            Place(right,reach,height+8/32d,roll:open);
        }
        static double Ease(double v){
            v=Math.Clamp(v,0,1);
            return v*v*(3-2*v);
        }
        public void Quarry(VillageLot lot,Cell mount){
            // The larger yards reach back into their stepped stone beds.
            // The lodge and entrance use the clear outside of the front beam.
            bool yard=mount.Z<lot.Front.Z;
            var p=mount.Centre;
            var frame=Matrix3D.Identity;
            if(yard)frame.Rotate(new(new(0,1,0),180));
            frame.Translate(new(p.X,p.Y-4.5,p.Z+(yard?2:-2)));
            if(Root.Transform.Value!=frame)Root.Transform=new MatrixTransform3D(frame);
            double t=lot.CraneWorking?lot.WorkTime/6000d:0;
            double draw=Ease((t-.27)/.19)-Ease((t-.67)/.20);
            double lower=Ease(t/.12)-Ease((t-.15)/.12);
            double release=Ease((t-.46)/.07)-Ease((t-.60)/.07);
            double closed=Ease((t-.10)/.05)-Ease((t-.53)/.07);
            // Stop the teeth at the top of the stepped stone bed.
            double bed=lot.Parcel.Design switch{
                VillagePlan.District+8=>3,
                VillagePlan.Colony+6=>2,
                _=>1
            };
            double height=4.45-lower*(mount.Y-lot.Front.Y-bed-.32)-release*1.15;
            double x=yard?0:4.1*(1-draw),z=yard?5.1-3.7*draw:1.4;
            double? load=t>=.13 && t<.60?height-1.15*Ease((t-.53)/.07):null;
            Pose(x,z,height,25*(1-closed),yard?5.85:5.1,load);
        }
        public void Update(Valley land,Valley.FreightStop stop){
            var dock=Valley.Dock(stop.At);
            var outside=stop.Fuel.Centre-dock;
            var normal=Vector3.Normalize(outside);
            var along=new Vector3(normal.Z,0,-normal.X);
            var basis=Matrix3D.Identity;
            basis.Rotate(new(new(0,1,0),Math.Atan2(normal.X,normal.Z)*180/Math.PI));
            basis.Translate(new(dock.X,dock.Y,dock.Z));
            if(Root.Transform.Value!=basis)Root.Transform=new MatrixTransform3D(basis);
            var cycle=land.Handling(stop.At);
            var line=cycle?.Line??land.Outbound(stop.At)??land.Routes.FirstOrDefault(r=>r.Rail && r.To==stop.At);
            bool loading=cycle?.Loading??line?.From==stop.At;
            double x=2.1,z=-2;
            if(line!=null){
                // Wagon centre trails the train centre by 2.9 blocks, so the
                // delivery end needs a longer reach than the loading end.
                float at=loading?line.HalfLength:line.Length-line.HalfLength;
                var target=line.Along(Math.Clamp(at-(line.Heavy?Valley.Route.WagonOffset:0),0,line.Length))-dock;
                x=Vector3.Dot(target,along);z=Vector3.Dot(target,normal)-2;
            }
            double pickup=line is {Heavy:false}?1.65:3.10;
            double travel=Math.Sqrt(x*x+z*z);
            double span=Math.Max(4.25,travel+.75);
            if(cycle is not {} work){Pose(x,z,ParkHeight,25,span);return;}
            double t=(land.FreightTime-work.Started)/4800d;
            // Hoist, run the trolley in along the beam, then slew over the chute.
            // Swing away from neighbouring lines on the far side of the train.
            double phase=Math.Min(1,Math.Min(t,1-t)*2.25);
            double lift=Ease(phase/.16)-Ease((phase-.84)/.16);
            double swing=Ease((phase-.55)/.29);
            double angle=Math.Atan2(z,x),tip=Math.Atan2(1,-31/32d);
            double turnAngle=Math.IEEERemainder(tip-angle,2*Math.PI);
            if(x>0 && z<0 && turnAngle<0)turnAngle+=2*Math.PI;
            double yaw=angle+turnAngle*swing;
            double reach=travel+(Math.Sqrt(1+31*31/1024d)-travel)*Ease((phase-.16)/.39);
            double height=pickup+(ParkHeight-pickup)*Ease(t/.08);
            height+=(3.04-height)*swing;
            height+=(4.67-height)*lift;
            // The train departs as stock changes hands. Release its load
            // immediately at origin. At destination carry it to the hopper.
            double release=loading?t/.07:(t-.445)/.10;
            double closed=1-Ease(release);
            double? freight=release<1?height-1.09*Math.Pow(Math.Clamp(release,0,1),2):null;
            Pose(reach*Math.Cos(yaw),reach*Math.Sin(yaw),height,25*(1-closed),span,freight);
        }
    }

    readonly Dictionary<Cell,LoadingBay> loadingBays=[];
    readonly Dictionary<VillageLot,LoadingBay> quarryCranes=[];
    void ShowQuarryCranes(){
        if(land.Lots.Count==0 && quarryCranes.Count==0)return;
        bool Mounted(VillageLot lot)=>lot.CraneMount is Cell at && shown.ContainsKey(at.Region) &&
            land.Block(at)!=Tile.Air;
        foreach(var (lot,bay) in quarryCranes.ToArray()){
            if(land.Lots.Contains(lot) && Mounted(lot))continue;
            View.Children.Remove(bay.Root);quarryCranes.Remove(lot);
        }
        foreach(var lot in land.Lots){
            if(!Mounted(lot))continue;
            if(!quarryCranes.TryGetValue(lot,out var bay)){
                quarryCranes.Add(lot,bay=new(true));View.Children.Insert(2,bay.Root);
            }
            bay.Quarry(lot,lot.CraneMount!.Value);
        }
    }
    void ShowLoadingBays(){
        if(loadingBays.Count==0 && !land.FreightStops.Any())return;
        bool Visible(Cell at)=>shown.ContainsKey(at.Region) &&
            (camera.Position-new Point3D(at.X,at.Y,at.Z)).LengthSquared<camera.FarPlaneDistance*camera.FarPlaneDistance;
        foreach(var (at,bay) in loadingBays.ToArray()){
            if(land.StopAt(at)?.At==at && Visible(at))continue;
            View.Children.Remove(bay.Root);loadingBays.Remove(at);
        }
        foreach(var at in land.FreightStops){
            if(!Visible(at))continue;
            if(!loadingBays.TryGetValue(at,out var bay)){
                loadingBays.Add(at,bay=new());View.Children.Insert(2,bay.Root);
            }
            bay.Update(land,land.StopAt(at)!);
        }
    }
}
