using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// The two thin bands are dyed facing. Keep a stone identity all the way
// through construction, repair and salvage. Never place mineral deposits.
internal static class WorkplaceStone
{
    static readonly BlockDesign[] edges=[Edge("iron"),Edge("gold"),Edge("diamond")];
    static BlockDesign Edge(string trim){
        var boxes=BoundaryParts.Preview(LargeBricks,new("siltstone",trim,Inlay:true))[default];
        return new(boxes.Select(box=>box.Part with{Colour=box.Skin switch{
            var skin when skin.StartsWith('#')=>Convert.ToUInt32(skin[1..],16),
            "yard/siltstone/smooth"=>0x716e68u,_=>0x86827au
        }}).ToArray());
    }
    // Fired tile slopes and cap share the workshop stair and ridge profiles.
    static readonly BlockDesign[] tiles=[TileCourse("roofL"),TileCourse("ridge"),TileCourse("roofR")];
    static BlockDesign TileCourse(string key)=>new(ColonyBlocks.Design(ColonyBlocks.ForPlot(key,0)).Parts
        .Select(p=>p with{Colour=key=="ridge"?0xa54228u:0xcb562eu}).ToArray());
    internal static BlockDesign Roof(int x)=>tiles[Math.Sign(x)+1];
    internal static bool Finished(BlockDesign design)=>edges.Contains(design) || tiles.Contains(design);
    static readonly BlockDesign[] pennants=[Pennant(0xbcae93),Pennant(0xa8b0b1),Pennant(0xffdc76),Pennant(0x7fe6ef)];
    internal static BlockDesign Mark(int level)=>pennants[level-2];
    internal static bool Marked(BlockDesign d)=>pennants.Contains(d);
    static BlockDesign Pennant(uint colour){
        var parts=new List<DesignPart>();
        void Strip(int x,int y,int z,int w,int h,int depth,uint tint)=>parts.Add(new(
            new Vector3(x+w*.5f,y+h*.5f,z+depth*.5f)/16,new Vector3(w,h,depth)/16,Quaternion.Identity,tint,0));
        Strip(7,14,0,2,2,8,0x473629);
        Strip(0,14,6,16,2,2,0x473629);
        Strip(2,4,6,12,10,1,colour);
        Strip(4,2,6,8,2,1,colour);
        Strip(6,0,6,4,2,1,colour);
        Strip(5,8,7,6,2,1,0x433c42);
        Strip(7,6,7,2,2,1,0x433c42);
        Strip(7,10,7,2,2,1,0x433c42);
        return new(parts.ToArray());
    }
    internal static BlockDesign Facing(int tier)=>tier>=3?edges[tier-3]:ColonyBlocks.Shape(DecorMasonry);
    internal static BlockDesign Dress(ColonyChoice choice,int y,int tier){
        if(tier<2 || y<0)return ColonyBlocks.Design(choice);
        return choice.Key switch{
            "wall" or "H" or "braceL" or "braceR" or "E"=>ColonyBlocks.Shape(DecorMasonry),
            "D" when y%4==3=>Facing(tier),
            "D" or "F"=>ColonyBlocks.Shape(DecorStone),
            "brick" when y==0=>Facing(tier),
            "underL"=>ColonyBlocks.Design(new("brickStep",0,(choice.Turns+1)%4,true)),
            _=>ColonyBlocks.Design(choice)
        };
    }
}

public sealed partial class VillagePlan
{
    public static bool Workplace(int id)=>id>=Colony && id<Names.Length && !Residential(id);
    public static int MaxLevel(int id)=>Workplace(id)?5:3;
    public static string Tier(int id,int level)=>Workplace(id)?level switch{
        1=>"Wood",2=>"Stone",3=>"Iron edge",4=>"Gold edge",_=>"Diamond edge"
    }:"Level "+level;
    // Outside the delivery lane. A worker faces their bench from the porch.
    internal static readonly int[] BenchX=[-3,3,-5,5];
    static Tile Bench(int design,int index)=>Suggested(design) switch{
        3=>index%2==0?Anvil:HandStone,
        6=>Stonecutter,7 or 11=>JoinerBench,12=>HandStone,_=>Table
    };
}
