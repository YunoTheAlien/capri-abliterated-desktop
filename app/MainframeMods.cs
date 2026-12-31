using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        private const int MostModRows = 12, ModRowTop = 332, ModRowHeight = 62, ModsBelow = 130, PagingTall = 42, ColoursGap = 10;
        private readonly List<KeyValuePair<Control, int>> modLeft = new List<KeyValuePair<Control, int>>();
        private readonly Label[] modNames = new Label[MostModRows], modAbouts = new Label[MostModRows];
        private readonly Key[] modSwitches = new Key[MostModRows], modCogs = new Key[MostModRows], modRemoves = new Key[MostModRows], modPublishes = new Key[MostModRows], modOptions = new Key[MostModRows];
        // What sits under the rows (paging, COLORS and its keys), by how far below a list of four rows it was built.
        private readonly List<KeyValuePair<Control, int>> modBelow = new List<KeyValuePair<Control, int>>(), modPaging = new List<KeyValuePair<Control, int>>();
        private Key modColourReset;

        // As many rows as the page's height holds under INSTALLED, with paging and COLORS straight under the last one, so
        // the extra space is used; never fewer than four.
        private int ModRows { get { return Math.Max(4, Math.Min(MostModRows, (MainTall(expanded) - ModsBelow - ModRowTop) / ModRowHeight)); } }

        // Paging under the rows, and COLORS under that clear of its keys, at the scale she is drawn. With fewer mods than a
        // page holds, COLORS comes up under the last one, with no empty rows between.
        private void PlaceModRows()
        {
            int total = modShown == null ? 0 : modShown.Count;
            bool pages = total > ModRows;
            int under = ModRowTop + ModRowHeight * (pages ? ModRows : Math.Max(1, total));
            foreach (KeyValuePair<Control, int> entry in modPaging) entry.Key.Top = Scaled(under + entry.Value);
            foreach (KeyValuePair<Control, int> entry in modBelow) entry.Key.Top = Scaled(under + (pages ? PagingTall : ColoursGap) + entry.Value);
        }
        private Key modsKey, modBack, modNext, modBrowse, modMake, modImport, modFolder;
        private Head modListHead, modColoursHead;
        private Toggle untestedSwitch;

        // Her own OFF/ON switch and key for a mod's panel (Ui.Switch, Ui.Button), in her colours and font, the column's width.
        // A change or click that throws goes to the mod's failures, never to her.
        internal Control ModSwitch(string text, bool on, Action<bool> changed, Action<Exception> failed)
        {
            Toggle toggle = new Toggle { Text = text, Font = Font, Checked = on, Size = new Size(328, 22) };
            toggle.AccessibleName = text;
            toggle.CheckedChanged += delegate
            {
                if (changed == null) return;
                try { changed(toggle.Checked); }
                catch (Exception error) { failed(error); }
            };
            return toggle;
        }

        internal Control ModButton(string text, Action clicked, Action<Exception> failed)
        {
            Key key = new Key { Text = text, Font = strong, Size = new Size(328, 22) };
            key.AccessibleName = text;
            key.Click += delegate
            {
                if (clicked == null) return;
                try { clicked(); }
                catch (Exception error) { failed(error); }
            };
            return key;
        }
        private Label modStatus, modEmpty, modNoMatch, modPage;
        // At rest the status box says this, and goes back to it when a message ends.
        internal const string StatusOk = "[STATUS:OK]";
        // Mods or Plug-ins: which kind INSTALLED lists, the picked one lit.
        private Key modsPick, pluginsPick;
        private readonly Clock.Ticker modStatusTimer = new Clock.Ticker("mods status");
        private Entry modSearch;
        private List<Mod> modShown = new List<Mod>();
        private bool modded;
        private int modFirst;

        internal void ModsCaughtUp() { neonApp.ModList.UnknownAsk = AskUnknown; }

        private void BuildMods()
        {
            ModAsk = AskToRun;
            // Built before her mods are read while she loads: the ask is handed over again once they are (ModsCaughtUp).
            if (neonApp.ModList != null) neonApp.ModList.UnknownAsk = AskUnknown;
            PluginAsk = AskToTakePlugin;
            DataAsk = AskDropData;
            Security.Moved = delegate { try { if (!IsDisposed) BeginInvoke((MethodInvoker)CogTurned); } catch (InvalidOperationException) { } };
            int first = Controls.Count;
            Section("MODS >", 0, 58);
            Key import = Make("Import mod", 28, 80, 100, 28, delegate { ImportMod(); });
            import.Accent = Cyan;
            import.Loud = true;
            modBrowse = Make("Browse mods", 134, 80, 100, 28, delegate { BrowseMods(); });
            Key folder = Make("Mods folder", 240, 80, 116, 28, delegate { OpenModsFolder(); });
            Explain(import, "Import mod", "MainframeMods.cs");
            Explain(modBrowse, "Browse mods", "MainframeMods.cs");
            Explain(folder, "Open mods folder", "MainframeMods.cs");
            modImport = import;
            modFolder = folder;
            modMake = Make("Mod maker", 28, 114, 328, 28, delegate { MakeMod(); });
            modMake.AccessibleName = "Mod maker: the mod helper and Conflicts";
            Explain(modMake, "Mod maker", "MainframeMods.cs");
            untestedSwitch = Switch("Load untested mods", 0, 145, delegate { if (!syncing) UntestedChanged(); });
            Explain(untestedSwitch, "Load untested mods", "MainframeMods.cs");
            // The status box, Toggles' own: [STATUS:OK] at rest, a message in it while one shows.
            modStatus = StatusBox(StatusOk, Font, new Rectangle(28, 176, 328, 36));
            Controls.Add(modStatus);
            modStatusTimer.Tick += delegate { modStatusTimer.Stop(); StatusAtRest(); };
            FormClosed += delegate { modStatusTimer.Stop(); modStatusTimer.Dispose(); };
            // A long import error, like a compiler's, is cut to two lines here, and hovering it shows the whole thing.
            ((Note)modStatus).Hovers = true;
            // Mod names can hold an &, like Dice & Decider, so it isn't read as a shortcut key.
            modStatus.UseMnemonic = false;
            // One divider under the status box, the pair under it, then INSTALLED, which never changes, without a second line.
            Head divider = Section("", 0, 228);
            divider.RuleOnly = true;
            divider.AutoSize = false;
            divider.Size = new Size(1, 1);
            modsPick = Make("Mods", 28, 230, 161, 28, delegate { PickPlugins(false); });
            pluginsPick = Make("Plug-ins", 195, 230, 161, 28, delegate { PickPlugins(true); });
            Explain(modsPick, "Show mods", "MainframeMods.cs");
            Explain(pluginsPick, "Show plug-ins", "MainframeMods.cs");
            modListHead = Section("INSTALLED >", 0, 274);
            modListHead.Unruled = true;
            modSearch = Input(28, 298, 222, 26);
            modSearch.Cue = "Search by name or author";
            modSearch.Box.AccessibleName = "Search your installed mods";
            Explain(modSearch, "Search installed mods", "MainframeMods.cs", null, "Search installed mods");
            modSearch.Box.TextChanged += delegate { modFirst = 0; FillMods(); };
            modUpdate = Make("Update mods", 256, 298, 100, 26, delegate { UpdateMods(); });
            modUpdate.AccessibleName = "Update your installed mods from the mods directory";
            modUpdateUsual = modUpdate.Accent;
            Explain(modUpdate, "Update mods", "MainframeMods.cs", null, "Update mods");
            modEmpty = ModLabel("No mods yet. Import a " + Mods.Extension + " file.", 28, ModRowTop, 328, 20, Font, Faint);
            modNoMatch = ModLabel("No mods match.", 28, ModRowTop, 328, 20, Font, Faint);
            for (int i = 0; i < MostModRows; i++)
            {
                int row = i, top = ModRowTop + ModRowHeight * i;
                modNames[i] = ModLabel("", 28, top + 3, 168, 20, Type(10f, true), White);
                // Every row's cog in the same place, left of On, drawn like the Mainframe's lock: what that mod, skin or plug-in
                // may do at each SECURITY level.
                modCogs[i] = Make("", 200, top, 26, 22, delegate { OpenCog(row); });
                modSwitches[i] = Make("On", 232, top, 52, 22, delegate { SwitchMod(row); });
                modCogs[i].Glyph = 5;
                Explain(modCogs[i], "Mod settings", "MainframePlugins.cs", null, "Security overrides");
                modRemoves[i] = Make("Remove", 290, top, 66, 22, delegate { RemoveMod(row); });
                modAbouts[i] = ModLabel("", 28, top + 26, 256, 30, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                Explain(modSwitches[i], "Mod switch", "MainframeMods.cs", null, "On / Off");
                Explain(modRemoves[i], "Remove", "MainframeMods.cs");
                modPublishes[i] = Make("Publish", 290, top + 28, 66, 22, delegate { PublishMod(row); });
                Explain(modPublishes[i], "Publish mod", "MainframeMods.cs");
                modOptions[i] = Make("Options", 214, top + 28, 70, 22, delegate { OpenModOptions(row); });
                Explain(modOptions[i], "Mod options", "MainframeMods.cs");
            }
            int pagingFrom = Controls.Count, rowsEnd = ModRowTop + ModRowHeight * 4;
            modBack = Make("Back", 28, rowsEnd, 60, 22, delegate { modFirst -= ModRows; FillMods(); });
            modPage = ModLabel("", 96, rowsEnd + 3, 192, 18, Font, Faint);
            modPage.TextAlign = ContentAlignment.MiddleCenter;
            Explain(modBack, "Mod pages", "MainframeMods.cs");
            modNext = Make("Next", 296, rowsEnd, 60, 22, delegate { modFirst += ModRows; FillMods(); });
            Explain(modNext, "Mod pages", "MainframeMods.cs");
            for (int i = pagingFrom; i < Controls.Count; i++) modPaging.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Top - rowsEnd));
            // Her art's colours are the CAPRI fold in Custom colours, so one key here opens it.
            int belowFrom = Controls.Count, coloursTop = rowsEnd + PagingTall;
            modColoursHead = Section("COLORS >", 0, coloursTop);
            int colourRow = coloursTop + 24;
            Key colours = Make("Custom colours", 28, colourRow, 328, 26, delegate { OpenColours(); });
            colours.AccessibleName = "Open Custom colours, her own colours at the top";
            Explain(colours, "Her colors", "MainframeMods.cs", null, "Her colors");
            Key colourReset = Make("Reset colors", 28, colourRow + 32, 160, 24, delegate { ResetColours(); });
            Explain(colourReset, "Reset colors", "MainframeMods.cs");
            modColourReset = colourReset;
            for (int i = belowFrom; i < Controls.Count; i++) modBelow.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Top - coloursTop));
            for (int i = first; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                modLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                control.Left += Far;
                Reachable(control, false);
            }
        }

        private Label ModLabel(string text, int x, int y, int width, int height, Font font, Color colour)
        {
            Label label = Caption(text, x, y, font, colour);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.Size = new Size(width, height);
            return label;
        }

        internal bool ModsShown { get { return modded; } }

        // Where a skin that's on sits in her stack, said plainly.
        private string Stacked(Mod mod)
        {
            List<Mod> stack = neonApp.ModList.SkinStack;
            int at = stack.IndexOf(mod);
            // A model pack on and not worn is offered: picked from Models or the Wearables tab.
            if (at < 0 && mod.On && !mod.File.Accessory) return mod.File.Name + " is on, in Models.";
            if (at < 0) return mod.File.Name + " is off.";
            if (stack.Count == 1) return mod.File.Name + " is on.";
            if (at == 0) return mod.File.Name + " is on, at the bottom, under " + stack[1].File.Name + (stack.Count > 2 ? " and " + (stack.Count - 2) + " more." : ".");
            return mod.File.Name + " is on, on top of " + stack[at - 1].File.Name + (at > 1 ? " and " + (at - 1) + " more." : ".");
        }

        private void CheckModsKey()
        {
            ShowSetupPage(false);
            if (advancedKey.Left < Far || more.Left != Scaled(152) || more.Text != "Settings" || modsKey.Left != Scaled(218) || modsKey.Top != more.Top || modsKey.Left < more.Right || modsKey.Right > minimize.Left || close.Right > ClientSize.Width)
                throw new Exception("The front page's bar isn't MAINFRAME, Settings, Mods, minimise and close.");
            try
            {
                foreach (bool fallback in new[] { false, true })
                {
                    LayoutScale(96, 100, fallback);
                    foreach (bool page in new[] { false, true })
                    {
                        ShowMods(page);
                        string crowded = TextFits() ?? Overlap();
                        if (crowded != null) throw new Exception("The Mods page or key overlaps" + (fallback ? " on the fallback font: " : ": ") + crowded);
                    }
                    ShowSettings(false);
                    if (more.Text != "Back") throw new Exception("Settings lost Back while Mods was open.");
                    more.PerformClick();
                    if (modded || paged || more.Text != "Settings") throw new Exception("Back did not leave Mods.");
                }
            }
            finally { LayoutScale(0, 0); ShowMods(false); }
        }

        internal void ShowMods(bool on)
        {
            SwipeEnd();
            DismissHint();
            if (on && paged) ShowSettings(false);
            if (on) setuped = false;
            modded = on;
            Retitle();
            Place();
            ReachMain();
            foreach (KeyValuePair<Control, int> entry in modLeft) Reachable(entry.Key, on);
            Reachable(modsKey, !on);
            if (Hidden(ActiveControl) || (on && ActiveControl == modsKey)) more.Focus();
            if (on) FillMods();
            Arrange(expanded);
        }

        // Load untested mods, as her settings have it.
        internal bool UntestedOn { get { return untestedSwitch != null && untestedSwitch.Checked; } }

        // Kept in her settings. Off switches off the running code mods off the checked list there and then.
        private void UntestedChanged()
        {
            neonApp.SetUntested(untestedSwitch.Checked);
            List<string> off = untestedSwitch.Checked ? new List<string>() : neonApp.ModList.UncheckedOffNow();
            FillMods();
            if (untestedSwitch.Checked) ModSays("Load untested mods is on. A mod off DesktopNeon's checked list stays off until you turn it on in its row, and it asks first.", false);
            else if (off.Count > 0) ModSays("Switched off, not on DesktopNeon's checked list: " + string.Join(", ", off.ToArray()) + ".", false);
        }

        // For checks: the switch flipped as a click would.
        internal void TurnUntested(bool on) { untestedSwitch.Checked = on; }

        // For checks: the MODS section with the switch, at 100, 150 and 200%.
        internal List<string> PictureUntested(string folder)
        {
            List<string> shots = new List<string>();
            FormWindowState stateWas = WindowState;
            try
            {
                if (!Visible) Show();
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                foreach (int percent in new[] { 100, 150, 200 })
                {
                    LayoutScale(96, percent, false);
                    ShowMods(true);
                    FillMods();
                    Application.DoEvents();
                    string crowded = TextFits() ?? Overlap();
                    if (crowded != null) throw new Exception("Mods > MODS is crowded at " + percent + "%: " + crowded);
                    string placed = ModsPlaced(percent);
                    if (placed != null) throw new Exception(placed);
                    string file = Path.Combine(folder, "untested-" + percent + ".png");
                    using (Bitmap picture = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                    {
                        DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                        picture.Save(file, ImageFormat.Png);
                    }
                    shots.Add(Path.GetFileName(file));
                }
            }
            finally
            {
                LayoutScale(0, 0);
                ShowMods(false);
                if (WindowState != stateWas) WindowState = stateWas;
            }
            return shots;
        }

        // For checks: Make a mod spans the three keys above it, COLORS sits under the last row shown with the paging keys
        // clear of its line, and Reset colors fits; with no mods shown too. Null when it's right, else what isn't.
        private string ModsPlaced(int percent)
        {
            string searchWas = modSearch.Box.Text;
            try
            {
                foreach (bool none in new[] { false, true })
                {
                    if (none) { modSearch.Box.Text = "no mod is called this " + Guid.NewGuid().ToString("N"); FillMods(); Application.DoEvents(); }
                    string at = percent + "%" + (none ? " with no mods shown" : "") + ": ";
                    // LayoutItem scales the parked edges before Place restores each left. Fractional zoom can shift the right edge by one pixel.
                    if (modMake.Left != modImport.Left || Math.Abs(modMake.Right - modFolder.Right) > 1 || modMake.Top < modImport.Bottom || untestedSwitch.Top < modMake.Bottom)
                        return "Mod maker doesn't span Import mod to Mods folder between them and the switch at " + at + modMake.Bounds + ", import " + modImport.Bounds + ", folder " + modFolder.Bounds + ", switch " + untestedSwitch.Bounds;
                    int lastRow = modEmpty.Visible ? modEmpty.Bottom : modNoMatch.Visible ? modNoMatch.Bottom : modListHead.Bottom;
                    for (int i = 0; i < MostModRows; i++) if (modAbouts[i].Visible) lastRow = Math.Max(lastRow, Math.Max(modAbouts[i].Bottom, modPublishes[i].Bottom));
                    if (modBack.Visible)
                    {
                        if (modBack.Top < lastRow || modColoursHead.Top - modBack.Bottom < Scaled(16)) return "The paging keys touch the rows or COLORS at " + at + "back " + modBack.Bounds + ", COLORS " + modColoursHead.Top;
                        int left = ClientSize.Height - modColourReset.Bottom;
                        if (left > Scaled(ModRowHeight + 24) && ModRows < MostModRows) return "Mods pages without using its height at " + at + left + " px left under Reset colors";
                    }
                    else if (modColoursHead.Top < lastRow || modColoursHead.Top - lastRow > Scaled(ModRowHeight + ColoursGap))
                        return "COLORS isn't straight under the last row shown at " + at + "last row ends " + lastRow + ", COLORS " + modColoursHead.Top;
                    if (modColourReset.Bottom > ClientSize.Height) return "Reset colors is cut off at " + at + modColourReset.Bottom + " in " + ClientSize.Height;
                }
                return null;
            }
            finally { modSearch.Box.Text = searchWas; FillMods(); }
        }

        // What a mod's row on the Mods page says about it, for the checks; null when it isn't shown.
        internal string ModRowAbout(string id)
        {
            int row = ModRowOf(id);
            return row >= 0 && modAbouts[row].Visible ? modAbouts[row].Text : null;
        }

        // Software, listed under Plug-ins: a plug-in, or a mod of kind app. Every other mod is under Mods.
        private static bool Software(Mod mod) { return mod.Plugin != null || mod.File.App; }

        // A mod's row brought onto the page shown, or -1 when it isn't installed.
        private int ModRowOf(string id)
        {
            Mod found = Installed().Find(mod => mod.File.Id == id);
            if (found == null) return -1;
            if (neonApp.ModsPlugins != Software(found)) neonApp.ModsPlugins = Software(found);
            int at = Installed().FindAll(mod => Software(mod) == neonApp.ModsPlugins).FindIndex(mod => mod.File.Id == id);
            modSearch.Box.Text = "";
            modFirst = at / ModRows * ModRows;
            FillMods();
            int row = modShown.FindIndex(mod => mod.File.Id == id) - modFirst;
            return row >= 0 && row < ModRows ? row : -1;
        }

        // Its switch pressed, for the checks.
        internal bool SwitchModRow(string id) { int row = ModRowOf(id); return row >= 0 && SwitchMod(row); }

        internal void FillMods()
        {
            if (untestedSwitch != null && untestedSwitch.Checked != neonApp.UntestedMods)
            {
                bool was = syncing;
                syncing = true;
                untestedSwitch.Checked = neonApp.UntestedMods;
                syncing = was;
            }
            bool plugins = neonApp.ModsPlugins;
            ShowPick(plugins);
            List<Mod> installed = Installed(false).FindAll(mod => Software(mod) == plugins);
            List<Mod> mods = ShownMods(installed, modSearch.Box.Text);
            modEmpty.Text = plugins ? "No plug-ins yet. Import one with Import mod." : "No mods yet. Import a " + Mods.Extension + " file.";
            modUpdate.Visible = !plugins;
            modShown = mods;
            int total = mods.Count, pageSize = ModRows;
            modFirst = Math.Max(0, Math.Min(modFirst, (Math.Max(0, total - 1) / pageSize) * pageSize));
            PlaceModRows();
            modEmpty.Visible = installed.Count == 0;
            modNoMatch.Visible = total == 0 && !modEmpty.Visible;
            // Why a mod was switched off for breaking her, said on its own row until it is turned back on.
            Dictionary<string, string> switchedOff = ModGuard.Reasons();
            for (int i = 0; i < MostModRows; i++)
            {
                Mod mod = i < pageSize && modFirst + i < mods.Count ? mods[modFirst + i] : null;
                modNames[i].Visible = modAbouts[i].Visible = modSwitches[i].Visible = modCogs[i].Visible = modRemoves[i].Visible = modPublishes[i].Visible = mod != null;
                bool options = mod != null && mod.Code && mod.On && neonApp.HasModOptions(mod.File.Id);
                modOptions[i].Visible = options;
                modAbouts[i].Width = Scaled(options ? 180 : 256);
                if (mod == null) continue;
                modCogs[i].AccessibleName = "Open " + (mod.File.Name ?? mod.File.Id) + "'s security overrides";
                if (mod.Plugin != null)
                {
                    // A plug-in isn't published from here: its name, what it is, its switch, its cog and Remove.
                    modPublishes[i].Visible = false;
                    modSwitches[i].Text = mod.On ? "On" : "Off";
                    modSwitches[i].Accent = mod.On ? Cyan : Rose;
                    modSwitches[i].AccessibleName = (mod.On ? "Turn off " : "Turn on ") + mod.File.Name;
                    modSwitches[i].Invalidate();
                    modNames[i].Text = mod.File.Name + (string.IsNullOrEmpty(mod.File.Version) ? "" : " v" + mod.File.Version);
                    modNames[i].ForeColor = mod.Changed ? Rose : mod.On ? White : Faint;
                    modAbouts[i].Text = PluginAbout(mod.Plugin, Plugins.ToolsOf(mod.Plugin.Id).Count, Plugins.Trouble(mod.Plugin.Id));
                    modAbouts[i].ForeColor = mod.Changed ? Rose : Faint;
                    modRemoves[i].AccessibleName = "Remove " + mod.File.Name;
                    continue;
                }
                modOptions[i].AccessibleName = "Open " + mod.File.Name + "'s options";
                modNames[i].Text = mod.File.Name + (string.IsNullOrEmpty(mod.File.Version) ? "" : " v" + mod.File.Version);
                modNames[i].ForeColor = mod.On ? White : Faint;
                modAbouts[i].Text = ((mod.Changed ? "CHANGED, approve it again. " : mod.Code ? (mod.File.Checked ? "CHECKED BY DESKTOPNEON'S MAKERS, NOT A PROMISE IT'S SAFE. " : "") + "RUNS CODE" + (mod.File.Reaches.Length == 0 ? ". " : ": " + string.Join(", ", mod.File.Reaches) + ". ") : mod.Skin ? (mod.On && neonApp.ModList.SkinStack.Count > 1 ? (mod.File.Wearable ? "WEARABLE" : "MODEL PACK") + ", LAYER " + (neonApp.ModList.SkinStack.IndexOf(mod) + 1) + " OF " + neonApp.ModList.SkinStack.Count + ". " : mod.File.Wearable ? "WEARABLE. " : "MODEL PACK. ") : mod.Skill ? "SKILL. " : "") + (string.IsNullOrEmpty(mod.File.Author) || mod.File.Author == "Capri" ? "" : "by " + mod.File.Author + ". ") + (mod.File.Description ?? "") + (mod.Code || mod.File.WakeNames.Length == 0 ? "" : " Names: " + string.Join(", ", mod.File.WakeNames)) + (mod.Skill && mod.File.Games.Length > 0 ? " For " + mod.File.Games[0] + "." : "") + (mod.File.Colours ? " Has custom colours." : "") + PackHolds(mod)).Trim();
                modAbouts[i].ForeColor = mod.Changed ? Rose : Faint;
                if (mod.Code && mod.On && Mods.StoppedHere(mod.File.Id))
                {
                    modAbouts[i].Text = "STOPPED AT THIS SECURITY LEVEL BY ITS COG. " + modAbouts[i].Text;
                    modAbouts[i].ForeColor = Rose;
                }
                string switchedWhy;
                if (!mod.On && switchedOff.TryGetValue(mod.File.Id, out switchedWhy))
                {
                    modAbouts[i].Text = "SWITCHED OFF: " + switchedWhy + ". " + modAbouts[i].Text;
                    modAbouts[i].ForeColor = Rose;
                }
                // The app it plugs into, and that it waits while that app is missing or off.
                if (mod.File.PlugsInto != null)
                {
                    Tool app = neonApp.AppNamed(mod.File.PlugsInto);
                    string named = (app != null ? app.Short : mod.File.PlugsInto).ToUpperInvariant();
                    bool waits = mod.On && neonApp.AppAbsent(mod.File.PlugsInto) != null;
                    modAbouts[i].Text = (waits ? "WAITS FOR " : "PLUGS INTO ") + named + ". " + modAbouts[i].Text;
                    if (waits) modAbouts[i].ForeColor = Rose;
                }
                modSwitches[i].Text = mod.On ? "On" : "Off";
                modSwitches[i].Accent = mod.On ? Cyan : Rose;
                modSwitches[i].AccessibleName = (mod.On ? "Turn off " : "Turn on ") + mod.File.Name;
                modRemoves[i].AccessibleName = "Remove " + mod.File.Name;
                modPublishes[i].AccessibleName = "Publish " + mod.File.Name + " to the mods directory";
                modSwitches[i].Invalidate();
            }
            bool pages = total > pageSize;
            modBack.Visible = modNext.Visible = modPage.Visible = pages;
            modBack.Enabled = modFirst > 0;
            modNext.Enabled = modFirst + pageSize < total;
            modPage.Text = PageText(modFirst, total, pageSize);
            if (neonApp.ModList.Problems.Count > 0) ModSays("Skipped " + neonApp.ModList.Problems[0], true);
            // Rows hidden or moved up leave their old places to be painted again, with the footer that came up.
            Repaint();
        }

        private static List<Mod> ShownMods(List<Mod> mods, string search)
        {
            string[] words = (search ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return mods.FindAll(delegate(Mod mod)
            {
                string named = (mod.File.Name ?? "") + " " + (mod.File.Author ?? "");
                foreach (string word in words) if (named.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            });
        }

        private void ModSays(string text, bool problem)
        {
            modStatusTimer.Stop();
            if (string.IsNullOrEmpty(text)) { StatusAtRest(); return; }
            modStatus.Text = text;
            modStatus.ForeColor = problem ? Rose : Cyan;
            modStatus.Invalidate();
            {
                modStatusTimer.Interval = problem ? 10000 : 5000;
                modStatusTimer.Start();
            }
        }

        // For checks: the status box at rest, with a message and back; the pick kept in her saved settings. Null when right.
#if CHECKS
        internal string StatusAndPickCheck(Func<bool> savedPick)
        {
            bool pickWas = neonApp.ModsPlugins;
            try
            {
                ModSays("", false);
                bool rest = modStatus.Text == StatusOk && modStatus.ForeColor == DeepEdge;
                ModSays("Smoke said something.", false);
                bool said = modStatus.Text == "Smoke said something." && modStatus.ForeColor == Cyan;
                ModSays("Smoke went wrong.", true);
                bool wrong = modStatus.ForeColor == Rose;
                StatusAtRest();
                bool back = modStatus.Text == StatusOk && modStatus.ForeColor == DeepEdge;
                PickPlugins(true);
                bool keptPlugins = savedPick() && pluginsPick.Accent == Cyan && modsPick.Accent == Rose;
                PickPlugins(false);
                bool keptMods = !savedPick() && modsPick.Accent == Cyan;
                if (!rest || !said || !wrong || !back) return "The status box went wrong: at rest " + rest + ", a message " + said + ", a problem " + wrong + ", back at rest " + back;
                if (!keptPlugins || !keptMods) return "The Mods / Plug-ins pick wasn't kept in her saved settings or lit: plug-ins " + keptPlugins + ", mods " + keptMods;
                return null;
            }
            finally { neonApp.ModsPlugins = pickWas; StatusAtRest(); }
        }
#endif

        private void StatusAtRest()
        {
            modStatus.Text = StatusOk;
            modStatus.ForeColor = DeepEdge;
            modStatus.Invalidate();
        }

        // Mods or Plug-ins under INSTALLED, kept with her settings; the search and the page start over.
#if CHECKS
        // Every control a swap moved or hid has its old place painted again (Mods / Plug-ins, front page to Mods, Settings
        // scrolled), counted from what the window paints, since a picture redraws everything. Null when right.
        internal string LeftoversCheck()
        {
            List<string> wrong = new List<string>();
            Func<string, Action, string> swap = delegate(string named, Action act)
            {
                Dictionary<Control, Rectangle> before = new Dictionary<Control, Rectangle>();
                foreach (Control one in Controls) if (one.Visible && ClientRectangle.IntersectsWith(one.Bounds)) before[one] = one.Bounds;
                Application.DoEvents();
                Update();
                Painted = Rectangle.Empty;
                act();
                Application.DoEvents();
                Update();
                foreach (KeyValuePair<Control, Rectangle> was in before)
                {
                    bool moved = !was.Key.Visible || was.Key.Bounds != was.Value;
                    Rectangle seen = Rectangle.Intersect(was.Value, ClientRectangle);
                    if (moved && !seen.IsEmpty && !Painted.Contains(seen)) return named + " left " + (was.Key.Text.Length > 0 ? was.Key.Text : was.Key.GetType().Name) + "'s old place " + seen + " unpainted (painted " + Painted + ")";
                }
                return null;
            };
            bool pickWas = neonApp.ModsPlugins;
            try
            {
                Show();
                ShowMods(false);
                ShowSettings(false);
                string one = swap("the front page to Mods", delegate { ShowMods(true); });
                if (one != null) wrong.Add(one);
                PickPlugins(false);
                one = swap("Mods to Plug-ins", delegate { PickPlugins(true); });
                if (one != null) wrong.Add(one);
                one = swap("Plug-ins to Mods", delegate { PickPlugins(false); });
                if (one != null) wrong.Add(one);
                ShowMods(false);
                ShowSettings(true);
                one = swap("Settings scrolled", delegate { Wheel(-3); });
                if (one != null) wrong.Add(one);
            }
            finally { neonApp.ModsPlugins = pickWas; ShowSettings(false); ShowMods(false); }
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }
#endif

        private void PickPlugins(bool plugins)
        {
            if (neonApp.ModsPlugins != plugins) { neonApp.ModsPlugins = plugins; modFirst = 0; }
            FillMods();
        }

        private void ShowPick(bool plugins)
        {
            modsPick.Accent = plugins ? Rose : Cyan;
            pluginsPick.Accent = plugins ? Cyan : Rose;
            modsPick.Status = plugins ? null : "Shown";
            pluginsPick.Status = plugins ? "Shown" : null;
            modsPick.Invalidate();
            pluginsPick.Invalidate();
        }

        private void ImportMod()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Import a DesktopNeon mod";
                dialog.Filter = "DesktopNeon mods (*" + Mods.Extension + ";*" + Mods.CodeExtension + ";*" + Mods.SkinExtension + ";*" + Mods.WearExtension + ";*" + Mods.SkillExtension + ";*" + Mods.PluginExtension + ")|*" + Mods.Extension + ";*" + Mods.CodeExtension + ";*" + Mods.SkinExtension + ";*" + Mods.WearExtension + ";*" + Mods.SkillExtension + ";*" + Mods.PluginExtension;
                if (dialog.ShowDialog(this) == DialogResult.OK) ImportMod(dialog.FileName);
            }
        }

        // A plug-in's switch in its row. It goes in off; on starts its servers and skills, off stops them.
        private bool SwitchPlugin(Mod row)
        {
            try
            {
                bool done = neonApp.ModList.SetPlugin(row.Plugin.Id, !row.On, PluginAsk);
                FillMods();
                // Her Email on with no account yet: its setup opens, and the row says so.
                if (done && !row.On && Array.Exists(row.Plugin.Servers, one => one.BuiltIn == "mail") && !MailTools.Ready)
                {
                    OpenMailSetup();
                    ModSays(row.File.Name + " is on. Set it up in the window that opened.", false);
                    return true;
                }
                ModSays(!done ? row.File.Name + " stays off. Nothing ran." : row.On ? row.File.Name + " is off. Its servers stopped." : row.Plugin.Servers.Length > 0 ? row.File.Name + " is on. Its tools are starting." : row.File.Name + " is on.", false);
                return done;
            }
            catch (IOException error) { ModSays("Couldn't change that plug-in: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't change that plug-in: " + error.Message, true); }
            return false;
        }

        // What her box says before a plug-in first runs, when it is switched on: what it starts, and its fingerprint.
        internal static string PluginConsent(PluginInfo plugin)
        {
            StringBuilder starts = new StringBuilder();
            foreach (PluginServer server in plugin.Servers)
                starts.Append("\n- ").Append(server.Name).Append(server.BuiltIn == "mail" ? ": DesktopNeon's own mail tools, with the account you set up. She asks you before every email she sends." : server.BuiltIn != null ? ": her own " + server.BuiltIn + " tools" : server.Online ? ": online, at " + server.Url : ": a program on this PC, " + server.Command);
            return (plugin.Name ?? plugin.Id) + (string.IsNullOrEmpty(plugin.Version) ? "" : " v" + plugin.Version) + (string.IsNullOrEmpty(plugin.Author) ? "" : ", which says it's by " + plugin.Author) + ", is a plug-in.\n\n"
                + (plugin.Servers.Length == 0 ? "It starts nothing." : "It starts:" + starts) + (plugin.Skills.Length == 0 ? "" : "\n\nSkills: " + plugin.Skills.Length) + "\n\n"
                + (plugin.Changed ? "It changed since you approved it.\n\n" : "")
                + "A plug-in's programs run on your PC as you, and its online servers get what she sends them.\n\n"
                + "File fingerprint (SHA-256):\n" + plugin.Hash + "\n\nTurn it on?";
        }

        private bool AskToTakePlugin(PluginInfo plugin) { return Question.Ask(this, PluginConsent(plugin), "Turn on this plug-in?"); }

        // The question before a plug-in first runs; the check hands in its own.
        internal Func<PluginInfo, bool> PluginAsk;

        private bool ImportPluginFile(string file)
        {
            try
            {
                PluginInfo plugin = neonApp.ModList.TakePlugin(file);
                if (plugin == null)
                {
                    ModSays("Not imported. Nothing ran.", false);
                    return false;
                }
                PickPlugins(true);
                ModSays((plugin.Name ?? plugin.Id) + " is in, and off. Turning it on in its row asks first.", false);
                return true;
            }
            catch (ModException error)
            {
                Brain.Log("plug-ins", -1, Path.GetFileName(file) + ": " + error.Message);
                FillMods();
                ModSays(error.Message, true);
                return false;
            }
        }

        internal bool ImportMod(string file)
        {
            if (Mods.IsPluginFile(file)) return ImportPluginFile(file);
            try
            {
                Mod mod = neonApp.ModList.Import(file, ModAsk);
                if (mod == null)
                {
                    ModSays("Not imported. Nothing ran.", false);
                    return false;
                }
                PickPlugins(false);
                // A pack that takes over slots another pack holds asks which keeps each.
                AskConflicts();
                string mark = neonApp.ModList.LastMark == null ? "" : neonApp.ModList.LastMark + " ";
                ModSays(mark + (mod.Skin ? Stacked(mod) : mod.Code ? mod.File.Name + " is on and running." : mod.Skill ? mod.File.Name + " is on." + (mod.File.Games.Length == 0 ? " She can read it when it fits." : " She uses it when she plays " + mod.File.Games[0] + ".") : mod.File.WakeNames.Length == 0 ? mod.File.Name + " is on." : mod.File.Name + " is on. She now answers to " + Mods.Listed(mod.File.WakeNames) + " too."), false);
                return true;
            }
            catch (ModException error)
            {
                // Its whole reason goes to errors.txt too, and the list shows a code mod that saved but didn't start as off.
                Brain.Log("mods", -1, Path.GetFileName(file) + ": " + error.Message);
                FillMods();
                ModSays(error.Message, true);
                return false;
            }
        }

        // An update from a directory card: like an import, but every mod stays on or off as it was.
        internal bool UpdateMod(string file, string id)
        {
            try
            {
                Mod mod = neonApp.ModList.Update(file, ModAsk);
                if (mod == null)
                {
                    ModSays("Not updated. The old one is still in.", false);
                    return false;
                }
                UpdateDone(id, file);
                FillMods();
                ModSays((neonApp.ModList.LastMark == null ? "" : neonApp.ModList.LastMark + " ") + mod.File.Name + " is updated" + (mod.File.Version != null ? " to " + mod.File.Version : "") + (mod.On ? "." : ". It's still off."), false);
                return true;
            }
            catch (ModException error)
            {
                Brain.Log("mods", -1, Path.GetFileName(file) + ": " + error.Message);
                FillMods();
                ModSays(error.Message, true);
                return false;
            }
        }

        internal bool ModStatusHovers { get { Note note = modStatus as Note; return note != null && note.Hovers; } }

        private static string DirectoryProblem(Exception error, string lead)
        {
            return error is ModException ? error.Message : lead + error.Message;
        }

        // Make a mod: the mod helper, which has the modding guide a key away.
        private void MakeMod() { OpenModHelper(); }

        private void ResetColours()
        {
            try
            {
                neonApp.ModList.ResetColours();
                FillMods();
                ModSays("Her own colors are back.", false);
            }
            catch (IOException error) { ModSays("Couldn't reset her colors: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't reset her colors: " + error.Message, true); }
        }

        private Mod ShownMod(int row)
        {
            int at = modFirst + row;
            if (at < modShown.Count)
            {
                string path = modShown[at].Path;
                string id = modShown[at].File.Id;
                bool plugin = Software(modShown[at]);
                Mod current = Installed().Find(delegate(Mod mod) { return Software(mod) == plugin && string.Equals(mod.Path, path, StringComparison.OrdinalIgnoreCase) && string.Equals(mod.File.Id, id, StringComparison.OrdinalIgnoreCase); });
                if (current != null) return current;
            }
            FillMods();
            ModSays("That mod is no longer installed. The list is updated.", true);
            return null;
        }

        private bool SwitchMod(int row)
        {
            Mod mod = ShownMod(row);
            if (mod == null) return false;
            if (mod.Plugin != null) return SwitchPlugin(mod);
            try
            {
                bool done = neonApp.ModList.Set(mod, !mod.On, ModAsk);
                FillMods();
                if (done && mod.On) AskConflicts();
                ModSays(!done ? mod.File.Name + " stays off. Nothing ran." : mod.Skin ? Stacked(mod) : mod.File.Name + (mod.On ? " is on." : " is off."), false);
                return done;
            }
            catch (ModException error) { FillMods(); ModSays(error.Message, true); }
            catch (IOException error) { ModSays("Couldn't change that mod: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't change that mod: " + error.Message, true); }
            return false;
        }

        internal bool SwitchModForTest(int row) { return SwitchMod(row); }

        // SECURITY moved or a code mod's cog changed: its Runs row may stop or start it here, and its row says so.
        internal void CogTurned()
        {
            neonApp.ModsResecured();
            FillMods();
        }

        // The row switch of the mod with this id, and a drop of this file into her mods folder, for checks.
        internal bool SwitchModForTest(string id)
        {
            FillMods();
            int at = modShown.FindIndex(mod => mod.File.Id == id);
            return at >= 0 && SwitchMod(at - modFirst);
        }

        internal void DropForTest(string file)
        {
            dropsKnown.Remove(file);
            TakeDrop(file);
        }

        // A code mod started, stopped or set its options, or one changed her skins: the list shows it, and a stopped mod's options close.
        internal void ModsChanged()
        {
            RefreshKept();
            if (optionsSheet != null && !optionsSheet.IsDisposed && !neonApp.HasModOptions(optionsSheet.ModId)) optionsSheet.Close();
            if (pageSheet != null && !pageSheet.IsDisposed && !neonApp.ModRunningNow(pageSheet.ModId)) pageSheet.Close();
            if (modded) FillMods();
            neonApp.KeepWorkMods();
            RefreshWorkApps();
        }

        private ModOptionsSheet optionsSheet;
        internal Form ModOptionsShown { get { return optionsSheet == null || optionsSheet.IsDisposed ? null : optionsSheet; } }

        private void OpenModOptions(int row)
        {
            Mod mod = ShownMod(row);
            if (mod != null) OpenModOptions(mod.File.Id);
        }

        // A code mod's options by its id: from its row, or asked for by the mod itself.
        internal void OpenModOptions(string id)
        {
            Control made;
            string title;
            string problem = neonApp.MakeModOptions(id, out made, out title);
            if (problem != null) { ModSays(problem, true); return; }
            if (optionsSheet != null && !optionsSheet.IsDisposed) optionsSheet.Close();
            Size wanted = made.Width > 0 && made.Height > 0 ? made.Size : made.PreferredSize;
            int wide = Math.Max(360, Math.Min(1000, wanted.Width + 48)), tall = Math.Max(160, Math.Min(760, wanted.Height + 84));
            optionsSheet = new ModOptionsSheet(this, SheetZoom(wide, tall), id, title, made, wide, tall);
            optionsSheet.Show(this);
            optionsSheet.Activate();
        }

        internal string ModOptionsTitle { get { return optionsSheet == null || optionsSheet.IsDisposed ? null : optionsSheet.Text; } }

#if CHECKS
        // For checks: the options sheet shut, so the next opening can be told apart.
        internal void CloseModOptions() { if (optionsSheet != null && !optionsSheet.IsDisposed) optionsSheet.Close(); }
#endif

        // A code mod's own page, opened from the mod: one at a time, in a sheet like its options, bigger if it wants.
        private ModOptionsSheet pageSheet;

        // A pet and its public facts can survive the end of a visible visit.
        // Only the UI replaces this marker. A pending draft can compare it off-thread.
        private volatile object houseVisit = new object();
        internal object HouseVisit { get { return houseVisit; } }

        // House stays at the desk while Mainframe is tucked. Its joined drawers still belong to its page.
        internal static bool IndependentHouse(string id)
        {
            return string.Equals(id, "neoni", StringComparison.OrdinalIgnoreCase);
        }

        // group: the mod's size group for the page (API 27), its size kept for every page of the group; null keeps it by title.
        internal void OpenModPage(string id, string title, Control made, Func<Control> remake = null, string group = null)
        {
            // A page from the same mod opens where its last one stood, so moving between them doesn't send it back.
            Point? was = null;
            if (pageSheet != null && !pageSheet.IsDisposed)
            {
                if (pageSheet.ModId == id && pageSheet.Visible) was = pageSheet.Location;
                pageSheet.Close();
            }
            if (!resizing) joinedRemakes.Clear();
            Size wanted = made.Width > 0 && made.Height > 0 ? made.Size : made.PreferredSize;
            int wide = Math.Max(360, Math.Min(1200, wanted.Width + 48)), tall = Math.Max(160, Math.Min(900, wanted.Height + 84));
            float more = remake == null ? 1f : neonApp.PageSize(id, title, group);
            pageSheet = new ModOptionsSheet(this, SheetZoom(wide, tall, more), id, title, made, wide, tall, remake, more, group);
            pageSheet.At = was;
            if (IndependentHouse(id))
            {
                houseVisit = new object();
                var room = pageSheet;
                room.VisibleChanged += delegate { if (!room.Visible) houseVisit = new object(); };
                room.Resize += delegate { if (room.WindowState == FormWindowState.Minimized) houseVisit = new object(); };
                room.FormClosed += delegate { houseVisit = new object(); };
                pageSheet.ShowInTaskbar = true;
                pageSheet.Show();
            }
            else pageSheet.Show(this);
            pageSheet.Activate();
        }

        // Company follows the window the player can see.
        internal bool ModPageUp(string id)
        {
            return (IndependentHouse(id) || Visible && WindowState != FormWindowState.Minimized)
                && pageSheet != null && !pageSheet.IsDisposed && pageSheet.Visible && pageSheet.WindowState != FormWindowState.Minimized
                && string.Equals(pageSheet.ModId, id, StringComparison.OrdinalIgnoreCase);
        }

        // A page sized by its corner grip: kept at that size, made again by its mod, and the windows joined to it with it.
        private bool resizing;
        private readonly Dictionary<string, KeyValuePair<Func<Control>, int>> joinedRemakes = new Dictionary<string, KeyValuePair<Func<Control>, int>>();

        private void ResizedModPage(string id, string title, string group, Func<Control> remake, float more)
        {
            neonApp.SetPageSize(id, title, group, more);
            Control made = remake();
            if (made == null) return;
            resizing = true;
            try
            {
                OpenModPage(id, title, made, remake, group);
                foreach (KeyValuePair<string, KeyValuePair<Func<Control>, int>> joined in new List<KeyValuePair<string, KeyValuePair<Func<Control>, int>>>(joinedRemakes))
                {
                    Control again = joined.Value.Key();
                    if (again != null) ShowJoined(id, joined.Key, again, joined.Value.Value, joined.Value.Key);
                }
            }
            finally { resizing = false; }
        }

        // A window joined to a mod's page (API 16), right of it or under it, one each side: no title or close of its own,
        // the mod's items in her red box with her slim bar; it moves, hides and closes with the page. make null shuts it.
        private readonly Dictionary<string, JoinedSheet> joinedSheets = new Dictionary<string, JoinedSheet>();

        internal void ShowJoined(string id, string side, Control made, int most, Func<Control> remake = null)
        {
            side = side == "below" ? "below" : "right";
            JoinedSheet had;
            if (joinedSheets.TryGetValue(side, out had) && !had.IsDisposed) had.Close();
            joinedSheets.Remove(side);
            if (made == null || remake == null) joinedRemakes.Remove(side);
            else joinedRemakes[side] = new KeyValuePair<Func<Control>, int>(remake, most);
            if (made == null) return;
            if (pageSheet == null || pageSheet.IsDisposed || pageSheet.ModId != id) { made.Dispose(); return; }
            float zoom = pageSheet.Zoom;
            Size wanted = made.Width > 0 && made.Height > 0 ? made.Size : made.PreferredSize;
            int pageWide = (int)Math.Round(pageSheet.Width / zoom), pageTall = (int)Math.Round(pageSheet.Height / zoom);
            int wide = side == "right" ? Math.Max(240, Math.Min(480, wanted.Width + 64)) : pageWide;
            int shows = most > 0 ? Math.Min(most, wanted.Height) : wanted.Height;
            int tall = side == "right" ? pageTall : Math.Max(100, Math.Min(400, shows + 52));
            JoinedSheet sheet = new JoinedSheet(this, pageSheet, zoom, side, made, wide, tall);
            joinedSheets[side] = sheet;
            sheet.Show(pageSheet);
        }

        internal Form JoinedShown(string side) { JoinedSheet one; return joinedSheets.TryGetValue(side, out one) && !one.IsDisposed ? one : null; }

        private sealed class JoinedSheet : ModSheet
        {
            internal readonly string Side;
            private readonly Form page;
            private readonly Rectangle box;

            internal JoinedSheet(Mainframe owner, Form page, float zoom, string side, Control made, int wide, int tall)
                : base(owner, zoom, page.Text, null, wide, tall)
            {
                Side = side;
                this.page = page;
                // What it is given grows too, not only what it holds: a row of picture keys has nothing in it to grow.
                ScaleMod(made, zoom, true);
                box = Box(18, 16, wide - 40, tall - 36);
                ScrollPanel scroll = new ScrollPanel { BackColor = Ground };
                scroll.Bounds = new Rectangle(box.X + Z(8), box.Y + Z(8), box.Width - Z(26), box.Height - Z(16));
                made.Location = Point.Empty;
                scroll.Controls.Add(made);
                Controls.Add(scroll);
                SlimBar bar = new SlimBar { BackColor = Ground };
                bar.Bounds = new Rectangle(scroll.Right + Z(5), scroll.Top, Z(SlimBar.Thin), scroll.Height);
                bar.Watch(scroll);
                scroll.Scrolled += delegate { bar.Invalidate(); };
                Controls.Add(bar);
                page.LocationChanged += Follow;
                page.SizeChanged += Follow;
                page.VisibleChanged += Shown;
                page.FormClosed += Gone;
                Disposed += delegate { page.LocationChanged -= Follow; page.SizeChanged -= Follow; page.VisibleChanged -= Shown; page.FormClosed -= Gone; };
            }

            private void Gone(object sender, FormClosedEventArgs e) { if (!IsDisposed) Close(); }

            private void Shown(object sender, EventArgs e) { if (!IsDisposed) Visible = page.Visible; }

            private void Follow(object sender, EventArgs e)
            {
                if (IsDisposed) return;
                Location = Side == "right" ? new Point(page.Right, page.Top) : new Point(page.Left, page.Bottom);
                if (Side == "right") Height = page.Height; else Width = page.Width;
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Follow(this, EventArgs.Empty);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (Pen pen = new Pen(Edge, Math.Max(1f, ScaleOf(this)))) e.Graphics.DrawRectangle(pen, box);
            }
        }

        internal void CloseModPage(string id)
        {
            if (pageSheet != null && !pageSheet.IsDisposed && pageSheet.ModId == id) pageSheet.Close();
        }

        internal Form ModPageShown { get { return pageSheet == null || pageSheet.IsDisposed ? null : pageSheet; } }

#if CHECKS
        // The mod page's corner grip for the checks: whether it has one, a drag of it to a width, its picture.
        internal bool ModPageGrips { get { return pageSheet != null && !pageSheet.IsDisposed && pageSheet.Grips; } }
        // How much bigger than its own the page shown opened, 0 with none.
        internal float ModPageMore { get { return pageSheet == null || pageSheet.IsDisposed ? 0f : pageSheet.More; } }

        internal void DragModPage(int width) { if (pageSheet != null && !pageSheet.IsDisposed) pageSheet.DragTo(width); }

        internal void PictureModPage(string path) { if (pageSheet != null && !pageSheet.IsDisposed) pageSheet.Picture(path); }

        internal void PictureJoined(string side, string path) { JoinedSheet one; if (joinedSheets.TryGetValue(side, out one) && !one.IsDisposed) one.Picture(path); }
#endif

        internal string ModPageTitle { get { return pageSheet == null || pageSheet.IsDisposed ? null : pageSheet.Text; } }

        internal string OpenModOptionsForTest(int row)
        {
            modFirst = 0;
            OpenModOptions(row);
            return optionsSheet == null || optionsSheet.IsDisposed ? modStatus.Text : optionsSheet.Crowded();
        }

        // A mod's controls are made at 100%: at the Mainframe's size they grow with it, places, sizes and fonts. A control
        // whose font is its parent's follows the parent; one with its own font gets it grown. self: the control's own size
        // too, not only what is inside it.
        internal static void ScaleMod(Control made, float zoom, bool self)
        {
            if (made == null || Math.Abs(zoom - 1f) < 0.01f) return;
            List<KeyValuePair<Control, Font>> fonts = new List<KeyValuePair<Control, Font>>();
            Queue<Control> next = new Queue<Control>();
            next.Enqueue(made);
            while (next.Count > 0)
            {
                Control one = next.Dequeue();
                fonts.Add(new KeyValuePair<Control, Font>(one, one.Font));
                foreach (Control child in one.Controls) next.Enqueue(child);
            }
            SizeF by = new SizeF(zoom, zoom);
            if (self) made.Scale(by);
            else foreach (Control child in made.Controls) child.Scale(by);
            Dictionary<Control, Font> had = new Dictionary<Control, Font>();
            // One grown copy per font, shared as the mod shared it.
            Dictionary<Font, Font> grown = new Dictionary<Font, Font>();
            foreach (KeyValuePair<Control, Font> one in fonts) had[one.Key] = one.Value;
            foreach (KeyValuePair<Control, Font> one in fonts)
            {
                Control control = one.Key;
                Font font = one.Value;
                Font parents;
                // The same font as its parent's, taken from it or given it by hand: either way it follows the parent's grown one.
                if (control.Parent != null && had.TryGetValue(control.Parent, out parents) && ReferenceEquals(parents, font))
                {
                    if (!ReferenceEquals(control.Font, control.Parent.Font)) control.Font = control.Parent.Font;
                    continue;
                }
                if (control == made && (control.Parent == null || !had.ContainsKey(control.Parent)) && ReferenceEquals(font, Control.DefaultFont)) continue;
                Font bigger;
                if (!grown.TryGetValue(font, out bigger)) grown[font] = bigger = new Font(font.FontFamily, font.Size * zoom, font.Style, font.Unit);
                control.Font = bigger;
            }
        }

#if CHECKS
        // A mod's page at 150%: its controls' places, sizes and own fonts grow; a font taken from its parent follows it.
        internal static string ModScaleCheck()
        {
            using (Font own = new Font("Segoe UI", 10f))
            using (System.Windows.Forms.Panel page = new System.Windows.Forms.Panel { Size = new Size(300, 200) })
            {
                Label named = new Label { Font = own, Bounds = new Rectangle(10, 10, 100, 20) };
                Label plain = new Label { Bounds = new Rectangle(10, 40, 100, 20) };
                page.Controls.Add(named);
                page.Controls.Add(plain);
                ScaleMod(page, 1.5f, false);
                if (named.Bounds != new Rectangle(15, 15, 150, 30) || Math.Abs(named.Font.Size - 15f) > 0.01f || plain.Bounds != new Rectangle(15, 60, 150, 30) || !ReferenceEquals(plain.Font, page.Font) || page.Size != new Size(300, 200))
                    return "named " + named.Bounds + " " + named.Font.Size + ", plain " + plain.Bounds + " follows its page " + ReferenceEquals(plain.Font, page.Font) + ", page " + page.Size;
                return null;
            }
        }
#endif

        // A code mod's own options, made by the mod, in a sheet like her other mod windows.
        private sealed class ModOptionsSheet : ModSheet
        {
            internal readonly string ModId;
            // Made again at a new size by its mod, or null for a page with no corner grip; how much bigger than its own.
            private readonly Func<Control> remake;
            internal readonly float More;
            private readonly string title, group;

            internal ModOptionsSheet(Mainframe owner, float zoom, string id, string title, Control made, int wide, int tall, Func<Control> remake = null, float more = 1f, string group = null)
                : base(owner, zoom, title, title.ToUpperInvariant() + " >", wide, tall)
            {
                ModId = id;
                this.title = title;
                this.remake = remake;
                this.group = group;
                More = more;
                ScaleMod(made, zoom, false);
                made.Bounds = Box(24, 60, wide - 48, tall - 84);
                made.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
                Controls.Add(made);
                Frame.Fit(this);
            }

            internal bool Grips { get { return remake != null; } }

            // The grip: the frame's own bottom right corner line twice more inside it, each shorter, in its hot red.
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (remake == null) return;
                float s = ScaleOf(this), big = 16 * s;
                RectangleF hot = RectangleF.Inflate(new RectangleF(0.5f * s, 0.5f * s, Width - s - 1, Height - s - 1), -0.6f * s, -0.6f * s);
                System.Drawing.Drawing2D.SmoothingMode was = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (Pen stroke = new Pen(Hot, 2 * s))
                    foreach (float[] line in new[] { new[] { 7f, 0.62f }, new[] { 13f, 0.32f } })
                    {
                        float x = hot.Right - big / 2 - line[0] * s, y = hot.Bottom - big / 2 - line[0] * s, half = big / 2 * line[1];
                        e.Graphics.DrawLine(stroke, x + half, y - half, x - half, y + half);
                    }
                e.Graphics.SmoothingMode = was;
            }

            // Where the grip takes the mouse: the corner's last 22 pixels each way at her scale, clear of the page.
            internal Rectangle GripBox { get { int reach = (int)Math.Round(22 * ScaleOf(this)); return new Rectangle(ClientSize.Width - reach, ClientSize.Height - reach, reach, reach); } }

            private bool sizing;
            private Size sizedFrom;

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0231) { sizing = false; sizedFrom = Size; }
                if (message.Msg == 0x0214 && remake != null) { sizing = true; Keep(message.LParam); }
                bool ended = message.Msg == 0x0232 && sizing;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && remake != null)
                {
                    Point at = PointToClient(new Point(unchecked((short)(long)message.LParam), unchecked((short)((long)message.LParam >> 16))));
                    if (GripBox.Contains(at)) message.Result = new IntPtr(17);
                }
                if (ended) { sizing = false; Resized(); }
            }

            // Dragged, it keeps its shape, from its own size to three times it, and within the screen it is on.
            private void Keep(IntPtr box)
            {
                int[] edge = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, edge, 0, 4);
                float least = sizedFrom.Width / More, most = least * MostMore;
                Rectangle area = Screen.FromControl(this).WorkingArea;
                most = Math.Min(most, Math.Min(area.Right - edge[0], (area.Bottom - edge[1]) * (float)sizedFrom.Width / sizedFrom.Height));
                float wide = Math.Max(least, Math.Min(Math.Max(least, most), edge[2] - edge[0]));
                edge[2] = edge[0] + (int)Math.Round(wide);
                edge[3] = edge[1] + (int)Math.Round(wide * sizedFrom.Height / sizedFrom.Width);
                System.Runtime.InteropServices.Marshal.Copy(edge, 0, box, 4);
            }

            internal const float MostMore = 3f;

            // Let go: the page is made again at the size it was dragged to, against the size it opened at.
            internal void Resized()
            {
                if (remake == null || sizedFrom.Width <= 0) return;
                float more = Math.Max(1f, Math.Min(MostMore, More * Width / sizedFrom.Width));
                if (Math.Abs(more - More) < 0.01f) { Size = sizedFrom; return; }
                Frame.ResizedModPage(ModId, title, group, remake, more);
            }

#if CHECKS
            // As a drag of the grip from its size to this width would end, for the check.
            internal void DragTo(int width)
            {
                sizedFrom = Size;
                Width = width;
                Resized();
            }
#endif
        }
        internal string ModStatusText { get { return modStatus.Text; } }

        internal Func<ModFile, string, bool> ModAsk;

        // ---------- Dropped in ----------
        // A mod put into her mods folder while she runs is taken in like an import: a code mod gets her read and their
        // yes first. Changed or removed files follow; her own writes are known by hash, and nothing runs before a yes.
        private System.IO.FileSystemWatcher modWatch;
        private readonly Dictionary<string, DateTime> dropsDue = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> dropsKnown = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> dropsGone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Clock.Ticker dropTick;

        internal void WatchMods()
        {
            if (modWatch != null || neonApp.Testing) return;
            try
            {
                string folder = neonApp.ModList.Folder;
                Directory.CreateDirectory(folder);
                foreach (string file in Directory.GetFiles(folder)) if (IsModFile(file)) dropsKnown[file] = DropHash(file);
                modWatch = new System.IO.FileSystemWatcher(folder);
                modWatch.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size;
                System.IO.FileSystemEventHandler seen = delegate(object sender, System.IO.FileSystemEventArgs e) { Dropped(e.FullPath, false); };
                modWatch.Created += seen;
                modWatch.Changed += seen;
                modWatch.Renamed += delegate(object sender, System.IO.RenamedEventArgs e) { Dropped(e.OldFullPath, true); Dropped(e.FullPath, false); };
                modWatch.Deleted += delegate(object sender, System.IO.FileSystemEventArgs e) { Dropped(e.FullPath, true); };
                modWatch.EnableRaisingEvents = true;
                dropTick = new Clock.Ticker("mods drop") { Interval = 500 };
                dropTick.Tick += delegate { TakeDrops(); };
                dropTick.Start();
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        private static bool IsModFile(string file)
        {
            string kind = Path.GetExtension(file ?? "");
            return string.Equals(kind, Mods.Extension, StringComparison.OrdinalIgnoreCase) || string.Equals(kind, Mods.CodeExtension, StringComparison.OrdinalIgnoreCase)
                || Mods.PackKind(kind) || string.Equals(kind, Mods.SkillExtension, StringComparison.OrdinalIgnoreCase);
        }

        private static string DropHash(string file)
        {
            try
            {
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                    return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));
            }
            catch (Exception) { return null; }
        }

        // Off her window's thread, from the watcher: noted, and taken two seconds after the last change, so a file
        // still being copied in is not read half written.
        private void Dropped(string file, bool gone)
        {
            if (!IsModFile(file)) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (gone) dropsGone.Add(file); else dropsGone.Remove(file);
                    dropsDue[file] = DateTime.UtcNow.AddSeconds(2);
                });
            }
            catch (InvalidOperationException) { }
        }

        private void TakeDrops()
        {
            if (dropsDue.Count == 0 || Quitting || IsDisposed) return;
            List<string> ready = new List<string>();
            foreach (KeyValuePair<string, DateTime> one in dropsDue) if (DateTime.UtcNow >= one.Value) ready.Add(one.Key);
            foreach (string file in ready)
            {
                dropsDue.Remove(file);
                try { TakeDrop(file); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            }
        }

        private void TakeDrop(string file)
        {
            Mod had = neonApp.ModList.All.Find(delegate(Mod one) { return string.Equals(one.Path, file, StringComparison.OrdinalIgnoreCase); });
            if (dropsGone.Contains(file) || !File.Exists(file))
            {
                dropsGone.Remove(file);
                dropsKnown.Remove(file);
                if (had == null || File.Exists(file)) return;
                string warned = null;
                try { neonApp.ModList.Remove(had); }
                catch (ModException error) { warned = error.Message; }
                FillMods();
                ModSays(warned ?? had.File.Name + " was taken out of the mods folder, so it's off and gone.", warned != null);
                Brain.Log("mods", -1, had.File.Name + ": taken out of the mods folder, so taken out of her.");
                ModsChanged();
                return;
            }
            string hash = DropHash(file), known;
            if (hash == null) { dropsDue[file] = DateTime.UtcNow.AddSeconds(2); return; }
            if (dropsKnown.TryGetValue(file, out known) && known == hash) return;
            if (had != null && had.Hash != null && had.Hash == DropHashOfCode(file) && !had.Changed) { dropsKnown[file] = hash; return; }
            dropsKnown[file] = hash;
            Brain.Log("mods", -1, Path.GetFileName(file) + ": dropped into the mods folder, so taken in the way Import takes one.");
            // A code mod's question needs them to see it, so her Mainframe comes up for it.
            if (string.Equals(Mods.Kind(file), Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) && !Visible) { Show(); Activate(); }
            ImportMod(file);
            string after = DropHash(file);
            if (after != null) dropsKnown[file] = after;
            ModsChanged();
        }

        // A code mod's hash as her mod list keeps it, which is over the text as read, not the raw bytes.
        private string DropHashOfCode(string file)
        {
            if (!string.Equals(Mods.Kind(file), Mods.CodeExtension, StringComparison.OrdinalIgnoreCase)) return null;
            try { return Mods.HashOf(File.ReadAllBytes(file)); }
            catch (Exception) { return null; }
        }

        // A mod dropped straight into her folder is taken in, the same file again is left alone, and one taken out
        // goes. The watcher is off in a test run, so this drives what it would hand over.
#if CHECKS
        // For the checks: a file dropped into, or taken out of, her mods folder, as the watcher would hand it over.
        internal void DropForCheck(string file, bool gone)
        {
            dropsKnown.Remove(file);
            if (gone) dropsGone.Add(file); else dropsGone.Remove(file);
            TakeDrop(file);
        }

        internal void CheckDrops(List<string> checks)
        {
            Mods mods = neonApp.ModList;
            string file = Path.Combine(mods.Folder, "drop-test" + Mods.Extension);
            try
            {
                Directory.CreateDirectory(mods.Folder);
                File.WriteAllText(file, "{\"format\":1,\"id\":\"drop-test\",\"name\":\"Drop Test\",\"version\":\"1.0.0\",\"author\":\"Avery\",\"description\":\"Answers to one more name.\",\"wake_names\":[\"Zelda\"]}");
                dropsKnown.Remove(file);
                TakeDrop(file);
                Mod taken = mods.All.Find(delegate(Mod one) { return one.File.Id == "drop-test"; });
                bool inAndOn = taken != null && taken.On && Hands.HeardName("Zelda, what time is it?");
                int before = mods.All.Count;
                TakeDrop(file);
                bool leftAlone = mods.All.Count == before;
                File.Delete(file);
                dropsGone.Add(file);
                TakeDrop(file);
                bool gone = !mods.All.Exists(delegate(Mod one) { return one.File.Id == "drop-test"; }) && !Hands.HeardName("Zelda, what time is it?");
                if (!inAndOn || !leftAlone || !gone)
                    throw new Exception("A mod dropped into her folder went wrong: taken in and on " + inAndOn + ", the same file left alone " + leftAlone + ", gone when taken out " + gone);
                checks.Add("PASS a mod dropped into her mods folder is taken in the way Import takes one, the same file again is left alone, and one taken out of the folder comes out of her");
            }
            finally
            {
                Mod left = mods.All.Find(delegate(Mod one) { return one.File.Id == "drop-test"; });
                if (left != null) try { mods.Remove(left); } catch (Exception) { }
                if (File.Exists(file)) File.Delete(file);
            }
        }
#endif

        // Her questions about a code mod, answered by a check when it sets this.
        private Func<string, string, bool> modBoxForCheck;

        private bool AskModBox(string text, string caption)
        {
            Func<string, string, bool> stand = modBoxForCheck;
            return stand != null ? stand(text, caption) : Question.Ask(this, text, caption);
        }

        // A model pack with files her version doesn't use: added on their yes, those files kept with it, unused.
        private bool AskUnknown(ModFile mod, string[] files)
        {
            string named = files.Length <= 6 ? string.Join(", ", files) : string.Join(", ", files, 0, 6) + " and " + (files.Length - 6) + " more";
            return AskModBox((mod.Name ?? mod.Id) + " has files this version doesn't use: " + named + ". They're kept with it, unused, until a version that knows them. Add it?", "Add this model pack?");
        }

        private bool AskToRun(ModFile mod, string hash)
        {
            // Before the approve box, her brain can lay out code that can't be read, once they know where it goes.
            string explained = null;
            string where = ModReadout.Where == null ? null : ModReadout.Where();
            if (where != null && mod.Source != null && mod.Unreadable != null && AskModBox(ModReadout.Offer(mod, where), "Have her read it first?"))
                explained = ModReadout.Run(mod, where);
            if (!AskModBox(Mods.ReadingNote(explained) + Mods.Consent(mod, hash), "Run this code mod?")) return false;
            // Code nobody can read is asked about again, on its own, after the first yes.
            if (!mod.AskTwice) return true;
            return AskModBox(Mods.Unclear(mod, explained), "Run code you can't read?");
        }

        // The offer comes before the first question for any code that can't be read, and never for code that can.
#if CHECKS
        internal void CheckModOffer(List<string> checks, string output)
        {
            Func<string> whereWas = ModReadout.Where;
            Func<string, string, string> askWas = ModReadout.Ask;
            Action<string> openWas = ModReadout.Open;
            string folderWas = ModReadout.CopyFolder;
            const string offer = "Have her read it first?", first = "Run this code mod?", second = "Run code you can't read?";
            string head = "// capri-mod: 1\n// id: offer\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\nusing System;\n";
            byte[] art = new byte[900];
            art[0] = 0x89; art[1] = 0x50; art[2] = 0x4E; art[3] = 0x47;
            string packed = Convert.ToBase64String(art);
            ModFile picture = Mods.ReadCode(head + "class M { string art = \"" + packed + "\"; }");
            ModFile runner = Mods.ReadCode(head + "class M { string art = \"" + packed + "\"; void Go() { System.Diagnostics.Process.Start(\"x\"); } }");
            ModFile plain = Mods.ReadCode(head + "class M { void Go() { } }");
            List<string> boxes = new List<string>();
            string firstBox = null;
            bool readIt = true, approve = true;
            Func<ModFile, string> order = delegate(ModFile mod)
            {
                boxes.Clear();
                firstBox = null;
                AskToRun(mod, "abc");
                return string.Join(" | ", boxes.ToArray());
            };
            try
            {
                ModReadout.CopyFolder = Path.Combine(output, "mod-offer");
                Directory.CreateDirectory(ModReadout.CopyFolder);
                ModReadout.Open = null;
                ModReadout.Where = delegate { return "a stand-in"; };
                ModReadout.Ask = delegate(string rules, string code) { return "// laid out\n" + ModReadout.Body(code); };
                modBoxForCheck = delegate(string text, string caption)
                {
                    boxes.Add(caption);
                    if (caption == first) { firstBox = text; return approve; }
                    return caption == offer ? readIt : true;
                };
                string pictureOrder = order(picture);
                bool pictureNamed = firstBox != null && firstBox.StartsWith("Her brain's reading of it is saved here:", StringComparison.Ordinal);
                string runnerOrder = order(runner), plainOrder = order(plain);
                readIt = false;
                string declined = order(picture);
                bool declinedPlain = firstBox != null && firstBox.IndexOf("Her brain's reading", StringComparison.Ordinal) < 0;
                readIt = true;
                approve = false;
                string refused = order(runner);
                if (pictureOrder != offer + " | " + first || !pictureNamed || runnerOrder != offer + " | " + first + " | " + second || plainOrder != first
                    || declined != offer + " | " + first || !declinedPlain || refused != offer + " | " + first)
                    throw new Exception("Her offer to read a mod wasn't before the approve box: packed art " + pictureOrder + " (copy named " + pictureNamed + "), a runner " + runnerOrder + ", readable " + plainOrder + ", declined " + declined + ", refused " + refused);
                checks.Add("PASS her offer to read code that can't be read comes before the approve box, also for packed data with no second question; the first box names her copy; readable code gets no offer; No to the offer still asks, and No to the box stops there");
            }
            finally
            {
                modBoxForCheck = null;
                ModReadout.Where = whereWas;
                ModReadout.Ask = askWas;
                ModReadout.Open = openWas;
                ModReadout.CopyFolder = folderWas;
            }
        }
#endif

        // Whether to delete a removed mod's own saved data too. Only asked when it has some.
        internal Func<Mod, bool> DataAsk;

        private bool AskDropData(Mod mod)
        {
            return Question.Ask(this, mod.File.Name + " kept data of its own while it ran, like its settings. Delete that too? No keeps it, so adding the mod again finds it as it was.", "Delete its data too?");
        }

        private void RemoveMod(int row)
        {
            Mod mod = ShownMod(row);
            if (mod == null) return;
            if (mod.Plugin != null) RemovePlugin(mod.Plugin);
            else RemoveWithData(mod);
        }

        internal void RemoveWithData(Mod mod)
        {
            try
            {
                bool had = neonApp.ModList.HasData(mod);
                bool drop = had && DataAsk != null && DataAsk(mod);
                string warned = null;
                // Refused, the file is still there: shown as the error. Removed with a warning: finished, then shown.
                try { neonApp.ModList.Remove(mod); }
                catch (ModException error) { if (File.Exists(mod.Path)) throw; warned = error.Message; }
                if (drop) neonApp.ModList.DropData(mod);
                FillMods();
                ModSays(warned ?? mod.File.Name + " is removed" + (!had ? "." : drop ? ", with its data." : ". Its data is kept."), warned != null);
            }
            catch (ModException error) { FillMods(); ModSays(error.Message, true); }
            catch (IOException error) { ModSays("Couldn't remove that mod: " + error.Message, true); }
            catch (UnauthorizedAccessException error) { ModSays("Couldn't remove that mod: " + error.Message, true); }
        }

        private void OpenModsFolder()
        {
            try
            {
                Directory.CreateDirectory(neonApp.ModList.Folder);
                using (Process.Start("explorer.exe", "\"" + neonApp.ModList.Folder + "\"")) { }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is System.ComponentModel.Win32Exception)) throw;
                ModSays("Couldn't open the mods folder: " + error.Message, true);
            }
        }

#if CHECKS
        internal void CheckModData(List<string> checks, string output)
        {
            Mods mods = neonApp.ModList;
            Func<Mod, bool> askWas = DataAsk;
            int asked = 0;
            bool answer = false;
            DataAsk = delegate { asked++; return answer; };
            string file = Path.Combine(output, "data-check" + Mods.Extension);
            string body = "{\"format\":" + Mods.Format + ",\"id\":\"data-check\",\"name\":\"Data Check\",\"version\":\"1.0.0\",\"author\":\"Checks\",\"wake_names\":[\"Zedra\"]}";
            Mod mod = null;
            try
            {
                Func<Mod> add = delegate
                {
                    File.WriteAllText(file, body);
                    Mod added = mods.Import(file, ModAsk);
                    if (added == null) throw new Exception("The data check's mod was refused.");
                    return added;
                };
                // No data: removed without a question.
                mod = add();
                RemoveWithData(mod);
                bool quiet = asked == 0;
                // Data, and No: the mod goes, its data stays for when it comes back.
                mod = add();
                Directory.CreateDirectory(mods.DataOf(mod));
                File.WriteAllText(Path.Combine(mods.DataOf(mod), "store.json"), "{}");
                answer = false;
                RemoveWithData(mod);
                bool kept = asked == 1 && Directory.Exists(mods.DataOf(mod)) && !File.Exists(mod.Path);
                // Turning it off and on never asks.
                mod = add();
                mods.Set(mod, false, ModAsk);
                mods.Set(mod, true, ModAsk);
                bool offQuiet = asked == 1 && Directory.Exists(mods.DataOf(mod));
                // Data, and Yes: both go.
                answer = true;
                RemoveWithData(mod);
                bool dropped = asked == 2 && !Directory.Exists(mods.DataOf(mod)) && !File.Exists(mod.Path);
                mod = null;
                if (!quiet || !kept || !offQuiet || !dropped)
                    throw new Exception("Removing a mod's data went wrong: no data asked nothing " + quiet + ", No kept it " + kept + ", off never asked " + offQuiet + ", Yes deleted it " + dropped);
                checks.Add("PASS removing a mod asks whether to delete its own data only when it has some: Yes deletes the folder, No keeps it for when the mod comes back, and turning a mod off or on never asks");
            }
            finally
            {
                DataAsk = askWas;
                Mod left = mods.All.Find(one => one.File.Id == "data-check");
                if (left != null) { try { mods.DropData(left); mods.Remove(left); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); } }
                if (File.Exists(file)) File.Delete(file);
            }
        }
#endif

        // The Mods page as it is now, saved as a picture, and the words on a mod's row; for checks.
        internal string PictureMods(string file, string id)
        {
            FormWindowState wasState = WindowState;
            Restore();
            ShowMods(true);
            FillMods();
            Application.DoEvents();
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(file, ImageFormat.Png);
            }
            string row = null;
            for (int i = 0; i < ModRows && modShown != null; i++)
                if (modFirst + i < modShown.Count && modShown[modFirst + i].File.Id == id) row = modAbouts[i].Text;
            WindowState = wasState;
            return row;
        }

#if CHECKS
        internal void CheckMods(List<string> checks, string output)
        {
            FormWindowState wasState = WindowState;
            Restore();
            Mods mods = neonApp.ModList;
            Func<string, string, string> sample = delegate(string name, string body)
            {
                string file = Path.Combine(output, name);
                File.WriteAllText(file, body);
                return file;
            };
            string good = sample("custom-names" + Mods.Extension, "{\"format\":1,\"id\":\"custom-names\",\"name\":\"Custom Names\",\"version\":\"1.0.0\",\"author\":\"Avery\",\"description\":\"Answers to more names.\",\"wake_names\":[\"Nova\",\"Big Z\",\"Capricorn\"]}");
            mods.Clear();
            if (Hands.HeardName("Nova, what time is it?") || !Hands.HeardName("Capri, what time is it?")) throw new Exception("Her names were wrong before any mod.");
            ShowMods(true);
            if (!modded || more.Text != "Back" || modStatus.Left >= Far || modsKey.Left < Far) throw new Exception("The Mods page did not open, or it kept a Mods key to itself.");
            if (!ImportMod(good)) throw new Exception("A good mod was refused: " + modStatus.Text);
            if (mods.All.Count != 1 || Directory.GetFiles(mods.Folder, "custom-names" + Mods.Extension, SearchOption.AllDirectories).Length != 1) throw new Exception("An imported mod was not saved.");
            if (!Hands.HeardName("hey nova, what time is it") || !Hands.HeardName("BIG Z open notepad") || !Hands.HeardName("big   z") || !Hands.HeardName("ask capricorn") || !Hands.HeardName("Capri, hello"))
                throw new Exception("An imported name was not heard.");
            if (Hands.HeardName("the supernova was bright") || Hands.HeardName("novas are bright") || Hands.HeardName("big zebra"))
                throw new Exception("Part of a word counted as her name.");
            if (Hands.NoteFor(Hands.KitFor()).IndexOf("They can also call you Big Z, Capricorn or Nova", StringComparison.Ordinal) < 0 && Hands.NoteFor(Hands.KitFor()).IndexOf("They can also call you Nova, Big Z or Capricorn", StringComparison.Ordinal) < 0)
                throw new Exception("Her brain was not told her nicknames.");
            checks.Add("PASS mods: an imported mod adds whole-word names and tells her brain");
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(Path.Combine(output, "mods-page.png"), ImageFormat.Png);
            }
            SwitchMod(0);
            if (Hands.HeardName("hey nova") || !Hands.HeardName("hey neon") || Hands.NoteFor(Hands.KitFor()).Contains("They can also call you")) throw new Exception("Turning a mod off left its names on.");
            mods.Load();
            if (mods.All[0].On) throw new Exception("A mod turned off came back on after loading.");
            SwitchMod(0);
            if (!Hands.HeardName("hey nova")) throw new Exception("Turning a mod back on did not bring its names back.");
            checks.Add("PASS mods: on and off apply straight away and off survives a reload");
            string[,] bad =
            {
                { "bad-json", "{nope" },
                { "bad-format", "{\"format\":99,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\"Nova\"]}" },
                { "bad-path", "{\"format\":1,\"id\":\"../../evil\",\"name\":\"A\",\"wake_names\":[\"Nova\"]}" },
                { "bad-name", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\".*\"]}" },
                { "bad-short", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[\"x\"]}" },
                { "bad-empty", "{\"format\":1,\"id\":\"a\",\"name\":\"A\",\"wake_names\":[]}" }
            };
            for (int i = 0; i < bad.GetLength(0); i++)
                if (ImportMod(sample(bad[i, 0] + Mods.Extension, bad[i, 1])) || mods.All.Count != 1) throw new Exception("A bad mod was let in: " + bad[i, 0]);
            if (ImportMod(sample("wrong.txt", "{}"))) throw new Exception("A file that isn't a mod was let in.");
            // Her templates are loose files to copy, not mods, so their folders aren't counted.
            if (Array.FindAll(Mods.FilesOf(mods.Folder, Mods.Extension, SearchOption.AllDirectories), one => !Mods.Templates(Path.GetDirectoryName(one))).Length != 1) throw new Exception("A refused mod was left in her folder.");
            checks.Add("PASS mods: broken files, bad ids and bad names are refused");
            RemoveMod(0);
            if (mods.All.Count != 0 || Hands.HeardName("hey nova")) throw new Exception("Removing a mod left it behind.");
            ShowSettings(true);
            if (modded || !paged || modStatus.Left < Far) throw new Exception("Settings did not take over from Mods.");
            ShowMods(true);
            if (paged || !modded || modStatus.Left >= Far) throw new Exception("Mods did not take over from Settings.");
            ShowMods(false);
            if (modded || modStatus.Left < Far) throw new Exception("Back did not leave Mods.");
            CheckModsKey();
            checks.Add("PASS mods key: Mods sits on the title bar, Settings stays where it was and turns into Back on the Mods page, and nothing overlaps with her own font or the fallback");
            using (Bitmap page = new Bitmap(Width, Height))
            {
                DrawToBitmap(page, new Rectangle(Point.Empty, Size));
                page.Save(Path.Combine(output, "main-page.png"), ImageFormat.Png);
            }
            WindowState = wasState;
            checks.Add("PASS mods: removing works and Mods and Settings swap cleanly");
            // Kippery supplies the K-P-R sounds and long final e independently of the active model's name.
            string ears = sample("ears" + Mods.Extension, "{\"format\":1,\"id\":\"ears\",\"name\":\"Ears\",\"sounds_like\":true,\"heard_as\":[\"Coppering\"],\"wake_names\":[\"Choom\",\"Kippery\"]}");
            string[] missedBefore = { "Copri, what time is it", "hey coppery", "Yokapri what's up", "CAH Bree are you there", "Shum, what time is it", "hey coppering" };
            string[] stayQuiet = { "copy that file", "the copper ore", "a cobra", "show me the map", "that's a shame", "in the room", "keeper of the keys", "hum a song" };
            foreach (string line in missedBefore) if (Hands.HeardName(line)) throw new Exception("Heard a sound-alike with no mod on: " + line);
            if (!ImportMod(ears)) throw new Exception("A sounds_like mod was refused: " + modStatus.Text);
            foreach (string line in missedBefore) if (!Hands.HeardName(line)) throw new Exception("Sounds like missed: " + line);
            foreach (string line in stayQuiet) if (Hands.HeardName(line)) throw new Exception("Sounds like fired on: " + line);
            if (!Hands.NoteFor(Hands.KitFor()).Contains("They can also call you Choom or Kippery.")) throw new Exception("Her brain wasn't told only the two wake names.");
            SwitchMod(0);
            if (Hands.HeardName("hey coppery") || !Hands.HeardName("hey neon")) throw new Exception("Turning sounds like off left it on.");
            RemoveMod(0);
            checks.Add("PASS mods: sounds like catches her ears' misspellings, skips everyday words and switches off cleanly");
            // Her hearing log is hers: kept with no mod on, through a mod's coming and going, the last lines only.
            if (File.Exists(mods.LogPath)) File.Delete(mods.LogPath);
            mods.LogHearing("nothing on yet", false);
            if (!File.Exists(mods.LogPath) || !File.ReadAllText(mods.LogPath).Contains("ignored | nothing on yet")) throw new Exception("She kept no hearing log of her own.");
            string log = sample("log" + Mods.Extension, "{\"format\":1,\"id\":\"log\",\"name\":\"Log\",\"hearing_log\":true}");
            if (!ImportMod(log)) throw new Exception("An old hearing log mod was refused: " + modStatus.Text);
            RemoveMod(0);
            mods.LogHearing("hello there", true);
            if (!File.ReadAllText(mods.LogPath).Contains("FOR HER | hello there")) throw new Exception("Removing an old hearing log mod took her own log with it.");
            for (int i = 0; i < 400; i++) mods.LogHearing("line " + i + " " + new string('x', 120), false);
            int kept = File.ReadAllLines(mods.LogPath).Length;
            if (kept > 300 || !File.ReadAllText(mods.LogPath).Contains("line 399")) throw new Exception("Her hearing log didn't keep only its last lines: " + kept);
            checks.Add("PASS her hearing log is built in: kept with no mod on, not taken by a mod's coming or going, its last lines only");
            CheckModCogs(checks, output);
            string statusWrong = StatusAndPickCheck(neonApp.ModsPluginsSaved);
            if (statusWrong != null) throw new Exception(statusWrong);
            checks.Add("PASS Mods > INSTALLED shows the kind picked, Mods or Plug-ins, lit, kept in her saved settings; the status box reads " + StatusOk + " at rest, shows a message in its colour and goes back");
            CheckDirectory(checks, output);
            // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
            neonApp.ModsBack();
        }
#endif
    }
}
