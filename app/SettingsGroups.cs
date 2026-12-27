using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Settings as a pick list (3786): a key per group on the left, the picked group's sections on the right. A group only
    // places the controls its panels built, so a row two groups name is one control and always shows the same setting.
    internal sealed partial class Mainframe
    {
        private sealed class Group
        {
            internal string Name;
            internal Key Pick;
            // Each section: its band's title, then what it shows, one line each (Lines reads them).
            internal readonly List<KeyValuePair<string, object[]>> Sections = new List<KeyValuePair<string, object[]>>();
            internal Group Add(string title, params object[] lines) { Sections.Add(new KeyValuePair<string, object[]>(title, lines)); return this; }
        }

        private readonly List<Group> pickGroups = new List<Group>();
        private Group pickedGroup;
        // Where each control of the picked group stands on the page, unscaled, and how far the page runs.
        private readonly Dictionary<Control, int> groupTops = new Dictionary<Control, int>();
        private int groupReach;
        // The section bands, by title; made once, the ones a mod's panel needs when it comes.
        private readonly Dictionary<string, Head> bands = new Dictionary<string, Head>();
        // Controls given another width here, so the panels' view can give theirs back; and a line of keys' own places.
        private readonly HashSet<Control> stretched = new HashSet<Control>();
        private readonly Dictionary<Control, int> spreadLeft = new Dictionary<Control, int>(), spreadWide = new Dictionary<Control, int>();
        private readonly Dictionary<Control, LayoutItem> designOf = new Dictionary<Control, LayoutItem>();
        private int designSeen;

        // The pick list's keys and how far a row's name moves right to clear them. Values keep the window's right edge.
        private const int PickLeft = 34, PickWide = 120, PickTall = 36, PickPitch = 40, PickTop = 100;
        private const int NamesRight = 168;
        // Values stop this far inside the design's right edge, clear of the frame.
        private const int ValueIn = 12;
        // The armour over the pick list and the rows (2651): a title plate each over the room they head; no inner borders.
        private const int PlateTop = 56, PlateTall = 28, WellTop = 88, WellLeft = 22, WellGap = 6, WellRim = 22;
        // A control starting left of this is on a row's name side; at or right of it, on its value side.
        private const int ValueSide = 160;
        private const int GroupTop = 108, BandToRow = 30, GroupGap = 12;

        // A group's line: a row's words, "PANEL/words", "^words" for a start, "*PANEL" for a whole panel, "!words" for
        // a row left out, or the control, for a row whose words change (Listen for, the personality key).
        private void BuildGroups()
        {
            // Each group holds every setting of its kind, even one another group holds too (the same control, so turning it
            // off in one turns it off in all). A button that opens another window ends its section.
            pickGroups.Add(new Group { Name = "You" }
                .Add("ABOUT YOU", "What should she call you?", nickname, "Pronouns")
                .Add("YOUR PROMPT", "Your prompt")
                .Add("HER FILES", personalityKey, "Obsidian vault"));
            pickGroups.Add(new Group { Name = "General" }
                .Add("MAINFRAME", "Save Mainframe position", "Always on top", "Mainframe size", "Mainframe colours", "Custom colours...")
                .Add("STARTUP", "Start with Windows", "Glitch in at startup", "Show on Discord")
                .Add("EVERY SWITCH", "Toggles...")
                .Add("PERFORMANCE", "Power saver", "GENERAL SETTINGS/Frame rate", "Keep PC awake for jobs")
                .Add("SETTINGS FILE", "Export settings"));
            pickGroups.Add(new Group { Name = "Brain" }
                .Add("MODEL", "Code/Husk Mode", "Thinking", "Custom model name", "^Custom model note", "Cloud model lock")
                .Add("HOW SHE TALKS", "Cognition engine", "Replies", "Max reply", "Verbosity", "Follow-up messages", "Bubble", "Lines come back")
                .Add("MEMORY", "Memory", "Memory size", "Remember our chats", "Remember what she sees", "Watch-along memory", "Open her memories")
                .Add("PROMPTS", "Her prompt", "Your prompt")
                .Add("ADVANCED", "Extra request JSON"));
            pickGroups.Add(new Group { Name = "Companion" }
                .Add("HER", personalityKey, "Hologram", "CAPRI/Size", "Legacy stand")
                .Add("TOUCH", "Interaction stroke")
                .Add("MOVES", "Mini player", "Wander", "Dance to music", "Pop-ins", "Pop-in times", "Sleep")
                .Add("MOOD", "Chaos when upset", "Mood pranks", "Jealous of other AIs")
                .Add("WHILE YOU'RE AWAY", "Explore while I'm away", "Explore after"));
            pickGroups.Add(new Group { Name = "Chat" }
                .Add("HEARING", talkBar)
                .Add(ChatPanelName, "Cognition engine", "Interaction stroke", "Comments", "Live reactions", "Conversation gap min", "Conversation gap max", "Banter", "Replies", "Follow-up messages", "Bubble", "Lines come back")
                .Add("FOCUS & QUIET", "Mute her", "Quiet timer", "Focus mode", "Sleep", FocusLabel)
                .Add("WATCH", "Watch my screen", "Never watch", "Screens", "Every", "Watch-along memory", "Remember what she sees")
                .Add("CHECK-INS", "Remind me", "Check in on me", "Pop-ins", "Pop-in times", "Water", "Stretch", "Look away", "Sleep nudge", "Meals", "Game break", "Edit check-in lines")
                .Add("MOOD & ACTIONS", "Doomscroll sites", "Scroll limit", "Pranks", "Mood pranks", "Chaos when upset", "Jealous of other AIs", "Close other AIs for me", "Apps she may close")
                .Add("GAMES", "Gaming Mode", "Game sounds", "Talk in full screen", "Fast hands in games", "Instant reflex")
                .Add(ChatOrderTitle, "*" + ChatOrderTitle));
            pickGroups.Add(new Group { Name = "Check-ins" }
                .Add("CHECK-INS", "Check in on me", "Pop-ins", "Pop-in times", "Water", "Stretch", "Look away", "Sleep nudge", "Meals", "Game break", "Edit check-in lines")
                .Add("CALENDAR", "Remind me", "My calendar")
                .Add("WEATHER", "Weather", "City"));
            pickGroups.Add(new Group { Name = "Focus & quiet" }
                .Add("FOCUS & QUIET", "Mute her", "Quiet timer", "Focus mode", "Sleep", "^Quiet:", FocusLabel)
                .Add("HOW OFTEN SHE SPEAKS UP", "Comments", "Live reactions", "Follow-up messages", "Check in on me", "Pop-ins", "Chimes")
                .Add("DOOMSCROLL", "Doomscroll sites", "Scroll limit")
                .Add("FULL SCREEN", "Talk in full screen", "Hide in full screen", "Mini player over full screen"));
            pickGroups.Add(new Group { Name = "Voice" }
                .Add("HER VOICE", layersKey, "VOICE/Pitch", "VOICE/Speed", "VOICE/Robot", "VOICE/Glitch", "Volume", "I speak", "She answers in", "Free voice in games")
                .Add("HEARING", listenNeon, micModeKey, "Listen window", "Hearing", micMeterName, micAuto, "Call mode (beta)", talkBar)
                .Add("HER VOICE IN YOUR MIC", "VOICE/Her voice in your mic", "^Needs VB-CABLE", mixInput, mixOutput, "^Her voice in your mic:", micLoudness)
                .Add("VOICE KEYS", "^Talk:", "^Push to talk:", "^Mic toggle:"));
            pickGroups.Add(new Group { Name = "Sounds" }
                .Add("SOUNDS", "Volume", "VOICE/Sounds", "Typing sound", "Game sounds")
                .Add("CHIMES", "Chimes", "Sound set", "Chime volume", "Message sent", "Heard you", "Listening")
                .Add("MUSIC", "Music app", "Dance to music"));
            pickGroups.Add(new Group { Name = "Privacy" }
                .Add("WATCH", "Watch my screen", "Never watch", "Screens", "Every", "Watch-along memory", "Remember what she sees")
                .Add("HEARING", listenNeon, "Call mode (beta)")
                .Add("WHAT SHE KEEPS", "Remember our chats", "Memory", "Open her memories", security, "^Security note")
                .Add("ON YOUR PC", "Use her cursor", "Close other AIs for me", "Apps she may close")
                .Add("WHILE YOU'RE AWAY", "Explore while I'm away", "Explore after")
                .Add("ONLINE", "Show on Discord", "Cloud model lock"));
            pickGroups.Add(new Group { Name = "Desktop" }
                .Add("HER ON SCREEN", "Mini player", "Wander", "Pop-ins", "Pop-in times", "Dance to music", "Sleep", "Hologram", "CAPRI/Size", "Legacy stand", "Glitch in at startup")
                .Add("FULL SCREEN", "Talk in full screen", "Hide in full screen", "Mini player over full screen")
                .Add("MAINFRAME", "Always on top", "Save Mainframe position", "Mainframe size")
                .Add("APPS", "Use her cursor", "Music app")
                .Add("SCREENSAVER", "*SCREENSAVER"));
            pickGroups.Add(new Group { Name = "Games" }
                .Add("PLAY", "Play...", "Gaming Mode", "Comments", "Conversation gap min", "Conversation gap max", "Banter", "Live reactions", "Game sounds", "Talk in full screen", "Fast hands in games", "Instant reflex", "Game break", "Mute her")
                .Add("WHILE YOU PLAY", "Power saver", "Free voice in games", "Hide in full screen", "Mini player over full screen")
                .Add("CLIPS", "Clip my games", "Save big moments", "Save folder", clipPath, "Open clips folder", "Default length", "CLIPS/Frame rate", "Resolution", "Video bitrate")
                .Add("GAME KEYS", "^Gaming Mode:"));
            pickGroups.Add(new Group { Name = "Keys" }.Add("KEYS", "!Mic mode", "*KEYS"));
            pickGroups.Add(new Group { Name = "Danger zone" }.Add("DANGER ZONE", "*DANGER ZONE"));
            for (int i = 0; i < pickGroups.Count; i++)
            {
                Group group = pickGroups[i];
                group.Pick = Make(group.Name, PickLeft, PickTop + i * PickPitch, PickWide, PickTall, delegate { PickGroup(group); }, "Settings: " + group.Name);
                group.Pick.AccessibleName = group.Name + " settings";
                group.Pick.Icon = PickIcons[i];
                pickKeys.Add(group.Pick);
                group.Pick.Left += PickAway;
                foreach (KeyValuePair<string, object[]> section in group.Sections) SectionBand(section.Key);
            }
            pickedGroup = pickGroups[0];
            pickedGroup.Pick.Picked = true;
        }

        // Off the page the pick list stands past every other off-page row, so its keys never sit on one.
        private int PickAway { get { return Far + Scaled(2000); } }

        // Each group's icon on its key, in the order the groups are made.
        private static readonly string[] PickIcons = { "person", "settings", "hologram", "heart", "talk", "check", "focus", "calls", "music", "watch", "layout", "gaming", "type", "activity" };

        // The page's plates, drawn once per size, scale, colours and group picked, then copied behind each control.
        private Bitmap settingsArmour;
        private string settingsArmourFor;

        internal string ArmourKey { get { return GroupsOn && paged && pickedGroup != null ? pickedGroup.Name : ""; } }

        // Where the page's rows show from: under the plates.
        private int SettingsTop { get { return Armour.On && GroupsOn && paged ? WellTop : Armour.On ? Math.Max(TitleTall, Armour.HeaderTall) : TitleTall; } }

        private void SettingsArmour(Graphics graphics, float s)
        {
            Size size = ClientSize;
            if (size.Width <= 0 || size.Height <= 0 || pickedGroup == null) return;
            string drawnFor = size + "|" + s + "|" + Neon.PaletteStamp + "|" + pickedGroup.Name;
            if (settingsArmour == null || settingsArmourFor != drawnFor)
            {
                Bitmap made = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics paint = Graphics.FromImage(made))
                {
                    paint.SmoothingMode = SmoothingMode.AntiAlias;
                    float split = (PickLeft + PickWide + 12) * s, bottom = size.Height - WellRim * s;
                    RectangleF left = RectangleF.FromLTRB(WellLeft * s, WellTop * s, split, bottom);
                    RectangleF right = RectangleF.FromLTRB(split + WellGap * s, WellTop * s, size.Width - WellRim * s, bottom);
                    Font font = bands.Count > 0 ? bands.Values.First().Font : Font;
                    foreach (KeyValuePair<RectangleF, string> part in new[] { new KeyValuePair<RectangleF, string>(left, "SETTINGS"), new KeyValuePair<RectangleF, string>(right, pickedGroup.Name.ToUpperInvariant()) })
                    {
                        RectangleF plate = new RectangleF(part.Key.X, PlateTop * s, part.Key.Width, PlateTall * s);
                        Armour.Plate(paint, plate, s);
                        // Centred on the plate's face, which sits above its shadow.
                        TextRenderer.DrawText(paint, part.Value, font, Rectangle.Round(RectangleF.FromLTRB(plate.X + 16 * s, plate.Y, plate.Right - 16 * s, plate.Bottom - 4 * s)), White,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    }
                }
                if (settingsArmour != null) settingsArmour.Dispose();
                settingsArmour = made;
                settingsArmourFor = drawnFor;
            }
            graphics.DrawImageUnscaled(settingsArmour, 0, 0);
        }

        // The page's scroll thumb: in the armour, inside the rows' well right of the values and only as tall as the rows'
        // room, clear of the well's edge and the frame's rail; otherwise where it always ran.
        private RectangleF ThumbWay(float s, RectangleF plain)
        {
            if (!Armour.On || !GroupsOn || !paged) return plain;
            float top = (WellTop + 14) * s;
            return new RectangleF(Width - (WellRim + 8) * s - plain.Width, top, plain.Width, Height - top - (WellRim + 14) * s);
        }

        // A section's band, made once and kept with the page's other rows.
        private Head SectionBand(string title)
        {
            Head head;
            if (bands.TryGetValue(title, out head)) return head;
            int laid = layout.Count;
            head = Section(title + " >", 0, 0);
            head.Span = 744 - NamesRight - 24 - ValueIn;
            head.UseMnemonic = false;
            bands[title] = head;
            built[head] = 0;
            pageLeft.Add(new KeyValuePair<Control, int>(head, head.Left));
            Scrolls(head);
            head.Left += Far;
            if (loaded)
            {
                RememberLayout(head);
                for (int i = laid; i < layout.Count; i++) layout[i].Apply(unit, layoutFallback);
            }
            return head;
        }

        private void PickGroup(Group group)
        {
            if (group == null) return;
            foreach (Group one in pickGroups) { one.Pick.Picked = one == group; one.Pick.Invalidate(); }
            pickedGroup = group;
            HideSearch();
            ScrollPage(0);
            Restack();
        }

        // The pick list stays put while the rows scroll, when the window has room for all of it; on a short screen it
        // scrolls with the rows so none is out of reach.
        private int PicksBottom { get { return PickTop + (pickGroups.Count - 1) * PickPitch + PickTall; } }
        private bool PicksPinned { get { return GroupsOn && paged && PicksBottom + 24 <= pageView; } }
        private readonly HashSet<Control> pickKeys = new HashSet<Control>();
        private int Shift(Control control, int shift) { return PicksPinned && pickKeys.Contains(control) ? 0 : shift; }

        // Whether a Settings control shows in the group picked.
        private bool ShowsInGroup(Control control) { return !GroupsOn || groupTops.ContainsKey(control); }

        // The pick list is on once it is built; before, the page lays out as its panels stack.
        private bool GroupsOn { get { return pickGroups.Count > 0 && !panelsView; } }
        private bool panelsView;

        // A control's place across the page: its column's place made one column's, names moved right of the pick list and
        // values to the window's right edge.
        private int GroupLeft(Control control, int left)
        {
            int spread;
            if (spreadLeft.TryGetValue(control, out spread)) return spread;
            int at = left >= Column ? left - Column : left;
            return at < ValueSide ? at + NamesRight : at + Column - ValueIn;
        }

        // The pick list's keys, and the page's controls across: a wide row stretched once to the window's right edge.
        private void PlaceGroups()
        {
            foreach (Group group in pickGroups)
            {
                group.Pick.Left = Scaled(PickLeft) + (paged ? 0 : PickAway);
                Reachable(group.Pick, paged);
            }
            if (designSeen != layout.Count)
            {
                foreach (LayoutItem item in layout) designOf[item.Control] = item;
                designSeen = layout.Count;
            }
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                LayoutItem item;
                Label label = control as Label;
                if (control is Head || (label != null && label.AutoSize) || !designOf.TryGetValue(control, out item)) continue;
                // Input is narrower while Get VB-CABLE shares its row (FitMixInput).
                int at = entry.Value >= Column ? entry.Value - Column : entry.Value, wide = control == mixInput ? (cableOffered ? 208 : 328) : item.DesignWidth, spread;
                if (spreadWide.TryGetValue(control, out spread)) wide = spread;
                else if (at < ValueSide && at + wide > ValueAt + 8) wide += Column - NamesRight - ValueIn;
                else if (!stretched.Contains(control)) continue;
                stretched.Add(control);
                if (control.Width != Scaled(wide)) control.Width = Scaled(wide);
            }
        }

        private static readonly MethodInfo stateOf = typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic);

        // Shown by its own say, whether or not its window is up yet.
        private static bool Wanted(Control control)
        {
            // A name with no words is a spacer, not a line.
            Label label = control as Label;
            if (label != null && string.IsNullOrEmpty(label.Text)) return false;
            try { return (bool)stateOf.Invoke(control, new object[] { 2 }); }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); return control.Visible; }
        }

        // A control's place in its panel, lifted as the panel lifts it.
        private int Inside(Control control)
        {
            Panel panel = panelOf[control];
            return panel.Offsets[control] - (panel == liftPanel && lifting.Contains(control) ? lifted : 0);
        }

        // What one line of a group names: the controls on that row of its panel.
        private Control Anchor(object line)
        {
            Control direct = line as Control;
            if (direct != null) return panelOf.ContainsKey(direct) ? direct : null;
            string words = line as string;
            if (string.IsNullOrEmpty(words)) return null;
            string panelId = null;
            bool starts = words.StartsWith("^", StringComparison.Ordinal);
            if (starts) words = words.Substring(1);
            int slash = words.IndexOf('/');
            if (slash > 0 && words.Substring(0, slash).ToUpperInvariant() == words.Substring(0, slash)) { panelId = words.Substring(0, slash); words = words.Substring(slash + 1); }
            Control found = null;
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                Panel panel;
                if (control is Head || dropped.Contains(control) || !panelOf.TryGetValue(control, out panel)) continue;
                if (panelId != null && panel.Id != panelId && panel.Head.Shown != panelId) continue;
                string text = control.Text ?? "";
                if (starts ? !text.StartsWith(words, StringComparison.Ordinal) : text != words) continue;
                // A row's name wins over a key with the same words, so the line is the row's.
                if (found == null || (control is Label && !(found is Label))) found = control;
            }
            return found;
        }

        // A group's lines as the controls on each, in order; a whole panel's rows line by line.
        private List<List<Control>> Lines(object[] named)
        {
            List<List<Control>> lines = new List<List<Control>>();
            HashSet<Control> taken = new HashSet<Control>();
            foreach (object line in named)
            {
                string words = line as string;
                // "!words" leaves that row out of the lines after it: Mic mode shows in Voice, not in Keys.
                if (words != null && words.StartsWith("!", StringComparison.Ordinal))
                {
                    Control left = Anchor(words.Substring(1));
                    if (left != null) Line(left, taken);
                    continue;
                }
                if (words != null && words.StartsWith("*", StringComparison.Ordinal))
                {
                    Panel whole = null;
                    foreach (List<Panel> list in columns) foreach (Panel panel in list) if (panel.Id == words.Substring(1) || panel.Head.Shown == words.Substring(1)) whole = panel;
                    if (whole == null) continue;
                    List<Control> rows = new List<Control>();
                    foreach (Control row in whole.Offsets.Keys) if (row != whole.Head && !dropped.Contains(row) && !taken.Contains(row)) rows.Add(row);
                    rows.Sort(delegate(Control a, Control b) { return Inside(a).CompareTo(Inside(b)); });
                    while (rows.Count > 0)
                    {
                        List<Control> one = Line(rows[0], taken);
                        if (one.Count == 0) { rows.RemoveAt(0); continue; }
                        lines.Add(one);
                        rows.RemoveAll(row => taken.Contains(row));
                    }
                    continue;
                }
                Control anchor = Anchor(line);
                if (anchor == null || taken.Contains(anchor)) continue;
                List<Control> on = Line(anchor, taken);
                if (on.Count > 0) lines.Add(on);
            }
            return lines;
        }

        // Where a control's row starts in its panel: a name sits 6 px into its row, a switch, slider or key 3.
        private int RowY(Control control) { return Inside(control) - (control is Label ? 6 : 3); }

        // The controls on the anchor's row of its panel, not taken yet.
        private List<Control> Line(Control anchor, HashSet<Control> taken)
        {
            List<Control> on = new List<Control>();
            Panel panel = panelOf[anchor];
            int line = RowY(anchor);
            foreach (Control row in panel.Offsets.Keys)
            {
                if (row == panel.Head || dropped.Contains(row) || taken.Contains(row)) continue;
                // A switch names itself: another switch on the same row is another setting sharing its place (Free voice
                // in games and Call mode take turns there).
                if (row != anchor && row is Toggle && anchor is Toggle) continue;
                if (Math.Abs(RowY(row) - line) <= 2) on.Add(row);
            }
            foreach (Control row in on) taken.Add(row);
            return on;
        }

        // The picked group's rows stacked under their bands; a line with nothing shown takes no room, and a section with no
        // line shown, nor its band. A panel a mod or they added that no group names goes at the foot of General.
        private void LayGroup()
        {
            groupTops.Clear();
            spreadLeft.Clear();
            spreadWide.Clear();
            if (pickedGroup == null) { groupReach = 0; return; }
            List<KeyValuePair<string, object[]>> sections = new List<KeyValuePair<string, object[]>>(pickedGroup.Sections);
            if (pickedGroup == pickGroups[1]) foreach (Panel extra in Unnamed()) sections.Add(new KeyValuePair<string, object[]>(extra.Head.Shown, new object[] { "*" + extra.Id }));
            int y = GroupTop;
            foreach (KeyValuePair<string, object[]> section in sections)
            {
                List<List<Control>> lines = Lines(section.Value);
                lines.RemoveAll(line => !line.Exists(Wanted));
                if (lines.Count == 0) continue;
                Head band = SectionBand(section.Key);
                groupTops[band] = y;
                y += BandToRow;
                foreach (List<Control> line in lines)
                {
                    int lineTop = int.MaxValue, bottom = int.MinValue;
                    foreach (Control row in line) if (Wanted(row)) { lineTop = Math.Min(lineTop, RowY(row)); bottom = Math.Max(bottom, Inside(row) + (int)Math.Round(row.Height / Unit())); }
                    foreach (Control row in line) groupTops[row] = y + Inside(row) - lineTop;
                    Spread(line);
                    y += Math.Max(bottom - lineTop + 3, 16);
                }
                y += GroupGap;
            }
            groupReach = y + 24;
            // Only the picked group's bands are up; the rest wait off the page, hidden, so none lies over another there.
            foreach (Head band in bands.Values) band.Visible = groupTops.ContainsKey(band);
        }

        // A line of keys only (Her personality, MD editor and Her folder; Play... and Controls) shares the row evenly.
        private void Spread(List<Control> line)
        {
            List<Control> keys = line.FindAll(Wanted);
            if (keys.Count < 2 || !keys.TrueForAll(one => one is Key)) return;
            // Two keys share it only when built alike (Export and Import, Play... and Controls); Output keeps How to beside it.
            if (keys.Count == 2 && Math.Abs(keys[0].Width - keys[1].Width) > Scaled(12)) return;
            keys.Sort(delegate(Control a, Control b) { return a.Left.CompareTo(b.Left); });
            const int gap = 8, from = 28 + NamesRight, to = 356 + Column - ValueIn;
            int wide = (to - from - gap * (keys.Count - 1)) / keys.Count;
            for (int i = 0; i < keys.Count; i++) { spreadLeft[keys[i]] = from + i * (wide + gap); spreadWide[keys[i]] = wide; }
        }

        // The page's panels no group names: a mod's and their own.
        private List<Panel> Unnamed()
        {
            HashSet<string> named = new HashSet<string>();
            foreach (Group group in pickGroups)
                foreach (KeyValuePair<string, object[]> section in group.Sections)
                    foreach (object line in section.Value) { string words = line as string; if (words != null && words.StartsWith("*", StringComparison.Ordinal)) named.Add(words.Substring(1)); }
            List<Panel> found = new List<Panel>();
            foreach (List<Panel> list in columns)
                foreach (Panel panel in list)
                    if ((panel.Mod != null || panel.Id.StartsWith(Companion.OwnPrefix, StringComparison.Ordinal)) && !named.Contains(panel.Id) && !named.Contains(panel.Head.Shown)) found.Add(panel);
            return found;
        }

        // Search points to the actual page, not the panel that originally built a row.
        private Group GroupOf(Control control)
        {
            if (control == gameMute || control == quietSwitch || control == focusSwitch || control == focusKey)
                return pickGroups.Find(one => one.Name == "Focus & quiet");
            foreach (Group group in pickGroups)
            {
                foreach (KeyValuePair<string, object[]> section in group.Sections)
                    foreach (List<Control> line in Lines(section.Value))
                        if (line.Contains(control)) return group;
            }
            foreach (Panel extra in Unnamed()) if (extra.Offsets.ContainsKey(control)) return pickGroups[1];
            return null;
        }

#if CHECKS
        // Every row of the page by its panel, place and words, with the groups that show it: what the coverage check reads.
        internal string GroupsReport(out int unplaced)
        {
            Dictionary<Control, List<string>> shownIn = new Dictionary<Control, List<string>>();
            foreach (Group group in pickGroups)
                foreach (KeyValuePair<string, object[]> section in group.Sections)
                    foreach (List<Control> line in Lines(section.Value))
                        foreach (Control row in line)
                        {
                            List<string> names;
                            if (!shownIn.TryGetValue(row, out names)) shownIn[row] = names = new List<string>();
                            if (!names.Contains(group.Name)) names.Add(group.Name);
                        }
            List<string> lines = new List<string>();
            unplaced = 0;
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                Panel panel;
                if (control is Head || dropped.Contains(control) || !panelOf.TryGetValue(control, out panel)) continue;
                List<string> names;
                bool placed = shownIn.TryGetValue(control, out names);
                if (!placed && Steerable(control)) unplaced++;
                lines.Add((placed ? string.Join(", ", names.ToArray()) : Steerable(control) ? "UNPLACED" : "-") + " | " + panel.Id + " " + Inside(control) + " | " + control.GetType().Name + " \"" + control.Text + "\"" + (Wanted(control) ? "" : " hidden") + " at " + control.Left + "," + control.Top + " w" + control.Width);
            }
            return string.Join("\r\n", lines.ToArray());
        }

        // The page as its panels stack, two columns, for the checks of the panels themselves; stretched rows back to their
        // width. Off again, the pick list lays the page.
        internal bool PanelsView
        {
            get { return panelsView; }
            set
            {
                if (panelsView == value) return;
                panelsView = value;
                if (value)
                {
                    foreach (Control control in stretched) { LayoutItem item; if (designOf.TryGetValue(control, out item)) control.Width = Scaled(item.DesignWidth); }
                    stretched.Clear();
                    spreadLeft.Clear();
                    spreadWide.Clear();
                    groupTops.Clear();
                }
                foreach (Group group in pickGroups) if (value) group.Pick.Left = Scaled(PickLeft) + PickAway;
                // The bands are the pick list's: off the page while it stacks as panels.
                foreach (Head band in bands.Values)
                {
                    pageLeft.RemoveAll(entry => entry.Key == band);
                    if (value) { band.Left = Scaled(28) + Far; band.Visible = false; }
                    else pageLeft.Add(new KeyValuePair<Control, int>(band, 28));
                }
                FoldsChanged();
            }
        }

        internal string[] GroupNames { get { List<string> names = new List<string>(); foreach (Group group in pickGroups) names.Add(group.Name); return names.ToArray(); } }

        internal void PickGroupNamed(string name) { PickGroup(pickGroups.Find(one => one.Name == name)); }
        // A picture cut to the window's own shape, as the screen shows it: DrawToBitmap leaves the cut corners in.
        private static void CutToShape(Bitmap picture, Control window)
        {
            if (window.Region == null) return;
            using (Graphics paint = Graphics.FromImage(picture))
            using (Region outside = new Region(new Rectangle(Point.Empty, picture.Size)))
            {
                outside.Exclude(window.Region);
                paint.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                using (Brush clear = new SolidBrush(Color.Transparent)) paint.FillRegion(clear, outside);
            }
        }

        private static void Before(Control window, string path)
        {
            window.Invalidate(true);
            Application.DoEvents();
            using (Bitmap shotOf = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(shotOf, new Rectangle(Point.Empty, window.Size));
                CutToShape(shotOf, window);
                shotOf.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Each group picked in turn and its top drawn to a picture, with the report beside them; fails on a setting no group shows.
        internal void CheckGroups(List<string> checks, string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            bool shownWas = Visible, panelsWas = PanelsView;
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, "before"));
            // Before: the page as its panels stacked, with the plain finish.
            Armour.On = false;
            PanelsView = true;
            try
            {
                Restore();
                ShowSettings(true);
                Application.DoEvents();
                Before(this, System.IO.Path.Combine(folder, "before", "Settings.png"));
                ShowSettings(false);
                Application.DoEvents();
                Before(this, System.IO.Path.Combine(folder, "before", "Front.png"));
                ShowSetupPage(true);
                Application.DoEvents();
                Before(this, System.IO.Path.Combine(folder, "before", "BrainPage.png"));
                ShowSetupPage(false);
                ShowMods(true);
                Application.DoEvents();
                Before(this, System.IO.Path.Combine(folder, "before", "Mods.png"));
                ShowMods(false);
                OpenColours();
                Application.DoEvents();
                if (colourSheet != null && !colourSheet.IsDisposed) { Before(colourSheet, System.IO.Path.Combine(folder, "before", "Colours.png")); CloseColours(); }
            }
            finally { Armour.On = true; Invalidate(true); }
            PanelsView = false;
            List<string> wrong = new List<string>();
            try
            {
                Restore();
                ShowSettings(true);
                Application.DoEvents();
                int unplaced;
                string report = GroupsReport(out unplaced);
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "groups.txt"), report);
                List<string> shot = new List<string>();
                List<string> checklist = new List<string>();
                HashSet<Control> pictured = new HashSet<Control>();
                List<Control> targets = new List<Control>();
                foreach (Group group in pickGroups)
                {
                    PickGroup(group);
                    Application.DoEvents();
                    List<KeyValuePair<Control, int>> laid = new List<KeyValuePair<Control, int>>(groupTops);
                    laid.Sort(delegate(KeyValuePair<Control, int> a, KeyValuePair<Control, int> b) { return a.Value != b.Value ? a.Value.CompareTo(b.Value) : a.Key.Left.CompareTo(b.Key.Left); });
                    List<string> where = new List<string>();
                    foreach (KeyValuePair<Control, int> one in laid) where.Add(one.Value + " " + one.Key.GetType().Name + " \"" + one.Key.Text + "\"" + (Wanted(one.Key) ? "" : " hidden") + " at " + one.Key.Left + " w" + one.Key.Width + " h" + one.Key.Height);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "laid.txt"), "[" + group.Name + "]\r\n" + string.Join("\r\n", where.ToArray()) + "\r\n");
                    // Nothing shown lies over anything else shown, and all of it is right of the pick list and inside the window.
                    List<Control> shown = laid.ConvertAll(one => one.Key).FindAll(one => Wanted(one));
                    for (int i = 0; i < shown.Count; i++)
                    {
                        Control one = shown[i];
                        if (one.Left < Scaled(PickLeft + PickWide) || one.Right > ClientSize.Width - Scaled(12)) wrong.Add(group.Name + ": " + one.Text + " outside the right side at " + one.Bounds);
                        for (int j = i + 1; j < shown.Count; j++)
                            if (one.Bounds.IntersectsWith(shown[j].Bounds)) wrong.Add(group.Name + ": \"" + one.Text + "\" over \"" + shown[j].Text + "\"");
                    }
                    // Only the picked group's rows are reachable.
                    foreach (KeyValuePair<Control, int> entry in pageLeft)
                        if (!(entry.Key is Head) && !groupTops.ContainsKey(entry.Key) && !Hidden(entry.Key)) wrong.Add(group.Name + ": " + entry.Key.Text + " shows though another group holds it");
                    // The top zone (title bar and the two plates) as Windows draws it with the rows at their top: it stays the
                    // same while the rows scroll under it, and the scroll thumb stays inside the rows' well.
                    if (Armour.HasParts)
                    {
                        RectangleF face = Armour.TitleFace(ClientSize.Width, Unit());
                        foreach (Control part in Controls)
                            if (part.Visible && !(part is Rim) && part.Left < ClientSize.Width && part.Right > 0 && part.Bottom <= Scaled(Armour.HeaderTall) && (part.Left < face.Left - 1 || part.Right > face.Right + 1 || (part is Key || part is Entry) && (part.Top < face.Top - 1 || part.Bottom > face.Bottom + 1)))
                                wrong.Add(group.Name + ": " + Named(part) + " hangs past the title plate's face " + face);
                    }
                    Bitmap topZone = null;
                    RectangleF thumbWay = ThumbWay(Unit(), RectangleF.Empty);
                    if (thumbWay.Right > ClientSize.Width - WellRim * Unit()) wrong.Add(group.Name + ": the scroll thumb at " + thumbWay + " runs past the rows' well, which ends at " + (ClientSize.Width - WellRim * Unit()));
                    foreach (Control row in groupTops.Keys)
                        if (row.Visible && !(row is Head) && row.Right > thumbWay.Left) { wrong.Add(group.Name + ": " + Named(row) + " reaches the scroll thumb at " + thumbWay.Left); break; }
                    for (int part = 0; ; part++)
                    {
                        if (part > 0)
                        {
                            int was = pageScroll;
                            ScrollPage(pageScroll + pageView * 4 / 5);
                            Application.DoEvents();
                            if (pageScroll == was) break;
                            // The pick list stays put, and the page stops where the group's rows end.
                            if (PicksPinned && group.Pick.Top != Scaled(PickTop + pickGroups.IndexOf(group) * PickPitch)) wrong.Add(group.Name + ": the pick list moved with the rows");
                            if (pageScroll > Math.Max(0, groupReach - pageView)) wrong.Add(group.Name + ": scrolled past its rows to " + pageScroll + " of " + groupReach);
                        }
                        Settle();
                        Application.DoEvents();
                        using (Bitmap picture = WindowShot(this))
                        {
                            Point client = PointToScreen(Point.Empty);
                            int cx = client.X - Left, cy = client.Y - Top, zone = Scaled(WellTop);
                            if (part == 0)
                            {
                                if (topZone != null) topZone.Dispose();
                                topZone = picture.Clone(new Rectangle(cx, cy, ClientSize.Width, zone), picture.PixelFormat);
                            }
                            else if (topZone != null)
                            {
                                int changed = 0, first = -1;
                                for (int y = 0; y < zone; y++)
                                    for (int x = 0; x < ClientSize.Width; x++)
                                    {
                                        Color was = topZone.GetPixel(x, y), now = picture.GetPixel(cx + x, cy + y);
                                        if (Math.Abs(was.R - now.R) + Math.Abs(was.G - now.G) + Math.Abs(was.B - now.B) > 36) { changed++; if (first < 0) first = y; }
                                    }
                                if (changed > 0) wrong.Add(group.Name + ": " + changed + " px of the top zone changed with the rows scrolled " + pageScroll + ", the first at y " + first);
                            }
                            CutToShape(picture, this);
                            string name = group.Name.Replace(" & ", "-").Replace(" ", "-") + (part > 0 ? "-" + (part + 1) : "") + ".png";
                            picture.Save(System.IO.Path.Combine(folder, name), System.Drawing.Imaging.ImageFormat.Png);
                            foreach (Control row in shown)
                            {
                                if (!Steerable(row) || row.Top < Scaled(SettingsTop) || row.Bottom > ClientSize.Height - Scaled(16) || !pictured.Add(row)) continue;
                                targets.Add(row);
                                checklist.Add(name + "\t" + row.Top + "\t" + row.GetType().Name);
                            }
                            shot.Add(name);
                        }
                    }
                    if (topZone != null) topZone.Dispose();
                    foreach (Control row in shown)
                        if (Steerable(row) && !pictured.Contains(row)) wrong.Add(group.Name + ": no picture for " + Named(row));
                    ScrollPage(0);
                }
                // Also start from the search index. A candidate on no page would never be in a picture.
                foreach (KeyValuePair<Control, int> entry in pageLeft)
                {
                    Control candidate = entry.Key;
                    Panel origin;
                    if (!SearchTarget(candidate, out origin)) continue;
                    if (!pictured.Contains(candidate)) wrong.Add("Search has no visible row for " + Named(candidate) + " in " + origin.Id);
                }
                foreach (string word in new[] { "pitch", "speed", "robot", "glitch", "voice activation", "on demand" })
                {
                    Control route = word == "voice activation" || word == "on demand" ? micModeKey : layersKey;
                    if (!FindSettings(word).Contains(route)) wrong.Add("Missing voice shortcut for " + word);
                }
                // Follow every result after taking the pictures so the search mark cannot cover the next row.
                for (int index = 0; index < targets.Count; index++)
                {
                    Control target = targets[index];
                    string query = SearchName(target);
                    int rank = FindSettings(query).IndexOf(target) + 1;
                    string label = SearchLine(target);
                    if (rank > 0) GoToSetting(target);
                    bool reached = rank > 0 && groupTops.ContainsKey(target) && target.Visible && searchMark.Visible &&
                        label.EndsWith("  -  " + pickedGroup.Name, StringComparison.Ordinal) &&
                        target.Left >= Scaled(NamesRight) && target.Right <= ClientSize.Width &&
                        searchMark.Top == target.Bottom + Scaled(2) &&
                        target.Top >= Scaled(SettingsTop) && target.Bottom <= ClientSize.Height - Scaled(16);
                    checklist[index] += "\t" + query + "\t" + rank + "\t" + SearchLine(target) + (reached ? "\tPASS" : "\tFAIL");
                    if (!reached) wrong.Add("search: " + checklist[index]);
                }
                if (searchMark != null) { searchFade.Stop(); searchMark.Visible = false; }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "checklist.tsv"), checklist.ToArray());
                if (wrong.Count == 0) checks.Add("PASS Settings search: " + targets.Count + " unique controls reached in the named groups, voice shortcuts resolved, no unseen candidates");
                // The armour on the other pages: the front page, her Brain page, Mods and Custom colours.
                Action<Control, string> draw = delegate(Control window, string name)
                {
                    // Her title's words and keys sit on the title plate's face, never over its ends or the frame.
                    if (window == this && Armour.HasParts)
                    {
                        RectangleF face = Armour.TitleFace(ClientSize.Width, Unit());
                        foreach (Control part in Controls)
                            if (part.Visible && !(part is Rim) && part.Left < ClientSize.Width && part.Right > 0 && part.Bottom <= Scaled(Armour.HeaderTall) && (part.Left < face.Left - 1 || part.Right > face.Right + 1 || (part is Key || part is Entry) && (part.Top < face.Top - 1 || part.Bottom > face.Bottom + 1)))
                                wrong.Add(name + ": " + Named(part) + " hangs past the title plate's face " + face);
                    }
                    using (Bitmap shotOf = new Bitmap(window.Width, window.Height))
                    {
                        window.DrawToBitmap(shotOf, new Rectangle(Point.Empty, window.Size));
                        CutToShape(shotOf, window);
                        shotOf.Save(System.IO.Path.Combine(folder, name), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    shot.Add(name);
                };
                ScrollPage(0);
                ShowSettings(false);
                Application.DoEvents();
                draw(this, "Front.png");
                ShowSetupPage(true);
                Application.DoEvents();
                draw(this, "BrainPage.png");
                ShowSetupPage(false);
                ShowMods(true);
                Application.DoEvents();
                draw(this, "Mods.png");
                ShowMods(false);
                OpenColours();
                Application.DoEvents();
                if (colourSheet != null && !colourSheet.IsDisposed) { draw(colourSheet, "Colours.png"); CloseColours(); }
                ShowSettings(true);
                if (unplaced > 0) throw new Exception(unplaced + " settings show in no group; see groups.txt");
                if (wrong.Count > 0) throw new Exception(wrong.Count + " wrong: " + string.Join("; ", wrong.GetRange(0, Math.Min(6, wrong.Count)).ToArray()));
                // Search lands in the group that holds the setting: Typing sound is under Sounds.
                GoToSetting(typing);
                Application.DoEvents();
                if (pickedGroup == null || pickedGroup.Name != "Sounds" || !groupTops.ContainsKey(typing)) throw new Exception("search for Typing sound did not open Sounds: " + (pickedGroup == null ? "none" : pickedGroup.Name));
                checks.Add("PASS Settings' pick list: " + pickGroups.Count + " groups, every setting in at least one, pictures " + string.Join(", ", shot.ToArray()));
            }
            finally
            {
                PickGroup(pickGroups[0]);
                ShowSettings(false);
                if (!shownWas && Visible) Hide();
                PanelsView = panelsWas;
            }
        }
#endif
    }
}
