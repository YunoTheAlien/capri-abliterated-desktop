// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/slice.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // 9-slice scaling (ADR 0055): a box cut by four guides into corners, edges and a centre, scaled
    // so the corners keep their size, the edges stretch one way and the centre both ways.
    //
    // The map is separable: each axis is three linear pieces ([`Axis`]). Within one of the nine
    // cells it is affine, so a Bezier piece that stays in one cell maps exactly by mapping its
    // control points. [`slice_path`] cuts every segment where it crosses a guide (de Casteljau at the
    // exact crossing parameters) and maps each piece with its cell's affine; at a guide both cells
    // agree, so the result stays connected.

    // One axis of a 9-slice map: the source stops `[lo, a, b, hi]` (the box's edges and the two
    // guides) and where they land.
    internal struct Axis
    {
        float[] from, to;

        // The axis of a box `lo..hi` with guides at `a` and `b`, scaled by `k` (at least 0) about the
        // origin: the box lands where plain scaling puts it (`k*lo..k*hi`), the parts outside the
        // guides keep their size and the centre takes the rest. When the rest would be negative the
        // two outer parts share what there is, in proportion, and the centre closes.
        //
        // Guides outside the box are clamped into it (and `b` to at least `a`). `None` for an empty
        // box, a negative scale or anything not finite.
        internal static Axis? New(float lo, float a, float b, float hi, float k)
        {
            if (!(Rs.IsFinite(lo) && Rs.IsFinite(a) && Rs.IsFinite(b) && Rs.IsFinite(hi) && Rs.IsFinite(k)) || hi <= lo || k < 0f) return null;
            a = Rs.Clamp(a, lo, hi);
            b = Rs.Clamp(b, a, hi);
            float near = a - lo, far = hi - b;
            float tlo = k * lo, thi = k * hi;
            float room = thi - tlo;
            float edges = near + far;
            if (edges > room && edges > 0f) { float n2 = near * room / edges, f2 = far * room / edges; near = n2; far = f2; }
            float[] to = { tlo, tlo + near, thi - far, thi };
            if (!Array.TrueForAll(to, v => Rs.IsFinite(v))) return null;
            return new Axis { from = new[] { lo, a, b, hi }, to = to };
        }

        // The identity map on `lo..hi` (what an unscaled axis is).
        internal static Axis Identity(float lo, float hi) { return new Axis { from = new[] { lo, lo, hi, hi }, to = new[] { lo, lo, hi, hi } }; }

        // The two guides, in source space.
        internal float[] Guides() { return new[] { from[1], from[2] }; }

        // Which piece `v` is in: 0 before the first guide, 1 between them, 2 after the second.
        internal int Piece(float v) { return v < from[1] ? 0 : v <= from[2] ? 1 : 2; }

        // Piece `i` as `v -> scale * v + offset`. The outer pieces carry on past the box's edges
        // with their own slope; a piece of no width has the slope of plain scaling (nothing lies in
        // it but its edge, which maps right either way).
        internal void Linear(int i, out float scale, out float offset)
        {
            i = Math.Min(i, 2);
            float f0 = from[i], f1 = from[i + 1], t0 = to[i], t1 = to[i + 1];
            float whole = (to[3] - to[0]) / Rs.Max(from[3] - from[0], Rs.MinPositive);
            scale = f1 - f0 > 1e-6f ? (t1 - t0) / (f1 - f0) : whole;
            // Anchored where the piece starts (the outer ones at their guide, so they meet the centre).
            float anchor = i == 0 ? f1 : f0, at = i == 0 ? t1 : t0;
            offset = at - scale * anchor;
        }

        // Where `v` lands.
        internal float Map(float v)
        {
            float s, o;
            Linear(Piece(v), out s, out o);
            return s * v + o;
        }
    }

    // A whole 9-slice map: the horizontal and the vertical axis.
    internal struct Slice9
    {
        public Axis X, Y;

        public Vec2 Map(Vec2 p) { return new Vec2(X.Map(p.X), Y.Map(p.Y)); }

        // The affine map of the cell `(ix, iy)`.
        public Affine Cell(int ix, int iy)
        {
            float sx, ox, sy, oy;
            X.Linear(ix, out sx, out ox);
            Y.Linear(iy, out sy, out oy);
            return new Affine(sx, 0f, 0f, sy, ox, oy);
        }

        // The cell a point is in.
        internal Affine CellOf(Vec2 p) { return Cell(X.Piece(p.X), Y.Piece(p.Y)); }
    }

    internal sealed partial class Path
    {
        // Every point mapped by `f` (any map, not only an affine one).
        public Path TransformedBy(Func<Vec2, Vec2> f)
        {
            List<PathCmd> cmds = new List<PathCmd>(Cmds.Count);
            foreach (PathCmd c in Cmds)
            {
                PathCmd t = c;
                if (c.Kind != PathKind.Close) t.P = f(c.P);
                if (c.Kind == PathKind.QuadTo || c.Kind == PathKind.CubicTo) t.A = f(c.A);
                if (c.Kind == PathKind.CubicTo) t.B = f(c.B);
                cmds.Add(t);
            }
            return new Path(cmds);
        }
    }

    internal static class SlicePaths
    {
        // Largest number of commands [`slice_path`] writes (a path that would grow past it is mapped
        // point by point instead, which is exact for straight edges and close for curves).
        internal const int MaxSlicedCmds = 4000000;

        // `path` placed by `pre` (its own space to the box's) and then sliced by `map`: every segment cut
        // where it crosses a guide, each piece mapped by its cell's affine. Straight edges stay straight
        // within a cell, curves stay curves, fill areas stay closed (an implied closing line is drawn
        // out, since it may cross a guide).
        internal static Path SlicePath(Path path, Affine pre, Slice9 map)
        {
            if ((long)path.Cmds.Count * 4 > MaxSlicedCmds) return path.Transformed(pre).TransformedBy(p => map.Map(p));
            float[] gx = map.X.Guides(), gy = map.Y.Guides();
            List<PathCmd> output = new List<PathCmd>(path.Cmds.Count + 8);
            Vec2 cur = Vec2.Zero, start = Vec2.Zero;
            List<float> ts = new List<float>(16);
            foreach (PathCmd c in path.Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        {
                            Vec2 p = pre.Apply(c.P);
                            output.Add(PathCmd.MoveTo(map.Map(p)));
                            cur = p;
                            start = p;
                            break;
                        }
                    case PathKind.LineTo:
                        {
                            Vec2 p = pre.Apply(c.P);
                            Pieces(new[] { cur, p }, gx, gy, map, ts, output);
                            cur = p;
                            break;
                        }
                    case PathKind.QuadTo:
                        {
                            Vec2 a = pre.Apply(c.A), p = pre.Apply(c.P);
                            Pieces(new[] { cur, a, p }, gx, gy, map, ts, output);
                            cur = p;
                            break;
                        }
                    case PathKind.CubicTo:
                        {
                            Vec2 a = pre.Apply(c.A), b = pre.Apply(c.B), p = pre.Apply(c.P);
                            Pieces(new[] { cur, a, b, p }, gx, gy, map, ts, output);
                            cur = p;
                            break;
                        }
                    default:
                        if (cur != start) Pieces(new[] { cur, start }, gx, gy, map, ts, output);
                        output.Add(PathCmd.Close);
                        cur = start;
                        break;
                }
            }
            return new Path(output);
        }

        // Writes segment `ctrl` (2, 3 or 4 control points: a line, a quadratic or a cubic) as its pieces
        // between guide crossings, each mapped by its cell.
        static void Pieces(Vec2[] ctrl, float[] gx, float[] gy, Slice9 map, List<float> ts, List<PathCmd> output)
        {
            ts.Clear();
            float[] xs = Array.ConvertAll(ctrl, p => p.X), ys = Array.ConvertAll(ctrl, p => p.Y);
            foreach (float g in gx) Crossings(xs, g, ts);
            foreach (float g in gy) Crossings(ys, g, ts);
            ts.Sort();
            List<float> kept = new List<float>(ts.Count);
            foreach (float t in ts) if (kept.Count == 0 || !(Math.Abs(t - kept[kept.Count - 1]) < 1e-6f)) kept.Add(t);
            kept.Add(1f);
            float t0 = 0f;
            foreach (float t1 in kept)
            {
                if (t1 - t0 < 1e-6f) continue;
                Vec2[] part = Sub(ctrl, t0, t1);
                Vec2 mid = Eval(ctrl, (t0 + t1) * 0.5f);
                Push(part, map.CellOf(mid), output);
                t0 = t1;
            }
        }

        static void Push(Vec2[] part, Affine m, List<PathCmd> output)
        {
            if (part.Length == 2) output.Add(PathCmd.LineTo(m.Apply(part[1])));
            else if (part.Length == 3) output.Add(PathCmd.QuadTo(m.Apply(part[1]), m.Apply(part[2])));
            else if (part.Length == 4) output.Add(PathCmd.CubicTo(m.Apply(part[1]), m.Apply(part[2]), m.Apply(part[3])));
        }

        // The point at `t` (de Casteljau).
        internal static Vec2 Eval(Vec2[] ctrl, float t)
        {
            Vec2[] p = new Vec2[4];
            int n = Math.Min(ctrl.Length, 4);
            Array.Copy(ctrl, p, n);
            for (int k = n - 1; k >= 1; k--)
                for (int i = 0; i < k; i++) p[i] = p[i].Lerp(p[i + 1], t);
            return p[0];
        }

        // The piece of the curve between `t0` and `t1`, as control points of the same degree.
        static Vec2[] Sub(Vec2[] ctrl, float t0, float t1)
        {
            // Split at t1, keep the first part; then split that at t0 / t1, keep the second.
            Vec2[] first, rest;
            Split(ctrl, t1, out first, out rest);
            if (t0 <= 0f) return first;
            float u = t1 > 1e-12f ? t0 / t1 : 0f;
            Vec2[] unused, second;
            Split(first, u, out unused, out second);
            return second;
        }

        // De Casteljau split at `t`: the two halves.
        static void Split(Vec2[] ctrl, float t, out Vec2[] left, out Vec2[] right)
        {
            // Each level is one point shorter: the first and last points of every level are the halves'.
            int n = Math.Min(ctrl.Length, 4);
            Vec2[] work = new Vec2[4];
            Array.Copy(ctrl, work, n);
            left = new Vec2[n];
            right = new Vec2[n];
            int at = 0;
            for (int k = n - 1; k >= 0; k--)
            {
                left[at] = work[0];
                right[n - 1 - at] = work[k];
                at++;
                for (int i = 0; i < k; i++) work[i] = work[i].Lerp(work[i + 1], t);
            }
        }

        // Adds every `t` in (0, 1) where the 1-D Bezier `c` (2 to 4 coefficients) equals `v`: the curve
        // is cut where its derivative is zero into monotone runs, and each run that crosses `v` is
        // bisected. Exact to `f32`, at most three crossings per guide.
        static void Crossings(float[] c, float v, List<float> ts)
        {
            Func<float, float> f = t => Bez1(c, t) - v;
            float[] stops = new float[4];
            int n = 0;
            stops[n++] = 0f;
            if (c.Length == 4)
            {
                // Derivative (a quadratic) in power form: A t^2 + B t + C.
                float q0 = 3f * (c[1] - c[0]), q1 = 3f * (c[2] - c[1]), q2 = 3f * (c[3] - c[2]);
                float a = q0 - 2f * q1 + q2, b = 2f * (q1 - q0), cc = q0;
                float r0 = float.NaN, r1 = float.NaN;
                if (Math.Abs(a) > 1e-12f)
                {
                    float disc = b * b - 4f * a * cc;
                    if (disc >= 0f)
                    {
                        float s = Rs.Sqrt(disc);
                        r0 = (-b - s) / (2f * a);
                        r1 = (-b + s) / (2f * a);
                    }
                }
                else if (Math.Abs(b) > 1e-12f) r0 = -cc / b;
                // total_cmp order: NaN last.
                if (float.IsNaN(r0) || (!float.IsNaN(r1) && r1 < r0)) { float swap = r0; r0 = r1; r1 = swap; }
                foreach (float r in new[] { r0, r1 }) if (r > 0f && r < 1f && n < 3) stops[n++] = r;
            }
            else if (c.Length == 3)
            {
                float den = c[0] - 2f * c[1] + c[2];
                if (Math.Abs(den) > 1e-12f)
                {
                    float r = (c[0] - c[1]) / den;
                    if (r > 0f && r < 1f) stops[n++] = r;
                }
            }
            stops[n++] = 1f;
            for (int w = 0; w + 1 < n; w++)
            {
                float lo = stops[w], hi = stops[w + 1];
                float flo = f(lo), fhi = f(hi);
                if (!(Rs.IsFinite(flo) && Rs.IsFinite(fhi)) || flo == 0f || fhi == 0f || (flo > 0f) == (fhi > 0f)) continue;
                bool rising = fhi > flo;
                for (int i = 0; i < 40; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    if ((f(mid) > 0f) == rising) hi = mid; else lo = mid;
                }
                float tm = 0.5f * (lo + hi);
                if (tm > 1e-6f && tm < 1f - 1e-6f) ts.Add(tm);
            }
        }

        static float Bez1(float[] c, float t)
        {
            float u = 1f - t;
            switch (c.Length)
            {
                case 2: return u * c[0] + t * c[1];
                case 3: return u * u * c[0] + 2f * u * t * c[1] + t * t * c[2];
                case 4: return u * u * u * c[0] + 3f * u * u * t * c[1] + 3f * u * t * t * c[2] + t * t * t * c[3];
            }
            return 0f;
        }
    }
}
