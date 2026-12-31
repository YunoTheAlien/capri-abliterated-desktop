using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    // Only the second explorer uses these flags. Old expedition saves open solo.
    public bool Joined {get;set;}
    public bool WaitHere {get;set;}
    public bool FacingCompanion(ExplorerState companion,float reach){
        if(!companion.Joined || companion==this)return false;
        var offset=companion.Feet+Vector3.UnitY*.98f-Eye();
        var dir=Direction();
        float distance=Vector3.Dot(offset,dir);
        if(distance<.2f || distance>Math.Min(4,reach))return false;
        var miss=offset-distance*dir;
        return Math.Abs(miss.Y)<.82f && miss.X*miss.X+miss.Z*miss.Z<.20f;
    }
    static readonly Cell[] steps=[new(0,0,-1),new(1,0,0),new(0,0,1),new(-1,0,0)];
    static readonly Cell headroom=new(0,1,0);
    static Vector3 StandAt(Cell c)=>new(c.X+.5f,c.Y,c.Z+.5f);
    static bool OpenToWalk(Valley land,Cell c)=>Valley.Inside(c) && Valley.Inside(c+headroom) &&
        land.Block(c) is Air or Litter or Tuft or Flower or Branch or Rock or Mushrooms or Lightvine &&
        land.Block(c+headroom) is Air or Lightvine && !land.OnTrack(c) && !land.InBelt(c) &&
        land.CanEnter(c.X,c.Z,VisitorKind.Friendly) && !land.Warded(c,2);
    static bool Landing(Valley land,Cell c){
        if(!OpenToWalk(land,c))return false;
        var floor=land.Block(c+new Cell(0,-1,0));
        return Valley.Solid(floor) && !Valley.Model(floor) && floor!=Cactus;
    }
    public bool JoinBeside(Valley land,ExplorerState leader){
        if(leader==this)return false;
        var origin=Cell.At(leader.Feet);
        // Prefer an open patch in sight. Never bring the second explorer
        // through a wall, into water or onto the player's own cell.
        var facing=leader.Direction();
        foreach(var d in steps.OrderByDescending(d=>d.X*facing.X+d.Z*facing.Z)){
            var near=origin+d;
            if(!OpenToWalk(land,near))continue;
            var far=near+d;
            var target=Landing(land,far) && Landing(land,near)?far:near;
            if(!Landing(land,target) || leader.Touches(target) || land.Animals.Occupied(target) ||
                land.Animals.Occupied(target+headroom))continue;
            Feet=StandAt(target);vertical=0;Yaw=MathF.Atan2(-d.X,d.Z);Pitch=0;
            Joined=true;WaitHere=false;nextStep=null;routeDelay=0;return true;
        }
        return false;
    }

    Cell? nextStep;
    float routeDelay;
    static bool CropView(Valley land,Vector3 eye,Cell target,Vector3 delta)=>
        TraceFrom(land,eye,Vector3.Normalize(delta),out var reach,true)?.Target==target ||
            reach>=delta.Length();
    Cell? Toward(Valley land,Cell start,Cell target,bool fitting,bool crop,bool exact){
        int DistanceTo(Cell p)=>Math.Abs(target.X-p.X)+Math.Abs(target.Z-p.Z)+Math.Abs(target.Y-p.Y);
        var queue=new PriorityQueue<(Cell At,Cell First,int Cost),int>();
        var seen=new HashSet<Cell>{start};
        queue.Enqueue((start,start,0),0);
        // Replan one step at a time so a new wall, rail or ward takes effect.
        while(seen.Count<256 && queue.TryDequeue(out var row,out _)){
            var (at,first,cost)=row;
            if(cost>0 && (exact?at==target:fitting?WorkView(at):DistanceTo(at)<=2 && at.Y==target.Y))return first;
            if(cost>=32)continue;
            foreach(var d in steps){
                var q=at+d;
                if(!Landing(land,q)){
                    if(land.Block(at+headroom+headroom)==Air && Landing(land,q+headroom))q+=headroom;
                    else if(land.Block(q+headroom)==Air && Landing(land,q+new Cell(0,-1,0)))q+=new Cell(0,-1,0);
                    else continue;
                }
                if((!exact && q==target) || !seen.Add(q))continue;
                queue.Enqueue((q,cost==0?q:first,cost+1),cost+1+DistanceTo(q));
            }
        }
        return null;
        bool WorkView(Cell at){
            var origin=StandAt(at)+1.58f*Vector3.UnitY;
            var delta=target.Centre-origin;
            if(delta.LengthSquared()>2.7f*2.7f)return false;
            if(crop)return CropView(land,origin,target,delta);
            for(int i=1;i<32;i++){
                var cell=Cell.At(origin+delta*(i/32f));
                if(cell!=target && land.Block(cell)!=Air)return false;
            }
            return true;
        }
    }

    public void ResetPath(){nextStep=null;routeDelay=0;}
    public bool ApproachWork(Valley land,Cell target,float seconds,bool crop=false){
        if(!Joined || WaitHere || seconds<=0)return false;
        seconds=Math.Min(.1f,seconds);
        var delta=target.Centre-Eye();
        if(delta.LengthSquared() is >.0001f and <=2.7f*2.7f &&
            (crop?CropView(land,Eye(),target,delta):Valley.CanFitFrom(land,this,target))){
            ResetPath();
            Yaw=MathF.Atan2(delta.X,-delta.Z);
            Walk(land,seconds,Vector2.Zero);return !MovingVertically();
        }
        WalkToward(land,target,seconds,true,crop);
        return false;
    }

    public void FollowExplorer(Valley land,ExplorerState leader,float seconds){
        if(!Joined || leader==this || seconds<=0)return;
        var offset=leader.Feet-Feet;
        if(offset.LengthSquared()>32*32)return;
        seconds=Math.Min(.1f,seconds);
        if(WaitHere || offset.LengthSquared()<2.35f*2.35f){
            nextStep=null;routeDelay=0;
            if(!WaitHere)Yaw=MathF.Atan2(offset.X,-offset.Z);
            Walk(land,seconds,Vector2.Zero);return;
        }
        WalkToward(land,Cell.At(leader.Feet),seconds,false);
    }
    internal static bool ExampleView(Valley land,Cell spot,Cell target){
        if(!Landing(land,spot) || land.Animals.Occupied(spot) || land.Animals.Occupied(spot+headroom))return false;
        var eye=StandAt(spot)+Vector3.UnitY*1.58f;
        return TraceFrom(land,eye,Vector3.Normalize(target.Centre-eye),out _,false)?.Target==target;
    }

    internal bool ApproachExample(Valley land,Cell spot,float seconds){
        if(!Joined || WaitHere || seconds<=0 || !Landing(land,spot))return false;
        seconds=Math.Min(.1f,seconds);
        if(Cell.At(Feet)!=spot){
            WalkToward(land,spot,seconds,false,exact:true);
            return false;
        }
        ResetPath();
        var delta=StandAt(spot)-Feet;
        float distance=MathF.Sqrt(delta.X*delta.X+delta.Z*delta.Z);
        if(distance>.05f){
            Yaw=MathF.Atan2(delta.X,-delta.Z);
            Walk(land,seconds,new Vector2(0,Math.Min(1,distance/(4.3f*seconds))));
            return false;
        }
        Walk(land,seconds,Vector2.Zero);
        return !MovingVertically();
    }

    void WalkToward(Valley land,Cell target,float seconds,bool fitting,bool crop=false,bool exact=false){
        routeDelay-=seconds;
        if(nextStep is Cell prior && (!Landing(land,prior) || Vector3.DistanceSquared(Feet,StandAt(prior)) is <.0225f or >4f)){
            nextStep=null;routeDelay=0;
        }
        if(nextStep==null && routeDelay<=0 && !MovingVertically()){
            nextStep=Toward(land,Cell.At(Feet),target,fitting,crop,exact);
            routeDelay=.6f;
        }
        if(nextStep is not Cell goal){
            Walk(land,seconds,Vector2.Zero);return;
        }
        var delta=StandAt(goal)-Feet;
        float length=MathF.Sqrt(delta.X*delta.X+delta.Z*delta.Z);
        if(length>.01f)Yaw=MathF.Atan2(delta.X,-delta.Z);
        Walk(land,seconds,new Vector2(0,Math.Min(1,length/(4.3f*seconds))),jump:goal.Y>Feet.Y+.05f);
        if(routeDelay<=0 && !MovingVertically())nextStep=null;
    }
}
