#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/fit.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomFitTests
    {
        internal static float MaxDist(Path path, IList<Vec2> pts)
        {
            List<Polyline> lines = path.Flatten(Affine.Identity, 0.05f);
            float worst = 0f;
            foreach (Vec2 p in pts)
            {
                float best = float.PositiveInfinity;
                foreach (Polyline l in lines) best = Rs.Min(best, GeomEditTests.Near(p, l.Points));
                worst = Rs.Max(worst, best);
            }
            return worst;
        }

        [Test]
        static void smooth_wave_fits_within_tolerance_with_few_segments()
        {
            List<Vec2> wave = Enumerable.Range(0, 301).Select(i => new Vec2(i, Rs.Sin(i * 0.04f) * 40f)).ToList();
            Path path = Geo.FitCurve(wave, 1f, 3f, false);
            int segs = path.Cmds.Count(c => c.Kind == PathKind.CubicTo);
            T.True(segs >= 1 && segs <= 12, segs + " segments");
            T.True(MaxDist(path, wave) <= 1.05f, Rs.Display(MaxDist(path, wave)));
            T.Eq(path.Point(0, Path.Anchor), (Vec2?)wave[0], "starts where the stroke starts");
        }

        [Test]
        static void corners_stay_sharp()
        {
            // An "L": down then right, sampled every pixel.
            List<Vec2> pts = Enumerable.Range(0, 51).Select(i => new Vec2(0f, i)).ToList();
            pts.AddRange(Enumerable.Range(1, 50).Select(i => new Vec2(i, 50f)));
            Path path = Geo.FitCurve(pts, 0.5f, 3f, false);
            T.True(path.Anchors().Any(a => a.Value.Distance(new Vec2(0f, 50f)) < 1e-3f), "an anchor at the corner");
            T.True(MaxDist(path, pts) <= 0.55f);
        }

        [Test]
        static void the_corner_angle_decides_which_turns_stay_sharp()
        {
            List<Vec2> pts = Enumerable.Range(0, 51).Select(i => new Vec2(i, 0f)).ToList();
            pts.AddRange(Enumerable.Range(1, 50).Select(i => new Vec2(50f + i * 0.6f, i * 0.8f)));
            Func<float, bool> sharpTurn = angle =>
            {
                Path path = Geo.FitCurveWith(pts, 0.5f, 3f, false, angle);
                for (int k = 0; k + 1 < path.Cmds.Count; k++)
                {
                    PathCmd w0 = path.Cmds[k], w1 = path.Cmds[k + 1];
                    if (w0.Kind == PathKind.CubicTo && w1.Kind == PathKind.CubicTo && w0.P.Distance(new Vec2(50f, 0f)) < 1e-3f && Math.Abs((w0.P - w0.B).Normalized().Cross((w1.A - w0.P).Normalized())) > 0.1f) return true;
                }
                return false;
            };
            T.True(sharpTurn(40f), "a 53 degree turn is a corner at 40 degrees");
            T.True(!sharpTurn(85f), "and smoothed at 85 degrees");
            T.Eq(Geo.FitCurveWith(pts, 0.5f, 3f, false, 60f), Geo.FitCurve(pts, 0.5f, 3f, false), "fit_curve is 60 degrees");
        }

        [Test]
        static void closed_loop_with_corners_starts_on_a_corner()
        {
            // A square traced from the middle of a side: the loop must start at a corner, or its
            // first edge would cut straight across from the first point.
            List<Vec2> pts = Enumerable.Range(25, 25).Select(i => new Vec2(i, 0f)).ToList();
            pts.AddRange(Enumerable.Range(0, 50).Select(i => new Vec2(50f, i)));
            pts.AddRange(Enumerable.Range(0, 50).Select(i => new Vec2(50f - i, 50f)));
            pts.AddRange(Enumerable.Range(0, 50).Select(i => new Vec2(0f, 50f - i)));
            pts.AddRange(Enumerable.Range(0, 25).Select(i => new Vec2(i, 0f)));
            Path path = Geo.FitCurve(pts, 0.5f, 3f, true);
            T.True(MaxDist(path, pts) <= 0.55f);
            Vec2? start = path.Point(0, Path.Anchor);
            Vec2[] square = { new Vec2(0f, 0f), new Vec2(50f, 0f), new Vec2(50f, 50f), new Vec2(0f, 50f) };
            T.True(start.HasValue && square.Any(c => start.Value.Distance(c) < 1e-3f), start.ToString());
            // Every point of the curve is on the square's outline (no shortcut across it).
            foreach (Polyline pl in path.Flatten(Affine.Identity, 0.05f))
                T.True(pl.Points.All(p => Math.Abs(Rs.Min(Rs.Min(Rs.Min(p.X, p.Y), 50f - p.X), 50f - p.Y)) < 0.6f), "a segment cuts across");
        }

        [Test]
        static void closed_loop_and_degenerate_input()
        {
            List<Vec2> circle = Enumerable.Range(0, 120).Select(i =>
            {
                float a = i / 120f * Rs.Tau;
                return new Vec2(50f + 30f * Rs.Cos(a), 50f + 30f * Rs.Sin(a));
            }).ToList();
            Path path = Geo.FitCurve(circle, 0.5f, 3f, true);
            T.True(path.Cmds.Count > 0 && path.Cmds[path.Cmds.Count - 1].Kind == PathKind.Close);
            T.True(MaxDist(path, circle) <= 0.55f);
            // Repeated, non-finite and tiny inputs never panic.
            List<Vec2> same = Enumerable.Repeat(new Vec2(1f, 1f), 20).ToList();
            T.Eq(Geo.FitCurve(same, 1f, 3f, false).Cmds.Count, 1);
            T.True(Geo.FitCurve(new Vec2[0], 1f, 3f, true).IsEmpty());
            Vec2[] odd = { new Vec2(0f, 0f), new Vec2(float.NaN, 1f), new Vec2(5f, 0f), new Vec2(5f, 0f) };
            T.Eq(Geo.FitCurve(odd, float.NaN, -1f, false).Cmds.Count, 2);
        }
    }
}
#endif
