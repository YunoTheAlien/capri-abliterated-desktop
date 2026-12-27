using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        private const int ComposedStyle = 0x02000000;
        private const int ExtendedStyle = -20;
        private const int SlideHoldMs = 350;
        private const int PictureTickMs = 16;
        private const int PictureBudgetMs = 10;
        private const int PictureSettleMs = 300;
        private const int PictureRushLimit = 60;
        private const int PictureForgetMs = 120000;
        private const int CopyPixels = 0x00CC0020;
        private const int BlendWithAlpha = 0x01FF0000;
        private const int PictureFrameInset = 20;
        private const double SlideFlickMs = 100;
        private const double SlideFollowMs = 45;
        private const double SlideGapMs = 250;
        private const double SlideEaseFade = 0.85;
        private const double SlideEaseFloor = 2;
        private const int SlideLumpDelta = 90;
        private const int MouseNotch = 120;

        [StructLayout(LayoutKind.Sequential)]
        private struct PixelHeader
        {
            internal int Size, Width, Height;
            internal short Planes, Bits;
            internal int Compression, ImageSize, XPels, YPels, Used, Important;
        }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref PixelHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr target, int x, int y, int wide, int tall, IntPtr source, int fromX, int fromY, int operation);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();
        [DllImport("dwmapi.dll")] private static extern int DwmFlush();
        [DllImport("user32.dll", EntryPoint = "InvalidateRect")] private static extern bool RepaintLater(IntPtr window, IntPtr area, bool erase);
        [DllImport("msimg32.dll")] private static extern bool AlphaBlend(IntPtr target, int x, int y, int wide, int tall, IntPtr source, int fromX, int fromY, int fromWide, int fromTall, int blend);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] private static extern int ReadWindowStyle(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] private static extern int WriteWindowStyle(IntPtr window, int index, int value);
        [DllImport("user32.dll", EntryPoint = "WindowFromPoint")] private static extern IntPtr WindowAtPoint(Point point);
        [DllImport("user32.dll", EntryPoint = "ScreenToClient")] private static extern bool ScreenSpotToClient(IntPtr window, ref Point point);
        [DllImport("user32.dll", EntryPoint = "PostMessage")] private static extern bool PostToWindow(IntPtr window, int message, IntPtr wide, IntPtr low);

        private sealed class PixelLayer : IDisposable
        {
            private readonly IntPtr bitmap, old;
            internal readonly IntPtr Dc, Bits;
            internal readonly int Wide, Tall;
            internal readonly Bitmap Picture;

            internal PixelLayer(int wide, int tall)
            {
                Wide = wide;
                Tall = tall;
                PixelHeader header = new PixelHeader { Size = Marshal.SizeOf(typeof(PixelHeader)), Width = wide, Height = -tall, Planes = 1, Bits = 32 };
                IntPtr bits;
                bitmap = CreateDIBSection(IntPtr.Zero, ref header, 0, out bits, IntPtr.Zero, 0);
                if (bitmap == IntPtr.Zero) throw new OutOfMemoryException("No room for the Settings page's picture.");
                Bits = bits;
                Dc = CreateCompatibleDC(IntPtr.Zero);
                old = SelectObject(Dc, bitmap);
                Picture = new Bitmap(wide, tall, wide * 4, PixelFormat.Format32bppPArgb, bits);
            }

            public void Dispose()
            {
                Picture.Dispose();
                SelectObject(Dc, old);
                DeleteDC(Dc);
                DeleteObject(bitmap);
            }
        }

        private sealed class SlideCover : Control
        {
            private readonly Mainframe owner;

            internal SlideCover(Mainframe owner)
            {
                this.owner = owner;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                Visible = false;
            }

            protected override void OnPaint(PaintEventArgs e) { owner.PaintSlide(e.Graphics); }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0201 || message.Msg == 0x0204 || message.Msg == 0x0207 || message.Msg == 0x020B)
                {
                    owner.PassPress(message.Msg, message.WParam, message.LParam);
                    return;
                }
                base.WndProc(ref message);
            }
        }

        private readonly Clock.Ticker slideHold = new Clock.Ticker("slide hold") { Interval = SlideHoldMs };
        private readonly Clock.Ticker pictureTimer = new Clock.Ticker("page picture") { Interval = PictureTickMs };
        private readonly Clock.Ticker pictureForget = new Clock.Ticker("page picture forget") { Interval = PictureForgetMs };
        private readonly System.Diagnostics.Stopwatch pictureAge = new System.Diagnostics.Stopwatch();
        private readonly Queue<Control> piecesWaiting = new Queue<Control>();
        private readonly HashSet<Control> pieceQueued = new HashSet<Control>();
        private PixelLayer pagePicture, glowColumn, frameRows, frameColumns, slideCanvas;
        private SlideCover slideCover;
        private bool sliding, pictureStale, pictureWaits, pictureQuiet;
        private int slideAt, slidePixels, paintedPixels, pictureLook, pictureSignature, previousDelta;
        private double slideExact, slideMiddle, slideEase;
        private readonly System.Diagnostics.Stopwatch wheelPace = new System.Diagnostics.Stopwatch();
        private volatile object pumpToken;
        private List<long> slideFrames;
        private static bool picturing;

        private void WireSlide()
        {
            slideHold.Tick += delegate { EndSlide(); };
            pictureTimer.Tick += delegate { BuildPicture(); };
            pictureForget.Tick += delegate { pictureForget.Stop(); DropPicture(); };
            VisibleChanged += delegate
            {
                if (Disposing || IsDisposed) return;
                if (!Visible) Settle();
                else if (paged) pictureTimer.Start();
            };
        }

        private void WatchForPicture(Control control)
        {
            control.Invalidated += delegate { PieceChanged(control); };
            control.TextChanged += delegate { PieceChanged(control); };
            foreach (Control child in control.Controls) child.TextChanged += delegate { PieceChanged(control); };
            control.LocationChanged += delegate { PageChanged(); };
            control.SizeChanged += delegate { PageChanged(); };
            control.VisibleChanged += delegate { PageChanged(); };
        }

        private void PieceChanged(Control control)
        {
            if (pictureQuiet || pagePicture == null || !pieceQueued.Add(control)) return;
            piecesWaiting.Enqueue(control);
            if (!piecesAge.IsRunning) piecesAge.Restart();
            if (!windowMoving && WindowState != FormWindowState.Minimized) pictureTimer.Start();
        }

        // Changed pieces are drawn into the page picture in one go once 300 ms have passed since the first, not one frame
        // at a time as each changes; and not at all while the window is being dragged, which redrew it under the mouse.
        private readonly System.Diagnostics.Stopwatch piecesAge = new System.Diagnostics.Stopwatch();
        private bool windowMoving;

        // A drag that took longer than its moves should have: her log says what ran on her window meanwhile, and whether
        // she rode along on it, so a slow drag names its cause.
        private Dictionary<string, double> dragCosts;
        private readonly System.Diagnostics.Stopwatch dragTime = new System.Diagnostics.Stopwatch();
        internal int DragMoves;

        // The Mainframe's own messages while it is dragged, by kind, in stopwatch ticks: its moves, sizes and paints.
        private readonly Dictionary<int, long> dragMessages = new Dictionary<int, long>();

        private void DragMessage(int message, long ticks)
        {
            if (message == 0x0231 || message == 0x0232 || message == 0x00A1) return;
            long had;
            dragMessages.TryGetValue(message, out had);
            dragMessages[message] = had + ticks;
        }

        private string DragMessagesSaid()
        {
            List<KeyValuePair<int, long>> all = new List<KeyValuePair<int, long>>(dragMessages);
            all.Sort(delegate(KeyValuePair<int, long> a, KeyValuePair<int, long> b) { return b.Value.CompareTo(a.Value); });
            List<string> said = new List<string>();
            for (int i = 0; i < Math.Min(4, all.Count); i++) said.Add("0x" + all[i].Key.ToString("X4") + " " + Math.Round(all[i].Value * 1000.0 / System.Diagnostics.Stopwatch.Frequency) + " ms");
            return said.Count == 0 ? "none" : string.Join(", ", said.ToArray());
        }

        // What the hand feels in a drag: how far the Mainframe sat behind the mouse at each move, and Windows' timer step,
        // with her state, so two drags can be compared.
        private Point dragGrip;
        private double dragLagSum, dragLagMost;
        private int dragLagCount;
        private double dragTimerAt;

        [DllImport("ntdll.dll")] private static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint now);

        // Windows' timer step now, in ms; -1 when it can't be read.
        private static double TimerStep()
        {
            uint coarsest, finest, now;
            try { return NtQueryTimerResolution(out coarsest, out finest, out now) == 0 ? now / 10000.0 : -1; }
            catch (Exception) { return -1; }
        }

        private void DragLag()
        {
            Point mouse = Cursor.Position;
            double behind = Math.Sqrt(Math.Pow(mouse.X - dragGrip.X - Left, 2) + Math.Pow(mouse.Y - dragGrip.Y - Top, 2));
            dragLagSum += behind;
            dragLagCount++;
            if (behind > dragLagMost) dragLagMost = behind;
        }

        internal bool Moving { get { return windowMoving; } }

        private void DragReport(bool on)
        {
            if (on)
            {
                dragCosts = Clock.SpentSoFar(); dragTime.Restart(); DragMoves = 0; dragMessages.Clear();
                Point mouse = Cursor.Position;
                dragGrip = new Point(mouse.X - Left, mouse.Y - Top);
                dragLagSum = dragLagMost = 0;
                dragLagCount = 0;
                dragTimerAt = TimerStep();
                return;
            }
            if (dragCosts == null) return;
            double seconds = dragTime.Elapsed.TotalSeconds;
            string ran = Clock.SpentSince(dragCosts, 5);
            dragCosts = null;
            if (seconds < 0.3 || DragMoves < 5) return;
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            string lag = dragLagCount == 0 ? "no lag read" : "the Mainframe " + (dragLagSum / dragLagCount).ToString("0", plain) + " px behind the mouse on average, " + dragLagMost.ToString("0", plain) + " px at most";
            // Three lines: her log keeps 300 characters of each.
            Brain.Log("mainframe", -1, "Dragged " + seconds.ToString("0.0", plain) + " s, " + DragMoves + " moves, she " + (neonApp.RidesMainframe ? "on it" : "not on it") + "; " + lag
                + "; Windows' timer " + dragTimerAt.ToString("0.0", plain) + " to " + TimerStep().ToString("0.0", plain) + " ms; her " + neonApp.DrawState
                + ", the Mainframe " + ((ReadWindowStyle(Handle, ExtendedStyle) & 0x8) != 0 ? "always on top" : "not always on top") + ".");
            Brain.Log("mainframe", -1, "That drag's steps: " + DragSteps.Said() + ".");
            Brain.Log("mainframe", -1, "That drag: her window's work " + ran + "; the Mainframe's own messages " + DragMessagesSaid() + ".");
        }

#if CHECKS
        // A drag of the Mainframe: plain while it moves, no page picture work under the mouse, composited again after.
        internal string MoveCheck()
        {
            WindowMoving(true);
            bool plain = (ReadWindowStyle(Handle, ExtendedStyle) & ComposedStyle) == 0, held = !pictureTimer.Enabled;
            PageChanged();
            held = held && !pictureTimer.Enabled;
            WindowMoving(false);
            bool back = (ReadWindowStyle(Handle, ExtendedStyle) & ComposedStyle) != 0;
            return plain && held && back ? null : "plain while moving " + plain + ", picture held " + held + ", composited after " + back;
        }

        // A drag's moves paced to the screen: DWM while it answers on time, then the refresh clock without blocking.
        internal string PaceCheck()
        {
            Func<Point> mouseWas = MouseAt;
            Func<bool> heldWas = LeftHeld;
            FormWindowState stateWas = WindowState;
            Point locationWas = Location;
            if (stateWas == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            IntPtr box = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
            try
            {
                Point from = Location;
                LeftHeld = delegate { return true; };
                MouseAt = delegate { return new Point(from.X + 50, from.Y + 20); };
                WindowMoving(true);
                Native.SendMessage(Handle, 0x0231, IntPtr.Zero, IntPtr.Zero);
                MouseAt = delegate { return new Point(from.X + 50 + 37, from.Y + 20 + 11); };
                int[] asked = { from.X + 500, from.Y + 500, from.X + 500 + Width, from.Y + 500 + Height };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                Native.SendMessage(Handle, 0x0216, new IntPtr(9), box);
                double waited = took.Elapsed.TotalMilliseconds;
                int[] put = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, put, 0, 4);
                // Moved by the keyboard (no button down): the box Windows asked for stands.
                LeftHeld = delegate { return false; };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                Native.SendMessage(Handle, 0x0216, new IntPtr(9), box);
                int[] keyed = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, keyed, 0, 4);
                Native.SendMessage(Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
                WindowMoving(false);
                if (keyed[0] != asked[0] || keyed[1] != asked[1]) return "a move by the keyboard was put under the mouse at " + keyed[0] + "," + keyed[1];
                bool right = put[0] == from.X + 37 && put[1] == from.Y + 11 && put[2] - put[0] == Width && put[3] - put[1] == Height;
                string fallback = moveFrames.FallbackCheck() ?? moveFrames.RetryCheck() ?? FramePace.FrameWaitCheck() ?? FramePace.DozeCheck();
                if (fallback != null) return fallback;
                return right ? null : "a move went to " + put[0] + "," + put[1] + " (" + (put[2] - put[0]) + " x " + (put[3] - put[1]) + "), not under the mouse at " + (from.X + 37) + "," + (from.Y + 11) + " (" + Width + " x " + Height + "), after " + waited.ToString("0.0") + " ms";
            }
            finally
            {
                MouseAt = mouseWas;
                LeftHeld = heldWas;
                System.Runtime.InteropServices.Marshal.FreeHGlobal(box);
                if (windowMoving) WindowMoving(false);
                WindowState = stateWas;
                Location = locationWas;
            }
        }

        // 60 moves of the Mainframe as a drag makes them, each followed by what her window then does: ms a move.
        internal string MoveTiming()
        {
            // Timed on screen, then put back as it was: a minimised Mainframe moved here was left off every screen.
            FormWindowState stateWas = WindowState;
            if (stateWas == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Point was = Location;
            Dictionary<string, double> before = Clock.SpentSoFar();
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            Native.SendMessage(Handle, 0x0231, IntPtr.Zero, IntPtr.Zero);
            for (int i = 0; i < 60; i++) { Location = new Point(was.X + (i % 20) * 3, was.Y + (i % 10) * 2); Application.DoEvents(); }
            Native.SendMessage(Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
            double each = took.Elapsed.TotalMilliseconds / 60;
            Location = was;
            WindowState = stateWas;
            return each.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms a move; ran: " + Clock.SpentSince(before, 4);
        }
#endif

        // Composited, a window drawn by WinForms is drawn again whole as Windows moves it, behind the mouse; while dragged it
        // is a plain window, its picture unchanged, and composited again once let go.
        internal void WindowMoving(bool on)
        {
            if (on == windowMoving) return;
            windowMoving = on;
            DragReport(on);
            if (IsHandleCreated && !sliding) WriteWindowStyle(Handle, ExtendedStyle, on ? ReadWindowStyle(Handle, ExtendedStyle) & ~ComposedStyle : ReadWindowStyle(Handle, ExtendedStyle) | ComposedStyle);
            if (on) pictureTimer.Stop();
            else if (paged && (pictureStale || piecesWaiting.Count > 0)) pictureTimer.Start();
        }

        private void PageChanged()
        {
            if (pictureQuiet || !paged) return;
            pictureStale = true;
            pictureWaits = true;
            pictureAge.Restart();
            // Minimised, the picture waits for her to come back up (SlideSizeChanged starts it), not a wake each change.
            if (!windowMoving && WindowState != FormWindowState.Minimized) pictureTimer.Start();
        }

        private void PictureOpened()
        {
            pictureForget.Stop();
            pictureStale = pagePicture == null || PictureSignature() != pictureSignature;
            pictureWaits = false;
            pictureTimer.Start();
        }

        private void SlideSizeChanged()
        {
            Settle();
            if (paged && WindowState != FormWindowState.Minimized) pictureTimer.Start();
        }

        private int PictureSignature()
        {
            unchecked
            {
                int wide = ClientSize.Width, shift = Scaled(pageScroll), signature = wide * 31 + PageNow;
                foreach (Control control in scrolled)
                {
                    if (control.Parent != this || PicksPinned && pickKeys.Contains(control)) continue;
                    bool shown = control.Visible && control.Left < wide;
                    signature = signature * 31 + (shown ? 1 : 0);
                    if (!shown) continue;
                    signature = signature * 31 + control.Left;
                    signature = signature * 31 + control.Top + shift;
                    signature = signature * 31 + control.Width;
                    signature = signature * 31 + control.Height;
                }
                return signature;
            }
        }

        private int ShownScroll { get { return sliding ? slideAt : pageScroll; } }


        private bool PictureInPlace { get { return pagePicture != null && !pictureStale && pictureLook == Neon.PaletteStamp && slideCanvas != null && slideCanvas.Tall == ClientSize.Height && pagePicture.Wide == ClientSize.Width && pagePicture.Tall == PictureTall; } }

        private int PictureTall { get { return Math.Max(Scaled(PageNow), ClientSize.Height); } }

        private void BuildPicture()
        {
            if (!paged || !Visible || WindowState == FormWindowState.Minimized) { pictureTimer.Stop(); return; }
            if (sliding || glide.Enabled || windowMoving) return;
            if (pictureStale && pictureWaits && pictureAge.ElapsedMilliseconds < PictureSettleMs) return;
            if (!pictureStale && PictureInPlace && piecesWaiting.Count > 0 && piecesAge.ElapsedMilliseconds < PictureSettleMs) return;
            bool drawn = TryPicture(delegate
            {
                if (!PictureInPlace) RestartPicture();
                System.Diagnostics.Stopwatch budget = System.Diagnostics.Stopwatch.StartNew();
                while (piecesWaiting.Count > 0 && budget.ElapsedMilliseconds < PictureBudgetMs) DrawNextPiece();
            });
            if (drawn && piecesWaiting.Count == 0) { pictureTimer.Stop(); piecesAge.Reset(); }
        }

        private bool TryPicture(Action draw)
        {
            try
            {
                draw();
                return true;
            }
            catch (OutOfMemoryException) { }
            catch (ArgumentException) { }
            catch (ExternalException) { }
            DropPicture();
            return false;
        }

        private static void Free(ref PixelLayer layer)
        {
            if (layer != null) layer.Dispose();
            layer = null;
        }

        private void RestartPicture()
        {
            int wide = ClientSize.Width, tall = PictureTall;
            if (pagePicture == null || pagePicture.Wide != wide || pagePicture.Tall != tall)
            {
                DropLayers();
                pagePicture = new PixelLayer(wide, tall);
            }
            pictureStale = false;
            pictureLook = Neon.PaletteStamp;
            piecesWaiting.Clear();
            pieceQueued.Clear();
            float s = Unit();
            int shift = Scaled(pageScroll);
            using (Graphics page = Graphics.FromImage(pagePicture.Picture))
            {
                page.Clear(Ground);
                foreach (Control child in Controls)
                {
                    Head head = child as Head;
                    if (head == null || head.Span <= 0 || !head.Visible || head.Left >= wide) continue;
                    RectangleF band = head.Band(s);
                    band.Offset(0, shift);
                    DrawBand(page, band, s, head);
                }
            }
            DrawGlowColumn(s);
            DrawFrameStrips(s);
            foreach (Control control in scrolled)
                if (control.Parent == this && !(PicksPinned && pickKeys.Contains(control)) && pieceQueued.Add(control)) piecesWaiting.Enqueue(control);
            pictureSignature = PictureSignature();
        }

        private void DrawGlowColumn(float s)
        {
            int tall = (int)Math.Ceiling(210 * s);
            Free(ref glowColumn);
            glowColumn = new PixelLayer(1, tall);
            Color ground = Ground;
            using (Bitmap fade = new Bitmap(1, tall, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(fade))
                using (LinearGradientBrush wine = new LinearGradientBrush(new RectangleF(0, -1, 16, tall + 2), Glow, ground, LinearGradientMode.Vertical))
                {
                    wine.Blend = Fade;
                    graphics.FillRectangle(wine, 0, 0, 1, tall);
                }
                for (int y = 0; y < tall; y++) Marshal.WriteInt32(glowColumn.Bits, y * 4, GlowPixel(ground, fade.GetPixel(0, y)));
            }
        }

        private static int GlowPixel(Color under, Color wanted)
        {
            int alpha = Math.Max(GlowAlpha(under.R, wanted.R), Math.Max(GlowAlpha(under.G, wanted.G), GlowAlpha(under.B, wanted.B)));
            int red = GlowPart(under.R, wanted.R, alpha), green = GlowPart(under.G, wanted.G, alpha), blue = GlowPart(under.B, wanted.B, alpha);
            return (alpha << 24) | (red << 16) | (green << 8) | blue;
        }

        private static int GlowAlpha(int under, int wanted)
        {
            if (wanted > under) return (int)Math.Ceiling((wanted - under) * 255.0 / (255 - under));
            if (wanted < under) return (int)Math.Ceiling((under - wanted) * 255.0 / under);
            return 0;
        }

        private static int GlowPart(int under, int wanted, int alpha)
        {
            return Math.Max(0, Math.Min(alpha, (int)Math.Round(wanted - (255 - alpha) * under / 255.0)));
        }

        private void DrawFrameStrips(float s)
        {
            int inset = Scaled(PictureFrameInset), wide = ClientSize.Width, tall = ClientSize.Height;
            Free(ref frameRows);
            Free(ref frameColumns);
            Free(ref slideCanvas);
            slideCanvas = new PixelLayer(wide, tall);
            frameRows = new PixelLayer(wide, inset * 2);
            frameColumns = new PixelLayer(inset * 2, tall);
            using (Bitmap frame = new Bitmap(wide, tall, PixelFormat.Format32bppPArgb))
            {
                using (Graphics graphics = Graphics.FromImage(frame))
                {
                    graphics.Clear(Color.Transparent);
                    Edging(graphics, this, s);
                }
                using (Graphics rows = Graphics.FromImage(frameRows.Picture))
                {
                    rows.CompositingMode = CompositingMode.SourceCopy;
                    rows.DrawImage(frame, new Rectangle(0, 0, wide, inset), new Rectangle(0, 0, wide, inset), GraphicsUnit.Pixel);
                    rows.DrawImage(frame, new Rectangle(0, inset, wide, inset), new Rectangle(0, tall - inset, wide, inset), GraphicsUnit.Pixel);
                }
                using (Graphics columns = Graphics.FromImage(frameColumns.Picture))
                {
                    columns.CompositingMode = CompositingMode.SourceCopy;
                    columns.DrawImage(frame, new Rectangle(0, 0, inset, tall), new Rectangle(0, 0, inset, tall), GraphicsUnit.Pixel);
                    columns.DrawImage(frame, new Rectangle(inset, 0, inset, tall), new Rectangle(wide - inset, 0, inset, tall), GraphicsUnit.Pixel);
                }
            }
        }

        private void DrawNextPiece()
        {
            Control control = piecesWaiting.Dequeue();
            pieceQueued.Remove(control);
            if (control.IsDisposed || !control.IsHandleCreated || !control.Visible || control.Left >= ClientSize.Width || control.Width <= 0 || control.Height <= 0) return;
            using (Bitmap piece = new Bitmap(control.Width, control.Height, PixelFormat.Format32bppPArgb))
            {
                picturing = true;
                try { control.DrawToBitmap(piece, new Rectangle(Point.Empty, piece.Size)); }
                finally { picturing = false; }
                using (Graphics page = Graphics.FromImage(pagePicture.Picture)) page.DrawImageUnscaled(piece, control.Left, control.Top + Scaled(pageScroll));
            }
        }

        private void DropLayers()
        {
            Free(ref pagePicture);
            Free(ref glowColumn);
            Free(ref frameRows);
            Free(ref frameColumns);
            Free(ref slideCanvas);
            piecesWaiting.Clear();
            pieceQueued.Clear();
        }

        private void DropPicture()
        {
            pictureTimer.Stop();
            pictureStale = false;
            pumpToken = null;
            DropLayers();
        }

        private void StartFramePump()
        {
            if (pumpToken != null) return;
            object mine = new object();
            pumpToken = mine;
            IntPtr target = slideCover.Handle;
            Point screenAt = new Point(Left + Width / 2, Top + Height / 2);
            FramePace frames = new FramePace();
            frames.Begin(screenAt);
            System.Threading.Thread framePump = new System.Threading.Thread(delegate()
            {
                try
                {
                    while (pumpToken == mine)
                    {
                        frames.Wait(screenAt);
                        RepaintLater(target, IntPtr.Zero, false);
                    }
                    if (frames.ClockBeats > 0) Brain.Log("mainframe", -1, "That slide's frames: " + frames.ClockBeats + " paced by the clock.");
                }
                finally { frames.Dispose(); }
            });
            framePump.IsBackground = true;
            framePump.Name = "Mainframe frames";
            framePump.Start();
        }

        private void PaceSlide(int delta, bool turned)
        {
            double gap = wheelPace.IsRunning ? wheelPace.Elapsed.TotalMilliseconds : double.MaxValue;
            wheelPace.Restart();
            bool flick = !turned && gap <= SlideGapMs && Math.Abs(delta) >= SlideLumpDelta && Math.Abs(previousDelta) >= SlideLumpDelta && Math.Abs(delta) % MouseNotch != 0;
            slideEase = flick ? SlideFlickMs : turned || gap > SlideGapMs ? 0 : slideEase * SlideEaseFade;
            previousDelta = delta;
        }

        private void AdvanceSlide()
        {
            if (!glide.Enabled) return;
            double elapsed = glideClock.Elapsed.TotalMilliseconds;
            glideClock.Restart();
            slideMiddle = slideEase < SlideEaseFloor ? glideTo : slideMiddle + (glideTo - slideMiddle) * (1 - Math.Exp(-elapsed / slideEase));
            double exact = slideExact + (slideMiddle - slideExact) * (1 - Math.Exp(-elapsed / SlideFollowMs));
            if (Math.Max(Math.Abs(glideTo - exact), Math.Abs(glideTo - slideMiddle)) * Unit() < 0.5)
            {
                exact = slideMiddle = glideTo;
                glide.Stop();
                pumpToken = null;
                slideHold.Start();
            }
            slideExact = exact;
            slideAt = (int)Math.Round(exact);
            slidePixels = (int)Math.Round(exact * Unit());
        }

        private bool BeginSlide()
        {
            if (sliding) return true;
            if (!PictureInPlace || piecesWaiting.Count > PictureRushLimit || !IsHandleCreated) return false;
            if (!TryPicture(delegate { while (piecesWaiting.Count > 0) DrawNextPiece(); })) return false;
            pictureQuiet = true;
            if (slideCover == null)
            {
                slideCover = new SlideCover(this);
                Controls.Add(slideCover);
                slideCover.CreateControl();
            }
            slideAt = pageScroll;
            slideExact = slideMiddle = pageScroll;
            slideEase = 0;
            slidePixels = Scaled(pageScroll);
            paintedPixels = -1;
            sliding = true;
            WriteWindowStyle(Handle, ExtendedStyle, ReadWindowStyle(Handle, ExtendedStyle) & ~ComposedStyle);
            slideCover.Bounds = ClientRectangle;
            slideCover.BringToFront();
            // Her title band is up for the whole slide, though at rest it hides while the page is at its top, so the
            // page's picture never passes under her title keys with nothing behind them.
            titleBand.Visible = paged;
            TitleToFront();
            topRim.BringToFront();
            bottomRim.BringToFront();
            slideCover.Visible = true;
            pictureQuiet = false;
            slideCover.Invalidate();
            slideCover.Update();
            return true;
        }

        private void ShowSlide(double at)
        {
            slideExact = slideMiddle = at;
            slideAt = (int)Math.Round(at);
            int pixels = (int)Math.Round(at * Unit());
            if (pixels == slidePixels) return;
            slidePixels = pixels;
            slideCover.Invalidate();
            slideCover.Update();
        }

        private void PaintSlide(Graphics graphics)
        {
            if (pagePicture == null) return;
            if (slideFrames != null) slideFrames.Add(System.Diagnostics.Stopwatch.GetTimestamp());
            AdvanceSlide();
            if (slidePixels == paintedPixels) return;
            paintedPixels = slidePixels;
            float s = Unit();
            int wide = ClientSize.Width, tall = ClientSize.Height, inset = frameRows.Tall / 2;
            IntPtr canvas = slideCanvas.Dc;
            BitBlt(canvas, 0, 0, wide, tall, pagePicture.Dc, 0, slidePixels, CopyPixels);
            AlphaBlend(canvas, 0, 0, wide, glowColumn.Tall, glowColumn.Dc, 0, 0, 1, glowColumn.Tall, BlendWithAlpha);
            AlphaBlend(canvas, 0, 0, wide, inset, frameRows.Dc, 0, 0, wide, inset, BlendWithAlpha);
            AlphaBlend(canvas, 0, tall - inset, wide, inset, frameRows.Dc, 0, inset, wide, inset, BlendWithAlpha);
            AlphaBlend(canvas, 0, inset, inset, tall - inset * 2, frameColumns.Dc, 0, inset, inset, tall - inset * 2, BlendWithAlpha);
            AlphaBlend(canvas, wide - inset, inset, inset, tall - inset * 2, frameColumns.Dc, inset, inset, inset, tall - inset * 2, BlendWithAlpha);
            GdiFlush();
            RectangleF way = ThumbWay(s, new RectangleF(Width - 8 * s, 18 * s, 2 * s, Height - 36 * s));
            float rail = way.Height, thumb = rail * pageView / ScrollNow, at = way.Top + (rail - thumb) * (float)slideExact / Math.Max(1, ScrollNow - pageView);
            using (Graphics marks = Graphics.FromImage(slideCanvas.Picture))
            using (Brush track = new SolidBrush(Dash))
            using (Brush lit = new SolidBrush(Cyan))
            {
                marks.FillRectangle(track, way.X, way.Top, way.Width, rail);
                marks.FillRectangle(lit, way.X, at, way.Width, thumb);
            }
            IntPtr dc = graphics.GetHdc();
            BitBlt(dc, 0, 0, wide, tall, canvas, 0, 0, CopyPixels);
            graphics.ReleaseHdc(dc);
        }

        private void EndSlide()
        {
            if (!sliding) return;
            slideHold.Stop();
            glide.Stop();
            sliding = false;
            pumpToken = null;
            if (slideAt != pageScroll) MoveControls(slideAt);
            // A slide that ends where it began moves nothing, so the band it raised is set back by the scroll here.
            titleBand.Visible = paged && pageScroll > 0;
            pictureQuiet = true;
            WriteWindowStyle(Handle, ExtendedStyle, ReadWindowStyle(Handle, ExtendedStyle) | ComposedStyle);
            slideCover.Visible = false;
            Invalidate(true);
            pictureQuiet = false;
            Update();
            if (piecesWaiting.Count > 0 || pictureStale) pictureTimer.Start();
        }

        private void PassPress(int message, IntPtr wide, IntPtr low)
        {
            int packed = unchecked((int)low.ToInt64());
            Point screen = PointToScreen(new Point(unchecked((short)(packed & 0xFFFF)), unchecked((short)((packed >> 16) & 0xFFFF))));
            EndSlide();
            IntPtr hit = WindowAtPoint(screen);
            Control over = Control.FromChildHandle(hit);
            if (over == null || over.FindForm() != this) return;
            IntPtr screenSpot = new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF));
            int where = hit == Handle ? unchecked((int)Native.SendMessage(hit, 0x0084, IntPtr.Zero, screenSpot).ToInt64()) : 1;
            if (where != 1)
            {
                int outer = message == 0x0201 ? 0x00A1 : message == 0x0204 ? 0x00A4 : message == 0x0207 ? 0x00A7 : 0x00AB;
                PostToWindow(hit, outer, new IntPtr(where), screenSpot);
                return;
            }
            Point spot = screen;
            ScreenSpotToClient(hit, ref spot);
            PostToWindow(hit, message, wide, new IntPtr((spot.Y << 16) | (spot.X & 0xFFFF)));
        }

        private void FinishPicture()
        {
            if (!PictureInPlace) RestartPicture();
            while (piecesWaiting.Count > 0) DrawNextPiece();
            pictureTimer.Stop();
        }

        private int ComparedTop { get { return (int)Math.Ceiling(210 * Unit()) + Scaled(PictureFrameInset); } }

        private bool Compared(Control control, Size real)
        {
            int margin = Scaled(PictureFrameInset);
            return control.Parent == this && control.Visible && control.Width > 0 && control.Height > 0 && control.Left >= margin && control.Right <= real.Width - margin && control.Top >= ComparedTop && control.Bottom <= real.Height - margin;
        }

        private static bool PixelsDiffer(Color one, Color other)
        {
            return Math.Abs(one.R - other.R) > 8 || Math.Abs(one.G - other.G) > 8 || Math.Abs(one.B - other.B) > 8;
        }

        private string PictureDiffers(Bitmap real, int scrolledBy)
        {
            foreach (Control control in scrolled)
            {
                if (!Compared(control, real.Size)) continue;
                int checkedPixels = 0, wrong = 0;
                for (int y = control.Top; y < control.Bottom; y += 2)
                    for (int x = control.Left; x < control.Right; x += 2)
                    {
                        checkedPixels++;
                        if (PixelsDiffer(real.GetPixel(x, y), pagePicture.Picture.GetPixel(x, y + scrolledBy))) wrong++;
                    }
                if (wrong * 100 > checkedPixels) return (control.Text.Length > 0 ? control.Text : control.GetType().Name) + " differs in " + wrong + " of " + checkedPixels + " pixels";
            }
            int margin = Scaled(PictureFrameInset), compared = 0, different = 0;
            for (int y = ComparedTop; y < real.Height - margin; y += 3)
                for (int x = margin; x < real.Width - margin; x += 3)
                {
                    compared++;
                    if (PixelsDiffer(real.GetPixel(x, y), pagePicture.Picture.GetPixel(x, y + scrolledBy))) different++;
                }
            return different * 100 > compared ? different + " of " + compared + " pixels" : null;
        }

        private string MissingPieceProblem()
        {
            using (Bitmap real = RealPage())
            {
                Size size = real.Size;
                Control blanked = scrolled.Find(control => control is Key && control.Text.Length > 0 && Compared(control, size));
                if (blanked == null) return null;
                using (Graphics page = Graphics.FromImage(pagePicture.Picture))
                using (Brush ground = new SolidBrush(Ground))
                    page.FillRectangle(ground, blanked.Left, blanked.Top + Scaled(pageScroll), blanked.Width, blanked.Height);
                string found = PictureDiffers(real, Scaled(pageScroll));
                PieceChanged(blanked);
                FinishPicture();
                return found == null ? "Blanking " + blanked.Text + " in the picture wasn't noticed." : null;
            }
        }

        // Her title band on screen through slides a notch at a time, from the top of the page and back to it, at the
        // sizes picked for it: each frame, the gap beside Back shows the band's own colour, never the page sliding under it.
#if CHECKS
        internal void CheckBandWhileSliding(List<string> checks)
        {
            bool pagedWas = paged, topWas = TopMost;
            int sizeWas = neonApp.MainframeSize;
            FormWindowState stateWas = WindowState;
            // Where it sits when not minimised: a minimised window reports itself far off every screen.
            Point placeWas = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            try
            {
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                if (!Visible) Show();
                Location = Displays.Home.WorkingArea.Location;
                TopMost = true;
                LayoutScale(96, 125, false);
                SizeMainframe(0);
                ShowSettings(true);
                ScrollPage(36);
                Settle();
                Pause(500);
                Point gap = new Point(more.Left - Scaled(8), more.Top + more.Height / 2);
                Color band = Grab(gap);
                ScrollPage(0);
                Settle();
                Pause(300);
                List<string> wrong = new List<string>();
                int frames = 0;
                for (int notch = 0; notch < 4; notch++)
                {
                    Wheel(notch < 3 ? -1 : 3, false);
                    for (int frame = 0; frame < 6; frame++)
                    {
                        Pause(16);
                        frames++;
                        if (!sliding && pageScroll == 0 && !glide.Enabled) continue;
                        Color seen = Grab(gap);
                        if (Math.Abs(seen.R - band.R) + Math.Abs(seen.G - band.G) + Math.Abs(seen.B - band.B) > 36)
                            wrong.Add("notch " + notch + " frame " + frame + " (slid to " + slideAt + "): " + seen + " for " + band);
                    }
                    Pause(600);
                }
                if (wrong.Count > 0) throw new Exception("Her title band didn't cover the page while it slid: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS her title band covers the page through every frame of a slide a notch at a time, from the top of the page and back to it, at text 125% and size Auto (" + frames + " frames read off the screen)");

                // Laid out again while scrolled, every row stays where the scroll has it.
                ScrollPage(150);
                Settle();
                int keyWas = layersKey.Top, scrollWas = pageScroll;
                CloseGaps();
                Arrange(expanded);
                if (layersKey.Top != keyWas || pageScroll != scrollWas)
                    throw new Exception("Laid out again while scrolled, Voice settings went from " + keyWas + " to " + layersKey.Top + " and the scroll from " + scrollWas + " to " + pageScroll);
                checks.Add("PASS laid out again while Settings is scrolled, her rows keep their scrolled places (Voice settings at " + keyWas + ")");

                // At rest at every scroll a notch apart, her title's own parts show only her band behind them: a section's band
                // scrolled up under it never shows through MAINFRAME (it drew there, a dark strip and a rule, before).
                Control title = titleRow.Find(one => one.Text == "MAINFRAME");
                if (title == null) throw new Exception("MAINFRAME is missing from the title row.");
                // The metal plate varies across its width. Compare each spot with itself before any section scrolls under it.
                ScrollPage(0);
                Settle();
                int[] rows = { 1, title.Height / 2, title.Height - 2 };
                Color[] baseline = Array.ConvertAll(rows, down => Grab(new Point(title.Left + 1, title.Top + down)));
                List<string> through = new List<string>();
                for (int at = 12; at <= 360; at += 12)
                {
                    ScrollPage(at);
                    Settle();
                    if (!titleBand.Visible) throw new Exception("The title band disappeared at scroll " + at + ".");
                    for (int i = 0; i < rows.Length; i++)
                    {
                        Color behind = Grab(new Point(title.Left + 1, title.Top + rows[i])), expected = baseline[i];
                        if (behind.IsEmpty || expected.IsEmpty || Math.Abs(behind.R - expected.R) + Math.Abs(behind.G - expected.G) + Math.Abs(behind.B - expected.B) > 24)
                            through.Add("scrolled " + at + ", " + rows[i] + " px down: " + behind + " for " + expected);
                    }
                }
                if (through.Count > 0) throw new Exception("A section's band showed through MAINFRAME on her title band: " + string.Join("; ", through.ToArray()));
                checks.Add("PASS her title band at rest, scrolled a notch at a time to 360: behind MAINFRAME only her band, never a section's band scrolled up under it");

                // Pressed with settings scrolled under it, her band moves her window, never the setting under it.
                ScrollPage(36);
                Settle();
                Control under = scrolled.Find(one => one.Visible && one.Parent == this && one.Bounds.IntersectsWith(titleBand.Bounds) && !(one is Label));
                Point inBand = new Point(titleBand.Width / 2, titleBand.Height / 2), onScreen = titleBand.PointToScreen(inBand);
                int hit = unchecked((int)Native.SendMessage(titleBand.Handle, 0x0084, IntPtr.Zero, new IntPtr((onScreen.Y << 16) | (onScreen.X & 0xFFFF))).ToInt64());
                Form dragged = null;
                Point draggedAt = Point.Empty;
                Action<Form, Point> dragWas = Rim.Drag;
                Rim.Drag = delegate(Form form, Point screen) { dragged = form; draggedAt = screen; };
                try { Native.SendMessage(titleBand.Handle, 0x0201, new IntPtr(1), new IntPtr((inBand.Y << 16) | (inBand.X & 0xFFFF))); Native.SendMessage(titleBand.Handle, 0x0202, IntPtr.Zero, new IntPtr((inBand.Y << 16) | (inBand.X & 0xFFFF))); }
                finally { Rim.Drag = dragWas; }
                if (!titleBand.Visible || under == null || hit != 1 || dragged != this || draggedAt != onScreen)
                    throw new Exception("A press on her title band didn't move her window: band " + titleBand.Visible + ", under it " + (under == null ? "nothing" : under.Text) + ", hit " + hit + ", moved " + (dragged == this) + " at " + draggedAt + " for " + onScreen);
                checks.Add("PASS a press on her title band with " + under.Text + " scrolled under it moves her window, as her ground does, and never reaches the setting under it");
            }
            finally
            {
                TopMost = topWas;
                LayoutScale(0, 0);
                SizeMainframe(sizeWas);
                ShowSettings(pagedWas);
                Location = placeWas;
                if (WindowState != stateWas) WindowState = stateWas;
            }
        }
#endif

        private static void Pause(int ms)
        {
            System.Diagnostics.Stopwatch wait = System.Diagnostics.Stopwatch.StartNew();
            while (wait.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
        }

        // A pixel of her window as Windows draws it, taken from the window itself, so it reads the same on a desktop
        // nobody sees.
        private Color Grab(Point inside)
        {
            using (Bitmap whole = WindowShot(this))
            {
                Point at = PointToScreen(inside);
                int x = at.X - Left, y = at.Y - Top;
                return x >= 0 && y >= 0 && x < whole.Width && y < whole.Height ? whole.GetPixel(x, y) : Color.Empty;
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr into, uint how);

        // A window's own picture, whole, with what the compositor draws in it (PW_RENDERFULLCONTENT), never the screen's.
        internal static Bitmap WindowShot(Form window)
        {
            Bitmap shot = new Bitmap(Math.Max(1, window.Width), Math.Max(1, window.Height));
            using (Graphics g = Graphics.FromImage(shot))
            {
                IntPtr dc = g.GetHdc();
                try { PrintWindow(window.Handle, dc, 2); }
                finally { g.ReleaseHdc(dc); }
            }
            return shot;
        }

        private Bitmap RealPage()
        {
            Bitmap real = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppArgb);
            DrawToBitmap(real, new Rectangle(Point.Empty, real.Size));
            return real;
        }

#if CHECKS
        internal void CheckPageSlide(List<string> checks)
        {
            FormWindowState wasState = WindowState;
            bool wasPaged = paged, wasFallback = layoutFallback;
            int wasScroll = pageScroll, wasDpi = layoutDpi, wasText = layoutText;
            double frameCost, framesASecond, longestGap;
            string problem;
            Restore();
            try
            {
                ShowSettings(true);
                LayoutScale(192, 100);
                ShowSettings(true);
                Settle();
                ScrollPage(0);
                FinishPicture();
                problem = SlideProblem(out frameCost, out framesASecond, out longestGap);
            }
            finally
            {
                ScrollPage(0);
                LayoutScale(wasDpi, wasText, wasFallback);
                ShowSettings(wasPaged);
                ScrollPage(wasScroll);
                WindowState = wasState;
            }
            if (problem != null) throw new Exception(problem);
            string cost = frameCost.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            string rate = framesASecond.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " frames a second, longest gap " + longestGap.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms";
            checks.Add((frameCost <= 16 && framesASecond >= 45 ? "PASS" : "LIMIT") + " Settings slides as one picture at " + cost + " ms a frame at 200% and " + rate + ", each frame reaching the screen whole, turning back at once and easing only a flick's lumps, without moving a control until it stops; the picture matches the real page control by control and survives reopening Settings, a control that repaints is redrawn in it, with no memory for it she scrolls the old way, and a press, a layout change or minimising brings the real page straight back where it had slid to");
        }
#endif

        private string SlideProblem(out double frameCost, out double framesASecond, out double longestGap)
        {
            frameCost = framesASecond = longestGap = 0;
            string differs;
            using (Bitmap real = RealPage()) differs = PictureDiffers(real, 0);
            if (differs != null) return "The picture of Settings doesn't match the page: " + differs;
            string missing = MissingPieceProblem();
            if (missing != null) return missing;
            Control watched = scrolled.Find(control => control.Parent == this && control.Visible && control.Left < ClientSize.Width);
            if (watched == null) return "Settings had nothing to watch.";
            int watchedTop = watched.Top;
            ScrollWheel(-120);
            if (!sliding) return "A wheel turn didn't start sliding the picture.";
            if (watched.Top != watchedTop) return "The controls moved while the picture was sliding.";
            if ((ReadWindowStyle(Handle, ExtendedStyle) & ComposedStyle) != 0) return "The Mainframe stayed composited while sliding.";
            if (!slideCover.Visible) return "The picture wasn't showing while it slid.";
            glide.Stop();
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 0; frame < 20; frame++) ShowSlide(frame % 2 == 0 ? ScrollRow : 0);
            frameCost = took.Elapsed.TotalMilliseconds / 20;
            glideTo = ScrollRow;
            glide.Start();
            Settle();
            if (sliding) return "The picture stayed up after the slide ended.";
            if (slideCover.Visible) return "The cover stayed visible after the slide ended.";
            if (pageScroll != ScrollRow) return "The page ended at " + pageScroll + " instead of " + ScrollRow + ".";
            if (watched.Top != watchedTop - Scaled(ScrollRow)) return "The controls didn't land where the picture slid to.";
            if ((ReadWindowStyle(Handle, ExtendedStyle) & ComposedStyle) == 0) return "The Mainframe stayed uncomposited after the slide.";
            using (Bitmap real = RealPage()) differs = PictureDiffers(real, Scaled(pageScroll));
            if (differs != null) return "The picture doesn't match the scrolled page: " + differs;

            FinishPicture();
            slideFrames = new List<long>();
            ScrollWheel(-120);
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            while (glide.Enabled && waited.ElapsedMilliseconds < 2000) Application.DoEvents();
            double tick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (slideFrames.Count > 1) framesASecond = (slideFrames.Count - 1) * 1000 / ((slideFrames[slideFrames.Count - 1] - slideFrames[0]) * tick);
            for (int frame = 1; frame < slideFrames.Count; frame++) longestGap = Math.Max(longestGap, (slideFrames[frame] - slideFrames[frame - 1]) * tick);
            slideFrames = null;
            if (sliding && pumpToken != null) return "The frame thread kept running after the page settled.";
            Settle();

            for (int round = 0; round < 5; round++)
            {
                ScrollWheel(-120);
                Settle();
                ScrollWheel(120);
                waited.Restart();
                while (glide.Enabled && waited.ElapsedMilliseconds < 2000) Application.DoEvents();
                if (glide.Enabled) return "A wheel turn right after a slide ended froze the picture.";
                Settle();
            }

            FinishPicture();
            int rested = pageScroll;
            ScrollWheel(-120);
            ScrollWheel(-120);
            ScrollWheel(-120);
            ScrollWheel(120);
            if (glideTo >= rested) return "Turning the wheel the other way kept the page heading the old way, to " + glideTo + " from " + rested + ".";
            Settle();

            wheelPace.Reset();
            ScrollWheel(-185);
            ScrollWheel(-37);
            if (slideEase != 0) return "A held trackpad scroll got a flick's long ease: " + slideEase + " ms.";
            Settle();
            wheelPace.Reset();
            ScrollWheel(-291);
            ScrollWheel(-264);
            if (slideEase != SlideFlickMs) return "A trackpad flick's big lumps didn't get the long ease: " + slideEase + " ms.";
            Settle();
            wheelPace.Reset();
            ScrollWheel(-120);
            ScrollWheel(-120);
            if (slideEase != 0) return "Mouse wheel notches got a flick's long ease: " + slideEase + " ms.";
            Settle();

            FinishPicture();
            // A row of the page; her title bar stays put, so it is never in the picture.
            onTop.Invalidate();
            if (!pieceQueued.Contains(onTop)) return "A control that repainted wasn't redrawn in the picture.";
            FinishPicture();

            ScrollWheel(-120);
            if (!sliding) return "A second wheel turn didn't slide.";
            Point middle = new Point(ClientSize.Width / 2, ClientSize.Height / 2);
            Native.SendMessage(slideCover.Handle, 0x0207, IntPtr.Zero, new IntPtr((middle.Y << 16) | (middle.X & 0xFFFF)));
            if (sliding) return "A press on the sliding picture didn't bring the real page back.";

            FinishPicture();
            ScrollPage(0);
            ScrollWheel(-120);
            if (!sliding) return "The wheel turn before a layout change didn't slide.";
            glide.Stop();
            ShowSlide(ScrollRow);
            Arrange(expanded);
            if (sliding) return "A layout change left the picture up.";
            if (pageScroll != ScrollRow) return "A layout change during a slide put the page at " + pageScroll + " instead of " + ScrollRow + ".";

            FinishPicture();
            ScrollWheel(-120);
            if (!sliding) return "The wheel turn before minimising didn't slide.";
            WindowState = FormWindowState.Minimized;
            bool leftSliding = sliding, leftPump = pumpToken != null;
            Restore();
            if (leftSliding || leftPump) return "Minimising the Mainframe left it sliding.";

            ScrollPage(0);
            FinishPicture();
            PixelLayer held = pagePicture;
            ShowSettings(false);
            if (pagePicture != held) return "Leaving Settings threw its picture away straight away.";
            ShowSettings(true);
            if (pagePicture != held || !PictureInPlace) return "Reopening Settings didn't keep its picture.";
            ScrollWheel(-120);
            if (!sliding) return "The first wheel turn after reopening Settings didn't slide.";
            Settle();

            int beforeFallback = pageScroll;
            bool survived = TryPicture(delegate { throw new OutOfMemoryException(); });
            if (survived || pagePicture != null) return "Running out of memory for the picture didn't drop it.";
            DropPicture();
            ScrollWheel(-120);
            if (sliding) return "With no picture the wheel still tried to slide.";
            Settle();
            if (pageScroll == beforeFallback) return "With no picture the wheel didn't scroll the old way.";
            return null;
        }
    }
}
