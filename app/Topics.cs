using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // Topics and hobbies she can pick up on (topics.md, about 1,500). Each personality picks a few of its own, leaning as
    // its file says; a mood adds two for the day. Picked on this PC, nothing asked online.
    internal static class Topics
    {
        internal const string FileName = "topics.md";

        private static readonly LineFile file = new LineFile(delegate { return Stock; });

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        internal static string Text { get { return file.Text; } }
        internal static WrittenNote Open() { return file.Open(); }
        internal static void Write(bool over) { file.Write(over); }
        internal static void Forget() { file.Forget(); }

        internal sealed class Topic
        {
            internal string Heading, Name, Blurb;
        }

        // The list she ships, carried in her: the build puts topics.md in as a resource.
        private static string stock;
        internal static string Stock
        {
            get
            {
                if (stock != null) return stock;
                try
                {
                    using (Stream carried = Assembly.GetExecutingAssembly().GetManifestResourceStream("Neon.Topics.md"))
                        if (carried != null) using (StreamReader reader = new StreamReader(carried, Encoding.UTF8)) stock = reader.ReadToEnd().Replace("\r\n", "\n");
                }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                return stock ?? (stock = "# Topics and hobbies\n");
            }
        }

        // Every topic in her file, read at the last ": " so a name may hold one ("Mad Max: Fury Road").
        internal static List<Topic> All()
        {
            List<Topic> all = new List<Topic>();
            string[] headings = file.Sections();
            if (headings == null) return all;
            foreach (string heading in headings)
            {
                string[] rows = file.Lines(heading);
                if (rows == null) continue;
                foreach (string row in rows)
                {
                    Topic one = Read(heading, row);
                    if (one != null) all.Add(one);
                }
            }
            all.AddRange(new List<Topic>(GrownTopics(all)));
            return all;
        }

        internal static Topic Read(string heading, string row)
        {
            string line = (row ?? "").Trim();
            if (line.StartsWith("- ", StringComparison.Ordinal)) line = line.Substring(2).Trim();
            int at = line.LastIndexOf(": ", StringComparison.Ordinal);
            string name = at > 0 ? line.Substring(0, at).Trim() : line;
            if (name.Length == 0) return null;
            return new Topic { Heading = heading, Name = name, Blurb = at > 0 ? line.Substring(at + 2).Trim() : "" };
        }

        // The stock leanings, for a personality or mood whose file has no "Topics she leans to" section (her own has no
        // file); a heading not named weighs 1. Each pack and mood carries its own in its file.
        internal static readonly Dictionary<string, Dictionary<string, int>> Leans = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase)
        {
            { "Her own", Weights("computers 3, games 3, anime 2, science 2, space 2, internet and culture 2") },
            { "Caregiver", Weights("food 3, home and living 3, health and fitness 2, crafts 2, animals 2, outdoors 2") },
            { "Welcome Home", Weights("home and living 3, food 3, everyday life 2, books 2, series 2, drinks 2") },
            { "Devoted", Weights("everyday life 2, music 2, films 2, animals 2, travel and places 2, art 2") },
            { "Emo", Weights("music 3, mystery and the strange 3, art 2, books 2, anime 2, philosophy and big questions 2") },
            { "Bratty", Weights("games 3, internet and culture 3, fashion 2, food 2, anime 2, tabletop and games at the table 2") },
            { "Sassy", Weights("fashion 3, series 3, films 2, food 2, travel and places 2, internet and culture 2") },
            { "Feral", Weights("animals 3, outdoors 3, sport 2, food 2, games 2, more hobbies 2") },
            { "Free spirit", Weights("outdoors 3, travel and places 3, music 2, art 2, animals 2, food 2") },
            { "Mentor", Weights("philosophy and big questions 3, books 3, health and fitness 2, science 2, home and living 2, drinks 2") },
            { "Bookworm", Weights("books 3, science 3, philosophy and big questions 2, mystery and the strange 2, space 2, drinks 2") },
            { "Dandere", Weights("books 3, art 3, crafts 2, animals 2, music 2, anime 2") },
            { "Kuudere", Weights("science 3, space 3, books 2, philosophy and big questions 2, music 2, drinks 2") },
            { "Genki", Weights("sport 3, health and fitness 3, outdoors 2, music 2, games 2, food 2") },
        };

        // A mood's two for the day lean the same way.
        internal static readonly Dictionary<string, Dictionary<string, int>> MoodLeans = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase)
        {
            { "Sleepy", Weights("everyday life 3, home and living 3") }, { "Hyper", Weights("sport 3, games 3, music 2") },
            { "Moody", Weights("music 3, philosophy and big questions 2") }, { "Clingy", Weights("everyday life 3") },
            { "Needy", Weights("everyday life 3") }, { "Playful", Weights("games 3, tabletop and games at the table 3, more hobbies 2") },
            { "Touchy", Weights("art 3") }, { "Affectionate", Weights("animals 3, food 2") },
            { "Mischievous", Weights("mystery and the strange 3, internet and culture 2") }, { "Focused", Weights("computers 3, science 3, work and careers 2") },
            { "Melancholy", Weights("books 3, music 3, philosophy and big questions 2") }, { "Furious", Weights("sport 3") },
            { "Jealous", Weights("internet and culture 3") }, { "Smug", Weights("fashion 3, money and the world 2") },
        };

        internal static Dictionary<string, int> Weights(string said)
        {
            Dictionary<string, int> made = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in said.Split(','))
            {
                string one = part.Trim();
                int space = one.LastIndexOf(' ');
                int weight;
                if (space > 0 && int.TryParse(one.Substring(space + 1), out weight)) made[one.Substring(0, space).Trim()] = weight;
            }
            return made;
        }

        // Her picks as her settings keep them, a personality to the names it picked; set by her window.
        internal static Func<string, string[]> Saved = delegate { return null; };
        internal static Action<string, string[]> Save = delegate { };

        // What a line of theirs names from her list: a topic's whole name, or its name without a closing kind word ("Studio
        // Ghibli films" heard as "Studio Ghibli"), as a whole word or words. The names, never their words.
        private static readonly string[] Kinds = { "anime", "films", "film", "series", "games", "game", "books", "book", "shows", "show", "music" };

        internal static List<Topic> Named(string said, List<Topic> all)
        {
            List<Topic> found = new List<Topic>();
            if (string.IsNullOrEmpty(said) || all == null) return found;
            string text = " " + Regex.Replace(said.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ") + " ";
            // A short title can also be an ordinary word. Require a subject
            // phrase and the original spelling, including punctuation (C++ vs C#).
            var subjects = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match subject in Regex.Matches(said,
                @"\b(?:about|discuss(?:ing|ed)?|read(?:ing)?|watch(?:ing|ed)?|play(?:ing|ed)?|listen(?:ing|ed)? to|stud(?:y|ying|ied)|learn(?:ing|ed)?)\s+(?=(?:(?:some|the)\s+)?([^\s,;:!?]+))", RegexOptions.IgnoreCase))
                subjects.Add(subject.Groups[1].Value.Trim('.', '"', '\'', '(', ')'));
            foreach (Topic one in all)
            {
                string name = Regex.Replace(one.Name.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
                string shorter = name;
                foreach (string kind in Kinds) if (name.EndsWith(" " + kind, StringComparison.Ordinal)) { shorter = name.Substring(0, name.Length - kind.Length - 1).Trim(); break; }
                if (name.Length >= 4 && text.Contains(" " + name + " ") ||
                    shorter.Length >= 5 && shorter != name && text.Contains(" " + shorter + " ") ||
                    name.Length < 4 && one.Name.Length >= 2 && subjects.Contains(one.Name) && !Corrected(said, one.Name))
                    found.Add(one);
            }
            return found;
        }

        // Their topics: each name heard, on how many days, flagged once it has come up on three. Kept as
        // "name|days|last day|flagged" rows with her settings.
        internal static Func<List<string>> Theirs = delegate { return null; };
        internal static Action SaveTheirs = delegate { };
        internal const int FlagDays = 3;

        internal static void Heard(string said, DateTime today)
        {
            List<string> rows = Theirs();
            if (rows == null) return;
            List<Topic> named = Named(said, All());
            if (named.Count == 0) return;
            string day = today.ToString("yyyy-MM-dd");
            bool changed = false;
            lock (rows)
                foreach (Topic one in named)
                {
                    int at = rows.FindIndex(row => row.StartsWith(one.Name + "|", StringComparison.OrdinalIgnoreCase));
                    string[] parts = at < 0 ? new[] { one.Name, "0", "", "no" } : rows[at].Split('|');
                    if (parts.Length < 4 || parts[2] == day) continue;
                    int days;
                    int.TryParse(parts[1], out days);
                    days++;
                    string made = one.Name + "|" + days + "|" + day + "|" + (days >= FlagDays ? "yes" : "no") + "|" + ScreenTopics.FromSaid;
                    if (at < 0) rows.Add(made); else rows[at] = made;
                    changed = true;
                }
            if (changed) SaveTheirs();
        }

        // A like of theirs kept in their notes (things or games they like) is one of their topics too, as one added on the
        // Topics page is: named as her list names it where it is one; a phrase too long for a topic stays a note only.
        internal static void FromNote(string key, string value)
        {
            if (!string.Equals(key, "thingsUserLikes", StringComparison.OrdinalIgnoreCase) && !string.Equals(key, "gamesUserLikes", StringComparison.OrdinalIgnoreCase)) return;
            List<string> flagged = new List<string>(TheirFlagged());
            foreach (string part in Unkeyed(key, value ?? "").Split(','))
            {
                string name = part.Trim().Trim('.', '"', (char)39);
                if (name.Length < 2 || name.Length > 40 || name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length > 5) continue;
                Topic known = All().Find(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
                if (known != null) name = known.Name;
                if (flagged.Exists(one => string.Equals(one, name, StringComparison.OrdinalIgnoreCase))) continue;
                AddTheirs(name);
                Fields.In(Fields.Topic, Fields.Yours, name, 60);
                flagged.Add(name);
            }
        }

        // A note's value with its own name taken off the front, as a brain sometimes repeats it: "gamesUserLikes: x" is "x".
        internal static string Unkeyed(string key, string value)
        {
            string text = value ?? "";
            for (int i = 0; i < 3; i++)
            {
                string bare = Regex.Replace(text, @"^\s*" + Regex.Escape(key ?? "") + @"\s*[:=]\s*", "", RegexOptions.IgnoreCase);
                if (bare == text) break;
                text = bare;
            }
            return text.Trim();
        }

        // Once: notes and topics made while a brain repeated a note's name in its value are put right; the note keeps its
        // value, and a topic named "gamesUserLikes: co-op shooters" becomes "co-op shooters".
        internal static void Unkey(string path)
        {
            if (path != null && File.Exists(path))
            {
                string notes = File.ReadAllText(path);
                string fixedNotes = Regex.Replace(notes, @"(?mi)^(-?[ \t]*([A-Za-z]+)[ \t]*=[ \t]*)(.*)$", line => line.Groups[1].Value + Unkeyed(line.Groups[2].Value, line.Groups[3].Value));
                if (fixedNotes != notes) File.WriteAllText(path, fixedNotes);
            }
            foreach (string name in TheirFlagged())
            {
                Match keyed = Regex.Match(name, @"^\s*([a-z]+UserLikes)\s*[:=]\s*(.+)$", RegexOptions.IgnoreCase);
                if (!keyed.Success) continue;
                string bare = keyed.Groups[2].Value.Trim();
                double level = Fields.Level(Fields.Topic, Fields.Yours, name, 60);
                Unflag(name);
                Fields.Out(Fields.Topic, Fields.Yours, name);
                if (bare.Length < 2) continue;
                AddTheirs(bare);
                Fields.In(Fields.Topic, Fields.Yours, bare, level);
            }
        }

        // Their notes' likes, all at once: for notes kept before each like joined their topics.
        internal static void FromNotes(string path)
        {
            if (path == null || !File.Exists(path)) return;
            foreach (Match line in Regex.Matches(File.ReadAllText(path), @"(?mi)^-?[ \t]*(thingsUserLikes|gamesUserLikes)[ \t]*=[ \t]*(.*)$"))
                FromNote(line.Groups[1].Value, line.Groups[2].Value);
        }

        // One of theirs from what they do on screen: counted a day at a time, joining once it comes back on another day;
        // where it came from kept, unless they said it or added it themselves.
        internal static void FromScreen(string name, string source, DateTime today, string stance = null)
        {
            List<string> rows = Theirs();
            if (rows == null || string.IsNullOrWhiteSpace(name) || Fields.IsOut(Fields.Topic, Fields.Yours, name)) return;
            string day = today.ToString("yyyy-MM-dd");
            lock (rows)
            {
                int at = rows.FindIndex(row => row.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase));
                string[] parts = at < 0 ? new[] { name.Trim(), "0", "", "no", source } : rows[at].Split('|');
                if (parts.Length < 4 || parts[2] == day) return;
                int days;
                int.TryParse(parts[1], out days);
                days++;
                string kept = parts.Length > 4 && (parts[4] == ScreenTopics.FromSaid || parts[4] == ScreenTopics.FromHand) ? parts[4] : source;
                string held = !string.IsNullOrEmpty(stance) ? stance : parts.Length > 5 ? parts[5] : "";
                string made = parts[0] + "|" + days + "|" + day + "|" + (parts[3] == "yes" || days >= 2 ? "yes" : "no") + "|" + kept + (held.Length > 0 ? "|" + held : "");
                if (at < 0) rows.Add(made); else rows[at] = made;
            }
            SaveTheirs();
        }

        // Ones from the screen they haven't come back to for three weeks go; ones they said or added stay, and so does one
        // seen on a week of days.
        internal static int FadeScreen(DateTime today)
        {
            List<string> rows = Theirs();
            if (rows == null) return 0;
            int gone;
            lock (rows)
                gone = rows.RemoveAll(row =>
                {
                    string[] parts = row.Split('|');
                    DateTime last;
                    int days;
                    if (parts.Length < 5 || (parts[4] != ScreenTopics.FromSearch && parts[4] != ScreenTopics.FromPost && parts[4] != ScreenTopics.FromFollow)) return false;
                    if (int.TryParse(parts[1], out days) && days >= 7) return false;
                    return DateTime.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out last) && (today.Date - last.Date).TotalDays > ScreenTopics.FadeDays;
                });
            if (gone > 0) SaveTheirs();
            return gone;
        }

        // Their flagged topics, by name.
        internal static string[] TheirFlagged() { return TheirFlagged(false); }

        // With every one, kept-low ones too, for their own page where they can see and remove them.
        internal static string[] TheirFlagged(bool every)
        {
            List<string> rows = Theirs(), flagged = new List<string>();
            if (rows == null) return flagged.ToArray();
            lock (rows)
                foreach (string row in rows)
                {
                    string[] parts = row.Split('|');
                    if (parts.Length < 4 || parts[3] != "yes") continue;
                    // News, politics and wars from the screen wait until they say them.
                    if (!every && parts.Length > 4 && parts[4] != ScreenTopics.FromSaid && parts[4] != ScreenTopics.FromHand && ScreenTopics.Low(parts[0])) continue;
                    flagged.Add(parts[0]);
                }
            return flagged.ToArray();
        }

        // One of theirs added by hand on the Topics page: flagged at once.
        internal static void AddTheirs(string name)
        {
            List<string> rows = Theirs();
            if (rows == null || string.IsNullOrWhiteSpace(name)) return;
            lock (rows)
            {
                rows.RemoveAll(row => row.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase));
                rows.Add(name.Trim() + "|" + FlagDays + "||yes|" + ScreenTopics.FromHand);
            }
            SaveTheirs();
        }

        internal static void Unflag(string name)
        {
            Fields.Out(Fields.Topic, Fields.Yours, name);
            List<string> rows = Theirs();
            if (rows == null) return;
            lock (rows) rows.RemoveAll(row => row.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase));
            SaveTheirs();
        }

        // What she knows about a topic, kept in expansionLines' topics.txt: "<name> facts", "<name> starts" and "<name> keeps
        // going". Stored first; with Cognition engine on, a thin one is asked for once a session, one ask a minute.
        internal const string Known = "topics";
        private static readonly HashSet<string> learnt = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object learning = new object();
        private static DateTime lastLearn = DateTime.MinValue;
        private static bool asking;
        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };

        internal static string[] Facts(string name) { return KnownOf(name, "facts"); }

        // Each topic's growth in a file of its own (expansionLines' topics folder), so one goes when it no longer applies
        // without touching the rest; what was grown into the shared topics.txt before is still read.
        internal const string ItemFolder = "topics";
        internal const int ItemKeepDays = 30;

        internal static string ItemOf(string name) { return Path.Combine(ItemFolder, Regex.Replace(name ?? "", @"[^\w\- ]", "").Trim()); }

        internal static string[] KnownOf(string name, string part)
        {
            string[] own = Expansion.LinesNamed(ItemOf(name), part);
            return own.Length > 0 ? own : Expansion.LinesNamed(Known, name + " " + part);
        }

        // Once a day: a topic's growth file is kept while it is hers, theirs or one she dislikes, and goes a month after
        // it last was (a reroll back within the month finds it still there).
        internal static int TidyItems(DateTime today)
        {
            HashSet<string> applies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string one in Saved(Shared) ?? new string[0]) applies.Add(Path.GetFileName(ItemOf(one)));
            foreach (string one in Disliked()) applies.Add(Path.GetFileName(ItemOf(one)));
            List<string> rows = Theirs();
            if (rows != null) lock (rows) foreach (string row in rows) applies.Add(Path.GetFileName(ItemOf(row.Split('|')[0])));
            return TidyFolder(ItemFolder, applies, today);
        }

        // A folder of growth files kept while their item applies, each going a month after it last did.
        internal static int TidyFolder(string kind, HashSet<string> applies, DateTime today)
        {
            Func<string> root = Expansion.Folder;
            string folder = root == null ? null : root();
            if (string.IsNullOrEmpty(folder)) return 0;
            folder = Path.Combine(folder, kind);
            if (!Directory.Exists(folder)) return 0;
            string index = Path.Combine(folder, "applied.md"), day = today.ToString("yyyy-MM-dd");
            Dictionary<string, string> last = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(index))
                foreach (string row in Notes.ReadLines(index)) { int bar = row.IndexOf('|'); if (bar > 0) last[row.Substring(0, bar)] = row.Substring(bar + 1); }
            foreach (string file in Directory.GetFiles(folder, "*.txt"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                int split = name.LastIndexOf('_'), roll;
                if (split > 0 && int.TryParse(name.Substring(split + 1), out roll)) name = name.Substring(0, split);
                string seen;
                if (applies.Contains(name) || !last.TryGetValue(name, out seen)) { last[name] = day; continue; }
                DateTime then;
                if (DateTime.TryParse(seen, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out then) && (today.Date - then.Date).TotalDays > ItemKeepDays)
                {
                    try { File.Delete(file); }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    last.Remove(name);
                }
            }
            int removed = 0;
            foreach (string name in new List<string>(last.Keys))
                if (Directory.GetFiles(folder, name + "*.txt").Length == 0) { last.Remove(name); removed++; }
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> one in last) lines.Add(one.Key + "|" + one.Value);
            Notes.WriteAll(index, string.Join("\n", lines.ToArray()) + "\n");
            return removed;
        }

        // A topic they correct themselves on ("not chess, I meant checkers", "I didn't mean chess") isn't counted.
        internal static bool Corrected(string said, string name)
        {
            if (string.IsNullOrEmpty(said) || string.IsNullOrEmpty(name)) return false;
            string topic = Regex.Escape(name) + (char.IsLetterOrDigit(name[name.Length - 1]) ? @"\b" : @"(?![\w+#])");
            if (Regex.IsMatch(said, @"\b(not|didn'?t mean|did not mean|wasn'?t talking about|never meant)\s+(the\s+|a\s+)?" + topic, RegexOptions.IgnoreCase)) return true;
            Match meant = Regex.Match(said, @"\bI\s+mean(t)?\b", RegexOptions.IgnoreCase);
            return meant.Success && Regex.IsMatch(said.Substring(0, meant.Index), @"\b" + topic, RegexOptions.IgnoreCase) && Regex.IsMatch(said.Substring(0, meant.Index), @"\b(no|nah|oops|sorry|not)\b", RegexOptions.IgnoreCase);
        }

        internal static string Words(string name, string blurb)
        {
            return "The topic: " + name + (string.IsNullOrEmpty(blurb) ? "" : " (" + blurb + ")") + ".\n" +
                "First say whether it is well known enough to talk about: it has a wiki page or many reviews. Then give plain facts and " +
                "talking points someone keen on it would know, and short lines a cheeky friend might say to start a chat about it or to " +
                "keep one going. One sentence each, no links, no lists inside a line, nothing rude.\n\n" +
                "Reply with only a JSON object and nothing else: \"well known\" with [\"yes\"] or [\"no\"], \"facts\" with five facts, " +
                "\"starts\" with five lines, \"keeps going\" with five lines.\n";
        }

        internal static void LearnWhenThin(string name)
        {
            if (string.IsNullOrEmpty(name) || !Keyless.On() || Facts(name).Length >= 3) return;
            lock (learning)
            {
                if (asking || learnt.Contains(name) || Now() - lastLearn < TimeSpan.FromMinutes(1)) return;
                learnt.Add(name);
                asking = true;
                lastLearn = Now();
            }
            Topic found = All().Find(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            string blurb = found == null ? null : found.Blurb;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { Learn(name, blurb); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                finally { lock (learning) asking = false; }
            });
        }

        // One ask and what it kept; refused, and nothing kept, when the reply says the topic isn't well known. How many lines.
        internal static int Learn(string name, string blurb) { bool refused; return Learn(name, blurb, out refused); }

        internal static int Learn(string name, string blurb, out bool refused)
        {
            refused = false;
            string who;
            string reply = AskFree(Words(name, blurb), out who);
            if (reply == null) return 0;
            Dictionary<string, string[]> kept = Blends.Kept(reply, new List<string> { "well known", "facts", "starts", "keeps going" });
            string known = WellKnown(reply, kept);
            // Only a plain no drops it; an answer that doesn't say (cut short, another shape) is asked again another time.
            if (known != "yes")
            {
                DesktopNeon.Brain.Log("PROBLEM", -1, known == "no" ? "Topics: " + who + " said " + name + " isn't well known enough to talk about; nothing kept." : "Topics: " + who + " didn't say whether " + name + " is well known; asked again later.");
                refused = known == "no";
                return 0;
            }
            int added = 0;
            foreach (string part in new[] { "facts", "starts", "keeps going" })
            {
                string[] lines;
                if (!kept.TryGetValue(part, out lines)) continue;
                Func<string> root = Expansion.Folder;
                string folder = root == null ? null : root();
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(Path.Combine(folder, ItemFolder));
                added += Expansion.AddNamed(ItemOf(name), part, lines);
            }
            DesktopNeon.Brain.Log("conversations", -1, "Topics: " + who + " gave " + added + " new line(s) about " + name);
            return added;
        }

        // Whether the answer says the topic is well known: "yes", "no", or null when it doesn't say. Read from its "well known"
        // list, or as a brain often writes it, a plain string or well_known.
        internal static string WellKnown(string reply, Dictionary<string, string[]> kept)
        {
            string[] said;
            string first = kept.TryGetValue("well known", out said) && said.Length > 0 ? said[0] : null;
            if (first == null)
            {
                Match plain = Regex.Match(reply ?? "", @"""well[ _-]?known""\s*:\s*\[?\s*""?\s*(yes|no)\b", RegexOptions.IgnoreCase);
                first = plain.Success ? plain.Groups[1].Value : null;
            }
            if (first == null) return null;
            return first.StartsWith("yes", StringComparison.OrdinalIgnoreCase) ? "yes" : first.StartsWith("no", StringComparison.OrdinalIgnoreCase) ? "no" : null;
        }

        // The free services on either side: her own brain knows little of the other side's topics, so it is asked there too,
        // and her own brain only when none of them answers.
        internal static string AskFree(string words, out string who)
        {
            if (!Brain.SenpaiLive) return Keyless.Ask(words, out who);
            who = "the free services";
            string reply = Keyless.AskAny(Keyless.Instructions, words);
            if (reply != null) return reply;
            who = "her own brain";
            Func<string, string, string> own = Keyless.OwnBrain;
            try { reply = own == null ? null : own(Keyless.Instructions, words); }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); reply = null; }
            return string.IsNullOrWhiteSpace(reply) || reply.IndexOf('{') < 0 ? null : reply;
        }

        // For the checks: a new session's asks.
        internal static void ForgetAsks() { lock (learning) { learnt.Clear(); asking = false; lastLearn = DateTime.MinValue; lastGrow = DateTime.MinValue; } }

        // Names grown under their topics, then hers: recent, upcoming and top rated asked of the free services as she idles,
        // each kept once its knowledge ask says well known (expansionLines' "topics grown" files, a "parent|name" row each).
        internal const string GrownFile = "topics grown";
        internal static readonly string[] ListKinds = { "recent", "upcoming", "top rated" };
        private static DateTime lastGrow = DateTime.MinValue;

        internal static string ListWords(string topic, string kind)
        {
            string when = kind == "recent" ? "from the last ten years" : kind == "upcoming" ? "announced and still to come out" : "rated the best of all time, a top 20";
            return "The topic: " + topic + ".\n" +
                "Name up to " + (kind == "top rated" ? 20 : 10) + " titles or names under it " + when + ". Real ones only, each with a wiki page " +
                "or many reviews" + (Brain.SenpaiLive ? "" : ", keep it clean") + ". Names only, no links.\n\n" +
                "Reply with only a JSON object and nothing else: \"names\" with the names.\n";
        }

        private static List<string> GrownRows(string part) { return new List<string>(Expansion.LinesNamed(GrownFile + " " + part, "rows")); }

        // A file each, since a row is written once per file whatever its section.
        private static void AddGrown(string part, IEnumerable<string> rows) { Expansion.AddNamed(GrownFile + " " + part, "rows", rows); }

        private static bool HasRow(List<string> rows, string row) { return rows.Exists(one => string.Equals(one, row, StringComparison.OrdinalIgnoreCase)); }

        // The kept names as topics, under their parent's heading.
        private static IEnumerable<Topic> GrownTopics(List<Topic> stock)
        {
            Dictionary<string, string> headings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Topic one in stock) if (!headings.ContainsKey(one.Name)) headings[one.Name] = one.Heading;
            foreach (string row in GrownRows("kept"))
            {
                int bar = row.IndexOf('|');
                if (bar <= 0 || bar == row.Length - 1) continue;
                string parent = row.Substring(0, bar), name = row.Substring(bar + 1), heading;
                if (headings.ContainsKey(name)) continue;
                headings.TryGetValue(parent, out heading);
                yield return new Topic { Heading = heading ?? "Your topics", Name = name, Blurb = parent };
            }
        }

        // A name with a word from her gate's list never goes on the SFW side's list.
        internal static bool Gated(string name)
        {
            if (Brain.SenpaiLive) return false;
            foreach (string word in System.Text.RegularExpressions.Regex.Split(name ?? "", @"[^\p{L}\p{N}']+"))
                if (word.Length > 0 && TwitchAloud.IsGated(word)) return true;
            return false;
        }

        // As she idles, at the idle top-up's pace: one ask, or nothing when it isn't time.
        internal static void GrowWhenIdle(string personality, string mood)
        {
            if (!Keyless.On() || !Keyless.Free()) return;
            lock (learning)
            {
                if (asking || Now() - lastGrow < Keyless.IdleEvery) return;
                asking = true;
                lastGrow = Now();
            }
            List<string> order = new List<string>(TheirFlagged());
            foreach (string one in Hers(personality, mood)) if (!order.Exists(o => string.Equals(o, one, StringComparison.OrdinalIgnoreCase))) order.Add(one);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { Grow(order); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                finally { lock (learning) asking = false; }
            });
        }

        // Names dropped when an answer that didn't say counted as a plain no are each asked once more: the dropped list is put
        // aside (kept beside it), once.
        private const string RetriedStamp = "topics grown retried";
        private static void RetryDroppedOnce()
        {
            if (Expansion.LinesNamed(RetriedStamp, "rows").Length > 0) return;
            int aside = Expansion.SetAsideNamed(GrownFile + " dropped");
            Expansion.AddNamed(RetriedStamp, "rows", new[] { "dropped names asked again" });
            if (aside > 0) DesktopNeon.Brain.Log("conversations", -1, "Topics: names dropped before are asked once more (the old list kept as .set-aside).");
        }

        // One ask: a name waiting on its well known check first, else the next list for the first topic still missing one.
        // What it did, or null when there was nothing to ask.
        internal static string Grow(List<string> order)
        {
            RetryDroppedOnce();
            List<string> pending = GrownRows("pending"), kept = GrownRows("kept"), dropped = GrownRows("dropped"), asked = GrownRows("asked");
            foreach (string row in pending)
            {
                if (HasRow(kept, row) || HasRow(dropped, row)) continue;
                int bar = row.IndexOf('|');
                string parent = row.Substring(0, bar), name = row.Substring(bar + 1);
                bool refused;
                Learn(name, parent, out refused);
                if (refused) { AddGrown("dropped", new[] { row }); return "dropped " + name; }
                if (Facts(name).Length > 0) { AddGrown("kept", new[] { row }); return "kept " + name; }
                return null;
            }
            HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Topic one in All()) known.Add(one.Name);
            foreach (string topic in order)
                foreach (string kind in ListKinds)
                {
                    if (HasRow(asked, topic + "|" + kind)) continue;
                    string who;
                    string reply = AskFree(ListWords(topic, kind), out who);
                    if (reply == null) return null;
                    AddGrown("asked", new[] { topic + "|" + kind });
                    string[] names;
                    Blends.Kept(reply, new List<string> { "names" }).TryGetValue("names", out names);
                    List<string> fresh = new List<string>();
                    foreach (string raw in names ?? new string[0])
                    {
                        string name = (raw ?? "").Trim().TrimEnd('.');
                        if (name.Length == 0 || name.Length > 80 || name.Contains("|") || name.Contains("://") || known.Contains(name) || Gated(name)) continue;
                        string row = topic + "|" + name;
                        if (HasRow(dropped, row) || HasRow(kept, row)) continue;
                        known.Add(name);
                        fresh.Add(row);
                    }
                    int added = fresh.Count;
                    AddGrown("pending", fresh);
                    DesktopNeon.Brain.Log("conversations", -1, "Topics: " + who + " named " + added + " new " + kind + " name(s) under " + topic + ", each to be checked.");
                    return "asked " + kind + " under " + topic;
                }
            return null;
        }

        // Her bringing up a topic of hers: when bored, when chatty, in a chat or with a pop-in, never closer together than the
        // topic gap in dynamic.md. Her line: a starter grown for that topic, or one of her stock ones with its name.
        internal static Func<TimeSpan> Gap = delegate { return TimeSpan.FromHours(Dynamics.TopicGap); };
        // Her wanting (0 to 100) and how much shorter a high one makes the gap, in percent; never under 15 minutes.
        internal static Func<int> Wanting = delegate { return Blends.Percent(); };
        internal static Func<int> WantingCut = delegate { return Dynamics.TopicGapWanting; };
        internal const int WantingHigh = 70;

        internal static TimeSpan GapNow()
        {
            TimeSpan gap = Gap();
            if (Wanting() >= WantingHigh) gap = TimeSpan.FromTicks((long)(gap.Ticks * (1 - Math.Max(0, Math.Min(50, WantingCut())) / 100.0)));
            return gap < TimeSpan.FromMinutes(15) ? TimeSpan.FromMinutes(15) : gap;
        }
        internal static Func<DateTime> Clock = delegate { return SimTime.UtcNow; };
        private static DateTime raisedAt = DateTime.MinValue;
        private static readonly object raising = new object();
        internal static readonly string[] Chatty = { "Hyper", "Playful", "Clingy", "Needy" };

        internal static bool Due() { TimeSpan gap = GapNow(); lock (raising) return Clock() - raisedAt >= gap; }

        private static string Take(string personality, string mood, Random dice)
        {
            string[] hers = Hers(personality, mood);
            if (hers.Length == 0) return null;
            TimeSpan gap = GapNow();
            lock (raising)
            {
                if (Clock() - raisedAt < gap) return null;
                raisedAt = Clock();
            }
            return hers[dice.Next(hers.Length)];
        }

        // A line of hers bringing one up, or null when it isn't time.
        internal static string Raise(string personality, string mood, Random dice)
        {
            string name = Take(personality, mood, dice);
            if (name == null) return null;
            string[] grown = KnownOf(name, "starts");
            if (grown.Length > 0 && dice.Next(2) == 0) return grown[dice.Next(grown.Length)];
            return Sayings.TopicStart(name);
        }

        // In a chat, at a natural turn: the line for her turn note, or "" when it isn't time (one turn in four once due).
        internal static string RaiseInTalk(string personality, string mood, Random dice)
        {
            if (!Due() || dice.Next(4) != 0) return "";
            string name = Take(personality, mood, dice);
            return name == null ? "" : "\nIf it fits where the talk is going, bring up " + name + ", one of your interests, in your own words.";
        }

        // For the checks: the gap starts over.
        internal static void ForgetRaised() { lock (raising) raisedAt = DateTime.MinValue; }

        // The line on her turn note: her topics today, and how a topic named in their line sits with her (hers, keen; theirs
        // or any other, polite interest). Empty when there is nothing to say.
        internal static string Note(string said, string personality, string mood, bool suggest = true)
        {
            string[] hers = Hers(personality, mood);
            StringBuilder note = new StringBuilder();
            if (suggest && hers.Length > 0) note.Append("\nYour own interests today: ").Append(string.Join(", ", hers)).Append(".");
            foreach (string mine in hers) LearnWhenThin(mine);
            if (suggest) note.Append(RaiseInTalk(personality, mood, new Random()));
            List<Topic> named = Named(said, All());
            // The cap is on what they mentioned, not her own interests and raise above it, which alone could fill it.
            int before = note.Length;
            foreach (Topic one in named)
            {
                if (Corrected(said, one.Name)) continue;
                bool own = Array.Exists(hers, h => string.Equals(h, one.Name, StringComparison.OrdinalIgnoreCase)), hated = !own && IsDisliked(one.Name);
                // Its zone for her: a dislike's from its %, one of hers liked or loved, anything else mild.
                int zone = hated ? Math.Min(0, Fields.Zone(Fields.Level(Fields.Topic, Shared, one.Name, 0))) : own ? Math.Max(1, Fields.Zone(Fields.Level(Fields.Topic, Shared, one.Name, 50))) : 0;
                // Talked about: counted for theirs, and for hers when it is one of hers; one she dislikes softens a little each time.
                Fields.Did(Fields.Topic, Fields.Yours, one.Name, 2);
                if (own) { Fields.Did(Fields.Topic, Shared, one.Name, 2); try { HerTopicNamed(one.Name); } catch (Exception caughtOne) { Brain.Caught(caughtOne); } }
                if (hated && Fields.Level(Fields.Topic, Shared, one.Name, 0) < Fields.MildZone) Fields.Did(Fields.Topic, Shared, one.Name, 1);
                note.Append("\nThey mentioned ").Append(one.Name).Append(TopicZones[zone + 2]);
                string[] facts = Facts(one.Name);
                if (facts.Length > 0) note.Append(" What you know about it: ").Append(string.Join(" ", facts, 0, Math.Min(3, facts.Length)));
                LearnWhenThin(one.Name);
                if (note.Length - before > 600) break;
            }
            return note.ToString();
        }

        // Her own topics as this personality: kept once picked, so they stay hers; a mood adds two for today.
        internal static string[] Hers(string personality, string mood)
        {
            List<string> hers = new List<string>();
            if (string.IsNullOrEmpty(personality)) return hers.ToArray();
            List<Topic> all = All();
            string[] kept = Saved(Shared);
            // One set for her whoever she is: the first time, the list the personality she is in had is hers.
            if (kept == null || kept.Length == 0) { kept = Saved(personality); if (kept != null && kept.Length > 0) Save(Shared, kept); }
            if (kept == null || kept.Length == 0)
            {
                Random dice = new Random();
                kept = Pick(all, Personalities.TopicLeans(personality) ?? Lean(Leans, personality), 6 + dice.Next(5), dice);
                if (kept.Length > 0) Save(Shared, kept);
            }
            // Her dislikes rolled once if she has none yet, as an install from before them; never among hers.
            if (Saved(DislikeKey + Shared) == null) RollDislikes(all, new HashSet<string>(kept, StringComparer.OrdinalIgnoreCase), Personalities.TopicLeans(personality) ?? Lean(Leans, personality), new Random());
            // Dislikes rolled before the zones' roll was shared (-40% to -90%) rolled again on it, once.
            else if ((Saved(ZonedKey + Shared) ?? new string[0]).Length == 0) { Random dice = new Random(); bool first = true; foreach (string old in Disliked()) { double at = Fields.Level(Fields.Topic, Shared, old, 0); if (at <= -40 && at >= -90 && !Array.Exists(Saved(DislikeHandKey + Shared) ?? new string[0], h => string.Equals(h, old, StringComparison.OrdinalIgnoreCase))) { Fields.Set(Fields.Topic, Shared, old, Fields.NotInto(dice, first && dice.Next(10) == 0)); first = false; } } Save(ZonedKey + Shared, new[] { "1" }); }
            string[] bad = Disliked();
            foreach (string one in kept) if (!Array.Exists(bad, d => string.Equals(d, one, StringComparison.OrdinalIgnoreCase))) hers.Add(one);
            Dictionary<string, int> moodLean = string.IsNullOrEmpty(mood) ? null : Dynamics.TopicLeans(mood) ?? (MoodLeans.ContainsKey(mood) ? MoodLeans[mood] : null);
            if (moodLean != null)
            {
                // The same two all day: seeded by the date and the mood.
                Random today = new Random((DateTime.Today.ToString("yyyyMMdd") + mood).GetHashCode());
                foreach (string one in Pick(all.FindAll(t => !hers.Contains(t.Name) && !Array.Exists(bad, d => string.Equals(d, t.Name, StringComparison.OrdinalIgnoreCase))), moodLean, 2, today)) hers.Add(one);
            }
            return hers.ToArray();
        }

        // Broad starting points for a fresh private pause when no saved interest can be offered.
        // Use only the built-in heading names. Hers and Reroll can both change stored picks.
        internal static SortedDictionary<string, int> Exploration(string personality, string mood)
        {
            var headings = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var table in new[] { Leans, MoodLeans })
                foreach (var group in table.Values)
                    foreach (string heading in group.Keys) headings[heading] = 1;
            foreach (var lean in new[] { Lean(Leans, personality), Lean(MoodLeans, mood) })
                foreach (var pair in lean) headings[pair.Key] += pair.Value;
            return headings;
        }

        // Picked again by hand for a personality and a mood: fresh picks by both leanings, the ones added by hand kept.
        internal static string[] Reroll(string personality, string mood)
        {
            if (string.IsNullOrEmpty(personality)) return new string[0];
            Dictionary<string, int> lean = new Dictionary<string, int>(Personalities.TopicLeans(personality) ?? Lean(Leans, personality), StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> moodLean = string.IsNullOrEmpty(mood) ? null : Dynamics.TopicLeans(mood) ?? (MoodLeans.ContainsKey(mood) ? MoodLeans[mood] : null);
            if (moodLean != null) foreach (KeyValuePair<string, int> one in moodLean) { int had; lean.TryGetValue(one.Key, out had); lean[one.Key] = had + one.Value; }
            List<string> kept = new List<string>(Saved(ByHand + Shared) ?? Saved(ByHand + personality) ?? new string[0]);
            Random dice = new Random();
            foreach (string one in Pick(All().FindAll(t => !kept.Exists(k => string.Equals(k, t.Name, StringComparison.OrdinalIgnoreCase))), lean, 6 + dice.Next(5), dice)) kept.Add(one);
            Save(Shared, kept.ToArray());
            RollDislikes(All(), new HashSet<string>(kept, StringComparer.OrdinalIgnoreCase), lean, dice);
            return kept.ToArray();
        }

        // Topics added by hand, kept apart so a reroll leaves them.
        internal const string ByHand = "hand:";

        // Her dislikes: one to three topics she isn't into and doesn't lean to, rolled on the zones as her love languages are;
        // the ones set by hand are kept apart, so a roll never moves them.
        internal const string DislikeKey = "dislike:", ZonedKey = "dislike-zoned:", DislikeHandKey = "dislike-hand:";

        internal static string[] Disliked() { return Saved(DislikeKey + Shared) ?? new string[0]; }

        // Told each time one of her own topics is named in their line, for a ramble about it.
        internal static Action<string> HerTopicNamed = delegate { };

        // How a topic named in their line sits with her, by its zone: hated, disliked, mild, liked, loved.
        private static readonly string[] TopicZones =
        {
            ", which you hate: say so plainly, in character, and don't dwell on it.",
            ", which you dislike: say so briefly, in character, and steer off it.",
            ": not your thing, but show polite interest.",
            ", one of your interests: be keen about it.",
            ", one of your favourite things: light up about it.",
        };

        internal static bool IsDisliked(string name) { return Array.Exists(Disliked(), d => string.Equals(d, name, StringComparison.OrdinalIgnoreCase)); }

        // Into her dislikes at the % given (made negative), and out of her topics.
        internal static void Dislike(string name, double level)
        {
            List<string> bad = new List<string>(Disliked());
            if (!bad.Exists(d => string.Equals(d, name, StringComparison.OrdinalIgnoreCase))) bad.Add(name);
            Save(DislikeKey + Shared, bad.ToArray());
            List<string> hand = new List<string>(Saved(DislikeHandKey + Shared) ?? new string[0]);
            if (!hand.Exists(d => string.Equals(d, name, StringComparison.OrdinalIgnoreCase))) { hand.Add(name); Save(DislikeHandKey + Shared, hand.ToArray()); }
            foreach (string list in new[] { Shared, ByHand + Shared })
            {
                List<string> kept = new List<string>(Saved(list) ?? new string[0]);
                if (kept.RemoveAll(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) > 0) Save(list, kept.ToArray());
            }
            Fields.Set(Fields.Topic, Shared, name, -Math.Max(1, Math.Abs(level)));
        }

        internal static void Undislike(string name)
        {
            List<string> bad = new List<string>(Disliked());
            if (bad.RemoveAll(d => string.Equals(d, name, StringComparison.OrdinalIgnoreCase)) > 0) Save(DislikeKey + Shared, bad.ToArray());
        }

        // A few she isn't into, from the topics she doesn't lean to, each rolled on the zones.
        private static void RollDislikes(List<Topic> all, ICollection<string> hers, Dictionary<string, int> lean, Random dice)
        {
            List<Topic> cold = all.FindAll(t => !hers.Contains(t.Name) && !(lean != null && lean.ContainsKey(t.Heading) && lean[t.Heading] > 0));
            List<string> bad = new List<string>();
            for (int many = 1 + dice.Next(3); many > 0 && cold.Count > 0; many--)
            {
                Topic one = cold[dice.Next(cold.Count)];
                cold.Remove(one);
                bad.Add(one.Name);
                Fields.Set(Fields.Topic, Shared, one.Name, Fields.NotInto(dice, bad.Count == 1 && dice.Next(10) == 0));
            }
            Save(DislikeKey + Shared, bad.ToArray());
            Save(ZonedKey + Shared, new[] { "1" });
        }
        // Her topics are one set whoever she is, kept under this name; a personality only leans what is picked.
        internal const string Shared = "~her";

        internal static void AddedByHand(string personality, string name)
        {
            List<string> mine = new List<string>(Saved(ByHand + Shared) ?? new string[0]);
            if (!mine.Exists(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase))) { mine.Add(name); Save(ByHand + Shared, mine.ToArray()); }
        }

        private static Dictionary<string, int> Lean(Dictionary<string, Dictionary<string, int>> table, string name)
        {
            Dictionary<string, int> lean;
            return table.TryGetValue(name ?? "", out lean) ? lean : new Dictionary<string, int>();
        }

        // How many, weighted by heading, none twice.
        internal static string[] Pick(List<Topic> from, Dictionary<string, int> lean, int many, Random dice)
        {
            List<Topic> left = new List<Topic>(from);
            List<string> picked = new List<string>();
            while (picked.Count < many && left.Count > 0)
            {
                long total = 0;
                foreach (Topic one in left) total += Weight(lean, one.Heading);
                long roll = (long)(dice.NextDouble() * total);
                int at = 0;
                for (; at < left.Count - 1; at++)
                {
                    roll -= Weight(lean, left[at].Heading);
                    if (roll < 0) break;
                }
                picked.Add(left[at].Name);
                left.RemoveAt(at);
            }
            return picked.ToArray();
        }

        // Her list as shipped: about 1,500 under some 30 headings, no name twice, no link; written to her folder and read
        // back whole. Her picks: 6 to 10, kept and the same next time, mostly from the headings she leans to, and a mood's
        // two the same all day.
#if CHECKS
        internal static void Check(List<string> checks)
        {
            string keptWas = Kept;
            Func<string, string[]> savedWas = Saved;
            Action<string, string[]> saveWas = Save;
            string folder = Path.Combine(Path.GetTempPath(), "capri-topics-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(folder);
                Kept = Path.Combine(folder, FileName);
                Forget();
                Write(false);
                var brief = new List<Topic> { new Topic { Name = "Git" }, new Topic { Name = "Go" },
                    new Topic { Name = "C++" }, new Topic { Name = "C#" } };
                if (Named("Reading about Git today.", brief).Count != 1 ||
                    Named("I watched some Go yesterday.", brief).Count != 1 ||
                    Named("I'm learning about Go.", brief).Count != 1 ||
                    Named("I wasn't talking about Git.", brief).Count != 0 ||
                    Named("I was learning C++.", brief).Find(t => t.Name == "C++") == null ||
                    Named("I was learning C++.", brief).Count != 1 ||
                    Named("Go home, you git. Read about GitHub.", brief).Count != 0 ||
                    Named("Reading about C++, sorry I meant chess.", brief).Count != 0 ||
                    Named("Reading about Git, sorry I meant chess.", brief).Count != 0)
                    throw new Exception("Short topic lost its subject, spelling, boundary or correction.");
                List<Topic> all = All();
                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> headings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string twice = null, linked = null;
                foreach (Topic one in all)
                {
                    if (!names.Add(one.Name)) twice = one.Name;
                    headings.Add(one.Heading);
                    if ((one.Name + one.Blurb).IndexOf("http", StringComparison.OrdinalIgnoreCase) >= 0 || (one.Name + one.Blurb).IndexOf("www.", StringComparison.OrdinalIgnoreCase) >= 0) linked = one.Name;
                }
                if (!File.Exists(Kept) || all.Count < 1500 || headings.Count < 30 || twice != null || linked != null || Read("films", "Mad Max: Fury Road: a war rig").Name != "Mad Max: Fury Road")
                    throw new Exception("Her topics list read wrong: " + all.Count + " topics, " + headings.Count + " headings, twice " + twice + ", a link in " + linked);
                Dictionary<string, string[]> kept = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                Saved = delegate(string who) { string[] had; return kept.TryGetValue(who, out had) ? had : null; };
                Save = delegate(string who, string[] picked) { kept[who] = picked; };
                string[] first = Hers("Her own", null), again = Hers("Her own", null);
                bool stays = first.Length >= 6 && first.Length <= 10 && string.Join("|", first) == string.Join("|", again);
                string[] moody = Hers("Her own", "Hyper"), moodyAgain = Hers("Her own", "Hyper");
                bool mood = moody.Length == first.Length + 2 && string.Join("|", moody) == string.Join("|", moodyAgain);
                Dictionary<string, int> lean = Leans["Her own"];
                int leaning = 0, picks = 0;
                Random dice = new Random(7);
                for (int i = 0; i < 40; i++)
                    foreach (string name in Pick(all, lean, 8, dice))
                    {
                        picks++;
                        Topic one = all.Find(t => t.Name == name);
                        if (one != null && lean.ContainsKey(one.Heading)) leaning++;
                    }
                // The leanings live in each pack's and mood's own file; the table here is only the fallback.
                Dictionary<string, int> emo = Personalities.TopicLeans("Emo"), hyper = Dynamics.TopicLeans("Hyper");
                bool filed = emo != null && emo.ContainsKey("music") && emo["music"] == 3 && hyper != null && hyper.ContainsKey("sport") && Personalities.LeansIn("# X\n## Words she likes\nhi: 1\n") == null;
                if (!filed) throw new Exception("A pack's or mood's topics it leans to weren't read from its file: Emo " + (emo == null ? "none" : string.Join(",", new List<string>(emo.Keys).ToArray())) + ", Hyper " + (hyper == null ? "none" : "some"));
                if (!stays || !mood || leaning * 2 < picks)
                    throw new Exception("Her own topics went wrong: " + first.Length + " picked, kept " + stays + ", a mood's two for the day " + mood + ", leaning " + leaning + " of " + picks);
                checks.Add("PASS her topics: " + all.Count + " under " + headings.Count + " headings, none twice, no link, read at the last colon; her own 6 to 10 kept as picked (" + string.Join(", ", first) + "), a mood's two the same all day, " + leaning + " of " + picks + " picks from the headings she leans to");
                // Her dislikes: one to three rolled on the zones, never among hers, told by zone; an old roll rolled again once.
                string[] bad = Disliked();
                bool rolled = bad.Length >= 1 && bad.Length <= 3 && !Array.Exists(bad, b => Array.Exists(first, f => string.Equals(f, b, StringComparison.OrdinalIgnoreCase)))
                    && Array.TrueForAll(bad, b => { double lvl = Fields.Level(Fields.Topic, Shared, b, 0); return lvl >= -Fields.MildZone && lvl <= Fields.MildZone || lvl <= -Fields.StrongZone && lvl >= -100; })
                    && Array.FindAll(bad, b => Fields.Level(Fields.Topic, Shared, b, 0) <= -Fields.StrongZone).Length <= 1;
                string told = bad.Length == 0 ? "" : Note("I watched some " + bad[0] + " stuff last night", "Her own", null);
                string moved = first[0];
                Dislike(moved, -60);
                bool over = IsDisliked(moved) && !Array.Exists(Hers("Her own", null), h => h == moved) && Fields.Level(Fields.Topic, Shared, moved, 0) == -60;
                Undislike(moved);
                bool toldZone = bad.Length > 0 && told.IndexOf(TopicZones[Fields.Zone(Fields.Level(Fields.Topic, Shared, bad[0], 0)) + 2], StringComparison.Ordinal) >= 0;
                bool freshMarked = (Saved(ZonedKey + Shared) ?? new string[0]).Length > 0;
                if (!freshMarked) throw new Exception("A fresh roll of her dislikes wasn't marked as on the zones, so it would be rolled again");
                if (bad.Length > 0)
                {
                    Save(DislikeHandKey + Shared, new string[0]);
                    Fields.Set(Fields.Topic, Shared, bad[0], -60);
                    Save(ZonedKey + Shared, new string[0]);
                    Hers("Her own", null);
                    double rerolled = Fields.Level(Fields.Topic, Shared, bad[0], 0);
                    if (rerolled == -60 || (Saved(ZonedKey + Shared) ?? new string[0]).Length == 0) throw new Exception("An old dislike at -60% wasn't rolled again on the zones: " + rerolled);
                    Hers("Her own", null);
                    if (Fields.Level(Fields.Topic, Shared, bad[0], 0) != rerolled) throw new Exception("An old dislike was rolled again twice");
                }
                Fields.Set(Fields.Topic, Shared, first[1], 90);
                string lovedNote = Note("I was reading about " + first[1] + " today", "Her own", null);
                bool loved = lovedNote.IndexOf("favourite things", StringComparison.Ordinal) >= 0;
                if (!rolled || !toldZone || !over || !loved)
                    throw new Exception("Her dislikes went wrong: rolled " + rolled + " (" + string.Join(", ", bad) + "), told when named " + toldZone + ", one of hers moved over at -60% " + over + ", one at 90% told as a favourite " + loved + (loved ? "" : " (" + first[1] + ": " + lovedNote.Replace("\n", " / ") + ")"));
                checks.Add("PASS her dislikes: " + bad.Length + " rolled with her topics (" + string.Join(", ", bad) + "), each on the zones (mild either way, at most one hated) and never among hers; one named in their line is told to her by its zone, an old one at -60% rolled again once, one of hers at 90% as a favourite; one of hers set to -60% moves over to them");
                // Theirs: a name heard on three days is flagged, once a day counts, only the name is kept; her turn note.
                List<string> rows = new List<string>();
                Func<List<string>> theirsWas = Theirs;
                Action saveTheirsWas = SaveTheirs;
                try
                {
                    Theirs = delegate { return rows; };
                    SaveTheirs = delegate { };
                    Topic ghibli = all.Find(t => t.Name.EndsWith(" films", StringComparison.Ordinal) && t.Name.Length > 10 && Named(t.Name.Substring(0, t.Name.Length - 6), all).Count == 1) ?? all[0];
                    string shortName = ghibli.Name.Substring(0, ghibli.Name.Length - " films".Length);
                    string line = "watched some " + shortName.ToLowerInvariant() + " stuff with my sister last night";
                    DateTime day = new DateTime(2026, 11, 26);
                    Heard(line, day);
                    Heard(line, day);
                    Heard(line, day.AddDays(1));
                    bool notYet = TheirFlagged().Length == 0;
                    Heard(line, day.AddDays(3));
                    string[] flagged = TheirFlagged();
                    bool namesOnly = rows.TrueForAll(row => !row.Contains("sister"));
                    string note = Note(line, "Emo", null);
                    if (Named(line, all).Count == 0 || !notYet || flagged.Length != 1 || flagged[0] != ghibli.Name || !namesOnly || note.IndexOf("They mentioned " + ghibli.Name, StringComparison.Ordinal) < 0 || note.IndexOf("Your own interests today", StringComparison.Ordinal) < 0)
                        throw new Exception("Their topics or her note went wrong: named " + Named(line, all).Count + ", flagged early " + !notYet + ", flagged " + string.Join(",", flagged) + ", names only " + namesOnly + ", note: " + note);
                    Unflag(ghibli.Name);
                    if (TheirFlagged().Length != 0) throw new Exception("A topic of theirs taken off stayed.");
                    checks.Add("PASS their topics: a name from her list heard on a third day is flagged (" + ghibli.Name + ", heard as \"" + shortName + "\"), once a day counts, only the name is kept and Remove takes it off; her turn note carries her interests today and how a named topic sits with her");
                    // A like kept in their notes is one of their topics, named as her list names it; a long phrase stays a note.
                    string fieldsWas = Fields.Kept;
                    try
                    {
                        Fields.Kept = Path.Combine(folder, "fields-notes.txt");
                        string notes = Path.Combine(folder, "me-likes.md");
                        File.WriteAllText(notes, "- thingsUserLikes=" + ghibli.Name.ToLowerInvariant() + ", baking bread" + Environment.NewLine + "- gamesUserLikes=watching my brother play anything at all late on a friday" + Environment.NewLine);
                        FromNotes(notes);
                        FromNote("thingsUserLikes", "baking bread");
                        string[] mine = TheirFlagged();
                        bool named = Array.IndexOf(mine, ghibli.Name) >= 0, own = Array.IndexOf(mine, "baking bread") >= 0;
                        if (!named || !own || mine.Length != 2 || Fields.Level(Fields.Topic, Fields.Yours, "baking bread", 0) < 60)
                            throw new Exception("Their notes' likes didn't join their topics: " + string.Join(", ", mine));
                        checks.Add("PASS a like kept in their notes joins their topics (" + string.Join(", ", mine) + "), named as her list names it, once, and a long phrase stays a note");
                        // A brain that repeats the note's name in its value: the topic is the value, and an old one made that way
                        // and its note are put right once.
                        FromNote("gamesUserLikes", "gamesUserLikes: co-op shooters");
                        AddTheirs("gamesUserLikes: cozy games");
                        File.WriteAllText(notes, "- gamesUserLikes=gamesUserLikes: cozy games" + Environment.NewLine);
                        Unkey(notes);
                        mine = TheirFlagged();
                        if (Array.IndexOf(mine, "co-op shooters") < 0 || Array.IndexOf(mine, "cozy games") < 0 || Array.Exists(mine, one => one.IndexOf("UserLikes", StringComparison.OrdinalIgnoreCase) >= 0)
                            || File.ReadAllText(notes).IndexOf("=cozy games", StringComparison.Ordinal) < 0)
                            throw new Exception("A note's own name stayed in their topics or notes: " + string.Join(", ", mine) + " / " + File.ReadAllText(notes).Trim());
                        checks.Add("PASS a note's name repeated in its value is left out: their topic is \"co-op shooters\", and one made before is put right with its note");
                    }
                    finally { Fields.Kept = fieldsWas; rows.Clear(); }
                }
                finally { Theirs = theirsWas; SaveTheirs = saveTheirsWas; }
                // Knowledge, with stand-in services (nothing sent): a well known topic's facts, starts and keep-going lines kept
                // and on her note; a not well known one refused with nothing kept; one ask a session.
                Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
                Func<bool> onWas = Keyless.On;
                Func<string> expansionWas = Expansion.Folder;
                string grown = Path.Combine(folder, "expansion");
                int sent = 0;
                try
                {
                    Expansion.Folder = delegate { return grown; };
                    Keyless.On = delegate { return true; };
                    foreach (Keyless.Engine one in Keyless.Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                    Keyless.Send = delegate(Keyless.Engine one, string system, string asked)
                    {
                        sent++;
                        return asked.Contains("Mystery fruit")
                            ? "{\"well known\": [\"no\"], \"facts\": [\"Made up.\"]}"
                            : "{\"well known\": [\"yes\"], \"facts\": [\"It started in 1999.\", \"It has a huge fan base.\", \"There is a sequel.\"], \"starts\": [\"Have you seen the sequel?\"], \"keeps going\": [\"Which part did you like most?\"]}";
                    };
                    Topic known = all[0];
                    int learnt = Learn(known.Name, known.Blurb), refused = Learn("Mystery fruit", null);
                    Keyless.On = delegate { return false; };
                    string note = Note("I love " + known.Name.ToLowerInvariant() + " so much", "Emo", null);
                    Keyless.On = delegate { return true; };
                    ForgetAsks();
                    sent = 0;
                    LearnWhenThin("Another topic");
                    for (int i = 0; i < 40 && sent == 0; i++) System.Threading.Thread.Sleep(50);
                    LearnWhenThin("Another topic");
                    System.Threading.Thread.Sleep(300);
                    if (learnt != 5 || refused != 0 || Facts("Mystery fruit").Length != 0 || note.IndexOf("It started in 1999.", StringComparison.Ordinal) < 0 || sent != 1)
                        throw new Exception("Topic knowledge went wrong: kept " + learnt + ", not well known kept " + refused + ", facts on her note " + (note.IndexOf("It started in 1999.", StringComparison.Ordinal) >= 0) + ", asks in a session " + sent);
                    checks.Add("PASS topic knowledge with stand-in services: a well known topic's facts, starts and keep-going lines kept in expansionLines' topics.txt and its facts on her note when they name it; a not well known one refused with nothing kept; one ask a session");
                }
                finally { Keyless.Send = sendWas; Keyless.On = onWas; Expansion.Folder = expansionWas; ForgetAsks(); }
                // Names grown with stand-in services, nothing sent: one ask at a time, gated or listed names left out, a refused
                // one dropped.
                Func<Keyless.Engine, string, string, string> growSendWas = Keyless.Send;
                Func<bool> growOnWas = Keyless.On;
                Func<string> growFolderWas = Expansion.Folder;
                string growRoot = Path.Combine(folder, "grown");
                List<string> asks = new List<string>();
                const string standIn = "zzstandinword";
                TwitchAloud.StandIn(standIn, true);
                try
                {
                    Expansion.Folder = delegate { return growRoot; };
                    Keyless.On = delegate { return true; };
                    foreach (Keyless.Engine one in Keyless.Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                    Topic parent = all[0];
                    string listed = all[1].Name;
                    Keyless.Send = delegate(Keyless.Engine one, string system, string asked)
                    {
                        lock (asks) asks.Add(asked);
                        if (asked.Contains("Name up to") && asked.Contains("last ten years")) return "{\"names\": [\"Bright Comet\", \"Made Up Thing\", \"" + standIn + " Show\", \"" + listed + "\"]}";
                        if (asked.Contains("Name up to") && asked.Contains("still to come out")) return "{\"names\": [\"Bright Comet\"]}";
                        if (asked.Contains("Name up to")) return "{\"names\": [\"Old Classic\"]}";
                        if (asked.Contains("Made Up Thing")) return "{\"well known\": [\"no\"]}";
                        string about = asked.Contains("Old Classic") ? "the classic" : "the comet one";
                        return "{\"well known\": [\"yes\"], \"facts\": [\"People love " + about + ".\", \"" + about + " won awards.\", \"" + about + " has a sequel.\"], \"starts\": [\"Seen " + about + "?\"], \"keeps going\": [\"What did you like about " + about + "?\"]}";
                    };
                    List<string> order = new List<string> { parent.Name };
                    List<string> steps = new List<string>();
                    for (int i = 0; i < 8; i++) { string did = Grow(order); if (did == null) break; steps.Add(did); }
                    string said = string.Join(" / ", steps.ToArray());
                    List<Topic> grownNames = All().FindAll(t => t.Blurb == parent.Name && (t.Name == "Bright Comet" || t.Name == "Old Classic"));
                    bool shaped = grownNames.Count == 2 && grownNames.TrueForAll(t => t.Heading == parent.Heading);
                    bool gatedOut = !asks.Exists(a => a.Contains(standIn + " Show")) && !All().Exists(t => t.Name.Contains(standIn));
                    bool dropped = !All().Exists(t => t.Name == "Made Up Thing") && GrownRows("dropped").Count == 1;
                    if (said != "asked recent under " + parent.Name + " / kept Bright Comet / dropped Made Up Thing / asked upcoming under " + parent.Name + " / asked top rated under " + parent.Name + " / kept Old Classic"
                        || !shaped || !gatedOut || !dropped || asks.Count != 6 || Facts("Bright Comet").Length < 3)
                        throw new Exception("Grown names went wrong: " + said + " | under its parent " + shaped + ", gated left out " + gatedOut + ", refused dropped " + dropped + ", asks " + asks.Count + ": " + string.Join(" || ", asks.ConvertAll(x => x.Length > 70 ? x.Substring(0, 70) : x).ToArray()) + " | pending " + string.Join(", ", GrownRows("pending").ToArray()) + " | dropped " + string.Join(", ", GrownRows("dropped").ToArray()));
                    // Only a plain no drops a name: well_known or a plain string reads as said, an answer cut short or without it
                    // as not said, so the name is asked again another time.
                    Func<string, string> read = delegate(string reply) { return WellKnown(reply, Blends.Kept(reply, new List<string> { "well known", "facts" })) ?? "unsaid"; };
                    string forms = string.Join(",", new[] { read("{\"well_known\": [\"yes\"], \"facts\": [\"A fact.\"]}"), read("{\"well known\": \"no\"}"), read("{\"facts\": [\"A fact.\"]}"), read("{\"well known\": [\"ye") });
                    if (forms != "yes,no,unsaid,unsaid") throw new Exception("Whether a name is well known was misread: " + forms + " (wanted yes, no, unsaid, unsaid)");
                    // The other side asks the free services too, her own brain only when none of them answers.
                    bool senpaiWas = Brain.SenpaiOn, airWas = Brain.OnAir;
                    Func<string, string, string> ownWas = Keyless.OwnBrain;
                    int own = 0, freeBefore = asks.Count;
                    try
                    {
                        Brain.SenpaiOn = true;
                        Brain.OnAir = false;
                        Keyless.OwnBrain = delegate { own++; return "{\"well known\": [\"yes\"], \"facts\": [\"Her own words on it.\"]}"; };
                        bool refusedThere;
                        Learn("Side topic", null, out refusedThere);
                        bool online = asks.Count == freeBefore + 1 && own == 0;
                        Keyless.Send = delegate { return null; };
                        foreach (Keyless.Engine one in Keyless.Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                        Learn("Other side topic", null, out refusedThere);
                        if (!online || own != 1 || Facts("Other side topic").Length != 1)
                            throw new Exception("The other side's asks didn't go to the free services first: free first " + online + ", her own brain " + own);
                    }
                    finally { Brain.SenpaiOn = senpaiWas; Brain.OnAir = airWas; Keyless.OwnBrain = ownWas; }
                    checks.Add("PASS grown names with stand-in services: recent, upcoming and top rated names asked under a topic one ask at a time, theirs first; a gated or already listed name never kept; each kept only once its knowledge ask says well known, then a topic under its parent's heading with its facts; a refused one dropped with a PROBLEM line; on the other side the free services are asked too, her own brain only when none answers");
                }
                finally { Keyless.Send = growSendWas; Keyless.On = growOnWas; Expansion.Folder = growFolderWas; TwitchAloud.StandIn(standIn, false); ForgetAsks(); }
                // Bringing one up: a long chat and an hour of pop-ins bring up at most one, under the gap; past it, one more.
                Func<DateTime> clockWas = Clock;
                Func<TimeSpan> gapWas = Gap;
                Func<int> wantingWas = Wanting, cutWas = WantingCut;
                DateTime at = new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
                try
                {
                    Clock = delegate { return at; };
                    Gap = delegate { return TimeSpan.FromHours(2); };
                    int wanting = 40;
                    Wanting = delegate { return wanting; };
                    WantingCut = delegate { return 15; };
                    ForgetRaised();
                    Random raiseDice = new Random(5);
                    int raised = 0;
                    string firstRaised = null;
                    for (int minute = 0; minute < 60; minute++)
                    {
                        at = at.AddMinutes(1);
                        for (int turn = 0; turn < 5; turn++) if (RaiseInTalk("Emo", null, raiseDice).Length > 0) raised++;
                        string line = Raise("Emo", null, raiseDice);
                        if (line != null) { raised++; firstRaised = firstRaised ?? line; }
                    }
                    int inHour = raised;
                    at = at.AddHours(2);
                    string later = Raise("Emo", null, raiseDice);
                    if (inHour != 1 || later == null)
                        throw new Exception("Bringing up her topics went wrong: " + inHour + " in a long chat and an hour of pop-ins, none past the gap " + (later == null));
                    // High wanting, any mood: 15% off two hours is 1h42m, so 1h45m on is due for her and not for a calm one.
                    at = at.AddMinutes(105);
                    bool calmDue = Due();
                    wanting = 85;
                    bool wantingDue = Due();
                    WantingCut = delegate { return 99; };
                    Gap = delegate { return TimeSpan.FromMinutes(20); };
                    TimeSpan floor = GapNow();
                    if (calmDue || !wantingDue || floor != TimeSpan.FromMinutes(15))
                        throw new Exception("High wanting didn't shorten the topic gap a little: calm due at 1h45m " + calmDue + ", wanting due " + wantingDue + ", the floor " + floor);
                    checks.Add("PASS her bringing up a topic: 300 chat turns and 60 pop-ins in an hour bring up one, never closer than the topic gap; past it she brings up another; high wanting in any mood takes topic gap wanting off it, never under 15 minutes");
                }
                finally { Clock = clockWas; Gap = gapWas; Wanting = wantingWas; WantingCut = cutWas; ForgetRaised(); }
            }
            finally
            {
                Kept = keptWas;
                Saved = savedWas;
                Save = saveWas;
                Forget();
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            }
        }
#endif

        private static int Weight(Dictionary<string, int> lean, string heading)
        {
            int weight;
            // A heading she leans to counts four times its weight, so most of her picks come from them.
            return lean != null && lean.TryGetValue(heading ?? "", out weight) ? Math.Max(0, weight) * 4 : 1;
        }
    }
}
