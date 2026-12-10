#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/clip.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomClipTests
    {
        static List<Vec2> Square(float x, float y, float w) { return new List<Vec2> { new Vec2(x, y), new Vec2(x + w, y), new Vec2(x + w, y + w), new Vec2(x, y + w) }; }

        // Area by sampling a fine grid of points (winding rule `rule`).
        internal static float Area(Path p, FillRule rule)
        {
            Rect b = p.Bounds();
            float step = 0.25f;
            uint n = 0;
            for (float y = b.Min.Y + step * 0.5f; y < b.Max.Y; y += step)
                for (float x = b.Min.X + step * 0.5f; x < b.Max.X; x += step)
                    if (p.Contains(new Vec2(x, y), Affine.Identity, rule)) n++;
            return n * step * step;
        }

        [Test]
        static void convex_polygons_are_recognised()
        {
            List<Vec2> r = Clip.ConvexPolygon(Path.Rect(0f, 0f, 10f, 5f));
            T.True(r != null && r.Count == 4);
            Path tri = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(5f, 0f)).LineTo(new Vec2(10f, 0f)).LineTo(new Vec2(0f, 10f));
            List<Vec2> t = Clip.ConvexPolygon(tri);
            T.True(t != null && t.Count == 3, "an open polygon closes; a straight-through corner goes");
            Path bow = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(10f, 10f)).LineTo(new Vec2(10f, 0f)).LineTo(new Vec2(0f, 10f)).Close();
            T.True(Clip.ConvexPolygon(bow) == null, "self-crossing");
            T.True(Clip.ConvexPolygon(Path.Star(0f, 0f, 10f, 4f, 5)) == null, "concave");
            T.True(Clip.ConvexPolygon(Path.Ellipse(0f, 0f, 5f, 5f)) == null, "curved");
            Path two = Path.Rect(0f, 0f, 1f, 1f);
            two.Cmds.AddRange(Path.Rect(5f, 5f, 1f, 1f).Cmds);
            T.True(Clip.ConvexPolygon(two) == null, "two subpaths");
            T.True(Clip.ConvexPolygon(Path.Line(Vec2.Zero, new Vec2(1f, 1f))) == null);
        }

        [Test]
        static void rectangles_clip_to_their_overlap()
        {
            Path r = Clip.ClipConvex(Path.Rect(0f, 0f, 10f, 10f), Square(5f, 5f, 10f));
            T.Eq(r.Bounds(), new Rect(5f, 5f, 10f, 10f));
            T.True(Math.Abs(Area(r, FillRule.NonZero) - 25f) < 0.01f);
            T.True(Clip.ClipConvex(Path.Rect(0f, 0f, 1f, 1f), Square(5f, 5f, 1f)).IsEmpty(), "no overlap, no contour");
            // A shape around the whole polygon becomes the polygon.
            Path all = Clip.ClipConvex(Path.Rect(-50f, -50f, 100f, 100f), Square(0f, 0f, 4f));
            T.True(Math.Abs(Area(all, FillRule.NonZero) - 16f) < 0.01f, all.ToString());
            T.True(Clip.ClipConvex(Path.Rect(0f, 0f, 1f, 1f), new[] { Vec2.Zero, new Vec2(1f, 1f) }).IsEmpty());
        }

        [Test]
        static void curves_stay_curves_and_areas_are_exact()
        {
            // A circle of radius 10 cut by the half-plane x >= 0 (a big square): half the disc.
            Path circle = Path.Ellipse(0f, 0f, 10f, 10f);
            Path half = Clip.ClipConvex(circle, Square(0f, -20f, 40f));
            T.True(half.Cmds.Any(c => c.Kind == PathKind.CubicTo), "the arc is still a curve");
            float full = Area(circle, FillRule.NonZero);
            T.True(Math.Abs(Area(half, FillRule.NonZero) - full / 2f) < 1f, Area(half, FillRule.NonZero) + " vs " + full / 2f);
            // Every point of the result's curves lies inside the polygon.
            Rect b = half.Bounds();
            T.True(b.Min.X >= -1e-4f && b.Max.X <= 10f + 1e-3f, b.ToString());
            // A quarter: the circle inside a square at its centre.
            Path q = Clip.ClipConvex(circle, Square(0f, 0f, 30f));
            T.True(Math.Abs(Area(q, FillRule.NonZero) - full / 4f) < 1f);
            // A wavy cubic crossing the line three times.
            Path wave = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(3f, 20f), new Vec2(6f, -20f), new Vec2(10f, 5f)).LineTo(new Vec2(10f, 10f)).LineTo(new Vec2(0f, 10f)).Close();
            Path cut = Clip.ClipConvex(wave, Square(-5f, 2f, 20f));
            // Sample the original, keeping points with y >= 2 inside the square.
            uint n = 0;
            for (float y = -20f + 0.125f; y < 20f; y += 0.25f)
                for (float x = -5f + 0.125f; x < 15f; x += 0.25f)
                    if (y >= 2f && x <= 15f && wave.Contains(new Vec2(x, y), Affine.Identity, FillRule.NonZero)) n++;
            float expect = n * 0.0625f;
            T.True(Math.Abs(Area(cut, FillRule.NonZero) - expect) < 1.5f, Area(cut, FillRule.NonZero) + " vs " + expect);
        }

        [Test]
        static void holes_and_fill_rules_survive()
        {
            // A ring (outer square, inner square the other way round) cut in half keeps its hole.
            Path ring = Path.Rect(0f, 0f, 20f, 20f);
            ring.Cmds.AddRange(new Path().MoveTo(new Vec2(5f, 5f)).LineTo(new Vec2(5f, 15f)).LineTo(new Vec2(15f, 15f)).LineTo(new Vec2(15f, 5f)).Close().Cmds);
            Path cut = Clip.ClipConvex(ring, Square(10f, -10f, 40f));
            T.True(Math.Abs(Area(cut, FillRule.NonZero) - (200f - 50f)) < 0.1f);
            T.True(!cut.Contains(new Vec2(12f, 10f), Affine.Identity, FillRule.NonZero), "the hole stays a hole");
            // Even-odd: the same hole drawn the same way round.
            Path eo = Path.Rect(0f, 0f, 20f, 20f);
            eo.Cmds.AddRange(Path.Rect(5f, 5f, 10f, 10f).Cmds);
            cut = Clip.ClipConvex(eo, Square(10f, -10f, 40f));
            T.True(Math.Abs(Area(cut, FillRule.EvenOdd) - 150f) < 0.1f);
            // A rotated (diamond) polygon, and a path that never closes itself.
            Vec2[] diamond = { new Vec2(10f, 0f), new Vec2(20f, 10f), new Vec2(10f, 20f), new Vec2(0f, 10f) };
            Path open = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(20f, 0f)).LineTo(new Vec2(20f, 20f)).LineTo(new Vec2(0f, 20f));
            cut = Clip.ClipConvex(open, diamond);
            List<Vec2> pts = cut.Cmds.Where(c => c.Kind == PathKind.MoveTo || c.Kind == PathKind.LineTo).Select(c => c.P).ToList();
            float shoelace = 0f;
            for (int i = 0; i < pts.Count; i++) shoelace += pts[i].Cross(pts[(i + 1) % pts.Count]);
            shoelace *= 0.5f;
            T.True(Math.Abs(Math.Abs(shoelace) - 200f) < 1e-3f, shoelace + ": " + cut);
        }
    }
}
#endif
