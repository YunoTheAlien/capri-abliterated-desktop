using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // One private, connection-local question about a visual detail. No full frames,
        // game vocabulary, actions or persistent preferences belong in this comparison.
        private DetailTrial detailTrial;

        private sealed class DetailTrial
        {
            internal string Scope, Sample;
            internal Rectangle Heading;
            private string pendingScene;
            private readonly HashSet<string> scenes = new HashSet<string>();
            internal int Generation;
            internal long At;
            internal bool Blocked, TestedTarget, TestedOther;
            internal double Boundary;
            private byte[] pending, reference;
            private readonly List<byte[]> seen = new List<byte[]>();
            private readonly List<bool> labels = new List<bool>();
            private readonly List<double> targets = new List<double>(), others = new List<double>();

            internal bool Ready { get { return !Blocked && TestedTarget && TestedOther; } }
            internal int Count { get { return seen.Count; } }
            internal string Next
            {
                get
                {
                    if (Blocked) return "Discard this comparison. Can you show me a clearer feature to use instead?";
                    if (Ready) return "Both checks passed. Compare a new view or challenge this with another example.";
                    if (reference == null) return "Can you show me the target and tell me which detail matters?";
                    if (Boundary > 0) return !TestedTarget ? "Can you show me the target in a fresh view?" :
                        "Can you show me a new lookalike I should ignore?";
                    if (others.Count == 0) return "What looks similar here but should be ignored?";
                    return targets.Count == 0 ? "Can you show me the target on two other occasions?" :
                        "Can you show me one more view of the same target?";
                }
            }

            // Fixed-size samples use the original frame, never the padded enlargement.
            internal static byte[] Pixels(Bitmap frame, Size picture, Rectangle region)
            {
                if (picture.Width < 8 || picture.Height < 8 || region.Width < 8 || region.Height < 8 ||
                    region.Left < 0 || region.Top < 0 || region.Left > picture.Width - region.Width ||
                    region.Top > picture.Height - region.Height ||
                    (double)region.Width * frame.Width / picture.Width < 8 ||
                    (double)region.Height * frame.Height / picture.Height < 8)
                    throw new McpRefused("Use a larger visible detail.");
                var pixels = new byte[8 * 8 * 3];
                int i = 0;
                for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    Color c = frame.GetPixel((int)((region.Left + (x + .5) * region.Width / 8) * frame.Width / picture.Width),
                        (int)((region.Top + (y + .5) * region.Height / 8) * frame.Height / picture.Height));
                    pixels[i++] = c.R;
                    pixels[i++] = c.G;
                    pixels[i++] = c.B;
                }
                return pixels;
            }

            private static double Difference(byte[] left, byte[] right)
            {
                double total = 0;
                for (int i = 0; i < left.Length; i++)
                {
                    int d = left[i] - right[i];
                    total += d * d;
                }
                return Math.Sqrt(total / left.Length);
            }

            private static bool Distinctive(byte[] pixels)
            {
                // Same contrast floor as the image card. A flat background cannot be a reference.
                double spread = 0;
                for (int i = 0; i < 3; i++)
                {
                    double sum = 0, squares = 0;
                    for (int j = i; j < pixels.Length; j += 3)
                    {
                        sum += pixels[j];
                        squares += pixels[j] * pixels[j];
                    }
                    spread += squares - sum * sum / (pixels.Length / 3);
                }
                return spread >= pixels.Length * 12 * 12;
            }

            internal void CancelSample() { Sample = pendingScene = null; pending = null; }

            internal string Offer(byte[] pixels, long at, string scene)
            {
                if (Blocked || Count >= 10) throw new McpRefused("Reset before collecting more examples.");
                Sample = Guid.NewGuid().ToString("N");
                pending = pixels;
                pendingScene = scene;
                At = at;
                return Sample;
            }

            private string Block(string reason)
            {
                Blocked = true;
                return reason + " " + Next;
            }

            internal string Label(string sample, long now, string label)
            {
                var pixels = pending;
                string scene = pendingScene;
                bool valid = Sample != null && Sample == sample && now >= At && now - At <= 30000;
                CancelSample();
                if (!valid || pixels == null) throw new McpRefused("Use the last blind sample once within 30 seconds.");
                if (label == "skip") return "Skipped. " + Next;
                bool target = label == "target";
                if (!target && label != "other") throw new McpRefused("Label the target, a different detail or skip.");
                if (reference == null && !target) return Next;
                // Repetition cannot add test credit, but can still disprove a frozen comparison.
                if (target && !Distinctive(pixels)) return Block("The target lacks contrast.");
                double score = reference == null ? 0 : 1 - Difference(reference, pixels) / 255;
                if (Boundary > 0 && target != (score >= Boundary))
                    return Block("A new example contradicted the fixed comparison.");
                bool repeated = false;
                for (int i = 0; i < seen.Count; i++)
                {
                    if (Difference(seen[i], pixels) > 2) continue;
                    if (labels[i] != target) return Block("These details look the same but have opposite labels.");
                    repeated = true;
                }
                if (repeated) return "Already counted. " + Next;
                // The same panel can supply contrasting training slots. Once frozen,
                // neither an earlier training frame nor a prior test is a new challenge.
                if (!scenes.Add(scene) && Boundary > 0 && !Ready)
                    return "Already used this screen. " + Next;
                seen.Add(pixels);
                labels.Add(target);
                if (reference == null) { reference = pixels; return Next; }
                if (Boundary > 0)
                {
                    if (target) TestedTarget = true;
                    else TestedOther = true;
                }
                else
                {
                    (target ? targets : others).Add(score);
                    if (targets.Count >= 2 && others.Count >= 1 &&
                        !Choices.SeedEvaluation.SeparateScores(targets, others, .90, .01, out Boundary))
                        return Block("The examples do not separate reliably.");
                }
                if (Count >= 10 && !Ready) return Block("Too few distinct checks within the limit.");
                return Next;
            }

            internal string Compare(byte[] pixels)
            {
                if (!Ready) return "Unknown. " + Next;
                double score = 1 - Difference(reference, pixels) / 255;
                return (Distinctive(pixels) && score >= Boundary ? "Resembles the target. " : "Unknown. ") +
                    "Similarity " + score.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    ". Verify the current context independently. No identity, quantity or action confirmed.";
            }
        }

        private string OfferDetail(LinkDetail detail, Bitmap frame, Screen view, long captured, int generation)
        {
            if (!SkillsExamples.Private || generation != SkillsExamples.Generation || view.Items == null || ReadOnlyView(view) ||
                inspectOnReconnect || unresolvedInput || view.Jpeg == null || view.Jpeg.Length == 0)
                throw new McpRefused("Use a clear private view after checking interruptions.");
            string scope = SkillsLessons.Id(json.Serialize(new { game, goal, handle = window.ToInt64(), detail.Lesson, detail.Heading,
                size = new[] { frame.Width, frame.Height, detail.Box.Width, detail.Box.Height } }));
            if (detailTrial != null && (scope != detailTrial.Scope || generation != detailTrial.Generation ||
                captured - detailTrial.At > 120000)) detailTrial = null;
            Rectangle heading = DetailHeading(frame, view, detail.Heading, detailTrial);
            if (detailTrial == null || heading != detailTrial.Heading)
                detailTrial = new DetailTrial { Scope = scope, Heading = heading, Generation = generation, At = captured };
            byte[] pixels = DetailTrial.Pixels(frame, detail.Picture, detail.Box);
            if (detail.Compare) return detailTrial.Compare(pixels) + " ";
            string scene = SkillsLessons.Id(Convert.ToBase64String(view.Jpeg));
            return "Blind detail sample " + detailTrial.Offer(pixels, captured, scene) + ". " +
                detailTrial.Next + " Label from independent evidence or skip. ";
        }

        private static Rectangle DetailHeading(Bitmap frame, Screen view, string expected, DetailTrial prior)
        {
            var headings = view.Items.Where(x => x.Box.Width > 0 && x.Box.Height > 0 && Reading(x.Text) == expected).ToList();
            if (headings.Count == 1) return headings[0].Box;
            // A partial heading never establishes a panel. Zoom only a previously located
            // heading when the current whole-frame read recovered a prefix there.
            if (headings.Count == 0 && prior != null)
            {
                Rectangle area = prior.Heading;
                var fragments = view.Items.Where(x => area.IntersectsWith(x.Box) && Reading(x.Text) != null);
                if (fragments.Count(x => expected.StartsWith(Reading(x.Text) + " ", StringComparison.Ordinal)) == 1)
                {
                    area.Inflate(Math.Max(5, area.Height), Math.Max(3, area.Height / 2 + 1));
                    area.Intersect(new Rectangle(Point.Empty, frame.Size));
                    using (var part = frame.Clone(area, frame.PixelFormat))
                    {
                        var lines = Ocr.Phrases(part, 3, 1300).Where(x => !string.IsNullOrWhiteSpace(x.Text)).ToList();
                        if (lines.Count == 1 && Reading(lines[0].Text) == expected) return prior.Heading;
                    }
                }
            }
            throw new McpRefused("Find a unique visible heading for this comparison.");
        }

#if CHECKS
        private static void CheckDetailExamples()
        {
            // Controlled pixels exercise the boundaries and withdrawal logic only.
            Func<int, byte[]> varied = n => Enumerable.Range(0, 192)
                .Select(i => (byte)((i / 3 % 2 == 0 ? 40 : 180) + n)).ToArray();
            var trial = new DetailTrial();
            Func<int, string, string> add = (n, label) => trial.Label(trial.Offer(varied(n), 100, n.ToString()), 200, label);
            add(0, "skip");
            add(1, "other");
            if (trial.Count != 0 || !trial.Compare(varied(0)).StartsWith("Unknown.")) throw new Exception("Unlabelled detail counted.");
            add(0, "target");
            add(1, "target");
            if (trial.Count != 1 || !trial.Next.Contains("similar")) throw new Exception("Near duplicate counted.");
            add(55, "other");
            add(6, "target");
            add(12, "target");
            double fixedScore = trial.Boundary;
            if (fixedScore <= 0 || trial.Ready || !trial.Compare(varied(0)).StartsWith("Unknown."))
                throw new Exception("Missing detail holdout.");
            trial.Label(trial.Offer(varied(34), 100, "0"), 200, "other");
            if (trial.Count != 4 || trial.TestedOther) throw new Exception("Training frame counted as a test.");
            add(44, "other");
            if (trial.Ready || !trial.Next.Contains("target")) throw new Exception("Only negative holdout.");
            add(9, "target");
            if (!trial.Ready || !trial.Compare(varied(3)).StartsWith("Resembles") ||
                !trial.Compare(varied(35)).StartsWith("Unknown.")) throw new Exception("Detail comparison failed.");
            add(-8, "other");
            if (!trial.Blocked || trial.Ready || trial.Boundary != fixedScore || !trial.Compare(varied(3)).StartsWith("Unknown."))
                throw new Exception("Contradicted detail retained.");
            trial = new DetailTrial();
            add(0, "target"); add(55, "other"); add(6, "target"); add(12, "target");
            add(-15, "other"); add(9, "target");
            if (!trial.Ready || !trial.Compare(varied(-14)).StartsWith("Resembles"))
                throw new Exception("Missing near-boundary setup.");
            add(-14, "other");
            if (!trial.Blocked || trial.Ready || trial.Count != 6 || !trial.Compare(varied(-14)).StartsWith("Unknown."))
                throw new Exception("Near duplicate concealed a contradiction.");
            trial = new DetailTrial();
            add(0, "target"); add(55, "other"); add(6, "target"); add(12, "target");
            trial.Label(trial.Offer(varied(-8), 100, "0"), 200, "other");
            if (!trial.Blocked || trial.Count != 4 || trial.TestedOther)
                throw new Exception("Repeated screen concealed a contradiction.");
            trial = new DetailTrial();
            add(0, "target"); add(4, "other"); add(2, "target");
            if (!trial.Blocked) throw new Exception("First matching example hid an opposite label.");
            trial = new DetailTrial();
            add(1, "target");
            add(1, "other");
            if (!trial.Blocked) throw new Exception("Conflicting labels counted.");
            trial = new DetailTrial();
            add(0, "target"); add(6, "other"); add(12, "target"); add(15, "target");
            if (!trial.Blocked) throw new Exception("Overlapping scores allowed.");
            trial = new DetailTrial();
            string token = trial.Offer(varied(0), 0, "first");
            try { trial.Label(token, 30001, "target"); throw new Exception("Expired detail accepted."); }
            catch (McpRefused) { }
            try { trial.Label(token, 1, "target"); throw new Exception("Reused detail accepted."); }
            catch (McpRefused) { }
            trial.Label(trial.Offer(new byte[192], 20, "flat"), 30, "target");
            if (!trial.Blocked || trial.Count != 0) throw new Exception("Flat detail allowed.");

            var link = new OfflineGame { game = "Test" };
            var heading = new ReadWord { Text = "Panel", Box = new Rectangle(40, 30, 110, 20) };
            var view = new Screen { Text = "Panel", Jpeg = new byte[] { 1 }, Items = new List<ReadWord> { heading } };
            var detail = new LinkDetail { Picture = new Size(1152, 648), Box = new Rectangle(30, 100, 16, 10),
                Heading = "PANEL", Lesson = "shape" };
            int session = SkillsExamples.Generation;
            using (var image = new Bitmap(1152, 648))
            {
                Func<long, string> offer = at => link.OfferDetail(detail, image, view, at, session);
                string blind = offer(0);
                var original = link.detailTrial;
                if (blind.Contains("Similarity") || !blind.Contains("Blind detail sample")) throw new Exception("Detail label leaked.");
                detail.Box.Offset(18, 0);
                offer(100);
                if (original != link.detailTrial) throw new Exception("Comparable slots split.");
                Action changed = () =>
                {
                    var old = link.detailTrial;
                    offer(110);
                    if (old == link.detailTrial) throw new Exception("Stale detail scope.");
                };
                heading.Box.Offset(0, 5); changed();
                link.goal = "second"; changed();
                detail.Box.Width = 18; changed();
                detail.Lesson = "another"; changed();
                var before = link.detailTrial;
                offer(120111);
                if (before == link.detailTrial) throw new Exception("Inactive lesson retained.");
                view.Items.Add(heading);
                try { offer(120112); throw new Exception("Ambiguous heading accepted."); }
                catch (McpRefused) { }
                view.Items.Clear();
                try { offer(120112); throw new Exception("Missing heading accepted."); }
                catch (McpRefused) { }
                view.Items.Add(heading);
                try { link.OfferDetail(detail, image, view, 120113, session - 1); throw new Exception("Lost privacy ignored."); }
                catch (McpRefused) { }
                link.LabelDetail(new Dictionary<string, object> { { "label", "reset" } });
                if (link.detailTrial != null) throw new Exception("Reset retained detail.");
            }
        }
#endif

        private object LabelDetail(Dictionary<string, object> args)
        {
            object value;
            string label = args.TryGetValue("label", out value) ? value as string : null;
            if (label == "reset" && args.Count == 1)
            {
                detailTrial = null;
                return McpText("Discarded the private detail comparison.");
            }
            var trial = detailTrial;
            if (trial == null || !SkillsExamples.Private || trial.Generation != SkillsExamples.Generation ||
                process == null || !SameScreen() || SkillsGuard.Front() != window)
                throw new McpRefused("The private view changed. Start a new comparison.");
            Guard(true);
            string source = args.TryGetValue("source", out value) ? value as string : null;
            if (label == "skip" ? args.Count != 2 : args.Count != 3 || (source != "player" && source != "independent"))
                throw new McpRefused("Ask the player or use an independent check. Skip if uncertain.");
            string sample = args.TryGetValue("sample", out value) ? value as string : null;
            string next = trial.Label(sample, timer.ElapsedMilliseconds, label);
            if (trial.Generation != SkillsExamples.Generation || !SkillsExamples.Private)
                throw new McpRefused("The private session changed.");
            return McpText(json.Serialize(new { next, examples = trial.Count, ready = trial.Ready,
                blocked = trial.Blocked, verified = false }));
        }
    }
}
