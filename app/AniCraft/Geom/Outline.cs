// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/outline.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Strokes as filled outlines, and fills grown or shrunk by a distance (ADR 0109).
    //
    // **The outline of a stroke** is built from the curves themselves, not from flattened lines,
    // so a straight line becomes four points and a curve stays a few curves:
    //
    // 1. Every segment is covered by *ribbons*: closed pieces between two cross-sections of the
    //    stroke, whose long sides are the segment's offset curves. An offset curve is not a
    //    Bezier, so each side is the cubic with the offset's ends and end derivatives (Hermite),
    //    and a ribbon is halved until both sides stay within [`TOLERANCE`] of the true offset and
    //    the segment turns less than 45 degrees across it. Lines of one width are exact.
    // 2. Corners get the join (a pie slice, a miter or a bevel on the outside of the bend) and
    //    open ends the cap, with the rules the renderer's stroker uses, so the outline covers what
    //    is drawn. Dashes are cut by arc length and are open pieces of their own; a width function
    //    (a width profile, ADR 0018) gives each side its own distance along the way.
    // 3. The pieces overlap, and one may fold over itself where the stroke is wider than the curve
    //    is tight. Each is filled on its own (non-zero) and their **union** is taken with the
    //    planar map of merge drawing ([`crate::planar`]), which keeps exact sub-curves. Pieces that
    //    don't touch are united apart, and long runs in halves, so the map's size limit is about
    //    how tangled a stroke is, not how long.
    //
    // **Offsetting a fill** by `d` is the same machinery: the band within `|d|` of the fill's
    // boundary is the boundary stroked `2|d|` wide with round joins; the fill with the band added
    // is the fill expanded (corners rounded, as a disc rolled round it leaves them), and the fill
    // with the band taken away is the fill inset (corners kept). Both are exact but for the offset
    // curves' tolerance.
    //
    // The planar map joins points closer than [`planar::SNAP`]; everything is united scaled up, so
    // that distance is far below a pixel and thin strokes keep their shape.
    internal static class Outline
    {
        // How far a ribbon's side may be from the true offset curve, in the path's units.
        public const double Tolerance = 0.0025;
        // Most halvings of one segment's ribbon (so at most 256 ribbons per segment).
        const uint MaxDepth = 8;
        // Most pieces one outline is built from; past that it is declined.
        public const int MaxPieces = 60000;
        // Most dashes one outline is cut into; past that it is declined.
        const int MaxDashes = 20000;
        // Widths below this draw nothing (as in the renderer).
        const double NoWidth = 1e-4;
        // Samples of a curved segment's length table.
        const int LenSamples = 64;
        // Pieces united in one planar map; longer runs are united in halves.
        const int UnionSegments = 2500;

        const double Pi = Math.PI;
        const double Tau = 2.0 * Math.PI;
        const double FracPi2 = Math.PI / 2.0;

        // How a stroke's open ends are shaped.
        internal enum LineCap { Butt, Round, Square }

        // How a stroke's corners are shaped.
        internal enum LineJoin { Miter, Round, Bevel }

        // A stroke to outline, in the units of the path it is given with.
        internal struct StrokeShape
        {
            // Half the nominal width.
            public float HalfWidth;
            public LineCap Cap;
            public LineJoin Join;
            // SVG's miter limit: a corner whose point would be longer than this many half-widths out
            // is bevelled.
            public float MiterLimit;
            // On/off lengths along each subpath (starting with a dash) and how far into them each
            // subpath starts; null: solid. A zero-length dash is a dot: its caps alone.
            public float[] Dash;
            public float DashOffset;
            // Half-width factors (left in X, right in Y) at a fraction of each subpath's length (a width
            // profile); null: the nominal width everywhere. Left is the left of the direction of
            // travel on a y-down screen.
            public Func<float, Vec2> Widths;
            // Maps the path to the space the width fractions are measured in (the shape's own space,
            // when the path was transformed); null: the path's space.
            public Affine? ToLocal;
            // Swaps the sides of `widths` (for a mirroring transform).
            public bool Flip;

            // A solid stroke of one width with round caps and joins.
            public static StrokeShape Round(float halfWidth)
            {
                return new StrokeShape { HalfWidth = halfWidth, Cap = LineCap.Round, Join = LineJoin.Round, MiterLimit = 4f };
            }
        }

        // ----- points -----------------------------------------------------------------------------------

        struct D
        {
            public double X, Y;
            public D(double x, double y) { X = x; Y = y; }
            public static D Of(Vec2 v) { return new D((double)v.X, (double)v.Y); }
            public Vec2 Vec() { return new Vec2((float)X, (float)Y); }
            public D Add(D o) { return new D(X + o.X, Y + o.Y); }
            public D Sub(D o) { return new D(X - o.X, Y - o.Y); }
            public D Mul(double k) { return new D(X * k, Y * k); }
            public double Dot(D o) { return X * o.X + Y * o.Y; }
            public double Cross(D o) { return X * o.Y - Y * o.X; }
            public double Len() { return Math.Sqrt(Dot(this)); }
            public D Unit()
            {
                double l = Len();
                return l > 1e-300 ? Mul(1.0 / l) : new D(0.0, 0.0);
            }
            // The unit normal on the left of direction `self` on a y-down screen.
            public D Left() { return new D(Y, -X); }
            public double Angle() { return Math.Atan2(Y, X); }
            public bool Finite() { return Fin(X) && Fin(Y); }
        }

        static bool Fin(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        // ----- segments ---------------------------------------------------------------------------------

        // One segment as a cubic, with its length tables.
        sealed class Seg
        {
            public D[] C;
            public bool Line;
            // Cumulative length at `j / (tab.len() - 1)`, in the path's space and in the width space.
            public List<double> OutTab, LocTab;

            public Seg(D[] c, bool line, Affine? toLocal)
            {
                int n = line ? 1 : LenSamples;
                C = c;
                Line = line;
                OutTab = new List<double>(n + 1);
                LocTab = new List<double>(n + 1);
                // Simpson's rule on the speed: exact for lines, and to a millionth for curves.
                Func<D, D> local = v => toLocal.HasValue ? D.Of(toLocal.Value.ApplyVector(v.Vec())) : v;
                double o = 0.0, l = 0.0;
                OutTab.Add(0.0);
                LocTab.Add(0.0);
                double h = 1.0 / n;
                for (int j = 0; j < n; j++)
                {
                    double t = j * h;
                    D a = D1(t), m = D1(t + h * 0.5), b = D1(t + h);
                    o += h / 6.0 * (a.Len() + 4.0 * m.Len() + b.Len());
                    l += h / 6.0 * (local(a).Len() + 4.0 * local(m).Len() + local(b).Len());
                    OutTab.Add(o);
                    LocTab.Add(l);
                }
            }

            public D Point(double t)
            {
                D a = C[0], b = C[1], c = C[2], d = C[3];
                if (Line) return a.Add(d.Sub(a).Mul(t));
                double u = 1.0 - t;
                return a.Mul(u * u * u).Add(b.Mul(3.0 * u * u * t)).Add(c.Mul(3.0 * u * t * t)).Add(d.Mul(t * t * t));
            }

            public D D1(double t)
            {
                D a = C[0], b = C[1], c = C[2], d = C[3];
                if (Line) return d.Sub(a);
                double u = 1.0 - t;
                return b.Sub(a).Mul(3.0 * u * u).Add(c.Sub(b).Mul(6.0 * u * t)).Add(d.Sub(c).Mul(3.0 * t * t));
            }

            public D D2(double t)
            {
                D a = C[0], b = C[1], c = C[2], d = C[3];
                if (Line) return new D(0.0, 0.0);
                double u = 1.0 - t;
                return c.Sub(b).Sub(b.Sub(a)).Mul(6.0 * u).Add(d.Sub(c).Sub(c.Sub(b)).Mul(6.0 * t));
            }

            // The unit direction of travel at `t` (across a stretch where the derivative vanishes,
            // such as an end whose handle has no length).
            public D Tangent(double t)
            {
                D d = D1(t);
                if (d.Len() > 1e-9 * (1.0 + OutLen())) return d.Unit();
                foreach (double h in new[] { 1e-4, 1e-3, 1e-2, 0.5 })
                {
                    D v = Point(Rs.Min(t + h, 1.0)).Sub(Point(Rs.Max(t - h, 0.0)));
                    if (v.Len() > 1e-12) return v.Unit();
                }
                return new D(1.0, 0.0);
            }

            public double OutLen() { return OutTab.Count > 0 ? OutTab[OutTab.Count - 1] : 0.0; }
            public double LocLen() { return LocTab.Count > 0 ? LocTab[LocTab.Count - 1] : 0.0; }

            // Length from the segment's start to `t`, from a table.
            public static double LenAt(List<double> tab, double t)
            {
                int n = Math.Max(tab.Count - 1, 0);
                if (n == 0) return 0.0;
                double x = Rs.Clamp(t, 0.0, 1.0) * n;
                int j = Math.Min((int)Math.Floor(x), n - 1);
                double a = j < tab.Count ? tab[j] : 0.0, b = j + 1 < tab.Count ? tab[j + 1] : 0.0;
                return a + (b - a) * (x - j);
            }

            // The parameter at length `s` from the segment's start (path's space).
            public double TAt(double s)
            {
                int n = Math.Max(OutTab.Count - 1, 0);
                if (n == 0) return 0.0;
                int j = 0;
                while (j < OutTab.Count && OutTab[j] < s) j++;
                j = Math.Min(Math.Max(j, 1), n);
                double a = OutTab[j - 1], b = OutTab[j];
                double k = b > a ? Rs.Clamp((s - a) / (b - a), 0.0, 1.0) : 0.0;
                return ((j - 1) + k) / n;
            }
        }

        // One subpath: its segments of some length, in order.
        sealed class Sub
        {
            public List<Seg> Segs;
            public bool Closed;
            // Length before each segment, in the path's space and in the width space.
            public List<double> OutCum, LocCum;
            public double OutTotal, LocTotal;
            // Where a subpath with no length is (it may still draw a dot).
            public D At;
        }

        static void Finish(List<Sub> o, List<Seg> segs, bool closed, D at, bool drawn)
        {
            if (!drawn)
            {
                segs.Clear();
                return;
            }
            List<double> outCum = new List<double>(segs.Count), locCum = new List<double>(segs.Count);
            double oo = 0.0, l = 0.0;
            foreach (Seg s in segs)
            {
                outCum.Add(oo);
                locCum.Add(l);
                oo += s.OutLen();
                l += s.LocLen();
            }
            o.Add(new Sub { Segs = new List<Seg>(segs), Closed = closed, OutCum = outCum, LocCum = locCum, OutTotal = oo, LocTotal = l, At = at });
            segs.Clear();
        }

        static void PushSeg(List<Seg> segs, D[] c, bool line, Affine? toLocal)
        {
            // A segment whose points are all one point has no direction: it draws nothing itself.
            double span = 0.0;
            foreach (D p in c) span = Rs.Max(span, p.Sub(c[0]).Len());
            if (span > 1e-9) segs.Add(new Seg(c, line, toLocal));
        }

        // The subpaths of `path`; null when a point is not finite. `closeAll` treats every subpath
        // as closed (a fill's boundary).
        static List<Sub> Subpaths(Path path, Affine? toLocal, bool closeAll)
        {
            List<Sub> o = new List<Sub>();
            List<Seg> segs = new List<Seg>();
            D cur = new D(0.0, 0.0), start = new D(0.0, 0.0);
            bool drawn = false;
            foreach (PathCmd cmd in path.Cmds)
            {
                switch (cmd.Kind)
                {
                    case PathKind.MoveTo:
                        Finish(o, segs, closeAll, start, drawn);
                        cur = D.Of(cmd.P);
                        start = D.Of(cmd.P);
                        drawn = false;
                        break;
                    case PathKind.LineTo:
                        {
                            D p = D.Of(cmd.P);
                            PushSeg(segs, new[] { cur, cur, p, p }, true, toLocal);
                            cur = p;
                            drawn = true;
                            break;
                        }
                    case PathKind.QuadTo:
                        {
                            D q = D.Of(cmd.A), p = D.Of(cmd.P);
                            PushSeg(segs, new[] { cur, cur.Add(q.Sub(cur).Mul(2.0 / 3.0)), p.Add(q.Sub(p).Mul(2.0 / 3.0)), p }, false, toLocal);
                            cur = p;
                            drawn = true;
                            break;
                        }
                    case PathKind.CubicTo:
                        {
                            D a = D.Of(cmd.A), b = D.Of(cmd.B), p = D.Of(cmd.P);
                            PushSeg(segs, new[] { cur, a, b, p }, false, toLocal);
                            cur = p;
                            drawn = true;
                            break;
                        }
                    default:
                        if (cur.Sub(start).Len() > 1e-9) PushSeg(segs, new[] { cur, cur, start, start }, true, toLocal);
                        Finish(o, segs, true, start, true);
                        cur = start;
                        drawn = false;
                        break;
                }
                if (!cur.Finite()) return null;
            }
            if (closeAll && drawn && cur.Sub(start).Len() > 1e-9) PushSeg(segs, new[] { cur, cur, start, start }, true, toLocal);
            Finish(o, segs, closeAll, start, drawn);
            bool ok = o.All(s => s.Segs.All(g => g.C.All(p => p.Finite()) && Fin(g.OutLen())));
            return ok ? o : null;
        }

        // ----- the pieces -------------------------------------------------------------------------------

        // A cross-section of the stroke: the two edge points, their derivatives along the segment's
        // parameter, and the direction of travel.
        sealed class Cross
        {
            public D Pl, Dl, Pr, Dr, Tan;
            public double Wl, Wr;
        }

        sealed class Builder
        {
            public StrokeShape Shape;
            public double Hw;
            public List<Path> Pieces = new List<Path>();
            // Too many pieces: the outline is declined.
            public bool Over;

            void Emit(Path p)
            {
                if (Pieces.Count >= MaxPieces) Over = true;
                else if (p.Cmds.Count >= 4 && p.Cmds.All(CmdFinite)) Pieces.Add(p);
            }

            // Half-widths (left, right) at `t` of segment `i`.
            void Widths(Sub sub, int i, double t, out double l, out double r)
            {
                if (Shape.Widths == null) { l = Hw; r = Hw; return; }
                if (i < 0 || i >= sub.Segs.Count) { l = 0.0; r = 0.0; return; }
                Seg seg = sub.Segs[i];
                double at = (i < sub.LocCum.Count ? sub.LocCum[i] : 0.0) + Seg.LenAt(seg.LocTab, t);
                double frac = sub.LocTotal > 0.0 ? Rs.Clamp(at / sub.LocTotal, 0.0, 1.0) : 0.0;
                Vec2 w = Shape.Widths((float)frac);
                double cl = Clean(w.X), cr = Clean(w.Y);
                if (Shape.Flip) { l = cr; r = cl; }
                else { l = cl; r = cr; }
            }

            double Clean(float x) { return Rs.IsFinite(x) ? Rs.Clamp((double)x, 0.0, 1e6) * Hw : 0.0; }

            Cross CrossAt(Sub sub, int i, double t)
            {
                if (i < 0 || i >= sub.Segs.Count) return null;
                Seg seg = sub.Segs[i];
                D p = seg.Point(t), d1 = seg.D1(t), d2 = seg.D2(t), tan = seg.Tangent(t);
                D n = tan.Left();
                double wl, wr;
                Widths(sub, i, t, out wl, out wr);
                // n' = left(T'), T' = (c'' - T (T.c'')) / |c'|.
                double speed = d1.Len();
                D dn = speed > 1e-9 ? d2.Sub(tan.Mul(tan.Dot(d2))).Mul(1.0 / speed).Left() : new D(0.0, 0.0);
                // How the widths change along the parameter (none for one width).
                double dwl = 0.0, dwr = 0.0;
                if (Shape.Widths != null)
                {
                    const double h = 1e-3;
                    double t0 = Rs.Max(t - h, 0.0), t1 = Rs.Min(t + h, 1.0);
                    double l0, r0, l1, r1;
                    Widths(sub, i, t0, out l0, out r0);
                    Widths(sub, i, t1, out l1, out r1);
                    dwl = (l1 - l0) / (t1 - t0);
                    dwr = (r1 - r0) / (t1 - t0);
                }
                return new Cross { Pl = p.Add(n.Mul(wl)), Dl = d1.Add(n.Mul(dwl)).Add(dn.Mul(wl)), Pr = p.Sub(n.Mul(wr)), Dr = d1.Sub(n.Mul(dwr)).Sub(dn.Mul(wr)), Tan = tan, Wl = wl, Wr = wr };
            }

            // The ribbons of segment `i` from `t0` to `t1`.
            void Ribbon(Sub sub, int i, double t0, double t1, uint depth)
            {
                if (Over || t1 - t0 <= 1e-12) return;
                Cross a = CrossAt(sub, i, t0), b = CrossAt(sub, i, t1);
                if (a == null || b == null) return;
                bool line = i >= 0 && i < sub.Segs.Count && sub.Segs[i].Line;
                if (line && Shape.Widths == null)
                {
                    if (Rs.Max(a.Wl, a.Wr) > NoWidth)
                    {
                        Path p = new Path();
                        p.MoveTo(a.Pl.Vec()).LineTo(b.Pl.Vec()).LineTo(b.Pr.Vec()).LineTo(a.Pr.Vec()).Close();
                        Emit(p);
                    }
                    return;
                }
                double dt = t1 - t0;
                double k = dt / 3.0;
                D[] left = { a.Pl, a.Pl.Add(a.Dl.Mul(k)), b.Pl.Sub(b.Dl.Mul(k)), b.Pl };
                D[] right = { a.Pr, a.Pr.Add(a.Dr.Mul(k)), b.Pr.Sub(b.Dr.Mul(k)), b.Pr };
                bool fits = a.Tan.Dot(b.Tan) > 0.5;
                double widest = Rs.Max(Rs.Max(Rs.Max(a.Wl, a.Wr), b.Wl), b.Wr);
                if (depth < MaxDepth)
                {
                    foreach (double u in new[] { 0.25, 0.5, 0.75 })
                    {
                        Cross m = CrossAt(sub, i, t0 + dt * u);
                        if (m == null) return;
                        widest = Rs.Max(Rs.Max(widest, m.Wl), m.Wr);
                        fits = fits
                            && Hermite(left, u).Sub(m.Pl).Len() <= Tolerance
                            && Hermite(right, u).Sub(m.Pr).Len() <= Tolerance
                            && a.Tan.Dot(m.Tan) > 0.7
                            && m.Tan.Dot(b.Tan) > 0.7;
                    }
                    if (!fits)
                    {
                        double mid = t0 + dt * 0.5;
                        Ribbon(sub, i, t0, mid, depth + 1);
                        Ribbon(sub, i, mid, t1, depth + 1);
                        return;
                    }
                }
                if (widest <= NoWidth) return;
                Path path = new Path();
                path.MoveTo(left[0].Vec());
                path.CubicTo(left[1].Vec(), left[2].Vec(), left[3].Vec());
                LineToNew(path, right[3]);
                path.CubicTo(right[2].Vec(), right[1].Vec(), right[0].Vec());
                path.Close();
                Emit(path);
            }

            // What fills the outside of the bend at `p` from direction `u` to `v`.
            void Join(D p, D u, D v, double l, double r)
            {
                if (u.Dot(v) > 0.0 && Math.Abs(u.Cross(v)) * Rs.Max(l, r) < 0.005) return;
                // The gap opens on the outside of the bend, around the direction u - v.
                D mid = u.Sub(v).Unit();
                D n0 = u.Left(), n1 = v.Left();
                double s, radius;
                if (mid.Dot(n0) >= 0.0) { s = 1.0; radius = l; }
                else { s = -1.0; radius = r; }
                if (radius <= NoWidth) return;
                D o0 = n0.Mul(s), o1 = n1.Mul(s);
                D a = p.Add(o0.Mul(radius)), b = p.Add(o1.Mul(radius));
                Path path = new Path();
                path.MoveTo(p.Vec()).LineTo(a.Vec());
                if (Shape.Join == LineJoin.Round)
                {
                    double a0 = o0.Angle(), a1 = o1.Angle(), am = mid.Angle();
                    double sweep = Wrap(a1 - a0);
                    double toMid = Wrap(am - a0);
                    // Where the path nearly turns back, go round the side that passes through the
                    // gap's middle; on a gentler bend the short way is the outside.
                    if (u.Dot(v) < -0.5 && (toMid * sweep < 0.0 || Math.Abs(toMid) > Math.Abs(sweep)))
                        sweep -= CopySign(Tau, sweep);
                    Arc(path, p, radius, a0, sweep);
                }
                else
                {
                    // The outer edges meet 1 / cos(theta/2) half-widths out (theta the turn).
                    double c = 1.0 + o0.Dot(o1);
                    double limit = Rs.Clamp((double)Shape.MiterLimit, 1.0, 100.0);
                    if (Shape.Join == LineJoin.Miter && c > 1e-6 && c * limit * limit >= 2.0)
                        path.LineTo(p.Add(o0.Add(o1).Mul(radius / c)).Vec());
                    path.LineTo(b.Vec());
                }
                path.Close();
                Emit(path);
            }

            // The cap at `at`, facing `out` (away from the piece), across the cross-section with left
            // normal `nrm`. `end`: the piece's last point.
            void Cap(D at, D o, D nrm, double l, double r, bool end)
            {
                double half = (l + r) * 0.5;
                if (half <= NoWidth) return;
                Path path = new Path();
                switch (Shape.Cap)
                {
                    case LineCap.Butt: return;
                    case LineCap.Round:
                        {
                            // Half a disc across the cross-section (so a one-sided width stays on its side).
                            D c = at.Add(nrm.Mul((l - r) * 0.5));
                            path.MoveTo(c.Add(nrm.Mul(half)).Vec());
                            Arc(path, c, half, nrm.Angle(), end ? Pi : -Pi);
                            break;
                        }
                    default:
                        {
                            D pl = at.Add(nrm.Mul(l)), pr = at.Sub(nrm.Mul(r));
                            path.MoveTo(pl.Vec()).LineTo(pl.Add(o.Mul(half)).Vec()).LineTo(pr.Add(o.Mul(half)).Vec()).LineTo(pr.Vec());
                            break;
                        }
                }
                path.Close();
                Emit(path);
            }

            // One run of a subpath from `(i0, t0)` to `(i1, t1)`: ribbons, the joins between its
            // segments (and round the start when `closed`), and caps when open.
            void Run(Sub sub, int i0, double t0, int i1, double t1, bool closed)
            {
                for (int i = i0; i <= i1; i++)
                {
                    double a = i == i0 ? t0 : 0.0, b = i == i1 ? t1 : 1.0;
                    Ribbon(sub, i, a, b, 0);
                    if (i > i0) JoinBetween(sub, i - 1, i);
                }
                if (closed)
                {
                    JoinBetween(sub, i1, i0);
                    return;
                }
                if (i0 >= 0 && i0 < sub.Segs.Count && i1 >= 0 && i1 < sub.Segs.Count)
                {
                    Seg s0 = sub.Segs[i0], s1 = sub.Segs[i1];
                    D d0 = s0.Tangent(t0), d1 = s1.Tangent(t1);
                    double l0, r0, l1, r1;
                    Widths(sub, i0, t0, out l0, out r0);
                    Widths(sub, i1, t1, out l1, out r1);
                    Cap(s0.Point(t0), d0.Mul(-1.0), d0.Left(), l0, r0, false);
                    Cap(s1.Point(t1), d1, d1.Left(), l1, r1, true);
                }
            }

            void JoinBetween(Sub sub, int before, int after)
            {
                if (before < 0 || before >= sub.Segs.Count || after < 0 || after >= sub.Segs.Count) return;
                Seg a = sub.Segs[before], b = sub.Segs[after];
                double l, r;
                Widths(sub, after, 0.0, out l, out r);
                Join(b.Point(0.0), a.Tangent(1.0), b.Tangent(0.0), l, r);
            }

            public void Subpath(Sub sub)
            {
                int n = sub.Segs.Count;
                if (n == 0)
                {
                    // No length: round caps still draw a dot, as the renderer does.
                    if (Shape.Cap == LineCap.Round && Shape.Join == LineJoin.Round && Shape.Dash == null && Shape.Widths == null)
                    {
                        D d = new D(1.0, 0.0);
                        Cap(sub.At, d.Mul(-1.0), d.Left(), Hw, Hw, false);
                        Cap(sub.At, d, d.Left(), Hw, Hw, true);
                    }
                    return;
                }
                float[] pattern = Shape.Dash;
                if (pattern != null)
                {
                    float sum = 0f;
                    foreach (float x in pattern) sum += x;
                    if (!(pattern.Length >= 2 && pattern.All(x => Rs.IsFinite(x) && x >= 0f) && sum > 1e-6f)) pattern = null;
                }
                if (pattern == null)
                {
                    Run(sub, 0, 0.0, n - 1, 1.0, sub.Closed);
                    return;
                }
                List<double[]> intervals = DashIntervals(pattern, (double)Shape.DashOffset, sub.OutTotal);
                if (intervals == null)
                {
                    Over = true;
                    return;
                }
                foreach (double[] iv in intervals)
                {
                    double a = iv[0], b = iv[1];
                    double ft, tt;
                    int fi = Locate(sub, a, out ft), ti = Locate(sub, b, out tt);
                    if (b - a <= 1e-6)
                    {
                        // A dot: the caps of a piece with no length.
                        if (fi >= 0 && fi < sub.Segs.Count)
                        {
                            Seg seg = sub.Segs[fi];
                            D p = seg.Point(ft), d = seg.Tangent(ft);
                            double l, r;
                            Widths(sub, fi, ft, out l, out r);
                            Cap(p, d.Mul(-1.0), d.Left(), l, r, false);
                            Cap(p, d, d.Left(), l, r, true);
                        }
                        continue;
                    }
                    Run(sub, fi, ft, ti, tt, false);
                    if (Over) return;
                }
            }
        }

        static bool CmdFinite(PathCmd c)
        {
            switch (c.Kind)
            {
                case PathKind.MoveTo:
                case PathKind.LineTo: return c.P.IsFinite();
                case PathKind.QuadTo: return c.A.IsFinite() && c.P.IsFinite();
                case PathKind.CubicTo: return c.A.IsFinite() && c.B.IsFinite() && c.P.IsFinite();
            }
            return true;
        }

        static D Hermite(D[] c, double t)
        {
            double u = 1.0 - t;
            return c[0].Mul(u * u * u).Add(c[1].Mul(3.0 * u * u * t)).Add(c[2].Mul(3.0 * u * t * t)).Add(c[3].Mul(t * t * t));
        }

        // A line to `p` unless the path is already there.
        static void LineToNew(Path path, D p)
        {
            bool there = false;
            if (path.Cmds.Count > 0)
            {
                PathCmd last = path.Cmds[path.Cmds.Count - 1];
                there = last.Kind != PathKind.Close && last.P == p.Vec();
            }
            if (!there) path.LineTo(p.Vec());
        }

        // Rust's `f64::rem_euclid`.
        static double RemEuclid(double x, double m)
        {
            double r = x % m;
            return r < 0.0 ? r + Math.Abs(m) : r;
        }

        // Rust's `f64::copysign`.
        static double CopySign(double mag, double sign)
        {
            bool neg = BitConverter.DoubleToInt64Bits(sign) < 0;
            return neg ? -Math.Abs(mag) : Math.Abs(mag);
        }

        static double Wrap(double x) { return RemEuclid(x + Pi, Tau) - Pi; }

        // An arc round `c` from angle `a0` through `sweep` radians, as cubics of at most a quarter
        // turn (each within 0.03 % of the radius), from where the path is.
        static void Arc(Path path, D c, double r, double a0, double sweep)
        {
            if (!(Fin(sweep) && Fin(a0) && Fin(r))) return;
            double nf = Math.Ceiling(Math.Abs(sweep) / FracPi2);
            int n = !(nf >= 1.0) ? 1 : nf >= 4.0 ? 4 : (int)nf;
            double step = sweep / n;
            double k = 4.0 / 3.0 * Math.Tan(step / 4.0);
            for (int j = 0; j < n; j++)
            {
                double a = a0 + step * j, b = a0 + step * (j + 1);
                D atA = new D(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)), atB = new D(c.X + r * Math.Cos(b), c.Y + r * Math.Sin(b));
                D tanA = new D(-r * Math.Sin(a), r * Math.Cos(a)), tanB = new D(-r * Math.Sin(b), r * Math.Cos(b));
                path.CubicTo(atA.Add(tanA.Mul(k)).Vec(), atB.Sub(tanB.Mul(k)).Vec(), atB.Vec());
            }
        }

        // Segment and parameter at length `s` along a subpath.
        static int Locate(Sub sub, double s, out double t)
        {
            int n = sub.Segs.Count;
            int pp = 0;
            while (pp < sub.OutCum.Count && sub.OutCum[pp] <= s) pp++;
            int i = Math.Min(Math.Max(pp - 1, 0), Math.Max(n - 1, 0));
            t = i < n ? sub.Segs[i].TAt(s - (i < sub.OutCum.Count ? sub.OutCum[i] : 0.0)) : 0.0;
            return i;
        }

        // The on stretches `[a, b]` of a dash pattern along a subpath `total` long, in order (a dot
        // is a stretch with `a == b`); null past [`MAX_DASHES`]. The renderer's rule: the subpath
        // starts `offset` into the pattern, and positions are computed, not summed.
        static List<double[]> DashIntervals(float[] pattern, double offset, double total)
        {
            List<double[]> o = new List<double[]>();
            double period = 0.0;
            foreach (float x in pattern) period += (double)x;
            if (!(Fin(total) && total > 0.0 && Fin(period) && period > 0.0)) return o;
            double bas = -(Fin(offset) ? RemEuclid(offset, period) : 0.0);
            double[] starts = new double[pattern.Length];
            double acc = 0.0;
            for (int i = 0; i < pattern.Length; i++)
            {
                starts[i] = acc;
                acc += (double)pattern[i];
            }
            double periods = Math.Ceiling((total - bas) / period);
            if (!(Fin(periods) && periods * pattern.Length <= 4.0 * MaxDashes)) return null;
            long last = (long)Rs.Max(periods, 0.0);
            for (long k = 0; k <= last; k++)
            {
                double p0 = bas + k * period;
                for (int i = 0; i < pattern.Length; i++)
                {
                    double s = p0 + starts[i], len = (double)pattern[i];
                    if (s > total) return o;
                    double e = s + len;
                    if (i % 2 == 0 && (len > 0.0 ? e > 0.0 && s < total : s >= 0.0))
                    {
                        if (o.Count >= MaxDashes) return null;
                        o.Add(new[] { Rs.Max(s, 0.0), Rs.Min(e, total) });
                    }
                }
            }
            return o;
        }

        // The closed pieces that together cover the stroke of `path`: fill each non-zero and unite
        // them ([`unite`]). Null when the path has a non-finite point or the stroke would take more
        // than [`MAX_PIECES`] pieces. Empty when it draws nothing.
        public static List<Path> StrokePieces(Path path, StrokeShape shape) { return PiecesOf(path, shape, false); }

        static List<Path> PiecesOf(Path path, StrokeShape shape, bool closeAll)
        {
            double hw = (double)shape.HalfWidth;
            if (!(Fin(hw) && hw > 0.0)) return new List<Path>();
            List<Sub> subs = Subpaths(path, shape.ToLocal, closeAll);
            if (subs == null) return null;
            Builder b = new Builder { Shape = shape, Hw = hw };
            foreach (Sub sub in subs)
            {
                b.Subpath(sub);
                if (b.Over) return null;
            }
            return b.Pieces;
        }

        // The stroke of `path` as one filled outline of loops that don't overlap (even-odd and
        // non-zero fill it alike). Empty when the stroke draws nothing; null when it is too much to
        // outline at once.
        public static Path StrokeOutline(Path path, StrokeShape shape)
        {
            List<Path> pieces = StrokePieces(path, shape);
            if (pieces == null) return null;
            return Unite(pieces, ScaleFor(pieces, shape.HalfWidth));
        }

        // ----- unions -----------------------------------------------------------------------------------

        // The scale to unite at, so the planar map's snap distance is small beside `feature` (a half-
        // width or an offset) and coordinates still fit single precision.
        static float ScaleFor(IList<Path> paths, float feature)
        {
            float reach = 1f;
            foreach (Path p in paths)
            {
                Rect b = p.Bounds();
                if (!b.IsEmpty())
                    reach = Rs.Max(Rs.Max(Rs.Max(Rs.Max(reach, Math.Abs(b.Min.X)), Math.Abs(b.Min.Y)), Math.Abs(b.Max.X)), Math.Abs(b.Max.Y));
            }
            float wanted = Rs.IsFinite(feature) && feature > 0f ? Rs.Clamp(8f / feature, 16f, 256f) : 16f;
            // Keep scaled coordinates below 2^21: single precision still resolves 1/4 of a unit there.
            return Rs.Max(Rs.Min(wanted, 2097152f / reach), 1f);
        }

        static int Segments(Path p) { return p.Cmds.Count(c => c.Kind != PathKind.MoveTo); }

        // The area `pieces` cover together (each filled non-zero), as loops that don't overlap.
        // United at `scale` (see the module notes); pieces that don't touch are united apart. Null
        // when one tangle of pieces is too much for the planar map.
        public static Path Unite(IList<Path> pieces, float scale)
        {
            scale = Rs.IsFinite(scale) && scale >= 1f ? scale : 1f;
            Affine up = Affine.Scale(scale, scale);
            List<Path> scaled = pieces.Where(p => !p.IsEmpty()).Select(p => p.Transformed(up)).ToList();
            Path o = new Path();
            foreach (List<int> group in Clusters(scaled))
            {
                List<Path> members = group.Where(i => i < scaled.Count).Select(i => scaled[i]).ToList();
                Path u = UniteRun(members);
                if (u == null) return null;
                o.Cmds.AddRange(u.Cmds);
            }
            return o.Transformed(Affine.Scale(1f / scale, 1f / scale));
        }

        static int Find(int[] parent, int i)
        {
            while (i >= 0 && i < parent.Length)
            {
                int p = parent[i];
                if (p == i) break;
                int g = p < parent.Length ? parent[p] : p;
                parent[i] = g;
                i = g;
            }
            return i;
        }

        static int TotalCmp(float a, float b)
        {
            int x = BitConverter.ToInt32(BitConverter.GetBytes(a), 0), y = BitConverter.ToInt32(BitConverter.GetBytes(b), 0);
            x ^= (int)((uint)(x >> 31) >> 1);
            y ^= (int)((uint)(y >> 31) >> 1);
            return x.CompareTo(y);
        }

        // Pieces grouped by overlapping bounds (transitively), each group in its pieces' order.
        static List<List<int>> Clusters(List<Path> pieces)
        {
            float pad = Planar.Snap * 2f;
            Rect[] bounds = pieces.Select(p => p.Bounds().Inflate(pad)).ToArray();
            int[] parent = Enumerable.Range(0, pieces.Count).ToArray();
            // Sweep along x: a piece is compared with those whose bounds are still open.
            int[] order = Enumerable.Range(0, pieces.Count).OrderBy(i => bounds[i].Min.X, Comparer<float>.Create(TotalCmp)).ToArray();
            List<int> open = new List<int>();
            foreach (int i in order)
            {
                Rect bi = bounds[i];
                open.RemoveAll(j => !(bounds[j].Max.X >= bi.Min.X));
                foreach (int j in open)
                {
                    Rect bj = bounds[j];
                    if (bj.Min.Y <= bi.Max.Y && bi.Min.Y <= bj.Max.Y)
                    {
                        int a = Find(parent, i), b = Find(parent, j);
                        if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b);
                    }
                }
                open.Add(i);
            }
            List<List<int>> groups = new List<List<int>>(pieces.Count);
            for (int i = 0; i < pieces.Count; i++) groups.Add(new List<int>());
            for (int i = 0; i < pieces.Count; i++)
            {
                int root = Find(parent, i);
                if (root >= 0 && root < groups.Count) groups[root].Add(i);
            }
            groups.RemoveAll(g => g.Count == 0);
            return groups;
        }

        // The union of pieces that follow one another: all at once when few, else the union of the
        // unions of each half (what is inside a half's outline no longer takes part).
        static Path UniteRun(List<Path> pieces)
        {
            int total = 0;
            foreach (Path p in pieces) total += Segments(p);
            if (pieces.Count <= 1 || total <= UnionSegments)
                return Planar.Union(pieces.Select(p => new KeyValuePair<Path, FillRule>(p, FillRule.NonZero)).ToList());
            int half = pieces.Count / 2;
            Path a = UniteRun(pieces.GetRange(0, half));
            if (a == null) return null;
            Path b = UniteRun(pieces.GetRange(half, pieces.Count - half));
            if (b == null) return null;
            return Planar.Union(new[] { new KeyValuePair<Path, FillRule>(a, FillRule.EvenOdd), new KeyValuePair<Path, FillRule>(b, FillRule.EvenOdd) });
        }

        // `a` without what `b` covers (both loops that don't overlap, as the unions here are).
        static Path Subtract(Path a, Path b)
        {
            if (a.IsEmpty() || b.IsEmpty()) return a.Clone();
            Planar.Item[] items = { new Planar.Item(a, 0u, FillRule.EvenOdd, null), new Planar.Item(b, 1u, FillRule.EvenOdd, null) };
            Planar.Merged merged = Planar.Merge(items);
            if (merged == null) return null;
            Path o = new Path();
            foreach (Planar.Piece piece in merged.Fills)
                if (piece.Style == 0) o.Cmds.AddRange(piece.Path.Cmds);
            return o;
        }

        // ----- offsets ----------------------------------------------------------------------------------

        // The fill of `path` grown by `distance` (shrunk when negative), as loops that don't overlap.
        // Growing rounds corners; shrinking keeps them. Empty when nothing is left; null when it is
        // too much to work out at once.
        public static Path Offset(Path path, FillRule rule, float distance)
        {
            if (!Rs.IsFinite(distance)) return null;
            float scale = ScaleFor(new[] { path }, Math.Abs(distance));
            Offsetter o = Offsetter.New(path, rule, scale);
            return o == null ? null : o.At(distance);
        }

        // A fill ready to be offset several times: its outline as loops that don't overlap.
        sealed class Offsetter
        {
            public Path Clean;
            public float Scale;

            public static Offsetter New(Path path, FillRule rule, float scale)
            {
                Affine up = Affine.Scale(scale, scale);
                Path u = Planar.Union(new[] { new KeyValuePair<Path, FillRule>(path.Transformed(up), rule) });
                if (u == null) return null;
                return new Offsetter { Clean = u.Transformed(Affine.Scale(1f / scale, 1f / scale)), Scale = scale };
            }

            public Path At(float distance)
            {
                if (distance == 0f || Clean.IsEmpty()) return Clean.Clone();
                // The band within the distance of the boundary: the boundary stroked, round.
                List<Path> pieces = PiecesOf(Clean, StrokeShape.Round(Math.Abs(distance)), true);
                if (pieces == null) return null;
                if (distance > 0f)
                {
                    List<Path> all = new List<Path>(pieces.Count + 1);
                    all.Add(Clean.Clone());
                    all.AddRange(pieces);
                    return Unite(all, Scale);
                }
                Path band = Unite(pieces, Scale);
                if (band == null) return null;
                Affine up = Affine.Scale(Scale, Scale), down = Affine.Scale(1f / Scale, 1f / Scale);
                Path s = Subtract(Clean.Transformed(up), band.Transformed(up));
                return s == null ? null : s.Transformed(down);
            }
        }

        // Most steps [`soften`] makes.
        public const uint MaxSoftenSteps = 50;

        // A fill with a soft edge `distance` wide in `steps` bands: the core first, then each band
        // from the core outwards (the caller steps their alpha down). With `inset` the edge is taken
        // from the fill (the core is the fill shrunk by `distance`); otherwise it is added round it
        // (the core is the fill). Bands and core don't overlap; empty ones are kept in place so the
        // index tells the band. Null when it is too much to work out, or the params make no sense.
        public static List<Path> Soften(Path path, FillRule rule, float distance, uint steps, bool inset)
        {
            if (!(Rs.IsFinite(distance) && distance > 0f && steps >= 1 && steps <= MaxSoftenSteps)) return null;
            float step = distance / (float)steps;
            float scale = ScaleFor(new[] { path }, step);
            Offsetter fill = Offsetter.New(path, rule, scale);
            if (fill == null) return null;
            float bas = inset ? -distance : 0f;
            Affine up = Affine.Scale(scale, scale), down = Affine.Scale(1f / scale, 1f / scale);
            List<Path> o = new List<Path>((int)steps + 1);
            // The last band of an inset ends on the fill itself, exactly.
            Func<uint, Path> outline = i => inset && i == steps ? fill.Clean.Clone() : fill.At(bas + step * (float)i);
            Path inner = outline(0);
            if (inner == null) return null;
            o.Add(inner.Clone());
            for (uint i = 1; i <= steps; i++)
            {
                Path outer = outline(i);
                if (outer == null) return null;
                Path band = Subtract(outer.Transformed(up), inner.Transformed(up));
                if (band == null) return null;
                o.Add(band.Transformed(down));
                inner = outer;
            }
            return o;
        }
    }
}
