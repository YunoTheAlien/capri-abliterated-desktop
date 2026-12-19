using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// The cutting edge takes the wear. A tighter binding reduces wear per job;
// changing the handle never erases damage. Units are internal, not seconds.
public readonly record struct ToolStats(Tile Head,int StrikeMs,int Remaining,int Maximum,int Cost)
{
    internal static (int Time,int Life) Edge(Tile head)=>head switch{
        FlintPickHead=>(870,640),CopperPickHead=>(640,1120),IronPickHead=>(465,1920),
        SteelPickHead=>(355,3200),RunedPickHead=>(260,5120),
        FlintAxeHead=>(680,640),IronAxeHead=>(415,1920),
        SteelAxeHead=>(310,3200),RunedAxeHead=>(230,5120),
        _=>default
    };
    public static bool Modular(Tile item)=>item is Pick or IronPick or Hatchet;
    internal static ToolStats? For(Tile tool,FittedPart head,Tile binding,Tile handle){
        var (time,life)=Edge(head.Item);
        if(!Modular(tool) || life==0)return null;
        int cost=binding switch{Fibre=>8,Litter=>12,CopperWire=>7,_=>10};
        if(handle==SwordGrip)time=time*9/10;
        int Uses(int units)=>(units+cost-1)/cost;
        return new(head.Item,time,Uses(life-head.Wear),Uses(life),cost);
    }
}

public sealed partial class ExplorerState
{
    bool UseEdge(){
        if(Fitted(Held()) is not {Tool:{} stats,Inputs:{} parts} tool)return true;
        if(stats.Remaining==1)return RecoverParts(tool.Item,parts[1..]);
        var head=parts[0] with {Wear=parts[0].Wear+stats.Cost};
        FittedStock.UpdateFirst(Bag,tool with {Inputs=[head,parts[1],parts[2]]});
        return true;
    }

    static Formula HandTool(Tile station,int time,params Tile[] heads)=>
        new(station,1,time,new(1,heads),new(1,Bark,Fibre,Litter,CopperWire),new(1,Stick,SwordGrip));

    // The preview reads the next actual head, not just its inventory label.
    public static ToolStats? PreviewTool(Tile tool,Formula recipe,Sources stock){
        if(!ToolStats.Modular(tool))return null;
        var slot=recipe.Parts[0];
        var first=stock.Take(slot,1).FirstOrDefault();
        var head=first.Store==null?new FittedPart(slot.Choices[0]):
            FittedStock.First(first.Store,first.Item)??new FittedPart(first.Item);
        return ToolStats.For(tool,head,stock.First(recipe.Parts[1]),stock.First(recipe.Parts[2]));
    }
}
