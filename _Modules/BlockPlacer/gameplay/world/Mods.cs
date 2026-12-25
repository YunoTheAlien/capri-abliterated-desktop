namespace BlockPlacer.Gameplay;

// Mods in DesktopNeon's own mods folder, data\<Windows user name>\mods\blockplacer\<mod>, the folder's name as the mod's.
// Each may hold mod.txt beside its tables:
//   version <text>
//   requires <mod> ...       loads after it, and never without it
//   after <mod> ...          loads after it when it is there
//   incompatible <mod> ...   never loads with it
// Load order follows those, then name, so the same mods always load the same way. Each mod's items load, then its
// pictures (ModArt.cs), its recipes, its creatures and its spawns (Creatures.cs); one that fails is named in load.txt and
// skipped, and so is every mod that requires it.
public static class Mods
{
    public const string InfoFile="mod.txt";
    public sealed record Mod(string Name,string Folder,string[] Requires,string[] After,string[] Incompatible,string? Version=null);
    static readonly List<string> loaded=[];
    // The mods whose items loaded, as "name version", for a save's table.
    public static IReadOnlyList<string> Loaded{get{lock(loaded)return loaded.ToArray();}}

    public static (List<Mod> Order,List<string> Said) Order(string folder){
        List<string> said=[];
        Dictionary<string,Mod> all=[];
        if(!Directory.Exists(folder))return ([],said);
        foreach(var dir in Directory.GetDirectories(folder).OrderBy(d=>Path.GetFileName(d),StringComparer.Ordinal)){
            var name=Path.GetFileName(dir);
            if(!new[]{InfoFile,Items.TableFile,RecipeTable.TableFile,Creatures.TableFile,Creatures.SpawnFile}.Any(f=>File.Exists(Path.Combine(dir,f))))continue;
            if(!Items.Word(name) || name=="base"){said.Add(name+": not loaded, a mod folder is one lower-case word other than base");continue;}
            try{all[name]=Read(name,dir);}
            catch(Exception e) when(Bad(e)){said.Add(name+": not loaded, "+e.Message);}
        }
        void Needs(){
            for(bool again=true;again;){
                again=false;
                foreach(var m in all.Values.ToList())
                    if(m.Requires.FirstOrDefault(r=>!all.ContainsKey(r)) is {} gone){all.Remove(m.Name);said.Add(m.Name+": not loaded, needs "+gone);again=true;}
            }
        }
        Needs();
        // Of two mods that can't run together, the one later by name stays out.
        foreach(var m in all.Values.OrderBy(m=>m.Name,StringComparer.Ordinal).ToList())
            if(all.ContainsKey(m.Name) && all.Values.FirstOrDefault(o=>o!=m && string.CompareOrdinal(o.Name,m.Name)<0 &&
                (m.Incompatible.Contains(o.Name) || o.Incompatible.Contains(m.Name))) is {} clash){
                all.Remove(m.Name);said.Add(m.Name+": not loaded, cannot run with "+clash.Name);
            }
        Needs();
        List<Mod> order=[];HashSet<string> placed=[];
        while(all.Values.Where(m=>!placed.Contains(m.Name) && m.Requires.Concat(m.After).All(d=>placed.Contains(d) || !all.ContainsKey(d)))
            .OrderBy(m=>m.Name,StringComparer.Ordinal).FirstOrDefault() is {} next){
            order.Add(next);placed.Add(next.Name);
        }
        var stuck=all.Keys.Where(k=>!placed.Contains(k)).OrderBy(k=>k,StringComparer.Ordinal).ToList();
        foreach(var k in stuck)said.Add(k+": not loaded, load order loops through "+string.Join(", ",stuck));
        return (order,said);
    }

    static Mod Read(string name,string dir){
        List<string> requires=[],after=[],incompatible=[];
        string? version=null;
        var file=Path.Combine(dir,InfoFile);
        if(File.Exists(file))
            foreach(var raw in File.ReadAllLines(file)){
                var line=raw.Split("//")[0].Trim();
                if(line.Length==0)continue;
                var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(p[0]=="version" && p.Length>=2)version=string.Join(' ',p.Skip(1));
                var list=p[0] switch{"version" when p.Length>=2=>null,"requires"=>requires,"after"=>after,"incompatible"=>incompatible,
                    _=>throw new FormatException("Unknown mod.txt line: "+line)};
                if(list==null)continue;
                if(p.Length<2 || p.Skip(1).Any(w=>!Items.Word(w) || w==name))throw new FormatException("A mod.txt list names other mods by folder name: "+line);
                list.AddRange(p.Skip(1));
            }
        return new(name,dir,requires.ToArray(),after.ToArray(),incompatible.ToArray(),version);
    }

    public static IReadOnlyList<string> LoadFolder(string folder){
        var (order,said)=Order(folder);
        HashSet<string> failed=[];
        foreach(var m in order){
            if(m.Requires.FirstOrDefault(failed.Contains) is {} gone){failed.Add(m.Name);said.Add(m.Name+": not loaded, needs "+gone+", which did not load");continue;}
            var items=Path.Combine(m.Folder,Items.TableFile);
            try{if(File.Exists(items))said.AddRange(Items.Load(m.Name,File.ReadAllText(items)));}
            catch(Exception e) when(Bad(e)){failed.Add(m.Name);said.Add(m.Name+": not loaded, "+e.Message);continue;}
            lock(loaded){loaded.RemoveAll(l=>l.Split(' ')[0]==m.Name);loaded.Add(m.Version is {} v?m.Name+" "+v:m.Name);}
            // Pictures before recipes, so a recipe can use an item that has one.
            said.AddRange(ModArt.Load(m.Name,m.Folder));
            var recipes=Path.Combine(m.Folder,RecipeTable.TableFile);
            try{if(File.Exists(recipes))said.AddRange(RecipeTable.Load(m.Name,File.ReadAllText(recipes)));}
            catch(Exception e) when(Bad(e)){failed.Add(m.Name);said.Add(m.Name+": recipes not loaded, "+e.Message);}
            // Creatures after recipes, so a drop can name an item with a picture; spawns after the creatures they name.
            var creatures=Path.Combine(m.Folder,Creatures.TableFile);
            try{if(File.Exists(creatures))said.AddRange(Creatures.Load(m.Name,File.ReadAllText(creatures)));}
            catch(Exception e) when(Bad(e)){failed.Add(m.Name);said.Add(m.Name+": creatures not loaded, "+e.Message);continue;}
            var spawns=Path.Combine(m.Folder,Creatures.SpawnFile);
            try{if(File.Exists(spawns))said.AddRange(Creatures.LoadSpawns(m.Name,File.ReadAllText(spawns)));}
            catch(Exception e) when(Bad(e)){failed.Add(m.Name);said.Add(m.Name+": spawns not loaded, "+e.Message);}
        }
        return said;
    }
    static bool Bad(Exception e)=>e is FormatException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or KeyNotFoundException;
}
