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
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        // For the eyes check: a mod's page window, its view, and where its page is on screen.
        internal IntPtr ModWebHandle(string id) { ModWebSheet sheet; return modWebs.TryGetValue(id, out sheet) && !sheet.IsDisposed && sheet.View != null ? sheet.Handle : IntPtr.Zero; }
        internal Rectangle ModWebArea(string id) { ModWebSheet sheet; return modWebs.TryGetValue(id, out sheet) && !sheet.IsDisposed && sheet.View != null ? new Rectangle(sheet.View.PointToScreen(Point.Empty), sheet.View.Size) : Rectangle.Empty; }
        // The page as WebView2 draws it, in its own pixels, from the page itself: nothing need be in front or on screen.
        internal Bitmap ModWebPage(string id)
        {
#if WEBVIEW2
            ModWebSheet sheet;
            if (!modWebs.TryGetValue(id, out sheet) || sheet.IsDisposed || sheet.View == null) return null;
            using (MemoryStream page = new MemoryStream())
            {
                System.Threading.Tasks.Task taken = PlannerWeb.Preview(sheet.View, page);
                Stopwatch waited = Stopwatch.StartNew();
                while (taken != null && !taken.IsCompleted && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(2); }
                if (taken == null || !taken.IsCompleted || taken.Exception != null || page.Length == 0) return null;
                page.Position = 0;
                using (Image drawn = Image.FromStream(page)) return new Bitmap(drawn);
            }
#else
            return null;
#endif
        }

        internal Control ModWebView(string id) { ModWebSheet sheet; return modWebs.TryGetValue(id, out sheet) && !sheet.IsDisposed ? sheet.View : null; }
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

    // Checks only: reflex acts sent into the page through DevTools as page input, never the real keyboard or mouse. Its
    // pointer is its own, in the page's pixels, and wraps inside the view as the page reads it.
    internal sealed class PageInput : IReflexReach
    {
        private static readonly Dictionary<short, string[]> keys = KeyTable();
        private readonly Control view;
        private readonly Rectangle covers;
        private readonly int wide, tall;
        private int x, y, held, sent;
        internal int Sent { get { return Thread.VolatileRead(ref sent); } }

        internal PageInput(Control view, Rectangle covers, int wide, int tall)
        {
            this.view = view;
            this.covers = covers;
            this.wide = Math.Max(2, wide);
            this.tall = Math.Max(2, tall);
            x = this.wide / 2;
            y = this.tall / 2;
        }

        private static Dictionary<short, string[]> KeyTable()
        {
            Dictionary<short, string[]> table = new Dictionary<short, string[]>();
            for (char c = 'A'; c <= 'Z'; c++) table[(short)c] = new[] { "Key" + c, char.ToLowerInvariant(c).ToString() };
            for (char c = '0'; c <= '9'; c++) table[(short)c] = new[] { "Digit" + c, c.ToString() };
            for (int f = 1; f <= 12; f++) table[(short)(0x6F + f)] = new[] { "F" + f, "F" + f };
            table[0x20] = new[] { "Space", " " };
            table[0x0D] = new[] { "Enter", "Enter" };
            table[0x1B] = new[] { "Escape", "Escape" };
            table[0x09] = new[] { "Tab", "Tab" };
            table[0x10] = new[] { "ShiftLeft", "Shift" };
            table[0x11] = new[] { "ControlLeft", "Control" };
            table[0x12] = new[] { "AltLeft", "Alt" };
            table[0x25] = new[] { "ArrowLeft", "ArrowLeft" };
            table[0x26] = new[] { "ArrowUp", "ArrowUp" };
            table[0x27] = new[] { "ArrowRight", "ArrowRight" };
            table[0x28] = new[] { "ArrowDown", "ArrowDown" };
            return table;
        }

        // In order, from any thread: off the view's own thread it is posted, never waited on, so a held gate can't lock.
        private void Send(string method, string json)
        {
            Interlocked.Increment(ref sent);
            Action go = () => { if (!view.IsDisposed) ModWeb.Input(view, method, json); };
            if (view.InvokeRequired) view.BeginInvoke(go); else go();
        }

        private void Moved() { Send("Input.dispatchMouseEvent", "{\"type\":\"mouseMoved\",\"x\":" + x + ",\"y\":" + y + ",\"buttons\":" + held + "}"); }

        public bool Key(short key, bool up)
        {
            string[] named;
            if (!keys.TryGetValue((short)(key & 0xFF), out named)) return false;
            Send("Input.dispatchKeyEvent", "{\"type\":\"" + (up ? "keyUp" : "rawKeyDown") + "\",\"windowsVirtualKeyCode\":" + (key & 0xFF) + ",\"code\":\"" + named[0] + "\",\"key\":\"" + named[1] + "\"}");
            return true;
        }

        public bool Button(int down, bool up)
        {
            string name = down == 0x0002 ? "left" : down == 0x0008 ? "right" : down == 0x0020 ? "middle" : null;
            if (name == null) return false;
            int bit = down == 0x0002 ? 1 : down == 0x0008 ? 2 : 4;
            held = up ? held & ~bit : held | bit;
            Send("Input.dispatchMouseEvent", "{\"type\":\"" + (up ? "mouseReleased" : "mousePressed") + "\",\"x\":" + x + ",\"y\":" + y + ",\"button\":\"" + name + "\",\"buttons\":" + held + ",\"clickCount\":1}");
            return true;
        }

        // A move in steps under half the view, so the page's wrap reads each one the way it was sent.
        public bool Nudge(int dx, int dy)
        {
            int half = Math.Max(1, Math.Min(wide, tall) / 2 - 1);
            int steps = Math.Max(1, (Math.Max(Math.Abs(dx), Math.Abs(dy)) + half - 1) / half), doneX = 0, doneY = 0;
            for (int i = 1; i <= steps; i++)
            {
                int toX = dx * i / steps, toY = dy * i / steps;
                x = ((x + toX - doneX) % wide + wide) % wide;
                y = ((y + toY - doneY) % tall + tall) % tall;
                doneX = toX;
                doneY = toY;
                Moved();
            }
            return true;
        }

        // A spot on screen, put in the page's pixels.
        public void Borrow(Point at)
        {
            x = Math.Max(0, Math.Min(wide - 1, (int)((at.X - covers.X) * (long)wide / Math.Max(1, covers.Width))));
            y = Math.Max(0, Math.Min(tall - 1, (int)((at.Y - covers.Y) * (long)tall / Math.Max(1, covers.Height))));
            Moved();
        }
    }

    internal sealed partial class Companion
    {
        private sealed class Truth { internal string Kind, Side; internal RectangleF Box; internal int Hit5, Hit3; internal Dictionary<string, int> Labels = new Dictionary<string, int>(); }

        // Set by the card's eyes pass: its detector is her own on the card, not the scratch one.
        private bool eyesOnCard;

        // A hold on her card detector once its session is made, or why not.
        private static SkillsCard CardHeld()
        {
            SkillsCard card = SkillsCard.Take();
            Stopwatch waited = Stopwatch.StartNew();
            while (!SkillsCard.Ready && SkillsCard.Fault == null && waited.ElapsedMilliseconds < 30000) Thread.Sleep(20);
            if (SkillsCard.Ready) return card;
            card.Dispose();
            throw new IOException("the card made no session: " + (SkillsCard.Fault ?? "none in 30 s"));
        }

        // The eyes pass: her block placer as the game, the scratch detector inside her process behind her eyes. Its
        // boxes against the page's own, its timings, her memory with it and without, the page's frame time, and the turn.
        private void PlacerEyes(List<string> checks, string output, Func<string, int, string> page, Func<Func<bool>, int, bool> until)
        {
            string scratch = Environment.GetEnvironmentVariable("CAPRI_EYES_SCRATCH") ?? "";
            if (!eyesOnCard && (scratch.Length == 0 || !Directory.Exists(scratch))) { checks.Add("SKIP placer eyes: CAPRI_EYES_SCRATCH names no scratch detector folder"); return; }
            string bin = Path.Combine(scratch, "bin-sys32"), model = Path.Combine(Path.Combine(Path.Combine(scratch, "models"), "nanodet"), "nanodet-plus-m-1.5x_416.onnx");
            const int Threads = 2;
            int Frames;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_EYES_FRAMES"), out Frames) || Frames < 1) Frames = 300;
            IntPtr window = mainframe.ModWebHandle("block-placer");
            if (window == IntPtr.Zero) { checks.Add("LIMIT placer eyes: no block placer window"); return; }
            StringBuilder report = new StringBuilder();
            List<string> faults = new List<string>();
            Process me = Process.GetCurrentProcess();
            Func<string> memory = () => { me.Refresh(); return "working set " + (me.WorkingSet64 >> 20) + " MB, private " + (me.PrivateMemorySize64 >> 20) + " MB"; };
            Func<long> held = () => { me.Refresh(); return me.WorkingSet64 >> 20; };
            Func<string, string> said = script => (page(script, 5000) ?? "null").Trim('"').Replace("\\\"", "\"");
            Action<int> pump = ms => { Stopwatch waited = Stopwatch.StartNew(); while (waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } };
            const string sample = "(() => { const ft = window.eyesFt = []; let last = 0; const f = t => { if (window.eyesFt !== ft) return; if (last) ft.push(t - last); last = t; requestAnimationFrame(f); }; requestAnimationFrame(f); return 'on'; })()";
            const string sampled = "(() => { const ft = (window.eyesFt || []).slice().sort((a, b) => a - b); window.eyesFt = null; const at = p => ft.length ? ft[Math.min(ft.length - 1, Math.floor(ft.length * p))].toFixed(1) : 'none'; return `${ft.length} frames, median ${at(0.5)} ms, p95 ${at(0.95)} ms`; })()";
            List<int> extras = new List<int>();
            SkillsTimed detector = null;
            SkillsJob job = null;
            FrameGrab grab = null;
            Bitmap full = null;
            Func<IntPtr> frontWas = SkillsGuard.Front;
            try
            {
                // The scene: her, a fox and a bear and the crystal rex from the big-scene row, then the small ones before them.
                if (said("JSON.stringify(placer.bigScene('build', 'crystalRex'))") == "null") throw new Exception("the big scene didn't build");
                // Its camera is set on the next frame drawn.
                pump(1000);
                string first = said("JSON.stringify(placer.seenBoxes())");
                Match fox = Regex.Match(first, "\"kind\":\"fox\",(\"side\":\"[a-z]+\",)?\"x\":(?<x>-?[0-9.]+)");
                if (!fox.Success) throw new Exception("no fox in view to place the rest by: " + first);
                double x0 = double.Parse(fox.Groups["x"].Value, CultureInfo.InvariantCulture) - 18.2;
                string[][] small = { new[] { "chicken", "8" }, new[] { "ferret", "10" }, new[] { "spider", "12" }, new[] { "crab", "13.6" } };
                foreach (string[] one in small)
                {
                    int id;
                    string put = said("String(placer.bigScene('put', ['" + one[0] + "', " + (x0 + double.Parse(one[1], CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture) + ", -3]))");
                    if (!int.TryParse(put, out id)) throw new Exception("the " + one[0] + " wasn't put: " + put);
                    extras.Add(id);
                }
                pump(1500);
                // Nothing is brought in front: her eyes and hands take the page's window as the one in front, and the
                // real one is only read, before, during and after.
                IntPtr frontBefore = frontWas();
                Point cursorBefore = Cursor.Position;
                int testFront = 0, cursorMoved = 0;
                SkillsGuard.Front = () => window;
                Rectangle covers = mainframe.ModWebArea("block-placer");
                string seen = said("JSON.stringify(placer.seenBoxes())");
                File.WriteAllText(Path.Combine(output, "eyes-truth.json"), seen);
                List<Truth> truth = Truths(seen, covers);
                // Each box's side is its kind's in the page's table, a kind not named neutral; her own figure is an ally.
                string sides = said("JSON.stringify(placer.sides())");
                Dictionary<string, string> table = new Dictionary<string, string>();
                foreach (Match pair in Regex.Matches(sides, "\"(?<k>[A-Za-z]+)\":\"(?<s>[a-z]+)\"")) table[pair.Groups["k"].Value] = pair.Groups["s"].Value;
                string herSide;
                if (!table.TryGetValue("body", out herSide) || herSide != SkillsSides.Ally) faults.Add("sides: her figure isn't an ally in " + sides);
                foreach (Truth t in truth)
                {
                    string wanted;
                    if (!table.TryGetValue(t.Kind, out wanted)) wanted = SkillsSides.Neutral;
                    if (t.Side != wanted) faults.Add("sides: the " + t.Kind + " is " + (t.Side ?? "missing") + ", its table says " + wanted);
                }
                report.AppendLine("sides: " + sides + "; " + string.Join(", ", truth.ConvertAll(t => t.Kind + " " + t.Side).ToArray()));
                // Each one's share not hidden, from the page's flat-coloured renders: her figure stands in the open.
                string shares = said("JSON.stringify(placer.seenBoxes({seen:true}))");
                report.AppendLine("seen shares: " + string.Join(", ", Regex.Matches(shares, "\"kind\":\"(?<k>[A-Za-z]+)\"[^{}]*\"seen\":(?<s>[0-9.]+)").Cast<Match>().Select(m => m.Groups["k"].Value + " " + m.Groups["s"].Value).ToArray()));
                Match herShare = Regex.Match(shares, "\"kind\":\"body\"[^{}]*\"seen\":(?<s>[0-9.]+)");
                if (!herShare.Success || double.Parse(herShare.Groups["s"].Value, CultureInfo.InvariantCulture) < 0.9) faults.Add("seen share: her figure " + (herShare.Success ? herShare.Groups["s"].Value : "missing"));
                report.AppendLine("window " + covers + ", page boxes " + truth.Count + ": " + string.Join(", ", truth.ConvertAll(t => t.Kind + " " + Rect(t.Box)).ToArray()));

                // Off: nothing of the detector loaded. The page's own frame time with nothing watching it.
                long heldOff = held();
                report.AppendLine("switch off, nothing loaded: " + memory());
                said(sample);
                pump(5000);
                string pageOff = said(sampled);
                report.AppendLine("page frames without eyes: " + pageOff);

                // On: the detector loads when the job with eyes starts.
                Stopwatch loading = Stopwatch.StartNew();
                detector = new SkillsTimed(eyesOnCard ? (ISkillsDetector)CardHeld() : new SkillsScratchDetector(bin, model, 416, Threads));
                long heldLoaded = held();
                report.AppendLine("detector " + detector.Name + " loaded in " + loading.ElapsedMilliseconds + " ms; " + memory());
                SkillsGuard.OwnWindow = window;
                job = new SkillsJob("block placer", window);
                job.Eyes.Detectors.Add(detector);
                job.Eyes.Read = null;
                foreach (KeyValuePair<string, string> kind in table) job.Sides.Set(kind.Key, kind.Value);
                job.Start();
                said(sample);
                List<double> latency = new List<double>(), grabbing = new List<double>();
                Dictionary<string, int> stray = new Dictionary<string, int>();
                int lost = 0;
                List<SkillsSighting> fullSeen = null;
                // One frame: grabbed, offered to her eyes, waited on, its boxes set against the page's. False when none came.
                Func<List<Truth>, Dictionary<string, int>, string, bool> step = (against, strays, picture) =>
                {
                    // The real window in front and cursor are read only: a test window in front, or a moved cursor, is counted.
                    IntPtr inFront = frontWas();
                    if (inFront == window || SkillsGuard.Hers(inFront)) testFront++;
                    if (Cursor.Position != cursorBefore) cursorMoved++;
                    Stopwatch frameTook = Stopwatch.StartNew();
                    Bitmap shot = mainframe.ModWebPage("block-placer");
                    Bitmap frame = shot == null ? null : Scaled(shot, SkillsEyes.Wide);
                    grabbing.Add(frameTook.Elapsed.TotalMilliseconds);
                    if (frame == null) return false;
                    // The owner's picture is this frame at its real size.
                    bool kept = picture == "eyes-frame.png";
                    if (kept) full = shot; else shot.Dispose();
                    int before = job.Eyes.Found;
                    Stopwatch handed = Stopwatch.StartNew();
                    using (frame)
                    {
                        job.Eyes.Offer(frame, covers);
                        if (picture != null) frame.Save(Path.Combine(output, picture), ImageFormat.Png);
                    }
                    while (job.Eyes.Found == before && handed.ElapsedMilliseconds < 200) Thread.Sleep(1);
                    if (job.Eyes.Found == before) return false;
                    latency.Add(handed.Elapsed.TotalMilliseconds);
                    List<SkillsSighting> labels = job.Eyes.Labels();
                    Compare(against, labels, strays);
                    if (kept) fullSeen = labels;
                    Application.DoEvents();
                    return true;
                };
                Func<List<Truth>, int, Dictionary<string, int>, string> told = (against, read, strays) =>
                {
                    StringBuilder lines = new StringBuilder();
                    foreach (Truth t in against)
                    {
                        List<string> top = new List<string>();
                        foreach (KeyValuePair<string, int> l in t.Labels) top.Add(l.Key + " " + l.Value);
                        lines.AppendLine(t.Kind + ": IoU 0.5 in " + t.Hit5 + " of " + read + ", IoU 0.3 in " + t.Hit3 + "; labels " + (top.Count == 0 ? "none" : string.Join(", ", top.ToArray())));
                    }
                    List<string> others = new List<string>();
                    foreach (KeyValuePair<string, int> l in strays) others.Add(l.Key + " " + l.Value);
                    lines.AppendLine("boxes matching nothing: " + (others.Count == 0 ? "none" : string.Join(", ", others.ToArray())));
                    return lines.ToString();
                };
                Stopwatch wall = Stopwatch.StartNew();
                TimeSpan cpuAt = me.TotalProcessorTime;
                for (int i = 0; i < Frames; i++)
                {
                    if (!step(truth, stray, i == Frames / 2 ? "eyes-frame.png" : null)) lost++;
                    int rest = (int)((i + 1) * 1000.0 / 30 - wall.Elapsed.TotalMilliseconds);
                    if (rest > 0) Thread.Sleep(rest);
                }
                wall.Stop();
                me.Refresh();
                double cores = (me.TotalProcessorTime - cpuAt).TotalMilliseconds / wall.Elapsed.TotalMilliseconds;
                string pageOn = said(sampled);
                report.AppendLine("page frames with eyes on: " + pageOn);
                long heldRunning = held();
                report.AppendLine("switch on, job running: " + memory());
                List<double> found;
                lock (detector.Ms) found = new List<double>(detector.Ms);
                int done = Frames - lost;
                report.AppendLine(done + " of " + Frames + " frames read (" + lost + " lost) in " + wall.Elapsed.TotalSeconds.ToString("0.0") + " s; her process " + cores.ToString("0.00") + " of one core over the run");
                report.AppendLine("page capture and scale to 640 wide (now): " + Spread(grabbing));
                // The screen grab of the same area, timed only for comparison: nothing is read from it.
                List<double> screenGrab = new List<double>();
                grab = new FrameGrab();
                grab.Open(covers);
                for (int i = 0; i < 60; i++)
                {
                    Stopwatch grabTook = Stopwatch.StartNew();
                    Bitmap copied = grab.Next(50) ? grab.Copy(SkillsEyes.Wide) : null;
                    if (copied != null) { screenGrab.Add(grabTook.Elapsed.TotalMilliseconds); copied.Dispose(); }
                    Thread.Sleep(20);
                }
                report.AppendLine("screen grab and copy 640 wide (before, timed only): " + Spread(screenGrab));
                report.AppendLine("detector alone: " + Spread(found));
                report.AppendLine("offer to boxes read (hand-off, letterbox, detector, placing): " + Spread(latency));
                report.Append(told(truth, done, stray));
                // The strip under the owner's picture, made now while the main run's counts stand.
                Func<string, string> median = text => { Match m = Regex.Match(text ?? "", "median (?<v>[0-9.]+) ms"); return m.Success ? m.Groups["v"].Value : "?"; };
                string[] strip = {
                    "Timing: frame to boxes median " + Pct(latency, 0.5) + " ms, p95 " + Pct(latency, 0.95) + " ms; detector median " + Pct(found, 0.5) + " ms; page frame " + median(pageOff) + " ms without, " + median(pageOn) + " ms with",
                    "CPU: " + cores.ToString("0.00", CultureInfo.InvariantCulture) + " of one core while reading; " + detector.Name,
                    "Memory (working set): " + heldOff + " MB with Instant reflex off, " + heldLoaded + " MB loaded, " + heldRunning + " MB reading, {released} MB released",
                    "Found in " + done + " frames at IoU 0.5: " + string.Join(", ", truth.ConvertAll(t => (t.Kind == "body" ? "her" : t.Kind == "crystalRex" ? "crystal rex" : t.Kind) + " " + t.Hit5).ToArray()),
                };
                List<Truth> drawn = truth;
                Readout(said, pump, output, Pct(latency, 0.5), Pct(latency, 0.95), cores, heldRunning);

                // Her panels masked by the page's own panelBoxes: the minimap's box goes, and her figure is still found.
                string panels = said("JSON.stringify(placer.panelBoxes())");
                List<Rectangle> areas = new List<Rectangle>();
                foreach (Match m in Regex.Matches(panels, "\"x1\":(?<a>-?[0-9]+),\"y1\":(?<b>-?[0-9]+),\"x2\":(?<c>-?[0-9]+),\"y2\":(?<d>-?[0-9]+)"))
                    areas.Add(Rectangle.FromLTRB(covers.X + int.Parse(m.Groups["a"].Value), covers.Y + int.Parse(m.Groups["b"].Value), covers.X + int.Parse(m.Groups["c"].Value), covers.Y + int.Parse(m.Groups["d"].Value)));
                job.Eyes.Mask(areas);
                List<Truth> maskedTruth = Truths(seen, covers);
                Dictionary<string, int> maskedStray = new Dictionary<string, int>();
                int maskedRead = 0, maskedBefore = job.Eyes.Masked, tv;
                for (int i = 0; i < Math.Min(60, Frames); i++) { if (step(maskedTruth, maskedStray, null)) maskedRead++; Thread.Sleep(20); }
                job.Eyes.Mask(null);
                maskedStray.TryGetValue("tv", out tv);
                Truth her = maskedTruth.Find(t => t.Kind == "body");
                int herFound = her == null ? 0 : her.Hit5;
                report.AppendLine("masked by " + areas.Count + " panels from the page: " + (job.Eyes.Masked - maskedBefore) + " boxes dropped over " + maskedRead + " frames; tv in " + tv + ", her figure in " + herFound);
                if (areas.Count == 0 || tv > 0 || herFound < maskedRead * 9 / 10) faults.Add("masked by " + areas.Count + " panels: tv in " + tv + ", her figure in " + herFound + " of " + maskedRead);
                if (string.Join(" ", truth.ConvertAll(t => t.Kind).ToArray()) != string.Join(" ", Truths(said("JSON.stringify(placer.seenBoxes())"), covers).ConvertAll(t => t.Kind).ToArray())) report.AppendLine("note: the page's boxes changed during the run");

                // Each kind alone, the camera beside it, 30 frames each.
                foreach (int id in extras) said("placer.creatureGone(" + id + "), 'gone'");
                extras.Clear();
                foreach (string kind in new[] { "body", "chicken", "fox", "ferret", "bear", "spider", "crab", "crystalRex" })
                {
                    if (said("JSON.stringify(placer.bigScene('stage', '" + kind + "'))") == "null") { report.AppendLine(kind + " alone: not staged"); continue; }
                    pump(800);
                    List<Truth> alone = Truths(said("JSON.stringify(placer.seenBoxes())"), covers);
                    Dictionary<string, int> strayAlone = new Dictionary<string, int>();
                    int readAlone = 0;
                    for (int i = 0; i < Math.Min(30, Frames); i++) { if (step(alone, strayAlone, i == 0 ? "eyes-alone-" + kind + ".png" : null)) readAlone++; Thread.Sleep(20); }
                    report.Append("alone, " + told(alone, readAlone, strayAlone).Replace(Environment.NewLine, "; ").TrimEnd(' ', ';') + Environment.NewLine);
                }

                // The turn, through her job's own hands into the page: a click away from every ally takes the page's stand-in
                // pointer, then three moves of 200 right turn the camera. Nothing real is pressed or moved.
                said("placer.bigScene('clear'), 'clear'");
                pump(500);
                int innerWide, innerTall;
                int.TryParse(said("String(innerWidth)"), out innerWide);
                int.TryParse(said("String(innerHeight)"), out innerTall);
                PageInput reach = new PageInput(mainframe.ModWebView("block-placer"), covers, innerWide, innerTall);
                Computer.ReflexReach = reach;
                bool fresh = step(new List<Truth>(), new Dictionary<string, int>(), null);
                double age;
                List<SkillsSighting> sighted = job.Eyes.Boxes(out age) ?? new List<SkillsSighting>();
                Rectangle client = Computer.ClientArea(window);
                Point spot = Point.Empty;
                foreach (double[] share in new[] { new[] { 0.2, 0.5 }, new[] { 0.8, 0.5 }, new[] { 0.5, 0.2 }, new[] { 0.2, 0.8 }, new[] { 0.8, 0.8 } })
                {
                    Point at = new Point(covers.X + (int)(covers.Width * share[0]), covers.Y + (int)(covers.Height * share[1]));
                    if (!sighted.Any(one => job.Sides.Of(one.Label) == SkillsSides.Ally && at.X >= one.X && at.X < one.X + one.Width && at.Y >= one.Y && at.Y < one.Y + one.Height)) { spot = at; break; }
                }
                string pressed = "no spot clear of an ally";
                bool locked = false;
                if (spot != Point.Empty && client.Width > 0 && client.Height > 0)
                {
                    job.Sides.Aim((spot.X - client.X) / (double)client.Width, (spot.Y - client.Y) / (double)client.Height);
                    reach.Borrow(spot);
                    if (!fresh) step(new List<Truth>(), new Dictionary<string, int>(), null);
                    pressed = job.Hands.Button("left", SkillsHands.TapFor, null) ?? "pressed";
                    locked = until(() => said("String(!!lockedEl())") == "true", 3000);
                }
                pump(200);
                string turnWas = said("String(placer.where().turn)");
                List<string> nudged = new List<string>();
                for (int i = 0; i < 3; i++) { nudged.Add(job.Hands.Nudge(200, 0) ?? "sent"); pump(60); }
                pump(200);
                string turnNow = said("String(placer.where().turn)");
                string raw = said("JSON.stringify(window.lookFrom && window.lookFrom.raw)");
                said("lockLet(), 'out'");
                double a, b;
                bool turned = double.TryParse(turnWas, NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(turnNow, NumberStyles.Float, CultureInfo.InvariantCulture, out b) && Math.Abs(b - a) > 30;
                report.AppendLine("turn by page input: left button " + pressed + " at " + (spot.X - covers.X) + "," + (spot.Y - covers.Y) + " in the page, stand-in pointer " + (locked ? "taken" : "not taken") + "; 3 moves of 200 right (" + string.Join(", ", nudged.ToArray()) + ") turned it from " + turnWas + " to " + turnNow + (turned ? ", so page moves turn it" : ", so they don't") + "; " + reach.Sent + " page events sent; last movementX/Y the page saw " + raw);
                if (!locked || !turned) faults.Add("turn by page input: pointer " + (locked ? "taken" : "not taken") + ", turn " + turnWas + " to " + turnNow);
                Computer.ReflexReach = null;

                // The real window in front and cursor, after: the same as before, and none of hers in front at any frame.
                IntPtr frontAfter = frontWas();
                Point cursorAfter = Cursor.Position;
                report.AppendLine("real window in front 0x" + frontBefore.ToString("X") + " before, 0x" + frontAfter.ToString("X") + " after; cursor " + cursorBefore.X + "," + cursorBefore.Y + " before, " + cursorAfter.X + "," + cursorAfter.Y + " after; frames with a test window in front " + testFront + ", with the cursor moved " + cursorMoved);
                if (testFront > 0 || frontAfter == window || SkillsGuard.Hers(frontAfter)) faults.Add("a window of this check came in front");

                // Released: the job stops, the detector is let go.
                job.Stop("check over");
                job = null;
                detector.Dispose();
                detector = null;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                strip[2] = strip[2].Replace("{released}", held().ToString(CultureInfo.InvariantCulture));
                report.AppendLine("released: " + memory() + (eyesOnCard ? " (the card's session closes after its grace)" : " (onnxruntime.dll stays mapped until she closes)"));
                if (full != null && fullSeen != null)
                {
                    StringBuilder boxes = new StringBuilder();
                    foreach (SkillsSighting one in fullSeen) boxes.AppendLine(one.Label + " " + one.Score.ToString("0.00", CultureInfo.InvariantCulture) + " at " + Math.Round(one.X - covers.X) + "," + Math.Round(one.Y - covers.Y) + " " + Math.Round(one.Width) + "x" + Math.Round(one.Height) + " in the page");
                    File.WriteAllText(Path.Combine(output, "eyes-boxes.txt"), boxes.ToString());
                    Pictured(full, covers, drawn, fullSeen, strip, Path.Combine(output, "eyes-picture.png"));
                }

                File.WriteAllText(Path.Combine(output, "eyes-report.txt"), report.ToString());
                checks.Add((faults.Count == 0 ? "PASS placer eyes: " : "FAIL placer eyes: " + string.Join("; ", faults.ToArray()) + " | ") + report.ToString().Replace(Environment.NewLine, " | "));
            }
            finally
            {
                Computer.ReflexReach = null;
                SkillsGuard.Front = frontWas;
                SkillsGuard.OwnWindow = IntPtr.Zero;
                if (job != null) job.Stop("check over");
                if (detector != null) detector.Dispose();
                if (grab != null) grab.Dispose();
                if (full != null) full.Dispose();
                foreach (int id in extras) page("placer.creatureGone(" + id + "), 'gone'", 3000);
                page("placer.bigScene('clear'), 'clear'", 3000);
            }
        }

        // The page's boxes in screen pixels.
        private static List<Truth> Truths(string json, Rectangle covers)
        {
            List<Truth> all = new List<Truth>();
            Func<string, string, double> num = (text, key) => { Match m = Regex.Match(text, "\"" + key + "\":(?<v>-?[0-9.eE+-]+)"); return m.Success ? double.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture) : 0; };
            double left = num(json, "left"), top = num(json, "top");
            foreach (Match box in Regex.Matches(json, "\\{\"id\":[^{}]*\\}"))
            {
                string one = box.Value;
                Match kind = Regex.Match(one, "\"kind\":\"(?<k>[^\"]+)\""), side = Regex.Match(one, "\"side\":\"(?<s>[^\"]+)\"");
                if (!kind.Success) continue;
                double x1 = num(one, "x1"), y1 = num(one, "y1"), x2 = num(one, "x2"), y2 = num(one, "y2");
                all.Add(new Truth { Kind = kind.Groups["k"].Value, Side = side.Success ? side.Groups["s"].Value : null, Box = RectangleF.FromLTRB((float)(covers.X + left + x1), (float)(covers.Y + top + y1), (float)(covers.X + left + x2), (float)(covers.Y + top + y2)) });
            }
            return all;
        }

        // Each page box against the detector's best box for it; found boxes matching none are counted by label.
        private static void Compare(List<Truth> truth, List<SkillsSighting> labels, Dictionary<string, int> stray)
        {
            bool[] used = new bool[labels.Count];
            foreach (Truth t in truth)
            {
                double best = 0;
                int at = -1;
                for (int i = 0; i < labels.Count; i++)
                {
                    double iou = Overlap(t.Box, new RectangleF((float)labels[i].X, (float)labels[i].Y, (float)labels[i].Width, (float)labels[i].Height));
                    if (iou > best) { best = iou; at = i; }
                }
                if (best >= 0.5) t.Hit5++;
                if (best < 0.3) continue;
                t.Hit3++;
                used[at] = true;
                int n;
                t.Labels.TryGetValue(labels[at].Label, out n);
                t.Labels[labels[at].Label] = n + 1;
            }
            for (int i = 0; i < labels.Count; i++)
                if (!used[i])
                {
                    int n;
                    stray.TryGetValue(labels[i].Label, out n);
                    stray[labels[i].Label] = n + 1;
                }
        }

        private static double Overlap(RectangleF a, RectangleF b)
        {
            RectangleF both = RectangleF.Intersect(a, b);
            double shared = both.Width * both.Height, all = a.Width * a.Height + b.Width * b.Height - shared;
            return all <= 0 ? 0 : shared / all;
        }

        // The frame at its real size: the page's boxes green by name, the detector's red by class and score, the strip below.
        private static void Pictured(Bitmap frame, Rectangle covers, List<Truth> truth, List<SkillsSighting> seen, string[] strip, string path)
        {
            const int Line = 24;
            using (Bitmap picture = new Bitmap(frame.Width, frame.Height + strip.Length * Line + 12, PixelFormat.Format24bppRgb))
            using (Graphics g = Graphics.FromImage(picture))
            using (Font font = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point))
            using (Font lines = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Point))
            using (Pen green = new Pen(Color.FromArgb(40, 220, 70), 2f))
            using (Pen red = new Pen(Color.FromArgb(235, 40, 40), 2f))
            using (SolidBrush greenFill = new SolidBrush(Color.FromArgb(40, 160, 60)))
            using (SolidBrush redFill = new SolidBrush(Color.FromArgb(200, 30, 30)))
            {
                g.Clear(Color.FromArgb(24, 26, 30));
                g.DrawImage(frame, 0, 0, frame.Width, frame.Height);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Action<RectangleF, string, Pen, Brush, bool> mark = (box, name, pen, fill, below) =>
                {
                    g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
                    SizeF size = g.MeasureString(name, font);
                    float y = below ? box.Bottom + 1 : box.Y - size.Height - 1;
                    g.FillRectangle(fill, box.X, y, size.Width, size.Height);
                    g.DrawString(name, font, Brushes.White, box.X, y);
                };
                foreach (Truth t in truth) mark(new RectangleF(t.Box.X - covers.X, t.Box.Y - covers.Y, t.Box.Width, t.Box.Height), t.Kind == "body" ? "her" : t.Kind == "crystalRex" ? "crystal rex" : t.Kind, green, greenFill, false);
                foreach (SkillsSighting one in seen) mark(new RectangleF((float)(one.X - covers.X), (float)(one.Y - covers.Y), (float)one.Width, (float)one.Height), one.Label + " " + one.Score.ToString("0.00", CultureInfo.InvariantCulture), red, redFill, true);
                for (int i = 0; i < strip.Length; i++) g.DrawString(strip[i], lines, Brushes.White, 10, frame.Height + 6 + i * Line);
                picture.Save(path, ImageFormat.Png);
            }
        }

        // The live readout's picture, before any layout code: a window of the page's own parts beside the running scene,
        // holding this run's values. Pictured, then taken away again.
        private void Readout(Func<string, string> said, Action<int> pump, string output, string typical, string worst, double cores, long memory)
        {
            const string Columns = "grid-template-columns:1fr 64px 64px";
            Func<string, string, string, string> row = (use, now, most) => "<div class=\"r\" style=\"" + Columns + "\"><span style=\"white-space:nowrap\">" + use + "</span><span class=\"s\">" + now + "</span><span class=\"s\">" + most + "</span></div>";
            string html = "<div class=\"win movable\" id=\"eyesReadout\" style=\"left:auto;right:16px;top:190px;transform:none;width:540px\">"
                + "<div class=\"wt\">EYES<span class=\"x\">&#10005;</span></div>"
                + "<div class=\"body\" style=\"height:auto\"><div class=\"side\" style=\"width:200px;white-space:nowrap\"><div class=\"sel\">NanoDet 416, processor</div><div style=\"color:var(--ink-3)\">YOLOX-s 640, card</div></div>"
                + "<div class=\"main\"><div class=\"list\"><div class=\"h\" style=\"" + Columns + "\"><span></span><span style=\"text-align:right\">Now</span><span>Worst</span></div>"
                + row("ms a look", typical, worst)
                + row("Processor", cores.ToString("0.00", CultureInfo.InvariantCulture) + " cores", "")
                + row("Memory", memory + " MB", "")
                + row("Graphics memory", "0 MB", "")
                + "</div></div></div></div>";
            said("(h => { const d = document.createElement('div'); d.innerHTML = h; document.body.appendChild(d.firstChild); return 'shown'; })(`" + html + "`)");
            pump(400);
            mainframe.PictureModWeb("block-placer", Path.Combine(output, "eyes-readout.png"));
            said("(e => { if (e) e.remove(); return 'gone'; })(document.getElementById('eyesReadout'))");
        }

        private static string Pct(List<double> values, double p)
        {
            if (values.Count == 0) return "?";
            List<double> s = new List<double>(values);
            s.Sort();
            return s[Math.Min(s.Count - 1, (int)(s.Count * p))].ToString("0.0", CultureInfo.InvariantCulture);
        }

        // A page capture drawn down to wide across, its shape kept, as the screen grab's copy was.
        private static Bitmap Scaled(Bitmap shot, int wide)
        {
            Bitmap frame = new Bitmap(wide, Math.Max(1, shot.Height * wide / Math.Max(1, shot.Width)), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(frame)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(shot, new Rectangle(0, 0, frame.Width, frame.Height)); }
            return frame;
        }

        private static string Rect(RectangleF r) { return Math.Round(r.X) + "," + Math.Round(r.Y) + " " + Math.Round(r.Width) + "x" + Math.Round(r.Height); }

        private static string Spread(List<double> values)
        {
            if (values.Count == 0) return "none";
            List<double> s = new List<double>(values);
            s.Sort();
            Func<double, string> at = p => s[Math.Min(s.Count - 1, (int)(s.Count * p))].ToString("0.00", CultureInfo.InvariantCulture);
            return "median " + at(0.5) + " ms, p95 " + at(0.95) + " ms, most " + s[s.Count - 1].ToString("0.00", CultureInfo.InvariantCulture) + " ms";
        }
    }
}
#endif
