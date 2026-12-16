using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her crash is a five-second Windows blue screen with a quick way out and no changes to the PC (Lachy), with her
    // asleep on its first line. Her stop code is the tell; owning up, she glitches and her ":(" turns to ":)".
    internal sealed class ChaosScreen : Overlay
    {
        internal const double Seconds = 5, RevealAt = 3.7;
        internal const string StopCode = "CHOOM_OVERFLOW", Failed = "capri.sys", Punchline = "jk. you're fine, choom";
        // Windows' wording, broken where it breaks at 1080p.
        private static readonly string[] Message = { "Your PC ran into a problem and needs to restart. We're", "just collecting some error info, and then we'll restart for", "you." };
        private static readonly Color Blue = Color.FromArgb(0, 120, 215);
        // Where she lies on that 1080p screen: the middle of her lying cells, their top and her size. Her legs hang off the end of
        // the first line.
        internal const float LieMiddle = 1030, LieTop = 196, LieSize = 1.4f;
        private const double FrameTime = 0.08;
        private readonly Rectangle room;
        private readonly Stopwatch clock;
        private readonly Clock.Frames ticks = new Clock.Frames("ChaosScreen");
        private readonly Func<bool> blocked;
        private readonly Clip rest, glitch, talk;
        // Made once. StringFormat.GenericTypographic builds a new one on every read, and this paints
        // twenty five times a second.
        private readonly StringFormat exact = new StringFormat(Look.Exact);
        private Native.Surface surface;
        private double born, drawAt;
        internal readonly bool Motion;
        internal int Percent;
        internal bool Revealed;
        internal Func<bool> EscDown = delegate { return (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0; };

        // She sleeps in rest, glitches once in glitch when she owns up, then talks in talk: her lying clips.
        internal ChaosScreen(Rectangle area, Stopwatch time, bool motion, Func<bool> fullScreen, Clip rest, Clip glitch, Clip talk) : base("Capri fake crash")
        {
            room = area;
            clock = time;
            Motion = motion;
            blocked = fullScreen;
            this.rest = rest;
            this.glitch = glitch;
            this.talk = talk;
            ticks.Interval = 40;
            ticks.Tick += delegate
            {
                try { Advance(clock.Elapsed.TotalSeconds); }
                catch (Exception) { Close(); }
            };
        }

        internal Bitmap Canvas { get { return surface == null ? null : surface.Image; } }
        internal bool Running { get { return ticks.Enabled; } }
        // When its five seconds started on her clock, so her smoke test can step it from there however long its first frame took.
        internal double Started { get { return born; } }
        internal string Said { get { return Brain.HerName.ToUpperInvariant() + " // CHAOS\nFAKE CRASH\n" + (Revealed ? ":)" : ":(") + "\n" + string.Join(" ", Message) + "\n" + (Revealed ? Punchline : Percent + "% complete") + "\nFor more information about this issue and possible fixes, visit https://www.windows.com/stopcode\nIf you call a support person, give them this info:\nStop code: " + StopCode + "\nWhat failed: " + Failed + "\nclick anywhere or press esc"; } }

        internal bool Open()
        {
            if (blocked()) return false;
            Bounds = room;
            surface = new Native.Surface(room.Width, room.Height);
            born = clock.Elapsed.TotalSeconds;
            Percent = Motion ? 0 : 100;
            Revealed = !Motion;
            Render(0);
            if (blocked()) return false;
            Show();
            Native.SetWindowPos(Handle, new IntPtr(-1), room.X, room.Y, room.Width, room.Height, 0x0010);
            ticks.Start();
            return true;
        }

        internal void Advance(double now)
        {
            if (IsDisposed || surface == null) return;
            double passed = Math.Max(0, now - born);
            if (EscDown() || blocked() || passed >= Seconds) { Close(); return; }
            if (!Motion) return;
            bool revealed = passed >= RevealAt;
            if (Revealed == revealed && now < drawAt) return;
            Percent = Math.Min(100, (int)(100 * passed / RevealAt));
            Revealed = revealed;
            drawAt = now + FrameTime;
            Render(passed);
        }

        // She stays out of keyboard focus, so Esc is polled as well as handled here. Every mouse button dismisses her plate.
        protected override void WndProc(ref Message message)
        {
            int kind = message.Msg;
            if ((kind == 0x0100 || kind == 0x0104) && message.WParam.ToInt32() == (int)Keys.Escape
                || kind == 0x0201 || kind == 0x0203 || kind == 0x0204 || kind == 0x0206 || kind == 0x0207 || kind == 0x0209 || kind == 0x020B || kind == 0x020D
                || kind == 0x00A1 || kind == 0x00A3 || kind == 0x00A4 || kind == 0x00A6 || kind == 0x00A7 || kind == 0x00A9 || kind == 0x00AB || kind == 0x00AD)
            {
                message.Result = new IntPtr(1);
                Close();
                return;
            }
            if (kind == 0x0084) { message.Result = new IntPtr(1); return; }
            if (kind == 0x0021) { message.Result = new IntPtr(3); return; }
            if (kind == 0x02E0) return;
            base.WndProc(ref message);
        }

        // Laid out on Windows' own 1080p screen and scaled to fit hers. Owning up splits her ":)" and joke into her colours.
        private void Render(double passed)
        {
            using (Graphics graphics = Graphics.FromImage(surface.Image))
            {
                graphics.Clear(Blue);
                float s = Math.Min(room.Width / 1920f, room.Height / 1080f);
                graphics.TranslateTransform((room.Width - 1920 * s) / 2, (room.Height - 1080 * s) / 2);
                graphics.ScaleTransform(s, s);
                graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
                    using (Font face = new Font("Segoe UI Light", 195, GraphicsUnit.Pixel))
                using (Font text = new Font("Segoe UI Light", 43, GraphicsUnit.Pixel))
                using (Font small = new Font("Segoe UI", 19, GraphicsUnit.Pixel))
                using (Brush white = new SolidBrush(Color.White))
                using (Brush hair = new SolidBrush(HudPaint.Hair))
                using (Brush pink = new SolidBrush(Color.FromArgb(230, HudPaint.Hair)))
                using (Brush green = new SolidBrush(Color.FromArgb(230, HudPaint.Skin)))
                using (Brush ink = new SolidBrush(Blue))
                {
                    if (Revealed) Split(graphics, exact, ":)", face, hair, pink, green, 181, 123, 7);
                    else graphics.DrawString(":(", face, white, 181, 123, exact);
                    for (int line = 0; line < Message.Length; line++) graphics.DrawString(Message[line], text, white, 208, 388 + 64 * line, exact);
                    if (Revealed) Split(graphics, exact, Punchline, text, white, pink, green, 208, 606, 3);
                    else graphics.DrawString(Percent + "% complete", text, white, 208, 606, exact);
                    graphics.FillRectangle(white, 208, 700, 108, 108);
                    Code(graphics, ink, 208, 700, 4);
                    graphics.DrawString("For more information about this issue and possible fixes, visit https://www.windows.com/stopcode", small, white, 343, 692, exact);
                    graphics.DrawString("If you call a support person, give them this info:", small, white, 343, 760, exact);
                    graphics.DrawString("Stop code: " + StopCode, small, white, 343, 794, exact);
                    graphics.DrawString("What failed: " + Failed, small, white, 343, 828, exact);
                    if (Revealed) graphics.DrawString("click anywhere or press esc", small, white, 343, 882, exact);
                }
                Her(graphics, passed);
            }
            surface.Show(Handle, room.Location);
        }

        private static void Split(Graphics graphics, StringFormat exact, string words, Font font, Brush top, Brush left, Brush right, float x, float y, float apart)
        {
            graphics.DrawString(words, font, left, x - apart, y, exact);
            graphics.DrawString(words, font, right, x + apart, y + 1, exact);
            graphics.DrawString(words, font, top, x, y, exact);
        }

        // Her, over the first line: asleep until she owns up, then one glitch where she lies, then talking. Reduced motion
        // keeps her still on her first talking frame.
        private void Her(Graphics graphics, double passed)
        {
            double owned = passed - RevealAt, glitched = glitch.Count / glitch.Fps;
            Clip clip = !Revealed ? rest : Motion && owned < glitched ? glitch : talk;
            double into = !Revealed ? passed : !Motion ? 0 : clip == glitch ? owned : owned - glitched;
            Bitmap strip = clip.Strip;
            if (strip == null) return;
            int wide = strip.Width / clip.Count, index = (int)(Math.Max(0, into) * clip.Fps) % clip.Count;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(strip, new RectangleF(LieMiddle - wide * LieSize / 2, LieTop, wide * LieSize, strip.Height * LieSize), new RectangleF(wide * index, 0, wide, strip.Height), GraphicsUnit.Pixel);
        }

        // A QR code's look, 25 cells with a one-cell white border: its three corner squares, timing lines and fixed noise. It
        // doesn't scan to anything.
        private static void Code(Graphics graphics, Brush ink, float x, float y, float cell)
        {
            const int cells = 25;
            Random noise = new Random(51);
            for (int row = 0; row < cells; row++)
                for (int col = 0; col < cells; col++)
                {
                    bool coin = noise.Next(2) == 0;
                    int r = row < 8 ? row : row >= cells - 8 ? row - (cells - 7) : -9;
                    int c = col < 8 ? col : col >= cells - 8 ? col - (cells - 7) : -9;
                    bool dark;
                    if (r != -9 && c != -9 && !(row >= cells - 8 && col >= cells - 8))
                        dark = r >= 0 && r <= 6 && c >= 0 && c <= 6 && (r == 0 || r == 6 || c == 0 || c == 6 || (r >= 2 && r <= 4 && c >= 2 && c <= 4));
                    else if (row == 6 || col == 6) dark = (row + col) % 2 == 0;
                    else dark = coin;
                    if (dark) graphics.FillRectangle(ink, x + (col + 1) * cell, y + (row + 1) * cell, cell, cell);
                }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ticks.Dispose();
                exact.Dispose();
                if (surface != null) { surface.Dispose(); surface = null; }
            }
            base.Dispose(disposing);
        }
    }

    // A viewer effect from chat: every screen blanked a moment, or the door intro's warning signs round the edges of
    // hers. Click-through, never taking focus; it ends on time, on Esc, on a stop or when a full-screen app starts.
    internal sealed class ViewerEffect : IDisposable
    {
        internal const double BlankSeconds = 3, SignsSeconds = 5, FadeSeconds = 0.15, SignBeat = 0.35;
        internal const int SignCount = 8;
        private static readonly string[] Words = { "WARNING", "ALERT", "DANGER" };
        // The door's own red, named Hexagons as the door names it, so Custom colours and the palette recolour both.
        internal static readonly Color AlertUsual = Color.FromArgb(255, 30, 38);
        internal static Color Alert { get { return AddonColours.Declare(Mods.DoorId, "Hexagons", AlertUsual); } }
        internal readonly string Kind;
        internal readonly bool Motion;
        internal readonly List<Rectangle> Places = new List<Rectangle>();
        private readonly Rectangle[] screens;
        private readonly Rectangle her;
        private readonly List<Bitmap> art;
        private readonly Stopwatch clock;
        private readonly Func<bool> blocked;
        private readonly List<Form> windows = new List<Form>();
        private readonly Clock.Frames ticks = new Clock.Frames("ViewerEffect");
        private double born;
        private bool ended;
        // Down now or pressed since the last look, so a short tap between frames still counts.
        internal Func<bool> EscDown = delegate { return (Native.GetAsyncKeyState(0x1B) & 0x8001) != 0; };
        internal event Action Ended;

        internal ViewerEffect(string kind, Rectangle[] screens, Rectangle her, List<Bitmap> art, Stopwatch time, bool motion, Func<bool> fullScreen)
        {
            Kind = kind;
            this.screens = screens;
            this.her = her;
            this.art = art ?? new List<Bitmap>();
            clock = time;
            Motion = motion;
            blocked = fullScreen;
            ticks.Interval = 40;
            ticks.Tick += delegate
            {
                try { Advance(clock.Elapsed.TotalSeconds); }
                catch (Exception) { Close(); }
            };
        }

        internal double Seconds { get { return Kind == "blank" ? BlankSeconds : SignsSeconds; } }
        internal bool Running { get { return !ended && ticks.Enabled; } }
        internal double Started { get { return born; } }
        internal List<Form> Windows { get { return windows; } }

        internal bool Open()
        {
            if (blocked()) return false;
            born = clock.Elapsed.TotalSeconds;
            // A tap from before it opened is read and let go.
            EscDown();
            if (Kind == "blank")
                foreach (Rectangle screen in screens) windows.Add(new Shade(screen));
            else
            {
                Places.AddRange(SignPlaces(screens[0], her, art.ConvertAll(one => one.Size)));
                for (int i = 0; i < Places.Count; i++)
                    windows.Add(new Sign(Places[i], art.Count > 0 ? art[i % art.Count] : null, Words[i % Words.Length]));
            }
            if (windows.Count == 0) return false;
            Advance(born);
            if (ended) return false;
            ticks.Start();
            return true;
        }

        // The blank fades in and out over FadeSeconds (none with Motion off); a sign comes up every SignBeat (all at once
        // with Motion off), never flashing.
        internal void Advance(double now)
        {
            if (ended) return;
            double passed = Math.Max(0, now - born);
            if (EscDown() || blocked() || passed >= Seconds) { Close(); return; }
            for (int i = 0; i < windows.Count; i++)
            {
                Form one = windows[i];
                if (Kind == "blank")
                {
                    double shade = Motion ? Math.Min(1, Math.Min(passed, Seconds - passed) / FadeSeconds) : 1;
                    one.Opacity = Math.Max(0.01, Math.Min(0.99, shade));
                    if (!one.Visible) Up(one);
                }
                else if (!one.Visible && (!Motion || passed >= i * SignBeat)) Up(one);
            }
        }

        private static void Up(Form one)
        {
            one.Show();
            Native.SetWindowPos(one.Handle, new IntPtr(-1), one.Left, one.Top, one.Width, one.Height, 0x0010);
        }

        internal void Close()
        {
            if (ended) return;
            ended = true;
            ticks.Stop();
            foreach (Form one in windows) { try { one.Close(); one.Dispose(); } catch (Exception) { } }
            windows.Clear();
            foreach (Bitmap one in art) one.Dispose();
            art.Clear();
            Action then = Ended;
            if (then != null) then();
        }

        public void Dispose() { Close(); ticks.Dispose(); }

        // Where the signs go: the screen's corners and edge middles, each a seventh of its width and as tall as its picture's
        // shape (the door's rule), slid along its edge clear of her and of each other, left out where none fits.
        internal static List<Rectangle> SignPlaces(Rectangle screen, Rectangle her, IList<Size> shapes = null)
        {
            int wide = Math.Max(120, screen.Width / 7), edge = Math.Max(8, screen.Height / 36);
            int left = screen.Left + edge, right = screen.Right - edge - wide, top = screen.Top + edge, middleX = screen.Left + (screen.Width - wide) / 2;
            Rectangle clear = her;
            clear.Inflate(8, 8);
            List<Rectangle> placed = new List<Rectangle>();
            for (int i = 0; i < 8 && placed.Count < SignCount; i++)
            {
                int high = SignHigh(wide, shapes != null && shapes.Count > 0 ? shapes[placed.Count % shapes.Count] : new Size(480, 270));
                int bottom = screen.Bottom - edge - high, middleY = screen.Top + (screen.Height - high) / 2;
                Point spot = new[] { new Point(left, top), new Point(middleX, top), new Point(right, top), new Point(right, middleY),
                    new Point(right, bottom), new Point(middleX, bottom), new Point(left, bottom), new Point(left, middleY) }[i];
                bool along = i != 3 && i != 7;
                int step = along ? wide / 4 : high / 4, low = along ? left : top, high2 = along ? right : bottom;
                for (int k = 0; k < 40; k++)
                {
                    int shift = (k + 1) / 2 * step * (k % 2 == 0 ? 1 : -1);
                    Point at = along ? new Point(spot.X + shift, spot.Y) : new Point(spot.X, spot.Y + shift);
                    int run = along ? at.X : at.Y;
                    if (run < low || run > high2) continue;
                    Rectangle sign = new Rectangle(at, new Size(wide, high));
                    if (sign.IntersectsWith(clear) || placed.Exists(o => { Rectangle gap = o; gap.Inflate(4, 4); return gap.IntersectsWith(sign); })) continue;
                    placed.Add(sign);
                    break;
                }
            }
            return placed;
        }

        // The door's pop-up height: its picture's shape at this width, a title bar and the frame.
        internal static int SignHigh(int wide, Size picture) { return (int)(wide * (double)picture.Height / Math.Max(1, picture.Width)) + Math.Max(14, wide / 14) + 2; }

        // Drawn as the door intro draws its warnings: a title bar with the word and a close mark, the picture under it, a
        // red frame round both. No picture: a red panel with black chevrons and the word.
        internal static void DrawSign(Graphics g, Rectangle at, Bitmap picture, string word)
        {
            int bar = Math.Max(14, (at.Height - 2) / 9);
            using (SolidBrush black = new SolidBrush(Color.Black)) g.FillRectangle(black, at);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            Rectangle inside = new Rectangle(at.X + 2, at.Y + bar, at.Width - 4, at.Height - bar - 2);
            if (picture != null) g.DrawImage(picture, inside);
            else Panel(g, inside, word);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (Font font = new Font("Consolas", Math.Max(8f, bar * 0.62f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush red = new SolidBrush(Alert))
            {
                g.DrawString(word, font, red, at.X + 5, at.Y + (bar - font.Height) / 2f);
                g.DrawString("x", font, red, at.Right - bar, at.Y + (bar - font.Height) / 2f);
            }
            using (Pen frame = new Pen(Alert, 2)) g.DrawRectangle(frame, at.X + 1, at.Y + 1, at.Width - 2, at.Height - 2);
            using (Pen under = new Pen(Alert, 1)) g.DrawLine(under, at.X + 2, at.Y + bar - 1, at.Right - 3, at.Y + bar - 1);
        }

        private static void Panel(Graphics g, Rectangle at, string word)
        {
            float s = at.Width / 480f;
            GraphicsState was = g.Save();
            g.SetClip(at);
            g.TranslateTransform(at.X, at.Y);
            g.ScaleTransform(s, at.Height / 270f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush red = new SolidBrush(Color.FromArgb(200, 10, 20)))
            using (SolidBrush black = new SolidBrush(Color.Black))
            using (Font font = new Font("Arial", 92, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillRectangle(red, 0, 0, 480, 270);
                for (int x = -60; x < 540; x += 60)
                {
                    g.FillPolygon(black, new[] { new PointF(x, 0), new PointF(x + 26, 0), new PointF(x + 56, 52), new PointF(x + 30, 52) });
                    g.FillPolygon(black, new[] { new PointF(x + 30, 218), new PointF(x + 56, 218), new PointF(x + 26, 270), new PointF(x, 270) });
                }
                g.FillRectangle(black, 0, 72, 480, 126);
                g.DrawString(word, font, red, new RectangleF(0, 72, 480, 126), centre);
            }
            g.Restore(was);
        }

        // The door intro's warning pictures, found where the door finds them: its own art folder first (pictures they put
        // there count), then the ones carried in her exe. Nothing is copied.
        internal static List<Bitmap> DoorArt(string data)
        {
            List<Bitmap> found = new List<Bitmap>();
            try
            {
                string folder = Path.Combine(Mods.DoorFolder(data, Mods.DoorId), "art");
                if (Directory.Exists(folder))
                {
                    string[] files = Directory.GetFiles(folder);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files)
                    {
                        string kind = Path.GetExtension(file).ToLowerInvariant();
                        if (kind != ".png" && kind != ".jpg" && kind != ".jpeg" && kind != ".bmp" && kind != ".gif") continue;
                        try { using (Bitmap read = new Bitmap(file)) found.Add(new Bitmap(read)); }
                        catch (Exception caught) { Brain.Log("twitch", -1, Path.GetFileName(file) + ": " + caught.Message); }
                    }
                }
                if (found.Count > 0) return found;
                Assembly own = typeof(ViewerEffect).Assembly;
                string[] names = own.GetManifestResourceNames();
                Array.Sort(names, StringComparer.Ordinal);
                foreach (string name in names)
                {
                    if (!name.StartsWith("Capri.DoorArt.", StringComparison.Ordinal) || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                    using (Stream from = own.GetManifestResourceStream(name))
                    using (Bitmap read = new Bitmap(from)) found.Add(new Bitmap(read));
                }
            }
            catch (Exception caught) { Brain.Caught(caught); }
            return found;
        }

        // On top, never taking focus or a taskbar button, and clicks pass straight through to whatever is under it.
        private class Through : Form
        {
            internal Through(Rectangle at)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Bounds = at;
                TopMost = true;
                BackColor = Color.Black;
                DoubleBuffered = true;
                Opacity = 0.99;
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams value = base.CreateParams;
                    value.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000 | 0x00000020 | 0x00000008;
                    return value;
                }
            }

            protected override bool ShowWithoutActivation { get { return true; } }
        }

        private sealed class Shade : Through
        {
            internal Shade(Rectangle screen) : base(screen) { Text = "DesktopNeon screen blank"; }
        }

        private sealed class Sign : Through
        {
            private readonly Bitmap picture;
            private readonly string word;

            internal Sign(Rectangle at, Bitmap picture, string word) : base(at)
            {
                Text = "DesktopNeon warning sign";
                this.picture = picture;
                this.word = word;
            }

            protected override void OnPaint(PaintEventArgs e) { DrawSign(e.Graphics, new Rectangle(0, 0, Width, Height), picture, word); }
        }
    }

    internal sealed partial class Companion
    {
        // Viewer effects from chat or the test menu: one at a time, on her screen (the blank on every screen), never over a
        // full-screen app. Stop or its switch going off closes it.
        private ViewerEffect viewerEffect;

        internal ViewerEffect ViewerShowing { get { return viewerEffect; } }
        internal const string ViewerBlanked = "Blanked the screens.", ViewerSigned = "Showing warning signs.";

        internal string ViewerShow(string kind)
        {
            if (InvokeRequired) return (string)Invoke(new Func<string, string>(ViewerShow), kind);
            if (viewerEffect != null) return "A viewer effect is already showing.";
            if (quitting || FullScreen()) return "Not over a full-screen app.";
            Rectangle home = Screen.FromPoint(new Point(anchor.X + Width / 2, anchor.Y + Height / 2)).Bounds;
            Rectangle[] screens = kind == "blank" ? Array.ConvertAll(Screen.AllScreens, one => one.Bounds) : new[] { home };
            Rectangle herAt = hidden ? Rectangle.Empty : new Rectangle(anchor.X, anchor.Y, Width, Height);
            List<Bitmap> art = kind == "signs" ? ViewerEffect.DoorArt(Path.GetDirectoryName(settingsPath)) : null;
            ViewerEffect shown = new ViewerEffect(kind, screens, herAt, art, clock, preferences.Motion, delegate { return quitting || FullScreen(); });
            try
            {
                if (!shown.Open()) { shown.Dispose(); return "Couldn't show that now."; }
            }
            catch (Exception) { shown.Dispose(); return "Couldn't show that now."; }
            viewerEffect = shown;
            shown.Ended += delegate { if (viewerEffect == shown) viewerEffect = null; };
            return kind == "blank" ? ViewerBlanked : ViewerSigned;
        }

        internal void ViewerOff(string kind)
        {
            if (InvokeRequired) { Invoke(new Action<string>(ViewerOff), kind); return; }
            ViewerEffect closing = viewerEffect;
            if (closing != null && (kind == null || closing.Kind == kind)) { viewerEffect = null; closing.Dispose(); }
        }

#if CHECKS
        // Viewer effects: chat words mapped through the bus with both gaps, switched off or not allowed nothing runs, both
        // drawn click-through and ended by time, Esc, a stop, their switch and a full-screen app; pictures of each.
        private void SmokeViewerEffects(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            Func<string, string> runWas = TwitchPrankRun;
            Func<bool> fullWas = FullScreen;
            string pranksWas = preferences.PranksOn;
            bool motionWas = preferences.Motion, hiddenWas = hidden, full = false;
            List<string> ran = new List<string>();
            try
            {
                FullScreen = delegate { return full; };
                hidden = false;
                bool refuse = false;
                TwitchPrankRun = delegate(string word) { lock (ran) ran.Add(word); return refuse ? "Not over a full-screen app." : word == "blank" ? ViewerBlanked : word == "signs" ? ViewerSigned : "ran " + word; };
                Func<string> took = delegate
                {
                    for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                    lock (ran) { string all = string.Join(",", ran.ToArray()); ran.Clear(); return all; }
                };
                TwitchRules rules = new TwitchRules();
                // Chat words: an effect switched off is dropped, an older prank switched off is chat; not allowed, unknown
                // or with words after it, nothing runs.
                viewerBus.Forget();
                preferences.PranksOn = "";
                bool blankOff = TwitchBullied(rules, "sam", "blank", true), danceOff = TwitchBullied(rules, "sam", "dance", true);
                if (!blankOff || danceOff || took() != "") wrong.Add("switched off: blank taken " + blankOff + ", dance taken " + danceOff);
                preferences.PranksOn = "blank,signs,dance";
                if (!TwitchBullied(rules, "viewer", "signs", false) || took() != "") wrong.Add("someone not allowed set off signs");
                if (TwitchBullied(rules, "sam", "explode", true) || TwitchBullied(rules, "sam", "blank now", true) || took() != "") wrong.Add("an unknown word or one with more after it was taken");
                // In one burst: blank runs, then signs and an older prank wait out the shared gap.
                bool first = TwitchBullied(rules, "sam", "blank", true), soon = TwitchBullied(rules, "sam", "signs", true), danceSoon = TwitchBullied(rules, "sam", "dance", true);
                string firstRan = took();
                if (!danceSoon) wrong.Add("dance in the same burst reached chat");
                viewerBus.SharedAt = -1e9;
                bool signs = TwitchBullied(rules, "sam", "signs", true);
                string signsRan = took();
                viewerBus.SharedAt = -1e9;
                TwitchBullied(rules, "sam", "blank", true);
                string blankAgain = took();
                viewerBus.SharedAt = -1e9;
                TwitchBullied(rules, "sam", "dance", true);
                viewerBus.SharedAt = -1e9;
                TwitchBullied(rules, "sam", "dance", true);
                string danced = took();
                if (!first || !soon || firstRan != "blank" || !signs || signsRan != "signs" || blankAgain != "" || danced != "dance,dance")
                    wrong.Add("chat: blank " + firstRan + ", signs at once dropped " + soon + ", signs after " + signsRan + ", blank again " + blankAgain + ", dance twice " + danced);
                // Refused (a full-screen app, one already up): no gap starts, so the next ask runs.
                viewerBus.Forget();
                refuse = true;
                TwitchBullied(rules, "sam", "signs", true);
                string refused = took();
                refuse = false;
                TwitchBullied(rules, "sam", "signs", true);
                string afterRefused = took();
                if (refused != "signs" || afterRefused != "signs") wrong.Add("a refused effect started its gaps: " + refused + " then " + afterRefused);
                // The gaps by the clock: shared 60 s here, blank 10 min and signs 5 min of their own, the pranks none.
                ViewerEffects bus = new ViewerEffects();
                Func<string, double, ViewerEffects.Answer> ask = delegate(string name, double at)
                {
                    ViewerEffects.Answer answer = bus.Ask(name, true, true, true, at, 60);
                    if (answer == ViewerEffects.Answer.Ran && ViewerEffects.Effect(name)) bus.Shown(name, at);
                    return answer;
                };
                ViewerEffects.Answer[] got = { ask("blank", 0), ask("signs", 59), ask("signs", 61), ask("blank", 122), ask("signs", 300), ask("dance", 400), ask("dance", 460), ask("blank", 600), ask("signs", 661) };
                string gaps = string.Join(",", Array.ConvertAll(got, a => a.ToString()));
                if (gaps != "Ran,Cooling,Ran,Cooling,Cooling,Ran,Ran,Ran,Ran") wrong.Add("gaps: " + gaps);

                // The blank: every screen, black, click-through with no focus taken; fades in and out; ends on time and Esc.
                preferences.Motion = true;
                IntPtr front = Native.GetForegroundWindow();
                string said = ViewerShow("blank");
                ViewerEffect blank = viewerEffect;
                if (blank == null || blank.Windows.Count != Screen.AllScreens.Length) wrong.Add("blank did not cover every screen: " + said);
                else
                {
                    foreach (Form one in blank.Windows)
                    {
                        int style = Native.GetWindowLong(one.Handle, -20);
                        if (!one.Visible || (style & 0x08080028) != 0x08080028 || one.ShowInTaskbar || one.BackColor.ToArgb() != Color.Black.ToArgb()) wrong.Add("a blank window is not black and click-through");
                    }
                    if (Native.GetForegroundWindow() != front) wrong.Add("the blank took focus");
                    blank.Advance(blank.Started + ViewerEffect.FadeSeconds / 2);
                    double half = blank.Windows[0].Opacity;
                    blank.Advance(blank.Started + 1.5);
                    double whole = blank.Windows[0].Opacity;
                    if (half < 0.3 || half > 0.7 || whole < 0.98) wrong.Add("blank fade " + half.ToString("0.00") + " then " + whole.ToString("0.00"));
                    blank.Advance(blank.Started + ViewerEffect.BlankSeconds);
                    if (viewerEffect != null || blank.Running) wrong.Add("blank still up after 3 seconds");
                }
                ViewerShow("blank");
                if (viewerEffect != null) { viewerEffect.EscDown = delegate { return true; }; viewerEffect.Advance(viewerEffect.Started + 0.5); }
                if (viewerEffect != null) wrong.Add("Esc did not end the blank");
                preferences.Motion = false;
                ViewerShow("blank");
                if (viewerEffect == null || viewerEffect.Windows[0].Opacity < 0.98) wrong.Add("blank with Motion off faded");
                PrankStop();
                if (viewerEffect != null) wrong.Add("a stop did not end the blank");

                // The signs: eight round the edges of her screen, none over her or the middle, the door's own pictures;
                // one a beat (all at once with Motion off); ended by their switch, a stop and a full-screen app.
                List<Bitmap> art = ViewerEffect.DoorArt(Path.GetDirectoryName(settingsPath));
                int artCount = art.Count;
                foreach (Bitmap one in art) one.Dispose();
                if (artCount < 1) wrong.Add("no door warning pictures found");
                Rectangle screen = new Rectangle(0, 0, 1920, 1080), middle = new Rectangle(640, 360, 640, 360);
                foreach (Rectangle herAt in new[] { new Rectangle(860, 440, 200, 200), new Rectangle(40, 20, 260, 300), new Rectangle(1700, 400, 200, 260) })
                {
                    List<Rectangle> places = ViewerEffect.SignPlaces(screen, herAt);
                    foreach (Rectangle one in places) if (one.IntersectsWith(herAt) || one.IntersectsWith(middle) || !screen.Contains(one)) wrong.Add("a sign over her, the middle or off the screen at " + one);
                    if (places.Count < 7) wrong.Add("only " + places.Count + " signs fit with her at " + herAt);
                }
                if (ViewerEffect.SignPlaces(screen, Rectangle.Empty).Count != ViewerEffect.SignCount) wrong.Add("not eight signs on a clear screen");
                // Each sign as tall as its picture's shape: a wide one (482 by 215) is not stretched to 16 by 9.
                List<Rectangle> shaped = ViewerEffect.SignPlaces(screen, Rectangle.Empty, new[] { new Size(482, 215), new Size(480, 270) });
                int wideOne = screen.Width / 7, bar = Math.Max(14, wideOne / 14);
                if (shaped.Count != ViewerEffect.SignCount || shaped[0].Height != wideOne * 215 / 482 + bar + 2 || shaped[1].Height != wideOne * 270 / 480 + bar + 2)
                    wrong.Add("signs not their pictures' shape: " + string.Join(",", shaped.ConvertAll(one => one.Height.ToString()).ToArray()));
                // Her colour for them is the door's Hexagons.
                Color picked = Color.FromArgb(255, 12, 200, 90);
                AddonColours.Set(Mods.DoorId, new Dictionary<string, Color?> { { "Hexagons", picked } });
                Color followed = ViewerEffect.Alert;
                AddonColours.Set(Mods.DoorId, new Dictionary<string, Color?> { { "Hexagons", null } });
                if (followed.ToArgb() != picked.ToArgb() || ViewerEffect.Alert.ToArgb() == picked.ToArgb()) wrong.Add("signs did not follow the door's Hexagons colour: " + followed);
                preferences.Motion = true;
                ViewerShow("signs");
                ViewerEffect shown = viewerEffect;
                if (shown == null || shown.Windows.Count < 7) wrong.Add("signs did not show");
                else
                {
                    Func<int> up = delegate { return shown.Windows.FindAll(one => one.Visible).Count; };
                    int atFirst = up();
                    shown.Advance(shown.Started + ViewerEffect.SignBeat * 3 + 0.01);
                    int atFourth = up();
                    if (atFirst != 1 || atFourth != 4) wrong.Add("signs came up " + atFirst + " then " + atFourth + ", not one a beat");
                    foreach (Form one in shown.Windows)
                        if (one.Visible && (Native.GetWindowLong(one.Handle, -20) & 0x08000028) != 0x08000028) wrong.Add("a sign is not click-through");
                    SetPrank("signs", false);
                    if (viewerEffect != null) wrong.Add("switching signs off did not end them");
                    preferences.PranksOn = "blank,signs,dance";
                }
                preferences.Motion = false;
                ViewerShow("signs");
                if (viewerEffect == null || viewerEffect.Windows.FindAll(one => one.Visible).Count != viewerEffect.Windows.Count) wrong.Add("signs with Motion off did not all show at once");
                if (viewerEffect != null) { viewerEffect.Advance(viewerEffect.Started + ViewerEffect.SignsSeconds); if (viewerEffect != null) wrong.Add("signs still up after 5 seconds"); }
                ViewerShow("signs");
                full = true;
                if (viewerEffect != null) viewerEffect.Advance(viewerEffect.Started + 0.1);
                if (viewerEffect != null) wrong.Add("a full-screen app did not end the signs");
                if (ViewerShow("blank") != "Not over a full-screen app." || viewerEffect != null) wrong.Add("the blank showed over a full-screen app");
                full = false;
                // A display change ends one; so does quitting.
                ViewerShow("signs");
                ViewerEffect moved = viewerEffect;
                DisplaysChanged(null, EventArgs.Empty);
                System.Diagnostics.Stopwatch waitDisplay = System.Diagnostics.Stopwatch.StartNew();
                while (viewerEffect != null && waitDisplay.ElapsedMilliseconds < 2000) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                if (moved == null || viewerEffect != null || moved.Running || moved.Windows.Count != 0) wrong.Add("a display change left the signs up");
                ViewerShow("blank");
                ViewerEffect leaving = viewerEffect;
                quitting = true;
                try { if (leaving != null) leaving.Advance(leaving.Started + 0.1); }
                finally { quitting = false; }
                if (leaving == null || viewerEffect != null || leaving.Running) wrong.Add("quitting left the blank up");

                // Pictures: the signs at 100% and 150% (1080p and its 1.5 size), with her where she usually stands, and the
                // blank halfway through its fade.
                List<Bitmap> pictures = ViewerEffect.DoorArt(Path.GetDirectoryName(settingsPath));
                try
                {
                    foreach (int scale in new[] { 100, 150 })
                    {
                        Rectangle room = new Rectangle(0, 0, 1920 * scale / 100, 1080 * scale / 100);
                        Rectangle herAt = new Rectangle(room.Width - room.Width / 6, room.Height - room.Height / 3, room.Width / 9, room.Height / 4);
                        List<Rectangle> places = ViewerEffect.SignPlaces(room, herAt, pictures.ConvertAll(one => one.Size));
                        using (Bitmap picture = new Bitmap(room.Width, room.Height))
                        using (Graphics g = Graphics.FromImage(picture))
                        {
                            g.Clear(Color.FromArgb(38, 42, 50));
                            using (Pen her = new Pen(HudPaint.Hair, 3)) g.DrawRectangle(her, herAt);
                            for (int i = 0; i < places.Count; i++)
                                ViewerEffect.DrawSign(g, places[i], pictures.Count > 0 ? pictures[i % pictures.Count] : null, i % 3 == 0 ? "WARNING" : i % 3 == 1 ? "ALERT" : "DANGER");
                            picture.Save(Path.Combine(output, "viewer-signs-" + scale + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        using (Bitmap picture = new Bitmap(room.Width, room.Height))
                        using (Graphics g = Graphics.FromImage(picture))
                        {
                            g.Clear(Color.FromArgb(38, 42, 50));
                            using (SolidBrush shade = new SolidBrush(Color.FromArgb(128, 0, 0, 0))) g.FillRectangle(shade, room);
                            picture.Save(Path.Combine(output, "viewer-blank-" + scale + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
                finally { foreach (Bitmap one in pictures) one.Dispose(); }
            }
            finally
            {
                ViewerOff(null);
                TwitchPrankRun = runWas;
                FullScreen = fullWas;
                preferences.PranksOn = pranksWas;
                preferences.Motion = motionWas;
                hidden = hiddenWas;
                viewerBus.Forget();
                SavePreferences();
            }
            if (wrong.Count > 0) throw new Exception("Viewer effects: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS viewer effects: !capri blank and signs go through the bus with their own gaps (10 and 5 min) and the shared one, the older pranks only the shared one; switched off or not allowed nothing runs; the blank covers every screen black, the door's warning signs come up a beat apart round her screen's edges clear of her and the middle; each sign its picture's shape in the door's Hexagons colour; both click-through, ended by time, Esc, a stop, their switch, a display change, quitting and a full-screen app; a refused one starts no gap, and in one burst the next prank waits");
        }
#endif

        private ChaosScreen chaosScreen;
        private double chaosScreenAt = double.PositiveInfinity;
        private bool chaosScreenUsed;

        // The clones' own session owns her one prank. Full screen or a stream delays it, as with her other chaos acts, and stopping
        // them cancels it entirely.
        private void ChaosTick(double now)
        {
            if (cloneWindow == null || quitting) { ChaosOff(); return; }
            if (chaosScreen != null || chaosScreenUsed || now < chaosScreenAt - 5) return;
            bool held = ChaosHeld();
            // Her lying art loads off her thread in the seconds before, so the crash doesn't hitch as it opens.
            if (!held) { laydownSleep.Warm(false); laydownGlitch.Warm(false); laydownTalk.Warm(false); }
            if (held || now < chaosScreenAt) return;
            ShowCrash();
        }

        // fake_crash: her fake blue screen when they ask, clones or not, never over full screen, a stream or a mouse job; stop
        // closes it.
        private string CrashTool(string action)
        {
            if (InvokeRequired) return (string)Invoke(new Func<string, string>(CrashTool), action);
            if (action == "stop") { ChaosOff(); return "Stopped my fake blue screen."; }
            if (chaosScreen != null) return "My fake blue screen is already showing.";
            if (quitting || ChaosHeld()) return "I can't show that during full screen, a stream or a mouse job.";
            return ShowCrash() ? "Showing my fake blue screen." : "Couldn't show my fake blue screen.";
        }

        // Opens her fake blue screen on the monitor she's on, and says whether it opened.
        private bool ShowCrash()
        {
            Point centre = new Point(anchor.X + Width / 2, anchor.Y + Height / 2);
            ChaosScreen opened = new ChaosScreen(Screen.FromPoint(centre).Bounds, clock, preferences.Motion, ChaosHeld, laydownSleep, laydownGlitch, laydownTalk);
            try
            {
                if (!opened.Open()) { opened.Dispose(); return false; }
                chaosScreenUsed = true;
                chaosScreen = opened;
                opened.FormClosed += delegate { if (chaosScreen == opened) chaosScreen = null; };
                return true;
            }
            catch (Exception)
            {
                chaosScreenUsed = true;
                opened.Dispose();
                return false;
            }
        }

        // What holds her fake crash back, or closes it: full screen, a stream, a job, a lent cursor, being dragged.
        // Full screen and streaming are lifted while a chat prank or the test menu's runs, since that is when a prank
        // is meant to land.
        private bool bullyChaos;

        private bool ChaosHeld()
        {
            bool busy = working != null || MidJob(job) || lentOut || dragging || pressed;
            return bullyChaos ? busy : FullScreen() || Computer.Streaming || busy;
        }

        // The fake blue screen on purpose, over a game and over the stream. Null when something it will not push past is in
        // the way, so the caller can say so.
        internal string BullyCrash()
        {
            if (InvokeRequired) return (string)Invoke(new Func<string>(BullyCrash));
            bullyChaos = true;
            string said = CrashTool("show");
            if (chaosScreen == null) bullyChaos = false;
            else chaosScreen.FormClosed += delegate { bullyChaos = false; };
            return said;
        }

        private void ChaosOff()
        {
            chaosScreenAt = double.PositiveInfinity;
            chaosScreenUsed = false;
            ChaosScreen closing = chaosScreen;
            chaosScreen = null;
            if (closing != null) closing.Close();
        }
    }
}
