using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace CapriDesktop
{
    // One frame as raw BGRA rows, so a detector in another process can take the same call without GDI on both sides.
    internal sealed class SkillsFrame
    {
        internal byte[] Bgra;
        internal int Width, Height, Stride;
        internal long Number;
    }

    // Frame in, boxes out, in frame pixels.
    internal interface ISkillsDetector
    {
        string Name { get; }
        List<SkillsSighting> Find(SkillsFrame frame);
    }

    // When GameWatch feeds GameSense once a skills job wants frames faster: by time gone, never by frames counted, so it
    // stays at 10 a second at 30 or 60. The kept frame already goes by time.
    internal sealed class SkillsPace
    {
        private double sensed = double.NegativeInfinity;
        internal const double SenseEvery = 0.1;

        internal bool Sense(double seconds) { if (seconds - sensed < SenseEvery - 0.002) return false; sensed = seconds; return true; }
    }

    // A skills job's eyes: GameWatch offers its window's latest frame, one thread reads it with each detector and twice
    // a second with Windows OCR, and brains read the boxes in screen pixels. A frame not read in time is dropped.
    internal sealed class SkillsEyes : ISkillsEyes
    {
        internal const int Wide = 640, WordsMost = 32;
        internal const double NoticeFor = 0.5, ReadEvery = 0.5, StaleAfter = 0.5;
        internal readonly int Rate;
        // Trimmed for a game's load: half its rate, and the words read once a second.
        internal static volatile bool Halved;
        internal int RateNow { get { return Halved ? Math.Max(1, Rate / 2) : Rate; } }
        internal readonly IntPtr Window;
        internal readonly List<ISkillsDetector> Detectors = new List<ISkillsDetector>();
        // The words on a frame; Windows OCR unless a check stands in.
        internal Func<SkillsFrame, List<SkillsSighting>> Read = OcrWords;
        internal int Found, Offered, Dropped, Reads, Masked;
        // Screen rectangles of the game's own interface (a minimap, a hotbar): a detector's box centred in one is dropped.
        // Words are kept there, since interface text is often what a reflex reads.
        private Rectangle[] masks = new Rectangle[0];
        internal void Mask(IEnumerable<Rectangle> areas) { lock (gate) masks = areas == null ? new Rectangle[0] : new List<Rectangle>(areas).ToArray(); }
        internal double ReadMs;
        internal Action<List<SkillsSighting>, bool, long, double> Evidence;
        private readonly object gate = new object();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly AutoResetEvent ready = new AutoResetEvent(false);
        private readonly Stack<SkillsFrame> spares = new Stack<SkillsFrame>(new[] { new SkillsFrame(), new SkillsFrame() });
        private SkillsFrame waiting, reading = new SkillsFrame();
        private Rectangle waitingCovers;
        private double waitingAt;
        private readonly Dictionary<string, KeyValuePair<double, double>> notices = new Dictionary<string, KeyValuePair<double, double>>();
        private List<SkillsSighting> words = new List<SkillsSighting>(), seen = new List<SkillsSighting>();
        private Rectangle seenCovers;
        private double seenAt = double.NegativeInfinity, seenFrom = double.NegativeInfinity, readAt = double.NegativeInfinity;
        private Thread thread;
        private volatile bool stopping;

        internal SkillsEyes(IntPtr window, int rate)
        {
            Window = window;
            Rate = Math.Max(1, Math.Min(60, rate));
            Clock = () => clock.Elapsed.TotalSeconds;
        }

        // Seconds on its own clock; a check sets it by hand.
        internal Func<double> Clock;
        internal double Now { get { return Clock(); } }
        internal Thread Thread { get { lock (gate) return thread; } }

        internal void Start()
        {
            lock (gate)
            {
                if (thread != null || stopping) return;
                thread = new Thread(Reading) { IsBackground = true, Name = "Skills eyes" };
                thread.Start();
            }
        }

        // Tells the thread to end, without waiting for it.
        internal void Signal()
        {
            lock (gate) stopping = true;
            try { ready.Set(); }
            catch (ObjectDisposedException) { }
        }

        internal void Stop() { Stop(2000); }

        // Ends the thread within most ms and lets go of every frame; its signal goes once the thread has ended.
        internal void Stop(int most)
        {
            Thread ending;
            Signal();
            lock (gate) ending = thread;
            bool ended = ending == null || (ending != Thread.CurrentThread && ending.Join(Math.Max(0, most)));
            if (ended) ready.Close();
            lock (gate)
            {
                thread = null;
                waiting = reading = null;
                spares.Clear();
                seen = new List<SkillsSighting>();
                words = new List<SkillsSighting>();
                notices.Clear();
            }
        }

        // The latest frame of the window, covering this screen rectangle, copied 640 wide into a spare buffer. The
        // caller keeps its bitmap.
        internal void Offer(Bitmap frame, Rectangle covers)
        {
            if (frame == null || covers.Width <= 0 || covers.Height <= 0 || stopping || SkillsGuard.Front() != Window) return;
            SkillsFrame into;
            lock (gate)
            {
                // A spare, or else the frame still waiting, which this newer one replaces.
                if (spares.Count > 0) into = spares.Pop();
                else if (waiting != null) { into = waiting; waiting = null; Dropped++; }
                else return;
            }
            bool copied = Copy(frame, into);
            lock (gate)
            {
                if (stopping) return;
                if (!copied) { spares.Push(into); return; }
                into.Number = ++Offered;
                if (waiting != null) { Dropped++; spares.Push(waiting); }
                waiting = into;
                waitingCovers = covers;
                waitingAt = Now;
            }
            try { ready.Set(); }
            catch (ObjectDisposedException) { }
        }

        // A GameSense moment, seen for half a second over the whole game.
        internal void Notice(string kind, double strength)
        {
            string label = kind == "hurt" || kind == "bar_drop" ? "hit" : kind;
            if (label != "flash" && label != "hit" && label != "cut" && label != "dark") return;
            lock (gate) notices[label] = new KeyValuePair<double, double>(Now, Math.Max(0, Math.Min(1, strength)));
        }

        // What is in view now, in screen pixels: nothing while the window is out of front or no frame came lately.
        public List<SkillsSighting> Labels()
        {
            List<SkillsSighting> all = new List<SkillsSighting>();
            if (SkillsGuard.Front() != Window) return all;
            lock (gate)
            {
                double now = Now;
                if (now - seenAt > StaleAfter) return all;
                all.AddRange(seen);
                foreach (KeyValuePair<string, KeyValuePair<double, double>> notice in notices)
                    if (now - notice.Value.Key < NoticeFor)
                        all.Add(new SkillsSighting { Label = notice.Key, Score = notice.Value.Value, X = seenCovers.X, Y = seenCovers.Y, Width = seenCovers.Width, Height = seenCovers.Height });
            }
            return all;
        }

        // The latest read frame's boxes in screen pixels, in front or not, and how long ago that frame was offered; null
        // before any frame is read.
        internal List<SkillsSighting> Boxes(out double age)
        {
            lock (gate)
            {
                age = Now - seenFrom;
                return double.IsNegativeInfinity(seenFrom) ? null : new List<SkillsSighting>(seen);
            }
        }

        // The eyes never act; hands are their own hooks.
        public bool Act(string hook, Dictionary<string, object> values) { return false; }

        private void Reading()
        {
            while (true)
            {
                ready.WaitOne(250);
                SkillsFrame frame;
                Rectangle covers;
                double offered;
                lock (gate)
                {
                    if (stopping) return;
                    if (waiting == null) continue;
                    frame = waiting;
                    waiting = null;
                    covers = waitingCovers;
                    offered = waitingAt;
                    if (reading != null) spares.Push(reading);
                    reading = frame;
                }
                // Out of front its labels are never read, so neither the detectors nor OCR run.
                if (SkillsGuard.Front() != Window) continue;
                List<SkillsSighting> found = new List<SkillsSighting>();
                foreach (ISkillsDetector detector in Detectors.ToArray())
                {
                    try { List<SkillsSighting> boxes = detector.Find(frame); if (boxes != null) found.AddRange(boxes); }
                    catch (Exception caught) { CapriDesktop.Brain.Caught(caught); }
                }
                bool freshWords = false;
                if (Now - readAt >= (Halved ? ReadEvery * 2 : ReadEvery) && Read != null)
                {
                    readAt = Now;
                    Stopwatch took = Stopwatch.StartNew();
                    List<SkillsSighting> read = null;
                    try { read = Read(frame); }
                    catch (Exception caught) { CapriDesktop.Brain.Caught(caught); }
                    ReadMs = took.Elapsed.TotalMilliseconds;
                    Reads++;
                    if (read != null)
                    {
                        read.Sort((a, b) => (b.Width * b.Height).CompareTo(a.Width * a.Height));
                        if (read.Count > WordsMost) read.RemoveRange(WordsMost, read.Count - WordsMost);
                        words = read;
                        freshWords = true;
                    }
                }
                int detected = found.Count, masked = 0;
                found.AddRange(words);
                List<SkillsSighting> placed = new List<SkillsSighting>(found.Count);
                double sx = (double)covers.Width / frame.Width, sy = (double)covers.Height / frame.Height;
                Rectangle[] hidden;
                lock (gate) hidden = masks;
                for (int i = 0; i < found.Count; i++)
                {
                    SkillsSighting s = found[i];
                    if (s == null) continue;
                    SkillsSighting at = new SkillsSighting { Label = s.Label, Score = s.Score, X = covers.X + s.X * sx, Y = covers.Y + s.Y * sy, Width = s.Width * sx, Height = s.Height * sy };
                    if (i < detected && Inside(hidden, at.X + at.Width / 2, at.Y + at.Height / 2)) { masked++; continue; }
                    placed.Add(at);
                }
                if (Evidence != null && !stopping && SkillsGuard.Front() == Window)
                    Evidence(placed, freshWords, frame.Number, offered);
                lock (gate)
                {
                    if (stopping) return;
                    seen = placed;
                    Masked += masked;
                    seenCovers = covers;
                    seenAt = Now;
                    seenFrom = offered;
                    Found++;
                }
            }
        }

        private static bool Inside(Rectangle[] areas, double x, double y)
        {
            foreach (Rectangle area in areas) if (x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom) return true;
            return false;
        }

        // The frame 640 wide (or its own width when narrower), height to match, into the buffer's own bytes.
        private static bool Copy(Bitmap frame, SkillsFrame into)
        {
            int width = Math.Min(Wide, frame.Width), height = Math.Max(1, (int)Math.Round((double)frame.Height * width / frame.Width));
            int stride = width * 4;
            if (into.Bgra == null || into.Bgra.Length < stride * height) into.Bgra = new byte[stride * height];
            try
            {
                Bitmap source = frame;
                Bitmap small = null;
                try
                {
                    if (frame.Width != width || frame.Height != height || frame.PixelFormat != PixelFormat.Format32bppArgb)
                    {
                        small = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.Bilinear;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(frame, new Rectangle(0, 0, width, height), new Rectangle(0, 0, frame.Width, frame.Height), GraphicsUnit.Pixel);
                        }
                        source = small;
                    }
                    BitmapData locked = source.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try { for (int row = 0; row < height; row++) Marshal.Copy(IntPtr.Add(locked.Scan0, row * locked.Stride), into.Bgra, row * stride, stride); }
                    finally { source.UnlockBits(locked); }
                }
                finally { if (small != null) small.Dispose(); }
                into.Width = width;
                into.Height = height;
                into.Stride = stride;
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (ExternalException) { return false; }
            catch (ObjectDisposedException) { return false; }
        }

        // Windows OCR's words as labels "word:<text>", each with its own box. A picture is made for the read and let go.
        private static List<SkillsSighting> OcrWords(SkillsFrame frame)
        {
            if (!Ocr.Ready) return null;
            List<SkillsSighting> found = new List<SkillsSighting>();
            using (Bitmap picture = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb))
            {
                BitmapData locked = picture.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { for (int row = 0; row < frame.Height; row++) Marshal.Copy(frame.Bgra, row * frame.Stride, IntPtr.Add(locked.Scan0, row * locked.Stride), frame.Width * 4); }
                finally { picture.UnlockBits(locked); }
                foreach (ReadWord word in Ocr.Words(picture, 2, 400))
                {
                    string text = (word.Text ?? "").Trim().ToLowerInvariant();
                    if (text.Length == 0) continue;
                    found.Add(new SkillsSighting { Label = "word:" + text, Score = 1, X = word.Box.X, Y = word.Box.Y, Width = word.Box.Width, Height = word.Box.Height });
                }
            }
            return found;
        }
    }
}
