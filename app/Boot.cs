using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace DesktopNeon
{
    // Her start's steps, timed from the process start: the Mainframe's loading bar fills by them against the last start's
    // times, and each start's times go in her log under "startup" so the slow ones can be seen.
    internal static class Boot
    {
        internal const string Notes = "boot-steps.txt";
        private static readonly List<KeyValuePair<string, long>> steps = new List<KeyValuePair<string, long>>();
        private static readonly Dictionary<string, long> last = new Dictionary<string, long>();
        // What the Mainframe saw last, such as whether her pet game's strip showed, so it shows the same while she loads.
        private static readonly Dictionary<string, long> kept = new Dictionary<string, long>();
        private static readonly object gate = new object();
        private static long lastTotal;
        private static string folder;
        private static bool done;
        // Shown each step: the loading bar's fill, 0 to 1.
        internal static Action<double> Moved;
        // Whether an intro played on the last start, so this one knows before her mods are read.
        internal static bool LastIntro = true;

        internal static bool Running { get { return folder != null && !done; } }

        // Where the last start's times are kept; null leaves the steps untimed, as in a smoke run.
        internal static void Start(string data)
        {
            folder = data;
            try
            {
                string path = Path.Combine(data, Notes);
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    int space = line.LastIndexOf(' ');
                    long ms;
                    if (space <= 0 || !long.TryParse(line.Substring(space + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out ms)) continue;
                    string name = line.Substring(0, space);
                    if (name.StartsWith("kept ", StringComparison.Ordinal)) kept[name.Substring(5)] = ms;
                    else if (name == "intro") LastIntro = ms != 0;
                    else if (name == "total") lastTotal = ms;
                    else last[name] = ms;
                }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        internal static long Now { get { return (Stopwatch.GetTimestamp() - Program.Started) * 1000 / Stopwatch.Frequency; } }

        internal static void Step(string name)
        {
            if (!Running) return;
            long at = Now;
            steps.Add(new KeyValuePair<string, long>(name, at));
            Action<double> moved = Moved;
            if (moved != null) moved(Filled(name, at, steps.Count));
        }

        // The bar's fill at a step: where that step came in the last start, else how far through the last start's
        // length this is, else a share by the steps' count; never full before she is up.
        internal static double Filled(string name, long at, int count)
        {
            long then;
            double part = lastTotal > 0 && last.TryGetValue(name, out then) ? (double)then / lastTotal
                : lastTotal > 0 ? (double)at / lastTotal : 1 - Math.Pow(0.85, count);
            return Math.Max(0, Math.Min(0.95, part));
        }

        internal static long Kept(string name) { lock (gate) { long value; return kept.TryGetValue(name, out value) ? value : -1; } }

        // Kept for the next start; written now if she is already up, else with her times.
        internal static void Keep(string name, long value)
        {
            lock (gate)
            {
                long had;
                if (kept.TryGetValue(name, out had) && had == value) return;
                kept[name] = value;
            }
            if (done) Write();
        }

        // She is up: the times written for the next start and logged.
        internal static void Done(bool intro)
        {
            if (!Running) return;
            done = true;
            total = Now;
            lastIntroNow = intro;
            Moved = null;
            StringBuilder said = new StringBuilder();
            long before = 0;
            foreach (KeyValuePair<string, long> step in steps)
            {
                said.Append(said.Length == 0 ? "" : ", ").Append(step.Key).Append(' ').Append((step.Value - before).ToString(CultureInfo.InvariantCulture));
                before = step.Value;
            }
            string log = Brain.LogPath, line = "Up in " + total + " ms: " + said;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { Brain.LogAt(log, "startup", total, line); });
            Write();
        }

        private static long total;
        private static bool lastIntroNow;

        private static void Write()
        {
            StringBuilder notes = new StringBuilder();
            lock (gate)
            {
                foreach (KeyValuePair<string, long> step in steps) notes.Append(step.Key).Append(' ').Append(step.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
                notes.Append("total ").Append(total.ToString(CultureInfo.InvariantCulture)).Append('\n');
                notes.Append("intro ").Append(lastIntroNow ? "1" : "0").Append('\n');
                foreach (KeyValuePair<string, long> one in kept) notes.Append("kept ").Append(one.Key).Append(' ').Append(one.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            string path = Path.Combine(folder, Notes), text = notes.ToString();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                lock (gate)
                {
                    try { File.WriteAllText(path, text); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                }
            });
        }
    }
}
