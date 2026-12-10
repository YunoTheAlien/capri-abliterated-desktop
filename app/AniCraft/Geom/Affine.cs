// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/affine.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;

namespace CapriDesktop.AniCraft.Geom
{
    // 2D affine transforms and their decomposition for tweening.

    // Affine transform `[a b c d e f]` mapping `(x, y)` to `(a x + c y + e, b x + d y + f)`
    // (the column convention used by SVG, PDF and most animation formats).
    internal struct Affine : IEquatable<Affine>
    {
        public float A, B, C, D, E, F;

        public Affine(float a, float b, float c, float d, float e, float f) { A = a; B = b; C = c; D = d; E = e; F = f; }

        public static readonly Affine Identity = new Affine(1f, 0f, 0f, 1f, 0f, 0f);

        // The six numbers as Rust's `m` array, by index.
        public float this[int i]
        {
            get { switch (i) { case 0: return A; case 1: return B; case 2: return C; case 3: return D; case 4: return E; case 5: return F; } throw new IndexOutOfRangeException(); }
            set { switch (i) { case 0: A = value; break; case 1: B = value; break; case 2: C = value; break; case 3: D = value; break; case 4: E = value; break; case 5: F = value; break; default: throw new IndexOutOfRangeException(); } }
        }

        public static Affine Translate(float tx, float ty) { return new Affine(1f, 0f, 0f, 1f, tx, ty); }
        public static Affine Scale(float sx, float sy) { return new Affine(sx, 0f, 0f, sy, 0f, 0f); }
        // Rotation by `radians` (clockwise on a y-down screen).
        public static Affine Rotate(float radians)
        {
            float s = Rs.Sin(radians), c = Rs.Cos(radians);
            return new Affine(c, s, -s, c, 0f, 0f);
        }

        // `self o other`: apply `other` first, then `self`.
        public Affine ThenApplyTo(Affine o)
        {
            return new Affine(
                A * o.A + C * o.B,
                B * o.A + D * o.B,
                A * o.C + C * o.D,
                B * o.C + D * o.D,
                A * o.E + C * o.F + E,
                B * o.E + D * o.F + F);
        }

        // Composition in reading order: `a.mul(b)` applies `b` first, then `a`.
        public Affine Mul(Affine other) { return ThenApplyTo(other); }

        public Vec2 Apply(Vec2 p) { return new Vec2(A * p.X + C * p.Y + E, B * p.X + D * p.Y + F); }

        // Applies only the linear part (for vectors).
        public Vec2 ApplyVector(Vec2 v) { return new Vec2(A * v.X + C * v.Y, B * v.X + D * v.Y); }

        public float Determinant() { return A * D - B * C; }

        // Inverse, or `None` for a singular matrix or non-finite input or result.
        public Affine? Inverse()
        {
            float det = Determinant();
            if (!Rs.IsFinite(det) || Math.Abs(det) < 1e-12f) return null;
            float inv = 1f / det;
            float ia = D * inv, ib = -B * inv, ic = -C * inv, id = A * inv;
            Affine inverse = new Affine(ia, ib, ic, id, -(ia * E + ic * F), -(ib * E + id * F));
            // A finite determinant does not cover translation or overflow in the inverse.
            return inverse.IsFinite() ? inverse : (Affine?)null;
        }

        public Vec2 Translation() { return new Vec2(E, F); }

        public bool IsFinite() { return Rs.IsFinite(A) && Rs.IsFinite(B) && Rs.IsFinite(C) && Rs.IsFinite(D) && Rs.IsFinite(E) && Rs.IsFinite(F); }

        // Approximate uniform scale factor (sqrt of |det|), used for stroke widths and tolerances.
        public float MeanScale() { return Rs.Sqrt(Math.Abs(Determinant())); }

        // Decompose into translation, rotation, scale and skew (QR-style).
        public Decomposed Decompose()
        {
            float a = A, b = B, c = C, d = D, e = E, f = F;
            float sx = Rs.Sqrt(a * a + b * b);
            float det = a * d - b * c;
            float rotation, sy, skew;
            if (sx > 1e-12f)
            {
                sy = det / sx;
                // col1 * col2 = sx * sy * skew
                skew = Math.Abs(det) > 1e-12f ? (a * c + b * d) / det : 0f;
                rotation = Rs.Atan2(b, a);
            }
            else
            {
                // Degenerate first column: take the rotation from the second column, which
                // `compose` maps to (-sin r, cos r) * sy.
                rotation = Rs.Atan2(-c, d);
                sy = Rs.Sqrt(c * c + d * d);
                skew = 0f;
            }
            return new Decomposed { Tx = e, Ty = f, Sx = sx, Sy = sy, Rotation = rotation, Skew = skew };
        }

        public static bool operator ==(Affine x, Affine y) { return x.A == y.A && x.B == y.B && x.C == y.C && x.D == y.D && x.E == y.E && x.F == y.F; }
        public static bool operator !=(Affine x, Affine y) { return !(x == y); }
        public bool Equals(Affine o) { return this == o; }
        public override bool Equals(object o) { return o is Affine && this == (Affine)o; }
        public override int GetHashCode() { return A.GetHashCode() ^ (B.GetHashCode() * 3) ^ (C.GetHashCode() * 5) ^ (D.GetHashCode() * 7) ^ (E.GetHashCode() * 11) ^ (F.GetHashCode() * 13); }
        public override string ToString() { return "Affine { m: [" + Geo.Num(A) + ", " + Geo.Num(B) + ", " + Geo.Num(C) + ", " + Geo.Num(D) + ", " + Geo.Num(E) + ", " + Geo.Num(F) + "] }"; }
    }

    // Transform components that interpolate well over time.
    internal struct Decomposed
    {
        public float Tx, Ty, Sx, Sy;
        // Radians.
        public float Rotation;
        // Shear factor (x += skew * y before scaling).
        public float Skew;

        public static Decomposed Default { get { return new Decomposed { Tx = 0f, Ty = 0f, Sx = 1f, Sy = 1f, Rotation = 0f, Skew = 0f }; } }

        // `T * R * Shear * S`: the inverse of [`Affine::decompose`].
        public Affine Compose()
        {
            Affine t = Affine.Translate(Tx, Ty);
            Affine r = Affine.Rotate(Rotation);
            Affine k = new Affine(1f, 0f, Skew, 1f, 0f, 0f);
            Affine s = Affine.Scale(Sx, Sy);
            return t.Mul(r).Mul(k).Mul(s);
        }

        // Component-wise interpolation; rotation takes the shortest arc.
        public Decomposed Lerp(Decomposed o, float t)
        {
            float dr = o.Rotation - Rotation;
            if (Rs.IsFinite(dr))
            {
                float pi = Rs.Pi;
                if (dr > pi || dr < -pi) dr = Rs.RemEuclid(dr + pi, Rs.Tau) - pi;
            }
            else dr = 0f;
            return new Decomposed
            {
                Tx = Geo.Lerp(Tx, o.Tx, t),
                Ty = Geo.Lerp(Ty, o.Ty, t),
                Sx = Geo.Lerp(Sx, o.Sx, t),
                Sy = Geo.Lerp(Sy, o.Sy, t),
                Rotation = Rotation + dr * t,
                Skew = Geo.Lerp(Skew, o.Skew, t),
            };
        }
    }
}
