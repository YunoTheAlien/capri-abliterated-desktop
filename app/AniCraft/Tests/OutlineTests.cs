#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/outline_tests.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;
    using LineCap = CapriDesktop.AniCraft.Geom.Outline.LineCap;
    using LineJoin = CapriDesktop.AniCraft.Geom.Outline.LineJoin;
    using StrokeShape = CapriDesktop.AniCraft.Geom.Outline.StrokeShape;

    // Outlines of strokes and offsets of fills (ADR 0109), against areas known in closed form and
    // against the distance to the path.
    internal static class GeomOutlineTests
    {
        const float PI = Rs.Pi;

        static bool InsideLoop(Vec2 p, List<Vec2> pts)
        {
            int n = pts.Count;
            bool odd = false;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = pts[i], b = pts[(i + 1) % n];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) odd = !odd;
            }
            return odd;
        }

        // The area an even-odd path of loops that don't cross fills: each loop's area, counted
        // negative when it lies inside an odd number of the others (a hole).
        static float Area(Path path)
        {
            List<Polyline> loops = path.Flatten(Affine.Identity, 0.002f);
            float total = 0f;
            for (int i = 0; i < loops.Count; i++)
            {
                List<Vec2> pts = loops[i].Points;
                if (pts.Count < 3) continue;
                // A point just inside the loop's first edge.
                Vec2 a = pts[0], b = pts[1];
                Vec2 n = (b - a).Normalized().Perp() * 0.01f;
                Vec2 mid = a.Lerp(b, 0.5f);
                Vec2 probe = InsideLoop(mid + n, pts) ? mid + n : mid - n;
                int depth = 0;
                for (int j = 0; j < loops.Count; j++)
                    if (j != i && InsideLoop(probe, loops[j].Points)) depth++;
                int m = pts.Count;
                float signed = 0f;
                for (int k = 0; k < m; k++) signed += pts[k].Cross(pts[(k + 1) % m]);
                signed *= 0.5f;
                total += Math.Abs(signed) * (depth % 2 == 0 ? 1f : -1f);
            }
            return total;
        }

        static int Loops(Path path) { return path.Cmds.Count(c => c.Kind == PathKind.MoveTo); }

        static StrokeShape Shape(float hw, LineCap cap, LineJoin join)
        {
            StrokeShape s = StrokeShape.Round(hw);
            s.Cap = cap;
            s.Join = join;
            return s;
        }

        static bool Close(float a, float b, float tol) { return Math.Abs(a - b) <= tol; }

        static Path Polyline(params float[] xy)
        {
            Path p = new Path();
            for (int i = 0; i + 1 < xy.Length; i += 2)
            {
                if (i == 0) p.MoveTo(new Vec2(xy[i], xy[i + 1]));
                else p.LineTo(new Vec2(xy[i], xy[i + 1]));
            }
            return p;
        }

        static Path Svg(string d)
        {
            string err;
            Path p = Path.FromSvg(d, out err);
            if (p == null) T.Fail(err);
            return p;
        }

        static int CountKind(Path p, PathKind k) { return p.Cmds.Count(c => c.Kind == k); }

        [Test]
        static void a_straight_line_with_butt_caps_is_exactly_its_rectangle()
        {
            Path line = Path.Line(new Vec2(10f, 20f), new Vec2(110f, 20f));
            Path o = Outline.StrokeOutline(line, Shape(4f, LineCap.Butt, LineJoin.Round));
            T.Eq(Loops(o), 1);
            T.Eq(o.Cmds.Count, 6, "four corners and a close: " + o.ToSvg());
            T.Eq(o.Bounds(), new Rect(10f, 16f, 110f, 24f));
            T.True(Close(Area(o), 800f, 1e-2f));
        }

        [Test]
        static void caps_add_what_they_should()
        {
            Path line = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 0f));
            Path round = Outline.StrokeOutline(line, Shape(5f, LineCap.Round, LineJoin.Round));
            T.True(Close(Area(round), 1000f + PI * 25f, 0.05f), Area(round).ToString());
            T.Eq(round.Bounds(), new Rect(-5f, -5f, 105f, 5f));
            // Two straight sides and two half circles of two curves each.
            T.Eq(CountKind(round, PathKind.CubicTo), 4, round.ToSvg());
            Path square = Outline.StrokeOutline(line, Shape(5f, LineCap.Square, LineJoin.Round));
            T.True(Close(Area(square), 1100f, 1e-2f));
            T.Eq(square.Cmds.Count, 6, square.ToSvg());
        }

        [Test]
        static void corners_take_their_join()
        {
            // A right angle, 10 wide, butt ends: the two arms cover 1975; the corner adds its join.
            Path bend = Polyline(0f, 0f, 100f, 0f, 100f, 100f);
            Func<LineJoin, float, float> of = (join, limit) =>
            {
                StrokeShape s = Shape(5f, LineCap.Butt, join);
                s.MiterLimit = limit;
                return Area(Outline.StrokeOutline(bend, s));
            };
            T.True(Close(of(LineJoin.Bevel, 4f), 1975f + 12.5f, 0.02f), of(LineJoin.Bevel, 4f).ToString());
            T.True(Close(of(LineJoin.Miter, 4f), 1975f + 25f, 0.02f), of(LineJoin.Miter, 4f).ToString());
            T.True(Close(of(LineJoin.Round, 4f), 1975f + PI * 25f / 4f, 0.05f), of(LineJoin.Round, 4f).ToString());
            // A right angle's miter is sqrt 2 half-widths long: a limit of 1.2 bevels it.
            T.True(Close(of(LineJoin.Miter, 1.2f), 1975f + 12.5f, 0.02f));
            // A mitered rectangle's outline is two rectangles.
            Path rect = Outline.StrokeOutline(Path.Rect(0f, 0f, 100f, 50f), Shape(5f, LineCap.Butt, LineJoin.Miter));
            T.Eq(Loops(rect), 2);
            T.True(Close(Area(rect), 110f * 60f - 90f * 40f, 0.02f), Area(rect).ToString());
            T.Eq(rect.Bounds(), new Rect(-5f, -5f, 105f, 55f));
        }

        [Test]
        static void a_circle_s_stroke_is_a_ring_of_curves()
        {
            Path ring = Outline.StrokeOutline(Path.Ellipse(100f, 100f, 50f, 50f), StrokeShape.Round(5f));
            T.Eq(Loops(ring), 2);
            T.True(Close(Area(ring), PI * (Rs.Powi(55f, 2) - Rs.Powi(45f, 2)), 1f), Area(ring).ToString());
            T.True(ring.Cmds.Count < 80, "curves, not flattened lines: " + ring.Cmds.Count + " commands");
            T.True(CountKind(ring, PathKind.LineTo) <= 2, ring.ToSvg());
        }

        // Whether `p` is inside an even-odd path (finely flattened: `Path::contains` is for picking).
        static bool Covers(Path path, Vec2 p) { return Covers(path.Flatten(Affine.Identity, 0.001f), p); }

        // The same, on the path flattened once (the probe loops below ask thousands of points).
        static bool Covers(List<Polyline> flat, Vec2 p)
        {
            bool odd = false;
            foreach (Polyline l in flat)
            {
                int n = l.Points.Count;
                for (int i = 0; i < n; i++)
                {
                    Vec2 a = l.Points[i], b = l.Points[(i + 1) % n];
                    if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) odd = !odd;
                }
            }
            return odd;
        }

        // Every probe point is inside the outline exactly when it is within the half-width of the
        // path (round caps and joins), but for points within `slack` of the edge.
        static void MatchesDistance(Path path, float hw, Path o, float slack) { MatchesDistanceEvery(path, hw, o, slack, 1f); }

        static void MatchesDistanceEvery(Path path, float hw, Path o, float slack, float step)
        {
            Rect b = path.Bounds().Inflate(hw + 2f);
            List<Polyline> lines = path.Flatten(Affine.Identity, 0.001f);
            Func<Vec2, float> distance = p =>
            {
                float best = float.PositiveInfinity;
                foreach (Polyline l in lines)
                    for (int i = 0; i + 1 < l.Points.Count; i++) best = Rs.Min(best, Geo.SegmentDistance(p, l.Points[i], l.Points[i + 1]));
                return best;
            };
            List<Polyline> flat = o.Flatten(Affine.Identity, 0.001f);
            int checkedN = 0;
            float y = b.Min.Y;
            while (y < b.Max.Y)
            {
                float x = b.Min.X;
                while (x < b.Max.X)
                {
                    Vec2 p = new Vec2(x, y);
                    float d = distance(p);
                    if (Math.Abs(d - hw) > slack)
                    {
                        checkedN++;
                        T.Eq(Covers(flat, p), d < hw, "at " + p + ", " + d + " from the path (half-width " + hw + ")");
                    }
                    x += 0.73f * step;
                }
                y += 0.61f * step;
            }
            T.True(checkedN > 200);
        }

        [Test]
        static void curves_tighter_than_the_stroke_is_wide_still_cover_what_the_stroke_covers()
        {
            // A hairpin, an S and a loop that crosses itself, each stroked wider than it turns.
            string[] ds = { "M10 10C60 10 60 22 10 22", "M0 50C40 0 60 100 100 50C140 0 160 0 200 50", "M20 80C120 -40 -20 -40 80 80", "M0 0Q50 80 100 0Q150 -80 200 0", "M50 50L50 50.5L90 50L50 49" };
            float[] hws = { 9f, 14f, 6f, 20f, 4f };
            for (int i = 0; i < ds.Length; i++)
            {
                Path path = Svg(ds[i]);
                Path o = Outline.StrokeOutline(path, StrokeShape.Round(hws[i]));
                T.True(!o.IsEmpty(), ds[i]);
                MatchesDistance(path, hws[i], o, 0.08f);
            }
        }

        static StrokeShape Dashed(StrokeShape s, float[] pattern, float offset)
        {
            s.Dash = pattern;
            s.DashOffset = offset;
            return s;
        }

        [Test]
        static void dashes_are_pieces_of_their_own_and_dots_are_caps()
        {
            Path line = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 0f));
            StrokeShape dashed = Dashed(Shape(2f, LineCap.Butt, LineJoin.Round), new[] { 10f, 10f }, 0f);
            Path o = Outline.StrokeOutline(line, dashed);
            T.Eq(Loops(o), 5);
            T.True(Close(Area(o), 5f * 10f * 4f, 0.01f), Area(o).ToString());
            // Half a period in: a 5 px dash, four whole ones, and a last 5 px.
            Path shifted = Outline.StrokeOutline(line, Dashed(dashed, new[] { 10f, 10f }, 5f));
            T.Eq(Loops(shifted), 6);
            T.True(Close(Area(shifted), 200f, 0.01f));
            // Dots: discs every 10 units, from the start to the end.
            Path dots = Outline.StrokeOutline(line, Dashed(StrokeShape.Round(2f), new[] { 0f, 10f }, 0f));
            T.Eq(Loops(dots), 11);
            T.True(Close(Area(dots), 11f * PI * 4f, 0.3f), Area(dots).ToString());
            // A dash that goes round a corner keeps the corner's join.
            Path bend = Polyline(0f, 0f, 50f, 0f, 50f, 50f);
            Path roundCorner = Outline.StrokeOutline(bend, Dashed(Shape(2f, LineCap.Butt, LineJoin.Miter), new[] { 40f, 5f, 20f, 100f }, 0f));
            T.Eq(Loops(roundCorner), 2);
            T.True(Close(Area(roundCorner), 40f * 4f + 20f * 4f, 0.01f), Area(roundCorner).ToString());
            // Dashes follow curves by their length: a circle of radius 50 holds 31 whole periods of 10.
            Path circle = Path.Ellipse(0f, 0f, 50f, 50f);
            Path onCircle = Outline.StrokeOutline(circle, Dashed(Shape(1f, LineCap.Butt, LineJoin.Round), new[] { 5f, 5f }, 0f));
            T.Eq(Loops(onCircle), 31, "the 32nd, cut short where the circle starts, touches the first: one fill");
            T.True(Close(Area(onCircle), 2f * (31f * 5f + (2f * PI * 50f - 310f)), 0.5f), "31 dashes and 4.16 of the 32nd, 2 wide: " + Area(onCircle));
        }

        static StrokeShape WithWidths(StrokeShape s, Func<float, Vec2> w, bool flip)
        {
            s.Widths = w;
            s.Flip = flip;
            return s;
        }

        [Test]
        static void a_width_function_shapes_each_side()
        {
            Path line = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 0f));
            // Full width at the start, none at the end: a triangle, and half a disc at the wide end.
            Func<float, Vec2> taper = t => new Vec2(1f - t, 1f - t);
            Path o = Outline.StrokeOutline(line, WithWidths(StrokeShape.Round(5f), taper, false));
            T.True(Close(Area(o), 500f + PI * 25f / 2f, 0.1f), Area(o).ToString());
            T.Eq(Loops(o), 1);
            // One-sided: only the left of the direction of travel (up, on a y-down screen).
            Func<float, Vec2> left = t => new Vec2(1f, 0f);
            Path one = Outline.StrokeOutline(line, WithWidths(Shape(5f, LineCap.Butt, LineJoin.Round), left, false));
            T.Eq(one.Bounds(), new Rect(0f, -5f, 100f, 0f));
            // Mirrored: the other side.
            Path flipped = Outline.StrokeOutline(line, WithWidths(Shape(5f, LineCap.Butt, LineJoin.Round), left, true));
            T.Eq(flipped.Bounds(), new Rect(0f, 0f, 100f, 5f));
            // A smooth bulge on a curve: wider in the middle, to the tolerance.
            Func<float, Vec2> bulge = t =>
            {
                float k = 0.2f + 0.8f * Rs.Sin(PI * t);
                return new Vec2(k, k);
            };
            Path curve = Svg("M0 0C40 -40 80 40 120 0");
            o = Outline.StrokeOutline(curve, WithWidths(StrokeShape.Round(6f), bulge, false));
            T.Eq(Loops(o), 1);
            Vec2 mid = new Vec2(60f, 0f);
            T.True(Covers(o, mid + new Vec2(-3.5f, -4f)));
            T.True(!Covers(o, new Vec2(2f, 4f)), "thin at the ends");
        }

        [Test]
        static void rectangles_and_circles_expand_and_inset_by_the_book()
        {
            Path rect = Path.Rect(100f, 100f, 80f, 40f);
            Path grown = Outline.Offset(rect, FillRule.NonZero, 10f);
            T.True(Close(Area(grown), 80f * 40f + 2f * 10f * 120f + PI * 100f, 0.3f), Area(grown).ToString());
            T.Eq(grown.Bounds(), new Rect(90f, 90f, 190f, 150f));
            T.Eq(Loops(grown), 1);
            // Four sides and four quarter circles.
            T.Eq(CountKind(grown, PathKind.CubicTo), 4, grown.ToSvg());
            Path shrunk = Outline.Offset(rect, FillRule.NonZero, -10f);
            T.True(Close(Area(shrunk), 60f * 20f, 0.01f), Area(shrunk).ToString());
            T.Eq(shrunk.Bounds(), new Rect(110f, 110f, 170f, 130f));
            T.Eq(shrunk.Cmds.Count, 6, "corners stay corners: " + shrunk.ToSvg());
            // Past half its height nothing is left.
            T.True(Outline.Offset(rect, FillRule.NonZero, -20.5f).IsEmpty());
            T.Eq(Outline.Offset(rect, FillRule.NonZero, 0f).Bounds(), rect.Bounds());

            Path circle = Path.Ellipse(0f, 0f, 50f, 50f);
            foreach (float d in new[] { -30f, -5f, 0.5f, 5f, 40f })
            {
                Path o = Outline.Offset(circle, FillRule.NonZero, d);
                float r = 50f + d;
                T.True(Close(Area(o), PI * r * r, PI * r * 0.12f), "offset " + d + ": " + Area(o) + " for " + PI * r * r);
                T.Eq(Loops(o), 1);
            }
        }

        [Test]
        static void holes_shrink_when_the_fill_grows_and_overlapping_loops_are_one_region()
        {
            // A square with a square hole (even-odd).
            Path ring = Path.Rect(0f, 0f, 100f, 100f);
            ring.Cmds.AddRange(Path.Rect(30f, 30f, 40f, 40f).Cmds);
            Path grown = Outline.Offset(ring, FillRule.EvenOdd, 5f);
            T.True(Close(Area(grown), (10000f + 2000f + PI * 25f) - 900f, 0.3f), Area(grown).ToString());
            Path shrunk = Outline.Offset(ring, FillRule.EvenOdd, -5f);
            T.True(Close(Area(shrunk), 8100f - (2500f - (100f - PI * 25f)), 0.3f), Area(shrunk).ToString());
            // The hole closes.
            T.Eq(Loops(Outline.Offset(ring, FillRule.EvenOdd, 21f)), 1);
            // Two overlapping squares (non-zero) are one region: the edges inside it don't count.
            Path two = Path.Rect(0f, 0f, 60f, 60f);
            two.Cmds.AddRange(Path.Rect(40f, 0f, 60f, 60f).Cmds);
            shrunk = Outline.Offset(two, FillRule.NonZero, -10f);
            T.True(Close(Area(shrunk), 80f * 40f, 0.05f), Area(shrunk).ToString());
            // A neck narrower than twice the inset parts the fill in two.
            Path dumbbell = Svg("M0 0L40 0L40 15L60 15L60 0L100 0L100 40L60 40L60 25L40 25L40 40L0 40Z");
            T.Eq(Loops(Outline.Offset(dumbbell, FillRule.NonZero, -6f)), 2);
        }

        [Test]
        static void soften_makes_the_core_and_its_bands()
        {
            Path rect = Path.Rect(0f, 0f, 100f, 60f);
            List<Path> o = Outline.Soften(rect, FillRule.NonZero, 12f, 4, false);
            T.Eq(o.Count, 5);
            T.True(Close(Area(o[0]), 6000f, 0.01f));
            Func<float, float> grown = d => 6000f + 2f * d * 160f + PI * d * d;
            for (int i = 1; i < o.Count; i++)
            {
                float d0 = 3f * ((float)i - 1f), d1 = 3f * (float)i;
                T.True(Close(Area(o[i]), grown(d1) - grown(d0), 0.5f), "band " + i + ": " + Area(o[i]));
                T.Eq(Loops(o[i]), 2, "a ring");
            }
            List<Path> inset = Outline.Soften(rect, FillRule.NonZero, 12f, 3, true);
            T.Eq(inset.Count, 4);
            T.True(Close(Area(inset[0]), 76f * 36f, 0.05f));
            float total = 0f;
            foreach (Path p in inset) total += Area(p);
            T.True(Close(total, 6000f, 0.5f), "core and bands make up the fill: " + total);
            T.Eq(inset[3].Bounds(), rect.Bounds());
            // Thinner than the edge: no core, and the bands that are left.
            List<Path> thin = Outline.Soften(Path.Rect(0f, 0f, 100f, 10f), FillRule.NonZero, 12f, 3, true);
            T.True(thin[0].IsEmpty() && thin[1].IsEmpty() && !thin[2].IsEmpty() && !thin[3].IsEmpty());
            T.True(Outline.Soften(rect, FillRule.NonZero, 0f, 4, false) == null);
            T.True(Outline.Soften(rect, FillRule.NonZero, 5f, 0, false) == null);
            T.True(Outline.Soften(rect, FillRule.NonZero, 5f, Outline.MaxSoftenSteps + 1, false) == null);
        }

        [Test]
        static void thin_strokes_keep_their_shape()
        {
            // Far thinner than the planar map's snap distance.
            Path line = Polyline(0f, 0f, 30f, 0f, 30f, 20f);
            Path o = Outline.StrokeOutline(line, Shape(0.05f, LineCap.Butt, LineJoin.Miter));
            T.True(Close(Area(o), 50f * 0.1f, 1e-3f), Area(o).ToString());
            Path grown = Outline.Offset(Path.Rect(0f, 0f, 10f, 10f), FillRule.NonZero, 0.05f);
            T.True(Close(Area(grown), 100f + 4f * 0.5f + PI * 0.0025f, 2e-3f), Area(grown).ToString());
        }

        [Test]
        static void long_and_busy_strokes_are_outlined_in_parts()
        {
            // 400 corners: far more ribbons than one planar map takes.
            Path zigzag = new Path();
            zigzag.MoveTo(Vec2.Zero);
            for (int i = 1; i <= 400; i++) zigzag.LineTo(new Vec2((float)i * 10f, i % 2 == 0 ? 0f : 30f));
            Path o = Outline.StrokeOutline(zigzag, StrokeShape.Round(2f));
            T.Eq(Loops(o), 1);
            MatchesDistanceEvery(zigzag, 2f, o, 0.05f, 5f);
            // 2,000 dots.
            Path line = Path.Line(Vec2.Zero, new Vec2(10000f, 0f));
            Path dots = Outline.StrokeOutline(line, Dashed(StrokeShape.Round(1f), new[] { 0f, 5f }, 0f));
            T.Eq(Loops(dots), 2001);
        }

        [Test]
        static void hostile_input_never_panics()
        {
            Path nan = new Path(new List<PathCmd> { PathCmd.MoveTo(Vec2.Zero), PathCmd.LineTo(new Vec2(float.NaN, 1f)) });
            T.True(Outline.StrokeOutline(nan, StrokeShape.Round(2f)) == null);
            Path far = Path.Line(new Vec2(-1e30f, 0f), new Vec2(1e30f, 1e30f));
            Outline.StrokeOutline(far, StrokeShape.Round(2f));
            Outline.Offset(Path.Rect(-1e20f, -1e20f, 2e20f, 2e20f), FillRule.NonZero, 1e10f);
            foreach (float hw in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            {
                Path p = Outline.StrokeOutline(Path.Rect(0f, 0f, 10f, 10f), StrokeShape.Round(hw));
                T.True(p == null || p.IsEmpty());
            }
            Path empty = new Path();
            T.True(Outline.StrokeOutline(empty, StrokeShape.Round(2f)).IsEmpty());
            T.True(Outline.Offset(empty, FillRule.NonZero, 5f).IsEmpty());
            T.True(Outline.Offset(Path.Rect(0f, 0f, 10f, 10f), FillRule.NonZero, float.NaN) == null);
            // A point: a dot with round caps, nothing otherwise.
            Path dot = new Path(new List<PathCmd> { PathCmd.MoveTo(new Vec2(5f, 5f)), PathCmd.LineTo(new Vec2(5f, 5f)) });
            T.True(Close(Area(Outline.StrokeOutline(dot, StrokeShape.Round(3f))), PI * 9f, 0.05f));
            T.True(Outline.StrokeOutline(dot, Shape(3f, LineCap.Butt, LineJoin.Miter)).IsEmpty());
            // Endless dashes are declined, not attempted.
            Path line = Path.Line(Vec2.Zero, new Vec2(1e6f, 0f));
            T.True(Outline.StrokeOutline(line, Dashed(StrokeShape.Round(1f), new[] { 0.001f, 0.001f }, 0f)) == null);
            Func<float, Vec2> silly = t => new Vec2(float.NaN, t * float.PositiveInfinity);
            Outline.StrokeOutline(Path.Rect(0f, 0f, 10f, 10f), WithWidths(StrokeShape.Round(1f), silly, false));
            // Handles on their anchors (no direction at the ends).
            Path stub = Svg("M0 0C0 0 50 50 50 50");
            T.True(Close(Area(Outline.StrokeOutline(stub, Shape(1f, LineCap.Butt, LineJoin.Round))), 2f * 50f * (float)Math.Sqrt(2.0), 0.05f));
            // Curve clean-up entry points stay finite and never panic on hostile paths.
            foreach (Path p in new[] { nan, far, empty, dot, stub })
            {
                foreach (float v in new[] { -1f, 0f, 0.5f, 5f, float.NaN, float.PositiveInfinity })
                {
                    Curve.Optimize(p, v);
                    Curve.Smooth(p, v);
                    Curve.Straighten(p, v);
                }
            }
        }
    }
}
#endif
