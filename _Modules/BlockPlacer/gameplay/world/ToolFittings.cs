using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Derived from the recorded recipe slots. Wear must not split the art cache.
public readonly record struct SwordHilt(bool Swept,bool Braided,bool Heavy);

// The cutting edge takes the wear. A tighter binding reduces wear per job;
// changing the handle never erases damage. Units are internal, not seconds.
public readonly record struct ToolStats(Tile Head,int StrikeMs,int Remaining,int Maximum,int Cost,int Damage=0)
{
    public SwordHilt Hilt {get;init;}
    internal static (int Time,int Life) Edge(Tile head)=>head switch{
        FlintPickHead=>(870,640),CopperPickHead=>(640,1120),IronPickHead=>(465,1920),
        SteelPickHead=>(355,3200),RunedPickHead=>(260,5120),
        FlintPoint=>(840,480),CopperPoint=>(760,800),IronPoint=>(680,1200),
        SteelPoint=>(600,1920),RunedPoint=>(520,2880),
        FlintHoeHead=>(460,640),CopperHoeHead=>(340,1120),IronHoeHead=>(245,1920),
        CopperShovelHead=>(310,1120),IronShovelHead=>(230,1920),
        SteelShovelHead=>(177,3200),RunedShovelHead=>(130,5120),
        FlintAxeHead=>(680,640),IronAxeHead=>(415,1920),
        SteelAxeHead=>(310,3200),RunedAxeHead=>(230,5120),
        CopperBlade=>(540,800),IronBlade=>(480,1440),SteelBlade=>(420,2400),RunedBlade=>(360,3600),
        _=>default
    };
    public static bool Modular(Tile item)=>item is Pick or IronPick or Shovel or Hoe or Spear or Hatchet or IronSword;
    internal static ToolStats Sword(FittedPart blade,Tile guard,Tile grip,Tile pommel){
        var (time,life)=Edge(blade.Item);
        int damage=blade.Item switch{CopperBlade=>3,SteelBlade=>5,RunedBlade=>6,_=>4};
        var hilt=new SwordHilt(guard==SweptGuard,grip==BraidedGrip,pommel==HeavyPommel);
        int cost=hilt.Swept?8:10;
        if(hilt.Braided)time=time*9/10;
        if(hilt.Heavy){damage++;time+=80;}
        int Uses(int units)=>(units+cost-1)/cost;
        return new(blade.Item,time,Uses(life-blade.Wear),Uses(life),cost,damage){Hilt=hilt};
    }
    internal static ToolStats? For(Tile tool,FittedPart head,Tile binding,Tile handle){
        var (time,life)=Edge(head.Item);
        if(!Modular(tool) || tool==IronSword || life==0)return null;
        int cost=binding switch{Fibre=>8,Litter=>12,CopperWire=>7,_=>10};
        if(handle==SwordGrip)time=time*9/10;
        int Uses(int units)=>(units+cost-1)/cost;
        int damage=tool==Spear?head.Item switch{RunedPoint=>6,SteelPoint=>5,IronPoint=>4,CopperPoint=>3,_=>2}:0;
        return new(head.Item,time,Uses(life-head.Wear),Uses(life),cost,damage);
    }
}

public sealed partial class ExplorerState
{
    // A transient recovery shared by this player's weapons, never saved as world time.
    long nextStrike;
    public bool ReadyToStrike()=>Environment.TickCount64>=nextStrike;
    internal int Attack(out string reason){
        reason="";
        var item=Held();
        bool ranged=item==MatterSpewer;
        if(!ranged && item is not (IronSword or Spear))return 1;
        if(!Creative && !Bag.ContainsKey(item)){reason="Not in pack";return 0;}
        long now=Environment.TickCount64;
        if(now<nextStrike){reason="Recovering";return 0;}
        if(ranged){
            if(!Creative && !Bag.ContainsKey(MatterCharge)){reason="Needs a matter charge";return 0;}
            if(!Creative)Spend(MatterCharge);
            nextStrike=now+650;
            return 7;
        }
        var stats=Creative?null:Fitted(item)?.Tool;
        if(stats!=null && !UseEdge()){reason="No room for fittings";return 0;}
        nextStrike=now+(stats?.StrikeMs??ToolStats.Edge(item==Spear?FlintPoint:IronBlade).Time);
        return stats?.Damage??(item==Spear?2:4);
    }

    bool UseEdge(){
        if(Fitted(Held()) is not {Tool:{} stats,Inputs:{} parts} tool)return true;
        if(stats.Remaining==1)return RecoverParts(tool.Item,parts[1..]);
        var head=parts[0] with {Wear=parts[0].Wear+stats.Cost};
        FittedStock.UpdateFirst(Bag,tool with {Inputs=[head,..parts[1..]]});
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
        if(tool==IronSword)return ToolStats.Sword(head,stock.First(recipe.Parts[1]),stock.First(recipe.Parts[2]),stock.First(recipe.Parts[3]));
        return ToolStats.For(tool,head,stock.First(recipe.Parts[1]),stock.First(recipe.Parts[2]));
    }
}
