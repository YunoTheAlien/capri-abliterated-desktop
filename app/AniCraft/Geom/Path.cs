// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/path.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Text;

namespace CapriDesktop.AniCraft.Geom
{
    // Bezier paths, adaptive flattening (Wang's formula) and winding-number hit testing.

    // Fill rule for closed regions.
    internal enum FillRule { NonZero, EvenOdd }

    internal enum PathKind { MoveTo, LineTo, QuadTo, CubicTo, Close }

    // One path command. Coordinates are in the element's local space. MoveTo and LineTo use P; QuadTo uses A then P;
    // CubicTo uses A, B then P; Close none.
    internal struct PathCmd : IEquatable<PathCmd>
    {
        public PathKind Kind;
        public Vec2 A, B, P;

        public static PathCmd MoveTo(Vec2 p) { return new PathCmd { Kind = PathKind.MoveTo, P = p }; }
        public static PathCmd LineTo(Vec2 p) { return new PathCmd { Kind = PathKind.LineTo, P = p }; }
        public static PathCmd QuadTo(Vec2 c, Vec2 p) { return new PathCmd { Kind = PathKind.QuadTo, A = c, P = p }; }
        public static PathCmd CubicTo(Vec2 c1, Vec2 c2, Vec2 p) { return new PathCmd { Kind = PathKind.CubicTo, A = c1, B = c2, P = p }; }
        public static readonly PathCmd Close = new PathCmd { Kind = PathKind.Close };

        public static bool operator ==(PathCmd x, PathCmd y) { return x.Kind == y.Kind && x.A == y.A && x.B == y.B && x.P == y.P; }
        public static bool operator !=(PathCmd x, PathCmd y) { return !(x == y); }
        public bool Equals(PathCmd o) { return this == o; }
        public override bool Equals(object o) { return o is PathCmd && this == (PathCmd)o; }
        public override int GetHashCode() { return (int)Kind * 31 + P.GetHashCode(); }
        public override string ToString()
        {
            switch (Kind)
            {
                case PathKind.MoveTo: return "MoveTo(" + P + ")";
                case PathKind.LineTo: return "LineTo(" + P + ")";
                case PathKind.QuadTo: return "QuadTo(" + A + ", " + P + ")";
                case PathKind.CubicTo: return "CubicTo(" + A + ", " + B + ", " + P + ")";
            }
            return "Close";
        }
    }

    // A flattened subpath.
    internal sealed class Polyline
    {
        public List<Vec2> Points = new List<Vec2>();
        public bool Closed;
    }

    // A sequence of subpaths.
    //
    // Serialized as compact SVG path data (`"M0 0L10 0Q5 5 0 10Z"`, absolute commands only), which
    // is about four times smaller than a tagged JSON list and readable by people and tools. The
    // legacy `{"cmds": [...]}` form is still accepted when reading.
    internal sealed partial class Path : IEquatable<Path>
    {
        public List<PathCmd> Cmds = new List<PathCmd>();

        // Largest path accepted from a file.
        public const int MaxPathCmds = 4000000;
        // Hard cap on segments per curve, so a hostile curve cannot allocate unboundedly.
        internal const int MaxSegmentsPerCurve = 1024;
        // Bezier circle constant.
        const float Kappa = 0.5522848f;
        // Most corners a PolyStar has on each side of its outline (sides or points).
        public const uint PolystarMaxSides = 256;

        public Path() { }
        public Path(List<PathCmd> cmds) { Cmds = cmds; }
        // Rust's `clone`: a path of its own.
        public Path Clone() { return new Path(new List<PathCmd>(Cmds)); }

        // SVG path data with shortest round-trip number formatting.
        public string ToSvg()
        {
            StringBuilder s = new StringBuilder(Cmds.Count * 16);
            foreach (PathCmd c in Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo: s.Append('M'); Pt(s, c.P); break;
                    case PathKind.LineTo: s.Append('L'); Pt(s, c.P); break;
                    case PathKind.QuadTo: s.Append('Q'); Pt(s, c.A); s.Append(' '); Pt(s, c.P); break;
                    case PathKind.CubicTo: s.Append('C'); Pt(s, c.A); s.Append(' '); Pt(s, c.B); s.Append(' '); Pt(s, c.P); break;
                    default: s.Append('Z'); break;
                }
            }
            return s.ToString();
        }

        static void Pt(StringBuilder s, Vec2 p)
        {
            // Non-finite values would be rejected by `from_svg`; write 0 so a save always reloads.
            s.Append(Rs.Display(Rs.IsFinite(p.X) ? p.X : 0f)).Append(' ').Append(Rs.Display(Rs.IsFinite(p.Y) ? p.Y : 0f));
        }

        static int Need(char c) { return c == 'M' || c == 'L' ? 2 : c == 'Q' ? 4 : c == 'C' ? 6 : 0; }

        // Returns an error, or null when it went well.
        static string Flush(char cur, List<float> nums, List<PathCmd> cmds, bool emitted)
        {
            if (cur == '\0') return nums.Count == 0 ? null : "number before the first command";
            int need = Need(cur);
            if (cur == 'Z')
            {
                if (nums.Count != 0) return "Z takes no numbers";
                cmds.Add(PathCmd.Close);
                return null;
            }
            // A streamed batch already supplied this command's operands.
            if (nums.Count == 0 && emitted) return null;
            if (nums.Count == 0 || nums.Count % need != 0) return cur + " needs a multiple of " + need + " numbers, got " + nums.Count;
            for (int index = 0; index * need < nums.Count; index++)
            {
                int g = index * need;
                Vec2 v0 = new Vec2(nums[g], nums[g + 1]);
                if (cur == 'M' && !emitted && index == 0) cmds.Add(PathCmd.MoveTo(v0));
                else if (cur == 'M' || cur == 'L') cmds.Add(PathCmd.LineTo(v0));
                else if (cur == 'Q') cmds.Add(PathCmd.QuadTo(v0, new Vec2(nums[g + 2], nums[g + 3])));
                else cmds.Add(PathCmd.CubicTo(v0, new Vec2(nums[g + 2], nums[g + 3]), new Vec2(nums[g + 4], nums[g + 5])));
            }
            nums.Clear();
            if (cmds.Count > MaxPathCmds) return "path has more than " + MaxPathCmds + " commands";
            return null;
        }

        // Parses the absolute-command subset written by [`Path::to_svg`] (M, L, Q, C, Z; numbers
        // separated by spaces or commas). Never panics; rejects non-finite numbers. Null with `error` set on a fault.
        public static Path FromSvg(string src, out string error)
        {
            List<PathCmd> cmds = new List<PathCmd>();
            List<float> nums = new List<float>(6);
            char cur = '\0';
            bool emitted = false;
            int i = 0;
            while (i < src.Length)
            {
                char ch = src[i];
                if (ch == 'M' || ch == 'L' || ch == 'Q' || ch == 'C' || ch == 'Z' || ch == 'z')
                {
                    error = Flush(cur, nums, cmds, emitted);
                    if (error != null) return null;
                    cur = char.ToUpperInvariant(ch);
                    emitted = false;
                    i++;
                }
                else if (ch == ' ' || ch == ',' || ch == '\n' || ch == '\t' || ch == '\r') i++;
                else if (ch == '-' || ch == '+' || ch == '.' || (ch >= '0' && ch <= '9'))
                {
                    int start = i;
                    i++;
                    while (i < src.Length)
                    {
                        char c2 = src[i];
                        bool expSign = (c2 == '-' || c2 == '+') && (src[i - 1] == 'e' || src[i - 1] == 'E');
                        if ((c2 >= '0' && c2 <= '9') || c2 == '.' || c2 == 'e' || c2 == 'E' || expSign) i++;
                        else break;
                    }
                    string tok = src.Substring(start, i - start);
                    float v;
                    if (!Rs.TryParseF32(tok, out v)) { error = "bad number '" + tok + "'"; return null; }
                    if (!Rs.IsFinite(v)) { error = "number '" + tok + "' is not finite"; return null; }
                    nums.Add(v);
                    if (nums.Count > 6)
                    {
                        // repeated implicit commands: emit as we go to bound memory
                        if (cur == '\0') { error = "number before the first command"; return null; }
                        int need = Need(cur);
                        if (need == 0) { error = "Z takes no numbers"; return null; }
                        if (nums.Count % need == 0)
                        {
                            error = Flush(cur, nums, cmds, emitted);
                            if (error != null) return null;
                            emitted = true;
                        }
                    }
                }
                else
                {
                    error = "unexpected character '" + char.ConvertFromUtf32(char.ConvertToUtf32(src, i)) + "' in path data";
                    return null;
                }
            }
            error = Flush(cur, nums, cmds, emitted);
            if (error != null) return null;
            return new Path(cmds);
        }

        // The legacy `{"cmds": [...]}` form, already read into commands: too long a list is refused.
        public static Path FromLegacy(List<PathCmd> cmds, out string error)
        {
            if (cmds.Count > MaxPathCmds) { error = "path is too long"; return null; }
            error = null;
            return new Path(cmds);
        }

        // The inner radius of a star of `points` points for a point size from 0 to 1 (ADR 0080): at 1
        // the inner corners lie on the edges of the polygon through the tips (the star is that polygon),
        // at 0 they meet in the centre (needle points), and in between the depth is proportional. Out
        // of range or not a number, the point size is clamped (or 0.5).
        public static float StarInnerRadius(float outer, uint points, float pointSize)
        {
            float n = Math.Min(Math.Max(points, 3u), PolystarMaxSides);
            float size = Rs.IsFinite(pointSize) ? Rs.Clamp(pointSize, 0f, 1f) : 0.5f;
            return outer * size * Rs.Cos(Rs.Pi / n);
        }

        // The corners of [`Path::polystar`], in order (clockwise on screen, y down), the first straight
        // up: `sides` of them for a polygon, `2 x sides` (tip, inner, tip, ...) for a star. `sides` is
        // clamped to 3..=[`POLYSTAR_MAX_SIDES`].
        public static List<Vec2> PolystarCorners(float cx, float cy, float radius, uint sides, bool star, float pointSize)
        {
            int n = (int)Math.Min(Math.Max(sides, 3u), PolystarMaxSides);
            float inner = StarInnerRadius(radius, sides, pointSize);
            int steps = star ? n * 2 : n;
            List<Vec2> corners = new List<Vec2>(steps);
            for (int i = 0; i < steps; i++)
            {
                float r = star && i % 2 == 1 ? inner : radius;
                // f64 so the corners of a big polygon stay where they belong.
                double a = -Math.PI / 2 + i * (Math.PI * 2) / steps;
                corners.Add(new Vec2(cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a)));
            }
            return corners;
        }

        public Path MoveTo(Vec2 p) { Cmds.Add(PathCmd.MoveTo(p)); return this; }
        public Path LineTo(Vec2 p) { Cmds.Add(PathCmd.LineTo(p)); return this; }
        public Path QuadTo(Vec2 c, Vec2 p) { Cmds.Add(PathCmd.QuadTo(c, p)); return this; }
        public Path CubicTo(Vec2 c1, Vec2 c2, Vec2 p) { Cmds.Add(PathCmd.CubicTo(c1, c2, p)); return this; }
        public Path Close() { Cmds.Add(PathCmd.Close); return this; }

        // Axis-aligned rectangle, clockwise on a y-down screen.
        public static Path Rect(float x, float y, float w, float h)
        {
            return new Path().MoveTo(new Vec2(x, y)).LineTo(new Vec2(x + w, y)).LineTo(new Vec2(x + w, y + h)).LineTo(new Vec2(x, y + h)).Close();
        }

        // Rectangle with rounded corners (radius clamped to half the shorter side).
        public static Path RoundedRect(float x, float y, float w, float h, float r)
        {
            r = Rs.Min(Rs.Min(Rs.Max(r, 0f), Math.Abs(w) * 0.5f), Math.Abs(h) * 0.5f);
            if (r <= 0f) return Rect(x, y, w, h);
            float k = r * (1f - Kappa);
            // Normalise negative sizes by swapping the corners.
            float x1, y1;
            if (w < 0f) { x1 = x; x = x + w; } else x1 = x + w;
            if (h < 0f) { y1 = y; y = y + h; } else y1 = y + h;
            return new Path().MoveTo(new Vec2(x + r, y))
                .LineTo(new Vec2(x1 - r, y))
                .CubicTo(new Vec2(x1 - k, y), new Vec2(x1, y + k), new Vec2(x1, y + r))
                .LineTo(new Vec2(x1, y1 - r))
                .CubicTo(new Vec2(x1, y1 - k), new Vec2(x1 - k, y1), new Vec2(x1 - r, y1))
                .LineTo(new Vec2(x + r, y1))
                .CubicTo(new Vec2(x + k, y1), new Vec2(x, y1 - k), new Vec2(x, y1 - r))
                .LineTo(new Vec2(x, y + r))
                .CubicTo(new Vec2(x, y + k), new Vec2(x + k, y), new Vec2(x + r, y))
                .Close();
        }

        // Ellipse centred at `(cx, cy)` built from four cubic arcs.
        public static Path Ellipse(float cx, float cy, float rx, float ry)
        {
            float kx = rx * Kappa, ky = ry * Kappa;
            return new Path().MoveTo(new Vec2(cx + rx, cy))
                .CubicTo(new Vec2(cx + rx, cy + ky), new Vec2(cx + kx, cy + ry), new Vec2(cx, cy + ry))
                .CubicTo(new Vec2(cx - kx, cy + ry), new Vec2(cx - rx, cy + ky), new Vec2(cx - rx, cy))
                .CubicTo(new Vec2(cx - rx, cy - ky), new Vec2(cx - kx, cy - ry), new Vec2(cx, cy - ry))
                .CubicTo(new Vec2(cx + kx, cy - ry), new Vec2(cx + rx, cy - ky), new Vec2(cx + rx, cy))
                .Close();
        }

        // Ellipse centred at `(cx, cy)` built from eight cubic arcs (a node every 45 degrees,
        // starting at the right), as the Oval tool draws it.
        public static Path Ellipse8(float cx, float cy, float rx, float ry)
        {
            // Control-arm length for a 45 degree arc: 4/3 * tan(pi / 16).
            const float K = 0.2652165f;
            const float Step = Rs.Pi / 4f;
            Path p = new Path();
            p.MoveTo(new Vec2(cx + rx, cy));
            for (int i = 0; i < 8; i++)
            {
                float s0 = Rs.Sin(i * Step), c0 = Rs.Cos(i * Step);
                float s1 = Rs.Sin((i + 1) * Step), c1 = Rs.Cos((i + 1) * Step);
                Vec2 end = i == 7 ? new Vec2(cx + rx, cy) : new Vec2(cx + rx * c1, cy + ry * s1);
                p.CubicTo(new Vec2(cx + rx * (c0 - K * s0), cy + ry * (s0 + K * c0)), new Vec2(cx + rx * (c1 + K * s1), cy + ry * (s1 - K * c1)), end);
            }
            p.Close();
            return p;
        }

        // The Rectangle Primitive's outline (ADR 0142): a rectangle whose corners each have their own
        // radius, clockwise from the top-left. A negative radius turns the corner inwards (a
        // quarter circle cut out of it). Each radius is held to half the shorter side.
        public static Path CornerRect(float x, float y, float w, float h, float[] radii)
        {
            float x1, y1;
            if (w < 0f) { x1 = x; x = x + w; } else x1 = x + w;
            if (h < 0f) { y1 = y; y = y + h; } else y1 = y + h;
            float most = Rs.Max(Rs.Min(x1 - x, y1 - y) * 0.5f, 0f);
            Vec2 right = new Vec2(1f, 0f), down = new Vec2(0f, 1f), left = new Vec2(-1f, 0f), up = new Vec2(0f, -1f);
            // Each corner, the way its edge arrives and the way the next one leaves.
            Vec2[] at = { new Vec2(x1, y), new Vec2(x1, y1), new Vec2(x, y1), new Vec2(x, y) };
            Vec2[] arrive = { right, down, left, up };
            Vec2[] leave = { down, left, up, right };
            float[] rr = { radii[1], radii[2], radii[3], radii[0] };
            Path p = new Path();
            Vec2 start = new Vec2(x, y) + right * Math.Abs(Held(radii[0], most));
            p.MoveTo(start);
            Vec2 cur = start;
            for (int i = 0; i < 4; i++)
            {
                float r = Held(rr[i], most);
                float a = Math.Abs(r);
                Vec2 from = at[i] - arrive[i] * a, to = at[i] + leave[i] * a;
                // The last edge back to a square first corner is the one `close` draws.
                if (from.Distance(cur) > 1e-6f && (a > 1e-6f || from.Distance(start) > 1e-6f)) p.LineTo(from);
                if (a > 1e-6f)
                {
                    float k = a * Kappa;
                    // Outwards the arc leaves along its edge; inwards it turns round the corner itself.
                    if (r > 0f) p.CubicTo(from + arrive[i] * k, to - leave[i] * k, to);
                    else p.CubicTo(from + leave[i] * k, to - arrive[i] * k, to);
                }
                cur = to;
            }
            p.Close();
            return p;
        }

        static float Held(float r, float most) { return Rs.IsFinite(r) ? Rs.Clamp(r, -most, most) : 0f; }

        // The Oval Primitive's outline (ADR 0142): the part of the oval of `radii` round `centre` from `start` to `end`
        // degrees, clockwise on the screen from three o'clock, with a hole of `inner` (0 to 0.99
        // of the radius). Equal angles are the whole oval ([`Path::ellipse8`] when there is no
        // hole). `closed` joins a part's ends through the centre (or along the hole); otherwise
        // it is an open arc.
        public static Path OvalPart(Vec2 centre, Vec2 radii, float start, float end, float inner, bool closed)
        {
            float cx = centre.X, cy = centre.Y, rx = radii.X, ry = radii.Y;
            start = Rs.RemEuclid(Ok(start), 360f);
            end = Rs.RemEuclid(Ok(end), 360f);
            inner = Rs.Clamp(Ok(inner), 0f, 0.99f);
            float sweep = Rs.RemEuclid(end - start, 360f);
            bool whole = !(sweep >= 1e-3f && sweep <= 360f - 1e-3f);
            Oval o = new Oval { Cx = cx, Cy = cy, Rx = rx, Ry = ry };
            if (whole)
            {
                Path whole8 = Ellipse8(cx, cy, rx, ry);
                if (inner > 0f)
                {
                    // The hole runs the other way, so it is a hole under either fill rule.
                    whole8.MoveTo(o.At(0f, inner));
                    o.Arc(whole8, 0f, -360f, inner);
                    whole8.Close();
                }
                return whole8;
            }
            Path p = new Path();
            p.MoveTo(o.At(start, 1f));
            o.Arc(p, start, sweep, 1f);
            if (closed && inner > 0f)
            {
                p.LineTo(o.At(start + sweep, inner));
                o.Arc(p, start + sweep, -sweep, inner);
                p.Close();
            }
            else if (closed)
            {
                p.LineTo(new Vec2(cx, cy));
                p.Close();
            }
            else if (inner > 0f)
            {
                p.MoveTo(o.At(start, inner));
                o.Arc(p, start, sweep, inner);
            }
            return p;
        }

        static float Ok(float v) { return Rs.IsFinite(v) ? v : 0f; }

        struct Oval
        {
            public float Cx, Cy, Rx, Ry;

            public Vec2 At(float deg, float k)
            {
                float rad = Rs.ToRadians(deg);
                return new Vec2(Cx + Rx * k * Rs.Cos(rad), Cy + Ry * k * Rs.Sin(rad));
            }

            // An arc of `sweep` degrees from `from` (either way round), in pieces of 45 at most.
            public void Arc(Path p, float from, float sweep, float k)
            {
                uint n = (uint)Rs.Clamp(Rs.Ceil((Math.Abs(sweep) / 45f) - 1e-4f), 1f, 8f);
                float step = Rs.ToRadians(sweep / n);
                float arm = 4f / 3f * Rs.Tan(step / 4f);
                for (uint i = 0; i < n; i++)
                {
                    float a0 = Rs.ToRadians(from) + step * i, a1 = Rs.ToRadians(from) + step * (i + 1);
                    float s0 = Rs.Sin(a0), c0 = Rs.Cos(a0), s1 = Rs.Sin(a1), c1 = Rs.Cos(a1);
                    p.CubicTo(
                        new Vec2(Cx + Rx * k * (c0 - arm * s0), Cy + Ry * k * (s0 + arm * c0)),
                        new Vec2(Cx + Rx * k * (c1 + arm * s1), Cy + Ry * k * (s1 - arm * c1)),
                        i + 1 == n ? At(from + sweep, k) : new Vec2(Cx + Rx * k * c1, Cy + Ry * k * s1));
                }
            }
        }

        // The PolyStar tool's outline (ADR 0080): a regular polygon of `sides` corners, or a star of
        // `sides` points whose inner corners are at [`star_inner_radius`] for `point_size`, centred
        // at `(cx, cy)` with the first corner straight up.
        public static Path Polystar(float cx, float cy, float radius, uint sides, bool star, float pointSize)
        {
            Path p = new Path();
            List<Vec2> corners = PolystarCorners(cx, cy, radius, sides, star, pointSize);
            for (int i = 0; i < corners.Count; i++)
            {
                if (i == 0) p.MoveTo(corners[i]);
                else p.LineTo(corners[i]);
            }
            p.Close();
            return p;
        }

        // Star (or polygon when `inner == outer`) with `points` tips, first tip pointing up.
        public static Path Star(float cx, float cy, float outer, float inner, uint points)
        {
            int n = (int)Math.Min(Math.Max(points, 3u), 256u);
            Path p = new Path();
            for (int i = 0; i < n * 2; i++)
            {
                float r = i % 2 == 0 ? outer : inner;
                float a = -(Rs.Pi / 2f) + i * Rs.Pi / n;
                Vec2 v = new Vec2(cx + r * Rs.Cos(a), cy + r * Rs.Sin(a));
                if (i == 0) p.MoveTo(v);
                else p.LineTo(v);
            }
            p.Close();
            return p;
        }

        // Open two-point line.
        public static Path Line(Vec2 a, Vec2 b) { return new Path().MoveTo(a).LineTo(b); }

        public bool IsEmpty() { return Cmds.Count == 0; }

        // Control-point bounds (a superset of the exact curve bounds).
        public Rect Bounds()
        {
            Rect r = Geom.Rect.Empty;
            foreach (PathCmd c in Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                    case PathKind.LineTo: r.Include(c.P); break;
                    case PathKind.QuadTo: r.Include(c.A); r.Include(c.P); break;
                    case PathKind.CubicTo: r.Include(c.A); r.Include(c.B); r.Include(c.P); break;
                }
            }
            return r;
        }

        // Path with every point transformed.
        public Path Transformed(Affine m)
        {
            List<PathCmd> cmds = new List<PathCmd>(Cmds.Count);
            foreach (PathCmd c in Cmds)
            {
                PathCmd t = c;
                if (c.Kind != PathKind.Close) t.P = m.Apply(c.P);
                if (c.Kind == PathKind.QuadTo || c.Kind == PathKind.CubicTo) t.A = m.Apply(c.A);
                if (c.Kind == PathKind.CubicTo) t.B = m.Apply(c.B);
                cmds.Add(t);
            }
            return new Path(cmds);
        }

        // Point-wise interpolation for shape tweens. `None` when the command structures differ.
        public Path Lerp(Path o, float t)
        {
            if (Cmds.Count != o.Cmds.Count) return null;
            List<PathCmd> cmds = new List<PathCmd>(Cmds.Count);
            for (int i = 0; i < Cmds.Count; i++)
            {
                PathCmd a = Cmds[i], b = o.Cmds[i];
                if (a.Kind != b.Kind) return null;
                PathCmd m = a;
                if (a.Kind != PathKind.Close) m.P = a.P.Lerp(b.P, t);
                if (a.Kind == PathKind.QuadTo || a.Kind == PathKind.CubicTo) m.A = a.A.Lerp(b.A, t);
                if (a.Kind == PathKind.CubicTo) m.B = a.B.Lerp(b.B, t);
                cmds.Add(m);
            }
            return new Path(cmds);
        }

        // Flattens under `m` into polylines whose deviation from the true curve is at most
        // `tolerance` (in output units). Non-finite points are dropped.
        public List<Polyline> Flatten(Affine m, float tolerance) { return FlattenWith(m, tolerance, null); }

        // [`Path::flatten`], except that a curve `chord` says yes to becomes one line to its end
        // point. `chord` is given the curve's control points under `m`, its start first (three for
        // a quadratic, four for a cubic); a curve lies inside their hull. For a caller that knows
        // where the shape of a curve can't matter (a renderer, far outside its surface).
        public List<Polyline> FlattenWith(Affine m, float tolerance, Func<Vec2[], bool> chord)
        {
            float tol = Rs.IsFinite(tolerance) && tolerance > 1e-4f ? tolerance : 0.1f;
            List<Polyline> output = new List<Polyline>();
            Polyline cur = new Polyline();
            Vec2 start = Vec2.Zero, last = Vec2.Zero;
            foreach (PathCmd c in Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        {
                            cur = FlushLine(cur, output);
                            Vec2 p = m.Apply(c.P);
                            start = p;
                            last = p;
                            PushFinite(cur.Points, p);
                            break;
                        }
                    case PathKind.LineTo:
                        {
                            Vec2 p = m.Apply(c.P);
                            if (cur.Points.Count == 0) PushFinite(cur.Points, last);
                            PushFinite(cur.Points, p);
                            last = p;
                            break;
                        }
                    case PathKind.QuadTo:
                        {
                            Vec2 c1 = m.Apply(c.A), p = m.Apply(c.P);
                            if (cur.Points.Count == 0) PushFinite(cur.Points, last);
                            float dd = (last - c1 * 2f + p).Length();
                            int n = chord != null && chord(new[] { last, c1, p }) ? 1 : Segments(0.25f * dd, tol);
                            for (int i = 1; i <= n; i++)
                            {
                                float t = (float)i / n;
                                float mt = 1f - t;
                                PushFinite(cur.Points, last * (mt * mt) + c1 * (2f * mt * t) + p * (t * t));
                            }
                            last = p;
                            break;
                        }
                    case PathKind.CubicTo:
                        {
                            Vec2 c1 = m.Apply(c.A), c2 = m.Apply(c.B), p = m.Apply(c.P);
                            if (cur.Points.Count == 0) PushFinite(cur.Points, last);
                            float dd = Rs.Max((last - c1 * 2f + c2).Length(), (c1 - c2 * 2f + p).Length());
                            int n = chord != null && chord(new[] { last, c1, c2, p }) ? 1 : Segments(0.75f * dd, tol);
                            for (int i = 1; i <= n; i++)
                            {
                                float t = (float)i / n;
                                float mt = 1f - t;
                                PushFinite(cur.Points, last * (mt * mt * mt) + c1 * (3f * mt * mt * t) + c2 * (3f * mt * t * t) + p * (t * t * t));
                            }
                            last = p;
                            break;
                        }
                    default:
                        cur.Closed = true;
                        cur = FlushLine(cur, output);
                        last = start;
                        break;
                }
            }
            FlushLine(cur, output);
            return output;
        }

        // Keeps a polyline of two points or more and starts a fresh one; a shorter one is cleared.
        static Polyline FlushLine(Polyline cur, List<Polyline> output)
        {
            if (cur.Points.Count >= 2)
            {
                output.Add(cur);
                return new Polyline();
            }
            cur.Points.Clear();
            cur.Closed = false;
            return cur;
        }

        // Whether `p` (in the same space as `m`'s output) is inside the filled path.
        public bool Contains(Vec2 p, Affine m, FillRule rule)
        {
            int winding = 0;
            foreach (Polyline pl in Flatten(m, 0.25f))
            {
                List<Vec2> pts = pl.Points;
                int n = pts.Count;
                for (int i = 0; i < n; i++)
                {
                    Vec2 a = pts[i], b = pts[(i + 1) % n];
                    if (a.Y <= p.Y)
                    {
                        if (b.Y > p.Y && (b - a).Cross(p - a) > 0f) winding++;
                    }
                    else if (b.Y <= p.Y && (b - a).Cross(p - a) < 0f) winding--;
                }
            }
            return rule == FillRule.NonZero ? winding != 0 : winding % 2 != 0;
        }

        // Distance from `p` to the nearest flattened edge (for stroke hit testing).
        public float DistanceToEdge(Vec2 p, Affine m)
        {
            float best = float.PositiveInfinity;
            foreach (Polyline pl in Flatten(m, 0.25f))
            {
                int n = pl.Points.Count;
                int segs = pl.Closed ? n : Math.Max(n - 1, 0);
                for (int i = 0; i < segs; i++) best = Rs.Min(best, Geo.SegmentDistance(p, pl.Points[i], pl.Points[(i + 1) % n]));
            }
            return best;
        }

        static void PushFinite(List<Vec2> v, Vec2 p) { if (p.IsFinite()) v.Add(p); }

        static int Segments(float scaledDd, float tol)
        {
            float n = Rs.Ceil(Rs.Sqrt(scaledDd / tol));
            return Rs.IsFinite(n) && n >= 1f ? Math.Min(Rs.ToUsize(n), MaxSegmentsPerCurve) : 1;
        }

        public bool Equals(Path o)
        {
            if (ReferenceEquals(o, null) || o.Cmds.Count != Cmds.Count) return false;
            for (int i = 0; i < Cmds.Count; i++) if (Cmds[i] != o.Cmds[i]) return false;
            return true;
        }
        public override bool Equals(object o) { return Equals(o as Path); }
        public override int GetHashCode() { return Cmds.Count; }
        public override string ToString() { return "Path { cmds: [" + string.Join(", ", Cmds.ConvertAll(c => c.ToString()).ToArray()) + "] }"; }
    }

    internal static partial class Geo
    {
        // Distance from point `p` to segment `ab`.
        internal static float SegmentDistance(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float len2 = ab.Dot(ab);
            float t = len2 > 1e-12f ? Rs.Clamp((p - a).Dot(ab) / len2, 0f, 1f) : 0f;
            return p.Distance(a + ab * t);
        }
    }
}
