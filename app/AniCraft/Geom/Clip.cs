// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/clip.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Exact clipping of filled paths by a convex polygon.
    //
    // Sutherland and Hodgman's re-entrant polygon clipping (CACM 17(1), 1974), extended to Bezier
    // segments: each subpath is clipped against the polygon one edge's half-plane at a time. A
    // segment is split where it crosses the edge's line (its signed distance from the line is a
    // polynomial in `t` of the segment's degree, whose roots are bracketed between its critical
    // points and bisected), the pieces inside are kept as exact sub-curves (de Casteljau), and the
    // pieces outside become the straight run along the line between where they leave and come
    // back. For every point strictly inside the polygon the result winds as often as the original,
    // so the filled area is exactly the intersection, with either fill rule. Meant for fills: the
    // runs along the polygon are new edges, so a stroke of the result would differ.
    internal static class Clip
    {
        // The corners of `path` when it is one convex polygon of straight edges (three or more
        // corners that are not all on a line), in the path's order; `None` otherwise.
        internal static List<Vec2> ConvexPolygon(Path path)
        {
            List<Vec2> raw = new List<Vec2>();
            bool closed = false;
            for (int i = 0; i < path.Cmds.Count; i++)
            {
                PathCmd c = path.Cmds[i];
                if (c.Kind == PathKind.MoveTo && i == 0) raw.Add(c.P);
                else if (c.Kind == PathKind.LineTo && !closed && i > 0) raw.Add(c.P);
                else if (c.Kind == PathKind.Close && i > 0) closed = true;
                else return null;
            }
            if (!raw.TrueForAll(p => p.IsFinite())) return null;
            List<Vec2> pts = new List<Vec2>(raw.Count);
            foreach (Vec2 p in raw) if (pts.Count == 0 || !(p.Distance(pts[pts.Count - 1]) <= 1e-6f)) pts.Add(p);
            while (pts.Count > 1 && pts[0].Distance(pts[pts.Count - 1]) <= 1e-6f) pts.RemoveAt(pts.Count - 1);
            // Drop corners on a straight run, then check that every turn goes the same way and the
            // turns add up to one full turn (a pentagram turns one way too, twice around).
            float scale = 0f;
            foreach (Vec2 p in pts) scale = Rs.Max(Rs.Max(scale, Math.Abs(p.X)), Math.Abs(p.Y));
            scale = Rs.Max(scale, 1f);
            int k = 0;
            while (pts.Count >= 3 && k < pts.Count)
            {
                int m = pts.Count;
                Vec2 a = pts[(k + m - 1) % m], b = pts[k], c = pts[(k + 1) % m];
                if (Math.Abs((b - a).Cross(c - b)) <= 1e-7f * scale * scale) pts.RemoveAt(k);
                else k++;
            }
            int n = pts.Count;
            if (n < 3) return null;
            float sign = 0f, turning = 0f;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = pts[i], b = pts[(i + 1) % n], c = pts[(i + 2) % n];
                Vec2 u = b - a, v = c - b;
                float cr = u.Cross(v);
                if (sign == 0f) sign = Rs.Signum(cr);
                else if (Rs.Signum(cr) != sign) return null;
                turning += Rs.Atan2(cr, u.Dot(v));
            }
            return Math.Abs(Math.Abs(turning) - Rs.Tau) < 1e-2f ? pts : null;
        }

        enum SegKind { Line, Quad, Cubic }

        struct Seg
        {
            public SegKind Kind;
            public Vec2 A, B, P;
            public static Seg Line(Vec2 p) { return new Seg { Kind = SegKind.Line, P = p }; }
            public static Seg Quad(Vec2 a, Vec2 p) { return new Seg { Kind = SegKind.Quad, A = a, P = p }; }
            public static Seg Cubic(Vec2 a, Vec2 b, Vec2 p) { return new Seg { Kind = SegKind.Cubic, A = a, B = b, P = p }; }
        }

        sealed class Contour
        {
            public Vec2 Start;
            public List<Seg> Segs = new List<Seg>();
        }

        static void Finish(Contour c, List<Contour> output)
        {
            if (c == null || c.Segs.Count == 0) return;
            if (c.Segs[c.Segs.Count - 1].P != c.Start) c.Segs.Add(Seg.Line(c.Start));
            output.Add(c);
        }

        // The subpaths of `path`, each closed (as a fill closes it).
        static List<Contour> Contours(Path path)
        {
            List<Contour> output = new List<Contour>();
            Contour cur = null;
            Vec2 last = Vec2.Zero;
            foreach (PathCmd cmd in path.Cmds)
            {
                Seg seg;
                switch (cmd.Kind)
                {
                    case PathKind.MoveTo:
                        Finish(cur, output);
                        cur = new Contour { Start = cmd.P };
                        last = cmd.P;
                        continue;
                    case PathKind.Close:
                        if (cur != null) last = cur.Start;
                        Finish(cur, output);
                        cur = null;
                        continue;
                    case PathKind.LineTo: seg = Seg.Line(cmd.P); break;
                    case PathKind.QuadTo: seg = Seg.Quad(cmd.A, cmd.P); break;
                    default: seg = Seg.Cubic(cmd.A, cmd.B, cmd.P); break;
                }
                if (cur == null) cur = new Contour { Start = last };
                cur.Segs.Add(seg);
                last = seg.P;
            }
            Finish(cur, output);
            return output;
        }

        // A Bernstein polynomial's value at `t` (de Casteljau on its coefficients).
        static float Bernstein(float[] c, float t)
        {
            float[] v = new float[4];
            int n = Math.Min(c.Length, 4);
            Array.Copy(c, v, n);
            for (int k = n - 1; k >= 1; k--)
                for (int i = 0; i < k; i++) v[i] = v[i] + (v[i + 1] - v[i]) * t;
            return v[0];
        }

        // Where a Bernstein polynomial of degree 1 to 3 changes sign in (0, 1), sorted. Its critical
        // points split [0, 1] into monotone stretches, and each stretch whose ends differ in sign holds
        // one root, found by bisection.
        static List<float> SignChanges(float[] c)
        {
            List<float> breaks = new List<float>(4);
            if (c.Length == 4)
            {
                // The derivative's Bernstein coefficients, as a power-basis quadratic.
                float e0 = c[1] - c[0], e1 = c[2] - c[1], e2 = c[3] - c[2];
                float a = e0 - 2f * e1 + e2, b = 2f * (e1 - e0), k = e0;
                if (Math.Abs(a) > 1e-12f)
                {
                    float disc = b * b - 4f * a * k;
                    if (disc >= 0f)
                    {
                        float q = -0.5f * (b + Rs.Signum(b) * Rs.Sqrt(disc));
                        breaks.Add(q / a);
                        if (q != 0f) breaks.Add(k / q);
                    }
                }
                else if (Math.Abs(b) > 1e-12f) breaks.Add(-k / b);
            }
            else if (c.Length == 3)
            {
                float e0 = c[1] - c[0], e1 = c[2] - c[1];
                if (Math.Abs(e0 - e1) > 1e-12f) breaks.Add(e0 / (e0 - e1));
            }
            breaks.RemoveAll(t => !(Rs.IsFinite(t) && t > 0f && t < 1f));
            breaks.Add(0f);
            breaks.Add(1f);
            breaks.Sort();
            List<float> roots = new List<float>();
            for (int w = 0; w + 1 < breaks.Count; w++)
            {
                float lo = breaks[w], hi = breaks[w + 1];
                float flo = Bernstein(c, lo), fhi = Bernstein(c, hi);
                if (flo == 0f && lo > 0f) roots.Add(lo);
                if (flo * fhi >= 0f) continue;
                for (int i = 0; i < 48; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    if ((Bernstein(c, mid) < 0f) == (flo < 0f)) lo = mid; else hi = mid;
                }
                roots.Add(0.5f * (lo + hi));
            }
            List<float> kept = new List<float>(roots.Count);
            foreach (float r in roots) if (kept.Count == 0 || !(Math.Abs(r - kept[kept.Count - 1]) < 1e-7f)) kept.Add(r);
            return kept;
        }

        static void SplitQuad(Vec2[] p, float t, out Vec2[] left, out Vec2[] right)
        {
            Vec2 a = p[0].Lerp(p[1], t), b = p[1].Lerp(p[2], t);
            Vec2 m = a.Lerp(b, t);
            left = new[] { p[0], a, m };
            right = new[] { m, b, p[2] };
        }

        static void SplitCubic(Vec2[] p, float t, out Vec2[] left, out Vec2[] right)
        {
            Vec2 a = p[0].Lerp(p[1], t), b = p[1].Lerp(p[2], t), c = p[2].Lerp(p[3], t);
            Vec2 d = a.Lerp(b, t), e = b.Lerp(c, t);
            Vec2 m = d.Lerp(e, t);
            left = new[] { p[0], a, d, m };
            right = new[] { m, e, c, p[3] };
        }

        // The piece of a segment (starting at `p0`) between `t0` and `t1`, without its start point.
        static Seg Piece(Vec2 p0, Seg seg, float t0, float t1)
        {
            // Split at t1, then the first part at t0 / t1.
            float u = t1 > 0f ? Rs.Clamp(t0 / t1, 0f, 1f) : 0f;
            Vec2[] left, right, r, unused;
            switch (seg.Kind)
            {
                case SegKind.Line: return Seg.Line(p0.Lerp(seg.P, t1));
                case SegKind.Quad:
                    SplitQuad(new[] { p0, seg.A, seg.P }, t1, out left, out right);
                    SplitQuad(left, u, out unused, out r);
                    return Seg.Quad(r[1], r[2]);
                default:
                    SplitCubic(new[] { p0, seg.A, seg.B, seg.P }, t1, out left, out right);
                    SplitCubic(left, u, out unused, out r);
                    return Seg.Cubic(r[1], r[2], r[3]);
            }
        }

        static Vec2 PointAt(Vec2 p0, Seg seg, float t)
        {
            Vec2[] left, right;
            switch (seg.Kind)
            {
                case SegKind.Line: return p0.Lerp(seg.P, t);
                case SegKind.Quad: SplitQuad(new[] { p0, seg.A, seg.P }, t, out left, out right); return left[2];
                default: SplitCubic(new[] { p0, seg.A, seg.B, seg.P }, t, out left, out right); return left[3];
            }
        }

        // `c` clipped to the half-plane where `dist >= 0`, with points outside projected onto its line.
        static Contour ClipHalf(Contour c, Func<Vec2, float> dist, Func<Vec2, Vec2> proj)
        {
            Contour output = new Contour { Start = dist(c.Start) >= 0f ? c.Start : proj(c.Start) };
            Vec2 p0 = c.Start;
            foreach (Seg seg in c.Segs)
            {
                float[] ds;
                switch (seg.Kind)
                {
                    case SegKind.Line: ds = new[] { dist(p0), dist(seg.P) }; break;
                    case SegKind.Quad: ds = new[] { dist(p0), dist(seg.A), dist(seg.P) }; break;
                    default: ds = new[] { dist(p0), dist(seg.A), dist(seg.B), dist(seg.P) }; break;
                }
                if (Array.TrueForAll(ds, d => d >= 0f)) output.Segs.Add(seg);
                else if (Array.TrueForAll(ds, d => d <= 0f)) output.Segs.Add(Seg.Line(proj(seg.P)));
                else
                {
                    List<float> ts = new List<float> { 0f };
                    ts.AddRange(SignChanges(ds));
                    ts.Add(1f);
                    for (int w = 0; w + 1 < ts.Count; w++)
                    {
                        float t0 = ts[w], t1 = ts[w + 1];
                        if (t1 - t0 <= 1e-9f) continue;
                        if (Bernstein(ds, 0.5f * (t0 + t1)) >= 0f) output.Segs.Add(Piece(p0, seg, t0, t1));
                        else output.Segs.Add(Seg.Line(proj(PointAt(p0, seg, t1))));
                    }
                }
                p0 = seg.P;
            }
            return output;
        }

        // The filled area of `path` inside the convex `polygon` (any orientation), exactly: curves
        // stay curves. Every subpath of the result is closed. An empty or degenerate polygon gives an
        // empty path.
        internal static Path ClipConvex(Path path, IList<Vec2> polygon)
        {
            int n = polygon.Count;
            float area2 = 0f;
            for (int i = 0; i < n; i++) area2 += polygon[i].Cross(polygon[(i + 1) % n]);
            if (n < 3 || !Rs.IsFinite(area2) || Math.Abs(area2) <= 1e-12f) return new Path();
            float s = Rs.Signum(area2);
            List<Contour> cs = Contours(path);
            for (int i = 0; i < n; i++)
            {
                Vec2 a = polygon[i], b = polygon[(i + 1) % n];
                Vec2 e = b - a;
                float len = e.Length();
                if (len <= 1e-9f) continue;
                Vec2 dir = e * (1f / len);
                // Signed distance, positive inside; projection onto the edge's line.
                Func<Vec2, float> dist = p => s * dir.Cross(p - a);
                Func<Vec2, Vec2> proj = p => a + dir * dir.Dot(p - a);
                cs = cs.ConvertAll(c => ClipHalf(c, dist, proj));
            }
            Path output = new Path();
            foreach (Contour c in cs)
            {
                // A contour left lying along the polygon's edges encloses nothing.
                if (c.Segs.TrueForAll(x => x.Kind == SegKind.Line))
                {
                    List<Vec2> pts = new List<Vec2> { c.Start };
                    foreach (Seg x in c.Segs) pts.Add(x.P);
                    int m = pts.Count;
                    float area = 0f;
                    for (int i = 0; i < m; i++) area += pts[i].Cross(pts[(i + 1) % m]);
                    area *= 0.5f;
                    Rect r = Rect.Empty;
                    foreach (Vec2 p in pts) r.Include(p);
                    if (Math.Abs(area) <= 1e-6f * Rs.Max(r.Width() * r.Height(), 1e-12f)) continue;
                }
                output.Cmds.Add(PathCmd.MoveTo(c.Start));
                foreach (Seg x in c.Segs)
                {
                    if (x.Kind == SegKind.Line) output.Cmds.Add(PathCmd.LineTo(x.P));
                    else if (x.Kind == SegKind.Quad) output.Cmds.Add(PathCmd.QuadTo(x.A, x.P));
                    else output.Cmds.Add(PathCmd.CubicTo(x.A, x.B, x.P));
                }
                output.Cmds.Add(PathCmd.Close);
            }
            return output;
        }
    }
}
