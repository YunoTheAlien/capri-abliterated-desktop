using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        private PersonalitySheet personalitySheet;

        // Personality settings: every setting of her personalities, moods and Dynamic shown as rows; a change is kept in the
        // Your Own layer.
        internal void OpenPersonalitySettings()
        {
            if (personalitySheet != null && !personalitySheet.IsDisposed && personalitySheet.Zoom != zoom) { personalitySheet.Dispose(); personalitySheet = null; }
            if (personalitySheet == null || personalitySheet.IsDisposed) personalitySheet = Kept(new PersonalitySheet(this, SheetZoom(PersonalitySheet.Wide, PersonalitySheet.Tall)));
            if (!personalitySheet.Visible) personalitySheet.Show(this);
            personalitySheet.Activate();
        }

#if CHECKS
        // For the checks: pick a row of the list by its name ("" for her baseline) and picture the window.
        internal void PicturePersonalitySettings(string who, string path)
        {
            OpenPersonalitySettings();
            personalitySheet.Pick(who);
            Application.DoEvents();
            using (Bitmap shot = new Bitmap(personalitySheet.Width, personalitySheet.Height))
            {
                personalitySheet.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                using (Bitmap cut = Outlined(shot, personalitySheet)) cut.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Each switch on the personality window timed, drawing included, in ms: Topics and back, her baseline, a
        // personality, Dynamic. Each is drawn once untimed first, so a first build's cost isn't counted as a switch.
        internal List<KeyValuePair<string, double>> PersonalityCosts()
        {
            OpenPersonalitySettings();
            Application.DoEvents();
            PersonalitySheet sheet = personalitySheet;
            List<KeyValuePair<string, double>> took = new List<KeyValuePair<string, double>>();
            List<string> split = new List<string>();
            Action<string, Action> time = delegate(string name, Action act)
            {
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                act();
                double built = watch.Elapsed.TotalMilliseconds;
                sheet.Refresh();
                took.Add(new KeyValuePair<string, double>(name, watch.Elapsed.TotalMilliseconds));
                split.Add(name + " " + built.ToString("0") + " + " + (watch.Elapsed.TotalMilliseconds - built).ToString("0") + " drawn [" + sheet.FillSplit + "]");
                Application.DoEvents();
            };
            sheet.ShowPart(true);
            sheet.ShowPart(false);
            sheet.Refresh();
            List<string> short_ = new List<string>();
            Action<string> tall = delegate(string after) { string wrong = sheet.PageWrong(); if (wrong != null) short_.Add(after + ": " + wrong); };
            time("Topics", delegate { sheet.ShowPart(true); }); tall("Topics");
            time("Personality", delegate { sheet.ShowPart(false); }); tall("back from Topics");
            time("her baseline", delegate { sheet.Pick(""); }); tall("her baseline");
            time("Sassy", delegate { sheet.Pick("Sassy"); }); tall("Sassy");
            time("Dynamic", delegate { sheet.Pick(Personalities.Dynamic); }); tall("Dynamic");
            if (short_.Count > 0) throw new Exception("A personality window page didn't cover its rows: " + string.Join("; ", short_.ToArray()));
            PersonalitySplit = string.Join(", ", split.ToArray());
            return took;
        }

        // The last timing's parts, each switch's own work then its drawing, for a check that found one slow.
        internal string PersonalitySplit = "";

        // The row names on its right side now, one a line, for the checks.
        internal string PersonalitySettingsRows { get { return personalitySheet == null || personalitySheet.IsDisposed ? "" : personalitySheet.Rows; } }
        internal string PersonalitySettingsValues { get { return personalitySheet == null || personalitySheet.IsDisposed ? "" : personalitySheet.RowValues; } }

        internal void ClosePersonalitySettings() { if (personalitySheet != null && !personalitySheet.IsDisposed) personalitySheet.Close(); }

        // For the checks: each row picked in turn, a wrong line wherever the right box's bar shows and the box doesn't
        // overflow, or the other way round; null when every one agrees.
        internal string PersonalityBarsWrong(string[] who, string folder)
        {
            List<string> wrong = new List<string>();
            foreach (string one in who)
            {
                PicturePersonalitySettings(one, System.IO.Path.Combine(folder, "personality-" + (one.Length == 0 ? "baseline" : one.ToLowerInvariant().Replace(' ', '-')) + ".png"));
                string said = personalitySheet.BarSays();
                if (said != null) wrong.Add((one.Length == 0 ? "Her baseline" : one) + ": " + said);
            }
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }
#endif

        private sealed class PersonalitySheet : Form, LookWindow
        {
            // The list in the one left column her windows share (LeftColumn), its bar inside the frame; the settings on the right.
            internal const int Wide = 1000, Tall = 620, Picks = LeftColumn.Wide + 10, Right = LeftColumn.Side, Panel = Wide - Right - 44, Top = 110;
            // The right edge of the settings box's frame, which the keys over it end on.
            private const int Edge = Right + Panel + 6;
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly ScrollPanel whoBox = new ScrollPanel(), setBox = new ScrollPanel();
            // The Topics page and a settings page for each kind of row (her baseline and the personalities, the moods,
            // Dynamic), each its own panel with its own rows: a switch shows one and hides the rest, never each control.
            private readonly System.Windows.Forms.Panel topicsBox0 = new System.Windows.Forms.Panel();
            private readonly Dictionary<string, System.Windows.Forms.Panel> rowPages = new Dictionary<string, System.Windows.Forms.Panel>(StringComparer.Ordinal);
            private readonly Dictionary<string, Dictionary<string, RowParts>> rowCaches = new Dictionary<string, Dictionary<string, RowParts>>(StringComparer.Ordinal);
            private string RowKind { get { return picked == Personalities.Dynamic ? "dynamic" : pickedMood ? "mood" : "who"; } }
            private System.Windows.Forms.Panel rowsBox
            {
                get
                {
                    System.Windows.Forms.Panel page;
                    if (!rowPages.TryGetValue(RowKind, out page)) { page = new System.Windows.Forms.Panel { Visible = false }; Dress(page); rowPages[RowKind] = page; }
                    return page;
                }
            }
            private Dictionary<string, RowParts> rowCache
            {
                get
                {
                    Dictionary<string, RowParts> cache;
                    if (!rowCaches.TryGetValue(RowKind, out cache)) rowCaches[RowKind] = cache = new Dictionary<string, RowParts>(StringComparer.Ordinal);
                    return cache;
                }
            }
            private void Dress(System.Windows.Forms.Panel page)
            {
                page.BackColor = Ground;
                page.Location = Point.Empty;
                page.Width = setBox.ClientSize.Width;
                setBox.Controls.Add(page);
            }
            private System.Windows.Forms.Panel topicsBox;
            private Control Into { get { return topicsShown ? (Control)(topicsBox ?? (topicsBox = topicsBox0)) : rowsBox; } }
            private readonly SlimBar whoBar = new SlimBar(), setBar = new SlimBar();
            private readonly List<WhoRow> whoRows = new List<WhoRow>();
            private readonly HashSet<string> folded = new HashSet<string>(StringComparer.Ordinal);
            private readonly List<string> rows = new List<string>();
            // Null for her baseline, else a personality or mood by name; Dynamic is its own page.
            private string picked;
            private bool pickedMood;

            // What each setting is and how far it goes, where the code has one: its stock value, its lowest and highest,
            // and its step. A setting a file holds that isn't here still shows, with a range from its own value.
            private static readonly Dictionary<string, double[]> Known = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "flirt", new double[] { 2, 0, 10, 1 } }, { "cringe", new double[] { 0, 0, 100, 5 } },
                { "sulks after", new double[] { 3, 0, 10, 1 } }, { "sulks at upset", new double[] { 6, 0, 20, 1 } },
                { "sulk alone", new double[] { 300, 0, 900, 30 } }, { "ignored dodge", new double[] { 25, 0, 100, 5 } },
                { "kind returns", new double[] { 1, 0.2, 2, 0.01 } }, { "mean scale", new double[] { 1, 0.15, 2, 0.01 } },
                { "drift push", new double[] { 0, -1, 1, 0.05 } }, { "like fades", new double[] { 0.6, 0, 1, 0.05 } },
                { "like least", new double[] { 0.4, 0, 1, 0.05 } }, { "dislike grows", new double[] { 0.35, 0, 1, 0.05 } },
                { "dislike most", new double[] { 2.5, 1, 5, 0.25 } }, { "willing pull", new double[] { 0.05, 0, 0.2, 0.01 } },
                { "willing slows", new double[] { 0.1, 0, 0.2, 0.01 } }, { "prank minutes", new double[] { Companion.PrankStockMinutes, 2, Companion.PrankMostMinutes, 1 } },
                { Personalities.BoredKey, new double[] { 45, 15, 90, 5 } },
                { "gives up at", new double[] { 0, 0, 120, 5 } }, { "gives up minutes", new double[] { 45, 0, 240, 5 } },
                { "rotate min hours", new double[] { 4, 0.25, 24, 0.25 } }, { "rotate max hours", new double[] { 8, 0.25, 24, 0.25 } },
                { "forward min", new double[] { 2, 0, 10, 1 } }, { "forward max", new double[] { 8, 0, 10, 1 } },
                { "mood share", new double[] { 50, 0, 100, 5 } }, { "forget after", new double[] { 0, 0, 600, 10 } },
                { SceneFrom, new double[] { DesktopNeon.Scenes.FromStock, DesktopNeon.Scenes.OftenLeast, DesktopNeon.Scenes.OftenMost, 1 } },
                { SceneTo, new double[] { DesktopNeon.Scenes.ToStock, DesktopNeon.Scenes.OftenLeast, DesktopNeon.Scenes.OftenMost, 1 } }, { SceneMinutes, new double[] { SceneMinutesStock, 1, DesktopNeon.Scenes.MostMinutes, 1 } }
            };

            // Her scenes' two settings, kept with the personality's own settings.
            internal const string Scenes = "Scenes", SceneFrom = DesktopNeon.Scenes.FromKey, SceneTo = DesktopNeon.Scenes.ToKey, SceneMinutes = DesktopNeon.Scenes.RuntimeKey, SceneOn = "scenes on";
            internal const double SceneMinutesStock = DesktopNeon.Scenes.MinutesStock;
            internal const string SceneNote = "She can start a scene that involves her interests or desires for a while, starts with her asking you.";

            internal PersonalitySheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Personality settings";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Heading(this, "PERSONALITY SETTINGS >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, TitleKeysTop, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("", 28, 52, Small, Faint, this);
                // Personality settings and Her topics are one window: a key each on the title's line, the part showing lit.
                parts[0] = Make("Personality", 260, 17, 110, 24, delegate { ShowPart(false); });
                parts[1] = Make("Topics", 376, 17, 110, 24, delegate { ShowPart(true); });
                parts[1].AccessibleName = "Her topics: what each personality of hers is into";
                // Hear her, Defaults and Default all end on the box's right edge, one gap apart, as Topics' line does.
                pageKeys.Add(Make("Hear her", Edge - 88 - 8 - 100 - 8 - 100, 78, 100, 22, delegate { HearPicked(); }));
                pageKeys.Add(Make("Defaults", Edge - 88 - 8 - 100, 78, 100, 22, delegate { owner.neonApp.ResetYourOwn(picked); Fill(); }));
                // Its band from the list's box at the left to the box's right edge.
                capriHead = Heading(this, "HER >", new Point(Z(38), Z(84)), Type(10f * zoom, true), White, Picks + 6);
                // Topics' own line, at the right edge: a personality and a mood to roll by, then Reroll Capri.
                rollKey = Make("Reroll " + Brain.HerName, Edge - 160, 78, 160, 22, delegate { Reroll(); });
                rollKey.AccessibleName = "Reroll " + Brain.HerName + ": her topics picked again for the personality and mood chosen";
                moodMenu = owner.Dropdown();
                moodKey = Make("", Edge - 160 - 8 - 170, 78, 170, 22, delegate { moodMenu.Show(moodKey, new Point(0, moodKey.Height)); });
                moodKey.Chevron = true;
                moodKey.AccessibleName = "The mood to roll her topics by";
                whoMenu = owner.Dropdown();
                whoKey = Make("", Edge - 160 - 8 - 170 - 8 - 170, 78, 170, 22, delegate { whoMenu.Show(whoKey, new Point(0, whoKey.Height)); });
                whoKey.Chevron = true;
                whoKey.AccessibleName = "The personality to roll her topics by";
                rollKeys.AddRange(new[] { whoKey, moodKey, rollKey });
                Disposed += delegate { whoMenu.Dispose(); moodMenu.Dispose(); };
                FillRollMenus();
                pageKeys.Add(Make("Default all", Edge - 88, 78, 88, 22, delegate { owner.neonApp.ResetYourOwn(null); Fill(); }));
                ShowPart(false);
                Boxed(whoBox, whoBar, Box(28, Top, Picks, Tall - Top - 28));
                Boxed(setBox, setBar, Box(Right + 4, Top, Panel, Tall - Top - 28));
                Dress(topicsBox ?? (topicsBox = topicsBox0));
                Pages();
                BuildWho();
                owner.Fit(this);
                ResumeLayout(false);
                Pick("");
            }

            private Font Small { get { return Look.Mono(8.5f * Zoom, FontStyle.Regular, GraphicsUnit.Point); } }

            // Which part shows: her settings, or Her topics for the one picked. The settings page's own keys go on Her topics.
            private bool topicsShown;
            private Head capriHead;
            private Key whoKey, moodKey, rollKey;
            private ContextMenuStrip whoMenu, moodMenu;
            private readonly List<Key> rollKeys = new List<Key>();
            private string rollWho, rollMood;

            // The side's own personalities and moods, the ones the list on the left shows.
            private void FillRollMenus()
            {
                if (rollWho == null) rollWho = Personalities.Under ?? Personalities.Chosen ?? "";
                if (rollWho == Personalities.Dynamic || rollWho == Personalities.Stock) rollWho = "";
                whoMenu.Items.Clear();
                whoMenu.Items.Add(Choice(RandomPick, rollWho == RandomPick, delegate { rollWho = RandomPick; FillRollMenus(); }));
                foreach (string named in Personalities.Names)
                {
                    if (named == Personalities.Stock || named == Personalities.Dynamic) continue;
                    string one = named;
                    if (rollWho.Length == 0) rollWho = one;
                    whoMenu.Items.Add(Choice(one, one == rollWho, delegate { rollWho = one; FillRollMenus(); }));
                }
                moodMenu.Items.Clear();
                moodMenu.Items.Add(Choice("No mood", string.IsNullOrEmpty(rollMood), delegate { rollMood = null; FillRollMenus(); }));
                foreach (string named in Dynamics.Allowed) { string one = named; moodMenu.Items.Add(Choice(one, one == rollMood, delegate { rollMood = one; FillRollMenus(); })); }
                whoKey.Text = rollWho;
                moodKey.Text = rollWho == RandomPick ? RandomPick : string.IsNullOrEmpty(rollMood) ? "No mood" : rollMood;
                moodKey.Enabled = rollWho != RandomPick;
            }

            // Her topics, love languages and, on the side that has it, her own set, picked again for the personality and
            // mood chosen. Random: she picks both from the side's own lists and becomes them.
            internal const string RandomPick = "Random";
            internal static Random Dice = new Random();

            private void Reroll()
            {
                if (string.IsNullOrEmpty(rollWho)) return;
                string who = rollWho, mood = rollMood;
                if (who == RandomPick)
                {
                    List<string> names = new List<string>(Personalities.Names);
                    names.RemoveAll(n => n == Personalities.Stock || n == Personalities.Dynamic);
                    List<string> moods = Dynamics.Allowed;
                    if (names.Count == 0) return;
                    who = names[Dice.Next(names.Count)];
                    int at = Dice.Next(moods.Count + 1);
                    mood = at == moods.Count ? null : moods[at];
                }
                Topics.Reroll(who, mood);
                LoveLanguages.Reroll(who, mood);
                OwnSet.Reroll(who, mood);
                if (rollWho == RandomPick)
                {
                    owner.neonApp.PickPersonality(who);
                    Dynamics.Hold(mood ?? "");
                    owner.ShowPersonality();
                    Rolled = who + (mood == null ? "" : " | " + mood);
                }
                if (picked != who) Pick(who); else Fill();
            }

            // What Random last landed on, for the checks.
            internal string Rolled { get; private set; }

            internal void RerollRandom() { rollWho = RandomPick; FillRollMenus(); Reroll(); }
            private readonly Key[] parts = new Key[2];
            private readonly List<Key> pageKeys = new List<Key>();
#if CHECKS
            // Null when Hear her, Defaults and Default all run in that order to the box's right edge, one gap apart.
            internal string PageKeysRight()
            {
                if (pageKeys.Count != 3) return pageKeys.Count + " page keys";
                List<Key> keys = new List<Key>(pageKeys);
                keys.Sort(delegate(Key a, Key b) { return a.Left.CompareTo(b.Left); });
                if (keys[0].Text != "Hear her" || keys[1].Text != "Defaults" || keys[2].Text != "Default all") return "page keys in the order " + keys[0].Text + ", " + keys[1].Text + ", " + keys[2].Text;
                if (Math.Abs(keys[2].Right - Z(Edge)) > 1) return "Default all ends at " + keys[2].Right + ", the box's edge at " + Z(Edge);
                int gap = keys[1].Left - keys[0].Right;
                if (Math.Abs(keys[2].Left - keys[1].Right - gap) > 1) return "page keys " + gap + " and " + (keys[2].Left - keys[1].Right) + " apart";
                return null;
            }
#endif

            internal bool TopicsShown { get { return topicsShown; } }

            internal void ShowPart(bool topics)
            {
                topicsShown = topics;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] == null) continue;
                    bool lit = (i == 1) == topics;
                    parts[i].Accent = lit ? Cyan : Rose;
                    parts[i].Status = lit ? "Shown" : null;
                    parts[i].Invalidate();
                }
                foreach (Key one in pageKeys) one.Visible = !topics;
                foreach (Key one in rollKeys) one.Visible = topics;
                // The list without its moods on the Topics page; a mood picked there goes back to her baseline.
                foreach (Control one in moodParts) one.Visible = !topics;
                whoBar.Sync();
                if (topics && pickedMood) { picked = ""; pickedMood = false; }
                foreach (WhoRow one in whoRows) one.Ticked = string.Equals((string)one.Tag, picked ?? "", StringComparison.OrdinalIgnoreCase);
                if (capriHead != null) { capriHead.Span = Picks + 6; Invalidate(); }
                if (picked != null) Fill();
            }

            // Topics: hers (interests, love languages, her set) then theirs the same, each a fold of name, %, this week and
            // Remove with an add row. Her baseline and Dynamic show the personality she is in now.
            private void TopicsPage(int wide)
            {
                List<string> hers = new List<string>();
                string who = picked.Length > 0 && picked != Personalities.Dynamic && !pickedMood ? picked : Personalities.Under ?? Personalities.Chosen ?? "";
                bool personality = who.Length > 0 && who != Personalities.Dynamic;
                // Her topics are one set whoever she is; the personality she is in leans the first picks.
                if (personality) hers.AddRange(Topics.Hers(who, null));
                else { string[] kept = Topics.Saved(Topics.Shared); if (kept != null) hers.AddRange(kept); }
                // Then the ones she dislikes, under nought.
                foreach (string one in Topics.Disliked()) if (!hers.Exists(h => string.Equals(h, one, StringComparison.OrdinalIgnoreCase))) hers.Add(one);
                int y = 0;
                topicFolds.Clear();
                Random start = new Random();
                List<string> theirs = new List<string>(Topics.TheirFlagged(true));
                {
                    TopicFold("HER TOPICS", hers, Pct(hers, delegate(string one) { return Fields.Level(Fields.Topic, Topics.Shared, one, 40 + start.Next(31)); }), wide, ref y, delegate(string one)
                    {
                        if (Topics.IsDisliked(one)) { Topics.Undislike(one); return; }
                        List<string> left = new List<string>(Topics.Saved(Topics.Shared) ?? new string[0]);
                        left.RemoveAll(t => string.Equals(t, one, StringComparison.OrdinalIgnoreCase));
                        Topics.Save(Topics.Shared, left.ToArray());
                        List<string> hand = new List<string>(Topics.Saved(Topics.ByHand + Topics.Shared) ?? new string[0]);
                        if (hand.RemoveAll(t => string.Equals(t, one, StringComparison.OrdinalIgnoreCase)) > 0) Topics.Save(Topics.ByHand + Topics.Shared, hand.ToArray());
                    }, delegate(string one)
                    {
                        one = Canon(one);
                        List<string> mine = new List<string>(Topics.Saved(Topics.Shared) ?? hers.ToArray());
                        if (!mine.Exists(t => string.Equals(t, one, StringComparison.OrdinalIgnoreCase))) mine.Add(one);
                        Topics.Save(Topics.Shared, mine.ToArray());
                        Topics.AddedByHand(who, one);
                        Fields.In(Fields.Topic, Topics.Shared, one, 60);
                    }, "A topic of hers", delegate(string one) { return Fields.Interactions(Fields.Topic, Topics.Shared, one); }, TopicNames(), delegate(string one, double level)
                    {
                        one = Canon(one);
                        // Under nought she dislikes it; back over it and it's one of hers again.
                        if (level < 0) { Topics.Dislike(one, level); return; }
                        if (Topics.IsDisliked(one))
                        {
                            Topics.Undislike(one);
                            List<string> mine = new List<string>(Topics.Saved(Topics.Shared) ?? new string[0]);
                            if (!mine.Exists(t => string.Equals(t, one, StringComparison.OrdinalIgnoreCase))) { mine.Add(one); Topics.Save(Topics.Shared, mine.ToArray()); }
                        }
                        Fields.Set(Fields.Topic, Topics.Shared, one, level);
                    }, true);
                }
                if (personality)
                {
                    // Her love languages, both sides: strongest first, the first one furthest in.
                    List<string> loves = new List<string>(LoveLanguages.Hers(who));
                    foreach (string not in LoveLanguages.NotWanted(who)) if (!loves.Contains(not)) loves.Add(not);
                    y += 10;
                    TopicFold(LoveLanguages.Title, loves, Pct(loves, delegate(string one) { return LoveLanguages.Level(who, one); }), wide, ref y,
                        delegate(string one) { LoveLanguages.Remove(who, one); LoveLanguages.Want(who, one); }, delegate(string one) { LoveLanguages.Add(who, one); string named = LoveLanguages.Match(one); if (named != null) Fields.In(Fields.Love, who, named, 60); },
                        "A love language for " + who, delegate(string one) { return Fields.Interactions(Fields.Love, who, one); }, LoveNames(),
                        delegate(string one, double level)
                        {
                            string named = LoveLanguages.Match(one);
                            if (named == null) return;
                            // Under nought she doesn't want it; back over it and it's hers again.
                            if (level < 0) { LoveLanguages.NotWant(who, named, level); return; }
                            LoveLanguages.Add(who, named);
                            Fields.Set(Fields.Love, who, named, level);
                        });
                }
                // Her pet names: the words of hers she likes hearing, how often each was said to her this week, no %.
                if (personality)
                {
                    List<string> names = PetNames(who);
                    y += 10;
                    TopicFold("HER PET NAMES", names, Pct(names, delegate(string one) { return double.NaN; }), wide, ref y,
                        delegate(string one) { Fields.Out(Fields.Word, who, one); }, delegate(string one) { Fields.In(Fields.Word, who, one.ToLowerInvariant(), 0); },
                        "A pet name for " + who, delegate(string one) { return Fields.Interactions(Fields.Word, who, one); }, AllPetNames());
                }
                // Her set, on her other side only: its title and names are the side's data.
                if (personality && OwnSet.Shown)
                {
                    List<string> set = new List<string>();
                    List<Topics.Topic> levels = new List<Topics.Topic>();
                    foreach (KeyValuePair<string, double> one in OwnSet.Hers(who)) { set.Add(one.Key); levels.Add(new Topics.Topic { Name = one.Key, Heading = Percent(one.Value) }); }
                    y += 10;
                    TopicFold(OwnSet.Title, set, levels, wide, ref y, delegate(string one) { OwnSet.Remove(who, one); }, delegate(string one) { OwnSet.Add(who, one); }, "Add one for " + who, delegate(string one) { return OwnSet.Interactions(who, one); }, OwnSet.Items, delegate(string one, double level) { OwnSet.Set(who, one, level); });
                }
                y += 10;
                TopicFold("YOUR TOPICS", theirs, Pct(theirs, delegate(string one) { return Fields.Level(Fields.Topic, Fields.Yours, one, 30); }), wide, ref y, Topics.Unflag,
                    delegate(string one) { one = Canon(one); Topics.AddTheirs(one); Fields.In(Fields.Topic, Fields.Yours, one, 60); }, "A topic of yours", delegate(string one) { return Fields.Interactions(Fields.Topic, Fields.Yours, one); }, TopicNames(), delegate(string one, double level) { Fields.Set(Fields.Topic, Fields.Yours, Canon(one), level); });
                List<string> given = Fields.Shown(Fields.Love, Fields.Yours);
                y += 10;
                TopicFold(LoveLanguages.TitleYours, given, Pct(given, delegate(string one) { return Fields.Level(Fields.Love, Fields.Yours, one, 0); }), wide, ref y,
                    delegate(string one) { Fields.Out(Fields.Love, Fields.Yours, one); }, delegate(string one) { string named = LoveLanguages.Match(one); if (named != null) Fields.In(Fields.Love, Fields.Yours, named, 60); },
                    "A love language of yours", delegate(string one) { return Fields.Interactions(Fields.Love, Fields.Yours, one); }, LoveNames(),
                    delegate(string one, double level) { string named = LoveLanguages.Match(one); if (named != null) Fields.Set(Fields.Love, Fields.Yours, named, level); });
                if (!OwnSet.Shown || OwnSet.YoursTitle.Length == 0) return;
                List<string> theirSet = new List<string>();
                List<Topics.Topic> theirLevels = new List<Topics.Topic>();
                foreach (KeyValuePair<string, double> one in OwnSet.Hers(OwnSet.Yours)) { theirSet.Add(one.Key); theirLevels.Add(new Topics.Topic { Name = one.Key, Heading = Percent(one.Value) }); }
                y += 10;
                TopicFold(OwnSet.YoursTitle, theirSet, theirLevels, wide, ref y, delegate(string one) { OwnSet.Remove(OwnSet.Yours, one); }, delegate(string one) { OwnSet.Add(OwnSet.Yours, one); }, "One of yours", delegate(string one) { return OwnSet.Interactions(OwnSet.Yours, one); }, OwnSet.Items, delegate(string one, double level) { OwnSet.Set(OwnSet.Yours, one, level); });
            }

            // A typed topic as her list spells it, when it is one of hers.
            private static string Canon(string typed)
            {
                Topics.Topic known = Topics.All().Find(t => string.Equals(t.Name, typed, StringComparison.OrdinalIgnoreCase));
                return known != null ? known.Name : typed;
            }

            private static string[] TopicNames() { return Topics.All().ConvertAll(t => t.Name).ToArray(); }

            private static string[] LoveNames()
            {
                string[] names = new string[LoveLanguages.Five.GetLength(0)];
                for (int i = 0; i < names.Length; i++) names[i] = LoveLanguages.Five[i, 0];
                return names;
            }

            // NaN for a list with no % (her pet names); under nought for one she dislikes.
            private static string Percent(double level) { return double.IsNaN(level) ? "" : Math.Round(level).ToString(CultureInfo.InvariantCulture) + "%"; }

            // The words a personality's file says she likes hearing (worth above nought), less any taken out, and any added.
            private static List<string> PetNames(string who)
            {
                List<string> names = new List<string>();
                List<KeyValuePair<string, string>> liked = Find(Sections(TextOf(who)), Personalities.WordsHeading);
                if (liked != null)
                    foreach (KeyValuePair<string, string> one in liked)
                    {
                        double worth;
                        if (one.Value != null && double.TryParse(one.Value.TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out worth) && worth > 0
                            && !Fields.IsOut(Fields.Word, who, one.Key.ToLowerInvariant()) && !names.Contains(one.Key.ToLowerInvariant())) names.Add(one.Key.ToLowerInvariant());
                    }
                foreach (string one in Fields.Added(Fields.Word, who)) if (!names.Contains(one)) names.Add(one);
                return names;
            }

            // Every personality's liked words, for the add row to fill in.
            private static string[] AllPetNames()
            {
                List<string> all = new List<string>();
                foreach (string named in Personalities.Names)
                {
                    if (named == Personalities.Stock || named == Personalities.Dynamic) continue;
                    List<KeyValuePair<string, string>> liked = Find(Sections(TextOf(named)), Personalities.WordsHeading);
                    if (liked != null) foreach (KeyValuePair<string, string> one in liked) if (!all.Contains(one.Key.ToLowerInvariant())) all.Add(one.Key.ToLowerInvariant());
                }
                return all.ToArray();
            }

            private static string TextOf(string named)
            {
                try
                {
                    string path = Personalities.PathOf(named);
                    return path != null && File.Exists(path) ? FileSlots.ReadText(path) : Personalities.Written(named);
                }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); return ""; }
            }

            // Each name with its % where the fold's middle column reads it.
            private static List<Topics.Topic> Pct(List<string> names, Func<string, double> level)
            {
                List<Topics.Topic> made = new List<Topics.Topic>();
                foreach (string one in names) made.Add(new Topics.Topic { Name = one, Heading = Percent(level(one)) });
                return made;
            }

            // A fold's controls kept and refilled: its head, a slot a row, its add row; a refill sets their words.
            private sealed class FoldParts
            {
                internal FoldHead Head;
                internal readonly List<TopicSlot> Slots = new List<TopicSlot>();
                internal Entry Adding;
                internal Key Plus;
                internal Action Adds;
                internal bool Used;
            }

            private sealed class TopicSlot
            {
                internal Note Name, Heading, Counts;
                internal Key Off;
                // Her drive, passion and interest on it, as three of her sliders.
                internal Slider[] Dpis;
                internal string Topic;
                internal Action<string> Remove;
            }

            private readonly Dictionary<string, FoldParts> foldCache = new Dictionary<string, FoldParts>(StringComparer.Ordinal);

            // With counts: its % and what was done for it this week stand in its middle column, side by side.
            private static readonly string[] DpiSteps = MakeDpiSteps();
            private static readonly string[] DpiNames = { "Drive", "Passion", "Interest" };

            private static string[] MakeDpiSteps()
            {
                string[] steps = new string[21];
                for (int i = 0; i < steps.Length; i++) steps[i] = (i * 5).ToString(CultureInfo.InvariantCulture);
                return steps;
            }

            private void TopicFold(string title, List<string> names, List<Topics.Topic> all, int wide, ref int y, Action<string> remove, Action<string> add, string cue, Func<string, int> counts = null, string[] suggest = null, Action<string, double> set = null, bool dpi = false)
            {
                string key = title + "|" + (counts != null) + "|" + (add != null);
                FoldParts fold;
                if (!foldCache.TryGetValue(key, out fold))
                {
                    fold = new FoldParts { Head = new FoldHead { Font = Type(9.5f * Zoom, true), Open = true } };
                    Into.Controls.Add(fold.Head);
                    foldCache[key] = fold;
                }
                fold.Used = true;
                fold.Head.Text = title + "  (" + names.Count + ")";
                fold.Head.Bounds = new Rectangle(0, Z(y), Z(wide), Z(25));
                fold.Head.Visible = true;
                if (dpi)
                {
                    int from = 186 + 64 + 86, each = Math.Max(30, (wide - 88 - 8 - from - 12) / 3);
                    // Their names on the heading's own band, no box of their own.
                    fold.Head.Labels.Clear();
                    for (int k = 0; k < 3; k++) fold.Head.Labels.Add(new KeyValuePair<Rectangle, string>(new Rectangle(Z(from + k * (each + 6)), 0, Z(each), Z(25)), DpiNames[k].ToLowerInvariant()));
                    fold.Head.Invalidate();
                }
                y += 30;
                int middle = Math.Max(40, wide - 88 - 8 - 186), at = 0;
                foreach (string name in names)
                {
                    string one = name;
                    Topics.Topic found = all.Find(t => string.Equals(t.Name, one, StringComparison.OrdinalIgnoreCase));
                    rows.Add(one);
                    TopicSlot slot;
                    if (at < fold.Slots.Count) slot = fold.Slots[at];
                    else
                    {
                        slot = new TopicSlot();
                        TopicSlot mine = slot;
                        slot.Name = new Note { Font = Font, ForeColor = Rose, BackColor = Ground, AutoSize = false, UseMnemonic = false, Cuts = true };
                        slot.Heading = new Note { Font = Font, ForeColor = Cyan, BackColor = Ground, AutoSize = false, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Cuts = true };
                        if (counts != null) slot.Counts = new Note { Font = Font, ForeColor = Rose, BackColor = Ground, AutoSize = false, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Cuts = true };
                        if (dpi)
                        {
                            slot.Dpis = new Slider[3];
                            for (int k = 0; k < 3; k++)
                            {
                                int which = k;
                                Slider bar = new Slider(DpiSteps) { Font = Font, Shown = "", TickEvery = 4 };
                                bar.Changed += delegate
                                {
                                    if (refilling || mine.Topic == null) return;
                                    DesktopNeon.Dpi.Set(mine.Topic, which, bar.Value * 5);
                                    bar.Shown = "";
                                    DpiTip(bar, which, bar.Value * 5);
                                };
                                slot.Dpis[k] = bar;
                                Into.Controls.Add(bar);
                            }
                        }
                        slot.Off = new Key { Text = "Remove", Font = Type(9f * Zoom, true) };
                        slot.Off.Click += delegate { mine.Remove(mine.Topic); Fill(); };
                        Into.Controls.Add(slot.Name);
                        Into.Controls.Add(slot.Heading);
                        if (slot.Counts != null) Into.Controls.Add(slot.Counts);
                        Into.Controls.Add(slot.Off);
                        fold.Slots.Add(slot);
                    }
                    at++;
                    slot.Topic = one;
                    slot.Remove = remove;
                    slot.Name.Text = one;
                    slot.Name.Bounds = new Rectangle(Z(2), Z(y + 3), Z(176), Z(18));
                    slot.Heading.Text = found == null ? "" : found.Heading;
                    slot.Heading.Bounds = new Rectangle(Z(186), Z(y + 3), Z(counts == null ? middle : 56), Z(18));
                    if (slot.Counts != null)
                    {
                        slot.Counts.Text = counts(one) + " this week";
                        slot.Counts.Bounds = new Rectangle(Z(186 + 64), Z(y + 3), Z(slot.Dpis != null ? 82 : Math.Max(40, middle - 64)), Z(18));
                    }
                    if (slot.Dpis != null)
                    {
                        // Between this week and Remove, three alike, each its number in its tip.
                        int from = 186 + 64 + 86, each = Math.Max(30, (wide - 88 - 8 - from - 12) / 3);
                        int[] now = DesktopNeon.Dpi.Of(one);
                        bool was = refilling;
                        refilling = true;
                        for (int k = 0; k < 3; k++)
                        {
                            slot.Dpis[k].Bounds = new Rectangle(Z(from + k * (each + 6)), Z(y), Z(each), Z(22));
                            slot.Dpis[k].Value = Math.Max(0, Math.Min(20, (int)Math.Round(now[k] / 5.0)));
                            slot.Dpis[k].Shown = "";
                            slot.Dpis[k].AccessibleName = DpiNames[k] + " for " + one;
                            DpiTip(slot.Dpis[k], k, now[k]);
                            slot.Dpis[k].Visible = true;
                        }
                        refilling = was;
                    }
                    slot.Off.AccessibleName = "Remove " + one + " from " + title.ToLowerInvariant();
                    slot.Off.Bounds = new Rectangle(Z(wide - 88), Z(y), Z(88), Z(22));
                    foreach (Control c in new Control[] { slot.Name, slot.Heading, slot.Counts, slot.Off }) if (c != null) c.Visible = true;
                    y += 28;
                }
                for (int left = at; left < fold.Slots.Count; left++)
                {
                    foreach (Control c in new Control[] { fold.Slots[left].Name, fold.Slots[left].Heading, fold.Slots[left].Counts, fold.Slots[left].Off }) if (c != null) { c.Visible = false; c.Top = 0; }
                    if (fold.Slots[left].Dpis != null) foreach (Slider bar in fold.Slots[left].Dpis) { bar.Visible = false; bar.Top = 0; }
                }
                topicFolds.Add(title + (add != null ? " + add" : ""));
                if (add == null) return;
                // Her add row, as Her memory has it: a box and an Add key.
                if (fold.Adding == null)
                {
                    FoldParts mine = fold;
                    fold.Adding = new Entry { Cue = cue };
                    fold.Adding.Box.AccessibleName = cue;
                    fold.Plus = new Key { Text = "Add", Font = Type(9f * Zoom, true) };
                    fold.Plus.Click += delegate { mine.Adds(); };
                    fold.Adding.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; mine.Adds(); } };
                    Into.Controls.Add(fold.Adding);
                    Into.Controls.Add(fold.Plus);
                    // The names it knows fill in as they type, the rest marked; typing on or Backspace keeps their own words.
                    if (suggest != null && suggest.Length > 0)
                    {
                        fold.Adding.Box.AutoCompleteCustomSource.AddRange(suggest);
                        fold.Adding.Box.AutoCompleteSource = AutoCompleteSource.CustomSource;
                        fold.Adding.Box.AutoCompleteMode = AutoCompleteMode.Append;
                    }
                }
                Entry adding = fold.Adding;
                adding.Box.Text = "";
                adding.Bounds = new Rectangle(Z(2), Z(y), Z(wide - 88 - 10), Z(24));
                fold.Plus.Bounds = new Rectangle(Z(wide - 88), Z(y), Z(88), Z(24));
                adding.Visible = fold.Plus.Visible = true;
                fold.Adds = delegate
                {
                    string words = System.Text.RegularExpressions.Regex.Replace(adding.Box.Text ?? "", @"\s+", " ").Trim();
                    if (words.Length == 0) return;
                    // A % after the name sets how far into it: "Concerts 80%", or under nought for one she dislikes, "Politics -60%".
                    double level = double.NaN;
                    System.Text.RegularExpressions.Match part = System.Text.RegularExpressions.Regex.Match(words, @"^(.+?)\s+(-?\d{1,3})\s*%?$");
                    if (set != null && part.Success) { words = part.Groups[1].Value.Trim(); level = Math.Max(-100, Math.Min(100, int.Parse(part.Groups[2].Value, CultureInfo.InvariantCulture))); }
                    Topics.Topic known = all.Find(t => string.Equals(t.Name, words, StringComparison.OrdinalIgnoreCase));
                    add(known != null ? known.Name : words);
                    if (!double.IsNaN(level)) set(known != null ? known.Name : words, level);
                    Fill();
                };
                y += 30;
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            // A box that scrolls on its own, her slim bar inside its frame.
            private void Boxed(ScrollPanel panel, SlimBar bar, Rectangle bounds)
            {
                panel.BackColor = Ground;
                panel.AutoScroll = true;
                panel.Bounds = new Rectangle(bounds.X, bounds.Y, bounds.Width - Z(10), bounds.Height);
                Controls.Add(panel);
                bar.Bounds = new Rectangle(panel.Right + Z(3), panel.Top + Z(2), Z(SlimBar.Thin), panel.Height - Z(4));
                bar.BackColor = Ground;
                bar.Watch(panel);
                panel.Scrolled += delegate { bar.Invalidate(); };
                Controls.Add(bar);
                bar.BringToFront();
            }

            private Label Caption(string text, int x, int y, Font font, Color colour, Control into)
            {
                Label label = new Note { Text = text, Font = font, ForeColor = colour, BackColor = Ground, AutoSize = true, Location = new Point(Z(x), Z(y)) };
                label.UseMnemonic = false;
                if (colour == Rose) ((Note)label).Flush = true;
                into.Controls.Add(label);
                return label;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key { Text = text, Font = Type(9f * Zoom, true), Bounds = Box(x, y, width, height) };
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            // Her baseline, Dynamic, then every personality and every mood there are, as her own lists name them. Moods have
            // nothing on the Topics page, so it lists the rest.
            private void BuildWho()
            {
                whoRows.Clear();
                while (whoBox.Controls.Count > 0) whoBox.Controls[0].Dispose();
                int y = 0;
                AddWho("Her baseline", "", false, ref y);
                AddWho("Dynamic", Personalities.Dynamic, false, ref y);
                Divider("PERSONALITIES", ref y);
                foreach (string named in Personalities.Names)
                    if (named != Personalities.Stock && named != Personalities.Dynamic) AddWho(named, named, false, ref y);
                // The moods are made once and hidden on the Topics page, so switching pages never makes the list again.
                moodParts.Clear();
                int before = whoBox.Controls.Count;
                Divider("MOODS", ref y);
                foreach (string named in Dynamics.Allowed) AddWho(named, named, true, ref y);
                for (int i = before; i < whoBox.Controls.Count; i++) moodParts.Add(whoBox.Controls[i]);
                foreach (Control one in moodParts) one.Visible = !topicsShown;
            }

            private readonly List<Control> moodParts = new List<Control>();

            private void AddWho(string shown, string named, bool mood, ref int y)
            {
                WhoRow row = new WhoRow { Text = shown, Font = Font, Mood = mood, Tag = named, Bounds = new Rectangle(0, Z(y), Z(Picks - 24), Z(22)) };
                row.AccessibleName = shown + ": its settings on the right";
                row.Tick += delegate { Pick(named); };
                row.Only += delegate { Pick(named); };
                whoBox.Controls.Add(row);
                whoRows.Add(row);
                y += 24;
            }

            private void Divider(string text, ref int y)
            {
                y += 6;
                whoBox.Controls.Add(new Note { Text = text, Font = Look.Mono(8f * Zoom, FontStyle.Regular, GraphicsUnit.Point), ForeColor = Faint, BackColor = Ground, AutoSize = false, Bounds = new Rectangle(Z(2), Z(y), Z(Picks - 30), Z(14)) });
                y += 16;
            }

            // The right side for one row of the list: "" for her baseline.
            internal void Pick(string named)
            {
                picked = named ?? "";
                pickedMood = false;
                foreach (WhoRow one in whoRows)
                {
                    one.Ticked = string.Equals((string)one.Tag, picked, StringComparison.OrdinalIgnoreCase);
                    if (one.Ticked) pickedMood = one.Mood;
                    one.Invalidate();
                }
                Fill();
            }

            // "## heading" sections of a file, each line kept: "key: value", or a plain item with no value.
            private static List<KeyValuePair<string, List<KeyValuePair<string, string>>>> Sections(string text)
            {
                List<KeyValuePair<string, List<KeyValuePair<string, string>>>> found = new List<KeyValuePair<string, List<KeyValuePair<string, string>>>>();
                List<KeyValuePair<string, string>> under = null;
                foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("## ", StringComparison.Ordinal))
                    {
                        // A heading met again (her stock, then a mod's) is the same section, a later value over an earlier one.
                        string heading = line.Substring(3).Trim();
                        KeyValuePair<string, List<KeyValuePair<string, string>>> had = found.Find(one => string.Equals(one.Key, heading, StringComparison.OrdinalIgnoreCase));
                        if (had.Key != null) { under = had.Value; continue; }
                        under = new List<KeyValuePair<string, string>>();
                        found.Add(new KeyValuePair<string, List<KeyValuePair<string, string>>>(heading, under));
                        continue;
                    }
                    if (under == null || line.Length == 0 || line.StartsWith(">", StringComparison.Ordinal) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int colon = line.LastIndexOf(':');
                    KeyValuePair<string, string> item = colon > 0 ? new KeyValuePair<string, string>(line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim()) : new KeyValuePair<string, string>(line, null);
                    int same = item.Value == null ? -1 : under.FindIndex(one => one.Value != null && string.Equals(one.Key, item.Key, StringComparison.OrdinalIgnoreCase));
                    if (same >= 0) under[same] = item; else under.Add(item);
                }
                return found;
            }

            private string FileText()
            {
                try
                {
                    // As she reads it: her words with the side's stock settings, the mods' over them; their own is shown on top.
                    if (picked == Personalities.Dynamic)
                        return Dynamics.Kept != null && File.Exists(Dynamics.Kept) ? FileSlots.ReadText(Dynamics.Kept) : Dynamics.Settings;
                    if (pickedMood)
                    {
                        string mood = Dynamics.PathOf(picked);
                        return mood != null && File.Exists(mood) ? FileSlots.ReadText(mood) : Dynamics.MoodText(picked);
                    }
                    string path = Personalities.PathOf(picked);
                    return path != null && File.Exists(path) ? FileSlots.ReadText(path) : Personalities.Written(picked);
                }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); return ""; }
            }

#if CHECKS
            // Every zone of every personality and mood on this side, each setting with its value, and whether the page
            // showed it before settings-only and shows it now, as a list to look over before anything goes.
            internal string Zones()
            {
                System.Text.StringBuilder said = new System.Text.StringBuilder();
                List<string> who = new List<string> { "" };
                foreach (string named in Personalities.Names) if (named != Personalities.Stock && named != Personalities.Dynamic) who.Add(named);
                int people = who.Count;
                who.AddRange(Dynamics.Allowed);
                for (int at = 0; at < who.Count; at++)
                {
                    picked = who[at];
                    pickedMood = at >= people;
                    List<KeyValuePair<string, List<KeyValuePair<string, string>>>> sections = Sections(FileText());
                    said.Append("\n### ").Append(picked.Length == 0 ? "Her baseline" : picked).Append(pickedMood ? " (mood)" : "").Append("\n\n");
                    foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> part in sections)
                    {
                        bool before = part.Key == "How she reacts" || part.Key == "What she likes" || WantedBefore(part.Value);
                        bool now = part.Key == "How she reacts" || part.Key == "What she likes" || ((part.Key == Personalities.NeedsHeading || part.Key == Personalities.SwitchHeading) && Wanted(part.Value));
                        List<KeyValuePair<string, string>> valued = part.Value.FindAll(one => one.Value != null);
                        int words = part.Value.Count - valued.Count;
                        if (!before && !now) continue;
                        said.Append("1. ").Append(part.Key).Append(": ").Append(before ? "shown" : "not shown").Append(" before, ").Append(now ? "shown" : "not shown").Append(" now");
                        if (words > 0) said.Append("; ").Append(words).Append(" lines of words with no value");
                        said.Append("\n");
                        foreach (KeyValuePair<string, string> one in valued)
                            said.Append("   1. ").Append(one.Key).Append(": ").Append(one.Value).Append(Settable(one.Value) ? "" : " (words, no slider)").Append("\n");
                    }
                }
                picked = "";
                pickedMood = false;
                return said.ToString();
            }

            // Every personality's and mood's settings as the page shows them, a line each: "name: setting|setting|...".
            // The top of a setting's slider on one personality's page, as it shows.
            internal string TopOf(string named, string setting)
            {
                Pick(named);
                string top = null;
                foreach (Control one in rowsBox.Controls)
                {
                    if (!one.Visible) continue;
                    Slider bar = one as Slider;
                    if (bar != null && bar.AccessibleName == Shown(setting) && bar.Choices.Length > 0) top = bar.Choices[bar.Choices.Length - 1];
                }
                return top;
            }

            internal string SettingsList()
            {
                System.Text.StringBuilder said = new System.Text.StringBuilder();
                List<string> who = new List<string> { "" };
                foreach (string named in Personalities.Names) if (named != Personalities.Stock && named != Personalities.Dynamic) who.Add(named);
                who.AddRange(Dynamics.Allowed);
                foreach (string one in who)
                {
                    Pick(one);
                    said.Append(one.Length == 0 ? "Her baseline" : one).Append(": ").Append(string.Join("|", rows.ToArray())).Append("\n");
                }
                Pick("");
                return said.ToString();
            }

            // The rule the page had before settings-only, kept for that list.
            private static bool WantedBefore(List<KeyValuePair<string, string>> lines)
            {
                if (lines.Count == 0) return false;
                foreach (KeyValuePair<string, string> one in lines) if (one.Value != null) return true;
                return lines.Count <= 40 && lines.TrueForAll(one => one.Key.Split(' ').Length <= 3);
            }

            internal string BarSays()
            {
                bool over = setBox.DisplayRectangle.Height > setBox.ClientSize.Height + 1;
                return over == setBar.Visible ? null : "overflows " + over + ", bar shown " + setBar.Visible;
            }
#endif

            // Everything for the row picked: each section a fold, each setting a row. A row of the same kind, setting and
            // steps is kept and only its value set again, handlers quiet; making and freeing them took a switch 200 ms.
            private void Fill()
            {
                System.Diagnostics.Stopwatch parts = System.Diagnostics.Stopwatch.StartNew();
                double hid = 0, filled = 0, paged = 0;
                madeNow = 0;
                // Drawing held while its rows are shown, hidden and moved, then the window drawn once, as Toggles does: each
                // row shown again on its own cost a redraw and a layout.
                if (IsHandleCreated) SendMessage(Handle, 0x000B, IntPtr.Zero, IntPtr.Zero);
                setBox.SuspendLayout();
                rowsBox.SuspendLayout();
                topicsBox0.SuspendLayout();
                refilling = true;
                try
                {
                    HashSet<Control> keptRows = new HashSet<Control>();
                    int keptCount = 0;
                    foreach (RowParts one in rowCache.Values) { one.Used = false; keptCount += one.Controls.Length; }
                    // Never more than a few pages' worth kept.
                    if (keptCount > MostKept)
                    {
                        foreach (RowParts one in rowCache.Values) foreach (Control c in one.Controls) { rowsBox.Controls.Remove(c); c.Dispose(); }
                        rowCache.Clear();
                    }
                    foreach (RowParts one in rowCache.Values) foreach (Control c in one.Controls) keptRows.Add(c);
                    // What isn't kept is hidden now and let go a few at a time after, so freeing it never holds a switch.
                    if (topicsShown) foreach (FoldParts one in foldCache.Values) one.Used = false;
                    else foreach (Control old in new List<Control>(Each(rowsBox.Controls))) if (!keptRows.Contains(old)) { old.Visible = false; leaving.Add(old); }
                    if (leaving.Count > 0) Clock.After(letGo, TimeSpan.FromMilliseconds(LetGoMs), LetSomeGo);
                    rows.Clear();
                    rowValues.Clear();
                    setBox.AutoScrollPosition = Point.Empty;
                    hid = parts.Elapsed.TotalMilliseconds;
                    int onBefore = Into.Controls.Count;
                    FillRows();
                    addedNow = Into.Controls.Count - onBefore;
                    filled = parts.Elapsed.TotalMilliseconds;
                    foreach (RowParts one in rowCache.Values)
                        if (!one.Used) foreach (Control c in one.Controls) { c.Visible = false; c.Top = 0; }
                    if (topicsShown)
                        foreach (FoldParts one in foldCache.Values)
                            if (!one.Used)
                            {
                                one.Head.Visible = false;
                                foreach (TopicSlot slot in one.Slots) foreach (Control c in new Control[] { slot.Name, slot.Heading, slot.Counts, slot.Off }) if (c != null) c.Visible = false;
                                if (one.Adding != null) one.Adding.Visible = one.Plus.Visible = false;
                            }
                    Pages();
                    paged = parts.Elapsed.TotalMilliseconds;
                }
                finally
                {
                    refilling = false;
                    topicsBox0.ResumeLayout(false);
                    rowsBox.ResumeLayout(false);
                    setBox.ResumeLayout();
                    if (IsHandleCreated) { SendMessage(Handle, 0x000B, new IntPtr(1), IntPtr.Zero); Invalidate(true); }
                }
                setBar.Sync();
                FillSplit = "hide " + hid.ToString("0") + ", rows " + (filled - hid).ToString("0") + " (" + madeNow + " kept new, " + addedNow + " added), pages " + (paged - filled).ToString("0") + ", layout " + (parts.Elapsed.TotalMilliseconds - paged).ToString("0")
                    + " {" + RowsSplit + " | " + PagesSplit + "}; " + rowCache.Count + " kept, " + leaving.Count + " leaving, " + rowsBox.Controls.Count + " on the page";
            }

            // The last fill's parts in ms and what it made, kept and was letting go, for a check that found a switch slow.
            internal string FillSplit = "";
            private int madeNow, addedNow;
            [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, IntPtr high);

            private const int MostKept = 900, LetGoMs = 40, LetGoAtOnce = 20;

            // For the checks: the page in view shown, the other hidden, and as tall as the rows showing on it.
            internal string PageWrong()
            {
                System.Windows.Forms.Panel showing = topicsShown ? topicsBox : rowsBox, other = topicsShown ? rowsBox : topicsBox;
                if (!showing.Visible || other.Visible) return "the wrong page shows";
                foreach (System.Windows.Forms.Panel one in rowPages.Values) if (one != showing && one.Visible) return "two pages show";
                int bottom = 0, seen = 0;
                foreach (Control c in Each(showing.Controls)) if (c.Visible) { bottom = Math.Max(bottom, c.Bottom); seen++; }
                if (seen == 0) return "nothing shows on it";
                return showing.Height < bottom ? "it is " + showing.Height + " px for rows to " + bottom : null;
            }

            // The page in view shown and as tall as what shows on it, so the box scrolls to its end; the other hidden.
            private void Pages()
            {
                if (topicsBox == null) topicsBox = topicsBox0;
                System.Windows.Forms.Panel showing = topicsShown ? topicsBox : rowsBox, other = topicsShown ? rowsBox : topicsBox;
                // Shown first: a control in a hidden panel reads as hidden, whatever it was set to.
                System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
                showing.Visible = true;
                other.Visible = false;
                foreach (System.Windows.Forms.Panel one in rowPages.Values) if (one != showing) one.Visible = false;
                double shown = t.Elapsed.TotalMilliseconds;
                int bottom = 0;
                foreach (Control c in Each(showing.Controls)) if (c.Visible) bottom = Math.Max(bottom, c.Bottom);
                double read = t.Elapsed.TotalMilliseconds;
                int was = showing.Height;
                showing.Height = bottom + Z(4);
                double tall = t.Elapsed.TotalMilliseconds;
                showing.Width = Math.Max(showing.Width, setBox.ClientSize.Width);
                PagesSplit = "shown " + shown.ToString("0") + ", read " + (read - shown).ToString("0") + ", height " + was + " to " + showing.Height + " " + (tall - read).ToString("0") + ", width " + (t.Elapsed.TotalMilliseconds - tall).ToString("0");
            }
            internal string PagesSplit = "", RowsSplit = "";
            private readonly List<Control> leaving = new List<Control>();
            private readonly string letGo = Clock.Named("personality rows let go");

            // A few of the controls a switch left, freed; the rest on the next turn.
            private void LetSomeGo()
            {
                if (IsDisposed) return;
                int count = Math.Min(LetGoAtOnce, leaving.Count);
                setBox.SuspendLayout();
                for (int i = 0; i < count; i++) { Control one = leaving[i]; if (one.Parent != null) one.Parent.Controls.Remove(one); one.Dispose(); }
                setBox.ResumeLayout(false);
                leaving.RemoveRange(0, count);
                if (leaving.Count > 0) Clock.After(letGo, TimeSpan.FromMilliseconds(LetGoMs), LetSomeGo);
            }
            private bool refilling;

            // One row's controls, where each sits from the row's top, and how its value is set again.
            private sealed class RowParts
            {
                internal Control[] Controls;
                internal int[] Offsets;
                internal int Height;
                internal bool Used;
                internal Action<string, string> Set;
            }

            // What makes two rows the same controls: its kind, section, name, whether a mood is picked and, where the value
            // sets the slider's steps, the value's own shape.
            private string RowSignature(string name, string value, bool likes)
            {
                string head = section + "|" + name + "|" + pickedMood + "|";
                bool yesNo = string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase);
                if (!likes && yesNo) return "t|" + head;
                if (!likes && System.Text.RegularExpressions.Regex.IsMatch(value ?? "", @"^(\d+) to (\d+)$")) return "s|" + head;
                if (likes) return "l|" + head;
                double number;
                if (!double.TryParse((value ?? "").TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return null;
                bool adds = pickedMood && ((value ?? "").StartsWith("+", StringComparison.Ordinal) || (value ?? "").StartsWith("-", StringComparison.Ordinal));
                return "n|" + head + adds + "|" + (Known.ContainsKey(name) ? "" : value);
            }

            // The controls just made for a row, kept under its signature.
            private void KeepRow(string signature, int had, int rowAt, int height, Action<string, string> set)
            {
                if (signature == null) return;
                int count = Into.Controls.Count - had;
                Control[] made = new Control[count];
                int[] offsets = new int[count];
                for (int i = 0; i < count; i++) { made[i] = Into.Controls[had + i]; offsets[i] = made[i].Top - Z(rowAt); }
                madeNow += count;
                rowCache[signature] = new RowParts { Controls = made, Offsets = offsets, Height = height, Used = true, Set = set };
            }

            // The step nearest a value: its own name, else the closest number.
            private static int StepOf(string[] steps, string value)
            {
                int named = Array.IndexOf(steps, value);
                if (named >= 0) return named;
                double want;
                if (!double.TryParse((value ?? "").TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out want)) return 0;
                int best = 0;
                double gap = double.MaxValue;
                for (int i = 0; i < steps.Length; i++)
                {
                    double at;
                    if (!double.TryParse(steps[i].TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out at)) continue;
                    if (Math.Abs(at - want) < gap) { gap = Math.Abs(at - want); best = i; }
                }
                return best;
            }

            private void FillRows()
            {
                int y = 0, wide = Panel - 24;
                if (topicsShown)
                {
                    TopicsPage(wide);
                    return;
                }
                System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
                List<string> marks = new List<string>();
                Action<string> mark = delegate(string what) { marks.Add(what + " " + t.Elapsed.TotalMilliseconds.ToString("0")); };
                string text = picked.Length == 0 ? "" : FileText();
                List<KeyValuePair<string, List<KeyValuePair<string, string>>>> sections = Sections(text);
                mark("read");
                if (picked == Personalities.Dynamic)
                {
                    foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> part in sections) Section(part.Key, part.Value, false, ref y, wide);
                    List<KeyValuePair<string, string>> loose = new List<KeyValuePair<string, string>>();
                    foreach (KeyValuePair<string, string> top in Sections("## Dynamic\n" + text.Split(new[] { "\n## " }, StringSplitOptions.None)[0])[0].Value) loose.Add(top);
                    if (loose.Count > 0) Section("Dynamic", loose, false, ref y, wide);
                }
                else
                {
                    // Her scenes first, a personality's own on both sides: a long run of her talking (a poem, a story, history, one
                    // of her interests, on her other side a scene); on or off, how often, how long.
                    if (!pickedMood && picked != Personalities.Dynamic)
                        Section(Scenes, new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(SceneFrom, Number(DesktopNeon.Scenes.FromStock)), new KeyValuePair<string, string>(SceneTo, Number(DesktopNeon.Scenes.ToStock)), new KeyValuePair<string, string>(SceneMinutes, Number(SceneMinutesStock)), new KeyValuePair<string, string>(SceneOn, "yes") }, false, ref y, wide);
                    // A mood shows every setting too, 0 (or off) where it changes nothing, so every row sits in the same place.
                    // A personality's own boredom where her settings say nothing: her rolled trait.
                    string rolledFor = picked;
                    List<KeyValuePair<string, string>> reacts = Ordered(Find(sections, "How she reacts"), ReactsOrder, true, pickedMood ? (Func<string, string>)MoodNothing : delegate(string key) { return key == Personalities.BoredKey ? Number(Personalities.BoredTrait(rolledFor)) : null; });
                    mark("scenes");
                    Section("How she reacts", reacts, false, ref y, wide);
                    mark("reacts");
                    Likes(Find(sections, "What she likes"), ref y, wide);
                    mark("likes");
                    // Settings only: her character, pet names, word lists and lines stay in her file.
                    // Every personality has the same folds with the same settings in the same places; a mood only what it changes.
                    string who = picked;
                    // A mood's needs where its file says none are its stock ones, added to the personality's.
                    List<KeyValuePair<string, string>> needs = Ordered(Find(sections, Personalities.NeedsHeading), Personalities.NeedKeys, true, pickedMood ?
                        (Func<string, string>)delegate(string key) { double v = Personalities.StockNeed(who, key, 0); return (v >= 0 ? "+" : "") + Number(v); } :
                        delegate(string key) { return Number(Personalities.StockNeed(who.Length == 0 ? Personalities.Stock : who, key, Personalities.StockNeed(Personalities.Stock, key, 0))); });
                    if (Wanted(needs)) Section(Personalities.NeedsHeading, needs, false, ref y, wide);
                    List<KeyValuePair<string, string>> switches = Ordered(Find(sections, Personalities.SwitchHeading), SwitchKeys, true, delegate { return "no"; });
                    if (Wanted(switches)) Section(Personalities.SwitchHeading, switches, false, ref y, wide);
                }
                mark("rest");
                RowsSplit = string.Join(", ", marks.ToArray());
            }

            // How she reacts, the same for every personality: each setting there is, the file's value or her stock one, and
            // any others the file adds. A mood shows only what it changes.
            private static readonly string[] ReactsOrder =
            {
                "flirt", "cringe", "sulks after", "sulks at upset", "sulk alone", "dodges", "ignored dodge", "ignored either",
                "kind returns", "mean scale", "drift push", "repeat window", "like fades", "like least", "dislike grows",
                "dislike most", "willing pull", "willing slows", "pranks", "prank minutes", "gives up at", "gives up minutes", Personalities.BoredKey
            };

            private static readonly Dictionary<string, string> WordsStock = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "dodges", "yes" }, { "ignored either", "no" }, { "repeat window", "20 to 60" }, { "pranks", "no" }
            };

            // What a mood shows for a setting it doesn't change: off for an on or off one, nothing added for the rest.
            private static string MoodNothing(string key)
            {
                string words;
                if (WordsStock.TryGetValue(key, out words)) return words == "yes" || words == "no" ? "no" : "0 to 0";
                return "+0";
            }

            // What a personality can switch on while she is that way, each shown, off where the file says nothing.
            private static readonly string[] SwitchKeys = { "check-ins", "jealous", "watch my screen" };

            private static List<KeyValuePair<string, string>> Ordered(List<KeyValuePair<string, string>> lines, string[] order, bool every, Func<string, string> stock = null)
            {
                Dictionary<string, string> had = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (lines != null) foreach (KeyValuePair<string, string> one in lines) if (one.Value != null) had[one.Key] = one.Value;
                List<KeyValuePair<string, string>> made = new List<KeyValuePair<string, string>>();
                foreach (string key in order)
                {
                    // Giving up is her other side's only.
                    if (key.StartsWith("gives up", StringComparison.Ordinal) && !Brain.SenpaiLive) continue;
                    string value;
                    double[] spec;
                    if (!had.TryGetValue(key, out value) && every)
                    {
                        if (stock != null) value = stock(key);
                        if (value != null) { }
                        else if (WordsStock.TryGetValue(key, out value)) { }
                        else if (Known.TryGetValue(key, out spec)) value = Number(spec[0]);
                    }
                    if (value != null) made.Add(new KeyValuePair<string, string>(key, value));
                }
                List<string> rest = new List<string>();
                // The same setting by its other spelling counts as that one; the marker that keeps a pack to her other side is
                // never a setting.
                string spelt;
                if (had.TryGetValue("checkins", out spelt)) { had.Remove("checkins"); if (!had.ContainsKey("check-ins")) had["check-ins"] = spelt; }
                foreach (string key in new List<string>(had.Keys)) if (key.EndsWith(" only", StringComparison.OrdinalIgnoreCase) || key == Legacy.OnlyKey) had.Remove(key);
                foreach (string key in had.Keys) if (Array.FindIndex(order, k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) < 0) rest.Add(key);
                foreach (string key in rest) made.Add(new KeyValuePair<string, string>(key, had[key]));
                // Only what a slider or a switch can set, by name from A to Z.
                made.RemoveAll(one => !Settable(one.Value));
                made.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase); });
                return made;
            }

            // One layout for every row: its name from the left, its value right-aligned before the slider column, the slider
            // across that column to the right edge (a switch's OFF and ON at that edge), 28 a row, 22 high.
            private const int ValueAt = 180, SliderAt = 276;

            // About ten ticks on every slider, whatever its steps, so they all look alike.
            private static int Ticks(int steps) { return Math.Max(1, (int)Math.Round((steps - 1) / 10.0)); }

            private static bool Settable(string value)
            {
                double number;
                return value != null && (double.TryParse(value.TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                    || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase)
                    || System.Text.RegularExpressions.Regex.IsMatch(value, @"^\d+ to \d+$"));
            }

            // A section worth a fold: settings with values, never words.
            private static bool Wanted(List<KeyValuePair<string, string>> lines)
            {
                return lines.Exists(one => one.Value != null);
            }

            private static List<KeyValuePair<string, string>> Find(List<KeyValuePair<string, List<KeyValuePair<string, string>>>> sections, string heading)
            {
                foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> part in sections)
                    if (string.Equals(part.Key, heading, StringComparison.OrdinalIgnoreCase)) return new List<KeyValuePair<string, string>>(part.Value);
                return null;
            }

            private static string Number(double value) { return value.ToString("0.##", CultureInfo.InvariantCulture); }

            // An act's number where her file gives none, read as her reaction reads it: on the other side a pack's or mood's
            // score row before the act's own; a mood with neither adds nothing. The page showed the act's own 0 where the row
            // said +2.
            private string Stocked(string act)
            {
                int scored;
                // On the other side her set works it out first, then her pack's fixed rows.
                if (Brain.SenpaiLive && !pickedMood && !string.IsNullOrEmpty(picked) && OwnSet.Derived(picked, act, out scored)) return Number(scored);
                if (Brain.SenpaiLive && !string.IsNullOrEmpty(picked) && Extended.Score(picked, act, out scored)) return Number(scored);
                return pickedMood ? null : Number(Acts.LikeOf(act));
            }

            // What she likes, every act there is by its kind: hers, attached, a pack's, a mod's, the pet game's. A file's own
            // number shows where it gives one; otherwise her own, or for a mood nothing added.
            private void Likes(List<KeyValuePair<string, string>> said, ref int y, int wide)
            {
                Dictionary<string, string> named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (said != null) foreach (KeyValuePair<string, string> one in said) if (one.Value != null) named[one.Key] = one.Value;
                List<string> acts = new List<string>(Acts.Names());
                if (Brain.SenpaiLive) foreach (string one in Extended.List("acts")) if (!acts.Contains(one)) acts.Add(one);
                foreach (string one in named.Keys) if (!acts.Exists(act => string.Equals(act, one, StringComparison.OrdinalIgnoreCase))) acts.Add(one);
                Dictionary<string, List<KeyValuePair<string, string>>> kinds = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);
                List<string> order = new List<string>();
                // Her four places, each the acts of its bands on the side in use: one row sets them all.
                places.Clear();
                string[,] bands = { { "Top", Touch.Shoulders, Touch.Upper }, { "Mid", Touch.Middle, null }, { "Lower", Touch.Lower, Touch.Legs }, { "Feet", Touch.Feet, null } };
                List<KeyValuePair<string, string>> placeRows = new List<KeyValuePair<string, string>>();
                for (int place = 0; place < bands.GetLength(0); place++)
                {
                    List<string> its = new List<string>();
                    for (int band = 1; band <= 2; band++)
                    {
                        string zone = bands[place, band], act = string.IsNullOrEmpty(zone) ? null : Acts.AtZone(zone);
                        if (act != null && !its.Contains(act)) its.Add(act);
                    }
                    if (its.Count == 0) continue;
                    places[bands[place, 0]] = its.ToArray();
                    string first;
                    if (!named.TryGetValue(its[0], out first)) first = Stocked(its[0]);
                    placeRows.Add(new KeyValuePair<string, string>(bands[place, 0], first));
                    acts.RemoveAll(one => its.Contains(one));
                }
                if (placeRows.Count > 0) { kinds["Touch"] = new List<KeyValuePair<string, string>>(); order.Add("Touch"); }
                foreach (string act in acts)
                {
                    Acts.Act listed = Acts.Find(act);
                    string kind = listed == null ? (Personalities.SenpaiSet(act) ? "Grab" : "More") : Kind(listed.Kind);
                    if (!kinds.ContainsKey(kind)) { kinds[kind] = new List<KeyValuePair<string, string>>(); order.Add(kind); }
                    string value;
                    if (!named.TryGetValue(act, out value)) value = Stocked(act);
                    kinds[kind].Add(new KeyValuePair<string, string>(act, value));
                }
                Heading(Into, "WHAT SHE LIKES >", new Point(Z(0), Z(y)), Type(10f * Zoom, true), White, wide);
                y += 26;
                if (placeRows.Count > 0) kinds["Touch"].InsertRange(Math.Min(kinds["Touch"].Count, 1), placeRows);
                // Each kind's acts by name from A to Z, the same in every personality.
                foreach (string kind in order)
                {
                    kinds[kind].Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase); });
                    Section(kind, kinds[kind], true, ref y, wide);
                }
            }

            private static string Kind(string kind)
            {
                switch (kind)
                {
                    case "touch": return "Touch";
                    case "grab": return "Pick up";
                    case "words": return "Words";
                    case "gift": return "Gifts";
                    case "fed": case "treat": case "nuggies": case "food": return "Food";
                    default: return "More";
                }
            }

            // One fold: its head, then a row per setting, or its plain items as one line of words.
            // The file's section a row belongs to, as her own layer keeps it: What she likes for every act, else the fold's own.
            private string section = "";
            // A place row and the acts it sets (Top, Mid, Lower, Feet).
            private readonly Dictionary<string, string[]> places = new Dictionary<string, string[]>(StringComparer.Ordinal);

            private void Section(string title, List<KeyValuePair<string, string>> lines, bool likes, ref int y, int wide)
            {
                section = likes ? "What she likes" : title;
                if (lines == null || lines.Count == 0) return;
                string key = title;
                bool open = !folded.Contains(key);
                FoldHead head = new FoldHead { Text = title.ToUpperInvariant() + "  (" + lines.Count + ")", Font = Type(9.5f * Zoom, true), Bounds = new Rectangle(0, Z(y), Z(wide), Z(25)), Open = open };
                head.Click += delegate { if (!folded.Remove(key)) folded.Add(key); Fill(); };
                Into.Controls.Add(head);
                y += 30;
                if (!open) return;
                // Scenes alone carries a line under its fold saying what a scene is.
                if (title == Scenes)
                {
                    Caption(SceneNote, 2, y, Small, Faint, Into);
                    y += 20;
                }
                List<string> items = new List<string>();
                foreach (KeyValuePair<string, string> one in lines)
                {
                    if (one.Value == null && !likes) continue;
                    Row(one.Key, one.Value, likes, ref y, wide);
                }
                if (items.Count > 0)
                {
                    Label all = Caption(string.Join(", ", items.ToArray()), 2, y, Font, Cyan, Into);
                    all.AutoSize = false;
                    all.Size = TextRenderer.MeasureText(all.Text, all.Font, new Size(Z(wide - 4), 0), TextFormatFlags.WordBreak);
                    y += (int)Math.Ceiling(all.Height / Zoom) + 8;
                }
                y += 4;
            }

            // A setting as a row: its name, and a slider across its range, or its words where it isn't a number.
            // What each setting does, in its tip on its name, number and slider.
            private static readonly Dictionary<string, string> RowTips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "how often from (minutes)", "The shortest wait before she asks to start a scene" },
                { "how often to (minutes)", "The longest wait before she asks to start a scene" },
                { "runtime (minutes)", "How long a scene of hers runs at most" },
                { "scenes on", "Whether she starts scenes at all" },
                { "cringe", "How hard she commits to a bit, 0 to 100" },
                { "dislike grows", "How much more a disliked act hurts each time it's repeated" },
                { "dislike most", "The most a repeated disliked act can be multiplied by" },
                { "dodges", "Whether she dodges your pointer while she sulks" },
                { "drift push", "How much this pushes her toward drifting into another personality, -1 to 1" },
                { "flirt", "How often she flirts and brings up what she's into, 0 to 10" },
                { "ignored dodge", "The chance, in %, that she dodges you after being ignored" },
                { "ignored either", "When ignored, she either always dodges or never does" },
                { "kind returns", "How much a kindness warms her" },
                { "like fades", "How fast a liked act wears off when repeated" },
                { "like least", "The least a repeated liked act still counts for" },
                { "mean scale", "How much meanness upsets her" },
                { "prank minutes", "The shortest wait between her pranks; each wait is random up to 60 minutes" },
                { "pranks", "Whether she pranks you once she's upset enough" },
                { "repeat window", "How many minutes an act counts as a repeat" },
                { "sulk alone", "How many seconds she sulks before she gets over it by herself" },
                { "sulks after", "How many throws in a row before she sulks" },
                { "sulks at upset", "How upset she gets before she sulks" },
                { "willing pull", "How much being willing makes kind acts land harder" },
                { "willing slows", "How much being willing makes kindness wear off slower" },
                { "called on", "How much being called on by name moves her mood, -5 to +5" },
                { "cleanliness falls", "How fast her cleanliness ring drops, each hour" },
                { "closed falls", "How much her rings still drop while she's closed, 0 to 1" },
                { "energy rests", "How much energy she gets back each hour resting" },
                { "needs gain", "How much what you do for her fills her rings" },
                { "needs high", "Above this, a ring counts as full" },
                { "needs low", "Below this, a ring counts as low and she asks for it" },
                { "check-ins", "Check-ins switched on while she's this way" },
                { "jealous", "Jealous of other AIs switched on while she's this way" },
                { "watch my screen", "Watch my screen switched on while she's this way" },
            };

            private ToolTip rowTips;

            // A drive, passion or interest slider's tip: what it is and its number.
            private void DpiTip(Slider bar, int which, int value)
            {
                if (rowTips == null) { rowTips = WorkPaint.Tips(delegate { return Font; }); Disposed += delegate { rowTips.Dispose(); }; }
                rowTips.SetToolTip(bar, DpiNames[which] + ": " + value);
            }

            // A row and its tip on everything it put on the page.
            private void Row(string name, string value, bool likes, ref int y, int wide)
            {
                int had = Into.Controls.Count;
                RowMade(name, value, likes, ref y, wide);
                string tip;
                if (!RowTips.TryGetValue(name, out tip))
                {
                    if (likes) tip = places.ContainsKey(name) ? "How she takes being touched on her " + name.ToLowerInvariant() + ", -5 to +5" : "How much " + name + " moves her mood, -5 to +5";
                    else if (name.EndsWith(" falls", StringComparison.Ordinal)) tip = "How fast her " + name.Substring(0, name.Length - 6) + " ring drops, each hour";
                    else return;
                }
                if (pickedMood) tip += ". On a mood, a signed number adds to the personality's";
                if (rowTips == null) { rowTips = WorkPaint.Tips(delegate { return Font; }); Disposed += delegate { rowTips.Dispose(); }; }
                for (int i = had; i < Into.Controls.Count; i++) rowTips.SetToolTip(Into.Controls[i], tip);
            }

            private void RowMade(string name, string value, bool likes, ref int y, int wide)
            {
                // Hers as you changed it, where you did: shown in her rose, kept over the file.
                string[] targets;
                if (!likes || !places.TryGetValue(name, out targets)) targets = new[] { name };
                string yours = Personalities.OwnValue(picked, section, targets[0]);
                // A key a mod sets shows the mod's value, which is the one she reads.
                Func<string, string, HashSet<string>> modded = Personalities.ModKeys;
                if (yours != null && modded != null && modded(PickedPath(), section).Contains(targets[0])) yours = null;
                if (yours != null) value = yours;
                string kept = section;
                rows.Add(name);
                rowValues.Add(name + "=" + value);
                string signature = RowSignature(name, value, likes);
                RowParts reuse;
                if (signature != null && rowCache.TryGetValue(signature, out reuse) && !reuse.Used)
                {
                    reuse.Used = true;
                    for (int i = 0; i < reuse.Controls.Length; i++) { reuse.Controls[i].Top = Z(y) + reuse.Offsets[i]; reuse.Controls[i].Visible = true; }
                    reuse.Set(value, yours);
                    y += reuse.Height;
                    return;
                }
                int had = Into.Controls.Count, rowAt = y;
                // On or off: a switch, its name drawn by it, as every on or off setting has.
                if (!likes && (string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase)))
                {
                    Toggle flip = new Toggle { Text = Shown(name), Font = Font, Checked = string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase), Bounds = new Rectangle(Z(2), Z(y), Z(wide - 2), Z(22)) };
                    flip.CheckedChanged += delegate { if (refilling) return; foreach (string key in targets) owner.neonApp.SetYourOwn(picked, kept, key, flip.Checked ? "yes" : "no"); };
                    Into.Controls.Add(flip);
                    KeepRow(signature, had, rowAt, 28, delegate(string again, string mine) { flip.Checked = string.Equals(again, "yes", StringComparison.OrdinalIgnoreCase); });
                    y += 28;
                    return;
                }
                // A span, "20 to 60": a slider for each end, kept as one.
                System.Text.RegularExpressions.Match span = System.Text.RegularExpressions.Regex.Match(value ?? "", @"^(\d+) to (\d+)$");
                if (!likes && span.Success)
                {
                    string[] ends = { span.Groups[1].Value, span.Groups[2].Value };
                    Label[] endsShown = new Label[2];
                    Slider[] endsBar = new Slider[2];
                    string[][] endsMarks = new string[2][];
                    int endsLeast = pickedMood ? 0 : 5;
                    for (int end = 0; end < 2; end++)
                    {
                        int which = end;
                        int least = pickedMood ? 0 : 5;
                        string[] marks = new string[36];
                        for (int i = 0; i < marks.Length; i++) marks[i] = Number(least + 5 * i);
                        int at0 = Math.Max(0, Math.Min(marks.Length - 1, (int.Parse(ends[end], CultureInfo.InvariantCulture) - least) / 5));
                        Caption(Shown(name) + (end == 0 ? " from" : " to"), 2, y + 3, Font, Rose, Into);
                        Label endShown = new Note { Text = marks[at0], Font = Font, ForeColor = yours != null ? Rose : Cyan, BackColor = Ground, AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(Z(ValueAt), Z(y), Z(SliderAt - ValueAt - 10), Z(22)) };
                        endShown.UseMnemonic = false;
                        Into.Controls.Add(endShown);
                        Slider endBar = new Slider(marks) { Font = Font, Bounds = new Rectangle(Z(SliderAt), Z(y), Z(wide - SliderAt), Z(22)), Value = at0, Shown = "", TickEvery = Ticks(marks.Length) };
                        endsShown[end] = endShown;
                        endsBar[end] = endBar;
                        endsMarks[end] = marks;
                        endBar.Changed += delegate
                        {
                            if (refilling) return;
                            ends[which] = marks[endBar.Value];
                            endShown.Text = ends[which];
                            endShown.ForeColor = Rose;
                            endBar.Shown = "";
                            int low = int.Parse(ends[0], CultureInfo.InvariantCulture), high = int.Parse(ends[1], CultureInfo.InvariantCulture);
                            foreach (string key in targets) owner.neonApp.SetYourOwn(picked, kept, key, Math.Min(low, high) + " to " + Math.Max(low, high));
                        };
                        endBar.AccessibleName = Shown(name) + (end == 0 ? " from" : " to");
                        Into.Controls.Add(endBar);
                        y += 28;
                    }
                    KeepRow(signature, had, rowAt, 56, delegate(string again, string mine)
                    {
                        System.Text.RegularExpressions.Match both = System.Text.RegularExpressions.Regex.Match(again ?? "", @"^(\d+) to (\d+)$");
                        if (!both.Success) return;
                        for (int end = 0; end < 2; end++)
                        {
                            ends[end] = both.Groups[end + 1].Value;
                            int at0 = Math.Max(0, Math.Min(endsMarks[end].Length - 1, (int.Parse(ends[end], CultureInfo.InvariantCulture) - endsLeast) / 5));
                            endsBar[end].Value = at0;
                            endsBar[end].Shown = "";
                            endsShown[end].Text = endsMarks[end][at0];
                            endsShown[end].ForeColor = mine != null ? Rose : Cyan;
                        }
                    });
                    return;
                }
                Caption(Shown(name), 2, y + 3, Font, Rose, Into);
                int from = ValueAt;
                string[] steps;
                int at;
                // A yes or no setting, whatever its name: read from its value, so a new one shows as one too.
                bool yes = string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase);
                double number;
                bool numeric = double.TryParse((value ?? "").TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
                if (likes)
                {
                    steps = new string[11];
                    for (int i = 0; i < 11; i++) steps[i] = (i > 5 ? "+" : "") + (i - 5);
                    at = numeric ? Math.Max(0, Math.Min(10, (int)Math.Round(number) + 5)) : 5;
                }
                else if (yes)
                {
                    steps = new[] { "no", "yes" };
                    at = string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                else if (numeric)
                {
                    double[] spec;
                    if (!Known.TryGetValue(name, out spec)) spec = new double[] { number, Math.Min(0, number), Math.Max(10, Math.Abs(number) * 2), Math.Abs(number) < 2 && number != Math.Round(number) ? 0.05 : 1 };
                    // A mood's signed number adds to the personality's; a plain one replaces it, so only a signed one runs below nought.
                    bool adds = pickedMood && (value.StartsWith("+", StringComparison.Ordinal) || value.StartsWith("-", StringComparison.Ordinal));
                    double low = adds ? -spec[2] : spec[1], high = spec[2], step = spec[3];
                    int count = (int)Math.Round((high - low) / step) + 1;
                    steps = new string[count];
                    for (int i = 0; i < count; i++) steps[i] = (adds && low + i * step > 0 ? "+" : "") + Number(low + i * step);
                    at = Math.Max(0, Math.Min(count - 1, (int)Math.Round((number - low) / step)));
                }
                else
                {
                    // Words with nothing to set: not a row here.
                    rows.Remove(name);
                    return;
                }
                // Its number in a column of its own beside the slider, so the thumb never covers it, the same in every row.
                const int column = SliderAt - ValueAt;
                Func<string, string> said = delegate(string step) { double m; return (name == SceneFrom || name == SceneTo) && double.TryParse(step, NumberStyles.Float, CultureInfo.InvariantCulture, out m) ? DesktopNeon.Scenes.Time(m) : step; };
                Label shown = new Note { Text = said(steps[at]), Font = Font, ForeColor = Cyan, BackColor = Ground,
                    AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(Z(from), Z(y), Z(column - 10), Z(22)) };
                shown.UseMnemonic = false;
                Into.Controls.Add(shown);
                Slider bar = new Slider(steps) { Font = Font, Bounds = new Rectangle(Z(from + column), Z(y), Z(wide - from - column), Z(22)), TickEvery = Ticks(steps.Length) };
                bar.Value = at;
                bar.Shown = "";
                if (yours != null) shown.ForeColor = Rose;
                bar.Changed += delegate
                {
                    if (refilling) return;
                    shown.Text = said(steps[bar.Value]);
                    bar.Shown = "";
                    shown.ForeColor = Rose;
                    foreach (string key in targets) owner.neonApp.SetYourOwn(picked, kept, key, steps[bar.Value]);
                };
                bar.AccessibleName = Shown(name);
                Into.Controls.Add(bar);
                KeepRow(signature, had, rowAt, 28, delegate(string again, string mine)
                {
                    int step = likes && !string.Equals(again, "yes", StringComparison.OrdinalIgnoreCase) && !string.Equals(again, "no", StringComparison.OrdinalIgnoreCase) ? StepOf(steps, again ?? "0") : StepOf(steps, again);
                    bar.Value = step;
                    bar.Shown = "";
                    shown.Text = said(steps[step]);
                    shown.ForeColor = mine != null ? Rose : Cyan;
                });
                y += 28;
            }

            // A line of the one picked, from what it says when petted, in her voice as it is now.
            private void HearPicked()
            {
                List<KeyValuePair<string, string>> pet = picked.Length == 0 || picked == Personalities.Dynamic ? null : Find(Sections(FileText()), "When you pet her");
                string line = pet != null && pet.Count > 0 ? pet[new Random().Next(pet.Count)].Key : null;
                if (line == null) owner.neonApp.HearVoiceStyle(); else owner.neonApp.HearLine(line);
            }

            private static string Shown(string name) { return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1); }

            // The settings rows' names, one a line, and each with its value as shown.
            internal string Rows { get { return string.Join("\n", rows.ToArray()); } }

            // For the checks: the topics page's folds, each with "+ add" when it has an add row.
            private readonly List<string> topicFolds = new List<string>();
            internal string TopicFolds { get { return string.Join(" | ", topicFolds.ToArray()); } }
            private readonly List<string> rowValues = new List<string>();
            internal string RowValues { get { return string.Join("\n", rowValues.ToArray()); } }

            // The file of the row picked, as her reads find it.
            private string PickedPath()
            {
                if (picked == Personalities.Dynamic) return Dynamics.Kept;
                return pickedMood ? Dynamics.PathOf(picked) : Personalities.PathOf(picked);
            }

            private static IEnumerable<Control> Each(Control.ControlCollection controls) { foreach (Control one in controls) yield return one; }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                KeysByClose(this, Zoom);
                int down = (int)(48 * ScaleOf(this));
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Clip(this, ScaleOf(this));
                Invalidate(true);
            }

            // Her backdrop and edging, and a frame round each of the two boxes in her edge colour.
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.None;
                using (Pen edge = new Pen(Neon.Edge))
                    foreach (ScrollPanel box in new[] { whoBox, setBox })
                        graphics.DrawRectangle(edge, box.Left - Z(4), box.Top - Z(4), box.Width + Z(16), box.Height + Z(8));
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            private DragPace dragPace;
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                if (message.Msg == 0x00A3) { message.Result = IntPtr.Zero; return; }
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }
    }
}
