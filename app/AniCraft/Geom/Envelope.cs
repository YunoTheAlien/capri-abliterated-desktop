// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/envelope.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;

namespace CapriDesktop.AniCraft.Geom
{
    // Envelope (ADR 0080): bending outlines by a bicubic Bezier patch, as Animate's Modify >
    // Transform > Envelope does.
    //
    // The patch has 4 x 4 control points over a rest rectangle. A point at `(u, v)` of the
    // rectangle (0 to 1 across and down) goes to `sum B_i(u) B_j(v) P_ij`, the Bernstein polynomials of
    // degree 3. At rest the control points are evenly spaced (a third of the way apart), and the
    // map is exactly the identity (Bernstein polynomials reproduce linear functions).
    //
    // The image of a cubic under the patch is a curve of degree 9, so it is approximated: each
    // segment is cut in halves until the cubic through its mapped control points is within the
    // tolerance of the true image at its quarter points. A straight segment that stays straight (any
    // affine part of the patch) stays one line.
    //
    // A mesh is the patch's 16 control points, row by row from the top-left (`points[4 * row + column]`).
    internal static class Envelope
    {
        // Most times a segment is halved.
        const uint MaxDepth = 10;
        // Most commands a bent path may have; beyond it [`warp`] declines.
        internal const int MaxCommands = 200000;

        // The indices of the boundary handles, clockwise from the top-left corner: corners and the two
        // tangent points of each side (the inner four follow them, [`coons_interior`]).
        internal static readonly int[] Boundary = { 0, 1, 2, 3, 7, 11, 15, 14, 13, 12, 8, 4 };
        // The corners, clockwise from the top-left.
        internal static readonly int[] CornerIndices = { 0, 3, 15, 12 };

        // The mesh that leaves everything where it is: control points evenly over `rest`.
        internal static Vec2[] RestMesh(Rect rest)
        {
            Vec2[] m = new Vec2[16];
            for (int k = 0; k < 16; k++)
            {
                float i = k % 4, j = k / 4;
                m[k] = new Vec2(rest.Min.X + rest.Width() * i / 3f, rest.Min.Y + rest.Height() * j / 3f);
            }
            return m;
        }

        static Vec2 Blend(Vec2 a, Vec2 b, Vec2 c, Vec2 d, Vec2 e, Vec2 f, Vec2 g, Vec2 h)
        {
            return (a * -4f + (b + c) * 6f - (d + e) * 2f + (f + g) * 3f - h) * (1f / 9f);
        }

        // Sets the four inner control points from the boundary, as a bicubic Coons patch does: the
        // sides bend the inside smoothly, and a rest boundary gives the rest mesh.
        internal static void CoonsInterior(Vec2[] m)
        {
            Func<int, int, Vec2> p = (r, c) => m[4 * r + c];
            Vec2 p11 = Blend(p(0, 0), p(0, 1), p(1, 0), p(0, 3), p(3, 0), p(3, 1), p(1, 3), p(3, 3));
            Vec2 p12 = Blend(p(0, 3), p(0, 2), p(1, 3), p(0, 0), p(3, 3), p(3, 2), p(1, 0), p(3, 0));
            Vec2 p21 = Blend(p(3, 0), p(3, 1), p(2, 0), p(3, 3), p(0, 0), p(0, 1), p(2, 3), p(0, 3));
            Vec2 p22 = Blend(p(3, 3), p(3, 2), p(2, 3), p(3, 0), p(0, 3), p(0, 2), p(2, 0), p(0, 0));
            m[5] = p11;
            m[6] = p12;
            m[9] = p21;
            m[10] = p22;
        }

        // Distort (ADR 0142): the mesh whose four sides are the straight lines between `corners`
        // (clockwise from the top-left). Its control points lie evenly on the bilinear surface through
        // the corners, so the patch is exactly that surface: every point keeps its share of the way
        // across and down.
        internal static Vec2[] QuadMesh(Vec2[] corners)
        {
            Vec2 tl = corners[0], tr = corners[1], br = corners[2], bl = corners[3];
            Vec2[] m = new Vec2[16];
            for (int k = 0; k < 16; k++)
            {
                float u = (k % 4) / 3f, v = (k / 4) / 3f;
                m[k] = tl.Lerp(tr, u).Lerp(bl.Lerp(br, u), v);
            }
            return m;
        }

        // The corners of a mesh, clockwise from the top-left.
        internal static Vec2[] Corners(Vec2[] mesh) { return new[] { mesh[0], mesh[3], mesh[15], mesh[12] }; }

        // The affine map that takes `rest` onto the quad `corners`, when there is one: the quad is a
        // parallelogram (within `tol`). Any other quad bends what it distorts, and no matrix does that.
        internal static Affine? QuadAffine(Rect rest, Vec2[] corners, float tol)
        {
            Vec2 tl = corners[0], tr = corners[1], br = corners[2], bl = corners[3];
            float w = rest.Width(), h = rest.Height();
            if (!(w > 1e-6f && h > 1e-6f) || !Array.TrueForAll(corners, p => p.IsFinite()) || (tl + br).Distance(tr + bl) > tol) return null;
            Vec2 ux = (tr - tl) * (1f / w), uy = (bl - tl) * (1f / h);
            Affine lin = new Affine(ux.X, ux.Y, uy.X, uy.Y, 0f, 0f);
            return Affine.Translate(tl.X, tl.Y).Mul(lin).Mul(Affine.Translate(-rest.Min.X, -rest.Min.Y));
        }

        static void Bernstein(double t, double[] b)
        {
            double u = 1.0 - t;
            b[0] = u * u * u; b[1] = 3.0 * u * u * t; b[2] = 3.0 * u * t * t; b[3] = t * t * t;
        }

        // Where the patch puts `p` (a point of the rest rectangle's plane; outside it, the patch's
        // polynomial carries on).
        internal static Vec2 Map(Vec2[] mesh, Rect rest, Vec2 p)
        {
            double w = rest.Width(), h = rest.Height();
            if (!(w > 1e-9 && h > 1e-9)) return p;
            double u = ((double)p.X - rest.Min.X) / w;
            double v = ((double)p.Y - rest.Min.Y) / h;
            double[] bu = new double[4], bv = new double[4];
            Bernstein(u, bu);
            Bernstein(v, bv);
            double x = 0.0, y = 0.0;
            for (int k = 0; k < 16; k++)
            {
                double wgt = bu[k % 4] * bv[k / 4];
                x += wgt * mesh[k].X;
                y += wgt * mesh[k].Y;
            }
            return new Vec2((float)x, (float)y);
        }

        static void Split(Vec2[] c, out Vec2[] first, out Vec2[] second)
        {
            Vec2 ab = c[0].Lerp(c[1], 0.5f), bc = c[1].Lerp(c[2], 0.5f), cd = c[2].Lerp(c[3], 0.5f);
            Vec2 abc = ab.Lerp(bc, 0.5f), bcd = bc.Lerp(cd, 0.5f);
            Vec2 m = abc.Lerp(bcd, 0.5f);
            first = new[] { c[0], ab, abc, m };
            second = new[] { m, bcd, cd, c[3] };
        }

        // Whether every mesh point is finite and the rest rectangle has an area.
        internal static bool Valid(Vec2[] mesh, Rect rest)
        {
            return Array.TrueForAll(mesh, p => Rs.IsFinite(p.X) && Rs.IsFinite(p.Y)) && rest.Width() > 1e-6f && rest.Height() > 1e-6f && Rs.IsFinite(rest.Min.X) && Rs.IsFinite(rest.Min.Y) && Rs.IsFinite(rest.Max.X) && Rs.IsFinite(rest.Max.Y);
        }

        static Vec2[] LineCubic(Vec2 a, Vec2 b) { return new[] { a, a.Lerp(b, 1f / 3f), a.Lerp(b, 2f / 3f), b }; }

        // `path` bent by the patch (both in the same space), within `tol`. `None` when the bent path
        // would be too large ([`MAX_COMMANDS`]) or the mesh isn't valid.
        internal static Path Warp(Path path, Vec2[] mesh, Rect rest, float tol)
        {
            if (!Valid(mesh, rest)) return null;
            tol = Rs.IsFinite(tol) ? Rs.Max(tol, 1e-4f) : 0.05f;
            Path output = new Path();
            Vec2 start = Vec2.Zero, cur = Vec2.Zero;
            foreach (PathCmd c in path.Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        output.MoveTo(Map(mesh, rest, c.P));
                        start = c.P;
                        cur = c.P;
                        break;
                    case PathKind.LineTo:
                        Segment(output, LineCubic(cur, c.P), true, mesh, rest, tol, 0);
                        cur = c.P;
                        break;
                    case PathKind.QuadTo:
                        Segment(output, new[] { cur, cur.Lerp(c.A, 2f / 3f), c.P.Lerp(c.A, 2f / 3f), c.P }, false, mesh, rest, tol, 0);
                        cur = c.P;
                        break;
                    case PathKind.CubicTo:
                        Segment(output, new[] { cur, c.A, c.B, c.P }, false, mesh, rest, tol, 0);
                        cur = c.P;
                        break;
                    default:
                        // The closing edge bends too: when it no longer is straight, draw it, then
                        // close on the start.
                        if (cur != start && !StaysStraight(LineCubic(cur, start), mesh, rest, tol)) Segment(output, LineCubic(cur, start), true, mesh, rest, tol, 0);
                        output.Close();
                        cur = start;
                        break;
                }
                if (output.Cmds.Count > MaxCommands) return null;
            }
            return output;
        }

        static readonly float[] Quarters = { 0.25f, 0.5f, 0.75f };

        // Whether the line `c` (as a cubic) stays straight: its image's quarter points are on the
        // chord between its mapped ends, evenly.
        static bool StaysStraight(Vec2[] c, Vec2[] mesh, Rect rest, float tol)
        {
            Vec2 a = Map(mesh, rest, c[0]), b = Map(mesh, rest, c[3]);
            foreach (float t in Quarters) if (!(Map(mesh, rest, Geo.CubicPoint(c, t)).Distance(a.Lerp(b, t)) <= tol)) return false;
            return true;
        }

        // One segment (as a cubic, `straight` when it is a line), bent and appended.
        static void Segment(Path output, Vec2[] c, bool straight, Vec2[] mesh, Rect rest, float tol, uint depth)
        {
            Vec2[] m = { Map(mesh, rest, c[0]), Map(mesh, rest, c[1]), Map(mesh, rest, c[2]), Map(mesh, rest, c[3]) };
            float err = 0f;
            foreach (float t in Quarters) err = Rs.Max(err, Map(mesh, rest, Geo.CubicPoint(c, t)).Distance(Geo.CubicPoint(m, t)));
            if (straight && StaysStraight(c, mesh, rest, tol))
            {
                output.LineTo(m[3]);
                return;
            }
            if (err <= tol || depth >= MaxDepth || output.Cmds.Count > MaxCommands)
            {
                output.CubicTo(m[1], m[2], m[3]);
                return;
            }
            Vec2[] a, b;
            Split(c, out a, out b);
            Segment(output, a, false, mesh, rest, tol, depth + 1);
            Segment(output, b, false, mesh, rest, tol, depth + 1);
        }
    }
}
