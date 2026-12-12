#if !CROSS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

namespace CapriDesktop
{
    // Her eyes' detector on the card: NanoDet-Plus 416 through the Windows ML built into Windows, the model carried in
    // her own exe. One session for every job, made off her thread when a job's eyes start, let go a while after the last.
    internal sealed class SkillsCard : ISkillsDetector, IDisposable
    {
        internal const int Size = 416;
        internal const float Cut = 0.35f, Overlap = 0.45f;
        internal const string Resource = "Capri.Eyes.NanoDet416.onnx";
        private static readonly float[] Mean = { 103.53f, 116.28f, 123.675f }, Scale = { 1 / 57.375f, 1 / 57.12f, 1 / 58.395f };
        private static readonly int[] Strides = { 8, 16, 32, 64 };
        internal static readonly string[] Names = { "person", "bicycle", "car", "motorcycle", "airplane", "bus", "train", "truck", "boat", "traffic light", "fire hydrant", "stop sign", "parking meter", "bench", "bird", "cat", "dog", "horse", "sheep", "cow", "elephant", "bear", "zebra", "giraffe", "backpack", "umbrella", "handbag", "tie", "suitcase", "frisbee", "skis", "snowboard", "sports ball", "kite", "baseball bat", "baseball glove", "skateboard", "surfboard", "tennis racket", "bottle", "wine glass", "cup", "fork", "knife", "spoon", "bowl", "banana", "apple", "sandwich", "orange", "broccoli", "carrot", "hot dog", "pizza", "donut", "cake", "chair", "couch", "potted plant", "bed", "dining table", "toilet", "tv", "laptop", "mouse", "remote", "keyboard", "cell phone", "microwave", "oven", "toaster", "sink", "refrigerator", "book", "clock", "vase", "scissors", "teddy bear", "hair drier", "toothbrush" };

        // Jobs take the card unless a check holds its own detectors; the model's bytes and the grace are a check's to set.
        internal static volatile bool Use = true;
        internal static Func<byte[]> Bytes = OwnBytes;
        internal static int GraceMs = 30000;

        private static readonly object gate = new object(), evaluating = new object();
        private static int users;
        private static bool making, failed;
        private static LearningModel model;
        private static LearningModelSession session;
        private static string input, output;
        private static bool closing;
        private const string Closing = "eyes card close";
        private static string fault;

        private readonly float[] planes = new float[3 * Size * Size];
        private int let;

        private SkillsCard() { }

        public string Name { get { return "NanoDet-Plus 416 on the card"; } }
        internal static bool Ready { get { lock (gate) return session != null; } }
        internal static bool Making { get { lock (gate) return making; } }
        internal static string Fault { get { lock (gate) return fault; } }

        // A job's hold on the card. The session is asked for on first hold; a failed one is tried again after every hold ends.
        internal static SkillsCard Take()
        {
            lock (gate)
            {
                users++;
                if (closing) { Clock.Stop(Closing); closing = false; }
                if (session == null && !making && !failed)
                {
                    making = true;
                    ThreadPool.QueueUserWorkItem(delegate { Make(); });
                }
            }
            return new SkillsCard();
        }

        // Its hold let go; once none are left the session closes after the grace, unless a job takes it first.
        public void Dispose()
        {
            if (Interlocked.Exchange(ref let, 1) != 0) return;
            lock (gate)
            {
                if (--users > 0) return;
                users = 0;
                failed = false;
                closing = true;
                Clock.After(Closing, TimeSpan.FromMilliseconds(GraceMs), delegate { ThreadPool.QueueUserWorkItem(delegate { Close(); }); });
            }
        }

        private static byte[] OwnBytes()
        {
            using (Stream carried = typeof(SkillsCard).Assembly.GetManifestResourceStream(Resource))
            {
                if (carried == null) throw new FileNotFoundException("the eyes model isn't in this build");
                using (MemoryStream copy = new MemoryStream()) { carried.CopyTo(copy); return copy.ToArray(); }
            }
        }

        private static void Make()
        {
            LearningModel loaded = null;
            LearningModelSession made = null;
            string why = null;
            try
            {
                // Windows' own memory stream: Windows ML clones the stream it reads, which a .NET stream's wrapper can't.
                InMemoryRandomAccessStream memory = new InMemoryRandomAccessStream();
                memory.WriteAsync(Bytes().AsBuffer()).AsTask().Wait();
                memory.Seek(0);
                loaded = LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(memory));
                made = new LearningModelSession(loaded, new LearningModelDevice(LearningModelDeviceKind.DirectXHighPerformance));
            }
            catch (Exception caught) { why = caught.GetType().Name + " 0x" + caught.HResult.ToString("X8") + " " + caught.Message.Trim(); }
            lock (gate)
            {
                making = false;
                if (why == null && users > 0)
                {
                    model = loaded;
                    session = made;
                    input = loaded.InputFeatures.First().Name;
                    output = loaded.OutputFeatures.First().Name;
                    fault = null;
                    return;
                }
                if (why != null) { failed = true; fault = why; }
            }
            if (made != null) made.Dispose();
            if (loaded != null) loaded.Dispose();
            if (why != null) Brain.Log("eyes", -1, "The card couldn't take her eyes; she plays without them: " + why);
        }

        private static void Close()
        {
            lock (evaluating)
            {
                LearningModelSession was;
                LearningModel wasModel;
                lock (gate)
                {
                    if (users > 0 || !closing) return;
                    closing = false;
                    was = session;
                    wasModel = model;
                    session = null;
                    model = null;
                }
                if (was != null) was.Dispose();
                if (wasModel != null) wasModel.Dispose();
                // What still holds the card's memory is let go by the collector; once, when the last job is long gone.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        // Boxes in the frame's pixels; none while the session is being made, has failed or is closed.
        public List<SkillsSighting> Find(SkillsFrame frame)
        {
            List<SkillsSighting> found = new List<SkillsSighting>();
            if (frame == null || frame.Bgra == null || frame.Width < 2 || frame.Height < 2) return found;
            double fit = Math.Min((double)Size / frame.Width, (double)Size / frame.Height);
            int w = (int)Math.Round(frame.Width * fit), h = (int)Math.Round(frame.Height * fit), padX = (Size - w) / 2, padY = (Size - h) / 2;
            float[] d;
            int rows, cols;
            lock (evaluating)
            {
                LearningModelSession now;
                string inName, outName;
                lock (gate) { now = session; inName = input; outName = output; }
                if (now == null) return found;
                Fill(frame, w, h, padX, padY, planes);
                // Each frame's tensors closed at once: left to the collector, their card memory outlives the session.
                LearningModelBinding binding = new LearningModelBinding(now);
                using (TensorFloat frameIn = TensorFloat.CreateFromArray(new long[] { 1, 3, Size, Size }, planes))
                {
                    binding.Bind(inName, frameIn);
                    using (TensorFloat result = (TensorFloat)now.Evaluate(binding, "eyes").Outputs[outName])
                    {
                        long[] shape = result.Shape.ToArray();
                        rows = (int)shape[1];
                        cols = (int)shape[2];
                        d = result.GetAsVectorView().ToArray();
                    }
                }
                binding.Clear();
            }
            foreach (float[] b in Boxes(d, rows, cols))
                found.Add(new SkillsSighting { Label = Names[(int)b[5]], Score = b[4], X = (b[0] - padX) / fit, Y = (b[1] - padY) / fit, Width = (b[2] - b[0]) / fit, Height = (b[3] - b[1]) / fit });
            return found;
        }

        // The frame letterboxed into the model's three planes, bilinear, grey around it, less the mean and scaled.
        private static void Fill(SkillsFrame frame, int w, int h, int padX, int padY, float[] plane)
        {
            byte[] px = frame.Bgra;
            int width = frame.Width, height = frame.Height, stride = frame.Stride, area = Size * Size;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int at = y * Size + x;
                    float b = 114, g = 114, r = 114;
                    if (x >= padX && x < padX + w && y >= padY && y < padY + h)
                    {
                        double sx = Math.Min(width - 1.001, Math.Max(0, (x - padX + 0.5) * width / w - 0.5)), sy = Math.Min(height - 1.001, Math.Max(0, (y - padY + 0.5) * height / h - 0.5));
                        int x0 = (int)sx, y0 = (int)sy;
                        float fx = (float)(sx - x0), fy = (float)(sy - y0);
                        int p00 = y0 * stride + x0 * 4, p01 = p00 + 4, p10 = p00 + stride, p11 = p10 + 4;
                        b = Mix(px[p00], px[p01], px[p10], px[p11], fx, fy);
                        g = Mix(px[p00 + 1], px[p01 + 1], px[p10 + 1], px[p11 + 1], fx, fy);
                        r = Mix(px[p00 + 2], px[p01 + 2], px[p10 + 2], px[p11 + 2], fx, fy);
                    }
                    plane[at] = (b - Mean[0]) * Scale[0];
                    plane[area + at] = (g - Mean[1]) * Scale[1];
                    plane[2 * area + at] = (r - Mean[2]) * Scale[2];
                }
        }

        private static float Mix(byte a, byte b, byte c, byte d, float fx, float fy) { return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy; }

        // Each place on the four grids: its best class over the cut, its four sides from eight bins each, then the
        // overlapping boxes of lower score dropped. Each box is x1, y1, x2, y2, score, class, in the model's pixels.
        internal static List<float[]> Boxes(float[] d, int rows, int cols)
        {
            List<float[]> boxes = new List<float[]>();
            int row = 0;
            float[] side = new float[4];
            foreach (int s in Strides)
            {
                int grid = (Size + s - 1) / s;
                for (int gy = 0; gy < grid; gy++)
                    for (int gx = 0; gx < grid && row < rows; gx++, row++)
                    {
                        int at = row * cols, label = 0;
                        float best = 0;
                        for (int c = 0; c < Names.Length; c++) if (d[at + c] > best) { best = d[at + c]; label = c; }
                        if (best < Cut) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int bins = at + Names.Length + k * 8;
                            float most = float.MinValue, sum = 0, mean = 0;
                            for (int i = 0; i < 8; i++) most = Math.Max(most, d[bins + i]);
                            for (int i = 0; i < 8; i++) { float e = (float)Math.Exp(d[bins + i] - most); sum += e; mean += e * i; }
                            side[k] = mean / sum * s;
                        }
                        float cx = gx * s, cy = gy * s;
                        boxes.Add(new[] { cx - side[0], cy - side[1], cx + side[2], cy + side[3], best, label });
                    }
            }
            boxes.Sort((a, b) => b[4].CompareTo(a[4]));
            List<float[]> kept = new List<float[]>();
            foreach (float[] b in boxes)
            {
                bool clash = false;
                foreach (float[] k in kept)
                {
                    float w = Math.Min(b[2], k[2]) - Math.Max(b[0], k[0]), h = Math.Min(b[3], k[3]) - Math.Max(b[1], k[1]);
                    if (w <= 0 || h <= 0) continue;
                    float both = w * h, union = (b[2] - b[0]) * (b[3] - b[1]) + (k[2] - k[0]) * (k[3] - k[1]) - both;
                    if (both / union > Overlap) { clash = true; break; }
                }
                if (!clash) kept.Add(b);
            }
            return kept;
        }
    }
}
#endif
