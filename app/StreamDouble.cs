#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Compare the actual window to one copy of the composited model and overlays. A stale smaller
        // figure in the green area must fail even if saving the screenshot itself succeeded.
        private void CheckStreamPicture(Bitmap took)
        {
            Bitmap source = streamWindow.Picture;
            if (source == null) throw new Exception("No stream picture");
            double scale = Math.Min(1, Math.Min((double)took.Width / source.Width, (double)took.Height / source.Height));
            int w = (int)Math.Round(source.Width * scale), h = (int)Math.Round(source.Height * scale);
            using (Bitmap expected = new Bitmap(took.Width, took.Height))
            {
                using (Graphics paint = Graphics.FromImage(expected))
                {
                    paint.Clear(streamWindow.BackColor);
                    paint.DrawImage(source, (took.Width - w) / 2, took.Height - h, w, h);
                }
                int different = 0, drawn = 0;
                for (int y = 0; y < took.Height; y += 3)
                    for (int x = 0; x < took.Width; x += 3)
                    {
                        Color a = expected.GetPixel(x, y), b = took.GetPixel(x, y);
                        if (a.ToArgb() != streamWindow.BackColor.ToArgb()) drawn++;
                        if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 36) different++;
                    }
                if (drawn == 0 || different > Math.Max(4, drawn / 100))
                    throw new Exception("Stream window differs from one copy: " + different + " samples, " + drawn + " foreground");
            }
        }

        // Her capture window with Green screen, Streaming mode (on camera) and Lock her in place on, with her real
        // frames: what its picture holds and what the window shows, saved to look at.
        private void SmokeStreamDouble(List<string> checks, string output)
        {
            bool lockedWas = streamLocked, clearWas = streamClear;
            string folder = System.IO.Path.Combine(output, "stream-double");
            System.IO.Directory.CreateDirectory(folder);
            List<string> notes = new List<string>();
            if (streamWindow != null && !streamWindow.IsDisposed) SetStreamWindow();
            try
            {
                streamOpenItem.PerformClick();
                Clear(false);
                backdropColour = Color.FromArgb(0, 177, 64);
                streamWindow.BackColor = backdropColour;
                if (!streamLocked) mainframe.PressStreaming("Lock her in place");
                streamWindow.Forget();
                for (int i = 0; i < 60; i++) { RenderFrame(); Application.DoEvents(); Thread.Sleep(30); }
                notes.Add("box " + streamWindow.ClientSize + ", holds " + streamWindow.Holds + ", her canvas " + new Rectangle(anchor, Size) + ", area " + StreamArea() + ", 3D " + streamWindow.Drawn3D);
                foreach (Overlay one in HerOverlays()) notes.Add("overlay " + one.GetType().Name + " " + one.Bounds);
                if (streamWindow.Picture != null) streamWindow.Picture.Save(System.IO.Path.Combine(folder, "picture.png"), System.Drawing.Imaging.ImageFormat.Png);
                using (Bitmap took = new Bitmap(streamWindow.ClientSize.Width, streamWindow.ClientSize.Height))
                {
                    using (Graphics into = Graphics.FromImage(took))
                    {
                        IntPtr dc = into.GetHdc();
                        try { PrintWindow(streamWindow.Handle, dc, 2); }
                        finally { into.ReleaseHdc(dc); }
                    }
                    took.Save(System.IO.Path.Combine(folder, "window.png"), System.Drawing.Imaging.ImageFormat.Png);
                    CheckStreamPicture(took);
                }
                // Big, as on a large screen: past the box's room she is fitted down.
                int sizeWas = preferences.Size;
                Point atWas = anchor;
                try
                {
                    GrowToClose(sizeWas * 3);
                    streamWindow.Forget();
                    for (int i = 0; i < 60; i++) { RenderFrame(); Application.DoEvents(); Thread.Sleep(30); }
                    notes.Add("big: box " + streamWindow.ClientSize + ", holds " + streamWindow.Holds + ", her canvas " + new Rectangle(anchor, Size));
                    if (streamWindow.Picture != null) streamWindow.Picture.Save(System.IO.Path.Combine(folder, "picture-big.png"), System.Drawing.Imaging.ImageFormat.Png);
                    using (Bitmap took = new Bitmap(streamWindow.ClientSize.Width, streamWindow.ClientSize.Height))
                    {
                        using (Graphics into = Graphics.FromImage(took))
                        {
                            IntPtr dc = into.GetHdc();
                            try { PrintWindow(streamWindow.Handle, dc, 2); }
                            finally { into.ReleaseHdc(dc); }
                        }
                        took.Save(System.IO.Path.Combine(folder, "window-big.png"), System.Drawing.Imaging.ImageFormat.Png);
                        CheckStreamPicture(took);
                    }
                    Rectangle seen = Rectangle.Union(streamWindow.Bounds, mainframe.StreamingSide.Bounds);
                    using (Bitmap screen = new Bitmap(seen.Width, seen.Height))
                    {
                        using (Graphics into = Graphics.FromImage(screen)) try { into.CopyFromScreen(seen.Location, Point.Empty, seen.Size); } catch (Exception) { notes.Add("no screen copy on this desktop"); }
                        screen.Save(System.IO.Path.Combine(folder, "screen-big.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                finally { preferences.Size = sizeWas; Size = CanvasSize(sizeWas); bodyCells.Clear(); anchor = atWas; Location = anchor; RenderFrame(); }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "notes.txt"), notes.ToArray());
                checks.Add("PASS stream double: pictures saved (" + string.Join("; ", notes.ToArray()) + ")");
            }
            finally
            {
                if (streamLocked != lockedWas) mainframe.PressStreaming("Lock her in place");
                Clear(clearWas);
                if (streamWindow != null && !streamWindow.IsDisposed) SetStreamWindow();
            }
        }
    }
}
#endif
