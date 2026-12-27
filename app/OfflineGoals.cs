using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // Her goals for a game in order, each done only on what the screen showed. The list is
        // written once per game folder and only if missing; a later list needs a migration, senpai.
        private sealed class GameGoal
        {
            public string id { get; set; }
            public string says { get; set; }
            // What shows it done: held:<item>, placed:<thing>[ xN] or researched:<tech>.
            public string check { get; set; }
            // How a player does it, keys and clicks in order, so she starts from known steps.
            public string how { get; set; }
        }

        private static readonly GameGoal[] FactorioLadder =
        {
            new GameGoal { id = "first-plate", says = "Smelt a first iron plate in a stone furnace", check = "held:iron plate", how = "Press E to open the inventory, left click the stone furnace to take it in hand, press E to close, left click open ground near her to place it. Left click the placed furnace to open it, left click coal in her inventory to fuel it, left click iron ore to load it, wait a few seconds, then left click the iron plate in the output slot." },
            new GameGoal { id = "drill-on-iron", says = "Place the burner mining drill on iron ore and fuel it with coal", check = "placed:burner mining drill", how = "Walk next to the iron ore patch. Press E, left click the burner mining drill to take it in hand, press E, left click on the ore to place it. Left click the drill to open it, left click coal in her inventory to fuel it, press E to close." },
            new GameGoal { id = "furnace-at-drill", says = "Put a fuelled stone furnace where the iron drill drops its ore", check = "placed:stone furnace x2", how = "Craft a stone furnace from 5 stone in the crafting panel if she has none. Take it in hand and left click the tile at the drill output arrow, so the drill drops ore straight in. Open it and left click coal to fuel it." },
            new GameGoal { id = "drill-on-coal", says = "Craft a burner mining drill and place it on coal", check = "placed:burner mining drill x2", how = "Press E, left click the burner mining drill recipe in the crafting panel to craft one; it needs iron plates, gears and a stone furnace. Walk to the coal patch, take the drill in hand and left click on the coal to place it, then fuel it with coal." },
            new GameGoal { id = "research-automation", says = "Research Automation", check = "researched:automation", how = "Craft red science packs from copper and iron plates and a lab from the crafting panel. Place the lab and power it with an offshore pump, a boiler on coal, a steam engine and small poles, put the packs in it, press T to open the technologies, left click Automation and start it." },
        };

        // A game job's goal list for any game: Factorio's ladder, or a starter list a brain drafts
        // once beside its notes, else goals she sets from its objective text. The first goal not
        // marked done in her notes is the one to work on.
        internal static string GoalsFor(string game, string notes)
        {
            if (string.IsNullOrEmpty(game)) return "";
            notes = notes ?? "";
            var done = new HashSet<string>(Regex.Matches(notes, @"Goal done: ([^\r\n]+)").Cast<Match>().Select(m => m.Groups[1].Value.Trim().TrimEnd('.')), StringComparer.OrdinalIgnoreCase);
            GameGoal[] ladder = game.IndexOf("factorio", StringComparison.OrdinalIgnoreCase) >= 0 ? FactorioLadder : Ladder(game);
            if (ladder != null && ladder.Length > 0)
            {
                GameGoal next = ladder.FirstOrDefault(g => !done.Contains(g.id));
                string list = string.Join("; ", ladder.Select(g => g.says + (done.Contains(g.id) ? " (done)" : "")));
                if (next != null)
                    return "\nYour goals in " + game + ", in order: " + list + ".\nWork on this one now: " + next.says + "." +
                        (string.IsNullOrEmpty(next.how) ? "" : " How a player does it: " + next.how) + "\nWhen you see it done on screen, call learn with exactly: Goal done: " + next.id;
            }
            string own = Regex.Matches(notes, @"(?m)Goal: ([^\r\n]+)").Cast<Match>().Select(m => m.Groups[1].Value.Trim().TrimEnd('.')).LastOrDefault(g => !done.Contains(g));
            return "\nSet your own goals in " + game + ": read its objective, quest or tutorial text on screen and pick the next one, or the next step a good player takes. " +
                (own == null ? "Call learn with \"Goal: \" and that goal before you start." : "Your current goal: " + own + ".") + " When it is done on screen, call learn with \"Goal done: \" and the same goal, then set the next.";
        }

        private static readonly object drafting = new object();
        private static readonly HashSet<string> drafted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A game's own goal list from beside its notes, or null; the first ask for a game without one
        // has a brain draft it in the background, the free online brains first as they know more games.
        private static GameGoal[] Ladder(string game)
        {
            string place = GameNotes.Place(game);
            if (place == null) return null;
            string file = Path.ChangeExtension(place, "goals.json");
            try { if (File.Exists(file)) return new JavaScriptSerializer().Deserialize<GameGoal[]>(File.ReadAllText(file)); }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            lock (drafting) if (!drafted.Add(game)) return null;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { Draft(game, file); } catch (Exception e) { Brain.Log("game goals", -1, "Not drafted for " + game + ": " + e.GetType().Name + " " + e.Message); } });
            return null;
        }

        private static void Draft(string game, string file)
        {
            string ask = "List the first 5 goals a new player works towards in " + game + ", in order, from the very start. For each give a short id in lower case with dashes, " +
                "what the goal is in a few words, and how a player does it with the keys and clicks. Reply with only JSON: [{\"id\":\"\",\"says\":\"\",\"how\":\"\"}]";
            string reply = null, who;
            if (Keyless.On()) reply = Keyless.AskWith("You know video games well. Reply with only JSON.", ask, out who, text => text != null && text.Contains("\"says\""));
            Func<string, string, int, string> brain = GameNotes.Organiser;
            if (reply == null && brain != null) reply = brain("You know video games well. Reply with only JSON.", ask, 1200);
            Match body = Regex.Match(reply ?? "", @"\[[\s\S]*\]");
            if (!body.Success) { Brain.Log("game goals", -1, "No goal list came back for " + game); return; }
            var goals = (new JavaScriptSerializer().Deserialize<GameGoal[]>(body.Value) ?? new GameGoal[0])
                .Where(g => g != null && !string.IsNullOrWhiteSpace(g.id) && !string.IsNullOrWhiteSpace(g.says)).Take(8)
                .Select(g => new GameGoal { id = Regex.Replace(g.id.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-'), says = Short(g.says, 120), how = Short(g.how ?? "", 300) }).ToArray();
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
            string list = FileAt("goals.json"), done = FileAt("goals-done.json");
            if (!File.Exists(list)) File.WriteAllText(list, json.Serialize(FactorioLadder), Utf8);
            goals = json.Deserialize<GameGoal[]>(File.ReadAllText(list));
            // A list written before goals carried checks takes them from the built-in one.
            bool migrated = false;
            foreach (var g in goals.Where(g => string.IsNullOrEmpty(g.check)))
            {
                var known = FactorioLadder.FirstOrDefault(k => k.id == g.id);
                if (known != null) { g.check = known.check; migrated = true; }
            }
            foreach (var g in goals.Where(g => string.IsNullOrEmpty(g.how)))
            {
                var known = FactorioLadder.FirstOrDefault(k => k.id == g.id);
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

        // Where she is up to, read before acting: what her inventory holds and what she has
        // already placed around her, so a build or a goal is never done twice.
        private void TakeStock(Size size)
        {
            stockTaken = true;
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
            var held = new HashSet<string>();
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
                            bool ignore;
                            var slot = new Point(left.Box.Left + (int)((0.82 + index) * pitch), left.Box.Top + (int)((2.3 + row) * pitch));
                            if (!filled[row * 10 + index]) { empty++; continue; }
                            var hint = Hover(slot, 520, out ignore);
                            foreach (string thing in Stock) if (hint.Items.Any(i => Label(i) == thing)) held.Add(thing);
                        }
                Log("slots", new { empty, filled = 20 - empty });
                inventory = ReadManifest(bag, held, pitch >= 20 && pitch <= 120 ? 20 - empty : 0);
                if (recipes == null) LearnRecipes(right, pitch);
                MapKey("e", 100, "Take stock: close the inventory");
            }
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
            stockNote = "She holds: " + (inventory.Count > 0 ? string.Join(", ", inventory.Select(i => i.Key + " x" + i.Value)) : held.Count > 0 ? string.Join(", ", held) : "nothing read") + ". Placed near her: " +
                (placed.Count > 0 ? string.Join(", ", placed.Select(p => p.Key + " x" + p.Value)) : "nothing") + ".";
            // Each goal still open is checked against what was seen; buildings without a finished count
            // are counted once, so counts are only a lower bound.
            foreach (var g in goals.Where(g => !goalsDone.ContainsKey(g.id) && !string.IsNullOrEmpty(g.check)))
            {
                Match c = Regex.Match(g.check, @"^(held|placed|researched):(.+?)(?: x(\d+))?$");
                if (!c.Success) continue;
                string thing = c.Groups[2].Value;
                int need = c.Groups[3].Success ? int.Parse(c.Groups[3].Value) : 1;
                // A count of more than one is taken from her inventory manifest, the name from a hover.
                bool shown = c.Groups[1].Value == "held" ? (held.Contains(thing) || inventory.ContainsKey(thing)) && (need == 1 || inventory.ContainsKey(thing) && inventory[thing] >= need) :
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

        // Her inventory manifest: the model reads the open inventory picture and lists each item
        // with its count; names confirmed by hovering are marked, and the list is kept on disk.
        private Dictionary<string, int> ReadManifest(Screen bag, HashSet<string> hovered, int filled)
        {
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
                    if (row != null && !string.IsNullOrWhiteSpace(row.name) && row.count > 0) found[row.name.Trim().ToLowerInvariant()] = (found.ContainsKey(row.name.Trim().ToLowerInvariant()) ? found[row.name.Trim().ToLowerInvariant()] : 0) + row.count;
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Inventory manifest not read: " + Short(e.Message, 120)); }
            // The reader can list items she does not hold: a name the game's data does not know is dropped,
            // and a list longer than her filled slots keeps only what a hover confirmed.
            var refused = found.Keys.Where(name => !KnownItem(name)).ToList();
            if (filled > 0 && found.Count - refused.Count > filled) refused = found.Keys.Where(name => !hovered.Contains(name)).ToList();
            foreach (string name in refused) found.Remove(name);
            if (refused.Count > 0) Log("issue", new { manifest = "refused", filled, refused });
            foreach (string name in hovered) if (!found.ContainsKey(name)) found[name] = 1;
            var text = new System.Text.StringBuilder("# " + game + " inventory\n\nTaken " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", run " + run + ", turn " + turn + ".\n\n");
            foreach (var i in found.OrderBy(i => i.Key)) text.Append("1. " + i.Key + ": " + i.Value + (hovered.Contains(i.Key) ? " (hover confirmed)" : "") + "\n");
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
