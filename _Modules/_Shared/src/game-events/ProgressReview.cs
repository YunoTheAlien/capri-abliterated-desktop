using System;
using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // One local goal and one consistent measure of remaining work. A new
    // reader, actor, task, target, metric or control map needs a fresh scope.
    // The caller supplies verified outcomes and retains all control authority.
    internal sealed class ProgressReview
    {
        private const int Limit = 32;
        private object scope;
        private readonly Queue<int> recent = new Queue<int>();
        private long last;
        private int best, remaining, stalled;

        internal ProgressReview(object scope) { this.scope = scope; }

        private bool End()
        {
            scope = null;
            recent.Clear();
            return false;
        }

        // No evidence of a gain is not evidence of no gain. Discontinuity
        // retires this comparison. Duplicate observations cannot count twice.
        internal bool Observe(object current, long request, int option, int? before, int? after, GameEvidence.Result result)
        {
            if (scope == null || current != scope) return End();
            if (request <= last) return false;
            if (result != GameEvidence.Result.Unchanged || option <= 0 || !(before >= 0) || !(after >= 0) ||
                last != 0 && before != remaining) return End();
            if (last == 0) best = before.Value;
            remaining = after.Value;
            last = request;
            if (remaining < best)
            {
                best = remaining;
                stalled = 0;
            }
            else stalled = Math.Min(Limit, stalled + 1);
            if (recent.Count == Limit) recent.Dequeue();
            recent.Enqueue(option);
            return true;
        }

        // A return to a previously reached value is not a new best. Expose
        // only still-eligible alternatives, in caller order, without ranking
        // them or changing availability. Empty means no new option remains.
        internal int[] Reconsider(object current, long observed, int? distance, int[] eligible)
        {
            if (scope == null || current != scope || distance != remaining)
            {
                End();
                return null;
            }
            if (stalled < 2 || observed != last || eligible == null || eligible.Length > 256) return null;
            var choices = new List<int>();
            var seen = new HashSet<int>();
            foreach (int option in eligible)
            {
                if (option <= 0 || !seen.Add(option)) return null;
                if (!recent.Contains(option)) choices.Add(option);
            }
            return choices.ToArray();
        }
    }
}
