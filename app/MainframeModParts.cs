using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her own tabs, search field and list for a mod's pages, so its window is made of her parts and follows her
    // colours: Settings' tab keys, Search settings' field, the Personality list's rows boxed with her slim bar.
    internal sealed partial class Mainframe
    {
        internal const int ModTabWide = 90, ModTabGap = 6;

        // A row of her tab keys, the picked one lit. One key alone is a key that lights while it is on, and picking it
        // again turns it off (told as -1).
        internal Control ModTabs(string[] names, int picked, Action<int> chosen, Action<Exception> failed)
        {
            System.Windows.Forms.Panel row = new System.Windows.Forms.Panel { BackColor = Color.Transparent, Size = new Size(Math.Max(1, names.Length * (ModTabWide + ModTabGap) - ModTabGap), 22) };
            List<Key> keys = new List<Key>();
            for (int i = 0; i < names.Length; i++)
            {
                int at = i;
                Key key = new Key { Text = names[i], Font = strong, Accent = Cyan, Picked = i == picked, Bounds = new Rectangle(i * (ModTabWide + ModTabGap), 0, ModTabWide, 22) };
                key.AccessibleName = names[i];
                key.Click += delegate
                {
                    bool alone = names.Length == 1, now = alone ? !key.Picked : true;
                    foreach (Key one in keys) { one.Picked = one == key && now; one.Invalidate(); }
                    if (chosen == null) return;
                    try { chosen(now ? at : -1); }
                    catch (Exception error) { failed(error); }
                };
                keys.Add(key);
                row.Controls.Add(key);
            }
            return row;
        }

        // Her search field, its cue shown while it is empty; told each change of its words.
        internal Control ModField(string cue, Action<string> changed, Action<Exception> failed)
        {
            Entry entry = new Entry { Cue = cue, Font = Font, Size = new Size(200, 22) };
            entry.Box.Font = Font;
            entry.Box.AccessibleName = entry.AccessibleName = cue;
            entry.Box.TextChanged += delegate
            {
                if (changed == null) return;
                try { changed(entry.Box.Text); }
                catch (Exception error) { failed(error); }
            };
            return entry;
        }

        internal Control ModTextArea(string text, bool readOnly, Action<string> changed, Action<Exception> failed)
        {
            ModTextBox made = new ModTextBox(readOnly) { Font = Font, Size = new Size(240, 120) };
            made.Text = text ?? "";
            made.Box.TextChanged += delegate
            {
                if (changed == null) return;
                try { changed(made.Box.Text); }
                catch (Exception error) { failed(error); }
            };
            return made;
        }

        // Her text box for a mod: words in a frame like her lists', scrolled by her slim bar, never Windows' own.
        internal sealed class ModTextBox : Control
        {
            internal readonly TextBox Box;
            private readonly SlimBar bar = new SlimBar { BackColor = Ground };

            internal ModTextBox(bool readOnly)
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Box = new TextBox { Multiline = true, ReadOnly = readOnly, WordWrap = true, BorderStyle = BorderStyle.None, BackColor = Ground, ForeColor = White };
                Controls.Add(Box);
                Controls.Add(bar);
                bar.Watch(Box);
            }

            public override string Text { get { return Box.Text; } set { Box.Text = (value ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); } }

            protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Box.Font = Font; }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                float s = ScaleOf(this);
                int pad = (int)Math.Round(6 * s), thin = (int)Math.Round(SlimBar.Thin * s);
                Box.Bounds = new Rectangle(pad, pad, Math.Max(1, Width - pad * 2 - thin - (int)Math.Round(6 * s)), Math.Max(1, Height - pad * 2));
                bar.Bounds = new Rectangle(Box.Right + (int)Math.Round(4 * s), pad, thin, Math.Max(1, Box.Height));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Ground);
                using (Pen edge = new Pen(Neon.Edge)) e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            }
        }

        // Her lists' two row heights: one line, and two lines or a picture.
        internal const int RowOne = 22, RowTwo = 36;

        internal Control ModList(Func<CapriRow[]> rows, bool ticks, Func<int, bool> on, Action<int> clicked, int high, Action<Exception> failed)
        {
            return new ModListBox(rows, ticks, on, clicked, high, failed) { Font = Font, Size = new Size(240, 300) };
        }

        // Her list for a mod: the Personality list's rows, ticked or picked one at a time, boxed with her slim bar.
        internal sealed class ModListBox : Control
        {
            private readonly Func<CapriRow[]> items;
            private readonly int high;
            private readonly bool ticks;
            private readonly Func<int, bool> on;
            private readonly Action<int> clicked;
            private readonly Action<Exception> failed;
            private readonly ScrollPanel box = new ScrollPanel { BackColor = Ground, AutoScroll = true };
            private readonly SlimBar bar = new SlimBar { BackColor = Ground };
            private readonly List<WhoRow> rows = new List<WhoRow>();
            private readonly ToolTip tips = new ToolTip();

            protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }

            internal ModListBox(Func<CapriRow[]> items, bool ticks, Func<int, bool> on, Action<int> clicked, int high, Action<Exception> failed)
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                this.items = items;
                this.ticks = ticks;
                this.on = on;
                this.clicked = clicked;
                this.high = high;
                this.failed = failed;
                Controls.Add(box);
                Controls.Add(bar);
                bar.Watch(box);
                box.Scrolled += delegate { bar.Invalidate(); };
                Fill();
            }

            internal int Count { get { return rows.Count; } }

            public override void Refresh() { Fill(); base.Refresh(); }

            private void Fill()
            {
                CapriRow[] shown;
                try { shown = items == null ? new CapriRow[0] : items() ?? new CapriRow[0]; }
                catch (Exception error) { failed(error); shown = new CapriRow[0]; }
                // Rows are placed from the top, so the list is back at its top while they go in, then where it was as far as
                // the new rows reach: placed while scrolled, they sat that far down under a gap that scrolled up for ever.
                int was = -box.AutoScrollPosition.Y;
                box.AutoScrollPosition = Point.Empty;
                box.SuspendLayout();
                while (box.Controls.Count > 0) box.Controls[0].Dispose();
                rows.Clear();
                float s = ScaleOf(this);
                int y = 0;
                for (int i = 0; i < shown.Length; i++)
                {
                    int at = i;
                    // An empty item is a small break between groups.
                    if (shown[i] == null || string.IsNullOrEmpty(shown[i].Text)) { y += (int)(10 * s); continue; }
                    WhoRow row = new WhoRow { Text = shown[i].Text, Font = Font, NoTick = !ticks, Tag = at, Mark = shown[i].Mark, Picture = shown[i].Picture, Note = shown[i].Note, NoteColour = shown[i].NoteColour, Line = shown[i].Line,
                        Bounds = new Rectangle(0, y, Math.Max(1, box.ClientSize.Width), (int)(high * s)) };
                    y += (int)((high + 2) * s);
                    row.AccessibleName = shown[i].Text + (string.IsNullOrEmpty(shown[i].Note) ? "" : ", " + shown[i].Note);
                    if (!string.IsNullOrEmpty(shown[i].Tip)) tips.SetToolTip(row, shown[i].Tip);
                    EventHandler pick = delegate
                    {
                        if (clicked != null)
                            try { clicked(at); }
                            catch (Exception error) { failed(error); }
                        Lit();
                    };
                    row.Tick += pick;
                    row.Only += pick;
                    rows.Add(row);
                    box.Controls.Add(row);
                }
                box.ResumeLayout();
                box.AutoScrollPosition = new Point(0, Math.Max(0, Math.Min(was, y - box.ClientSize.Height)));
                box.Moved();
                Lit();
                bar.Invalidate();
            }

            // Each row's tick or light, as the mod says it is now.
            private void Lit()
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    bool now = false;
                    if (on != null)
                        try { now = on((int)rows[i].Tag); }
                        catch (Exception error) { failed(error); }
                    if (rows[i].Ticked != now) { rows[i].Ticked = now; rows[i].Invalidate(); }
                }
            }

            // The box inside its frame, the bar beside it, as the Personality list's.
            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                float s = ScaleOf(this);
                int pad = (int)Math.Round(4 * s), thin = (int)Math.Round(SlimBar.Thin * s);
                box.Bounds = new Rectangle(pad, pad, Math.Max(1, Width - pad * 2 - thin - (int)Math.Round(6 * s)), Math.Max(1, Height - pad * 2));
                bar.Bounds = new Rectangle(box.Right + (int)Math.Round(3 * s), pad + (int)Math.Round(2 * s), thin, Math.Max(1, box.Height - (int)Math.Round(4 * s)));
                foreach (WhoRow row in rows) row.Width = box.ClientSize.Width;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Ground);
                using (Pen edge = new Pen(Neon.Edge)) e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
