#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/raw.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomRawTests
    {
        static Vec2[] Line(float ax, float ay, float bx, float by)
        {
            Vec2 a = new Vec2(ax, ay), b = new Vec2(bx, by);
            return new[] { a, a.Lerp(b, 1f / 3f), a.Lerp(b, 2f / 3f), b };
        }

        static Vec2 V(float x, float y) { return new Vec2(x, y); }

        [Test]
        static void a_bent_edge_passes_through_the_dragged_point_and_keeps_its_ends()
        {
            Vec2[] c = Line(0f, 0f, 90f, 0f);
            Vec2[] b = Raw.Bend(c, 0.5f, V(0f, 30f));
            if (b == null) T.Fail("no bend");
            T.True(b[0] == c[0] && b[3] == c[3]);
            T.True(Geo.CubicPoint(b, 0.5f).Distance(V(45f, 30f)) < 1e-3f, Geo.CubicPoint(b, 0.5f).ToString());
            // Off centre too: the grabbed point goes exactly where the pointer took it.
            b = Raw.Bend(c, 0.2f, V(5f, -12f));
            if (b == null) T.Fail("no bend");
            T.True(Geo.CubicPoint(b, 0.2f).Distance(V(23f, -12f)) < 1e-3f);
        }

        [Test]
        static void every_copy_of_an_edge_follows_a_bend()
        {
            // A fill's outline (a rectangle) shares its top edge with a stroke drawn the other way.
            Path fill = Path.Rect(0f, 0f, 90f, 60f);
            fill.CloseExplicitly();
            Vec2[] old = Line(90f, 0f, 0f, 0f);
            Vec2[] nw = Raw.Bend(old, 0.5f, V(0f, -20f));
            if (nw == null) T.Fail("no bend");
            T.Eq(Raw.Follow(fill, old, nw, 0.2f), 1);
            // The top now bulges up through (45, -20); the other sides are untouched.
            int k = fill.Cmds.FindIndex(c => c.Kind == PathKind.CubicTo);
            Vec2[] top = k >= 0 ? Raw.SegmentCubic(fill, k) : null;
            if (top == null) T.Fail("no curve: " + fill);
            T.True(Geo.CubicPoint(top, 0.5f).Distance(V(45f, -20f)) < 1e-3f);
            T.Eq(fill.Cmds.Count(c => c.Kind == PathKind.LineTo), 3);
            // A longer segment that the edge is part of is cut at the edge's ends.
            Path lng = Path.Line(V(-30f, 0f), V(120f, 0f));
            T.Eq(Raw.Follow(lng, old, nw, 0.2f), 1);
            T.Eq(lng.Cmds.Count, 4, lng.ToString());
            List<Vec2> a = lng.Anchors().Select(kv => kv.Value).ToList();
            T.True(a.Any(p => p.Distance(Vec2.Zero) < 1e-3f) && a.Any(p => p.Distance(V(90f, 0f)) < 1e-3f), string.Join(", ", a));
            Vec2[] mid = Raw.SegmentCubic(lng, 2);
            if (mid == null) T.Fail("no segment 2");
            T.True(Geo.CubicPoint(mid, 0.5f).Distance(V(45f, -20f)) < 1e-2f, Geo.CubicPoint(mid, 0.5f).ToString());
            // Something merely nearby is left alone.
            Path other = Path.Line(V(0f, 5f), V(90f, 5f));
            T.Eq(Raw.Follow(other, old, nw, 0.2f), 0);
        }

        [Test]
        static void a_shape_gets_an_anchor_where_another_ends_on_it()
        {
            Path p = Path.Line(V(0f, 0f), V(100f, 0f));
            T.SeqEq(Raw.AnchorsAt(p, V(100.05f, 0f), 0.2f), new List<int> { 1 }, "an end that is there");
            T.SeqEq(Raw.AnchorsAt(p, V(40f, 0.1f), 0.2f), new List<int> { 1 }, "split there");
            T.Eq(p.Cmds.Count, 3);
            T.True(Raw.AnchorsAt(p, V(40f, 5f), 0.2f).Count == 0);
        }

        [Test]
        static void subpaths_round_trip()
        {
            Path p = Path.Rect(0f, 0f, 10f, 10f);
            p.MoveTo(V(20f, 0f)).CubicTo(V(20f, 5f), V(25f, 10f), V(30f, 10f));
            List<Sub> subs = Raw.Subpaths(p);
            T.Eq(subs.Count, 2);
            T.True(subs[0].Closed && subs[0].Segs.Count == 4 && subs[0].Segs.All(g => g.IsLine), "the closing edge is written out: " + subs[0]);
            T.True(!subs[1].Closed && !subs[1].Segs[0].IsLine);
            List<Sub> back = Raw.Subpaths(Raw.FromSubpaths(subs));
            T.SeqEq(back, subs);
        }

        // A raw rectangle as merge drawing stores it: the fill and four sides, each its own path.
        static List<List<Sub>> OutlinedRect()
        {
            Vec2 a = V(0f, 0f), b = V(100f, 0f), c = V(100f, 80f), d = V(0f, 80f);
            // The fill starts at the corner deleted below, to cover the seam.
            List<Sub> fill = new List<Sub> { new Sub(new List<Seg> { Seg.Line(a, b), Seg.Line(b, c), Seg.Line(c, d), Seg.Line(d, a) }, true) };
            Func<Vec2, Vec2, List<Sub>> side = (p, q) => new List<Sub> { new Sub(new List<Seg> { Seg.Line(p, q) }, false) };
            return new List<List<Sub>> { fill, side(a, b), side(b, c), side(c, d), side(d, a) };
        }

        static int Delete(List<List<Sub>> shapes, Vec2 at)
        {
            List<Seg> edges = Raw.DistinctEdges(shapes.SelectMany(s => Raw.EdgesAt(s, at, 0.2f)), 0.2f);
            Seg? joined = edges.Count == 2 ? Raw.Join(edges[0], edges[1]) : null;
            return shapes.Select(s => Raw.DeleteAnchor(s, at, edges, joined, 0.2f)).ToList().Count(c => c);
        }

        [Test]
        static void deleting_a_corner_keeps_the_drawing_connected()
        {
            List<List<Sub>> shapes = OutlinedRect();
            List<Seg> edges = Raw.DistinctEdges(shapes.SelectMany(s => Raw.EdgesAt(s, V(0f, 0f), 0.2f)), 0.2f);
            T.Eq(edges.Count, 2, "two edges meet at a corner, each in the fill and a side");
            T.Eq(Delete(shapes, V(0f, 0f)), 3, "the fill and both sides there");
            // The fill is a triangle now, cut along the diagonal from (0, 80) to (100, 0).
            Sub fill = shapes[0][0];
            T.True(fill.Closed && fill.Segs.Count == 3 && fill.Segs.All(g => g.IsLine), fill.ToString());
            T.True(fill.Segs.All(g => g.C[0].Distance(V(0f, 0f)) > 1f));
            // Both sides that ended there now run along the diagonal: every anchor is shared.
            Seg diag = Seg.Line(V(0f, 80f), V(100f, 0f));
            foreach (List<Sub> s in new[] { shapes[1], shapes[4] })
            {
                Seg g = s[0].Segs[0];
                T.True(Raw.SameEdge(g, diag, 0.01f) || Raw.SameEdge(g.Reversed(), diag, 0.01f), g.ToString());
            }
            List<Vec2> anchors = shapes.SelectMany(x => x).SelectMany(s => s.Segs.SelectMany(g => new[] { g.C[0], g.C[3] })).ToList();
            foreach (Vec2 p in anchors) T.True(anchors.Count(q => q.Distance(p) < 1e-3f) >= 2, p + " is on one shape only");
        }

        [Test]
        static void deleting_a_point_that_splitting_added_gives_the_curve_back()
        {
            Seg arc = new Seg(new[] { V(0f, 0f), V(0f, -60f), V(100f, -60f), V(100f, 0f) }, false);
            Vec2[] a = Raw.Sub(arc.C, 0f, 0.35f), b = Raw.Sub(arc.C, 0.35f, 1f);
            Vec2 at = a[3];
            // A fill under the arc and the arc's own stroke, both with the point.
            List<Sub> fill = new List<Sub> { new Sub(new List<Seg> { new Seg(a, false), new Seg(b, false), Seg.Line(V(100f, 0f), V(0f, 0f)) }, true) };
            List<Sub> stroke = new List<Sub> { new Sub(new List<Seg> { new Seg(b, false).Reversed(), new Seg(a, false).Reversed() }, false) };
            List<List<Sub>> shapes = new List<List<Sub>> { fill, stroke };
            T.Eq(Delete(shapes, at), 2);
            Seg f = shapes[0][0].Segs[0], s = shapes[1][0].Segs[0];
            T.True(shapes[0][0].Segs.Count == 2 && shapes[1][0].Segs.Count == 1);
            foreach (float t in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f })
            {
                float u, d;
                Raw.Nearest(f.C, Geo.CubicPoint(arc.C, t), out u, out d);
                T.True(d < 0.05f, "fill off the old curve at " + t);
            }
            T.True(Raw.SameEdge(f, s.Reversed(), 1e-3f), "the fill and the stroke keep one edge");
        }

        [Test]
        static void deleting_a_free_end_shortens_the_line_and_its_last_point_removes_it()
        {
            List<List<Sub>> shapes = new List<List<Sub>> { new List<Sub> { new Sub(new List<Seg> { Seg.Line(V(0f, 0f), V(50f, 0f)), Seg.Line(V(50f, 0f), V(50f, 50f)) }, false) } };
            T.Eq(Delete(shapes, V(50f, 50f)), 1);
            T.Eq(shapes[0][0].Segs.Count, 1);
            T.Eq(Delete(shapes, V(50f, 0f)), 1);
            Raw.Tidy(shapes[0], false);
            T.True(shapes[0].Count == 0);
            // A triangle's fill losing a corner has no area left.
            Func<Vec2, Vec2, Vec2, List<Sub>> tri = (p, q, r) => new List<Sub> { new Sub(new List<Seg> { Seg.Line(p, q), Seg.Line(q, r), Seg.Line(r, p) }, true) };
            List<List<Sub>> t3 = new List<List<Sub>> { tri(V(0f, 0f), V(10f, 0f), V(5f, 9f)) };
            T.Eq(Delete(t3, V(5f, 9f)), 1);
            Raw.Tidy(t3[0], true);
            T.True(t3[0].Count == 0, string.Join(", ", t3[0]));
        }

        [Test]
        static void smooth_and_corner_handles()
        {
            Seg a = Seg.Line(V(0f, 0f), V(-30f, 10f)), b = Seg.Line(V(0f, 0f), V(40f, 10f));
            Seg sa, sb;
            if (!Raw.SmoothPair(a, b, out sa, out sb)) T.Fail("no pair");
            T.True(Raw.SmoothAt(V(0f, 0f), sa.C[1], sb.C[1]), sa + " " + sb);
            T.True(Math.Abs(sa.C[1].Distance(V(0f, 0f)) - a.C[3].Length() / 3f) < 1e-3f);
            T.True(sa.C[3] == a.C[3] && sb.C[3] == b.C[3], "far ends stay");
            Seg? c = Raw.Corner(sa);
            if (!c.HasValue) T.Fail("a curve has a handle");
            T.Eq(c.Value.C[1], c.Value.C[0]);
            T.True(!Raw.Corner(a).HasValue && !Raw.Corner(c.Value).HasValue, "nothing to draw in");
            // Dragging one handle of a smooth anchor turns the other with it, keeping its length.
            Vec2 k = Raw.TurnedOpposite(V(0f, 0f), V(0f, 10f), V(20f, 0f));
            T.True(k.Distance(V(0f, -20f)) < 1e-4f, k.ToString());
            T.True(!Raw.SmoothAt(V(0f, 0f), V(10f, 0f), V(0f, 10f)), "a corner");
            T.True(!Raw.SmoothAt(V(0f, 0f), V(10f, 0f), V(20f, 0.1f)), "same side");
        }

        [Test]
        static void nearest_finds_the_closest_point_on_a_curve()
        {
            Vec2[] c = { V(0f, 0f), V(0f, 50f), V(100f, 50f), V(100f, 0f) };
            float t, d;
            Raw.Nearest(c, V(50f, 60f), out t, out d);
            T.True(Math.Abs(t - 0.5f) < 1e-3f && Math.Abs(d - 22.5f) < 1e-2f, t + " " + d);
        }
    }
}
#endif
