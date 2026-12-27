using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Project on the selected polyline, even with a parallel track nearer the mouse.
    public static float ProjectTrack(Route line,float x,float z){
        float best=float.PositiveInfinity,along=0;
        for(int i=1;i<line.Path.Count;i++){
            var a=line.Path[i-1];var b=line.Path[i];
            var delta=new Vector2(b.X-a.X,b.Z-a.Z);
            var offset=new Vector2(x-a.X,z-a.Z);
            float u=Math.Clamp(Vector2.Dot(offset,delta)/delta.LengthSquared(),0,1);
            float gap=(offset-delta*u).LengthSquared();
            if(gap>=best)continue;
            best=gap;along=line.DistanceAt(i-1)+u*(line.DistanceAt(i)-line.DistanceAt(i-1));
        }
        return along;
    }

    public readonly record struct TrackSite(float Along,FittingKind? Post,FreightStop? Bay);
    public TrackSite? NearestSite(Route line,float aim,FittingKind? post,bool left=false,ExplorerState? player=null){
        if(!line.Rail || !HasRoute(line) || !float.IsFinite(aim) || post==FittingKind.Pylon)return null;
        if(post!=null && line.Extras.Count+line.Pending.Count>=MaxFittings)return null;
        aim=Math.Clamp(aim,0,line.Length);
        float margin=post==null?line.HalfLength+2:1;
        // The first sample is continuous. Search outwards in both directions
        // only when the desired footprint or track clearance is occupied.
        for(int k=0;k<=Math.Ceiling(line.Length*4)*2;k++){
            float at=aim+((k+1)/2)*(k%2==1?-.25f:.25f);
            if(at<margin || at>line.Length-margin)continue;
            if(Points(line).Any(p=>p.Value.Count>=3 && Math.Abs(p.Key-at)<margin+line.Width))continue;
            if(post is {} kind){
                if(line.Extras.Concat(line.Pending).Any(m=>m.Part.Kind!=FittingKind.Pylon && LeftPost(m.Part.Kind)==LeftPost(kind)
                    && Math.Abs(m.Part.Along-at)<1.25f))continue;
                if(MountRail(line,new(at,kind),false,true)==null)return new(at,kind,null);
            }else if(TrackBay(line,at,left,player) is {} bay)return new(at,null,bay);
        }
        return null;
    }

    public string? SnapPost(Route line,RailFitting part,bool remove=false){
        if(remove || part.Kind==FittingKind.Pylon)return FitRail(line,part,remove);
        return NearestSite(line,part.Along,part.Kind) is {} site?
            MountRail(line,new(site.Along,part.Kind),false,false,line.Circuit && line.Scheduled):"No clear space on this track";
    }

    FreightStop? TrackBay(Route line,float at,bool left,ExplorerState? player){
        var point=line.Along(at);
        var side=line.SideAt(at)*(left?-1:1);
        var cell=Cell.At(point-Vector3.UnitY);
        int face=Math.Abs(side.X)>Math.Abs(side.Z)?side.X<0?0:2:side.Z<0?1:3;
        var stop=new FreightStop(cell,face,CargoFlow.Both,line.From,line.To,at);
        if(Vector3.DistanceSquared(point,Dock(cell))>.32f ||
            Math.Abs(point.Y-Dock(cell).Y)>.12f ||
            Vector3.Dot(line.Axis(at-2),line.Axis(at+2))<.95f ||
            line.Sections.Any(s=>s.Start<=at+line.HalfLength && s.End>=at-line.HalfLength))return null;
        foreach(var p in stop.Base()){
            if(!Inside(p) || Block(p) is not (Air or Flagstone) || stopPads.ContainsKey(p) || OnTrack(p) ||
                TransportBusy(p) || Reserved(p) || InBelt(p) || wheelCells.ContainsKey(p) ||
                player?.Touches(p)==true || Animals.Occupied(p))return null;
        }
        foreach(var p in new[]{stop.Pad(2),stop.Fuel+new Cell(0,-1,0),stop.Cargo+new Cell(0,-1,0)}){
            bool mast=p==stop.Pad(2);
            for(int i=1;i<=(mast?7:3);i++){
                var test=p+new Cell(0,i,0);
                if(!Inside(test) || Block(test)!=Air || Reserved(test) || InBelt(test) || wheelCells.ContainsKey(test) ||
                    OnTrack(test) && !(mast && line.Space.Contains(test) && reservedTrack.GetValueOrDefault(test)==1) ||
                    player?.Touches(test)==true || Animals.Occupied(test))return null;
            }
        }
        return stop;
    }

    public string? AddTrackBay(ExplorerState player,Route line,float along,bool left,out Cell at){
        at=default;
        if(!line.Rail || !HasRoute(line) || !float.IsFinite(along) || along<line.HalfLength+2 || along>line.Length-line.HalfLength-2 ||
            TrackBay(line,along,left,player) is not {} stop)return "No space for a bay";
        var floor=stop.Base().Where(p=>Block(p)==Air).ToArray();
        if(!player.Creative && player.Bag.GetValueOrDefault(Flagstone)<floor.Length)return $"Need {floor.Length} flagstone";
        foreach(var p in floor)Set(p,Flagstone);
        if(!player.Creative && floor.Length>0)player.Spend(Flagstone,floor.Length);
        at=stop.At;RegisterStop(stop);TrackChanged();CargoRevision++;
        return null;
    }
}
