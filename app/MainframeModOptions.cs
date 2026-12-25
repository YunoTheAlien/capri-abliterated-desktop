using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        // Each installed mod keeps its own handlers. Settings only lays out and reads their controls.
        private readonly Dictionary<Control, Action> inlineOptions = new Dictionary<Control, Action>();
        private bool readingOptions;
        private readonly HashSet<ToolStripMenuItem> refreshedMenus = new HashSet<ToolStripMenuItem>();

        private void SyncModOptions()
        {
            if (readingOptions || inlineOptions.Count == 0) return;
            readingOptions = true;
            try { foreach (Action read in inlineOptions.Values) read(); }
            finally { refreshedMenus.Clear(); readingOptions = false; }
        }

        internal void SetModOptions(string id, string title, ToolStripItem[] rows, ToolStripMenuItem saver)
        {
            string heading = (String.IsNullOrWhiteSpace(title) ? id : title.Trim()).ToUpperInvariant();
            // A distinct key keeps a mod's own custom panel intact, even with the same title.
            string key = "options/" + id;
            string priorOrder = neonApp.PanelsSaved;
            RemoveModPanel(key, null);
            List<ToolStripMenuItem> items = new List<ToolStripMenuItem>();
            foreach (ToolStripItem row in rows)
            {
                ToolStripMenuItem item = row as ToolStripMenuItem;
                if (item != null && !item.IsDisposed && !Equals(item.Tag, GroupTag)) items.Add(item);
            }
            if (items.Count == 0) return;
            int laid = layout.Count;
            Head head = Section(heading + " >", Column, 0);
            Panel panel = new Panel { Mod = key, Id = heading, Head = head, Built = 1, Column = 1, Slot = 3 };
            panel.Offsets[head] = 0;
            int y = 26;
            if (saver != null)
            {
                ToggleSheet.Tick(saver);
                List<ToolStripMenuItem> waits = new List<ToolStripMenuItem>();
                foreach (ToolStripItem row in saver.DropDownItems)
                {
                    ToolStripMenuItem item = row as ToolStripMenuItem;
                    if (item == null) continue;
                    if (Equals(item.Tag, "savers:all")) OptionSwitch(panel, item, ref y, saver);
                    if ((item.Tag as string ?? "").StartsWith("after:", StringComparison.Ordinal)) waits.Add(item);
                }
                if (waits.Count > 1) OptionSteps(panel, "After", waits, ref y, saver);
            }

            // Group steps by the parent as well as the label. Each screensaver has its own Size and Speed.
            List<ToolStripMenuItem> parents = new List<ToolStripMenuItem>();
            foreach (ToolStripMenuItem item in items)
            {
                ToolStripMenuItem parent = item.OwnerItem as ToolStripMenuItem;
                if (!parents.Contains(parent)) parents.Add(parent);
            }
            foreach (ToolStripMenuItem parent in parents)
            {
                bool look = parent != null && saver != null && parent.OwnerItem == saver;
                if (look) OptionSwitch(panel, parent, ref y, saver);
                string group = look || items.Contains(parent) ? parent.Text : null;
                HashSet<string> shown = new HashSet<string>(StringComparer.Ordinal);
                foreach (ToolStripMenuItem item in items)
                {
                    if (item.OwnerItem != parent) continue;
                    string label = ToggleSheet.SliderOf(item);
                    if (label == null) OptionSwitch(panel, item, ref y, null);
                    else if (shown.Add(label))
                        OptionSteps(panel, label, items.FindAll(one => one.OwnerItem == parent && ToggleSheet.SliderOf(one) == label), ref y, null, group);
                }
            }
            if (id == "neoni" || id == "neoni-house" || id == "tamagotchi")
            {
                Label rates = Caption("Need rates", 28 + Column, y + 4, Font, White);
                panel.Offsets[rates] = rates.Top;
                y += Row;
                string[] steps = new string[Companion.PetRates.Most];
                for (int i = 0; i < steps.Length; i++) steps[i] = (i + 1) + "x";
                for (int i = 0; i < Companion.PetRates.Needs.Length; i++)
                {
                    int need = i;
                    Slider rate = OptionSlider(panel, Companion.PetRates.Needs[i], steps, ref y,
                        delegate { return neonApp.PetRate(need) - 1; }, delegate(int at) { neonApp.SetPetRate(need, at + 1); });
                    ExactTip(rate, "How much her " + Companion.PetRates.Needs[i].ToLowerInvariant() + " rises each time it is cared for. 1x is normal; 10x fills it ten times as fast.");
                }
            }
            panel.Span = y - 6 + panelGap;
            SyncModOptions();
            InstallModPanel(panel, laid, priorOrder);
        }

#if CHECKS
        internal bool HasInlineOptions(string mod)
        {
            foreach (Control row in hints.Keys)
                if (row.IsDisposed) throw new Exception("Help kept a removed Settings row");
            foreach (Control row in foldWatched)
                if (row.IsDisposed || !panelOf.ContainsKey(row)) throw new Exception("Folding kept a removed Settings row");
            foreach (Control row in inlineOptions.Keys)
                if (panelOf[row].Mod == "options/" + mod) return true;
            return false;
        }

        internal void CheckInlineOptions(string mod, string output)
        {
            bool was = paged, shown = Visible;
            FormWindowState state = WindowState;
            try
            {
                WindowState = FormWindowState.Normal;
                if (!Visible) Show();
                ShowSettings(true);
                Application.DoEvents();
                List<Control> options = new List<Control>();
                foreach (Control row in inlineOptions.Keys)
                    if (panelOf[row].Mod == "options/" + mod) options.Add(row);
                if (options.Count == 0) throw new Exception("Missing Settings panel for " + mod);
                foreach (Control option in options)
                {
                    SettingHint hint;
                    if (!hints.TryGetValue(option, out hint) || hint.Topic.File != "MainframeModOptions.cs")
                        throw new Exception("Missing Settings help for " + option.AccessibleName);
                    CheckHintText(hint);
                }
                options.Sort((a,b) => a.Top.CompareTo(b.Top));
                for (int i = 1; i < options.Count; i++)
                    if (options[i].Top < options[i-1].Bottom) throw new Exception("Overlapping mod settings for " + mod);
                Control first = options[0];
                GoToSetting(first);
                ScrollPage(Math.Max(0, StackTop(first) - 110));
                Application.DoEvents();
                using (Bitmap shot = new Bitmap(ClientSize.Width, ClientSize.Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    shot.Save(System.IO.Path.Combine(output, "settings-" + mod + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                if (mod == "neoni" || mod == "neoni-house")
                {
                    foreach (string name in Companion.PetRates.Needs)
                        if (!options.Exists(c => c is Slider && c.AccessibleName == name)) throw new Exception("Missing rate " + name);
                    Slider energy = (Slider)options.Find(c => c.AccessibleName == "Energy");
                    int rate = neonApp.PetRate(0);
                    try
                    {
                        energy.Slide(rate == 1 ? 1 : 0);
                        if (neonApp.PetRate(0) == rate) throw new Exception("Energy rate did not change");
                    }
                    finally { energy.Slide(rate - 1); }
                }
                if (mod == "act-hooks")
                {
                    Toggle toggle = (Toggle)options.Find(c => c.AccessibleName == "Owl switch");
                    Slider step = (Slider)options.Find(c => c.AccessibleName == "Owl size");
                    if (toggle == null || step == null || toggle.Checked || !FindSettings("Owl size").Contains(step))
                        throw new Exception("Settings missed the mod switch, its latest value or its searchable slider");
                    toggle.Checked = true;
                    step.Slide(1);
                }
                if (mod == "screensaver" && (options.FindAll(c => c.AccessibleName.EndsWith(" Size")).Count != 4 ||
                    FindSettings("Rain size").Count != 1 || !options.Exists(c => c.AccessibleName == "Rain Density") || !options.Exists(c => c.AccessibleName == "After")))
                    throw new Exception("Missing screensaver controls");
            }
            finally { ShowSettings(was); if (!shown) Hide(); WindowState = state; }
        }
#endif

        private void OptionSwitch(Panel panel, ToolStripMenuItem item, ref int y, ToolStripMenuItem refresh)
        {
            Toggle toggle = new Toggle { Text = item.Text, AccessibleName = item.Text, Font = Font,
                Bounds = new Rectangle(28 + Column, y, 328, 22) };
            Controls.Add(toggle);
            string topic = panel.Mod == "options/" + Companion.SaverModId ? (Equals(item.Tag, "savers:all") ? "Screensavers" : "Look") : "Switch";
            Explain(toggle, topic, "MainframeModOptions.cs", null, toggle.AccessibleName);
            // The switch's own tip, as Toggles shows it, over the line every mod switch shares.
            string own = ToggleSheet.TipFor(item.Text);
            if (own == null && !string.IsNullOrEmpty(item.ToolTipText) && item.ToolTipText.Length > 20) own = item.ToolTipText;
            ExactTip(toggle, own);
            panel.Offsets[toggle] = y;
            y += Row;
            inlineOptions[toggle] = delegate
            {
                if (refresh != null && refreshedMenus.Add(refresh)) ToggleSheet.Tick(refresh);
                toggle.Enabled = !item.IsDisposed && item.Enabled;
                if (toggle.Enabled) toggle.Checked = item.Checked;
            };
            toggle.CheckedChanged += delegate
            {
                if (readingOptions || item.IsDisposed || toggle.Checked == item.Checked) return;
                item.PerformClick();
                SyncModOptions();
            };
        }

        private void OptionSteps(Panel panel, string label, List<ToolStripMenuItem> items, ref int y, ToolStripMenuItem refresh, string group = null)
        {
            string[] steps = items.ConvertAll(item => refresh == null ? item.Text : item.Text.Replace("After ", "")).ToArray();
            OptionSlider(panel, label, steps, ref y, delegate
            {
                if (refresh != null && refreshedMenus.Add(refresh)) ToggleSheet.Tick(refresh);
                return Math.Max(0, items.FindIndex(item => item.Checked));
            }, delegate(int at) { if (!items[at].IsDisposed) items[at].PerformClick(); }, group);
        }

        private static readonly string[] SaverSliderTopics = { "After", "See through", "Size", "Speed", "Flashing", "Density" };

        private Slider OptionSlider(Panel panel, string label, string[] steps, ref int y, Func<int> get, Action<int> set, string group = null)
        {
            int indent = string.IsNullOrEmpty(group) ? 0 : 14;
            Note name = new Note { Text = label, Font = Font, ForeColor = Rose, AutoSize = false, AutoEllipsis = true,
                Bounds = new Rectangle(Column + 28 + indent, y + 2, ValueAt - 34 - indent, 20), Flush = true };
            Slider slider = new Slider(steps) { Font = Type(9.5f), AccessibleName = indent == 0 ? label : group + " " + label,
                Bounds = new Rectangle(Column + ValueAt, y, ValueWide, 22) };
            Controls.Add(name);
            Controls.Add(slider);
            string topic = panel.Mod == "options/" + Companion.SaverModId && Array.IndexOf(SaverSliderTopics, label) >= 0 ? label : "Slider";
            Explain(slider, topic, "MainframeModOptions.cs", name, slider.AccessibleName);
            panel.Offsets[name] = name.Top;
            panel.Offsets[slider] = y;
            y += Row;
            inlineOptions[slider] = delegate { int at = get(); if (slider.Value != at) slider.Value = at; };
            slider.Released += delegate { if (!readingOptions) { set(slider.Value); SyncModOptions(); } };
            return slider;
        }
    }
}
