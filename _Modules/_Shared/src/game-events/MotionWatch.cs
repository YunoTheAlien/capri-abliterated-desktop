using System;

namespace DesktopNeon.Choices
{
    // Observes one already authorised hold. The caller owns the reference
    // frame, units, tolerance, deadline, actual release and outcome check.
    // This can only shorten the hold. It never selects or extends an action.
    internal sealed class MotionWatch
    {
        internal enum End { Watching, Travel, Budget, Samples, Reversed, Invalid }

        private object reader;
        private readonly long session, request;
        private long tick, elapsed;
        private readonly int duration, maximum;
        private readonly double minimum, tolerance;
        private double last;
        internal End State { get; private set; }
        internal int Samples { get; private set; }
        internal int Fresh { get; private set; }

        internal MotionWatch(object reader, long session, long request, long tick,
            double distance, double tolerance, int duration, int maximum)
        {
            this.reader = reader;
            this.session = session;
            this.request = request;
            this.tick = tick;
            this.duration = duration;
            this.maximum = maximum;
            this.tolerance = tolerance;
            minimum = distance - tolerance;
            if (reader == null || session <= 0 || request <= 0 || tick < 0 ||
                !Finite(distance) || !Finite(tolerance) || tolerance < 0 || minimum <= 0 ||
                duration <= 0 || maximum <= 0) Finish(End.Invalid);
        }

        private static bool Finite(double x) => !double.IsInfinity(x) && !double.IsNaN(x);

        private End Finish(End reason)
        {
            reader = null;
            return State = reason;
        }

        internal void Cancel()
        {
            if (State == End.Watching) Finish(End.Invalid);
        }

        // Monotonic caller time bounds even a stalled game clock.
        internal int Remaining(long milliseconds)
        {
            if (State != End.Watching) return 0;
            if (milliseconds < elapsed) Finish(End.Invalid);
            else if (milliseconds >= duration) Finish(End.Budget);
            else
            {
                elapsed = milliseconds;
                return duration - (int)milliseconds;
            }
            return 0;
        }

        internal End Read(object current, long world, long issued, long milliseconds,
            long stamp, double displacement)
        {
            if (Remaining(milliseconds) == 0) return State;
            if (current != reader || world != session || issued != request ||
                stamp < tick || !Finite(displacement)) return Finish(End.Invalid);
            Samples++;
            if (stamp > tick)
            {
                tick = stamp;
                Fresh++;
                if (displacement < last - tolerance) return Finish(End.Reversed);
                if (displacement >= minimum) return Finish(End.Travel);
                last = Math.Max(last, displacement);
            }
            return Samples >= maximum ? Finish(End.Samples) : End.Watching;
        }
    }
}
