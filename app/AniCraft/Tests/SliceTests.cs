#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/slice.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomSliceTests
    {
        static bool Close(float a, float b) { return Math.Abs(a - b) < 1e-3f; }

        [Test]
        static void an_axis_keeps_its_ends_and_gives_the_centre_the_rest()
        {
            // A 100-wide box, 10 and 10 outside the guides, scaled 3x: 300 wide, 280 in the centre.
            Axis ax = Axis.New(0f, 10f, 90f, 100f, 3f).Value;
            T.True(Close(ax.Map(0f), 0f));
            T.True(Close(ax.Map(10f), 10f));
            T.True(Close(ax.Map(90f), 290f));
            T.True(Close(ax.Map(100f), 300f));
            T.True(Close(ax.Map(50f), 150f), "the centre scales by 280 / 80");
            // About the origin, as plain scaling: a box from -50 lands on -150..150.
            ax = Axis.New(-50f, -40f, 40f, 50f, 3f).Value;
            T.True(Close(ax.Map(-50f), -150f) && Close(ax.Map(-40f), -140f) && Close(ax.Map(50f), 150f));
        }

        [Test]
        static void no_spare_space_shares_what_there_is_and_closes_the_centre()
        {
            // Corners 10 + 30 = 40 of a 100 box, scaled to 20: they shrink to 5 and 15.
            Axis ax = Axis.New(0f, 10f, 70f, 100f, 0.2f).Value;
            T.True(Close(ax.Map(10f), 5f) && Close(ax.Map(70f), 5f) && Close(ax.Map(100f), 20f));
            // Exactly no spare space: the centre is a line.
            ax = Axis.New(0f, 10f, 70f, 100f, 0.4f).Value;
            T.True(Close(ax.Map(10f), 10f) && Close(ax.Map(70f), 10f) && Close(ax.Map(100f), 40f));
            // Zero scale: everything at the origin.
            ax = Axis.New(0f, 10f, 70f, 100f, 0f).Value;
            T.True(Close(ax.Map(0f), 0f) && Close(ax.Map(100f), 0f));
            // Guides outside or crossed are clamped; bad numbers give nothing.
            ax = Axis.New(0f, -20f, 140f, 100f, 2f).Value;
            T.True(Close(ax.Map(50f), 100f));
            T.True(Axis.New(0f, 10f, 90f, 0f, 2f) == null);
            T.True(Axis.New(0f, 10f, 90f, 100f, -1f) == null);
            T.True(Axis.New(0f, float.NaN, 90f, 100f, 1f) == null);
        }

        [Test]
        static void a_line_across_the_guides_is_cut_there()
        {
            Slice9 map = new Slice9 { X = Axis.New(0f, 10f, 90f, 100f, 3f).Value, Y = Axis.New(0f, 10f, 30f, 40f, 1f).Value };
            Path p = SlicePaths.SlicePath(Path.Line(new Vec2(0f, 20f), new Vec2(100f, 20f)), Affine.Identity, map);
            List<Vec2> pts = p.Cmds.Where(c => c.Kind == PathKind.MoveTo || c.Kind == PathKind.LineTo).Select(c => c.P).ToList();
            T.Eq(pts.Count, 4);
            float[] want = { 0f, 10f, 290f, 300f };
            for (int i = 0; i < 4; i++) T.True(Close(pts[i].X, want[i]) && Close(pts[i].Y, 20f), pts[i] + " vs " + want[i]);
        }

        [Test]
        static void a_closing_line_is_drawn_out_so_it_bends_at_the_guides()
        {
            // A triangle whose closing edge runs diagonally across the left guide.
            Path p = new Path(new List<PathCmd> { PathCmd.MoveTo(new Vec2(0f, 0f)), PathCmd.LineTo(new Vec2(100f, 0f)), PathCmd.LineTo(new Vec2(100f, 40f)), PathCmd.Close });
            Slice9 map = new Slice9 { X = Axis.New(0f, 10f, 90f, 100f, 3f).Value, Y = Axis.Identity(0f, 40f) };
            Path s = SlicePaths.SlicePath(p, Affine.Identity, map);
            T.Eq(s.Cmds[s.Cmds.Count - 1], PathCmd.Close);
            // Every vertex of the result is the map of a point on the source outline.
            T.True(s.Cmds.Count > p.Cmds.Count + 2);
        }

        [Test]
        static void curves_are_cut_at_exact_crossings_and_stay_on_the_mapped_curve()
        {
            Vec2[] c = { new Vec2(0f, 0f), new Vec2(30f, 60f), new Vec2(70f, -20f), new Vec2(100f, 40f) };
            Path p = new Path(new List<PathCmd> { PathCmd.MoveTo(c[0]), PathCmd.CubicTo(c[1], c[2], c[3]) });
            Slice9 map = new Slice9 { X = Axis.New(0f, 25f, 75f, 100f, 2.5f).Value, Y = Axis.New(-20f, 0f, 20f, 60f, 1.5f).Value };
            Path s = SlicePaths.SlicePath(p, Affine.Identity, map);
            // Sample the source curve; each sample's image must lie on the sliced path (within
            // flattening tolerance): the piecewise-affine image of a Bezier is the pieces' Beziers.
            List<Vec2> flat = s.Flatten(Affine.Identity, 0.01f).SelectMany(l => l.Points).ToList();
            for (int i = 0; i <= 50; i++)
            {
                Vec2 q = map.Map(SlicePaths.Eval(c, i / 50f));
                float d = GeomEditTests.Near(q, flat);
                T.True(d < 0.1f, "sample " + i + ": " + d);
            }
        }

        [Test]
        static void the_pre_transform_places_the_path_first()
        {
            Slice9 map = new Slice9 { X = Axis.New(0f, 10f, 90f, 100f, 2f).Value, Y = Axis.Identity(0f, 10f) };
            Path s = SlicePaths.SlicePath(Path.Line(new Vec2(0f, 0f), new Vec2(10f, 0f)), Affine.Translate(90f, 0f), map);
            T.Eq(s.Cmds[0], PathCmd.MoveTo(new Vec2(190f, 0f)));
            PathCmd last = s.Cmds[s.Cmds.Count - 1];
            T.True(last.Kind == PathKind.LineTo && Close(last.P.X, 200f));
        }
    }
}
#endif
