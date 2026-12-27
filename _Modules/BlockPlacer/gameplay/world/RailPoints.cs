using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // A physical exit is independent of the posted direction for scheduled traffic.
    internal readonly record struct RailExit(Route Line,float At,int Facing){
        internal Vector3 Point=>Line.Along(At);
        internal Vector3 Ahead=>Line.Axis(At)*Facing;
        internal Vector3 Look(float distance)=>Line.Along(At+Facing*distance)-Point;
    }
    static float RightOf(Vector3 heading,Vector3 arm)=>heading.X*arm.Z-heading.Z*arm.X;

    // Coincident track samples aren't enough. Require an end dock or a deliberate
    // tangent guide, so a diamond crossing doesn't turn into a switch.
    IEnumerable<(int Sample,Route Other,int Index)> Joins(Route line){
        for(int i=0;i<=line.Last;i++){
            var p=line.Path[i];
            if(!railGrid.TryGetValue(Bin(p),out var bin))continue;
            foreach(var (other,j) in bin){
                if(other==line || other.Heavy!=line.Heavy || Vector3.DistanceSquared(other.Path[j],p)>.0001f)continue;
                if(i==0 || i==line.Last){
                    if(j==0 || j==other.Last)yield return (i,other,j);
                }else if(j!=0 && j!=other.Last && (line.SnapAt(i) || other.SnapAt(j)) &&
                    other.From!=line.From && other.To!=line.To &&
                    Math.Abs(Vector3.Dot(line.Axis(line.DistanceAt(i)),other.Axis(other.DistanceAt(j))))>.9986f)
                    yield return (i,other,j);
            }
        }
    }

    readonly Dictionary<Route,SortedDictionary<float,List<RailExit>>> physicalPoints=[];
    SortedDictionary<float,List<RailExit>> Points(Route line){
        if(physicalPoints.TryGetValue(line,out var known))return known;
        SortedDictionary<float,List<RailExit>> found=[];
        foreach(var group in Joins(line).GroupBy(t=>t.Sample)){
            var arms=new List<RailExit>();
            void Add(Route r,int i){
                if(i<r.Last)arms.Add(new(r,r.DistanceAt(i),1));
                if(i>0)arms.Add(new(r,r.DistanceAt(i),-1));
            }
            Add(line,group.Key);
            foreach(var (_,other,j) in group)Add(other,j);
            found[line.DistanceAt(group.Key)]=arms;
        }
        return physicalPoints[line]=found;
    }

    const float PointSpacing=10;
    string? CheckPoints(Route line){
        var existing=new HashSet<Vector3>();
        var added=new HashSet<Vector3>();
        foreach(var (at,arms) in Points(line)){
            var p=line.Along(at);
            // Parallel paths may share a lead-in or a tail. Count those once.
            var distinct=new List<RailExit>();
            foreach(var arm in arms){
                if(distinct.Any(a=>Vector3.DistanceSquared(a.Look(10),arm.Look(10))<.001f))continue;
                distinct.Add(arm);
            }
            bool dock=at==0 || at==line.Length;
            int arriving=arms.Count(a=>a.Facing<0),leaving=arms.Count-arriving;
            if(dock && arriving>1 && leaving>1 && distinct.Count>=4)return "Leave 10 blocks between the merge and split";
            if(dock && (arriving>3 || leaving>3))
                return "Only left, straight and right at one junction";
            if(dock && (arriving>1 || leaving>1))added.Add(p);
            if(distinct.Count<3)continue;
            if(distinct.Count>4 || arms.Count>4 && (at==0 || at==line.Length))
                return "Only left, straight and right at one junction";
            foreach(var approach in distinct){
                var forward=-approach.Ahead;
                var exits=distinct.Where(a=>Vector3.Dot(a.Ahead,forward)>.5f).ToArray();
                if(exits.Length<3)continue;
                if(exits.Select(a=>RightOf(forward,a.Look(12)) switch{<-.15f=>-1,>.15f=>1,_=>0}).Distinct().Count()<3)
                    return "Leave one exit each for left, straight and right";
            }
            added.Add(p);
        }
        if(added.Count==0)return null;
        foreach(var other in Routes.Where(r=>r.Rail))
            foreach(var (at,arms) in Points(other))
                if(arms.Count>=3 || arms.Count==2 && arms[0].Facing==arms[1].Facing)existing.Add(other.Along(at));
        foreach(var p in added)
            foreach(var q in existing.Concat(added)){
                float d=Vector3.DistanceSquared(p,q);
                if(d>.0001f && d<PointSpacing*PointSpacing-.001f)return "Leave 10 blocks between junctions";
            }
        return null;
    }
}
