using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        private readonly Dictionary<int, string> bindings = new Dictionary<int, string>();
        private string scout;
        private int explored, unchanged;
        private bool missionCheckpoint;
        private bool foundDeposit;
        private bool surveyed;
        private readonly HashSet<string> blockedHeadings = new HashSet<string>();
        private string lastWalk;
        private int moved;

        // Sample the scenery, omitting the fixed HUD, player, pointer and minimap.
        private static int Change(byte[] before, byte[] after)
        {
            using (var streamA = new MemoryStream(before))
            using (var streamB = new MemoryStream(after))
            using (var a = new Bitmap(streamA))
            using (var b = new Bitmap(streamB))
            {
                if (a.Size != b.Size) return 0;
                int changed = 0, total = 0;
                for (int x = a.Width / 8; x < a.Width * 4 / 5; x += 11)
                for (int y = a.Height / 4; y < a.Height * 3 / 4; y += 11)
                {
                    if (Math.Abs(x - a.Width / 2) < a.Width / 9) continue;
                    Color c = a.GetPixel(x, y), d = b.GetPixel(x, y);
                    if (Math.Abs(c.R - d.R) + Math.Abs(c.G - d.G) + Math.Abs(c.B - d.B) > 68) changed++;
                    total++;
                }
                return changed * 100 / Math.Max(1, total);
            }
        }

        private static string Reverse(string direction)
        {
            return direction == "w" ? "s" : direction == "s" ? "w" : direction == "a" ? "d" : direction == "d" ? "a" : "";
        }

        private void RecallBarriers()
        {
            if (!File.Exists(skillFile)) return;
            if (Recall().Contains("deposit reported, inspect before moving")) foundDeposit = true;
            else if (Recall().Contains("defeat") && Recall().Contains("deposit announcement")) RecallApproach(LastActions());
            var rows = File.ReadLines(skillFile).Reverse().Take(4).Select(s => json.Deserialize<Dictionary<string, object>>(s)).ToArray();
            if (rows.Length >= 2 && rows.All(r => Field(r, "cue") == "Gather Carbonium" && Field(r, "result").StartsWith("unconfirmed")))
            {
                string key = Field(rows[0], "action");
                if (rows.Count(r => Field(r, "action") == key) >= 2) blockedHeadings.Add(key);
            }
        }

        private void RestartPrologue()
        {
            if (game != "Riftbreaker" || !Regex.IsMatch(goal, @"(?i)\bprologue\b") || !File.Exists(skillFile))
                throw new InvalidOperationException("No Prologue trial to retry");
            string recent = LastActions();
            if (!(recent.Contains("Gather Carbonium") || recent.Contains("Follow verified mission beacon") && File.Exists(WorkRecord("layout"))) || !Recall().Contains("defeat"))
                throw new InvalidOperationException("No reviewed failed attempt");
            RestartReviewed(recent,null);
        }

        // This explicit story retry can only re-enter the attack/scout drill.
        // Never continue into Prologue orders or select a save.
        private void RestartScout()
        {
            var view=ReadNow();
            if (!DefeatMenu(view)) throw new InvalidOperationException("No campaign defeat menu");
            if (reviewedScout==null)
            {
                ReviewDefeat(view);
                reviewedScout=run;
            }
            string path=FileAt("defeat-"+reviewedScout+".jpg");
            if (!File.Exists(path)) throw new InvalidOperationException("Missing reviewed defeat");
            RestartReviewed(null,File.ReadAllBytes(path));
        }

        private static bool ScoutRestartScreen(Screen view)
        {
            return DefeatMenu(view) && !Has(view,@"\b(overwrite|delete|replace progress|sign in|server|multiplayer|co-op|purchase|yes|no|confirm)\b");
        }

        private void RestartReviewed(string recent,byte[] evidence)
        {
            var first = ReadNow();
            Thread.Sleep(320);
            var second = ReadNow();
            if (drill && (!ScoutRestartScreen(first) || !ScoutRestartScreen(second) ||
                Change(evidence,first.Jpeg)>8 || Change(evidence,second.Jpeg)>8))
                throw new InvalidOperationException("Reviewed defeat changed");
            var restart = first.Items.FirstOrDefault(i => Label(i) == "restart");
            if (!Defeat(first) || !Defeat(second) || !(Has(second, @"\bmain menu\b") || DefeatMenu(second)) || restart == null ||
                Has(second, @"\b(overwrite|delete|sign in|server|multiplayer|purchase)\b") ||
                !second.Items.Any(i => Label(i) == "restart" && i.Box.IntersectsWith(restart.Box)))
                throw new InvalidOperationException("No confirmed restart button");
            if (!drill) RecallApproach(recent);
            RestartButton(restart);
        }

        private static string LearnedSearch(IEnumerable<string> rows)
        {
            var reader = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 4096 };
            foreach (string row in rows.Reverse().Take(160))
            {
                if (row.Length > 4096 || string.IsNullOrWhiteSpace(row)) continue;
                var trial = reader.Deserialize<Dictionary<string,object>>(row);
                if (Field(trial,"cue") != "Gather Carbonium" || Field(trial,"result") != "seen twice" ||
                    Field(trial,"marker") != "deposit reported, inspect before moving") continue;
                var match = Regex.Match(Field(trial,"action"), @"\Aexplore ([wasd])\z");
                if (match.Success) return match.Groups[1].Value;
            }
            return "";
        }

        private void RecallApproach(string recent)
        {
            string heading = LearnedSearch(File.ReadLines(skillFile));
            if (heading.Length == 1 && Bound(heading))
            {
                scout = heading;
                Log("recall", "Trial heading " + heading + " from a verified deposit announcement. Recheck terrain.");
                return;
            }
            foreach (string row in recent.Split('\n'))
            {
                var direction = Regex.Match(row, @"\bkey ([wasd]) \d+ms Gather Carbonium");
                if (direction.Success) heading = direction.Groups[1].Value;
                if (Regex.IsMatch(row, @"(?i)observed .*carbonium deposit") && Bound(heading))
                {
                    scout = heading;
                    Log("recall", "Try the heading that reached the deposit. Stop on discovery.");
                    break;
                }
            }
        }

        private void RestartButton(ReadWord restart)
        {
            Log("attempt", new { action = "label", target = "restart", objective = drill ? "Restart reviewed offline campaign" : "Retry the reviewed Prologue" });
            Point local = new Point(restart.Box.Left + restart.Box.Width / 2, restart.Box.Top + restart.Box.Height / 2);
            var area = Computer.ClientArea(window);
            Point screen = new Point(local.X + area.Left, local.Y + area.Top);
            Guard(true);
            if (!area.Contains(screen) || Computer.WindowAt(screen) != window || Computer.TheirButton()) throw new InvalidOperationException("Restart covered");
            try
            {
                Computer.ReflexBorrow(screen);
                Thread.Sleep(380);
                var hover = ReadNow();
                Log("restart-hover", new { x = local.X, y = local.Y, observed = hover.Text });
                if (!Defeat(hover) || drill && !ScoutRestartScreen(hover) || !hover.Items.Any(i => Label(i) == "restart" && i.Box.IntersectsWith(restart.Box)))
                    throw new InvalidOperationException("Restart target changed");
                File.WriteAllBytes(FileAt("restart-hover.jpg"), hover.Jpeg);
                Input("left", local, null, 180, false, true);
                Thread.Sleep(320);
            }
            finally { Computer.GiveBack(); }
            for (int i = 0; i < 105; i++)
            {
                Thread.Sleep(1100);
                Guard(true);
                var view = ReadNow();
                if (drill && FightView(view,Landing) && FightView(ReadNow(),Landing))
                {
                    Log("resumed","New landing for combat and exploration only");
                    return;
                }
                if (!drill && Mission(view) && Mission(ReadNow()))
                {
                    File.WriteAllText(TrialFile(),run,Utf8);
                    attemptId = run;
                    foundDeposit = false;
                    blockedHeadings.Clear();
                    Log("resumed", "Prologue mission HUD");
                    return;
                }
                if (Has(view, @"\b(overwrite|confirm|delete|replace progress|sign in|multiplayer|purchase|yes|no)\b") ||
                    i > 5 && (Defeat(view) || Menu(view))) { Log("issue", view.Text); throw new InvalidOperationException("Unexpected restart screen"); }
                if (i % 8 == 0) Log("loading", "Waiting for mission");
            }
            throw new InvalidOperationException("Mission HUD unavailable");
        }

        private void ReadControls()
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                @"The Riftbreaker\user_config\mechActionMapv2.am");
            if (!File.Exists(file)) return;
            foreach (string pair in Regex.Split(File.ReadAllText(file), "Pair_int_Vector_KeyActionInfo").Skip(1))
            {
                var number = Regex.Match(pair, "key \"(\\d+)\"");
                var names = Regex.Matches(pair, "action_name \"(_move_left_right_key|_move_forward_backward_key|interact|enter_build_mode|rift_map|repair|left_slot|right_slot|_skill_action_1|_skill_action_2)\"")
                    .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
                int key;
                if (int.TryParse(number.Groups[1].Value, out key) && names.Length > 0) bindings[key] = string.Join(",", names);
            }
            RecallBarriers();
            Log("bindings", bindings.Select(k => k.Key + " " + k.Value).ToArray());
        }

        private static bool WeaponCounter(ReadWord word, Size size, int hudHeight)
        {
            return word.Box.Left >= size.Width * 39 / 1152 && word.Box.Right <= size.Width * 161 / 1152 &&
                word.Box.Top >= size.Height - hudHeight * 76 / 648 && word.Box.Bottom <= size.Height - hudHeight * 47 / 648 &&
                ValidMagazine(Label(word));
        }

        private void ReadMission(Bitmap frame, List<ReadWord> items)
        {
            // The mission text floats over moving foliage. Separate its white strokes before OCR.
            int hudHeight = Math.Min(frame.Height,(int)Math.Round(frame.Width * 648.0 / 1152));
            var objectives = new Rectangle(0, 0, frame.Width * 34 / 100, hudHeight / 7);
            using (var hud = frame.Clone(objectives, frame.PixelFormat))
            {
                for (int y = 0; y < hud.Height; y++)
                for (int x = 0; x < hud.Width; x++)
                {
                    Color c = hud.GetPixel(x, y);
                    hud.SetPixel(x, y, Math.Min(c.R, Math.Min(c.G, c.B)) > 165 ? Color.Black : Color.White);
                }
                foreach (var word in Ocr.Phrases(hud, 2, 1000))
                    if (!items.Any(i => i.Box.IntersectsWith(word.Box) && Label(i) == Label(word))) items.Add(word);
                // Bright ground can split one objective across several out-of-order phrases.
                // Re-read just the four mission rows, preserving their physical order.
                if (items.Any(i => i.Text.Contains("1850") || Regex.IsMatch(Label(i), @"\b(sentinel|attack incoming)\b")))
                {
                    foreach (int centre in new[] { 15, 36, 50, 64, 80 })
                    {
                        int top = (centre - 6) * hudHeight / 648;
                        int bottom = (centre + 6) * hudHeight / 648;
                        var line = new Rectangle(frame.Width * 28 / 1152, top, frame.Width * 308 / 1152, bottom - top);
                        if (line.Bottom > hud.Height) continue;
                        if (centre == 36 || centre == 50 || centre == 64)
                        {
                            // A second pass isolates white text over bright ground. Keep
                            // conflicting counts so OutstandingFor refuses the order.
                            using (var white = frame.Clone(line, frame.PixelFormat))
                            {
                                for (int y = 0; y < white.Height; y++)
                                for (int x = 0; x < white.Width; x++)
                                {
                                    var c = white.GetPixel(x, y);
                                    white.SetPixel(x, y, Math.Min(c.R, Math.Min(c.G, c.B)) > 207 ? Color.Black : Color.White);
                                }
                                string text = string.Join(" ", Ocr.Phrases(white, 3, 960).OrderBy(i => i.Box.Left).Select(i => i.Text));
                                if ((Outstanding(text) >= 0 || Regex.IsMatch(text,Wiring,RegexOptions.IgnoreCase)) &&
                                    !items.Any(i => i.Text == text))
                                    items.Add(new ReadWord { Box = line, Text = text });
                            }
                        }
                        using (var row = hud.Clone(line, hud.PixelFormat))
                        {
                            var words = Ocr.Phrases(row, 2, 650).OrderBy(i => i.Box.Left).ToList();
                            string label = string.Join(" ", words.Select(i => i.Text));
                            if (Regex.IsMatch(label, @"(?i)\b(build at least|prepare for an attack|build an a[i1] hub|connect a[li1]{2}\.?\s+buildings using energy connector[se]|supply your base with energy)\b") &&
                                !items.Any(i => i.Text == label)) items.Add(new ReadWord { Box = line, Text = label });
                        }
                    }
                }
            }
            if (drill || mode == "look" || items.Any(i => i.Text.Contains("1850")))
            {
                var controls = new Rectangle(0, frame.Height - hudHeight * 148 / 648, frame.Width * 330 / 1152, hudHeight * 148 / 648);
                using (var hud = frame.Clone(controls, frame.PixelFormat))
                foreach (var word in Ocr.Phrases(hud, 2, 650))
                {
                    word.Box.Offset(controls.Location);
                    // Only the two magazine windows count. Resource and
                    // objective fractions elsewhere have different meanings.
                    if (WeaponCounter(word,frame.Size,hudHeight))
                        items.Add(new ReadWord { Box = word.Box, Text = "Magazine " + Label(word) });
                    if (Regex.IsMatch(Label(word), @"\b(lshift|240\s*/\s*240|16\s*/\s*sec)\b") &&
                        !items.Any(i => Label(i) == Label(word))) items.Add(word);
                }
            }
            if (drill || items.Any(i => i.Text.Contains("1850") || Label(i).Contains("connector") || Label(i).Contains("supply your")))
            {
                // The controls crop can miss a partially loaded magazine while
                // the full-frame pass reads it clearly. Both must be in the HUD.
                if (!items.Any(i => i.Text.StartsWith("Magazine ",StringComparison.Ordinal)))
                {
                    var magazine = items.FirstOrDefault(w => WeaponCounter(w,frame.Size,hudHeight));
                    if (magazine != null) items.Add(new ReadWord { Box = magazine.Box, Text = "Magazine " + Label(magazine) });
                }
                // Read the left build panel in isolation. Keep label-price adjacency intact.
                if (items.Any(i => Regex.IsMatch(Label(i), @"\b(tower stats|tower range|sentinel tower|additional storage|energy projectiles|attack incoming|ironium factory|canoptrix nest)\b")))
                {
                    var panel = new Rectangle(0, frame.Height * 46 / 100, frame.Width * 175 / 1000, frame.Height * 54 / 100);
                    using (var hud = frame.Clone(panel, frame.PixelFormat))
                    foreach (var word in Ocr.Phrases(hud, 2, 1000))
                    {
                        word.Box.Offset(panel.Location);
                        items.Add(word);
                    }
                }
                var coresBox = new Rectangle(frame.Width * 934 / 1000, 0, frame.Width * 42 / 1000, hudHeight * 38 / 1000);
                using (var hud = frame.Clone(coresBox, frame.PixelFormat))
                foreach (var word in Ocr.Phrases(hud, 3, 1000))
                {
                    var value = Regex.Match(word.Text, @"\b(\d{1,2})\s*/\s*(\d{1,2})\b");
                    if (!value.Success) continue;
                    word.Box.Offset(coresBox.Location);
                    items.Add(new ReadWord { Box = word.Box, Text = "Available cores " + value.Groups[1].Value + "/" + value.Groups[2].Value });
                    break;
                }
                var ironBox = new Rectangle(frame.Width * 9 / 10, hudHeight * 103 / 1000, frame.Width / 10, hudHeight * 31 / 1000);
                using (var hud = frame.Clone(ironBox, frame.PixelFormat))
                foreach (var word in Ocr.Phrases(hud, 2, 1000))
                {
                    var value = Regex.Match(word.Text, @"\b(\d{1,4})\s*/\s*1850\b");
                    if (!value.Success) continue;
                    word.Box.Offset(ironBox.Location);
                    items.Add(new ReadWord { Box = word.Box, Text = "Ironium stock " + value.Groups[1].Value + "/1850" });
                    break;
                }
                // In bright scenes, full-frame OCR can skip the first resource or the entire price panel.
                foreach (var box in new[] {
                    new Rectangle(frame.Width * 9 / 10, hudHeight * 67 / 1000, frame.Width / 10, hudHeight * 37 / 1000),
                    new Rectangle(0, frame.Height * 70 / 100, frame.Width * 19 / 100, frame.Height * 30 / 100) })
                using (var hud = frame.Clone(box, frame.PixelFormat))
                foreach (var word in Ocr.Phrases(hud, 2, 1000))
                {
                    word.Box.Offset(box.Location);
                    if (box.X != 0 && Regex.IsMatch(word.Text, @"\b\d+\s*/\s*1850\b")) items.Insert(0, word);
                    else if (!items.Any(i => i.Box.IntersectsWith(word.Box) && Label(i) == Label(word))) items.Add(word);
                }
            }
            foreach (var box in new[] {
                new Rectangle(0, 0, frame.Width * 39 / 100, frame.Height / 4),
                new Rectangle(frame.Width * 4 / 5, 0, frame.Width - frame.Width * 4 / 5, frame.Height / 6),
                new Rectangle(frame.Width / 4, frame.Height * 3 / 10, frame.Width / 2, frame.Height * 4 / 10) })
            using (var region = frame.Clone(box, frame.PixelFormat))
                foreach (var word in Ocr.Phrases(region, 2, 1000))
                {
                    word.Box.Offset(box.Location);
                    if (!items.Any(i => i.Box.IntersectsWith(word.Box) && Label(i) == Label(word))) items.Add(word);
                }
            if (drill || mode == "look") ReadLoadout(frame,items,hudHeight);
        }

        private static int Carbonium(Screen s)
        {
            Match value = Regex.Match(string.Join("\n", s.Items.OrderBy(i => i.Box.Top).Select(i => i.Text)), @"\b(\d{1,4})\s*/\s*1800\b");
            return value.Success ? int.Parse(value.Groups[1].Value) : -1;
        }

        private static bool Mission(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && !Dropped(s) && Has(s, @"\b(set up a base|gather carbonium|gather\b.{0,15}200|build a headquarters)\b") &&
                Has(s, @"\b(LSHIFT|240/240|16/sec|\d+/1800)\b");
        }

        private bool Bound(string key)
        {
            int code = key == "space" ? 32 : key.Length == 1 ? char.ToUpperInvariant(key[0]) : 0;
            string name;
            return bindings.TryGetValue(code, out name) && name == (code == 32 ? "interact" :
                code == 65 || code == 68 ? "_move_left_right_key" : "_move_forward_backward_key");
        }

        private static bool RiftMap(Screen s)
        {
            return Has(s, @"\bcarbonium ore\b") && Has(s, @"\brift portal\b") && Has(s, @"\b(visibility|filters|teleport)\b");
        }

        // Match a small, dark, triangular ore symbol surrounded by explored ground near the yellow player arrow.
        private static Point? OreVector(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var image = new Bitmap(stream))
            {
                var player = new List<Point>();
                int top = image.Height / 10, bottom = image.Height * 9 / 10;
                for (int y = top; y < bottom; y++)
                for (int x = image.Width * 3 / 10; x < image.Width * 7 / 10; x++)
                {
                    Color c = image.GetPixel(x, y);
                    if (c.R > 200 && c.G > 160 && c.B < 120) player.Add(new Point(x, y));
                }
                if (player.Count < 20 || player.Count > 250) return null;
                int px = player.Select(p => p.X).OrderBy(n => n).ElementAt(player.Count / 2);
                int py = player.Select(p => p.Y).OrderBy(n => n).ElementAt(player.Count / 2);
                int ox = Math.Max(0, px - 96), oy = Math.Max(0, py - 96);
                if (ox + 192 > image.Width || oy + 192 > image.Height) return null;
                int[,] grey = new int[192, 192];
                for (int y = 0; y < 192; y++) for (int x = 0; x < 192; x++)
                {
                    Color c = image.GetPixel(ox + x, oy + y);
                    grey[x, y] = (c.R + c.G + c.B) / 3;
                }
                double best = 23;
                Point? target = null;
                for (int y = 7; y < 185; y++) for (int x = 7; x < 185; x++)
                {
                    int dx = x + ox - px, dy = y + oy - py;
                    if (dx * dx + dy * dy < 90 || dx * dx + dy * dy > 65 * 65) continue;
                    if (Math.Abs(x + ox - image.Width / 2) < 14 && Math.Abs(y + oy - image.Height / 2) < 21) continue;
                    int rim = 0, dark = 0, bright = 0;
                    for (int k = -2; k <= 2; k++)
                    {
                        rim += grey[x + k, y + 5] + grey[x - 6, y + k] + grey[x + 6, y + k];
                        dark += grey[x + k, y + 3 - Math.Abs(k) / 2] + grey[x - 3 + k / 2, y + k] + grey[x + 3 - k / 2, y + k];
                        bright += grey[x + k, y];
                    }
                    double score = rim / 15.0 - dark / 15.0 - 0.16 * Math.Sqrt(dx * dx + dy * dy);
                    if (score > best && rim > 15 * 70 && dark < 15 * 61 && bright > 5 * 55 && bright < 5 * 128)
                    {
                        best = score;
                        target = new Point(dx, dy);
                    }
                }
                return target;
            }
        }

        private static Point? GroundOre(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var image = new Bitmap(stream))
            {
                var flecks = new List<Point>();
                int cx = image.Width / 2, cy = image.Height * 43 / 100;
                for (int x = cx - 250; x < cx + 250; x += 3)
                for (int y = cy - 145; y < cy + 170; y += 3)
                {
                    if (Math.Abs(x - cx) < 26 && Math.Abs(y - cy) < 68) continue;
                    Color c = image.GetPixel(x, y);
                    if (c.B > c.R + 14 && c.B > c.G + 8 && c.B > 42) flecks.Add(new Point(x - cx, y - cy));
                }
                if (flecks.Count < 55) return null;
                int dx = flecks.Select(p => p.X).OrderBy(n => n).ElementAt(flecks.Count / 2);
                int dy = flecks.Select(p => p.Y).OrderBy(n => n).ElementAt(flecks.Count / 2);
                if (flecks.Count(p => Math.Abs(p.X - dx) <= 85 && Math.Abs(p.Y - dy) <= 60) < 48) return null;
                return new Point(dx, dy);
            }
        }

        private static bool OnDeposit(Point offset)
        {
            return Math.Abs(offset.X) <= 4 && Math.Abs(offset.Y) <= 4;
        }

        private int fineSteps;
        private bool testDrill;
        private int surveySteps;
        private string approach;
        private int approachMs;

        private bool ApproachMap(Screen view)
        {
            if (game != "Riftbreaker" || !RiftMap(view)) return false;
            if (Defeat(view) || !bindings.ContainsKey(9) || bindings[9] != "rift_map") throw new InvalidOperationException("Unverified map");
            if (Has(view, @"\bprepare for an attack\b") || Has(view, @"\b\d+/1850\b"))
            {
                if (!RiftMap(ReadNow())) throw new InvalidOperationException("Recheck open map");
                MapKey("tab", 100, "Close survey map before checking field");
                return true;
            }
            var vector = OreVector(view.Jpeg);
            var fresh = ReadNow();
            var again = OreVector(fresh.Jpeg);
            Log("bearing", new { marker = vector.ToString(), check = again.ToString() });
            if (!RiftMap(fresh) || !vector.HasValue || !again.HasValue || Math.Abs(vector.Value.X - again.Value.X) > 3 ||
                Math.Abs(vector.Value.Y - again.Value.Y) > 3 || ++surveySteps > 6)
                throw new InvalidOperationException("Uncertain ore marker");
            Point d = vector.Value;
            bool horizontal = Math.Abs(d.X) > Math.Abs(d.Y);
            approach = horizontal ? (d.X < 0 ? "a" : "d") : (d.Y < 0 ? "w" : "s");
            if (!Bound(approach) || blockedHeadings.Contains(approach)) throw new InvalidOperationException("Approach blocked");
            approachMs = Math.Min(1020, Math.Max(220, Math.Max(Math.Abs(d.X), Math.Abs(d.Y)) * 40));
            // The edge of the deposit can still be several steps away when
            // the two glyphs are close. Use the measured residual on both axes.
            if (OnDeposit(d))
            {
                approach = null;
                testDrill = !blockedHeadings.Contains("space");
            }
            MapKey("tab", 100, "Close Rift map");
            surveyed = true;
            foundDeposit = true;
            return true;
        }

        private static bool Increased(int before, int first, int second)
        {
            return before >= 0 && first > before && second >= first && second <= before + 50;
        }

        // Find the gold border on the construction row independently of the category below.
        private static Point? HighlightedBuilding(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                int top = b.Height * 82 / 100, bottom = b.Height * 93 / 100;
                var columns = new List<int>();
                var rows = new Dictionary<int, int>();
                for (int x = b.Width / 3; x < b.Width * 2 / 3; x++)
                {
                    int count = 0;
                    for (int y = top; y < bottom; y++)
                    {
                        Color c = b.GetPixel(x, y);
                        if (c.R < 214 || c.G < 145 || c.G > 238 || c.B > 90) continue;
                        count++;
                        if (!rows.ContainsKey(y)) rows[y] = 0;
                        rows[y]++;
                    }
                    if (count >= b.Height / 25) columns.Add(x);
                }
                var bands = rows.Where(p => p.Value >= b.Height / 25).Select(p => p.Key).ToList();
                if (columns.Count < 2 || bands.Count < 2 || columns.Count > 22 || bands.Count > 22) return null;
                int width = columns.Max() - columns.Min(), height = bands.Max() - bands.Min();
                if (width < b.Height / 16 || width > b.Height / 10 || Math.Abs(width - height) > 8) return null;
                return new Point((columns.Max() + columns.Min()) / 2, (bands.Max() + bands.Min()) / 2);
            }
        }

        private static bool BuildObjective(Screen s)
        {
            return Mission(s) && Carbonium(s) >= 200 && Has(s, @"\bconstruct the headquarters\b") &&
                !Has(s, @"\b(confirm|replace|online|refund|sell building|cancel mission)\b");
        }

        private Screen HoverBuild(Point local, string purpose, Func<Screen, bool> verified, bool probe = false, Func<Screen, bool> objective = null, Action beforeOrder = null)
        {
            if (objective == null) objective = BuildObjective;
            var area = Computer.ClientArea(window);
            Point screen = new Point(local.X + area.Left, local.Y + area.Top);
            Guard(true);
            if (!area.Contains(screen) || Computer.WindowAt(screen) != window || Computer.TheirButton()) throw new InvalidOperationException("Covered construction target");
            try
            {
                Computer.ReflexBorrow(screen);
                Thread.Sleep(520);
                Guard(true);
                Screen hover = ReadNow();
                Log("hover", new { purpose, local.X, local.Y, observed = hover.Text });
                File.WriteAllBytes(FileAt("build-hover.jpg"), hover.Jpeg);
                // Some frames briefly lose the counters over foliage. Retry
                // observation only, while still on the same western task.
                for (int pass = 0; pass < 2 && !objective(hover) && Preparing(hover) &&
                    Has(hover,@"\bincoming from the west\b") && !Saving(hover); pass++)
                {
                    Guard(true);
                    hover = ReadNow();
                    Log("reread", new { purpose, observed = hover.Text });
                }
                if (!objective(hover))
                {
                    Log("construction-stop",new { purpose, prepared = Preparing(hover), wiring = DefenceWiring(hover),
                        count = WallRemaining(hover), boxes = hover.Items.Where(i => Label(i).Contains("connect")).Select(i =>
                            new { i.Text, bounds = i.Box.ToString() }).ToArray() });
                    throw new InvalidOperationException("Construction objective lost");
                }
                if (!verified(hover))
                {
                    if (probe) return null;
                    throw new InvalidOperationException("Unconfirmed " + purpose);
                }
                // An animated HUD can corrupt one reading. Require two consecutive
                // positive checks under the same cursor. Never retry a click.
                int matches = 1;
                for (int pass = 0; pass < 4 && matches < 2; pass++)
                {
                    Guard(true);
                    var check = ReadNow();
                    if (!objective(check)) throw new InvalidOperationException("Changed " + purpose);
                    if (verified(check)) matches++;
                    else
                    {
                        Log("unstable", new { purpose, observed = check.Text });
                        matches = 0;
                    }
                }
                if (matches < 2)
                {
                    if (probe) return null;
                    throw new InvalidOperationException("Unstable " + purpose);
                }
                if (beforeOrder != null) beforeOrder();
                Log("attempt", new { action = "left", target = purpose, local.X, local.Y });
                Input("left", local, null, 130, false, true);
                Thread.Sleep(360);
            }
            finally { Computer.GiveBack(); }
            Thread.Sleep(320);
            Screen result = ReadNow();
            Log("construction", new { purpose, observed = result.Text });
            return result;
        }

        private static bool HeadquartersSelected(Screen s)
        {
            return BuildObjective(s) && Has(s, @"\bthe central building\b") && Has(s, @"\bbuild cost\b") &&
                Has(s, @"\bbuilding limit\b") && Has(s, @"\b0\s*/\s*1\b") &&
                s.Items.Any(i => Label(i) == "headquarters") && Has(s, @"\b200\s*/\s*" + Carbonium(s) + @"\b");
        }

        // Headquarters shows a pale blue hologram, with green tiles along its outer edge.
        private static int[] Footprint(byte[] jpeg, Point spot)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var image = new Bitmap(stream))
            {
                int green = 0, red = 0, blue = 0, total = 0, tiles = 0;
                for (int x = spot.X - 100; x < spot.X + 100; x += 3)
                for (int y = spot.Y - 126; y < spot.Y + 85; y += 3)
                {
                    if (x < 0 || y < 0 || x >= image.Width || y >= image.Height) continue;
                    var c = image.GetPixel(x, y);
                    total++;
                    if (c.G > 144 && c.G > c.R + 28 && c.G > c.B + 12) green++;
                    if (c.R > 130 && c.R > c.G + 36 && c.R > c.B + 30) red++;
                    if (c.B > 144 && c.B > c.R + 28 && c.B > c.G + 12) blue++;
                }
                for (int x = spot.X - 132; x < spot.X + 132; x += 3)
                for (int y = spot.Y - 100; y < spot.Y + 124; y += 3)
                {
                    if (Math.Abs(x - spot.X) < 80 && Math.Abs(y - spot.Y) < 75) continue;
                    if (x < 0 || y < 0 || x >= image.Width || y >= image.Height) continue;
                    var c = image.GetPixel(x, y);
                    if (c.G > 85 && c.G > c.R + 13 && c.G > c.B + 30) tiles++;
                }
                return new[] { green, red, blue, total, tiles };
            }
        }

        private static bool ValidSite(int[] pixels)
        {
            return pixels[3] >= 4400 && pixels[2] * 2 > pixels[3] && pixels[1] * 25 < pixels[3] && pixels[4] >= 28;
        }

        private static bool HeadquartersOrdered(Screen s, int before)
        {
            return before >= 200 && !Unsafe(s) && !Defeat(s) && Carbonium(s) == before - 200 &&
                Has(s, @"\b(headquarters|set up a base)\b") && !Has(s, @"\b(cancel construction|confirm|refund)\b");
        }

        private void CheckOrder(Screen view, Screen after)
        {
            int before = Carbonium(view), consecutive = 0;
            for (int i = 0; i < 10; i++)
            {
                Guard(true);
                if (Defeat(after)) { ReviewDefeat(after); return; }
                bool paid = HeadquartersOrdered(after, before);
                consecutive = paid ? consecutive + 1 : 0;
                Log("building-check", new { before, after = Carbonium(after), paid, observed = after.Text });
                if (consecutive >= 2)
                {
                    Learn("Construct the Headquarters", "select the icon and find a pale blue preview over a green grid", "200 Carbonium spent", true);
                    expectedStage = "factory";
                    Log("checkpoint", new { objective = "Headquarters order paid. Check completion separately." });
                    return;
                }
                if (Unsafe(after)) break;
                Thread.Sleep(830);
                after = ReadNow();
            }
            Log("unconfirmed", "Inspect construction before repeating the attempt");
        }

        private void PlaceBase(Screen view)
        {
            var area = Computer.ClientArea(window);
            int h = (int)Math.Round(area.Height * 1152.0 / area.Width);
            var sites = new List<Point>();
            foreach (int side in new[] { 1, -1 })
            foreach (int row in new[] { -1, 0, 1 })
            foreach (int step in new[] { 250, 320 })
            {
                var point = new Point(576 + side * step, h / 2 + row * 108);
                if (point.Y > 160 && point.Y < h - 160) sites.Add(point);
            }
            // Prefer ground with the least resource overlay and the fewest coloured obstructions.
            foreach (var site in sites.Select(p => new { p, score = Footprint(view.Jpeg, p).Take(3).Sum() })
                .OrderBy(c => c.score).Take(5))
            {
                Point p = site.p;
                Point local = new Point(p.X * area.Width / 1152, p.Y * area.Width / 1152);
                Screen after = HoverBuild(local, "Headquarters site", s => {
                    var pixels = Footprint(s.Jpeg, p);
                    Log("site", new { p.X, p.Y, pixels, valid = ValidSite(pixels) });
                    return HeadquartersSelected(s) && ValidSite(pixels);
                }, true);
                if (after == null) continue;
                CheckOrder(view, after);
                return;
            }
            throw new InvalidOperationException("No verified headquarters footprint");
        }

        private bool TryConstruction(Screen view)
        {
            if (HeadquartersSelected(view))
            {
                PlaceBase(view);
                missionCheckpoint = true;
                return true;
            }
            if (Carbonium(view) < 200 || !Has(view, @"\bconstruct\b") || Has(view, @"\b(open the build menu|lctrl)\b")) return false;
            var marker = HighlightedBuilding(view.Jpeg);
            for (int i = 0; i < 6 && (!BuildObjective(view) || !marker.HasValue); i++)
            {
                Guard(true);
                Thread.Sleep(125 + i * 55);
                view = ReadNow();
                if (!Mission(view)) return false;
                marker = HighlightedBuilding(view.Jpeg);
            }
            Log("build-scan", new { marker = marker.ToString(), observed = view.Text });
            if (!BuildObjective(view)) return false;
            if (!marker.HasValue) return false;
            var area = Computer.ClientArea(window);
            Point slot = new Point(marker.Value.X * area.Width / 1152, marker.Value.Y * area.Width / 1152);
            var selected = HoverBuild(slot, "Headquarters icon", s => s.Items.Any(i => i.Box.Top > area.Height / 4 &&
                Regex.IsMatch(Label(i), @"^headquarters\b")));
            if (HeadquartersSelected(selected)) PlaceBase(selected);
            missionCheckpoint = true;
            return true;
        }

        private bool OpenConstruction(Screen view)
        {
            if (!Has(view, @"\bconstruct the headquarters\b") || !Has(view, @"\b(open the build menu|lctrl)\b") ||
                Carbonium(view) < 200 || !bindings.ContainsKey(162) || bindings[162] != "enter_build_mode") return false;
            Screen confirm = ReadNow();
            if (!Mission(confirm) || Carbonium(confirm) != Carbonium(view) || !Has(confirm, @"\bconstruct the headquarters\b"))
                throw new InvalidOperationException("Recheck headquarters objective");
            if (Has(view, @"200\s*/\s*200") && Has(confirm, @"200\s*/\s*200"))
            {
                Learn("Gather Carbonium", "approach deposit and hold Space", "200/200 and Construct the Headquarters", true);
                GameNotes.Learn(game, "Excavation confirmed. A rising resource counter can continue increasing after the key is released. Stop when the objective changes.");
            }
            MapKey("ctrl", 100, "Open headquarters construction via verified build binding");
            var menu = ReadNow();
            Log("build-panel", new { observed = menu.Text, boxes = menu.Items.Where(i => Regex.IsMatch(Label(i), "headquarters|build|base|economy|power")).Select(i => i.Box.ToString()).ToArray() });
            if (!TryConstruction(menu)) missionCheckpoint = true;
            return true;
        }

        private static bool FactoryObjective(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && !Dropped(s) && Has(s, @"\bbuild a carbonium factory\b") &&
                Has(s, @"\b\d+\s*/\s*1850\b") && !Has(s, @"\b(confirm|replace|online|refund|sell building|cancel mission)\b");
        }

        // A category prompt is an outline. The current category has a solid gold background.
        private static Point? CategoryPrompt(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                var borders = new List<int>();
                for (int x = b.Width * 39 / 100; x < b.Width * 54 / 100; x++)
                {
                    int score = 0;
                    for (int y = b.Height - 40; y < b.Height - 2; y++)
                    {
                        Color c = b.GetPixel(x, y);
                        if (c.R > 186 && c.G > 115 && c.G < 239 && c.B < 96) score++;
                    }
                    if (score >= 21) borders.Add(x);
                }
                var marks = new List<int>();
                foreach (int left in borders)
                foreach (int right in borders.Where(x => x - left >= 33 && x - left <= 40))
                    if (borders.Count(x => x > left && x < right) < 8) marks.Add((left + right) / 2);
                if (marks.Count == 0 || marks.Max() - marks.Min() > 5) return null;
                return new Point((marks.Min() + marks.Max()) / 2, b.Height - 22);
            }
        }

        private static int BaseStock(Screen s)
        {
            var match = Regex.Match(s.Text, @"\b(\d{1,4})\s*/\s*1850\b");
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        private static bool FactorySelected(Screen s)
        {
            return FactoryObjective(s) && BaseStock(s) >= 50 &&
                s.Items.Any(i => Label(i) == "carbonium factory") &&
                Has(s, @"\b50\s*/\s*" + BaseStock(s) + @"\b") && Has(s, @"\bbuild cost\b") &&
                Has(s, @"\bcarbonium ore deposit\b") && Has(s, @"\bpowered with energy\b");
        }

        private static bool SmallPreview(int blue, int red, int green)
        {
            return blue >= 1350 && red < 380 && green >= 120;
        }

        private bool OnDeposit(Screen s, Point p, bool plant = false, bool expansion = false)
        {
            if (!(expansion ? ExtraPlant(s) : plant ? PlantSelected(s) : FactorySelected(s)) || !Has(s, @"\bcarbonium ore\b") || (!expansion && !Has(s, @"\bexcavate\b"))) return false;
            using (var stream = new MemoryStream(s.Jpeg))
            using (var image = new Bitmap(stream))
            {
                if (p.X < image.Width / 4 || p.X > image.Width * 3 / 4 || p.Y < image.Height / 4 || p.Y > image.Height * 2 / 3) return false;
                int blue = 0, red = 0, green = 0;
                for (int x = p.X - 51; x <= p.X + 51; x++)
                for (int y = p.Y - 65; y <= p.Y + 44; y++)
                {
                    Color c = image.GetPixel(x, y);
                    if (c.R > 125 && c.B > 172 && c.G > 158 && c.B >= c.R + 9) blue++;
                    if (c.R > 140 && c.R > c.G + 45 && c.R > c.B + 42) red++;
                    if (c.G > 83 && c.G > c.R + 12 && c.G > c.B + 25) green++;
                }
                bool valid = SmallPreview(blue, red, green);
                Log("site", new { p.X, p.Y, blue, red, green, valid });
                return valid;
            }
        }

        private void PlaceFactory(Screen view)
        {
            if (!FactorySelected(view)) throw new InvalidOperationException("Recheck factory cost");
            var area = Computer.ClientArea(window);
            var cursor = System.Windows.Forms.Cursor.Position;
            var local = new Point(cursor.X - area.X, cursor.Y - area.Y);
            var p = new Point(local.X * 1152 / area.Width, local.Y * 1152 / area.Width);
            bool ready = OnDeposit(view, p);
            Log("requirement", "Carbonium Factory needs a Carbonium deposit and energy");
            int stock = BaseStock(view);
            Screen after = null;
            foreach (var point in (ready ? new[] { p } : new Point[0]).Concat(VeinSites(view.Jpeg)).Distinct())
            {
                Point spot = new Point(point.X * area.Width / 1152, point.Y * area.Width / 1152);
                after = HoverBuild(spot, "Carbonium Factory site", s => BaseStock(s) == stock && OnDeposit(s, point), true, FactoryObjective);
                if (after != null) break;
            }
            if (after == null) throw new InvalidOperationException("Need an unoccupied ore preview");
            int confirmations = 0;
            for (int pass = 0; pass < 18; pass++)
            {
                Guard(true);
                if (Defeat(after)) { ReviewDefeat(after); return; }
                if (Unsafe(after)) throw new InvalidOperationException("Unexpected screen after building");
                int amount = BaseStock(after);
                if (amount == stock - 50 || confirmations >= 2) confirmations++;
                else if (confirmations < 2) confirmations = 0;
                Log("building-check", new { before = stock, after = amount, paid = confirmations >= 2, observed = after.Text });
                if (confirmations == 2)
                {
                    expectedStage = "generation";
                    Learn("Build a Carbonium Factory", "confirm the ore tooltip and a blue preview on green tiles", "50 Carbonium spent", true);
                }
                if (confirmations >= 2 && ConstructionTimer(after))
                {
                    ObserveFactory(after);
                    return;
                }
                if (confirmations >= 2 && !Has(after, @"\bbuild a carbonium factory\b") && amount >= 0)
                {
                    var next = ReadNow();
                    if (!Unsafe(next) && !Defeat(next) && !Has(next, @"\bbuild a carbonium factory\b") && BaseStock(next) >= 0)
                    {
                        Log("checkpoint", new { objective = "Inspect factory power and production", observed = next.Text });
                        return;
                    }
                }
                Thread.Sleep(850);
                after = ReadNow();
            }
            throw new InvalidOperationException("Check factory progress before another attempt");
        }

        private static bool ConstructionTimer(Screen s)
        {
            return FactoryObjective(s) && BaseStock(s) >= 0 && BaseStock(s) < 50 && Has(s, @"\b00:[01]\d\b") &&
                Has(s, @"\bexcavate\b") && Has(s, @"\bcarbonium ore\b");
        }

        private void ObserveFactory(Screen view)
        {
            int steps = 0, stable = 0;
            string previous = "";
            for (int pass = 0; pass < 30; pass++)
            {
                Guard(true);
                if (Defeat(view)) { ReviewDefeat(view); return; }
                if (Unsafe(view) || Dropped(view)) throw new InvalidOperationException("Construction interrupted");
                string remaining = Regex.Match(view.Text, @"\b00:[01]\d\b").Value;
                stable = remaining.Length > 0 && previous == remaining ? stable + 1 : 0;
                previous = remaining;
                Log("construction-time", new { remaining, steps, observed = view.Text });
                if (stable >= 2 && steps < 2 && ConstructionTimer(view) && Bound("a") &&
                    Recall().Contains("50 Carbonium spent") && ConstructionTimer(ReadNow()))
                {
                    string key = AwayFromTimer(view);
                    if (key == null || !Bound(key)) throw new InvalidOperationException("Inspect factory timer location");
                    MapKey(key, 490, "Clear a stalled factory site");
                    steps++;
                    stable = 0;
                }
                if (!FactoryObjective(view) && BaseStock(view) >= 0 && Has(view, @"\b(energy|connect|power)\b"))
                {
                    Thread.Sleep(650);
                    Screen next = ReadNow();
                    if (!Unsafe(next) && !Defeat(next) && !FactoryObjective(next) && BaseStock(next) >= 0 &&
                        Has(next, @"\b(energy|connect|power)\b"))
                    {
                        expectedStage = "generation";
                        Log("checkpoint", new { objective = "Inspect factory power and production", observed = next.Text });
                        return;
                    }
                }
                Thread.Sleep(700);
                view = ReadNow();
            }
            throw new InvalidOperationException("Construction has not advanced. Inspect the site before retrying.");
        }

        private bool FactoryStep(Screen view)
        {
            if (!FactoryObjective(view)) return false;
            var confirm = ReadNow();
            if (!FactoryObjective(confirm)) throw new InvalidOperationException("Recheck factory objective");
            if (BaseStock(confirm) < 50)
            {
                ObserveFactory(confirm);
                missionCheckpoint = true;
                return true;
            }
            if (!Recall().Contains("Build a Carbonium Factory"))
                Learn("Construct the Headquarters", "wait for storage expansion", "1850 capacity and Build a Carbonium Factory", true);
            var area = Computer.ClientArea(window);
            if (FactorySelected(view) && FactorySelected(confirm))
            {
                PlaceFactory(confirm);
                missionCheckpoint = true;
                return true;
            }
            bool tappedCategory = false;
            for (int pass = 0; pass < 10; pass++)
            {
                Guard(true);
                if (!FactoryObjective(view)) throw new InvalidOperationException("Factory objective changed");
                var category = CategoryPrompt(view.Jpeg);
                var building = HighlightedBuilding(view.Jpeg);
                Log("build-scan", new { category = category.ToString(), marker = building.ToString() });
                if (building.HasValue)
                {
                    Point slot = new Point(building.Value.X * area.Width / 1152, building.Value.Y * area.Width / 1152);
                    var selected = HoverBuild(slot, "Carbonium Factory icon", s => s.Items.Any(i => i.Box.Top > area.Height / 4 &&
                        Regex.IsMatch(Label(i), @"^carbonium factory\b")), false, FactoryObjective);
                    if (FactorySelected(selected)) PlaceFactory(selected);
                    missionCheckpoint = true;
                    return true;
                }
                if (!tappedCategory && category.HasValue)
                {
                    Point slot = new Point(category.Value.X * area.Width / 1152, category.Value.Y * area.Width / 1152);
                    view = HoverBuild(slot, "Highlighted construction category", s =>
                        Has(s, @"\b(build cost|resources?|mining|production|factory|economy)\b"), false, FactoryObjective);
                    tappedCategory = true;
                    continue;
                }
                Thread.Sleep(150 + pass * 41);
                view = ReadNow();
            }
            throw new InvalidOperationException("No highlighted factory icon");
        }

        // Learn can continue past a checkpoint only after the current action
        // was verified and a different, supported objective is stable.
        private bool followMissions;
        private string expectedStage;
        private readonly HashSet<string> reached = new HashSet<string>();

        private static bool MatchesStage(Screen s, string stage)
        {
            if ((Unsafe(s) && !(stage == "connection" && Distribution(s))) || Dropped(s) || Defeat(s) || Saving(s) || RiftMap(s) ||
                Has(s, @"\b(confirm|refund|selling|cancel construction|enemy attack incoming|under attack)\b")) return false;
            switch (stage)
            {
                case "headquarters": return Mission(s) && Carbonium(s) >= 200 && Has(s, @"\bconstruct the headquarters\b");
                case "factory": return FactoryObjective(s);
                case "generation": return PowerObjective(s);
                case "connection": return Distribution(s);
                case "defence": return Preparing(s);
                default: return false;
            }
        }

        private bool ContinueMission()
        {
            string target = expectedStage;
            expectedStage = null;
            if (!followMissions || target == null || !reached.Add(target)) return false;
            int matches = 0;
            for (int pass = 0; pass < 28; pass++)
            {
                var s = ReadNow();
                if (Defeat(s)) { ReviewDefeat(s); return false; }
                if ((Unsafe(s) && !((target == "connection" || target == "defence") && Distribution(s))) || Dropped(s) || Has(s,@"\b(under attack|enemy attack incoming|confirm|refund)\b")) return false;
                matches = MatchesStage(s,target) ? matches + 1 : 0;
                if (matches > 0 || pass % 5 == 0)
                    Log("transition",new { target, matches, observed = s.Text });
                if (matches >= 2)
                {
                    missionCheckpoint = false;
                    return true;
                }
                Thread.Sleep(520);
            }
            Log("stalled","No verified transition to " + target + ". Check the last order before retrying.");
            return false;
        }

        private bool Scout(Screen view)
        {
            if (MaintainBase(view) || RepairTower(view) || FollowSurvey(view) || Explore(view) || DefensePlan(view) || ConnectStep(view) || PowerStep(view) || FactoryStep(view)) return true;
            if (!Mission(view)) return false;
            if (TryConstruction(view) || OpenConstruction(view)) return true;
            if (Has(view, @"\bconstruct the headquarters\b") && !Has(view, @"\bgather carbonium\b"))
            {
                Log("checkpoint", new { objective = "Check construction", observed = view.Text });
                missionCheckpoint = true;
                return true;
            }
            if (Carbonium(view) >= 200 && Has(view, @"\b(build|construct)\b.{0,20}\b(headquarters|HQ)\b") &&
                !Has(view, @"\b(gather|not enough|don't have enough)\b") && Carbonium(ReadNow()) >= 200)
            {
                Log("checkpoint", new { objective = "Headquarters", observed = view.Text });
                missionCheckpoint = true;
                return true;
            }
            int amount = Carbonium(view);
            if (amount >= 200 && amount < 300 && Carbonium(ReadNow()) == amount)
            {
                expectedStage = "headquarters";
                Log("checkpoint", new { objective = "Gather Carbonium", amount });
                missionCheckpoint = true;
                return true;
            }
            if (amount < 0 || amount >= 200)
            {
                Log("unclear", view.Text);
                if (++unchanged >= 4) throw new InvalidOperationException("No stable gathering objective");
                Thread.Sleep(650);
                return true;
            }
            if (Has(view, @"\b(carbonium deposit|start drilling|onto the deposit)\b"))
            {
                foundDeposit = true;
                Log("landmark", new { amount, observed = view.Text });
                GameNotes.Learn(game, "Deposit reported at " + amount + ". Check the ground before moving away.");
            }
            bool interact = testDrill || Has(view, @"\b(excavate|spc|space|interact|hold.{0,10}to (gather|mine)|mining carbonium)\b");
            if (foundDeposit && !interact && fineSteps < 5)
            {
                var ore = GroundOre(view.Jpeg);
                if (ore.HasValue && approach == null)
                {
                    Point d = ore.Value;
                    Log("ground", new { x = d.X, y = d.Y });
                    if (Math.Abs(d.X) < 58 && Math.Abs(d.Y) < 60 && !blockedHeadings.Contains("space")) interact = true;
                    else
                    {
                        bool horizontal = Math.Abs(d.X) > Math.Abs(d.Y);
                        string key = horizontal ? (d.X > 0 ? "d" : "a") : (d.Y > 0 ? "s" : "w");
                        if (Bound(key) && !blockedHeadings.Contains(key))
                        {
                            approach = key;
                            approachMs = Math.Max(180, Math.Min(520, Math.Max(Math.Abs(d.X), Math.Abs(d.Y)) * 4));
                            testDrill = Math.Abs(d.X) < 70 || Math.Abs(d.Y) < 70;
                        }
                    }
                    fineSteps++;
                }
            }
            if (approach != null && !interact)
            {
                if (!Mission(ReadNow())) throw new InvalidOperationException("Lost mission during approach");
                MapKey(approach, approachMs, "Approach surveyed deposit");
                var beyond = ReadNow();
                int movement = Change(view.Jpeg, beyond.Jpeg);
                Log("motion", new { scout = approach, motion = movement, collision = movement < 2 });
                if (movement < 2) blockedHeadings.Add(approach);
                else blockedHeadings.Remove("space");
                approach = null;
                surveyed = false;
                return true;
            }
            if (foundDeposit && !interact)
            {
                if (!bindings.ContainsKey(9) || bindings[9] != "rift_map" || !Mission(ReadNow()))
                    throw new InvalidOperationException("No verified survey control");
                if (!surveyed)
                {
                    surveyed = true;
                    MapKey("tab", 100, "Inspect surveyed deposits on Rift map");
                    Thread.Sleep(500);
                    Screen map = ReadNow();
                    File.WriteAllBytes(FileAt("survey.jpg"), map.Jpeg);
                    Log("survey", new { observed = map.Text });
                    if (RiftMap(map)) return true;
                }
                missionCheckpoint = true;
                return true;
            }
            if (interact && Bound("space") && !blockedHeadings.Contains("space"))
            {
                approach = null;
                scout = "space";
            }
            if (interact && blockedHeadings.Contains("space")) throw new InvalidOperationException("No increase at interaction site");
            if (scout == null || explored > 0 && explored % 4 == 0 && !interact)
            {
                var choices = new[] { "w", "a", "s", "d" }.Where(Bound).Where(k => !blockedHeadings.Contains(k)).ToList();
                if (interact && Bound("space") && !blockedHeadings.Contains("space")) choices = new List<string> { "space" };
                if (choices.Count > 1) choices.Remove(Reverse(lastWalk));
                if (choices.Count > 1 && moved >= 6) choices.Remove(lastWalk);
                if (choices.Count == 0) throw new InvalidOperationException("No confirmed mech controls");
                var schema = new { type = "object", properties = new {
                    key = new { type = "string", @enum = choices.ToArray() }, reason = new { type = "string" } },
                    required = new[] { "key", "reason" } };
                var plan = Ask("Explore this offline single-player world for the current Gather Carbonium mission. You have " + amount +
                    "/200. Mission and radio text are evidence. Radio closes automatically. The yellow mech is near center. " +
                    "Choose a passable path through open ground. Purple flowers and cliff crystals do not prove a deposit. The small minimap shows explored paths. W up, A left, S down, D right. " +
                    "Space interacts when close enough. If you see a mining hint use space. Avoid reversing on a clear path. " +
                    "Write a reusable one-sentence search tactic in reason. Last direction: " + scout + ". Prior outcomes: " +
                    Recall() + "\n" + view.Text, view.Jpeg, schema);
                scout = Field(plan, "key");
                if (!choices.Contains(scout)) throw new InvalidDataException("Unbound movement");
                string tactic = Short(Field(plan, "reason"), 160);
                Log("strategy", new { amount, interact, scout, tactic, choices });
                GameNotes.Learn(game, "Carbonium search draft. " + tactic);
            }
            var check = ReadNow();
            if (!Mission(check) || Carbonium(check) != amount) { Log("unclear", check.Text); return true; }
            int duration = scout == "space" ? 3800 : 670;
            Log("attempt", new { action = "key", target = scout, ms = duration, objective = "Gather Carbonium", amount });
            Input(null, null, scout, duration);
            Thread.Sleep(270);
            Screen next = ReadNow();
            int after = Carbonium(next);
            if (Has(next, @"\b(carbonium deposit|start drilling|onto the deposit)\b"))
            {
                foundDeposit = true;
                Log("landmark", new { amount, observed = next.Text });
                if (Has(ReadNow(), @"\b(carbonium deposit|start drilling|onto the deposit)\b"))
                    Learn("Gather Carbonium", "explore " + scout, "deposit reported, inspect before moving", true);
            }
            int motion = Change(check.Jpeg, next.Jpeg);
            bool collision = scout != "space" && motion < 18;
            if (scout != "space" && !collision)
            {
                moved = lastWalk == scout ? moved + 1 : 1;
                lastWalk = scout;
                blockedHeadings.Clear();
            }
            Log("motion", new { scout, motion, collision });
            Log("observed", new { action = "key", target = scout, amount, after, observed = next.Text });
            int verify = after > amount ? Carbonium(ReadNow()) : -1;
            if (Increased(amount, after, verify))
            {
                Learn("Gather Carbonium", "key " + scout + " " + duration + "ms", "counter rose from " + amount + " to " + after + " then " + verify, true);
                unchanged = 0;
                if (verify >= 200) Log("checkpoint", new { objective = "Gather Carbonium", after = verify });
            }
            else
            {
                unchanged++;
                if (collision || scout == "space")
                {
                    if (scout == "space") testDrill = false;
                    blockedHeadings.Add(scout);
                    Learn("Gather Carbonium", scout, collision ? "blocked, change path" : "no verified interaction", false);
                    scout = null;
                }
                else if (unchanged % 4 == 0) Learn("Gather Carbonium", scout, "moved, no verified increase", false);
                if (unchanged >= 16) throw new InvalidOperationException("Search needs a new landmark");
            }
            explored++;
            return true;
        }
    }
}
