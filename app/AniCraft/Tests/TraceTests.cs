#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/trace.rs and pressure.rs tests at
// dda7d283, MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomTraceTests
    {
        static float[] Grid(int w, int h, Func<int, int, bool> inside)
        {
            float[] v = new float[w * h];
            for (int i = 0; i < w * h; i++) v[i] = inside(i % w, i / w) ? 1f : 0f;
            return v;
        }

        static bool In(int v, int lo, int hi) { return v >= lo && v < hi; }

        // A staircase along a diagonal becomes the diagonal; corners farther out than the
        // tolerance stay, and a triangle is never thinned.
        [Test]
        static void simplify_loop_keeps_what_the_tolerance_asks()
        {
            List<Vec2> stairs = new List<Vec2> { new Vec2(0f, 0f) };
            for (int i = 0; i < 50; i++)
            {
                stairs.Add(new Vec2(i + 1f, i));
                stairs.Add(new Vec2(i + 1f, i + 1f));
            }
            stairs.Add(new Vec2(0f, 50f));
            List<Vec2> output = Trace.SimplifyLoop(stairs, 1f);
            T.True(output.Count < 8, output.Count + " points left");
            foreach (Vec2 corner in new[] { new Vec2(0f, 0f), new Vec2(50f, 50f), new Vec2(0f, 50f) }) T.True(output.Contains(corner), corner + " stays");
            foreach (Vec2 p in stairs)
            {
                float d = float.MaxValue;
                for (int i = 0; i < output.Count; i++) d = Rs.Min(d, Geo.SegmentDistance(p, output[i], output[(i + 1) % output.Count]));
                T.True(d <= 1f + 1e-4f, p + " is " + d + " away");
            }
            T.SeqEq(Trace.SimplifyLoop(stairs, 0f), stairs);
            Vec2[] tri = { new Vec2(0f, 0f), new Vec2(1f, 0f), new Vec2(0f, 1f) };
            T.SeqEq(Trace.SimplifyLoop(tri, 100f), tri);
            // A long loop is no deeper for the machine than a short one.
            List<Vec2> ring = Enumerable.Range(0, 200000).Select(i => { float a = i * 3.1e-5f; return new Vec2(Rs.Cos(a) * 1e4f, Rs.Sin(a) * 1e4f); }).ToList();
            T.True(Trace.SimplifyLoop(ring, 0.5f).Count < ring.Count);
        }

        [Test]
        static void a_square_and_a_ring()
        {
            float[] sq = Grid(10, 10, (x, y) => In(x, 2, 8) && In(y, 2, 8));
            List<List<Vec2>> loops = Trace.Contours(sq, 10, 10);
            T.Eq(loops.Count, 1);
            float lo = loops[0].Select(p => p.X).Aggregate(float.PositiveInfinity, Rs.Min), hi = loops[0].Select(p => p.X).Aggregate(0f, Rs.Max);
            T.True(Math.Abs(lo - 2f) < 0.01f && Math.Abs(hi - 8f) < 0.01f, lo + ".." + hi + ": edges halfway between cells");
            // A ring has an outer boundary and a hole.
            float[] ring = Grid(20, 20, (x, y) => In(x, 2, 18) && In(y, 2, 18) && !(In(x, 7, 13) && In(y, 7, 13)));
            T.Eq(Trace.Contours(ring, 20, 20).Count, 2);
            // A mask of the same cells: the same two loops, on the cells' corners exactly.
            byte[] mask = ring.Select(v => (byte)(v > 0.5f ? 1 : 0)).ToArray();
            List<List<Vec2>> exact = Trace.MaskOutlines(mask, 20, 20);
            T.SeqEq(exact.Select(l => l.Count).ToList(), new List<int> { 4, 4 });
            foreach (Vec2 corner in new[] { new Vec2(2f, 2f), new Vec2(18f, 18f), new Vec2(7f, 7f), new Vec2(13f, 13f) })
                T.True(exact.Any(l => l.Contains(corner)), corner + " in the outlines");
            T.True(Trace.MaskOutlines(mask, 20, 19).Count == 0, "a size that disagrees traces nothing");
            // An L of three cells has six corners and the area of three cells.
            List<List<Vec2>> l3 = Trace.MaskOutlines(new byte[] { 1, 0, 1, 1 }, 2, 2);
            T.Eq(l3.Count, 1);
            T.Eq(l3[0].Count, 6);
            T.True(Math.Abs(Math.Abs(Polygons.Area(l3)) - 3.0) < 1e-6);
            // Two cells touching at a corner: their squares, meeting at the point between them
            // (one outline that passes through it twice).
            List<List<Vec2>> two = Trace.MaskOutlines(new byte[] { 1, 0, 0, 1 }, 2, 2);
            T.Eq(two.Sum(l => l.Count), 8);
            T.Eq(two.SelectMany(l => l).Count(p => p == new Vec2(1f, 1f)), 2);
            T.True(two.SelectMany(l => l).All(p => Rs.Fract(p.X) == 0f && Rs.Fract(p.Y) == 0f));
        }

        [Test]
        static void mismatched_sizes_are_empty_not_a_panic()
        {
            T.True(Trace.Contours(Enumerable.Repeat(1f, 10).ToArray(), 3, 3).Count == 0);
            T.True(Trace.Contours(new float[0], 0, 0).Count == 0);
            T.Eq(Trace.Contours(new[] { 1f }, 1, 1).Count, 1, "a single cell touching the border");
        }
    }

    internal static class GeomPressureTests
    {
        static float[] P(float x, float y) { return new[] { x, y }; }

        static bool SamePoints(PressureCurve c, params float[][] want)
        {
            float[][] got = c.Points();
            if (got.Length != want.Length) return false;
            for (int i = 0; i < got.Length; i++) if (got[i][0] != want[i][0] || got[i][1] != want[i][1]) return false;
            return true;
        }

        [Test]
        static void presets_map_as_named()
        {
            foreach (float x in new[] { 0f, 0.1f, 0.25f, 0.5f, 0.8f, 1f }) T.True(Math.Abs(PressureCurve.Linear.Map(x) - x) < 1e-5f, "linear at " + x);
            // Soft paints wider than linear at a light touch, firm narrower; all meet at the ends.
            foreach (float x in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f }) T.True(PressureCurve.Soft.Map(x) > x + 0.02f && PressureCurve.Firm.Map(x) < x - 0.02f, x.ToString());
            foreach (PressureCurve c in new[] { PressureCurve.Soft, PressureCurve.Firm })
            {
                T.True(c.Map(0f) == 0f && c.Map(1f) == 1f);
                T.True(Math.Abs(c.Map(0.3f) - c.Points()[1][1]) < 1e-5f || Math.Abs(c.Map(0.6f) - c.Points()[1][1]) < 1e-5f, "passes through its point");
            }
            PressureCurve soft = PressureCurve.Preset("soft");
            T.Eq(soft == null ? null : soft.PresetKey(), "soft");
            T.True(PressureCurve.New(new[] { P(0f, 0.2f), P(1f, 0.9f) }).PresetKey() == null);
        }

        [Test]
        static void rising_curves_never_dip_or_overshoot()
        {
            PressureCurve c = PressureCurve.New(new[] { P(0f, 0f), P(0.1f, 0.9f), P(0.15f, 0.92f), P(1f, 1f) });
            float prev = -1f;
            for (int i = 0; i <= 1000; i++)
            {
                float y = c.Map(i / 1000f);
                T.True(y >= prev - 1e-6f && y >= 0f && y <= 1f, "at " + i + ": " + y + " after " + prev);
                prev = y;
            }
        }

        // Upstream's last check writes the curve to JSON and reads it back (serde, as `[[x, y], ...]`); here the
        // same round trip goes through the list of points that file form is.
        [Test]
        static void untrusted_points_are_sanitized()
        {
            PressureCurve c = PressureCurve.New(new[] { P(float.NaN, 0f), P(0.5f, 2f), P(0.51f, 0.4f), P(-3f, 0.1f) });
            // (-3, 0.1) clamps to (0, 0.1); 0.5 and 0.51 merge (the last wins); an end at 1 holds.
            T.True(SamePoints(c, P(0f, 0.1f), P(0.5f, 0.4f), P(1f, 0.4f)), c.ToString());
            T.Eq(PressureCurve.New(new float[0][]), PressureCurve.Linear);
            float[][] many = Enumerable.Range(0, 100).Select(i => P(i / 99f, 0.5f)).ToArray();
            c = PressureCurve.New(many);
            float[][] pts = c.Points();
            T.True(pts.Length <= PressureCurve.MaxCurvePoints && pts[pts.Length - 1][0] == 1f && pts[pts.Length - 1][1] == 0.5f);
            T.Eq(c.Map(float.NaN), 0.5f);
            // Moving the end points only moves them up and down; adding and removing.
            c = PressureCurve.Linear.WithPoint(0, P(0.7f, 0.2f));
            T.True(SamePoints(c, P(0f, 0.2f), P(1f, 1f)), c.ToString());
            c = c.WithPoint(9, P(0.5f, 0.9f));
            T.Eq(c.Count, 3);
            T.Eq(c.WithoutPoint(1).Count, 2);
            T.Eq(c.WithoutPoint(0).Count, 3, "ends stay");
            // A file's curve round-trips.
            T.Eq(PressureCurve.New(PressureCurve.Soft.Points()), PressureCurve.Soft);
        }
    }
}
#endif
