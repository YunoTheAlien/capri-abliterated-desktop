using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        // A mod's row of picture keys with a drawer under it (ICapriUi.Drawers): picking a key slides the drawer open with
        // what it holds, picking it again slides it shut, picking another swaps what is in it.
        internal Control ModDrawers(string[] names, Image[] pictures, Func<int, Control> contents, Action<Exception> failed)
        {
            return new Drawers(names, pictures, contents, failed) { Font = Font };
        }

        // The same keys without the drawer (ICapriUi.PictureKeys): a pick lights its key and is told; again, put out, -1.
        internal Control ModPictureKeys(string[] names, Image[] pictures, Action<int> picked, Action<Exception> failed)
        {
            return new Drawers(names, pictures, null, failed) { Font = Font, KeysOnly = picked };
        }

        internal sealed class Drawers : Control
        {
            internal Action<int> KeysOnly;
            internal const int KeyWide = 86, KeyHigh = 92, KeyGap = 6, Inset = 10;
            private readonly string[] names;
            private readonly Image[] pictures;
            private readonly Func<int, Control> contents;
            private readonly Action<Exception> failed;
            private readonly System.Windows.Forms.Panel inside = new System.Windows.Forms.Panel { BackColor = Color.Transparent };
            // Its moving part runs on her one clock at her panels' pace, and only while it moves.
            private readonly Clock.Frames glide = new Clock.Frames("mod drawer") { Interval = Clock.PanelMs };
            private int picked = -1, hovered = -1, open, wanted;

            internal Drawers(string[] names, Image[] pictures, Func<int, Control> contents, Action<Exception> failed)
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                this.names = names;
                this.pictures = pictures;
                this.contents = contents;
                this.failed = failed;
                Cursor = Cursors.Hand;
                inside.Visible = false;
                Controls.Add(inside);
                glide.Tick += delegate { Step(); };
                Size = new Size(names.Length * (KeyWide + KeyGap) - KeyGap, KeyHigh);
            }

            internal int Picked { get { return picked; } }
            internal bool Moving { get { return glide.Enabled; } }

            private int KeysHigh { get { return Math.Max(1, Height - open); } }

            // A key's width at scale s: its own, or narrower so every key fits the row it was given.
            private float Wide(float s) { return Math.Min(KeyWide * s, (Width - (names.Length - 1) * KeyGap * s) / Math.Max(1, names.Length)); }

            // Key i's box at scale s, its rim's width taken off both sides: each key starts a gap after the one before.
            internal RectangleF KeyBox(int i, float s, float line) { float wide = Wide(s); return new RectangleF(i * (wide + KeyGap * s) + line / 2, line / 2, wide - line, KeyHigh * s - line); }

            // A picture on its key: 48 tall in proportion, or the key's width less its margins when wider.
            internal static RectangleF PictureIn(RectangleF box, Size picture, float s)
            {
                float tall = 48 * s, wide = tall * picture.Width / Math.Max(1, picture.Height), room = Math.Max(0, box.Width - 12 * s);
                if (wide > room) { tall = tall * room / Math.Max(1, wide); wide = room; }
                return new RectangleF(box.Left + (box.Width - wide) / 2, box.Top + 10 * s + (48 * s - tall) / 2, wide, tall);
            }
            private int KeyAt(Point at)
            {
                float s = KeysHigh / (float)KeyHigh;
                if (at.Y > KeysHigh) return -1;
                float wide = Wide(s);
                int i = (int)(at.X / (wide + KeyGap * s));
                return i >= 0 && i < names.Length && at.X - i * (wide + KeyGap * s) <= wide ? i : -1;
            }

            // Picks a key as a click would: open, shut, or swap.
            internal void Pick(int i)
            {
                if (i < 0 || i >= names.Length) return;
                if (KeysOnly != null)
                {
                    picked = i == picked ? -1 : i;
                    Invalidate();
                    try { KeysOnly(picked); }
                    catch (Exception error) { failed(error); }
                    return;
                }
                if (i == picked && wanted > 0) { wanted = 0; glide.Start(); Invalidate(); return; }
                Control made;
                try { made = contents(i); }
                catch (Exception error) { failed(error); return; }
                if (made == null) return;
                foreach (Control old in inside.Controls) old.Dispose();
                inside.Controls.Clear();
                float s = KeysHigh / (float)KeyHigh;
                ScaleMod(made, s, true);
                made.Location = new Point((int)(Inset * s), (int)(Inset * s));
                inside.Controls.Add(made);
                picked = i;
                wanted = made.Height + (int)(2 * Inset * s);
                inside.Visible = true;
                Place();
                // Her window takes its new height at once, so only the drawer moves while it slides.
                Room(wanted);
                glide.Start();
                Invalidate();
            }

            // How far her window has grown for the drawer.
            private int grown;

            // Her window grown or shrunk by the drawer's height, once: kept on the screen, moved up when it would leave it.
            private void Room(int high)
            {
                Form window = FindForm();
                if (window == null || !window.Visible || high == grown) return;
                Rectangle room = Screen.FromControl(window).WorkingArea;
                window.Height = Math.Min(room.Height, window.Height + high - grown);
                if (window.Bottom > room.Bottom) window.Top = Math.Max(room.Top, room.Bottom - window.Height);
                grown = high;
            }

            // Each tick closes a quarter of the gap, at least a few pixels, so it eases in. Only the drawer moves: her
            // window grew before it opened and shrinks once it has shut.
            private void Step()
            {
                int gap = wanted - open;
                if (gap == 0)
                {
                    glide.Stop();
                    Room(open);
                    if (open == 0) { inside.Visible = false; picked = -1; Invalidate(); }
                    return;
                }
                int by = Math.Sign(gap) * Math.Min(Math.Abs(gap), Math.Max(6, Math.Abs(gap) / 4));
                int keys = KeysHigh;
                open += by;
                Height = keys + open;
                Place();
                Invalidate();
            }

            private void Place() { inside.Bounds = new Rectangle(0, KeysHigh, Width, Math.Max(0, open)); }

            // A key's whole name in her tip while the mouse is on it: a narrow key cuts it with "...".
            private ToolTip tips;

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int at = KeyAt(e.Location);
                if (at == hovered) return;
                hovered = at;
                if (tips == null) { tips = WorkPaint.Tips(delegate { return Font; }); Disposed += delegate { tips.Dispose(); }; }
                tips.SetToolTip(this, at >= 0 ? names[at] : "");
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = -1; Invalidate(); }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button == MouseButtons.Left) Pick(KeyAt(e.Location));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Neon.Ground);
                float s = KeysHigh / (float)KeyHigh, line = Math.Max(1f, s), cut = 10 * s;
                RectangleF chosen = RectangleF.Empty;
                float keyWide = Wide(s);
                for (int i = 0; i < names.Length; i++)
                {
                    RectangleF box = KeyBox(i, s, line);
                    bool lit = i == hovered || i == picked;
                    if (i == picked) chosen = box;
                    using (GraphicsPath edge = Neon.Cut(box, cut, 0, i == picked && open > 0 ? 0 : cut, 0))
                    using (Brush fill = new SolidBrush(lit ? Neon.Hover : Neon.Field))
                    using (Pen rim = new Pen(i == picked ? Neon.Cyan : lit ? Neon.Cyan : Neon.Edge, line))
                    {
                        g.FillPath(fill, edge);
                        g.DrawPath(rim, edge);
                    }
                    using (Pen hot = new Pen(Neon.Hot, 2 * line)) g.DrawLine(hot, box.Left, box.Top + cut, box.Left + cut, box.Top);
                    Image picture = pictures != null && i < pictures.Length ? pictures[i] : null;
                    if (picture != null)
                    {
                        InterpolationMode was = g.InterpolationMode;
                        PixelOffsetMode offset = g.PixelOffsetMode;
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(picture, PictureIn(box, picture.Size, s));
                        g.InterpolationMode = was;
                        g.PixelOffsetMode = offset;
                    }
                    Rectangle words = new Rectangle((int)(box.Left + 4 * s), (int)(box.Top + 60 * s), (int)(box.Width - 8 * s), (int)(box.Height - 62 * s));
                    TextRenderer.DrawText(g, names[i], Font, words, Neon.Rose, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                if (open <= 0) return;
                // The drawer: its frame hangs from the picked key, open along that key's bottom.
                RectangleF drawer = new RectangleF(line / 2, KeysHigh - line / 2, Width - line, open - line);
                using (GraphicsPath edge = Neon.Cut(drawer, 0, 0, cut, 0))
                using (Brush fill = new SolidBrush(Neon.Field))
                using (Pen rim = new Pen(Neon.Cyan, line))
                {
                    g.FillPath(fill, edge);
                    g.DrawPath(rim, edge);
                }
                if (!chosen.IsEmpty)
                    using (Pen gap = new Pen(Neon.Field, line * 2)) g.DrawLine(gap, chosen.Left + line, KeysHigh - line / 2, chosen.Right - line, KeysHigh - line / 2);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) glide.Dispose();
                base.Dispose(disposing);
            }
        }
    }

#if CHECKS
    internal sealed partial class Companion
    {
        // Drawer keys at 1 to 12 a row, in a narrow, middle and wide row: each inside the row, none touching the next, its
        // picture inside it, wide or tall.
        private void SmokeDrawerKeys(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            foreach (int row in new[] { 300, 600, 900 })
                for (int n = 1; n <= 12; n++)
                {
                    string[] names = new string[n];
                    for (int i = 0; i < n; i++) names[i] = "Key " + i;
                    using (Mainframe.Drawers drawers = new Mainframe.Drawers(names, null, null, null) { Width = row })
                        for (int i = 0; i < n; i++)
                        {
                            RectangleF box = drawers.KeyBox(i, 1f, 1f);
                            bool past = box.Right > row || box.Width <= 0 || (i + 1 < n && box.Right >= drawers.KeyBox(i + 1, 1f, 1f).Left);
                            RectangleF wide = Mainframe.Drawers.PictureIn(box, new Size(200, 40), 1f), tall = Mainframe.Drawers.PictureIn(box, new Size(40, 200), 1f);
                            bool spills = wide.Left < box.Left || wide.Right > box.Right + 0.01f || tall.Left < box.Left || tall.Right > box.Right + 0.01f;
                            if (past || spills) { wrong.Add(n + " keys in " + row + ": key " + i + (past ? " overlaps or leaves the row" : " has its picture outside it")); break; }
                        }
                }
            if (wrong.Count > 0) throw new Exception("Drawer keys: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS drawer keys: 1 to 12 a row at 300, 600 and 900 wide, each inside its row, none touching the next, a wide or tall picture inside its key");
        }
    }
#endif
}
