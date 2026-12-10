using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Every window of hers fits the screen it opens on: shrunk to the work area, never under a floor. A check sets a
    // stand-in work area, as Windows can't be asked for a smaller monitor.
    internal static class Fits
    {
        // Room left free round a window, in screen pixels, so its edge never sits on the taskbar's.
        internal const int Margin = 16;

        // For checks: the work area and the screen's scale to fit against. Empty and nought are the real screen.
        internal static Rectangle StandIn;
        internal static float StandInScale;

        // The work area a window opening at this point is fitted to.
        internal static Rectangle Area(Point at) { return StandIn.IsEmpty ? Screen.FromPoint(at).WorkingArea : StandIn; }

        internal static Rectangle Area(Control near) { return StandIn.IsEmpty ? Screen.FromControl(near).WorkingArea : StandIn; }

        // The screen's own scale, or the check's.
        internal static float Device(Control on) { return StandInScale > 0 ? StandInScale : on.DeviceDpi / 96f; }

        // The scale a design of this size (100% pixels) takes in the area: at most the one wanted, at least the floor.
        internal static float Scale(Size design, float wanted, Rectangle area, float floor)
        {
            if (design.Width <= 0 || design.Height <= 0 || area.Width <= 0 || area.Height <= 0) return wanted;
            float room = Math.Min((area.Height - Margin) / (float)design.Height, (area.Width - Margin) / (float)design.Width);
            return Math.Max(floor, Math.Min(wanted, room));
        }

        // True when a design at this scale is too big for the area, so its body has to scroll.
        internal static bool Over(Size design, float scale, Rectangle area)
        {
            return design.Height * scale > area.Height - Margin || design.Width * scale > area.Width - Margin;
        }

        // A window of this size in the middle of the area, wholly inside it.
        internal static Point Centred(Size size, Rectangle area)
        {
            return Mainframe.KeptIn(new Rectangle(area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2, size.Width, size.Height), area);
        }

        // Whether a window's bounds lie wholly inside the area, for the checks.
        internal static bool Inside(Rectangle bounds, Rectangle area) { return area.Contains(bounds); }
    }

    // A window of hers opens on the screen of the one they used last: over the Mainframe when it is up there, else in that
    // screen's middle. Shown again, fresh there, or where it was left with Save Mainframe position on.
    internal static class WindowPlace
    {
        // For checks: stand-in screens' work areas, in place of the real ones.
        internal static Rectangle[] StandIns = new Rectangle[0];
        internal static Func<bool> Remember = delegate { return false; };
        // The window they used last, held weakly so a closed one can go, and where it stood when last seen.
        private static WeakReference last = new WeakReference(null);
        private static Rectangle lastAt;
        private static Form skip;
        // Each window it watches, held weakly, and whether they closed it since it was last shown.
        private sealed class Watching { internal bool PutAway; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, Watching> watched = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, Watching>(), heardFrom = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, Watching>();
        private delegate void HeardFn(IntPtr hook, uint kind, IntPtr window, int item, int child, uint thread, uint time);
        private static HeardFn heard;
        private static IntPtr hook;

        // Told by Windows each time one of her windows comes to the front; her own body isn't one they work in.
        internal static void Watch(Form her)
        {
            skip = her;
            if (hook != IntPtr.Zero) return;
            heard = delegate(IntPtr from, uint kind, IntPtr window, int item, int child, uint thread, uint time) { if (item == 0) Used(Control.FromHandle(window) as Form); };
            using (System.Diagnostics.Process own = System.Diagnostics.Process.GetCurrentProcess())
                hook = SetWinEventHook(3, 3, IntPtr.Zero, heard, (uint)own.Id, 0, 0);
        }

        internal static void Used(Form form)
        {
            if (form == null || form == skip || form.IsDisposed || !form.Visible || form.Width < 120 || form.Height < 80) return;
            last = new WeakReference(form);
            lastAt = Spot(form);
            Watching seen;
            if (heardFrom.TryGetValue(form, out seen)) return;
            heardFrom.Add(form, new Watching());
            form.Move += Moved;
            form.VisibleChanged += Moved;
        }

        private static void Moved(object sender, EventArgs e)
        {
            Form form = (Form)sender;
            if (ReferenceEquals(last.Target, form) && !form.IsDisposed) lastAt = Spot(form);
        }

        private static Rectangle Spot(Form form) { return form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds; }

        internal static Form Last { get { return last.Target as Form; } set { last = new WeakReference(value); lastAt = value == null ? Rectangle.Empty : Spot(value); } }

        // Their screen: the one the window they used last is on, where it stands now or stood when it was put away; before
        // any, the one under the mouse.
        internal static Rectangle Area()
        {
            Form now = last.Target as Form;
            if (now != null && !now.IsDisposed) lastAt = Spot(now);
            return AreaOf(lastAt.IsEmpty ? new Rectangle(Cursor.Position, new Size(1, 1)) : lastAt);
        }

        internal static Rectangle[] Areas()
        {
            if (StandIns.Length > 0) return StandIns;
            if (!Fits.StandIn.IsEmpty) return new[] { Fits.StandIn };
            Screen[] all = Screen.AllScreens;
            Rectangle[] areas = new Rectangle[all.Length];
            for (int i = 0; i < all.Length; i++) areas[i] = all[i].WorkingArea;
            return areas;
        }

        // The work area a rectangle is most on, or the nearest one.
        internal static Rectangle AreaOf(Rectangle bounds)
        {
            Rectangle[] areas = Areas();
            Rectangle best = areas[0];
            long most = -1, nearest = long.MaxValue;
            Point middle = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            foreach (Rectangle area in areas)
            {
                Rectangle both = Rectangle.Intersect(area, bounds);
                long shared = (long)both.Width * both.Height;
                long dx = Math.Max(0, Math.Max(area.Left - middle.X, middle.X - area.Right)), dy = Math.Max(0, Math.Max(area.Top - middle.Y, middle.Y - area.Bottom));
                long far = dx * dx + dy * dy;
                if (shared > most || shared == most && shared == 0 && far < nearest) { best = area; most = shared; nearest = far; }
            }
            return best;
        }

        // Over the frame, down from its top, when it is up on their screen; otherwise in the middle of their screen.
        internal static Point Over(Form window, Form frame, int down)
        {
            Rectangle area = Area();
            if (frame != null && !frame.IsDisposed && frame.Visible && frame.WindowState == FormWindowState.Normal && AreaOf(frame.Bounds) == area)
                return Inside(new Point(frame.Left + (frame.Width - window.Width) / 2, frame.Top + down), window.Size, area);
            return Middle(window.Size, area);
        }

        internal static Point Middle(Size size, Rectangle area) { return Inside(new Point(area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2), size, area); }

        internal static Point Inside(Point at, Size size, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(area.Right - size.Width, at.X)), Math.Max(area.Top, Math.Min(area.Bottom - size.Height, at.Y)));
        }

        // Placed now, and placed again when it is shown after they closed it, unless Save Mainframe position keeps it there.
        internal static void Open(Form window, Func<Point> place)
        {
            window.Location = place();
            Again(window, place);
        }

        internal static void Again(Form window, Func<Point> place)
        {
            Watching state;
            if (watched.TryGetValue(window, out state)) return;
            state = new Watching();
            watched.Add(window, state);
            window.FormClosing += delegate(object sender, FormClosingEventArgs e) { if (e.CloseReason == CloseReason.UserClosing) state.PutAway = true; };
            window.VisibleChanged += delegate
            {
                if (!window.Visible || !state.PutAway) return;
                state.PutAway = false;
                if (!Remember()) window.Location = place();
            };
        }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first, uint lastKind, IntPtr module, HeardFn heard, uint process, uint thread, uint flags);
    }
}
