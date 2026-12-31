using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace DesktopNeon
{
    // Her hands for reflexes: the same gate, held set and recovery helper as her own presses, so Esc, closing and the
    // helper let go of a reflex's keys too. Plain SendInput, marked as sent input the way Windows marks it.
    internal static partial class Computer
    {
        private static int herOwn;
        [ThreadStatic] internal static int RejectedInputs;
#if CHECKS
        // A check's page stands in for the real keyboard and mouse: while set, reflex acts go to it and never to Windows.
        internal static IReflexReach ReflexReach;
#endif

        // Her brain's own act is running: reflexes are refused until it ends, and what they held is let go first.
        internal static bool HerOwnActing { get { return Thread.VolatileRead(ref herOwn) > 0; } }

        internal static IDisposable HerOwn()
        {
            Interlocked.Increment(ref herOwn);
            try { SkillsJobs.LetGoHands(); }
            catch (Exception caught) { DesktopNeon.Brain.Caught(caught); }
            return new HerTurn();
        }

        private sealed class HerTurn : IDisposable
        {
            private int done;
            public void Dispose()
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                try { SkillsJobs.EndTakeover(); }
                finally { Interlocked.Decrement(ref herOwn); }
            }
        }

        // A mouse button they are holding themselves, not one she sent.
        internal static Func<bool> TheirButton = delegate
        {
            lock (inputGate) if (heldButtons != 0) return false;
            return (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;
        };

        // A down goes only while still() holds, asked inside the gate just before the send; an up always goes.
        internal static bool ReflexKey(short key, bool up, Func<bool> still)
        {
            using (InControl.Hold())
            lock (inputGate)
            {
                if (!up && (interrupted || closing || still == null || !still())) return false;
#if CHECKS
                if (ReflexReach != null) return ReflexReach.Key(key, up);
#endif
                Key(key, up, Extended(key));
                return true;
            }
        }

        // A button by its down flag (left 0x0002, right 0x0008, middle 0x0020); its up is the next flag along.
        internal static bool ReflexButton(int down, bool up, Func<bool> still)
        {
            using (InControl.Hold())
            lock (inputGate)
            {
                if (!up && (interrupted || closing || still == null || !still())) return false;
#if CHECKS
                if (ReflexReach != null) return ReflexReach.Button(down, up);
#endif
                Mouse(up ? down << 1 : down, 0);
                return true;
            }
        }

        internal static bool ReflexNudge(int dx, int dy, Func<bool> still)
        {
            using (InControl.Hold())
            lock (inputGate)
            {
                if (interrupted || closing || still == null || !still()) return false;
#if CHECKS
                if (ReflexReach != null) return ReflexReach.Nudge(dx, dy);
#endif
                Nudge(dx, dy);
                return true;
            }
        }

        // Their cursor lent for a reflex's click, with no glide and no wait: given back once its button is let go.
        internal static void ReflexBorrow(Point at)
        {
#if CHECKS
            if (ReflexReach != null) { ReflexReach.Borrow(at); return; }
#endif
            Point now = CursorAt();
            if (!lent || !Near(now, leftAt)) lentFrom = now;
            if (!lent) { InControl.Begin(at); Lending(true); }
            else InControl.Near(at);
            lent = true;
            PutCursor(at);
            leftAt = at;
        }

        // A game's measured full turn in mouse counts (0 or less when not known yet), and whether its view is upside down.
        internal static double ReflexTurn(string game, out bool flipped)
        {
            double full = TurnKnown(game ?? "");
            lock (viewSpeeds) flipped = upsideDown.Contains(game ?? "");
            return full;
        }
    }

#if CHECKS
    // Where a check sends reflex acts in place of the real keyboard and mouse. False is a refusal; nothing real is sent.
    internal interface IReflexReach
    {
        bool Key(short key, bool up);
        bool Button(int down, bool up);
        bool Nudge(int dx, int dy);
        void Borrow(Point at);
    }

#endif
    // One job's hands: the keys and buttons its reflexes hold, each let go on time by the job's clock, and all of them at
    // once when the job stops, pauses, loses its window, a brain throws or her own hands start.
    internal sealed class SkillsHands
    {
        internal const double TapFor = 0.05, HoldMost = 10;
        internal const int NudgeMost = 2000;
        // Keys a reflex never presses, one entry each so one can be taken off alone. Esc is the stop key; Win, Alt and the
        // menu key reach outside the game; Enter opens most games' chat; media, volume and lock keys change the PC.
        internal static readonly Dictionary<string, short[]> RefusedKeys = new Dictionary<string, short[]>
        {
            { "esc", new short[] { 0x1B } },
            { "win", new short[] { 0x5B, 0x5C } },
            { "alt", new short[] { 0x12, 0xA4, 0xA5 } },
            { "menu", new short[] { 0x5D } },
            { "printscreen", new short[] { 0x2C } },
            { "enter", new short[] { 0x0D } },
            { "media", new short[] { 0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7 } },
            { "locks", new short[] { 0x14, 0x90, 0x91 } },
        };
        private readonly SkillsJob job;
        private readonly object gate = new object();
        // Each held key or button: when it went down and when it is let go, in seconds on this job's clock.
        // A held input may be shared. Cancelling one branch must neither leave
        // its movement running nor release another graph's independent hold.
        private sealed class Hold
        {
            private readonly double limit;
            private double direct = double.NegativeInfinity;
            private readonly Dictionary<SkillsBrain, double> owners = new Dictionary<SkillsBrain, double>();

            internal Hold(double start, double seconds, SkillsBrain owner)
            {
                limit = start + HoldMost;
                Extend(start + seconds, owner);
            }

            internal void Extend(double end, SkillsBrain owner)
            {
                end = Math.Min(end, limit);
                if (owner == null) direct = Math.Max(end, direct);
                else
                {
                    double previous;
                    if (!owners.TryGetValue(owner, out previous) || end > previous) owners[owner] = end;
                }
            }

            internal bool Ended(double now, SkillsBrain leaving)
            {
                if (leaving != null && !owners.Remove(leaving)) return false;
                if (direct > now) return false;
                foreach (double end in owners.Values) if (end > now) return false;
                return true;
            }
        }
        private readonly Dictionary<short, Hold> keys = new Dictionary<short, Hold>();
        private readonly Dictionary<int, Hold> buttons = new Dictionary<int, Hold>();
        private readonly Func<bool> still;
        private bool lent;
        private int above = -1;
        internal Func<double> Now;
        internal int Downs, Ups, Moves;
        internal bool IssuedSince(int downs, int moves) { return Downs != downs || Moves != moves; }
        // Every act and every let go, with its time on the job's clock, latest lines kept.
        internal const int ActsMost = 500;
        private readonly List<string> acts = new List<string>();
        internal List<string> Acts { get { lock (acts) return new List<string>(acts); } }

        internal void Noted(string line) { lock (acts) SkillsData.Keep(acts, Now().ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + line, ActsMost); }

        internal SkillsHands(SkillsJob job)
        {
            this.job = job;
            Stopwatch watch = Stopwatch.StartNew();
            Now = () => watch.Elapsed.TotalSeconds;
            still = () => !job.Ended && SkillsGuard.Front() == job.Window && !Computer.HerOwnActing;
        }

        internal int Held { get { lock (gate) return keys.Count + buttons.Count; } }

        // Why a key name can't be pressed, or null with its code.
        internal static string KeyProblem(string name, out short code)
        {
            code = 0;
            name = (name ?? "").Trim().ToLowerInvariant();
            if (name.Length == 0) return "refused: no key";
            if (name.Length > 1 && name.Contains("+")) return "refused: one key a node, no combos";
            code = Computer.Code(name);
            if (code == 0) return "refused: no key called " + name;
            int plain = code & 0xFF;
            foreach (KeyValuePair<string, short[]> entry in RefusedKeys)
                if (Array.IndexOf(entry.Value, (short)plain) >= 0 && !(entry.Key == "esc" && Computer.StopKey != 0x1B)) return "refused: " + entry.Key + " is never pressed by a reflex";
            // Esc is free once a game has moved the stop key off it; the stop key never is.
            if (plain == (Computer.StopKey & 0xFF)) return "refused: " + Computer.StopName.ToLowerInvariant() + " is the stop key";
            return null;
        }

        internal static int ButtonOf(string name)
        {
            name = (name ?? "").Trim().ToLowerInvariant();
            return name == "" || name == "left" ? 0x0002 : name == "right" ? 0x0008 : name == "middle" ? 0x0020 : 0;
        }

        // Windows keeps a sent key out of a game running as admin while she isn't, and says nothing.
        private string Ignored()
        {
            if (above < 0) above = Computer.AboveHer(job.Window) ? 1 : 0;
            return above == 1 ? "refused: the game ignores sent input" : null;
        }

        // A key down for this long (a press is the shortest a game frame sees); held again, it stays down longer, never
        // past HoldMost from when it first went down.
        internal string Key(string name, double seconds, SkillsBrain owner = null)
        {
            short code;
            string why = KeyProblem(name, out code) ?? Ignored() ?? Ally(job.Sides.HitKey(code), null);
            if (why != null) return why;
            seconds = Math.Max(TapFor, Math.Min(HoldMost, seconds));
            lock (gate)
            {
                double now = Now();
                Hold held;
                if (keys.TryGetValue(code, out held)) { held.Extend(now + seconds, owner); return null; }
                if (!Computer.ReflexKey(code, false, still)) return "refused: its window isn't in front";
                keys[code] = new Hold(now, seconds, owner);
                Downs++;
            }
            return null;
        }

        // A button down for this long, where the cursor is or at a point inside the game. Never while they hold a button.
        internal string Button(string name, double seconds, double[] at, SkillsBrain owner = null, Func<double, bool> current = null, Point? borrowed = null)
        {
            int down = ButtonOf(name);
            if (down == 0) return "refused: no button called " + name;
            string why = Ignored();
            if (why != null) return why;
            if (Computer.TheirButton()) return "busy: mouse held";
            // An already aimed target still needs the ally check at the actual point.
            if (borrowed.HasValue && (at != null || current == null)) return "refused: missing hover check";
            why = Ally(job.Sides.HitButton(down), at == null ? borrowed : new Point((int)Math.Round(at[0]), (int)Math.Round(at[1])));
            if (why != null) return why;
            seconds = Math.Max(TapFor, Math.Min(HoldMost, seconds));
            lock (gate)
            {
                double now = Now();
                Hold held;
                if (buttons.TryGetValue(down, out held))
                {
                    if (at != null || borrowed.HasValue) return "busy: that button is held";
                    held.Extend(now + seconds, owner);
                    return null;
                }
                Func<bool> allowed = still;
                if (current != null) allowed = () => still() && current(job.Eyes.Now);
                if (at != null)
                {
                    if (buttons.Count > 0) return "busy: a button is held";
                    Point spot = new Point((int)Math.Round(at[0]), (int)Math.Round(at[1]));
                    if (!Computer.ClientArea(job.Window).Contains(spot)) return "refused: outside the game";
                    if (Computer.WindowAt(spot) != job.Window) return "refused: something covers the game there";
                    if (!allowed()) return "refused: window or click target changed";
                    Computer.ReflexBorrow(spot);
                    lent = true;
                }
                if (!Computer.ReflexButton(down, false, allowed))
                {
                    GiveBack();
                    return "refused: window or click target changed";
                }
                buttons[down] = new Hold(now, seconds, owner);
                Downs++;
            }
            return null;
        }

        // A hit (a key or button the game's sides call one) at its point, or else the game's aim point, inside an ally's
        // box is refused. With an ally kind in the game it fails closed: no detector, no reading or a stale one refuses it.
        private string Ally(bool hit, Point? at)
        {
            if (!hit || !job.Sides.AnyAlly) return null;
            if (job.Eyes.Detectors.Count == 0) return "refused: no eyes";
            double age;
            List<SkillsSighting> boxes = job.Eyes.Boxes(out age);
            if (boxes == null) return "refused: no reading";
            if (age > SkillsSides.FreshFor) return "refused: eyes stale";
            Point spot = at ?? job.Sides.AimIn(Computer.ClientArea(job.Window));
            foreach (SkillsSighting box in boxes)
                if (job.Sides.Of(box.Label) == SkillsSides.Ally && spot.X >= box.X && spot.X < box.X + box.Width && spot.Y >= box.Y && spot.Y < box.Y + box.Height) return "refused: ally";
            return null;
        }

        private Point lastMotion;

        internal string Nudge(double dx, double dy)
        {
            string why = Ignored();
            if (why != null) return why;
            int x = (int)Math.Round(Math.Max(-NudgeMost, Math.Min(NudgeMost, dx))), y = (int)Math.Round(Math.Max(-NudgeMost, Math.Min(NudgeMost, dy)));
            if (x == 0 && y == 0) return null;
            if (!Computer.ReflexNudge(x, y, still)) return "refused: its window isn't in front";
            lastMotion = new Point(x, y);
            Moves++;
            return null;
        }

        // Degrees by the game's measured full turn; refused until her own look has measured it.
        internal string Turn(double right, double up)
        {
            bool flipped;
            double full = Computer.ReflexTurn(job.App, out flipped);
            if (full <= 0) return "refused: not-measured: her look hasn't measured this game's turn yet";
            return Nudge(right * full / 360, (flipped ? up : -up) * full / 360);
        }

        // Lets go of a key, or everything when name is empty. Never refused.
        internal void LetGo(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) { LetGoAll(); return; }
            short code;
            KeyProblem(name, out code);
            int down = ButtonOf(name);
            lock (gate)
            {
                Hold held;
                if (code != 0 && keys.TryGetValue(code, out held)) Up(code);
                if (down != 0 && buttons.TryGetValue(down, out held)) UpButton(down);
                GiveBack();
            }
        }

        // What is due by now; the job's clock calls it before each tick.
        internal void Due() { Release(null); }

        internal void Release(SkillsBrain leaving)
        {
            lock (gate)
            {
                if (keys.Count == 0 && buttons.Count == 0) return;
                double now = Now();
                foreach (KeyValuePair<short, Hold> key in new List<KeyValuePair<short, Hold>>(keys)) if (key.Value.Ended(now, leaving)) Up(key.Key);
                foreach (KeyValuePair<int, Hold> button in new List<KeyValuePair<int, Hold>>(buttons)) if (button.Value.Ended(now, leaving)) UpButton(button.Key);
                GiveBack();
            }
        }

        internal void LetGoAll()
        {
            lock (gate)
            {
                foreach (short key in new List<short>(keys.Keys)) Up(key);
                foreach (int button in new List<int>(buttons.Keys)) UpButton(button);
                GiveBack();
            }
        }

        private void Up(short key)
        {
            keys.Remove(key);
            Ups++;
            Noted("up key 0x" + key.ToString("X2"));
            try { Computer.ReflexKey(key, true, null); }
            catch (Exception caught) { DesktopNeon.Brain.Caught(caught); }
        }

        private void UpButton(int down)
        {
            buttons.Remove(down);
            Ups++;
            Noted("up button 0x" + down.ToString("X4"));
            try { Computer.ReflexButton(down, true, null); }
            catch (Exception caught) { DesktopNeon.Brain.Caught(caught); }
        }

        private void GiveBack()
        {
            if (!lent || buttons.Count > 0) return;
            lent = false;
            Computer.GiveBack();
        }

        // The hooks, only while Reflexes is on. Let go is safe: it never presses anything.
        internal static void Hook(SkillsRules rules)
        {
            string[] key = { "key", "text" }, button = { "button", "text" }, hold = { "for", "number" };
            string[][] done = { new[] { "done", "true/false" } };
            rules.Hook(new SkillsHook { Name = "hands.press", Outs = done, Needs = new[] { key }, Act = (c, v) => Do(c, "hands.press", "key " + SkillsData.Text(c.Set("key")), (h, current) => h.Key(SkillsData.Text(c.Set("key")), TapFor)) });
            rules.Hook(new SkillsHook { Name = "hands.hold", Outs = done, Needs = new[] { key, hold }, Act = (c, v) => Do(c, "hands.hold", "key " + SkillsData.Text(c.Set("key")) + " for " + c.Number("for"), (h, current) => h.Key(SkillsData.Text(c.Set("key")), c.Number("for"), c.Brain)) });
            rules.Hook(new SkillsHook { Name = "hands.click", Ins = new[] { new[] { "at", "point" } }, Outs = done, Needs = new[] { button }, Act = (c, v) =>
            {
                double[] source = SkillsScreen.Point(SkillsData.Field(v, "at")) as double[];
                double[] at = source == null ? null : (double[])source.Clone();
                string name = SkillsData.Text(c.Set("button"));
                return Do(c, "hands.click", "button " + name, (h, current) =>
                    at == null ? "refused: no point to click" : h.Button(name, TapFor, at, null, current), at);
            } });
            rules.Hook(new SkillsHook { Name = "hands.mousehold", Outs = done, Needs = new[] { button, hold }, Act = (c, v) => Do(c, "hands.mousehold", "button " + SkillsData.Text(c.Set("button")) + " for " + c.Number("for"), (h, current) => h.Button(SkillsData.Text(c.Set("button")), c.Number("for"), null, c.Brain)) });
            rules.Hook(new SkillsHook { Name = "hands.turn", Outs = done, Needs = new[] { new[] { "right", "number" }, new[] { "up", "number" } }, Act = (c, v) => Do(c, "hands.turn", "right " + c.Number("right") + " up " + c.Number("up"), (h, current) => h.Turn(c.Number("right"), c.Number("up"))) });
            rules.Hook(new SkillsHook { Name = "hands.nudge", Outs = done, Needs = new[] { new[] { "x", "number" }, new[] { "y", "number" } }, Act = (c, v) => Do(c, "hands.nudge", "x " + c.Number("x") + " y " + c.Number("y"), (h, current) => h.Nudge(c.Number("x"), c.Number("y"))) });
            rules.Hook(new SkillsHook { Name = "hands.letgo", Safe = true, Needs = new[] { key }, Act = (c, v) =>
            {
                SkillsJob job = SkillsJobs.JobOf(c.Brain);
                if (job != null)
                {
                    job.Hands.Noted("hands.letgo " + SkillsData.Text(c.Set("key")));
                    int ups = job.Hands.Ups;
                    job.Hands.LetGo(SkillsData.Text(c.Set("key")));
                    if (job.Hands.Ups != ups && job.Learning != null) job.Learning.Interrupt(job.Eyes.Now);
                }
                return "";
            } });
        }

        // The control that went down, or the actual rounded mouse deltas. Never
        // retain the click location or claim that a requested hold ran to completion.
        internal static string LessonAction(string hook, string control, Point motion)
        {
            string name = (control ?? "").Trim();
            switch (hook)
            {
                case "hands.press":
                case "hands.hold":
                    return (hook == "hands.press" ? "Press " : "Hold ") + name.ToUpperInvariant();
                case "hands.click":
                case "hands.mousehold":
                    return (hook == "hands.click" ? "Click " : "Hold ") +
                        (name == "" ? "left" : name.ToLowerInvariant()) + " mouse button";
                case "hands.turn":
                case "hands.nudge":
                    return (hook == "hands.turn" ? "Turn" : "Move") + " mouse (X " + motion.X + ", Y " + motion.Y + ")";
                default: return "Unknown";
            }
        }

        private static object Do(SkillsContext context, string hook, string what, Func<SkillsHands, Func<double, bool>, string> act, double[] at = null)
        {
            SkillsJob job = SkillsJobs.JobOf(context.Brain);
            if (job != null && !job.Places.Allows(context))
            {
                context.Brain.Refused(hook, "Visit held. Check the current image and result before another input.");
                return false;
            }
            SkillsLessons learning = job == null ? null : job.Learning;
            bool held = learning != null && job.Hands.Held != 0;
            Func<double, bool> current = null;
            if (learning != null && !learning.ReserveInput(context.Brain, context.Run, job.Eyes.Now,
                context.Brain.LessonReady != null, held, hook, at, out current)) return false;
            int downs = job == null ? 0 : job.Hands.Downs;
            int moves = job == null ? 0 : job.Hands.Moves;
            int rejected = Computer.RejectedInputs;
            string why = "refused: no job runs it";
            try
            {
                if (job != null) why = act(job.Hands, current);
                if (Computer.RejectedInputs != rejected) why = "refused: Windows rejected the input";
            }
            finally
            {
                // Renewing a hold and rounding a movement to zero both return done.
                if (learning != null)
                {
                    bool issued = why == null && job.Hands.IssuedSince(downs, moves);
                    string action = null;
                    if (issued && (context.Brain.Graph.Lesson != null || SkillsScreen.InDetour(context.Brain)))
                    {
                        string pin = hook == "hands.press" || hook == "hands.hold" ? "key" : "button";
                        action = LessonAction(hook, SkillsData.Text(context.Set(pin)), job.Hands.lastMotion);
                    }
                    learning.Dispatch(context.Brain, issued, job.Eyes.Now, held, action);
                }
            }
            if (job != null)
            {
                job.Places.Dispatch(context, why == null && job.Hands.Downs != downs, job.Eyes.Now);
                context.Brain.LastInput = hook;
                if (why == null) context.Brain.Sent++;
                else context.Brain.RefusedCount++;
            }
            if (job != null) job.Hands.Noted(hook + " " + what + ": " + (why ?? "done"));
            if (why == null) return true;
            context.Brain.Refused(hook, why);
            return false;
        }
    }

    // Lets go of a job's held input the moment another window comes in front, not at its next tick. Its thread lives only
    // while a job runs.
    internal static class SkillsFront
    {
        private delegate void Changed(IntPtr hook, uint kind, IntPtr window, int item, int child, uint thread, uint time);
        [StructLayout(LayoutKind.Sequential)] private struct Message { internal IntPtr Window; internal uint Kind; internal IntPtr Wide, Low; internal uint Time; internal int X, Y; }
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, Changed proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern int GetMessage(out Message message, IntPtr window, uint first, uint last);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, IntPtr wide, IntPtr low);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        private const uint ForegroundChanged = 0x0003, Quit = 0x0012;
        private static readonly object gate = new object();
        private static readonly Changed changed = delegate { SkillsJobs.Fronted(); };
        private static Thread thread;
        private static uint threadId;

        internal static bool Running { get { lock (gate) return thread != null; } }

        internal static void Start()
        {
            ManualResetEvent ready;
            lock (gate)
            {
                if (thread != null) return;
                ready = new ManualResetEvent(false);
                thread = new Thread(Pump) { IsBackground = true, Name = "Skills front" };
                thread.Start(ready);
            }
            ready.WaitOne(1000);
            ready.Close();
        }

        internal static void Stop()
        {
            lock (gate)
            {
                if (thread == null) return;
                PostThreadMessage(threadId, Quit, IntPtr.Zero, IntPtr.Zero);
                thread = null;
            }
        }

        private static void Pump(object ready)
        {
            Message message;
            threadId = GetCurrentThreadId();
            PeekMessage(out message, IntPtr.Zero, 0, 0, 0);
            IntPtr hook = SetWinEventHook(ForegroundChanged, ForegroundChanged, IntPtr.Zero, changed, 0, 0, 0);
            try { ((ManualResetEvent)ready).Set(); }
            catch (ObjectDisposedException) { }
            // Stopped before its queue was there to hear it: it ends here instead.
            lock (gate) if (thread != Thread.CurrentThread) { if (hook != IntPtr.Zero) UnhookWinEvent(hook); return; }
            try { while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { } }
            finally { if (hook != IntPtr.Zero) UnhookWinEvent(hook); }
        }
    }
}
