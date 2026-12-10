using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Her day with them as kinds of moment, never their words, kept for her journal. A moment with anything personal in it
    // (an address, a number, a link, a mail) is left out, since her journal goes to the free brains.
    internal static class DayWithYou
    {
        internal const string FileName = "day-with-you.txt";
        internal static string File;
        private static readonly object gate = new object();
        // A day's worth at most; a busy day keeps its first ones.
        private const int Most = 300;

        // Her tools that are time spent together, by what it was.
        private static readonly Dictionary<string, string> Together = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "mini_game", "we played a game together" }, { "game_notes", "we played a game together" }, { "gaming_mode", "we played a game together" },
            { "play_music", "we listened to music" }, { "playlist", "we listened to music" }, { "mini_player", "we listened to music" },
            { "watch_along", "we watched something together" },
            { "draw", "I drew something for them" }, { "animate", "I drew something for them" },
            { "workspace", "we worked on a project together" }, { "files", "we worked on a project together" }, { "check_writing", "we worked on a project together" },
            { "run_terminal", "we worked on a project together" }, { "terminal_job", "we worked on a project together" }, { "use_computer", "we worked on a project together" },
            { "stream", "we streamed together" }, { "twitch_live", "we streamed together" },
            { "remind", "I helped them keep on track" }, { "routine", "I helped them keep on track" }, { "stopwatch", "I helped them keep on track" }
        };

        private static readonly Regex Personal = new Regex(@"\d{4,}|@|https?:|www\.|\b\d+\s+\w+\s+(street|st|road|rd|avenue|ave|drive|dr|lane|ln|court|ct|place|pl|crescent|cres|way)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }

        // Something they did to her, and whether she liked it.
        internal static void Act(string act, int worth)
        {
            if (string.IsNullOrWhiteSpace(act)) return;
            Add("they " + act.Trim() + (worth > 0 ? ", and I liked it" : worth < 0 ? ", and I didn't like it" : ""));
        }

        // One of her tools run for them, when it is time spent together.
        internal static void Tool(string tool)
        {
            string together;
            if (tool != null && Together.TryGetValue(tool, out together)) Add(together);
        }

        internal static bool Private(string text) { return text == null || Personal.IsMatch(text); }

        private static void Add(string what)
        {
            if (File == null || Private(what)) return;
            string line = Today + "\t" + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture) + "\t" + what.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ') + "\t" + Feeling(Mood.Band);
            lock (gate)
            {
                try
                {
                    List<string> kept = Read();
                    // The same moment back to back is one moment.
                    if (kept.Count > 0 && Same(kept[kept.Count - 1], line)) return;
                    if (kept.Count >= Most) return;
                    kept.Add(line);
                    Directory.CreateDirectory(Path.GetDirectoryName(File));
                    System.IO.File.WriteAllLines(File, kept.ToArray(), new UTF8Encoding(false));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // Her willing band as a feeling.
        private static string Feeling(string band)
        {
            switch (band)
            {
                case "devoted": return "devoted";
                case "warm": return "warm";
                case "steady": return "settled";
                case "hesitant": return "unsure";
                case "reluctant": return "put off";
                default: return "hurt";
            }
        }

        private static bool Same(string a, string b)
        {
            string[] x = a.Split('\t'), y = b.Split('\t');
            return x.Length == 4 && y.Length == 4 && x[2] == y[2] && x[1] == y[1];
        }

        // Today's lines; an earlier day's are let go.
        private static List<string> Read()
        {
            List<string> kept = new List<string>();
            if (File == null || !System.IO.File.Exists(File)) return kept;
            string today = Today + "\t";
            foreach (string one in System.IO.File.ReadAllLines(File, Encoding.UTF8))
                if (one.StartsWith(today, StringComparison.Ordinal) && one.Split('\t').Length == 4) kept.Add(one);
            return kept;
        }

        // Today's moments as her journal reads them: "14:05 they petted me, and I liked it (she was warm)".
        internal static string[] Moments
        {
            get
            {
                lock (gate)
                {
                    try
                    {
                        List<string> said = new List<string>();
                        foreach (string one in Read())
                        {
                            string[] cells = one.Split('\t');
                            said.Add(cells[1] + " " + cells[2] + " (I felt " + cells[3] + ")");
                        }
                        return said.ToArray();
                    }
                    catch (IOException) { return new string[0]; }
                    catch (UnauthorizedAccessException) { return new string[0]; }
                }
            }
        }
    }
}

#if CHECKS
namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her day's moments: a liked and a disliked act and a game together are kept as kinds, a tool that isn't time
        // together and anything personal are left out, the same moment twice in a minute is one, and yesterday's go.
        private void SmokeDayWithYou(List<string> checks, string output)
        {
            string was = DayWithYou.File;
            string file = Path.Combine(output, "day-with-you", DayWithYou.FileName);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "2001-01-01\t10:00\tthey petted me, and I liked it\twarm\n");
                DayWithYou.File = file;
                DayWithYou.Act("petted me", 3);
                DayWithYou.Act("petted me", 3);
                DayWithYou.Act("insulted me", -2);
                DayWithYou.Tool("mini_game");
                DayWithYou.Tool("open_app");
                DayWithYou.Act("sent me to 12 Smith Street", 1);
                DayWithYou.Act("mailed me@there.com", 1);
                string[] moments = DayWithYou.Moments;
                string all = string.Join(" | ", moments);
                if (moments.Length != 3 || !moments[0].Contains("they petted me, and I liked it (I felt ") || !moments[1].Contains("they insulted me, and I didn't like it")
                    || !moments[2].Contains("we played a game together") || all.Contains("Smith") || all.Contains("@") || File.ReadAllText(file).Contains("2001-01-01"))
                    throw new Exception("Her day's moments went wrong: " + all);
                checks.Add("PASS her day's moments: liked and disliked acts and a game together kept as kinds with how she felt, the same moment twice in a minute kept once, a tool that isn't time together left out, an address and a mail left out, yesterday's let go");
            }
            finally { DayWithYou.File = was; }
        }
    }
}
#endif
