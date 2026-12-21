using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // One opt-in, single-action objective per graph. No input or provider calls live here.
    internal sealed class SkillsLessons
    {
        private const int Most = 128;
        private readonly object gate = new object();
        private static readonly object files = new object();
        private readonly string path, scope;
        private readonly Dictionary<SkillsBrain, Attempt> attempts = new Dictionary<SkillsBrain, Attempt>();
        private readonly List<string> changes = new List<string>();
        private readonly Dictionary<string, int> prior = new Dictionary<string, int>();
        private bool closed;
        private static readonly Regex Record = new Regex(@"\A[a-f0-9]{64} [WF?] [0-9]{1,10} [0-9]{1,10} [0-9]{1,5}\z");

        internal static string Id(string key)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "").ToLowerInvariant();
        }

        internal SkillsLessons(string data, string app, string player)
        {
            scope = Id(app + "\n" + player);
            if (!string.IsNullOrEmpty(data))
                path = Path.Combine(SkillsPaths.App(data, app), "outcomes.log");
            lock (files)
            {
                foreach (string row in Read())
                {
                    string key = row.Substring(0, 64);
                    int failures;
                    prior.TryGetValue(key, out failures);
                    prior[key] = Tally(failures, row[65]);
                }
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
            internal string Key;
            internal string[] Labels;
            internal bool Words, Pending, Reserved, Qualified, WaitForChange;
            internal long Frame, Start;
            internal int Ready, Result, Consecutive, Failures;
            internal double At, Last = double.NegativeInfinity;
        }

        internal void Add(SkillsBrain brain)
        {
            SkillsGraph graph = brain.Graph;
            if (graph.Lesson == null || string.IsNullOrEmpty(graph.Revision)) return;
            var attempt = new Attempt { Key = Id(scope + graph.Revision), Labels = graph.Lesson,
                Words = graph.Lesson[0].StartsWith("word:", StringComparison.Ordinal) };
            prior.TryGetValue(attempt.Key, out attempt.Failures);
            attempts[brain] = attempt;
        }

        private static int Tally(int failures, char result)
        {
            return result == 'F' ? Math.Min(2, failures + 1) : result == 'W' ? 0 : failures;
        }

        private void End(Attempt a, char result, double now)
        {
            int ms = (int)Math.Min(99999, Math.Max(0, (now - a.At) * 1000));
            SkillsData.Keep(changes, string.Format(CultureInfo.InvariantCulture,
                "{0} {1} {2} {3} {4}", a.Key, result, a.Start, a.Frame, ms), Most);
            a.Failures = Tally(a.Failures, result);
            a.Pending = false;
            a.Result = a.Consecutive = a.Ready = 0;
        }

        // Two independent frames must agree. A cached OCR result is never a second observation.
        internal void Observe(List<SkillsSighting> labels, bool freshWords, long frame, double captured, double now)
        {
            lock (gate)
            {
                if (closed) return;
                foreach (Attempt a in attempts.Values)
                {
                    if (frame <= a.Frame || a.Words && !freshWords) continue;
                    if (a.Reserved || a.Pending && captured <= a.At) continue;
                    double gap = captured - a.Last;
                    a.Last = captured;
                    a.Frame = frame;
                    int bits = 0;
                    foreach (SkillsSighting s in labels)
                    {
                        if (!(s.Score >= .80)) continue;
                        for (int i = 0; i < 3; i++)
                            if (string.Equals(s.Label, a.Labels[i], StringComparison.OrdinalIgnoreCase)) bits |= 1 << i;
                    }
                    bool stale = now - captured > SkillsEyes.StaleAfter;
                    if (!stale && bits != 1) a.WaitForChange = false;
                    if (bits != 1 || stale) a.Qualified = false;
                    if (!a.Pending)
                    {
                        if (gap > (a.Words ? 1.6 : .5)) a.Ready = 0;
                        a.Ready = !stale && bits == 1 ? Math.Min(3, a.Ready + 1) : 0;
                        a.Qualified = !a.WaitForChange && a.Ready > a.Failures;
                        continue;
                    }
                    if (stale || gap > (a.Words ? 1.6 : .5) || now - a.At > 6 || (bits & 6) == 6)
                    {
                        End(a, '?', now);
                        continue;
                    }
                    if (bits != 2 && bits != 4) { a.Consecutive = 0; continue; }
                    a.Consecutive = bits == a.Result ? a.Consecutive + 1 : 1;
                    a.Result = bits;
                    if (a.Consecutive >= 2) End(a, bits == 2 ? 'W' : 'F', now);
                }
            }
        }

        internal bool Qualified(SkillsBrain brain)
        {
            lock (gate) return !closed && attempts[brain].Qualified;
        }

        // Reserve before dispatch so a simultaneous observation cannot start a second attempt.
        // Repeated verified misses require a steadier start. Never create an action from recall.
        internal bool Begin(SkillsBrain brain, double now)
        {
            lock (gate)
            {
                Attempt a;
                if (closed || !attempts.TryGetValue(brain, out a)) return false;
                if (a.Pending && now - a.At > 6) End(a, '?', now);
                if (a.Pending || a.Reserved || now - a.Last > SkillsEyes.StaleAfter || !a.Qualified || a.Ready == 0) return false;
                a.Start = a.Frame;
                a.At = now;
                a.Reserved = true;
                a.Ready = 0;
                return true;
            }
        }

        internal void Dispatch(SkillsBrain brain, bool accepted, double now)
        {
            lock (gate)
            {
                Attempt a;
                if (closed || !attempts.TryGetValue(brain, out a)) return;
                a.At = now;
                a.Reserved = false;
                a.Pending = accepted;
                a.WaitForChange = accepted;
                a.Consecutive = a.Result = 0;
            }
        }

        internal string[] Finish(double now)
        {
            string[] pending;
            lock (gate)
            {
                if (closed) return new string[0];
                closed = true;
                foreach (Attempt a in attempts.Values) if (a.Pending) End(a, '?', now);
                pending = changes.ToArray();
            }
            if (path == null || pending.Length == 0) return pending;
            lock (files)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    var rows = Read();
                    foreach (string row in pending) SkillsData.Keep(rows, row, Most);
                    File.WriteAllLines(path + ".new", rows.ToArray(), new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(path + ".new", path, null);
                    else File.Move(path + ".new", path);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return pending;
        }
    }
}
