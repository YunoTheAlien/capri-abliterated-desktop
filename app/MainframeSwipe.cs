using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    // TOOLS pages turn as a phone's do: a press held past SwipeHold that moves, or a fast flick, is a swipe, never a
    // click or a drag. Across turns the page, as the tilt does; up or down moves the section, as the wheel does.
    internal sealed partial class Mainframe
    {
        private const int SwipeHold = 100, SwipeTrail = 100, WheelRest = 150;
        // A flick this fast, in px a ms at 100%, turns the page however short it is.
        private const float SwipeFast = 0.5f;
        private bool swipePressed, swiping, swipeAcross, wheelMoved;
        private Point swipeFrom;
        private int swipeSince, toolWheel, toolTilt, wheelAt;
        private readonly List<KeyValuePair<int, Point>> swipeTrail = new List<KeyValuePair<int, Point>>();
        private readonly Dictionary<ToolTile, Point> swipeFrom0 = new Dictionary<ToolTile, Point>();

        // The front page showing: not the settings, the Mods page, Tamagotchi mode or the setup page.
        private bool ToolsFront { get { return Visible && toolNext != null && !paged && !modded && !petShown && !setuped; } }

        // The tiles' room on the front page, in the Mainframe's own coordinates.
        private Rectangle SwipeArea
        {
            get { return new Rectangle(Scaled(28), Scaled(TileTop), Scaled(TileColumns * Tile + (TileColumns - 1) * TileGap), Scaled(ToolsBottom - PagerRoom - TileTop)); }
        }

        private bool ToolsAhead { get { return toolNext != null && toolNext.Visible && !toolNext.Dimmed; } }

        // A press anywhere in the tiles' room swipes, not moves the window, one page or many.
        private bool SwipesAt(Point screen) { return ToolsFront && SwipeArea.Contains(PointToClient(screen)); }

        private void SwipePress(Point screen, int ms)
        {
            // A press on a glide only stops it, as a phone's does: let go unmoved, it opens nothing.
            swipeNoClick = tilesGliding;
            TileGlideStop();
            SwipePutBack();
            if (!ToolsFront) return;
            swipePressed = true;
            swiping = false;
            swipeFrom = screen;
            swipeSince = ms;
            swipeTrail.Clear();
            swipeTrail.Add(new KeyValuePair<int, Point>(ms, screen));
        }

        private bool SwipeBeyond(Point screen, int times)
        {
            return Math.Abs(screen.X - swipeFrom.X) > times * SystemInformation.DragSize.Width || Math.Abs(screen.Y - swipeFrom.Y) > times * SystemInformation.DragSize.Height;
        }

        // The tiles follow the mouse along the way it went first; toward no page, or up and down, a third as far.
        private void SwipeMove(Point screen, int ms)
        {
            if (!swipePressed) return;
            swipeTrail.Add(new KeyValuePair<int, Point>(ms, screen));
            while (swipeTrail.Count > 2 && swipeTrail[1].Key <= ms - SwipeTrail) swipeTrail.RemoveAt(0);
            int dx = screen.X - swipeFrom.X, dy = screen.Y - swipeFrom.Y;
            if (!swiping)
            {
                if (!SwipeBeyond(screen, 3) && (ms - swipeSince < SwipeHold || !SwipeBeyond(screen, 1))) return;
                swiping = true;
                swipeAcross = Math.Abs(dx) >= Math.Abs(dy);
                swipeFrom0.Clear();
                foreach (ToolTile tile in toolTiles) if (tile.Visible) swipeFrom0[tile] = tile.Location;
                RestNow();
                sideTools = swipeAcross ? ToolsIn(Tools()) : null;
                if (swipeAcross) foreach (ToolTile tile in toolTiles) tile.Freeze();
            }
            int by = swipeAcross ? dx : dy;
            if (!swipeAcross || by < 0 && !ToolsAhead || by > 0 && toolFirst == 0) by /= 3;
            // Up or down the tiles keep inside their room: under the section's dropdown, above the pager or the strip.
            if (!swipeAcross && swipeFrom0.Count > 0)
            {
                int top = int.MaxValue, bottom = int.MinValue, room = toolSectionKey != null && toolSectionKey.Visible ? toolSectionKey.Bottom + Scaled(2) : SwipeArea.Top;
                foreach (Point at in swipeFrom0.Values) { top = Math.Min(top, at.Y); bottom = Math.Max(bottom, at.Y + Scaled(Tile)); }
                by = Math.Max(Math.Min(0, room - top), Math.Min(Math.Max(0, SwipeArea.Bottom - bottom), by));
            }
            swipeBy = by;
            if (swipeAcross)
            {
                // The page that way slides in beside them, a page's width off.
                ShowSide(by < 0 ? (ToolsAhead ? toolFirst + TilesShown : -1) : by > 0 && toolFirst > 0 ? toolFirst - TilesShown : -1);
                SlideTo(by, by < 0 ? SlideWidth : -SlideWidth);
                return;
            }
            foreach (KeyValuePair<ToolTile, Point> one in swipeFrom0) one.Key.Location = new Point(one.Value.X, one.Value.Y + by);
        }

        private void SwipePutBack()
        {
            foreach (KeyValuePair<ToolTile, Point> one in swipeFrom0) one.Key.Location = one.Value;
            swipeFrom0.Clear();
            Unslide();
        }

        // Let go: true when it was a swipe, so no click follows. Across, a fast flick or past half the width turns the
        // page; up or down, a fast flick or a tile's height moves the section; else the tiles settle back.
        private bool SwipeLetGo(Point screen, int ms)
        {
            bool noClick = swipeNoClick;
            swipeNoClick = false;
            if (!swipePressed) return noClick;
            SwipeMove(screen, ms);
            swipePressed = false;
            bool swiped = swiping || ms - swipeSince >= SwipeHold && SwipeBeyond(screen, 1);
            if (!swiping) return swiped || noClick;
            swiping = false;
            SwipePutBack();
            int by = swipeBy, wide = SlideWidth, was = toolFirst;
            KeyValuePair<int, Point> then = swipeTrail[0];
            int moved = swipeAcross ? screen.X - swipeFrom.X : screen.Y - swipeFrom.Y;
            float speed = (swipeAcross ? screen.X - then.Value.X : screen.Y - then.Value.Y) / (float)Math.Max(1, ms - then.Key), fast = SwipeFast * Scaled(100) / 100f;
            int far = swipeAcross ? SwipeArea.Width / 2 : Scaled(Tile), step = moved <= -far || moved < 0 && speed <= -fast ? 1 : moved >= far || moved > 0 && speed >= fast ? -1 : 0;
            if (swipeAcross && (step > 0 && ToolsAhead || step < 0 && toolFirst > 0))
            {
                toolFirst = Math.Max(0, toolFirst + step * TilesShown);
#if CHECKS
                SwipeTurns++;
#endif
                FillTools();
                // The new page glides in from where it was let go, the old one going out beside it.
                GlideTiles(step > 0 ? by + wide : by - wide, step > 0 ? -wide : wide, was);
                return true;
            }
            if (!swipeAcross && step != 0) StepSection(step);
            FillTools();
            // Not far or fast enough: the page glides back, its neighbour going out with it.
            if (swipeAcross && by != 0) GlideTiles(by, by < 0 ? wide : -wide, by < 0 ? (ToolsAhead ? toolFirst + TilesShown : -1) : toolFirst > 0 ? toolFirst - TilesShown : -1);
            return true;
        }

        // The next or the previous page's tiles while a swipe slides them in, and the glide after letting go, its frames on
        // the clock's panel pace for TileGlideMs, stopped when it ends.
        private const int TileGlideMs = 160;
        private readonly ToolTile[] sideTiles = new ToolTile[TileColumns * MostTileRows];
        private Point[] swipeRest = new Point[TileColumns * MostTileRows];
        private List<Tool> sideTools;
        private int swipeBy, sideFirst = -1, tileGlideFrom, tileGlideSide;
        private bool tilesGliding, swipeNoClick;
        private readonly System.Diagnostics.Stopwatch tileGlideClock = new System.Diagnostics.Stopwatch();
        private readonly Clock.Frames tileGlide = new Clock.Frames("tools glide") { Interval = Clock.PanelMs };
        private bool tileGlideHooked;

        // From the tiles' room's left edge to the next page's: its width and a gap.
        private int SlideWidth { get { return SwipeArea.Width + Scaled(TileGap); } }

        private void BuildSideTiles()
        {
            for (int i = 0; i < sideTiles.Length; i++)
            {
                sideTiles[i] = new ToolTile { Size = toolTiles[i].Size, Font = Font, Seated = true, Filled = true, Visible = false, TabStop = false, Beside = true };
                Controls.Add(sideTiles[i]);
            }
        }

        private void RestNow() { for (int i = 0; i < toolTiles.Length; i++) swipeRest[i] = toolTiles[i].Location; }

        // The page from first beside the tiles, none for -1.
        private void ShowSide(int first)
        {
            if (first == sideFirst || sideTiles[0] == null) return;
            sideFirst = first;
            int room = TilesShown;
            for (int i = 0; i < sideTiles.Length; i++)
            {
                Tool tool = first >= 0 && sideTools != null && i < room && first + i < sideTools.Count ? sideTools[first + i] : null;
                ToolTile tile = sideTiles[i];
                tile.Thaw();
                Uncut(tile);
                tile.Shown = tool;
                if (tool != null)
                {
                    tile.Size = toolTiles[i].Size;
                    tile.Font = toolTiles[i].Font;
                    tile.Text = tool.Short;
                    tile.AccessibleName = tool.Full + (tool.Soon ? ": coming soon, it opens nothing yet" : "");
                    tile.BringToFront();
                    tile.Invalidate();
                }
                tile.Visible = tool != null;
                tile.Freeze();
            }
        }

        // The tiles by by across from where they rest, the side page side further, each cut at the room's edges: moved in
        // one batch Windows applies together, then the room painted once from the tiles' stills.
        private void SlideTo(int by, int side)
        {
            Rectangle room = SwipeArea;
            List<KeyValuePair<ToolTile, Point>> moves = new List<KeyValuePair<ToolTile, Point>>();
            for (int i = 0; i < toolTiles.Length; i++)
            {
                if (toolTiles[i].Visible) moves.Add(new KeyValuePair<ToolTile, Point>(toolTiles[i], new Point(swipeRest[i].X + by, swipeRest[i].Y)));
                if (sideTiles[i] != null && sideTiles[i].Visible) moves.Add(new KeyValuePair<ToolTile, Point>(sideTiles[i], new Point(swipeRest[i].X + by + side, swipeRest[i].Y)));
            }
            if (moves.Count == 0) return;
            SuspendLayout();
            try
            {
                IntPtr batch = BeginDeferWindowPos(moves.Count);
                foreach (KeyValuePair<ToolTile, Point> move in moves)
                {
                    if (batch == IntPtr.Zero) break;
                    batch = DeferWindowPos(batch, move.Key.Handle, IntPtr.Zero, move.Value.X, move.Value.Y, 0, 0, 0x0001 | 0x0004 | 0x0008 | 0x0010);
                }
                bool moved = batch != IntPtr.Zero && EndDeferWindowPos(batch);
                foreach (KeyValuePair<ToolTile, Point> move in moves)
                {
                    if (!moved || move.Key.Location != move.Value) move.Key.Location = move.Value;
                    CutTo(move.Key, move.Value, room);
                }
            }
            finally { ResumeLayout(false); }
            Invalidate(room, true);
            Update();
        }

        private static void CutTo(ToolTile tile, Point at, Rectangle room)
        {
            int left = Math.Max(at.X, room.Left), right = Math.Min(at.X + tile.Width, room.Right);
            Rectangle kept = new Rectangle(left - at.X, 0, Math.Max(0, right - left), tile.Height);
            if (kept.Width == tile.Width) { Uncut(tile); return; }
            if (kept == tile.Kept && tile.Region != null) return;
            Region was = tile.Region;
            tile.Region = new Region(kept);
            tile.Kept = kept;
            if (was != null) was.Dispose();
        }

        private static void Uncut(ToolTile tile)
        {
            tile.Kept = Rectangle.Empty;
            if (tile.Region == null) return;
            Region was = tile.Region;
            tile.Region = null;
            was.Dispose();
        }

        // Every tile uncut and drawn live again, the side page gone.
        private void Unslide()
        {
            foreach (ToolTile tile in toolTiles) if (tile != null) { Uncut(tile); tile.Thaw(); }
            ShowSide(-1);
            foreach (ToolTile tile in sideTiles) if (tile != null) { Uncut(tile); tile.Thaw(); }
        }

        // The tiles, from by across with the side page from first beside them, glide home, slowing as they come.
        private void GlideTiles(int by, int side, int first)
        {
            if (by == 0 || !ToolsFront) return;
            RestNow();
            sideTools = ToolsIn(Tools());
            ShowSide(first);
            foreach (ToolTile tile in toolTiles) tile.Freeze();
            tileGlideFrom = by;
            tileGlideSide = side;
            tileGlideClock.Restart();
            tilesGliding = true;
            SlideTo(by, side);
            if (!tileGlideHooked) { tileGlideHooked = true; tileGlide.Tick += delegate { TileGlideStep(); }; }
            tileGlide.Start();
        }

        private void TileGlideStep()
        {
            if (!tilesGliding) return;
            double t = Math.Min(1, tileGlideClock.Elapsed.TotalMilliseconds / TileGlideMs);
            if (t >= 1 || !ToolsFront) { TileGlideStop(); return; }
            SlideTo((int)Math.Round(tileGlideFrom * Math.Pow(1 - t, 3)), tileGlideSide);
        }

        // A glide ended, or cut short by a press, the wheel or a new fill: the tiles whole and the side page gone, home
        // while the front page shows; away from it the page's own lay-out places them.
        private void TileGlideStop()
        {
            if (!tilesGliding) return;
            tilesGliding = false;
            tileGlide.Stop();
            tileGlideClock.Stop();
            if (ToolsFront) for (int i = 0; i < toolTiles.Length; i++) toolTiles[i].Location = swipeRest[i];
            Unslide();
        }

        // A glide or a held swipe ended by something else (a fill, the wheel, another page, a new zoom): the tiles back where
        // they rest, whole, and the button's let go after opens nothing.
        private void SwipeEnd()
        {
            TileGlideStop();
            if (!swipePressed && swipeFrom0.Count == 0) { Unslide(); return; }
            swipeNoClick = swipePressed;
            swipePressed = swiping = false;
            SwipePutBack();
        }

        // A swipe the mouse left without letting go (its button up elsewhere, a window taking it): the tiles go back.
        private void SwipeCancel()
        {
            if (!swipePressed && swipeFrom0.Count == 0) return;
            swipePressed = swiping = false;
            SwipePutBack();
            FillTools();
        }

        // A press moving: only while its button is still down on the front page.
        private void SwipeDragged(Point screen)
        {
            SwipeDragged(screen, (MouseButtons & MouseButtons.Left) != 0);
        }

        private void SwipeDragged(Point screen, bool leftDown)
        {
            if (!swipePressed) return;
            if (!leftDown || !ToolsFront) SwipeCancel();
            else SwipeMove(screen, Environment.TickCount);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetCapture();

        // Capture lost: once the message that lost it is done, a press not let go there is over. Another button let go
        // frees the capture, taken back while the left is still down; one another window took ends it.
        private void SwipeLost(Control held)
        {
            if (!swipePressed || !IsHandleCreated) return;
            BeginInvoke(new Action(delegate
            {
                if (!swipePressed) return;
                if ((MouseButtons & MouseButtons.Left) != 0 && GetCapture() == IntPtr.Zero && held != null && !held.IsDisposed) held.Capture = true;
                else SwipeCancel();
            }));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && SwipesAt(PointToScreen(e.Location))) SwipePress(PointToScreen(e.Location), Environment.TickCount);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SwipeDragged(PointToScreen(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && swipePressed) SwipeLetGo(PointToScreen(e.Location), Environment.TickCount);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            SwipeLost(this);
        }

        // Whether the wheel over this control is its own to scroll.
        private bool ScrollsItself(Control over)
        {
            for (Control at = over; at != null && at != this; at = at.Parent)
            {
                TextBoxBase box = at as TextBoxBase;
                ScrollableControl scrolls = at as ScrollableControl;
                if (box != null && box.Multiline || at is ListBox || at is ComboBox || at is ListView || at is TreeView || at is DataGridView || at is WebBrowser
                    || scrolls != null && scrolls.AutoScroll) return true;
            }
            return false;
        }

        // The next section or the one before, in the dropdown's order, past those with nothing showing; false at an end.
        private bool StepSection(int step)
        {
            List<Tool> all = Tools();
            List<KeyValuePair<string, string>> sections = ToolSectionsListed(all);
            int at = sections.FindIndex(one => one.Key == Showing()), next = at + step;
            while (next >= 0 && next < sections.Count && ShownIn(all, sections[next].Key).Count == 0) next += step;
            if (at < 0 || next < 0 || next >= sections.Count) return false;
            neonApp.ToolSection = sections[next].Key;
            toolFirst = 0;
            FillTools();
            return true;
        }

        // The wheel: a notch down the next section, up the one before, at most one each 150 ms however fast it spins, a turn
        // back starting afresh. Tilted, or a touchpad's sideways, it turns the page.
        private void WheelTools(int delta, bool sideways, int ms)
        {
            int notches;
            if (sideways) { if (Math.Sign(toolTilt) != Math.Sign(delta)) toolTilt = 0; toolTilt += delta; notches = toolTilt / 120; toolTilt -= notches * 120; }
            else { if (Math.Sign(toolWheel) != Math.Sign(delta)) toolWheel = 0; toolWheel += delta; notches = toolWheel / 120; toolWheel -= notches * 120; }
            if (notches == 0 || wheelMoved && ms - wheelAt >= 0 && ms - wheelAt < WheelRest) return;
            bool moved;
            if (!sideways) moved = StepSection(notches > 0 ? -1 : 1);
            else
            {
                int turn = notches > 0 ? 1 : -1;
                moved = turn > 0 && ToolsAhead || turn < 0 && toolFirst > 0;
                if (moved) { toolFirst = Math.Max(0, toolFirst + turn * TilesShown); FillTools(); }
            }
            if (moved) { wheelMoved = true; wheelAt = ms; }
        }

#if CHECKS
        // Pages a swipe turned, and the swipe driven at given times for the checks.
        internal int SwipeTurns;

        internal void SwipeFor(Point[] path, int[] ms, Control on)
        {
            ToolTile tile = on as ToolTile;
            Point first = (on ?? this).PointToScreen(path[0]);
            if (tile != null || SwipesAt(first)) SwipePress(first, ms[0]);
            for (int i = 1; i < path.Length - 1; i++) SwipeMove((on ?? this).PointToScreen(path[i]), ms[i]);
            Point last = (on ?? this).PointToScreen(path[path.Length - 1]);
            bool swiped = SwipeLetGo(last, ms[ms.Length - 1]);
            TileGlideStop();
            if (tile != null && !swiped && tile.ClientRectangle.Contains(path[path.Length - 1])) tile.Open();
        }

        internal void WheelFor(int delta, bool sideways, int ms) { WheelTools(delta, sideways, ms); }

        // The Mainframe as Windows draws it, the tiles' cuts with it; drawn by its controls when Windows gives nothing.
        private Bitmap SwipePicture()
        {
            Bitmap picture = new Bitmap(Width, Height);
            bool printed;
            using (Graphics drawing = Graphics.FromImage(picture))
            {
                drawing.Clear(Color.Black);
                IntPtr dc = drawing.GetHdc();
                try { printed = PrintWindow(Handle, dc, 2); }
                finally { drawing.ReleaseHdc(dc); }
            }
            Color first = picture.GetPixel(Width / 2, Height / 2);
            bool blank = true;
            for (int y = 0; y < Height && blank; y += 17)
                for (int x = 0; x < Width && blank; x += 17) blank = picture.GetPixel(x, y) == first;
            if (!printed || blank) DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
            return picture;
        }

        // The test build's stand-in tiles in Homelab, three pages of them, when run by hand; none in a smoke or bench run.
        internal static bool HomelabStandIns;

        private List<Tool> HomelabTiles()
        {
            List<Tool> made = new List<Tool>();
            for (int i = 0; i < 2 * TilesShown + 2; i++)
                made.Add(new Tool { Id = "homelab-test-" + i, Short = "Test " + (i + 1), Full = "Test tile " + (i + 1), Section = "homelab", Icon = "plugin", Open = delegate { } });
            return made;
        }
#endif
    }
}
