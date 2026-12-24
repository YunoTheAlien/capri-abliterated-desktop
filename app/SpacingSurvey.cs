using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DesktopNeon
{
    // A survey of her pages' and windows' spacing, to be looked over by eye: gaps, names off their column, overlaps, text cut
    // or spilling, keys crowding a fold mark, empty tails. Every finding written down and boxed on its picture; nothing fails.
    internal sealed partial class Companion
    {
        // Called with each picture the gallery takes: its name, what was pictured and where the picture is.
        internal static Action<string, Control, string> Inspect;

#if CHECKS
        private void SmokeSpacingSurvey(List<string> checks, string output)
        {
            string to = Path.Combine(output, "spacing");
            Directory.CreateDirectory(to);
            Mainframe.Spacing.Clear();
            Mainframe.SpacingUnopened.Clear();
            lock (Mainframe.SpacingControls) Mainframe.SpacingControls.Clear();
            Inspect = mainframe.SpacingLook;
            List<string> foldedWas = mainframe.UnfoldPanelsForSurvey();
            // Its pictures go under spacing\, so its uncut button states never land in the gallery's corner check.
            string pictures = Path.Combine(to, "gallery");
            try
            {
                try { Gallery(new List<string>(), to); } catch (Exception error) { Mainframe.Spacing.Add(new Mainframe.SpacingFinding { Where = "gallery", What = "stopped: " + error.Message }); }
                foreach (int percent in new[] { 100, 150 })
                {
                    mainframe.LayoutScale(96 * percent / 100, 100);
                    mainframe.SpacingWindows(pictures, "-" + percent);
                }
            }
            finally { Inspect = null; mainframe.LayoutScale(0, 0); mainframe.RefoldPanels(foldedWas); }
            try { MenuSpacing(pictures); } catch (Exception error) { Mainframe.SpacingUnopened.Add("her menus: " + error.Message); }
            int found = mainframe.SpacingWrite(to);
            checks.Add("PASS spacing survey: " + found + " findings over her pages and windows at 100 and 150%, in spacing\\survey.md and survey.png");
        }

        // Her right-click menu and every submenu, each opened in turn: an item whose words run past it, pictured and boxed.
        private void MenuSpacing(string to)
        {
            menu.Show(new Point(80, 80));
            try { MenuLevel("menu", menu, to, 0); }
            finally { menu.Close(); }
        }

        private void MenuLevel(string name, ToolStripDropDown drop, string to, int depth)
        {
            Application.DoEvents();
            string path = Path.Combine(to, name + ".png");
            using (Bitmap shot = new Bitmap(Math.Max(1, drop.Width), Math.Max(1, drop.Height)))
            {
                drop.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            List<string> listed = new List<string>();
            foreach (ToolStripItem item in drop.Items) if (item.Available && !(item is ToolStripSeparator) && !string.IsNullOrEmpty(item.Text)) listed.Add("MenuItem\t" + item.Text);
            lock (Mainframe.SpacingControls) Mainframe.SpacingControls[name] = listed;
            foreach (ToolStripItem item in drop.Items)
            {
                if (!item.Visible || item is ToolStripSeparator || string.IsNullOrEmpty(item.Text)) continue;
                Size need = TextRenderer.MeasureText(item.Text, item.Font);
                int room = item.ContentRectangle.Width - (drop is ToolStripDropDownMenu ? ((ToolStripDropDownMenu)drop).Padding.Horizontal : 0);
                ToolStripMenuItem menuItem = item as ToolStripMenuItem;
                int side = menuItem != null && menuItem.HasDropDownItems ? 16 : 0;
                if (need.Width + side > item.Width)
                    Mainframe.Spacing.Add(new Mainframe.SpacingFinding { Where = name, Panel = "menu", What = "\"" + item.Text + "\" runs past its row: needs " + (need.Width + side) + " px of " + item.Width, Px = need.Width + side - item.Width, Box = item.Bounds, Picture = path });
            }
            if (depth >= 4) return;
            foreach (ToolStripItem item in drop.Items)
            {
                ToolStripMenuItem sub = item as ToolStripMenuItem;
                if (sub == null || !sub.Visible || !sub.Enabled || !sub.HasDropDownItems) continue;
                try
                {
                    sub.Select();
                    sub.ShowDropDown();
                    MenuLevel(name + "~" + System.Text.RegularExpressions.Regex.Replace(sub.Text.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-'), sub.DropDown, to, depth + 1);
                    sub.HideDropDown();
                }
                catch (Exception error) { Mainframe.SpacingUnopened.Add(name + " > " + sub.Text + ": " + error.Message); }
            }
        }
#endif
    }

    internal sealed partial class Mainframe
    {
        internal sealed class SpacingFinding
        {
            internal string Where, Panel, What, Picture;
            internal int Px;
            internal Rectangle Box;
        }

        internal static readonly List<SpacingFinding> Spacing = new List<SpacingFinding>();

#if CHECKS
        // The windows the gallery doesn't picture, each opened, pictured, looked over and closed.
        internal void SpacingWindows(string to, string at)
        {
            Directory.CreateDirectory(to);
            KeyValuePair<string, Action>[] windows =
            {
                new KeyValuePair<string, Action>("growth", delegate { OpenGrowth(); }),
                new KeyValuePair<string, Action>("mix", delegate { OpenMix(); }),
                new KeyValuePair<string, Action>("extras", delegate { ShowExtras(); }),
                new KeyValuePair<string, Action>("colours", delegate { OpenColours(); }),
                new KeyValuePair<string, Action>("voice-settings", delegate { OpenLayers(); }),
                new KeyValuePair<string, Action>("md-editor", delegate { EditNotes(false); }),
                new KeyValuePair<string, Action>("make-a-mod", delegate { OpenModHelper(); }),
            };
            foreach (KeyValuePair<string, Action> window in windows)
            {
                HashSet<Form> had = new HashSet<Form>();
                foreach (Form one in Application.OpenForms) had.Add(one);
                Form opened = null;
                try
                {
                    window.Value();
                    for (int i = 0; i < 20; i++) Application.DoEvents();
                    foreach (Form one in Application.OpenForms) if (!had.Contains(one) && one.Visible && !(one is Overlay)) opened = one;
                    if (opened == null) { Spacing.Add(new SpacingFinding { Where = window.Key + at, What = "did not open a window of its own" }); continue; }
                    Companion.Snap(opened, Path.Combine(to, "x-" + window.Key + at + ".png"));
                }
                catch (Exception error) { Spacing.Add(new SpacingFinding { Where = window.Key + at, What = "could not be pictured: " + Traced(error) }); }
                finally { try { if (opened != null && !opened.IsDisposed) opened.Close(); } catch (Exception caughtOne) { Brain.Caught(caughtOne); } }
                // Work queued by the window just closed, a fault in it written down rather than ending the survey.
                try { for (int i = 0; i < 10; i++) Application.DoEvents(); }
                catch (Exception error) { Spacing.Add(new SpacingFinding { Where = window.Key + at, What = "a fault after closing: " + Traced(error) }); }
            }
        }

        // One picture looked over: every panel in it, its rows' gaps, names, columns, overlaps, text and tail.
        internal void SpacingLook(string name, Control root, string picture)
        {
            if (root == null || root.IsDisposed) return;
            Form form = root as Form ?? root.FindForm();
            float zoom = form == this ? Unit() : form != null ? ZoomOf(form) : ScaleOf(root);
            if (zoom <= 0) zoom = 1;
            List<string> held = new List<string>();
            Holdings(root, root, held);
            lock (SpacingControls) SpacingControls[name] = held;
            SpaceLook(name, root, root, picture, zoom);
            SpacingWalk(name, root, picture);
        }

        // What a picture's window opens, each state in turn, pictured and looked over: folds, ">" keys, keys that open a
        // window. Found by walking its controls; one level deep, and nothing that deletes, resets, installs or sends.
        private static int walking;
        // Every control each picture shows, by kind and name, so a run before a change and one after can be compared and a
        // control gone missing named.
        internal static readonly Dictionary<string, List<string>> SpacingControls = new Dictionary<string, List<string>>();

        private static void Holdings(Control root, Control under, List<string> held)
        {
            foreach (Control one in under.Controls)
            {
                if (!one.Visible) continue;
                if (!root.ClientRectangle.IntersectsWith(root.RectangleToClient(one.RectangleToScreen(one.ClientRectangle)))) continue;
                string named = !string.IsNullOrEmpty(one.Text) ? one.Text : one.AccessibleName;
                if (!string.IsNullOrEmpty(named)) held.Add(one.GetType().Name + "\t" + named.Replace("\t", " ").Replace("\r", " ").Replace("\n", " "));
                if (one.HasChildren) Holdings(root, one, held);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex Risky = new System.Text.RegularExpressions.Regex(
            @"\b(quit|delete|remove|forget|clear|reset|uninstall|restart|update|install|download|sign|log ?out|stop|kill|wipe|erase|send|buy|pay|upload|publish|close|hide|browse|pick|choose|import|export|folder|file|save|load|record|test|listen|call|connect|scan|change)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        internal static readonly List<string> SpacingUnopened = new List<string>();

        private static bool Opener(Control one)
        {
            string kind = one.GetType().Name, text = (one.Text ?? "").Trim();
            if (kind == "FoldHead" || kind == "OptionsKey") return true;
            return one is Button && (text.EndsWith("...", StringComparison.Ordinal) || text.EndsWith(">", StringComparison.Ordinal) || text.EndsWith("›", StringComparison.Ordinal)
                || Opens.IsMatch(text));
        }

        // Keys that open a window or a page of their own by their names.
        private static readonly System.Text.RegularExpressions.Regex Opens = new System.Text.RegularExpressions.Regex(
            @"\b(settings|times|controls|lines|provider|colours|colors|room|live|options|edit|more|personality|security|memory|growth|streaming|mix|extras|topics|moods|gifs|log|plug-ins|mods|tools)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Every Settings panel open for the survey, so every row is in its pictures; the folds as they were, given back.
        internal List<string> UnfoldPanelsForSurvey()
        {
            List<string> folded = new List<string>();
            HashSet<Panel> seen = new HashSet<Panel>();
            foreach (Panel panel in panelOf.Values)
                if (seen.Add(panel) && panel.Folded) { folded.Add(panel.Key); neonApp.SetFolded(panel.Key, false); }
            ApplyFolds();
            Restack();
            return folded;
        }

        internal void RefoldPanels(List<string> folded)
        {
            foreach (string key in folded) neonApp.SetFolded(key, true);
            ApplyFolds();
            Restack();
        }

        private static void Openers(Control under, List<Control> found)
        {
            foreach (Control one in under.Controls)
            {
                if (!one.Visible || !one.Enabled) continue;
                if (Opener(one)) found.Add(one);
                else if (one.HasChildren) Openers(one, found);
            }
        }

        private static void Press(Control one, string picture = null)
        {
            // A key that opens a window of her own and waits on it: pictured and looked over from inside its wait, then closed.
            // A dialog not hers (a folder picker) still up after six seconds is closed, and said.
            HashSet<IntPtr> had = new HashSet<IntPtr>(Windows());
            HashSet<Form> forms = new HashSet<Form>();
            foreach (Form open in Application.OpenForms) forms.Add(open);
            uint thread = SurveyWin.GetCurrentThreadId();
            string pressed = SpaceName(one);
            Clock.Ticker held = new Clock.Ticker("survey held dialog") { Interval = 1500 };
            held.Tick += delegate
            {
                foreach (Form open in Application.OpenForms)
                {
                    if (forms.Contains(open) || !open.Visible || !open.Modal) continue;
                    held.Stop();
                    if (picture != null) Companion.Snap(open, picture);
                    open.Close();
                    return;
                }
            };
            held.Start();
            try
            {
                using (Clock.OffTimer watch = new Clock.OffTimer("survey stray dialog", delegate
                {
                    foreach (IntPtr window in Windows(thread))
                        if (!had.Contains(window) && SurveyWin.IsWindowVisible(window) && Control.FromHandle(window) == null) { SurveyWin.PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero); lock (SpacingUnopened) SpacingUnopened.Add(pressed + ": opened a dialog not hers that held her; closed after 6 s"); }
                }, null, 6000, 2000))
                {
                    Button button = one as Button;
                    if (button != null) { button.PerformClick(); return; }
                    System.Reflection.MethodInfo click = typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    click.Invoke(one, new object[] { EventArgs.Empty });
                }
            }
            finally { held.Stop(); held.Dispose(); }
        }

        private static List<IntPtr> Windows(uint thread = 0)
        {
            List<IntPtr> found = new List<IntPtr>();
            SurveyWin.EnumThreadWindows(thread == 0 ? SurveyWin.GetCurrentThreadId() : thread, delegate(IntPtr window, IntPtr data) { found.Add(window); return true; }, IntPtr.Zero);
            return found;
        }

        private static class SurveyWin
        {
            internal delegate bool Each(IntPtr window, IntPtr data);
            [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool EnumThreadWindows(uint thread, Each each, IntPtr data);
            [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
            [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
            [System.Runtime.InteropServices.DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();
        }

        private void SpacingWalk(string name, Control root, string picture)
        {
            if (walking > 0 || Companion.Inspect == null || root == null || root.IsDisposed || string.IsNullOrEmpty(picture)) return;
            walking++;
            try
            {
                string folder = Path.GetDirectoryName(picture);
                List<Control> openers = new List<Control>();
                Openers(root, openers);
                int each = 0;
                foreach (Control one in openers)
                {
                    if (each >= 60) { SpacingUnopened.Add(name + ": " + (openers.Count - each) + " more past the first 60"); break; }
                    if (one.IsDisposed || !one.Visible) continue;
                    string label = SpaceName(one);
                    if (Risky.IsMatch(label + " " + (one.AccessibleName ?? ""))) continue;
                    each++;
                    string state = name + "~" + System.Text.RegularExpressions.Regex.Replace(label.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
                    HashSet<Form> had = new HashSet<Form>();
                    foreach (Form open in Application.OpenForms) had.Add(open);
                    try
                    {
                        Press(one, Path.Combine(folder, state + ".png"));
                        for (int i = 0; i < 15; i++) Application.DoEvents();
                        Form opened = null;
                        foreach (Form open in Application.OpenForms) if (!had.Contains(open) && open.Visible && !(open is Overlay)) opened = open;
                        string path = Path.Combine(folder, state + ".png");
                        if (opened != null)
                        {
                            Companion.Snap(opened, path);
                            try { opened.Close(); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                            for (int i = 0; i < 10; i++) Application.DoEvents();
                        }
                        else
                        {
                            Form form = root as Form ?? root.FindForm();
                            if (form == null) continue;
                            using (Bitmap shot = new Bitmap(Math.Max(1, form.Width), Math.Max(1, form.Height)))
                            {
                                form.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                                shot.Save(path, ImageFormat.Png);
                            }
                            SpacingLook(state, form, path);
                            // A fold goes back as it was, so the next state starts from the window as it opened.
                            if (one.GetType().Name == "FoldHead" && !one.IsDisposed) { Press(one); for (int i = 0; i < 5; i++) Application.DoEvents(); }
                        }
                    }
                    catch (Exception error) { SpacingUnopened.Add(state + ": " + error.Message); }
                }
            }
            finally { walking--; }
        }

        private void SpaceLook(string name, Control root, Control panel, string picture, float zoom)
        {
            List<Control> kids = new List<Control>();
            foreach (Control one in panel.Controls)
                if (one.Visible && one.Width > 0 && one.Height > 0 && root.ClientRectangle.IntersectsWith(root.RectangleToClient(one.RectangleToScreen(one.ClientRectangle)))) kids.Add(one);
            int row = (int)Math.Round(28 * zoom);
            string panelName = SpaceName(panel);
            Func<Control, Rectangle> at = delegate(Control one) { return root.RectangleToClient(one.RectangleToScreen(one.ClientRectangle)); };
            Action<Control, string, int> add = delegate(Control one, string what, int px)
            {
                Spacing.Add(new SpacingFinding { Where = name, Panel = panelName, What = what, Px = (int)Math.Round(px / zoom), Box = at(one), Picture = picture });
            };
            if (kids.Count >= 2)
            {
                // Rows: the controls in their order down the panel, a gap of a row or more between two of them.
                List<Control> down = new List<Control>(kids);
                down.Sort((a, b) => a.Top.CompareTo(b.Top));
                int bottom = down[0].Bottom;
                for (int i = 1; i < down.Count; i++)
                {
                    int gap = down[i].Top - bottom;
                    bool footer = panel is Form && ((down[i].Anchor & AnchorStyles.Bottom) != 0 || down[i].Top > panel.ClientSize.Height * 0.85);
                    if (gap >= row && !footer && down[i].Height < panel.Height / 2) add(down[i], "a blank gap of " + (int)Math.Round(gap / zoom) + " px above \"" + SpaceName(down[i]) + "\"", gap);
                    bottom = Math.Max(bottom, down[i].Bottom);
                }
                // Its tail: the panel running on a row and a half past its last control, when it is not the window itself.
                int tail = panel.ClientSize.Height - bottom;
                if (!(panel is Form) && panel.Parent != null && tail > row * 3 / 2 && kids.Count >= 3) add(panel, "empty tail of " + (int)Math.Round(tail / zoom) + " px under its last row", tail);
                // Titles: the labels down the left of the panel, each at the column most of them share.
                Dictionary<int, int> lefts = new Dictionary<int, int>();
                List<Control> heads = kids.FindAll(one => one is Label && one.Left < panel.Width * 0.4 && one.Text.Length > 0 && !IsRowName(one, zoom));
                foreach (Control one in heads) { int c; lefts.TryGetValue(one.Left, out c); lefts[one.Left] = c + 1; }
                int nameX = Most(lefts);
                if (nameX >= 0 && lefts[nameX] >= 3)
                    foreach (Control one in heads)
                    {
                        int off = Math.Abs(one.Left - nameX);
                        if (off >= Math.Max(2, (int)(2 * zoom)) && off <= 40 * zoom) add(one, "name \"" + SpaceName(one) + "\" at x " + (int)Math.Round(one.Left / zoom) + ", its column at " + (int)Math.Round(nameX / zoom), off);
                    }
                // Row names anywhere in the window, switches' and labels' alike, by where their words start: each against
                // the x most names near it start at, so a name set in a few px from the ones above and below is found.
                List<Control> rowNames = kids.FindAll(one => IsRowName(one, zoom));
                Dictionary<Control, int> inks = new Dictionary<Control, int>();
                foreach (Control one in rowNames) inks[one] = InkLeft(one);
                foreach (Control one in rowNames)
                {
                    Dictionary<int, int> near = new Dictionary<int, int>();
                    foreach (Control other in rowNames)
                        if (Math.Abs(inks[other] - inks[one]) <= 40 * zoom) { int c; near.TryGetValue(inks[other], out c); near[inks[other]] = c + 1; }
                    int column = -1, most = 0;
                    foreach (KeyValuePair<int, int> x in near) if (x.Value > most || x.Value == most && x.Key < column) { column = x.Key; most = x.Value; }
                    int off = Math.Abs(inks[one] - column);
                    if (most >= 2 && off >= Math.Max(2, (int)(2 * zoom)) && off <= 40 * zoom)
                        add(one, "name \"" + SpaceName(one) + "\" starts at x " + (int)Math.Round(inks[one] / zoom) + ", the names by it at " + (int)Math.Round(column / zoom), off);
                }
                // Columns: keys, switches and sliders down the right, each ending where most of them end.
                Dictionary<int, int> rights = new Dictionary<int, int>();
                List<Control> controls = kids.FindAll(one => (one is Key || one is Toggle || one is Slider) && one.Left > panel.Width * 0.4);
                foreach (Control one in controls) { int c; rights.TryGetValue(one.Right, out c); rights[one.Right] = c + 1; }
                int rightX = Most(rights);
                if (rightX >= 0 && rights[rightX] >= 3)
                    foreach (Control one in controls)
                    {
                        int off = Math.Abs(one.Right - rightX);
                        if (off >= Math.Max(2, (int)(2 * zoom)) && off <= 24 * zoom) add(one, "\"" + SpaceName(one) + "\" ends " + (int)Math.Round(off / zoom) + " px off its column", off);
                    }
                // Overlaps: two controls side by side that cross, neither holding the other.
                for (int i = 0; i < kids.Count; i++)
                    for (int j = i + 1; j < kids.Count; j++)
                    {
                        Rectangle a = kids[i].Bounds, b = kids[j].Bounds, cross = Rectangle.Intersect(a, b);
                        if (cross.Width < 3 || cross.Height < 3 || a.Contains(b) || b.Contains(a)) continue;
                        add(kids[j], "\"" + SpaceName(kids[i]) + "\" and \"" + SpaceName(kids[j]) + "\" overlap " + cross.Width + "x" + cross.Height, Math.Min(cross.Width, cross.Height));
                    }
                // A fold's heading: anything sitting on its fold mark, the last 26 px of it.
                foreach (Control head in kids)
                {
                    if (head.GetType().Name != "FoldHead") continue;
                    Rectangle mark = new Rectangle(head.Right - (int)(26 * zoom), head.Top, (int)(26 * zoom), head.Height);
                    foreach (Control one in kids)
                        if (one != head && one.Bounds.IntersectsWith(mark)) add(one, "\"" + SpaceName(one) + "\" on the fold mark of \"" + SpaceName(head) + "\"", Rectangle.Intersect(one.Bounds, mark).Width);
                }
            }
            // Text: a label whose words run past its box, cut without "..." or spilling under it.
            foreach (Control one in kids)
            {
                Label words = one as Label;
                if (words == null || words.AutoSize || words.Text.Length == 0 || words.AutoEllipsis) continue;
                Size line = TextRenderer.MeasureText(words.Text, words.Font);
                if (line.Height <= words.Height + 1 && line.Width > words.ClientSize.Width + 2 && words.Height < line.Height * 2)
                    add(words, "\"" + Short(words.Text) + "\" cut: needs " + (int)Math.Round(line.Width / zoom) + " px of " + (int)Math.Round(words.ClientSize.Width / zoom), line.Width - words.ClientSize.Width);
                else
                {
                    Size wrapped = TextRenderer.MeasureText(words.Text, words.Font, new Size(Math.Max(1, words.ClientSize.Width), 0), TextFormatFlags.WordBreak);
                    if (words.Height >= line.Height * 2 && wrapped.Height > words.ClientSize.Height + 2)
                        add(words, "\"" + Short(words.Text) + "\" spills under its box by " + (int)Math.Round((wrapped.Height - words.ClientSize.Height) / zoom) + " px", wrapped.Height - words.ClientSize.Height);
                }
            }
            foreach (Control one in kids) if (one.HasChildren && !(one is Key) && !(one is Toggle) && !(one is Slider)) SpaceLook(name, root, one, picture, zoom);
        }

        // An error with the first frames of its own code, so a fault met in passing can be found.
        private static string Traced(Exception error)
        {
            while (error.InnerException != null) error = error.InnerException;
            List<string> ours = new List<string>();
            foreach (string frame in (error.StackTrace ?? "").Split('\n'))
                if (frame.Contains("DesktopNeon") && ours.Count < 6) ours.Add(frame.Trim());
            return error.GetType().Name + " " + error.Message.Replace("\r", " ").Replace("\n", " ") + " | " + string.Join(" < ", ours.ToArray());
        }

        // A row's name: a switch, or words in her name colour at row size, set from the left.
        private static bool IsRowName(Control one, float zoom)
        {
            if (one.Text.Length == 0) return false;
            if (one is Toggle) return true;
            if (!(one is Note) && one.GetType() != typeof(Label)) return false;
            Label label = (Label)one;
            bool left = label.TextAlign == ContentAlignment.TopLeft || label.TextAlign == ContentAlignment.MiddleLeft || label.TextAlign == ContentAlignment.BottomLeft;
            return left && label.ForeColor.ToArgb() == Rose.ToArgb() && label.Font.SizeInPoints < 12 * zoom;
        }

        // Where a name's words start: a switch and a flush label draw from their left edge, any other label after GDI's
        // padding, a sixth of its font's height (MeasureText gives the same width with or without it, so it can't tell).
        private static int InkLeft(Control one)
        {
            Note note = one as Note;
            if (one is Toggle || note != null && note.Flush) return one.Left;
            return one.Left + (int)Math.Round(one.Font.Height / 6.0);
        }

        private static int Most(Dictionary<int, int> counts)
        {
            int best = -1, most = 0;
            foreach (KeyValuePair<int, int> one in counts) if (one.Value > most) { best = one.Key; most = one.Value; }
            return best;
        }

        private static string SpaceName(Control one)
        {
            string text = !string.IsNullOrEmpty(one.Text) ? one.Text : one.AccessibleName ?? one.GetType().Name;
            return Short(text.Replace("\r", " ").Replace("\n", " "));
        }

        private static string Short(string text) { return text.Length > 40 ? text.Substring(0, 37) + "..." : text; }

        // survey.md worst first, one line a finding, and survey.png: each picture with a finding, its boxes numbered.
        internal int SpacingWrite(string to)
        {
            List<SpacingFinding> all = new List<SpacingFinding>();
            Dictionary<string, SpacingFinding> once = new Dictionary<string, SpacingFinding>();
            foreach (SpacingFinding one in Spacing)
            {
                // The same finding at 100 and 150% is one line, both sizes named.
                string bare = System.Text.RegularExpressions.Regex.Replace(one.Where ?? "", @"-(100|150)(?=~|$)", "");
                string size = System.Text.RegularExpressions.Regex.IsMatch(one.Where ?? "", @"-150(~|$)") ? "150%" : "100%";
                // A finding a window's opened state shares with the window itself is the window's.
                string key = System.Text.RegularExpressions.Regex.Replace(bare, "~.*$", "") + "|" + one.Panel + "|" + one.What;
                SpacingFinding had;
                if (once.TryGetValue(key, out had)) { if (had.Where.IndexOf(size, StringComparison.Ordinal) < 0) had.Where += ", " + size; continue; }
                SpacingFinding kept = new SpacingFinding { Where = bare + " at " + size, Panel = one.Panel, What = one.What, Px = one.Px, Box = one.Box, Picture = one.Picture };
                once[key] = kept;
                all.Add(kept);
            }
            all.Sort((a, b) => b.Px.CompareTo(a.Px));
            StringBuilder made = new StringBuilder();
            made.AppendLine("# Spacing survey");
            made.AppendLine();
            made.AppendLine("Her pages and windows at 100 and 150%, worst first: picture, panel, what, px at 100%. The number is its box in survey.png.");
            made.AppendLine();
            for (int i = 0; i < all.Count; i++)
                made.AppendLine((i + 1) + ". " + all[i].Where + " | " + (all[i].Panel ?? "-") + " | " + all[i].What + " | " + all[i].Px + " px");
            if (SpacingUnopened.Count > 0)
            {
                made.AppendLine();
                made.AppendLine("## Not opened");
                made.AppendLine();
                foreach (string one in SpacingUnopened) made.AppendLine("- " + one);
            }
            File.WriteAllText(Path.Combine(to, "survey.md"), made.ToString(), new UTF8Encoding(false));
            // controls.tsv: one row a control, its picture first; counts.tsv: how many each picture shows.
            StringBuilder held = new StringBuilder(), counts = new StringBuilder();
            lock (SpacingControls)
            {
                List<string> names = new List<string>(SpacingControls.Keys);
                names.Sort(StringComparer.Ordinal);
                foreach (string name in names)
                {
                    counts.Append(name).Append('\t').Append(SpacingControls[name].Count).AppendLine();
                    foreach (string one in SpacingControls[name]) held.Append(name).Append('\t').Append(one).AppendLine();
                }
            }
            File.WriteAllText(Path.Combine(to, "controls.tsv"), held.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(to, "counts.tsv"), counts.ToString(), new UTF8Encoding(false));
            // The pictures, each with its boxes, stacked at most 900 wide.
            Dictionary<string, List<int>> byPicture = new Dictionary<string, List<int>>();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.IsNullOrEmpty(all[i].Picture) || !File.Exists(all[i].Picture)) continue;
                List<int> list;
                if (!byPicture.TryGetValue(all[i].Picture, out list)) byPicture[all[i].Picture] = list = new List<int>();
                list.Add(i);
            }
            List<Bitmap> drawn = new List<Bitmap>();
            try
            {
                foreach (KeyValuePair<string, List<int>> one in byPicture)
                {
                    Bitmap shot;
                    using (Bitmap read = new Bitmap(one.Key)) shot = new Bitmap(read);
                    using (Graphics pen = Graphics.FromImage(shot))
                    using (Pen edge = new Pen(Color.Magenta, 2))
                    using (Font font = new Font("Segoe UI", 9f, FontStyle.Bold))
                    {
                        pen.DrawString(Path.GetFileNameWithoutExtension(one.Key), font, Brushes.Yellow, 4, 4);
                        foreach (int i in one.Value)
                        {
                            Rectangle box = all[i].Box;
                            pen.DrawRectangle(edge, box);
                            pen.FillRectangle(Brushes.Magenta, box.Left, Math.Max(0, box.Top - 14), 26, 14);
                            pen.DrawString((i + 1).ToString(), font, Brushes.White, box.Left + 1, Math.Max(0, box.Top - 15));
                        }
                    }
                    drawn.Add(shot);
                }
                int wide = 900, tall = 0;
                foreach (Bitmap one in drawn) tall += (int)(one.Height * Math.Min(1.0, (double)wide / one.Width)) + 8;
                if (tall > 0)
                    using (Bitmap sheet = new Bitmap(wide, Math.Min(tall, 30000)))
                    using (Graphics pen = Graphics.FromImage(sheet))
                    {
                        pen.Clear(Color.Black);
                        int y = 0;
                        foreach (Bitmap one in drawn)
                        {
                            double scale = Math.Min(1.0, (double)wide / one.Width);
                            int h = (int)(one.Height * scale);
                            if (y + h > sheet.Height) break;
                            pen.DrawImage(one, new Rectangle(0, y, (int)(one.Width * scale), h));
                            y += h + 8;
                        }
                        sheet.Save(Path.Combine(to, "survey.png"), ImageFormat.Png);
                    }
            }
            finally { foreach (Bitmap one in drawn) one.Dispose(); }
            return all.Count;
        }
#endif
    }
}
