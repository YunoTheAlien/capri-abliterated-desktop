using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Save only a link to the original print and a transform. The actual blocks
// are the record of work, including any built or mined by the other explorer.
public sealed record ConstructionGuide(int Owner,string Name,Cell Origin,int Turn)
{
    public StructurePrint? Resolve(ExplorerState[] players){
        if((uint)Owner>=players.Length || (uint)Turn>3 || !Valley.Inside(Origin))return null;
        var print=players[Owner].Prints.Find(p=>p.Name==Name);
        if(print==null || !Valley.Inside(Origin+print.Size(Turn)+new Cell(-1,-1,-1)))return null;
        return print;
    }
}

// One requested block. The explorer who owns the guide supplies the
// material only after the companion has walked into reach and swung.
public sealed class ConstructionHelp(ConstructionGuide guide,Valley.Unbuilt part)
{
    int approachTime,workTime;
    public Valley.Unbuilt Part=>part;
    public bool Swinging=>workTime>0;
    public bool Advance(Valley land,ExplorerState[] players,int ms,out string? issue){
        var leader=players[0];var friend=players[1];
        issue=null;
        if(leader.Held()!=BuilderHammer || !ReferenceEquals(leader.Construction,guide) ||
            !friend.Joined || friend.WaitHere || Vector3.DistanceSquared(friend.Feet,leader.Feet)>32*32 ||
            Vector3.DistanceSquared(part.At.Centre,leader.Feet)>32*32)issue="Help paused";
        else if(land.Block(part.At)!=Air || land.Warded(part.At))issue="The site changed";
        else if((approachTime+=ms)>15000)issue="No clear approach";
        else if(!friend.ApproachWork(land,part.At,ms*.001f)){workTime=0;return false;}
        else if((workTime+=ms)<300)return false;
        else issue=land.FitBlock(players,0,guide,part,true);
        return true;
    }
}

public sealed partial class ExplorerState
{
    [System.Text.Json.Serialization.JsonInclude]
    public ConstructionGuide? Construction {get;internal set;}
    public void RemoveGuide()=>Construction=null;
}

public sealed partial class Valley
{
    public readonly record struct Unbuilt(Cell At,Tile Kind);
    public string? MarkGuide(ExplorerState[] players,int seat,StructurePrint print,Cell origin,int turn){
        if((uint)seat>=players.Length || players[seat].Construction!=null)return "Finish or remove your existing guide";
        if(ProjectPrint(players,seat,print,origin,turn,out _,true) is {} issue)return issue;
        int owner=Array.FindIndex(players,p=>p.Prints.Contains(print));
        players[seat].Construction=new(owner,print.Name,origin,turn);
        return null;
    }
    public IEnumerable<Unbuilt> Remaining(ExplorerState[] players,ConstructionGuide guide){
        if(guide.Resolve(players) is not {} plan)yield break;
        foreach(var (offset,kind) in plan.Layout(guide.Turn)){
            var at=guide.Origin+offset;
            if(Block(at)!=kind)yield return new(at,kind);
        }
    }
    internal static bool CanFitFrom(Valley land,ExplorerState worker,Cell at){
        var delta=at.Centre-worker.Eye();
        float length=delta.Length();
        if(length is <.01f or >5.5f)return false;
        worker.Trace(land,delta/length,out var reach);
        return reach>=length;
    }
    // Pick a visible lower block first. A wood shortage need not prevent
    // laying a stone footing. Helpers choose in walking range instead.
    public string? NextFit(ExplorerState[] players,int seat,bool helper,out Unbuilt target){
        target=default;
        if((uint)seat>=players.Length || players[seat].Held()!=BuilderHammer ||
            players[seat].Construction is not {} guide || guide.Resolve(players)==null)return "Resume your guide with the hammer";
        var builder=players[seat];
        if(helper && (seat!=0 || players.Length<2 || !players[1].Joined || players[1].WaitHere ||
            Vector3.DistanceSquared(players[1].Feet,builder.Feet)>32*32))return "Ask a nearby following companion";
        var worker=helper?players[1]:builder;
        var eye=worker.Eye();
        var forward=builder.Direction();
        float score=float.PositiveInfinity;
        string? blocked=null;
        Tile missing=Air;
        bool unfinished=false;
        foreach(var item in Remaining(players,guide)){
            unfinished=true;
            var at=item.At;
            var delta=at.Centre-eye;
            float distance=delta.Length();
            if(distance<.01f || distance>(helper?30:5.5f) || !helper && Vector3.Dot(forward,delta)<=0 ||
                helper && Vector3.DistanceSquared(at.Centre,builder.Feet)>32*32)continue;
            if(!builder.Creative && builder.Bag.GetValueOrDefault(item.Kind)<1){
                if(missing==Air)missing=item.Kind;
                continue;
            }
            float cost=(at.Y-guide.Origin.Y)*64+distance+(helper?0:8*(1-Vector3.Dot(forward,delta)/distance));
            if(cost>=score)continue;
            if(Block(at)!=Air){blocked="Clear the obstructing blocks";continue;}
            if(BrushSpace(at,Air,Touched(at),players) is {} issue){blocked=issue;continue;}
            if(!helper && !CanFitFrom(this,worker,at))continue;
            score=cost;target=item;
        }
        if(target.Kind!=Air)return null;
        if(!unfinished)return "Structure complete";
        return blocked??(missing!=Air?$"Need {missing} in your bag":"Move closer to an open side");
    }
    public string? FitBlock(ExplorerState[] players,int seat,ConstructionGuide guide,Unbuilt target,bool helper=false){
        if((uint)seat>=players.Length || !ReferenceEquals(players[seat].Construction,guide) ||
            players[seat].Held()!=BuilderHammer || guide.Resolve(players) is not {} print ||
            !print.Layout(guide.Turn).Any(t=>t.Kind==target.Kind && guide.Origin+t.Offset==target.At))
            return "The guide changed";
        var builder=players[seat];
        if(helper && (seat!=0 || players.Length<2 || !players[1].Joined || players[1].WaitHere ||
            Vector3.DistanceSquared(players[1].Feet,builder.Feet)>32*32 ||
            Vector3.DistanceSquared(target.At.Centre,builder.Feet)>32*32))return "Companion unavailable";
        if(Block(target.At)!=Air)return "The site changed";
        if(BrushSpace(target.At,Air,Touched(target.At),players) is {} error)return error;
        if(!CanFitFrom(this,helper?players[1]:builder,target.At))return "Move closer to an open side";
        if(!builder.Creative){
            if(builder.Bag.GetValueOrDefault(target.Kind)<1)return $"Need {target.Kind} in your bag";
            builder.Spend(target.Kind);
        }
        Set(target.At,target.Kind);
        builder.Built++;
        if(!Remaining(players,guide).Any())builder.RemoveGuide();
        return null;
    }
}
