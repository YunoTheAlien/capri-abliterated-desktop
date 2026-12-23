using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Every dragged window follows the screen's pace. A slow compositor switches that drag to the refresh clock instead
    // of blocking the window thread for several frames.
    internal sealed class DragPace
    {
        private readonly Form form;
        private readonly Mainframe.FramePace frames = new Mainframe.FramePace();
        private Point grabbed;
        private bool dragged;
        internal Func<Point> MouseAt = delegate { return Cursor.Position; };

        internal DragPace(Form window)
        {
            form = window;
#if CHECKS
            Made.Add(window, this);
#endif
        }

        // First in the window's WndProc: true when the message was a move by the mouse, paced and answered.
        // Moved by the keyboard (Alt+Space, Move), the box Windows asked for stands.
        internal bool Moved(ref Message message)
        {
            if (message.Msg == 0x0231) { Point at = MouseAt(); grabbed = new Point(at.X - form.Left, at.Y - form.Top); frames.Begin(at); dragged = true; DragSteps.Begin(); }
            else if (message.Msg == 0x0232)
            {
                Point put;
                if (frames.Finish(MouseAt(), grabbed, out put) && form.Location != put) form.Location = put;
                if (dragged && DragSteps.Worth)
                {
                    string line = form.GetType().Name + " dragged " + DragSteps.Said();
                    Brain.Log("drag", -1, line);
#if CHECKS
                    LastLine = line;
#endif
                }
                dragged = false;
            }
            else if (message.Msg == 0x0216 && dragged && Mainframe.LeftHeld()) { Mainframe.Paced(ref message, MouseAt, grabbed, frames); return true; }
            return false;
        }

#if CHECKS
        // The last drag line written, for the check of it.
        internal static string LastLine;

        // A drag long enough to be logged: six moves asked for, three at each of two places, past a third of a second.
        internal string LineCheck()
        {
            Func<Point> mouseWas = MouseAt;
            Func<bool> heldWas = Mainframe.LeftHeld;
            IntPtr box = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
            try
            {
                Point from = form.Location;
                LastLine = null;
                Mainframe.LeftHeld = delegate { return true; };
                MouseAt = delegate { return new Point(from.X + 50, from.Y + 20); };
                Native.SendMessage(form.Handle, 0x0231, IntPtr.Zero, IntPtr.Zero);
                for (int i = 0; i < 6; i++)
                {
                    if (i == 3) System.Threading.Thread.Sleep((int)Math.Ceiling(frames.Milliseconds) + 1);
                    int step = i < 3 ? 5 : 9;
                    MouseAt = delegate { return new Point(from.X + 50 + step, from.Y + 20); };
                    int[] asked = { from.X, from.Y, from.X + form.Width, from.Y + form.Height };
                    System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                    Native.SendMessage(form.Handle, 0x0216, new IntPtr(9), box);
                }
                System.Threading.Thread.Sleep(320);
                Native.SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
                string line = LastLine;
                return line != null && line.StartsWith(form.GetType().Name + " dragged ", StringComparison.Ordinal) && line.IndexOf(" 6 steps to 2 places, ", StringComparison.Ordinal) > 0
                    && line.IndexOf("; pace compositor ", StringComparison.Ordinal) > 0 && line.IndexOf(", clock ", StringComparison.Ordinal) > 0 && line.IndexOf(", held ", StringComparison.Ordinal) > 0
                    && line.IndexOf(", longest wait ", StringComparison.Ordinal) > 0
                    ? null : "its drag line was " + (line ?? "not written");
            }
            finally
            {
                MouseAt = mouseWas;
                Mainframe.LeftHeld = heldWas;
                System.Runtime.InteropServices.Marshal.FreeHGlobal(box);
            }
        }

        // Each window's pacer, so the checks can find it.
        internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, DragPace> Made = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, DragPace>();

        // The Mainframe's PaceCheck for this window: a move by the mouse goes under the mouse, a keyboard move stands.
        internal string Check()
        {
            Func<Point> mouseWas = MouseAt;
            Func<bool> heldWas = Mainframe.LeftHeld;
            IntPtr box = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
            try
            {
                Point from = form.Location;
                Mainframe.LeftHeld = delegate { return true; };
                MouseAt = delegate { return new Point(from.X + 50, from.Y + 20); };
                Native.SendMessage(form.Handle, 0x0231, IntPtr.Zero, IntPtr.Zero);
                MouseAt = delegate { return new Point(from.X + 50 + 37, from.Y + 20 + 11); };
                int[] asked = { from.X + 500, from.Y + 500, from.X + 500 + form.Width, from.Y + 500 + form.Height };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                Native.SendMessage(form.Handle, 0x0216, new IntPtr(9), box);
                int[] put = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, put, 0, 4);
                Mainframe.LeftHeld = delegate { return false; };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                Native.SendMessage(form.Handle, 0x0216, new IntPtr(9), box);
                int[] keyed = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, keyed, 0, 4);
                Native.SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
                string fallback = frames.FallbackCheck() ?? frames.RetryCheck();
                if (fallback != null) return fallback;
                if (keyed[0] != asked[0] || keyed[1] != asked[1]) return "a move by the keyboard was put under the mouse at " + keyed[0] + "," + keyed[1];
                return put[0] == from.X + 37 && put[1] == from.Y + 11 && put[2] - put[0] == form.Width && put[3] - put[1] == form.Height ? null : "a move went to " + put[0] + "," + put[1] + ", not under the mouse at " + (from.X + 37) + "," + (from.Y + 11);
            }
            finally
            {
                MouseAt = mouseWas;
                Mainframe.LeftHeld = heldWas;
                System.Runtime.InteropServices.Marshal.FreeHGlobal(box);
            }
        }

        // The window's own pacer's check, or why there is none.
        internal static string CheckOf(Form window)
        {
            DragPace pace;
            return Made.TryGetValue(window, out pace) ? pace.Check() : "no pacing on its drag";
        }
#endif
    }

    // The drag now under way, of any window of hers: the moves Windows asked for, the places they went, the time
    // waited for frames and any full garbage collection, so a slow drag in her log names its cause.
    internal static class DragSteps
    {
        private static int steps, places, fullFrom, compositor, clock, held;
        private static long waited, longest;
        private static Point last;
        private static readonly System.Diagnostics.Stopwatch took = new System.Diagnostics.Stopwatch();

        internal static void Begin()
        {
            steps = places = compositor = clock = held = 0;
            waited = longest = 0;
            last = new Point(int.MinValue, int.MinValue);
            fullFrom = GC.CollectionCount(2);
            took.Restart();
        }

        internal static void Step(long waitTicks, Point put, Mainframe.DragPacing pacing)
        {
            steps++;
            waited += waitTicks;
            if (waitTicks > longest) longest = waitTicks;
            if (pacing == Mainframe.DragPacing.Compositor) compositor++;
            else if (pacing == Mainframe.DragPacing.Clock) clock++;
            else held++;
            if (put != last) { places++; last = put; }
        }

        internal static int Steps { get { return steps; } }
        internal static int Places { get { return places; } }
        internal static bool Worth { get { return steps >= 5 && took.Elapsed.TotalSeconds >= 0.3; } }

        internal static string Said()
        {
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            return took.Elapsed.TotalSeconds.ToString("0.0", plain) + " s, " + steps + " steps to " + places + " places, "
                + Math.Round(waited * 1000.0 / System.Diagnostics.Stopwatch.Frequency) + " ms waiting for frames, " + (GC.CollectionCount(2) - fullFrom) + " full collections; pace compositor " + compositor + ", clock " + clock + ", held " + held
                + ", longest wait " + (longest * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0", plain) + " ms";
        }
    }

#if CHECKS
    internal sealed partial class Mainframe
    {
        // Every window of hers dragged by the mouse, made alone: a drag goes under the mouse after the screen's next
        // frame, and a move by the keyboard stands as Windows asked.
        internal void CheckDragPace(List<string> checks)
        {
            List<KeyValuePair<string, Func<Form>>> windows = new List<KeyValuePair<string, Func<Form>>>
            {
                new KeyValuePair<string, Func<Form>>("Provider", delegate { return new ProviderSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Thinking", delegate { return new ThinkingSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Server", delegate { return new ServerSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("SECURITY", delegate { return new SecuritySheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Extras", delegate { return new ExtrasSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Pranks", delegate { return new PrankSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Voice settings", delegate { return new LayersSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Mix", delegate { return new MixSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Personality settings", delegate { return new PersonalitySheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Mods directory", delegate { return new ModsSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Notice", delegate { return new Notice("Check", "Check", false); }),
                new KeyValuePair<string, Func<Form>>("Question", delegate { return new Question("Check", "Check", 1f); }),
                new KeyValuePair<string, Func<Form>>("Call panel", delegate { return new CallPanel(null, null, 1f); }),
                new KeyValuePair<string, Func<Form>>("Setup", delegate { return new CapriSetup.SetupWindow(false); }),
                new KeyValuePair<string, Func<Form>>("First run", delegate { return new FirstRunCard(this, 1f); }),
            };
            Rectangle area = Screen.FromControl(this).WorkingArea;
            List<string> wrong = new List<string>(), paced = new List<string>();
            foreach (KeyValuePair<string, Func<Form>> one in windows)
            {
                Form made = null;
                try
                {
                    made = one.Value();
                    made.StartPosition = FormStartPosition.Manual;
                    made.Location = new Point(area.Left + 40, area.Top + 40);
                    // Its handle is enough for the messages; shown, it would bring the Mainframe up under the test.
                    if (made.Handle == IntPtr.Zero) throw new Exception("no handle");
                    string fault = DragPace.CheckOf(made);
                    if (fault == null && (DragSteps.Steps != 1 || DragSteps.Places != 1)) fault = "its drag counted " + DragSteps.Steps + " steps to " + DragSteps.Places + " places, not 1 to 1";
                    DragPace pace;
                    if (fault == null && paced.Count == 0 && DragPace.Made.TryGetValue(made, out pace)) fault = pace.LineCheck();
                    if (fault != null) wrong.Add(one.Key + ": " + fault);
                    else paced.Add(one.Key);
                }
                catch (Exception error) { wrong.Add(one.Key + " couldn't be opened: " + error.Message); }
                // Never shown, so let go without closing: First run's close finishes it and brings the Mainframe up.
                finally { if (made != null && !made.IsDisposed) made.Dispose(); }
            }
            if (wrong.Count > 0) throw new Exception("A window's drag isn't paced: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS each window dragged by the mouse follows DWM while it is on time then the refresh clock without blocking, its pacing and steps counted for her log, and a keyboard move stands: " + string.Join(", ", paced.ToArray()));
        }
    }

    internal sealed partial class Companion
    {
        // What held her window, which every drag waits on: the plug-in list read off it for the hub and the starter tiles,
        // kept from racing a removal, work handed over from another thread named by what it wraps, her memory line filled.
        internal void CheckBogCauses(List<string> checks, string output)
        {
            int own = System.Threading.Thread.CurrentThread.ManagedThreadId;
            Mods.HubReadOn = 0;
            HubLastRead = null;
            HubTick();
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            while (hubLooking == 1 && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
            if (Mods.HubReadOn == 0 || Mods.HubReadOn == own) throw new Exception("The brain hub's plug-in list was " + (Mods.HubReadOn == 0 ? "never read" : "read on her window"));
            if (HubLastRead == null || mainframe.StartersKept != HubLastRead) throw new Exception("The brain hub's look didn't hand its own read to the Mainframe's tiles");
            // A failed read leaves a running hub as it is; a good one switches it.
            int switches = HubSwitches;
            HubLooked(ModList, new Mods.StarterTiles { Failed = true, Writes = ModList.PluginWrites, Of = ModList });
            bool failedSwitched = HubSwitches != switches;
            HubLooked(ModList, ModList.TilesRead());
            if (failedSwitched || HubSwitches == switches) throw new Exception("The brain hub's look: a failed read switched the hub " + failedSwitched + ", a good one switched it " + (HubSwitches != switches));
            string tiles = StarterTilesCheck(Path.Combine(output, "bog-tiles-" + Guid.NewGuid().ToString("N").Substring(0, 6)));
            if (tiles.StartsWith("wrong: ", StringComparison.Ordinal)) throw new Exception("The Mainframe's starter tiles: " + tiles.Substring(7));
            string raced = PluginRaceCheck(Path.Combine(output, "bog-plugins-" + Guid.NewGuid().ToString("N").Substring(0, 6)));
            if (raced != null) throw new Exception("A plug-in removed while the list was read: " + raced);
            string named;
            using (Control target = new Control())
            using (Control next = new Control())
            {
                target.CreateControl();
                next.CreateControl();
                System.Threading.Thread other = new System.Threading.Thread(delegate()
                {
                    for (int i = 0; i < 3; i++) Clock.PostTo(target, "bog check", HandOverMark);
                });
                other.Start();
                other.Join();
                Message delivery = Message.Create(target.Handle, Clock.HandOverMessage, IntPtr.Zero, IntPtr.Zero);
                Clock.SaidAfter(delivery);
                if (Clock.KeptCallbacks != 3) throw new Exception("The three posted callbacks were not recorded.");
                Clock.PostTo(next, "bog check", HandOverMark);
                named = Clock.SaidAfter(Message.Create(next.Handle, Clock.HandOverMessage, IntPtr.Zero, IntPtr.Zero));
                if (Clock.KeptCallbacks != 1) throw new Exception("A shorter queue retained old callbacks.");
                Clock.SaidAfter(Message.Create(target.Handle, 0x000F, IntPtr.Zero, IntPtr.Zero));
                if (Clock.KeptCallbacks != 0) throw new Exception("The next paint retained callbacks.");
                Application.DoEvents();
            }
            if (named.IndexOf("work handed over (Companion.HandOverMark)", StringComparison.Ordinal) < 0) throw new Exception("Work handed to her window wasn't named by what it wraps: " + named);
            string memory = Clock.MemorySaid();
            if (memory.IndexOf("managed ", StringComparison.Ordinal) != 0 || memory.IndexOf("GDI ", StringComparison.Ordinal) < 0 || memory.IndexOf("working set ", StringComparison.Ordinal) < 0
                || memory.IndexOf(", clock minutes ", StringComparison.Ordinal) < 0 || memory.IndexOf(", jobs ", StringComparison.Ordinal) < 0)
                throw new Exception("Her memory line: " + memory);
            checks.Add("PASS what holds her window is named or moved off it: the plug-in list read on a worker for the brain hub and the starter tiles, a plug-in removed while a worker read the list stays removed, work handed over through Clock.PostTo named (" + named + "), her memory line (" + memory + "), a failed hub read switching nothing, the starter tiles " + tiles);
        }

        // The Mainframe's starter tiles with a Mods of its own, starters laid: filling TOOLS reads the plug-in list only after
        // a write, and a read from before a write is not kept.
        private string StarterTilesCheck(string data)
        {
            string keptWas = ModDirectory.KeptFolder, startersWas = Mods.StartersFolder;
            Mods modsWas = ModList;
            // Every tile's On, as filling each section of TOOLS runs it.
            Action fill = delegate { foreach (Mainframe.Tool tool in mainframe.Tools()) if (tool.On != null) tool.On(); };
            try
            {
                fill();
                int before = Mods.TilesReads;
                for (int i = 0; i < 10; i++) { fill(); mainframe.Sync(); }
                int runSyncs = Mods.TilesReads - before;
                Directory.CreateDirectory(data);
                Mods.StartersFolder = Path.Combine(data, "keys");
                Mods mods = new Mods(data);
                ModDirectory.KeptFolder = keptWas;
                mods.AddStarters();
                System.Diagnostics.Stopwatch timed = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 5; i++) mods.TilesRead();
                double readMs = timed.Elapsed.TotalMilliseconds / 5;
                int packages = mods.InstalledPlugins().Count;
                ModList = mods;
                before = Mods.TilesReads;
                fill();
                int first = Mods.TilesReads - before;
                for (int i = 0; i < 10; i++) fill();
                int again = Mods.TilesReads - before - first;
                // Switched on with its question open and TOOLS filled under it: the tile is on once it is.
                bool offFirst = !mainframe.StartersKept.Budget;
                Mods.StarterTiles stale = mods.TilesRead();
                int asked = 0;
                bool switchedOn = mods.SetPlugin(Mods.BudgetStarter, true, delegate { asked++; fill(); return true; });
                mainframe.StartersLooked(stale);
                bool staleKept = mainframe.StartersKept == stale;
                before = Mods.TilesReads;
                fill();
                fill();
                int afterWrite = Mods.TilesReads - before;
                bool onAfter = mainframe.StartersKept.Budget;
                // Switched off, then a look from off her window: kept, and TOOLS filled again as it changed; the same again isn't.
                mods.SetPlugin(Mods.BudgetStarter, false, null);
                Mods.StarterTiles fresh = mods.TilesRead();
                int fills = mainframe.ToolFills;
                mainframe.StartersLooked(fresh);
                bool freshKept = mainframe.StartersKept == fresh && !fresh.Budget, refilled = mainframe.ToolFills > fills;
                fills = mainframe.ToolFills;
                mainframe.StartersLooked(mods.TilesRead());
                bool refilledSame = mainframe.ToolFills > fills;
                if (runSyncs != 0 || first != 1 || again != 0 || !offFirst || !switchedOn || asked != 1 || staleKept || afterWrite != 1 || !onAfter || !freshKept || !refilled || refilledSame)
                    return "wrong: 10 fills and syncs read the list " + runSyncs + " times, a new list " + first + " then " + again + " in 10 fills, Budget off at first " + offFirst + ", switched on " + switchedOn + " asked " + asked + ", a read from before it kept " + staleKept + ", 2 fills after it read " + afterWrite + " times, on after " + onAfter
                        + ", switched off and looked kept " + freshKept + " refilled " + refilled + ", the same look refilled " + refilledSame;
                return "(a read of " + packages + " packages " + readMs.ToString("0.0") + " ms, once after a write, none in 10 fills of every tile; Budget switched on with TOOLS filled in its question shows on, off shows off)";
            }
            finally
            {
                ModList = modsWas;
                if (mainframe.StartersKept != null && mainframe.StartersKept.Of != modsWas) fill();
                Mods.StartersFolder = startersWas;
                ModDirectory.KeptFolder = keptWas;
                try { Directory.Delete(data, true); } catch (Exception) { }
            }
        }

        // Her starters laid in a folder of its own, the list read over and over on a worker while one is removed here.
        private static string PluginRaceCheck(string data)
        {
            string keptWas = ModDirectory.KeptFolder, startersWas = Mods.StartersFolder;
            try
            {
                // Its own record of starters laid, so one an earlier check recorded is laid here too.
                Directory.CreateDirectory(data);
                Mods.StartersFolder = Path.Combine(data, "keys");
                Mods mods = new Mods(data);
                ModDirectory.KeptFolder = keptWas;
                mods.AddStarters();
                if (!mods.InstalledPlugins().Exists(one => one.Id == Mods.PlannerStarter)) return "the starters weren't laid";
                bool reading = true;
                System.Threading.Thread reader = new System.Threading.Thread(delegate() { while (reading) mods.InstalledPlugins(); });
                reader.IsBackground = true;
                reader.Start();
                System.Threading.Thread.Sleep(100);
                mods.RemovePlugin(Mods.PlannerStarter);
                System.Threading.Thread.Sleep(200);
                reading = false;
                reader.Join(5000);
                string place = Path.Combine(mods.PluginFolder, Mods.PlannerStarter);
                if (File.Exists(place + Mods.PluginExtension)) return "its package came back";
                if (Directory.Exists(place)) return "its folder came back";
                return mods.InstalledPlugins().Exists(one => one.Id == Mods.PlannerStarter) ? "it is listed again" : null;
            }
            finally
            {
                Mods.StartersFolder = startersWas;
                ModDirectory.KeptFolder = keptWas;
                try { Directory.Delete(data, true); } catch (Exception) { }
            }
        }

        private static void HandOverMark() { }
    }
#endif
}
