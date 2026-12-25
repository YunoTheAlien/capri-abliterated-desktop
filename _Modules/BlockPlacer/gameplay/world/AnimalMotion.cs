using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Animal
{
    internal Vector3? Climb;
    internal float FallSpeed;
    // Takeoff direction is transient, like the current climb and vertical speed.
    internal Vector3 Drift;
    [JsonIgnore] public bool Falling=>FallSpeed>0;
    [JsonIgnore] public bool Gliding=>Falling && Form.GlideSpeed>0;
    internal void StopStep(){Climb=null;FallSpeed=0;Drift=default;}
}

public sealed partial class Wildlife
{
    // Keep a winged animal on the lip until the last part of its footprint
    // clears the ledge. Also catches an approaching bank just under the feet.
    static bool EdgeSupport(Valley land,Vector3 feet,float radius){
        int y=(int)MathF.Floor(feet.Y)-1;
        for(int z=(int)MathF.Floor(feet.Z-radius);z<=(int)MathF.Floor(feet.Z+radius);z++)
        for(int x=(int)MathF.Floor(feet.X-radius);x<=(int)MathF.Floor(feet.X+radius);x++)
            if(Valley.Solid(land.Block(x,y,z)))return true;
        return false;
    }

    // Follow the launch heading until touchdown. A blocked glide becomes a
    // vertical descent. It cannot steer through a corner or into the player.
    static bool ClearFlight(Valley land,Vector3 feet,Breed form,ExplorerState p){
        int top=(int)MathF.Ceiling(feet.Y+form.Height);
        float r=form.Radius;
        for(int z=(int)MathF.Floor(feet.Z-r);z<=(int)MathF.Floor(feet.Z+r);z++)
        for(int x=(int)MathF.Floor(feet.X-r);x<=(int)MathF.Floor(feet.X+r);x++)
        for(int y=(int)MathF.Floor(feet.Y);y<top;y++)
            if(!Free(land,x,y,z) || p.Touches(new(x,y,z)))return false;
        return true;
    }

    // Fixed 100 ms physics step. The terminal speed keeps each fall within one
    // voxel per update so the support directly under the feet cannot be skipped.
    static bool VerticalMove(Valley land,Animal a,ExplorerState p){
        var c=Cell.At(a.Feet);
        if(a.Climb is Vector3 goal){
            var dest=Cell.At(goal);
            if(Free(land,dest.X,dest.Y,dest.Z) && Valley.Solid(land.Block(dest.X,dest.Y-1,dest.Z)) &&
                Free(land,c.X,dest.Y,c.Z) && !p.Touches(dest)){
                a.Walking=true;a.Stride+=.65f;
                if(goal.Y-a.Feet.Y>.34f)a.Feet+=Vector3.UnitY*.34f;
                else{a.Feet=goal;a.Climb=null;}
                return true;
            }
            a.Climb=null;
        }
        if(a.Falling && a.Drift!=default && land.Block(c)!=Water){
            var next=a.Feet+a.Drift*.1f;
            if(CanRoam(land,a,c,Cell.At(next)) && ClearFlight(land,next,a.Form,p)){
                a.Feet=next;
                c=Cell.At(next);
            }else a.Drift=default;
        }
        if(land.Block(c)==Water){
            a.StopStep();a.Swimming=true;a.Walking=false;
            if(land.Block(c+above)==Water){
                a.Feet+=Vector3.UnitY*.14f;
                return true;
            }
            float line=Waterline(c.Y,a.Form);
            a.Feet=a.Feet with {Y=Math.Min(line,a.Feet.Y+.14f)};
            return a.Feet.Y<line;
        }
        var below=land.Block(c.X,c.Y-1,c.Z);
        bool supported=Valley.Solid(below) || below==Water;
        if(!supported && a.Form.GlideSpeed>0)supported=EdgeSupport(land,a.Feet,a.Form.Radius);
        a.Swimming=below==Water && a.Feet.Y<=c.Y+.0001f;
        if(supported && a.Feet.Y<=c.Y+.0001f){
            a.StopStep();
            if(a.Swimming)FloatAt(land,a);
            return false;
        }
        a.Walking=false;
        float cap=a.Form.GlideSpeed>0?a.Form.GlideSpeed:9;
        float speed=Math.Min(cap,a.FallSpeed+2.4f);
        float y=a.Feet.Y-(speed+a.FallSpeed)*.05f;
        a.FallSpeed=speed;
        if(supported && y<=c.Y){
            a.StopStep();a.Swimming=below==Water;
            y=a.Swimming?Waterline(c.Y-1,a.Form):c.Y;
        }
        a.Feet=a.Feet with {Y=y};
        return true;
    }

    static float Waterline(int surface,Breed form)=>
        surface+Valley.WaterSurface-Math.Min(.82f,form.Height*.43f);

    static void FloatAt(Valley land,Animal a){
        if(a.Falling || a.Climb!=null)return;
        var cell=Cell.At(a.Feet);
        if(land.Block(cell)==Water && land.Block(cell+above)!=Water)cell+=above;
        a.Swimming=Wet(land,cell);
        if(!a.Swimming)return;
        a.Feet=a.Feet with {Y=Waterline(cell.Y-1,a.Form)};
        a.Walking=false;
    }

    static bool StrideAcross(Valley land,ExplorerState p,Animal a,float metres){
        // Check the route at the open cell above water. Restore physical
        // immersion even on an early return against a wall or a blocked bank.
        if(a.Swimming){
            a.Feet=a.Feet with {Y=PathCell(land,a.Feet).Y};
            metres*=ShoreAnimal(a)?.9f:.62f;
        }
        bool moved=StrideCells(land,p,a,metres);
        FloatAt(land,a);
        return moved;
    }

    // A wander heading is taken only where the whole body fits along a clear way ahead:
    // trunks, leaves at body height, narrow gaps and drops of more than one block turn it.
    internal static bool ClearWay(Valley land,Animal a,float heading){
        var forward=new Vector3(MathF.Sin(heading),0,MathF.Cos(heading));
        var at=a.Feet;
        for(float d=.5f;d<=a.Form.Radius+2;d+=.5f){
            if(!Walkable(land,at+forward*.5f,a.Form,out float floor,swim:true))return false;
            at=(at+forward*.5f) with {Y=floor};
        }
        return true;
    }
    // The wanted heading when it is clear, otherwise the nearest clear one either side.
    static float RoomyHeading(Valley land,Animal a,float wanted){
        if(ClearWay(land,a,wanted))return wanted;
        int side=(a.Id&1)==0?1:-1;
        for(int i=1;i<=6;i++)foreach(int s in new[]{side,-side}){
            float heading=wanted+s*i*MathF.PI/6;
            if(ClearWay(land,a,heading))return heading;
        }
        return wanted;
    }

    static bool StrideCells(Valley land,ExplorerState p,Animal a,float metres){
        var forward=new Vector3(MathF.Sin(a.Heading),0,MathF.Cos(a.Heading));
        // Even distant animals must inspect each cell on their staggered turn.
        while(metres>.0001f){
            float step=Math.Min(.2f,metres);
            var next=a.Feet+forward*step;
            var from=Cell.At(a.Feet);
            var to=Cell.At(next);
            if(p.Touches(to))return false;
            if(a.Form.Radius>.5f && from.X==to.X && from.Z==to.Z && !Fits(land,next,a.Form))return false;
            if(from.X!=to.X || from.Z!=to.Z){
                if(!CanRoam(land,a,from,to))return false;
                if(from.X!=to.X && from.Z!=to.Z &&
                    (!Free(land,to.X,to.Y,from.Z) || !Free(land,from.X,to.Y,to.Z)))return false;
                if(!Walkable(land,next,a.Form,out float floor,swim:true)){
                    // A gliding bird can leave an open ledge. Ground animals turn away.
                    if(a.Form.GlideSpeed<=0 || !Free(land,to.X,to.Y,to.Z) ||
                        !Free(land,to.X,to.Y-1,to.Z))return false;
                    floor=to.Y-1;
                }
                if(floor>to.Y){
                    if(!Free(land,from.X,from.Y+1,from.Z) || !Free(land,to.X,to.Y+1,to.Z) ||
                        a.Form.Height>1 && !Free(land,from.X,from.Y+2,from.Z))return false;
                    a.Climb=next with {Y=floor};
                    return VerticalMove(land,a,p);
                }
                if(!Free(land,to.X,to.Y,to.Z))return false;
                if(floor<to.Y && a.Form.GlideSpeed<=0){
                    a.Feet=next;a.Stride+=step*8;
                    return VerticalMove(land,a,p);
                }
            }
            // Launch only from a deliberate stride, even if the centre passed
            // the lip on the previous step. Losing the floor at rest gives no thrust.
            if(a.Form.GlideSpeed>0){
                var under=land.Block(to.X,to.Y-1,to.Z);
                if(under!=Water && !Valley.Solid(under)){
                    if(!ClearFlight(land,next,a.Form,p))return false;
                    if(!EdgeSupport(land,next,a.Form.Radius)){
                        a.Feet=next;a.Stride+=step*8;
                        a.Drift=forward*a.Pace(false);
                        return VerticalMove(land,a,p);
                    }
                }
            }
            a.Feet=next;a.Stride+=step*8;a.Walking=true;
            metres-=step;
        }
        return true;
    }
}
