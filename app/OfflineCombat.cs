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
        private bool drill;
        private static bool StoryDrill(string intent)
        {
            return Regex.IsMatch(intent,@"(?i)\bsingle-player story campaign\b") &&
                Regex.IsMatch(intent,@"(?i)\battack and explore only\b") &&
                !Regex.IsMatch(intent,@"(?i)\b(prologue|multiplayer|co-op)\b");
        }

        // Keep randomized rolls separate from the base. Missing fields are unknown.
        private static string WeaponField(string body, string key)
        {
            var match = Regex.Match(body, "(?m)^[ \\t]*" + key + "[ \\t]+\"([A-Za-z0-9_.-]+)\"");
            return match.Success ? match.Groups[1].Value : "";
        }

        private static IEnumerable<string> WeaponTable(string text)
        {
            foreach (Match weapon in Regex.Matches(text, @"(?ms)^items/weapons/([a-z0-9_]+)_item\s*\{(.*?)^\}"))
            {
                string body = weapon.Groups[2].Value;
                string storage = WeaponField(body,"ammo_storage");
                var values = new List<string>();
                foreach (Match entry in Regex.Matches(body, @"WeaponStatDef\s*\{([^{}]*)\}"))
                {
                    string stat = entry.Groups[1].Value;
                    string key = WeaponField(stat,"stat_type");
                    if (key == "") continue;
                    string baseline = WeaponField(stat,"default_value");
                    string min = WeaponField(stat,"min_value"), max = WeaponField(stat,"max_value");
                    values.Add(key + "=" + (baseline != "" ? baseline : min == max ? min : "?") +
                        (min == max ? "" : "[" + min + ".." + max + "]"));
                }
                if (values.Count > 0) yield return weapon.Groups[1].Value + " ammo=" +
                    (storage != "" ? storage : Regex.IsMatch(body,@"(?m)^[ \t]*ammo_storage[ \t]*\r?$") ? "none-listed" : "?") +
                    " type=" + WeaponField(body,"damage_type") + " " + string.Join(" ",values);
            }
        }

        private string Arsenal()
        {
            using (var pack = ZipFile.OpenRead(Path.Combine(root,@"packs\00_win_data.zip")))
            {
                var file = pack.GetEntry("scripts/blueprint_tables/weapon_stats.dat");
                if (file == null || file.Length > 8000000) return "No weapon table";
                using (var reader = new StreamReader(file.Open()))
                {
                    var weapons = WeaponTable(reader.ReadToEnd()).ToList();
                    File.WriteAllLines(FileAt("weapons.txt"), new[] {
                        "Installed references from " + file.FullName + ". Values are base or fixed [roll bounds]. Check actual gear. Splash differs from reach. Animation speed differs from attacks per second."
                    }.Concat(weapons), Utf8);
                    Log("arsenal", new { entries = weapons.Count, source = file.FullName });
                    return string.Join("\n",weapons.Where(x => Regex.IsMatch(x,@"^(power_fist_basic|small_machinegun|sword|rocket_launcher) "))
                        .Select(line => string.Join(" ",line.Split(' ').Where(part => !part.Contains("=") ||
                            Regex.IsMatch(part,@"^(ammo|type|DAMAGE_VALUE|AMMO_COST|FIRE_RATE|WEAPON_ANIMATION_SPEED|[A-Z_]*RANGE)=")))));
                }
            }
        }

        private static int AmmoChange(string first, string next)
        {
            first = first.Replace("right=","magazine ");
            next = next.Replace("right=","magazine ");
            var a = Regex.Match(first,@"\bmagazine (\d{1,3})\s*/\s*(\d{1,3})$");
            var b = Regex.Match(next,@"\bmagazine (\d{1,3})\s*/\s*(\d{1,3})$");
            if (!a.Success || !b.Success || a.Groups[2].Value != b.Groups[2].Value ||
                !ValidMagazine(a.Value.Substring(9)) || !ValidMagazine(b.Value.Substring(9))) return -1;
            return Math.Max(-1,int.Parse(a.Groups[1].Value)-int.Parse(b.Groups[1].Value));
        }

        // Calibrate a hold against the actual magazine. Don't promote it to a
        // fire rate, hit or damage value. Only reuse within a matching HUD.
        private int cheapHold;
        private string rangedHand, magazineSize;
        private string ShotNotes()
        {
            string file = FileAt("attacks.jsonl");
            if (!File.Exists(file) || new FileInfo(file).Length > 4000000) return "";
            var samples = new List<Tuple<string,int,int,string>>();
            foreach (string line in File.ReadLines(file).Reverse().Take(60))
            {
                var shot = json.Deserialize<Dictionary<string,object>>(line);
                string hand = Field(shot,"hand"), before = Field(shot,"before");
                if (hand != "left" && hand != "right") continue;
                int ms = Number(shot,"duration"), used = AmmoChange(before,Field(shot,"after"));
                if (used <= 0 || used > 60 || ms < 150 || ms > 750) continue;
                string capacity = before.Substring(before.LastIndexOf('/') + 1);
                if (samples.Count > 0 && (samples[0].Item1 != hand || samples[0].Item4 != capacity)) continue;
                samples.Add(Tuple.Create(hand,ms,used,capacity));
            }
            if (samples.Count == 0) return "";
            var options = samples.GroupBy(x => x.Item2).OrderBy(g => g.Average(x => x.Item3)).ToList();
            var notes = samples[0].Item1 + " hand, capacity " + samples[0].Item4 + ". Observed magazine drops per hold. " +
                string.Join(", ",options.Select(g => g.Key + " ms averaged " + Math.Round(g.Average(x => x.Item3),1) + " rounds over " + g.Count() + " trial(s)"));
            if (options.Count > 1)
            {
                cheapHold = options[0].Key;
                rangedHand = samples[0].Item1;
                magazineSize = samples[0].Item4;
            }
            File.WriteAllText(FileAt("weapon-practice.txt"),notes + "\nCheck ammo before use. Reach, damage and kill require target evidence.\n",Utf8);
            Log("timing",new { notes, cheapHold });
            return notes;
        }

        private readonly List<object> scouting = new List<object>();
        private string scoutHeading = "w", scoutReason = "Sample a short path and keep an exit";
        private int maxLegs = 6, lowestHealth = 100;
        private bool routeClosed;
        private string priorHeading, priorLoadout, startLoadout;
        private int maxThreat;
        private string explorationPath { get { return skillFile + ".exploration.jsonl"; } }

        // A replay needs the same visible landmark and a nearby start. Saved
        // controls are evidence only. Replan each leg from the current frame.
        private static Point? SavedPoint(Dictionary<string,object> record,string name)
        {
            object item;
            if (!record.TryGetValue(name,out item)) return null;
            var point = item as Dictionary<string,object>;
            if (point == null) return null;
            int x = Number(point,"X"), y = Number(point,"Y");
            if (x < 977 || x > 1141 || y < 455 || y > 612) return null;
            return new Point(x,y);
        }

        private string firstDirection, priorTrip, replayOf, replayLoadout;
        private Point? priorOrigin, priorDestination;
        private readonly List<Point> visitedMarks = new List<Point>();
        private byte[] landmarkFrame;
        private static bool ValidOuting(Dictionary<string,object> trip)
        {
            return Field(trip,"cue") == Landing && Number(trip,"deepest") >= 4 &&
                Number(trip,"returnError") >= 0 && Number(trip,"returnError") <= 3 &&
                Field(trip,"inspected") == "True" && Field(trip,"status").StartsWith("start scenery and minimap matched") &&
                SavedPoint(trip,"departure").HasValue && SavedPoint(trip,"destination").HasValue;
        }

        private void RecallTrips()
        {
            foreach (var line in File.ReadLines(explorationPath).Reverse().Take(12))
            {
                if (line.Length > 100000) continue;
                var trip = json.Deserialize<Dictionary<string,object>>(line);
                if (trip == null || Field(trip,"cue") != Landing) break;
                if (!ValidOuting(trip)) continue;
                Point mark = SavedPoint(trip,"destination").Value;
                if (Field(trip,"replayOf").Length > 0) visitedMarks.Add(mark);
                else if (priorOrigin == null)
                {
                    priorTrip = Field(trip,"run");
                    replayLoadout = Field(trip,"startLoadout");
                    priorOrigin = SavedPoint(trip,"departure");
                    priorDestination = mark;
                }
            }
        }

        private void DescribeLandmark()
        {
            if (landmarkFrame == null || lostFocus || Computer.Interrupted || File.Exists(FileAt("STOP"))) return;
            var schema = new { type = "object", properties = new { scene = new { type = "string" },
                obstacle = new { type = "string" } }, required = new[] { "scene","obstacle" } };
            var note = Ask("Describe the terrain near the player in this Riftbreaker scouting frame. Record one visible landmark and one obstacle if present. Say unknown for anything obscured. Do not infer game statistics or actions.",landmarkFrame,schema);
            var entry = new { run, destination, nearest, scene = Short(Field(note,"scene"),230),
                obstacle = Short(Field(note,"obstacle"),130), verified = false };
            File.AppendAllText(FileAt("landmarks.jsonl"),json.Serialize(entry)+"\n",Utf8);
            Log("landmark-review",entry);
        }

        private string PreviousTrip()
        {
            if (!File.Exists(explorationPath) || new FileInfo(explorationPath).Length > 4000000) return "";
            string prior = File.ReadLines(explorationPath).LastOrDefault();
            if (string.IsNullOrWhiteSpace(prior)) return "";
            var saved = json.Deserialize<Dictionary<string,object>>(prior);
            if (Field(saved,"cue") != Landing) return "";
            RecallTrips();
            priorHeading = Field(saved,"heading");
            priorLoadout = Field(saved,"startLoadout");
            int low = Number(saved,"lowestHealth");
            shortScout |= low>=0 && low<85;
            string summary = "Last starting direction " + Field(saved,"heading") + ", lowest health " + Field(saved,"lowestHealth") +
                ", status " + Field(saved,"status") + ". Avoid repeating a blocked or damaging route.";
            if (shortScout) summary += " Keep the next trip within four legs. Sidestep if withdrawal fails.";
            Log("exploration-recall",new { source = Field(saved,"run"), summary });
            return summary;
        }

        private void StoreExploration()
        {
            if (scouting.Count == 0) return;
            var blueprint = new {
                run, cue = navigationGoal, goal = "Scout and retreat", heading = firstDirection ?? scoutHeading, proposedHeading = scoutHeading, maxLegs, startLoadout, maxThreat, suggestedRule = scoutReason,
                check = "Recheck live mission, hands, health, threat estimate and movement after each leg.",
                fallback = "Reverse confirmed legs on pressure, change direction on obstruction, stop on unclear HUD.",
                lowestHealth, departure, returnError, returnShift, strides, deepest, destination, inspected, replayOf, status = routeClosed ?
                    (departure.HasValue ? (replayOf != null && inspected ? "start scenery and minimap matched on repeated trip" : "start scenery and minimap matched, replay pending") : "out and back observed, endpoint and replay unverified") :
                    "incomplete, review before retry",
                steps = scouting.ToArray()
            };
            File.AppendAllText(explorationPath,json.Serialize(blueprint) + "\n",Utf8);
            Log("exploration",new { blueprint.heading, blueprint.status, legs = scouting.Count, lowestHealth });
            if (routeClosed && replayOf != null && inspected && lowestHealth >= 85)
            {
                var lesson = new { run, replayOf, cue = Landing, destination, departure, returnError, lowestHealth,
                    action = "Scout the pale question mark. Compare the arrow after each move and retrace measured waypoints.",
                    evidence = "Two approaches and two terrain-matched returns near the same minimap location. Recheck on new maps." };
                File.AppendAllText(skillFile+".scout",json.Serialize(lesson)+"\n",Utf8);
                Log("route-skill",lesson);
            }
        }

        // Only carry over the first heading of a reviewed loss. Observations
        // may span runs, but never mix games, processes or intervening input.
        private static string ReviewedScout(IEnumerable<string> rows, int pid, DateTime since)
        {
            var reader = new System.Web.Script.Serialization.JavaScriptSerializer();
            string active = "", mode = "", defeat = "", reviewed = "", heading = "";
            bool matched = false;
            foreach (string row in rows)
            {
                if (row.Length>100000) return "";
                var item = reader.Deserialize<Dictionary<string,object>>(row);
                DateTimeOffset when;
                if (!DateTimeOffset.TryParse(Field(item,"time"),out when) || when.UtcDateTime<since) continue;
                string kind=Field(item,"kind"), id=Field(item,"run");
                if (!Regex.IsMatch(id,@"^\d{8}-\d{9}$")) return "";
                var detail=item["detail"] as Dictionary<string,object>;
                if (kind=="start")
                {
                    if (detail==null || Field(detail,"game")!="Riftbreaker") return "";
                    active=id;
                    mode=Field(detail,"mode");
                    matched=false;
                }
                if (id!=active) continue;
                if (kind=="window") matched = detail!=null && Number(detail,"pid")==pid;
                if (kind=="attempt" || kind=="resumed" || kind=="stopped" || kind=="window" && !matched)
                    heading=defeat=reviewed="";
                if (!matched || detail==null) continue;
                if (kind=="exploration" && (mode=="drill" || mode=="retry-drill") && Number(detail,"legs")>0 &&
                    Field(detail,"status").StartsWith("incomplete") && Number(detail,"lowestHealth")>0 && Number(detail,"lowestHealth")<85)
                    heading=Field(detail,"heading");
                if (kind=="death-or-defeat" && (mode=="review" || mode=="drill" || mode=="retry-drill") && Regex.IsMatch(heading,"^[wasd]$") &&
                    Field(detail,"lastActions").Contains("scout health")) defeat=id;
                if (kind=="death-review" && defeat==id) reviewed=id;
            }
            return reviewed=="" ? "" : reviewed+" "+heading;
        }

        private string reviewedScout;
        private void RecallScoutLoss()
        {
            // Only read a bounded log tail. A new map cannot reuse old coordinates.
            var rows = new Queue<string>();
            using (var stream = new FileStream(FileAt("events.jsonl"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                if (stream.Length>262144) { stream.Position=stream.Length-262144; reader.ReadLine(); }
                string row;
                while ((row=reader.ReadLine())!=null)
                {
                    if (string.IsNullOrWhiteSpace(row)) continue;
                    rows.Enqueue(row);
                    if (rows.Count>220) rows.Dequeue();
                }
            }
            DateTime since=DateTime.UtcNow.AddMinutes(-30);
            if (process.StartTime.ToUniversalTime()>since) since=process.StartTime.ToUniversalTime();
            string evidence=ReviewedScout(rows,process.Id,since);
            if (evidence=="") return;
            reviewedScout=evidence.Split(' ')[0];
            priorHeading=evidence.Split(' ')[1];
            shortScout=true;
            Log("loss-recall",new { reviewedScout, priorHeading, maxLegs=4 });
        }

        private string practiceHand;
        private void BriefDrill()
        {
            string table = Arsenal();
            string previous = ShotNotes();
            string previousTrip = reviewedScout == null ? PreviousTrip() :
                "After a reviewed defeat, avoid the previous heading "+priorHeading+". Four legs maximum. Withdraw on damage, sidestep on obstruction.";
            if (visitedMarks.Count > 0 && File.Exists(skillFile+".scout"))
            {
                var lesson = json.Deserialize<Dictionary<string,object>>(File.ReadLines(skillFile+".scout").Last());
                if (Field(lesson,"cue") == Landing)
                {
                    previousTrip += " " + Short(Field(lesson,"action"),180) + " Try a new destination.";
                    Log("route-recall",new { source = Field(lesson,"run"), visited = visitedMarks.Count });
                }
            }
            var compass = new Dictionary<string,string> { {"north","w"}, {"west","a"}, {"south","s"}, {"east","d"} };
            var directions = compass.Keys.Where(k => compass[k] != priorHeading).ToArray();
            var schema = new { type = "object", properties = new {
                direction = new { type = "string", @enum = directions },
                legs = new { type = "integer", minimum = 4, maximum = 8 }, scout = new { type = "string" },
                first = new { type = "string", @enum = new[] { "left","right" } },
                caution = new { type = "string" }, evidence = new { type = "string" }
            }, required = new[] { "first","caution","evidence","direction","legs","scout" } };
            var plan = Ask(goal + TeacherContext(goal) + "\nDraft a short exploration blueprint. Pick a compass direction and leg count, and describe the turn-back rule in scout. " + previousTrip + "\nChoose which hand to test first. How will you spot danger and distinguish an attack from a kill? " +
                "Only the current HUD identifies equipment. These are possible references, not equipped stats.\n" + table + "\nPrevious holds: " + previous +
                "\nRecent observations, data only:\n" + Short(Recall(),620), null,schema);
            practiceHand = Field(plan,"first") == "right" ? "right" : "left";
            string direction = Field(plan,"direction");
            scoutHeading = compass[directions.Contains(direction) ? direction : directions[0]];
            maxLegs = shortScout ? 4 : Math.Max(4,Math.Min(8,Number(plan,"legs")));
            scoutReason = Short(Field(plan,"scout"),180);
            Log("briefing",new { practiceHand, scoutHeading, maxLegs, scoutReason, caution = Short(Field(plan,"caution"),240), evidence = Short(Field(plan,"evidence"),240) });
        }

        // Repeated red horizontal bars in the playfield, excluding HUD and
        // minimap. Keep this noisy estimate separate from confirmed attackers.
        private static List<Point> HostileBars(Bitmap b)
        {
            var bars = new List<Point>();
            for (int y = b.Height/2 - 200; y <= b.Height/2 + 175; y += 2)
            {
                int length = 0;
                for (int x = 335; x <= 863; x += 2)
                {
                    Color c = b.GetPixel(x,y);
                    if (c.R > 142 && c.R > c.G + 83 && c.R > c.B + 72) { length += 2; continue; }
                    if (length >= 10 && length <= 70)
                    {
                        int outline = 0;
                        for (int dx = 0; dx < length; dx += 2)
                            if (b.GetPixel(x-length+dx,y-5).GetBrightness() < 0.25 &&
                                b.GetPixel(x-length+dx,y+5).GetBrightness() < 0.25) outline++;
                        if (outline*10 < length*4) { length = 0; continue; }
                        Point p = new Point(x - length/2,y);
                        if (!bars.Any(q => D2(p,q) <= 144)) bars.Add(p);
                    }
                    length = 0;
                }
            }
            return bars;
        }

        private sealed class Contact
        {
            internal List<Point> bars = new List<Point>(), blips = new List<Point>();
            internal int health, shield, height;
            internal bool left, right;
            internal string ammo, leftCount, rightCount, reserve;
            internal Beacon map;
            internal List<Point> marks;
        }

        private static Contact ContactAt(Screen view)
        {
            var reading = new Contact { health = Vitality(view,false,true), map = LandingHud(view) ? LandingRadar(view.Jpeg) : ReadBeacon(view.Jpeg) };
            using (var stream = new MemoryStream(view.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return null;
                reading.height = b.Height;
                reading.marks = UnknownMarks(b);
                reading.bars = HostileBars(b);
                reading.shield = BarFill(b,true) * 100 / 95;
                reading.left = InfiniteSlot(b,35);
                reading.right = InfiniteSlot(b,113);
                reading.reserve = string.Join(", ",view.Items.Select(Label).Where(x => x.Contains(" reserve ")));
                reading.ammo = string.Join(",",view.Items.Select(Label).Where(x => x.StartsWith("magazine ") && ValidMagazine(x.Substring(9))).Distinct());
                foreach (var counter in view.Items.Where(x => Label(x).StartsWith("magazine ")))
                {
                    if (view.Width < 1) continue;
                    if (counter.Box.Left * 1152 / view.Width >= 82) { reading.right = false; reading.rightCount = Label(counter).Substring(9); }
                    else { reading.left = false; reading.leftCount = Label(counter).Substring(9); }
                }
                if (reading.map != null)
                    reading.blips = Groups(reading.map.danger,7).Where(g => g.Count >= 3).Select(AveragePoint)
                        .Where(p => D2(p,reading.map.player) <= 225).ToList();
            }
            return reading;
        }

        private static List<Point> Paired(List<Point> first, List<Point> second, int tolerance)
        {
            var remaining = first.ToList();
            var matched = new List<Point>();
            foreach (var p in second)
            {
                if (remaining.Count == 0) break;
                Point q = remaining.OrderBy(v => D2(p,v)).First();
                if (D2(p,q) > tolerance*tolerance) continue;
                remaining.Remove(q);
                matched.Add(p);
            }
            return matched;
        }

        private static string HandState(Contact s)
        {
            return "left=" + (s.leftCount ?? (s.left ? "infinite" : "unknown")) +
                " right=" + (s.rightCount ?? (s.right ? "infinite" : "unknown"));
        }

        private static bool ReserveInk(Bitmap b)
        {
            int pixels = 0;
            for (int x = 1; x < b.Width-1; x++)
            for (int y = 1; y < b.Height-1; y++)
            {
                Color c = b.GetPixel(x,y);
                if (c.R > 143 && c.G > 98 && c.R > c.B+55 && c.G > c.B+30 && ++pixels >= 10) return true;
            }
            return false;
        }

        private static void ReadLoadout(Bitmap frame, List<ReadWord> items, int hudHeight)
        {
            // The smaller two rows hold unequipped weapons. A number in
            // either row never authorises firing from the active slot.
            foreach (int side in new[] { 0,1 })
            {
                var reserve = new Rectangle(frame.Width*(55+side*78)/1152,frame.Height-hudHeight*139/648,
                    frame.Width*21/1152,hudHeight*36/648);
                using (var crop = frame.Clone(reserve,frame.PixelFormat))
                {
                    if (!ReserveInk(crop)) continue;
                    foreach (var row in Ocr.Phrases(crop,6,550))
                    {
                        if (!Regex.IsMatch(Label(row),@"^\d{1,3}$")) continue;
                        row.Box.Offset(reserve.Location);
                        items.Add(new ReadWord { Box = row.Box, Text = (side == 0 ? "Left reserve " : "Right reserve ") + Label(row) });
                    }
                }
            }
            if (items.Any(w => Label(w).StartsWith("magazine "))) return;
            var known = items.FirstOrDefault(w => WeaponCounter(w,frame.Size,hudHeight));
            if (known == null)
            {
                // Magnify only the number field. The border often reads as a final 1.
                var area = new Rectangle(frame.Width*104/1152,frame.Height-hudHeight*70/648,
                    frame.Width*49/1152,hudHeight*17/648);
                using (var region = frame.Clone(area,frame.PixelFormat))
                foreach (var word in Ocr.Phrases(region,4,700))
                {
                    if (!ValidMagazine(Label(word))) continue;
                    word.Box.Offset(area.Location);
                    known = word;
                    break;
                }
            }
            if (known != null) items.Add(new ReadWord { Box = known.Box, Text = "Magazine " + Label(known) });
        }

        private const string Landing = "Initial landing";
        private static bool LandingHud(Screen s)
        {
            if (Unsafe(s) || Menu(s) || Defeat(s) || Dropped(s) || RiftMap(s) || Saving(s) ||
                Has(s,@"\b(confirm|refund|sell building|under attack|build cost|requirements|build mode|pause|inventory|options)\b")) return false;
            return s.Items.Where(i => i.Box.Left > s.Width*4/5 && i.Box.Top < s.Width/10 &&
                Regex.IsMatch(Label(i),@"\b\d{1,3}\s*/\s*300\b")).Select(i => i.Box.Top / Math.Max(1,s.Width/115)).Distinct().Count() >= 2 &&
                (Has(s,@"\bLSHIFT\b") && HasMagazine(s) || GearHud(s.Jpeg) &&
                    Has(s,@"\b(LSHIFT|set up a base|gather carbonium|construct the headquarters)\b"));
        }

        private static bool FightView(Screen s, string mission)
        {
            if (mission == Landing) return LandingHud(s) && !ConstructionBar(s) && CombatSlots(s);
            return !string.IsNullOrEmpty(mission) && SurveyHud(s) && !Saving(s) && !ConstructionBar(s) && CombatSlots(s) &&
                !Has(s,@"\b(inventory|paused|resume|build cost|select weapon|research tree|options|crafting)\b") &&
                s.Items.Any(i => i.Box.Top < s.Width*25/1152 && Label(i).IndexOf(mission,StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static int GroupLimit(IEnumerable<string> history)
        {
            // Reduce risk immediately. Only raise it after multiple explicit wins.
            int limit = 2, wins = 0;
            foreach (string row in history)
            {
                var m = Regex.Match(row,@"^([1-9]\d?) (hurt|kill)$");
                if (!m.Success) continue;
                int size = int.Parse(m.Groups[1].Value);
                if (m.Groups[2].Value == "hurt") { limit = Math.Max(0,Math.Min(limit,size-1)); wins = 0; }
                else if (size >= limit && ++wins == 3) { limit = Math.Min(4,limit+1); wins = 0; }
            }
            return limit;
        }

        private string EncounterFile(string loadout)
        {
            return skillFile + ".combat-" + SkillsLessons.Id(loadout).Substring(0,12);
        }

        private static string GearKey(Contact view)
        {
            return Regex.Replace(HandState(view),@"\d+\s*/\s*(\d+)", "*/$1");
        }

        private static string Outcome(Screen prior, Screen one, Screen two, Contact start, Contact end)
        {
            if (end.health < start.health - 5 || end.shield < start.shield - 12) return "hurt";
            const string kill = @"\b(enemy (slain|killed)|you killed|kill confirmed)\b";
            return !Has(prior,kill) && Has(one,kill) && Has(two,kill) ? "kill" : "unknown";
        }

        private byte[] encounterFrame;
        private int encounterWeight = -1;
        private void ReviewContact()
        {
            ShotNotes();
            if (encounterFrame == null || Computer.Interrupted || lostFocus || File.Exists(FileAt("STOP"))) return;
            var schema = new { type = "object", properties = new {
                attackers = new { type = "integer", minimum = -1, maximum = 30 }, evidence = new { type = "string" },
                weapon = new { type = "string" }
            }, required = new[] { "attackers","evidence","weapon" } };
            var review = Ask("Review one offline Riftbreaker combat frame after the controls were released. Estimate how many distinct creatures are visibly attacking the yellow mech near centre. Ignore HUD, turrets, projectiles, plants and minimap. Give -1 for obscured, zero only for clear ground. Explain visible evidence briefly. Identify equipped weapons only if visible at bottom left. Do not infer damage or kills.",encounterFrame,schema);
            int estimate = Number(review,"attackers");
            var result = new { run, estimate = estimate >= 0 && estimate <= 30 ? estimate : -1,
                evidence = Short(Field(review,"evidence"),180), weapon = Short(Field(review,"weapon"),100), verified = false };
            File.AppendAllText(FileAt("combat-review.jsonl"),json.Serialize(result)+"\n",Utf8);
            Log("combat-review",result);
        }

        // A pale question mark points to a place to investigate. Match the curve and dot
        // in both snapshots before treating it as a lead.
        private static bool PaleMark(Color c)
        {
            return c.R >= 118 && c.G >= 130 && c.B >= 142 && c.B >= c.R && c.B-c.R <= 72;
        }

        private static List<Point> UnknownMarks(Bitmap map)
        {
            var marks = new List<Point>();
            for (int y=463; y<610; y++)
            for (int x=981; x<1137; x++)
            {
                if (!PaleMark(BottomPixel(map,x,y))) continue;
                int dot=0, cap=0, sides=0, space=0;
                for (int i=-2; i<=2; i++)
                {
                    if (PaleMark(BottomPixel(map,x+i,y))) dot++;
                    if (PaleMark(BottomPixel(map,x+i,y-6))) cap++;
                    if (Math.Abs(i)==2 && PaleMark(BottomPixel(map,x+i,y-5))) sides++;
                    if (PaleMark(BottomPixel(map,x+i,y-2))) space++;
                }
                if (dot>=3 && cap>=4 && sides>=1 && space==0 && !marks.Any(p => D2(p,new Point(x,y-3))<36))
                    marks.Add(new Point(x,y-3));
            }
            return marks;
        }

        // The camera follows the mech on each axis until the world edge.
        // Match visible terrain to the departure frame so rounding on one
        // short step cannot accumulate into a fictitious return.
        private Beacon chartOrigin;
        private Point scroll;
        private static Point? MatchRadar(Beacon origin, Beacon frame, Point previous)
        {
            if (origin == null || frame == null || origin.chart == null || frame.chart == null) return null;
            var samples = new List<int>();
            for (int i=0; i<origin.chart.Length; i++)
            {
                int x=i%164, y=i/164;
                if (x<4 || y<4 || x>=160 || y>=154 || origin.chart[i]==0 ||
                    D2(new Point(x+977,y+455),origin.player)<=100) continue;
                // Ignore isolated minimap grid lines in unexplored regions.
                if (origin.chart[i-1]+origin.chart[i+1]==0 || origin.chart[i-164]+origin.chart[i+164]==0) continue;
                samples.Add(i);
            }
            if (samples.Count < 60) return null;
            double best = 0, prior = 0;
            Point pick = previous;
            for (int dy=previous.Y-6; dy<=previous.Y+6; dy++)
            for (int dx=previous.X-6; dx<=previous.X+6; dx++)
            {
                int mass=0, error=0, count=0;
                foreach (int i in samples)
                {
                    int x=i%164+dx, y=i/164+dy;
                    if (x<4 || y<4 || x>=160 || y>=154 ||
                        D2(new Point(x+977,y+455),frame.player)<=100) continue;
                    int a=origin.chart[i], b=frame.chart[y*164+x];
                    mass+=a;
                    error+=Math.Min(a,Math.Abs(a-b));
                    count++;
                }
                if (count < 60 || count*2 < samples.Count) continue;
                double score = 1.0 - (double)error/mass;
                if (dx==previous.X && dy==previous.Y) prior=score;
                if (score>best) { best=score; pick=new Point(dx,dy); }
            }
            if (best<0.57) return null;
            return prior>=best-0.012 ? previous : pick;
        }

        private Point ChartPoint(Point p)
        {
            return new Point(p.X-scroll.X,p.Y-scroll.Y);
        }

        private Point? destination;
        private int deepest, nearest = int.MaxValue;
        private bool inspected;
        private void ObserveLandmark(Contact a, Contact b)
        {
            Point here = ChartPoint(b.map.player);
            deepest = Math.Max(deepest,(int)Math.Round(Math.Sqrt(D2(here,departure.Value))));
            if (!destination.HasValue)
            {
                var marks = Paired(a.marks,b.marks,2).Select(ChartPoint).Where(p => !visitedMarks.Any(q => D2(p,q)<=5))
                    .OrderBy(p => D2(p,here)).ToArray();
                if (marks.Length == 0) return;
                destination = marks[0];
                if (priorOrigin.HasValue && priorDestination.HasValue && D2(priorOrigin.Value,here) <= 16 &&
                    D2(priorDestination.Value,marks[0]) <= 5 && replayLoadout == startLoadout)
                {
                    replayOf = priorTrip;
                    Log("route-replay",new { replayOf, destination, here });
                }
            }
            int distance = (int)Math.Round(Math.Sqrt(D2(destination.Value,here)));
            nearest = Math.Min(nearest,distance);
            if (distance<=4) inspected=true;
            Log("landmark",new { destination, distance, nearest, inspected });
        }

        private Point? departure;
        private int returnError = -1;
        private readonly Stack<Point> waypoints = new Stack<Point>();
        private readonly List<Tuple<Point,string>> obstructions = new List<Tuple<Point,string>>();

        private static string Bearing(Point here, Point goal)
        {
            return here == goal ? "" : Toward(goal.X-here.X,goal.Y-here.Y);
        }

        private static int Along(string key,Point a,Point b)
        {
            return key == "d" ? b.X-a.X : key == "a" ? a.X-b.X : key == "w" ? a.Y-b.Y : key == "s" ? b.Y-a.Y : 0;
        }

        // Prefer continuing into unexplored space. A dark patch is only
        // a reason to look. Test the actual displacement after every input.
        private string Frontier(Beacon radar, string preferred, byte[] jpeg)
        {
            Point here = ChartPoint(radar.player);
            string direction = null;
            int best = int.MinValue;
            using (var stream = new MemoryStream(jpeg))
            using (var b = new Bitmap(stream))
            {
                foreach (string key in new[] {"w","a","s","d"})
                {
                    if (shortScout && waypoints.Count==0 && key==priorHeading) continue;
                    if (!Bound(key) || obstructions.Any(t => t.Item2 == key && D2(t.Item1,here) < 40)) continue;
                    Point probe = Shift(radar.player,key,4);
                    if (probe.X < 982 || probe.X > 1135 || probe.Y < 461 || probe.Y > 607) continue;
                    Point step = ChartPoint(probe);
                    int score = key == preferred ? 13 : 0;
                    if (waypoints.Any(p => D2(p,step) <= 8)) score -= 45;
                    if (destination.HasValue && !inspected)
                        score += (int)(12*(Math.Sqrt(D2(here,destination.Value))-Math.Sqrt(D2(step,destination.Value))));
                    if (radar.ClearanceAt(probe) < 5) score -= 16;
                    for (int n = 9; n <= 24; n += 3)
                    for (int r = -4; r <= 4; r += 4)
                    {
                        Point p = Shift(Shift(radar.player,key,n),key == "a" || key == "d" ? "w" : "a",r);
                        if (p.X <= 977 || p.X >= 1141 || p.Y <= 455 || p.Y >= 613) { score--; continue; }
                        Color c = BottomPixel(b,p.X,p.Y);
                        if (c.R < 16 && c.G < 22 && c.B < 32) score++;
                    }
                    if (score > best) { best = score; direction = key; }
                }
            }
            return best < -20 ? null : direction;
        }

        // Match scenery, not HUD or the moving mech. The landing map can
        // advance by less than a pixel while the ground moves a full tile.
        private static byte[] Ground(byte[] jpeg)
        {
            using (var stream = new MemoryStream(jpeg))
            using (var source = new Bitmap(stream))
            using (var small = new Bitmap(source,288,source.Height/4))
            {
                var grey = new byte[small.Width*small.Height];
                for (int y = 0; y < small.Height; y++)
                for (int x = 0; x < small.Width; x++)
                {
                    Color c = small.GetPixel(x,y);
                    grey[y*288+x] = (byte)((c.R+c.G*2+c.B)/4);
                }
                return grey;
            }
        }

        private static double MatchGround(byte[] a, byte[] b, int dx, int dy)
        {
            int height = a.Length/288;
            long sx=0, sy=0, xx=0, xy=0, yy=0, n=0;
            for (int y=24; y<height-17; y+=6)
            for (int x=29; x<242; x+=7)
            {
                int u=x-dx, v=y-dy;
                if (u<24 || u>=242 || v<24 || v>=height-17 ||
                    Math.Abs(x-146)<26 && Math.Abs(y-height/2)<20 ||
                    Math.Abs(u-146)<26 && Math.Abs(v-height/2)<20 ||
                    x<80 && y>height-36 || u<80 && v>height-36) continue;
                int p=a[y*288+x], q=b[v*288+u];
                sx+=p; sy+=q; xx+=p*p; xy+=p*q; yy+=q*q; n++;
            }
            double ax=n*xx-sx*sx, ay=n*yy-sy*sy;
            if (n<135 || ax<16*n*n || ay<16*n*n) return 0;
            return (n*xy-sx*sy)/Math.Sqrt(ax*ay);
        }

        private static Point? GroundShift(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return null;
            double best=0;
            Point pick=Point.Empty;
            for (int y=-72; y<=72; y+=3)
            for (int x=-96; x<=96; x+=3)
            {
                double score=MatchGround(a,b,x,y);
                if (score>best) { best=score; pick=new Point(x,y); }
            }
            Point centre=pick;
            for (int y=centre.Y-2; y<=centre.Y+2; y++)
            for (int x=centre.X-2; x<=centre.X+2; x++)
            {
                double score=MatchGround(a,b,x,y);
                if (score>best) { best=score; pick=new Point(x,y); }
            }
            return best>=0.58 ? (Point?)new Point(pick.X*4,pick.Y*4) : null;
        }

        // Moving grass and shifting shadows obscure small offsets in daylight.
        // Only refine a near-origin comparison. Require the broad pattern and
        // the original detail to agree on the same small displacement.
        private static byte[] LocalMean(byte[] image)
        {
            var mean = new byte[image.Length];
            for (int i=289; i<image.Length-289; i++)
            {
                int sum = 0;
                for (int y=i-288; y<=i+288; y+=288)
                    sum+=image[y-1]+image[y]+image[y+1];
                mean[i]=(byte)(sum/9);
            }
            return mean;
        }

        private static Point? VerifyGround(byte[] current,byte[] start)
        {
            Point? shift = GroundShift(current,start);
            if (shift.HasValue || current==null || start==null || current.Length!=start.Length) return shift;
            var a=LocalMean(current);
            var b=LocalMean(start);
            double best=0;
            Point pick=Point.Empty;
            for (int y=-24; y<=24; y++)
            for (int x=-24; x<=24; x++)
            {
                double score=MatchGround(a,b,x,y);
                if (score>best) { best=score; pick=new Point(x,y); }
            }
            if (best<0.72 || MatchGround(current,start,pick.X,pick.Y)<0.45) return null;
            return new Point(4*pick.X,4*pick.Y);
        }

        private readonly Stack<byte[]> landmarks = new Stack<byte[]>();
        private Point? returnShift;
        private int strides, corrections, fineMoves, lastGap;
        private string lastCorrection;
        private static int CorrectionTime(int pixels, bool reversed)
        {
            // Short taps lose most of their travel to initial acceleration.
            // Shrink the correction on overshoot, not on steady progress.
            int distance = reversed ? pixels*2/3 : pixels;
            return Math.Max(150,Math.Min(620,130+distance));
        }
        private static bool ReachedWaypoint(int remaining, int distanceSquared, Point? offset)
        {
            if (remaining <= 0 || distanceSquared > 5) return false;
            return remaining > 1 || offset.HasValue && D2(offset.Value,Point.Empty) <= 48*48;
        }
        private bool CheckReturn(Point here, Stack<string> trail, byte[] ground)
        {
            returnShift = null;
            while (waypoints.Count > 0)
            {
                if (waypoints.Count == 1) returnShift = D2(waypoints.Peek(),here) <= 5 ?
                    VerifyGround(ground,landmarks.Peek()) : GroundShift(ground,landmarks.Peek());
                if (!ReachedWaypoint(waypoints.Count,D2(waypoints.Peek(),here),returnShift)) break;
                corrections = 0;
                lastCorrection = null;
                lastGap = fineMoves = 0;
                waypoints.Pop();
                landmarks.Pop();
                trail.Pop();
            }
            returnError = departure.HasValue ? (int)Math.Ceiling(Math.Sqrt(D2(here,departure.Value))) : -1;
            return deepest >= 4 && strides > 0 && trail.Count == 0 && departure.HasValue && D2(here,departure.Value) <= 5 && returnShift.HasValue;
        }

        // A loss with no visible target teaches withdrawal, never a group size.
        private bool pressureWatch, shortScout;
        private string hurtHeading;
        private static int ScoutBudget(int proposed, int count, bool familiar, bool recentDamage)
        {
            int budget = familiar ? Math.Max(proposed, Math.Min(18,(count-5)/2)) : proposed;
            return recentDamage ? Math.Min(4,budget) : budget;
        }

        // If the last retreat key failed under pressure, step across it on
        // the side closer to our known trail. Check the HUD again after one leg.
        private static string EscapeSide(string failed, Point here, Point origin, string[] allowed)
        {
            if (string.IsNullOrEmpty(failed)) return null;
            return allowed.Where(key => key != failed && key != Reverse(failed))
                .OrderBy(key => D2(Shift(here,key,4),origin)).FirstOrDefault();
        }

        private void Practice(int count)
        {
            var trail = new Stack<string>();
            int strikes = 0, misses = 0, blocked = 0;
            bool returning = false;
            int lastHealth = -1;
            string previousGroup = null;
            string heading = scoutHeading;
            emergencyAvailable = false;
            bool shieldSeen = false;
            for (turn = 1; turn <= count; turn++)
            {
                var first = ReadNow();
                if (Defeat(first)) { pressureWatch=false; ReviewDefeat(first); return; }
                if (Dropped(first)) { pressureWatch=false; ObserveLoss(first); return; }
                if (navigationGoal == null)
                {
                    navigationGoal = LandingHud(first) ? Landing : PendingSurvey(first);
                    if (navigationGoal != null && navigationGoal != Landing) emergencyAvailable = EmergencyReference();
                }
                bool landing = navigationGoal == Landing;
                var view = ReadNow();
                if ((Saving(first) || Saving(view)) && !Unsafe(first) && !Unsafe(view))
                {
                    Log("saving","Wait for the game to finish saving");
                    if (++saveWaits > 12) { Log("stalled","Save still in progress"); return; }
                    Thread.Sleep(650);
                    turn--;
                    continue;
                }
                if (!FightView(first,navigationGoal) || !FightView(view,navigationGoal) ||
                    first.Width != view.Width || first.Height != view.Height)
                {
                    Log("unclear",new { issue = "Recheck active game HUD", navigationGoal, observed = view.Text });
                    if (++misses >= 5) { Log("stalled","Combat HUD unconfirmed"); return; }
                    continue;
                }
                var a = ContactAt(first);
                var b = ContactAt(view);
                if (a == null || b == null || b.health <= 0 || a.health <= 0)
                {
                    pressureWatch |= landing && (a != null && a.health>0 && a.health<85 || b != null && b.health>0 && b.health<85);
                    Log("stalled","Combat meters unclear");
                    return;
                }
                if (landing)
                {
                    lowestHealth = Math.Min(lowestHealth,Math.Min(a.health,b.health));
                    pressureWatch = Math.Min(a.health,b.health)<85;
                }
                var bars = Paired(a.bars,b.bars,26);
                var pips = Paired(a.blips,b.blips,5);
                // Red warnings over unpowered structures also appear on radar.
                // Stationary dots alone cannot establish that an enemy is attacking.
                int moving = SameBeacon(a.map,b.map) ? pips.Count(p => !a.blips.Any(q => D2(p,q) <= 1)) : 0;
                shieldSeen |= !landing || Math.Min(a.shield,b.shield) >= 70;
                int nearby = Math.Max(bars.Count, shieldSeen && Math.Min(a.shield,b.shield) < 70 ? pips.Count : moving);
                string gear = GearKey(b), memory = EncounterFile(gear);
                if (startLoadout == null) startLoadout = gear;
                maxThreat = Math.Max(maxThreat,nearby);
                int limit = File.Exists(memory) ? GroupLimit(File.ReadLines(memory)) : 2;
                bool hurt = shieldSeen && Math.Min(a.shield,b.shield) < 70 || Math.Min(a.health,b.health) < 85 || b.health < a.health-4;
                bool stable = SameBeacon(a.map,b.map);
                if (landing && !stable)
                {
                    Log("unclear",new { issue = "Recheck gold player arrow", first = a.map != null, next = b.map != null });
                    if (++misses >= 4) { Log("stalled","Landing map position lost"); return; }
                    continue;
                }
                misses = 0;
                if (landing && !departure.HasValue)
                {
                    chartOrigin = b.map;
                    departure = b.map.player;
                    // Reserve about half the turns for navigating back.
                    maxLegs = ScoutBudget(maxLegs,count,priorLoadout == gear,shortScout);
                    Log("origin",new { departure, maxLegs });
                }
                if (landing && turn > 1)
                {
                    Point? pan = MatchRadar(chartOrigin,b.map,scroll);
                    if (!pan.HasValue) { Log("stalled","Cannot align landing terrain"); return; }
                    scroll = pan.Value;
                }
                Point here = landing ? ChartPoint(b.map.player) : Point.Empty;
                if (landing && !returning)
                {
                    if (!shortScout) ObserveLandmark(a,b);
                    else deepest = Math.Max(deepest,(int)Math.Round(Math.Sqrt(D2(here,departure.Value))));
                    if (inspected && landmarkFrame == null) landmarkFrame = view.Jpeg;
                }
                Log("contact",new { nearby, marks = bars.Count, radar = pips.Count, moving, limit, b.health, b.shield,
                    weapons = HandState(b), reserve = b.reserve, position = b.map == null ? "unknown" : (landing ? here : b.map.Delta).ToString(), stable, steps = trail.Count });
                int weight = nearby + (hurt ? 20 : 0) + trail.Count;
                if (weight > encounterWeight) { encounterWeight = weight; encounterFrame = view.Jpeg; }
                bool calibrated = landing && cheapHold > 0 && a.ammo == b.ammo &&
                    b.ammo.EndsWith("/" + magazineSize,StringComparison.Ordinal) &&
                    (rangedHand == "right" ? a.left && b.left && !a.right && !b.right : a.right && b.right && !a.left && !b.left);
                bool practised = calibrated || landing && gear == priorLoadout;
                if (turn == 1 || turn == 2 && trail.Count == 0) Log("practice-plan",new { practised, calibrated, rangedHand = calibrated ? rangedHand : "", cheapHold = calibrated ? cheapHold : 0 });
                if (lastHealth > 0 && b.health < lastHealth - 5)
                {
                    hurt = true;
                    if (previousGroup != null) File.AppendAllText(memory,previousGroup + " hurt\n",Utf8);
                }
                lowestHealth = Math.Min(lowestHealth,b.health);
                lastHealth = b.health;
                previousGroup = nearby > 0 ? nearby.ToString() : null;
                if (hurt || nearby > limit || strikes >= 4 || inspected && nearby == 0 || trail.Count >= maxLegs || count - turn < trail.Count) returning = true;
                if (!landing && hurt && (TryRepair(first,view) || TryEmergency(first,view)))
                {
                    if (missionCheckpoint) return;
                    continue;
                }
                if (returning && landing)
                {
                    routeClosed = CheckReturn(here,trail,Ground(view.Jpeg));
                    if (trail.Count == 0)
                    {
                        Log("checkpoint",new { objective = "Check starting point", returnError, returnShift, routeClosed });
                        break;
                    }
                }
                if (returning && trail.Count == 0) { routeClosed = scouting.Count > 0 && blocked == 0; Log("checkpoint","Scout route ended. Inspect surroundings."); break; }
                bool target = nearby > 0;
                if (!returning && (landing || trail.Count >= 2) && (target || !practised && (trail.Count >= Math.Min(3,maxLegs) || landing && strikes < 2)))
                {
                    string hand = strikes % 2 == 0 ? practiceHand : practiceHand == "left" ? "right" : "left";
                    if (calibrated && target) hand = rangedHand;
                    if (target && bars.Any(p => D2(p,new Point(637,b.height/2-14)) <= 85*85))
                    {
                        if (a.left && b.left) hand = "left";
                        else if (a.right && b.right) hand = "right";
                    }
                    if (!ReadyHand(a,b,hand))
                    {
                        hand = hand == "left" ? "right" : "left";
                        if (!ReadyHand(a,b,hand)) { Log("stalled","No verified ready hand"); return; }
                    }
                    int duration = calibrated && hand == rangedHand ? cheapHold : strikes < 2 ? 300 : 620;
                    Point origin = new Point(637,b.height/2-14);
                    Point aim = new Point(origin.X + (heading=="d" ? 114 : heading=="a" ? -114 : 0),origin.Y + (heading=="w" ? -110 : heading=="s" ? 110 : 0));
                    if (bars.Count > 0)
                    {
                        aim = bars.OrderBy(p => D2(p,origin)).First();
                        aim.Y += 21;
                    }
                    else if (moving > 0 && stable)
                    {
                        Point p = pips.Where(v => !a.blips.Any(q => D2(v,q) <= 1)).OrderBy(q => D2(q,b.map.player)).First();
                        aim = new Point(origin.X + 11*(p.X-b.map.player.X),origin.Y + 11*(p.Y-b.map.player.Y));
                    }
                    Point client = new Point(aim.X * view.Width/1152,aim.Y * view.Height/b.height);
                    var rect = Computer.ClientArea(window);
                    if (rect.Width != view.Width || rect.Height != view.Height || aim.X < 330 || aim.X > 875 ||
                        aim.Y < 104 || aim.Y > b.height-110 || Computer.WindowAt(new Point(rect.Left+client.X,rect.Top+client.Y)) != window)
                    { Log("stalled","Attack outside verified playfield"); return; }
                    int distance = bars.Count > 0 ? (int)Math.Sqrt(D2(origin,aim)) : -1;
                    Log("attempt",new { action = "attack", target = hand, duration, nearby, distance, aim = aim.ToString() });
                    Input(hand,client,null,duration);
                    strikes++;
                    Screen one = ReadNow(), two = ReadNow();
                    if (Dropped(two)) { pressureWatch=false; ObserveLoss(two); return; }
                    if (Defeat(two)) { pressureWatch=false; ReviewDefeat(two); return; }
                    var end = FightView(one,navigationGoal) && FightView(two,navigationGoal) ? ContactAt(two) : null;
                    if (end == null || end.health <= 0) { Log("unconfirmed","Attack result hidden"); returning = true; continue; }
                    string outcome = Outcome(view,one,two,b,end);
                    var record = new { run, turn, hand, duration, nearby, distance, before = HandState(b), after = HandState(end),
                        health = end.health, shield = end.shield, outcome };
                    File.AppendAllText(FileAt("attacks.jsonl"),json.Serialize(record)+"\n",Utf8);
                    Log("attack-result",record);
                    if (nearby > 0 && outcome != "unknown") File.AppendAllText(memory,nearby + " " + outcome + "\n",Utf8);
                    if (outcome == "hurt")
                    {
                        lowestHealth = Math.Min(lowestHealth,end.health);
                        pressureWatch = landing;
                        returning = true;
                        previousGroup = null;
                    }
                    continue;
                }
                if (!landing && !stable && !returning) { Log("stalled","Scout position unconfirmed"); return; }
                string key = returning ? Reverse(trail.Peek()) : heading;
                int hold = 680;
                if (landing)
                {
                    if (returning)
                    {
                        Point goalPoint = waypoints.Peek();
                        corrections++;
                        if (returnShift.HasValue && D2(returnShift.Value,Point.Empty) > 48*48)
                        {
                            key = Bearing(Point.Empty,returnShift.Value);
                            int gap = Along(key,Point.Empty,returnShift.Value);
                            if (++fineMoves > 3 || fineMoves > 1 && lastGap > 0 && gap >= lastGap && lastCorrection == key)
                            {
                                Log("stalled","No further terrain alignment");
                                return;
                            }
                            hold = CorrectionTime(gap,lastCorrection != null && Reverse(lastCorrection) == key);
                            lastGap = gap;
                        }
                        else if (here != goalPoint)
                        {
                            if (corrections > 3) { Log("stalled","Map waypoint did not converge"); return; }
                            key = Bearing(here,goalPoint);
                            int mapGap = Along(key,here,goalPoint);
                            hold = mapGap >= 2 && key == Reverse(trail.Peek()) && lastCorrection != Reverse(key) ? 680 : Math.Min(680,mapGap*235);
                        }
                        else { Log("stalled","Map position reached. Scenery unconfirmed."); return; }
                        if (hurt && key == hurtHeading && !returnShift.HasValue)
                        {
                            var choices = new[] { "w","a","s","d" }.Where(k => Bound(k) &&
                                !obstructions.Any(t => t.Item2==k && D2(t.Item1,here)<40) &&
                                b.map.ClearanceAt(Shift(b.map.player,k,4))>=5).ToArray();
                            string side = EscapeSide(key,here,departure.Value,choices);
                            if (side == null) { Log("stalled","No clear side exit"); return; }
                            Log("sidestep",new { blocked = key, side, here, b.health });
                            key = side;
                            hold = 540;
                        }
                        lastCorrection = key;
                        Log("waypoint",new { remaining = waypoints.Count, here, goalPoint, key, hold, returnShift, corrections });
                    }
                    else
                    {
                        key = Frontier(b.map,heading,view.Jpeg);
                        if (key == null) { returning = true; continue; }
                        heading = key;
                    }
                }
                if (!Bound(key)) { Log("stalled","Direction binding unavailable"); return; }
                if (firstDirection == null) firstDirection = key;
                MapKey(key,hold,returning ? "Retrace exploration route" : "Scout one short leg");
                var after = ReadNow();
                var next = landing ? LandingRadar(after.Jpeg) : ReadBeacon(after.Jpeg);
                int motion = Change(view.Jpeg,after.Jpeg);
                byte[] ground = landing ? Ground(view.Jpeg) : null;
                Point? shift = landing ? GroundShift(ground,Ground(after.Jpeg)) : null;
                Point? panAfter = landing ? MatchRadar(chartOrigin,next,scroll) : null;
                if (panAfter.HasValue) scroll = panAfter.Value;
                Point? from = b.map == null ? (Point?)null : landing ? here : b.map.player;
                Point? to = next == null || landing && !panAfter.HasValue ? (Point?)null : landing ? ChartPoint(next.player) : next.player;
                bool moved = landing ? to.HasValue && D2(here,to.Value) < 144 &&
                    (Along(key,here,to.Value) >= 2 || shift.HasValue && Along(key,Point.Empty,shift.Value) >= 72 && motion >= 25) :
                    next != null && b.map != null && Advanced(key,b.map.Delta,next.Delta);
                Log("observed",new { action = "scout", target = key, moved, motion, shift, returning, from, to, panAfter, observed = after.Text });
                scouting.Add(new { turn, direction = key, hold, returning, moved, motion, shift, from, to, panAfter, nearby, b.health, b.shield, loadout = HandState(b) });
                if (landing)
                {
                    if (!returning)
                    {
                        if (moved || !to.HasValue || D2(here,to.Value) > 5 || shift.HasValue && motion >= 25 && D2(shift.Value,Point.Empty)>72*72)
                        {
                            strides++;
                            landmarks.Push(ground);
                            waypoints.Push(here);
                            trail.Push(key);
                        }
                        if (!moved) obstructions.Add(Tuple.Create(here,key));
                    }
                    if (returning && hurt)
                    {
                        hurtHeading = !to.HasValue || Along(key,here,to.Value)<2 ? key : null;
                        if (hurtHeading != null) obstructions.Add(Tuple.Create(here,key));
                    }
                    blocked = moved || returning && corrections < 3 ? 0 : blocked+1;
                    if (blocked >= 3)
                    {
                        if (returning) { Log("stalled","Cannot approach return waypoint"); return; }
                        returning = true;
                        blocked = 0;
                    }
                    continue;
                }
                if (moved)
                {
                    if (returning) trail.Pop(); else trail.Push(key);
                    blocked = 0;
                }
                else if (++blocked >= 2) { Log("stalled","Scout movement unconfirmed"); return; }
                else if (!returning) heading = heading == "w" ? "d" : "w";
            }
            Log("finished",new { objective = "Attack and explore only", strikes, remaining = trail.Count });
        }

        private static bool Advanced(string key,Point a,Point b)
        {
            int amount = key=="w" ? b.Y-a.Y : key=="s" ? a.Y-b.Y : key=="a" ? b.X-a.X : a.X-b.X;
            return amount >= 2 && D2(a,b) < 144;
        }

        private static bool ReadyHand(Contact a, Contact b, string hand)
        {
            string prior = hand == "left" ? a.leftCount : a.rightCount;
            string current = hand == "left" ? b.leftCount : b.rightCount;
            if (prior != null || current != null) return prior == current && current != null && ValidMagazine(current) && !current.StartsWith("0");
            return hand == "left" ? a.left && b.left : a.right && b.right;
        }
    }
}
