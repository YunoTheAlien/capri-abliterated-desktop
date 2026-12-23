using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        // The same corners, title type and caption keys as Mainframe. The body keeps
        // its own coordinate system, including the Dive map and its mouse targets.
        internal class FramedWindow : Form, LookWindow
        {
            private readonly bool sizable, game;
            private Key closeKey, smaller, larger;
            internal float FrameScale { get; private set; }
            private int Px(int value) { return (int)Math.Round(value * FrameScale); }
            private int Header { get { return Px(48); } }
            protected Rectangle Body
            {
                get
                {
                    int edge = Px(7);
                    return new Rectangle(edge, Header, Math.Max(1, ClientSize.Width - edge * 2),
                        Math.Max(1, ClientSize.Height - Header - edge));
                }
            }

            internal FramedWindow(bool resize = false, bool play = false)
            {
                FrameScale = 1;
                sizable = resize;
                game = play;
                DoubleBuffered = ResizeRedraw = true;
                FormBorderStyle = FormBorderStyle.None;
                MinimizeBox = play;
                Neon.NeverFullScreen(this);
            }

            private Key CaptionKey(string name, int glyph, Action action)
            {
                Key key = new Key(true) { AccessibleName = name, Glyph = glyph, TabStop = false };
                key.Click += delegate { action(); };
                Controls.Add(key);
                return key;
            }

#if CHECKS
            internal void CheckCaption(string name)
            {
                foreach (Key key in new[] {closeKey, smaller, larger})
                {
                    if (key == null || key.AccessibleName != name) continue;
                    if (key.CanSelect) throw new Exception("Caption takes gameplay keys");
                    key.PressCaption();
                    // Its own paint only: a game window on a 12 ms frame clock that paints slower than that, maximized on a big
                    // screen, keeps the queue full, so pumping every message never returned (SmokeNeoniHouse stuck 180 s).
                    Update();
                    return;
                }
                throw new Exception("Missing caption " + name);
            }
#endif

            protected override void OnLoad(EventArgs e)
            {
                if (closeKey == null)
                {
                    using (Graphics display = CreateGraphics()) FrameScale = Math.Max(1, display.DpiX / 96f);
                    // All existing dialog controls use body coordinates. Preserve the
                    // original margins before anchoring the note editor to the new size.
                    SuspendLayout();
                    Size body = ClientSize;
                    int extra = Header + Px(7);
                    if (game)
                    {
                        Size limit = Screen.FromControl(this).WorkingArea.Size;
                        ClientSize = new Size(Math.Min(limit.Width,body.Width + 2*Px(7)),Math.Min(limit.Height,body.Height + extra));
                    }
                    else
                    {
                        ClientSize = new Size(body.Width, body.Height + extra);
                        foreach (Control part in Controls) part.Top += Header;
                    }
                    closeKey = CaptionKey("Close", 2, Close);
                    if (game)
                    {
                        smaller = CaptionKey("Minimize", 1, delegate { WindowState = FormWindowState.Minimized; });
                        larger = CaptionKey("Maximize", 9, delegate {
                            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
                            else { MaximizedBounds = Screen.FromControl(this).WorkingArea; WindowState = FormWindowState.Maximized; }
                        });
                    }
                    ResumeLayout(true);
                    ArrangeFrame();
                    if (StartPosition == FormStartPosition.CenterParent) CenterToParent();
                    if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
                }
                base.OnLoad(e);
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                if (closeKey != null) ArrangeFrame();
            }

            private void ArrangeFrame()
            {
                if (WindowState == FormWindowState.Minimized || ClientSize.Width < 1) return;
                int x = ClientSize.Width - Px(14);
                foreach (Key key in new[] { closeKey, larger, smaller })
                {
                    if (key == null) continue;
                    x -= Px(32);
                    key.Bounds = new Rectangle(x, Px(10), Px(30), Px(28));
                }
                if (larger != null) larger.AccessibleName = WindowState == FormWindowState.Maximized ? "Restore" : "Maximize";
                Neon.Clip(this, 16 * FrameScale, 6 * FrameScale);
            }

            protected virtual void PaintBody(Graphics g) { }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (closeKey == null || WindowState == FormWindowState.Minimized) return;
                Graphics g = e.Graphics;
                float scale = FrameScale;
                GraphicsState state = g.Save();
                g.IntersectClip(new Rectangle(0,0,Width,Header));
                Neon.Backdrop(g, ClientSize, 210 * scale);
                g.Restore(state);
                int right = (smaller ?? closeKey).Left - Px(6);
                using (Font title = Neon.Display(21 * scale, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,Text.ToUpperInvariant(),title,new Rectangle(Px(22),0,Math.Max(1,right-Px(22)),Header),
                        Neon.Rose,TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                using (Pen rule = new Pen(Neon.Rule,scale)) g.DrawLine(rule,Px(7),Header-1,Width-Px(7),Header-1);
                if (game)
                {
                    state = g.Save();
                    g.IntersectClip(Body);
                    g.TranslateTransform(Body.X,Body.Y);
                    PaintBody(g);
                    g.Restore(state);
                }
                Edging(g,this,scale);
            }

            // Use the OS move/size loop, keeping the HUD and caption buttons out of it.
            internal int FrameHit(Point p)
            {
                if (sizable && WindowState == FormWindowState.Normal)
                {
                    int edge = Px(7), corner = Px(19);
                    bool l = p.X < edge, r = p.X >= Width-edge, t = p.Y < edge, b = p.Y >= Height-edge;
                    if (p.X < corner && p.Y < corner) return 13;
                    if (p.X >= Width-corner && p.Y < corner) return 14;
                    if (p.X < corner && p.Y >= Height-corner) return 16;
                    if (p.X >= Width-corner && p.Y >= Height-corner) return 17;
                    if (l || r || t || b) return l ? 10 : r ? 11 : t ? 12 : 15;
                }
                if (p.Y >= Header || closeKey == null || closeKey.Bounds.Contains(p) ||
                    (game && (smaller.Bounds.Contains(p) || larger.Bounds.Contains(p)))) return 1;
                return 2;
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != 0x84 || m.Result != (IntPtr)1) return;
                int xy = unchecked((int)m.LParam.ToInt64());
                m.Result = (IntPtr)FrameHit(PointToClient(new Point((short)xy, (short)(xy >> 16))));
            }
        }
    }
}
