using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // Equal-cost transitions from one observation. A null row is unknown.
    // The caller checks permissions and maps the next states to its options.
    // These distances cannot prove completion or rule out unseen routes.
    internal static class GoalDistance
    {
        // Compare the same two observed positions on both maps, with one
        // caller-owned goal and movement policy. A new shortcut can change
        // distance without any travel. Unknown readings never count as ties.
        internal static MeasuredChange.Trend Compare(int? start, int? finish, int? startNow, int? finishNow)
        {
            if (!(start >= 0) || !(finish >= 0) || start != startNow || finish != finishNow)
                return MeasuredChange.Trend.Unknown;
            return finish < start ? MeasuredChange.Trend.Decrease :
                finish > start ? MeasuredChange.Trend.Increase : MeasuredChange.Trend.Same;
        }

        internal static int?[] Measure(int[][] next, int goal)
        {
            if (next == null || next.Length > 1024 || goal < 0 || goal >= next.Length ||
                next[goal] == null) return null;
            var previous = new List<int>[next.Length];
            int remaining = 8192;
            for (int i = 0; i < next.Length; i++)
            {
                int[] row = next[i];
                if (row == null) continue;
                if (row.Length > remaining) return null;
                remaining -= row.Length;
                foreach (int j in row)
                {
                    if (j < 0 || j >= next.Length || next[j] == null) return null;
                    if (previous[j] == null) previous[j] = new List<int>();
                    previous[j].Add(i);
                }
            }

            var distance = new int?[next.Length];
            var pending = new Queue<int>();
            pending.Enqueue(goal);
            distance[goal] = 0;
            while (pending.Count != 0)
            {
                int j = pending.Dequeue();
                if (previous[j] == null) continue;
                foreach (int i in previous[j])
                {
                    if (distance[i].HasValue) continue;
                    distance[i] = distance[j] + 1;
                    pending.Enqueue(i);
                }
            }
            return distance;
        }
    }
}
