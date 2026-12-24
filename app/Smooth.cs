using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    // A line built from two or more parts made into one natural line by a brain, kept in expansionLines' smoothed.txt and
    // said that way after. Not smoothed yet, it waits a moment for one asked live, else goes out joined, kept when it comes.
    internal static class Smooth
    {
        internal const string FileName = "smoothed";
        internal const string Instructions = "You write short dialogue lines for a companion character in a role-playing game. Reply with only the JSON asked for.";

        // A brain asked (system, words): her own when it is loaded, else the free ones under Cognition engine. Null
        // when none could. Set by her window; checks swap it.
        internal static Func<string, string, string> Ask;
        // Something can be asked now without a model being started. Set by her window.
        internal static Func<bool> Ready = delegate { return false; };

        private static readonly object gate = new object();
        private static readonly Dictionary<string, int> used = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<string> asked = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Random dice = new Random();
        private static bool busy;
        // The longest a line of hers waits for its live smoothing before it goes out joined.
        internal const int WaitMs = 600;
        // Finished lines not smoothed yet, by the joined line they came from, the newest few only; and the joined lines
        // being asked for now.
        private static readonly Dictionary<string, string> finished = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> flying = new HashSet<string>(StringComparer.Ordinal);

        // The line to say for one joined from parts: its smoothed one when there is one, else the joined line, with its
        // smoothing asked for in the background.
        internal static string Of(string joined)
        {
            if (string.IsNullOrWhiteSpace(joined)) return joined;
            string made = Kept(joined);
            if (made != null) return made;
            lock (gate)
            {
                int times;
                used.TryGetValue(joined, out times);
                used[joined] = times + 1;
                if (used.Count > 400) used.Clear();
            }
            Soon(joined);
            return joined;
        }

        // Idle: the most used joined line not smoothed or asked for yet.
        internal static void Idle()
        {
            string most = null;
            int best = 0;
            lock (gate) foreach (KeyValuePair<string, int> one in used) if (one.Value > best && !asked.Contains(one.Key)) { most = one.Key; best = one.Value; }
            if (most != null) Soon(most);
        }

        private static void Soon(string joined, bool live = false)
        {
            if (!Ready()) return;
            lock (gate)
            {
                if (!live && busy || asked.Contains(joined)) return;
                if (!live) busy = true;
                asked.Add(joined);
                flying.Add(joined);
                if (asked.Count > 2000) asked.Clear();
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { using (AskPace.Live(live)) Warm(joined); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                finally { lock (gate) { if (!live) busy = false; flying.Remove(joined); } }
            });
        }

        // The finished line made from a joined one not smoothed yet, its capital, full stop and mending done, so a wait
        // for it knows what to ask for.
        internal static void Finished(string joined, string line)
        {
            if (string.IsNullOrEmpty(joined) || string.IsNullOrEmpty(line)) return;
            lock (gate)
            {
                if (finished.Count > 40) finished.Clear();
                finished[line] = joined;
            }
        }

        // A joined line about to be said, a brain ready: its smoothing asked for now and the smoothed line said, finished,
        // if it comes within WaitMs, else this one then. False when not waited for and said now.
        internal static bool Wait(string line, Func<string, string> finish, Action<int, Action> later, Action<string> say)
        {
            string joined;
            lock (gate)
            {
                if (line == null || !finished.TryGetValue(line, out joined)) return false;
                finished.Remove(line);
            }
            if (Kept(joined) == null)
            {
                Soon(joined, true);
                lock (gate) if (!flying.Contains(joined)) return false;
            }
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            Action look = null;
            look = delegate
            {
                string made = Kept(joined);
                if (made != null)
                {
                    string done = finish(made);
                    say(string.IsNullOrWhiteSpace(done) ? line : done);
                    return;
                }
                long left = WaitMs - waited.ElapsedMilliseconds;
                bool asking;
                lock (gate) asking = flying.Contains(joined);
                if (left <= 0 || !asking) { say(line); return; }
                later((int)Math.Min(40, left), look);
            };
            look();
            return true;
        }

        private static string Kept(string joined)
        {
            // One kept before the run-on or token rules that breaks either is passed over, so her file needs no change.
            string[] warm = Array.FindAll(Expansion.LinesNamed(FileName, Heading(joined)), one => !Strung(one) && Said.SameTokens(joined, one));
            if (warm.Length == 0) return null;
            lock (gate) return warm[dice.Next(warm.Length)];
        }

        // Asks for it and keeps what passes. True when one was kept.
        internal static bool Warm(string joined)
        {
            Func<string, string, string> ask = Ask;
            if (ask == null) return false;
            string made = Read(ask(Instructions, Words(joined)));
            if (made == null || Fault(joined, made) != null) return false;
            return Expansion.AddNamed(FileName, Heading(joined), new[] { made }) > 0;
        }

        // The ask: the line only, with its tokens as tokens, so nothing of theirs goes out.
        internal static string Words(string joined)
        {
            StringBuilder words = new StringBuilder();
            words.Append("{\"character\": \"a playful desktop companion\", \"task\": \"smooth one line of hers\"}\n");
            words.Append("Rewrite the line below as one natural line she would say aloud: the same meaning, the same speaker (I is her, you is the player), ");
            words.Append("every word in percent signs kept exactly as it is, and no longer than it is. It was joined from pieces, so make the joins read naturally.\n");
            words.Append("Line: ").Append(joined).Append('\n');
            words.Append("Reply with only JSON: {\"line\": \"...\"}");
            return words.ToString();
        }

        private static string Read(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return null;
            Match json = Regex.Match(reply, "\"line\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!json.Success) return null;
            string made = Regex.Unescape(json.Groups[1].Value).Replace('\n', ' ').Trim();
            return made.Length == 0 ? null : made;
        }

        // Why a smoothed line is turned down, or null to keep it: a token lost or added, much longer, the speaker changed,
        // the meaning lost (most of its longer words gone), or a gated word on the plain side.
        internal static string Fault(string joined, string made)
        {
            if (!Said.SameTokens(joined, made)) return "its tokens changed";
            if (made.Length > joined.Length * 1.3 + 8) return "much longer";
            bool herBefore = Speaks(joined, @"\b(I|I'm|I'll|I've|me|my|mine)\b"), herAfter = Speaks(made, @"\b(I|I'm|I'll|I've|me|my|mine)\b");
            bool themBefore = Speaks(joined, @"\b(you|your|you're|yours)\b"), themAfter = Speaks(made, @"\b(you|your|you're|yours)\b");
            if (herBefore && !herAfter || themBefore && !themAfter || !Speaks(joined, @"\bshe\b") && Speaks(made, @"\bshe\b")) return "the speaker changed";
            List<string> longer = new List<string>();
            foreach (Match word in Regex.Matches(joined.ToLowerInvariant(), @"[a-z]{5,}")) if (!longer.Contains(word.Value)) longer.Add(word.Value);
            int kept = 0;
            string lower = made.ToLowerInvariant();
            foreach (string word in longer) if (lower.Contains(word.Substring(0, word.Length - 1))) kept++;
            if (longer.Count > 0 && kept * 10 < longer.Count * 6) return "its meaning was lost";
            if (!Brain.SenpaiLive && Legacy.SaysUnsaid(made)) return "a gated word";
            if (Strung(made)) return "three clauses strung on commas";
            return null;
        }

        // Three clauses of two words or more on commas in one sentence, the rule audit-spoken.py reads her log by; a one-word
        // piece between commas is a name called, not a clause.
        private static readonly Regex StrungOn = new Regex(@"^[^,.!?]*[^,.!?\s]\s+[^,.!?\s][^,.!?]*,[^,.!?]*[^,.!?\s]\s+[^,.!?\s][^,.!?]*,[^,.!?]*[^,.!?\s]\s+[^,.!?\s][^,.!?]*[.!?]?$");

        internal static bool Strung(string line) { return !string.IsNullOrEmpty(line) && StrungOn.IsMatch(Voice.Uncued(line).Trim()); }

        private static bool Speaks(string line, string pattern) { return Regex.IsMatch(line ?? "", pattern, RegexOptions.IgnoreCase); }

        private static string Heading(string joined) { return Regex.Replace(joined.Trim(), @"\s+", " ").TrimStart('#', '>', ' '); }

#if CHECKS
        internal static void Check(List<string> checks)
        {
            Func<string, string, string> askWas = Ask;
            Func<bool> readyWas = Ready;
            Func<string> folderWas = Expansion.Folder;
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "capri-smooth-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Expansion.Folder = delegate { return root; };
                List<string> wrong = new List<string>();
                string joined = "Oh, nice. you're alright, %mate%. Keep that up and we are straight to tea.";
                if (Fault(joined, "Oh, nice, you are alright, %mate%. Keep that up and we go straight to tea.") != null) wrong.Add("a good smoothing turned down: " + Fault(joined, "Oh, nice, you are alright, %mate%. Keep that up and we go straight to tea."));
                if (Fault(joined, "Oh, nice. Keep that up and we are straight to tea.") == null) wrong.Add("a lost token kept");
                if (Fault(joined, "Oh, nice, you are alright, %mate%. Keep that %up and% we go straight to tea.") == null) wrong.Add("a made-up token kept");
                if (Fault(joined, "She thinks %mate% is alright and wants tea.") == null) wrong.Add("a changed speaker kept");
                if (Fault(joined, "Lovely weather for ducks today, %mate%, isn't it, I think you know.") == null) wrong.Add("a lost meaning kept");
                if (Fault(joined, joined + " And then a whole lot more words that nobody asked for at all, %mate%.") == null) wrong.Add("a much longer one kept");
                // From her log: three clauses on commas, turned down when made and passed over when kept from before.
                string strungJoined = "You're right. I melt here in your arms.", strung = "You're right, I melt here, in your arms.";
                if (Fault(strungJoined, strung) == null) wrong.Add("three clauses strung on commas kept");
                if (Fault(strungJoined, "You're right. I melt here, in your arms.") != null) wrong.Add("two sentences turned down as strung");
                Expansion.AddNamed(FileName, Heading(strungJoined), new[] { strung });
                if (Kept(strungJoined) != null) wrong.Add("a strung line kept from before still said");
                int asks = 0;
                string sent = null;
                Ready = delegate { return true; };
                Ask = delegate(string system, string words) { asks++; sent = words; return "{\"line\": \"Oh, nice, you are alright, %mate%. Keep that up and we go straight to tea.\"}"; };
                string first = Of(joined);
                for (int wait = 0; wait < 100 && Expansion.LinesNamed(FileName, Heading(joined)).Length == 0; wait++) Thread.Sleep(30);
                string second = Of(joined);
                if (first != joined || second != "Oh, nice, you are alright, %mate%. Keep that up and we go straight to tea." || asks != 1 || sent == null || sent.IndexOf("%mate%", StringComparison.Ordinal) < 0)
                    wrong.Add("the joined line first, then its smoothed one, one ask with its tokens as tokens: " + first + " / " + second + " / " + asks);
                Ready = delegate { return false; };
                string other = "Hm. that one landed. Back at it then.";
                if (Of(other) != other || asks != 1) wrong.Add("asked with nothing ready");
                Finished(other, other);
                if (Wait(other, delegate(string made) { return made; }, delegate(int ms, Action then) { then(); }, delegate(string said) { })) wrong.Add("waited with nothing ready");
                // Said once the wait ends: a quick brain's line finished, a slow one's joined line at the wait's end and its
                // answer kept for later.
                string quick = "Mm, perfect. come back here. no, wait, don't get used to that.", quickMade = "Mm, perfect. Come back... no, wait, don't get used to that.";
                string slow = "Whoa. feeling rather majestic now. just a little longer.", slowMade = "Whoa, feeling rather majestic now... just a little longer.";
                Ready = delegate { return true; };
                Ask = delegate(string system, string words)
                {
                    if (words.IndexOf("majestic", StringComparison.Ordinal) < 0) return "{\"line\": \"" + quickMade + "\"}";
                    Thread.Sleep(1500);
                    return "{\"line\": \"" + slowMade + "\"}";
                };
                Action<int, Action> later = delegate(int ms, Action then) { ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(ms); then(); }); };
                Func<string, string> finish = delegate(string made) { return "[" + made + "]"; };
                foreach (string line in new[] { quick, slow })
                {
                    string heard = null;
                    ManualResetEvent said = new ManualResetEvent(false);
                    System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                    Finished(line, line);
                    bool waited = Wait(line, finish, later, delegate(string one) { heard = one; took.Stop(); said.Set(); });
                    if (!waited || !said.WaitOne(3000)) { wrong.Add("no wait or nothing said for " + line); continue; }
                    if (line == quick && (heard != "[" + quickMade + "]" || took.ElapsedMilliseconds > 450))
                        wrong.Add("a quick smoothing not said finished in time: " + heard + " after " + took.ElapsedMilliseconds + " ms");
                    if (line == slow && (heard != slow || took.ElapsedMilliseconds < WaitMs - 50 || took.ElapsedMilliseconds > WaitMs + 250))
                        wrong.Add("a slow smoothing's line not said joined at the wait's end: " + heard + " after " + took.ElapsedMilliseconds + " ms");
                    if (Wait(line, finish, later, delegate(string one) { })) wrong.Add("waited twice for " + line);
                }
                for (int wait = 0; wait < 100 && Expansion.LinesNamed(FileName, Heading(slow)).Length == 0; wait++) Thread.Sleep(30);
                if (Expansion.LinesNamed(FileName, Heading(slow)).Length == 0) wrong.Add("a slow smoothing's answer not kept for later");
                Ready = delegate { return false; };
                if (wrong.Count > 0) throw new Exception("Smoothing her built lines went wrong: " + string.Join(" | ", wrong.ToArray()));
                checks.Add("PASS a line built of parts goes out joined, is smoothed once in the background and said smoothed after; one reading as three clauses strung on commas is turned down, and one kept from before is passed over; a line about to be said waits for its smoothing asked live, said finished when it comes quickly, said joined at " + WaitMs + " ms when it doesn't and kept for later, waited for once; a lost token, a changed speaker, a lost meaning or a much longer line is turned down; nothing is asked when no brain is ready");
            }
            finally
            {
                Ask = askWas;
                Ready = readyWas;
                Expansion.Folder = folderWas;
                lock (gate) { used.Clear(); asked.Clear(); finished.Clear(); flying.Clear(); }
                try { if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            }
        }
#endif
    }
}
