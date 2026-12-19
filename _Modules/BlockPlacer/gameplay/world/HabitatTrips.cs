using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Animal
{
    // Routes are local to the active patch. Save only the animal and its home.
    internal Queue<Cell>? Route;
    internal bool Surfacing,Descending;
    [JsonIgnore] public float Burrow {get;internal set;}
    [JsonIgnore] public bool Swimming {get;internal set;}
    internal void StopTrip(){
        StopStep();Route=null;Surfacing=Descending=Swimming=Retreat=Hidden=Walking=false;Burrow=0;
    }
}

public sealed partial class Wildlife
{
    static readonly (int X,int Z)[] cardinal=[(1,0),(0,-1),(-1,0),(0,1)];
    static readonly Cell above=new(0,1,0);

    // Find connected shore cells on a change of habitat, never on ordinary walking ticks.
    // Route cells refer to the first open space above water or natural ground.
    static bool Standable(Valley land,Cell c,bool swims){
        var floor=land.Block(c.X,c.Y-1,c.Z);
        return (Ground(floor) || swims && floor==Water) &&
            Clear(land.Block(c)) && Clear(land.Block(c+above));
    }
    static bool Wet(Valley land,Cell c)=>land.Block(c.X,c.Y-1,c.Z)==Water;
    static Cell PathCell(Valley land,Vector3 point){
        var c=Cell.At(point);
        return land.Block(c)==Water?c+above:c;
    }
    static Vector3 Footing(Valley land,Cell c)=>c.Centre-Vector3.UnitY*(Wet(land,c)?.77f:.5f);
    static Queue<Cell>? ShorePath(Valley land,Animal a,bool toWater){
        var start=PathCell(land,a.Feet);
        if(!Standable(land,start,true) &&
            (!Valley.Solid(land.Block(start.X,start.Y-1,start.Z)) ||
             !Clear(land.Block(start)) || !Clear(land.Block(start+above))))return null;
        var via=new Dictionary<Cell,Cell>{{start,start}};
        var open=new Queue<Cell>();open.Enqueue(start);
        while(open.TryDequeue(out var from)){
            if(Standable(land,from,true) && Wet(land,from)==toWater){
                var path=new Stack<Cell>();
                for(var c=from;c!=start;c=via[c])path.Push(c);
                if(path.Count==0)path.Push(start);
                return new(path);
            }
            if(via.Count>=72)continue;
            foreach(var (x,z) in cardinal){
                var adjacent=from+new Cell(x,0,z);
                if(Math.Abs(adjacent.X-start.X)>6 || Math.Abs(adjacent.Z-start.Z)>6)continue;
                for(int h=0;h<3;h++){
                    var next=adjacent with {Y=from.Y+(h==0?0:h==1?1:-1)};
                    if(!Standable(land,next,true) || !Fits(land,Footing(land,next),a.Form))continue;
                    if(next.Y>from.Y && !Clear(land.Block(from+above+above)) ||
                        next.Y<from.Y && !Clear(land.Block(next+above+above)))continue;
                    if(via.TryAdd(next,from))open.Enqueue(next);
                    break;
                }
            }
        }
        return null;
    }
    static bool ShoreAnimal(Animal a)=>ShoreKind(a.Kind);

    static void BeginTravel(Valley land,Animal a,bool night){
        a.StopTrip();a.Retreat=true;
        if(ShoreAnimal(a) && (!night || land.Block(Cell.At(a.Feet))==Water)){
            a.Route=ShorePath(land,a,!night);
            if(a.Route!=null)return;
        }
        // Hide the handoff between two disconnected cave and surface cells below ground.
        // No terrain edits. Do not move a den entrance onto a roof or through a wall.
        if(!night){
            var entrance=Cell.At(a.Feet);
            if(Standable(land,entrance,false))a.Home=a.Feet;
            else{
                a.Route=ShorePath(land,a,false);
                if(a.Route==null)a.Retreat=false;
                return; // A trapped animal cannot burrow through a floor.
            }
        }
        a.Descending=true;
    }

    static bool ExitDen(Valley land,Animal a){
        var home=Cell.At(a.Home);
        for(int r=0;r<=2;r++)for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
            var c=home+new Cell(x,0,z);
            if(!Standable(land,c,false) || !Fits(land,Footing(land,c),a.Form))continue;
            a.Feet=a.Home=Footing(land,c);a.Hidden=false;
            return true;
        }
        return false;
    }

    static void Travel(Valley land,Animal a,bool night){
        a.Walking=false;
        if(a.Route is { } path){
            var next=path.Peek();
            if(!Standable(land,next,true)){
                // A player built on the path. Stop before the new obstacle.
                a.Route=null;
                if(night){a.Retreat=false;a.Swimming=false;return;}
                if(!Standable(land,Cell.At(a.Feet),false))return;
                a.Home=a.Feet;a.Descending=true;
            }else{
                var goal=Footing(land,next);
                var current=Cell.At(a.Feet);
                // Clear the lip before climbing onto land. Start lowering only over the new cell.
                if(current.X!=next.X || current.Z!=next.Z){
                    if(goal.Y>a.Feet.Y)goal=a.Feet with {Y=goal.Y};
                    else goal.Y=a.Feet.Y;
                }
                var delta=goal-a.Feet;
                float distance=delta.Length(),step=Math.Min(distance,.1f*Math.Max(1.6f,a.Form.Speed));
                if(delta.X!=0 || delta.Z!=0)a.Heading=MathF.Atan2(delta.X,delta.Z);
                if(distance>step)a.Feet+=delta*(step/distance);
                else{
                    a.Feet=goal;
                    if(goal==Footing(land,next))path.Dequeue();
                }
                a.Swimming=land.Block(Cell.At(a.Feet))==Water;
                a.Stride+=step*8;a.Walking=path.Count!=0;
                if(path.Count==0){
                    a.Route=null;a.Retreat=!night;
                    if(night)a.Home=a.Feet;
                    else if(!a.Swimming){a.Home=a.Feet;a.Descending=true;}
                }
                return;
            }
        }
        if(a.Descending){
            a.Burrow=Math.Min(1,a.Burrow+.16f);
            if(a.Burrow<1)return;
            a.Descending=false;
            if(night){
                if(!ExitDen(land,a)){a.Hidden=true;return;}
            }else{
                Shelter(land,a,false);
                if(a.Hidden)return;
            }
            a.Surfacing=true;
        }else if(a.Surfacing){
            a.Burrow=Math.Max(0,a.Burrow-.16f);
            if(a.Burrow>0)return;
            a.Surfacing=false;a.Retreat=!night;
        }
    }
}
