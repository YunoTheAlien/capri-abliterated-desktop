#if CHECKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
            // Settled first, then measured over eight seconds while her window thread pumps as it would idle: her CPU as a
            // share of one core, how often the clock's thread woke, and whether it held 1 ms waits at the end.
            Func<string, string> idle = delegate(string where)
            {
                Stopwatch settle = Stopwatch.StartNew();
                while (settle.ElapsedMilliseconds < 3000) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
                // Two halves of four seconds, the quieter one kept: a stray burst of her own (a check-in, a timer) or of the
                // PC's in one half doesn't decide the page. Stalls are counted over both.
                double cpu = double.MaxValue, wakes = double.MaxValue;
                long stalled = Clock.Stalls;
                for (int half = 0; half < 2; half++)
                {
                    TimeSpan from;
                    using (Process self = Process.GetCurrentProcess()) from = self.TotalProcessorTime;
                    long woke = Clock.Wakes;
                    Stopwatch span = Stopwatch.StartNew();
                    while (span.ElapsedMilliseconds < 4000) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
                    TimeSpan to;
                    using (Process self = Process.GetCurrentProcess()) to = self.TotalProcessorTime;
                    cpu = Math.Min(cpu, (to - from).TotalMilliseconds / span.Elapsed.TotalMilliseconds * 100);
                    wakes = Math.Min(wakes, (Clock.Wakes - woke) * 1000.0 / span.Elapsed.TotalMilliseconds);
                }
                double stalls = Clock.Stalls - stalled;
                idleRows[where] = new[] { cpu, wakes, Clock.Fine ? 1 : 0, stalls };
                return where + " " + cpu.ToString("0.0") + "% of a core, " + wakes.ToString("0") + " wakes a second" + (Clock.Fine ? ", 1 ms waits held" : "") + (stalls > 0 ? ", " + stalls + " stalls" : "");
            };
            idleRows.Clear();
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
                mainframe.WindowState = FormWindowState.Normal;
                mainframe.ShowSetupPage(false);
                if (shownWas) { if (!mainframe.Visible) mainframe.Show(); mainframe.WindowState = stateWas; }
                else mainframe.Hide();
            }
            string all = string.Join("; ", said.ToArray()) + "; " + Clock.Summary(5);
            Brain.Log("clock", -1, "idle check: " + all);
            List<string> wrong = new List<string>();
            foreach (KeyValuePair<string, double[]> one in idleRows)
            {
                if (one.Value[0] > IdleBudget) wrong.Add(one.Key + " over " + IdleBudget + "% of a core");
                // Idle, nothing holds her window past a stall.
                if (one.Value[3] > 0) wrong.Add(one.Key + " stalled " + one.Value[3] + " times (" + Clock.StallsSaid() + ")");
            }
            // Unseen, nothing of hers needs 1 ms waits or more than a few dozen wakes a second.
            foreach (string unseen in new[] { "closed", "on SETUP minimised" })
            {
                double[] row = idleRows[unseen];
                if (row[2] > 0) wrong.Add(unseen + " held 1 ms waits");
                if (row[1] > UnseenWakes) wrong.Add(unseen + " woke " + row[1].ToString("0") + " times a second, over " + UnseenWakes);
            }
            if (idleRows["on its front page"][1] > SeenWakes) wrong.Add("the front page woke " + idleRows["on its front page"][1].ToString("0") + " times a second, over " + SeenWakes);
            if (wrong.Count > 0) throw new Exception("Her idle use is over budget: " + string.Join(", ", wrong.ToArray()) + " (" + all + ")");
            checks.Add("PASS her idle use: " + all + "; each under " + IdleBudget + "% of a core with no stall, unseen with no 1 ms waits and at most " + UnseenWakes + " wakes a second, the front page at most " + SeenWakes);
        }

        private readonly Dictionary<string, double[]> idleRows = new Dictionary<string, double[]>(StringComparer.Ordinal);
        internal const double UnseenWakes = 80, SeenWakes = 200;
    }
}
#endif
