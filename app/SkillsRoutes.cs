using System;
using System.Collections.Generic;

namespace DesktopNeon
{
    // One live prerequisite. The lessons gate owns every read and write.
    // Retain evidence across a nested detour, never a permission to act.
    internal sealed class SkillsRoutes
    {
        private sealed class Entry
        {
            internal string Name, Action, Result;
            internal bool Blocked;
        }

        private readonly List<Entry> attempts = new List<Entry>();
        private string[] choices;
        private string blocked;
        private double wait, deadline;
        private int clearFrames, blockedFrames;
        private object pick;
        private Entry pending;
        private bool uncertain;

        private bool conflict;
        private string parent, need, success;
        private Opportunity opportunity;
        private bool consulted;

        // An identity belongs to one uninterrupted interval of clear frames.
        // No action, screenshot or location is passed to the planner here.
        internal sealed class Opportunity
        {
            internal string Parent, Need, Success, Failure;
            internal string[] Tried;
        }

        internal Opportunity Available()
        {
            if (clearFrames != 2 || conflict || uncertain || pending != null || choices == null ||
                attempts.Count == 0 || Remaining() != 0 || !success.StartsWith("word:", StringComparison.OrdinalIgnoreCase))
                return null;
            if (opportunity == null && !consulted)
                opportunity = new Opportunity { Parent = parent, Need = need, Success = success.Substring(5),
                    Failure = blocked.Substring(5), Tried = attempts.ConvertAll(t => t.Action).ToArray() };
            return opportunity;
        }

        internal bool Consult(Opportunity expected)
        {
            if (consulted || expected == null || expected != Available()) return false;
            consulted = true;
            return true;
        }

        // Bind when the detour opens. Its first timer may run much later
        // than the return check, so even the first capture must know both cues.
        internal void Bind(SkillsGraph graph, string parent, string need, string success)
        {
            Disturb();
            this.parent = parent;
            this.need = need;
            this.success = success;
            choices = null;
            blocked = null;
            conflict = false;
            foreach (SkillsPage page in graph.Pages)
                foreach (SkillsNode node in page.Nodes)
                {
                    var def = graph.Catalog.Find(node.Type);
                    if (def.Hook != "goal.route") continue;
                    var c = new SkillsContext { Node = node, Def = def };
                    if (Same(parent, SkillsData.Text(c.Set("parent")).Trim()) &&
                        Same(need, SkillsData.Text(c.Set("need")).Trim()) &&
                        !Configure(SkillsData.Text(c.Set("routes")), SkillsData.Text(c.Set("blocked")).Trim(),
                            success, c.Number("wait"))) conflict = true;
                }
        }

        private bool Configure(string routes, string obstacle, string success, double seconds)
        {
            if (!(seconds >= .5 && seconds <= 60) || string.IsNullOrWhiteSpace(obstacle) ||
                obstacle.Length > 80 || Same(obstacle, "word:") || Same(obstacle, success) ||
                obstacle.StartsWith("word:", StringComparison.OrdinalIgnoreCase) !=
                success.StartsWith("word:", StringComparison.OrdinalIgnoreCase)) return false;
            string[] ordered = routes.Split('|');
            if (ordered.Length > 8) return false;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ordered.Length; i++)
            {
                string name = ordered[i].Trim();
                if (name.Length == 0 || name.Length > 48 || !names.Add(name)) return false;
                ordered[i] = name;
            }
            // Only matching cards may share one policy in the same graph.
            if (choices != null) return Same(blocked, obstacle) && wait == seconds &&
                Same(string.Join("|", ordered), string.Join("|", choices));
            choices = ordered;
            wait = seconds;
            blocked = obstacle;
            return true;
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private bool Tried(string name)
        {
            foreach (var entry in attempts)
                if (Same(entry.Name, name)) return true;
            return false;
        }

        // An edit can replace blocked names while the attempt budget is
        // already spent. Such a list still contains untested alternatives.
        private int Remaining()
        {
            int left = 0;
            foreach (string name in choices) if (!Tried(name)) left++;
            return left;
        }

        private string Next()
        {
            if (choices != null && !uncertain && pending == null && attempts.Count < 8)
                foreach (string name in choices)
                    if (!Tried(name)) return name;
            return null;
        }

        // A proposal can take longer than the next observation. Compare
        // meaningful transitions, not frame numbers or short-lived pick tokens.
        internal enum Stage { None, Pending, Uncertain, Waiting, Clear }
        internal Stage Observation
        {
            get
            {
                if (choices == null || conflict) return Stage.None;
                if (uncertain) return Stage.Uncertain;
                if (pending != null) return Stage.Pending;
                return clearFrames == 2 ? Stage.Clear : Stage.Waiting;
            }
        }

        internal void ResetFrames()
        {
            pick = null;
            opportunity = null;
            clearFrames = blockedFrames = 0;
        }

        internal void UncertainDispatch()
        {
            attempts.Add(new Entry { Name = Next(), Action = "input unconfirmed", Result = "unknown" });
            uncertain = true;
            ResetFrames();
        }

        internal void Disturb()
        {
            ResetFrames();
            if (pending == null) return;
            uncertain = true;
            pending.Result = "unknown";
            pending = null;
        }

        // Called only with the same complete, fresh detector or OCR reading
        // used for the return cue. A weak or contradictory signal proves neither.
        internal bool Observe(List<SkillsSighting> labels, bool success, double captured)
        {
            if (conflict) return false;
            if (choices == null) return true;
            pick = null;
            if (pending != null && captured > deadline) Disturb();
            bool obstacle = false;
            foreach (SkillsSighting label in labels)
            {
                if (!Same(label.Label, blocked)) continue;
                if (obstacle || !(label.Score >= .8 && label.Score <= 1) || success)
                {
                    ResetFrames();
                    return false;
                }
                obstacle = true;
            }
            clearFrames = !success && !obstacle ? Math.Min(2, clearFrames + 1) : 0;
            if (clearFrames != 2) opportunity = null;
            blockedFrames = obstacle ? Math.Min(2, blockedFrames + 1) : 0;
            if (pending != null && blockedFrames == 2)
            {
                pending.Blocked = true;
                pending.Result = "blocked by " + blocked;
                pending = null;
            }
            return true;
        }

        internal string Select(SkillsRun run)
        {
            string name = clearFrames == 2 ? Next() : null;
            if (name != null)
            {
                if (pick == null) pick = new object();
                run.RoutePick = pick;
            }
            return name;
        }

        internal bool Current(object token) { return token != null && token == pick; }

        internal void Issued(string action, double now)
        {
            pending = new Entry { Name = Next(), Action = action, Result = "checking" };
            attempts.Add(pending);
            deadline = now + wait;
            ResetFrames();
        }

        internal string Gap()
        {
            if (uncertain) return "The last route has no verified result. Check what changed or ask for an example before retrying.";
            if (choices != null && pending == null && Next() == null)
                return Remaining() > 0 ? "The approach limit was reached with untried options. Review the Blueprint before retrying." :
                    "Every available route is blocked. Ask for a different approach or a demonstration.";
            return null;
        }

        // Snapshot under the observation lock. Even a timely return does
        // not identify who cleared the obstacle or verify the parent task.
        internal sealed class Receipt
        {
            internal readonly string Evidence;
            internal readonly int Blocked, Unknown;

            internal Receipt(string evidence, int blocked, int unknown)
            {
                Evidence = evidence;
                Blocked = blocked;
                Unknown = unknown;
            }
        }

        internal Receipt ReturnEvidence()
        {
            int blockedCount = 0;
            string result = "";
            foreach (Entry entry in attempts)
            {
                if (entry.Blocked) blockedCount++;
                result += entry.Name + " (" + entry.Action + ") " +
                    (entry == pending ? "effect unknown" : entry.Result) + ". ";
            }
            return new Receipt(result == "" ? "No named route recorded." : result.TrimEnd(),
                blockedCount, attempts.Count - blockedCount);
        }

        // Only counts and uncertainty leave the private lesson gate.
        internal string Progress()
        {
            if (uncertain) return " A previous approach has no confirmed result. Check before retrying.";
            if (pending != null) return " An attempt still needs a result. Wait for evidence.";
            int count = 0;
            foreach (var entry in attempts) if (entry.Blocked) count++;
            string history = count == 0 ? "" : " " + count + (count == 1 ? " approach was" : " approaches were") +
                " blocked here. Recheck before repeating one.";
            Stage stage = Observation;
            if (stage == Stage.None) return history;
            int left = Remaining();
            if (left == 0) return history + " No untried approaches on this Blueprint.";
            if (attempts.Count >= 8) return history + " The approach limit was reached with untried options.";
            return history + " " + left + (left == 1 ? " untried approach." : " untried approaches.") +
                (stage == Stage.Clear ? " Two clear readings." : " Wait for two clear readings.");
        }

        internal string Review()
        {
            string result = "";
            foreach (Entry entry in attempts)
                result += entry.Name + " (" + entry.Action + ") " + entry.Result + ". ";
            if (conflict) return result + "Check route names, matching cue types, wait and duplicate cards. ";
            if (uncertain) return result + "Review before retrying. ";
            if (choices == null) return result;
            if (pending != null) return result + "Check for " + blocked + " or the return cue. ";
            string next = Next();
            if (next == null && Remaining() > 0) return result + "Approach limit reached with untried routes. ";
            return result + (next == null ? "No untried route. " :
                clearFrames == 2 ? "Next route " + next + ". " : "Wait for both cues to clear before " + next + ". ");
        }
    }
}
