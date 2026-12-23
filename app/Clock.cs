using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    // Her one clock: every timed thing is a named entry on one due list, and one thread sleeps to the soonest, a second
    // at most. Window work is posted, which a busy window can't starve; off-thread work goes to the pool.
    internal static class Clock
    {
        private sealed class Job
        {
            internal string Name;
            internal long Due, WasDue, Yielded;
            internal long Every;
            internal Action Run;
            internal SynchronizationContext Thread;
            internal bool Window, Frame, Queued;

            // Window work runs on the window thread that asked for it, as a window timer does, else on hers.
            internal SynchronizationContext To { get { return Thread ?? ui; } }
        }

        private sealed class Cost
        {
            internal long Runs;
            internal double Ms;
        }

        private static readonly object gate = new object();
        private static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Cost> costs = new Dictionary<string, Cost>(StringComparer.Ordinal);
        private static SynchronizationContext ui;
        private static int uiThread;
        private static System.Threading.Thread counter;
        private static long ticks, frames, idleTicks;
        // When the clock's thread means to wake next. A repeat that finishes in time for that waits for it, so each run is
        // one wake, not a second to look again; one that ran late wakes it.
        private static long planned;
        private static double frameMs;
        private static int numbered;

        private static long Now { get { return Stopwatch.GetTimestamp(); } }

        // Her panels' moving parts, 120 a second. Windows wakes a wait about every 15.6 ms, so while an entry this quick
        // is on the list the clock asks for 1 ms waits, and gives them back once none is.
        internal const int PanelMs = 8;
        internal const int YieldMs = 2;
        private const int FineMs = 10;
        private static bool fine;
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint milliseconds);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint milliseconds);

        // For the checks: whether the clock holds 1 ms waits now, and how often its thread has woken.
        internal static bool Fine { get { return fine; } }
        internal static long Wakes { get { lock (gate) return ticks; } }

        // Wakes that found nothing due: woken early by Windows' coarse timer, or pulsed for nothing.
        internal static long IdleWakes { get { lock (gate) return idleTicks; } }

        private static long Span(double ms) { return (long)(Math.Max(0, ms) * Stopwatch.Frequency / 1000); }

        // Her window's thread, set once as she is made; window work added earlier waits for it.
        internal static void Start()
        {
            lock (gate)
            {
                if (ui != null) return;
                uiThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                ui = SynchronizationContext.Current;
                Monitor.PulseAll(gate);
            }
        }

        internal static bool OnUi { get { return System.Threading.Thread.CurrentThread.ManagedThreadId == uiThread; } }

        // A name of its own for each copy, so two of the same window keep two entries; the readout counts them by the name.
        internal static string Named(string name) { return name + "#" + Interlocked.Increment(ref numbered); }

        // Window work every so often, the first run one interval from now (or at once with soon). Same name replaces it.
        internal static void Every(string name, TimeSpan every, Action run, bool soon = false)
        {
            long span = Math.Max(Span(1), Span(every.TotalMilliseconds));
            Put(name, soon ? Now : Now + span, span, run, true, false);
        }

        // Window work once after a wait; the same name again moves it (a debounce is just this, called on each change).
        internal static void After(string name, TimeSpan wait, Action run) { Put(name, Now + Span(wait.TotalMilliseconds), 0, run, true, false); }

        // Work once after a wait on a pool thread, never through her window's queue.
        internal static void AfterOff(string name, TimeSpan wait, Action run) { Put(name, Now + Span(wait.TotalMilliseconds), 0, run, false, false); }

        // Moves a waiting entry to a new due time from now, keeping its run and repeat.
        internal static bool Move(string name, TimeSpan wait)
        {
            lock (gate)
            {
                Job job;
                if (!jobs.TryGetValue(name, out job)) return false;
                job.Due = Now + Span(wait.TotalMilliseconds);
                Monitor.PulseAll(gate);
            }
            return true;
        }

        // A repeating entry's new interval, its next run one interval from now.
        internal static bool Retime(string name, TimeSpan every)
        {
            lock (gate)
            {
                Job job;
                if (!jobs.TryGetValue(name, out job)) return false;
                job.Every = Math.Max(Span(1), Span(every.TotalMilliseconds));
                job.Due = Now + job.Every;
                Monitor.PulseAll(gate);
            }
            return true;
        }

        internal static void Stop(string name) { lock (gate) jobs.Remove(name); }

        internal static bool Has(string name) { lock (gate) return jobs.ContainsKey(name); }

#if CHECKS
        // Her clock's entries by name, for the leak probe.
        internal static string[] JobNames() { lock (gate) { string[] names = new string[jobs.Count]; jobs.Keys.CopyTo(names, 0); return names; } }
#endif

        private static void Put(string name, long due, long every, Action run, bool window, bool frame)
        {
            lock (gate)
            {
                Job job;
                if (!jobs.TryGetValue(name, out job) || job.Queued)
                {
                    job = new Job { Name = name };
                    jobs[name] = job;
                }
                job.Due = due;
                job.Every = every;
                job.Run = run;
                job.Window = window;
                job.Frame = frame;
                job.Thread = window ? SynchronizationContext.Current as System.Windows.Forms.WindowsFormsSynchronizationContext : null;
                if (counter == null)
                {
                    counter = new System.Threading.Thread(Count) { IsBackground = true, Name = "Capri clock", Priority = ThreadPriority.AboveNormal };
                    counter.Start();
                }
                Monitor.PulseAll(gate);
            }
        }

        // How early an entry may run on a wake that comes before it: none with fine waits, else under a coarse tick and
        // never more than a quarter of its repeat, so a quick repeat keeps its pace; never inside a window repeat's yield.
        private const int SlackMs = 12;
        private static long Slack(Job job)
        {
            if (fine) return 0;
            return job.Every > 0 ? Math.Min(Span(SlackMs), job.Every / 4) : Span(SlackMs);
        }

        // The clock's one thread: sleep to the soonest entry, a second at most, then send out whatever is due. A repeat
        // out or still running isn't sent again, so a long tick has the next one after it, behind what it posted.
        private static void Count()
        {
            List<Job> due = new List<Job>();
            while (true)
            {
                bool quick = false;
                lock (gate)
                {
                    long now = Now, next = now + Span(1000), short_ = Span(FineMs);
                    foreach (Job job in jobs.Values)
                    {
                        if (job.Every > 0 && job.Every <= short_) quick = true;
                        // A repeat still running counts by its next due time when that is still ahead.
                        bool waiting = !job.Queued || job.Every > 0 && job.Due > now;
                        if (job.Due < next && waiting && (!job.Window || job.To != null)) next = job.Due;
                    }
                    planned = next;
                    if (quick != fine)
                    {
                        try { if (quick) quick = timeBeginPeriod(1) == 0; else timeEndPeriod(1); }
                        catch (Exception) { quick = false; }
                        fine = quick;
                    }
                    if (next > now) Monitor.Wait(gate, (int)Math.Max(1, Math.Min(1000, (next - now) * 1000 / Stopwatch.Frequency)));
                    now = Now;
                    ticks++;
                    // Windows' coarse timer wakes this thread a little early as often as not; work due within a slack of now
                    // runs on this wake, where waiting again would cost a whole coarse tick and a wake for nothing.
                    foreach (Job job in jobs.Values)
                        if (job.Due <= now + Slack(job) && now >= job.Yielded && !job.Queued && (!job.Window || job.To != null)) due.Add(job);
                    if (due.Count == 0) idleTicks++;
                    foreach (Job job in due)
                    {
                        job.Queued = true;
                        // Lateness counts from the post: a wake of this thread's own that came late isn't her window held.
                        job.WasDue = Math.Max(job.Due, now);
                        if (job.Every > 0) job.Due = now + job.Every;
                        else jobs.Remove(job.Name);
                    }
                }
                foreach (Job job in due)
                {
                    try
                    {
                        if (job.Window)
                        {
                            if (TimerWatch.Counting) TimerWatch.Posted("clock " + (job.Name.IndexOf('#') > 0 ? job.Name.Substring(0, job.Name.IndexOf('#')) : job.Name));
                            job.To.Post(RunOne, job);
                        }
                        else ThreadPool.QueueUserWorkItem(RunOne, job);
                    }
                    catch (Exception) { lock (gate) job.Queued = false; }
                }
                due.Clear();
            }
        }

        private static void RunOne(object what)
        {
            Job job = (Job)what;
            long started = Now;
            Stopwatch took = Stopwatch.StartNew();
            // A repeat stopped after it was queued doesn't run once more.
            if (job.Every > 0) { Job live; lock (gate) if (!jobs.TryGetValue(job.Name, out live) || live != job) { job.Queued = false; return; } }
            try { job.Run(); }
            catch (Exception caughtOne)
            {
                // Which job threw, for her log: the caught line alone names only this file.
                CapriDesktop.Brain.Log("clock", -1, "The job " + job.Name + " threw " + caughtOne.GetType().Name + ".");
                CapriDesktop.Brain.Caught(caughtOne);
            }
            // Run: counted back in. A window repeat waits YieldMs before the next, so her window's queue empties now
            // and then: Windows only sends a window timer's tick (Door 2's other screens) when nothing waits.
            lock (gate)
            {
                job.Queued = false;
                if (job.Every > 0 && job.Window) { job.Yielded = Now + Span(YieldMs); job.Due = Math.Max(job.Due, job.Yielded); }
                if (job.Every > 0 && job.Due < planned) Monitor.PulseAll(gate);
            }
            double ms = took.Elapsed.TotalMilliseconds;
            int mark = job.Name.IndexOf('#');
            string plain = mark > 0 ? job.Name.Substring(0, mark) : job.Name;
            lock (costs)
            {
                Cost cost;
                if (!costs.TryGetValue(plain, out cost)) { cost = new Cost(); costs[plain] = cost; }
                cost.Runs++;
                cost.Ms += ms;
                if (job.Frame) { frames++; frameMs += ms; }
            }
            // A step inside it that stalled has named itself already.
            if (job.Window && ms > StallMs && Interlocked.Read(ref stallAt) < started) Stalled(plain, ms);
            if (job.Window) Ran(plain, started, Now);
            // Started well after it was due: something no entry names held her window (a click, a page drawn). Counted
            // once her window has gone idle or run an entry on time, so her own start isn't one.
            double late = (started - job.WasDue) * 1000.0 / Stopwatch.Frequency;
            if (job.Window && !settled && late <= StallMs) settled = true;
            int collected = GC.CollectionCount(2);
            if (job.Window && settled && late > StallMs && Interlocked.Read(ref stallAt) < job.WasDue)
            {
                string queued = BackToBack(job.WasDue, started, late);
                Stalled(queued ?? Unnamed + ", after " + LastMessage.Said() + (collected != fullCollections ? ", a full garbage collection in it" : ""), late);
            }
            fullCollections = collected;
        }

        // Her window's last runs, a name, start and end each. Windows hands posted work over in batches, so a late entry
        // is often only her own short ones run back to back; those are named instead of her window's own work.
        private const int Kept = 32;
        private static readonly string[] ranName = new string[Kept];
        private static readonly long[] ranFrom = new long[Kept], ranTo = new long[Kept];
        private static int ranNext;

        private static void Ran(string name, long from, long to)
        {
            lock (ranName)
            {
                ranName[ranNext] = name;
                ranFrom[ranNext] = from;
                ranTo[ranNext] = to;
                ranNext = (ranNext + 1) % Kept;
            }
        }

        // The entries that ran between due and start, biggest first, when they fill at least half the wait; else null.
        private static string BackToBack(long due, long start, double late)
        {
            Dictionary<string, double> took = new Dictionary<string, double>(StringComparer.Ordinal);
            double all = 0;
            lock (ranName)
                for (int i = 0; i < Kept; i++)
                {
                    if (ranName[i] == null || ranTo[i] <= due || ranFrom[i] >= start) continue;
                    double ms = (Math.Min(ranTo[i], start) - Math.Max(ranFrom[i], due)) * 1000.0 / Stopwatch.Frequency;
                    double had;
                    took.TryGetValue(ranName[i], out had);
                    took[ranName[i]] = had + ms;
                    all += ms;
                }
            if (all < late / 2) return null;
            List<KeyValuePair<string, double>> most = new List<KeyValuePair<string, double>>(took);
            most.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            List<string> said = new List<string>();
            for (int i = 0; i < most.Count && i < 3; i++) said.Add(most[i].Key);
            return "back to back: " + string.Join(", ", said.ToArray()) + (most.Count > 3 ? " and " + (most.Count - 3) + " more" : "");
        }

#if CHECKS
        // For the stall guard's check: three short entries recorded back to back in a span no live run reaches, and what
        // a late entry behind them is named.
        internal static string BackToBackSaid()
        {
            long ms = Stopwatch.Frequency / 1000, from = Now + Stopwatch.Frequency * 3600;
            Ran("queued stand-in a", from, from + 35 * ms);
            Ran("queued stand-in b", from + 35 * ms, from + 70 * ms);
            Ran("queued stand-in c", from + 70 * ms, from + 105 * ms);
            return BackToBack(from, from + 105 * ms, 105);
        }
#endif

        // Her window's budget: a run past StallMs is a stall, named by what ran, logged once a minute a name; a window
        // entry starting StallMs late names what held it by the message before.
        internal const int FrameMs = 8, StallMs = 50;
        private static long stallCount, stallAt;
        private static readonly Dictionary<string, double[]> stalls = new Dictionary<string, double[]>(StringComparer.Ordinal);
        private static readonly Dictionary<string, long> stallSaid = new Dictionary<string, long>(StringComparer.Ordinal);
        internal const string Unnamed = "her windows' own work";

        // Work handed to a window from another thread, timed: one that runs long is a stall named for it, where it showed as
        // her windows' own work after a posted message. Nothing when the window is gone.
        internal static void PostTo(System.Windows.Forms.Control window, string name, Action work)
        {
            if (window == null || window.IsDisposed || !window.IsHandleCreated) return;
            Action timed = delegate
            {
                long from = Stopwatch.GetTimestamp();
                try { work(); }
                finally
                {
                    double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
                    if (ms > StallMs) Stalled("posted from " + name, ms);
                }
            };
            try { window.BeginInvoke(timed); } catch (InvalidOperationException) { }
        }

        internal static void Stalled(string name, double ms)
        {
            long now = Now;
            bool say;
            lock (stalls)
            {
                stallCount++;
                Interlocked.Exchange(ref stallAt, now);
                double[] had;
                if (!stalls.TryGetValue(name, out had)) stalls[name] = had = new double[2];
                had[0]++;
                if (ms > had[1]) had[1] = ms;
                long said;
                say = !stallSaid.TryGetValue(name, out said) || now - said > Stopwatch.Frequency * 60;
                if (say) stallSaid[name] = now;
            }
            if (say) CapriDesktop.Brain.Log("stall", -1, name + " held her window " + Math.Round(ms) + " ms");
        }

        internal static long Stalls { get { lock (stalls) return stallCount; } }

        // Each stalled name with how many times so far, so a span's own stalls can be told from earlier ones.
        internal static Dictionary<string, double> StallCounts()
        {
            Dictionary<string, double> counts = new Dictionary<string, double>(StringComparer.Ordinal);
            lock (stalls) foreach (KeyValuePair<string, double[]> one in stalls) counts[one.Key] = one.Value[0];
            return counts;
        }

        // The longest a name has held her window so far, nought if it never has.
        internal static double StallWorst(string name)
        {
            double[] had;
            lock (stalls) return stalls.TryGetValue(name, out had) ? had[1] : 0;
        }

        // Each stalled name with its count and worst, worst first.
        internal static string StallsSaid()
        {
            List<KeyValuePair<string, double[]>> all;
            lock (stalls) all = new List<KeyValuePair<string, double[]>>(stalls);
            all.Sort(delegate(KeyValuePair<string, double[]> a, KeyValuePair<string, double[]> b) { return b.Value[1].CompareTo(a.Value[1]); });
            List<string> said = new List<string>();
            foreach (KeyValuePair<string, double[]> one in all) said.Add(one.Key + " x" + one.Value[0] + " (worst " + Math.Round(one.Value[1]) + " ms)");
            return said.Count == 0 ? "none" : string.Join(", ", said.ToArray());
        }

        // Started once, on her window thread: the last message kept, so a late entry can say what came before it.
        internal static void Guard()
        {
            System.Windows.Forms.Application.AddMessageFilter(new LastMessage());
            EventHandler idle = null;
            idle = delegate { settled = true; System.Windows.Forms.Application.Idle -= idle; };
            System.Windows.Forms.Application.Idle += idle;
        }

        private static volatile bool settled;
        private static int fullCollections;

#if CHECKS
        internal static int HandOverMessage { get { return LastMessage.HandOver; } }
        internal static int KeptCallbacks { get { return LastMessage.KeptCallbacks; } }

        // Her window's last-message filter, as her start adds it, and what it would say after the message given.
        internal static string SaidAfter(System.Windows.Forms.Message m)
        {
            new LastMessage().PreFilterMessage(ref m);
            return LastMessage.Said();
        }
#endif

        // The last message her window thread took, kept as two numbers, so a stall no entry names says what came before
        // it: a click, a key, a drawing, and on which control (its kind and name, never its text).
        private sealed class LastMessage : System.Windows.Forms.IMessageFilter
        {
            private static int message;
            private static IntPtr window;
            // The first entries waiting when work was last handed over, kept as they are; named only when a stall is said.
            private static readonly object[] handed = new object[3];
            private static int handedCount;

#if CHECKS
            internal static int KeptCallbacks { get { return Array.FindAll(handed, entry => entry != null).Length; } }
#endif

            // Only the most recent message can explain a stall. Old entries can hold whole controls through their delegates.
            private static void ForgetHanded()
            {
                Array.Clear(handed, 0, handed.Length);
                handedCount = 0;
            }

            public bool PreFilterMessage(ref System.Windows.Forms.Message m)
            {
                if (handedCount != 0) ForgetHanded();
                message = m.Msg;
                window = m.HWnd;
                if (m.Msg == HandOver) KeepHanded(m.HWnd);
                return false;
            }

            [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string name);

            // The message WinForms posts when work is handed to a window from another thread (BeginInvoke, an await).
            internal static readonly int HandOver = RegisterWindowMessage("WindowsForms12_ThreadCallbackMessage");
            private const System.Reflection.BindingFlags Inside = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            private static readonly System.Reflection.FieldInfo Queued = typeof(System.Windows.Forms.Control).GetField("threadCallbackList", Inside);

            private static void KeepHanded(IntPtr to)
            {
                try
                {
                    System.Windows.Forms.Control on = Queued == null ? null : System.Windows.Forms.Control.FromHandle(to);
                    System.Collections.Queue queue = on == null ? null : Queued.GetValue(on) as System.Collections.Queue;
                    if (queue == null) return;
                    lock (queue)
                    {
                        handedCount = queue.Count;
                        int i = 0;
                        foreach (object entry in queue) { if (i == handed.Length) break; handed[i++] = entry; }
                    }
                }
                catch (Exception) { ForgetHanded(); }
            }

            // The work last handed over, named by the methods that handed it over, three at most.
            internal static string HandedSaid()
            {
                int count = handedCount;
                if (count == 0) return null;
                List<string> names = new List<string>();
                for (int i = 0; i < Math.Min(handed.Length, count); i++)
                {
                    try { names.Add(handed[i] == null ? "?" : WorkName(handed[i])); }
                    catch (Exception) { names.Add("?"); }
                }
                return string.Join(", ", names.ToArray()) + (count > handed.Length ? " and " + (count - handed.Length) + " more" : "");
            }

            // One queued entry: its delegate, or what work posted through the thread's context carries; a clock entry by
            // its name, a wrapper by the work it wraps, an await by the method that awaited.
            private static string WorkName(object entry)
            {
                System.Reflection.FieldInfo method = entry.GetType().GetField("method", Inside), args = entry.GetType().GetField("args", Inside);
                object[] carried = args == null ? null : args.GetValue(entry) as object[];
                if (carried != null && carried.Length == 1 && carried[0] is Job) return ((Job)carried[0]).Name;
                Delegate work = method == null ? null : method.GetValue(entry) as Delegate;
                if (carried != null && carried.Length == 1 && carried[0] is Delegate) work = (Delegate)carried[0];
                return work == null ? "?" : DelegateName(work, 0);
            }

            private static string DelegateName(Delegate work, int depth)
            {
                object target = work.Target;
                if (target != null)
                {
                    System.Reflection.FieldInfo machine = target.GetType().GetField("m_stateMachine", Inside);
                    object awaited = machine == null ? null : machine.GetValue(target);
                    if (awaited != null) return Plain(awaited.GetType());
                    // A closure that wraps other work (a timed post): named by what it wraps.
                    if (depth < 3 && target.GetType().Name.StartsWith("<", StringComparison.Ordinal))
                        foreach (System.Reflection.FieldInfo field in target.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                        {
                            Delegate inner = typeof(Delegate).IsAssignableFrom(field.FieldType) ? field.GetValue(target) as Delegate : null;
                            if (inner != null) return DelegateName(inner, depth + 1);
                        }
                }
                return (work.Method.DeclaringType != null ? Plain(work.Method.DeclaringType) + "." : "") + CapriDesktop.Companion.Sender(work);
            }

            // A type's name without the compiler's: "<Load>d__5" is Load in its class, a closure is its class.
            private static string Plain(Type type)
            {
                System.Text.RegularExpressions.Match inside = System.Text.RegularExpressions.Regex.Match(type.Name, "^<([A-Za-z0-9_]+)>");
                string outer = type.DeclaringType != null ? type.DeclaringType.Name : null;
                if (inside.Success) return (outer != null ? outer + "." : "") + inside.Groups[1].Value;
                return type.Name.StartsWith("<", StringComparison.Ordinal) && outer != null ? outer : type.Name;
            }

            internal static string Said()
            {
                int m = message;
                string what = m == 0x000F ? "drawing" : m >= 0x0200 && m <= 0x020E ? "the mouse" : m >= 0x0100 && m <= 0x0109 ? "a key"
                    : m == 0x0113 ? "a window timer" : m == HandOver && handedCount > 0 ? "work handed over (" + HandedSaid() + ")" : "message 0x" + m.ToString("X4");
                System.Windows.Forms.Control on = null;
                try { on = System.Windows.Forms.Control.FromChildHandle(window); } catch (Exception) { }
                if (on == null) return what;
                System.Windows.Forms.Control top = on.FindForm();
                string named = string.IsNullOrEmpty(on.Name) ? on.GetType().Name : on.Name;
                return what + " on " + named + (top != null && top != on ? " in " + top.GetType().Name : "");
            }
        }

        // A window timer's shape on the due list, so a timer moves over by its type alone: Tick runs every Interval ms
        // while it is enabled, on her thread, and a new Interval restarts the wait. A tick sent before a stop is dropped.
        internal class Ticker : IDisposable
        {
            private readonly string name;
            private readonly bool frame;
            private int interval = 100, generation;
            private bool enabled;

            internal event EventHandler Tick;

            internal object Tag;

            internal Ticker(string name) : this(name, false) { }

            protected Ticker(string name, bool frame)
            {
                this.name = Named(name);
                this.frame = frame;
            }

            internal int Interval
            {
                get { return interval; }
                set
                {
                    if (value < 1) throw new ArgumentOutOfRangeException("value");
                    if (interval == value) return;
                    interval = value;
                    if (enabled) Arm();
                }
            }

            internal bool Enabled
            {
                get { return enabled; }
                set { if (value) Start(); else Stop(); }
            }

            internal void Start()
            {
                if (enabled) return;
                enabled = true;
                Arm();
            }

            internal void Stop()
            {
                if (!enabled) return;
                enabled = false;
                generation++;
                Clock.Stop(name);
            }

            public void Dispose() { Stop(); Tick = null; }

            private void Arm()
            {
                int mine = ++generation;
                long span = Span(interval);
                Put(name, Now + span, span, delegate { Fire(mine); }, true, frame);
            }

            private void Fire(int mine)
            {
                EventHandler run = Tick;
                if (enabled && mine == generation && run != null) run(this, EventArgs.Empty);
            }
        }

        // Something that moves: a Ticker counted as drawing, so the readout shows frames apart from jobs.
        internal sealed class Frames : Ticker
        {
            internal Frames(string name) : base(name, true) { Interval = 33; }
        }

        // A thread timer's shape on the due list: its callback runs on the pool, so a held window can't hold it back.
        internal sealed class OffTimer : IDisposable
        {
            private readonly string name;
            private readonly TimerCallback callback;
            private readonly object state;
            private int generation;
            private bool disposed;

            internal OffTimer(string name, TimerCallback callback, object state = null, int due = Timeout.Infinite, int period = Timeout.Infinite)
            {
                this.name = Named(name);
                this.callback = callback;
                this.state = state;
                Change(due, period);
            }

            internal OffTimer(string name, TimerCallback callback, object state, TimeSpan due, TimeSpan period) : this(name, callback, state, Ms(due), Ms(period)) { }

            private static int Ms(TimeSpan span) { return span == Timeout.InfiniteTimeSpan ? Timeout.Infinite : (int)Math.Min(int.MaxValue, span.TotalMilliseconds); }

            // As Timer.Change: Timeout.Infinite for due stops it, for period runs it once.
            internal bool Change(int due, int period)
            {
                int mine;
                lock (gate)
                {
                    if (disposed) return false;
                    mine = ++generation;
                }
                if (due == Timeout.Infinite) { Clock.Stop(name); return true; }
                long every = period == Timeout.Infinite || period <= 0 ? 0 : Span(period);
                Put(name, Now + Span(due), every, delegate { Fire(mine); }, false, false);
                return true;
            }

            internal bool Change(TimeSpan due, TimeSpan period) { return Change(Ms(due), Ms(period)); }

            private void Fire(int mine)
            {
                lock (gate) if (disposed || mine != generation) return;
                callback(state);
            }

            public void Dispose()
            {
                lock (gate) { disposed = true; generation++; }
                Clock.Stop(name);
            }
        }

        // Her own CPU as a share of one core over the last ten seconds, -1 until first measured; read on the clock's pool
        // lane, so measuring never touches her window.
        internal static double CpuNow = -1;
        private static TimeSpan cpuWas;
        private static long cpuAt, framesWas, loggedAt;
        private static readonly long clockStarted = Stopwatch.GetTimestamp();
        private static double frameMsWas;
        internal static double FrameMsNow, WakesNow;
        // The entries that cost most over the last ten seconds, dearest first, as "name ms".
        internal static string[] DearestNow = new string[0];
        private static long wakesWas;
        private static readonly Dictionary<string, double> msWas = new Dictionary<string, double>(StringComparer.Ordinal);
        private static OffTimer measuring;

        // Starts the measuring once: every ten seconds her CPU and frame time, and every five minutes a line in her log.
        internal static void Measure()
        {
            if (measuring != null) return;
            measuring = new OffTimer("measure", delegate { Sample(); }, null, 10000, 10000);
        }

        private static void Sample()
        {
            TimeSpan used;
            using (Process self = Process.GetCurrentProcess()) used = self.TotalProcessorTime;
            long now = Now;
            double seconds = cpuAt == 0 ? 0 : (now - cpuAt) * 1.0 / Stopwatch.Frequency;
            if (seconds > 0) CpuNow = (used - cpuWas).TotalMilliseconds / (seconds * 1000) * 100;
            cpuWas = used;
            cpuAt = now;
            lock (costs)
            {
                long drawn = frames - framesWas;
                FrameMsNow = drawn > 0 ? (frameMs - frameMsWas) / drawn : 0;
                framesWas = frames;
                frameMsWas = frameMs;
                if (seconds > 0) WakesNow = (ticks - wakesWas) / seconds;
                wakesWas = ticks;
                List<KeyValuePair<string, double>> spent = new List<KeyValuePair<string, double>>();
                foreach (KeyValuePair<string, Cost> one in costs)
                {
                    double was;
                    msWas.TryGetValue(one.Key, out was);
                    if (one.Value.Ms - was > 0.05) spent.Add(new KeyValuePair<string, double>(one.Key, one.Value.Ms - was));
                    msWas[one.Key] = one.Value.Ms;
                }
                spent.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
                List<string> dearest = new List<string>();
                for (int i = 0; i < Math.Min(3, spent.Count); i++) dearest.Add(spent[i].Key + " " + Math.Round(spent[i].Value) + " ms");
                DearestNow = dearest.ToArray();
            }
            if (loggedAt == 0) loggedAt = now;
            if ((now - loggedAt) / Stopwatch.Frequency < 300) return;
            loggedAt = now;
            CapriDesktop.Brain.Log("clock", -1, Summary(5));
            CapriDesktop.Brain.Log("memory", -1, MemorySaid());
        }

        // Her memory and Windows' objects, a line every five minutes, so growth over a long session shows.
        internal static string MemorySaid()
        {
            int scheduled;
            lock (gate) scheduled = jobs.Count;
            return "managed " + (GC.GetTotalMemory(false) >> 20) + " MB, collections " + GC.CollectionCount(0) + "/" + GC.CollectionCount(1) + "/" + GC.CollectionCount(2)
                + " (gen 0/1/2), " + System.Runtime.GCSettings.LatencyMode + "; " + WindowUse.Read()
                + ", clock minutes " + (Now - clockStarted) / Stopwatch.Frequency / 60 + ", jobs " + scheduled;
        }

        // Each entry's time so far, for a stretch's own cost: what ran while the Mainframe was dragged.
        internal static Dictionary<string, double> SpentSoFar()
        {
            Dictionary<string, double> now = new Dictionary<string, double>(StringComparer.Ordinal);
            lock (costs) foreach (KeyValuePair<string, Cost> one in costs) now[one.Key] = one.Value.Ms;
            return now;
        }

        // What ran since a SpentSoFar, dearest first, as "name ms".
        internal static string SpentSince(Dictionary<string, double> before, int dearest)
        {
            List<KeyValuePair<string, double>> spent = new List<KeyValuePair<string, double>>();
            foreach (KeyValuePair<string, double> one in SpentSoFar())
            {
                double was;
                before.TryGetValue(one.Key, out was);
                if (one.Value - was >= 1) spent.Add(new KeyValuePair<string, double>(one.Key, one.Value - was));
            }
            spent.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            List<string> said = new List<string>();
            for (int i = 0; i < Math.Min(dearest, spent.Count); i++) said.Add(spent[i].Key + " " + Math.Round(spent[i].Value) + " ms");
            return said.Count == 0 ? "nothing over 1 ms" : string.Join(", ", said.ToArray());
        }

        // One line: CPU, frame time, wakes and the dearest entries.
        // Each entry's runs so far, for counting what woke her over a while.
        internal static Dictionary<string, long> Runs()
        {
            Dictionary<string, long> made = new Dictionary<string, long>(StringComparer.Ordinal);
            lock (costs) foreach (KeyValuePair<string, Cost> one in costs) made[one.Key] = one.Value.Runs;
            return made;
        }

        internal static string Summary(int dearest)
        {
            List<KeyValuePair<string, Cost>> all;
            lock (costs) all = new List<KeyValuePair<string, Cost>>(costs);
            all.Sort(delegate(KeyValuePair<string, Cost> a, KeyValuePair<string, Cost> b) { return b.Value.Ms.CompareTo(a.Value.Ms); });
            StringBuilder text = new StringBuilder();
            text.Append("cpu ").Append(CpuNow < 0 ? "?" : Math.Round(CpuNow, 1) + "%").Append(", frame ").Append(Math.Round(FrameMsNow, 2)).Append(" ms, wakes ").Append(ticks).Append(", stalls ").Append(Stalls);
            for (int i = 0; i < Math.Min(dearest, all.Count); i++)
                text.Append(i == 0 ? "; " : ", ").Append(all[i].Key).Append(" ").Append(Math.Round(all[i].Value.Ms)).Append(" ms in ").Append(all[i].Value.Runs);
            return text.ToString();
        }

        // Wakes and frames so far, and each entry by its cost, dearest first: the Settings readout and her log.
        internal static string Readout()
        {
            List<KeyValuePair<string, Cost>> all;
            lock (costs) all = new List<KeyValuePair<string, Cost>>(costs);
            all.Sort(delegate(KeyValuePair<string, Cost> a, KeyValuePair<string, Cost> b) { return b.Value.Ms.CompareTo(a.Value.Ms); });
            int waiting;
            lock (gate) waiting = jobs.Count;
            StringBuilder text = new StringBuilder();
            text.Append("cpu ").Append(CpuNow < 0 ? "?" : Math.Round(CpuNow, 1) + "%").Append(", frame ").Append(Math.Round(FrameMsNow, 2)).Append(" ms; wakes ").Append(ticks).Append(", ").Append(waiting).Append(" waiting; frames ").Append(frames).Append(", ").Append(Math.Round(frameMs)).Append(" ms");
            foreach (KeyValuePair<string, Cost> one in all)
                text.Append("\n").Append(one.Key).Append(": ").Append(one.Value.Runs).Append(" runs, ").Append(Math.Round(one.Value.Ms, 1)).Append(" ms");
            return text.ToString();
        }
    }
}
