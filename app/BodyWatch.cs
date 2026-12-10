using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Every 2 s in a steady loop on the desktop, still: her window shown, on a screen, its frame not empty, her own window
    // where she is drawn. Three misses in a row are said in her log, once per kind; nothing is changed.
    internal sealed partial class Companion
    {
        private int bodyMisses;
        private readonly HashSet<string> bodyMissSaid = new HashSet<string>(StringComparer.Ordinal);

        private void WatchBody() { Clock.Every("body watch", TimeSpan.FromSeconds(2), delegate { BodyWatch(); }); }

        // What is wrong with her on the desktop now, or null.
        internal string BodyMissing()
        {
            // Not while the Mainframe is dragged: its look held her window up to 312 ms mid-drag, and Windows' answer about
            // what is under her point is unsure while a window moves.
            if (quitting || IsDisposed || !IsHandleCreated || hidden || docked || petDocked || outro != null || !PetSteady || mainframe.Moving) return null;
            // Moving, arriving or handed over to her shatter, her window is between pictures by design.
            double now = clock.Elapsed.TotalSeconds;
            if (veiled || now < veilUntil || riding || dragging || walking || falling || anchor != drawnAt || Location != anchor) return null;
            List<string> wrong = new List<string>();
            if (!Visible || !Native.IsWindowVisible(Handle)) wrong.Add("her window hidden");
            Rectangle at = new Rectangle(Location, Size);
            bool seen = false;
            foreach (Screen one in Screen.AllScreens) if (one.Bounds.IntersectsWith(at)) { seen = true; break; }
            if (!seen) wrong.Add("her window off every screen at " + at);
            if (bodySurface == null) wrong.Add("no canvas");
            else
            {
                if (bodySurface.Detached) wrong.Add("her canvas cut off from her window");
                if (!SurfaceHasHer(bodySurface)) wrong.Add("an empty frame");
            }
            // Clicks going through her (Hologram, a call), Windows' hit test passes her by, so it can't say what is over her.
            if (wrong.Count == 0 && preferences.OnTop && (Native.GetWindowLong(Handle, -20) & 0x20) == 0) { string over = Covered(); if (over != null) wrong.Add(over); }
            return wrong.Count == 0 ? null : string.Join(", ", wrong.ToArray());
        }

        // Three solid points of her, top to bottom: whose window Windows finds there. None of hers, and no always-on-top
        // window either, means she lost her place on top or her frame isn't shown; it says whose, never by title.
        private unsafe string Covered()
        {
            int wide = bodySurface.Image.Width, high = bodySurface.Image.Height;
            uint* pixels = (uint*)bodySurface.Pixels.ToPointer();
            int own = System.Diagnostics.Process.GetCurrentProcess().Id, tried = 0;
            string other = null;
            IntPtr otherWhole = IntPtr.Zero;
            Point seen = Point.Empty;
            foreach (float share in new[] { 0.3f, 0.5f, 0.7f })
            {
                int y = (int)(high * share), x = -1;
                for (int across = 0; across < wide && x < 0; across++) if ((pixels[(long)y * wide + across] >> 24) == 255) x = across + 3;
                if (x < 0 || x >= wide || (pixels[(long)y * wide + x] >> 24) != 255) continue;
                tried++;
                IntPtr at = Native.WindowFromPoint(new Native.Point(Left + x, Top + y));
                int process;
                Native.GetWindowThreadProcessId(at, out process);
                if (process == own) return null;
                // A window that is itself always on top (a game's, an overlay) may be over her; one that isn't means she lost it.
                IntPtr whole = Native.GetAncestor(at, 2);
                if (whole != IntPtr.Zero && (Native.GetWindowLong(whole, -20) & 0x8) != 0) return null;
                if (other == null) { other = WindowKind(at, process); otherWhole = whole; seen = new Point(x, y); }
            }
            if (tried == 0) return null;
            // Which it is: her window under the other one, or her window on top with Windows holding no picture of her
            // there. Her own picture is read back from Windows, never from the screen.
            bool topmost = (Native.GetWindowLong(Handle, -20) & 0x8) != 0, under = false, held = false;
            for (IntPtr up = Native.GetWindow(Handle, 3); up != IntPtr.Zero && !under; up = Native.GetWindow(up, 3)) under = up == otherWhole;
            try { using (Bitmap shot = Mainframe.WindowShot(this)) held = seen.X < shot.Width && seen.Y < shot.Height && shot.GetPixel(seen.X, seen.Y).A > 0; }
            catch (Exception) { }
            return "not on top where she is drawn" + (other != null ? " (" + other + " there)" : "") + "; her window " + (topmost ? "always on top" : "not always on top")
                + ", " + (under ? "under that window" : "not under it") + ", Windows' picture of her " + (held ? "has her there" : "empty there");
        }

        private static string WindowKind(IntPtr window, int process)
        {
            if (window == IntPtr.Zero) return "no window";
            System.Text.StringBuilder kind = new System.Text.StringBuilder(128);
            Native.ClassOf(window, kind);
            string program = "";
            try { program = System.Diagnostics.Process.GetProcessById(process).ProcessName; } catch (Exception) { }
            return kind + (program.Length > 0 ? " of " + program : "");
        }


        // Anything of hers in the frame at all.
        private static unsafe bool SurfaceHasHer(Native.Surface surface)
        {
            int wide = surface.Image.Width, high = surface.Image.Height;
            uint* pixels = (uint*)surface.Pixels.ToPointer();
            for (long i = 0, all = (long)wide * high; i < all; i++) if ((pixels[i] >> 24) != 0) return true;
            return false;
        }

        // The first time she perches in a run, her log gets where and how: her window, its screen, the box her pixels
        // light in it, her size and DPI, and how frames were drawn, so a perch that shows nothing on some PC says why.
        private bool perchSaid;

        private unsafe void PerchSaid()
        {
            if (perchSaid || bodySurface == null) return;
            perchSaid = true;
            int wide = bodySurface.Image.Width, high = bodySurface.Image.Height, left = wide, top = high, right = -1, bottom = -1;
            uint* pixels = (uint*)bodySurface.Pixels.ToPointer();
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                    if ((pixels[(long)y * wide + x] >> 24) != 0) { if (x < left) left = x; if (x > right) right = x; if (y < top) top = y; bottom = y; }
            List<string> ways = new List<string>();
            foreach (KeyValuePair<string, int> way in drewBy) ways.Add(way.Key + " " + way.Value);
            Rectangle at = new Rectangle(Location, Size);
            Screen on = Screen.FromRectangle(at);
            Brain.Log("frames", -1, "First perch: her window " + at + (Visible ? "" : " hidden") + " on " + on.Bounds + ", her pixels " + (right < 0 ? "none" : Rectangle.FromLTRB(left, top, right + 1, bottom + 1).ToString())
                + ", size " + preferences.Size + ", dpi " + DeviceDpi + ", perch fps " + preferences.PerchFps + ", seat " + (seat == null ? "none" : seat.Floor ? "floor" : "a window") + ", card " + (preferences.BodyOnCpu ? "off in settings" : card != null ? "on (" + card.Said() + ")" : cardRefused ? "refused" : "off")
                + ", skin " + (string.IsNullOrEmpty(SkinFolder) ? "hers" : Path.GetFileName(SkinFolder.TrimEnd(Path.DirectorySeparatorChar, '/'))) + "; drawn by " + string.Join(", ", ways.ToArray()) + ".");
        }

        private void BodyWatch()
        {
            // Not while she closes: her window's pictures go first, and GDI+ throws on them.
            if (testing || quitting || IsDisposed) return;
            WindowWatch();
            if (MendCanvas()) return;
            string wrong;
            // Her canvas swapped for a new one mid-look (a resize, a new size) leaves the old picture gone under it: that
            // look counts for nothing, as GDI+ says only "Parameter is not valid".
            try { wrong = BodyMissing(); }
            catch (ArgumentException) { return; }
            if (wrong == null) { bodyMisses = 0; return; }
            if (++bodyMisses < 3) return;
            bodyMisses = 0;
            // Said, not mended: its first mends swapped a working graphics card for her CPU on a false alarm.
            if (!bodyMissSaid.Add(wrong)) return;
            List<string> ways = new List<string>();
            foreach (KeyValuePair<string, int> way in drewBy) ways.Add(way.Key + " " + way.Value);
            Brain.Log("frames", -1, "She may not be showing (" + wrong + "), 6 s running. Drawn by: " + string.Join(", ", ways.ToArray())
                + "; at " + Location + ", " + Size + ", clip " + clip.Title + ", graphics card " + (card != null ? "on" : cardRefused ? "refused" : "off") + ".");
        }

        // Her canvas cut off from her window (a Clone() of her frame): made again for the next frame, still on the card.
        private bool MendCanvas()
        {
            if (bodySurface == null || !bodySurface.Detached) return false;
            if (bodyMissSaid.Add("canvas made again")) Brain.Log("frames", -1, "Her canvas was cut off from her window, so it was made again, still drawn by " + (card != null ? "her graphics card" : "her CPU") + ".");
            bodySurface.Dispose();
            bodySurface = null;
            frame = null;
            drawnClip = null;
            return true;
        }

        // The long way back: a fresh canvas drawn by her CPU, her window shown on a screen, a whole frame sent.
        internal void PutBodyBack(string wrong)
        {
            if (bodyMissSaid.Add(wrong))
            {
                List<string> ways = new List<string>();
                foreach (KeyValuePair<string, int> way in drewBy) ways.Add(way.Key + " " + way.Value);
                Brain.Log("frames", -1, "She wasn't showing (" + wrong + "), so she was put back. Drawn by: " + string.Join(", ", ways.ToArray())
                    + "; at " + Location + ", " + Size + ", graphics card " + (card != null ? "on" : cardRefused ? "refused" : "off") + ".");
            }
            if (card != null) { try { card.Dispose(); } catch (Exception) { } card = null; }
            cardRefused = true;
            if (bodySurface != null) { bodySurface.Dispose(); bodySurface = null; }
            frame = null;
            bodyCells.Clear();
            drawnClip = null;
            anchor = KeepOnScreen(anchor);
            Location = anchor;
            if (!Visible) Show();
            if (preferences.OnTop) LiftTop();
            RenderFrame();
        }
#if CHECKS
        // Her canvas emptied under her, as on the PCs where she went invisible with clicks going through her: the watch
        // names it, and putting her back gives a frame with her in it, drawn by her CPU.
        private void SmokeBodyWatch(List<string> checks)
        {
            bool hiddenWas = hidden, refusedWas = cardRefused;
            Clip clipWas = clip;
            try
            {
                hidden = false;
                clip = idle;
                if (!Visible) Show();
                drawnClip = null;
                RenderFrame();
                string before = BodyMissing();
                if (before != null) throw new Exception("She read as missing while drawn: " + before);
                unsafe
                {
                    uint* pixels = (uint*)bodySurface.Pixels.ToPointer();
                    for (long i = 0, all = (long)bodySurface.Image.Width * bodySurface.Image.Height; i < all; i++) pixels[i] = 0;
                }
                string emptied = BodyMissing();
                if (emptied == null || emptied.IndexOf("an empty frame", StringComparison.Ordinal) < 0) throw new Exception("An emptied canvas wasn't seen: " + (emptied ?? "nothing wrong"));
                PutBodyBack(emptied);
                string after = BodyMissing();
                if (after != null) throw new Exception("Putting her back left her missing: " + after);
                // Cut off by a Clone() of her frame: mended in place, her graphics card kept.
                bool refusedBefore = cardRefused;
                using (Bitmap shared = (Bitmap)bodySurface.Image.Clone()) bodySurface.Image.SetPixel(0, 0, Color.Transparent);
                if (!bodySurface.Detached) throw new Exception("A Clone() of her frame didn't cut her canvas off.");
                if (!MendCanvas()) throw new Exception("Her watch didn't mend a canvas cut off from her window.");
                RenderFrame();
                string mended = BodyMissing();
                if (mended != null || cardRefused != refusedBefore) throw new Exception("A mended canvas left her missing or moved her off the card: " + (mended ?? "card refused " + cardRefused));
                // The Mainframe left on no screen while up: her watch says so and brings it back to a screen.
                bool frameShown = mainframe.Visible;
                FormWindowState frameState = mainframe.WindowState;
                // Minimised, its Location is Windows' -32000 spot: its place to go back to is where it sits restored.
                Point frameAt = frameState == FormWindowState.Normal ? mainframe.Location : mainframe.RestoreBounds.Location;
                string lost;
                try
                {
                    if (!frameShown) mainframe.Show();
                    mainframe.WindowState = FormWindowState.Normal;
                    mainframe.Location = new Point(-30000, -30000);
                    lost = Watched(mainframe, "the Mainframe", true);
                    bool back = false;
                    foreach (Screen one in Screen.AllScreens) if (one.WorkingArea.IntersectsWith(mainframe.Bounds)) back = true;
                    if (lost == null || lost.IndexOf("off every screen", StringComparison.Ordinal) < 0 || !back) throw new Exception("The Mainframe on no screen wasn't seen or brought back: " + (lost ?? "nothing wrong") + ", at " + mainframe.Bounds);
                    if (Watched(mainframe, "the Mainframe", true) != null) throw new Exception("The Mainframe brought back still read as wrong.");
                    // Sized to 2 by 2 while up, as on a tester's PC: put back to its own size straight away.
                    Size whole = mainframe.Size;
                    mainframe.Size = new Size(2, 2);
                    for (int pump = 0; pump < 20 && mainframe.Width < 40; pump++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                    if (Math.Abs(mainframe.Width - whole.Width) > 4 || Math.Abs(mainframe.Height - whole.Height) > 4) throw new Exception("The Mainframe sized to 2 by 2 wasn't put back: " + mainframe.Size + ", its own " + whole + ".");
                }
                finally
                {
                    mainframe.Location = frameAt;
                    mainframe.WindowState = frameState;
                    if (!frameShown) mainframe.Hide();
                }
                checks.Add("PASS an emptied canvas is seen by her body's watch (" + emptied + ") and putting her back draws her again; a canvas cut off from her window is made again and she shows, on the card as before; the Mainframe left on no screen is seen (" + lost + ") and brought back, and one sized to 2 by 2 is put back to its own size");
            }
            finally
            {
                clip = clipWas;
                hidden = hiddenWas;
                cardRefused = refusedWas;
                drawnClip = null;
            }
        }
#endif
    }
}
