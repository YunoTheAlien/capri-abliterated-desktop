#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/brush.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomBrushTests
    {
        static Vec2 V(float x, float y) { return new Vec2(x, y); }

        static List<Sample> Line(Vec2 a, Vec2 b, int n, Func<float, float> pressure)
        {
            return Enumerable.Range(0, n + 1).Select(i => i / (float)n).Select(t => new Sample(a.Lerp(b, t), pressure(t))).ToList();
        }

        // Area of an even-odd path (flattened finely).
        static float Area(Path p)
        {
            float sum = 0f;
            foreach (Polyline pl in p.Flatten(Affine.Identity, 0.01f))
            {
                int n = pl.Points.Count;
                float a = 0f;
                for (int i = 0; i < n; i++) a += pl.Points[i].Cross(pl.Points[(i + 1) % n]);
                sum += Math.Abs(a * 0.5f);
            }
            return sum;
        }

        static bool Inside(Path p, float x, float y) { return p.Contains(V(x, y), Affine.Identity, FillRule.EvenOdd); }

        [Test]
        static void straight_round_stroke_has_the_analytic_area()
        {
            // Length x size plus the two half-disc ends.
            float len = 200f, size = 20f;
            List<Sample> s = Line(V(50f, 80f), V(50f + len, 80f), 40, t => 1f);
            Path p = Brush.Outline(s, Tip.Round(size), 1f, 0.1f);
            float want = len * size + (float)Math.PI * Rs.Powi(size / 2f, 2);
            float got = Area(p);
            T.True(Math.Abs(got - want) / want < 0.01f, "area " + got + ", want " + want);
            T.True(Inside(p, 150f, 80f + size * 0.45f));
            T.True(!Inside(p, 150f, 80f + size * 0.55f));
            // Few curves at the editor's tolerance (a third of a screen point): two long sides and
            // two caps.
            p = Brush.Outline(s, Tip.Round(size), 1f, 0.35f);
            T.True(p.Anchors().Count <= 16, p.Anchors().Count + " anchors");
        }

        // A fast scribble over a 1280 x 720 stage that crosses itself again and again, with the
        // pressure swelling and fading: `n` samples about 16 units apart.
        static List<Sample> Scribble(int n)
        {
            return Enumerable.Range(0, n).Select(i => i * 0.06f).Select(t => new Sample(V(640f + 420f * Rs.Sin(t * 0.11f) + 170f * Rs.Cos(t * 0.83f), 360f + 200f * Rs.Cos(t * 0.07f) + 130f * Rs.Sin(t * 0.83f)), 0.55f + 0.45f * Rs.Sin(t * 0.37f))).ToList();
        }

        // #519: the cells a stroke's pieces visit are bounded, however long the stroke is. A
        // scribble of 60 000 samples would visit several times the budget on the grid its size
        // asks for; the grid it gets keeps it inside, and the paint is still where the hand went.
        [Test]
        static void a_long_scribble_is_sampled_within_the_work_budget()
        {
            List<Sample> s = Scribble(60000);
            List<GridPt> q = Brush.CentrePoints(s, 3f, 0.08f, default(Shaping)).Select(cp => new GridPt(new P2(cp.At.X / 5.0, cp.At.Y / 5.0), cp.F, 0.0)).ToList();
            P2 lo = new P2(double.MaxValue, double.MaxValue), hi = new P2(double.MinValue, double.MinValue);
            foreach (GridPt g in q)
            {
                lo = new P2(Rs.Min(lo.X, g.P.X), Rs.Min(lo.Y, g.P.Y));
                hi = new P2(Rs.Max(hi.X, g.P.X), Rs.Max(hi.Y, g.P.Y));
            }
            double wanted = 0.04;
            double cells = ((hi.X - lo.X) / wanted + 8.0) * ((hi.Y - lo.Y) / wanted + 8.0);
            double gridOnly = wanted * Rs.Max(Math.Sqrt(cells / Brush.MaxCells), 1.0);
            double unbounded = Brush.StampWork(Brush.Thin(q, gridOnly * 0.5), gridOnly, 1.0, false);
            T.True(unbounded > 2.0 * Brush.MaxStampWork, "the scenario is past the budget without the bound: " + unbounded);
            double c = Brush.CellSize(q, lo, hi, wanted, 1.0, false);
            double work = Brush.StampWork(Brush.Thin(q, c * 0.5), c, 1.0, false);
            T.True(work <= Brush.MaxStampWork * 1.05, work.ToString());
            T.True(c > gridOnly && c < 0.5, "coarser, but still well under the tip's radius: " + c);
            // The outline it gives: paint under the hand at every sample, none far from all of them.
            Path p = Brush.Outline(s, Tip.Round(10f), 3f, 0.3f);
            bool all = true;
            for (int i = 0; i < s.Count; i += 997) all &= p.Contains(s[i].At, Affine.Identity, FillRule.EvenOdd);
            T.True(all, "paint under the hand");
            T.True(!Inside(p, 20f, 20f), "and none in the corner it never reached");
        }

        // Upstream's `long_stroke_cost` is marked ignored there ("a measurement, not a check"); it is
        // here for running by hand and has no [Test] mark.
        static void long_stroke_cost()
        {
            foreach (int n in new[] { 1500, 6000, 20000, 60000, 100000 })
                foreach (KeyValuePair<string, float> ns in new[] { new KeyValuePair<string, float>("size 10", 10f), new KeyValuePair<string, float>("size 3", 3f), new KeyValuePair<string, float>("size 60", 60f) })
                {
                    List<Sample> s = Scribble(n);
                    System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
                    Path p = Brush.Outline(s, Tip.Round(ns.Value), 3f, 0.3f);
                    Console.WriteLine(n.ToString().PadLeft(6) + " samples, " + ns.Key + ": " + t.Elapsed.TotalMilliseconds.ToString("F1").PadLeft(7) + " ms, " + p.Cmds.Count + " segments");
                }
        }

        [Test]
        static void a_dab_is_the_tip()
        {
            Path p = Brush.Outline(new[] { new Sample(V(10f, 10f), 1f) }, Tip.Round(8f), 1f, 0.05f);
            float want = (float)Math.PI * 16f;
            T.True(Math.Abs(Area(p) - want) / want < 0.01f, Area(p).ToString());
            // A square tip at 45 degrees: a diamond of the same area as the square.
            Tip tip = new Tip { Shape = TipShape.Square, Size = 10f, Angle = 45f, Roundness = 1f };
            Path d = Brush.Outline(new[] { new Sample(Vec2.Zero, 1f) }, tip, 1f, 0.05f);
            T.True(Math.Abs(Area(d) - 100f) < 2f, Area(d).ToString());
            T.True(Inside(d, 0f, 6.8f), "a corner points down");
            T.True(!Inside(d, 4.6f, 4.6f), "an unturned square's corner is outside");
        }

        [Test]
        static void pressure_varies_the_width()
        {
            List<Sample> s = Line(Vec2.Zero, V(300f, 0f), 60, t => t);
            Path p = Brush.Outline(s, Tip.Round(20f), 1f, 0.1f);
            // Near the start the tip is small (pressure ~0.1), at the end full size.
            T.True(Inside(p, 30f, 1f) && !Inside(p, 30f, 4f), "thin at the start");
            T.True(Inside(p, 290f, 9f), "full width at the end");
            // Halfway: factor 0.1 + 0.9 * 0.5 = 0.55, half-width 5.5.
            T.True(Inside(p, 150f, 5f) && !Inside(p, 150f, 6.2f));
        }

        [Test]
        static void smoothing_reduces_anchors()
        {
            // A shaky hand: a straight drag with jitter.
            List<Sample> s = Enumerable.Range(0, 201).Select(i => new Sample(V(i * 2f, ((i * 7919) % 13) * 0.35f), 1f)).ToList();
            Path rough = Brush.Outline(s, Tip.Round(12f), 0.3f, 0.3f);
            Path smooth = Brush.Outline(s, Tip.Round(12f), 6f, 0.3f);
            int a = rough.Anchors().Count, b = smooth.Anchors().Count;
            T.True(b * 2 < a, "smoothing should cut anchors: " + a + " rough, " + b + " smooth");
        }

        static int Loops(Path p) { return p.Cmds.Count(c => c.Kind == PathKind.MoveTo); }

        [Test]
        static void crossing_strokes_leave_holes_and_ellipses_follow_the_angle()
        {
            // A loop that closes on itself leaves a hole in the middle.
            List<Sample> ring = Enumerable.Range(0, 73).Select(i => i / 72f * (float)(2.0 * Math.PI)).Select(a => new Sample(V(100f * Rs.Cos(a), 100f * Rs.Sin(a)), 1f)).ToList();
            Path p = Brush.Outline(ring, Tip.Round(10f), 0.5f, 0.2f);
            T.Eq(Loops(p), 2, "outer edge and hole");
            T.True(!Inside(p, 0f, 0f));
            T.True(Inside(p, 100f, 0f));
            // A flat tip across a horizontal drag paints wide; along it, thin.
            Func<float, Tip> flat = angle => new Tip { Shape = TipShape.Round, Size = 20f, Angle = angle, Roundness = 0.2f };
            List<Sample> s = Line(Vec2.Zero, V(100f, 0f), 10, t => 1f);
            Rect across = Brush.Outline(s, flat(90f), 1f, 0.1f).Bounds();
            Rect along = Brush.Outline(s, flat(0f), 1f, 0.1f).Bounds();
            T.True(Math.Abs(across.Height() - 20f) < 0.5f && Math.Abs(along.Height() - 4f) < 0.5f, across.Height() + " " + along.Height());
        }

        [Test]
        static void distance_functions_match_brute_force()
        {
            var cases = new[]
            {
                Tuple.Create(new P2(0.0, 0.0), 1.0, new P2(10.0, 0.0), 3.0),
                Tuple.Create(new P2(0.0, 0.0), 2.0, new P2(0.5, 0.5), 0.2),
                Tuple.Create(new P2(5.0, -3.0), 0.5, new P2(-4.0, 6.0), 0.5),
            };
            foreach (var cs in cases)
            {
                P2 a = cs.Item1, b = cs.Item3;
                double ra = cs.Item2, rb = cs.Item4;
                foreach (P2 x in new[] { new P2(3.0, 4.0), new P2(-2.0, 0.1), new P2(12.0, -1.0), new P2(0.2, 0.2), new P2(5.0, 0.0) })
                {
                    Func<Func<double, double, double>, double> brute = norm =>
                    {
                        double m = double.PositiveInfinity;
                        for (int i = 0; i <= 4000; i++)
                        {
                            double t = i / 4000.0;
                            P2 c = Brush.Lerp(a, b, t);
                            m = Rs.Min(m, norm(x.X - c.X, x.Y - c.Y) - (ra + (rb - ra) * t));
                        }
                        return m;
                    };
                    double r = Brush.RoundDist(x, a, ra, b, rb);
                    double s = Brush.SquareDist(x, a, ra, b, rb);
                    T.True(Math.Abs(r - brute((u, v) => Rs.Hypot(u, v))) < 1e-3, "round " + x.X + "," + x.Y + ": " + r);
                    T.True(Math.Abs(s - brute((u, v) => Rs.Max(Math.Abs(u), Math.Abs(v)))) < 1e-3, "square " + x.X + "," + x.Y + ": " + s);
                }
            }
        }

        [Test]
        static void tapers_come_to_points_and_keep_the_middle()
        {
            List<Sample> s = Line(Vec2.Zero, V(300f, 0f), 60, t => 1f);
            Shaping sh = new Shaping { TaperStart = 0.3f, TaperEnd = 0.3f };
            Path p = Brush.OutlineShaped(s, Tip.Round(20f), sh, 1f, 0.1f);
            T.True(Inside(p, 150f, 9f), "full width in the middle: " + p.Bounds() + " " + Loops(p));
            T.True(Inside(p, 5f, 0f) && !Inside(p, 5f, 3f), "pointed at the start");
            T.True(!Inside(p, 295f, 3f), "pointed at the end");
            // Area: less than the plain stroke, more than its middle part alone.
            float plain = Area(Brush.Outline(s, Tip.Round(20f), 1f, 0.1f));
            float a = Area(p);
            T.True(a < plain * 0.85f && a > 0.4f * 300f * 20f, a + " vs " + plain);
            T.True(Math.Abs(sh.Taper(0.5f) - 1f) < 1e-6f && sh.Taper(0f) < 0.06f && sh.Taper(1f) < 0.06f);
        }

        [Test]
        static void spacing_stamps_separate_dabs()
        {
            List<Sample> s = Line(Vec2.Zero, V(200f, 0f), 40, t => 1f);
            // Dabs two sizes apart: 200 / 20 + 1 = 11 separate dots of the tip's area.
            Path p = Brush.OutlineShaped(s, Tip.Round(10f), new Shaping { Spacing = 2f }, 0.5f, 0.1f);
            T.Eq(Loops(p), 11);
            float want = 11f * (float)Math.PI * 25f;
            T.True(Math.Abs(Area(p) - want) / want < 0.02f, Area(p) + " vs " + want);
            // Closer than the tip's size, they join into one stroke.
            Path joined = Brush.OutlineShaped(s, Tip.Round(10f), new Shaping { Spacing = 0.5f }, 0.5f, 0.1f);
            T.Eq(Loops(joined), 1);
            // A dab budget: a huge stroke at the smallest spacing still stamps a bounded number.
            List<KeyValuePair<Vec2, float>> lng = Brush.Dabs(new[] { new KeyValuePair<Vec2, float>(Vec2.Zero, 1f), new KeyValuePair<Vec2, float>(V(1e6f, 0f), 1f) }, 0.01f);
            T.True(lng.Count <= Brush.MaxDabs);
        }

        [Test]
        static void a_ragged_edge_wears_in_and_is_the_same_every_time()
        {
            List<Sample> s = Line(Vec2.Zero, V(300f, 40f), 60, t => 0.6f + 0.4f * t);
            Shaping sh = new Shaping { Jitter = 0.2f };
            Tip tip = Tip.Round(24f);
            Path p = Brush.OutlineShaped(s, tip, sh, 1f, 0.2f);
            Path plain = Brush.Outline(s, tip, 1f, 0.2f);
            float a = Area(p), b = Area(plain);
            // It wears in by up to a fifth of the size on each side: within the plain stroke,
            // never less than what is left after the deepest wear.
            T.True(a < b * 0.97f && a > b * 0.55f, a + " vs " + b);
            T.True(p.Bounds().Width() <= plain.Bounds().Width() + 0.5f);
            T.True(p.Anchors().Count > plain.Anchors().Count * 2, "ragged: " + p.Anchors().Count + " vs " + plain.Anchors().Count);
            T.Eq(p, Brush.OutlineShaped(s, tip, sh, 1f, 0.2f), "deterministic");
        }

        [Test]
        static void the_paint_brush_line_has_a_profile()
        {
            List<Sample> s = Line(Vec2.Zero, V(200f, 0f), 40, t => t);
            List<KeyValuePair<float, float>> prof;
            Path path = Brush.CentreStroke(s, default(Shaping), 1f, 0.1f, 16, out prof);
            T.True(!path.IsEmpty() && prof.Count == 16);
            T.Eq(prof[0].Key, 0f);
            T.Eq(prof[prof.Count - 1].Key, 1f);
            // Pressure from 0 to 1: factors from the floor to full.
            T.True(Math.Abs(prof[0].Value - Brush.MinPressureSize) < 0.03f);
            T.True(prof[prof.Count - 1].Value > 0.97f);
            bool rising = true;
            for (int i = 0; i + 1 < prof.Count; i++) rising &= prof[i + 1].Value >= prof[i].Value - 1e-4f;
            T.True(rising, "rising");
            Rect b = path.Bounds();
            T.True(Math.Abs(b.Width() - 200f) < 1f && b.Height() < 1f);
            T.True(Brush.CentreStroke(s.Take(1).ToList(), default(Shaping), 1f, 0.1f, 16, out prof).IsEmpty(), "a dab is no line");
        }

        // The bounds of the curve itself (`Path::bounds` includes control points).
        static Rect Tight(Path p)
        {
            Rect r = Rect.Empty;
            foreach (Polyline pl in p.Flatten(Affine.Identity, 0.05f)) foreach (Vec2 x in pl.Points) r.Include(x);
            return r;
        }

        static List<Sample> TiltedLine(int n, float len, Func<float, Tilt> tilt)
        {
            return Enumerable.Range(0, n + 1).Select(i => i / (float)n).Select(t => new Sample { At = V(len * t, 0f), Pressure = 1f, Tilt = tilt(t) }).ToList();
        }

        [Test]
        static void tilt_maps_to_angle_and_width_analytically()
        {
            TiltResponse both = new TiltResponse { Angle = true, Width = true };
            Func<float, float, Vec2> lean = (alt, az) => new Tilt { Altitude = alt, Azimuth = az }.Vector();
            float a, f;
            // Upright: the brush as set.
            Brush.Tilted(20f, lean(90f, 75f), both, out a, out f);
            T.True(a == 20f && f == 1f, a + " " + f);
            // Lying flat toward 30 degrees: turned by 30 degrees, twice as wide.
            Brush.Tilted(20f, lean(0f, 30f), both, out a, out f);
            T.True(Math.Abs(a - 50f) < 1e-3f && Math.Abs(f - 2f) < 1e-5f, a + " " + f);
            // Half way down (45 degrees): half the lean, 1.5 x as wide; azimuth 270 is -90.
            Brush.Tilted(0f, lean(45f, 270f), both, out a, out f);
            T.True(Math.Abs(a + 90f) < 1e-3f && Math.Abs(f - 1.5f) < 1e-5f, a + " " + f);
            // Each part only when asked for.
            Brush.Tilted(10f, lean(0f, 30f), default(TiltResponse), out a, out f);
            T.True(a == 10f && f == 1f);
            Brush.Tilted(10f, lean(0f, 30f), new TiltResponse { Angle = false, Width = true }, out a, out f);
            T.True(Math.Abs(f - 2f) < 1e-5f);
            // Hostile tilts read as upright.
            T.Eq(new Tilt { Altitude = float.NaN, Azimuth = float.PositiveInfinity }.Lean(), 0f);
            Brush.Tilted(5f, V(float.NaN, 1f), both, out a, out f);
            T.True(a == 5f && f == 1f);
        }

        [Test]
        static void a_tilted_flat_tip_turns_with_the_pen()
        {
            Tip flat = new Tip { Shape = TipShape.Round, Size = 20f, Angle = 0f, Roundness = 0.2f };
            Shaping turn = new Shaping { Tilt = new TiltResponse { Angle = true, Width = false } };
            // Leaning toward 90 degrees all along: the nib stands across the drag, as a 90 degree brush does.
            Path across = Brush.OutlineShaped(TiltedLine(10, 100f, t => new Tilt { Altitude = 30f, Azimuth = 90f }), flat, turn, 1f, 0.1f);
            Tip set90 = flat;
            set90.Angle = 90f;
            Path set = Brush.Outline(Line(Vec2.Zero, V(100f, 0f), 10, t => 1f), set90, 1f, 0.1f);
            T.True(Math.Abs(Tight(across).Height() - 20f) < 0.6f, Tight(across).ToString());
            T.True(Math.Abs(Area(across) - Area(set)) / Area(set) < 0.03f, Area(across) + " vs " + Area(set));
            // Without the tilt option the pen's lean does nothing.
            Path plain = Brush.OutlineShaped(TiltedLine(10, 100f, t => new Tilt { Altitude = 30f, Azimuth = 90f }), flat, default(Shaping), 1f, 0.1f);
            T.True(Math.Abs(Tight(plain).Height() - 4f) < 0.6f, Tight(plain).ToString());
            // Turning from along the drag (thin) to across it (wide) as it goes.
            List<Sample> s = TiltedLine(60, 300f, t => new Tilt { Altitude = 20f, Azimuth = 90f * t });
            Path p = Brush.OutlineShaped(s, flat, turn, 1f, 0.1f);
            T.True(Inside(p, 15f, 0f) && !Inside(p, 15f, 4f), "thin at the start");
            T.True(Inside(p, 290f, 9f), "wide at the end");
            T.Eq(Loops(p), 1);
            // Widening: a round 10 tip flat on the paper paints 20 wide.
            Shaping wide = new Shaping { Tilt = new TiltResponse { Angle = false, Width = true } };
            Path w = Brush.OutlineShaped(TiltedLine(10, 100f, t => new Tilt { Altitude = 0f, Azimuth = 0f }), Tip.Round(10f), wide, 1f, 0.1f);
            T.True(Math.Abs(Tight(w).Height() - 20f) < 0.5f, Tight(w).ToString());
            T.Eq(w, Brush.OutlineShaped(TiltedLine(10, 100f, t => new Tilt { Altitude = 0f, Azimuth = 0f }), Tip.Round(10f), wide, 1f, 0.1f), "deterministic");
        }

        [Test]
        static void texture_opens_a_fixed_paper_grain_and_scatter_throws_dabs()
        {
            List<Sample> s = Line(Vec2.Zero, V(300f, 30f), 60, t => 1f);
            Tip tip = Tip.Round(30f);
            Path plain = Brush.Outline(s, tip, 1f, 0.2f);
            Shaping sh = new Shaping { Texture = 0.5f };
            Path p = Brush.OutlineShaped(s, tip, sh, 1f, 0.2f);
            float a = Area(p), b = Area(plain);
            T.True(a < b * 0.9f && a > b * 0.25f, "grain takes some of the paint: " + a + " vs " + b);
            T.True(Loops(p) > 10, "holes through the paint: " + Loops(p));
            T.True(Tight(p).Width() <= Tight(plain).Width() + 0.5f && Tight(p).Height() <= Tight(plain).Height() + 0.5f);
            T.Eq(p, Brush.OutlineShaped(s, tip, sh, 1f, 0.2f), "deterministic");
            // More texture, less paint.
            float more = Area(Brush.OutlineShaped(s, tip, new Shaping { Texture = 1f }, 1f, 0.2f));
            T.True(more < a, more + " vs " + a);
            // Scatter: dabs either side of the line, past the plain stroke's edge.
            List<Sample> flat = Line(Vec2.Zero, V(300f, 0f), 60, t => 1f);
            Shaping sc = new Shaping { Scatter = 1.5f, Spacing = 0.8f };
            Path q = Brush.OutlineShaped(flat, Tip.Round(10f), sc, 1f, 0.2f);
            T.True(Tight(q).Height() > 20f, Tight(q).ToString());
            T.True(Tight(q).Height() < 10f + 2f * 15f + 1f, "within the scatter's reach: " + Tight(q));
            T.True(Loops(q) > 5);
            T.Eq(q, Brush.OutlineShaped(flat, Tip.Round(10f), sc, 1f, 0.2f), "deterministic");
            // Scatter on a continuous brush stamps dabs a quarter size apart.
            Path cont = Brush.OutlineShaped(flat, Tip.Round(10f), new Shaping { Scatter = 1f }, 1f, 0.2f);
            T.True(Tight(cont).Height() > 12f);
        }

        [Test]
        static void hostile_input_is_empty_or_bounded()
        {
            Shaping wild = new Shaping { TaperStart = float.NaN, TaperEnd = 1e9f, Spacing = -3f, Jitter = float.PositiveInfinity, Texture = float.NaN, Scatter = 1e9f };
            T.Eq(wild.Sanitized(), new Shaping { TaperStart = 0f, TaperEnd = 0.5f, Spacing = 0f, Jitter = 0f, Texture = 0f, Scatter = 2f });
            Shaping odd = wild;
            odd.Spacing = 1e-9f;
            odd.Jitter = 0.5f;
            Brush.OutlineShaped(Line(Vec2.Zero, V(10f, 0f), 3, t => 1f), Tip.Round(5f), odd, 1f, 1f);
            T.True(Brush.Outline(new Sample[0], Tip.Round(10f), 1f, 1f).IsEmpty());
            Sample[] nan = { new Sample(V(float.NaN, 0f), float.NaN) };
            T.True(Brush.Outline(nan, Tip.Round(10f), 1f, 1f).IsEmpty());
            T.True(Brush.Outline(Line(Vec2.Zero, V(10f, 0f), 3, t => 1f), Tip.Round(0f), 1f, 1f).IsEmpty());
            T.True(Brush.Outline(Line(Vec2.Zero, V(10f, 0f), 3, t => 1f), Tip.Round(float.PositiveInfinity), 1f, 1f).IsEmpty());
            // Huge strokes coarsen the grid instead of growing it (and may come out empty).
            List<Sample> far = Line(V(-1e7f, -1e7f), V(1e7f, 1e7f), 4, t => float.NaN);
            System.Diagnostics.Stopwatch t0 = System.Diagnostics.Stopwatch.StartNew();
            Brush.Outline(far, Tip.Round(3f), float.NaN, -1f);
            Brush.Outline(far, new Tip { Shape = TipShape.Square, Size = 1e6f, Angle = float.PositiveInfinity, Roundness = 0f }, 1f, 1f);
            T.True(t0.Elapsed.TotalSeconds < 20, "bounded work");
        }
    }
}
#endif
