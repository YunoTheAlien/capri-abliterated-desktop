using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace DesktopNeon
{
    // A little heart beside her head, in its own window as her chat bubble is, never in a model's frames. Something she
    // likes fills an empty heart with a + as it rises; something she dislikes drains a full one with a - as it sinks.
    internal sealed class HeartMark : Overlay
    {
        internal const double Length = 1.1;
        private readonly Clock.Frames ticks = new Clock.Frames("Heart mark");
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private bool liked;
#if CHECKS
        internal bool Liked { get { return liked; } }
#endif
        private float scale = 1;
        private Point at;

        internal HeartMark() : base("DesktopNeon heart")
        {
            ClickThrough = true;
            ticks.Tick += delegate { Step(); };
        }

        internal static Size Measure(float s) { return new Size((int)Math.Round(64 * s), (int)Math.Round(76 * s)); }

        // Shown with its heart's middle at the point given; one showing starts again.
        internal void Show(bool likedIt, Point middle, float s, Rectangle screen)
        {
            liked = likedIt;
            scale = Math.Max(0.35f, s);
            Size size = Measure(scale);
            int x = Math.Max(screen.Left, Math.Min(screen.Right - size.Width, middle.X - size.Width / 2));
            int y = Math.Max(screen.Top, Math.Min(screen.Bottom - size.Height, middle.Y - size.Height / 2));
            at = new Point(x, y);
            watch.Reset();
            watch.Start();
            Step();
            ticks.Start();
        }

        private void Step()
        {
            double t = watch.Elapsed.TotalSeconds / Length;
            if (t >= 1) { ticks.Stop(); Hide(); return; }
            Present(Frame(t, liked, scale), at);
        }

        // One frame, progress 0 to 1: the fill rises (liked) or falls (disliked) over the first two thirds, the heart drifts
        // up or down, and the last third fades out.
        internal static Bitmap Frame(double progress, bool liked, float s)
        {
            Size size = Measure(s);
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            double p = Math.Max(0, Math.Min(1, progress));
            double grow = Math.Min(1, p / 0.66);
            double fill = liked ? 0.1 + 0.9 * grow : 1 - grow * 0.95;
            double fade = p < 0.66 ? 1 : 1 - (p - 0.66) / 0.34;
            int alpha = (int)Math.Round(255 * Math.Max(0, Math.Min(1, fade)));
            float drift = (float)((liked ? -1 : 1) * 12 * s * p);
            float size12 = 3.4f * s, cx = 26 * s, cy = 40 * s + drift;
            Color rose = Neon.Rose, sign = liked ? Neon.Cyan : Neon.Rose;
            using (Graphics graphics = Graphics.FromImage(image))
            using (GraphicsPath heart = Path(cx, cy, size12))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                RectangleF box = heart.GetBounds();
                using (Brush inside = new SolidBrush(Color.FromArgb(alpha, 8, 6, 12))) graphics.FillPath(inside, heart);
                float level = box.Bottom - box.Height * (float)fill;
                graphics.SetClip(new RectangleF(0, level, size.Width, size.Height));
                using (Brush full = new SolidBrush(Color.FromArgb(alpha, rose))) graphics.FillPath(full, heart);
                graphics.ResetClip();
                using (Pen edge = new Pen(Color.FromArgb(alpha, rose), Math.Max(1.5f, 2.6f * s))) graphics.DrawPath(edge, heart);
                using (Pen mark = new Pen(Color.FromArgb(alpha, sign), Math.Max(2f, 3.4f * s)))
                {
                    float x = box.Right + 6 * s, y = box.Top + 2 * s, half = 5.5f * s;
                    graphics.DrawLine(mark, x, y, x + 2 * half, y);
                    if (liked) graphics.DrawLine(mark, x + half, y - half, x + half, y + half);
                }
            }
            return image;
        }

        // The Support key's heart, 12 by 11 at size 1, centred on the point given.
        internal static GraphicsPath Path(float middleX, float middleY, float size)
        {
            PointF[] points =
            {
                new PointF(6, 10.4f), new PointF(6, 10.4f), new PointF(0.8f, 7), new PointF(0.8f, 3.8f),
                new PointF(0.8f, 2), new PointF(2.2f, 0.8f), new PointF(3.7f, 0.8f),
                new PointF(4.8f, 0.8f), new PointF(5.6f, 1.5f), new PointF(6, 2.3f),
                new PointF(6.4f, 1.5f), new PointF(7.2f, 0.8f), new PointF(8.3f, 0.8f),
                new PointF(9.8f, 0.8f), new PointF(11.2f, 2), new PointF(11.2f, 3.8f),
                new PointF(11.2f, 7), new PointF(6, 10.4f), new PointF(6, 10.4f)
            };
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(middleX + (points[i].X - 6) * size, middleY + (points[i].Y - 5.6f) * size);
            GraphicsPath heart = new GraphicsPath();
            heart.AddBeziers(points);
            heart.CloseFigure();
            return heart;
        }
    }

    internal sealed partial class Companion
    {
        private readonly HeartMark heartMark = new HeartMark();

        // For the checks: her heart shows in a smoke run too.
        private bool heartInTest;

        // Her little heart for something she liked or disliked; nothing for one that left her as she was. It makes no sound:
        // the touch or moment that brought it has its own, and a chime straight after it was heard as the same sound twice.
        private void HeartFor(int worth)
        {
            if (worth == 0 || ((instant || testing) && !heartInTest) || hidden || !preferences.Motion || !IsHandleCreated) return;
            if (InvokeRequired) { BeginInvoke((Action)delegate { HeartFor(worth); }); return; }
            try
            {
                Rectangle body = BodyOnScreen(anchor, seat != null || riding || onPanel ? PerchedBody : Body);
                if (body.Width <= 0 || body.Height <= 0) return;
                // Two thirds of its first size, which read half again too big beside her.
                float s = Math.Max(0.4f, body.Height / 450f);
                Point middle = new Point(body.Right - body.Width / 6, body.Top + body.Height / 10);
                // Where her model's anchors place it on this frame, at their size, when the fit or the pack places it.
                PointF placed;
                float placedSize;
                if (FittedSpot(Wear.HeartPoint, out placed, out placedSize)) { middle = Point.Round(placed); s = Math.Max(0.4f, s * placedSize); }
                heartMark.Show(worth > 0, middle, s, System.Windows.Forms.Screen.FromRectangle(body).WorkingArea);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

#if CHECKS
        // Run separately on fresh test data. Scoring an act changes her mood and repeat timers.
        private void SmokeNegativeHeart(List<string> checks, string output)
        {
            string act = null;
            int least = 0;
            foreach (Acts.Act one in Acts.Stock)
            {
                int weight = Worth(one.Name);
                if (weight < least) { least = weight; act = one.Name; }
            }
            if (act == null) throw new Exception("No disliked stock act for " + Personalities.Chosen);
            bool prior = heartInTest;
            try
            {
                heartInTest = true;
                heartMark.Hide();
                Did(act);
                if (!heartMark.Visible || heartMark.Liked)
                    throw new Exception("Expected a minus heart for " + act + " (" + least + "), last act " + Acts.Last);
                using (Bitmap frame = HeartMark.Frame(0.4, heartMark.Liked, 1))
                    frame.Save(Path.Combine(output, "heart-negative.png"), ImageFormat.Png);
                checks.Add("PASS " + act + " (" + least + " for " + Personalities.Chosen + ") shows a draining minus heart");
            }
            finally { heartInTest = prior; heartMark.Hide(); }
        }

        // Her heart's frames: liked fills from near empty to full and rises, disliked drains and sinks, both fade at the end;
        // it makes no sound.
        private void SmokeHeartMark(List<string> checks, string output)
        {
            Func<Bitmap, int> rose = delegate(Bitmap image)
            {
                int count = 0;
                Color want = Neon.Rose;
                for (int y = 0; y < image.Height; y++)
                    for (int x = 0; x < image.Width; x++)
                    {
                        Color c = image.GetPixel(x, y);
                        if (c.A > 200 && Math.Abs(c.R - want.R) < 40 && Math.Abs(c.G - want.G) < 40 && Math.Abs(c.B - want.B) < 40) count++;
                    }
                return count;
            };
            int likedStart, likedFull, dislikedStart, dislikedEnd, faded;
            using (Bitmap a = HeartMark.Frame(0.02, true, 1)) likedStart = rose(a);
            using (Bitmap b = HeartMark.Frame(0.66, true, 1)) { likedFull = rose(b); b.Save(Path.Combine(output, "heart-liked.png"), ImageFormat.Png); }
            using (Bitmap c = HeartMark.Frame(0.02, false, 1)) dislikedStart = rose(c);
            using (Bitmap d = HeartMark.Frame(0.66, false, 1)) { dislikedEnd = rose(d); d.Save(Path.Combine(output, "heart-disliked.png"), ImageFormat.Png); }
            using (Bitmap e = HeartMark.Frame(0.99, true, 1)) faded = rose(e);
            if (likedFull <= likedStart * 2 || dislikedEnd * 2 >= dislikedStart || faded >= likedFull / 4)
                throw new Exception("Her heart's frames went wrong: liked " + likedStart + " to " + likedFull + ", disliked " + dislikedStart + " to " + dislikedEnd + ", faded " + faded);
            // Its window beside a body on screen, liked then disliked, each starting again over the last.
            Rectangle screen = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            try
            {
                heartMark.Show(true, new Point(screen.Left + 200, screen.Top + 200), 1, screen);
                bool shown = heartMark.Visible && heartMark.Width == HeartMark.Measure(1).Width;
                heartMark.Show(false, new Point(screen.Right + 50, screen.Top + 200), 1, screen);
                bool kept = heartMark.Visible && heartMark.Right <= screen.Right;
                if (!shown || !kept) throw new Exception("Her heart didn't show beside her: shown " + shown + ", kept on screen at the edge " + kept);
            }
            finally { heartMark.Hide(); }
            checks.Add("PASS her little heart: in its own window beside her head, a liked moment fills it with a + as it rises, a disliked one drains it with a - as it sinks, it fades out, it stays on screen at an edge, and it makes no sound (SmokeGrabSounds)");
        }
#endif
    }
}
