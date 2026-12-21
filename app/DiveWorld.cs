using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class DiveSave
    {
        [DataMember] public int Version = 9;
        [DataMember] public int Relic;
        // DataContract skips field initializers when loading older saves.
        [DataMember] public int Forged=3;
        [DataMember(EmitDefaultValue=false)] public string TimberRoad;
        [DataMember] public Dictionary<int, DiveTray[]> Trays = new Dictionary<int, DiveTray[]>();
        [DataMember] public bool TownWoods, WideStreets, SquareFitted, SpacedLanterns, DeepWoods;
        [DataMember] public bool ForestLandmarks;
        [DataMember(EmitDefaultValue=false)] public bool EastGreen;
        [DataMember(EmitDefaultValue=false)] public bool OrchardFitted;
        [DataMember] public bool GardenLighting;
        [DataMember] public int[] Lots=(int[])DiveWorld.Sites.Clone();
        [DataMember] public List<int> Cleared=new List<int>();
        [DataMember] public List<DiveGrowth> Regrowth=new List<DiveGrowth>();
        [DataMember] public bool Modular;
        [DataMember] public int InteriorRevision;
        [DataMember] public DiveLife Life=new DiveLife();
        [DataMember] public Dictionary<int,DiveTop> Tops=new Dictionary<int,DiveTop>();
        [DataMember] public Dictionary<int,string> Hangings = new Dictionary<int,string>();
        [DataMember] public Dictionary<int,string> Edges = new Dictionary<int,string>();
        [DataMember] public Dictionary<int,int> Turns = new Dictionary<int,int>();
        [DataMember] public DiveNeighbour[] Town = DiveWorld.NewTown();
        [DataMember(EmitDefaultValue=false)] public DiveNeighbour[] Visitors;
        [DataMember] public int Player = 1419, Her = 1418, Facing = 2, Bed = DiveWorld.HomeBed, Look = -1;
        [DataMember] public int Health = 10, Coins = 8, Timber = 6, Stone = 4, Ore, Boards = 2, Bars, Meals = 1, Seeds = 4, Roots;
        [DataMember] public int Zoom = 56, Wake = 1423;
        [DataMember] public int TownZoom=80;
        [DataMember] public int Crop;
        [DataMember] public int[] Produce = new int[8];
        [DataMember] public Dictionary<int, int> Plantings = new Dictionary<int, int>();
        [DataMember] public HashSet<int> SeasonalBeds = new HashSet<int>();
        [DataMember] public Dictionary<int, long> Watered = new Dictionary<int, long>();
        [DataMember] public int[] Outfit = new int[9];
        [DataMember] public Dictionary<string, int> Supplies = new Dictionary<string, int>();
        [DataMember] public Dictionary<int, Dictionary<string, int>> Boxes = new Dictionary<int, Dictionary<string, int>>();
        [DataMember] public Dictionary<int, bool> Lights = new Dictionary<int, bool>();
        [DataMember] public string Transfer;
        [DataMember] public int TransferItem, TransferAmount;
        [DataMember] public Dictionary<int, string> Pieces = new Dictionary<int, string>();
        [DataMember] public Dictionary<int, string> Floors = new Dictionary<int, string>();
        [DataMember] public Dictionary<int, long> Due = new Dictionary<int, long>();
        [DataMember] public Dictionary<int, int> Monsters = new Dictionary<int, int>();
        [DataMember] public Dictionary<int, int> Travel = new Dictionary<int, int>();
    }

    internal sealed partial class DiveWorld
    {
        // One cell number across all maps. X, Y and the floor each occupy two digits.
        internal static int Cell(int z, int x, int y) { return z * 10000 + y * 100 + x; }
        internal static int X(int p) { return p % 100; }
        internal static int Y(int p) { return p / 100 % 100; }
        internal static int Z(int p) { return p / 10000; }
        internal static int Distance(int a, int b) { return Z(a) == Z(b) ? Math.Abs(X(a) - X(b)) + Math.Abs(Y(a) - Y(b)) : 999; }
        internal static readonly int[] Steps = { -100, 1, 100, -1 };
        internal static readonly string[] Areas = { "Neoni House", "Basement", "Upper room", "Lantern Lane", "1   Glowpool", "2   Lost railway", "3   Crystal heart", "Market", "Tea house", "Repair shop", "Garden cottage", "Clinic", "Cottage I", "Cottage II", "Cottage III", "Cottage IV", "Mill cottage", "Tidebell Beach", "Town hall", "Joinery", "Orchard kitchen" };
        internal static readonly string[] Faces = { "north", "east", "south", "west" };
        internal static readonly string[] Looks = { "Wolf courier", "Cat barista", "Dragonkin mechanic" };
        // Slot three is still valid in older saves. Keep its nine choices
        // untouched and show the courier until the player chooses a preset.
        internal const int LegacyLook = 3;
        internal static int Preset(int look) { return look==LegacyLook ? 0 : look; }
        private static readonly int[] OutfitLimits = { 2,4,4,6,4,4,4,3,4 };
        internal static readonly string[] Food = { "carrot", "lettuce", "fresh herbs", "garlic", "zucchini", "tomato", "potato", "capsicum", "chilli", "meal" };
        internal static readonly string[] Dishes = { "Carrot soup", "Lettuce cups", "Herb broth", "Roast garlic", "Zucchini ribbons", "Tomato soup", "Baked potato", "Roast capsicum", "Chilli relish" };
        private static readonly int[] GrowSeconds = { 32, 22, 25, 66, 30, 40, 46, 43, 48 };
        private static readonly int[] BestSeason = { 0, 1, 0, 3, 1, 2, 3, 2, 1 };
        internal bool InSeason(int crop) { return crop>=0 && crop<Meal && BestSeason[crop]==GrowingSeason; }
        internal bool SeasonalPlanting(int at) { return InSeason(S.Crop) && !Covered(at); }
        internal int GrowthTime(int at)
        {
            int seconds=GrowSeconds[Plant(at)];
            return S.SeasonalBeds.Contains(at) ? (seconds*3+2)/4 : seconds;
        }
        internal const int Meal = 9;
        internal static string PlantArt(int item) { return "neoni-crop-" + Food[item].Replace(' ', '-'); }
        internal static readonly string[] Buildings = { "market-stall", "inn", "forge", "cottage", "stone-house" };
        internal static readonly int[] Sites = { 31109, 30613, 30624, 31612, 31226 };
        // Row order in dive-wall-decor.png. Keep these next to the original Hang tools.
        internal static readonly string[] WallDecor = {
            "wall-clock", "spice-shelf", "herb-rail", "copper-cookware", "river-picture", "key-rack"
        };
        internal static readonly string[] TableDecor = {
            "neoni-bread-basket", "neoni-fruit-bowl", "neoni-sewing-box", "neoni-brush-pot",
            "neoni-teapot", "neoni-milk-jug", "neoni-honey-jar", "neoni-cake-stand", "neoni-mortar", "neoni-chopping-board"
        };
        internal static readonly string[] Kit = {
            "move", "apartment", "open-sliding-doorway", "long-window", "apartment-outer",
            "wood-planks", PoolTile, PondTile, CounterTile,
            Monitor, Biscuits, Sink, DeskPlant, Espresso, Reading, Desk, OfficeChair,
            TableDecor[0], TableDecor[1], TableDecor[2], TableDecor[3],
            TableDecor[4], TableDecor[5], TableDecor[6], TableDecor[7], TableDecor[8], TableDecor[9],
            "wall", "open-oak-door", "neoni-single-bed", "neoni-grow-bed-empty", "neoni-craft-workbench",
            "neoni-starter-stove", "fueled-smithy", "neoni-three-seat-sofa", "neoni-coffee-table", "neoni-armchair", "neoni-porch-planter",
            "neoni-starter-refrigerator", "neoni-low-bookshelf", "neoni-queen-bed", "neoni-bedside-table", "neoni-dining-set",
            "neoni-trailing-houseplant", "neoni-television-south", "neoni-bathtub",
            "neoni-toilet", "neoni-washing-machine", "neoni-henhouse-closed", "neoni-streetlight", "neoni-public-bench",
            Chest, Pantry, Lamp, "work-table", "neoni-coop-fence-straight",
            "neoni-straight-counter", "neoni-cafe-service-counter", "neoni-clinic-reception", "neoni-kitchen-bin", "neoni-bathroom-bin",
            "neoni-bathroom-vanity", "neoni-clothes-dryer", "neoni-fire-pit", "neoni-television-west",
            "neoni-corner-sofa", "neoni-corner-counter", "neoni-dining-chair", "neoni-shower-tray",
            "neoni-television-east", "neoni-television-north",
            "neoni-3d-printer", "neoni-soldering-station", "neoni-laundry-basket", "neoni-books-and-mug",
            "neoni-grocery-pantry-shelf", "neoni-grocery-produce-display", "neoni-cafe-booth", "neoni-cafe-table-for-two",
            "neoni-parts-shelf", "neoni-medical-cabinet", "neoni-clinic-examination-bed", "neoni-waiting-room-chairs", "neoni-parcel",
            "floor-slate-tile", "floor-steel-tile", "floor-sterile-tile", "floor-wood-floor",
            "flagstone", "cobblestone", "grass", "stairs up", "stairs down", "remove", Greenhouse, Coop, Byre, Hay, WaterTub, "picket", FarmGate, TreeWall, "lantern", WallShelf, WallPlant, WallCabinet,
            WallDecor[0], WallDecor[1], WallDecor[2], WallDecor[3], WallDecor[4], WallDecor[5], DeckRail
        };
        internal static readonly string[] Stations = { "neoni-starter-stove", "fueled-smithy", "neoni-craft-workbench" };
        internal readonly Dictionary<string, int[]> Layout = new Dictionary<string, int[]>();
        internal readonly Dictionary<int, int> Occupied = new Dictionary<int, int>();
        internal readonly DiveSave S;
        internal readonly string Art;
        private readonly string file;
        private readonly Random random = new Random();
        internal int Revision, ResourceRevision, HerFacing = 2, Job = -1, Shop = -1, Swing, Hurt, Damage, Walk, HerWalk;
        internal int Previous, PreviousHer;
        internal double StepLeft;
        internal const int StepDuration = 205;
        internal const int SwimDuration = 255;
        internal int StepSpan = StepDuration;
        internal bool Dirty;
        internal string Message = "";
        internal int Level { get { return Z(S.Player); } }
        internal bool Cave { get { return Level >= 4 && Level <= 6; } }
        internal static long Now { get { return DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond; } }
        internal static bool IsBed(string kind) { return kind == "neoni-single-bed" || kind == "neoni-queen-bed"; }

        internal static string SavedTown(string root)
        {
            string path = Path.Combine(root,"dive-v1.json");
            if (File.Exists(path)) return path;
            if (File.Exists(path + ".bak")) return path + ".bak";
            return File.Exists(path + ".new") ? path + ".new" : null;
        }

        // A renderer never enumerates the live save from a worker. Reuse the
        // save format in memory, with independent indices and no save path.
        internal DiveWorld RenderCopy()
        {
            return new DiveWorld(this);
        }

        private DiveWorld(DiveWorld source)
        {
            Art=source.Art;
            foreach (var item in source.Layout) Layout.Add(item.Key,item.Value);
            foreach (var item in source.Occupied) Occupied.Add(item.Key,item.Value);
            Revision=source.Revision;
            ResourceRevision=source.ResourceRevision;
            using (var data=new MemoryStream(81920))
            {
                var codec=new DataContractJsonSerializer(typeof(DiveSave));
                codec.WriteObject(data,source.S);
                data.Position=0;
                S=(DiveSave)codec.ReadObject(data);
            }
        }

        internal DiveWorld(string root)
        {
            file = Path.Combine(root, "dive-v1.json");
            Art = Path.Combine(root, "art");
            byte[] layout = ModWeb.Read(Art, "dive-layout.txt");
            if (layout == null) throw new FileNotFoundException("Missing town layout.");
            foreach (string row in System.Text.Encoding.UTF8.GetString(layout).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split(' ');
                Layout.Add(f[0], new[] { int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]) });
            }
            // Existing installations keep their layout file when new sprites are
            // unpacked. Fill the added rows in memory without replacing local edits.
            foreach (string key in new[] { "floor-steel-tile", "floor-sterile-tile", "floor-wood-floor", Door, Window })
                if (!Layout.ContainsKey(key)) Layout.Add(key,new[] {1,1,FloorTile(key) ? 3 : 1});
            string saved = SavedTown(root);
            if (saved != null)
            {
                Dirty = saved != file;
                using (Stream input = File.OpenRead(saved)) S = (DiveSave)new DataContractJsonSerializer(typeof(DiveSave)).ReadObject(input);
                if (S.Version < 1 || S.Version > 9 || S.Look < 0 || S.Look > LegacyLook || !ValidPosition(S.Player) || !ValidPosition(S.Her) ||
                    S.Zoom < 32 || S.Zoom > 96 || S.Facing < 0 || S.Facing > 3 || S.Health < 1 || S.Health > 10 ||
                    !S.Pieces.ContainsKey(S.Bed) || !IsBed(S.Pieces[S.Bed])) throw new InvalidDataException("Unknown town save");
                if (S.TownZoom<32 || S.TownZoom>96) S.TownZoom=Math.Max(80,S.Zoom);
                if (S.Life==null) S.Life=new DiveLife();
                if (Life.Health<1 || Life.Health>10 || Life.Clock<0 || Life.Animals==null) throw new InvalidDataException("Invalid household");
                foreach (var animal in Life.Animals)
                    if (animal==null || animal.Type<0 || animal.Type>=Breeds.Length || !Inside(animal.At) || Z(animal.At)!=0 ||
                        !Inside(animal.Home) || Z(animal.Home)!=0) throw new InvalidDataException("Invalid animal");
                // Earlier towns have carrots only. Their crop times and stock stay in place.
                if (S.Hangings == null) S.Hangings = new Dictionary<int,string>();
                if (S.Edges == null) S.Edges = new Dictionary<int,string>();
                if (S.Turns == null) S.Turns = new Dictionary<int,int>();
                if (S.Produce == null) S.Produce = new int[8];
                if (S.Plantings == null) S.Plantings = new Dictionary<int, int>();
                if (S.SeasonalBeds==null) S.SeasonalBeds=new HashSet<int>();
                if (S.Watered == null) S.Watered = new Dictionary<int, long>();
                if (S.Outfit == null) S.Outfit = new int[9];
                for (int i=0;i<Math.Min(OutfitLimits.Length,S.Outfit.Length);i++)
                    if (S.Outfit[i]<0 || S.Outfit[i]>=OutfitLimits[i]) throw new InvalidDataException("Unknown traveller appearance");
                if (S.Supplies == null) S.Supplies = new Dictionary<string, int>();
                if (S.Boxes == null) S.Boxes = new Dictionary<int, Dictionary<string, int>>();
                if (S.Lights == null) S.Lights = new Dictionary<int, bool>();
                if (S.Produce.Length != 8 || S.Outfit.Length != 9 || S.Crop < 0 || S.Crop >= Meal ||
                    S.Transfer != null && (S.TransferItem < 0 || S.TransferItem > Meal || (S.TransferAmount != 1 && S.TransferAmount != -1)))
                    throw new InvalidDataException("Unknown basket");
                foreach (int crop in S.Plantings.Values) if (crop < 0 || crop >= Meal) throw new InvalidDataException("Unknown crop");
                if (S.Version<8)
                {
                    S.Lots=(int[])Sites.Clone();
                    S.Cleared=new List<int>();
                    S.Regrowth=new List<DiveGrowth>();
                }
                if (S.Lots==null || S.Lots.Length!=Sites.Length || S.Cleared==null || S.Regrowth==null)
                    throw new InvalidDataException("Unknown town layout");
                foreach (var growth in S.Regrowth)
                    if (growth==null || !Inside(growth.Origin) || (Z(growth.Origin)!=0 && Z(growth.Origin)!=3) ||
                        (growth.Kind!="tree" && growth.Kind!="stone" && growth.Kind!="shrub")) throw new InvalidDataException("Unknown forest resource");
                if (S.Version<9) SplitBeds();
                if (S.Trays==null) S.Trays=new Dictionary<int,DiveTray[]>();
                if (S.Version < 3) RedrawLegacyLane();
                else foreach (var piece in S.Pieces) Index(piece.Key, piece.Value);
                if (S.Version < 4) ShapeCaves(true);
                else if (S.InteriorRevision<2) UpgradeGlowExit();
                ReadTown();
                if ((S.Version == 3 || S.Version == 4) && Kind(30538) != "mill") Riverside();
                if (S.Version < 6) { UpgradeHome(); Dirty = true; }
                if (S.Version < 7) { TileHome(); TownRooms(); Dirty = true; }
                if (S.Version<8)
                {
                    S.DeepWoods=S.SpacedLanterns=S.SquareFitted=S.TownWoods=S.WideStreets=false;
                    ForestEdges();
                }
                if (S.Version<9)
                {
                    S.Version=9;
                    Dirty=true;
                }
                if (Cave) SetSlimesBack(S.Player);
                if (!Together && Z(S.Her)>=3) GoRest();
                if (Together) Activity="Following";
                foreach (var pair in S.Trays)
                {
                    if (pair.Value==null || pair.Value.Length!=TrayCount || Kind(pair.Key)!=Greenhouse || At(pair.Key)!=pair.Key)
                        throw new InvalidDataException("Unknown greenhouse");
                    foreach (var tray in pair.Value)
                        if (tray!=null && (tray.Crop<0 || tray.Crop>=Meal || tray.Due<=0)) throw new InvalidDataException("Unknown seed");
                }
                foreach (var pair in S.Boxes)
                {
                    if (pair.Value == null || Stock(Kind(pair.Key))==null || At(pair.Key) != pair.Key || Used(pair.Key) > Capacity)
                        throw new InvalidDataException("Unknown storage");
                    foreach (int count in pair.Value.Values) if (count < 0 || count > Capacity) throw new InvalidDataException("Invalid stock");
                }
                foreach (var portal in S.Travel) if (!Inside(portal.Value) || !S.Pieces.ContainsKey(portal.Key)) throw new InvalidDataException("Missing doorway");
            }
            else
            {
                S = new DiveSave();
                Start();
                ForestEdges();
            }
            bool legacyGear=S.Forged==0;
            S.Forged=(S.Forged&28)|3;
            foreach (var piece in S.Pieces)
                if (piece.Value=="empty-cache") LearnPattern(Z(piece.Key));
            if (legacyGear) { S.Forged|=patterns; Dirty=true; }
            if (!HasRelic(S.Relic)) S.Relic=0;
            // Older maps stored two people as blocking furniture. The courier
            // could also have moved during street widening.
            foreach (int p in new List<int>(S.Pieces.Keys))
                if (S.Pieces[p]=="courier" || S.Pieces[p]=="barista")
                {
                    Remove(p);
                    Dirty=true;
                }
            if (!S.TownWoods) PlantWoods();
            if (!S.WideStreets) ClearStreets();
            if (!S.SquareFitted) DressSquare();
            if (!S.SpacedLanterns) SpaceLanterns();
            if (!S.GardenLighting) FitGardenLight();
            if (!S.DeepWoods) ExtendWoods();
            if (!S.ForestLandmarks) ForestLandmarks();
            SeparateFurniture(saved!=null && S.Tops==null);
            StarterPens();
            if (S.InteriorRevision<1)
            {
                FitStarterBathroom();
                S.InteriorRevision=1;
                Dirty=true;
            }
            if (S.InteriorRevision<2)
            {
                SeatingAisles();
                S.Player=DryApproach(S.Player,S.Her);
                S.Her=DryApproach(S.Her,S.Player);
                S.InteriorRevision=2;
                Dirty=true;
            }
            if (S.InteriorRevision<3)
            {
                ClearRoomFronts();
                S.InteriorRevision=3;
                Dirty=true;
            }
            if (S.InteriorRevision<4)
            {
                OpenStarterPorch();
                S.InteriorRevision=4;
                Dirty=true;
            }
            if (S.InteriorRevision<5)
            {
                FitPorchRailing();
                SideGarden();
                BasementBorder();
                S.InteriorRevision=5;
                Dirty=true;
            }
            if (Life.FarmStock==null || Life.FarmStock.Length!=3) Life.FarmStock=new[]{4,2,3};
            if (!S.EastGreen) ExtendGreen();
            if (!S.OrchardFitted) FitOrchard();
            ReadVisitors();
        }

        // Only the game thread reads the town. The writer owns a complete
        // JSON snapshot and never touches the live collections.
        private Task writer;
        private bool saveAgain;

        private void FinishWrite()
        {
            if (writer==null) return;
            try { writer.GetAwaiter().GetResult(); }
            catch { Dirty=true; throw; }
            finally { writer=null; }
        }

        // Save files written since start, for the frame counters.
        internal static int Writes;

        internal void QueueSave()
        {
            if (writer!=null && !writer.IsCompleted)
            {
                saveAgain |= Dirty;
                return;
            }
            FinishWrite();
            saveAgain=false;
            if (!Dirty || S.Look<0) return;
            var snapshot=new MemoryStream(81920);
            new DataContractJsonSerializer(typeof(DiveSave)).WriteObject(snapshot,S);
            writer=Task.Run(delegate { using (snapshot) WriteSave(snapshot); });
            Dirty=false;
        }

        // Closing the window and both sides of a fridge transaction need
        // the file on disk before returning.
        internal void Save()
        {
            if (writer!=null)
            {
                try { FinishWrite(); }
                catch (IOException) { } // Retry the latest state below.
                catch (UnauthorizedAccessException) { }
            }
            saveAgain=false;
            if (!Dirty || S.Look < 0) return;
            WriteSave(null);
            Dirty=false;
        }

        internal bool PollSave()
        {
            if (writer==null || !writer.IsCompleted) return false;
            FinishWrite();
            if (saveAgain) QueueSave();
            return writer==null;
        }

        private void WriteSave(MemoryStream snapshot)
        {
            // Keep the only surviving copy untouched during a recovery write.
            string temp = !File.Exists(file) && File.Exists(file + ".new") ? file + ".recover" : file + ".new";
            using (FileStream stream = File.Create(temp))
            {
                if (snapshot==null) new DataContractJsonSerializer(typeof(DiveSave)).WriteObject(stream,S);
                else snapshot.WriteTo(stream);
                stream.Flush(true);
            }
            if (File.Exists(file))
            {
                File.Copy(file, file + ".bak", true);
                File.Replace(temp, file, null);
            }
            else File.Move(temp, file);
            System.Threading.Interlocked.Increment(ref Writes);
        }

        internal int Plant(int at)
        {
            int crop;
            return S.Plantings.TryGetValue(at, out crop) ? crop : 0;
        }

        internal int Count(int item)
        {
            return item == 0 ? S.Roots : item == Meal ? S.Meals : S.Produce[item - 1];
        }

        private void Add(int item, int amount)
        {
            if (item == 0) S.Roots += amount;
            else if (item == Meal) S.Meals += amount;
            else S.Produce[item - 1] += amount;
            Dirty = true;
        }

        private Func<string, int, string> kitchen;
        private Action<string, string> commit;

        internal void BindKitchen(Func<string, int, string> preview, Action<string, string> write, string receipt)
        {
            kitchen = preview; commit = write;
            if (S.Transfer == null) return;
            if (receipt == S.Transfer) Add(S.TransferItem, S.TransferAmount);
            S.Transfer = null;
            Dirty = true;
            Save();
        }

        internal bool AtFridge
        {
            get
            {
                foreach (int step in Steps) if (Kind(S.Player + step) == "neoni-starter-refrigerator" && Passage(S.Player,S.Player+step)) return true;
                return false;
            }
        }

        internal string Stock(int item) { return kitchen == null ? null : kitchen(Food[item], 0); }

        internal void Share(int item, bool give)
        {
            if (!AtFridge || kitchen == null || commit == null || S.Look < 0) { Message = "Stand beside the kitchen fridge"; return; }
            if (give && Count(item) < 1) { Message = "None in your bag"; return; }
            string next = kitchen(Food[item], give ? 1 : -1);
            if (next == null) { Message = give ? "No room in the fridge" : "No whole portion available"; return; }
            // A receipt in her store distinguishes a completed transfer from a cancelled one after interruption.
            S.Transfer = Guid.NewGuid().ToString("N");
            S.TransferItem = item;
            S.TransferAmount = give ? -1 : 1;
            Dirty = true;
            try { Save(); commit(next, S.Transfer); }
            finally { S.Transfer = null; Dirty = true; }
            Add(item, S.TransferAmount);
            Message = (give ? "Stored one portion of " : "Packed one portion of ") + Food[item];
            Save();
        }

        internal const string Soil="neoni-grow-bed-empty", Greenhouse="greenhouse";
        internal static bool CropTile(string kind) { return kind.StartsWith("neoni-grow-bed-",StringComparison.Ordinal); }
        private static readonly int[] BedOffsets={0,1,100,101};

        // Old beds showed four plants with one timer. Give each visible plant
        // its own square, including the progress of partially grown crops.
        private void SplitBeds()
        {
            foreach (var piece in new List<KeyValuePair<int,string>>(S.Pieces))
            {
                if (!CropTile(piece.Value)) continue;
                int at=piece.Key;
                foreach (int d in BedOffsets)
                {
                    if (d==0) continue;
                    S.Pieces.Add(at+d,piece.Value);
                    if (S.Plantings.ContainsKey(at)) S.Plantings.Add(at+d,S.Plantings[at]);
                    if (S.SeasonalBeds.Contains(at)) S.SeasonalBeds.Add(at+d);
                    if (S.Due.ContainsKey(at)) S.Due.Add(at+d,S.Due[at]);
                    if (S.Watered.ContainsKey(at)) S.Watered.Add(at+d,S.Watered[at]);
                }
            }
        }

        internal Size Foot(string kind)
        {
            int landmark = Array.IndexOf(Landmarks,kind);
            if (landmark >= 0) return GardenSizes[landmark];
            if (CropTile(kind)) return new Size(1,1);
            if (kind==Greenhouse || kind==Coop) return new Size(3,2);
            if (kind==Byre) return new Size(4,2);
            if (kind==Hay) return new Size(2,1);
            if (kind==Desk) return new Size(2,1);
            if (kind == "hutch") return new Size(4, 1);
            if (kind == "counter") return new Size(3, 1);
            if (kind == Cottage) return new Size(4,3);
            if (kind == "home") return new Size(6, 5);
            if (kind == "cherry") return new Size(2, 2);
            int shop = Array.IndexOf(Buildings, kind);
            if (shop >= 0) return shop == 0 ? new Size(4, 3) : new Size(5, 4);
            if (kind == "work-table") kind = "neoni-repair-workbench";
            int[] data;
            return Layout.TryGetValue(kind, out data) ? new Size(data[0], data[1]) : new Size(1, 1);
        }

        internal static Rectangle Bounds(int level)
        {
            if (level <= 2) return new Rectangle(1, 1, 39, 29);
            if (level == 3) return new Rectangle(1, 1, 84, 56);
            if (level == Harbour) return new Rectangle(1,1,30,20);
            if (level <= 6) return new Rectangle(7, 6, 27, 19);
            return new Rectangle(16, 11, 9, 8);
        }

        private bool ValidPosition(int p)
        {
            return Inside(p) || (S.Version < 3 && Z(p) >= 7 && Z(p) < Areas.Length &&
                new Rectangle(14, 10, 13, 10).Contains(X(p), Y(p)));
        }

        internal static bool Inside(int p)
        {
            return p > 0 && Z(p) < Areas.Length && Bounds(Z(p)).Contains(X(p), Y(p));
        }

        internal IEnumerable<int> Cells(int at, string kind, int turns = -1)
        {
            if (kind == "site") kind = Buildings[Array.IndexOf(S.Lots, at)];
            Size s = Foot(kind,turns < 0 ? Turn(at) : turns);
            for (int y = 0; y < s.Height; y++)
                for (int x = 0; x < s.Width; x++) yield return at + y * 100 + x;
        }

        private void Index(int at, string kind)
        {
            if (kind=="arbour" && Z(at)==3) Pavilion=at;
            foreach (int p in Cells(at, kind))
            {
                if (!Inside(p)) throw new InvalidDataException("Outside map");
                if (Occupied.ContainsKey(p)) throw new InvalidDataException(kind + " at " + at + " overlaps " + Occupied[p]);
                Occupied.Add(p, at);
            }
        }

        internal static bool Resource(string kind)
        {
            return Tree(kind) || kind=="stone" || kind=="ore" || kind=="shrub" ||
                kind.StartsWith("spent-") || kind.StartsWith("neoni-grow-bed-");
        }

        private void Put(int at, string kind)
        {
            Index(at, kind);
            S.Pieces.Add(at, kind);
            FixtureChanged(at,kind,true);
            if (Resource(kind)) ResourceRevision++; else Revision++;
        }

        private void Remove(int at)
        {
            string kind=S.Pieces[at];
            if (at==Pavilion) Pavilion=0;
            FixtureChanged(at,kind,false);
            foreach (int p in Cells(at, S.Pieces[at])) Occupied.Remove(p);
            S.Pieces.Remove(at);
            S.Turns.Remove(at);
            S.Due.Remove(at);
            S.Plantings.Remove(at);
            if (Life.MarketBeds!=null) Life.MarketBeds.Remove(at);
            S.SeasonalBeds.Remove(at);
            S.Watered.Remove(at);
            if (Resource(kind)) ResourceRevision++; else Revision++;
        }

        internal int At(int p) { int at; return Occupied.TryGetValue(p, out at) ? at : 0; }
        internal string Kind(int p) { int at = At(p); return at == 0 ? "" : S.Pieces[at]; }
        internal bool Free(int p)
        {
            if (Z(p)==Harbour) return CoastGround(p);
            string kind = Kind(p);
            return Inside(p) && (Z(p) != 3 || !Water(X(p),Y(p))) && Walkable(p) && (kind == "" || kind==FarmGate || kind == "open-oak-door" || kind.StartsWith("spent-"));
        }

        // Swimmers can enter built water. Placement, arrivals and getting out
        // of bed still require dry ground. The town river keeps its bridges.
        internal bool InWater(int p) { return Basin(Kind(p)); }
        // Keep the saved 2 x 2 reservation so a new piece cannot seal the
        // approach to both arms. Feet may pass through the empty quadrant.
        internal bool CornerApproach(int p)
        {
            int at=At(p);
            if (at==0) return false;
            string kind=S.Pieces[at];
            if (kind!="neoni-corner-counter" && kind!="neoni-corner-sofa") return false;
            int turn=Turn(at);
            return p==at+(turn<2 ? 100 : 0)+(turn==0 || turn==3 ? 1 : 0);
        }

        internal bool Traversable(int p)
        {
            return Free(p) || InWater(p) || CropTile(Kind(p)) || (CornerApproach(p) && Walkable(p));
        }

        private void Room(int z, int left, int top, int right, int bottom)
        {
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    int p = Cell(z, x, y);
                    S.Floors[p] = "wood-planks";
                    if (x == left || x == right || y == top || y == bottom) Put(p, y == bottom && x == 20 ? "open-oak-door" : "wall");
                }
        }

        private void Portal(int at, string kind, int landing)
        {
            Put(at, kind);
            S.Travel.Add(at, landing);
        }

        private void Link(int a, int b)
        {
            Portal(a, Z(b) == 2 || Z(a) == 1 ? "up" : "down", b + 100);
            Portal(b, Kind(a) == "up" ? "down" : "up", a + 100);
        }

        private void Start()
        {
            StarterFloor(1);
            StarterFloor(2);
            Put(11615,"up");
            Put(21625,"down");
            OriginalHome();
            TileHome();
            Put(1921, "neoni-porch-planter");
            Put(2118, "lantern");
            S.Turns[2118]=2;
            S.Lights[2118]=true;
            S.GardenLighting=true;
            foreach (int d in BedOffsets)
            {
                Put(1916+d,"neoni-grow-bed-mature");
                Put(1918+d,Soil);
                Put(1922+d,Soil);
            }
            Put(1925, "neoni-henhouse-closed");
            Portal(2220, "lane", HomeStep);
            Portal(GlowExit, "up", 30620);
            Link(40829, 52110);
            Link(50829, 62110);
            ShapeCaves(false);
            GardenEdges();
            Settle(new[] { true, false, false, false, false });
            TownRooms();
        }

        // Watering doubles the remaining growth rate. Recover the same visual stage on reload.
        internal int CropStage(int at, long now)
        {
            if (Kind(at) == "neoni-grow-bed-mature") return 3;
            long left = (S.Due[at] - now) * (S.Watered.ContainsKey(at) ? 2 : 1);
            int span = GrowthTime(at);
            return left * 3 > span * 2 ? 0 : left * 3 > span ? 1 : 2;
        }

        private long previousGrowth;
        internal void Grow(long now)
        {
            GrowResources(now);
            List<int> ready = null;
            foreach (var pair in S.Due)
                if (pair.Value <= now && (CropTile(Kind(pair.Key)) || (pair.Key != S.Player && pair.Key != S.Her && !S.Monsters.ContainsKey(pair.Key) &&
                    (StepLeft <= 0 || pair.Key != Previous) && ((HerMotion==0 && (!Together || StepLeft<=0)) || pair.Key!=PreviousHer) &&
                    (pair.Key != S.Wake || !Kind(pair.Key).StartsWith("spent-")))))
                {
                    if (ready == null) ready = new List<int>();
                    ready.Add(pair.Key);
                }
            foreach (int p in S.Plantings.Keys)
                if (Kind(p) == "neoni-grow-bed-seedlings" && CropStage(p,previousGrowth) != CropStage(p,now))
                {
                    ResourceRevision++;
                    break;
                }
            previousGrowth = now;
            if (ready == null) return;
            foreach (int p in ready)
            {
                string kind = Kind(p);
                if (kind == "neoni-grow-bed-seedlings") { S.Pieces[p] = "neoni-grow-bed-mature"; ResourceRevision++; }
                else if (kind.StartsWith("spent-")) { S.Pieces[p] = kind.Substring(6); ResourceRevision++; }
                S.Due.Remove(p);
            }
            Dirty = true;
        }

        // All street doors face south. Wide sprites span several solid
        // squares. Accept the centre and its immediate neighbours along the front.
        internal bool Doorway(int at)
        {
            int destination;
            if (at==0 || !S.Travel.TryGetValue(at,out destination)) return false;
            if (Z(at)==3) return true;
            return Z(destination)==3;
        }

        internal bool AtDoorway(int at,int face)
        {
            if (face!=(Level==3 ? 0 : 2) || !Doorway(at) || !Passage(S.Player,S.Player+Steps[face])) return false;
            if (Level==3)
            {
                Size size=Foot(Kind(at));
                int front=Landing(at,size);
                if (Math.Abs(S.Player-front)>1) return false;
            }
            return true;
        }

        // The visible doorstep is wider than the portal tile. A side approach
        // needs a clear route via the real landing, never through a wall.
        internal int ApproachDoor(int face)
        {
            int ahead=S.Player+Steps[face], at=At(ahead);
            if (at!=0 || (face&1)!=0 || !Passage(S.Player,ahead)) return at;
            if (face!=(Level==3 ? 0 : 2)) return 0;
            for (int dx=-1;dx<=1;dx+=2)
            {
                int side=S.Player+dx, door=At(ahead+dx);
                if (!Doorway(door) || !Free(side) || !Passage(S.Player,side) || !Passage(side,ahead+dx)) continue;
                if (Level==3 && side!=Landing(door,Foot(Kind(door)))) continue;
                return door;
            }
            return 0;
        }

        internal bool Move(int face)
        {
            Seated=0;
            int to = S.Player + Steps[face];
            bool canMove=Traversable(to) && Passage(S.Player,to) && !S.Monsters.ContainsKey(to);
            // Keep looking down the rod when the water blocks a step.
            if (!canMove && CastTicks>0) return false;
            if (S.Facing != face) Dirty = true;
            S.Facing = face;
            if (Level==Harbour && Crossing) { CrossBay(); return true; }
            int portal=ApproachDoor(face);
            if (!canMove || (portal!=0 && portal!=At(to) && !S.Monsters.ContainsKey(to)))
            {
                if (!AtDoorway(portal,face)) return false;
                Visit(S.Travel[portal]);
                S.Facing=face;
                return true;
            }
            Dirty = true;
            int old = S.Player;
            Previous = old;
            if (Together) PreviousHer = S.Her;
            StepSpan = InWater(old) || InWater(to) ? SwimDuration : StepDuration;
            StepLeft = StepSpan;
            CastTicks=0;
            S.Player = to;
            Walk = Walk % 2 + 1;
            if (Together && (Distance(S.Her,to)!=1 || !Passage(S.Her,to))) MoveHer(old);
            else if (!Together && S.Her==to) { PreviousHer=to; MoveHer(old); HerMotion=HerSpan=4; }
            if (Guest.Outside==to || Guest.Outside==S.Her) RoomVisit();
            return true;
        }

        internal void MoveHer(int p)
        {
            int direction = Array.IndexOf(Steps, p - S.Her);
            HerFacing = direction < 0 ? 2 : direction;
            HerWalk = HerWalk % 2 + 1;
            S.Her = p;
        }

        internal void Visit(int to)
        {
            Seated=0;
            Hops.Clear();
            DrillTicks=HerStrike=0;
            if (Z(to) != Level && Z(to) >= 4 && Z(to) <= 6) SetSlimesBack(to);
            CastTicks=0;
            S.Player = to;
            if (Life.Follow)
            {
                MoveHer(to);
                if (Level >= 7 && Free(to + 1) && Passage(to,to+1) && SpeakerAt(to+1)<0) MoveHer(to + 1);
                else foreach (int step in Steps)
                    if (Free(to + step) && Passage(to,to+step) && SpeakerAt(to+step)<0 &&
                        !S.Monsters.ContainsKey(to + step)) { MoveHer(to + step); break; }
                HerMotion=0;
            }
            Swing = Damage = Walk = HerWalk = 0;
            StepLeft = 0;
            S.Facing = 2;
            Hurt = 14;
            Dirty = true;
            if (S.Visitors!=null) RoomVisit();
            Message = Areas[Level];
        }

        internal int Nearby()
        {
            if (Crossing) return S.Player;
            if (Seated!=0) return At(Seated);
            if (CropTile(Kind(S.Player))) return S.Player;
            int ahead = S.Player + Steps[S.Facing];
            if (SpeakerAt(ahead)>=0 && Passage(S.Player,ahead)) return ahead;
            if (Usable(ahead)) return At(ahead);
            int portal=ApproachDoor(S.Facing);
            if (Doorway(portal) && AtDoorway(portal,S.Facing)) return portal;
            foreach (int step in Steps)
                if (Usable(S.Player + step)) return At(S.Player + step);
            if (Level==3 || GuestIndex>=0 || (Life.BreakAt!=0 && Z(Life.BreakAt)==Level))
                foreach (int step in Steps)
                    if (SpeakerAt(S.Player+step)>=0 && Passage(S.Player,S.Player+step)) return S.Player+step;
            return 0;
        }

        internal static bool Tree(string kind)
        {
            return kind=="tree" || kind=="apple" || kind=="cherry";
        }

        private bool Usable(int p)
        {
            if (!Passage(S.Player,p)) return false;
            string kind = Kind(p);
            return IsTap(At(p)) || Seat(kind) || S.Travel.ContainsKey(At(p)) || kind == TownBoard || IsCounter(At(p)) || IsBed(kind) || Station(kind) >= 0 || Storage(kind) || Light(kind) ||
                kind == "mill" || kind == "well" || kind == "cart" || kind == "arbour" || kind == "guidepost" ||
                kind == "supplies" || kind=="shrub" || Tree(kind) || kind == "stone" || kind == "ore" || kind == "site" || kind == "keeper" ||
                kind == "neoni-starter-refrigerator" || kind.StartsWith("neoni-grow-bed-");
        }

        internal string Hint(int p)
        {
            if (Crossing && p==S.Player) return Level==3 ? "Visit Tidebell Beach" : "Return to Lantern Lane";
            int visitor=SpeakerAt(p);
            if (visitor>=0) return NamesInTown[visitor]+"   ·   "+Jobs[visitor];
            if (IsTap(p)) return TapHint;
            string kind = Kind(p);
            if (FarmPickup(kind) && ProduceReady>0) return "Collect farm goods ("+ProduceReady+")";
            if (Seat(kind)) return Seated==0 ? "Sit down" : "Stand up";
            int site = Array.IndexOf(S.Lots, p);
            if (kind == "mill") return "Watermill   •   Storage and seed trade";
            if (kind == "well" && !S.Due.ContainsKey(p)) return S.Health < 10 ? "Drink spring water" : "Spring well   •   Full health";
            if (kind == "cart") return "Read the market note";
            if (kind == "guidepost") return "Read directions";
            if (kind == "arbour") return MarketOpen ? "Night market" : "Festival calendar";
            if (kind == "supplies") return "Open the miners’ chest";
            if (RockEdge(p)) return "Rock ledge";
            if (kind == "canopy") return "Woodland edge   •   Gather from the trees in the clearing";
            if (kind=="shrub") return "Cut";
            if (Tree(kind)) return "Chop";
            if (kind == "pond") return "Lily pond";
            if (kind == "site") return Areas[7 + site] + "   /   " + StageName(site);
            if (kind == TownBoard) return "Read the town board";
            if (IsCounter(p)) return S.Town[Level-7].Outside==0 ? "Trade with " + NamesInTown[Level - 7] : "Use the shop counter";
            if (S.Travel.ContainsKey(p)) return "Go to " + Areas[Z(S.Travel[p])];
            if (kind == "stone" || kind == "ore") return "Mine";
            if (kind == "neoni-starter-refrigerator") return "Share food with the household";
            if (kind == "neoni-grow-bed-seedlings") return (S.Watered.ContainsKey(p) ? "Watered " : "Water ") + Food[Plant(p)] + "   •   " + Math.Max(0, S.Due[p] - Now) + "s";
            if (S.Due.ContainsKey(p)) return "Ready in " + Math.Max(0, S.Due[p] - Now) + "s";
            if (kind == "neoni-grow-bed-empty") return "Plant " + Food[S.Crop] + (SeasonalPlanting(p) ? "   +1 yield" : "") + "    I   Choose seeds";
            if (kind == "neoni-grow-bed-mature") return "Harvest " + Food[Plant(p)] + (S.SeasonalBeds.Contains(p) ? "   +1 yield" : "");
            if (IsBed(kind)) return Level <= 2 ? "Rest and set home bed" : "Clover’s bed";
            if (kind==Greenhouse) return "Greenhouse    "+Used(p)+"/"+TrayCount;
            if (Storage(kind)) return StorageName(kind) + "    " + Used(p) + "/" + Capacity;
            if (Light(kind)) return S.Lights.ContainsKey(p) ? "Switch off" : "Switch on";
            int station = Station(kind);
            if (station >= 0) return station == 0 ? "Cook a meal" : station == 1 ? "Open smithy" : "Open workbench";
            return kind.Replace("neoni-", "").Replace('-', ' ');
        }

        private void WaterCrop(int p)
        {
            long now=Now;
            S.Watered[p]=now;
            S.Due[p]=now+Math.Max(0,S.Due[p]-now)/2;
        }

        internal void Use(int p)
        {
            if (Crossing && p==S.Player) { CrossBay(); return; }
            if (p == 0 || !Adjacent(p)) return;
            string kind = Kind(p);
            int station = Station(kind);
            Message = Hint(p);
            if (IsTap(p)) { Message=ServeBrew(); return; }
            if (Seat(kind)) { Sit(p); return; }
            if (!Tree(kind) && Array.IndexOf(Landmarks,kind) >= 0) { Landmark(p,kind); return; }
            if (kind=="shrub")
            {
                Give("bark",1);
                ClearResource(p,kind,Now+random.Next(50,91));
                Message="+1 bark";
                return;
            }
            if (FarmPickup(kind) && ProduceReady>0) { CollectFarm(); return; }
            if (kind == "supplies") { Supplies(p); return; }
            if (kind == "empty-cache" || kind.StartsWith("spent-")) return;
            if (kind == "canopy" || kind == "pond" || kind==Ridge) return;
            if (S.Travel.ContainsKey(p)) { Visit(S.Travel[p]); return; }
            if (IsCounter(p)) { Shop = Level - 7; return; }
            if (station >= 0)
            {
                if (!Begin(p, Plans(station)[0])) Message = "Missing materials";
                return;
            }
            if (Light(kind))
            {
                bool on = !S.Lights.Remove(p);
                if (on) S.Lights[p] = true;
                Message = on ? "Light on" : "Light off";
            }
            else if (kind == "site") { BuildSite(Array.IndexOf(S.Lots, p)); return; }
            else if (Tree(kind) || kind == "stone" || kind == "ore")
            {
                bool tree = Tree(kind);
                int n = (kind == "ore" ? 2 : 3) + (Held(tree ? "stone_hatchet" : "stone_pick") > 0 ? 2 : 0);
                Give(tree ? "log" : kind == "ore" ? "raw_iron" : "rocks", n);
                if (tree) Give("bark", 2);
                Message = "+" + n + (tree ? " wood    +2 bark" : " " + kind);
                // Planted trees are replaced by the builder, never by a timer in the square.
                if (tree && kind!="tree") { Remove(p); Dirty=true; return; }
                if (Level==0 || Level==3) { ClearResource(p,kind,Now+random.Next(50,91)); return; }
                S.Pieces[p] = "spent-" + kind;
                S.Due[p] = Now + random.Next(22, 45);
                ResourceRevision++;
                Dirty = true;
                return;
            }
            else if (IsBed(kind) && Level <= 2)
            {
                S.Bed = p; S.Wake = S.Player; S.Health = 10;
                Message = "Rested   /   You will wake at this bed";
            }
            else if (kind == "neoni-grow-bed-empty")
            {
                if (S.Seeds < 1) { Message = "Buy seeds at the market"; return; }
                S.Seeds--;
                if (Life.MarketBeds!=null) Life.MarketBeds.Remove(p);
                S.Pieces[p] = "neoni-grow-bed-seedlings";
                S.Plantings[p] = S.Crop;
                if (SeasonalPlanting(p)) S.SeasonalBeds.Add(p);
                S.Due[p] = Now + GrowthTime(p) + random.Next(0, 10);
                Message = "Planted " + Food[S.Crop] + (S.SeasonalBeds.Contains(p) ? "   •   "+SeasonName+" bonus" : "") + "    •    F to water";
            }
            else if (kind == "neoni-grow-bed-seedlings" && !S.Watered.ContainsKey(p))
            {
                WaterCrop(p);
                Message = "Watered    •    Half the remaining grow time";
            }
            else if (kind == "neoni-grow-bed-mature")
            {
                int picked = Plant(p);
                int yieldCount = S.Watered.Remove(p) ? 4 : 3;
                if (S.SeasonalBeds.Remove(p)) yieldCount++;
                Add(picked, yieldCount); S.Seeds += 2;
                S.Plantings.Remove(p);
                if (Life.MarketBeds!=null) Life.MarketBeds.Remove(p);
                S.Pieces[p] = "neoni-grow-bed-empty";
                Message = "Harvested    +" + yieldCount + " " + Food[picked] + "    +2 seeds";
            }
            Dirty = true;
            if (Resource(kind)) ResourceRevision++;
        }

        internal bool Adjacent(int at)
        {
            if (Crossing && at==S.Player) return true;
            if (Doorway(at) && ApproachDoor(S.Facing)==at && AtDoorway(at,S.Facing)) return true;
            int speaker=SpeakerAt(at);
            if (speaker>=0)
            {
                if (Distance(at,S.Player)==1 && Passage(S.Player,at)) return true;
                var person=Level!=3 && speaker==GuestIndex ? Guest : Speaker(speaker);
                return BenchSeat(person)==at && Distance(person.Outside,S.Player)==1 && Passage(S.Player,person.Outside);
            }
            if (at==S.Player && CropTile(Kind(at))) return true;
            foreach (int step in Steps) if (At(S.Player + step) == at && Passage(S.Player,S.Player+step)) return true;
            return false;
        }

        internal void Eat()
        {
            if (S.Health == 10 || S.Meals == 0) { Message = S.Health == 10 ? "Full health" : "Cook your harvest at the stove"; return; }
            S.Meals--; S.Health = Math.Min(10, S.Health + 5); Dirty = true; Message = "A hot meal";
        }

        internal static int Cost(string kind)
        {
            if (kind==Cottage) return 8;
            if (kind==Byre) return 8;
            if (kind==Greenhouse || kind==Coop) return 6;
            if (kind=="picket" || kind==Soil || kind==TreeWall) return 1;
            if (kind == "remove" || kind == "grass") return 0;
            if (kind==Desk || kind==OfficeChair || TopItem(kind) || Hanging(kind)) return 1;
            if (kind == "wall" || FloorTile(kind) || EdgeTool(kind) || Basin(kind) || kind==CounterTile) return 1;
            return 2;
        }

        internal bool Reserved(int p)
        {
            return p == S.Player || p == S.Her || S.Travel.ContainsValue(p) || p == S.Wake ||
                AnimalAt(p)!=null || (HerMotion>0 && p==PreviousHer) || (p!=0 && Guest.Outside==p) ||
                (Z(p)!=3 && TableVisitor(p)>=0);
        }

        internal void Build(int p, string kind, int turns = 0)
        {
            if (Hanging(kind)) { Hang(p,kind); return; }
            if (Level==3 && !TownBuild(p,kind,turns)) return;
            if (Level!=3 && (!CanBuild || Z(p)!=Level || !Inside(p))) { Message="Build at home or in town"; return; }
            if (Level>=7 && (Perimeter(p) || kind=="stairs up" || kind=="stairs down"))
            { Message="Keep the town entrance and outside walls intact"; return; }
            if (TopItem(kind)) { PlaceTop(p,kind,turns); return; }
            int at = At(p);
            string item;
            if (kind == "remove")
            {
                DiveTop top;
                if (S.Tops.TryGetValue(p,out top))
                {
                    FixtureChanged(p,top.Kind,false);
                    S.Tops.Remove(p);
                    S.Boards+=Cost(top.Kind);
                    Message="Reclaimed "+top.Kind.Substring(6).Replace('-',' ');
                    Revision++;
                    Dirty=true;
                    return;
                }
                if (S.Hangings.ContainsKey(p)) { Message="Lift the wall fitting first"; return; }
                if (at!=0 && HasTop(at)) { Message="Lift the items on top first"; return; }
                if (InWater(p) && SwimmerAt(p)) { Message="Wait for both swimmers to clear this square"; return; }
                if ((Kind(p) == "up" || Kind(p) == "down") && at != 11615 && at != 21625 &&
                    S.Travel[at] != 11715 && S.Travel[at] != 21725)
                {
                    int other = S.Travel[at] - 100;
                    S.Travel.Remove(at); S.Travel.Remove(other);
                    Remove(at); Remove(other);
                    S.Boards += 2;
                    Dirty = true;
                    Message = "Reclaimed both ends of the stairs";
                    return;
                }
                if (at == S.Bed || S.Travel.ContainsKey(at) || (at != 0 && Array.IndexOf(Kit, Kind(p)) < 0))
                { Message = at == S.Bed ? "Set a different bed first" : "Keep this spot clear"; return; }
                if (at != 0)
                {
                    if (Used(at) > 0) { Message = "Empty it before dismantling it"; return; }
                    S.Boxes.Remove(at);
                    S.Trays.Remove(at);
                    S.Lights.Remove(at);
                    if (Furnishings.TryGetValue(Kind(p), out item)) Give(item, 1);
                    else S.Boards += Cost(Kind(p));
                    Remove(at);
                }
                else if (S.Floors.Remove(p)) S.Boards++;
                else return;
            }
            else
            {
                bool floor = FloorTile(kind);
                if (kind=="move") return;
                if (EdgeTool(kind)) { Message = "Choose a tile edge"; return; }
                bool made = Furnishings.TryGetValue(kind, out item);
                if (made && Held(item) < 1) { Message = "Make a " + NameOf(item) + " at the workbench"; return; }
                int cost = made ? 0 : Cost(kind);
                if (S.Boards < cost) { Message = "Saw boards at the workbench"; return; }
                if (floor)
                {
                    if (kind == "grass") S.Floors.Remove(p);
                    else S.Floors[p] = kind;
                }
                else
                {
                    if (!FootprintFits(p,kind,turns,0)) { Message = "Keep doorways, occupied tiles and wall edges clear"; return; }
                    if (!AccessAfter(p,kind,turns,0,null)) return;
                    if (kind == "stairs up" || kind == "stairs down")
                    {
                        bool up = kind == "stairs up";
                        if ((Level == 1 && !up) || (Level == 2 && up)) { Message = "No floor in that direction"; return; }
                        int target = Cell(Level == 0 ? (up ? 2 : 1) : 0, X(p), Y(p));
                        if (!Inside(p + 100) || At(p + 100) != 0 || Reserved(target) || At(target) != 0 || At(target + 100) != 0)
                        { Message = "Clear both floors and the steps below"; return; }
                        if (!ClearApproaches(target,kind,0,0,new HashSet<int>{target},null))
                        { Message="Keep the other floor's furniture clear"; return; }
                        Link(p, target);
                    }
                    else
                    {
                        if (turns != 0) S.Turns[p] = turns;
                        Put(p, kind);
                    }
                }
                S.Boards -= cost;
                if (made) Give(item, -1);
            }
            HouseEdited(p);
            Message = Level==3 ? "Town updated" : "House updated";
            Dirty = true;
            Revision++;
        }

        internal void ReturnHome()
        {
            if (Free(S.Wake)) { Visit(S.Wake); return; }
            foreach (int tile in Cells(S.Bed, Kind(S.Bed)))
                foreach (int step in Steps)
                    if (Free(tile + step) && Passage(tile,tile+step)) { Visit(tile + step); return; }
        }

        internal static readonly string[] Relics={"Tide blade","Lotus wand","Phoenix blade","Jade wand"};
        private int patterns;
        internal readonly List<int> SpellPath=new List<int>();
        private int strikeFace;
        internal int SpellFacing
        {
            get
            {
                return Swing>0 ? strikeFace : S.Facing;
            }
        }
        internal bool HasRelic(int index) { return index>=0 && index<4 && (S.Forged&(1<<index))!=0; }
        internal bool Wand { get { return (S.Relic&1)!=0; } }
        private void LearnPattern(int floor)
        {
            if (floor==5 || floor==6) patterns|=1<<(floor-3);
        }

        internal bool RiverRod { get { return (S.Forged&16)!=0; } }
        // Transient display choice. A held prop never creates an item,
        // commits a delivery or changes which action F will take.
        private int carry=-1;
        private static readonly string[] CarryNames={"Empty hands","Weapon","Axe","Pickaxe","Fishing rod","Plate","Parcel"};
        internal int Carried
        {
            get
            {
                switch(carry)
                {
                    case 0: return -1;
                    case 1: return S.Relic;
                    case 2: return 4;
                    case 3: return 5;
                    case 4: return 7;
                    case 5: return S.Meals>0 ? 10 : -1;
                    case 6:
                        foreach (var person in S.Town) if (person.Accepted) return 9;
                        return Held("chest")>0 ? 9 : -1;
                    default: return Cave ? S.Relic : FishingDock>=0 ? 7 : -1;
                }
            }
        }

        internal void ChangeCarry()
        {
            if (carry<0) carry=Cave ? 1 : FishingDock>=0 ? 4 : 0;
            do { carry=(carry+1)%CarryNames.Length; } while (carry>0 && Carried<0);
            Message=carry==1 ? Relics[S.Relic] : CarryNames[carry];
        }
        private int NextForge
        {
            get
            {
                if ((patterns&4)!=0 && !HasRelic(2)) return 2;
                if ((patterns&8)!=0 && !HasRelic(3)) return 3;
                return RiverRod ? 0 : 4;
            }
        }
        private static readonly string[] ForgeParts={"","","iron_ingot","gear","planks"};
        internal string SmithOffer
        {
            get
            {
                int n=NextForge;
                if (n==0) return HasRelic(2) && HasRelic(3) ? "All three commissions complete" : "Bring Lee a pattern from a mine chest";
                return "7   "+(n==4 ? "River rod" : Relics[n])+"   ·   "+(n==3 ? 1 : 2)+" "+NameOf(ForgeParts[n]);
            }
        }
        internal void Commission()
        {
            if (!AtShop(2)) return;
            int n=NextForge;
            if (n==0) { Message=SmithOffer; return; }
            string part=ForgeParts[n];
            int cost=n==3 ? 1 : 2;
            if (Held(part)<cost) { Message="Bring "+cost+" "+NameOf(part)+" to the smithy"; return; }
            Give(part,-cost);
            S.Forged|=1<<n;
            Message=n==4 ? "River rod fitted   ·   More time to reel" : "Lee forged the "+Relics[n];
        }

        internal void Equip(int index)
        {
            if (index<0 || index>=Relics.Length) return;
            if (Swing>0) { Message="Finish casting first"; return; }
            if (!HasRelic(index)) { Message=(patterns&(1<<index))==0 ? "Find the chest in "+Areas[index+3] : "Take the pattern to Lee's smithy"; return; }
            S.Relic=index;
            carry=1;
            Dirty=true;
            Message=Relics[index]+(Wand ? "    •    Seeks one creature ahead" : "    •    Sweeps the tiles ahead");
        }

        internal int SwingSpan { get { return Wand ? 16 : 12; } }

        internal void Strike()
        {
            if (!Cave || Swing>0) return;
            strikeFace=S.Facing;
            Swing=SwingSpan;
            int damage=S.Relic>=2 ? 2 : 1;
            SpellPath.Clear();
            Dictionary<int,int> reach=CaveDistances(Wand ? 6 : 2,S.Player,strikeFace);
            if (!Wand)
            {
                foreach (int at in new List<int>(S.Monsters.Keys))
                    if (at!=S.Player && reach.ContainsKey(at)) HitSlime(at,damage);
                return;
            }
            // Follow the shortest walkable path, including bends around rock.
            int target=0,best=7;
            foreach (int at in S.Monsters.Keys)
            {
                int d;
                if (reach.TryGetValue(at,out d) && d>0 && d<best) { target=at; best=d; }
            }
            if (target==0) return;
            int p=target;
            SpellPath.Add(p);
            while (best>0)
            {
                foreach (int step in Steps)
                {
                    int d;
                    if (!reach.TryGetValue(p+step,out d) || d!=best-1) continue;
                    p+=step;
                    SpellPath.Add(p);
                    best=d;
                    break;
                }
            }
            HitSlime(target,damage);
        }

        private void HitSlime(int at,int damage=1)
        {
            Dirty=true;
            S.Monsters[at]-=damage;
            if (S.Monsters[at]>0) return;
            S.Monsters.Remove(at);
            Hops.Remove(at);
            S.Coins+=2;
            S.Ore++;
            Message=(Level==4 ? "Leaf slime" : Level==5 ? "Cave bat" : "Crystal crab")+" cleared    +2 coins    +1 ore";
        }

        // Only health and grounded positions persist. A leap commits to one
        // tile before take-off, so the player can sidestep the warning.
        internal sealed class Hop
        {
            internal int Target, Windup, Age, Rebound, Rest;
            internal bool Attack, Left, Alert;
            internal const int Flight=11;

            // The same endpoint joins the outward arc to a blocked landing.
            internal float Travel(float fraction)
            {
                if (Target!=0) return Math.Max(0,Math.Min(1,(Age+fraction-Windup)/Flight));
                if (Rebound==0 || Rest==0) return 0;
                float t=Math.Min(1,Math.Max(0,1-(Rest+Age+fraction)/Math.Min(6,Rest)));
                return t*t*(3-2*t);
            }
        }
        internal readonly Dictionary<int,Hop> Hops=new Dictionary<int,Hop>();
        private static readonly int[] HopSteps={-101,-99,99,101,-100,1,100,-1};

        // Check again on impact. Other creatures or the player can move
        // between the decision and landing, especially in narrow corridors.
        private bool LeavesExit(int from,int to)
        {
            if (Distance(to,S.Player)!=1) return true;
            foreach (int step in Steps)
            {
                int p=S.Player+step;
                if (p!=to && Traversable(p) && Passage(S.Player,p) &&
                    (p==from || !S.Monsters.ContainsKey(p))) return true;
            }
            return false;
        }

        private int HopTarget(int at,int distance,Dictionary<int,int> path)
        {
            int best=0;
            foreach (int step in HopSteps)
            {
                int p=at+step,next;
                if (!path.TryGetValue(p,out next) || next>=distance || S.Monsters.ContainsKey(p)) continue;
                if (StairApproach(p) && next!=0) continue;
                if (next!=0 && !LeavesExit(at,p)) continue;
                if (next!=0 && (p==S.Player || p==S.Her)) continue;
                int dx=X(p)-X(at),dy=Y(p)-Y(at);
                // Pursuit covers one square. Only a warned strike can reach
                // diagonally, and never across a blocked corner.
                if (dx!=0 && dy!=0 && (next!=0 || !Free(at+dx) || !Free(at+dy*100))) continue;
                bool claimed=false;
                foreach (Hop active in Hops.Values)
                    if (active.Target==p) { claimed=true; break; }
                if (claimed) continue;
                distance=next;
                best=p;
            }
            return best;
        }

        // Monsters do not affect the distance field. Reuse it until the
        // target steps or an edit (including mining) changes the terrain.
        private sealed class ChaseField
        {
            internal int Target, Layout, Resources;
            internal Dictionary<int,int> Cells;
        }
        private readonly ChaseField playerField=new ChaseField(), companionField=new ChaseField();
        private readonly List<int> activeMonsters=new List<int>();

        private Dictionary<int,int> PathsTo(ChaseField field,int p)
        {
            if (field.Cells==null || field.Target!=p || field.Layout!=Revision || field.Resources!=ResourceRevision)
            {
                field.Cells=CaveDistances(9,p);
                field.Target=p;
                field.Layout=Revision;
                field.Resources=ResourceRevision;
            }
            return field.Cells;
        }

        // Called on the 32 ms game clock, independently of the drawing rate.
        internal void Chase()
        {
            if (!Cave) return;
            Dictionary<int,int> reach=null,ally=null;
            activeMonsters.Clear();
            foreach (int p in S.Monsters.Keys) if (Z(p)==Level) activeMonsters.Add(p);
            foreach (int at in activeMonsters)
            {
                Hop hop;
                if (!Hops.TryGetValue(at,out hop) || (hop.Target==0 && hop.Age==0))
                {
                    if (reach==null) reach=PathsTo(playerField,S.Player);
                    if (Together && ally==null) ally=PathsTo(companionField,S.Her);
                    int distance,other;
                    if (!reach.TryGetValue(at,out distance)) distance=999;
                    bool targetHer=Together && ally.TryGetValue(at,out other) && other<distance;
                    var path=targetHer ? ally : reach;
                    if (!path.TryGetValue(at,out distance)) { Hops.Remove(at); continue; }
                    int p=HopTarget(at,distance,path);
                    if (p==0) continue;
                    bool attack=path[p]==0;
                    bool left=X(p)==X(at) ? hop!=null && hop.Left : X(p)<X(at);
                    Hops[at]=new Hop {Target=p,Attack=attack,Left=left,Alert=hop==null,
                        Windup=attack ? (Level==6 ? 38 : 32) : (Level==5 ? 10 : 13)};
                    continue;
                }
                if (hop.Target==0)
                {
                    hop.Age++;
                    continue;
                }
                if (++hop.Age<hop.Windup+Hop.Flight) continue;
                int to=hop.Target,landing=at;
                Hops.Remove(at);
                if (to==S.Player || to==S.Her)
                {
                    if (hop.Attack && to==S.Player && Hurt==0)
                    {
                        Hurt=Damage=20;
                        S.Health-=2;
                        Dirty=true;
                        if (S.Health<=0)
                        {
                            S.Health=10;
                            ReturnHome();
                            Message="You woke at your bed";
                            return;
                        }
                    }
                    else if (hop.Attack && to==S.Her && Together && HerHurt==0)
                    {
                        HerHurt=20;
                        Life.Health-=2;
                        Dirty=true;
                        if (Life.Health<=4) { GoRest(); HerStrike=0; }
                    }
                }
                else if (Free(to) && !StairApproach(to) && !S.Monsters.ContainsKey(to) && LeavesExit(at,to))
                {
                    S.Monsters[to]=S.Monsters[at];
                    S.Monsters.Remove(at);
                    landing=to;
                    Dirty=true;
                }
                int rest=hop.Attack ? 24 : Level==6 ? 15 : 11;
                Hops[landing]=new Hop {Age=-rest,Rest=rest,Left=hop.Left,Rebound=landing==at ? to : 0};
            }
        }
    }
}
