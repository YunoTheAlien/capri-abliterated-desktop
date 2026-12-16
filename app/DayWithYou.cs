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

        // Something they did to her, and whether she liked it, in plain words.
        internal static void Act(string act, int worth)
        {
            if (string.IsNullOrWhiteSpace(act)) return;
            Add("they " + Words(act.Trim()) + (worth > 0 ? ", and I liked it" : worth < 0 ? ", and I didn't like it" : ""), Personalities.SenpaiSet(act.Trim()));
        }

        // The stock acts as she would say them; any food by its kind as "fed me". An act not named here keeps its name.
        private static readonly Dictionary<string, string> Plain = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "petted", "petted me" }, { "touched shoulders", "touched my shoulders" }, { "touched middle", "touched my middle" },
            { "touched legs", "touched my legs" }, { "touched feet", "touched my feet" }, { "tickled", "tickled me" }, { "kissed", "kissed me" },
            { "uppies", "picked me up" }, { "thrown", "threw me" }, { "praised", "praised me" }, { "insulted", "insulted me" },
            { "called on", "called on me" }, { "ignored", "ignored me" }, { "snack", "gave me a snack" }, { "meal", "fed me a meal" },
            { "drink", "gave me a drink" }, { "treat", "gave me a treat" }, { "sweet", "gave me something sweet" }, { "nuggies", "gave me nuggies" },
            { "trinket", "gave me a trinket" }, { "flowers", "gave me flowers" }, { "plushie", "gave me a plushie" }, { "gift", "gave me a gift" },
            { "pet rock", "gave me a pet rock" }, { "wash", "washed me" }
        };

        internal static string Words(string act)
        {
            string said;
            if (Plain.TryGetValue(act, out said)) return said;
            Acts.Act known = Acts.Find(act);
            return known != null && (known.Kind == "fed" || known.Kind == "treat") && !Personalities.SenpaiSet(act) ? "fed me" : act;
        }

        // One of her tools run for them, when it is time spent together.
        internal static void Tool(string tool)
        {
            string together;
            if (tool != null && Together.TryGetValue(tool, out together)) Add(together, false);
        }

        // "they <act>, and I ..." for an act that exists only with the other side on.
        private static bool OtherSide(string what)
        {
            if (!what.StartsWith("they ", StringComparison.Ordinal)) return false;
            string act = what.Substring(5);
            int cut = act.IndexOf(", and I", StringComparison.Ordinal);
            return Personalities.SenpaiSet(cut < 0 ? act : act.Substring(0, cut));
        }

        internal static bool Private(string text) { return text == null || Personal.IsMatch(text); }

        // A moment of the other side is marked when kept, so it stays out while that side is off whatever is attached later.
        private const string OtherMark = "other";

        private static void Add(string what, bool other)
        {
            if (File == null || Private(what)) return;
            string line = Today + "\t" + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture) + "\t" + what.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ') + "\t" + Feeling(Mood.Band) + (other ? "\t" + OtherMark : "");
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
            return x.Length >= 4 && y.Length >= 4 && x[2] == y[2] && x[1] == y[1];
        }

        // Today's lines; an earlier day's are let go.
        private static List<string> Read()
        {
            List<string> kept = new List<string>();
            if (File == null || !System.IO.File.Exists(File)) return kept;
            string today = Today + "\t";
            foreach (string one in System.IO.File.ReadAllLines(File, Encoding.UTF8))
                if (one.StartsWith(today, StringComparison.Ordinal) && (one.Split('\t').Length == 4 || one.Split('\t').Length == 5)) kept.Add(one);
            return kept;
        }

        // Today's moments as her journal reads them: "14:05 they petted me, and I liked it (I felt warm)". An act of the
        // other side is left out while that side is off; the file keeps it.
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
                            if (!Brain.SenpaiLive && (cells.Length > 4 && cells[4] == OtherMark || OtherSide(cells[2]))) continue;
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
                DayWithYou.Act("uppies", 2);
                DayWithYou.Tool("mini_game");
                DayWithYou.Tool("open_app");
                DayWithYou.Act("sent me to 12 Smith Street", 1);
                DayWithYou.Act("mailed me@there.com", 1);
                string[] moments = DayWithYou.Moments;
                string all = string.Join(" | ", moments);
                Acts.Define("day check", "check pancakes", "fed", 2);
                string fed = DayWithYou.Words("check pancakes");
                Acts.DropMod("day check");
                // An act of the other side: kept in the file, left out of her moments while that side is off.
                string extendedWas = Extended.Text;
                bool sideWas = Brain.SenpaiOn, airWas = Brain.OnAir;
                bool hidden, back, onAir, unattached, unattachedBack;
                try
                {
                    Brain.OnAir = false;
                    Extended.Text = extendedWas + "\nacts = check gated act";
                    Acts.Define("day check", "check gated act", "fed", 2);
                    string gatedWords = DayWithYou.Words("check gated act");
                    DayWithYou.Act("check gated act", 2);
                    Acts.DropMod("day check");
                    Brain.SenpaiOn = false;
                    hidden = !string.Join(" | ", DayWithYou.Moments).Contains("check gated act") && gatedWords == "check gated act";
                    Brain.SenpaiOn = true;
                    back = string.Join(" | ", DayWithYou.Moments).Contains("they check gated act, and I liked it");
                    Brain.OnAir = true;
                    onAir = !string.Join(" | ", DayWithYou.Moments).Contains("check gated act");
                    Brain.OnAir = false;
                    // What attached it taken away after: still left out while the side is off, by its mark.
                    Extended.Text = extendedWas;
                    Brain.SenpaiOn = false;
                    unattached = !string.Join(" | ", DayWithYou.Moments).Contains("check gated act");
                    Brain.SenpaiOn = true;
                    unattachedBack = string.Join(" | ", DayWithYou.Moments).Contains("they check gated act, and I liked it");
                }
                finally { Extended.Text = extendedWas; Brain.SenpaiOn = sideWas; Brain.OnAir = airWas; Acts.DropMod("day check"); }
                if (!hidden || !back || !onAir || !unattached || !unattachedBack)
                    throw new Exception("Her other side's act in her moments: hidden with the side off " + hidden + ", back with it on " + back + ", hidden on air " + onAir
                        + ", hidden once unattached " + unattached + ", back once unattached with the side on " + unattachedBack);
                if (moments.Length != 4 || !moments[0].Contains("they petted me, and I liked it (I felt ") || !moments[1].Contains("they insulted me, and I didn't like it")
                    || !moments[2].Contains("they picked me up, and I liked it") || !moments[3].Contains("we played a game together") || all.Contains("Smith") || all.Contains("@") || File.ReadAllText(file).Contains("2001-01-01")
                    || DayWithYou.Words("thrown") != "threw me" || fed != "fed me" || DayWithYou.Words("unheard of") != "unheard of")
                    throw new Exception("Her day's moments went wrong: " + all + " (a food as " + fed + ")");
                checks.Add("PASS her day's moments: liked and disliked acts in plain words (uppies as picked me up, a food as fed me, an act of her other side left out while it is off or on air, by its mark once what attached it is gone) and a game together kept as kinds with how she felt, the same moment twice in a minute kept once, a tool that isn't time together left out, an address and a mail left out, yesterday's let go");
            }
            finally { DayWithYou.File = was; }
        }
    }
}
#endif
