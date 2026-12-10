#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/svg.rs and envelope.rs tests at
// dda7d283, MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomSvgTests
    {
        [Test]
        static void arcs_land_on_the_ellipse()
        {
            // A half circle of radius 5 from (0,0) to (10,0), sweeping through (5,-5) or (5,5).
            foreach (bool sweep in new[] { true, false })
            {
                float midY = sweep ? -5f : 5f;
                Path p = new Path().MoveTo(Vec2.Zero);
                SvgArc.ArcTo(p, 0.0, 0.0, 5.0, 5.0, 0.0, false, sweep, 10.0, 0.0);
                List<Vec2> pts = p.Flatten(Affine.Identity, 0.01f)[0].Points;
                T.True(pts.All(q => Math.Abs(q.Distance(new Vec2(5f, 0f)) - 5f) < 0.05f), "on the circle");
                T.True(pts.Any(q => Math.Abs(q.Y - midY) < 0.05f), "through the right side (" + sweep + ")");
                T.Eq(pts[pts.Count - 1], new Vec2(10f, 0f));
            }
        }

        [Test]
        static void degenerate_arcs()
        {
            // No distance: nothing. Zero radius: a straight line.
            Path p = new Path().MoveTo(Vec2.Zero);
            SvgArc.ArcTo(p, 0.0, 0.0, 5.0, 5.0, 0.0, false, true, 0.0, 0.0);
            T.Eq(p.Cmds.Count, 1);
            SvgArc.ArcTo(p, 0.0, 0.0, 0.0, 5.0, 0.0, false, true, 3.0, 4.0);
            T.Eq(p.Cmds.Count, 2);
        }
    }

    internal static class GeomEnvelopeTests
    {
        static Rect RestRect() { return new Rect(10f, 20f, 110f, 70f); }

        // At rest the map is the identity, and a bent path is the path itself, command for command.
        [Test]
        static void identity_at_rest()
        {
            Rect r = RestRect();
            Vec2[] m = Envelope.RestMesh(r);
            foreach (Vec2 p in new[] { new Vec2(10f, 20f), new Vec2(60f, 45f), new Vec2(110f, 70f), new Vec2(-30f, 200f) })
                T.True(Envelope.Map(m, r, p).Distance(p) < 1e-3f, p.ToString());
            Path path = Path.RoundedRect(10f, 20f, 100f, 50f, 12f);
            path.Cmds.AddRange(Path.Star(60f, 45f, 20f, 8f, 5).Cmds);
            Path bent = Envelope.Warp(path, m, r, 0.01f);
            T.True(bent != null, "bends");
            T.Eq(bent.Cmds.Count, path.Cmds.Count, "nothing is subdivided at rest");
            for (int i = 0; i < bent.Cmds.Count; i++) T.Eq(bent.Cmds[i].Kind, path.Cmds[i].Kind, "lines stay lines");
            List<Polyline> fa = bent.Flatten(Affine.Identity, 0.01f), fb = path.Flatten(Affine.Identity, 0.01f);
            for (int i = 0; i < Math.Min(fa.Count, fb.Count); i++)
                for (int j = 0; j < Math.Min(fa[i].Points.Count, fb[i].Points.Count); j++)
                    T.True(fa[i].Points[j].Distance(fb[i].Points[j]) < 1e-3f);
        }

        // A rest boundary gives the rest interior; moving every point by the same affine map
        // moves the path by it, lines staying lines.
        [Test]
        static void coons_and_affine_meshes()
        {
            Rect r = RestRect();
            Vec2[] m = Envelope.RestMesh(r);
            Vec2[] want = (Vec2[])m.Clone();
            m[5] = Vec2.Zero;
            m[10] = new Vec2(1e3f, 1e3f);
            Envelope.CoonsInterior(m);
            for (int i = 0; i < 16; i++) T.True(m[i].Distance(want[i]) < 1e-3f);
            Affine xf = Affine.Translate(5f, -3f).Mul(Affine.Rotate(0.4f)).Mul(Affine.Scale(1.5f, 0.75f));
            Vec2[] moved = want.Select(p => xf.Apply(p)).ToArray();
            Path path = Path.Rect(20f, 30f, 40f, 20f);
            Path bent = Envelope.Warp(path, moved, r, 0.01f);
            T.True(bent != null, "bends");
            T.True(bent.Cmds.All(c => c.Kind != PathKind.CubicTo), "an affine envelope keeps lines straight");
            List<Vec2> pts = bent.Flatten(Affine.Identity, 0.01f)[0].Points, want2 = path.Flatten(xf, 0.01f)[0].Points;
            for (int i = 0; i < Math.Min(pts.Count, want2.Count); i++) T.True(pts[i].Distance(want2[i]) < 1e-2f, pts[i] + " vs " + want2[i]);
        }

        // A bulged top side bends a straight top edge into a curve through the bulge, within the
        // tolerance of the exact image everywhere.
        [Test]
        static void bending_is_within_tolerance()
        {
            Rect r = RestRect();
            Vec2[] m = Envelope.RestMesh(r);
            m[1].Y -= 30f;
            m[2].Y -= 30f;
            Envelope.CoonsInterior(m);
            Path path = Path.Rect(10f, 20f, 100f, 50f);
            float tol = 0.05f;
            Path bent = Envelope.Warp(path, m, r, tol);
            T.True(bent != null, "bends");
            T.True(bent.Cmds.Any(c => c.Kind == PathKind.CubicTo));
            // The top edge's middle rose by 3/4 of the handles' lift (B_1 + B_2 at 1/2).
            Vec2 top = Envelope.Map(m, r, new Vec2(60f, 20f));
            T.True(Math.Abs(top.Y - (20f - 22.5f)) < 1e-3f, top.ToString());
            // Every point of the exact image of the top edge is near the bent outline.
            List<Vec2> poly = bent.Flatten(Affine.Identity, 0.005f)[0].Points;
            for (int i = 0; i <= 50; i++)
            {
                Vec2 exact = Envelope.Map(m, r, new Vec2(10f + 2f * i, 20f));
                float d = GeomEditTests.Near(exact, poly);
                T.True(d < tol * 2f, i + ": " + d);
            }
        }

        // A quad's mesh is the bilinear surface through its corners: sides stay straight, a
        // parallelogram is an affine map (and only a parallelogram is), and the rest rectangle's
        // own corners give the rest mesh.
        [Test]
        static void quad_meshes_are_bilinear()
        {
            Rect r = RestRect();
            Vec2[] atRest = { r.Min, new Vec2(r.Max.X, r.Min.Y), r.Max, new Vec2(r.Min.X, r.Max.Y) };
            Vec2[] qm = Envelope.QuadMesh(atRest), rm = Envelope.RestMesh(r);
            for (int i = 0; i < 16; i++) T.True(qm[i].Distance(rm[i]) < 1e-3f);
            // A taper: the top side half as wide.
            Vec2[] taper = { new Vec2(35f, 20f), new Vec2(85f, 20f), r.Max, new Vec2(r.Min.X, r.Max.Y) };
            Vec2[] m = Envelope.QuadMesh(taper);
            T.SeqEq(Envelope.Corners(m), taper);
            Vec2 midLeft = Envelope.Map(m, r, new Vec2(10f, 45f));
            T.True(midLeft.Distance(new Vec2(22.5f, 45f)) < 1e-3f, midLeft + ": the left side is the line between its corners");
            Path bent = Envelope.Warp(Path.Rect(10f, 20f, 100f, 50f), m, r, 0.01f);
            T.True(bent != null, "bends");
            T.True(bent.Cmds.All(c => c.Kind != PathKind.CubicTo), "the frame's own sides stay straight");
            T.True(Envelope.QuadAffine(r, taper, 1e-3f) == null, "a taper is no matrix");
            // A sheared, moved parallelogram is one, and it is the map the mesh makes.
            Vec2[] skew = { new Vec2(30f, 0f), new Vec2(180f, 10f), new Vec2(160f, 90f), new Vec2(10f, 80f) };
            Affine? xf = Envelope.QuadAffine(r, skew, 1e-3f);
            T.True(xf.HasValue, "a parallelogram");
            m = Envelope.QuadMesh(skew);
            foreach (Vec2 p in new[] { r.Min, r.Center(), new Vec2(40f, 60f) }) T.True(Envelope.Map(m, r, p).Distance(xf.Value.Apply(p)) < 1e-2f, p.ToString());
        }

        [Test]
        static void invalid_meshes_decline()
        {
            Rect r = RestRect();
            Vec2[] m = Envelope.RestMesh(r);
            m[3].X = float.NaN;
            T.True(Envelope.Warp(Path.Rect(0f, 0f, 1f, 1f), m, r, 0.1f) == null);
            Rect flat = new Rect(0f, 0f, 10f, 0f);
            T.True(Envelope.Warp(Path.Rect(0f, 0f, 1f, 1f), Envelope.RestMesh(flat), flat, 0.1f) == null);
        }
    }
}
#endif
