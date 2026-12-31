using System.Numerics;
using System.Text.Json.Serialization;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed record DrivenSpan(int Line,float Begin,float End,int Facing);
    internal sealed class Cab
    {
        internal RailExit Here;
        internal ExplorerState? Driver;
        internal bool Recall;
        internal Queue<Move> Moves=[];
        internal RailExit? Goal;
        internal float Velocity,SteerTime,Wheel;
        internal int Steer;
        internal readonly List<(RailExit Start,float End)> Trail=[];
        // Timetables clear the navigation trail at each step. Keep the last
        // approach for the trailing axle without adding it to the return path.
        internal Move? Approach;
        internal RailExit? SpanStart;
        internal DrivenSpan[] Save(Dictionary<Route,int> ids)=>Trail.Select(t=>
            new DrivenSpan(ids[t.Start.Line],t.Start.At,t.End,t.Start.Facing)).ToArray();
        internal void Record(RailExit start,float end){
            if(SpanStart is not {} segment || segment.Line!=start.Line || segment.Facing!=start.Facing){
                if(SpanStart is {} prior)Approach=new(prior,Here.At);
                SpanStart=start;
            }
            if(Trail.Count>0 && Trail[^1].Start.Line==start.Line && Trail[^1].Start.Facing==start.Facing){
                var previous=Trail[^1];
                if(Math.Abs(end-previous.Start.At)<.00001f)Trail.RemoveAt(Trail.Count-1);
                else Trail[^1]=(previous.Start,end);
            }else Trail.Add((start,end));
            Wheel+=(end-start.At)*start.Facing;
            Here=start with{At=end};
        }
    }

    public sealed partial class Route
    {
        internal Cab? Manual;
        internal HashSet<Route>? Visitors;
        public bool Parked=>Remote && MapTarget==null;
        public bool InCab=>Manual?.Driver!=null;
        public bool Recalling=>Manual?.Recall==true;
        internal CarPose CabCar(float offset){
            var here=Manual!.Here;
            float at=here.At+offset*here.Facing;
            // Each bogie follows the curve. Only extrapolate the short
            // overhang at the seam, where turnouts share a tangent.
            float rail=Math.Clamp(at,0,here.Line.Length);
            var direction=here.Line.Axis(rail);
            return new(here.Line.Along(rail)+direction*(at-rail),direction*here.Facing);
        }
        internal RailExit Anchor(){
            if(Schedule!=null)return Schedule.Anchor;
            float at=Centre;
            if(Trip!=null)foreach(var leg in Trip.Legs){
                if(at<=leg.Span)return new(leg.Line,leg.Start+at,1);
                at-=leg.Span;
            }
            return new(this,Centre,1);
        }
    }

    readonly HashSet<Route> driven=[];
    void Relocate(Route train,RailExit previous){
        var cab=train.Manual!;
        previous.Line.Visitors?.Remove(train);
        (cab.Here.Line.Visitors??=[]).Add(train);
        mobileDirty=true;
    }
    internal bool TakeCab(Route train,ExplorerState player){
        if(!SelectManual(train) || !StopManual(train))return false;
        train.Manual!.Driver=player;
        return true;
    }
    public bool ResumeTrain(Route train){
        if(!StopManual(train))return false;
        train.Manual!.Recall=true;
        return true;
    }

    void ReleaseCab(Route train){
        if(train.Schedule is {} plan){
            train.Manual!.Recall=false;train.Manual.Velocity=0;
            plan.Suspended=false;plan.Anchor=train.Manual.Here;
            return;
        }
        train.Manual!.Here.Line.Visitors?.Remove(train);
        driven.Remove(train);train.Manual=null;train.Mark();mobileDirty=true;
    }
    // A manual detour may be on a one-way loop. Route back to the saved
    // takeover position via permitted track, retaining the trail for reload.
    void RecallTrains(float seconds){
        if(driven.Count==0)return;
        foreach(var train in driven.ToArray()){
            var cab=train.Manual!;
            if(!train.CanRun){cab.Velocity=0;continue;}
            float left=Math.Min(seconds*train.Pace*2,(float)train.TotalRange);
            if(cab.Driver!=null)continue;
            if(!cab.Recall){if(cab.Goal!=null)FollowOrder(train,left);continue;}
            if(cab.Trail.Count==0){ReleaseCab(train);continue;}
            var anchor=cab.Trail[0].Start;
            if(cab.Goal==null && !PlanDrive(train,anchor)){cab.Velocity=0;continue;}
            FollowOrder(train,left);
            if(cab.Goal==null && (cab.Trail.Count==0 ||
                cab.Here.Line==anchor.Line && Math.Abs(cab.Here.At-anchor.At)<.001f)){
                cab.Here=anchor;cab.Trail.Clear();ReleaseCab(train);
            }
        }
    }

    // Test separation along both cars. Allow a train to back out if it was
    // already close to another when control changed hands.
    bool Obstructed(Route train,RailExit next){
        var old=train.Manual!.Here;
        foreach(var other in Routes){
            if(!other.Rail || other==train || other.Stabled)continue;
            var p=other.TrainPoint(other.Centre);
            float limit=train.HalfLength+other.HalfLength+1;
            if(Vector3.DistanceSquared(p,next.Point)>=limit*limit)continue;
            var dir=other.TrainAxis(other.Centre);
            bool Close(RailExit location){
                var delta=p-location.Point;
                return Math.Abs(RightOf(location.Ahead,delta))<train.Width+other.Width &&
                    Math.Abs(RightOf(dir,delta))<train.Width+other.Width;
            }
            if(Close(next) && (!Close(old) || Vector3.DistanceSquared(p,next.Point)<Vector3.DistanceSquared(p,old.Point))){
                if(train.OnSchedule)train.Schedule!.BlockedBy=other;
                return true;
            }
        }
        return false;
    }
    bool ApproachingCab(Route auto){
        if(driven.Count==0 || !auto.Rail)return false;
        var p=auto.TrainPoint(auto.Centre);
        var heading=auto.TrainAxis(auto.Centre)*(auto.Backing?-1:1);
        foreach(var train in driven){
            var delta=train.Manual!.Here.Point-p;
            float clearance=train.HalfLength+auto.HalfLength+auto.Pace+1;
            if(delta.LengthSquared()<clearance*clearance && Vector3.Dot(heading,delta)>=0 &&
                Math.Abs(RightOf(heading,delta))<train.Width+auto.Width)return true;
        }
        return false;
    }

    internal void Drive(Route train,float dt,Vector2 input){
        var cab=train.Manual!;
        if(!train.CanRun){cab.Velocity=0;return;}
        if(input.X!=0){cab.Steer=Math.Sign(input.X);cab.SteerTime=1.5f;}
        else if((cab.SteerTime-=dt)<=0)cab.Steer=0;
        float target=Math.Sign(input.Y)*train.Pace*2;
        cab.Velocity+=Math.Clamp(target-cab.Velocity,-dt*8,dt*8);
        int sign=Math.Sign(cab.Velocity);
        float remaining=Math.Min(Math.Abs(cab.Velocity)*dt,(float)train.TotalRange);
        while(remaining>.00001f){
            var before=cab.Here;
            var here=before;
            var points=Points(here.Line);
            if(points.TryGetValue(here.At,out var arms)){
                var forward=here.Ahead*sign;
                var choices=arms.Where(a=>Vector3.Dot(a.Ahead,forward)>.5f).ToArray();
                if(choices.Length>0){
                    float Side(RailExit a)=>RightOf(forward,a.Look(16));
                    var branch=choices.MinBy(a=>cab.Steer==0?Math.Abs(Side(a)):-cab.Steer*Side(a));
                    here=branch with{Facing=branch.Facing*sign};
                    if(choices.Length>1)cab.Steer=0;
                }
            }
            int direction=sign*here.Facing;
            float end=direction>0?here.Line.Length:0;
            foreach(float at in Points(here.Line).Keys)
                if((at-here.At)*direction>0 && (end-at)*direction>0)end=at;
            if(train.Heavy && (end==0 || end==here.Line.Length) &&
                (!Points(here.Line).TryGetValue(end,out var exits) ||
                 !exits.Any(a=>Vector3.Dot(a.Ahead,here.Line.Axis(end)*direction)>.5f))){
                end-=direction*train.HalfLength;
                if((end-here.At)*direction<0)end=here.At;
            }
            float step=Math.Min(.25f,remaining);
            if(Math.Abs(end-here.At)>step)end=here.At+direction*step;
            if(end==here.At || cab.Trail.Count>=8192 || Obstructed(train,here with{At=end})){
                cab.Velocity=0;break;
            }
            remaining-=Math.Abs(end-here.At);
            cab.Record(here,end);train.Burn(end-here.At);
            Relocate(train,before);
        }
    }

    void RestoreCabs(Route[] lines,RouteSave[] saved){
        for(int i=0;i<lines.Length;i++){
            if(saved[i].Driven is not {} trail)continue;
            var train=lines[i];
            if(!train.Rail || !ListedEngine(train) || trail.Length>8192)throw new InvalidDataException("Invalid parked train");
            var cab=train.Manual=new(){Here=train.Anchor()};
            foreach(var s in trail){
                if(s==null || (uint)s.Line>=lines.Length || s.Facing is not (1 or -1))
                    throw new InvalidDataException("Invalid train direction");
                var line=lines[s.Line];
                var start=new RailExit(line,s.Begin,s.Facing);
                if(!line.Rail || line.Heavy!=train.Heavy || !(s.Begin>=0 && s.Begin<=line.Length && s.End>=0 && s.End<=line.Length) ||
                    Vector3.DistanceSquared(start.Point,cab.Here.Point)>.001f ||
                    start.Line!=cab.Here.Line && (!Points(cab.Here.Line).TryGetValue(cab.Here.At,out var arms) ||
                        !arms.Any(a=>a.Line==line && a.At==s.Begin)))throw new InvalidDataException("Invalid parked train path");
                cab.Record(start,s.End);
            }
            driven.Add(train);Relocate(train,cab.Here);
            cab.Recall=saved[i].Rejoin;
            if(saved[i].Order is {} order){
                if(cab.Recall || (uint)order.Line>=lines.Length || !(order.At>=0 && order.At<=lines[order.Line].Length))
                    throw new InvalidDataException("Invalid manual order");
                // An old order against the posts must park safely on load.
                PlanDrive(train,new(lines[order.Line],order.At,1));
            }
        }
    }
}

public sealed partial class ExplorerState
{
    [JsonIgnore] public Valley.Route? Driving {get;private set;}
    float cabHeading;
    void Ride(bool board=false){
        var train=Driving!;
        var pose=train.Presentation(1).Front;
        float heading=MathF.Atan2(pose.Axis.X,-pose.Axis.Z);
        if(board){Yaw=heading;Pitch=-.18f;}
        else Yaw+=MathF.IEEERemainder(heading-cabHeading,MathF.Tau);
        cabHeading=heading;
        Feet=pose.Point+Vector3.UnitY*(train.Heavy?3.5f:1.1f);
        vertical=0;landing=0;Survival.Descent=0;
    }
    public bool BoardTrain(Valley land){
        if(Driving!=null || land.RailTarget(this) is not {Train:true} hit || !land.TakeCab(hit.Line,this))return false;
        Driving=hit.Line;Ride(true);return true;
    }
    public bool LeaveTrain(Valley land){
        if(Driving?.Manual is not {} cab)return false;
        var side=Vector3.Cross(cab.Here.Ahead,Vector3.UnitY);
        foreach(float reach in new[]{1.9f,2.6f,3.5f,4.5f})
            foreach(int sign in new[]{1,-1}){
                var p=cab.Here.Point+side*(sign*reach);
                for(int y=(int)MathF.Floor(p.Y)+1;y>=cab.Here.Point.Y-4;y--){
                    p.Y=y;
                    if(Collides(land,p) || !Collides(land,p-Vector3.UnitY*.01f))continue;
                    Feet=p;cab.Driver=null;cab.Velocity=0;cab.Steer=0;
                    if(Driving.HasSchedule)land.ResumeTrain(Driving);
                    Driving=null;return true;
                }
            }
        return false;
    }
}
