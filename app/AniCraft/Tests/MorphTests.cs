#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/morph.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomMorphTests
    {
        static bool Close(Vec2 a, Vec2 b) { return a.Distance(b) < 1e-3f; }
        static Vec2 V(float x, float y) { return new Vec2(x, y); }
        static KeyValuePair<Vec2, Vec2> H(Vec2 p, Vec2 q) { return new KeyValuePair<Vec2, Vec2>(p, q); }

        static Path Joined(params Path[] parts)
        {
            Path p = new Path();
            foreach (Path q in parts) p.Cmds.AddRange(q.Cmds);
            return p;
        }

        [Test]
        static void ends_reproduce_the_original_shapes()
        {
            Path a = Path.Rect(0f, 0f, 100f, 100f);
            Path b = Path.Ellipse(200f, 50f, 40f, 40f);
            Path x, y;
            T.True(Morph.Compatible(a, b, out x, out y));
            T.Eq(x.Cmds.Count, y.Cmds.Count);
            // Same geometry as the originals (only re-parametrized): the bounds and inside tests agree.
            foreach (Path[] oc in new[] { new[] { a, x }, new[] { b, y } })
            {
                Rect ob = oc[0].Bounds(), cb = oc[1].Bounds();
                T.True(Close(ob.Min, cb.Min) && Close(ob.Max, cb.Max), ob + " " + cb);
                foreach (Vec2 p in new[] { V(50f, 50f), V(200f, 50f), V(150f, 150f), V(230f, 50f) })
                    T.Eq(oc[0].Contains(p, Affine.Identity, FillRule.NonZero), oc[1].Contains(p, Affine.Identity, FillRule.NonZero), p.ToString());
            }
            T.Eq(Morph.Shape(a, b, 0f), x);
            T.Eq(Morph.Shape(a, b, 1f), y);
        }

        [Test]
        static void halfway_is_in_between_and_does_not_twist()
        {
            // A square and the same square drawn from another corner, the other way round.
            Path a = Path.Rect(0f, 0f, 10f, 10f);
            Path b = new Path();
            b.MoveTo(V(10f, 10f)).LineTo(V(10f, 0f)).LineTo(V(0f, 0f)).LineTo(V(0f, 10f)).Close();
            Path mid = Morph.Shape(a, b, 0.5f);
            // Aligned and same winding: the halfway shape is the square itself, not a collapsed bow tie.
            Rect bb = mid.Bounds();
            T.True(Close(bb.Min, V(0f, 0f)) && Close(bb.Max, V(10f, 10f)), bb.ToString());
            T.True(mid.Contains(V(5f, 5f), Affine.Identity, FillRule.NonZero));
            // A move: halfway between two distant circles is a circle in the middle.
            Path m = Morph.Shape(Path.Ellipse(0f, 0f, 10f, 10f), Path.Ellipse(100f, 0f, 10f, 10f), 0.5f);
            T.True(Close(m.Bounds().Center(), V(50f, 0f)));
        }

        [Test]
        static void different_subpath_counts_grow_and_shrink()
        {
            // One square to two squares: the second grows from a point.
            Path a = Path.Rect(0f, 0f, 10f, 10f);
            Path b = Joined(Path.Rect(0f, 0f, 10f, 10f), Path.Rect(50f, 0f, 4f, 4f));
            Path x, y;
            T.True(Morph.Compatible(a, b, out x, out y));
            T.Eq(x.Cmds.Count(c => c.Kind == PathKind.MoveTo), 2);
            T.Eq(x.Cmds.Count, y.Cmds.Count);
            Rect end = Morph.Shape(a, b, 1f).Bounds();
            T.True(Close(end.Min, b.Bounds().Min) && Close(end.Max, b.Bounds().Max), end.ToString());
            // Open paths, a quadratic and empty input.
            Path line = new Path();
            line.MoveTo(V(0f, 0f)).QuadTo(V(5f, 10f), V(10f, 0f));
            T.True(Morph.Shape(line, a, 0.5f) != null);
            T.True(!Morph.Compatible(new Path(), a, out x, out y));
        }

        // Unsigned area of a path's single flattened outline.
        static float FlatArea(Path p)
        {
            List<Vec2> pts = p.Flatten(Affine.Identity, 0.05f)[0].Points;
            float a = 0f;
            for (int i = 0; i < pts.Count; i++) a += pts[i].Cross(pts[(i + 1) % pts.Count]);
            return Math.Abs(a * 0.5f);
        }

        static List<Vec2> AnchorsOf(Path p) { return p.Cmds.Where(c => c.Kind != PathKind.Close).Select(c => c.P).ToList(); }

        [Test]
        static void a_hinted_corner_lands_where_asked()
        {
            // A square into a circle: the top-left corner must become the circle's bottom point.
            Path a = Path.Rect(0f, 0f, 100f, 100f);
            Path b = Path.Ellipse(250f, 50f, 50f, 50f);
            Vec2 corner = V(0f, 0f), bottom = V(250f, 100f);
            // Without the hint the corner goes somewhere else (the nearest-anchors alignment).
            Path x0, y0;
            T.True(Morph.Compatible(a, b, out x0, out y0));
            int k0 = AnchorsOf(x0).FindIndex(p => Close(p, corner));
            T.True(k0 >= 0 && !Close(AnchorsOf(y0)[k0], bottom));
            Path x, y;
            T.True(Morph.CompatibleHinted(a, b, new[] { H(corner, bottom) }, out x, out y));
            T.Eq(x.Cmds.Count, y.Cmds.Count);
            List<Vec2> ax = AnchorsOf(x), ay = AnchorsOf(y);
            int k = ax.FindIndex(p => Close(p, corner));
            T.True(k >= 0 && Close(ay[k], bottom), k >= 0 ? ay[k].ToString() : "no corner");
            // Halfway, the corner's point is halfway along its way.
            Path mid = Morph.ShapeHinted(a, b, new[] { H(corner, bottom) }, 0.5f);
            T.True(Close(AnchorsOf(mid)[k], corner.Lerp(bottom, 0.5f)));
            // Natural hints (corners to the matching points of the circle, some a hair off its
            // anchors so one side has a tiny piece): points correspond by length along each piece,
            // so the in-between shape stays full instead of folding (count-based splitting gives
            // 8,100 to 8,600 here; a perfect blend about 8,950).
            float r = 50f;
            Func<float, Vec2> on = deg => V(250f + r * Rs.Cos(Rs.ToRadians(deg)), 50f + r * Rs.Sin(Rs.ToRadians(deg)));
            KeyValuePair<Vec2, Vec2>[][] cases =
            {
                new[] { H(V(100f, 0f), on(-45f)) },
                new[] { H(V(100f, 0f), on(-44f)) },
                new[] { H(V(100f, 0f), on(-45f)), H(V(0f, 100f), on(135.8f)) },
                new[] { H(V(100f, 30f), on(-20f)), H(V(0f, 0f), on(-135f)) },
            };
            foreach (KeyValuePair<Vec2, Vec2>[] hints in cases)
            {
                float area = FlatArea(Morph.ShapeHinted(a, b, hints, 0.5f));
                T.True(area > 8800f, string.Join(", ", hints) + " " + area);
            }
            // The ends are still the original shapes.
            foreach (Path[] oc in new[] { new[] { a, x }, new[] { b, y } })
            {
                Rect ob = oc[0].Bounds(), cb = oc[1].Bounds();
                T.True(Close(ob.Min, cb.Min) && Close(ob.Max, cb.Max), ob + " " + cb);
            }
        }

        [Test]
        static void several_hints_meet_in_order_and_crossing_ones_drop()
        {
            Path a = Path.Rect(0f, 0f, 100f, 100f);
            Path b = Path.Ellipse(250f, 50f, 50f, 50f);
            // Two hints between corners: a point on an edge (not an anchor) to one off the axes.
            Vec2 edge = V(100f, 30f);
            Vec2 off = V(250f + 50f * 0.6f, 50f - 50f * 0.8f);
            KeyValuePair<Vec2, Vec2>[] hints = { H(V(0f, 0f), V(250f, 100f)), H(edge, off) };
            Path x, y;
            T.True(Morph.CompatibleHinted(a, b, hints, out x, out y));
            List<Vec2> ax = AnchorsOf(x), ay = AnchorsOf(y);
            foreach (KeyValuePair<Vec2, Vec2> h in hints)
            {
                int k = ax.FindIndex(v => v.Distance(h.Key) < 1e-2f);
                T.True(k >= 0 && ay[k].Distance(h.Value) < 1e-2f, h.Key + " -> " + (k >= 0 ? ay[k].ToString() : "none") + ", wanted " + h.Value);
            }
            // Three hints where the third crosses the second: one of the crossing pair is dropped,
            // and the morph still pairs every segment.
            KeyValuePair<Vec2, Vec2>[] crossing =
            {
                H(V(0f, 0f), V(200f, 50f)),
                H(V(100f, 0f), V(300f, 50f)),
                H(V(100f, 100f), V(250f, 100f)),
                H(V(0f, 100f), V(250f, 0f)),
            };
            T.True(Morph.CompatibleHinted(a, b, crossing, out x, out y));
            T.Eq(x.Cmds.Count, y.Cmds.Count);
            ax = AnchorsOf(x);
            ay = AnchorsOf(y);
            int met = crossing.Count(h => { int k = ax.FindIndex(v => Close(v, h.Key)); return k >= 0 && Close(ay[k], h.Value); });
            T.True(met >= 2 && met <= 3, met.ToString());
            // No hints is exactly the unhinted morph.
            Path hx, hy, cx, cy;
            T.True(Morph.CompatibleHinted(a, b, new KeyValuePair<Vec2, Vec2>[0], out hx, out hy));
            T.True(Morph.Compatible(a, b, out cx, out cy));
            T.True(hx.Equals(cx) && hy.Equals(cy));
        }

        [Test]
        static void a_hint_decides_which_subpaths_pair()
        {
            // A big square left and a small one right, into the same two swapped over: by size the
            // big one stays big; a hint from the big square to the small one makes it shrink.
            Path a = Joined(Path.Rect(0f, 0f, 40f, 40f), Path.Rect(100f, 0f, 10f, 10f));
            Path b = Joined(Path.Rect(0f, 0f, 10f, 10f), Path.Rect(100f, 0f, 40f, 40f));
            Path mid = Morph.Shape(a, b, 0.5f);
            // By size the big one travels right: halfway it is at x 50..90.
            T.True(!mid.Contains(V(20f, 20f), Affine.Identity, FillRule.NonZero));
            T.True(mid.Contains(V(70f, 20f), Affine.Identity, FillRule.NonZero));
            KeyValuePair<Vec2, Vec2>[] zero = { H(V(0f, 0f), V(0f, 0f)) };
            Path hinted = Morph.ShapeHinted(a, b, zero, 0.5f);
            // Each square now stays on its side and changes size in place.
            Path x, y;
            T.True(Morph.CompatibleHinted(a, b, zero, out x, out y));
            T.True(Close(AnchorsOf(x)[0], V(0f, 0f)) && Close(AnchorsOf(y)[0], V(0f, 0f)));
            T.True(hinted.Contains(V(20f, 20f), Affine.Identity, FillRule.NonZero));
            // Open paths take hints too, and a hint on an end point is fine.
            Path l1 = new Path();
            l1.MoveTo(V(0f, 0f)).LineTo(V(100f, 0f));
            Path l2 = new Path();
            l2.MoveTo(V(0f, 50f)).LineTo(V(50f, 80f)).LineTo(V(100f, 50f));
            T.True(Morph.CompatibleHinted(l1, l2, new[] { H(V(25f, 0f), V(50f, 80f)), H(V(0f, 0f), V(0f, 50f)) }, out x, out y));
            int k = AnchorsOf(x).FindIndex(v => Close(v, V(25f, 0f)));
            T.True(k >= 0 && Close(AnchorsOf(y)[k], V(50f, 80f)));
        }

        [Test]
        static void chain_joins_pieces_that_meet_into_outlines()
        {
            // A triangle's sides, out of order, one drawn backwards and one a hair off its corner,
            // plus a stray line and a closed square: the sides become one closed outline.
            Vec2 p = V(0f, 0f), q = V(10f, 0f), r = V(5f, 8f);
            Path all = Joined(Path.Line(q, r), Path.Line(V(0.05f, 0f), q), Path.Line(p, r), Path.Line(V(50f, 50f), V(60f, 50f)), Path.Rect(100f, 0f, 5f, 5f));
            Path joined = Morph.Chain(all, 0.2f);
            List<Morph.MSub> subs = Morph.Subpaths(joined);
            T.Eq(subs.Count, 3, string.Join(", ", subs));
            Morph.MSub tri = subs.First(s => s.Segs.Count == 3);
            T.True(tri.Closed);
            List<Vec2> corners = Morph.Anchors(tri);
            foreach (Vec2 c in new[] { q, r }) T.True(corners.Any(a => Close(a, c)), c + " in " + string.Join(", ", corners));
            T.True(corners.Any(a => a.Distance(p) < 0.1f));
            T.True(subs.Any(s => !s.Closed && s.Segs.Count == 1), "the stray line stays open");
            T.True(subs.Any(s => s.Closed && s.Segs.Count == 4), "the square passes through");
            // The joined triangle morphs like the filled one.
            T.True(Morph.Shape(joined, Path.Ellipse(0f, 0f, 5f, 5f), 0.5f) != null);
            T.True(Morph.Chain(new Path(), 0.2f).Cmds.Count == 0);
        }

        [Test]
        static void chain_leaves_a_junction_of_three_or_more_runs_unjoined()
        {
            // A square ABCD with a diagonal BD of the same style, in the order AB, BD, BC, CD, DA.
            // Three runs meet at B and at D: which one continues the line there is a guess, and a
            // wrong guess (AB -> BD) folds the square's sides into an open zigzag. Nothing is joined
            // through B or D; the corners where just two runs meet (A, C) still join.
            Vec2 a = V(0f, 0f), b = V(10f, 0f), c = V(10f, 10f), d = V(0f, 10f);
            Path p = new Path();
            foreach (Vec2[] run in new[] { new[] { a, b }, new[] { b, d }, new[] { b, c }, new[] { c, d }, new[] { d, a } }) p.MoveTo(run[0]).LineTo(run[1]);
            List<Morph.MSub> subs = Morph.Subpaths(Morph.Chain(p, 0.01f));
            T.Eq(subs.Sum(s => s.Segs.Count), 5, "no segment is lost");
            // DA + AB, BC + CD, and the diagonal alone.
            List<int> lens = subs.Select(s => s.Segs.Count).OrderBy(n => n).ToList();
            T.SeqEq(lens, new List<int> { 1, 2, 2 }, string.Join(", ", subs));
            foreach (Morph.MSub s in subs)
            {
                List<Vec2> pts = Morph.Anchors(s);
                // No run passes through B or D: they are only ever an end.
                foreach (Vec2 q in pts.Skip(1).Take(Math.Max(pts.Count - 2, 0)))
                    T.True(!Close(q, b) && !Close(q, d), "joined through a junction: " + string.Join(", ", pts));
            }
            // A triangle with a spur at A: the triangle still closes, the spur stays apart.
            p = new Path();
            foreach (Vec2[] run in new[] { new[] { a, b }, new[] { b, c }, new[] { c, a }, new[] { a, d } }) p.MoveTo(run[0]).LineTo(run[1]);
            subs = Morph.Subpaths(Morph.Chain(p, 0.01f));
            T.Eq(subs.Count, 2, string.Join(", ", subs));
            T.True(subs.Any(s => s.Closed && s.Segs.Count == 3), "the triangle closes: " + string.Join(", ", subs));
            T.True(subs.Any(s => !s.Closed && s.Segs.Count == 1), "the spur stays apart: " + string.Join(", ", subs));
        }

        [Test]
        static void nearest_point_snaps_to_the_outline()
        {
            Path sq = Path.Rect(0f, 0f, 100f, 100f);
            Vec2 q;
            float d;
            T.True(Morph.NearestPoint(sq, V(50f, 40f), out q, out d));
            T.True(Close(q, V(50f, 0f)) && Math.Abs(d - 40f) < 1e-3f, q + " " + d);
            Path c = Path.Ellipse(0f, 0f, 10f, 10f);
            T.True(Morph.NearestPoint(c, V(30f, 0f), out q, out d));
            T.True(q.Distance(V(10f, 0f)) < 1e-2f && Math.Abs(d - 20f) < 1e-2f);
            T.True(!Morph.NearestPoint(new Path(), V(0f, 0f), out q, out d));
            T.True(!Morph.NearestPoint(sq, V(float.NaN, 0f), out q, out d));
            // Junk hints never panic.
            KeyValuePair<Vec2, Vec2>[] junk = { H(V(float.PositiveInfinity, 0f), V(0f, 0f)), H(V(1e30f, -1e30f), V(-1e30f, 1e30f)) };
            Path x, y;
            T.True(Morph.CompatibleHinted(sq, c, junk, out x, out y));
        }

        [Test]
        static void huge_paths_stay_bounded()
        {
            Path big = new Path();
            big.MoveTo(V(0f, 0f));
            for (int i = 1; i < 6000; i++) big.LineTo(V(i, i % 7));
            big.Close();
            Path small = Path.Rect(0f, 0f, 1f, 1f);
            System.Diagnostics.Stopwatch t0 = System.Diagnostics.Stopwatch.StartNew();
            Path r = Morph.Shape(small, big, 0.5f);
            T.True(r == null || r.Cmds.All(c => c.Kind != PathKind.LineTo));
            T.True(t0.Elapsed.TotalSeconds < 2.0, t0.Elapsed.ToString());
        }

        [Test]
        static void chaining_many_disconnected_runs_stays_cheap_and_correct()
        {
            // Many separate open runs, with one chain of three pieces among them (the middle one
            // drawn backwards): a scan per run would be quadratic.
            int n = 100000;
            Path p = new Path();
            for (int i = 0; i < n; i++)
            {
                float x = i * 10f;
                p.MoveTo(V(x, 0f)).LineTo(V(x + 1f, 0f));
            }
            p.MoveTo(V(0f, 5f)).LineTo(V(1f, 5f));
            p.MoveTo(V(2f, 5f)).LineTo(V(1f, 5f));
            p.MoveTo(V(2f, 5f)).LineTo(V(3f, 5f));
            long steps;
            Path c = Morph.ChainCounted(p, 0.01f, out steps);
            T.True(steps <= 100L * n, steps + " steps");
            List<Morph.MSub> subs = Morph.Subpaths(c);
            T.Eq(subs.Count, n + 1);
            T.Eq(subs.Count(s => s.Segs.Count == 3), 1);
            T.True(subs.All(s => !s.Closed));
        }

        [Test]
        static void chaining_runs_crowded_into_one_cell_stays_bounded()
        {
            // Every run starts and ends inside one cell of a large tolerance, and none touches
            // another run's end exactly: lookups would each scan the whole cell.
            int n = 20000;
            Path p = new Path();
            for (int i = 0; i < n; i++)
            {
                float y = i * 1e-4f;
                p.MoveTo(V(0f, y)).LineTo(V(0.5f, y));
            }
            long steps;
            Path c = Morph.ChainCounted(p, 1000f, out steps);
            T.True(steps <= 200L * n, steps + " steps");
            List<Morph.MSub> subs = Morph.Subpaths(c);
            // No segment is lost, whichever joins were made.
            T.Eq(subs.Sum(s => s.Segs.Count), n);
        }

        [Test]
        static void chaining_a_long_chain_does_not_rescan_taken_runs()
        {
            // A long chain taken run by run, then many disconnected runs looked up after it: runs
            // already taken must not be rescanned by every later lookup.
            int n = 20000;
            Path p = new Path();
            for (int i = 0; i < n; i++)
            {
                float x = i;
                p.MoveTo(V(x, 0f)).LineTo(V(x + 1f, 0f));
            }
            for (int i = 0; i < n; i++)
            {
                float y = 10f + i * 5f;
                p.MoveTo(V(-100f, y)).LineTo(V(-99f, y));
            }
            long steps;
            Path c = Morph.ChainCounted(p, 0.01f, out steps);
            T.True(steps <= 200L * n, steps + " steps");
            List<Morph.MSub> subs = Morph.Subpaths(c);
            T.Eq(subs.Count, n + 1);
            T.Eq(subs.Count(s => s.Segs.Count == n), 1);
        }
    }
}
#endif
