using System.Collections.Generic;
using Trend = DesktopNeon.Choices.MeasuredChange.Trend;

namespace DesktopNeon.Choices
{
    // One caller-owned task, measurement, estimator, model and question.
    // A forecast and an independent estimate must both predate the result.
    // Learn only where they disagree. Never choose an option or certify a win.
    internal sealed class ForecastReview
    {
        private readonly MeasuredChange outcomes;

        internal ForecastReview(object grant) { outcomes = new MeasuredChange(grant); }

        private static int Pair(Trend forecast, Trend estimate)
        {
            if (forecast < Trend.Decrease || forecast > Trend.Same ||
                estimate < Trend.Decrease || estimate > Trend.Same || forecast == estimate) return 0;
            return (int)forecast * 4 + (int)estimate;
        }

        internal bool Begin(object grant, long trial, object reader, long revision)
        {
            return outcomes.Begin(grant, trial, reader, revision);
        }

        internal bool Observe(object reader, long revision, long request, Trend forecast, Trend estimate, Trend actual)
        {
            return outcomes.ObserveTrend(reader, revision, request, Pair(forecast, estimate), actual);
        }

        internal bool Freeze(object grant) { return outcomes.Freeze(grant); }
        internal void Withdraw() { outcomes.Withdraw(); }

        // One held-out trial. Check the caller's grant on every read. The
        // first counterexample or missing result suspends this comparison
        // locally. No evaluation outcome becomes evidence for the next trial.
        internal sealed class Trial
        {
            private readonly ForecastReview source;
            private readonly long trial;
            private readonly HashSet<int> suspended = new HashSet<int>();
            private readonly MeasuredChange.Challenge challenge;

            internal Trial(ForecastReview source, long trial)
            {
                this.source = source;
                this.trial = trial;
                challenge = new MeasuredChange.Challenge(source.outcomes, trial);
            }

            internal int Support(object grant, Trend forecast, Trend estimate)
            {
                int pair = Pair(forecast, estimate);
                if (pair == 0 || suspended.Contains(pair)) return 0;
                var evidence = source.outcomes.Review(grant, trial, pair);
                return evidence.Agreed == estimate ? evidence.Total : 0;
            }

            // The original forecast can miss every time without the
            // alternative being right every time. Do not endorse either.
            internal int Misses(object grant, Trend forecast, Trend estimate)
            {
                return challenge.Misses(grant, Pair(forecast, estimate), forecast);
            }

            internal void Check(Trend forecast, Trend estimate, Trend actual)
            {
                int pair = Pair(forecast, estimate);
                if (actual != estimate) suspended.Add(pair);
                challenge.Check(pair, forecast, actual);
            }
        }
    }
}
