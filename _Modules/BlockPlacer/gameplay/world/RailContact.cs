using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct RailHit(Route Line,bool Train);
    readonly record struct RailBody(RailHit Hit,Vector3 Centre,Vector3 Forward,Vector3 Size)
    {
        // Project a walking box (or a zero-sized picking ray) into the
        // local frame of the sleeper, pier, signal or moving car.
        internal bool Sweep(Vector3 origin,Vector3 half,Vector3 ray,ref float distance){
            var side=Vector3.Cross(Forward,Vector3.UnitY);
            var d=origin-Centre;
            var extent=Size+new Vector3(Vector3.Dot(Vector3.Abs(Forward),half),half.Y,Vector3.Dot(Vector3.Abs(side),half));
            float enter=float.NegativeInfinity,leave=distance;
            bool Axis(float p,float v,float r){
                if(Math.Abs(v)<.000001f)return Math.Abs(p)<r;
                float a=(-r-p)/v,b=(r-p)/v;
                enter=Math.Max(enter,Math.Min(a,b));leave=Math.Min(leave,Math.Max(a,b));
                return leave>=enter && leave>=0;
            }
            if(!Axis(d.Y,ray.Y,extent.Y) ||
                !Axis(Vector3.Dot(d,Forward),Vector3.Dot(ray,Forward),extent.X) ||
                !Axis(Vector3.Dot(d,side),Vector3.Dot(ray,side),extent.Z))return false;
            // Let a walker escape if a car moved into them since the last step.
            if(ray!=default && enter<-.0002f && half!=default)return false;
            distance=Math.Max(0,enter);
            return true;
        }
    }
    readonly Dictionary<(int,int),List<RailBody>> fixtures=[],rolling=[];
    long mobileAt=-1;
    bool fixturesDirty=true,mobileDirty;
    void RailBodies(){
        void Add(Route line,bool car,Vector3 p,Vector3 heading,float length,float width,float bottom,float top){
            if(top<=bottom)return;
            var index=car?rolling:fixtures;
            if(!index.TryGetValue(Bin(p),out var list))index[Bin(p)]=list=[];
            heading.Y=0;
            list.Add(new(new(line,car),p+Vector3.UnitY*((top+bottom)*.5f),Vector3.Normalize(heading),
                new(length,(top-bottom)*.5f,width)));
        }
        if(fixturesDirty){
            fixtures.Clear();fixturesDirty=false;mobileDirty=true;
            foreach(var line in Routes){
                if(!line.Rail)continue;
                float width=line.Heavy?1.25f:.69f;
                int count=(int)Math.Ceiling(line.Length);
                float length=line.Length/count;
                for(int i=0;i<count;i++){
                    float at=(i+.5f)*length;
                    var a=line.Along(i*length);var b=line.Along((i+1)*length);
                    float rise=Math.Abs(a.Y-b.Y)*.5f;
                    Add(line,false,line.Along(at),line.Axis(at),length*.5f+.04f,width,-rise-.15f,rise+.125f);
                }
                foreach(float at in new[]{0f,line.Length})
                    Add(line,false,line.Along(at),line.Axis(at),.35f,width*.85f,-.75f,0);
                void PierBody(Vector3 top,int floor){
                    float r=line.Heavy?.58f:.34f;
                    Add(line,false,top,Vector3.UnitX,r,r,floor-top.Y,-.14f);
                }
                foreach(var pier in line.Piers)PierBody(pier.Top,pier.Base);
                foreach(var fitting in line.Fittings)
                    if(fitting.Part.Kind==FittingKind.Pylon)PierBody(line.Along(fitting.Part.Along),fitting.Floor);
                foreach(var head in line.SignalHeads()){
                    var post=line.Along(head.Along)+line.SideAt(head.Along)*(head.Back?-line.PostOffset:line.PostOffset);
                    Add(line,false,post,line.Axis(head.Along),.18f,.18f,-.38f,line.PostHeight+.65f);
                }
            }
        }
        if(mobileAt==playTime && !mobileDirty)return;
        mobileAt=playTime;mobileDirty=false;
        rolling.Clear();
        foreach(var line in Routes){
            if(!line.Rail || line.Stabled)continue;
            var pose=line.Presentation(PulseFraction);
            if(pose.Stabled)continue;
            if(line.Body is {} body){
                Add(line,true,pose.Front.Point,pose.Front.Axis,body.Length*.5f,1.25f,.1f,1+body.Plan.Size(0).Y*.8f);
            }else if(line.Heavy){
                Add(line,true,pose.Front.Point,pose.Front.Axis,2.8f,1.25f,.1f,3.4f);
                Add(line,true,pose.Wagon.Point,pose.Wagon.Axis,2.05f,1.25f,.1f,2.35f);
            }else Add(line,true,pose.Front.Point,pose.Front.Axis,.75f,.63f,.1f,1.15f);
        }
    }

    internal RailHit? RailSweepHit(Vector3 origin,Vector3 half,Vector3 ray,ref float distance){
        if(railGrid.Count==0)return null;
        RailBodies();
        RailHit? hit=null;
        var (x,z)=Bin(origin);
        int reach=distance>4?2:1;
        for(int i=x-reach;i<=x+reach;i++)for(int j=z-reach;j<=z+reach;j++){
            if(fixtures.TryGetValue((i,j),out var fixedParts))
                foreach(var b in fixedParts)if(b.Sweep(origin,half,ray,ref distance))hit=b.Hit;
            if(rolling.TryGetValue((i,j),out var cars))
                foreach(var b in cars)if(b.Sweep(origin,half,ray,ref distance))hit=b.Hit;
        }
        return hit;
    }
    // Fixed machinery blocks walking and receives clicks. Moving overhead
    // parts never push the player. Leave the two chest fronts accessible.
    internal Cell? BaySweep(Vector3 origin,Vector3 half,Vector3 ray,ref float distance){
        Cell? closest=null;
        foreach(var stop in freightStops.Values){
            var dock=Dock(stop.At);
            if(Vector3.DistanceSquared(dock,origin)>(distance+9)*(distance+9))continue;
            var normal=(stop.Fuel.Centre-dock)/3;
            var along=Vector3.Cross(Vector3.UnitY,normal);
            RailBody Box(float x,float y,float z,Vector3 size)=>
                new(default,dock+along*x+Vector3.UnitY*y+normal*z,along,size);
            if(Box(0,2.7f,2,new(.42f,3.2f,.42f)).Sweep(origin,half,ray,ref distance))closest=stop.At;
            if(Box(-.5f,.92f,3,new(1.3f,.15f,.7f)).Sweep(origin,half,ray,ref distance))closest=stop.At;
            if(Box(-1,1.6f,3,new(.62f,.58f,.57f)).Sweep(origin,half,ray,ref distance))closest=stop.At;
            if(Box(.12f,1.4f,3,new(.28f,.34f,.38f)).Sweep(origin,half,ray,ref distance))closest=stop.At;
        }
        return closest;
    }
    public RailHit? RailTarget(ExplorerState player)=>RailTarget(player,out _);
    public RailHit? RailTarget(ExplorerState player,out Cell? bay){
        bay=null;
        if(railGrid.Count==0 && freightStops.Count==0)return null;
        var block=player.Trace(this,out float reach);
        var hit=RailSweepHit(player.Eye(),default,player.Direction(),ref reach);
        bay=BaySweep(player.Eye(),default,player.Direction(),ref reach);
        if(bay!=null)return null;
        if(hit!=null)return hit;
        if(block is {Kind:Tile.Flagstone} pad && Routes.FirstOrDefault(r=>r.Rail && (r.From==pad.Target || r.To==pad.Target)) is {} line)
            return new(line,false);
        return null;
    }
}
