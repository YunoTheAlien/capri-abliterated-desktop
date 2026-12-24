using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Preferences
    {
        // Settings that left sys.md and lines.md for Settings. Null or blank is stock.
        [DataMember] public string NeverWatch;
        [DataMember] public string MyCalendar;
        [DataMember] public string DoomscrollSites;
        [DataMember] public string HerPrompt;
        [DataMember] public string YourPrompt;
        [DataMember] public int LinesBack = 24;
        [DataMember] public bool MdSettingsCarried;
    }

    internal sealed partial class Companion
    {
        internal static readonly int[] LinesBackSteps = { 0, 6, 12, 24, 48 };

        internal string NeverWatchSetting { get { return preferences.NeverWatch ?? ""; } }

        internal string MyCalendar { get { return preferences.MyCalendar ?? ""; } }

        internal string DoomscrollSites { get { return string.IsNullOrWhiteSpace(preferences.DoomscrollSites) ? Doomscroll.Stock : preferences.DoomscrollSites; } }

        internal string HerPrompt { get { return string.IsNullOrWhiteSpace(preferences.HerPrompt) ? SysLines.SysMark.Trim() : preferences.HerPrompt; } }

        internal string YourPrompt { get { return string.IsNullOrWhiteSpace(preferences.YourPrompt) ? SysLines.YouMark.Trim() : preferences.YourPrompt; } }

        internal int LinesBack { get { return Math.Max(0, preferences.LinesBack); } }

        // Read from her settings by the sys.md names, so every reader of them is unchanged.
        private string MdSetting(string key)
        {
            if (preferences == null) return null;
            switch ((key ?? "").ToLowerInvariant())
            {
                case SysLines.ExcludedKey: return preferences.NeverWatch;
                case SysLines.CalendarKey: return preferences.MyCalendar;
                case Doomscroll.ListKey: return preferences.DoomscrollSites;
                case SysLines.SysPromptKey: return preferences.HerPrompt;
                case SysLines.YouPromptKey: return preferences.YourPrompt;
            }
            return null;
        }

        // One of them set: stock or blank is kept as nothing, so stock can change later.
        internal void SetMdSetting(string key, string value)
        {
            string said = (value ?? "").Trim();
            switch ((key ?? "").ToLowerInvariant())
            {
                case SysLines.ExcludedKey: preferences.NeverWatch = said.Length == 0 ? null : said; break;
                case SysLines.CalendarKey: preferences.MyCalendar = said.Length == 0 ? null : said; break;
                case Doomscroll.ListKey: preferences.DoomscrollSites = said.Length == 0 || said == Doomscroll.Stock ? null : said; break;
                case SysLines.SysPromptKey: preferences.HerPrompt = said.Length == 0 || said == SysLines.SysMark.Trim() ? null : said; break;
                case SysLines.YouPromptKey: preferences.YourPrompt = said.Length == 0 || said == SysLines.YouMark.Trim() ? null : said; break;
                default: return;
            }
            SavePreferences();
        }

        internal void SetLinesBack(int hours)
        {
            preferences.LinesBack = Math.Max(0, hours);
            SavePreferences();
        }

        // Once her settings are loaded: the readers pointed at them, and once, what sys.md and lines.md held carried in.
        private void StartMdSettings(bool smoke)
        {
            SysLines.Moved = MdSetting;
            Sayings.RecentSaved = delegate { return preferences == null ? 24 : LinesBack; };
            if (!smoke) StartRemindMe();
            if (!smoke && !preferences.MdSettingsCarried)
            {
                CarryMdSettings(SysLines.Copies(), SideCopies(Sayings.Kept, Sayings.FileName));
                preferences.MdSettingsCarried = true;
                SavePreferences();
            }
        }

        // Each sys.md and lines.md copy, the one in use first: the first value found is kept, every copy tidied.
        private void CarryMdSettings(string[] sysFiles, string[] lineFiles)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in sysFiles)
            {
                Dictionary<string, string> taken = SysLines.TakeMoved(path);
                if (taken == null) continue;
                foreach (KeyValuePair<string, string> one in taken) if (!found.ContainsKey(one.Key)) found[one.Key] = one.Value;
            }
            foreach (KeyValuePair<string, string> one in found) if (MdSetting(one.Key) == null) SetMdSetting(one.Key, one.Value);
            double? recent = null;
            foreach (string path in lineFiles)
            {
                double? one = Sayings.TakeRecent(path);
                if (recent == null) recent = one;
            }
            if (recent != null) SetLinesBack((int)Math.Round(recent.Value));
            if (found.Count > 0 || recent != null) Brain.Log("settings", -1, "sys.md and lines.md: " + found.Count + " settings and " + (recent == null ? "no" : "the") + " Lines come back carried into Settings; each file kept first as a .bak");
        }

        // A side file and its copies on the other side and loose in personalSettings, the one given first.
        private static string[] SideCopies(string kept, string name)
        {
            List<string> found = new List<string>();
            try
            {
                if (string.IsNullOrEmpty(kept)) return found.ToArray();
                string here = Path.GetFullPath(kept);
                found.Add(here);
                string side = Path.GetDirectoryName(here), settings = side == null ? null : Path.GetDirectoryName(side);
                if (settings == null || !string.Equals(Path.GetFileName(settings), Personalities.SettingsName, StringComparison.OrdinalIgnoreCase)) return found.ToArray();
                foreach (string other in new[] { Path.Combine(settings, Personalities.PlainName, name), Path.Combine(settings, Personalities.SenpaiName, name), Path.Combine(settings, name) })
                    if (!string.Equals(Path.GetFullPath(other), here, StringComparison.OrdinalIgnoreCase)) found.Add(other);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return found.ToArray();
        }
    }

    internal sealed partial class Mainframe
    {
        private Entry neverWatch, myCalendar, doomSites, herPrompt, yourPrompt;
        private Slider linesBack;
        private static readonly string[] ComeBackNames = { "Off", "6 h", "12 h", "24 h", "48 h" };

        // Built as one panel, CALENDAR; all but My calendar go to their panels as the page is regrouped (RowHomes).
        private void BuildMdSettings(int y)
        {
            Dictionary<string, Control> rows = HerPanel(MdTree, 0, y, Font);
            myCalendar = MdEntry(rows, "My calendar", SysLines.CalendarKey, "My calendar: the calendar app she opens, or the .ics file or iCal address Remind me reads");
            neverWatch = MdEntry(rows, "Never watch", SysLines.ExcludedKey, "Never watch: apps and sites Watch my screen skips, comma separated");
            doomSites = MdEntry(rows, "Doomscroll sites", Doomscroll.ListKey, "Doomscroll sites: sites and apps the doomscroll guard keeps time on, comma separated");
            herPrompt = MdEntry(rows, "Her prompt", SysLines.SysPromptKey, "Her prompt: what goes in front of her lines");
            yourPrompt = MdEntry(rows, "Your prompt", SysLines.YouPromptKey, "Your prompt: what goes in front of yours");
            BuildRemindMe(rows);
            linesBack = (Slider)rows["Lines come back"];
            linesBack.AccessibleName = "Lines come back: how long before a line she has said can come back";
            foreach (string name in new[] { "My calendar", "Never watch", "Doomscroll sites", "Her prompt", "Your prompt" }) Explain(rows[name], name);
        }

        private Entry MdEntry(Dictionary<string, Control> rows, string name, string key, string said)
        {
            Entry entry = (Entry)rows[name];
            entry.Box.AccessibleName = said;
            entry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseMd(entry, key); } };
            entry.Box.LostFocus += delegate { UseMd(entry, key); };
            return entry;
        }

        private void UseMd(Entry entry, string key)
        {
            if (syncing) return;
            neonApp.SetMdSetting(key, entry.Box.Text);
            if (!entry.Box.Focused) SyncMdSettings();
        }

        private void SyncMdSettings()
        {
            if (!neverWatch.Box.Focused) neverWatch.Box.Text = neonApp.NeverWatchSetting;
            if (!myCalendar.Box.Focused) myCalendar.Box.Text = neonApp.MyCalendar;
            if (!doomSites.Box.Focused) doomSites.Box.Text = neonApp.DoomscrollSites;
            if (!herPrompt.Box.Focused) herPrompt.Box.Text = neonApp.HerPrompt;
            if (!yourPrompt.Box.Focused) yourPrompt.Box.Text = neonApp.YourPrompt;
            linesBack.Value = LinesBackAt(neonApp.LinesBack);
            SyncRemindMe();
        }

        // The step nearest a number of hours, for one carried from lines.md that is not a step.
        private static int LinesBackAt(int hours)
        {
            int best = 0;
            for (int at = 1; at < Companion.LinesBackSteps.Length; at++)
                if (Math.Abs(Companion.LinesBackSteps[at] - hours) < Math.Abs(Companion.LinesBackSteps[best] - hours)) best = at;
            return best;
        }

        internal string MdSettingsShown
        {
            get { return string.Join(" | ", new[] { neverWatch.Box.Text, myCalendar.Box.Text, doomSites.Box.Text, herPrompt.Box.Text, yourPrompt.Box.Text, ComeBackNames[linesBack.Value] }); }
        }

        // Typed into a row as a person would, and let go.
        internal void TypeMd(string name, string text)
        {
            Entry entry = name == "Never watch" ? neverWatch : name == "My calendar" ? myCalendar : name == "Doomscroll sites" ? doomSites : name == "Her prompt" ? herPrompt : yourPrompt;
            string key = entry == neverWatch ? SysLines.ExcludedKey : entry == myCalendar ? SysLines.CalendarKey : entry == doomSites ? Doomscroll.ListKey : entry == herPrompt ? SysLines.SysPromptKey : SysLines.YouPromptKey;
            entry.Box.Text = text;
            UseMd(entry, key);
        }

        internal void SlideLinesBack(int steps) { Press(linesBack, steps); }

        internal string PanelHead(string id)
        {
            Panel panel = FindPanel(id);
            return panel == null ? null : panel.Head.Text.Replace(">", "").Trim();
        }
    }

#if CHECKS
    internal sealed partial class Companion
    {
        // Settings out of sys.md and lines.md: an old pair of files carried once with a spare kept, every reader reading her
        // settings, the rows typed and slid, and each row in its panel on the page.
        private void SmokeMdSettings(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "md-settings", Personalities.SettingsName);
            string plain = Path.Combine(folder, Personalities.PlainName), other = Path.Combine(folder, Personalities.SenpaiName);
            Directory.CreateDirectory(plain);
            Directory.CreateDirectory(other);
            string sys = Path.Combine(plain, SysLines.FileName), sysOther = Path.Combine(other, SysLines.FileName), lines = Path.Combine(plain, Sayings.FileName);
            string[] was = { preferences.NeverWatch, preferences.MyCalendar, preferences.DoomscrollSites, preferences.HerPrompt, preferences.YourPrompt };
            int linesWas = preferences.LinesBack;
            List<string> wrong = new List<string>();
            try
            {
                string nl = "\r\n";
                File.WriteAllText(sys, string.Join(nl, new[] { "# Her system lines", "", "############### app settings", "## Never watch these", "", ">! Programs Watch my screen skips.", "",
                    "never watch:          chrome, discord", "", "## Her calendar", "", ">! The app she opens.", "", "my calendar:          Proton Calendar", "",
                    "## Doomscroll guard", "", "doomscroll sites:     tiktok, twitch", "", "", "############### convo settings", "## What goes in front of a line", "",
                    "sys prompt:           Capri: ", "you prompt:           > you: ", "", "## What she says herself", "", "hello morning:        Hi.", "goodbye:              Bye.",
                    "broken:               Oops.", "", "## How she comes and goes", "", "personality lines:    1", "", "## The labels after it", "", "pets you:             pets you", "" }));
                File.WriteAllText(sysOther, string.Join(nl, new[] { "# Her system lines", "", "never watch:          slack", "my calendar:          Other", "pets you:             pets you", "" }));
                File.WriteAllText(lines, string.Join(nl, new[] { "# Her lines", "", "## settings", "", ">! recent hours: how long.", "", "recent hours: 12", "", "## hello", "", "hey there", "" }));
                preferences.NeverWatch = preferences.MyCalendar = preferences.DoomscrollSites = preferences.HerPrompt = preferences.YourPrompt = null;
                preferences.LinesBack = 24;
                CarryMdSettings(new[] { sys, sysOther }, new[] { lines });
                if (preferences.NeverWatch != "chrome, discord" || preferences.MyCalendar != "Proton Calendar" || preferences.DoomscrollSites != "tiktok, twitch" || preferences.HerPrompt != "Capri:" || preferences.YourPrompt != null || LinesBack != 12)
                    wrong.Add("carried: " + string.Join(" | ", new[] { preferences.NeverWatch, preferences.MyCalendar, preferences.DoomscrollSites, preferences.HerPrompt, preferences.YourPrompt, LinesBack.ToString() }));
                if (!SysLines.Skipped("Discord.exe", "") || SysLines.CalendarNamed() != "Proton Calendar" || SysLines.Prefix(SysLines.SysMark) != "Capri: " || SysLines.Prefix(SysLines.YouMark) != SysLines.YouMark || Sayings.RecentHours != 12)
                    wrong.Add("her readers don't read her settings: " + SysLines.Skipped("Discord.exe", "") + ", " + SysLines.CalendarNamed() + ", " + SysLines.Prefix(SysLines.SysMark) + ", " + Sayings.RecentHours);
                string sysAfter = File.ReadAllText(sys), otherAfter = File.ReadAllText(sysOther), linesAfter = File.ReadAllText(lines);
                foreach (string gone in new[] { "never watch", "my calendar", "doomscroll sites", "sys prompt", "you prompt", "hello morning", "goodbye", "broken", "personality lines", "## Never watch these", "## What she says herself", "## How she comes and goes", "app settings" })
                    if (sysAfter.IndexOf(gone, StringComparison.OrdinalIgnoreCase) >= 0) wrong.Add("sys.md still holds " + gone);
                if (sysAfter.IndexOf("pets you", StringComparison.Ordinal) < 0 || sysAfter.IndexOf("## The labels after it", StringComparison.Ordinal) < 0) wrong.Add("sys.md lost its labels");
                if (otherAfter.IndexOf("never watch", StringComparison.Ordinal) >= 0 || otherAfter.IndexOf("pets you", StringComparison.Ordinal) < 0) wrong.Add("the other side's sys.md wasn't tidied the same: " + otherAfter);
                if (linesAfter.IndexOf("recent hours", StringComparison.Ordinal) >= 0 || linesAfter.IndexOf("## settings", StringComparison.Ordinal) >= 0 || linesAfter.IndexOf("hey there", StringComparison.Ordinal) < 0) wrong.Add("lines.md: " + linesAfter);
                foreach (string kept in new[] { sys, sysOther, lines })
                    if (!File.Exists(kept + ".bak") || SpareFiles.Of(kept).Count != 1) wrong.Add(Path.GetFileName(kept) + " has " + SpareFiles.Of(kept).Count + " spares");
                if (File.ReadAllText(sys + ".bak").IndexOf("chrome, discord", StringComparison.Ordinal) < 0 || File.ReadAllText(lines + ".bak").IndexOf("recent hours: 12", StringComparison.Ordinal) < 0) wrong.Add("a spare isn't the file as it was");
                // A second carry finds nothing and keeps no second spare.
                CarryMdSettings(new[] { sys, sysOther }, new[] { lines });
                if (SpareFiles.Of(sys).Count != 1 || SpareFiles.Of(lines).Count != 1 || preferences.NeverWatch != "chrome, discord") wrong.Add("a second carry changed something");
                string fresh = SysLines.Text;
                foreach (string gone in new[] { "never watch", "my calendar", "doomscroll sites", "sys prompt", "hello morning", "goodbye", "broken", "personality lines" })
                    if (fresh.IndexOf(gone, StringComparison.OrdinalIgnoreCase) >= 0) wrong.Add("a fresh sys.md holds " + gone);
                if (Sayings.Text.IndexOf("recent hours", StringComparison.OrdinalIgnoreCase) >= 0) wrong.Add("a fresh lines.md holds recent hours");
                // The rows, as a person uses them.
                mainframe.ShowSettings(false);
                mainframe.Sync();
                if (mainframe.MdSettingsShown != "chrome, discord | Proton Calendar | tiktok, twitch | Capri: | > you: | 12 h") wrong.Add("the rows show " + mainframe.MdSettingsShown);
                mainframe.TypeMd("Never watch", "slack");
                mainframe.TypeMd("Doomscroll sites", Doomscroll.Stock);
                mainframe.TypeMd("Her prompt", "");
                if (preferences.NeverWatch != "slack" || LoadPreferences().NeverWatch != "slack" || preferences.DoomscrollSites != null || preferences.HerPrompt != null || !SysLines.Skipped("slack", ""))
                    wrong.Add("typed rows: " + preferences.NeverWatch + ", " + preferences.DoomscrollSites + ", " + preferences.HerPrompt);
                mainframe.SlideLinesBack(-9);
                if (LinesBack != 0 || Sayings.RecentHours != 0 || LoadPreferences().LinesBack != 0) wrong.Add("Lines come back's Off: " + LinesBack);
                mainframe.SlideLinesBack(3);
                if (LinesBack != 24) wrong.Add("Lines come back's 24 h: " + LinesBack);
                foreach (string[] row in new[] { new[] { "WATCH/Never watch", "WATCH" }, new[] { "DOOMSCROLL/Doomscroll sites", "DOOMSCROLL" }, new[] { "GENERAL SETTINGS/Her prompt", "GENERAL SETTINGS" },
                    new[] { "GENERAL SETTINGS/Your prompt", "GENERAL SETTINGS" }, new[] { "CAPRI/Lines come back", "CAPRI" }, new[] { "CALENDAR/My calendar", "CALENDAR" } })
                    if (mainframe.RowPanel(row[0]) != row[1]) wrong.Add(row[0] + " is in " + mainframe.RowPanel(row[0]));
                if (mainframe.PanelHead("CAPRI") != "CHARACTER" || mainframe.PanelHead("CALENDAR") != "CALENDAR") wrong.Add("headings: " + mainframe.PanelHead("CAPRI") + ", " + mainframe.PanelHead("CALENDAR"));
                string overlap = mainframe.PageOverlap();
                if (overlap != null) wrong.Add(overlap);
            }
            finally
            {
                preferences.NeverWatch = was[0]; preferences.MyCalendar = was[1]; preferences.DoomscrollSites = was[2]; preferences.HerPrompt = was[3]; preferences.YourPrompt = was[4];
                preferences.LinesBack = linesWas;
                SavePreferences();
                mainframe.Sync();
                mainframe.ShowSettings(false);
            }
            if (wrong.Count > 0) throw new Exception("Settings out of the .md files went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS settings out of sys.md and lines.md: never watch, my calendar, doomscroll sites, the two prompts and recent hours carried into Settings once, each file kept first as a .bak and both sides tidied, the hello, goodbye and broken lines dropped; her readers read Settings; the rows type and slide into her settings, each in its panel, CAPRI shown as CHARACTER, nothing overlapping");
        }
    }
#endif
}
