using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    // One spacing guide for pages of rows, taken from Settings: under a band to its first row, between rows, and from a
    // last row to the next band. Rows that touch by design, like BRAIN's tiers, stay together.
#if !CROSS
    internal sealed partial class Mainframe
    {
        // In layout pixels, measured box to box; on screen they read as Settings' 13, 8 and 15.
        internal const int SpaceUnderBand = 8, SpaceBetweenRows = 8, SpaceOverBand = 12;
        // Rows this close or closer are one block by design, like a list of tiers, and keep their spacing.
        private const int Huddle = 4;

        // What a control shows on the page: a band its whole plate, a key its face, a label only with words in it.
        private static Rectangle Seen(Control control, float s)
        {
            Head head = control as Head;
            if (head != null) return Rectangle.Round(head.Band(s));
            Rectangle box = control.Bounds;
            if (control is Key) box.Height -= (int)Math.Round(KeyFoot * s);
            // A tier row counts only its line of words, 16 tall in the middle of its box, so its gaps read like the rest.
            if (control is Rung) { int half = (int)Math.Round(8 * s); box = new Rectangle(box.Left, box.Top + box.Height / 2 - half, box.Width, half * 2); }
            // A fixed-size label counts only as tall as its words.
            Label words = control as Label;
            if (words != null && !words.AutoSize) box.Height = Math.Min(box.Height, words.GetPreferredSize(new Size(words.Width, 0)).Height);
            return box;
        }

        // Moves each row so its gap to the row above follows the guide. The first rows, down to and with the first band,
        // stay where they are. Gives back the lowest shown bottom.
        private int EvenRows(List<Control> shown)
        {
            float s = Unit();
            shown.RemoveAll(delegate(Control one) { return !one.Visible || one is Label && !(one is Head) && one.Text.Length == 0; });
            shown.Sort(delegate(Control a, Control b) { return Seen(a, s).Top.CompareTo(Seen(b, s).Top); });
            List<List<Control>> rows = new List<List<Control>>();
            int bottom = int.MinValue;
            foreach (Control one in shown)
            {
                Rectangle seen = Seen(one, s);
                // Keys on a band's plate, like WORKSPACE and LOG, are its row; a row under the band is its own.
                if (rows.Count > 0 && seen.Top < bottom && !OnlyUnder(rows[rows.Count - 1], seen, s)) { rows[rows.Count - 1].Add(one); bottom = Math.Max(bottom, seen.Bottom); continue; }
                rows.Add(new List<Control> { one });
                bottom = seen.Bottom;
            }
            int anchored = rows.FindIndex(delegate(List<Control> row) { return row.Exists(delegate(Control one) { return one is Head; }); });
            // A row keeps its place beside the row above when they huddle, and moves with it.
            int aboveWas = int.MinValue, aboveNow = int.MinValue, lowest = 0, moved = 0;
            // A list of tiers keeps its own steps, whatever keys sit beside them.
            bool bandAbove = false, tiersAbove = false;
            for (int i = 0; i < rows.Count; i++)
            {
                int top = int.MaxValue, under = int.MinValue;
                bool band = false, tiers = rows[i].Exists(delegate(Control one) { return one is Rung; });
                foreach (Control one in rows[i]) { Rectangle seen = Seen(one, s); top = Math.Min(top, seen.Top); under = Math.Max(under, seen.Bottom); }
                // A band's row is one that ends with the band's plate, not a row of keys that sits inside it.
                foreach (Control one in rows[i]) if (one is Head && Seen(one, s).Bottom >= under) band = true;
                int move = 0;
                if (anchored >= 0 && i > anchored)
                    move = !(tiers && tiersAbove) && (bandAbove || top - aboveWas > (int)Math.Round(Huddle * s)) ? aboveNow + (int)Math.Round((band ? SpaceOverBand : bandAbove ? SpaceUnderBand : SpaceBetweenRows) * s) - top : moved;
                if (move != 0) foreach (Control one in rows[i]) one.Top += move;
                moved = move;
                aboveWas = under;
                aboveNow = under + move;
                bandAbove = band;
                tiersAbove = tiers;
                lowest = Math.Max(lowest, aboveNow);
            }
            return lowest;
        }

        // Whether a control starts in the lower half of the band ending a row, so it sits under the band, not on it.
        private static bool OnlyUnder(List<Control> row, Rectangle seen, float s)
        {
            foreach (Control one in row)
            {
                Head head = one as Head;
                if (head == null) continue;
                Rectangle band = Seen(head, s);
                if (seen.Top >= band.Top + band.Height / 2) return true;
            }
            return false;
        }

        // SETUP's two columns on the guide; gives back the page's height for them, in unscaled pixels.
        private int EvenSetup()
        {
            List<Control> left = new List<Control>(), right = new List<Control>();
            int split = Scaled(Column), far = Scaled(Far / 2);
            foreach (Control one in Controls)
            {
                if (one == titleBand || one == topRim || one == bottomRim || one.Left >= far || one.Top < Scaled(SettingsTop)) continue;
                (one.Left < split ? left : right).Add(one);
            }
            int lowest = Math.Max(EvenRows(left), EvenRows(right));
            return (int)Math.Ceiling(lowest / Unit()) + 18;
        }

#if CHECKS
        // The Brain page on a screen at 125%, as she shows it: its pixels from the screen, and every control over FALLBACK's
        // first row, in front of it or not, so a cover drawn later in a live session can be named.
        internal void BrainOnScreen(Screen where, string output)
        {
            LayoutScale(96, 125, false);
            WindowState = FormWindowState.Normal;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(where.WorkingArea.Left + 40, where.WorkingArea.Top + 40);
            Show();
            ShowSetupPage(true);
            Settle();
            List<string> rows = new List<string>();
            // Once soon after it opens, then after she has found her brain and the page has grown for it.
            foreach (int wait in new[] { 6, 30 })
            {
                DateTime until = DateTime.UtcNow.AddSeconds(wait);
                while (DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                Rectangle shown = RectangleToScreen(ClientRectangle);
                using (Bitmap shot = new Bitmap(shown.Width, shown.Height))
                {
                    using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(shown.Location, Point.Empty, shown.Size);
                    shot.Save(System.IO.Path.Combine(output, "brain-onscreen-" + wait + "s.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                rows.Add("after " + wait + " s: online fallback " + onlineFallback.Bounds + ", index " + Controls.GetChildIndex(onlineFallback));
                foreach (Control one in Controls)
                    if (one.Left < ClientSize.Width / 2 && one.Top >= onlineFallback.Top - 40 && one.Top <= onlineFallback.Top + 220)
                        rows.Add("  block: " + one.GetType().Name + " '" + one.Text + "' " + one.Bounds + (one.Visible ? "" : ", HIDDEN"));
                Rectangle row = Rectangle.FromLTRB(0, onlineFallback.Top - 4, ClientSize.Width, onlineFallback.Bottom + 4);
                foreach (Control one in Controls)
                    if (one != onlineFallback && one.Visible && one.Bounds.IntersectsWith(row))
                        rows.Add("  " + one.GetType().Name + " '" + one.Text + "' " + one.Bounds + ", index " + Controls.GetChildIndex(one) + ", back " + one.BackColor.Name + (Controls.GetChildIndex(one) < Controls.GetChildIndex(onlineFallback) ? ", IN FRONT" : ""));
            }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(output, "brain-cover.txt"), rows.ToArray());
        }
#endif
    }
#endif
}
