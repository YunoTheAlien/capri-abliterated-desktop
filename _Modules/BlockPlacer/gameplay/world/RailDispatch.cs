using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Map orders follow the posts. Only a driver steering in the cab may override them. The
    // scheduled freight graph and the cargo on board remain unchanged.
    public sealed record CabOrder(int Line,float At);
    internal readonly record struct Move(RailExit Start,float End);
    public sealed partial class Route
    {
        public bool ChartEngine=>!Vacant && (Fleet || !Siding) && (!Stabled || Bound || Fleet);
        public bool Remote=>!OnSchedule && Manual is {Driver:null,Recall:false};
        public bool HasSchedule=>Schedule!=null || Bound || Via!=null || Leave!=LeaveWhen.Any || !Home;
        public Vector3? MapTarget=>OnSchedule?null:Manual?.Goal?.Point;
        internal CabOrder? SaveGoal(Dictionary<Route,int> ids)=>
            !OnSchedule && !Recalling && Manual?.Goal is {} goal?new(ids[goal.Line],goal.At):null;
    }

    public bool ListedEngine(Route train)=>train.ChartEngine ||
        train.Rail && !train.Vacant && !train.Siding && (Contents(train.From)!=null || freightStops.ContainsKey(train.From));

    public bool SelectManual(Route train){
        if(!HasRoute(train) || !train.Rail || train.InCab)return false;
        if(!ListedEngine(train))return false;
        if(train.Manual==null){
            var at=train.Anchor();
            if(train.Stabled && Routes.Any(r=>r!=train && r.Rail && !r.Stabled &&
                Vector3.Distance(at.Point,r.TrainPoint(r.Centre))<train.HalfLength+r.HalfLength+1))return false;
            train.Manual=new(){Here=at};
            driven.Add(train);Relocate(train,at);
        }
        if(train.Recalling){train.Manual!.Moves.Clear();train.Manual.Goal=null;train.Manual.Velocity=0;}
        if(train.OnSchedule){
            train.Schedule!.Suspended=true;
            train.Manual.Moves.Clear();train.Manual.Goal=null;train.Manual.Velocity=0;
        }
        train.Manual.Recall=false;
        return true;
    }
    public bool StopManual(Route train){
        if(!train.Remote || !driven.Contains(train))return false;
        var cab=train.Manual!;
        cab.Goal=null;cab.Moves.Clear();cab.Velocity=0;
        return true;
    }
    public string? CallTrain(Route train,Vector3 player){
        if(train.Remote)return SendTrain(train,player.X,player.Z,64);
        bool returning=train.Recalling;
        if(!SelectManual(train))return "Train unavailable";
        var issue=SendTrain(train,player.X,player.Z,64);
        if(issue!=null){
            if(returning){train.Manual!.Recall=true;train.Manual.Velocity=0;}
            else ReleaseCab(train);
        }
        return issue;
    }
    public string? SendTrain(Route train,float x,float z,float radius){
        if(!train.Remote || !driven.Contains(train))return "Select Manual first";
        if(!float.IsFinite(x) || !float.IsFinite(z) || !float.IsFinite(radius) || radius<=0)return "Choose a rail";
        RailExit? closest=null;
        float best=radius*radius;
        var target=new Vector2(x,z);
        foreach(var line in Routes){
            if(!line.Rail || line.Heavy!=train.Heavy)continue;
            for(int i=1;i<line.Path.Count;i++){
                var a=line.Path[i-1];var b=line.Path[i];
                var start=new Vector2(a.X,a.Z);var v=new Vector2(b.X-a.X,b.Z-a.Z);
                float u=Math.Clamp(Vector2.Dot(target-start,v)/v.LengthSquared(),0,1);
                float gap=Vector2.DistanceSquared(target,start+u*v);
                if(gap>=best)continue;
                float at=line.DistanceAt(i-1)+u*(line.DistanceAt(i)-line.DistanceAt(i-1));
                if(line.Heavy)at=Math.Clamp(at,train.HalfLength,line.Length-train.HalfLength);
                closest=new(line,at,1);best=gap;
            }
        }
        if(closest is not {} goal)return "Choose a matching rail";
        return PlanDrive(train,goal)?null:"No connected route";
    }

    bool PlanDrive(Route train,RailExit goal){
        var cab=train.Manual!;
        var path=DrivePath(cab.Here,goal,false);
        if(path==null || path.Count+cab.Trail.Count>8192)return false;
        cab.Moves=new(path);cab.Goal=path.Count>0?goal:null;cab.Velocity=0;
        return true;
    }

    Stack<Move>? DrivePath(RailExit here,RailExit goal,bool automatic){
        var open=new PriorityQueue<RailExit,float>();
        var visited=new Dictionary<RailExit,(float Cost,RailExit? Parent,float End,int Direction)>();
        void Offer(RailExit next,float cost,RailExit? parent,float end,int direction){
            if(visited.TryGetValue(next,out var prev) && prev.Cost<=cost)return;
            visited[next]=(cost,parent,end,direction);open.Enqueue(next,cost);
        }
        foreach(int sign in new[]{1,-1}){
            var first=here with{Facing=here.Facing*sign};
            Offer(first,0,null,0,sign);
            if(Points(first.Line).TryGetValue(first.At,out var options))
                foreach(var arm in options)if(Vector3.Dot(first.Ahead,arm.Ahead)>.5f)Offer(arm,0,null,0,sign);
        }
        float best=float.PositiveInfinity;
        RailExit? arrival=null;
        while(open.TryDequeue(out var current,out float cost)){
            if(cost>=best)break;
            var seen=visited[current];
            if(seen.Cost!=cost)continue;
            var line=current.Line;
            if(!(current.Facing>0?line.RunsForward:line.RunsBack))continue;
            float end=current.Facing>0?line.Length:0;
            var points=Points(line);
            foreach(float at in points.Keys)
                if((at-current.At)*current.Facing>0 && (end-at)*current.Facing>0)end=at;
            if(line==goal.Line && (!automatic || current.Facing==goal.Facing) && (goal.At-current.At)*current.Facing>=0 && (end-goal.At)*current.Facing>=0){
                float distance=cost+Math.Abs(goal.At-current.At);
                if(distance<best){best=distance;arrival=current;}
            }
            if(!points.TryGetValue(end,out var exits) || end==current.At)continue;
            var forward=line.Axis(end)*current.Facing;
            foreach(var arm in exits)
                if(Vector3.Dot(forward,arm.Ahead)>.5f)
                    Offer(arm,cost+Math.Abs(end-current.At),current,end,seen.Direction);
        }
        if(arrival==null)return null;
        var steps=new Stack<Move>();
        float stop=goal.At;
        while(arrival is {} leg){
            var used=visited[leg];
            if(leg.At!=stop)steps.Push(new(leg with{Facing=leg.Facing*used.Direction},stop));
            stop=used.End;arrival=used.Parent;
        }
        return steps;
    }

    void FollowOrder(Route train,float left){
        var cab=train.Manual!;
        while(left>0 && cab.Moves.TryPeek(out var move)){
            var start=move.Start with{At=cab.Here.Line==move.Start.Line?cab.Here.At:move.Start.At};
            float remaining=Math.Abs(move.End-start.At);
            float step=Math.Min(.25f,left);
            float at=remaining<=step?move.End:start.At+Math.Sign(move.End-start.At)*step;
            if(!OrderClear(train,start,move.End)){cab.Velocity=0;return;}
            if(Obstructed(train,start with{At=at})){
                if(train.OnSchedule)train.Schedule!.Wait=TrainWait.Block;
                cab.Velocity=0;return;
            }
            var previous=cab.Here;
            cab.Velocity=Math.Sign(at-start.At)*start.Facing*train.Pace*2;
            cab.Record(start,at);
            if(train.OnSchedule){train.Schedule!.Anchor=cab.Here;cab.Trail.Clear();}
            train.Burn(at-start.At);Relocate(train,previous);
            left-=Math.Min(step,remaining);
            if(at==move.End)cab.Moves.Dequeue();
        }
        if(cab.Moves.Count==0){cab.Goal=null;cab.Velocity=0;}
    }
}
