using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // Her eyes run under the pilot the whole time: every frame it takes is offered to them, they read it with
        // the card's detector when there is one and with a world detector this game teaches itself, and the pilot
        // reads what they see before it hovers, mines or walks.
        private SkillsEyes eyes;
        private SkillsCard card;
        private WorldLooks looks;

        private void StartEyes()
        {
            if (eyes != null) return;
            if (looks == null) looks = new WorldLooks(Shared("world-looks.json"));
            eyes = new SkillsEyes(window, 10);
            eyes.Detectors.Add(looks);
            try { if (SkillsCard.Use) { card = SkillsCard.Take(); eyes.Detectors.Add(card); } }
            catch (Exception e) { Log("issue", "Card detector not taken: " + Short(e.Message, 120)); }
            eyes.Start();
            Log("eyes", new { detectors = eyes.Detectors.Select(d => d.Name), learned = looks.Known, seeded = looks.Labels });
        }

        // What her eyes learn of a game is kept beside its learning folders, so watching the player and playing
        // herself teach the same eyes.
        private string Shared(string name)
        {
            string slug = System.Text.RegularExpressions.Regex.Replace(game.ToLowerInvariant(), @"[^\p{L}\p{N}]+", "-").Trim('-');
            return Path.Combine(Path.GetDirectoryName(folder.TrimEnd(Path.DirectorySeparatorChar)), slug + "." + name);
        }

        // While she watches the player, the mouse resting on ore whose tooltip names it teaches her eyes that look,
        // from the player's own play. The mouse must still be on the same spot after the read.
        private void WatchLabel(Screen view)
        {
            if (looks == null) looks = new WorldLooks(Shared("world-looks.json"));
            Rectangle area = Computer.ClientArea(window);
            if (area.Width <= 0 || !World(view)) return;
            var at = System.Windows.Forms.Cursor.Position;
            var p = new Point(at.X - area.X, at.Y - area.Y);
            if (p.X < area.Width / 12 || p.X > area.Width * 3 / 4 || p.Y < area.Height / 10 || p.Y > area.Height * 9 / 10) return;
            string ore = Raw.FirstOrDefault(r => view.Items.Any(i => i.Box.Left > area.Width * 0.75 && Label(i) == r));
            if (ore == null || ReadAmount(view.Text) < 1) return;
            if (System.Windows.Forms.Cursor.Position != at) return;
            Labelled(p, ore);
        }

        // What she already knows of each ore before a hover teaches her: the game's own colour for it, given once
        // the game's data is read. A near-black map colour would match every shadow and panel, so that ore waits
        // for a hover instead.
        private void SeedEyes()
        {
            if (looks == null) return;
            foreach (var kv in palette) if (kv.Value.R + kv.Value.G + kv.Value.B >= 90) looks.Seed(kv.Key, kv.Value);
            Log("eyes-seeded", new { seeded = looks.Labels, learned = looks.Known });
        }

        private void StopEyes()
        {
            if (eyes != null) { eyes.Stop(); eyes = null; }
            if (card != null) { card.Dispose(); card = null; }
        }

        private void See(Bitmap frame)
        {
            if (eyes == null) return;
            Rectangle area = Computer.ClientArea(window);
            eyes.Offer(frame, area);
        }

        // What her eyes see now, in client pixels: the freshest read frame, never one older than a second.
        private List<SkillsSighting> EyesSee()
        {
            if (eyes == null) return new List<SkillsSighting>();
            System.Threading.Thread.Sleep(150);
            double age;
            var boxes = eyes.Boxes(out age);
            if (boxes == null || age > 1.0) return new List<SkillsSighting>();
            Rectangle area = Computer.ClientArea(window);
            var known = new HashSet<string>(looks == null ? new string[0] : looks.Labels);
            return boxes.Where(b => known.Contains(b.Label)).Select(b => new SkillsSighting { Label = b.Label, Score = b.Score, X = b.X - area.X, Y = b.Y - area.Y, Width = b.Width, Height = b.Height }).ToList();
        }

        private static Point Centre(SkillsSighting s) { return new Point((int)(s.X + s.Width / 2), (int)(s.Y + s.Height / 2)); }

        // Spots of this kind her eyes see, nearest to her first.
        private List<Point> SeenSpots(string label, Size size, int within)
        {
            var me = new Point(size.Width / 2, size.Height / 2);
            return EyesSee().Where(s => s.Label == label).Select(Centre)
                .Where(p => Math.Abs(p.X - me.X) + Math.Abs(p.Y - me.Y) <= within)
                .OrderBy(p => Math.Abs(p.X - me.X) + Math.Abs(p.Y - me.Y)).ToList();
        }

        private int visionWalks;
        // Ores her eyes led her to wrongly this run (none in reach where they saw it): the map finds those instead.
        private readonly HashSet<string> eyesWrong = new HashSet<string>();
        private string arrivedByEyes;

        // The target in view: she walks straight at what her eyes see, read again after every step, instead of
        // opening the map for straight legs; once it is within reach the tiles there are probed.
        private bool VisionWalk(Screen view, Size size)
        {
            if (resource == null || prospect || walking || checking || !World(view) || visionWalks >= 8 || eyesWrong.Contains(resource)) return false;
            var spots = SeenSpots(resource, size, size.Width);
            if (spots.Count < 3) return false;
            var me = new Point(size.Width / 2, size.Height / 2);
            Point target = spots[0];
            int dx = target.X - me.X, dy = target.Y - me.Y, reach = size.Height / 14;
            if (Math.Abs(dx) + Math.Abs(dy) <= reach)
            {
                Log("arrived", new { resource, seen = spots.Count, by = "eyes" });
                arrivedByEyes = resource;
                visionWalks = 0;
                prospect = true;
                return true;
            }
            visionWalks++;
            Log("vision-route", new { resource, toward = new[] { dx, dy }, cells = spots.Count });
            // About 0.28 screen pixels a millisecond at the default zoom; each step is short and seen again.
            if (Math.Abs(dx) > reach / 2) MapKey(dx > 0 ? "d" : "a", Math.Min(1500, Math.Max(120, (int)(Math.Abs(dx) * 0.8 / 0.28))), "Walk to the " + resource + " her eyes see");
            if (Math.Abs(dy) > reach / 2) MapKey(dy > 0 ? "s" : "w", Math.Min(1500, Math.Max(120, (int)(Math.Abs(dy) * 0.8 / 0.28))), "Walk to the " + resource + " her eyes see");
            return true;
        }

        // A short line for the model: what her eyes see, by kind, with the nearest spot.
        private string EyesNote(Size size)
        {
            var me = new Point(size.Width / 2, size.Height / 2);
            var kinds = EyesSee().Where(s => s.Label != "ground").GroupBy(s => s.Label).Select(g =>
            {
                Point near = g.Select(Centre).OrderBy(p => Math.Abs(p.X - me.X) + Math.Abs(p.Y - me.Y)).First();
                return g.Key + " x" + g.Count() + " nearest at " + near.X + "," + near.Y;
            }).ToList();
            return kinds.Count == 0 ? "" : "Her eyes see: " + string.Join("; ", kinds) + ".\n";
        }

        // A tooltip that names what is under the mouse is a free label: the look of that spot is learned, and its
        // picture kept so a trained detector can take over from colours later.
        private void Labelled(Point p, string label)
        {
            if (looks == null || string.IsNullOrEmpty(label)) return;
            try
            {
                using (var frame = Frame())
                {
                    int half = Math.Max(12, frame.Height / 45);
                    var box = Rectangle.Intersect(new Rectangle(p.X - half, p.Y - half, half * 2, half * 2), new Rectangle(0, 0, frame.Width, frame.Height));
                    if (box.Width < half || box.Height < half) return;
                    if (looks.Learn(label, Mean(frame, box))) Log("eyes-learned", new { label, looks = looks.Known });
                    string dir = Path.Combine(Shared("labels"), label.Replace(' ', '-'));
                    Directory.CreateDirectory(dir);
                    if (Directory.GetFiles(dir, "*.png").Length >= 200) return;
                    using (var crop = frame.Clone(box, PixelFormat.Format24bppRgb))
                        crop.Save(Path.Combine(dir, run + "-" + turn + "-" + p.X + "-" + p.Y + ".png"), ImageFormat.Png);
                }
            }
            catch (Exception e) { if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Label not kept: " + Short(e.Message, 100)); }
        }

        // Reading the terrain before a hover: plain grass, or a spot that looks like ground she has already
        // confirmed, holds no ore, so the mouse never stops there.
        private bool LooksBare(Bitmap frame, Point p)
        {
            int half = Math.Max(10, frame.Height / 54);
            var box = Rectangle.Intersect(new Rectangle(p.X - half, p.Y - half, half * 2, half * 2), new Rectangle(0, 0, frame.Width, frame.Height));
            if (box.Width < half || box.Height < half) return false;
            Color c = Mean(frame, box);
            if (c.G > c.R + 6 && c.G > c.B + 6) return true;
            return looks != null && looks.Nearest(c) == "ground";
        }

        private void MouseToBare()
        {
            Rectangle area = Computer.ClientArea(window);
            if (area.Width <= 0) return;
            Point spot = new Point(area.Width / 2, area.Height / 14);
            using (var frame = Frame())
                foreach (int ring in new[] { 5, 4, 3 })
                {
                    bool found = false;
                    foreach (var d in new[] { new Point(0, -1), new Point(1, -1), new Point(1, 0), new Point(1, 1), new Point(0, 1), new Point(-1, 1), new Point(-1, 0), new Point(-1, -1) })
                    {
                        var p = new Point(frame.Width / 2 + d.X * frame.Height / ring, frame.Height / 2 + d.Y * frame.Height / ring);
                        if (p.X > 40 && p.Y > 40 && p.X < frame.Width - 40 && p.Y < frame.Height - 40 && LooksBare(frame, p)) { spot = p; found = true; break; }
                    }
                    if (found) break;
                }
            Point pos = new Point(area.X + spot.X, area.Y + spot.Y);
            if (!area.Contains(pos) || Computer.WindowAt(pos) != window) return;
            try { Computer.ReflexBorrow(pos); System.Threading.Thread.Sleep(80); }
            finally { Computer.GiveBack(); }
        }

        private static Color Mean(Bitmap frame, Rectangle box)
        {
            long r = 0, g = 0, b = 0, n = 0;
            for (int y = box.Top; y < box.Bottom; y += 2)
                for (int x = box.Left; x < box.Right; x += 2)
                {
                    Color c = frame.GetPixel(x, y);
                    r += c.R; g += c.G; b += c.B; n++;
                }
            return n == 0 ? Color.Black : Color.FromArgb((int)(r / n), (int)(g / n), (int)(b / n));
        }

        // The world detector: what each labelled thing looks like (its mean colour from confirmed hovers), found again
        // in cells across a frame. Learned per game in the run folder; empty until a hover has taught it.
        internal sealed class WorldLooks : ISkillsDetector
        {
            private readonly string file;
            private readonly Dictionary<string, List<int[]>> samples;
            private readonly Dictionary<string, int[]> seeds = new Dictionary<string, int[]>();
            private readonly object gate = new object();

            internal WorldLooks(string file)
            {
                this.file = file;
                samples = new Dictionary<string, List<int[]>>();
                try
                {
                    if (File.Exists(file))
                        foreach (var kv in new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, List<int[]>>>(File.ReadAllText(file)) ?? new Dictionary<string, List<int[]>>())
                            samples[kv.Key] = kv.Value.Where(v => v != null && v.Length == 3).ToList();
                }
                catch (Exception) { samples.Clear(); }
            }

            public string Name { get { return "world looks"; } }

            internal object Known { get { lock (gate) return samples.ToDictionary(k => k.Key, k => k.Value.Count); } }

            internal string[] Labels { get { lock (gate) return samples.Keys.Concat(seeds.Keys).Distinct().ToArray(); } }

            // A starting look for a label, used only until a confirmed hover gives it real samples.
            internal void Seed(string label, Color c)
            {
                lock (gate) seeds[label] = new int[] { c.R, c.G, c.B };
            }

            // The label whose looks are nearest this colour, when near enough and clearly nearer than the next.
            internal string Nearest(Color c)
            {
                double d;
                return Match(Looks(), c.R, c.G, c.B, out d);
            }

            // Learned samples first; a seed stands in for a label nothing has taught yet, with a wider tolerance.
            private Dictionary<string, List<int[]>> Looks()
            {
                lock (gate)
                {
                    var now = samples.Where(k => k.Value.Count > 0).ToDictionary(k => k.Key, k => k.Value.ToList());
                    foreach (var kv in seeds) if (!now.ContainsKey(kv.Key)) now[kv.Key] = new List<int[]> { kv.Value };
                    return now;
                }
            }

            private string Match(Dictionary<string, List<int[]>> now, int cr, int cg, int cb, out double bestD)
            {
                string best = null;
                bestD = double.MaxValue;
                double second = double.MaxValue;
                foreach (var kv in now)
                {
                    double d = kv.Value.Min(s => Math.Sqrt((s[0] - cr) * (s[0] - cr) + (s[1] - cg) * (s[1] - cg) + (s[2] - cb) * (s[2] - cb)));
                    if (d < bestD) { second = bestD; bestD = d; best = kv.Key; }
                    else if (d < second) second = d;
                }
                bool seeded;
                lock (gate) seeded = best != null && !samples.ContainsKey(best);
                double near = seeded ? 30 : 18;
                // Near a sample, and clearly nearer than the next label.
                if (best != null && bestD < near && (second == double.MaxValue || second - bestD > 8)) { bestD = bestD / near; return best; }
                return null;
            }

            // A new sample of a label; true when it is the label's first.
            internal bool Learn(string label, Color c)
            {
                lock (gate)
                {
                    bool first = !samples.ContainsKey(label);
                    if (first) samples[label] = new List<int[]>();
                    samples[label].Add(new int[] { c.R, c.G, c.B });
                    if (samples[label].Count > 40) samples[label].RemoveAt(0);
                    File.WriteAllText(file, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(samples));
                    return first;
                }
            }

            // Cells whose mean colour is nearer one label's samples than any other's, and near enough.
            public List<SkillsSighting> Find(SkillsFrame frame)
            {
                var found = new List<SkillsSighting>();
                var now = Looks();
                if (now.Count == 0) return found;
                int cell = Math.Max(8, frame.Width / 40);
                for (int y = frame.Height / 10; y + cell <= frame.Height * 9 / 10; y += cell)
                    for (int x = 0; x + cell <= frame.Width; x += cell)
                    {
                        long r = 0, g = 0, b = 0, n = 0;
                        for (int yy = y; yy < y + cell; yy += 2)
                            for (int xx = x; xx < x + cell; xx += 2)
                            {
                                int i = yy * frame.Stride + xx * 4;
                                b += frame.Bgra[i]; g += frame.Bgra[i + 1]; r += frame.Bgra[i + 2]; n++;
                            }
                        int cr = (int)(r / n), cg = (int)(g / n), cb = (int)(b / n);
                        // Green cells are grass: never ore, so they are not read further.
                        if (cg > cr + 6 && cg > cb + 6) continue;
                        double bestD;
                        string best = Match(now, cr, cg, cb, out bestD);
                        if (best != null)
                            found.Add(new SkillsSighting { Label = best, Score = Math.Max(0, 1 - bestD), X = x, Y = y, Width = cell, Height = cell });
                    }
                return found;
            }
        }
    }
}
