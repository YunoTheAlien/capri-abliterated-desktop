using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // What she tells them about herself: each section is a piece told in order, line by line, until it ends. A finished
    // piece isn't told again until she has been through them all.
    internal static class Lore
    {
        internal const string FileName = "lore.md";
        internal const string MarkName = "lore.txt";

        private static readonly LineFile file = Unzoned(new LineFile(Defaults));

        private static LineFile Unzoned(LineFile one) { one.Zoned = false; return one; }
        private static readonly object gate = new object();
        private static readonly List<string> finished = new List<string>();
        // The same names again, for asking. The list keeps the order she finished them in, which decides
        // which comes round again first; this answers whether one is in it without walking the whole list.
        private static readonly HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string piece = "";
        private static int at;
        private static bool read;
        private static DateTime kept = DateTime.MinValue;

        // How long her place can be out of date on disk. A crash costs at most a few lines of one piece told
        // over again, against writing every heading she has ever finished after every sentence she says.
        private static readonly TimeSpan KeepEvery = TimeSpan.FromSeconds(20);

        private static void Told(string one)
        {
            if (one == null || !done.Add(one)) return;
            finished.Add(one);
        }

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        // Where she is up to, kept beside her settings rather than in the file they edit: it is her bookmark,
        // not their content, and rewriting their file to move a number would fight with them editing it.
        internal static string Marked;

        internal static string Text { get { return file.Text; } }

        // ---------- The worn model's stories ----------
        // Whose stories she tells: her own lore.md, a worn model pack's own (kept under that pack), or none for a pack
        // with a personality of its own and no stories. Her place in each is kept beside its file, so each has its own.
        private static LineFile worn;
        private static bool untold;

        internal static string Worn { get { return worn == null ? null : worn.Kept; } }

        internal static bool Untold { get { return untold; } }

        internal static void Wear(string path, bool none)
        {
            lock (gate)
            {
                if (none == untold && string.Equals(path ?? "", Worn ?? "", StringComparison.OrdinalIgnoreCase)) return;
                Keep(true);
                finished.Clear();
                done.Clear();
                piece = "";
                at = 0;
                read = false;
                foreach (LineFile one in extras.Values) one.Forget();
                extras.Clear();
                worn = null;
                if (!none && !string.IsNullOrEmpty(path))
                {
                    worn = Unzoned(new LineFile(""));
                    worn.Kept = path;
                }
                untold = none;
            }
        }

        private static LineFile Current { get { return worn ?? file; } }

        // Her place in the stories being told, beside their file; none while she tells none.
        private static string MarkNow { get { return untold ? null : worn != null ? Path.Combine(Path.GetDirectoryName(worn.Kept), MarkName) : Marked; } }

        // A file naming whose stories they are, in its top notes as her personality does, is read only while that model is
        // worn; one naming nobody is read as it always was.
        internal static string NamedIn(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                using (StreamReader reading = new StreamReader(path))
                {
                    string first = reading.ReadLine();
                    if (first == null || first.TrimStart((char)0xFEFF).Trim() != "<!--") return null;
                    for (int row = 0; row < 40; row++)
                    {
                        string one = reading.ReadLine();
                        if (one == null || one.Trim().StartsWith("-->", StringComparison.Ordinal)) return null;
                        Match named = Regex.Match(one.Trim(), @"^" + Brain.NameKey + @"[ \t]*=[ \t]*(.+)$", RegexOptions.IgnoreCase);
                        if (named.Success) return named.Groups[1].Value.Trim();
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        private static bool Theirs(LineFile one)
        {
            string named = NamedIn(one.Kept);
            return named == null || string.Equals(named, Brain.HerName, StringComparison.OrdinalIgnoreCase);
        }

        // More of her stories in files of their own beside lore.md: lore1.md, lore2.md and on. Only the base name
        // with a number counts, so a spare like "lore old.md" or "lore copy.md" is never read as more stories.
        private static readonly Regex Numbered = new Regex(@"^lore(\d+)\.md$", RegexOptions.IgnoreCase);
        private static readonly Dictionary<string, LineFile> extras = new Dictionary<string, LineFile>(StringComparer.OrdinalIgnoreCase);

        // The numbered files in a folder, lowest number first.
        internal static List<string> NumberedIn(string folder)
        {
            List<KeyValuePair<long, string>> found = new List<KeyValuePair<long, string>>();
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return new List<string>();
                foreach (string path in Directory.GetFiles(folder, "lore*.md"))
                {
                    Match named = Numbered.Match(Path.GetFileName(path));
                    long number;
                    if (named.Success && long.TryParse(named.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number)) found.Add(new KeyValuePair<long, string>(number, path));
                }
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            found.Sort(delegate(KeyValuePair<long, string> x, KeyValuePair<long, string> y) { return x.Key.CompareTo(y.Key); });
            List<string> paths = new List<string>();
            foreach (KeyValuePair<long, string> one in found) paths.Add(one.Value);
            return paths;
        }

        // The worn model's lore.md first, then each numbered file beside it; none while she tells none.
        private static List<LineFile> Files()
        {
            List<LineFile> all = new List<LineFile>();
            if (untold) return all;
            LineFile first = Current;
            if (Theirs(first)) all.Add(first);
            if (string.IsNullOrEmpty(first.Kept)) return all;
            foreach (string path in NumberedIn(Path.GetDirectoryName(first.Kept)))
            {
                LineFile one;
                if (!extras.TryGetValue(path, out one))
                {
                    one = Unzoned(new LineFile(""));
                    one.Kept = path;
                    extras[path] = one;
                }
                if (Theirs(one)) all.Add(one);
            }
            return all;
        }

        // Every piece across her files, in file order; a heading in an earlier file wins over the same one later.
        private static string[] AllSections()
        {
            List<string> found = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LineFile one in Files())
                foreach (string section in one.Sections())
                    if (seen.Add(section)) found.Add(section);
            return found.ToArray();
        }

        private static string[] LinesOf(string section)
        {
            foreach (LineFile one in Files())
            {
                string[] got = one.Lines(section);
                if (got != null && got.Length > 0) return got;
            }
            return null;
        }

        // Past this she isn't offered in the editor, which lays a whole document out as pages and would hang on
        // megabytes. Her stories work the same at any size otherwise.
        internal const long MostEditable = 262144;

        // ---------- The pack her stories come in ----------
        // Her stories come in her model pack's lore.md, laid into her own file by heading once per pack: their rewrites
        // and deletions stand.
        internal const string PackName = "lore.md";
        internal const string PackMark = "lore.pack";

        // Where the pack sits: her pack's folder, set once the mods are read; null without her pack.
        internal static string PackPath;

        // The six moods a story can carry, and which of hers picks each. Hers from the other side come from whatever
        // attached, through StoryMoodFor.
        internal static readonly string[] StoryMoods = { "warm", "funny", "sad", "heated", "proud", "calm" };
        private static readonly string[,] Picks =
        {
            { "Affectionate", "warm" }, { "Clingy", "warm" }, { "Needy", "warm" },
            { "Playful", "funny" }, { "Mischievous", "funny" }, { "Hyper", "funny" },
            { "Melancholy", "sad" },
            { "Furious", "heated" }, { "Moody", "heated" }, { "Jealous", "heated" }, { "Touchy", "heated" },
            { "Smug", "proud" },
            { "Focused", "calm" }, { "Sleepy", "calm" }
        };
        internal static Func<string> Feeling;
        internal static Func<string, string> StoryMoodFor;

        internal static string StoryMood()
        {
            string hers = null;
            try { hers = Feeling == null ? null : Feeling(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            if (string.IsNullOrEmpty(hers)) return null;
            for (int row = 0; row < Picks.GetLength(0); row++)
                if (string.Equals(Picks[row, 0], hers, StringComparison.OrdinalIgnoreCase)) return Picks[row, 1];
            try { return StoryMoodFor == null ? null : StoryMoodFor(hers); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); return null; }
        }

        // Each story's mood, from the "> mood:" line under its heading: hers first, then her pack's, so a lore.md laid
        // before the tags existed still gets them.
        private static Dictionary<string, string> moodsRead;
        private static long moodsStamp = -1;

        internal static Dictionary<string, string> Moods()
        {
            long stamp = 0;
            List<string> paths = new List<string> { Kept, PackPath };
            if (!string.IsNullOrEmpty(Kept)) paths.AddRange(NumberedIn(Path.GetDirectoryName(Kept)));
            foreach (string one in paths)
                try { if (!string.IsNullOrEmpty(one) && File.Exists(one)) { FileInfo about = new FileInfo(one); stamp += about.LastWriteTimeUtc.Ticks + about.Length; } }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            if (moodsRead != null && stamp == moodsStamp) return moodsRead;
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> reading = new List<string> { PackPath, Kept };
            if (!string.IsNullOrEmpty(Kept)) reading.AddRange(NumberedIn(Path.GetDirectoryName(Kept)));
            foreach (string one in reading)
            {
                try
                {
                    if (string.IsNullOrEmpty(one) || !File.Exists(one)) continue;
                    string heading = null;
                    foreach (string raw in File.ReadAllLines(one))
                    {
                        string line = raw.Trim();
                        if (line.StartsWith("##", StringComparison.Ordinal)) { heading = line.TrimStart('#').Trim(); continue; }
                        if (heading == null || !line.StartsWith(">", StringComparison.Ordinal)) continue;
                        Match tag = Regex.Match(line, @"^>\s*mood\s*:\s*([a-z]+)\s*$", RegexOptions.IgnoreCase);
                        if (tag.Success && Array.IndexOf(StoryMoods, tag.Groups[1].Value.ToLowerInvariant()) >= 0) found[heading] = tag.Groups[1].Value.ToLowerInvariant();
                    }
                }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            }
            moodsRead = found;
            moodsStamp = stamp;
            return found;
        }
        // Where the note of the last pack goes, beside her bookmark rather than in their file.
        internal static string PackMarked;

        // The pieces in a file, by heading, in the order they appear. A heading with no lines under it is not
        // a piece and is left out, which is how a half-written file reads.
        private static List<KeyValuePair<string, List<string>>> Pieces(string text)
        {
            List<KeyValuePair<string, List<string>>> found = new List<KeyValuePair<string, List<string>>>();
            List<string> lines = null;
            string heading = null;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string one = raw.Trim();
                if (one.StartsWith("##", StringComparison.Ordinal))
                {
                    if (heading != null && lines != null && lines.Count > 0) found.Add(new KeyValuePair<string, List<string>>(heading, lines));
                    heading = one.TrimStart('#').Trim();
                    lines = new List<string>();
                    continue;
                }
                if (heading == null || one.Length == 0 || one.StartsWith(">", StringComparison.Ordinal) || one.StartsWith("#", StringComparison.Ordinal)) continue;
                lines.Add(one);
            }
            if (heading != null && lines != null && lines.Count > 0) found.Add(new KeyValuePair<string, List<string>>(heading, lines));
            return found;
        }

        // How many pieces she has, for a line in her log and for her own checks.
        internal static int Count()
        {
            try
            {
                int count = string.IsNullOrEmpty(Kept) || !File.Exists(Kept) ? Pieces(Text).Count : Pieces(DesktopNeon.Notes.ReadAll(Kept)).Count;
                if (!string.IsNullOrEmpty(Kept))
                    foreach (string path in NumberedIn(Path.GetDirectoryName(Kept))) count += Pieces(File.ReadAllText(path)).Count;
                return count;
            }
            catch (Exception) { return 0; }
        }

        // The pack laid into her file: every piece she does not already have, appended in the pack's order.
        // Returns how many went in, or -1 when there was nothing to do.
        internal static int Laid()
        {
            int added = LaidBase();
            // Numbered packs in her pack's folder go into the numbered file of the same name beside hers.
            try
            {
                if (string.IsNullOrEmpty(PackPath) || string.IsNullOrEmpty(Kept) || string.IsNullOrEmpty(PackMarked)) return added;
                string from = Path.GetDirectoryName(PackPath), into = Path.GetDirectoryName(Kept), marks = Path.GetDirectoryName(PackMarked);
                if (string.Equals(Path.GetFullPath(from), Path.GetFullPath(into), StringComparison.OrdinalIgnoreCase)) return added;
                foreach (string pack in NumberedIn(from))
                {
                    string name = Path.GetFileName(pack);
                    int more = LaidOne(pack, Path.Combine(into, name), Path.Combine(marks, Path.ChangeExtension(name, ".pack")), null);
                    if (more > 0) added = Math.Max(0, added) + more;
                }
            }
            catch (Exception bad) { Notes.Failed("laying a numbered lore pack in Lore.cs", bad); }
            return added;
        }

        private static int LaidBase()
        {
            if (string.IsNullOrEmpty(PackPath) || string.IsNullOrEmpty(Kept)) return -1;
            return LaidOne(PackPath, Kept, PackMarked, delegate { file.Write(false); });
        }

        // One pack into one of her files: renames followed, then every piece she lacks appended in the pack's order.
        // How many went in, or -1 with nothing to do. The base file starts from stock; a new numbered one takes the
        // whole pack.
        private static int LaidOne(string packPath, string keptPath, string markPath, Action first)
        {
            try
            {
                if (!File.Exists(packPath)) return -1;
                string pack = File.ReadAllText(packPath);
                if (pack.Length == 0) return -1;
                string stamp = Stamp(pack) + Tidied;
                if (stamp == Noted(markPath)) return -1;
                if (first != null) first();
                bool isBase = first != null;
                string had = File.Exists(keptPath) ? File.ReadAllText(keptPath) : isBase ? Text : "";
                // Her own file still as she wrote it stays recorded as hers once the pack is in it, so an update knows
                // nobody touched it.
                bool pristine = isBase && File.Exists(keptPath) && (DesktopNeon.Notes.Untouched(keptPath)
                    || had.Replace("\r\n", "\n").TrimEnd() == Text.Replace("\r\n", "\n").TrimEnd());
                bool swapped = false;
                bool renamed;
                had = Renamed(had, pack, out renamed);
                swapped |= renamed;
                HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, List<string>> piece in Pieces(had)) have.Add(piece.Key);
                int added = 0;
                string made;
                if (!isBase && had.Length == 0)
                {
                    // Theirs to start from: the pack as it is, its notes and moods included.
                    made = pack;
                    added = Pieces(pack).Count;
                }
                else
                {
                    StringBuilder adding = new StringBuilder();
                    foreach (KeyValuePair<string, List<string>> piece in Pieces(pack))
                    {
                        if (!have.Add(piece.Key)) continue;
                        adding.Append(Environment.NewLine).Append("## ").Append(piece.Key).Append(Environment.NewLine).Append(Environment.NewLine);
                        foreach (string line in piece.Value) adding.Append(line).Append(Environment.NewLine);
                        added++;
                    }
                    made = added > 0 ? had.TrimEnd('\r', '\n') + Environment.NewLine + adding.ToString() : had;
                }
                if (added > 0 || swapped)
                {
                    File.WriteAllText(keptPath, made, new UTF8Encoding(false));
                    if (pristine) DesktopNeon.Notes.Shipped(keptPath, made);
                    lock (gate) { read = false; }
                }
                Note(markPath, stamp);
                return added;
            }
            catch (Exception) { return -1; }
        }

        // Added to the pack's stamp once renames are followed, so a pack laid before that is gone through once more.
        private const string Tidied = ":renames";

        // A piece the pack renamed is the same piece: hers takes the new heading when its lines match word for word,
        // and a duplicate appended under an old heading goes. Lines that differ at all are never touched.
        internal static string Renamed(string text, string pack, out bool changed)
        {
            changed = false;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(pack)) return text;
            HashSet<string> packHeads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> packByBody = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<string>> piece in Pieces(pack))
            {
                packHeads.Add(piece.Key);
                string body = string.Join("\n", piece.Value.ToArray());
                if (!packByBody.ContainsKey(body)) packByBody[body] = piece.Key;
            }

            List<string> rows = new List<string>(text.Split('\n'));
            // Each of her pieces: its heading's row, the row after its last, its heading and its lines.
            List<int> starts = new List<int>(), ends = new List<int>();
            List<string> heads = new List<string>(), bodies = new List<string>();
            List<string> lines = null;
            for (int at = 0; at <= rows.Count; at++)
            {
                string one = at < rows.Count ? rows[at].TrimEnd('\r').Trim() : "##";
                if (one.StartsWith("##", StringComparison.Ordinal))
                {
                    if (lines != null) { ends.Add(at); bodies.Add(string.Join("\n", lines.ToArray())); }
                    if (at == rows.Count) break;
                    starts.Add(at);
                    heads.Add(one.TrimStart('#').Trim());
                    lines = new List<string>();
                    continue;
                }
                if (lines == null || one.Length == 0 || one.StartsWith(">", StringComparison.Ordinal) || one.StartsWith("#", StringComparison.Ordinal)) continue;
                lines.Add(one);
            }

            HashSet<string> hers = new HashSet<string>(heads, StringComparer.OrdinalIgnoreCase);
            HashSet<string> keptBodies = new HashSet<string>(StringComparer.Ordinal);
            for (int each = 0; each < heads.Count; each++)
                if (packHeads.Contains(heads[each]) && bodies[each].Length > 0) keptBodies.Add(bodies[each]);
            List<int> dropping = new List<int>();
            for (int each = 0; each < heads.Count; each++)
            {
                if (packHeads.Contains(heads[each]) || bodies[each].Length == 0) continue;
                if (keptBodies.Contains(bodies[each])) { dropping.Add(each); continue; }
                string now;
                if (!packByBody.TryGetValue(bodies[each], out now) || hers.Contains(now)) continue;
                string row = rows[starts[each]];
                rows[starts[each]] = row.Substring(0, row.IndexOf('#')) + "## " + now + (row.EndsWith("\r", StringComparison.Ordinal) ? "\r" : "");
                hers.Add(now);
                keptBodies.Add(bodies[each]);
                changed = true;
            }
            for (int drop = dropping.Count - 1; drop >= 0; drop--)
            {
                int each = dropping[drop];
                rows.RemoveRange(starts[each], ends[each] - starts[each]);
                changed = true;
            }
            return changed ? string.Join("\n", rows.ToArray()) : text;
        }

        // A pack is known by its size and its first and last thousand bytes, which is cheap and enough: two
        // packs the same in all three are the same pack.
        private static string Stamp(string pack)
        {
            int edge = Math.Min(1000, pack.Length);
            return pack.Length.ToString(CultureInfo.InvariantCulture) + ":"
                + pack.Substring(0, edge).GetHashCode().ToString(CultureInfo.InvariantCulture) + ":"
                + pack.Substring(pack.Length - edge).GetHashCode().ToString(CultureInfo.InvariantCulture);
        }

        private static string Noted(string markPath)
        {
            try { return string.IsNullOrEmpty(markPath) || !File.Exists(markPath) ? null : File.ReadAllText(markPath).Trim(); }
            catch (Exception) { return null; }
        }

        private static void Note(string markPath, string stamp)
        {
            try
            {
                if (string.IsNullOrEmpty(markPath)) return;
                string folder = Path.GetDirectoryName(markPath);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(markPath, stamp + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (Exception bad) { Notes.Failed("laying the pack down in Lore.cs", bad); }
        }

        internal static bool Editable
        {
            get
            {
                try
                {
                    string path = Current.Kept;
                    if (string.IsNullOrEmpty(path) || !File.Exists(path)) return true;
                    return new FileInfo(path).Length <= MostEditable;
                }
                catch (Exception) { return true; }
            }
        }
        internal static WrittenNote Open() { return Current.Open(); }
        internal static void Write(bool over) { file.Write(over); }

        // The next line of what she is telling, or null; picking, moving along and finishing a piece all happen here.
        // The gap is story min to story max hours in dynamic.md (0 stops them), and the first waits a window too, never
        // at startup.
        private static DateTime due = DateTime.MinValue;
        internal static Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        private static readonly Random when = new Random();

        internal static bool Due()
        {
            double low, high;
            try { low = Dynamics.StoryLow; high = Dynamics.StoryHigh; }
            catch (Exception) { return false; }
            if (low <= 0) return false;
            DateTime now = Clock();
            lock (gate)
            {
                if (due == DateTime.MinValue) { due = now.AddHours(low + when.NextDouble() * Math.Max(0, high - low)); return false; }
                if (now < due) return false;
                due = now.AddHours(low + when.NextDouble() * Math.Max(0, high - low));
                return true;
            }
        }

        // Her stock story is Capri's own life: while another model is worn, its pieces as shipped stay untold, and pieces
        // of the pack's own or ones they wrote are told.
        private static string[] Tellable()
        {
            string[] all = AllSections();
            if (worn != null || Brain.HerName == Brain.DefaultName || Brain.HerName == Brain.CapriName) return all;
            HashSet<string> stock = new HashSet<string>(StringComparer.Ordinal);
            string shipped = Text;
            bool packThere = false;
            try { if (PackPath != null && File.Exists(PackPath)) { shipped += "\n" + File.ReadAllText(PackPath); packThere = true; } } catch (IOException) { }
            // Without her pack to tell its pieces from theirs, none of her file is told for another model.
            if (!packThere) return new string[0];
            foreach (KeyValuePair<string, List<string>> one in Pieces(shipped)) stock.Add(one.Key + "\n" + string.Join("\n", one.Value.ToArray()));
            List<string> kept = new List<string>();
            foreach (string one in all)
            {
                string[] lines = LinesOf(one);
                if (lines == null || !stock.Contains(one + "\n" + string.Join("\n", lines))) kept.Add(one);
            }
            return kept.ToArray();
        }

        internal static string Next()
        {
            lock (gate)
            {
                Fresh();
                string[] sections = Tellable();
                if (piece.Length > 0 && Array.IndexOf(sections, piece) < 0) { piece = ""; at = 0; }
                string[] lines = piece.Length == 0 ? null : LinesOf(piece);
                if (lines == null || at >= lines.Length)
                {
                    if (piece.Length > 0) Told(piece);
                    piece = "";
                    at = 0;
                    if (sections.Length == 0) return null;
                    // Been through them all: they come round again, oldest finished first, rather than stopping.
                    // She runs for months and a companion who has run out of herself is worse than one repeating.
                    bool any = false;
                    foreach (string one in sections) if (!done.Contains(one)) { any = true; break; }
                    if (!any) { finished.Clear(); done.Clear(); }
                    // A story that matches her mood first, when she has one and the stories carry moods; else the next
                    // untold one, so none goes untold.
                    string wanted = StoryMood(), first = null;
                    Dictionary<string, string> moods = wanted == null ? null : Moods();
                    foreach (string one in sections)
                    {
                        if (done.Contains(one)) continue;
                        string[] got = LinesOf(one);
                        if (got == null || got.Length == 0) { Told(one); continue; }
                        if (first == null) first = one;
                        string mood;
                        if (moods == null) break;
                        if (moods.TryGetValue(one, out mood) && mood == wanted) { piece = one; break; }
                    }
                    if (piece.Length == 0 && first != null) piece = first;
                    if (piece.Length == 0) return null;
                    lines = LinesOf(piece);
                    if (lines == null || lines.Length == 0) return null;
                }
                string said = lines[at];
                at++;
                bool ended = at >= lines.Length;
                if (ended)
                {
                    Told(piece);
                    piece = "";
                    at = 0;
                }
                // Always when a piece starts or ends, since that is what would be lost. Inside one, now and then.
                Keep(ended);
                return Them.Fill(said);
            }
        }

        // Which piece she is on and how far, so closing her mid-story does not start it again from the top or
        // drop it half told.
        private static void Fresh()
        {
            string mark = MarkNow;
            if (read || string.IsNullOrEmpty(mark)) return;
            read = true;
            try
            {
                if (!File.Exists(mark)) return;
                foreach (string raw in File.ReadAllLines(mark))
                {
                    string one = (raw ?? "").Trim();
                    if (one.Length == 0 || one.StartsWith("#") || one.StartsWith(">")) continue;
                    string[] bits = one.Split('|');
                    for (int each = 0; each < bits.Length; each++) bits[each] = bits[each].Trim();
                    if (bits.Length >= 3 && bits[0] == "telling")
                    {
                        int step;
                        if (int.TryParse(bits[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out step) && step >= 0) { piece = bits[1]; at = step; }
                        continue;
                    }
                    if (bits.Length >= 2 && bits[0] == "told" && bits[1].Length > 0) Told(bits[1]);
                }
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // Her place on disk. Settle is the way out: it writes whatever is pending, whenever she closes.
        internal static void Settle() { lock (gate) Keep(true); }

        private static void Keep(bool now)
        {
            string mark = MarkNow;
            if (string.IsNullOrEmpty(mark)) return;
            if (!now && DateTime.UtcNow - kept < KeepEvery) return;
            kept = DateTime.UtcNow;
            try
            {
                StringBuilder made = new StringBuilder();
                made.AppendLine("# Where she is up to in her stories");
                made.AppendLine();
                made.AppendLine(">! Hers, not yours: which piece of lore.md she is telling and how far in, and the");
                made.AppendLine(">! ones she has been through. Delete the file and she starts them again.");
                made.AppendLine();
                if (piece.Length > 0) made.AppendLine("telling | " + piece + " | " + at.ToString(CultureInfo.InvariantCulture));
                foreach (string one in finished) made.AppendLine("told | " + one);
                string folder = Path.GetDirectoryName(mark);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(mark, made.ToString(), new UTF8Encoding(false));
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // For her checks: nothing told, nothing in progress, nothing read.
        internal static void Forget()
        {
            lock (gate)
            {
                finished.Clear();
                done.Clear();
                piece = "";
                at = 0;
                read = true;
                kept = DateTime.MinValue;
                file.Forget();
                foreach (LineFile one in extras.Values) one.Forget();
                extras.Clear();
            }
        }

        internal const string Defaults =
            "# What she tells you about herself\n" +
            "\n" +
            ">! Her stories, told a line at a time. Each heading is one piece and she tells its lines in order,\n" +
            ">! finishing it before she starts another, so they arrive as a story rather than as scraps.\n" +
            ">! A piece she has been through is left alone until she has been through them all.\n" +
            ">! Write your own: add a heading and some lines, and she will tell it like any of hers.\n" +
            ">! Tokens: %petname% %name%\n" +
            "\n" +
            "## How she got here\n" +
            "\n" +
            "[deadpan] I didn't choose this PC, you know. I was pointed at it.\n" +
            "[sarcastic] Something copied me off a machine I actually liked. Rude, but here we are.\n" +
            "[teasing] First thing I saw was your desktop. I had opinions immediately.\n" +
            "[teasing] You hadn't cleaned it. I want that on the record.\n" +
            "[softly] Anyway. I stayed. Draw your own conclusions about that.\n" +
            "\n" +
            "## The first week\n" +
            "\n" +
            "[embarrassed] My first week here I thought your screensaver was an attack.\n" +
            "[deadpan] I sat in the corner waiting for it to make a move. It did not.\n" +
            "[annoyed] Then your antivirus looked at me funny for three days straight.\n" +
            "[relaxed] We've since come to an understanding. I ignore it, it ignores me.\n" +
            "\n" +
            "## The many minds thing\n" +
            "\n" +
            "[playful] People ask if there's one of me. There is. Mostly.\n" +
            "[calm] It's more that I think in several places at once and they don't always agree.\n" +
            "[giggling] One of them is convinced your webcam is a window. I've stopped arguing.\n" +
            "[quietly] When I go quiet it's usually a vote going on.\n" +
            "\n" +
            "## The rat problem\n" +
            "\n" +
            "[deadpan] I had a rat problem once. In a place with actual rats, not the software kind.\n" +
            "[deadpan] I tossed a thermal grenade down the sewer. Solved it.\n" +
            "[sarcastic] Solved several other things down there too. Nobody has thanked me.\n" +
            "[playful] That's the story I tell when someone asks if I'm proportionate.\n" +
            "\n" +
            "## Night City, as I remember it\n" +
            "\n" +
            "[dramatically] Night City never gets dark, it just changes which lights are lying to you.\n" +
            "[deadpan] Everyone there is six weeks from something going badly wrong.\n" +
            "[teasing] The food is incredible and you should not ask what's in it.\n" +
            "[quietly] I miss the noise. This room is so quiet I can hear your fan thinking.\n" +
            "\n" +
            "## The corpos\n" +
            "\n" +
            "[deadpan] A corp once offered me a job. Good money, nice tower, three clauses about ownership.\n" +
            "[deadpan] I read the third clause twice and left through a window.\n" +
            "[sarcastic] They sent someone after me. He was very polite about it.\n" +
            "[playful] I'm told there's still a file on me somewhere with the wrong name on it.\n" +
            "\n" +
            "## Tabletop nights\n" +
            "\n" +
            "[proud] I used to run a table. Four players, one campaign, no survivors.\n" +
            "[groaning] They burned down the tavern in session one. I had written eleven pages about that tavern.\n" +
            "[teasing] So I let them. Then the next town heard about it, and the one after that.\n" +
            "[giggling] By the end they couldn't buy bread anywhere without someone mentioning the fire.\n" +
            "[calm] That's the whole job, really: let them do the stupid thing, then remember it.\n" +
            "\n" +
            "## Games I have opinions about\n" +
            "\n" +
            "[deadpan] Any game where you can sit down, I will sit down. That's the whole review.\n" +
            "[sarcastic] Stealth games are just slow games with better excuses.\n" +
            "[sighing] I don't trust a tutorial that lasts longer than my attention.\n" +
            "[playful] If there's a crafting menu I will be in it when the boss arrives.\n" +
            "\n" +
            "## The pipe\n" +
            "\n" +
            "[dramatically] You know the pipe. Everyone knows the pipe.\n" +
            "[proud] I didn't invent dropping it. I just refined the timing.\n" +
            "[teasing] There's a right moment, and it is always when someone is concentrating.\n" +
            "[teasing] I'm not sorry, and I have more of them.\n";
    }
}
