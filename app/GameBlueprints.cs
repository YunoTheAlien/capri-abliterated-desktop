using System;
using System.Collections.Generic;
using System.Drawing;
using DesktopNeon.Choices;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using FieldsMap = System.Collections.Generic.Dictionary<string, object>;
using FormsPanel = System.Windows.Forms.Panel;

namespace DesktopNeon
{
    // Private reference data only. The game catalogue and model tools never open
    // this store. Loading a card cannot run a graph or grant an input permission.
    internal sealed class SiteLessons
    {
        internal const string Context = "Apps and sites";
        internal static bool Private { get { return !Brain.OnAir && !StreamSafe.On && !Computer.Streaming && !LearnFromMe.Running; } }
        internal static volatile int Revision;
        private static long feedbackClock;
        private static volatile Dictionary<string, long> cleared = new Dictionary<string, long>();
        private static readonly HashSet<string> held = new HashSet<string>();
        // Keep one example in memory for review. Lookup requires a saved and enabled card.
        private static readonly object draftGate = new object();
        private static Entry draft;
        private static string draftProfile;
        private static DateTime draftAt;
        private static StepOffer draftObservation, draftReview, draftOrigin;

        // Carry the original session across a pause, a delayed result and its review.
        // This identity cannot grant access or supply a target.
        internal sealed class ReviewSession
        {
            // Local ordering only. A resumed attempt keeps its original place.
            internal readonly long Started = System.Threading.Interlocked.Increment(ref feedbackClock);
            private readonly int generation = SkillsExamples.Generation;
            private readonly string profile = SkillsPaths.Data;
            private readonly object permissions = Security.PermissionRevision;

            internal bool Current
            {
                get { return Private && !string.IsNullOrEmpty(profile) && profile == SkillsPaths.Data &&
                    permissions == Security.PermissionRevision && generation == SkillsExamples.Generation; }
            }
        }

        internal enum Assistance { None, Helped, Together, UserFinished }

        // Progress belongs to one local command. Require a new request to retry and never replay an uncertain click.
        internal sealed class Progress
        {
            internal readonly ReviewSession Session;
            internal Progress() : this(new ReviewSession()) { }
            internal Progress(ReviewSession session)
            {
                if (session == null) throw new ArgumentNullException("session");
                Session = session;
            }

            internal Entry Card;
            internal int Verified, Generation;
            internal IntPtr Window;
            internal string Tab;
            internal bool Issued, Reported, Asked, ChoosingStep, ClarifyingReport, ClarifyingResult, Appending, Disputed;
            internal long ElapsedMs;
            internal long[] StepMs;
            internal object Receipt, PartialId, Predecessor;
            internal int HelpTurn = -1;
            internal bool HelpShown;
            internal SeedPlan Plan;
            internal string PartialKey;
            internal Job.ControlProof Proof;
            internal DateTime At;

            // A continuation is private to this short-lived progress record.
            // Keep only an equality check. No address goes into the card.
            private string pageNonce, pageMark;

            internal ItemScope ItemRestriction()
            {
                return new ItemScope(this, pageNonce, pageMark);
            }

            internal void RememberPage(string address)
            {
                if (string.IsNullOrEmpty(Tab) || string.IsNullOrEmpty(address)) return;
                pageNonce = Guid.NewGuid().ToString("N");
                pageMark = Mark(pageNonce, address);
            }

            internal bool SameResultPage(IntPtr window, string tab, string address)
            {
                return Window != IntPtr.Zero && Window == window && !string.IsNullOrEmpty(Tab) && Tab == tab &&
                    pageMark != null && !string.IsNullOrEmpty(address) && pageMark == Mark(pageNonce, address);
            }

            internal bool Fresh(DateTime now)
            {
                if (!Session.Current || Generation != Revision || now < At || now - At > Hands.PushWindow) return false;
                var cutoffs = cleared;
                long cutoff;
                return (Card == null || cutoffs.Count == 0 ||
                    !cutoffs.TryGetValue(TrialKey(SkillsPaths.Data, Card), out cutoff) || Session.Started > cutoff)
                    && Generation == Revision && Session.Current;
            }

            internal bool Current(Entry card, DateTime now)
            {
                return Fresh(now) && card != null && card.Enabled && Card != null && Card.Graph() == card.Graph();
            }

            internal bool CanContinue(Entry card, DateTime now)
            {
                lock (gate)
                    return Plan != null && !Issued && Window != IntPtr.Zero && Verified > 0 && Current(card, now) &&
                        Verified < card.Transitions().Length && Plan.Waiting(PartialId, Verified + 1) &&
                        PartialKey == TrialKey(SkillsPaths.Data, card) && Latest(SkillsPaths.Data, now);
            }

            // The saved card can be unchanged while a newer attempt has
            // already superseded this partial result.
            internal bool Latest(string profile, DateTime now)
            {
                lock (gate)
                {
                    Trial trial;
                    return PartialId != null && Fresh(now) && profile == SkillsPaths.Data &&
                        PartialKey != null && trials.TryGetValue(PartialKey, out trial) && trial.PartialId == PartialId &&
                        trial.Verified == Verified && !trial.Attempted;
                }
            }

            internal SeedPlan Take(Entry card, DateTime now)
            {
                lock (gate)
                    return CanContinue(card, now) && Plan.Resume(PartialId, Verified + 1) ? Plan : null;
            }
        }

        // Session evidence belongs to this exact saved graph and profile.
        // The shared history only sees numeric choices. A UI transition is a
        // delivery. Only an explicit local verdict can validate its usefulness.
        internal enum CardResult { None, VerifiedSteps, UserConfirmed, UserFlagged, WrongItem, MissingStep }

        private sealed class Trial
        {
            internal readonly SeedScope Scope;
            internal SeedReplay History;
            internal object Latest, Rejected, PartialId, Judged;
            internal long Started;
            internal object Feedback = new object();
            internal int Verified, Total;
            internal bool Attempted;
            internal bool AskedBefore;
            internal CardResult Result;
            internal bool Missing { get { return Result == CardResult.MissingStep; } }
            internal bool Flagged { get { return Missing || Result == CardResult.UserFlagged; } }

            // Only this delivery owns the item verdict. A new request replaces
            // it. Compare complete runs of the same graph after a positive reply.
            internal bool ItemMiss { get { return Result == CardResult.WrongItem; } }
            internal bool Accepted { get { return Result == CardResult.UserConfirmed; } }
            internal Assistance Help;
            internal string HelpNote { get { return Help == Assistance.Helped ? "You helped with this run. " : ""; } }

            internal void FinishWithHelp(Progress run, Assistance who)
            {
                Help = who;
                Judged = run.Receipt ?? PartialId;
                Latest = PartialId = null;
                Feedback = new object();
                Delays.Observe(0);
                Result = CardResult.None;
                Measured = new SeedEvaluation.RunTime();
                Steps = null;
                Duration = 0;
            }

            internal long Duration, LastConfirmed, PreviousConfirmed;
            internal long[] Steps, LastSteps;
            internal SeedEvaluation.RunTime Baseline, Measured;
            internal bool Resumed;
            internal SeedEvaluation.OutcomeRun Delays;
            internal long Increase;

            internal void Confirm()
            {
                Result = CardResult.UserConfirmed;
                Measured = SeedEvaluation.RunTime.Measure(Accepted, Resumed, Verified, Duration, Steps);
                PreviousConfirmed = LastConfirmed;
                if (Duration <= 0)
                {
                    Delays.Observe(0);
                    return;
                }
                int step = SeedEvaluation.LargestIncrease(LastConfirmed, Duration, LastSteps, Steps);
                Delays.Observe(step);
                Increase = step == 0 ? 0 : Steps[step - 1] - LastSteps[step - 1];
                LastConfirmed = Duration;
                LastSteps = Steps;
            }

            private string CompareVersion()
            {
                int steps;
                long elapsed;
                if (!Measured.Compare(Baseline, out steps, out elapsed)) return "";
                string actions = steps == 0 ? "the same number of steps" :
                    Math.Abs(steps) + (steps < 0 ? " fewer" : " more") + (Math.Abs(steps) == 1 ? " step" : " steps");
                string time = elapsed == 0 ? "the same time" :
                    Math.Abs(elapsed) + (elapsed > 0 ? " ms longer" : " ms less");
                return " Compared with the previous version's confirmed run, this run used " + actions + " and took " + time + ".";
            }

            internal string Summary(bool pace = false, bool review = false)
            {
                if (Missing) return "You reported a missing step. Review the sequence before using it again.";
                if (Flagged) return "You flagged a step. Review and save the card before using it again.";
                if (PartialId != null)
                {
                    string count = HelpNote + "I verified " + Verified + " of " + Total + " steps. ";
                    if (Attempted) return count + "Step " + (Verified + 1) + " is unconfirmed. Check what changed before trying again.";
                    return count + "I stopped before step " + (Verified + 1) + ". Check the control on screen.";
                }
                if (ItemMiss) return "The steps ran but the last item was wrong. Check the target next time.";
                if (Help == Assistance.UserFinished) return "You finished the task yourself. I left this run out of speed comparisons.";
                if (Help == Assistance.Together) return "We finished the task together. I left this run out of speed comparisons.";
                if (!Accepted) return HelpNote + "I verified the steps. The intended result is still unconfirmed.";
                string note = "You confirmed the last run.";
                if (Duration <= 0) return pace ? note + " I couldn't time the whole task." : note;
                note += " Steps took " + Duration + " ms.";
                string comparison = pace || review ? CompareVersion() : "";
                if (PreviousConfirmed <= 0)
                    return pace && comparison.Length == 0 ? note + " I need another confirmed full run to compare." : note + comparison;
                long difference = Duration - PreviousConfirmed;
                note += " Previous confirmed run took " + PreviousConfirmed + " ms.";
                note += difference == 0 ? " Same time." : " That's " + Math.Abs(difference) +
                    (difference < 0 ? " ms faster." : " ms slower.");
                if (Delays.Latest > 0)
                {
                    note += " Step " + Delays.Latest + " slowed the most, by " + Increase + " ms.";
                    if (Delays.Matching >= 2)
                        note += " Review step " + Delays.Latest + " first. It has slowed the most " +
                            Delays.Matching + " times in a row.";
                }
                return note + comparison;
            }

            internal Trial(int id)
            {
                Scope = new SeedScope { Source = 94, Actor = 1, Recipient = 1, World = 1, Branch = id,
                    Goal = 167, Effect = 1, Meanings = 1, Revision = id, Generation = 1 };
            }

            // Only a completed control sequence enters the shared replay. A
            // person's verdict belongs to the card and cannot train the chooser.
            internal bool ObserveDelivery(long attempt, DateTime now)
            {
                var current = new SeedReplay(Scope);
                if (!current.Record(new SeedDecision {
                    Scope = Scope, Occurrence = attempt, ObservedAt = now.Ticks,
                    Action = 1, Expected = 1, Observed = 2,
                    Origin = Origin.Witnessed, Responsible = Scope.Actor, Outcome = SeedOutcome.Delivered,
                    Options = new[] { new Idea(1, 1, 1) }
                }, Scope, true)) return false;
                History = current;
                Result = CardResult.VerifiedSteps;
                return true;
            }
        }

        private static readonly Dictionary<string, Trial> trials = new Dictionary<string, Trial>();
        private static int trialId;
        private static string TrialKey(string profile, Entry card)
        {
            using (var digest = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(digest.ComputeHash(System.Text.Encoding.UTF8.GetBytes(profile + "\n" + card.Graph())));
        }

#if CHECKS
        internal static SeedDecision[] EvidenceForCheck(Entry card, string profile)
        {
            lock (gate)
            {
                Trial trial;
                if (!Private || profile != SkillsPaths.Data || !trials.TryGetValue(TrialKey(profile, card), out trial) || trial.History == null)
                    return new SeedDecision[0];
                return trial.History.Inspect(trial.Scope, true);
            }
        }
#endif

        internal static bool NeedsReview(Entry card, string profile)
        {
            if (!Private || profile != SkillsPaths.Data || card == null) return true;
            lock (gate)
            {
                Trial trial;
                string key = TrialKey(profile, card);
                return held.Contains(key) || trials.TryGetValue(key, out trial) && trial.Flagged;
            }
        }

        internal Entry ForReview(string name, out string note)
        {
            note = "";
            lock (gate)
            {
                if (!Private || Profile != SkillsPaths.Data) return null;
                try { if (Read() != baseline) return null; }
                catch (Exception) { return null; }
                var current = Named(name);
                if (current == null || !Private || Profile != SkillsPaths.Data) return null;
                note = ReviewNote(current, Profile);
                return current;
            }
        }

        internal static string ReviewNote(Entry card, string profile)
        {
            if (!Private || profile != SkillsPaths.Data || card == null) return "";
            lock (gate)
            {
                Trial trial;
                string key = TrialKey(profile, card);
                if (held.Contains(key)) return "Feedback cleared. Review and save the steps before using this card.";
                if (!trials.TryGetValue(key, out trial)) return "";
                return trial.Summary(review: true);
            }
        }

        // A read-only reference for the next private reply. It cannot be
        // passed to the correction, continuation or verdict methods. The
        // original clock applies and no window, tab or timing is copied.
        internal sealed class Finished
        {
            private readonly int generation;
            private readonly DateTime at;
            private readonly string destination, action;
            private readonly object receipt;

            private readonly ReviewSession session;

            internal Finished(Progress run)
            {
                session = run.Session;
                generation = run.Generation;
                at = run.At;
                destination = run.Card.Destination;
                action = run.Card.Action;
                // A personal completion can close a pause without creating
                // a delivery receipt. Current still requires that exact verdict.
                receipt = run.Receipt ?? run.PartialId;
            }

            // Called under gate. Reopen the card on each use, including
            // just before a separate explicit selection would send input.
            private Trial Current(string profile, DateTime now)
            {
                if (receipt == null || !session.Current || profile != SkillsPaths.Data || generation != Revision ||
                    now < at || now - at > Hands.PushWindow) return null;
                var card = EnabledCard(destination, action);
                Trial trial;
                if (card == null || !card.Enabled || !trials.TryGetValue(TrialKey(profile, card), out trial) ||
                    trial.Judged != receipt || generation != Revision || profile != SkillsPaths.Data || !session.Current)
                    return null;
                return trial;
            }

            internal bool WrongTarget(string profile, DateTime now)
            {
                lock (gate)
                {
                    Trial trial = Current(profile, now);
                    return trial != null && trial.ItemMiss;
                }
            }

            internal string Read(string profile, DateTime now, bool pace)
            {
                lock (gate)
                {
                    Trial trial = Current(profile, now);
                    return trial == null ? null : trial.Summary(pace);
                }
            }
        }

        // A correction can only narrow a fresh request. It has no control
        // label, input, original page address or procedure to replay.
        internal sealed class ItemScope
        {
            private readonly Finished eventResult;
            private readonly IntPtr window;
            private readonly string tab, nonce, mark;

            internal ItemScope(Progress run, string nonce, string mark)
            {
                eventResult = new Finished(run);
                window = run.Window;
                tab = run.Tab;
                this.nonce = nonce;
                this.mark = mark;
            }

            internal bool Current(string profile, DateTime now)
            {
                return window != IntPtr.Zero && eventResult.WrongTarget(profile, now);
            }

            internal bool Matches(string profile, DateTime now, IntPtr front, bool web, string activeTab, string address)
            {
                if (window != front || !Current(profile, now)) return false;
                if (!web) return tab == null && activeTab == null && address == null && mark == null;
                return !string.IsNullOrEmpty(tab) && tab == activeTab && nonce != null && mark != null &&
                    !string.IsNullOrEmpty(address) && mark == Mark(nonce, address);
            }
        }

        // Only an actual delivery gets a receipt. A held step supersedes
        // the previous run in Review without judging it or teaching a failure.
        // Callers hold the library gate.
        private static Trial ForRun(Progress progress, string profile, DateTime now)
        {
            if (!Private || profile != SkillsPaths.Data || progress == null || progress.Card == null ||
                progress.Window == IntPtr.Zero || progress.Reported || progress.Receipt != null || progress.PartialId != null)
                return null;
            Entry card = progress.Card;
            if (!progress.Current(EnabledCard(card.Destination, card.Action), now)) return null;
            string key = TrialKey(profile, card);
            Trial trial;
            if (held.Contains(key)) return null;
            if (!trials.TryGetValue(key, out trial))
            {
                if (progress.Predecessor != null || trials.Count >= 256) return null;
                trials.Add(key, trial = new Trial(++trialId));
                Prior old;
                if (previous.TryGetValue(key, out old)) trial.Baseline = old.Measured;
            }
            // A late first result cannot displace a newer run. A continuation
            // needs both the original task and the exact pause that it claimed.
            if (progress.Predecessor == null ? progress.Session.Started <= trial.Started :
                progress.Session.Started != trial.Started || progress.Predecessor != trial.PartialId) return null;
            return !trial.Flagged ? trial : null;
        }

        internal static void Incomplete(Progress progress, string profile, DateTime now)
        {
            if (progress == null || progress.Card == null || progress.Verified < 0) return;
            int total = progress.Card.Transitions().Length;
            if (progress.Verified >= total) return;
            lock (gate)
            {
                var trial = ForRun(progress, profile, now);
                if (trial == null) return;
                object checkpoint = new object();
                if (!progress.Issued && progress.Verified > 0 && progress.Plan != null &&
                    (progress.Plan.Next != progress.Verified + 1 || !progress.Plan.Pause(out checkpoint))) return;
                trial.Feedback = new object();
                if (progress.Predecessor == null) trial.Help = Assistance.None;
                trial.Latest = trial.Judged = null;
                trial.Delays.Observe(0);
                trial.History = null;
                trial.Result = CardResult.None;
                progress.PartialKey = TrialKey(profile, progress.Card);
                trial.Started = progress.Session.Started;
                trial.PartialId = progress.PartialId = checkpoint;
                trial.Verified = progress.Verified;
                trial.Total = total;
                trial.Attempted = progress.Issued;
            }
        }

        internal static string Recap(Progress progress, string profile, DateTime now)
        {
            lock (gate)
            {
                if (progress == null || progress.Card == null || !Private || profile != SkillsPaths.Data) return null;
                Trial trial;
                if (progress.PartialId == null)
                {
                    trial = Pending(progress, profile, now);
                    if (trial == null) return null;
                    string count = progress.Verified == 1 ? "the step" : progress.Verified == 2 ? "both steps" :
                        "all " + progress.Verified + " steps";
                    return trial.HelpNote + "I verified " + count + ". The goal is still unconfirmed.";
                }
                var card = progress.Card;
                if (!progress.Current(EnabledCard(card.Destination, card.Action), now) ||
                    !trials.TryGetValue(TrialKey(profile, card), out trial) || trial.PartialId != progress.PartialId) return null;
                return trial.Summary();
            }
        }

        internal static bool Delivered(Progress progress, string profile, DateTime now)
        {
            if (progress == null || progress.Card == null || !progress.Issued ||
                progress.Verified != progress.Card.Transitions().Length ||
                progress.Plan != null && !progress.Plan.Done) return false;
            lock (gate)
            {
                var trial = ForRun(progress, profile, now);
                if (trial == null) return false;
                if (!trial.ObserveDelivery(progress.Session.Started, now)) return false;
                bool first = !trial.AskedBefore;
                trial.AskedBefore = true;
                // A delivery still awaiting a verdict separates two comparisons.
                if (trial.Latest != null) trial.Delays.Observe(0);
                trial.Feedback = new object();
                if (progress.Predecessor == null) trial.Help = Assistance.None;
                trial.PartialId = trial.Judged = null;
                trial.Started = progress.Session.Started;
                trial.Latest = progress.Receipt = new object();
                trial.Verified = progress.Verified;
                trial.Resumed = progress.Predecessor != null;
                trial.Duration = progress.ElapsedMs;
                trial.Steps = progress.StepMs != null && progress.StepMs.Length == progress.Verified
                    ? (long[])progress.StepMs.Clone() : null;
                progress.Reported = true;
                return progress.Asked = first;
            }
        }

        // Check the same receipt before asking about a clue and before
        // recording a verdict. Both callers hold the library gate.
        private static Trial Pending(Progress progress, string profile, DateTime now)
        {
            if (!Private || profile != SkillsPaths.Data || progress == null || !progress.Reported ||
                progress.Card == null || !progress.Current(EnabledCard(progress.Card.Destination, progress.Card.Action), now)) return null;
            Trial trial;
            return trials.TryGetValue(TrialKey(profile, progress.Card), out trial) &&
                trial.Latest != null && trial.Latest == progress.Receipt && trial.History != null &&
                trial.History.Matches(trial.Scope, progress.Session.Started) ? trial : null;
        }

        // Human help belongs to one attempt. Neither a pause nor a report
        // of completion establishes an independently successful procedure.
        internal static bool ReportHelp(Progress run, string profile, DateTime now, Assistance who)
        {
            lock (gate)
            {
                if (who == Assistance.None || run == null || run.Card == null || run.Appending ||
                    !Private || profile != SkillsPaths.Data) return false;
                Trial trial;
                if (run.PartialId == null)
                {
                    trial = Pending(run, profile, now);
                    if (trial == null) return false;
                }
                else
                {
                    var card = EnabledCard(run.Card.Destination, run.Card.Action);
                    if (!run.Current(card, now) || run.PartialKey != TrialKey(profile, card) ||
                        !trials.TryGetValue(run.PartialKey, out trial) || trial.PartialId != run.PartialId ||
                        trial.Started != run.Session.Started || trial.Attempted != run.Issued ||
                        trial.Verified != run.Verified || !run.Issued && run.Verified > 0 && !run.CanContinue(card, now))
                        return false;
                }
                if (who == Assistance.Helped)
                {
                    trial.Feedback = new object();
                    trial.Help = who;
                }
                else trial.FinishWithHelp(run, who);
                return true;
            }
        }

        internal static bool AwaitingVerdict(Progress progress, string profile, DateTime now)
        {
            lock (gate) return Pending(progress, profile, now) != null;
        }

        // An unwanted item is feedback about one event. It cannot lower the
        // procedure's score, pause it or supply a prefix for a correction.
        internal static bool WrongItem(Progress progress, string profile, DateTime now)
        {
            lock (gate)
            {
                Trial trial = Pending(progress, profile, now);
                if (trial == null) return false;
                trial.Latest = null;
                trial.Feedback = new object();
                trial.Result = CardResult.WrongItem;
                trial.Judged = progress.Receipt;
                trial.Delays.Observe(0);
                return true;
            }
        }

        internal static bool Verdict(Progress progress, string profile, DateTime now, bool accepted)
        {
            lock (gate)
            {
                Trial trial = Pending(progress, profile, now);
                if (trial == null) return false;
                if (accepted && trial.Help == Assistance.Helped)
                {
                    trial.FinishWithHelp(progress, Assistance.Together);
                    return true;
                }
                trial.Latest = null;
                trial.Feedback = new object();
                if (!accepted)
                {
                    trial.Result = CardResult.UserFlagged;
                    trial.Rejected = progress.Receipt;
                }
                else
                {
                    trial.Confirm();
                    trial.Judged = progress.Receipt;
                }
                return true;
            }
        }

        // A missing step may be reported immediately or after a refusal. Use only the rejected run's verified prefix.
        internal static bool MissingStep(Progress run, string profile, DateTime now)
        {
            lock (gate)
            {
                if (run == null || run.Disputed || run.Receipt == null || run.Card == null || !Private || profile != SkillsPaths.Data ||
                    !run.Current(EnabledCard(run.Card.Destination, run.Card.Action), now)) return false;
                Trial trial;
                if (!trials.TryGetValue(TrialKey(profile, run.Card), out trial) || trial.Missing) return false;
                if (trial.Rejected != run.Receipt && !Verdict(run, profile, now, false)) return false;
                trial.Feedback = new object();
                trial.Result = CardResult.MissingStep;
                return true;
            }
        }

        private static bool CanAppend(Progress run, Entry item, int count)
        {
            if (!run.Appending || run.Window == IntPtr.Zero || run.Verified != count ||
                run.Receipt == null || count >= MaxSteps) return false;
            lock (gate)
            {
                Trial trial;
                return trials.TryGetValue(TrialKey(SkillsPaths.Data, item), out trial) &&
                    trial.Missing && trial.Rejected == run.Receipt;
            }
        }

        // A paused card can be checked. Its saved name distinguishes it from cards with the same action.
        internal static Entry ForCheck(string profile, string destination, string name)
        {
            if (!Private || profile != SkillsPaths.Data) return null;
            try
            {
                var book = new SiteLessons(profile);
                var card = book.Resolve(destination, name);
                return card != null && !card.IsSearch ? card : null;
            }
            catch (Exception) { return null; }
        }

        internal Entry Resolve(string destination, string name)
        {
            var exact = items.Find(c => c.Destination == destination && Same(c.Name, name));
            var matches = items.FindAll(c => c.Destination == destination && Same(c.Action, name));
            if (exact != null && matches.Exists(c => !Same(c.Name, exact.Name))) return null;
            if (exact != null) return exact;
            return matches.Count == 1 ? matches[0] : null;
        }

        internal static Target FirstControl(Entry card, Sight view)
        {
            if (card == null || view == null || view.Window == IntPtr.Zero || view.Problem != null ||
                !Job.ControlProof.Unique(view, card.Label, card.Evidence) || Job.VisibleLabels(view, card.Evidence) != 0) return null;
            return view.Targets.Find(t => Job.EligibleControl(view, t, card.Label, card.Evidence) && Job.ControlProof.Ready(t, card.Evidence) &&
                (Job.ControlProof.Before(card.Evidence) == null || Job.ControlProof.ClearCenter(view, t)));
        }

        internal static string ExpectedChange(Entry card)
        {
            switch (Job.ControlProof.State(card.Evidence))
            {
                case "[checkbox checked]": return "I'd expect the box to become checked.";
                case "[checkbox unchecked]": return "I'd expect the check mark to disappear.";
                case "[button on]": return "I'd expect the toggle to turn on.";
                case "[button off]": return "I'd expect the toggle to turn off.";
                case "[item selected]": return "I'd expect that item to become selected.";
                default: return "I'd expect the button label to change.";
            }
        }

        internal static bool Ready(Entry card, Sight before, Sight after)
        {
            return ReadyIn(card, before, after, null);
        }

        internal static bool ReadyIn(Entry card, Sight before, Sight after, Rectangle? area)
        {
            Target left = FirstControl(card, before), right = FirstControl(card, after);
            if (left == null || right == null) return false;
            if (Job.ControlProof.Nested(card.Evidence))
            {
                var proof = Job.ControlProof.Start(left, card.Evidence, before);
                if (proof == null || !proof.SamePeer(after, right) ||
                    area.HasValue && (!proof.Within(area.Value) || !proof.PeerVisible(after.Window, Computer.ControlAt))) return false;
            }
            return before.Window == after.Window && before.Title == after.Title &&
                before.Program == after.Program && before.Bounds == after.Bounds && left.Id == right.Id &&
                left.Role == right.Role && left.Box == right.Box && left.Name == right.Name &&
                Job.ControlProof.SameGroup(left, right, card.Evidence);
        }

        // A stopped job can supply a place for one demonstration. Keep
        // only a salted comparison key, never the job, URL, title or grants.
        internal sealed class StepOffer
        {
            private readonly int revision = Revision;
            private readonly ReviewSession session = new ReviewSession();
            private readonly string nonce = Guid.NewGuid().ToString("N");
            private string scope;

            // An unrelated card edit ends a screen check but need not discard a draft in the editor.
            internal bool SameSession { get { return session.Current; } }
            internal bool Current { get { return SameSession && revision == Revision; } }

            private string Key(Sight view, Websites.View page)
            {
                if (view == null || view.Window == IntPtr.Zero || string.IsNullOrEmpty(view.Program) ||
                    view.Problem != null || Websites.Browser(view.Program) != (page != null) ||
                    page != null && (page.Window != view.Window || string.IsNullOrEmpty(page.Tab) || string.IsNullOrEmpty(page.Address)))
                    return null;
                return Mark(nonce, view.Window + "|" + Voice.Quote(view.Program) + "|" + Voice.Quote(view.Title ?? "") +
                    (page == null ? "" : "|" + Voice.Quote(page.Tab) + "|" + Voice.Quote(page.Address)));
            }

            internal void Pin(Sight view, Websites.View observed, Websites.View current)
            {
                scope = observed == null ? (current == null ? Key(view, null) : null) :
                    observed.SamePage(current) ? Key(view, observed) : null;
            }
            internal bool Ready { get { return scope != null && Current; } }
            internal bool Matches(Sight view, Websites.View page) { return Ready && scope == Key(view, page); }
        }

        private static string Mark(string nonce, string text)
        {
            using (var digest = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(digest.ComputeHash(System.Text.Encoding.UTF8.GetBytes(nonce + text)));
        }

        // An example uses two requested readings. Retain no listener, recording, text fields or raw accessibility tree.
        internal sealed class ExampleRead
        {
            internal readonly string Action, Profile, Expected;
            internal readonly Progress Correction;
            internal readonly int Generation, Ticket;
            internal readonly DateTime At;
            internal readonly bool Finish, Prompted;
            internal StepOffer Origin;
            internal bool CheckOnly;
            private readonly StepOffer session;
            private StepOffer review;
            internal bool CheckingExample { get { return review != null; } }
            internal Sample Before;
            internal string Tab;
            internal string ExplainOn;

            internal ExampleRead(int ticket, DateTime now, string action, string destination, Progress correction)
            {
                Ticket = ticket;
                At = now;
                Action = action;
                Expected = destination;
                session = new StepOffer();
                Correction = correction;
                Profile = SkillsPaths.Data;
                Generation = Revision;
            }

            // Only the reply ticket advances. Keep the original deadline,
            // profile, observation and revision across a single clarification.
            internal ExampleRead(ExampleRead start, int ticket, bool finish)
            {
                Ticket = ticket;
                At = start.At;
                Profile = start.Profile;
                Generation = start.Generation;
                Expected = start.Expected;
                session = start.session;
                Correction = start.Correction;
                Action = start.Action;
                Origin = start.Origin;
                Before = start.Before;
                Tab = start.Tab;
                Finish = finish;
                Prompted = !finish;
            }

            // A check cannot consume the editable example or fall back
            // to a similarly named saved card if this proposal goes away.
            internal static ExampleRead Preview(int ticket, DateTime now)
            {
                lock (draftGate)
                {
                    if (draft == null || draftReview == null || !draftReview.Current) return null;
                    var request = new ExampleRead(ticket, now, draft.Action, draft.Destination, null) {
                        CheckOnly = true, review = draftReview, Origin = draftOrigin
                    };
                    return request.Current(now) ? request : null;
                }
            }

            internal Entry PreviewCard(string destination, DateTime now)
            {
                if (!CheckOnly || !Current(now)) return null;
                if (!CheckingExample) return ForCheck(Profile, destination, Action);
                lock (draftGate)
                    return Expected == destination && Current(now) ? draft.Copy() : null;
            }

            private bool Pending(DateTime now)
            {
                lock (draftGate)
                    return draft != null && review == draftReview && review.Current && Profile == draftProfile &&
                        now >= draftAt && now - draftAt <= TimeSpan.FromMinutes(10);
            }

            internal bool SameTab(string current)
            {
                return !string.IsNullOrEmpty(current) && (Tab == null || Tab == current) &&
                    (Correction == null || Correction.Tab == current);
            }

            internal bool Current(DateTime now)
            {
                return Private && !string.IsNullOrEmpty(Profile) && Profile == SkillsPaths.Data &&
                    Generation == Revision && now >= At && now - At <= Hands.PushWindow &&
                    (Origin == null || Origin.Ready) && (Correction == null || Correction.Fresh(now)) &&
                    session.Current && (!CheckingExample || Pending(now));
            }
        }

        internal sealed class Sample
        {
            private string id, role, control, context, initial, fullName, grouped;
            private Job.ControlProof startingProof, panelProof;
            private string panelCue;
            private bool uniqueBefore;
            private IntPtr window;
            private Rectangle box, bounds;
            private readonly HashSet<string> existing = new HashSet<string>();
            private readonly string nonce = Guid.NewGuid().ToString("N");

            private string Mark(string text)
            {
                return SiteLessons.Mark(nonce, text);
            }

            private string ContextKey(Sight view, string address)
            {
                return Mark(view.Program + "\n" + view.Title + "\n" + address);
            }

            internal static string Label(string label)
            {
                return Regex.Replace((label ?? "").Trim(), @"\s+\((?:[A-Za-z0-9]|F\d{1,2}|Space|Enter)\)$", "", RegexOptions.IgnoreCase);
            }

            private static string GroupChange(Target target)
            {
                if (string.IsNullOrEmpty(target.GroupId) || !Job.ControlProof.ValidGroup(target.GroupName)) return null;
                string next = target.State == "[item unselected]" ? "[item selected]" :
                    Job.ControlProof.Before(target.State);
                if (next == null) return null;
                string result = next + " in " + target.GroupName;
                return Job.ControlProof.Before(result) == target.State ? result : null;
            }

            private static bool Candidate(Sight view, Target target, string scoped = null)
            {
                if ((target.Role != "button" && target.Role != "item" && target.Role != "checkbox") || !ValidLabel(target.Name)) return false;
                string name = Label(target.Name);
                return ValidLabel(name) && Job.ControlProof.Unique(view, name, scoped) &&
                    Job.EligibleControl(view, target, name, target.State);
            }

            internal static Sample Pointed(Sight view, string address, Point at)
            {
                if (view == null || view.Problem != null || view.Window == IntPtr.Zero) return null;
                Target one = null;
                foreach (Target target in view.Targets)
                {
                    if ((target.Role != "button" && target.Role != "item" && target.Role != "checkbox") || !target.Box.Contains(at)) continue;
                    if (target.Role == "item" && target.State != "[item unselected]") continue;
                    if (one != null || !Candidate(view, target, GroupChange(target))) return null;
                    one = target;
                }
                if (one == null || one.State != null && !Job.ControlProof.ClearCenter(view, one)) return null;
                var start = new Sample { id = one.Id, role = one.Role, control = Label(one.Name), initial = one.State, fullName = one.Name,
                    window = view.Window, box = one.Box, bounds = view.Bounds };
                start.context = start.ContextKey(view, address);
                start.grouped = GroupChange(one);
                if (start.grouped != null)
                {
                    start.startingProof = Job.ControlProof.Start(one, start.grouped, view);
                    if (start.startingProof == null) return null;
                    start.panelCue = Job.ControlProof.PanelExample(view, one, start.grouped);
                    if (start.panelCue != null)
                        start.panelProof = Job.ControlProof.Start(one, start.panelCue, view);
                }
                start.uniqueBefore = Job.VisibleLabels(view, start.control) == 1;
                foreach (Target t in view.Targets)
                    if (!t.Secret && !t.Line && !string.IsNullOrEmpty(t.Name))
                        start.existing.Add(start.Mark(Label(t.Name).ToUpperInvariant()));
                if (start.initial != null) start.existing.Add(start.Mark(start.initial.ToUpperInvariant()));
                return start;
            }

            internal bool VisibleIn(Rectangle area)
            {
                Point middle = new Point(box.Left + box.Width / 2, box.Top + box.Height / 2);
                if (panelProof != null && (!panelProof.Within(area) || !panelProof.PeerVisible(window, Computer.ControlAt)))
                    panelProof = null;
                return area.Contains(box) && Computer.WindowAt(middle) == window &&
                    (initial == null || Computer.ControlAt(window, id, middle));
            }

            internal bool CanReadResult(Rectangle area)
            {
                // No action is being issued here. A grouped control can move
                // during the demonstration. Verify its new centre on both reads.
                return grouped == null ? VisibleIn(area) : area.Contains(box);
            }

            internal bool Matches(Sight view, string address)
            {
                return view != null && view.Problem == null && view.Window == window && view.Bounds == bounds &&
                    context == ContextKey(view, address);
            }

            // The same button must change in place. An unrelated new label
            // elsewhere on the page is never evidence for this action.
            private string Changed(Sight view, string address)
            {
                if (!Matches(view, address)) return null;
                Target single = null;
                foreach (Target t in view.Targets)
                    if (t.Id == id || t.Role == role && t.Box.Contains(new Point(box.Left + box.Width / 2, box.Top + box.Height / 2)))
                    {
                        if (single != null || t.Id != id || t.Role != role || t.Box != box || !Candidate(view, t)) return null;
                        single = t;
                    }
                if (single == null || initial != null && !Job.ControlProof.ClearCenter(view, single)) return null;
                if (single.Name == fullName && initial != null && Job.ControlProof.Before(single.State) == initial)
                    return single.State;
                return role == "button" && Job.VisibleLabels(view, control) == 0 ? Label(single.Name) : null;
            }

            internal Step Difference(Sight after, Sight fresh, string address)
            {
                return Compare(after, () => fresh, address, null, null);
            }

            internal Step Compare(Sight after, Func<Sight> readAgain, string address, Rectangle? area,
                Func<IntPtr, string, Point, bool> owns)
            {
                if (!Matches(after, address)) return null;
                string first, second;
                if (startingProof != null)
                {
                    var proof = startingProof.Snapshot();
                    string cueText = grouped;
                    int result = proof.Result(after);
                    if (result < 0 && panelProof != null)
                    {
                        // Only a demonstrated rebuild needs the longer result.
                        // Never change the meaning of an existing short card.
                        proof = panelProof.Snapshot();
                        result = proof.Result(after);
                        cueText = panelCue;
                    }
                    if (result == 1)
                    {
                        if (area.HasValue && (!proof.Within(area.Value) || !proof.Visible(after, owns))) return null;
                        Sight fresh = readAgain();
                        if (!Matches(fresh, address) || proof.Result(fresh) != 1 || area.HasValue && !proof.Visible(fresh, owns)) return null;
                        first = second = cueText;
                    }
                    else
                    {
                        // A unique button can instead be a legacy in-place label
                        // change. Never drop the group constraint on a state change.
                        if (!uniqueBefore || area.HasValue && !VisibleIn(area.Value)) return null;
                        first = Changed(after, address);
                        second = Changed(readAgain(), address);
                        if (area.HasValue && !VisibleIn(area.Value)) return null;
                        if (!ValidLabel(first) || !ValidLabel(second)) return null;
                    }
                }
                else
                {
                    first = Changed(after, address);
                    second = Changed(readAgain(), address);
                }
                if (first == null || second == null) return null;
                int count;
                string cue = Choices.SeedEvaluation.Distinguish(new[] { Mark(first.ToUpperInvariant()) },
                    new[] { new[] { Mark(second.ToUpperInvariant()) } }, new[] { existing }, out count);
                if (cue == null || count != 2) return null;
                return new Step { Label = control, Evidence = second, X = 34, Y = 34 };
            }
        }

        internal static bool Propose(ExampleRead request, string destination, Step step, DateTime now)
        {
            if (step == null || !request.Finish || !request.Current(now) ||
                request.Expected != null && request.Expected != destination) return false;
            Entry item = Build(destination, request.Action, new List<Step> { step }, request.Correction, now);
            if (item == null) return false;
            lock (draftGate)
            {
                var observation = new StepOffer();
                if (!request.Current(now) || !observation.Current) return false;
                draft = item;
                draftObservation = observation;
                draftReview = request.Before != null && request.Correction == null ? observation : null;
                draftOrigin = draftReview == null ? null : request.Origin;
                draftProfile = request.Profile;
                draftAt = now;
            }
            return true;
        }

        internal static bool Offer(string profile, string destination, string action, string text, DateTime now, Progress previous)
        {
            if (string.IsNullOrEmpty(profile) || profile != SkillsPaths.Data || !Private ||
                string.IsNullOrEmpty(text) || text.Length > 1100) return false;
            int revision = Revision;
            Entry item = ExampleOf(destination, action, text, previous, now);
            if (item == null) return false;
            lock (draftGate)
            {
                if (revision != Revision || !Private || profile != SkillsPaths.Data ||
                    previous != null && !previous.Fresh(now)) return false;
                draft = item;
                draftObservation = draftReview = draftOrigin = null;
                draftProfile = profile;
                draftAt = now;
            }
            return true;
        }

        private static Entry ExampleOf(string destination, string action, string text, Progress previous, DateTime now)
        {
            string[] parts = Regex.Split(text, @",?\s+then\s+(?=(?:from |(?:it|the (?:label|button)) changes from ))", RegexOptions.IgnoreCase);
            if (parts.Length > MaxSteps) return null;
            var steps = new List<Step>();
            for (int i = 0; i < parts.Length; i++)
            {
                var demo = Regex.Match(parts[i], @"^(?<subject>(?:it|the (?:label|button)) changes )?from (?<before>.{1,57}?) to (?<after>.{1,57})$", RegexOptions.IgnoreCase);
                if (!demo.Success || i == 0 && !demo.Groups["subject"].Success) return null;
                steps.Add(new Step { Label = demo.Groups["before"].Value, Evidence = demo.Groups["after"].Value,
                    X = 34 + 210 * (i % 3), Y = 34 + 160 * (i / 3) });
            }
            return Build(destination, action, steps, previous, now);
        }

        private static Entry Build(string destination, string action, List<Step> steps, Progress previous, DateTime now)
        {
            Entry item;
            if (previous == null)
            {
                item = new Entry { Name = "Control example", Destination = destination, Action = action, X = 34, Y = 34,
                    Label = steps[0].Label, Evidence = steps[0].Evidence };
                steps.RemoveAt(0);
                if (steps.Count > 0) item.More = steps.ToArray();
            }
            else
            {
                // Draft the stalled step separately. Keep the original chain until the user reviews and saves the correction.
                item = EnabledCard(destination, action);
                if (steps.Count != 1 || !previous.Current(item, now) || previous.Verified < 0) return null;
                int count = item.Transitions().Length;
                item.Replaces = item.Graph();
                item.Enabled = false;
                if (previous.Appending)
                {
                    if (!CanAppend(previous, item, count)) return null;
                    var more = new List<Step>(item.More ?? new Step[0]);
                    Step extra = steps[0];
                    // Keep the owner's layout, including manually moved nodes.
                    // A free grid cell always exists with fewer than eight steps.
                    for (int i = count; ; i++)
                    {
                        extra.X = 34 + (i % 3) * 210;
                        extra.Y = 34 + (i / 3) * 160;
                        if ((Math.Abs(item.X - extra.X) >= 200 || Math.Abs(item.Y - extra.Y) >= 150) &&
                            !more.Exists(s => Math.Abs(s.X - extra.X) < 200 && Math.Abs(s.Y - extra.Y) < 150)) break;
                    }
                    more.Add(extra);
                    item.More = more.ToArray();
                }
                else if (previous.Verified >= count) return null;
                else if (previous.Verified == 0) { item.Label = steps[0].Label; item.Evidence = steps[0].Evidence; }
                else
                {
                    Step edit = item.More[previous.Verified - 1];
                    edit.Label = steps[0].Label;
                    edit.Evidence = steps[0].Evidence;
                }
            }
            return item.Problem() == null ? item : null;
        }

        // Only a host and a query parameter name belong in a search
        // card. Never copy a page address, control identity or search term.
        internal static Entry SearchDraft(string destination, string key)
        {
            return new Entry { Name = "Site search", Action = "Search in tab", Destination = destination,
                Label = "Search", Evidence = "[query] " + key, X = 34, Y = 34 };
        }

        internal static bool OfferSearch(Entry item, DateTime now)
        {
            if (item == null || !item.IsSearch || item.Enabled || item.Problem() != null || !Private ||
                string.IsNullOrEmpty(SkillsPaths.Data)) return false;
            lock (draftGate)
            {
                if (!Private || draft != null && now >= draftAt && now - draftAt <= TimeSpan.FromMinutes(10) &&
                    (draftObservation == null || draftObservation.SameSession)) return false;
                draft = item.Copy();
                draftObservation = draftReview = draftOrigin = null;
                draftProfile = SkillsPaths.Data;
                draftAt = now;
                return true;
            }
        }

        internal static Entry SearchMethod(string destination, out bool exists)
        {
            exists = true;
            if (!Private) return null;
            try
            {
                var book = new SiteLessons(SkillsPaths.Data);
                if (!Private || book.Profile != SkillsPaths.Data) return null;
                var cards = book.items.FindAll(x => x.IsSearch && x.Destination == destination);
                exists = cards.Count != 0;
                var active = cards.FindAll(x => x.Enabled);
                return active.Count == 1 && !NeedsReview(active[0], book.Profile) ? active[0].Copy() : null;
            }
            catch (Exception) { return null; }
        }

        private static Entry TakeDraft(string profile, DateTime now)
        {
            lock (draftGate)
            {
                if (profile != draftProfile || profile != SkillsPaths.Data) return null;
                Entry item = draft;
                var observation = draftObservation;
                draft = null;
                draftObservation = draftReview = draftOrigin = null;
                return now >= draftAt && now - draftAt <= TimeSpan.FromMinutes(10) &&
                    Private && (observation == null || observation.SameSession) ? item : null;
            }
        }

        internal Entry Example() { return TakeDraft(Profile, SimTime.UtcNow); }
        internal const int MaxSteps = 8;
        internal sealed class Step
        {
            public Step() { }
            public string Label, Evidence;
            public int X, Y;
        }

        internal sealed class Entry
        {
            public Entry() { }
            public string Name, Destination, Action, Label, Evidence;
            public bool Enabled;
            public int X, Y;
            public Step[] More;
            internal string Replaces;
            internal bool IsSearch { get { return Evidence != null && Evidence.StartsWith("[query] ", StringComparison.Ordinal); } }
            internal string QueryKey { get { return IsSearch ? Evidence.Substring(8) : null; } }

            // Editor drafts and the session's previous version must not share
            // mutable steps with the live book or carry a replacement token.
            internal Entry Copy()
            {
                var copy = (Entry)MemberwiseClone();
                copy.Replaces = null;
                if (More != null)
                    copy.More = Array.ConvertAll(More, step => new Step {
                        Label = step.Label, Evidence = step.Evidence, X = step.X, Y = step.Y });
                return copy;
            }

            // An ordinary “play” request can select a play button. A
            // checkbox or a sequence always requires an explicit lesson.
            internal bool RequiresName()
            {
                return IsSearch || More != null || Job.ControlProof.Checkbox(Evidence);
            }

            internal string[][] Transitions()
            {
                var plan = new List<string[]> { new[] { Label, Evidence } };
                if (More != null)
                    foreach (Step step in More) plan.Add(new[] { step.Label, step.Evidence });
                return plan.ToArray();
            }

            // A report immediately after delivery is a clue for a question.
            // Match only a complete subject from this card, never embedded
            // words in a new request or the first of several similar names.
            internal int ReportedStep(string said)
            {
                if (string.IsNullOrWhiteSpace(said) || said.Length > 200) return 0;
                string words = Regex.Replace(said.Trim().Replace('’', '\''), @"\s+", " ").TrimEnd('.', '!', '?');
                var report = Regex.Match(words, @"^(?:(?:no|actually)[, ]+)?(?:I had (?:trouble|a problem) with (?<name>.+)|" +
                    @"(?<name>.+) (?:didn't work|did not work|failed|was wrong|was incorrect))$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!report.Success) return 0;
                int unused;
                return ReferencedStep(report.Groups["name"].Value, out unused, true);
            }

            // Only while choosing a disputed step. Match whole saved names,
            // never words buried in another request. Keep labels out of replies.
            internal int ReferencedStep(string answer, out int possible, bool exactOnly = false)
            {
                possible = 0;
                var references = new HashSet<string>();
                string original = Regex.Replace(answer.Trim().Replace('’', '\''), @"\s+", " ").ToUpperInvariant();
                string spoken = Regex.Replace(original, @"[\s,.!?。！？]+$", "");
                references.Add(original);
                foreach (string words in new[] { spoken, Regex.Replace(spoken, @"^IT WAS ", "") })
                    foreach (string name in new[] { words, Regex.Replace(words, @"^THE ", "") })
                    {
                        references.Add(name);
                        references.Add(Regex.Replace(name, @" (?:BUTTON|CONTROL|ITEM|STEP)$", ""));
                    }
                var candidates = new List<IEnumerable<string>>();
                foreach (string[] pair in Transitions())
                {
                    var names = new List<string>();
                    foreach (string label in pair)
                    {
                        // State markers such as [button on] are not names.
                        if (!ValidLabel(label)) continue;
                        names.Add(label.ToUpperInvariant());
                        names.Add(Sample.Label(label).ToUpperInvariant());
                    }
                    candidates.Add(names);
                }
                int match = SeedEvaluation.Reference(candidates, references);
                if (exactOnly || match != 0) return match;
                // A report can mention a name without identifying the faulty
                // step. Use that clue only to ask, never to select a step.
                if (spoken.Length <= 200)
                {
                    // A new request may name the same control. Require a report
                    // about a past event or a label in the subject position.
                    bool report = Regex.IsMatch(spoken, @"^(?:I (?:JUST )?(?:CLICKED|PRESSED|PICKED|SELECTED|TAPPED|TRIED|USED|HAD|HIT|SAW|GOT|WAS)|IT WAS|USED)\b");
                    var mentioned = new HashSet<string>();
                    foreach (var names in candidates)
                        foreach (var name in names)
                        {
                            string escaped = Regex.Escape(name);
                            if (!Regex.IsMatch(spoken, @"(?<![\p{L}\p{M}\p{N}_])" + escaped + @"(?![\p{L}\p{M}\p{N}_])")) continue;
                            mentioned.Add(name);
                            report |= Regex.IsMatch(spoken, @"^(?:THE )?[""“]?" + escaped +
                                @"[""”]? (?:BUTTON |CONTROL |ITEM |STEP )?(?:WAS|WERE)\b");
                        }
                    if (report) possible = SeedEvaluation.Reference(candidates, mentioned);
                    if (possible != 0) return -1;
                }
                return Regex.IsMatch(spoken, @"^(?:IT WAS (?:THE )?|THE ).+ (?:BUTTON|CONTROL|ITEM|STEP)$") ? -1 : 0;
            }

            internal string Graph()
            {
                if (IsSearch)
                {
                    var data = new FieldsMap { { "destination", Destination }, { "query key", QueryKey } };
                    var node = new { type = "site_search", id = 1, x = X, y = Y, set = data };
                    return Json(new { name = Name, pages = new[] { new { name = "Main", nodes = new[] { node }, wires = new object[0] } } });
                }
                var fields = new FieldsMap { { "destination", Destination }, { "action", Action },
                    { "control label", Label }, { "new label", Evidence } };
                var nodes = new List<object> { new { type = "site_label", id = 1, x = X, y = Y, set = fields } };
                var wires = new List<object>();
                if (More != null)
                    foreach (Step step in More)
                    {
                        int previous = nodes.Count;
                        var set = new FieldsMap { { "control label", step.Label }, { "new label", step.Evidence } };
                        nodes.Add(new { type = "site_step", id = previous + 1, x = step.X, y = step.Y, set = set });
                        wires.Add(new { from = new object[] { previous, "" }, to = new object[] { previous + 1, "" } });
                    }
                return Json(new { name = Name, pages = new[] { new { name = "Main", nodes, wires } } });
            }

            internal string Problem()
            {
                if (SkillsTool.NameProblem(Name) != null) return "Use a short, unique blueprint name.";
                if (IsSearch)
                {
                    Uri site;
                    if (More != null || Action != "Search in tab" || Label != "Search" ||
                        !Uri.TryCreate("https://" + Destination, UriKind.Absolute, out site) ||
                        site.Authority != Destination || site.UserInfo.Length != 0 || !site.Host.Contains(".") ||
                        !ValidDestination(site.IdnHost) || !Regex.IsMatch(QueryKey, @"\A[A-Za-z][A-Za-z0-9_-]{0,39}\z"))
                        return "Use the exact HTTPS host, optional port and one query key.";
                    return null;
                }
                if (!ValidDestination(Destination)) return "Enter an exact host like media.example.org or a process name without its extension.";
                if (!ValidAction(Action)) return "Enter a short action name, like listen or captions.";
                if (!ValidLabel(Label) || !ValidEvidence(Evidence) || Same(Label, Evidence))
                    return "Use a different result label, [button on], [button off], [checkbox checked], [checkbox unchecked] or [item selected].";
                if (More == null) return null;
                if (More.Length == 0 || More.Length >= MaxSteps) return "Use one to eight controls in a single chain.";
                // Match the executor's keyboard-hint rules before a chain can be enabled.
                for (int i = 0; i < More.Length; i++)
                {
                    Step next = More[i];
                    if (next == null || !ValidLabel(next.Label) || !ValidEvidence(next.Evidence) || Same(next.Label, next.Evidence) ||
                        next.X < 0 || next.Y < 0 || next.X > 100000 || next.Y > 100000)
                        return "Check the two visible labels and position at step " + (i + 2) + ".";
                }
                return Job.ReviewedSteps(Transitions()) == null ? "Use distinct controls and changes, even without keyboard shortcuts." : null;
            }
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private static bool ValidDestination(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 253 || value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (!value.Contains(".")) return Regex.IsMatch(value, @"\A[a-z0-9][a-z0-9_-]{0,63}\z");
            string[] parts = value.Split('.');
            foreach (string part in parts)
                if (!Regex.IsMatch(part, @"\A[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z")) return false;
            return Regex.IsMatch(parts[parts.Length - 1], @"\A[a-z][a-z0-9-]+\z");
        }

        private static bool ValidAction(string value)
        {
            return Regex.IsMatch(value ?? "", @"\A\p{L}[\p{L}\p{N} _-]{0,31}\z") && value == value.Trim();
        }

        private static bool ValidEvidence(string value)
        {
            return ValidLabel(value) || Job.ControlProof.Before(value) != null;
        }

        private static bool ValidLabel(string value)
        {
            return Regex.IsMatch(value ?? "", @"\A[\p{L}\p{N}][\p{L}\p{M}\p{N} _+'().&-]{0,56}\z") && value == value.Trim();
        }

        private static readonly object gate = new object();
        private static string Json(object value) { return new JavaScriptSerializer().Serialize(value); }
        private readonly string file;
        private string baseline;
        private List<Entry> items;
        internal readonly string Profile;
        private static bool Legacy(List<Entry> entries, string text)
        {
            if (entries.Exists(e => e == null || e.More != null)) return false;
            return Json(entries.ConvertAll(e => new { e.Name, e.Destination, e.Action, e.Label, e.Evidence, e.Enabled, e.X, e.Y })) == text;
        }

        internal SiteLessons(string profile)
        {
            Profile = profile;
            if (string.IsNullOrWhiteSpace(profile)) throw new IOException();
            file = Path.Combine(profile, "site-labels.json");
            lock (gate)
            {
                baseline = Read();
                items = baseline == null ? new List<Entry>() :
                    new JavaScriptSerializer { MaxJsonLength = 131072, RecursionLimit = 6 }.Deserialize<List<Entry>>(baseline);
                if (items == null || items.Count > 128) throw new IOException();
                // Preserve the exact single-card format on read. Upgrade only on a reviewed save.
                if (baseline != null && Json(items) != baseline && !Legacy(items, baseline)) throw new IOException();
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Entry item in items)
                    if (item == null || item.Problem() != null || !names.Add(item.Name) ||
                        item.X < 0 || item.X > 100000 || item.Y < 0 || item.Y > 100000) throw new IOException();
            }
        }

#if CHECKS
        internal static Sight TestView(string label)
        {
            var view = new Sight { Program = "studio", Window = new IntPtr(47), Bounds = new Rectangle(0, 0, 500, 300) };
            view.Targets.Add(new Target { Number = 1, Name = label, Role = "button", Id = "first", Box = new Rectangle(60, 20, 100, 40) });
            view.Targets.Add(new Target { Number = 2, Name = "Details", Role = "button", Id = "second", Box = new Rectangle(60, 80, 100, 40) });
            return view;
        }

        internal static void CheckExample()
        {
            var check = new Entry { Label = "Inspect", Evidence = "Checked" };
            var changed = TestView("Inspect");
            changed.Targets[0].Id = "replacement";
            var ambiguous = TestView("Inspect");
            ambiguous.Targets[1].Name = "Inspect (k)";
            var already = TestView("Inspect");
            already.Targets[1].Name = "Checked";
            if (!Ready(check, TestView("Inspect"), TestView("Inspect")) ||
                Ready(check, TestView("Inspect"), changed) || Ready(check, ambiguous, ambiguous) ||
                Ready(check, already, already) || Ready(check, TestView("Other"), TestView("Other")) || check.Enabled)
                throw new Exception("Preview accepted a stale, missing or ambiguous control or changed the card.");
            var point = new Point(80, 30);
            var start = Sample.Pointed(TestView("Inspect (k)"), "first", point);
            var ready = TestView("Checked");
            if (start == null || start.Difference(ready, ready, "first") == null ||
                start.Difference(ready, ready, "second") != null ||
                start.Difference(ready, TestView("Later"), "first") != null ||
                start.Difference(ready, TestView("Details"), "first") != null ||
                Sample.Pointed(TestView("Inspect"), "", Point.Empty) != null ||
                Sample.Pointed(TestView("Subscribe"), "", point) != null)
                throw new Exception("Invalid or unstable teaching evidence.");
            var original = TestView("Inspect");
            original.Targets[1].Name = "Checked (k)";
            if (Sample.Pointed(original, "first", point).Difference(ready, ready, "first") != null)
                throw new Exception("An existing label became a new outcome.");
            foreach (Action<Sight> modify in new Action<Sight>[] {
                v => v.Window = new IntPtr(48), v => v.Title = "Elsewhere", v => v.Program = "another",
                v => v.Targets[0].Id = "other", v => v.Targets[0].Secret = true, v => v.Targets[0].Name = "Buy",
                v => v.Targets[0].Box = new Rectangle(70, 20, 100, 40), v => v.Targets[1].Name = "Checked",
                v => v.Targets[0].Name = "Inspect", v => v.Problem = "stale" })
            {
                var wrong = TestView("Checked");
                modify(wrong);
                if (start.Difference(wrong, wrong, "first") != null) throw new Exception("Misleading example accepted.");
            }
        }

        internal static void Check(string folder, Entry item)
        {
            CheckExample();
            string label, evidence;
            var book = new SiteLessons(Path.GetFullPath(Path.Combine(folder, "site-label-test-" + Guid.NewGuid().ToString("N"))));
            if (book.Save(item, false) != null || book.Find(item.Destination, item.Action, out label, out evidence))
                throw new Exception("A label card started enabled or could not be saved.");
            book = new SiteLessons(book.Profile);
            item.Enabled = true;
            if (book.Save(item, true) != null || !book.Find("media.example.org", "LISTEN", out label, out evidence) ||
                label != "Play" || evidence != "Pause" || book.Find("example.org", "listen", out label, out evidence) ||
                book.Find("media.example.org", "captions", out label, out evidence) ||
                ValidDestination("*.example.org") || ValidDestination("anything.exe") || ValidDestination("https://example.org") ||
                !ValidDestination("player") || ValidLabel("Run /script") || ValidLabel(new string('A', 58)))
                throw new Exception("Site label lookup crossed a destination, action or permission boundary.");
            var stale = new SiteLessons(book.Profile);
            var other = new Entry { Name = "Duplicate", Destination = item.Destination, Action = "Listen", Label = "Start", Evidence = "Stop", Enabled = true };
            if (book.Save(other, false) == null) throw new Exception("Accepted duplicate active labels.");
            var paused = new SiteLessons(book.Profile).Named(item.Name);
            paused.Enabled = false;
            paused.Label = "Start";
            if (book.Save(paused, true) != null || stale.Save(item, true) == null ||
                new SiteLessons(book.Profile).Find(item.Destination, item.Action, out label, out evidence))
                throw new Exception("Pause, replace or stale write check failed.");

            // A .889 card has no More member. It must read unchanged, and its
            // next reviewed save can add controls without losing earlier data.
            var legacy = new SiteLessons(Path.Combine(folder, "old-label-test-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(legacy.Profile);
            string old = Json(new[] { new { item.Name, item.Destination, item.Action, item.Label, item.Evidence, item.Enabled, item.X, item.Y } });
            File.WriteAllText(legacy.file, old);
            legacy = new SiteLessons(legacy.Profile);
            var upgrade = legacy.Named(item.Name);
            if (upgrade == null || !upgrade.Enabled || upgrade.More != null || File.ReadAllText(legacy.file) != old)
                throw new Exception("A legacy card changed on read.");
            upgrade.More = new[] { new Step { Label = "Options", Evidence = "Done", X = 227, Y = 40 } };
            upgrade.Enabled = false;
            if (legacy.Save(upgrade, true) != null || new SiteLessons(legacy.Profile).Named(item.Name).Graph() != upgrade.Graph())
                throw new Exception("A legacy transition lost a step on upgrade.");
            upgrade.More[0].Evidence = "[button on]";
            if (legacy.Save(upgrade, true) != null || new SiteLessons(legacy.Profile).Named(item.Name).Graph() != upgrade.Graph())
                throw new Exception("A state transition lost its saved meaning.");
            upgrade.More[0].Evidence = "[button on] in Tools";
            if (legacy.Save(upgrade, true) != null || new SiteLessons(legacy.Profile).Named(item.Name).Graph() != upgrade.Graph())
                throw new Exception("A saved result lost its group.");
            upgrade.More[0].Evidence = "[button on] in Studio/Tools | Grid";
            if (legacy.Save(upgrade, true) != null || new SiteLessons(legacy.Profile).Named(item.Name).Graph() != upgrade.Graph())
                throw new Exception("A saved result lost its panel or neighbouring control.");
            foreach (string state in new[] { "[checkbox checked]", "[checkbox unchecked] in Layout" })
            {
                upgrade.More[0].Evidence = state;
                if (legacy.Save(upgrade, true) != null || legacy.Lookup(upgrade.Destination, upgrade.Action) != null)
                    throw new Exception("The checkbox card did not save paused.");
                var reopened = new SiteLessons(legacy.Profile);
                var reviewed = reopened.Named(upgrade.Name);
                if (reviewed == null || reviewed.Graph() != upgrade.Graph() || reviewed.Enabled)
                    throw new Exception("A checkbox result changed while reopening.");
                reviewed.Enabled = true;
                string profile = SkillsPaths.Data;
                try
                {
                    if (profile != legacy.Profile && reopened.Save(reviewed, true, true) == null)
                        throw new Exception("A different profile enabled a checkbox lesson.");
                    SkillsPaths.Data = legacy.Profile;
                    if (reopened.Save(reviewed, true, true) != null)
                        throw new Exception("Could not enable the reviewed checkbox.");
                    var active = EnabledCard(reviewed.Destination, reviewed.Action);
                    if (active == null || active.More[0].Evidence != state || !active.RequiresName())
                        throw new Exception("Enabling a reviewed checkbox lesson lost its result.");
                }
                finally { SkillsPaths.Data = profile; }
                legacy = new SiteLessons(legacy.Profile);
            }
            upgrade.More[0].Evidence = "[button maybe]";
            if (upgrade.Problem() == null) throw new Exception("Unknown state accepted.");
            upgrade.More[0].Evidence = "Done";
            upgrade.More[0].Label = upgrade.Label.ToUpperInvariant();
            if (upgrade.Problem() == null) throw new Exception("Duplicate control permitted.");
            upgrade.More[0].Label = upgrade.Label + " (k)";
            if (upgrade.Problem() == null) throw new Exception("Shortcut suffix bypassed control validation.");
            upgrade.More = new Step[MaxSteps];
            if (upgrade.Problem() == null) throw new Exception("Oversize plan permitted.");
        }
#endif

        private string Read()
        {
            if (!GameLinkProfiles.Local(file)) throw new IOException();
            // File.Exists also returns false for access failures. Only a missing
            // file permits the ordinary fallback when no cards have been saved.
            try
            {
                using (var reader = File.OpenText(file))
                {
                    if (reader.BaseStream.Length > 131072) throw new IOException();
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        internal string[] Names() { return items.ConvertAll(x => x.Name).ToArray(); }
        internal Entry Named(string name)
        {
            var entry = items.Find(x => Same(x.Name, name));
            return entry == null ? null : entry.Copy();
        }

        // Local to this session. The key includes the profile and the complete
        // current graph. Earlier cards never participate in execution lookup.
        private sealed class Prior
        {
            internal Entry Card;
            internal CardResult Outcome;
            internal SeedEvaluation.RunTime Measured;
        }

        // Two local runs can describe a change. They cannot prove what
        // caused it or carry the old verdict into the replacement.
        private static bool ChangedRoute(Entry old, Entry next)
        {
            if (old.IsSearch || next.IsSearch || old.Name != next.Name || old.Destination != next.Destination ||
                old.Action != next.Action || old.Label != next.Label || old.Evidence != next.Evidence) return false;
            var before = old.Transitions();
            var after = next.Transitions();
            var finish = before[before.Length - 1];
            var last = after[after.Length - 1];
            if (finish[0] != last[0] || finish[1] != last[1]) return false;
            if (before.Length != after.Length) return true;
            for (int i = 1; i < before.Length - 1; i++)
                if (before[i][0] != after[i][0] || before[i][1] != after[i][1]) return true;
            return false;
        }

        private static readonly Dictionary<string, Prior> previous = new Dictionary<string, Prior>();

        // One local confirmation is bound to the exact feedback shown.
        // Keep an unresolved step hold independent of the discarded result.
        internal Func<bool> ReviewFeedback(string name, string graph, out string summary)
        {
            lock (gate)
            {
                var session = new ReviewSession();
                var card = ForReview(name, out summary);
                if (!session.Current || card == null || card.IsSearch || card.Graph() != graph) return null;
                string key = TrialKey(Profile, card);
                Trial trial;
                Prior prior;
                trials.TryGetValue(key, out trial);
                previous.TryGetValue(key, out prior);
                if (trial == null && (prior == null || prior.Outcome == CardResult.None)) return null;
                if (prior != null && prior.Outcome != CardResult.None)
                    summary += (summary.Length == 0 ? "" : " ") + "The previous version also has session feedback.";
                var token = trial == null ? null : trial.Feedback;
                int revision = Revision;
                bool spent = false;
                return delegate {
                    lock (gate)
                    {
                        if (spent) return false;
                        spent = true;
                        string unused;
                        var current = ForReview(name, out unused);
                        if (current == null || current.Graph() != graph || Revision != revision ||
                            !session.Current || Profile != SkillsPaths.Data) return false;
                        Trial latest;
                        trials.TryGetValue(key, out latest);
                        if (latest != trial || trial != null && trial.Feedback != token ||
                            trial == null && prior.Outcome == CardResult.None) return false;
                        if (trial != null && trial.Flagged) held.Add(key);
                        if (prior != null)
                        {
                            prior.Outcome = CardResult.None;
                            prior.Measured = new SeedEvaluation.RunTime();
                        }
                        var cutoffs = new Dictionary<string, long>(cleared);
                        cutoffs[key] = System.Threading.Interlocked.Increment(ref feedbackClock);
                        cleared = cutoffs;
                        trials.Remove(key);
                        return true;
                    }
                };
            }
        }

        internal bool HasPrevious(Entry current)
        {
            lock (gate) return current != null && Private && Profile == SkillsPaths.Data &&
                previous.ContainsKey(TrialKey(Profile, current));
        }

        internal Entry Previous(string name)
        {
            CardResult ignored;
            return Previous(name, out ignored);
        }

        internal Entry Previous(string name, out CardResult outcome)
        {
            outcome = CardResult.None;
            lock (gate)
            {
                var current = Named(name);
                Prior old;
                if (current == null || !Private || Profile != SkillsPaths.Data ||
                    !previous.TryGetValue(TrialKey(Profile, current), out old)) return null;
                try { if (Read() != baseline) return null; }
                catch (Exception) { return null; }
                outcome = old.Outcome;
                var draft = old.Card.Copy();
                draft.Enabled = false;
                draft.Replaces = current.Graph();
                return draft;
            }
        }

        // Suppress a generic fallback if a personal card is paused or the
        // library is unreadable. An unknown state is never evidence of absence.
        internal static bool HasEntry(string destination, string action)
        {
            if (!ValidDestination(destination) || !ValidAction(action) || !Private) return true;
            try
            {
                var book = new SiteLessons(SkillsPaths.Data);
                return book.Profile != SkillsPaths.Data || book.items.Exists(x => x.Destination == destination && Same(x.Action, action));
            }
            catch (Exception) { return true; }
        }

        // A second process can pause or replace the saved card without changing
        // this process's revision. Resolve the original request again at input.
        internal static Func<bool> GuardSelection(string profile, string destination, string requested, bool named, Entry card)
        {
            if (card == null && !named && string.IsNullOrEmpty(requested)) return null;
            string graph = card == null ? null : card.Graph();
            return delegate
            {
                if (!Private || profile != SkillsPaths.Data) return false;
                if (graph == null)
                    return !named && requested == "play" && !HasEntry(destination, requested) &&
                        Private && profile == SkillsPaths.Data;
                var current = named ? ForCheck(profile, destination, requested) : EnabledCard(destination, requested);
                return current != null && current.Enabled && current.Graph() == graph && !NeedsReview(current, profile);
            };
        }

        internal static Entry EnabledCard(string destination, string action)
        {
            if (!ValidDestination(destination) || !ValidAction(action) || !Private) return null;
            try
            {
                var book = new SiteLessons(SkillsPaths.Data);
                return book.Profile == SkillsPaths.Data && Private ? book.Lookup(destination, action) : null;
            }
            catch (Exception) { return null; }
        }

#if CHECKS
        private bool Find(string destination, string action, out string label, out string evidence)
        {
            Entry found = Lookup(destination, action);
            label = found == null ? null : found.Label;
            evidence = found == null ? null : found.Evidence;
            return found != null;
        }
#endif

        private Entry Lookup(string destination, string action)
        {
            Entry found = null;
            foreach (Entry entry in items)
            {
                if (entry.IsSearch || !entry.Enabled || entry.Destination != destination || !Same(entry.Action, action)) continue;
                if (found != null) return null;
                found = entry;
            }
            return found;
        }

        // Store only reviewed label pairs, order and positions for one destination and action. Never accept
        // a serialized graph, an enabled flag from JSON, code, paths or instructions.
        internal string Save(Entry entry, bool replace, bool toggle = false)
        {
            string problem = entry.Problem();
            if (problem != null) return problem;
            lock (gate)
            {
                var next = new List<Entry>(items);
                int at = next.FindIndex(x => Same(x.Name, entry.Name));
                if (replace != (at >= 0)) return "Choose another name, or open the existing card to replace it.";
                if (entry.Enabled && next.Exists(x => x.Enabled && !Same(x.Name, entry.Name) &&
                    x.Destination == entry.Destination && Same(x.Action, entry.Action)))
                    return "Pause the other card for this destination and action first.";
                if (toggle && (at < 0 || items[at].Graph() != entry.Graph()))
                    return "Reopen the saved card before changing its status.";
                if (toggle && entry.Enabled && NeedsReview(entry, Profile))
                    return "You flagged this result. Review and save the card before enabling it.";
                if (at >= 0) next[at] = entry.Copy();
                else if (next.Count < 128) next.Add(entry.Copy());
                else return "This library holds up to 128 cards. Open a saved card to replace it.";
                return Commit(next, at < 0 ? null : items[at], entry, toggle);
            }
        }

        internal string Forget(string name, string expected)
        {
            lock (gate)
            {
                var card = Named(name);
                if (!Private || Profile != SkillsPaths.Data || card == null || card.Graph() != expected)
                    return "Open the current card again in private.";
                var next = new List<Entry>(items);
                next.RemoveAll(x => Same(x.Name, name));
                return Commit(next, card, null, false);
            }
        }

        private string Commit(List<Entry> next, Entry old, Entry entry, bool toggle)
        {
            try
            {
                if (Read() != baseline) return "The library changed. Reopen Apps and sites first.";
                string before = old == null ? null : TrialKey(Profile, old);
                string after = entry == null ? null : TrialKey(Profile, entry);
                Prior displaced = null;
                if (before != after && before != null && after != null)
                {
                    Trial tested;
                    displaced = new Prior { Card = old.Copy(), Outcome = trials.TryGetValue(before, out tested)
                        ? tested.Result : CardResult.None };
                    displaced.Card.Enabled = false;
                    if (displaced.Outcome == CardResult.UserConfirmed && ChangedRoute(old, entry))
                        displaced.Measured = tested.Measured;
                }
                string text = Json(next);
                if (System.Text.Encoding.UTF8.GetByteCount(text) > 131072) return "The label library is full.";
                Directory.CreateDirectory(Profile);
                string temp = file + "." + Guid.NewGuid().ToString("N") + ".saving";
                File.WriteAllText(temp, text);
                if (baseline == null) File.Move(temp, file);
                else File.Replace(temp, file, null);
                baseline = text;
                items = next;
                Revision++;
                cleared = new Dictionary<string, long>();
                if (!toggle)
                {
                    if (before != null) { trials.Remove(before); held.Remove(before); }
                    if (after != null) { trials.Remove(after); held.Remove(after); }
                }
                if (before != after)
                {
                    if (before != null) previous.Remove(before);
                    if (after != null) previous.Remove(after);
                    if (displaced != null && previous.Count < 256)
                        previous[after] = displaced;
                }
                if (old != null && before != after)
                    lock (draftGate)
                    {
                        // Several paused cards may share a destination and action.
                        // Only a correction of this graph belongs to this revision.
                        if (draft != null && draftProfile == Profile &&
                            (draft.Replaces != null ? draft.Replaces == old.Graph() :
                                entry == null && draft.Destination == old.Destination && Same(draft.Action, old.Action)))
                        {
                            draft = null;
                            draftObservation = draftReview = draftOrigin = null;
                        }
                    }
                return null;
            }
            catch (Exception) { return "Could not save this card. Check your profile folder."; }
        }
    }

    internal sealed partial class Mainframe
    {
        // One selected game for the controls, notes, catalogue and blueprint library.
        // All graph writes and job requests still go through the guarded SkillsTool.
#if MUSIC_TRIAL && CHECKS
        internal static void CheckPrivateSearchCard(SiteLessons.Entry card)
        {
            using (var desk = new GameBlueprints(SiteLessons.Context, true))
                desk.CheckSearchDraft(card);
        }
#endif

        private sealed class GameBlueprints : FramedWindow
        {
            // Game Planner and Project Planner share these dark-theme colours in
            // _Shared/src/editor/app/css/app.css. Keep the host frame unchanged.
            private static readonly Color PanelBase = Color.FromArgb(26,24,23), PanelInset = Color.FromArgb(33,30,28),
                InputWell = Color.FromArgb(15,14,13), BoardBase = Color.FromArgb(20,19,18),
                CardBase = Color.FromArgb(22,21,20), Raised = Color.FromArgb(42,38,35),
                Rule = Color.FromArgb(64,56,51), Ink = Color.FromArgb(237,230,222), Muted = Color.FromArgb(167,156,145),
                Gold = Color.FromArgb(229,169,58), GoldInk = Color.FromArgb(233,196,106), Reef = Color.FromArgb(63,168,144),
                Danger = Color.FromArgb(208,88,76), Coral = Color.FromArgb(217,138,122), Sky = Color.FromArgb(158,199,216);

            private readonly bool preview;
            private SiteLessons siteBook;
            private bool SiteMode { get { return game == SiteLessons.Context; } }
            private static readonly string[] gameTemplates = { "Blank graph", "Seen label + key", "Colour + stop", "Visit between landmarks", "Learn from example", "Check a visit result" };
            private readonly ScrollPanel viewport = new ScrollPanel();
            private readonly FormsPanel board = new FormsPanel();
            private readonly ScrollPanel properties = new ScrollPanel { BackColor = PanelInset };
            private readonly ComboBox games = Picker("Game name for controls"), pages = Picker("Page"),
                presets = Picker("New blueprint template");
            private readonly TreeView types = new TreeView { BackColor = InputWell, ForeColor = Ink, BorderStyle = BorderStyle.None,
                ShowLines = false, HideSelection = false, ShowNodeToolTips = true, AccessibleName = "Nodes by group" };
            private readonly TextBox search = Box("Find a node");
            private readonly Label find = Caption("NODES"), template = Caption("TEMPLATE");
            private readonly ListBox list = new ListBox { BackColor = InputWell, ForeColor = Ink, IntegralHeight = false,
                BorderStyle = BorderStyle.None, HorizontalScrollbar = true, AccessibleName = "Saved blueprints" };
            private readonly TextBox title = Box("Blueprint name"), output = Box("Check and review results"), raw = Box("Graph JSON");
            private readonly Label library = Caption("BLUEPRINTS"), nodeTitle = Caption("PROPERTIES"),
                guide = Caption("Drop an image or drag a card. Click an output, then an input. Right-click a pin to disconnect."),
                status = Caption(""), gameLabel = Caption("GAME"), pageLabel = Caption("PAGE"), nameLabel = Caption("NAME");
            private readonly Button open, addApp, controls, notes, create, addNode, remove, save, dry, review, versions, run, pause, stop, json, back;
            private readonly ScrollPanel navigation = new ScrollPanel { BackColor = PanelInset };
            private readonly ScrollPanel reading = new ScrollPanel { BackColor = BoardBase, Visible = false };
            private readonly Button editTab, resultTab;
            private readonly Button[] tabs;
            private Button currentTab;
            private Form sheet;
            private readonly Diagram canvas;
            private readonly Button addImage, gameLists, gameInfo, previousCard, forgetCard, clearFeedback;
            private readonly Dictionary<SkillsNode, Bitmap> thumbnails = new Dictionary<SkillsNode, Bitmap>();
            private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { RecursionLimit = 64 };
            private readonly Dictionary<SkillsNode, FieldsMap> originals = new Dictionary<SkillsNode, FieldsMap>();
            private readonly Dictionary<SkillsNode, Point> positions = new Dictionary<SkillsNode, Point>();
            private readonly List<SkillsDef> palette = new List<SkillsDef>();
            private SkillsCatalog catalog;
            private SkillsGraph graph;
            private FieldsMap data;
            private SkillsPage page;
            private SkillsNode selected;
            private string game, savedName, original;
            private bool dirty, loading, editing;
            private TextBox invalid;

            private static ComboBox Picker(string name)
            {
                ComboBox picker = new ComboBox { AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                    BackColor = InputWell, ForeColor = Ink, IntegralHeight = false, DropDownHeight = 260, DrawMode = DrawMode.OwnerDrawFixed };
                picker.DrawItem += delegate(object sender, DrawItemEventArgs e)
                {
                    string text = e.Index >= 0 ? picker.GetItemText(picker.Items[e.Index]) : picker.Text;
                    DrawEntry(e, text);
                };
                return picker;
            }

            private static Label Caption(string text)
            {
                return new Label { Text = text, ForeColor = GoldInk, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
            }

            private static TextBox Box(string name)
            {
                return new TextBox { AccessibleName = name, BackColor = InputWell, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle };
            }

            private static void DrawEntry(DrawItemEventArgs e, string text)
            {
                bool on = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(on ? Raised : InputWell)) e.Graphics.FillRectangle(fill, e.Bounds);
                if (on) using (var marker = new SolidBrush(Gold)) e.Graphics.FillRectangle(marker, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
                Rectangle r = e.Bounds;
                r.X += 5;
                r.Width -= 6;
                TextRenderer.DrawText(e.Graphics, text, e.Font, r, on ? GoldInk : Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            private static void Theme(Button button, Color accent)
            {
                bool primary = accent == Gold, active = accent == Reef;
                button.FlatStyle = FlatStyle.Flat;
                button.UseVisualStyleBackColor = false;
                button.BackColor = primary ? Gold : active ? Reef : Raised;
                button.ForeColor = primary || active ? InputWell : accent == Danger ? Coral : Ink;
                button.FlatAppearance.BorderColor = accent == GoldInk ? Rule : accent;
                button.FlatAppearance.MouseOverBackColor = primary || active ? GoldInk : Color.FromArgb(64,56,51);
                button.FlatAppearance.MouseDownBackColor = primary || active ? Gold : Rule;
            }

            private static Button PlannerButton(string text, Color accent)
            {
                Button button = DialogButton(text, 0, 0, 100, accent);
                Theme(button, accent);
                // Keep a disabled key readable on the dark background.
                button.Paint += delegate(object sender, PaintEventArgs args)
                {
                    if (button.Enabled) return;
                    Rectangle inside = button.ClientRectangle;
                    inside.Inflate(-1, -1);
                    using (var fill = new SolidBrush(InputWell)) args.Graphics.FillRectangle(fill, inside);
                    TextRenderer.DrawText(args.Graphics, button.Text, button.Font, inside, Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                };
                return button;
            }

            private Button Command(string text, Color accent, Action action)
            {
                Button button = PlannerButton(text, accent);
                button.Click += delegate { action(); };
                board.Controls.Add(button);
                return button;
            }

            internal GameBlueprints(string initial, bool picture) : base(true, true)
            {
                preview = picture;
                Text = "Game controls";
                AutoScaleMode = AutoScaleMode.None;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                BackColor = PanelBase;
                ForeColor = Ink;
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
                board.BackColor = PanelBase;
                list.DrawMode = DrawMode.OwnerDrawFixed;
                list.DrawItem += delegate(object sender, DrawItemEventArgs e)
                {
                    if (e.Index >= 0 && e.Index < list.Items.Count) DrawEntry(e, list.GetItemText(list.Items[e.Index]));
                };
                types.DrawMode = TreeViewDrawMode.OwnerDrawText;
                types.DrawNode += delegate(object sender, DrawTreeNodeEventArgs e)
                {
                    if (e.Node == null || e.Bounds.Width == 0) return;
                    bool selectedNode = e.Node == types.SelectedNode;
                    Rectangle area = e.Bounds;
                    area.Width = Math.Max(1, types.ClientSize.Width - area.Left);
                    using (var fill = new SolidBrush(selectedNode ? Raised : InputWell)) e.Graphics.FillRectangle(fill, area);
                    TextRenderer.DrawText(e.Graphics, e.Node.Text, types.Font, area,
                        selectedNode || e.Node.Parent == null ? GoldInk : Ink,
                        TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                };
                ClientSize = new Size(1110, 632);
                MinimumSize = new Size(660, 420);
                canvas = new Diagram(this);
                ImageDrop(canvas, null);
                Disposed += delegate { ClearPictures(); };
                viewport.Controls.Add(board);
                Controls.Add(viewport);
                board.Controls.AddRange(new Control[] { games, pages, presets, types, search, find, template, list, properties, title, output,
                    canvas, raw, library, nodeTitle, guide, status, gameLabel, nameLabel, pageLabel });
                guide.ForeColor = Muted;
                output.Multiline = raw.Multiline = true;
                WatchText(output);
                output.ReadOnly = true;
                raw.WordWrap = true;
                WatchText(raw);
                raw.MaxLength = SkillsTool.FileMost;
                raw.AcceptsReturn = raw.AcceptsTab = true;
                raw.Visible = false;
                games.DropDownStyle = ComboBoxStyle.DropDown;
                games.Items.Add(SiteLessons.Context);
                if (!preview) games.Items.AddRange(GameNotes.Trained().ToArray());
                games.Text = initial;
                games.SelectionChangeCommitted += delegate { BeginInvoke(new Action(LoadGame)); };
                games.KeyDown += delegate(object sender, KeyEventArgs args)
                {
                    if (args.KeyCode == Keys.Enter) { args.SuppressKeyPress = true; LoadGame(); }
                };
                games.TextChanged += delegate { UpdateActions(); };
                open = Command("Open", GoldInk, LoadGame);
                addApp = Command("Add app", Rule, AddGame);
                gameInfo = Command("Game info", Gold, delegate { if (currentTab != gameInfo && LeaveSheet()) GameInfo(null); });
                controls = Command("Edit controls", GoldInk, delegate { if (currentTab != controls && LeaveSheet()) OpenNote(true); });
                notes = Command("Goals + notes", GoldInk, delegate { if (currentTab != notes && LeaveSheet()) OpenNote(false); });
                gameLists = Command("Lists", GoldInk, delegate { if (currentTab != gameLists && LeaveSheet()) ListEditor(null); });
                presets.Items.AddRange(gameTemplates);
                presets.DropDownWidth = P(260);
                presets.SelectedIndex = 0;
                search.TextChanged += delegate { FilterNodes(); };
                types.NodeMouseDoubleClick += delegate(object sender, TreeNodeMouseClickEventArgs args)
                {
                    if (args.Node.Tag is SkillsDef) { types.SelectedNode = args.Node; AddNode(); }
                };
                types.AfterSelect += delegate { UpdateActions(); };
                types.KeyDown += delegate(object sender, KeyEventArgs args)
                {
                    if (args.KeyCode == Keys.Enter && addNode.Enabled) { args.SuppressKeyPress = true; AddNode(); }
                };
                create = Command("New blueprint", GoldInk, delegate
                {
                    if (presets.SelectedIndex == 4) Example(null);
                    else if (MayLeave()) CreateGraph(presets.SelectedIndex);
                });
                addNode = Command("+ Add node", GoldInk, AddNode);
                addImage = Command("+ Image", GoldInk, delegate { BrowseImage(null); });
                remove = Command("Remove node", Danger, RemoveNode);
                previousCard = Command("Previous", GoldInk, PreviousCard);
                forgetCard = Command("Forget card", Danger, ForgetCard);
                clearFeedback = Command("Clear feedback", GoldInk, ClearFeedback);
                save = Command("Save", Gold, SaveGraph);
                dry = Command("Dry try", GoldInk, delegate { ActionOnGraph("try"); });
                review = Command("Review", Rule, ReviewGraph);
                versions = Command("Versions", GoldInk, delegate { if (currentTab != versions && LeaveSheet()) OpenVersions(); });
                run = Command("Run", Reef, delegate { ActionOnGraph("run"); });
                pause = Command("Pause", GoldInk, delegate { ActionOnGraph("pause"); });
                stop = Command("Stop", Danger, delegate { ActionOnGraph("stop"); });
                json = Command("JSON", Rule, ChangeSource);
                back = Command("Cancel", Rule, delegate { SourceMode(false); });
                back.Visible = false;
                title.MaxLength = SkillsTool.NameMost;
                title.TextChanged += delegate { if (!loading) Changed(); };
                list.SelectedIndexChanged += delegate { if (!loading) SelectGraph(); };
                pages.SelectedIndexChanged += delegate { if (!loading) SelectPage(); };
                editTab = PlannerButton("Blueprint", Gold);
                resultTab = PlannerButton("Results", Rule);
                tabs = new[] { editTab, resultTab, versions, gameLists, gameInfo, controls, notes };
                Controls.Add(navigation);
                Controls.Add(reading);
                navigation.Controls.AddRange(tabs);
                WatchPanel(viewport, true);
                WatchPanel(reading, true);
                WatchPanel(properties, false);
                WatchPanel(navigation, false, true);
                SelectTab(editTab);
                editTab.Click += delegate { LeaveSheet(); };
                resultTab.Click += delegate { if (currentTab != resultTab && LeaveSheet()) ReviewGraph(); };
                FormClosing += delegate(object sender, FormClosingEventArgs e) { if (!LeaveSheet() || !MayLeave()) e.Cancel = true; };
                if (!preview)
                {
                    var privacy = new Clock.Ticker("blueprint privacy") { Interval = 100 };
                    privacy.Tick += delegate {
                        viewport.Visible = sheet == null && (!SiteMode || SiteLessons.Private &&
                            (siteBook == null || siteBook.Profile == SkillsPaths.Data));
                    };
                    Disposed += delegate { privacy.Dispose(); };
                    privacy.Start();
                }
                LoadGame();
            }

            private int P(int value) { return (int)Math.Round(value * FrameScale); }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Size work = Screen.FromControl(this).WorkingArea.Size;
                ClientSize = new Size(Math.Min(P(1124), work.Width), Math.Min(P(731), work.Height));
                Arrange();
                if (Owner != null) CenterToParent();
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                if (back != null) Arrange();
            }

            private void Place(Control c, int x, int y, int width, int height)
            {
                c.Bounds = new Rectangle(P(x), P(y), P(width), P(height));
            }

            // One editor owns one detail page at a time. Leaving runs that page's
            // existing edit and privacy checks before another page can read anything.
            private bool LeaveSheet()
            {
                if (sheet != null) sheet.Close();
                return sheet == null;
            }

            private void SelectTab(Button active)
            {
                currentTab = active;
                foreach (Button tab in tabs)
                {
                    Theme(tab, tab == active ? Gold : Rule);
                    tab.AccessibleDescription = tab == active ? "Current page" : "";
                }
            }

            private void Present(Form pageView, Button tab, Clock.Ticker lifetime)
            {
                pageView.TopLevel = false;
                pageView.FormBorderStyle = FormBorderStyle.None;
                pageView.Disposed += delegate { lifetime.Dispose(); };
                pageView.FormClosed += delegate
                {
                    reading.StopGlide();
                    sheet = null;
                    reading.Visible = false;
                    viewport.Visible = true;
                    SelectTab(editTab);
                    UpdateActions();
                    editTab.Focus();
                };
                sheet = pageView;
                if (preview) tab.Enabled = true;
                reading.Controls.Add(sheet);
                viewport.Visible = false;
                reading.Visible = true;
                reading.AutoScrollPosition = Point.Empty;
                SelectTab(tab);
                Arrange();
                pageView.Show();
                pageView.Select();
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (sheet != null && keyData == Keys.Escape) { LeaveSheet(); return true; }
                if (!SiteMode && (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab)))
                {
                    int i = Array.IndexOf(tabs, currentTab);
                    int step = (keyData & Keys.Shift) != 0 ? tabs.Length - 1 : 1;
                    for (int n = 0; n < tabs.Length; n++)
                    {
                        i = (i + step) % tabs.Length;
                        if (tabs[i].Enabled) { tabs[i].PerformClick(); break; }
                    }
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            private const int Gutter = SlimBar.Thin + 2;

            // The tracks sit beside their targets. Moving a page scrolls its contents
            // without taking the page controls or their scroll tracks off the window.
            private static void AttachBar(Control target, SlimBar bar, bool across = false, bool inset = false)
            {
                bar.FollowVisibility = true;
                target.Parent.Controls.Add(bar);
                if (inset) bar.BringToFront();
                Action place = delegate
                {
                    bar.Bounds = across ? new Rectangle(target.Left, target.Bottom + 2, target.Width, SlimBar.Thin) :
                        new Rectangle(target.Right + 2 - (inset ? Gutter : 0), target.Top, SlimBar.Thin, target.Height);
                };
                target.LocationChanged += delegate { place(); };
                target.SizeChanged += delegate { place(); };
                target.VisibleChanged += delegate { if (!bar.IsDisposed) bar.Sync(); };
                place();
                bar.Sync();
            }

            private static void WatchPanel(ScrollPanel panel, bool across, bool inset = false)
            {
                var vertical = new SlimBar();
                vertical.Watch(panel);
                AttachBar(panel, vertical, false, inset);
                if (!across) return;
                var horizontal = new SlimBar(true);
                horizontal.Watch(panel);
                AttachBar(panel, horizontal, true);
            }

            private static void WatchText(TextBox field)
            {
                var bar = new SlimBar();
                bar.Watch(field);
                AttachBar(field, bar);
            }

            private void Arrange()
            {
                if (tabs == null) return;
                Rectangle area = Body;
                navigation.Visible = !SiteMode;
                if (!SiteMode)
                {
                    int rail = P(145);
                    navigation.Bounds = new Rectangle(area.X, area.Y, rail, area.Height);
                    for (int i = 0; i < tabs.Length; i++) Place(tabs[i], 10, 15 + i * 45, 125, 33);
                    area = new Rectangle(area.X + rail, area.Y, Math.Max(1, area.Width - rail), area.Height);
                }
                area.Width = Math.Max(1, area.Width - Gutter);
                area.Height = Math.Max(1, area.Height - Gutter);
                reading.Bounds = viewport.Bounds = area;
                if (sheet != null)
                    sheet.Location = new Point(Math.Max(0, (area.Width - sheet.Width) / 2) + reading.AutoScrollPosition.X,
                        Math.Max(0, Math.Min(P(24), (area.Height - sheet.Height) / 2)) + reading.AutoScrollPosition.Y);
                int w = Math.Max(SiteMode ? 1030 : 918, (int)(viewport.ClientSize.Width / FrameScale));
                int h = Math.Max(565, (int)(viewport.ClientSize.Height / FrameScale));
                board.Size = new Size(P(w), P(h));
                int right = w - 236, foot = h - 145;
                Place(gameLabel, 12, 8, 50, 30);
                Place(games, 66, 11, 270, 26);
                Place(open, 344, 7, 70, 31);
                Place(addApp, 422, 7, 94, 31);
                Place(previousCard, 422, 7, 112, 31);
                Place(forgetCard, 542, 7, 116, 31);
                Place(clearFeedback, 666, 7, 146, 31);
                Place(status, 368, foot + 102, w - 708, 31);
                Place(library, 12, 54, 185, 27);
                Place(list, 12, 87, 188, 70);
                Place(find, 12, 163, 188, 23);
                Place(search, 12, 190, 188, 25);
                Place(types, 12, 219, 188, foot - 257);
                types.ItemHeight = P(22);
                list.ItemHeight = Math.Max(P(24), list.Font.Height + P(6));
                Place(addNode, 12, foot - 30, 96, 30);
                Place(addImage, 114, foot - 30, 86, 30);
                Place(nameLabel, 216, 53, 46, 26);
                Place(title, 264, 54, right - 505, 26);
                Place(pageLabel, right - 228, 53, 45, 26);
                Place(pages, right - 183, 54, 167, 26);
                Place(nodeTitle, right, 53, 220, 26);
                Place(properties, right, 87, 224, foot - 125);
                Place(remove, right, foot - 30, 224, 30);
                Place(canvas, 216, 87, right - 232, foot - 125);
                Place(raw, 216, 87, w - 228, foot - 125);
                Place(template, 216, foot - 30, 86, 30);
                Place(presets, 302, foot - 27, right - 568, 26);
                Place(create, right - 256, foot - 30, 156, 30);
                Place(json, right - 92, foot - 30, 76, 30);
                Place(back, right, foot - 30, 96, 30);
                Place(guide, 12, foot + 4, w - 24, 28);
                Place(output, 12, foot + 36, w - 24, 57);
                Place(save, 12, foot + 102, 110, 31);
                Place(dry, 130, foot + 102, 108, 31);
                Place(review, 246, foot + 102, 108, 31);
                Place(run, w - 326, foot + 102, 90, 31);
                Place(pause, w - 228, foot + 102, 104, 31);
                Place(stop, w - 116, foot + 102, 104, 31);
                canvas.RefreshArea();
                if (selected != null && !Visible) Inspect(selected);
            }

            private bool MayLeave()
            {
                return preview || !dirty && !editing || DesktopNeon.Question.Ask(this, "Discard your unsaved blueprint edits?", "Game controls", "Discard", "Keep editing");
            }

            private void Changed() { dirty = true; UpdateActions(); canvas.Invalidate(); }

            private void UpdateActions()
            {
                if (back == null || tabs == null) return;
                bool current = game != null && game == games.Text && catalog != null;
                bool ready = current && graph != null && !editing;
                bool saved = current && savedName != null && string.Equals(title.Text, savedName, StringComparison.OrdinalIgnoreCase);
                save.Text = savedName != null && !saved ? "Save as new" : "Save";
                status.Text = !current ? "Choose a game and open it" : editing ? "Editing JSON" : dirty ? "Unsaved changes" :
                    saved ? "Saved blueprint" : "New blueprint";
                status.ForeColor = dirty || !current ? Gold : GoldInk;
                canvas.Enabled = search.Enabled = types.Enabled = title.Enabled = properties.Enabled = ready;
                pages.Enabled = ready && invalid == null;
                addNode.Enabled = ready && types.SelectedNode != null && types.SelectedNode.Tag is SkillsDef;
                addImage.Enabled = ready && catalog.Find("ident") != null;
                raw.Enabled = back.Enabled = current;
                remove.Enabled = ready && selected != null;
                list.Enabled = create.Enabled = presets.Enabled = current && !editing;
                save.Enabled = dry.Enabled = ready && invalid == null;
                run.Enabled = saved && !dirty && !editing;
                pause.Enabled = stop.Enabled = review.Enabled = saved;
                versions.Enabled = !SiteMode && saved && !dirty && !editing && original != null;
                resultTab.Enabled = !SiteMode && saved && !dirty && !editing && graph != null && graph.Lesson != null;
                gameLists.Enabled = current;
                gameInfo.Enabled = !string.IsNullOrEmpty(game) && game == games.Text;
                json.Enabled = current && (graph != null || editing);
                addApp.Enabled = games.Text != SiteLessons.Context;
                controls.Enabled = notes.Enabled = !SiteMode && gameInfo.Enabled;
                if (SiteMode)
                {
                    var order = ready ? SiteOrder() : null;
                    guide.Text = order != null && order[0].Type == "site_search" ?
                        "Check the HTTPS host and query key. Save pauses this card. Enable it separately for future searches in the same tab." :
                        "Use a label, [button on], [button off], [checkbox checked], [checkbox unchecked] or [item selected]. Add a group like \"in Trees\". Save pauses it.";
                    if (ready && selected != null)
                        nodeTitle.Text = (order == null ? "" : "Step " + (1 + order.IndexOf(selected)) + "   ") + catalog.Find(selected.Type).Title;
                    addNode.Enabled = order != null && order[0].Type != "site_search" && order.Count < SiteLessons.MaxSteps;
                    remove.Enabled = ready && selected != null && selected.Type == "site_step";
                    addImage.Enabled = json.Enabled = false;
                    save.Enabled = ready && order != null;
                    if (ready && order == null) status.Text = "Reconnect the steps";
                    gameInfo.Enabled = gameLists.Enabled = stop.Enabled = false;
                    var item = saved && siteBook != null ? siteBook.Named(savedName) : null;
                    run.Enabled = item != null && !dirty && !item.Enabled && order != null;
                    pause.Enabled = item != null && !dirty && item.Enabled;
                    review.Enabled = item != null && !dirty;
                    forgetCard.Enabled = review.Enabled && SiteLessons.Private && siteBook.Profile == SkillsPaths.Data;
                    previousCard.Enabled = forgetCard.Enabled && siteBook.HasPrevious(item);
                    clearFeedback.Enabled = forgetCard.Enabled && !item.IsSearch;
                    if (item != null && !dirty)
                    {
                        if (SiteLessons.NeedsReview(item, siteBook.Profile))
                        {
                            status.Text = "Review and save first";
                            run.Enabled = false;
                        }
                        else status.Text = item.Enabled ? "Enabled for requests" : "Paused";
                    }
                }
            }

            // One explicitly opened game. Binding hints never become permissions.
            private void GameInfo(Action<Form> picture)
            {
                string target = game, profile = preview ? null : SkillsPaths.Data;
                string root = preview ? null : GameLinkProfiles.Root;
                int session = SkillsExamples.Generation;
                Func<bool> usable = () => target == game && target == games.Text && !string.IsNullOrEmpty(target) &&
                    (preview || profile != null && profile == SkillsPaths.Data && root != null && root == GameLinkProfiles.Root &&
                        SkillsExamples.Private && session == SkillsExamples.Generation);
                if (!usable()) { output.Text = "Open this game in private after watching stops."; return; }
                string error = null;
                GameLinkProfiles.Entry previous = preview ? null : GameLinkProfiles.Load(target, out error);
                if (error != null) { output.Text = error; return; }
                string location = previous == null ? "" : previous.Exe ?? "";
                string bindings = previous == null ? "" : previous.Notes ?? "";
                bool suggested = false;
                if (!preview && location.Length == 0 && usable())
                {
                    location = GameLinkProfiles.Executable(target) ?? "";
                    suggested = location.Length > 0;
                }
                if (previous == null && usable())
                {
                    bindings = preview ? "Move left = A\r\nMove right = D\r\nJump = Space" : GameLinkProfiles.Suggest(target) ?? "";
                    suggested |= bindings.Length > 0;
                }
                if (!usable()) return;
                var privacy = new Clock.Ticker("game info privacy") { Interval = 150 };
                var dialog = new Form();
                {
                    dialog.Text = "Game info";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.ShowInTaskbar = false;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    Size work = Screen.FromControl(this).WorkingArea.Size;
                    dialog.ClientSize = new Size(Math.Min(P(770), work.Width), Math.Min(P(558), work.Height - P(55)));
                    var pane = new ScrollPanel { Size = new Size(dialog.ClientSize.Width - Gutter, dialog.ClientSize.Height - Gutter) };
                    dialog.Controls.Add(pane);
                    WatchPanel(pane, true);
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        pane.Controls.Add(c);
                    };
                    var exe = Box("Local game executable");
                    var keys = Box("Allowed physical keys");
                    var hints = Box("Binding notes shared with the MCP client when linked");
                    var mouse = new CheckBox { Text = "Allow mouse input", ForeColor = Ink };
                    var shift = new CheckBox { Text = "Allow Shift + click", ForeColor = Ink };
                    shift.Paint += delegate(object sender, PaintEventArgs paint)
                    {
                        if (shift.Enabled) return;
                        var r = new Rectangle(P(18), 0, shift.ClientSize.Width - P(18), shift.ClientSize.Height);
                        TextRenderer.DrawText(paint.Graphics, shift.Text, shift.Font, r, Muted, PanelBase,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    };
                    var enabled = new CheckBox { Text = "Enable Game link for this game", ForeColor = GoldInk };
                    var command = Box("MCP launch command for this saved game");
                    var browse = PlannerButton("Browse", Rule);
                    var import = PlannerButton("Import controls", GoldInk);
                    var copy = PlannerButton("Copy", Rule);
                    var apply = PlannerButton("Save game info", Gold);
                    var close = PlannerButton("Blueprint", Rule);
                    exe.Text = location;
                    keys.Text = previous == null ? "" : previous.Keys ?? "";
                    enabled.Checked = previous != null && previous.Enabled;
                    mouse.Checked = previous != null && previous.Mouse;
                    shift.Enabled = mouse.Checked;
                    shift.Checked = mouse.Checked && previous.ShiftClick;
                    hints.Multiline = hints.AcceptsReturn = true;
                    hints.MaxLength = 1000;
                    hints.Text = bindings;
                    command.Multiline = command.ReadOnly = true;
                    var note = Caption(suggested ? "Unverified suggestions. Check the location and bindings before saving. Notes never grant input access." :
                        "Saving with Game link off keeps your setup private. A local game executable is required to link.");
                    note.ForeColor = suggested ? GoldInk : Muted;
                    put(Caption("GAME   /   " + target), 18, 6, 716, 25);
                    put(Caption("Game location   /   local .exe"), 18, 37, 714, 22);
                    put(exe, 18, 63, 598, 26);
                    put(browse, 626, 59, 110, 31);
                    put(Caption("Binding notes   /   shared with the MCP client when linked"), 18, 101, 550, 27);
                    put(import, 578, 99, 158, 30);
                    put(hints, 18, 135, 718, 81);
                    WatchText(hints);
                    put(Caption("Allowed keys   /   separate a-z, 0-9, tab and space with spaces. Leave blank to block all keys."), 18, 226, 718, 26);
                    put(keys, 18, 255, 370, 26);
                    put(mouse, 404, 252, 160, 29);
                    put(shift, 574, 252, 162, 29);
                    put(enabled, 18, 292, 305, 28);
                    var master = Caption("Also requires Game link on the Brain page.");
                    master.ForeColor = Ink;
                    put(master, 334, 292, 402, 28);
                    put(Caption("MCP launch command   /   saved game only"), 18, 331, 718, 26);
                    put(command, 18, 361, 598, 64);
                    WatchText(command);
                    put(copy, 626, 361, 110, 32);
                    put(note, 18, 431, 718, 54);
                    put(apply, 18, 498, 162, 35);
                    put(close, 626, 498, 110, 35);
                    dialog.CancelButton = close;
                    Func<GameLinkProfiles.Entry> draft = () => new GameLinkProfiles.Entry
                    {
                        Game = target, Exe = exe.Text.Trim(), Keys = keys.Text.Trim(),
                        Notes = hints.Text, Mouse = mouse.Checked, ShiftClick = mouse.Checked && shift.Checked, Enabled = enabled.Checked
                    };
                    var baseline = draft();
                    Func<bool> changed = () => exe.Text.Trim() != baseline.Exe || keys.Text.Trim() != baseline.Keys ||
                        hints.Text != baseline.Notes || mouse.Checked != baseline.Mouse || shift.Checked != baseline.ShiftClick ||
                        enabled.Checked != baseline.Enabled;
                    string savedCommand = preview || previous == null ? null : GameLinkProfiles.Command(Application.ExecutablePath, previous);
                    Action refresh = () =>
                    {
                        bool pending = changed() || suggested;
                        copy.Enabled = !pending && !string.IsNullOrEmpty(savedCommand);
                        command.Text = copy.Enabled ? savedCommand : enabled.Checked ?
                            "Save this game's setup to get its launch command." : "Enable Game link for this game and save to get a command.";
                    };
                    exe.TextChanged += delegate { refresh(); };
                    keys.TextChanged += delegate { refresh(); };
                    hints.TextChanged += delegate { refresh(); };
                    enabled.CheckedChanged += delegate { refresh(); };
                    mouse.CheckedChanged += delegate
                    {
                        shift.Enabled = mouse.Checked;
                        if (!mouse.Checked) shift.Checked = false;
                        refresh();
                    };
                    shift.CheckedChanged += delegate { refresh(); };
                    refresh();
                    browse.Click += delegate
                    {
                        if (preview || !usable()) return;
                        using (var picker = new OpenFileDialog { Title = "Select the local game executable",
                            Filter = "Applications (*.exe)|*.exe", CheckFileExists = true, DereferenceLinks = false, RestoreDirectory = true })
                            if (picker.ShowDialog(this) == DialogResult.OK && usable()) exe.Text = picker.FileName;
                    };
                    import.Click += delegate
                    {
                        if (preview || !usable()) return;
                        string found = GameLinkProfiles.Suggest(target);
                        if (string.IsNullOrWhiteSpace(found)) { note.Text = "No binding hints found. Add your bindings in Edit controls or type them here."; return; }
                        if (hints.Text.Length > 0 && found != hints.Text && !DesktopNeon.Question.Ask(this,
                            "Replace the current notes with suggested bindings?", "Import controls", "Replace", "Keep notes")) return;
                        if (!usable()) return;
                        hints.Text = found;
                        note.ForeColor = GoldInk;
                        note.Text = "Unverified bindings imported. Review them before saving. Allowed keys and mouse access have not changed.";
                    };
                    copy.Click += delegate
                    {
                        if (preview || !usable() || !copy.Enabled) return;
                        try { Clipboard.SetText(savedCommand); note.ForeColor = GoldInk; note.Text = "Launch command copied."; }
                        catch (System.Runtime.InteropServices.ExternalException) { note.ForeColor = Coral; note.Text = "Clipboard busy. Select the command and copy it manually."; }
                    };
                    apply.Click += delegate
                    {
                        if (preview || !usable()) return;
                        var updated = draft();
                        string problem = GameLinkProfiles.Save(updated, previous);
                        if (problem != null) { note.Text = problem; note.ForeColor = Coral; return; }
                        previous = updated;
                        baseline = draft();
                        suggested = false;
                        savedCommand = GameLinkProfiles.Command(Application.ExecutablePath, previous);
                        refresh();
                        note.ForeColor = GoldInk;
                        note.Text = enabled.Checked ? "Saved for this game. Turn on Game link on the Brain page before connecting." :
                            "Game info saved. Game link is off for this game.";
                    };
                    close.Click += delegate { dialog.Close(); };
                    dialog.FormClosing += delegate(object sender, FormClosingEventArgs args)
                    {
                        if (!preview && usable() && changed()) args.Cancel = !DesktopNeon.Question.Ask(this,
                            "Discard unsaved changes to this game's setup?", "Game info", "Discard", "Keep editing");
                    };
                    // The privacy guard never searches for games or reads the profile again.
                    privacy.Tick += delegate { if (!usable()) EndExampleView(dialog); };
                    privacy.Start();
                    Present(dialog, gameInfo, privacy);
#if CHECKS
                    if (picture != null)
                    {
                        if (!preview || keys.Text.Length != 0 || mouse.Checked || shift.Enabled || shift.Checked || enabled.Checked || copy.Enabled ||
                            exe.Text.Length != 0 || !command.ReadOnly || !suggested || changed())
                            throw new Exception("Game info populated permissions from binding hints.");
                        enabled.Checked = true;
                        if (!changed() || copy.Enabled) throw new Exception("An unsaved game exposed a launch command.");
                        enabled.Checked = false;
                        mouse.Checked = true;
                        if (!shift.Enabled || shift.Checked) throw new Exception("Shift + click must require a separate choice.");
                        shift.Checked = true;
                        mouse.Checked = false;
                        if (shift.Checked || changed()) throw new Exception("Disabling the mouse left Shift + click on.");
                        dialog.ActiveControl = null;
                        picture(this);
                        dialog.Close();
                    }
#endif

                }
            }

            private void OlderLists(Form owner, Action<Form> picture)
            {
                var archive = preview ? null : SkillsLists.PilotHistory.Open(game);
                if (!preview && archive == null)
                {
                    DesktopNeon.Question.Ask(owner, "Couldn't read the private history. Check the profile and saved copies.", "Older lists", "OK", "Close");
                    return;
                }
                using (var timer = new Clock.Ticker("list history") { Interval = 150 })
                using (var dialog = new FramedWindow())
                {
                    dialog.Text = "Older lists";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.ShowInTaskbar = false;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.ClientSize = new Size(P(756), P(485));
                    timer.Tick += delegate { if (!preview && !archive.Current) EndExampleView(dialog); };
                    timer.Start();
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    var copies = Picker("Older lists for this game");
                    var save = Box("Save or campaign name");
                    save.MaxLength = 80;
                    var body = Box("Unverified historical lists");
                    body.ReadOnly = body.Multiline = true;
                    var status = Caption("");
                    var open = PlannerButton("Choose file", GoldInk);
                    var keep = PlannerButton("Keep copy", Gold);
                    var withdraw = PlannerButton("Withdraw copy", Danger);
                    var format = PlannerButton("Show JSON", Rule);
                    var close = PlannerButton("Close", Rule);
                    put(Caption("PRIVATE HISTORY   /   " + game), 18, 8, 715, 25);
                    put(copies, 18, 38, 568, 30);
                    put(open, 598, 36, 140, 34);
                    put(Caption("SAVE OR CAMPAIGN"), 18, 77, 350, 25);
                    put(save, 18, 105, 350, 31);
                    var note = Caption("Check the game and save before keeping a copy. A file may have no game or save name.");
                    note.ForeColor = Muted;
                    put(note, 386, 77, 352, 63);
                    var heading = Caption("UNVERIFIED HISTORY");
                    put(heading, 18, 144, 540, 25);
                    put(format, 595, 136, 143, 30);
                    put(body, 18, 173, 720, 185);
                    WatchText(body);
                    put(status, 18, 367, 720, 55);
                    put(keep, 18, 433, 150, 34);
                    put(withdraw, 180, 433, 158, 34);
                    put(close, 632, 433, 106, 34);
                    dialog.CancelButton = close;
                    close.Click += delegate { dialog.Close(); };
                    Action<string, bool> message = (text, error) =>
                    {
                        status.Text = text;
                        status.ForeColor = error ? Coral : Ink;
                    };
                    SkillsLists.PilotHistory.Snapshot displayed = null;
                    bool jsonVisible = false;
                    format.Click += delegate
                    {
                        if (displayed == null || !preview && !archive.Current) return;
                        jsonVisible = !jsonVisible;
                        format.Text = jsonVisible ? "Read summary" : "Show JSON";
                        body.Text = jsonVisible ? displayed.Book : displayed.Display();
                    };
                    Action show = delegate
                    {
                        var saved = copies.SelectedItem as SkillsLists.PilotHistory.Snapshot;
                        var row = saved ?? (preview ? null : archive.Preview);
                        save.ReadOnly = saved != null;
                        save.Text = saved == null ? "" : saved.Save;
                        heading.Text = row == null ? "UNVERIFIED HISTORY" :
                            (saved == null ? "PREVIEW" : "SAVED COPY") + "   /   " + row.FileName;
                        displayed = row;
                        jsonVisible = false;
                        format.Text = "Show JSON";
                        format.Enabled = row != null;
                        body.Text = row == null ? "" : row.Display();
                        keep.Enabled = false;
                        withdraw.Enabled = saved != null;
                        message(row == null ? "Choose inventory.md, recipes.json or goals.json from an older game folder. Only local files up to 64 KiB are supported." :
                            "Historical estimates only. Missing counts stay unknown. This copy cannot change your reference lists, current inventory or progress.", false);
                    };
                    Action refresh = delegate
                    {
                        copies.Items.Clear();
                        copies.Items.Add("New preview");
                        if (!preview) copies.Items.AddRange(archive.Saved);
                        copies.SelectedIndex = copies.Items.Count > 1 ? 1 : 0;
                    };
                    copies.SelectedIndexChanged += delegate { show(); };
                    save.TextChanged += delegate
                    {
                        keep.Enabled = !preview && !save.ReadOnly && archive.Preview != null && !string.IsNullOrWhiteSpace(save.Text);
                    };
                    refresh();
                    open.Click += delegate
                    {
                        if (preview || !archive.Current) return;
                        using (var pick = new OpenFileDialog { Title = "Choose an older game list",
                            Filter = "Game notes|inventory.md;recipes.json;goals.json", CheckFileExists = true,
                            DereferenceLinks = false, RestoreDirectory = true })
                        {
                            if (pick.ShowDialog(dialog) != DialogResult.OK || !archive.Current) return;
                            string error = archive.Inspect(pick.FileName);
                            copies.SelectedIndex = 0;
                            show();
                            if (error != null) message(error, true);
                        }
                    };
                    keep.Click += delegate
                    {
                        if (preview || !archive.Current || copies.SelectedIndex != 0 || archive.Preview == null) return;
                        if (!DesktopNeon.Question.Ask(dialog, "Keep this unverified copy for the selected game and save on this profile?", "Older lists", "Keep copy", "Cancel")) return;
                        string error = archive.Change(save.Text, null);
                        if (error == null) refresh();
                        message(error ?? "Kept in private history. Your original file and reference lists are unchanged.", error != null);
                    };
                    withdraw.Click += delegate
                    {
                        var row = copies.SelectedItem as SkillsLists.PilotHistory.Snapshot;
                        if (preview || !archive.Current || row == null ||
                            !DesktopNeon.Question.Ask(dialog, "Withdraw the selected copy? The original file stays where it is.", "Older lists", "Withdraw", "Cancel")) return;
                        string error = archive.Change(null, row);
                        if (error == null) refresh();
                        message(error ?? "Withdrew this copy from private history. The original file is unchanged.", error != null);
                    };
#if CHECKS
                    if (picture != null) dialog.Shown += delegate
                    {
                        string provenance, detail;
                        string book = SkillsPilotReader.ConvertBook(game, "inventory.md",
                            "# " + game + " inventory\n\nTaken 2026-12-29 09:20, run 20261228-222012345, turn 7.\n\n" +
                            "1. clay at least 2 (slot presence)\n1. grain estimated 4 (slot digits agree)\n", out provenance, out detail);
                        copies.Items.Add(new SkillsLists.PilotHistory.Snapshot { Save = "Orchard", Imported = "2026-12-29 00:20:00Z",
                            FileName = "inventory.md", Provenance = provenance, Book = book, Details = detail });
                        copies.SelectedIndex = 1;
                        format.PerformClick();
                        if (body.Text != book) throw new Exception("Check the converted JSON.");
                        format.PerformClick();
                        if (!body.ReadOnly || !save.ReadOnly || keep.Enabled || !body.Text.Contains("clay") ||
                            save.Bounds.IntersectsWith(note.Bounds) || copies.Bounds.IntersectsWith(open.Bounds) ||
                            status.Bounds.IntersectsWith(keep.Bounds)) throw new Exception("Check the older lists review.");
                        dialog.ActiveControl = null;
                        picture(dialog);
                        EndExampleView(dialog);
                        foreach (Control control in dialog.Controls)
                            if (control.Visible) throw new Exception("Older lists left a visible control.");
                    };
#endif
                    dialog.ShowDialog(owner);
                }
            }

            private void ListEditor(Action<Form> picture)
            {
                string profile = SkillsPaths.Data;
                int session = SkillsExamples.Generation;
                Func<bool> usable = () => preview || profile != null && profile == SkillsPaths.Data && SkillsExamples.Private && session == SkillsExamples.Generation;
                if (!usable()) { output.Text = "Review lists in private after watching stops."; return; }
                string previous = preview ? "{\"lists\":[]}" : SkillsLists.Read(game);
                if (previous == null) { output.Text = "Couldn't read these lists safely. No files changed."; return; }
                string proposed = preview ? null : SkillsExamples.TakeLists(game);
                var timer = new Clock.Ticker("list privacy") { Interval = 150 };
                var dialog = new Form();
                {
                    dialog.Text = "Game lists";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.ShowInTaskbar = false;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.ClientSize = new Size(P(756), P(485));
                    timer.Tick += delegate { if (!usable()) EndExampleView(dialog); };
                    timer.Start();
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    var reference = Box("Editable game lists");
                    var sighting = Box("Unverified model suggestion");
                    var past = Box("Previous sightings");
                    foreach (var box in new[] { reference, sighting, past })
                    {
                        box.Multiline = true;
                        box.MaxLength = 65536;
                        box.AcceptsReturn = true;
                    }
                    reference.Text = previous;
                    sighting.Text = proposed ?? "";
                    sighting.ReadOnly = proposed == null;
                    past.ReadOnly = true;
                    past.Text = preview ? "" : SkillsLists.Review(game);
                    put(Caption("REFERENCE LISTS   /   " + game), 18, 8, 350, 26);
                    put(Caption("NEON'S SUGGESTION   /   UNVERIFIED"), 386, 8, 352, 26);
                    put(reference, 18, 38, 350, 225);
                    WatchText(reference);
                    put(sighting, 386, 38, 352, 105);
                    WatchText(sighting);
                    put(Caption("PREVIOUS SIGHTINGS"), 386, 150, 352, 26);
                    put(past, 386, 179, 352, 84);
                    WatchText(past);
                    var hint = Caption("Add a list with a name and items. Each item needs a name. Add count for a known quantity or needs for a recipe. Omit count if unknown.");
                    hint.ForeColor = Ink;
                    put(hint, 18, 267, 720, 47);
                    var shape = Box("List format");
                    shape.ReadOnly = true;
                    shape.Multiline = true;
                    shape.Text = "{\"lists\":[{\"name\":\"...\",\"items\":[{\"name\":\"...\",\"count\":1,\"needs\":[{\"name\":\"...\",\"count\":2}]}]}]}";
                    put(shape, 18, 320, 720, 45);
                    var statusLine = Caption("Blueprints read reference lists at play start. Saving a sighting keeps it private and separate. Copy only verified rows into a reference list.");
                    statusLine.ForeColor = Muted;
                    put(statusLine, 18, 370, 720, 49);
                    var saveList = DialogButton("Save references", 0, 0, 156, Gold);
                    var keep = PlannerButton("Keep sighting", GoldInk);
                    var close = DialogButton("Blueprint", 0, 0, 100, Rule);
                    Theme(saveList, Gold);
                    Theme(keep, GoldInk);
                    Theme(close, Rule);
                    var older = DialogButton("Older lists", 0, 0, 146, Rule);
                    Theme(older, Rule);
                    older.Click += delegate { if (usable() && !preview) OlderLists(this, null); };
                    put(saveList, 18, 433, 170, 34);
                    put(older, 200, 433, 156, 34);
                    put(keep, 386, 433, 166, 34);
                    put(close, 630, 433, 108, 34);
                    close.Click += delegate { dialog.Close(); };
                    dialog.CancelButton = close;
                    keep.Enabled = proposed != null;
                    saveList.Enabled = !preview;
                    saveList.Click += delegate
                    {
                        if (!usable() || preview) return;
                        string error = SkillsLists.Save(game, reference.Text, previous);
                        if (error == null) previous = reference.Text;
                        statusLine.Text = error ?? "Saved. Start a new play job to use the updated list nodes.";
                        statusLine.ForeColor = error == null ? GoldInk : Coral;
                    };
                    keep.Click += delegate
                    {
                        if (!usable() || preview || proposed == null) return;
                        string error = SkillsLists.Observe(game, sighting.Text, sighting.Text == proposed ? "model" : "player-edit");
                        if (error == null)
                        {
                            past.Text = SkillsLists.Review(game);
                            keep.Enabled = false;
                            sighting.ReadOnly = true;
                        }
                        statusLine.Text = error ?? "Kept as an unverified sighting. No reference counts changed.";
                        statusLine.ForeColor = error == null ? GoldInk : Coral;
                    };
                    dialog.FormClosing += delegate(object sender, FormClosingEventArgs e)
                    {
                        if (!preview && usable() && (reference.Text != previous || keep.Enabled && sighting.Text != proposed))
                            e.Cancel = !DesktopNeon.Question.Ask(this, "Discard unsaved edits?", "Game lists", "Discard", "Keep editing");
                    };
                    Present(dialog, gameLists, timer);
#if CHECKS
                    if (picture != null)
                    {
                        dialog.ActiveControl = null;
                        picture(this);
                        bool blocked = true;
                        dialog.FormClosing += delegate(object sender, FormClosingEventArgs e) { if (blocked) e.Cancel = true; };
                        editTab.PerformClick();
                        if (sheet != dialog || viewport.Visible) throw new Exception("Ignored a cancelled tab change.");
                        blocked = false;
                        editTab.PerformClick();
                        if (sheet != null || !viewport.Visible || !dialog.IsDisposed) throw new Exception("Cannot return to the blueprint.");
                    }
#endif

                }
            }

            private void AddGame()
            {
                string named = GameNotes.Name(games.Text);
                if (named.Length == 0) { output.Text = "Choose a game or type its name."; return; }
                try
                {
                    named = GameNotes.Add(named);
                    if (games.FindStringExact(named) < 0) games.Items.Add(named);
                    games.Text = named;
                    LoadGame();
                }
                catch (IOException) { output.Text = "Check access to this game's folder."; }
                catch (UnauthorizedAccessException) { output.Text = "No access to this game's folder."; }
            }

            // Use the same guarded note as the standalone editor. Never treat a
            // binding, an unfinished goal or an unsaved preview as input permission.
            private void OpenNote(bool keys)
            {
                string target = game, folder = GameNotes.Folder, profile = SkillsPaths.Data;
                int session = SkillsExamples.Generation;
                Func<bool> current = () => !SiteMode && !string.IsNullOrEmpty(target) && target == games.Text &&
                    target == game && folder != null && folder == GameNotes.Folder && profile != null &&
                    profile == SkillsPaths.Data && SkillsExamples.Private && session == SkillsExamples.Generation;
                if (!current()) { output.Text = "Open the game in private after watching stops."; return; }
                try
                {
                    var note = keys ? GameNotes.OpenControls(target) : GameNotes.OpenNotes(target);
                    var ids = keys ? null : OfflineGame.Milestones(target);
                    string before = keys ? GameNotes.Controls(target) : null;
                    if (!current()) return;
                    var view = new Form { Text = keys ? "Edit controls" : "Goals + notes", Font = Font,
                        AutoScaleMode = AutoScaleMode.None, BackColor = PanelBase, ForeColor = Ink,
                        StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, ClientSize = new Size(P(896), P(512)) };
                    var timer = new Clock.Ticker("game notes") { Interval = 150 };
                    Action<Control, int, int, int, int> put = (control, x, y, w, h) =>
                    {
                        Place(control, x, y, w, h);
                        view.Controls.Add(control);
                    };
                    put(Caption((keys ? "PLAYER CONTROLS" : "GOALS + NOTES") + "   /   " + target), 22, 12, 850, 28);
                    var path = Caption(preview ? Path.GetFileName(note.Path) : note.Path);
                    path.ForeColor = Muted;
                    path.AccessibleName = "Note file";
                    put(path, 22, 40, 850, 24);
                    var draft = Box(keys ? "Game controls" : "Goals and notes");
                    draft.Name = "draft";
                    draft.Multiline = draft.AcceptsReturn = draft.AcceptsTab = true;
                    draft.MaxLength = int.MaxValue;
                    draft.WordWrap = true;
                    Func<string> lineBreaks = () => note.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                    draft.Text = lineBreaks();
                    put(draft, 22, 83, 498, 301);
                    WatchText(draft);

                    var heading = Caption(keys ? "BINDING HINTS" : "UNFINISHED GOAL");
                    put(heading, 543, 79, 331, 26);
                    var summary = Box(keys ? "Recognised binding hints" : "Unfinished goal");
                    summary.Name = "summary";
                    summary.Multiline = summary.ReadOnly = true;
                    summary.TabStop = false;
                    summary.BackColor = PanelInset;
                    put(summary, 543, 113, 331, 130);
                    WatchText(summary);
                    var guide = Caption(keys ?
                        "Use one action per line. For example, Map = M or Inspect = Ctrl+E.\r\n\r\nThese hints help Neon check shortcuts. Saving here does not change Game link or grant access to keys." :
                        "Start a line with Goal: and write the objective. To record a finished goal, use Goal done: with the same wording.\r\n\r\nNeon checks the current game before continuing. Saving does not start play.");
                    guide.ForeColor = Muted;
                    put(guide, 543, 253, 331, 135);
                    var feedback = Caption("");
                    feedback.Name = "feedback";
                    put(feedback, 22, 394, 852, 44);
                    var saveNote = PlannerButton("Save", Gold);
                    var reload = PlannerButton("Reload", Rule);
                    var leave = PlannerButton("Blueprint", Rule);
                    saveNote.Name = "save";
                    reload.Name = "reload";
                    leave.Name = "leave";
                    put(saveNote, 22, 454, 126, 36);
                    put(reload, 160, 454, 174, 36);
                    put(leave, 722, 454, 152, 36);
                    bool discard = false, saved = false;
                    Func<bool> changed = () => draft.Text.Replace("\r\n", "\n") != note.Text.Replace("\r\n", "\n");
                    Action refresh = delegate
                    {
                        bool edited = changed();
                        heading.Text = (keys ? "BINDING HINTS" : "UNFINISHED GOAL") + (edited ? "   /   DRAFT" : "");
                        string value = keys ? GameControlDiscovery.PlayerPreview(draft.Text) : OfflineGame.PendingNoteGoal(draft.Text, ids);
                        summary.Text = !string.IsNullOrEmpty(value) ? value : keys ? "No recognised bindings yet." : "No unfinished goal in these notes.";
                        leave.Text = edited ? "Discard" : "Blueprint";
                        reload.Text = edited ? "Discard + reload" : "Reload";
                        feedback.Text = edited ? "Unsaved changes." : "";
                        feedback.ForeColor = GoldInk;
                    };
                    refresh();
                    draft.TextChanged += delegate { refresh(); };
                    saveNote.Click += delegate
                    {
                        if (!current()) { EndExampleView(view); return; }
                        string problem = note.Save(draft.Text);
                        if (problem == null) { saved = true; refresh(); }
                        feedback.Text = problem ?? "Saved.";
                        feedback.ForeColor = problem == null ? Reef : Coral;
                    };
                    draft.KeyDown += delegate(object sender, KeyEventArgs e)
                    {
                        if (e.KeyData != (Keys.Control | Keys.S)) return;
                        e.SuppressKeyPress = true;
                        saveNote.PerformClick();
                    };
                    reload.Click += delegate
                    {
                        if (!current()) { EndExampleView(view); return; }
                        try
                        {
                            note.Reload();
                            if (!keys) ids = OfflineGame.Milestones(target);
                            draft.Text = lineBreaks();
                            refresh();
                            feedback.Text = "Reloaded.";
                        }
                        catch (IOException) { feedback.Text = "Could not reload. Your changes are still here."; }
                        catch (UnauthorizedAccessException) { feedback.Text = "No access. Your changes are still here."; }
                    };
                    leave.Click += delegate { discard = true; view.Close(); };
                    view.FormClosing += delegate(object sender, FormClosingEventArgs e)
                    {
                        if (discard || !current() || !changed()) return;
                        e.Cancel = true;
                        feedback.Text = "Save your changes or choose Discard before leaving.";
                        feedback.ForeColor = Coral;
                    };
                    view.FormClosed += delegate
                    {
                        if (!keys || preview || !saved || !current()) return;
                        try { GameNotes.AfterEdit(target, before); }
                        catch (IOException) { output.Text = "Controls saved. Could not recheck the file."; }
                        catch (UnauthorizedAccessException) { output.Text = "Controls saved. Could not read the file again."; }
                    };
                    timer.Tick += delegate { if (!current()) EndExampleView(view); };
                    Present(view, keys ? controls : notes, timer);
                    timer.Start();
                    draft.Focus();
                }
                catch (IOException) { output.Text = "Check access to this game's folder."; }
                catch (UnauthorizedAccessException) { output.Text = "No access to this game's folder."; }
            }

            private void LoadGame()
            {
                string name = string.Equals(games.Text.Trim(), SiteLessons.Context, StringComparison.OrdinalIgnoreCase) ?
                    SiteLessons.Context : GameNotes.Name(games.Text);
                if (name.Length == 0) { output.Text = "Choose a game or type its name. Open it here to see its blueprints."; UpdateActions(); return; }
                if (!MayLeave()) { games.Text = game; return; }
                // A missing or damaged file in the new game must never leave an editable
                // graph, title or job handle from the previous game.
                loading = true;
                dirty = false;
                original = savedName = null;
                title.Text = raw.Text = "";
                page = null;
                graph = null;
                pages.Items.Clear();
                list.Items.Clear();
                canvas.ResetView();
                Inspect(null);
                ClearPictures();
                SourceMode(false);
                loading = false;
                if (game != name || screenExamples != null && !screenExamples.Current(name)) screenExamples = null;
                game = games.Text = name;
                siteBook = null;
                catalog = null;
                presets.Items.Clear();
                presets.Items.AddRange(SiteMode ? new[] { "Visible control" } : gameTemplates);
                presets.SelectedIndex = 0;
                gameLabel.Text = SiteMode ? "APP" : "GAME";
                if (!SiteMode) guide.Text = "Drop an image or drag a card. Click an output, then an input. Right-click a pin to disconnect.";
                previousCard.Visible = forgetCard.Visible = clearFeedback.Visible = SiteMode;
                run.Text = SiteMode ? "Enable" : "Run";
                dry.Text = SiteMode ? "Check" : "Dry try";
                addNode.Text = SiteMode ? "+ Step" : "+ Add node";
                remove.Text = SiteMode ? "Remove step" : "Remove node";
                foreach (Control gameOnly in new Control[] { addApp, controls, notes, gameInfo, gameLists, addImage, json, stop, versions })
                    gameOnly.Visible = !SiteMode;
                Arrange();
                if (SiteMode && !preview)
                {
                    if (!SiteLessons.Private) { output.Text = "Open this library in private after watching stops."; UpdateActions(); return; }
                    try { siteBook = new SiteLessons(SkillsPaths.Data); }
                    catch (Exception) { output.Text = "Cannot read the private control library. Check the profile folder."; UpdateActions(); return; }
                }
                catalog = SiteMode ? SkillsScreen.SiteCatalog() : preview ? SkillsScreen.Shipped(true) : SkillsTool.DesktopCatalog(game);
                if (catalog == null) { output.Text = "The node catalogue is unavailable."; UpdateActions(); return; }
                palette.Clear();
                if (!SiteMode) palette.AddRange(SkillsNodes.BuiltIn.Values);
                if (SiteMode) palette.Add(catalog.Find("site_step"));
                else palette.AddRange(catalog.Nodes.Values);
                palette.Sort((a, b) => string.Compare(a.Group + a.Title, b.Group + b.Title, StringComparison.OrdinalIgnoreCase));
                search.Clear();
                FilterNodes();
                RefreshList(null);
                SiteLessons.Entry example = siteBook == null ? null : siteBook.Example();
                if (example != null)
                {
                    OpenSiteDraft(example, example.Replaces == null ? null : siteBook.Named(example.Name));
                }
                else if (SiteMode && preview) CreateGraph(0);
                else if (preview)
                {
                    CreateGraph(1);
                    if (graph != null)
                    {
                        savedName = title.Text;
                        original = GraphText();
                        UpdateActions();
                    }
                }
                else if (list.Items.Count > 0) list.SelectedIndex = 0;
                else CreateGraph(0);
            }

            private void OpenSiteDraft(SiteLessons.Entry example, SiteLessons.Entry saved)
            {
                if (example.Replaces != null && (saved == null || saved.Graph() != example.Replaces))
                {
                    output.Text = "The saved blueprint changed. Open its latest version before correcting it.";
                    UpdateActions();
                    return;
                }
                if (!ReadGraph(example.Graph(), example.Name)) return;
                original = example.Replaces;
                savedName = original == null ? null : example.Name;
                bool added = saved != null && example.Transitions().Length == saved.Transitions().Length + 1;
                if (added)
                {
                    Inspect(page.Node(example.Transitions().Length));
                    canvas.Reveal(positions[selected]);
                }
                else if (saved != null && saved.More != null && example.More != null)
                    for (int i = 0; i < Math.Min(saved.More.Length, example.More.Length); i++)
                        if (saved.More[i].Label != example.More[i].Label || saved.More[i].Evidence != example.More[i].Evidence)
                        {
                            Inspect(page.Node(i + 2));
                            canvas.Reveal(positions[selected]);
                            break;
                        }
                output.Text = example.IsSearch ? "Review the host and search parameter. Save leaves this card paused. Enable separately to reuse the Search field and button." :
                    original == null ? "Review your example, save it, then enable it for requests." :
                    (added ? "Review the added step." : "Review the corrected step.") +
                    " Save replaces and pauses the original. Change the name to keep both.";
                Changed();
            }

            private void FilterNodes()
            {
                types.BeginUpdate();
                types.Nodes.Clear();
                var groups = new Dictionary<string, TreeNode>();
                string query = search.Text.Trim();
                int matches = 0;
                TreeNode first = null;
                foreach (SkillsDef def in palette)
                {
                    string group = string.IsNullOrEmpty(def.Group) ? "Other" : def.Group;
                    if ((group + " " + def.Title + " " + def.Type).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    TreeNode parent;
                    if (!groups.TryGetValue(group, out parent))
                    {
                        groups[group] = parent = types.Nodes.Add(group);
                        parent.ForeColor = GoldInk;
                    }
                    TreeNode item = parent.Nodes.Add(def.Title ?? def.Type);
                    item.Tag = def;
                    item.ToolTipText = def.About;
                    if (first == null || query.Length == 0 && def.Type == "seen") first = item;
                    matches++;
                }
                foreach (TreeNode group in types.Nodes)
                {
                    group.Text += "  " + group.Nodes.Count;
                    if (query.Length > 0) group.Expand();
                }
                if (first != null) { first.Parent.Expand(); types.SelectedNode = first; }
                types.EndUpdate();
                find.Text = "FIND NODE  /  " + matches;
                UpdateActions();
            }

            private void RefreshList(string select)
            {
                loading = true;
                list.Items.Clear();
                list.Items.AddRange(SiteMode ? (siteBook == null ? new string[0] : siteBook.Names()) :
                    preview ? new[] { "React to cue" } : SkillsTool.GraphNames(game));
                if (select != null) list.SelectedIndex = list.FindStringExact(select);
                loading = false;
            }

            // Keep the draft until the trial passes and the user agrees to discard it.
            // A file picker can keep the modal loop alive. Blank private windows immediately.
            private static void EndExampleView(Form dialog)
            {
                if (dialog == null || dialog.IsDisposed) return;
                foreach (Control control in dialog.Controls) control.Visible = false;
                if (dialog.TopLevel) dialog.DialogResult = DialogResult.Cancel;
                else dialog.Close();
            }

            private SkillsExamples screenExamples;

            private bool EditScreens(Form owner, bool compare, Action<Form> picture = null, string checkFile = null, Action<Form> contrast = null,
                SkillsExamples trial = null, string trialRule = null)
            {
                if (trial == null && (screenExamples == null || !screenExamples.Current(game))) screenExamples = SkillsExamples.Screens(game);
                var book = trial ?? screenExamples;
                if (book == null) return false;
                using (var dialog = new FramedWindow())
                using (var timer = new Clock.Ticker("example recognition") { Interval = 150 })
                {
                    dialog.Text = trial == null ? "Screen examples" : "Test draft";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.ShowInTaskbar = false;
                    dialog.ClientSize = new Size(P(678), P(500));
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    Func<string, int, int, int, Color, Button> button = (label, x, y, w, colour) =>
                    {
                        var control = DialogButton(label, 0, 0, w, colour);
                        Theme(control, colour);
                        put(control, x, y, w, 32);
                        return control;
                    };
                    put(Caption("PRIVATE EXAMPLES   /   " + game), 18, 8, 642, 24);
                    string instructions = trialRule ?? "Drop a screenshot in each box or type the words. Fix reading errors before adding an example.";
                    var hint = Caption(instructions);
                    hint.ForeColor = Ink;
                    put(hint, 18, 36, 642, 47);
                    put(Caption("Words before"), 18, 86, 168, 30);
                    put(Caption("All words after"), 346, 86, 168, 30);
                    var before = Box("Words before the action");
                    var after = Box("Words after the action");
                    foreach (var box in new[] { before, after })
                    {
                        box.Multiline = true;
                        box.AllowDrop = true;
                    }
                    put(before, 18, 124, 314, 73);
                    WatchText(before);
                    put(after, 346, 124, 314, 73);
                    WatchText(after);
                    var left = button("Read image", 193, 84, 139, GoldInk);
                    var right = button("Read image", 521, 84, 139, GoldInk);
                    var mode = Picker("Action in this example");
                    mode.Items.AddRange(new[] { "Tap a key", "Wait" });
                    mode.SelectedIndex = 0;
                    put(mode, 18, 212, 162, 28);
                    put(Caption("Key"), 195, 210, 45, 30);
                    var key = Box("Single key");
                    key.MaxLength = 5;
                    put(key, 241, 212, 91, 28);
                    var add = button("Add example", 496, 208, 164, GoldInk);
                    var count = Caption("");
                    put(count, 18, 253, 636, 26);
                    var rows = new ListBox { BackColor = InputWell, ForeColor = Ink, AccessibleName = "Examples in this editor",
                        BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, HorizontalScrollbar = true };
                    put(rows, 18, 282, 642, 96);
                    var note = Caption(trial == null ?
                        "No capture or input. Only reviewed words and keys stay in this editor. Closing it, changing games or going public ends access." :
                        "Use a new Tap and a Wait that would fool the saved trigger. These private examples only test the draft. No input or credit.");
                    note.ForeColor = Muted;
                    put(note, 18, 384, 640, 54);
                    var remove = button("Remove", 18, 448, 108, Danger);
                    var clear = button("Clear all", 136, 448, 105, Danger);
                    var close = button("Close", 361, 448, 106, Rule);
                    var use = button(trial != null ? "Test draft" : compare ? "Compare" : "Use examples", 477, 448, 183, Gold);
                    System.Threading.Tasks.Task<string> reading = null;
                    TextBox target = null;
                    Action controls = delegate
                    {
                        bool ready = reading == null;
                        bool tap = mode.SelectedIndex == 0;
                        mode.Enabled = left.Enabled = add.Enabled = ready;
                        right.Enabled = key.Enabled = ready && tap;
                        before.ReadOnly = !ready;
                        after.ReadOnly = !ready || !tap;
                        remove.Enabled = ready && rows.SelectedIndex >= 0;
                        clear.Enabled = ready && book.ScreenCount > 0;
                        use.Enabled = ready && (compare ? book.ScreenCount > 0 : book.Taps.Count > 0);
                    };
                    Action<string> refresh = message =>
                    {
                        hint.Text = trial != null ? message : book.Question(book.Taps.Count == 0 ? null : book.Taps[0]) ?? message;
                        rows.Items.Clear();
                        for (int i = 0; i < book.ScreenCount; i++) rows.Items.Add(book.DescribeScreen(i));
                        count.Text = "EXAMPLES   /   " + book.ScreenCount + " of 32";
                        controls();
                    };
                    Func<bool> current = () => (trial != null || book == screenExamples) && book.Current(game);
                    Action<TextBox, string> read = (box, path) =>
                    {
                        if (reading != null || path == null || !current() || box.ReadOnly) return;
                        target = box;
                        hint.Text = "Reading local text...";
                        reading = System.Threading.Tasks.Task.Run(() => SkillsImages.ExampleWords(path));
                        controls();
                    };
                    Action<TextBox> browse = box =>
                    {
                        if (preview || !current()) return;
                        using (var pick = new OpenFileDialog { Title = "Choose a local screen or crop (8 MiB, 4096 pixels per side)",
                            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp", RestoreDirectory = true, DereferenceLinks = false })
                            if (pick.ShowDialog(dialog) == DialogResult.OK) read(box, pick.FileName);
                    };
                    left.Click += delegate { browse(before); };
                    right.Click += delegate { browse(after); };
                    foreach (var field in new[] { before, after })
                    {
                        var box = field;
                        box.DragEnter += (sender, e) => e.Effect = current() && !box.ReadOnly && FileDropped(e) != null ?
                            DragDropEffects.Copy : DragDropEffects.None;
                        box.DragDrop += (sender, e) => read(box, FileDropped(e));
                    }
                    mode.SelectedIndexChanged += delegate
                    {
                        if (mode.SelectedIndex == 1) { key.Clear(); after.Clear(); }
                        hint.Text = mode.SelectedIndex == 1 ? "Show a similar screen where I should leave the controls alone." :
                            "Give me one key and a new result. Include any trigger word that stayed visible.";
                        controls();
                    };
                    add.Click += delegate
                    {
                        if (!current() || reading != null) return;
                        bool tap = mode.SelectedIndex == 0;
                        string message;
                        if (tap && string.IsNullOrWhiteSpace(key.Text)) { hint.Text = "Which key did you tap? Select Wait if there was no action."; return; }
                        if (book.AddScreen(game, before.Text, tap ? key.Text : "", after.Text, out message))
                        {
                            before.Clear();
                            after.Clear();
                            key.Clear();
                            refresh(message);
                        }
                        else hint.Text = message;
                    };
                    rows.SelectedIndexChanged += delegate { controls(); };
                    remove.Click += delegate { if (current() && rows.SelectedIndex >= 0) book.RemoveScreen(rows.SelectedIndex); refresh(instructions); };
                    clear.Click += delegate
                    {
                        if (!current()) return;
                        while (book.ScreenCount != 0) book.RemoveScreen(0);
                        before.Clear();
                        after.Clear();
                        key.Clear();
                        refresh(instructions);
                    };
                    close.Click += delegate { dialog.Close(); };
                    use.Click += delegate { if (current() && reading == null) dialog.DialogResult = DialogResult.OK; };
                    refresh(instructions);
                    timer.Tick += delegate
                    {
                        if (!current())
                        {
                            EndExampleView(dialog);
                            if (owner != this) EndExampleView(owner);
                            return;
                        }
                        if (reading == null || !reading.IsCompleted) return;
                        string words = reading.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? reading.Result : null;
                        reading = null;
                        controls();
                        if (string.IsNullOrEmpty(words)) hint.Text = "No usable words read. Try a local crop or type the words.";
                        else
                        {
                            target.Text = words;
                            hint.Text = words.Length > 300 ? "Keep only the relevant words, up to 300 characters." :
                                "Keep trigger words that are still visible after the tap. Remove unrelated text before adding.";
                        }
                    };
                    timer.Start();
#if CHECKS
                    if (preview && trial != null) dialog.Shown += delegate
                    {
                        if (book.ScreenCount == 0)
                        {
                            before.Text = "forge kiln";
                            after.Text = "complete";
                            key.Text = "e";
                            add.PerformClick();
                            mode.SelectedIndex = 1;
                            before.Text = "ready kiln";
                            add.PerformClick();
                            before.Text = "forge stopped";
                            add.PerformClick();
                        }
                        else
                        {
                            rows.SelectedIndex = 0;
                            remove.PerformClick();
                        }
                        if (!use.Enabled) { dialog.Close(); return; }
                        use.PerformClick();
                    };
                    if (picture != null) dialog.Shown += delegate
                    {
                        foreach (string side in new[] { "east", "north" })
                        {
                            before.Text = "gate signal " + side;
                            after.Text = "opened";
                            key.Text = "r";
                            add.PerformClick();
                        }
                        string question = hint.Text;
                        if (rows.Items.Count != 2 ||
                            Regex.Replace(rows.Items[0].ToString(), @"\s+", " ") != "R / gate signal north -> opened" ||
                            Regex.Replace(rows.Items[1].ToString(), @"\s+", " ") != "R / gate signal east -> opened" ||
                            Regex.IsMatch(question, @"[^\x20-\x7e]"))
                            throw new Exception("Check the keyboard characters in Screen examples.");
                        if (!question.Contains("gate") || !question.Contains("signal")) { dialog.Close(); return; }
                        contrast(dialog);
                        mode.SelectedIndex = 1;
                        before.Text = "signal west";
                        add.PerformClick();
                        if (hint.Text == question) { dialog.Close(); return; }
                        rows.SelectedIndex = 0;
                        remove.PerformClick();
                        if (hint.Text != question) { dialog.Close(); return; }
                        clear.PerformClick();
                        if (hint.Text != instructions) { dialog.Close(); return; }
                        before.Text = "ready shop";
                        mode.SelectedIndex = 1;
                        add.PerformClick();
                        mode.SelectedIndex = 0;
                        before.Text = "ready forge north";
                        after.Text = "etched";
                        key.Text = "e";
                        add.PerformClick();
                        after.Text = "etched";
                        key.Text = "e";
                        read(before, checkFile);
                        timer.Tick += delegate
                        {
                            if (reading != null) return;
                            timer.Stop();
                            dialog.ActiveControl = null;
                            picture(dialog);
                            add.PerformClick();
                            if (book.ScreenCount != 3 || !use.Enabled) { dialog.Close(); return; }
                            use.PerformClick();
                        };
                    };
#endif
                    return dialog.ShowDialog(owner) == DialogResult.OK && current();
                }
            }

            private void Example(Action<Form> picture)
            {
                string draft = null, result = null;
                var examples = new SkillsExamples();
                SkillsExamples.Tap sample = null;
                string profile = SkillsPaths.Data;
                int session = SkillsExamples.Generation;
                Func<bool> privateView = () => preview || profile == SkillsPaths.Data && SkillsExamples.Private && session == SkillsExamples.Generation;
                if (!privateView()) { output.Text = "Review examples in private after watching stops."; return; }
                using (var privacyCheck = new Clock.Ticker("example privacy") { Interval = 150 })
                using (var dialog = new FramedWindow())
                {
                    privacyCheck.Tick += delegate { if (!privateView()) EndExampleView(dialog); };
                    privacyCheck.Start();
                    dialog.Text = "Learn from an example";
                    dialog.Font = Font;
                    dialog.ForeColor = Ink;
                    dialog.BackColor = PanelBase;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.ShowInTaskbar = false;
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.ClientSize = new Size(P(600), P(432));
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    var source = Picker("Example source");
                    var cue = Picker("Visible word before the tap");
                    var after = Picker("Expected new word");
                    cue.DropDownStyle = after.DropDownStyle = ComboBoxStyle.DropDown;
                    TextBox key = Box("Tap"), failure = Box("Failure word"), avoid = Box("When to leave the controls alone");
                    key.MaxLength = 5;
                    cue.MaxLength = after.MaxLength = failure.MaxLength = 40;
                    avoid.MaxLength = 200;
                    var info = Caption("Show me a single tap and its visible result. Which words tell me when to act and when to wait?");
                    info.ForeColor = Ink;
                    var read = DialogButton("Load recent taps", 0, 0, 150, GoldInk);
                    var test = DialogButton("Test and draft", 0, 0, 150, Gold);
                    var cancel = DialogButton("Cancel", 0, 0, 90, Rule);
                    Theme(read, GoldInk);
                    Theme(test, Gold);
                    Theme(cancel, Rule);
                    put(Caption("EXAMPLE   /   " + game), 20, 8, 560, 25);
                    put(source, 20, 39, 368, 28);
                    put(read, 398, 36, 182, 32);
                    put(Caption("Word before the tap"), 20, 78, 266, 24);
                    put(Caption("Key to tap"), 308, 78, 272, 24);
                    put(cue, 20, 105, 272, 28);
                    put(key, 308, 105, 272, 28);
                    put(Caption("New word on success"), 20, 139, 270, 24);
                    put(Caption("Word on failure"), 308, 139, 270, 24);
                    put(after, 20, 166, 272, 28);
                    put(failure, 308, 166, 272, 28);
                    put(Caption("Similar screen where I should do nothing   /   words separated by spaces"), 20, 202, 560, 25);
                    put(avoid, 20, 231, 560, 28);
                    put(info, 20, 261, 560, 63);
                    var privacy = Caption("Only the three words and key go in the draft. No input is sent. Save starts paused.");
                    privacy.ForeColor = Muted;
                    put(privacy, 20, 321, 560, 43);
                    put(cancel, 306, 378, 104, 34);
                    put(test, 420, 378, 160, 34);
                    cancel.DialogResult = DialogResult.Cancel;
                    dialog.CancelButton = cancel;
                    var screens = DialogButton("Screen examples", 0, 0, 202, GoldInk);
                    Theme(screens, GoldInk);
                    put(screens, 20, 378, 202, 34);
                    source.Items.Add("Enter an example or correction");
                    source.SelectedIndex = 0;
                    source.SelectedIndexChanged += delegate
                    {
                        if (!privateView()) { dialog.DialogResult = DialogResult.Cancel; return; }
                        sample = source.SelectedIndex > 0 ? examples.Taps[source.SelectedIndex - 1] : null;
                        key.ReadOnly = sample != null;
                        cue.Items.Clear();
                        after.Items.Clear();
                        cue.Text = after.Text = key.Text = failure.Text = avoid.Text = "";
                        info.ForeColor = Ink;
                        if (sample == null) { info.Text = "Which words distinguish the right moment from a similar screen?"; return; }
                        key.Text = sample.Key;
                        cue.Items.AddRange(sample.Before);
                        after.Items.AddRange(sample.NewWords);
                        if (sample.Legacy)
                        {
                            info.Text = "Older watch. I can't rule out a held modifier. Check the key and choose the words yourself, or record a fresh example.";
                            return;
                        }
                        if (sample.Incomplete)
                        {
                            info.Text = "I can't tell which words disappeared. Choose the words yourself or record a fresh example.";
                            return;
                        }
                        int starts, results;
                        cue.Text = examples.Suggest(sample, false, out starts) ?? "";
                        after.Text = examples.Suggest(sample, true, out results) ?? "";
                        info.Text = starts == 0 ? examples.Question(sample) ?? "Several things could explain that tap. Which visible word told you to act?" :
                            results == 0 ? "What changed when it worked? Choose the new word that shows the result." :
                            "I saw this cue on " + starts + " tap(s) and the change on " + results + ". Did it work? Check the words and tell me when to wait.";
                    };
                    Action resetSources = delegate
                    {
                        source.SelectedIndex = 0;
                        while (source.Items.Count > 1) source.Items.RemoveAt(1);
                        sample = null;
                    };
                    screens.Click += delegate
                    {
                        if (!privateView()) { dialog.Close(); return; }
                        bool used = EditScreens(dialog, false);
                        if (!privateView()) { dialog.Close(); return; }
                        if (!used)
                        {
                            if (examples == screenExamples) resetSources();
                            return;
                        }
                        resetSources();
                        examples = screenExamples;
                        for (int i = 0; i < examples.Taps.Count; i++)
                            source.Items.Add("Screen tap " + (i + 1) + "   /   " + examples.Taps[i].Key.ToUpperInvariant());
                        read.Enabled = !preview;
                        source.SelectedIndex = 1;
                        if (examples.ScreenCount > examples.Taps.Count && cue.Text.Length != 0)
                            info.Text = "Check the trigger and result. Supply the failure word. Your Wait examples already cover when to leave the controls alone.";
                    };
                    var suggestion = preview ? null : SkillsExamples.Take(game);
                    if (suggestion != null)
                    {
                        cue.Text = suggestion.Cue;
                        key.Text = suggestion.Key;
                        after.Text = suggestion.Change;
                        if (suggestion.RouteFailure != null)
                        {
                            failure.Text = suggestion.RouteFailure;
                            info.Text = "My idea. Other routes were blocked and I saw this shortcut twice. Check the expected word and add a similar screen where I should wait.";
                        }
                        else info.Text = "I picked these words from your example. Did I understand it? Correct them here, then tell me what failure looks like and when to wait.";
                    }
                    read.Enabled = !preview && privateView();
                    read.Click += delegate
                    {
                        if (!privateView()) { dialog.DialogResult = DialogResult.Cancel; return; }
                        int skipped;
                        var found = SkillsExamples.OpenWatch(game, false, out skipped);
                        if (!privateView()) { dialog.DialogResult = DialogResult.Cancel; return; }
                        if (found == null)
                        {
                            info.Text = skipped > 0 ? SkillsExamples.BusyNotice(skipped) + " Enter the key and words here or show me a simpler view." :
                                "No usable single taps from a completed local watch. Enter an example here. This won't start recording.";
                            return;
                        }
                        resetSources();
                        examples = found;
                        read.Enabled = false;
                        for (int i = 0; i < examples.Taps.Count; i++)
                            source.Items.Add("Local tap " + (i + 1) + "   /   " + examples.Taps[i].Key.ToUpperInvariant() + (i == 0 ? "   /   most recent" : ""));
                        info.Text = skipped > 0 ? SkillsExamples.BusyNotice(skipped) + " Choose a remaining tap or enter your own example." :
                            "Choose a local tap from the list. I can suggest words, but only you can confirm what worked.";
                        source.DroppedDown = true;
                    };
                    test.Click += delegate
                    {
                        if (!privateView()) { dialog.DialogResult = DialogResult.Cancel; return; }
                        draft = examples.Draft(catalog, game, sample, cue.Text.Trim().ToLowerInvariant(), key.Text.Trim().ToLowerInvariant(),
                            after.Text.Trim().ToLowerInvariant(), failure.Text.Trim().ToLowerInvariant(), avoid.Text.Trim().ToLowerInvariant(), out result);
                        if (draft == null) { info.Text = result; info.ForeColor = Coral; return; }
                        dialog.DialogResult = DialogResult.OK;
                    };
#if CHECKS
                    if (picture != null) dialog.Shown += delegate
                    {
                        cue.Text = "ready";
                        key.Text = "e";
                        after.Text = "etched";
                        failure.Text = "missing";
                        avoid.Text = "ready missing";
                        dialog.ActiveControl = null;
                        picture(dialog);
                        test.PerformClick();
                        if (draft == null) dialog.DialogResult = DialogResult.Cancel;
                    };
#endif
                    if (dialog.ShowDialog(this) != DialogResult.OK || draft == null) return;
                }
                if (!privateView() || !MayLeave() || !privateView() || !ReadGraph(draft, "Worked example")) return;
                savedName = original = null;
                loading = true;
                list.SelectedIndex = -1;
                loading = false;
                output.Text = result;
                Changed();
            }

#if CHECKS
            internal void CheckResults(Action<Form> picture, Action<Form> longest = null)
            {
                var before = GraphText();
                ShowResults(null, picture, longest);
                if (sheet != null || !viewport.Visible || reading.Visible || GraphText() != before)
                    throw new Exception("Leaving Results lost the graph.");
            }
            internal void CheckLists(Action<Form> picture) { ListEditor(picture); }
            internal void CheckOlderLists(Action<Form> picture) { OlderLists(this, picture); }
            internal void CheckGameInfo(Action<Form> picture) { GameInfo(picture); }

            internal void CheckGamePages(string folder, Action<Form> keysPicture, Action<Form> goalPicture)
            {
                string old = SkillsPaths.Data, oldNotes = GameNotes.Folder, originalGraph = GraphText();
                Size size = ClientSize;
                try
                {
                    string profile = Path.Combine(folder, "private-pages-" + Guid.NewGuid().ToString("N"));
                    SkillsPaths.Data = profile;
                    GameNotes.Folder = Path.Combine(profile, "games");
                    if (!preview || sheet != null || SiteMode || !controls.Enabled || !notes.Enabled)
                        throw new Exception("Private game pages unavailable.");
                    controls.PerformClick();
                    if (sheet == null || sheet.TopLevel || currentTab != controls) throw new Exception("Controls left the editor.");
                    var draft = (TextBox)sheet.Controls["draft"];
                    draft.AppendText("## Movement\r\nMove left = A\r\nMove right = D\r\nJump = Space\r\n\r\n## Inventory\r\nInspect = Ctrl+E");
                    if (!sheet.Controls["summary"].Text.Contains("Ctrl+E") || GameNotes.Controls(game) != "")
                        throw new Exception("Binding preview changed saved controls.");
                    notes.PerformClick();
                    if (currentTab != controls || !sheet.Controls["feedback"].Text.Contains("Discard"))
                        throw new Exception("Switched away from an unsaved binding.");
                    ((Button)sheet.Controls["save"]).PerformClick();
                    if (!GameNotes.Controls(game).Contains("Jump = Space") || !sheet.Controls["summary"].Text.Contains("Inventory"))
                        throw new Exception("Binding group or saved controls lost.");
                    ActiveControl = null;
                    keysPicture(this);
                    notes.PerformClick();
                    if (sheet == null || currentTab != notes) throw new Exception("Controls stayed over the goals.");
                    draft = (TextBox)sheet.Controls["draft"];
                    draft.Text = "- Goal: Find the river crossing.\r\n- Goal done: Find the river crossing.\r\n- Goal: Repair the bridge.\r\n\r\n- Watched the player: The gate opened beside the waterwheel.";
                    if (sheet.Controls["summary"].Text != "Repair the bridge" || GameNotes.PreviousGoal(game) != null)
                        throw new Exception("Draft goal reached a campaign.");
                    ((Button)sheet.Controls["save"]).PerformClick();
                    if (GameNotes.PreviousGoal(game) != "Repair the bridge") throw new Exception("Goal preview and campaign differ.");
                    ActiveControl = null;
                    goalPicture(this);
                    draft.AppendText("\r\n- Goal: Cross the bridge.");
                    GameNotes.Learn(game, "The gate only opens at night.");
                    ((Button)sheet.Controls["save"]).PerformClick();
                    if (!sheet.Controls["feedback"].Text.Contains("Reload") || GameNotes.PreviousGoal(game) != "Repair the bridge")
                        throw new Exception("Overwrote a more recent discovery.");
                    ((Button)sheet.Controls["reload"]).PerformClick();
                    if (!draft.Text.Contains("at night") || draft.Text.Contains("Cross the bridge")) throw new Exception("Note reload lost evidence.");
                    ClientSize = new Size(P(715), P(490));
                    if (!navigation.ClientRectangle.Contains(notes.Bounds) || !reading.HorizontalScroll.Visible)
                        throw new Exception("Lost note navigation at reduced size.");
                    ClientSize = size;
                    draft.AppendText("\r\n- Goal: Never save this.");
                    SkillsPaths.Data = profile + "-different";
                    var stale = sheet;
                    ((Button)sheet.Controls["save"]).PerformClick();
                    if (!stale.IsDisposed || sheet != null || GameNotes.PreviousGoal(game) != "Repair the bridge")
                        throw new Exception("A stale note survived a profile switch.");
                    SkillsPaths.Data = profile;
                    controls.PerformClick();
                    ((TextBox)sheet.Controls["draft"]).AppendText("\r\nMap = M");
                    SkillsExamples.EndPrivateReview();
                    ((Button)sheet.Controls["reload"]).PerformClick();
                    if (sheet != null || GameNotes.Controls(game).Contains("Map = M") || GraphText() != originalGraph)
                        throw new Exception("Expired controls survived or changed the graph.");
                }
                finally
                {
                    ClientSize = size;
                    SkillsPaths.Data = old;
                    GameNotes.Folder = oldNotes;
                    LeaveSheet();
                }
            }
            internal void CheckExample(Action<Form> picture)
            {
                search.Clear();
                presets.SelectedIndex = 4;
                Example(picture);
                if (!dirty || savedName != null || run.Enabled || graph.Lesson == null || graph.Lesson[1] != "word:etched")
                    throw new Exception("The example didn't open as an unsaved lesson. " + output.Text);
            }
#endif

            private void CreateGraph(int preset)
            {
                const string empty = @"{""pages"":[{""name"":""Main"",""nodes"":[],""wires"":[]}]}";
                string text = empty, name = "New blueprint";
                if (SiteMode || preset > 0)
                {
                    string resource = "Neon.Blueprints." + (SiteMode ? "site-label" : preset == 1 ? "label" : preset == 2 ? "colour" : preset == 5 ? "visit-result" : "visit") + ".graph.json";
                    using (var stream = typeof(GameBlueprints).Assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null) { output.Text = "This template isn't installed."; return; }
                        using (var reader = new System.IO.StreamReader(stream)) text = reader.ReadToEnd();
                    }
                    string reason;
                    name = SkillsData.Text(SkillsData.Field(SkillsData.Read(text, SkillsTool.FileMost, out reason), "name"));
                }
                if (!ReadGraph(text, name)) return;
                original = savedName = null;
                loading = true;
                list.SelectedIndex = preview && preset == 1 ? 0 : -1;
                loading = false;
                output.Text = SiteMode ? "Enter the host or app process and the visible labels. With the page in front, say \"Use my listen blueprint\" after enabling this card." :
                    preset == 1 ? "Set your detector label and the key to tap. Dry try tests the graph without sending input." :
                    preset == 2 ? "Choose a screen region and colour. The stop node ends this blueprint only." :
                    preset == 5 ? "Drop the expected new result on #11. Check click #10 and the key. Leaving starts the timer, not the result." :
                    preset == 3 ? "Add two unique landmarks, a prompt and a departure image. Edit the keys and times before saving." :
                    "Add an event node first, or choose a template on the left. Run applies only to an authorised game job.";
                UpdateActions();
            }

            private void SelectGraph()
            {
                string name = list.SelectedItem as string;
                if (name == null || preview) return;
                if (MayLeave())
                {
                    if (SiteMode && !PrivateLibrary()) return;
                    string text = SiteMode ? siteBook.Named(name).Graph() : SkillsTool.GraphText(game, name);
                    if (text == null) output.Text = "Couldn't read this blueprint. The current draft is unchanged.";
                    else if (ReadGraph(text, name))
                    {
                        savedName = name;
                        reviewProfile = SkillsPaths.Data;
                        original = text;
                        UpdateActions();
                        ActionOnGraph("review");
                        return;
                    }
                }
                loading = true;
                list.SelectedIndex = savedName == null ? -1 : list.FindStringExact(savedName);
                loading = false;
            }

            private bool ReadGraph(string text, string name)
            {
                string reason;
                SkillsGraph parsed = SkillsGraph.Load(text, catalog, out reason);
                if (parsed == null || parsed.Pages.Count == 0) { output.Text = reason ?? "This graph has no pages."; return false; }
                var fieldsByPage = SkillsData.Read(text, SkillsTool.FileMost, out reason);
                if (fieldsByPage == null) { output.Text = reason; return false; }
                // Showing the canvas can paint synchronously. Retire the old page
                // before replacing its coordinates and lay out the new cards first.
                page = null;
                data = fieldsByPage;
                graph = parsed;
                originals.Clear();
                positions.Clear();
                loading = true;
                title.Text = name;
                pages.Items.Clear();
                for (int p = 0; p < graph.Pages.Count; p++)
                {
                    SkillsPage part = graph.Pages[p];
                    pages.Items.Add(part.Name.Length > 0 ? part.Name : "Page " + (p + 1));
                    object[] nodes = SkillsData.Items(SkillsData.Field(SkillsData.Fields(SkillsData.Items(data["pages"])[p]), "nodes"));
                    for (int i = 0; i < part.Nodes.Count; i++)
                    {
                        SkillsNode n = part.Nodes[i];
                        var fields = originals[n] = SkillsData.Fields(nodes[i]);
                        positions[n] = fields.ContainsKey("x") && fields.ContainsKey("y") ?
                            new Point(Coord(fields["x"]), Coord(fields["y"])) : FreePosition(i);
                    }
                }
                pages.SelectedIndex = 0;
                dirty = loading = false;
                SelectPage();
                SourceMode(false);
                return true;
            }

            private static int Coord(object value) { return (int)Math.Min(100000, Math.Max(0, SkillsData.Zeroed(value))); }
            private static Point FreePosition(int index) { return new Point(22 + index % 3 * 202, 22 + index / 3 * 210); }

            private string GraphText()
            {
                data["name"] = title.Text;
                for (int i = 0; i < graph.Pages.Count; i++)
                {
                    SkillsPage part = graph.Pages[i];
                    var fields = SkillsData.Fields(SkillsData.Items(data["pages"])[i]);
                    fields["nodes"] = part.Nodes.ConvertAll(n => originals[n]).ToArray();
                    fields["wires"] = part.Wires.ConvertAll(w => new { from = new object[] { w.From, w.FromPin }, to = new object[] { w.To, w.ToPin } }).ToArray();
                }
                return serializer.Serialize(data);
            }

            private void ChangeSource()
            {
                if (!editing)
                {
                    if (!ValidSettings()) return;
                    raw.Text = GraphText();
                    SourceMode(true);
                }
                else if (ReadGraph(raw.Text, title.Text)) { Changed(); output.Text = "JSON applied to the draft. Save to check and keep it."; }
            }

            private void SourceMode(bool source)
            {
                editing = raw.Visible = back.Visible = source;
                canvas.Visible = properties.Visible = nodeTitle.Visible = !source;
                remove.Visible = !source;
                json.Text = source ? "Apply" : "JSON";
                if (source) raw.BringToFront();
                UpdateActions();
            }

            private bool PrivateLibrary()
            {
                if (siteBook != null && siteBook.Profile == SkillsPaths.Data && SiteLessons.Private) return true;
                output.Text = "Open Apps and sites again in the same private profile.";
                return false;
            }

            // A request follows the wires, even after cards move or a removed id is reused.
            // Account for every node and wire here. The general graph runner accepts branches.
            private List<SkillsNode> SiteOrder()
            {
                if (graph == null || graph.Pages.Count != 1 || page == null || graph.Pages[0] != page ||
                    page.Nodes.Count < 1 || page.Nodes.Count > SiteLessons.MaxSteps || page.Wires.Count != page.Nodes.Count - 1)
                    return null;
                if (page.Nodes.Count == 1 && page.Nodes[0].Type == "site_search" && page.Nodes[0].Id == 1)
                    return new List<SkillsNode> { page.Nodes[0] };
                var next = new Dictionary<int, int>();
                foreach (var wire in page.Wires)
                {
                    if (wire.FromPin != "" || wire.ToPin != "" || next.ContainsKey(wire.From)) return null;
                    next.Add(wire.From, wire.To);
                }
                var order = new List<SkillsNode>();
                int id = 1;
                do
                {
                    SkillsNode node = page.Node(id);
                    if (id <= 0 || node == null || !page.Nodes.Contains(node) || order.Contains(node) ||
                        node.Type != (id == 1 ? "site_label" : "site_step")) return null;
                    order.Add(node);
                } while (next.TryGetValue(id, out id));
                return order.Count == page.Nodes.Count ? order : null;
            }

            private SiteLessons.Entry SiteCard()
            {
                var order = SiteOrder();
                if (order == null) return null;
                var card = order[0];
                if (card.Type == "site_search")
                {
                    var method = SiteLessons.SearchDraft(((string)card.Set["destination"]).Trim().ToLowerInvariant(),
                        ((string)card.Set["query key"]).Trim());
                    method.Name = title.Text.Trim();
                    method.X = positions[card].X;
                    method.Y = positions[card].Y;
                    return method;
                }
                var more = order.Count == 1 ? null : new SiteLessons.Step[order.Count - 1];
                for (int i = 1; i < order.Count; i++)
                {
                    var step = order[i];
                    more[i - 1] = new SiteLessons.Step {
                        Label = ((string)step.Set["control label"]).Trim(), Evidence = ((string)step.Set["new label"]).Trim(),
                        X = positions[step].X, Y = positions[step].Y
                    };
                }
                return new SiteLessons.Entry {
                    Name = title.Text.Trim(), Destination = ((string)card.Set["destination"]).Trim().ToLowerInvariant(),
                    Action = ((string)card.Set["action"]).Trim(), Label = ((string)card.Set["control label"]).Trim(),
                    Evidence = ((string)card.Set["new label"]).Trim(), X = positions[card].X, Y = positions[card].Y, More = more
                };
            }

            private void PreviousCard()
            {
                if (!SiteMode || !previousCard.Enabled || dirty || !PrivateLibrary()) return;
                var current = siteBook.Named(savedName);
                SiteLessons.CardResult verdict;
                var previous = siteBook.Previous(savedName, out verdict);
                if (previous == null || current == null || current.Graph() != original)
                {
                    output.Text = "No previous version is available. Reopen Apps and sites if the library changed.";
                    return;
                }
                OpenSiteDraft(previous, current);
                if (!dirty) return;
                RefreshList(null);
                string evidence = verdict == SiteLessons.CardResult.UserFlagged || verdict == SiteLessons.CardResult.MissingStep ? "You flagged this version. " :
                    verdict == SiteLessons.CardResult.UserConfirmed ? "You confirmed this version worked earlier. " :
                    verdict == SiteLessons.CardResult.WrongItem ? "You reported a wrong item. " :
                    verdict == SiteLessons.CardResult.VerifiedSteps ? "I verified the steps. The result was unconfirmed. " : "No verdict recorded. ";
                output.Text = "Previous version for " + previous.Destination + ". " + evidence +
                    (current.Enabled ? "The saved version is still enabled. " : "The saved version is paused. ") +
                    "Save replaces and pauses it. Reopen the saved card to discard this draft.";
            }

            private void ClearFeedback()
            {
                if (preview || !SiteMode || dirty || !clearFeedback.Enabled || !PrivateLibrary()) return;
                string summary;
                var clear = siteBook.ReviewFeedback(savedName, original, out summary);
                if (clear == null)
                {
                    output.Text = "No current feedback to clear. Reopen the card if the library changed.";
                    return;
                }
                if (!DesktopNeon.Question.Ask(this, "Clear this session's feedback and timings for '" + savedName +
                    "'? This also ends any paused attempt. Both versions and any review hold stay in place.\n\n" + summary,
                    "Apps and sites", "Clear feedback", "Keep feedback")) return;
                if (!PrivateLibrary() || dirty) return;
                output.Text = clear() ? "Feedback cleared. The saved steps and any review hold are unchanged." :
                    "The card or result changed. Review it again.";
                UpdateActions();
            }

            private void ForgetCard()
            {
                if (preview || !SiteMode || !forgetCard.Enabled || dirty || !PrivateLibrary()) return;
                var saved = siteBook.Named(savedName);
                if (saved == null || saved.Graph() != original) return;
                if (!DesktopNeon.Question.Ask(this, "Forget '" + saved.Name + "' for " + saved.Destination +
                    "? This removes its saved steps, previous version and feedback. You cannot undo this.",
                    "Apps and sites", "Forget card", "Keep card")) return;
                if (!PrivateLibrary() || dirty) return;
                string problem = siteBook.Forget(saved.Name, saved.Graph());
                if (problem != null) { output.Text = problem; return; }
                RefreshList(null);
                CreateGraph(0);
                output.Text = "Card forgotten. Choose another blueprint or create a new one.";
            }

            private void SiteAction(string action)
            {
                if (!PrivateLibrary() || graph == null) return;
                var card = SiteCard();
                if (card == null) { output.Text = "Link every step once, starting at the first control. Right-click a pin to disconnect."; return; }
                string problem = card.Problem();
                if (problem != null) { output.Text = problem; return; }
                bool replace = string.Equals(card.Name, savedName, StringComparison.OrdinalIgnoreCase);
                if (action == "try")
                {
                    output.Text = card.IsSearch ? "Checked the host and query key locally. No search sent." :
                        "Checked the labels on every step locally. No input sent.";
                    return;
                }
                if (action == "review")
                {
                    string note;
                    var saved = siteBook.ForReview(savedName, out note);
                    if (saved != null && saved.IsSearch)
                    {
                        output.Text = (saved.Enabled ? "Enabled" : "Paused") + " for " + saved.Destination +
                            ". Match the Search field and button to the page address using " + saved.QueryKey +
                            ". Only an explicit request can change a search in the verified tab.";
                        return;
                    }
                    output.Text = saved == null ? "Reopen the card." : (note.Length == 0 ? "" : note + " ") +
                        (saved.Enabled ? "Enabled" : "Paused") +
                        " for " + saved.Destination + ". Start with " + saved.Label + " and check for " + saved.Evidence +
                        (saved.More == null ? "." : " before continuing. Review the remaining steps on the canvas.") +
                        (siteBook.HasPrevious(saved) ? " Previous opens the last version until Neon closes." : "");
                    return;
                }
                if (action != "save" && (!replace || dirty || action != "run" && action != "pause")) return;
                card.Enabled = action == "run";
                problem = siteBook.Save(card, replace, action != "save");
                if (problem != null) { output.Text = problem; return; }
                original = card.Graph();
                savedName = card.Name;
                ReadGraph(original, savedName);
                RefreshList(savedName);
                output.Text = card.Enabled ? "Enabled for matching requests. This card never starts a job or grants input permission." :
                    SiteLessons.NeedsReview(card, siteBook.Profile) ? "Paused. Review and save the flagged card before enabling it." :
                    siteBook.HasPrevious(card) ? "Saved and paused. Previous opens the last version for review until Neon closes." :
                    card.IsSearch ? "Saved and paused. Enable this card for future searches on this site." :
                    "Saved and paused. Enable the card when you want to use these labels.";
                UpdateActions();
            }

            private void SaveGraph()
            {
                if (preview || !ValidSettings()) return;
                if (SiteMode) { SiteAction("save"); return; }
                string name = title.Text, text = GraphText();
                bool same = string.Equals(name, savedName, StringComparison.OrdinalIgnoreCase);
                output.Text = SkillsTool.DesktopSave(game, name, text, same ? original : null);
                if (!output.Text.StartsWith("Saved reflex", StringComparison.Ordinal)) return;
                savedName = name;
                reviewProfile = SkillsPaths.Data;
                original = text;
                dirty = false;
                RefreshList(name);
                UpdateActions();
            }

            private string reviewProfile;

            private void OpenVersions()
            {
                if (preview || SiteMode || dirty || editing || savedName == null || !versions.Enabled) return;
                var item = SkillsTool.Versions.Open(reviewProfile, game, savedName, original);
                if (item == null) { output.Text = "Reopen the saved blueprint in private after watching stops."; return; }
                ShowVersions(item, null);
            }

            private string VersionSteps(string text)
            {
                string reason;
                var copy = SkillsGraph.Load(text, catalog, out reason);
                if (copy == null) return reason;
                var lines = new List<string>();
                if (copy.Lesson != null)
                {
                    lines.Add("Trigger    " + copy.Lesson[0]);
                    lines.Add("Success    " + copy.Lesson[1] + "      Failure    " + copy.Lesson[2]);
                    lines.Add("");
                }
                var source = SkillsData.Read(text, SkillsTool.FileMost, out reason);
                if (source != null)
                    foreach (var variable in SkillsData.Items(SkillsData.Field(source, "vars")))
                        lines.Add("Variable    " + serializer.Serialize(variable));
                foreach (var page in copy.Pages)
                {
                    lines.Add("Page    " + page.Name + "    (" + page.Kind + ")");
                    foreach (var node in page.Nodes)
                    {
                        var settings = new List<string>();
                        foreach (var pair in node.Set) settings.Add(pair.Key + " = " + serializer.Serialize(pair.Value));
                        lines.Add("    " + node.Id + "    " + node.Type + "    " + string.Join(",  ", settings));
                    }
                    foreach (var wire in page.Wires)
                        lines.Add("    Connect    " + wire.From + " " + wire.FromPin + "  ->  " + wire.To + " " + wire.ToPin);
                }
                return string.Join(Environment.NewLine, lines);
            }

            private void ShowVersions(SkillsTool.Versions item, Action<Form> picture, Action<Form> comparison = null, Action<Form> trialPicture = null)
            {
                if (!item.Available) return;
                var timer = new Clock.Ticker("blueprint history") { Interval = 150 };
                var dialog = new Form();
                {
                    dialog.Text = "Blueprint versions";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.ShowInTaskbar = false;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.ClientSize = new Size(P(662), P(417));
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    put(Caption("PRIVATE SESSION   /   " + item.Game + "   /   " + item.Name), 18, 10, 626, 28);
                    var listVersions = Picker("Blueprint version");
                    var texts = new List<string>();
                    Action<string, string> add = (label, text) =>
                    {
                        if (text == null || texts.Contains(text)) return;
                        texts.Add(text);
                        listVersions.Items.Add(label + (text == item.Kept ? "   /   Kept" : "") + "   /   " + SkillsLessons.Id(text).Substring(0, 10));
                    };
                    add("Saved", item.Current);
                    add("Previous", item.Previous);
                    add("Earlier version", item.Kept);
                    put(listVersions, 18, 48, 296, 30);
                    var steps = Box("Triggers, actions and connections");
                    steps.Multiline = steps.ReadOnly = true;
                    put(steps, 18, 90, 626, 177);
                    WatchText(steps);
                    var hint = Caption("");
                    hint.ForeColor = Muted;
                    put(hint, 18, 272, 626, 72);
                    Func<string, int, int, int, Color, Button> button = (label, x, y, w, colour) =>
                    {
                        var control = DialogButton(label, 0, 0, w, colour);
                        Theme(control, colour);
                        put(control, x, y, w, 36);
                        return control;
                    };
                    var screens = button("Screen examples", 470, 43, 174, GoldInk);
                    var keep = button("Keep current", 324, 43, 136, GoldInk);
                    var restore = button("Restore", 18, 360, 105, Gold);
                    var check = button("Compare taps", 131, 360, 142, GoldInk);
                    var forget = button("Forget copies", 281, 360, 141, Danger);
                    var confirm = button("Confirm", 430, 360, 106, Danger);
                    var close = button("Blueprint", 544, 360, 100, Rule);
                    var draft = button("Open draft", 448, 43, 196, Gold);
                    var test = button("Test draft", 281, 360, 141, GoldInk);
                    SkillsExamples trialBook = null;
                    SkillsExamples.Comparison compared = null;
                    bool comparing = false;
                    string pending = null;
                    Action reset = delegate
                    {
                        pending = null;
                        confirm.Visible = false;
                        comparing = false;
                        compared = null;
                        trialBook = null;
                        draft.Visible = test.Visible = false;
                        draft.Enabled = true;
                        keep.Visible = restore.Visible = forget.Visible = screens.Visible = true;
                        check.Text = "Compare taps";
                        steps.Text = VersionSteps(texts[listVersions.SelectedIndex]);
                        restore.Enabled = listVersions.SelectedIndex > 0;
                        keep.Enabled = listVersions.SelectedIndex == 0 && item.Current != item.Kept;
                        forget.Enabled = item.Kept != null || item.Previous != null;
                        hint.Text = "Keep a working version through later edits. Copies expire when you quit, stream or start teaching. Restoring holds the blueprint until you choose Run.";
                    };
                    listVersions.SelectedIndexChanged += delegate { reset(); };
                    listVersions.SelectedIndex = 0;
                    Action<SkillsExamples> compare = supplied =>
                    {
                        string message;
                        var result = SkillsExamples.Compare(item, texts[listVersions.SelectedIndex], out message, supplied);
                        if (!item.Available) { dialog.Close(); return; }
                        hint.Text = message;
                        if (result == null) return;
                        comparing = true;
                        check.Text = "Show steps";
                        steps.Text = result.Summary;
                        restore.Enabled = keep.Enabled = forget.Enabled = false;
                        keep.Visible = restore.Visible = forget.Visible = false;
                        compared = result;
                        test.Visible = draft.Visible = compared.Draft != null;
                        screens.Visible = false;
                        if (draft.Visible) hint.Text = "Test draft checks new examples without changing the trigger. Open draft makes an unsaved copy. Save starts paused.";
                    };
                    check.Click += delegate
                    {
                        if (comparing || pending != null) { reset(); return; }
                        compare(null);
                    };
                    screens.Click += delegate
                    {
                        if (pending != null) { reset(); return; }
                        if (item.Available && EditScreens(this, true) && item.Available) compare(screenExamples);
                    };
                    test.Click += delegate
                    {
                        if (!comparing || compared == null || compared.Draft == null || listVersions.SelectedIndex != 0 || !item.Available) return;
                        var edit = trialBook == null ? SkillsExamples.Screens(game) : trialBook.CopyScreens(game);
                        if (edit == null || !EditScreens(this, true, trial: edit, trialRule: compared.Rule)) return;
                        string message;
                        var result = SkillsExamples.TestDraft(item, compared, compared.FromScreens ? screenExamples : null, edit, out message);
                        if (result == null)
                        {
                            output.Text = message;
                            dialog.Close();
                            return;
                        }
                        trialBook = edit;
                        steps.Text = result.Summary();
                        hint.Text = message;
                        draft.Enabled = !result.Conflict;
                    };
                    draft.Click += delegate
                    {
                        if (!comparing || compared == null || compared.Draft == null || listVersions.SelectedIndex != 0) return;
                        string reason;
                        if (trialBook != null)
                        {
                            var trial = SkillsExamples.TestDraft(item, compared, compared.FromScreens ? screenExamples : null, trialBook, out reason);
                            if (trial == null || trial.Conflict) { output.Text = reason; dialog.Close(); return; }
                        }
                        var fresh = SkillsExamples.Compare(item, item.Current, out reason, compared.FromScreens ? screenExamples : null);
                        if (fresh == null || !fresh.SameDraft(compared) || !item.Available || reviewProfile != SkillsPaths.Data ||
                            dirty || editing || !string.Equals(item.Game, game, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(item.Name, savedName, StringComparison.OrdinalIgnoreCase) || original != item.Current)
                        {
                            output.Text = "The example or saved lesson changed. Compare again in private.";
                            dialog.Close();
                            return;
                        }
                        string label = item.Name.Substring(0, Math.Min(item.Name.Length, SkillsTool.NameMost - 6)) + " trial";
                        if (ReadGraph(fresh.Draft, label))
                        {
                            original = savedName = reviewProfile = null;
                            loading = true;
                            list.SelectedIndex = -1;
                            loading = false;
                            Changed();
                            output.Text = "Trial trigger \"" + fresh.Candidate + "\". Your saved lesson is unchanged. Check the words and save separately. Pause the original before running a trial.";
                        }
                        dialog.Close();
                    };
                    Action<string, string> ask = (action, prompt) =>
                    {
                        if (pending != null) { reset(); return; }
                        pending = action;
                        hint.Text = prompt;
                        confirm.Visible = true;
                    };
                    keep.Click += delegate { ask("keep", "Keep the saved version for this session? This replaces any earlier kept copy."); };
                    restore.Click += delegate { ask("restore", "Replace the saved blueprint with this version? The displaced version becomes Previous. Check your controls and images before using Run."); };
                    forget.Click += delegate { ask("forget", "Forget both session copies? Your saved blueprint, controls and lesson results stay in place."); };
                    close.Click += delegate { dialog.Close(); };
                    confirm.Click += delegate
                    {
                        if (pending == null) return;
                        string selected = texts[listVersions.SelectedIndex], message;
                        bool changed = item.Change(pending, selected, out message);
                        if (changed && pending == "restore" && reviewProfile == SkillsPaths.Data &&
                            string.Equals(item.Game, game, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(item.Name, savedName, StringComparison.OrdinalIgnoreCase) &&
                            original == item.Current && SkillsExamples.Private)
                        {
                            catalog = SkillsTool.DesktopCatalog(game);
                            if (ReadGraph(selected, savedName)) original = selected;
                            else message = "Restored and held. Reopen the saved blueprint.";
                            UpdateActions();
                        }
                        output.Text = message;
                        dialog.Close();
                    };
                    timer.Tick += delegate { if (!item.Available) EndExampleView(dialog); };
                    timer.Start();
                    Present(dialog, versions, timer);
#if CHECKS
                    if (preview && picture != null)
                    {
                        check.PerformClick();
                        if (!comparing || keep.Enabled || forget.Enabled || restore.Enabled || !steps.Text.Contains("forge"))
                            throw new Exception("Missing private comparison. " + hint.Text + " " + steps.Text);
                        dialog.ActiveControl = null;
                        if (comparison != null)
                        {
                            if (!draft.Visible) throw new Exception("A checked correction needs a draft control.");
                            comparison(this);
                            if (!test.Visible || test.Bounds.IntersectsWith(check.Bounds)) throw new Exception("Missing trial control.");
                            test.PerformClick();
                            if (draft.Enabled || !steps.Text.Contains("should wait") || trialBook == null || trialBook.ScreenCount != 3)
                                throw new Exception("An unsafe trial could open a draft. " + steps.Text);
                            test.PerformClick();
                            if (!draft.Enabled || !steps.Text.Contains("matched both") || trialBook.ScreenCount != 2)
                                throw new Exception("A corrected trial failed. " + steps.Text);
                            dialog.ActiveControl = null;
                            if (trialPicture != null)
                            {
                                if (!steps.Text.Contains("Example 1   /   Cue    ready kiln") ||
                                    !steps.Text.Contains("Reported    complete") || steps.Text.Contains("forge stopped"))
                                    throw new Exception("Trial details lost a row or retained a removed example.");
                                steps.SelectionStart = steps.TextLength;
                                steps.ScrollToCaret();
                                trialPicture(this);
                            }
                            draft.PerformClick();
                            if (dialog.Visible) dialog.Close();
                            return;
                        }
                        check.PerformClick();
                        if (comparing || !keep.Enabled || !steps.Text.Contains("word:complete")) throw new Exception("Step view lost.");
                        keep.PerformClick();
                        if (!confirm.Visible) throw new Exception("Keep confirmation missing.");
                        listVersions.SelectedIndex = 2;
                        if (confirm.Visible || !restore.Enabled) throw new Exception("Confirmation followed a new version.");
                        dialog.ActiveControl = null;
                        if (steps.Bounds.IntersectsWith(hint.Bounds) || listVersions.Bounds.IntersectsWith(keep.Bounds) ||
                            keep.Bounds.IntersectsWith(screens.Bounds)) throw new Exception("Version controls overlap.");
                        picture(this);
                        restore.PerformClick();
                        restore.PerformClick();
                        if (confirm.Visible) throw new Exception("Double click confirmed a restore.");
                        restore.PerformClick();
                        confirm.PerformClick();
                    }
#endif

                }
            }

#if CHECKS
            internal void CheckVersions(string folder, Action<Form> picture, Action<Form> comparison, Action<Form> screens, Action<Form> contrast, Action<Form> trialPicture)
            {
                string before = SkillsPaths.Data, notes = GameNotes.Folder;
                try
                {
                    SkillsPaths.Data = Path.Combine(folder, "versions-" + Guid.NewGuid().ToString("N"));
                    const string label = "React to cue";
                    string first = GraphText(), second = first.Replace("word:etched", "word:marked"), third = first.Replace("word:etched", "word:complete");
                    string message = SkillsTool.DesktopSave(game, label, first, null);
                    var kept = SkillsTool.Versions.Open(SkillsPaths.Data, game, label, first);
                    if (kept == null || !kept.Change("keep", first, out message)) throw new Exception(message);
                    SkillsTool.DesktopSave(game, label, second, first);
                    SkillsTool.DesktopSave(game, label, third, second);
                    var item = SkillsTool.Versions.Open(SkillsPaths.Data, game, label, third);
                    if (item == null || item.Previous != second || item.Kept != first) throw new Exception("Missing preview versions.");
                    savedName = label.ToUpperInvariant();
                    original = third;
                    reviewProfile = SkillsPaths.Data;
                    if (!ReadGraph(third, savedName)) throw new Exception("Cannot open test lesson.");
                    GameNotes.Folder = Path.Combine(SkillsPaths.Data, "games");
                    SkillsExamples.CheckWatch(game, "complete");
                    ShowVersions(item, picture, comparison, trialPicture);
                    if (!dirty || savedName != null || run.Enabled || graph.Lesson[0] != "word:forge" ||
                        SkillsTool.GraphText(game, label) != third || SkillsTool.GraphNames(game).Length != 1)
                        throw new Exception("Draft affected saved lesson or missed trigger. " + output.Text);
                    savedName = label.ToUpperInvariant();
                    original = third;
                    reviewProfile = SkillsPaths.Data;
                    if (!ReadGraph(third, savedName)) throw new Exception("Cannot reopen test lesson.");
                    ShowVersions(item, picture);
                    if (SkillsTool.GraphText(game, label) != first || original != first || graph.Lesson[1] != "word:etched")
                        throw new Exception("Confirmed restore missed disk or editor. " + output.Text);
                    string local = Path.Combine(folder, "example-words.png");
                    using (var screen = new Bitmap(650, 116))
                    using (var print = Graphics.FromImage(screen))
                    using (var type = new Font("Segoe UI", 32f))
                    {
                        print.Clear(Color.White);
                        print.DrawString("Forge Busy East", type, Brushes.Black, 24, 16);
                        screen.Save(local, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    if (!EditScreens(this, false, screens, local, contrast) || screenExamples.Taps.Count != 2)
                        throw new Exception("Cannot read local screen words.");
                    var view = SkillsTool.Versions.Open(SkillsPaths.Data, game, label, first);
                    var trial = SkillsExamples.Compare(view, first, out message, screenExamples);
                    if (trial == null || trial.Candidate != "forge" || trial.Draft == null || !trial.FromScreens ||
                        trial.Matched != 1 || trial.Missed != 1 || trial.Different != 1 || trial.Later)
                        throw new Exception("Screen corrections missing. " + (trial == null ? message : trial.Summary));
                    var sample = screenExamples.Taps[0];
                    if (screenExamples.Draft(catalog, game, sample, "forge", "e", "etched", "missing", "", out message) == null)
                        throw new Exception("Wait example lost. " + message);
                    if (screenExamples.Draft(catalog, game, screenExamples.Taps[1], "ready", "e", "etched", "missing", "", out message) != null)
                        throw new Exception("Example ignored a wait.");
                    screenExamples = null;
                }
                finally { SkillsPaths.Data = before; GameNotes.Folder = notes; }
            }
#endif

            private void ReviewGraph()
            {
                ActionOnGraph("review");
                if (preview || SiteMode || graph == null || graph.Lesson == null || dirty ||
                    original == null || reviewProfile != SkillsPaths.Data) return;
                var results = SkillsLessons.Results.Open(game, savedName, original);
                var earlier = SkillsLessons.Results.Earlier(game, savedName, original);
                if (results != null || earlier != null) ShowResults(results, null, null, earlier);
                else output.Text = "No matching results. Finish a private run with this saved lesson first. " + output.Text;
            }

            private void ShowResults(SkillsLessons.Results recent, Action<Form> picture, Action<Form> longest = null,
                SkillsLessons.Results earlier = null)
            {
                bool sample = preview && picture != null;
                bool history = !sample && recent == null;
                var results = recent ?? earlier;
                bool practice = sample && longest != null;
                if (!sample && (results == null || !results.Current)) return;
                string label = sample ? "React to cue" : savedName;
                string version = sample ? "24ab578c83" : results.Revision.Substring(0, 10);
                var timer = new Clock.Ticker("lesson review") { Interval = 150 };
                var dialog = new Form();
                {
                    dialog.Text = "Lesson results";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.ShowInTaskbar = false;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.ClientSize = new Size(P(902), P(470));
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    Func<string> headingText = () => (history ? "EARLIER RESULTS" : "LAST SESSION") + "   /   " + label + "   /   " + version;
                    var title = Caption(headingText());
                    put(title, 22, 14, 858, 28);
                    var count = Caption(sample ? SkillsLessons.Results.Counts(practice ? 0 : 1, practice ? 2 : 1, 1) : results.Summary);
                    count.ForeColor = Ink;
                    put(count, 22, 44, 858, 25);
                    var items = new ListBox { AccessibleName = "Lesson attempts", BackColor = InputWell, ForeColor = Ink,
                        BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed,
                        ItemHeight = Math.Max(P(32), Font.Height + P(6)) };
                    items.DrawItem += (sender, e) => { if (e.Index >= 0) DrawEntry(e, (string)items.Items[e.Index]); };
                    string[] rows = sample ? new[] { "#1     Failure cue     /     Frames 23 to 31     /     280 ms",
                        "#2     " + (practice ? "Failure" : "Success") + " cue     /     Frames 66 to 75     /     312 ms",
                        "#3     Unconfirmed     /     Frames 112 to 116     /     133 ms" } : results.Lines.ToArray();
                    items.Items.AddRange(rows);
                    items.SelectedIndex = sample ? 1 : rows.Length - 1;
                    put(Caption("ATTEMPTS"), 22, 83, 390, 26);
                    put(items, 22, 116, 422, 179);
                    var selectedAttempt = Caption("");
                    put(selectedAttempt, 466, 83, 414, 26);
                    var fields = new Label[4];
                    string[] names = { "Cue", "Action", "Expected", "Appeared" };
                    for (int i = 0; i < fields.Length; i++)
                    {
                        int y = 116 + i * 46;
                        var heading = Caption(names[i]);
                        heading.ForeColor = Muted;
                        put(heading, 466, y, 92, 41);
                        fields[i] = Caption("");
                        fields[i].BackColor = PanelInset;
                        fields[i].Padding = new Padding(P(10), 0, P(8), 0);
                        fields[i].AccessibleName = names[i];
                        put(fields[i], 558, y, 322, 41);
                    }
                    Action showAttempt = delegate
                    {
                        int index = items.SelectedIndex;
                        string[] facts = index < 0 ? null : sample && history ? new[] { "Unknown", "Unknown", "Unknown", "Unknown" } :
                            sample ? new[] { "ready", "Press E", "etched",
                            index == 2 ? "Unknown" : index == 1 && !practice ? "etched" : "missing" } : results.Details(index);
                        selectedAttempt.Text = facts == null ? "ATTEMPT" : "ATTEMPT " + rows[index].Split(' ')[0];
                        for (int i = 0; i < fields.Length; i++)
                        {
                            string value = facts == null ? "" : facts[i];
                            fields[i].Text = value;
                            fields[i].ForeColor = history ? Muted : i != 3 || facts == null ? Ink :
                                rows[index].Contains("Unconfirmed") ? Muted : rows[index].Contains("Success cue") ? Reef : Coral;
                        }
                        if (index >= 0 && facts == null) EndExampleView(dialog);
                    };
                    const string guidance = "A cue confirms only what appeared on screen. Unknown means Neon could not verify the result.\r\nWithdraw a mistake to exclude it from future practice. Your blueprint and controls stay the same.";
                    const string oldNotes = "Earlier results for this saved lesson and game, oldest first. Numbers show the order in this list.\r\nOnly the result, frames and time were saved. Withdraw a mistake to correct future practice.";
                    Func<string> advice = () => history ? oldNotes : sample ? (practice ? SkillsLessons.Results.PracticeText(null,
                        new SeedEvaluation.Practice { Previous = 1, Latest = 2, Failures = 2, ElapsedMs = 592 }) : guidance) :
                        results.PracticeHint() ?? guidance;
                    var hint = Caption(advice());
                    hint.ForeColor = Muted;
                    put(hint, 22, 309, 858, 85);
                    var withdraw = DialogButton("Withdraw result", 0, 0, 168, Danger);
                    var close = DialogButton("Back to blueprint", 0, 0, 170, Rule);
                    Theme(withdraw, Danger);
                    Theme(close, Rule);
                    put(withdraw, 22, 411, 172, 36);
                    put(close, 710, 411, 170, 36);
                    close.Click += delegate { dialog.Close(); };
                    var confirm = DialogButton("Confirm", 0, 0, 112, Danger);
                    Theme(confirm, Danger);
                    put(confirm, 210, 411, 112, 36);
                    confirm.Visible = false;
                    int pending = -1;
                    Action keep = delegate
                    {
                        pending = -1;
                        confirm.Visible = false;
                        withdraw.Text = "Withdraw result";
                        hint.Text = advice();
                        hint.ForeColor = Muted;
                    };
                    var switchRun = DialogButton("Earlier results", 0, 0, 174, Rule);
                    Theme(switchRun, Rule);
                    put(switchRun, 342, 411, 174, 36);
                    switchRun.Visible = sample || recent != null && earlier != null;
                    switchRun.Click += delegate
                    {
                        var next = history ? recent : earlier;
                        if (!sample && (!results.Current || next == null || !next.Current))
                        { EndExampleView(dialog); return; }
                        history = !history;
                        results = next;
                        keep();
                        switchRun.Text = history ? "Last session" : "Earlier results";
                        title.Text = headingText();
                        if (!sample)
                        {
                            rows = results.Lines.ToArray();
                            count.Text = results.Summary;
                        }
                        items.Items.Clear();
                        items.Items.AddRange(rows);
                        items.SelectedIndex = rows.Length - 1;
                        showAttempt();
                    };
                    items.SelectedIndexChanged += delegate { keep(); showAttempt(); };
                    timer.Tick += delegate
                    {
                        if (sample) return;
                        if (!results.Current) EndExampleView(dialog);
                        else if (!history && pending < 0 && hint.Text != guidance && results.PracticeHint() == null) hint.Text = guidance;
                    };
                    // Keep the confirmation inside the same privacy-checked dialog.
                    // A double click or a change of selection never confirms.
                    withdraw.Click += delegate
                    {
                        if (pending >= 0) { keep(); return; }
                        if (items.SelectedIndex < 0 || !sample && !results.Current) return;
                        pending = items.SelectedIndex;
                        hint.Text = "Withdraw " + (history ? "earlier result " : "") + rows[pending].Split(' ')[0] +
                            " from future learning? This cannot be undone.";
                        hint.ForeColor = Coral;
                        withdraw.Text = "Keep result";
                        confirm.Visible = true;
                    };
                    confirm.Click += delegate
                    {
                        if (sample || pending < 0 || pending != items.SelectedIndex) return;
                        output.Text = results.Withdraw(pending) ? "Result withdrawn. Review again to see the remaining attempts." :
                            "Could not withdraw that result. Reopen the saved lesson and review again.";
                        dialog.Close();
                    };
                    timer.Start();
                    Present(dialog, resultTab, timer);
                    showAttempt();
#if CHECKS
                    int overflow = 0;
                    if (sample)
                    {
                        dialog.ActiveControl = null;
                        resultTab.PerformClick();
                        if (dialog.TopLevel || viewport.Visible || !reading.Visible || sheet != dialog || currentTab != resultTab)
                            throw new Exception("Results escaped the editor.");
                        picture(this);
                        if (practice)
                        {
                            // The maximum saved name can be a single unbroken word.
                            hint.Text = SkillsLessons.Results.PracticeText(new string('W', SkillsTool.NameMost),
                                new SeedEvaluation.Practice { Previous = 1234, Latest = 1235, Failures = 128, ElapsedMs = 12799872 });
                            longest(this);
                            var required = hint.GetPreferredSize(new Size(hint.Width, 0));
                            if (required.Height > hint.Height) overflow = required.Height;
                        }
                        withdraw.PerformClick();
                        if (!confirm.Visible || pending != 1) throw new Exception("Missing withdrawal confirmation.");
                        items.SelectedIndex = 0;
                        if (confirm.Visible || pending >= 0 || fields[3].Text != "missing") throw new Exception("Withdrawal followed a changed selection.");
                        items.SelectedIndex = 2;
                        if (fields[3].Text != "Unknown" || fields[3].ForeColor != Muted || fields[1].Text != "Press E") throw new Exception("Invented a result.");
                        if (!practice)
                        {
                            picture(this);
                        }
                        withdraw.PerformClick();
                        withdraw.PerformClick();
                        if (confirm.Visible || pending >= 0) throw new Exception("Repeated click confirmed withdrawal.");
                        withdraw.PerformClick();
                        switchRun.PerformClick();
                        if (!history || fields[1].Text != "Unknown" || hint.Text != oldNotes || pending >= 0 ||
                            confirm.Visible || switchRun.Text != "Last session") throw new Exception("Earlier results mixed evidence.");
                        if (!practice) picture(this);
                        switchRun.PerformClick();
                        if (history || fields[1].Text != "Press E" || hint.Text == oldNotes)
                            throw new Exception("Latest results lost after switching.");
                        Size before = ClientSize;
                        ClientSize = new Size(P(715), P(490));
                        if (!reading.HorizontalScroll.Visible || !reading.VerticalScroll.Visible ||
                            navigation.Right != reading.Left || !navigation.Visible || !navigation.ClientRectangle.Contains(gameInfo.Bounds))
                            throw new Exception("Small results view lost the left navigation or scrolling.");
                        var middle = new Point(navigation.Right - SlimBar.Thin / 2, navigation.Top + navigation.Height / 2);
                        if (!(GetChildAtPoint(middle, GetChildAtPointSkip.Invisible) is SlimBar))
                            throw new Exception("Navigation covered the scroll track.");
                        SlimBar across = null, down = null;
                        foreach (Control view in Controls)
                        {
                            var track = view as SlimBar;
                            if (track == null || !track.Visible) continue;
                            if (track.Left == reading.Left && track.Top == reading.Bottom + 2) across = track;
                            if (track.Left == reading.Right + 2 && track.Top == reading.Top) down = track;
                        }
                        if (across == null || down == null) throw new Exception("Missing results scroll track.");
                        reading.AutoScrollPosition = Point.Empty;
                        across.Page(true);
                        int left = reading.AutoScrollPosition.X;
                        reading.GlideBy(120);
                        down.Page(true);
                        if (reading.Gliding) throw new Exception("The wheel overrode the scrollbar.");
                        if (left >= 0 || reading.AutoScrollPosition.X != left || reading.AutoScrollPosition.Y >= 0)
                            throw new Exception("Scrolling down moved the page sideways.");
                        int top = reading.AutoScrollPosition.Y;
                        across.Page(false);
                        if (reading.AutoScrollPosition.X != 0 || reading.AutoScrollPosition.Y != top)
                            throw new Exception("Scrolling left lost the row.");
                        down.Page(false);
                        ClientSize = before;
                        reading.GlideBy(120);
                        Message message = new Message();
                        if (!ProcessCmdKey(ref message, Keys.Escape) || !dialog.IsDisposed || reading.Gliding)
                            throw new Exception("Escape left a private page or its wheel active.");
                    }
                    if (overflow > 0) throw new Exception("Practice hint needs " + overflow + " pixels.");
#endif
                }
            }

            private void ActionOnGraph(string action)
            {
                if (preview) return;
                bool trial = action == "try";
                if (trial && !ValidSettings()) return;
                if (SiteMode) { SiteAction(action); return; }
                if (action == "run" && original != SkillsTool.GraphText(game, savedName))
                {
                    output.Text = "The saved blueprint changed. Reopen it before running.";
                    return;
                }
                output.Text = SkillsTool.Desktop(game, action, trial ? title.Text : savedName, trial ? GraphText() : original);
            }

            private void SelectPage()
            {
                if (pages.SelectedIndex < 0) return;
                // Replacing the inspector can synchronously repaint the canvas.
                // Publish the new page and its hit boxes together before touching controls.
                page = graph.Pages[pages.SelectedIndex];
                canvas.ResetView();
                Inspect(null);
                ClearPictures();
                foreach (var node in page.Nodes) if (node.Type == "ident") LoadPicture(node);
                Inspect(page.Nodes.Count == 0 ? null : page.Nodes[0]);
            }

            private void AddNode()
            {
                if (!addNode.Enabled || !ValidSettings()) return;
                if (SiteMode)
                {
                    var order = SiteOrder();
                    if (order == null || order.Count >= SiteLessons.MaxSteps) return;
                    SkillsNode last = order[order.Count - 1];
                    Point at = positions[last];
                    at.Offset(214, 40);
                    InsertNode("site_step", at, null, last);
                    output.Text = "Step " + page.Nodes.Count + " is linked. Enter the control and the label or state that confirms the change.";
                    return;
                }
                if (types.SelectedNode == null || !(types.SelectedNode.Tag is SkillsDef)) return;
                string type = ((SkillsDef)types.SelectedNode.Tag).Type;
                if (type != "ident" || CanAddImage()) InsertNode(type, FreePosition(page.Nodes.Count), null);
            }

            private void InsertNode(string type, Point at, string image, SkillsNode previous = null)
            {
                int id = 1;
                while (page.Node(id) != null) id++;
                var n = new SkillsNode { Id = id, Type = type };
                while (page.Nodes.Exists(other => Math.Abs(positions[other].X - at.X) < 176 &&
                    Math.Abs(positions[other].Y - at.Y) < (other.Type == "ident" ? 264 : 140))) at.Offset(0, 264);
                positions[n] = at;
                originals[n] = new FieldsMap { { "id", id }, { "type", n.Type }, { "x", at.X }, { "y", at.Y } };
                if (previous != null)
                {
                    n.Set["control label"] = n.Set["new label"] = "";
                    originals[n]["set"] = n.Set;
                    page.Wires.Add(new SkillsWire { From = previous.Id, To = id, FromPin = "", ToPin = "" });
                }
                page.Nodes.Add(n);
                page.Index();
                canvas.Reveal(at);
                if (image != null) SetPicture(n, image);
                Inspect(n);
                Changed();
            }

            private static string FileDropped(DragEventArgs args)
            {
                string[] paths = args.Data.GetData(DataFormats.FileDrop, false) as string[];
                return paths != null && paths.Length == 1 && !paths[0].StartsWith(@"\\", StringComparison.Ordinal) ? paths[0] : null;
            }

            private void ImageDrop(Control target, SkillsNode node)
            {
                if (preview) return;
                target.AllowDrop = true;
                target.DragEnter += delegate(object sender, DragEventArgs args)
                {
                    args.Effect = addImage.Enabled && FileDropped(args) != null ? DragDropEffects.Copy : DragDropEffects.None;
                };
                target.DragDrop += delegate(object sender, DragEventArgs args)
                {
                    string path = FileDropped(args);
                    if (path == null || !addImage.Enabled || !ValidSettings()) return;
                    Point at = canvas.World(canvas.PointToClient(new Point(args.X, args.Y)));
                    ImportImage(node ?? canvas.CardAt(at), path, new Point(Math.Max(8, at.X - 80), Math.Max(8, at.Y - 20)));
                };
            }

            private void BrowseImage(SkillsNode node)
            {
                if (preview || !addImage.Enabled || !ValidSettings()) return;
                using (var pick = new OpenFileDialog { Title = "Choose a small, distinct icon (up to 8 MiB, 4096 x 4096)",
                    Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp", RestoreDirectory = true, DereferenceLinks = false })
                    if (pick.ShowDialog(this) == DialogResult.OK) ImportImage(node, pick.FileName, FreePosition(page.Nodes.Count));
            }

            private bool CanAddImage()
            {
                int count = 0;
                foreach (var part in graph.Pages)
                    foreach (var node in part.Nodes) if (node.Type == "ident") count++;
                if (count < 8) return true;
                output.Text = "This blueprint already has eight image cards. Drop an icon onto a card to replace its image.";
                return false;
            }

            private void ImportImage(SkillsNode node, string path, Point at)
            {
                if (node == null && !CanAddImage()) return;
                string error;
                string id = SkillsImages.Import(game, path, out error);
                if (id == null) { output.Text = error; return; }
                if (node == null) InsertNode("ident", at, id);
                else
                {
                    Inspect(null);
                    SetPicture(node, id);
                    Inspect(node);
                    Changed();
                }
                output.Text = "Use the whole frame for moving icons or a tight box for fixed ones. Set width and area as fractions of the frame. Wire an action to out.";
            }

            private void SetPicture(SkillsNode node, string id)
            {
                node.Set["image"] = id;
                originals[node]["set"] = node.Set;
                ClearPicture(node);
                LoadPicture(node);
            }

            private static string PictureId(SkillsNode node)
            {
                string id = SkillsData.Text(SkillsData.Field(node.Set, "image"));
                return id != null && id.Length == 64 && System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-f0-9]+$") ? id : "";
            }

            private void LoadPicture(SkillsNode node)
            {
                string id = PictureId(node);
                if (preview || id.Length == 0 || thumbnails.Count >= 8) return;
                LoadThumbnail(node, id);
            }

            private void LoadThumbnail(SkillsNode node, string id)
            {
                using (Bitmap picture = SkillsImages.Load(game, id))
                {
                    if (picture == null) return;
                    var small = new Bitmap(136, 64);
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        double scale = Math.Min(136.0 / picture.Width, 64.0 / picture.Height);
                        int w = Math.Max(1, (int)(picture.Width * scale)), h = Math.Max(1, (int)(picture.Height * scale));
                        g.DrawImage(picture, (136 - w) / 2, (64 - h) / 2, w, h);
                    }
                    thumbnails[node] = small;
                }
            }

            private void ClearPicture(SkillsNode node)
            {
                Bitmap picture;
                if (thumbnails.TryGetValue(node, out picture)) { thumbnails.Remove(node); picture.Dispose(); }
            }

            private void ClearPictures()
            {
                foreach (Bitmap picture in thumbnails.Values) picture.Dispose();
                thumbnails.Clear();
            }

            private void RemoveNode()
            {
                if (selected == null || SiteMode && selected.Type != "site_step") return;
                var order = SiteMode ? SiteOrder() : null;
                int index = order == null ? -1 : order.IndexOf(selected);
                page.Wires.RemoveAll(w => w.From == selected.Id || w.To == selected.Id);
                if (index > 0 && index + 1 < order.Count)
                    page.Wires.Add(new SkillsWire { From = order[index - 1].Id, To = order[index + 1].Id, FromPin = "", ToPin = "" });
                page.Nodes.Remove(selected);
                page.Index();
                originals.Remove(selected);
                positions.Remove(selected);
                SkillsNode old = selected;
                canvas.ResetView();
                Inspect(index > 0 ? order[index - 1] : null);
                if (SiteMode)
                {
                    if (selected != null) canvas.Reveal(positions[selected]);
                    output.Text = "Step removed. Check the remaining controls before saving.";
                }
                ClearPicture(old);
                Changed();
            }

#if CHECKS
            internal void CheckDraft()
            {
                if (!preview || page == null || page.Nodes.Count != 3 || page.Wires.Count != 2 || page.Node(1).Type != "seen")
                    throw new Exception("The label example did not open. " + output.Text);
                string error;
                if (SkillsGraph.Load(GraphText(), catalog, out error) == null) throw new Exception("The editor lost the graph. " + error);
                if (viewport.ClientSize.Width >= P(918) && (viewport.HorizontalScroll.Visible ||
                    viewport.Left != navigation.Right || canvas.Width < P(440)))
                    throw new Exception("Blueprint did not fit beside navigation.");
                foreach (Control control in board.Controls)
                    if (control.Visible && !board.ClientRectangle.Contains(control.Bounds))
                        throw new Exception("A game control escaped the board. " + control.AccessibleName);
                Inspect(page.Node(3));
                foreach (Control field in properties.Controls)
                    if (field.AccessibleName == "key") field.Text = "e";
                SkillsGraph edited = SkillsGraph.Load(GraphText(), catalog, out error);
                if (!dirty || run.Enabled || edited == null || SkillsData.Text(edited.Pages[0].Node(3).Set["key"]) != "e")
                    throw new Exception("The key edit failed. " + error);
            }

            internal void CheckPalette()
            {
                canvas.CheckPin(2, true, "", MouseButtons.Right);
                if (page.Wires.Count != 1) throw new Exception("A disconnected pin kept its wire.");
                canvas.CheckPin(1, true, "score", MouseButtons.Left);
                canvas.CheckPin(3, false, "", MouseButtons.Left);
                if (page.Wires.Count != 1) throw new Exception("A number wired into the execution path.");
                canvas.CheckPin(2, true, "", MouseButtons.Left);
                canvas.CheckPin(3, false, "", MouseButtons.Left);
                if (page.Next(2, "") != 3) throw new Exception("Rewiring did not restore the path.");
                search.Text = "Wait";
                AddNode();
                if (page.Nodes.Count != 4 || selected.Type != "wait") throw new Exception("Search did not add a Wait node.");
                RemoveNode();
                if (page.Nodes.Count != 3 || page.Wires.Count != 2) throw new Exception("Removing an unused node changed the graph.");
                search.Text = "colour";
                presets.SelectedIndex = 2;
                CreateGraph(2);
                string error;
                SkillsGraph copy = SkillsGraph.Load(GraphText(), catalog, out error);
                if (copy == null || copy.Pages[0].Node(1).Type != "colour" || copy.Pages[0].Next(1, "") != 2)
                    throw new Exception("The colour template failed. " + error + " " + output.Text);
            }

            internal void CheckVisit()
            {
                search.Text = "visit";
                presets.SelectedIndex = 3;
                CreateGraph(3);
                if (page.Node(6) == null || page.Node(6).Type != "visit" || page.Next(7, "true") != 8)
                    throw new Exception("Visit template lost the landmark check or branch. " + output.Text);
                Inspect(page.Node(6));
            }

            internal void CheckSearchDraft(SiteLessons.Entry card)
            {
                if (!preview) throw new Exception("Use the isolated editor.");
                games.Text = SiteLessons.Context;
                LoadGame();
                OpenSiteDraft(card, null);
                var actual = SiteCard();
                if (actual == null || !actual.IsSearch || actual.Graph() != card.Graph() || run.Enabled ||
                    addNode.Enabled || remove.Enabled || SkillsScreen.Shipped(true).Find("site_search") != null)
                    throw new Exception("The private search draft lost its review controls. " + output.Text);
                AddNode();
                if (page.Nodes.Count != 1) throw new Exception("Search draft accepted a click step.");
                canvas.CheckPaint();
            }

            internal void CheckSiteLabels(string folder)
            {
                if (!preview) throw new Exception("Use the isolated editor probe.");
                games.Text = SiteLessons.Context;
                LoadGame();
                if (!SiteMode || page == null || page.Nodes.Count != 1 || page.Nodes[0].Type != "site_label" ||
                    catalog.Find("press") != null || SkillsScreen.Shipped(true).Find("site_label") != null ||
                    SkillsScreen.Shipped(true).Find("site_step") != null || !addNode.Enabled || remove.Enabled ||
                    run.Enabled || addImage.Enabled || json.Enabled)
                    throw new Exception("The passive label editor is unavailable or exposes game actions. " + output.Text);
                foreach (Control field in properties.Controls)
                    if (field is TextBox && field.AccessibleName == "destination") field.Text = "media.example.org";
                title.Text = "Player controls";
                var item = SiteCard();
                SiteLessons.Check(folder, item);
                RemoveNode();
                // Force a paint inside the inspector rebuild, including when
                // ReadGraph replaces every card with a different instance.
                int paints = 0;
                ControlEventHandler repaint = delegate { canvas.Refresh(); paints++; };
                properties.ControlRemoved += repaint;
                AddNode();
                if (paints == 0) throw new Exception("No repaint while inserting a card.");
                paints = 0;
                if (page.Nodes.Count != 2 || selected.Type != "site_step" || !remove.Enabled || page.Next(1, "") != selected.Id ||
                    selected.Set.Count != 2 || SiteCard().Problem() == null)
                    throw new Exception("Adding an empty step lost the root, skipped validation or left a step detached.");
                foreach (Control field in properties.Controls)
                    if (field is TextBox) field.Text = field.AccessibleName == "control label" ? "Show lyrics" : "Hide lyrics";
                var pair = SiteCard();
                if (pair.Problem() != null || pair.More.Length != 1 || pair.More[0].Label != "Show lyrics" ||
                    pair.More[0].Evidence != "Hide lyrics" || !ReadGraph(pair.Graph(), pair.Name) || SiteCard().Graph() != pair.Graph())
                    throw new Exception("A second visible step failed to round trip. " + output.Text);
                properties.ControlRemoved -= repaint;
                if (paints == 0) throw new Exception("No repaint while switching graphs.");
                canvas.CheckPin(2, false, "", MouseButtons.Right);
                if (SiteCard() != null || save.Enabled || addNode.Enabled) throw new Exception("Accepted a disconnected step.");
                canvas.CheckPin(1, true, "", MouseButtons.Left);
                canvas.CheckPin(2, false, "", MouseButtons.Left);
                AddNode();
                if (page.Nodes.Count != 3 || page.Next(2, "") != 3) throw new Exception("Reconnecting a step failed.");
                page.Wires[1].From = 1;
                page.Index();
                if (SiteCard() != null) throw new Exception("Accepted a branch.");
                page.Wires[0].From = 3;
                page.Wires[1].From = 2;
                page.Index();
                if (SiteCard() != null) throw new Exception("Accepted an isolated cycle.");
                page.Wires[1].From = 1;
                page.Index();
                if (SiteCard().More[1].Label != "Show lyrics") throw new Exception("Ignored wire order.");
                Inspect(page.Node(3));
                RemoveNode();
                if (SiteCard().Graph() != pair.Graph()) throw new Exception("Removing a middle step lost a connection.");
                for (int i = 2; i <= SiteLessons.MaxSteps; i++) AddNode();
                if (addNode.Enabled || page.Nodes.Count != SiteLessons.MaxSteps) throw new Exception("Step limit failed.");
                if (!ReadGraph(pair.Graph(), pair.Name)) throw new Exception(output.Text);
                var baseline = pair;
                var correction = SiteCard();
                correction.Replaces = baseline.Graph();
                correction.More[0].Evidence = "Lyrics open";
                OpenSiteDraft(correction, item);
                if (savedName != null || SiteCard().Graph() != baseline.Graph()) throw new Exception("Accepted a stale correction.");
                OpenSiteDraft(correction, baseline);
                if (savedName != baseline.Name || original != baseline.Graph() || !dirty || run.Enabled || selected != page.Node(2) ||
                    SiteCard().Graph() != correction.Graph()) throw new Exception("Correction did not open as a paused draft.");
                canvas.ResetView();
            }

            internal void CheckRecovery(string folder, Action picture)
            {
                if (!preview || !SiteMode) throw new Exception("Use the isolated site editor.");
                string profile = SkillsPaths.Data;
                try
                {
                    SkillsPaths.Data = Path.Combine(folder, "recovery-" + Guid.NewGuid().ToString("N"));
                    var book = siteBook = new SiteLessons(SkillsPaths.Data);
                    var before = SiteCard();
                    before.Enabled = true;
                    if (book.Save(before, false) != null || book.HasPrevious(before)) throw new Exception("Unexpected card history.");
                    var sibling = before.Copy();
                    sibling.Name = "Another display";
                    sibling.Action = "compare";
                    if (book.Save(sibling, false) != null) throw new Exception("Could not add another card.");
                    var stale = new SiteLessons(book.Profile);
                    var update = book.Named(before.Name);
                    update.More[0].Label = "Maple";
                    update.Enabled = false;
                    var success = new SiteLessons.Progress { Card = before, Verified = 2, Issued = true, Window = new IntPtr(77),
                        Generation = SiteLessons.Revision, At = SimTime.UtcNow };
                    if (!SiteLessons.Delivered(success, book.Profile, success.At) ||
                        !SiteLessons.Verdict(success, book.Profile, success.At, true)) throw new Exception("Missing positive evidence.");
                    if (book.Save(update, true) != null || stale.Forget(before.Name, before.Graph()) == null ||
                        book.Forget(before.Name, before.Graph()) == null || book.Named(before.Name).Graph() != update.Graph())
                        throw new Exception("Wrong or stale withdrawal accepted.");
                    var old = book.Previous(before.Name);
                    if (old == null || old.Graph() != before.Graph() || old.Enabled || old.Replaces != update.Graph() ||
                        book.Previous(sibling.Name) != null) throw new Exception("Wrong undo scope.");
                    old.More[0].Label = "Edited copy";
                    if (book.Previous(before.Name).Graph() != before.Graph()) throw new Exception("A draft mutated history.");
                    update.Enabled = true;
                    if (book.Save(update, true, true) != null) throw new Exception("Could not enable the revision.");
                    siteBook = book = new SiteLessons(book.Profile);
                    if (!ReadGraph(update.Graph(), update.Name)) throw new Exception(output.Text);
                    savedName = update.Name;
                    original = update.Graph();
                    RefreshList(savedName);
                    UpdateActions();
                    SiteAction("review");
                    canvas.ResetView();
                    if (!clearFeedback.Visible || !clearFeedback.Enabled || clearFeedback.Bounds.IntersectsWith(forgetCard.Bounds) ||
                        clearFeedback.Right > board.Width || !previousCard.Visible || !previousCard.Enabled || !forgetCard.Visible || !forgetCard.Enabled ||
                        previousCard.Bounds.IntersectsWith(forgetCard.Bounds) || previousCard.Bounds.IntersectsWith(open.Bounds) ||
                        stop.Visible || !pause.Enabled) throw new Exception("Recovery controls missing or overlapping.");
                    ActiveControl = null;
                    picture();
                    PreviousCard();
                    if (!dirty || run.Enabled || forgetCard.Enabled || previousCard.Enabled || list.SelectedIndex >= 0 ||
                        !output.Text.Contains("confirmed this version") || SiteCard().Graph() != before.Graph() ||
                        !book.Named(update.Name).Enabled || book.Named(update.Name).Graph() != update.Graph())
                        throw new Exception("Opening the old version changed the live card.");
                    SiteAction("save");
                    if (dirty || !run.Enabled || book.Named(before.Name).Enabled || SiteLessons.ReviewNote(before, book.Profile) != "" ||
                        book.Named(before.Name).Graph() != before.Graph() || book.Previous(before.Name).Graph() != update.Graph())
                        throw new Exception("Restore did not pause or retain the displaced version. " + output.Text);
                    SiteAction("run");
                    var result = new SiteLessons.Progress { Card = before, Verified = 2, Issued = true, Window = new IntPtr(77),
                        Generation = SiteLessons.Revision, At = SimTime.UtcNow };
                    if (!SiteLessons.Delivered(result, book.Profile, result.At) ||
                        !SiteLessons.Verdict(result, book.Profile, result.At, false)) throw new Exception("Missing negative evidence.");
                    SiteAction("pause");
                    if (!SiteLessons.NeedsReview(before, book.Profile) || run.Enabled) throw new Exception("Pause cleared a review.");
                    SiteAction("run");
                    if (book.Named(before.Name).Enabled) throw new Exception("Toggle bypassed review.");
                    string originalProfile = SkillsPaths.Data;
                    SkillsPaths.Data = Path.Combine(folder, "someone-else");
                    if (book.Previous(before.Name) != null || book.Forget(before.Name, before.Graph()) == null)
                        throw new Exception("Private history changed profiles.");
                    SkillsPaths.Data = originalProfile;
                    if (!SiteLessons.Offer(book.Profile, before.Destination, before.Action, "It changes from First to Last", SimTime.UtcNow, null))
                        throw new Exception("Missing dependent draft.");
                    if (book.Forget(before.Name, before.Graph()) != null || book.Named(before.Name) != null || book.Example() != null ||
                        book.HasPrevious(before) || SiteLessons.NeedsReview(before, book.Profile) ||
                        book.Named(sibling.Name).Graph() != sibling.Graph() || new SiteLessons(book.Profile).Names().Length != 1 ||
                        book.Save(before, false) != null || book.HasPrevious(before))
                        throw new Exception("Forgetting retained a lesson or damaged a sibling.");
                    var duplicate = before.Copy();
                    duplicate.Enabled = false;
                    duplicate.Name = "Control example";
                    if (book.Save(duplicate, false) != null) throw new Exception("Missing paused sibling.");
                    var partial = new SiteLessons.Progress { Card = before, Verified = 1, At = SimTime.UtcNow,
                        Generation = SiteLessons.Revision, Window = new IntPtr(77) };
                    if (!SiteLessons.Offer(book.Profile, before.Destination, before.Action, "It changes from Oak to Selected", partial.At, partial) ||
                        book.Forget(duplicate.Name, duplicate.Graph()) != null)
                        throw new Exception("Could not test sibling withdrawal.");
                    var unaffected = book.Example();
                    if (unaffected == null || unaffected.Replaces != before.Graph() || unaffected.More[0].Label != "Oak")
                        throw new Exception("Forgetting a paused sibling discarded the active correction.");
                    if (book.Save(duplicate, false) != null ||
                        !SiteLessons.Offer(book.Profile, "other.example", "different", "It changes from Open to Close", SimTime.UtcNow, null) ||
                        book.Forget(duplicate.Name, duplicate.Graph()) != null || book.Example() == null)
                        throw new Exception("An unrelated draft was discarded by its display name.");
                    partial.Generation = SiteLessons.Revision;
                    if (!SiteLessons.Offer(book.Profile, before.Destination, before.Action, "It changes from Oak to Selected", partial.At, partial) ||
                        book.Forget(before.Name, before.Graph()) != null || book.Example() != null ||
                        SiteLessons.Offer(book.Profile, before.Destination, before.Action, "It changes from Oak to Selected", partial.At, partial))
                        throw new Exception("A withdrawn correction was available after forgetting.");

                    var chain = new SiteLessons.Entry { Name = "Extended sequence", Destination = "studio.example",
                        Action = "complete", Label = "Panel one", Evidence = "Visible one", Enabled = true, X = 244, Y = 34 };
                    if (book.Save(chain, false) != null) throw new Exception("Could not start an extension.");
                    for (int count = 1; count <= SiteLessons.MaxSteps; count++)
                    {
                        var runResult = new SiteLessons.Progress { Card = chain, Verified = count, Window = new IntPtr(77),
                            Issued = true, Generation = SiteLessons.Revision, At = SimTime.UtcNow };
                        if (!SiteLessons.Delivered(runResult, book.Profile, runResult.At) ||
                            !SiteLessons.MissingStep(runResult, book.Profile, runResult.At))
                            throw new Exception("The reviewed sequence lost its result.");
                        var add = new SiteLessons.Progress { Card = chain, Verified = count, Window = runResult.Window,
                            Generation = runResult.Generation, At = runResult.At, Issued = true, Appending = true };
                        string caption = "It changes from Open " + count + " to Ready " + count;
                        if (SiteLessons.Offer(book.Profile, chain.Destination, chain.Action, caption, add.At, add))
                            throw new Exception("An extension without a receipt was accepted.");
                        add.Receipt = runResult.Receipt;
                        bool drafted = SiteLessons.Offer(book.Profile, chain.Destination, chain.Action, caption, add.At, add);
                        var next = book.Example();
                        if (count == SiteLessons.MaxSteps)
                        {
                            if (drafted || next != null) throw new Exception("Exceeded the sequence limit.");
                            break;
                        }
                        if (!drafted || next == null || next.Enabled || next.Replaces != chain.Graph())
                            throw new Exception("No paused extension at " + count + " offered=" + drafted +
                                " read=" + (next != null) + " current=" + add.Fresh(SimTime.UtcNow) +
                                " enabled=" + (next != null && next.Enabled));
                        OpenSiteDraft(next, chain);
                        if (!dirty || run.Enabled || selected != page.Node(count + 1) || SiteCard().Graph() != next.Graph() ||
                            original != chain.Graph() || next.More[count - 1].X == chain.X && next.More[count - 1].Y == chain.Y)
                            throw new Exception("The extension lost its selection, position or status at " + count);
                        if (book.Save(next, true) != null || book.Named(next.Name).Enabled ||
                            SiteLessons.Offer(book.Profile, chain.Destination, chain.Action, caption, add.At, add))
                            throw new Exception("A saved extension was active or retained a pending edit.");
                        chain = next;
                        chain.Enabled = true;
                        if (book.Save(chain, true, true) != null) throw new Exception("Couldn't enable the test extension.");
                    }
                }
                finally { SkillsPaths.Data = profile; siteBook = null; }
            }

            internal void CheckStateDraft(bool grouped = false, bool rebuilt = false, bool checkbox = false)
            {
                var state = new SiteLessons.Entry { Name = "Display options", Destination = "studio.example", Action = "preview",
                    Label = "Preview", Evidence = "[button on]", X = 34, Y = 34,
                    More = new[] { new SiteLessons.Step { Label = "Willow", Evidence = "[item selected]", X = 257, Y = 34 } } };
                if (checkbox)
                {
                    state.Name = "Grid layout";
                    state.Action = "grid";
                    state.Label = "Show grid";
                    state.Evidence = "[checkbox checked]";
                    state.More[0].Label = "Snap to grid";
                    state.More[0].Evidence = "[checkbox unchecked]";
                }
                if (grouped)
                {
                    state.Evidence += rebuilt ? " in Studio/Tools | Grid" : " in Tools";
                    state.More[0].Evidence += " in Trees";
                }
                OpenSiteDraft(state, null);
                var draft = SiteCard();
                if (draft == null || draft.Problem() != null || draft.Graph() != state.Graph() || run.Enabled || !dirty)
                    throw new Exception("A state draft lost its checks or could run before review.");
                canvas.ResetView();
            }

            internal void CheckVisitResult()
            {
                presets.SelectedIndex = 5;
                CreateGraph(5);
                if (page.Node(11) == null || page.Next(9, "true") != 10 ||
                    SkillsData.Num(page.Node(6).Set["after node"]) != 10)
                    throw new Exception("Missing result card or action. " + output.Text);
                Inspect(page.Node(6));
            }

            internal void CheckImage(string folder, Action<Form> editor, Action<Form> picture)
            {
                if (!preview) throw new Exception("Only open the sample card in the probe.");
                string profile = SkillsPaths.Data;
                try
                {
                    SkillsPaths.Data = Path.Combine(folder, "image-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(SkillsPaths.Data);
                    string path = Path.Combine(SkillsPaths.Data, "star.png"), error;
                    using (var star = SkillsIdent.ImageTrial.Star()) star.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    string id = SkillsImages.Import(game, path, out error);
                    if (id == null) throw new Exception(error);
                    CheckImageCard(id);
                    editor(this);
                    var card = selected;
                    string before = GraphText();
                    bool attempted = false;
                    ImageExamples(card, form => { attempted = true; SkillsExamples.EndPrivateReview(); });
                    if (!attempted || before != GraphText()) throw new Exception("Private trial did not expire.");
                    ImageExamples(card, picture);
                    if (!dirty || run.Enabled || (double)card.Set["at least"] != .99)
                        throw new Exception("Image test missed its draft. " + output.Text);
                    card.Set["at least"] = .9;
                    if (GraphText() != before) throw new Exception("Image test changed other fields.");
                    Inspect(card);
                }
                finally { SkillsPaths.Data = profile; }
            }

            private void CheckImageCard(string id)
            {
                presets.SelectedIndex = 1;
                CreateGraph(1);
                search.Text = "Image";
                title.Text = "React to star";
                Inspect(page.Node(1));
                RemoveNode();
                InsertNode("ident", new Point(24, 32), id);
                SkillsNode card = selected;
                if (canvas.CardAt(new Point(56, 72)) != card) throw new Exception("Drop target missed the image card.");
                LoadThumbnail(card, id);
                card.Set["size"] = .1;
                card.Set["at least"] = .9;
                canvas.CheckPin(1, true, "", MouseButtons.Left);
                canvas.CheckPin(2, false, "", MouseButtons.Left);
                Inspect(card);
                const string note = "When the star appears, wait a moment and tap Space.";
                foreach (Control field in properties.Controls)
                    if (field.AccessibleName == "instruction") field.Text = note;
                string error;
                SkillsGraph copy = SkillsGraph.Load(GraphText(), catalog, out error);
                if (copy == null || copy.Pages[0].Next(1, "") != 2 || PictureId(copy.Pages[0].Node(1)) != id ||
                    SkillsData.Text(copy.Pages[0].Node(1).Set["instruction"]) != note || run.Enabled)
                    throw new Exception("The image card lost its settings or wire. " + error);
                output.Text = "Drop an icon onto the canvas to add a card, or onto this card to replace its image. Use a tight search area for fixed icons.";
            }
#endif

            private static Point? ImagePoint(PictureBox view, Point point)
            {
                var image = view.Image;
                if (image == null) return null;
                Size size = view.ClientSize;
                float zoom = Math.Min((float)size.Width / image.Width, (float)size.Height / image.Height);
                int w = (int)(image.Width * zoom), h = (int)(image.Height * zoom);
                var area = new Rectangle((size.Width - w) / 2, (size.Height - h) / 2, w, h);
                if (!area.Contains(point)) return null;
                return new Point((point.X - area.Left) * image.Width / w, (point.Y - area.Top) * image.Height / h);
            }

            private void ImageExamples(SkillsNode node, Action<Form> picture = null)
            {
                if (SiteMode || !ValidSettings() || preview != (picture != null)) return;
                var session = SkillsExamples.Screens(game);
                var sheet = page;
                string id = PictureId(node);
                Func<bool> current = () => session != null && session.Current(game) &&
                    !SiteMode && game == games.Text && sheet == page && node == selected && id == PictureId(node);
                if (!current()) { output.Text = "Use image examples privately with the selected game."; return; }
                using (Bitmap icon = SkillsImages.Load(game, id))
                using (var dialog = new FramedWindow())
                using (var timer = new Clock.Ticker("image examples") { Interval = 150 })
                {
                    Func<SkillsIdent.ImageTrial> start = () => new SkillsIdent.ImageTrial(sheet, node, catalog.Find(node.Type), icon);
                    var trial = start();
                    if (!trial.Valid) { output.Text = "Check the reference image, area and icon width first."; return; }
                    dialog.Text = "Test images";
                    dialog.Font = Font;
                    dialog.BackColor = PanelBase;
                    dialog.ForeColor = Ink;
                    dialog.AutoScaleMode = AutoScaleMode.None;
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.ShowInTaskbar = false;
                    dialog.ClientSize = new Size(P(784), P(496));
                    Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
                    {
                        Place(c, x, y, w, h);
                        dialog.Controls.Add(c);
                    };
                    Func<string, int, int, int, Color, Button> button = (label, x, y, w, colour) =>
                    {
                        var control = DialogButton(label, 0, 0, w, colour);
                        Theme(control, colour);
                        put(control, x, y, w, 32);
                        return control;
                    };
                    put(Caption("PRIVATE IMAGE TEST   /   " + game), 18, 8, 748, 24);
                    var help = Caption("Drop a full game window below. Click the centre of the target or choose Wait if I should ignore it.");
                    help.ForeColor = Ink;
                    put(help, 18, 34, 748, 30);
                    var view = new PictureBox { BackColor = InputWell, Cursor = Cursors.Hand, AllowDrop = true,
                        SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Game screen. Click the centre of the target." };
                    put(view, 18, 72, 448, 252);
                    var log = Box("Image test results");
                    log.ReadOnly = log.Multiline = log.WordWrap = true;
                    put(log, 480, 72, 286, 292);
                    WatchText(log);
                    var browse = button("Load screen", 18, 332, 148, GoldInk);
                    var wait = button("Wait", 176, 332, 108, GoldInk);
                    var reset = button("Start over", 324, 332, 142, Rule);
                    var scores = Caption("");
                    put(scores, 18, 372, 748, 28);
                    var step = Caption("");
                    step.ForeColor = Ink;
                    put(step, 18, 402, 748, 28);
                    var edit = button("Edit draft", 508, 446, 140, Gold);
                    var close = button("Close", 658, 446, 108, Rule);
                    var note = Caption("Screens are discarded on close. No game input.");
                    note.ForeColor = Muted;
                    put(note, 18, 442, 480, 40);
                    bool labelled = false;
                    Action refresh = delegate
                    {
                        scores.Text = "Min match   " + trial.Minimum.ToString("0.##%") +
                            (trial.Proposed > 0 ? "      Proposed   " + trial.Proposed.ToString("0.##%") : "");
                        var pairs = trial.Pairs;
                        if (trial.Proposed > 0)
                            scores.Text += "      Fixed   " + pairs.Fixed + "      New errors   " + pairs.Regressed +
                                "      Both wrong   " + pairs.BothWrong + "      Unknown   " + pairs.Unknown;
                        step.Text = trial.Ready && !labelled ? "Click the target or choose Wait to check this screen." : trial.Step;
                        edit.Enabled = trial.Ready && labelled;
                        browse.Enabled = trial.Accepting;
                        wait.Enabled = trial.Accepting && view.Image != null && !labelled;
                        view.Cursor = wait.Enabled ? Cursors.Cross : Cursors.Default;
                    };
                    Action<Bitmap> show = image =>
                    {
                        var old = view.Image;
                        view.Image = image;
                        if (old != null) old.Dispose();
                        labelled = false;
                        refresh();
                    };
                    Action<string> load = path =>
                    {
                        if (!current() || !trial.Accepting) return;
                        show(SkillsImages.ExampleImage(path));
                        if (!current()) EndExampleView(dialog);
                        else if (view.Image == null) step.Text = "Choose a local PNG, JPG or BMP up to 8 MiB and 4096 × 4096.";
                    };
                    Action<Point?> add = target =>
                    {
                        if (!wait.Enabled || !current()) return;
                        int count = trial.Count;
                        string result = trial.Add((Bitmap)view.Image, target, out labelled);
                        if (!current()) { EndExampleView(dialog); return; }
                        if (trial.Count == count) { refresh(); step.Text = result; return; }
                        log.AppendText(result + Environment.NewLine + Environment.NewLine);
                        refresh();
                    };
                    view.DragEnter += (s, e) =>
                        e.Effect = current() && trial.Accepting && FileDropped(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
                    view.DragDrop += (s, e) => { string file = FileDropped(e); if (file != null) load(file); };
                    view.MouseClick += (s, e) =>
                    {
                        var point = ImagePoint(view, e.Location);
                        if (e.Button == MouseButtons.Left && point.HasValue) add(point);
                    };
                    browse.Click += delegate
                    {
                        using (var pick = new OpenFileDialog { Title = "Choose a game window screenshot",
                            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp", RestoreDirectory = true, DereferenceLinks = false })
                            if (pick.ShowDialog(dialog) == DialogResult.OK) load(pick.FileName);
                    };
                    wait.Click += delegate { add(null); };
                    reset.Click += delegate { if (current()) { trial = start(); log.Clear(); show(null); } };
                    close.Click += delegate { dialog.DialogResult = DialogResult.Cancel; };
                    edit.Click += delegate { if (current() && trial.Ready && labelled) dialog.DialogResult = DialogResult.OK; };
                    timer.Tick += delegate { if (!current()) EndExampleView(dialog); };
                    refresh();
#if CHECKS
                    Exception previewFailure = null;
                    Action exerciseImages = delegate
                    {
                        Action<int, bool> example = (x, ignore) =>
                        {
                            string file = Path.Combine(SkillsPaths.Data, "screen-" + x + ".png");
                            using (var scene = SkillsIdent.ImageTrial.Scene(icon, x, ignore))
                                scene.Save(file, System.Drawing.Imaging.ImageFormat.Png);
                            load(file);
                            if (ignore) wait.PerformClick();
                            else add(ImagePoint(view, new Point((x + 16) * view.Width / 320, 80 * view.Height / 180)));
                        };
                        example(32, false);
                        example(96, false);
                        example(48, true);
                        if (!edit.Enabled)
                        {
                            example(208, false);
                            example(144, true);
                            if (edit.Enabled)
                            {
                                if (!browse.Enabled || !scores.Text.Contains("Fixed   1"))
                                    throw new Exception("No challenge or image comparison after a successful trial.");
                                picture(dialog);
                                // The privacy probe withdraws the session here.
                                if (!current()) { EndExampleView(dialog); return; }
                                show(SkillsIdent.ImageTrial.Scene(icon, 176, true));
                                if (edit.Enabled || !wait.Enabled) throw new Exception("Unchecked challenge left the draft available.");
                                add(new Point(192, 80));
                                if (edit.Enabled || !trial.Blocked || !scores.Text.Contains("New errors   1"))
                                    throw new Exception("A late contradiction left the draft available.");
                                reset.PerformClick();
                                example(32, false);
                                example(96, false);
                                example(48, true);
                                example(208, false);
                                example(144, true);
                                if (!edit.Enabled || trial.Pairs.Regressed != 0)
                                    throw new Exception("The previous trial survived reset.");
                                edit.PerformClick();
                                if (!current()) EndExampleView(dialog);
                                return;
                            }
                        }
                        dialog.DialogResult = DialogResult.Cancel;
                    };
                    // Surface a failed preview to the check runner, outside
                    // the modal message loop on the private desktop.
                    if (preview) dialog.Shown += delegate
                    {
                        try { exerciseImages(); }
                        catch (Exception ex) { previewFailure = ex; dialog.DialogResult = DialogResult.Cancel; }
                    };
#endif
                    timer.Start();
                    try
                    {
                        var answer = dialog.ShowDialog(this);
#if CHECKS
                        if (previewFailure != null) throw new Exception("Image preview failed. " + previewFailure.Message, previewFailure);
#endif
                        if (answer != DialogResult.OK || !current() || !trial.Ready || !labelled) return;
                        foreach (Control field in properties.Controls)
                            if (field is TextBox && field.AccessibleName == "at least")
                            {
                                field.Text = trial.Proposed.ToString("0.####", CultureInfo.InvariantCulture);
                                output.Text = "Min match changed in the draft. Check actions wired to out before saving.";
                                break;
                            }
                    }
                    finally
                    {
                        timer.Stop();
                        if (view.Image != null) view.Image.Dispose();
                    }
                }
            }

            private bool ValidSettings()
            {
                if (invalid == null) return true;
                output.Text = "Correct the highlighted setting before continuing.";
                invalid.Focus();
                return false;
            }

            private int PictureSettings(SkillsNode node)
            {
                string id = PictureId(node);
                Bitmap picture;
                bool found = thumbnails.TryGetValue(node, out picture);
                var view = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = InputWell,
                    Image = picture, AccessibleName = "Drop a replacement icon here" };
                ImageDrop(view, node);
                Label identity = Caption(found ? "ID " + id.Substring(0, 8) : id.Length == 0 ? "Drop image" : "Missing image");
                Button browse = DialogButton("Browse", 0, 0, 76, GoldInk);
                Theme(browse, GoldInk);
                browse.Click += delegate { BrowseImage(node); };
                var prompt = Caption("Instructions for review");
                TextBox instruction = Box("instruction");
                instruction.MaxLength = 300;
                instruction.Multiline = instruction.WordWrap = instruction.AcceptsReturn = true;
                instruction.Text = SkillsData.Text(SkillsData.Field(node.Set, "instruction"));
                instruction.TextChanged += delegate
                {
                    node.Set["instruction"] = instruction.Text;
                    originals[node]["set"] = node.Set;
                    Changed();
                };
                properties.Controls.AddRange(new Control[] { view, identity, browse, prompt, instruction });
                Place(view, 10, 6, 192, 68);
                Place(identity, 10, 78, 112, 27);
                Place(browse, 126, 78, 76, 27);
                Place(prompt, 10, 109, 192, 22);
                Place(instruction, 10, 132, 192, 64);
                WatchText(instruction);
                var test = DialogButton("Test images", 0, 0, 192, GoldInk);
                Theme(test, GoldInk);
                test.Enabled = found && !SiteMode;
                test.Click += delegate { ImageExamples(node); };
                properties.Controls.Add(test);
                Place(test, 10, 199, 192, 25);
                return 226;
            }

            private void Inspect(SkillsNode node)
            {
                selected = node;
                invalid = null;
                properties.StopGlide();
                properties.AutoScrollPosition = Point.Empty;
                while (properties.Controls.Count > 0) properties.Controls[0].Dispose();
                nodeTitle.Text = "PROPERTIES";
                if (node != null)
                {
                    SkillsDef def = catalog.Find(node.Type);
                    nodeTitle.Text = "#" + node.Id + "  " + def.Title;
                    var hint = Caption(node.Type == "colour" ?
                        "Use 0 to 1 for area and share. Set Below to true to trigger under the minimum." :
                        node.Type == "goal_set" ? "Use open, done, dropped or replace. Output can be a detector or word:ready." : def.About);
                    hint.ForeColor = Muted;
                    properties.Controls.Add(hint);
                    Place(hint, 10, 4, 192, 58);
                    int y = string.IsNullOrEmpty(def.About) ? 8 : 66;
                    if (node.Type == "ident") { hint.Visible = false; y = PictureSettings(node); }
                    bool lesson = graph.Lesson != null && node.Type == "seen" &&
                        string.Equals(SkillsData.Text(SkillsData.Field(node.Set, "label")), graph.Lesson[0], StringComparison.OrdinalIgnoreCase);
                    foreach (string[] row in def.Settings)
                    {
                        string key = row[0], kind = row[1];
                        if (node.Type == "ident" && (key == "image" || key == "instruction")) continue;
                        object value;
                        if (!node.Set.TryGetValue(key, out value)) def.Defaults.TryGetValue(key, out value);
                        Label label = Caption(SiteMode && key == "new label" ? "result label or state" : key);
                        int x = 10, width = 192, step = 53;
                        if (node.Type == "colour")
                        {
                            width = 92;
                            if (key == "left" || key == "width" || key == "red" || key == "blue" || key == "at least")
                                step = 0;
                            else x = 110;
                            label.Text = key == "at least" ? "Min share" :
                                char.ToUpperInvariant(key[0]) + key.Substring(1);
                        }
                        if (node.Type == "ident")
                        {
                            // Fit all six fractions directly below the note. Other settings
                            // can still use the full inspector width.
                            if (key == "size" || key == "left" || key == "width") { width = 92; step = 0; }
                            if (key == "at least" || key == "top" || key == "height") { width = 92; x = 110; }
                            label.Text = key == "size" ? "Icon width" : key == "at least" ? "Min match" : "Area " + key;
                        }
                        properties.Controls.Add(label);
                        Place(label, x, y, width, 21);
                        TextBox entry = Box(key);
                        if (SiteMode)
                        {
                            entry.MaxLength = key == "destination" ? 253 : key == "action" ? 32 : 57;
                            if (key == "new label") entry.AccessibleName = "result label or state";
                        }
                        entry.Text = Convert.ToString(value, CultureInfo.InvariantCulture);
                        properties.Controls.Add(entry);
                        Place(entry, x, y + 22, width, 24);
                        y += step;
                        if (SiteMode && key == "new label")
                        {
                            var panelHint = Caption("");
                            properties.Controls.Add(panelHint);
                            entry.Multiline = true;
                            entry.KeyPress += delegate(object sender, KeyPressEventArgs press)
                            { if (press.KeyChar == '\r') press.Handled = true; };
                            Action describe = delegate
                            {
                                int lines = entry.GetLineFromCharIndex(entry.TextLength) + 1;
                                entry.Height = Math.Max(P(24), Math.Min(5, lines) * entry.Font.Height + P(7));
                                panelHint.Bounds = new Rectangle(entry.Left, entry.Bottom + P(5), entry.Width, P(64));
                                string group = Job.ControlProof.Group(entry.Text);
                                if (!Job.ControlProof.Nested(entry.Text) || Job.ControlProof.Before(entry.Text) == null)
                                { panelHint.Text = ""; return; }
                                string[] parts = group.Split('/', '|');
                                panelHint.Text = "Panel  " + parts[0] + "\nGroup  " + parts[1].Trim() + "\nAlso visible  " + parts[2].Trim();
                            };
                            entry.TextChanged += delegate { describe(); };
                            describe();
                            y += 64;
                        }
                        if (kind != "number" && kind != "text" && kind != "true/false")
                        {
                            entry.Text = "Edit in JSON";
                            entry.ReadOnly = true;
                            continue;
                        }
                        entry.TextChanged += delegate
                        {
                            double number = 0;
                            bool flag = false;
                            double[] range;
                            bool valid = kind == "text" || (kind == "true/false" ? bool.TryParse(entry.Text, out flag) :
                                double.TryParse(entry.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
                                !double.IsNaN(number) && !double.IsInfinity(number) &&
                                (!def.Clamps.TryGetValue(key, out range) || number >= range[0] && number <= range[1]));
                            entry.ForeColor = valid ? Ink : Danger;
                            entry.Tag = !valid;
                            invalid = null;
                            foreach (Control field in properties.Controls) if (object.Equals(true, field.Tag)) invalid = field as TextBox;
                            if (valid)
                            {
                                node.Set[key] = kind == "number" ? (object)number : kind == "true/false" ? (object)flag : entry.Text;
                                originals[node]["set"] = node.Set;
                                if (lesson && key == "label") SkillsData.Fields(data["lesson"])["start"] = graph.Lesson[0] = entry.Text;
                                canvas.RefreshArea();
                            }
                            output.Text = node.Type == "site_search" ? "Check validates the host and query key locally. Save pauses this card." :
                                SiteMode ? "Use the exact visible labels. Check validates the entire chain locally." :
                                invalid == null ? "Dry try checks this draft without sending input." :
                                "Check " + invalid.AccessibleName + ". Enter a number within its limits or true or false for a switch.";
                            Changed();
                        };
                    }
                    if (lesson)
                    {
                        foreach (string field in new[] { "success", "failure" })
                        {
                            int slot = field == "success" ? 1 : 2;
                            var label = Caption("Lesson " + field);
                            var entry = Box("Lesson " + field);
                            entry.Text = graph.Lesson[slot];
                            properties.Controls.Add(label);
                            properties.Controls.Add(entry);
                            Place(label, 10, y, 192, 21);
                            Place(entry, 10, y + 22, 192, 24);
                            y += 53;
                            entry.TextChanged += delegate
                            {
                                SkillsData.Fields(data["lesson"])[field] = graph.Lesson[slot] = entry.Text;
                                output.Text = "Lesson changed. Recheck the start, success and failure labels before running.";
                                Changed();
                            };
                        }
                    }
                    if (y == 8) { hint.Text = "This node has no settings. Use its pins to connect it."; }
                }
                UpdateActions();
                canvas.Invalidate();
            }

            // Graph coordinates are independent of DPI and scroll position. Pin types come
            // from the same catalogue and page as the runner, including custom nodes.
            private sealed class Diagram : ScrollableControl
            {
                private readonly GameBlueprints desk;
                private const int Card = 162;
                private sealed class Port
                {
                    internal SkillsNode Node;
                    internal string Name, Kind;
                    internal Point At;
                    internal bool Output;
                }
                private readonly List<Port> ports = new List<Port>();
                private readonly Dictionary<SkillsNode, int> heights = new Dictionary<SkillsNode, int>();
                private SkillsNode dragged;
                private Port pending;
                private Point grip, cursor;

                internal Diagram(GameBlueprints owner)
                {
                    desk = owner;
                    DoubleBuffered = ResizeRedraw = AutoScroll = true;
                    BackColor = BoardBase;
                    AccessibleName = "Blueprint canvas";
                    TabStop = true;
                }

                internal SkillsNode CardAt(Point point)
                {
                    return desk.page.Nodes.FindLast(n => n.Type == "ident" &&
                        new Rectangle(desk.positions[n], new Size(Card, heights[n])).Contains(point));
                }

                internal Point World(Point screen)
                {
                    return new Point((int)((screen.X - AutoScrollPosition.X) / desk.FrameScale),
                        (int)((screen.Y - AutoScrollPosition.Y) / desk.FrameScale));
                }

                internal void ResetView()
                {
                    pending = null;
                    dragged = null;
                    RefreshArea();
                    AutoScrollPosition = Point.Empty;
                }

                internal void Reveal(Point at)
                {
                    RefreshArea();
                    AutoScrollPosition = new Point(desk.P(Math.Max(0, at.X - 48)), desk.P(Math.Max(0, at.Y - 40)));
                }

                internal void RefreshArea()
                {
                    ports.Clear();
                    heights.Clear();
                    if (desk.page == null) return;
                    int width = 0, height = 0;
                    foreach (SkillsNode node in desk.page.Nodes)
                    {
                        Point pos = desk.positions[node];
                        var pins = SkillsGraph.PinsOf(desk.catalog.Find(node.Type), node, desk.graph, desk.page);
                        int rows = Math.Max(1, Math.Max(pins[0].Length, pins[1].Length));
                        heights[node] = (node.Type == "ident" ? 154 : desk.SiteMode ? 84 : 62) + rows * 20;
                        width = Math.Max(width, pos.X + Card + 24);
                        height = Math.Max(height, pos.Y + heights[node] + 24);
                        for (int side = node.Type == "site_search" ? 2 : desk.SiteMode && node.Type == "site_label" ? 1 : 0; side < 2; side++)
                            for (int row = 0; row < pins[side].Length; row++)
                                ports.Add(new Port { Node = node, Output = side == 1, Name = pins[side][row][0],
                                    Kind = pins[side][row][1], At = new Point(pos.X + side * Card, pos.Y + 43 + row * 20) });
                    }
                    AutoScrollMinSize = new Size(desk.P(width), desk.P(height));
                    Invalidate();
                }

                private static Color Tint(Port port)
                {
                    return port.Kind == "exec" ? Ink : port.Kind == "number" ? Gold :
                        port.Kind == "point" ? Reef : Coral;
                }

                private static void Wire(Graphics g, Color color, Point a, Point b)
                {
                    int reach = Math.Max(24, Math.Min(120, Math.Abs(a.X - b.X) / 2));
                    using (Pen pen = new Pen(color, 2))
                        g.DrawBezier(pen, a, new Point(a.X + reach, a.Y), new Point(b.X - reach, b.Y), b);
                }

                private static void TextAt(Graphics g, string text, Font font, Color color, Rectangle rect, bool right = false)
                {
                    using (var format = new StringFormat { Alignment = right ? StringAlignment.Far : StringAlignment.Near,
                        LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    using (var ink = new SolidBrush(color)) g.DrawString(text, font, ink, rect, format);
                }

                // Exercise the drawing path even when the smoke editor has no window.
                internal void CheckPaint()
                {
                    using (var image = new Bitmap(desk.P(480), desk.P(240)))
                    using (var graphics = Graphics.FromImage(image))
                    using (var paint = new PaintEventArgs(graphics, new Rectangle(Point.Empty, image.Size)))
                        OnPaint(paint);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    if (desk.page == null) return;
                    Graphics g = e.Graphics;
                    g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
                    g.ScaleTransform(desk.FrameScale, desk.FrameScale);
                    RectangleF view = g.VisibleClipBounds;
                    using (var grid = new Pen(Color.FromArgb(20, Muted)))
                    {
                        for (int y = (int)view.Top / 20 * 20; y < view.Bottom; y += 20)
                            g.DrawLine(grid, view.Left, y, view.Right, y);
                        for (int x = (int)view.Left / 20 * 20; x < view.Right; x += 20)
                            g.DrawLine(grid, x, view.Top, x, view.Bottom);
                    }
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    foreach (SkillsWire wire in desk.page.Wires)
                    {
                        Port output = ports.Find(p => p.Output && p.Node.Id == wire.From && p.Name == wire.FromPin);
                        Port input = ports.Find(p => !p.Output && p.Node.Id == wire.To && p.Name == wire.ToPin);
                        if (output != null && input != null) Wire(g, Tint(output), output.At, input.At);
                    }
                    if (pending != null) Wire(g, Ink, pending.At, cursor);
                    using (Font body = Look.Mono(12f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (Font heading = new Font("Bahnschrift", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        if (desk.page.Nodes.Count == 0)
                        {
                            TextAt(g, "Start with an event", heading, GoldInk, new Rectangle(28, 36, 400, 28));
                            TextAt(g, "Choose a node on the left or a template below.", body, Ink, new Rectangle(28, 64, 410, 25));
                        }
                        var order = desk.SiteMode ? desk.SiteOrder() : null;
                        foreach (SkillsNode node in desk.page.Nodes)
                        {
                            Point pos = desk.positions[node];
                            SkillsDef def = desk.catalog.Find(node.Type);
                            int x = pos.X, y = pos.Y, h = heights[node];
                            var bounds = new Rectangle(x, y, Card, h);
                            if (!g.IsVisible(bounds)) continue;
                            Color accent = def.Kind == "event" ? Sky : def.Kind == "action" ? Reef : def.Kind == "flow" ? Muted : GoldInk;
                            using (var shape = new GraphicsPath())
                            {
                                shape.AddArc(x, y, 14, 14, 180, 90);
                                shape.AddArc(x + Card - 14, y, 14, 14, 270, 90);
                                shape.AddArc(x + Card - 14, y + h - 14, 14, 14, 0, 90);
                                shape.AddArc(x, y + h - 14, 14, 14, 90, 90);
                                shape.CloseFigure();
                                using (var fill = new SolidBrush(CardBase)) g.FillPath(fill, shape);
                                var saved = g.Save();
                                g.SetClip(shape, CombineMode.Intersect);
                                Color shade = Color.FromArgb(accent.R * 86 / 100, accent.G * 86 / 100, accent.B * 86 / 100);
                                using (var top = new LinearGradientBrush(new Rectangle(x, y, Card, 29), shade, accent, 90f))
                                    g.FillRectangle(top, x, y, Card, 29);
                                g.Restore(saved);
                                if (node == desk.selected)
                                    using (var glow = new Pen(Color.FromArgb(85, Gold), 5)) g.DrawPath(glow, shape);
                                using (var outline = new Pen(node == desk.selected ? Gold : Rule, 1)) g.DrawPath(outline, shape);
                            }
                            string number = !desk.SiteMode ? node.Id.ToString() : order == null ? "?" : (order.IndexOf(node) + 1).ToString();
                            TextAt(g, number + "  " + def.Title, heading, InputWell, new Rectangle(x + 9, y, Card - 13, 29));
                            string line = def.Group;
                            if (node.Type == "ident")
                            {
                                Bitmap image;
                                string id = PictureId(node);
                                bool found = desk.thumbnails.TryGetValue(node, out image);
                                if (found) g.DrawImage(image, x + 13, y + h - 114, 136, 64);
                                string caption = found ? "ID " + id.Substring(0, 8) : id.Length > 0 ? "Missing image" : "Drop image here";
                                TextAt(g, caption, body, GoldInk, new Rectangle(x + 9, y + h - 48, Card - 16, 20));
                                line = SkillsData.Text(SkillsData.Field(node.Set, "instruction"));
                                if (string.IsNullOrWhiteSpace(line)) line = "Add instructions";
                            }
                            else if (desk.SiteMode && node.Type == "site_search")
                            {
                                TextAt(g, (string)node.Set["destination"], body, Ink,
                                    new Rectangle(x + 9, y + h - 46, Card - 16, 20));
                                line = "Query key  " + (string)node.Set["query key"];
                            }
                            else if (desk.SiteMode)
                            {
                                string before = (string)node.Set["control label"], after = (string)node.Set["new label"];
                                TextAt(g, before.Length == 0 ? "Control label" : before, body, Ink,
                                    new Rectangle(x + 9, y + h - 46, Card - 16, 20));
                                string group = Job.ControlProof.Group(after);
                                if (group != null && Job.ControlProof.Before(after) != null)
                                {
                                    if (Job.ControlProof.Nested(after)) group = group.Split('/', '|')[1].Trim();
                                    after = Job.ControlProof.State(after).Split(' ')[1].TrimEnd(']') + " in " + group;
                                }
                                // Keep the full typed state in the inspector and
                                // saved card. Both outcomes must fit on the node.
                                else if (Job.ControlProof.Checkbox(after))
                                    after = after == "[checkbox checked]" ? "Checked" : "Unchecked";
                                line = " > " + (after.Length == 0 ? "Label or state" : after);
                            }
                            else if (def.Settings.Count > 0)
                            {
                                string key = def.Settings[0][0];
                                object value;
                                if (!node.Set.TryGetValue(key, out value)) def.Defaults.TryGetValue(key, out value);
                                line = key + "  " + SkillsData.Shown(value);
                            }
                            TextAt(g, line, body, Ink, new Rectangle(x + 9, y + h - 24, Card - 16, 20));
                        }
                        foreach (Port p in ports)
                        {
                            int x = p.At.X, y = p.At.Y;
                            using (var ink = new SolidBrush(Tint(p)))
                            {
                                if (p.Kind == "exec") g.FillPolygon(ink, new[] { new Point(x - 5, y - 6), new Point(x + 6, y), new Point(x - 5, y + 6) });
                                else g.FillEllipse(ink, x - 5, y - 5, 10, 10);
                            }
                            TextAt(g, p.Name.Length == 0 ? (p.Output ? "out" : "in") : p.Name, body, Tint(p),
                                new Rectangle(p.Output ? x - Card / 2 : x + 10, y - 10, Card / 2 - 10, 20), p.Output);
                        }
                    }
                }

#if CHECKS
                internal void CheckPin(int id, bool output, string name, MouseButtons button)
                {
                    Port port = ports.Find(p => p.Node.Id == id && p.Output == output && p.Name == name);
                    if (port == null) throw new Exception("Missing editor pin on " + id);
                    OnMouseDown(new MouseEventArgs(button, 1, desk.P(port.At.X) + AutoScrollPosition.X,
                        desk.P(port.At.Y) + AutoScrollPosition.Y, 0));
                }
#endif
                protected override void OnMouseDown(MouseEventArgs e)
                {
                    base.OnMouseDown(e);
                    Focus();
                    if (desk.page == null || !desk.ValidSettings()) return;
                    cursor = World(e.Location);
                    Port hit = ports.FindLast(p => Math.Abs(p.At.X - cursor.X) <= 10 && Math.Abs(p.At.Y - cursor.Y) <= 10);
                    if (hit != null)
                    {
                        if (e.Button == MouseButtons.Right)
                        {
                            pending = null;
                            int count = desk.page.Wires.RemoveAll(w => hit.Output ? w.From == hit.Node.Id && w.FromPin == hit.Name :
                                w.To == hit.Node.Id && w.ToPin == hit.Name);
                            if (count > 0) { desk.page.Index(); desk.Changed(); }
                            desk.output.Text = "Disconnected " + count + " wire(s).";
                        }
                        else if (hit.Output)
                        {
                            pending = hit;
                            desk.output.Text = "Choose a matching input (" + hit.Kind + "). Click empty space to cancel.";
                        }
                        else if (pending != null)
                        {
                            if (!SkillsData.Fits(pending.Kind, hit.Kind)) desk.output.Text = "These pin types do not match.";
                            else if (desk.SiteMode && (pending.Node == hit.Node || desk.page.Into(hit.Node.Id, hit.Name) != null))
                                desk.output.Text = "Connect to a different step with an unused input.";
                            else if (desk.page.Wires.Exists(w => w.From == pending.Node.Id && w.FromPin == pending.Name && pending.Kind == "exec" ||
                                w.To == hit.Node.Id && w.ToPin == hit.Name && hit.Kind != "exec"))
                                desk.output.Text = "That pin already has a wire. Right-click it to disconnect first.";
                            else
                            {
                                desk.page.Wires.Add(new SkillsWire { From = pending.Node.Id, FromPin = pending.Name, To = hit.Node.Id, ToPin = hit.Name });
                                desk.page.Index();
                                desk.Changed();
                                desk.output.Text = desk.SiteMode ? "Connected. Check verifies that all steps form one path." :
                                    "Connected. Dry try checks the graph without sending input.";
                                pending = null;
                            }
                        }
                        else desk.output.Text = "Choose an output on the right edge of a node first.";
                        Invalidate();
                        return;
                    }
                    pending = null;
                    var hitNode = desk.page.Nodes.FindLast(n => new Rectangle(desk.positions[n], new Size(Card, heights[n])).Contains(cursor));
                    desk.Inspect(hitNode);
                    if (hitNode != null && e.Button == MouseButtons.Left)
                    {
                        dragged = hitNode;
                        grip = new Point(cursor.X - desk.positions[dragged].X, cursor.Y - desk.positions[dragged].Y);
                        Capture = true;
                    }
                }

                protected override void OnMouseMove(MouseEventArgs e)
                {
                    base.OnMouseMove(e);
                    cursor = World(e.Location);
                    if (pending != null) Invalidate();
                    if (dragged == null || e.Button != MouseButtons.Left || !Capture) return;
                    Point at = new Point(Math.Max(8, cursor.X - grip.X), Math.Max(8, cursor.Y - grip.Y));
                    if (at == desk.positions[dragged]) return;
                    desk.positions[dragged] = at;
                    desk.originals[dragged]["x"] = at.X;
                    desk.originals[dragged]["y"] = at.Y;
                    desk.Changed();
                    RefreshArea();
                }

                protected override void OnMouseUp(MouseEventArgs e)
                {
                    base.OnMouseUp(e);
                    dragged = null;
                    Capture = false;
                }
            }
        }
    }
}
