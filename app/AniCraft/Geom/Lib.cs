// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/lib.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;

namespace CapriDesktop.AniCraft.Geom
{
    // AniCraft geometry (layer L0): points, affine transforms, rectangles and Bezier paths.
    //
    // Everything here is pure math with no allocation beyond the path buffers, deterministic
    // across platforms (plain `f32`, no fused ops that depend on the target).

    // A 2D point or vector.
    internal struct Vec2 : IEquatable<Vec2>
    {
        public float X, Y;

        public static readonly Vec2 Zero = new Vec2(0f, 0f);

        public Vec2(float x, float y) { X = x; Y = y; }

        public float Dot(Vec2 o) { return X * o.X + Y * o.Y; }
        public float Cross(Vec2 o) { return X * o.Y - Y * o.X; }
        // Exact wherever the true length is a finite `f32`. The squares leave `f32` for components
        // past about 1.8e19 (or below 1e-19), so only then is the slower `hypot` taken: in range
        // the result is the multiply's, bit for bit, at its cost (0.85 ns against 0.83 ns; `hypot`
        // alone is 1.9 ns, and this is on the flattening and stroking paths).
        public float Length()
        {
            float sq = Dot(this);
            return Rs.IsNormal(sq) ? Rs.Sqrt(sq) : Rs.Hypot(X, Y);
        }
        public Vec2 Normalized()
        {
            float l = Length();
            return l > 1e-12f ? this * (1f / l) : Zero;
        }
        // Perpendicular (rotated +90 degrees in y-down screen space).
        public Vec2 Perp() { return new Vec2(-Y, X); }
        public Vec2 Lerp(Vec2 o, float t) { return this + (o - this) * t; }
        public float Distance(Vec2 o) { return (o - this).Length(); }
        public bool IsFinite() { return Rs.IsFinite(X) && Rs.IsFinite(Y); }

        public static Vec2 operator +(Vec2 a, Vec2 b) { return new Vec2(a.X + b.X, a.Y + b.Y); }
        public static Vec2 operator -(Vec2 a, Vec2 b) { return new Vec2(a.X - b.X, a.Y - b.Y); }
        public static Vec2 operator *(Vec2 a, float s) { return new Vec2(a.X * s, a.Y * s); }
        public static Vec2 operator -(Vec2 a) { return new Vec2(-a.X, -a.Y); }
        // Rust's derived PartialEq: field by field, NaN unequal.
        public static bool operator ==(Vec2 a, Vec2 b) { return a.X == b.X && a.Y == b.Y; }
        public static bool operator !=(Vec2 a, Vec2 b) { return !(a == b); }
        public bool Equals(Vec2 o) { return this == o; }
        public override bool Equals(object o) { return o is Vec2 && this == (Vec2)o; }
        public override int GetHashCode() { return X.GetHashCode() * 31 + Y.GetHashCode(); }
        public override string ToString() { return "Vec2 { x: " + Geo.Num(X) + ", y: " + Geo.Num(Y) + " }"; }
    }

    // Axis-aligned rectangle (min inclusive, max exclusive in raster use).
    internal struct Rect : IEquatable<Rect>
    {
        public Vec2 Min, Max;

        // The empty rectangle: union identity.
        public static readonly Rect Empty = new Rect { Min = new Vec2(float.PositiveInfinity, float.PositiveInfinity), Max = new Vec2(float.NegativeInfinity, float.NegativeInfinity) };

        public Rect(float x0, float y0, float x1, float y1)
        {
            Min = new Vec2(Rs.Min(x0, x1), Rs.Min(y0, y1));
            Max = new Vec2(Rs.Max(x0, x1), Rs.Max(y0, y1));
        }
        public static Rect FromPoints(Vec2 a, Vec2 b) { return new Rect(a.X, a.Y, b.X, b.Y); }
        public bool IsEmpty() { return !(Max.X > Min.X && Max.Y > Min.Y); }
        public float Width() { return Rs.Max(Max.X - Min.X, 0f); }
        public float Height() { return Rs.Max(Max.Y - Min.Y, 0f); }
        public Vec2 Center() { return (Min + Max) * 0.5f; }
        public void Include(Vec2 p)
        {
            Min.X = Rs.Min(Min.X, p.X);
            Min.Y = Rs.Min(Min.Y, p.Y);
            Max.X = Rs.Max(Max.X, p.X);
            Max.Y = Rs.Max(Max.Y, p.Y);
        }
        public Rect Union(Rect o)
        {
            return new Rect { Min = new Vec2(Rs.Min(Min.X, o.Min.X), Rs.Min(Min.Y, o.Min.Y)), Max = new Vec2(Rs.Max(Max.X, o.Max.X), Rs.Max(Max.Y, o.Max.Y)) };
        }
        public Rect Intersect(Rect o)
        {
            return new Rect { Min = new Vec2(Rs.Max(Min.X, o.Min.X), Rs.Max(Min.Y, o.Min.Y)), Max = new Vec2(Rs.Min(Max.X, o.Max.X), Rs.Min(Max.Y, o.Max.Y)) };
        }
        public Rect Inflate(float d) { return new Rect { Min = Min - new Vec2(d, d), Max = Max + new Vec2(d, d) }; }
        public bool Contains(Vec2 p) { return p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y; }
        // Bounds of this rectangle after a transform.
        public Rect Transformed(Affine m)
        {
            // Only a rectangle with no points stays as it is: a flat one (a horizontal or vertical
            // line's bounds) still moves with the transform.
            if (!(Min.X <= Max.X && Min.Y <= Max.Y)) return this;
            Rect r = Empty;
            foreach (Vec2 p in new[] { Min, new Vec2(Max.X, Min.Y), Max, new Vec2(Min.X, Max.Y) }) r.Include(m.Apply(p));
            return r;
        }

        public static bool operator ==(Rect a, Rect b) { return a.Min == b.Min && a.Max == b.Max; }
        public static bool operator !=(Rect a, Rect b) { return !(a == b); }
        public bool Equals(Rect o) { return this == o; }
        public override bool Equals(object o) { return o is Rect && this == (Rect)o; }
        public override int GetHashCode() { return Min.GetHashCode() * 31 + Max.GetHashCode(); }
        public override string ToString() { return "Rect { min: " + Min + ", max: " + Max + " }"; }
    }

    // The crate's free functions.
    internal static partial class Geo
    {
        // Linear interpolation of scalars.
        internal static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        // Geometric interpolation of scalars: `a * (b / a)^t`, the straight line between them on a
        // logarithmic scale, so equal steps of `t` multiply by equal factors. Two scale axes moved
        // this way keep the product of their ends on the way (ADR 0115). It needs both ends on the
        // same side of zero; ends that differ in sign, a zero end or anything not finite fall back
        // to [`lerp`]. Exactly `a` at 0 and `b` at 1; outside 0..=1 it goes on in the same ratio and
        // never crosses zero.
        internal static float LerpGeometric(float a, float b, float t)
        {
            if (t == 0f) return a;
            if (t == 1f) return b;
            if (Rs.IsFinite(a) && Rs.IsFinite(b) && Rs.IsFinite(t) && a * b > 0f)
            {
                float v = a * Rs.Powf(b / a, t);
                if (Rs.IsFinite(v)) return v;
            }
            return Lerp(a, b, t);
        }

        internal static string Num(float v) { return v.ToString("R", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
