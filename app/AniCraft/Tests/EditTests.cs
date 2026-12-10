#if CHECKS
// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/edit.rs tests at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapriDesktop.AniCraft.Tests
{
    using CapriDesktop.AniCraft.Geom;

    internal static class GeomEditTests
    {
        static Path CubicPath()
        {
            return new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(10f, 20f), new Vec2(30f, 20f), new Vec2(40f, 0f)).LineTo(new Vec2(40f, -20f));
        }

        // Nearest distance from `pt` to the polyline `set`.
        internal static float Near(Vec2 pt, IList<Vec2> set)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i + 1 < set.Count; i++) best = Rs.Min(best, Geo.SegmentDistance(pt, set[i], set[i + 1]));
            return best;
        }

        [Test]
        static void bending_carries_the_grabbed_point_and_keeps_the_ends()
        {
            foreach (float t in new[] { 0.2f, 0.5f, 0.7f })
            {
                Path q = CubicPath();
                Vec2 before = q.SegmentPoint(1, t).Value;
                Vec2 d = new Vec2(3f, -7f);
                T.True(q.BendSegment(1, t, d));
                T.True(q.SegmentPoint(1, t).Value.Distance(before + d) < 1e-3f, "t " + t);
                T.Eq(q.Point(0, Path.Anchor), (Vec2?)new Vec2(0f, 0f));
                T.Eq(q.Point(1, Path.Anchor), (Vec2?)new Vec2(40f, 0f));
            }
            // Grabbed off-centre, a straight edge still bends into an even arc: its two handles
            // move alike, so the bulge is in the middle, not beside the grab (#186).
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(90f, 0f));
            T.True(p.BendSegment(1, 0.2f, new Vec2(0f, 12f)));
            Vec2 c1 = p.Point(1, Path.C1).Value, c2 = p.Point(1, Path.C2).Value;
            T.True(Math.Abs(c1.Y - c2.Y) < 1e-3f && c1.Y > 12f, "both handles moved alike: " + c1 + " " + c2);
            Vec2 a = p.SegmentPoint(1, 0.25f).Value, b = p.SegmentPoint(1, 0.75f).Value;
            T.True(Math.Abs(a.Y - b.Y) < 1e-3f && Math.Abs(a.X + b.X - 90f) < 1e-3f, "the arc is the same on both sides: " + a + " " + b);
            // Right at an end the handles stay within reach.
            p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(90f, 0f));
            T.True(p.BendSegment(1, 0.001f, new Vec2(0f, 10f)));
            T.True(p.Point(1, Path.C1).Value.Y < 46f);
            // A line bends into a curve.
            p = CubicPath();
            T.True(p.BendSegment(2, 0.5f, new Vec2(10f, 0f)));
            T.True(p.Cmds[2].Kind == PathKind.CubicTo);
            T.True(p.SegmentPoint(2, 0.5f).Value.Distance(new Vec2(50f, -10f)) < 1e-3f);
            T.True(!p.BendSegment(0, 0.5f, new Vec2(1f, 0f)), "a move is no segment");
            T.True(!p.BendSegment(1, float.NaN, new Vec2(1f, 0f)));
        }

        [Test]
        static void moving_an_anchor_takes_its_handles()
        {
            Path p = CubicPath();
            p.ToCubic(2);
            Vec2 h = p.Point(2, Path.C1).Value;
            T.True(p.MoveAnchor(1, new Vec2(5f, 5f)));
            T.Eq(p.Point(1, Path.Anchor), (Vec2?)new Vec2(45f, 5f));
            T.Eq(p.Point(1, Path.C2), (Vec2?)new Vec2(35f, 25f), "in-handle");
            T.Eq(p.Point(2, Path.C1), (Vec2?)(h + new Vec2(5f, 5f)), "out-handle");
            T.Eq(p.Point(1, Path.C1), (Vec2?)new Vec2(10f, 20f), "the previous anchor's handle stays");
            T.True(!p.MoveAnchor(1, new Vec2(float.NaN, 0f)));
        }

        [Test]
        static void addressing()
        {
            Path p = CubicPath();
            T.Eq(p.Anchors().Count, 3);
            T.Eq(p.Point(1, Path.C2), (Vec2?)new Vec2(30f, 20f));
            T.Eq(p.Point(2, Path.C1), (Vec2?)null);
            T.Eq(p.SegmentStart(2), (Vec2?)new Vec2(40f, 0f));
            Path q = p.Clone();
            T.True(q.SetPoint(1, Path.C1, new Vec2(5f, 5f)));
            T.True(!q.SetPoint(0, Path.C1, new Vec2(5f, 5f)));
            T.True(!q.SetPoint(1, Path.Anchor, new Vec2(float.NaN, 0f)));
        }

        [Test]
        static void split_keeps_the_curve()
        {
            Path p = CubicPath();
            Path q = p.Clone();
            T.True(q.SplitSegment(1, 0.3f));
            T.Eq(q.Anchors().Count, 4);
            // the new anchor lies on the original curve
            Vec2 on = p.SegmentPoint(1, 0.3f).Value;
            T.True(q.Point(1, Path.Anchor).Value.Distance(on) < 1e-4f);
            // and the flattened shapes agree
            List<Vec2> a = p.Flatten(Affine.Identity, 0.01f)[0].Points;
            List<Vec2> b = q.Flatten(Affine.Identity, 0.01f)[0].Points;
            T.True(b.All(pt => Near(pt, a) < 0.2f));
            T.True(!q.SplitSegment(0, 0.5f), "MoveTo is not a segment");
        }

        [Test]
        static void remove_keeps_at_least_two_anchors()
        {
            Path p = CubicPath();
            T.True(p.RemoveAnchor(1));
            T.Eq(p.Anchors().Count, 2);
            T.True(!p.RemoveAnchor(1), "a subpath needs two anchors");
            Path r = Path.Rect(0f, 0f, 10f, 10f);
            T.True(r.RemoveAnchor(0), "MoveTo takes over the next anchor");
            T.Eq(r.Point(0, Path.Anchor), (Vec2?)new Vec2(10f, 0f));
        }

        // Largest distance from points of `p`'s segment `cmd` to the curve `q` (sampled densely).
        internal static float Deviation(Path p, Path q)
        {
            List<Vec2> qs = q.Flatten(Affine.Identity, 0.001f)[0].Points;
            float worst = 0f;
            foreach (Vec2 pt in p.Flatten(Affine.Identity, 0.01f)[0].Points) worst = Rs.Max(worst, Near(pt, qs));
            return worst;
        }

        [Test]
        static void merging_undoes_a_split()
        {
            foreach (float t in new[] { 0.2f, 0.5f, 0.83f })
            {
                Path p = CubicPath();
                Path q = p.Clone();
                T.True(q.SplitSegment(1, t));
                T.True(q.MergeAt(1));
                T.Eq(q.Cmds.Count, p.Cmds.Count);
                T.Eq(q.Point(1, Path.Anchor), p.Point(1, Path.Anchor), "the outer anchors stay");
                T.Eq(q.Point(0, Path.Anchor), p.Point(0, Path.Anchor));
                Vec2? a = q.Point(1, Path.C1), b = p.Point(1, Path.C1);
                if (!a.HasValue || !b.HasValue) T.Fail("cubic");
                T.True(a.Value.Distance(b.Value) < 0.01f && q.Point(1, Path.C2).Value.Distance(p.Point(1, Path.C2).Value) < 0.01f, "t " + t + ": " + q.Cmds[1] + " vs " + p.Cmds[1]);
                T.True(Deviation(q, p) < 0.01f && Deviation(p, q) < 0.01f, "t " + t);
            }
        }

        [Test]
        static void merging_two_unrelated_curves_keeps_the_ends_and_their_directions()
        {
            // An S: up and over, then down and under; the merged curve keeps the S's ends and the
            // directions it leaves and arrives in, and stays near it.
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, -40f), new Vec2(50f, -40f), new Vec2(50f, 0f)).CubicTo(new Vec2(50f, 40f), new Vec2(100f, 40f), new Vec2(100f, 0f));
            Path before = p.Clone();
            T.True(p.MergeAt(1));
            T.SeqEq(p.Anchors().Select(a => a.Value).ToList(), new[] { new Vec2(0f, 0f), new Vec2(100f, 0f) });
            Vec2 c1 = p.Point(1, Path.C1).Value, c2 = p.Point(1, Path.C2).Value;
            T.True(Math.Abs(c1.X) < 1e-4f && c1.Y < 0f, "leaves straight up: " + c1);
            T.True(Math.Abs(c2.X - 100f) < 1e-4f && c2.Y > 0f, "arrives straight up: " + c2);
            T.True(Deviation(p, before) < 12f, Rs.Display(Deviation(p, before)));
            // Lines merge into a line; corners (handles on their anchors) still find a direction.
            Path l = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(10f, 0f)).LineTo(new Vec2(20f, 0f));
            T.True(l.MergeAt(1));
            T.Eq(l.Cmds.Count, 2);
            T.True(Enumerable.Range(0, 11).All(i => { Vec2? q = l.SegmentPoint(1, i / 10f); return q.HasValue && Math.Abs(q.Value.Y) < 1e-5f && q.Value.X >= 0f && q.Value.X <= 20f; }), l.ToString());
            Path c = new Path().MoveTo(new Vec2(0f, 0f)).CubicTo(new Vec2(0f, 0f), new Vec2(10f, 10f), new Vec2(10f, 10f)).CubicTo(new Vec2(10f, 10f), new Vec2(20f, 0f), new Vec2(20f, 0f));
            T.True(c.MergeAt(1) && c.Cmds.All(x => x.A.IsFinite() && x.B.IsFinite() && x.P.IsFinite()));
            // Only between two segments.
            T.True(!CubicPath().MergeAt(0) && !CubicPath().MergeAt(2) && !CubicPath().MergeAt(9));
        }

        [Test]
        static void closed_subpaths_have_one_start_anchor()
        {
            Path r = Path.Rect(0f, 0f, 10f, 10f);
            List<Polyline> before = r.Flatten(Affine.Identity, 0.1f);
            r.CloseExplicitly();
            T.Eq(r.Flatten(Affine.Identity, 0.1f)[0].Points.Count, before[0].Points.Count + 1, "only a duplicate end point added");
            T.Eq(r.LinkedAnchor(0), (int?)4);
            T.Eq(r.LinkedAnchor(4), (int?)0);
            T.Eq(r.CanonicalAnchor(4), 0);
            T.Eq(r.EditableAnchors().Count, 4);
            int? i, o;
            r.AnchorSegments(0, out i, out o);
            T.True(i == 4 && o == 1, i + " " + o);
            r.CloseExplicitly();
            T.Eq(r.Cmds.Count, 6, "idempotent");
            // The start anchor is smooth across the seam and removable.
            T.True(r.MakeSmooth(0));
            T.True(r.Cmds[4].Kind == PathKind.CubicTo && r.Cmds[1].Kind == PathKind.CubicTo);
            Path q = r.Clone();
            T.True(q.RemoveAnchor(4), "the duplicate names the start");
            T.Eq(q.EditableAnchors().Count, 3);
            T.Eq(q.Point(0, Path.Anchor), (Vec2?)new Vec2(10f, 0f));
            T.Eq(q.LinkedAnchor(0), (int?)3, "still closed on the new start");
            T.True(q.RemoveAnchor(0));
            T.True(!q.RemoveAnchor(0), "two anchors stay");
            // Moving the start moves both copies and both handles.
            List<PointRef> g = r.AnchorGroup(0);
            T.True(g.Contains(new PointRef(0, Path.Anchor)) && g.Contains(new PointRef(4, Path.Anchor)) && g.Contains(new PointRef(4, Path.C2)) && g.Contains(new PointRef(1, Path.C1)));
        }

        [Test]
        static void smooth_and_corner()
        {
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(10f, 10f)).LineTo(new Vec2(20f, 0f));
            T.True(p.MakeSmooth(1));
            Vec2 a = p.Point(1, Path.Anchor).Value, i = p.Point(1, Path.C2).Value, o = p.Point(2, Path.C1).Value;
            T.True(Math.Abs((i - a).Cross(o - a)) < 1e-3f, "handles collinear");
            T.True((i - a).Dot(o - a) < 0f, "on opposite sides");
            T.True(p.MakeCorner(1));
            T.Eq(p.Point(1, Path.C2), (Vec2?)a);
        }

        [Test]
        static void set_smooth_handles_on_segment_after_close_does_not_shift_command()
        {
            // Segment after an earlier Close: closing the earlier subpath would shift cmd 3 to 4.
            Path p = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(100f, 0f)).Close().LineTo(new Vec2(100f, 100f));
            Vec2 h = new Vec2(15f, 5f);
            T.True(p.SetSmoothHandles(3, h));
            T.Eq(p.Point(3, Path.Anchor), (Vec2?)new Vec2(100f, 100f), "cmd 3 must not shift");
            T.Eq(p.SegmentStart(3), (Vec2?)new Vec2(0f, 0f));
            T.Eq(p.Point(3, Path.C2), (Vec2?)(new Vec2(100f, 100f) - h));
            // When followed by its own Close, the closing edge after cmd is made explicit without shifting cmd.
            Path q = new Path().MoveTo(new Vec2(0f, 0f)).LineTo(new Vec2(100f, 0f)).Close().LineTo(new Vec2(100f, 100f)).Close();
            T.True(q.SetSmoothHandles(3, h));
            Vec2 a = new Vec2(100f, 100f);
            T.Eq(q.Point(3, Path.Anchor), (Vec2?)a);
            T.Eq(q.Point(3, Path.C2), (Vec2?)(a - h));
            T.Eq(q.Point(4, Path.C1), (Vec2?)(a + h));
        }

        [Test]
        static void nearest_segment_finds_the_curve()
        {
            Path p = CubicPath();
            Vec2 target = p.SegmentPoint(1, 0.62f).Value;
            NearestSegment n = p.FindNearestSegment(target + new Vec2(0f, 0.5f), Affine.Identity).Value;
            T.Eq(n.Cmd, 1);
            T.True(Math.Abs(n.T - 0.62f) < 0.05f, Rs.Display(n.T));
            T.True(n.D < 1f);
        }

        [Test]
        static void simplify_and_fit()
        {
            List<Vec2> pts = Enumerable.Range(0, 101).Select(i => new Vec2(i, Rs.Sin(i * 0.1f) * 0.05f)).ToList();
            T.Eq(Geo.Simplify(pts, 0.5f).Count, 2, "a nearly straight stroke collapses to its ends");
            List<Vec2> wave = Enumerable.Range(0, 201).Select(i => new Vec2(i, Rs.Sin(i * 0.05f) * 30f)).ToList();
            List<Vec2> s = Geo.Simplify(wave, 1f);
            T.True(s.Count > 4 && s.Count < 60, s.Count.ToString());
            Path path = Geo.PolylinePath(s, false);
            T.Eq(path.Anchors().Count, s.Count);
            List<KeyValuePair<int, Vec2>> anchors = path.Anchors();
            T.True(Enumerable.Range(0, s.Count).All(k => anchors[k].Value.Distance(s[k]) < 1e-4f), "passes through the points");
            T.True(Geo.Simplify(new Vec2[0], 1f).Count == 0);
        }
    }
}
#endif
