using System;

namespace CapriDesktop.AniCraft.Geom
{
    // Rust's f32 behaviour where C# differs, for the AniCraft port (ours, not upstream): min and max that pass over a
    // NaN, round half away from zero, signum of a signed zero, rem_euclid, and single-precision maths through double.
    internal static class Rs
    {
        internal const float Pi = 3.14159265358979323846f;
        internal const float Tau = 6.28318530717958647692f;
        internal const float Sqrt2 = 1.41421356237309504880f;
        internal const float FracOneSqrt2 = 0.707106781186547524401f;
        internal const float Epsilon = 1.1920929e-7f;
        internal const float MinPositive = 1.17549435e-38f;

        internal static bool IsFinite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }
        internal static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
        internal static bool IsNormal(float v) { return IsFinite(v) && v != 0 && Math.Abs(v) >= MinPositive; }
        internal static bool IsSignNegative(float v) { return v < 0 || (v == 0 && 1 / v < 0); }

        internal static float Min(float a, float b) { if (float.IsNaN(a)) return b; if (float.IsNaN(b)) return a; return a < b ? a : b; }
        internal static float Max(float a, float b) { if (float.IsNaN(a)) return b; if (float.IsNaN(b)) return a; return a > b ? a : b; }
        internal static double Min(double a, double b) { if (double.IsNaN(a)) return b; if (double.IsNaN(b)) return a; return a < b ? a : b; }
        internal static double Max(double a, double b) { if (double.IsNaN(a)) return b; if (double.IsNaN(b)) return a; return a > b ? a : b; }

        // Rust's clamp: NaN stays NaN.
        internal static float Clamp(float v, float lo, float hi) { if (v < lo) v = lo; if (v > hi) v = hi; return v; }
        internal static double Clamp(double v, double lo, double hi) { if (v < lo) v = lo; if (v > hi) v = hi; return v; }

        internal static float Abs(float v) { return Math.Abs(v); }
        internal static float Sqrt(float v) { return (float)Math.Sqrt(v); }
        internal static float Hypot(float x, float y) { return (float)Math.Sqrt((double)x * x + (double)y * y); }
        internal static float Sin(float v) { return (float)Math.Sin(v); }
        internal static float Cos(float v) { return (float)Math.Cos(v); }
        internal static float Tan(float v) { return (float)Math.Tan(v); }
        internal static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        internal static float Acos(float v) { return (float)Math.Acos(v); }
        internal static float Asin(float v) { return (float)Math.Asin(v); }
        internal static float Atan(float v) { return (float)Math.Atan(v); }
        internal static float Powf(float b, float e) { return (float)Math.Pow(b, e); }
        internal static float Powi(float b, int e) { return (float)Math.Pow(b, e); }
        internal static float Exp(float v) { return (float)Math.Exp(v); }
        internal static float Ln(float v) { return (float)Math.Log(v); }
        internal static float Log2(float v) { return (float)(Math.Log(v) / Math.Log(2)); }
        internal static float Cbrt(float v) { return v < 0 ? -(float)Math.Pow(-v, 1.0 / 3) : (float)Math.Pow(v, 1.0 / 3); }
        internal static float Floor(float v) { return (float)Math.Floor(v); }
        internal static float Ceil(float v) { return (float)Math.Ceiling(v); }
        internal static float Trunc(float v) { return (float)Math.Truncate(v); }
        internal static float Round(float v) { return (float)Math.Round((double)v, MidpointRounding.AwayFromZero); }
        internal static double Round(double v) { return Math.Round(v, MidpointRounding.AwayFromZero); }
        internal static float Fract(float v) { return v - Trunc(v); }
        internal static float Signum(float v) { return float.IsNaN(v) ? float.NaN : IsSignNegative(v) ? -1f : 1f; }
        internal static float CopySign(float mag, float sign) { float a = Math.Abs(mag); return IsSignNegative(sign) ? -a : a; }
        internal static float RemEuclid(float a, float b) { float r = a % b; return r < 0 ? r + Math.Abs(b) : r; }
        internal static float MulAdd(float a, float b, float c) { return (float)((double)a * b + c); }
        internal static float ToRadians(float deg) { return deg * (Pi / 180f); }
        internal static double ToRadians(double deg) { return deg * (Math.PI / 180.0); }
        // f64 hypot, scaled so huge or tiny parts neither overflow nor vanish.
        internal static double Hypot(double x, double y)
        {
            x = Math.Abs(x); y = Math.Abs(y);
            if (double.IsInfinity(x) || double.IsInfinity(y)) return double.PositiveInfinity;
            if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
            double big = Math.Max(x, y), small = Math.Min(x, y);
            if (big == 0) return 0;
            if (big < 1e150 && big > 1e-150) return Math.Sqrt(x * x + y * y);
            double r = small / big;
            return big * Math.Sqrt(1 + r * r);
        }
        internal static float ToDegrees(float rad) { return rad * (180f / Pi); }

        // Rust's `{}` for an f32: the shortest digits that read back to the same number, written out in full with no
        // exponent ("0.0000001", "300000", "-0"), so files come out byte for byte as AniCraft writes them.
        internal static string Display(float v)
        {
            if (float.IsNaN(v)) return "NaN";
            if (float.IsInfinity(v)) return v > 0 ? "inf" : "-inf";
            string sign = IsSignNegative(v) ? "-" : "";
            float a = Math.Abs(v);
            if (a == 0f) return sign + "0";
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            string e = null;
            for (int p = 1; p <= 9; p++)
            {
                e = a.ToString("E" + (p - 1), inv);
                float back;
                if (TryParseF32(e, out back) && back == a) break;
            }
            return sign + Plain(e);
        }

        // The same for an f64 (17 digits at most).
        internal static string Display(double v)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsInfinity(v)) return v > 0 ? "inf" : "-inf";
            string sign = v < 0 || (v == 0 && 1 / v < 0) ? "-" : "";
            double a = Math.Abs(v);
            if (a == 0) return sign + "0";
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            string e = null;
            for (int p = 1; p <= 17; p++)
            {
                e = a.ToString("E" + (p - 1), inv);
                double back;
                if (double.TryParse(e, System.Globalization.NumberStyles.Float, inv, out back) && back == a) break;
            }
            return sign + Plain(e);
        }

        // "d.dddE+xxx" to plain decimal digits with no trailing zeros after the point.
        private static string Plain(string e)
        {
            int at = e.IndexOf('E');
            string digits = e.Substring(0, at).Replace(".", "").TrimEnd('0');
            if (digits.Length == 0) digits = "0";
            int exp = int.Parse(e.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture);
            if (exp < 0) return "0." + new string('0', -exp - 1) + digits;
            if (digits.Length <= exp + 1) return digits + new string('0', exp + 1 - digits.Length);
            return digits.Substring(0, exp + 1) + "." + digits.Substring(exp + 1);
        }

        // Rust's `str::parse::<f32>` for the characters a number token can hold: decimal digits, one point, an exponent;
        // past the f32 range it reads as infinity rather than failing.
        internal static bool TryParseF32(string s, out float v)
        {
            v = 0f;
            double d;
            if (s.Length == 0 || char.IsWhiteSpace(s[0]) || char.IsWhiteSpace(s[s.Length - 1])) return false;
            if (!double.TryParse(s, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint | System.Globalization.NumberStyles.AllowExponent, System.Globalization.CultureInfo.InvariantCulture, out d))
            {
                // A double overflows past 1.8e308; check the shape and read it as an infinity of its sign.
                if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^[+-]?([0-9]+[.]?[0-9]*|[.][0-9]+)([eE][+-]?[0-9]+)?$")) return false;
                int at = s.IndexOfAny(new[] { 'e', 'E' });
                if (at >= 0 && s[at + 1] == '-') { v = s[0] == '-' ? -0f : 0f; return true; }
                v = s[0] == '-' ? float.NegativeInfinity : float.PositiveInfinity;
                return true;
            }
            v = (float)d;
            return true;
        }

        // Rust's `as` from a float to an integer: saturating, NaN to zero.
        internal static int ToInt(float v) { if (float.IsNaN(v)) return 0; if (v >= 2147483647f) return int.MaxValue; if (v <= -2147483648f) return int.MinValue; return (int)v; }
        internal static int ToInt(double v) { if (double.IsNaN(v)) return 0; if (v >= 2147483647.0) return int.MaxValue; if (v <= -2147483648.0) return int.MinValue; return (int)v; }
        internal static long ToLong(double v) { if (double.IsNaN(v)) return 0; if (v >= 9.2233720368547758e18) return long.MaxValue; if (v <= -9.2233720368547758e18) return long.MinValue; return (long)v; }
        internal static uint ToUInt(float v) { if (float.IsNaN(v) || v <= 0) return 0; if (v >= 4294967295f) return uint.MaxValue; return (uint)v; }
        internal static int ToUsize(float v) { if (float.IsNaN(v) || v <= 0) return 0; if (v >= 2147483647f) return int.MaxValue; return (int)v; }
        internal static int ToUsize(double v) { if (double.IsNaN(v) || v <= 0) return 0; if (v >= 2147483647.0) return int.MaxValue; return (int)v; }
    }
}
