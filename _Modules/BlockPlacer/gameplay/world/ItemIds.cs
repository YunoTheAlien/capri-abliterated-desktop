using System.Text;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Every item and device is named mod:use:form:variant, as "base:wood:log:spruce" or
// "base:cooking:oven:plain". The same grammar names a connection's type; the refID
// and the player's name belong to one placed piece, never to the id (chapter 60,
// item naming). Saves will keep Hash, which never depends on load order.
public readonly record struct ItemId(string Mod,string Use,string Form,string Variant)
{
    public override string ToString()=>$"{Mod}:{Use}:{Form}:{Variant}";
    // FNV-1a over the id text: the same id gives the same number on every machine.
    public ulong Hash{get{
        ulong h=14695981039346656037;
        foreach(var b in Encoding.UTF8.GetBytes(ToString())){h^=b;h*=1099511628211;}
        return h;
    }}
    public static ItemId Parse(string text){
        var s=text.Trim().Split(':');
        if(s.Length!=4 || !s.All(Items.Word))throw new FormatException("An id is mod:use:form:variant in lower case: "+text);
        return new(s[0],s[1],s[2],s[3]);
    }
}

// A pattern is four slots and optional tags: "-:wood:-:- !#furniture".
// A slot is "-" (any), a word, words joined by "|", any of those after "!" (not),
// or "$name", which matches anything and holds it: "-:wood:log:$v" then
// "base:wood:plank:$v" keeps the species, as a $ locks a cell in a spreadsheet.
public sealed class ItemPattern
{
    readonly record struct Slot(string? Capture,string[]? Words,bool Not);
    readonly Slot[] slots;
    readonly (string Tag,bool Not)[] tags;
    public string Text{get;}
    ItemPattern(string text,Slot[] slots,(string,bool)[] tags){Text=text;this.slots=slots;this.tags=tags;}
    public override string ToString()=>Text;
    public static ItemPattern Parse(string text){
        var parts=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length==0)throw new FormatException("An empty pattern");
        // @group is shorthand for an ingredient with any ID and one required tag.
        if(parts.Length==1 && parts[0].StartsWith('@') && Items.Word(parts[0][1..]))
            parts=["-:-:-:-","#"+parts[0][1..]];
        var s=parts[0].Split(':');
        if(s.Length!=4)throw new FormatException("A pattern has four slots, mod:use:form:variant: "+text);
        var slots=s.Select(raw=>{
            if(raw=="-")return new Slot(null,null,false);
            if(raw.StartsWith('$') && Items.Word(raw[1..]))return new Slot(raw[1..],null,false);
            bool not=raw.StartsWith('!');
            var words=(not?raw[1..]:raw).Split('|');
            if(!words.All(Items.Word))throw new FormatException("Unknown slot "+raw+" in "+text);
            return new Slot(null,words,not);
        }).ToArray();
        var tags=parts.Skip(1).Select(t=>{
            bool not=t.StartsWith("!#");
            if(!not && !t.StartsWith('#') || !Items.Word(t[(not?2:1)..]))throw new FormatException("A tag is #word or !#word: "+t);
            return (t[(not?2:1)..],not);
        }).ToArray();
        return new(text,slots,tags);
    }
    // A capture already held must match again, so "$v" twice asks for one species.
    public bool Match(ItemId id,IReadOnlyCollection<string> itemTags,Dictionary<string,string>? held=null){
        string[] have=[id.Mod,id.Use,id.Form,id.Variant];
        Dictionary<string,string>? taken=null;
        for(int i=0;i<4;i++){
            var slot=slots[i];
            if(slot.Capture is {} name){
                if(held!=null && held.TryGetValue(name,out var was) || taken!=null && taken.TryGetValue(name,out was)){
                    if(was!=have[i])return false;
                }else (taken??=[])[name]=have[i];
            }else if(slot.Words is {} words && words.Contains(have[i])==slot.Not)return false;
        }
        foreach(var (tag,not) in tags)if(itemTags.Contains(tag)==not)return false;
        if(held!=null && taken!=null)foreach(var (k,v) in taken)held[k]=v;
        return true;
    }
    // An output names one real id: every slot a single word or a held capture.
    public ItemId Fill(IReadOnlyDictionary<string,string> held){
        var s=slots.Select((slot,i)=>slot.Capture is {} name?held.TryGetValue(name,out var v)?v:throw new FormatException("$"+name+" holds nothing in "+Text):
            slot.Words is [var one] && !slot.Not?one:throw new FormatException("An output slot needs one word: "+Text)).ToArray();
        return new(s[0],s[1],s[2],s[3]);
    }
}

public static class Items
{
    public const int Grammar=1;
    // A placeholder keeps the id of a saved item whose mod is gone: shown as unknown, never used, saved back as it was.
    public sealed record Entry(ItemId Id,Tile? Tile,string[] Tags,bool Placeholder=false);
    // Base tiles stay below this; each mod item takes the next number from here as it loads. A number holds only in
    // this session: saves keep the id behind each one (Table, Map).
    public const ushort ModStart=0x8000;
    static int next=ModStart;
    static readonly Dictionary<Tile,Entry> byTile=[];
    static readonly Dictionary<ItemId,Entry> byId=[];
    static readonly Dictionary<ulong,ItemId> byHash=[];
    static readonly Dictionary<ItemId,ItemId> renamed=[];
    static readonly Dictionary<(int Slot,string Word),string> aliases=[];
    static readonly HashSet<string> uses=[],forms=[];
    static readonly List<string> warnings=[];
    static readonly Dictionary<string,Entry[]> found=[];
    static readonly object gate=new();
    public static bool Word(string w)=>w.Length>0 && w.All(c=>c is >='a' and <='z' or >='0' and <='9' or '_');
    static Items(){
        if(Enum.GetValues<Tile>().Any(IsMod))throw new InvalidOperationException("A base tile reached the mod numbers");
        Load("base",BaseTable);
        // Tiles the table does not name yet keep a plain id from their own name.
        foreach(var t in Enum.GetValues<Tile>())
            if(t!=Air && !byTile.ContainsKey(t))Add(new(new("base","item",Snake(t.ToString()),"plain"),t,[]));
        uses.UnionWith(byId.Keys.Select(i=>i.Use));
        forms.UnionWith(byId.Keys.Select(i=>i.Form));
    }
    static string Snake(string name){
        var b=new StringBuilder();
        for(int i=0;i<name.Length;i++){
            if(char.IsUpper(name[i]) && i>0 && !char.IsUpper(name[i-1]))b.Append('_');
            else if(char.IsDigit(name[i]) && i>0 && !char.IsDigit(name[i-1]))b.Append('_');
            b.Append(char.ToLowerInvariant(name[i]));
        }
        return b.ToString();
    }
    static void Put(Entry e){byId[e.Id]=e;if(e.Tile is {} t)byTile[t]=e;}
    static void Drop(Entry e){byId.Remove(e.Id);byHash.Remove(e.Id.Hash);if(e.Tile is {} t)byTile.Remove(t);}
    static void Add(Entry e){
        if(byId.ContainsKey(e.Id))throw new InvalidDataException("Two items share "+e.Id);
        if(byHash.TryGetValue(e.Id.Hash,out var other))throw new InvalidDataException("Hash shared by "+e.Id+" and "+other);
        byId[e.Id]=e;byHash[e.Id.Hash]=e.Id;
        if(e.Tile is {} t)byTile[t]=e;
    }
    // One table format for the base game and every mod. Lines:
    //   item <Tile or -> use:form:variant #tag ...   (the loader puts the mod first)
    //   alias use|form <their word> <standard word>
    //   rename <old id> <new id>
    //   change <id> #tag !#tag ...   adds or drops tags on any mod's item, the base game's included
    //   remove <id>                  takes away a mod's own item; the game's own items stay
    // A mod cannot name another mod's items: its prefix comes from the loader.
    public static IReadOnlyList<string> Load(string mod,string table){
        if(!Word(mod))throw new FormatException("A mod name is one lower-case word: "+mod);
        var before=warnings.Count;
        List<Action> undo=[];
        lock(gate)try{
            found.Clear();
            foreach(var raw in table.Split('\n')){
                var line=raw.Split("//")[0].Trim();
                if(line.Length==0)continue;
                var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                switch(p[0]){
                    case "grammar" when p.Length==2:
                        if(int.Parse(p[1])>Grammar)throw new InvalidDataException(mod+" needs item grammar "+p[1]);
                        break;
                    case "alias" when p.Length==4 && p[1] is "use" or "form" && Word(p[2]) && Word(p[3]):
                        aliases[(p[1]=="use"?1:2,p[2])]=p[3];
                        break;
                    case "rename" when p.Length==3:
                        renamed[ItemId.Parse(p[1])]=ItemId.Parse(p[2]);
                        break;
                    case "item" when p.Length>=3:
                        if(p[1]!="-" && mod!="base")throw new InvalidDataException(mod+" cannot name the base tile "+p[1]);
                        Tile? tile=p[1]=="-"?null:Enum.Parse<Tile>(p[1]);
                        var s=p[2].Split(':');
                        if(s.Length!=3)throw new FormatException("An item line names use:form:variant: "+line);
                        var id=new ItemId(mod,Alias(1,s[0]),Alias(2,s[1]),s[2]);
                        if(!Word(id.Use) || !Word(id.Form) || !Word(id.Variant))throw new FormatException("Words are lower case: "+line);
                        if(mod!="base" && uses.Count>0){
                            if(!uses.Contains(id.Use))warnings.Add(mod+": new use word "+id.Use+" ("+id+")");
                            if(!forms.Contains(id.Form))warnings.Add(mod+": new form word "+id.Form+" ("+id+")");
                        }
                        var tags=p.Skip(3).Select(t=>t.StartsWith('#') && Word(t[1..])?t[1..]:throw new FormatException("A tag is #word: "+t)).ToArray();
                        // A mod item takes the next mod number, or the one its placeholder held, so the world keeps it.
                        int numbered=next;
                        if(byId.GetValueOrDefault(id) is {Placeholder:true} held){
                            Drop(held);tile=held.Tile;
                            undo.Add(()=>Add(held));
                        }
                        tile??=Number();
                        Add(new(id,tile,tags));
                        undo.Add(()=>{Drop(byId[id]);next=numbered;});
                        break;
                    case "change" when p.Length>=3:
                        var was=Live(ItemId.Parse(p[1]))??throw new KeyNotFoundException("No item "+p[1]);
                        var kept=was.Tags.ToList();
                        foreach(var t in p.Skip(2)){
                            if(t.StartsWith("!#") && Word(t[2..]))kept.Remove(t[2..]);
                            else if(t.StartsWith('#') && Word(t[1..])){if(!kept.Contains(t[1..]))kept.Add(t[1..]);}
                            else throw new FormatException("A change is #tag or !#tag: "+t);
                        }
                        Put(was with {Tags=kept.ToArray()});
                        undo.Add(()=>Put(was));
                        break;
                    case "remove" when p.Length==2:
                        var gone=Live(ItemId.Parse(p[1]))??throw new KeyNotFoundException("No item "+p[1]);
                        if(gone.Tile is {} gameTile && !IsMod(gameTile))throw new InvalidDataException(mod+" cannot remove the game item "+p[1]+"; drop its tags or replace its recipe");
                        Drop(gone);
                        undo.Add(()=>Add(gone));
                        break;
                    default:throw new FormatException("Unknown item table line: "+line);
                }
            }
        }catch{
            // A table loads whole or not at all.
            for(int i=undo.Count-1;i>=0;i--)undo[i]();
            found.Clear();
            warnings.RemoveRange(before,warnings.Count-before);
            throw;
        }
        return warnings.Skip(before).ToList();
    }
    public const string TableFile="items.txt";
    static Tile Number()=>next<=ushort.MaxValue?(Tile)next++:throw new InvalidDataException("No mod numbers left");
    static Entry? Live(ItemId id)=>Find(id) is {Placeholder:false} e?e:null;
    public static bool IsMod(Tile t)=>(ushort)t>=ModStart;
    // A tile the game knows: a base tile, or a mod number given out in this session (placeholders included).
    public static bool Known(Tile t)=>IsMod(t)?byTile.ContainsKey(t):Enum.IsDefined(t);
    public static bool Placeholder(Tile t)=>byTile.TryGetValue(t,out var e) && e.Placeholder;
    // A mod item's name until mods give names: its variant and form, as "Redwood log".
    public static string Label(Tile t){
        if(!byTile.TryGetValue(t,out var e))return IsMod(t)?"Unknown item":t.ToString();
        if(e.Placeholder)return "Unknown item ("+e.Id+")";
        var name=(e.Id.Variant=="plain"?e.Id.Form:e.Id.Variant+" "+e.Id.Form).Replace('_',' ');
        return char.ToUpperInvariant(name[0])+name[1..];
    }
    // The id behind each mod number a save holds, for its table.
    public static ModItem[] Table(IEnumerable<Tile> used){
        lock(gate)return used.Where(t=>IsMod(t) && byTile.ContainsKey(t)).Distinct().Order().Select(t=>new ModItem((ushort)t,byTile[t].Id.ToString())).ToArray();
    }
    // A save's numbers onto this session's, renames followed. An id no loaded mod has becomes a placeholder.
    public static Dictionary<ushort,Tile> Map(ModItem[]? table){
        Dictionary<ushort,Tile> map=[];
        lock(gate)foreach(var item in table??[]){
            if(item==null || item.Number<ModStart || map.ContainsKey(item.Number))throw new InvalidDataException("Invalid mod number table");
            ItemId id;
            try{id=ItemId.Parse(item.Id??"");}catch(FormatException e){throw new InvalidDataException("Invalid mod item id",e);}
            if((Find(id)??byId.GetValueOrDefault(id)) is not {Tile:{} t})Add(new(id,t=Number(),[],true));
            map[item.Number]=t;
        }
        return map;
    }
    static string Alias(int slot,string word)=>aliases.TryGetValue((slot,word),out var w)?w:word;
    public static ItemId Id(Tile t)=>byTile.TryGetValue(t,out var e)?e.Id:throw new KeyNotFoundException("No id for "+t);
    public static IReadOnlyCollection<string> Tags(Tile t)=>byTile.TryGetValue(t,out var e)?e.Tags:[];
    public static bool Has(Tile t,string tag)=>Tags(t).Contains(tag);
    // Old ids follow the rename table, so a renamed item still loads.
    public static Entry? Find(ItemId id){
        for(int hops=0;renamed.TryGetValue(id,out var next) && hops<16;hops++)id=next;
        return byId.GetValueOrDefault(id);
    }
    public static Entry? FromHash(ulong hash)=>byHash.TryGetValue(hash,out var id)?byId[id]:null;
    public static bool Matches(Tile t,string pattern)=>byTile.TryGetValue(t,out var e) && ItemPattern.Parse(pattern).Match(e.Id,e.Tags);
    public static Entry[] All(string pattern){
        lock(gate){
            if(found.TryGetValue(pattern,out var known))return known;
            var p=ItemPattern.Parse(pattern);
            // Raw forms first, so a payment spends logs and stone before any shaped piece;
            // precious ones last, so starwood goes only when nothing else will do.
            var all=byId.Values.Where(e=>!e.Placeholder && p.Match(e.Id,e.Tags)).OrderBy(e=>e.Tags.Contains("precious")?1:0).ThenBy(e=>e.Tags.Contains("raw")?0:1)
                .ThenBy(e=>e.Tile is {} t?(int)t:int.MaxValue).ToArray();
            return found[pattern]=all;
        }
    }
    // A pattern that names nothing is a mistake, never an empty cost. A mod item counts once it can be shown (ModArt.HasArt).
    public static Tile[] Of(string pattern){
        var tiles=All(pattern).Where(e=>e.Tile is {} t && (!IsMod(t) || ModArt.HasArt(t))).Select(e=>e.Tile!.Value).ToArray();
        return tiles.Length>0?tiles:throw new ArgumentException("No item matches "+pattern);
    }
    public static IReadOnlyList<string> Warnings=>warnings;

    // The base table. Tiles not listed keep base:item:<name>:plain until named here.
    // Variants are lower case; "plain" where a piece has no material of its own.
    static string BaseTable=>"grammar 1\n"+string.Join('\n',BaseLines());
    static IEnumerable<string> BaseLines(){
        string[] trunks=["oak","birch","cedar","aspen","pine","ironwood","rubber","cherry","jungle","myrtle","ironbark","dead"];
        for(int i=0;i<trunks.Length;i++)yield return $"item {(Tile)((int)OakTrunk+i)} wood:log:{trunks[i]} #raw #fuel";
        // The first log blocks, from before the forest trunks.
        yield return "item Log wood:log:oak_classic #raw #fuel";
        yield return "item Birch wood:log:birch_classic #raw #fuel";
        yield return "item Starwood wood:log:starwood #raw #fuel #precious";
        yield return "item Planks wood:plank:oak #fuel";
        yield return "item Stick wood:stick:plain #fuel";
        yield return "item Bark wood:bark:plain #fuel";
        // Building pieces are spent as wood. The other finishes are furniture and never are.
        string[] pieces=["Frame","Boards","EndGrain","Floor","Infill","Plaster","LeftBrace","RightBrace","Stairs","Slab",
            "Post","Beam","BeamEnd","Trim","Rail","Shutter","Lattice","Shingles","Runner"];
        foreach(var t in Enum.GetValues<Tile>()){
            var name=t.ToString();
            foreach(var (prefix,variant) in new[]{("DecorOak","oak"),("DecorBirch","birch"),("DecorStar","starwood")})
                if(name.StartsWith(prefix) && name.Length>prefix.Length && char.IsUpper(name[prefix.Length])){
                    var piece=name[prefix.Length..];
                    yield return $"item {t} wood:{Snake(piece)}:{variant}"+(pieces.Contains(piece)?"":" #furniture");
                }
        }
        yield return "item Stone stone:block:stone #raw";
        yield return "item Cobble stone:cobble:stone #raw";
        yield return "item Pebble stone:pebble:stone #raw";
        yield return "item LooseGravel stone:gravel:stone #raw";
        yield return "item GrottoStone stone:block:grotto #raw";
        yield return "item Flagstone stone:flagstone:stone";
        yield return "item Brick stone:brick:clay";
        yield return "item DecorStoneSlab stone:slab:stone";
        yield return "item DecorStoneStairs stone:stairs:stone";
        yield return "item Dirt dirt:block:dirt #raw";
        yield return "item Litter item:litter:plain #organic_waste";
        yield return "item VineScraps plant:scraps:vine #organic_waste";
        yield return "item BurntLog wood:burnt:log #raw";
        yield return "item WoodAsh item:ash:wood #raw #nouncraft";
        yield return "item Limestone rock:stone:limestone #raw";
        yield return "item Chalk item:chalk:plain";
        yield return "item JungleVine plant:vine:jungle";
        yield return "item RawIron metal:ore:iron #raw";
        yield return "item RawCopper metal:ore:copper #raw";
        yield return "item RawGold metal:ore:gold #raw #precious";
        yield return "item IronIngot metal:ingot:iron";
        yield return "item CopperIngot metal:ingot:copper";
        yield return "item GoldIngot metal:ingot:gold #precious";
        yield return "item Steel metal:ingot:steel";
        yield return "item Tin stone:ore:tin";
        yield return "item RawTin metal:ore:tin #raw";
        yield return "item TinGrit metal:grit:tin";
        yield return "item TinIngot metal:ingot:tin";
        yield return "item Zinc stone:ore:zinc";
        yield return "item RawZinc metal:ore:zinc #raw";
        yield return "item ZincGrit metal:grit:zinc";
        yield return "item ZincIngot metal:ingot:zinc";
        yield return "item Silver stone:ore:silver";
        yield return "item RawSilver metal:ore:silver #raw";
        yield return "item SilverGrit metal:grit:silver";
        yield return "item SilverIngot metal:ingot:silver";
        yield return "item Nickel stone:ore:nickel";
        yield return "item RawNickel metal:ore:nickel #raw";
        yield return "item NickelGrit metal:grit:nickel";
        yield return "item NickelIngot metal:ingot:nickel";
        yield return "item Bronze metal:ingot:bronze #alloy";
        yield return "item Brass metal:ingot:brass #alloy";
        yield return "item Electrum metal:ingot:electrum #alloy";
        yield return "item Cupronickel metal:ingot:cupronickel #alloy";
        yield return "item NickelSilver metal:ingot:nickel_silver #alloy";
        yield return "item RoseGold metal:ingot:rose_gold #alloy";
        yield return "item IronGrit metal:grit:iron";
        yield return "item CopperGrit metal:grit:copper";
        yield return "item GoldGrit metal:grit:gold #precious";
        yield return "item IronGear metal:gear:iron";
        yield return "item CastGear metal:gear:cast";
        yield return "item WoodGear wood:gear:plain";
        yield return "item CoalPiece fuel:coal:plain #fuel #raw";
        yield return "item Charcoal fuel:charcoal:plain #fuel #nouncraft";
        yield return "item Coke fuel:coke:plain #fuel #nouncraft";
        yield return "item FuelPortion fuel:portion:plain #fuel #nouncraft";
        yield return "item ChestTrolley tool:trolley:chest";
        yield return "item PackedTrain rail:vehicle:train";
        yield return "item PackedCart rail:vehicle:cart";
        yield return "item Retort tool:retort:firebrick";
        yield return "item SealingPitch item:pitch:sealing #nouncraft";
        // Devices: the use they serve, then what they are. A connection's type is this id.
        yield return "item Oven cooking:oven:plain";
        yield return "item Table crafting:table:plain";
        yield return "item JoinerBench crafting:joiner_bench:plain";
        yield return "item Stonecutter crafting:stonecutter:plain";
        yield return "item MatterForge crafting:matter_forge:plain";
        yield return "item Forge smelting:forge:plain";
        yield return "item Crucible smelting:crucible:plain";
        yield return "item Anvil smithing:anvil:plain";
        yield return "item SolderBench electronics:solder_bench:plain";
        yield return "item EtchingTank electronics:etching_tank:plain";
        yield return "item Chest storage:chest:wood";
        foreach(var tier in CapacityRack.Tiers)
            yield return $"item {tier.Item} storage:rack:{tier.Name.ToLowerInvariant().Replace(' ','_')}";
        yield return "item FuelSaver engine:upgrade:economiser";
        yield return "item SoulConverter soul:converter:lantern";
        yield return "item SoulEngine engine:upgrade:soul";
        yield return "item ChargedCrystal soul:crystal:charged";
        yield return "item SoulBattery soul:battery:standard";
        yield return "item RadiantBattery soul:battery:radiant";
        yield return "item TrainMotor rail:upgrade:motor";
        yield return "item TrainTank rail:upgrade:tank";
        yield return "item ProgramBlock control:program_block:plain";
    }
}
