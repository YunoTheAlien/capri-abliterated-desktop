using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace DesktopNeon
{
    // Ticks reflex brains on a game-time clock of their own, like a render tick. No thread exists until Start, and
    // StopAll ends it; between ticks it sleeps on a signal, never spins.
    internal sealed class SkillsRunner
    {
        internal const int Rate = 30;
        private readonly object gate = new object();
        private readonly List<SkillsBrain> brains = new List<SkillsBrain>();
        private readonly int rate;
        private Thread clock;
        private ManualResetEvent stopping;
        internal int Ticks;
        internal readonly List<string> Log = new List<string>();
        // Before each tick, when a brain throws, and as the clock's thread ends, however it ends.
        internal Action Each = delegate { }, Threw = delegate { }, Ended = delegate { };

        internal SkillsRunner(int rate = Rate) { this.rate = Math.Max(1, Math.Min(120, rate)); }

        internal bool Running { get { lock (gate) return clock != null; } }
        internal Thread Clock { get { lock (gate) return clock; } }

        internal SkillsBrain[] Brains { get { lock (gate) return brains.ToArray(); } }

        internal void Add(SkillsBrain brain) { lock (gate) if (brain != null && !brains.Contains(brain)) brains.Add(brain); }

        // Called by the clock between ticks, before taking the list for this tick.
        internal void Replace(SkillsBrain previous, SkillsBrain next)
        {
            lock (gate)
            {
                int index = brains.IndexOf(previous);
                if (index < 0) brains.Add(next);
                else { previous.Stop(); brains[index] = next; }
            }
        }

        internal void Start()
        {
            lock (gate)
            {
                if (clock != null) return;
                stopping = new ManualResetEvent(false);
                clock = new Thread(Ticking) { IsBackground = true, Priority = ThreadPriority.Normal, Name = "Skills" };
                clock.Start(stopping);
            }
        }

        // Stops every brain and tells the clock to end, without waiting for it.
        internal void Signal()
        {
            lock (gate)
            {
                foreach (SkillsBrain brain in brains) brain.Stop();
                if (stopping != null) stopping.Set();
            }
        }

        internal void StopAll() { StopAll(2000); }

        // Stops every brain and waits up to most ms for the thread to end. A thread still in its tick then keeps its
        // signal, already set, and ends on its own.
        internal void StopAll(int most)
        {
            Thread ending;
            ManualResetEvent signal;
            lock (gate)
            {
                foreach (SkillsBrain brain in brains) brain.Stop();
                ending = clock;
                signal = stopping;
                if (signal != null) signal.Set();
            }
            bool ended = ending == null || (ending != Thread.CurrentThread && ending.Join(Math.Max(0, most)));
            lock (gate)
            {
                if (clock != ending) return;
                clock = null;
                stopping = null;
            }
            if (signal != null && ended) signal.Close();
        }

        private void Ticking(object signal)
        {
            ManualResetEvent stop = (ManualResetEvent)signal;
            Stopwatch watch = Stopwatch.StartNew();
            double period = 1.0 / rate, last = 0;
            try
            {
                while (true)
                {
                    double now = watch.Elapsed.TotalSeconds, seconds = Math.Min(0.1, now - last);
                    last = now;
                    SkillsBrain[] ticking;
                    Each();
                    lock (gate) ticking = brains.ToArray();
                    foreach (SkillsBrain brain in ticking)
                    {
                        try { brain.Tick(seconds); }
                        catch (Exception caught)
                        {
                            brain.Stop();
                            lock (gate) SkillsData.Keep(Log, brain.Graph.Name + ": " + caught.Message, SkillsBrain.LogMost);
                            Threw();
                        }
                    }
                    Interlocked.Increment(ref Ticks);
                    int rest = (int)Math.Max(1, (period - (watch.Elapsed.TotalSeconds - now)) * 1000);
                    if (stop.WaitOne(rest)) return;
                }
            }
            catch (ObjectDisposedException) { }
            finally { Ended(); }
        }
    }
}
