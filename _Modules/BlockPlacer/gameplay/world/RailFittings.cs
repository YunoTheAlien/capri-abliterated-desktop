using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public enum FittingKind { Pylon, Signal, Return }
    public readonly record struct RailFitting(float Along,FittingKind Kind);
    public sealed class Mount
    {
        public RailFitting Part {get;}
        public int Floor {get;}
        internal readonly Cell[] Cells;
        internal Mount(RailFitting part,int floor,Cell[] cells){Part=part;Floor=floor;Cells=cells;}
    }
    const int MaxFittings=128;
    public static float RailOffset(bool heavy)=>heavy?.75f:.375f;
    public sealed partial class Route
    {
        internal readonly List<Mount> Extras=[];
        public IReadOnlyList<Mount> Fittings=>Extras;
        public int FittingRevision {get;internal set;}
        public float HalfGauge=>RailOffset(Heavy);
        public float PostOffset=>Width+.65f;
        public float PostHeight=>Heavy?3:1.5f;
        internal Vector3 SideAt(float along){
            var dir=Axis(along);
            return Vector3.Normalize(new(-dir.Z,0,dir.X));
        }
        // Keep the crossing knot in continuous route coordinates. Curve()
        // orients the tangent to the approaching span from either direction.
        public Guide SnapGuide(float along,bool heavy){
            var p=Along(along);
            var axis=heavy==Heavy?Axis(along):SideAt(along);
            return new(p.X,p.Y,p.Z,axis.X,axis.Y,axis.Z);
        }
    }

    void ReserveFitting(Mount mount,int delta){
        foreach(var cell in mount.Cells)Ref(reservedTrack,cell,delta);
    }

    public string? FitRail(Route line,RailFitting part,bool remove=false){
        float at=part.Along;
        if(!line.Rail || !HasRoute(line) || !float.IsFinite(at) || !Enum.IsDefined(part.Kind) ||
           at<0 || at>line.Length)return "Select track";
        if(remove){
            var old=line.Extras.Where(m=>m.Part.Kind==part.Kind).MinBy(m=>Math.Abs(m.Part.Along-at));
            if(old==null || Math.Abs(old.Part.Along-at)>1.2f)return "No matching fitting";
            ReserveFitting(old,-1);
            line.Extras.Remove(old);
        }else{
            if(line.Extras.Count>=MaxFittings)return "Too many fittings";
            if(at<1 || at>line.Length-1)return "Move away from the stop";
            if(line.Extras.Any(m=>m.Part.Kind==part.Kind && Math.Abs(m.Part.Along-at)<1.25f))
                return "Fitting too close";
            var top=line.Along(at);
            var cells=new List<Cell>();
            int floor=0;
            if(part.Kind==FittingKind.Pylon){
                var cell=Cell.At(top);
                if(line.Piers.Any(p=>Vector3.DistanceSquared(p.Top,top)<2))return "Pylon too close";
                if(ProbePier(cell with{Y=cell.Y-1},cells,out floor,true) is string issue)return issue;
                if(top.Y-floor<=.5f)return "No space below track";
            }else{
                var mast=top+line.SideAt(at)*(part.Kind==FittingKind.Return?-line.PostOffset:line.PostOffset);
                var foot=Cell.At(mast-Vector3.UnitY*.375f);
                for(int y=foot.Y;y<=MathF.Floor(mast.Y+line.PostHeight+.65f);y++){
                    var cell=foot with{Y=y};
                    if(!Inside(cell) || Reserved(cell) || InBelt(cell) || OnTrack(cell) ||
                       Block(cell)!=Tile.Air)return "Signal blocked";
                    cells.Add(cell);
                }
            }
            var mount=new Mount(part,floor,cells.ToArray());
            line.Extras.Add(mount);
            ReserveFitting(mount,1);
        }
        line.FittingRevision++;
        CargoRevision++;
        return null;
    }
}
