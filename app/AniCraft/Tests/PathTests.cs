#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/path.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomPathTests
    {
        // Shoelace area of a polygon.
        internal static double PolyArea(IList<Vec2> pts)
        {
            int n = pts.Count;
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = pts[i], b = pts[(i + 1) % n];
                sum += (double)a.X * b.Y - (double)b.X * a.Y;
            }
            return sum * 0.5;
        }

        static Path Svg(string s) { string error; Path p = Path.FromSvg(s, out error); if (p == null) T.Fail(s + ": " + error); return p; }
        static bool SvgFails(string s) { string error; return Path.FromSvg(s, out error) == null && error != null; }

        // ADR 0080: a regular polygon's corners are on its circle, its first straight up, and its
        // area is n/2 * r^2 * sin(2pi/n).
        [Test]
        static void polystar_polygon_is_regular()
        {
            foreach (uint n in new uint[] { 3, 4, 5, 6, 8, 12, 32 })
            {
                float r = 50f;
                List<Vec2> pts = Path.PolystarCorners(10f, -20f, r, n, false, 0.3f);
                T.Eq(pts.Count, (int)n);
                T.True(Math.Abs(pts[0].X - 10f) < 1e-4f && Math.Abs(pts[0].Y - (-20f - r)) < 1e-4f, "first corner straight up: " + pts[0]);
                foreach (Vec2 p in pts) T.True(Math.Abs((p - new Vec2(10f, -20f)).Length() - r) < 1e-3f);
                double want = n / 2.0 * (double)(r * r) * Math.Sin(Math.PI * 2 / n);
                double got = PolyArea(pts);
                T.True(Math.Abs(Math.Abs(got) - want) < want * 1e-5, "n " + n + ": " + got + " vs " + want);
                // Clockwise on screen (y down): positive shoelace area.
                T.True(got > 0.0);
                // The path is the same polygon.
                T.Eq(Path.Polystar(10f, -20f, r, n, false, 0.3f).Cmds.Count, (int)n + 1);
            }
        }

        // ADR 0080: a star's inner corners are at r * size * cos(pi/n): at 1 they lie on the
        // polygon's edges (the star covers exactly the polygon), at 0 in the centre, and its area
        // is n * r * r_in * sin(pi/n).
        [Test]
        static void polystar_star_point_size()
        {
            float r = 80f;
            foreach (uint n in new uint[] { 3, 5, 7, 32 })
            {
                double half = Math.PI / n;
                foreach (float size in new[] { 0f, 0.25f, 0.5f, 1f })
                {
                    List<Vec2> pts = Path.PolystarCorners(0f, 0f, r, n, true, size);
                    T.Eq(pts.Count, 2 * (int)n);
                    double inner = (double)r * size * Math.Cos(half);
                    T.True(Math.Abs(Path.StarInnerRadius(r, n, size) - inner) < 1e-3);
                    for (int i = 0; i < pts.Count; i++)
                    {
                        double w = i % 2 == 0 ? r : inner;
                        T.True(Math.Abs(pts[i].Length() - w) < 1e-3, "n " + n + " size " + size + " corner " + i);
                    }
                    double want = n * (double)r * inner * Math.Sin(half);
                    T.True(Math.Abs(PolyArea(pts) - want) <= want * 1e-4 + 1e-3, "n " + n + " size " + size);
                }
                // Point size 1: the area of the polygon through the tips.
                double full = PolyArea(Path.PolystarCorners(0f, 0f, r, n, true, 1f));
                double poly = PolyArea(Path.PolystarCorners(0f, 0f, r, n, false, 1f));
                T.True(Math.Abs(full - poly) < poly * 1e-5);
            }
            // Out of range and not a number: clamped, or the default.
            T.Eq(Path.StarInnerRadius(10f, 5, 3f), Path.StarInnerRadius(10f, 5, 1f));
            T.Eq(Path.StarInnerRadius(10f, 5, -1f), 0f);
            T.Eq(Path.StarInnerRadius(10f, 5, float.NaN), Path.StarInnerRadius(10f, 5, 0.5f));
            T.Eq(Path.PolystarCorners(0f, 0f, 1f, 0, false, 0.5f).Count, 3);
            T.Eq(Path.PolystarCorners(0f, 0f, 1f, uint.MaxValue, false, 0.5f).Count, (int)Path.PolystarMaxSides);
        }

        // Corner radii are each their own: a zero corner is the corner, a positive one stays
        // inside the rectangle and leaves the corner out, a negative one cuts further in.
        [Test]
        static void corner_rect_rounds_each_corner_its_own_way()
        {
            Path plain = Path.CornerRect(0f, 0f, 100f, 60f, new float[4]);
            T.Eq(plain.Cmds.Count, Path.Rect(0f, 0f, 100f, 60f).Cmds.Count);
            Path p = Path.CornerRect(0f, 0f, 100f, 60f, new[] { 20f, 0f, -20f, 500f });
            Rect b = p.Bounds();
            T.Eq(b.Min, new Vec2(0f, 0f));
            T.Eq(b.Max, new Vec2(100f, 60f));
            Func<float, float, bool> inside = (x, y) => p.Contains(new Vec2(x, y), Affine.Identity, FillRule.NonZero);
            T.True(!inside(2f, 2f), "the rounded top-left corner is cut");
            T.True(inside(98f, 2f), "the square top-right corner is whole");
            T.True(!inside(90f, 50f) && inside(78f, 38f), "the inverted corner cuts a quarter circle out");
            T.True(!inside(5f, 55f) && inside(30f, 30f), "a radius past half the side is held to it");
            // Every radius zero or not, the outline is one closed loop.
            T.Eq(p.Cmds.Count(c => c.Kind == PathKind.MoveTo), 1);
            T.True(Path.CornerRect(0f, 0f, 10f, 10f, new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1f }).Bounds().Max.IsFinite());
        }

        // The oval's parts: whole with no hole is the Oval tool's outline; a part runs clockwise
        // from its start angle; a hole is a hole; an open part has no closing edge.
        [Test]
        static void oval_part_draws_pies_rings_and_arcs()
        {
            T.Eq(Path.OvalPart(new Vec2(5f, 6f), new Vec2(40f, 20f), 0f, 0f, 0f, true), Path.Ellipse8(5f, 6f, 40f, 20f));
            T.Eq(Path.OvalPart(new Vec2(5f, 6f), new Vec2(40f, 20f), 90f, 450f, 0f, true), Path.Ellipse8(5f, 6f, 40f, 20f));
            Func<Path, float, float, bool> inside = (q, x, y) => q.Contains(new Vec2(x, y), Affine.Identity, FillRule.NonZero);
            // The quarter from three o'clock to six o'clock (down is clockwise on the screen).
            Path pie = Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 50f), 0f, 90f, 0f, true);
            T.True(inside(pie, 20f, 20f) && !inside(pie, 20f, -20f) && !inside(pie, -20f, 20f));
            // The other three quarters.
            Path rest = Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 50f), 90f, 0f, 0f, true);
            T.True(!inside(rest, 20f, 20f) && inside(rest, 20f, -20f) && inside(rest, -20f, 20f));
            Path ring = Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 50f), 0f, 0f, 0.5f, true);
            T.True(!inside(ring, 0f, 0f) && inside(ring, 40f, 0f));
            T.True(!ring.Contains(Vec2.Zero, Affine.Identity, FillRule.EvenOdd));
            Path ringPart = Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 50f), 0f, 90f, 0.5f, true);
            T.True(!inside(ringPart, 10f, 10f) && inside(ringPart, 28f, 28f));
            Path arc = Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 50f), 0f, 90f, 0f, false);
            T.True(!arc.Cmds.Any(c => c.Kind == PathKind.Close || c.Kind == PathKind.LineTo));
            // Points of the arc are on the oval.
            foreach (Polyline pl in Path.OvalPart(new Vec2(0f, 0f), new Vec2(50f, 30f), 10f, 300f, 0f, false).Flatten(Affine.Identity, 0.01f))
                foreach (Vec2 q in pl.Points)
                {
                    float r = Rs.Hypot(q.X / 50f, q.Y / 30f);
                    T.True(Math.Abs(r - 1f) < 2e-3f, q + ": " + r);
                }
            T.True(Path.OvalPart(new Vec2(0f, 0f), new Vec2(5f, 5f), float.NaN, float.PositiveInfinity, float.NaN, true).Bounds().Max.IsFinite());
        }

        [Test]
        static void rounded_rect_negative_size_matches_rect_bounds()
        {
            foreach (float[] wh in new[] { new[] { -10f, 10f }, new[] { 10f, -10f }, new[] { -10f, -10f } })
            {
                Rect b = Path.RoundedRect(0f, 0f, wh[0], wh[1], 2f).Bounds();
                Rect e = Path.Rect(0f, 0f, wh[0], wh[1]).Bounds();
                T.Eq(b, e, "w=" + wh[0] + " h=" + wh[1]);
            }
        }

        // Upstream goes through serde_json; here the same SVG text the JSON string holds.
        [Test]
        static void non_finite_coordinates_round_trip_as_zero()
        {
            Path p = new Path();
            p.Cmds.Add(PathCmd.MoveTo(new Vec2(0f, 0f)));
            p.Cmds.Add(PathCmd.LineTo(new Vec2(float.PositiveInfinity, 1f)));
            p.Cmds.Add(PathCmd.LineTo(new Vec2(float.NaN, float.NegativeInfinity)));
            Path back = Svg(p.ToSvg());
            T.SeqEq(back.Cmds, new[] { PathCmd.MoveTo(new Vec2(0f, 0f)), PathCmd.LineTo(new Vec2(0f, 1f)), PathCmd.LineTo(new Vec2(0f, 0f)) });
        }

        [Test]
        static void flatten_rect_is_closed_polygon()
        {
            List<Polyline> pls = Path.Rect(0f, 0f, 10f, 5f).Flatten(Affine.Identity, 0.1f);
            T.Eq(pls.Count, 1);
            T.True(pls[0].Closed);
            T.Eq(pls[0].Points.Count, 4);
        }

        [Test]
        static void ellipse_flatten_within_tolerance()
        {
            float r = 100f;
            List<Polyline> pls = Path.Ellipse(0f, 0f, r, r).Flatten(Affine.Identity, 0.1f);
            foreach (Vec2 p in pls[0].Points) T.True(Math.Abs(p.Length() - r) < 0.2f, Rs.Display(p.Length()));
            // tighter tolerance yields more points
            List<Polyline> fine = Path.Ellipse(0f, 0f, r, r).Flatten(Affine.Identity, 0.01f);
            T.True(fine[0].Points.Count > pls[0].Points.Count);
        }

        [Test]
        static void contains_respects_fill_rule()
        {
            Path p = Path.Rect(0f, 0f, 10f, 10f);
            p.Cmds.AddRange(Path.Rect(2f, 2f, 6f, 6f).Cmds); // same winding -> hole only with even-odd
            Vec2 c = new Vec2(5f, 5f);
            T.True(p.Contains(c, Affine.Identity, FillRule.NonZero));
            T.True(!p.Contains(c, Affine.Identity, FillRule.EvenOdd));
            T.True(!p.Contains(new Vec2(11f, 5f), Affine.Identity, FillRule.NonZero));
        }

        [Test]
        static void hostile_curves_are_bounded()
        {
            Path p = new Path();
            p.MoveTo(Vec2.Zero).CubicTo(new Vec2(1e30f, 0f), new Vec2(float.NaN, 1f), new Vec2(1f, 1f));
            List<Polyline> pls = p.Flatten(Affine.Identity, 0.1f);
            T.True(pls.All(pl => pl.Points.Count <= Path.MaxSegmentsPerCurve + 1));
        }

        [Test]
        static void svg_round_trip_is_exact()
        {
            Path p = Path.RoundedRect(-1.5f, 2.25f, 100f, 33.333f, 7f);
            p.Cmds.AddRange(Path.Star(1e-7f, -3e5f, 12f, 5f, 7).Cmds);
            p.QuadTo(new Vec2(0.1f, 0.2f), new Vec2(1f / 3f, -0f));
            string s = p.ToSvg();
            T.Eq(Svg(s), p);
            T.True(s.StartsWith("M", StringComparison.Ordinal));
        }

        static string Repeat(string s, int n) { StringBuilder b = new StringBuilder(); for (int i = 0; i < n; i++) b.Append(s); return b.ToString(); }

        [Test]
        static void svg_implicit_commands_survive_streaming_batches()
        {
            string[] commands = { "L", "Q", "C" };
            string[] groups = { "1 0", "1 1 2 0", "1 1 2 1 3 0" };
            int[][] counts = { new[] { 4, 8, 5 }, new[] { 2, 4, 3 }, new[] { 2, 4, 3 } };
            for (int k = 0; k < 3; k++)
                foreach (int count in counts[k])
                {
                    string operands = string.Join(" ", Enumerable.Repeat(groups[k], count).ToArray());
                    string implicitForm = "M0 0" + commands[k] + operands;
                    string explicitForm = "M0 0" + Repeat(commands[k] + groups[k], count);
                    foreach (string suffix in new[] { "", "Z", "L9 9" })
                        T.Eq(Svg(implicitForm + suffix), Svg(explicitForm + suffix), implicitForm + " with suffix " + suffix);
                }
        }

        [Test]
        static void svg_moveto_repeats_become_lines_across_streaming_batches()
        {
            foreach (int count in new[] { 2, 4, 8, 5, 9 })
            {
                string[] points = Enumerable.Range(0, count).Select(i => i + " " + (i * 2)).ToArray();
                string implicitForm = "M" + string.Join(" ", points);
                string explicitForm = "M0 0L" + string.Join("L", points.Skip(1).ToArray());
                string[,] suffixes = { { "", "" }, { "Z", "Z" }, { "M20 20 30 30", "M20 20L30 30" }, { "ZM20 20 30 30", "ZM20 20L30 30" }, { "L40 40M50 50 60 60", "L40 40M50 50L60 60" } };
                for (int s = 0; s < suffixes.GetLength(0); s++)
                    T.Eq(Svg(implicitForm + suffixes[s, 0]), Svg(explicitForm + suffixes[s, 1]), implicitForm + " with suffix " + suffixes[s, 0]);
            }
        }

        [Test]
        static void svg_streaming_batches_still_reject_incomplete_commands()
        {
            string[] commands = { "M", "L", "Q", "C" };
            string[] completes = { "M0 0 1 0 2 0 3 0", "M0 0L1 0 2 0 3 0 4 0", "M0 0Q1 1 2 0 3 1 4 0", "M0 0C1 1 2 1 3 0 4 1 5 1 6 0" };
            for (int k = 0; k < 4; k++)
            {
                string different = commands[k] == "L" ? "Q" : "L";
                foreach (string invalid in new[] { "M0 0" + commands[k], completes[k] + commands[k], completes[k] + different, completes[k] + " 9" })
                    T.True(SvgFails(invalid), invalid);
            }
        }

        [Test]
        static void svg_parser_rejects_garbage_without_panicking()
        {
            foreach (string bad in new[] { "L", "M 1", "Z 3", "12 M", "M1 2 x", "M nan 1", "M 1e99 1", "M1 2L", "C1 2 3 4 5" })
                T.True(SvgFails(bad), bad);
            T.Eq(Svg(""), new Path());
            T.Eq(Svg("M1,2 L3,4 5,6 z").Cmds.Count, 4);
            T.Eq(Svg("M1e-3 2E+2").Cmds[0], PathCmd.MoveTo(new Vec2(1e-3f, 200f)));
        }

        // legacy_json_paths_still_load waits for the document reader (the doc crate), which reads the `{"cmds": [...]}`
        // form into commands for Path.FromLegacy; here the writing half: the SVG text upstream expects.
        [Test]
        static void legacy_json_paths_write_as_svg()
        {
            string error;
            Path p = Path.FromLegacy(new List<PathCmd> { PathCmd.MoveTo(new Vec2(1f, 2f)), PathCmd.LineTo(new Vec2(3f, 4f)), PathCmd.Close }, out error);
            T.Eq(p.Cmds.Count, 3);
            T.Eq(p.ToSvg(), "M1 2L3 4Z");
        }

        [Test]
        static void lerp_requires_matching_structure()
        {
            Path a = Path.Rect(0f, 0f, 10f, 10f);
            Path b = Path.Rect(10f, 10f, 20f, 20f);
            Path m = a.Lerp(b, 0.5f);
            T.Eq(m.Bounds(), new Rect(5f, 5f, 20f, 20f));
            T.True(a.Lerp(Path.Ellipse(0f, 0f, 1f, 1f), 0.5f) == null);
        }

        // Ours: Rust's `{}` spelling of numbers, which the SVG text depends on.
        [Test]
        static void numbers_written_as_rust_writes_them()
        {
            T.Eq(Rs.Display(1e-7f), "0.0000001");
            T.Eq(Rs.Display(-3e5f), "-300000");
            T.Eq(Rs.Display(-0f), "-0");
            T.Eq(Rs.Display(0.1f), "0.1");
            T.Eq(Rs.Display(1f / 3f), "0.33333334");
            T.Eq(Rs.Display(33.333f), "33.333");
            T.Eq(Rs.Display(float.MaxValue), "340282350000000000000000000000000000000");
            T.Eq(Rs.Display(0.1), "0.1");
            T.Eq(Rs.Display(1.0 / 3.0), "0.3333333333333333");
        }
    }
}
#endif
