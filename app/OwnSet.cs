using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // The other side's own set on her Topics page, names only in the side's data. A few to start by her lean; each grows
    // as she talks, a % to 100 with this week's count, and pulls its neighbours in; never all of them.
    internal static class OwnSet
    {
        // The side's data, tab-separated rows: title, note, item, near, lean, turns (an act moved at 100), opposite, switch,
        // yours, theirs (their words that say one) and does (their act that says one).
        internal static string SenpaiSet = "";
        internal const int Start = 3;
        internal const double Joins = 8, NamedGrowth = 1, StartLevel = 4;
        private static readonly object gate = new object();
        private static string parsedFrom;
        private static string title, note, yours, switcher, begs;
        // From the side's data: how she is with one past each mark, and the moods she can be all in.
        private static readonly SortedDictionary<double, string> tiers = new SortedDictionary<double, string>();
        private static readonly List<string> fits = new List<string>();
        // From the side's data: what she says asking for one she is all in on, a list for each.
        private static readonly Dictionary<string, List<string>> pleads = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> items = new List<string>();
        private static readonly Dictionary<string, Dictionary<string, double>> near = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, double>> leans = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, double>> turns = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, double>> opposite = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<KeyValuePair<string, Regex>> theirs = new List<KeyValuePair<string, Regex>>();
        private static readonly Dictionary<string, List<string>> does = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        // From the side's data: the ones that are a role, how far in each personality leans, and what each sets an act's like to.
        private static readonly List<string> roles = new List<string>();
        private static readonly Dictionary<string, double> depth = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, double>> likes = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, double>> pulls = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<string>> petnames = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        // Theirs, kept beside hers under this name, whoever she is.
        internal const string Yours = "~you";
        internal const int Week = 7;
        // For the checks: the day it is, and how willing she is.
        internal static Func<DateTime> Today = delegate { return SimTime.Now.Date; };
        internal static Func<int> Willing = delegate { return Mood.Willing; };
        // For the checks: a pick instead of a die.
        internal static Random Dice = new Random();

        private static void Parse()
        {
            string text = SenpaiSet ?? "";
            if (text == parsedFrom) return;
            parsedFrom = text;
            title = note = yours = switcher = begs = null;
            tiers.Clear();
            fits.Clear();
            pleads.Clear();
            items.Clear();
            near.Clear();
            leans.Clear();
            turns.Clear();
            roles.Clear();
            depth.Clear();
            likes.Clear();
            pulls.Clear();
            petnames.Clear();
            opposite.Clear();
            theirs.Clear();
            does.Clear();
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string[] p = raw.Split('\t');
                double w;
                if (p.Length == 2 && p[0] == "title") title = p[1].Trim();
                else if (p.Length == 2 && p[0] == "note") note = p[1].Trim();
                else if (p.Length == 2 && p[0] == "item" && p[1].Trim().Length > 0) items.Add(p[1].Trim());
                else if (p.Length == 4 && p[0] == "near" && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) { Link(near, p[1], p[2], w); Link(near, p[2], p[1], w); }
                else if (p.Length == 4 && p[0] == "lean" && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) Link(leans, p[1], p[2], w);
                else if (p.Length == 4 && p[0] == "turns" && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) Link(turns, p[2], p[1], w);
                else if (p.Length == 2 && p[0] == "role" && p[1].Trim().Length > 0) roles.Add(p[1].Trim());
                else if (p.Length == 3 && p[0] == "depth" && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) depth[p[1].Trim()] = w;
                else if (p.Length == 4 && p[0] == "likes" && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) Link(likes, p[2], p[1], w);
                else if (p.Length == 4 && p[0] == "pulls" && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) Link(pulls, p[1], p[2], w);
                else if (p.Length == 3 && p[0] == "petname" && p[2].Trim().Length > 0)
                {
                    List<string> into;
                    if (!petnames.TryGetValue(p[1].Trim(), out into)) petnames[p[1].Trim()] = into = new List<string>();
                    into.Add(p[2].Trim());
                }
                else if (p.Length == 3 && p[0] == "opposite") { Link(opposite, p[1], p[2], 1); Link(opposite, p[2], p[1], 1); }
                else if (p.Length == 2 && p[0] == "switch") switcher = p[1].Trim();
                else if (p.Length == 3 && p[0] == "tier" && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) tiers[w] = p[2].Trim();
                else if (p.Length == 2 && p[0] == "begs") begs = p[1].Trim();
                else if (p.Length == 2 && p[0] == "fits") fits.Add(p[1].Trim());
                else if (p.Length == 3 && p[0] == "plead" && p[2].Trim().Length > 0)
                {
                    List<string> into;
                    if (!pleads.TryGetValue(p[1].Trim(), out into)) pleads[p[1].Trim()] = into = new List<string>();
                    into.Add(p[2].Trim());
                }
                else if (p.Length == 2 && p[0] == "yours") yours = p[1].Trim();
                else if (p.Length == 3 && p[0] == "theirs")
                {
                    try { theirs.Add(new KeyValuePair<string, Regex>(p[1].Trim(), new Regex(@"(?<![\p{L}\p{N}])(?:" + p[2].Trim() + @")(?![\p{L}\p{N}])", RegexOptions.IgnoreCase))); }
                    catch (ArgumentException) { }
                }
                else if (p.Length == 3 && p[0] == "does")
                {
                    List<string> into;
                    if (!does.TryGetValue(p[1].Trim(), out into)) does[p[1].Trim()] = into = new List<string>();
                    into.Add(p[2].Trim());
                }
            }
        }

        private static void Link(Dictionary<string, Dictionary<string, double>> table, string a, string b, double w)
        {
            Dictionary<string, double> row;
            if (!table.TryGetValue(a.Trim(), out row)) table[a.Trim()] = row = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            row[b.Trim()] = w;
        }

        // Only on her other side, and only with its data there.
        internal static bool Shown { get { lock (gate) { Parse(); return Brain.SenpaiLive && title != null && items.Count > 0; } } }
        internal static string Title { get { lock (gate) { Parse(); return title ?? ""; } } }
        internal static string YoursTitle { get { lock (gate) { Parse(); return yours ?? ""; } } }
        internal static string[] Items { get { lock (gate) { Parse(); return items.ToArray(); } } }

        // ---------- What she keeps: "personality|name|level|in" a row, in the side's own folder ----------

        private sealed class Row
        {
            internal string Name;
            internal double Level;
            internal bool In, Out, Hand;
            // Day number to how many; only the last week is kept.
            internal readonly SortedDictionary<int, int> Days = new SortedDictionary<int, int>();
            // The day it was last done for; 0 is never, and one never done for doesn't fall.
            internal int Last;
        }

        private static int DayOf(DateTime day) { return (int)(day.Date.Ticks / TimeSpan.TicksPerDay); }

        private static int Recent(Row row)
        {
            int today = DayOf(Today()), many = 0;
            foreach (KeyValuePair<int, int> one in row.Days) if (one.Key > today - Week) many += one.Value;
            return many;
        }

        // Something was done for it today: counted, and the days past the week let go.
        private static void Count(Row row)
        {
            int today = DayOf(Today()), had;
            row.Days.TryGetValue(today, out had);
            row.Days[today] = had + 1;
            row.Last = today;
            List<int> old = new List<int>();
            foreach (int day in row.Days.Keys) if (day <= today - Week) old.Add(day);
            foreach (int day in old) row.Days.Remove(day);
        }

        private static void Grow(Row row, double by) { row.Level = Math.Min(Most, row.Level + by); }

        // An opposite of one already hers stays out of a pull, unless she has the one that can be both.
        private static bool Blocked(Dictionary<string, Row> rows, string name)
        {
            Dictionary<string, double> other;
            if (!opposite.TryGetValue(name, out other)) return false;
            Row both;
            if (switcher != null && rows.TryGetValue(switcher, out both) && both.In) return false;
            foreach (string one in other.Keys) { Row row; if (rows.TryGetValue(one, out row) && row.In) return true; }
            return false;
        }

        internal static Func<string> Folder = delegate { Func<string> f = Expansion.Folder; return f == null ? null : f(); };

        private static string Kept { get { string root = Folder(); return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "own set.txt"); } }

        private static Dictionary<string, Row> Read(string personality)
        {
            Parse();
            Dictionary<string, Row> rows = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
            string path = Kept;
            if (path == null || !File.Exists(path)) return rows;
            foreach (string line in KeptLines(path))
            {
                string[] p = line.Split('|');
                double level;
                if (p.Length < 4 || p.Length > 6 || !string.Equals(p[0], personality, StringComparison.OrdinalIgnoreCase) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out level)) continue;
                // One typed as "Name 100%" before a % could be set is that one at that %.
                Match typed = Regex.Match(p[1], @"^(.+?)\s+(\d{1,3})\s*%$");
                if (typed.Success && items.Exists(one => string.Equals(one, typed.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    p[1] = ItemNamed(typed.Groups[1].Value.Trim());
                    level = Math.Min(Most, double.Parse(typed.Groups[2].Value, CultureInfo.InvariantCulture));
                }
                Row row = rows[p[1]] = new Row { Name = p[1], Level = Math.Min(Most, level), In = p[3] == "in" || p[3] == "hand", Out = p[3] == "out", Hand = p[3] == "hand" };
                if (p.Length == 6) int.TryParse(p[5], out row.Last);
                if (p.Length >= 5)
                    foreach (string day in p[4].Split(','))
                    {
                        string[] d = day.Split(':');
                        int at, many;
                        if (d.Length == 2 && int.TryParse(d[0], out at) && int.TryParse(d[1], out many)) row.Days[at] = many;
                    }
            }
            return rows;
        }

        private static void Write(string personality, Dictionary<string, Row> rows)
        {
            string path = Kept;
            if (path == null) return;
            List<string> lines = new List<string>();
            if (File.Exists(path) || keptLines != null) foreach (string line in KeptLines(path)) if (!line.StartsWith(personality + "|", StringComparison.OrdinalIgnoreCase)) lines.Add(line);
            foreach (Row one in rows.Values)
            {
                List<string> days = new List<string>();
                foreach (KeyValuePair<int, int> day in one.Days) days.Add(day.Key + ":" + day.Value);
                lines.Add(personality + "|" + one.Name + "|" + one.Level.ToString("0.##", CultureInfo.InvariantCulture) + "|" + (one.In && one.Hand ? "hand" : one.In ? "in" : one.Out ? "out" : "-") + (days.Count > 0 || one.Last > 0 ? "|" + string.Join(",", days.ToArray()) : "") + (one.Last > 0 ? "|" + one.Last : ""));
            }
            KeepWrite(path, lines.ToArray());
        }

        // own set.txt held in memory: read again only when its time or size moves (an edit by hand), and written on the
        // pool, the latest text only, so an act landing never waits on the disk (a landed act once held her window 317 ms).
        private static string[] keptLines;
        private static string keptPath, pendingText;
        private static DateTime keptAt;
        private static long keptLength = -1;
        private static int writing;

        // Checks read the file straight back, so theirs is written at once.
        internal static Func<bool> Inline = delegate { return false; };

        private static string[] KeptLines(string path)
        {
            if (keptLines != null && keptPath == path)
            {
                if (pendingText != null) return keptLines;
                FileInfo about = new FileInfo(path);
                if (!about.Exists || (about.LastWriteTimeUtc == keptAt && about.Length == keptLength)) return keptLines;
            }
            keptLines = File.Exists(path) ? Notes.ReadLines(path) : new string[0];
            keptPath = path;
            Stamp(path);
            return keptLines;
        }

        private static void Stamp(string path)
        {
            FileInfo about = new FileInfo(path);
            keptAt = about.Exists ? about.LastWriteTimeUtc : DateTime.MinValue;
            keptLength = about.Exists ? about.Length : -1;
        }

        private static void KeepWrite(string path, string[] lines)
        {
            keptLines = lines;
            keptPath = path;
            pendingText = string.Join("\n", lines) + "\n";
            if (Inline()) { WritePending(); return; }
            if (System.Threading.Interlocked.CompareExchange(ref writing, 1, 0) == 0)
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { WritePending(); } finally { System.Threading.Interlocked.Exchange(ref writing, 0); } });
        }

        // The latest text written; a write asked for while one runs is caught by the loop.
        private static void WritePending()
        {
            while (true)
            {
                string text, path;
                lock (gate) { text = pendingText; path = keptPath; }
                if (text == null || path == null) return;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    Notes.WriteAll(path, text);
                }
                catch (IOException caughtOne) { CapriDesktop.Brain.Caught(caughtOne); return; }
                catch (UnauthorizedAccessException caughtOne) { CapriDesktop.Brain.Caught(caughtOne); return; }
                lock (gate)
                {
                    if (!ReferenceEquals(pendingText, text)) continue;
                    pendingText = null;
                    Stamp(path);
                    return;
                }
            }
        }

        // As she closes: anything waiting written now.
        internal static void Flush() { lock (gate) { } WritePending(); }

        // Hers for a personality, strongest first, rolled the first time: a few, weighted by the personality's leaning.
        internal static List<KeyValuePair<string, double>> Hers(string personality)
        {
            List<KeyValuePair<string, double>> hers = new List<KeyValuePair<string, double>>();
            if (string.IsNullOrEmpty(personality)) return hers;
            lock (gate)
            {
                Parse();
                if (items.Count == 0) return hers;
                Dictionary<string, Row> rows = Read(personality);
                if (personality != Yours && roles.Count > 0 && (rows.Count == 0 || Untouched(rows)) && !Chained(personality))
                {
                    rows = Chain(personality);
                    Write(personality, rows);
                    MarkChained(personality);
                }
                else if (rows.Count == 0 && personality != Yours)
                {
                    foreach (string one in Roll(personality, null, Start, null)) rows[one] = new Row { Name = one, Level = StartLevel, In = true };
                    Write(personality, rows);
                }
                // Step 6 once a personality: the ones of her list her set pulls in, a personality used before included.
                if (personality != Yours && pulls.Count > 0 && !Marked(IntoPath, personality)) { RollInto(personality, rows); Mark(IntoPath, personality); }
                foreach (Row one in rows.Values) if (one.In) hers.Add(new KeyValuePair<string, double>(one.Name, one.Level));
            }
            hers.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            return hers;
        }

        // The chain's first rolls as the side opens: her role and how far in, from vanilla to all in, then
        // the ones near that role at that depth, and one more she leans to. Rolled once a personality, then grown by use.
        private static Dictionary<string, Row> Chain(string personality)
        {
            Dictionary<string, double> lean = Leaning(personality, null);
            // The role, by her lean to each.
            double total = 0;
            foreach (string one in roles) total += Weight(lean, one);
            double at = Dice.NextDouble() * total;
            string role = roles[roles.Count - 1];
            foreach (string one in roles) { at -= Weight(lean, one); if (at <= 0) { role = one; break; } }
            // How far in: one in seven vanilla (5 to 25, the mild zone), half moderate (30 to 65), the rest strong (70 to 95).
            double roll = Dice.NextDouble(), far = roll < 0.15 ? 5 + Dice.Next(21) : roll < 0.65 ? 30 + Dice.Next(36) : 70 + Dice.Next(26), shift;
            if (depth.TryGetValue(personality, out shift)) far += shift;
            far = Math.Max(5, Math.Min(Most, far));
            Dictionary<string, Row> rows = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
            rows[role] = new Row { Name = role, Level = Math.Round(far), In = true };
            // The ones near her role, at her depth times how near, a little either way; under 10 isn't hers.
            Dictionary<string, double> by;
            if (near.TryGetValue(role, out by))
                foreach (KeyValuePair<string, double> one in by)
                {
                    double level = Math.Round(far * one.Value * (0.6 + Dice.NextDouble() * 0.6));
                    if (level >= 10 && !rows.ContainsKey(one.Key)) rows[one.Key] = new Row { Name = one.Key, Level = Math.Min(Most, level), In = true };
                }
            // One more she leans to, lighter.
            foreach (string one in Roll(personality, null, 1, rows.Keys))
            {
                double level = Math.Round(far * 0.3);
                if (level >= 10) rows[one] = new Row { Name = one, Level = level, In = true };
            }
            return rows;
        }

        // Step 6: what her set pulls in from her list, by each one's % and pull; one or two vanilla, up to five all in.
        private static void RollInto(string personality, Dictionary<string, Row> rows)
        {
            Dictionary<string, double> weight = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            double far = 0;
            foreach (Row one in rows.Values)
            {
                if (!one.In) continue;
                far = Math.Max(far, one.Level);
                Dictionary<string, double> by;
                if (!pulls.TryGetValue(one.Name, out by)) continue;
                foreach (KeyValuePair<string, double> pull in by) { double had; weight.TryGetValue(pull.Key, out had); weight[pull.Key] = had + pull.Value * one.Level / Most; }
            }
            int many = far < 26 ? 1 + Dice.Next(2) : far < 70 ? 2 + Dice.Next(2) : 3 + Dice.Next(3);
            List<string> left = new List<string>(weight.Keys);
            for (int got = 0; got < many && left.Count > 0; got++)
            {
                double total = 0;
                foreach (string one in left) total += weight[one];
                double at = Dice.NextDouble() * total;
                string picked = left[left.Count - 1];
                foreach (string one in left) { at -= weight[one]; if (at <= 0) { picked = one; break; } }
                left.Remove(picked);
                Fields.Set(Fields.Into, personality, picked, Math.Max(10, Math.Round(far * (0.6 + Dice.NextDouble() * 0.4))));
            }
            // Step 7: a role of hers that takes it likes hearing the names that go with what she pulled in.
            if (RoleWay(rows) <= 0) foreach (string name in NamesFor(personality)) Fields.In(Fields.Word, personality, name.ToLowerInvariant(), 0);
        }

        // Which way her strongest role goes: under nought she takes it (the first role listed), over it she gives (the second),
        // nought both (any other). Read from the data's order, so no role is named here.
        private static int RoleWay(Dictionary<string, Row> rows)
        {
            string strongest = null;
            double best = -1;
            foreach (string role in roles) { Row row; if (rows.TryGetValue(role, out row) && row.In && row.Level > best) { best = row.Level; strongest = role; } }
            if (strongest == null) return 0;
            int at = roles.IndexOf(strongest);
            return at == 0 ? -1 : at == 1 ? 1 : 0;
        }

        private static List<string> NamesFor(string personality)
        {
            List<string> found = new List<string>();
            foreach (string item in Fields.Shown(Fields.Into, personality))
            {
                List<string> its;
                if (petnames.TryGetValue(item, out its)) foreach (string one in its) if (!found.Contains(one)) found.Add(one);
            }
            return found;
        }

        // What she calls them on this side, from what she pulled in, when her strongest role gives or goes both ways.
        internal static string[] Calls(string personality)
        {
            if (!Shown || string.IsNullOrEmpty(personality)) return new string[0];
            lock (gate)
            {
                Parse();
                if (petnames.Count == 0 || RoleWay(Read(personality)) < 0) return new string[0];
            }
            return NamesFor(personality).ToArray();
        }

        // One of hers from step 6 for a line, by its %: null when none.
        internal static string IntoPick(string personality)
        {
            if (!Shown || string.IsNullOrEmpty(personality)) return null;
            List<string> mine = Fields.Shown(Fields.Into, personality);
            if (mine.Count == 0) return null;
            double total = 0;
            foreach (string one in mine) total += Math.Max(1, Fields.Level(Fields.Into, personality, one, 10));
            double at;
            lock (gate) at = Dice.NextDouble() * total;
            foreach (string one in mine) { at -= Math.Max(1, Fields.Level(Fields.Into, personality, one, 10)); if (at <= 0) return one; }
            return mine[mine.Count - 1];
        }

        private static string IntoPath { get { string root = Folder(); return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "own set into.txt"); } }

        private static bool Marked(string path, string personality)
        {
            if (path == null || !File.Exists(path)) return false;
            foreach (string line in Notes.ReadLines(path)) if (string.Equals(line.Trim(), personality, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void Mark(string path, string personality)
        {
            if (path == null) return;
            List<string> lines = new List<string>(File.Exists(path) ? Notes.ReadLines(path) : new string[0]);
            lines.Add(personality);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Notes.WriteAll(path, string.Join("\n", lines.ToArray()) + "\n");
        }

        // Never touched: everything at its start, nothing done, nothing set by hand.
        private static bool Untouched(Dictionary<string, Row> rows)
        {
            foreach (Row one in rows.Values) if (one.Level > StartLevel || one.Hand || one.Days.Count > 0 || one.Last > 0) return false;
            return true;
        }

        private static string ChainedPath { get { string root = Folder(); return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "own set rolled.txt"); } }

        private static bool Chained(string personality)
        {
            string path = ChainedPath;
            if (path == null || !File.Exists(path)) return false;
            foreach (string line in Notes.ReadLines(path)) if (string.Equals(line.Trim(), personality, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void MarkChained(string personality)
        {
            string path = ChainedPath;
            if (path == null) return;
            List<string> lines = new List<string>(File.Exists(path) ? Notes.ReadLines(path) : new string[0]);
            lines.Add(personality);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Notes.WriteAll(path, string.Join("\n", lines.ToArray()) + "\n");
        }

        // An act's starting like on this side, worked out live from hers: each one's % times what it sets the act to, added up,
        // -5 to 5. False when none of hers says anything about the act, so her other numbers stand.
        internal static bool Derived(string personality, string act, out int like)
        {
            like = 0;
            if (!Shown || string.IsNullOrEmpty(personality) || string.IsNullOrEmpty(act)) return false;
            lock (gate)
            {
                Parse();
                Dictionary<string, double> by;
                if (!likes.TryGetValue(act, out by)) return false;
                Dictionary<string, Row> rows = Read(personality);
                double sum = 0;
                bool any = false;
                foreach (KeyValuePair<string, double> one in by)
                {
                    Row row;
                    if (!rows.TryGetValue(one.Key, out row) || !row.In) continue;
                    sum += one.Value * row.Level / Most;
                    any = true;
                }
                if (!any) return false;
                like = (int)Math.Max(-5, Math.Min(5, Math.Round(sum)));
                return true;
            }
        }

        // Once a day she runs: one not done for in a week falls a 21st of the way, never under where she starts, so it
        // fades over 3 weeks of her running until it's used again. Days she is closed don't count.
        internal static void Fall()
        {
            lock (gate)
            {
                string path = Kept;
                if (path == null || !File.Exists(path)) return;
                int today = DayOf(Today()), fell;
                string mark = Path.Combine(Path.GetDirectoryName(path), "own set fell.txt");
                if (File.Exists(mark) && int.TryParse(File.ReadAllText(mark).Trim(), out fell) && fell == today) return;
                File.WriteAllText(mark, today.ToString(CultureInfo.InvariantCulture));
                List<string> lines = new List<string>();
                foreach (string line in Notes.ReadLines(path))
                {
                    string[] p = line.Split('|');
                    double level;
                    int last;
                    if (p.Length == 6 && int.TryParse(p[5], out last) && last > 0 && today - last >= Week && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out level) && level > StartLevel)
                    {
                        p[2] = Math.Max(StartLevel, level - Most / 21).ToString("0.##", CultureInfo.InvariantCulture);
                        lines.Add(string.Join("|", p));
                    }
                    else lines.Add(line);
                }
                Notes.WriteAll(path, string.Join("\n", lines.ToArray()) + "\n");
            }
        }

        // What was done for one in the last week, for the fold beside its %.
        internal static int Interactions(string personality, string name)
        {
            if (string.IsNullOrEmpty(personality)) return 0;
            lock (gate)
            {
                Row row;
                return Read(personality).TryGetValue(name ?? "", out row) ? Recent(row) : 0;
            }
        }

        // A few, none twice: a name the personality leans to weighs more, the rest one each, so a lean is never a lock.
        private static List<string> Roll(string personality, string mood, int many, ICollection<string> skip)
        {
            Dictionary<string, double> lean = Leaning(personality, mood);
            List<string> left = items.FindAll(one => skip == null || !skip.Contains(one)), picked = new List<string>();
            while (picked.Count < Math.Min(many, items.Count) && left.Count > 0)
            {
                double total = 0;
                foreach (string one in left) total += Weight(lean, one);
                double at = Dice.NextDouble() * total;
                foreach (string one in left)
                {
                    at -= Weight(lean, one);
                    if (at > 0) continue;
                    picked.Add(one);
                    left.Remove(one);
                    break;
                }
            }
            return picked;
        }

        // A personality's leaning with its mood's added on top, when the side names one for that mood.
        private static Dictionary<string, double> Leaning(string personality, string mood)
        {
            Dictionary<string, double> made = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase), part;
            foreach (string named in new[] { personality, mood })
                if (!string.IsNullOrEmpty(named) && leans.TryGetValue(named, out part))
                    foreach (KeyValuePair<string, double> one in part) { double had; made.TryGetValue(one.Key, out had); made[one.Key] = had + one.Value; }
            return made;
        }

        // How many she starts with: more where the personality and mood lean hard, fewer where they barely lean.
        internal static int StartFor(string personality, string mood)
        {
            int strong = 0;
            foreach (double weight in Leaning(personality, mood).Values) if (weight >= 2) strong++;
            int many = strong >= 3 ? Start + 2 : strong >= 1 ? Start : Start - 1;
            return Math.Max(1, Math.Min(many, Math.Max(1, items.Count)));
        }

        // Picked again by hand: the ones added by hand stay, the ones taken out stay out, the rest are rolled afresh, a
        // few more or not, each at any level: mostly low, now and then all the way, like someone met for the first time.
        internal static void Reroll(string personality, string mood)
        {
            if (!Shown || string.IsNullOrEmpty(personality) || personality == Yours) return;
            lock (gate)
            {
                Parse();
                if (items.Count == 0) return;
                Dictionary<string, Row> rows = Read(personality), kept = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
                foreach (Row one in rows.Values) if ((one.In && one.Hand) || one.Out) kept[one.Name] = one;
                foreach (string one in Roll(personality, mood, StartFor(personality, mood) + Dice.Next(3), kept.Keys)) kept[one] = new Row { Name = one, Level = OpenLevel(), In = true };
                Write(personality, kept);
            }
        }

        internal const double Most = 100;

        private static double OpenLevel() { double u = Dice.NextDouble(); return Math.Round(StartLevel + (Most - StartLevel) * u * u * u, 1); }

        private static double Weight(Dictionary<string, double> lean, string one) { double w; return lean != null && lean.TryGetValue(one, out w) ? Math.Max(0, w) : 1; }

        // A line of theirs as she replies: only one named grows, and pulls its neighbours by nearness; a neighbour pulled
        // past the mark joins hers, while some always stay out.
        internal static void Heard(string said, string personality)
        {
            if (!Shown || string.IsNullOrEmpty(personality)) return;
            lock (gate)
            {
                Dictionary<string, Row> rows = Read(personality);
                if (rows.Count == 0) return;
                Dictionary<string, double> gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                foreach (string one in items)
                    if (Names(said, one))
                    {
                        Gain(gains, one, NamedGrowth);
                        Row row;
                        if (!rows.TryGetValue(one, out row)) rows[one] = row = new Row { Name = one };
                        Count(row);
                    }
                Spread(rows, gains);
                Write(personality, rows);
                Theirs(said);
            }
        }

        // Each one grown pulls the ones of the same sort up with it, by nearness; one pulled past the mark joins, while some
        // always stay out.
        private static void Spread(Dictionary<string, Row> rows, Dictionary<string, double> gains, bool theirs = false)
        {
            Dictionary<string, double> pulled = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, double> grown in gains)
            {
                Gain(pulled, grown.Key, grown.Value);
                Dictionary<string, double> by;
                if (near.TryGetValue(grown.Key, out by)) foreach (KeyValuePair<string, double> other in by) Gain(pulled, other.Key, grown.Value * other.Value);
            }
            int members = 0;
            foreach (Row one in rows.Values) if (one.In) members++;
            int most = Math.Max(Start, items.Count - Math.Max(1, items.Count / 4));
            foreach (KeyValuePair<string, double> one in pulled)
            {
                if (!items.Exists(i => string.Equals(i, one.Key, StringComparison.OrdinalIgnoreCase)) && !rows.ContainsKey(one.Key)) continue;
                Row row;
                if (!rows.TryGetValue(one.Key, out row)) rows[one.Key] = row = new Row { Name = one.Key };
                Grow(row, one.Value);
                if (!row.In && !row.Out && row.Level >= Joins && (theirs || members < most && !Blocked(rows, one.Key))) { row.In = true; members++; }
            }
        }

        // Their words that say what they're into: each counts for theirs and grows it; the third time it shows.
        private static void Theirs(string said)
        {
            if (string.IsNullOrEmpty(said) || theirs.Count == 0) return;
            Dictionary<string, Row> rows = null;
            Dictionary<string, double> gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Regex> one in theirs)
            {
                if (!one.Value.IsMatch(said)) continue;
                if (rows == null) rows = Read(Yours);
                Mark(rows, gains, one.Key);
            }
            if (rows != null) { Spread(rows, gains, true); Write(Yours, rows); }
        }

        private static void Mark(Dictionary<string, Row> rows, Dictionary<string, double> gains, string name)
        {
            Row row;
            if (!rows.TryGetValue(name, out row)) rows[name] = row = new Row { Name = name };
            Count(row);
            Gain(gains, name, NamedGrowth * 3);
        }

        // Something they did to her that says what they're into.
        internal static void TheyDid(string act)
        {
            if (!Shown || string.IsNullOrEmpty(act)) return;
            lock (gate)
            {
                List<string> into;
                if (!does.TryGetValue(act, out into)) return;
                Dictionary<string, Row> rows = Read(Yours);
                Dictionary<string, double> gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                foreach (string one in into) Mark(rows, gains, one);
                Spread(rows, gains, true);
                Write(Yours, rows);
            }
        }

        // An act turned by the ones of hers that cover it, by % and how willing she is; one that landed grows them and
        // their kind, a look ahead just reads.
        internal static int Turned(string act, int worth, string personality, bool landed, out string why)
        {
            why = null;
            if (!Shown || string.IsNullOrEmpty(personality) || string.IsNullOrEmpty(act)) return worth;
            lock (gate)
            {
                Parse();
                Dictionary<string, double> by;
                if (!turns.TryGetValue(act, out by)) return worth;
                double willing = Math.Max(0, Math.Min(1, (Willing() - 2) / 6.0));
                if (willing <= 0) return worth;
                Dictionary<string, Row> rows = Read(personality);
                double shift = 0;
                List<string> named = new List<string>();
                Dictionary<string, double> gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, double> one in by)
                {
                    Row row;
                    if (landed && !(rows.TryGetValue(one.Key, out row) && row.Out)) Gain(gains, one.Key, NamedGrowth);
                    if (!rows.TryGetValue(one.Key, out row) || !row.In) continue;
                    shift += one.Value * row.Level / Most * willing;
                    named.Add(one.Key + " " + Math.Round(row.Level) + "%");
                    if (landed) Count(row);
                }
                if (landed && gains.Count > 0) { Spread(rows, gains); Write(personality, rows); }
                if (named.Count == 0) return worth;
                why = string.Join(", ", named.ToArray());
                return Math.Max(-5, Math.Min(5, (int)Math.Round(worth + shift)));
            }
        }

        private static void Gain(Dictionary<string, double> into, string name, double by) { double had; into.TryGetValue(name, out had); into[name] = had + by; }

        private static bool Names(string said, string one) { return !string.IsNullOrEmpty(said) && Regex.IsMatch(said, @"(?<![\p{L}\p{N}])" + Regex.Escape(one) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase); }

        // Set by hand to a %: hers at once, at exactly that.
        internal static void Set(string personality, string name, double level)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(personality)) return;
            Add(personality, name);
            lock (gate)
            {
                Dictionary<string, Row> rows = Read(personality);
                Row row;
                if (!rows.TryGetValue(ItemNamed(name.Trim()), out row)) return;
                row.Level = Math.Max(0, Math.Min(Most, level));
                Write(personality, rows);
            }
        }

        // A typed name as the side's data spells it, when it is one of its items.
        private static string ItemNamed(string typed)
        {
            Parse();
            string found = items.Find(one => string.Equals(one, typed, StringComparison.OrdinalIgnoreCase));
            return found ?? typed;
        }

        // Added by hand: hers at once, at the joining mark. Taken out: never joins again by a pull, only by hand.
        internal static void Add(string personality, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(personality)) return;
            lock (gate)
            {
                name = ItemNamed(name.Trim());
                Dictionary<string, Row> rows = Read(personality);
                Row row;
                if (!rows.TryGetValue(name.Trim(), out row)) rows[name.Trim()] = row = new Row { Name = name.Trim() };
                row.In = true;
                row.Out = false;
                row.Hand = true;
                row.Level = Math.Min(Most, Math.Max(row.Level, Joins));
                Write(personality, rows);
            }
        }

        internal static void Remove(string personality, string name)
        {
            lock (gate)
            {
                Dictionary<string, Row> rows = Read(personality);
                Row row;
                if (!rows.TryGetValue(name ?? "", out row)) return;
                row.In = false;
                row.Out = true;
                Write(personality, rows);
            }
        }

        // For her turn note on the side: hers, strongest first.
        internal static string Note(string personality) { return Note(personality, Personalities.Attitude); }

        // Hers strongest first, then each past a mark with how she is with it; at the top one, willing 8 or more and in a
        // mood that fits, she asks for it outright.
        internal static string Note(string personality, string mood)
        {
            if (!Shown) return "";
            List<KeyValuePair<string, double>> hers = Hers(personality);
            if (hers.Count == 0) return "";
            List<string> names = hers.ConvertAll(one => one.Key);
            StringBuilder said = new StringBuilder("\n" + (note ?? "") + " " + string.Join(", ", names.ToArray()) + ".");
            double top = -1;
            lock (gate)
            {
                foreach (KeyValuePair<double, string> tier in tiers)
                {
                    List<string> at = new List<string>();
                    foreach (KeyValuePair<string, double> one in hers) if (one.Value >= tier.Key && TierOf(one.Value) == tier.Key) at.Add(one.Key);
                    if (at.Count == 0) continue;
                    said.Append(" ").Append(string.Join(", ", at.ToArray())).Append(": ").Append(tier.Value).Append(".");
                    top = tier.Key;
                }
                bool fitting = mood != null && fits.Exists(f => string.Equals(f, mood, StringComparison.OrdinalIgnoreCase));
                if (begs != null && tiers.Count > 0 && top == LastTier() && Willing() >= 8 && fitting) said.Append(" ").Append(begs);
            }
            return said.ToString();
        }

        // All in on one of hers right now: at the top mark, willing 8 or more and in a mood that fits.
        internal static bool AllIn(string personality, string mood)
        {
            if (!Shown || string.IsNullOrEmpty(personality) || Willing() < 8) return false;
            List<KeyValuePair<string, double>> hers = Hers(personality);
            lock (gate)
            {
                if (tiers.Count == 0 || mood == null || !fits.Exists(f => string.Equals(f, mood, StringComparison.OrdinalIgnoreCase))) return false;
                double top = LastTier();
                return hers.Exists(one => one.Value >= top);
            }
        }

        // Left quiet: now and then she asks for one she is all in on, at the top mark, willing 8 or more and in a mood that
        // fits; 25 minutes to 2 hours apart, rolled each time. Her lines for it grow like her others. Null otherwise.
        internal static Func<string, string, string, string[], string[]> Grown = delegate(string who, string mood, string set, string[] stock) { return stock; };
        internal static Func<DateTime> BegClock = delegate { return SimTime.UtcNow; };
        internal const int BegLeast = 25, BegMost = 120;
        private static DateTime begDue = DateTime.MinValue;

        private static DateTime NextBeg(DateTime now) { return now.AddMinutes(BegLeast + Dice.Next(BegMost - BegLeast + 1)); }

        internal static string Beg(string personality, string mood)
        {
            if (!Shown || string.IsNullOrEmpty(personality) || Willing() < 8) return null;
            DateTime now = BegClock();
            List<string> wanted = new List<string>();
            lock (gate)
            {
                if (begDue == DateTime.MinValue) { begDue = NextBeg(now); return null; }
                if (now < begDue) return null;
                if (tiers.Count == 0 || mood == null || !fits.Exists(f => string.Equals(f, mood, StringComparison.OrdinalIgnoreCase))) return null;
            }
            double top;
            lock (gate) top = LastTier();
            foreach (KeyValuePair<string, double> one in Hers(personality))
                lock (gate) if (one.Value >= top && pleads.ContainsKey(one.Key)) wanted.Add(one.Key);
            if (wanted.Count == 0) return null;
            string pick = wanted[Dice.Next(wanted.Count)];
            string[] stock;
            lock (gate) stock = pleads[pick].ToArray();
            string[] lines = Grown(personality, mood, "When she begs for " + pick, stock);
            if (lines == null || lines.Length == 0) return null;
            lock (gate) begDue = NextBeg(now);
            return Sayings.Freshest(lines, Dice) ?? lines[Dice.Next(lines.Length)];
        }

        private static double TierOf(double level)
        {
            double at = -1;
            foreach (double mark in tiers.Keys) if (level >= mark) at = mark;
            return at;
        }

        private static double LastTier() { double last = -1; foreach (double mark in tiers.Keys) last = mark; return last; }

#if CHECKS
        internal static void Check(List<string> checks, string folder)
        {
            string setWas = SenpaiSet;
            bool sideWas = Brain.SenpaiOn, airWas = Brain.OnAir;
            Func<string> folderWas = Folder;
            Random diceWas = Dice;
            Func<DateTime> todayWas = Today;
            Func<int> willingWas = Willing;
            string root = Path.Combine(folder, "own-set");
            List<string> wrong = new List<string>();
            try
            {
                Directory.CreateDirectory(root);
                Folder = delegate { return root; };
                SenpaiSet = "title\tSTAND-IN SET\nnote\tYours, strongest first:\nitem\tAlpha\nitem\tBeta\nitem\tGamma\nitem\tDelta\nitem\tEpsilon\nitem\tZeta\n"
                    + "near\tAlpha\tBeta\t0.8\nnear\tBeta\tGamma\t0.5\nnear\tDelta\tEpsilon\t0.6\nlean\tLeaner\tAlpha\t50\nlean\tLeaner\tBeta\t50\nlean\tLeaner\tGamma\t50\n";
                Brain.SenpaiOn = false;
                Brain.OnAir = false;
                if (Shown || Note("Leaner").Length > 0) wrong.Add("it showed on the plain side");
                Brain.SenpaiOn = true;
                Dice = new Random(7);
                List<KeyValuePair<string, double>> first = Hers("Leaner");
                bool leaned = first.Count == Start && first.TrueForAll(one => one.Key == "Alpha" || one.Key == "Beta" || one.Key == "Gamma");
                List<KeyValuePair<string, double>> again = Hers("Leaner");
                bool kept = again.Count == first.Count && again.TrueForAll(one => first.Exists(f => f.Key == one.Key));
                // Talk of Delta pulls Epsilon past the mark; never every one of them joins.
                for (int i = 0; i < 16; i++) Heard("I really like delta, you know", "Leaner");
                List<KeyValuePair<string, double>> grown = Hers("Leaner");
                bool joined = grown.Exists(one => one.Key == "Delta") && grown.Exists(one => one.Key == "Epsilon") && grown.Count < 6;
                for (int i = 0; i < 200; i++) Heard("alpha beta gamma delta epsilon zeta", "Leaner");
                bool neverAll = Hers("Leaner").Count < 6;
                Remove("Leaner", "Epsilon");
                for (int i = 0; i < 20; i++) Heard("epsilon", "Leaner");
                bool stayedOut = !Hers("Leaner").Exists(one => one.Key == "Epsilon");
                Set("Leaner", "gamma", 100);
                bool setRight = Hers("Leaner").Exists(one => one.Key == "Gamma" && one.Value == Most);
                File.AppendAllText(Kept, "Leaner|Zeta 70%|8|hand\n");
                bool repaired = Hers("Leaner").Exists(one => one.Key == "Zeta" && one.Value == 70);
                if (!setRight || !repaired) wrong.Add("set by hand to 100 " + setRight + ", one typed with a % read as that one at that % " + repaired);
                Add("Leaner", "Something of theirs");
                bool added = Hers("Leaner").Exists(one => one.Key == "Something of theirs");
                string said = Note("Leaner");
                List<KeyValuePair<string, double>> order = Hers("Leaner");
                bool strongestFirst = said.StartsWith("\nYours, strongest first: " + order[0].Key, StringComparison.Ordinal);
                // Rolled again by hand: the one added stays, the one taken out stays out, fresh ones land at any level.
                bool rerolled = true, high = false, low = false;
                for (int i = 0; i < 60; i++)
                {
                    Reroll("Leaner", null);
                    List<KeyValuePair<string, double>> now = Hers("Leaner");
                    if (!now.Exists(one => one.Key == "Something of theirs") || now.Exists(one => one.Key == "Epsilon") || now.Exists(one => one.Value < StartLevel || one.Value > Most)) rerolled = false;
                    foreach (KeyValuePair<string, double> one in now) { if (one.Key != "Something of theirs" && one.Value >= 60) high = true; if (one.Value < 20) low = true; }
                }
                // What she's into turns an act around while she's willing; capped at 100; counted for the week; theirs from
                // their words and acts; an opposite of one of hers stays out of a pull.
                DateTime day = new DateTime(2026, 11, 27);
                Today = delegate { return day; };
                SenpaiSet += "tier\t30\tleans\ntier\t80\tlives it\ntier\t100\tall in\nbegs\tASKS\nfits\tClingy\n";
                string tiered = Note("Turner", "Clingy");
                SenpaiSet += "turns\tAlpha\tthrown\t6\nopposite\tAlpha\tZeta\nyours\tYOURS\ntheirs\tBeta\tbeta me|more beta\ndoes\tthrown\tGamma\n";
                Add("Turner", "Alpha");
                for (int i = 0; i < 200; i++) Heard("alpha", "Turner");
                double alpha = Hers("Turner").Find(one => one.Key == "Alpha").Value;
                Willing = delegate { return 10; };
                string why;
                // Only what is done or named grows: a line naming none moves nothing; an act grows the ones it belongs to and
                // those near them; all in needs willing 8 and one at the top, whatever her mood.
                string levelsBefore = File.ReadAllText(Kept);
                Heard("nothing of it here", "Turner");
                bool stillAll = File.ReadAllText(Kept) == levelsBefore;
                SenpaiSet += "near\tAlpha\tEpsilon\t0.5\n";
                Row nearBefore;
                double epsilonBefore = Read("Turner").TryGetValue("Epsilon", out nearBefore) ? nearBefore.Level : 0;
                int warm = Turned("thrown", -2, "Turner", true, out why);
                Row nearAfter;
                bool pulledNear = Read("Turner").TryGetValue("Epsilon", out nearAfter) && nearAfter.Level > epsilonBefore;
                Willing = delegate { return 8; };
                bool allInAnyMood = AllIn("Turner", "Clingy") && !AllIn("Turner", "Sleepy");
                Willing = delegate { return 7; };
                bool notAllInBelow = !AllIn("Turner", "Clingy");
                if (!stillAll || !pulledNear || !allInAnyMood || !notAllInBelow)
                    wrong.Add("a line naming none left all as they were " + stillAll + ", an act pulled one near " + pulledNear + " (" + epsilonBefore + "), all in at willing 8 in a mood that fits " + allInAnyMood + ", not at 7 " + notAllInBelow);
                Willing = delegate { return 10; };
                Willing = delegate { return 1; };
                string cold;
                int sore = Turned("thrown", -2, "Turner", true, out cold);
                bool turnedRight = alpha == Most && warm >= 3 && why != null && why.StartsWith("Alpha 100%", StringComparison.Ordinal) && sore == -2 && cold == null;
                int counted = Interactions("Turner", "Alpha");
                day = day.AddDays(Week);
                bool aged = Interactions("Turner", "Alpha") == 0;
                for (int i = 0; i < 300; i++) Heard("zeta zeta", "Turner");
                bool opposed = !Hers("Turner").Exists(one => one.Key == "Zeta");
                Heard("beta me please", "Turner");
                Heard("more beta", "Turner");
                Heard("beta me", "Turner");
                TheyDid("thrown");
                List<KeyValuePair<string, double>> yoursNow = Hers(Yours);
                Willing = delegate { return 9; };
                string allIn = Note("Turner", "Clingy"), calm = Note("Turner", "Sleepy");
                Willing = delegate { return 4; };
                string cool = Note("Turner", "Clingy");
                // Asking for one she is all in on: only at the top mark, willing 8 or more, in a mood that fits, 25 minutes to
                // 2 hours apart.
                SenpaiSet += "plead\tAlpha\tASK FOR ALPHA\n";
                Func<DateTime> clockWas = BegClock;
                DateTime when = new DateTime(2026, 11, 27, 12, 0, 0);
                BegClock = delegate { return when; };
                Random diceBeg = Dice;
                Dice = new Random(1);
                begDue = DateTime.MinValue;
                Willing = delegate { return 9; };
                string begged = null;
                int waited = -1;
                for (int i = 0; i < 40 && begged == null; i++) { begged = Beg("Turner", "Clingy"); if (begged == null) { when = when.AddMinutes(5); waited += 5; } }
                waited = Math.Max(0, waited + 1);
                string soon = null;
                for (int i = 0; i < BegLeast - 1 && soon == null; i++) { when = when.AddMinutes(1); soon = Beg("Turner", "Clingy"); }
                when = when.AddMinutes(BegMost + 1);
                Willing = delegate { return 5; };
                string unwilling = Beg("Turner", "Clingy");
                Willing = delegate { return 9; };
                string wrongMood = Beg("Turner", "Sleepy");
                string due = Beg("Turner", "Clingy");
                bool beggedRight = begged == "ASK FOR ALPHA" && waited >= BegLeast && waited <= BegMost + 5 && soon == null && unwilling == null && wrongMood == null && due == "ASK FOR ALPHA";
                BegClock = clockWas;
                Dice = diceBeg;
                if (!beggedRight) wrong.Add("asking for one she is all in on: " + begged + " after " + waited + " minutes, again too soon " + soon + ", not willing " + unwilling + ", wrong mood " + wrongMood + ", due again " + due);
                // Unused for a week, it falls once a day she runs and not twice the same day.
                day = day.AddDays(Week);
                double before = Hers(Yours).Find(one => one.Key == "Beta").Value;
                Fall();
                Fall();
                double after = Hers(Yours).Find(one => one.Key == "Beta").Value;
                bool fell = Math.Abs(before - Math.Max(StartLevel, after + Most / 21)) < 0.02 && after < before;
                day = day.AddDays(-Week);
                int allAt = allIn.IndexOf(": all in.", StringComparison.Ordinal);
                string allGroup = allAt > 0 ? allIn.Substring(0, allAt) : "";
                bool tiersRight = allGroup.Substring(allGroup.LastIndexOf('.') + 1).Contains("Alpha") && allIn.EndsWith(" ASKS", StringComparison.Ordinal) && !calm.Contains("ASKS") && !cool.Contains("ASKS") && tiered != null;
                bool theirsRight = tiersRight && fell && YoursTitle == "YOURS" && yoursNow.Exists(one => one.Key == "Beta") && Interactions(Yours, "Beta") == 3 && Interactions(Yours, "Gamma") == 1;
                if (!turnedRight || counted < 200 || !aged || !opposed || !theirsRight)
                    wrong.Add("capped at " + alpha + ", turned " + warm + " (" + why + ") willing and " + sore + " not, counted " + counted + ", let go after a week " + aged + ", opposite kept out " + opposed + ", tiers, theirs and their fall " + theirsRight + " (" + allIn.Trim() + ")");
                if (!leaned || !kept || !joined || !neverAll || !stayedOut || !added || !strongestFirst || !rerolled || !high || !low)
                    wrong.Add("leaned " + leaned + ", kept " + kept + ", a neighbour joined " + joined + ", never all " + neverAll + ", taken out stays out " + stayedOut + ", added " + added + ", note strongest first " + strongestFirst + " (" + said.Trim() + "), rerolled keeping hand and out " + rerolled + ", landed high " + high + " and low " + low);

                // The chain: a role at a leaned depth, its near ones, fixed once rolled; an untouched set re-rolled
                // once; acts worked out from hers, and none for an act hers don't cover.
                SenpaiSet = "title\tSTAND-IN SET\nitem\tAlpha\nitem\tBeta\nitem\tGamma\nitem\tDelta\nrole\tAlpha\nrole\tDelta\nnear\tAlpha\tBeta\t0.8\nnear\tAlpha\tGamma\t0.5\nlean\tChainer\tAlpha\t50\ndepth\tChainer\t20\nlean\tOldie\tDelta\t50\nlikes\tAlpha\tpatted\t3\nlikes\tBeta\tpatted\t-1\npulls\tAlpha\tstand-in thing\t3\n";
                Dice = new Random(11);
                List<KeyValuePair<string, double>> chained = Hers("Chainer");
                double alphaAt = chained.Exists(one => one.Key == "Alpha") ? chained.Find(one => one.Key == "Alpha").Value : 0, betaAt = chained.Exists(one => one.Key == "Beta") ? chained.Find(one => one.Key == "Beta").Value : 0;
                bool roleFirst = chained.Count >= 2 && chained[0].Key == "Alpha" && alphaAt >= 25 && betaAt >= 10;
                bool fixedOnce = string.Join("|", Hers("Chainer").ConvertAll(one => one.Key + one.Value).ToArray()) == string.Join("|", chained.ConvertAll(one => one.Key + one.Value).ToArray());
                int liked, nothing;
                bool derived = Derived("Chainer", "patted", out liked) && liked == (int)Math.Max(-5, Math.Min(5, Math.Round(3 * alphaAt / Most - betaAt / Most))) && !Derived("Chainer", "wash", out nothing);
                Write("Oldie", new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase) { { "Gamma", new Row { Name = "Gamma", Level = StartLevel, In = true } } });
                List<KeyValuePair<string, double>> rolledOld = Hers("Oldie");
                bool reRolled = rolledOld.Exists(one => one.Key == "Delta" || one.Key == "Alpha") && rolledOld[0].Value >= 5;
                Write("Oldie", new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase) { { "Gamma", new Row { Name = "Gamma", Level = StartLevel, In = true } } });
                bool onlyOnce = Hers("Oldie").Count == 1;
                // Step 6: what her set pulls in is hers to pick for a line.
                bool pulledIn = IntoPick("Chainer") == "stand-in thing";
                if (!roleFirst || !fixedOnce || !derived || !reRolled || !onlyOnce || !pulledIn)
                    wrong.Add("the chain: role first at depth " + roleFirst + " (" + string.Join(", ", chained.ConvertAll(one => one.Key + " " + one.Value).ToArray()) + "), fixed once rolled " + fixedOnce + ", an act worked out " + derived + " (" + liked + "), an untouched set re-rolled " + reRolled + " and only once " + onlyOnce + ", pulled in " + pulledIn);
            }
            finally { SenpaiSet = setWas; Brain.SenpaiOn = sideWas; Brain.OnAir = airWas; Folder = folderWas; Dice = diceWas; Today = todayWas; Willing = willingWas; }
            if (wrong.Count > 0) throw new Exception("Her own set went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS her other side's own set with stand-in data: the chain rolls a role at a leaned depth and its near ones, fixed once rolled, an untouched set re-rolled once, acts worked out from hers; nothing of it on the plain side; three to start, leaning by personality and kept; a named one grows and pulls its neighbour in past the mark; never all of them; one taken out stays out; one added is hers; her note lists hers strongest first; a reroll by hand keeps the added and the taken out, and lands fresh ones anywhere from low to high; one at 100 turns a throw to liked while she's willing and not when she isn't, stops at 100, is counted for the week and let go after it; an opposite stays out; theirs come from their words and acts; unused for a week, one falls once a day she runs; her note says how she is with each past its mark, and asks outright only at the top one, willing and in a mood that fits; left quiet she asks for one she is all in on 25 minutes to 2 hours apart, never unwilling or in a mood that doesn't fit; only what is done or named grows, an act pulling up the ones near it; all in at willing 8 in a mood that fits");
        }
#endif
    }
}
