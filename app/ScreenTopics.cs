using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Their topics from what they do on screen, read through what is in front of her only, never the
    // browser's own files. Searches come from a results page's title; a private window or a skipped kind is never read.
    internal static class ScreenTopics
    {
        internal const string SkipName = "topics-skip.md";
        // Where a topic came from: their search; said to her and added by hand never fade.
        internal const string FromSearch = "search", FromSaid = "said", FromHand = "hand";
        internal const int FadeDays = 21;
        internal static string SkipFile;

        private static readonly string[] Private = { "InPrivate", "Incognito", "Private Browsing", "Private browsing", "Private window" };
        internal const string SkipStock = "# Never read\n\n>! A window whose title has any of these is never read for topics. One a line; add your own.\n\nbank\nbanking\nhealth\nmedical\ndoctor\npharmacy\nmail\ninbox\ngmail\noutlook\npassword\nsign in\nlog in\nlogin\n";

        // A results page's title and what was searched, once the browser's own name is off the end.
        private static readonly Regex[] Searches =
        {
            new Regex(@"^(?<q>.+?) - Google Search$", RegexOptions.IgnoreCase),
            new Regex(@"^(?<q>.+?) - Search$", RegexOptions.IgnoreCase),
            new Regex(@"^(?<q>.+?) at DuckDuckGo$", RegexOptions.IgnoreCase),
            new Regex(@"^(?<q>.+?) for sale \| eBay$", RegexOptions.IgnoreCase),
            new Regex(@"^(?<q>.+?) \| eBay$", RegexOptions.IgnoreCase),
            new Regex(@"^Amazon\.[a-z.]+ ?: ?(?<q>.+)$", RegexOptions.IgnoreCase),
            new Regex(@"^(?<q>.+?) - Search / X$", RegexOptions.IgnoreCase),
            new Regex(@"^reddit\.com: search results - (?<q>.+)$", RegexOptions.IgnoreCase)
        };
        private static readonly Regex Browser = new Regex(@"(\s+and \d+ more pages?)?(\s+-\s+(Personal|Work|Profile \d+))?\s+[-\u2014]\s+(Google Chrome|Mozilla Firefox|Microsoft\u200b? ?Edge|Brave|Opera|Vivaldi|Firefox)$", RegexOptions.IgnoreCase);

        internal static string SearchOf(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            string page = Browser.Replace(title.Trim(), "").Trim();
            foreach (Regex one in Searches)
            {
                Match found = one.Match(page);
                if (!found.Success) continue;
                string asked = Regex.Replace(found.Groups["q"].Value, @"\s+", " ").Trim().Trim('"', '\'');
                int words = asked.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                return asked.Length >= 2 && asked.Length <= 40 && words <= 5 ? asked : null;
            }
            return null;
        }

        // Never read: a private window, or a title with a word of theirs from the skip list.
        internal static bool Skipped(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return true;
            foreach (string one in Private) if (title.IndexOf(one, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (string word in SkipWords())
                if (Regex.IsMatch(title, @"(?<![\w])" + Regex.Escape(word) + @"(?![\w])", RegexOptions.IgnoreCase)) return true;
            return false;
        }

        private static List<string> SkipWords()
        {
            List<string> words = new List<string>();
            string file = SkipFile;
            string text = file != null && File.Exists(file) ? Notes.ReadAll(file) : SkipStock;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal) && !line.StartsWith(">", StringComparison.Ordinal)) words.Add(line);
            }
            return words;
        }

        internal static void LaySkip()
        {
            string file = SkipFile;
            if (file == null || File.Exists(file)) return;
            try { Notes.WriteAll(file, SkipStock); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        // Their posts and who they follow on X, read off their own profile and Following pages through her
        // eyes. Their account is the one on the sidebar's account button; another person's page is never read.
        internal const string FromPost = "post", FromFollow = "follow", LowName = "topics-low.md", ReadName = "topics-read.txt";
        internal static string LowFile, ReadFile;
        internal static Func<string> HandleKept = delegate { return null; };
        internal static Action<string> KeepHandle = delegate { };
        internal static Func<string, string, string> Ask = delegate(string system, string words) { string who; return Keyless.AskWith(system, words, out who); };
        internal const string LowStock = "# Kept low\n\n>! Their topics from a search, a post or a follow with any of these in the name aren't brought up unless they say them. One a line.\n\npolitics\npolitical\nelection\ngovernment\nparliament\ncongress\npresident\nprime minister\nwar\nwars\nmilitary\ninvasion\nnews\nworld news\nbreaking news\n";

        private static readonly Regex Following = new Regex(@"^People followed by .+? \(@(?<h>[A-Za-z0-9_]{1,15})\) / X$");
        private static readonly Regex Profile = new Regex(@"^(Posts with replies by )?.+? \(@(?<h>[A-Za-z0-9_]{1,15})\) / X$");
        private static readonly Regex HandleOnly = new Regex(@"^@(?<h>[A-Za-z0-9_]{1,15})$");
        private static readonly Regex AtHandle = new Regex(@"@(?<h>[A-Za-z0-9_]{1,15})");
        private static readonly Regex Counts = new Regex(@"^[\d.,KkM\s]+$");
        private static readonly Dictionary<string, DateTime> pageRead = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        internal const int PageMinutes = 10;

        // "profile" or "following" for an X page in front, with its account; null for any other page.
        internal static string PageOf(string title, out string handle)
        {
            handle = null;
            if (string.IsNullOrWhiteSpace(title)) return null;
            string page = Browser.Replace(title.Trim(), "").Trim();
            Match found = Following.Match(page);
            if (found.Success) { handle = found.Groups["h"].Value; return "following"; }
            found = Profile.Match(page);
            if (found.Success && !page.EndsWith("Search / X", StringComparison.Ordinal)) { handle = found.Groups["h"].Value; return "profile"; }
            return null;
        }

        // Worth a look: one of those pages, not skipped, and not read in the last ten minutes.
        internal static bool WantsPage(string title, DateTime now)
        {
            string handle;
            if (Skipped(title) || PageOf(title, out handle) == null) return false;
            lock (pageRead)
            {
                DateTime last;
                if (pageRead.TryGetValue(title, out last) && (now - last).TotalMinutes < PageMinutes) return false;
                pageRead[title] = now;
            }
            return true;
        }

        // Their account, from the account button at the foot of X's sidebar: a lone @name low on the left.
        internal static string HandleIn(List<ReadWord> phrases, Size page)
        {
            foreach (ReadWord one in phrases)
            {
                if (one.Box.X > page.Width * 0.3 || one.Box.Y < page.Height * 0.6) continue;
                Match found = HandleOnly.Match((one.Text ?? "").Trim());
                if (found.Success) return found.Groups["h"].Value;
            }
            return null;
        }

        // Each post of theirs on their profile: the lines under a header with their @name, until the next header.
        internal static List<string> PostsIn(List<string> lines, string handle)
        {
            List<string> posts = new List<string>();
            StringBuilder post = null;
            foreach (string raw in lines)
            {
                string line = (raw ?? "").Trim();
                Match header = AtHandle.Match(line);
                if (header.Success && line.Length <= 60 && !line.StartsWith("Replying to", StringComparison.OrdinalIgnoreCase))
                {
                    if (post != null && post.Length >= 12) posts.Add(post.ToString().Trim());
                    post = string.Equals(header.Groups["h"].Value, handle, StringComparison.OrdinalIgnoreCase) ? new StringBuilder() : null;
                    continue;
                }
                if (post == null || line.Length == 0 || Counts.IsMatch(line) || line.StartsWith("Replying to", StringComparison.OrdinalIgnoreCase)) continue;
                post.Append(line).Append(' ');
            }
            if (post != null && post.Length >= 12) posts.Add(post.ToString().Trim());
            return posts;
        }

        // Each account on their Following page: its name, @name and bio, from one @name to the line before the next.
        internal static List<string> FollowsIn(List<string> lines, string handle)
        {
            List<string> found = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                Match at = AtHandle.Match(lines[i] ?? "");
                if (!at.Success || string.Equals(at.Groups["h"].Value, handle, StringComparison.OrdinalIgnoreCase)) continue;
                string name = lines[i].Substring(0, at.Index).Trim();
                if (name.Length == 0 && i > 0) name = lines[i - 1].Trim();
                StringBuilder bio = new StringBuilder();
                for (int j = i + 1; j < lines.Count; j++)
                {
                    string next = (lines[j] ?? "").Trim();
                    if (AtHandle.IsMatch(next) || (j + 1 < lines.Count && HandleOnly.IsMatch((lines[j + 1] ?? "").Trim()))) break;
                    if (next == "Following" || next == "Follows you" || next == "Follow" || next.Length == 0) continue;
                    bio.Append(next).Append(' ');
                }
                found.Add(name + " @" + at.Groups["h"].Value + (bio.Length > 0 ? ": " + bio.ToString().Trim() : ""));
            }
            return found;
        }

        internal const string PostAsk = "From one social media post, name up to three topics it is about (short common names, like a hobby, game, show, team, "
            + "food or cause) and the writer's stance on each: for, against or neither. Reply with only a JSON object and nothing else: "
            + "\"topics\" a list of objects each with \"name\" and \"stance\".";
        internal const string FollowAsk = "These are accounts someone follows, each its name and bio. Name up to five topics they are about (short common names, "
            + "like a hobby, game, show, team, food or cause), only ones several share or one names plainly. Reply with only a JSON object and nothing "
            + "else: \"topics\" a list of objects each with \"name\" and \"stance\" set to neither.";

        // Topic and stance pairs out of a reply; nothing for one that can't be read.
        internal static List<KeyValuePair<string, string>> TopicsIn(string reply)
        {
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(reply)) return found;
            foreach (Match one in Regex.Matches(reply, "\"name\"\\s*:\\s*\"(?<n>[^\"]{2,40})\"\\s*,\\s*\"stance\"\\s*:\\s*\"(?<s>for|against|neither)\"", RegexOptions.IgnoreCase))
                if (found.Count < 5) found.Add(new KeyValuePair<string, string>(one.Groups["n"].Value.Trim(), one.Groups["s"].Value.ToLowerInvariant()));
            return found;
        }

        // A page of theirs read: its posts or follows each sent once (only their text), their topics counted. How many counted.
        internal static int ReadPage(string title, List<ReadWord> phrases, Size size, DateTime today)
        {
            string handle, kind = PageOf(title, out handle);
            if (kind == null || phrases == null) return 0;
            string seen = HandleIn(phrases, size);
            if (seen != null && !string.Equals(seen, HandleKept(), StringComparison.Ordinal)) KeepHandle(seen);
            string own = seen ?? HandleKept();
            if (own == null || !string.Equals(own, handle, StringComparison.OrdinalIgnoreCase)) return 0;
            // The page's own column only: her sidebar and its account button are left out.
            List<string> lines = phrases.FindAll(one => one.Box.X >= size.Width * 0.22 && one.Box.X < size.Width * 0.68).ConvertAll(one => one.Text ?? "");
            int counted = 0;
            if (kind == "profile")
                foreach (string post in PostsIn(lines, own))
                {
                    if (!FirstRead(post)) continue;
                    foreach (KeyValuePair<string, string> topic in TopicsIn(Ask(PostAsk, post))) { Topics.FromScreen(topic.Key, FromPost, today, topic.Value); Leaned(topic.Key, topic.Value); counted++; }
                }
            else
            {
                List<string> fresh = FollowsIn(lines, own).FindAll(FirstRead);
                if (fresh.Count > 0)
                    foreach (KeyValuePair<string, string> topic in TopicsIn(Ask(FollowAsk, string.Join("\n", fresh.ToArray())))) { Topics.FromScreen(topic.Key, FromFollow, today, "neither"); counted++; }
            }
            return counted;
        }

        // A post for or against something leans their % for it (liked from 26%, disliked under -25%); a mean one weighs more,
        // as with her. Their own setting on the Topics page stays theirs.
        internal const double ForStart = 40, AgainstStart = -30, ForStep = 10, AgainstStep = -15;

        internal static void Leaned(string name, string stance)
        {
            if (stance == "for") Fields.Leaned(Fields.Topic, Fields.Yours, name, ForStart, ForStep);
            else if (stance == "against") Fields.Leaned(Fields.Topic, Fields.Yours, name, AgainstStart, AgainstStep);
        }

        // Once each: a short hash of what was read is kept, never the text.
        private static bool FirstRead(string text)
        {
            string key;
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);
            lock (pageRead)
            {
                List<string> kept = new List<string>();
                try { if (ReadFile != null && File.Exists(ReadFile)) kept.AddRange(File.ReadAllLines(ReadFile)); }
                catch (IOException) { }
                if (kept.Contains(key)) return false;
                kept.Add(key);
                if (kept.Count > 2000) kept.RemoveRange(0, kept.Count - 2000);
                try { if (ReadFile != null) File.WriteAllLines(ReadFile, kept.ToArray()); }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                return true;
            }
        }

        // News, politics and wars kept low: a topic of theirs naming one is brought up only once they've said it.
        internal static bool Low(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string text = LowFile != null && File.Exists(LowFile) ? Notes.ReadAll(LowFile) : LowStock;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string word = raw.Trim();
                if (word.Length == 0 || word.StartsWith("#", StringComparison.Ordinal) || word.StartsWith(">", StringComparison.Ordinal)) continue;
                if (Regex.IsMatch(name, @"(?<![\w])" + Regex.Escape(word) + @"(?![\w])", RegexOptions.IgnoreCase)) return true;
            }
            return false;
        }

        internal static void LayLow()
        {
            string file = LowFile;
            if (file == null || File.Exists(file)) return;
            try { Notes.WriteAll(file, LowStock); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        // What is in front, looked at now and then: a search there is one of their topics, by her list's name where she
        // has one. True when it counted.
        internal static bool Look(string title, DateTime today)
        {
            if (Skipped(title)) return false;
            string asked = SearchOf(title);
            if (asked == null) return false;
            List<Topics.Topic> named = Topics.Named(asked, Topics.All());
            if (named.Count > 0) foreach (Topics.Topic one in named) Topics.FromScreen(one.Name, FromSearch, today);
            else Topics.FromScreen(asked, FromSearch, today);
            return true;
        }

        // The window in front may be read for topics: she isn't quiet, it is on the screen watched, and it isn't one of the
        // programs she is told never to watch.
        internal static bool MayRead(Sight front, bool quiet)
        {
            return !quiet && front != null && !SysLines.Skipped(front.Program, front.Title);
        }

#if CHECKS
        // A results page's search read off its title; never a private window or a skipped kind; a search joins their
        // topics on its second day; one left three weeks goes, and one they said themselves stays.
        internal static void Check(List<string> checks)
        {
            string keptWas = SysLines.Kept;
            try
            {
                SysLines.Kept = Path.Combine(Path.GetTempPath(), "capri-check-screen-topics", SysLines.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(SysLines.Kept));
                SysLines.Write(true);
                string stock = File.ReadAllText(SysLines.Kept);
                File.WriteAllText(SysLines.Kept, System.Text.RegularExpressions.Regex.Replace(stock, "(?m)^(" + System.Text.RegularExpressions.Regex.Escape(SysLines.ExcludedKey) + ":)[ \t]*\r?$", "$1 chrome"));
                Sight chrome = new Sight { Title = "cozy farming games - Google Search - Google Chrome", Program = "chrome" };
                Sight firefox = new Sight { Title = "mechanical keyboards at DuckDuckGo - Mozilla Firefox", Program = "firefox" };
                if (MayRead(chrome, false) || !MayRead(firefox, false) || MayRead(firefox, true) || MayRead(null, false))
                    throw new Exception("Their searches were read past Watch my screen's limits: never-watch " + MayRead(chrome, false) + ", allowed " + MayRead(firefox, false) + ", quiet " + MayRead(firefox, true) + ", another screen " + MayRead(null, false));
                checks.Add("PASS their searches and posts keep to Watch my screen's limits: a program on the never-watch list, a quiet spell or another screen is never read");
            }
            finally
            {
                SysLines.Kept = keptWas;
                try { Directory.Delete(Path.Combine(Path.GetTempPath(), "capri-check-screen-topics"), true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            string[,] titles =
            {
                { "cozy farming games - Google Search - Google Chrome", "cozy farming games" },
                { "mechanical keyboards at DuckDuckGo - Mozilla Firefox", "mechanical keyboards" },
                { "lego technic for sale | eBay and 2 more pages - Personal - Microsoft" + "\u200b" + " Edge", "lego technic" },
                { "Amazon.com : sourdough starter - Brave", "sourdough starter" },
                { "retro handhelds - Search / X - Google Chrome", "retro handhelds" },
                { "Inbox (3) - someone - Gmail - Google Chrome", null },
                { "A video about trains - YouTube - Google Chrome", null }
            };
            List<string> wrong = new List<string>();
            for (int i = 0; i < titles.GetLength(0); i++)
            {
                string read = Skipped(titles[i, 0]) ? null : SearchOf(titles[i, 0]);
                if (read != titles[i, 1]) wrong.Add(titles[i, 0] + " read as " + (read ?? "nothing"));
            }
            if (!Skipped("knitting patterns - Google Search - Incognito - Google Chrome") || !Skipped("my bank - Google Search - Google Chrome")) wrong.Add("a private window or a skipped kind was read");
            if (wrong.Count > 0) throw new Exception("Their searches read wrongly: " + string.Join(" | ", wrong.ToArray()));
            Func<List<string>> theirsWas = Topics.Theirs;
            Action saveWas = Topics.SaveTheirs;
            List<string> rows = new List<string> { "chess|3||yes|" + FromHand };
            try
            {
                Topics.Theirs = delegate { return rows; };
                Topics.SaveTheirs = delegate { };
                DateTime day = new DateTime(2026, 3, 1);
                Look("zzsearched thing - Google Search - Google Chrome", day);
                Look("zzsearched thing - Google Search - Google Chrome", day);
                bool once = rows.Exists(row => row.StartsWith("zzsearched thing|1|") && row.Contains("|no|" + FromSearch));
                Look("zzsearched thing - Google Search - Google Chrome", day.AddDays(1));
                bool joined = rows.Exists(row => row.StartsWith("zzsearched thing|2|") && row.Contains("|yes|" + FromSearch));
                int gone = Topics.FadeScreen(day.AddDays(1 + FadeDays + 1));
                bool faded = gone == 1 && !rows.Exists(row => row.StartsWith("zzsearched thing|")) && rows.Exists(row => row.StartsWith("chess|"));
                if (!once || !joined || !faded) throw new Exception("A search didn't count once a day, join on its second day and fade after three weeks while one added by hand stayed: " + string.Join(" / ", rows.ToArray()));
            }
            finally { Topics.Theirs = theirsWas; Topics.SaveTheirs = saveWas; }
            // Each topic's growth in its own file: kept while it applies, gone a month after; a corrected topic isn't counted.
            if (!Topics.Corrected("no not chess, I meant checkers", "chess") || Topics.Corrected("no not chess, I meant checkers", "checkers") || !Topics.Corrected("I didn't mean chess", "chess") || Topics.Corrected("I love chess", "chess"))
                throw new Exception("A topic they corrected themselves on was counted, or one they meant wasn't.");
            Func<string> folderWas = Expansion.Folder;
            Func<List<string>> theirsBack = Topics.Theirs;
            Action saveBack = Topics.SaveTheirs;
            Func<string, string[]> savedWas = Topics.Saved;
            string root = Path.Combine(Path.GetTempPath(), "capri-topic-items-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, Topics.ItemFolder));
                Expansion.Folder = delegate { return root; };
                List<string> theirs = new List<string> { "kept topic|3||yes|" + FromHand };
                Topics.Theirs = delegate { return theirs; };
                Topics.SaveTheirs = delegate { };
                Topics.Saved = delegate { return new string[0]; };
                Expansion.AddNamed(Topics.ItemOf("kept topic"), "facts", new[] { "A fact." });
                Expansion.AddNamed(Topics.ItemOf("old topic"), "facts", new[] { "Old fact." });
                DateTime day = new DateTime(2026, 3, 1);
                Topics.TidyItems(day);
                bool read = Topics.Facts("kept topic").Length == 1;
                Topics.TidyItems(day.AddDays(Topics.ItemKeepDays + 2));
                bool kept = File.Exists(Path.Combine(root, Topics.ItemOf("kept topic") + ".txt")), went = !File.Exists(Path.Combine(root, Topics.ItemOf("old topic") + ".txt"));
                if (!read || !kept || !went) throw new Exception("A topic's own growth file wasn't read, kept while it applied, or cleaned out a month after it stopped: read " + read + ", kept " + kept + ", went " + went);
            }
            finally
            {
                Expansion.Folder = folderWas; Topics.Theirs = theirsBack; Topics.SaveTheirs = saveBack; Topics.Saved = savedWas;
                try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            checks.Add("PASS each topic's growth is its own file, read for it, kept while it is hers, theirs or disliked and cleaned out a month after it no longer is; a topic they correct themselves on isn't counted");
            // Their posts and follows: only on their own pages, their account from the sidebar; each post once; news kept low.
            Func<List<string>> rowsWas = Topics.Theirs;
            Action keepWas = Topics.SaveTheirs;
            Func<string, string, string> askWas = Ask;
            Func<string> handleWas = HandleKept;
            Action<string> keepHandleWas = KeepHandle;
            string readWas = ReadFile;
            string readTemp = Path.Combine(Path.GetTempPath(), "capri-topics-read-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
            List<string> postRows = new List<string>();
            List<string> sent = new List<string>();
            string mine = null;
            try
            {
                Topics.Theirs = delegate { return postRows; };
                Topics.SaveTheirs = delegate { };
                ReadFile = readTemp;
                HandleKept = delegate { return mine; };
                KeepHandle = delegate(string seenHandle) { mine = seenHandle; };
                Ask = delegate(string system, string words)
                {
                    sent.Add(words);
                    if (system == FollowAsk) return "{\"topics\":[{\"name\":\"Warhammer\",\"stance\":\"neither\"}]}";
                    return words.IndexOf("election", StringComparison.Ordinal) >= 0 ? "{\"topics\":[{\"name\":\"election news\",\"stance\":\"against\"}]}"
                        : "{\"topics\":[{\"name\":\"miniature painting\",\"stance\":\"for\"}]}";
                };
                Size size = new Size(1200, 900);
                Func<string, int, int, ReadWord> at = delegate(string text, int x, int y) { return new ReadWord { Text = text, Box = new Rectangle(x, y, 200, 20) }; };
                List<ReadWord> profile = new List<ReadWord>
                {
                    at("Yuno @yunotest \u00b7 2h", 400, 200), at("Finished painting my whole army tonight, so happy with it", 400, 222), at("12 3 45", 400, 244),
                    at("Someone @other \u00b7 3h", 400, 270), at("A post that isn't theirs at all, reposted", 400, 292),
                    at("Yuno @yunotest \u00b7 5h", 400, 320), at("Sick of hearing about the election every day", 400, 342),
                    at("@yunotest", 40, 820)
                };
                DateTime day = new DateTime(2026, 3, 1);
                int someone = ReadPage("Someone Else (@other) / X - Google Chrome", profile, size, day);
                int first = ReadPage("Yuno (@yunotest) / X - Google Chrome", profile, size, day), again = ReadPage("Yuno (@yunotest) / X - Google Chrome", profile, size, day.AddDays(1));
                bool handled = mine == "yunotest" && someone == 0 && first == 2 && again == 0 && sent.Count == 2 && !sent.Exists(one => one.IndexOf("isn't theirs", StringComparison.Ordinal) >= 0 || one.IndexOf("yunotest", StringComparison.Ordinal) >= 0);
                bool stanced = postRows.Exists(row => row.StartsWith("miniature painting|1|") && row.EndsWith("|" + FromPost + "|for"))
                    && Fields.Level(Fields.Topic, Fields.Yours, "miniature painting", 0) >= Fields.MildZone && Fields.Level(Fields.Topic, Fields.Yours, "election news", 0) < -Fields.MildZone;
                List<ReadWord> follows = new List<ReadWord> { at("Mini Painter", 400, 200), at("@minipainter", 400, 222), at("Following", 900, 210), at("Paints Warhammer and tabletop minis", 400, 244), at("@yunotest", 40, 820) };
                int followed = ReadPage("People followed by Yuno (@yunotest) / X - Google Chrome", follows, size, day);
                bool follow = followed == 1 && sent.Count == 3 && sent[2].IndexOf("Mini Painter @minipainter: Paints Warhammer", StringComparison.Ordinal) >= 0 && postRows.Exists(row => row.StartsWith("Warhammer|1|") && row.Contains("|" + FromFollow));
                postRows.Add("world news today|3|2026-03-01|yes|" + FromPost);
                postRows.Add("war films|3|2026-03-01|yes|" + FromSaid);
                string[] flagged = Topics.TheirFlagged();
                bool low = Low("election news") && !Low("miniature painting") && Array.IndexOf(flagged, "world news today") < 0 && Array.IndexOf(flagged, "war films") >= 0;
                postRows.RemoveAll(row => row.StartsWith("world news today|") || row.StartsWith("war films|"));
                ReadPage("Yuno (@yunotest) / X - Google Chrome", new List<ReadWord> { at("Yuno @yunotest \u00b7 1m", 400, 200), at("Another painting night, the sergeant this time", 400, 222) }, size, day.AddDays(1));
                bool joined = postRows.Exists(row => row.StartsWith("miniature painting|2|") && row.Contains("|yes|")) && Array.IndexOf(Topics.TheirFlagged(), "miniature painting") >= 0;
                bool faded = Topics.FadeScreen(day.AddDays(1 + FadeDays + 1)) >= 2 && !postRows.Exists(row => row.StartsWith("Warhammer|"));
                string kind, h;
                kind = PageOf("Yuno (@yunotest) / X", out h);
                bool pages = kind == "profile" && h == "yunotest" && PageOf("People followed by Yuno (@yunotest) / X", out h) == "following" && PageOf("retro handhelds - Search / X", out h) == null
                    && PageOf("Home / X", out h) == null;
                if (!handled || !stanced || !follow || !low || !joined || !faded || !pages)
                    throw new Exception("Their posts and follows weren't read only on their own pages, once each, or kept as asked: handled " + handled + ", stance " + stanced + ", follows " + follow + ", kept low " + low + ", joined " + joined + ", faded " + faded + ", pages " + pages);
            }
            finally
            {
                Topics.Theirs = rowsWas; Topics.SaveTheirs = keepWas; Ask = askWas; HandleKept = handleWas; KeepHandle = keepHandleWas; ReadFile = readWas;
                try { File.Delete(readTemp); } catch (IOException) { }
            }
            checks.Add("PASS their posts and follows on X: read only on their own profile and Following pages (their account from the sidebar's button), each post or account sent once and only its text, its topics joining on their second day with their stance leaning their % (for to liked, against to disliked), fading after three weeks; news, politics and wars kept low");
            checks.Add("PASS their searches: read off a results page's title (Google, DuckDuckGo, eBay, Amazon, X), never a private window or a kind in topics-skip.md, nor a page that isn't a search; one joins their topics on its second day and fades three weeks after it was last seen, while one added by hand stays");
        }
#endif
    }
}
