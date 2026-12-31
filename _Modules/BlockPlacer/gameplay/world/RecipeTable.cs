using System.Text;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Recipes as data (chapter 60, item naming, plan item 4). One table format for every mod:
//   recipe <output id> <count> <milliseconds> at <station id or hand>
//   needs <count> <pattern> [or <pattern> ...]   one line per ingredient, choices in payment order
//   needs 4 @organic_waste                        any mixture of items tagged #organic_waste
//   tool <id>                                     carried, never spent
//   yields <id> <count>                           a variable batch: the output per unit of that first choice
//   change <output id> [count <n>] [time <ms>] [at <station id or hand>]
//                                                 then needs, tool or yields lines replace only those
// A recipe adds one for its output or replaces the one there; a change keeps every field it does not name, so
// two mods changing different fields both apply. Recipes are never removed, as stations and villagers look them up. Items in a recipe are game items, or a mod's
// items with an icon or a block (ModArt.cs).
public static class RecipeTable
{
    public const string TableFile="recipes.txt";
    static HashSet<Tile>? stations;

    public static string Write(Tile output,ExplorerState.Formula f){
        var b=new StringBuilder();
        b.Append("recipe ").Append(Items.Id(output)).Append(' ').Append(f.Output).Append(' ').Append(f.Milliseconds)
            .Append(" at ").Append(f.Station==Air?"hand":Items.Id(f.Station).ToString()).Append('\n');
        foreach(var part in f.Parts)
            b.Append("needs ").Append(part.Count).Append(' ').Append(string.Join(" or ",part.Choices.Select(c=>Items.Id(c).ToString())))
                .Append(part.Addition==Air?"":" limit-one "+Items.Id(part.Addition)).Append('\n');
        foreach(var tool in f.Tools)b.Append("tool ").Append(Items.Id(tool)).Append('\n');
        if(f.Yields!=null)
            foreach(var choice in f.Parts[0].Choices)b.Append("yields ").Append(Items.Id(choice)).Append(' ').Append(f.Yields[choice]).Append('\n');
        return b.ToString();
    }

    static readonly string[] Fields=["count","time","station","needs","tools","yields"];
    // Which mod last set each field of each recipe, for load.txt.
    static readonly Dictionary<(Tile,string),string> setBy=[];

    public static List<(Tile Output,ExplorerState.Formula Recipe)> Parse(string table)=>Read(table).Select(r=>(r.Output,r.Recipe)).ToList();
    // The whole table is read and checked before any recipe changes: one bad line and none of it loads.
    static List<(Tile Output,ExplorerState.Formula Recipe,string[] Set)> Read(string table){
        stations??=ExplorerState.Recipes.Values.Select(f=>f.Station).ToHashSet();
        List<(Tile,ExplorerState.Formula,string[])> read=[];
        Tile output=Air;ExplorerState.Formula? f=null;
        List<ExplorerState.Ingredient> parts=[];List<Tile> tools=[];Dictionary<Tile,int>? yields=null;
        HashSet<string> set=[];bool needs=false,tooled=false;
        void Close(){
            if(f==null)return;
            var done=f with {Parts=needs?parts.ToArray():f.Parts,Tools=tooled?tools.ToArray():f.Tools,Yields=yields??(needs?null:f.Yields)};
            if(done.Yields is {} y && (done.Parts.Length==0 || done.Parts[0].Choices.Any(c=>!y.ContainsKey(c)) || y.Keys.Any(k=>!done.Parts[0].Choices.Contains(k))))
                throw new FormatException("yields names each first choice of "+Items.Id(output)+" once");
            if(needs)set.Add("needs");
            if(tooled)set.Add("tools");
            if(yields!=null)set.Add("yields");
            read.Add((output,done,set.ToArray()));
            f=null;parts=[];tools=[];yields=null;set=[];needs=tooled=false;
        }
        Tile Station(string id){
            var station=id=="hand"?Air:Game(id);
            return stations!.Contains(station)?station:throw new FormatException("Not a station: "+id);
        }
        foreach(var raw in table.Split('\n')){
            var line=raw.Split("//")[0].Trim();
            if(line.Length==0)continue;
            var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            switch(p[0]){
                case "recipe" when p.Length==6 && p[4]=="at":
                    Close();
                    output=Game(p[1]);
                    if(read.Any(r=>r.Item1==output))throw new FormatException("Two recipes for "+p[1]);
                    f=new(Station(p[5]),Count(p[2]),Count(p[3]));
                    set.UnionWith(Fields);
                    break;
                case "change" when p.Length>=2 && p.Length%2==0:
                    Close();
                    output=Game(p[1]);
                    if(read.Any(r=>r.Item1==output))throw new FormatException("Two recipes for "+p[1]);
                    f=ExplorerState.Recipes.TryGetValue(output,out var was)?was:throw new FormatException("No recipe to change for "+p[1]);
                    for(int i=2;i<p.Length;i+=2){
                        f=p[i] switch{
                            "count"=>f with {Output=Count(p[i+1])},
                            "time"=>f with {Milliseconds=Count(p[i+1])},
                            "at"=>f with {Station=Station(p[i+1])},
                            _=>throw new FormatException("A change sets count, time or at: "+line)
                        };
                        if(!set.Add(p[i]=="at"?"station":p[i]))throw new FormatException("A change sets "+p[i]+" once: "+line);
                    }
                    break;
                case "needs" when p.Length>=3 && f!=null:
                    bool limited=p.Length>=5 && p[^2]=="limit-one";
                    var choices=string.Join(' ',p.Skip(2).Take(p.Length-(limited?4:2))).Split(" or ").SelectMany(Items.Of).Distinct().ToArray();
                    var part=new ExplorerState.Ingredient(Count(p[1]),choices);
                    if(limited){
                        var extra=Game(p[^1]);
                        if(part.Count<2 || part.Heat || choices.Length<2 || !choices.Contains(extra))
                            throw new FormatException("Invalid limited addition: "+line);
                        part=part with{Addition=extra};
                    }
                    parts.Add(part);
                    needs=true;
                    break;
                case "tool" when p.Length==2 && f!=null:
                    tools.Add(Game(p[1]));
                    tooled=true;
                    break;
                case "yields" when p.Length==3 && f!=null:
                    yields??=[];
                    if(!yields.TryAdd(Game(p[1]),Count(p[2])))throw new FormatException("yields names "+p[1]+" twice");
                    break;
                default:throw new FormatException("Unknown recipe line: "+line);
            }
        }
        Close();
        return read;
    }
    static int Count(string s)=>int.TryParse(s,out var n) && n>0?n:throw new FormatException("A count is a whole number above 0: "+s);
    // A mod's item joins recipes once it has an icon or is a block; placeholders never do.
    static Tile Game(string id)=>Items.Find(ItemId.Parse(id)) is {Tile:{} t,Placeholder:false} && (!Items.IsMod(t) || ModArt.HasArt(t))?t:
        throw new FormatException("Not a game item with a picture: "+id);

    public static IReadOnlyList<string> Load(string mod,string table){
        var read=Read(table);
        List<string> said=[];
        foreach(var (output,recipe,set) in read){
            var id=Items.Id(output);
            if(set.Length==Fields.Length)said.Add(mod+(ExplorerState.Recipes.ContainsKey(output)?": replaces the recipe for ":": adds a recipe for ")+id);
            else said.Add(mod+": changes "+string.Join(", ",set)+" of the recipe for "+id);
            // The later mod wins a field two mods set, and load.txt names both.
            foreach(var field in set){
                if(setBy.TryGetValue((output,field),out var other) && other!=mod)said.Add(mod+": sets "+field+" of "+id+" over "+other);
                setBy[(output,field)]=mod;
            }
            ExplorerState.SetRecipe(output,recipe);
        }
        Recycling.Forget();
        return said;
    }
}
