using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using Quaternion=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Only the view borrows the sword or the sparks. No inventory, attack
    // command or projectile is created and there is nothing to restore.
    Practice? practice;
    readonly Dictionary<Guid,Practice> drills=[];
    internal int Drilling=>drills.Count;
    internal bool? PractisingMagic=>practice?.Magic;
    internal Rect3D? PracticeBounds=>practice?.Body.Bounds;
    internal void BeginPractice(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,Cell direction,bool magic,double time){
        practice=new(lot,person,players,seat,direction,magic,time);
        nextResidents=0;
    }
    sealed class Practice
    {
        internal readonly Tenant Person;
        internal readonly Cell Direction;
        internal readonly bool Magic;
        internal readonly Model3DGroup Body=new();
        readonly VillageLot? home;
        readonly ExplorerState[] players=[];
        readonly int seat;
        readonly double start;
        readonly Dictionary<string,(Matrix4x4 Bind,MatrixTransform3D Pose)> joints=[];
        readonly MatrixTransform3D grip=new();
        readonly List<MatrixTransform3D> sparks=[];

        internal readonly long Gear;
        internal double Seen;
        public Practice(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,Cell direction,bool magic,double time)
            :this(person,magic){
            home=lot;this.players=players;this.seat=seat;Direction=direction;start=time;
        }
        public Practice(Tenant person,bool magic){
            Person=person;Magic=magic;Gear=NeighbourModel.Gear(person);
            var rest=Explorer.JointTransforms();
            foreach(var (id,part) in ExplorerModel.Bake(NeighbourModel.Parts(person),true,small:true)){
                if(id is "rightShoulder" or "rightElbow" or "leftShoulder" or "leftElbow" or "neck"){
                    Matrix4x4.Invert(rest[id],out var bind);
                    var pose=new MatrixTransform3D();
                    joints[id]=(bind,pose);
                    Body.Children.Add(new Model3DGroup{Transform=pose,Children={part}});
                }else Body.Children.Add(part);
            }
            if(!magic){
                Body.Children.Add(new Model3DGroup{Transform=grip,Children={Tool(Tile.IronSword).Body}});
                return;
            }
            var crystal=new Batch();
            crystal.C("!1B9CFF",0,-2,0,3,4,3,0,45);
            crystal.C("!BAFBFF",0,-3,0,1,6,1);
            crystal.C("!9261FF",0,-.5,0,6,1,1);
            var shard=new Model3DGroup();
            foreach(GeometryModel3D facet in crystal.Build().Terrain.Children){
                var paint=new MaterialGroup{Children={new DiffuseMaterial(System.Windows.Media.Brushes.Black),facet.Material}};
                shard.Children.Add(new GeometryModel3D(facet.Geometry,paint));
            }
            shard.Freeze();
            for(int i=0;i<12;i++){
                var pose=new MatrixTransform3D();
                sparks.Add(pose);
                Body.Children.Add(new Model3DGroup{Transform=pose,Children={shard}});
            }
        }
        static float Ease(float t){
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        internal bool Animate(Valley land,ExplorerState player,double now,bool survey){
            float t=(float)((now-start)/1.65);
            if(t<0 || t>=1 || player!=players[seat] || Person.Call?.Trip is not {Returning:false} ||
                survey && land.PracticeFacing(home,Person,players,seat,Direction)!=Direction)return false;
            Pose(t);
            return true;
        }
        internal void Drill(double now)=>Pose(Math.Min(1,(float)((now+(Magic?.18:0))%2.4/1.65)));
        internal void Pose(float t){
            // Lift, cut and recover. The elbow leads the blade and the other
            // arm supplies a counterweight. Both sleeves follow the same rig.
            float lift=Ease(t/.32f),cut=Ease((t-.32f)/.27f),recover=Ease((t-.68f)/.32f);
            float reach=lift-recover,stroke=cut-recover;
            var rig=Explorer.JointTransforms(new Dictionary<string,Quaternion>{
                ["rightShoulder"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,-.32f-(Magic?1.15f:.7f)*reach+(Magic?.18f:.33f)*stroke),
                ["rightElbow"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,-.68f-.14f*reach+.38f*stroke),
                ["leftShoulder"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,.32f*reach),
                ["leftElbow"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,-.44f*reach),
                ["neck"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,.17f*stroke-.08f*reach)
            });
            foreach(var (id,joint) in joints)joint.Pose.Matrix=Drawing.Matrix(joint.Bind*rig[id]);
            var hand=Vector3.Transform(Explorer.ToolGrip.At,rig[Explorer.ToolGrip.Joint]);
            if(!Magic){
                grip.Matrix=Drawing.Matrix(Matrix4x4.CreateRotationY(1.18f)*
                    Matrix4x4.CreateRotationX(.9f-.1f*reach+1.2f*stroke)*Matrix4x4.CreateTranslation(hand));
            }else{
                for(int i=0;i<sparks.Count;i++){
                    // Two streams wind from the palm towards a single bright tip.
                    float f=i/(float)(sparks.Count-1);
                    float phase=i*MathF.PI+f*5+t*8;
                    float size=Ease((t-f*.2f)/.22f)*(1-Ease((t-.6f-f*.19f)/.2f));
                    float radius=MathF.Sin(f*MathF.PI)*(.06f+.11f*stroke);
                    var point=hand+new Vector3(radius*MathF.Cos(phase),.06f+.09f*f+radius*MathF.Sin(phase),.08f+f*(.24f+.46f*stroke));
                    sparks[i].Matrix=Drawing.Matrix(Matrix4x4.CreateScale((i==sparks.Count-1?1.23f:.28f+.25f*f)*size)*
                        Matrix4x4.CreateRotationZ(phase)*Matrix4x4.CreateTranslation(point));
                }
            }
        }
    }
}
