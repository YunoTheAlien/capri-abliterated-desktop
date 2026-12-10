// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/trace.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Mask -> outlines: closed iso-contours of a grid of values (Paint Bucket regions).
    //
    // Marching squares at level 0.5 over cell centres, with linear interpolation along cell edges
    // and saddles resolved by the cell average, gives closed, non-intersecting loops: outer
    // boundaries and holes, which fill correctly with the even-odd rule whatever their direction.
    //
    // Ported from PhotoCraft's mask tracer (`vector::trace::contours`, same project family, MIT OR
    // Apache-2.0) and reviewed: values are read through a bounds-checked accessor (no indexing that
    // a bad size could push out of range), the grid size is validated, and points come back in
    // cell units for the caller to map. Curve fitting is `crate::fit_curve`.
    internal static class Trace
    {
        // Largest grid traced (cells).
        internal const long MaxCells = 16000000;

        struct EdgeId : IEquatable<EdgeId>
        {
            public long X, Y;
            public byte K;
            public EdgeId(long x, long y, byte k) { X = x; Y = y; K = k; }
            public bool Equals(EdgeId o) { return X == o.X && Y == o.Y && K == o.K; }
            public override bool Equals(object o) { return o is EdgeId && Equals((EdgeId)o); }
            public override int GetHashCode() { return ((X * 73856093L) ^ (Y * 19349663L) ^ K).GetHashCode(); }
        }

        // Closed contours at level 0.5 of `values` (row-major, `w x h`); cell `(x, y)` has its centre
        // at `(x + 0.5, y + 0.5)`. Values outside the grid count as 0. Empty when the sizes disagree.
        internal static List<List<Vec2>> Contours(float[] values, int w, int h)
        {
            return ContoursOf(values.Length, w, h, i => i >= 0 && i < values.Length ? values[i] : 0f);
        }

        // The outlines of a mask of cells that are in (not zero) or out, exactly along the cells'
        // edges: every point is a cell corner, and only the corners where the outline turns are kept
        // (the Magic Wand's area, ADR 0142). Cell `(x, y)` is the square from `(x, y)` to
        // `(x + 1, y + 1)`. Where two cells touch only at a corner the outline passes through that
        // point twice; filled by the even-odd rule it covers exactly the cells.
        internal static List<List<Vec2>> MaskOutlines(byte[] mask, int w, int h)
        {
            // The contour at one half runs along the cells' edges and cuts each corner from the middle
            // of one edge to the middle of the next: put the corners back.
            Func<float, bool> onGrid = v => Math.Abs(v - Rs.Round(v)) < 1e-3f;
            List<List<Vec2>> result = new List<List<Vec2>>();
            foreach (List<Vec2> lp in ContoursOf(mask.Length, w, h, i => i >= 0 && i < mask.Length && mask[i] != 0 ? 1f : 0f))
            {
                int n = lp.Count;
                List<Vec2> output = new List<Vec2>(n);
                for (int i = 0; i < n; i++)
                {
                    Vec2 a = lp[i], b = lp[(i + 1) % n];
                    // From the middle of an upright edge to the middle of a level one (or the other
                    // way): the corner between them is where one's x meets the other's y.
                    if (onGrid(a.X) && onGrid(b.Y) && !onGrid(a.Y) && !onGrid(b.X)) output.Add(new Vec2(Rs.Round(a.X), Rs.Round(b.Y)));
                    else if (onGrid(a.Y) && onGrid(b.X) && !onGrid(a.X) && !onGrid(b.Y)) output.Add(new Vec2(Rs.Round(b.X), Rs.Round(a.Y)));
                }
                if (output.Count >= 4) result.Add(output);
            }
            return result;
        }

        static List<List<Vec2>> ContoursOf(int len, int w, int h, Func<int, float> value)
        {
            List<List<Vec2>> output = new List<List<Vec2>>();
            if (w <= 0 || h <= 0 || (long)w * h != len || len > MaxCells) return output;
            long wi = w, hi = h;
            Func<long, long, float> get = (x, y) =>
            {
                if (x < 0 || y < 0 || x >= wi || y >= hi) return 0f;
                return value((int)(y * wi + x));
            };
            const float lvl = 0.5f;
            Func<long, long, long, long, Vec2> point = (ax0, ay0, bx0, by0) =>
            {
                float va = get(ax0, ay0), vb = get(bx0, by0);
                float t = Math.Abs(vb - va) > 1e-9f ? Rs.Clamp((lvl - va) / (vb - va), 0f, 1f) : 0.5f;
                float ax = ax0 + 0.5f, ay = ay0 + 0.5f;
                float bx = bx0 + 0.5f, by = by0 + 0.5f;
                return new Vec2(ax + (bx - ax) * t, ay + (by - ay) * t);
            };
            // Edge ids: horizontal edge between (x,y)-(x+1,y) = (x, y, 0); vertical (x,y)-(x,y+1) = (x, y, 1).
            // Segments go edge -> edge with the inside on the left (y down).
            Dictionary<EdgeId, EdgeId> next = new Dictionary<EdgeId, EdgeId>();
            for (long cy = -1; cy < hi; cy++)
            {
                for (long cx = -1; cx < wi; cx++)
                {
                    bool tl = get(cx, cy) >= lvl;
                    bool tr = get(cx + 1, cy) >= lvl;
                    bool br = get(cx + 1, cy + 1) >= lvl;
                    bool bl = get(cx, cy + 1) >= lvl;
                    int idx = (tl ? 1 : 0) | (tr ? 2 : 0) | (br ? 4 : 0) | (bl ? 8 : 0);
                    if (idx == 0 || idx == 15) continue;
                    EdgeId top = new EdgeId(cx, cy, 0);
                    EdgeId bottom = new EdgeId(cx, cy + 1, 0);
                    EdgeId left = new EdgeId(cx, cy, 1);
                    EdgeId right = new EdgeId(cx + 1, cy, 1);
                    long ccx = cx, ccy = cy;
                    Func<bool> centre = () => (get(ccx, ccy) + get(ccx + 1, ccy) + get(ccx + 1, ccy + 1) + get(ccx, ccy + 1)) / 4f >= lvl;
                    Action<EdgeId, EdgeId> seg = (a, b) => { next[a] = b; };
                    switch (idx)
                    {
                        case 1: seg(left, top); break;
                        case 2: seg(top, right); break;
                        case 3: seg(left, right); break;
                        case 4: seg(right, bottom); break;
                        case 5:
                            if (centre()) { seg(left, bottom); seg(right, top); }
                            else { seg(left, top); seg(right, bottom); }
                            break;
                        case 6: seg(top, bottom); break;
                        case 7: seg(left, bottom); break;
                        case 8: seg(bottom, left); break;
                        case 9: seg(bottom, top); break;
                        case 10:
                            if (centre()) { seg(top, left); seg(bottom, right); }
                            else { seg(top, right); seg(bottom, left); }
                            break;
                        case 11: seg(bottom, right); break;
                        case 12: seg(right, left); break;
                        case 13: seg(right, top); break;
                        case 14: seg(top, left); break;
                    }
                }
            }
            Func<EdgeId, Vec2> edgePoint = e => e.K == 0 ? point(e.X, e.Y, e.X + 1, e.Y) : point(e.X, e.Y, e.X, e.Y + 1);
            List<EdgeId> keys = new List<EdgeId>(next.Keys);
            keys.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.K.CompareTo(b.K));
            foreach (EdgeId start in keys)
            {
                if (!next.ContainsKey(start)) continue;
                List<Vec2> lp = new List<Vec2>();
                EdgeId cur = start;
                EdgeId n;
                while (next.TryGetValue(cur, out n))
                {
                    next.Remove(cur);
                    // Drop consecutive duplicates (interpolation can land on a corner).
                    Vec2 p = edgePoint(cur);
                    if (lp.Count == 0 || !(p.Distance(lp[lp.Count - 1]) < 1e-6f)) lp.Add(p);
                    cur = n;
                    if (cur.Equals(start)) break;
                }
                if (lp.Count >= 3) output.Add(lp);
            }
            return output;
        }

        // A closed loop with the points left out that lie within `tol` of the line between the ones
        // kept (Douglas and Peucker's rule, from the two points farthest apart). Never fewer than three
        // points; a loop that short, or a tolerance that isn't above zero, comes back as it is. The
        // work list is a stack on the heap, so a long loop can't overflow the call stack.
        internal static List<Vec2> SimplifyLoop(IList<Vec2> points, float tol)
        {
            int n = points.Count;
            if (n <= 3 || !(Rs.IsFinite(tol) && tol > 0f)) return new List<Vec2>(points);
            Func<int, Vec2> at = i => points[i % n];
            // Split the loop at its first point and the one farthest from it.
            int far = n / 2;
            float farD = float.NegativeInfinity;
            for (int i = 1; i < n; i++)
            {
                float d = at(i).Distance(at(0));
                if (d >= farD) { farD = d; far = i; }
            }
            bool[] keep = new bool[n];
            keep[0] = true;
            keep[far] = true;
            // Spans `lo..=hi` of indices (past `n` wraps to the start).
            Stack<KeyValuePair<int, int>> todo = new Stack<KeyValuePair<int, int>>();
            todo.Push(new KeyValuePair<int, int>(0, far));
            todo.Push(new KeyValuePair<int, int>(far, n));
            while (todo.Count > 0)
            {
                KeyValuePair<int, int> span = todo.Pop();
                int lo = span.Key, hi = span.Value;
                Vec2 a = at(lo), b = at(hi);
                float worstD = 0f;
                int worstI = lo;
                for (int i = lo + 1; i < hi; i++)
                {
                    float d = Geo.SegmentDistance(at(i), a, b);
                    if (d > worstD) { worstD = d; worstI = i; }
                }
                if (worstD > tol)
                {
                    keep[worstI % n] = true;
                    todo.Push(new KeyValuePair<int, int>(lo, worstI));
                    todo.Push(new KeyValuePair<int, int>(worstI, hi));
                }
            }
            List<Vec2> output = new List<Vec2>();
            for (int i = 0; i < n; i++) if (keep[i]) output.Add(points[i]);
            return output.Count >= 3 ? output : new List<Vec2>(points);
        }
    }
}
