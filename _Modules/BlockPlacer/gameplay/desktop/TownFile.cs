using System.IO;
using System.Text.Json;
using static BlockPlacer.Workshop.TownPaths;

namespace BlockPlacer.Workshop;

// One checkpoint format for standalone days and the optional Dive chapter.
internal sealed partial class TownLife
{
    internal sealed partial class Resident
    {
        internal record Entry(string Name,string At,string[] Route,float Progress,float Facing,int Stay,string Task,
            int Stress,int Friendship,int LastVisit,int LastGift,int LastHelp,int Duty,bool Worked,bool Gathered,bool Rested,int? Spoke=null,int LastOuting=0);
        internal Entry Snapshot()=>new(Name,At.Key,path.Select(w=>w.To.Key).ToArray(),progress,Facing,Stay,
            Activity,Stress,Friendship,LastVisit,LastGift,LastHelp,Duty,Worked,Gathered,Rested,Spoke,LastOuting);
        internal void Resume(Entry e,TownPaths roads){
            if(e.Name!=Name || e.Duty is < -1 or >15)throw new InvalidDataException();
            Goal=At=roads.Points[e.At];
            foreach(string key in e.Route){
                var way=Goal.Ways.Single(w=>w.To.Key==key);
                path.Enqueue(way);Goal=way.To;
            }
            if(e.Progress<0 || e.Progress>(path.TryPeek(out var first)?first.Length:0))throw new InvalidDataException();
            progress=e.Progress;Feet=first!=null && first.To.Area==At.Area?first.At(progress):At.Feet;
            Facing=e.Facing;Stay=e.Stay;Activity=e.Task;
            Stress=e.Stress;LastVisit=e.LastVisit;LastGift=e.LastGift;LastHelp=e.LastHelp;
            // Old stories changed at 1 and 4 points. Keep both thresholds across migration.
            Friendship=e.Spoke==null?Math.Clamp(e.Friendship,0,10)*16:Math.Clamp(e.Friendship,0,160);
            Spoke=e.Spoke??0;LastOuting=e.LastOuting;
            Duty=e.Duty;Worked=e.Worked;Gathered=e.Gathered;Rested=e.Rested;
        }
    }
    record Nest(int Cell,int Target,int Hp,float Wait,float Air);
    record Area(int[] Removed,Nest[] Slimes);
    record Visit(int Host,int Guest,int Together,int Depth,string Outing,bool Shared,int Booked,int Joined,string Plan,string Booking);
    record Store(int Meals,int Produce,int Herbs,int Cups,int Boards,int Ore,int HarvestDay,int BrewAt,byte[] Beds,
        byte[]? Mint=null,int PickDay=0,int PickSlot=0);
    record Bag(int Flowers,int Carvings,int Tokens,int Snacks,int Blades,int Rods,int Picked,int Cut,int Traded);
    internal sealed record Memory(int Person,int Day,int Topic,int Times=1);
    internal readonly List<Memory> History=[];
    internal readonly int[] Told=new int[16];
    internal int HeartSeed=Random.Shared.Next();
    // One practice batch makes two lunches. The learner owns no Town goods.
    internal sealed record Kitchen(int Day,int Rice=1,int Prepared=0,int Plate=0,int Eaten=0,int Dirty=0,bool Fetched=false){
        internal bool Valid(int today)=>Day>=1 && Day<=today && Rice is 0 or 1 &&
            Prepared is >=0 and <=2 && Plate is 0 or 1 && Eaten is >=0 and <=2 && Dirty is 0 or 1 &&
            (!Fetched || Rice==1) && Dirty<=Eaten && Plate+Dirty<=1 && Rice*2+Prepared+Plate+Eaten==2;
    }
    internal Kitchen? Practice;
    internal sealed record Approach(int Site,int X,int Z,int Wins,int Misses);
    internal readonly List<Approach> Routes=[];
    record Page(int Version,int Day,int Time,float Fraction,Resident.Entry[] People,Visit Plans,
        Store Stock,Bag Bag,int[] Bond,int[] LastPair,Area[] Areas,Ledger? Goods=null,Fields? Field=null,List<Placement>? Furniture=null,
        List<Memory>? History=null,int[]? Told=null,Kitchen? Practice=null,List<Approach>? Routes=null,int HeartSeed=0);
    internal string Snapshot(){
        var page=new Page(1,Day,Time,fraction,People.Select(p=>p.Snapshot()).ToArray(),
            new(Host,Guest,Together,Depth,Outing,Shared,Booked,Joined,Plan,Booking),
            new(Meals,Produce,Herbs,Cups,Boards,Ore,HarvestDay,BrewAt,Beds,Mint,PickDay,PickSlot),
            new(Flowers,Carvings,Tokens,Snacks,Blades,Rods,picked,cut,festivalGift),
            Bond.Cast<int>().ToArray(),LastPair.Cast<int>().ToArray(),
            Roads.Areas.Select(r=>new Area(r.Removed.ToArray(),r.Slimes.Select(s=>new Nest(s.Cell,s.Target,s.Hp,s.Wait,s.Air)).ToArray())).ToArray(),Goods,Field,Furniture,History,Told,Practice,Routes,HeartSeed);
        return JsonSerializer.Serialize(page);
    }
    internal void Save(string file){
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp=file+".tmp";
        File.WriteAllText(temp,Snapshot());
        File.Move(temp,file,true);
    }
    internal static TownLife Read(string file,TownPaths roads)=>Parse(File.ReadAllText(file),roads);
    internal static TownLife Parse(string json,TownPaths roads){
        var page=JsonSerializer.Deserialize<Page>(json)??throw new InvalidDataException();
        var v=page.Plans;var s=page.Stock;var b=page.Bag;
        if(page.Version!=1 || page.Day<1 || page.Time is <0 or >=750 || page.Fraction is <0 or >=1 ||
            page.People.Length!=16 || page.Areas.Length!=4 || page.Bond.Length!=256 || page.LastPair.Length!=256 ||
            s.Beds.Length!=12 || s.Beds.Any(k=>k>3) || s.Mint is {} mint && (mint.Length!=6 || mint.Any(k=>k>3)) ||
            s.PickSlot is <0 or >5 || v.Host is < -1 or >15 || v.Guest is < -1 or >15 ||
            (v.Host<0)!=(v.Guest<0) || v.Depth is < -1 or >2 || v.Booked is < -1 or >15 ||
            v.Booked>=0 && v.Booking is not ("pier" or "guest" or "seam0/0") ||
            v.Booking=="seam0/0" && v.Booked>=0 && page.Areas[0].Slimes.Length>0)throw new InvalidDataException();
        var life=new TownLife(roads){
            Goods=page.Goods??new Ledger{Blade=b.Blades>0?1:0,Rod=b.Rods>0?1:0},
            Field=page.Field??new Fields(),
            Furniture=page.Furniture??[],HeartSeed=page.HeartSeed,
            Day=page.Day,Time=page.Time,fraction=page.Fraction,Host=v.Host,Guest=v.Guest,Together=v.Together,Depth=v.Depth,
            Outing=v.Outing,Shared=v.Shared,Booked=v.Booked,Joined=v.Joined,Plan=v.Plan,Booking=v.Booking,
            Meals=s.Meals,Produce=s.Produce,Herbs=s.Herbs,Cups=s.Cups,Boards=s.Boards,Ore=s.Ore,HarvestDay=s.HarvestDay,BrewAt=s.BrewAt,
            Flowers=b.Flowers,Carvings=b.Carvings,Tokens=b.Tokens,Snacks=b.Snacks,Blades=b.Blades,Rods=b.Rods,
            picked=b.Picked,cut=b.Cut,festivalGift=b.Traded};
        if(page.History is {} history){
            if(history.Count>96 || history.Any(m=>m==null || m.Person is <0 or >15 || m.Day<1 || m.Day>page.Day ||
                m.Topic is <0 or >5 || m.Times is <1 or >999) ||
                history.DistinctBy(m=>(m.Person,m.Topic)).Count()!=history.Count)throw new InvalidDataException();
            life.History.AddRange(history);
        }
        if(page.Told is {} told){
            if(told.Length!=16 || told.Any(n=>n<0 || n>1000000))throw new InvalidDataException();
            told.CopyTo(life.Told,0);
        }
        if(page.Practice!=null && !page.Practice.Valid(page.Day))throw new InvalidDataException();
        life.Practice=page.Practice;
        if(page.Routes is {} routes){
            if(routes.Count>32 || routes.Any(r=>r==null || r.Site is not (716 or 719 or 720 or 916) ||
                r.X is <0 or >30 || r.Z is <0 or >40 || r.Wins is <0 or >99 || r.Misses is <0 or >99) ||
                routes.DistinctBy(r=>(r.Site,r.X,r.Z)).Count()!=routes.Count)throw new InvalidDataException();
            life.Routes.AddRange(routes);
        }
        if(!life.Goods.Valid() || !life.Field.Valid())throw new InvalidDataException();
        if(life.Furniture.Count>1000 || life.Furniture.Any(p=>p==null || !life.Fits(p)) ||
            life.Furniture.DistinctBy(p=>(p.X,p.Z,p.Floor)).Count()!=life.Furniture.Count)throw new InvalidDataException();
        s.Beds.CopyTo(life.Beds,0);
        s.Mint?.CopyTo(life.Mint,0);life.PickDay=s.PickDay;life.PickSlot=s.PickSlot;
        for(int i=0;i<16;i++){
            life.People[i].Resume(page.People[i],roads);
            var neighbour=life.People[i];
            if(neighbour.Spoke<0 || neighbour.Spoke>life.Day || neighbour.LastOuting<0 ||
                neighbour.LastOuting>life.Day)throw new InvalidDataException();
            for(int j=0;j<16;j++){
                life.Bond[i,j]=page.Bond[16*i+j];
                life.LastPair[i,j]=page.LastPair[16*i+j];
            }
        }
        foreach(var r in roads.Areas){
            var saved=page.Areas[r.Id];
            if(saved.Removed.Any(k=>r.Tile(k) is not ('s' or 'o')) ||
                saved.Slimes.Any(m=>m.Hp<=0 || !r.Free(m.Cell) && !saved.Removed.Contains(m.Cell) ||
                    !r.Free(m.Target) && !saved.Removed.Contains(m.Target)))throw new InvalidDataException();
        }
        foreach(var r in roads.Areas){
            var saved=page.Areas[r.Id];
            r.Removed.Clear();r.Removed.UnionWith(saved.Removed);
            r.Slimes.Clear();
            foreach(var m in saved.Slimes)r.Slimes.Add(new(m.Cell,m.Hp){Air=m.Air,Wait=m.Wait,Target=m.Target});
        }
        return life;
    }
}

internal sealed partial class ForestWalk
{
    readonly string? checkpoint;
    internal static ForestWalk OpenTown(){
        if(Environment.GetCommandLineArgs().Contains("--dive-link")){
            if(!Console.IsInputRedirected || !Console.IsOutputRedirected)throw new InvalidOperationException("Dive link requires the town host.");
            return new ForestWalk(new ForestDistrict(),link:Console.ReadLine()??throw new InvalidDataException());
        }
        bool test=Guid.TryParseExact(Environment.GetEnvironmentVariable("DESKTOPNEON_STORE_CHECK"),"N",out var id);
        string profile=test?"Check-"+id.ToString("N"):"TimberRoad01";
        var file=Path.Combine(test?Path.GetTempPath():Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DesktopNeon","BlockPlacer",profile,"days.json");
        return new ForestWalk(new ForestDistrict(),file);
    }
    void Record(){
        if(linked){
            try{
                Console.WriteLine(Life.Parcel());Console.Out.Flush();
                Say(Console.ReadLine()=="saved"?"Timber Road saved in Neoni Town.":"The main save was not updated.");
            }catch(IOException){Say("The host disconnected. Your previous save is safe.");}
            return;
        }
        if(checkpoint==null)return;
        try{Life.Save(checkpoint);Say("Town day saved. Reopen Timber Road to resume at the mill.");}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){Say("Couldn’t write the town save. Your session is still open.");}
    }
}
