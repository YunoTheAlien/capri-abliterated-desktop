// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/polygons.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft). Upstream takes the union with the
// i_overlay crate; here our own union on an integer grid stands in for it (GridUnion, below).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Unions of flattened polygons (ADR 0110).
    //
    // The renderers work out a pixel's coverage by adding up the signed area of every edge that
    // crosses it, which is exact only when the loops they are given don't overlap: a pixel partly
    // inside two overlapping loops gets both parts. [`union`] turns loops that may overlap (or
    // fold over themselves) into the loops of the area they cover together, each point of it
    // inside exactly one of them, so that sum is the true coverage.
    //
    // The union is taken on an integer grid: every point is snapped to
    // one of about 2^30 steps across the loops' bounds, far below anything a pixel shows, and
    // from there the work is exact, so edges that touch, cross at a shallow angle or lie on one
    // another come out the same on every platform.
    internal static class Polygons
    {
        // Coordinates past this are left alone (nothing drawn is that far out; the grid above would
        // be coarser than single precision itself).
        const float MaxCoordinate = 1e12f;

        // Twice the signed area of a closed loop (the closing edge is implicit).
        static double Area2(IList<Vec2> pts)
        {
            if (pts.Count == 0) return 0.0;
            Vec2 prev = pts[pts.Count - 1];
            double a = 0.0;
            foreach (Vec2 p in pts)
            {
                a += (double)prev.X * p.Y - (double)prev.Y * p.X;
                prev = p;
            }
            return a;
        }

        // Whether a closed loop is convex and goes round once: every turn the same way (collinear
        // points allowed) and a whole turn in all. Such a loop can't overlap itself.
        internal static bool IsConvex(IList<Vec2> pts)
        {
            int n = pts.Count;
            if (n < 3) return false;
            float sign = 0f;
            // A loop that winds round twice also turns one way throughout: count the times its
            // direction passes from pointing down to pointing up.
            uint wraps = 0;
            Vec2 prev = pts[0] - pts[n - 1];
            for (int i = 0; i < n; i++)
            {
                Vec2 d = pts[(i + 1) % n] - pts[i];
                if (!d.IsFinite()) return false;
                if (d.X == 0f && d.Y == 0f) continue;
                float c = prev.Cross(d);
                if (c != 0f)
                {
                    if (sign != 0f && (c > 0f) != (sign > 0f)) return false;
                    sign = c;
                }
                else if (prev.Dot(d) < 0f)
                {
                    // Straight back along the way it came.
                    return false;
                }
                if ((prev.Y < 0f || (prev.Y == 0f && prev.X < 0f)) != (d.Y < 0f || (d.Y == 0f && d.X < 0f))) wraps++;
                prev = d;
            }
            return sign != 0f && wraps <= 2;
        }

        // The area `loops` cover together (each closed, its closing edge implicit; a point is
        // covered where their winding numbers don't add up to zero), as loops that don't overlap:
        // outer boundaries one way round and holes the other, so the non-zero and even-odd rules
        // fill them alike and a renderer that adds up signed areas gets the true coverage.
        //
        // Loops with fewer than three points or with a point that isn't finite are dropped. Loops
        // that all go the same way round never cancel one another.
        internal static List<List<Vec2>> Union(List<List<Vec2>> loops)
        {
            loops = loops.FindAll(l => l.Count >= 3 && l.TrueForAll(p => p.IsFinite()));
            // One convex loop is its own union.
            if (loops.Count == 1 && IsConvex(loops[0])) return loops;
            if (loops.Count == 0 || loops.Exists(l => l.Exists(p => Math.Abs(p.X) > MaxCoordinate || Math.Abs(p.Y) > MaxCoordinate))) return loops;
            return GridUnion.NonZero(loops).FindAll(l => l.Count >= 3);
        }

        // The area inside `loops` under the non-zero rule when they don't overlap (as [`union`]
        // returns them): the sum of their signed areas, holes counting against.
        internal static double Area(IList<List<Vec2>> loops)
        {
            double sum = 0.0;
            foreach (List<Vec2> l in loops) sum += Area2(l);
            return Math.Abs(sum * 0.5);
        }
    }

    // The union under the non-zero rule, on an integer grid (ours, in place of upstream's i_overlay). Points are snapped
    // to whole steps, 2^29 at most either side of the bounds' centre, so every difference and cross product fits a long.
    // Edges are split where they cross or touch until none do, edges on the same two points are merged with their
    // windings added, the winding on each side of every edge comes from a sweep down columns at half steps, and the
    // edges with the inside on one side only are linked into loops with the inside on their left.
    internal static class GridUnion
    {
        struct Pt : IEquatable<Pt>
        {
            public long X, Y;
            public Pt(long x, long y) { X = x; Y = y; }
            public bool Equals(Pt o) { return X == o.X && Y == o.Y; }
            public override bool Equals(object o) { return o is Pt && Equals((Pt)o); }
            public override int GetHashCode() { return (X * 73856093L ^ Y * 19349663L).GetHashCode(); }
            public static bool Less(Pt a, Pt b) { return a.X < b.X || (a.X == b.X && a.Y < b.Y); }
        }

        struct EdgeKey : IEquatable<EdgeKey>
        {
            public Pt Lo, Hi;
            public bool Equals(EdgeKey o) { return Lo.Equals(o.Lo) && Hi.Equals(o.Hi); }
            public override bool Equals(object o) { return o is EdgeKey && Equals((EdgeKey)o); }
            public override int GetHashCode() { return Lo.GetHashCode() * 31 + Hi.GetHashCode(); }
        }

        // An edge from Lo to Hi (Lo before Hi by x, then y) and its winding along that way.
        sealed class Edge
        {
            public Pt Lo, Hi;
            public int W;
            public int Above, Below; // for a vertical edge: left, right
            public List<Pt> Cuts;
        }

        const double Half = 536870912.0; // 2^29

        internal static List<List<Vec2>> NonZero(List<List<Vec2>> loops)
        {
            // The grid: centre of the bounds and a power of two scale.
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            foreach (List<Vec2> l in loops)
                foreach (Vec2 p in l) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            double cx = (x0 + x1) * 0.5, cy = (y0 + y1) * 0.5;
            double reach = Math.Max(Math.Max(x1 - cx, cx - x0), Math.Max(y1 - cy, cy - y0));
            double scale = reach > 0 ? Math.Pow(2, Math.Floor(Math.Log(Half / reach, 2))) : 1.0;
            while (reach * scale > Half) scale *= 0.5;

            List<Edge> edges = new List<Edge>();
            foreach (List<Vec2> l in loops)
            {
                for (int i = 0; i < l.Count; i++)
                {
                    Pt a = Snap(l[i], cx, cy, scale), b = Snap(l[(i + 1) % l.Count], cx, cy, scale);
                    if (a.Equals(b)) continue;
                    edges.Add(Pt.Less(a, b) ? new Edge { Lo = a, Hi = b, W = 1 } : new Edge { Lo = b, Hi = a, W = -1 });
                }
            }
            for (int pass = 0; pass < 64; pass++) if (!SplitPass(ref edges)) break;
            edges = Merge(edges);
            Windings(edges);

            // Directed boundary edges, the inside on the left (cross(direction, inside) > 0).
            Dictionary<Pt, List<Pt>> outgoing = new Dictionary<Pt, List<Pt>>();
            int boundary = 0;
            foreach (Edge e in edges)
            {
                bool inA = e.Above != 0, inB = e.Below != 0;
                if (inA == inB) continue;
                bool vertical = e.Lo.X == e.Hi.X;
                // Non-vertical, Lo to Hi runs +x: "above" (smaller y) is its right. Vertical, Lo to Hi runs +y: left
                // (smaller x) is its left.
                bool forward = vertical ? inA : inB;
                Pt from = forward ? e.Lo : e.Hi, to = forward ? e.Hi : e.Lo;
                List<Pt> outs;
                if (!outgoing.TryGetValue(from, out outs)) outgoing[from] = outs = new List<Pt>();
                outs.Add(to);
                boundary++;
            }
            return Link(outgoing, boundary, cx, cy, scale);
        }

        static Pt Snap(Vec2 p, double cx, double cy, double scale)
        {
            return new Pt((long)Math.Round((p.X - cx) * scale, MidpointRounding.AwayFromZero), (long)Math.Round((p.Y - cy) * scale, MidpointRounding.AwayFromZero));
        }

        static long Orient(Pt a, Pt b, Pt c) { return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); }

        static int Sign(long v) { return v > 0 ? 1 : v < 0 ? -1 : 0; }

        // Whether `p`, on the line through `e`, lies strictly between its ends.
        static bool Inside(Edge e, Pt p)
        {
            if (p.Equals(e.Lo) || p.Equals(e.Hi)) return false;
            return Math.Min(e.Lo.X, e.Hi.X) <= p.X && p.X <= Math.Max(e.Lo.X, e.Hi.X) && Math.Min(e.Lo.Y, e.Hi.Y) <= p.Y && p.Y <= Math.Max(e.Lo.Y, e.Hi.Y);
        }

        static void Cut(Edge e, Pt p)
        {
            if (p.Equals(e.Lo) || p.Equals(e.Hi)) return;
            if (e.Cuts == null) e.Cuts = new List<Pt>();
            e.Cuts.Add(p);
        }

        // One pass over every pair that may meet: cuts where they cross or one's end lies on the other. True when
        // anything was cut.
        static bool SplitPass(ref List<Edge> edges)
        {
            edges.Sort((a, b) => a.Lo.X.CompareTo(b.Lo.X));
            bool any = false;
            for (int i = 0; i < edges.Count; i++)
            {
                Edge e = edges[i];
                long eyMin = Math.Min(e.Lo.Y, e.Hi.Y), eyMax = Math.Max(e.Lo.Y, e.Hi.Y);
                for (int j = i + 1; j < edges.Count && edges[j].Lo.X <= e.Hi.X; j++)
                {
                    Edge f = edges[j];
                    if (Math.Max(f.Lo.Y, f.Hi.Y) < eyMin || Math.Min(f.Lo.Y, f.Hi.Y) > eyMax) continue;
                    long d1 = Orient(f.Lo, f.Hi, e.Lo), d2 = Orient(f.Lo, f.Hi, e.Hi), d3 = Orient(e.Lo, e.Hi, f.Lo), d4 = Orient(e.Lo, e.Hi, f.Hi);
                    if (Sign(d1) * Sign(d2) < 0 && Sign(d3) * Sign(d4) < 0)
                    {
                        // A true crossing: both cut at the nearest grid point.
                        double t = (double)d1 / ((double)d1 - d2);
                        Pt at = new Pt((long)Math.Round(e.Lo.X + (e.Hi.X - e.Lo.X) * t, MidpointRounding.AwayFromZero), (long)Math.Round(e.Lo.Y + (e.Hi.Y - e.Lo.Y) * t, MidpointRounding.AwayFromZero));
                        Cut(e, at);
                        Cut(f, at);
                        any = true;
                        continue;
                    }
                    if (d1 == 0 && Inside(f, e.Lo)) { Cut(f, e.Lo); any = true; }
                    if (d2 == 0 && Inside(f, e.Hi)) { Cut(f, e.Hi); any = true; }
                    if (d3 == 0 && Inside(e, f.Lo)) { Cut(e, f.Lo); any = true; }
                    if (d4 == 0 && Inside(e, f.Hi)) { Cut(e, f.Hi); any = true; }
                }
            }
            if (!any) return false;
            List<Edge> next = new List<Edge>(edges.Count * 2);
            foreach (Edge e in edges)
            {
                if (e.Cuts == null) { next.Add(e); continue; }
                Pt lo = e.Lo;
                long dx = e.Hi.X - e.Lo.X, dy = e.Hi.Y - e.Lo.Y;
                List<Pt> cuts = e.Cuts;
                // Along the edge in order (the projection is exact: differences fit a long and so does the dot).
                cuts.Sort((a, b) => ((a.X - lo.X) * dx + (a.Y - lo.Y) * dy).CompareTo((b.X - lo.X) * dx + (b.Y - lo.Y) * dy));
                Pt prev = e.Lo;
                foreach (Pt c in cuts)
                {
                    if (c.Equals(prev)) continue;
                    next.Add(Make(prev, c, e.W));
                    prev = c;
                }
                if (!prev.Equals(e.Hi)) next.Add(Make(prev, e.Hi, e.W));
            }
            edges = next;
            return true;
        }

        // An edge from `a` to `b` carrying winding `w` the way it ran (Lo to Hi), kept Lo before Hi.
        static Edge Make(Pt a, Pt b, int w)
        {
            return Pt.Less(a, b) ? new Edge { Lo = a, Hi = b, W = w } : new Edge { Lo = b, Hi = a, W = -w };
        }

        static List<Edge> Merge(List<Edge> edges)
        {
            Dictionary<EdgeKey, Edge> byKey = new Dictionary<EdgeKey, Edge>();
            List<Edge> order = new List<Edge>();
            foreach (Edge e in edges)
            {
                EdgeKey k = new EdgeKey { Lo = e.Lo, Hi = e.Hi };
                Edge have;
                if (byKey.TryGetValue(k, out have)) have.W += e.W;
                else { Edge copy = new Edge { Lo = e.Lo, Hi = e.Hi, W = e.W }; byKey[k] = copy; order.Add(copy); }
            }
            return order.FindAll(e => e.W != 0);
        }

        // y of a non-vertical edge at doubled abscissa x2, as numerator over denominator (denominator > 0).
        static void YAt(Edge f, long x2, out long num, out long den)
        {
            long dx = f.Hi.X - f.Lo.X;
            num = 2 * f.Lo.Y * dx + (f.Hi.Y - f.Lo.Y) * (x2 - 2 * f.Lo.X);
            den = 2 * dx;
        }

        static int CompareAt(Edge a, Edge b, long x2)
        {
            long na, da, nb, db;
            YAt(a, x2, out na, out da);
            YAt(b, x2, out nb, out db);
            double fa = (double)na / da, fb = (double)nb / db;
            if (Math.Abs(fa - fb) > 1e-6 * (1 + Math.Abs(fa))) return fa.CompareTo(fb);
            return ((decimal)na * db).CompareTo((decimal)nb * da);
        }

        // The winding just above and below each non-vertical edge, and left and right of each vertical one: a sweep
        // down each column at a half step, adding the windings of the edges above (a ray going up crosses each of them).
        static void Windings(List<Edge> edges)
        {
            List<Edge> slanted = edges.FindAll(e => e.Lo.X != e.Hi.X);
            List<Edge> vertical = edges.FindAll(e => e.Lo.X == e.Hi.X);
            // The columns asked about: X + 0.5 for each X here.
            SortedSet<long> columns = new SortedSet<long>();
            foreach (Edge e in slanted) columns.Add(e.Lo.X);
            Dictionary<long, List<Edge>> verticalAt = new Dictionary<long, List<Edge>>();
            foreach (Edge e in vertical)
            {
                columns.Add(e.Lo.X);
                columns.Add(e.Lo.X - 1);
                List<Edge> at;
                if (!verticalAt.TryGetValue(e.Lo.X, out at)) verticalAt[e.Lo.X] = at = new List<Edge>();
                at.Add(e);
            }
            slanted.Sort((a, b) => a.Lo.X.CompareTo(b.Lo.X));
            List<Edge> active = new List<Edge>();
            int next = 0;
            Dictionary<long, KeyValuePair<List<Edge>, int[]>> kept = new Dictionary<long, KeyValuePair<List<Edge>, int[]>>();
            foreach (long column in columns)
            {
                while (next < slanted.Count && slanted[next].Lo.X <= column) active.Add(slanted[next++]);
                active.RemoveAll(e => e.Hi.X <= column);
                long x2 = 2 * column + 1;
                List<Edge> here = new List<Edge>(active);
                here.Sort((a, b) => CompareAt(a, b, x2));
                int[] before = new int[here.Count + 1];
                for (int i = 0; i < here.Count; i++) before[i + 1] = before[i] + here[i].W;
                for (int i = 0; i < here.Count; i++)
                {
                    if (here[i].Lo.X != column) continue;
                    here[i].Above = before[i];
                    here[i].Below = before[i] + here[i].W;
                }
                if (verticalAt.ContainsKey(column) || verticalAt.ContainsKey(column + 1)) kept[column] = new KeyValuePair<List<Edge>, int[]>(here, before);
            }
            foreach (Edge e in vertical)
            {
                long x = e.Lo.X;
                e.Above = Above(kept[x - 1], x, e);
                e.Below = Above(kept[x], x, e);
            }
        }

        // The winding of the edges in a column (in order down it) that pass above the middle of vertical edge `v` at
        // abscissa x.
        static int Above(KeyValuePair<List<Edge>, int[]> column, long x, Edge v)
        {
            List<Edge> here = column.Key;
            long ySum = v.Lo.Y + v.Hi.Y; // twice the middle
            int lo = 0, hi = here.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                Edge f = here[mid];
                long dx = f.Hi.X - f.Lo.X;
                long num = f.Lo.Y * dx + (f.Hi.Y - f.Lo.Y) * (x - f.Lo.X);
                if (2 * num < ySum * dx) lo = mid + 1; else hi = mid;
            }
            return column.Value[lo];
        }

        // Where `v` comes turning clockwise from `r`: first the right half, then straight back, then the left half,
        // and last straight on along `r`.
        static int Rank(Pt r, Pt v)
        {
            long c = r.X * v.Y - r.Y * v.X;
            if (c < 0) return 0;
            if (c == 0) return r.X * v.X + r.Y * v.Y < 0 ? 1 : 3;
            return 2;
        }

        // The index of the vector in `vs` met first turning from `r`, clockwise or (mirrored) counterclockwise; -1 for none.
        static int FirstTurn(Pt r, List<Pt> vs, bool counterclockwise)
        {
            if (counterclockwise) r.Y = -r.Y;
            int best = -1;
            Pt b = default(Pt);
            for (int i = 0; i < vs.Count; i++)
            {
                Pt a = vs[i];
                if (counterclockwise) a.Y = -a.Y;
                if (best < 0) { best = i; b = a; continue; }
                int ra = Rank(r, a), rb = Rank(r, b);
                if (ra < rb || (ra == rb && (ra == 0 || ra == 2) && a.X * b.Y - a.Y * b.X < 0)) { best = i; b = a; }
            }
            return best;
        }

        // Loops traced as i_overlay traces them (iShape, MIT OR Apache-2.0: core/extract.rs), so the same edges give
        // the same loops: each starts at the lowest-left point with an edge left and takes the topmost edge there.
        // Inside above it, the loop is a hole and turns the outside's way at every point where loops meet (holes
        // that touch come apart); inside below, it is an outer boundary and turns the inside's way (a hole touching
        // it at a point joins it). The edge it closes on is fixed before it sets off.
        static List<List<Vec2>> Link(Dictionary<Pt, List<Pt>> outgoing, int boundary, double cx, double cy, double scale)
        {
            Dictionary<Pt, List<Pt>> incoming = new Dictionary<Pt, List<Pt>>();
            foreach (KeyValuePair<Pt, List<Pt>> kv in outgoing)
                foreach (Pt to in kv.Value)
                {
                    List<Pt> ins;
                    if (!incoming.TryGetValue(to, out ins)) incoming[to] = ins = new List<Pt>();
                    ins.Add(kv.Key);
                }
            HashSet<EdgeKey> used = new HashSet<EdgeKey>();
            List<List<Vec2>> loops = new List<List<Vec2>>();
            List<Pt> starts = new List<Pt>(outgoing.Keys);
            starts.Sort((a, b) => Pt.Less(a, b) ? -1 : a.Equals(b) ? 0 : 1);
            List<Pt> ends = new List<Pt>(), vs = new List<Pt>();
            foreach (Pt s in starts)
            {
                while (true)
                {
                    // The topmost edge left at `s`: every edge left here runs right, or straight up.
                    bool found = false, topOut = false;
                    Pt top = default(Pt), other = default(Pt);
                    List<Pt> list;
                    if (outgoing.TryGetValue(s, out list))
                        foreach (Pt t in list)
                        {
                            if (used.Contains(new EdgeKey { Lo = s, Hi = t })) continue;
                            Pt v = new Pt(t.X - s.X, t.Y - s.Y);
                            if (!found || top.X * v.Y - top.Y * v.X > 0) { found = true; top = v; topOut = true; other = t; }
                        }
                    if (incoming.TryGetValue(s, out list))
                        foreach (Pt u in list)
                        {
                            if (used.Contains(new EdgeKey { Lo = u, Hi = s })) continue;
                            Pt v = new Pt(u.X - s.X, u.Y - s.Y);
                            if (!found || top.X * v.Y - top.Y * v.X > 0) { found = true; top = v; topOut = false; other = u; }
                        }
                    if (!found) break;
                    bool hole = topOut;
                    Pt from = hole ? s : other, to = hole ? other : s;
                    used.Add(new EdgeKey { Lo = from, Hi = to });
                    // The edge it closes on: the one into its first point met turning from its first edge the other way.
                    Pt start = from;
                    bool haveLast = false;
                    Pt last = default(Pt);
                    ends.Clear();
                    vs.Clear();
                    if (incoming.TryGetValue(start, out list))
                        foreach (Pt u in list)
                            if (!used.Contains(new EdgeKey { Lo = u, Hi = start })) { ends.Add(u); vs.Add(new Pt(u.X - start.X, u.Y - start.Y)); }
                    int pick = FirstTurn(new Pt(to.X - start.X, to.Y - start.Y), vs, !hole);
                    if (pick >= 0) { haveLast = true; last = ends[pick]; }
                    List<Pt> ring = new List<Pt> { from };
                    for (int guard = 0; guard <= boundary; guard++)
                    {
                        if (haveLast && to.Equals(start) && from.Equals(last)) break;
                        ends.Clear();
                        vs.Clear();
                        if (outgoing.TryGetValue(to, out list))
                            foreach (Pt t in list)
                                if (!used.Contains(new EdgeKey { Lo = to, Hi = t })) { ends.Add(t); vs.Add(new Pt(t.X - to.X, t.Y - to.Y)); }
                        int next = FirstTurn(new Pt(from.X - to.X, from.Y - to.Y), vs, hole);
                        if (next < 0) break;
                        used.Add(new EdgeKey { Lo = to, Hi = ends[next] });
                        ring.Add(to);
                        from = to;
                        to = ends[next];
                    }
                    List<Pt> tidy = DropStraight(ring);
                    if (tidy.Count < 3) continue;
                    List<Vec2> loop = new List<Vec2>(tidy.Count);
                    foreach (Pt p in tidy) loop.Add(new Vec2((float)(cx + p.X / scale), (float)(cy + p.Y / scale)));
                    loops.Add(loop);
                }
            }
            return loops;
        }

        // A loop without the points that lie straight on between their neighbours.
        static List<Pt> DropStraight(List<Pt> ring)
        {
            List<Pt> output = new List<Pt>(ring.Count);
            int n = ring.Count;
            for (int i = 0; i < n; i++)
            {
                Pt prev = ring[(i + n - 1) % n], p = ring[i], next = ring[(i + 1) % n];
                if (Orient(prev, p, next) == 0 && (p.X - prev.X) * (next.X - p.X) + (p.Y - prev.Y) * (next.Y - p.Y) > 0) continue;
                output.Add(p);
            }
            return output;
        }
    }
}
