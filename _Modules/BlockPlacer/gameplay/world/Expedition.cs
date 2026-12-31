using System.Text.Json;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Keep the room checkpoint and browser saves independent. Only store
// edits to procedural chunks, including edits that remove a block.
public sealed class Expedition
{
    public Valley Land {get;}
    public ExplorerState[] Players {get;}
    public bool Recovered {get;private set;}
    public Expedition(int seed,bool crystal=false,bool flat=false,bool relief=false){
        Land=new(seed,crystal,relief && !flat){Flat=flat};
        var start=Land.Start();
        Players=[new(){Feet=start},new(){Feet=start}];
    }
    record Edit(Cell At,Tile Value,Tile Original=Air,Dictionary<Tile,int>? Items=null,string? Name=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        CraftWork.SavedPart? Part=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        int? Design=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<Tile,PartRun[]>? Fittings=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Valley.Site? Site=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        StationOrder? Order=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<Tile,PartRun[]>? Loaded=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        int Heat=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        WaterwheelDrive.State? Drive=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool ShaftX=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        FittedPart? Rack=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Valley.Hardware? Computer=null);
    record Snapshot(int Version,int Seed,ExplorerState[] Players,Edit[] Changes,
        Plant[]? Crops=null,double GrowingTime=0,GrowthRules? Growth=null,Wildlife.Archive? Animals=null,DesignPart[][]? Designs=null,
        Dictionary<Tile,PartRun[]>?[]? Packs=null,Valley.Belt[]? Belts=null,Valley.BeltLoad[]? Cargo=null,Valley.FactorySave? Factory=null,
        VillageLot[]? Lots=null,WardZone[]? Wards=null,Settlement[]? Villages=null,ushort Travellers=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Flat=false,Boundary[]? Boundaries=null,bool VariedForest=false,Valley.RainStore[]? Rain=null,bool Relief=false,
        GroundDrop[]? Drops=null,bool ForestEdges=false,bool Wetlands=false,bool JungleGrowth=false,long Generation=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ModTable? Mods=null,bool RegionalTerrain=false,bool VolcanicBiome=false,bool ErodedCliffs=false,bool MountainWindows=false,bool CoastalSpires=false,bool WaterfallValleys=false,bool StackedSpans=false,bool WeatheredRanges=false,bool CliffWeathering=false,bool RegionalSites=false,bool SurfaceLandmarks=false,bool SiteSupplies=false);
    // Settled 1001 A: version 2 keeps cell edits in region files beside the world file, 64 x 64 columns each, with their
    // own design table; version 1 kept them all in the world file and still loads.
    // Each save has a generation; a world file reads only region copies from its own generation or before, so the world
    // file's .bak, or one left by a save stopped part way, still meets the regions it was saved with.
    // A file holding mod numbers names the id behind each in Mods (ModNumbers.cs); one without is read as before.
    record RegionFile(int Version,long Generation,int X,int Z,Edit[] Changes,DesignPart[][]? Designs=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ModTable? Mods=null);
    public long Generation {get;private set;}
    // What this game last wrote to each region file, and how many a save left alone as unchanged.
    readonly Dictionary<string,byte[]> written=[];
    public int Skipped {get;private set;}
    public const int RegionShift=6;
    static readonly JsonSerializerOptions options=new(){IncludeFields=true,Converters={new TileNumbers()}};
    // A save's tiles through its own table of mod numbers, so its mod items come back as this session's numbers.
    static T? Read<T>(string source){
        var bytes=File.ReadAllBytes(source);
        var map=Items.Map(TileNumbers.TableIn(bytes,nameof(Snapshot.Mods))?.Items);
        return TileNumbers.Through(map,()=>JsonSerializer.Deserialize<T>(bytes,options));
    }
    // Written once to gather the mod numbers it holds, then again with their table when there are any.
    static byte[] Write<T>(T data,Func<T,ModTable?,T> withTable,bool listMods){
        var bytes=TileNumbers.Gather(()=>JsonSerializer.SerializeToUtf8Bytes(data,options),out var used);
        var mods=listMods?Mods.Loaded:Array.Empty<string>();
        if(used.Count==0 && mods.Count==0)return bytes;
        return JsonSerializer.SerializeToUtf8Bytes(withTable(data,new(mods.Count>0?[..mods]:null,used.Count>0?Items.Table(used):null)),options);
    }
    static string FileName(bool crystal)=>crystal?"CrystalBasin.v1.json":"Riverside.v1.json";
    static string RegionFolder(string folder,bool crystal)=>Path.Combine(folder,crystal?"CrystalBasin.regions":"Riverside.regions");
    static string RegionName((int X,int Z) key)=>"r."+key.X+"."+key.Z+".json";
    public static (int X,int Z) RegionOf(Cell c)=>(c.X>>RegionShift,c.Z>>RegionShift);
    Expedition(Snapshot s,bool crystal){
        Land=new(s.Seed,crystal,s.Relief && !s.Flat){Growth=s.Growth??new(),Flat=s.Flat,VariedForest=s.VariedForest,
            ForestEdges=s.ForestEdges,Wetlands=s.Wetlands,JungleGrowth=s.JungleGrowth,RegionalTerrain=s.RegionalTerrain,VolcanicBiome=s.VolcanicBiome,ErodedCliffs=s.ErodedCliffs,MountainWindows=s.MountainWindows,CoastalSpires=s.CoastalSpires,WaterfallValleys=s.WaterfallValleys,StackedSpans=s.StackedSpans,WeatheredRanges=s.WeatheredRanges,CliffWeathering=s.CliffWeathering,RegionalSites=s.RegionalSites,SurfaceLandmarks=s.SurfaceLandmarks,SiteSupplies=s.SiteSupplies};
        Players=s.Players;Generation=s.Generation;
        if(s.Version is not (1 or 2) || Players is not {Length:2} || s.Changes==null)throw new InvalidDataException();
        foreach(var p in Players){
            p?.CarriedChest?.Validate();
            if(p==null || !float.IsFinite(p.Yaw+p.Pitch) || Math.Abs(p.Pitch)>1.57 ||
               !Valley.Inside(Cell.At(p.Feet)) || p.Selected is <0 or >9 || p.Food is not (>=0 and <=ExplorerState.Full) || p.Bag==null ||
               p.Survival?.Valid()!=true || p.HorizontalRegions is <1 or >ExplorerState.MaxHorizontal || p.VerticalRegions is <1 or >ExplorerState.MaxVertical ||
               p.FestivalCoins is <0 or >FestivalBoard.MaxCoins ||
               p.Outing is {} plan && (plan.Who==Guid.Empty || plan.Day<1 || !Enum.IsDefined(plan.Kind)) ||
               !p.ValidPrints() || !p.ValidPockets() || !p.ValidHotbars() || !Valley.ValidLabel(p.InventoryName) || p.Yard?.Valid!=true ||
               p.Bag.Any(b=>b.Key<=Air || !Items.Known(b.Key) || b.Key==Floor || b.Value is <=0 or >100000000))throw new InvalidDataException();
        }
        if(Players.Any(p=>p.Construction is {} guide && guide.Resolve(Players)==null))throw new InvalidDataException("Invalid construction guide");
        if(s.Packs!=null){
            if(s.Packs.Length!=Players.Length)throw new InvalidDataException("Invalid pack count");
            for(int i=0;i<Players.Length;i++)FittedStock.Load(Players[i].Bag,s.Packs[i]);
        }
        var designs=(s.Designs??[]).Select(parts=>new BlockDesign(parts)).ToArray();
        // Earlier edits may load a plan before its replacement block is
        // restored. Validating that block must never open the original chest.
        Land.AllowDiscovery=false;
        foreach(var edit in s.Changes.OrderBy(e=>e!=null && Valley.WheelRadius(e.Site?.Plan??e.Value)>0)){
            if(edit==null || !Valley.Inside(edit.At) || !Valley.WorldTile(edit.Value) || BoundaryParts.Supports(edit.Value))throw new InvalidDataException();
            if(edit.Rack!=null && edit.Value!=Chest)throw new InvalidDataException("Invalid storage rack");
            if(edit.ShaftX && edit.Value is not (Axle or RotaryQuern or BevelGear) && Valley.WheelRadius(edit.Site?.Plan??edit.Value)==0)
                throw new InvalidDataException("Invalid shaft orientation");
            if(Valley.Wheel(edit.Value)!=(edit.Drive!=null) || edit.Value!=BuildSite && edit.Site!=null || edit.Order==null && edit.Loaded!=null ||
               edit.Order!=null && !Valley.Station(edit.Value) || edit.Heat!=0 && edit.Value!=Forge)
                throw new InvalidDataException("Unexpected station state");
            // The hub edit replaces its procedural tile. Peripheral edits
            // (including excavated terrain) have already been restored.
            if(Valley.WheelRadius(edit.Site?.Plan??edit.Value)>0)Land.Set(edit.At,Air);
            if(edit.Value==BuildSite){
                if(edit.Site==null || edit.Order!=null || edit.Part!=null || edit.Items!=null)throw new InvalidDataException("Missing plan");
                Land.BeginBuild(edit.At,edit.Site,edit.ShaftX);continue;
            }
            if(edit.Fittings!=null && (!Valley.StorageBlock(edit.Value) || edit.Items==null))
                throw new InvalidDataException("Missing fitted stock");
            if(ColonyBlocks.Shaped(edit.Value)){
                if(edit.Design is not int id || (uint)id>=designs.Length || edit.Original!=Air ||
                    !Valley.Cabinet(edit.Value) && (edit.Items!=null || edit.Name!=null) ||
                    edit.Part!=null || Land.Contents(edit.At)?.Count>0)
                    throw new InvalidDataException("Missing custom block");
                Land.SetDesign(edit.At,designs[id],edit.Value);
            }
            else{
                try{Land.Set(edit.At,edit.Value,edit.Original,edit.ShaftX);}
                catch(ArgumentOutOfRangeException){throw new InvalidDataException("Invalid wear stage");}
            }
            if(edit.Drive!=null)Land.DriveAt(edit.At)!.Restore(edit.Drive);
            if(edit.Heat!=0)Land.RestoreHeat(edit.At,edit.Heat);
            if(edit.Order is {} job){
                if(edit.Part!=null)throw new InvalidDataException("Conflicting station work");
                Land.SetOrder(edit.At,job);FittedStock.Load(job.Stock,edit.Loaded);
            }
            if(edit.Computer!=null)Land.SetComputer(edit.At,edit.Computer);
            if(edit.Rack!=null)Land.RestoreRack(edit.At,edit.Rack);
            if(edit.Name!=null && !Land.NameChest(edit.At,edit.Name))throw new InvalidDataException("Invalid chest label");
            if(edit.Items is { } items){
                if(Land.Contents(edit.At) is not { } store || items.Count>Land.StorageSlots(edit.At) ||
                    items.Any(k=>!Items.Known(k.Key) || k.Key is Air or Floor || k.Value is <=0 or >100000000))
                    throw new InvalidDataException("Invalid chest");
                foreach(var (t,n) in items)store[t]=n;
                FittedStock.Load(store,edit.Fittings);
            }
        }
        Land.AllowDiscovery=true;
        foreach(var assembly in s.Boundaries??[])Land.RestoreBoundary(assembly);
        foreach(var belt in s.Belts??[])
            if(Land.FitBelt(belt.Start,belt.End,true)!=null)throw new InvalidDataException("Invalid drive belt");
        Land.RestoreCargo(s.Cargo);
        Land.RestoreFactory(s.Factory);
        Land.RestoreLots(s.Lots);
        Land.RestoreVillages(s.Villages);
        Land.Travellers=s.Travellers;
        Land.RestoreWards(s.Wards);
        Land.RestorePlants(s.Crops,s.GrowingTime);
        Land.RestoreRain(s.Rain);
        Land.RestoreDrops(s.Drops);
        Land.Animals.Restore(Land,s.Animals);
        if(Land.Villages.Any(v=>v.Pot is {} pot && !pot.Valid(Land.Animals.ActiveTicks)))
            throw new InvalidDataException("Invalid village brew");
        Land.RestoreArrivals(Players);
        Land.RestoreVisits();
        for(int seat=0;seat<Players.Length;seat++){
            var owned=Land.Animals.Tames(seat).Where(a=>a.Stand==null).Select(a=>a.Id).ToHashSet();
            foreach(long id in Players[seat].SoulSlots.Values.Where(id=>!owned.Contains(id)).ToArray())Players[seat].UnbindSoul(id);
        }
        foreach(var edit in s.Changes)
            if(edit.Part!=null)CraftWork.Restore(edit.Part,edit.At,Players,Land);
    }
    public static Expedition Load(string folder,bool crystal=false){
        var path=Path.Combine(folder,FileName(crystal));
        Exception? failure=null;
        foreach(var source in new[]{path,path+".bak"}){
            if(!File.Exists(source))continue;
            try{
                var data=Read<Snapshot>(source)??throw new InvalidDataException();
                if(data.Version==2)data=WithRegions(data,RegionFolder(folder,crystal));
                return new Expedition(data,crystal){Recovered=source!=path};
            }catch(Exception ex) when(ex is InvalidDataException or JsonException){failure=ex;}
        }
        if(failure!=null)throw new InvalidDataException("World save unreadable. Both files were left intact.",failure);
        return crystal?new(Valley.BasinSeed,true):new(48213,relief:true);
    }
    // Every region file read into one list of edits, each region's design numbers moved past the ones before it, so the
    // edits apply in one pass as a version 1 file's did (wheels last, wherever their region).
    static Snapshot WithRegions(Snapshot s,string regions){
        List<Edit> edits=[..s.Changes];
        List<DesignPart[]> designs=[..s.Designs??[]];
        if(Directory.Exists(regions))
            foreach(var file in Directory.GetFiles(regions,"r.*.json").Order(StringComparer.Ordinal)){
                // The newest copy no newer than the world file; one only newer means the region began after it.
                RegionFile? region=null;
                bool damaged=false;
                foreach(var source in new[]{file,file+".bak"}){
                    if(!File.Exists(source))continue;
                    try{
                        var read=Read<RegionFile>(source);
                        if(read is not {Version:2,Changes:not null} || Path.GetFileName(file)!=RegionName((read.X,read.Z)) ||
                           !read.Changes.All(e=>e!=null && RegionOf(e.At)==(read.X,read.Z))){damaged=true;continue;}
                        if(read.Generation<=s.Generation){region=read;break;}
                    }catch(Exception e) when(e is JsonException or InvalidDataException){damaged=true;}
                }
                if(region==null){
                    if(damaged)throw new InvalidDataException("Invalid region file "+Path.GetFileName(file));
                    continue;
                }
                int offset=designs.Count;
                designs.AddRange(region.Designs??[]);
                foreach(var e in region.Changes)edits.Add(e.Design is int d?e with{Design=d+offset}:e);
            }
        return s with{Changes=[..edits],Designs=[..designs]};
    }
    Edit SaveEdit(Cell at,Tile value,Func<Cell,int?> index)=>BoundaryParts.Supports(value)?new Edit(at,Air):
        new Edit(at,value,Land.Original(at)==value?Air:Land.Original(at),Land.Contents(at),Land.ChestName(at),
            Land.RestingPart(at)?.SavePart(Players),index(at),FittedStock.Save(Land.Contents(at)),
            Land.SiteAt(at),Land.OrderAt(at),FittedStock.Save(Land.OrderAt(at)?.Stock),Land.ForgeHeat(at),
            Land.DriveAt(at)?.Save(),Land.ShaftAlongX(at),Land.StoredRack(at),Land.ComputerAt(at));
    // A whole save: every region, then the world file. A timed save spreads the same steps over frames (BeginSave).
    public void Save(string folder){
        var plan=BeginSave(folder);
        while(!plan.Step(long.MaxValue)){}
    }
    public SavePlan BeginSave(string folder)=>new(this,folder);
    // The regions holding edits now and the region files already written; each is written or removed in turn, and the
    // world file last, so a stop part way leaves the last whole world file.
    public sealed class SavePlan{
        readonly Expedition world;
        readonly string folder,regions;
        readonly Queue<(int X,int Z)> left;
        bool worldDone;
        readonly long generation;
        public int Regions {get;}
        internal SavePlan(Expedition world,string folder){
            this.world=world;this.folder=folder;generation=world.Generation+1;
            regions=RegionFolder(folder,world.Land.CrystalZone);
            Directory.CreateDirectory(regions);
            var keys=world.Land.Edits.Select(p=>RegionOf(p.Key)).ToHashSet();
            foreach(var file in Directory.GetFiles(regions,"r.*.json")){
                var part=Path.GetFileNameWithoutExtension(file).Split('.');
                if(part.Length==3 && int.TryParse(part[1],out int x) && int.TryParse(part[2],out int z))keys.Add((x,z));
            }
            left=new(keys.Order());
            Regions=left.Count;
        }
        // Writes regions until the budget in Stopwatch ticks is spent, at least one a call. True once all is written.
        public bool Step(long budget){
            if(worldDone)return true;
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            do{
                if(left.Count==0){world.SaveWorld(folder,false,generation);worldDone=true;return true;}
                world.SaveRegion(regions,left.Dequeue(),generation);
            }while(System.Diagnostics.Stopwatch.GetTimestamp()-start<budget);
            return false;
        }
    }
    void SaveRegion(string regions,(int X,int Z) key,long generation){
        var path=Path.Combine(regions,RegionName(key));
        var cells=Land.EditsIn(key.X<<RegionShift,key.Z<<RegionShift,1<<RegionShift).ToArray();
        var designs=new Dictionary<BlockDesign,int>();
        int? Index(Cell at){
            if(Land.DesignAt(at) is not {} design)return null;
            if(!designs.TryGetValue(design,out int id))designs.Add(design,id=designs.Count);
            return id;
        }
        var data=new RegionFile(2,generation,key.X,key.Z,cells.Select(p=>SaveEdit(p.Key,p.Value,Index)).ToArray(),
            designs.Count==0?null:designs.OrderBy(pair=>pair.Value).Select(pair=>pair.Key.Parts.ToArray()).ToArray());
        // Only a changed region is written: its text after the generation, against what this game last wrote there.
        var bytes=Write(data,(d,t)=>d with{Mods=t},false);
        int body=System.Text.Encoding.UTF8.GetString(bytes,0,Math.Min(64,bytes.Length)).IndexOf(",\"X\":",StringComparison.Ordinal);
        var hash=System.Security.Cryptography.SHA256.HashData(bytes.AsSpan(Math.Max(0,body)));
        if(written.TryGetValue(path,out var last) && last.AsSpan().SequenceEqual(hash) && File.Exists(path)){Skipped++;return;}
        File.WriteAllBytes(path+".tmp",bytes);
        written[path]=hash;
        // A copy from a save that never reached its world file is replaced, so .bak keeps the one the world file knows.
        if(File.Exists(path) && GenerationOf(path)<=Generation)File.Replace(path+".tmp",path,path+".bak");
        else File.Move(path+".tmp",path,true);
    }
    // The generation from the start of a region file, without reading the rest; unreadable reads as newest.
    static long GenerationOf(string path){
        try{
            var head=new byte[64];
            int got;
            using(var stream=File.OpenRead(path))got=stream.Read(head,0,head.Length);
            var m=System.Text.RegularExpressions.Regex.Match(System.Text.Encoding.UTF8.GetString(head,0,got),"\"Generation\":(\\d+)");
            return m.Success?long.Parse(m.Groups[1].Value):long.MaxValue;
        }catch(IOException){return long.MaxValue;}
    }
    // A version 1 file, every edit inside it, as saves were before region files: for the checks of old saves.
    public void SaveVersion1(string folder){Directory.CreateDirectory(folder);SaveWorld(folder,true,0);}
    void SaveWorld(string folder,bool version1,long generation){
        var path=Path.Combine(folder,FileName(Land.CrystalZone));
        var designs=new Dictionary<BlockDesign,int>();
        int? Index(Cell at){
            if(Land.DesignAt(at) is not {} design)return null;
            if(!designs.TryGetValue(design,out int id))designs.Add(design,id=designs.Count);
            return id;
        }
        Edit[] edits=version1?Land.Edits.Select(p=>SaveEdit(p.Key,p.Value,Index)).ToArray():[];
        var data=new Snapshot(version1?1:2,Land.Seed,Players,edits,
            Land.Growing.ToArray(),Land.GrowingTime,Land.Growth,Land.Animals.Save(),
            version1?designs.OrderBy(pair=>pair.Value).Select(pair=>pair.Key.Parts.ToArray()).ToArray():null,Players.Select(p=>FittedStock.Save(p.Bag)).ToArray(),
            Land.Belts.ToArray(),Land.SaveCargo(),Land.SaveFactory(),Land.Lots.ToArray(),Land.Wards.ToArray(),Land.Villages.ToArray(),Land.Travellers,Land.Flat,
            Land.Boundaries.ToArray(),Land.VariedForest,Land.SaveRain(),Land.Relief,Land.GroundDrops.ToArray(),Land.ForestEdges,Land.Wetlands,Land.JungleGrowth,
            generation,RegionalTerrain:Land.RegionalTerrain,VolcanicBiome:Land.VolcanicBiome,ErodedCliffs:Land.ErodedCliffs,MountainWindows:Land.MountainWindows,CoastalSpires:Land.CoastalSpires,WaterfallValleys:Land.WaterfallValleys,StackedSpans:Land.StackedSpans,WeatheredRanges:Land.WeatheredRanges,CliffWeathering:Land.CliffWeathering,RegionalSites:Land.RegionalSites,SurfaceLandmarks:Land.SurfaceLandmarks,SiteSupplies:Land.SiteSupplies);
        File.WriteAllBytes(path+".tmp",Write(data,(d,t)=>d with{Mods=t},true));
        if(File.Exists(path))File.Replace(path+".tmp",path,Recovered?path+".damaged":path+".bak");
        else File.Move(path+".tmp",path);
        Recovered=false;Generation=generation;
    }
}
