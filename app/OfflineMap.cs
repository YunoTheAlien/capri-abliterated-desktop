using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // A map lesson is data. The model picks a deposit and purpose, never the input sequence.
    internal sealed partial class OfflineGame
    {
        private readonly Dictionary<string, Color> palette = new Dictionary<string, Color>();
        private string resource, reason, previousAxis;
        private int lastDistance, blocked, walks, exploring, zoomedOut, pans;
        // Where each deposit last showed on the map, so a patch that slid out
        // of view is walked toward again instead of ending the run, senpai.
        private readonly Dictionary<string, Point> seen = new Dictionary<string, Point>();
        private double speed = 0.06;
        private bool walking, checking, triedMap;

        private void LoadPalette()
        {
            string file = Path.Combine(root, @"data\base\prototypes\entity\resources.lua");
            if (!File.Exists(file)) return;
            foreach (Match m in Regex.Matches(File.ReadAllText(file),
                "name\\s*=\\s*\"(iron-ore|copper-ore|coal|stone)\"[^{}]{0,200}map_color\\s*=\\s*\\{([0-9., ]+)\\}"))
            {
                var rgb = m.Groups[2].Value.Split(',').Select(v => (int)Math.Round(255 * double.Parse(v, CultureInfo.InvariantCulture))).ToArray();
                if (rgb.Length == 3 && rgb.All(v => v >= 0 && v <= 255))
                    palette[m.Groups[1].Value.Replace('-', ' ')] = Color.FromArgb(rgb[0], rgb[1], rgb[2]);
            }
        }

        private Dictionary<string, Point> Deposits(Bitmap frame)
        {
            var clusters = palette.ToDictionary(p => p.Key, p => new List<Point>());
            var avatar = new List<Point>();
            int cx = frame.Width / 2, cy = frame.Height / 2;
            for (int y = frame.Height / 12; y < frame.Height * 11 / 12; y += 4)
            for (int x = frame.Width / 12; x < frame.Width * 5 / 6; x += 4)
            {
                if (y > frame.Height * 4 / 5 && Math.Abs(x - cx) < frame.Width / 7) continue;
                Color c = frame.GetPixel(x, y);
                if (Math.Abs(x - cx) < 70 && Math.Abs(y - cy) < 70 && c.R > 235 && c.G > 130 && c.G < 215 && c.B < 120)
                    avatar.Add(new Point(x, y));
                foreach (var color in palette)
                {
                    Color v = color.Value;
                    if (Math.Abs(c.R - v.R) + Math.Abs(c.G - v.G) + Math.Abs(c.B - v.B) < 16)
                        clusters[color.Key].Add(new Point(x, y));
                }
            }
            var found = new Dictionary<string, Point>();
            if (avatar.Count < 15) return found;
            int px = (int)avatar.Average(p => p.X), py = (int)avatar.Average(p => p.Y);
            foreach (var row in clusters)
            {
                // Pick the closest dense patch. Never steer toward an isolated matching icon.
                if (row.Value.Count < 40) continue;
                var cells = row.Value.GroupBy(p => new Point(p.X / 56, p.Y / 56)).Where(g => g.Count() >= 26)
                    .OrderBy(g => Math.Pow(g.Average(p => p.X) - px, 2) + Math.Pow(g.Average(p => p.Y) - py, 2)).ToList();
                if (cells.Count == 0) continue;
                var nearby = cells.Where(g => Math.Abs(g.Key.X - cells[0].Key.X) <= 1 && Math.Abs(g.Key.Y - cells[0].Key.Y) <= 1).SelectMany(g => g);
                found[row.Key] = new Point((int)nearby.Average(p => p.X) - px, (int)nearby.Average(p => p.Y) - py);
            }
            return found;
        }

        private Screen ReadNow()
        {
            using (var frame = Frame()) return Inspect(frame);
        }

        private bool MapOpen(Screen view)
        {
            return Has(view, @"\b(remote view|add ping|add tag)\b");
        }

        private bool World(Screen view)
        {
            return !Unsafe(view) && !Defeat(view) && !MapOpen(view) &&
                !Has(view, @"\b(inventory|character|welcome to|technologies|equipment|cutscene)\b|(?m:^\d+ crafting\s*$)") &&
                Has(view, @"\b(press .? ?to start|start a new|new research|steam power)\b");
        }

        private void MapKey(string key, int duration, string purpose)
        {
            Log("attempt", new { action = "key", target = key, ms = duration, objective = purpose });
            Input(null, null, key, duration);
            Thread.Sleep(410);
        }

        private bool ConfirmMap(bool open)
        {
            for (int sample = 0; sample < 2; sample++)
            {
                Screen read = null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    read = ReadNow();
                    if (Defeat(read) || (read.Items.Count > 0 && Unsafe(read))) return false;
                    if (open ? MapOpen(read) : World(read)) break;
                    Log("unclear", read.Text);
                    Thread.Sleep(150);
                }
                if (open ? !MapOpen(read) : !World(read)) return false;
                Thread.Sleep(100);
            }
            return true;
        }

        private bool Navigate(Screen view, Bitmap frame)
        {
            if (!walking && !checking && !MapOpen(view))
            {
                if (triedMap || !World(view) || !Regex.IsMatch(goal, @"\b(ore|fuel|mine|resource)\b", RegexOptions.IgnoreCase)) return false;
                triedMap = true;
                if (!ConfirmMap(false)) throw new InvalidOperationException("Cannot verify world");
                MapKey("tab", 100, "Survey visible resource deposits");
                if (!ConfirmMap(true)) throw new InvalidOperationException("Cannot verify remote map");
                return true;
            }
            if (view.Items.Count > 0 && Unsafe(view)) throw new InvalidOperationException("Unclear map context");
            if (walking)
            {
                walking = false;
                if (!ConfirmMap(false)) throw new InvalidOperationException("Lost world view before walking");
                foreach (var leg in legs) MapKey(leg.Key, leg.Value, "Route leg toward " + resource);
                checking = true;
                return true;
            }
            if (checking)
            {
                checking = false;
                if (!ConfirmMap(false)) throw new InvalidOperationException("Unexpected screen after moving");
                MapKey("tab", 100, "Measure distance to " + resource);
                if (!ConfirmMap(true)) throw new InvalidOperationException("Cannot verify remote map");
                return true;
            }
            var targets = Deposits(frame);
            Log("survey", targets.ToDictionary(p => p.Key, p => new[] { p.Value.X, p.Value.Y }));
            if (zoomedOut == 0) foreach (var spot in targets) seen[spot.Key] = spot.Value;
            if (targets.Count == 0 && (resource == null || zoomedOut >= 3 && pans >= 4)) throw new InvalidOperationException("No reliable resource patch or player marker");
            if (resource == null) NextResource(targets);
            if (resource == null)
            {
                if (!ConfirmMap(true)) throw new InvalidOperationException("Lost map");
                MapKey("tab", 100, "Check gathered resources");
                auditInventory = true;
                return true;
            }
            Point offset;
            bool stale = !targets.TryGetValue(resource, out offset) || zoomedOut > 0;
            if (!targets.ContainsKey(resource))
            {
                // Out of sight: scroll the map out first, then pan it each way
                // and back, and only then trust where it was last seen, senpai.
                if (zoomedOut < 3)
                {
                    MapWheel(-1, "Scroll the map out to find " + resource);
                    zoomedOut++;
                    return true;
                }
                string way = pans < 4 ? new[] { "d", "s", "a", "w" }[pans] : null;
                if (way != null)
                {
                    pans++;
                    MapKey(way, 700, "Pan the map to look for " + resource);
                    bool there;
                    using (var panned = Frame()) there = DepositShown(panned, resource);
                    MapKey(Opposite(way), 700, "Pan the map back");
                    Log("map-pan", new { resource, way, there });
                    if (!there) return true;
                    offset = new Point(way == "d" ? 600 : way == "a" ? -600 : 0, way == "s" ? 600 : way == "w" ? -600 : 0);
                }
                else if (!seen.TryGetValue(resource, out offset) || ++exploring > 6) throw new InvalidOperationException("Resource left reliable view");
                Log("explore", new { resource, toward = new[] { offset.X, offset.Y }, exploring, zoomedOut });
                lastDistance = 0;
            }
            else { exploring = 0; pans = 0; }
            if (zoomedOut > 0)
            {
                MapWheel(zoomedOut, "Scroll the map back in");
                zoomedOut = 0;
            }
            int distance = (int)Math.Round(Math.Sqrt(offset.X * offset.X + offset.Y * offset.Y));
            // Speed comes from how far the target moved on the map over the
            // whole last route, so long legs can be timed in one go, senpai.
            if (lastDistance > 0 && !stale && stride > 0)
            {
                int moved = Math.Abs(lastOffset.X - offset.X) + Math.Abs(lastOffset.Y - offset.Y);
                Log("distance", new { resource, lastDistance, distance, moved, stride });
                if (moved > 10)
                {
                    blocked = 0;
                    speed = Math.Min(0.35, Math.Max(0.025, moved * 1.0 / stride));
                }
                else if (++blocked >= 3) throw new InvalidOperationException("Route blocked or map scale changed");
            }
            lastDistance = stale ? 0 : distance;
            lastOffset = offset;
            legs.Clear();
            if (stale)
            {
                bool wide = Math.Abs(offset.X) > Math.Abs(offset.Y);
                legs.Add(new KeyValuePair<string, int>(wide ? (offset.X > 0 ? "d" : "a") : (offset.Y > 0 ? "s" : "w"), 4000));
            }
            else
            {
                var sides = new List<KeyValuePair<string, int>>();
                int cap = walks == 0 ? 2500 : 9000;
                if (Math.Abs(offset.X) > 20) sides.Add(new KeyValuePair<string, int>(offset.X > 0 ? "d" : "a", Math.Max(140, Math.Min(cap, (int)(Math.Abs(offset.X) * 0.9 / speed)))));
                if (Math.Abs(offset.Y) > 20) sides.Add(new KeyValuePair<string, int>(offset.Y > 0 ? "s" : "w", Math.Max(140, Math.Min(cap, (int)(Math.Abs(offset.Y) * 0.9 / speed)))));
                sides.Sort((a, b) => b.Value.CompareTo(a.Value));
                if (blocked == 1) sides.Reverse();
                legs.AddRange(sides);
            }
            stride = legs.Sum(l => l.Value);
            previousAxis = legs.Count > 0 ? legs[0].Key : previousAxis;
            Log("route", new { resource, toward = new[] { offset.X, offset.Y }, legs = legs.Select(l => l.Key + " " + l.Value + "ms"), speed });
            if (!ConfirmMap(true)) throw new InvalidOperationException("Lost remote map");
            MapKey("tab", 100, "Return to character for " + resource);
            if (!ConfirmMap(false)) throw new InvalidOperationException("Could not verify world after closing map");
            if (!stale && distance <= 65)
            {
                Log("arrived", new { resource, distance });
                prospect = true;
            }
            else if (++walks > 18) throw new InvalidOperationException("Route budget exhausted");
            else walking = true;
            return true;
        }

        private static string Opposite(string way)
        {
            return way == "d" ? "a" : way == "a" ? "d" : way == "s" ? "w" : "s";
        }

        // Whether a dense patch of this deposit shows anywhere on the map.
        private bool DepositShown(Bitmap frame, string resource)
        {
            Color v;
            if (!palette.TryGetValue(resource, out v)) return false;
            var cells = new Dictionary<Point, int>();
            for (int y = frame.Height / 12; y < frame.Height * 11 / 12; y += 4)
            for (int x = frame.Width / 12; x < frame.Width * 5 / 6; x += 4)
            {
                Color c = frame.GetPixel(x, y);
                if (Math.Abs(c.R - v.R) + Math.Abs(c.G - v.G) + Math.Abs(c.B - v.B) >= 16) continue;
                var cell = new Point(x / 56, y / 56);
                int n;
                cells.TryGetValue(cell, out n);
                cells[cell] = n + 1;
            }
            return cells.Values.Any(n => n >= 26);
        }

        // Mouse wheel over the middle of the game, out (negative) or in.
        private void MapWheel(int notches, string purpose)
        {
            Guard(true);
            foreach (int vk in new[] { 1, 2, 16, 17, 18, 91, 92 })
                if (GetAsyncKeyState(vk) < 0) throw new InvalidOperationException("User input active");
            var r = Computer.ClientArea(window);
            var centre = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            Log("attempt", new { action = "scroll", notches, objective = purpose });
            using (InControl.Hold())
            {
                System.Windows.Forms.Cursor.Position = centre;
                Thread.Sleep(60);
                if (Computer.WindowAt(centre) != window) throw new InvalidOperationException("Game not under the cursor");
                for (int i = 0; i < Math.Abs(notches); i++) { Computer.SendMouse(0x0800, Math.Sign(notches) * 120); Thread.Sleep(90); }
            }
            Thread.Sleep(400);
        }

        private int stride;
        private Point lastOffset;
        private readonly List<KeyValuePair<string, int>> legs = new List<KeyValuePair<string, int>>();
        private bool prospect;

        private sealed class Gather
        {
            public string resource { get; set; }
            public int quantity { get; set; }
            public string purpose { get; set; }
        }

        private string routeFile, evidenceFile;
        private Gather[] route;
        private readonly Dictionary<string, int> mined = new Dictionary<string, int>();

        private void NextResource(Dictionary<string, Point> targets)
        {
            if (route == null)
            {
                routeFile = skillFile + ".gather.json";
                evidenceFile = routeFile + "." + process.StartTime.ToUniversalTime().Ticks + ".progress";
                if (File.Exists(routeFile))
                {
                    route = json.Deserialize<Gather[]>(File.ReadAllText(routeFile));
                    Log("recall", route);
                }
                else
                {
                    var item = new { type = "object", properties = new {
                        resource = new { type = "string", @enum = targets.Keys.ToArray() },
                        quantity = new { type = "integer", minimum = 1, maximum = 8 },
                        purpose = new { type = "string" } },
                        required = new[] { "resource", "quantity", "purpose" } };
                    var schema = new { type = "object", properties = new { steps = new {
                        type = "array", items = item, minItems = 1, maxItems = 3 } }, required = new[] { "steps" } };
                    var plan = Ask("Write a reusable gather blueprint for this game. Goal: " + goal +
                        "\nThe next objective is smelting the first iron plates in the starting furnace. Include the ore and fuel. " +
                        "Choose distinct resources from the survey in the order to mine them, each with a small useful quantity (1 to 8 units) and brief purpose. " +
                        "Do not include unrelated resources. Visible map deposits: " + json.Serialize(targets.Keys.ToArray()) +
                        ". Prior trials: " + Recall(), null, schema);
                    route = json.Deserialize<Gather[]>(json.Serialize(plan["steps"]));
                }
                if (route == null || route.Length < 1 || route.Length > 3 || route.Any(step => step == null || step.resource == null ||
                    !palette.ContainsKey(step.resource) || step.quantity < 1 || step.quantity > 8 || string.IsNullOrWhiteSpace(step.purpose)) ||
                    route.Select(s => s.resource).Distinct().Count() != route.Length)
                    throw new InvalidDataException("Invalid gather skill");
                if (!File.Exists(routeFile))
                {
                    File.WriteAllText(routeFile, json.Serialize(route), Utf8);
                    Log("blueprint", route);
                    GameNotes.Learn(game, "Gather draft. " + string.Join(" then ", route.Select(s => s.quantity + " " + s.resource + " for " + Short(s.purpose, 100))));
                }
                if (File.Exists(evidenceFile))
                    foreach (var row in File.ReadLines(evidenceFile))
                    {
                        var parts = row.Split('|');
                        int delta;
                        if (parts.Length == 2 && palette.ContainsKey(parts[0]) && int.TryParse(parts[1], out delta) && delta > 0 && delta <= 12)
                            mined[parts[0]] = Total(parts[0]) + delta;
                    }
            }
            var next = route.Where(s => Total(s.resource) < s.quantity).OrderBy(s => targets.ContainsKey(s.resource) ? 0 : 1).FirstOrDefault();
            resource = next == null ? null : next.resource;
            reason = next == null ? "" : Short(next.purpose, 160);
            Log("objective", new { resource, reason, mined });
        }

        private int Total(string name)
        {
            int amount;
            return mined.TryGetValue(name, out amount) ? amount : 0;
        }

        private static int ReadAmount(string text)
        {
            Match value = Regex.Match(text, @"(?im)\bamount[ \t]*[:.][ \t]*(\d{1,3}(?:[ ,\u00a0\u202f]\d{3}){1,2}|\d{1,8})[ \t]*\r?$");
            int amount;
            return value.Success && int.TryParse(Regex.Replace(value.Groups[1].Value, @"\D", ""), out amount) ? amount : -1;
        }

        private int Amount(Point p, Size size)
        {
            Guard(true);
            var area = Computer.ClientArea(window);
            Point pos = new Point(area.X + p.X, area.Y + p.Y);
            if (area.Size != size || !area.Contains(pos) || Computer.WindowAt(pos) != window || Computer.TheirButton()) throw new InvalidOperationException("Probe blocked");
            try
            {
                Log("probe", new { x = p.X, y = p.Y, resource });
                Computer.ReflexBorrow(pos);
                Thread.Sleep(260);
                int prior = -1;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    Screen hover = ReadNow();
                    bool match = World(hover) && hover.Items.Any(i => i.Box.Left > size.Width * 0.75 && Label(i) == resource);
                    int amount = ReadAmount(hover.Text);
                    Log("tooltip", new { resource, match, observed = hover.Text });
                    if (!match || amount < 0) return -1;
                    if (amount == prior) return amount;
                    prior = amount;
                }
                return -1;
            }
            finally { Computer.GiveBack(); }
        }

        private int retries;

        private int MiningTime(string name)
        {
            string path = skillFile + ".timings";
            int duration = 2400;
            if (File.Exists(path)) foreach (string row in File.ReadLines(path))
            {
                string[] fields = row.Split('|');
                int learned;
                if (fields.Length == 2 && fields[0] == name && int.TryParse(fields[1], out learned) && learned >= 1200 && learned <= 5000)
                    duration = learned;
            }
            return duration;
        }

        private bool auditInventory, audited;
        private bool Probe(Bitmap frame, Screen view)
        {
            if (auditInventory)
            {
                if (!ConfirmMap(false)) throw new InvalidOperationException("No world before inventory");
                MapKey("e", 100, "Inspect inventory after gathering");
                var inventory = ReadNow();
                if (Unsafe(inventory) || !Has(inventory, @"\b(character|crafting|inventory)\b")) throw new InvalidOperationException("Inventory unconfirmed");
                Log("inventory", new { mined, observed = inventory.Text });
                auditInventory = false;
                audited = true;
                return true;
            }
            if (!prospect) return false;
            prospect = false;
            if (!ConfirmMap(false)) throw new InvalidOperationException("Unexpected screen at resource");
            var probes = new List<Point>();
            for (int r = 1; r <= 2; r++)
                foreach (var direction in new[] { new Point(0, 1), new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(-1, 1), new Point(1, -1) })
                    probes.Add(new Point(frame.Width / 2 + r * direction.X * 80, frame.Height / 2 + r * direction.Y * 80));
            foreach (Point p in probes)
            {
                int before = Amount(p, frame.Size);
                if (before < 1) continue;
                if (!ConfirmMap(false)) throw new InvalidOperationException("Changed view before mining");
                int remaining = route.First(s => s.resource == resource).quantity - Total(resource);
                int duration = Math.Min(5200, remaining * MiningTime(resource));
                Log("attempt", new { action = "hold", target = "right " + p, ms = duration, objective = "Mine " + resource });
                Input("right", p, null, duration);
                Thread.Sleep(160);
                int after = Amount(p, frame.Size);
                int delta = before - after;
                bool gain = after >= 0 && delta > 0 && delta <= 12;
                Log("harvest", new { resource, before, after, delta, gain });
                Learn(resource, "hold right over verified deposit", "deposit amount decreased", gain);
                if (after < 1 || delta < 0 || delta > 12) throw new InvalidOperationException("Cannot verify resource decrease");
                int learned = Math.Max(1200, Math.Min(5000, gain ? duration / delta + 100 : duration + 900));
                File.AppendAllText(skillFile + ".timings", resource + "|" + learned + "\n", Utf8);
                if (!gain)
                {
                    if (++retries > 1 || duration >= 5000) throw new InvalidOperationException("Mining stalled");
                    Log("issue", "Unchanged deposit. Check again with a longer hold.");
                    prospect = true;
                    return true;
                }
                retries = 0;
                File.AppendAllText(evidenceFile, resource + "|" + delta + "\n", Utf8);
                mined[resource] = Total(resource) + delta;
                prospect = delta < remaining;
                if (!prospect)
                {
                    Log("checkpoint", new { resource, mined, reason });
                    resource = null;
                    lastDistance = walks = blocked = 0;
                    auditInventory = route.All(s => Total(s.resource) >= s.quantity);
                    triedMap = auditInventory;
                }
                return true;
            }
            throw new InvalidOperationException("No matching tooltip within reach");
        }
    }
}
