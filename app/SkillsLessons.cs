using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DesktopNeon.Choices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // One opt-in, single-action objective per graph. No input or provider calls live here.
    internal sealed class SkillsLessons
    {
        private const int Most = 128;
        private readonly object gate = new object();
        private static readonly object files = new object();
        private readonly string path, scope;
        private readonly Dictionary<SkillsBrain, Attempt> attempts = new Dictionary<SkillsBrain, Attempt>();
        private readonly List<Proof> changes = new List<Proof>();
        private readonly HashSet<string> attachedLessons = new HashSet<string>();
        private readonly HashSet<string> heldClicks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int issued;
        private volatile int clickLessons;
        internal bool HasClickLesson { get { return clickLessons > 0; } }
        private readonly List<string> prior;
        private bool closed;
        private SkillsBrain sending;

        // Only this small observation record crosses into the detector thread.
        // The goal stack, graph and its actions stay on the game clock.
        private sealed class ReturnCue
        {
            internal string Label;
            internal bool Words, Absent;
            internal int Matches;
            internal long Frame;
            internal double Last;
            internal string Attempt, Previous;
            internal double SentAt;
            internal int Misses;
            internal bool Missing, Repeated;
            internal int Depth;
            internal SkillsRoutes Routes;

            private void Invalidate()
            {
                Matches = 0;
                Routes.ResetFrames();
            }

            internal double Continuity { get { return Words ? 1.6 : .5; } }

            internal void Observe(List<SkillsSighting> labels, bool words, long frame, double captured, double now)
            {
                if (frame <= Frame || captured <= Last || Words && !words) return;
                if (captured - Last > Continuity) Invalidate();
                Last = captured;
                Frame = frame;
                Missing = false;
                if (now - captured > SkillsEyes.StaleAfter || labels == null) { Invalidate(); return; }
                bool present = false;
                foreach (SkillsSighting s in labels)
                {
                    if (s == null || string.IsNullOrEmpty(s.Label)) { Invalidate(); return; }
                    if (!string.Equals(s.Label, Label, StringComparison.OrdinalIgnoreCase)) continue;
                    // A later duplicate or weak match makes the entire reading
                    // ambiguous, regardless of the order returned by the sensor.
                    if (present || !(s.Score >= .8 && s.Score <= 1)) { Invalidate(); return; }
                    present = true;
                }
                if (!Routes.Observe(labels, present, captured)) { Invalidate(); return; }
                if (!present)
                {
                    Absent = Missing = true;
                    Matches = 0;
                    // A burst is one attempt. Only a later complete observation
                    // can establish that the configured cue is still missing.
                    if (Attempt != null && captured - SentAt >= 1.6)
                    {
                        Misses = Attempt == Previous ? 2 : 1;
                        Previous = Attempt;
                        Attempt = null;
                    }
                }
                else
                {
                    Attempt = Previous = null;
                    Misses = 0;
                    if (Absent) Matches = Math.Min(2, Matches + 1);
                }
            }
        }

        private readonly Dictionary<SkillsBrain, ReturnCue> returns = new Dictionary<SkillsBrain, ReturnCue>();

        // A visual model can spend several graph ticks on one reply. Preserve
        // the decision context, never a key, location or permission to act.
        private long prerequisiteVersion;

        internal sealed class MoveView
        {
            internal readonly SkillsLessons Source;
            internal readonly long Version;
            internal readonly bool Checking, RouteObserved;
            internal readonly int Active, Session;
            internal readonly object Pending;

            // Wait can spend a whole model turn in flight. An output may
            // have started since this proposal, even with no return cue.
            internal bool PassiveWait
            {
                get
                {
                    if (Active > 0) return true;
                    lock (Source.gate)
                    {
                        foreach (var owner in Source.outputs.Keys)
                            if (!owner.Stopped && !owner.Suspended) return true;
                        return false;
                    }
                }
            }

            internal MoveView(SkillsLessons source, long version, int active, bool checking, bool routeObserved, int session, object pending)
            {
                Source = source;
                Version = version;
                Active = active;
                Session = session;
                Checking = checking;
                RouteObserved = routeObserved;
                Pending = pending;
            }

            internal string Note
            {
                get
                {
                    lock (Source.gate)
                        return Checking && Version == Source.prerequisiteVersion && !Source.closed &&
                            Active == Source.ActiveReturns() && Source.privacy == SkillsExamples.Generation ?
                            "\nA prerequisite has only one clear reading. Wait for confirmation before sending input." : "";
                }
            }
        }

        private int ActiveReturns()
        {
            int count = 0;
            foreach (var owner in returns.Keys) if (!owner.Stopped && !owner.Suspended) count++;
            return count;
        }

        private bool CheckingReturn(double now)
        {
            foreach (var pair in returns)
            {
                ReturnCue cue = pair.Value;
                if (!pair.Key.Stopped && !pair.Key.Suspended && cue.Matches == 1 &&
                    now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter) return true;
            }
            return false;
        }

        // Snapshot and prompt use the same fresh, unambiguous observation.
        // Call under gate. Conflicting output checks suppress route hints.
        private ReturnCue PlannerReturn(double now)
        {
            ReturnCue current = null;
            foreach (var pair in returns)
            {
                if (pair.Key.Stopped || pair.Key.Suspended) continue;
                if (current != null) return null;
                current = pair.Value;
            }
            if (current == null || current.Depth < 1 || current.Depth > 8 ||
                !(now >= current.Last && now - current.Last <= SkillsEyes.StaleAfter) ||
                !current.Missing && current.Matches == 0) return null;
            foreach (var pair in outputs)
                if (!pair.Key.Stopped && !pair.Key.Suspended) return null;
            return current;
        }

        // A route observation can expire while the model is answering,
        // even if no later capture arrives to change the evidence version.
        private bool ObservedRoute(double now)
        {
            var cue = PlannerReturn(now);
            return cue != null && cue.Missing && cue.Routes.Observation != SkillsRoutes.Stage.None;
        }

        internal MoveView ObserveMove(double now)
        {
            // Private proposals belong to the turn, while lesson exports and
            // historical reminders remain bound to the original session.
            int session = SkillsExamples.Generation;
            if (!SkillsExamples.Private) return null;
            lock (gate)
            {
                var cue = PendingOutput(now);
                if (cue != null && cue.Cycle == null) cue.Cycle = new object();
                return new MoveView(this, prerequisiteVersion, ActiveReturns(), CheckingReturn(now), ObservedRoute(now), session,
                    cue == null ? null : cue.Cycle);
            }
        }

        internal bool Untracked(MoveView view)
        {
            lock (gate) return view.Source == this && view.Active == 0 && ActiveReturns() == 0 && view.Version == prerequisiteVersion;
        }

        internal string CheckMove(MoveView view, double now)
        {
            lock (gate)
            {
                if (closed || view.Source != this || view.Version != prerequisiteVersion ||
                    view.Session != SkillsExamples.Generation || view.RouteObserved != ObservedRoute(now))
                    return "The Blueprint or its evidence changed. Check the new view before choosing another move.";
                if (view.Active != ActiveReturns()) return "A Blueprint paused or ended. Check the current goal.";
                if (sending != null || Computer.HerOwnActing)
                    return "Another action is in progress. Check its result first.";
                if (view.Checking || CheckingReturn(now))
                    return "A prerequisite needed confirmation. Check the next view before sending input.";
                return null;
            }
        }

        // A return is a past event. Carry it only across the matching graph
        // transition, never as proof that the parent or original task succeeded.
        private sealed class ReturnEvent
        {
            internal SkillsBrain Owner;
            internal long Version;
            internal int Remaining;
            internal double At;
            internal bool Bound;
        }
        private ReturnEvent recentReturn;

        private bool OtherObjective(SkillsBrain brain)
        {
            foreach (var owner in returns.Keys)
                if (owner != brain && !owner.Stopped && !owner.Suspended) return true;
            foreach (var owner in outputs.Keys)
                if (owner != brain && !owner.Stopped && !owner.Suspended) return true;
            return false;
        }

        // A graph tick can return while the system prompt is being built.
        // Only the exact event already published at the start belongs to this turn.
        internal object ReturnTicket()
        {
            lock (gate) return recentReturn != null && recentReturn.Bound ? recentReturn : null;
        }

        // Called once when composing a private visual decision. The five-second
        // limit matches other recent visual hints. Input and goal changes cancel it.
        internal string TakeReturn(double now, bool eligible, object ticket)
        {
            lock (gate)
            {
                var item = recentReturn;
                if (item == null) return "";
                if (eligible && (!item.Bound || !object.ReferenceEquals(item, ticket))) return "";
                recentReturn = null;
                var owner = item.Owner;
                if (!eligible || closed || privacy != SkillsExamples.Generation || sending != null ||
                    Computer.HerOwnActing || owner.Stopped || owner.Suspended ||
                    !(now >= item.At && now - item.At <= 5) ||
                    System.Threading.Interlocked.Read(ref owner.ObjectiveVersion) != item.Version ||
                    OtherObjective(owner)) return "";
                OutputCue output;
                if (outputs.TryGetValue(owner, out output) && output.Ready(now)) return "";
                if (item.Remaining == 0)
                    return "\nThe Blueprint saw its cue twice and returned to the original goal. Its result is unverified.";
                return "\nThe Blueprint saw its cue twice and the parent is active again. " +
                    (item.Remaining == 1 ? "One prerequisite remains open." : item.Remaining + " prerequisites remain open.") +
                    " The original goal is unverified.";
            }
        }

        // A restored prerequisite can reopen the task. Only a new output cycle
        // on that task can satisfy its optional completion check.
        private sealed class OutputCue
        {
            internal string Label;
            internal bool Words, Absent, Conflict, Reminded;
            internal object Cycle;
            internal int Matches;
            internal long Frame;
            internal double Last;

            internal void Reset(double now)
            {
                Last = Math.Max(Last, now);
                Matches = 0;
                Absent = false;
                Cycle = null;
            }

            internal void Observe(List<SkillsSighting> labels, bool read, long frame, double captured, double now)
            {
                if (Conflict || frame <= Frame || captured <= Last || Words && !read) return;
                if (captured - Last > (Words ? 1.6 : SkillsEyes.StaleAfter)) Reset(captured);
                Last = captured;
                Frame = frame;
                if (labels == null || now - captured > SkillsEyes.StaleAfter) { Reset(captured); return; }
                bool present = false, readable = !Words;
                foreach (var item in labels)
                {
                    if (item == null || string.IsNullOrEmpty(item.Label)) { Reset(captured); return; }
                    bool strong = item.Score >= .8 && item.Score <= 1;
                    if (Words && strong && item.Label.StartsWith("word:", StringComparison.OrdinalIgnoreCase)) readable = true;
                    if (!string.Equals(item.Label, Label, StringComparison.OrdinalIgnoreCase)) continue;
                    if (present || !strong) { Reset(captured); return; }
                    present = true;
                }
                if (!readable) { Reset(captured); return; }
                if (!present) { Absent = true; Matches = 0; }
                else if (Absent) Matches = Math.Min(2, Matches + 1);
                if (Matches == 2) Cycle = null;
            }

            internal bool Ready(double now)
            {
                return Matches == 2 && now >= Last && now - Last <= SkillsEyes.StaleAfter;
            }
        }

        private readonly Dictionary<SkillsBrain, OutputCue> outputs = new Dictionary<SkillsBrain, OutputCue>();

        internal void WatchOutput(SkillsBrain brain, string label, double now, bool conflict)
        {
            lock (gate)
            {
                outputs.Remove(brain);
                if (!closed && !string.IsNullOrEmpty(label))
                    outputs[brain] = new OutputCue { Label = label, Last = now, Conflict = conflict,
                        Words = label.StartsWith("word:", StringComparison.OrdinalIgnoreCase) };
            }
        }

        internal bool OutputReady(SkillsBrain brain, string label, double now)
        {
            lock (gate)
            {
                OutputCue cue;
                return !closed && !brain.Stopped && !brain.Suspended && sending == null && !Computer.HerOwnActing &&
                    outputs.TryGetValue(brain, out cue) && cue.Label == label && cue.Ready(now);
            }
        }

        // Called under gate. A report can be reconsidered only for a single
        // active goal with a fresh, clear baseline and no open prerequisite.
        private OutputCue PendingOutput(double now)
        {
            if (closed || sending != null || Computer.HerOwnActing || returns.Count != 0 ||
                privacy != SkillsExamples.Generation) return null;
            foreach (var pair in outputs)
            {
                var cue = pair.Value;
                if (!pair.Key.Stopped && !pair.Key.Suspended && cue.Absent && !cue.Conflict &&
                    cue.Matches < 2 && now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter &&
                    !OtherObjective(pair.Key)) return cue;
            }
            return null;
        }

        internal string RecheckOutput(MoveView earlier, double now)
        {
            lock (gate)
            {
                if (earlier == null || earlier.Source != this || earlier.Pending == null ||
                    earlier.Session != SkillsExamples.Generation) return "";
                var cue = PendingOutput(now);
                if (cue == null || cue.Cycle != earlier.Pending || cue.Reminded || cue.Matches != 1) return "";
                cue.Reminded = true;
                return "\nThe Blueprint has not confirmed your report. One more independent reading is needed." +
                    " Check what is missing before repeating a move. Keep uncertain results unknown.";
            }
        }

        internal string OutputNote(double now)
        {
            lock (gate)
            {
                if (closed) return "";
                string note = "";
                foreach (var item in outputs)
                    if (!item.Key.Stopped && !item.Key.Suspended &&
                        (sending != null || Computer.HerOwnActing || !item.Value.Ready(now)))
                    {
                        note = "\nA Blueprint is still checking for new output. A restored prerequisite alone cannot establish completion. Check the original goal.";
                        break;
                    }
                // Private planner hint only. Never pass route text or actions.
                if (sending == null && !Computer.HerOwnActing)
                    foreach (var item in returns)
                    {
                        ReturnCue cue = item.Value;
                        if (!item.Key.Stopped && !item.Key.Suspended && cue.Repeated && cue.Missing &&
                            now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter)
                            return note + "\nA Blueprint revisited a prerequisite whose cue appeared earlier in this goal. " +
                                "Check what changed before repeating a fix. The earlier cause is unknown.";
                    }
                return note;
            }
        }

        // The caller checks private play, campaign and profile. Do not pass
        // names, controls, positions or cue text into the model reminder.
        internal string PlannerNote(double now)
        {
            lock (gate)
            {
                string note = OutputNote(now);
                if (closed || sending != null || Computer.HerOwnActing) return note;
                var output = PendingOutput(now);
                if (output != null && output.Matches == 1)
                    return note + " One of two fresh output readings. Wait for another before judging the result.";
                if (returns.Count == 0 && outputs.Count == 0) return LessonChange(now);
                ReturnCue current = PlannerReturn(now);
                if (current == null) return note;
                string status = current.Missing ? "The current return cue is missing." + current.Routes.Progress() :
                    current.Matches == 1 ? "One return reading. Wait for another." :
                    "Two return readings. Recheck the parent task before claiming progress.";
                return note + "\nA Blueprint has " + current.Depth +
                    (current.Depth == 1 ? " open prerequisite. " : " open prerequisites. ") + status +
                    " Keep the original goal open until its own result is checked.";
            }
        }

        internal string ReturnGap(SkillsBrain brain, double now)
        {
            lock (gate)
            {
                ReturnCue cue;
                if (closed || sending != null || Computer.HerOwnActing || !returns.TryGetValue(brain, out cue) ||
                    !cue.Missing || !(now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter)) return null;
                string gap = cue.Routes.Gap();
                if (gap != null) return gap;
                if (cue.Attempt != null || cue.Misses < 2) return null;
                return "After two attempts at the same action, the prerequisite cue is still missing. Review the detour before retrying.";
            }
        }

        internal SkillsRoutes.Opportunity RouteIdea(SkillsBrain brain, double now, SkillsRoutes.Opportunity reserve = null)
        {
            lock (gate)
            {
                ReturnCue cue;
                if (closed || sending != null || Computer.HerOwnActing || brain == null || brain.Stopped || brain.Suspended ||
                    !returns.TryGetValue(brain, out cue) || !cue.Missing ||
                    !(now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter)) return null;
                if (reserve != null && !cue.Routes.Consult(reserve)) return null;
                return cue.Routes.Available();
            }
        }

        internal string Choose(SkillsBrain brain, SkillsRun run, SkillsEyes eyes)
        {
            lock (gate)
            {
                ReturnCue cue;
                double now = eyes.Now;
                if (closed || sending != null || Computer.HerOwnActing || !returns.TryGetValue(brain, out cue) ||
                    !cue.Missing || !(now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter)) return null;
                string name = cue.Routes.Select(run);
                if (name != null)
                {
                    object pick = run.RoutePick;
                    run.RouteCurrent = delegate
                    {
                        lock (gate)
                        {
                            double at = eyes.Now;
                            return !closed && !Computer.HerOwnActing && cue.Routes.Current(pick) &&
                                at >= cue.Last && at - cue.Last <= SkillsEyes.StaleAfter;
                        }
                    };
                }
                return name;
            }
        }

        internal void WatchReturn(SkillsBrain brain, string label, double now, SkillsRoutes routes, string parent, string need, bool repeated = false)
        {
            lock (gate)
            {
                ReturnCue priorCue;
                if (sending == brain) InterruptGesture();
                if (returns.ContainsKey(brain) || !string.IsNullOrEmpty(label)) prerequisiteVersion++;
                if (returns.TryGetValue(brain, out priorCue)) priorCue.Routes.Disturb();
                if (recentReturn != null)
                {
                    // ConfirmReturn runs just before the graph pops one level.
                    // Publish only after the graph clock has rebound its parent.
                    if (!recentReturn.Bound && recentReturn.Owner == brain &&
                        recentReturn.Version == brain.ObjectiveVersion &&
                        recentReturn.Remaining == SkillsScreen.DetourDepth(brain) &&
                        (recentReturn.Remaining == 0) == string.IsNullOrEmpty(label))
                        recentReturn.Bound = true;
                    else recentReturn = null;
                }
                if (closed || string.IsNullOrEmpty(label)) { returns.Remove(brain); return; }
                routes.Bind(brain.Graph, parent, need, label);
                returns[brain] = new ReturnCue { Label = label, Last = now, Routes = routes, Repeated = repeated,
                    Depth = SkillsScreen.DetourDepth(brain),
                    Words = label.StartsWith("word:", StringComparison.OrdinalIgnoreCase) };
            }
        }

        internal SkillsRoutes.Receipt ConfirmReturn(SkillsBrain brain, string label, double now)
        {
            bool privatePlay = privacy == SkillsExamples.Generation && SkillsExamples.Private;
            lock (gate)
            {
                ReturnCue cue;
                if (closed || brain.Stopped || brain.Suspended || sending != null || Computer.HerOwnActing ||
                    !returns.TryGetValue(brain, out cue) || cue.Label != label || cue.Matches != 2 ||
                    !(now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter)) return null;
                recentReturn = privatePlay && cue.Depth > 0 && cue.Depth <= 8 && !OtherObjective(brain) ?
                    new ReturnEvent { Owner = brain, Version = brain.ObjectiveVersion + 1,
                        Remaining = cue.Depth - 1, At = cue.Last } : null;
                return cue.Routes.ReturnEvidence();
            }
        }
        private double after = double.NegativeInfinity;
        private static readonly Regex Record = new Regex(@"\A[a-f0-9]{64} [WF?] [0-9]{1,10} [0-9]{1,10} [0-9]{1,5}\z");

        internal static string Id(string key)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "").ToLowerInvariant();
        }

        // Keep game and save identifiers local to this review. Earlier log rows lack a witnessed session
        // and cannot supply new Seed evidence.
        private sealed class Proof
        {
            internal string Row, Revision, Name;
            // Private session only. Neither the log row nor Seed receives these labels.
            internal string Trigger, Action, Expected, Observed;
            internal string Lesson { get { return Revision + ":" + Name; } }
            internal long ObservedAt, Contrast;
            internal int Number;
        }

        private sealed class Session
        {
            internal string Profile, Game, Path, Stamp;
            internal int Privacy, Number;
            internal long Generation = 1;
            internal List<Proof> Proofs;
            internal HashSet<string> Attached;
            internal string Context;
            internal readonly Dictionary<string, int> Revisions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            internal List<string> Rows;
        }

        private readonly string profile, game;
        private readonly int privacy, number;
        private static int latest;
        private static Session last;

        // Each action here is a specific issued tap or motion on a particular
        // trigger occurrence. This read-only replay never selects or grants input.
        internal sealed class Results
        {
            private readonly Session run;
            private readonly SeedReplay history;
            private readonly SeedScope identity;
            private readonly string name, original;
            private readonly List<Proof> matching = new List<Proof>();
            internal readonly List<string> Lines = new List<string>();
            internal readonly string Summary;
            internal readonly string Revision;
            private readonly SeedEvaluation.Practice practice;
            private readonly Proof focus;

            // Earlier rows have no trustworthy session or raw cue details. Keep
            // their original positions for removal and never give them to Seed.
            private readonly List<int> earlierRows;
            private readonly long generation;

            private Results(Session session, string saved, string graph, bool earlier = false)
            {
                run = session;
                name = saved;
                original = graph;
                Revision = Id(graph);
                generation = run.Generation;
                if (earlier)
                {
                    earlierRows = new List<int>();
                    string key = LessonKey(run.Context, saved, Revision);
                    if (!run.Attached.Contains(key)) return;
                    int won = 0, failed = 0;
                    for (int i = 0; i < run.Rows.Count - run.Proofs.Count; i++)
                    {
                        string row = run.Rows[i];
                        if (!row.StartsWith(key, StringComparison.Ordinal)) continue;
                        earlierRows.Add(i);
                        if (row[65] == 'W') won++;
                        if (row[65] == 'F') failed++;
                        Lines.Add(Line(earlierRows.Count, row.Split(' ')));
                    }
                    Summary = Counts(won, failed, Lines.Count - won - failed);
                    return;
                }
                foreach (var proof in run.Proofs)
                    if (proof.Revision == Revision && string.Equals(proof.Name, name, StringComparison.OrdinalIgnoreCase))
                        matching.Add(proof);
                if (matching.Count == 0) return;

                // Keep the graph identity stable across withdrawals in this run.
                identity = new SeedScope { Source = 88, Actor = 1, Recipient = 1, World = run.Number,
                    Branch = 1, Goal = 167, Revision = run.Revisions[matching[0].Lesson], Generation = run.Generation,
                    Effect = 1, Meanings = 1 };
                var lessons = new Dictionary<long, SeedReplay>();
                var owners = new Dictionary<long, Proof>();
                foreach (var proof in run.Proofs)
                {
                    // A revision under a different saved name is a separate lesson.
                    // The shared evaluator receives only this session's numeric IDs.
                    if (string.IsNullOrEmpty(proof.Name)) continue;
                    var scope = identity;
                    scope.Revision = run.Revisions[proof.Lesson];
                    SeedReplay stream;
                    if (!lessons.TryGetValue(scope.Revision, out stream))
                    {
                        lessons.Add(scope.Revision, stream = new SeedReplay(scope));
                        owners.Add(scope.Revision, proof);
                    }
                    string[] fields = proof.Row.Split(' ');
                    bool won = fields[1] == "W", failed = fields[1] == "F";
                    int ms = int.Parse(fields[4], CultureInfo.InvariantCulture);
                    var item = new SeedDecision {
                        Scope = scope, Occurrence = proof.Number, ObservedAt = proof.ObservedAt,
                        Origin = Origin.Witnessed, Responsible = won || failed ? identity.Actor : 0,
                        Action = proof.Number, Options = new[] { new Idea(proof.Number, 1, 1) },
                        Expected = 1, Observed = won ? 1 : failed ? 2 : 0, ElapsedMs = ms,
                        Outcome = won ? SeedOutcome.Confirmed : failed ? SeedOutcome.Failed : SeedOutcome.Unknown
                    };
                    if (!stream.Record(item, scope, true)) throw new InvalidOperationException("Invalid lesson evidence.");
                    if (scope.Revision != identity.Revision) continue;
                    Lines.Add(Line(proof.Number, fields));
                }
                history = lessons[identity.Revision];
                // The selected graph was checked by ReadResults. A different
                // saved graph must still match before it can win or tie.
                practice = SeedEvaluation.PracticeFirst(identity, true, lessons,
                    revision => revision == identity.Revision || SavedVersion(owners[revision]));
                if (practice.Revision != 0) focus = owners[practice.Revision];
                var review = SeedEvaluation.Review(history, identity, true);
                Summary = Counts(review.Confirmed, review.Failed, review.Unknown);
            }

            private static string Line(int number, string[] fields)
            {
                return "#" + number + "     " + (fields[1] == "W" ? "Success cue" :
                    fields[1] == "F" ? "Failure cue" : "Unconfirmed") + "     /     Frames " +
                    fields[2] + " to " + fields[3] + "     /     " + fields[4] + " ms";
            }

            internal static string Counts(int confirmed, int failed, int unknown)
            {
                return confirmed + (confirmed == 1 ? " success, " : " successes, ") +
                    failed + (failed == 1 ? " failure, " : " failures, ") + unknown + " unconfirmed.";
            }

            private bool SavedVersion(Proof proof)
            {
                string text = SkillsTool.GraphText(run.Game, proof.Name);
                return text != null && Id(text) == proof.Revision;
            }

            // Advice in the private results dialog only. Never open another graph,
            // include its title in a model prompt, or start an input from this hint.
            internal string PracticeHint()
            {
                lock (files)
                {
                    if (focus == null || !Current) return null;
                    bool here = practice.Revision == identity.Revision;
                    if (!here && (!SavedVersion(focus) || !Current)) return null;
                    if (here)
                    {
                        // A withdrawn result cannot be replaced by an older win.
                        // Both failures must point to the same surviving example.
                        var first = matching.Find(p => p.Number == practice.Previous);
                        var last = matching.Find(p => p.Number == practice.Latest);
                        if (first != null && last != null && first.Contrast > 0 && first.Contrast == last.Contrast &&
                            matching.Exists(p => p.Number == first.Contrast && p.Row[65] == 'W'))
                            return PracticeText(null, practice, first.Contrast);
                    }
                    return PracticeText(here ? null : focus.Name, practice);
                }
            }

            internal static string PracticeText(string other, SeedEvaluation.Practice priority, long contrast = 0)
            {
                string compare = "Compare #" + priority.Previous + " and #" + priority.Latest;
                if (contrast > 0) compare += " with success cue #" + contrast;
                string delay = "Detecting " + priority.Failures + " failure cues took " + priority.ElapsedMs + " ms.";
                if (other != null) return "Review \"" + other + "\" next.\r\n" + delay;
                return compare + ". " + delay + " Check the trigger and binding. Withdraw any mistaken result.";
            }

            internal static Results Open(string app, string saved, string graph)
            {
                return ReadResults(app, saved, graph, false);
            }

            internal static Results Earlier(string app, string saved, string graph)
            {
                return ReadResults(app, saved, graph, true);
            }

            private static Results ReadResults(string app, string saved, string graph, bool earlier)
            {
                lock (files)
                {
                    if (last == null || graph == null || last.Game != app || string.IsNullOrEmpty(saved) ||
                        !Available(last, saved, graph)) return null;
                    var snapshot = new Results(last, saved, graph, earlier);
                    return snapshot.Lines.Count == 0 ? null : snapshot;
                }
            }

            private static bool Available(Session session, string saved, string graph)
            {
                return last == session && session.Profile == SkillsPaths.Data && session.Privacy == SkillsExamples.Generation &&
                    SkillsExamples.Private && SkillsJobs.LiveFor(session.Game) == null &&
                    SkillsTool.GraphText(session.Game, saved) == graph && SameFile(session);
            }

            internal bool Current
            {
                get { lock (files) return run.Generation == generation && Available(run, name, original); }
            }

            internal string[] Details(int index)
            {
                lock (files)
                {
                    if (index < 0 || index >= Lines.Count || !Current) return null;
                    if (earlierRows != null) return new[] { "Unknown", "Unknown", "Unknown", "Unknown" };
                    Proof proof = matching[index];
                    return new[] { proof.Trigger, proof.Action, proof.Expected, proof.Observed };
                }
            }

            // Locate by issued occurrence, even for identical results. The log has
            // a prefix from earlier sessions which this editor must preserve.
            internal bool Withdraw(int index)
            {
                lock (files)
                {
                    if (index < 0 || index >= Lines.Count || !Current) return false;
                    if (earlierRows != null)
                    {
                        var kept = new List<string>(run.Rows);
                        kept.RemoveAt(earlierRows[index]);
                        run.Generation++;
                        return Commit(kept, -1);
                    }
                    Proof target = matching[index];
                    int pos = run.Proofs.IndexOf(target);
                    if (pos < 0) return false;
                    int row = run.Rows.Count - run.Proofs.Count + pos;
                    if (row < 0 || run.Rows[row] != target.Row) return false;

                    long generation = run.Generation + 1;
                    if (!history.Forget(target.Number, generation)) return false;
                    // A failed write invalidates this view too. Reopening rebuilds
                    // from the committed records, never a partially changed preview.
                    run.Generation = generation;
                    var updated = identity;
                    updated.Generation = generation;
                    var survivors = history.Inspect(updated, true);
                    if (survivors == null || survivors.Length != matching.Count - 1) return false;
                    var retained = new HashSet<long>();
                    foreach (var decision in survivors) retained.Add(decision.Occurrence);
                    var next = run.Rows.GetRange(0, run.Rows.Count - run.Proofs.Count);
                    foreach (var proof in run.Proofs)
                        if (!matching.Contains(proof) || retained.Contains(proof.Number)) next.Add(proof.Row);
                    if (next.Count != run.Rows.Count - 1 || retained.Contains(target.Number)) return false;
                    return Commit(next, pos);
                }
            }

            private bool Commit(List<string> next, int removeProof)
            {
                try
                {
                    if (!Available(run, name, original)) return false;
                    string stamp = Write(run.Path, next, () => Available(run, name, original));
                    if (stamp == null) return false;
                    run.Stamp = stamp;
                    if (removeProof >= 0) run.Proofs.RemoveAt(removeProof);
                    run.Rows = next;
                    SkillsTool.ForgetReview(run.Profile, run.Game, name);
                    return true;
                }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
        }

        private static string Stamp(string file)
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length > 32768 || (info.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            return Id(Convert.ToBase64String(File.ReadAllBytes(file)));
        }

        private static bool SameFile(Session session)
        {
            try { return session.Stamp != null && session.Stamp == Stamp(session.Path); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static string Write(string file, List<string> rows, Func<bool> still = null)
        {
            string staged = file + "." + Guid.NewGuid().ToString("N") + ".new";
            using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                foreach (string row in rows) writer.WriteLine(row);
            string stamp = Stamp(staged);
            if (stamp == null || still != null && !still()) return null;
            if (File.Exists(file)) File.Replace(staged, file, null);
            else File.Move(staged, file);
            return stamp;
        }

        internal SkillsLessons(string data, string app, string player)
        {
            scope = Id(app + "\n" + player);
            if (!string.IsNullOrEmpty(data))
                path = Path.Combine(SkillsPaths.App(data, app), "outcomes.log");
            profile = data;
            game = app;
            privacy = SkillsExamples.Generation;
            lock (files)
            {
                if (path != null && profile == SkillsPaths.Data)
                {
                    last = null;
                    latest++;
                    if (SkillsExamples.Private) number = latest;
                }
                prior = Read();
            }
        }

        private List<string> Read()
        {
            List<string> rows = new List<string>();
            try
            {
                if (path != null && File.Exists(path) && new FileInfo(path).Length <= 32768)
                    foreach (string row in File.ReadAllLines(path))
                        if (Record.IsMatch(row)) SkillsData.Keep(rows, row, Most);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return rows;
        }

        private sealed class Attempt
        {
            internal string Key, Action, Name, Revision;
            // A live graph edit changes the evidence key, not the outstanding click.
            internal string ClickKey { get { return string.IsNullOrEmpty(Name) ? Key : "saved:" + Name; } }
            internal int Legacy;
            internal bool FailedHere;
            internal SeedEvaluation.OutcomeRun Pattern;
            internal bool ChangedResult;

            internal void ResetPattern()
            {
                Pattern.Observe(0);
                ChangedResult = false;
            }
            internal int FramesNeeded { get { return 1 + Math.Min(2, Failures + Legacy); } }
            internal SkillsBrain Brain;
            internal string[] Labels;
            internal bool Words, Pending, WaitForChange, Click, NeedsTarget;
            internal SkillsClickView View;
            private bool qualified;
            internal bool Qualified
            {
                get { return qualified && (View == null || !View.Changed); }
                set { qualified = value; }
            }
            internal SkillsSighting Target;
            internal long Frame, Start;
            internal int Ready, Result, Consecutive, Failures, Unclear;
            internal double At, Last = double.NegativeInfinity;
        }

        // Private planner context only. The caller holds gate and checks
        // the current campaign. A historical log cannot establish this change.
        private string LessonChange(double now)
        {
            if (!PrivateLesson() || attempts.Count != 1) return "";
            foreach (Attempt a in attempts.Values)
            {
                if (a.ChangedResult && !a.Pending && !a.Brain.Stopped && !a.Brain.Suspended &&
                    now >= a.Last && now - a.Last <= SkillsEyes.StaleAfter)
                    return a.Pattern.Matching >= 2 ?
                        "\nRepeated failure cue after success. Compare the choices. Cause unknown. An untested option might still work. Which one?" :
                        "\nA Blueprint saw success cues on repeated attempts with the same action. " +
                        "It now sees a failure cue. The cause is unknown. Check what changed before retrying.";
            }
            return "";
        }

        private bool PrivateLesson()
        {
            return number > 0 && number == System.Threading.Volatile.Read(ref latest) &&
                profile == SkillsPaths.Data && privacy == SkillsExamples.Generation && SkillsExamples.Private;
        }

        // Scope the stored threshold exactly like the Results list. Two named
        // copies may describe different tasks even when every byte matches.
        private static string LessonKey(string context, string name, string revision)
        {
            return Id("lesson-v2\n" + context + "\n" + revision + "\n" + (name ?? "").ToUpperInvariant());
        }

        internal void Add(SkillsBrain brain, double attached = double.NegativeInfinity)
        {
            SkillsGraph graph = brain.Graph;
            if (graph.Lesson == null || string.IsNullOrEmpty(graph.Revision)) return;
            var attempt = new Attempt { Brain = brain, Name = graph.SavedName, Revision = graph.Revision,
                Key = LessonKey(scope, graph.SavedName, graph.Revision), Labels = (string[])graph.Lesson.Clone(),
                Words = graph.Lesson[0].StartsWith("word:", StringComparison.Ordinal),
                NeedsTarget = graph.Pages.Exists(p => p.Nodes.Exists(n => graph.Catalog.Find(n.Type).Hook == "hands.click")) };
            lock (gate)
            {
                if (closed || attempts.ContainsKey(brain)) return;
                if (!string.IsNullOrEmpty(attempt.Name)) attachedLessons.Add(attempt.Key);
                // Replay in order. A named success clears earlier caution,
                // never a later miss written by a previous version of Neon.
                string legacy = Id(scope + graph.Revision);
                foreach (string row in prior)
                {
                    if (row.StartsWith(attempt.Key, StringComparison.Ordinal))
                    {
                        attempt.Failures = Tally(attempt.Failures, row[65]);
                        if (row[65] == 'W') attempt.Legacy = 0;
                    }
                    else if (row.StartsWith(legacy, StringComparison.Ordinal))
                        attempt.Legacy = Tally(attempt.Legacy, row[65]);
                }
                attempt.Last = attached;
                attempts[brain] = attempt;
                if (attempt.NeedsTarget) clickLessons++;
            }
        }

        internal string Review(SkillsBrain brain)
        {
            lock (gate)
            {
                Attempt a;
                ReturnCue cue;
                string progress = "";
                if (returns.TryGetValue(brain, out cue))
                {
                    string action = cue.Attempt ?? cue.Previous;
                    progress = cue.Routes.Review();
                    if (action != null && progress == "") progress = "Last attempt " + action + ". ";
                    progress += !cue.Absent ? "Waiting for a clear baseline. " :
                        cue.Matches == 2 ? "Return cue observed twice. Recheck before returning. " : "Watching for the return cue. ";
                }
                else if (brain.Suspended) progress = SkillsScreen.PausedRoutes(brain);
                OutputCue output;
                if (outputs.TryGetValue(brain, out output))
                {
                    var eyes = brain.Host as SkillsEyes;
                    progress += output.Conflict ? "Choose a different output from the prerequisite cue. " :
                        eyes != null && OutputReady(brain, output.Label, eyes.Now) ? "New output seen twice. " :
                        output.Absent ? "Waiting for two fresh output readings. " : "Waiting for a clear view without the output. ";
                }
                if (!attempts.TryGetValue(brain, out a)) return progress;
                if (a.NeedsTarget && heldClicks.Contains(a.ClickKey)) return progress + ClickHold;
                return progress + (a.Pending ? "Checking result" : a.Qualified ? "Trigger ready" : "Waiting for evidence") +
                    ", recent misses " + a.Failures + ". Need " + a.FramesNeeded +
                    (a.FramesNeeded == 1 ? " fresh trigger frame." : " fresh trigger frames.") +
                    (a.Legacy == 0 ? "" : " Earlier results lack a saved name. Extra checks only.");
            }
        }

        // Only the graph tick changes an objective. Cut off queued captures under
        // the observation lock without reading the mutable goal list on the eyes thread.
        internal void ChangeObjective(SkillsBrain brain, double now)
        {
            lock (gate)
            {
                Attempt a;
                if (closed || !attempts.TryGetValue(brain, out a)) return;
                if (a.Pending) End(a, '?', now);
                a.Target = null;
                a.Last = Math.Max(a.Last, now);
                a.ResetPattern();
                a.Qualified = a.FailedHere = false;
                a.Ready = a.Unclear = 0;
                // Keep learned caution and require an issued trigger to clear as usual.
            }
        }

        internal void Detach(SkillsBrain brain, double now)
        {
            lock (gate)
            {
                ReturnCue priorCue;
                if (sending == brain) InterruptGesture();
                if (returns.TryGetValue(brain, out priorCue)) priorCue.Routes.Disturb();
                recentReturn = null;
                if (returns.Remove(brain)) prerequisiteVersion++;
                outputs.Remove(brain);
                Attempt a;
                if (!attempts.TryGetValue(brain, out a)) return;
                if (a.Pending) End(a, '?', now);
                attempts.Remove(brain);
                if (a.NeedsTarget) clickLessons--;
            }
        }

        private static int Tally(int failures, char result)
        {
            return result == 'F' ? Math.Min(2, failures + 1) : result == 'W' ? 0 : failures;
        }

        private static string Cue(Attempt a, int index)
        {
            return a.Words ? a.Labels[index].Substring(5) : a.Labels[index];
        }

        private void End(Attempt a, char result, double now, bool uncertain = false)
        {
            int ms = (int)Math.Min(99999, Math.Max(0, (now - a.At) * 1000));
            if (changes.Count == Most) changes.RemoveAt(0);
            changes.Add(new Proof { Name = a.Name, Revision = a.Revision,
                Trigger = Cue(a, 0), Action = a.Action, Expected = Cue(a, 1),
                Observed = result == 'W' ? Cue(a, 1) : result == 'F' ? Cue(a, 2) : "Unknown",
                Number = ++issued, ObservedAt = DateTime.UtcNow.Ticks, Row = string.Format(CultureInfo.InvariantCulture,
                    "{0} {1} {2} {3} {4}", a.Key, result, a.Start, a.Frame, ms) });
            SkillsData.Keep(prior, changes[changes.Count - 1].Row, Most);
            // Only the two exclusive, verified outcomes participate. The
            // same click label can refer to different targets, so omit clicks.
            if (result == '?' || a.Action == "Unknown" || a.NeedsTarget || !PrivateLesson())
                a.ResetPattern();
            else
            {
                a.Pattern.Observe(result == 'W' ? 1 : 2, issued);
                if (result == 'F') changes[changes.Count - 1].Contrast = a.Pattern.PreviousOccurrence;
                a.ChangedResult = result == 'F' && a.Pattern.Previous >= 2;
            }
            a.Failures = Tally(a.Failures, result);
            if (result == 'W') a.Legacy = 0;
            if (result != '?') a.FailedHere = result == 'F';
            // Request help only for repeated inconclusive trials in this run. A
            // takeover, pause or stop is neither a failed trial nor a reason to ask.
            if (result != '?') a.Unclear = 0;
            else if (uncertain) a.Unclear = Math.Min(2, a.Unclear + 1);
            a.Brain.Outcome = result == 'W' ? "Success cue confirmed." : result == 'F' ? "Failure cue confirmed." : "Unconfirmed.";
            if (a.Click && result == '?') heldClicks.Add(a.ClickKey);
            a.Click = false;
            a.Pending = a.Qualified = false;
            a.Result = a.Consecutive = a.Ready = 0;
        }

        // A partial read cannot prove that an opposing cue was absent. Word evidence
        // uses the full fresh OCR list, independent of the screen node display limit.
        private static int CueBits(Attempt a, List<SkillsSighting> evidence, out int starts)
        {
            starts = 0;
            if (evidence == null || a.Words && evidence.Count == 0) return -1;
            int bits = 0;
            foreach (SkillsSighting sight in evidence)
            {
                if (sight == null) return -1;
                for (int i = 0; i < 3; i++)
                {
                    if (!string.Equals(sight.Label, a.Labels[i], StringComparison.OrdinalIgnoreCase)) continue;
                    if (!(sight.Score >= .80 && sight.Score <= 1)) return -1;
                    if (i == 0) starts++;
                    bits |= 1 << i;
                }
            }
            return bits;
        }

        // Only screen-space detections can locate a trigger. The uncapped OCR list
        // is in capture pixels and must never supply coordinates for a gesture.
        private static SkillsSighting Trigger(Attempt a, List<SkillsSighting> labels, bool continuous)
        {
            SkillsSighting selected = null;
            foreach (SkillsSighting sight in labels)
            {
                if (sight == null || !string.Equals(sight.Label, a.Labels[0], StringComparison.OrdinalIgnoreCase)) continue;
                if (selected != null || !(sight.Score >= .80 && sight.Score <= 1)) return null;
                selected = sight;
            }
            var prior = a.Target;
            if (continuous && prior != null && selected != null && prior.X == selected.X && prior.Y == selected.Y &&
                prior.Width == selected.Width && prior.Height == selected.Height) return prior;
            if (selected == null) return null;
            return new SkillsSighting { X = selected.X, Y = selected.Y, Width = selected.Width, Height = selected.Height };
        }

        // Two independent frames must agree. A cached OCR result is never a second observation.
        internal void Observe(List<SkillsSighting> labels, bool freshWords, long frame, double captured, double now)
        {
            ObserveFrame(labels, freshWords, frame, captured, now, true, labels);
        }

        internal void ObserveFrame(List<SkillsSighting> labels, bool freshWords, long frame, double captured,
            double now, bool complete, List<SkillsSighting> fullRead)
        {
            ObserveView(labels, freshWords, frame, captured, now, complete, fullRead, null);
        }

        internal void ObserveView(List<SkillsSighting> labels, bool freshWords, long frame, double captured,
            double now, bool complete, List<SkillsSighting> fullRead, SkillsFrame image)
        {
            lock (gate)
            {
                if (closed || Computer.HerOwnActing || sending != null || !(captured > after && captured >= 0 && captured <= now) ||
                    double.IsInfinity(now)) return;
                foreach (OutputCue output in outputs.Values)
                    output.Observe(complete ? (output.Words ? fullRead : labels) : null, freshWords || !complete, frame, captured, now);
                foreach (ReturnCue cue in returns.Values)
                {
                    int previous = cue.Matches;
                    bool missing = cue.Missing;
                    var stage = cue.Routes.Observation;
                    double last = cue.Last;
                    cue.Observe(cue.Words ? fullRead : complete ? labels : null, freshWords, frame, captured, now);
                    // Identical fresh frames leave a proposal intact. Even a
                    // brief change and return invalidates the previous view.
                    if (cue.Matches != previous || cue.Missing != missing || stage != cue.Routes.Observation ||
                        missing && stage != SkillsRoutes.Stage.None && cue.Last - last > cue.Continuity)
                        prerequisiteVersion++;
                }
                foreach (Attempt a in attempts.Values)
                {
                    if (a.Brain.Stopped || a.Brain.Suspended)
                    {
                        a.ResetPattern();
                        a.Target = null;
                        a.Qualified = false;
                        if (a.Pending) End(a, '?', now);
                        continue;
                    }
                    if (frame <= a.Frame || captured <= a.Last || a.Words && !freshWords) continue;
                    double gap = captured - a.Last;
                    a.Last = captured;
                    a.Frame = frame;
                    int starts;
                    int bits = CueBits(a, a.Words ? fullRead : complete ? labels : null, out starts);
                    bool stale = now - captured > SkillsEyes.StaleAfter;
                    bool continuous = gap <= (a.Words ? 1.6 : .5);
                    if (stale || !continuous || bits != 4) a.ChangedResult = false;
                    var prior = a.Target;
                    // The pooled frame belongs to the reader. Retain only its
                    // revocable identity. Never count a visual change as a result.
                    SkillsClickView view = a.NeedsTarget && image != null ? image.ClickView : null;
                    bool current = image == null || image.Number == frame && view != null && !view.Changed;
                    a.Target = a.NeedsTarget && current && bits == 1 && starts == 1 && !stale ?
                        Trigger(a, labels, continuous && a.View == view) : null;
                    a.View = view;
                    if (bits < 0)
                    {
                        a.Ready = a.Consecutive = 0;
                        a.Qualified = false;
                        if (a.Pending && now - a.At > 6) End(a, '?', now, true);
                        continue;
                    }
                    if (!stale && (bits & 1) == 0) a.WaitForChange = false;
                    if (bits != 1 || stale) a.Qualified = false;
                    if (!a.Pending)
                    {
                        // Do not consume Seen on a duplicate, or combine two
                        // different targets to satisfy a stricter trigger threshold.
                        if (!continuous || prior != a.Target) a.Ready = 0;
                        a.Ready = !stale && bits == 1 && (!a.NeedsTarget || a.Target != null) ?
                            Math.Min(3, a.Ready + 1) : 0;
                        a.Qualified = !a.WaitForChange && !(a.NeedsTarget && heldClicks.Contains(a.ClickKey)) && a.Ready >= a.FramesNeeded;
                        continue;
                    }
                    if (stale || !continuous || now - a.At > 6 || (bits & 6) == 6)
                    {
                        End(a, '?', now, true);
                        continue;
                    }
                    if (bits != 2 && bits != 4) { a.Consecutive = 0; continue; }
                    a.Consecutive = bits == a.Result ? a.Consecutive + 1 : 1;
                    a.Result = bits;
                    if (a.Consecutive >= 2) End(a, bits == 2 ? 'W' : 'F', now);
                }
            }
        }

        internal string CoachingGap(SkillsBrain brain, double now)
        {
            lock (gate)
            {
                Attempt a;
                if (closed || !attempts.TryGetValue(brain, out a) || sending != null) return null;
                if (a.Pending && now - a.At > 6) End(a, '?', now, true);
                if (a.Pending) return null;
                if (a.NeedsTarget && heldClicks.Contains(a.ClickKey)) return ClickHold;
                if (a.Unclear >= 2) return "Two lesson results were unclear. Look for a separate result cue before trying again.";
                if (a.Failures < 2) return null;
                if (a.FailedHere) return "Two attempts had a failure cue.";
                // Earlier attempts cannot establish today's goal or campaign.
                // Wait for the relevant trigger to return before offering help.
                return a.Ready > 0 && now >= a.Last && now - a.Last <= SkillsEyes.StaleAfter ?
                    "This cue is visible again. Two earlier attempts had failure cues. Check that the current goal and controls still match." : null;
            }
        }

        internal bool Qualified(SkillsBrain brain)
        {
            lock (gate) return !closed && attempts.ContainsKey(brain) && attempts[brain].Qualified;
        }

        private const string ClickHold = "Click unconfirmed. Check its effect before starting a new run. No repeat this run.";

        private sealed class Selection
        {
            internal SkillsSighting Target;
            internal int Tick;
            internal long Frame;
        }

        // A branch retains only the identity of the uninterrupted observation it
        // started with. A later sighting at the old position is a different target.
        internal object SelectTarget(SkillsBrain brain, SkillsNode node, Dictionary<string, object> values)
        {
            lock (gate)
            {
                Attempt a;
                if (!attempts.TryGetValue(brain, out a) || !a.Qualified || a.Target == null) return null;
                var target = a.Target;
                if (node != null && brain.Graph.Catalog.Find(node.Type).Hook == "eyes.seen" &&
                    string.Equals(SkillsData.Text(SkillsData.Field(node.Set, "label")), a.Labels[0], StringComparison.OrdinalIgnoreCase))
                {
                    object point;
                    var centre = values != null && values.TryGetValue("centre", out point) ? point as double[] : null;
                    if (centre == null || centre.Length != 2 || target.X + target.Width / 2 != centre[0] ||
                        target.Y + target.Height / 2 != centre[1]) return null;
                }
                return new Selection { Target = target, Tick = brain.Ticks, Frame = a.Frame };
            }
        }

        // An immediate reflex can use its own observation. A delayed click needs
        // another agreeing capture. Do not block the game clock while it arrives.
        internal bool WaitingForTarget(SkillsBrain brain, SkillsRun run, double now)
        {
            var selected = run.LessonTarget as Selection;
            if (selected == null || selected.Tick == brain.Ticks) return false;
            lock (gate)
            {
                Attempt a;
                return !closed && attempts.TryGetValue(brain, out a) && a.Qualified && a.Target == selected.Target &&
                    a.Frame == selected.Frame && now >= a.Last && now - a.Last <= (a.Words ? 1.6 : .5);
            }
        }

        private static bool Matches(Attempt a, SkillsRun run, double[] at)
        {
            var selected = run == null ? null : run.LessonTarget as Selection;
            if (selected == null || selected.Target != a.Target || at == null || at.Length != 2 ||
                selected.Tick != a.Brain.Ticks && selected.Frame >= a.Frame) return false;
            // A timer can still read a point saved by an older Seen event.
            // Check the exact rounded pixels passed to Button, not just the trigger.
            var box = a.Target;
            double x = Math.Round(at[0]), y = Math.Round(at[1]);
            return x >= box.X && x < box.X + box.Width && y >= box.Y && y < box.Y + box.Height;
        }

        private SkillsRoutes sendingRoute;
        private volatile object sendingClick;
        internal bool BeginGesture(SkillsBrain brain, SkillsRun run, double now, bool lesson, bool held, string hook)
        {
            return Reserve(brain, run, now, lesson, held, hook, null);
        }

        internal bool Reserve(SkillsBrain brain, SkillsRun run, double now, bool lesson, bool held, string hook, double[] at)
        {
            Func<double, bool> unused;
            return ReserveInput(brain, run, now, lesson, held, hook, at, out unused);
        }

        internal bool ReserveInput(SkillsBrain brain, SkillsRun run, double now, bool lesson, bool held, string hook,
            double[] at, out Func<double, bool> current)
        {
            current = null;
            lock (gate)
            {
                ReturnCue cue = null;
                if (run != null && run.RoutePick != null &&
                    (held || hook == "hands.hold" || hook == "hands.mousehold" || Computer.HerOwnActing ||
                    !returns.TryGetValue(brain, out cue) || !cue.Routes.Current(run.RoutePick) ||
                    !(now >= cue.Last && now - cue.Last <= SkillsEyes.StaleAfter))) return false;
                bool click = lesson && hook == "hands.click";
                Attempt a;
                if (click && (!attempts.TryGetValue(brain, out a) || !Matches(a, run, at))) return false;
                if (!Begin(brain, now, lesson)) return false;
                if (click)
                {
                    a = attempts[brain];
                    a.Click = true;
                    // Check the reserved observation again inside the input gate.
                    // Never take a lesson or capture lock from the Windows sender.
                    SkillsClickView view = a.View;
                    double captured = a.Last;
                    object ticket = new object();
                    sendingClick = ticket;
                    current = time => sendingClick == ticket && time >= captured && time - captured <= SkillsEyes.StaleAfter &&
                        (view == null || !view.Changed);
                }
                sendingRoute = cue == null ? null : cue.Routes;
                return true;
            }
        }

        // Reserve across the hand call without holding a lock during OS input. Even an
        // ordinary blueprint can change what another graph sees in this same window.
        internal bool Begin(SkillsBrain brain, double now, bool lesson = true)
        {
            lock (gate)
            {
                if (closed || sending != null || !(now >= 0) || double.IsInfinity(now)) return false;
                Attempt a;
                if (attempts.TryGetValue(brain, out a))
                {
                    if (a.Pending && now - a.At > 6) End(a, '?', now, true);
                    if (a.Pending || !a.Qualified || (a.NeedsTarget && heldClicks.Contains(a.ClickKey)) || now < a.Last || now - a.Last > SkillsEyes.StaleAfter) return false;
                    a.Start = a.Frame;
                    a.Qualified = false;
                    a.Ready = 0;
                }
                else if (lesson) return false;
                if (returns.Count != 0) prerequisiteVersion++;
                recentReturn = null;
                sendingRoute = null;
                sending = brain;
                return true;
            }
        }

        // A later action breaks attribution. Never let one result teach two lessons,
        // or give the last one credit by default. Drop queued pre-action frames too.
        private bool BreakEvidence(double now, bool competing = false)
        {
            after = Math.Max(after, now);
            foreach (OutputCue output in outputs.Values)
            {
                output.Cycle = null;
                if (!competing) output.Reset(now);
                else output.Matches = 0;
            }
            bool overlap = false;
            foreach (Attempt a in attempts.Values)
            {
                a.Qualified = false;
                a.Target = null;
                a.Ready = 0;
                if (!a.Pending) continue;
                if (now - a.At <= 6) overlap = true;
                End(a, '?', now, competing);
            }
            return overlap;
        }

        private void InterruptGesture()
        {
            sendingClick = null;
            // Focus can change between reservation and the OS receipt. Neither
            // a late receipt nor a clear screen can safely authorise a repeat.
            Attempt a;
            if (sending != null && attempts.TryGetValue(sending, out a) && a.Click)
            {
                heldClicks.Add(a.ClickKey);
                a.Click = false;
            }
            if (sendingRoute != null) sendingRoute.UncertainDispatch();
            sendingRoute = null;
            sending = null;
        }

        internal void Interrupt(double now)
        {
            lock (gate)
            {
                if (closed) return;
                if (returns.Count != 0) prerequisiteVersion++;
                recentReturn = null;
                InterruptGesture();
                foreach (Attempt attempt in attempts.Values) attempt.ResetPattern();
                foreach (ReturnCue cue in returns.Values)
                {
                    cue.Routes.Disturb();
                    cue.Absent = cue.Missing = false;
                    cue.Matches = cue.Misses = 0;
                    cue.Attempt = cue.Previous = null;
                    cue.Last = Math.Max(cue.Last, now);
                }
                BreakEvidence(now);
            }
        }

        internal void Dispatch(SkillsBrain brain, bool issued, double now, bool held = false, string action = null)
        {
            lock (gate)
            {
                if (closed || sending != brain) return;
                sendingClick = null;
                sending = null;
                SkillsRoutes chosen = sendingRoute;
                sendingRoute = null;
                if (!issued)
                {
                    Attempt refused;
                    if (attempts.TryGetValue(brain, out refused))
                    {
                        refused.Click = false;
                        // No result to count. A later attempt may follow a
                        // changed precondition, so end this comparison only.
                        refused.ResetPattern();
                    }
                    return;
                }
                // A fresh result must still be visible after any later input.
                ReturnCue watching;
                returns.TryGetValue(brain, out watching);
                foreach (ReturnCue cue in returns.Values)
                {
                    if (cue.Routes != chosen) cue.Routes.Disturb();
                    cue.Matches = 0;
                    cue.Missing = false;
                    cue.Attempt = null;
                    if (cue.Previous != action || held || cue != watching)
                    {
                        cue.Previous = null;
                        cue.Misses = 0;
                    }
                }
                foreach (Attempt other in attempts.Values)
                {
                    other.ChangedResult = false;
                    if (other.Brain != brain || held || string.IsNullOrEmpty(action) ||
                        !string.Equals(other.Action, action, StringComparison.Ordinal))
                        other.ResetPattern();
                }
                bool overlap = BreakEvidence(now, true);
                foreach (var item in outputs)
                    if (held || overlap || item.Key != brain) item.Value.Reset(now);
                if (chosen != null)
                {
                    chosen.Issued(action, now);
                    if (held || overlap || string.IsNullOrEmpty(action)) chosen.Disturb();
                }
                if (!held && !overlap && !string.IsNullOrEmpty(action) && watching != null && watching.Absent)
                {
                    watching.Attempt = action;
                    watching.SentAt = now;
                }
                Attempt a;
                if (!attempts.TryGetValue(brain, out a)) return;
                a.At = now;
                a.Action = string.IsNullOrEmpty(action) ? "Unknown" : action;
                a.Pending = a.WaitForChange = true;
                a.Consecutive = a.Result = 0;
                if (overlap || held) End(a, '?', now, true);
            }
        }

        internal string[] Finish(double now)
        {
            string[] pending;
            lock (gate)
            {
                if (closed) return new string[0];
                sendingClick = null;
                recentReturn = null;
                closed = true;
                foreach (Attempt a in attempts.Values) if (a.Pending) End(a, '?', now);
                pending = changes.ConvertAll(item => item.Row).ToArray();
            }
            if (path == null || pending.Length == 0 && (number == 0 || attachedLessons.Count == 0)) return pending;
            lock (files)
            {
                try
                {
                    List<string> rows;
                    string stamp;
                    if (pending.Length == 0)
                    {
                        // A run with no input can still expose the evidence that
                        // affected its threshold. Never create or normalise a log here.
                        stamp = Stamp(path);
                        if (stamp == null) return pending;
                        rows = new List<string>(File.ReadAllLines(path));
                        if (rows.Count == 0 || rows.Count > Most || rows.Exists(r => !Record.IsMatch(r)) ||
                            stamp != Stamp(path)) return pending;
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        rows = Read();
                        foreach (string row in pending) SkillsData.Keep(rows, row, Most);
                        stamp = Write(path, rows);
                    }
                    if (number > 0 && number == latest && privacy == SkillsExamples.Generation &&
                        profile == SkillsPaths.Data && SkillsExamples.Private)
                    {
                        last = new Session { Profile = profile, Game = game, Path = path, Stamp = stamp,
                            Number = number, Privacy = privacy, Rows = rows, Proofs = new List<Proof>(changes),
                            Context = scope, Attached = attachedLessons };
                        foreach (Proof proof in changes)
                            if (!last.Revisions.ContainsKey(proof.Lesson)) last.Revisions.Add(proof.Lesson, proof.Number);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return pending;
        }
    }
}
