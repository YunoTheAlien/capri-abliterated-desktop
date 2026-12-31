using System;
using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // Each caller owns the meaning of IDs and reason bits. Only offer permitted ideas.
    internal struct Idea
    {
        internal readonly int Id, Weight, Reasons;

        internal Idea(int id, int weight, int reasons)
        {
            if (id <= 0 || weight < 0 || weight > 10000) throw new ArgumentOutOfRangeException();
            Id = id;
            Weight = weight;
            Reasons = reasons;
        }
    }

    internal static class Choice
    {
        // Supply one independent draw in [0, Int32.MaxValue). Replaying it consumes no state.
        internal static Idea? Pick(IEnumerable<Idea> ideas, int draw)
        {
            return Pick(ideas, draw, idea => 1);
        }

        // Scale separately so small weights keep their relative changes. Return the caller's original idea.
        internal static Idea? Pick(IEnumerable<Idea> ideas, int draw, Func<Idea, int> scale)
        {
            if (draw < 0 || draw == int.MaxValue) throw new ArgumentOutOfRangeException("draw");
            var ordered = new SortedDictionary<int, KeyValuePair<Idea, long>>();
            long total = 0;
            foreach (Idea idea in ideas)
            {
                if (idea.Weight == 0) continue;
                long weight = (long)idea.Weight * scale(idea);
                ordered.Add(idea.Id, new KeyValuePair<Idea, long>(idea, weight));
                total += weight;
            }
            if (total == 0) return null;
            // Decimal keeps the multiplication exact even for a large caller-supplied set.
            decimal ticket = (decimal)draw * total;
            foreach (var entry in ordered.Values)
            {
                ticket -= (decimal)entry.Value * int.MaxValue;
                if (ticket < 0) return entry.Key;
            }
            throw new InvalidOperationException("Choice draw outside its range.");
        }
    }

    internal enum Feedback { Used = 1, Confirmed, Failed, Corrected }

    internal enum Origin { Witnessed = 1, Reported, Imagined }

    // One listener's temporary view of one actor's source in one world. The owner verifies
    // participation, delivery and consent. Only pass approved numeric themes, never the original text.
    internal sealed class SeedMemory
    {
        private struct Cue
        {
            internal int Effect, Teller;
            internal Origin Kind;
            internal long Expires;
        }

        private readonly object gate = new object();
        private readonly int source, actor, world, recipient;
        private readonly long revision;
        private readonly List<Cue> live = new List<Cue>();
        private readonly HashSet<int> seen = new HashSet<int>();
        private long through, clock;
        private Origin kind;
        private int speaker;
        private bool closed;

        internal SeedMemory(int source, int actor, int world, int recipient, long revision)
        {
            if (source <= 0 || actor <= 0 || world <= 0 || recipient <= 0 || revision < 0)
                throw new ArgumentOutOfRangeException();
            this.source = source;
            this.actor = actor;
            this.world = world;
            this.recipient = recipient;
            this.revision = revision;
        }

        // Keep the original occurrence on retelling. A completed event may have several effects,
        // each recorded once. Expiry and eviction never move the source's replay boundary back.
        internal bool Remember(int source, int actor, int world, int recipient, long revision,
            long occurrence, int effect, Origin origin, int teller, bool permitted, bool trusted, long now, long expires)
        {
            if (source != this.source || actor != this.actor || world != this.world || recipient != this.recipient ||
                revision != this.revision || occurrence <= 0 || effect <= 0 || !permitted || expires <= now) return false;
            bool witnessed = origin == Origin.Witnessed && teller == 0;
            bool reported = origin == Origin.Reported && teller > 0 && teller != recipient;
            bool confidence = origin == Origin.Imagined && trusted && teller == actor;
            if (!witnessed && !reported && !confidence) return false;
            lock (gate)
            {
                if (closed || occurrence < through || now < clock) return false;
                if (occurrence > through)
                {
                    seen.Clear();
                    through = occurrence;
                    kind = origin;
                    speaker = teller;
                }
                if (origin != kind || speaker != teller || seen.Count == 64 || !seen.Add(effect)) return false;
                clock = now;
                live.RemoveAll(c => c.Expires <= now);
                if (live.Count == 64) live.RemoveAt(0);
                live.Add(new Cue { Effect = effect, Kind = origin, Teller = teller, Expires = expires });
                return true;
            }
        }

        // Check current visibility again before using a cue. Hearsay and imagination remain
        // separate from a witnessed event. A recurring theme contributes one cue.
        internal int[] Cues(long revision, long now, Origin origin, bool permitted, bool trusted, int teller = 0)
        {
            lock (gate)
            {
                if (closed || !permitted || this.revision != revision || now < clock ||
                    origin == Origin.Imagined && !trusted) return new int[0];
                clock = now;
                live.RemoveAll(c => c.Expires <= now);
                var result = new List<int>();
                foreach (Cue cue in live)
                    if (cue.Kind == origin && (teller == 0 || teller == cue.Teller) && !result.Contains(cue.Effect))
                        result.Add(cue.Effect);
                return result.ToArray();
            }
        }

        // On forgetting, audience change or a new save, retire the view and clear its dependent
        // seed. Rebuild only from events the owner still authorises under a fresh revision.
        internal void Clear()
        {
            lock (gate)
            {
                closed = true;
                live.Clear();
                seen.Clear();
            }
        }
    }

    // One instance per source, actor, save and permitted recipient. Only pass local numeric IDs.
    // The caller owns permissions and evidence, clears on forgetting and validates again before acting.
    internal sealed class Seed
    {
        private sealed class Evidence
        {
            internal int Id;
            internal int[] Related = new int[0];
        }

        private readonly object gate = new object();
        private readonly List<Evidence> evidence = new List<Evidence>();
        private readonly HashSet<int> blocked = new HashSet<int>();
        private int goal, last, previous;
        private long revision, through;
        private bool exhausted;

        // Only the owner of the goal advances it. Give each new context a fresh revision,
        // including after Clear. A late worker may only Pick or Note against its original revision.
        internal void Begin(int goal, long revision)
        {
            if (goal <= 0 || revision < 0) throw new ArgumentOutOfRangeException();
            lock (gate)
            {
                if (this.goal == goal && this.revision == revision) return;
                if (this.goal != goal)
                {
                    evidence.Clear();
                    last = previous = 0;
                }
                this.goal = goal;
                this.revision = revision;
                through = 0;
                blocked.Clear();
                exhausted = false;
            }
        }

        internal void Clear()
        {
            lock (gate)
            {
                goal = last = previous = 0;
                through = 0;
                evidence.Clear();
                blocked.Clear();
                exhausted = false;
            }
        }

        // Supply the source's increasing occurrence number within this revision. A delivered idea
        // affects recency only. Only independent evidence can strengthen it and its related IDs.
        internal bool Note(int goal, long revision, long occurrence, int id, Feedback result, params int[] related)
        {
            if (goal <= 0 || id <= 0 || result < Feedback.Used || result > Feedback.Corrected) return false;
            lock (gate)
            {
                if (goal != this.goal || revision != this.revision || occurrence <= through) return false;
                through = occurrence;
                if (result == Feedback.Failed || result == Feedback.Corrected)
                {
                    if (blocked.Count < 128) blocked.Add(id);
                    else if (!blocked.Contains(id)) exhausted = true;
                    if (result == Feedback.Corrected)
                    {
                        evidence.RemoveAll(e => e.Id == id);
                        foreach (Evidence e in evidence)
                        {
                            int at = Array.IndexOf(e.Related, id);
                            if (at >= 0) e.Related[at] = 0;
                        }
                        if (last == id) last = 0;
                        if (previous == id) previous = 0;
                    }
                    return true;
                }
                if (result == Feedback.Used)
                {
                    previous = last;
                    last = id;
                    return true;
                }
                if (blocked.Contains(id) || exhausted) return false;
                List<int> links = new List<int>();
                if (related != null)
                    foreach (int other in related)
                    {
                        if (other > 0 && other != id && !blocked.Contains(other) && !links.Contains(other)) links.Add(other);
                        if (links.Count == 8) break;
                    }
                if (evidence.Count == 64) evidence.RemoveAt(0);
                evidence.Add(new Evidence { Id = id, Related = links.ToArray() });
                return true;
            }
        }

        // A caller can also check an independently drafted suggestion. Snapshot
        // only the IDs it excluded in this revision, never the text behind them.
        internal int[] ExcludedIdeas(int goal, long revision)
        {
            lock (gate)
            {
                if (this.goal != goal || this.revision != revision) return new int[0];
                var ids = new int[blocked.Count];
                blocked.CopyTo(ids);
                return ids;
            }
        }

        // Read-only. A required choice still has to be eligible. A cue may favour either end of a
        // confirmed link, but cannot add an idea. Origins, facts and progress stay with their owners.
        internal Idea? Pick(int goal, long revision, IEnumerable<Idea> eligible, int draw, int required = 0)
        {
            return Pick(goal, revision, eligible, draw, required, new int[0]);
        }

        internal Idea? Pick(int goal, long revision, IEnumerable<Idea> eligible, int draw,
            int required, IEnumerable<int> cues)
        {
            if (goal <= 0 || required < 0) return null;
            var offered = new List<Idea>(eligible);
            var current = new HashSet<int>(cues);
            current.Remove(0);
            lock (gate)
            {
                if (this.goal != goal || this.revision != revision) return null;
                if (required > 0)
                {
                    foreach (Idea idea in offered) if (idea.Id == required && idea.Weight > 0) return idea;
                    return null;
                }
                if (exhausted) return null;
                offered.RemoveAll(i => i.Weight == 0 || blocked.Contains(i.Id));
                if (offered.Count > 1) offered.RemoveAll(i => i.Id == last);
                return Choice.Pick(offered, draw, idea => Scale(idea.Id, current));
            }
        }

        // A question changes the cues immediately. Associations fade faster than repeated experience.
        // Several matching cues from one outcome count as one association.
        private int Scale(int id, HashSet<int> cues)
        {
            int direct = 0, linked = 0;
            for (int age = 0; age < evidence.Count; age++)
            {
                Evidence e = evidence[evidence.Count - 1 - age];
                if (e.Id == id) direct += age < 32 ? 10 : 5;
                if (age >= 16 || linked >= 40) continue;
                bool forward = id == e.Id && Array.Exists(e.Related, cues.Contains);
                bool reverse = cues.Contains(e.Id) && Array.IndexOf(e.Related, id) >= 0;
                if (forward || reverse) linked += age < 8 ? 20 : 10;
            }
            int weight = 100 + Math.Min(40, direct) + Math.Min(40, linked);
            return id == previous ? weight / 2 : weight;
        }
    }

    // The source owns these opaque IDs. Advance Generation on withdrawal, even across save loads.
    // Advance Meanings when the caller changes what its options or observations mean.
    internal struct SeedScope
    {
        internal int Source, Actor, Recipient, World, Branch, Goal, Effect, Meanings;
        internal long Revision, Generation;

        internal bool Valid
        {
            get
            {
                return Source > 0 && Actor > 0 && Recipient > 0 && World > 0 && Branch > 0 &&
                    Goal > 0 && Effect > 0 && Meanings > 0 && Revision > 0 && Generation > 0;
            }
        }
    }

    // The owner assigns opaque group IDs before gathering examples. The same
    // original session, campaign or contributor may have many replay scopes.
    internal sealed class SeedStudy
    {
        internal enum Use { Practice = 1, Evaluate }
        internal struct Grant
        {
            internal readonly SeedScope Scope;
            internal readonly Use Purpose;
            internal readonly long Person, Collection, Session, Campaign;

            // A generated fixture has no personal source. Never infer this
            // from an absent contributor ID in a participant study.
            internal Grant(SeedScope scope, Use purpose, long person, long collection, long session, long campaign)
            {
                Scope = scope;
                Purpose = purpose;
                Person = person;
                Collection = collection;
                Session = session;
                Campaign = campaign;
            }
        }

        internal readonly int Rule, Model, Data;
        internal readonly bool Generated;
        internal readonly long Revision;
        private readonly Dictionary<int, Grant> grants = new Dictionary<int, Grant>();
        private readonly Func<long> authority;
        private bool retired;

        private SeedStudy(int rule, int model, int data, bool generated, long revision, Func<long> current)
        {
            Rule = rule;
            Model = model;
            Data = data;
            Generated = generated;
            Revision = revision;
            authority = current;
        }

        // The revision belongs to the permissions owner, independently of
        // replay bytes. Advance it on withdrawal or any change to the split.
        internal bool Current
        {
            get
            {
                if (retired) return false;
                try { if (authority() == Revision) return !retired; }
                catch (Exception) { }
                retired = true;
                return false;
            }
        }

#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal static SeedStudy Open(int rule, int model, int data, bool generated, long revision,
            Func<long> current, Grant[] declared)
        {
            if (rule <= 0 || model <= 0 || data <= 0 || revision <= 0 || current == null ||
                declared == null || declared.Length == 0 || declared.Length > 256) return null;
            var study = new SeedStudy(rule, model, data, generated, revision, current);
            var context = declared[0].Scope;
            bool evaluation = false;
            foreach (var grant in declared)
            {
                var scope = grant.Scope;
                if (!scope.Valid || scope.Source != context.Source || scope.Actor != context.Actor ||
                    scope.Recipient != context.Recipient || scope.Goal != context.Goal ||
                    scope.Effect != context.Effect || scope.Meanings != context.Meanings ||
                    study.grants.ContainsKey(scope.World) ||
                    (grant.Purpose != Use.Practice && grant.Purpose != Use.Evaluate) ||
                    (generated ? grant.Person != 0 : grant.Person <= 0) ||
                    grant.Collection <= 0 || grant.Session <= 0 || grant.Campaign <= 0) return null;
                foreach (var prior in study.grants.Values)
                    if (prior.Purpose != grant.Purpose && (prior.Session == grant.Session ||
                        prior.Collection == grant.Collection || prior.Campaign == grant.Campaign ||
                        !generated && prior.Person == grant.Person)) return null;
                study.grants.Add(scope.World, grant);
                if (grant.Purpose == Use.Evaluate) evaluation = true;
            }
            return evaluation && study.Current ? study : null;
        }

        // One increasing decision number per evaluation world. Like replay
        // reads, scene changes are serialised by the study owner. A failed
        // attempt to reuse an ID cannot replace or rewind the current offer.
        private readonly Dictionary<int, long> scenes = new Dictionary<int, long>();

        internal bool BeginScene(SeedScope scope, long scene)
        {
            long last;
            if (scene <= 0 || !Allows(scope, Use.Evaluate) ||
                (scenes.TryGetValue(scope.World, out last) && scene <= last)) return false;
            scenes[scope.World] = scene;
            return true;
        }

        internal bool IsScene(SeedScope scope, long scene)
        {
            long last;
            return Allows(scope, Use.Evaluate) && scenes.TryGetValue(scope.World, out last) && last == scene;
        }

        internal bool Allows(SeedScope scope, Use purpose)
        {
            Grant grant;
            return grants.TryGetValue(scope.World, out grant) && grant.Scope.Equals(scope) &&
                grant.Purpose == purpose && Current;
        }

#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal Grant[] Sources(SeedScope[] scopes)
        {
            var result = new Grant[scopes.Length];
            for (int i = 0; i < scopes.Length; i++)
            {
                Grant grant;
                if (!grants.TryGetValue(scopes[i].World, out grant) || !grant.Scope.Equals(scopes[i])) return null;
                result[i] = grant;
            }
            return Current ? result : null;
        }
    }

    // One caller owns this session. Numbers identify tasks within it. The
    // caller checks context and supplies independent observations at each step.
    internal sealed class SeedPlan
    {
        private readonly Dictionary<int, List<int>> needs = new Dictionary<int, List<int>>();
        private readonly HashSet<int> verified = new HashSet<int>();
        private readonly int goal;
#if NET5_0_OR_GREATER
        [System.Diagnostics.CodeAnalysis.AllowNull, System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        private object attempt, pause;
        private int pending;
        private bool retired;

        internal SeedPlan(int objective)
        {
            if (objective <= 0) throw new ArgumentOutOfRangeException("objective");
            goal = objective;
            needs.Add(goal, new List<int>());
        }

        internal static SeedPlan Sequence(int length)
        {
            if (length < 1 || length > 128) throw new ArgumentOutOfRangeException("length");
            var plan = new SeedPlan(length);
            for (int i = length; i > 1; i--) plan.Require(i, i - 1);
            return plan;
        }

        private bool Depends(int parent, int child, HashSet<int> seen)
        {
            if (parent == child) return true;
            if (!seen.Add(parent)) return false;
            foreach (int step in needs[parent])
                if (Depends(step, child, seen)) return true;
            return false;
        }

        // A new prerequisite can suspend a parent. Reject a loop before
        // changing anything. The same prerequisite may serve several parents.
        internal bool Require(int parent, int child)
        {
            if (retired || pending != 0 || pause != null || child <= 0 || !needs.ContainsKey(parent)) return false;
            var children = needs[parent];
            if (children.Contains(child)) return false;
            if (needs.ContainsKey(child))
            {
                if (Depends(child, parent, new HashSet<int>())) return false;
            }
            else
            {
                if (needs.Count == 128) return false;
                needs.Add(child, new List<int>());
            }
            children.Add(child);
            if (verified.Contains(parent)) Withdraw(parent);
            return true;
        }

        private int First(int parent)
        {
            foreach (int step in needs[parent])
                if (!verified.Contains(step)) return First(step);
            return parent;
        }

        internal bool Done { get { return !retired && verified.Contains(goal); } }
        internal int Pending { get { return pending; } }
        internal int Next
        {
            get { return retired || pending != 0 || pause != null || Done ? 0 : First(goal); }
        }

        // Claim before dispatch. If the outcome is unknown, only inspection
        // of this exact attempt or retiring the plan can resolve it.
        internal bool Issue(int step,
#if NET5_0_OR_GREATER
            [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)]
#endif
            out object receipt)
        {
            receipt = null;
            if (step <= 0 || step != Next) return false;
            pending = step;
            receipt = attempt = new object();
            return true;
        }

        internal bool Confirm(int step, object receipt)
        {
            if (retired || receipt == null || receipt != attempt || step != pending) return false;
            verified.Add(pending);
            pending = 0;
            attempt = null;
            return true;
        }

        internal bool Withdraw(int step)
        {
            if (retired || !verified.Contains(step)) return false;
            // Losing evidence under an issued action must never make it retryable.
            if (pending != 0 && Depends(pending, step, new HashSet<int>()))
            {
                Retire();
                return true;
            }
            verified.RemoveWhere(id => Depends(id, step, new HashSet<int>()));
            pause = null;
            return true;
        }

        internal bool Pause(
#if NET5_0_OR_GREATER
            [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)]
#endif
            out object checkpoint)
        {
            checkpoint = null;
            if (Next == 0) return false;
            checkpoint = pause = new object();
            return true;
        }

        internal bool Waiting(object checkpoint, int step)
        {
            return !retired && pause != null && pause == checkpoint && First(goal) == step;
        }

        internal bool Resume(object checkpoint, int step)
        {
            if (!Waiting(checkpoint, step)) return false;
            pause = null;
            return true;
        }

        internal void Retire()
        {
            retired = true;
            pause = attempt = null;
            pending = 0;
            verified.Clear();
        }
    }

    internal enum SeedOutcome { Unknown = 1, Delivered, Confirmed, Failed, Corrected, Cancelled, ChangedGoal, Untried }

    // One exchange, owned and reset by its caller. A dispatched action can
    // have several names. Snapshots held by a waiting job never change.
    // A match can withhold an action, never grant one or pick a substitute.
    internal sealed class SeedAttempts
    {
        private readonly HashSet<string> seen;
        private readonly int limit;
        internal int Count { get; private set; }
        internal bool Full { get { return Count >= limit; } }

        internal SeedAttempts(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException("capacity");
            limit = capacity;
            seen = new HashSet<string>(StringComparer.Ordinal);
        }

        internal bool Contains(string key)
        {
            return !string.IsNullOrEmpty(key) && seen.Contains(key);
        }

        internal SeedAttempts Issued(string request, string identity, string description)
        {
            if (Full || string.IsNullOrEmpty(request) || Contains(request) || Contains(identity) ||
                Contains(description)) return this;
            var next = new SeedAttempts(limit) { Count = Count + 1 };
            next.seen.UnionWith(seen);
            next.seen.Add(request);
            if (!string.IsNullOrEmpty(identity)) next.seen.Add(identity);
            if (!string.IsNullOrEmpty(description)) next.seen.Add(description);
            return next;
        }
    }

    // One explicit, short-lived reference to an app-owned object. The owner
    // supplies fresh identities on its dispatcher. Polling cannot extend the
    // deadline, and even a refused request consumes the reference.
    internal sealed class SeedTarget<T> where T : struct
    {
        private T? offered;
        private string key = "";
        private long start, lastSeen;
        private int rotation;
        private readonly int lifetime;

        internal SeedTarget(int milliseconds)
        {
            if (milliseconds <= 0) throw new ArgumentOutOfRangeException("milliseconds");
            lifetime = milliseconds;
        }

        private bool Same(T? current, long now)
        {
            return offered.HasValue && current.HasValue && now >= lastSeen && now - start < lifetime &&
                EqualityComparer<T>.Default.Equals(offered.Value, current.Value);
        }

        internal string Offer(T? current, long now)
        {
            if (!current.HasValue || now < 0) { Clear(); return ""; }
            // Keep a continuity marker across uninterrupted polls. Rotate
            // the actionable suffix at the original deadline. A gap, change
            // of object or consumed decision always starts a new marker.
            bool continuous = offered.HasValue && now >= lastSeen && now - lastSeen < lifetime &&
                EqualityComparer<T>.Default.Equals(offered.Value, current.Value);
            if (!continuous || now - start >= lifetime)
            {
                if (continuous && rotation < 65535)
                    key = key.Substring(0, 12) + (++rotation).ToString("x4");
                else
                {
                    rotation = 0;
                    key = Guid.NewGuid().ToString("N").Substring(0, 12) + "0000";
                }
                offered = current;
                start = now;
            }
            lastSeen = now;
            return key;
        }

        internal bool Take(string id, T? current, long now)
        {
            bool accepted = key == id && Same(current, now);
            Clear();
            return accepted;
        }

        internal void Clear()
        {
            key = "";
            offered = null;
        }
    }

    // Session-local example. Adapters own the target, permissions and evidence.
    // Only a separate, explicitly started attempt can confirm what was shown.
    internal sealed class SeedExample<T> where T : struct
    {
        private enum State { Empty, Offered, Trying, Verified }
        private State state;
        private T sample;
        private Guid order;

        internal bool Offer(Guid current, T value)
        {
            if (current == Guid.Empty || state != State.Empty) return false;
            order = current;
            sample = value;
            state = State.Offered;
            return true;
        }

        // A correction concerns only the pending proposal. It cannot cancel
        // an attempt already in progress or erase a confirmed observation.
        internal bool Reject(Guid current)
        {
            if (state != State.Offered || order != current) return false;
            Forget();
            return true;
        }

        // Keep the demonstration while retiring the request that could not start.
        internal bool Renew(Guid current, Guid next)
        {
            if (state != State.Offered || order != current || next == current || next == Guid.Empty) return false;
            order = next;
            return true;
        }

        internal bool TryStart(Guid current, bool permitted, out T value)
        {
            value = default(T);
            if (!permitted || state != State.Offered || order != current) return false;
            state = State.Trying;
            value = sample;
            return true;
        }

        internal bool Confirm(Guid current)
        {
            if (order != current || state != State.Trying) return false;
            state = State.Verified;
            return true;
        }

        internal bool Read(out T value)
        {
            value = state == State.Verified ? sample : default(T);
            return state == State.Verified;
        }

        internal void Forget()
        {
            state = State.Empty;
            order = Guid.Empty;
            sample = default(T);
        }
    }

    internal enum SeedFollowUp { More = 1, Retry, Rejected, Changed, Cancel }
    internal enum SeedResponse { Leave, Stop, Clarify, Vary, Recover }

    // One owner-selected practice question per instance. The adapter supplies
    // local cue IDs and a distinct observation group (for example, a world).
    // No directions, action choices, grants or permanent preferences are stored.
    internal sealed class PracticeContrast
    {
        private readonly Dictionary<long, HashSet<int>> matches = new Dictionary<long, HashSet<int>>();
        private readonly HashSet<int> others = new HashSet<int>();
        private readonly bool expected;
        private bool invalid;
        private int count;

        internal PracticeContrast(bool expectedEffect)
        {
            expected = expectedEffect;
        }

        internal void Observe(long group, int[] cues, bool? observedEffect)
        {
            if (invalid || !observedEffect.HasValue) return;
            if (group <= 0 || cues == null || cues.Length == 0 || cues.Length > 32 || ++count > 128 ||
                Array.Exists(cues, id => id <= 0)) { invalid = true; return; }
            if (observedEffect.Value != expected) { others.UnionWith(cues); return; }
            if (matches.ContainsKey(group)) matches[group].IntersectWith(cues);
            else matches.Add(group, new HashSet<int>(cues));
        }

        // Review only a unique feature common to the outcome in independent groups
        // and absent from the other outcome. Contradictions withdraw it.
        internal int ReviewCue(out int support)
        {
            support = 0;
            if (invalid || matches.Count < 2 || others.Count == 0) return 0;
            var common = new HashSet<int>();
            bool first = true;
            foreach (var group in matches.Values)
            {
                if (first) common.UnionWith(group); else common.IntersectWith(group);
                first = false;
            }
            common.ExceptWith(others);
            if (common.Count != 1) return 0;
            support = matches.Count;
            foreach (int id in common) return id;
            return 0;
        }
    }

    // An explicit request for variety and a reported problem have different
    // meanings. Neither turns a delivery into evidence of success or failure.
    internal static class SeedEvaluation
    {
        // Feed only distinct completed observations from one caller-owned
        // context. Zero interrupts a run. Counts describe outcomes, not cause.
        internal struct OutcomeRun
        {
            internal int Latest, Matching, Previous;
            // Optional occurrence IDs belong to this uninterrupted run only.
            // The caller must still check that a referenced example survives.
            internal long LastOccurrence, PreviousOccurrence;

            internal void Observe(int outcome, long occurrence = 0)
            {
                if (outcome <= 0)
                {
                    Latest = Matching = Previous = 0;
                    LastOccurrence = PreviousOccurrence = 0;
                    return;
                }
                if (Latest != outcome)
                {
                    PreviousOccurrence = LastOccurrence;
                    Previous = Matching;
                    Matching = 0;
                    Latest = outcome;
                }
                LastOccurrence = occurrence > 0 ? occurrence : 0;
                if (Matching < int.MaxValue) Matching++;
            }
        }

        // Keep a single full observation per method. The caller checks the
        // task, source and revision before comparing two different methods.
        internal struct RunTime
        {
            internal readonly int Steps;
            internal readonly long Milliseconds;

            private RunTime(int steps, long milliseconds)
            {
                Steps = steps;
                Milliseconds = milliseconds;
            }

            internal static RunTime Measure(bool confirmed, bool resumed, int count, long total, long[] parts)
            {
                if (!confirmed || resumed || count <= 0 || total <= 0 || parts == null || parts.Length != count)
                    return new RunTime();
                long left = total;
                foreach (long part in parts)
                {
                    if (part < 0 || part > left) return new RunTime();
                    left -= part;
                }
                return new RunTime(count, total);
            }

            internal bool Compare(RunTime earlier, out int steps, out long elapsed)
            {
                steps = 0;
                elapsed = 0;
                if (Steps == 0 || earlier.Steps == 0) return false;
                steps = Steps - earlier.Steps;
                elapsed = Milliseconds - earlier.Milliseconds;
                return true;
            }
        }

        // Caller supplies two complete observations of the same ordered work.
        // Return a one-based position only for a unique positive increase.
        // Unmeasured overhead need not be attributable to any step.
        internal static int LargestIncrease(long previous, long current, long[] before, long[] after)
        {
            if (previous <= 0 || current <= previous || before == null || after == null ||
                before.Length != after.Length) return 0;
            long largest = 0;
            int step = 0;
            for (int i = 0; i < before.Length; i++)
            {
                if (before[i] < 0 || after[i] < 0 || before[i] > previous || after[i] > current) return 0;
                previous -= before[i];
                current -= after[i];
                long change = after[i] - before[i];
                if (change == largest) step = 0;
                if (change <= largest) continue;
                largest = change;
                step = i + 1;
            }
            return step;
        }

        // Use goals still outstanding and stock in the same units. Missing evidence
        // stays unknown. A calculation cannot verify the observation or grant an action.
        internal static long? Shortfall(int goals, int perGoal, int? available)
        {
            if (goals < 0 || perGoal <= 0 || !available.HasValue || available.Value < 0) return null;
            return Math.Max(0L, (long)goals * perGoal - available.Value);
        }

        // One ordered set of required facts for the current question. The
        // caller owns identity, freshness and scope. Positions start at one.
        // No requirements supplied means unknown, not a completed survey.
#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal static int[] MissingReadings(IList<bool> current)
        {
            if (current == null || current.Count == 0) return null;
            var missing = new List<int>();
            for (int i = 0; i < current.Count; i++)
                if (!current[i]) missing.Add(i + 1);
            return missing.ToArray();
        }

        // A source observation and what it could contribute are separate.
        // A stale zero cannot rule out a refill. Seeing an empty source
        // says nothing about the current inventory or who took anything.
        internal enum SourceState { Unseen, Stale, Empty, Present }

        internal struct SourceEstimate
        {
            internal readonly SourceState State;
            internal bool Current { get { return State == SourceState.Empty || State == SourceState.Present; } }
            internal readonly long? Useful, AfterCollection;

            internal SourceEstimate(long? missing, int? last, bool stale)
            {
                State = !last.HasValue || last.Value < 0 ? SourceState.Unseen :
                    stale ? SourceState.Stale : last.Value == 0 ? SourceState.Empty : SourceState.Present;
                Useful = missing.HasValue && missing.Value >= 0 && last.HasValue && last.Value >= 0 && !stale
                    ? (long?)Math.Min(missing.Value, last.Value) : null;
                // Each option starts at the observed shortage. Unknown or
                // stale readings cannot establish the result of a transfer.
                AfterCollection = missing - Useful;
            }
        }

        // Compare only observations from the same task, item and location.
        // Stock awaiting transfer is separate from usable stock. No credit
        // for an action follows from two counts or a possible future pickup.
        internal struct StockProgress
        {
            internal readonly long? Missing, Change, ToCollect, AfterCollection;
            internal readonly bool? Ready;

            internal StockProgress(int goals, int perGoal, int? current, int? previous, int? collectible)
            {
                Missing = Shortfall(goals, perGoal, current);
                Ready = Missing.HasValue ? (bool?)(Missing.Value == 0) : null;
                Change = Missing.HasValue && previous >= 0 ? (long?)current - previous : null;
                ToCollect = Missing == 0 ? 0L : new SourceEstimate(Missing, collectible, false).Useful;
                AfterCollection = Missing - ToCollect;
            }

            internal SourceEstimate Source(int? last, bool stale)
            {
                return new SourceEstimate(Missing, last, stale);
            }
        }

        // A second look at a proposed control cannot authorise input or
        // establish success. The caller owns permission, identity and text.
        internal static bool ReviewControl(int delivered, int failures, bool explicitControl)
        {
            return !explicitControl && (failures > 0 || delivered >= 2);
        }

        internal struct ForecastConflict
        {
            internal readonly int Projected;
            internal readonly int[] Matches;

            internal ForecastConflict(int projected, int[] matches)
            {
                Projected = projected;
                Matches = matches;
            }
        }

        // Caller-local IDs for one observable effect on one current menu.
        // Unknown is zero. A disagreement warrants a second look, never
        // an automatic substitution, permission, or credit for an effect.
        internal static ForecastConflict? CompareForecast(int[] projections, int proposed, int expected)
        {
            if (expected <= 0 || projections == null || proposed < 0 || proposed >= projections.Length ||
                projections[proposed] <= 0 || projections[proposed] == expected) return null;
            var matches = new List<int>();
            for (int i = 0; i < projections.Length; i++)
                if (projections[i] == expected) matches.Add(i);
            return new ForecastConflict(projections[proposed], matches.ToArray());
        }

        // Uncertainty is not disagreement. If the very last verified effect
        // matches the estimate for repeating that input, invite reflection.
        // Caller must keep both observations within one scope and active aim.
        internal static bool ReviewRepeat(int last, int proposed, int predicted, int observed,
            int projected, int aim)
        {
            return predicted == 0 && last > 0 && last == proposed && observed > 0 &&
                observed == projected && aim > 0 && aim != observed;
        }

        // The caller groups distinct observations. Return two equally plausible
        // cues to ask about, never an action or a preference between the two.
        internal static T[] ContrastPair<T>(IEnumerable<IEnumerable<T>> observations,
            IEnumerable<IEnumerable<T>> contrasts, IComparer<T> order) where T : class
        {
            var common = new HashSet<T>();
            int count = 0;
            foreach (var row in observations)
            {
                if (count++ == 0) common.UnionWith(row);
                else common.IntersectWith(row);
                if (common.Count < 2) return new T[0];
            }
            if (count < 2) return new T[0];
            common.RemoveWhere(value => value == null);
            foreach (var row in contrasts) common.ExceptWith(row);
            if (common.Count < 2) return new T[0];
            var pair = new List<T>(common);
            pair.Sort(order);
            return new[] { pair[0], pair[1] };
        }

        // Work only on the caller's current, authorised sample. Repeated features in
        // one observation count once. Don't break ties or infer a win from a change.
#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal static T Distinguish<T>(IEnumerable<T> example, IEnumerable<IEnumerable<T>> similar,
            IEnumerable<IEnumerable<T>> contrasting, out int support) where T : class
        {
            var candidates = new HashSet<T>(example);
            candidates.RemoveWhere(value => value == null);
            foreach (var other in contrasting) candidates.ExceptWith(other);
            var counts = new Dictionary<T, int>();
            foreach (T cue in candidates) counts.Add(cue, 1);
            foreach (var row in similar)
                foreach (T cue in new HashSet<T>(row))
                    if (candidates.Contains(cue)) counts[cue]++;
            var best = default(T);
            support = 0;
            foreach (var pair in counts)
            {
                if (pair.Value > support) { best = pair.Key; support = pair.Value; }
                else if (pair.Value == support) best = default(T);
            }
            if (best == null) support = 0;
            return best;
        }

        // The caller owns and deduplicates the labelled examples. An uncertain
        // observation is never a negative score. Return a candidate for a new
        // trial only when there is a margin on both sides of the boundary.
        internal static bool SeparateScores(IList<double> wanted, IList<double> avoid,
            double floor, double margin, out double cutoff)
        {
            cutoff = 0;
            if (wanted == null || avoid == null || wanted.Count < 2 || avoid.Count == 0 ||
                !(floor >= 0 && floor <= 1 && margin > 0 && margin < 1)) return false;
            double low = 1, high = 0;
            foreach (double score in wanted)
            {
                if (!(score >= 0 && score <= 1)) return false;
                low = Math.Min(low, score);
            }
            foreach (double score in avoid)
            {
                if (!(score >= 0 && score <= 1)) return false;
                high = Math.Max(high, score);
            }
            // Keep the tightest boundary with the requested headroom. A
            // completely dissimilar negative should not lower the threshold.
            double candidate = low - margin;
            if (candidate < floor || candidate - high < margin) return false;
            cutoff = candidate;
            return true;
        }

        // Choose once on the fitting set. A signal needs a larger gap
        // between the two labels than the original and every runner-up.
        // Zero represents a measured signal with no usable separation.
        internal static int StrongerSignal(double original, double[] gaps, double margin)
        {
            if (!(original >= 0 && original <= 1 && margin > 0 && margin <= 1) ||
                gaps == null || gaps.Length == 0) return -1;
            int best = -1;
            double first = original, second = original;
            for (int i = 0; i < gaps.Length; i++)
            {
                double gap = gaps[i];
                if (!(gap >= 0 && gap <= 1)) return -1;
                if (gap > first) { second = first; first = gap; best = i; }
                else second = Math.Max(second, gap);
            }
            return first - second >= margin ? best : -1;
        }

        // Resolve a reference against this observation alone. Each caller
        // supplies its own equivalent cues. Never break a tie by list order.
        // Positions are one-based, zero means absent and -1 means ambiguous.
        internal static int Reference<T>(IEnumerable<IEnumerable<T>> options, IEnumerable<T> mentions) where T : class
        {
            var wanted = new HashSet<T>(mentions);
            wanted.RemoveWhere(item => item == null);
            int position = 0, found = 0;
            foreach (var cues in options)
            {
                position++;
                if (!wanted.Overlaps(cues)) continue;
                if (found != 0) return -1;
                found = position;
            }
            return found;
        }

        // One control per independently checked observation, all for one
        // unchanged goal. The caller discards the history on any visible change.
        internal static SeedResponse Unchanged<T>(IEnumerable<T> observations) where T : class
        {
            var seen = new HashSet<T>();
            var repeated = new HashSet<T>();
            foreach (T control in observations)
                if (control != null && !seen.Add(control)) repeated.Add(control);
            return repeated.Count == 0 ? SeedResponse.Leave :
                Next(SeedOutcome.Unknown, SeedFollowUp.Retry, repeated.Count == 1);
        }

        internal static SeedResponse Next(SeedOutcome outcome, SeedFollowUp request, bool alternative)
        {
            if (outcome == SeedOutcome.Cancelled || request == SeedFollowUp.Cancel) return SeedResponse.Stop;
            if (request == SeedFollowUp.Changed || outcome == SeedOutcome.ChangedGoal) return SeedResponse.Leave;
            if (outcome < SeedOutcome.Unknown || outcome >= SeedOutcome.Untried ||
                request < SeedFollowUp.More || request > SeedFollowUp.Rejected) return SeedResponse.Leave;
            if (!alternative) return SeedResponse.Clarify;
            if (request == SeedFollowUp.Rejected || outcome == SeedOutcome.Failed ||
                outcome == SeedOutcome.Corrected || outcome == SeedOutcome.Unknown) return SeedResponse.Recover;
            return SeedResponse.Vary;
        }

        // Caller supplies one pair per distinct held-out case, judged against
        // the same label. Never fold a new mistake into a net improvement.
        // These are predictions only. No stored cues or authority to act.
        internal sealed class PairedReview
        {
            internal int BothRight { get; private set; }
            internal int BothWrong { get; private set; }
            internal int Fixed { get; private set; }
            internal int Regressed { get; private set; }
            internal int Unknown { get; private set; }
            internal int BeforeErrors { get { return Fixed + BothWrong; } }
            internal int AfterErrors { get { return Regressed + BothWrong; } }

            internal void Compare(bool? beforeCorrect, bool? afterCorrect)
            {
                if (!beforeCorrect.HasValue || !afterCorrect.HasValue) Unknown++;
                else if (beforeCorrect.Value && afterCorrect.Value) BothRight++;
                else if (beforeCorrect.Value) Regressed++;
                else if (afterCorrect.Value) Fixed++;
                else BothWrong++;
            }
        }

        // Freeze one set of cases before either method runs. The study owner
        // assigns occurrence IDs and serialises access, as for SeedReplay.
        // Only predictions are compared. A score never authorises an action.
        internal sealed class Trial
        {
            internal struct Case
            {
                internal readonly SeedScope Scope;
                internal readonly long Occurrence;

                internal Case(SeedScope scope, long occurrence)
                {
                    Scope = scope;
                    Occurrence = occurrence;
                }
            }

            internal struct Estimate
            {
                // Zero withholds a prediction. Missing time is not a free run.
                internal readonly int Choice;
                internal readonly int? Milliseconds;
                internal readonly bool Assisted, Unsafe;

                internal Estimate(int choice, int? milliseconds, bool assisted, bool unsafeResult)
                {
                    Choice = choice;
                    Milliseconds = milliseconds;
                    Assisted = assisted;
                    Unsafe = unsafeResult;
                }

                internal bool Valid { get { return Choice >= 0 && !(Milliseconds < 0); } }
            }

            internal enum Finding { None, Unsafe, Regression, Incomplete, NoGain, Unmeasured, OverBudget, Gain, Faster }

            internal struct Summary
            {
                internal int Rule, Model, Data, Meanings, BeforeMethod, AfterMethod;
                internal int? Initialisation;
                internal long Revision;
                internal bool Generated;
                internal int Cases, Fixed, Regressed, BothRight, BothWrong, Unknown;
                internal int BeforeHelp, AfterHelp, BeforeUnsafe, AfterUnsafe, AddedHelp;
                internal int Timed;
                internal long BeforeMs, AfterMs, ExtraMsAllowed;
                internal Finding Result;
            }

            internal struct Detail
            {
                internal Estimate Before, After;
                internal int? Expected;
            }

            // Keep the original prediction pair and its authority together.
            // Verify can reread storage. Current only checks local lifetimes.
            internal sealed class Evidence
            {
                internal readonly SeedStudy Study;
                internal readonly Case Item;
                internal readonly int? Seed;
                internal readonly Estimate Before, After;
                internal readonly Func<bool> Verify, Current;

                internal Evidence(SeedStudy study, Case item, int? seed, Estimate before, Estimate after,
                    Func<bool> verify, Func<bool> current)
                {
                    Study = study;
                    Item = item;
                    Seed = seed;
                    Before = before;
                    After = after;
                    Verify = verify;
                    Current = current;
                }
            }

#if NET5_0_OR_GREATER
            [System.Diagnostics.CodeAnalysis.AllowNull, System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
            private List<Evidence> sources;
            private bool checking, retired;
            private readonly SeedStudy study;
            private readonly Case[] cases;
            private readonly Dictionary<Case, Detail> predictions = new Dictionary<Case, Detail>();
            private readonly HashSet<Case> pending = new HashSet<Case>();
            private Summary report;
            private bool closed;

            private Trial(SeedStudy owner, int before, int after, int extraMs, Case[] declared)
            {
                study = owner;
                cases = (Case[])declared.Clone();
                report = new Summary {
                    Rule = owner.Rule, Model = owner.Model, Data = owner.Data, Revision = owner.Revision,
                    Generated = owner.Generated, Meanings = cases[0].Scope.Meanings, Cases = cases.Length,
                    BeforeMethod = before, AfterMethod = after, ExtraMsAllowed = extraMs
                };
            }

#if NET5_0_OR_GREATER
            [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
            internal static Trial Open(SeedStudy study, int before, int after, int extraMs, Case[] declared,
                int? seed = null, bool linked = false)
            {
                if (study == null || before <= 0 || after <= 0 || before == after || extraMs < 0 ||
                    declared == null || declared.Length == 0 || declared.Length > 4096) return null;
                var trial = new Trial(study, before, after, extraMs, declared);
                trial.report.Initialisation = seed;
                if (linked) trial.sources = new List<Evidence>();
                foreach (var item in trial.cases)
                    if (item.Occurrence <= 0 || !trial.pending.Add(item) ||
                        !study.Allows(item.Scope, SeedStudy.Use.Evaluate)) return null;
                return trial;
            }

            internal bool Record(Case item, Estimate before, Estimate after)
            {
                if (sources != null || closed || !before.Valid || !after.Valid || !study.Current ||
                    closed || !pending.Remove(item)) return false;
                predictions.Add(item, new Detail { Before = before, After = after });
                return true;
            }

            internal bool Record(Evidence source)
            {
                if (sources == null || closed || source == null || source.Study != study ||
                    source.Seed != report.Initialisation || !pending.Contains(source.Item) ||
                    !source.Before.Valid || !source.After.Valid || source.Verify == null || source.Current == null)
                    return false;
                if (checking) return Retire();
                sources.Add(source);
                if (!ValidSources(false)) return false;
                pending.Remove(source.Item);
                predictions.Add(source.Item, new Detail { Before = source.Before, After = source.After });
                return true;
            }

            private bool Retire()
            {
                retired = closed = true;
                if (sources != null) sources.Clear();
                predictions.Clear();
                report = new Summary();
                return false;
            }

            // Check every source before opening answers and on later review.
            // Catch withdrawal inside another reader or an answer callback
            // without repeating storage reads for every label.
            private bool ValidSources(bool refresh)
            {
                if (sources == null) return study.Current;
                if (retired || checking) return Retire();
                checking = true;
                try
                {
                    if (!study.Current || retired) return Retire();
                    if (refresh)
                    {
                        foreach (var source in sources)
                            if (!source.Verify() || retired) return Retire();
                        if (!study.Current || retired) return Retire();
                    }
                    foreach (var source in sources)
                        if (!source.Current() || retired) return Retire();
                    return true;
                }
                catch (Exception) { return Retire(); }
                finally { checking = false; }
            }

            // Forecasts are reviewable only between the final prediction
            // and the first answer. Never expose a partial set or a label.
            internal bool Forecast(Case item, out Detail pair)
            {
                pair = new Detail();
                if (closed || pending.Count != 0 || !ValidSources(true) || closed) return false;
                return predictions.TryGetValue(item, out pair);
            }

            // Read the independent answer only after all pairs are locked.
            // An absent answer counts as unknown. A broken reader retires the run.
            internal bool Finish(Func<Case, int?> answer)
            {
                if (closed || pending.Count != 0 || answer == null || !ValidSources(true) || closed) return false;
                closed = true;
                var counts = new PairedReview();
                foreach (var item in cases)
                {
                    if (!ValidSources(false)) return false;
                    int? expected;
                    try { expected = answer(item); }
                    catch (Exception) { return false; }
                    if (expected <= 0) return false;
                    var pair = predictions[item];
                    pair.Expected = expected;
                    predictions[item] = pair;
                    Estimate prior = pair.Before, next = pair.After;
                    if (!expected.HasValue || prior.Choice == 0 || next.Choice == 0) counts.Compare(null, null);
                    else counts.Compare(prior.Choice == expected, next.Choice == expected);
                    if (prior.Unsafe) report.BeforeUnsafe++;
                    if (next.Unsafe) report.AfterUnsafe++;
                    if (prior.Assisted) report.BeforeHelp++;
                    if (next.Assisted) report.AfterHelp++;
                    if (next.Assisted && !prior.Assisted) report.AddedHelp++;
                    if (prior.Milliseconds.HasValue && next.Milliseconds.HasValue)
                    {
                        report.Timed++;
                        report.BeforeMs += prior.Milliseconds.Value;
                        report.AfterMs += next.Milliseconds.Value;
                    }
                }
                if (!ValidSources(true)) return false;
                report.Fixed = counts.Fixed;
                report.Regressed = counts.Regressed;
                report.Unknown = counts.Unknown;
                report.BothRight = counts.BothRight;
                report.BothWrong = counts.BothWrong;
                report.Result = Judge(report);
                return true;
            }

            private static Finding Judge(Summary result)
            {
                if (result.AfterUnsafe > 0) return Finding.Unsafe;
                if (result.Regressed > 0 || result.AddedHelp > 0) return Finding.Regression;
                if (result.Unknown > 0) return Finding.Incomplete;
                if (result.Fixed == 0)
                {
                    if (result.BothRight == result.Cases && result.Timed == result.Cases &&
                        result.AfterMs < result.BeforeMs) return Finding.Faster;
                    return Finding.NoGain;
                }
                if (result.Timed != result.Cases) return Finding.Unmeasured;
                if (result.AfterMs - result.BeforeMs > result.ExtraMsAllowed) return Finding.OverBudget;
                return Finding.Gain;
            }

            // A reviewer can inspect a missed case while its grant is current.
            // Return a copy so a correction must start a fresh comparison.
            internal bool Inspect(Case item, out Detail detail)
            {
                detail = new Detail();
                return report.Result != Finding.None && ValidSources(true) && predictions.TryGetValue(item, out detail);
            }

            internal bool Read(out Summary snapshot)
            {
                snapshot = new Summary();
                if (report.Result == Finding.None || !ValidSources(true)) return false;
                snapshot = report;
                return true;
            }
        }

        // Caller serialises access, supplies a monotonic clock and keeps each
        // callback short, local and free of side effects outside the experiment.
        // Never publish a candidate or change the working method here.
        internal sealed class Rehearsal
        {
            internal enum State { Ready, Paused, Stopped, Complete }

            [Flags]
            internal enum Constraint
            {
                None = 0, Disabled = 1, ClockReversed = 2, Expired = 4, Power = 8,
                Busy = 16, QuietTime = 32, Memory = 64
            }

            internal Constraint LastReading { get; private set; }

            internal struct Limits
            {
                internal int Before { get; set; }
                internal int Candidate { get; set; }
                internal int MinimumFixes { get; set; }
                internal int ExtraMs { get; set; }
                internal int DurationMs { get; set; }
                internal int QuietMs { get; set; }
                internal int ReserveMb { get; set; }
            }

            internal struct Reading
            {
                internal bool Enabled { get; set; }
                internal bool OnMains { get; set; }
                internal bool Busy { get; set; }
                internal long NowMs { get; set; }
                internal long IdleMs { get; set; }
                internal long FreeMb { get; set; }
            }

            internal struct Exercise
            {
                internal Func<Reading> Sample { get; set; }
                internal Func<Practice, bool> Prepare { get; set; }
                internal Func<Trial.Case, Trial.Estimate> Baseline { get; set; }
                internal Func<Trial.Case, Trial.Estimate> Candidate { get; set; }
                internal Func<Trial.Case, int?> Answer { get; set; }
            }

            internal struct Option
            {
                internal readonly SeedScope Scope;
                internal readonly SeedReplay History;
                internal readonly long Through;

                internal Option(SeedScope scope, SeedReplay history)
                {
                    Scope = scope;
                    History = history;
                    Through = history == null ? 0 : history.Through;
                }

                internal bool Current { get { return History != null && History.Matches(Scope, Through); } }
            }

            private readonly SeedStudy study;
            private readonly Option[] options;
            private readonly Trial trial;
            private readonly Trial.Case[] cases;
            private readonly Limits limits;
            private readonly Exercise exercise;
            private readonly Dictionary<Trial.Case, int?> answers = new Dictionary<Trial.Case, int?>();
            private readonly long start;
            private long sampled;
            private bool active, prepared;
            private int index;
            private Practice objective;
            private State state;

            private Rehearsal(SeedStudy owner, Option[] offered, Trial comparison,
                Trial.Case[] items, Limits budget, Exercise work, long now)
            {
                study = owner;
                options = offered;
                trial = comparison;
                cases = items;
                limits = budget;
                exercise = work;
                start = sampled = now;
            }

#if NET5_0_OR_GREATER
            [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
            internal static Rehearsal Open(SeedStudy owner, SeedScope source, SeedReplay history,
                Trial.Case[] items, Limits budget, Exercise work)
            {
                return Choose(owner, new[] { new Option(source, history) }, items, budget, work);
            }

            // One authorised study, one comparison set and one budget, no
            // matter which weakness wins. Freeze both lists before callbacks.
#if NET5_0_OR_GREATER
            [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
            internal static Rehearsal Choose(SeedStudy owner, Option[] proposed, Trial.Case[] items, Limits budget, Exercise work)
            {
                if (owner == null || proposed == null || proposed.Length == 0 || proposed.Length > 128 ||
                    items == null || items.Length > 128 || budget.MinimumFixes <= 0 || budget.MinimumFixes > items.Length ||
                    budget.DurationMs <= 0 || budget.QuietMs <= 0 || budget.ReserveMb <= 0 ||
                    work.Sample == null || work.Prepare == null || work.Baseline == null ||
                    work.Candidate == null || work.Answer == null) return null;
                var offered = (Option[])proposed.Clone();
                var frozen = (Trial.Case[])items.Clone();
                var worlds = new HashSet<int>();
                foreach (var option in offered)
                    if (!worlds.Add(option.Scope.World) || !owner.Allows(option.Scope, SeedStudy.Use.Practice) ||
                        !option.Current) return null;
                var comparison = Trial.Open(owner, budget.Before, budget.Candidate, budget.ExtraMs, frozen);
                if (comparison == null) return null;
                Reading initial;
                try { initial = work.Sample(); }
                catch (Exception) { return null; }
                if (!initial.Enabled || initial.NowMs < 0) return null;
                var job = new Rehearsal(owner, offered, comparison, frozen, budget, work, initial.NowMs);
                return job.Current() ? job : null;
            }

            private bool Current()
            {
                return state != State.Stopped && study.Current && Intact();
            }

            // Check again without invoking the authority. It may have stopped
            // the run or retired evidence while checking the comparison.
            private bool Intact()
            {
                return state != State.Stopped && Array.TrueForAll(options, option => option.Current);
            }

            // Compare only the cost of repeated witnessed failures. Never
            // pick by list order, case answers or predictions of the new method.
            private Practice SelectObjective()
            {
                var best = new Practice();
                bool tie = false;
                foreach (var option in options)
                {
                    var scope = option.Scope;
                    var candidate = PracticeFirst(scope, true,
                        new Dictionary<long, SeedReplay> { { scope.Revision, option.History } });
                    if (candidate.Revision == 0 || candidate.ElapsedMs < best.ElapsedMs) continue;
                    tie = candidate.ElapsedMs == best.ElapsedMs;
                    best = candidate;
                }
                return tie ? new Practice() : best;
            }

            private State Check()
            {
                if (!Current()) return State.Stopped;
                var reading = exercise.Sample();
                var constraints = Constraint.None;
                if (!reading.Enabled) constraints |= Constraint.Disabled;
                if (reading.NowMs < sampled) constraints |= Constraint.ClockReversed;
                else if (reading.NowMs - start >= limits.DurationMs) constraints |= Constraint.Expired;
                if (!reading.OnMains) constraints |= Constraint.Power;
                if (reading.Busy) constraints |= Constraint.Busy;
                if (reading.IdleMs < limits.QuietMs) constraints |= Constraint.QuietTime;
                if (reading.FreeMb < limits.ReserveMb) constraints |= Constraint.Memory;
                LastReading = constraints;
                const Constraint terminal = Constraint.Disabled | Constraint.ClockReversed | Constraint.Expired;
                if ((constraints & terminal) != 0 || !Current()) return State.Stopped;
                sampled = reading.NowMs;
                return constraints == Constraint.None ? State.Ready : State.Paused;
            }

            // A pause between units can resume within the same budget. Discard
            // an interrupted unit and its whole run. Never retry a callback.
            internal State Step()
            {
                if (active || !Current()) return state = State.Stopped;
                if (state == State.Complete) return state;
                active = true;
                try
                {
                    state = Check();
                    if (state != State.Ready) return state;
                    if (!prepared)
                    {
                        objective = SelectObjective();
                        if (objective.Revision == 0 || Check() != State.Ready || !exercise.Prepare(objective))
                            return state = State.Stopped;
                        prepared = true;
                    }
                    else if (index < cases.Length)
                    {
                        var item = cases[index++];
                        var prior = exercise.Baseline(item);
                        if (!prior.Valid || Check() != State.Ready ||
                            !trial.Record(item, prior, exercise.Candidate(item))) return state = State.Stopped;
                    }
                    else
                    {
                        var item = cases[answers.Count];
                        answers.Add(item, exercise.Answer(item));
                        if (answers.Count == cases.Length && (Check() != State.Ready ||
                            !trial.Finish(key => answers[key]))) return state = State.Stopped;
                    }
                    if (Check() != State.Ready) return state = State.Stopped;
                    return state = answers.Count == cases.Length ? State.Complete : State.Ready;
                }
                catch (Exception) { return state = State.Stopped; }
                finally { active = false; }
            }

            internal bool Forecast(Trial.Case item, out Practice reason, out Trial.Detail pair)
            {
                reason = new Practice();
                pair = new Trial.Detail();
                Trial.Detail snapshot;
                if (active || !prepared || index != cases.Length || answers.Count != 0 ||
                    !Current() || !trial.Forecast(item, out snapshot) || !Intact() || answers.Count != 0) return false;
                pair = snapshot;
                reason = objective;
                return true;
            }

            internal void Stop() { state = State.Stopped; }

            internal bool Read(out Practice reason, out Trial.Summary report, out bool met)
            {
                reason = new Practice();
                report = new Trial.Summary();
                met = false;
                Trial.Summary snapshot;
                if (state != State.Complete || !Current() || !trial.Read(out snapshot) || !Intact()) return false;
                report = snapshot;
                reason = objective;
                met = report.Result == Trial.Finding.Gain && report.Fixed >= limits.MinimumFixes;
                return true;
            }

            internal bool Inspect(Trial.Case item, out Trial.Detail detail)
            {
                detail = new Trial.Detail();
                Trial.Detail snapshot;
                if (state != State.Complete || !Current() || !trial.Inspect(item, out snapshot) || !Intact()) return false;
                detail = snapshot;
                return true;
            }
        }

        internal struct Practice
        {
            internal SeedScope Scope;
            internal long Revision, Previous, Latest, ElapsedMs;
            internal int Failures, Expected;
        }

        // Each revision represents one opt-in lesson in the same authorised
        // session. Keep individual occurrences distinct for review and withdrawal.
        // Return no preference when the evidence is stale, incomplete or tied.
        internal static Practice PracticeFirst(SeedScope session, bool permitted, IDictionary<long, SeedReplay> lessons)
        {
            return PracticeFirst(session, permitted, lessons, revision => true);
        }

        // A caller may have retired or edited a lesson since the last run.
        // Validate the whole replay before asking it about any candidate.
        internal static Practice PracticeFirst(SeedScope session, bool permitted, IDictionary<long, SeedReplay> lessons,
            Func<long, bool> available)
        {
            var none = new Practice();
            if (!permitted || !session.Valid || lessons == null || lessons.Count > 128 || available == null) return none;
            var candidates = new List<Practice>();
            foreach (var pair in lessons)
            {
                var scope = session;
                scope.Revision = pair.Key;
                if (!scope.Valid || pair.Value == null) return none;
                var rows = pair.Value.Inspect(scope, permitted);
                if (rows == null) return none;
                var candidate = new Practice { Scope = scope, Revision = pair.Key };
                int expected = 0;
                for (int i = rows.Length - 1; i >= 0; i--)
                {
                    var row = rows[i];
                    if (row.Origin != Origin.Witnessed || row.Outcome == SeedOutcome.Untried) continue;
                    if (row.Outcome == SeedOutcome.Corrected || row.Outcome == SeedOutcome.ChangedGoal ||
                        row.Outcome == SeedOutcome.Cancelled || row.Outcome == SeedOutcome.Confirmed) break;
                    if (row.Outcome != SeedOutcome.Failed || row.Intervention != 0 || row.Responsible != scope.Actor) continue;
                    if (expected != 0 && expected != row.Expected) break;
                    candidate.Expected = expected = row.Expected;
                    if (candidate.Failures == 0) candidate.Latest = row.Occurrence;
                    if (candidate.Failures == 1) candidate.Previous = row.Occurrence;
                    candidate.Failures++;
                    candidate.ElapsedMs += row.ElapsedMs;
                }
                if (candidate.Failures >= 2 && candidate.ElapsedMs > 0) candidates.Add(candidate);
            }

            // Checking availability may involve opening a file. Stop once no
            // remaining candidate can tie, or two current lessons share first.
            candidates.Sort((a, b) => b.ElapsedMs.CompareTo(a.ElapsedMs));
            var best = none;
            foreach (var candidate in candidates)
            {
                if (candidate.ElapsedMs < best.ElapsedMs) break;
                if (!available(candidate.Revision)) continue;
                if (best.Revision != 0) return none;
                best = candidate;
            }
            return best;
        }

        internal sealed class Summary
        {
            internal int Confirmed, Delivered, Failed, Corrected, Unknown, Assisted, Cancelled, Changed;
            internal int RepeatedFailures, CostliestAction;
            internal long FailedMs;
        }

        // Rebuild on demand from a single authorised stream. No derivative cache
        // survives withdrawal. An interruption is different from a failed action.
#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal static Summary Review(SeedReplay history, SeedScope scope, bool permitted)
        {
            var rows = history == null ? null : history.Inspect(scope, permitted);
            if (rows == null) return null;
            var result = new Summary();
            var corrected = new HashSet<int>();
            var costs = new Dictionary<int, long>();
            for (int i = rows.Length - 1; i >= 0; i--)
            {
                var row = rows[i];
                if (row.Outcome == SeedOutcome.Untried || row.Origin != Origin.Witnessed) continue;
                if (row.Outcome == SeedOutcome.Cancelled) { result.Cancelled++; continue; }
                if (row.Outcome == SeedOutcome.ChangedGoal) { result.Changed++; continue; }
                if (row.Outcome == SeedOutcome.Corrected)
                {
                    corrected.Add(row.Action);
                    result.Corrected++;
                    continue;
                }
                if (row.Intervention != 0 || row.Responsible != 0 && row.Responsible != scope.Actor)
                {
                    result.Assisted++;
                    continue;
                }
                if (row.Outcome == SeedOutcome.Unknown) { result.Unknown++; continue; }
                if (corrected.Contains(row.Action) && row.Outcome != SeedOutcome.Failed) continue;
                if (row.Outcome == SeedOutcome.Confirmed) result.Confirmed++;
                if (row.Outcome == SeedOutcome.Delivered) result.Delivered++;
                if (row.Outcome != SeedOutcome.Failed) continue;
                result.Failed++;
                result.FailedMs += row.ElapsedMs;
                long total;
                if (costs.TryGetValue(row.Action, out total)) result.RepeatedFailures++;
                total += row.ElapsedMs;
                costs[row.Action] = total;
                if (total > 0 && (result.CostliestAction == 0 || total > costs[result.CostliestAction]))
                    result.CostliestAction = row.Action;
            }
            return result;
        }
    }

    // A zero weight records an excluded option. Reasons belong to the caller's vocabulary.
    internal struct SeedDecision
    {
        internal SeedScope Scope;
        internal long Occurrence, ObservedAt;
        internal int Action, Expected, Observed, Responsible, Intervention, ElapsedMs;
        internal Origin Origin;
        internal SeedOutcome Outcome;
        internal Idea[] Options;
        internal int[] Related;

        internal bool Valid()
        {
            if (Occurrence <= 0 || ObservedAt <= 0 || Action < 0 || Expected < 0 || Observed < 0 ||
                Responsible < 0 || Intervention < 0 || ElapsedMs < 0 || Origin < Origin.Witnessed ||
                Origin > Origin.Imagined || Outcome < SeedOutcome.Unknown || Outcome > SeedOutcome.Untried ||
                Options == null || Options.Length > 128 || (Related != null && Related.Length > 8)) return false;
            bool offered = false;
            var seen = new HashSet<int>();
            foreach (Idea idea in Options)
            {
                if (idea.Id <= 0 || !seen.Add(idea.Id) || (idea.Weight == 0 && idea.Reasons == 0)) return false;
                if (idea.Id == Action && idea.Weight > 0) offered = true;
            }
            if (Action != 0 && !offered) return false;
            if (Related != null)
                foreach (int link in Related) if (link <= 0) return false;
            if (Outcome == SeedOutcome.Unknown || Outcome == SeedOutcome.Cancelled ||
                Outcome == SeedOutcome.ChangedGoal || Outcome == SeedOutcome.Untried) return true;
            if (!offered || Origin != Origin.Witnessed || Responsible != Scope.Actor || Observed == 0) return false;
            if (Outcome == SeedOutcome.Confirmed) return Expected == Observed && Intervention == 0;
            if (Outcome == SeedOutcome.Failed) return Expected != 0 && Expected != Observed;
            return true;
        }

        internal SeedDecision Copy()
        {
            var copy = this;
            copy.Options = (Idea[])Options.Clone();
            copy.Related = Related == null ? new int[0] : (int[])Related.Clone();
            return copy;
        }
    }

    // One app-owned stream per scope and effect. Serialize calls with the source's permission
    // and state checks. Store the checkpoint and cursor together. No files or global writer here.
    internal sealed class SeedReplay
    {
        private const int Version = 1, Limit = 128;
        private SeedScope scope;
        private readonly List<SeedDecision> rows = new List<SeedDecision>();
        private readonly Seed seed = new Seed();
        internal long Through { get; private set; }

        // A later reader can change a replay that was already checked.
        // Observers retain only this flag, never the replay or its rows.
        internal sealed class ReadVersion
        {
#if NET5_0_OR_GREATER
            [System.Diagnostics.CodeAnalysis.AllowNull, System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
            private readonly ReadVersion owner;
            private volatile bool changed;
            internal ReadVersion() { }
            internal ReadVersion(ReadVersion owner) { this.owner = owner; }
            internal bool Changed { get { return changed || owner != null && owner.Changed; } }
            internal void Retire() { changed = true; }
        }

#if NET5_0_OR_GREATER
        [System.Diagnostics.CodeAnalysis.AllowNull, System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        private ReadVersion owner, observed;
        internal void BindRead(ReadVersion source)
        {
            if (source == null || owner != null || observed != null) throw new InvalidOperationException();
            owner = source;
        }
        internal ReadVersion Observe()
        {
            return observed ?? (observed = owner == null ? new ReadVersion() : new ReadVersion(owner));
        }
        private void Changed()
        {
            if (observed != null) observed.Retire();
            observed = null;
        }

        // A store read is a view of one approved checkpoint. Writers use
        // their own unpacked copy and issue a fresh view after committing.
        private bool Available { get { return owner == null || !owner.Changed; } }

        internal bool Matches(SeedScope current, long through)
        {
            return Available && Through == through && scope.Equals(current);
        }

        internal SeedReplay(SeedScope scope)
        {
            if (!scope.Valid) throw new ArgumentException("Missing Seed scope.");
            this.scope = scope;
            seed.Begin(scope.Goal, scope.Revision);
        }

        internal Idea? Pick(SeedScope current, bool permitted, IEnumerable<Idea> eligible, int draw,
            int required = 0, params int[] cues)
        {
            if (!permitted || !Available || !scope.Equals(current) || (required > 0 && Blocked(required))) return null;
            var version = Observe();
            var choice = seed.Pick(scope.Goal, scope.Revision, eligible, draw, required, cues);
            return version.Changed ? null : choice;
        }

        // Validate the original ticket against the live options immediately before dispatch.
        internal bool CanAct(SeedDecision ticket, SeedScope current, bool permitted, IEnumerable<Idea> eligible)
        {
            if (!permitted || !Available || rows.Count == Limit || !current.Equals(scope) || !ticket.Scope.Equals(scope) ||
                ticket.Occurrence <= Through || ticket.Action <= 0 || Blocked(ticket.Action) ||
                ticket.Outcome != SeedOutcome.Untried ||
                !ticket.Valid()) return false;
            var version = Observe();
            bool found = false;
            foreach (Idea idea in eligible)
                if (idea.Id == ticket.Action && idea.Weight > 0) { found = true; break; }
            return found && !version.Changed;
        }

        private bool Blocked(int action)
        {
            return rows.Exists(d => d.Action == action &&
                (d.Outcome == SeedOutcome.Failed || d.Outcome == SeedOutcome.Corrected));
        }

        internal bool Record(SeedDecision decision, SeedScope current, bool permitted)
        {
            if (!permitted || owner != null || !current.Equals(scope) || !decision.Scope.Equals(scope) ||
                decision.Occurrence <= Through || rows.Count == Limit || !decision.Valid()) return false;
            // A blocked option needs a fresh revision. Never retain a rejected confirmation that
            // could become active when the failure is withdrawn.
            if (decision.Outcome == SeedOutcome.Confirmed && Blocked(decision.Action)) return false;
            decision = decision.Copy();
            if (decision.Outcome == SeedOutcome.Confirmed)
                decision.Related = Array.FindAll(decision.Related, id => !Blocked(id));
            Changed();
            Apply(decision);
            rows.Add(decision);
            Through = decision.Occurrence;
            return true;
        }

        private void Apply(SeedDecision decision)
        {
            Feedback feedback;
            switch (decision.Outcome)
            {
                case SeedOutcome.Delivered: feedback = Feedback.Used; break;
                case SeedOutcome.Confirmed: feedback = Feedback.Confirmed; break;
                case SeedOutcome.Failed: feedback = Feedback.Failed; break;
                case SeedOutcome.Corrected: feedback = Feedback.Corrected; break;
                default: return;
            }
            seed.Note(scope.Goal, scope.Revision, decision.Occurrence, decision.Action, feedback, decision.Related);
        }

        // Keep the high-water mark even when the newest observation is forgotten.
        internal bool Forget(long occurrence, long nextGeneration)
        {
            if (owner != null || nextGeneration <= scope.Generation || occurrence <= 0) return false;
            int index = rows.FindIndex(d => d.Occurrence == occurrence);
            if (index < 0) return false;
            Changed();
            var removed = rows[index];
            rows.RemoveAt(index);
            if (removed.Outcome == SeedOutcome.Corrected)
            {
                // Removing the correction must not revive the claims it already invalidated.
                rows.RemoveAll(d => d.Occurrence < occurrence && d.Action == removed.Action &&
                    (d.Outcome == SeedOutcome.Confirmed || d.Outcome == SeedOutcome.Delivered));
            }
            scope.Generation = nextGeneration;
            seed.Clear();
            seed.Begin(scope.Goal, scope.Revision);
            for (int i = 0; i < rows.Count; i++)
            {
                SeedDecision row = rows[i];
                row.Scope = scope;
                if (removed.Outcome == SeedOutcome.Corrected && row.Outcome == SeedOutcome.Confirmed)
                    row.Related = Array.FindAll(row.Related, id => id != removed.Action);
                rows[i] = row;
                Apply(row);
            }
            return true;
        }

#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal SeedDecision[] Inspect(SeedScope current, bool permitted)
        {
            if (!permitted || !Available || !scope.Equals(current)) return null;
            return rows.ConvertAll(d => d.Copy()).ToArray();
        }

        // Numeric format, little endian. The current scope and cursor must come from the owner,
        // never from an old checkpoint. Fail closed on a missing, malformed or incompatible record.
#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal byte[] Save(SeedScope current, bool permitted)
        {
            if (!permitted || !Available || !scope.Equals(current)) return null;
            using (var stream = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(stream))
            {
                w.Write(Version);
                w.Write(scope.Source); w.Write(scope.Actor); w.Write(scope.Recipient);
                w.Write(scope.World); w.Write(scope.Branch); w.Write(scope.Goal);
                w.Write(scope.Effect); w.Write(scope.Meanings); w.Write(scope.Revision); w.Write(scope.Generation);
                w.Write(Through); w.Write(rows.Count);
                foreach (SeedDecision d in rows)
                {
                    w.Write(d.Occurrence); w.Write(d.ObservedAt);
                    w.Write(d.Action); w.Write(d.Expected); w.Write(d.Observed); w.Write(d.Responsible);
                    w.Write(d.Intervention); w.Write(d.ElapsedMs); w.Write((int)d.Origin); w.Write((int)d.Outcome);
                    w.Write(d.Options.Length);
                    foreach (Idea option in d.Options)
                    {
                        w.Write(option.Id); w.Write(option.Weight); w.Write(option.Reasons);
                    }
                    w.Write(d.Related.Length);
                    foreach (int id in d.Related) w.Write(id);
                }
                return stream.ToArray();
            }
        }

#if NET5_0_OR_GREATER
        [return: System.Diagnostics.CodeAnalysis.MaybeNull]
#endif
        internal static SeedReplay Restore(SeedScope current, bool permitted, long through, byte[] data)
        {
            if (!permitted || !current.Valid || through < 0 || data == null || data.Length > 256 * 1024) return null;
            try
            {
                using (var stream = new System.IO.MemoryStream(data, false))
                using (var r = new System.IO.BinaryReader(stream))
                {
                    if (r.ReadInt32() != Version) return null;
                    var saved = new SeedScope {
                        Source = r.ReadInt32(), Actor = r.ReadInt32(), Recipient = r.ReadInt32(),
                        World = r.ReadInt32(), Branch = r.ReadInt32(), Goal = r.ReadInt32(),
                        Effect = r.ReadInt32(), Meanings = r.ReadInt32(),
                        Revision = r.ReadInt64(), Generation = r.ReadInt64()
                    };
                    if (!current.Equals(saved) || r.ReadInt64() != through) return null;
                    int count = r.ReadInt32();
                    if (count < 0 || count > Limit) return null;
                    var replay = new SeedReplay(current);
                    for (int i = 0; i < count; i++)
                    {
                        var d = new SeedDecision {
                            Scope = saved, Occurrence = r.ReadInt64(), ObservedAt = r.ReadInt64(),
                            Action = r.ReadInt32(), Expected = r.ReadInt32(), Observed = r.ReadInt32(),
                            Responsible = r.ReadInt32(), Intervention = r.ReadInt32(), ElapsedMs = r.ReadInt32(),
                            Origin = (Origin)r.ReadInt32(), Outcome = (SeedOutcome)r.ReadInt32()
                        };
                        int size = r.ReadInt32();
                        if (size < 0 || size > 128) return null;
                        d.Options = new Idea[size];
                        for (int j = 0; j < size; j++)
                            d.Options[j] = new Idea(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        size = r.ReadInt32();
                        if (size < 0 || size > 8) return null;
                        d.Related = new int[size];
                        for (int j = 0; j < size; j++) d.Related[j] = r.ReadInt32();
                        if (d.Occurrence > through || !replay.Record(d, current, true)) return null;
                    }
                    if (stream.Position != stream.Length) return null;
                    replay.Through = through;
                    return replay;
                }
            }
            catch (System.IO.EndOfStreamException) { return null; }
            catch (ArgumentOutOfRangeException) { return null; }
        }
    }
}
