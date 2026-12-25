using System.Globalization;
using System.Text;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Creatures and their spawns as data (chapter 60, step c). The base game and every mod use one format; MODDING.md,
// Creatures and spawns, gives the lines. A table loads whole or not at all.
public static class Creatures
{
    public const string TableFile="creatures.txt",SpawnFile="spawns.txt";
    public enum When { Any, Day, Night }
    public sealed record Drop(Tile Item,int Count,bool Adult);
    // Look is the base creature whose model, diet and habits a creature has; for a base creature, itself.
    public sealed record Entry(string Id,string Mod,Species Look,Breed Form,string CrystalName,Wildlife.Rarity Rarity,bool Shore,
        string? Habitat,float? CrystalHeight,float? CrystalGlide,Drop[] Drops,bool Changed=false);
    public sealed record Spawn(string Creature,int Weight,int Low,int High,When Time,int Dim,int Bright);
    public sealed record Pick(Entry Creature,Spawn Spawn)
    {
        // The id an animal of this pick keeps in saves: null for the base game's own.
        public string? Saved=>Creature.Mod=="base"?null:Creature.Id;
    }

    public static readonly string[] Regions=["meadow","wetland","woodland","highland","riverbank","cave_forest","cave_crystal","cave_lava","cave_lake"];
    public static readonly IReadOnlyDictionary<string,string[]> Tags=new Dictionary<string,string[]>{
        ["land"]=["meadow","wetland","woodland","highland"],
        ["surface"]=["meadow","wetland","woodland","highland","riverbank"],
        ["shore"]=["riverbank","cave_lake"],
        ["cave"]=["cave_forest","cave_crystal","cave_lava","cave_lake"]
    };

    sealed class State
    {
        public List<string> Order=[];
        public Dictionary<string,Entry> ById=[];
        public Dictionary<string,List<Spawn>> Spawns=Regions.ToDictionary(r=>r,_=>new List<Spawn>());
        public Dictionary<(string,string),string> SetBy=[];
        public State Copy()=>new(){Order=[..Order],ById=new(ById),Spawns=Spawns.ToDictionary(p=>p.Key,p=>p.Value.ToList()),SetBy=new(SetBy)};
    }
    sealed record Derived(Dictionary<Species,Breed> Base,Dictionary<(Species,bool,bool),Breed> SpeciesForms,
        Dictionary<(string,bool,bool),Breed> ModForms,Dictionary<Species,Entry> BySpecies,bool[] Shore,Dictionary<string,Pick[]> Pools);

    static State state=new();
    static Derived now=null!;
    static readonly object gate=new();
    static readonly Dictionary<string,Species> baseNames=Enum.GetValues<Species>().ToDictionary(s=>Snake(s.ToString()));

    static Creatures(){
        Load("base",CreatureBase.Table);
        LoadSpawns("base",CreatureBase.Spawns);
        foreach(var kind in Enum.GetValues<Species>())
            if(!now.BySpecies.ContainsKey(kind))throw new InvalidOperationException("The base creature table misses "+kind);
    }
    static string Snake(string name){
        var b=new StringBuilder();
        for(int i=0;i<name.Length;i++){
            if(char.IsUpper(name[i]) && i>0 && !char.IsUpper(name[i-1]))b.Append('_');
            b.Append(char.ToLowerInvariant(name[i]));
        }
        return b.ToString();
    }

    public static IReadOnlyDictionary<Species,Breed> BaseForms=>now.Base;
    public static string IdOf(Species kind)=>"base:"+Snake(kind.ToString());
    public static Entry Of(Species kind)=>now.BySpecies[kind];
    public static Entry? Find(string id){lock(gate)return state.ById.GetValueOrDefault(id);}
    public static bool Known(string id)=>Find(id) is {Mod:not "base"};
    public static IReadOnlyList<Entry> All{get{lock(gate)return state.Order.Select(i=>state.ById[i]).ToArray();}}
    public static bool Shore(Species kind)=>(uint)kind<(uint)now.Shore.Length && now.Shore[(int)kind];
    // A mod creature or a base creature a mod changed: a save may hold more health or a lower crystal than it now needs.
    public static bool Modded(Species kind,string? creature)=>creature!=null || now.BySpecies.TryGetValue(kind,out var e) && e.Changed;
    public static Breed Form(Species kind,bool crystal,bool young,string? creature)=>
        creature!=null && now.ModForms.TryGetValue((creature,crystal,young),out var mod)?mod:now.SpeciesForms[(kind,crystal,young)];
    public static IEnumerable<(Tile Item,int Count)> Drops(Species kind,bool young,string? creature){
        var e=creature!=null && Find(creature) is {} found?found:Of(kind);
        foreach(var d in e.Drops)if(!young || !d.Adult)yield return (d.Item,d.Count);
    }
    public static IReadOnlyList<Pick> Pool(string region)=>now.Pools[region];
    public static Species[] Kinds(string region)=>now.Pools[region].Where(p=>p.Creature.Mod=="base").Select(p=>p.Creature.Look).ToArray();
    // A weighted pick from a region's pool, by the spawns that allow this time and light. Null when none do.
    public static Pick? Choose(string region,double roll,bool night,int light){
        var pool=now.Pools[region];
        bool Fits(Pick p)=>(p.Spawn.Time==When.Any || p.Spawn.Time==(night?When.Night:When.Day)) && light>=p.Spawn.Dim && light<=p.Spawn.Bright;
        int total=0;
        foreach(var p in pool)if(Fits(p))total+=p.Spawn.Weight;
        if(total==0)return null;
        int mark=(int)(roll*total);
        Pick? last=null;
        foreach(var p in pool){
            if(!Fits(p))continue;
            last=p;
            mark-=p.Spawn.Weight;
            if(mark<0)return p;
        }
        return last;
    }

    public static IReadOnlyList<string> Load(string mod,string table)=>Apply(mod,next=>ReadCreatures(mod,table,next));
    public static IReadOnlyList<string> LoadSpawns(string mod,string table)=>Apply(mod,next=>ReadSpawns(mod,table,next));
    static List<string> Apply(string mod,Func<State,List<string>> read){
        if(!Items.Word(mod))throw new FormatException("A mod name is one lower-case word: "+mod);
        lock(gate){
            var next=state.Copy();
            var said=read(next);
            var derived=Derive(next);
            state=next;now=derived;
            return said;
        }
    }

    static Derived Derive(State s){
        Dictionary<Species,Breed> baseForms=[];
        Dictionary<(Species,bool,bool),Breed> speciesForms=[];
        Dictionary<(string,bool,bool),Breed> modForms=[];
        Dictionary<Species,Entry> bySpecies=[];
        var shore=new bool[Enum.GetValues<Species>().Max(k=>(int)k)+1];
        foreach(var id in s.Order){
            var e=s.ById[id];
            var crystal=e.Form with {Name=e.CrystalName,Height=e.CrystalHeight??e.Form.Height,Speed=e.Form.Speed*(e.Shore?1.18f:1.09f),
                GlideSpeed=e.CrystalGlide??e.Form.GlideSpeed*.7f};
            Breed Young(Breed f)=>f with {Height=f.Height*Wildlife.YoungScale,Radius=f.Radius*Wildlife.YoungScale};
            if(e.Mod=="base"){
                bySpecies[e.Look]=e;baseForms[e.Look]=e.Form;shore[(int)e.Look]=e.Shore;
                speciesForms[(e.Look,false,false)]=e.Form;speciesForms[(e.Look,true,false)]=crystal;
                speciesForms[(e.Look,false,true)]=Young(e.Form);speciesForms[(e.Look,true,true)]=Young(crystal);
            }else{
                modForms[(id,false,false)]=e.Form;modForms[(id,true,false)]=crystal;
                modForms[(id,false,true)]=Young(e.Form);modForms[(id,true,true)]=Young(crystal);
            }
        }
        var pools=s.Spawns.ToDictionary(p=>p.Key,p=>p.Value.Select(sp=>new Pick(s.ById[sp.Creature],sp)).ToArray());
        return new(baseForms,speciesForms,modForms,bySpecies,shore,pools);
    }

    // Words of a line; "quoted text" is one word.
    static List<string> Words(string line){
        List<string> words=[];
        for(int i=0;i<line.Length;){
            if(line[i]==' '){i++;continue;}
            if(line[i]=='"'){
                int end=line.IndexOf('"',i+1);
                if(end<0)throw new FormatException("A name needs its closing quote: "+line);
                words.Add(line[(i+1)..end]);i=end+1;continue;
            }
            int stop=line.IndexOf(' ',i);
            if(stop<0)stop=line.Length;
            words.Add(line[i..stop]);i=stop;
        }
        return words;
    }
    static IEnumerable<List<string>> Lines(string table){
        foreach(var raw in table.Split('\n')){
            var line=raw.Split("//")[0].Trim();
            if(line.Length>0)yield return Words(line);
        }
    }
    static int Int(string s,int low,int high,string field)=>int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out var n) && n>=low && n<=high?n:
        throw new FormatException(field+" is a whole number from "+low+" to "+high+": "+s);
    static float Real(string s,float low,float high,string field)=>float.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var f) && f>=low && f<=high?f:
        throw new FormatException(field+" is a number from "+low.ToString(CultureInfo.InvariantCulture)+" to "+high.ToString(CultureInfo.InvariantCulture)+": "+s);
    static string Name(string s)=>s.Length is >=1 and <=24 && s.All(c=>char.IsAsciiLetterOrDigit(c) || c is ' ' or '\'' or '-') && s.Trim()==s?s:
        throw new FormatException("A name is 1 to 24 letters, digits, spaces, ' or -: "+s);
    static Tile Item(string id)=>Items.Find(ItemId.Parse(id)) is {Tile:{} t,Placeholder:false}?t:throw new FormatException("Not a game item: "+id);
    static readonly string[] modFields=["name","crystal_name","health","speed","mass","resist"];
    static readonly string[] baseFields=["height","radius","glide","crystal_height","crystal_glide","trophy","coat","meat","rarity","habitat"];

    static List<string> ReadCreatures(string mod,string table,State s){
        List<string> said=[];
        Entry? open=null;
        List<Drop>? drops=null;
        HashSet<string> set=[];
        bool fresh=false;
        void Close(){
            if(open==null)return;
            var e=drops!=null?open with {Drops=[..drops]}:open;
            if(drops!=null)set.Add("drops");
            if(!fresh && set.Count==0)throw new FormatException("A change sets a field or drops: "+e.Id);
            if(e.Form.Mass+e.Form.Resistance>Wildlife.Crystals.Values.Max(c=>c.Power))
                throw new FormatException("mass and resist together are at most 12: "+e.Id);
            if(!fresh){
                e=e with {Changed=true};
                said.Add(mod+": changes "+string.Join(", ",set)+" of "+e.Id);
                foreach(var field in set){
                    if(s.SetBy.TryGetValue((e.Id,field),out var other) && other!=mod)said.Add(mod+": sets "+field+" of "+e.Id+" over "+other);
                    s.SetBy[(e.Id,field)]=mod;
                }
            }else if(mod!="base")said.Add(mod+": adds creature "+e.Id);
            s.ById[e.Id]=e;
            if(fresh)s.Order.Add(e.Id);
            open=null;drops=null;set=[];
        }
        foreach(var p in Lines(table)){
            switch(p[0]){
                case "creature" when p.Count>=2:
                    Close();
                    if(!Items.Word(p[1]))throw new FormatException("A creature name is one lower-case word: "+p[1]);
                    var id=mod+":"+p[1];
                    if(s.ById.ContainsKey(id))throw new InvalidDataException("Two creatures share "+id);
                    var f=Pairs(p,2,mod=="base");
                    if(mod=="base"){
                        if(!baseNames.TryGetValue(p[1],out var kind))throw new FormatException("Not a base creature: "+p[1]);
                        if(f.ContainsKey("look"))throw new FormatException("A base creature is its own look: "+p[1]);
                        foreach(var need in new[]{"name","crystal_name","health","speed","mass","resist","height","radius","trophy","coat","meat","rarity"})
                            if(!f.ContainsKey(need))throw new FormatException("A base creature line needs "+need+": "+p[1]);
                        float glide=f.TryGetValue("glide",out var g)?Real(g,0,4,"glide"):0;
                        var form=new Breed(Name(f["name"]),Int(f["mass"],0,10,"mass"),Int(f["resist"],0,3,"resist"),Int(f["health"],1,40,"health"),
                            Real(f["height"],.1f,10,"height"),Real(f["radius"],.1f,2,"radius"),Real(f["speed"],.2f,4,"speed"),
                            Item(f["trophy"]),Item(f["coat"]),Int(f["meat"],0,16,"meat"),glide);
                        open=new(id,mod,kind,form,Name(f["crystal_name"]),Enum.Parse<Wildlife.Rarity>(Capital(f["rarity"])),f.ContainsKey("shore"),
                            f.TryGetValue("habitat",out var h)?Items.Word(h)?h:throw new FormatException("A habitat is one word: "+h):null,
                            f.TryGetValue("crystal_height",out var ch)?Real(ch,.1f,10,"crystal_height"):null,
                            f.TryGetValue("crystal_glide",out var cg)?Real(cg,0,4,"crystal_glide"):null,[]);
                    }else{
                        if(!f.TryGetValue("look",out var lookId))throw new FormatException("A mod creature names its look, an existing creature: "+id);
                        var look=Live(s,lookId);
                        if(!f.ContainsKey("health") || !f.ContainsKey("speed"))throw new FormatException("A creature line needs health and speed: "+id);
                        var name=f.TryGetValue("name",out var n)?Name(n):Name(char.ToUpperInvariant(p[1][0])+p[1][1..].Replace('_',' '));
                        var form=look.Form with {Name=name,Trophy=Air,Coat=Air,Meat=0};
                        open=look with {Id=id,Mod=mod,Form=form,CrystalName=name,Habitat=null,Drops=[],Changed=false};
                        open=Set(open,f);
                    }
                    fresh=true;drops=null;
                    break;
                case "change" when p.Count>=4 && p.Count%2==0:
                    Close();
                    var was=Live(s,p[1]);
                    var changes=Pairs(p,2,false);
                    if(changes.ContainsKey("look"))throw new FormatException("A change keeps the creature's look: "+p[1]);
                    set.UnionWith(changes.Keys);
                    open=Set(was,changes);
                    fresh=false;drops=null;
                    break;
                case "change" when p.Count==2:
                    Close();
                    open=Live(s,p[1]);fresh=false;drops=null;
                    break;
                case "drop" when p.Count>=3 && open!=null:
                    drops??=[];
                    bool adult=p[2]=="adult";
                    var pattern=string.Join(' ',p.Skip(adult?3:2));
                    if(pattern.Length==0)throw new FormatException("A drop names an item: "+string.Join(' ',p));
                    var items=Items.Of(pattern);
                    if(items.Length!=1)throw new FormatException("A drop names one item; "+pattern+" matches "+items.Length);
                    drops.Add(new(items[0],Int(p[1],1,64,"A drop count"),adult));
                    break;
                case "remove" when p.Count==2:
                    Close();
                    var gone=Live(s,p[1]);
                    if(gone.Mod=="base")throw new InvalidDataException(mod+" cannot remove the game creature "+p[1]+"; remove its spawns instead");
                    s.ById.Remove(gone.Id);s.Order.Remove(gone.Id);
                    foreach(var pool in s.Spawns.Values)pool.RemoveAll(sp=>sp.Creature==gone.Id);
                    said.Add(mod+": removes creature "+gone.Id);
                    break;
                default:throw new FormatException("Unknown creature line: "+string.Join(' ',p));
            }
        }
        Close();
        return said;
    }
    static string Capital(string w)=>w.Length>0?char.ToUpperInvariant(w[0])+w[1..]:w;
    static Entry Live(State s,string id)=>s.ById.TryGetValue(id,out var e)?e:throw new KeyNotFoundException("No creature "+id);
    // Field and value pairs; shore is a word on its own.
    static Dictionary<string,string> Pairs(List<string> p,int from,bool isBase){
        Dictionary<string,string> f=[];
        for(int i=from;i<p.Count;i+=2){
            if(p[i]=="shore" && isBase){f["shore"]="";i--;continue;}
            if(i+1>=p.Count)throw new FormatException("A field needs a value: "+p[i]);
            if(!(modFields.Contains(p[i]) || p[i]=="look" || isBase && baseFields.Contains(p[i])))
                throw new FormatException((baseFields.Contains(p[i])?"Only the base game sets ":"Unknown creature field ")+p[i]);
            if(!f.TryAdd(p[i],p[i+1]))throw new FormatException("A line sets "+p[i]+" once");
        }
        return f;
    }
    static Entry Set(Entry e,Dictionary<string,string> f){
        var form=e.Form;
        foreach(var (key,value) in f)
            switch(key){
                case "name":form=form with {Name=Name(value)};if(!f.ContainsKey("crystal_name") && e.CrystalName==e.Form.Name)e=e with {CrystalName=Name(value)};break;
                case "crystal_name":e=e with {CrystalName=Name(value)};break;
                case "health":form=form with {Health=Int(value,1,40,"health")};break;
                case "speed":form=form with {Speed=Real(value,.2f,4,"speed")};break;
                case "mass":form=form with {Mass=Int(value,0,10,"mass")};break;
                case "resist":form=form with {Resistance=Int(value,0,3,"resist")};break;
            }
        return e with {Form=form};
    }

    static List<string> ReadSpawns(string mod,string table,State s){
        List<string> said=[];
        string[] Where(string w){
            if(w.StartsWith('#'))return Tags.TryGetValue(w[1..],out var r)?r:throw new FormatException("Unknown region tag "+w);
            return Regions.Contains(w)?[w]:throw new FormatException("Unknown region "+w);
        }
        (int,int) Range(string v,int low,int high,string field){
            var parts=v.Split('-');
            if(parts.Length!=2)throw new FormatException(field+" is min-max: "+v);
            int a=Int(parts[0],low,high,field),b=Int(parts[1],low,high,field);
            return a<=b?(a,b):throw new FormatException(field+" min is above max: "+v);
        }
        foreach(var p in Lines(table)){
            switch(p[0]){
                case "spawn" when p.Count>=5 && p.Count%2==1:
                    var who=Live(s,p[1]);
                    var regions=Where(p[2]);
                    int? weight=null;(int Low,int High) group=(1,1),light=(0,15);var time=When.Any;
                    HashSet<string> seen=[];
                    for(int i=3;i<p.Count;i+=2){
                        if(!seen.Add(p[i]))throw new FormatException("A spawn sets "+p[i]+" once");
                        switch(p[i]){
                            case "weight":weight=Int(p[i+1],1,10000,"weight");break;
                            case "group":group=Range(p[i+1],1,5,"group");break;
                            case "light":light=Range(p[i+1],0,15,"light");break;
                            case "time":time=p[i+1] switch{"any"=>When.Any,"day"=>When.Day,"night"=>When.Night,_=>throw new FormatException("time is any, day or night: "+p[i+1])};break;
                            default:throw new FormatException("Unknown spawn field "+p[i]);
                        }
                    }
                    if(weight==null)throw new FormatException("A spawn needs a weight: "+string.Join(' ',p));
                    foreach(var r in regions)s.Spawns[r].Add(new(who.Id,weight.Value,group.Low,group.High,time,light.Low,light.High));
                    if(mod!="base")said.Add(mod+": adds a spawn of "+who.Id+" in "+string.Join(", ",regions));
                    break;
                case "remove-spawn" when p.Count==3:
                    var cut=Live(s,p[1]).Id;
                    var from=Where(p[2]).Where(r=>s.Spawns[r].RemoveAll(sp=>sp.Creature==cut)>0).ToList();
                    if(from.Count==0)throw new KeyNotFoundException("No spawn of "+cut+" in "+p[2]);
                    said.Add(mod+": removes spawns of "+cut+" from "+string.Join(", ",from));
                    break;
                case "move-spawn" when p.Count==4:
                    var moved=Live(s,p[1]).Id;
                    Spawn? first=null;List<string> left=[];
                    foreach(var r in Where(p[2])){
                        var pool=s.Spawns[r];
                        first??=pool.FirstOrDefault(sp=>sp.Creature==moved);
                        if(pool.RemoveAll(sp=>sp.Creature==moved)>0)left.Add(r);
                    }
                    if(first==null)throw new KeyNotFoundException("No spawn of "+moved+" in "+p[2]);
                    var to=Where(p[3]).Where(r=>!s.Spawns[r].Any(sp=>sp.Creature==moved)).ToList();
                    foreach(var r in to)s.Spawns[r].Add(first);
                    said.Add(mod+": moves spawns of "+moved+" from "+string.Join(", ",left)+" to "+string.Join(", ",to));
                    break;
                default:throw new FormatException("Unknown spawn line: "+string.Join(' ',p));
            }
        }
        return said;
    }
}
