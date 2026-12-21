using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        private static int Outstanding(string line)
        {
            var match = Regex.Match(line, @"(?i)\bbuild at least (\d{1,3}) [^\r\n]{2,45}?[. ]+(\d{1,3})\s*/\s*(\d{1,3})\b");
            if (!match.Success) return -1;
            int total = int.Parse(match.Groups[1].Value), done = int.Parse(match.Groups[2].Value);
            return total > 0 && total == int.Parse(match.Groups[3].Value) && done <= total ? total - done : -1;
        }

        private static string DefenceRows(string text)
        {
            // Only the name between a quantified objective and "Towers" is noisy.
            // Never fix digits, purchase labels, or other commands.
            return Regex.Replace(text, @"(?i)(\bbuild at least \d{1,3} )s[eé][nöi]tine[l1i](?=[\\., ]+towers\b)", "$1sentinel");
        }

        private static int OutstandingFor(Screen s, string token)
        {
            var values = DefenceRows(s.Text).Split('\n').Where(l => Regex.IsMatch(l, token, RegexOptions.IgnoreCase))
                .Select(Outstanding).Where(n => n >= 0).Distinct().ToList();
            return values.Count == 1 ? values[0] : -1;
        }

        private static bool Preparing(Screen s)
        {
            return (!Unsafe(s) || ConnectedDefence(s)) && !Defeat(s) && !Dropped(s) && BaseStock(s) >= 0 &&
                Has(s, @"\bprepare for an attack incoming from the (west|north|south|east)\b") &&
                Has(s, @"\bbuild at least\b") && !Has(s, @"\b(confirm|refund|online|sell building|cancel mission)\b");
        }

        private static Dictionary<string, int> CostTable(string entity)
        {
            var table = new Dictionary<string, int>();
            var block = Regex.Match(entity, @"\bbuilding_cost\s*\{([^{}]{1,500})\}");
            foreach (Match pair in Regex.Matches(block.Groups[1].Value, @"\b([a-z_]+)\s+""(\d{1,6})"""))
                table[pair.Groups[1].Value] = int.Parse(pair.Groups[2].Value);
            return table;
        }

        private static Dictionary<string, int> CostFor(ZipArchive pack, string key)
        {
            var entry = pack.GetEntry("entities/buildings/defense/" + key + ".ent");
            if (entry == null || entry.Length > 131072) throw new InvalidDataException("Building reference unavailable");
            using (var reader = new StreamReader(entry.Open()))
                return CostTable(reader.ReadToEnd());
        }

        private static void Accumulate(Dictionary<string,int> total, Dictionary<string,int> unit, int count)
        {
            if (count < 0 || unit.Count == 0) throw new InvalidDataException("Unclear building requirements");
            foreach (var pair in unit)
            {
                if (!total.ContainsKey(pair.Key)) total[pair.Key] = 0;
                total[pair.Key] = checked(total[pair.Key] + pair.Value * count);
            }
        }

        private static bool ShieldTab(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Height < 510 || b.Height > 820) return false;
                int light = 0;
                for (int x = 585; x < 605; x++)
                for (int y = b.Height - 34; y < b.Height - 15; y++)
                {
                    Color c = b.GetPixel(x, y);
                    if (c.B > 204 && c.G > 180 && c.R > 105) light++;
                }
                return light > 120;
            }
        }

        private static int PriceStock(string text, string name, int cost)
        {
            var match = Regex.Match(text, @"(?im)^\d+ " + name + @"\s*\n\d+ " + cost + @"\s*/\s*(\d{1,5})\b");
            if (!match.Success)
                match = Regex.Match(text, @"(?im)^\d+ " + cost + @"\s*/\s*(\d{1,5})\s*\n\d+ " + name + @"\s*$");
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        private static int CoreCount(string text)
        {
            int price = PriceStock(text, "a[i1] cores", 1);
            var hud = Regex.Match(text, @"(?im)^\d+ Available cores (\d+)/(\d+)\b");
            if (!hud.Success) return price;
            int free = int.Parse(hud.Groups[1].Value), total = int.Parse(hud.Groups[2].Value);
            if (total < 1 || free > total || (price >= 0 && price != free)) return -1;
            return free;
        }

        private static int[] GridBalance(Screen s)
        {
            // A linked headquarters adds storage. Read the generation and battery
            // pairs on the energy row only, never the ammunition or ore counts.
            var text = s.Text;
            if (s.Height > 0)
            {
                var row = s.Items.Where(i => i.Box.Top >= s.Height * 22 / 648 && i.Box.Top < s.Height * 44 / 648 &&
                    i.Box.Left > s.Width * 4 / 5 && Regex.IsMatch(Label(i), @"^\d+\s*/\s*\d+$"))
                    .OrderBy(i => i.Box.Left).Select(i => Label(i).Replace(" ", "")).ToArray();
                if (row.Length != 2) return null;
                text = "1 " + row[0] + "\n2 " + row[1];
            }
            var match = Regex.Match(text, @"(?m)^\d+ (\d{1,3})/(\d{1,3})\s*\n\d+ (\d{1,4})/([1-9]\d{1,3})\s*$");
            if (!match.Success || int.Parse(match.Groups[3].Value) > int.Parse(match.Groups[4].Value)) return null;
            return new[] { int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value) };
        }

        private static int[] Capacity(int towers, int needed, int available, int perHub, int towerDraw, int hubDraw, int supply, int used)
        {
            if (perHub < 1 || available < 0 || needed < 0 || towers < 0 || towerDraw < 0 || hubDraw < 0) return null;
            int missing = Math.Max(0, needed - available);
            int hubs = (missing + perHub - 1) / perHub;
            return new[] { missing, hubs, Math.Max(0, used + towers * towerDraw + hubs * hubDraw - supply) };
        }

        private static int Rate(string text, string label)
        {
            var match = Regex.Match(text, @"(?im)^\d+ " + label + @"\s*\n\d+ [-+]?\s*(\d+)\s*/sec\b");
            if (!match.Success)
                match = Regex.Match(text, @"(?im)^\d+ [-+]?\s*(\d+)/sec\s*\n\d+ " + label + @"\s*$");
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        private Screen hubPanel;

        private sealed class Requirements
        {
            public int availableCores, missingCores, hubs, extraPower, neededCarbonium, neededIronium;
            public int missingIronium, missingCarbonium, carbonium, ironium;
            public string scope;
        }

        private Requirements Prerequisites(Screen tower, int towers, Dictionary<string,int> costs, Dictionary<string,int> hub)
        {
            if (hubPanel == null || !costs.ContainsKey("ai") || !costs.ContainsKey("steel") ||
                costs["ai"] != towers || costs["steel"] != towers * 20) return null;
            int cores = CoreCount(tower.Text);
            int ironium = PriceStock(tower.Text, "ironium", 20);
            int stock = PriceStock(tower.Text, "carbonium", 50);
            var bonus = Regex.Match(hubPanel.Text, @"(?im)^\d+ a[i1] cores\s*\n\d+ \+(\d+)\b");
            var balance = GridBalance(tower) ?? GridBalance(hubPanel);
            if (balance == null || !bonus.Success || ironium < 0 || stock < 0 || !hub.ContainsKey("steel") ||
                !hub.ContainsKey("carbonium") || PriceStock(hubPanel.Text, "ironium", hub["steel"]) != ironium ||
                PriceStock(hubPanel.Text, "carbonium", hub["carbonium"]) < 0) return null;
            int perHub = int.Parse(bonus.Groups[1].Value);
            int[] capacity = Capacity(towers, costs["ai"], cores, perHub, Rate(tower.Text, "energy"),
                Rate(hubPanel.Text, "energy"), balance[0], balance[1]);
            if (capacity == null) return null;
            var combined = new Dictionary<string,int>(costs);
            Accumulate(combined, hub, capacity[1]);
            return new Requirements { availableCores = cores, missingCores = capacity[0], hubs = capacity[1], extraPower = capacity[2],
                neededCarbonium = combined["carbonium"], neededIronium = combined["steel"], missingIronium = Math.Max(0, combined["steel"] - ironium),
                missingCarbonium = Math.Max(0, combined["carbonium"] - stock), carbonium = stock, ironium = ironium,
                scope = "Towers, walls and required hubs only. Recheck grid connections, generator costs and passive income before spending." };
        }

        private static bool MechHud(Screen view)
        {
            return Has(view, @"\bLSHIFT\b") && Has(view, @"\b240\s*/\s*240\b") &&
                !Has(view, @"\b(build cost|requirements|additional storage)\b");
        }

        private Screen InspectDefense(Screen view)
        {
            hubPanel = null;
            var area = Computer.ClientArea(window);
            if (MechHud(view))
            {
                var confirm = ReadNow();
                if (!Preparing(confirm) || !MechHud(confirm) || !bindings.ContainsKey(162) || bindings[162] != "enter_build_mode")
                    throw new InvalidOperationException("Recheck defence build control");
                MapKey("ctrl", 100, "Reopen construction after map survey");
                Thread.Sleep(520);
                view = ReadNow();
                if (!Preparing(view) || MechHud(view)) throw new InvalidOperationException("Defence toolbar not visible");
            }
            if (ShieldTab(view.Jpeg))
            {
                var tab = new Point(595 * area.Width / 1152, area.Height - 22 * area.Width / 1152);
                view = HoverBuild(tab, "Defence category", s => {
                    var marker = CategoryPrompt(s.Jpeg);
                    return marker.HasValue && Math.Abs(marker.Value.X - 595) < 6;
                }, false, Preparing);
            }
            if (!Preparing(view)) throw new InvalidOperationException("Defence objective changed");
            Screen tower = null;
            foreach (int offset in new[] { 51, 102, 76, 26, 0, -26, -51, -76, -102 })
            {
                var slot = new Point((576 + offset) * area.Width / 1152, area.Height - 73 * area.Width / 1152);
                HoverBuild(slot, "Inspect defence costs", s => {
                    if (Has(s, @"\bprovides a[i1] cores\b") && Has(s, @"\badditional storage\b")) { hubPanel = s; hubSlot = slot; }
                    if (s.Items.Any(i => i.Box.Top > area.Height / 4 && Regex.IsMatch(Label(i), @"^sentinel tower\b")) && Has(s, @"\bbuild cost\b"))
                    {
                        towerSlot = slot;
                        tower = s;
                        File.WriteAllBytes(FileAt("tower-price.jpg"), s.Jpeg);
                    }
                    return false;
                }, true, Preparing);
                if (tower != null && hubPanel != null) break;
            }
            return tower;
        }

        private static string[] NextChecks(int missingIronium, int missingCarbonium, int extraPower, int hubs)
        {
            if (missingIronium > 0) return new[] { "survey Ironium" };
            if (missingCarbonium > 0) return new[] { "check Carbonium income", "survey Carbonium" };
            if (extraPower > 0) return new[] { "compare generator capacity", "inspect energy grid" };
            if (hubs > 0) return new[] { "verify hub coverage" };
            return new[] { "inspect defence site" };
        }

        private static string EvidenceFor(string next, bool alreadyChecked)
        {
            switch (next)
            {
                case "survey Ironium": return alreadyChecked
                    ? "Legend already verified. Locate a deposit on explored terrain and confirm Ironium at the site before mining."
                    : "Check the Ironium legend twice. Only a separate ore marker and matching site can establish a deposit.";
                case "check Carbonium income": return "Compare three stock readings while the mech is idle.";
                case "survey Carbonium": return "Require a matching ore marker and excavation prompt.";
                case "inspect energy grid":
                case "compare generator capacity": return "Check local generation and demand after accounting for the proposed buildings.";
                case "verify hub coverage": return "Confirm the available AI core count and power after the hub is online.";
                case "inspect defence site": return "Check the approach, power coverage, unblocked path and placement preview.";
                default: throw new InvalidDataException("Unsupported verification step");
            }
        }

        private void SurveyIronium()
        {
            var now = ReadNow();
            if (!Preparing(now) || !bindings.ContainsKey(9) || bindings[9] != "rift_map")
                throw new InvalidOperationException("Recheck defence objective and map binding");
            MapKey("tab", 100, "Survey Ironium for the defence budget");
            Thread.Sleep(520);
            var map = ReadNow();
            var verify = ReadNow();
            if (!RiftMap(map) || !RiftMap(verify)) throw new InvalidOperationException("Map unavailable. Recheck view.");
            File.WriteAllBytes(FileAt("ironium-survey.jpg"), verify.Jpeg);
            bool symbol = Has(map, @"\bironium ore\b") && Has(verify, @"\bironium ore\b");
            Log("survey", new { target = "Ironium", legend = symbol, observed = verify.Text });
            MapKey("tab", 100, "Return from survey without clicking the map");
            if (symbol) Learn("Survey Ironium", "inspect map legend with Tab", "Ironium Ore legend, deposit location unconfirmed", true);
            Thread.Sleep(520);
            var after = ReadNow();
            if (!Preparing(after)) throw new InvalidOperationException("Check return from map");
        }

        // Only a direct count -> true branch -> resource grant is useful for planning.
        // Never spend a predicted grant. The next stock readings have to confirm it.
        private static int[] Milestone(string graph, string blueprint, string resource)
        {
            var nodes = Regex.Split(graph, @"(?m)^\s*(?:NodeSelectorNode|LuaBehaviourNode|FlowGraphNode)\s*$");
            var grants = new Dictionary<string,int>();
            var counts = new Dictionary<string,int>();
            foreach (string node in nodes)
            {
                var id = Regex.Match(node, @"\bself_id\s+""(\w+)""");
                if (!id.Success) continue;
                string name = id.Groups[1].Value;
                if (name.StartsWith("entity_add_resource_") && node.Contains("entity_add_resource.lua"))
                {
                    var amount = Regex.Match(node, @"key\s+""" + Regex.Escape(resource) + @"""\s+value\s+""(\d{1,5})(?:\.0+)?""");
                    if (amount.Success) grants[name] = int.Parse(amount.Groups[1].Value);
                }
                else if (name.StartsWith("logic_if_exist_entity_new_") && node.Contains("logic_if_exist_entity_new.lua") &&
                    Regex.IsMatch(node, @"key\s+""find_value""\s+value\s+""" + Regex.Escape(blueprint) + @"""") &&
                    Regex.IsMatch(node, @"key\s+""comparison_type""\s+value\s+""greater_or_equal"""))
                {
                    var count = Regex.Match(node, @"key\s+""count""\s+value\s+""(\d{1,3})""");
                    if (count.Success) counts[name] = int.Parse(count.Groups[1].Value);
                }
            }
            int[] result = null;
            foreach (Match edge in Regex.Matches(graph, @"(?m)^\s*(\w+)###true\s+""([\w|]+)"""))
            {
                int target;
                if (!counts.TryGetValue(edge.Groups[1].Value, out target) || target < 1) continue;
                foreach (string dest in edge.Groups[2].Value.Split('|'))
                {
                    int amount;
                    if (!grants.TryGetValue(dest, out amount) || amount <= 0) continue;
                    if (result != null) return null;
                    result = new[] { target, amount };
                }
            }
            return result;
        }

        private int[] towerGrant;
        private bool graphChecked;
        private bool StageAvailable(Screen s)
        {
            if (!Preparing(s) || !Regex.IsMatch(goal, @"(?i)\bprologue\b")) return false;
            if (!graphChecked)
            {
                graphChecked = true;
                using (var pack = ZipFile.OpenRead(Path.Combine(root, @"packs\00_win_data.zip")))
                {
                    var data = pack.GetEntry("logic/missions/campaigns/prologue/default.logic");
                    if (data != null && data.Length < 3000000)
                        using (var reader = new StreamReader(data.Open()))
                            towerGrant = Milestone(reader.ReadToEnd(), "buildings/defense/tower_basic", "steel");
                }
                if (towerGrant != null)
                {
                    Log("milestone", new { target = towerGrant[0], possibleIronium = towerGrant[1], status = "verify in play" });
                    string hypothesis = "Prologue graph suggests " + towerGrant[1] + " Ironium after " + towerGrant[0] +
                        " basic towers. Check progress and actual stock before counting it.";
                    if (!File.ReadAllText(FileAt("research.md")).Contains(hypothesis))
                        File.AppendAllText(FileAt("research.md"), "\n\n" + hypothesis + "\n", Utf8);
                }
            }
            int towers = OutstandingFor(s, "sentinel");
            int done = TowerProgress(s);
            if (towerGrant == null || towers <= 0 || done < 0) return false;
            int stage = towerGrant[0] - done;
            return stage > 0 && stage <= towers && Ironium(s) >= 20 * stage && BaseStock(s) >= 50 * stage;
        }

        private bool TowerPrice(Screen s)
        {
            return Preparing(s) && s.Items.Any(i => Label(i) == "sentinel tower") && Has(s, @"\btower stats\b") &&
                Has(s, @"\bbuild cost\b") && CoreCount(s.Text) >= 1 &&
                PriceStock(s.Text, "ironium", 20) == Ironium(s) && Ironium(s) >= 20 &&
                PriceStock(s.Text, "carbonium", 50) >= 50 && BaseStock(s) >= 50;
        }

        private static int TowerProgress(Screen s)
        {
            int left = OutstandingFor(s, "sentinel");
            if (left < 0) return -1;
            var count = Regex.Match(DefenceRows(s.Text), @"(?i)\bbuild at least (\d{1,3}) sentinel[\\., ]+towers\b[^\r\n]*?(\d+)\s*/\s*(\d+)\b");
            if (!count.Success || count.Groups[1].Value != count.Groups[3].Value ||
                int.Parse(count.Groups[1].Value) - int.Parse(count.Groups[2].Value) != left) return -1;
            return int.Parse(count.Groups[2].Value);
        }

        // Match a pale tower footprint and a line leaving the preview towards the grid.
        private static int[] LinkedSite(byte[] jpeg, Point p)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Width != 1152 || p.X < 260 || p.X > 870 || p.Y < 104 || p.Y > b.Height - 155) return null;
                int blue = 0, red = 0, votes = 0;
                for (int x = -26; x <= 26; x++)
                for (int y = -62; y <= 8; y++)
                {
                    Color c = b.GetPixel(p.X + x, p.Y + y);
                    if (c.R > 121 && c.G > 162 && c.B > 184 && c.B > c.R + 15 && c.G >= c.R) blue++;
                    if (c.R > 150 && c.R > c.G + 50 && c.R > c.B + 46) red++;
                }
                if (blue > 500 && red < 210)
                {
                    foreach (int side in new[] { -1, 1 })
                    for (int intercept = -49; intercept <= 24; intercept += 2)
                    for (int slope = -15; slope <= 15; slope++)
                    {
                        int n = 0;
                        for (int x = 27; x <= 71; x += 2)
                        {
                            int y = p.Y + intercept + slope * x / 10;
                            if (y < 0 || y >= b.Height) continue;
                            Color c = b.GetPixel(p.X + side * x, y);
                            if (c.R > 97 && c.G > 147 && c.B > 168 && c.B > c.R + 16 && c.G >= c.R) n++;
                        }
                        votes = Math.Max(votes, n);
                    }
                }
                return new[] { blue, red, votes };
            }
        }

        private static bool TowerReceipt(int before, int now, int start, int done, int price, int target, int reward)
        {
            if (start < 0 || before < price || price <= 0 || done != start + 1 || now < 0) return false;
            return now == before - price || (done == target && reward > 0 && now == before - price + reward);
        }

        private void ObserveTower(Screen s, int before, int start)
        {
            int streak = 0, previous = -1;
            for (int i = 0; i < 16; i++)
            {
                Guard(true);
                if (Defeat(s)) { ReviewDefeat(s); missionCheckpoint = true; return; }
                bool wiring = DefenceWiring(s);
                if ((Unsafe(s) && !wiring) || Dropped(s)) throw new InvalidOperationException("Defence interrupted");
                int done = TowerProgress(s), stock = Ironium(s);
                bool receipt = (wiring || Preparing(s)) && TowerReceipt(before, stock, start, done, 20, towerGrant[0], towerGrant[1]);
                streak = receipt ? (previous == stock ? streak + 1 : 1) : 0;
                previous = stock;
                Log("tower", new { start, done, before, stock, receipt, streak });
                if (streak >= 2 && (done != towerGrant[0] || stock > before - 20 || i >= 8))
                {
                    Learn("Sentinel Tower", "confirm placement, then verify power independently", "tower count " + start + " to " + done + ", Ironium " + before + " to " + stock, true);
                    if (done == towerGrant[0])
                    {
                        Learn("Tower milestone " + done, "compare stock after payment", "Ironium credit " + (stock - before + 20), stock > before - 20);
                        missionCheckpoint = !followMissions;
                    }
                    return;
                }
                Thread.Sleep(830);
                s = ReadNow();
            }
            throw new InvalidOperationException("Check pending tower before another order");
        }

        private Point hubSlot;

        private static bool HubPrice(Screen s)
        {
            return HubTask(s) && Has(s, @"\bprovides a[i1] cores\b") && Has(s, @"\badditional storage\b") &&
                Has(s, @"\bbuild cost\b") && PriceStock(s.Text, "ironium", 75) == Ironium(s) && Ironium(s) >= 75 &&
                PriceStock(s.Text, "carbonium", 100) >= 100 && BaseStock(s) >= 100 && Rate(s.Text, "energy") == 20;
        }

        private static bool HubReceipt(int before, int stock, int free, int target, int[] grid)
        {
            return before >= 75 && stock == before - 75 && free >= 4 && grid != null && grid.Length == 2 &&
                grid[0] >= grid[1] && grid[1] >= target && target >= 20;
        }

        private void ObserveHub(Screen view, int before, int used)
        {
            int success = 0;
            for (int pass = 0; pass < 24; pass++)
            {
                Guard(true);
                if (Defeat(view)) { ReviewDefeat(view); missionCheckpoint = true; return; }
                if (!Preparing(view)) throw new InvalidOperationException("Recheck objective after hub order");
                int stock = Ironium(view), free = CoreCount(view.Text);
                var grid = GridBalance(view);
                success = HubReceipt(before, stock, free, used + 20, grid) && !HubTask(view) ? success + 1 : 0;
                Log("hub", new { before, stock, free, grid, success });
                if (success >= 2)
                {
                    Learn("AI Hub", "reserve grid power and check the connection preview",
                        "usable cores " + free + " and grid demand " + grid[1], true);
                    return;
                }
                Thread.Sleep(700);
                view = ReadNow();
            }
            throw new InvalidOperationException("Check existing hub and grid connection before further construction");
        }

        private void BuildHub(Screen view, int reserve)
        {
            var a = Computer.ClientArea(window);
            var record = WorkRecord("hub");
            var balance = GridBalance(view);
            int before = Ironium(view);
            if (balance == null || File.Exists(record) || balance[0] < balance[1] + reserve ||
                !HubTask(view) || before < 75 || !HubPrice(hubPanel))
                throw new InvalidOperationException("Recheck grid, prior orders and AI Hub requirement");
            var selected = HoverBuild(hubSlot, "AI Hub icon", HubPrice, false, HubTask);
            if (!HubPrice(selected)) throw new InvalidOperationException("Verify selected AI Hub");
            int h = a.Height * 1152 / a.Width;
            foreach (int row in new[] { -45, 55, 95, 128, 9 })
            foreach (int x in new[] { 424, 456, 400, 467 })
            {
                var p = new Point(x, h / 2 + row);
                if (p.Y > h - 160) continue;
                var local = new Point(p.X * a.Width / 1152, p.Y * a.Width / 1152);
                Screen result = HoverBuild(local, "AI Hub site", s => {
                    var metrics = LinkedSite(s.Jpeg, p);
                    var current = GridBalance(s);
                    bool valid = metrics != null && metrics[2] >= 18 && metrics[0] >= 1150 && HubPrice(s) &&
                        Ironium(s) == before && current != null && current[1] == balance[1] && current[0] >= current[1] + reserve;
                    Log("footprint", new { p.X, p.Y, metrics, current, valid });
                    return valid;
                }, true, HubTask, () => File.WriteAllText(record, json.Serialize(new { run, before, balance, p.X, p.Y }), Utf8));
                if (result == null) continue;
                ObserveHub(result, before, balance[1]);
                return;
            }
            throw new InvalidOperationException("No verified connected AI Hub footprint");
        }

        private Point towerSlot;
        private void PreviewTower(Screen view)
        {
            var a = Computer.ClientArea(window);
            int start = TowerProgress(view), before = Ironium(view);
            var selected = HoverBuild(towerSlot, "Sentinel Tower icon", TowerPrice, true, Preparing);
            if (selected == null) { Log("unclear", "Recheck tower icon and price"); return; }
            if (!TowerPrice(selected) || start < 0 || Ironium(selected) != before)
                throw new InvalidOperationException("Check selected tower");
            int h = a.Height * 1152 / a.Width;
            int[] offsets = { 0, 2, -2, 1, -1, 3 };
            bool expanded = start >= towerGrant[0];
            foreach (int row in offsets.Skip(start).Concat(offsets.Take(start)))
            foreach (int x in expanded ? new[] { 424, 398, 458, 370, 315, 283 } : new[] { 425, 446, 380, 402, 348, 317, 287 })
            {
                var p = new Point(x, (expanded ? h / 2 : h * 3 / 10) + row * 37);
                if (p.Y < 110 || p.Y > h - 160) continue;
                var local = new Point(p.X * a.Width / 1152, p.Y * a.Width / 1152);
                Screen result = HoverBuild(local, "Sentinel Tower site", s => {
                    var metrics = LinkedSite(s.Jpeg, p);
                    var balance = GridBalance(s);
                    bool valid = metrics != null && metrics[2] >= 18 && TowerPrice(s) && Ironium(s) == before &&
                        TowerProgress(s) == start && balance != null && balance[0] >= balance[1] + 5;
                    Log("footprint", new { p.X, p.Y, metrics, balance, valid });
                    return valid;
                }, true, Preparing);
                if (result == null) continue;
                ObserveTower(result, before, start);
                return;
            }
            throw new InvalidOperationException("No verified western tower footprint with grid connection");
        }

        private static int WallRemaining(Screen s)
        {
            int amount = OutstandingFor(s, "wall");
            // When foliage blanks the word "Wall", require both the Basic Wall
            // panel and the complete pieces row with a matching denominator.
            if (!Has(s, @"(?m)^\d+ basic wall\s*$") || !Has(s, @"\bprovides basic protection\b")) return amount;
            var rows = s.Text.Split('\n').Where(l => Regex.IsMatch(l,
                @"(?i)\bbuild at least \d+ (?:wa[il]l[.,]? )?pieces[., ]+\d+\s*/\s*\d+\b"))
                .Select(Outstanding).Where(n => n >= 0).Distinct().ToList();
            if (rows.Count == 0) return amount;
            if (rows.Count != 1 || (amount >= 0 && rows[0] != amount)) return -1;
            return rows[0];
        }

        private static bool WallTask(Screen s)
        {
            return Preparing(s) && Has(s, @"\bincoming from the west\b") && !RiftMap(s) &&
                !Has(s, @"\b(build an a[i1] hub|under attack|enemies detected)\b") &&
                WallRemaining(s) > 0;
        }

        private static bool WallPrice(Screen s)
        {
            int amount = PriceStock(s.Text, "carbonium", 5);
            return WallTask(s) && amount >= 5 && Math.Abs(amount - BaseStock(s)) <= 2 &&
                s.Items.Any(i => Label(i) == "basic wall") && Has(s, @"\bbuild cost\b") &&
                !Has(s, @"\bwall gate\b");
        }

        // Use the shadow at the foot of the hologram to anchor a grid in the current camera.
        private static Point? WallAnchor(byte[] jpeg, Point cursor)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Width != 1152 || b.Height != 648 || cursor.X < 230 || cursor.X > 900 ||
                    cursor.Y < 120 || cursor.Y > 530) return null;
                int red = 0;
                var points = new List<Point>();
                for (int y = cursor.Y - 51; y <= cursor.Y + 20; y++)
                for (int x = cursor.X - 30; x <= cursor.X + 30; x++)
                {
                    Color c = b.GetPixel(x, y);
                    if (c.R > 150 && c.R > c.G + 60 && c.R > c.B + 55) red++;
                    if (c.R >= 119 && c.G >= 155 && c.B >= 173 && c.B >= c.R + 14 && c.G >= c.R)
                        points.Add(new Point(x,y));
                }
                if (red > 260 || points.Count < 340 || points.Count > 2900) return null;
                var rows = points.GroupBy(q => q.Y).Where(g => g.Count() >= 10).ToArray();
                if (rows.Length < 17) return null;
                int edge = rows.Last().Key;
                var foot = points.Where(q => q.Y >= edge - 10 && q.Y <= edge).ToList();
                if (foot.Count < 75) return null;
                var centre = new Point(AveragePoint(foot).X, edge - 15);
                if (Math.Abs(centre.X - cursor.X) > 20 || Math.Abs(centre.Y - cursor.Y) > 21) return null;
                return centre;
            }
        }

        // North and south returns protect the ends. Leave the eastern side open for the mech.
        private static Point WallCell(int index, int total)
        {
            if (total < 18 || total > 30 || index < 0 || index >= total) throw new ArgumentOutOfRangeException();
            int front = Math.Min(12, total - 6), upper = (total - front) * 2 / 5;
            if (index < front) return new Point(1, index - 5);
            if (index < front + upper) return new Point(index - front + 2, -5);
            return new Point(index - front - upper + 2, front - 6);
        }

        private static Point ProjectCell(Point anchor, Point tile)
        {
            // The camera is tilted. A tile close to the camera has a larger footprint.
            double scale = 1.0 / (1.0 - tile.Y * 0.024);
            return new Point(576 + (int)Math.Round((anchor.X - 576 + tile.X * 34.7) * scale),
                anchor.Y + (int)Math.Round(tile.Y * 30.5 * scale));
        }

        private static bool CanCentre(Point intended, Point preview, int row)
        {
            double halfCell = 17.35 / (1.0 - row * 0.024);
            return row >= -5 && row <= 6 && Math.Abs(preview.X - intended.X) < halfCell &&
                Math.Abs(preview.Y - intended.Y) < 8;
        }

        private Point? wallOrigin;
        private int wallTotal, wallMisses, unclearCounts, correctedFor = -1;
        private Point correction;
        private bool monitorBattle;
        private static bool WallReceipt(int before, int current, int remaining, int left, long elapsed)
        {
            // The factory can add one unit per second during the click and OCR.
            // Still require a net spend and exactly one new credited wall.
            if (remaining <= 0 || left != remaining-1 || before < 5 || elapsed < 0 || elapsed > 6000) return false;
            return current >= before-5 && current < before && current <= before-5+(elapsed+999)/1000+1;
        }

        private static bool DefenceComplete(Screen s)
        {
            return !Menu(s) && !Defeat(s) && !Dropped(s) && BaseStock(s) >= 0 &&
                WallRemaining(s) == 0 && OutstandingFor(s,"sentinel") == 0 && TowerProgress(s) > 0 &&
                Has(s,@"\bbasic wall\b") && !Has(s,@"\b(server|join|online|settings|sign in|quit|overwrite)\b");
        }

        private static bool WallConfirmed(int debit, int current, int remaining, int left, long elapsed)
        {
            return debit >= 0 && current >= debit && remaining > 0 && left == remaining-1 &&
                elapsed >= 0 && elapsed <= 12000 && current-debit <= (elapsed+999)/1000+1;
        }

        private bool WallOrder(Screen active)
        {
            if (!WallPrice(active) || !wallOrigin.HasValue || wallTotal == 0) return false;
            var a = Computer.ClientArea(window);
            int remaining = WallRemaining(active);
            int start = wallTotal - remaining;
            if (start < 0 || remaining < 1 || BaseStock(active) < 5 * remaining) throw new InvalidOperationException("Recheck wall budget");
            Point tile = WallCell(start, wallTotal);
            Point p = ProjectCell(wallOrigin.Value, tile);
            if (start == correctedFor) p = correction;
            Point? snap = null;
            if (p.X < 230 || p.X > 880 || p.Y < 120 || p.Y > 530)
                throw new InvalidOperationException("Wall blueprint extends beyond clear building area");
            int before = BaseStock(active);
            long ordered = 0;
            Point local = new Point(p.X * a.Width / 1152, p.Y * a.Width / 1152);
            var order = WorkRecord("wall-" + start);
            if (File.Exists(order)) throw new InvalidOperationException("Recheck outstanding wall order");
            var result = HoverBuild(local, "Western wall", s => {
                var centre = WallAnchor(s.Jpeg, p);
                bool ready = centre.HasValue && WallPrice(s) && WallRemaining(s) == remaining &&
                    BaseStock(s) >= before && BaseStock(s) <= before+4;
                if (ready) before = BaseStock(s);
                if (ready && CanCentre(p, centre.Value, tile.Y))
                    snap = new Point(centre.Value.X, p.Y);
                bool valid = ready && D2(centre.Value, p) <= 225 &&
                    (start == correctedFor || Math.Abs(centre.Value.X - p.X) <= 10);
                Log("wall-site", new { start, p.X, p.Y, centre = centre.ToString(), valid });
                return valid;
            }, true, WallTask, () => {
                ordered = timer.ElapsedMilliseconds;
                File.WriteAllText(order, json.Serialize(new { run, start, before, p.X, p.Y }), Utf8);
            });
            if (result == null)
            {
                // A long run can drift toward the edge of a cell. On a near miss,
                // re-aim at the centre, then require two fresh previews as usual.
                if (snap.HasValue && snap.Value != p && wallMisses == 0)
                {
                    correction = snap.Value;
                    correctedFor = start;
                    Log("alignment", new { start, p.X, centre = correction.X });
                }
                if (++wallMisses >= 2) throw new InvalidOperationException("Inspect wall preview before continuing");
                return true;
            }
            wallMisses = 0;
            int seen = 0, debit = -1;
            for (int sample = 0; sample < 8; sample++)
            {
                Guard(true);
                if (Defeat(result)) { ReviewDefeat(result); missionCheckpoint = true; return true; }
                int left = WallRemaining(result), stock = BaseStock(result);
                // The completion banner moves the checked energy row below
                // the radio. End input immediately and let the observer verify
                // the incoming wave even if that line now reads as a menu word.
                if (remaining == 1 && DefenceComplete(result))
                {
                    Log("transition",new { objective = "Observe completed defences", before,stock,observed = result.Text });
                    monitorBattle = true;
                    return true;
                }
                if ((Unsafe(result) && !ConnectedDefence(result)) || Dropped(result)) throw new InvalidOperationException("Wall construction interrupted");
                long elapsed = timer.ElapsedMilliseconds-ordered;
                if (debit < 0 && WallReceipt(before,stock,remaining,left,elapsed)) debit = stock;
                // Keep the observed spend while the factory replenishes stock.
                // Two consecutive count readings must still agree. Never repeat a click.
                if (left >= 0 && left != remaining && left != remaining-1)
                    throw new InvalidOperationException("Unexpected change to wall count");
                seen = WallConfirmed(debit,stock,remaining,left,elapsed) ? seen+1 : 0;
                Log("wall", new { start, remaining, left, before, stock, debit, seen });
                if (seen >= 2)
                {
                    if (start == 0 || start == 11 || left == 0)
                        Learn("Basic Wall", "use the connected grid and leave an exit", "remaining " + remaining + " to " + left + " at cost 5", true);
                    if (left == 0) monitorBattle = true;
                    return true;
                }
                Thread.Sleep(320);
                result = ReadNow();
            }
            if (remaining == 1)
            {
                Log("unconfirmed", "Last wall ordered. Check for mission transition.");
                monitorBattle = true;
                return true;
            }
            throw new InvalidOperationException("Review last wall and current attack state");
        }

        // Test the corners and the two returns before spending. A different
        // spawn can put headquarters directly in the old line of defence.
        private static int[] SurveyCells(int total)
        {
            var cells = Enumerable.Range(0,total).ToDictionary(i => i,i => WallCell(i,total));
            var corners = new List<int>();
            foreach (var group in cells.GroupBy(p => p.Value.Y).Where(g => g.Count() > 1))
            {
                var ordered = group.OrderBy(p => p.Value.X).Select(p => p.Key).ToArray();
                corners.Add(ordered.First());
                corners.Add(ordered.Last());
                corners.Add(ordered[ordered.Length/2]);
            }
            corners.Add(cells.First(p => p.Value.Y == 0).Key);
            return corners.Distinct().ToArray();
        }

        private bool SurveyWall(Point origin, int total)
        {
            var a = Computer.ClientArea(window);
            foreach (int i in SurveyCells(total))
            {
                var tile = WallCell(i,total);
                var p = ProjectCell(origin,tile);
                if (p.X < 230 || p.X > 880 || p.Y < 120 || p.Y > 530) return false;
                var local = new Point(p.X*a.Width/1152,p.Y*a.Width/1152);
                bool clear = false;
                HoverBuild(local, "Survey wall route", s => {
                    if (!WallPrice(s) || WallRemaining(s) != total) throw new InvalidOperationException("Recheck wall budget and selection");
                    var anchor = WallAnchor(s.Jpeg,p);
                    clear = anchor.HasValue && D2(anchor.Value,p) <= 400;
                    Log("survey-wall",new { cell=i, p.X,p.Y,centre=anchor.ToString(),clear });
                    return false; // Hover only. Each order still requires two fresh readings.
                },true,WallTask);
                if (!clear) return false;
            }
            return true;
        }

        private Point? FindWallRoute(Point sample, Point spot, int total)
        {
            for (int step=0; step<=2; step++)
            {
                Point? origin = null;
                HoverBuild(spot,"Inspect wall grid",s => {
                    if (WallPrice(s) && WallRemaining(s) == total) origin = WallAnchor(s.Jpeg,sample);
                    return false;
                },true,WallTask);
                Log("layout",new { objective = "Western wall anchor " + origin.ToString(), total, step });
                if (origin.HasValue && SurveyWall(origin.Value,total)) return origin;
                if (step == 2 || !Bound("a") || File.Exists(WorkRecord("wall-0"))) break;
                var marker = WorkRecord("shift-" + step);
                if (File.Exists(marker)) continue;
                var first = ReadNow();
                var next = ReadNow();
                if (!WallPrice(first) || !WallPrice(next) || WallRemaining(first) != total || WallRemaining(next) != total ||
                    BaseStock(next) < total*5 || Saving(next) || Has(next,@"\b(taking damage|attack started)\b")) break;
                File.WriteAllText(marker,run,Utf8);
                if (step == 1 && Bound("s"))
                {
                    File.WriteAllText(WorkRecord("detour"),run,Utf8);
                    MapKey("s",510,"Clear the row of towers before moving west");
                    var turn = ReadNow();
                    if (!WallPrice(turn) || WallRemaining(turn) != total || Saving(turn)) break;
                    sample = new Point(280,305);
                    spot = new Point(sample.X*Computer.ClientArea(window).Width/1152,sample.Y*Computer.ClientArea(window).Width/1152);
                }
                MapKey("a",step == 0 ? 950 : 1350,"Find a clear western line outside the occupied base");
            }
            return null;
        }

        private void CalibrateWall(Screen active)
        {
            var a = Computer.ClientArea(window);
            var sample = new Point(280, File.Exists(WorkRecord("detour")) ? 305 : 318);
            var spot = new Point(sample.X * a.Width / 1152, sample.Y * a.Width / 1152);
            bool started = File.Exists(WorkRecord("wall-0"));
            var plan = WorkRecord("route");
            if (started && !File.Exists(plan)) plan = WorkRecord("layout");
            int left = WallRemaining(active);
            int total = left;
            if (started)
            {
                if (!File.Exists(plan)) throw new InvalidOperationException("Missing wall layout");
                var data = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(plan));
                total = Number(data, "total");
                wallOrigin = new Point(Number(data, "x"), Number(data, "y"));
            }
            if (total < 18 || total > 30 || left > total || left < 1 ||
                (left < total && !File.Exists(WorkRecord("wall-" + (total-left-1)))))
                throw new InvalidOperationException("Recheck existing wall progress");
            if (!started)
            {
                wallOrigin = FindWallRoute(sample,spot,total);
                if (!wallOrigin.HasValue) throw new InvalidOperationException("No clear wall route before first order");
                File.WriteAllText(plan, json.Serialize(new { total, x = wallOrigin.Value.X, y = wallOrigin.Value.Y }), Utf8);
            }
            else
            {
                Point? origin = null;
                HoverBuild(spot, "Inspect wall grid", s => {
                    if (WallPrice(s)) origin = WallAnchor(s.Jpeg, sample);
                    return false;
                }, true, WallTask);
                Log("layout", new { objective = "Western wall anchor " + origin.ToString(), total, left });
                if (!origin.HasValue || D2(wallOrigin.Value, origin.Value) > 25)
                    throw new InvalidOperationException("Camera changed or grid unclear");
            }
            wallTotal = total;
            for (int pass = 0; pass < 4; pass++)
            {
                var ready = ReadNow();
                if ((Unsafe(ready) && !ConnectedDefence(ready)) || Defeat(ready) || Dropped(ready)) break;
                if (WallOrder(ready)) return;
                Log("unclear", ready.Text);
            }
            throw new InvalidOperationException("Recheck wall price");
        }

        private static bool MaintenanceHud(Screen s)
        {
            return SurveyHud(s) && !Saving(s) && Has(s,@"\bfind an ore vein to build an ironium factory\b") &&
                Has(s,@"\bdestroy the canoptrix nest to the west\b") && ConstructionBar(s) &&
                !Has(s,@"\b(sell|upgrade|replace|dismantle|demolish|remove building)\b");
        }

        private bool RepairReference()
        {
            using (var pack = ZipFile.OpenRead(Path.Combine(root,@"packs\00_win_data.zip")))
            {
                var tool = pack.GetEntry("entities/buildings/tools/repair.ent");
                var script = pack.GetEntry("lua/misc/repair_tool.lua");
                if (tool == null || script == null || tool.Length > 65536 || script.Length > 131072) return false;
                string definition, logic;
                using (var reader = new StreamReader(tool.Open())) definition = reader.ReadToEnd();
                using (var reader = new StreamReader(script.Open())) logic = reader.ReadToEnd();
                if (!definition.Contains("buildings/tools/repair") || !definition.Contains(script.FullName) ||
                    !logic.Contains("ScheduleRepairBuildingRequest") || !logic.Contains("BuildBuildingRequest") ||
                    !logic.Contains("OperateRepairCosts")) return false;
                string note = "Local Prologue repair check. " + tool.FullName + " and " + script.FullName +
                    " describe an area selector for damaged buildings and ruins. Check the repair price and verify the resulting structures.";
                if (!File.ReadAllText(FileAt("research.md")).Contains(note))
                    File.AppendAllText(FileAt("research.md"),"\n\n" + note + "\n",Utf8);
                return true;
            }
        }

        private static bool RepairSelected(Screen s)
        {
            return Has(s,@"\brepair tool\b") && Has(s,@"\bbuilding repair mode\b") &&
                !Has(s,@"\b(sell|upgrade|replace|dismantle|demolish|remove building|build cost|refund)\b");
        }

        private static int RepairQuote(Screen s)
        {
            if (!RepairSelected(s) || !Has(s,@"\brepair cost\b")) return -1;
            var quote = Regex.Match(s.Text,@"(?im)^\d+ carbonium\s*\n\d+ (\d{1,3})\s*/\s*(\d{1,4})\s*$");
            if (!quote.Success || Has(s,@"(?im)^\d+ (ironium|biomass|palladium|uranium)\s*$")) return -1;
            int price = int.Parse(quote.Groups[1].Value), stock = int.Parse(quote.Groups[2].Value);
            return price > 0 && price <= 70 && Math.Abs(stock-BaseStock(s)) <= 1 && stock >= price+150 ? price : -1;
        }

        private static bool RepairHighlight(byte[] jpeg, Point p)
        {
            if (jpeg == null || p.X < 215 || p.X > 810 || p.Y < 106 || p.Y > 498) return false;
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Width != 1152 || b.Height != 648) return false;
                int green = 0;
                for (int x = p.X-75; x <= p.X+75; x += 3)
                for (int y = p.Y-60; y <= p.Y+60; y += 3)
                {
                    Color c = b.GetPixel(x,y);
                    if (c.G > 145 && c.G > c.R+35 && c.G > c.B+20) green++;
                }
                return green > 600;
            }
        }

        private bool CheckRepairArea(Point p, Point spot)
        {
            bool clear = false;
            HoverBuild(spot,"Inspect western damage",s => {
                bool green = RepairHighlight(s.Jpeg,p);
                // Green marks the selection even on an intact area. The amber
                // quote disappears once the game has no repair to offer here.
                clear = RepairSelected(s) && green && !Has(s,@"\brepair cost\b") &&
                    !Has(s,@"(?im)^\d+ carbonium\s*$");
                Log("repair-preview",new { p.X,p.Y,green,clear,observed = s.Text });
                return false;
            },true,MaintenanceHud);
            return clear;
        }

        private bool ConfirmArea(Point p, Point spot)
        {
            int clear = 0;
            for (int pass=0; pass<4; pass++)
            {
                clear = CheckRepairArea(p,spot) ? clear+1 : 0;
                if (clear >= 2) return true;
            }
            return false;
        }

        private bool MaintainBase(Screen view)
        {
            if (!followMissions || !File.Exists(WorkRecord("route")) || !File.Exists(WorkRecord("wall-29")) ||
                File.Exists(WorkRecord("maintenance-done"))) return false;
            if (!MaintenanceHud(view))
            {
                if (!Has(view,@"\b(ironium factory|canoptrix nest)\b") || !ConstructionBar(view)) return false;
                Log("unclear","Recheck both objectives before leaving the damaged wall");
                return true;
            }
            var plan = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(WorkRecord("route")));
            int total = Number(plan,"total");
            var origin = new Point(Number(plan,"x"),Number(plan,"y"));
            if (total != 30 || origin.X < 240 || origin.X > 315 || origin.Y < 278 || origin.Y > 330 ||
                !bindings.ContainsKey(82) || bindings[82] != "repair" || !RepairReference())
                throw new InvalidOperationException("Recheck repair tool and prior wall plan");
            var a = Computer.ClientArea(window);
            var active = ReadNow();
            if (!MaintenanceHud(active) || a.Width*9 != a.Height*16) throw new InvalidOperationException("Check defence view");
            if (Has(view,@"\bbasic wall\b") && Has(active,@"\bbasic wall\b"))
            {
                MapKey("r",110,"Inspect building repair tool after the wave");
                active = ReadNow();
                Log("repair-tool",active.Text);
            }
            if (!MaintenanceHud(active) || !RepairSelected(active)) throw new InvalidOperationException("Inspect repair controls");
            foreach (int index in new[] { 4,10,0,21,26 })
            {
                var cell = WallCell(index,total);
                Point p = ProjectCell(origin,cell);
                p.Y = Math.Min(460,p.Y);
                var spot = new Point(p.X*a.Width/1152,p.Y*a.Width/1152);
                string record = WorkRecord("repair-wall-" + index);
                if (File.Exists(record+".confirmed")) continue;
                if (File.Exists(record))
                {
                    var existing = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(record));
                    if (Number(existing,"index") != index || Number(existing,"X") != p.X || Number(existing,"Y") != p.Y ||
                        !ConfirmArea(p,spot))
                        throw new InvalidOperationException("Review previous repair before another order");
                    File.WriteAllText(record+".confirmed",run,Utf8);
                    Learn("Western defence","check the repair overlay for walls and ruins",
                        "no further repair quote at previously ordered wall group " + index,true);
                    continue;
                }
                int cost = -1, before = -1;
                var after = HoverBuild(spot,"Repair damaged wall",s => {
                    int price = RepairQuote(s);
                    bool green = RepairHighlight(s.Jpeg,p);
                    Log("repair-offer",new { index,price,green,observed = s.Text });
                    if (!green || price < 1 || (cost > 0 && cost != price)) return false;
                    cost = price;
                    before = BaseStock(s);
                    return true;
                },true,MaintenanceHud,() => File.WriteAllText(record,json.Serialize(new { run,index,before,cost,p.X,p.Y }),Utf8));
                if (after == null)
                {
                    if (cost > 0 || !ConfirmArea(p,spot))
                        throw new InvalidOperationException("Unclear repair area or price");
                    continue;
                }
                int stock = BaseStock(after);
                Log("wall-repair",new { index,cost,before,stock });
                if (!MaintenanceHud(after) || stock < before-cost-1 || stock > before-cost+4)
                    throw new InvalidOperationException("Check the repair payment");
                for (int wait = 0; wait < 12; wait++) { Guard(true); Thread.Sleep(500); }
                if (!ConfirmArea(p,spot))
                    throw new InvalidOperationException("Recheck repair progress");
                File.WriteAllText(record+".confirmed",run,Utf8);
                Learn("Western defence","check the repair overlay for walls and ruins",
                    "repair quote " + cost + " Carbonium cleared at wall group " + index,true);
            }
            File.WriteAllText(WorkRecord("maintenance-done"),run,Utf8);
            missionCheckpoint = true;
            return true;
        }

        private void AssessWalls(Screen view)
        {
            var a = Computer.ClientArea(window);
            var unstarted = WorkRecord("west");
            var marked = HighlightedBuilding(view.Jpeg);
            if (!WallTask(view)) throw new InvalidOperationException("Recheck western wall objective");
            var slots = new List<int> { 424, 449, 474, 398, 500 };
            if (marked.HasValue && marked.Value.X < 530) slots.Insert(0, marked.Value.X);
            Screen active = null;
            foreach (int slot in slots.Distinct())
            {
                var button = new Point(slot * a.Width / 1152, a.Height - 73 * a.Width / 1152);
                active = HoverBuild(button, "Wall icon", WallPrice, true, WallTask);
                if (active != null) break;
            }
            if (active == null) throw new InvalidOperationException("Check wall toolbar and cost");
            if (!WallPrice(active)) throw new InvalidOperationException("Check selected wall price");
            if (!File.Exists(unstarted) && Bound("a") && WallPrice(ReadNow()))
            {
                File.WriteAllText(unstarted, run, Utf8);
                MapKey("a", 810, "Inspect western edge from inside the base");
                active = ReadNow();
                Log("layout", new { objective = "Western defence", observed = active.Text });
            }
            if (!WallPrice(active)) throw new InvalidOperationException("Recheck wall selection after moving");
            CalibrateWall(active);
        }

        // Reserve only what is required for the next verified milestone.
        // An Ironium award is never counted until the HUD shows it.
        private static int StockTarget(int done, int milestone, int iron, int cores, int total, int extra)
        {
            int left = milestone - done;
            if (milestone <= 0 || done < 0 || total < 0 || extra < 0) return 0;
            if (left > 0) return iron >= left * 20 && cores >= left ? left * 50 : 0;
            return total + extra;
        }

        private bool WaitForIncome(Screen current, Requirements capacity, int towers, int walls)
        {
            if (!followMissions || towerGrant == null || !Preparing(current) ||
                !Has(current,@"\bincoming from the west\b")) return false;
            int done = TowerProgress(current);
            if (done >= towerGrant[0] && capacity.missingIronium > 0) return false;
            int extra = 0;
            if (capacity.extraPower > 0 && done >= towerGrant[0])
            {
                var supplies = Generators();
                var plant = supplies.SingleOrDefault(g => g.building == "carbonium_powerplant");
                var wire = supplies.SingleOrDefault(g => g.building == "energy_connector");
                if (plant == null || wire == null || plant.power < capacity.extraPower) return false;
                extra = plant.carbonium + wire.carbonium;
            }
            int target = StockTarget(done,towerGrant[0],capacity.ironium,capacity.availableCores,capacity.neededCarbonium,extra);
            int stock = BaseStock(current);
            if (target <= stock || target > 1850 || stock < 0) return false;
            int missing = 0, flat = 0, gains = 0;
            for (int pass = 0; pass < 100; pass++)
            {
                Guard(true);
                Log("income",new { stock, target, gains, flat, towers, walls });
                int wait = Math.Min(4000,Math.Max(900,(target-stock)*500));
                for (int i = 0; i < wait; i += 250) { Guard(true); Thread.Sleep(250); }
                var s = ReadNow();
                if (Defeat(s)) { ReviewDefeat(s); missionCheckpoint = true; return true; }
                if ((Unsafe(s) && !ConnectedDefence(s)) || Dropped(s) || Has(s,@"\b(under attack|enemy attack incoming|taking damage)\b"))
                    throw new InvalidOperationException("Defence interrupted while waiting for stock");
                if (!Preparing(s) || OutstandingFor(s,"sentinel") != towers || WallRemaining(s) != walls ||
                    BaseStock(s) < stock || BaseStock(s) > stock + 20)
                {
                    if (++missing >= 4) throw new InvalidOperationException("Recheck orders and income");
                    continue;
                }
                missing = 0;
                int next = BaseStock(s);
                if (next > stock) { flat = 0; gains++; }
                else if (++flat >= 4) throw new InvalidOperationException("Stock stalled. Check the power grid and factory");
                stock = next;
                if (stock >= target)
                {
                    Log("funded",new { target, stock, gains });
                    return true; // Re-read the tooltips and budget before spending.
                }
            }
            Log("stalled","Income observation limit reached");
            missionCheckpoint = true;
            return true;
        }

        private bool DefensePlan(Screen view)
        {
            if (!Preparing(view)) return false;
            if (wallOrigin.HasValue)
            {
                if (!WallOrder(view)) Log("unclear", "Recheck active wall tool and stock");
                return true;
            }
            if (WallPrice(view) && (File.Exists(WorkRecord("layout")) || File.Exists(WorkRecord("route"))) && OutstandingFor(view, "sentinel") == 0)
            {
                CalibrateWall(view);
                return true;
            }
            int towers = OutstandingFor(view, "sentinel"), walls = WallRemaining(view);
            if (towers < 0 || walls < 0 || towers + walls == 0)
            {
                if (++unclearCounts >= 6) throw new InvalidOperationException("Objective counters remain unreadable");
                Log("unclear", new { issue = "Recheck both building counts", observed = view.Text });
                Thread.Sleep(520);
                return true;
            }
            unclearCounts = 0;
            var check = ReadNow();
            if (!Preparing(check) || towers != OutstandingFor(check, "sentinel") || walls != WallRemaining(check)) return true;
            var costs = new Dictionary<string,int>();
            Dictionary<string,int> hub;
            using (var pack = ZipFile.OpenRead(Path.Combine(root, @"packs\00_win_data.zip")))
            {
                Accumulate(costs, CostFor(pack, "tower_basic"), towers);
                Accumulate(costs, CostFor(pack, "wall_small_straight_01"), walls);
                hub = CostFor(pack, "ai_hub");
            }
            string side = Regex.Match(view.Text, @"(?i)incoming from the (west|north|south|east)\b").Groups[1].Value;
            var inputs = new { side, towers, walls, costs, possibleHub = hub, stock = BaseStock(check) };
            Log("requirements", inputs);
            var observed = InspectDefense(check);
            if (observed == null)
            {
                var reread = ReadNow();
                if (Preparing(reread)) observed = InspectDefense(reread);
                if (observed == null) throw new InvalidOperationException("Tower tooltip unavailable. Do not rely solely on base definitions.");
            }
            Log("tower-cost", new { observed = observed.Text });
            var capacity = Prerequisites(observed, towers, costs, hub);
            if (capacity == null)
            {
                Log("unclear", "Rechecking prices and grid");
                var again = ReadNow();
                if (Preparing(again))
                {
                    observed = InspectDefense(again);
                    if (observed != null) capacity = Prerequisites(observed, towers, costs, hub);
                }
            }
            if (capacity == null) throw new InvalidOperationException("Live prices or grid readings incomplete. Recheck before spending.");
            if (towers != OutstandingFor(observed, "sentinel") || walls != WallRemaining(observed) ||
                Math.Abs(BaseStock(observed) - capacity.carbonium) > 5 || capacity.ironium != Ironium(observed))
            {
                Log("unclear", "Recheck live stocks and objectives against prices");
                return true;
            }
            if (towers > 0 && TowerProgress(observed) < 0)
            {
                Log("unclear", "Recheck tower label and progress");
                return true;
            }
            Log("capacity", capacity);
            File.WriteAllText(skillFile + ".requirements", json.Serialize(new { run, inputs, capacity }), Utf8);
            bool ready = StageAvailable(observed);
            if (!ready && WaitForIncome(observed,capacity,towers,walls)) return true;
            if (ready && capacity.availableCores >= towerGrant[0] - TowerProgress(observed) &&
                side.Equals("West", StringComparison.OrdinalIgnoreCase))
            {
                PreviewTower(observed);
                return true;
            }
            if (HubTask(observed) && capacity.missingIronium == 0 && capacity.missingCarbonium == 0 &&
                capacity.hubs == 1 && capacity.extraPower > 0)
            {
                ExpandGrid(observed, capacity);
                return true;
            }
            if (capacity.extraPower == 0 && capacity.missingIronium == 0 && capacity.missingCarbonium == 0 &&
                towerGrant != null && TowerProgress(observed) >= towerGrant[0] && side.Equals("West", StringComparison.OrdinalIgnoreCase))
            {
                if (HubTask(observed) && capacity.hubs == 1 && capacity.availableCores == 0)
                {
                    BuildHub(observed, 20 + 5 * towers);
                    return true;
                }
                if (towers > 0 && capacity.availableCores >= towers && !HubTask(observed))
                {
                    PreviewTower(observed);
                    return true;
                }
            }
            if (towers == 0 && walls > 0 && WallTask(observed) && capacity.missingCarbonium == 0)
            {
                AssessWalls(observed);
                return true;
            }
            var choices = NextChecks(capacity.missingIronium, capacity.missingCarbonium, capacity.extraPower, capacity.hubs);
            string next = choices[0];
            if (choices.Length > 1)
            {
                var schema = new { type = "object", properties = new {
                    next = new { type = "string", @enum = choices }
                }, required = new[] { "next" } };
                var draft = Ask("Offline game " + game + ". Choose one prerequisite check from the eligible list. " +
                    "Consider the actual deficits and prior outcomes. " + json.Serialize(capacity) +
                    " Choices " + json.Serialize(choices) + "\nPast observations:\n" + Recall(), null, schema);
                next = Field(draft, "next");
            }
            if (!choices.Contains(next)) throw new InvalidOperationException("Plan does not meet prerequisites");
            bool alreadyChecked = next == "survey Ironium" && Recall().Contains("Ironium Ore legend, deposit location unconfirmed");
            string evidence = EvidenceFor(next, alreadyChecked);
            var record = new { run, inputs, capacity, choices, next, evidence, status = "draft" };
            File.AppendAllText(skillFile + ".drafts", json.Serialize(record) + "\n", Utf8);
            Log("draft", record);
            GameNotes.Learn(game, "Defence plan correction. Disregard immediate construction advice. Check resource and grid deficits before issuing orders. Next check is " + next);
            if (next == "survey Ironium" && !alreadyChecked) SurveyIronium();
            if (alreadyChecked) Log("recall", evidence);
            Log("checkpoint", new { objective = next == "survey Ironium" ? "Locate an Ironium deposit" : next, side, towers, walls });
            missionCheckpoint = true;
            return true;
        }
    }
}
