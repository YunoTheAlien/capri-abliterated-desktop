using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    // FOCUS / QUIET SETTINGS, from its key in CAPRI: While working, the Quiet timer's hours, quiet on calls and in videos and the
    // call windows, then the apps she has seen, the Added apps and what While working slows.
    internal sealed partial class Mainframe
    {
        private WorkSheet workSheet;

        internal void OpenWorkApps()
        {
            if (workSheet != null && !workSheet.IsDisposed && workSheet.Zoom != zoom) workSheet.Close();
            WorkSheetMade();
            if (!workSheet.Visible) workSheet.Show(this);
            workSheet.Activate();
        }

        // The window, made but not shown, when its controls are wanted before it opens.
        private void WorkSheetMade()
        {
            if (workSheet == null || workSheet.IsDisposed) workSheet = new WorkSheet(this, zoom);
            SyncQuiet();
        }

        internal void CloseWorkApps() { if (workSheet != null && !workSheet.IsDisposed) workSheet.Close(); }

        // A mod made its first timer, or one came or went: an open window shows it.
        internal void RefreshWorkApps() { if (workSheet != null && !workSheet.IsDisposed) workSheet.FillAll(); }

        // The rows What it slows shows in the open window, for the checks.
        internal List<string> WorkRowsShown { get { return workSheet == null || workSheet.IsDisposed ? new List<string>() : workSheet.Rows(); } }

        // The window driven as they'd use it at one size, their work apps and holds put back after. Null when it all went
        // right, else what didn't, with the size.
        internal string WorkAppsAt(float zoomAt, string picture)
        {
            string appsWas = neonApp.WorkAppsSaid, holdsWas = Working.HoldsSaid;
            CloseWorkApps();
            try
            {
                using (WorkSheet drawn = new WorkSheet(this, zoomAt))
                {
                    workSheet = drawn;
                    drawn.Show(this);
                    try
                    {
                        string problem = drawn.Drive(picture);
                        return problem == null ? null : problem + " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoomAt + ")";
                    }
                    finally { drawn.Close(); workSheet = null; }
                }
            }
            finally
            {
                neonApp.SetWorkApps(appsWas == null ? null : appsWas.Split('\n'));
                Working.HoldsSaid = holdsWas;
                neonApp.SaveWorkHolds();
            }
        }

        private sealed class WorkSheet : ModSheet
        {
            internal const int Wide = 880, Tall = 836;
            // What it slows sits under While working, as wide as Focus's switches; the three lists below it, Call apps the
            // right-hand one.
            private const int ListTop = 406, ListTall = 342, SeenWide = 246, AddedWide = 214, AddedAt = 344, SlowsTop = 116, SlowsWide = 382, SlowsTall = 220,
                CallsAt = 588, CallsWide = 258, CallRow = 26;
            private readonly Entry search = new Entry(), callAdd = new Entry();
            private readonly ScrollPanel seen, added, calls;
            // What it slows always fits, so it is a plain panel with no bar.
            private readonly System.Windows.Forms.Panel slows;
            private readonly SlimBar seenBar = new SlimBar(), addedBar = new SlimBar(), callsBar = new SlimBar();
            private readonly Key addKey, offKey, allOffKey, browseKey;
            private readonly Label notice;
            private readonly ContextMenuStrip holdMenu;
            private readonly Clock.Ticker noticeTimer = new Clock.Ticker("WorkApps noticeTimer");
            private readonly HashSet<string> open = new HashSet<string>(StringComparer.Ordinal);
            private string pickedSeen, pickedAdded;

            internal WorkSheet(Mainframe owner, float zoom) : base(owner, zoom, FocusLabel, FocusLabel.ToUpperInvariant() + " >", Wide, Tall)
            {
                BuildSettings();
                Words("", 28, 338, 824, 18, Small(), Faint);
                // The one search sits over the first list, and the three lists' titles line up under it, each edge to edge with its list's frame.
                search.Bounds = Box(28 - Rim, 352, SeenWide + Rim * 4, 26);
                Words("Apps she has seen", 28 - Rim, 384, SeenWide + Rim * 4, 18, Type(10f * Zoom, true), Rose);
                Words("Added", AddedAt - Rim, 384, AddedWide + Rim * 4, 18, Type(10f * Zoom, true), Rose);
                Words("Call apps", CallsAt - Rim, 384, CallsWide + Rim * 4, 18, Type(10f * Zoom, true), Rose);
                search.Box.Font = Type(9.5f * Zoom);
                search.Cue = "Search";
                search.Box.AccessibleName = "Search the apps she has seen and the Added apps";
                // One search filters both lists.
                search.Box.TextChanged += delegate { FillSeen(); FillAdded(); };
                search.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; AddFirstFound(); } };
                Controls.Add(search);
                seen = List(28, ListTop, SeenWide, ListTall, seenBar);
                added = List(AddedAt, ListTop, AddedWide, ListTall, addedBar);
                calls = List(CallsAt, ListTop, CallsWide, ListTall, callsBar);
                // What it slows has no frame and no bar: its rows read as Focus's own, under While working, and always fit.
                slows = new System.Windows.Forms.Panel { Bounds = Box(28, SlowsTop, SlowsWide, SlowsTall), BackColor = Ground };
                Controls.Add(slows);
                addKey = Make(">", 292, 506, 40, 28, delegate { AddPicked(); });
                addKey.AccessibleName = "Add the picked app";
                offKey = Make("<", 292, 542, 40, 28, delegate { TakePicked(); });
                offKey.AccessibleName = "Take the picked app off";
                allOffKey = Make("<<", 292, 578, 40, 28, delegate { TakeAll(); });
                allOffKey.AccessibleName = "Take every app off";
                browseKey = Make("Browse for an .exe", 28 - Rim, 756, SeenWide + Rim * 4, 26, delegate { Browse(); });
                browseKey.AccessibleName = "Browse for a program to add, kept by its name";
                // A call window added under its list, one name at a time.
                callAdd.Bounds = Box(CallsAt - Rim, 756, CallsWide + Rim * 4, 26);
                callAdd.Box.Font = Type(9.5f * Zoom);
                callAdd.Cue = "Add a call window";
                callAdd.Box.AccessibleName = "Add a call window: a title a window has only during a call";
                callAdd.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; AddCall(callAdd.Box.Text); } };
                Controls.Add(callAdd);
                Frame.callApps.Box.TextChanged += delegate { FillCalls(); };
                notice = Words("", 28 - Rim, 792, CallsAt + CallsWide + Rim * 4 - 28, 36, Small(), Cyan);
                holdMenu = owner.Dropdown();
                holdMenu.AccessibleName = "What While working does";
                noticeTimer.Interval = 8000;
                noticeTimer.Tick += delegate { Says("", false); };
                FormClosed += delegate { noticeTimer.Stop(); };
                Disposed += delegate { noticeTimer.Dispose(); holdMenu.Dispose(); };
                FillAll();
                // Its switches, sliders and boxes show hers from the start.
                Frame.SyncQuiet();
                FillCalls();
                ResumeLayout(false);
            }

            // Two sections across the top, each with its own switch, working alone or together: Focus on the left with
            // While working, Quiet on the right with its hours, calls, videos and call windows. Saved as before.
            private void BuildSettings()
            {
                Mainframe main = Frame;
                main.focusBox = Switch("Focus mode", 28, 50, delegate { if (!main.syncing) main.neonApp.SetFocus(main.focusBox.Checked); });
                main.focusBox.AccessibleName = "Focus mode, this section's switch. While an app you added is in front, her timers and chatter slow by While working";
                main.quietBox = Switch("Quiet timer", 470, 50, delegate { if (!main.syncing) main.neonApp.SetQuiet(main.quietBox.Checked); });
                main.quietBox.AccessibleName = "Quiet timer, this section's switch. She stops talking on her own for a while and only answers when you talk to her";
                main.whileWorking = Setting("While working", WhileWorkingNames, 28, 80, "While working: her timers and random talk stretch out while a work app or site is in front, so you're interrupted less. A multiplier on her usual timings");
                main.whileWorkingName = new Readout(main.whileWorking);
                main.whileWorking.Changed += delegate { if (!main.syncing) main.whileWorkingName.Text = WhileWorkingNames[main.whileWorking.Value]; };
                main.whileWorking.Released += delegate { if (!main.syncing) main.neonApp.SetWhileWorking(main.whileWorking.Value + Working.Least); };
                main.quietMin = Setting("Quiet min", QuietMinNames, 470, 80, "Quiet min: the shortest the Quiet timer lasts, from 1 to 8 hours");
                main.quietMinName = new Readout(main.quietMin);
                main.quietMax = Setting("Quiet max", QuietMaxNames, 470, 110, "Quiet max: the longest the Quiet timer lasts, at least an hour over Quiet min, or until you turn it off");
                main.quietMaxName = new Readout(main.quietMax);
                // Max never sits under min + 1: raising min pushes max up, and max stops at min + 1 on the way down.
                main.quietMin.Changed += delegate
                {
                    if (main.syncing) return;
                    main.quietMinName.Text = QuietMinNames[main.quietMin.Value];
                    if (main.quietMax.Value < main.quietMin.Value) { main.quietMax.Value = main.quietMin.Value; main.quietMaxName.Text = QuietMaxNames[main.quietMax.Value]; }
                };
                main.quietMax.Changed += delegate
                {
                    if (main.syncing) return;
                    if (main.quietMax.Value < main.quietMin.Value) main.quietMax.Value = main.quietMin.Value;
                    main.quietMaxName.Text = QuietMaxNames[main.quietMax.Value];
                };
                foreach (Slider hours in new[] { main.quietMin, main.quietMax })
                    hours.Released += delegate { if (!main.syncing) main.neonApp.SetQuietHours(main.quietMin.Value + 1, MaxHoursAt(main.quietMax.Value)); };
                main.quietCalls = Switch("Quiet on calls", 470, 140, delegate { if (!main.syncing) main.neonApp.SetQuietCalls(main.quietCalls.Checked); });
                main.quietCalls.AccessibleName = "Quiet on calls. She goes quiet on her own during a call in a window named under Call apps";
                main.quietVideos = Switch("Quiet in videos", 470, 170, delegate { if (!main.syncing) main.neonApp.SetQuietVideos(main.quietVideos.Checked); });
                main.quietVideos.AccessibleName = "Quiet in videos. She goes quiet on her own while a video fills the screen";
                // The call windows as one comma list, kept as before; Call apps below shows and edits it a name a row.
                main.callApps = new Entry();
                main.callApps.Visible = false;
                main.callApps.Bounds = Box(598, 203, 180, 22);
                main.callApps.Box.Font = Type(9f * Zoom);
                main.callApps.Cue = "Window titles, comma separated";
                main.callApps.Box.AccessibleName = "Call apps: titles a window has only during a call, comma separated";
                main.callApps.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; main.UseCallApps(); } };
                Controls.Add(main.callApps);
            }

            private Label Named(string name, int x, int y) { return Words(name, x, y + 6, 124, 20, Type(9.5f * Zoom), Rose); }

            private Slider Setting(string name, string[] steps, int x, int y, string spoken)
            {
                Words(name, x, y + 6, 150, 20, Type(9.5f * Zoom), Rose);
                Slider slider = new Slider(steps);
                slider.Font = Type(9.5f * Zoom);
                // Under the OFF and ON of the switches above it, start to end.
                slider.Bounds = Box(x + SwitchWide - Toggle.Full, y + 3, Toggle.Full, 22);
                slider.AccessibleName = spoken;
                Controls.Add(slider);
                return slider;
            }

            private Toggle Switch(string name, int x, int y, EventHandler changed)
            {
                Toggle toggle = new Toggle();
                toggle.Text = name;
                toggle.Font = Type(9.5f * Zoom);
                toggle.Bounds = Box(x, y + 3, SwitchWide, 22);
                toggle.CheckedChanged += changed;
                Controls.Add(toggle);
                return toggle;
            }

            private const int SwitchWide = 382, Rim = 4;

            // Each list framed, as her other windows frame theirs.
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (Pen edge = new Pen(Neon.Edge))
                    foreach (ScrollPanel box in new[] { seen, added, calls })
                        if (box != null && box.Visible) e.Graphics.DrawRectangle(edge, box.Left - Z(Rim), box.Top - Z(Rim), box.Width + Z(Rim * 4), box.Height + Z(Rim * 2));
            }

            private ScrollPanel List(int x, int y, int wide, int tall, SlimBar bar)
            {
                ScrollPanel list = new ScrollPanel { Bounds = Box(x, y, wide, tall), BackColor = Ground };
                list.Scrolled += delegate { bar.Invalidate(); };
                Controls.Add(list);
                bar.Bounds = new Rectangle(Z(x + wide + 4), Z(y), Z(SlimBar.Thin), Z(tall));
                bar.BackColor = Ground;
                bar.Watch(list);
                Controls.Add(bar);
                return list;
            }

            private void Says(string text, bool problem)
            {
                noticeTimer.Stop();
                notice.Text = text ?? "";
                notice.ForeColor = problem ? Rose : Cyan;
                if (!string.IsNullOrEmpty(text)) noticeTimer.Start();
            }

            internal void FillAll()
            {
                Frame.neonApp.KeepWorkMods();
                FillSeen();
                FillAdded();
                FillSlows();
            }

            private static void Clear(System.Windows.Forms.Panel list)
            {
                List<Control> old = new List<Control>();
                foreach (Control one in list.Controls) old.Add(one);
                foreach (Control one in old)
                {
                    Font own = one.Font;
                    list.Controls.Remove(one);
                    one.Dispose();
                    if (!ReferenceEquals(own, list.Font)) own.Dispose();
                }
                list.AutoScrollPosition = Point.Empty;
            }

            private static bool Has(string[] names, string name) { return Array.Exists(names, one => string.Equals(one, name, StringComparison.OrdinalIgnoreCase)); }

            // The apps she has seen and her own that were taken off, each once and not already added, most used first.
            internal List<string> Seen()
            {
                string[] now = Working.Apps;
                List<string> all = new List<string>();
                foreach (KeyValuePair<string, double> one in Favourites.Programs())
                {
                    string name = Working.Plain(one.Key);
                    if (name.Length > 0 && !Has(now, name) && !Has(all.ToArray(), name) && !Working.Is(new Sight { Program = name })) all.Add(name);
                }
                return all;
            }

            private string Typed { get { return search.Box.Text.Trim(); } }

            private List<string> Found()
            {
                string typed = Typed;
                return Seen().FindAll(name => typed.Length == 0 || name.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            // Searching opens every kind with a match.
            private void FillSeen()
            {
                seen.SuspendLayout();
                Clear(seen);
                List<string> found = Found();
                bool searching = Typed.Length > 0;
                int y = 0;
                foreach (string kind in Working.Kinds)
                {
                    List<string> these = found.FindAll(name => Working.KindOf(name) == kind);
                    if (these.Count == 0) continue;
                    these.Sort(StringComparer.OrdinalIgnoreCase);
                    bool shown = searching || open.Contains(kind);
                    FoldHead head = new FoldHead { Text = kind.ToUpperInvariant() + " (" + these.Count + ")", Font = Type(10f * Zoom, true), Bounds = new Rectangle(0, Z(y), Z(SeenWide), Z(27)), Open = shown };
                    head.AccessibleName = kind + ", " + these.Count + (shown ? ", open" : ", folded");
                    string folding = kind;
                    head.Click += delegate { if (!open.Remove(folding)) open.Add(folding); FillSeen(); };
                    seen.Controls.Add(head);
                    y += 31;
                    if (!shown) continue;
                    foreach (string name in these)
                    {
                        string app = name;
                        AppRow row = new AppRow(app) { Font = Type(9.5f * Zoom), Bounds = new Rectangle(Z(6), Z(y), Z(SeenWide - 6), Z(26)), Chosen = app == pickedSeen };
                        row.AccessibleName = app + ", seen. Enter adds it";
                        row.Click += delegate { PickSeen(app); };
                        row.DoubleClick += delegate { PickSeen(app); AddPicked(); };
                        row.Chose += delegate { PickSeen(app); AddPicked(); };
                        seen.Controls.Add(row);
                        y += 28;
                    }
                    y += 6;
                }
                if (found.Count == 0)
                {
                    Label none = new Note { Text = searching ? "Nothing she has seen is called that. Browse for its .exe below." : "Nothing left to add.", Font = Small(), ForeColor = Faint, BackColor = Ground, Bounds = new Rectangle(Z(6), 0, Z(SeenWide - 12), Z(40)), UseMnemonic = false };
                    seen.Controls.Add(none);
                }
                seen.ResumeLayout();
                seenBar.Sync();
            }

            private void FillAdded()
            {
                added.SuspendLayout();
                Clear(added);
                string typed = Typed;
                List<string> now = new List<string>(Working.Apps).FindAll(name => typed.Length == 0 || name.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0);
                now.Sort(StringComparer.OrdinalIgnoreCase);
                int y = 0;
                foreach (string name in now)
                {
                    string app = name;
                    AppRow row = new AppRow(app) { Font = Type(9.5f * Zoom), Bounds = new Rectangle(0, Z(y), Z(AddedWide), Z(26)), Chosen = app == pickedAdded };
                    row.AccessibleName = app + ", added. Enter takes it off";
                    row.Click += delegate { PickAdded(app); };
                    row.DoubleClick += delegate { PickAdded(app); TakePicked(); };
                    row.Chose += delegate { PickAdded(app); TakePicked(); };
                    added.Controls.Add(row);
                    y += 28;
                }
                if (now.Count == 0)
                    added.Controls.Add(new Note { Text = typed.Length > 0 ? "No added app is called that." : "None. Only \u221E slows her now.", Font = Small(), ForeColor = Faint, BackColor = Ground, Bounds = new Rectangle(0, 0, Z(AddedWide), Z(40)), UseMnemonic = false });
                added.ResumeLayout();
                addedBar.Sync();
            }

            // Hers first, then each mod that has made a timer that waits.
            private void FillSlows()
            {
                slows.SuspendLayout();
                Clear(slows);
                int y = 0;
                y = Slow(Working.Chatter, "Her chatter", "Pop-ins, jokes, feeling ignored", y);
                // Only while a pet game runs with its feeding on: without one there is no hunger to slow.
                if (Frame.neonApp.HungerOn) y = Slow(Working.Pet, "Tamagotchi", "Hunger and points", y);
                y = Slow(Working.CheckIns, "Check-ins", "Water, stretch, eyes", y);
                y = Slow(Working.Wandering, "Her wandering", "Walks, perches, screen hops", y);
                // Every mod's timers by one value, the same steps as While working's.
                Mainframe main = Frame;
                slows.Controls.Add(new Note { Text = "Mod timers", Font = Type(9.5f * Zoom), ForeColor = Rose, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(0, Z(y), Z(SlowsWide - Toggle.Full - 8), Z(22)), TextAlign = ContentAlignment.MiddleLeft, Flush = true });
                slows.Controls.Add(new Note { Text = "Their After and Every timers", Font = Look.Mono(8f * Zoom, FontStyle.Regular, GraphicsUnit.Point), ForeColor = Faint, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(0, Z(y + 22), Z(SlowsWide), Z(16)), Flush = true });
                main.modTimers = new Slider(WhileWorkingNames);
                main.modTimers.Font = Type(9.5f * Zoom);
                main.modTimers.Bounds = new Rectangle(Z(SlowsWide - Toggle.Full), Z(y), Z(Toggle.Full), Z(22));
                main.modTimers.AccessibleName = "Mod timers: every mod's After and Every timers stretch by this while a work app is in front";
                slows.Controls.Add(main.modTimers);
                main.modTimersName = new Readout(main.modTimers);
                main.modTimers.Value = Frame.neonApp.ModTimers - Working.Least;
                main.modTimersName.Text = WhileWorkingNames[main.modTimers.Value];
                main.modTimers.Changed += delegate { if (!main.syncing) main.modTimersName.Text = WhileWorkingNames[main.modTimers.Value]; };
                main.modTimers.Released += delegate { if (!main.syncing) main.neonApp.SetModTimers(main.modTimers.Value + Working.Least); };
                slows.ResumeLayout();
            }

            // Her call windows, a name a row, each with its own key to take it off.
            private void FillCalls()
            {
                if (calls == null) return;
                calls.SuspendLayout();
                Clear(calls);
                int y = 0;
                foreach (string one in CallNames())
                {
                    string name = one;
                    calls.Controls.Add(new Note { Text = name, Font = Type(9.5f * Zoom), ForeColor = Rose, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(Z(4), Z(y), Z(CallsWide - 34), Z(CallRow - 4)) });
                    Key off = new Key { Glyph = 2, Bounds = new Rectangle(Z(CallsWide - 26), Z(y), Z(22), Z(CallRow - 4)) };
                    off.AccessibleName = "Take " + name + " off the call windows";
                    off.Tag = name;
                    off.Click += delegate { TakeCall(name); };
                    calls.Controls.Add(off);
                    y += CallRow;
                }
                if (y == 0) calls.Controls.Add(new Note { Text = "None yet.", Font = Small(), ForeColor = Faint, BackColor = Ground, Bounds = new Rectangle(Z(4), 0, Z(CallsWide - 8), Z(40)), UseMnemonic = false });
                calls.ResumeLayout();
                callsBar.Sync();
            }

            private List<string> CallNames()
            {
                List<string> names = new List<string>();
                foreach (string one in (Frame.callApps.Box.Text ?? "").Split(','))
                    if (one.Trim().Length > 0 && !names.Exists(n => string.Equals(n, one.Trim(), StringComparison.OrdinalIgnoreCase))) names.Add(one.Trim());
                return names;
            }

            internal void AddCall(string typed)
            {
                string name = (typed ?? "").Replace(",", " ").Trim();
                if (name.Length == 0) return;
                List<string> names = CallNames();
                if (!names.Exists(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))) names.Add(name);
                Frame.callApps.Box.Text = string.Join(", ", names.ToArray());
                Frame.UseCallApps();
                callAdd.Box.Text = "";
            }

            internal void TakeCall(string name)
            {
                List<string> names = CallNames();
                names.RemoveAll(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                Frame.callApps.Box.Text = string.Join(", ", names.ToArray());
                Frame.UseCallApps();
            }

            // A row's choices: check-ins can only be paused or left, and her wandering locked or left.
            internal static Working.Hold[] Choices(string row)
            {
                if (row == Working.CheckIns) return new[] { Working.Hold.Leave, Working.Hold.Pause };
                if (row == Working.Wandering) return new[] { Working.Hold.Pause, Working.Hold.Leave };
                return new[] { Working.Hold.Extend, Working.Hold.Pause, Working.Hold.Leave };
            }

            internal static string Said(string row, Working.Hold hold) { return row == Working.Wandering && hold == Working.Hold.Pause ? "Lock" : hold.ToString(); }

            private int Slow(string row, string name, string note, int y)
            {
                // Drawn from their left edge, so they start where Focus's names above them do.
                Label named = new Note { Text = name, Font = Type(9.5f * Zoom), ForeColor = Rose, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(0, Z(y), Z(SlowsWide - 108), Z(22)), TextAlign = ContentAlignment.MiddleLeft, Flush = true };
                Label about = new Note { Text = note, Font = Look.Mono(8f * Zoom, FontStyle.Regular, GraphicsUnit.Point), ForeColor = Faint, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(0, Z(y + 22), Z(SlowsWide), Z(16)), Flush = true };
                Key choice = new Key { Text = Said(row, Working.HoldOf(row)), Chevron = true, Font = Type(9f * Zoom, true), Bounds = new Rectangle(Z(SlowsWide - 100), Z(y), Z(100), Z(22)) };
                choice.AccessibleName = name + ": " + choice.Text + ". " + note;
                choice.Tag = row;
                choice.Click += delegate { ShowHolds(choice, row, name); };
                slows.Controls.Add(named);
                slows.Controls.Add(about);
                slows.Controls.Add(choice);
                return y + 44;
            }

            private void ShowHolds(Key choice, string row, string name)
            {
                foreach (ToolStripItem old in new List<ToolStripItem>(ItemsOf(holdMenu))) { holdMenu.Items.Remove(old); old.Dispose(); }
                Working.Hold now = Working.HoldOf(row);
                foreach (Working.Hold hold in Choices(row))
                {
                    Working.Hold picked = hold;
                    holdMenu.Items.Add(Choice(Said(row, hold), hold == now, delegate { SetHold(row, name, picked); }));
                }
                holdMenu.Show(choice, new Point(0, choice.Height));
            }

            private static List<ToolStripItem> ItemsOf(ToolStrip strip)
            {
                List<ToolStripItem> all = new List<ToolStripItem>();
                foreach (ToolStripItem one in strip.Items) all.Add(one);
                return all;
            }

            internal void SetHold(string row, string name, Working.Hold hold)
            {
                Frame.neonApp.SetWorkHold(row, hold);
                FillSlows();
                Says(name + ": " + Said(row, hold) + (hold == Working.Hold.Extend ? ", by While working's times." : hold == Working.Hold.Leave ? ", at its own pace." : ", while a work app is in front."), false);
            }

            private void PickSeen(string app) { pickedSeen = app; pickedAdded = null; Repick(); }

            private void PickAdded(string app) { pickedAdded = app; pickedSeen = null; Repick(); }

            private void Repick()
            {
                foreach (ScrollPanel list in new[] { seen, added })
                    foreach (Control one in list.Controls) { AppRow row = one as AppRow; if (row != null) row.Chosen = row.Text == (list == seen ? pickedSeen : pickedAdded); }
            }

            private void Use(List<string> apps, string said)
            {
                Frame.neonApp.SetWorkApps(apps.ToArray());
                FillSeen();
                FillAdded();
                Says(said, false);
            }

            internal void AddPicked()
            {
                if (pickedSeen == null) { Says("Pick an app on the left first.", true); return; }
                string app = pickedSeen;
                pickedSeen = null;
                List<string> now = new List<string>(Working.Apps);
                now.Add(app);
                pickedAdded = app;
                Use(now, app + " is a work app now.");
            }

            // Enter in the search adds the first app it found.
            private void AddFirstFound()
            {
                List<string> found = Found();
                if (found.Count == 0) { Says("Nothing she has seen is called that. Browse for its .exe below.", true); return; }
                pickedSeen = found[0];
                AddPicked();
            }

            internal void TakePicked()
            {
                if (pickedAdded == null) { Says("Pick an added app first.", true); return; }
                string app = pickedAdded;
                pickedAdded = null;
                List<string> now = new List<string>(Working.Apps);
                now.RemoveAll(one => string.Equals(one, app, StringComparison.OrdinalIgnoreCase));
                pickedSeen = app;
                Use(now, app + " isn't a work app now.");
            }

            internal void TakeAll()
            {
                pickedAdded = pickedSeen = null;
                Use(new List<string>(), "Every app is off. Only \u221E slows her now.");
            }

            private void Browse()
            {
                using (OpenFileDialog pick = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe", Title = "A program to add to work apps" })
                    if (pick.ShowDialog(this) == DialogResult.OK) AddExe(pick.FileName);
            }

            // Kept by its name only, "program" for program.exe, so every copy of it counts.
            internal void AddExe(string path)
            {
                string app = Working.Plain(Path.GetFileName(path ?? ""));
                if (app.Length == 0) return;
                List<string> now = new List<string>(Working.Apps);
                if (Has(now.ToArray(), app)) { Says(app + " is already a work app.", false); return; }
                now.Add(app);
                pickedAdded = app;
                Use(now, app + " is a work app now, any copy of it.");
            }

            internal List<string> Rows()
            {
                List<string> rows = new List<string>();
                foreach (Control one in slows.Controls) if (one is Key && one.Tag is string) rows.Add((string)one.Tag);
                return rows;
            }

            private List<string> NamesIn(ScrollPanel list)
            {
                List<string> names = new List<string>();
                foreach (Control one in list.Controls) if (one is AppRow) names.Add(one.Text);
                return names;
            }

            // Null when each row's words fit it.
            private string RowsCrowded()
            {
                foreach (Control list in new Control[] { seen, added, slows, calls })
                    foreach (Control one in list.Controls)
                    {
                        Key key = one as Key;
                        if (key != null && key.Glyph == 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + Z(26) > key.Width) return "doesn't fit: " + key.Text;
                        Label label = one as Label;
                        if (label != null && label.AutoEllipsis && TextRenderer.MeasureText(label.Text, label.Font).Width > label.Width) return "doesn't fit: " + label.Text;
                        FoldHead fold = one as FoldHead;
                        if (fold != null && TextRenderer.MeasureText(fold.Text, fold.Font).Width > fold.Width - Z(44)) return "doesn't fit: " + fold.Text;
                    }
                return null;
            }

            // A 200-app Added list walked by Down, by the wheel and by the bar a page at a time: every row comes into
            // view each way. Null when it did.
            internal string ScrollCheck()
            {
                string[] was = Working.Apps;
                try
                {
                    List<string> many = new List<string>();
                    for (int i = 0; i < 200; i++) many.Add("app" + i.ToString("000"));
                    Working.Apps = many.ToArray();
                    search.Box.Text = "";
                    FillAdded();
                    List<AppRow> rows = new List<AppRow>();
                    foreach (Control one in added.Controls) { AppRow row = one as AppRow; if (row != null) rows.Add(row); }
                    rows.Sort((x, y) => x.Top.CompareTo(y.Top));
                    if (rows.Count != 200) return "the 200-app list showed " + rows.Count + " rows";
                    Func<AppRow, bool> shown = row => row.Bottom > 0 && row.Top < added.ClientSize.Height;
                    HashSet<string> keyed = new HashSet<string>(), wheeled = new HashSet<string>(), barred = new HashSet<string>();
                    added.AutoScrollPosition = Point.Empty;
                    AppRow at = rows[0];
                    at.Focus();
                    for (int i = 0; i < 260 && at != null; i++)
                    {
                        if (shown(at) && at.Bottom <= added.ClientSize.Height && at.Top >= 0) keyed.Add(at.Text);
                        at = at.Step(1);
                    }
                    added.AutoScrollPosition = Point.Empty;
                    // As many notches a turn as keep each move under half the list's height, so no row is passed over and
                    // a 200-row list takes tens of turns rather than hundreds.
                    int notch = Math.Max(1, SystemInformation.MouseWheelScrollLines) * Math.Max(16, added.VerticalScroll.SmallChange);
                    int notches = Math.Max(1, Math.Min(10, added.ClientSize.Height / 2 / Math.Max(1, notch)));
                    for (int i = 0; i < 400; i++)
                    {
                        foreach (AppRow row in rows) if (shown(row)) wheeled.Add(row.Text);
                        int before = -added.AutoScrollPosition.Y;
                        Native.SendMessage(added.Handle, 0x020A, new IntPtr((-120 * notches) << 16), IntPtr.Zero);
                        // The wheel glides over a few frames, so each turn is waited out until the glide ends.
                        DateTime until = DateTime.UtcNow.AddSeconds(1);
                        do { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                        while (added.Gliding && DateTime.UtcNow < until);
                        if (-added.AutoScrollPosition.Y == before) break;
                    }
                    added.AutoScrollPosition = Point.Empty;
                    addedBar.Sync();
                    for (int i = 0; i < 400; i++)
                    {
                        foreach (AppRow row in rows) if (shown(row)) barred.Add(row.Text);
                        int before = -added.AutoScrollPosition.Y;
                        addedBar.Page(true);
                        if (-added.AutoScrollPosition.Y == before) break;
                    }
                    if (keyed.Count != 200 || wheeled.Count != 200 || barred.Count != 200)
                        return "a 200-app list skipped rows: Down reached " + keyed.Count + ", the wheel " + wheeled.Count + ", the bar " + barred.Count;
                    return null;
                }
                finally { Working.Apps = was; FillAdded(); }
            }

            // Driven as they'd use it: the two sections' switches, what she has seen (and only that) in folds by kind A to Z,
            // one search over both lists, > adding, < and << taking off, and an .exe kept by its name.
            internal string Drive(string picture)
            {
                TakeAll();
                Mainframe main = Frame;
                if (main.whileWorking == null || main.whileWorking.Parent != this || main.callApps.Parent != this || main.quietCalls.Parent != this || main.focusBox.Parent != this || main.quietBox.Parent != this
                    || main.WhileWorkingShown != main.neonApp.WhileWorking || main.quietCalls.Checked != main.neonApp.QuietOnCalls || main.focusBox.Checked != main.neonApp.FocusOn || main.quietBox.Checked != main.neonApp.QuietTimed)
                    return "Focus's and quiet's settings aren't in their window, or don't show hers.";
                main.neonApp.SetFocus(false);
                bool focusOff = !main.focusBox.Checked && !main.focusSwitch.Checked && !Working.On;
                main.neonApp.SetFocus(true);
                if (!focusOff || !main.focusBox.Checked || !Working.On) return "Focus mode's switch didn't turn focus off and on, both switches following.";
                string scrolled = ScrollCheck();
                if (scrolled != null) return scrolled;
                string crowded = Crowded() ?? RowsCrowded();
                if (crowded != null) return crowded;
                List<string> left = Seen();
                if (!left.Contains("Spotify") || !left.Contains("Code") || left.Contains("excel") || Working.KindOf("Spotify") != Working.Music || Working.KindOf("SpaceGame") != Working.Games || Working.KindOf("brave") != Working.Browsers
                    || Working.KindOf("notepad") != Working.Editors || Working.KindOf("discord") != Working.Calls || Working.KindOf("toolbox") != Working.Other || Working.KindOf("Code") != Working.Editors)
                    return "The apps she has seen aren't listed by kind, or one she hasn't seen is: " + string.Join(", ", left.ToArray());
                if (Working.Is(new Sight { Program = "Code.exe" }) || NamesIn(added).Count != 0) return "Her own work apps counted, or were added, without them adding any.";
                foreach (string kind in Working.Kinds) open.Add(kind);
                FillSeen();
                if (picture != null) Picture(picture);
                open.Clear();
                search.Box.Text = "code";
                PickSeen("Code");
                AddPicked();
                search.Box.Text = "spot";
                List<string> found = NamesIn(seen);
                if (found.Count != 1 || found[0] != "Spotify" || NamesIn(added).Count != 0) return "The search didn't find only Spotify, or left the Added list unfiltered: " + string.Join(", ", found.ToArray());
                PickSeen("Spotify");
                AddPicked();
                if (!Has(Working.Apps, "Spotify") || !Working.Is(new Sight { Program = "Spotify.exe" }) || NamesIn(seen).Contains("Spotify") || !NamesIn(added).Contains("Spotify"))
                    return "> didn't add Spotify as a work app.";
                search.Box.Text = "";
                List<string> listed = NamesIn(added), sorted = new List<string>(listed);
                sorted.Sort(StringComparer.OrdinalIgnoreCase);
                if (listed.Count != 2 || string.Join(",", listed.ToArray()) != string.Join(",", sorted.ToArray())) return "The Added list isn't A to Z: " + string.Join(", ", listed.ToArray());
                PickAdded("Code");
                TakePicked();
                if (Has(Working.Apps, "Code") || Working.Is(new Sight { Program = "Code.exe" }) || !Seen().Contains("Code"))
                    return "< didn't take Code off, or it didn't go back to the left.";
                AddExe(@"C:\Tools\Program.exe");
                if (!Has(Working.Apps, "Program") || !Working.Is(new Sight { Program = "program.exe" }) || NamesIn(added).Exists(one => one.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                    return "An .exe wasn't kept by its name: " + string.Join(", ", Working.Apps);
                if (Frame.neonApp.WorkAppsSaid == null || Frame.neonApp.WorkAppsSaid.IndexOf("Program", StringComparison.Ordinal) < 0) return "The work apps weren't kept in her settings.";
                TakeAll();
                if (Working.Apps.Length != 0 || Working.Is(new Sight { Program = "Spotify" }) || NamesIn(added).Count != 0 || Frame.neonApp.WorkAppsSaid != null) return "<< didn't take every app off.";
                if (Choices(Working.CheckIns).Length != 2 || Said(Working.Wandering, Working.HoldOf(Working.Wandering)) != "Lock" || Working.HoldOf(Working.CheckIns) != Working.Hold.Leave || Working.HoldOf(Working.Chatter) != Working.Hold.Extend)
                    return "Hers don't start as Extend, Leave for check-ins and Lock for her wandering.";
                Key chatter = null;
                foreach (Control one in slows.Controls) if (one is Key && (string)one.Tag == Working.Chatter) chatter = (Key)one;
                if (chatter == null) return "Her chatter has no row in What it slows.";
                ShowHolds(chatter, Working.Chatter, "Her chatter");
                int items = holdMenu.Items.Count;
                holdMenu.Items[1].PerformClick();
                holdMenu.Close();
                if (items != 3 || Working.HoldOf(Working.Chatter) != Working.Hold.Pause || (Frame.neonApp.WorkHoldsSaid ?? "").IndexOf("chatter=Pause", StringComparison.Ordinal) < 0)
                    return "Her chatter's dropdown didn't set Pause and keep it: " + Frame.neonApp.WorkHoldsSaid;
                SetHold(Working.Chatter, "Her chatter", Working.Hold.Extend);
                // Call apps: a name added under the list shows as its own row and is kept; its key takes it off again.
                string callsWas = Frame.callApps.Box.Text;
                AddCall("check call window");
                bool callListed = false;
                foreach (Control one in calls.Controls) if (one is Note && one.Text == "check call window") callListed = true;
                bool kept = (Frame.neonApp.CallAppsSaid ?? "").IndexOf("check call window", StringComparison.Ordinal) >= 0;
                TakeCall("check call window");
                bool gone = (Frame.neonApp.CallAppsSaid ?? "").IndexOf("check call window", StringComparison.Ordinal) < 0;
                foreach (Control one in calls.Controls) if (one is Note && one.Text == "check call window") gone = false;
                Frame.callApps.Box.Text = callsWas;
                Frame.UseCallApps();
                if (!callListed || !kept || !gone) return "Call apps didn't list, keep and take off a call window: listed " + callListed + ", kept " + kept + ", taken off " + gone;
                return Crowded() ?? RowsCrowded();
            }
        }

        // An app's row: its name in setting-name red on her clipped plate, lit while picked; Enter moves it across.
        private sealed class AppRow : Control
        {
            private bool chosen;

            internal AppRow(string name)
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                Text = name;
                BackColor = Ground;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.ListItem;
            }

            internal event EventHandler Chose;

            internal bool Chosen { get { return chosen; } set { if (chosen != value) { chosen = value; Invalidate(); } } }

            protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData); }

            // Up and Down go to the row before or after in its list, scrolled into view, so every row can be reached.
            internal AppRow Step(int by)
            {
                if (Parent == null) return null;
                List<AppRow> rows = new List<AppRow>();
                foreach (Control one in Parent.Controls) { AppRow row = one as AppRow; if (row != null) rows.Add(row); }
                rows.Sort((x, y) => x.Top.CompareTo(y.Top));
                int at = rows.IndexOf(this) + by;
                if (at < 0 || at >= rows.Count) return null;
                AppRow next = rows[at];
                ScrollableControl list = Parent as ScrollableControl;
                if (list != null) list.ScrollControlIntoView(next);
                next.Focus();
                ScrollPanel panel = Parent as ScrollPanel;
                if (panel != null) panel.Moved();
                return next;
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) { e.Handled = true; Step(e.KeyCode == Keys.Down ? 1 : -1); return; }
                if (e.KeyCode == Keys.Enter && Chose != null) { e.SuppressKeyPress = true; Chose(this, EventArgs.Empty); return; }
                if (e.KeyCode == Keys.Space) { e.SuppressKeyPress = true; OnClick(EventArgs.Empty); }
                base.OnKeyDown(e);
            }

            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush ground = new SolidBrush(Ground)) graphics.FillRectangle(ground, ClientRectangle);
                float line = Math.Max(1f, s);
                RectangleF plate = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                using (GraphicsPath path = Cut(plate, 0, 0, 5 * s, 0))
                {
                    using (Brush back = new SolidBrush(chosen ? Hover : Ground)) graphics.FillPath(back, path);
                    if (chosen || (Focused && ShowFocusCues)) using (Pen rim = new Pen(chosen ? Hot : Edge, line)) graphics.DrawPath(rim, path);
                }
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle((int)Math.Round(10 * s), 0, Width - (int)Math.Round(16 * s), Height), Rose, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal sealed partial class Companion
    {
        internal string WorkAppsSaid { get { return preferences.WorkApps; } }
        internal string WorkHoldsSaid { get { return preferences.WorkHolds; } }

        // While working's app list and what it slows: each row's clock at Extend, Pause and Leave, her hunger by the
        // Tamagotchi row, every row stopped at infinity, the window at three sizes, and a mod's timer by its row.
#if CHECKS
        private void SmokeWorkApps(List<string> checks, string output)
        {
            string keptWas = Favourites.Kept, appsWas = preferences.WorkApps, holdsWas = Working.HoldsSaid;
            Func<Sight> aheadWas = Working.Ahead;
            Func<DateTime> realWas = Working.Real;
            int timesWas = preferences.WhileWorking;
            long fedWas = preferences.FedAt;
            INeonPet petWas = petStandIn;
            string kept = Path.Combine(output, "work-apps-used.txt");
            Sight work = new Sight { Program = "Code.exe" }, play = new Sight { Program = "SpaceGame.exe" };
            Action<Sight> front = delegate(Sight sight) { Working.Ahead = delegate { return sight; }; Working.Forget(); Working.Now(SimTime.UtcNow); };
            try
            {
                File.WriteAllText(kept, "");
                Favourites.Kept = kept;
                Favourites.Reload();
                DateTime at = DateTime.UtcNow;
                foreach (string one in new[] { "Spotify.exe", "brave.exe", "notepad.exe", "Discord.exe", "toolbox.exe", "Code.exe", "SpaceGame.exe" }) { Favourites.Seen(one, at); at = at.AddMinutes(10); }
                Favourites.Play("SpaceGame.exe");
                Favourites.Save();
                Favourites.Reload();
                if (!Favourites.Played("SpaceGame") || Working.KindOf("SpaceGame") != Working.Games || Working.KindOf("idea2023") != Working.Editors || Working.KindOf("winword") != Working.Office)
                    throw new Exception("A game seen in front wasn't kept as one, or her own work apps aren't under their kinds.");

                DateTime now = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);
                Working.Real = delegate { return now; };
                Working.HoldsSaid = null;
                // Only an app they added counts.
                SetWorkApps(new[] { "Code" });
                SetWhileWorking(5);
                front(work);
                Func<string, double> clock = Working.Clock;
                double chatter = clock(Working.Chatter), pet = clock(Working.Pet), care = clock(Working.CheckIns), roam = clock(Working.Wandering);
                now = now.AddSeconds(100);
                bool stretched = Math.Abs(clock(Working.Chatter) - chatter - 20) < 1e-6 && Math.Abs(clock(Working.Pet) - pet - 20) < 1e-6
                    && Math.Abs(clock(Working.CheckIns) - care - 100) < 1e-6 && Math.Abs(clock(Working.Wandering) - roam) < 1e-6;
                front(play);
                chatter = clock(Working.Chatter);
                roam = clock(Working.Wandering);
                now = now.AddSeconds(100);
                bool free = Math.Abs(clock(Working.Chatter) - chatter - 100) < 1e-6 && Math.Abs(clock(Working.Wandering) - roam - 100) < 1e-6 && Working.Rate(Working.CheckIns, false) == 1;
                if (!stretched || !free)
                    throw new Exception("While working's rows didn't count at their own rates, x5 at work and their pace off it: " + stretched + ", " + free);
                front(work);
                SetWorkHold(Working.Chatter, Working.Hold.Pause);
                SetWorkHold(Working.CheckIns, Working.Hold.Pause);
                SetWorkHold(Working.Wandering, Working.Hold.Leave);
                bool held = Working.Rate(Working.Chatter, true) == 0 && double.IsInfinity(ChatterStretch) && Working.Rate(Working.CheckIns, true) == 0 && Working.Rate(Working.Wandering, true) == 1
                    && (preferences.WorkHolds ?? "").IndexOf("check-ins=Pause", StringComparison.Ordinal) >= 0;
                int add;
                petStandIn = new StandInPet();
                preferences.FedAt = SimTime.UtcNow.AddHours(-4).Ticks;
                // The row by the clock alone, her rings left out; with them, a full fullness ring means no hunger at all.
                Func<bool> ringsWas = DesktopNeon.PetStats.Running;
                string extended, left, paused, fullRing;
                try
                {
                    DesktopNeon.PetStats.Running = delegate { return false; };
                    extended = Hunger("snack", out add);
                    SetWorkHold(Working.Pet, Working.Hold.Leave);
                    left = Hunger("snack", out add);
                    DesktopNeon.PetStats.Running = delegate { return true; };
                    fullRing = DesktopNeon.PetStats.Low("fullness") ? "low" : Hunger("snack", out add);
                    DesktopNeon.PetStats.Running = delegate { return false; };
                    SetWorkHold(Working.Pet, Working.Hold.Pause);
                    paused = Hunger("snack", out add);
                }
                finally { DesktopNeon.PetStats.Running = ringsWas; }
                if (!held || extended != null || left != "peckish" || paused != null || fullRing != null)
                    throw new Exception("A row's Pause or Leave didn't hold, or her hunger didn't follow the Tamagotchi row, or a full ring still said hungry: " + held + ", " + extended + ", " + left + ", " + paused + ", full ring " + fullRing);
                SetWhileWorking(Working.Never);
                front(play);
                double before = clock(Working.CheckIns);
                now = now.AddSeconds(100);
                bool stopped = Math.Abs(clock(Working.CheckIns) - before) < 1e-6 && Working.Rate(Working.Wandering, Working.Now(SimTime.UtcNow)) == 0 && Working.Rate(Working.ModMark + "any", false) == 0;
                if (!stopped) throw new Exception("At infinity every row didn't stop, whatever is in front.");
                checks.Add("PASS While working's rows: at x5 with a work app in front her chatter and Tamagotchi count a fifth, check-ins keep their pace and her wandering is locked; Pause and Leave hold per row and are kept; hunger follows the Tamagotchi row; at infinity every row stops whatever is in front, check-ins and mods' timers included");
            }
            finally
            {
                Working.Real = realWas;
                preferences.FedAt = fedWas;
                petStandIn = petWas;
            }

            try
            {
                if (mainframe == null) { checks.Add("LIMIT the work apps window: no Mainframe here"); return; }
                Working.HoldsSaid = null;
                SetWhileWorking(Working.Stock);
                float machine = mainframe.Px(1000) / 1000f;
                List<string> wrongs = new List<string>();
                System.Windows.Forms.FormWindowState stateWas = mainframe.WindowState;
                bool shownWas = mainframe.Visible;
                try
                {
                    mainframe.Restore();
                    foreach (float zoom in new[] { 1f, 1.5f, 2f })
                    {
                        string wrong = mainframe.WorkAppsAt(zoom / machine, Path.Combine(output, "focus-options-" + (int)(zoom * 100) + ".png"));
                        if (wrong != null) wrongs.Add((int)(zoom * 100) + "% " + wrong);
                    }
                }
                finally
                {
                    mainframe.WindowState = stateWas;
                    if (!shownWas) mainframe.Hide();
                }
                if (wrongs.Count > 0) throw new Exception("The " + Mainframe.FocusLabel + " window went wrong: " + string.Join(" / ", wrongs.ToArray()));
                checks.Add("PASS " + Mainframe.FocusLabel + " from its key in CAPRI, at 100%, 150% and 200%: a Focus section (its switch, While working) and a Quiet section (its switch, the Quiet timer's hours, quiet on calls and in videos, call windows), showing hers, Focus mode's switch and CAPRI's following each other; the Added list starts empty and her own work apps don't count; only apps she has seen are listed, by kind, A to Z; one search filters both lists; a 200-app list reaches every row by Down, the wheel and the bar; > adds, < takes off and back to the left, an .exe is kept by its name, << takes all off, and a row's dropdown sets its hold, all kept in her settings (pictures focus-options-*.png)");
                SmokeWorkTimer(checks, output, work, play, front);
            }
            finally
            {
                Working.Ahead = aheadWas;
                Working.Forget();
                Favourites.Kept = keptWas;
                Favourites.Reload();
                SetWorkApps(appsWas == null ? null : appsWas.Split('\n'));
                Working.HoldsSaid = holdsWas;
                SaveWorkHolds();
                preferences.WhileWorking = timesWas;
                Working.Times = WhileWorking;
                SavePreferences();
            }
        }
#endif

        // A code mod's Every timer: listed once it starts, held at the infinity sign and slower at x10 by Mod timers while a
        // work app is in front, at its pace with nothing of work in front, and its listing gone with the mod.
#if CHECKS
        private void SmokeWorkTimer(List<string> checks, string output, Sight work, Sight play, Action<Sight> front)
        {
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            const string id = "work-timer";
            string row = Working.ModMark + id;
            Func<string> ticksAt = delegate { return Path.Combine(Path.Combine(mods.HomeOf(id), id + "-data"), "ticks"); };
            Func<int> count = delegate { try { return File.Exists(ticksAt()) ? File.ReadAllText(ticksAt()).Length : 0; } catch (IOException) { return 0; } };
            Action<double> wait = delegate(double seconds)
            {
                System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                while (took.Elapsed.TotalSeconds < seconds) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            };
            Func<double, int> over = delegate(double seconds) { int from = count(); wait(seconds); return count() - from; };
            try
            {
                string file = Path.Combine(output, id + Mods.CodeExtension);
                File.WriteAllText(file, "// capri-mod: 1\n// id: " + id + "\n// name: Work Timer\n// version: 1\n// author: Smoke\n// description: A test.\n"
                    + "using System; using System.IO; using DesktopNeon;\n"
                    + "public class M : INeonMod { INeonHost c; public void Start(INeonHost h) { c = h; h.Timers.Every(0.1, () => File.AppendAllText(Path.Combine(c.Folder, \"ticks\"), \"x\")); }"
                    + " public bool Heard(string w) { return false; } public void Stop() { } }");
                front(play);
                if (!mainframe.ImportMod(file)) throw new Exception("The timer mod was refused: " + mainframe.ModStatusText);
                wait(0.8);
                mainframe.OpenWorkApps();
                mainframe.CloseWorkApps();
                if (count() < 2 || !Working.Mods().Contains(id))
                    throw new Exception("A mod's timer didn't list its mod: " + count() + " ticks, " + preferences.WorkHolds);
                int timersWas = preferences.ModTimers;
                front(work);
                SetModTimers(Working.Never);
                wait(0.3);
                int paused = over(1.0);
                SetModTimers(10);
                wait(1.1);
                int stretched = over(1.0);
                front(play);
                wait(1.1);
                int off = over(1.0);
                preferences.ModTimers = timersWas;
                Working.ModTimes = ModTimers;
                if (paused > 1 || stretched > 3 || off < 4 || stretched >= off)
                    throw new Exception("A mod's timer didn't follow Mod timers: held " + paused + ", x10 " + stretched + ", off work " + off + " ticks a second");
                Mod mod = mods.All.Find(each => each.File.Id == id);
                if (mod != null) mods.Remove(mod);
                wait(0.2);
                KeepWorkMods();
                if (Working.Mods().Contains(id) || (preferences.WorkHolds ?? "").IndexOf(row, StringComparison.Ordinal) >= 0) throw new Exception("A removed mod's row stayed in What it slows.");
                checks.Add("PASS a mod's capri.Timers: its first Every lists its mod; with a work app in front Mod timers at the infinity sign holds it (" + paused + " a second) and x10 slows it (" + stretched + "), with no work app in front it runs (" + off + "); removing the mod takes its listing");
            }
            finally
            {
                mainframe.ModAsk = askWas;
                Mod left = mods.All.Find(each => each.File.Id == id);
                if (left != null) mods.Remove(left);
                KeepWorkMods();
            }
        }
#endif
    }
}
