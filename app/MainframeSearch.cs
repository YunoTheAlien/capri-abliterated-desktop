using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    // The search box beside Mods on Settings: typing lists settings whose name, translated name, panel or tip
    // match; picking one scrolls to it, marks it and flashes a line under it. The list sits inside her window, so
    // typing never loses the box.
    internal sealed partial class Mainframe
    {
        private Entry settingsSearch;
        private System.Windows.Forms.Panel searchList;
        private Font searchFont;
        private readonly List<Control> searchFound = new List<Control>();
        private Label searchMark;
        private Clock.Ticker searchFade;
        private const int SearchMost = 8;

        private void BuildSearch()
        {
            settingsSearch = Input(446, TitleKeysTop, 184, 22);
            settingsSearch.Cue = "Search settings";
            settingsSearch.Box.AccessibleName = "Search settings";
            settingsSearch.Box.AccessibleDescription = "Type part of a setting's name; Enter goes to the first";
            settingsSearch.Visible = false;
            Explain(settingsSearch, "Search settings");
            settingsSearch.Box.TextChanged += delegate { ShowSearch(); };
            settingsSearch.Box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && searchFound.Count > 0) { e.SuppressKeyPress = true; GoToSetting(searchFound[0]); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; settingsSearch.Box.Text = ""; HideSearch(); }
            };
        }

        // The box shows on the Settings page, right of Mods.
        private void PlaceSearch()
        {
            if (settingsSearch == null) return;
            bool show = paged;
            settingsSearch.Left = Scaled(446);
            settingsSearch.Visible = show;
            if (!show) HideSearch();
        }

        // The settings the words find, best first: their name as she shows it or in English, then their panel, then their
        // tip. Include controls hidden by a fold, but skip disabled layout rows.
        internal List<Control> FindSettings(string words)
        {
            List<Control> found = new List<Control>();
            string want = (words ?? "").Trim();
            if (want.Length < 2) return found;
            List<Control> exact = new List<Control>(), named = new List<Control>(), paneled = new List<Control>(), tipped = new List<Control>();
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                SettingHint hint;
                Panel panel;
                // Settings someone can use, not the names beside them, which carry the same help.
                if (!SearchTarget(control, out panel)) continue;
                if (string.Equals(SearchName(control), want, StringComparison.CurrentCultureIgnoreCase)) exact.Add(control);
                else if (control == layersKey && Has("voice settings pitch speed robot glitch layers", want)) named.Add(control);
                else if (control == micModeKey && Has("voice activation push to talk on demand", want)) named.Add(control);
                else if (inlineOptions.ContainsKey(control))
                {
                    if (Has(control.AccessibleName, want)) named.Add(control);
                    else if (Has(panel.Id, want)) paneled.Add(control);
                    continue;
                }
                else if (!hints.TryGetValue(control, out hint)) continue;
                else
                {
                    string shown = hint.Label != null ? hint.Label.Text : control.Text;
                    if (Has(shown, want) || Has(Brain.AsHer(hint.Title), want)) named.Add(control);
                    else if (Has(panel.Head.Shown, want) || Has(panel.Id, want)) paneled.Add(control);
                    else if (Has(HintText(hint), want)) tipped.Add(control);
                }
            }
            foreach (List<Control> group in new[] { exact, named, paneled, tipped })
                foreach (Control control in group)
                {
                    if (found.Count >= SearchMost) return found;
                    if (GroupsOn && GroupOf(control) == null) continue;
                    found.Add(control);
                }
            return found;
        }

        private bool SearchTarget(Control control, out Panel panel)
        {
            panel = null;
            return control != null && !control.IsDisposed && Steerable(control) && !dropped.Contains(control) &&
                panelOf.TryGetValue(control, out panel) && (Wanted(control) || (panel.Folded && foldHidden.Contains(control)));
        }

        private static bool Has(string text, string words) { return !string.IsNullOrEmpty(text) && text.IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0; }

        // Entries and choices hold a value, not a name. Prefer the translated label or the tip title.
        private string SearchName(Control control)
        {
            SettingHint hint;
            if (control == layersKey) return control.Text.Trim();
            if (inlineOptions.ContainsKey(control)) return (control.AccessibleName ?? "").Trim();
            if (hints.TryGetValue(control, out hint))
            {
                if (hint.Label != null && hint.Label.Text.Trim().Length > 0) return hint.Label.Text.Trim();
                if (!string.IsNullOrWhiteSpace(hint.Title)) return Brain.AsHer(hint.Title).Trim();
            }
            return (control.Text.Length > 0 ? control.Text : control.AccessibleName ?? "").Trim();
        }

        private string SearchLine(Control control)
        {
            Group holder = GroupsOn ? GroupOf(control) : null;
            if (holder != null) return SearchName(control) + "  -  " + holder.Name;
            Panel panel;
            panelOf.TryGetValue(control, out panel);
            return SearchName(control) + (panel != null ? "  -  " + panel.Head.Shown : "");
        }

        private void ShowSearch()
        {
            searchFound.Clear();
            searchFound.AddRange(FindSettings(settingsSearch.Box.Text));
            if (searchFound.Count == 0) { HideSearch(); return; }
            float s = Unit();
            int row = (int)Math.Round(24 * s), wide = (int)Math.Round(328 * s);
            if (searchList == null)
            {
                searchList = new System.Windows.Forms.Panel { Visible = false };
                searchList.Paint += delegate(object sender, PaintEventArgs e)
                {
                    using (Pen rim = new Pen(Cyan, Math.Max(1f, Unit()))) e.Graphics.DrawRectangle(rim, 0, 0, searchList.Width - 1, searchList.Height - 1);
                };
                Controls.Add(searchList);
            }
            searchList.SuspendLayout();
            foreach (Control old in ToList(searchList.Controls)) { searchList.Controls.Remove(old); old.Dispose(); }
            searchList.BackColor = Ground;
            if (searchFont != null) searchFont.Dispose();
            searchFont = Type(9f * s);
            Font font = searchFont;
            for (int i = 0; i < searchFound.Count; i++)
            {
                Control target = searchFound[i];
                Label line = new Label { AutoSize = false, AutoEllipsis = true, Text = SearchLine(target), Font = font, ForeColor = White, BackColor = Ground, Cursor = Cursors.Hand };
                line.Bounds = new Rectangle((int)Math.Round(8 * s), (int)Math.Round(4 * s) + i * row, wide - (int)Math.Round(16 * s), row);
                line.TextAlign = ContentAlignment.MiddleLeft;
                line.MouseEnter += delegate { line.ForeColor = Cyan; };
                line.MouseLeave += delegate { line.ForeColor = White; };
                line.Click += delegate { GoToSetting(target); };
                searchList.Controls.Add(line);
            }
            int left = Math.Min(settingsSearch.Left, ClientSize.Width - Scaled(20) - wide);
            searchList.Bounds = new Rectangle(left, settingsSearch.Bottom + (int)Math.Round(4 * s), wide, searchFound.Count * row + (int)Math.Round(8 * s));
            searchList.ResumeLayout();
            searchList.Visible = true;
            searchList.BringToFront();
        }

        private static List<Control> ToList(Control.ControlCollection controls)
        {
            List<Control> all = new List<Control>();
            foreach (Control one in controls) all.Add(one);
            return all;
        }

        private void HideSearch()
        {
            searchFound.Clear();
            if (searchList != null) searchList.Visible = false;
        }

        // The page scrolled so the setting sits a third of the way down her window, her keyboard mark on it, and a line
        // in her accent colour under its row for a moment.
        internal void GoToSetting(Control control)
        {
            HideSearch();
            Panel destination;
            if (!SearchTarget(control, out destination)) return;
            if (!paged) ShowSettings(true);
            Group holder = GroupsOn ? GroupOf(control) : null;
            if (GroupsOn && holder == null) return;
            if (holder != null && holder != pickedGroup) PickGroup(holder);
            if (destination.Folded) ToggleFold(destination);
            if (!control.Visible || (GroupsOn && !groupTops.ContainsKey(control))) return;
            int top = StackTop(control);
            ScrollPage(Math.Max(0, top - pageView / 3));
            if (Steerable(control)) Hold(control);
            if (searchMark == null)
            {
                searchMark = new Label { AutoSize = false, Visible = false };
                Controls.Add(searchMark);
                searchFade = new Clock.Ticker("search fade") { Interval = 1500 };
                searchFade.Tick += delegate { searchFade.Stop(); searchMark.Visible = false; };
            }
            Panel panel = destination;
            searchMark.BackColor = Cyan;
            searchMark.Bounds = GroupsOn ? new Rectangle(Scaled(28 + NamesRight), control.Bottom + Scaled(2), Scaled(328 + Column - NamesRight), Math.Max(2, Scaled(2))) : new Rectangle(Scaled(28 + panel.Column * Column), control.Bottom + Scaled(2), Scaled(328), Math.Max(2, Scaled(2)));
            searchMark.Visible = true;
            searchMark.BringToFront();
            searchFade.Stop();
            searchFade.Start();
        }

#if CHECKS
        internal void CheckSettingsSearch(List<string> checks)
        {
            bool pagedWas = paged, minimisedWas = WindowState == FormWindowState.Minimized;
            string perchWas = null;
            Control perchLabel = null;
            try
            {
                // Searched from its box, so the Mainframe is up: minimised it has no page to bring a row into view on.
                if (minimisedWas) Restore();
                ShowSettings(true);
                if (!settingsSearch.Visible || settingsSearch.Left < modsKey.Right || settingsSearch.Right > lockKey.Left)
                    throw new Exception("The settings search isn't between Mods and the lock on Settings: " + settingsSearch.Bounds + ", Mods " + modsKey.Bounds + ", lock " + lockKey.Bounds);
                settingsSearch.Box.Text = "frame rate";
                if (searchFound.Count == 0 || searchFound[0] != perchFps || searchList == null || !searchList.Visible || !SearchLine(perchFps).EndsWith("GENERAL SETTINGS", StringComparison.Ordinal))
                    throw new Exception("\"frame rate\" didn't list Frame rate under GENERAL SETTINGS first: " + (searchFound.Count > 0 ? SearchLine(searchFound[0]) : "nothing"));
                ScrollPage(0);
                settingsSearch.Box.Focus();
                GoToSetting(searchFound[0]);
                Application.DoEvents();
                bool inView = perchFps.Top >= 0 && perchFps.Bottom <= ClientSize.Height, marked = searchMark.Visible && ActiveControl == perchFps;
                if (!inView || !marked || searchList.Visible)
                    throw new Exception("Picking Perch didn't take the page to it with its mark: in view " + inView + " (" + perchFps.Bounds + " in " + ClientSize + "), marked " + marked + ", list still up " + searchList.Visible);
                // Her own language: the name as she shows it is searched too.
                SettingHint hint;
                if (hints.TryGetValue(perchFps, out hint) && hint.Label != null)
                {
                    perchLabel = hint.Label;
                    perchWas = perchLabel.Text;
                    perchLabel.Text = "Perchoir";
                    settingsSearch.Box.Text = "perchoir";
                    if (searchFound.Count == 0 || searchFound[0] != perchFps) throw new Exception("A setting's name in her language wasn't searched");
                }
                settingsSearch.Box.Text = "zzqx";
                if (searchList.Visible) throw new Exception("A search that finds nothing left its list up");
                checks.Add("PASS the settings search sits between Mods and the lock on Settings only; \"perch\" lists Perch under GENERAL SETTINGS first, picking it scrolls the page to it with her mark and a line under it, a name in her language is found, and nothing found shows no list");
            }
            finally
            {
                if (perchLabel != null) perchLabel.Text = perchWas;
                settingsSearch.Box.Text = "";
                HideSearch();
                ShowSettings(pagedWas);
                if (minimisedWas) WindowState = FormWindowState.Minimized;
            }
        }

        // Listen for keeps its row in Voice and Privacy and is found by search once its words take another name, and Mic
        // mode sits beside it.
        internal void CheckListenRow(List<string> checks)
        {
            bool pagedWas = paged, minimisedWas = WindowState == FormWindowState.Minimized, panelsWas = PanelsView;
            string textWas = listenNeon.Text;
            try
            {
                if (minimisedWas) Restore();
                PanelsView = false;
                ShowSettings(true);
                listenNeon.Text = "Listen for Delta";
                PickGroup(pickGroups.Find(one => one.Name == "Chat"));
                if (!groupTops.ContainsKey(talkBar)) throw new Exception("Chat lost the Type / Talk bar.");
                Group voice = pickGroups.Find(one => one.Name == "Voice"), privacy = pickGroups.Find(one => one.Name == "Privacy");
                PickGroup(privacy);
                bool inPrivacy = groupTops.ContainsKey(listenNeon);
                PickGroup(voice);
                Application.DoEvents();
                bool inVoice = groupTops.ContainsKey(listenNeon) && listenNeon.Visible, modeBeside = groupTops.ContainsKey(micModeKey) && micModeKey.Visible && groupTops[micModeKey] > groupTops[listenNeon];
                if (!groupTops.ContainsKey(talkBar)) throw new Exception("Voice lost the Type / Talk bar.");
                if (!inVoice || !inPrivacy || !modeBeside) throw new Exception("Listen for under another name lost its row: Voice " + inVoice + ", Privacy " + inPrivacy + ", Mic mode beside it " + modeBeside);
                foreach (string words in new[] { "listen", "listen for", "Delta", "wake word" })
                {
                    settingsSearch.Box.Text = words;
                    if (words == "listen" && (searchFound.Count == 0 || searchFound[0] != listenNeon))
                        throw new Exception("Listen for must be first for listen");
                    if (searchList == null || searchList.Right > ClientSize.Width - Scaled(12))
                        throw new Exception("The settings search list runs over the frame");
                    if (!searchFound.Contains(listenNeon)) throw new Exception("Search for \"" + words + "\" didn't find Listen for: " + string.Join(" / ", searchFound.ConvertAll(SearchLine).ToArray()));
                }
                settingsSearch.Box.Text = "mic mode";
                if (!searchFound.Contains(micModeKey)) throw new Exception("Search for \"mic mode\" didn't find Mic mode");
                settingsSearch.Box.Text = "";
                PickGroup(pickGroups[0]);
                GoToSetting(listenNeon);
                Application.DoEvents();
                if (pickedGroup == null || !groupTops.ContainsKey(listenNeon)) throw new Exception("Picking Listen for didn't open a group that shows it");
                checks.Add("PASS Listen for under her pack's name keeps its row in Voice and Privacy, Mic mode under it, and search finds it by listen, listen for, her name and wake word");
            }
            finally
            {
                listenNeon.Text = textWas;
                settingsSearch.Box.Text = "";
                HideSearch();
                PickGroup(pickGroups[0]);
                PanelsView = panelsWas;
                ShowSettings(pagedWas);
                if (minimisedWas) WindowState = FormWindowState.Minimized;
            }
        }

        // With no model name she is Neon on Settings: Listen for Neon, found by search, and no row, name or tip on any page
        // says Capri. Paths and file names may.
        internal void CheckNoCapri(List<string> checks)
        {
            bool pagedWas = paged, minimisedWas = WindowState == FormWindowState.Minimized, panelsWas = PanelsView;
            string pathWas = Brain.PersonalityPath;
            List<string> found = new List<string>();
            System.Text.RegularExpressions.Regex capri = new System.Text.RegularExpressions.Regex(@"\bCapri\b(?!\.\w|[-_/\\])");
            Action<string, string> look = delegate(string where, string text) { if (!string.IsNullOrEmpty(text) && capri.IsMatch(text)) found.Add(where + ": " + text); };
            // A Settings page's rows: each setting, the name beside it, and their children, such as a dropdown's words.
            Action<Control, string> walk = null;
            walk = delegate(Control one, string page)
            {
                if (one == null || !one.Visible) return;
                look(page + " " + one.GetType().Name, one.Text);
                look(page + " " + one.GetType().Name + " name", one.AccessibleName);
                look(page + " " + one.GetType().Name + " tip", one.AccessibleDescription);
                foreach (Control inside in one.Controls) walk(inside, page);
            };
            try
            {
                if (minimisedWas) Restore();
                Brain.PersonalityPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "no-name-" + Guid.NewGuid().ToString("N"), Brain.PersonalityName);
                Brain.Rename();
                NameWords();
                if (Brain.HerName != "Neon") throw new Exception("With no model name she isn't Neon: " + Brain.HerName);
                PanelsView = false;
                ShowSettings(true);
                if (listenNeon.Text != "Listen for Neon") throw new Exception("Settings doesn't show Listen for Neon: " + listenNeon.Text);
                settingsSearch.Box.Text = "listen for neon";
                if (!searchFound.Contains(listenNeon)) throw new Exception("Search for \"listen for neon\" didn't find it: " + string.Join(" / ", searchFound.ConvertAll(SearchLine).ToArray()));
                settingsSearch.Box.Text = "";
                foreach (Group group in pickGroups)
                {
                    PickGroup(group);
                    Application.DoEvents();
                    foreach (Control row in new List<Control>(panelOf.Keys)) walk(row, group.Name);
                    foreach (SettingHint hint in hintRows) walk(hint.Label, group.Name);
                }
                foreach (SettingHint hint in hintRows)
                {
                    look("tip " + hint.Title, HintText(hint));
                    look("tip title", Brain.AsHer(hint.Title));
                }
                foreach (string row in SwitchTips()) look("switch tip", row);
                if (found.Count > 0) throw new Exception("Settings still says Capri with no model name: " + string.Join(" | ", found.ToArray()));
                checks.Add("PASS with no model name she is Neon: Settings shows Listen for Neon, search for listen for neon finds it, and no row, name or tip on any Settings page says Capri");
            }
            finally
            {
                Brain.PersonalityPath = pathWas;
                Brain.Rename();
                NameWords();
                settingsSearch.Box.Text = "";
                HideSearch();
                PickGroup(pickGroups[0]);
                PanelsView = panelsWas;
                ShowSettings(pagedWas);
                if (minimisedWas) WindowState = FormWindowState.Minimized;
            }
        }
#endif
    }
}
