#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/walk.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomWalkTests
    {
        [Test]
        static void measures_projects_and_walks()
        {
            // An L: right 10, then down 10.
            PathWalk w = PathWalk.New(new[] { new Vec2(0f, 0f), new Vec2(10f, 0f), new Vec2(10f, 10f) });
            T.Eq(w.Length(), 20f);
            T.Eq(w.At(5f), new Vec2(5f, 0f));
            T.Eq(w.At(15f), new Vec2(10f, 5f));
            T.Eq(w.At(-3f), new Vec2(0f, 0f), "clamped to the ends");
            T.Eq(w.At(99f), new Vec2(10f, 10f));
            T.True(Math.Abs(w.Project(new Vec2(4f, -3f)) - 4f) < 1e-5f);
            T.True(Math.Abs(w.Project(new Vec2(14f, 7f)) - 17f) < 1e-5f);
            T.Eq(w.Tangent(2f), new Vec2(1f, 0f));
            T.Eq(w.Tangent(12f), new Vec2(0f, 1f));
            T.True(PathWalk.New(new[] { new Vec2(1f, 1f), new Vec2(1f, 1f) }) == null);
            T.True(PathWalk.New(new[] { new Vec2(float.NaN, 0f), new Vec2(1f, 1f) }) == null);
            T.Eq(w.At(float.NaN), new Vec2(0f, 0f));
        }

        // The usual cubic approximation of a quarter circle of radius `r` about `(0, r)`, from
        // `(0, 0)` heading +x round to `(r, r)` heading +y.
        internal static Path Quarter(float r)
        {
            float k = 0.5522848f * r;
            return new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(k, 0f), new Vec2(r, r - k), new Vec2(r, r));
        }

        [Test]
        static void a_straight_cubic_walks_evenly()
        {
            Path p = new Path().MoveTo(new Vec2(10f, 20f)).LineTo(new Vec2(110f, 20f)).LineTo(new Vec2(110f, 70f));
            CurveWalk w = CurveWalk.New(p);
            T.True(Math.Abs(w.Length() - 150f) < 1e-3f);
            foreach (float s in new[] { 0f, 12.5f, 50f, 99f })
            {
                T.True(w.At(s).Distance(new Vec2(10f + s, 20f)) < 1e-3f, s + ": " + w.At(s));
                T.True(w.Tangent(s).Distance(new Vec2(1f, 0f)) < 1e-5f);
            }
            T.True(w.At(125f).Distance(new Vec2(110f, 45f)) < 1e-3f);
            T.True(w.Tangent(125f).Distance(new Vec2(0f, 1f)) < 1e-5f);
            int cmd; float t;
            w.Locate(125f, out cmd, out t);
            T.Eq(cmd, 2, "the second line is command 2");
            // Anchors by distance: the start, the corner, the end; the walk lands on them exactly.
            T.Eq(w.AnchorDistance(0), (float?)0f);
            float corner = w.AnchorDistance(1).Value;
            T.True(Math.Abs(corner - 100f) < 1e-3f && w.At(corner) == new Vec2(110f, 20f), Rs.Display(corner));
            T.Eq(w.AnchorDistance(2), (float?)w.Length());
            T.Eq(w.AnchorDistance(3), (float?)null);
            T.True(Math.Abs(w.Project(new Vec2(130f, 60f)) - 140f) < 1e-2f);
            Path tail = w.Tail(50f);
            CurveWalk tw = CurveWalk.New(tail);
            T.True(Math.Abs(tw.Length() - 100f) < 1e-2f && tw.At(0f).Distance(new Vec2(60f, 20f)) < 1e-3f);
            T.True(w.Tail(150f) == null, "nothing left at the end");
        }

        [Test]
        static void a_quarter_circle_keeps_to_the_arc_and_turns_with_it()
        {
            float r = 100f;
            CurveWalk w = CurveWalk.New(Quarter(r));
            float arc = Rs.Pi / 2f * r;
            T.True(Math.Abs(w.Length() - arc) / arc < 1e-3f, w.Length() + " vs " + arc);
            for (int i = 0; i <= 20; i++)
            {
                float s = w.Length() * i / 20f;
                Vec2 p = w.At(s);
                // On the circle (the cubic strays by 0.03% of r at most) ...
                T.True(Math.Abs(p.Distance(new Vec2(0f, r)) - r) < 0.03f, i + ": " + p);
                // ... and heading along it: the tangent is perpendicular to the radius.
                Vec2 radial = (p - new Vec2(0f, r)).Normalized();
                T.True(Math.Abs(w.Tangent(s).Dot(radial)) < 2e-3f, i.ToString());
            }
            T.True(w.Tangent(0f).Distance(new Vec2(1f, 0f)) < 1e-5f, w.Tangent(0f).ToString());
            T.True(w.Tangent(arc).Distance(new Vec2(0f, 1f)) < 1e-3f, w.Tangent(arc).ToString());
        }

        [Test]
        static void degenerate_paths_have_no_walk()
        {
            Path p = new Path().MoveTo(new Vec2(1f, 1f));
            T.True(CurveWalk.New(p) == null);
            p.LineTo(new Vec2(1f, 1f));
            T.True(CurveWalk.New(p) == null);
            Path q = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(float.NaN, 1f));
            T.True(CurveWalk.New(q) == null);
            // Only the first subpath is walked; a closing edge is walked too.
            Path c = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(10f, 0f)).LineTo(new Vec2(10f, 10f)).Close().MoveTo(new Vec2(50f, 50f)).LineTo(new Vec2(60f, 50f));
            CurveWalk w = CurveWalk.New(c);
            T.True(Math.Abs(w.Length() - (20f + Rs.Sqrt(200f))) < 1e-2f);
            T.True(w.At(float.NaN).Distance(Vec2.Zero) < 1e-6f);
        }
    }
}
#endif
