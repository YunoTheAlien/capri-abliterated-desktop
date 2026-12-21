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
        private sealed class Survey
        {
            public Point player, home;
            public List<Point> danger = new List<Point>();
            public List<Point> ore = new List<Point>();
        }

        private static int D2(Point p, Point q)
        {
            int x = p.X - q.X, y = p.Y - q.Y;
            return x * x + y * y;
        }

        private static Point AveragePoint(List<Point> group)
        {
            return new Point((int)Math.Round(group.Average(p => p.X)), (int)Math.Round(group.Average(p => p.Y)));
        }

        private static IEnumerable<List<Point>> Groups(List<Point> dots, int radius)
        {
            // Keep sparse glyphs separate from neighbouring markers.
            var result = new List<List<Point>>();
            foreach (var dot in dots)
            {
                var group = result.FirstOrDefault(g => D2(g[0], dot) <= radius * radius);
                if (group == null) result.Add(new List<Point> { dot });
                else group.Add(dot);
            }
            return result;
        }

        private static Survey ReadSurvey(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Width != 1152 || b.Height < 510 || b.Height > 820) return null;
                var survey = new Survey();
                var gold = new List<Point>();
                var iron = new List<Point>();
                var cyan = new List<Point>();
                for (int y = b.Height / 10; y < b.Height * 9 / 10; y++)
                for (int x = b.Width * 27 / 100; x < b.Width * 73 / 100; x++)
                {
                    Color c = b.GetPixel(x, y);
                    var p = new Point(x, y);
                    if (c.R > 207 && c.G > 167 && c.B < 120) gold.Add(p);
                    if (c.R > 120 && c.R > c.G + 76 && c.R > c.B + 55) survey.danger.Add(p);
                    if (c.G > 135 && c.B > 145 && c.R < 100) cyan.Add(p);
                    if (c.R > 105 && c.R < 220 && c.G > 60 && c.G < 172 && c.R - c.G >= 22 &&
                        c.R - c.G < 80 && c.G > c.B + 8 && c.G < c.B + 56) iron.Add(p);
                }
                if (gold.Count > 450 || iron.Count > 2500 || cyan.Count > 3000) return null;
                var arrows = Groups(gold, 12).Where(g => g.Count >= 23 && g.Count <= 110).Select(AveragePoint).ToList();
                var bases = Groups(gold, 12).Where(g => g.Count >= 5 && g.Count <= 45)
                    .Select(AveragePoint).Where(p => cyan.Count(c => D2(c,p) < 82) >= 18).ToList();
                if (bases.Count != 1) return null;
                survey.home = bases[0];
                arrows.RemoveAll(p => D2(p, survey.home) < 100);
                if (arrows.Count != 1) return null;
                survey.player = arrows[0];
                foreach (var group in Groups(iron, 7).Where(g => g.Count >= 6 && g.Count <= 34))
                {
                    Point p = AveragePoint(group);
                    if (D2(p, survey.player) < 80 || D2(p, survey.home) < 80 ||
                        D2(p, new Point(b.Width / 2, b.Height / 2 + 10)) < 260 ||
                        survey.danger.Any(q => D2(q, p) < 80)) continue;
                    int rim = 0;
                    for (int i = -3; i <= 3; i++)
                    {
                        if (b.GetPixel(p.X + i, p.Y + 4).G < 55) rim++;
                        if (b.GetPixel(p.X + i, p.Y - 4).G < 55) rim++;
                    }
                    if (rim >= 7) survey.ore.Add(p);
                }
                return survey;
            }
        }

        private static int Ironium(Screen s)
        {
            var match = Regex.Match(s.Text, @"(?im)^\d+ Ironium stock (\d{1,4})/1850\b");
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        private static bool IronCue(Screen s)
        {
            return Preparing(s) && !RiftMap(s) && Has(s, @"\bironium ore\b") &&
                Has(s, @"\bexcavate\b") && Has(s, @"\b(spc|space)\b") && !Has(s, @"\bcarbonium ore\b");
        }

        private static string Toward(int dx, int dy)
        {
            return Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? "a" : "d") : (dy < 0 ? "w" : "s");
        }

        private static Point Shift(Point p, string key, int distance)
        {
            return new Point(p.X + (key == "a" ? -distance : key == "d" ? distance : 0),
                p.Y + (key == "w" ? -distance : key == "s" ? distance : 0));
        }

        private static int Clearance(Point p, Survey map)
        {
            return map.danger.Count == 0 ? 150 : (int)Math.Sqrt(map.danger.Min(q => D2(q, p)));
        }

        private static Point HomeOffset(Survey map)
        {
            return new Point(map.player.X - map.home.X, map.player.Y - map.home.Y);
        }

        private readonly List<Point> walked = new List<Point>();
        private string bearing;
        private int ironGoal, lastStock = -1, travelSteps;
        private bool homeward;

        private string SurveyDirection(Survey map, Point? marker)
        {
            Point pos = HomeOffset(map);
            var blocked = new HashSet<string>();
            if (walked.Count > 0 && D2(walked.Last(), pos) < 5 && bearing != null) blocked.Add(bearing);
            walked.Add(pos);
            if (Clearance(map.player, map) < 28 || D2(pos, Point.Empty) > 85 * 85 || travelSteps >= 10) homeward = true;
            if (homeward && D2(pos, Point.Empty) < 30 * 30) return null;
            int best = int.MinValue;
            string selected = null;
            foreach (var key in new[] { "s", "a", "d", "w" })
            {
                if (blocked.Contains(key) || !Bound(key)) continue;
                Point next = Shift(map.player, key, 13);
                int clearance = Clearance(next, map);
                if (clearance < 28 && clearance <= Clearance(map.player, map)) continue;
                int score;
                if (homeward) score = -D2(next, map.home);
                else if (marker.HasValue) score = -D2(next, marker.Value);
                else
                {
                    var dest = Shift(pos, key, 13);
                    int novelty = walked.Min(prev => D2(prev, dest));
                    score = Math.Min(65, clearance) * 2 + novelty + (key == bearing ? 26 : 0);
                }
                if (score > best) { best = score; selected = key; }
            }
            return selected;
        }

        private void MineIronium(Screen view)
        {
            int before = Ironium(view);
            var check = ReadNow();
            if (before < 0 || !IronCue(check) || Ironium(check) != before || !Bound("space"))
                throw new InvalidOperationException("Recheck Ironium site and count");
            MapKey("space", 3600, "Extract Ironium for the current plan");
            Screen one = ReadNow(), two = ReadNow();
            int first = Ironium(one), second = Ironium(two);
            Log("iron", new { before, first, second, ironGoal });
            if (!Preparing(one) || !Preparing(two) || !Increased(before, first, second))
                throw new InvalidOperationException("Ironium extraction not confirmed");
            lastStock = second;
            Learn("Ironium Ore", "hold Space at the excavation prompt", "Ironium rose from " + before + " to " + first + " then " + second, true);
            if (second >= ironGoal) homeward = true;
        }

        // Match the cyan objective pip to a unique destination on the live minimap.
        // Gold is the mech. The green secondary quest is a different destination.
        private sealed class Beacon
        {
            public Point player, target;
            public byte[] chart;
            public List<Point> possibleDrops = new List<Point>();
            public List<Point> danger = new List<Point>();
            public Point Delta { get { return new Point(target.X - player.X, target.Y - player.Y); } }
            public int Distance { get { return (int)Math.Round(Math.Sqrt(D2(player,target))); } }
            public int ClearanceAt(Point p)
            {
                return danger.Count == 0 ? 200 : (int)Math.Sqrt(danger.Min(q => D2(p,q)));
            }
        }

        // The explored base edge can glow cyan too. Its outline lacks a
        // filled core. Never choose between two solid mission markers.
        private static bool BeaconCore(List<Point> dots)
        {
            if (dots.Count < 8 || dots.Count > 100) return false;
            return dots.Any(p => dots.Count(q => Math.Abs(q.X-p.X) <= 1 && Math.Abs(q.Y-p.Y) <= 1) >= 7);
        }

        // Pin mission rows to the top and the minimap and bars to the bottom.
        // Keep waypoints in the same local space across window changes.
        private static bool SurveyLayout(Bitmap b)
        {
            return b.Width == 1152 && b.Height >= 648 && b.Height <= 1152;
        }

        private static Color BottomPixel(Bitmap b, int x, int y)
        {
            return b.GetPixel(x,b.Height - 648 + y);
        }

        private static Beacon ReadBeacon(byte[] jpeg)
        {
            return ReadRadar(jpeg,true);
        }

        // At landing there is no survey objective. The scrolling minimap can still
        // supply the player position, but cannot authorise mission progression.
        private static Beacon LandingRadar(byte[] jpeg)
        {
            return ReadRadar(jpeg,false);
        }

        private static Beacon ReadRadar(byte[] jpeg, bool requireTarget)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return null;
                int pip = 0;
                for (int x = 3; x <= 13; x++)
                for (int y = 9; y <= 20; y++)
                {
                    Color c = b.GetPixel(x,y);
                    if (c.G > 200 && c.B > 205 && c.R < 190) pip++;
                }
                if (requireTarget && pip < 18) return null;
                var gold = new List<Point>();
                var cyan = new List<Point>();
                var result = new Beacon();
                if (!requireTarget) result.chart = new byte[164*158];
                for (int y = 455; y < 613; y++)
                for (int x = 977; x < 1141; x++)
                {
                    Color c = BottomPixel(b,x,y);
                    var p = new Point(x,y);
                    if (!requireTarget)
                        result.chart[(y-455)*164+x-977] = (byte)(c.R > 110 || c.B > 153 ? 180 : Math.Max(0,Math.Min(20,(c.G+c.B-40)*2)));
                    if (c.R >= 190 && c.G >= 163 && c.B < 162 && c.G > c.B + 55) gold.Add(p);
                    if (c.G > 166 && c.B > 172 && c.G >= c.R + 35 && Math.Abs(c.G-c.B) < 49) cyan.Add(p);
                    if (c.R > 115 && c.R > c.G + 71 && c.R > c.B + 52) result.danger.Add(p);
                }
                if (gold.Count > 150 || cyan.Count > 200) return null;
                // The cross marking a dropped weapon is duller than the player arrow.
                var mechs = Groups(gold.Where(p => {
                    Color c = BottomPixel(b,p.X,p.Y);
                    return c.G >= 181 && c.G > c.B + 86;
                }).ToList(),8).Where(g => g.Count >= 6 && g.Count <= 38 &&
                    g.Count(p => BottomPixel(b,p.X,p.Y).G > 215 && BottomPixel(b,p.X,p.Y).R > 221) >= 3).ToList();
                result.danger = Groups(result.danger,3).Where(g => g.Count >= 2).SelectMany(g => g).ToList();
                var targets = Groups(cyan, 11).Where(g => BeaconCore(g) &&
                    g.Any(p => BottomPixel(b,p.X,p.Y).G > 230 && BottomPixel(b,p.X,p.Y).B > 235)).ToList();
                if (mechs.Count != 1 || requireTarget && targets.Count != 1) return null;
                result.player = AveragePoint(mechs[0]);
                if (requireTarget) result.target = AveragePoint(targets[0]);
                // A dull crossed marker is only a reason to take a detour.
                // Never use it to identify the mech, an enemy or the cause of death.
                foreach (var group in Groups(gold,8))
                {
                    if (group.Count < 8 || group.Count > 36 ||
                        group.Max(p => p.X) - group.Min(p => p.X) < 3 ||
                        group.Max(p => p.Y) - group.Min(p => p.Y) < 3) continue;
                    Point centre = AveragePoint(group);
                    if (D2(result.player,centre) <= 36) continue;
                    if (group.Count(p => { Color c = BottomPixel(b,p.X,p.Y); return c.G-c.B < 109; }) * 4 >= group.Count * 3)
                        result.possibleDrops.Add(centre);
                }
                return result;
            }
        }

        private static bool Saving(Screen s)
        {
            return Has(s, @"\bsav\s*ing\s+p\s*ro\s*gress\b");
        }

        private static bool SurveyHud(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && !Dropped(s) && !RiftMap(s) &&
                BaseStock(s) >= 0 && !Has(s, @"\b(under attack|taking damage|health low|critical damage|attack incoming|confirm|refund|sell building)\b");
        }

        private static bool SurveyTarget(Screen s, string objective)
        {
            return SurveyHud(s) && AbilityFor(objective) == "survey" &&
                Objectives(s.Text).Contains(objective, StringComparer.OrdinalIgnoreCase) &&
                s.Items.Any(i => i.Box.Top < s.Width * 25 / 1152 && Label(i).IndexOf(objective, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private string navigationGoal;
        private int exitAttempts, saveWaits;
        private string lastHeading;
        private Point lastDelta;
        private int searchMoves, stalls, badBeacon;
        private readonly List<Point> hazardous = new List<Point>();
        private readonly List<Point> traversed = new List<Point>();
        private readonly List<Tuple<Point,string>> barriers = new List<Tuple<Point,string>>();

        private string PendingSurvey(Screen view)
        {
            if (!SurveyHud(view)) return null;
            var options = Objectives(view.Text);
            if (!options.Any(o => AbilityFor(o) == "survey")) return null;
            string file = skillFile + ".gaps";
            if (!File.Exists(file) || new FileInfo(file).Length > 1048576) return null;
            foreach (var line in File.ReadLines(file).Reverse().Take(12))
            {
                var draft = json.Deserialize<Dictionary<string,object>>(line);
                string target = Field(draft,"objective");
                if (!options.Contains(target,StringComparer.OrdinalIgnoreCase)) continue;
                if (Field(draft,"capability") != "survey" || AbilityFor(target) != "survey") return null;
                // The first task actually shown on this HUD must match the coloured pip.
                return SurveyTarget(view,target) ? target : null;
            }
            return null;
        }

        private static bool SameBeacon(Beacon first, Beacon next)
        {
            return first != null && next != null && D2(first.player,next.player) <= 5 && D2(first.target,next.target) <= 5;
        }

        private string NavigationFile()
        {
            return WorkRecord("survey-" + SkillsLessons.Id(navigationGoal).Substring(0,12));
        }

        private void RecallRoute()
        {
            string file = NavigationFile();
            if (!File.Exists(file) || new FileInfo(file).Length > 262144) return;
            foreach (var line in File.ReadLines(file).Reverse().Take(256).Reverse())
            {
                string[] fields = line.Split(' ');
                int x, y;
                if (fields.Length != 3 || !int.TryParse(fields[0],out x) || !int.TryParse(fields[1],out y) ||
                    x < -170 || y < -170 || x > 170 || y > 170) continue;
                if (fields[2] == "danger") hazardous.Add(new Point(x,y));
                else if (fields[2] == "visit") traversed.Add(new Point(x,y));
                else if (Regex.IsMatch(fields[2], "^[wasd]$")) barriers.Add(Tuple.Create(new Point(x,y),fields[2]));
            }
            if (traversed.Count > 48) traversed.RemoveRange(0,traversed.Count-48);
            if (traversed.Count > 0) Log("recall", new { visits = traversed.Count, barriers = barriers.Count, risks = hazardous.Count });
        }

        private void RecordRoute(Point delta, string kind)
        {
            string file = NavigationFile();
            if (!File.Exists(file) || new FileInfo(file).Length < 262144)
                File.AppendAllText(file, delta.X + " " + delta.Y + " " + kind + Environment.NewLine);
        }

        private static int DetourCost(Beacon beacon, Point next)
        {
            if (beacon.possibleDrops.Count == 0) return 0;
            int distance = (int)Math.Sqrt(beacon.possibleDrops.Min(p => D2(p,next)));
            return Math.Max(0,19-distance) * 3;
        }

        // Plan on the minimap in objective-relative coordinates. Only
        // the first edge is ever executed. The next frame replans from
        // the measured position, even when a rock deflected the mech.
        private static string SurveyPath(Beacon map, string[] headings, string heading,
            List<Tuple<Point,string>> blocked, List<Point> risks, List<Point> visited, bool watchDrops)
        {
            if (map.Distance <= 5 || headings.Length == 0) return null;
            var open = new SortedSet<Tuple<int,int,Point>>();
            var cost = new Dictionary<Point,int>();
            var first = new Dictionary<Point,string>();
            var closed = new HashSet<Point>();
            int serial = 0;
            Point origin = map.Delta;
            open.Add(Tuple.Create(0,serial++,origin));
            cost[origin] = 0;
            while (open.Count != 0 && closed.Count < 4096)
            {
                var node = open.Min;
                open.Remove(node);
                var here = node.Item3;
                if (!closed.Add(here)) continue;
                if (D2(here,Point.Empty) <= 16) return first[here];
                Point current = new Point(map.target.X-here.X,map.target.Y-here.Y);
                foreach (string key in headings)
                {
                    if (blocked.Any(t => t.Item2 == key && D2(t.Item1,here) <= 9)) continue;
                    Point next = Shift(current,key,4);
                    Point dest = new Point(map.target.X-next.X,map.target.Y-next.Y);
                    if (closed.Contains(dest) || Math.Abs(dest.X) > 176 || Math.Abs(dest.Y) > 176) continue;
                    int clearance = map.ClearanceAt(next);
                    if (clearance < 9 && clearance <= map.ClearanceAt(current)) continue;
                    int risk = watchDrops ? DetourCost(map,next)/3 : 0;
                    foreach (Point p in risks)
                        risk = Math.Max(risk,16-(int)Math.Sqrt(D2(p,dest)));
                    int score = cost[here] + 4 + Math.Max(0,14-clearance)*2 + risk;
                    if (visited.Any(p => D2(p,dest) < 6)) score += 2;
                    if (here == origin && heading != null)
                        score += key == heading ? 0 : key == Reverse(heading) ? 5 : 1;
                    int previous;
                    if (cost.TryGetValue(dest,out previous) && previous <= score) continue;
                    cost[dest] = score;
                    first[dest] = here == origin ? key : first[here];
                    int distance = Math.Max(0,Math.Abs(dest.X)+Math.Abs(dest.Y)-5);
                    open.Add(Tuple.Create(score+distance,serial++,dest));
                }
            }
            return null;
        }

        private string DirectionFor(Beacon beacon)
        {
            Point delta = beacon.Delta;
            if (lastHeading != null)
            {
                int advance = D2(lastDelta,delta);
                if (advance < 5)
                {
                    barriers.Add(Tuple.Create(lastDelta,lastHeading));
                    RecordRoute(lastDelta,lastHeading);
                    stalls++;
                    Log("blocked-route", new { lastHeading, delta.X, delta.Y, stalls });
                }
                else stalls = 0;
            }
            traversed.Add(delta);
            RecordRoute(delta,"visit");
            var directions = new[] { "d", "w", "s", "a" }.Where(Bound).ToArray();
            return SurveyPath(beacon,directions,lastHeading,barriers,hazardous,traversed,priorAttack);
        }

        // Ammo text flickers and hits can land without a warning. Read both bars
        // directly and wait for full bars and normal controls before moving.
        private static int BarFill(Bitmap b, bool shield)
        {
            int fill = 0;
            for (int x = 211; x <= 305; x++)
            {
                Color c = BottomPixel(b,x,shield ? 562 : 583);
                if (shield ? c.B > 145 && c.G > c.R + 55 :
                    c.G > 95 && c.G > c.R + 60 && c.G > c.B + 35) fill++;
            }
            return fill;
        }

        // The small dash caption is clipped in darkness. Independent
        // melee speed and loaded magazine readings also identify both slots.
        private static bool ValidMagazine(string text)
        {
            var match = Regex.Match(text,@"^(\d{1,3})\s*/\s*(\d{1,3})$");
            if (!match.Success) return false;
            int capacity = int.Parse(match.Groups[2].Value);
            return capacity >= 2 && int.Parse(match.Groups[1].Value) <= capacity;
        }

        private static bool HasMagazine(Screen s)
        {
            if (Has(s,@"\b(240\s*/\s*240|18\s*/\s*18)\b")) return true;
            return Regex.Matches(s.Text,@"(?im)^\d+ Magazine (.+?)\r?$").Cast<Match>()
                .Any(m => ValidMagazine(m.Groups[1].Value));
        }

        // Either hand can be empty or hold a melee weapon. Count the
        // small gold infinity marks only inside the two ammo fields.
        private static bool InfiniteSlot(Bitmap b, int start)
        {
            int left = 0, right = 0, bridge = 0, count = 0;
            for (int y = 584; y <= 589; y++)
            for (int dx = 0; dx < 15; dx++)
            {
                Color c = BottomPixel(b,start+dx,y);
                if (c.R <= 113 || c.R <= c.B+32 || c.G <= c.B+9) continue;
                count++;
                if (dx <= 5) left++;
                if (dx >= 9) right++;
                if (dx >= 6 && dx <= 8 && y >= 585 && y <= 588) bridge++;
            }
            return count >= 22 && count <= 54 && left >= 4 && right >= 5 && bridge >= 3;
        }

        private static bool RedEdge(Bitmap b)
        {
            int red = 0;
            for (int x = 0; x < 8; x++)
            for (int y = 620; y <= 624; y++)
            {
                Color c = BottomPixel(b,x,y);
                if (c.R > 82 && c.R > c.G+65 && c.R > c.B+58) red++;
            }
            return red >= 30;
        }

        private static bool GearHud(byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length < 64) return false;
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b) || !InfiniteSlot(b,35)) return false;
                int blue = 0;
                for (int x = 167; x <= 174; x++)
                for (int y = 558; y <= 565; y++)
                {
                    Color c = BottomPixel(b,x,y);
                    if (c.G > 110 && c.B > 120 && c.B > c.R+68) blue++;
                }
                return blue >= 27 && (InfiniteSlot(b,113) || RedEdge(b));
            }
        }

        private static bool CombatSlots(Screen s)
        {
            if (Has(s,@"\b(build cost|additional storage|requirements)\b")) return false;
            bool rate = Has(s,@"\b16\s*/\s*sec\b");
            bool magazine = HasMagazine(s);
            return rate && magazine || (rate || magazine) && Has(s,@"\bLSHIFT\b") || GearHud(s.Jpeg);
        }

        private static bool Exposed(Screen s)
        {
            if (!SurveyHud(s) || Saving(s) || !CombatSlots(s)) return false;
            using (var stream = new MemoryStream(s.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b) || BarFill(b,true) >= 60) return false;
                // Low health turns amber, then red. Confirm the coloured heart
                // for a critical reading where the bar can all but disappear.
                Color heart = BottomPixel(b,171,582);
                return BarFill(b,false) >= 5 || heart.R > 142 && heart.B < 120;
            }
        }

        // Measure the filled part of the health bar including its amber
        // and red states. The empty rail stays dark.
        private static int Vitality(Screen s, bool requireItem, bool underFire = false)
        {
            if ((!SurveyHud(s) && !LandingHud(s)) || Saving(s) || !CombatSlots(s)) return -1;
            using (var stream = new MemoryStream(s.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b) || !underFire && BarFill(b,true) < 80) return -1;
                if (requireItem)
                {
                    int green = 0;
                    bool tinted = RedEdge(b);
                    for (int y = 606; y < 623; y++)
                    for (int x = 12; x < 30; x++)
                    {
                        Color c = BottomPixel(b,x,y);
                        if (tinted ? c.G > 44 && c.G > c.B + 21 && c.R < 138 :
                            c.G > 150 && c.G > c.R + 75 && c.G > c.B + 35) green++;
                    }
                    if (green < 95) return -1;
                }
                // The bright red tail lingers behind the actual green or
                // amber bar after damage. A grey flash is not zero health.
                int live = 0, red = 0;
                for (int x = 208; x <= 307; x++)
                {
                    Color c = BottomPixel(b,x,583);
                    if (c.G > 98 && c.G > c.B + 40) live++;
                    else if (c.R > 142 && c.B < 96) red++;
                }
                return live > 0 ? live : red > 0 ? red : -1;
            }
        }

        private static bool RepairReady(int first, int before, bool emergency)
        {
            if (first < 1 || before < 1 || first > 81 || before > 78) return false;
            return emergency ? before <= 65 && before <= first + 2 && first-before <= 28 : Math.Abs(first-before) <= 3;
        }

        private readonly System.Diagnostics.Stopwatch sinceRepair = new System.Diagnostics.Stopwatch();
        private int repairs;
        private bool repairObserved, repairCooldownKnown;
        private static bool CanRepeatRepair(int count, bool verified, long elapsed)
        {
            return count == 0 || count < 3 && verified && elapsed >= 25000;
        }
        private bool TryRepair(Screen view, Screen fresh)
        {
            string slot;
            if (!bindings.TryGetValue(49,out slot) || slot != "_skill_action_1" || !SurveyTarget(fresh,navigationGoal)) return false;
            bool emergency = Exposed(view) && Exposed(fresh);
            int first = Vitality(view,true,emergency), before = Vitality(fresh,true,emergency);
            if (!RepairReady(first,before,emergency)) return false;
            if (repairs >= 3)
            {
                Log("checkpoint",new { objective = "Check remaining repairs and health", before, repairs });
                missionCheckpoint = true;
                return true;
            }
            if (!CanRepeatRepair(repairs,repairObserved && repairCooldownKnown,sinceRepair.ElapsedMilliseconds)) return false;
            repairs++;
            sinceRepair.Restart();
            repairObserved = false;
            string method = emergency ? "use the verified green heart skill under fire" : "use the verified green heart skill after shield recovery";
            bool recalled = emergency && PriorHeart();
            MapKey("1",95,recalled ? "Repeat emergency repair after checking the heart and skill slot" : method);
            int streak = 0;
            for (int sample = 0; sample < 7; sample++)
            {
                var check = ReadNow();
                if (Defeat(check)) { ReviewDefeat(check); missionCheckpoint = true; return true; }
                int after = Vitality(check,false,emergency);
                Log("healing",new { before, after, repairs, observed = check.Text });
                if (!SurveyTarget(check,navigationGoal) || !emergency && Exposed(check) || Dropped(check)) break;
                if (emergency && after >= 0 && after < before) break;
                streak = after >= before + 6 ? streak + 1 : 0;
                if (streak >= 2)
                {
                    repairObserved = true;
                    Learn("Mech repair",method,
                        "health bar rose from " + before + "% to " + after + "%",true);
                    if (after > 78 && !emergency) missionCheckpoint = true;
                    return true;
                }
                Thread.Sleep(260);
            }
            Log("checkpoint",new { objective = "Health gain unconfirmed. Recheck equipped item", before, repairs });
            if (!emergency) missionCheckpoint = true;
            return true;
        }

        // Resolve the actual Prologue loadout before an excursion. This
        // ability is centred on the mech. It needs no aim or world click.
        private static bool EmergencyLoadout(string loadout, string item)
        {
            const string equip = @"key\s+""item""\s+value\s+""items/skills/emergency_explosion_standard_item""\s*\}\s*StringData\s*\{\s*key\s+""hand""\s+value\s+""USABLE_2""";
            if (!Regex.IsMatch(loadout,equip)) return false;
            var definitions = Regex.Split(item,@"\bEntityBlueprint\s*\{")
                .Where(e => Regex.IsMatch(e,@"^\s*name\s+""items/skills/emergency_explosion_standard_item""")).ToArray();
            return definitions.Length == 1 &&
                Regex.IsMatch(definitions[0],@"\bcooldown\s+""20""") &&
                Regex.IsMatch(definitions[0],@"\bicon\s+""gui/hud/items_icons/skills/emergency_explosion""") &&
                Regex.IsMatch(definitions[0],@"\batt\s+string:""be_body_upper""");
        }

        private bool emergencyAvailable, emergencyTried;
        private bool EmergencyReference()
        {
            string key;
            if (!bindings.TryGetValue(50,out key) || key != "_skill_action_2") return false;
            using (var pack = System.IO.Compression.ZipFile.OpenRead(Path.Combine(root,@"packs\00_win_data.zip")))
            {
                var loadout = pack.GetEntry("logic/loadout/player_loadout_prologue.logic");
                var item = pack.GetEntry("entities/items/skills/emergency_explosion.ent");
                if (loadout == null || item == null || loadout.Length > 524288 || item.Length > 131072) return false;
                using (var a = new StreamReader(loadout.Open()))
                using (var b = new StreamReader(item.Open()))
                    if (!EmergencyLoadout(a.ReadToEnd(),b.ReadToEnd())) return false;
                var repair = pack.GetEntry("entities/items/consumables/repair.ent");
                if (repair != null && repair.Length <= 131072)
                using (var reader = new StreamReader(repair.Open()))
                {
                    string reference = reader.ReadToEnd();
                    if (Regex.IsMatch(reference,@"name\s+""items/consumables/repair_superior""[^}]*cooldown\s+""25"""))
                    {
                        repairCooldownKnown = true;
                        string wait = "Prologue repair. " + repair.FullName +
                            " lists a 25 second cooldown for superior repair. Recheck the heart and health after it expires.";
                        if (!File.ReadAllText(FileAt("research.md")).Contains(wait))
                            File.AppendAllText(FileAt("research.md"),"\n\n" + wait + "\n",Utf8);
                    }
                }
                string note = "Prologue emergency skill. " + loadout.FullName + " and " + item.FullName +
                    " put Emergency Explosion in slot 2 on the mech with a 20 second cooldown. Check the ring and shield before use. A cooldown alone cannot prove damage or survival.";
                if (!File.ReadAllText(FileAt("research.md")).Contains(note))
                    File.AppendAllText(FileAt("research.md"),"\n\n" + note + "\n",Utf8);
                return true;
            }
        }

        // Verify the bright broken ring and dark space inside the icon.
        // A dimmed slot is evidence of activation only after a known press.
        private static int EmergencyIcon(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return -1;
                bool tinted = RedEdge(b);
                int gold = 0, left = 0, right = 0, inside = 0, crown = 0;
                for (int y = 604; y <= 626; y++)
                for (int x = 44; x <= 68; x++)
                {
                    Color c = BottomPixel(b,x,y);
                    if (tinted ? c.R <= 125 || c.G <= 70 || c.R <= c.B+48 || c.G <= c.B+14 :
                        c.R <= 166 || c.G <= 116 || c.R <= c.B+70 || c.G <= c.B+32) continue;
                    gold++;
                    if (y <= 609 && x >= 49 && x <= 62) crown++;
                    if (y < 611 || y > 618) continue;
                    if (x < 50) left++;
                    if (x >= 61) right++;
                    if (x >= 50 && x <= 53) inside++;
                }
                if (gold <= 48) return tinted ? -1 : 0;
                return gold >= (tinted ? 120 : 138) && gold <= 280 && left >= (tinted ? 13 : 18) &&
                    right >= 14 && inside <= 9 && crown >= 16 ? 1 : -1;
            }
        }

        private bool TryEmergency(Screen view, Screen fresh)
        {
            if (!emergencyAvailable || emergencyTried || !Exposed(view) || !Exposed(fresh) ||
                !SurveyTarget(view,navigationGoal) || !SurveyTarget(fresh,navigationGoal) ||
                EmergencyIcon(view.Jpeg) != 1 || EmergencyIcon(fresh.Jpeg) != 1) return false;
            int before = Vitality(fresh,false,true);
            if (before <= 65) return false;
            emergencyTried = true;
            MapKey("2",90,"Test equipped emergency skill after sustained shield loss");
            int matches = 0;
            for (int i = 0; i < 2; i++)
            {
                var check = ReadNow();
                if (Defeat(check)) { ReviewDefeat(check); missionCheckpoint = true; return true; }
                if (Dropped(check)) { Log("warning",new { observed = check.Text }); ObserveLoss(check); return true; }
                int icon = EmergencyIcon(check.Jpeg);
                int health = Vitality(check,false,true);
                Log("emergency", new { before, health, icon, observed = check.Text });
                if (!SurveyTarget(check,navigationGoal) || health <= 0 || icon != 0) break;
                matches++;
            }
            Learn("Emergency skill","use the equipped yellow ring after shield loss",
                matches == 2 ? "slot dimmed in two readings, check health and retreat" : "cooldown unconfirmed",matches == 2);
            return true;
        }

        private int dodges;
        private string evasion;
        private bool Evade(Screen first, Screen fresh)
        {
            if (!Exposed(first) || !Exposed(fresh) || !SurveyTarget(fresh,navigationGoal)) return false;
            Log("damage",new { issue = "Shield depleted while surveying", observed = fresh.Text, lastHeading });
            if (dodges >= 4)
            {
                Learn("Survey escape", "alternate " + evasion + " with a sidestep", "shield still depleted after four moves",false);
                coverSamples = 1;
                return true;
            }
            if (dodges == 0)
            {
                // Step back if we were moving. Otherwise put distance between
                // the mech and the last hazardous approach to this marker.
                var map = ReadBeacon(fresh.Jpeg) ?? ReadBeacon(first.Jpeg);
                evasion = lastHeading != null ? Reverse(lastHeading) : map == null ? null :
                    Toward(-map.Delta.X,-map.Delta.Y);
                if (map != null || outbound.Count > 0)
                {
                    var risk = map == null ? outbound.Peek() : map.Delta;
                    RecordRoute(risk,"danger");
                    Log("exposure",new { risk.X, risk.Y, estimate = map == null });
                }
            }
            if (evasion == null || !Bound(evasion)) return false;
            string key = dodges % 2 == 0 ? evasion : (evasion == "s" || evasion == "w" ? "a" : "s");
            if (!Bound(key)) return false;
            dodges++;
            MapKey(key,940,"Disengage after repeated shield loss");
            var moved = ReadNow();
            Log("observed",new { action = "evade", target = key, observed = moved.Text });
            if (Defeat(moved)) { ReviewDefeat(moved); missionCheckpoint = true; }
            return true;
        }

        private static bool SurveyMech(Screen view)
        {
            if (Saving(view) || !CombatSlots(view)) return false;
            using (var stream = new MemoryStream(view.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return false;
                return BarFill(b,true) > 78 && BarFill(b,false) > 78;
            }
        }

        private static bool ConstructionBar(Screen view)
        {
            if (MechHud(view)) return false;
            if (Has(view, @"\bbuild cost\b")) return true;
            using (var stream = new MemoryStream(view.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return false;
                int icons = 0, selected = 0;
                foreach (int centre in new[] { 465, 509, 552, 595, 638, 681 })
                {
                    int glow = 0, gold = 0;
                    for (int x = centre - 16; x <= centre + 16; x++)
                    for (int y = 610; y < 643; y++)
                    {
                        Color c = BottomPixel(b,x,y);
                        if (c.G > 185 && c.B > 231) glow++;
                        if (c.R > 195 && c.G > 110 && c.B < 96) gold++;
                    }
                    if (glow >= 50) icons++;
                    if (gold >= 130) selected++;
                }
                return icons >= 4 && selected == 1;
            }
        }

        // A threat icon can obscure the middle of the first row. Match
        // both ends of a known objective on that row only for retreat.
        private static bool RetreatHeading(Screen s, string objective)
        {
            var top = s.Items.Where(i => i.Box.Top < s.Width * 25 / 1152).Select(Label).ToArray();
            if (top.Any(t => t.IndexOf(objective,StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (objective.Length < 36 || AbilityFor(objective) != "survey") return false;
            string start = objective.Substring(0,16);
            string end = objective.Substring(objective.Length-15);
            return top.Any(t => t.IndexOf(start,StringComparison.OrdinalIgnoreCase) >= 0) &&
                top.Any(t => t.TrimEnd('.').EndsWith(end,StringComparison.OrdinalIgnoreCase));
        }

        private static bool SurveyAlert(Screen s, string objective)
        {
            return !Unsafe(s) && !Defeat(s) && !Dropped(s) && !RiftMap(s) && BaseStock(s) >= 0 &&
                Has(s, @"\b(attack incoming|incoming attack|under attack)\b") &&
                !Has(s, @"\b(build cost|confirm|refund|sell building|saving progress)\b") &&
                CombatSlots(s) && RetreatHeading(s,objective);
        }

        // Retrace only movement observed in this run. A threat behind the
        // mech or a failed step cancels the manoeuvre.
        private static string RetreatDirection(Beacon map, Point previous)
        {
            int dx = map.Delta.X - previous.X, dy = map.Delta.Y - previous.Y;
            if (Math.Max(Math.Abs(dx),Math.Abs(dy)) < 2 || dx*dx + dy*dy > 49) return null;
            string key = Toward(dx,dy);
            int next = map.ClearanceAt(Shift(map.player,key,4));
            return next < 9 && next <= map.ClearanceAt(map.player) ? null : key;
        }

        private readonly Stack<Point> outbound = new Stack<Point>();

        private bool priorAttack;
        private int shelterTurns, retreatMoves, clearFrames;
        private Point? returnPoint;
        private int returnDistance;

        private static bool RouteBack(Screen view, string objective)
        {
            return CombatSlots(view) && !Saving(view) &&
                (SurveyAlert(view,objective) || SurveyHud(view) && RetreatHeading(view,objective));
        }

        // Skip blocked movements that never actually changed the map position.
        // Do not jump a gap or move closer to a nearby threat.
        private static Point? PreviousPosition(Beacon map, Stack<Point> history)
        {
            while (history.Count > 0)
            {
                var previous = history.Pop();
                if (D2(map.Delta,previous) <= 2) continue;
                if (RetreatDirection(map,previous) != null) return previous;
                break;
            }
            return null;
        }

        private bool TryRetreat(Screen view, Screen again)
        {
            if (!SurveyAlert(view,navigationGoal) || !SurveyAlert(again,navigationGoal)) return false;
            Log("alert", new { issue = "Attack during survey", observed = again.Text });
            if (outbound.Count > 0) RecordRoute(outbound.Peek(),"danger");
            return Shelter(view,again);
        }

        // This is an active play phase. Each return movement consumes a turn.
        // A disappearing alert does not mean that we are safe. Follow only
        // previously verified positions, inspecting the mech between steps.
        private bool Shelter(Screen view, Screen again)
        {
            shelterTurns++;
            if (Defeat(again)) { ReviewDefeat(again); missionCheckpoint = true; return true; }
            if (Dropped(again))
            {
                Log("warning",new { observed = again.Text });
                ObserveLoss(again);
                return true;
            }
            if (!RouteBack(view,navigationGoal) || !RouteBack(again,navigationGoal) || shelterTurns > 22)
            {
                Log("checkpoint",new { objective = "Recheck shelter and controls", shelterTurns, observed = again.Text });
                Watch(18,true);
                missionCheckpoint = true;
                return true;
            }
            if (TryRepair(view,again) || TryEmergency(view,again)) return true;
            var map = ReadBeacon(again.Jpeg);
            bool stable = SameBeacon(ReadBeacon(view.Jpeg),map);
            if (stable && returnPoint.HasValue)
            {
                int remaining = D2(map.Delta,returnPoint.Value);
                Log("return-check", new { remaining, returnDistance, retreatMoves, observed = view.Text });
                if (remaining >= returnDistance) outbound.Clear();
                returnPoint = null;
            }
            if (stable && priorAttack && retreatMoves < 10 && outbound.Count > 0)
            {
                var previous = PreviousPosition(map,outbound);
                if (previous.HasValue)
                {
                    Point past = previous.Value;
                    string key = RetreatDirection(map,past);
                    if (key != null && Bound(key))
                    {
                        returnPoint = past;
                        returnDistance = D2(map.Delta,past);
                        retreatMoves++;
                        Log("retreat",new { step = retreatMoves, key, past.X, past.Y });
                        MapKey(key,720,"Retrace a recent step after the attack warning");
                        return true;
                    }
                }
            }
            if (!SurveyAlert(view,navigationGoal) && !SurveyAlert(again,navigationGoal) &&
                SurveyMech(view) && SurveyMech(again)) clearFrames++;
            else clearFrames = 0;
            Log("shelter", new { retreatMoves, clearFrames, stable, observed = again.Text });
            if (clearFrames >= 6)
            {
                Log("checkpoint",new { objective = "Reassess survey after retreat", retreatMoves });
                missionCheckpoint = true;
            }
            return true;
        }

        private void ObserveLoss(Screen view)
        {
            File.WriteAllBytes(FileAt("warning-" + run + ".jpg"),view.Jpeg);
            if (outbound.Count > 0) RecordRoute(outbound.Peek(),"danger");
            Watch(28,true);
            missionCheckpoint = true;
        }

        // Continue checking the repair slot during an active retreat.
        // Never send input from passive watch or when the mission changes.
        private int coverSamples, coverLow = 101;
        private bool CheckCover(Screen view)
        {
            int health = Vitality(view,false,true);
            if (health > 0) coverLow = Math.Min(health,coverLow);
            Log("survival", new { sample = coverSamples, health, lowest = coverLow });
            Log("watch",new { sample = coverSamples, objective = "Check cover", observed = view.Text });
            if (++coverSamples > 24 || !SurveyTarget(view,navigationGoal))
            {
                Watch(28,true);
                missionCheckpoint = true;
                return true;
            }
            if (health > 0 && health <= 78)
            {
                var confirm = ReadNow();
                if (TryRepair(view,confirm)) return true;
            }
            clearFrames = SurveyMech(view) ? clearFrames + 1 : 0;
            if (clearFrames >= 3)
            {
                Log("checkpoint",new { objective = "Shield and health recovered in cover", health });
                missionCheckpoint = true;
            }
            return true;
        }

        private bool FollowSurvey(Screen view)
        {
            if (navigationGoal == null)
            {
                navigationGoal = PendingSurvey(view);
                if (navigationGoal == null) return false;
                string warning = Incident("attack");
                priorAttack = warning.Length > 0;
                emergencyAvailable = priorAttack && EmergencyReference();
                Log("equipment",new { emergencyAvailable });
                Log("survey-memory",new { navigationGoal, priorAttack, warning, lastDefeat = Incident("defeat") });
                Log("recall", "Check the primary survey marker for " + navigationGoal);
                RecallRoute();
            }
            if (coverSamples > 0) return CheckCover(view);
            if (shelterTurns > 0) return Shelter(view,ReadNow());
            if (Saving(view))
            {
                if (++saveWaits > 6) throw new InvalidOperationException("Autosave still in progress");
                Log("waiting","Autosave in progress. Recheck controls.");
                Thread.Sleep(1250);
                return true;
            }
            if (!SurveyTarget(view,navigationGoal))
            {
                var again = ReadNow();
                if (Defeat(again)) { ReviewDefeat(again); missionCheckpoint = true; return true; }
                if (Dropped(again))
                {
                    Log("warning",new { observed = again.Text });
                    ObserveLoss(again);
                    return true;
                }
                if (Saving(again) || SurveyTarget(again,navigationGoal)) return true;
                if (TryRetreat(view,again)) return true;
                Log("checkpoint", new { objective = "Survey HUD changed. Confirm the new objective", searchMoves, observed = again.Text });
                if (dodges > 0 || emergencyTried || Exposed(view) || Exposed(again)) Watch(35,true);
                missionCheckpoint = true;
                return true;
            }
            if (ConstructionBar(view))
            {
                var check = ReadNow();
                if (++exitAttempts > 2 || searchMoves > 0 || !SurveyTarget(check,navigationGoal) || !ConstructionBar(check) ||
                    !bindings.ContainsKey(162) || bindings[162] != "enter_build_mode")
                    throw new InvalidOperationException("Recheck construction toolbar before navigation");
                MapKey("ctrl", 100, "Leave construction before following the primary marker");
                return true;
            }

            var before = ReadBeacon(view.Jpeg);
            var fresh = ReadNow();
            var map = ReadBeacon(fresh.Jpeg);
            // The marker pulses. A dim sample never authorises movement. Retry
            // against the first valid frame, always requiring a fresh match.
            for (int attempt = 0; attempt < 4 && !SameBeacon(before,map) && SurveyMech(view); attempt++)
            {
                if (!SurveyTarget(fresh,navigationGoal) || !SurveyMech(fresh)) break;
                if (map != null) { before = map; view = fresh; }
                fresh = ReadNow();
                map = ReadBeacon(fresh.Jpeg);
            }
            if (Dropped(fresh))
            {
                Log("warning",new { observed = fresh.Text });
                ObserveLoss(fresh);
                return true;
            }
            if (Saving(fresh)) return true;
            if (TryRepair(view,fresh) || TryEmergency(view,fresh) || Evade(view,fresh))
            {
                badBeacon = 0;
                return true;
            }
            if (dodges > 0 && SurveyMech(view) && SurveyMech(fresh))
            {
                Log("checkpoint", new { objective = "Recovered after disengagement", dodges, observed = fresh.Text });
                missionCheckpoint = true;
                return true;
            }
            saveWaits = 0;
            if (!SurveyTarget(fresh,navigationGoal) || !SurveyMech(view) || !SurveyMech(fresh) || !SameBeacon(before,map))
            {
                Log("unclear", new { issue = "Recheck minimap, mission and mech", marker = SameBeacon(before,map), initial = before != null, next = map != null, first = SurveyMech(view), second = SurveyMech(fresh), mission = SurveyTarget(fresh,navigationGoal), observed = fresh.Text });
                if (++badBeacon >= 5)
                {
                    if (dodges > 0 || emergencyTried || Exposed(view) || Exposed(fresh))
                    {
                        coverSamples = 1;
                        return true;
                    }
                    throw new InvalidOperationException("No stable marker and mech controls");
                }
                return true;
            }
            badBeacon = 0;
            // Require stationary markers in both frames before routing around them.
            map.possibleDrops.RemoveAll(p => !before.possibleDrops.Any(q => D2(p,q) <= 5));
            string key = DirectionFor(map);
            int clearance = map.ClearanceAt(map.player);
            var delta = map.Delta;
            Log("waypoint", new { delta.X, delta.Y, map.Distance, clearance, key, searchMoves, stalls, detours = map.possibleDrops.Count });
            if (key == null || map.Distance <= 5 || clearance < 6 || stalls >= 4 || searchMoves >= 32)
            {
                Log("checkpoint", new { objective = "Check survey destination and local threats", map.Distance, clearance, stalls, observed = fresh.Text });
                missionCheckpoint = true;
                return true;
            }
            outbound.Push(delta);
            lastHeading = key;
            lastDelta = delta;
            searchMoves++;
            MapKey(key, map.Distance <= 13 ? 410 : priorAttack && clearance < 20 ? 520 : 830, "Follow verified mission beacon");
            var moved = ReadNow();
            Log("observed", new { action = "move", target = key, observed = moved.Text });
            if (Defeat(moved)) { ReviewDefeat(moved); missionCheckpoint = true; }
            return true;
        }

        private bool Explore(Screen view)
        {
            if (!Preparing(view) || StageAvailable(view) || !bindings.ContainsKey(9) || bindings[9] != "rift_map") return false;
            if (ironGoal == 0)
            {
                if (!File.Exists(skillFile + ".requirements") || !Recall().Contains("Ironium Ore legend, deposit location unconfirmed")) return false;
                var stored = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(skillFile + ".requirements"));
                var inputs = stored["inputs"] as Dictionary<string, object>;
                var cap = stored["capacity"] as Dictionary<string, object>;
                if (inputs == null || cap == null || Number(inputs, "towers") != OutstandingFor(view, "sentinel") ||
                    Number(inputs, "walls") != OutstandingFor(view, "wall") || Number(cap, "missingIronium") <= 0 ||
                    Ironium(view) != Number(cap, "ironium")) return false;
                ironGoal = Number(cap, "neededIronium");
                if (ironGoal < 1 || ironGoal > 1850) throw new InvalidDataException("Stale ore target");
                Log("recall", "Survey the edges of explored terrain and keep headquarters in range.");
            }
            if (Ironium(view) >= ironGoal || lastStock >= ironGoal) homeward = true;
            if (!homeward && IronCue(view)) { MineIronium(view); return true; }
            if (!Preparing(ReadNow())) throw new InvalidOperationException("Mission changed");
            MapKey("tab", 100, "Check position, ore and nearby enemies");
            Thread.Sleep(520);
            var first = ReadNow();
            var second = ReadNow();
            File.WriteAllBytes(FileAt("route.jpg"), second.Jpeg);
            if (!RiftMap(first) || !RiftMap(second)) throw new InvalidOperationException("Survey map unavailable");
            var earlier = ReadSurvey(first.Jpeg);
            var map = ReadSurvey(second.Jpeg);
            MapKey("tab", 100, "Return to the field");
            Thread.Sleep(490);
            if (map == null || earlier == null || D2(HomeOffset(earlier), HomeOffset(map)) > 16)
                throw new InvalidOperationException("Player or base not identified consistently");
            var field = ReadNow();
            if (!Preparing(field) || RiftMap(field)) throw new InvalidOperationException("Field changed after map");
            if (!homeward && IronCue(field)) { MineIronium(field); return true; }
            Point? marker = map.ore.Where(p => earlier.ore.Any(q => D2(q, p) <= 9))
                .OrderBy(p => D2(p, map.player)).Select(p => (Point?)p).FirstOrDefault();
            var offset = HomeOffset(map);
            string key = SurveyDirection(map, marker);
            Log("route", new { offset.X, offset.Y, clearance = Clearance(map.player, map), marker = marker.ToString(), key, homeward, stock = Ironium(field) });
            if (key == null || travelSteps >= 19)
            {
                Log("checkpoint", new { objective = "Reassess survey at current position", ironGoal, stock = Ironium(field) });
                missionCheckpoint = true;
                return true;
            }
            int ms = marker.HasValue && !homeward ? Math.Max(170, Math.Min(730, (int)Math.Sqrt(D2(map.player, marker.Value)) * 40)) : 800;
            bearing = key;
            travelSteps++;
            MapKey(key, ms, homeward ? "Approach headquarters" : marker.HasValue ? "Approach ore candidate" : "Explore a clear edge");
            var moved = ReadNow();
            Log("observed", new { action = "move", target = key, observed = moved.Text });
            if (Defeat(moved)) { ReviewDefeat(moved); missionCheckpoint = true; }
            return true;
        }
    }
}
