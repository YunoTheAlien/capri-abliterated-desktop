using System;
using System.Collections.Generic;
using Trial = DesktopNeon.Choices.SeedEvaluation.Trial;

namespace DesktopNeon.Choices
{
    // Optional, synchronous evaluation. No dispatch, global cache, weights on disk or
    // command text. Owners supply authorised replays and serialise the observation.
    internal static class SeedRanking
    {
        internal enum Advice { Stop, Recheck, Abstain, Suggest }

        // Scene increases on any change to the decision (including permissions,
        // target or goal). Frame is a strictly increasing capture number within it.
        internal struct Reading
        {
            internal SeedScope Scope;
            internal int Channel;
            internal long Scene, Frame;
            internal Idea[] Options;
            internal long[] Objects;
        }

        // Resolve a handle through the application's action bindings. Neither
        // the offer nor the readings can establish their own correctness.
        // Return zero when the object or current view is no longer available.
        internal delegate int Identify(SeedScope scope, long scene, long frame, long handle);

        // The owner freezes the intended targets when it offers the decision,
        // before acquiring either reading. Never reconstruct these pairs from a
        // sensor or the latest registry. A new decision needs a new scene.
        internal sealed class TargetMap
        {
            private readonly SeedStudy study;
            private readonly SeedScope scope;
            private readonly long scene;
            private readonly Dictionary<int, long> pairs;

            private readonly Identify identify;

            private TargetMap(SeedStudy owner, SeedScope target, long sceneId, Dictionary<int, long> copy, Identify resolve)
            {
                study = owner;
                scope = target;
                scene = sceneId;
                pairs = copy;
                identify = resolve;
            }

            internal static TargetMap Capture(SeedStudy study, SeedScope scope, long scene, IDictionary<int, long> offered,
                Identify resolve = null)
            {
                if (study == null || scene <= 0 || !study.Allows(scope, SeedStudy.Use.Evaluate)) return null;
                var copy = CopyRegistry(offered);
                if (copy == null || copy.Count == 0) return null;
                var handles = new HashSet<long>();
                foreach (var pair in copy)
                    if (pair.Key <= 0 || pair.Value <= 0 || !handles.Add(pair.Value)) return null;
                if (!study.BeginScene(scope, scene)) return null;
                return new TargetMap(study, scope, scene, copy, resolve);
            }

            internal bool Owns(SeedStudy owner, SeedScope target, long sceneId)
            {
                return ReferenceEquals(study, owner) && scope.Equals(target) && scene == sceneId && study.IsScene(scope, scene);
            }

            internal bool Active { get { return study.IsScene(scope, scene); } }

            internal bool Matches(Reading reading) { return Bound(reading, pairs); }

            internal Advice? Conflict(long frame)
            {
                if (identify == null) return Advice.Recheck;
                foreach (var pair in pairs)
                {
                    int action;
                    try { action = identify(scope, scene, frame, pair.Value); }
                    catch (Exception) { return Advice.Stop; }
                    if (action <= 0 || !study.IsScene(scope, scene)) return Advice.Stop;
                    if (action != pair.Key) return Advice.Recheck;
                }
                return null;
            }
        }

        // Resolve action IDs independently of both sensors. Return null if the
        // scene, focus, permission, latest frame or goal has changed.
        internal delegate IDictionary<int, long> Registry(long scene, long frame);

        // Some readers resolve handles lazily. Finish reading inside the
        // guard and compare against a bounded copy for this lookup only.
        private static Dictionary<int, long> CopyRegistry(IDictionary<int, long> entries)
        {
            if (entries == null) return null;
            try
            {
                int count = entries.Count;
                if (count < 0 || count > 128) return null;
                var result = new Dictionary<int, long>();
                foreach (var pair in entries)
                {
                    long handle;
                    if (result.Count >= count || result.ContainsKey(pair.Key) ||
                        !entries.TryGetValue(pair.Key, out handle) || handle != pair.Value) return null;
                    result.Add(pair.Key, handle);
                }
                return result.Count == count ? result : null;
            }
            catch (Exception) { return null; }
        }

        private static IDictionary<int, long> Lookup(Registry current, Reading reading)
        {
            try { return CopyRegistry(current(reading.Scene, reading.Frame)); }
            catch (Exception) { return null; }
        }

        private static bool Bound(Reading reading, IDictionary<int, long> registry)
        {
            if (reading.Objects == null || reading.Options.Length != reading.Objects.Length ||
                registry.Count != reading.Options.Length) return false;
            var seen = new HashSet<long>();
            for (int i = 0; i < reading.Options.Length; i++)
            {
                long handle;
                if (!registry.TryGetValue(reading.Options[i].Id, out handle) ||
                    handle <= 0 || reading.Objects[i] != handle || !seen.Add(handle)) return false;
            }
            return true;
        }

        // Channels are identified by the caller. Distinct labels alone do not
        // guarantee independent measurement. Compare all inputs before training.
        private static bool Agree(Idea[] first, Idea[] second)
        {
            if (first == null || second == null || ReferenceEquals(first, second) || first.Length == 0 ||
                first.Length > 128 || first.Length != second.Length) return false;
            var remaining = new Dictionary<int, Idea>();
            foreach (var option in first)
            {
                if (option.Id <= 0 || remaining.ContainsKey(option.Id)) return false;
                remaining.Add(option.Id, option);
            }
            foreach (var option in second)
            {
                Idea original;
                if (!remaining.TryGetValue(option.Id, out original) || original.Weight != option.Weight ||
                    original.Reasons != option.Reasons) return false;
                remaining.Remove(option.Id);
            }
            return true;
        }

        private static bool Unchanged(Reading snapshot, Reading first, Reading second, IDictionary<int, long> registry)
        {
            return Agree(snapshot.Options, first.Options) && Agree(snapshot.Options, second.Options) &&
                Bound(snapshot, registry) && Bound(first, registry) && Bound(second, registry);
        }

        private static Advice? CheckTargets(TargetMap original, Registry current, Reading snapshot,
            Reading first, Reading second, bool paired)
        {
            var registry = Lookup(current, second);
            if (registry == null || !original.Active) return Advice.Stop;
            if (!paired || !Unchanged(snapshot, first, second, registry)) return Advice.Recheck;
            var conflict = original.Conflict(second.Frame);
            if (conflict == Advice.Stop) return conflict;
            // Object identity can survive a focus change or a newer frame.
            // Check the live view again after the last binding callback.
            registry = Lookup(current, second);
            if (registry == null || !original.Active) return Advice.Stop;
            if (conflict.HasValue || !Unchanged(snapshot, first, second, registry)) return Advice.Recheck;
            return null;
        }

        // Serialised evaluation only. The owner must check the active decision,
        // latest frame and takeover both before and after the replay reads.
        internal static Advice Assess(SeedStudy study, SeedScope target, SeedScope[] practice, Func<SeedScope, SeedReplay> authorised,
            Reading first, Reading second, TargetMap original, Registry current, int required, int expected,
            int draw, int initialisation, out int suggestion)
        {
            suggestion = 0;
            if (practice == null || practice.Length > 64) return Advice.Stop;
            var sources = (SeedScope[])practice.Clone();
            if (study == null || !study.Allows(target, SeedStudy.Use.Evaluate) || !target.Equals(first.Scope) || !target.Equals(second.Scope) ||
                original == null || !original.Owns(study, target, first.Scene) || second.Scene != first.Scene ||
                current == null || authorised == null)
                return Advice.Stop;
            bool paired = first.Channel > 0 && second.Channel > 0 && first.Channel != second.Channel &&
                first.Frame > 0 && second.Frame > first.Frame && second.Frame - first.Frame == 1 &&
                Agree(first.Options, second.Options) && original.Matches(first) && original.Matches(second);
            var snapshot = first;
            if (paired)
            {
                snapshot.Options = (Idea[])first.Options.Clone();
                snapshot.Objects = (long[])first.Objects.Clone();
            }
            // Loss of focus or permission takes priority over requesting another reading.
            var conflict = CheckTargets(original, current, snapshot, first, second, paired);
            if (conflict.HasValue) return conflict.Value;
            Report result;
            if (!System.Linq.Enumerable.SequenceEqual(sources, practice) ||
                !Compare(study, target, sources, authorised, snapshot.Options, required, expected, draw, initialisation, out result))
                return Advice.Stop;
            conflict = CheckTargets(original, current, snapshot, first, second, true);
            if (conflict.HasValue) return conflict.Value;
            if (!System.Linq.Enumerable.SequenceEqual(sources, practice) || !result.Unchanged) return Advice.Stop;
            if (result.Abstained) return Advice.Abstain;
            suggestion = result.Network;
            return Advice.Suggest;
        }

        // Keep attribution alongside the report, outside the model inputs.
        // An occurrence is unique only within its original scope.
        internal struct Attempt
        {
            internal readonly SeedScope Scope;
            internal readonly long Occurrence, ObservedAt;
            internal readonly int Action;
            internal readonly SeedOutcome Outcome;

            internal Attempt(SeedDecision row)
            {
                Scope = row.Scope;
                Occurrence = row.Occurrence;
                ObservedAt = row.ObservedAt;
                Action = row.Action;
                Outcome = row.Outcome;
            }
        }

        internal sealed class Report
        {
            private readonly SeedStudy study;
            private Attempt[] used;
            private Func<SeedScope, SeedReplay> reader;
            private readonly SeedScope[] scopes;
            private readonly byte[][] fingerprints;
            private readonly SeedReplay.ReadVersion[] original;
            private SeedReplay.ReadVersion[] last;
            private bool reading;
            internal Trial.Evidence Prediction { get; private set; }

            internal void Freeze(Trial.Case item)
            {
                if (Prediction != null || reader == null || !scopes[scopes.Length - 1].Equals(item.Scope))
                    throw new InvalidOperationException("Cannot bind this comparison twice or change its target.");
                Prediction = new Trial.Evidence(study, item, Initialisation,
                    new Trial.Estimate(Current, null, false, false),
                    new Trial.Estimate(Abstained ? 0 : Network, null, false, false), Verify, () => Unchanged);
            }

            internal Report() { }

            internal Report(SeedStudy owner, List<Attempt> attempts, Func<SeedScope, SeedReplay> authorised,
                List<SeedScope> streams, List<byte[]> snapshots, List<SeedReplay.ReadVersion> versions)
            {
                study = owner;
                used = attempts.ToArray();
                reader = authorised;
                scopes = streams.ToArray();
                fingerprints = snapshots.ToArray();
                original = versions.ToArray();
            }

            // Read only the flags after the final target lookup. Going back
            // to storage here would put another wait after the focus check.
            internal bool Unchanged
            {
                get
                {
                    return reader != null && !Array.Exists(original, item => item.Changed) &&
                        (last == null || !Array.Exists(last, item => item.Changed));
                }
            }

            internal bool Verify()
            {
                if (!Unchanged || reading) return Retire();
                reading = true;
                try
                {
                    var current = new SeedReplay.ReadVersion[scopes.Length];
                    for (int i = 0; i < scopes.Length; i++)
                    {
                        if (!study.Current || reader == null) return Retire();
                        var stream = Read(reader, scopes[i]);
                        if (stream == null || !study.Current || reader == null) return Retire();
                        current[i] = stream.Observe();
                        if (current[i].Changed) return Retire();
                        var snapshot = Fingerprint(stream, scopes[i]);
                        if (snapshot == null || !System.Linq.Enumerable.SequenceEqual(fingerprints[i], snapshot))
                            return Retire();
                    }
                    if (!study.Current || !Unchanged || Array.Exists(current, item => item.Changed)) return Retire();
                    last = current;
                    return true;
                }
                finally { reading = false; }
            }

            private bool Retire()
            {
                reader = null;
                used = null;
                Prediction = null;
                Sources = null;
                Samples = Successes = Baseline = Current = Counts = Network = 0;
                Abstained = true;
                Predictions.Clear();
                Rates.Clear();
                return false;
            }

            // Empty means no eligible examples. A failed or withdrawn
            // comparison has no review, even if permission later returns.
            internal Attempt[] Review()
            {
                return Verify() ? (Attempt[])used.Clone() : null;
            }

            internal int Samples, Successes, Baseline, Current, Counts, Network;
            internal bool Abstained;
            internal int Rule, Model, Data, Expected, Draw, Initialisation, Required;
            internal long Revision;
            internal SeedStudy.Grant[] Sources;
            internal readonly Dictionary<int, double> Predictions = new Dictionary<int, double>();
            internal readonly Dictionary<int, double> Rates = new Dictionary<int, double>();
        }

        private struct Example
        {
            internal int Action, Flags;
            internal bool Positive;
        }

        // Meanings identifies the caller's four pre-action binary observations per
        // option. Reject other layouts instead of silently dropping high bits.
        private const int Inputs = 4, Width = 8, Mask = (1 << Inputs) - 1;
        private sealed class Network
        {
            private readonly double[,] weights = new double[Width, Inputs + 1];
            private readonly double[] output = new double[Width + 1], hidden = new double[Width];

            internal Network(Random random)
            {
                for (int h = 0; h < Width; h++)
                {
                    for (int i = 0; i < Inputs; i++) weights[h, i] = random.NextDouble() - 0.5;
                    output[h] = random.NextDouble() - 0.5;
                }
            }

            private static double Input(int flags, int i) { return (flags & (1 << i)) == 0 ? -1 : 1; }

            internal double Predict(int flags)
            {
                double logit = output[Width];
                for (int h = 0; h < Width; h++)
                {
                    double value = weights[h, Inputs];
                    for (int i = 0; i < Inputs; i++) value += weights[h, i] * Input(flags, i);
                    hidden[h] = Math.Tanh(value);
                    logit += output[h] * hidden[h];
                }
                return 1 / (1 + Math.Exp(-logit));
            }

            internal void Fit(List<Example> examples, Random random)
            {
                var rows = examples.ToArray();
                for (int pass = 0; pass < 80; pass++)
                {
                    for (int i = rows.Length - 1; i > 0; i--)
                    {
                        int j = random.Next(i + 1);
                        Example swap = rows[j]; rows[j] = rows[i]; rows[i] = swap;
                    }
                    foreach (Example row in rows)
                    {
                        double step = 0.08 * ((row.Positive ? 1 : 0) - Predict(row.Flags));
                        for (int h = 0; h < Width; h++)
                        {
                            double slope = step * output[h] * (1 - hidden[h] * hidden[h]);
                            for (int i = 0; i < Inputs; i++) weights[h, i] += slope * Input(row.Flags, i);
                            weights[h, Inputs] += slope;
                            output[h] += step * hidden[h];
                        }
                        output[Width] += step;
                    }
                }
            }
        }

        private static bool Compatible(SeedScope source, SeedScope target)
        {
            return source.Valid && source.Actor == target.Actor && source.Recipient == target.Recipient &&
                source.Source == target.Source && source.Meanings == target.Meanings &&
                source.Goal == target.Goal && source.Effect == target.Effect;
        }

        // An explicit correction retires all earlier evidence for that action in
        // this stream. A failed attempt may be a negative example. No implied
        // counterfactual labels for the other options.
        private static bool Append(SeedDecision[] rows, int expected, List<Example> examples, List<Attempt> used)
        {
            var corrected = new HashSet<int>();
            for (int i = rows.Length - 1; i >= 0; i--)
            {
                var row = rows[i];
                if (row.Outcome == SeedOutcome.Corrected) corrected.Add(row.Action);
                if (corrected.Contains(row.Action) || row.Expected != expected || row.Intervention != 0 ||
                    row.Responsible != row.Scope.Actor || row.Origin != Origin.Witnessed ||
                    (row.Outcome != SeedOutcome.Confirmed && row.Outcome != SeedOutcome.Failed)) continue;
                Idea attempted = Array.Find(row.Options, value => value.Id == row.Action);
                if (attempted.Weight <= 0 || (attempted.Reasons & ~Mask) != 0 || examples.Count == 128) return false;
                used.Add(new Attempt(row));
                examples.Add(new Example { Action = attempted.Id, Flags = attempted.Reasons,
                    Positive = row.Outcome == SeedOutcome.Confirmed });
            }
            return true;
        }

        // A matching cursor alone cannot distinguish a replaced result.
        // Keep a digest in memory without retaining a second set of answers.
        private static byte[] Fingerprint(SeedReplay replay, SeedScope scope)
        {
            var snapshot = replay.Save(scope, true);
            if (snapshot == null) return null;
            using (var digest = System.Security.Cryptography.SHA256.Create())
                return digest.ComputeHash(snapshot);
        }

        private static SeedReplay Read(Func<SeedScope, SeedReplay> authorised, SeedScope scope)
        {
            try { return authorised(scope); }
            catch (Exception) { return null; }
        }

        // A diagnostic for one specific frame. Re-read all grants before exposing
        // even a score. Only predeclared practice streams can supply labels.
        internal static bool Compare(SeedStudy study, SeedScope target, SeedScope[] practice, Func<SeedScope, SeedReplay> authorised,
            Idea[] options, int required, int expected, int draw, int initialisation, out Report result, long occurrence = 0)
        {
            result = new Report();
            if (occurrence < 0) return false;
            if (study == null || practice == null || practice.Length > 64 || authorised == null ||
                options == null || options.Length == 0 || options.Length > 128 ||
                required < 0 || expected <= 0 || draw < 0 || draw == int.MaxValue) return false;
            var supplied = options;
            options = (Idea[])supplied.Clone();
            var sources = (SeedScope[])practice.Clone();
            if (!study.Allows(target, SeedStudy.Use.Evaluate)) return false;
            var streams = new List<SeedScope>(sources);
            var worlds = new HashSet<int> { target.World };
            foreach (var source in streams)
                if (!Compatible(source, target) || !worlds.Add(source.World) ||
                    !study.Allows(source, SeedStudy.Use.Practice)) return false;
            streams.Sort((a,b) => a.World.CompareTo(b.World));
            streams.Add(target);
            var snapshots = new List<byte[]>();
            var versions = new List<SeedReplay.ReadVersion>();
            var examples = new List<Example>();
            var eligible = new List<Idea>();
            var ids = new HashSet<int>();
            var used = new List<Attempt>();
            int selected = 0, ordinary = 0;
            foreach (var scope in streams)
            {
                if (!study.Current) return false;
                var stream = Read(authorised, scope);
                if (stream == null || !study.Current) return false;
                var version = stream.Observe();
                if (version.Changed) return false;
                versions.Add(version);
                var rows = stream.Inspect(scope, true);
                var snapshot = Fingerprint(stream, scope);
                if (rows == null || snapshot == null) return false;
                snapshots.Add(snapshot);
                if (scope.World != target.World)
                {
                    if (!Append(rows, expected, examples, used)) return false;
                    continue;
                }
                if (stream.Through == long.MaxValue) return false;
                foreach (Idea option in options)
                {
                    if (option.Id <= 0 || !ids.Add(option.Id)) return false;
                    if (option.Weight == 0 || required != 0 && option.Id != required) continue;
                    if ((option.Reasons & ~Mask) != 0) return false;
                    var ticket = new SeedDecision { Scope = scope, Action = option.Id, Occurrence = stream.Through + 1,
                        ObservedAt = 1, Options = options, Origin = Origin.Witnessed, Outcome = SeedOutcome.Untried };
                    if (stream.CanAct(ticket, scope, true, options)) eligible.Add(option);
                }
                var chosen = stream.Pick(scope, true, eligible, draw, required);
                var baseline = Choice.Pick(eligible, draw);
                if (!chosen.HasValue || !baseline.HasValue) return false;
                selected = chosen.Value.Id;
                ordinary = baseline.Value.Id;
            }
            var report = new Report(study, used, authorised, streams, snapshots, versions) { Current = selected, Baseline = ordinary };
            report.Samples = examples.Count;
            report.Successes = examples.FindAll(e => e.Positive).Count;
            report.Network = report.Counts = report.Current;
            report.Abstained = true;
            if (examples.Count > 0)
            {
                var random = new Random(initialisation);
                var network = new Network(random);
                network.Fit(examples, random);
                foreach (Idea option in eligible)
                {
                    int total = 0, success = 0;
                    foreach (Example row in examples)
                        if (row.Action == option.Id) { total++; if (row.Positive) success++; }
                    report.Rates[option.Id] = (success + 1.0) / (total + 2);
                    report.Predictions[option.Id] = network.Predict(option.Reasons);
                }
                int top = Best(report.Rates, report.Current, 0);
                report.Counts = top;
                if (report.Successes > 0 && report.Successes < examples.Count && eligible.Count > 1)
                {
                    int predicted = Best(report.Predictions, report.Current, 0.1);
                    if (predicted != 0) { report.Network = predicted; report.Abstained = false; }
                }
            }
            if (!report.Verify()) return false;
            report.Rule = study.Rule;
            report.Model = study.Model;
            report.Data = study.Data;
            report.Revision = study.Revision;
            report.Initialisation = initialisation;
            report.Draw = draw;
            report.Required = required;
            report.Expected = expected;
            report.Sources = study.Sources(streams.ToArray());
            if (report.Sources == null || !report.Unchanged || !System.Linq.Enumerable.SequenceEqual(options, supplied) ||
                !System.Linq.Enumerable.SequenceEqual(sources, practice)) return false;
            if (occurrence > 0) report.Freeze(new Trial.Case(target, occurrence));
            result = report;
            return true;
        }

        private static int Best(Dictionary<int, double> scores, int fallback, double margin)
        {
            int best = 0;
            double top = -1, second = -1;
            foreach (var item in scores)
            {
                if (item.Value > top) { second = top; best = item.Key; top = item.Value; }
                else if (item.Value > second) second = item.Value;
            }
            if (top - second > margin) return best;
            if (margin > 0) return 0;
            if (scores[fallback] == top) return fallback;
            foreach (var item in scores) if (item.Value == top && item.Key < best) best = item.Key;
            return best;
        }
    }
}
