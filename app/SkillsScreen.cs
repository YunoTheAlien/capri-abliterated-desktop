using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // One thing her eyes report in a frame: a label, how sure, and its box in screen pixels.
    internal sealed class SkillsSighting
    {
        internal string Label;
        internal double Score, X, Y, Width, Height;
    }

    // What a screen reflex reads and acts through. Every act checks the stop key, the app in front and a job for it
    // before it acts, so no node built on one can get round that.
    internal interface ISkillsEyes
    {
        List<SkillsSighting> Labels();
        bool Act(string hook, Dictionary<string, object> values);
    }

    // Neon's Skills host for the core: screen points, the eyes and stop hooks, the shipped nodes and the skills folders.
    internal static class SkillsScreen
    {
        // Each kept twice: with her hands' hooks and nodes while Reflexes is on, and without them.
        private static SkillsRules rules, handsRules;
        private static SkillsCatalog shipped, handsShipped;
        private static readonly string[] BlockWorld = ("near touched reached detect hear light call interact died itemplaced custom walk wander follow flee halt turn say " +
            "placeblock breakblock use slotput slottake noise callout play stoplayer look lookoff setjoint clampjoint setangle ragdoll override self player placeof offset distance " +
            "inwater slotitem nearest nearby").Split(' ');

        internal const string HandsNodes = "Neon.SkillsNodes.hands-";

        internal static SkillsRules Rules()
        {
            if (Computer.ReflexOn()) return handsRules ?? (handsRules = Make(true));
            return rules ?? (rules = Make(false));
        }

        // A fresh copy of the screen's rules, for a check that adds a made-up hook without touching the shared one.
        internal static SkillsRules Make() { return Make(Computer.ReflexOn()); }

        internal static SkillsRules Make(bool hands)
        {
            SkillsRules made = new SkillsRules();
            made.Guard = SkillsJobs.Guard;
            made.Type("point", v => v is double[] && ((double[])v).Length == 2, Point);
            foreach (string type in BlockWorld) made.Elsewhere[type] = "the block world";
            string[] label = { "label", "text" }, least = { "at least", "number" };
            made.Hook(new SkillsHook { Name = "eyes.seen", Kind = "sense", Outs = new[] { new[] { "centre", "point" }, new[] { "score", "number" }, new[] { "size", "number" } },
                Needs = new[] { label, least, new[] { "area", "text" } }, Sense = Seen });
            made.Hook(new SkillsHook { Name = "eyes.lost", Kind = "sense", FiresAsItGoes = true, Needs = new[] { label, least }, Sense = c => Best(c) == null ? null : new Dictionary<string, object>() });
            made.Hook(new SkillsHook { Name = "run.stop", Safe = true, Act = (c, values) => { c.Brain.Stop(); return null; } });
            // Reading and remembering only, never touching the game: the guard does not hold them back.
            made.Hook(new SkillsHook { Name = "eyes.nearest", Safe = true, Ins = new[] { new[] { "from", "point" } },
                Outs = new[] { new[] { "centre", "point" }, new[] { "distance", "number" }, new[] { "count", "number" }, new[] { "done", "true/false" } },
                Needs = new[] { label, least, new[] { "area", "text" } }, Act = Nearest });
            made.Hook(new SkillsHook { Name = "eyes.recall", Safe = true,
                Outs = new[] { new[] { "centre", "point" }, new[] { "age", "number" }, new[] { "weight", "number" }, new[] { "done", "true/false" } },
                Needs = new[] { label, new[] { "half life", "number" } }, Act = Recall });
            made.Hook(new SkillsHook { Name = "goal.set", Safe = true, Outs = new[] { new[] { "done", "true/false" } },
                Needs = new[] { new[] { "goal", "text" }, new[] { "to", "text" } }, Act = GoalSet });
            made.Hook(new SkillsHook { Name = "goal.top", Safe = true, Outs = new[] { new[] { "goal", "text" }, new[] { "open", "number" }, new[] { "done", "true/false" } }, Act = GoalTop });
            if (hands) { SkillsHands.Hook(made); SkillsAsk.Hook(made); }
            return made;
        }

        internal static object Point(object value)
        {
            double[] numbers = value as double[];
            if (numbers != null) return numbers.Length == 2 ? numbers : null;
            List<object> list = value as List<object>;
            return list != null && list.Count == 2 && list[0] is double && list[1] is double ? new[] { (double)list[0], (double)list[1] } : null;
        }

        private static Dictionary<string, object> Seen(SkillsContext context)
        {
            if (context.Brain.LessonReady != null &&
                string.Equals(SkillsData.Text(context.Set("label")), context.Brain.Graph.Lesson[0], StringComparison.OrdinalIgnoreCase) &&
                !context.Brain.LessonReady()) return null;
            SkillsSighting best = Best(context);
            if (best == null) return null;
            return new Dictionary<string, object> { { "centre", new[] { best.X + best.Width / 2, best.Y + best.Height / 2 } }, { "score", best.Score }, { "size", Math.Max(best.Width, best.Height) } };
        }

        // Every sighting of the node's label at its least score, inside its area when it has one. One frame a tick.
        private static List<SkillsSighting> Sightings(SkillsContext context)
        {
            object frame;
            ISkillsEyes eyes = context.Brain.Host as ISkillsEyes;
            if (!context.Brain.Memo.TryGetValue("eyes", out frame)) context.Brain.Memo["eyes"] = frame = (eyes == null ? null : eyes.Labels()) ?? new List<SkillsSighting>();
            string label = SkillsData.Text(context.Set("label"));
            double least = context.Number("at least");
            double[] box = null;
            string[] parts = SkillsData.Text(context.Set("area")).Split(',');
            if (parts.Length == 4)
            {
                box = new double[4];
                for (int i = 0; i < 4; i++) box[i] = SkillsData.Zeroed(parts[i].Trim());
            }
            var found = new List<SkillsSighting>();
            foreach (SkillsSighting sight in (List<SkillsSighting>)frame)
            {
                if (sight == null || !string.Equals(sight.Label, label, StringComparison.OrdinalIgnoreCase) || sight.Score < least) continue;
                double x = sight.X + sight.Width / 2, y = sight.Y + sight.Height / 2;
                if (box != null && (x < box[0] || y < box[1] || x > box[2] || y > box[3])) continue;
                found.Add(sight);
            }
            return found;
        }

        private static double[] CentreOf(SkillsSighting s) { return new[] { s.X + s.Width / 2, s.Y + s.Height / 2 }; }

        // Where a label was last seen and when, kept per brain so a sighting outlives the frame it was in.
        private static void Remember(SkillsContext context, string label, double[] centre)
        {
            context.Brain.Kept["seen:" + label.ToLowerInvariant()] = new[] { centre[0], centre[1], context.Brain.Time };
        }

        // The nearest sighting of a label to a point: the wired one, else the middle of the game's window, where her
        // character stands in games that follow it.
        private static object Nearest(SkillsContext context, Dictionary<string, object> values)
        {
            var found = Sightings(context);
            double[] from = SkillsScreen.Point(values.ContainsKey("from") ? values["from"] : null) as double[];
            if (from == null)
            {
                SkillsEyes eyes = context.Brain.Host as SkillsEyes;
                System.Drawing.Rectangle area = eyes == null ? System.Drawing.Rectangle.Empty : Computer.ClientArea(eyes.Window);
                from = new[] { area.X + area.Width / 2.0, area.Y + area.Height / 2.0 };
            }
            SkillsSighting best = null;
            double near = double.MaxValue;
            foreach (SkillsSighting sight in found)
            {
                double[] c = CentreOf(sight);
                double d = Math.Sqrt((c[0] - from[0]) * (c[0] - from[0]) + (c[1] - from[1]) * (c[1] - from[1]));
                if (d < near) { near = d; best = sight; }
            }
            context.Out("count", (double)found.Count);
            if (best == null) return false;
            double[] centre = CentreOf(best);
            Remember(context, SkillsData.Text(context.Set("label")), centre);
            context.Out("centre", centre);
            context.Out("distance", near);
            return true;
        }

        // Where a label was last seen, how long ago, and how much that still counts: halved every half life.
        private static object Recall(SkillsContext context, Dictionary<string, object> values)
        {
            object kept;
            double[] at = context.Brain.Kept.TryGetValue("seen:" + SkillsData.Text(context.Set("label")).ToLowerInvariant(), out kept) ? kept as double[] : null;
            if (at == null) { context.Out("weight", 0.0); return false; }
            double age = Math.Max(0, context.Brain.Time - at[2]), half = Math.Max(0.1, context.Number("half life"));
            context.Out("centre", new[] { at[0], at[1] });
            context.Out("age", age);
            context.Out("weight", Math.Pow(0.5, age / half));
            return true;
        }

        // Her objectives, the game's and her own, in the order they were set: open, done or dropped.
        private static List<string[]> Goals(SkillsContext context)
        {
            object kept;
            if (!context.Brain.Kept.TryGetValue("goals", out kept)) context.Brain.Kept["goals"] = kept = new List<string[]>();
            return (List<string[]>)kept;
        }

        private static object GoalSet(SkillsContext context, Dictionary<string, object> values)
        {
            string goal = SkillsData.Text(context.Set("goal")).Trim(), to = SkillsData.Text(context.Set("to")).Trim().ToLowerInvariant();
            if (goal.Length == 0 || (to != "open" && to != "done" && to != "dropped")) return false;
            var goals = Goals(context);
            string[] have = goals.Find(g => string.Equals(g[0], goal, StringComparison.OrdinalIgnoreCase));
            if (have == null) { if (to != "open" || goals.Count >= 64) return false; goals.Add(new[] { goal, "open" }); return true; }
            have[1] = to;
            return true;
        }

        private static object GoalTop(SkillsContext context, Dictionary<string, object> values)
        {
            var open = Goals(context).FindAll(g => g[1] == "open");
            context.Out("open", (double)open.Count);
            context.Out("goal", open.Count == 0 ? "" : open[0][0]);
            return open.Count > 0;
        }

        // The surest sighting of the node's label at its least score, inside its area when it has one. One frame a tick.
        private static SkillsSighting Best(SkillsContext context)
        {
            SkillsSighting best = null;
            foreach (SkillsSighting sight in Sightings(context)) if (best == null || sight.Score > best.Score) best = sight;
            if (best != null) Remember(context, SkillsData.Text(context.Set("label")), CentreOf(best));
            return best;
        }

        // The shipped nodes, read once from the exe; her hands' nodes only while Reflexes is on.
        internal static SkillsCatalog Shipped()
        {
            bool hands = Computer.ReflexOn();
            SkillsCatalog have = hands ? handsShipped : shipped;
            if (have != null) return have;
            SkillsCatalog made = new SkillsCatalog(hands ? (handsRules ?? (handsRules = Make(true))) : (rules ?? (rules = Make(false))));
            List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();
            Assembly self = typeof(SkillsScreen).Assembly;
            foreach (string name in self.GetManifestResourceNames())
            {
                if (!name.StartsWith("Neon.SkillsNodes.", StringComparison.Ordinal) || !name.EndsWith(".node.json", StringComparison.Ordinal)) continue;
                if (!hands && (name.StartsWith(HandsNodes, StringComparison.Ordinal) || name.StartsWith(SkillsAsk.AskNodes, StringComparison.Ordinal))) continue;
                using (Stream from = self.GetManifestResourceStream(name))
                using (StreamReader reader = new StreamReader(from, Encoding.UTF8)) files.Add(new KeyValuePair<string, string>(name, reader.ReadToEnd()));
            }
            made.AddAll(files, true);
            if (hands) handsShipped = made;
            else shipped = made;
            return made;
        }

        // The shipped nodes plus what these folders hold, shared first.
        internal static SkillsCatalog Catalog(params string[] folders) { return Catalog(null, folders); }

        // The same, leaving out one file: a node being changed is checked against every node but its old self.
        internal static SkillsCatalog Catalog(string leaving, params string[] folders) { return Over(Shipped(), leaving, folders); }

        internal static SkillsCatalog Over(SkillsCatalog base_, string leaving, params string[] folders)
        {
            List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();
            List<string> refused = new List<string>();
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                string[] found = Directory.GetFiles(folder, "*.node.json");
                Array.Sort(found, StringComparer.OrdinalIgnoreCase);
                foreach (string file in found)
                {
                    if (leaving != null && string.Equals(Path.GetFullPath(file), Path.GetFullPath(leaving), StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        if (new FileInfo(file).Length > base_.Rules.FileMost) { refused.Add(Path.GetFileName(file) + ": too-big"); continue; }
                        files.Add(new KeyValuePair<string, string>(Path.GetFileName(file), File.ReadAllText(file, Encoding.UTF8)));
                    }
                    catch (Exception) { refused.Add(Path.GetFileName(file) + ": unreadable"); }
                }
            }
            SkillsCatalog made = base_.With(files);
            made.Refused.InsertRange(0, refused);
            return made;
        }
    }

    // Where a job's guard looks: the window in front and whether a window still exists. Checks swap both.
    internal static class SkillsGuard
    {
        internal const int ActsMost = 10;
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        internal static Func<IntPtr> Front = GetForegroundWindow;
        internal static Func<IntPtr, bool> Alive = IsWindow;
        private static readonly uint me = (uint)Process.GetCurrentProcess().Id;
#if CHECKS
        // The one window of hers a check lets reflexes play in (her block placer), set by that check and cleared in its finally.
        internal static IntPtr OwnWindow;
#endif

        // Whether a window is one of hers. Reflexes never see or act in her own windows.
        internal static bool Hers(IntPtr window)
        {
            uint process;
            if (GetWindowThreadProcessId(window, out process) == 0 || process != me) return false;
#if CHECKS
            if (OwnWindow != IntPtr.Zero && window == OwnWindow) return false;
#endif
            return true;
        }
    }

    // One game's or app's skills while a job for it runs: its graphs on one clock and the window they act in. A stopped
    // job is over for good; running them again takes a new job.
    internal sealed class SkillsJob
    {
        internal readonly string App;
        internal readonly IntPtr Window;
        internal readonly SkillsRunner Runner;
        internal readonly SkillsEyes Eyes;
        internal readonly SkillsHands Hands;
        internal readonly SkillsAsks Asks;
        internal readonly SkillsSides Sides = new SkillsSides();
        private readonly object gate = new object();
        private readonly HashSet<SkillsBrain> brains = new HashSet<SkillsBrain>();
        private readonly Queue<long> acts = new Queue<long>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private volatile bool ended;
        private string why;
        private SkillsCard card;

        // 30 a second unless the game's own rate says up to 60; its eyes and its clock keep the same rate.
        internal SkillsJob(string app, IntPtr window, int rate = SkillsRunner.Rate)
        {
            App = app;
            Window = window;
            rate = Math.Max(1, Math.Min(60, rate));
            Runner = new SkillsRunner(rate);
            Eyes = new SkillsEyes(window, rate);
            Hands = new SkillsHands(this);
            Asks = new SkillsAsks(() => clock.Elapsed.TotalSeconds);
            // What is due is let go before each tick; everything is let go if a brain throws or the clock ends.
            Runner.Each = Hands.Due;
            Runner.Threw = Hands.LetGoAll;
            Runner.Ended = Hands.LetGoAll;
        }

        internal bool Ended { get { return ended; } }
        internal string Why { get { lock (gate) return why; } }
        internal bool Holds(SkillsBrain brain) { lock (gate) return brains.Contains(brain); }

        internal void Add(SkillsBrain brain)
        {
            lock (gate) if (!ended) brains.Add(brain);
            Runner.Add(brain);
        }

        // A graph that sees through this job's eyes.
        internal SkillsBrain Brain(SkillsGraph graph, int seed)
        {
            SkillsBrain brain = new SkillsBrain(graph, Eyes, seed);
            Add(brain);
            return brain;
        }

        // The Windows game job already armed Esc. Arming again here would erase an interrupt
        // that arrived while the saved graphs were loading.
        private bool live;
        private long nextCheck;

        internal SkillsLessons Learning;
        private string workshopTitle;
        internal void StartPlay(string title)
        {
            workshopTitle = title;
            foreach (SkillsBrain brain in Runner.Brains)
            {
                if (brain.Graph.Lesson == null || string.IsNullOrEmpty(brain.Graph.Revision)) continue;
                if (Learning == null) Learning = new SkillsLessons(SkillsPaths.Data, App, title);
                Learning.Add(brain);
                SkillsBrain current = brain;
                brain.LessonReady = () => Learning.Qualified(current);
            }
            if (Learning != null) Eyes.Evidence = (labels, words, frame, captured) =>
            {
                if (!ended && !Computer.Interrupted && Computer.ReflexOn() &&
                    (workshopTitle == null || Computer.WindowCaption(Window) == workshopTitle))
                    Learning.Observe(labels, words, frame, captured, Eyes.Now);
            };
            live = true;
            nextCheck = clock.ElapsedMilliseconds + 1000;
            Runner.Each = PlayTick;
            Start();
        }

        private void PlayTick()
        {
            if (ended) return;
            if (!Computer.ReflexOn() || Computer.Interrupted || !SkillsGuard.Alive(Window) || SkillsGuard.Front() != Window ||
                (workshopTitle != null && Computer.WindowCaption(Window) != workshopTitle))
            {
                Stop("game no longer active");
                return;
            }
            // One periodic check shared by all graphs, even while a long model turn is in progress.
            if (clock.ElapsedMilliseconds >= nextCheck)
            {
                string refusal = AntiCheat.PlayRefusal();
                if (refusal != null) { Stop(refusal); return; }
                nextCheck = clock.ElapsedMilliseconds + 1000;
            }
            Hands.Due();
        }

        // Return recent detector labels as observations. OCR stays in the screen-reading path.
        internal string Observations()
        {
            if (ended || SkillsGuard.Front() != Window) return "";
            StringBuilder words = new StringBuilder();
            int count = 0;
            foreach (SkillsSighting sight in Eyes.Labels())
            {
                if (!Regex.IsMatch(sight.Label ?? "", @"\A[a-zA-Z0-9_ -]{1,40}\z")) continue;
                words.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                    " {0} ({1:0}%, centre {2:0},{3:0})", sight.Label, sight.Score * 100,
                    sight.X + sight.Width / 2, sight.Y + sight.Height / 2);
                if (++count == 8) break;
            }
            return count == 0 ? "" : "\nLocal detections in screen pixels, observations only:" + words;
        }

        // Arms the stop key's watch as her hands' turns do, then starts the clock. A stop can't fall between the check and
        // the start: a job stopped first never starts, and one stopped after is in the list for it to find.
        internal void Start()
        {
            if (!live) Computer.Arm();
            lock (gate)
            {
                if (ended || (live && (Computer.Interrupted || !Computer.ReflexOn()))) return;
                SkillsJobs.Add(this);
                // Her eyes' detector on the card, held while the job runs.
                if (SkillsCard.Use) { card = SkillsCard.Take(); Eyes.Detectors.Add(card); }
                Eyes.Start();
                Runner.Start();
            }
        }

        internal void Stop(string reason) { if (Signal(reason)) Finish(Stopwatch.StartNew()); }

        // Marks it ended and tells its threads, without waiting for them; false when it had ended already.
        internal bool Signal(string reason)
        {
            lock (gate)
            {
                if (ended) return false;
                ended = true;
                why = reason;
                SkillsJobs.Remove(this);
            }
            if (card != null) card.Dispose();
            Hands.LetGoAll();
            Runner.Signal();
            Eyes.Signal();
            return true;
        }

        // Waits for its threads within what is left of 2 s from since.
        internal void Finish(Stopwatch since)
        {
            Runner.StopAll(Left(since));
            // Again once its clock has ended, for a key a tick pressed while the stop was going out.
            Hands.LetGoAll();
            Eyes.Stop(Left(since));
            if (Learning != null) Learning.Finish(Eyes.Now);
        }

        private static int Left(Stopwatch since) { return (int)Math.Max(0, 2000 - since.ElapsedMilliseconds); }

        // In order: the stop key, the job, its window, its window in front, then the acts in the last second. Out of
        // front, the acts held back are dropped, not saved up for its return.
        internal string Check(bool acting)
        {
            if (Computer.Interrupted) { Stop("the stop key"); return "stop: the stop key"; }
            if (ended) return "stop: " + Why;
            if (live && !Computer.ReflexOn()) return "stop: Instant reflex is off";
            if (!SkillsGuard.Alive(Window)) { Stop("its window closed"); return "stop: its window closed"; }
            if (SkillsGuard.Hers(Window)) { Stop("it is her own window"); return "stop: it is her own window"; }
            if (SkillsGuard.Front() != Window) { lock (gate) acts.Clear(); Hands.LetGoAll(); return "pause: its window isn't in front"; }
            if (!acting) return null;
            if (workshopTitle != null && Computer.WindowCaption(Window) != workshopTitle) return "stop: player changed";
            if (Computer.HerOwnActing) return "busy: her hands are in use";
            lock (gate)
            {
                long now = clock.ElapsedMilliseconds;
                while (acts.Count > 0 && now - acts.Peek() >= 1000) acts.Dequeue();
                if (acts.Count >= SkillsGuard.ActsMost) return "over " + SkillsGuard.ActsMost + " acts a second";
                acts.Enqueue(now);
            }
            return null;
        }
    }

    // The jobs running. The stop key ends all of them from whichever thread saw it.
    internal static class SkillsJobs
    {
        private static readonly object gate = new object();
        private static readonly List<SkillsJob> jobs = new List<SkillsJob>();

        internal static int Count { get { lock (gate) return jobs.Count; } }

        // The foreground watch runs from the first job to the last.
        internal static void Add(SkillsJob job)
        {
            bool first;
            lock (gate)
            {
                if (jobs.Contains(job)) return;
                jobs.Add(job);
                first = jobs.Count == 1;
            }
            if (first) SkillsFront.Start();
        }

        internal static void Remove(SkillsJob job)
        {
            bool last;
            lock (gate) last = jobs.Remove(job) && jobs.Count == 0;
            if (last) SkillsFront.Stop();
        }

        internal static SkillsJob JobOf(SkillsBrain brain)
        {
            lock (gate) foreach (SkillsJob job in jobs) if (job.Holds(brain)) return job;
            return null;
        }

        // Another window came in front: a job no longer in front lets go of everything now.
        internal static void Fronted()
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            foreach (SkillsJob job in all)
                if (job.Hands.Held > 0 && SkillsGuard.Front() != job.Window) job.Hands.LetGoAll();
        }

        // Her own hands are starting: every job lets go first.
        internal static void LetGoHands()
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            foreach (SkillsJob job in all) job.Hands.LetGoAll();
        }

        // The eyes of a job running for this game or app, for a dry run to see what it sees.
        internal static SkillsEyes EyesForApp(string app)
        {
            lock (gate) foreach (SkillsJob job in jobs) if (!job.Ended && string.Equals(job.App, app, StringComparison.OrdinalIgnoreCase)) return job.Eyes;
            return null;
        }

        // The eyes of a job running on this window, for GameWatch to offer frames to.
        internal static SkillsEyes EyesFor(IntPtr window)
        {
            if (window == IntPtr.Zero) return null;
            lock (gate) foreach (SkillsJob job in jobs) if (job.Window == window && !job.Ended) return job.Eyes;
            return null;
        }

        // Every job told first, then all of them waited for within one 2 s, so Esc's watch never waits 2 s a thread.
        internal static void StopEvery(string why)
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            List<SkillsJob> told = new List<SkillsJob>();
            foreach (SkillsJob job in all) if (job.Signal(why)) told.Add(job);
            Stopwatch since = Stopwatch.StartNew();
            foreach (SkillsJob job in told) job.Finish(since);
        }

        // A graph outside a job may sense and think but never act.
        internal static string Guard(SkillsBrain brain, bool acting)
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            SkillsJob job = null;
            foreach (SkillsJob one in all) if (one.Holds(brain)) { job = one; break; }
            if (job != null) return job.Check(acting);
            return acting ? "refused: no job runs it" : null;
        }
    }

    // Where reflexes live, apart from her skill documents: <data>\reflexes\nodes and requests are shared, every other
    // folder is one game's or app's, with its graphs and nodes.
    internal static class SkillsPaths
    {
        internal const string Top = "reflexes", Shared = "nodes", Requests = "requests", Graphs = "graphs";
        // Windows keeps these names, in any case and with any extension.
        private static readonly Regex Devices = new Regex(@"^(con|prn|aux|nul|conin\$|conout\$|com[0-9\u00b9\u00b2\u00b3]|lpt[0-9\u00b9\u00b2\u00b3])(\..*)?$", RegexOptions.IgnoreCase);
        // Her data folder, set at start-up.
        internal static string Data;

        internal static bool Device(string name) { return Devices.IsMatch(name ?? ""); }

        internal static string Root(string data) { return Path.Combine(data, Top); }
        internal static string SharedNodes(string data) { return Path.Combine(Root(data), Shared); }
        internal static string RequestFolder(string data) { return Path.Combine(Root(data), Requests); }
        internal static string App(string data, string name) { return Path.Combine(Root(data), Folder(name)); }
        internal static string AppNodes(string data, string name) { return Path.Combine(App(data, name), Shared); }
        internal static string AppGraphs(string data, string name) { return Path.Combine(App(data, name), Graphs); }

        // A game or app name as a folder: safe for files, never one of the shared folders or a device name, which take a
        // leading _ (a trailing one leaves con.x still a device name).
        internal static string Folder(string name)
        {
            string safe = Regex.Replace((name ?? "").Trim(), @"[\x00-\x1f<>:""/\\|?*]", "_").Trim(' ', '.');
            if (safe.Length > 60) safe = safe.Substring(0, 60).TrimEnd(' ', '.');
            if (safe.Length == 0) safe = "_";
            if (string.Equals(safe, Shared, StringComparison.OrdinalIgnoreCase) || string.Equals(safe, Requests, StringComparison.OrdinalIgnoreCase) || Devices.IsMatch(safe)) safe = "_" + safe;
            return safe;
        }
    }
}
