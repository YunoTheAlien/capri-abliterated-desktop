#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // An area built from nothing in a session of its own, sheets decoded, as a first visit or a prepared door does.
        // Returns its clock ticks. Stages get the ticks of the save copy, each build stage and the release, in that order.
        internal static long ColdBuild(DiveWorld world, int level, out long[] stages)
        {
            stages = new long[StageCount + 2];
            long start = System.Diagnostics.Stopwatch.GetTimestamp(), built;
            Rectangle bounds = DiveWorld.Bounds(level);
            DiveWorld copy = world.RenderCopy();
            stages[0] = System.Diagnostics.Stopwatch.GetTimestamp() - start;
            using (var cold = new DiveSession(copy, delegate { return null; }))
            {
                cold.Cache(level, bounds, bounds);
                cold.BuildTicks.CopyTo(stages, 1);
                built = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            long end = System.Diagnostics.Stopwatch.GetTimestamp();
            stages[StageCount + 1] = end - built;
            return end - start;
        }
    }

    internal sealed partial class Companion
    {
        // Town costs in a section of their own, so timing runs never eat into the house checks' time.
        private void SmokeTownCost(List<string> checks, string output)
        {
            string fresh = Path.Combine(output, "laid-town-cost");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT town costs: this build doesn't carry Neoni"); return; }
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                mods.Clear();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                if (mods.Pet == null) throw new Exception("Neoni didn't start");
                Mainframe.Tool dive = mainframe.Tools().Find(t => t.Short == "Neoni Dive");
                if (dive == null) throw new Exception("Dive isn't in her tools");
                dive.Open();
                Application.DoEvents();
                DiveWindow form = null;
                foreach (Form f in Application.OpenForms) if (f is DiveWindow) form = (DiveWindow)f;
                if (form == null) throw new Exception("No native Dive window");
                try { form.CheckCost(output); }
                finally { if (!form.IsDisposed) form.Close(); }
                checks.Add("PASS town costs: whole-window paints, cold area builds and a Lantern Lane stress walk, written at the window's size and at the work area");
            }
            finally { mainframe.ModAsk = askWas; }
        }

        internal sealed partial class DiveWindow
        {
            internal void CheckCost(string output)
            {
                Action<string> shot = delegate(string name)
                {
                    using (Bitmap image = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(image, new Rectangle(0, 0, Width, Height));
                        image.Save(Path.Combine(output, "dive-" + name + ".png"));
                    }
                };
                if (choosing) Choose();
                messageUntil = 0;
                FrameCost(output);
                AreaCost(output);
                TownRun(output);
                shot("counters-off"); counters = true; shot("counters"); counters = false;
            }

            // Whole window paints, as the screen gets them, at its own size and after the loaded window grows to the screen's work area.
            private void FrameCost(string output)
            {
                Size was = Size;
                List<string> lines = new List<string>();
                foreach (bool max in new[] { false, true })
                {
                    long grow = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (max) Size = Screen.FromControl(this).WorkingArea.Size;
                    Application.DoEvents();
                    double laid = Ms(grow, System.Diagnostics.Stopwatch.GetTimestamp());
                    double[] ring = new double[60];
                    using (Bitmap frame = new Bitmap(ClientSize.Width, ClientSize.Height))
                    using (Graphics canvas = Graphics.FromImage(frame))
                        for (int i = 0; i < ring.Length; i++)
                        {
                            tick++;
                            long start = System.Diagnostics.Stopwatch.GetTimestamp();
                            OnPaint(new PaintEventArgs(canvas, ClientRectangle));
                            ring[i] = Ms(start, System.Diagnostics.Stopwatch.GetTimestamp());
                        }
                    lines.Add((max ? "resized loaded window to " : "window ") + ClientSize.Width + " x " + ClientSize.Height + (max ? ", resize " + laid.ToString("F0") + " ms, first paint " + ring[0].ToString("F0") + " ms" : "") + ", paint median / p95 / worst " + Spread(ring, ring.Length) + " ms");
                }
                Size = was;
                Application.DoEvents();
                File.WriteAllText(Path.Combine(output, "dive-frames.txt"), string.Join(Environment.NewLine, lines.ToArray()));
            }

            private static readonly string[] BuildStages = { "copying the save", "decoding sheets", "base grass or floor", "cave floor and rock", "room rug and trim", "meadow turf", "ground scatter", "street rasters",
                "river, banks and bridges", "piers", "spring pool", "woods shade and planting", "cliffs", "footpaths", "ground copy", "tile list", "tiles and pieces", "raised walls", "freeing the build" };

            // Walking into each area: its cold build, then the first and second whole-window paint after entering.
            private void AreaCost(string output)
            {
                int back = s.Player;
                List<string> lines = new List<string>(), wrong = new List<string>();
                using (Bitmap frame = new Bitmap(ClientSize.Width, ClientSize.Height))
                using (Graphics canvas = Graphics.FromImage(frame))
                    foreach (int level in new[] { 0, 1, 3, 4, 7, 9 })
                    {
                        long[] stages;
                        long whole = DiveSession.ColdBuild(world, level, out stages), named = 0;
                        double cold = Ms(0, whole);
                        session.ReleasePlayMaps();
                        Rectangle bounds = DiveWorld.Bounds(level);
                        world.Visit(DiveWorld.Cell(level, bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
                        double[] paint = new double[2];
                        for (int i = 0; i < 2; i++)
                        {
                            long start = System.Diagnostics.Stopwatch.GetTimestamp();
                            OnPaint(new PaintEventArgs(canvas, ClientRectangle));
                            paint[i] = Ms(start, System.Diagnostics.Stopwatch.GetTimestamp());
                        }
                        lines.Add(DiveWorld.Areas[level].Trim() + ": cold build " + cold.ToString("F0") + " ms, first paint " + paint[0].ToString("F0") + " ms, next " + paint[1].ToString("F0") + " ms");
                        for (int i = 0; i < stages.Length; i++)
                        {
                            if (stages[i] == 0) continue;
                            named += stages[i];
                            lines.Add("  " + BuildStages[i] + " " + Ms(0, stages[i]).ToString("F1") + " ms");
                        }
                        lines.Add("  stages " + Ms(0, named).ToString("F1") + " ms of cold build " + cold.ToString("F1") + " ms");
                        // The named stages hold nine tenths of this cold build or more, and never more than all of it.
                        if (named * 10 < whole * 9 || named > whole) wrong.Add(DiveWorld.Areas[level].Trim());
                    }
                world.Visit(back);
                File.WriteAllText(Path.Combine(output, "dive-areas.txt"), string.Join(Environment.NewLine, lines.ToArray()));
                if (wrong.Count > 0) throw new Exception("Stages miss the cold build: " + string.Join(", ", wrong.ToArray()));
            }

            // A stress walk around Lantern Lane with everyone in town: each frame stepped and the whole window
            // painted, flat out, at its own size and at the screen's work area.
            private void TownRun(string output)
            {
                int back = s.Player;
                Size was = Size;
                List<string> lines = new List<string>();
                Keys[] turns = { Keys.D, Keys.S, Keys.A, Keys.W };
                foreach (bool max in new[] { false, true })
                {
                    if (max) Size = Screen.FromControl(this).WorkingArea.Size;
                    Application.DoEvents();
                    world.Visit(31020);
                    held.Clear();
                    int turn = 0, tiles = 0, still = 0, at = s.Player, frames = 0, writes = DiveWorld.Writes, collections = GC.CollectionCount(0);
                    List<double> step = new List<double>(), paint = new List<double>();
                    OnKeyDown(new KeyEventArgs(turns[0]));
                    using (Bitmap frame = new Bitmap(ClientSize.Width, ClientSize.Height))
                    using (Graphics canvas = Graphics.FromImage(frame))
                    {
                        System.Diagnostics.Stopwatch run = System.Diagnostics.Stopwatch.StartNew();
                        while (run.ElapsedMilliseconds < 12000)
                        {
                            long start = System.Diagnostics.Stopwatch.GetTimestamp();
                            Frame();
                            long mid = System.Diagnostics.Stopwatch.GetTimestamp();
                            OnPaint(new PaintEventArgs(canvas, ClientRectangle));
                            long end = System.Diagnostics.Stopwatch.GetTimestamp();
                            step.Add(Ms(start, mid)); paint.Add(Ms(mid, end));
                            frames++;
                            if (s.Player != at) { at = s.Player; tiles++; still = 0; }
                            else if (++still > 40)
                            {
                                // Blocked: take the next side of the loop.
                                OnKeyUp(new KeyEventArgs(turns[turn]));
                                turn = (turn + 1) % turns.Length;
                                OnKeyDown(new KeyEventArgs(turns[turn]));
                                still = 0;
                            }
                        }
                        OnKeyUp(new KeyEventArgs(turns[turn]));
                        double seconds = run.ElapsedMilliseconds / 1000.0;
                        lines.Add((max ? "full size " : "window ") + ClientSize.Width + " x " + ClientSize.Height + ": " + (frames / seconds).ToString("F1") + " frames a second flat out, " + tiles + " tiles walked, step median / p95 / worst " +
                            Spread(step.ToArray(), step.Count) + " ms, paint " + Spread(paint.ToArray(), paint.Count) + " ms, saves written " + (DiveWorld.Writes - writes) + " in " + seconds.ToString("F0") + " s, collections " + (GC.CollectionCount(0) - collections));
                    }
                }
                Size = was;
                Application.DoEvents();
                world.Visit(back);
                File.WriteAllText(Path.Combine(output, "dive-stress.txt"), string.Join(Environment.NewLine, lines.ToArray()));
            }
        }
    }
}
#endif
