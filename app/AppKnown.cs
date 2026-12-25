using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // Apps she learns, named by the program's product name, never the window title. After two days in front, one ask
    // keeps its facts in expansionLines' apps folder for every model. Nothing tidies that folder.
    internal static class AppKnown
    {
        internal const string Folder = "apps";
        private const string SeenFile = "seen.md";
        private static readonly HashSet<string> asked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object gate = new object();
        private static DateTime lastAsk = DateTime.MinValue;
        private static bool asking;
        internal static Func<string, string> Ask = delegate(string words) { string who; return Topics.AskFree(words, out who); };

        // The product name of the program's file; Windows' own programs give their description instead, as their product
        // is Windows itself. The file's name with neither. Marks and spare spaces dropped.
        internal static string Name(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string name = null;
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                name = info.ProductName;
                if (name != null && Regex.IsMatch(name, @"Windows.{0,4}Operating System", RegexOptions.IgnoreCase)) name = info.FileDescription;
            }
            catch (FileNotFoundException) { }
            catch (ArgumentException) { }
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);
            name = Regex.Replace(Regex.Replace(name ?? "", @"[\u00ae\u2122\u00a9]|\(R\)|\(TM\)", ""), @"\s+", " ").Trim();
            return name.Length < 2 || name.Length > 60 ? null : name;
        }

        internal static string Of(Sight front)
        {
            if (front == null || front.Window == IntPtr.Zero) return null;
            int id;
            Native.GetWindowThreadProcessId(front.Window, out id);
            return id == 0 ? null : Name(Hands.ProgramPath(id));
        }

        internal static string ItemOf(string name) { return Path.Combine(Folder, Regex.Replace(name ?? "", @"[^\w\- ]", "").Trim()); }

        internal static string[] Facts(string name) { return string.IsNullOrEmpty(name) ? new string[0] : Expansion.LinesNamed(ItemOf(name), "facts"); }

        // Her own windows, a private window and a gated name are never counted, asked or kept.
        internal static bool Skipped(string name, string title)
        {
            return string.IsNullOrEmpty(name) || name.IndexOf("DesktopNeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Capri", StringComparison.OrdinalIgnoreCase) >= 0 || ScreenTopics.Skipped(title ?? "") || Topics.Gated(name);
        }

        // Counted a day at a time in apps\seen.md ("name|days|last day"); on its second day, asked once a session, one ask a
        // minute, with Better conversations on. True when it was counted.
        internal static bool Seen(string name, string title, DateTime today)
        {
            if (Skipped(name, title)) return false;
            string folder = Root();
            if (folder == null) return false;
            string file = Path.Combine(folder, SeenFile), day = today.ToString("yyyy-MM-dd");
            int days = 0;
            lock (gate)
            {
                List<string> rows = File.Exists(file) ? new List<string>(Notes.ReadLines(file)) : new List<string>();
                int at = rows.FindIndex(row => row.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase));
                string[] parts = at < 0 ? new[] { name, "0", "" } : rows[at].Split('|');
                if (parts.Length < 3) parts = new[] { name, "0", "" };
                int.TryParse(parts[1], out days);
                if (parts[2] != day)
                {
                    days++;
                    string made = parts[0] + "|" + days + "|" + day;
                    if (at < 0) rows.Add(made); else rows[at] = made;
                    Directory.CreateDirectory(folder);
                    Notes.WriteAll(file, string.Join("\n", rows.ToArray()) + "\n");
                }
            }
            if (days >= 2) LearnWhenThin(name);
            return true;
        }

        internal static int Days(string name)
        {
            string folder = Root();
            if (folder == null || !File.Exists(Path.Combine(folder, SeenFile))) return 0;
            foreach (string row in Notes.ReadLines(Path.Combine(folder, SeenFile)))
            {
                string[] parts = row.Split('|');
                int days;
                if (parts.Length >= 3 && string.Equals(parts[0], name, StringComparison.OrdinalIgnoreCase) && int.TryParse(parts[1], out days)) return days;
            }
            return 0;
        }

        private static string Root()
        {
            Func<string> root = Expansion.Folder;
            string folder = root == null ? null : root();
            return string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, Folder);
        }

        internal static void LearnWhenThin(string name)
        {
            if (!Keyless.On() || Facts(name).Length >= 3) return;
            lock (gate)
            {
                if (asking || asked.Contains(name) || Topics.Now() - lastAsk < TimeSpan.FromMinutes(1)) return;
                asked.Add(name);
                asking = true;
                lastAsk = Topics.Now();
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { Learn(name); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                finally { lock (gate) asking = false; }
            });
        }

        internal static string Words(string name)
        {
            return "The app: " + name + ", a program on their PC.\n" +
                "First say whether it is well known enough to talk about: it has a wiki page or many reviews. Then give plain facts " +
                "about it, what people do in it, and short lines a cheeky friend might say to start a chat about it or to keep one " +
                "going. One sentence each, no links, no lists inside a line, nothing rude.\n\n" +
                "Reply with only a JSON object and nothing else: \"well known\" with [\"yes\"] or [\"no\"], \"facts\" with five facts, " +
                "\"uses\" with five things people do in it, \"starts\" with five lines, \"keeps going\" with five lines.\n";
        }

        // One ask; nothing kept when the reply says it isn't well known. How many lines were kept.
        internal static int Learn(string name)
        {
            string reply = Ask(Words(name));
            if (reply == null) return 0;
            Dictionary<string, string[]> kept = Blends.Kept(reply, new List<string> { "well known", "facts", "uses", "starts", "keeps going" });
            string known = Topics.WellKnown(reply, kept);
            if (known != "yes")
            {
                DesktopNeon.Brain.Log("PROBLEM", -1, "Apps: " + name + (known == "no" ? " isn't well known enough to talk about; nothing kept." : ": the reply didn't say whether it is well known; asked again another session."));
                return 0;
            }
            string folder = Root();
            if (folder == null) return 0;
            Directory.CreateDirectory(folder);
            int added = 0;
            foreach (string part in new[] { "facts", "uses", "starts", "keeps going" })
            {
                string[] lines;
                if (kept.TryGetValue(part, out lines)) added += Expansion.AddNamed(ItemOf(name), part, lines);
            }
            DesktopNeon.Brain.Log("conversations", -1, "Apps: " + added + " new line(s) about " + name);
            return added;
        }

        private static readonly Random dice = new Random();

        // For a glance: two or three of the app's facts as background, the screen winning; "" when none is known.
        internal static string Background(string name)
        {
            List<string> facts = new List<string>(Facts(name));
            if (facts.Count == 0) return "";
            List<string> picked = new List<string>();
            lock (dice) while (facts.Count > 0 && picked.Count < 3) { int i = dice.Next(facts.Count); picked.Add(facts[i]); facts.RemoveAt(i); }
            return "\n(What you know about " + name + ", only as background: " + string.Join(" ", picked.ToArray()) + " What is on the screen wins over this.)";
        }

#if CHECKS
        // Named by product, never the title; her own and private windows skipped; counted once a day; a well-known app's facts
        // kept and given to a glance as background; one not well known keeps nothing; the topics tidy never touches apps.
        internal static void Check(List<string> checks)
        {
            string notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
            string named = Name(notepad), plain = Name(@"C:\nowhere\Foo Bar.exe");
            if (named == null || named.IndexOf("Operating System", StringComparison.OrdinalIgnoreCase) >= 0 || plain != "Foo Bar")
                throw new Exception("An app was named wrongly: notepad as " + (named ?? "nothing") + ", a file with no version as " + (plain ?? "nothing"));
            if (!Skipped("DesktopNeon", "Settings") || !Skipped("Google Chrome", "news - Google Search - Incognito - Google Chrome") || Skipped("Blender", "untitled.blend - Blender"))
                throw new Exception("Her own window or a private one was counted as an app, or an ordinary one was skipped.");
            Func<string> folderWas = Expansion.Folder;
            Func<string, string> askWas = Ask;
            string root = Path.Combine(Path.GetTempPath(), "neon-apps-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(root);
                Expansion.Folder = delegate { return root; };
                int asks = 0;
                Ask = delegate(string words)
                {
                    asks++;
                    return words.Contains("Zzblend") ? "{\"well known\": [\"yes\"], \"facts\": [\"Zzblend is a 3D tool.\", \"Zzblend is free.\", \"Zzblend renders with Cycles.\"], \"uses\": [\"Modelling.\"], \"starts\": [\"Sculpting again?\"], \"keeps going\": [\"More polygons.\"]}"
                        : "{\"well known\": [\"no\"]}";
                };
                DateTime day = new DateTime(2026, 3, 1);
                Seen("Zzblend", "a.blend - Zzblend", day);
                Seen("Zzblend", "a.blend - Zzblend", day);
                int first = Days("Zzblend");
                int kept = Learn("Zzblend"), refused = Learn("Zzunknown");
                Seen("Zzblend", "a.blend - Zzblend", day.AddDays(1));
                string background = Background("Zzblend");
                if (first != 1 || Days("Zzblend") != 2 || kept < 3 || refused != 0 || Facts("Zzunknown").Length != 0 || background.IndexOf("Zzblend is", StringComparison.Ordinal) < 0
                    || background.IndexOf("What is on the screen wins over this.", StringComparison.Ordinal) < 0 || Background("Zzunknown") != "")
                    throw new Exception("An app wasn't counted once a day, learned, refused when not well known, or given as background: days " + first + "/" + Days("Zzblend") + ", kept " + kept + ", refused " + refused + ", " + background);
                Directory.CreateDirectory(Path.Combine(root, Topics.ItemFolder));
                Topics.TidyItems(day.AddDays(Topics.ItemKeepDays + 40));
                if (Facts("Zzblend").Length < 3) throw new Exception("App knowledge faded with the topics tidy.");
                checks.Add("PASS apps she learns: named by product (" + named + "), her own and private windows skipped, counted once a day, a well-known app's facts kept for good and given to a glance as background, one not well known keeps nothing");
            }
            finally
            {
                Expansion.Folder = folderWas;
                Ask = askWas;
                ForgetAsks();
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }
#endif

        // For the checks: a new session's asks.
        internal static void ForgetAsks() { lock (gate) { asked.Clear(); asking = false; lastAsk = DateTime.MinValue; } }
    }
}
