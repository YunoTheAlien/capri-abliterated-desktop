#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her block placer's kinds, in the order of the trained model's classes.
        private static readonly string[] LabelKinds = { "body", "fox", "ferret", "chicken", "spider", "crab", "bear", "crystalRex", "trex" };

        private sealed class LabelSet
        {
            internal string Name;
            internal int Frames;
            internal int[] Seeds;
        }

        // The label writer: frames of her block placer, 640 wide, with every creature's box from the page, for a detector
        // trained on her own kinds. Written only to the folder CAPRI_LABELS_OUT names; never her data, never a build.
        private void PlacerLabels(List<string> checks, string output, Func<string, int, string> page, Func<Func<bool>, int, bool> until)
        {
            string into = Environment.GetEnvironmentVariable("CAPRI_LABELS_OUT");
            if (string.IsNullOrEmpty(into) || !Directory.Exists(Path.GetDirectoryName(into.TrimEnd('\\', '/')) ?? "")) { checks.Add("SKIP placer labels: CAPRI_LABELS_OUT names no scratch folder"); return; }
            double share;
            if (!double.TryParse(Environment.GetEnvironmentVariable("CAPRI_LABELS_SHARE") ?? "1", NumberStyles.Float, CultureInfo.InvariantCulture, out share) || share <= 0 || share > 1) share = 1;
            // Test seeds are never used for train or val.
            LabelSet[] sets =
            {
                new LabelSet { Name = "train", Frames = 3000, Seeds = new[] { 11, 12, 13, 14, 15, 16, 17, 18 } },
                new LabelSet { Name = "val", Frames = 300, Seeds = new[] { 19 } },
                new LabelSet { Name = "test", Frames = 600, Seeds = new[] { 31, 32 } },
            };
            const int PerScene = 4, Tallest = 8;
            const double SeenLeast = 0.3;
            IntPtr window = mainframe.ModWebHandle("block-placer");
            if (window == IntPtr.Zero) { checks.Add("LIMIT placer labels: no block placer window"); return; }
            Func<string, string> said = script => (page(script, 15000) ?? "null").Trim('"').Replace("\\\"", "\"");
            Action<int> pump = ms => { Stopwatch waited = Stopwatch.StartNew(); while (waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } };
            Func<string, string, double> num = (text, key) => { Match m = Regex.Match(text, "\"" + key + "\":(?<v>-?[0-9.eE+-]+)"); return m.Success ? double.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture) : double.NaN; };
            ImageCodecInfo jpeg = Array.Find(ImageCodecInfo.GetImageEncoders(), c => c.FormatID == ImageFormat.Jpeg.Guid);
            StringBuilder report = new StringBuilder();
            List<string> faults = new List<string>();
            Stopwatch took = Stopwatch.StartNew();
            // Frames come from the page itself, so nothing is brought in front and the real mouse and keys are left
            // alone: what is in front and where the cursor is are read before, through and after the run.
            IntPtr frontBefore = SkillsGuard.Front();
            Point cursorBefore = Cursor.Position;
            int frontMoved = 0, cursorMoved = 0, testFront = 0;
            try
            {
                Directory.CreateDirectory(into);
                string sides = said("JSON.stringify(placer.sides())");
                Bitmap first = mainframe.ModWebPage("block-placer");
                if (first == null) { checks.Add("LIMIT placer labels: the page gave no picture"); return; }
                double scale = (double)SkillsEyes.Wide / first.Width;
                int frameHeight = (int)Math.Round(first.Height * scale);
                // The page's own frame time with its window left where it is: a page held back in the background would show here.
                said("(() => { const ft = window.labelFt = []; let last = 0; const f = t => { if (window.labelFt !== ft) return; if (last) ft.push(t - last); last = t; requestAnimationFrame(f); }; requestAnimationFrame(f); return 'on'; })()");
                pump(2000);
                report.AppendLine("page frames in the background: " + said("(() => { const ft = (window.labelFt || []).slice().sort((a, b) => a - b); window.labelFt = null; const at = p => ft.length ? ft[Math.min(ft.length - 1, Math.floor(ft.length * p))].toFixed(1) : 'none'; return `${ft.length} in 2 s, median ${at(0.5)} ms, p95 ${at(0.95)} ms`; })()"));
                report.AppendLine("page " + first.Width + "x" + first.Height + "; sides " + sides + "; in front before " + Hex(frontBefore) + " (the placer " + Hex(window) + "), cursor " + cursorBefore);
                first.Dispose();
                foreach (LabelSet set in sets)
                {
                    string folder = Path.Combine(into, set.Name);
                    Directory.CreateDirectory(folder);
                    // COCO's own form, which the trainer reads; side and seen ride along on each box.
                    StringBuilder images = new StringBuilder(), notes = new StringBuilder();
                    int noted = 0;
                    int wanted = Math.Max(PerScene, (int)Math.Round(set.Frames * share)), written = 0, boxes = 0, hidden = 0, tiny = 0, under = 0, scenes = 0, empty = 0;
                    int[] perKind = new int[LabelKinds.Length];
                    foreach (int seed in set.Seeds)
                    {
                        said("String(placer.labelScene('world', " + seed + "))");
                        pump(2000);
                        Random pick = new Random(seed);
                        int seedWanted = wanted * (Array.IndexOf(set.Seeds, seed) + 1) / set.Seeds.Length;
                        for (int spot = 0; written < seedWanted; spot++)
                        {
                            // A spot along a path 48 blocks apart, so the world near is drawn while it walks.
                            double x = 8 + spot * 48 + pick.Next(-12, 13), z = 8 + pick.Next(-40, 41), turn = pick.Next(0, 360), look = pick.Next(-25, 6);
                            bool wander = scenes % 2 == 1;
                            StringBuilder put = new StringBuilder();
                            int count = 1 + pick.Next(6);
                            for (int i = 0; i < count; i++)
                            {
                                // A third far off, where the general model found nothing.
                                double far = pick.Next(3) == 0 ? 18 + pick.NextDouble() * 12 : 3 + pick.NextDouble() * 15;
                                double a = (turn + pick.Next(-28, 29)) * Math.PI / 180;
                                if (put.Length > 0) put.Append(',');
                                put.Append("['" + LabelKinds[pick.Next(LabelKinds.Length)] + "'," + (x + Math.Sin(a) * far).ToString("0.00", CultureInfo.InvariantCulture) + "," + (z - Math.Cos(a) * far).ToString("0.00", CultureInfo.InvariantCulture) + "," + pick.Next(0, 360) + "]");
                            }
                            string json = "{stand:[" + x.ToString(CultureInfo.InvariantCulture) + "," + z.ToString(CultureInfo.InvariantCulture) + "," + turn + "," + look + "],put:[" + put + "],wander:" + (wander ? "true" : "false") + "}";
                            string made = said("String(placer.labelScene('put', " + json + "))");
                            scenes++;
                            int madeCount;
                            if (!int.TryParse(made, out madeCount) || madeCount == 0) { empty++; continue; }
                            pump(wander ? 1200 + pick.Next(2000) : 1200);
                            if (wander) said("String(placer.labelScene('hold'))");
                            for (int f = 0; f < PerScene && written < seedWanted; f++)
                            {
                                if (f > 0) { said("String(placer.stand(" + x.ToString(CultureInfo.InvariantCulture) + "," + z.ToString(CultureInfo.InvariantCulture) + "," + (turn + pick.Next(-12, 13)) + "," + (look + pick.Next(-6, 7)) + "))"); }
                                pump(150);
                                IntPtr frontNow = SkillsGuard.Front();
                                if (frontNow != frontBefore) frontMoved++;
                                // Any window of this test run's own in front means the test took it, not the person at the PC.
                                if (SkillsGuard.Hers(frontNow)) testFront++;
                                if (Cursor.Position != cursorBefore) cursorMoved++;
                                string seen = said("JSON.stringify(placer.seenBoxes({seen:true}))"), panels = said("JSON.stringify(placer.panelBoxes())");
                                Bitmap drawn = mainframe.ModWebPage("block-placer");
                                if (drawn == null) continue;
                                Bitmap frame = new Bitmap(SkillsEyes.Wide, frameHeight);
                                using (Graphics g = Graphics.FromImage(frame)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(drawn, new Rectangle(0, 0, frame.Width, frame.Height)); }
                                drawn.Dispose();
                                List<Rectangle> hiddenBy = new List<Rectangle>();
                                foreach (Match m in Regex.Matches(panels, "\"x1\":(?<a>-?[0-9]+),\"y1\":(?<b>-?[0-9]+),\"x2\":(?<c>-?[0-9]+),\"y2\":(?<d>-?[0-9]+)"))
                                    hiddenBy.Add(Rectangle.FromLTRB(int.Parse(m.Groups["a"].Value), int.Parse(m.Groups["b"].Value), int.Parse(m.Groups["c"].Value), int.Parse(m.Groups["d"].Value)));
                                double left = num(seen, "left"), top = num(seen, "top");
                                foreach (Match box in Regex.Matches(seen, "\\{\"id\":[^{}]*\\}"))
                                {
                                    string one = box.Value;
                                    Match kind = Regex.Match(one, "\"kind\":\"(?<k>[^\"]+)\""), side = Regex.Match(one, "\"side\":\"(?<s>[^\"]+)\"");
                                    int k = kind.Success ? Array.IndexOf(LabelKinds, kind.Groups["k"].Value) : -1;
                                    if (k < 0) continue;
                                    double seenShare = num(one, "seen");
                                    if (double.IsNaN(seenShare) || seenShare < SeenLeast) { hidden++; continue; }
                                    double px1 = left + num(one, "x1"), py1 = top + num(one, "y1"), px2 = left + num(one, "x2"), py2 = top + num(one, "y2");
                                    if (hiddenBy.Exists(r => r.Contains((int)((px1 + px2) / 2), (int)((py1 + py2) / 2)))) { under++; continue; }
                                    double fx1 = Math.Max(0, px1 * scale), fy1 = Math.Max(0, py1 * scale), fx2 = Math.Min(frame.Width, px2 * scale), fy2 = Math.Min(frame.Height, py2 * scale);
                                    if (fy2 - fy1 < Tallest || fx2 - fx1 < 2) { tiny++; continue; }
                                    if (notes.Length > 0) notes.Append(",\n");
                                    notes.Append("{\"id\":" + (++noted) + ",\"image_id\":" + (written + 1) + ",\"category_id\":" + (k + 1) + ",\"bbox\":[" + F(fx1) + "," + F(fy1) + "," + F(fx2 - fx1) + "," + F(fy2 - fy1) + "],\"area\":" + F((fx2 - fx1) * (fy2 - fy1)) + ",\"iscrowd\":0,\"side\":\"" + (side.Success ? side.Groups["s"].Value : SkillsSides.Neutral) + "\",\"seen\":" + F(seenShare) + "}");
                                    perKind[k]++;
                                    boxes++;
                                }
                                string name = set.Name + "-" + written.ToString("00000", CultureInfo.InvariantCulture) + ".jpg";
                                using (frame)
                                using (EncoderParameters quality = new EncoderParameters(1))
                                {
                                    quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                                    frame.Save(Path.Combine(folder, name), jpeg, quality);
                                    if (images.Length > 0) images.Append(",\n");
                                    images.Append("{\"id\":" + (written + 1) + ",\"file_name\":\"" + name + "\",\"width\":" + frame.Width + ",\"height\":" + frame.Height + ",\"seed\":" + seed + ",\"wander\":" + (wander ? "true" : "false") + "}");
                                }
                                written++;
                            }
                        }
                    }
                    said("String(placer.labelScene('gone'))");
                    StringBuilder kinds = new StringBuilder();
                    for (int k = 0; k < LabelKinds.Length; k++) kinds.Append((k > 0 ? "," : "") + "{\"id\":" + (k + 1) + ",\"name\":\"" + LabelKinds[k] + "\"}");
                    File.WriteAllText(Path.Combine(folder, "labels.json"), "{\"info\":{\"sides\":" + sides + "},\"categories\":[" + kinds + "],\"images\":[\n" + images + "\n],\"annotations\":[\n" + notes + "\n]}\n");
                    string counted = string.Join(", ", Array.ConvertAll(LabelKinds, kind => kind + " " + perKind[Array.IndexOf(LabelKinds, kind)]));
                    report.AppendLine(set.Name + ": " + written + " of " + wanted + " frames from " + scenes + " scenes (" + empty + " with nothing put), " + boxes + " boxes; left out " + hidden + " under 30 percent seen, " + tiny + " under " + Tallest + " px tall, " + under + " under her panels; " + counted);
                    if (written < wanted) faults.Add(set.Name + " has " + written + " of " + wanted + " frames");
                    // A small trial run can miss a kind by chance; a full one can't.
                    if (set.Name == "train" && share >= 1) for (int k = 0; k < LabelKinds.Length; k++) if (perKind[k] == 0) faults.Add("no " + LabelKinds[k] + " in train");
                }
                IntPtr frontAfter = SkillsGuard.Front();
                report.AppendLine("in front after " + Hex(frontAfter) + (frontAfter == frontBefore ? ", the same" : ", changed") + "; cursor after " + Cursor.Position + (Cursor.Position == cursorBefore ? ", not moved" : ", moved") + "; frames with another in front " + frontMoved + ", with the cursor moved " + cursorMoved + "; frames with a window of this test in front " + testFront);
                if (testFront > 0 || SkillsGuard.Hers(frontAfter)) faults.Add("a window of this test came in front");
                report.AppendLine("frame " + SkillsEyes.Wide + "x" + frameHeight + ", " + took.Elapsed.TotalMinutes.ToString("0.0", CultureInfo.InvariantCulture) + " minutes");
                File.WriteAllText(Path.Combine(into, "report.txt"), report.ToString());
                File.WriteAllText(Path.Combine(output, "labels-report.txt"), report.ToString());
                checks.Add((faults.Count == 0 ? "PASS placer labels: " : "FAIL placer labels: " + string.Join("; ", faults.ToArray()) + " | ") + report.ToString().Replace(Environment.NewLine, " | "));
            }
            finally
            {
                try { said("String(placer.labelScene('gone'))"); }
                catch (Exception caught) { CapriDesktop.Brain.Caught(caught); }
            }
        }

        // Whether a variable names a folder there, or for one to be made, a folder whose parent is there.
        private static bool ScratchNamed(string variable, bool made = false)
        {
            string folder = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrEmpty(folder)) return false;
            return Directory.Exists(made ? Path.GetDirectoryName(folder.TrimEnd('\\', '/')) ?? "" : folder);
        }

        private static string Hex(IntPtr window) { return "0x" + window.ToInt64().ToString("X"); }

        private static string F(double value) { return value.ToString("0.##", CultureInfo.InvariantCulture); }
    }
}
#endif
