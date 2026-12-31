using System;
using System.Collections.Generic;
using System.Threading;
using System.Drawing;

namespace DesktopNeon
{
    // A local topological map. Location identity comes from distinct landmarks,
    // never the target's appearance alone or its coordinates on the last frame.
    internal sealed class SkillsPlaces
    {
        internal const string Key = "visit map";
        private const string Watched = "visit actions";
        internal enum Result { Wait, Enter, Prompt, Left, Uncertain, Rest }
        private sealed class Place
        {
            internal double Until, Entered, Checking, Last;
            internal long Frame;
            internal int Stable, Departed;
            internal bool Looking, Prompted, Blocked;
            internal SkillsBrain Observer;
            internal SkillsNode Node;
        }
        // One occurrence inside a live graph. An image match is evidence of
        // a visible change only. It never completes a goal or trains a save.
        internal sealed class Evidence
        {
            private readonly SkillsBrain brain;
            private readonly SkillsPage page;
            private readonly SkillsNode visit;
            private readonly string revision, objective;
            private readonly int action;
            private readonly SkillsPlaces session;
            private readonly int generation;
            private readonly long objectiveVersion;
            private readonly double window;
            private SkillsRun path;
            private long before, last;
            private double sentAt, lastAt;
            private int matches;
            private bool issued, awaiting;
            internal bool Waiting { get { return issued && !Seen && Problem == null; } }
            internal bool Watching(SkillsContext c)
            {
                return c.Brain == brain && c.Page == page && c.Node.Id == action;
            }
            internal bool Seen { get; private set; }
            internal string Problem { get; private set; }

            internal Evidence(SkillsContext c, int action, double seconds)
            {
                brain = c.Brain;
                session = Get(brain);
                generation = Thread.VolatileRead(ref session.continuity);
                page = c.Page;
                visit = c.Node;
                revision = brain.Graph.Revision;
                objective = SkillsScreen.ActiveGoal(brain);
                objectiveVersion = brain.ObjectiveVersion;
                this.action = action;
                window = seconds;
            }

            internal bool Owns(SkillsContext c)
            {
                return c.Brain == brain && c.Page == page && c.Node == visit;
            }

            internal bool Current()
            {
                return generation == Thread.VolatileRead(ref session.continuity) && !brain.Stopped && !brain.Suspended && brain.Paused == null &&
                    brain.Graph.Revision == revision && brain.ObjectiveVersion == objectiveVersion && SkillsScreen.ActiveGoal(brain) == objective;
            }

            internal void Arm(SkillsRun run, long frame)
            {
                if (issued || Problem != null) return;
                awaiting = true;
                path = run;
                before = frame;
            }

            internal void Fail(string reason)
            {
                if (!Seen && Problem == null) Problem = reason;
                path = null;
            }

            // A node reached on a different timer tick or another branch is
            // not the action that this visit requested.
            internal bool Allows(SkillsContext c, long frame)
            {
                if (c.Brain != brain) return true;
                if (!Watching(c)) return Seen || !issued && awaiting && c.Run == path &&
                    c.Page == page && frame > 0 && before == frame && Problem == null && Current();
                return !issued && Problem == null && Current() && path != null &&
                    c.Run == path && frame > 0 && frame == before;
            }

            internal void Dispatch(SkillsContext c, bool accepted, double now)
            {
                if (Problem != null || Seen) return;
                if (issued)
                {
                    if (accepted) Fail("Another action interrupted the result check.");
                    return;
                }
                if (c.Brain != brain) return;
                if (awaiting && c.Run == path)
                {
                    awaiting = false;
                    if (!accepted) { Fail("The visit action was refused."); return; }
                }
                if (!Watching(c)) return;
                if (!accepted || !Allows(c, before))
                {
                    Fail("The expected action was not sent.");
                    return;
                }
                issued = true;
                sentAt = lastAt = now;
                last = before;
                path = null;
            }

            internal bool Observe(long frame, double captured, double now, bool visible, bool leaving)
            {
                if (Seen || Problem != null) return false;
                if (!Current()) { Fail("The objective or graph changed."); return false; }
                if (!issued)
                {
                    if (awaiting && frame > before) Fail("No visit action was sent.");
                    if (visible) Fail("The expected result was already visible.");
                    return false;
                }
                if (now - sentAt > window || now < sentAt) { Fail("No new result in time."); return false; }
                if (frame <= last || captured <= sentAt || captured <= lastAt) return false;
                if (captured > now || now - captured > SkillsEyes.StaleAfter || captured - lastAt > SkillsEyes.StaleAfter)
                { Fail("Lost sight of the result."); return false; }
                last = frame;
                lastAt = captured;
                matches = visible && !leaving ? matches + 1 : 0;
                Seen = matches >= 2;
                return Seen;
            }
        }

        // Other threads only invalidate the generation. The graph clock owns
        // all mutable visit state, including the pulse for one exact run.
        private int continuity, observed;
        private long discardThrough;
        private int Generation { get { return Thread.VolatileRead(ref continuity); } }

        // The focus hook can run between two ticks. Only the graph clock
        // mutates the map, and it discards the frame straddling the switch.
        internal bool Continuous(long frame)
        {
            int current = Generation;
            if (current != observed)
            {
                observed = current;
                Interrupt(owner);
                discardThrough = frame;
                return false;
            }
            return frame > discardThrough;
        }
        internal void BreakContinuity() { Landmark = null; Interlocked.Increment(ref continuity); }
        private SkillsRun resultRun;
        private long resultFrame;
        private int resultTick;
        private Evidence pending;
        private string review;
        internal string Review { get { return review ?? Status; } }

        private void Hold(string reason)
        {
            resultRun = null;
            if (pending != null) pending.Fail(reason);
            if (active != null) known[active].Blocked = true;
            review = reason + " Ask for the distinguishing marker or an example of what should change.";
            NeedsExample = true;
            Status = "Visit held. " + reason;
        }

        internal bool Allows(SkillsContext c)
        {
            if (c.Run != null && c.Run.VisitCurrent != null && !c.Run.VisitCurrent()) return false;
            object watched;
            if (c.Brain.Kept.TryGetValue(Watched, out watched) && ((HashSet<long>)watched).Contains(c.Page.Key(c.Node.Id)) &&
                (pending == null || !pending.Watching(c))) return false;
            if (pending == null) return true;
            if (pending.Problem != null && c.Brain == owner) return false;
            // An unrelated reflex may still defend the player, but breaks attribution.
            if (pending.Waiting && c.Brain != owner) Hold("Another reflex interrupted the result check.");
            return pending.Allows(c, SkillsIdent.FrameNumber(c.Brain));
        }

        internal void Dispatch(SkillsContext c, bool accepted, double now)
        {
            if (pending == null) return;
            pending.Dispatch(c, accepted, now);
            if (pending.Problem != null) Hold(pending.Problem);
        }

        private readonly Dictionary<string, Place> known = new Dictionary<string, Place>();
        private string active;
        private SkillsBrain owner;
        private SkillsPage ownerPage;
        private SkillsNode ownerNode;

        // Live graphs share one visit and cooldown table on the job clock. A dry run has its own.
        internal void Bind(SkillsBrain brain)
        {
            var watched = new HashSet<long>();
            foreach (SkillsPage page in brain.Graph.Pages)
                foreach (SkillsNode node in page.Nodes)
                    if (brain.Graph.Catalog.Find(node.Type).Hook == "map.visit")
                    {
                        brain.Kept[Key] = this;
                        object after;
                        if (node.Set.TryGetValue("after node", out after) && SkillsData.Num(after) > 0)
                            watched.Add(page.Key((int)SkillsData.Num(after)));
                    }
            if (watched.Count > 0) brain.Kept[Watched] = watched;
        }

        private bool Available(SkillsContext c)
        {
            if (owner != null && owner.Stopped) Interrupt(owner);
            return active == null || owner == c.Brain && ownerPage == c.Page && ownerNode == c.Node;
        }

        private void EndVisit()
        {
            owner = null;
            ownerPage = null;
            ownerNode = null;
            active = null;
            pointRun = null;
            point = null;
        }
        internal string Status = "";
        internal bool NeedsExample;
        // A skipped, ambiguous place can invite one observation. Never expose the
        // stored place key or let a spoken description change either landmark.
        private Place lookingAt;
        internal volatile SkillsExamples.Landmark Landmark;
        internal void DropLandmark()
        {
            Landmark = null;
            lookingAt = null;
        }
        internal int Visits;

        // One job shares this map. Discard just the changing graph's unfinished
        // observations. Never turn an interruption into a departure or a retry.
        internal void ChangeObjective(SkillsBrain brain)
        {
            foreach (Place p in known.Values)
            {
                if (p.Observer != brain) continue;
                p.Stable = p.Departed = 0;
                p.Prompted = p.Looking = false;
            }
            if (lookingAt != null && lookingAt.Observer == brain) DropLandmark();
            if (owner != brain) return;
            known[active].Blocked = true;
            pending = null;
            resultRun = null;
            EndVisit();
            review = null;
            NeedsExample = false;
            brain.Outcome = Status = "Goal changed. Visit interrupted.";
        }

        internal void Interrupt(SkillsBrain caller = null)
        {
            if (owner != null && owner != caller) return;
            DropLandmark();
            if (active != null) known[active].Blocked = true;
            pending = null;
            resultRun = null;
            EndVisit();
            NeedsExample = false;
            foreach (Place p in known.Values)
            {
                p.Stable = p.Departed = 0;
                p.Prompted = p.Looking = false;
                p.Frame = 0;
                p.Observer = null;
                p.Node = null;
                if (p.Blocked) NeedsExample = true;
            }
            Status = NeedsExample ? "Unverified visit. Review before retrying." : "Recheck landmarks.";
        }

        internal static void Hook(SkillsRules rules)
        {
            rules.Hook(new SkillsHook { Name = "map.visit", Safe = true, Act = Act,
                ReadCurrent = delegate(SkillsContext c, string pin, object stored)
                {
                    if (pin == "changed")
                    {
                        if (!true.Equals(stored)) return false;
                        SkillsPlaces map = Get(c.Brain);
                        return map.pending != null && map.pending.Owns(c) && map.pending.Current() &&
                            map.resultRun != null && map.resultRun == c.Run && map.resultTick == c.Brain.Ticks &&
                            map.resultFrame == SkillsIdent.FrameNumber(c.Brain);
                    }
                    bool trigger = pin == "enter" || pin == "respond";
                    if (!trigger && pin != "between" && pin != "at" || stored == null) return stored;
                    // Never silently retarget a stored point to another matching
                    // object in a later frame, including a delayed graph branch.
                    SkillsPlaces visit = Get(c.Brain);
                    bool live = visit.owner == c.Brain && visit.ownerPage == c.Page && visit.ownerNode == c.Node &&
                        visit.pointRun == c.Run && c.Run != null && c.Run.VisitCurrent != null && c.Run.VisitCurrent();
                    if (trigger) return live && true.Equals(stored);
                    return live && visit.point == stored ? stored : null;
                },
                Needs = new[] { new[] { "first", "number" }, new[] { "second", "number" },
                    new[] { "prompt", "number" }, new[] { "departure", "number" },
                    new[] { "look seconds", "number" }, new[] { "wait seconds", "number" },
                    new[] { "timeout", "number" }, new[] { "minutes", "number" },
                    new[] { "result", "number" }, new[] { "context", "number" },
                    new[] { "after node", "number" }, new[] { "result seconds", "number" } },
                Outs = new[] { new[] { "enter", "true/false" }, new[] { "between", "point" },
                    new[] { "respond", "true/false" }, new[] { "at", "point" },
                    new[] { "left", "true/false" }, new[] { "review", "true/false" }, new[] { "changed", "true/false" } } });
        }

        internal static SkillsPlaces Get(SkillsBrain brain)
        {
            object map;
            if (!brain.Kept.TryGetValue(Key, out map)) brain.Kept[Key] = map = new SkillsPlaces();
            return (SkillsPlaces)map;
        }

        internal static string Validate(SkillsGraph graph)
        {
            foreach (SkillsPage page in graph.Pages)
            foreach (SkillsNode node in page.Nodes)
            {
                SkillsDef def = graph.Catalog.Find(node.Type);
                if (def.Hook != "map.visit") continue;
                var c = new SkillsContext { Page = page, Node = node, Def = def };
                var distinct = new HashSet<object>();
                bool check = c.Number("result") != 0 || c.Number("context") != 0 || c.Number("after node") != 0;
                if (check)
                {
                    int after = (int)c.Number("after node");
                    SkillsNode hand = page.Node(after);
                    string hook = hand == null ? null : graph.Catalog.Find(hand.Type).Hook;
                    if (after <= 0 || after != c.Number("after node") ||
                        (hook != "hands.press" && hook != "hands.click" && hook != "hands.hold" && hook != "hands.mousehold"))
                        return "Choose the ID of a press, hold or click on the same page for after node.";
                }
                foreach (string pin in check ? new[] { "first", "second", "prompt", "departure", "result", "context" } :
                    new[] { "first", "second", "prompt", "departure" })
                {
                    double number = c.Number(pin);
                    if (pin == "context" && number == 0) continue;
                    SkillsNode card = page.Node((int)number);
                    object image;
                    if (number != (int)number || card == null || card.Type != "ident" ||
                        !card.Set.TryGetValue("image", out image) || !distinct.Add(image))
                        return "Visit needs distinct image cards on the same page. Check " + pin + ".";
                }
                if (c.Number("timeout") <= c.Number("wait seconds")) return "Leave more time for the prompt than the initial wait.";
            }
            return null;
        }

        private SkillsRun pointRun;
        private object point;
        internal void ArmPoint(SkillsContext c, object value, long frame, int generation)
        {
            point = value;
            SkillsRun run = pointRun = c.Run;
            SkillsBrain brain = c.Brain;
            int tick = brain.Ticks;
            long objectiveVersion = brain.ObjectiveVersion;
            if (run != null) run.VisitCurrent = () => pointRun == run && owner == brain &&
                objectiveVersion == brain.ObjectiveVersion &&
                tick == brain.Ticks && !brain.Stopped && !brain.Suspended && brain.Paused == null &&
                frame > 0 && frame == SkillsIdent.FrameNumber(brain) && generation == Generation;
        }

        private sealed class VisitView
        {
            private readonly SkillsContext current;
            private Rectangle first;
            internal string Problem;
            internal VisitView(SkillsContext c) { current = c; }

            internal bool Read(string pin, out double[] centre)
            {
                centre = null;
                int id = (int)current.Number(pin);
                if (id == 0) return false;
                Rectangle box;
                SkillsIdent.VisitMatch match = SkillsIdent.Visit(current, id, out centre, out box);
                if (match == SkillsIdent.VisitMatch.Absent) return false;
                if (match != SkillsIdent.VisitMatch.Single)
                {
                    if (Problem == null) Problem = (match == SkillsIdent.VisitMatch.Multiple ? "Multiple matches for " :
                        match == SkillsIdent.VisitMatch.Weak ? "Weak contrast for " : "Could not verify ") + pin + ".";
                    return false;
                }
                if (pin == "first") first = box;
                if (pin == "second" && first.IntersectsWith(box)) Problem = "The two landmarks overlap.";
                return true;
            }
        }

        private static object Act(SkillsContext c, Dictionary<string, object> values)
        {
            int first = (int)c.Number("first"), second = (int)c.Number("second");
            double[] a = null, b = null, prompt = null;
            bool seen = false;
            int expected = (int)c.Number("result");
            Result result = Result.Wait;
            long frame = SkillsIdent.FrameNumber(c.Brain);
            SkillsPlaces map = Get(c.Brain);
            int generation = map.Generation;
            SkillsEyes currentEyes = c.Brain.Host as SkillsEyes;
            if (!map.Continuous(currentEyes == null ? frame : currentEyes.Latest) || frame <= map.discardThrough && frame > 0)
            {
                frame = 0;
                if (map.NeedsExample) result = Result.Uncertain;
            }
            else if (frame > 0 && SkillsIdent.CapturedAt(c.Brain) <= c.Brain.ObjectiveAt)
            {
                // A capture can arrive after the goal changes even on the same tick.
                frame = 0;
            }
            else if (!map.Available(c))
            {
                // Another visit node on the same page cannot observe this occurrence.
                frame = 0;
            }
            else if (frame <= 0 && map.owner == c.Brain)
            {
                map.Interrupt(c.Brain);
                map.Hold("Lost the live game view.");
                result = Result.Uncertain;
            }
            if (frame > 0)
            {
                string x = (string)c.Page.Node(first).Set["image"], y = (string)c.Page.Node(second).Set["image"];
                string place = string.CompareOrdinal(x, y) < 0 ? x + y : y + x;
                int marker = (int)c.Number("context");
                if (marker != 0) place = c.Page.Node(marker).Set["image"] + ":" + place;
                SkillsEyes eyes = (SkillsEyes)c.Brain.Host;
                var view = new VisitView(c);
                double[] point;
                bool one = view.Read("first", out a);
                bool two = view.Read("second", out b);
                bool competing = view.Problem != null;
                bool ready = view.Read("prompt", out prompt);
                bool away = view.Read("departure", out point);
                bool context = marker == 0 || view.Read("context", out point);
                bool visible = expected != 0 && view.Read("result", out point);
                double now = eyes.Now;
                string problem = view.Problem;
                if (frame != SkillsIdent.FrameNumber(c.Brain) || generation != map.Generation) problem = "Lost the live game view.";
                else if (map.pending != null && !map.pending.Current()) problem = "Scene, objective or input changed.";
                else if (!context && problem == null) problem = "Check the extra landmark before approaching.";
                else if (visible && map.active == null && problem == null) problem = "The expected result was already visible.";
                if (problem != null && map.active == place)
                {
                    map.Interrupt(c.Brain);
                    map.Hold(problem);
                    result = Result.Uncertain;
                }
                else if (problem != null)
                {
                    // Give competing landmarks the normal look interval. Missing
                    // context alone in an empty scene is not a request for help.
                    result = map.Observe(place, frame, now, one || competing, two, false, false, false,
                        c.Number("look seconds"), c.Number("wait seconds"), c.Number("timeout"), c.Number("minutes") * 60, c);
                    if (result == Result.Uncertain) map.Hold(problem);
                }
                else
                {
                    result = map.Observe(place, frame, now, one, two, one && two && a[0] < b[0], ready, away,
                        c.Number("look seconds"), c.Number("wait seconds"), c.Number("timeout"), c.Number("minutes") * 60, c);
                    if (expected != 0)
                        result = map.CheckResult(c, result, frame, SkillsIdent.CapturedAt(c.Brain), now, visible, away, out seen);
                }
            }
            c.Out("changed", seen);
            c.Out("enter", result == Result.Enter);
            c.Out("respond", result == Result.Prompt);
            c.Out("left", result == Result.Left);
            c.Out("review", result == Result.Uncertain || result == Result.Left && map.NeedsExample);
            double[] between = result == Result.Enter ? new[] { (a[0]+b[0])/2, (a[1]+b[1])/2 } : null;
            if (between != null || result == Result.Prompt)
                map.ArmPoint(c, between ?? prompt, frame, generation);
            c.Out("between", between);
            c.Out("at", result == Result.Prompt ? prompt : null);
            return "";
        }

        private Result CheckResult(SkillsContext c, Result result, long frame, double captured,
            double now, bool visible, bool away, out bool seen)
        {
            seen = false;
            if (result == Result.Enter)
            {
                pending = new Evidence(c, (int)c.Number("after node"), c.Number("result seconds"));
                review = null;
                c.Brain.Outcome = "Waiting for the configured action and a new result.";
            }
            if (pending == null) return result;
            seen = pending.Observe(frame, captured, now, visible, away);
            if (seen)
            {
                resultRun = c.Run;
                resultFrame = frame;
                resultTick = c.Brain.Ticks;
                Status = "New result seen twice. Waiting for departure.";
                c.Brain.Outcome = "New result seen in this visit.";
            }
            if (active == null && !pending.Seen) pending.Fail("Visit ended without a verified result.");
            if (pending.Problem != null)
            {
                c.Brain.Outcome = "Unverified visit.";
                Hold(pending.Problem);
                if (result != Result.Left) result = Result.Uncertain;
            }
            else if (result == Result.Enter || result == Result.Prompt)
                pending.Arm(c.Run, frame);
            if (active == null) pending = null;
            return result;
        }

        internal Result Observe(string place, long frame, double now, bool first, bool second, bool ordered,
            bool prompt, bool departure, double look, double wait, double timeout, double rest, SkillsContext source = null)
        {
            if (source != null && !Available(source)) return Result.Wait;
            Place p;
            if (!known.TryGetValue(place, out p)) known.Add(place, p = new Place());
            // Every node in this job reads the same capture clock. A second
            // poll of the same frame must not reset the first observer.
            if (frame <= p.Frame) return Result.Wait;
            if (lookingAt != null && (p != lookingAt || now - p.Last > SkillsEyes.StaleAfter ||
                source != null && (source.Brain != p.Observer || source.Node != p.Node)))
                DropLandmark();
            if (source != null && (source.Brain != p.Observer || source.Node != p.Node))
            {
                // The cooldown belongs to the place. Consecutive observations
                // belong to one blueprint node, even without a result card.
                p.Observer = source.Brain;
                p.Node = source.Node;
                p.Stable = p.Departed = 0;
                p.Looking = false;
            }
            p.Frame = frame;
            if (now - p.Last > SkillsEyes.StaleAfter)
            {
                p.Stable = p.Departed = 0;
                p.Looking = false;
                if (active == place) { EndVisit(); p.Blocked = true; return Unclear("Lost visual continuity."); }
            }
            p.Last = now;
            if (active != null)
            {
                if (active != place) return Result.Wait;
                double elapsed = now - p.Entered;
                if (elapsed > timeout)
                {
                    EndVisit();
                    p.Departed = 0;
                    p.Blocked = true;
                    return Unclear("No confirmed departure.");
                }
                if (departure && !first && !second && !prompt)
                {
                    if (++p.Departed < 2) return Result.Wait;
                    p.Until = now + rest;
                    EndVisit();
                    Visits++;
                    NeedsExample = false;
                    Status = "Departure confirmed. Places mapped " + known.Count + ", visits " + Visits + ".";
                    return Result.Left;
                }
                p.Departed = 0;

                if (!p.Prompted && prompt && !departure && elapsed >= wait)
                {
                    p.Prompted = true;
                    Status = "Prompt seen. Waiting for departure.";
                    return Result.Prompt;
                }
                return Result.Wait;
            }
            if (!first && !second) { DropLandmark(); p.Stable = 0; p.Looking = false; return Result.Wait; }
            if (p.Blocked) return Unclear("Unverified visit. Review before retrying.");
            if (now < p.Until) { p.Stable = 0; Status = "Recently visited. Skipping."; return Result.Rest; }
            if (!ordered || prompt || departure)
            {
                p.Stable = 0;
                if (!p.Looking) { p.Looking = true; p.Checking = now; }
                if (now - p.Checking >= look)
                {
                    var marker = Landmark;
                    if (marker == null)
                    {
                        lookingAt = p;
                        marker = new SkillsExamples.Landmark();
                        marker.Seen(now);
                        Landmark = marker;
                    }
                    else marker.Seen(now);
                    return Unclear("Landmarks inconclusive. Skipping.");
                }
                Status = "Looking for another landmark.";
                return Result.Wait;
            }
            DropLandmark();
            if (++p.Stable < 2) return Result.Wait;
            review = null;
            active = place;
            if (source != null)
            {
                owner = source.Brain;
                ownerPage = source.Page;
                ownerNode = source.Node;
            }
            p.Looking = p.Prompted = NeedsExample = false;
            p.Stable = p.Departed = 0;
            p.Entered = now;
            Status = "Landmarks confirmed. Waiting for a result.";
            return Result.Enter;
        }

        private Result Unclear(string why)
        {
            review = null;
            Status = why;
            NeedsExample = true;
            return Result.Uncertain;
        }
    }
}
