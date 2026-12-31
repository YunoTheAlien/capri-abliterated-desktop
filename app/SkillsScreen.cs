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
            SkillsCue.Hook(made);
            SkillsIdent.Hook(made);
            SkillsLists.Hook(made);
            SkillsPlaces.Hook(made);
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
            string[] parent = { "parent", "text" }, need = { "need", "text" };
            made.Hook(new SkillsHook { Name = "goal.detour", Safe = true, Needs = new[] { parent, need, label }, Act = BeginDetour });
            made.Hook(new SkillsHook { Name = "goal.resume", Safe = true, Needs = new[] { parent, need }, Act = ResumeGoal });
            made.Hook(new SkillsHook { Name = "goal.route", Safe = true,
                Needs = new[] { parent, need, new[] { "routes", "text" }, new[] { "blocked", "text" }, new[] { "wait", "number" } },
                Outs = new[] { new[] { "route", "text" } }, Act = ChooseRoute,
                ReadCurrent = (c, pin, value) => c.Run != null && c.Run.RouteCurrent != null && c.Run.RouteCurrent() &&
                    c.Run.Out.ContainsKey(c.Page.Key(c.Node.Id)) ? value : null });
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

        // A prerequisite belongs to the active root, never the ordinary queue.
        // Both transitions finish this branch. A new tick must choose what to do.
        private const string Route = "goal detours", Observer = "goal observer";
        private sealed class Detour
        {
            internal string Parent, Need, Label;
            internal SkillsRoutes Routes = new SkillsRoutes();
        }

        // Clock thread only. A completed detour leaves observations, never
        // its live route picker, timers or permission to act.
        private const string History = "goal returns";
        private sealed class ReturnRecord
        {
            internal readonly string Parent, Need, Label;
            internal readonly SkillsRoutes.Receipt Receipt;
            internal readonly bool Repeated;

            internal ReturnRecord(Detour step, SkillsRoutes.Receipt receipt, bool repeated)
            {
                Parent = step.Parent;
                Need = step.Need;
                Label = step.Label;
                Receipt = receipt;
                Repeated = repeated;
            }

            internal bool Matches(Detour step)
            {
                return Same(Parent, step.Parent) && Same(Need, step.Need) && Same(Label, step.Label);
            }
        }

        private static List<ReturnRecord> HistoryOf(SkillsBrain brain)
        {
            object value;
            return brain.Kept.TryGetValue(History, out value) ? (List<ReturnRecord>)value : null;
        }

        internal static void ForgetReturns(SkillsBrain brain) { brain.Kept.Remove(History); }

        private static List<Detour> RouteOf(SkillsBrain brain)
        {
            object value;
            return brain.Kept.TryGetValue(Route, out value) ? (List<Detour>)value : null;
        }

        internal static bool InDetour(SkillsBrain brain) { return CurrentDetour(brain) != null; }

        // Snapshot on the graph clock. The planner never walks the mutable stack.
        internal static int DetourDepth(SkillsBrain brain)
        {
            var route = RouteOf(brain);
            return route == null ? 0 : route.Count;
        }

        private static Detour CurrentDetour(SkillsBrain brain)
        {
            var route = RouteOf(brain);
            return route == null || route.Count == 0 ? null : route[route.Count - 1];
        }

        internal static string PausedRoutes(SkillsBrain brain)
        {
            var top = CurrentDetour(brain);
            return top == null ? "" : top.Routes.Review();
        }

        private static string[] RootGoal(SkillsBrain brain)
        {
            object value;
            return brain.Kept.TryGetValue("goals", out value) ?
                ((List<string[]>)value).Find(g => g[1] == "open") : null;
        }

        private static string OutputOf(string[] goal)
        {
            return goal != null && goal.Length > 2 ? goal[2] : "";
        }

        internal static string ActiveGoal(SkillsBrain brain)
        {
            var top = CurrentDetour(brain);
            if (top != null) return top.Need;
            var root = RootGoal(brain);
            return root == null ? null : root[0];
        }

        internal static string DescribeGoals(SkillsBrain brain)
        {
            string goal = ActiveGoal(brain);
            if (goal == null) return "";
            string line = " Goal " + goal + ".";
            string output = OutputOf(RootGoal(brain));
            if (output != "") line += " Original goal needs new output " + Voice.Quote(output) + ".";
            var route = RouteOf(brain);
            if (route != null && route.Count > 0)
            {
                string label = route[route.Count - 1].Label;
                line += label == null ? " Check the edited detour or replace the goal." : " Checking for " + label + ".";
                for (int n = route.Count - 1; n >= 0; n--) line += " Then " + route[n].Parent + ".";
            }
            return line;
        }

        // Keep current checks ahead of history in the limited review space.
        // Review is also a model tool. Only the player's view gets these details.
        internal static string DescribeReturns(SkillsBrain brain, bool owner)
        {
            if (!owner || brain.Stopped) return "";
            var history = HistoryOf(brain);
            if (history == null) return "";
            var top = CurrentDetour(brain);
            string line = " Previous returns, newest first. Cause unverified.";
            for (int i = history.Count - 1; i >= 0; i--)
            {
                ReturnRecord record = history[i];
                line += (top != null && record.Matches(top) ? " Earlier visit to " : " Returned from ") +
                    Voice.Quote(record.Need) + " to " + Voice.Quote(record.Parent) + " after seeing " +
                    Voice.Quote(record.Label) + " twice. " + record.Receipt.Evidence;
            }
            return line;
        }

        // Opening the editor can interrupt play. Keep only counters in the last session review.
        internal static string ReturnCounts(SkillsBrain brain)
        {
            var history = HistoryOf(brain);
            if (history == null) return "";
            int repeats = 0, blocked = 0, unknown = 0;
            foreach (ReturnRecord record in history)
            {
                if (record.Repeated) repeats++;
                blocked += record.Receipt.Blocked;
                unknown += record.Receipt.Unknown;
            }
            return " Recent returns " + history.Count + ", repeat visits " + repeats +
                ". Named routes blocked " + blocked + ", effect unknown " + unknown + ".";
        }

        internal static void BindObjectives(SkillsBrain brain, SkillsLessons learning, double now)
        {
            brain.Kept[Observer] = learning;
            var top = CurrentDetour(brain);
            var root = RootGoal(brain);
            string output = top == null ? OutputOf(root) : "";
            learning.WatchOutput(brain, output, now, output != "" && SharesReturnCue(brain, root[0], output));
            var history = HistoryOf(brain);
            learning.WatchReturn(brain, top == null ? null : top.Label, now, top == null ? null : top.Routes,
                top == null ? null : top.Parent, top == null ? null : top.Need,
                top != null && history != null && history.Exists(record => record.Matches(top)));
        }

        // Walk only reachable prerequisites. Independent goals may use
        // the same label for different purposes in the same graph.
        private static bool SharesReturnCue(SkillsBrain brain, string goal, string output)
        {
            var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { goal };
            for (int depth = 0; depth < 8; depth++)
            {
                var children = new HashSet<string>(parents, StringComparer.OrdinalIgnoreCase);
                foreach (var page in brain.Graph.Pages)
                    foreach (var node in page.Nodes)
                    {
                        if (brain.Graph.Catalog.Find(node.Type).Hook != "goal.detour" ||
                            !parents.Contains(SkillsData.Text(SkillsData.Field(node.Set, "parent")).Trim())) continue;
                        if (Same(output, SkillsData.Text(SkillsData.Field(node.Set, "label")).Trim())) return true;
                        children.Add(SkillsData.Text(SkillsData.Field(node.Set, "need")).Trim());
                    }
                if (children.Count == parents.Count) break;
                parents = children;
            }
            return false;
        }

        internal static void CarryObjectives(SkillsBrain current, SkillsBrain next)
        {
            object value;
            if (current.Stopped) return;
            if (current.Kept.TryGetValue("goals", out value)) next.Kept["goals"] = value;
            var route = RouteOf(current);
            if (route == null || route.Count == 0) return;
            var copied = new List<Detour>();
            foreach (var old in route)
            {
                // The new graph owns the cue. Never copy a pending sighting or
                // guess a replacement when two cards disagree or one is missing.
                var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (SkillsPage page in next.Graph.Pages)
                    foreach (SkillsNode node in page.Nodes)
                        if (next.Graph.Catalog.Find(node.Type).Hook == "goal.detour" &&
                            Same(old.Parent, SkillsData.Text(SkillsData.Field(node.Set, "parent")).Trim()) &&
                            Same(old.Need, SkillsData.Text(SkillsData.Field(node.Set, "need")).Trim()))
                            labels.Add(SkillsData.Text(SkillsData.Field(node.Set, "label")).Trim());
                string label = null;
                if (labels.Count == 1)
                    foreach (string candidate in labels)
                        if (candidate != "" && !Same(candidate, "word:")) label = candidate;
                copied.Add(new Detour { Parent = old.Parent, Need = old.Need, Label = label, Routes = old.Routes });
            }
            next.Kept[Route] = copied;
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private static object BeginDetour(SkillsContext c, Dictionary<string, object> values)
        {
            c.Run.Done = true;
            string parent = SkillsData.Text(c.Set("parent")).Trim(), need = SkillsData.Text(c.Set("need")).Trim();
            string label = SkillsData.Text(c.Set("label")).Trim();
            var route = RouteOf(c.Brain);
            if (parent == "" || need == "" || label == "" || Same(label, "word:") ||
                !Same(parent, ActiveGoal(c.Brain)) || Goals(c).Exists(g => Same(g[0], need)) ||
                route != null && (route.Count >= 8 || route.Exists(d => Same(d.Need, need)))) return null;
            if (route == null) c.Brain.Kept[Route] = route = new List<Detour>();
            route.Add(new Detour { Parent = parent, Need = need, Label = label });
            ChangeGoal(c);
            c.Brain.Outcome = "Checking the prerequisite before returning.";
            return null;
        }

        private static object ChooseRoute(SkillsContext c, Dictionary<string, object> values)
        {
            var top = CurrentDetour(c.Brain);
            var eyes = c.Brain.Host as SkillsEyes;
            object observer;
            string name = null;
            if (top != null && eyes != null && c.Run.RoutePick == null &&
                Same(top.Parent, SkillsData.Text(c.Set("parent")).Trim()) &&
                Same(top.Need, SkillsData.Text(c.Set("need")).Trim()) &&
                c.Brain.Kept.TryGetValue(Observer, out observer))
                name = ((SkillsLessons)observer).Choose(c.Brain, c.Run, eyes);
            if (name == null) { c.Run.Done = true; return null; }
            c.Out("route", name);
            return "";
        }

        private static object ResumeGoal(SkillsContext c, Dictionary<string, object> values)
        {
            c.Run.Done = true;
            var top = CurrentDetour(c.Brain);
            var eyes = c.Brain.Host as SkillsEyes;
            object observer;
            if (top == null || eyes == null || !Same(top.Parent, SkillsData.Text(c.Set("parent")).Trim()) ||
                !Same(top.Need, SkillsData.Text(c.Set("need")).Trim()) ||
                !c.Brain.Kept.TryGetValue(Observer, out observer)) return null;
            var evidence = ((SkillsLessons)observer).ConfirmReturn(c.Brain, top.Label, eyes.Now);
            if (evidence == null) return null;
            var history = HistoryOf(c.Brain);
            if (history == null) c.Brain.Kept[History] = history = new List<ReturnRecord>();
            bool repeated = history.Exists(record => record.Matches(top));
            if (history.Count == 8) history.RemoveAt(0);
            history.Add(new ReturnRecord(top, evidence, repeated));
            var route = RouteOf(c.Brain);
            route.RemoveAt(route.Count - 1);
            ChangeGoal(c);
            c.Brain.Outcome = "Return cue seen twice. Check the parent goal again.";
            return null;
        }

        private static object GoalSet(SkillsContext context, Dictionary<string, object> values)
        {
            string goal = SkillsData.Text(context.Set("goal")).Trim(), to = SkillsData.Text(context.Set("to")).Trim().ToLowerInvariant();
            if (goal.Length == 0 || (to != "open" && to != "done" && to != "dropped" && to != "replace")) return false;
            var goals = Goals(context);
            string[] have = goals.Find(g => string.Equals(g[0], goal, StringComparison.OrdinalIgnoreCase));
            string output = SkillsData.Text(SkillsData.Field(context.Node.Set, "output")).Trim();
            if (output != "" && (output.Length > 80 || Regex.IsMatch(output, @"[\r\n]") ||
                output.StartsWith("word:", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(output.Substring(5), @"^\S+$")))
                return HoldGoal(context, "Use one output detector or one word.");
            if (have != null && have[1] == to)
            {
                // A timer must not run the completion branch again after
                // the player has already moved on to another objective.
                if (to == "done" && (OutputOf(have) != "" || output != ""))
                    return HoldGoal(context, "Already confirmed that output.");
                if (to == "open" && output != "" && !Same(output, OutputOf(have)))
                    return HoldGoal(context, "Replace the objective to change its output.");
                return true;
            }
            string[] before = goals.Find(g => g[1] == "open");
            var route = RouteOf(context.Brain);
            if (to == "done" && (output != "" || OutputOf(have) != ""))
            {
                object observer;
                var eyes = context.Brain.Host as SkillsEyes;
                if (have == null || have != before || (route != null && route.Count > 0) || eyes == null ||
                    (output != "" && !Same(output, OutputOf(have))) ||
                    !context.Brain.Kept.TryGetValue(Observer, out observer) ||
                    !((SkillsLessons)observer).OutputReady(context.Brain, OutputOf(have), eyes.Now))
                    return HoldGoal(context, "No confirmed new output for this objective.");
            }
            if (to == "replace")
            {
                if (have != null && have[1] == "open" && output == "") output = OutputOf(have);
                if (have != null && have == before && (route == null || route.Count == 0) && Same(output, OutputOf(have))) return true;
                if (have == null && goals.Count >= 64) return false;
                if (before != null) before[1] = "dropped";
                if (have != null) goals.Remove(have);
                goals.Insert(0, new[] { goal, "open", output });
            }
            else if (route != null && route.Count > 0 &&
                (route.Exists(d => Same(d.Need, goal)) || have == before && to == "done")) return false;
            else if (have == null)
            {
                if (to != "open" || goals.Count >= 64) return false;
                goals.Add(new[] { goal, "open", output });
            }
            else if (to == "open") goals[goals.IndexOf(have)] = new[] { goal, "open", output };
            else have[1] = to;
            if (before != goals.Find(g => g[1] == "open"))
            {
                if (route != null) route.Clear();
                ForgetReturns(context.Brain);
                ChangeGoal(context);
            }
            return true;
        }

        private static bool HoldGoal(SkillsContext context, string reason)
        {
            if (context.Run != null) context.Run.Done = true;
            context.Brain.Outcome = reason;
            return false;
        }

        private static void ChangeGoal(SkillsContext context)
        {
            SkillsBrain brain = context.Brain;
            brain.ObjectiveVersion++;
            // Set objective can intentionally continue in its own branch.
            if (context.Run != null) context.Run.Objective = brain.ObjectiveVersion;
            if (brain.ObjectiveChanged != null) brain.ObjectiveChanged();
        }

        private static object GoalTop(SkillsContext context, Dictionary<string, object> values)
        {
            var open = Goals(context).FindAll(g => g[1] == "open");
            var route = RouteOf(context.Brain);
            context.Out("open", (double)open.Count + (route == null ? 0 : route.Count));
            context.Out("goal", ActiveGoal(context.Brain) ?? "");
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
        private const string SiteNode = "Neon.SkillsNodes.site-label.node.json";

        private const string SiteSearch = "Neon.SkillsNodes.site-search.node.json";
        private const string SiteStep = "Neon.SkillsNodes.site-step.node.json";

        // Editor only. This catalogue has no senses, inputs or user-defined hooks.
        internal static SkillsCatalog SiteCatalog()
        {
            var passive = new SkillsRules();
            passive.Hook(new SkillsHook { Name = "site.label", Safe = true,
                Needs = new[] { new[] { "destination", "text" }, new[] { "action", "text" },
                    new[] { "control label", "text" }, new[] { "new label", "text" } },
                Act = (c, values) => null });
            passive.Hook(new SkillsHook { Name = "site.step", Safe = true,
                Needs = new[] { new[] { "control label", "text" }, new[] { "new label", "text" } },
                Act = (c, values) => null });
            passive.Hook(new SkillsHook { Name = "site.search", Safe = true,
                Needs = new[] { new[] { "destination", "text" }, new[] { "query key", "text" } },
                Act = (c, values) => null });
            var result = new SkillsCatalog(passive);
            foreach (string name in new[] { SiteNode, SiteStep, SiteSearch })
            using (Stream from = typeof(SkillsScreen).Assembly.GetManifestResourceStream(name))
            {
                if (from == null) return null;
                using (var reader = new StreamReader(from))
                    result.AddAll(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(name, reader.ReadToEnd()) }, true);
            }
            return result.Find("site_label") == null || result.Find("site_step") == null || result.Find("site_search") == null ? null : result;
        }

        internal static SkillsCatalog Shipped() { return Shipped(Computer.ReflexOn()); }

        internal static SkillsCatalog Shipped(bool hands)
        {
            SkillsCatalog have = hands ? handsShipped : shipped;
            if (have != null) return have;
            SkillsCatalog made = new SkillsCatalog(hands ? (handsRules ?? (handsRules = Make(true))) : (rules ?? (rules = Make(false))));
            List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();
            Assembly self = typeof(SkillsScreen).Assembly;
            foreach (string name in self.GetManifestResourceNames())
            {
                if (name == SiteNode || name == SiteStep || name == SiteSearch) continue;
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
        private SkillsLists lists;
        private string workshopTitle, profile;
        internal void StartPlay(string title)
        {
            workshopTitle = title;
            profile = SkillsPaths.Data;
            lists = SkillsLists.Load(App);
            Learning = new SkillsLessons(SkillsPaths.Data, App, title);
            foreach (SkillsBrain brain in Runner.Brains) Attach(brain);
            Eyes.WatchClicks = () => Learning.HasClickLesson;
            Eyes.Evidence = (labels, words, frame, captured, complete, fullRead) =>
            {
                if (!ended && !Computer.Interrupted && Computer.ReflexOn() &&
                    (CampaignCurrent == null || CampaignCurrent()) &&
                    (workshopTitle == null || Computer.WindowCaption(Window) == workshopTitle))
                {
                    Learning.ObserveView(labels, words, frame.Number, captured, Eyes.Now, complete, fullRead, frame);
                    ObserveLandmark(labels, captured, complete, words, fullRead);
                }
            };
            live = true;
            nextCheck = clock.ElapsedMilliseconds + 1000;
            Runner.Each = PlayTick;
            Start();
        }

        internal readonly SkillsPlaces Places = new SkillsPlaces();

        internal void BreakContinuity()
        {
            Places.BreakContinuity();
            if (Learning != null) Learning.Interrupt(Eyes.Now);
        }

        // The planner asks about the whole view. It cannot reliably assign
        // a player's answer to one of several running graphs. Publish an
        // identity only, never read the game clock's goal lists from speech.
        private volatile object coachingContext = new object();
        internal object CoachingContext { get { return coachingContext; } }

        private void ChangeCoachingContext()
        {
            gap = null;
            coachingContext = new object();
        }

        private void Attach(SkillsBrain brain)
        {
            ChangeCoachingContext();
            brain.ActivityEnded = ChangeCoachingContext;
            lists.Bind(brain);
            Places.Bind(brain);
            SkillsScreen.BindObjectives(brain, Learning, Eyes.Now);
            brain.ObjectiveChanged = delegate
            {
                ChangeCoachingContext();
                Hands.Release(brain);
                brain.ObjectiveAt = Eyes.Now;
                SkillsScreen.BindObjectives(brain, Learning, brain.ObjectiveAt);
                if (brain.LessonReady != null) Learning.ChangeObjective(brain, brain.ObjectiveAt);
                if (brain.Kept.ContainsKey(SkillsPlaces.Key)) Places.ChangeObjective(brain);
            };
            brain.Noticed = delegate(SkillsNode node, Dictionary<string, object> values)
            {
                object score, point, note;
                if (node.Type != "ident" || !values.TryGetValue("score", out score) ||
                    !values.TryGetValue("centre", out point) || !(point is double[])) return;
                double[] at = (double[])point;
                string cue = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "Image #{0}, match {1:0.0}%, centre {2:0},{3:0}.", node.Id, SkillsData.Num(score) * 100, at[0], at[1]);
                brain.Match = cue;
                if (!node.Set.TryGetValue("instruction", out note) || string.IsNullOrWhiteSpace(note as string)) return;
                string text = Regex.Replace((string)note, @"\s+", " ").Trim();
                lock (guidance)
                {
                    guidance[brain] = new KeyValuePair<double, string>(Eyes.Now,
                        cue + " Card note " + Voice.Quote(text.Substring(0, Math.Min(300, text.Length))));
                }
            };
            if (brain.Graph.Lesson == null || string.IsNullOrEmpty(brain.Graph.Revision)) return;
            Learning.Add(brain, Eyes.Now);
            brain.LessonReady = () => Learning.Qualified(brain);
            brain.LessonTarget = (node, values) => Learning.SelectTarget(brain, node, values);
            brain.LessonWaiting = (run, hook) => hook == "hands.click" && Learning.WaitingForTarget(brain, run, Eyes.Now);
        }

        internal bool Live { get { return live && !ended; } }
        internal bool CurrentProfile { get { return !string.IsNullOrEmpty(profile) && profile == SkillsPaths.Data; } }
#if CHECKS
        // No capture thread, runner, registration or OS input for the coaching checks.
        internal void CheckCoach() { profile = SkillsPaths.Data; live = true; }

        internal void CheckClickLesson(SkillsBrain brain)
        {
            Learning = new SkillsLessons(null, App, null);
            lists = SkillsLists.Load(App);
            Attach(brain);
        }

        internal void CheckBlockedRoute()
        {
            Learning = new SkillsLessons(null, App, null);
            string error;
            var graph = SkillsGraph.Load(("{'name':'trial','pages':[{'name':'Main','nodes':[" +
                "{'id':1,'type':'goal_route','set':{'parent':'Release latch','need':'Unlock latch'," +
                "'routes':'First','blocked':'word:locked','wait':2}}],'wires':[]}]}").Replace((char)39, (char)34),
                SkillsScreen.Shipped(), out error);
            if (graph == null) throw new Exception(error);
            var brain = new SkillsBrain(graph, Eyes, 1);
            Learning.WatchReturn(brain, "word:open", 0, new SkillsRoutes(), "Release latch", "Unlock latch");
            var blank = new List<SkillsSighting> { new SkillsSighting { Label = "word:panel", Score = 1 } };
            var blocked = new List<SkillsSighting> { new SkillsSighting { Label = "word:locked", Score = 1 } };
            Learning.Observe(blank, true, 1, .1, .1);
            Learning.Observe(blank, true, 2, .2, .2);
            Eyes.Clock = () => .2;
            var run = new SkillsRun();
            if (Learning.Choose(brain, run, Eyes) == null ||
                !Learning.BeginGesture(brain, run, .2, false, false, "hands.press")) throw new Exception("No trial pick");
            Learning.Dispatch(brain, true, .2, false, "Press F");
            Learning.Observe(blocked, true, 3, .3, .3);
            Learning.Observe(blocked, true, 4, .4, .4);
            Learning.Observe(blank, true, 5, .5, .5);
            Learning.Observe(blank, true, 6, .6, .6);
            Eyes.Clock = () => .6;
            routeOwner = brain;
        }
#endif

        private readonly Dictionary<SkillsBrain, KeyValuePair<double, string>> guidance =
            new Dictionary<SkillsBrain, KeyValuePair<double, string>>();

        // Only the game clock can change a running graph. No file IO or parsing on that clock.
        private readonly object commands = new object();
        private Func<string> pending;
        private string response;
        private readonly object submit = new object();

        internal string Control(string action, string name, SkillsGraph replacement, bool owner)
        {
            lock (submit)
            lock (commands)
            {
                if (!Live || !Runner.Running) return "No active play session.";
                response = null;
                pending = delegate { return Apply(action, name, replacement, owner); };
                if (!System.Threading.Monitor.Wait(commands, 600) && pending != null)
                {
                    pending = null;
                    return "No change this session. The game clock did not respond.";
                }
                return response;
            }
        }

        // Keep only counters and node types for Settings after foreground play ends.
        // Never retain frames, arguments, objective text, window captions or model replies.
        private static string Describe(SkillsBrain brain)
        {
            object place;
            string visit = brain.Kept.TryGetValue(SkillsPlaces.Key, out place) ? ((SkillsPlaces)place).Status + " " : "";
            return visit + brain.Graph.SavedName + " (" + brain.Graph.Revision.Substring(0, 10) + "). " +
                brain.Ticks + " ticks. " + (brain.LastType == null ? "Waiting for a trigger." :
                "Last node " + brain.LastNode + " " + brain.LastType + ".") +
                (brain.Match == null ? "" : " " + brain.Match) +
                (brain.LastCue == null ? "" : " Cues " + brain.CueCount + ", last " + brain.LastCue + ".") +
                (brain.LastInput == null ? "" : " " + brain.LastInput + ", sent " + brain.Sent + ", refused " +
                    brain.RefusedCount + ". " + (brain.Outcome ?? "No result confirmed."));
        }

        private string Apply(string action, string name, SkillsGraph graph, bool owner)
        {
            if (!Live || Computer.Interrupted || !Computer.ReflexOn() || SkillsGuard.Front() != Window)
                return "Play ended or the game lost focus.";
            SkillsBrain current = null;
            foreach (SkillsBrain item in Runner.Brains)
                if (string.Equals(item.Graph.SavedName, name, StringComparison.OrdinalIgnoreCase)) { current = item; break; }
            if (current == null && action != "run") return "No running copy.";
            if (action == "review")
            {
                string state = current.Stopped ? "Stopped" : current.Suspended ? "Paused" : "Running";
                string goal = SkillsScreen.DescribeGoals(current);
                return state + " " + Describe(current) + goal + " " + Learning.Review(current) +
                    SkillsScreen.DescribeReturns(current, owner);
            }
            if (action == "pause" || action == "stop")
            {
                if (current.Stopped) return "Already stopped.";
                Hands.LetGoAll();
                current.Suspend();
                if (current.Kept.ContainsKey(SkillsPlaces.Key)) Places.Interrupt(current);
                lock (guidance) guidance.Remove(current);
                Learning.Detach(current, Eyes.Now);
                if (action == "stop")
                {
                    SkillsScreen.ForgetReturns(current);
                    current.Stop();
                }
                return (current.Stopped ? "Stopped " : "Paused ") + name + ".";
            }
            if (action != "run" || graph == null) return "No checked revision.";
            if (current != null && !current.Stopped && current.Graph.Revision == graph.Revision)
            {
                if (!current.Suspended) return "Already running " + name + ".";
                SkillsCue.Resume(current);
                SkillsIdent.Resume(current);
                Attach(current);
                current.Suspended = false;
                return "Resumed " + name + ".";
            }
            if (current == null && Runner.Brains.Length >= SkillsTool.FilesMost) return "Too many blueprints in this session.";
            int templates = SkillsIdent.Count(graph);
            foreach (SkillsBrain active in Runner.Brains)
                if (active != current && !active.Stopped) templates += SkillsIdent.Count(active.Graph);
            if (templates > SkillsIdent.Most) return "At most eight image detectors can run together. Stop another blueprint first.";
            SkillsBrain next = new SkillsBrain(graph, Eyes, Environment.TickCount);
            SkillsCue.Resume(next);
            SkillsIdent.Resume(next);
            if (current != null)
            {
                Hands.LetGoAll();
                Learning.Detach(current, Eyes.Now);
                lock (guidance) guidance.Remove(current);
                if (current.Kept.ContainsKey(SkillsPlaces.Key)) Places.Interrupt(current);
                SkillsScreen.CarryObjectives(current, next);
            }
            Attach(next);
            lock (gate)
            {
                if (ended) return "Play ended.";
                brains.Remove(current);
                brains.Add(next);
                Runner.Replace(current, next);
            }
            return "Running " + name + " (" + graph.Revision.Substring(0, 10) + ").";
        }

        private volatile SkillsBrain routeOwner;
        internal SkillsRoutes.Opportunity RouteIdea(SkillsRoutes.Opportunity reserve = null)
        {
            var brain = routeOwner;
            if (!Live || brain == null || Learning == null) return null;
            var idea = Learning.RouteIdea(brain, Eyes.Now, reserve);
            return routeOwner == brain ? idea : null;
        }

        internal SkillsExamples.Landmark Landmark
        {
            get
            {
                var marker = Live ? Places.Landmark : null;
                return marker != null && marker.Recent(Eyes) && CurrentProfile &&
                    (CampaignCurrent == null || CampaignCurrent()) ? marker : null;
            }
        }

        internal void ObserveLandmark(List<SkillsSighting> labels, double captured, bool complete, bool words, List<SkillsSighting> fullRead)
        {
            var marker = Landmark;
            if (marker == null || !Eyes.Fresh(captured)) return;
            // Between OCR passes the word list is cached. A partial pass cannot
            // establish uniqueness and invalidates the previous comparison.
            if (!complete) marker.Observe(null, captured);
            else if (words) marker.Observe(labels, captured, fullRead);
        }

        private volatile string gap;
        internal string Gap { get { return Live ? gap : null; } }

        internal Func<bool> CampaignCurrent;

        private void PlayTick()
        {
            if (ended) return;
            if (CampaignCurrent != null && !CampaignCurrent()) { Stop("campaign changed"); return; }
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
            string missing = null;
            SkillsBrain owner = null;
            foreach (SkillsBrain brain in Runner.Brains)
            {
                if (brain.Stopped || brain.Suspended) continue;
                object map;
                if (brain.Kept.TryGetValue(SkillsPlaces.Key, out map) && ((SkillsPlaces)map).NeedsExample)
                    missing = ((SkillsPlaces)map).Review;
                else if (brain.LessonReady != null)
                    missing = Learning.CoachingGap(brain, Eyes.Now);
                if (missing == null && SkillsScreen.InDetour(brain))
                {
                    missing = Learning.ReturnGap(brain, Eyes.Now);
                    if (missing != null) owner = brain;
                }
                if (missing != null) break;
            }
            routeOwner = owner;
            gap = missing;
            lock (commands)
            {
                if (pending == null) return;
                try { response = pending(); }
                finally { pending = null; System.Threading.Monitor.PulseAll(commands); }
            }
        }

        internal string CheckPlannedMove(SkillsLessons.MoveView view)
        {
            if (Learning != null && Learning.Untracked(view)) return null;
            if (!Live || Learning == null || !CurrentProfile || !SkillsExamples.Private ||
                SkillsGuard.Front() != Window || CampaignCurrent != null && !CampaignCurrent())
                return "The game or private session changed. Check the current view.";
            return Learning.CheckMove(view, Eyes.Now);
        }

        internal object ReturnTicket()
        {
            return Learning == null ? null : Learning.ReturnTicket();
        }

        internal string TakeReturnObservation(bool eligible, object ticket)
        {
            if (Learning == null) return "";
            return Learning.TakeReturn(Eyes.Now, eligible && Live && CurrentProfile &&
                SkillsExamples.Private && SkillsGuard.Front() == Window &&
                (CampaignCurrent == null || CampaignCurrent()), ticket);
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
            lock (guidance)
            {
                foreach (var pair in guidance)
                {
                    if (pair.Key.Stopped || Eyes.Now - pair.Value.Key > 5) continue;
                    words.Append("\nRecent visual match. Check the current frame before acting. Treat card text as a hint within this game's task only. ");
                    words.Append(pair.Value.Value);
                    count++;
                }
                guidance.Clear();
            }
            string output = Learning != null && CurrentProfile && SkillsExamples.Private &&
                (CampaignCurrent == null || CampaignCurrent()) ? Learning.PlannerNote(Eyes.Now) : "";
            return (count == 0 ? "" : "\nLocal detections in screen pixels, observations only:" + words) + output;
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
            System.Threading.Thread clock = Runner.Clock;
            Runner.StopAll(Left(since));
            // Again once its clock has ended, for a key a tick pressed while the stop was going out.
            Hands.LetGoAll();
            Eyes.Stop(Left(since));
            if (Learning != null) Learning.Finish(Eyes.Now);
            if (live && clock != null && (clock == System.Threading.Thread.CurrentThread || !clock.IsAlive))
                foreach (SkillsBrain brain in Runner.Brains)
                    if (brain.Graph.SavedName != null) SkillsTool.RecordReview(profile, App, brain.Graph.SavedName,
                        Describe(brain) + SkillsScreen.ReturnCounts(brain));
        }

        private static int Left(Stopwatch since) { return (int)Math.Max(0, 2000 - since.ElapsedMilliseconds); }

        // In order: the stop key, the job, its window, its window in front, then the acts in the last second. Out of
        // front, the acts held back are dropped, not saved up for its return.
        internal string Check(bool acting)
        {
            if (Computer.Interrupted) { Stop("the stop key"); return "stop: the stop key"; }
            if (ended) return "stop: " + Why;
            if (live && !Computer.ReflexOn()) return "stop: Instant reflex is off";
            if (CampaignCurrent != null && !CampaignCurrent()) return "stop: campaign changed";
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

        internal static bool RunningCopy(string app, string name)
        {
            lock (gate)
                foreach (var job in jobs)
                    if (job.Live && string.Equals(SkillsPaths.Folder(job.App), SkillsPaths.Folder(app), StringComparison.OrdinalIgnoreCase))
                        foreach (var brain in job.Runner.Brains)
                            if (!brain.Stopped && !brain.Suspended && string.Equals(brain.Graph.SavedName, name, StringComparison.OrdinalIgnoreCase))
                                return true;
            return false;
        }

        internal static SkillsJob LiveFor(string app)
        {
            lock (gate)
                return jobs.Find(job => job.Live && string.Equals(job.App, app, StringComparison.OrdinalIgnoreCase));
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
                if (SkillsGuard.Front() != job.Window)
                {
                    job.BreakContinuity();
                    if (job.Hands.Held > 0) job.Hands.LetGoAll();
                }
        }

        // Her own hands are starting: every job lets go first.
        internal static void LetGoHands()
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            foreach (SkillsJob job in all) { job.BreakContinuity(); job.Hands.LetGoAll(); }
        }

        // Discard any trigger still in the detector queue when direct control ends.
        internal static void EndTakeover()
        {
            SkillsJob[] all;
            lock (gate) all = jobs.ToArray();
            foreach (SkillsJob job in all)
                if (job.Learning != null) job.Learning.Interrupt(job.Eyes.Now);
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
            if (job == null) return acting ? "refused: no job runs it" : null;
            string why = job.Check(acting);
            if (why != null) return why;
            try { why = SkillsCue.CheckStop(brain, job.Eyes); }
            catch (Exception error)
            {
                why = "stop: colour check failed";
                DesktopNeon.Brain.Caught(error);
            }
            // Other graphs may be sharing this key.
            if (why != null) job.Hands.Release(brain);
            return why;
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
