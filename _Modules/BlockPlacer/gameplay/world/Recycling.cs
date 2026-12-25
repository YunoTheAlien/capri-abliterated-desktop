using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Recycling turns an item back into what it was made from, at the station it was
// built at (todo 145). Not picking up, and not Dismantle, which stays a full
// return with no station until the uncraft tab exists: a tab beside Craft and
// Parts where the item is dragged to a centre slot with the inventory shown.
// Until then this is the engine and its checks; nothing in the windows calls it.
public static class Recycling
{
    // About 70% for a simple item, less for each step of making below it, so a
    // graphics card gives back little. The tools the item was made with (a
    // soldering iron for a board) restore the full 70%, as desoldering does.
    public const double BaseRate=.70,StepLoss=.75;
    static readonly Dictionary<Tile,int> depths=[];
    internal static void Forget(){lock(depths)depths.Clear();}
    // Steps of making under an item: 0 for a raw material, 1 for planks from a log.
    public static int Depth(Tile item){
        lock(depths){
            if(depths.TryGetValue(item,out var known))return known;
            depths[item]=0; // a recipe loop counts as raw rather than recursing for ever
            // Only assembled parts add a step: a table of planks is one step, a board of chips more.
            int depth=Recyclable(item)?1+ExplorerState.Recipes[item].Parts.Select(p=>Depth(p.Choices[0])).DefaultIfEmpty(0).Max():0;
            return depths[item]=depth;
        }
    }
    // Materials (logs, planks, stone, ingots) and food are not taken apart, nor items made
    // several at a time: one plank cannot give back part of a log without a lucky roll beating the recipe.
    static readonly string[] materialForms=["log","plank","stick","bark","block","cobble","pebble","gravel","flagstone","brick","ore","ingot","grit","coal"];
    public static bool Recyclable(Tile item)=>ExplorerState.Recipes.TryGetValue(item,out var f) && f.Parts.Length>0 &&
        f.Output==1 && f.Yields==null && ExplorerState.Nourishment(item)==0 && !materialForms.Contains(Items.Id(item).Form) &&
        !Items.Has(item,"nouncraft");
    // The station named by the item's recipe; hand and work spot recipes recycle at hand.
    public static bool At(Tile item,Tile station)=>ExplorerState.Recipes.TryGetValue(item,out var f) &&
        (f.Station is Air or Spot || f.Station==station);
    public static double Rate(Tile item,IReadOnlyCollection<Tile> tools){
        if(!ExplorerState.Recipes.TryGetValue(item,out var f))return 0;
        if(f.Tools.Length>0 && f.Tools.All(tools.Contains))return BaseRate;
        return BaseRate*Math.Pow(StepLoss,Math.Max(0,Depth(item)-1));
    }
    // What one item gives back. Stored inputs (a fitted tool's actual head) come
    // back as they were; otherwise each part's first choice, the common one, so a
    // mixed recipe never upgrades to a rarer material. Fractions are rolled.
    public static Dictionary<Tile,int> Yield(Tile item,FittedPart? fitted,IReadOnlyCollection<Tile> tools,Random random){
        var back=new Dictionary<Tile,int>();
        if(!Recyclable(item))return back;
        var f=ExplorerState.Recipes[item];var rate=Rate(item,tools);
        IEnumerable<(Tile Item,double Count)> parts=fitted?.Inputs is {Length:>0} inputs
            ?inputs.GroupBy(p=>p.Item).Select(g=>(g.Key,(double)g.Count()))
            :f.Parts.Select(p=>(p.Choices[0],(double)p.Count));
        foreach(var (part,count) in parts){
            var share=count*rate;
            int n=(int)share+(random.NextDouble()<share-(int)share?1:0);
            if(n>0)back[part]=back.GetValueOrDefault(part)+n;
        }
        return back;
    }
}

public sealed partial class ExplorerState
{
    // For the uncraft tab to come: recycle one carried item at a station.
    public string? Recycle(Tile item,Tile station,Random? random=null){
        if(Creative || Bag.GetValueOrDefault(item)<=0)return "Nothing to recycle";
        if(!Recycling.Recyclable(item))return "Cannot be recycled";
        if(!Recycling.At(item,station))return "Recycle at "+Recipes[item].Station;
        var fitted=Fitted(item);
        var tools=Bag.Where(p=>p.Value>0).Select(p=>p.Key).ToArray();
        var back=Recycling.Yield(item,fitted,tools,random??Random.Shared);
        if(back.Any(p=>Bag.GetValueOrDefault(p.Key)>100000000-p.Value))return "No room";
        Spend(item);
        foreach(var (part,n) in back)Give(part,n);
        return null;
    }
}
