// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/walk.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Walking along a path by distance: what a motion guide needs. A flattened polyline with its
    // cumulative arc lengths answers "the nearest point to p" and "the point s along the path".
    // [`CurveWalk`] does the same on the Bezier curve itself, with exact points and tangents, for
    // motion paths (ADR 0030): an object oriented to the path turns smoothly instead of in steps.

    internal static partial class Geo
    {
        // Most segments a [`CurveWalk`] measures (the rest of a longer path is ignored).
        internal const int MaxWalkSegments = 10000;

        // A cubic segment's point at `t`.
        internal static Vec2 CubicPoint(Vec2[] c, float t)
        {
            float u = 1f - t;
            return c[0] * (u * u * u) + c[1] * (3f * u * u * t) + c[2] * (3f * u * t * t) + c[3] * (t * t * t);
        }

        // A cubic segment's derivative at `t`.
        internal static Vec2 CubicDeriv(Vec2[] c, float t)
        {
            float u = 1f - t;
            return (c[1] - c[0]) * (3f * u * u) + (c[2] - c[1]) * (6f * u * t) + (c[3] - c[2]) * (3f * t * t);
        }

        // Rust's `partition_point`: the first index where `pred` is false, for a list where it is true then false.
        internal static int PartitionPoint<V>(IList<V> list, Func<V, bool> pred)
        {
            int lo = 0, hi = list.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (pred(list[mid])) lo = mid + 1; else hi = mid;
            }
            return lo;
        }
    }

    // The first subpath of a Bezier path measured by arc length. Every segment is held as a
    // cubic (lines and quadratics are raised exactly), sampled densely; between samples the curve
    // parameter is interpolated, so points and tangents come from the curve itself.
    internal sealed class CurveWalk
    {
        // One measured point of a [`CurveWalk`].
        struct Sample
        {
            // Distance from the start.
            public float S;
            public int Seg;
            public float T;
            public Vec2 P;
        }

        // Each segment's control points, with the path command it came from.
        readonly List<int> segCmd = new List<int>();
        readonly List<Vec2[]> segs = new List<Vec2[]>();
        readonly List<Sample> samples = new List<Sample>();

        CurveWalk() { }

        // `None` for a path without a segment of some length, or with non-finite points. A `Close`
        // that draws an edge back to the start walks that edge too.
        public static CurveWalk New(Path path)
        {
            CurveWalk w = new CurveWalk();
            Vec2 cur = Vec2.Zero, start = Vec2.Zero;
            bool begun = false;
            for (int i = 0; i < path.Cmds.Count; i++)
            {
                if (w.segs.Count >= Geo.MaxWalkSegments) break;
                PathCmd c = path.Cmds[i];
                Vec2[] seg;
                bool stop = false;
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        if (!begun || w.segs.Count == 0) { cur = c.P; start = c.P; begun = true; continue; }
                        seg = null; stop = true;
                        break;
                    case PathKind.LineTo: seg = new[] { cur, cur.Lerp(c.P, 1f / 3f), cur.Lerp(c.P, 2f / 3f), c.P }; break;
                    case PathKind.QuadTo: seg = new[] { cur, cur + (c.A - cur) * (2f / 3f), c.P + (c.A - c.P) * (2f / 3f), c.P }; break;
                    case PathKind.CubicTo: seg = new[] { cur, c.A, c.B, c.P }; break;
                    default:
                        if (cur.Distance(start) > 1e-6f) { w.segCmd.Add(i); w.segs.Add(new[] { cur, cur.Lerp(start, 1f / 3f), cur.Lerp(start, 2f / 3f), start }); }
                        seg = null; stop = true;
                        break;
                }
                if (stop) break;
                foreach (Vec2 p in seg) if (!p.IsFinite()) return null;
                cur = seg[3];
                w.segCmd.Add(i);
                w.segs.Add(seg);
            }
            if (w.segs.Count == 0) return null;
            w.samples.Add(new Sample { S = 0f, Seg = 0, T = 0f, P = w.segs[0][0] });
            float d = 0f;
            for (int k = 0; k < w.segs.Count; k++)
            {
                Vec2[] c = w.segs[k];
                // About one sample per two units of the control polygon: dense enough that the
                // chord and the arc agree to well under a thousandth.
                float poly = c[0].Distance(c[1]) + c[1].Distance(c[2]) + c[2].Distance(c[3]);
                uint n = Rs.ToUInt(Rs.Clamp(Rs.Ceil(poly / 2f), 8f, 256f));
                Vec2 prev = c[0];
                for (uint j = 1; j <= n; j++)
                {
                    float t = (float)j / n;
                    Vec2 p = Geo.CubicPoint(c, t);
                    d += prev.Distance(p);
                    prev = p;
                    w.samples.Add(new Sample { S = d, Seg = k, T = t, P = p });
                }
            }
            return Rs.IsFinite(d) && d > 1e-3f ? w : null;
        }

        public float Length() { return samples.Count == 0 ? 0f : samples[samples.Count - 1].S; }

        // The segment (index into the walk's segments) and curve parameter at distance `s`
        // (clamped to the path).
        void Find(float s, out int seg, out float param)
        {
            s = Rs.IsFinite(s) ? Rs.Clamp(s, 0f, Length()) : 0f;
            float target = s;
            int j = Geo.PartitionPoint(samples, x => x.S < target);
            int hi = Math.Max(Math.Max(samples.Count - 1, 0), 1);
            if (j < 1) j = 1;
            if (j > hi) j = hi;
            if (j >= samples.Count) { seg = 0; param = 0f; return; }
            Sample a = samples[j - 1], b = samples[j];
            // A sample ending one segment starts the next at t = 0.
            float ta = a.Seg == b.Seg ? a.T : 0f;
            float f = b.S > a.S ? (s - a.S) / (b.S - a.S) : 1f;
            seg = b.Seg;
            param = ta + (b.T - ta) * f;
        }

        // The distance along the path to the anchor that ends path command `cmd`, or 0 for the
        // start (a command before the first segment). `None` when `cmd` ends no segment the walk
        // measured.
        public float? AnchorDistance(int cmd)
        {
            if (segCmd.Count > 0 && cmd < segCmd[0]) return 0f;
            int k = segCmd.BinarySearch(cmd);
            if (k < 0) return null;
            // Segment k's samples end with its anchor (t = 1).
            int j = Geo.PartitionPoint(samples, x => x.Seg <= k);
            if (j < 1) return null;
            return samples[j - 1].S;
        }

        // The path command and curve parameter at distance `s`: where to split or bend the path.
        public void Locate(float s, out int cmd, out float t)
        {
            int k;
            Find(s, out k, out t);
            cmd = k < segCmd.Count ? segCmd[k] : 0;
        }

        // The point `s` along the path.
        public Vec2 At(float s)
        {
            int k; float t;
            Find(s, out k, out t);
            return k < segs.Count ? Geo.CubicPoint(segs[k], t) : Vec2.Zero;
        }

        // The direction of travel at `s` (unit length). Where a handle sits on its anchor the
        // derivative vanishes; the direction is then taken from the curve on either side.
        public Vec2 Tangent(float s)
        {
            int k; float t;
            Find(s, out k, out t);
            if (k >= segs.Count) return new Vec2(1f, 0f);
            Vec2[] c = segs[k];
            Vec2 d = Geo.CubicDeriv(c, t);
            if (d.Length() > 1e-4f) return d.Normalized();
            d = Geo.CubicPoint(c, Rs.Min(t + 1e-3f, 1f)) - Geo.CubicPoint(c, Rs.Max(t - 1e-3f, 0f));
            if (d.Length() > 1e-6f) return d.Normalized();
            d = c[3] - c[0];
            return d.Length() > 1e-6f ? d.Normalized() : new Vec2(1f, 0f);
        }

        // The distance along the path of the point nearest to `p`.
        public float Project(Vec2 p)
        {
            float bestD = float.PositiveInfinity, bestS = 0f;
            for (int i = 0; i + 1 < samples.Count; i++)
            {
                Sample a = samples[i], b = samples[i + 1];
                Vec2 ab = b.P - a.P;
                float len2 = ab.Dot(ab);
                float t = len2 > 0f ? Rs.Clamp((p - a.P).Dot(ab) / len2, 0f, 1f) : 0f;
                float d = (a.P + ab * t).Distance(p);
                if (d < bestD) { bestD = d; bestS = a.S + (b.S - a.S) * t; }
            }
            return bestS;
        }

        // The path from distance `s` to the end, as a move and cubics (`None` when less than a
        // thousandth of a unit is left).
        public Path Tail(float s)
        {
            if (Length() - Rs.Max(s, 0f) <= 1e-3f) return null;
            int k; float t;
            Find(s, out k, out t);
            if (k >= segs.Count) return null;
            Vec2[] c = segs[k];
            // de Casteljau: the second half of segment k from t.
            Vec2 a = c[0].Lerp(c[1], t), b = c[1].Lerp(c[2], t), c3 = c[2].Lerp(c[3], t);
            Vec2 d = a.Lerp(b, t), e = b.Lerp(c3, t);
            Vec2 m = d.Lerp(e, t);
            List<PathCmd> cmds = new List<PathCmd> { PathCmd.MoveTo(m), PathCmd.CubicTo(e, c3, c[3]) };
            for (int i = k + 1; i < segs.Count; i++) cmds.Add(PathCmd.CubicTo(segs[i][1], segs[i][2], segs[i][3]));
            return new Path(cmds);
        }
    }

    // A polyline measured by arc length.
    internal sealed class PathWalk
    {
        readonly List<Vec2> pts;
        // `cum[i]` is the distance from the start to `pts[i]`.
        readonly List<float> cum;

        PathWalk(List<Vec2> pts, List<float> cum) { this.pts = pts; this.cum = cum; }

        // `None` for fewer than two distinct points or non-finite input.
        public static PathWalk New(IList<Vec2> points)
        {
            List<Vec2> pts = new List<Vec2>(points.Count);
            foreach (Vec2 p in points)
            {
                if (!p.IsFinite()) return null;
                if (pts.Count == 0 || pts[pts.Count - 1].Distance(p) > 1e-6f) pts.Add(p);
            }
            if (pts.Count < 2) return null;
            List<float> cum = new List<float>(pts.Count);
            float d = 0f;
            cum.Add(0f);
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                d += pts[i].Distance(pts[i + 1]);
                cum.Add(d);
            }
            return Rs.IsFinite(d) ? new PathWalk(pts, cum) : null;
        }

        public float Length() { return cum.Count == 0 ? 0f : cum[cum.Count - 1]; }

        // The distance along the path of the point nearest to `p`.
        public float Project(Vec2 p)
        {
            float bestD = float.PositiveInfinity, bestS = 0f;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1];
                Vec2 ab = b - a;
                float len2 = ab.Dot(ab);
                float t = len2 > 0f ? Rs.Clamp((p - a).Dot(ab) / len2, 0f, 1f) : 0f;
                Vec2 q = a + ab * t;
                float d = q.Distance(p);
                if (d < bestD) { bestD = d; bestS = cum[i] + Rs.Sqrt(len2) * t; }
            }
            return bestS;
        }

        // The segment containing distance `s` (clamped to the path) and how far into it.
        void Locate(float s, out int seg, out float t)
        {
            s = Rs.IsFinite(s) ? Rs.Clamp(s, 0f, Length()) : 0f;
            float target = s;
            int i = Math.Min(Math.Max(Geo.PartitionPoint(cum, c => c <= target) - 1, 0), pts.Count - 2);
            float c0 = i < cum.Count ? cum[i] : 0f, c1 = i + 1 < cum.Count ? cum[i + 1] : 0f;
            seg = i;
            t = c1 > c0 ? (s - c0) / (c1 - c0) : 0f;
        }

        // The point `s` along the path.
        public Vec2 At(float s)
        {
            int i; float t;
            Locate(s, out i, out t);
            if (i + 1 < pts.Count) return pts[i].Lerp(pts[i + 1], t);
            return pts.Count > 0 ? pts[0] : new Vec2(0f, 0f);
        }

        // The direction of travel at `s` (unit length).
        public Vec2 Tangent(float s)
        {
            int i; float t;
            Locate(s, out i, out t);
            return i + 1 < pts.Count ? (pts[i + 1] - pts[i]).Normalized() : new Vec2(1f, 0f);
        }
    }
}
