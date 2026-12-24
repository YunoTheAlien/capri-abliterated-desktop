using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        internal const int FrameSlot = 7;
        private static readonly int[] FrameSpares = { 0x4D, 0x4F, 0x49, 0x4C, 0x4B };

        internal string FrameKeyName { get { return KeyName(preferences.FrameMods, preferences.FrameVk); } }


        internal int FrameKeyMods { get { return preferences.FrameMods; } }

        internal int FrameKeyVk { get { return preferences.FrameVk; } }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);

        private static bool FrameClashes(Preferences value, int mods, int vk)
        {
            int[] bound = { value.TalkMods, value.TalkVk, value.MuteMods, value.MuteVk, value.TypeMods, value.TypeVk, value.HideMods, value.HideVk, value.QuietMods, value.QuietVk, value.GameMods, value.GameVk, value.PushMods, value.PushVk };
            for (int i = 0; i < bound.Length; i += 2)
                if (bound[i + 1] != 0 && bound[i] == mods && bound[i + 1] == vk) return true;
            return false;
        }

        internal static void UnclashFrame(Preferences value)
        {
            if (!Bindable(value.FrameMods, value.FrameVk)) { value.FrameMods = 3; value.FrameVk = 0x4D; }
            if (!FrameClashes(value, value.FrameMods, value.FrameVk)) return;
            foreach (int vk in FrameSpares)
                if (!FrameClashes(value, 3, vk)) { value.FrameMods = 3; value.FrameVk = vk; return; }
        }

        private string SetFrameKey(int mods, int vk)
        {
            if (!Bindable(mods, vk)) return "Press a key, alone or with Ctrl, Alt, Shift or Win.";
            string name = KeyName(mods, vk);
            int[] bound = { preferences.TalkMods, preferences.TalkVk, preferences.MuteMods, preferences.MuteVk, preferences.TypeMods, preferences.TypeVk, preferences.HideMods, preferences.HideVk, preferences.QuietMods, preferences.QuietVk, preferences.GameMods, preferences.GameVk };
            for (int i = 0; i < KeyJobs.Length; i++)
                if (mods == bound[i * 2] && vk == bound[i * 2 + 1]) return name + " is already her " + KeyJobs[i] + " key.";
            if (preferences.PushVk != 0 && mods == preferences.PushMods && vk == preferences.PushVk) return name + " is already her push-to-talk key.";
            if (!testing && IsHandleCreated)
            {
                if (frameKey) Native.UnregisterHotKey(Handle, FrameKeyId);
                bool held = ByMouse(vk) || Native.RegisterHotKey(Handle, FrameKeyId, mods | 0x4000, vk);
                frameKey = held || ByMouse(preferences.FrameVk) || Native.RegisterHotKey(Handle, FrameKeyId, preferences.FrameMods | 0x4000, preferences.FrameVk);
                if (!held) return name + " is taken by another app. Try another.";
            }
            preferences.FrameMods = mods;
            preferences.FrameVk = vk;
            SavePreferences();
            WatchMouse();
            mainframe.FrameKey(FrameKeyName, testing || frameKey);
            return null;
        }

        private bool MainframeAhead()
        {
            if (!mainframe.Visible || mainframe.WindowState == FormWindowState.Minimized) return false;
            Form front = Control.FromHandle(Native.GetForegroundWindow()) as Form;
            while (front != null && front != mainframe) front = front.Owner;
            return front != null;
        }

        internal void ToggleMainframe()
        {
            if (mainframe.Picking || (mainframe.IsHandleCreated && !IsWindowEnabled(mainframe.Handle))) return;
            if (MainframeAhead()) mainframe.Close();
            else mainframe.Restore();
        }

        // Her Mainframe on a screen shorter than this one: the fit's arithmetic keeps every offered size inside the
        // screen. Then Settings at each size from 100 to 200%, nothing overlapping or outside, naming the sizes the
        // screen granted.
#if CHECKS
        private void SmokeMainframeSizes(List<string> checks)
        {
            int was = MainframeSize;
            bool settingsWas = mainframe.SettingsShown;
            List<string> wrong = new List<string>(), granted = new List<string>();
            try
            {
                mainframe.ShowSettings(true);
                foreach (int size in new[] { 100, 125, 150, 175, 200 })
                {
                    mainframe.SizeMainframe(size);
                    mainframe.ShowSettings(true);
                    int got = (int)Math.Round(mainframe.Zoom * 100);
                    granted.Add(size + (got == size ? "" : " as " + got));
                    string bad = mainframe.Overlap() ?? mainframe.Outside() ?? mainframe.TextFits();
                    if (bad != null) wrong.Add(size + "%: " + bad);
                }
            }
            finally
            {
                mainframe.SizeMainframe(was);
                mainframe.ShowSettings(settingsWas);
            }
            if (wrong.Count > 0) throw new Exception("Her Settings page does not hold together at every size: " + string.Join(" | ", wrong.ToArray()));
            checks.Add("PASS her Settings page holds together at every size she offers: nothing overlapping, nothing outside her window and no text that does not fit, at " + string.Join(", ", granted.ToArray())
                + " per cent. A size the screen cannot give is capped by the fit, which is why what was granted is named rather than what was asked for");
        }
#endif

#if CHECKS
        private void SmokeMainframeFits(List<string> checks)
        {
            int needs = mainframe.NeedsTall;
            if (needs <= 0) { checks.Add("LIMIT Mainframe fit: her panel has no height yet, so there is nothing to measure"); return; }
            List<string> wrong = new List<string>();
            // 984 and 728: a 1280 x 1024 and a 1366 x 768 screen less a 40 px taskbar.
            int[] rooms = { 2160, 1440, 1080, 984, 900, 768, 728, 600 };
            int[] sizes = { 100, 125, 150, 175, 200 };
            foreach (int room in rooms)
                foreach (int size in sizes)
                {
                    float want = size / 100f;
                    float got = mainframe.FitsIn(room, want);
                    if (got > want + 0.001f) wrong.Add(size + "% on " + room + " grew to " + got.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    // The floor is 0.6: under it she stops being readable at all, so a very short screen gets a
                    // Mainframe that does not quite fit rather than one nobody can use.
                    if (got < 0.6f - 0.001f) wrong.Add(size + "% on " + room + " went under the floor at " + got.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    float tall = needs * got;
                    if (got > 0.6f + 0.001f && tall > room + 1) wrong.Add(size + "% on " + room + " needs " + (int)tall + " px of " + room);
                }
            if (wrong.Count > 0) throw new Exception("Her Mainframe did not fit a screen: " + string.Join("; ", wrong.ToArray()));
            // And the thing the report was actually about, written down as a number: on a short screen a bigger
            // size cannot give bigger text, because the whole window scales together and the fit caps it.
            float small = mainframe.FitsIn(600, 2f), large = mainframe.FitsIn(2160, 2f);
            checks.Add("PASS her Mainframe fits every screen it is given: 100 to 200 per cent across 2160, 1440, 1080, 984, 900, 768, 728 and 600 px, never taller than the screen and never under the 0.6 floor. Her panel needs "
                + needs + " px at 100 per cent, so 200 per cent on a 600 px screen comes back as "
                + small.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " against "
                + large.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " on 2160: a small screen caps the size, which is why bigger text there wants text scaling of its own rather than a bigger window");
        }
#endif

        // Her main page on a short screen as it comes out: Auto, 100 and 200 on 1280 x 1024 and 1366 x 768 areas, no
        // taller than the area and kept inside it. Pictured as mainframe-fit-<width>x<height>-<size>.png.
#if CHECKS
        private void SmokeMainframeShortScreens(List<string> checks, string output)
        {
            int sizeWas = MainframeSize, roomWas = Mainframe.RoomForChecks;
            bool shownWas = mainframe.Visible, settingsWas = mainframe.SettingsShown;
            FormWindowState stateWas = mainframe.WindowState;
            List<string> wrong = new List<string>(), got = new List<string>();
            try
            {
                mainframe.WindowState = FormWindowState.Normal;
                mainframe.Show();
                mainframe.ShowSettings(false);
                foreach (Size screen in new[] { new Size(1280, 1024), new Size(1366, 768) })
                {
                    Rectangle area = new Rectangle(0, 0, screen.Width, screen.Height - 40);
                    Mainframe.RoomForChecks = area.Height;
                    foreach (int size in new[] { 0, 100, 200 })
                    {
                        mainframe.SizeMainframe(size);
                        // Auto picked already changes nothing, so the room given is fitted to on purpose.
                        mainframe.Refit();
                        Application.DoEvents();
                        string named = (size == 0 ? "Auto" : size + "%") + " on " + screen.Width + "x" + screen.Height;
                        KeyValuePair<int, string> gap = mainframe.MainGap();
                        got.Add(named + " " + mainframe.Height + " px, " + gap.Key + " px under " + gap.Value);
                        if (mainframe.Height > area.Height) wrong.Add(named + ": " + mainframe.Height + " px tall in " + area.Height);
                        Point kept = Mainframe.KeptIn(new Rectangle(new Point(area.Left + 400, area.Top + 68), mainframe.Size), area);
                        Rectangle placed = new Rectangle(kept, mainframe.Size);
                        if (!area.Contains(placed)) wrong.Add(named + ": kept at " + placed + ", outside " + area);
                        using (Bitmap frame = new Bitmap(area.Width, area.Height))
                        {
                            using (Graphics drawing = Graphics.FromImage(frame)) drawing.Clear(Color.FromArgb(52, 56, 66));
                            using (Bitmap window = new Bitmap(mainframe.Width, mainframe.Height))
                            {
                                mainframe.DrawToBitmap(window, new Rectangle(Point.Empty, window.Size));
                                using (Graphics drawing = Graphics.FromImage(frame)) drawing.DrawImageUnscaled(window, placed.Left - area.Left, placed.Top - area.Top);
                            }
                            frame.Save(System.IO.Path.Combine(output, "mainframe-fit-" + screen.Width + "x" + screen.Height + "-" + (size == 0 ? "auto" : size.ToString()) + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
            }
            finally
            {
                Mainframe.RoomForChecks = roomWas;
                mainframe.SizeMainframe(sizeWas);
                mainframe.ShowSettings(settingsWas);
                mainframe.WindowState = stateWas;
                if (!shownWas) mainframe.Hide();
            }
            if (wrong.Count > 0) throw new Exception("Her Mainframe hung off a short screen: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS her main page on a short screen: " + string.Join(", ", got.ToArray()) + ", each no taller than the working area and kept inside it from 68 px down (mainframe-fit-*.png)");
        }
#endif

#if CHECKS
        // Every key on her Mainframe's pages, written out by name: the list a moved page is held to.
        private void SmokeMainframeKeyList(List<string> checks, string output)
        {
            List<string> names = mainframe.KeyNames();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(output, "mainframe-keys.txt"), names.ToArray());
            if (names.Count < 40) throw new Exception("Her Mainframe's keys weren't found: " + names.Count);
            checks.Add("PASS her Mainframe's keys listed by name, " + names.Count + " of them, in mainframe-keys.txt");
        }
#endif

#if CHECKS
        // SETUP, its own page behind the Setup key: pictures at 100 and 150%, the keys moved and merged with none lost,
        // and Refresh providers pulsing until pressed, then again a week later.
        private void SmokeSetupPage(List<string> checks, string output)
        {
            FormWindowState stateWas = mainframe.WindowState;
            bool shownWas = mainframe.Visible;
            long refreshedWas = preferences.ProvidersRefreshedAt;
            TimeSpan offsetWas = SimTime.Offset;
            try
            {
                mainframe.WindowState = FormWindowState.Normal;
                mainframe.Show();
                Func<string, string> shot = delegate(string name)
                {
                    Application.DoEvents();
                    using (Bitmap window = new Bitmap(mainframe.Width, mainframe.Height))
                    {
                        mainframe.DrawToBitmap(window, new Rectangle(Point.Empty, window.Size));
                        window.Save(System.IO.Path.Combine(output, name), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    return mainframe.Overlap();
                };
                List<string> wrong = new List<string>();
                foreach (int percent in new[] { 100, 150 })
                {
                    mainframe.LayoutScale(96, percent, false);
                    mainframe.ShowSetupPage(true);
                    string setupOverlap = shot("setup-" + percent + ".png");
                    if (setupOverlap != null) wrong.Add("SETUP at " + percent + "%: " + setupOverlap);
                    mainframe.ShowSetupPage(false);
                    string mainOverlap = shot("main-" + percent + ".png");
                    if (mainOverlap != null) wrong.Add("main page at " + percent + "%: " + mainOverlap);
                }
                mainframe.LayoutScale(0, 0);
                mainframe.ShowSettings(true);
                string settingsTitle = mainframe.TitleKeys;
                mainframe.ShowSettings(false);
                string mainTitle = mainframe.TitleKeys;
                mainframe.ShowSetupPage(true);
                string setupTitle = mainframe.TitleKeys;
                if (mainTitle != "Settings Mods" || setupTitle != "Back Settings Brain Mods" || settingsTitle != "Back Settings Brain Mods")
                    wrong.Add("title bars " + mainTitle + " / " + setupTitle + " / " + settingsTitle);
                mainframe.ShowSetupPage(false);
                List<string> names = mainframe.KeyNames();
                System.IO.File.WriteAllLines(System.IO.Path.Combine(output, "mainframe-keys-after.txt"), names.ToArray());
                foreach (string kept in new[] { "Brain: her brain, its fallback, the conversation brain and her voice", "Fallback brain", "Local priority: Primary. This PC first, the cloud if it fails", "Brain model", "Conversation brain", "Microphone", "Quit DesktopNeon" })
                    if (!names.Contains(kept)) wrong.Add("no key " + kept);
                if (!names.Exists(one => one.StartsWith("Refresh providers", StringComparison.Ordinal))) wrong.Add("no Refresh providers");
                // The pulse: on while unpressed, off once pressed, on again a week later.
                preferences.ProvidersRefreshedAt = 0;
                mainframe.ShowSetupPage(false);
                mainframe.ShowSetupPage(true);
                bool pulsing = mainframe.Pulsing;
                ProvidersRefreshed();
                for (int i = 0; i < 20 && mainframe.Pulsing; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                bool stopped = !mainframe.Pulsing && !RefreshDue;
                SimTime.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
                bool due = RefreshDue;
                if (!pulsing || !stopped || !due) wrong.Add("the pulse: on " + pulsing + ", stopped when pressed " + stopped + ", due a week on " + due);
                mainframe.ShowSetupPage(false);
                if (wrong.Count > 0) throw new Exception("SETUP went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS SETUP is a page of its own behind Settings' Brain key (Back and Brain on it return to Settings; the front page's bar is Settings and Mods alone), BRAIN and FALLBACK left, the conversation brain and VOICE right, Refresh providers on top pulsing until pressed and again a week later; the main page keeps the MAIN band; nothing overlaps at 100 or 150% (setup-*.png, main-*.png); " + names.Count + " keys after (mainframe-keys-after.txt)");
            }
            finally
            {
                preferences.ProvidersRefreshedAt = refreshedWas;
                SimTime.Reset();
                SimTime.Advance(offsetWas);
                mainframe.LayoutScale(0, 0);
                mainframe.ShowSetupPage(false);
                mainframe.WindowState = stateWas;
                if (!shownWas) mainframe.Hide();
            }
        }

        private void SmokeMainframeKey(List<string> checks)
        {
            FormWindowState stateWas = mainframe.WindowState;
            bool shownWas = mainframe.Visible, pagedWas = mainframe.SettingsShown, moddedWas = mainframe.ModsShown;
            int modsWas = preferences.FrameMods, vkWas = preferences.FrameVk;
            try
            {
                SetHotkey(FrameSlot, 3, 0x4D);
                string button = mainframe.FrameKeyShown;
                mainframe.Restore();
                mainframe.WindowState = FormWindowState.Minimized;
                Message press = Message.Create(Handle, 0x0312, new IntPtr(FrameKeyId), IntPtr.Zero);
                WndProc(ref press);
                bool opened = mainframe.Visible && mainframe.WindowState == FormWindowState.Normal;
                bool ahead = MainframeAhead();
                WndProc(ref press);
                bool closed = (mainframe.WindowState == FormWindowState.Minimized) == ahead;
                mainframe.Restore();
                mainframe.ShowSettings(true);
                mainframe.PickKeys(FrameSlot);
                WndProc(ref press);
                bool kept = mainframe.Picking && mainframe.WindowState == FormWindowState.Normal;
                mainframe.TakeKeys(Keys.Control | Keys.Alt | Keys.O);
                mainframe.ConfirmKeys();
                string saved = mainframe.KeysNoteText, moved = mainframe.FrameKeyShown;
                mainframe.ShowSettings(false);
                string back = SetHotkey(FrameSlot, 3, 0x4D);
                string clash = SetHotkey(FrameSlot, 3, 0x56);
                string taken = SetHotkey(5, 3, 0x4D);
                string pushTaken = SetHotkey(PushSlot, 3, 0x4D);
                Preferences onGame = new Preferences { GameMods = 3, GameVk = 0x4D };
                CheckKeys(onGame);
                Preferences older = (Preferences)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).ReadObject(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"Size\":240}")));
                Preferences fresh = new Preferences();
                if (button != "Mainframe: Ctrl + Alt + M" || !opened || !closed || !kept || saved != "Saved. Ctrl + Alt + O opens her Mainframe." || moved != "Mainframe: Ctrl + Alt + O" || back != null
                    || clash != "Ctrl + Alt + V is already her talk key." || taken != "Ctrl + Alt + M is already her Mainframe key." || pushTaken != "Ctrl + Alt + M is already her Mainframe key."
                    || onGame.GameVk != 0x4D || onGame.FrameMods != 3 || onGame.FrameVk != 0x4F || older.FrameMods != 3 || older.FrameVk != 0x4D || fresh.FrameMods != 3 || fresh.FrameVk != 0x4D || FrameKeyName != "Ctrl + Alt + M")
                    throw new Exception("Her Mainframe key went wrong: " + button + " / opened " + opened + ", closed " + closed + " with it in front " + ahead + ", kept while picking " + kept + " / " + saved + " / " + moved + " / back " + back + " / " + clash + " / " + taken + " / " + pushTaken + " / spare " + KeyName(onGame.FrameMods, onGame.FrameVk) + " / older " + KeyName(older.FrameMods, older.FrameVk));
                checks.Add("PASS Mainframe key: Ctrl + Alt + M opens her Mainframe from minimised and closes it again when it's in front, it shows in KEYS and changes there like her other keys, it stays put while a key is being picked, a key she already uses is refused both ways, and on settings where another key has Ctrl + Alt + M it moves to a free spare");
            }
            finally
            {
                mainframe.CancelKeys();
                mainframe.ForgetKeysNote();
                mainframe.ShowSettings(pagedWas);
                if (moddedWas) mainframe.ShowMods(true);
                if (preferences.FrameMods != modsWas || preferences.FrameVk != vkWas) SetHotkey(FrameSlot, modsWas, vkWas);
                if (!shownWas) mainframe.Hide();
                else mainframe.WindowState = stateWas;
            }
        }
#endif
    }

    internal sealed partial class Mainframe
    {
#if CHECKS
        // No label or key on her main page or Settings has text taller than itself, at 100 and 150%: a row cut off at its
        // foot reads as a broken window.
        internal void SmokeTextFits(List<string> checks)
        {
            List<string> found = new List<string>();
            bool settingsWas = paged;
            int checkedCount = 0;
            try
            {
                foreach (int percent in new[] { 100, 150 })
                {
                    LayoutScale(96 * percent / 100, 100);
                    foreach (bool settings in new[] { false, true })
                    {
                        ShowSettings(settings);
                        Action<Control> walk = null;
                        walk = delegate(Control parent)
                        {
                            foreach (Control one in parent.Controls)
                            {
                                if (one.Visible && (one is Label || one is Key) && !string.IsNullOrEmpty(one.Text) && one.Text.IndexOf('\n') < 0)
                                {
                                    Label label = one as Label;
                                    if (label == null || !label.AutoSize)
                                    {
                                        int tall = TextRenderer.MeasureText(one.Text, one.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
                                        checkedCount++;
                                        if (tall > one.ClientSize.Height + 1 && found.Count < 12)
                                            found.Add((settings ? "Settings" : "main") + " " + percent + "%: " + one.GetType().Name + " \"" + one.Text + "\" " + tall + " px in " + one.ClientSize.Height);
                                    }
                                }
                                walk(one);
                            }
                        };
                        walk(this);
                    }
                }
            }
            finally { LayoutScale(0, 0); ShowSettings(settingsWas); }
            if (found.Count > 0) throw new Exception("Text taller than its label or key: " + string.Join("; ", found.ToArray()));
            checks.Add("PASS no label or key on her main page or Settings has text taller than itself at 100 and 150% (" + checkedCount + " looked at)");
        }

        // Local servers was moved off her BRAIN panel; it is reached through SETUP's Provider key, so no row or key of the
        // Mainframe carries its name.
        internal void SmokeLocalServersPlace(List<string> checks)
        {
            List<string> found = new List<string>();
            Action<Control> walk = null;
            walk = delegate(Control parent)
            {
                foreach (Control one in parent.Controls)
                {
                    if ((one.Text ?? "").StartsWith("Local server", StringComparison.OrdinalIgnoreCase) || (one.AccessibleName ?? "").StartsWith("Local server", StringComparison.OrdinalIgnoreCase))
                        found.Add(one.GetType().Name + " \"" + one.Text + "\"");
                    walk(one);
                }
            };
            walk(this);
            if (found.Count > 0) throw new Exception("Local servers is back on the Mainframe: " + string.Join(", ", found.ToArray()));
            checks.Add("PASS Local servers isn't a row or key anywhere on the Mainframe: SETUP's Provider key reaches it");
        }
#endif

#if CHECKS
        // Every key on every page of hers, by its name, for the check that none goes missing when a page is moved.
        internal List<string> KeyNames()
        {
            List<string> names = new List<string>();
            Stack<Control> left = new Stack<Control>();
            left.Push(this);
            while (left.Count > 0)
            {
                Control at = left.Pop();
                foreach (Control inner in at.Controls) left.Push(inner);
                Key key = at as Key;
                if (key == null) continue;
                string name = (string.IsNullOrEmpty(key.AccessibleName) ? key.Text : key.AccessibleName ?? "").Trim();
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }
#endif

        private sealed class Stop
        {
            internal Control Control;
            internal Head Head;
            internal int Section, Row;
            internal float Middle;
        }

        private static void FocusMark(Graphics graphics, RectangleF around, float s, float topRight, float bottomRight, float bottomLeft)
        {
            using (GraphicsPath path = FocusPath(around, s, topRight, bottomRight, bottomLeft)) FocusMark(graphics, path, s);
        }

        private static GraphicsPath FocusPath(RectangleF around, float s, float topRight, float bottomRight, float bottomLeft)
        {
            float wide = 2 * Math.Max(1f, s);
            RectangleF box = new RectangleF(around.Left + wide / 2, around.Top + wide / 2, around.Width - wide, around.Height - wide);
            float trim = Math.Max(1f, s) * (1 - (float)Math.Sqrt(0.5));
            return Cut(box, 0, topRight > 0 ? topRight - trim : 0, bottomRight > 0 ? bottomRight - trim : 0, bottomLeft > 0 ? bottomLeft - trim : 0);
        }

        private static void FocusMark(Graphics graphics, GraphicsPath path, float s)
        {
            using (Pen pen = new Pen(White, 2 * Math.Max(1f, s))) graphics.DrawPath(pen, path);
        }

        private static bool Steerable(Control control) { return control is Key || control is Toggle || control is Slider || control is Rung || control is Entry; }

        private int ColumnOf(Control control) { return (paged || setuped) && control.Left >= Scaled(Column) ? 1 : 0; }

        private List<Stop> Stops()
        {
            float s = Unit();
            List<Head> heads = new List<Head>();
            List<Stop> stops = new List<Stop>();
            foreach (Control control in Controls)
            {
                if (!control.Visible || control.Left >= Far) continue;
                Head head = control as Head;
                // A divider alone (RuleOnly) is no section: what sits under it stays with the section above.
                if (head != null) { if (head.Span > 0 && !head.RuleOnly) heads.Add(head); continue; }
                if (control.Enabled && Steerable(control)) stops.Add(new Stop { Control = control, Middle = control.Top + control.Height / 2f });
            }
            heads.Sort(delegate(Head one, Head other) { return ColumnOf(one) != ColumnOf(other) ? ColumnOf(one).CompareTo(ColumnOf(other)) : one.Top.CompareTo(other.Top); });
            foreach (Stop stop in stops)
            {
                stop.Section = -1;
                // Her title bar stays put while the page scrolls under it, so a heading scrolled above it never takes its keys.
                if (titleRow.Contains(stop.Control)) continue;
                for (int i = 0; i < heads.Count; i++)
                    if (ColumnOf(heads[i]) == ColumnOf(stop.Control) && heads[i].Band(s).Top <= stop.Middle) { stop.Section = i; stop.Head = heads[i]; }
            }
            stops.Sort(delegate(Stop one, Stop other) { return one.Section != other.Section ? one.Section.CompareTo(other.Section) : one.Middle != other.Middle ? one.Middle.CompareTo(other.Middle) : one.Control.Left.CompareTo(other.Control.Left); });
            int row = 0;
            float anchor = 0;
            for (int i = 0; i < stops.Count; i++)
            {
                if (i == 0 || stops[i].Section != stops[i - 1].Section || stops[i].Middle - anchor > 10 * s) { row++; anchor = stops[i].Middle; }
                stops[i].Row = row;
            }
            stops.Sort(delegate(Stop one, Stop other) { return one.Row != other.Row ? one.Row.CompareTo(other.Row) : one.Control.Left.CompareTo(other.Control.Left); });
            return stops;
        }

        private Control Held()
        {
            Control held = ActiveControl;
            while (held != null && held.Parent != this) held = held.Parent;
            return held;
        }

        private static int At(List<Stop> stops, Control control)
        {
            for (int i = 0; i < stops.Count; i++) if (stops[i].Control == control) return i;
            return -1;
        }

        private void ShowCues() { if (IsHandleCreated) Native.SendMessage(Handle, 0x0127, new IntPtr(2 | (1 << 16)), IntPtr.Zero); }

        private void Hold(Control control)
        {
            ShowCues();
            Entry entry = control as Entry;
            Rung rung = control as Rung;
            if (rung != null) rung.Arriving = true;
            try { if (entry != null) entry.Box.Select(); else control.Select(); }
            finally { if (rung != null) rung.Arriving = false; }
            control.Invalidate();
        }

        private void Land()
        {
            List<Stop> stops = Stops();
            foreach (Stop stop in stops) if (stop.Section >= 0) { Hold(stop.Control); return; }
            if (stops.Count > 0) Hold(stops[0].Control);
        }

        private void Step(int by)
        {
            List<Stop> stops = Stops();
            if (stops.Count == 0) return;
            int at = At(stops, Held());
            if (at < 0 && by > 0) { Land(); return; }
            Hold(stops[(at < 0 ? stops.Count - 1 : at + by + stops.Count) % stops.Count].Control);
        }

        private void Jump(int by)
        {
            List<Stop> stops = Stops();
            List<int> firsts = new List<int>();
            for (int i = 0; i < stops.Count; i++)
                if (stops[i].Section >= 0 && (i == 0 || stops[i].Section != stops[i - 1].Section)) firsts.Add(i);
            if (firsts.Count == 0) { Step(by); return; }
            int at = At(stops, Held());
            int now = -1;
            if (at >= 0 && stops[at].Section >= 0)
                for (int i = 0; i < firsts.Count; i++) if (stops[firsts[i]].Section == stops[at].Section) now = i;
            int next = now < 0 ? (by > 0 ? 0 : firsts.Count - 1) : (now + by + firsts.Count) % firsts.Count;
            Hold(stops[firsts[next]].Control);
        }

        private void Along(int by)
        {
            List<Stop> stops = Stops();
            int at = At(stops, Held());
            int next = at + by;
            if (at < 0 || next < 0 || next >= stops.Count || stops[next].Row != stops[at].Row) return;
            Hold(stops[next].Control);
        }

        private ContextMenuStrip Opened()
        {
            foreach (ContextMenuStrip strip in dropdowns) if (!strip.IsDisposed && strip.Visible) return strip;
            return null;
        }

        private static void SelectChoice(ContextMenuStrip strip)
        {
            ToolStripItem first = null;
            foreach (ToolStripItem item in strip.Items)
            {
                ToolStripMenuItem choice = item as ToolStripMenuItem;
                if (choice == null || !choice.Enabled || !choice.Available) continue;
                if (first == null) first = choice;
                if (choice.Checked) { first = choice; break; }
            }
            if (first != null) first.Select();
        }

        private bool Act(Control held)
        {
            Toggle toggle = held as Toggle;
            Rung rung = held as Rung;
            Key key = held as Key;
            if (toggle != null || rung != null) { ShowCues(); InvokeOnClick(held, EventArgs.Empty); return true; }
            if (key == null) return false;
            ShowCues();
            key.PerformClick();
            ContextMenuStrip opened = Opened();
            if (opened != null) SelectChoice(opened);
            return true;
        }

        private void StepBack()
        {
            ContextMenuStrip opened = Opened();
            if (opened != null) { opened.Close(); return; }
            if (modded) { ShowMods(false); return; }
            if (paged) { ShowSettings(false); return; }
            if (setuped) { ShowSetupPage(false); return; }
            if (petShown) { ShowPetMode(false); return; }
            Close();
        }

        private bool TurnPage(Keys key)
        {
            if (key == Keys.S) { if (!paged) { ShowSettings(true); Land(); } return true; }
            if (key == Keys.M) { if (!modded) { ShowMods(true); Land(); } return true; }
            if (key == Keys.H) { if (modded) ShowMods(false); if (paged) ShowSettings(false); if (setuped) ShowSetupPage(false); Land(); return true; }
            if (key == Keys.A) { if (!setuped) ShowSetupPage(true); Land(); return true; }
            return false;
        }

        private bool NeedsClick()
        {
            if (capturing == Companion.PushSlot + 1 || (pendingMods & 11) != 0) return false;
            return Companion.Swallows(pendingMods, pendingVk) || (pendingVk >= 0x21 && pendingVk <= 0x28) || pendingVk == 0x1B || pendingVk == 0x2D || pendingVk == 0x2E;
        }

        private bool EndsPicking(Keys keyData, bool repeated)
        {
            if (keyData != Keys.Enter && keyData != Keys.Escape || WinHeld()) return false;
            if (repeated) return true;
            if (pendingMods < 0) return false;
            if (keyData == Keys.Escape) { CancelKeys(); return true; }
            if (NeedsClick()) KeysNote("Click Confirm to keep " + Companion.KeyName(pendingMods, pendingVk) + ", or press Esc.", false);
            else ConfirmKeys();
            return true;
        }

        private bool HeldEnter(Message m)
        {
            return m.Msg == 0x0100 && m.WParam.ToInt64() == 0x0D && (m.LParam.ToInt64() & 0x40000000) != 0 && Opened() != null;
        }

        internal void ForgetKeysNote() { keysNote.Text = ""; }

        private bool Steer(Keys keyData, bool repeated)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys with = keyData & Keys.Modifiers;
            if (WinHeld()) return false;
            if (key == Keys.Escape && with == Keys.None) { if (!repeated) StepBack(); return true; }
            if (Opened() != null) return false;
            TextBoxBase box = ActiveControl as TextBoxBase;
            bool writing = box != null;
            if (key == Keys.Tab && (with == Keys.None || with == Keys.Shift))
            {
                if (writing && box.Multiline && box.AcceptsTab) return false;
                Jump(with == Keys.Shift ? -1 : 1);
                return true;
            }
            Control held = Held();
            Entry entry = held as Entry;
            if (key == Keys.Down && with == Keys.Alt && entry != null && entry.Opens) { entry.Open(); return true; }
            if (with != Keys.None || (writing && box.Multiline)) return false;
            if (key == Keys.Up || key == Keys.Down) { Step(key == Keys.Up ? -1 : 1); return true; }
            if (key == Keys.Left || key == Keys.Right)
            {
                if (writing || held is Slider) return false;
                Along(key == Keys.Left ? -1 : 1);
                return true;
            }
            if (writing) return false;
            if (key == Keys.Enter) return repeated || Act(held);
            if (repeated && (key == Keys.S || key == Keys.M || key == Keys.H || key == Keys.A)) return true;
            return TurnPage(key);
        }

        internal bool Strike(Keys keys, bool repeated = false)
        {
            Message press = Message.Create(Handle, 0x0100, new IntPtr((int)(keys & Keys.KeyCode)), new IntPtr(repeated ? 0x40000000 : 0));
            return ProcessCmdKey(ref press, keys);
        }

        private static bool MenuKey(ContextMenuStrip strip, Keys key)
        {
            Message press = Message.Create(strip.Handle, 0x0100, new IntPtr((int)key), IntPtr.Zero);
            return strip.PreProcessMessage(ref press);
        }

        private static ToolStripItem Chosen(ContextMenuStrip strip)
        {
            foreach (ToolStripItem item in strip.Items) if (item.Selected) return item;
            return null;
        }

        private string HeldSection()
        {
            List<Stop> stops = Stops();
            int at = At(stops, Held());
            return at < 0 ? "nothing" : stops[at].Head == null ? "title" : stops[at].Head.Shown;
        }

        private bool HeldFirst()
        {
            List<Stop> stops = Stops();
            int at = At(stops, Held());
            return at >= 0 && (at == 0 || stops[at - 1].Section != stops[at].Section);
        }

        private bool HeldMarked()
        {
            Control held = Held();
            Key key = held as Key;
            Toggle toggle = held as Toggle;
            Slider slider = held as Slider;
            Rung rung = held as Rung;
            Entry entry = held as Entry;
            return key != null ? key.Marked : toggle != null ? toggle.Marked : slider != null ? slider.Marked : rung != null ? rung.Marked : entry != null && entry.Marked;
        }

        private string TabWalk(int by, int most)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < most; i++)
            {
                Strike(by > 0 ? Keys.Tab : Keys.Tab | Keys.Shift);
                if (!HeldFirst()) return "Tab landed past the first option of " + HeldSection();
                if (names.Count > 0 && HeldSection() == names[0] && Held() == walkFrom) break;
                if (names.Count == 0) walkFrom = Held();
                names.Add(HeldSection());
            }
            return string.Join(" ", names.ToArray());
        }

        private Control walkFrom;

#if CHECKS
        internal void CheckKeyboard(List<string> checks)
        {
            FormWindowState stateWas = WindowState;
            bool pagedWas = paged, moddedWas = modded, shownWas = Visible;
            int frameModsWas = neonApp.FrameKeyMods, frameVkWas = neonApp.FrameKeyVk;
            int sizeWas = neonApp.MainframeSize, dpiWas = layoutDpi, textWas = layoutText, scrollWas = pageScroll;
            bool fallbackWas = layoutFallback;
            Rectangle boundsWas = Bounds;
            if (stateWas != FormWindowState.Normal && !RestoreBounds.IsEmpty) boundsWas = RestoreBounds;
            Control heldWas = Held();
            int cuesWas = IsHandleCreated ? (int)Native.SendMessage(Handle, 0x0129, IntPtr.Zero, IntPtr.Zero).ToInt64() : 0;
            try
            {
                Restore();
                ShowMods(false);
                ShowSettings(false);
                CheckFocusMark(checks);
                if (Control.MouseButtons != MouseButtons.None) { checks.Add("LIMIT Mainframe keyboard: a mouse button is held"); return; }
                if (!more.Focus() || !more.Focused) { checks.Add("LIMIT Mainframe keyboard: Windows did not give the Mainframe keyboard focus"); return; }
                if (!CheckMarkPictures(checks)) return;
                CheckPageKeys(checks);
                CheckSectionKeys(checks);
                CheckArrowKeys(checks);
                CheckEnterKey(checks);
                CheckSliderKeys(checks);
                CheckEscKey(checks);
                CheckPickingKeys(checks);
            }
            finally
            {
                ContextMenuStrip left = Opened();
                if (left != null) left.Close();
                CancelKeys();
                if (neonApp.FrameKeyMods != frameModsWas || neonApp.FrameKeyVk != frameVkWas) neonApp.SetHotkey(Companion.FrameSlot, frameModsWas, frameVkWas);
                keysNote.Text = "";
                if (!Visible) Show();
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                ShowMods(false);
                LayoutScale(dpiWas, textWas, fallbackWas);
                SizeMainframe(sizeWas);
                ShowSettings(pagedWas);
                if (moddedWas) ShowMods(true);
                Bounds = boundsWas;
                if (heldWas != null) Hold(heldWas); else ActiveControl = null;
                ScrollPage(scrollWas);
                Native.SendMessage(Handle, 0x0127, new IntPtr(((cuesWas & 1) != 0 ? 1 : 2) | (1 << 16)), IntPtr.Zero);
                dismissedHint = null;
                DismissHint();
                WindowState = stateWas;
                if (!shownWas) Hide();
            }
        }
#endif

#if CHECKS
        private bool CheckMarkPictures(List<string> checks)
        {
            WindowState = FormWindowState.Normal;
            LayoutScale(96, 100);
            SizeMainframe(100);
            ShowSettings(true);
            if (Math.Abs(Unit() - 1) > 0.001 || volume.Stepper || !frameSize.Stepper) throw new Exception("Her mark pictures need 100% and both slider kinds.");
            // A mark shows only while the Mainframe is the window in front. Another window taking it mid-check (theirs, on the
            // screen the run shares) is a limit of the run, not a fault of hers.
            if (!CheckMarkPicture(onTop, "switch", true)) { checks.Add(Unfocused); return false; }
            Native.SendMessage(Handle, 0x0127, new IntPtr(1 | (1 << 16)), IntPtr.Zero);
            CheckMarkPicture(onTop, "none", false);
            if (!CheckMarkPicture(more, "key", true) || !CheckMarkPicture(volume, "slider", true) || !CheckMarkPicture(frameSize, "steps", true) || !CheckMarkPicture(nickname, "entry", true)) { checks.Add(Unfocused); return false; }
            ShowSetupPage(true);
            if (!CheckMarkPicture(rungs[0], "row", true) || !CheckMarkPicture(close, "title", true)) { ShowSetupPage(false); checks.Add(Unfocused); return false; }
            ShowSetupPage(false);
            checks.Add("PASS Mainframe mark pictures: seven kinds and an unmarked switch page saved at 100%. Saved pixels show white on all four sides, and none around the unmarked switch.");
            return true;
        }
#endif

#if CHECKS
        private const string Unfocused = "LIMIT Mainframe mark pictures: another window came in front during the check, so her keyboard mark could not show";
#endif

        // False when the Mainframe is not the window in front, so the mark cannot show; otherwise it is checked and saved.
        private bool CheckMarkPicture(Control control, string kind, bool marked)
        {
            if (marked) Hold(control);
            Settle();
            Update();
            string name = "mainframe-mark-" + kind + ".png";
            if (marked && Held() == control && !HeldMarked() && Form.ActiveForm != this) return false;
            if (!control.Visible || !control.Enabled || (marked ? Held() != control || !HeldMarked() : HeldMarked()))
            {
                Control held = Held();
                throw new Exception("Her mark is wrong before saving " + name + ": visible " + control.Visible + ", enabled " + control.Enabled
                    + ", holding " + (held == null ? "nothing" : held.GetType().Name + " " + (held.AccessibleName ?? held.Text)) + ", marked " + HeldMarked() + ".");
            }
            Rectangle around = control.Bounds;
            Toggle toggle = control as Toggle;
            if (toggle != null) around = new Rectangle(control.Right - toggle.Pair, control.Top, toggle.Pair, control.Height);
            if (around.Width < 12 || around.Height < 12 || !ClientRectangle.Contains(around)) throw new Exception("Her marked option is outside " + name + ".");
            string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Brain.LogPath), name);
            using (Bitmap picture = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            using (Bitmap picture = new Bitmap(path))
            {
                if (picture.Size != ClientSize) throw new Exception("Her mark picture has the wrong size: " + name);
                Color first = picture.GetPixel(0, 0);
                bool drawn = false;
                for (int y = 0; y < picture.Height && !drawn; y++)
                    for (int x = 0; x < picture.Width && !drawn; x++) if (picture.GetPixel(x, y) != first) drawn = true;
                if (!drawn) throw new Exception("Her mark picture is blank: " + name);
                for (int i = 1; i <= 3; i++)
                {
                    int x = around.Left + around.Width * i / 4, y = around.Top + around.Height * i / 4;
                    CheckMarkPixel(picture, x, around.Top + 1, 0, 1, marked, name);
                    CheckMarkPixel(picture, x, around.Bottom - 2, 0, 1, marked, name);
                    CheckMarkPixel(picture, around.Left + 1, y, 1, 0, marked, name);
                    CheckMarkPixel(picture, around.Right - 2, y, 1, 0, marked, name);
                }
            }
            return true;
        }

        private static void CheckMarkPixel(Bitmap picture, int x, int y, int dx, int dy, bool marked, string name)
        {
            Color white = White;
            bool line = false;
            for (int step = -1; step <= 1; step++)
            {
                Color color = picture.GetPixel(x + step * dx, y + step * dy);
                if (color.A == 255 && Math.Abs(color.R - white.R) <= 6 && Math.Abs(color.G - white.G) <= 6 && Math.Abs(color.B - white.B) <= 6) line = true;
            }
            if (line != marked) throw new Exception("Her saved mark pixel is wrong: " + name + " at " + x + "," + y);
        }

#if CHECKS
        private void CheckPageKeys(List<string> checks)
        {
            more.Focus();
            bool settings = Strike(Keys.S) && paged && !modded && HeldSection() == "YOU" && HeldFirst() && HeldMarked();
            bool setup = Strike(Keys.A) && setuped && !paged && !modded;
            bool mods = Strike(Keys.M) && modded && !paged && !setuped && HeldSection() == "MODS" && HeldFirst();
            bool again = Strike(Keys.M) && modded;
            bool home = Strike(Keys.H) && !modded && !paged && !setuped && HeldSection() == "TOOLS" && HeldFirst();
            bool fromHome = Strike(Keys.A) && setuped && !paged;
            Strike(Keys.H);
            Strike(Keys.S);
            Hold(nickname);
            bool typed = nickname.Box.Focused && !Strike(Keys.S) && !Strike(Keys.M) && !Strike(Keys.H) && !Strike(Keys.A) && paged && !modded && !setuped && Held() == nickname;
            bool held = !Strike(Keys.Control | Keys.M) && !Strike(Keys.Alt | Keys.S) && paged && !modded;
            Strike(Keys.Up);
            bool heldDown = Strike(Keys.M, true) && Strike(Keys.A, true) && !modded && paged && !setuped;
            Strike(Keys.H);
            if (!settings || !setup || !mods || !again || !home || !fromHome || !typed || !held || !heldDown)
                throw new Exception("Her Mainframe's page keys went wrong: settings " + settings + ", setup " + setup + ", mods " + mods + ", again " + again + ", home " + home + ", A from the main page " + fromHome + ", in a text box " + typed + ", with Ctrl or Alt " + held + ", a held key ignored " + heldDown);
            checks.Add("PASS Mainframe page keys: S opens Settings, M opens Mods, A opens Setup and H goes back to her main page; each lands on the page's first option with its mark, and none fires while typing, with Ctrl or Alt, or held down");
        }
#endif

#if CHECKS
        private void CheckSectionKeys(List<string> checks)
        {
            more.Focus();
            string main = TabWalk(1, 12);
            string mainBack = TabWalk(-1, 12);
            Strike(Keys.A);
            more.Focus();
            string setupWalk = TabWalk(1, 12);
            Strike(Keys.H);
            more.Focus();
            Strike(Keys.Tab | Keys.Shift);
            string fromTitle = HeldSection();
            Strike(Keys.S);
            more.Focus();
            string saverSection = HasInlineOptions(Companion.SaverModId) ? "SCREENSAVER " : "";
            string page = TabWalk(1, 24);
            string pageBack = TabWalk(-1, 24);
            Hold(dance);
            Strike(Keys.Tab);
            string fromMiddle = HeldSection();
            bool first = HeldFirst();
            Strike(Keys.M);
            more.Focus();
            string modPage = TabWalk(1, 12);
            Strike(Keys.H);
            if (main != "TOOLS MAIN" || mainBack != "MAIN TOOLS" || setupWalk != "BRAIN FALLBACK CONVERSATION BRAIN VOICE" || fromTitle != "MAIN" || page != "YOU VOICE SOUNDS CLIPS MOVES GAMES WEATHER GENERAL SETTINGS CHARACTER " + saverSection + ChatPanelName + " CALENDAR BRAIN KEYS DANGER ZONE"
                || pageBack != "DANGER ZONE KEYS BRAIN CALENDAR " + ChatPanelName + " " + saverSection + "CHARACTER GENERAL SETTINGS WEATHER GAMES MOVES CLIPS SOUNDS VOICE YOU" || fromMiddle != "GAMES" || !first || modPage != "MODS INSTALLED COLORS")
                throw new Exception("Tab between her Mainframe's sections went wrong: main " + main + " / back " + mainBack + " / SETUP " + setupWalk + " / from the title " + fromTitle + " / Settings " + page + " / back " + pageBack + " / from Dance to music " + fromMiddle + ", first " + first + " / Mods " + modPage);
            checks.Add("PASS Mainframe Tab and Shift+Tab: Tab jumps to the first option of the next section and Shift+Tab to the one before, TOOLS and MAIN on her main page, BRAIN, FALLBACK, CONVERSATION BRAIN and VOICE on SETUP, YOU, VOICE, SOUNDS, CLIPS and on through both columns of Settings, and MODS, INSTALLED, COLORS on Mods, wrapping at either end");
        }
#endif

#if CHECKS
        private void CheckArrowKeys(List<string> checks)
        {
            more.Focus();
            Strike(Keys.Tab);
            Strike(Keys.Tab);
            Control voiceFirst = Held();
            string firstSection = HeldSection();
            bool[] tiers = Array.ConvertAll(rungs, rung => rung.Checked);
            int voiceWas = voiceRow;
            Strike(Keys.Up);
            string before = HeldSection();
            Control brainLast = Held();
            Strike(Keys.Down);
            // Up from a section's first option lands in the section above; Down comes back.
            bool edge = before != firstSection && before != "title" && before != "nothing" && Held() == voiceFirst && HeldMarked();
            Hold(rungs[0]);
            for (int i = 0; i < 12; i++) Strike(Keys.Down);
            bool rows = HeldSection() != "BRAIN";
            for (int i = 0; i < 12; i++) Strike(Keys.Up);
            bool unpicked = voiceRow == voiceWas;
            for (int i = 0; i < rungs.Length; i++) unpicked = unpicked && rungs[i].Checked == tiers[i];
            List<Stop> stops = Stops();
            Hold(stops[stops.Count - 1].Control);
            Strike(Keys.Down);
            bool wrapped = Held() == stops[0].Control && HeldSection() == "title";
            Strike(Keys.Up);
            bool wrappedBack = Held() == stops[stops.Count - 1].Control && HeldSection() == "MAIN";
            Hold(showHide);
            Strike(Keys.Right);
            Control beside = Held();
            Strike(Keys.Left);
            bool along = beside != showHide && beside.Top == showHide.Top && Held() == showHide;
            Strike(Keys.Left);
            bool stays = Held() == showHide;
            if (brainLast == voiceFirst || !edge || !rows || !unpicked || !wrapped || !wrappedBack || !along || !stays)
                throw new Exception("Her Mainframe's arrow keys went wrong: section edge " + edge + " (" + firstSection + " up to " + before + ")" + ", through the rows " + rows + ", nothing picked " + unpicked + ", wrapped " + wrapped + ", wrapped back " + wrappedBack + ", along a row " + along + ", stays at the row's end " + stays);
            checks.Add("PASS Mainframe arrow keys: Up and Down move through a section's options with the mark on each, Up from VOICE's first goes to BRAIN's last and Down comes back, the BRAIN and VOICE rows are passed without being picked, the last option wraps to her title bar and back, and Left and Right move along a row of buttons");
        }
#endif

#if CHECKS
        private void CheckEnterKey(List<string> checks)
        {
            Strike(Keys.S);
            bool introWas = intro.Checked;
            Hold(intro);
            bool flipped = Strike(Keys.Enter) && intro.Checked != introWas && Strike(Keys.Enter, true) && intro.Checked != introWas;
            bool flippedBack = Strike(Keys.Enter) && intro.Checked == introWas;
            Key time = careTimes[0];
            int timeWas = neonApp.CareTime((CareKind)0);
            Hold(time);
            bool opened = Strike(Keys.Enter) && careMenu.Visible && Opened() == careMenu;
            Message heldEnter = Message.Create(careMenu.Handle, 0x0100, new IntPtr(0x0D), new IntPtr(0x40000000)), freshEnter = Message.Create(careMenu.Handle, 0x0100, new IntPtr(0x0D), IntPtr.Zero);
            bool heldOff = PreFilterMessage(ref heldEnter) && !HeldEnter(freshEnter) && careMenu.Visible;
            ToolStripItem start = Chosen(careMenu);
            bool anyPicked = false;
            foreach (ToolStripItem item in careMenu.Items) anyPicked = anyPicked || ((ToolStripMenuItem)item).Checked;
            bool onPicked = start != null && ((ToolStripMenuItem)start).Checked == anyPicked;
            bool swallowed = !Strike(Keys.Down) && !Strike(Keys.M) && Held() == time && paged;
            MenuKey(careMenu, Keys.Down);
            ToolStripItem below = Chosen(careMenu);
            MenuKey(careMenu, Keys.Up);
            bool picks = below != null && below != start && Chosen(careMenu) == start;
            MenuKey(careMenu, Keys.Escape);
            bool closed = !careMenu.Visible && paged && Held() == time;
            Strike(Keys.Enter);
            bool reopened = careMenu.Visible;
            Strike(Keys.Escape);
            bool closedHere = !careMenu.Visible && paged;
            Strike(Keys.Enter);
            int chose = 0;
            ToolStripItem again = Chosen(careMenu);
            if (again != null) again.Click += delegate { chose++; };
            MenuKey(careMenu, Keys.Enter);
            bool chosen = chose == 1 && !careMenu.Visible && neonApp.CareTime((CareKind)0) == timeWas;
            if (careMenu.Visible) careMenu.Close();
            if (!flipped || !flippedBack || !opened || !heldOff || !onPicked || !swallowed || !picks || !closed || !reopened || !closedHere || !chosen)
                throw new Exception("Enter in her Mainframe went wrong: toggle " + flipped + ", back " + flippedBack + ", dropdown opened " + opened + ", a held Enter kept off it " + heldOff + ", on the picked choice " + onPicked + ", page keys held off " + swallowed + ", Up and Down pick " + picks + ", Esc closed it " + closed + ", reopened " + reopened + ", Esc closed only it " + closedHere + ", Enter chose " + chosen);
            checks.Add("PASS Mainframe Enter: it turns a switch on and off once a press however long it's held, and opens a dropdown on its picked choice without the held key choosing it; in the open dropdown Up and Down pick, Enter chooses and Esc closes just the dropdown, leaving Settings open");
        }
#endif

#if CHECKS
        private void CheckSliderKeys(List<string> checks)
        {
            Strike(Keys.S);
            int was = bubble.Value;
            int toward = was + 1 < bubble.Choices.Length ? 1 : -1;
            Hold(bubble);
            bool left = !Strike(Keys.Left) && !Strike(Keys.Right) && Held() == bubble && bubble.Value == was && bubble.Marked;
            Press(bubble, toward);
            bool moved = bubble.Value == was + toward && neonApp.BubbleTime == was + toward && bubbleName.Text == BubbleNames[was + toward];
            Press(bubble, -toward);
            bool movedBack = bubble.Value == was && neonApp.BubbleTime == was;
            Strike(Keys.Down);
            bool leaves = Held() != bubble && HeldSection() == ChatPanelName;
            if (!left || !moved || !movedBack || !leaves)
                throw new Exception("Her Mainframe's slider keys went wrong: left to the slider " + left + ", moved " + moved + ", moved back " + movedBack + ", Down leaves it " + leaves);
            checks.Add("PASS Mainframe slider keys: Left and Right are left to the slider with the keyboard, which moves a step each way and saves, and Up and Down still move on to the next option");
        }
#endif

#if CHECKS
        private void CheckEscKey(List<string> checks)
        {
            Strike(Keys.S);
            Hold(intro);
            SettingHint tip;
            if (hints.TryGetValue(intro, out tip)) { dismissedHint = null; QueueHint(tip, false); ShowHint(); }
            bool tipped = HintUp;
            bool tipFirst = !tipped || (Strike(Keys.Escape) && !HintUp && paged);
            Hold(careTimes[0]);
            Strike(Keys.Enter);
            bool dropdown = careMenu.Visible && Strike(Keys.Escape) && !careMenu.Visible && paged;
            bool held = Strike(Keys.Escape, true) && !careMenu.Visible && paged && !modded && Visible && WindowState == FormWindowState.Normal;
            bool settings = Strike(Keys.Escape) && !paged && !modded && WindowState == FormWindowState.Normal;
            Strike(Keys.M);
            bool mods = modded && Strike(Keys.Escape) && !modded && !paged && WindowState == FormWindowState.Normal;
            Strike(Keys.S);
            Hold(nickname);
            bool typing = Strike(Keys.Escape) && !paged;
            bool closes = Strike(Keys.Escape) && WindowState == FormWindowState.Minimized;
            Restore();
            if (!tipFirst || !dropdown || !held || !settings || !mods || !typing || !closes)
                throw new Exception("Esc in her Mainframe went wrong: tip first " + tipFirst + ", dropdown " + dropdown + ", held " + held + ", Settings " + settings + ", Mods " + mods + ", from a text box " + typing + ", closes " + closes);
            checks.Add("PASS Mainframe Esc: a held press closes only the dropdown and stays in Settings; a new press leaves Settings or Mods for her main page, a text box included, and another closes the Mainframe");
            checks.Add(tipped ? "PASS Mainframe Esc and tips: with a tip showing, Esc puts the tip away and stays on the page" : "LIMIT Mainframe Esc and tips: no tip came up here to press Esc on");
        }
#endif

#if CHECKS
        private static void CheckFocusMark(List<string> checks)
        {
            using (Toggle toggle = new Toggle())
                foreach (float s in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    toggle.Size = new Size((int)(328 * s), (int)(28 * s));
                    float line = Math.Max(1f, s), half = (toggle.Pair * s - 4 * s) / 2, left = toggle.Width - toggle.Pair * s;
                    RectangleF off = new RectangleF(left + line / 2, line / 2, half - line, toggle.Height - line);
                    RectangleF on = new RectangleF(left + half + 4 * s + line / 2, line / 2, half - line, toggle.Height - line);
                    RectangleF pair = RectangleF.FromLTRB(off.Left - line / 2, off.Top - line / 2, on.Right + line / 2, on.Bottom + line / 2);
                    using (GraphicsPath path = toggle.MarkPath(s))
                    {
                        RectangleF edge = path.GetBounds();
                        edge.Inflate(line, line);
                        PointF[] p = path.PathPoints;
                        double right = on.Right + on.Bottom - 5 * s + line / Math.Sqrt(2), bottom = off.Bottom - off.Left - 5 * s + line / Math.Sqrt(2);
                        if (edge != pair || p[3].Y >= p[4].Y || p[5].X <= p[6].X
                            || Math.Abs(p[3].X + p[3].Y + line * Math.Sqrt(2) - right) > 0.001
                            || Math.Abs(p[4].X + p[4].Y + line * Math.Sqrt(2) - right) > 0.001
                            || Math.Abs(p[5].Y - p[5].X + line * Math.Sqrt(2) - bottom) > 0.001
                            || Math.Abs(p[6].Y - p[6].X + line * Math.Sqrt(2) - bottom) > 0.001)
                            throw new Exception("Her switch's focus mark missed its plates at scale " + s + ".");
                    }
                    using (GraphicsPath path = FocusPath(new RectangleF(0, 0, 100 * s, 28 * s), s, 5 * s, 5 * s, 0))
                    {
                        PointF[] p = path.PathPoints;
                        double top = 100 * s - 5 * s - line + line / Math.Sqrt(2);
                        if (p[0].X != line || p[0].Y != line || Math.Abs(p[1].X - p[1].Y + line * Math.Sqrt(2) - top) > 0.001
                            || Math.Abs(p[2].X - p[2].Y + line * Math.Sqrt(2) - top) > 0.001)
                            throw new Exception("Her focus mark missed a square or top cut corner at scale " + s + ".");
                    }
                }
            checks.Add("PASS Mainframe focus mark: its box is the OFF and ON pair's box, both bottom corners are cut, and its outer diagonals meet the plates at 100%, 125%, 150% and 200%; square and top cut corners keep their outlines too");
        }
#endif

#if CHECKS
        private void CheckPickingKeys(List<string> checks)
        {
            string was = neonApp.FrameKeyName;
            Strike(Keys.S);
            Hold(frameKeys);
            bool started = Strike(Keys.Enter) && capturing == Companion.FrameSlot + 1;
            bool held = Strike(Keys.Enter, true) && pendingMods < 0;
            Strike(Keys.Control | Keys.Alt | Keys.O);
            bool pending = FrameKeyShown == "Mainframe: Ctrl + Alt + O" && neonApp.FrameKeyName == was;
            bool confirmed = Strike(Keys.Enter) && capturing == 0 && neonApp.FrameKeyName == "Ctrl + Alt + O" && paged;
            Strike(Keys.Enter);
            Strike(Keys.Control | Keys.Alt | Keys.I);
            bool cancelled = Strike(Keys.Escape) && capturing == 0 && neonApp.FrameKeyName == "Ctrl + Alt + O" && paged;
            Strike(Keys.Enter);
            Strike(Keys.Down);
            bool arrow = capturing != 0 && FrameKeyShown == "Mainframe: Down" && Strike(Keys.Enter) && capturing != 0 && neonApp.FrameKeyName == "Ctrl + Alt + O" && KeysNoteText == "Click Confirm to keep Down, or press Esc." && Strike(Keys.Escape) && capturing == 0;
            Strike(Keys.Enter);
            Strike(Keys.Enter);
            bool enterKey = capturing != 0 && FrameKeyShown == "Mainframe: Enter";
            bool mashed = Strike(Keys.Enter) && Strike(Keys.Enter) && capturing != 0 && neonApp.FrameKeyName == "Ctrl + Alt + O";
            bool dropped = Strike(Keys.Escape) && capturing == 0 && neonApp.FrameKeyName == "Ctrl + Alt + O" && paged;
            string back = neonApp.SetHotkey(Companion.FrameSlot, 3, 0x4D);
            Strike(Keys.H);
            if (!started || !held || !pending || !confirmed || !cancelled || !arrow || !enterKey || !mashed || !dropped || back != null || neonApp.FrameKeyName != was)
                throw new Exception("Picking her keys from the keyboard went wrong: started " + started + ", a held Enter ignored " + held + ", pending " + pending + ", Enter confirmed " + confirmed + ", Esc cancelled " + cancelled + ", an arrow needs a click " + arrow + ", Enter can be picked " + enterKey + ", more Enters don't save it " + mashed + ", Esc drops it " + dropped + ", back " + back);
            checks.Add("PASS Mainframe keys from the keyboard: Enter on a key in KEYS starts picking, the keys pressed show, Enter confirms them and Esc cancels, a held Enter isn't taken as the new key, and a key that types or moves, like Down or Enter on its own, can still be picked but only a click on Confirm keeps it");
        }
#endif
    }
}
