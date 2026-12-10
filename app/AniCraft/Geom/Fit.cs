// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/fit.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Fitting cubic Beziers to freehand strokes (Pencil "Smooth" mode).
    //
    // 1. Consecutive duplicate points are dropped (a held mouse reports the same position).
    // 2. Corners are where the stroke direction, measured over `corner_window` of arc length on
    //    each side, turns by more than 60 degrees; only the sharpest point of each turn counts.
    // 3. Each run between corners is fitted by least squares with fixed end tangents and Newton
    //    reparameterisation, splitting at the worst point until within `tolerance` (P. J. Schneider,
    //    "An Algorithm for Automatically Fitting Digitized Curves", Graphics Gems, 1990).
    //
    // Ported from PhotoCraft's mask tracer (`vector::trace`, same project family, MIT OR
    // Apache-2.0) and adapted for strokes: open paths, a caller-chosen corner window (so it can
    // follow the zoom), end tangents measured over that window instead of from one noisy
    // neighbour, and no indexing that input can push out of range. Maths runs in `f64`.

    // A point in f64 (upstream's `(f64, f64)`).
    internal struct DP
    {
        public double X, Y;
        public DP(double x, double y) { X = x; Y = y; }
        public static DP operator +(DP a, DP b) { return new DP(a.X + b.X, a.Y + b.Y); }
        public static DP operator -(DP a, DP b) { return new DP(a.X - b.X, a.Y - b.Y); }
        public static DP operator *(DP a, double k) { return new DP(a.X * k, a.Y * k); }
        public double Dot(DP b) { return X * b.X + Y * b.Y; }
        public double Len() { return Rs.Hypot(X, Y); }
        public DP Norm() { double l = Len(); return l > 1e-12 ? new DP(X / l, Y / l) : new DP(0, 0); }
    }

    internal static partial class Geo
    {
        // A smooth path through a freehand stroke: cubic segments within `tolerance` of the points,
        // with corners kept sharp. Fewer than two distinct points give a path with at most a `MoveTo`.
        internal static Path FitCurve(IList<Vec2> points, float tolerance, float cornerWindow, bool closed)
        {
            return FitCurveWith(points, tolerance, cornerWindow, closed, 60f);
        }

        // [`fit_curve`] with the turn that makes a corner chosen: `corner_angle` degrees (clamped to
        // 1..=179) over `corner_window`; a smaller angle keeps more corners.
        internal static Path FitCurveWith(IList<Vec2> points, float tolerance, float cornerWindow, bool closed, float cornerAngle)
        {
            double cosThresh = Rs.IsFinite(cornerAngle) ? Math.Cos(Rs.ToRadians((double)Rs.Clamp(cornerAngle, 1f, 179f))) : Math.Cos(Rs.ToRadians(60.0));
            double tol = Rs.IsFinite(tolerance) && tolerance > 0f ? tolerance : 1.0;
            double window = Rs.IsFinite(cornerWindow) && cornerWindow > 0f ? cornerWindow : 3.0;
            List<DP> lp = new List<DP>(points.Count);
            foreach (Vec2 p in points)
            {
                if (!p.IsFinite()) continue;
                DP q = new DP(p.X, p.Y);
                if (lp.Count == 0 || (q - lp[lp.Count - 1]).Len() > 1e-4) lp.Add(q);
            }
            if (closed && lp.Count > 2 && (lp[0] - lp[lp.Count - 1]).Len() <= 1e-4) lp.RemoveAt(lp.Count - 1);
            Path path = new Path();
            if (lp.Count == 0) return path;
            path.MoveTo(V(lp[0]));
            if (lp.Count < 3)
            {
                for (int i = 1; i < lp.Count; i++) path.LineTo(V(lp[i]));
                return path;
            }
            DP[] all = lp.ToArray();
            List<DP[]> segs = closed ? FitClosed(all, tol, window, cosThresh) : FitOpen(all, tol, window, cosThresh);
            // A closed loop with corners starts at its first corner, not necessarily at the first point.
            if (segs.Count > 0) path.Cmds[0] = PathCmd.MoveTo(V(segs[0][0]));
            foreach (DP[] s in segs) path.CubicTo(V(s[1]), V(s[2]), V(s[3]));
            if (closed) path.Close();
            return path;
        }

        static Vec2 V(DP p) { return new Vec2((float)p.X, (float)p.Y); }

        static DP[] Slice(DP[] a, int from, int toInclusive)
        {
            DP[] s = new DP[toInclusive - from + 1];
            Array.Copy(a, from, s, 0, s.Length);
            return s;
        }

        // The point `window` of arc length away from `i`, forwards or backwards. Open strokes stop at
        // their ends; closed ones wrap.
        static DP FitWalk(DP[] lp, int i, double window, bool fwd, bool closed)
        {
            int n = lp.Length;
            double acc = 0.0;
            int cur = Math.Min(i, n - 1);
            for (int k = 0; k < n; k++)
            {
                int nx;
                if (fwd && closed) nx = (cur + 1) % n;
                else if (!fwd && closed) nx = (cur + n - 1) % n;
                else if (fwd && cur + 1 < n) nx = cur + 1;
                else if (!fwd && cur > 0) nx = cur - 1;
                else break;
                double d = (lp[nx] - lp[cur]).Len();
                if (acc + d >= window)
                {
                    double t = (window - acc) / Rs.Max(d, 1e-12);
                    return lp[cur] + (lp[nx] - lp[cur]) * t;
                }
                acc += d;
                cur = nx;
            }
            return lp[cur];
        }

        // Indices of corner points (never an open stroke's ends).
        static List<int> Corners(DP[] lp, double window, bool closed, double cosThresh)
        {
            int n = lp.Length;
            double[] turn = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (!(closed || (i > 0 && i + 1 < n))) { turn[i] = 1.0; continue; }
                DP a = (lp[i] - FitWalk(lp, i, window, false, closed)).Norm();
                DP b = (FitWalk(lp, i, window, true, closed) - lp[i]).Norm();
                turn[i] = a.Dot(b);
            }
            List<int> output = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (turn[i] >= cosThresh) continue;
                // The sharpest point within +/-window (ties go to the first index).
                bool isMin = true;
                foreach (bool fwd in new[] { true, false })
                {
                    double acc = 0.0;
                    int j = i;
                    while (isMin && acc < window)
                    {
                        int nx;
                        if (fwd && closed) nx = (j + 1) % n;
                        else if (!fwd && closed) nx = (j + n - 1) % n;
                        else if (fwd) { if (j + 1 < n) nx = j + 1; else break; }
                        else { if (j >= 1) nx = j - 1; else break; }
                        acc += (lp[nx] - lp[j]).Len();
                        j = nx;
                        if (j == i) break;
                        if (fwd ? turn[j] < turn[i] : turn[j] <= turn[i]) isMin = false;
                    }
                }
                if (isMin) output.Add(i);
            }
            return output;
        }

        static List<DP[]> FitOpen(DP[] lp, double tol, double window, double cosThresh)
        {
            int n = lp.Length;
            List<int> cuts = new List<int> { 0 };
            cuts.AddRange(Corners(lp, window, false, cosThresh));
            cuts.Add(n - 1);
            List<DP[]> segs = new List<DP[]>();
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                DP[] run = Slice(lp, cuts[k], cuts[k + 1]);
                DP t1 = (FitWalk(run, 0, window, true, false) - run[0]).Norm();
                DP t2 = (FitWalk(run, run.Length - 1, window, false, false) - run[run.Length - 1]).Norm();
                FitCubic(run, t1, t2, tol * tol, segs, 0);
            }
            return segs;
        }

        static List<DP[]> FitClosed(DP[] lp, double tol, double window, double cosThresh)
        {
            int n = lp.Length;
            List<int> cs = Corners(lp, window, true, cosThresh);
            List<DP[]> segs = new List<DP[]>();
            if (cs.Count == 0)
            {
                // A smooth loop: start at 0 with one tangent across the seam.
                List<DP> loop = new List<DP>(lp);
                loop.Add(lp[0]);
                DP t = (FitWalk(lp, 0, window, true, true) - FitWalk(lp, 0, window, false, true)).Norm();
                FitCubic(loop.ToArray(), t, t * -1.0, tol * tol, segs, 0);
                return segs;
            }
            for (int k = 0; k < cs.Count; k++)
            {
                int c = cs[k];
                int end = cs[(k + 1) % cs.Count];
                List<DP> pts = new List<DP> { lp[c] };
                int j = c;
                while (true)
                {
                    j = (j + 1) % n;
                    pts.Add(lp[j]);
                    if (j == end) break;
                }
                DP[] run = pts.ToArray();
                int m = run.Length;
                DP t1 = (FitWalk(run, 0, window, true, false) - run[0]).Norm();
                DP t2 = (FitWalk(run, m - 1, window, false, false) - run[m - 1]).Norm();
                FitCubic(run, t1, t2, tol * tol, segs, 0);
            }
            return segs;
        }

        static DP Bezier(DP[] b, double t)
        {
            double mt = 1.0 - t;
            double a = mt * mt * mt, bb = 3.0 * mt * mt * t, c = 3.0 * mt * t * t, d = t * t * t;
            return new DP(a * b[0].X + bb * b[1].X + c * b[2].X + d * b[3].X, a * b[0].Y + bb * b[1].Y + c * b[2].Y + d * b[3].Y);
        }

        static DP BezierD1(DP[] b, double t)
        {
            double mt = 1.0 - t;
            DP q0 = (b[1] - b[0]) * 3.0, q1 = (b[2] - b[1]) * 3.0, q2 = (b[3] - b[2]) * 3.0;
            return q0 * (mt * mt) + q1 * (2.0 * mt * t) + q2 * (t * t);
        }

        static DP BezierD2(DP[] b, double t)
        {
            DP r0 = (b[2] - b[1] * 2.0 + b[0]) * 6.0;
            DP r1 = (b[3] - b[2] * 2.0 + b[1]) * 6.0;
            return r0 * (1.0 - t) + r1 * t;
        }

        static double[] ChordParams(DP[] pts)
        {
            double[] u = new double[pts.Length];
            for (int i = 1; i < pts.Length; i++) u[i] = u[i - 1] + (pts[i] - pts[i - 1]).Len();
            double total = u[pts.Length - 1];
            if (total > 0.0) for (int i = 0; i < u.Length; i++) u[i] /= total;
            return u;
        }

        // Least-squares control points with fixed end tangents (`pts.len() >= 2`).
        static DP[] Generate(DP[] pts, double[] u, DP t1, DP t2)
        {
            DP p0 = pts[0], p3 = pts[pts.Length - 1];
            double c00 = 0, c01 = 0, c11 = 0, x0 = 0, x1 = 0;
            for (int i = 0; i < u.Length; i++)
            {
                double t = u[i];
                double mt = 1.0 - t;
                double b1 = 3.0 * mt * mt * t;
                double b2 = 3.0 * mt * t * t;
                DP a1 = t1 * b1, a2 = t2 * b2;
                c00 += a1.Dot(a1);
                c01 += a1.Dot(a2);
                c11 += a2.Dot(a2);
                DP tmp = pts[i] - (p0 * (mt * mt * mt + b1) + p3 * (b2 + t * t * t));
                x0 += a1.Dot(tmp);
                x1 += a2.Dot(tmp);
            }
            double c10 = c01;
            double det = c00 * c11 - c10 * c01;
            double det0 = c00 * x1 - c10 * x0;
            double det1 = x0 * c11 - x1 * c01;
            double al = 0.0, ar = 0.0;
            if (Math.Abs(det) > 1e-12) { al = det1 / det; ar = det0 / det; }
            double seg = (p3 - p0).Len();
            // A handle longer than the points' own length is a bad solve (a nearly closed stretch can
            // send it far off): fall back, and the error check splits the stretch instead (ADR 0093).
            double arc = 0.0;
            for (int i = 0; i + 1 < pts.Length; i++) arc += (pts[i + 1] - pts[i]).Len();
            // Schneider's fallback when the solve is degenerate or flips a handle.
            if (al < 1e-6 * seg || ar < 1e-6 * seg || al > arc || ar > arc)
            {
                al = seg / 3.0;
                ar = seg / 3.0;
            }
            return new[] { p0, p0 + t1 * al, p3 + t2 * ar, p3 };
        }

        // Largest squared distance between the points and the curve, and where (`pts.len() >= 3`).
        static double MaxError(DP[] pts, DP[] b, double[] u, out int at)
        {
            double best = 0.0;
            at = pts.Length / 2;
            for (int i = 1; i < pts.Length - 1; i++)
            {
                DP d = Bezier(b, u[i]) - pts[i];
                double e = d.Dot(d);
                if (e >= best) { best = e; at = i; }
            }
            return best;
        }

        // One Newton step towards each point's nearest parameter on the curve.
        static double[] Reparam(DP[] pts, double[] u, DP[] b)
        {
            double[] next = new double[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                double t = u[i];
                DP q = Bezier(b, t), d1 = BezierD1(b, t), d2 = BezierD2(b, t);
                double num = (q - pts[i]).Dot(d1);
                double den = d1.Dot(d1) + (q - pts[i]).Dot(d2);
                next[i] = Math.Abs(den) < 1e-12 ? t : Rs.Clamp(t - num / den, 0.0, 1.0);
            }
            return next;
        }

        // Fits `pts` (at least two) and appends the segments to `out`. Each split shortens both
        // halves, so recursion ends; `depth` caps it anyway.
        static void FitCubic(DP[] pts, DP t1, DP t2, double err2, List<DP[]> output, uint depth)
        {
            int n = pts.Length;
            if (n < 2) return;
            if (n == 2 || depth > 40)
            {
                double d = (pts[n - 1] - pts[0]).Len() / 3.0;
                output.Add(new[] { pts[0], pts[0] + t1 * d, pts[n - 1] + t2 * d, pts[n - 1] });
                return;
            }
            double[] u = ChordParams(pts);
            DP[] b = Generate(pts, u, t1, t2);
            int split;
            double e = MaxError(pts, b, u, out split);
            if (e < err2) { output.Add(b); return; }
            if (e < err2 * 16.0)
            {
                for (int k = 0; k < 6; k++)
                {
                    u = Reparam(pts, u, b);
                    b = Generate(pts, u, t1, t2);
                    e = MaxError(pts, b, u, out split);
                    if (e < err2) { output.Add(b); return; }
                }
            }
            split = Math.Min(Math.Max(split, 1), n - 2);
            DP tc = (pts[split - 1] - pts[split + 1]).Norm();
            if (tc.Len() < 0.5) tc = (pts[split - 1] - pts[split]).Norm();
            FitCubic(Slice(pts, 0, split), t1, tc, err2, output, depth + 1);
            FitCubic(Slice(pts, split, n - 1), tc * -1.0, t2, err2, output, depth + 1);
        }
    }
}
