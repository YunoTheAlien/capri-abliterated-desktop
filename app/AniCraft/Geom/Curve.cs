// Ported from AniCraft (ArtCraft Team and the AniCraft contributors), crates/geom/src/curve.rs at dda7d283,
// MIT OR Apache-2.0 (LICENSE-MIT, LICENSE-APACHE and NOTICE in app\AniCraft).
using System;
using System.Collections.Generic;

namespace CapriDesktop.AniCraft.Geom
{
    // Curve clean-up on Bezier paths: `optimize`, `smooth` and `straighten`.
    //
    // Pure functions on [`Path`] in the path's own units. Every function keeps open endpoints fixed,
    // keeps closed subpaths closed, rejects non-finite coordinates, caps work on hostile paths and
    // never panics.

    // Which corners Advanced Smooth changes (ADR 0142), by the angle between the two segments that
    // meet there: 180 degrees is a point the outline runs straight through, 0 degrees one where it turns right
    // back. A corner is smoothed when its angle is at most `below` or at least `above`; with
    // neither set every corner is (plain [`smooth`]). The others keep their place and their handles.
    internal struct SmoothAngles
    {
        public float? Below, Above;

        internal bool All() { return !Below.HasValue && !Above.HasValue; }
        internal bool Takes(float angle) { return All() || (Below.HasValue && angle <= Below.Value) || (Above.HasValue && angle >= Above.Value); }
    }

    internal static class Curve
    {
        // Paths with more commands than this are left as they are so hostile input stays bounded.
        const int MaxInputCmds = 100000;
        // Most flattened samples fed into the curve fitter per subpath.
        const int MaxSubpathPoints = 16384;
        // Most segments smoothed or straightened in one subpath.
        const int MaxSubpathSegs = 16384;
        // Points closer than this are treated as the same anchor when closing a subpath.
        const float LinkEps = 1e-4f;
        // Distance below which a cubic's handles count as lying on its chord.
        const float FlatEps = 1e-3f;
        // Minimum enclosed area for a closed subpath to count as enclosing visible fill (smaller
        // originals are already degenerate, so area-collapse checks skip them).
        const double AreaEps = 1e-6;
        // Minimum fraction of a closed subpath's enclosed area that a smoothed candidate must keep;
        // candidates below this have collapsed to near-collinear curves (even a triangle smoothed at
        // strength 1.0 keeps more than 1/16 of its area).
        const double MinSmoothAreaRatio = 0.01;

        // A line (P0 to P3) or a cubic.
        internal struct Seg
        {
            public bool IsLine;
            public Vec2 P0, C1, C2, P3;

            public static Seg Line(Vec2 a, Vec2 b) { return new Seg { IsLine = true, P0 = a, P3 = b }; }
            public static Seg Cubic(Vec2[] c) { return new Seg { P0 = c[0], C1 = c[1], C2 = c[2], P3 = c[3] }; }

            public Vec2[] ToCubic() { return IsLine ? new[] { P0, P0.Lerp(P3, 1f / 3f), P0.Lerp(P3, 2f / 3f), P3 } : new[] { P0, C1, C2, P3 }; }

            public static Seg FromCubic(Vec2[] c) { return CubicIsFlat(c) ? Line(c[0], c[3]) : Cubic(c); }
        }

        internal sealed class Subpath
        {
            public Vec2 Start;
            public List<Seg> Segs;
            public bool Closed;

            public Subpath(Vec2 start, List<Seg> segs, bool closed) { Start = start; Segs = segs; Closed = closed; }
            public Subpath Copy() { return new Subpath(Start, new List<Seg>(Segs), Closed); }

            public Path ToPath()
            {
                Path p = new Path();
                Emit(p);
                return p;
            }

            public void Emit(Path output)
            {
                if (!Start.IsFinite()) return;
                output.MoveTo(Start);
                int n = Segs.Count;
                for (int i = 0; i < n; i++)
                {
                    Seg seg = Segs[i];
                    // Omit a redundant closing line when `Close` draws it.
                    if (Closed && n > 1 && i + 1 == n && seg.IsLine && seg.P3.Distance(Start) <= LinkEps) continue;
                    if (seg.IsLine) { if (seg.P3.IsFinite()) output.LineTo(seg.P3); }
                    else if (seg.C1.IsFinite() && seg.C2.IsFinite() && seg.P3.IsFinite()) output.CubicTo(seg.C1, seg.C2, seg.P3);
                }
                if (Closed) output.Close();
            }

            public float BoundsDiag()
            {
                Rect r = Rect.Empty;
                r.Include(Start);
                foreach (Seg seg in Segs)
                {
                    if (seg.IsLine) r.Include(seg.P3);
                    else { r.Include(seg.C1); r.Include(seg.C2); r.Include(seg.P3); }
                }
                return r.Min.IsFinite() && r.Max.IsFinite() && r.Min.X <= r.Max.X && r.Min.Y <= r.Max.Y ? Rs.Hypot(r.Width(), r.Height()) : 0f;
            }

            public int CubicCount() { int n = 0; foreach (Seg s in Segs) if (!s.IsLine) n++; return n; }

            // Covered fill area of this closed subpath (untangled with [`polygons::union`] so
            // opposite-winding lobes add rather than cancel).
            public double EnclosedArea()
            {
                float diag = BoundsDiag();
                if (!Rs.IsFinite(diag) || diag <= LinkEps) return 0.0;
                // Scale flattening tolerance with subpath size so huge coordinates stay bounded and small
                // shapes keep accuracy (`Path::flatten` falls back to 0.1 for tolerances <= 1e-4).
                float flatTol = Rs.Max(diag * 0.002f, 1e-3f);
                List<List<Vec2>> loops = ToPath().Flatten(Affine.Identity, flatTol).ConvertAll(pl => pl.Points);
                if (loops.Count == 0) return 0.0;
                double signed = Polygons.Area(loops);
                List<List<Vec2>> united = Polygons.Union(loops);
                // Fall back to signed area if `union` yields no loops, so truly degenerate/collinear paths
                // still measure zero while a non-degenerate shape is not falsely rejected.
                double area = united.Count == 0 ? signed : Polygons.Area(united);
                return Rs.IsFinite(area) ? area : 0.0;
            }
        }

        // Splits `path` into finite subpaths; non-finite commands are dropped so the result never holds
        // NaN or infinity.
        internal static List<Subpath> ExtractSubpaths(Path path)
        {
            List<Subpath> output = new List<Subpath>();
            Subpath curSub = null;
            Vec2 cur = Vec2.Zero, start = Vec2.Zero;
            foreach (PathCmd c in path.Cmds)
            {
                switch (c.Kind)
                {
                    case PathKind.MoveTo:
                        if (curSub != null) { output.Add(curSub); curSub = null; }
                        if (c.P.IsFinite())
                        {
                            start = c.P;
                            cur = c.P;
                            curSub = new Subpath(c.P, new List<Seg>(), false);
                        }
                        break;
                    case PathKind.LineTo:
                        if (!c.P.IsFinite()) continue;
                        if (curSub == null) { start = cur; curSub = new Subpath(cur, new List<Seg>(), false); }
                        curSub.Segs.Add(Seg.Line(cur, c.P));
                        cur = c.P;
                        break;
                    case PathKind.QuadTo:
                        {
                            if (!(c.A.IsFinite() && c.P.IsFinite())) continue;
                            if (curSub == null) { start = cur; curSub = new Subpath(cur, new List<Seg>(), false); }
                            Vec2 c1 = cur + (c.A - cur) * (2f / 3f);
                            Vec2 c2 = c.P + (c.A - c.P) * (2f / 3f);
                            if (c1.IsFinite() && c2.IsFinite())
                            {
                                curSub.Segs.Add(Seg.Cubic(new[] { cur, c1, c2, c.P }));
                                cur = c.P;
                            }
                            break;
                        }
                    case PathKind.CubicTo:
                        if (!(c.A.IsFinite() && c.B.IsFinite() && c.P.IsFinite())) continue;
                        if (curSub == null) { start = cur; curSub = new Subpath(cur, new List<Seg>(), false); }
                        curSub.Segs.Add(Seg.Cubic(new[] { cur, c.A, c.B, c.P }));
                        cur = c.P;
                        break;
                    default:
                        if (curSub != null)
                        {
                            if (cur.Distance(start) > LinkEps) curSub.Segs.Add(Seg.Line(cur, start));
                            curSub.Closed = true;
                            cur = start;
                        }
                        if (curSub != null) { output.Add(curSub); curSub = null; }
                        break;
                }
            }
            if (curSub != null) output.Add(curSub);
            return output;
        }

        static Path Sanitize(Path path)
        {
            Path output = new Path();
            foreach (Subpath sub in ExtractSubpaths(path)) sub.Emit(output);
            return output;
        }

        static bool CubicIsFlat(Vec2[] c)
        {
            Vec2 p0 = c[0], c1 = c[1], c2 = c[2], p3 = c[3];
            Vec2 chord = p3 - p0;
            float len = chord.Length();
            if (len <= LinkEps) return p0.Distance(c1) <= FlatEps && p0.Distance(c2) <= FlatEps;
            return Geo.SegmentDistance(c1, p0, p3) <= FlatEps
                && Geo.SegmentDistance(c2, p0, p3) <= FlatEps
                && (c1 - p0).Dot(chord) >= -FlatEps * len
                && (p3 - c2).Dot(chord) >= -FlatEps * len;
        }

        // Largest distance from sampled interior points of `c` to its chord segment `c[0]..c[3]`.
        static float CubicChordDeviation(Vec2[] c)
        {
            float best = 0f;
            for (int k = 1; k <= 7; k++) best = Rs.Max(best, Geo.SegmentDistance(Geo.CubicPoint(c, k / 8f), c[0], c[3]));
            return best;
        }

        // Largest distance between sampled points of `a` then `b` and the polyline of `merged`.
        static float CubicPairError(Vec2[] a, Vec2[] b, Vec2[] merged)
        {
            const int M = 16;
            Vec2[] poly = new Vec2[M + 1];
            for (int i = 0; i <= M; i++) poly[i] = Geo.CubicPoint(merged, (float)i / M);
            Func<Vec2, float> dist = pt =>
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < M; i++) best = Rs.Min(best, Geo.SegmentDistance(pt, poly[i], poly[i + 1]));
                return best;
            };
            float worst = 0f;
            for (int k = 1; k <= 7; k++)
            {
                float t = k / 8f;
                worst = Rs.Max(Rs.Max(worst, dist(Geo.CubicPoint(a, t))), dist(Geo.CubicPoint(b, t)));
            }
            return Rs.Max(worst, dist(a[3]));
        }

        // Simplifies `path` by refitting each subpath with cubic Beziers within `tolerance` (in the
        // path's units). Sharp corners stay corners, closed subpaths stay closed and open endpoints stay
        // put. A subpath that cannot be represented with fewer segments is left as it is.
        internal static Path Optimize(Path path, float tolerance)
        {
            if (path.IsEmpty()) return new Path();
            if (!Rs.IsFinite(tolerance) || tolerance <= 0f || path.Cmds.Count > MaxInputCmds) return Sanitize(path);
            Path output = new Path();
            foreach (Subpath sub in ExtractSubpaths(path)) OptimizeSubpath(sub, tolerance).Emit(output);
            return output;
        }

        static Subpath OptimizeSubpath(Subpath sub, float tolerance)
        {
            if (sub.Segs.Count == 0 || (!sub.Closed && sub.Segs.Count == 1 && sub.Segs[0].IsLine)) return sub.Copy();
            bool hasCurves = sub.CubicCount() > 0;
            float flatTol = Rs.Clamp(tolerance * 0.1f, 0.01f, 0.2f);
            List<Polyline> pls = sub.ToPath().Flatten(Affine.Identity, flatTol);
            if (pls.Count == 0) return sub.Copy();
            List<Vec2> pts = pls[0].Points;
            if (pts.Count < 2) return sub.Copy();
            // Far past what the fitter takes: thinning that many points first is itself slow (the
            // simplifier is quadratic on a zigzag), so such an outline stays as it is.
            if (pts.Count > MaxSubpathPoints * 4) return sub.Copy();
            // Cap points fed to the least-squares fitter so hostile paths stay bounded.
            if (pts.Count > MaxSubpathPoints)
            {
                pts = Geo.Simplify(pts, Rs.Max(tolerance * 0.05f, 1e-3f));
                if (pts.Count > MaxSubpathPoints) return sub.Copy();
            }
            // Perimeter determines a corner window that won't walk past short polygon edges.
            double perim = 0.0;
            for (int i = 0; i + 1 < pts.Count; i++) perim += pts[i].Distance(pts[i + 1]);
            if (sub.Closed && pts.Count > 0) perim += pts[0].Distance(pts[pts.Count - 1]);
            if (!(Rs.IsFinite(perim) && perim > 1e-4)) return new Subpath(sub.Start, new List<Seg>(), sub.Closed);
            float window = Rs.Min(Rs.Clamp(tolerance * 1.5f, 0.5f, 6f), Rs.Max((float)perim / 16f, 1e-3f));
            float fitTol = hasCurves ? Rs.Max(tolerance - flatTol, tolerance * 0.5f) : tolerance;
            Path fittedPath = Geo.FitCurve(pts, fitTol, window, sub.Closed);
            if (sub.Closed && !(fittedPath.Cmds.Count > 0 && fittedPath.Cmds[fittedPath.Cmds.Count - 1].Kind == PathKind.Close)) fittedPath.Close();
            List<Subpath> fittedSubs = ExtractSubpaths(fittedPath);
            if (fittedSubs.Count == 0) return sub.Copy();
            Subpath cand = fittedSubs[fittedSubs.Count - 1];
            // Turn cubics that lie on their chord back into plain lines.
            for (int i = 0; i < cand.Segs.Count; i++) if (!cand.Segs[i].IsLine) cand.Segs[i] = Seg.FromCubic(cand.Segs[i].ToCubic());
            cand.Closed = sub.Closed;
            bool endsKept = sub.Closed || (cand.Start == sub.Start && cand.Segs.Count > 0 == sub.Segs.Count > 0 && (cand.Segs.Count == 0 || cand.Segs[cand.Segs.Count - 1].P3 == sub.Segs[sub.Segs.Count - 1].P3));
            int origSegs = sub.Segs.Count, newSegs = cand.Segs.Count;
            bool simpler = endsKept && newSegs > 0 && (newSegs < origSegs || (newSegs == origSegs && cand.CubicCount() < sub.CubicCount()));
            return simpler ? cand : sub.Copy();
        }

        // Softens the curves of `path` and evens out small bumps (`strength` in `0.0..=1.0`).
        //
        // Moves interior anchors toward their neighbours' midpoint, blends handles toward smooth
        // tangents and merges adjacent segments whose combined curve stays within a small tolerance.
        // Open endpoints stay put and closed subpaths stay closed.
        internal static Path Smooth(Path path, float strength) { return SmoothWhere(path, strength, new SmoothAngles()); }

        // The angle in degrees between the segment arriving at a point and the one leaving it.
        static float CornerAngle(Vec2[] arriving, Vec2[] leaving)
        {
            // A handle on its anchor says nothing: look to the next control point.
            Vec2 back = Dir(arriving[3], arriving[2], arriving[1], arriving[0]);
            Vec2 on = Dir(leaving[0], leaving[1], leaving[2], leaving[3]);
            if (back == Vec2.Zero || on == Vec2.Zero) return 180f;
            return Rs.ToDegrees(Math.Abs(Rs.Atan2(back.Cross(on), back.Dot(on))));
        }

        static Vec2 Dir(Vec2 from, Vec2 a, Vec2 b, Vec2 c)
        {
            foreach (Vec2 p in new[] { a, b, c })
            {
                Vec2 d = p - from;
                if (d.Length() > LinkEps) return d.Normalized();
            }
            return Vec2.Zero;
        }

        // [`smooth`], on the corners `angles` takes only.
        internal static Path SmoothWhere(Path path, float strength, SmoothAngles angles)
        {
            if (path.IsEmpty()) return new Path();
            if (!Rs.IsFinite(strength) || strength <= 0f || path.Cmds.Count > MaxInputCmds) return Sanitize(path);
            float s = Rs.Clamp(strength, 0f, 1f);
            Path output = new Path();
            foreach (Subpath sub in ExtractSubpaths(path)) SmoothSubpath(sub, s, angles).Emit(output);
            return output;
        }

        static Subpath SmoothSubpath(Subpath sub, float s, SmoothAngles angles)
        {
            if (sub.Segs.Count == 0 || sub.Segs.Count > MaxSubpathSegs) return sub.Copy();
            List<Vec2[]> cubics = sub.Segs.ConvertAll(seg => seg.ToCubic());
            if (!sub.Closed && cubics.Count == 1)
            {
                // One segment has no corner to choose by its angle.
                if (!angles.All()) return new Subpath(sub.Start, new List<Seg>(sub.Segs), false);
                Vec2[] c = cubics[0];
                float pull = 0.15f * s;
                Vec2[] nc = { c[0], c[1].Lerp(c[0].Lerp(c[3], 1f / 3f), pull), c[2].Lerp(c[0].Lerp(c[3], 2f / 3f), pull), c[3] };
                return new Subpath(c[0], new List<Seg> { Seg.FromCubic(nc) }, false);
            }
            if (sub.Closed && cubics.Count < 2) return new Subpath(sub.Start, new List<Seg>(sub.Segs), true);
            int m = cubics.Count;
            int n = sub.Closed ? m : m + 1;
            List<Vec2> anchors = new List<Vec2>(n);
            foreach (Vec2[] c in cubics) anchors.Add(c[0]);
            if (!sub.Closed) anchors.Add(cubics[m - 1][3]);
            // Which anchors are smoothed: all of them, or the corners whose angle was asked for (an
            // open outline's ends never move).
            bool[] on = new bool[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                on[i] = angles.All() || ((sub.Closed || (i > 0 && i + 1 < n)) && angles.Takes(CornerAngle(cubics[(i + m - 1) % m], cubics[i % m])));
                any |= on[i];
            }
            if (!any) return sub.Copy();
            // An open outline's ends stay put; each one's handle follows the corner next to it.
            if (!sub.Closed && n >= 3)
            {
                on[0] = on[1];
                on[n - 1] = on[n - 2];
            }
            // 1. Move each interior (or closed, for 3+ anchors) anchor toward the average of its neighbours.
            float w = 0.5f * s;
            List<Vec2> moved = new List<Vec2>(anchors);
            if (sub.Closed)
            {
                if (n > 2)
                    for (int i = 0; i < n; i++)
                        if (on[i]) moved[i] = anchors[i].Lerp((anchors[(i + n - 1) % n] + anchors[(i + 1) % n]) * 0.5f, w);
            }
            else
            {
                for (int i = 1; i < n - 1; i++)
                    if (on[i]) moved[i] = anchors[i].Lerp((anchors[i - 1] + anchors[i + 1]) * 0.5f, w);
            }
            // 2. Carry existing handles with their anchors and blend toward smooth collinear tangents.
            List<Vec2[]> nextCubics = new List<Vec2[]>(m);
            List<int> nextAnchor = new List<int>(m);
            for (int i = 0; i < m; i++)
            {
                int j = sub.Closed ? (i + 1) % n : i + 1;
                Vec2 a0 = moved[i], a1 = moved[j];
                Vec2 carriedC1 = cubics[i][1] + (a0 - anchors[i]);
                Vec2 carriedC2 = cubics[i][2] + (a1 - anchors[j]);
                Vec2 targetC1, targetC2;
                if (sub.Closed && n == 2)
                {
                    Vec2 out0 = cubics[i][1] - anchors[i];
                    Vec2 in0 = cubics[j][2] - anchors[i];
                    Vec2 dir0 = (out0 - in0).Normalized();
                    targetC1 = dir0 != Vec2.Zero ? a0 + dir0 * out0.Length() : carriedC1;
                    Vec2 in1 = cubics[i][2] - anchors[j];
                    Vec2 out1 = cubics[j][1] - anchors[j];
                    Vec2 dir1 = (out1 - in1).Normalized();
                    targetC2 = dir1 != Vec2.Zero ? a1 - dir1 * in1.Length() : carriedC2;
                }
                else
                {
                    if (sub.Closed || (i > 0 && i + 1 < n))
                    {
                        Vec2 prev = moved[(i + n - 1) % n];
                        Vec2 dir = (a1 - prev).Normalized();
                        targetC1 = dir != Vec2.Zero ? a0 + dir * (a0.Distance(a1) / 3f) : a0.Lerp(a1, 1f / 3f);
                    }
                    else targetC1 = a0.Lerp(a1, 1f / 3f);
                    if (sub.Closed || (j > 0 && j + 1 < n))
                    {
                        Vec2 next = moved[(j + 1) % n];
                        Vec2 dir = (next - a0).Normalized();
                        targetC2 = dir != Vec2.Zero ? a1 - dir * (a1.Distance(a0) / 3f) : a0.Lerp(a1, 2f / 3f);
                    }
                    else targetC2 = a0.Lerp(a1, 2f / 3f);
                }
                // A corner that isn't smoothed keeps its handles as they were.
                Vec2 c1 = on[i] ? carriedC1.Lerp(targetC1, s) : carriedC1;
                Vec2 c2 = on[j] ? carriedC2.Lerp(targetC2, s) : carriedC2;
                if (a0.IsFinite() && c1.IsFinite() && c2.IsFinite() && a1.IsFinite())
                {
                    nextCubics.Add(new[] { a0, c1, c2, a1 });
                    nextAnchor.Add(i);
                }
            }
            // 3. Merge adjacent smooth segments when a single cubic stays within a gentle tolerance.
            float diag = sub.BoundsDiag();
            float mergeTol = Rs.Clamp(diag * 0.005f * s, 0.25f * s, 3f * s);
            int minSegs = sub.Closed ? 2 : 1;
            List<Vec2[]> merged = new List<Vec2[]>(nextCubics.Count);
            int remaining = nextCubics.Count;
            int firstAnchor = nextAnchor.Count > 0 ? nextAnchor[0] : 0;
            for (int k = 0; k < nextCubics.Count; k++)
            {
                Vec2[] seg = nextCubics[k];
                // Two segments become one only across a corner that is smoothed.
                if (remaining > minSegs && on[nextAnchor[k]] && merged.Count > 0)
                {
                    Vec2[] prev = merged[merged.Count - 1];
                    Vec2[] one = Geo.MergeCubics(prev, seg);
                    if (one != null && CubicPairError(prev, seg, one) <= mergeTol)
                    {
                        merged[merged.Count - 1] = one;
                        remaining--;
                        continue;
                    }
                }
                merged.Add(seg);
            }
            if (sub.Closed && merged.Count > minSegs && on[firstAnchor])
            {
                int lastIdx = merged.Count - 1;
                Vec2[] one = Geo.MergeCubics(merged[lastIdx], merged[0]);
                if (one != null && CubicPairError(merged[lastIdx], merged[0], one) <= mergeTol)
                {
                    merged[0] = one;
                    merged.RemoveAt(lastIdx);
                }
            }
            Vec2 start = merged.Count > 0 ? merged[0][0] : sub.Start;
            Subpath cand = new Subpath(start, merged.ConvertAll(c => Seg.FromCubic(c)), sub.Closed);
            if (sub.Closed)
            {
                bool collapsed = (cand.BoundsDiag() <= LinkEps && sub.BoundsDiag() > LinkEps)
                    || (cand.CubicCount() == 0 && cand.Segs.Count < 3 && (sub.CubicCount() > 0 || sub.Segs.Count >= 3));
                if (!collapsed)
                {
                    double origArea = sub.EnclosedArea();
                    if (origArea > AreaEps && cand.EnclosedArea() < origArea * MinSmoothAreaRatio) collapsed = true;
                }
                if (collapsed) return new Subpath(sub.Start, new List<Seg>(sub.Segs), true);
            }
            return cand;
        }

        // Straightens `path` (`strength` in `0.0..=1.0`): curved segments whose deviation from their
        // chord is below a threshold become lines; the rest are pulled toward their chord, and nearly
        // collinear line runs collapse.
        internal static Path Straighten(Path path, float strength)
        {
            if (path.IsEmpty()) return new Path();
            if (!Rs.IsFinite(strength) || strength <= 0f || path.Cmds.Count > MaxInputCmds) return Sanitize(path);
            float s = Rs.Clamp(strength, 0f, 1f);
            Path output = new Path();
            foreach (Subpath sub in ExtractSubpaths(path)) StraightenSubpath(sub, s).Emit(output);
            return output;
        }

        static Subpath StraightenSubpath(Subpath sub, float s)
        {
            if (sub.Segs.Count == 0 || sub.Segs.Count > MaxSubpathSegs) return sub.Copy();
            float pull = 0.6f * s;
            List<Seg> segs = new List<Seg>(sub.Segs.Count);
            foreach (Seg seg in sub.Segs)
            {
                if (seg.IsLine) { segs.Add(seg); continue; }
                Vec2[] c = seg.ToCubic();
                Vec2 p0 = c[0], c1 = c[1], c2 = c[2], p3 = c[3];
                float chord = p0.Distance(p3);
                if (chord <= LinkEps) { segs.Add(Seg.FromCubic(c)); continue; }
                float thresh = Rs.Max(chord * 0.12f * s, 4f * s);
                if (CubicChordDeviation(c) <= thresh) segs.Add(Seg.Line(p0, p3));
                else
                {
                    Vec2 nc1 = c1.Lerp(p0.Lerp(p3, 1f / 3f), pull);
                    Vec2 nc2 = c2.Lerp(p0.Lerp(p3, 2f / 3f), pull);
                    segs.Add(Seg.FromCubic(new[] { p0, nc1, nc2, p3 }));
                }
            }
            // Collapse nearly collinear runs of consecutive lines.
            float diag = sub.BoundsDiag();
            float lineTol = Rs.Min(diag * 0.04f * s, 3f * s);
            if (lineTol > 1e-4f && segs.Count >= 2)
            {
                bool allLines = segs.TrueForAll(x => x.IsLine);
                List<Seg> collapsed = new List<Seg>(segs.Count);
                int i = 0;
                while (i < segs.Count)
                {
                    if (!segs[i].IsLine) { collapsed.Add(segs[i]); i++; continue; }
                    int startI = i;
                    List<Vec2> pts = new List<Vec2>();
                    while (i < segs.Count && segs[i].IsLine)
                    {
                        if (pts.Count == 0) pts.Add(segs[i].P0);
                        pts.Add(segs[i].P3);
                        i++;
                    }
                    List<Vec2> simplified;
                    // Don't collapse a closed polygon to fewer than three sides.
                    if (sub.Closed && allLines && startI == 0 && i == segs.Count)
                    {
                        List<Vec2> open = new List<Vec2>(pts);
                        if (open.Count > 2 && open[0].Distance(open[open.Count - 1]) <= LinkEps) open.RemoveAt(open.Count - 1);
                        List<Vec2> simp = Geo.Simplify(open, lineTol);
                        if (simp.Count >= 3) { simp.Add(simp[0]); simplified = simp; }
                        else simplified = pts;
                    }
                    else if (pts.Count >= 3 && pts[0].Distance(pts[pts.Count - 1]) > LinkEps) simplified = Geo.Simplify(pts, lineTol);
                    else simplified = pts;
                    for (int k = 0; k + 1 < simplified.Count; k++) collapsed.Add(Seg.Line(simplified[k], simplified[k + 1]));
                }
                segs = collapsed;
            }
            Vec2 start = segs.Count > 0 ? segs[0].P0 : sub.Start;
            Subpath cand = new Subpath(start, segs, sub.Closed);
            // A thin closed fill (a leaf of two shallow curves) would lose its area to its chords and
            // vanish from the stage: like Smooth, Straighten leaves such an outline as it is.
            if (sub.Closed)
            {
                double origArea = sub.EnclosedArea();
                if (origArea > AreaEps && cand.EnclosedArea() < origArea * MinSmoothAreaRatio) return new Subpath(sub.Start, new List<Seg>(sub.Segs), true);
            }
            return cand;
        }
    }
}
