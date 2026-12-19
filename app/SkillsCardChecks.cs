#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    // Checks only: any detector timed per frame, for the eyes pass.
    internal sealed class SkillsTimed : ISkillsDetector, IDisposable
    {
        private readonly ISkillsDetector inner;
        internal readonly List<double> Ms = new List<double>();
        internal SkillsTimed(ISkillsDetector inner) { this.inner = inner; }
        public string Name { get { return inner.Name; } }

        public List<SkillsSighting> Find(SkillsFrame frame)
        {
            Stopwatch took = Stopwatch.StartNew();
            List<SkillsSighting> found = inner.Find(frame);
            lock (Ms) Ms.Add(took.Elapsed.TotalMilliseconds);
            return found;
        }

        public void Dispose() { IDisposable done = inner as IDisposable; if (done != null) done.Dispose(); }
    }

    // Checks only: the scratch detector (ONNX Runtime on the CPU) from the folder CAPRI_EYES_SCRATCH names, bound by
    // reflection so her build holds none of it, behind the same ISkillsDetector her eyes use.
    internal sealed class SkillsScratchDetector : ISkillsDetector, IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibraryW(string path);
        private readonly object eyes;
        private readonly Func<byte[], int, int, int, float[]> find;
        private readonly string[] names;
        internal readonly List<double> Ms = new List<double>();
        public string Name { get; private set; }

        internal SkillsScratchDetector(string bin, string model, int size, int threads)
        {
            // Her folder has no onnxruntime.dll, so the runtime's own load by name finds this one, loaded first by its path.
            if (LoadLibraryW(Path.Combine(bin, "onnxruntime.dll")) == IntPtr.Zero) throw new IOException("onnxruntime.dll didn't load: " + Marshal.GetLastWin32Error());
            Type type = Assembly.LoadFrom(Path.Combine(bin, "SkillsOnnx.dll")).GetType("A71Scratch.OnnxEyes", true);
            eyes = Activator.CreateInstance(type, model, size, false, threads);
            find = (Func<byte[], int, int, int, float[]>)Delegate.CreateDelegate(typeof(Func<byte[], int, int, int, float[]>), eyes, type.GetMethod("Find"));
            names = (string[])type.GetField("Coco").GetValue(null);
            Name = (string)type.GetProperty("Name").GetValue(eyes, null);
        }

        public List<SkillsSighting> Find(SkillsFrame frame)
        {
            Stopwatch took = Stopwatch.StartNew();
            float[] flat = find(frame.Bgra, frame.Width, frame.Height, frame.Stride);
            lock (Ms) Ms.Add(took.Elapsed.TotalMilliseconds);
            List<SkillsSighting> found = new List<SkillsSighting>(flat.Length / 6);
            for (int i = 0; i + 5 < flat.Length; i += 6)
            {
                int label = (int)flat[i];
                found.Add(new SkillsSighting { Label = label >= 0 && label < names.Length ? names[label] : "label" + label, Score = flat[i + 1], X = flat[i + 2], Y = flat[i + 3], Width = flat[i + 4] - flat[i + 2], Height = flat[i + 5] - flat[i + 3] });
            }
            return found;
        }

        public void Dispose() { IDisposable done = eyes as IDisposable; if (done != null) done.Dispose(); }
    }

    internal sealed partial class Companion
    {
        // Her eyes on the card: the model from her exe, a job's hold, boxes as the released file's on a real frame, 300
        // paced frames, graphics memory back after the grace, and broken model bytes leaving her without eyes, unthrown.
        private void SmokeEyesCard(List<string> checks, string output)
        {
            bool useWas = SkillsCard.Use;
            int graceWas = SkillsCard.GraceMs;
            Func<byte[]> bytesWas = SkillsCard.Bytes;
            List<string> wrong = new List<string>(), report = new List<string>();
            Process me = Process.GetCurrentProcess();
            Func<string> vram = () => { long mb = CardMemory(me.Id); return mb < 0 ? "graphics memory unread" : "graphics memory " + mb + " MB"; };
            Func<long> vramMb = () => CardMemory(me.Id);
            // Her window's messages run while it waits, as her clock posts the session's close to it.
            Func<Func<bool>, int, bool> until = (done, ms) => { Stopwatch waited = Stopwatch.StartNew(); while (!done() && waited.ElapsedMilliseconds < ms) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(20); } return done(); };
            SkillsJob job = null;
            SkillsCard held = null, bad = null;
            IDisposable scratch = null;
            try
            {
                SkillsCard.Use = true;
                SkillsCard.GraceMs = 1000;
                until(() => !SkillsCard.Ready, 3000);
                long before = vramMb();
                report.Add("before: " + vram());

                // A job takes the card as its eyes start, made off her thread.
                Stopwatch making = Stopwatch.StartNew();
                job = new SkillsJob("card check", IntPtr.Zero);
                job.Start();
                if (!job.Eyes.Detectors.Any(d => d is SkillsCard)) wrong.Add("a starting job didn't take the card");
                if (!until(() => SkillsCard.Ready || SkillsCard.Fault != null, 30000)) wrong.Add("no session in 30 s");
                if (SkillsCard.Fault != null) wrong.Add("the card refused: " + SkillsCard.Fault);
                report.Add("session in " + making.ElapsedMilliseconds + " ms; " + vram());
                held = SkillsCard.Take();

                // One real frame, the same boxes as the released file through the processor route.
                string framePath = Environment.GetEnvironmentVariable("CAPRI_EYES_FRAME");
                string folder = Environment.GetEnvironmentVariable("CAPRI_EYES_SCRATCH");
                SkillsFrame frame = !string.IsNullOrEmpty(framePath) && File.Exists(framePath) ? FrameOf(framePath) : Gradient(640, 360);
                List<SkillsSighting> mine = held.Find(frame);
                report.Add("card boxes: " + string.Join(", ", mine.Select(CardSaid).ToArray()));
                if (!string.IsNullOrEmpty(framePath) && File.Exists(framePath) && !string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                {
                    string bin = Path.Combine(folder, "bin-sys32"), model = Path.Combine(Path.Combine(Path.Combine(folder, "models"), "nanodet"), "nanodet-plus-m-1.5x_416.onnx");
                    SkillsScratchDetector released = new SkillsScratchDetector(bin, model, SkillsCard.Size, 2);
                    scratch = released;
                    List<SkillsSighting> theirs = released.Find(frame).Where(s => s.Score >= SkillsCard.Cut).ToList();
                    report.Add("released file boxes: " + string.Join(", ", theirs.Select(CardSaid).ToArray()));
                    if (theirs.Count == 0) wrong.Add("the released file found nothing on the frame");
                    foreach (SkillsSighting t in theirs)
                    {
                        SkillsSighting best = mine.Where(m => m.Label == t.Label).OrderByDescending(m => CardIou(m, t)).FirstOrDefault();
                        if (best == null && t.Score < SkillsCard.Cut + 0.02) continue;
                        if (best == null || CardIou(best, t) < 0.95 || Math.Abs(best.Score - t.Score) > 0.02) wrong.Add("the card's box for " + CardSaid(t) + " is " + (best == null ? "missing" : CardSaid(best) + ", IoU " + CardIou(best, t).ToString("0.000", CultureInfo.InvariantCulture)));
                    }
                    foreach (SkillsSighting m in mine)
                        if (m.Score >= SkillsCard.Cut + 0.02 && !theirs.Any(t => t.Label == m.Label && CardIou(m, t) >= 0.95)) wrong.Add("the card saw " + CardSaid(m) + " the released file didn't");
                }
                else report.Add("LIMIT no box comparison: CAPRI_EYES_FRAME and CAPRI_EYES_SCRATCH name no frame and scratch folder");

                // 300 frames paced at 30 a second.
                List<double> ms = new List<double>();
                me.Refresh();
                TimeSpan cpuAt = me.TotalProcessorTime;
                Stopwatch wall = Stopwatch.StartNew();
                for (int i = 0; i < 300; i++)
                {
                    Stopwatch took = Stopwatch.StartNew();
                    held.Find(frame);
                    ms.Add(took.Elapsed.TotalMilliseconds);
                    int rest = (int)((i + 1) * 1000.0 / 30 - wall.Elapsed.TotalMilliseconds);
                    if (rest > 0) Thread.Sleep(rest);
                }
                me.Refresh();
                double cores = (me.TotalProcessorTime - cpuAt).TotalMilliseconds / wall.Elapsed.TotalMilliseconds;
                ms.Sort();
                double median = ms[ms.Count / 2], p95 = ms[Math.Min(ms.Count - 1, ms.Count * 95 / 100)];
                report.Add("300 frames at 30 a second: median " + median.ToString("0.00", CultureInfo.InvariantCulture) + " ms, p95 " + p95.ToString("0.00", CultureInfo.InvariantCulture) + " ms, " + cores.ToString("0.00", CultureInfo.InvariantCulture) + " of one core; " + vram());
                if (p95 >= 33) wrong.Add("p95 " + p95.ToString("0.00", CultureInfo.InvariantCulture) + " ms is over a 30-a-second frame");
                long running = vramMb();

                // Let go: the job's hold with its stop, then the last; the session closes after the grace.
                job.Stop("check over");
                job = null;
                if (!SkillsCard.Ready) wrong.Add("the session closed while a hold was left");
                held.Dispose();
                held = null;
                if (!until(() => !SkillsCard.Ready, 5000)) wrong.Add("the session stayed after the grace");
                until(() => false, 500);
                long after = vramMb();
                report.Add("closed: " + vram());
                if (before >= 0 && after >= 0 && after - before > 64) wrong.Add("graphics memory not back: " + before + " MB before, " + running + " running, " + after + " after");

                // Broken model bytes: one log line, no detector, nothing thrown.
                SkillsCard.Bytes = () => Encoding.ASCII.GetBytes("not a model");
                bad = SkillsCard.Take();
                if (!until(() => SkillsCard.Fault != null || SkillsCard.Ready, 10000) || SkillsCard.Ready) wrong.Add("broken bytes made a session");
                else report.Add("broken bytes: " + SkillsCard.Fault);
                try { if (bad.Find(frame).Count != 0) wrong.Add("a failed card found boxes"); }
                catch (Exception caught) { wrong.Add("a failed card threw " + caught.GetType().Name); }
            }
            catch (Exception caught) { wrong.Add("threw " + caught.GetType().Name + ": " + caught.Message); }
            finally
            {
                if (job != null) job.Stop("check over");
                if (held != null) held.Dispose();
                if (bad != null) bad.Dispose();
                if (scratch != null) scratch.Dispose();
                SkillsCard.Bytes = bytesWas;
                until(() => !SkillsCard.Ready && !SkillsCard.Making, 5000);
                SkillsCard.GraceMs = graceWas;
                SkillsCard.Use = useWas;
            }
            File.WriteAllText(Path.Combine(output, "eyes-card.txt"), string.Join(Environment.NewLine, report.ToArray()) + Environment.NewLine);
            checks.Add((wrong.Count == 0 ? "PASS eyes on the card: " : "FAIL eyes on the card: " + string.Join("; ", wrong.ToArray()) + " | ") + string.Join(" | ", report.ToArray()));
        }

        private static string CardSaid(SkillsSighting s) { return s.Label + " " + s.Score.ToString("0.00", CultureInfo.InvariantCulture) + " " + Math.Round(s.X) + "," + Math.Round(s.Y) + " " + Math.Round(s.Width) + "x" + Math.Round(s.Height); }

        private static double CardIou(SkillsSighting a, SkillsSighting b)
        {
            double w = Math.Min(a.X + a.Width, b.X + b.Width) - Math.Max(a.X, b.X), h = Math.Min(a.Y + a.Height, b.Y + b.Height) - Math.Max(a.Y, b.Y);
            if (w <= 0 || h <= 0) return 0;
            return w * h / (a.Width * a.Height + b.Width * b.Height - w * h);
        }

        // The process's dedicated graphics memory in MB from Windows' own counters, or -1 when they can't be read.
        private static long CardMemory(int pid)
        {
            try
            {
                PerformanceCounterCategory category = new PerformanceCounterCategory("GPU Process Memory");
                long total = 0;
                foreach (string name in category.GetInstanceNames())
                    if (name.StartsWith("pid_" + pid + "_", StringComparison.Ordinal))
                        using (PerformanceCounter counter = new PerformanceCounter("GPU Process Memory", "Dedicated Usage", name, true)) total += counter.RawValue;
                return total >> 20;
            }
            catch (Exception) { return -1; }
        }

        private static SkillsFrame FrameOf(string path)
        {
            using (Bitmap file = new Bitmap(path))
            using (Bitmap argb = new Bitmap(file.Width, file.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(argb)) g.DrawImage(file, new Rectangle(0, 0, file.Width, file.Height));
                SkillsFrame frame = new SkillsFrame { Width = argb.Width, Height = argb.Height, Stride = argb.Width * 4 };
                frame.Bgra = new byte[frame.Stride * frame.Height];
                BitmapData locked = argb.LockBits(new Rectangle(0, 0, argb.Width, argb.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { for (int row = 0; row < frame.Height; row++) Marshal.Copy(IntPtr.Add(locked.Scan0, row * locked.Stride), frame.Bgra, row * frame.Stride, frame.Stride); }
                finally { argb.UnlockBits(locked); }
                return frame;
            }
        }

        private static SkillsFrame Gradient(int width, int height)
        {
            SkillsFrame frame = new SkillsFrame { Width = width, Height = height, Stride = width * 4, Bgra = new byte[width * 4 * height] };
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int at = y * frame.Stride + x * 4;
                    frame.Bgra[at] = (byte)(x * 255 / width);
                    frame.Bgra[at + 1] = (byte)(y * 255 / height);
                    frame.Bgra[at + 2] = (byte)((x ^ y) & 255);
                    frame.Bgra[at + 3] = 255;
                }
            return frame;
        }
    }
}
#endif
