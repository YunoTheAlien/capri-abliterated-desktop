#if CHECKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her idle CPU, a share of one core, with the Mainframe closed and then open on Settings: each under the budget.
        internal const double IdleBudget = 5;
        // A personality window page built new (Topics, Dynamic), drawing included; picking within one reuses its rows.
        internal const int PageMs = 250;

        internal void SmokeIdleCpu(List<string> checks)
        {
            bool shownWas = mainframe.Visible;
            FormWindowState stateWas = mainframe.WindowState;
            StallWatch watch = new StallWatch(mainframe, Thread.CurrentThread);
            // Measured as she runs for real: her device looks and the switch's file read off her window, not in place as
            // the other checks have them.
            bool inPlaceWas = DeviceLook.InPlace;
            DeviceLook.InPlace = false;
            idleAsReal = true;
            // Her window waits as it does idle: woken by the next message, not held a sleep's length behind it.
            Action Pump = delegate { Application.DoEvents(); Native.MsgWaitForMultipleObjectsEx(0, null, 15, 0x04FF, 0x0004); };
            // Settled first, then measured over eight seconds while her window thread pumps as it would idle: her CPU as a
            // share of one core, how often the clock's thread woke, and whether it held 1 ms waits at the end.
            Func<string, string> idle = delegate(string where)
            {
                Stopwatch settle = Stopwatch.StartNew();
                while (settle.ElapsedMilliseconds < 3000) Pump();
                // The quieter of two halves, so one stray burst doesn't decide the page; stalls counted over both. Over the
                // budget while the rest of the PC is busy, the page is measured once more.
                long emptyFrom = Clock.IdleWakes, wokeFrom = Clock.Wakes;
                long stalled = Clock.Stalls;
                watch.Take();
                Dictionary<string, double> stallsBefore = Clock.StallCounts();
                Dictionary<string, long> ranBefore = Clock.Runs();
                Stopwatch whole = Stopwatch.StartNew();
                double[] measured = IdleHalves(Pump);
                bool again = measured[0] > IdleBudget && measured[2] > OutsideMost;
                if (again) measured = IdleHalves(Pump);
                double cpu = measured[0], wakes = measured[1], outside = measured[2];
                idleOutside[where] = outside;
                double stalls = Clock.Stalls - stalled;
                string[] heldAt = watch.Take();
                idleRows[where] = new[] { cpu, wakes, Clock.Fine ? 1 : 0, stalls };
                // Only the stalls in this span, by name: the whole run's list carries every earlier section's too.
                List<string> stallNames = new List<string>();
                foreach (KeyValuePair<string, double> one in Clock.StallCounts())
                {
                    double before;
                    stallsBefore.TryGetValue(one.Key, out before);
                    if (one.Value > before) stallNames.Add(one.Key + " x" + (one.Value - before) + ", worst so far " + Math.Round(Clock.StallWorst(one.Key)) + " ms");
                }
                idleStalls[where] = (stallNames.Count == 0 ? "unnamed" : string.Join(", ", stallNames.ToArray())) + (heldAt.Length == 0 ? "" : "; held at" + string.Join(";", heldAt));
                // What ran most often over both halves, each run a wake and its repeat another: what to look at when wakes climb.
                List<KeyValuePair<string, double>> busiest = new List<KeyValuePair<string, double>>();
                foreach (KeyValuePair<string, long> one in Clock.Runs())
                {
                    long before;
                    ranBefore.TryGetValue(one.Key, out before);
                    if (one.Value > before) busiest.Add(new KeyValuePair<string, double>(one.Key, (one.Value - before) * 1000.0 / whole.Elapsed.TotalMilliseconds));
                }
                busiest.Sort((a, b) => b.Value.CompareTo(a.Value));
                List<string> top = new List<string>();
                for (int i = 0; i < Math.Min(4, busiest.Count); i++) top.Add(busiest[i].Key + " " + busiest[i].Value.ToString("0.#") + "/s");
                idleBusiest[where] = string.Join(", ", top.ToArray());
                // Every source, for her log, and how many wakes found nothing due: what to cut when the wakes climb.
                List<string> every = new List<string>();
                foreach (KeyValuePair<string, double> one in busiest) every.Add(one.Key + " " + one.Value.ToString("0.#") + "/s");
                Brain.Log("clock", -1, "idle check, what ran " + where + ": " + string.Join(", ", every.ToArray()) + "; " + (Clock.IdleWakes - emptyFrom) + " of " + (Clock.Wakes - wokeFrom) + " wakes found nothing due");
                return where + " " + cpu.ToString("0.0") + "% of a core, " + wakes.ToString("0") + " wakes a second" + (Clock.Fine ? ", 1 ms waits held" : "") + (stalls > 0 ? ", " + stalls + " stalls" : "") +
                    ", the rest of the PC " + outside.ToString("0") + "%" + (again ? " (measured twice)" : "");
            };
            idleRows.Clear();
            idleStalls.Clear();
            idleOutside.Clear();
            List<string> said = new List<string>();
            try
            {
                mainframe.Hide();
                said.Add(idle("closed"));
                mainframe.Restore();
                mainframe.ShowSettings(true);
                said.Add(idle("on Settings"));
                mainframe.ShowSettings(false);
                said.Add(idle("on its front page"));
                mainframe.ShowSetupPage(true);
                said.Add(idle("on SETUP"));
                mainframe.WindowState = FormWindowState.Minimized;
                said.Add(idle("on SETUP minimised"));
            }
            finally
            {
                watch.Stop();
                Stopwatch drained = Stopwatch.StartNew();
                while (DeviceLook.Busy > 0 && drained.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(15); }
                DeviceLook.InPlace = inPlaceWas;
                idleAsReal = false;
                mainframe.WindowState = FormWindowState.Normal;
                mainframe.ShowSetupPage(false);
                if (shownWas) { if (!mainframe.Visible) mainframe.Show(); mainframe.WindowState = stateWas; }
                else mainframe.Hide();
            }
            string all = string.Join("; ", said.ToArray()) + "; " + Clock.Summary(5);
            Brain.Log("clock", -1, "idle check: " + all);
            List<string> wrong = new List<string>(), over = new List<string>(), loaded = new List<string>();
            // With no real graphics card (a virtual machine's adapter, Basic Render) she draws her body on the processor, so
            // the budget and her window's stalls can't judge her idle work there: they're said as a LIMIT, the wakes still judged.
            bool noCard = card == null;
            foreach (KeyValuePair<string, double[]> one in idleRows)
            {
                // Over the budget twice with the rest of the PC busy both times: the PC's load, not hers, so a LIMIT.
                if (one.Value[0] > IdleBudget) (noCard ? over : idleOutside[one.Key] > OutsideMost ? loaded : wrong).Add(one.Key + " over " + IdleBudget + "% of a core");
                // Idle, nothing holds her window past a stall.
                if (one.Value[3] > 0) (noCard ? over : wrong).Add(one.Key + " stalled " + one.Value[3] + " times (" + idleStalls[one.Key] + ")");
            }
            // Unseen, nothing of hers needs 1 ms waits or more than a few dozen wakes a second.
            foreach (string unseen in new[] { "closed", "on SETUP minimised" })
            {
                double[] row = idleRows[unseen];
                if (row[2] > 0) wrong.Add(unseen + " held 1 ms waits");
                if (row[1] > UnseenWakes) wrong.Add(unseen + " woke " + row[1].ToString("0") + " times a second, over " + UnseenWakes + " (most often: " + idleBusiest[unseen] + ")");
            }
            if (idleRows["on its front page"][1] > SeenWakes) wrong.Add("the front page woke " + idleRows["on its front page"][1].ToString("0") + " times a second, over " + SeenWakes);
            if (wrong.Count > 0) throw new Exception("Her idle use is over budget: " + string.Join(", ", wrong.ToArray()) + " (" + all + ")");
            if (over.Count > 0) { checks.Add("LIMIT her idle use drawn on the processor, no graphics card here: " + string.Join(", ", over.ToArray()) + " (" + all + ")"); return; }
            if (loaded.Count > 0) { checks.Add("LIMIT her idle use, outside load: the rest of the PC over " + OutsideMost + "% of a core both times: " + string.Join(", ", loaded.ToArray()) + " (" + all + ")"); return; }
            checks.Add("PASS her idle use: " + all + "; each under " + IdleBudget + "% of a core with no stall, unseen with no 1 ms waits and at most " + UnseenWakes + " wakes a second, the front page at most " + SeenWakes);
        }

        // A mark posted to her window again and again while she idles; one late by a stall has her window thread's stack
        // read, once a stall, saying where it was held. Never sooner: the read pauses her window and would make a stall.
        private sealed class StallWatch
        {
            private readonly List<string> seen = new List<string>();
            private readonly Thread watcher;
            private volatile bool on = true;
            private long postedAt;

            internal StallWatch(Control window, Thread ui)
            {
                watcher = new Thread(delegate()
                {
                    long limit = Stopwatch.Frequency * Clock.StallMs / 1000;
                    bool read = false;
                    while (on)
                    {
                        long posted = Interlocked.Read(ref postedAt);
                        if (posted == 0)
                        {
                            read = false;
                            Interlocked.Exchange(ref postedAt, Stopwatch.GetTimestamp());
                            try { window.BeginInvoke((Action)delegate { Interlocked.Exchange(ref postedAt, 0); }); }
                            catch (InvalidOperationException) { return; }
                        }
                        else if (!read && Stopwatch.GetTimestamp() - posted > limit && seen.Count < 20)
                        {
                            read = true;
                            string where = Heartbeat.Where(ui);
                            lock (seen) seen.Add(where.Length == 0 ? " (couldn't read it)" : where.Replace(" Stuck at:", ""));
                        }
                        Thread.Sleep(10);
                    }
                });
                watcher.IsBackground = true;
                watcher.Priority = ThreadPriority.AboveNormal;
                watcher.Start();
            }

            // What was read since the last take, each place once with how many times.
            internal string[] Take()
            {
                Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
                lock (seen) { foreach (string one in seen) { int n; counts.TryGetValue(one, out n); counts[one] = n + 1; } seen.Clear(); }
                List<string> said = new List<string>();
                foreach (KeyValuePair<string, int> one in counts) said.Add(one.Key + (one.Value > 1 ? " x" + one.Value : ""));
                return said.ToArray();
            }

            internal void Stop() { on = false; watcher.Join(3000); }
        }

        private readonly Dictionary<string, double[]> idleRows = new Dictionary<string, double[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> idleBusiest = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> idleStalls = new Dictionary<string, string>(StringComparer.Ordinal);
        internal const double UnseenWakes = 80, SeenWakes = 200;
        // The rest of the PC's use, as a share of one core, above which her own number can't be judged: a quarter of all
        // its threads, since a quiet PC here already runs one to three cores of other work.
        internal static readonly double OutsideMost = Environment.ProcessorCount * 25;
        private readonly Dictionary<string, double> idleOutside = new Dictionary<string, double>(StringComparer.Ordinal);

        // Two halves of four seconds while her window pumps: her CPU and her clock's wakes from the quieter half, and the
        // rest of the PC's use over that same half, each as a share of one core.
        private static double[] IdleHalves(Action pump)
        {
            double[] kept = { double.MaxValue, double.MaxValue, 0 };
            for (int half = 0; half < 2; half++)
            {
                TimeSpan from, to;
                long idleFrom, totalFrom, idleTo, totalTo;
                using (Process self = Process.GetCurrentProcess()) from = self.TotalProcessorTime;
                bool read = Native.CpuTimes(out idleFrom, out totalFrom);
                long woke = Clock.Wakes;
                Stopwatch span = Stopwatch.StartNew();
                while (span.ElapsedMilliseconds < 4000) pump();
                using (Process self = Process.GetCurrentProcess()) to = self.TotalProcessorTime;
                read &= Native.CpuTimes(out idleTo, out totalTo);
                double ms = span.Elapsed.TotalMilliseconds;
                double cpu = (to - from).TotalMilliseconds / ms * 100;
                double busy = read ? ((totalTo - totalFrom) - (idleTo - idleFrom)) / 10000.0 : 0;
                double outside = Math.Max(0, busy - (to - from).TotalMilliseconds) / ms * 100;
                if (cpu < kept[0]) { kept[0] = cpu; kept[2] = outside; }
                kept[1] = Math.Min(kept[1], (Clock.Wakes - woke) * 1000.0 / ms);
            }
            return kept;
        }
    }
}
#endif
