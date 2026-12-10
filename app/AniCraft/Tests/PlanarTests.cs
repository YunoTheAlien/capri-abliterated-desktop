#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/planar_tests.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;
    using Item = CapriDesktop.AniCraft.Geom.Planar.Item;
    using Piece = CapriDesktop.AniCraft.Geom.Planar.Piece;
    using Merged = CapriDesktop.AniCraft.Geom.Planar.Merged;

    internal static class GeomPlanarTests
    {
        static Path Rect(float x, float y, float w, float h) { return Path.Rect(x, y, w, h); }

        static Item Fill(Path path, uint style) { return new Item(path, style, FillRule.NonZero, null); }

        static Item Stroked(Path path, uint? fill, uint stroke) { return new Item(path, fill, FillRule.NonZero, stroke); }

        // The area a filled path covers (subpaths' signed areas add up; holes wind the other way).
        static float Area(Path p)
        {
            float total = 0f;
            foreach (Polyline pl in p.Flatten(Affine.Identity, 0.01f))
            {
                int n = pl.Points.Count;
                float s = 0f;
                for (int i = 0; i < n; i++) s += pl.Points[i].Cross(pl.Points[(i + 1) % n]);
                total += s * 0.5f;
            }
            return Math.Abs(total);
        }

        static int Subpaths(Path p) { return p.Cmds.Count(c => c.Kind == PathKind.MoveTo); }

        static Merged Run(params Item[] items) { return Planar.Merge(items) ?? new Merged(); }

        static bool Near(float a, float b, float tol) { return Math.Abs(a - b) <= tol; }

        [Test]
        static void same_fills_that_overlap_become_one()
        {
            Path a = Rect(0f, 0f, 100f, 100f), b = Rect(50f, 50f, 100f, 100f);
            Merged m = Run(Fill(a, 1), Fill(b, 1));
            T.Eq(m.Fills.Count, 1, m.ToString());
            T.True(m.Strokes.Count == 0);
            T.True(Near(Area(m.Fills[0].Path), 17500f, 1f), Area(m.Fills[0].Path).ToString());
            T.Eq(m.Fills[0].Item, 1);
        }

        [Test]
        static void a_fill_on_top_cuts_the_one_below()
        {
            Path a = Rect(0f, 0f, 100f, 100f), b = Rect(50f, 50f, 100f, 100f);
            Merged m = Run(Fill(a, 1), Fill(b, 2));
            T.Eq(m.Fills.Count, 2, m.ToString());
            Piece rp = m.Fills.FirstOrDefault(p => p.Style == 1);
            Piece bp = m.Fills.FirstOrDefault(p => p.Style == 2);
            float red = rp != null ? Area(rp.Path) : 0f, blue = bp != null ? Area(bp.Path) : 0f;
            T.True(Near(red, 7500f, 1f), red.ToString());
            T.True(Near(blue, 10000f, 1f), blue.ToString());
        }

        [Test]
        static void a_fill_inside_another_colour_leaves_a_hole()
        {
            Path a = Rect(0f, 0f, 100f, 100f), b = Rect(25f, 25f, 50f, 50f);
            Merged m = Run(Fill(a, 1), Fill(b, 2));
            Piece bp = m.Fills.FirstOrDefault(p => p.Style == 1);
            Path big = bp != null ? bp.Path.Clone() : new Path();
            T.Eq(Subpaths(big), 2, "outline and hole");
            T.True(Near(Area(big), 7500f, 1f), Area(big).ToString());
            // The same colour inside just disappears into it.
            m = Run(Fill(a, 1), Fill(b, 1));
            T.Eq(m.Fills.Count, 1);
            T.Eq(Subpaths(m.Fills[0].Path), 1);
        }

        [Test]
        static void side_by_side_same_fills_are_one_rectangle_with_four_corners()
        {
            Path a = Rect(0f, 0f, 10f, 10f), b = Rect(10f, 0f, 10f, 10f);
            Merged m = Run(Fill(a, 1), Fill(b, 1));
            T.Eq(m.Fills.Count, 1, m.ToString());
            List<PathCmd> cmds = m.Fills[0].Path.Cmds;
            T.Eq(cmds.Count(c => c.Kind == PathKind.LineTo), 4, m.Fills[0].Path.ToString());
            T.True(Near(Area(m.Fills[0].Path), 200f, 0.01f));
        }

        [Test]
        static void a_line_across_a_fill_splits_it_and_stays_one_stroke()
        {
            Path a = Rect(0f, 0f, 100f, 100f);
            Path l = Path.Line(new Vec2(-20f, 50f), new Vec2(120f, 50f));
            Merged m = Run(Fill(a, 1), Stroked(l, null, 7));
            T.Eq(m.Fills.Count, 2, m.ToString());
            foreach (Piece f in m.Fills) T.True(Near(Area(f.Path), 5000f, 1f));
            T.Eq(m.Strokes.Count, 1, m.ToString());
            T.Eq(m.Strokes[0].Style, 7u);
            // A line that only pokes in does not split it.
            l = Path.Line(new Vec2(-20f, 50f), new Vec2(50f, 50f));
            m = Run(Fill(a, 1), Stroked(l, null, 7));
            T.Eq(m.Fills.Count, 1);
            T.True(Near(Area(m.Fills[0].Path), 10000f, 1f));
        }

        [Test]
        static void crossing_lines_cut_each_other()
        {
            Path a = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 100f)), b = Path.Line(new Vec2(100f, 0f), new Vec2(0f, 100f));
            Merged m = Run(Stroked(a, null, 1), Stroked(b, null, 1));
            T.True(m.Fills.Count == 0);
            T.Eq(m.Strokes.Count, 4, m.ToString());
        }

        [Test]
        static void a_stroked_rectangle_is_a_fill_and_four_sides()
        {
            Path r = Rect(0f, 0f, 40f, 30f);
            Merged m = Run(Stroked(r, 1u, 2));
            T.Eq(m.Fills.Count, 1);
            T.Eq(m.Strokes.Count, 4, "corners start new pieces: " + m);
            // A smooth outline is one piece, closed.
            Path o = Path.Ellipse(0f, 0f, 30f, 20f);
            m = Run(Stroked(o, 1u, 2));
            T.Eq(m.Fills.Count, 1);
            T.Eq(m.Strokes.Count, 1, m.ToString());
            List<PathCmd> cmds = m.Strokes[0].Path.Cmds;
            T.True(cmds.Count > 0 && cmds[cmds.Count - 1].Kind == PathKind.Close);
            T.Eq(cmds.Count(c => c.Kind == PathKind.CubicTo), 4, "the oval's own four curves");
        }

        [Test]
        static void a_fill_on_top_removes_the_stroke_under_it()
        {
            Path l = Path.Line(new Vec2(0f, 50f), new Vec2(100f, 50f));
            Path r = Rect(30f, 0f, 40f, 100f);
            Merged m = Run(Stroked(l, null, 1), Fill(r, 2));
            T.Eq(m.Fills.Count, 1);
            T.Eq(m.Strokes.Count, 2, "the line's two outside parts: " + m);
            List<float> lens = m.Strokes.Select(s => s.Path.Bounds().Width()).ToList();
            T.True(lens.All(w => Near(w, 30f, 0.01f)), string.Join(", ", lens.Select(x => x.ToString()).ToArray()));
        }

        static List<Item> Again(Merged first)
        {
            List<Item> items = first.Fills.Select(p => Fill(p.Path, p.Style)).ToList();
            items.AddRange(first.Strokes.Select(p => Stroked(p.Path, null, p.Style)));
            return items;
        }

        [Test]
        static void merging_the_result_again_changes_nothing()
        {
            Path r = Rect(0f, 0f, 60f, 60f);
            Path o = Path.Ellipse(60f, 60f, 30f, 30f);
            Merged first = Run(Stroked(r, 1u, 3), Stroked(o, 2u, 3));
            T.True(first.Fills.Count > 0 && first.Strokes.Count > 0);
            Merged again = Run(Again(first).ToArray());
            T.Eq(again.Fills.Count, first.Fills.Count, again.ToString());
            T.Eq(again.Strokes.Count, first.Strokes.Count, again.ToString());
            for (int i = 0; i < Math.Min(first.Fills.Count, again.Fills.Count); i++)
            {
                T.Eq(first.Fills[i].Style, again.Fills[i].Style);
                T.True(Near(Area(first.Fills[i].Path), Area(again.Fills[i].Path), 0.5f));
            }
        }

        static List<Vec2> Ends(Path p) { return p.Anchors().Select(a => a.Value).ToList(); }

        [Test]
        static void touching_ends_and_tiny_gaps_snap_together()
        {
            // Two lines whose ends are 0.1 apart join (and, meeting at a corner, stay two pieces).
            Path a = Path.Line(new Vec2(0f, 0f), new Vec2(50f, 0f)), b = Path.Line(new Vec2(50.1f, 0f), new Vec2(50.1f, 50f));
            Merged m = Run(Stroked(a, null, 1), Stroked(b, null, 1));
            T.Eq(m.Strokes.Count, 2);
            List<Vec2> e0 = Ends(m.Strokes[0].Path), e1 = Ends(m.Strokes[1].Path);
            bool shared = e0.Any(p => e1.Any(q => p.Distance(q) < 1e-4f));
            T.True(shared, m.ToString());
            // In line, they are one.
            Path c = Path.Line(new Vec2(50.1f, 0f), new Vec2(100f, 0f));
            m = Run(Stroked(a, null, 1), Stroked(c, null, 1));
            T.Eq(m.Strokes.Count, 1, m.ToString());
        }

        [Test]
        static void bad_input_never_panics()
        {
            Path p = new Path();
            p.MoveTo(new Vec2(float.NaN, 0f)).LineTo(new Vec2(1f, 1f)).CubicTo(new Vec2(float.PositiveInfinity, 0f), Vec2.Zero, Vec2.Zero).Close();
            Path empty = new Path();
            Path dot = Path.Line(Vec2.Zero, new Vec2(0.01f, 0f));
            Run(Fill(p, 1), Fill(empty, 1), Stroked(dot, 1u, 1), Stroked(p, null, 2));
            // The same shape twice is the shape once.
            Path r = Rect(0f, 0f, 10f, 10f);
            Merged m = Run(Stroked(r, 1u, 2), Stroked(r, 1u, 2));
            T.True(m.Fills.Count == 1 && m.Strokes.Count == 4, m.ToString());
        }

        [Test]
        static void overlapping_circles_union_to_the_exact_area()
        {
            // Two radius-50 circles 50 apart: the union is 2 pi r^2 minus the lens, r^2(2 pi/3 - sqrt 3/2).
            Path a = Path.Ellipse(0f, 0f, 50f, 50f), b = Path.Ellipse(50f, 0f, 50f, 50f);
            Merged m = Run(Fill(a, 1), Fill(b, 1));
            T.Eq(m.Fills.Count, 1, m.ToString());
            float r2 = 2500f;
            float lens = r2 * (2f * Rs.Pi / 3f - (float)Math.Sqrt(3.0) / 2f);
            // Path::ellipse is the usual four-cubic circle, a little over the true one.
            float want = 2f * Rs.Pi * r2 - lens;
            float got = Area(m.Fills[0].Path);
            T.True(Math.Abs(got - want) / want < 1e-3f, got + " vs " + want);
            // Stroked, the top circle covers the bottom one's outline inside it (as in Animate): the
            // bottom keeps a crescent, the top stays whole, and its outline is cut where they cross.
            m = Run(Stroked(a, 1u, 2), Stroked(b, 1u, 2));
            T.True(m.Fills.Count == 2 && m.Strokes.Count == 3, m.ToString());
            Piece tp = m.Fills.FirstOrDefault(p => p.Item == 1);
            float top = tp != null ? Area(tp.Path) : 0f;
            T.True(Math.Abs(top - Rs.Pi * r2) < 10f, top.ToString());
        }

        static bool AllFinite(Path p)
        {
            return p.Cmds.All(c =>
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                    case PathKind.LineTo: return c.P.IsFinite();
                    case PathKind.CubicTo: return c.A.IsFinite() && c.B.IsFinite() && c.P.IsFinite();
                }
                return true;
            });
        }

        static float Total(Merged m)
        {
            float s = 0f;
            foreach (Piece p in m.Fills) s += Area(p.Path);
            return s;
        }

        [Test]
        static void a_pile_of_shapes_merges_quickly_and_merges_again_to_the_same()
        {
            uint seed = 0x2545f491u;
            Func<float, float> rnd = n =>
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (float)(seed % 10000u) / 10000f * n;
            };
            List<Path> paths = new List<Path>();
            for (int i = 0; i < 120; i++)
            {
                float x = rnd(800f), y = rnd(600f), w = 5f + rnd(150f), h = 5f + rnd(150f);
                switch (i % 3)
                {
                    case 0: paths.Add(Path.Ellipse(x, y, w * 0.5f, h * 0.5f)); break;
                    case 1: paths.Add(Rect(x, y, w, h)); break;
                    default: paths.Add(Path.Line(new Vec2(x, y), new Vec2(x + w, y + h))); break;
                }
            }
            List<Item> items = paths.Select((p, i) => Stroked(p, i % 3 != 2 ? (uint?)(uint)(i % 4) : null, (uint)(i % 2))).ToList();
            System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
            Merged first = Planar.Merge(items) ?? new Merged();
            T.True(t.Elapsed.TotalSeconds < 5.0, "took " + t.Elapsed);
            T.True(first.Fills.Count > 0 && first.Strokes.Count > 0);
            foreach (Piece p in first.Fills.Concat(first.Strokes)) T.True(AllFinite(p.Path));
            Merged again = Planar.Merge(Again(first)) ?? new Merged();
            T.True(Math.Abs(Total(first) - Total(again)) / Total(first) < 1e-3f, Total(first) + " vs " + Total(again));
            T.Eq(again.Fills.Count, first.Fills.Count);
            T.Eq(again.Strokes.Count, first.Strokes.Count);
        }

        static Path Arc(float r)
        {
            Path p = new Path();
            float k = 0.5522848f * r;
            p.MoveTo(new Vec2(r, 0f)).CubicTo(new Vec2(r, k), new Vec2(k, r), new Vec2(0f, r));
            return p;
        }

        static Planar.Seg FirstSeg(Path p)
        {
            List<Planar.Seg> segs = Planar.Collect(new[] { Stroked(p, null, 1) });
            return segs != null && segs.Count > 0 ? segs[0] : null;
        }

        [Test]
        static void a_search_that_runs_out_of_steps_declines_the_merge()
        {
            // Two long arcs 0.3 apart (just outside SNAP) keep their boxes overlapping down to the
            // finest subdivision; when the crossing search runs out of steps, nothing is cut wrongly:
            // the merge declines (the engine then keeps the new shape whole).
            Path a = Arc(5000f), b = Arc(5000.3f);
            Planar.Seg sa = FirstSeg(a), sb = FirstSeg(b);
            if (sa == null || sb == null) T.Fail("no segments");
            T.True(Planar.Meet(sa, sb) == null, "the search should run out on these");
            T.True(Planar.Merge(new[] { Stroked(a, null, 1), Stroked(b, null, 1) }) == null);
            // Shorter arcs are searched to the end and merge (they don't cross).
            a = Arc(100f);
            b = Arc(100.3f);
            Merged m = Planar.Merge(new[] { Stroked(a, null, 1), Stroked(b, null, 1) });
            T.True(m != null && m.Strokes.Count == 2);
        }

        // ----- snapping within SNAP and cutting (ADR 0041) -----------------------------------------------

        [Test]
        static void anchors_within_snap_meet_at_their_midpoint()
        {
            // Issue #42 section 4: two ends 0.1 apart (a keyboard nudge's reach) become one point halfway.
            Path a = Path.Line(new Vec2(0f, 0f), new Vec2(50f, 0f));
            Path b = Path.Line(new Vec2(50.1f, 0.1f), new Vec2(50.1f, 50f));
            Merged m = Run(Stroked(a, null, 1), Stroked(b, null, 1));
            T.Eq(m.Strokes.Count, 2, m.ToString());
            Vec2 mid = new Vec2(50.05f, 0.05f);
            foreach (Piece s in m.Strokes) T.True(Ends(s.Path).Any(p => p.Distance(mid) < 1e-4f), s.Path.ToString());
            // A fill corner and a line end too: the corner moves halfway, so the outline stays closed.
            Path r = Rect(0f, 0f, 10f, 10f);
            Path l = Path.Line(new Vec2(10.12f, 10f), new Vec2(30f, 30f));
            m = Run(Fill(r, 1), Stroked(l, null, 2));
            Vec2 corner = new Vec2(10.06f, 10f);
            T.True(m.Fills.Any(f => Ends(f.Path).Any(p => p.Distance(corner) < 1e-4f)), m.ToString());
            T.True(m.Strokes.Any(s => Ends(s.Path).Any(p => p.Distance(corner) < 1e-4f)), m.ToString());
        }

        [Test]
        static void an_end_near_a_line_goes_onto_it_and_the_line_stays_straight()
        {
            // Issue #42 section 4: "an anchor point snaps to a line without modifying it".
            Path a = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 0f));
            Path b = Path.Line(new Vec2(40f, 0.15f), new Vec2(40f, 60f));
            Merged m = Run(Stroked(a, null, 1), Stroked(b, null, 1));
            // The long line is cut where the other meets it (a T), and every piece stays on y = 0.
            List<Piece> flat = m.Strokes.Where(s => Ends(s.Path).All(p => Math.Abs(p.Y) < 1e-4f)).ToList();
            T.Eq(flat.Count, 2, m.ToString());
            T.True(m.Strokes.Any(s => Ends(s.Path).Any(p => p.Distance(new Vec2(40f, 0f)) < 1e-4f) && Ends(s.Path).Any(p => p.Y > 59f)), "the end moved onto the line: " + m);
        }

        static float Len(Path p)
        {
            float s = 0f;
            foreach (Polyline pl in p.Flatten(Affine.Identity, 0.01f))
                for (int i = 0; i + 1 < pl.Points.Count; i++) s += pl.Points[i].Distance(pl.Points[i + 1]);
            return s;
        }

        [Test]
        static void a_cutter_splits_fills_and_strokes_and_the_parts_add_up()
        {
            Path r = Rect(0f, 0f, 100f, 80f);
            Path marquee = Rect(60f, -10f, 100f, 50f);
            Merged m = Planar.MergeCut(new[] { Stroked(r, 1u, 2) }, marquee) ?? new Merged();
            // The fill in two: 40 x 40 inside (the marquee is x 60-160, y -10-40), the rest outside,
            // adding up to the whole.
            float inside = 0f, outside = 0f;
            foreach (Piece p in m.Fills) { if (p.Inside) inside += Area(p.Path); else outside += Area(p.Path); }
            T.True(Near(inside, 40f * 40f, 0.5f), inside.ToString());
            T.True(Near(inside + outside, 8000f, 0.5f), (inside + outside).ToString());
            T.True(m.Fills.All(p => p.Style == 1));
            // Nothing of the marquee comes out: only the rectangle's own sides, cut where it crosses
            // them (the top and the right side are cut there).
            float total = 0f, inner = 0f;
            foreach (Piece s in m.Strokes) { total += Len(s.Path); if (s.Inside) inner += Len(s.Path); }
            T.True(Near(total, 360f, 0.05f), total.ToString());
            T.True(Near(inner, 40f + 40f, 0.05f), "the top's right 40 and the right side's upper 40: " + inner);
            T.True(m.Strokes.All(s => s.Style == 2));
            // Without a cutter nothing is inside.
            T.True(Run(Stroked(r, 1u, 2)).Fills.All(p => !p.Inside));
        }

        [Test]
        static void a_cutter_over_a_curve_cuts_exact_pieces()
        {
            Path c = Path.Ellipse(0f, 0f, 50f, 50f);
            Path marquee = Rect(-100f, -100f, 100f, 100f);
            Merged m = Planar.MergeCut(new[] { Fill(c, 1) }, marquee) ?? new Merged();
            float inside = 0f, all = 0f;
            foreach (Piece p in m.Fills) { all += Area(p.Path); if (p.Inside) inside += Area(p.Path); }
            // A quarter of the disc, to within the ellipse's Bezier approximation.
            T.True(Near(inside * 4f, all, 1f), inside + " of " + all);
            T.Eq(m.Fills.Count, 2);
        }

        // ----- union and intersection (ADR 0080) --------------------------------------------------------

        static KeyValuePair<Path, FillRule> NZ(Path p) { return new KeyValuePair<Path, FillRule>(p, FillRule.NonZero); }

        // Two overlapping squares: the union covers 10^2 + 10^2 - 5*5, and the even-odd area of the
        // joined path agrees (no overlapping loops).
        [Test]
        static void union_of_overlapping_squares()
        {
            Path a = Rect(0f, 0f, 10f, 10f), b = Rect(5f, 5f, 10f, 10f);
            Path u = Planar.Union(new[] { NZ(a), NZ(b) });
            T.True(u != null, "merges");
            T.True(Math.Abs(Area(u) - 175f) < 0.05f, Area(u).ToString());
            T.True(u.Contains(new Vec2(12f, 12f), Affine.Identity, FillRule.EvenOdd));
            T.True(u.Contains(new Vec2(7f, 7f), Affine.Identity, FillRule.EvenOdd), "the overlap is covered once");
            T.True(!u.Contains(new Vec2(12f, 2f), Affine.Identity, FillRule.EvenOdd));
            Path none = Planar.Union(new KeyValuePair<Path, FillRule>[0]);
            T.True(none != null && none.IsEmpty(), "nothing to merge");
        }

        // A bar across a square keeps only the part inside it; a disc inside a square with a hole
        // loses the hole.
        [Test]
        static void intersect_clips_to_the_region()
        {
            Path bar = Rect(-20f, 4f, 60f, 2f);
            Path square = Rect(0f, 0f, 10f, 10f);
            Path clipped = Planar.Intersect(bar, FillRule.NonZero, square);
            T.True(clipped != null, "merges");
            T.True(Math.Abs(Area(clipped) - 20f) < 0.05f, Area(clipped).ToString());
            // Nothing in common.
            Path far = Rect(100f, 100f, 5f, 5f);
            Path nothing = Planar.Intersect(far, FillRule.NonZero, square);
            T.True(nothing != null && nothing.IsEmpty());
            // A ring (square with a square hole, even-odd) clipping a square that covers it all.
            Path ring = Rect(0f, 0f, 30f, 30f);
            ring.Cmds.AddRange(Rect(10f, 10f, 10f, 10f).Cmds);
            Path cover = Rect(-5f, -5f, 40f, 40f);
            Path inside = Planar.Intersect(cover, FillRule.NonZero, ring);
            T.True(inside != null, "merges");
            T.True(Math.Abs(Area(inside) - 800f) < 0.1f, Area(inside).ToString());
            T.True(!inside.Contains(new Vec2(15f, 15f), Affine.Identity, FillRule.EvenOdd), "the hole stays empty");
            // A circle's quarter: exact to the curve.
            Path disc = Path.Ellipse(0f, 0f, 10f, 10f);
            Path quarter = Planar.Intersect(disc, FillRule.NonZero, Rect(0f, 0f, 20f, 20f));
            T.True(quarter != null, "merges");
            float want = Rs.Pi * 100f / 4f;
            T.True(Math.Abs(Area(quarter) - want) < want * 0.002f, Area(quarter) + " vs " + want);
        }

        static double Lo(double[] s) { return Rs.Min(s[0], s[1]); }
        static double Hi(double[] s) { return Rs.Max(s[0], s[1]); }
        static string Show(List<double[]> sp) { return string.Join(", ", sp.Select(s => "[" + s[0] + ", " + s[1] + "]").ToArray()); }

        [Test]
        static void stroke_pieces_say_which_stretch_of_their_path_they_run_along()
        {
            // A line from x 0 to 100, crossed by another at x 30 (crossings start new pieces): its two
            // pieces run along positions 1.0..1.3 and 1.3..2.0 (command 1 draws it).
            Path a = Path.Line(new Vec2(0f, 0f), new Vec2(100f, 0f));
            Path b = Path.Line(new Vec2(30f, -50f), new Vec2(30f, 50f));
            Merged m = Run(Stroked(a, null, 1), Stroked(b, null, 2));
            List<double[]> spans = m.Strokes.Where(p => p.Item == 0).SelectMany(p => p.Spans).ToList();
            spans = spans.OrderBy(s => Lo(s)).ToList();
            T.Eq(spans.Count, 2, m.ToString());
            T.True(Math.Abs(Lo(spans[0]) - 1.0) < 1e-6 && Math.Abs(Hi(spans[0]) - 1.3) < 1e-3, Show(spans));
            T.True(Math.Abs(Lo(spans[1]) - 1.3) < 1e-3 && Math.Abs(Hi(spans[1]) - 2.0) < 1e-6, Show(spans));
            // A polyline uncut keeps one span over all its segments, and fills carry none.
            Path z = new Path();
            z.MoveTo(new Vec2(0f, 0f));
            z.LineTo(new Vec2(50f, 0f));
            z.CubicTo(new Vec2(70f, 0f), new Vec2(90f, 5f), new Vec2(100f, 20f));
            Path r = Rect(200f, 0f, 10f, 10f);
            m = Run(Stroked(z, null, 1), Fill(r, 3));
            T.Eq(m.Strokes.Count, 1);
            List<double[]> sp = m.Strokes[0].Spans;
            T.Eq(sp.Count, 1, Show(sp));
            T.True(Math.Abs(Lo(sp[0]) - 1.0) < 1e-9 && Math.Abs(Hi(sp[0]) - 3.0) < 1e-9, Show(sp));
            T.True(m.Fills.All(f => f.Spans.Count == 0));
        }
    }
}
#endif
