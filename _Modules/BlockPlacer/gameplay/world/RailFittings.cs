using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Signal and Return are regular posts right of the outbound and the return
    // direction; Follower and FollowerReturn are the chain posts on those sides.
    public enum FittingKind { Pylon, Signal, Return, Follower, FollowerReturn }
    public static bool LeftPost(FittingKind kind)=>kind is FittingKind.Return or FittingKind.FollowerReturn;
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
        internal readonly List<Mount> Pending=[];
        public IReadOnlyList<Mount> PendingPosts=>Pending;
        public IReadOnlyList<Mount> Fittings=>Extras;
        public int FittingRevision {get;internal set;}
        public float HalfGauge=>RailOffset(Heavy);
        public float PostOffset=>Width+.65f;
        public float PostHeight=>Heavy?3:1.5f;
        // A post serves the direction it stands right of: Signal outbound,
        // Return on the way back. The block holding a point starts at the
        // last post passed before it in that direction.
        // Posts on one side only make a line one-way: right posts serve
        // outbound, left posts the way back. None, or both sides, run both ways.
        public bool RunsForward=>!Posts(true) || Posts(false);
        public bool RunsBack=>!Posts(false) || Posts(true);
        bool Posts(bool left)=>Extras.Any(m=>m.Part.Kind!=FittingKind.Pylon && LeftPost(m.Part.Kind)==left);
        internal float? BlockPost(float at,bool back){
            float? found=null;
            foreach(var mount in Extras){
                var part=mount.Part;
                if(part.Kind!=(back?FittingKind.Return:FittingKind.Signal))continue;
                if(back?part.Along>=at && (found==null || part.Along<found):
                    part.Along<=at && (found==null || part.Along>found))found=part.Along;
            }
            return found;
        }
        // A placed post's own light, or null to repeat the junction ahead.
        // A regular post shows Occupied while a train on this shared line has
        // its body in the block the post opens. A follower shows Stop while a
        // train waits at it for a clear way past the junction.
        public RailLight? PostAspect(Mount mount){
            var part=mount.Part;
            bool back=LeftPost(part.Kind);
            if(part.Kind is FittingKind.Signal or FittingKind.Return){
                if(!back && Blocks.FirstOrDefault(b=>b.Start==part.Along) is {} block && block.Claim!=null)
                    return block.Aspect(false);
                if(Services==null)return null;
                float end=back?0:Length;
                foreach(var other in Extras)
                    if(other.Part.Kind==part.Kind && (back?other.Part.Along<part.Along && other.Part.Along>end:
                        other.Part.Along>part.Along && other.Part.Along<end))end=other.Part.Along;
                float low=Math.Min(part.Along,end),high=Math.Max(part.Along,end);
                foreach(var trip in Services){
                    if(!trip.OnTrunk || trip.Back!=back)continue;
                    float h=trip.Train.HalfLength,at=trip.TrunkPosition;
                    if(at+h>low && at-h<high)return RailLight.Occupied;
                }
                return null;
            }
            if(part.Kind is FittingKind.Follower or FittingKind.FollowerReturn && Carrier is {Trip:{Waiting:true} waiting} train &&
               waiting.Back==back){
                float nose=train.Centre+(back?-train.HalfLength:train.HalfLength);
                if(Vector3.DistanceSquared(train.TrainPoint(nose),Along(part.Along))<1)return RailLight.Stop;
            }
            return null;
        }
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

    public string? FitRail(Route line,RailFitting part,bool remove=false)=>MountRail(line,part,remove,false);
    readonly HashSet<Route> pendingSignals=[];
    void ActivateSignals(){
        foreach(var line in pendingSignals.Where(r=>!r.Scheduled).ToArray()){
            line.Extras.AddRange(line.Pending);
            line.Pending.Clear();pendingSignals.Remove(line);
            line.SetCircuitBlocks();line.FittingRevision++;
            fixturesDirty=true;TrackChanged();CargoRevision++;
        }
    }
    string? MountRail(Route line,RailFitting part,bool remove,bool preview,bool defer=false){
        float at=part.Along;
        if(!line.Rail || !HasRoute(line) || !float.IsFinite(at) || !Enum.IsDefined(part.Kind) ||
           at<0 || at>line.Length)return "Select track";
        if(!preview && !defer && line.Circuit && part.Kind!=FittingKind.Pylon && line.Scheduled)return "Wait for trains to clear the line";
        if(remove){
            var old=line.Extras.Where(m=>m.Part.Kind==part.Kind).MinBy(m=>Math.Abs(m.Part.Along-at));
            if(old==null || Math.Abs(old.Part.Along-at)>1.2f)return "No matching fitting";
            if(part.Kind is FittingKind.Follower or FittingKind.FollowerReturn && (line.Scheduled || !line.Home))
                return "Wait for trains to clear the line";
            ReserveFitting(old,-1);
            line.Extras.Remove(old);
        }else{
            if(line.Extras.Count+line.Pending.Count>=MaxFittings)return "Too many fittings";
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
                var mast=top+line.SideAt(at)*(LeftPost(part.Kind)?-line.PostOffset:line.PostOffset);
                var foot=Cell.At(mast-Vector3.UnitY*.375f);
                for(int y=foot.Y;y<=MathF.Floor(mast.Y+line.PostHeight+.65f);y++){
                    var cell=foot with{Y=y};
                    if(!Inside(cell) || Reserved(cell) || InBelt(cell) || OnTrack(cell) ||
                       Block(cell)!=Tile.Air)return "Signal blocked";
                    cells.Add(cell);
                }
            }
            if(preview)return null;
            var mount=new Mount(part,floor,cells.ToArray());
            // Keep the current reservation boundaries intact until the last
            // scheduled train releases the line. Reserve the mast footprint now.
            if(defer){
                line.Pending.Add(mount);ReserveFitting(mount,1);
                pendingSignals.Add(line);CargoRevision++;return null;
            }
            line.Extras.Add(mount);
            ReserveFitting(mount,1);
        }
        if(part.Kind!=FittingKind.Pylon){
            line.SetCircuitBlocks();
        }
        fixturesDirty=true;TrackChanged();line.FittingRevision++;
        CargoRevision++;
        return null;
    }
}
