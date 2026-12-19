using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Town frame counters: frame gap, step and paint times over the last 120 frames, and saves in the last minute.
        internal sealed partial class DiveWindow
        {
            private const int Kept = 120;
            private bool counters;
            private readonly double[] gaps = new double[Kept], steps = new double[Kept], paints = new double[Kept];
            private int gapCount, stepCount, paintCount;
            private long stepStart, lastStep;
            private readonly Queue<long> writes = new Queue<long>();
            private int writesSeen;

            private static double Ms(long from, long to) { return (to - from) * 1000.0 / Stopwatch.Frequency; }

            private static void Keep(double[] ring, ref int count, double value) { ring[count % Kept] = value; count++; }

            private void StepBegins() { stepStart = Stopwatch.GetTimestamp(); }

            private void StepEnds()
            {
                long now = Stopwatch.GetTimestamp();
                Keep(steps, ref stepCount, Ms(stepStart, now));
                if (lastStep != 0) Keep(gaps, ref gapCount, Ms(lastStep, stepStart));
                lastStep = stepStart;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                long start = Stopwatch.GetTimestamp();
                base.OnPaint(e);
                Keep(paints, ref paintCount, Ms(start, Stopwatch.GetTimestamp()));
                if (counters) PaintCounters(e.Graphics);
            }

            // Median, 95th percentile and worst of what a ring holds.
            internal static string Spread(double[] ring, int count)
            {
                int n = Math.Min(count, ring.Length);
                if (n == 0) return "-";
                double[] sorted = new double[n];
                Array.Copy(ring, sorted, n);
                Array.Sort(sorted);
                return sorted[n / 2].ToString("F1") + " / " + sorted[Math.Min(n - 1, n * 95 / 100)].ToString("F1") + " / " + sorted[n - 1].ToString("F1");
            }

            private int SavesLastMinute()
            {
                long now = Stopwatch.GetTimestamp();
                int done = DiveWorld.Writes;
                for (; writesSeen < done; writesSeen++) writes.Enqueue(now);
                while (writes.Count > 0 && Ms(writes.Peek(), now) > 60000) writes.Dequeue();
                return writes.Count;
            }

            private void PaintCounters(Graphics g)
            {
                string[] rows = {
                    "frame " + Spread(gaps, gapCount) + " ms",
                    "step " + Spread(steps, stepCount) + " ms",
                    "paint " + Spread(paints, paintCount) + " ms",
                    "saves " + SavesLastMinute() + " / min",
                    Body.Width + " x " + Body.Height
                };
                int w = 260, line = 20, x = Body.Right - w - 6, y = Body.Y + TopBar + 8;
                PanelAt(g, Color.FromArgb(200, 8, 10, 20), x - 6, y - 4, w, rows.Length * line + 8);
                for (int i = 0; i < rows.Length; i++) TextAt(g, rows[i], Neon.Cyan, x, y + i * line, w - 12, line, 12, false);
            }
        }
    }
}
