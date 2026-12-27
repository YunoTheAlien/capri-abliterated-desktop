namespace CircuitLab
{
    // The build joins the same rail geometry used by the host. No reflection
    // into DesktopNeon: standalone and installed copies paint the same frame.
    internal sealed partial class RailPainter
    {
        readonly Ink Neon;
        internal RailPainter(Ink ink) { Neon=ink; }

        internal Region Outline(Size size)
        {
            using(var path=new GraphicsPath())
            {
                path.AddPolygon(Cut(0,0,size.Width,size.Height,CornerCut));
                return new Region(path);
            }
        }
        internal void Paint(Graphics g,Size size)
        {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(-Outside,-Outside);
            float w=size.Width+Outside*2,h=size.Height+Outside*2;
            using(var hole=new GraphicsPath())
            {
                hole.AddPolygon(Cut(27,27,w-54,h-54,13));
                g.SetClip(hole,CombineMode.Exclude);
                Rails(g,w,h);
            }
            g.Restore(state);
        }
    }

    internal partial class Bench
    {
        readonly Panel workspace=new Panel();
        readonly Font captionFont=new Font("Bahnschrift Condensed",22,FontStyle.Regular,GraphicsUnit.Pixel);
        Button closeKey,restoreKey,hideKey;
        RailPainter frame;

        Button WindowKey(string name,string glyph,Action click)
        {
            var key=new Button { AccessibleName=name, Text=glyph, TabStop=false,
                Font=this.glyph, FlatStyle=FlatStyle.Flat, Size=new Size(28,26),
                UseVisualStyleBackColor=false };
            key.FlatAppearance.BorderSize=0;
            key.Click+=delegate { click(); };
            tips.SetToolTip(key,name);
            Controls.Add(key);
            return key;
        }

        void SetupFrame()
        {
            DoubleBuffered=ResizeRedraw=true;
            FormBorderStyle=FormBorderStyle.None;
            Controls.Add(workspace);
            closeKey=WindowKey("Close","\ue8bb",Close);
            restoreKey=WindowKey("Maximise","\ue922",ToggleSize);
            hideKey=WindowKey("Minimise","\ue921",()=>WindowState=FormWindowState.Minimized);
            RefreshFrame();
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize=new Size(1070,726);
            ClientSize=new Size(Math.Min(1480,area.Width),Math.Min(976,area.Height));
            SizeChanged+=delegate { LayoutFrame(); };
            LayoutFrame();
        }
        void ToggleSize()
        {
            if(WindowState==FormWindowState.Maximized) WindowState=FormWindowState.Normal;
            else
            {
                MaximizedBounds=Screen.FromControl(this).WorkingArea;
                WindowState=FormWindowState.Maximized;
            }
        }
        void LayoutFrame()
        {
            if(WindowState==FormWindowState.Minimized || ClientSize.Width<200 || ClientSize.Height<100)return;
            bool full=WindowState==FormWindowState.Maximized;
            Region=full?null:frame.Outline(ClientSize);
            closeKey.Location=new Point(ClientSize.Width-50,21);
            restoreKey.Location=new Point(closeKey.Left-32,21);
            hideKey.Location=new Point(restoreKey.Left-32,21);
            restoreKey.AccessibleName=full?"Restore":"Maximise";
            restoreKey.Text=full?"\ue923":"\ue922";
            tips.SetToolTip(restoreKey,restoreKey.AccessibleName);
            workspace.SetBounds(20,56,ClientSize.Width-40,ClientSize.Height-76);
        }
        void RefreshFrame()
        {
            frame=new RailPainter(ink);
            BackColor=ink.Glow;
            foreach(var key in new[]{hideKey,restoreKey,closeKey})
            {
                key.BackColor=ink.Glow;key.ForeColor=ink.Faint;
                key.FlatAppearance.MouseOverBackColor=ink.Brim;
            }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(frame==null || Width<200 || Height<100)return;
            frame.Paint(e.Graphics,Size);
            TextRenderer.DrawText(e.Graphics,Text,captionFont,new Rectangle(26,16,hideKey.Left-32,36),
                ink.Rose,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate(new Rectangle(20,16,Width,36));
        }
        // Keep the normal Windows move/resize behaviour on a drawn caption.
        internal int FrameHit(Point p)
        {
            if(WindowState!=FormWindowState.Maximized)
            {
                int w=ClientSize.Width,h=ClientSize.Height;
                if(p.Y<19 && p.X<19)return 13;
                if(p.Y<19 && p.X>=w-19)return 14;
                if(p.Y>=h-19 && p.X<19)return 16;
                if(p.Y>=h-19 && p.X>=w-19)return 17;
                if(p.X<7)return 10;
                if(p.X>=w-7)return 11;
                if(p.Y<7)return 12;
                if(p.Y>=h-7)return 15;
            }
            return p.Y<56 && !closeKey.Bounds.Contains(p) && !hideKey.Bounds.Contains(p)
                && !restoreKey.Bounds.Contains(p)?2:1;
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if(m.Msg!=0x84 || m.Result!=(IntPtr)1 || hideKey==null)return;
            int xy=unchecked((int)m.LParam.ToInt64());
            m.Result=(IntPtr)FrameHit(PointToClient(new Point(unchecked((short)xy),xy>>16)));
        }
    }
}
