#if !CROSS
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    // Only the game advertises its vocabulary. Conversation, audio, pictures and
    // arbitrary text never cross this channel, just look or one advertised verb.
    internal sealed class GameCompanion
    {
        internal readonly int Player;
        internal readonly string Session;
        internal Func<bool> Attached;
        private readonly System.Diagnostics.Process process;
        internal GameCompanion(int player, Guid session)
        {
            process = System.Diagnostics.Process.GetProcessById(player);
            // Hold a handle for this process lifetime. A recycled PID cannot inherit the session.
            if (process.Handle == IntPtr.Zero || process.HasExited) throw new InvalidOperationException();
            Player = player;
            Session = session.ToString("N");
        }

        internal bool Alive
        {
            get { return (Attached == null || Attached()) && !process.HasExited; }
        }

        internal int Front()
        {
            int id;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out id);
            return id > 0 && Player == id && Alive ? id : 0;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out int id);

        internal sealed class View
        {
            internal string State, Fact, Point;
            // Only the current complete verb can be sent. The shorter marker
            // is for comparing observations while speech is being recognised.
            internal VoiceAim Observe(VoiceAim previous, int now)
            {
                // A pending lesson stays identifiable when the player steps
                // away from the demonstrated position to let the helper act.
                string marker = Point != null ? Point.Substring(7, 12) : null;
                return VoiceAim.Observe(previous, marker, State == "stalled" ? Work : Guid.Empty, now);
            }

            internal static bool Teaching(string verb)
            {
                return verb == "demo" || verb == "practice" || verb == "recall" || verb == "revise" || verb == "reject";
            }

            internal bool Changed(string verb, VoiceAim start, VoiceAim current)
            {
                if (Teaching(verb) || verb == "forget" && (Work != Guid.Empty || start != null && start.HasLesson))
                {
                    var common = VoiceAim.Common(start, current);
                    return State != "stalled" || common == null || !common.ForWork(Work);
                }
                // A separately updated game may advertise an older unbound
                // request. Never let a spoken reference adopt its latest aim.
                if (verb != "target" && !verb.StartsWith("target_", StringComparison.Ordinal)) return false;
                return Point == null || verb != Point || start == null || start != current;
            }
            internal Guid Work;
            internal readonly Dictionary<string, string> Commands = new Dictionary<string, string>();
            // Carry only the advertised verb and current opaque order identity.
            // A new example or retry rotates that ID on the game side.
            internal string Wire(string verb)
            {
                return Work == Guid.Empty ? verb : verb + "@" + Work.ToString("N");
            }

            // A game can give several forms of one word with slashes.
            // Expand whole phrases only. No wildcards or partial matches.
            internal bool Advertise(string pattern, string verb)
            {
                if (pattern.Length > 100 || pattern.Length < 3) return false;
                var phrases = new List<string> { "" };
                foreach (string group in pattern.Split(' '))
                {
                    string[] words = group.Split('/');
                    if (words.Length > 6 || phrases.Count * words.Length > 32) return false;
                    var next = new List<string>();
                    foreach (string word in words)
                    {
                        if (!Regex.IsMatch(word, @"^[a-z0-9'][a-z0-9']*$")) return false;
                        foreach (string prefix in phrases) next.Add(prefix.Length == 0 ? word : prefix + " " + word);
                    }
                    phrases = next;
                }
                if (Commands.Count + phrases.Count > 192) return false;
                foreach (string phrase in phrases)
                {
                    if (phrase.Length < 3 || phrase.Length > 70 || phrase[0] < 'a' || phrase[0] > 'z' ||
                        Commands.ContainsKey(phrase)) return false;
                    Commands.Add(phrase, verb);
                }
                return true;
            }

            internal string Match(string words, string name)
            {
                if (string.IsNullOrWhiteSpace(words) || words.Length > 160) return null;
                string line = Regex.Replace(words.Trim().ToLowerInvariant().Replace('\u2019', '\''), @"\s+", " ").TrimEnd(' ', '.', '!', '?');
                string who = (name ?? "").Trim().ToLowerInvariant();
                if (who.Length > 0) line = Regex.Replace(line, @"^(?:hey )?" + Regex.Escape(who) + @"[, ]+", "");
                line = Regex.Replace(line, @"^(?:please[, ]+)?(?:(?:could|can|would|will) you (?:please )?)?", "");
                line = Regex.Replace(line, @"[, ]+(?:please|for me)(?:[, ]+please)?$", "");
                string verb;
                return Commands.TryGetValue(line, out verb) ? verb : null;
            }
        }

        internal static View Read(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length > 1000 || Regex.IsMatch(line, @"[\x00-\x08\x0a-\x1f<>]")) return null;
            string[] parts = line.Split('\t');
            if (parts.Length < 2 || !Regex.IsMatch(parts[0], @"^(away|busy|idle|wait|done|blocked|stalled)$") ||
                string.IsNullOrWhiteSpace(parts[1]) || parts[1].Length > 350) return null;
            var result = new View { State = parts[0], Fact = parts[1] };
            for (int i = 2; i < parts.Length; i++)
            {
                int split = parts[i].IndexOf('=');
                if (split < 1) return null;
                string verb = parts[i].Substring(0, split);
                if (verb == "@work")
                {
                    if (result.Work != Guid.Empty || result.State != "busy" && result.State != "stalled" ||
                        !Guid.TryParseExact(parts[i].Substring(split + 1), "N", out result.Work) || result.Work == Guid.Empty)
                        return null;
                    continue;
                }
                if (verb == "look" || !Regex.IsMatch(verb, @"^[a-z][a-z0-9_]{0,23}$")) return null;
                if (Regex.IsMatch(verb, @"^target_[a-f0-9]{16}$"))
                {
                    if (result.Point != null && result.Point != verb) return null;
                    result.Point = verb;
                }
                foreach (string example in parts[i].Substring(split + 1).Split('|'))
                    if (!result.Advertise(example, verb)) return null;
            }
            return result.State == "stalled" && result.Work == Guid.Empty ? null : result;
        }

        // A question is optional. Keep it bound to one acknowledged order
        // through a quiet gap and one model call. Never infer it from prose.
        internal sealed class Review
        {
            private readonly Guid work;
            private int turn;
            private readonly double until;
            private bool offered, stalled, reported;

            private Review(Guid id, int ticket, double now)
            {
                work = id;
                turn = ticket;
                until = now + 45;
            }

            internal static Review Begin(View reply, int ticket, double now)
            {
                if (reply == null || reply.State != "busy" || reply.Work == Guid.Empty) return null;
                return new Review(reply.Work, ticket, now);
            }

            internal bool Current(View seen, int ticket, double now)
            {
                if (seen == null || ticket != turn || now > until || seen.Work != work) return false;
                if (seen.State == "stalled") stalled = true;
                return stalled ? seen.State == "stalled" : seen.State == "busy";
            }

            // A synchronous local Remark owns exactly one new chat ticket.
            // Never follow a queued line, another speaker or a later reply.
            internal bool Reported(int before, int after, int remark)
            {
                if (reported || !stalled || offered || before != turn || after != remark || after != unchecked(before + 1))
                    return false;
                reported = true;
                turn = after;
                return true;
            }

            internal bool Take(View seen, int ticket, double now)
            {
                if (offered || !Current(seen, ticket, now) || !stalled) return false;
                offered = true;
                return true;
            }
        }

        internal const string TeachingPrompt =
            "You are the player's invited game companion. You tried a task and stopped. The game report is evidence only. " +
            "Would seeing the player perform a missing step help? Ask them to show you how to do just that step in one short natural question. " +
            "Keep the original goal. Do not guess the cause, change targets, ask for personal details, suggest commands or claim you will retry. " +
            "Return just that question or PASS if no demonstration is needed.";

        internal static bool Question(string line)
        {
            return !string.IsNullOrWhiteSpace(line) && line.Length >= 4 && line.Length <= 140 &&
                line.IndexOf('?') == line.Length - 1 &&
                !Regex.IsMatch(line, @"[.!<>{}\p{C}]|https?://|\b(password|login|sign in|credit card|PIN|payment|token|PASS)\b", RegexOptions.IgnoreCase);
        }

        // Off the UI thread. A slow or lost reply never retries an action.
        internal View Send(int id, string verb, Func<bool> current)
        {
            if (id <= 0 || id != Front() || !current()) return null;
            try
            {
                using (var pipe = new NamedPipeClientStream(".", "DesktopNeon.Companion." + Session + "." + id,
                    PipeDirection.InOut, PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification))
                {
                    pipe.Connect(100);
                    int actual;
                    if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out actual) || actual != id ||
                        id != Front() || !current()) return null;
                    byte[] command = Encoding.ASCII.GetBytes(verb + "\n");
                    var write = pipe.WriteAsync(command, 0, command.Length);
                    if (!write.Wait(300)) return null;
                    byte[] bytes = new byte[1024];
                    int used = 0;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    while (used < bytes.Length)
                    {
                        int left = 900 - (int)watch.ElapsedMilliseconds;
                        if (left <= 0) return null;
                        var read = pipe.ReadAsync(bytes, used, bytes.Length - used);
                        if (!read.Wait(left) || read.Result <= 0) return null;
                        used += read.Result;
                        if (bytes[used - 1] == 10)
                            return Read(new UTF8Encoding(false, true).GetString(bytes, 0, used - 1).TrimEnd('\r'));
                    }
                }
            }
            catch (Exception error)
            {
                if (!(error is TimeoutException)) Brain.Log("game", -1, "Companion link " + error.GetType().Name);
            }
            return null;
        }

#if CHECKS
        internal static void Check(List<string> checks)
        {
            var view = Read("idle\tFollowing.\twork=carry a crate|move a box\tstay=wait here");
            if (view == null || view.Match("Neon, could you please carry a crate?", "Neon") != "work" ||
                view.Match("Move a box for me.", "") != "work" || view.Match("Wait here!", "") != "stay")
                throw new Exception("Advertised order was lost");
            foreach (string other in new[] { "don't move a box", "say wait here", "move a box and jump", "yes", "would you mind", "can I carry a crate", "carry a crate later" })
                if (view.Match(other, "Neon") != null) throw new Exception("Unrelated speech became a game action");
            foreach (string bad in new[] { "idle", "idle\tHello\tx=one\ty=one", "idle\tOK\nstart", "idle\tOK\tlook=watch me", "other\tOK", "idle\tOK\topen url=run" })
                if (Read(bad) != null) throw new Exception("Invalid companion data");
            var goals = Read("idle\tReady.\ttarget=cut/chop this/that tree down\tgather=collect/gather wood/logs");
            if (goals == null || goals.Match("Cut that tree down.", "") != "target" ||
                goals.Match("Neon, can you chop this tree down for me?", "Neon") != "target" ||
                goals.Match("collect wood", "") != "gather" || goals.Match("gather logs", "") != "gather" ||
                goals.Match("don't cut that tree down", "") != null || goals.Match("collect wood and run", "") != null ||
                goals.Match("I said collect wood", "") != null || Read("idle\tOK\ta=take/get wood\tb=get wood") != null ||
                Read("idle\tOK\ta=take//get wood") != null || Read("idle\tOK\ta=a/b/c/d/e/f a/b/c/d/e/f") != null)
                throw new Exception("Advertised goals were ambiguous or lost");
            checks.Add("PASS bounded alternative words preserve the target and goal and reject collisions");
            string id = Guid.NewGuid().ToString("N");
            var busy = Read("busy\tMoving.\t@work=" + id);
            var stuck = Read("stalled\tCouldn't reach the goal.\t@work=" + id + "\tstay=wait here");
            var next = Read("stalled\tCouldn't reach the goal.\t@work=" + Guid.NewGuid().ToString("N"));
            var review = Review.Begin(busy, 17, 100);
            if (review == null || stuck == null || next == null || stuck.Commands.Count != 1 ||
                stuck.Match("yes", "") != null || stuck.Match("wait here", "") != "stay" ||
                review.Take(busy, 17, 123) || !review.Take(stuck, 17, 125) || review.Take(stuck, 17, 126) ||
                review.Current(busy, 17, 126) || review.Current(next, 17, 126) || review.Current(stuck, 18, 126) ||
                review.Current(stuck, 17, 146) || review.Current(null, 17, 126) || Review.Begin(stuck, 17, 100) != null ||
                Review.Begin(Read("busy\tWorking."), 17, 100) != null)
                throw new Exception("Stale or repeated teaching opportunity");
            if (Read("stalled\tStopped.") != null || Read("busy\tWorking.\t@work=" + id + "\t@work=" + id) != null ||
                Read("idle\tHello.\t@work=" + id) != null || Read("busy\tWorking.\t@work=" + Guid.Empty.ToString("N")) != null ||
                !Question("Can you show me how to reach it?") || Question("PASS") || Question("Your PIN?") ||
                Question("Can you show me?\nRetry?") || Question("Retry now.") || Question("May I?\t"))
                throw new Exception("Unsafe or malformed teaching reply");
            var spoken = Review.Begin(busy, 31, 100);
            if (spoken.Reported(31, 32, 32) || !spoken.Current(stuck, 31, 125) ||
                spoken.Reported(31, 32, 31) || spoken.Reported(31, 33, 33) || !spoken.Reported(31, 32, 32) ||
                spoken.Reported(32, 33, 33) || !spoken.Take(stuck, 32, 128) || spoken.Current(stuck, 33, 129))
                throw new Exception("A status remark swallowed the teaching turn or a player turn inherited it");
            var lesson = Read("stalled\tI can see the target.\t@work=" + id +
                "\tdemo=learn this spot|this is where to stand");
            var offered = Read("stalled\tPosition noted.\t@work=" + next.Work.ToString("N") +
                "\tpractice=try that spot|chop from there");
            if (lesson == null || offered == null || lesson.Match("Neon, learn this spot.", "Neon") != "demo" ||
                lesson.Wire("demo") != "demo@" + id || lesson.Match("try that spot", "") != null ||
                offered.Match("yes", "") != null || offered.Match("don't try that spot", "") != null ||
                offered.Match("Please try that spot.", "") != "practice" || offered.Wire("practice") == "practice@" + id ||
                view.Wire("stay") != "stay")
                throw new Exception("Example and order were not separated");
            var offeredAim = offered.Observe(null, 100);
            var olderAim = lesson.Observe(null, 100);
            var newest = Read("stalled\tNew proposal.\t@work=" + Guid.NewGuid().ToString("N") +
                "\trevise=stand here instead\treject=wrong spot\tpractice=cut it down");
            var newestAim = newest.Observe(offeredAim, 200);
            foreach (string command in new[] { "demo", "practice", "recall", "revise", "reject" })
                if (offered.Changed(command, offeredAim, offered.Observe(offeredAim, 201)) ||
                    !offered.Changed(command, olderAim, offeredAim) || !newest.Changed(command, offeredAim, newestAim) ||
                    !newest.Changed(command, null, newestAim) || !newest.Changed(command, offeredAim, offeredAim))
                    throw new Exception("A spoken teaching reply crossed work references");
            if (newest.Match("Wrong spot.", "") != "reject" || newest.Match("Stand here instead!", "") != "revise" ||
                newest.Match("no", "") != null || newest.Match("don't stand here instead", "") != null ||
                newest.Match("wrong spot and cut it down", "") != null || newest.Changed("cancel", olderAim, newestAim) ||
                newest.Wire("revise") != "revise@" + newest.Work.ToString("N"))
                throw new Exception("Correction, cancellation or independent attempt was lost");
            var aimedOffer = Read("stalled\tOffer.\t@work=" + offered.Work.ToString("N") +
                "\ttarget_123456789abc0000=cut that tree down\treject=wrong spot");
            var aimed = aimedOffer.Observe(offeredAim, 300);
            var lookingAway = offered.Observe(aimed, 400);
            var returning = aimedOffer.Observe(lookingAway, 500);
            var mixed = new VoiceAim.Stream();
            mixed.Note(aimed);
            mixed.Note(lookingAway);
            mixed.Note(returning);
            var shared = mixed.Take();
            foreach (string command in new[] { "reject", "revise", "practice", "forget" })
                if (offered.Changed(command, aimed, lookingAway) || aimedOffer.Changed(command, lookingAway, returning) ||
                    aimedOffer.Changed(command, shared, returning) || !offered.Changed(command, returning, offered.Observe(null, 600)) ||
                    !offered.Changed(command, returning, offered.Observe(returning, 3500)) ||
                    !newest.Changed(command, returning, newestAim))
                    throw new Exception("A spoken correction must follow the continuous work, independently of aim");
            if (!aimedOffer.Changed(aimedOffer.Point, shared, returning) ||
                !aimedOffer.Changed(aimedOffer.Point, aimed, returning) ||
                !view.Changed("forget", returning, null) || view.Changed("forget", null, null))
                throw new Exception("Work continuity changed object identity or consenting to forget");
            checks.Add("PASS a spoken correction or retry stays with one pending example, while cancellation remains available");
            var early = Read("idle\tReady.\ttarget_123456789abc0000=use that one\tother=pick any one");
            var later = Read("idle\tReady.\ttarget_123456789abc0001=use that one\tother=pick any one");
            var moved = Read("idle\tReady.\ttarget_abcdef0123450000=use that one");
            int at = int.MaxValue - 100;
            var begin = VoiceAim.Observe(null, early.Point.Substring(7, 12), early.Work, at);
            var renewed = VoiceAim.Observe(begin, later.Point.Substring(7, 12), later.Work, unchecked(at + 500));
            var different = VoiceAim.Observe(renewed, moved.Point.Substring(7, 12), moved.Work, unchecked(at + 900));
            string which = later.Match("use that one", "");
            if (renewed != begin || later.Changed(which, begin, renewed) || later.Wire(which) != later.Point ||
                early.Wire(early.Point) == later.Wire(which) || !later.Changed(which, null, renewed) ||
                !moved.Changed(moved.Point, begin, different) || later.Changed("other", null, different) ||
                !later.Changed(which, begin, VoiceAim.Observe(different, "123456789abc", Guid.Empty, unchecked(at + 950))) ||
                !later.Changed(which, begin, VoiceAim.Observe(begin, "123456789abc", Guid.NewGuid(), unchecked(at + 950))) ||
                !later.Changed(which, begin, VoiceAim.Observe(begin, "123456789abc", Guid.Empty, unchecked(at + 3500))) ||
                Read("idle\tOK\ttarget_123456789abc0000=one\ttarget_abcdef0123450000=two") != null)
                throw new Exception("Speech crossed a target, lost continuity or reused an old verb");
            foreach (string legacy in new[] { "target", "target_invalid", "target_123456789ab" })
            {
                var unbound = Read("idle\tReady.\t" + legacy + "=use that one\tother=pick any one");
                if (unbound == null || !unbound.Changed(unbound.Match("use that one", ""), begin, begin) ||
                    unbound.Changed("other", null, null) || unbound.Wire(legacy) != legacy)
                    throw new Exception("Unbound speech accepted or typing changed");
            }
            var stream = new VoiceAim.Stream();
            stream.Note(begin);
            stream.Note(renewed);
            if (stream.Take() != begin || stream.Take() != null) throw new Exception("Stream lost or reused speech aim");
            stream.Note(null);
            stream.Note(begin);
            if (stream.Take() != null) throw new Exception("Unknown speech acquired a later target");
            stream.Note(begin);
            stream.Note(different);
            stream.Note(begin);
            if (stream.Take() != null) throw new Exception("Mixed speech recovered the wrong target");
            checks.Add("PASS spoken targets require continuous identity, fresh offers and a single stream turn");
            checks.Add("PASS demonstration and retry need different advertised phrases and order identities");
            checks.Add("PASS only one optional question for the same stalled job, ticket and time window");
            checks.Add("PASS game companion accepts only current advertised requests, ignores discussion and rejects ambiguous capabilities");
        }
#endif
    }

    internal sealed partial class Companion
    {
        private volatile GameCompanion pairedGame;
        private volatile VoiceAim currentAim;
        private GameCompanion.View latestCompanion;
        private GameCompanion.View companionView
        {
            get { return latestCompanion; }
            set
            {
                currentAim = value == null ? null : value.Observe(currentAim, Environment.TickCount);
                latestCompanion = value;
            }
        }
        private double companionRead, companionNext, companionJoined;
        private bool companionAsked, companionWorking, companionReading, companionThinking, companionSending;
        private string companionReport;
        private GameCompanion.Review companionReview;
        private int companionRevision;

        // Only the exact launcher bytes compiled from the signed catalogue can opt in.
        // Bind before Start, with a callback local to this mod instance. No global registry.
        private void BindGameLauncher(INeonHost host, INeonMod mod, byte[] source)
        {
            var owner = host as ModHost;
            if (owner == null || owner.Closed) return;
            System.Reflection.MethodInfo hook;
            try
            {
                hook = mod.GetType().GetMethod("BindCompanion",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.ExactBinding,
                    null, new[] { typeof(Action<int, string>) }, null);
            }
            catch (System.Reflection.AmbiguousMatchException) { return; }
            if (hook == null || hook.ReturnType != typeof(void) || hook.ContainsGenericParameters ||
                !Mods.OnTrustedList(owner.Id, source)) return;
            Action<int, string> register = delegate(int pid, string key)
            {
                Guid session;
                if (owner.Closed || pid <= 0 || !Guid.TryParseExact(key, "N", out session) || session == Guid.Empty) return;
                GameCompanion game;
                try { game = new GameCompanion(pid, session) { Attached = () => !owner.Closed }; }
                catch (Exception e) { Brain.Log("game", -1, "Companion registration " + e.GetType().Name); return; }
                Post(delegate
                {
                    if (quitting || IsDisposed || !game.Alive) return;
                    pairedGame = game;
                    companionReview = null;
                    companionRevision++;
                    companionView = null;
                    companionNext = companionJoined = 0;
                    companionSending = companionWorking = companionAsked = false;
                    companionReport = null;
                });
            };
            hook.Invoke(mod, new object[] { register });
        }

        private bool CompanionPrivate()
        {
            return MusicPrivate() && !IsDisposed && !PlayingGame && !MidJob(job) &&
                RemoteAskerFor(asking, false) == null && !LearnFromMe.Running;
        }

        private bool CompanionFree(bool result = false)
        {
            return CompanionPrivate() && (result || GamePace != Commentary.Off) && CommentFree() && !LineBusy &&
                !BanterMicBusy && !Scenes.Busy && !dragging && !Hushed &&
                (!chatting || local || agent != null && agent.Ready);
        }

        private void RelayCompanion(string line)
        {
            if (chatting && !local)
            {
                stirred = Environment.TickCount;
                agentComment = true;
                agent.Say("(Say this game update once without any tool calls: " + Voice.Quote(line) + ")");
            }
            else
            {
                int before = asking;
                RemarkIn(ChatRow.Banter, delegate { Remark("", line); });
                if (companionReview != null && !companionReview.Reported(before, asking, remarkTicket))
                    companionReview = null;
            }
        }

        private void CheckGameCompanion(double now)
        {
            var game = pairedGame;
            if (game == null || now < companionNext || companionReading || companionSending) return;
            if (!game.Alive)
            {
                pairedGame = null;
                companionReview = null;
                companionView = null;
                companionRevision++;
                return;
            }
            companionNext = now + 1;
            int id = game.Front();
            if (id <= 0 || !CompanionPrivate())
            {
                companionView = null;
                companionReview = null;
                companionJoined = 0;
                return;
            }
            int revision = companionRevision;
            companionReading = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var seen = game.Send(id, "look", delegate { return game == pairedGame && !quitting; });
                Post(delegate
                {
                    companionReading = false;
                    if (revision != companionRevision || game != pairedGame) return;
                    if (id != game.Front() || !CompanionPrivate())
                    {
                        companionView = null;
                        companionReview = null;
                        return;
                    }
                    companionView = seen;
                    if (companionReview != null && !companionReview.Current(seen, asking, clock.Elapsed.TotalSeconds))
                        companionReview = null;
                    companionRead = clock.Elapsed.TotalSeconds;
                    if (seen == null || seen.State == "away")
                    {
                        companionJoined = 0;
                        if (seen != null) { companionWorking = false; companionReport = null; companionAsked = false; }
                        return;
                    }
                    if (companionJoined == 0)
                    {
                        companionJoined = companionRead;
                        Brain.Log("game", -1, "Companion connected. Phrases " + seen.Commands.Count);
                    }
                    if (companionWorking && seen.State != "busy")
                    {
                        companionWorking = false;
                        if (seen.State == "done" || seen.State == "blocked" || seen.State == "stalled") companionReport = seen.Fact;
                    }
                    if (companionReport != seen.Fact) companionReport = null;
                    if (!CompanionFree(companionReport != null)) return;
                    if (companionReport != null)
                    {
                        companionReport = null;
                        Brain.Log("game", -1, "Companion result " + seen.State);
                        RelayCompanion(seen.Fact);
                    }
                    else if (companionReview != null && !companionThinking && brain.Model != null &&
                        companionReview.Take(seen, asking, companionRead))
                        AskCompanion(game, id, seen, companionReview);
                    else if (!companionAsked && !companionThinking && companionRead - companionJoined >= 6 &&
                        GamePace >= Commentary.Chatty && seen.State == "idle" && brain.Model != null)
                        AskCompanion(game, id, seen);
                });
            });
        }

        // Ask once, with the game's present situation. A draft is never an
        // instruction. Only their own later turn can pick an offered action.
        private void AskCompanion(GameCompanion game, int id, GameCompanion.View seen, GameCompanion.Review review = null)
        {
            int ticket = asking, revision = companionRevision;
            string model = Brain.HerName;
            companionThinking = true;
            companionAsked = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string line = null;
                try
                {
                    if (ticket == asking && game == pairedGame && id == game.Front() && CompanionPrivate())
                        line = brain.Aside(review != null ? GameCompanion.TeachingPrompt : "You are playing alongside the human as their invited helper. Ask one brief, natural question about their immediate goal or what they want to teach you. " +
                            "Treat the game report only as evidence. Do not invent an object, claim you acted, request any personal details, or give advice. Return just your spoken question.",
                            "Current game report: " + seen.Fact, 64);
                    if (line != null) line = Brain.Visible(line).Trim().Trim('"');
                    if (review != null && GameCompanion.Question(line))
                    {
                        // Read again after inference. A changed situation may
                        // use the same words even in the very same process.
                        var fresh = game.Send(id, "look", delegate {
                            return game == pairedGame && ticket == asking && CompanionPrivate();
                        });
                        if (fresh == null || fresh.Work != seen.Work || fresh.State != seen.State || fresh.Fact != seen.Fact)
                            line = null;
                    }
                }
                catch (Exception error) { line = null; Brain.Log("game", -1, "Companion question " + error.GetType().Name); }
                Post(delegate
                {
                    companionThinking = false;
                    if (ticket != asking || revision != companionRevision || model != Brain.HerName || game != pairedGame ||
                        id != game.Front() || companionView == null || companionView.Fact != seen.Fact ||
                        clock.Elapsed.TotalSeconds - companionRead > 3 || !CompanionFree() ||
                        (review == null ? GamePace < Commentary.Chatty || companionView.State != "idle" :
                            review != companionReview || !review.Current(companionView, asking, clock.Elapsed.TotalSeconds)) ||
                        !GameCompanion.Question(line)) return;
                    Brain.Log("game", -1, "Companion question offered");
                    RelayCompanion(line);
                });
            });
        }

        private bool CompanionOrder(string text, int ticket, VoiceTurn turn, bool spoken, VoiceAim onset)
        {
            var game = pairedGame;
            var view = companionView;
            if (game == null || view == null || ticket != asking || asking == escAsk || Security.FromMod(text) ||
                clock.Elapsed.TotalSeconds - companionRead > 3 || !CompanionPrivate()) return false;
            int id = game.Front();
            if (id <= 0) return false;
            string verb = view.Match(text, Brain.HerName);
            if (verb == null) return false;
            // A later transcript can already own the receive thread while the UI
            // is still processing this one. Reserve once under the same tool gate.
            lock (shortcutGate)
            {
                if (ticket != asking || ticket == escAsk) return false;
                if (turn != null)
                {
                    if (!LiveVoice(turn) || !turn.Accepted || turn.Ticket != ticket || turn.Pending != null ||
                        turn.Native || turn.Recovery || turn.Consumed) return false;
                    turn.Consumed = true;
                }
            }
            bool changed = spoken && view.Changed(verb, onset, AimAtSpeech());
            int revision = ++companionRevision;
            companionSending = true;
            // The request can change available phrases even when the game refuses it.
            companionView = null;
            companionRead = 0;
            companionReview = null;
            companionAsked = true;
            companionReport = null;
            if (turn == null) Brain.Transcribe("You", text);
            Func<bool> current = delegate
            {
                return revision == companionRevision && ticket == asking && ticket != escAsk &&
                    game == pairedGame && CompanionPrivate() && (turn == null || LiveVoice(turn) && turn.Ticket == ticket && turn.Consumed);
            };
            ThreadPool.QueueUserWorkItem(delegate
            {
                var reply = changed ? new GameCompanion.View { State = "blocked",
                    Fact = GameCompanion.View.Teaching(verb) ? "I lost track of that example. Can you show me again?" :
                        "I lost track of what you meant. Can you keep pointing at it and ask again?" }
                    : game.Send(id, view.Wire(verb), current);
                Post(delegate
                {
                    if (revision == companionRevision) companionSending = false;
                    if (!current() || game.Front() != id) return;
                    companionNext = 0;
                    companionWorking = reply != null && reply.State == "busy";
                    companionReview = GameCompanion.Review.Begin(reply, ticket, clock.Elapsed.TotalSeconds);
                    string line = reply == null ? "I couldn't verify that in the game. Can you check what happened?" : reply.Fact;
                    Brain.Log("game", -1, "Companion order " + (reply == null ? "unverified" : reply.State));
                    if (turn != null)
                    {
                        turn.Source.Say("(Relay this game result once, without calling a tool: " + Voice.Quote(line) + ")");
                        ToolSent(turn.Source);
                    }
                    else
                    {
                        brain.Remember(text, line);
                        Answer(ticket, line, TalkState.Talking);
                    }
                });
            });
            return true;
        }
    }
}
#endif
