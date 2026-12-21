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
        bool ShaftX=false);
    record Snapshot(int Version,int Seed,ExplorerState[] Players,Edit[] Changes,
        Plant[]? Crops=null,double GrowingTime=0,GrowthRules? Growth=null,Wildlife.Archive? Animals=null,DesignPart[][]? Designs=null,
        Dictionary<Tile,PartRun[]>?[]? Packs=null,Valley.Belt[]? Belts=null,Valley.BeltLoad[]? Cargo=null,Valley.FactorySave? Factory=null,
        VillageLot[]? Lots=null,WardZone[]? Wards=null,Settlement[]? Villages=null,ushort Travellers=0,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Flat=false,Boundary[]? Boundaries=null,bool VariedForest=false,Valley.RainStore[]? Rain=null,bool Relief=false,
        GroundDrop[]? Drops=null,bool ForestEdges=false,bool Wetlands=false,bool JungleGrowth=false);
    static readonly JsonSerializerOptions options=new(){IncludeFields=true};
    static string FileName(bool crystal)=>crystal?"CrystalBasin.v1.json":"Riverside.v1.json";
    Expedition(Snapshot s,bool crystal){
        Land=new(s.Seed,crystal,s.Relief && !s.Flat){Growth=s.Growth??new(),Flat=s.Flat,VariedForest=s.VariedForest,
            ForestEdges=s.ForestEdges,Wetlands=s.Wetlands,JungleGrowth=s.JungleGrowth};
        Players=s.Players;
        if(s.Version!=1 || Players is not {Length:2} || s.Changes==null)throw new InvalidDataException();
        foreach(var p in Players){
            if(p==null || !float.IsFinite(p.Yaw+p.Pitch) || Math.Abs(p.Pitch)>1.57 ||
               !Valley.Inside(Cell.At(p.Feet)) || p.Selected is <0 or >9 || p.Food is not (>=0 and <=ExplorerState.Full) || p.Bag==null ||
               p.Survival?.Valid()!=true || p.HorizontalRegions is <1 or >ExplorerState.MaxHorizontal || p.VerticalRegions is <1 or >ExplorerState.MaxVertical ||
               p.FestivalCoins is <0 or >FestivalBoard.MaxCoins ||
               p.Outing is {} plan && (plan.Who==Guid.Empty || plan.Day<1 || !Enum.IsDefined(plan.Kind)) ||
               !p.ValidPrints() || !p.ValidHotbars() || !Valley.ValidLabel(p.InventoryName) || p.Yard?.Valid!=true ||
               p.Bag.Any(b=>b.Key<=Air || !Enum.IsDefined(b.Key) || b.Key==Floor || b.Value is <=0 or >100000000))throw new InvalidDataException();
        }
        if(Players.Any(p=>p.Construction is {} guide && guide.Resolve(Players)==null))throw new InvalidDataException("Invalid construction guide");
        if(s.Packs!=null){
            if(s.Packs.Length!=Players.Length)throw new InvalidDataException("Invalid pack count");
            for(int i=0;i<Players.Length;i++)FittedStock.Load(Players[i].Bag,s.Packs[i]);
        }
        var designs=(s.Designs??[]).Select(parts=>new BlockDesign(parts)).ToArray();
        foreach(var edit in s.Changes.OrderBy(e=>e!=null && Valley.WheelRadius(e.Site?.Plan??e.Value)>0)){
            if(edit==null || !Valley.Inside(edit.At) || !Valley.WorldTile(edit.Value) || BoundaryParts.Supports(edit.Value))throw new InvalidDataException();
            if(edit.ShaftX && edit.Value!=Axle && Valley.WheelRadius(edit.Site?.Plan??edit.Value)==0)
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
            if(edit.Name!=null && !Land.NameChest(edit.At,edit.Name))throw new InvalidDataException("Invalid chest label");
            if(edit.Items is { } items){
                if(Land.Contents(edit.At) is not { } store || items.Count>Valley.ChestSlots ||
                    items.Any(k=>!Enum.IsDefined(k.Key) || k.Key is Air or Floor || k.Value is <=0 or >100000000))
                    throw new InvalidDataException("Invalid chest");
                foreach(var (t,n) in items)store[t]=n;
                FittedStock.Load(store,edit.Fittings);
            }
        }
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
                using var stream=File.OpenRead(source);
                var data=JsonSerializer.Deserialize<Snapshot>(stream,options)??throw new InvalidDataException();
                return new Expedition(data,crystal){Recovered=source!=path};
            }catch(Exception ex) when(ex is InvalidDataException or JsonException){failure=ex;}
        }
        if(failure!=null)throw new InvalidDataException("World save unreadable. Both files were left intact.",failure);
        return crystal?new(Valley.BasinSeed,true):new(48213,relief:true);
    }
    public void Save(string folder){
        Directory.CreateDirectory(folder);
        var path=Path.Combine(folder,FileName(Land.CrystalZone));
        var designs=new Dictionary<BlockDesign,int>();
        int? Index(Cell at){
            if(Land.DesignAt(at) is not {} design)return null;
            if(!designs.TryGetValue(design,out int id))designs.Add(design,id=designs.Count);
            return id;
        }
        var data=new Snapshot(1,Land.Seed,Players,Land.Edits.Select(p=>
            BoundaryParts.Supports(p.Value)?new Edit(p.Key,Air):
            new Edit(p.Key,p.Value,Land.Original(p.Key)==p.Value?Air:Land.Original(p.Key),Land.Contents(p.Key),Land.ChestName(p.Key),
                Land.RestingPart(p.Key)?.SavePart(Players),Index(p.Key),FittedStock.Save(Land.Contents(p.Key)),
                Land.SiteAt(p.Key),Land.OrderAt(p.Key),FittedStock.Save(Land.OrderAt(p.Key)?.Stock),Land.ForgeHeat(p.Key),
                Land.DriveAt(p.Key)?.Save(),Land.ShaftAlongX(p.Key))).ToArray(),
            Land.Growing.ToArray(),Land.GrowingTime,Land.Growth,Land.Animals.Save(),
            designs.OrderBy(pair=>pair.Value).Select(pair=>pair.Key.Parts.ToArray()).ToArray(),Players.Select(p=>FittedStock.Save(p.Bag)).ToArray(),
            Land.Belts.ToArray(),Land.SaveCargo(),Land.SaveFactory(),Land.Lots.ToArray(),Land.Wards.ToArray(),Land.Villages.ToArray(),Land.Travellers,Land.Flat,
            Land.Boundaries.ToArray(),Land.VariedForest,Land.SaveRain(),Land.Relief,Land.GroundDrops.ToArray(),Land.ForestEdges,Land.Wetlands,Land.JungleGrowth);
        using(var stream=File.Create(path+".tmp"))JsonSerializer.Serialize(stream,data,options);
        if(File.Exists(path))File.Replace(path+".tmp",path,Recovered?path+".damaged":path+".bak");
        else File.Move(path+".tmp",path);
        Recovered=false;
    }
}
