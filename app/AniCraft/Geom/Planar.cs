// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/planar.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Merge drawing (ADR 0031): what a layer's raw shapes become when they are drawn over each other.
    //
    // The shapes, bottom to top, are cut into a planar map:
    // - every segment is cut where it meets another (exact sub-curves by de Casteljau);
    // - points closer than [`SNAP`] become one vertex (anchors meet at their midpoint; a point that
    //   lands on a line goes onto it, and the line stays), and pieces that run along each other
    //   become one edge;
    // - each face of the map takes the fill of the topmost shape covering it (winding at a point
    //   inside the face).
    //
    // What comes out:
    // - faces of one fill that no visible stroke separates are one fill piece (the edges between
    //   them go);
    // - an edge shows the stroke of the topmost shape stroking it, unless a later shape's fill
    //   covers both of its sides;
    // - visible strokes are chained through points where exactly two of one style meet smoothly,
    //   so a crossing or a corner starts a new piece;
    // - consecutive pieces of one original segment are joined back into one exact sub-curve, and
    //   straight runs into one line.
    //
    // Styles are the caller's numbers: equal numbers are equal styles. Arithmetic is `f64` with no
    // platform maths (no `atan2`, `hypot` or fused ops), so results are the same everywhere.
    internal static class Planar
    {
        // Points this close (stage units) are one point, and edges this close one edge.
        public const float Snap = 0.2f;
        const double Tol = (double)Snap;
        // Subdivision stops when a curve's control points are this close to its chord.
        const double Flat = 1e-3;
        // Flattening tolerance for areas, containment and interior points.
        const double FlatFill = 0.01;
        // Most segments merged at once; beyond it [`merge`] declines.
        public const int MaxSegments = 20000;
        // Most candidate pairs looked at, and subdivision steps per pair.
        const int MaxPairs = 4000000;
        const uint PairBudget = 4096;
        // Strokes meeting at a sharper turn than this (cos 20 degrees) are separate pieces.
        const double SmoothCos = 0.94;

        // A shape going in: its path (in the common space), fill and stroke style numbers.
        internal sealed class Item
        {
            public Path Path;
            public uint? Fill;
            public FillRule FillRule;
            public uint? Stroke;
            public Item(Path path, uint? fill, FillRule fillRule, uint? stroke) { Path = path; Fill = fill; FillRule = fillRule; Stroke = stroke; }
        }

        // A shape coming out: one fill region or one stroke run, and the topmost item it came from.
        internal sealed class Piece
        {
            public uint Style;
            public Path Path;
            public int Item;
            // Inside the cutter ([`merge_cut`]); always false from [`merge`].
            public bool Inside;
            // For a stroke piece: the stretches of its items' paths it runs along, in order, each as
            // `[from, to]` in path positions (see [`Piece::position`]); `to < from` where it runs
            // backwards. What a width profile needs to follow its stroke into each piece (ADR 0093).
            // Empty for fills.
            public List<double[]> Spans = new List<double[]>();

            // A place on an item's path as a path position: `k + t` is parameter `t` along the segment
            // that command `k` draws (a `Close` draws the closing line).
            public static double Position(int cmd, double t) { return cmd + Rs.Clamp(t, 0.0, 1.0); }

            public override string ToString()
            {
                return "Piece { style: " + Style + ", item: " + Item + ", inside: " + Inside + ", spans: " + Spans.Count + ", path: " + Path.ToSvg() + " }";
            }
        }

        internal sealed class Merged
        {
            public List<Piece> Fills = new List<Piece>();
            public List<Piece> Strokes = new List<Piece>();
            public override string ToString()
            {
                return "Merged { fills: [" + string.Join(", ", Fills.Select(p => p.ToString()).ToArray()) + "], strokes: [" + string.Join(", ", Strokes.Select(p => p.ToString()).ToArray()) + "] }";
            }
        }

        // Merges `items` (bottom to top). Null when there is too much to merge at once.
        public static Merged Merge(IList<Item> items) { return MergeWith(items, null); }

        // [`merge`], also cutting everything along `cutter` (a closed outline that only cuts, such as
        // the Selection tool's marquee, ADR 0041): fills are split at its edges and stroke runs end
        // there, nothing of the cutter itself comes out, and each piece says whether it lies inside it.
        public static Merged MergeCut(IList<Item> items, Path cutter) { return MergeWith(items, cutter); }

        // The area `paths` cover together (each filled by its own rule), as one path of loops that
        // don't overlap: even-odd and non-zero fill it alike. Empty when they cover nothing; null
        // when there is too much to merge at once.
        public static Path Union(IList<KeyValuePair<Path, FillRule>> paths)
        {
            List<Item> items = paths.Select(p => new Item(p.Key, 0u, p.Value, null)).ToList();
            Merged merged = Merge(items);
            if (merged == null) return null;
            return Join(merged.Fills.Select(p => p.Path));
        }

        // The part of `subject` (filled by `rule`) inside `region` (filled even-odd, such as a
        // [`union`]): a boolean intersection, exact to [`SNAP`], as one path of loops that don't
        // overlap (ADR 0080: the Brush's Paint Selection and Paint Inside). Empty when they don't
        // overlap; null when there is too much to merge at once.
        public static Path Intersect(Path subject, FillRule rule, Path region)
        {
            Merged merged = MergeCut(new[] { new Item(subject, 0u, rule, null) }, region);
            if (merged == null) return null;
            return Join(merged.Fills.Where(p => p.Inside).Select(p => p.Path));
        }

        // Pieces' paths, one after another.
        static Path Join(IEnumerable<Path> pieces)
        {
            Path o = new Path();
            foreach (Path p in pieces) o.Cmds.AddRange(p.Cmds);
            return o;
        }

        // The item number the cutter's segments carry.
        const int Cutter = int.MaxValue;
        // A run with no one segment behind it.
        const int NoSrc = -1;

        static Merged MergeWith(IList<Item> items, Path cutter)
        {
            List<Seg> segs = Collect(items);
            if (segs == null) return null;
            if (cutter != null)
            {
                Item edge = new Item(cutter, null, FillRule.EvenOdd, 0u);
                List<Seg> cs = Collect(new[] { edge });
                if (cs == null) return null;
                foreach (Seg s in cs) { s.Item = Cutter; segs.Add(s); }
                if (segs.Count > MaxSegments) return null;
            }
            List<List<double>> splits = Cut(segs);
            if (splits == null) return null;
            Map map = Map.Build(segs, splits);
            Faces faces = map.FacesOf();
            // Snapping moves the pieces a little. Where two leave a crossing almost along each other,
            // that can make them cross again with no vertex there, and then the map's faces are not
            // the drawing's regions: a fill's inside reads as outside and the fill is dropped (#308,
            // a drawing vanishing under a new brush stroke). Such a map is refused, so the caller
            // keeps the artwork whole instead.
            return faces.Planar ? map.Output(items, segs, faces) : null;
        }

        // Rust's `f64::total_cmp`.
        static int TotalCmp(double a, double b)
        {
            long x = BitConverter.DoubleToInt64Bits(a), y = BitConverter.DoubleToInt64Bits(b);
            x ^= (long)((ulong)(x >> 63) >> 1);
            y ^= (long)((ulong)(y >> 63) >> 1);
            return x.CompareTo(y);
        }
        static readonly IComparer<double> TotalOrder = Comparer<double>.Create(TotalCmp);

        // ----- points and curves ------------------------------------------------------------------------

        internal struct P
        {
            public double X, Y;
            public P(double x, double y) { X = x; Y = y; }
            public static P Of(Vec2 v) { return new P((double)v.X, (double)v.Y); }
            public Vec2 ToVec2() { return new Vec2((float)X, (float)Y); }
            public P Add(P o) { return new P(X + o.X, Y + o.Y); }
            public P Sub(P o) { return new P(X - o.X, Y - o.Y); }
            public P Mul(double s) { return new P(X * s, Y * s); }
            public P Lerp(P o, double t) { return Add(o.Sub(this).Mul(t)); }
            public double Dot(P o) { return X * o.X + Y * o.Y; }
            public double Cross(P o) { return X * o.Y - Y * o.X; }
            public double Len() { return Math.Sqrt(Dot(this)); }
            public double Dist(P o) { return Sub(o).Len(); }
            public bool Finite() { return !double.IsNaN(X) && !double.IsInfinity(X) && !double.IsNaN(Y) && !double.IsInfinity(Y); }
        }

        // A cubic is four points; never changed in place.
        static P[] LineCubic(P a, P b) { return new[] { a, a.Lerp(b, 1.0 / 3.0), a.Lerp(b, 2.0 / 3.0), b }; }

        static P Eval(P[] c, double t)
        {
            P a = c[0].Lerp(c[1], t), b = c[1].Lerp(c[2], t), d = c[2].Lerp(c[3], t);
            P e = a.Lerp(b, t), f = b.Lerp(d, t);
            return e.Lerp(f, t);
        }

        static void Split(P[] c, double t, out P[] l, out P[] r)
        {
            P a = c[0].Lerp(c[1], t), b = c[1].Lerp(c[2], t), d = c[2].Lerp(c[3], t);
            P e = a.Lerp(b, t), f = b.Lerp(d, t);
            P m = e.Lerp(f, t);
            l = new[] { c[0], a, e, m };
            r = new[] { m, f, d, c[3] };
        }

        static P[] Reversed(P[] c) { return new[] { c[3], c[2], c[1], c[0] }; }

        // The part of `c` from `t0` to `t1` (reversed when `t1 < t0`).
        static P[] Sub(P[] c, double t0, double t1)
        {
            if (t1 < t0) return Reversed(Sub(c, t1, t0));
            P[] left, right;
            if (t1 >= 1.0) left = c;
            else Split(c, t1, out left, out right);
            if (t0 <= 0.0 || t1 <= 0.0) return left;
            P[] head, tail;
            Split(left, Rs.Clamp(t0 / t1, 0.0, 1.0), out head, out tail);
            return tail;
        }

        static void BBox(P[] c, out P lo, out P hi)
        {
            lo = c[0];
            hi = c[0];
            for (int i = 1; i < 4; i++)
            {
                P p = c[i];
                lo = new P(Rs.Min(lo.X, p.X), Rs.Min(lo.Y, p.Y));
                hi = new P(Rs.Max(hi.X, p.X), Rs.Max(hi.Y, p.Y));
            }
        }

        struct Box
        {
            public P Lo, Hi;
            public static Box Of(P[] c) { Box b; BBox(c, out b.Lo, out b.Hi); return b; }
        }

        static bool BoxesMeet(Box a, Box b, double pad)
        {
            return a.Lo.X <= b.Hi.X + pad && b.Lo.X <= a.Hi.X + pad && a.Lo.Y <= b.Hi.Y + pad && b.Lo.Y <= a.Hi.Y + pad;
        }

        // Farthest a control point is from the chord.
        static double Flatness(P[] c)
        {
            P d = c[3].Sub(c[0]);
            double l = d.Len();
            if (l < 1e-12) return Rs.Max(c[1].Dist(c[0]), c[2].Dist(c[0]));
            return Rs.Max(Math.Abs(d.Cross(c[1].Sub(c[0]))) / l, Math.Abs(d.Cross(c[2].Sub(c[0]))) / l);
        }

        static double HullLen(P[] c) { return c[0].Dist(c[1]) + c[1].Dist(c[2]) + c[2].Dist(c[3]); }

        // Points along `c` after its start, within [`FLAT_FILL`] of the curve.
        static void FlattenInto(P[] c, bool line, List<P> o)
        {
            if (line)
            {
                o.Add(c[3]);
                return;
            }
            double dd = Rs.Max(c[0].Sub(c[1].Mul(2.0)).Add(c[2]).Len(), c[1].Sub(c[2].Mul(2.0)).Add(c[3]).Len());
            double nf = Math.Ceiling(Math.Sqrt(0.75 * dd / FlatFill));
            int n = !double.IsNaN(nf) && !double.IsInfinity(nf) && nf >= 1.0 ? (nf >= 256.0 ? 256 : (int)nf) : 1;
            for (int i = 1; i <= n; i++) o.Add(Eval(c, (double)i / n));
        }

        // The parameter on `c` nearest `p`, and the distance.
        static double Nearest(P[] c, bool line, P p, out double dist)
        {
            if (line)
            {
                P d = c[3].Sub(c[0]);
                double l2 = d.Dot(d);
                double lt = l2 > 1e-24 ? Rs.Clamp(p.Sub(c[0]).Dot(d) / l2, 0.0, 1.0) : 0.0;
                dist = Eval(c, lt).Dist(p);
                return lt;
            }
            const int N = 32;
            double bt = 0.0, bd = double.PositiveInfinity;
            for (int i = 0; i <= N; i++)
            {
                double ti = (double)i / N;
                double di = Eval(c, ti).Dist(p);
                if (di < bd) { bt = ti; bd = di; }
            }
            // Golden-section search around the best sample.
            double lo = Rs.Max(bt - 1.0 / N, 0.0), hi = Rs.Min(bt + 1.0 / N, 1.0);
            const double G = 0.6180339887498948;
            for (int k = 0; k < 40; k++)
            {
                double m1 = hi - (hi - lo) * G, m2 = lo + (hi - lo) * G;
                if (Eval(c, m1).Dist(p) < Eval(c, m2).Dist(p)) hi = m2;
                else lo = m1;
            }
            double t = 0.5 * (lo + hi);
            double dt = Eval(c, t).Dist(p);
            if (dt < bd) { dist = dt; return t; }
            dist = bd;
            return bt;
        }

        // Where segments `a0->a1` and `b0->b1` cross, as fractions along each.
        static bool SegSeg(P a0, P a1, P b0, P b1, out double t, out double u)
        {
            t = 0.0;
            u = 0.0;
            P r = a1.Sub(a0), s = b1.Sub(b0);
            double d = r.Cross(s);
            if (Math.Abs(d) <= 1e-12 * Rs.Max(r.Len() * s.Len(), 1e-300)) return false;
            P q = b0.Sub(a0);
            double tt = q.Cross(s) / d, uu = q.Cross(r) / d;
            const double E = 1e-9;
            if (!(tt >= -E && tt <= 1.0 + E && uu >= -E && uu <= 1.0 + E)) return false;
            t = Rs.Clamp(tt, 0.0, 1.0);
            u = Rs.Clamp(uu, 0.0, 1.0);
            return true;
        }

        // ----- the segments going in --------------------------------------------------------------------

        internal sealed class Seg
        {
            public P[] C;
            public bool Line;
            public int Item;
            public bool Stroke;
            // Its ends as path positions on its item ([`Piece::position`]).
            public double[] Pos;

            // Path position of parameter `t`.
            public double At(double t) { return Pos[0] + (Pos[1] - Pos[0]) * t; }
        }

        static void PushSeg(List<Seg> segs, int item, P[] c, bool line, bool stroke, int kc)
        {
            if (!c.All(p => p.Finite()) || HullLen(c) <= 1e-9) return;
            double k = kc;
            // A segment that comes back to where it began (a loop) is two, so no edge is a loop.
            if (c[0].Dist(c[3]) < Tol && HullLen(c) > 2.0 * Tol)
            {
                P[] a, b;
                Split(c, 0.5, out a, out b);
                segs.Add(new Seg { C = a, Line = line, Item = item, Stroke = stroke, Pos = new[] { k, k + 0.5 } });
                segs.Add(new Seg { C = b, Line = line, Item = item, Stroke = stroke, Pos = new[] { k + 0.5, k + 1.0 } });
            }
            else
            {
                segs.Add(new Seg { C = c, Line = line, Item = item, Stroke = stroke, Pos = new[] { k, k + 1.0 } });
            }
        }

        static void CloseSeg(List<Seg> segs, int item, P last, P start, bool stroked, int k)
        {
            if (last.Dist(start) > 0.0) PushSeg(segs, item, LineCubic(last, start), true, stroked, k);
        }

        // Every segment of every item. A filled subpath left open gets its closing edge (unstroked).
        internal static List<Seg> Collect(IList<Item> items)
        {
            List<Seg> segs = new List<Seg>();
            for (int item = 0; item < items.Count; item++)
            {
                Item it = items[item];
                if (!it.Fill.HasValue && !it.Stroke.HasValue) continue;
                bool stroke = it.Stroke.HasValue;
                P start = new P(), last = new P();
                bool open = false, drawn = false;
                List<PathCmd> cmds = it.Path.Cmds;
                for (int k = 0; k < cmds.Count; k++)
                {
                    PathCmd cmd = cmds[k];
                    P[] to;
                    bool toLine;
                    switch (cmd.Kind)
                    {
                        case PathKind.MoveTo:
                            if (open && drawn && it.Fill.HasValue) CloseSeg(segs, item, last, start, false, k);
                            start = P.Of(cmd.P);
                            last = start;
                            open = true;
                            drawn = false;
                            continue;
                        case PathKind.Close:
                            if (open) CloseSeg(segs, item, last, start, stroke, k);
                            last = start;
                            open = false;
                            drawn = false;
                            continue;
                        case PathKind.LineTo:
                            to = LineCubic(last, P.Of(cmd.P));
                            toLine = true;
                            break;
                        case PathKind.QuadTo:
                            {
                                P q = P.Of(cmd.A), p = P.Of(cmd.P);
                                to = new[] { last, last.Lerp(q, 2.0 / 3.0), p.Lerp(q, 2.0 / 3.0), p };
                                toLine = false;
                                break;
                            }
                        default:
                            to = new[] { last, P.Of(cmd.A), P.Of(cmd.B), P.Of(cmd.P) };
                            toLine = false;
                            break;
                    }
                    PushSeg(segs, item, to, toLine, stroke, k);
                    last = to[3];
                    open = true;
                    drawn = true;
                }
                if (open && drawn && it.Fill.HasValue) CloseSeg(segs, item, last, start, false, cmds.Count);
                if (segs.Count > MaxSegments) return null;
            }
            return segs;
        }

        // Where each segment is cut: its parameters, sorted, with 0 and 1.
        static List<List<double>> Cut(List<Seg> segs)
        {
            List<List<double>> splits = new List<List<double>>(segs.Count);
            for (int i = 0; i < segs.Count; i++) splits.Add(new List<double> { 0.0, 1.0 });
            Box[] boxes = segs.Select(s => Box.Of(s.C)).ToArray();
            int[] order = Enumerable.Range(0, segs.Count).OrderBy(i => boxes[i].Lo.X, TotalOrder).ToArray();
            long pairs = 0;
            for (int k = 0; k < order.Length; k++)
            {
                int i = order[k];
                for (int m = k + 1; m < order.Length; m++)
                {
                    int j = order[m];
                    if (boxes[j].Lo.X > boxes[i].Hi.X + Tol) break;
                    if (!BoxesMeet(boxes[i], boxes[j], Tol)) continue;
                    pairs++;
                    if (pairs > MaxPairs) return null;
                    List<KeyValuePair<double, double>> hits = Meet(segs[i], segs[j]);
                    if (hits == null) return null;
                    foreach (KeyValuePair<double, double> h in hits)
                    {
                        splits[i].Add(h.Key);
                        splits[j].Add(h.Value);
                    }
                }
            }
            for (int i = 0; i < splits.Count; i++)
            {
                List<double> sorted = splits[i].OrderBy(x => x, TotalOrder).ToList();
                List<double> kept = new List<double>(sorted.Count);
                foreach (double x in sorted)
                {
                    if (kept.Count > 0 && Math.Abs(x - kept[kept.Count - 1]) < 1e-12) continue;
                    kept.Add(x);
                }
                splits[i] = kept;
            }
            return splits;
        }

        // Where two segments meet: crossings, ends lying on the other, and the ends of a stretch where
        // they run along each other. Null when the search ran out of steps (a crossing may be missed,
        // so the merge declines rather than leave it uncut).
        internal static List<KeyValuePair<double, double>> Meet(Seg a, Seg b)
        {
            List<KeyValuePair<double, double>> ends = new List<KeyValuePair<double, double>>();
            double d;
            double[] at = { 0.0, 1.0 };
            P[] ap = { a.C[0], a.C[3] };
            for (int i = 0; i < 2; i++)
            {
                double u = Nearest(b.C, b.Line, ap[i], out d);
                if (d < Tol) ends.Add(new KeyValuePair<double, double>(at[i], u));
            }
            P[] bp = { b.C[0], b.C[3] };
            for (int i = 0; i < 2; i++)
            {
                double t = Nearest(a.C, a.Line, bp[i], out d);
                if (d < Tol) ends.Add(new KeyValuePair<double, double>(t, at[i]));
            }
            if (ends.Count >= 2 && Coincide(a, b, ends)) return ends;
            List<KeyValuePair<double, double>> hits = new List<KeyValuePair<double, double>>();
            uint budget = PairBudget;
            Cross(a.C, 0.0, 1.0, b.C, 0.0, 1.0, 0, ref budget, hits);
            if (budget == 0) return null;
            List<KeyValuePair<double, double>> o = new List<KeyValuePair<double, double>>();
            foreach (KeyValuePair<double, double> h in ends.Concat(hits))
            {
                P p = Eval(a.C, h.Key);
                if (!o.Any(x => Eval(a.C, x.Key).Dist(p) < Tol)) o.Add(h);
            }
            return o;
        }

        // Whether `a` runs along `b` between the extreme ends that touch it.
        static bool Coincide(Seg a, Seg b, List<KeyValuePair<double, double>> ends)
        {
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (KeyValuePair<double, double> e in ends) { lo = Rs.Min(lo, e.Key); hi = Rs.Max(hi, e.Key); }
            if (Eval(a.C, lo).Dist(Eval(a.C, hi)) < Tol) return false;
            for (int k = 1; k <= 5; k++)
            {
                double d;
                Nearest(b.C, b.Line, Eval(a.C, lo + (hi - lo) * k / 6.0), out d);
                if (!(d < Tol)) return false;
            }
            return true;
        }

        static double Size(P[] c)
        {
            P lo, hi;
            BBox(c, out lo, out hi);
            return Rs.Max(hi.X - lo.X, hi.Y - lo.Y);
        }

        // Crossings by recursive subdivision (bounding boxes, then chords once both are flat).
        static void Cross(P[] a, double ra0, double ra1, P[] b, double rb0, double rb1, uint depth, ref uint budget, List<KeyValuePair<double, double>> o)
        {
            if (budget == 0 || !BoxesMeet(Box.Of(a), Box.Of(b), Flat)) return;
            budget--;
            bool fa = Flatness(a) <= Flat, fb = Flatness(b) <= Flat;
            if ((fa && fb) || depth >= 48)
            {
                double s, t;
                if (SegSeg(a[0], a[3], b[0], b[3], out s, out t)) o.Add(new KeyValuePair<double, double>(ra0 + s * (ra1 - ra0), rb0 + t * (rb1 - rb0)));
                return;
            }
            P[] l, r;
            if (!fa && (fb || Size(a) >= Size(b)))
            {
                Split(a, 0.5, out l, out r);
                double m = 0.5 * (ra0 + ra1);
                Cross(l, ra0, m, b, rb0, rb1, depth + 1, ref budget, o);
                Cross(r, m, ra1, b, rb0, rb1, depth + 1, ref budget, o);
            }
            else
            {
                Split(b, 0.5, out l, out r);
                double m = 0.5 * (rb0 + rb1);
                Cross(a, ra0, ra1, l, rb0, m, depth + 1, ref budget, o);
                Cross(a, ra0, ra1, r, m, rb1, depth + 1, ref budget, o);
            }
        }

        // ----- the planar map ---------------------------------------------------------------------------

        sealed class Edge
        {
            public P[] C;
            public bool Line;
            public int[] V;
            // The segment it is part of, and where along it.
            public int Src;
            public double[] T;
            // Items stroking it.
            public List<int> Strokes;
        }

        // A grid cell key.
        struct Cell : IEquatable<Cell>
        {
            public long X, Y;
            public Cell(long x, long y) { X = x; Y = y; }
            public bool Equals(Cell o) { return X == o.X && Y == o.Y; }
            public override bool Equals(object o) { return o is Cell && Equals((Cell)o); }
            public override int GetHashCode() { return (X * 73856093L ^ Y * 19349663L).GetHashCode(); }
        }

        // Greedy clustering: a point joins the nearest vertex whose first point is within [`TOL`].
        sealed class Verts
        {
            public List<P> Pts = new List<P>();
            public Dictionary<Cell, List<int>> Grid = new Dictionary<Cell, List<int>>();

            static long SatAdd(long a, long b)
            {
                if (b > 0 && a > long.MaxValue - b) return long.MaxValue;
                if (b < 0 && a < long.MinValue - b) return long.MinValue;
                return a + b;
            }

            public static Cell CellOf(P p) { return new Cell(Rs.ToLong(Math.Floor(p.X / Tol)), Rs.ToLong(Math.Floor(p.Y / Tol))); }

            public int At(P p)
            {
                Cell c = CellOf(p);
                double bestD = 0.0;
                int best = -1;
                for (long dx = -1; dx <= 1; dx++)
                {
                    for (long dy = -1; dy <= 1; dy++)
                    {
                        List<int> list;
                        if (!Grid.TryGetValue(new Cell(SatAdd(c.X, dx), SatAdd(c.Y, dy)), out list)) continue;
                        foreach (int i in list)
                        {
                            double d = Pts[i].Dist(p);
                            if (d < Tol && (best < 0 || d < bestD)) { bestD = d; best = i; }
                        }
                    }
                }
                if (best >= 0) return best;
                Pts.Add(p);
                List<int> cell;
                if (!Grid.TryGetValue(c, out cell)) { cell = new List<int>(); Grid[c] = cell; }
                cell.Add(Pts.Count - 1);
                return Pts.Count - 1;
            }
        }

        // What fell into one vertex, to decide where it goes (issue #42: anchor points closer than
        // [`SNAP`] meet at their midpoint; a point that lands on a line goes onto it, and the line stays).
        sealed class Cluster
        {
            // A point inside a segment, away from its ends (where an end lies on a line, or lines
            // cross): the vertex stays there.
            public P? OnLine;
            // Segment ends, each position once.
            public List<P> Ends = new List<P>();

            public void Add(P p, bool end, bool onLine)
            {
                if (onLine)
                {
                    if (!OnLine.HasValue) OnLine = p;
                }
                else if (end && !Ends.Any(q => q.Dist(p) < 1e-9) && Ends.Count < 64)
                {
                    Ends.Add(p);
                }
            }

            public P Place(P seed)
            {
                if (OnLine.HasValue) return OnLine.Value;
                if (Ends.Count == 0) return seed;
                double n = Ends.Count;
                P sum = new P();
                foreach (P p in Ends) sum = sum.Add(p);
                return sum.Mul(1.0 / n);
            }
        }

        // `c` with its ends moved to `a` and `b` (the handles move with them).
        static P[] Pinned(P[] c, bool line, P a, P b)
        {
            if (line) return LineCubic(a, b);
            return new[] { a, c[1].Add(a.Sub(c[0])), c[2].Add(b.Sub(c[3])), b };
        }

        sealed class Faces
        {
            // -1 where a half bounds no face.
            public int[] FaceOfHalf;
            // A point inside each face.
            public List<P?> Samples;
            // The map can be drawn in the plane as it is, so its faces are the drawing's regions.
            public bool Planar;
        }

        // One half of an edge: `2 * edge` runs `v[0] -> v[1]`, `2 * edge + 1` back.
        sealed class Map
        {
            public List<P> Verts;
            public List<Edge> Edges;
            // Outgoing halves of each vertex, counter-clockwise.
            public List<List<int>> Around;
            // Where each half sits in its origin's `around`.
            public int[] Slot;

            public static Map Build(List<Seg> segs, List<List<double>> splits)
            {
                Verts vs = new Verts();
                // Every cut point into a vertex first, then each vertex placed (see `Cluster`), so the
                // pieces are pinned to where their vertices end up.
                List<Cluster> clusters = new List<Cluster>();
                List<List<int>> ids = new List<List<int>>(segs.Count);
                for (int si = 0; si < segs.Count; si++)
                {
                    Seg s = segs[si];
                    List<double> ts = splits[si];
                    List<int> row = new List<int>(ts.Count);
                    foreach (double t in ts)
                    {
                        bool end = t <= 0.0 || t >= 1.0;
                        P p = t <= 0.0 ? s.C[0] : t >= 1.0 ? s.C[3] : Eval(s.C, t);
                        int v = vs.At(p);
                        while (clusters.Count <= v) clusters.Add(new Cluster());
                        bool onLine = !end && p.Dist(s.C[0]) >= Tol && p.Dist(s.C[3]) >= Tol;
                        clusters[v].Add(p, end, onLine);
                        row.Add(v);
                    }
                    ids.Add(row);
                }
                for (int i = 0; i < vs.Pts.Count && i < clusters.Count; i++) vs.Pts[i] = clusters[i].Place(vs.Pts[i]);
                List<Edge> edges = new List<Edge>();
                Dictionary<long, List<int>> byEnds = new Dictionary<long, List<int>>();
                for (int si = 0; si < segs.Count; si++)
                {
                    Seg s = segs[si];
                    List<double> ts = splits[si];
                    List<int> row = ids[si];
                    for (int w = 0; w + 1 < ts.Count; w++)
                    {
                        double t0 = ts[w], t1 = ts[w + 1];
                        P[] c = Sub(s.C, t0, t1);
                        int a = row[w], b = row[w + 1];
                        if (a == b) continue; // shorter than SNAP (longer loops were halved when collected)
                        c = Pinned(c, s.Line, vs.Pts[a], vs.Pts[b]);
                        long key = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
                        List<int> strokes = s.Stroke ? new List<int> { s.Item } : new List<int>();
                        // Pieces that run along each other are one edge, stroked by all of them.
                        int same = -1;
                        List<int> list;
                        if (byEnds.TryGetValue(key, out list))
                        {
                            foreach (int e in list)
                            {
                                bool all = true;
                                for (int k = 1; k <= 3 && all; k++)
                                {
                                    double d;
                                    Nearest(edges[e].C, edges[e].Line, Eval(c, k / 4.0), out d);
                                    all = d < Tol;
                                }
                                if (all) { same = e; break; }
                            }
                        }
                        if (same >= 0)
                        {
                            foreach (int i in strokes)
                                if (!edges[same].Strokes.Contains(i)) edges[same].Strokes.Add(i);
                        }
                        else
                        {
                            if (list == null) { list = new List<int>(); byEnds[key] = list; }
                            list.Add(edges.Count);
                            edges.Add(new Edge { C = c, Line = s.Line, V = new[] { a, b }, Src = si, T = new[] { t0, t1 }, Strokes = strokes });
                        }
                    }
                }
                Map map = new Map { Verts = vs.Pts, Edges = edges };
                map.SortAround();
                return map;
            }

            public int Origin(int h) { return Edges[h / 2].V[h % 2]; }
            public int Dest(int h) { return Edges[h / 2].V[1 - h % 2]; }
            // The half's curve, in its direction.
            public P[] Curve(int h)
            {
                P[] c = Edges[h / 2].C;
                return h % 2 == 0 ? c : Reversed(c);
            }
            // The next half round the face on this half's left.
            public int Next(int h)
            {
                int t = h ^ 1;
                List<int> list = Around[Origin(t)];
                int i = Slot[t];
                return list[(i + list.Count - 1) % list.Count];
            }

            // Orders each vertex's outgoing halves by angle, by where each first gets to a small
            // circle round the vertex (so curves leaving along one tangent still sort by how they bend).
            void SortAround()
            {
                List<List<int>> around = new List<List<int>>(Verts.Count);
                for (int v = 0; v < Verts.Count; v++) around.Add(new List<int>());
                for (int h = 0; h < Edges.Count * 2; h++) around[Origin(h)].Add(h);
                int[] slot = new int[Edges.Count * 2];
                for (int v = 0; v < around.Count; v++)
                {
                    List<int> list = around[v];
                    P o = Verts[v];
                    double r = double.PositiveInfinity;
                    foreach (int h in list)
                    {
                        P[] c = Curve(h);
                        double reach = 0.0;
                        for (int k = 1; k <= 16; k++) reach = Rs.Max(reach, Eval(c, k / 16.0).Dist(o));
                        r = Rs.Min(r, reach);
                    }
                    r *= 0.5;
                    List<KeyValuePair<int, P>> dirs = list.Select(h => new KeyValuePair<int, P>(h, AtRadius(Curve(h), o, r).Sub(o))).ToList();
                    List<int> sorted = dirs.OrderBy(d => d.Value, Comparer<P>.Create(AngleCmp)).Select(d => d.Key).ToList();
                    around[v] = sorted;
                    for (int i = 0; i < sorted.Count; i++) slot[sorted[i]] = i;
                }
                Around = around;
                Slot = slot;
            }

            // Faces: every cycle of halves, its polygon and signed area; which face each half bounds.
            public Faces FacesOf()
            {
                int n = Edges.Count * 2;
                int[] cycleOf = new int[n];
                for (int i = 0; i < n; i++) cycleOf[i] = -1;
                List<List<int>> cycles = new List<List<int>>();
                for (int h0 = 0; h0 < n; h0++)
                {
                    if (cycleOf[h0] != -1) continue;
                    List<int> cyc = new List<int>();
                    int h = h0;
                    while (cycleOf[h] == -1 && cyc.Count <= n)
                    {
                        cycleOf[h] = cycles.Count;
                        cyc.Add(h);
                        h = Next(h);
                    }
                    cycles.Add(cyc);
                }
                List<List<P>> polys = cycles.Select(c => Polygon(c)).ToList();
                double[] area = polys.Select(p => SignedArea(p)).ToArray();
                // Components, to find which face holds each component's outside.
                Dsu comp = new Dsu(Verts.Count);
                foreach (Edge e in Edges) comp.Union(e.V[0], e.V[1]);
                int[] roots = comp.Roots();
                int[] comps = cycles.Select(c => c.Count > 0 && Origin(c[0]) < roots.Length ? roots[Origin(c[0])] : -1).ToArray();
                int[] faceOfCycle = new int[cycles.Count];
                for (int i = 0; i < faceOfCycle.Length; i++) faceOfCycle[i] = -1;
                List<List<int>> faces = new List<List<int>>();
                for (int i = 0; i < area.Length; i++)
                {
                    if (area[i] > 0.0)
                    {
                        faceOfCycle[i] = faces.Count;
                        faces.Add(new List<int> { i });
                    }
                }
                for (int i = 0; i < cycles.Count; i++)
                {
                    if (area[i] > 0.0) continue;
                    if (cycles[i].Count == 0) continue;
                    P p = Verts[Origin(cycles[i][0])];
                    int holder = -1;
                    for (int j = 0; j < cycles.Count; j++)
                    {
                        if (!(area[j] > 0.0 && comps[j] != comps[i] && Inside(polys[j], p))) continue;
                        if (holder < 0 || TotalCmp(area[j], area[holder]) < 0) holder = j;
                    }
                    if (holder >= 0 && faceOfCycle[holder] >= 0)
                    {
                        int f = faceOfCycle[holder];
                        faceOfCycle[i] = f;
                        faces[f].Add(i);
                    }
                }
                int[] faceOfHalf = cycleOf.Select(c => c >= 0 && c < faceOfCycle.Length ? faceOfCycle[c] : -1).ToArray();
                List<P?> samples = faces.Select(f => InteriorPoint(f.Select(c => polys[c]).ToList())).ToList();
                // Euler's formula, one connected part at a time: vertices - edges + cycles = 2 exactly
                // when the halves round each vertex are in an order a drawing in the plane can have.
                Dictionary<int, long> euler = new Dictionary<int, long>();
                for (int v = 0; v < Around.Count; v++)
                {
                    if (Around[v].Count > 0 && v < roots.Length) Bump(euler, roots[v], 1);
                }
                foreach (Edge e in Edges)
                {
                    if (e.V[0] < roots.Length) Bump(euler, roots[e.V[0]], -1);
                }
                foreach (int c in comps) Bump(euler, c, 1);
                bool planar = euler.Values.All(x => x == 2);
                return new Faces { FaceOfHalf = faceOfHalf, Samples = samples, Planar = planar };
            }

            static void Bump(Dictionary<int, long> d, int k, long by)
            {
                long v;
                d.TryGetValue(k, out v);
                d[k] = v + by;
            }

            List<P> Polygon(List<int> cycle)
            {
                List<P> pts = new List<P>();
                if (cycle.Count > 0) pts.Add(Verts[Origin(cycle[0])]);
                foreach (int h in cycle) FlattenInto(Curve(h), Edges[h / 2].Line, pts);
                return pts;
            }

            sealed class Top
            {
                public uint Style;
                public int Item;
                public bool Inside;
            }

            public Merged Output(IList<Item> items, List<Seg> segs, Faces faces)
            {
                int[] faceOfHalf = faces.FaceOfHalf;
                List<P?> samples = faces.Samples;
                Func<int, int> face = h => h >= 0 && h < faceOfHalf.Length ? faceOfHalf[h] : -1;
                // Which fill items cover each face, bottom to top.
                List<Region> regions = Enumerable.Range(0, items.Count).Select(i => new Region(segs, i, items[i].Fill.HasValue)).ToList();
                List<List<int>> covers = samples.Select(s => s.HasValue
                    ? Enumerable.Range(0, items.Count).Where(i => regions[i].Covers(s.Value, items[i].FillRule)).ToList()
                    : new List<int>()).ToList();
                // The topmost fill of a face: its style, and the item (-1 for none).
                Func<int, int> fillItem = f =>
                {
                    if (covers[f].Count == 0) return -1;
                    int i = covers[f][covers[f].Count - 1];
                    return items[i].Fill.HasValue ? i : -1;
                };
                // An edge's stroke shows unless a later fill covers both its sides.
                int[] strokeOf = new int[Edges.Count];
                for (int e = 0; e < Edges.Count; e++)
                {
                    int z = -1;
                    foreach (int i in Edges[e].Strokes)
                        if (i < items.Count && i > z) z = i;
                    if (z < 0) { strokeOf[e] = -1; continue; }
                    int l = face(2 * e), r = face(2 * e + 1);
                    bool hidden = l >= 0 && r >= 0 && covers[l].Any(i => i > z && covers[r].Contains(i));
                    strokeOf[e] = hidden ? -1 : z;
                }
                // The cutter's edges divide like a stroke that never shows.
                bool[] cutEdge = Edges.Select(e => e.Strokes.Contains(Cutter)).ToArray();
                Region cutter = new Region(segs, Cutter, cutEdge.Contains(true));
                // Faces of one fill with no stroke between them are one region.
                Dsu group = new Dsu(samples.Count);
                for (int e = 0; e < strokeOf.Length; e++)
                {
                    int l = face(2 * e), r = face(2 * e + 1);
                    if (strokeOf[e] >= 0 || cutEdge[e] || l < 0 || r < 0 || l == r) continue;
                    int fl = fillItem(l), fr = fillItem(r);
                    if (fl >= 0 && fr >= 0 && items[fl].Fill.Value == items[fr].Fill.Value) group.Union(l, r);
                }
                int[] roots = group.Roots();
                Func<int, int> gid = f => f >= 0 && fillItem(f) >= 0 && f < roots.Length ? roots[f] : -1;
                // Each region's style and topmost item, and whether it is inside the cutter (the
                // cutter's edges bound every region, so one sample tells).
                Dictionary<int, Top> top = new Dictionary<int, Top>();
                for (int f = 0; f < samples.Count; f++)
                {
                    int g = gid(f), item = fillItem(f);
                    if (g < 0 || item < 0) continue;
                    bool inside = samples[f].HasValue && cutter.Covers(samples[f].Value, FillRule.EvenOdd);
                    Top t;
                    if (!top.TryGetValue(g, out t)) { t = new Top { Style = items[item].Fill.Value, Item = item, Inside = inside }; top[g] = t; }
                    t.Item = Math.Max(t.Item, item);
                }
                Merged o = new Merged();
                Dictionary<int, int> pieceOf = new Dictionary<int, int>();
                bool[] done = new bool[Edges.Count * 2];
                for (int h0 = 0; h0 < Edges.Count * 2; h0++)
                {
                    int g = gid(face(h0));
                    if (g < 0) continue;
                    if (done[h0] || gid(face(h0 ^ 1)) == g) continue;
                    // One boundary loop of the region: round each vertex past the edges inside it.
                    List<int> halves = new List<int>();
                    int h = h0;
                    while (!done[h] && halves.Count <= done.Length)
                    {
                        done[h] = true;
                        halves.Add(h);
                        int nx = Next(h);
                        int guard = 0;
                        while (gid(face(nx ^ 1)) == g && guard <= done.Length)
                        {
                            nx = Next(nx ^ 1);
                            guard++;
                        }
                        h = nx;
                    }
                    List<double[]> unused;
                    Path path = EmitSpans(halves, true, segs, out unused);
                    int pi;
                    if (pieceOf.TryGetValue(g, out pi))
                    {
                        o.Fills[pi].Path.Cmds.AddRange(path.Cmds);
                    }
                    else
                    {
                        Top t;
                        if (!top.TryGetValue(g, out t)) t = new Top();
                        pieceOf[g] = o.Fills.Count;
                        o.Fills.Add(new Piece { Style = t.Style, Path = path, Item = t.Item, Inside = t.Inside });
                    }
                }
                Strokes(items, strokeOf, cutEdge, cutter, segs, o);
                return o;
            }

            // Visible strokes, chained through vertices where exactly two of one style meet smoothly
            // (and never across the cutter).
            void Strokes(IList<Item> items, int[] strokeOf, bool[] cutEdge, Region cutter, List<Seg> segs, Merged o)
            {
                Func<int, uint?> style = e => strokeOf[e] >= 0 ? items[strokeOf[e]].Stroke : null;
                List<List<int>> shown = Around.Select(l => l.Where(h => style(h / 2).HasValue).ToList()).ToList();
                bool[] onCut = Around.Select(l => l.Any(h => cutEdge[h / 2])).ToArray();
                // The half that carries on from `h` at its end, or -1 where the run ends.
                Func<int, int> carry = h =>
                {
                    int v = Dest(h);
                    List<int> list = shown[v];
                    if (list.Count != 2 || onCut[v]) return -1;
                    int n = -1;
                    foreach (int x in list) if (x != (h ^ 1)) { n = x; break; }
                    if (n < 0) return -1;
                    P din = Tangent(Reversed(Curve(h))).Mul(-1.0), dout = Tangent(Curve(n));
                    bool ok = n / 2 != h / 2 && style(n / 2) == style(h / 2) && din.Dot(dout) >= SmoothCos * din.Len() * dout.Len();
                    return ok ? n : -1;
                };
                bool[] seen = new bool[Edges.Count];
                for (int e = 0; e < Edges.Count; e++)
                {
                    uint? st = style(e);
                    if (!st.HasValue) continue;
                    if (seen[e]) continue;
                    // Back up to where the run starts (or all the way round a loop).
                    int start = 2 * e;
                    bool closed = false;
                    int steps = 0;
                    for (int p = carry(start ^ 1); p >= 0; p = carry(start ^ 1))
                    {
                        start = p ^ 1;
                        steps++;
                        if (start / 2 == e || steps > Edges.Count)
                        {
                            closed = start / 2 == e;
                            break;
                        }
                    }
                    List<int> halves = new List<int> { start };
                    seen[start / 2] = true;
                    int h = start;
                    for (int n = carry(h); n >= 0; n = carry(h))
                    {
                        if (seen[n / 2]) break;
                        seen[n / 2] = true;
                        halves.Add(n);
                        h = n;
                    }
                    int item = 0;
                    bool any = false;
                    foreach (int x in halves)
                        if (strokeOf[x / 2] >= 0) { item = any ? Math.Max(item, strokeOf[x / 2]) : strokeOf[x / 2]; any = true; }
                    // A run along the cutter's edge counts as inside it.
                    bool inside = halves.Any(x => cutEdge[x / 2]) || (halves.Count > 0 && cutter.Covers(Eval(Curve(halves[halves.Count / 2]), 0.5), FillRule.EvenOdd));
                    List<double[]> spans;
                    Path path = EmitSpans(halves, closed, segs, out spans);
                    o.Strokes.Add(new Piece { Style = st.Value, Path = path, Item = item, Inside = inside, Spans = spans });
                }
            }

            // A subpath along `halves`: pieces of one segment joined back, straight runs made one line,
            // with the stretches of the items' paths the subpath runs along.
            Path EmitSpans(List<int> halves, bool closed, List<Seg> segs, out List<double[]> spans)
            {
                List<Run> runs = new List<Run>();
                foreach (int h in halves)
                {
                    Edge e = Edges[h / 2];
                    double t0 = h % 2 == 0 ? e.T[0] : e.T[1], t1 = h % 2 == 0 ? e.T[1] : e.T[0];
                    List<double[]> sp = new List<double[]>();
                    if (e.Src >= 0 && e.Src < segs.Count) sp.Add(new[] { segs[e.Src].At(t0), segs[e.Src].At(t1) });
                    Run run = new Run { C = Curve(h), Line = e.Line, Src = e.Src, T = new[] { t0, t1 }, Spans = sp };
                    Run j = runs.Count > 0 ? runs[runs.Count - 1].Join(run, segs) : null;
                    if (j != null) runs[runs.Count - 1] = j;
                    else runs.Add(run);
                }
                if (closed && runs.Count > 1)
                {
                    Run j = runs[runs.Count - 1].Join(runs[0], segs);
                    if (j != null)
                    {
                        runs[0] = j;
                        runs.RemoveAt(runs.Count - 1);
                    }
                }
                Path path = new Path();
                if (runs.Count > 0) path.MoveTo(runs[0].C[0].ToVec2());
                foreach (Run r in runs)
                {
                    if (r.Line) path.LineTo(r.C[3].ToVec2());
                    else path.CubicTo(r.C[1].ToVec2(), r.C[2].ToVec2(), r.C[3].ToVec2());
                }
                if (closed && runs.Count > 0) path.Close();
                spans = new List<double[]>();
                foreach (Run r in runs)
                    foreach (double[] s in r.Spans) PushSpan(spans, s);
                return path;
            }
        }

        // Adds `sp` to `spans`, extending the last one when `sp` carries straight on from it.
        static void PushSpan(List<double[]> spans, double[] sp)
        {
            if (spans.Count > 0)
            {
                double[] last = spans[spans.Count - 1];
                if (Math.Abs(last[1] - sp[0]) < 1e-9 && (last[1] >= last[0]) == (sp[1] >= sp[0]))
                {
                    spans[spans.Count - 1] = new[] { last[0], sp[1] };
                    return;
                }
            }
            spans.Add(new[] { sp[0], sp[1] });
        }

        // Two runs' spans, one after the other.
        static List<double[]> Joined(List<double[]> a, List<double[]> b)
        {
            List<double[]> o = a.Select(s => new[] { s[0], s[1] }).ToList();
            foreach (double[] sp in b) PushSpan(o, sp);
            return o;
        }

        // A run of output: a curve and the segment stretch it came from.
        sealed class Run
        {
            public P[] C;
            public bool Line;
            public int Src;
            public double[] T;
            // The stretches of item paths it covers ([`Piece::spans`]).
            public List<double[]> Spans;

            static bool Forward(Run r) { return r.T[1] > r.T[0]; }

            // `this` then `o` as one run: the same segment's next stretch, or a straight continuation.
            public Run Join(Run o, List<Seg> segs)
            {
                if (Src == o.Src && T[1] == o.T[0] && Forward(this) == Forward(o) && Src != NoSrc)
                {
                    if (Src < 0 || Src >= segs.Count) return null;
                    Seg s = segs[Src];
                    P[] c = Pinned(Sub(s.C, T[0], o.T[1]), Line, C[0], o.C[3]);
                    return new Run { C = c, Line = Line, Src = Src, T = new[] { T[0], o.T[1] }, Spans = Joined(Spans, o.Spans) };
                }
                if (Line && o.Line)
                {
                    P a = C[0], b = C[3], cc = o.C[3];
                    P d = cc.Sub(a);
                    double l = d.Len();
                    if (l > 1e-9 && Math.Abs(d.Cross(b.Sub(a)) / l) < 0.01 && d.Dot(b.Sub(a)) > 0.0 && d.Dot(cc.Sub(b)) > 0.0)
                        return new Run { C = LineCubic(a, cc), Line = true, Src = NoSrc, T = new[] { 0.0, 0.0 }, Spans = Joined(Spans, o.Spans) };
                }
                return null;
            }
        }

        // The direction a curve leaves its start.
        static P Tangent(P[] c)
        {
            for (int i = 1; i < 4; i++)
            {
                P d = c[i].Sub(c[0]);
                if (d.Len() > 1e-9) return d;
            }
            return new P();
        }

        // Where the curve (leaving `o`) first gets `r` away from `o`.
        static P AtRadius(P[] c, P o, double r)
        {
            const int N = 64;
            double prev = 0.0;
            for (int i = 1; i <= N; i++)
            {
                double t = (double)i / N;
                if (Eval(c, t).Dist(o) >= r)
                {
                    double lo = prev, hi = t;
                    for (int k = 0; k < 30; k++)
                    {
                        double m = 0.5 * (lo + hi);
                        if (Eval(c, m).Dist(o) >= r) hi = m;
                        else lo = m;
                    }
                    return Eval(c, hi);
                }
                prev = t;
            }
            return c[3];
        }

        // Orders directions counter-clockwise from +x, exactly (no trigonometry).
        static int AngleCmp(P a, P b)
        {
            int ha = (a.Y > 0.0 || (a.Y == 0.0 && a.X > 0.0)) ? 0 : 1;
            int hb = (b.Y > 0.0 || (b.Y == 0.0 && b.X > 0.0)) ? 0 : 1;
            if (ha != hb) return ha.CompareTo(hb);
            return TotalCmp(0.0, a.Cross(b));
        }

        static double SignedArea(List<P> pts)
        {
            int n = pts.Count;
            double s = 0.0;
            for (int i = 0; i < n; i++) s += pts[i].Cross(pts[(i + 1) % n]);
            return s * 0.5;
        }

        static bool Inside(List<P> poly, P p)
        {
            int n = poly.Count;
            bool c = false;
            for (int i = 0; i < n; i++)
            {
                P a = poly[i], b = poly[(i + 1) % n];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < a.X + (p.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y)) c = !c;
            }
            return c;
        }

        // A point well inside the region the polygons bound (even-odd): the middle of the widest span
        // along a few horizontal lines.
        static P? InteriorPoint(List<List<P>> polys)
        {
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (List<P> poly in polys)
                foreach (P p in poly) { lo = Rs.Min(lo, p.Y); hi = Rs.Max(hi, p.Y); }
            double bestW = 0.0;
            P? best = null;
            for (int k = 1; k <= 9; k++)
            {
                double y = lo + (hi - lo) * k / 10.0;
                List<double> xs = new List<double>();
                foreach (List<P> poly in polys)
                {
                    int n = poly.Count;
                    for (int i = 0; i < n; i++)
                    {
                        P a = poly[i], b = poly[(i + 1) % n];
                        if ((a.Y > y) != (b.Y > y)) xs.Add(a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                    }
                }
                xs = xs.OrderBy(x => x, TotalOrder).ToList();
                for (int i = 0; i + 1 < xs.Count; i += 2)
                {
                    double x0 = xs[i], x1 = xs[i + 1];
                    double width = x1 - x0;
                    if (width > 1e-6 && (!best.HasValue || width > bestW))
                    {
                        bestW = width;
                        best = new P(0.5 * (x0 + x1), y);
                    }
                }
            }
            return best;
        }

        // One item's fill outline, flattened, for winding tests.
        sealed class Region
        {
            List<P> la = new List<P>(), lb = new List<P>();
            P lo, hi;

            public Region(List<Seg> segs, int item, bool filled)
            {
                lo = new P(double.PositiveInfinity, double.PositiveInfinity);
                hi = new P(double.NegativeInfinity, double.NegativeInfinity);
                if (!filled) return;
                foreach (Seg s in segs)
                {
                    if (s.Item != item) continue;
                    List<P> pts = new List<P> { s.C[0] };
                    FlattenInto(s.C, s.Line, pts);
                    for (int i = 0; i + 1 < pts.Count; i++) { la.Add(pts[i]); lb.Add(pts[i + 1]); }
                    P a, b;
                    BBox(s.C, out a, out b);
                    lo = new P(Rs.Min(lo.X, a.X), Rs.Min(lo.Y, a.Y));
                    hi = new P(Rs.Max(hi.X, b.X), Rs.Max(hi.Y, b.Y));
                }
            }

            public bool Covers(P p, FillRule rule)
            {
                if (la.Count == 0 || p.X < lo.X || p.X > hi.X || p.Y < lo.Y || p.Y > hi.Y) return false;
                int w = 0;
                for (int i = 0; i < la.Count; i++)
                {
                    P a = la[i], b = lb[i];
                    if (a.Y <= p.Y)
                    {
                        if (b.Y > p.Y && b.Sub(a).Cross(p.Sub(a)) > 0.0) w++;
                    }
                    else if (b.Y <= p.Y && b.Sub(a).Cross(p.Sub(a)) < 0.0)
                    {
                        w--;
                    }
                }
                return rule == FillRule.NonZero ? w != 0 : w % 2 != 0;
            }
        }

        // Union-find (path halving; the smaller index is the root).
        sealed class Dsu
        {
            readonly int[] p;
            public Dsu(int n) { p = new int[n]; for (int i = 0; i < n; i++) p[i] = i; }
            public int Find(int i)
            {
                while (i >= 0 && i < p.Length)
                {
                    int q = p[i];
                    if (q == i) break;
                    int gp = q < p.Length ? p[q] : q;
                    p[i] = gp;
                    i = gp;
                }
                return i;
            }
            public void Union(int a, int b)
            {
                int ra = Find(a), rb = Find(b);
                if (ra != rb)
                {
                    int hiR = Math.Max(ra, rb);
                    if (hiR >= 0 && hiR < p.Length) p[hiR] = Math.Min(ra, rb);
                }
            }
            // Every element's root.
            public int[] Roots()
            {
                int[] r = new int[p.Length];
                for (int i = 0; i < p.Length; i++) r[i] = Find(i);
                return r;
            }
        }
    }
}
