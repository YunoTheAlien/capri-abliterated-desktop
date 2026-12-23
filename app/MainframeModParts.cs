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

        // A small box at the pointer for an amount, kept on the screen, its field ready to type into.
        internal Form ModAmount(string cue, int most, Action<int> given, Action<Exception> failed)
        {
            AmountSheet sheet = new AmountSheet(this, SheetZoom(AmountSheet.Wide, AmountSheet.Tall), cue, most, given, failed);
            sheet.At = Cursor.Position;
            sheet.Show();
            sheet.Activate();
            sheet.Amount.Box.Focus();
            return sheet;
        }

        // The amount box: the amount typed (digits only, the cue while empty), All filling in the most, Give lit while the
        // amount is 1 to the most. Give or Enter hands it over and closes it; Esc or a click away closes it.
        private sealed class AmountSheet : ModSheet
        {
            internal const int Wide = 300, Tall = 44;
            internal readonly Entry Amount = new Entry();
            internal readonly Key All, Give;
#if CHECKS
            // Checks keep it open when another window takes the focus.
            internal bool Held;
#else
            private const bool Held = false;
#endif
            private readonly int most;
            private readonly Action<int> given;
            private readonly Action<Exception> failed;

            internal AmountSheet(Mainframe owner, float zoom, string cue, int most, Action<int> given, Action<Exception> failed) : base(owner, zoom, cue, null, Wide, Tall)
            {
                this.most = Math.Max(0, most);
                this.given = given;
                this.failed = failed;
                TopMost = true;
                Amount.Font = Amount.Box.Font = Font;
                Amount.Cue = cue;
                Amount.Bounds = Box(10, 10, 140, 24);
                Amount.Box.AccessibleName = Amount.AccessibleName = cue;
                Amount.Box.MaxLength = 9;
                Amount.Box.KeyPress += delegate(object sender, KeyPressEventArgs e) { if (!char.IsControl(e.KeyChar) && (e.KeyChar < '0' || e.KeyChar > '9')) e.Handled = true; };
                Amount.Box.TextChanged += delegate { Digits(); Ready(); };
                Controls.Add(Amount);
                All = Make("All", 156, 10, 66, 24, delegate { if (this.most > 0) { Amount.Box.Text = this.most.ToString(System.Globalization.CultureInfo.InvariantCulture); Amount.Box.SelectionStart = Amount.Box.Text.Length; } });
                All.AccessibleName = "All";
                Give = Make("Give", 226, 10, 66, 24, delegate { Hand(); });
                Give.AccessibleName = "Give";
                Ready();
                ResumeLayout(false);
            }

            internal int Typed
            {
                get
                {
                    int amount;
                    return int.TryParse(Amount.Box.Text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out amount) ? amount : 0;
                }
            }

            private bool Fits { get { int amount = Typed; return amount >= 1 && amount <= most; } }

            // Pasted words keep only their digits.
            private void Digits()
            {
                string text = Amount.Box.Text, kept = "";
                foreach (char one in text) if (one >= '0' && one <= '9') kept += one;
                if (kept != text) { Amount.Box.Text = kept; Amount.Box.SelectionStart = kept.Length; }
            }

            private void Ready()
            {
                bool fits = Fits;
                Give.Accent = fits ? Cyan : Rose;
                Give.DimInk = Neon.Tone(96, 44, 50);
                Give.Pick(fits);
                Give.Dimmed = !fits;
                All.Dimmed = most <= 0;
            }

            internal void Hand()
            {
                if (!Fits) return;
                int amount = Typed;
                Close();
                if (given == null) return;
                try { given(amount); }
                catch (Exception error) { failed(error); }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; Close(); }
                else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; Hand(); }
            }

            protected override void OnDeactivate(EventArgs e)
            {
                base.OnDeactivate(e);
                if (!Held && !IsDisposed) BeginInvoke(new Action(delegate { if (!IsDisposed) Close(); }));
            }

            // A plain box with a thin rim: none of a sheet's cut corners and edging.
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Ground);
                using (Pen rim = new Pen(Edge, 1)) e.Graphics.DrawRectangle(rim, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Region cut = Region;
                Region = null;
                if (cut != null) cut.Dispose();
            }

            // Its own fonts, made for each box, go with it.
            protected override void Dispose(bool disposing)
            {
                Font[] made = disposing ? new[] { Font, All.Font, Give.Font } : null;
                base.Dispose(disposing);
                if (made != null) foreach (Font one in made) one.Dispose();
            }
#if CHECKS
            internal void Press(Keys key) { OnKeyDown(new KeyEventArgs(key)); }
#endif
        }

#if CHECKS
        // The amount box: pasted words keep their digits, Give lit only from 1 to the most, All fills in the most, Enter
        // hands it over and closes, Esc closes with nothing given; pictures empty and typed. Null when it all holds.
        internal string CheckAmount(string output)
        {
            List<string> wrong = new List<string>();
            int told = -1;
            AmountSheet sheet = (AmountSheet)ModAmount("1,240 pts", 1240, delegate(int amount) { told = amount; }, delegate(Exception error) { wrong.Add("threw " + error.Message); });
            sheet.Held = true;
            Application.DoEvents();
            string crowded = sheet.Crowded();
            if (crowded != null) wrong.Add(crowded);
            if (sheet.Give.Picked || !sheet.Give.Dimmed) wrong.Add("Give lit with nothing typed");
            Point at = sheet.At ?? Point.Empty;
            Rectangle area = WindowPlace.AreaOf(new Rectangle(at, sheet.Size));
            if (sheet.At == null || !area.Contains(sheet.Bounds) || sheet.Location != WindowPlace.Inside(at, sheet.Size, area))
                wrong.Add("not at the pointer " + at + " inside " + area + ": " + sheet.Bounds);
            if (sheet.Region != null) wrong.Add("cut to a sheet's outline, not a plain box");
            sheet.Picture(System.IO.Path.Combine(output, "amount-empty.png"));
            sheet.Amount.Box.Text = "2a5x0";
            if (sheet.Amount.Box.Text != "250" || sheet.Typed != 250 || !sheet.Give.Picked) wrong.Add("typed 2a5x0: " + sheet.Amount.Box.Text + ", Give lit " + sheet.Give.Picked);
            sheet.Picture(System.IO.Path.Combine(output, "amount-typed.png"));
            sheet.Amount.Box.Text = "1241";
            if (sheet.Give.Picked) wrong.Add("Give lit past the most");
            sheet.Press(Keys.Enter);
            if (told != -1 || sheet.IsDisposed) wrong.Add("Enter gave past the most");
            sheet.Amount.Box.Text = "0";
            if (sheet.Give.Picked) wrong.Add("Give lit at 0");
            sheet.All.PerformClick();
            if (sheet.Amount.Box.Text != "1240") wrong.Add("All filled in " + sheet.Amount.Box.Text);
            sheet.Press(Keys.Enter);
            Application.DoEvents();
            if (told != 1240 || !sheet.IsDisposed) wrong.Add("Enter: given " + told + ", closed " + sheet.IsDisposed);
            told = -1;
            AmountSheet again = (AmountSheet)ModAmount("5 pts", 5, delegate(int amount) { told = amount; }, delegate(Exception error) { wrong.Add("threw " + error.Message); });
            again.Held = true;
            again.Amount.Box.Text = "3";
            again.Press(Keys.Escape);
            Application.DoEvents();
            if (told != -1 || !again.IsDisposed) wrong.Add("Esc: given " + told + ", closed " + again.IsDisposed);
            if (!again.IsDisposed) again.Close();
            if (!sheet.IsDisposed) sheet.Close();
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }
#endif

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
                    WhoRow row = new WhoRow { Text = shown[i].Text, Font = Font, NoTick = !ticks, Tag = at, Mark = shown[i].Mark, Picture = shown[i].Picture, Note = shown[i].Note, NoteColour = shown[i].NoteColour, Line = shown[i].Line, Struck = shown[i].Struck,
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
