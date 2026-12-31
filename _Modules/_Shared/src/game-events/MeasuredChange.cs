using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // One actor, task, measure, input revision and approved source set.
    // The adapter supplies the choice context and checks the issued request.
    // A changed measurement alone cannot establish success.
    internal sealed class MeasuredChange
    {
        internal enum Trend { Unknown, Decrease, Increase, Same }

        private sealed class Sample
        {
            // A mixed trial still contains observations. Retain the set of
            // directions separately, without adding votes for retries.
            internal int Seen;
            internal readonly Dictionary<long, Trend> Trials = new Dictionary<long, Trend>();
        }

        // Each trial belongs to one bucket, including those where the
        // same context produced different results. Never count retries as votes.
        internal struct Evidence
        {
            internal int Decreases, Increases, Unchanged, Mixed, Seen;
            internal bool MissedEveryTime(Trend forecast)
            {
                return Total >= 2 && Seen != 0 && forecast >= Trend.Decrease && forecast <= Trend.Same &&
                    (Seen & (1 << (int)forecast)) == 0;
            }
            internal int Total => Decreases + Increases + Unchanged + Mixed;
            internal Trend Agreed => Total < 2 ? Trend.Unknown :
                Decreases == Total ? Trend.Decrease : Increases == Total ? Trend.Increase :
                Unchanged == Total ? Trend.Same : Trend.Unknown;
        }

        private readonly Dictionary<int, Sample> observations = new Dictionary<int, Sample>();
        // Order comes from admission. The caller's trial IDs need not increase.
        private readonly List<long> sources = new List<long>();
        private object grant, reader;
        private long session, source, last;
        private bool frozen;

        internal MeasuredChange(object grant) { this.grant = grant; }

        // Sources are independent trials assigned by the caller. Repeating
        // an action inside a trial can contradict but cannot add support.
        internal bool Begin(object current, long trial, object owner, long revision)
        {
            if (frozen || grant == null || grant != current) return false;
            reader = null;
            if (owner == null || revision <= 0 || trial <= 0 ||
                sources.Count >= 64 || sources.Contains(trial)) return false;
            sources.Add(trial);
            reader = owner;
            session = revision;
            source = trial;
            last = 0;
            return true;
        }

        internal bool Observe(object owner, long revision, long request, int category, int? before, int? after)
        {
            Trend trend = !before.HasValue || !after.HasValue ? Trend.Unknown :
                before > after ? Trend.Decrease : before < after ? Trend.Increase : Trend.Same;
            return ObserveTrend(owner, revision, request, category, trend);
        }

        // For adapters that verify the direction against multiple readings.
        // A missing measurement consumes the request without adding a vote.
        internal bool ObserveTrend(object owner, long revision, long request, int category, Trend trend)
        {
            if (reader == null || owner != reader || revision != session || request <= last) return false;
            last = request;
            if (category <= 0 || trend < Trend.Decrease || trend > Trend.Same) return false;
            Sample entry;
            if (!observations.TryGetValue(category, out entry))
            {
                if (observations.Count >= 256) return false;
                entry = new Sample();
                observations.Add(category, entry);
            }
            entry.Seen |= 1 << (int)trend;
            Trend prior;
            if (entry.Trials.TryGetValue(source, out prior) && prior != trend) trend = Trend.Unknown;
            entry.Trials[source] = trend;
            return true;
        }

        // An active learner can review its own earlier observations. Keep
        // this separate from frozen evaluation. A single result is an example,
        // and a reversal needs fresh corroboration before it is a pattern.
        internal struct History
        {
            internal Trend Latest;
            internal int Matching, Samples, Skipped;
            internal Trend Repeated => Matching >= 2 ? Latest : Trend.Unknown;
            internal bool Varied => Samples > Matching;

            // Negative evidence only. No history is not confirmation. A mixed
            // observation or a changed pattern needs corroboration, even if
            // one later sample happens to match the old forecast again.
            internal bool Challenges(Trend forecast)
                => forecast != Trend.Unknown && Samples > 0 &&
                    (Latest != forecast || Varied && Repeated == Trend.Unknown);
        }

        internal History Prior(object current, object owner, long revision, int category)
        {
            var history = new History();
            Sample entry;
            if (frozen || grant == null || current != grant || reader == null ||
                reader != owner || revision != session || !observations.TryGetValue(category, out entry) ||
                entry.Trials.ContainsKey(source)) return history;
            var pattern = new SeedEvaluation.OutcomeRun();
            for (int i = 0; i < sources.Count - 1; i++)
            {
                Trend trend;
                if (!entry.Trials.TryGetValue(sources[i], out trend)) continue;
                pattern.Observe((int)trend);
                history.Skipped = sources.Count - 2 - i;
                history.Samples++;
            }
            history.Latest = (Trend)pattern.Latest;
            history.Matching = pattern.Matching;
            return history;
        }

        internal bool Freeze(object current)
        {
            if (grant == null || current != grant || frozen) return false;
            reader = null;
            frozen = true;
            return true;
        }

        internal Trend Estimate(object current, long heldOut, int category, out int support)
        {
            Evidence evidence = Review(current, heldOut, category);
            support = evidence.Agreed == Trend.Unknown ? 0 : evidence.Total;
            return evidence.Agreed;
        }

        internal Evidence Review(object current, long heldOut, int category)
        {
            var evidence = new Evidence();
            Sample entry;
            if (!frozen || grant == null || current != grant || heldOut <= 0 || sources.Contains(heldOut) ||
                !observations.TryGetValue(category, out entry) || entry.Trials.Count < 2) return evidence;
            evidence.Seen = entry.Seen;
            foreach (Trend result in entry.Trials.Values)
            {
                if (result == Trend.Decrease) evidence.Decreases++;
                else if (result == Trend.Increase) evidence.Increases++;
                else if (result == Trend.Same) evidence.Unchanged++;
                else evidence.Mixed++;
            }
            return evidence;
        }

        // Hold prior evidence fixed while checking an expectation on one
        // new trial. A matching or unmeasured result retires the warning
        // locally, even if earlier results still disagree. No action policy.
        internal sealed class Challenge
        {
            private readonly MeasuredChange source;
            private readonly long trial;
            private readonly HashSet<long> retired = new HashSet<long>();

            internal Challenge(MeasuredChange source, long trial)
            {
                this.source = source;
                this.trial = trial;
            }

            private static long Key(int category, Trend expectation)
            {
                return 4L * category + (int)expectation;
            }

            internal int Misses(object grant, int category, Trend expectation)
            {
                if (category <= 0 || expectation < Trend.Decrease || expectation > Trend.Same ||
                    retired.Contains(Key(category, expectation))) return 0;
                var evidence = source.Review(grant, trial, category);
                return evidence.MissedEveryTime(expectation) ? evidence.Total : 0;
            }

            internal void Check(int category, Trend expectation, Trend actual)
            {
                if (category <= 0 || expectation < Trend.Decrease || expectation > Trend.Same ||
                    !source.observations.ContainsKey(category)) return;
                if (actual == expectation || actual < Trend.Decrease || actual > Trend.Same)
                    retired.Add(Key(category, expectation));
            }
        }

        internal void Withdraw()
        {
            reader = grant = null;
            observations.Clear();
            sources.Clear();
            session = source = last = 0;
        }
    }
}
