// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/brush.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Brush strokes as filled outlines (ADR 0033).
    //
    // A brush paints the area its tip sweeps along the drag. The outline is built in four steps:
    //
    // 1. **Centre line.** The samples are smoothed by fitting cubic curves (`crate::fit_curve`)
    //    and flattened back to points; each point takes the pressure found at the same fraction
    //    of the stroke's length.
    // 2. **Tip space.** Everything is mapped by the inverse of the tip's transform (its size,
    //    roundness and angle), so the tip becomes the unit circle (round) or unit square (square)
    //    scaled by the pressure.
    // 3. **Distance field.** Between two points the tip sweeps exactly the convex hull of the tip
    //    at both ends (position and size both move linearly, and a convex combination of two
    //    points of a convex tip is in the tip). The signed distance to that hull is
    //    `min over t of |x - c(t)| - r(t)` (the L2 norm for round tips, L-infinity for square ones), a
    //    convex function of `t` with a closed-form minimum. The minimum over all segments is the
    //    exact distance to the whole sweep outside it, and 1-Lipschitz everywhere. It is sampled
    //    on a grid, each segment only over its own bounds.
    // 4. **Outline.** The zero level is traced by marching squares (`crate::trace`), with linear
    //    interpolation along cell edges (accurate well below a cell, since the field is a true
    //    distance), mapped back to the stage and fitted with cubic curves again, keeping corners.
    //
    // The result is closed loops (outer boundaries and holes) filled with the even-odd rule. The
    // grid has at most `MAX_CELLS` cells, so cost and memory are bounded for any input.
    //
    // **Tilt** (ADR 0093) turns the tip with the pen's azimuth and widens it as the pen leans.
    // When the tip turns along a stroke there is no one tip space, so the field is sampled in stage
    // space (in tip radii) instead, and each short piece of the stroke measures its distance in its
    // own tip space. **Texture** opens a paper grain of holes in the paint, and **scatter** throws
    // the dabs either side of the line: both are fixed patterns, so the same stroke always gives
    // the same outline, and both are still vector outlines.

    // The tip's outline.
    internal enum TipShape { Round, Square }

    // A brush tip: its shape, its size (diameter or side, in stage units), its angle (degrees,
    // clockwise on the stage) and roundness (the narrow side as a fraction of the wide one).
    internal struct Tip
    {
        public TipShape Shape;
        public float Size, Angle, Roundness;

        public static Tip Round(float size) { return new Tip { Shape = TipShape.Round, Size = size, Angle = 0f, Roundness = 1f }; }

        // Maps the unit tip (circle or square of radius 1 about the origin) onto the stage.
        public Affine ToStage()
        {
            float half = Rs.IsFinite(Size) ? Rs.Max(Size, 0f) * 0.5f : 0f;
            float round = Rs.IsFinite(Roundness) ? Rs.Clamp(Roundness, 0.05f, 1f) : 1f;
            float angle = Rs.IsFinite(Angle) ? Rs.RemEuclid(Angle, 180f) : 0f;
            Affine r = angle == 0f ? Affine.Identity : Affine.Rotate(Rs.ToRadians(angle));
            return r.Mul(Affine.Scale(half, half * round));
        }
    }

    // A pen's tilt, as the W3C Pointer Events spec gives it (in degrees): `altitude` from 90
    // (upright) to 0 (lying on the tablet), and `azimuth`, the direction the pen leans toward on
    // the stage, clockwise from the +x axis.
    internal struct Tilt
    {
        public float Altitude, Azimuth;

        // How far the pen leans: 0 upright, 1 flat (`1 - altitude / 90 degrees`).
        public float Lean()
        {
            float a = Rs.IsFinite(Altitude) ? Rs.Clamp(Altitude, 0f, 90f) : 90f;
            return 1f - a / 90f;
        }

        // The lean as a vector toward the azimuth (length [`Tilt::lean`]), which blends smoothly
        // between samples and through upright.
        internal Vec2 Vector()
        {
            float az = Rs.IsFinite(Azimuth) ? Rs.ToRadians(Rs.RemEuclid(Azimuth, 360f)) : 0f;
            return new Vec2(Rs.Cos(az), Rs.Sin(az)) * Lean();
        }
    }

    // One pointer sample: where, the pen pressure (0..1; a mouse gives 1) and the pen's tilt
    // where the system reports it.
    internal struct Sample
    {
        public Vec2 At;
        public float Pressure;
        public Tilt? Tilt;

        // A sample with no tilt.
        public Sample(Vec2 at, float pressure) { At = at; Pressure = pressure; Tilt = null; }
    }

    // What a pen's tilt shapes (Animate's tilt option).
    internal struct TiltResponse
    {
        // The tip turns with the pen: its angle is the brush's angle plus the azimuth.
        public bool Angle;
        // The tip widens as the pen leans: by `1 + TILT_WIDTH x lean`.
        public bool Width;
    }

    // How a stroke is shaped beyond its tip (ADR 0068): tapered ends, separate dabs and a ragged
    // edge. The default shapes nothing (ADR 0033's plain sweep).
    internal struct Shaping : IEquatable<Shaping>
    {
        // The part of the stroke's length (`0..=0.5`) over which it swells from a point at its
        // start, and thins to a point at its end.
        public float TaperStart, TaperEnd;
        // `0`: one continuous sweep. Otherwise the tip is stamped as separate dabs this far apart,
        // as a multiple of its size (`0.05..=10`).
        public float Spacing;
        // How far the edge is worn away, as a part of the tip's size (`0..=0.5`): a chalk-like
        // ragged edge from a fixed noise pattern, so it is the same every time.
        public float Jitter;
        // A paper grain of holes through the paint (`0..=1`: none to most of it), fixed on the
        // stage and scaled to the tip's size, as dry media on rough paper (ADR 0093).
        public float Texture;
        // Dabs thrown either side of the line, up to this many sizes away (`0..=2`), and varied in
        // size: spatter and stipple. A continuous stroke scatters as dabs a quarter size apart.
        public float Scatter;
        // What the pen's tilt shapes.
        public TiltResponse Tilt;

        // The values clamped to their ranges (not a number reads as none).
        public Shaping Sanitized()
        {
            Func<float, float, float> c = (v, hi) => Rs.IsFinite(v) ? Rs.Clamp(v, 0f, hi) : 0f;
            float spacing = c(Spacing, 10f);
            return new Shaping
            {
                TaperStart = c(TaperStart, 0.5f),
                TaperEnd = c(TaperEnd, 0.5f),
                Spacing = spacing > 0f ? Rs.Max(spacing, 0.05f) : 0f,
                Jitter = c(Jitter, 0.5f),
                Texture = c(Texture, 1f),
                Scatter = c(Scatter, 2f),
                Tilt = Tilt,
            };
        }

        // The dab spacing a stroke stamps at (scatter needs dabs).
        internal float DabSpacing() { return Spacing <= 0f && Scatter > 0f ? Brush.ScatterSpacing : Spacing; }

        // The tapers' factor at fraction `u` of the stroke's length.
        public float Taper(float u)
        {
            Func<float, float> ease = x0 =>
            {
                float x = Rs.Clamp(x0, 0f, 1f);
                return x * (2f - x);
            };
            float f = 1f;
            if (TaperStart > 1e-4f) f = Rs.Min(f, ease(u / TaperStart));
            if (TaperEnd > 1e-4f) f = Rs.Min(f, ease((1f - u) / TaperEnd));
            return Brush.TaperTip + (1f - Brush.TaperTip) * f;
        }

        public bool Equals(Shaping o)
        {
            return TaperStart.Equals(o.TaperStart) && TaperEnd.Equals(o.TaperEnd) && Spacing.Equals(o.Spacing) && Jitter.Equals(o.Jitter)
                && Texture.Equals(o.Texture) && Scatter.Equals(o.Scatter) && Tilt.Angle == o.Tilt.Angle && Tilt.Width == o.Tilt.Width;
        }
        public override bool Equals(object o) { return o is Shaping && Equals((Shaping)o); }
        public override int GetHashCode() { return TaperStart.GetHashCode() ^ Spacing.GetHashCode() ^ Jitter.GetHashCode(); }
        public override string ToString() { return "Shaping { " + TaperStart + ", " + TaperEnd + ", " + Spacing + ", " + Jitter + ", " + Texture + ", " + Scatter + " }"; }
    }

    // A point in grid space, in f64 (upstream's `P`, a tuple).
    internal struct P2
    {
        public double X, Y;
        public P2(double x, double y) { X = x; Y = y; }
    }

    // A centre-line point with its size factor and tip angle in grid space (upstream's `(P, f64, f64)`).
    internal struct GridPt
    {
        public P2 P;
        public double F, A;
        public GridPt(P2 p, double f, double a) { P = p; F = f; A = a; }
    }

    internal static class Brush
    {
        // Largest distance grid one stroke uses (cells; 16 MB of `f32`).
        internal const int MaxCells = 4000000;
        // Most samples one stroke may have.
        internal const int MaxSamples = 100000;
        // Most cells the stroke's pieces may visit between them while the distance field is sampled
        // (each piece visits the cells of its own bounds). A stroke that would visit more is sampled on
        // a coarser grid, so the time one stroke takes is bounded however long it is and however often
        // it crosses itself (#519): a fast scribble of 60 000 samples visited 190 million cells.
        internal const int MaxStampWork = 1 << 24;
        // The tip's size at zero pressure, as a fraction of its full size.
        internal const float MinPressureSize = 0.1f;

        // How much wider a flat pen paints than an upright one, as a part of the size.
        internal const float TiltWidth = 1f;
        // Below this lean the azimuth is too noisy to turn the tip by.
        const float MinLean = 0.02f;

        // Most dabs one stroke stamps (the spacing widens past it).
        internal const int MaxDabs = 20000;
        // Thinnest a taper makes the tip, as a part of its size.
        internal const float TaperTip = 0.05f;
        // Dab spacing of a scattered stroke that has none of its own, as a part of the size.
        internal const float ScatterSpacing = 0.25f;

        // The tip's angle (degrees) and size factor when the pen leans by `lean` (a vector toward the
        // azimuth, length 0..1), for a brush at `angle` (ADR 0093). Analytic: the angle is `angle +
        // azimuth`, and the size factor `1 + TILT_WIDTH x |lean|`.
        internal static void Tilted(float angle, Vec2 lean, TiltResponse response, out float turned, out float factor)
        {
            float l = lean.IsFinite() ? Rs.Min(lean.Length(), 1f) : 0f;
            turned = response.Angle && l >= MinLean ? angle + Rs.ToDegrees(Rs.Atan2(lean.Y, lean.X)) : angle;
            factor = response.Width ? 1f + TiltWidth * l : 1f;
        }

        // The tip's size factor at `pressure`: from `MIN_PRESSURE_SIZE` at none to 1 at full.
        internal static float SizeFactor(float pressure)
        {
            float p = Rs.IsFinite(pressure) ? Rs.Clamp(pressure, 0f, 1f) : 1f;
            return MinPressureSize + (1f - MinPressureSize) * p;
        }

        // A point of the centre line: where, the tip's size factor, and the pen's lean there (a vector
        // toward the azimuth, zero without tilt).
        internal struct CPt
        {
            public Vec2 At;
            public float F;
            public Vec2 Lean;
            public CPt(Vec2 at, float f, Vec2 lean) { At = at; F = f; Lean = lean; }
            public CPt Lerp(CPt o, float t) { return new CPt(At.Lerp(o.At, t), F + (o.F - F) * t, Lean.Lerp(o.Lean, t)); }
        }

        // The smoothed centre line: points with the tip's size factor at each. `smoothing` is the
        // curve fit's tolerance (stage units); `flatness` how closely the points follow the fitted
        // curves. One distinct sample gives one point (a dab).
        internal static List<KeyValuePair<Vec2, float>> Centreline(IList<Sample> samples, float smoothing, float flatness)
        {
            return CentrelineShaped(samples, smoothing, flatness, default(Shaping));
        }

        // The centre line with the shaping's tapers applied to the size factors (and the tilt's
        // widening, when the shaping says tilt shapes the width).
        internal static List<KeyValuePair<Vec2, float>> CentrelineShaped(IList<Sample> samples, float smoothing, float flatness, Shaping shaping)
        {
            return CentrePoints(samples, smoothing, flatness, shaping).Select(p => new KeyValuePair<Vec2, float>(p.At, p.F)).ToList();
        }

        internal static List<CPt> CentrePoints(IList<Sample> samples, float smoothing, float flatness, Shaping shaping0)
        {
            Shaping shaping = shaping0.Sanitized();
            int cap = Math.Min(samples.Count, MaxSamples);
            List<Vec2> pts = new List<Vec2>(cap);
            List<float> press = new List<float>(cap);
            List<Vec2> leans = new List<Vec2>(cap);
            Func<Sample, Vec2> leanOf = s => s.Tilt.HasValue ? s.Tilt.Value.Vector() : Vec2.Zero;
            for (int i = 0; i < cap; i++)
            {
                Sample s = samples[i];
                if (!s.At.IsFinite()) continue;
                if (pts.Count > 0 && pts[pts.Count - 1].Distance(s.At) <= 1e-4f)
                {
                    // A held pointer: keep the latest pressure and tilt.
                    press[press.Count - 1] = SizeFactor(s.Pressure);
                    leans[leans.Count - 1] = leanOf(s);
                    continue;
                }
                pts.Add(s.At);
                press.Add(SizeFactor(s.Pressure));
                leans.Add(leanOf(s));
            }
            // The tilt's widening multiplies the size factor (ADR 0093).
            Func<float, Vec2, float> widen = (f, lean) =>
            {
                float turned, factor;
                Tilted(0f, lean, new TiltResponse { Angle = false, Width = shaping.Tilt.Width }, out turned, out factor);
                return f * factor;
            };
            if (pts.Count == 0) return new List<CPt>();
            if (pts.Count == 1) return new List<CPt> { new CPt(pts[0], widen(press[0], leans[0]), leans[0]) };
            float tol = Rs.IsFinite(smoothing) && smoothing > 0.01f ? smoothing : 0.01f;
            float flat = Rs.IsFinite(flatness) && flatness > 1e-3f ? flatness : 0.05f;
            Path fitted = Geo.FitCurve(pts, tol, tol * 2f, false);
            List<Polyline> fl = fitted.Flatten(Affine.Identity, flat);
            List<Vec2> line = fl.Count > 0 ? fl[0].Points : new List<Vec2>(pts);
            // Pressure by fraction of length: the fit keeps the stroke's ends and its corners, so the
            // same fraction is about the same place.
            Func<List<Vec2>, List<float>> along = v =>
            {
                List<float> acc = new List<float>(v.Count);
                float d = 0f;
                Vec2 prev = v.Count > 0 ? v[0] : Vec2.Zero;
                foreach (Vec2 p in v)
                {
                    d += prev.Distance(p);
                    prev = p;
                    acc.Add(d);
                }
                float total = Rs.Max(d, 1e-9f);
                for (int i = 0; i < acc.Count; i++) acc[i] /= total;
                return acc;
            };
            // A taper needs points along the line to follow it (a straight drag flattens to two).
            if (shaping.TaperStart > 0f || shaping.TaperEnd > 0f) line = Subdivide(line, 96);
            List<float> src = along(pts), dst = along(line);
            int j = 0;
            List<CPt> output = new List<CPt>(line.Count);
            for (int k = 0; k < line.Count; k++)
            {
                float u = dst[k];
                while (j + 2 < src.Count && src[j + 1] < u) j++;
                float s0 = j < src.Count ? src[j] : 0f, s1 = j + 1 < src.Count ? src[j + 1] : 1f;
                float f0 = j < press.Count ? press[j] : 1f, f1 = j + 1 < press.Count ? press[j + 1] : j < press.Count ? press[j] : 1f;
                Vec2 l0 = j < leans.Count ? leans[j] : Vec2.Zero, l1 = j + 1 < leans.Count ? leans[j + 1] : j < leans.Count ? leans[j] : Vec2.Zero;
                float t = s1 - s0 > 1e-9f ? Rs.Clamp((u - s0) / (s1 - s0), 0f, 1f) : 0f;
                Vec2 lean = l0.Lerp(l1, t);
                output.Add(new CPt(line[k], widen((f0 + (f1 - f0) * t) * shaping.Taper(u), lean), lean));
            }
            return output;
        }

        // The polyline with no piece longer than a `n`th of its length (at most `n` points added).
        static List<Vec2> Subdivide(List<Vec2> line, int n)
        {
            float total = 0f;
            for (int i = 0; i + 1 < line.Count; i++) total += line[i].Distance(line[i + 1]);
            float piece = total / Math.Max(n, 1);
            if (!(Rs.IsFinite(piece) && piece > 1e-6f)) return new List<Vec2>(line);
            List<Vec2> output = new List<Vec2>(line.Count + n + 1);
            if (line.Count > 0) output.Add(line[0]);
            for (int w = 0; w + 1 < line.Count; w++)
            {
                Vec2 a = line[w], b = line[w + 1];
                int k = (int)Rs.Clamp(Rs.Ceil(a.Distance(b) / piece), 1f, n + 1f);
                for (int i = 1; i <= k; i++) output.Add(a.Lerp(b, i / (float)k));
            }
            return output;
        }

        // The Paint Brush's line (ADR 0068): the smoothed centre line as an open path, and the tip's
        // size factor along it as `(fraction of length, factor)` at `max` (2..) evenly spaced places.
        // An empty path when the samples don't make a line (one point, or none finite).
        internal static Path CentreStroke(IList<Sample> samples, Shaping shaping, float smoothing, float flatness, int max, out List<KeyValuePair<float, float>> profile)
        {
            List<KeyValuePair<Vec2, float>> line = CentrelineShaped(samples, smoothing, flatness, shaping);
            profile = new List<KeyValuePair<float, float>>();
            if (line.Count < 2) return new Path();
            List<Vec2> pts = line.Select(l => l.Key).ToList();
            float tol = Rs.IsFinite(smoothing) && smoothing > 0.01f ? Rs.Min(smoothing, Rs.Max(flatness, 0.05f) * 4f) : 0.05f;
            Path path = Geo.FitCurve(pts, tol, tol * 2f, false);
            List<float> along = new List<float>(line.Count);
            float d = 0f;
            for (int w = 0; w + 1 < line.Count; w++)
            {
                along.Add(d);
                d += line[w].Key.Distance(line[w + 1].Key);
            }
            along.Add(d);
            float total = Rs.Max(d, 1e-9f);
            int n = Math.Min(Math.Max(max, 2), 1000);
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float at = u * total;
                while (j + 2 < along.Count && along[j + 1] < at) j++;
                float a0 = j < along.Count ? along[j] : 0f, a1 = j + 1 < along.Count ? along[j + 1] : total;
                float f0 = j < line.Count ? line[j].Value : 1f, f1 = j + 1 < line.Count ? line[j + 1].Value : 1f;
                float t = a1 - a0 > 1e-9f ? Rs.Clamp((at - a0) / (a1 - a0), 0f, 1f) : 0f;
                profile.Add(new KeyValuePair<float, float>(u, f0 + (f1 - f0) * t));
            }
            return path;
        }

        // Dabs every `step` stage units along a centre line (the first point always), with the size
        // factor where each falls. At most [`MAX_DABS`]: a longer line spaces them wider.
        internal static List<KeyValuePair<Vec2, float>> Dabs(IList<KeyValuePair<Vec2, float>> line, float step)
        {
            List<CPt> pts = line.Select(l => new CPt(l.Key, l.Value, Vec2.Zero)).ToList();
            return DabPoints(pts, step).Select(p => new KeyValuePair<Vec2, float>(p.Key.At, p.Key.F)).ToList();
        }

        // [`dabs`] over centre-line points, each with the line's direction there.
        static List<KeyValuePair<CPt, Vec2>> DabPoints(List<CPt> line, float step)
        {
            float total = 0f;
            for (int i = 0; i + 1 < line.Count; i++) total += line[i].At.Distance(line[i + 1].At);
            Vec2 dir0 = new Vec2(1f, 0f);
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vec2 d = (line[i + 1].At - line[i].At).Normalized();
                if (d.IsFinite() && d.Length() > 0.5f) { dir0 = d; break; }
            }
            List<KeyValuePair<CPt, Vec2>> output = new List<KeyValuePair<CPt, Vec2>>();
            if (line.Count > 0) output.Add(new KeyValuePair<CPt, Vec2>(line[0], dir0));
            if (!(Rs.IsFinite(step) && step > 1e-3f)) return output;
            step = Rs.Max(step, total / MaxDabs);
            float next = step;
            float walked = 0f;
            for (int w = 0; w + 1 < line.Count; w++)
            {
                CPt a = line[w], b = line[w + 1];
                float l = a.At.Distance(b.At);
                Vec2 dir = l > 1e-9f ? (b.At - a.At) * (1f / l) : dir0;
                while (next <= walked + l && output.Count < MaxDabs)
                {
                    float t = l > 1e-9f ? (next - walked) / l : 0f;
                    output.Add(new KeyValuePair<CPt, Vec2>(a.Lerp(b, t), dir));
                    next += step;
                }
                walked += l;
            }
            return output;
        }

        // The filled outline of a brush stroke: closed loops (even-odd), or an empty path when there
        // is nothing to paint (no finite samples, a zero-size tip, or a stroke too large to resolve).
        // `smoothing` is the centre line's curve-fit tolerance and `tolerance` the outline's (both in
        // stage units).
        internal static Path Outline(IList<Sample> samples, Tip tip, float smoothing, float tolerance)
        {
            return OutlineShaped(samples, tip, default(Shaping), smoothing, tolerance);
        }

        // The outline with tapers, dabs, a ragged edge, texture, scatter or tilt (ADR 0068, 0093).
        internal static Path OutlineShaped(IList<Sample> samples, Tip tip, Shaping shaping0, float smoothing, float tolerance)
        {
            Shaping shaping = shaping0.Sanitized();
            float tol = Rs.IsFinite(tolerance) && tolerance > 1e-3f ? tolerance : 0.25f;
            List<CPt> line = CentrePoints(samples, smoothing, tol * 0.25f, shaping);
            float spacing = shaping.DabSpacing();
            bool dabbed = spacing > 0f && line.Count > 1;
            if (dabbed) line = Scattered(DabPoints(line, spacing * tip.Size), shaping.Scatter * tip.Size);
            if (line.Count == 0 || !(Rs.IsFinite(tip.Size) && tip.Size > 0f)) return new Path();
            // The tip's angle at each point: the brush's, turned by the pen's azimuth (ADR 0093).
            List<float> angles = line.Select(p =>
            {
                float a, f;
                Tilted(tip.Angle, p.Lean, new TiltResponse { Angle = shaping.Tilt.Angle, Width = false }, out a, out f);
                return a;
            }).ToList();
            bool turns = angles.Any(a => Math.Abs(a - tip.Angle) > 1e-3f);
            double round = Rs.IsFinite(tip.Roundness) ? (double)Rs.Clamp(tip.Roundness, 0.05f, 1f) : 1.0;
            float half = Rs.IsFinite(tip.Size) ? Rs.Max(tip.Size, 0f) * 0.5f : 0f;
            // The grid's space: the tip's own, or (when the tip turns) the stage in tip radii, where
            // each piece measures in its own tip space.
            Affine m = turns ? Affine.Scale(half, half) : tip.ToStage();
            Affine? inv0 = m.Inverse();
            if (!inv0.HasValue || !inv0.Value.IsFinite()) return new Path();
            Affine inv = inv0.Value;
            // Grid space, in f64, with each point's tip angle (radians).
            List<GridPt> q = new List<GridPt>(line.Count);
            for (int i = 0; i < line.Count; i++) q.Add(new GridPt(V64(inv.Apply(line[i].At)), line[i].F, Rs.ToRadians((double)angles[i])));
            P2 lo = new P2(double.PositiveInfinity, double.PositiveInfinity), hi = new P2(double.NegativeInfinity, double.NegativeInfinity);
            double fmin = 1.0;
            foreach (GridPt g in q)
            {
                lo = new P2(Rs.Min(lo.X, g.P.X - g.F), Rs.Min(lo.Y, g.P.Y - g.F));
                hi = new P2(Rs.Max(hi.X, g.P.X + g.F), Rs.Max(hi.Y, g.P.Y + g.F));
                fmin = Rs.Min(fmin, g.F);
            }
            if (!(Rs.IsFinite(lo.X) && Rs.IsFinite(lo.Y) && Rs.IsFinite(hi.X) && Rs.IsFinite(hi.Y))) return new Path();
            // Cells small enough to resolve the thinnest part and the tip's corners, unless the grid
            // budget says otherwise.
            double fine = tip.Shape == TipShape.Round ? 1.0 / 6.0 : 1.0 / 8.0;
            // A ragged edge needs cells finer than its grain, and the paper grain finer still.
            if (shaping.Jitter > 0f) fine = Rs.Min(fine, 1.0 / 14.0);
            if (shaping.Texture > 0f) fine = Rs.Min(fine, 1.0 / 18.0);
            // In stage space the tip's narrow side is `round` radii across.
            double narrow = turns ? round : 1.0;
            double c = CellSize(q, lo, hi, Rs.Min(fmin / 2.5, fine) * narrow, narrow, dabbed);
            P2 origin = new P2(lo.X - Margin * c, lo.Y - Margin * c);
            double wd = Math.Ceiling((hi.X - lo.X) / c + 2.0 * Margin) + 1.0;
            double hd = Math.Ceiling((hi.Y - lo.Y) / c + 2.0 * Margin) + 1.0;
            if (!Rs.IsFinite(wd * hd) || wd * hd > MaxCells * 1.05) return new Path();
            int w = (int)wd, h = (int)hd;
            float[] field = new float[w * h];
            for (int i = 0; i < field.Length; i++) field[i] = (float)Outside;
            // How deep the ragged edge wears in, in cells (the tip's radius is 1, its size 2); the
            // field inside reaches that much deeper, so the wear never opens holes in the middle.
            double wear = shaping.Jitter * 2.0 / c;
            double top = 1.0 + Margin + wear;
            // Nothing thinner than a cell, so no part slips between the samples.
            List<GridPt> pts = Thin(q, c * 0.5).Select(g => new GridPt(g.P, Rs.Max(g.F, c / narrow), g.A)).ToList();
            // A piece's frame when the tip turns: grid space to its tip space is a turn by -angle and
            // a stretch of the narrow side. A distance there times `round` is at most the distance in
            // the grid, with the same zero level.
            Action<P2, double, P2, double, bool, double, double> stamp = (a, ra, b, rb, turn, cs, sn) =>
            {
                double reach = Rs.Max(ra, rb) + (Margin - 1.0) * c;
                double x0 = Rs.Max(Math.Floor((Rs.Min(a.X, b.X) - reach - origin.X) / c), 0.0), x1 = Math.Ceiling((Rs.Max(a.X, b.X) + reach - origin.X) / c);
                double y0 = Rs.Max(Math.Floor((Rs.Min(a.Y, b.Y) - reach - origin.Y) / c), 0.0), y1 = Math.Ceiling((Rs.Max(a.Y, b.Y) + reach - origin.Y) / c);
                x1 = Rs.Min(x1, w - 1.0);
                y1 = Rs.Min(y1, h - 1.0);
                if (x1 < x0 || y1 < y0) return;
                Func<P2, P2> toTip = p => turn ? new P2(p.X * cs + p.Y * sn, (-p.X * sn + p.Y * cs) / round) : p;
                double scale = turn ? round : 1.0;
                P2 ta = toTip(a), tb = toTip(b);
                float full = (float)top;
                int xs = (int)x0, xe = (int)x1, ys = (int)y0, ye = (int)y1;
                for (int y = ys; y <= ye; y++)
                {
                    double py = origin.Y + (y + 0.5) * c;
                    int row = y * w;
                    for (int x = xs; x <= xe; x++)
                    {
                        // Deep inside paint already: nothing can raise it (a stroke that goes over
                        // itself again and again costs a comparison here, not a distance).
                        float cell = field[row + x];
                        if (cell >= full) continue;
                        double px = origin.X + (x + 0.5) * c;
                        P2 tx = toTip(new P2(px, py));
                        double d = (tip.Shape == TipShape.Round ? RoundDist(tx, ta, ra, tb, rb) : SquareDist(tx, ta, ra, tb, rb)) * scale;
                        float v = (float)Rs.Clamp(0.5 - d / c, Outside, top);
                        if (v > cell) field[row + x] = v;
                    }
                }
            };
            Action<P2, double, P2, double, double> stampAt = (a, ra, b, rb, ang) =>
            {
                if (turns) stamp(a, ra, b, rb, true, Math.Cos(ang), Math.Sin(ang));
                else stamp(a, ra, b, rb, false, 0.0, 0.0);
            };
            if (pts.Count == 1) stampAt(pts[0].P, pts[0].F, pts[0].P, pts[0].F, pts[0].A);
            else if (dabbed) foreach (GridPt g in pts) stampAt(g.P, g.F, g.P, g.F, g.A);
            else
            {
                for (int k = 0; k + 1 < pts.Count; k++)
                {
                    P2 a = pts[k].P, b = pts[k + 1].P;
                    double ra = pts[k].F, rb = pts[k + 1].F, aa = pts[k].A, ab = pts[k + 1].A;
                    // Long segments in short pieces, so each one's bounds stay small (the pieces'
                    // sweeps are the segment's); a turning tip turns at most 3 degrees a piece.
                    double n = Rs.Clamp(Math.Ceiling(Dist(a, b) / Rs.Max(Piece, 16.0 * c)), 1.0, 1e6);
                    double da = HalfTurn(ab - aa);
                    if (turns) n = Rs.Min(Rs.Max(n, Math.Ceiling(Math.Abs(da) / Rs.ToRadians(3.0))), 1e6);
                    int ni = (int)n;
                    for (int i = 0; i < ni; i++)
                    {
                        double t0 = i / (double)ni, t1 = (i + 1) / (double)ni;
                        double mid = aa + da * (t0 + t1) * 0.5;
                        stampAt(Lerp(a, b, t0), ra + (rb - ra) * t0, Lerp(a, b, t1), ra + (rb - ra) * t1, mid);
                    }
                }
            }
            if (wear > 0.0)
            {
                // Wear the edge by a fixed noise pattern in tip space (so the grain stays put however
                // the stroke runs): the field is a distance, so lowering it by `wear x n` moves the
                // edge in by that much.
                for (int i = 0; i < field.Length; i++)
                {
                    if (field[i] <= (float)Outside) continue;
                    double x = i % w, y = i / w;
                    field[i] -= (float)(wear * Grain(new P2(origin.X + (x + 0.5) * c, origin.Y + (y + 0.5) * c)));
                }
            }
            if (shaping.Texture > 0f)
            {
                // The paper grain: where a fixed noise on the stage (in tip radii, so it scales with
                // the brush) falls below the threshold, the paint has a hole. The noise's slope is about
                // one per grain, so `(n - tau) x grain` is roughly a distance, which is all the tracing's
                // interpolation needs.
                double tau = 0.2 + 0.4 * shaping.Texture;
                double unit = 1.0 / Rs.Max((double)half, 1e-9);
                double grainCells = Paper / c;
                for (int i = 0; i < field.Length; i++)
                {
                    if (field[i] <= 0f) continue;
                    double x = i % w, y = i / w;
                    Vec2 st = m.Apply(new Vec2((float)(origin.X + (x + 0.5) * c), (float)(origin.Y + (y + 0.5) * c)));
                    double n = PaperNoise(new P2(st.X * unit, st.Y * unit));
                    float hole = (float)((n - tau) * grainCells);
                    if (hole < field[i]) field[i] = hole;
                }
            }
            Func<Vec2, Vec2> toStage = p => m.Apply(new Vec2((float)(origin.X + p.X * c), (float)(origin.Y + p.Y * c)));
            // A corner is a turn of 60 degrees over the window either side. Round tips: two cells (their
            // tightest curve is 2.5 cells, too gentle to count). Square tips: four, so a corner the
            // tracing cut off still turns enough to stay sharp.
            float cellStage = (float)c * tip.Size * 0.5f;
            float cells = tip.Shape == TipShape.Round ? 2f : 4f;
            float window = Rs.Max(cells * cellStage, tol * 2f);
            Path output = new Path();
            foreach (List<Vec2> lp in Trace.Contours(field, w, h).Take(MaxLoops))
            {
                List<Vec2> stage = lp.Select(toStage).ToList();
                Path part = Geo.FitCurve(stage, tol, window, true);
                if (part.Cmds.Any(cmd => cmd.Kind == PathKind.CubicTo || cmd.Kind == PathKind.LineTo)) output.Cmds.AddRange(part.Cmds);
            }
            return output;
        }

        // The grid's cell size for the stroke through `q` (bounds `lo..hi`): `wanted`, or as much
        // larger as keeps the grid within [`MAX_CELLS`] and the sampling within [`MAX_STAMP_WORK`].
        internal static double CellSize(List<GridPt> q, P2 lo, P2 hi, double wanted, double narrow, bool dabbed)
        {
            double c = wanted;
            for (int k = 0; k < 4; k++)
            {
                double cells = ((hi.X - lo.X) / c + 2.0 * Margin + 2.0) * ((hi.Y - lo.Y) / c + 2.0 * Margin + 2.0);
                if (cells <= MaxCells) break;
                c *= Math.Sqrt(cells / MaxCells) * 1.01;
            }
            for (int k = 0; k < 6; k++)
            {
                double work = StampWork(Thin(q, c * 0.5), c, narrow, dabbed);
                if (work <= MaxStampWork) break;
                c *= Rs.Max(Math.Sqrt(work / MaxStampWork), 1.05);
            }
            return c;
        }

        // About how many cells of size `c` the pieces of the stroke through `q` visit between them:
        // each piece's own bounds, as the field is sampled (a long segment in pieces of [`PIECE`]).
        internal static double StampWork(List<GridPt> q, double c, double narrow, bool dabbed)
        {
            Func<double, double, double, double> cells = (lx, ly, r) =>
            {
                double reach = 2.0 * (Rs.Max(r, c / narrow) + (Margin - 1.0) * c);
                return ((lx + reach) / c + 1.0) * ((ly + reach) / c + 1.0);
            };
            double sum = 0.0;
            if (dabbed || q.Count < 2)
            {
                foreach (GridPt g in q) sum += cells(0.0, 0.0, g.F);
                return sum;
            }
            for (int k = 0; k + 1 < q.Count; k++)
            {
                P2 a = q[k].P, b = q[k + 1].P;
                double n = Rs.Clamp(Math.Ceiling(Dist(a, b) / Rs.Max(Piece, 16.0 * c)), 1.0, 1e6);
                sum += n * cells(Math.Abs(a.X - b.X) / n, Math.Abs(a.Y - b.Y) / n, Rs.Max(q[k].F, q[k + 1].F));
            }
            return sum;
        }

        // Most loops one outline keeps (a fine paper grain on a long stroke opens many holes).
        internal const int MaxLoops = 20000;
        // The paper grain's size, in tip radii.
        const double Paper = 0.35;

        // An angle difference (radians) as the shortest turn of a tip that looks the same turned
        // half way round: in `-pi/2..=pi/2`.
        static double HalfTurn(double d0)
        {
            double pi = Math.PI;
            double r = d0 % pi;
            double d = r < 0.0 ? r + pi : r;
            return d > pi * 0.5 ? d - pi : d;
        }

        // Dabs thrown up to `reach` either side of the line, and varied from 60 to 100 % in size, by
        // a fixed hash of each dab's number (so the same stroke scatters the same way).
        static List<CPt> Scattered(List<KeyValuePair<CPt, Vec2>> dabs, float reach)
        {
            if (!(Rs.IsFinite(reach) && reach > 0f)) return dabs.Select(d => d.Key).ToList();
            List<CPt> output = new List<CPt>(dabs.Count);
            for (int i = 0; i < dabs.Count; i++)
            {
                CPt p = dabs[i].Key;
                Vec2 dir = dabs[i].Value;
                double u = UnitHash((ulong)i, 1), v = UnitHash((ulong)i, 2);
                Vec2 side = new Vec2(-dir.Y, dir.X) * (((float)u * 2f - 1f) * reach);
                output.Add(new CPt(p.At + side, p.F * (0.6f + 0.4f * (float)v), p.Lean));
            }
            return output;
        }

        // A number in `0..1` from `(i, k)`, the same on every platform (SplitMix64's finaliser).
        static double UnitHash(ulong i, ulong k)
        {
            unchecked
            {
                ulong z = (i * 0x9E3779B97F4A7C15UL) ^ (k * 0xD1B54A32D192ED03UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) / (double)(1UL << 53);
            }
        }

        // The paper grain: value noise in `0..1`, two octaves ([`PAPER`] and 0.4 of it), on lattice
        // rows of its own (apart from the ragged edge's).
        static double PaperNoise(P2 p) { return GrainOctaves(p, Paper, Paper * 0.4, 7); }

        // Cells of free margin round the sweep (the field is sampled this far out).
        const double Margin = 3.0;
        // The field value of a cell no segment reaches (more than `MARGIN` cells outside).
        const double Outside = 0.5 - Margin;
        // Longest segment piece, in tip radii.
        const double Piece = 4.0;

        static P2 V64(Vec2 p) { return new P2(p.X, p.Y); }

        internal static double Dist(P2 a, P2 b)
        {
            // Not `hypot`: nothing here is near overflow, and this runs for every cell a piece visits.
            double x = a.X - b.X, y = a.Y - b.Y;
            return Math.Sqrt(x * x + y * y);
        }

        internal static P2 Lerp(P2 a, P2 b, double t) { return new P2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

        // Smooth value noise in `0..1` from a fixed integer hash: two octaves, 0.5 and 0.2 tip units
        // across. The same point always gives the same value, on every platform.
        static double Grain(P2 p) { return GrainOctaves(p, 0.5, 0.2, 0); }

        static double LatticeHash(long x, long y)
        {
            unchecked
            {
                // SplitMix64's finaliser over the lattice point.
                ulong z = ((ulong)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)y * 0xC2B2AE3D27D4EB4FUL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) / (double)(1UL << 53);
            }
        }

        static double Octave(P2 p, double size, long layer)
        {
            unchecked
            {
                double u = p.X / size, v = p.Y / size;
                double x0 = Math.Floor(u), y0 = Math.Floor(v);
                Func<double, double> s = t => t * t * (3.0 - 2.0 * t);
                double sx = s(u - x0), sy = s(v - y0);
                long xi = Rs.ToLong(Rs.Clamp(x0, -1e15, 1e15)), yi = Rs.ToLong(Rs.Clamp(y0, -1e15, 1e15)) + (layer << 52);
                double topv = LatticeHash(xi, yi) + (LatticeHash(xi + 1, yi) - LatticeHash(xi, yi)) * sx;
                double bottom = LatticeHash(xi, yi + 1) + (LatticeHash(xi + 1, yi + 1) - LatticeHash(xi, yi + 1)) * sx;
                return topv + (bottom - topv) * sy;
            }
        }

        // Two octaves of value noise (`big` and `small` across, the big one weighted twice) on lattice
        // rows from `layer`: each octave reads rows of its own (`layer` shifts them far apart), so the
        // octaves are independent.
        static double GrainOctaves(P2 p, double big, double small, long layer)
        {
            return (Octave(p, big, layer) * 2.0 + Octave(p, small, layer + 1)) / 3.0;
        }

        // Drops points closer than `gap` to the last kept one (the last point always stays).
        internal static List<GridPt> Thin(List<GridPt> q, double gap)
        {
            List<GridPt> output = new List<GridPt>(q.Count);
            for (int i = 0; i < q.Count; i++)
            {
                bool last = i + 1 == q.Count;
                if (output.Count > 0 && Dist(output[output.Count - 1].P, q[i].P) < gap)
                {
                    if (last) output[output.Count - 1] = q[i];
                }
                else output.Add(q[i]);
            }
            return output;
        }

        // Signed distance from `x` to the round sweep from disc (`a`, `ra`) to disc (`b`, `rb`):
        // the minimum over `t` of `|x - c(t)| - r(t)`, convex in `t`, so its stationary point (clamped
        // to the segment) is the minimum.
        internal static double RoundDist(P2 x, P2 a, double ra, P2 b, double rb)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double l = Math.Sqrt(dx * dx + dy * dy);
            double dr = rb - ra;
            // One disc holds the other: the minimum is at an end.
            if (l < 1e-12 || Math.Abs(dr) >= l) return Rs.Min(Dist(x, a) - ra, Dist(x, b) - rb);
            double ux = x.X - a.X, uy = x.Y - a.Y;
            double along = (ux * dx + uy * dy) / l;
            double off = Math.Abs(ux * dy - uy * dx) / l;
            double k = dr / l;
            // h'(t) = 0 where (tL - along) / |..| = k.
            double z = k * off / Math.Sqrt(1.0 - k * k);
            double t = Rs.Clamp((along + z) / l, 0.0, 1.0);
            P2 c = Lerp(a, b, t);
            return Dist(x, c) - (ra + dr * t);
        }

        // The same for a square tip (axis-aligned in tip space, so the L-infinity norm): the maximum of four
        // lines in `t`, so the minimum is at an end or where two of them cross.
        internal static double SquareDist(P2 x, P2 a, double ra, P2 b, double rb)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double ux = x.X - a.X, uy = x.Y - a.Y;
            double dr = rb - ra;
            // l_k(t) = slope * t + icept, for +-(t*d - u) on each axis, minus the radius.
            double[] sl = { dx - dr, -dx - dr, dy - dr, -dy - dr };
            double[] ic = { -ux - ra, ux - ra, -uy - ra, uy - ra };
            Func<double, double> h = t =>
            {
                double m = double.NegativeInfinity;
                for (int i = 0; i < 4; i++) m = Rs.Max(m, sl[i] * t + ic[i]);
                return m;
            };
            double best = Rs.Min(h(0.0), h(1.0));
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    if (Math.Abs(sl[i] - sl[j]) > 1e-12)
                    {
                        double t = (ic[j] - ic[i]) / (sl[i] - sl[j]);
                        if (t >= 0.0 && t <= 1.0) best = Rs.Min(best, h(t));
                    }
            return best;
        }
    }
}
