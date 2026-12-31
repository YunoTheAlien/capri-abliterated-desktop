using System;
using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // One private trial per approved source, player, goal and control revision.
    // The adapter alone sees the view. Verify the actor, request, effect and
    // inventory change before sharing relative features and outcomes.
    internal sealed class VerifiedExample
    {
        private sealed class Step
        {
            internal int[] Features;
            internal int Before, After, Start, Turn;
            internal bool Terminal;
        }

        internal struct Comparison
        {
            internal readonly int Index, Before, After, LaterAttempts;
            internal readonly bool Terminal;

            internal Comparison(int index, int before, int after, bool terminal, int laterAttempts)
            {
                Index = index;
                Before = before;
                After = after;
                Terminal = terminal;
                LaterAttempts = laterAttempts;
            }

            // A disagreement only counts when this option was actually tried.
            // A matching observation is not proof of the cause of a later gain.
            internal bool Contradicted(int selected, int before, int after, GameEvidence.Result result)
            {
                if (selected != Index) return false;
                return before != Before || after != After || result != (Terminal
                    ? GameEvidence.Result.Expected : GameEvidence.Result.Unchanged);
            }
        }

        private readonly List<Step> steps = new List<Step>();
        private readonly Dictionary<int, int> ranges = new Dictionary<int, int>();
        private object grant, reader;
        private readonly long session;
        private long previous;
        private int remaining, lastState, turns;
        private bool frozen;

        internal VerifiedExample(object grant, object reader, long session)
        {
            this.grant = grant;
            this.reader = reader;
            this.session = session;
        }

        internal bool Ready(object current) => frozen && grant != null && current == grant;

        internal void Withdraw()
        {
            steps.Clear();
            ranges.Clear();
            grant = reader = null;
            previous = remaining = lastState = turns = 0;
            frozen = false;
        }

        // Failed, interrupted and incomplete trials cannot become examples.
        // Non-moving attempts provide no positive precedent. An intermediate
        // move can belong to a successful trial without being its cause.
        internal void Observe(object current, long world, long request, int[] features,
            int before, int after, bool moved, GameEvidence.Result result)
            => Record(current, world, request, features, before, after, moved, result, 0, 0, false);

        // Adapters may name repeat observations with opaque positive IDs.
        // IDs include outcome status, so a gain has a new ID even if it
        // occurs in place. They never leave this recording.
        internal void Trace(object current, long world, long request, int[] features,
            int before, int after, int from, int to, GameEvidence.Result result)
            => Record(current, world, request, features, before, after, from != to, result, from, to, true);

        private void Record(object current, long world, long request, int[] features,
            int before, int after, bool moved, GameEvidence.Result result, int from, int to, bool traced)
        {
            if (frozen || grant == null) return;
            bool terminal = result == GameEvidence.Result.Expected;
            if (reader == null || current != reader || world <= 0 || world != session ||
                request <= previous || before < 0 || after < 0 || previous != 0 && remaining != before ||
                traced && (from <= 0 || to <= 0) || previous != 0 && lastState != from ||
                turns >= 16 || !moved && before != after ||
                !terminal && result != GameEvidence.Result.Unchanged)
            {
                Withdraw();
                return;
            }
            if (traced)
            {
                if (terminal && from == to ||
                    ranges.TryGetValue(to, out int distance) && (terminal || distance != after))
                {
                    Withdraw();
                    return;
                }
                ranges[from] = before;
                ranges[to] = after;
            }
            previous = request;
            remaining = after;
            lastState = to;
            turns++;
            if (!moved && !terminal) return;
            if (features == null || features.Length == 0 || features.Length > 32)
            {
                Withdraw();
                return;
            }
            if (traced)
            {
                // A return removes both sides of a cancelled excursion. Keep
                // the elapsed attempts in the delay, even for skipped moves.
                int earlier = steps.FindIndex(step => step.Start == to);
                if (earlier >= 0)
                {
                    steps.RemoveRange(earlier, steps.Count - earlier);
                    return;
                }
            }
            steps.Add(new Step { Features = (int[])features.Clone(), Before = before, After = after,
                Terminal = terminal, Start = from, Turn = turns });
            if (terminal)
            {
                foreach (Step step in steps) step.Start = 0;
                ranges.Clear();
                lastState = 0;
                reader = null;
                frozen = true;
            }
        }

        // An exact unambiguous correspondence is a fact to show the model.
        // No command, key, destination or permanent reward crosses this API.
        internal Comparison? Compare(object current, int distance, int[][] eligible)
            => CompareAll(new[] { this }, current, distance, eligible);

        // Count matches across the entire frozen set. A conflict inside one
        // example must never be mistaken for an absence of evidence.
        internal static Comparison? CompareAll(IEnumerable<VerifiedExample> sources,
            object current, int distance, int[][] eligible)
        {
            if (sources == null || current == null || distance < 0 ||
                eligible == null || eligible.Length > 256) return null;
            Comparison? found = null;
            foreach (VerifiedExample source in sources)
            {
                if (source == null || !source.Ready(current)) continue;
                foreach (Step step in source.steps)
                {
                    if (distance != step.Before) continue;
                    for (int i = 0; i < eligible.Length; i++)
                    {
                        int[] candidate = eligible[i];
                        if (candidate == null || candidate.Length != step.Features.Length) continue;
                        int j = 0;
                        while (j < candidate.Length && candidate[j] == step.Features[j]) j++;
                        if (j != candidate.Length) continue;
                        if (found.HasValue) return null;
                        found = new Comparison(i, step.Before, step.After, step.Terminal, source.turns - step.Turn);
                    }
                }
            }
            return found;
        }
    }
}
