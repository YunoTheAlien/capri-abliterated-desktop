using System.Runtime.CompilerServices;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly ConditionalWeakTable<Joint[],RestPose> rests=new();
    internal static RestPose Sitting(Joint[] rig,Species kind,bool? brace=null){
        if(rests.TryGetValue(rig,out var rest))return rest;
        rest=new(rig,kind,brace ?? (kind is Species.Fox or Species.Rabbit or Species.Squirrel or
                Species.Cerbear or Species.Prowler or Species.Panda or Species.Lynx or Species.MothMouse or
                Species.Raccoon or Species.Skunk or Species.Wolf or Species.Leopard or Species.Grizzly || IsDragon(kind)));
        rests.Add(rig,rest);
        return rest;
    }

    // Solve in bind space once per joint tree. A tail must yield to the ground
    // rather than push all four feet clear of it. Keep the upper-body animation.
    internal sealed class RestPose
    {
        readonly Joint[] rig;
        readonly Species kind;
        readonly double?[] pitch;
        readonly bool[] sweep;
        readonly double[] roll;
        readonly bool splay;
        public double Floor {get;}

        internal static IEnumerable<Point3D> Points(Model3D model,Matrix3D outer){
            var m=model.Transform.Value*outer;
            if(model is Model3DGroup group){
                foreach(var child in group.Children)
                    foreach(var v in Points(child,m))yield return v;
            }else if(model is GeometryModel3D {Geometry:MeshGeometry3D mesh})
                foreach(var p in mesh.Positions)yield return m.Transform(p);
        }

        public RestPose(Joint[] joints,Species species,bool brace){
            rig=joints;kind=species;
            pitch=new double?[rig.Length];
            sweep=new bool[rig.Length];
            roll=new double[rig.Length];
            // Coils and shells already have dedicated folded poses.
            if(species is Species.Crab or Species.GiantCrab or Species.Lamia or Species.Siren)return;
            splay=species==Species.Arachne;
            var points=rig.Select(j=>Points(j.Mesh,Matrix3D.Identity).Distinct().ToArray()).ToArray();
            double sole=points.Min(ps=>ps.Min(p=>p.Y));
            double height=points.Max(ps=>ps.Max(p=>p.Y))-sole;
            bool quadruped=rig.Any(j=>j.Name=="Sole Front L" || j.Name=="Wrist L" && rig[j.Parent].Name=="Elbow L") &&
                rig.Any(j=>j.Name=="Hind L") && species is not (Species.Raptor or Species.Tyrannosaur or Species.SailBack);
            var offsets=new Matrix3D[rig.Length];
            var body=Matrix3D.Identity;
            double incline=0;
            int[] Branch(int index){
                var result=new List<int>{index};
                for(int i=index+1;i<rig.Length;i++)
                    if(result.Contains(rig[i].Parent))result.Add(i);
                return result.ToArray();
            }
            // The parent can lean while the soles stay level. The second and
            // third rotations cancel the first at the wrist, hoof or talons.
            double footLow=0;
            double Bend(int[] chain,double angle){
                double low=double.PositiveInfinity;
                foreach(int i in chain){
                    var j=rig[i];
                    double turn=i==chain[0]?angle-incline:splay?-.56*angle:
                        j.Name.StartsWith("Shin")?-1.26*angle:
                        j.Name.StartsWith("Sole ") && rig[j.Parent].Name.StartsWith("Shin")?.26*angle:
                        j.Name.StartsWith("Knee") || j.Name.StartsWith("Elbow") || j.Name.StartsWith("Fold ")?-1.85*angle:
                        j.Name.StartsWith("Hock") || j.Name.StartsWith("Wrist")?.85*angle:
                        j.Name.StartsWith("Sole ") && rig[j.Parent].Name.StartsWith("Fold ")?.85*angle:
                        j.Name.StartsWith("Sole ")?-angle:0;
                    pitch[i]=turn;
                    var m=Matrix3D.Identity;
                    if(turn!=0)m.RotateAt(new(splay?new(0,0,1):new(1,0,0),turn),j.Pivot);
                    m*=i==chain[0]?body:offsets[j.Parent];
                    offsets[i]=m;
                    footLow=double.PositiveInfinity;
                    foreach(var v in points[i])footLow=Math.Min(footLow,v.X*m.M12+v.Y*m.M22+v.Z*m.M32+m.OffsetY);
                    low=Math.Min(low,footLow);
                }
                return low;
            }
            var supports=new List<(int[] Chain,double Angle,double High)>();
            var tails=new List<int>();
            var wings=new List<int>();
            for(int i=0;i<rig.Length;i++){
                string name=rig[i].Name;
                if(species is Species.PlateBack or Species.ThreeHorn or Species.ClubTail &&
                    name is "Neck" or "Head" or "Jaw")pitch[i]=0;
                if(name=="Tail" || name.StartsWith("Plume ") && rig[i].Parent==0)tails.Add(i);
                if(name is "Wing L" or "Wing R")wings.Add(i);
                if(name is not ("Hind L" or "Hind R" or "Front L" or "Front R" or "Mid L" or "Mid R") &&
                    !(splay && name is "Inner L" or "Inner R" or "Outer L" or "Outer R"))continue;
                var chain=Branch(i);
                if(chain.Min(k=>points[k].Min(v=>v.Y))>sole+height*.05){
                    // Short forelimbs on bipeds are arms.
                    foreach(var part in chain)pitch[part]=0;
                    continue;
                }
                bool rear=name.StartsWith("Hind");
                bool upright=species is Species.Harpy or Species.Wolfkin;
                double limit=splay?(name.EndsWith(" L")?-18:18):upright?-129:
                    quadruped?(rear?-82:82):rear?-63:chain.Length>1?54:-48;
                double best=0,highest=Bend(chain,0);
                // A folded knee may be lower than the toes. Stop before it
                // starts to act as a prop, even if the hip has more travel.
                int count=quadruped || upright?36:12;
                for(int n=1;n<=count;n++){
                    double sample=limit*n/count;
                    double y=Bend(chain,sample);
                    if(y>highest && footLow-y<height*.0001){highest=y;best=sample;}
                }
                supports.Add((chain,best,highest));
            }
            if(supports.Count==0){Array.Clear(pitch);return;}
            var moving=supports.SelectMany(c=>c.Chain).ToHashSet();
            foreach(int root in tails.Concat(wings))moving.UnionWith(Branch(root));
            var framePoints=points.Where((_,i)=>!moving.Contains(i)).SelectMany(p=>p).ToArray();
            // Wings and tails cannot set the hip height. Sit on the pelvis,
            // or on the lowest attainable combination of belly and feet.
            double FloorAt(double lean){
                body=Matrix3D.Identity;
                if(lean!=0)body.RotateAt(new(new(1,0,0),lean),rig[0].Pivot);
                double level=sole+height*(quadruped || species is Species.Harpy or Species.Wolfkin?.45:.19);
                foreach(var leg in supports){
                    var origin=rig[leg.Chain[0]].Pivot;
                    level=Math.Min(level,leg.High+body.Transform(origin).Y-origin.Y);
                }
                foreach(var v in framePoints)level=Math.Min(level,body.Transform(v).Y-.005*height);
                return level;
            }
            // Alert animals sit back on their haunches. Find the pitch at
            // which the front feet can stand directly beneath the shoulders.
            if(quadruped && brace){
                var front=rig.First(j=>j.Name=="Front L").Pivot;
                double lo=-39,hi=0;
                for(int n=0;n<14;n++){
                    double angle=(lo+hi)*.5;
                    double level=FloorAt(angle);
                    if(sole+body.Transform(front).Y-front.Y>level)lo=angle;
                    else hi=angle;
                }
                incline=hi;
            }
            if(rig[0].Name=="Spine")pitch[0]=incline;
            Floor=Math.Max(sole,FloorAt(incline));
            void Fit(int[] chain,double a,double b,double target){
                for(int n=0;n<15;n++){
                    double trial=(a+b)/2;
                    if(Bend(chain,trial)<target)a=trial;
                    else b=trial;
                }
                Bend(chain,b);
            }
            foreach(var (chain,angle,_) in supports){
                if(Math.Abs(Bend(chain,0)-Floor)<height*.0001)continue;
                Fit(chain,0,angle,Floor);
            }
            foreach(int tail in tails){
                var chain=Branch(tail);
                var reach=chain.SelectMany(i=>points[i]).Min(v=>v.Z)-rig[tail].Pivot.Z;
                double loose=JointMotion.RestPitch(new("Tail",new(0,0,(float)reach),28,.25f));
                double target=Floor+height*(species==Species.Harpy?.045:.012);
                if(Bend(chain,loose)<target)Fit(chain,loose,65,target);
                sweep[tail]=incline==0;
            }
            // Lift the whole folded wing, including wrist and membrane, just
            // enough to leave the idle three-degree flutter above the floor.
            // Harpies have an arm and a separate feather fan. They fold at
            // the wrist while sitting, instead of lifting an outstretched wing.
            if(species==Species.Harpy)return;
            foreach(int root in wings){
                var joint=rig[root];
                var verts=Branch(root).SelectMany(i=>points[i]).ToArray();
                int side=joint.Name.EndsWith(" L")?-1:1;
                bool Clear(double lift){
                    var m=Matrix3D.Identity;
                    m.RotateAt(new(new(0,0,1),side*lift),joint.Pivot);
                    m*=body;
                    return verts.All(p=>m.Transform(p).Y>=Floor+height*.012);
                }
                for(int lift=0;lift<=60;lift+=2){
                    if(!Clear(lift-3) || !Clear(lift+3))continue;
                    roll[root]=side*lift;
                    pitch[root]=null;
                    break;
                }
            }
        }

        public (double Pitch,double Yaw,double Roll) Turn(int i,double phase){
            if(kind==Species.Harpy){
                // Bring the wrists forward to the knees. Sweep the primaries
                // back alongside the hips. Mirror Y and Z, keeping pitch shared.
                double side=rig[i].Name.EndsWith(" L")?-1:1;
                if(rig[i].Name is "Wing L" or "Wing R")
                    return (5,side*(-68+.8*Math.Sin(phase*Math.Tau)),side*-8);
                if(rig[i].Name is "Wrist L" or "Wrist R")return (7.3,side*153.1,side*-1.2);
            }
            // Low grazers can look around without dipping their snouts below the floor.
            if(rig[i].Name=="Neck" && kind is Species.Fox or Species.Otter or >=Species.Raccoon and <=Species.Elephant
                or Species.Alligator or Species.Monitor or >=Species.Boar and <=Species.Mammoth)return (0,0,0);
            if(kind is Species.PlateBack or Species.ThreeHorn or Species.ClubTail && rig[i].Name=="Head")
                return (0,4*Math.Sin(phase*Math.Tau),0);
            if(pitch[i] is double angle){
                double yaw=sweep[i]?5*Math.Sin(phase*Math.Tau-i*.56):0;
                return splay?(0,0,angle):(angle,yaw,0);
            }
            var turn=CreatureMotion.Turn(kind,CreatureMove.Sit,rig[i].Name,i,phase);
            return (turn.Pitch,turn.Yaw,turn.Roll+roll[i]);
        }
    }
}
