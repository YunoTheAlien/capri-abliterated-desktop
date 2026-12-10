// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/pressure.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Geom
{
    // Pressure curves (ADR 0068): how pen pressure maps to the brush's size (and, optionally, the
    // paint's opacity).
    //
    // A curve is a few points `(input, output)` in `0..=1`, sorted by input, with one at input 0
    // and one at input 1. Between them it follows a monotone cubic (Fritsch-Carlson): smooth,
    // through every point, never overshooting a neighbour, so the output stays in `0..=1` and a
    // rising curve never dips. Upstream it is `Copy` (a fixed array); here it is an immutable class,
    // so tool options holding it stay cheap all the same.
    //
    // A pressure curve. Build one with [`PressureCurve::new`] (sanitizing) or a preset. Upstream it is
    // written to a file as its list of points (`[[x, y], ...]`): [`Points`] and [`New`] are that.
    internal sealed class PressureCurve : IEquatable<PressureCurve>
    {
        // Most points one curve keeps.
        internal const int MaxCurvePoints = 8;
        // Points closer than this in input are one point (the last given wins).
        const float Merge = 0.02f;

        readonly float[][] pts;

        PressureCurve(List<float[]> points)
        {
            pts = points.Select(p => new[] { p[0], p[1] }).ToArray();
        }

        // The built-in curves: `(key, label)`.
        internal static readonly KeyValuePair<string, string>[] CurvePresets =
        {
            new KeyValuePair<string, string>("linear", "Linear"),
            new KeyValuePair<string, string>("soft", "Soft"),
            new KeyValuePair<string, string>("firm", "Firm"),
        };

        // Output equals input.
        internal static readonly PressureCurve Linear = new PressureCurve(new List<float[]> { new[] { 0f, 0f }, new[] { 1f, 1f } });
        // A light touch already paints wide (for a stiff pen or a light hand).
        internal static readonly PressureCurve Soft = new PressureCurve(new List<float[]> { new[] { 0f, 0f }, new[] { 0.3f, 0.6f }, new[] { 1f, 1f } });
        // It takes a firm press to paint wide (for a soft pen or a heavy hand).
        internal static readonly PressureCurve Firm = new PressureCurve(new List<float[]> { new[] { 0f, 0f }, new[] { 0.6f, 0.3f }, new[] { 1f, 1f } });

        internal static PressureCurve Default { get { return Linear; } }

        // Rust's `total_cmp` for the finite values here: -0 before +0.
        static int TotalCmp(float a, float b)
        {
            if (a < b) return -1;
            if (a > b) return 1;
            bool na = Rs.IsSignNegative(a), nb = Rs.IsSignNegative(b);
            return na == nb ? 0 : na ? -1 : 1;
        }

        // A curve from untrusted points: non-finite ones dropped, clamped to `0..=1`, sorted,
        // merged when closer than 0.02 in input, at most [`MAX_CURVE_POINTS`], and given ends at
        // input 0 and 1 (holding the nearest point's output). No points: linear.
        internal static PressureCurve New(IEnumerable<float[]> points)
        {
            List<float[]> v = points.Take(MaxCurvePoints * 8).Where(p => Rs.IsFinite(p[0]) && Rs.IsFinite(p[1])).Select(p => new[] { Rs.Clamp(p[0], 0f, 1f), Rs.Clamp(p[1], 0f, 1f) }).ToList();
            if (v.Count == 0) return Linear;
            // A stable sort, as Rust's `sort_by`.
            v = v.Select((p, i) => new KeyValuePair<int, float[]>(i, p)).OrderBy(kv => kv.Value, Comparer<float[]>.Create((a, b) => TotalCmp(a[0], b[0]))).ThenBy(kv => kv.Key).Select(kv => kv.Value).ToList();
            List<float[]> output = new List<float[]>(v.Count + 2);
            foreach (float[] p in v)
            {
                if (output.Count > 0 && p[0] - output[output.Count - 1][0] < Merge) output[output.Count - 1][1] = p[1];
                else output.Add(p);
            }
            // Ends at 0 and 1: snap a point that is nearly there, else add one.
            float[] first = output[0];
            if (first[0] < Merge) first[0] = 0f;
            else output.Insert(0, new[] { 0f, first[1] });
            float[] last = output[output.Count - 1];
            if (last[0] > 1f - Merge) last[0] = 1f;
            else output.Add(new[] { 1f, last[1] });
            // Keep the ends and the first interior points that fit.
            if (output.Count > MaxCurvePoints)
            {
                float[] end = output[output.Count - 1];
                output.RemoveRange(MaxCurvePoints - 1, output.Count - (MaxCurvePoints - 1));
                output.Add(end);
            }
            return new PressureCurve(output);
        }

        // A built-in curve by key (`linear`, `soft`, `firm`).
        internal static PressureCurve Preset(string key)
        {
            switch (key)
            {
                case "linear": return Linear;
                case "soft": return Soft;
                case "firm": return Firm;
            }
            return null;
        }

        // The built-in curve this is, if any.
        internal string PresetKey()
        {
            foreach (KeyValuePair<string, string> kv in CurvePresets)
            {
                PressureCurve c = Preset(kv.Key);
                if (c != null && c.Equals(this)) return kv.Key;
            }
            return null;
        }

        // The points, each `[input, output]` (copies).
        internal float[][] Points() { return pts.Select(p => new[] { p[0], p[1] }).ToArray(); }

        internal int Count { get { return pts.Length; } }

        // The same curve with point `i` moved to `to` (the end points move only up and down) or,
        // with `i` past the end, a point added at `to`.
        internal PressureCurve WithPoint(int i, float[] to)
        {
            List<float[]> v = Points().ToList();
            int last = Math.Max(v.Count - 1, 0);
            if (i >= 0 && i < v.Count)
            {
                if (i == 0 || i == last) v[i][1] = to[1];
                // An interior point stays between its neighbours.
                else v[i] = new[] { to[0], to[1] };
            }
            else v.Add(new[] { to[0], to[1] });
            return New(v);
        }

        // Without interior point `i` (the ends stay).
        internal PressureCurve WithoutPoint(int i)
        {
            int n = pts.Length;
            List<float[]> v = new List<float[]>();
            for (int j = 0; j < n; j++) if (j != i || j == 0 || j + 1 == n) v.Add(new[] { pts[j][0], pts[j][1] });
            return New(v);
        }

        // The output at `pressure` (clamped to `0..=1`; not a number reads as full pressure).
        internal float Map(float pressure)
        {
            float x = Rs.IsFinite(pressure) ? Rs.Clamp(pressure, 0f, 1f) : 1f;
            float[][] p = pts;
            int n = p.Length;
            if (n == 0) return x;
            float[] first = p[0], lastP = p[n - 1];
            if (n == 1 || x <= first[0]) return first[1];
            if (x >= lastP[0]) return lastP[1];
            // Secant slopes, then Fritsch-Carlson tangents.
            Func<int, float> sec = i =>
            {
                if (i >= 0 && i + 1 < n && p[i + 1][0] - p[i][0] > 1e-9f) return (p[i + 1][1] - p[i][1]) / (p[i + 1][0] - p[i][0]);
                return 0f;
            };
            Func<int, float> tangent = i =>
            {
                if (i == 0) return sec(0);
                if (i + 1 >= n) return sec(Math.Max(n - 2, 0));
                float d0 = sec(i - 1), d1 = sec(i);
                if (d0 * d1 <= 0f) return 0f;
                // The weighted harmonic mean of the secants (Fritsch-Butland): monotone as it is.
                Func<int, float> hw = j => j >= 0 && j + 1 < n ? Rs.Max(p[j + 1][0] - p[j][0], 1e-6f) : 1e-6f;
                float h0 = hw(i - 1), h1 = hw(i);
                return 3f * (h0 + h1) / ((2f * h1 + h0) / d0 + (h1 + 2f * h0) / d1);
            };
            int k = 0;
            for (int w = 0; w + 1 < n; w++) if (x >= p[w][0] && x <= p[w + 1][0]) { k = w; break; }
            if (k + 1 >= n) return x;
            float[] a = p[k], b = p[k + 1];
            float h = b[0] - a[0];
            if (h <= 1e-9f) return b[1];
            float d = sec(k);
            float m0 = tangent(k), m1 = tangent(k + 1);
            // Keep the piece monotone where the data is (Fritsch-Carlson's limit).
            if (d == 0f)
            {
                m0 = 0f;
                m1 = 0f;
            }
            else
            {
                float al = m0 / d, be = m1 / d;
                float s = al * al + be * be;
                if (s > 9f)
                {
                    float tt = 3f / Rs.Sqrt(s);
                    m0 = tt * al * d;
                    m1 = tt * be * d;
                }
                if (al < 0f) m0 = 0f;
                if (be < 0f) m1 = 0f;
            }
            float t = (x - a[0]) / h;
            float t2 = t * t, t3 = t * t * t;
            float y = (2f * t3 - 3f * t2 + 1f) * a[1] + (t3 - 2f * t2 + t) * h * m0 + (-2f * t3 + 3f * t2) * b[1] + (t3 - t2) * h * m1;
            return Rs.Clamp(y, 0f, 1f);
        }

        public bool Equals(PressureCurve o)
        {
            if (ReferenceEquals(o, null) || o.pts.Length != pts.Length) return false;
            for (int i = 0; i < pts.Length; i++) if (pts[i][0] != o.pts[i][0] || pts[i][1] != o.pts[i][1]) return false;
            return true;
        }
        public override bool Equals(object o) { return Equals(o as PressureCurve); }
        public override int GetHashCode()
        {
            int hc = pts.Length;
            foreach (float[] q in pts) hc = hc * 31 + q[0].GetHashCode() * 17 + q[1].GetHashCode();
            return hc;
        }
        public override string ToString() { return "[" + string.Join(", ", pts.Select(q => "[" + Rs.Display(q[0]) + ", " + Rs.Display(q[1]) + "]")) + "]"; }
    }
}
