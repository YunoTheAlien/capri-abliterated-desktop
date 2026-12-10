// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/svg.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;

namespace CapriDesktop.AniCraft.Geom
{
    // SVG geometry that AniCraft's path model needs: elliptical arcs as cubic Beziers, using the
    // endpoint-to-centre conversion of the SVG implementation notes (W3C SVG 1.1 Appendix F.6,
    // Royalty-Free Patent Policy), at most a quarter turn per cubic.
    //
    // Reading path data (`d`) is craft-svg's job; `anicraft_svg::parse_path_data` maps what it
    // reads onto a [`Path`] with this. [`crate::Path::from_svg`] stays the strict parser for
    // AniCraft's own file format.
    internal static class SvgArc
    {
        // Most commands one path may hold.
        internal const int MaxPathCmds = Path.MaxPathCmds;

        static Vec2 V(double x, double y) { return new Vec2((float)x, (float)y); }

        // Appends the SVG elliptical arc from `from` to `to` as cubics (F.6.5 / F.6.6): radii, the
        // x-axis rotation in degrees and the two flags as path data writes them.
        internal static void ArcTo(Path path, double fromX, double fromY, double rx, double ry, double rotDeg, bool large, bool sweep, double toX, double toY)
        {
            if (Math.Abs(fromX - toX) < 1e-12 && Math.Abs(fromY - toY) < 1e-12) return;
            rx = Math.Abs(rx);
            ry = Math.Abs(ry);
            if (rx < 1e-12 || ry < 1e-12)
            {
                path.LineTo(V(toX, toY));
                return;
            }
            double rot = Rs.ToRadians(rotDeg);
            double sin = Math.Sin(rot), cos = Math.Cos(rot);
            double dx = (fromX - toX) * 0.5, dy = (fromY - toY) * 0.5;
            double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;
            // Radii too small to reach: scale them up (F.6.6).
            double lambda = (x1 * x1) / (rx * rx) + (y1 * y1) / (ry * ry);
            if (lambda > 1.0)
            {
                double s = Math.Sqrt(lambda);
                rx *= s;
                ry *= s;
            }
            double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
            double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
            double coef = den > 0.0 ? Math.Sqrt(Rs.Max(num / den, 0.0)) : 0.0;
            if (large == sweep) coef = -coef;
            double cxp = coef * rx * y1 / ry, cyp = -coef * ry * x1 / rx;
            double cx = cos * cxp - sin * cyp + (fromX + toX) * 0.5, cy = sin * cxp + cos * cyp + (fromY + toY) * 0.5;
            double ux = (x1 - cxp) / rx, uy = (y1 - cyp) / ry;
            double vx = (-x1 - cxp) / rx, vy = (-y1 - cyp) / ry;
            double theta1 = Angle(1.0, 0.0, ux, uy);
            double delta = Angle(ux, uy, vx, vy);
            double tau = Math.PI * 2;
            if (!sweep && delta > 0.0) delta -= tau;
            else if (sweep && delta < 0.0) delta += tau;
            int n = (int)Rs.Clamp(Math.Ceiling(Math.Abs(delta) / (Math.PI / 2)), 1.0, 4.0);
            double step = delta / n;
            double k = 4.0 / 3.0 * Math.Tan(step / 4.0);
            double t = theta1;
            for (int i = 0; i < n; i++)
            {
                double s0 = Math.Sin(t), c0 = Math.Cos(t);
                double t1 = t + step;
                double s1 = Math.Sin(t1), c1 = Math.Cos(t1);
                // A point / tangent on the unit circle, mapped onto the rotated ellipse.
                Vec2 a = Map(cx, cy, rx, ry, sin, cos, c0 - k * s0, s0 + k * c0);
                Vec2 b = Map(cx, cy, rx, ry, sin, cos, c1 + k * s1, s1 - k * c1);
                // Land exactly on the requested end point.
                Vec2 e = i + 1 == n ? V(toX, toY) : Map(cx, cy, rx, ry, sin, cos, c1, s1);
                path.CubicTo(a, b, e);
                t = t1;
            }
        }

        static double Angle(double ux, double uy, double vx, double vy) { return Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy); }

        static Vec2 Map(double cx, double cy, double rx, double ry, double sin, double cos, double x, double y)
        {
            return V(cx + rx * cos * x - ry * sin * y, cy + rx * sin * x + ry * cos * y);
        }
    }
}
