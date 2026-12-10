#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/lib.rs and affine.rs tests at
// dda7d283, MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Threading;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomLibTests
    {
        [Test]
        static void geometric_lerp_keeps_the_product_of_two_axes()
        {
            // 100 % x 100 % to 200 % x 50 %: the halfway frame is about 141 % x 71 %.
            float x = Geo.LerpGeometric(1f, 2f, 0.5f), y = Geo.LerpGeometric(1f, 0.5f, 0.5f);
            T.True(Math.Abs(x - Rs.Sqrt2) < 1e-6f && Math.Abs(y - Rs.FracOneSqrt2) < 1e-6f, x + " " + y);
            for (int i = -10; i <= 20; i++)
            {
                float t = i / 10f;
                float p = Geo.LerpGeometric(3f, 0.75f, t) * Geo.LerpGeometric(0.5f, 2f, t);
                T.True(Math.Abs(p - 1.5f) < 1e-5f, "t " + t + ": " + p);
            }
            // The ends exactly; a flipped axis keeps its sign.
            T.Eq(Geo.LerpGeometric(3f, 7f, 0f), 3f);
            T.Eq(Geo.LerpGeometric(3f, 7f, 1f), 7f);
            T.True(Math.Abs(Geo.LerpGeometric(-1f, -4f, 0.5f) + 2f) < 1e-6f);
            // Through zero, from zero, or not finite: the straight line.
            T.Eq(Geo.LerpGeometric(-1f, 1f, 0.25f), Geo.Lerp(-1f, 1f, 0.25f));
            T.Eq(Geo.LerpGeometric(0f, 2f, 0.5f), 1f);
            T.True(float.IsInfinity(Geo.LerpGeometric(1f, float.PositiveInfinity, 0.5f)));
            T.True(Rs.IsFinite(Geo.LerpGeometric(1e-30f, 1e30f, 5f)));
        }

        [Test]
        static void flat_rects_transform_and_empty_ones_stay_empty()
        {
            Rect flat = new Rect(-10f, 0f, 10f, 0f);
            Rect r = flat.Transformed(Affine.Translate(100f, 50f));
            T.Eq(r.Min, new Vec2(90f, 50f));
            T.Eq(r.Max, new Vec2(110f, 50f));
            T.True(r.Inflate(2f).Contains(new Vec2(100f, 51f)));
            Rect e = Rect.Empty.Transformed(Affine.Translate(1f, 1f));
            T.True(e.IsEmpty() && float.IsInfinity(e.Min.X));
        }

        [Test]
        static void rect_union_and_intersect()
        {
            Rect a = new Rect(0f, 0f, 10f, 10f);
            Rect b = new Rect(5f, 5f, 20f, 20f);
            T.Eq(a.Union(b), new Rect(0f, 0f, 20f, 20f));
            T.Eq(a.Intersect(b), new Rect(5f, 5f, 10f, 10f));
            T.True(Rect.Empty.IsEmpty());
            T.Eq(Rect.Empty.Union(a), a);
        }

        [Test]
        static void vec_ops()
        {
            Vec2 v = new Vec2(3f, 4f);
            T.Eq(v.Length(), 5f);
            T.Eq(v.Perp().Dot(v), 0f);
            T.Eq(Vec2.Zero.Normalized(), Vec2.Zero);
        }

        [Test]
        static void length_and_normalized_survive_huge_components()
        {
            Vec2 v = new Vec2(3e19f, 4e19f);
            T.True(Math.Abs(v.Length() / 5e19f - 1f) < 1e-5f, "len " + v.Length());
            Vec2 n = v.Normalized();
            T.True(Math.Abs(n.X - 0.6f) < 1e-5f && Math.Abs(n.Y - 0.8f) < 1e-5f, n.ToString());
            // Squares too small for `f32` no longer read as no length at all.
            float tiny = new Vec2(3e-30f, 4e-30f).Length();
            T.True(Math.Abs(tiny / 5e-30f - 1f) < 1e-5f, "len " + tiny);
            T.Eq(Vec2.Zero.Length(), 0f);
            T.True(float.IsNaN(new Vec2(float.NaN, 1f).Length()));
        }
    }

    internal static class GeomAffineTests
    {
        static bool Close(Affine a, Affine b)
        {
            for (int i = 0; i < 6; i++) if (!(Math.Abs(a[i] - b[i]) < 1e-4f)) return false;
            return true;
        }

        [Test]
        static void decompose_roundtrip_zero_sx()
        {
            foreach (Affine m in new[] { new Affine(0f, 0f, -1f, 0f, 0f, 0f), new Affine(0f, 0f, 0f, 1f, 3f, 4f), new Affine(0f, 0f, 2f, -3f, 1f, 1f) })
                T.True(Close(m.Decompose().Compose(), m), m.Decompose().Compose().ToString());
        }

        [Test]
        static void inverse_roundtrip()
        {
            Affine m = Affine.Translate(10f, -4f).Mul(Affine.Rotate(0.7f)).Mul(Affine.Scale(2f, 0.5f));
            Affine inv = m.Inverse().Value;
            T.True(Close(m.Mul(inv), Affine.Identity));
            T.True(Affine.Scale(0f, 1f).Inverse() == null);
        }

        [Test]
        static void inverse_rejects_non_finite_coefficients()
        {
            foreach (float value in new[] { float.PositiveInfinity, float.NegativeInfinity, float.NaN })
                for (int index = 0; index < 6; index++)
                {
                    Affine m = Affine.Identity;
                    m[index] = value;
                    T.True(m.Inverse() == null, m.ToString());
                }
        }

        [Test]
        static void inverse_rejects_overflow_from_finite_coefficients()
        {
            Affine m = new Affine(0.5f, 0f, 0f, 0.5f, float.MaxValue, 0f);
            T.True(m.IsFinite());
            T.True(m.Inverse() == null);
        }

        [Test]
        static void decompose_compose_identity()
        {
            foreach (float[] one in new[] { new[] { 0.3f, 2f, 1.5f, 0f }, new[] { -2.5f, 0.5f, 3f, 0.2f }, new[] { 1f, 1f, -1f, 0f } })
            {
                Decomposed d = new Decomposed { Tx = 5f, Ty = 7f, Sx = one[1], Sy = one[2], Rotation = one[0], Skew = one[3] };
                Affine m = d.Compose();
                Affine back = m.Decompose().Compose();
                T.True(Close(m, back), m + " vs " + back);
            }
        }

        [Test]
        static void rotation_lerp_takes_short_arc()
        {
            Decomposed a = Decomposed.Default; a.Rotation = 3f;
            Decomposed b = Decomposed.Default; b.Rotation = -3f;
            Decomposed mid = a.Lerp(b, 0.5f);
            T.True(Math.Abs(Math.Abs(mid.Rotation) - Rs.Pi) < 0.01f);
        }

        [Test]
        static void apply_order()
        {
            Affine m = Affine.Translate(10f, 0f).Mul(Affine.Scale(2f, 2f));
            T.Eq(m.Apply(new Vec2(1f, 1f)), new Vec2(12f, 2f));
        }

        [Test]
        static void lerp_huge_rotation_terminates()
        {
            float[] r = null;
            Thread run = new Thread(delegate()
            {
                Decomposed a = Decomposed.Default;
                float[] got = new float[3];
                float[] rots = { 1e9f, float.PositiveInfinity, float.NaN };
                for (int i = 0; i < 3; i++) { Decomposed o = Decomposed.Default; o.Rotation = rots[i]; got[i] = a.Lerp(o, 0.5f).Rotation; }
                r = got;
            });
            run.IsBackground = true;
            run.Start();
            if (!run.Join(5000)) T.Fail("lerp did not terminate");
            foreach (float x in r) T.True(Rs.IsFinite(x), T.Join(r));
            Decomposed d = Decomposed.Default; d.Rotation = 3f;
            Decomposed e = Decomposed.Default; e.Rotation = -3f;
            T.True(Math.Abs(d.Lerp(e, 0.5f).Rotation - Rs.Pi) < 1e-5f);
        }
    }
}
#endif
