using System.Runtime.CompilerServices;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly ConditionalWeakTable<Joint[],FallPose> landings=new();
    internal static FallPose Landing(Joint[] rig,Species kind){
        if(landings.TryGetValue(rig,out var pose))return pose;
        pose=new(rig,kind);
        landings.Add(rig,pose);
        return pose;
    }

    // Fit a limb to the torso's resting plane once per rig. Fit the actual
    // mesh, including alternate feet, horns, plate armour and folded feathers.
    internal sealed class FallPose
    {
        readonly Joint[] rig;
        readonly Species kind;
        readonly (double X,double Y,double Z)[] correction;
        internal readonly Point3D[][] Points;
        internal readonly bool[] Loose;
        internal FallPose(Joint[] joints,Species species){
            rig=joints;kind=species;
            correction=new (double,double,double)[rig.Length];
            Points=rig.Select(j=>RestPose.Points(j.Mesh,Matrix3D.Identity).Distinct().ToArray()).ToArray();
            Loose=new bool[rig.Length];
            double size=Points.Max(v=>v.Max(p=>p.Y))-Points.Min(v=>v.Min(p=>p.Y));
            var end=rig.Select((j,i)=>CreatureFall.Turn(kind,j.Name,i,1)).ToArray();
            var offsets=new Matrix3D[rig.Length];
            double Low(int i){
                var j=rig[i];
                var m=JointMatrix(j,end[i]);
                if(j.Parent>=0)m*=offsets[j.Parent];
                offsets[i]=m;
                double low=double.PositiveInfinity;
                foreach(var v in Points[i])low=Math.Min(low,v.X*m.M12+v.Y*m.M22+v.Z*m.M32+m.OffsetY);
                return low;
            }
            double plane=Low(0);
            for(int i=1;i<rig.Length;i++){
                var j=rig[i];
                Loose[i]=j.Parent>=0 && Loose[j.Parent] || j.Name is "Wing L" or "Wing R" ||
                    kind!=Species.Siren && (j.Name.StartsWith("Tail",StringComparison.Ordinal) || j.Name.StartsWith("Plume",StringComparison.Ordinal));
                double low=Low(i);
                if(j.Name is "Carapace" or "Barrel" or "Pelvis" || j.Name.StartsWith("Coil",StringComparison.Ordinal))
                    plane=Math.Min(plane,low);
            }

            for(int i=1;i<rig.Length;i++){
                var j=rig[i];
                // The rider's head rests against the chest. Only the barrel
                // and folded legs can reach the ground from this stance.
                if(kind==Species.Centaur && j.Name=="Head")continue;
                if(j.Parent!=0 || j.Name is "Barrel" or "Carapace" or "Pelvis" ||
                    j.Name.StartsWith("Coil",StringComparison.Ordinal) || j.Name.StartsWith("Chest",StringComparison.Ordinal))continue;
                var branch=new List<int>{i};
                for(int b=i+1;b<rig.Length;b++)if(branch.Contains(rig[b].Parent))branch.Add(b);
                double Gap(){
                    double low=double.PositiveInfinity;
                    foreach(int b in branch)low=Math.Min(low,Low(b));
                    return (low-plane)/size;
                }
                double gap=Gap();
                if(Math.Abs(gap)<.012)continue;
                var initial=end[i];
                // Small changes first. Penalise penetration more than a gap
                // so a decorative part never becomes a prop under the hips.
                double Cost(double g,double bend)=>Math.Abs(g)*(g<0?2:1)+bend*.00038;
                double best=Cost(gap,0);
                int limit=Loose[i]?70:j.Name is "Neck" or "Head"?32:42;
                for(int pass=0;pass<2;pass++){
                    var (x,y,z)=correction[i];
                    int step=pass==0?6:1;
                    for(int n=step;n<=(pass==0?limit:5);n+=step){
                        Try(x+n,y,z);Try(x-n,y,z);
                        Try(x,y+n,z);Try(x,y-n,z);
                        Try(x,y,z+n);Try(x,y,z-n);
                    }
                }
                var c=correction[i];
                end[i]=(initial.Pitch+c.X,initial.Yaw+c.Y,initial.Roll+c.Z);
                Gap();

                void Try(double x,double y,double z){
                    double bend=Math.Abs(x)+Math.Abs(y)+Math.Abs(z);
                    if(bend>limit)return;
                    end[i]=(initial.Pitch+x,initial.Yaw+y,initial.Roll+z);
                    double score=Cost(Gap(),bend);
                    if(score<best){best=score;correction[i]=(x,y,z);}
                }
            }
        }
        internal (double Pitch,double Yaw,double Roll) Turn(int i,double phase){
            var p=CreatureFall.Turn(kind,rig[i].Name,i,phase);
            var c=correction[i];
            double mix=Math.Clamp((phase-.21)/.43,0,1);
            mix*=mix*(3-2*mix);
            return (p.Pitch+c.X*mix,p.Yaw+c.Y*mix,p.Roll+c.Z*mix);
        }
    }
}
