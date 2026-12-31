#if !CROSS
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // A campaign answer cannot approve a tool, a phone request or a held click.
        private bool CampaignReply(string text, int ticket, Agent voiceAgent)
        {
            Job waiting = job;
            if (waiting == null || waiting.Campaign == null || !waiting.Campaign.Pending ||
                Security.FromMod(text) || !PrivateCampaign()) return false;
            bool yes = waiting.Campaign.Accept(text, ticket, SimTime.UtcNow);
            if (!yes)
            {
                job = null;
                RemoteJobEnd(waiting, "stopped", null);
                if (!waiting.Campaign.Declined && !waiting.Campaign.Expired && !waiting.Campaign.Uncertain) return false;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string result = waiting.Campaign.Uncertain ? "I left the game alone. Ask me to resume when you're sure." :
                    waiting.Campaign.Expired ? "That campaign question expired. I left the game alone." :
                    "Okay, I'll leave the old goal alone.";
                try
                {
                    if (yes)
                    {
                        lock (mouseGate)
                        {
                            if (asking != ticket || job != waiting || !PrivateCampaign())
                            {
                                if (job == waiting) job = null;
                                return;
                            }
                            result = Worked(waiting);
                        }
                    }
                }
                catch (Exception error) { Brain.Caught(error); result = "I stopped while checking that campaign."; }
                if (asking != ticket || quitting) return;
                if (voiceAgent != null)
                {
                    voiceAgent.Tell("Report this game job result once without running another tool. " + result);
                    ToolSent(voiceAgent);
                }
                else Post(delegate { if (asking == ticket) Answer(ticket, result, TalkState.Talking); });
            });
            return true;
        }

        private bool PrivateCampaign()
        {
            return !quitting && !Brain.OnAir && !StreamSafe.On && !Computer.Streaming && !CallModeOn &&
                remoteJobPhone == null && RemoteAskerFor(asking, false) == null && Security.Holding == null &&
                asking != escAsk && job != null && (job.Cancelled == null || !job.Cancelled());
        }
    }

    // Only a current play request can use the result. Never turn a reply into a saved action or a save ID.
    internal sealed class CampaignOffer
    {
        private readonly string game, goal, folder;
        private readonly int turn;
        private readonly DateTime created;
        private readonly bool mouseEnabled;
        private readonly int generation = SkillsExamples.Generation;
        private IntPtr verifiedWindow;
        private string program;
        private System.Drawing.Rectangle bounds;
        private Evidence confirmed;
        private Func<bool> permitted;
        private Func<Sight> inspect;
        private Action<Sight> readLabels;
        private volatile bool invalid;
        private long lastProof, lastReflex;
        private int ownerTurn;
        private Job heldJob;
        private string heldKey, heldRisk;
        private DateTime heldAt;
        private static long Ticks { get { return System.Diagnostics.Stopwatch.GetTimestamp(); } }
        private static readonly long Frequency = System.Diagnostics.Stopwatch.Frequency;
        internal bool Uncertain { get; private set; }
        private bool asked, accepted, ended;
        internal bool Pending { get { return asked && !accepted && !ended; } }
        internal bool Checked { get; private set; }
        internal bool Declined { get; private set; }
        internal bool Expired { get; private set; }

        private CampaignOffer(string name, string objective, int ticket, DateTime now)
        {
            game = name;
            goal = objective;
            folder = GameNotes.Folder;
            turn = ticket;
            created = now;
            mouseEnabled = Security.On(Security.Mouse);
        }

#if CHECKS
        internal static CampaignOffer CheckPending(int ticket)
        {
            return new CampaignOffer("Test game", "Test objective", ticket, SimTime.UtcNow) { asked = true };
        }
#endif

        internal static CampaignOffer For(string request, int ticket, DateTime now)
        {
            if (!Regex.IsMatch(request ?? "", @"\b(?:continue|resume|pick (?:it )?up where|carry on|where (?:we|you|I) left off)\b", RegexOptions.IgnoreCase)) return null;
            string name = Computer.PlayingGame(request);
            if (string.IsNullOrWhiteSpace(name) || !Computer.ScreenNames(request, name)) return null;
            string objective = GameNotes.PreviousGoal(name);
            return string.IsNullOrWhiteSpace(objective) ? null : new CampaignOffer(name, objective, ticket, now);
        }

        private bool Fresh(DateTime now)
        {
            return now >= created && now - created <= Hands.PushWindow && SameSession();
        }

        private bool SameSession()
        {
            return SkillsExamples.Generation == generation && GameNotes.Folder == folder &&
                Security.On(Security.Mouse) == mouseEnabled;
        }

        internal string GoalFor(string name)
        {
            if (!Checked || !Live()) return null;
            if (name == game && GameNotes.PreviousGoal(game) == goal) return goal;
            Invalidate();
            return null;
        }

        internal bool Current(Sight view)
        {
            if (!Live() || !SameWindow(view) || view.Window != verifiedWindow || view.Program != program ||
                view.Bounds != bounds || GameNotes.PreviousGoal(game) != goal ||
                !confirmed.Compatible(Observe(view, true), false)) return Invalidate();
            return true;
        }

        private bool Invalidate() { invalid = true; return false; }

        // The reflex loop uses this cheap ownership check, never an extra OCR
        // pass per tick. A changed campaign cannot become current again.
        internal bool Live()
        {
            if (invalid || !Checked || !SameSession() || !permitted() || verifiedWindow != Computer.Front())
                return Invalidate();
            return true;
        }

        // Neither a cached click nor another graph's newer frame may renew
        // an earlier instruction while its target is being resolved.
        internal Func<bool> Instruction()
        {
            long issued = System.Threading.Interlocked.Read(ref lastProof);
            return () => issued != 0 && issued == System.Threading.Interlocked.Read(ref lastProof) &&
                Ticks - issued <= 4 * Frequency && Live();
        }

        internal bool ReflexCurrent()
        {
            // At half rate there is one second between scheduled reads. Allow
            // the existing frame age bound, then release instead of acting blind.
            long seen = System.Threading.Interlocked.Read(ref lastReflex);
            if (seen == 0 || Ticks - seen > Frequency * (SkillsEyes.ReadEvery * 2 + SkillsEyes.StaleAfter))
                return Invalidate();
            return Live();
        }

        // A normal in-job approval arrives on a new ticket. Only this
        // private action can cross that one turn. Recheck before dispatch.
        internal void Hold(Job job, DateTime now)
        {
            lock (this)
            {
                if (!Live() || job.Campaign != this || job.Waiting.Key == null) return;
                heldJob = job;
                heldKey = Hands.CallKey(job.Waiting.Key, job.Waiting.Value);
                heldRisk = job.Risk;
                heldAt = now;
                System.Threading.Interlocked.Exchange(ref lastProof, 0);
            }
        }

        internal bool Approve(Job job, string answer, int ticket, DateTime now, Func<bool> allowed)
        {
            lock (this)
            {
                Job held = heldJob;
                heldJob = null;
                if (invalid || !Checked || held != job || job.Campaign != this || job.Waiting.Key == null ||
                    Question(answer) || !Companion.JobApproval(answer) || ticket != ownerTurn + 1 || now < heldAt || now - heldAt > Hands.PushWindow ||
                    !SameSession() || !allowed() || verifiedWindow != Computer.Front() ||
                    job.Risk != heldRisk || Hands.CallKey(job.Waiting.Key, job.Waiting.Value) != heldKey)
                    return Invalidate();
                permitted = allowed;
                ownerTurn = ticket;
                return true;
            }
        }

        internal bool BeforeInput(bool startingReflex = false)
        {
            if (!Current(Computer.Glimpse())) return false;
            long started = Ticks;
            Sight view = inspect();
            if (!Current(view) || Ticks - started > 4 * Frequency) return Invalidate();
            if (readLabels != null && !view.Bounds.IsEmpty) readLabels(view);
            if (!Current(view) || !confirmed.Compatible(Observe(view), true) ||
                !Current(Computer.Glimpse()) || Ticks - started > 4 * Frequency) return Invalidate();
            System.Threading.Interlocked.Exchange(ref lastProof, started);
            if (startingReflex) System.Threading.Interlocked.Exchange(ref lastReflex, started);
            return Live();
        }

        // A fresh reflex frame may maintain the same evidence. It cannot
        // approve another goal, job or pending desktop instruction.
        internal void Watch(List<string> lines)
        {
            if (!Live()) return;
            var evidence = new Evidence(goal);
            if (lines != null) foreach (string line in lines) evidence.Add(line);
            if (!confirmed.Compatible(evidence, true) || GameNotes.PreviousGoal(game) != goal) Invalidate();
            else System.Threading.Interlocked.Exchange(ref lastReflex, Ticks);
        }

        private bool SameWindow(Sight view)
        {
            return view != null && view.Problem == null && view.Window != IntPtr.Zero && view.Window == Computer.Front() &&
                !Computer.Browsers.IsMatch(view.Program ?? "") && Computer.GameWindow(view) &&
                string.Equals(GameNotes.Name(view.Title), game, StringComparison.OrdinalIgnoreCase);
        }

        // Labels constrain the owner's answer for this job only. A window
        // title, quest label or save name alone never identifies a campaign.
        private sealed class Evidence
        {
            private static readonly Regex Label = new Regex(
                @"^\s*(?:(?:current|active)\s+)?(objective|goal|quest|mission|world|campaign|save(?: slot| revision)?|checkpoint)\s*[:\-]\s*(.*?)\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            private static readonly Regex Transition = new Regex(
                @"^\s*(?:loading(?: (?:world|save|game|campaign))?[.…]*|load (?:game|save)|select (?:a )?(?:save|world|campaign))\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            private readonly string wanted;
            private readonly Dictionary<string, string> labels = new Dictionary<string, string>();
            private bool conflict, found;

            internal Evidence(string goal) { wanted = GameNotes.ObjectiveName(goal); }

            internal void Add(string line, bool brief = false)
            {
                if (string.IsNullOrWhiteSpace(line) || conflict) return;
                if (Transition.IsMatch(line)) { conflict = true; return; }
                Match match = Label.Match(line);
                if (!match.Success) return;
                string key = match.Groups[1].Value.ToLowerInvariant();
                string value = Regex.Replace(match.Groups[2].Value, @"\s+", " ").Trim();
                // ReadWindow abbreviates ordinary prompt text at 57+3.
                // It cannot approve a goal or veto a matching prefix. Only
                // the uncapped campaign read can authorize input.
                if (brief && line.Length == 60 && line.EndsWith("...") &&
                    wanted.StartsWith(value.Substring(0, Math.Max(0, value.Length - 3)), StringComparison.OrdinalIgnoreCase)) return;
                if (value.Length == 0 || value.Length > 512 || value.EndsWith("...") || value.EndsWith("…") ||
                    Question(value)) { conflict = true; return; }
                if (key == "objective" || key == "goal" || key == "quest" || key == "mission")
                {
                    if (string.Equals(GameNotes.ObjectiveName(value), wanted, StringComparison.OrdinalIgnoreCase)) found = true;
                    else conflict = true;
                    return;
                }
                string previous;
                if (labels.TryGetValue(key, out previous) && previous != value) conflict = true;
                else labels[key] = value;
            }

            internal bool Compatible(Evidence next, bool full)
            {
                if (conflict || !found || next.conflict || full && (!next.found || labels.Count != next.labels.Count))
                    return false;
                foreach (var row in next.labels)
                {
                    string prior;
                    if (!labels.TryGetValue(row.Key, out prior) || prior != row.Value) return false;
                }
                return true;
            }
        }

        private Evidence Observe(Sight view, bool brief = false)
        {
            var evidence = new Evidence(goal);
            foreach (string word in view.Words) evidence.Add(word, brief);
            foreach (Target t in view.Targets)
                if (t != null && !t.Secret && t.Role == "words" && t.Box.Width > 0 && t.Box.Height > 0 &&
                    view.Bounds.Contains(t.Box)) evidence.Add(t.Name);
            return evidence;
        }

        private static bool Question(string text)
        {
            return Regex.IsMatch(text ?? "", @"[?¿？؟፧՞;]");
        }

        internal bool Accept(string answer, int ticket, DateTime now)
        {
            lock (this)
            {
                if (!Pending) return false;
                bool question = Question(answer);
                answer = Hands.Asked(answer);
                Declined = Regex.IsMatch(answer ?? "", @"^(?:no|nope|nah|no thanks|cancel|stop|never ?mind|different campaign)$", RegexOptions.IgnoreCase);
                bool yes = Regex.IsMatch(answer ?? "", @"^(?:yes|yeah|yep|same campaign|it is)(?: please)?$", RegexOptions.IgnoreCase);
                Uncertain = question && (yes || Declined);
                accepted = yes && !question && ticket == turn + 1 && Fresh(now);
                Expired = yes && !question && !accepted;
                ended = !accepted;
                return accepted;
            }
        }

        internal string Check(int ticket, DateTime now, Func<bool> allowed, Func<Sight> read, Action<Sight> readText)
        {
            lock (this)
            {
                const string stopped = "I paused because I couldn't verify the earlier campaign.";
                if (ended || !allowed() || !Fresh(now)) { ended = true; return stopped; }
                if (!asked && ticket == turn)
                {
                    asked = true;
                    return "Is this the same campaign as last time? If so, show me the current objective so I can check it.";
                }
                ended = true;
                if (!accepted || ticket != turn + 1 || GameNotes.PreviousGoal(game) != goal) return stopped;
                long started = Ticks;
                if (!SameWindow(Computer.Glimpse())) return stopped;
                Sight screen = read();
                if (!allowed() || !Fresh(SimTime.UtcNow) || !SameWindow(screen) || Ticks - started > 4 * Frequency) return stopped;
                if (!screen.Bounds.IsEmpty && readText != null) readText(screen);
                Evidence seen = Observe(screen);
                if (!SameWindow(screen) || !seen.Compatible(seen, true))
                    return "I couldn't verify one current objective and campaign, so I left the game alone.";
                Sight front = Computer.Glimpse();
                if (!SameWindow(front) || front.Window != screen.Window || front.Bounds != screen.Bounds ||
                    front.Program != screen.Program || GameNotes.PreviousGoal(game) != goal ||
                    !allowed() || !Fresh(SimTime.UtcNow) || Computer.Front() != screen.Window ||
                    Ticks - started > 4 * Frequency) return stopped;
                if (!seen.Compatible(Observe(front, true), false)) return stopped;
                verifiedWindow = screen.Window;
                program = screen.Program;
                bounds = screen.Bounds;
                confirmed = seen;
                permitted = allowed;
                ownerTurn = ticket;
                inspect = read;
                readLabels = readText;
                Checked = true;
                return null;
            }
        }
    }
}
#endif
