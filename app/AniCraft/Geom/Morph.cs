// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/morph.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Shape morphing: turns two arbitrary paths into a compatible pair (same subpaths, same number
    // of cubic segments, aligned start points and windings), so a shape tween is a plain lerp.
    //
    // Method (standard, from the public literature on polygon and Bezier blending):
    // 1. every segment becomes a cubic (lines and quadratics are degree-elevated exactly);
    // 2. subpaths are paired largest to largest by area; a missing partner is grown from, or
    //    shrunk to, the centre of the subpath it pairs with;
    // 3. the shorter subpath of each pair is subdivided, longest segment first (de Casteljau at
    //    the middle), until both have the same number of segments;
    // 4. closed subpaths are aligned: opposite windings are reversed, and the start of the second
    //    is rotated to the anchor that minimizes the summed squared distance between anchors.
    //
    // Shape hints (ADR 0023) steer steps 2 to 4: a hint is a point on the first outline and the
    // point on the second that it must become. Subpaths joined by a hint are paired with each
    // other; each outline is cut at its hinted points, and the pieces between consecutive hints
    // correspond in order (each pair subdivided to the same count), so the hinted points meet
    // exactly. Hints that cross the order of the others are dropped (the longest run in order
    // is kept), as are hints whose subpaths are already paired another way.
    //
    // A cubic segment here (upstream's `Seg`) is a Vec2[3]: control points and end point (the start
    // is the previous end).
    internal static class Morph
    {
        internal sealed class MSub
        {
            public Vec2 Start;
            public List<Vec2[]> Segs = new List<Vec2[]>();
            public bool Closed;

            public MSub(Vec2 start, bool closed) { Start = start; Closed = closed; }

            public MSub Clone()
            {
                MSub s = new MSub(Start, Closed);
                foreach (Vec2[] g in Segs) s.Segs.Add((Vec2[])g.Clone());
                return s;
            }

            public override string ToString() { return "Sub { start: " + Start + ", segs: " + Segs.Count + ", closed: " + (Closed ? "true" : "false") + " }"; }
        }

        // Most segments a subpath is subdivided to (bounds the work on huge paths).
        const int MaxSegs = 4096;
        // Above this many anchors the start-point search samples a subset of rotations.
        const int AlignExact = 256;

        // Rust's `total_cmp` order for f32.
        static int TotalCmp(float a, float b)
        {
            int ia = BitConverter.ToInt32(BitConverter.GetBytes(a), 0), ib = BitConverter.ToInt32(BitConverter.GetBytes(b), 0);
            ia ^= (int)((uint)(ia >> 31) >> 1);
            ib ^= (int)((uint)(ib >> 31) >> 1);
            return ia.CompareTo(ib);
        }

        internal static List<MSub> Subpaths(Path p)
        {
            List<MSub> output = new List<MSub>();
            MSub cur = null;
            Vec2 last = new Vec2(0f, 0f);
            Func<Vec2, Vec2, Vec2[]> third = (a, b) => new[] { a.Lerp(b, 1f / 3f), a.Lerp(b, 2f / 3f), b };
            foreach (PathCmd c in p.Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        if (cur != null && cur.Segs.Count > 0) output.Add(cur);
                        cur = new MSub(c.P, false);
                        last = c.P;
                        break;
                    case PathKind.LineTo:
                        if (cur == null) cur = new MSub(last, false);
                        cur.Segs.Add(third(last, c.P));
                        last = c.P;
                        break;
                    case PathKind.QuadTo:
                        {
                            // Exact degree elevation: c = p + 2/3 (c1 - p), d = q + 2/3 (c1 - q).
                            Vec2[] seg = { last + (c.A - last) * (2f / 3f), c.P + (c.A - c.P) * (2f / 3f), c.P };
                            if (cur == null) cur = new MSub(last, false);
                            cur.Segs.Add(seg);
                            last = c.P;
                            break;
                        }
                    case PathKind.CubicTo:
                        if (cur == null) cur = new MSub(last, false);
                        cur.Segs.Add(new[] { c.A, c.B, c.P });
                        last = c.P;
                        break;
                    default:
                        if (cur != null)
                        {
                            MSub s = cur;
                            cur = null;
                            // An explicit closing edge, so every anchor is a segment end.
                            if (s.Start.Distance(last) > 1e-6f) s.Segs.Add(third(last, s.Start));
                            s.Closed = true;
                            last = s.Start;
                            if (s.Segs.Count > 0) output.Add(s);
                        }
                        break;
                }
            }
            if (cur != null && cur.Segs.Count > 0) output.Add(cur);
            return output;
        }

        internal static List<Vec2> Anchors(MSub s)
        {
            List<Vec2> a = new List<Vec2>(s.Segs.Count + 1) { s.Start };
            foreach (Vec2[] g in s.Segs) a.Add(g[2]);
            return a;
        }

        // Signed area of the anchor polygon (enough to compare windings and sizes).
        static float Area(MSub s)
        {
            List<Vec2> pts = Anchors(s);
            float a = 0f;
            for (int i = 0; i + 1 < pts.Count; i++) a += pts[i].Cross(pts[i + 1]);
            if (pts.Count > 0) a += pts[pts.Count - 1].Cross(pts[0]);
            return a * 0.5f;
        }

        static Vec2 Centre(MSub s)
        {
            Vec2 c = new Vec2(0f, 0f);
            float n = 0f;
            foreach (Vec2 p in Anchors(s))
            {
                c = c + p;
                n += 1f;
            }
            return n > 0f ? c * (1f / n) : s.Start;
        }

        // A subpath of `n` zero-length segments at `p`, shaped like `like` (closed or open).
        static MSub PointLike(Vec2 p, MSub like)
        {
            MSub s = new MSub(p, like.Closed);
            for (int i = 0; i < Math.Max(like.Segs.Count, 1); i++) s.Segs.Add(new[] { p, p, p });
            return s;
        }

        static void Split(Vec2 a, Vec2[] s, out Vec2[] l, out Vec2[] r) { SplitAt(a, s, 0.5f, out l, out r); }

        // De Casteljau split of the cubic from `a` along `s` at parameter `t`.
        static void SplitAt(Vec2 a, Vec2[] s, float t, out Vec2[] l, out Vec2[] r)
        {
            Vec2 b = s[0], c = s[1], d = s[2];
            Vec2 ab = a.Lerp(b, t), bc = b.Lerp(c, t), cd = c.Lerp(d, t);
            Vec2 abc = ab.Lerp(bc, t), bcd = bc.Lerp(cd, t);
            Vec2 m = abc.Lerp(bcd, t);
            l = new[] { ab, abc, m };
            r = new[] { bcd, cd, d };
        }

        static Vec2 PointAt(Vec2 a, Vec2[] s, float t)
        {
            Vec2 b = s[0], c = s[1], d = s[2];
            float u = 1f - t;
            return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
        }

        // The anchor segment `i` starts at.
        static Vec2 SegStart(MSub s, int i)
        {
            if (i == 0) return s.Start;
            return i - 1 < s.Segs.Count ? s.Segs[i - 1][2] : s.Start;
        }

        // A place on a subpath: segment `seg` at parameter `t` (0..=1).
        struct At
        {
            public int Seg;
            public float T;
            public At(int seg, float t) { Seg = seg; T = t; }
            public float Param() { return Seg + T; }
        }

        // Coarse samples per segment before the nearest-point search refines.
        const int NearestSamples = 16;

        // The place on `s` nearest `p`, the point there and its squared distance to `p`.
        static bool NearestOn(MSub s, Vec2 p, out At at, out Vec2 point, out float dist)
        {
            bool have = false;
            at = default(At);
            point = default(Vec2);
            dist = 0f;
            Func<Vec2, float> d2 = q => { Vec2 dd = q - p; return dd.Dot(dd); };
            for (int i = 0; i < s.Segs.Count; i++)
            {
                Vec2[] g = s.Segs[i];
                Vec2 a = SegStart(s, i);
                // A cubic lies inside its control points' box: skip segments that can't be nearer.
                if (have)
                {
                    Vec2 lo = a, hi = a;
                    foreach (Vec2 q in g)
                    {
                        lo = new Vec2(Rs.Min(lo.X, q.X), Rs.Min(lo.Y, q.Y));
                        hi = new Vec2(Rs.Max(hi.X, q.X), Rs.Max(hi.Y, q.Y));
                    }
                    float dx = Rs.Max(Rs.Max(lo.X - p.X, p.X - hi.X), 0f), dy = Rs.Max(Rs.Max(lo.Y - p.Y, p.Y - hi.Y), 0f);
                    if (dx * dx + dy * dy > dist) continue;
                }
                float bt = 0f, bdist = float.PositiveInfinity;
                for (int k = 0; k <= NearestSamples; k++)
                {
                    float tk = k / (float)NearestSamples;
                    float dk = d2(PointAt(a, g, tk));
                    if (dk < bdist) { bt = tk; bdist = dk; }
                }
                // Ternary search around the best sample (the distance is unimodal that close); Newton
                // below takes it the rest of the way.
                float h = 1f / NearestSamples;
                float lo2 = Rs.Max(bt - h, 0f), hi2 = Rs.Min(bt + h, 1f);
                for (int k = 0; k < 10; k++)
                {
                    float m1 = lo2 + (hi2 - lo2) / 3f, m2 = hi2 - (hi2 - lo2) / 3f;
                    if (d2(PointAt(a, g, m1)) < d2(PointAt(a, g, m2))) hi2 = m2;
                    else lo2 = m1;
                }
                // Squared distance is flat at its minimum (f32 can't see past ~1e-4 there): finish with
                // Newton steps on its derivative, (B - p)*B', which crosses zero sharply.
                float blo = Rs.Max(bt - h, 0f), bhi = Rs.Min(bt + h, 1f);
                float t = (lo2 + hi2) * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    Vec2 b = g[0], c = g[1], d = g[2];
                    float u = 1f - t;
                    Vec2 d1 = (b - a) * (3f * u * u) + (c - b) * (6f * u * t) + (d - c) * (3f * t * t);
                    Vec2 d2v = (c - b * 2f + a) * (6f * u) + (d - c * 2f + b) * (6f * t);
                    Vec2 e = PointAt(a, g, t) - p;
                    float f1 = e.Dot(d1), f2 = d1.Dot(d1) + e.Dot(d2v);
                    if (Math.Abs(f2) < 1e-12f || !Rs.IsFinite(f2)) break;
                    t = Rs.Clamp(t - f1 / f2, blo, bhi);
                }
                Vec2 qq = PointAt(a, g, t);
                float tt, dd2;
                Vec2 qf;
                if (d2(qq) <= bdist) { tt = t; qf = qq; dd2 = d2(qq); }
                else { tt = bt; qf = PointAt(a, g, bt); dd2 = bdist; }
                if (!have || dd2 < dist)
                {
                    have = true;
                    at = new At(i, tt);
                    point = qf;
                    dist = dd2;
                }
            }
            return have && point.IsFinite() && Rs.IsFinite(dist);
        }

        // The subpath of `subs` nearest `p`, and the place on it.
        static bool Locate(List<MSub> subs, Vec2 p, out int index, out At at, out Vec2 point, out float dist)
        {
            bool have = false;
            index = 0;
            at = default(At);
            point = default(Vec2);
            dist = 0f;
            for (int i = 0; i < subs.Count; i++)
            {
                At a;
                Vec2 q;
                float d;
                if (NearestOn(subs[i], p, out a, out q, out d) && (!have || d < dist))
                {
                    have = true;
                    index = i;
                    at = a;
                    point = q;
                    dist = d;
                }
            }
            return have;
        }

        // The point on `path`'s outline nearest `p`, and its distance from `p` (`None` for an empty
        // path). What shape hints snap to.
        internal static bool NearestPoint(Path path, Vec2 p, out Vec2 point, out float distance)
        {
            point = default(Vec2);
            distance = 0f;
            if (!p.IsFinite()) return false;
            int i;
            At at;
            float d;
            if (!Locate(Subpaths(path), p, out i, out at, out point, out d)) return false;
            distance = Rs.Sqrt(d);
            return true;
        }

        // Parameters this close count as the same place (or as an anchor).
        const float ParamEps = 1e-4f;

        // Cuts `s` at each place in `at`, so each becomes an anchor; returns their anchor indices
        // (anchor 0 is `start`, anchor k ends segment k-1; on a closed subpath the end is anchor 0).
        static int[] Cut(MSub s, IList<At> at)
        {
            int n = s.Segs.Count;
            // A stable sort, as Rust's `sort_by`.
            List<int> order = Enumerable.Range(0, at.Count).OrderBy(i => at[i].Param(), Comparer<float>.Create(TotalCmp)).ToList();
            int[] anchors = new int[at.Count];
            List<Vec2[]> segs = new List<Vec2[]>(n + at.Count);
            int next = 0;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = SegStart(s, i);
                Vec2[] cur = s.Segs[i];
                float done = 0f; // the part of the original segment already pushed
                while (next < order.Count)
                {
                    int h = order[next];
                    At place = at[h];
                    if (Math.Min(place.Seg, Math.Max(n - 1, 0)) != i) break;
                    next++;
                    float t = Rs.Clamp(place.T, 0f, 1f);
                    float local = done >= 1f - ParamEps ? 1f : Rs.Clamp((t - done) / (1f - done), 0f, 1f);
                    if (local <= ParamEps) anchors[h] = segs.Count;
                    // The end of this segment: the anchor after it.
                    else if (local >= 1f - ParamEps) anchors[h] = segs.Count + 1;
                    else
                    {
                        Vec2[] l, r;
                        SplitAt(a, cur, local, out l, out r);
                        segs.Add(l);
                        anchors[h] = segs.Count;
                        a = l[2];
                        cur = r;
                        done = t;
                    }
                }
                segs.Add(cur);
            }
            int m = segs.Count;
            s.Segs = segs;
            for (int k = 0; k < anchors.Length; k++)
            {
                if (s.Closed && anchors[k] >= m) anchors[k] = 0;
                anchors[k] = Math.Min(anchors[k], m);
            }
            return anchors;
        }

        // The segments of `s` from anchor `from` to anchor `to`, as an open subpath.
        static MSub Piece(MSub s, int from, int to)
        {
            MSub p = new MSub(SegStart(s, from), false);
            if (from <= to && to <= s.Segs.Count) p.Segs.AddRange(s.Segs.GetRange(from, to - from));
            return p;
        }

        // The longest run of `v` that strictly increases (indices into `v`, in order).
        static List<int> IncreasingRun(IList<float> v)
        {
            int n = v.Count;
            int[] len = Enumerable.Repeat(1, n).ToArray();
            int[] prev = Enumerable.Repeat(-1, n).ToArray();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                    if (v[j] + ParamEps < v[i] && len[j] + 1 > len[i])
                    {
                        len[i] = len[j] + 1;
                        prev[i] = j;
                    }
            // The longest; of equal ones, the first.
            int end = -1;
            for (int i = 0; i < n; i++) if (end < 0 || len[i] > len[end]) end = i;
            List<int> output = new List<int>();
            while (end >= 0)
            {
                output.Add(end);
                end = prev[end];
            }
            output.Reverse();
            return output;
        }

        // Approximate length of a cubic: the mean of its chord and control polygon (exact for lines,
        // close for the gentle segments outlines are made of).
        static float SegLen(Vec2 a, Vec2[] g)
        {
            float poly = a.Distance(g[0]) + g[0].Distance(g[1]) + g[1].Distance(g[2]);
            return (poly + a.Distance(g[2])) * 0.5f;
        }

        // How far along `s` each anchor is, as fractions of its length (0 first, 1 last). `None`
        // for a piece of no length.
        static List<float> Fractions(MSub s)
        {
            List<float> acc = new List<float> { 0f };
            float total = 0f;
            for (int i = 0; i < s.Segs.Count; i++)
            {
                total += SegLen(SegStart(s, i), s.Segs[i]);
                acc.Add(total);
            }
            if (!(total > 1e-6f && Rs.IsFinite(total))) return null;
            return acc.Select(c => c / total).ToList();
        }

        // Adds anchors to `s` (whose anchors sit at fractions `own`) at the fractions in `other`
        // it doesn't have yet.
        static void CutAtFractions(MSub s, List<float> own, List<float> other)
        {
            const float Same = 1e-4f;
            List<At> at = new List<At>();
            foreach (float f in other)
            {
                if (own.Any(g => Math.Abs(g - f) <= Same)) continue;
                // The segment it falls in, and how far into it (by length, taken as linear in t).
                int i = -1;
                for (int w = 0; w + 1 < own.Count; w++) if (f > own[w] && f < own[w + 1]) { i = w; break; }
                if (i < 0) continue;
                float lo = own[i], hi = own[i + 1];
                at.Add(new At(i, Rs.Clamp((f - lo) / Rs.Max(hi - lo, 1e-9f), 0f, 1f)));
            }
            if (at.Count > 0) Cut(s, at);
        }

        struct Hint
        {
            public At X, Y;
        }

        // A pair of subpaths made compatible so that each hint's two places meet: both are cut at
        // the hinted places and the pieces between consecutive hints correspond in order. `None`
        // when no hint survives (the caller aligns the pair the usual way).
        static bool HintedPair(MSub x0, MSub y0, List<KeyValuePair<Vec2, Vec2>> hints, out MSub ox, out MSub oy)
        {
            ox = oy = null;
            List<Hint> placed = new List<Hint>();
            foreach (KeyValuePair<Vec2, Vec2> h in hints)
            {
                At a, b;
                Vec2 q;
                float d;
                if (!NearestOn(x0, h.Key, out a, out q, out d)) continue;
                if (!NearestOn(y0, h.Value, out b, out q, out d)) continue;
                placed.Add(new Hint { X = a, Y = b });
            }
            if (placed.Count == 0) return false;
            placed = placed.OrderBy(h => h.X.Param(), Comparer<float>.Create(TotalCmp)).ToList();
            List<Hint> dedup = new List<Hint>();
            foreach (Hint h in placed) if (dedup.Count == 0 || !(Math.Abs(h.X.Param() - dedup[dedup.Count - 1].X.Param()) <= ParamEps)) dedup.Add(h);
            placed = dedup;
            bool closed = x0.Closed && y0.Closed;
            float ny = y0.Segs.Count;
            // On a loop the order counts from the first hint, wrapping round.
            float yFirst = placed[0].Y.Param();
            List<float> key = placed.Select(h => closed ? Rs.RemEuclid(h.Y.Param() - yFirst, Rs.Max(ny, 1f)) : h.Y.Param()).ToList();
            List<Hint> keep;
            if (closed)
            {
                // The first hint anchors the loop; the rest keep the longest run in order after it.
                List<int> rest = Enumerable.Range(1, key.Count - 1).Where(i => key[i] > ParamEps && key[i] < ny - ParamEps).ToList();
                List<int> run = IncreasingRun(rest.Select(i => key[i]).ToList());
                keep = new[] { 0 }.Concat(run.Select(r => rest[r])).Select(i => placed[i]).ToList();
            }
            else keep = IncreasingRun(key).Select(i => placed[i]).ToList();
            MSub x = x0.Clone(), y = y0.Clone();
            int[] ax = Cut(x, keep.Select(h => h.X).ToList());
            int[] ay = Cut(y, keep.Select(h => h.Y).ToList());
            if (closed)
            {
                // Both loops start at the first hint.
                int rx = ax.Length > 0 ? ax[0] : 0, ry = ay.Length > 0 ? ay[0] : 0;
                int nx = Math.Max(x.Segs.Count, 1), nyi = Math.Max(y.Segs.Count, 1);
                x = Rotate(x, rx);
                y = Rotate(y, ry);
                for (int i = 0; i < ax.Length; i++) ax[i] = (ax[i] + nx - rx % nx) % nx;
                for (int i = 0; i < ay.Length; i++) ay[i] = (ay[i] + nyi - ry % nyi) % nyi;
            }
            // Piece boundaries: hints in order, from the start to the end.
            Func<int[], int, List<int>> bounds = (a, n) =>
            {
                List<int> b = closed ? a.ToList() : new[] { 0 }.Concat(a).ToList();
                b.Add(n);
                return b;
            };
            List<int> bx = bounds(ax, x.Segs.Count), by = bounds(ay, y.Segs.Count);
            for (int i = 0; i + 1 < bx.Count; i++) if (bx[i] > bx[i + 1]) return false; // rounding put two hints out of order: morph the usual way
            for (int i = 0; i + 1 < by.Count; i++) if (by[i] > by[i + 1]) return false;
            MSub rxs = new MSub(x.Start, x.Closed), rys = new MSub(y.Start, y.Closed);
            int pieces = Math.Min(bx.Count, by.Count) - 1;
            for (int w = 0; w < pieces; w++)
            {
                MSub px = Piece(x, bx[w], bx[w + 1]), py = Piece(y, by[w], by[w + 1]);
                int n = Math.Max(px.Segs.Count, py.Segs.Count);
                if (n == 0) continue;
                // A hint on an end point leaves an empty piece: it stays a point while the other moves.
                if (px.Segs.Count == 0) px = PointLike(px.Start, py);
                if (py.Segs.Count == 0) py = PointLike(py.Start, px);
                // Points correspond by how far along the piece they are: each piece gets the other's
                // anchors at the same fractions of its length.
                if (rxs.Segs.Count + px.Segs.Count + py.Segs.Count > MaxSegs) return false;
                List<float> fx = Fractions(px), fy = Fractions(py);
                if (fx != null && fy != null)
                {
                    CutAtFractions(px, fx, fy);
                    CutAtFractions(py, fy, fx);
                }
                n = Math.Max(px.Segs.Count, py.Segs.Count);
                Subdivide(px, n);
                Subdivide(py, n);
                if (px.Segs.Count != py.Segs.Count) return false;
                rxs.Segs.AddRange(px.Segs);
                rys.Segs.AddRange(py.Segs);
            }
            if (rxs.Segs.Count == 0) return false;
            ox = rxs;
            oy = rys;
            return true;
        }

        // Subdivides the longest segments (by chord) until there are `n`.
        static void Subdivide(MSub s, int n)
        {
            n = Math.Min(n, MaxSegs);
            while (s.Segs.Count < n)
            {
                int bi = 0;
                float bl = -1f;
                Vec2 prev = s.Start;
                for (int i = 0; i < s.Segs.Count; i++)
                {
                    Vec2[] g = s.Segs[i];
                    float len = prev.Distance(g[0]) + g[0].Distance(g[1]) + g[1].Distance(g[2]);
                    if (len > bl) { bi = i; bl = len; }
                    prev = g[2];
                }
                Vec2 start = bi == 0 ? s.Start : s.Segs[bi - 1][2];
                if (bi >= s.Segs.Count) return;
                Vec2[] l, r;
                Split(start, s.Segs[bi], out l, out r);
                s.Segs[bi] = l;
                s.Segs.Insert(bi + 1, r);
            }
        }

        static MSub Reverse(MSub s)
        {
            // Anchors in reverse; each segment's control points swap.
            List<Vec2> pts = Anchors(s);
            MSub o = new MSub(pts.Count > 0 ? pts[pts.Count - 1] : s.Start, s.Closed);
            for (int i = s.Segs.Count - 1; i >= 0; i--)
            {
                Vec2[] g = s.Segs[i];
                Vec2 from = i < pts.Count ? pts[i] : s.Start;
                o.Segs.Add(new[] { g[1], g[0], from });
            }
            return o;
        }

        // The closed subpath started at anchor `k` (anchor 0 is `start`, anchor i ends segment i-1).
        static MSub Rotate(MSub s, int k)
        {
            int n = s.Segs.Count;
            if (n == 0 || k % n == 0) return s.Clone();
            k = k % n;
            MSub o = new MSub(s.Segs[k - 1][2], true);
            o.Segs.AddRange(s.Segs.GetRange(k, n - k));
            o.Segs.AddRange(s.Segs.GetRange(0, k));
            return o;
        }

        // Rotates closed `b` so its anchors best match `a`'s (both have the same segment count).
        static MSub Align(MSub a, MSub b)
        {
            int n = b.Segs.Count;
            List<Vec2> pa = a.Segs.Select(g => g[2]).ToList(), pb = b.Segs.Select(g => g[2]).ToList();
            if (n == 0 || pa.Count != n) return b.Clone();
            int step = Math.Max((n + AlignExact - 1) / AlignExact, 1);
            int bk = 0;
            float bc = float.PositiveInfinity;
            for (int k = 0; k < n; k += step)
            {
                float cost = 0f;
                for (int i = 0; i < n; i += step)
                {
                    Vec2 d = pa[i] - pb[(i + k) % n];
                    cost += d.Dot(d);
                }
                if (cost < bc) { bk = k; bc = cost; }
            }
            // Segment j of the result is old segment (j + k), so it ends at old anchor pb[j + k].
            return Rotate(b, bk);
        }

        static Path ToPath(IEnumerable<MSub> subs)
        {
            Path p = new Path();
            foreach (MSub s in subs)
            {
                p.Cmds.Add(PathCmd.MoveTo(s.Start));
                foreach (Vec2[] g in s.Segs) p.Cmds.Add(PathCmd.CubicTo(g[0], g[1], g[2]));
                if (s.Closed) p.Cmds.Add(PathCmd.Close);
            }
            return p;
        }

        // Most shape hints a morph honours (Animate's a to z).
        internal const int MaxHints = 26;

        // Two paths with the same structure (all cubics), ready to be blended with [`Path::lerp`].
        // `None` when either path is empty.
        internal static bool Compatible(Path a, Path b, out Path x, out Path y)
        {
            return CompatibleHinted(a, b, new KeyValuePair<Vec2, Vec2>[0], out x, out y);
        }

        // [`compatible`] steered by shape hints: each `(p, q)` is a point on `a`'s outline and the
        // point on `b`'s it becomes (in the paths' own coordinates; see the module docs). No hints
        // gives exactly [`compatible`].
        internal static bool CompatibleHinted(Path a, Path b, IList<KeyValuePair<Vec2, Vec2>> hints, out Path px, out Path py)
        {
            px = py = null;
            List<MSub> sa = Subpaths(a), sb = Subpaths(b);
            if (sa.Count == 0 || sb.Count == 0) return false;
            // Which subpaths each hint joins (and where it sits on each).
            var joins = new List<Tuple<int, int, Vec2, Vec2>>();
            foreach (KeyValuePair<Vec2, Vec2> h in hints.Take(MaxHints))
            {
                if (!(h.Key.IsFinite() && h.Value.IsFinite())) continue;
                int i, j;
                At at;
                Vec2 pp, qq;
                float d;
                if (!Locate(sa, h.Key, out i, out at, out pp, out d)) continue;
                if (!Locate(sb, h.Value, out j, out at, out qq, out d)) continue;
                joins.Add(Tuple.Create(i, j, pp, qq));
            }
            // Subpaths a hint joins pair with each other (the first hint on a subpath decides).
            List<KeyValuePair<int, int>> forced = new List<KeyValuePair<int, int>>();
            foreach (var j in joins)
                if (!forced.Any(f => f.Key == j.Item1 || f.Value == j.Item2)) forced.Add(new KeyValuePair<int, int>(j.Item1, j.Item2));
            // The rest pair by size, largest first, keeping the original drawing order within each path.
            Func<List<MSub>, Func<int, bool>, List<int>> order = (v, taken) =>
                Enumerable.Range(0, v.Count).Where(i => !taken(i)).OrderByDescending(i => Math.Abs(Area(v[i])), Comparer<float>.Create(TotalCmp)).ToList();
            List<int> oa = order(sa, i => forced.Any(f => f.Key == i));
            List<int> ob = order(sb, j => forced.Any(f => f.Value == j));
            int n = Math.Max(oa.Count, ob.Count);
            List<KeyValuePair<int, int>> rows = forced.ToList();
            for (int r = 0; r < n; r++) rows.Add(new KeyValuePair<int, int>(r < oa.Count ? oa[r] : -1, r < ob.Count ? ob[r] : -1));
            List<MSub> pa = new List<MSub>(), pb = new List<MSub>();
            List<List<KeyValuePair<Vec2, Vec2>>> pairHints = new List<List<KeyValuePair<Vec2, Vec2>>>();
            foreach (KeyValuePair<int, int> row in rows)
            {
                int ia = row.Key, ib = row.Value;
                MSub x = ia >= 0 && ia < sa.Count ? sa[ia].Clone() : null;
                MSub y = ib >= 0 && ib < sb.Count ? sb[ib].Clone() : null;
                // Grow from (or shrink to) a point at the centre of the partner.
                if (x != null && y == null) y = PointLike(Centre(x), x);
                else if (x == null && y != null) x = PointLike(Centre(y), y);
                else if (x == null) continue;
                pairHints.Add(joins.Where(h => h.Item1 == ia && h.Item2 == ib).Select(h => new KeyValuePair<Vec2, Vec2>(h.Item3, h.Item4)).ToList());
                pa.Add(x);
                pb.Add(y);
            }
            sa = new List<MSub>();
            sb = new List<MSub>();
            for (int k = 0; k < pa.Count; k++)
            {
                MSub x = pa[k], y = pb[k];
                // An open and a closed subpath blend as two open ones.
                if (x.Closed != y.Closed)
                {
                    x.Closed = false;
                    y.Closed = false;
                }
                if (x.Closed && Area(x) * Area(y) < 0f) y = Reverse(y);
                MSub hx, hy;
                if (pairHints[k].Count > 0 && HintedPair(x, y, pairHints[k], out hx, out hy))
                {
                    sa.Add(hx);
                    sb.Add(hy);
                    continue;
                }
                int m = Math.Max(x.Segs.Count, y.Segs.Count);
                if (m > MaxSegs) return false; // too detailed to morph; the tween holds the first shape
                Subdivide(x, m);
                Subdivide(y, m);
                if (x.Segs.Count != y.Segs.Count) return false; // past MAX_SEGS
                if (x.Closed) y = Align(x, y);
                sa.Add(x);
                sb.Add(y);
            }
            px = ToPath(sa);
            py = ToPath(sb);
            return true;
        }

        // Joins open subpaths that meet end to end (within `tol`) into longer runs, reversing pieces
        // as needed, and closes the runs that come back to their start. The separate stroke runs of
        // a raw shape's outline then morph as one outline, the way its fill does.
        //
        // The work is bounded: each lookup visits at most [`CHAIN_SCAN`] runs per nearby grid cell, so
        // the cost grows linearly with the number of runs however they are spread. In a cell crowded
        // beyond that, a join may be missed (the runs stay separate, which is still a valid outline).
        internal static Path Chain(Path p, float tol)
        {
            long steps;
            return ChainCounted(p, tol, out steps);
        }

        // Runs examined per grid cell by one [`chain`] lookup.
        const int ChainScan = 16;

        static Vec2 SubEnd(MSub s) { return s.Segs.Count > 0 ? s.Segs[s.Segs.Count - 1][2] : s.Start; }

        struct Cell : IEquatable<Cell>
        {
            public long X, Y;
            public Cell(long x, long y) { X = x; Y = y; }
            public bool Equals(Cell o) { return X == o.X && Y == o.Y; }
            public override bool Equals(object o) { return o is Cell && Equals((Cell)o); }
            public override int GetHashCode() { return (X * 73856093L ^ Y * 19349663L).GetHashCode(); }
        }

        static Cell KeyOf(Vec2 v, float cell) { return new Cell(Rs.ToLong(Rs.Floor(v.X / cell)), Rs.ToLong(Rs.Floor(v.Y / cell))); }

        static long SatAdd(long a, long b)
        {
            long r = a + b;
            if (b > 0 && r < a) return long.MaxValue;
            if (b < 0 && r > a) return long.MinValue;
            return r;
        }

        // The last remaining run with an end within `tol` of `at`, scanning at most [`CHAIN_SCAN`]
        // entries per cell (taken runs at the back of a list are dropped as they are met). `steps`
        // counts the entries looked at.
        static int ChainFind(Dictionary<Cell, List<int>> grid, List<MSub> slots, Vec2 at, float tol, float cell, ref long steps)
        {
            Cell k0 = KeyOf(at, cell);
            int best = -1;
            for (long dx = -1; dx <= 1; dx++)
            {
                for (long dy = -1; dy <= 1; dy++)
                {
                    List<int> list;
                    if (!grid.TryGetValue(new Cell(SatAdd(k0.X, dx), SatAdd(k0.Y, dy)), out list)) continue;
                    int seen = 0;
                    int k = list.Count;
                    while (k > 0 && seen < ChainScan)
                    {
                        k--;
                        steps++;
                        seen++;
                        if (k >= list.Count) break;
                        int i = list[k];
                        MSub s = i < slots.Count ? slots[i] : null;
                        if (s == null)
                        {
                            if (k + 1 == list.Count) list.RemoveAt(list.Count - 1);
                            continue;
                        }
                        if (best >= 0 && best >= i) break;
                        if (s.Start.Distance(at) <= tol || SubEnd(s).Distance(at) <= tol)
                        {
                            best = i;
                            break;
                        }
                    }
                }
            }
            return best;
        }

        // Whether exactly two run ends of `ends` lie within `tol` of `at`: a plain corner, where the
        // line can only go on one way. Where three or more meet (a crossing, a spur), which run
        // continues the line is a guess, so [`chain`] joins nothing there. A cell crowded beyond
        // [`CHAIN_SCAN`] ends counts as a junction.
        static bool PlainCorner(Dictionary<Cell, List<Vec2>> ends, Vec2 at, float tol, float cell, ref long steps)
        {
            Cell k0 = KeyOf(at, cell);
            int n = 0;
            for (long dx = -1; dx <= 1; dx++)
            {
                for (long dy = -1; dy <= 1; dy++)
                {
                    List<Vec2> list;
                    if (!ends.TryGetValue(new Cell(SatAdd(k0.X, dx), SatAdd(k0.Y, dy)), out list)) continue;
                    if (list.Count > ChainScan) return false;
                    steps += list.Count;
                    n += list.Count(e => e.Distance(at) <= tol);
                }
            }
            return n == 2;
        }

        static MSub TakeSlot(List<MSub> slots, int j)
        {
            if (j < 0 || j >= slots.Count) return null;
            MSub s = slots[j];
            slots[j] = null;
            return s;
        }

        // [`chain`], and the work it took: endpoint lookup steps plus segments moved.
        internal static Path ChainCounted(Path p, float tol, out long stepsOut)
        {
            List<MSub> all = Subpaths(p);
            List<MSub> output = all.Where(s => s.Closed).ToList();
            List<MSub> open = all.Where(s => !s.Closed).ToList();
            open.Reverse(); // popped in drawing order
            // Endpoints are looked up through a hashed grid of cell size `tol`.
            float cell = Rs.IsFinite(tol) && tol > 0f ? tol : 1f;
            Dictionary<Cell, List<int>> grid = new Dictionary<Cell, List<int>>();
            Dictionary<Cell, List<Vec2>> ends = new Dictionary<Cell, List<Vec2>>();
            for (int i = 0; i < open.Count; i++)
            {
                MSub s = open[i];
                Cell a = KeyOf(s.Start, cell), b = KeyOf(SubEnd(s), cell);
                List<int> gl;
                if (!grid.TryGetValue(a, out gl)) grid[a] = gl = new List<int>();
                gl.Add(i);
                if (!b.Equals(a))
                {
                    if (!grid.TryGetValue(b, out gl)) grid[b] = gl = new List<int>();
                    gl.Add(i);
                }
                List<Vec2> el;
                if (!ends.TryGetValue(a, out el)) ends[a] = el = new List<Vec2>();
                el.Add(s.Start);
                if (!ends.TryGetValue(b, out el)) ends[b] = el = new List<Vec2>();
                el.Add(SubEnd(s));
            }
            List<MSub> slots = open;
            long steps = 0;
            while (true)
            {
                MSub cur = null;
                for (int i = slots.Count - 1; i >= 0; i--) if (slots[i] != null) { cur = slots[i]; slots[i] = null; break; }
                if (cur == null) break;
                while (slots.Count > 0 && slots[slots.Count - 1] == null)
                {
                    slots.RemoveAt(slots.Count - 1);
                    steps++;
                }
                // The run grows at both ends in a deque, so a prepended piece costs its own length
                // and never moves the segments already gathered. Here: the front part kept reversed.
                List<Vec2[]> front = new List<Vec2[]>(), back = cur.Segs;
                cur.Segs = new List<Vec2[]>();
                steps += back.Count;
                while (true)
                {
                    int count = front.Count + back.Count;
                    Vec2 tail = back.Count > 0 ? back[back.Count - 1][2] : front.Count > 0 ? front[0][2] : cur.Start;
                    // Back at its start: the outline is closed, whatever else touches it there.
                    if (count > 1 && tail.Distance(cur.Start) <= tol) break;
                    if (PlainCorner(ends, tail, tol, cell, ref steps))
                    {
                        MSub next = TakeSlot(slots, ChainFind(grid, slots, tail, tol, cell, ref steps));
                        if (next != null)
                        {
                            if (!(next.Start.Distance(tail) <= tol)) next = Reverse(next);
                            steps += next.Segs.Count;
                            back.AddRange(next.Segs);
                            continue;
                        }
                    }
                    if (PlainCorner(ends, cur.Start, tol, cell, ref steps))
                    {
                        MSub prev = TakeSlot(slots, ChainFind(grid, slots, cur.Start, tol, cell, ref steps));
                        if (prev != null)
                        {
                            if (!(SubEnd(prev).Distance(cur.Start) <= tol)) prev = Reverse(prev);
                            steps += prev.Segs.Count;
                            for (int i = prev.Segs.Count - 1; i >= 0; i--) front.Add(prev.Segs[i]);
                            cur.Start = prev.Start;
                            continue;
                        }
                    }
                    break;
                }
                front.Reverse();
                front.AddRange(back);
                cur.Segs = front;
                steps += cur.Segs.Count;
                if (cur.Segs.Count > 1 && SubEnd(cur).Distance(cur.Start) <= tol)
                {
                    cur.Segs[cur.Segs.Count - 1][2] = cur.Start;
                    cur.Closed = true;
                }
                output.Add(cur);
            }
            stepsOut = steps;
            return ToPath(output);
        }

        // The shape `t` of the way from `a` to `b` (0 = `a`, 1 = `b`), for any two paths.
        //
        // Always goes through [`compatible`]: two paths with the same commands can still start at
        // different corners or wind the other way, and blending them point by point would twist.
        internal static Path Shape(Path a, Path b, float t)
        {
            return ShapeHinted(a, b, new KeyValuePair<Vec2, Vec2>[0], t);
        }

        // [`morph`] steered by shape hints (see [`compatible_hinted`]).
        internal static Path ShapeHinted(Path a, Path b, IList<KeyValuePair<Vec2, Vec2>> hints, float t)
        {
            Path x, y;
            if (!CompatibleHinted(a, b, hints, out x, out y)) return null;
            if (t <= 0f) return x;
            if (t >= 1f) return y;
            return x.Lerp(y, t);
        }
    }
}
