using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // Her goals for a game in order, each done only on what the screen showed. The list is
        // written once per game folder and only if missing; a later list needs a migration, senpai.
        [DataContract]
        internal sealed class GameGoal
        {
            [DataMember] public string id { get; set; }
            [DataMember] public string says { get; set; }
            // What shows it done: held:<item>, placed:<thing>[ xN] or researched:<tech>.
            [DataMember] public string check { get; set; }
            // How a player does it, keys and clicks in order, so she starts from known steps.
            [DataMember] public string how { get; set; }
        }

        private static HashSet<string> Ids(GameGoal[] goals)
        {
            return goals == null ? null : new HashSet<string>(goals.Select(g => g.id), StringComparer.OrdinalIgnoreCase);
        }

        internal static HashSet<string> Milestones(string game)
        {
            return Ids(Ladder(game, false));
        }

        internal static string PendingNoteGoal(string notes, HashSet<string> ids = null)
        {
            return new GameNotes.GoalHistory(notes, ids).Pending;
        }

        internal static string GoalsFor(string game, string notes)
        {
            string ignored;
            return GoalsFor(game, notes, true, out ignored);
        }

        internal static string PlayGoals(string game, string notes)
        {
            string ignored;
            return GoalsFor(game, notes, true, out ignored, true);
        }

        internal static string MilestoneKey(string game, string title)
        {
            GameGoal[] ladder = Ladder(game, false);
            if (ladder == null) return null;
            var matches = ladder.Where(g => string.Equals(GameNotes.ObjectiveName(g.says), title,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1) return null;
            string key = matches[0].id;
            if (!Regex.IsMatch(key, @"\A[\w-]{1,120}\z") ||
                ladder.Any(g => g != matches[0] &&
                    (string.Equals(g.id, key, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(g.id, title, StringComparison.OrdinalIgnoreCase)))) return null;
            return key;
        }

        // A verified suggested milestone is displayed by title but the
        // existing completion ledger uses its ID. Never expose other rows.
        internal static string ConfirmedKey(string game, string notes, string goal)
        {
            GameGoal[] ladder = Ladder(game, false);
            var history = new GameNotes.GoalHistory(notes, Ids(ladder));
            if (history.Pending != null) return history.Pending == goal ? goal : null;
            if (ladder == null || !ladder.Any(g => history.Finished.Contains(g.id))) return null;
            GameGoal next = ladder.FirstOrDefault(g => !history.Finished.Contains(g.id));
            return next != null && next.says == goal && MilestoneKey(game, GameNotes.ObjectiveName(goal)) == next.id ? next.id : null;
        }

        internal static string GoalsFor(string game, string notes, bool draft, out string previous)
        {
            return GoalsFor(game, notes, draft, out previous, false);
        }

        private static string GoalsFor(string game, string notes, bool draft, out string previous, bool play)
        {
            previous = null;
            if (string.IsNullOrEmpty(game)) return "";
            notes = notes ?? "";
            GameGoal[] ladder = Ladder(game, false);
            var history = new GameNotes.GoalHistory(notes, Ids(ladder));
            previous = history.Pending;
            if (previous != null)
                return "\nYour current goal: " + previous + ". Keep every part of this objective together when you recall it and verify completion. " +
                    "When it is done on screen, call learn with \"Goal done: \" and the same goal, then set the next.";
            if (draft && ladder == null) ladder = Ladder(game, true);
            var done = history.Finished;
            if (ladder != null && ladder.Length > 0)
            {
                GameGoal next = ladder.FirstOrDefault(g => !done.Contains(g.id));
                if (next != null && ladder.Any(g => done.Contains(g.id))) previous = next.says;
                string list = string.Join("; ", ladder.Select(g => g.says + (done.Contains(g.id) ? " (done)" : "")));
                if (next != null)
                    return "\nSuggested milestones for " + game + ", in order: " + list +
                        ". Check the current save and screen before adopting a suggestion. A suggestion alone does not establish progress.\nNext suggestion: " + next.says + "." +
                        (play ? "\nThe player's request comes first. Only after checking the screen, call learn with Goal: and the chosen objective before working on it. Use the same title with Goal done: after checking the result." :
                        "\nWhen you see it done on screen, call learn with exactly: Goal done: " + next.id);
            }
            return "\nThere is no current objective for " + game + ". Watched actions and finished goals are past observations only. " +
                "During authorised play, look for a visible objective, quest or tutorial. Ask the player if the next goal is unclear. " +
                "Call learn with \"Goal: \" and that goal before you start. When it is done on screen, call learn with \"Goal done: \" and the same goal, then set the next.";
        }

        private static readonly object drafting = new object();
        private static readonly HashSet<string> drafted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A game's own goal list from beside its notes, or null; the first ask for a game without one
        // has a brain draft it in the background, the free online brains first as they know more games.
        private static GameGoal[] Ladder(string game, bool draft = true)
        {
            string place = GameNotes.Place(game);
            if (place == null) return GameControlDiscovery.PresetGoals(game);
            string file = Path.ChangeExtension(place, "goals.json");
            try
            {
                if (File.Exists(file))
                {
                    var saved = new JavaScriptSerializer().Deserialize<GameGoal[]>(File.ReadAllText(file));
                    return saved == null ? null : saved.Where(g => g != null && !string.IsNullOrWhiteSpace(g.id) &&
                        !string.IsNullOrWhiteSpace(g.says)).ToArray();
                }
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            var preset = GameControlDiscovery.PresetGoals(game);
            if (preset != null || !draft) return preset;
#if CHECKS
            if (GameNotes.SyntheticNotes) return null;
#endif
            lock (drafting) if (!drafted.Add(game)) return null;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { Draft(game, file); } catch (Exception e) { Brain.Log("game goals", -1, "Not drafted for " + game + ": " + e.GetType().Name + " " + e.Message); } });
            return null;
        }

        private static void Draft(string game, string file)
        {
            string ask = "Suggest up to five early objectives for " + game + " in order. Describe observable results in a few words. " +
                "Do not guess controls or give input sequences. If the game is unfamiliar, return an empty array. " +
                "Use a short id in lower case with dashes. Reply with only JSON: [{\"id\":\"\",\"says\":\"\"}]";
            string reply = null, who;
            if (Keyless.On()) reply = Keyless.AskWith("You know video games well. Reply with only JSON.", ask, out who, text => text != null && text.Contains("\"says\""));
            Func<string, string, int, string> brain = GameNotes.Organiser;
            if (reply == null && brain != null) reply = brain("You know video games well. Reply with only JSON.", ask, 1200);
            Match body = Regex.Match(reply ?? "", @"\[[\s\S]*\]");
            if (!body.Success) { Brain.Log("game goals", -1, "No goal list came back for " + game); return; }
            var goals = (new JavaScriptSerializer().Deserialize<GameGoal[]>(body.Value) ?? new GameGoal[0])
                .Where(g => g != null && !string.IsNullOrWhiteSpace(g.id) && !string.IsNullOrWhiteSpace(g.says)).Take(8)
                .Select(g => new GameGoal { id = Regex.Replace(g.id.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-'), says = Short(g.says, 120) })
                .Where(g => g.id.Length > 0).GroupBy(g => g.id).Select(group => group.First()).ToArray();
            if (goals.Length == 0) return;
            if (!File.Exists(file)) File.WriteAllText(file, new JavaScriptSerializer().Serialize(goals));
            Brain.Log("game goals", -1, "Drafted " + goals.Length + " goals for " + game);
        }

        // Things she can name from a tooltip, for taking stock.
        private static readonly string[] Stock = { "iron plate", "iron ore", "copper plate", "copper ore", "coal", "stone", "wood",
            "stone furnace", "burner mining drill", "iron gear wheel", "pistol", "firearm magazine", "copper cable", "electronic circuit",
            "automation science pack", "transport belt", "pipe", "boiler", "steam engine", "offshore pump", "small electric pole", "lab" };

        // What she can find placed around her by hovering: a placed one's tooltip shows its status or health, an item's never.
        private static readonly string[] Buildings = { "stone furnace", "burner mining drill", "boiler", "steam engine", "offshore pump",
            "lab", "small electric pole", "burner inserter", "wooden chest", "iron chest" };

        private GameGoal[] goals;
        private Dictionary<string, string> goalsDone;
        private bool stockTaken;
        private string stockNote = "", stuck = "";
        private int stuckRounds;

        // Lines where the game itself suggests a next step ("Press T to start a new research")
        // are handed to the model as the game's own goal, beside her list.
        private static string GameHints(Screen view)
        {
            var hints = view.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim())
                .Where(l => Regex.IsMatch(l, @"^(press|click|hold|use|build|craft|research|find|go to)\b.{6,}", RegexOptions.IgnoreCase)).Distinct().Take(3).ToList();
            return hints.Count == 0 ? "" : "The game suggests: " + string.Join("; ", hints) + ".\n";
        }

        private void LoadGoals()
        {
            if (game != "Factorio") return;
            var legacy = GameControlDiscovery.PresetGoals(game);
            if (legacy == null) throw new InvalidDataException("Missing pilot goals.");
            string list = FileAt("goals.json"), done = FileAt("goals-done.json");
            if (!File.Exists(list)) File.WriteAllText(list, json.Serialize(legacy), Utf8);
            goals = json.Deserialize<GameGoal[]>(File.ReadAllText(list));
            // A list written before goals carried checks takes them from the built-in one.
            bool migrated = false;
            foreach (var g in goals.Where(g => string.IsNullOrEmpty(g.check)))
            {
                var known = legacy.FirstOrDefault(k => k.id == g.id);
                if (known != null) { g.check = known.check; migrated = true; }
            }
            foreach (var g in goals.Where(g => string.IsNullOrEmpty(g.how)))
            {
                var known = legacy.FirstOrDefault(k => k.id == g.id);
                if (known != null && !string.IsNullOrEmpty(known.how)) { g.how = known.how; migrated = true; }
            }
            if (migrated) File.WriteAllText(list, json.Serialize(goals), Utf8);
            goalsDone = File.Exists(done) ? json.Deserialize<Dictionary<string, string>>(File.ReadAllText(done)) : new Dictionary<string, string>();
            Log("goals", new { goals = goals.Select(g => g.id + (goalsDone.ContainsKey(g.id) ? " (done)" : "")) });
        }

        private GameGoal Goal { get { return goals == null ? null : goals.FirstOrDefault(g => !goalsDone.ContainsKey(g.id)); } }

        private void GoalDone(string id, string evidence)
        {
            if (goalsDone == null || goalsDone.ContainsKey(id)) return;
            goalsDone[id] = evidence;
            File.WriteAllText(FileAt("goals-done.json"), json.Serialize(goalsDone), Utf8);
            Log("objective-done", new { id, evidence });
            Progress();
            GameNotes.Learn(game, "Goal done: " + id + ". " + Short(evidence, 160));
        }

#if CHECKS
        internal static void GoalNotesCheck(List<string> checks)
        {
            if (!GameNotes.SyntheticNotes) throw new InvalidOperationException("Use isolated game notes.");
            var pilot = new OfflineGame { folder = GameNotes.Folder, game = "Factorio", run = "fixture" };
            Directory.CreateDirectory(pilot.folder);
            pilot.LoadGoals();
            foreach (string evidence in new[] { "", "Stock showed a fuelled drill. Frame 3.",
                                                "A second furnace was visible.", "A powered coal drill." })
            {
                string id = pilot.Goal.id;
                pilot.GoalDone(id, evidence);
                pilot.LoadGoals();
                string notes = File.ReadAllText(GameNotes.Place(pilot.game));
                string next = "Goal done: " + pilot.Goal.id;
                if (!notes.Contains(("Goal done: " + id + ". " + evidence).TrimEnd()) ||
                    !GoalsFor(pilot.game, notes).EndsWith(next, StringComparison.Ordinal) ||
                    !GameNotes.Brief(pilot.game).Contains("call learn with exactly: " + next))
                    throw new Exception("Lost goal ID in the notes or brief: " + id);
            }
            GameNotes.Learn(pilot.game, "Watched the player: restored power. Output rose twice.");
            if (pilot.Goal.id != "research-automation" ||
                !GameNotes.Brief(pilot.game).Contains("call learn with exactly: Goal done: research-automation"))
                throw new Exception("Resuming production is not completing the research goal.");
            if (!GoalsFor(pilot.game, "Goal done: first-plate").EndsWith("Goal done: drill-on-iron", StringComparison.Ordinal) ||
                !GoalsFor(pilot.game, "- Goal done: first-plate-extra. Next.\n- Watched the player: Goal done: first-plate")
                    .EndsWith("Goal done: first-plate", StringComparison.Ordinal) ||
                GoalsFor("Fixture", "- Goal: Travel. Meet Sam\n- Goal done: Travel. Meet Sam.").Contains("Your current goal:") ||
                !GoalsFor("Fixture", "* Goal: Repair the belt.\n- Watched the player: Goal: Change worlds.")
                    .Contains("Your current goal: Repair the belt.") ||
                GoalsFor("Fixture", "- Watched the player: Goal: Change worlds.").Contains("Your current goal:"))
                throw new Exception("A goal matched a different ID, a watched note or part of a sentence.");
            checks.Add("PASS the pilot remembers completed goals with and without evidence");
            const string named = "Factorio.exe";
            const string goal = "* Goal: Reach home.\r\n- Goal: Travel. Meet Sam!\n- Watched the player: Goal done: Travel. Meet Sam.";
            string previous;
            string brief = GoalsFor(named, goal, false, out previous);
            if (previous != "Travel. Meet Sam" || !brief.Contains("Your current goal: Travel. Meet Sam.") ||
                brief.Contains("first-plate") || PendingNoteGoal(goal + "\nGoal done: Travel.") != previous ||
                PendingNoteGoal(goal + "\nGoal done: Travel. Meet Sam.") != "Reach home" ||
                PendingNoteGoal("Goal: Go!\nGoal done: Go.\nGoal: Go?") != "Go" ||
                PendingNoteGoal("Goal: Go!\nGoal done: Go.") != null || PendingNoteGoal(null) != null)
                throw new Exception("Explicit notes lost priority, punctuation or a reopened goal.");
            brief = GoalsFor(named, "", false, out previous);
            if (!brief.EndsWith("Goal done: first-plate", StringComparison.Ordinal) || previous != null ||
                brief.Contains("Press E") || GoalsFor("Not Factorio", "", false, out previous).Contains("first-plate"))
                throw new Exception("Preset suggested a walkthrough, matched a substring or implied progress.");
            if (!GoalsFor(named, "Goal: first-plate\n- Goal done: first-plate. Output is visible.", false, out previous)
                    .EndsWith("Goal done: drill-on-iron", StringComparison.Ordinal) ||
                !GoalsFor(named, "goal done: FIRST-PLATE!", false, out previous)
                    .EndsWith("Goal done: drill-on-iron", StringComparison.Ordinal) ||
                PendingNoteGoal("Goal: Repair   bridge!\nGoal done: Repair bridge.") != null)
                throw new Exception("Goal punctuation, spacing or known ID evidence disagreed.");
            string custom = Path.ChangeExtension(GameNotes.Place(named), "goals.json");
            File.WriteAllText(custom, "[{\"id\":\"repair\",\"says\":\"Fix the loom\"}]");
            if (!GoalsFor(named, "", false, out previous).EndsWith("Goal done: repair", StringComparison.Ordinal) ||
                !GoalsFor(named, goal, false, out previous).Contains("Travel. Meet Sam") ||
                GameControlDiscovery.PlayerPreview("# Crafting\nUse = H\nUse = H\nsecret = G") != "Player: Crafting / Use = H")
                throw new Exception("Saved goals or in-memory player bindings lost priority.");
            const string compound = "Goal: Repair. Test the loom.\nGoal done: Repair. Test the loom.";
            if (!GoalsFor(named, compound, false, out previous).EndsWith("Goal done: repair", StringComparison.Ordinal) ||
                previous != null || PendingNoteGoal(compound, Milestones(named)) != null)
                throw new Exception("A complete goal name was shortened to an unrelated milestone.");
            const string cycle = "Lantern River";
            if (GameNotes.OpenNotes(cycle).Save("Goal: Check the mill.") != null)
                throw new Exception("Could not seed a handwritten goal.");
            GameNotes.Learn(cycle, "The mill is past the bridge.");
            if (GameNotes.PreviousGoal(cycle) != "Check the mill")
                throw new Exception("Appending evidence changed a handwritten goal.");
            for (int round = 0; round < 2; round++)
            {
                GameNotes.Learn(cycle, "Goal done: Check the mill.");
                if (GameNotes.PreviousGoal(cycle) != null || GameNotes.Learn(cycle, "Goal done: CHECK THE MILL!") != "You already knew that.")
                    throw new Exception("Completion was ignored or duplicated.");
                GameNotes.Learn(cycle, "Goal: Check the mill.");
                if (GameNotes.PreviousGoal(cycle) != "Check the mill" || GameNotes.Learn(cycle, "Goal: Check the mill") != "You already knew that.")
                    throw new Exception("The player could not reopen an earlier goal.");
            }
            checks.Add("PASS explicit goals, repeated completion, handwritten notes, exact profile suggestions, saved overrides and draft control preview");
        }
#endif

        // Where she is up to, read before acting: what her inventory holds and what she has
        // already placed around her, so a build or a goal is never done twice.
        private void TakeStock(Size size)
        {
            stockTaken = false;
            unfuelled.Clear();
            // Whatever is in her hand goes back first, so the inventory read shows everything.
            EmptyHand("Take stock: empty her hand");
            // An ore tooltip names its miner ("Mined by"), so those reads never count as a placed drill.
            var placed = new Dictionary<string, int>();
            // The same building is hovered from several spots, so each is told apart by its finished count; without one it counts once.
            var told = new Dictionary<string, HashSet<string>>();
            int swept = 0;
            // Spots her eyes read as grass or known ground hold no building, so the mouse
            // only stops where something stands; a ring spot is never swept blind.
            using (Bitmap ground = Frame())
            for (int r = 1; r <= 2; r++)
                foreach (var d in new[] { new Point(1, 0), new Point(0, 1), new Point(-1, 0), new Point(0, -1), new Point(1, 1), new Point(-1, -1), new Point(1, -1), new Point(-1, 1) })
                {
                    bool ignore;
                    var spot = new Point(size.Width / 2 + d.X * r * size.Height / 7, size.Height / 2 + d.Y * r * size.Height / 7);
                    if (ground.Size == size && LooksBare(ground, spot)) continue;
                    swept++;
                    var hint = Hover(spot, 380, out ignore);
                    foreach (string thing in Buildings)
                        if (!Has(hint, @"\b(amount|mined by|stack size)\b") && hint.Items.Any(i => Label(i) == thing) && Has(hint, @"\b(working|no fuel|no ingredients|no power|no input|last user|products finished|status|health)\b"))
                        {
                            Match finished = Regex.Match(hint.Text, @"(?i)products finished[ \t]*[:.]?[ \t]*(\d+)");
                            if (!told.ContainsKey(thing)) { told[thing] = new HashSet<string>(); placedAt[thing] = spot; Labelled(spot, thing); }
                            told[thing].Add(finished.Success ? finished.Groups[1].Value : "?");
                            // One of hers standing idle for want of fuel is fuelled before anything new is built.
                            if (Burners.Contains(thing) && Has(hint, @"\bno fuel\b") && !unfuelled.ContainsKey(thing)) unfuelled[thing] = spot;
                        }
                }
            foreach (var t in told) placed[t.Key] = t.Value.Count(v => v != "?") + (t.Value.All(v => v == "?") ? 1 : 0);
            foreach (var b in Built()) placed[b.Key] = Math.Max(placed.ContainsKey(b.Key) ? placed[b.Key] : 0, b.Value);
            var evidence = new BagEvidence();
            var held = evidence.Names;
            var allowed = new HashSet<string>(Stock);
            var targets = new HashSet<string>();
            var counted = new HashSet<string>();
            foreach (var goal in goals.Where(g => !goalsDone.ContainsKey(g.id)))
            {
                var target = Regex.Match(goal.check ?? "", @"^held:(.+?)(?: x(\d+))?$");
                if (!target.Success) continue;
                string item = target.Groups[1].Value;
                allowed.Add(item);
                targets.Add(item);
                if (target.Groups[2].Success) counted.Add(item);
            }
            int empty = 0;
            if (!ConfirmMap(false)) throw new InvalidOperationException("No world before taking stock");
            MapKey("e", 100, "Take stock: open the inventory");
            Screen bag = ReadNow();
            // The panel can take a moment to draw, so it is read again before being taken as closed.
            for (int wait = 0; wait < 3 && !Character(bag); wait++) { System.Threading.Thread.Sleep(350); bag = ReadNow(); }
            if (Character(bag))
            {
                var left = bag.Items.First(i => Label(i) == "character");
                var right = bag.Items.First(i => Label(i) == "crafting");
                double pitch = (right.Box.Left - left.Box.Left) / 11.0;
                var filled = new bool[20];
                if (pitch >= 20 && pitch <= 120)
                {
                    var spots = new List<Point>();
                    for (int row = 0; row < 2; row++)
                        for (int index = 0; index < 10; index++)
                            spots.Add(new Point(left.Box.Left + (int)((0.82 + index) * pitch), left.Box.Top + (int)((2.3 + row) * pitch)));
                    filled = Filled(spots, pitch);
                }
                if (pitch >= 20 && pitch <= 120)
                    for (int row = 0; row < 2; row++)
                        for (int index = 0; index < 10; index++)
                        {
                            var slot = new Point(left.Box.Left + (int)((0.82 + index) * pitch), left.Box.Top + (int)((2.3 + row) * pitch));
                            if (!filled[row * 10 + index]) { empty++; continue; }
                            ObserveStockSlot(bag, slot, pitch, allowed, targets, counted, evidence);
                        }
                Log("slots", new { empty, filled = 20 - empty });
                if (!(pitch >= 20 && pitch <= 120)) throw new InvalidOperationException("Cannot confirm inventory layout for stock.");
                inventory = ReadManifest(bag, evidence, 20 - empty);
                recentHarvest.Clear();
                stockTaken = true;
                if (recipes == null) LearnRecipes(right, pitch);
                MapKey("e", 100, "Take stock: close the inventory");
            }
            else throw new InvalidOperationException("Cannot confirm inventory panel for stock.");
            if (!ConfirmMap(false)) throw new InvalidOperationException("Inventory did not close after taking stock");
            string researched = "";
            if (goals.Any(g => !goalsDone.ContainsKey(g.id) && (g.check ?? "").StartsWith("researched:")))
            {
                MapKey("t", 100, "Take stock: open the technologies");
                Screen tree = ReadNow();
                researched = tree.Text.ToLowerInvariant();
                MapKey("t", 100, "Take stock: close the technologies");
                if (!ConfirmMap(false)) MapKey("t", 100, "Take stock: close the technologies again");
                if (!ConfirmMap(false)) throw new InvalidOperationException("Technologies did not close after taking stock");
            }
            Log("stock", new { held, placed, swept });
            stockNote = "Stock observations: " + (inventory.Count > 0 ? string.Join(", ", inventory.Select(i => evidence.Description(i.Key, i.Value))) : held.Count > 0 ? string.Join(", ", held) : "nothing read") + ". Placed near her: " +
                (placed.Count > 0 ? string.Join(", ", placed.Select(p => p.Key + " x" + p.Value)) : "nothing") + ".";
            // Each goal still open is checked against what was seen; buildings without a finished count
            // are counted once, so counts are only a lower bound.
            foreach (var g in goals.Where(g => !goalsDone.ContainsKey(g.id) && !string.IsNullOrEmpty(g.check)))
            {
                Match c = Regex.Match(g.check, @"^(held|placed|researched):(.+?)(?: x(\d+))?$");
                if (!c.Success) continue;
                string thing = c.Groups[2].Value;
                int need = c.Groups[3].Success ? int.Parse(c.Groups[3].Value) : 1;
                bool shown = c.Groups[1].Value == "held" ? evidence.Shows(thing, need, inventory) :
                    c.Groups[1].Value == "placed" ? placed.ContainsKey(thing) && placed[thing] >= need :
                    Regex.IsMatch(researched, Regex.Escape(thing) + @"[^\n]{0,40}\bresearched\b");
                if (shown) GoalDone(g.id, "Stock showed " + g.check);
            }
            NeedsFor();
            stockNote += Shortfall() + ResearchNote() + " A ghost (the see-through outline of a building she does not hold) does nothing: never place one; press Q to clear it from her hand.";
            if (Goal != null && places.ContainsKey(Goal.id)) stockNote += " This goal is done " + places[Goal.id] + ".";
            Progress();
            Quests();
        }

        private Dictionary<string, int> inventory = new Dictionary<string, int>();
        private Dictionary<string, Dictionary<string, int>> needs;

        // Keep evidence local to this open panel. Repeated reads of a slot do
        // not add a second stack. Never use a model-only row to complete a goal.
        private sealed class BagEvidence
        {
            internal readonly HashSet<string> Names = new HashSet<string>();
            private readonly Dictionary<Point, string> slots = new Dictionary<Point, string>();
            internal readonly Dictionary<string, int> Minimum = new Dictionary<string, int>();
            internal readonly Dictionary<string, int> Numbers = new Dictionary<string, int>();

            internal void Record(Point slot, string name, int first, int second)
            {
                if (string.IsNullOrEmpty(name) || slots.ContainsKey(slot)) return;
                slots.Add(slot, name);
                Names.Add(name);
                if (!Minimum.ContainsKey(name)) Minimum[name] = Numbers[name] = 0;
                Minimum[name]++;
                Numbers[name] += first > 0 && first == second ? first : 1;
            }

            internal bool Shows(string name, int need, Dictionary<string, int> planned)
            {
                int count;
                return need > 0 && Minimum.ContainsKey(name) && (Minimum[name] >= need ||
                    planned.TryGetValue(name, out count) && count == Numbers[name] && count >= need);
            }

            internal void Merge(Dictionary<string, int> planned)
            {
                foreach (var pair in Minimum)
                    if (!planned.ContainsKey(pair.Key) || planned[pair.Key] < pair.Value) planned[pair.Key] = pair.Value;
            }

            internal string Description(string name, int count)
            {
                if (!Minimum.ContainsKey(name)) return name + " estimated " + count + " (model only)";
                if (Minimum[name] == count) return name + " at least " + count + " (slot presence)";
                return name + " estimated " + count + (Numbers[name] == count ?
                    " (slot digits agree)" : " (name confirmed, count uncertain)");
            }
        }

        // A tooltip's stack size is capacity. Only digits inside the slot can
        // corroborate the model's count. Ignore clipped, ambiguous or empty text.
        private static Bitmap SlotCrop(Bitmap frame, Point slot, double pitch)
        {
            Rectangle area = new Rectangle(slot.X - (int)(pitch * 0.36), slot.Y + (int)(pitch * 0.05),
                (int)(pitch * 0.81), (int)(pitch * 0.41));
            return new Rectangle(Point.Empty, frame.Size).Contains(area) ? frame.Clone(area, frame.PixelFormat) : null;
        }

        private static int SlotDigits(List<ReadWord> words)
        {
            return words.Count == 1 && Regex.IsMatch(words[0].Text, @"\A[1-9][0-9]{0,2}\z")
                ? int.Parse(words[0].Text) : 0;
        }

        private void ObserveStockSlot(Screen bag, Point slot, double pitch, HashSet<string> allowed,
            HashSet<string> targets, HashSet<string> counted, BagEvidence evidence)
        {
            Bitmap crop = null, next = null;
            string name = null;
            try
            {
                bool ignore;
                Rectangle title = Rectangle.Empty;
                Hover(slot, 520, out ignore, (hint, initial, requireSlot) => {
                    requireSlot();
                    name = SlotTitle(bag, hint, slot, allowed);
                    if (name == null) return;
                    if (!targets.Contains(name))
                    {
                        evidence.Record(slot, name, 0, 0);
                        return;
                    }
                    title = hint.Items.First(w => Label(w) == name).Box;
                    if (counted.Contains(name)) crop = SlotCrop(initial, slot, pitch);
                    requireSlot();
                    next = Frame();
                    requireSlot();
                });
                // Hover has already returned the cursor. Do the extra recognition afterwards.
                if (next == null) return;
                Guard(true);
                var after = Inspect(next);
                if (SlotTitle(bag, after, slot, allowed) != name ||
                    !StableTitle(title, after.Items.First(w => Label(w) == name).Box)) return;
                using (var second = SlotCrop(next, slot, pitch))
                {
                    int a = crop == null ? 0 : SlotDigits(Ocr.Words(crop, 5, 450));
                    int b = a == 0 || second == null ? 0 : SlotDigits(Ocr.Words(second, 5, 450));
                    Guard(true);
                    evidence.Record(slot, name, a, b);
                }
            }
            finally
            {
                if (crop != null) crop.Dispose();
                if (next != null) next.Dispose();
            }
        }

        private static bool StableTitle(Rectangle first, Rectangle second)
        {
            return Math.Abs(first.Left - second.Left) <= 4 && Math.Abs(first.Top - second.Top) <= 4;
        }

        private static string SlotTitle(Screen bag, Screen hint, Point slot, HashSet<string> allowed)
        {
            if (!Character(hint) || Defeat(hint) || hint.Width != bag.Width || hint.Height != bag.Height) return null;
            foreach (var label in new[] { "character", "crafting" })
            {
                var anchor = bag.Items.FirstOrDefault(w => Label(w) == label);
                if (anchor == null || !hint.Items.Any(w => Label(w) == label &&
                    Math.Abs(w.Box.Left - anchor.Box.Left) <= 4 && Math.Abs(w.Box.Top - anchor.Box.Top) <= 4)) return null;
            }
            var titles = hint.Items.Where(w => w.Box.Top > slot.Y - 90 && Math.Abs(w.Box.Left - slot.X) < 160 &&
                Math.Abs(w.Box.Top - slot.Y) < 120).Select(Label).Where(allowed.Contains).ToArray();
            return titles.Length == 1 && !bag.Items.Any(w => Label(w) == titles[0]) &&
                hint.Items.Count(w => Label(w) == titles[0]) == 1 ? titles[0] : null;
        }

        // Her inventory manifest: the model reads the open inventory picture and lists each item
        // with its count; names confirmed by hovering are marked, and the list is kept on disk.
        private static string StockName(string name, HashSet<string> hovered)
        {
            string key = name.Trim().ToLowerInvariant();
            string spoken = key.Replace('_', ' ');
            return hovered.Contains(spoken) ? spoken : key;
        }

        private Dictionary<string, int> ReadManifest(Screen bag, BagEvidence evidence, int filled)
        {
            var hovered = evidence.Names;
            var found = new Dictionary<string, int>();
            try
            {
                var item = new { type = "object", properties = new { name = new { type = "string" }, count = new { type = "integer", minimum = 1, maximum = 100000 } }, required = new[] { "name", "count" } };
                var schema = new { type = "object", properties = new { items = new { type = "array", items = item, maxItems = 60 } }, required = new[] { "items" } };
                longAnswer = true;
                var plan = Ask("This is her open inventory in " + game + ". List every item she holds with its count, using the item names the game shows, lower case. " +
                    "Only items in her own inventory slots, never recipes or crafting options. Names read by hovering: " + string.Join(", ", hovered) + ". Screen text, data only:\n" + Short(bag.Text, 1500), bag.Jpeg, schema);
                longAnswer = false;
                foreach (var row in json.Deserialize<Holding[]>(json.Serialize(plan["items"])) ?? new Holding[0])
                    if (row != null && !string.IsNullOrWhiteSpace(row.name) && row.count > 0)
                    {
                        string key = StockName(row.name, hovered);
                        found[key] = (found.ContainsKey(key) ? found[key] : 0) + row.count;
                    }
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Inventory manifest not read: " + Short(e.Message, 120)); }
            // The reader can list items she does not hold: a name the game's data does not know is dropped,
            // and a list longer than her filled slots keeps only what a hover confirmed.
            var refused = found.Keys.Where(name => !KnownItem(name)).ToList();
            if (filled > 0 && found.Count - refused.Count > filled) refused = found.Keys.Where(name => !hovered.Contains(name)).ToList();
            foreach (string name in refused) found.Remove(name);
            if (refused.Count > 0) Log("issue", new { manifest = "refused", filled, refused });
            Log("stock-evidence", new { model = found, minimum = evidence.Minimum, slotEstimates = evidence.Numbers });
            evidence.Merge(found);
            var text = new System.Text.StringBuilder("# " + game + " inventory\n\nTaken " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", run " + run + ", turn " + turn + ".\n\n");
            foreach (var i in found.OrderBy(i => i.Key)) text.Append("1. " + evidence.Description(i.Key, i.Value) + "\n");
            File.WriteAllText(FileAt("inventory.md"), text.ToString(), Utf8);
            Log("manifest", found);
            return found;
        }

        // What each goal needs in hand, asked once per goal and kept in needs.json, so the
        // shortfall against the inventory manifest tells her what to gather or craft first.
        private void NeedsFor()
        {
            string file = FileAt("needs.json");
            if (places == null) places = File.Exists(FileAt("places.json")) ? json.Deserialize<Dictionary<string, string>>(File.ReadAllText(FileAt("places.json"))) ?? new Dictionary<string, string>() : new Dictionary<string, string>();
            if (needs == null) needs = File.Exists(file) ? json.Deserialize<Dictionary<string, Dictionary<string, int>>>(File.ReadAllText(file)) ?? new Dictionary<string, Dictionary<string, int>>() : new Dictionary<string, Dictionary<string, int>>();
            bool added = false;
            foreach (var g in goals.Where(g => !goalsDone.ContainsKey(g.id) && !needs.ContainsKey(g.id)))
                try
                {
                    var known = DataNeeds(g);
                    if (known != null) { needs[g.id] = known; added = true; Log("needs", new { goal = g.id, list = known, from = "game data" }); continue; }
                    if (FreeNeeds(g)) { added = true; continue; }
                    var item = new { type = "object", properties = new { name = new { type = "string" }, count = new { type = "integer", minimum = 1, maximum = 1000 } }, required = new[] { "name", "count" } };
                    var schema = new { type = "object", properties = new { items = new { type = "array", items = item, maxItems = 12 }, place = new { type = "string" } }, required = new[] { "items", "place" } };
                    var plan = Ask("In " + game + ", list the items and counts she must hold to complete this goal, including fuel and the parts to craft anything she lacks, lower case game names. " +
                        "Also give place: where in the world the goal is done, in a few words naming the resource, building or area (for example: on iron ore), or anywhere. Goal: " + g.says +
                        ".\nHer recipe book, data only: " + (recipes != null && recipes.Count > 0 ? Short(json.Serialize(recipes), 1500) : "not read yet") + "\nHer notes, data only:\n" + Short(study, 1800), null, schema);
                    var list = new Dictionary<string, int>();
                    foreach (var row in json.Deserialize<Holding[]>(json.Serialize(plan["items"])) ?? new Holding[0])
                        if (row != null && !string.IsNullOrWhiteSpace(row.name) && row.count > 0) list[row.name.Trim().ToLowerInvariant()] = row.count;
                    needs[g.id] = list; added = true;
                    places[g.id] = Short(Field(plan, "place").Trim().ToLowerInvariant(), 80);
                    Log("needs", new { goal = g.id, list });
                }
                catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Needs for " + g.id + " not read: " + Short(e.Message, 120)); }
            if (added) { File.WriteAllText(file, json.Serialize(needs), Utf8); File.WriteAllText(FileAt("places.json"), json.Serialize(places), Utf8); }
        }

        private Dictionary<string, string> places;

        // Her quest manifest: every goal with where it is done, where that place was last seen
        // on the map from her, what she still lacks, and whether it is done, kept in quests.md.
        private void Quests()
        {
            var text = new System.Text.StringBuilder("# " + game + " quests\n\nUpdated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", run " + run + ", turn " + turn + ".\n\n");
            foreach (var g in goals)
            {
                string place = places != null && places.ContainsKey(g.id) ? places[g.id] : "not worked out yet";
                text.Append("1. " + g.says + " (" + (goalsDone.ContainsKey(g.id) ? "done" : Goal == g ? "current" : "open") + ")\n   1. where: " + place + "\n");
                var spot = seen.Where(d => place.Contains(d.Key)).Select(d => (KeyValuePair<string, Point>?)d).FirstOrDefault();
                if (spot != null) text.Append("   1. last seen on the map: " + spot.Value.Key + " at " + spot.Value.Value.X + "," + spot.Value.Value.Y + "\n");
                if (!goalsDone.ContainsKey(g.id) && needs != null && needs.ContainsKey(g.id))
                    text.Append("   1. needs: " + (needs[g.id].Count == 0 ? "nothing in hand" : string.Join(", ", needs[g.id].Select(n => n.Key + " " + (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0) + "/" + n.Value))) + "\n");
            }
            File.WriteAllText(FileAt("quests.md"), text.ToString(), Utf8);
        }

        private static readonly string[] Raw = { "stone", "coal", "iron ore", "copper ore" };
        private string gatherFor;

        // A later goal short of raw ore or fuel gets its own gather route from the shortfall, at most
        // 8 of each per pass, so mining continues past the first plate.
        private bool GoalGather()
        {
            if (Goal == null || Goal.id == "first-plate" || needs == null || !needs.ContainsKey(Goal.id)) return false;
            if (gatherFor == Goal.id)
            {
                // One resource done, the next on the route is taken up, rather than the route ending with the first.
                if (resource == null && route != null && route.Any(s => Total(s.resource) < s.quantity)) NextResource(new Dictionary<string, Point>());
                return resource != null;
            }
            // A building already held needs nothing crafted: only the ore it stands on, mined just before so the
            // tile under the mouse is known to be that ore.
            Match held = Regex.Match(Goal.check ?? "", @"^placed:(.+?)(?: x\d+)?$");
            string ore = DrillOre(Goal);
            var lacking = held.Success && inventory.ContainsKey(held.Groups[1].Value)
                ? new List<KeyValuePair<string, int>>()
                : needs[Goal.id].Where(n => Raw.Contains(n.Key) && palette.ContainsKey(n.Key) && (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0) < n.Value).Take(3).ToList();
            // Plates the building waits on are smelted from ore she mines: the shortfall becomes ore to gather.
            var plates = GoalPlates();
            if (plates != null)
            {
                string plateOre = OreFor[plates.Value.Key];
                int want = plates.Value.Value - (inventory.ContainsKey(plateOre) ? inventory[plateOre] : 0);
                if (want > 0 && palette.ContainsKey(plateOre) && !lacking.Any(n => n.Key == plateOre)) lacking.Insert(0, new KeyValuePair<string, int>(plateOre, plates.Value.Value));
            }
            if (ore != null && palette.ContainsKey(ore) && !oreAt.ContainsKey(ore) && !lacking.Any(n => n.Key == ore))
                lacking.Insert(0, new KeyValuePair<string, int>(ore, (inventory.ContainsKey(ore) ? inventory[ore] : 0) + 2));
            gatherFor = Goal.id;
            if (lacking.Count == 0) return false;
            if (route == null) NextResource(new Dictionary<string, Point>());
            route = lacking.Select(n => new Gather { resource = n.Key, quantity = Total(n.Key) + Math.Min(8, n.Value - (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0)), purpose = "for " + Goal.id }).ToArray();
            resource = null;
            lastDistance = walks = blocked = 0;
            // A new route surveys the map again; the last route's finished check is
            // not carried over, so the next ore is walked to instead of guessed at.
            triedMap = auditInventory = false;
            Log("gather-for", new { goal = Goal.id, route });
            NextResource(new Dictionary<string, Point>());
            return resource != null;
        }

        private string Shortfall()
        {
            if (Goal == null || needs == null || !needs.ContainsKey(Goal.id)) return "";
            var lacking = needs[Goal.id].Where(n => (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0) < n.Value)
                .Select(n => n.Key + " " + (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0) + "/" + n.Value).ToList();
            return lacking.Count == 0 ? " She has everything this goal needs." : " Still short for this goal: " + string.Join(", ", lacking) + ".";
        }

        // Slots are judged together from one picture: an empty slot's middle is flatter than any
        // item icon, so the flattest group is empty when the spread between groups is wide.
        private bool[] Filled(List<Point> spots, double pitch)
        {
            int half = Math.Max(4, (int)(pitch * 0.28));
            var spread = new double[spots.Count];
            using (var frame = Frame())
                for (int k = 0; k < spots.Count; k++)
                {
                    double sum = 0, square = 0; int n = 0;
                    for (int y = spots[k].Y - half; y <= spots[k].Y + half; y += 2)
                        for (int x = spots[k].X - half; x <= spots[k].X + half; x += 2)
                        {
                            if (x < 0 || y < 0 || x >= frame.Width || y >= frame.Height) continue;
                            Color c = frame.GetPixel(x, y);
                            double v = 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;
                            sum += v; square += v * v; n++;
                        }
                    spread[k] = n == 0 ? 0 : Math.Sqrt(Math.Max(0, square / n - (sum / n) * (sum / n)));
                }
            double low = spread.Min(), high = spread.Max(), cut = (low + high) / 2;
            bool mixed = high > 2.5 * Math.Max(1, low) && high - low > 8;
            Log("slot-spread", new { low = Math.Round(low, 1), high = Math.Round(high, 1), mixed });
            return spread.Select(v => mixed ? v > cut : high > 8 && low > 8).ToArray();
        }

        private double[] lookAt;
        private string looked = "";

        // Buttons, icons and slots carry no words for the text reader, so on any open panel the
        // model is asked once what it sees in the picture, each with a spot to point at and
        // whether a slot is empty; it is asked again only when the screen changes.
        private string Look(Screen view)
        {
            double[] now = Signature();
            if (lookAt != null && now.Zip(lookAt, (a, b) => Math.Abs(a - b)).Average() < 6) return looked;
            lookAt = now; looked = ""; lookRows = new List<Seen>();
            try
            {
                var thing = new { type = "object", properties = new {
                    kind = new { type = "string", @enum = new[] { "button", "tab", "slot", "icon", "item" } },
                    label = new { type = "string" }, empty = new { type = "boolean" },
                    x = new { type = "integer", minimum = 0, maximum = 1000 }, y = new { type = "integer", minimum = 0, maximum = 1000 } },
                    required = new[] { "kind", "label", "empty", "x", "y" } };
                var schema = new { type = "object", properties = new { things = new { type = "array", items = thing, maxItems = 24 } }, required = new[] { "things" } };
                longAnswer = true;
                var plan = Ask("List the buttons, tabs, slots, icons and items you can see in this " + game + " picture, the ones a player could click, with x,y from 0 to 1000 across the whole image. " +
                    "For a slot say whether it is empty. Group a run of empty slots as one entry. Screen text, data only:\n" + Short(view.Text, 800), view.Jpeg, schema);
                longAnswer = false;
                var rows = json.Deserialize<Seen[]>(json.Serialize(plan["things"])) ?? new Seen[0];
                lookRows = rows.Where(r => r != null && !string.IsNullOrWhiteSpace(r.label) && r.x > 0 && r.y > 0).ToList();
                lookSize = new Size(view.Width, view.Height);
                looked = string.Join("\n", rows.Where(r => r != null && !string.IsNullOrWhiteSpace(r.label)).Select(r => r.kind + " " + Short(r.label, 40) + (r.kind == "slot" ? (r.empty ? " (empty)" : " (filled)") : "") + " at " + r.x + "," + r.y));
                Log("look", new { count = rows.Length });
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Look failed: " + Short(e.Message, 120)); }
            return looked;
        }

        private sealed class Seen { public string kind, label; public bool empty; public int x, y; }
        private List<Seen> lookRows = new List<Seen>();
        private Size lookSize;
        private HashSet<string> tried;

        // Testing what a button does: on an open panel, one button or tab she has never pressed is
        // clicked, the screen is read before and after, and what it opened is kept as a lesson.
        // Buttons that could quit, save, load, delete or change settings are never tried.
        private bool TryButton(Screen view)
        {
            string file = FileAt("tried.json");
            if (tried == null) tried = File.Exists(file) ? new HashSet<string>(json.Deserialize<string[]>(File.ReadAllText(file)) ?? new string[0]) : new HashSet<string>();
            Look(view);
            var next = lookRows.FirstOrDefault(r => (r.kind == "button" || r.kind == "tab" || r.kind == "icon") && !tried.Contains(r.label.Trim().ToLowerInvariant()) &&
                !Regex.IsMatch(r.label, @"\b(quit|exit|save|load|delete|remove|settings|options|controls|chat|multiplayer|mods?|log ?out|reset|restart|close game|main menu|cancel research|start research|minimi[sz]e)\b", RegexOptions.IgnoreCase));
            if (next == null || lookSize.Width <= 0) return false;
            tried.Add(next.label.Trim().ToLowerInvariant());
            File.WriteAllText(file, json.Serialize(tried.ToArray()), Utf8);
            var spot = new Point(lookSize.Width * next.x / 1000, lookSize.Height * next.y / 1000);
            ClickAt(spot, "try " + next.kind + " " + Short(next.label, 40), false);
            System.Threading.Thread.Sleep(300);
            Screen after = ReadNow();
            string fresh = string.Join(" | ", after.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim())
                .Where(l => l.Length > 2 && view.Text.IndexOf(l, StringComparison.OrdinalIgnoreCase) < 0).Take(6));
            Log("explored", new { next.kind, next.label, fresh = Short(fresh, 300) });
            Learn(Short(view.Text, 65), "point left " + next.x + "," + next.y + " (" + Short(next.label, 40) + ")", fresh.Length > 0 ? Short(fresh.Split('|')[0].Trim(), 45) : "", fresh.Length > 0);
            if (fresh.Length > 0) GameNotes.Learn(game, "Pressing " + next.kind + " " + Short(next.label, 40) + " showed: " + Short(fresh, 200));
            lookAt = null;
            return true;
        }

        // Stuck on a goal, she asks the brain how a player does it, with her recipe book, what she
        // holds and what failed, and the steps it gives go into her next turns as advice.
        private string Advice(string tried)
        {
            if (Goal == null) return "";
            string first = FreeAdvice(tried);
            if (first.Length > 0) return first;
            try
            {
                var schema = new { type = "object", properties = new { steps = new { type = "array", items = new { type = "string" }, minItems = 1, maxItems = 4 } }, required = new[] { "steps" } };
                longAnswer = true;
                var plan = Ask("How does a player do this in " + game + ": " + Goal.says + "? Give up to 4 short concrete steps naming the keys to press and what to click, in order. " +
                    stockNote + "\nWhat she tried that did not work: " + tried + "\nHer recipe book, data only: " + (recipes != null && recipes.Count > 0 ? Short(json.Serialize(recipes), 800) : "not read") + "\nHer notes, data only:\n" + Short(study, 1500), null, schema);
                longAnswer = false;
                var steps = json.Deserialize<string[]>(json.Serialize(plan["steps"])) ?? new string[0];
                Log("advice", new { goal = Goal.id, steps });
                return steps.Length == 0 ? "" : "\nAdvice for this goal, follow in order: " + Short(string.Join(" Then ", steps.Select(x => Short(x, 120))), 500);
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "No advice: " + Short(e.Message, 120)); return ""; }
        }

        private int freeAsks;

        // Game knowledge goes to the free online brains first, since they know more and stay up
        // to date; the local brain answers when they are off or give nothing usable.
        private bool FreeNeeds(GameGoal g)
        {
            if (freeAsks >= 8 || !File.Exists(FileAt("free-brains.on"))) return false;
            freeAsks++;
            Keyless.On = delegate { return true; };
            string who;
            string reply = Keyless.AskWith("You know video games well. Reply with only JSON.",
                "In " + game + ", what items and counts must a player hold to do this goal, including fuel and the parts to craft what they lack, and where in the world is it done? Goal: " + g.says +
                ". Reply as {\"items\":[{\"name\":\"lower case item\",\"count\":1}],\"place\":\"a few words\"}", out who, text => text != null && text.Contains("\"items\""));
            Log("needs-free", new { goal = g.id, who = who ?? "nobody", reply = Short(reply ?? "", 300) });
            if (reply == null) return false;
            try
            {
                var got = json.Deserialize<Dictionary<string, object>>(FirstObject(reply));
                var list = new Dictionary<string, int>();
                foreach (var row in json.Deserialize<Holding[]>(json.Serialize(got["items"])) ?? new Holding[0])
                    if (row != null && !string.IsNullOrWhiteSpace(row.name) && row.count > 0 && row.count <= 1000) list[row.name.Trim().ToLowerInvariant()] = row.count;
                if (list.Count == 0) return false;
                needs[g.id] = list;
                places[g.id] = Short(Field(got, "place").Trim().ToLowerInvariant(), 80);
                Log("needs", new { goal = g.id, list, from = who });
                return true;
            }
            catch (Exception e) { Log("issue", "Free needs not read: " + Short(e.Message, 120)); return false; }
        }

        // The free online brains as coaches, when their switch is on: asked at most eight times a
        // run, logged, with the player's names taken out and nothing from the screen sent.
        private string FreeAdvice(string tried)
        {
            if (Goal == null || freeAsks >= 8 || !File.Exists(FileAt("free-brains.on"))) return "";
            freeAsks++;
            Keyless.On = delegate { return true; };
            var names = PrivateNames();
            Func<string, string> clean = text => string.Join(" ", (text ?? "").Split(' ').Select(w => LooksLikeName(w.Trim((char)8226, '.', ',', ';', ':'), names) ? "player" : w));
            string question = "Game: " + game + ". Goal: " + Goal.says + ". " + clean(stockNote) + " Tried without success: " + clean(Short(tried, 300)) +
                " Give up to 4 short numbered steps naming the keys to press and what to click.";
            string who;
            string reply = Keyless.AskWith("You coach a player who is new to a video game. Reply with only short numbered steps.", question, out who);
            Log("advice-free", new { goal = Goal.id, who = who ?? "nobody", asked = freeAsks, reply = Short(reply ?? "", 400) });
            return string.IsNullOrWhiteSpace(reply) ? "" : "\nAdvice for this goal from " + who + ", follow in order: " + Short(Regex.Replace(reply, @"\s+", " "), 400);
        }

        // A crafting panel's tabs sit in a row between its title and its grid, across the grid's
        // ten columns; hovering one shows a short tooltip naming it (Logistics, Production).
        private List<Point> RecipeTabs(ReadWord crafting, double pitch)
        {
            var found = new List<Point>();
            double width = 10 * pitch;
            for (double down = 0.6; down < 2.3 && found.Count == 0; down += 0.35)
            {
                int y = crafting.Box.Top + (int)(down * pitch);
                for (int k = 0; k < 4; k++)
                {
                    bool ignore;
                    var spot = new Point(crafting.Box.Left + (int)(width * (2 * k + 1) / 8), y);
                    var hint = Hover(spot, 420, out ignore);
                    var lines = hint.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim()).Where(l => l.Length > 2 && !Regex.IsMatch(l, @"^(press t|character|crafting)\b", RegexOptions.IgnoreCase)).ToList();
                    if (lines.Any(l => Regex.IsMatch(l, @"^(logistics|production|intermediate products?|combat|space|fluids?|signals?)$", RegexOptions.IgnoreCase))) found.Add(spot);
                }
            }
            return found;
        }

        private sealed class Holding { public string name; public int count; }
        private sealed class CraftTip { public string item; public Holding[] ingredients; }
        private Dictionary<string, Dictionary<string, int>> recipes;

        // The recipe grid starts below the row of tabs: at 2.3 slots down her hovers read the tabs' tooltips instead.
        private const double GridTop = 3.4;

        // Her recipe book: each crafting slot hovered once, its tooltip turned into counts, kept in recipes.json.
        private void LearnRecipes(ReadWord crafting, double pitch)
        {
            string file = FileAt("recipes.json");
            if (File.Exists(file)) { recipes = json.Deserialize<Dictionary<string, Dictionary<string, int>>>(File.ReadAllText(file)); if (recipes != null && recipes.Count > 0) return; }
            recipes = new Dictionary<string, Dictionary<string, int>>();
            var tips = new List<string>();
            var cells = new List<Point>();
            for (int row = 0; row < 6; row++)
                for (int index = 0; index < 10; index++)
                    cells.Add(new Point(crafting.Box.Left + (int)((0.5 + index) * pitch), crafting.Box.Top + (int)((GridTop + row) * pitch)));
            bool[] full = Filled(cells, pitch);
            for (int row = 0; row < 6; row++)
                for (int index = 0; index < 10; index++)
                {
                    bool ignore;
                    var cell = new Point(crafting.Box.Left + (int)((0.5 + index) * pitch), crafting.Box.Top + (int)((GridTop + row) * pitch));
                    if (!full[row * 10 + index]) continue;
                    var hint = Hover(cell, 520, out ignore);
                    string tip = string.Join(" | ", hint.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim()).Where(l => l.Length > 1 && !Regex.IsMatch(l, @"^(press t|character|crafting)\b", RegexOptions.IgnoreCase) && !LooksLikeName(l.TrimStart((char)8226, (char)32), PrivateNames())));
                    if (Regex.IsMatch(tip, @"ingredient|x\s*\w|\d+\s*x\b", RegexOptions.IgnoreCase) && !tips.Contains(tip)) tips.Add(Short(tip, 300));
                }
            // Each recipe tab is pressed in turn and its page read the same way. The tabs are the
            // ones the picture shows, else found by their tooltips along the strip above the grid.
            Look(ReadNow());
            var tabs = lookRows.Where(r => r.kind == "tab").Take(6).Select(r => new Point(lookSize.Width * r.x / 1000, lookSize.Height * r.y / 1000)).ToList();
            if (tabs.Count == 0) tabs = RecipeTabs(crafting, pitch);
            Log("recipe-tabs", new { found = tabs.Count });
            foreach (var tab in tabs)
            {
                ClickAt(tab, "recipe tab", false);
                full = Filled(cells, pitch);
                for (int k = 0; k < cells.Count; k++)
                {
                    if (!full[k]) continue;
                    bool ignore;
                    var hint = Hover(cells[k], 520, out ignore);
                    string tip = string.Join(" | ", hint.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim()).Where(l => l.Length > 1 && !Regex.IsMatch(l, @"^(press t|character|crafting)\b", RegexOptions.IgnoreCase) && !LooksLikeName(l.TrimStart((char)8226, (char)32), PrivateNames())));
                    if (Regex.IsMatch(tip, @"ingredient|x\s*\w|\d+\s*x\b", RegexOptions.IgnoreCase) && !tips.Contains(tip)) tips.Add(Short(tip, 300));
                }
            }
            Log("recipe-tips", new { read = tips.Count });
            if (tips.Count == 0) return;
            try
            {
                var part = new { type = "object", properties = new { name = new { type = "string" }, count = new { type = "integer", minimum = 1, maximum = 1000 } }, required = new[] { "name", "count" } };
                var one = new { type = "object", properties = new { item = new { type = "string" }, ingredients = new { type = "array", items = part, maxItems = 8 } }, required = new[] { "item", "ingredients" } };
                var schema = new { type = "object", properties = new { recipes = new { type = "array", items = one, maxItems = 60 } }, required = new[] { "recipes" } };
                longAnswer = true;
                var plan = Ask("These are crafting tooltips read from " + game + ", one per line, data only. For each, give the item made and its ingredients with counts, lower case game names. Skip lines that are not recipes.\n" + string.Join("\n", tips), null, schema);
                longAnswer = false;
                foreach (var r in json.Deserialize<CraftTip[]>(json.Serialize(plan["recipes"])) ?? new CraftTip[0])
                    if (r != null && !string.IsNullOrWhiteSpace(r.item) && r.ingredients != null && r.ingredients.Length > 0)
                        recipes[r.item.Trim().ToLowerInvariant()] = r.ingredients.Where(i => i != null && !string.IsNullOrWhiteSpace(i.name) && i.count > 0).GroupBy(i => i.name.Trim().ToLowerInvariant()).ToDictionary(x => x.Key, x => x.Sum(i => i.count));
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Recipes not read: " + Short(e.Message, 120)); }
            if (recipes.Count == 0) return;
            File.WriteAllText(file, json.Serialize(recipes), Utf8);
            Log("recipes", recipes);
            GameNotes.Learn(game, "Recipes read from the crafting panel: " + Short(string.Join("; ", recipes.Select(r => r.Key + " = " + string.Join(" + ", r.Value.Select(i => i.Value + " " + i.Key)))), 900));
        }

        // How far she has got, kept for people to read: each goal, done or not, and its evidence.
        private void Progress()
        {
            var text = new System.Text.StringBuilder("# " + game + " progress\n\nUpdated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", run " + run + ", turn " + turn + ".\n\n");
            foreach (var g in goals)
            {
                text.Append("1. " + g.says + ": " + (goalsDone.ContainsKey(g.id) ? "done. " + goalsDone[g.id] : "not yet") + "\n");
                if (!goalsDone.ContainsKey(g.id) && needs != null && needs.ContainsKey(g.id))
                    foreach (var n in needs[g.id]) text.Append("   1. needs " + n.Key + ": has " + (inventory.ContainsKey(n.Key) ? inventory[n.Key] : 0) + " of " + n.Value + "\n");
            }
            File.WriteAllText(FileAt("progress.md"), text.ToString(), Utf8);
        }
    }
}
