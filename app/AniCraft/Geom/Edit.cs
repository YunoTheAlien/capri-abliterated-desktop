// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/edit.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Point editing on Bezier paths: addressing anchors and handles, splitting and removing
    // segments, smooth/corner conversion and nearest-segment search.
    //
    // Addressing: command `i` of a path owns its *end point* (the anchor, slot 0) and its control
    // points: slot 1 is the first control point (`QuadTo`'s or `CubicTo`'s `c1`, the out-handle of
    // the previous anchor) and slot 2 is `CubicTo`'s `c2` (the in-handle of anchor `i`).

    // One stored point: a command and its slot.
    internal struct PointRef : IEquatable<PointRef>
    {
        public int Cmd;
        public byte Slot;
        public PointRef(int cmd, byte slot) { Cmd = cmd; Slot = slot; }
        public bool Equals(PointRef o) { return Cmd == o.Cmd && Slot == o.Slot; }
        public override bool Equals(object o) { return o is PointRef && Equals((PointRef)o); }
        public override int GetHashCode() { return Cmd * 4 + Slot; }
        public override string ToString() { return "(" + Cmd + ", " + Slot + ")"; }
    }

    // The segment nearest a point: its command, parameter and distance.
    internal struct NearestSegment
    {
        public int Cmd;
        public float T, D;
    }

    internal sealed partial class Path
    {
        // Slot numbers.
        public const byte Anchor = 0;
        public const byte C1 = 1;
        public const byte C2 = 2;

        // Points closer than this (stage units) are the same anchor.
        const float LinkEps = 1e-3f;

        // How close to an end (in the segment's parameter) a bend still carries the grabbed point
        // exactly: nearer than this, both handles would have to move more than 4.5 times the drag.
        public const float BendEnd = 0.08f;

        // The point at `(cmd, slot)`.
        public Vec2? Point(int cmd, byte slot)
        {
            if (cmd < 0 || cmd >= Cmds.Count) return null;
            PathCmd c = Cmds[cmd];
            if (slot == Anchor && c.Kind != PathKind.Close) return c.P;
            if (slot == C1 && (c.Kind == PathKind.QuadTo || c.Kind == PathKind.CubicTo)) return c.A;
            if (slot == C2 && c.Kind == PathKind.CubicTo) return c.B;
            return null;
        }

        // Sets the point at `(cmd, slot)`; false when it does not exist or `p` is not finite.
        public bool SetPoint(int cmd, byte slot, Vec2 p)
        {
            if (!p.IsFinite()) return false;
            if (cmd < 0 || cmd >= Cmds.Count) return false;
            PathCmd c = Cmds[cmd];
            if (slot == Anchor && c.Kind != PathKind.Close) c.P = p;
            else if (slot == C1 && (c.Kind == PathKind.QuadTo || c.Kind == PathKind.CubicTo)) c.A = p;
            else if (slot == C2 && c.Kind == PathKind.CubicTo) c.B = p;
            else return false;
            Cmds[cmd] = c;
            return true;
        }

        // Commands that own an anchor, with the anchor position.
        public List<KeyValuePair<int, Vec2>> Anchors()
        {
            List<KeyValuePair<int, Vec2>> all = new List<KeyValuePair<int, Vec2>>();
            for (int i = 0; i < Cmds.Count; i++)
            {
                Vec2? p = Point(i, Anchor);
                if (p.HasValue) all.Add(new KeyValuePair<int, Vec2>(i, p.Value));
            }
            return all;
        }

        // The point a segment command starts from (previous anchor, or the subpath start after a
        // `Close`). `None` for `MoveTo`/`Close` or out of range.
        public Vec2? SegmentStart(int cmd)
        {
            if (!IsSegment(cmd)) return null;
            Vec2 cur = Vec2.Zero, start = Vec2.Zero;
            for (int i = 0; i < cmd; i++)
            {
                PathCmd c = Cmds[i];
                if (c.Kind == PathKind.MoveTo) { cur = c.P; start = c.P; }
                else if (c.Kind == PathKind.Close) cur = start;
                else cur = c.P;
            }
            return cur;
        }

        // Point on segment `cmd` at parameter `t in [0, 1]`.
        public Vec2? SegmentPoint(int cmd, float t)
        {
            Vec2? started = SegmentStart(cmd);
            if (!started.HasValue) return null;
            Vec2 s = started.Value;
            float mt = 1f - t;
            PathCmd c = Cmds[cmd];
            switch (c.Kind)
            {
                case PathKind.LineTo: return s.Lerp(c.P, t);
                case PathKind.QuadTo: return s * (mt * mt) + c.A * (2f * mt * t) + c.P * (t * t);
                case PathKind.CubicTo: return s * (mt * mt * mt) + c.A * (3f * mt * mt * t) + c.B * (3f * mt * t * t) + c.P * (t * t * t);
            }
            return null;
        }

        // Splits segment `cmd` at `t` (de Casteljau), adding an anchor without changing the shape.
        public bool SplitSegment(int cmd, float t)
        {
            if (!Rs.IsFinite(t)) return false;
            t = Rs.Clamp(t, 0f, 1f);
            Vec2? started = SegmentStart(cmd);
            if (!started.HasValue) return false;
            Vec2 s = started.Value;
            PathCmd c = Cmds[cmd];
            PathCmd first, second;
            switch (c.Kind)
            {
                case PathKind.LineTo:
                    first = PathCmd.LineTo(s.Lerp(c.P, t));
                    second = PathCmd.LineTo(c.P);
                    break;
                case PathKind.QuadTo:
                    {
                        Vec2 a = s.Lerp(c.A, t), b = c.A.Lerp(c.P, t);
                        Vec2 m = a.Lerp(b, t);
                        first = PathCmd.QuadTo(a, m);
                        second = PathCmd.QuadTo(b, c.P);
                        break;
                    }
                case PathKind.CubicTo:
                    {
                        Vec2 a = s.Lerp(c.A, t), b = c.A.Lerp(c.B, t), c3 = c.B.Lerp(c.P, t);
                        Vec2 d = a.Lerp(b, t), e = b.Lerp(c3, t);
                        Vec2 m = d.Lerp(e, t);
                        first = PathCmd.CubicTo(a, d, m);
                        second = PathCmd.CubicTo(e, c3, c.P);
                        break;
                    }
                default: return false;
            }
            Cmds[cmd] = first;
            Cmds.Insert(cmd + 1, second);
            return true;
        }

        bool IsSegment(int cmd)
        {
            if (cmd < 0 || cmd >= Cmds.Count) return false;
            PathKind k = Cmds[cmd].Kind;
            return k == PathKind.LineTo || k == PathKind.QuadTo || k == PathKind.CubicTo;
        }

        bool IsKind(int cmd, PathKind kind) { return cmd >= 0 && cmd < Cmds.Count && Cmds[cmd].Kind == kind; }

        // The `MoveTo` that starts the subpath containing `cmd`.
        int? SubpathStart(int cmd)
        {
            if (cmd < 0 || cmd >= Cmds.Count) return null;
            for (int i = cmd; i >= 0; i--) if (Cmds[i].Kind == PathKind.MoveTo) return i;
            return null;
        }

        // The first command after `cmd` that is not a segment, if any.
        int? EndAfter(int cmd)
        {
            for (int j = cmd + 1; j < Cmds.Count; j++) if (!IsSegment(j)) return j;
            return null;
        }

        // Writes every `Close` that would draw an implicit edge as an explicit line back to the
        // subpath start, so each edge of the outline is a command that can be split and curved.
        // The shape does not change.
        public void CloseExplicitly()
        {
            List<PathCmd> output = new List<PathCmd>(Cmds.Count + 4);
            Vec2 cur = Vec2.Zero, start = Vec2.Zero;
            foreach (PathCmd c in Cmds)
            {
                if (c.Kind == PathKind.MoveTo) { cur = c.P; start = c.P; }
                else if (c.Kind == PathKind.Close)
                {
                    if (cur.Distance(start) > LinkEps) output.Add(PathCmd.LineTo(start));
                    cur = start;
                }
                else cur = c.P;
                output.Add(c);
            }
            Cmds = output;
        }

        // In a closed subpath whose last segment returns to the start, the start `MoveTo` and that
        // segment's end are one anchor stored twice. Returns the other copy.
        public int? LinkedAnchor(int cmd)
        {
            if (cmd < 0 || cmd >= Cmds.Count) return null;
            PathCmd c = Cmds[cmd];
            if (c.Kind == PathKind.MoveTo)
            {
                int? end = EndAfter(cmd);
                if (!end.HasValue) return null;
                int last = end.Value - 1;
                if (last <= cmd) return null;
                Vec2? lastAt = Point(last, Anchor);
                if (!lastAt.HasValue) return null;
                return IsKind(end.Value, PathKind.Close) && lastAt.Value.Distance(c.P) <= LinkEps ? last : (int?)null;
            }
            if (IsSegment(cmd) && IsKind(cmd + 1, PathKind.Close))
            {
                int? m = SubpathStart(cmd);
                if (!m.HasValue) return null;
                return LinkedAnchor(m.Value) == cmd ? m : null;
            }
            return null;
        }

        // The command that names an anchor: the `MoveTo` for a closed subpath's start, else `cmd`.
        // Overlays list only canonical anchors, so the start is not drawn twice.
        public int CanonicalAnchor(int cmd)
        {
            if (cmd < 0 || cmd >= Cmds.Count || Cmds[cmd].Kind == PathKind.MoveTo) return cmd;
            int? linked = LinkedAnchor(cmd);
            return linked.HasValue ? linked.Value : cmd;
        }

        // Anchors as the user sees them: one per position, start of a closed subpath once.
        public List<KeyValuePair<int, Vec2>> EditableAnchors()
        {
            return Anchors().FindAll(a => CanonicalAnchor(a.Key) == a.Key);
        }

        // The segments that arrive at and leave anchor `cmd`: `(in, out)`. The in-segment's `C2`
        // and the out-segment's `C1` are the anchor's handles.
        public void AnchorSegments(int cmd, out int? inSeg, out int? outSeg)
        {
            cmd = CanonicalAnchor(cmd);
            int? next = IsSegment(cmd + 1) ? cmd + 1 : (int?)null;
            if (IsKind(cmd, PathKind.MoveTo)) { inSeg = LinkedAnchor(cmd); outSeg = next; }
            else if (IsSegment(cmd)) { inSeg = cmd; outSeg = next; }
            else { inSeg = null; outSeg = null; }
        }

        // Every stored point that moves when anchor `cmd` moves: both copies of the anchor and its
        // two handles.
        public List<PointRef> AnchorGroup(int cmd)
        {
            cmd = CanonicalAnchor(cmd);
            List<PointRef> v = new List<PointRef> { new PointRef(cmd, Anchor) };
            int? k = LinkedAnchor(cmd);
            if (k.HasValue) v.Add(new PointRef(k.Value, Anchor));
            int? i, o;
            AnchorSegments(cmd, out i, out o);
            if (i.HasValue && IsKind(i.Value, PathKind.CubicTo)) v.Add(new PointRef(i.Value, C2));
            if (o.HasValue && IsKind(o.Value, PathKind.CubicTo)) v.Add(new PointRef(o.Value, C1));
            return v;
        }

        // Removes anchor `cmd`. A segment anchor is dropped (the next segment then starts from the
        // previous anchor); a subpath start passes to the next anchor. Refuses when the subpath
        // would be left with fewer than two anchors.
        public bool RemoveAnchor(int cmd)
        {
            cmd = CanonicalAnchor(cmd);
            if (cmd < 0 || cmd >= Cmds.Count) return false;
            PathCmd c = Cmds[cmd];
            int? m = SubpathStart(cmd);
            if (!m.HasValue) return false;
            int segs = 0;
            for (int j = m.Value + 1; j < Cmds.Count && IsSegment(j); j++) segs++;
            int? linked = LinkedAnchor(m.Value);
            int distinct = 1 + segs - (linked.HasValue ? 1 : 0);
            if (distinct <= 2) return false;
            switch (c.Kind)
            {
                case PathKind.MoveTo:
                    {
                        Vec2? nextEnd = Point(cmd + 1, Anchor);
                        if (!nextEnd.HasValue) return false;
                        if (linked.HasValue) SetPoint(linked.Value, Anchor, nextEnd.Value);
                        Cmds[cmd] = PathCmd.MoveTo(nextEnd.Value);
                        Cmds.RemoveAt(cmd + 1);
                        return true;
                    }
                case PathKind.Close: return false;
                default:
                    Cmds.RemoveAt(cmd);
                    return true;
            }
        }

        // Removes the anchor between segments `cmd` and `cmd + 1`, replacing both with the one
        // cubic that comes closest to them: it keeps the outer anchors and the directions their
        // handles leave in, and takes the handle lengths that fit the old curve best (least
        // squares over samples of both segments, with Newton steps refining where each sample
        // falls on the new curve; Schneider, "An Algorithm for Automatically Fitting Digitized
        // Curves", Graphics Gems, 1990). Deleting a point that splitting added gives the old curve
        // back. False (nothing changed) unless both commands are segments.
        public bool MergeAt(int cmd)
        {
            if (!(IsSegment(cmd) && IsSegment(cmd + 1))) return false;
            ToCubic(cmd);
            ToCubic(cmd + 1);
            Vec2? p0 = SegmentStart(cmd);
            if (!p0.HasValue || !IsKind(cmd, PathKind.CubicTo) || !IsKind(cmd + 1, PathKind.CubicTo)) return false;
            PathCmd a = Cmds[cmd], b = Cmds[cmd + 1];
            Vec2[] c = Geo.MergeCubics(new[] { p0.Value, a.A, a.B, a.P }, new[] { a.P, b.A, b.B, b.P });
            if (c == null) return false;
            Cmds[cmd + 1] = PathCmd.CubicTo(c[1], c[2], c[3]);
            Cmds.RemoveAt(cmd);
            return true;
        }

        // Makes anchor `cmd` a corner: its handles collapse onto it (segments stay curves).
        public bool MakeCorner(int cmd)
        {
            Vec2? a = Point(cmd, Anchor);
            if (!a.HasValue) return false;
            int? i, o;
            AnchorSegments(cmd, out i, out o);
            bool changed = false;
            if (i.HasValue && IsKind(i.Value, PathKind.CubicTo)) changed |= SetPoint(i.Value, C2, a.Value);
            if (o.HasValue && IsKind(o.Value, PathKind.CubicTo)) changed |= SetPoint(o.Value, C1, a.Value);
            return changed;
        }

        // Makes anchor `cmd` smooth: neighbouring segments become cubics whose handles at this
        // anchor are collinear, along the direction from the previous to the next anchor.
        public bool MakeSmooth(int cmd)
        {
            Vec2? at = Point(cmd, Anchor);
            if (!at.HasValue) return false;
            Vec2 a = at.Value;
            int? i, o;
            AnchorSegments(cmd, out i, out o);
            Vec2? prev = i.HasValue ? SegmentStart(i.Value) : null;
            Vec2? next = o.HasValue ? Point(o.Value, Anchor) : null;
            Vec2 dir;
            if (prev.HasValue && next.HasValue) dir = (next.Value - prev.Value).Normalized();
            else if (prev.HasValue) dir = (a - prev.Value).Normalized();
            else if (next.HasValue) dir = (next.Value - a).Normalized();
            else return false;
            if (dir == Vec2.Zero) return false;
            if (i.HasValue && prev.HasValue)
            {
                ToCubic(i.Value);
                SetPoint(i.Value, C2, a - dir * (a.Distance(prev.Value) / 3f));
            }
            if (o.HasValue && next.HasValue)
            {
                ToCubic(o.Value);
                SetPoint(o.Value, C1, a + dir * (a.Distance(next.Value) / 3f));
            }
            return true;
        }

        // Writes the implicit closing edge of the subpath containing `cmd` as an explicit line,
        // without shifting `cmd`.
        void CloseSubpathExplicitly(int cmd)
        {
            int? m = SubpathStart(cmd);
            if (!m.HasValue || !IsKind(m.Value, PathKind.MoveTo)) return;
            Vec2 start = Cmds[m.Value].P;
            int? end = EndAfter(cmd);
            if (!end.HasValue || !IsKind(end.Value, PathKind.Close)) return;
            Vec2? lastAt = end.Value >= 1 ? Point(end.Value - 1, Anchor) : null;
            Vec2 cur = lastAt.HasValue ? lastAt.Value : start;
            if (cur.Distance(start) > LinkEps) Cmds.Insert(end.Value, PathCmd.LineTo(start));
        }

        // Turns a line or quadratic segment into a cubic before setting one of its handles: a
        // straight line keeps its far end as a corner (control point on the far anchor), and a
        // quadratic keeps its curve.
        void PromoteForHandle(int cmd, bool outgoing)
        {
            Vec2? started = SegmentStart(cmd);
            if (!started.HasValue) return;
            Vec2 s = started.Value;
            PathCmd c = Cmds[cmd];
            if (c.Kind == PathKind.LineTo) Cmds[cmd] = outgoing ? PathCmd.CubicTo(s, c.P, c.P) : PathCmd.CubicTo(s, s, c.P);
            else if (c.Kind == PathKind.QuadTo) Cmds[cmd] = PathCmd.CubicTo(s + (c.A - s) * (2f / 3f), c.P + (c.A - c.P) * (2f / 3f), c.P);
        }

        // Sets mirrored handles at anchor `cmd` from `handle` (the vector from the anchor to the
        // handle on the outgoing side): the outgoing segment's `C1` goes to `anchor + handle`, the
        // incoming segment's `C2` to `anchor - handle`. Straight segments adjacent to the anchor
        // become cubics keeping their far end a corner; quadratics are raised to cubics first.
        // Zero or non-finite `handle` makes no change.
        public bool SetSmoothHandles(int cmd, Vec2 handle)
        {
            if (!handle.IsFinite() || handle == Vec2.Zero) return false;
            Vec2? at = Point(cmd, Anchor);
            if (!at.HasValue) return false;
            Vec2 a = at.Value;
            CloseSubpathExplicitly(cmd);
            int? i, o;
            AnchorSegments(cmd, out i, out o);
            if (!i.HasValue && !o.HasValue) return false;
            if (i.HasValue)
            {
                PromoteForHandle(i.Value, false);
                SetPoint(i.Value, C2, a - handle);
            }
            if (o.HasValue)
            {
                PromoteForHandle(o.Value, true);
                SetPoint(o.Value, C1, a + handle);
            }
            return true;
        }

        // Converts segment `cmd` to an equivalent cubic (no-op for cubics and non-segments).
        public void ToCubic(int cmd)
        {
            Vec2? started = SegmentStart(cmd);
            if (!started.HasValue) return;
            Vec2 s = started.Value;
            PathCmd c = Cmds[cmd];
            if (c.Kind == PathKind.LineTo) Cmds[cmd] = PathCmd.CubicTo(s.Lerp(c.P, 1f / 3f), s.Lerp(c.P, 2f / 3f), c.P);
            else if (c.Kind == PathKind.QuadTo) Cmds[cmd] = PathCmd.CubicTo(s + (c.A - s) * (2f / 3f), c.P + (c.A - c.P) * (2f / 3f), c.P);
        }

        // Moves anchor `cmd` by `d` with everything attached to it (its other copy on a closed
        // subpath and both handles), so the curve keeps its shape around the anchor.
        public bool MoveAnchor(int cmd, Vec2 d)
        {
            if (!d.IsFinite()) return false;
            bool moved = false;
            foreach (PointRef r in AnchorGroup(cmd))
            {
                Vec2? p = Point(r.Cmd, r.Slot);
                if (p.HasValue) moved |= SetPoint(r.Cmd, r.Slot, p.Value + d);
            }
            return moved;
        }

        // Bends segment `cmd` so its point at `t` moves by `d` while its ends stay put: dragging a
        // curve, as the Selection tool does. The segment becomes a cubic and both control points
        // move by the same amount, `d / (3t(1-t))`, which carries that point exactly. So a straight
        // edge bends into one even arc between its ends wherever it is grabbed, as in Animate
        // (#186); giving each handle its own least move bulged the edge beside the grab instead.
        // Near an end no handle move could carry the point without flinging the middle away, so
        // there the bend is as for a grab [`BEND_END`] along and the point follows part of the way.
        public bool BendSegment(int cmd, float t, Vec2 d)
        {
            if (!Rs.IsFinite(t) || !d.IsFinite() || !SegmentStart(cmd).HasValue) return false;
            ToCubic(cmd);
            t = Rs.Clamp(t, BendEnd, 1f - BendEnd);
            Vec2 o = d * (1f / (3f * t * (1f - t)));
            Vec2? c1 = Point(cmd, C1), c2 = Point(cmd, C2);
            if (!c1.HasValue || !c2.HasValue) return false;
            return SetPoint(cmd, C1, c1.Value + o) && SetPoint(cmd, C2, c2.Value + o);
        }

        // The segment nearest to `p` (in the space `m` maps to): `(cmd, t, distance)`.
        public NearestSegment? FindNearestSegment(Vec2 p, Affine m)
        {
            NearestSegment? best = null;
            int count = Math.Min(Cmds.Count, 100000);
            for (int cmd = 0; cmd < count; cmd++)
            {
                if (!SegmentStart(cmd).HasValue) continue;
                const int steps = 32;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    Vec2? q = SegmentPoint(cmd, t);
                    if (!q.HasValue) continue;
                    float d = m.Apply(q.Value).Distance(p);
                    if (!best.HasValue || d < best.Value.D) best = new NearestSegment { Cmd = cmd, T = t, D = d };
                }
            }
            // refine t around the best sample
            if (!best.HasValue) return null;
            NearestSegment b = best.Value;
            float step = 1f / 64f;
            for (int k = 0; k < 12; k++)
            {
                foreach (float cand in new[] { b.T - step, b.T + step })
                {
                    float c = Rs.Clamp(cand, 0f, 1f);
                    Vec2? q = SegmentPoint(b.Cmd, c);
                    if (q.HasValue)
                    {
                        float dc = m.Apply(q.Value).Distance(p);
                        if (dc < b.D) { b.D = dc; b.T = c; }
                    }
                }
                step *= 0.5f;
            }
            return b;
        }
    }

    internal static partial class Geo
    {
        // The first direction of `cands` (vectors from an end anchor) of some length, unit length.
        static Vec2? Leaving(Vec2 a, Vec2 b, Vec2 c)
        {
            foreach (Vec2 v in new[] { a, b, c }) if (v.Length() > 1e-4f) return v.Normalized();
            return null;
        }

        static float Poly(Vec2[] c) { return c[0].Distance(c[1]) + c[1].Distance(c[2]) + c[2].Distance(c[3]); }

        // One cubic in place of `a` then `b` (see [`Path::merge_at`]). `None` for non-finite input.
        internal static Vec2[] MergeCubics(Vec2[] a, Vec2[] b)
        {
            const int N = 24;
            Vec2 p0 = a[0], p3 = b[3];
            foreach (Vec2 p in a) if (!p.IsFinite()) return null;
            foreach (Vec2 p in b) if (!p.IsFinite()) return null;
            // Direction of travel out of each end (a handle on its anchor: the next point along).
            float span = p0.Distance(p3);
            Vec2? l1st = Leaving(a[1] - p0, a[2] - p0, a[3] - p0);
            Vec2 t1 = l1st.HasValue ? l1st.Value : (p3 - p0).Normalized();
            Vec2? l2nd = Leaving(b[2] - p3, b[1] - p3, b[0] - p3);
            Vec2 t2 = l2nd.HasValue ? l2nd.Value : (p0 - p3).Normalized();
            // (The points are finite, so the lengths are too.)
            if (Poly(a) + Poly(b) <= 1e-6f)
            {
                // Nothing of any length: the straight cubic between the ends.
                return new[] { p0, p0.Lerp(p3, 1f / 3f), p0.Lerp(p3, 2f / 3f), p3 };
            }
            // Where the middle anchor falls on the new curve, `tau`: had the two been cut from one
            // cubic at `tau`, the middle anchor's handles would be in the ratio tau : 1 - tau (de
            // Casteljau), so that ratio places it exactly; a corner falls back on the lengths.
            float inn = a[3].Distance(a[2]), outLen = b[1].Distance(b[0]);
            float tau = inn + outLen > 1e-6f ? inn / (inn + outLen) : Poly(a) / (Poly(a) + Poly(b));
            tau = Rs.IsFinite(tau) ? Rs.Clamp(tau, 0.02f, 0.98f) : 0.5f;
            // Samples of the old curve, and where each starts on the new one.
            List<Vec2> pts = new List<Vec2>(2 * N + 1);
            List<float> u = new List<float>(2 * N + 1);
            for (int i = 0; i <= N; i++) { pts.Add(CubicPoint(a, (float)i / N)); u.Add(tau * i / N); }
            for (int i = 1; i <= N; i++) { pts.Add(CubicPoint(b, (float)i / N)); u.Add(tau + (1f - tau) * i / N); }
            Vec2[] best = { p0, p0 + t1 * (span / 3f), p3 + t2 * (span / 3f), p3 };
            for (int round = 0; round < 16; round++)
            {
                // Least squares for the handle lengths with the parameters fixed (Schneider's
                // generateBezier).
                double c00 = 0, c01 = 0, c11 = 0, x0 = 0, x1 = 0;
                for (int k = 0; k < pts.Count; k++)
                {
                    float t = u[k];
                    float s = 1f - t;
                    float b0 = s * s * s, b1 = 3f * s * s * t, b2 = 3f * s * t * t, b3 = t * t * t;
                    Vec2 v1 = t1 * b1, v2 = t2 * b2;
                    Vec2 rest = pts[k] - (p0 * (b0 + b1) + p3 * (b2 + b3));
                    c00 += v1.Dot(v1);
                    c01 += v1.Dot(v2);
                    c11 += v2.Dot(v2);
                    x0 += v1.Dot(rest);
                    x1 += v2.Dot(rest);
                }
                double det = c00 * c11 - c01 * c01;
                float l1, l2;
                if (Math.Abs(det) > 1e-12) { l1 = (float)((x0 * c11 - x1 * c01) / det); l2 = (float)((c00 * x1 - c01 * x0) / det); }
                else { l1 = span / 3f; l2 = span / 3f; }
                // A handle pointing backwards (or too short to mean anything) is no fit: a third of
                // the way, as a straight segment would have.
                if (!(Rs.IsFinite(l1) && Rs.IsFinite(l2)) || l1 < span * 1e-3f || l2 < span * 1e-3f) { l1 = span / 3f; l2 = span / 3f; }
                best = new[] { p0, p0 + t1 * l1, p3 + t2 * l2, p3 };
                // Newton steps: where on the new curve each sample is nearest.
                Vec2[] c = best;
                for (int k = 0; k < pts.Count; k++)
                {
                    float t = u[k];
                    float s = 1f - t;
                    Vec2 p = CubicPoint(c, t);
                    Vec2 d1 = (c[1] - c[0]) * (3f * s * s) + (c[2] - c[1]) * (6f * s * t) + (c[3] - c[2]) * (3f * t * t);
                    Vec2 d2 = (c[2] - c[1] * 2f + c[0]) * (6f * s) + (c[3] - c[2] * 2f + c[1]) * (6f * t);
                    float num = (p - pts[k]).Dot(d1);
                    float den = d1.Dot(d1) + (p - pts[k]).Dot(d2);
                    if (Math.Abs(den) > 1e-9f)
                    {
                        float next = t - num / den;
                        if (Rs.IsFinite(next)) u[k] = Rs.Clamp(next, 0f, 1f);
                    }
                }
            }
            foreach (Vec2 p in best) if (!p.IsFinite()) return null;
            return best;
        }

        // Ramer-Douglas-Peucker simplification (iterative; bounded memory).
        internal static List<Vec2> Simplify(IList<Vec2> points, float tolerance)
        {
            int n = points.Count;
            if (n < 3) return new List<Vec2>(points);
            float tol = Rs.IsFinite(tolerance) && tolerance > 0f ? tolerance : 0.5f;
            bool[] keep = new bool[n];
            keep[0] = true;
            keep[n - 1] = true;
            Stack<KeyValuePair<int, int>> stack = new Stack<KeyValuePair<int, int>>();
            stack.Push(new KeyValuePair<int, int>(0, n - 1));
            while (stack.Count > 0)
            {
                KeyValuePair<int, int> ab = stack.Pop();
                int a = ab.Key, b = ab.Value;
                if (b <= a + 1) continue;
                Vec2 pa = points[a], pb = points[b];
                int farAt = a;
                float farD = 0f;
                // SegmentDistance written out (the same float steps): this loop is quadratic on a zigzag.
                float abx = pb.X - pa.X, aby = pb.Y - pa.Y;
                float len2 = abx * abx + aby * aby;
                bool along = len2 > 1e-12f;
                for (int i = a + 1; i < b; i++)
                {
                    Vec2 p = points[i];
                    float t = 0f;
                    if (along)
                    {
                        t = ((p.X - pa.X) * abx + (p.Y - pa.Y) * aby) / len2;
                        if (t < 0f) t = 0f;
                        if (t > 1f) t = 1f;
                    }
                    float dx = (pa.X + abx * t) - p.X, dy = (pa.Y + aby * t) - p.Y;
                    float sq = dx * dx + dy * dy;
                    float d = sq >= Rs.MinPositive && sq <= float.MaxValue ? (float)Math.Sqrt(sq) : Rs.Hypot(dx, dy);
                    if (d > farD) { farAt = i; farD = d; }
                }
                if (farD > tol)
                {
                    keep[farAt] = true;
                    stack.Push(new KeyValuePair<int, int>(a, farAt));
                    stack.Push(new KeyValuePair<int, int>(farAt, b));
                }
            }
            List<Vec2> kept = new List<Vec2>();
            for (int i = 0; i < n; i++) if (keep[i]) kept.Add(points[i]);
            return kept;
        }

        // A straight-segment path through `points`.
        internal static Path PolylinePath(IList<Vec2> points, bool closed)
        {
            Path path = new Path();
            for (int i = 0; i < points.Count; i++)
            {
                if (i == 0) path.MoveTo(points[i]);
                else path.LineTo(points[i]);
            }
            if (closed && points.Count > 2) path.Close();
            return path;
        }
    }
}
