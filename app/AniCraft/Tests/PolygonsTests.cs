#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/polygons.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomPolygonsTests
    {
        static List<Vec2> R(float x0, float y0, float x1, float y1) { return new List<Vec2> { new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1) }; }
        static bool Close(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }
        static List<List<Vec2>> L(params List<Vec2>[] loops) { return loops.ToList(); }

        [Test]
        static void overlapping_loops_become_one_outline()
        {
            List<List<Vec2>> output = Polygons.Union(L(R(0f, 0f, 10f, 10f), R(5f, 5f, 15f, 15f)));
            T.Eq(output.Count, 1);
            T.True(Close(Polygons.Area(output), 175.0, 1e-3), Polygons.Area(output).ToString());
            // Loops apart stay apart; one inside another disappears.
            output = Polygons.Union(L(R(0f, 0f, 10f, 10f), R(20f, 0f, 30f, 10f), R(2f, 2f, 4f, 4f)));
            T.Eq(output.Count, 2);
            T.True(Close(Polygons.Area(output), 200.0, 1e-3));
        }

        [Test]
        static void a_ring_keeps_its_hole_and_touching_loops_join()
        {
            // Four bars round a square hole.
            List<List<Vec2>> output = Polygons.Union(L(R(0f, 0f, 30f, 10f), R(20f, 0f, 30f, 30f), R(0f, 20f, 30f, 30f), R(0f, 0f, 10f, 30f)));
            T.Eq(output.Count, 2, "an outer loop and the hole");
            T.True(Close(Polygons.Area(output), 800.0, 1e-3), Polygons.Area(output).ToString());
            // Sharing an edge exactly.
            output = Polygons.Union(L(R(0f, 0f, 10f, 10f), R(10f, 0f, 20f, 10f)));
            T.Eq(output.Count, 1);
            T.True(Close(Polygons.Area(output), 200.0, 1e-3));
            // The same loop twice, and a loop that goes round twice, are covered once.
            List<Vec2> twice = R(0f, 0f, 10f, 10f).Concat(R(0f, 0f, 10f, 10f)).ToList();
            foreach (List<List<Vec2>> loops in new[] { L(R(0f, 0f, 10f, 10f), R(0f, 0f, 10f, 10f)), L(twice) })
            {
                output = Polygons.Union(loops);
                T.True(Close(Polygons.Area(output), 100.0, 1e-3), Polygons.Area(output).ToString());
            }
        }

        [Test]
        static void a_loop_that_crosses_itself_is_untangled()
        {
            // A bow tie: two triangles that meet at a point, wound opposite ways.
            List<Vec2> bow = new List<Vec2> { new Vec2(0f, 0f), new Vec2(10f, 10f), new Vec2(10f, 0f), new Vec2(0f, 10f) };
            List<List<Vec2>> output = Polygons.Union(L(bow));
            T.True(Close(Polygons.Area(output), 50.0, 1e-3), Polygons.Area(output).ToString());
        }

        [Test]
        static void convex_loops_are_told_from_the_rest()
        {
            T.True(Polygons.IsConvex(R(0f, 0f, 4f, 3f)));
            List<Vec2> back = R(0f, 0f, 4f, 3f);
            back.Reverse();
            T.True(Polygons.IsConvex(back));
            // Collinear and repeated points are fine.
            T.True(Polygons.IsConvex(new[] { new Vec2(0f, 0f), new Vec2(2f, 0f), new Vec2(2f, 0f), new Vec2(4f, 0f), new Vec2(4f, 3f) }));
            // A dent, a bow tie, a spike, two turns round, a line and nothing are not.
            T.True(!Polygons.IsConvex(new[] { new Vec2(0f, 0f), new Vec2(4f, 0f), new Vec2(1f, 1f), new Vec2(0f, 4f) }));
            T.True(!Polygons.IsConvex(new[] { new Vec2(0f, 0f), new Vec2(10f, 10f), new Vec2(10f, 0f), new Vec2(0f, 10f) }));
            T.True(!Polygons.IsConvex(new[] { new Vec2(0f, 0f), new Vec2(4f, 0f), new Vec2(2f, 0f), new Vec2(2f, 3f) }));
            List<Vec2> star = Enumerable.Range(0, 5).Select(i => { float a = i * 2f * Rs.Tau / 5f; return new Vec2(Rs.Cos(a), Rs.Sin(a)); }).ToList();
            T.True(!Polygons.IsConvex(star), "a pentagram turns one way but goes round twice");
            T.True(!Polygons.IsConvex(new[] { Vec2.Zero, new Vec2(1f, 0f) }));
            T.True(!Polygons.IsConvex(Enumerable.Repeat(Vec2.Zero, 5).ToList()));
            T.True(!Polygons.IsConvex(new Vec2[0]));
        }

        [Test]
        static void odd_input_is_safe()
        {
            T.True(Polygons.Union(new List<List<Vec2>>()).Count == 0);
            T.True(Polygons.Union(L(new List<Vec2> { Vec2.Zero, new Vec2(1f, 0f) })).Count == 0);
            T.True(Polygons.Union(L(new List<Vec2> { Vec2.Zero, new Vec2(float.NaN, 0f), new Vec2(1f, 1f) })).Count == 0);
            T.True(Polygons.Union(L(new List<Vec2> { Vec2.Zero, new Vec2(float.PositiveInfinity, 0f), new Vec2(1f, 1f) })).Count == 0);
            // Nothing but a point or a line: no area, no loops, no panic.
            T.True(Polygons.Area(Polygons.Union(L(Enumerable.Repeat(new Vec2(3f, 3f), 4).ToList(), R(0f, 0f, 0f, 9f)))) < 1e-6);
            // Far out and tiny: left as they are or united, never a panic.
            List<List<Vec2>> far = Polygons.Union(L(R(1e20f, 0f, 2e20f, 1e20f), R(0f, 0f, 1f, 1f), R(0.5f, 0.5f, 2f, 2f)));
            T.True(far.All(l => l.All(p => p.IsFinite())));
            List<List<Vec2>> tiny = Polygons.Union(L(R(0f, 0f, 1e-20f, 1e-20f), R(0f, 0f, 1e-20f, 2e-20f)));
            T.True(tiny.All(l => l.All(p => p.IsFinite())));
            List<List<Vec2>> wide = Polygons.Union(L(R(-1e9f, -1e9f, 1e9f, 1e9f), R(0f, 0f, 2e9f, 2e9f)));
            T.True(Close(Polygons.Area(wide) / 7e18, 1.0, 1e-3));
        }

        // Ours, for the grid union that stands in for i_overlay: a shallow crossing, a T-junction, collinear overlap, a
        // pinch where two loops touch at a corner, and nested opposite loops, each against areas worked by hand.
        [Test]
        static void grid_union_matches_hand_worked_areas()
        {
            // Two long thin bars crossing at a shallow angle.
            List<List<Vec2>> output = Polygons.Union(L(new List<Vec2> { new Vec2(0f, 0f), new Vec2(100f, 1f), new Vec2(100f, 2f), new Vec2(0f, 1f) }, new List<Vec2> { new Vec2(0f, 2f), new Vec2(100f, 0f), new Vec2(100f, 1f), new Vec2(0f, 3f) }));
            T.True(Polygons.Area(output) < 200.0 && Polygons.Area(output) > 100.0, Polygons.Area(output).ToString());
            // A T: one rect's edge ends in the middle of another's.
            output = Polygons.Union(L(R(0f, 0f, 30f, 10f), R(10f, 10f, 20f, 30f)));
            T.Eq(output.Count, 1);
            T.True(Close(Polygons.Area(output), 500.0, 1e-3), Polygons.Area(output).ToString());
            // Overlapping along part of an edge.
            output = Polygons.Union(L(R(0f, 0f, 10f, 10f), R(10f, 5f, 20f, 15f)));
            T.Eq(output.Count, 1);
            T.True(Close(Polygons.Area(output), 200.0, 1e-3));
            // Touching at one corner only: two loops, no area lost.
            output = Polygons.Union(L(R(0f, 0f, 10f, 10f), R(10f, 10f, 20f, 20f)));
            T.Eq(output.Count, 2);
            T.True(Close(Polygons.Area(output), 200.0, 1e-3));
            // A loop inside another going the other way is a hole; going the same way it is covered once.
            List<Vec2> inner = R(2f, 2f, 8f, 8f);
            inner.Reverse();
            output = Polygons.Union(L(R(0f, 0f, 10f, 10f), inner));
            T.Eq(output.Count, 2);
            T.True(Close(Polygons.Area(output), 64.0, 1e-3));
            // Every loop that comes out has the inside on one side: the non-zero and even-odd fills agree.
            Path p = new Path();
            foreach (List<Vec2> loop in Polygons.Union(L(R(0f, 0f, 10f, 10f), R(5f, 5f, 15f, 15f), inner)))
            {
                p.MoveTo(loop[0]);
                for (int i = 1; i < loop.Count; i++) p.LineTo(loop[i]);
                p.Close();
            }
            for (float y = 0.5f; y < 15f; y += 1f)
                for (float x = 0.5f; x < 15f; x += 1f)
                    T.Eq(p.Contains(new Vec2(x, y), Affine.Identity, FillRule.NonZero), p.Contains(new Vec2(x, y), Affine.Identity, FillRule.EvenOdd), x + "," + y);
        }

        static List<Vec2> Q(params float[] xy)
        {
            List<Vec2> l = new List<Vec2>();
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new Vec2(xy[i], xy[i + 1]));
            return l;
        }

        // Ours, for the grid union: loops come apart and join where i_overlay's do. Holes touching at a point are two
        // holes; a hole touching the outer boundary at a point is part of that boundary. The case and its answer (3
        // loops of 40, 4 and 4 points, area 1875) are from i_overlay 9.2.0 through upstream's union, from the cross-check
        // of 221 cases (agents/a2-scratch/unioncheck).
        [Test]
        static void grid_union_traces_loops_as_i_overlay_does()
        {
            List<List<Vec2>> rects = new List<List<Vec2>>
            {
                Q(20f, 25f, 40f, 25f, 40f, 10f, 20f, 10f),
                Q(45f, 20f, 60f, 20f, 60f, 40f, 45f, 40f),
                Q(0f, 30f, 15f, 30f, 15f, 45f, 0f, 45f),
                Q(40f, 40f, 50f, 40f, 50f, 60f, 40f, 60f),
                Q(20f, 20f, 30f, 20f, 30f, 15f, 20f, 15f),
                Q(10f, 10f, 25f, 10f, 25f, 30f, 10f, 30f),
                Q(30f, 35f, 35f, 35f, 35f, 45f, 30f, 45f),
                Q(5f, 20f, 20f, 20f, 20f, 40f, 5f, 40f),
                Q(45f, 10f, 50f, 10f, 50f, 30f, 45f, 30f),
                Q(15f, 15f, 25f, 15f, 25f, 25f, 15f, 25f),
                Q(25f, 15f, 35f, 15f, 35f, 10f, 25f, 10f),
                Q(30f, 30f, 40f, 30f, 40f, 50f, 30f, 50f),
                Q(15f, 35f, 25f, 35f, 25f, 55f, 15f, 55f),
                Q(35f, 35f, 45f, 35f, 45f, 40f, 35f, 40f),
                Q(25f, 30f, 35f, 30f, 35f, 50f, 25f, 50f),
                Q(20f, 40f, 30f, 40f, 30f, 20f, 20f, 20f),
                Q(30f, 5f, 50f, 5f, 50f, 15f, 30f, 15f),
                Q(20f, 40f, 35f, 40f, 35f, 50f, 20f, 50f),
                Q(40f, 20f, 45f, 20f, 45f, 25f, 40f, 25f),
                Q(35f, 30f, 55f, 30f, 55f, 35f, 35f, 35f),
                Q(40f, 35f, 60f, 35f, 60f, 30f, 40f, 30f)
            };
            List<List<Vec2>> got = Polygons.Union(rects);
            T.SeqEq(got.Select(l => l.Count).OrderBy(n => n).ToList(), new List<int> { 4, 4, 40 });
            T.True(Math.Abs(Polygons.Area(got) - 1875.0) < 1e-6, Polygons.Area(got).ToString());
            // Two squares touching at a corner stay two loops.
            T.Eq(Polygons.Union(new List<List<Vec2>> { Q(0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f), Q(1f, 1f, 2f, 1f, 2f, 2f, 1f, 2f) }).Count, 2);
        }
    }
}
#endif
