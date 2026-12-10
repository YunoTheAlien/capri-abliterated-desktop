// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/raw.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Editing raw shapes that share edges and points (ADR 0041). A layer's merged drawing is one
    // element per fill region and per stroke run (ADR 0031), so a corner or an edge they share is
    // stored once in each of them. Bending an edge or moving a point with the Selection tool has to
    // change every copy the same way, so the drawing stays joined. These are the pure parts: finding
    // the copies of an edge in a path and replacing them, making sure a path has an anchor where
    // another shape ends, and the nearest point on a curve (for snapping).
    //
    // A cubic Bezier segment (`Cubic`) is a Vec2[4]: start, two control points, end.

    // One segment of a subpath: a cubic, and whether it is a straight line (kept a line when the path
    // is written back).
    internal struct Seg : IEquatable<Seg>
    {
        public Vec2[] C;
        public bool IsLine;

        public Seg(Vec2[] c, bool line) { C = c; IsLine = line; }

        public static Seg Line(Vec2 a, Vec2 b) { return new Seg(new[] { a, a.Lerp(b, 1f / 3f), a.Lerp(b, 2f / 3f), b }, true); }

        // The same segment run the other way.
        public Seg Reversed() { return new Seg(new[] { C[3], C[2], C[1], C[0] }, IsLine); }

        public bool Equals(Seg o) { return IsLine == o.IsLine && C.SequenceEqual(o.C); }
        public override bool Equals(object o) { return o is Seg && Equals((Seg)o); }
        public override int GetHashCode() { return C[0].GetHashCode() * 31 + C[3].GetHashCode(); }
        public override string ToString() { return "Seg { c: [" + string.Join(", ", C) + "], line: " + (IsLine ? "true" : "false") + " }"; }
    }

    // A subpath as its segments, each starting where the one before ends. A closed one ends where
    // it starts.
    internal sealed class Sub : IEquatable<Sub>
    {
        public List<Seg> Segs = new List<Seg>();
        public bool Closed;

        public Sub() { }
        public Sub(List<Seg> segs, bool closed) { Segs = segs; Closed = closed; }

        public bool Equals(Sub o) { return o != null && Closed == o.Closed && Segs.SequenceEqual(o.Segs); }
        public override bool Equals(object o) { return Equals(o as Sub); }
        public override int GetHashCode() { return Segs.Count * 2 + (Closed ? 1 : 0); }
        public override string ToString() { return "Sub { segs: [" + string.Join(", ", Segs) + "], closed: " + (Closed ? "true" : "false") + " }"; }
    }

    internal static class Raw
    {
        // Most commands one pass looks at (keeps an edit's cost bounded).
        const int MaxCmds = 100000;

        // Segment `cmd` of `path` as a cubic from where it starts (lines and quadratics raised exactly).
        // `None` for anything that is not a segment.
        internal static Vec2[] SegmentCubic(Path path, int cmd)
        {
            Vec2? s0 = path.SegmentStart(cmd);
            if (!s0.HasValue || cmd < 0 || cmd >= path.Cmds.Count) return null;
            Vec2 s = s0.Value;
            PathCmd c = path.Cmds[cmd];
            switch (c.Kind)
            {
                case PathKind.LineTo: return new[] { s, s.Lerp(c.P, 1f / 3f), s.Lerp(c.P, 2f / 3f), c.P };
                case PathKind.QuadTo: return new[] { s, s.Lerp(c.A, 2f / 3f), c.P.Lerp(c.A, 2f / 3f), c.P };
                case PathKind.CubicTo: return new[] { s, c.A, c.B, c.P };
            }
            return null;
        }

        // `c` mapped by `m` (an affine map takes control points to control points exactly).
        internal static Vec2[] Transform(Vec2[] c, Affine m) { return c.Select(p => m.Apply(p)).ToArray(); }

        // `c` with its point at `t` moved by `d` and its ends kept: both control points move alike
        // and carry that point, as [`Path::bend_segment`] does.
        internal static Vec2[] Bend(Vec2[] c, float t, Vec2 d)
        {
            Path p = new Path();
            p.MoveTo(c[0]).CubicTo(c[1], c[2], c[3]);
            if (!p.BendSegment(1, t, d)) return null;
            Vec2[] b = SegmentCubic(p, 1);
            return b != null && b.All(q => q.IsFinite()) ? b : null;
        }

        static void Split(Vec2[] c, float t, out Vec2[] left, out Vec2[] right)
        {
            Vec2 a = c[0].Lerp(c[1], t), b = c[1].Lerp(c[2], t), d = c[2].Lerp(c[3], t);
            Vec2 e = a.Lerp(b, t), f = b.Lerp(d, t);
            Vec2 m = e.Lerp(f, t);
            left = new[] { c[0], a, e, m };
            right = new[] { m, f, d, c[3] };
        }

        // The part of `c` from `t0` to `t1` (reversed when `t1 < t0`).
        internal static Vec2[] Sub(Vec2[] c, float t0, float t1)
        {
            if (t1 < t0)
            {
                Vec2[] r = Sub(c, t1, t0);
                return new[] { r[3], r[2], r[1], r[0] };
            }
            Vec2[] left, right;
            if (t1 >= 1f) left = (Vec2[])c.Clone();
            else Split(c, Rs.Max(t1, 0f), out left, out right);
            if (t0 <= 0f || t1 <= 0f) return left;
            Split(left, Rs.Clamp(t0 / t1, 0f, 1f), out right, out left);
            return left;
        }

        // The parameter on `c` nearest `p`, and the distance.
        internal static void Nearest(Vec2[] c, Vec2 p, out float t, out float d)
        {
            const int N = 32;
            float bestT = 0f, bestD = float.PositiveInfinity;
            for (int i = 0; i <= N; i++)
            {
                float ti = i / (float)N;
                float di = Geo.CubicPoint(c, ti).Distance(p);
                if (di < bestD) { bestT = ti; bestD = di; }
            }
            // Golden-section search around the best sample.
            float lo = Rs.Max(bestT - 1f / N, 0f), hi = Rs.Min(bestT + 1f / N, 1f);
            const float G = 0.618034f;
            for (int k = 0; k < 30; k++)
            {
                float m1 = hi - (hi - lo) * G, m2 = lo + (hi - lo) * G;
                if (Geo.CubicPoint(c, m1).Distance(p) < Geo.CubicPoint(c, m2).Distance(p)) hi = m2;
                else lo = m1;
            }
            float tm = 0.5f * (lo + hi);
            float dm = Geo.CubicPoint(c, tm).Distance(p);
            if (dm < bestD) { t = tm; d = dm; }
            else { t = bestT; d = bestD; }
        }

        static bool BoundsMeet(Vec2[] a, Vec2[] b, float pad)
        {
            Func<Vec2[], Vec2> lo = c => c.Aggregate(new Vec2(float.PositiveInfinity, float.PositiveInfinity), (m, p) => new Vec2(Rs.Min(m.X, p.X), Rs.Min(m.Y, p.Y)));
            Func<Vec2[], Vec2> hi = c => c.Aggregate(new Vec2(float.NegativeInfinity, float.NegativeInfinity), (m, p) => new Vec2(Rs.Max(m.X, p.X), Rs.Max(m.Y, p.Y)));
            Vec2 al = lo(a), ah = hi(a), bl = lo(b), bh = hi(b);
            return al.X <= bh.X + pad && bl.X <= ah.X + pad && al.Y <= bh.Y + pad && bl.Y <= ah.Y + pad;
        }

        // Where `c` runs along `of`: the parameters on `of` of its two ends, when both ends and three
        // points between lie within `tol` of it and it is not a single point there.
        static bool Along(Vec2[] c, Vec2[] of, float tol, out float u0, out float u1)
        {
            float d0, d1;
            Nearest(of, c[0], out u0, out d0);
            Nearest(of, c[3], out u1, out d1);
            if (d0 > tol || d1 > tol || Math.Abs(u1 - u0) < 1e-4f) return false;
            foreach (float t in new[] { 0.25f, 0.5f, 0.75f })
            {
                float ut, dt;
                Nearest(of, Geo.CubicPoint(c, t), out ut, out dt);
                if (!(dt <= tol)) return false;
            }
            return true;
        }

        // `piece` with its ends moved onto `a` and `b`, the handles moving with them (the anchors of a
        // path stay exactly where they were, so it stays joined to its neighbours).
        static PathCmd Pinned(Vec2[] piece, Vec2 a, Vec2 b)
        {
            return PathCmd.CubicTo(piece[1] + (a - piece[0]), piece[2] + (b - piece[3]), b);
        }

        // Replaces every stretch of `path` that runs along `old` with the same stretch of `new` (the
        // edge `old` bent into `new`; their ends are the same). A segment lying along part of `old`
        // takes that part of `new`; a segment that `old` lies along part of is split at `old`'s ends
        // first. Returns how many segments changed.
        internal static int Follow(Path path, Vec2[] old, Vec2[] nw, float tol)
        {
            if (!(Rs.IsFinite(tol) && tol > 0f) || !old.Concat(nw).All(p => p.IsFinite())) return 0;
            int changed = 0;
            int k = 0;
            while (k < Math.Min(path.Cmds.Count, MaxCmds))
            {
                Vec2[] s = SegmentCubic(path, k);
                if (s == null) { k++; continue; }
                if (!BoundsMeet(s, old, tol)) { k++; continue; }
                float u0, u1;
                if (Along(s, old, tol, out u0, out u1))
                {
                    // All of this segment is a stretch of the edge.
                    path.Cmds[k] = Pinned(Sub(nw, u0, u1), s[0], s[3]);
                    changed++;
                    k++;
                    continue;
                }
                float s0, s1;
                if (!Along(old, s, tol, out s0, out s1)) { k++; continue; }
                // The edge is a stretch of this (longer) segment: cut it out and replace it.
                float lo = Rs.Min(s0, s1), hi = Rs.Max(s0, s1);
                const float End = 1e-4f;
                if (hi < 1f - End && !path.SplitSegment(k, hi)) { k++; continue; }
                int mid = lo > End && path.SplitSegment(k, lo / Rs.Max(hi, End)) ? k + 1 : k;
                Vec2[] m = SegmentCubic(path, mid);
                Vec2? start = path.SegmentStart(mid);
                if (m != null && start.HasValue)
                {
                    Vec2[] piece = s0 <= s1 ? nw : new[] { nw[3], nw[2], nw[1], nw[0] };
                    path.Cmds[mid] = Pinned(piece, start.Value, m[3]);
                    changed++;
                }
                k = mid + 1;
            }
            return changed;
        }

        // The anchors of `path` at `p` (within `tol`), as the commands that name them. When none is
        // there but a segment passes within `tol` (another shape ends on this one's edge), the segment
        // is split there first, so the point can move with the shapes that end on it.
        internal static List<int> AnchorsAt(Path path, Vec2 p, float tol)
        {
            List<int> found = path.EditableAnchors().Where(kv => kv.Value.Distance(p) <= tol).Select(kv => kv.Key).ToList();
            if (found.Count > 0 || path.Cmds.Count >= MaxCmds) return found;
            NearestSegment? ns = path.FindNearestSegment(p, Affine.Identity);
            if (ns.HasValue && ns.Value.D <= tol && ns.Value.T > 0f && ns.Value.T < 1f && path.SplitSegment(ns.Value.Cmd, ns.Value.T)) return new List<int> { ns.Value.Cmd };
            return new List<int>();
        }

        // ----- points shared by several shapes (ADR 0045) ------------------------------------------------

        // `path` as subpaths (a `Close` that draws an edge back to the start gets that edge as a line;
        // a lone move is dropped).
        internal static List<Sub> Subpaths(Path path)
        {
            Path p = path.Clone();
            p.CloseExplicitly();
            List<Sub> output = new List<Sub>();
            Sub cur = null;
            int count = Math.Min(p.Cmds.Count, MaxCmds);
            for (int k = 0; k < count; k++)
            {
                PathCmd cmd = p.Cmds[k];
                if (cmd.Kind == PathKind.MoveTo)
                {
                    if (cur != null && cur.Segs.Count > 0) output.Add(cur);
                    cur = new Sub();
                }
                else if (cmd.Kind == PathKind.Close)
                {
                    if (cur != null && cur.Segs.Count > 0)
                    {
                        cur.Closed = true;
                        output.Add(cur);
                    }
                    cur = null;
                }
                else
                {
                    Vec2[] c = SegmentCubic(p, k);
                    if (c != null)
                    {
                        if (cur == null) cur = new Sub();
                        cur.Segs.Add(new Seg(c, cmd.Kind == PathKind.LineTo));
                    }
                }
            }
            if (cur != null && cur.Segs.Count > 0) output.Add(cur);
            return output;
        }

        // The path of `subs` (lines as lines, everything else as cubics).
        internal static Path FromSubpaths(IEnumerable<Sub> subs)
        {
            Path p = new Path();
            foreach (Sub s in subs)
            {
                if (s.Segs.Count == 0) continue;
                p.MoveTo(s.Segs[0].C[0]);
                foreach (Seg g in s.Segs)
                {
                    if (g.IsLine) p.LineTo(g.C[3]);
                    else p.CubicTo(g.C[1], g.C[2], g.C[3]);
                }
                if (s.Closed) p.Close();
            }
            return p;
        }

        // The segments of `subs` that start or end at `at` (within `tol`), each as the edge leaving
        // `at` (reversed when it ends there).
        internal static List<Seg> EdgesAt(IEnumerable<Sub> subs, Vec2 at, float tol)
        {
            List<Seg> output = new List<Seg>();
            foreach (Sub s in subs)
                foreach (Seg g in s.Segs)
                {
                    if (g.C[0].Distance(at) <= tol) output.Add(g);
                    if (g.C[3].Distance(at) <= tol) output.Add(g.Reversed());
                }
            return output;
        }

        // Whether two edges leaving one anchor are the same edge: their far ends and points along them
        // within `tol`.
        internal static bool SameEdge(Seg a, Seg b, float tol)
        {
            return a.C[3].Distance(b.C[3]) <= tol && new[] { 0.25f, 0.5f, 0.75f }.All(t => Geo.CubicPoint(a.C, t).Distance(Geo.CubicPoint(b.C, t)) <= tol * 2f);
        }

        // The edges among `edges` that are distinct ([`same_edge`]), in order.
        internal static List<Seg> DistinctEdges(IEnumerable<Seg> edges, float tol)
        {
            List<Seg> output = new List<Seg>();
            foreach (Seg e in edges) if (!output.Any(x => SameEdge(x, e, tol))) output.Add(e);
            return output;
        }

        // The one edge in place of the edges `a` and `b` that leave an anchor: from `a`'s far end to
        // `b`'s. Two lines make a line; anything else the cubic that fits both best, keeping the
        // directions they leave their far ends in ([`Path::merge_at`]'s fit).
        internal static Seg? Join(Seg a, Seg b)
        {
            if (a.IsLine && b.IsLine) return Seg.Line(a.C[3], b.C[3]);
            Vec2[] c = Geo.MergeCubics(a.Reversed().C, b.C);
            if (c == null) return null;
            return new Seg(c, false);
        }

        // The edges `a` and `b` that leave one anchor, made smooth there: their handles at the anchor on
        // one line, along the direction from `a`'s far end to `b`'s, each a third of its edge's chord
        // long ([`Path::make_smooth`]). `None` when the far ends coincide.
        internal static bool SmoothPair(Seg a, Seg b, out Seg na, out Seg nb)
        {
            na = nb = default(Seg);
            Vec2 at = a.C[0];
            Vec2 dir = (b.C[3] - a.C[3]).Normalized();
            if (dir == Vec2.Zero) return false;
            Vec2 ha = at - dir * (at.Distance(a.C[3]) / 3f);
            Vec2 hb = at + dir * (at.Distance(b.C[3]) / 3f);
            na = new Seg(new[] { at, ha, a.C[2], a.C[3] }, false);
            nb = new Seg(new[] { at, hb, b.C[2], b.C[3] }, false);
            return na.C.Concat(nb.C).All(p => p.IsFinite());
        }

        // `e` (leaving an anchor) with its handle at the anchor set to `handle` (stage-space position).
        // Straight lines keep their far end as a corner. `None` when non-finite.
        internal static Seg? WithHandle(Seg e, Vec2 handle)
        {
            if (!handle.IsFinite()) return null;
            Vec2 farH = e.IsLine ? e.C[3] : e.C[2];
            Seg output = new Seg(new[] { e.C[0], handle, farH, e.C[3] }, false);
            return output.C.All(p => p.IsFinite()) ? output : (Seg?)null;
        }

        // `e` (leaving an anchor) with its handle at the anchor drawn in onto it: a corner there. `None`
        // when it has none to draw in (a line, or a handle already on the anchor).
        internal static Seg? Corner(Seg e)
        {
            return !e.IsLine && e.C[1].Distance(e.C[0]) > 1e-4f ? new Seg(new[] { e.C[0], e.C[0], e.C[2], e.C[3] }, false) : (Seg?)null;
        }

        // Handles at one anchor lying on one line, on opposite sides, within this angle's sine (3 degrees): a
        // smooth anchor.
        const float SmoothSin = 0.052f;

        // Whether the handles `h` and `k` of the anchor `a` make it smooth: both off the anchor, on one
        // line through it, on opposite sides.
        internal static bool SmoothAt(Vec2 a, Vec2 h, Vec2 k)
        {
            Vec2 u = h - a, v = k - a;
            float lu = u.Length(), lv = v.Length();
            return lu > 1e-4f && lv > 1e-4f && u.Dot(v) < 0f && Math.Abs(u.Cross(v) / (lu * lv)) <= SmoothSin;
        }

        // `k` turned about the anchor `a` so it lies opposite `h`, keeping its length (the other handle
        // of a smooth anchor while `h` is dragged). `k` itself when `h` is on the anchor.
        internal static Vec2 TurnedOpposite(Vec2 a, Vec2 h, Vec2 k)
        {
            Vec2 dir = (h - a).Normalized();
            if (dir == Vec2.Zero) return k;
            return a - dir * a.Distance(k);
        }

        // Deletes the anchor at `at` (within `tol`) from `subs`, where the drawing has the distinct
        // edges `edges` leaving it.
        //
        // * Two edges: every copy of either becomes `joined` (the edge from the first's far end to the
        //   second's, see [`join`]). A run through the anchor takes it once in place of both; a line
        //   ending there now runs along the whole new edge, so the drawing stays connected.
        // * One edge (the free end of lines): the segment there goes.
        //
        // Returns whether anything changed. Subpaths may be left empty or flat: see [`tidy`].
        internal static bool DeleteAnchor(IList<Sub> subs, Vec2 at, IList<Seg> edges, Seg? joined, float tol)
        {
            Func<Seg, int> which = e =>
            {
                for (int i = 0; i < edges.Count; i++) if (SameEdge(edges[i], e, tol)) return i;
                return -1;
            };
            // The new edge leaving the far end of edge `from` (towards the other edge's far end).
            Func<int, Seg?> toward = from =>
            {
                if (!joined.HasValue) return null;
                return from == 0 ? joined.Value : joined.Value.Reversed();
            };
            bool changed = false;
            foreach (Sub s in subs)
            {
                // Each pass takes one vertex at `at`; bounded by the segments there are.
                int passes = s.Segs.Count;
                for (int pass = 0; pass <= passes; pass++)
                {
                    VertexKind kind;
                    int v;
                    if (!VertexAt(s, at, tol, out kind, out v)) break;
                    bool done = false;
                    if (kind == VertexKind.Through)
                    {
                        // in: segs[v - 1] arrives, out: segs[v] leaves (v >= 1 after rotation).
                        if (v - 1 < 0 || v >= s.Segs.Count) break;
                        Seg inn = s.Segs[v - 1], outS = s.Segs[v];
                        int a = which(inn.Reversed()), b = which(outS);
                        if (a >= 0 && b >= 0 && edges.Count == 2 && a != b)
                        {
                            Seg? n = toward(a);
                            if (n.HasValue)
                            {
                                s.Segs.RemoveRange(v - 1, 2);
                                s.Segs.Insert(v - 1, n.Value);
                                done = true;
                            }
                        }
                    }
                    else if (kind == VertexKind.Start)
                    {
                        int a = s.Segs.Count > 0 ? which(s.Segs[0]) : -1;
                        if (a >= 0 && edges.Count == 2)
                        {
                            // The new first segment ends where the old one did.
                            Seg? n = toward(1 - a);
                            if (n.HasValue && s.Segs.Count > 0) { s.Segs[0] = n.Value; done = true; }
                        }
                        else if (a >= 0 && edges.Count == 1)
                        {
                            s.Segs.RemoveAt(0);
                            done = true;
                        }
                    }
                    else
                    {
                        int a = s.Segs.Count > 0 ? which(s.Segs[s.Segs.Count - 1].Reversed()) : -1;
                        if (a >= 0 && edges.Count == 2)
                        {
                            Seg? n = toward(a);
                            if (n.HasValue && s.Segs.Count > 0) { s.Segs[s.Segs.Count - 1] = n.Value; done = true; }
                        }
                        else if (a >= 0 && edges.Count == 1)
                        {
                            s.Segs.RemoveAt(s.Segs.Count - 1);
                            done = true;
                        }
                    }
                    if (!done) break;
                    changed = true;
                }
            }
            return changed;
        }

        // Where a subpath has a vertex at a point: between segments `v - 1` and `v` (a closed subpath is
        // turned so `v >= 1`), or an open subpath's start or end.
        enum VertexKind { Through, Start, End }

        static bool VertexAt(Sub s, Vec2 at, float tol, out VertexKind kind, out int v)
        {
            kind = VertexKind.Through;
            v = 0;
            int n = s.Segs.Count;
            if (n == 0) return false;
            if (s.Closed)
            {
                int p = s.Segs.FindIndex(g => g.C[0].Distance(at) <= tol);
                if (p < 0) return false;
                // Turn the loop so the vertex is not at the seam.
                int turn = p == 0 ? n - 1 : 0;
                if (turn > 0)
                {
                    List<Seg> head = s.Segs.GetRange(0, turn);
                    s.Segs.RemoveRange(0, turn);
                    s.Segs.AddRange(head);
                }
                v = p == 0 ? 1 : p;
                return true;
            }
            if (s.Segs[0].C[0].Distance(at) <= tol) { kind = VertexKind.Start; return true; }
            if (s.Segs[n - 1].C[3].Distance(at) <= tol) { kind = VertexKind.End; return true; }
            for (int i = 1; i < n; i++)
                if (s.Segs[i].C[0].Distance(at) <= tol) { v = i; return true; }
            return false;
        }

        // Drops the subpaths an edit left with nothing to show: no segments, no length, or (when
        // `filled`) a closed outline with no area.
        internal static void Tidy(List<Sub> subs, bool filled)
        {
            subs.RemoveAll(s =>
            {
                List<Vec2> pts = new List<Vec2>();
                foreach (Seg g in s.Segs) for (int i = 0; i < 8; i++) pts.Add(Geo.CubicPoint(g.C, i / 8f));
                if (s.Segs.Count > 0) pts.Add(s.Segs[s.Segs.Count - 1].C[3]);
                float length = 0f;
                for (int i = 0; i + 1 < pts.Count; i++) length += pts[i].Distance(pts[i + 1]);
                if (s.Segs.Count == 0 || length <= 1e-3f) return true;
                if (filled && s.Closed)
                {
                    float area = 0f;
                    for (int i = 0; i + 1 < pts.Count; i++) area += pts[i].Cross(pts[i + 1]);
                    area *= 0.5f;
                    return !(Math.Abs(area) > 1e-3f);
                }
                return false;
            });
        }
    }
}
