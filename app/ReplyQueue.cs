using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    // Her reply queue: a long reply is lined up in parts of whole sentences, each mended by her local brain, and said one
    // after another. Nothing is cut for length; if they speak before she is done, the parts still waiting are dropped.
    internal sealed partial class Companion
    {
        // The most words in one part; a single longer sentence is a part of its own.
        internal const int PartWords = 25;
        // How long the first part may wait for its mending before it goes out as it came; the rest are mended while she
        // says the part before, so they may take longer.
        private const int FirstFixMs = 2500, NextFixMs = 8000;
        internal const string PartShown = "reply part";

        internal const string FixInstructions = "You proofread one spoken line of a character. Fix only mistakes: a missing word, a doubled word, broken grammar that changes the meaning, or a sentence left unfinished or trailing off at the very end (finish it in a few words, in the same voice). Keep everything else exactly: her slang and spelling (gonna, wanna, dat, them), how she names herself and them, her tone, her meaning and about her length. Reply with the fixed line only, or the line unchanged if nothing is wrong.";

        // Her local brain, asked once it is loaded; null when there is none to ask. Set by her window.
        private Func<string, string, string> localFix;
        private int restTicket = -1;

        // A reply's parts, the first mended and ready to say; the rest come back in rest. Run off her window.
        private string FirstPart(int ticket, string said, out List<string> rest)
        {
            rest = null;
            if (testing || string.IsNullOrWhiteSpace(said) || Sayings.IsMeme(said) || Voice.Cue.IsMatch(said)) return said;
            List<string> parts = Brain.ReplyParts(said, PartWords);
            if (parts.Count == 0) return said;
            if (parts.Count > 1) rest = parts.GetRange(1, parts.Count - 1);
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            string first = Mended(parts[0], null, FirstFixMs);
            TurnTimes.Mark("her reply mended, " + took.ElapsedMilliseconds + " ms, " + parts.Count + (parts.Count == 1 ? " part" : " parts"));
            return first;
        }

        // One part mended by her local brain within so long, else as it was. A mending that is empty, far longer or shorter,
        // or more than one line is not hers, and the part goes as it was.
        private string Mended(string part, string before, int waitMs)
        {
            Func<string, string, string> ask = localFix;
            if (ask == null || Regex.Matches(part, @"\S+").Count < 4) return part;
            string words = (before == null ? "" : "Said just before: " + before + "\n") + "Line: " + part;
            Task<string> asked = Task.Run(delegate
            {
                try { return ask(FixInstructions, words); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); return null; }
            });
            if (!asked.Wait(waitMs) || string.IsNullOrWhiteSpace(asked.Result)) return part;
            string fixedLine = asked.Result.Trim();
            int newline = fixedLine.IndexOf('\n');
            if (newline >= 0) fixedLine = fixedLine.Substring(0, newline).Trim();
            fixedLine = Regex.Replace(fixedLine, @"^(?:Line|Fixed(?: line)?)\s*:\s*", "", RegexOptions.IgnoreCase).Trim().Trim('"', '\u201c', '\u201d').Trim();
            int was = Regex.Matches(part, @"\S+").Count, now = Regex.Matches(fixedLine, @"\S+").Count;
            if (now == 0 || now < was * 0.7 || now > was * 1.5 + 6) return part;
            if (fixedLine != part) Brain.Log("reply queue", -1, "Her local brain mended a part of her reply.");
            return fixedLine;
        }

        // The rest of a reply, mended one at a time while she says the part before, then lined up to follow it. They
        // speaking again, or hushing her, drops what is still waiting.
        private void QueueRest(int ticket, string first, List<string> rest)
        {
            if (rest == null || rest.Count == 0) return;
            restTicket = ticket;
            int theirs = theirsCount;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string before = first;
                foreach (string part in rest)
                {
                    string said = Mended(part, before, NextFixMs);
                    before = said;
                    bool going = false;
                    ManualResetEventSlim posted = new ManualResetEventSlim(false);
                    Post(delegate
                    {
                        Func<bool> still = delegate { return restTicket == ticket && theirs == theirsCount && !shushed && !quitting && !IsDisposed; };
                        going = still();
                        // Waiting behind her line, it looks again when its turn comes: they may have spoken meanwhile.
                        if (going) ownLines.Enqueue(delegate { if (still()) Remark(PartShown, said, false, null, false, "", false); });
                        posted.Set();
                    });
                    if (!posted.Wait(10000) || !going) return;
                }
            });
        }
    }
}
