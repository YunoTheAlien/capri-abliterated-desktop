#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/curve.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomCurveAngleTests
    {
        // A zigzag with one sharp corner (about 28 degrees) and gentle ones (about 152 degrees).
        static Path Zigzag()
        {
            return new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(40f, 10f)).LineTo(new Vec2(80f, 0f)).LineTo(new Vec2(90f, 40f)).LineTo(new Vec2(100f, 0f)).LineTo(new Vec2(140f, 10f));
        }

        internal static bool HasAnchor(Path p, Vec2 at) { return p.EditableAnchors().Any(a => a.Value.Distance(at) < 1e-3f); }

        [Test]
        static void only_the_corners_asked_for_are_smoothed()
        {
            Vec2 sharp = new Vec2(90f, 40f), gentle = new Vec2(40f, 10f);
            Path below = Curve.SmoothWhere(Zigzag(), 1f, new SmoothAngles { Below = 60f });
            T.True(!HasAnchor(below, sharp), "the sharp corner moved");
            T.True(HasAnchor(below, gentle), "a gentle corner stayed");
            Path above = Curve.SmoothWhere(Zigzag(), 1f, new SmoothAngles { Above = 120f });
            T.True(HasAnchor(above, sharp), "the sharp corner stayed");
            T.True(!HasAnchor(above, gentle), "a gentle corner moved");
            // Angles nothing has: the path as it was. Both ranges together: plain Smooth.
            T.Eq(Curve.SmoothWhere(Zigzag(), 1f, new SmoothAngles { Below = 5f }), Zigzag());
            T.Eq(Curve.SmoothWhere(Zigzag(), 0.7f, new SmoothAngles { Below = 90f, Above = 90f }), Curve.Smooth(Zigzag(), 0.7f));
            // The ends of an open line never move.
            foreach (Path p in new[] { below, above }) T.True(HasAnchor(p, new Vec2(0f, 0f)) && HasAnchor(p, new Vec2(140f, 10f)));
        }

        [Test]
        static void a_closed_outline_keeps_its_unsmoothed_corners()
        {
            // A square with one corner pulled far out into a spike.
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(100f, 0f)).LineTo(new Vec2(100f, 100f)).LineTo(new Vec2(50f, 300f)).LineTo(new Vec2(0f, 100f)).Close();
            Path output = Curve.SmoothWhere(p, 1f, new SmoothAngles { Below = 45f });
            T.True(!HasAnchor(output, new Vec2(50f, 300f)), "the spike is smoothed");
            foreach (Vec2 corner in new[] { new Vec2(0f, 0f), new Vec2(100f, 0f) }) T.True(HasAnchor(output, corner), corner + " stays");
            T.True(output.Cmds[output.Cmds.Count - 1].Kind == PathKind.Close);
        }
    }

    internal static class GeomCurveTests
    {
        static float MaxDistToPath(IList<Vec2> pts, Path path)
        {
            List<Polyline> pls = path.Flatten(Affine.Identity, 0.05f);
            float worst = 0f;
            foreach (Vec2 p in pts)
            {
                float best = float.PositiveInfinity;
                foreach (Polyline l in pls)
                {
                    int n = l.Points.Count;
                    int count = l.Closed ? n : Math.Max(n - 1, 0);
                    for (int i = 0; i < count; i++) best = Rs.Min(best, Geo.SegmentDistance(p, l.Points[i], l.Points[(i + 1) % n]));
                }
                worst = Rs.Max(worst, best);
            }
            return worst;
        }

        internal static bool AllFinite(Path path) { return path.Cmds.All(c => c.A.IsFinite() && c.B.IsFinite() && c.P.IsFinite()); }

        static int SegCount(Path path) { return path.Cmds.Count(c => c.Kind == PathKind.LineTo || c.Kind == PathKind.QuadTo || c.Kind == PathKind.CubicTo); }

        static bool EndsClosed(Path p) { return p.Cmds.Count > 0 && p.Cmds[p.Cmds.Count - 1].Kind == PathKind.Close; }

        [Test]
        static void optimize_fits_sampled_circle_within_tolerance_with_far_fewer_segments()
        {
            float r = 60f;
            List<Vec2> samples = Enumerable.Range(0, 120).Select(i => { float a = i / 120f * Rs.Tau; return new Vec2(100f + r * Rs.Cos(a), 100f + r * Rs.Sin(a)); }).ToList();
            Path circle = new Path().MoveTo(samples[0]);
            foreach (Vec2 p in samples.Skip(1)) circle.LineTo(p);
            circle.Close();
            float tol = 1f;
            Path output = Curve.Optimize(circle, tol);
            T.True(AllFinite(output));
            T.True(EndsClosed(output), "closed stays closed");
            T.True(SegCount(output) < SegCount(circle) / 10, "far fewer segments: " + SegCount(output) + " vs " + SegCount(circle));
            float err = MaxDistToPath(samples, output);
            T.True(err <= tol + 0.1f, "every sample within tolerance: " + err);
        }

        [Test]
        static void optimize_keeps_square_corners_and_closed_loop()
        {
            // A square sampled with many points along every side still collapses to its 4 corners.
            Path dense = new Path().MoveTo(new Vec2(0f, 0f));
            for (int i = 1; i <= 20; i++) dense.LineTo(new Vec2(i * 5f, 0f));
            for (int i = 1; i <= 20; i++) dense.LineTo(new Vec2(100f, i * 5f));
            for (int i = 1; i <= 20; i++) dense.LineTo(new Vec2(100f - i * 5f, 100f));
            for (int i = 1; i < 20; i++) dense.LineTo(new Vec2(0f, 100f - i * 5f));
            dense.Close();
            Path output = Curve.Optimize(dense, 1f);
            T.True(EndsClosed(output));
            List<Vec2> anchors = output.EditableAnchors().Select(a => a.Value).ToList();
            T.Eq(anchors.Count, 4, "4 corners kept: " + T.Join(anchors));
            foreach (Vec2 corner in new[] { new Vec2(0f, 0f), new Vec2(100f, 0f), new Vec2(100f, 100f), new Vec2(0f, 100f) })
                T.True(anchors.Any(a => a.Distance(corner) < 1e-2f), "missing corner " + corner + " in " + T.Join(anchors));
            // A plain 4-corner square stays unchanged.
            Path optPlain = Curve.Optimize(Path.Rect(10f, 20f, 80f, 60f), 1f);
            T.Eq(optPlain.EditableAnchors().Count, 4);
            T.True(EndsClosed(optPlain));
        }

        [Test]
        static void smooth_reduces_zigzag_deviation_and_keeps_endpoints()
        {
            Path zig = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(20f, 20f)).LineTo(new Vec2(40f, -20f)).LineTo(new Vec2(60f, 20f)).LineTo(new Vec2(80f, -20f)).LineTo(new Vec2(100f, 0f));
            Func<Path, float> dev = p => p.Flatten(Affine.Identity, 0.1f).SelectMany(l => l.Points).Aggregate(0f, (m, pt) => Rs.Max(m, Geo.SegmentDistance(pt, new Vec2(0f, 0f), new Vec2(100f, 0f))));
            float d0 = dev(zig);
            Path once = Curve.Smooth(zig, 0.5f);
            Path twice = Curve.Smooth(once, 0.5f);
            float d1 = dev(once), d2 = dev(twice);
            T.True(d1 < d0, "first pass reduces deviation: " + d1 + " vs " + d0);
            T.True(d2 < d1, "repeating smooths further: " + d2 + " vs " + d1);
            // Endpoints stay put.
            foreach (Path p in new[] { once, twice })
            {
                List<KeyValuePair<int, Vec2>> anchors = p.Anchors();
                T.Eq(anchors[0].Value, new Vec2(0f, 0f));
                T.Eq(anchors[anchors.Count - 1].Value, new Vec2(100f, 0f));
            }
        }

        [Test]
        static void straighten_turns_a_slightly_bent_segment_into_a_line_and_flattens_arcs()
        {
            Path slight = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(30f, 3f), new Vec2(70f, 3f), new Vec2(100f, 0f));
            Path straight = Curve.Straighten(slight, 0.5f);
            T.SeqEq(straight.Cmds, new[] { PathCmd.MoveTo(new Vec2(0f, 0f)), PathCmd.LineTo(new Vec2(100f, 0f)) });
            // A deeper arc flattens partway on the first pass and eventually becomes a line.
            Path arc = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, 60f), new Vec2(100f, 60f), new Vec2(100f, 0f));
            Func<Path, float> maxY = p => p.Flatten(Affine.Identity, 0.1f).SelectMany(l => l.Points).Aggregate(0f, (m, q) => Rs.Max(m, q.Y));
            Path p1 = Curve.Straighten(arc, 0.5f);
            T.True(maxY(p1) < maxY(arc), "pulls toward chord: " + maxY(p1) + " vs " + maxY(arc));
            Path cur = p1;
            for (int i = 0; i < 8; i++) cur = Curve.Straighten(cur, 0.5f);
            T.True(cur.Cmds.Count > 1 && cur.Cmds[1].Kind == PathKind.LineTo, "repeatable until straight: " + cur);
        }

        [Test]
        static void degenerate_and_hostile_paths_never_panic_or_emit_nan()
        {
            Path empty = new Path();
            Path one = new Path().MoveTo(new Vec2(5f, 5f));
            Path zero = new Path().MoveTo(new Vec2(5f, 5f)).LineTo(new Vec2(5f, 5f));
            Path nan = new Path(new List<PathCmd> { PathCmd.MoveTo(Vec2.Zero), PathCmd.CubicTo(new Vec2(float.NaN, 1f), new Vec2(float.PositiveInfinity, 0f), new Vec2(10f, 0f)), PathCmd.LineTo(new Vec2(20f, float.NegativeInfinity)), PathCmd.Close });
            Path huge = Path.Line(new Vec2(-1e30f, 0f), new Vec2(1e30f, 1e30f));
            foreach (Path p in new[] { empty, one, zero, nan, huge })
                foreach (float param in new[] { -1f, 0f, 0.5f, 100f, float.NaN, float.PositiveInfinity })
                {
                    T.True(AllFinite(Curve.Optimize(p, param)));
                    T.True(AllFinite(Curve.Smooth(p, param)));
                    T.True(AllFinite(Curve.Straighten(p, param)));
                }
            T.True(Curve.Optimize(empty, 1f).IsEmpty());
            T.True(Curve.Smooth(empty, 0.5f).IsEmpty());
            T.True(Curve.Straighten(empty, 0.5f).IsEmpty());
        }

        [Test]
        static void straighten_simplifies_flat_collinear_line_runs()
        {
            Path horiz = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(50f, 0f)).LineTo(new Vec2(100f, 0f));
            Path outH = Curve.Straighten(horiz, 0.5f);
            T.Eq(SegCount(outH), 1, "redundant midpoint removed on horizontal run: " + outH);
            T.Eq(outH.Anchors()[0].Value, new Vec2(0f, 0f));
            T.Eq(outH.Anchors()[outH.Anchors().Count - 1].Value, new Vec2(100f, 0f));
            Path vert = new Path().MoveTo(new Vec2(10f, 0f)).LineTo(new Vec2(10f, 50f)).LineTo(new Vec2(10f, 100f));
            Path outV = Curve.Straighten(vert, 0.5f);
            T.Eq(SegCount(outV), 1, "redundant midpoint removed on vertical run: " + outV);
        }

        [Test]
        static void optimize_does_not_discard_peaks_above_tolerance_on_long_subpath()
        {
            Path zig = new Path();
            const int n = 32767;
            List<Vec2> peaks = new List<Vec2>();
            for (int i = 0; i < n; i++)
            {
                Vec2 pt = new Vec2(i, i % 2 == 1 ? 20f : 0f);
                if (i == 0) zig.MoveTo(pt); else zig.LineTo(pt);
                if (i % 2 == 1 && peaks.Count < 64) peaks.Add(pt);
            }
            float tol = 2.05f;
            Path output = Curve.Optimize(zig, tol);
            float err = MaxDistToPath(peaks, output);
            T.True(err <= tol + 0.1f, "peaks stay within tolerance: " + err);
            T.True(SegCount(output) > 1, "zigzag did not collapse to a baseline");
        }

        [Test]
        static void optimize_keeps_open_endpoints_fixed_with_tiny_end_segment()
        {
            Vec2 end = new Vec2(10.00005f, 0f);
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(10f, 0f)).LineTo(end);
            Path output = Curve.Optimize(p, 2.05f);
            List<KeyValuePair<int, Vec2>> anchors = output.Anchors();
            T.Eq(anchors[0].Value, new Vec2(0f, 0f));
            T.Eq(anchors[anchors.Count - 1].Value, end, "open endpoint must not move: " + output);
        }

        static Rect PointBounds(Path p, float tol)
        {
            Rect b = Rect.Empty;
            foreach (Polyline pl in p.Flatten(Affine.Identity, tol)) foreach (Vec2 pt in pl.Points) b.Include(pt);
            return b;
        }

        [Test]
        static void smooth_does_not_collapse_closed_two_anchor_loop()
        {
            Path loop2 = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, 80f), new Vec2(80f, 80f), new Vec2(80f, 0f)).CubicTo(new Vec2(80f, -80f), new Vec2(0f, -80f), new Vec2(0f, 0f)).Close();
            Path output = Curve.Smooth(loop2, 1f);
            T.True(EndsClosed(output), "stays closed: " + output);
            Rect b = PointBounds(output, 0.25f);
            T.True(b.Width() > 40f && b.Height() > 40f, "two-anchor loop kept its fill area: " + b + ", " + output);
        }

        static double PathArea(Path p) { return Polygons.Area(p.Flatten(Affine.Identity, 0.25f).ConvertAll(pl => pl.Points)); }

        [Test]
        static void smooth_does_not_collapse_collinear_anchor_closed_loop()
        {
            Path bumps = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, 80f), new Vec2(100f, 80f), new Vec2(100f, 0f)).CubicTo(new Vec2(100f, 80f), new Vec2(200f, 80f), new Vec2(200f, 0f)).LineTo(new Vec2(0f, 0f)).Close();
            double origArea = PathArea(bumps);
            Path output = Curve.Smooth(bumps, 1f);
            T.True(EndsClosed(output), "stays closed: " + output);
            double outArea = PathArea(output);
            T.True(outArea >= origArea * 0.5, "collinear-anchor closed loop kept its fill area: " + outArea + " vs " + origArea + ", " + output);
            Path square = Path.Rect(0f, 0f, 100f, 100f);
            Path smoothed = Curve.Smooth(square, 1f);
            T.True(EndsClosed(smoothed), "closed loop stays closed: " + smoothed);
            T.Ne(smoothed, square, "normal closed loop still changes when smoothed");
            T.True(PathArea(smoothed) > 0.0, "smoothed loop still encloses area");
        }

        [Test]
        static void smooth_accepts_closed_path_with_opposite_winding_lobes()
        {
            Path path = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, 1000f), new Vec2(1000f, 1000f), new Vec2(1000f, 1000f)).LineTo(new Vec2(1000f, -1000f)).LineTo(new Vec2(0f, 0f)).LineTo(new Vec2(-1000f, 1000f)).LineTo(new Vec2(-1000f, -1000f)).Close();
            Func<Path, double> coveredArea = p => Polygons.Area(Polygons.Union(p.Flatten(Affine.Identity, 2f).ConvertAll(pl => pl.Points)));
            Path output = Curve.Smooth(path, 1f);
            T.True(AllFinite(output));
            T.True(EndsClosed(output), "closed stays closed: " + output);
            T.Ne(output, path, "opposite-winding closed path should be smoothed rather than rejected");
            T.True(coveredArea(output) > coveredArea(path) * 0.01, "smoothed lobes still cover substantial area: " + coveredArea(output) + " vs " + coveredArea(path));
        }

        [Test]
        static void straighten_keeps_visible_zero_chord_cubic_loop()
        {
            Path teardrop = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(3f, 0f), new Vec2(0f, 3f), new Vec2(0f, 0f)).Close();
            Path output = Curve.Straighten(teardrop, 0.5f);
            T.True(output.Cmds.Any(c => c.Kind == PathKind.CubicTo), "nondegenerate zero-chord loop kept as cubic: " + output);
            Rect b = PointBounds(output, 0.05f);
            T.True(b.Width() > 0.5f && b.Height() > 0.5f, "loop stays visible: " + b);
        }

        // A thin leaf, two shallow curves between the same two points, is within Straighten's
        // reach of its chords on both sides: straightened it would be a line there and back, a
        // fill with no area, gone from the stage.
        [Test]
        static void straighten_keeps_a_thin_closed_fill()
        {
            Path leaf = new Path().MoveTo(new Vec2(0f, 0f));
            leaf.CubicTo(new Vec2(30f, -8f), new Vec2(70f, -8f), new Vec2(100f, 0f));
            leaf.CubicTo(new Vec2(70f, 8f), new Vec2(30f, 8f), new Vec2(0f, 0f));
            leaf.Close();
            Func<Path, double> area = p => Curve.ExtractSubpaths(p).Sum(s => s.EnclosedArea());
            double before = area(leaf);
            T.True(before > 100.0, "the leaf has an area: " + before);
            foreach (float strength in new[] { 0.25f, 0.5f, 1f })
            {
                double after = area(Curve.Straighten(leaf, strength));
                T.True(after > before * 0.25, "strength " + strength + ": " + before + " became " + after);
            }
        }
    }
}
#endif
