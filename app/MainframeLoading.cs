using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    // The Mainframe while she loads: on screen early in her start, all of it as it will be but TOOLS, where LOADING...
    // sits over a bar her start's steps fill (Boot.cs). When she is up the tools come in, in the same window.
    internal sealed partial class Mainframe
    {
        private const int LoadingBarWide = 160, LoadingBarTall = 10, LoadingWordsGap = 10;
        private LoadingTools loadingTools;

        internal bool Loading { get { return loadingTools != null; } }

        internal void BeginLoading()
        {
            if (loadingTools != null) return;
            loadingTools = new LoadingTools(Rose, Cyan, Narrow);
            loadingTools.AccessibleName = "Loading";
            Controls.Add(loadingTools);
            PlaceLoading();
            HideToolsForLoading();
            Boot.Moved = LoadingMoved;
        }

        // A step of her start: the bar moves and what is waiting to be drawn on the Mainframe is drawn, though her
        // window's thread is still busy with the start.
        private void LoadingMoved(double part)
        {
            if (loadingTools == null || IsDisposed) return;
            loadingTools.Part = part;
            PlaceLoading();
            loadingTools.Invalidate();
            if (!IsHandleCreated || !Visible) return;
            RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0100 | 0x0080);
            // Looking at the queue is what tells Windows a window is still alive, so it never greys it as not responding.
            QueueMessage waiting;
            PeekMessage(out waiting, IntPtr.Zero, 0, 0, 0);
        }

        internal void EndLoading()
        {
            if (loadingTools == null) return;
            Boot.Moved = null;
            Controls.Remove(loadingTools);
            loadingTools.Dispose();
            loadingTools = null;
            toolSectionKey.Visible = true;
            FillTools();
        }

        private void HideToolsForLoading()
        {
            toolSectionKey.Visible = false;
            foreach (ToolTile tile in toolTiles) if (tile != null) tile.Visible = false;
            toolBack.Visible = toolNext.Visible = toolPage.Visible = false;
        }

        private void PlaceLoading()
        {
            // Sized again each time, since the first layout at the screen's scale comes after it is made.
            loadingTools.Tall = Scaled(30);
            loadingTools.BarWide = Scaled(LoadingBarWide);
            loadingTools.BarTall = Scaled(LoadingBarTall);
            loadingTools.Gap = Scaled(LoadingWordsGap);
            loadingTools.Bounds = Rectangle.FromLTRB(Scaled(28), Scaled(ToolsTop + 30), Scaled(28 + TileColumns * Tile + (TileColumns - 1) * TileGap), Scaled(PagerAt + 22 - KeyFoot));
            loadingTools.BringToFront();
        }

#if CHECKS
        // Loading and back on the main page: the tools held back and LOADING... in their place, still held back when the
        // tools are laid out again mid-start, the bar moved by a step, then the tools back as they were.
        internal void SmokeLoading(List<string> checks)
        {
            int tilesBefore = 0;
            foreach (ToolTile tile in toolTiles) if (tile != null && tile.Visible) tilesBefore++;
            if (tilesBefore == 0 || !toolSectionKey.Visible) throw new Exception("The main page showed no tools before loading.");
            BeginLoading();
            try
            {
                FillTools();
                foreach (ToolTile tile in toolTiles) if (tile != null && tile.Visible) throw new Exception("A tile showed while loading: " + tile.Text);
                if (toolSectionKey.Visible || toolBack.Visible || toolNext.Visible) throw new Exception("The dropdown or pager showed while loading.");
                if (!loadingTools.Visible || loadingTools.Parent != this) throw new Exception("LOADING... isn't on the Mainframe.");
                Rectangle tools = Rectangle.FromLTRB(Scaled(28), Scaled(ToolsTop + 30), Scaled(356), Scaled(ToolsBottom));
                if (!tools.Contains(loadingTools.Bounds)) throw new Exception("LOADING... at " + loadingTools.Bounds + " is outside TOOLS " + tools + ".");
                foreach (Control other in Controls)
                    if (other != loadingTools && other.Visible && other.Bounds.IntersectsWith(loadingTools.Bounds) && !(other is Head)) throw new Exception("LOADING... covers " + (other.AccessibleName ?? other.Text) + ".");
                if (Boot.Moved == null) throw new Exception("Her start's steps don't reach the loading bar.");
                Boot.Moved(0.5);
                if (Math.Abs(loadingTools.Part - 0.5) > 0.001) throw new Exception("The loading bar didn't move with a step.");
            }
            finally { EndLoading(); }
            int tilesAfter = 0;
            foreach (ToolTile tile in toolTiles) if (tile != null && tile.Visible) tilesAfter++;
            if (Loading || Boot.Moved != null || !toolSectionKey.Visible || tilesAfter != tilesBefore) throw new Exception("The tools didn't come back after loading: " + tilesAfter + " of " + tilesBefore + " tiles.");
            for (int count = 1; count < 40; count++)
            {
                double part = Boot.Filled("no such step", 0, count);
                if (part < 0 || part > 0.95) throw new Exception("The bar's fill went to " + part + ".");
            }
            checks.Add("PASS the Mainframe while she loads: its tools held back for LOADING... and its bar inside TOOLS, covering nothing, held back through a layout, the bar moved by her start's steps, and the same tools back after");
        }
#endif

        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr window, IntPtr area, IntPtr region, uint flags);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out QueueMessage message, IntPtr window, uint first, uint last, uint remove);

        [StructLayout(LayoutKind.Sequential)]
        private struct QueueMessage { internal IntPtr Window; internal uint Kind; internal IntPtr Wide, Long; internal uint Time; internal int X, Y; }

        // LOADING... over its bar, the page behind showing through.
        private sealed class LoadingTools : Control
        {
            private readonly Color words, bar;
            private readonly FontFamily family;
            internal int Tall, BarWide, BarTall, Gap;
            internal double Part;

            internal LoadingTools(Color words, Color bar, FontFamily family)
            {
                this.words = words;
                this.bar = bar;
                this.family = family;
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
                TabStop = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                const string loading = "LOADING...";
                using (Font font = new Font(family ?? FontFamily.GenericSansSerif, Math.Max(8, Tall), FontStyle.Regular, GraphicsUnit.Pixel))
                using (Pen edge = new Pen(bar, 1))
                using (SolidBrush fill = new SolidBrush(bar))
                {
                    Size said = TextRenderer.MeasureText(e.Graphics, loading, font, Size.Empty, TextFormatFlags.NoPadding);
                    int top = (Height - (said.Height + Gap + BarTall)) / 2;
                    TextRenderer.DrawText(e.Graphics, loading, font, new Point((Width - said.Width) / 2, top), words, TextFormatFlags.NoPadding);
                    Rectangle box = new Rectangle((Width - BarWide) / 2, top + said.Height + Gap, BarWide, BarTall);
                    e.Graphics.DrawRectangle(edge, box.X, box.Y, box.Width - 1, box.Height - 1);
                    int wide = (int)Math.Round((box.Width - 4) * Math.Max(0, Math.Min(1, Part)));
                    if (wide > 0) e.Graphics.FillRectangle(fill, box.X + 2, box.Y + 2, wide, box.Height - 4);
                }
            }
        }
    }
}
