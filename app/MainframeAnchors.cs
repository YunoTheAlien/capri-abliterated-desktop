using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Custom colours' Anchors part: a strip of the model she wears with its wearable dots; a dot placed once follows her,
    // keyed only where it drifts, tweened between. The fit is the user's own (Wear.FitFile) until saved into the pack.
    internal sealed partial class Mainframe
    {
        private AnchorSheet anchorSheet;

        internal void OpenAnchors()
        {
            if (anchorSheet != null && !anchorSheet.IsDisposed && anchorSheet.Zoom != zoom) anchorSheet.Close();
            if (anchorSheet == null || anchorSheet.IsDisposed) anchorSheet = new AnchorSheet(this, SheetZoom(AnchorSheet.Wide, AnchorSheet.Tall));
            else anchorSheet.Fill();
            if (!anchorSheet.Visible) anchorSheet.Show(this);
            anchorSheet.Activate();
        }

        internal void CloseAnchors() { if (anchorSheet != null && !anchorSheet.IsDisposed) anchorSheet.Close(); }

#if CHECKS
        internal AnchorSheetForTest AnchorsForTest { get { return anchorSheet == null || anchorSheet.IsDisposed ? null : new AnchorSheetForTest(anchorSheet); } }

        internal sealed class AnchorSheetForTest
        {
            private readonly AnchorSheet sheet;
            internal AnchorSheetForTest(object one) { sheet = (AnchorSheet)one; }
            internal string Snapshot { get { return sheet.Snapshot; } }
            internal void Pick(string dot) { sheet.PickDot(dot); }
            internal void Go(int frame) { sheet.GoTo(frame); }
            internal void Place(float x, float y) { sheet.PlaceDot(x, y); }
            internal void Press(string key) { sheet.Press(key); }
            internal float[] At(int frame) { return sheet.AtFor(frame); }
            internal int[] Keys { get { return sheet.KeysNow; } }
            internal void Picture(string path) { sheet.Picture(path); }
            internal void PictureStrips(string path, string group) { sheet.PictureStrips(path, group); }
            internal string StripsShown { get { return sheet.StripsShown(); } }
            internal void Strip(string strip) { sheet.PickStrip(strip); }
            internal void Fold(string name) { sheet.OpenFold(name); }
            internal void SizeTo(float size) { sheet.SizeTo(size); }
            internal float Reach(int frame) { return sheet.ReachNow(frame); }
        }
#endif

        private sealed class AnchorSheet : ModSheet
        {
            internal const int Wide = 720, Tall = 580, ListWide = LeftColumn.Wide, ListTall = 408, Right = LeftColumn.Side;
            internal const string DotsZone = "Wearable dots", TouchZone = "Touch zones", SitZone = "Sit and lie", BubbleZone = "Bubble and heart";
            // The dots a wearable hangs from, and each one's colour on the frame.
            internal static readonly string[] Dots = { "head", "neck", "chest", "hips", "tail", "left hand", "right hand", "left foot", "right foot" };
            private static readonly Color[] DotColours =
            {
                Color.FromArgb(255, 212, 60), Color.FromArgb(255, 150, 50), Color.FromArgb(240, 80, 90), Color.FromArgb(180, 140, 255), Color.FromArgb(94, 240, 246),
                Color.FromArgb(70, 220, 120), Color.FromArgb(255, 130, 210), Color.FromArgb(245, 245, 245), Color.FromArgb(60, 120, 255)
            };
            // The bubble's and heart's colours, in Wear.Spots' order.
            private static readonly Color[] SpotColours = { Color.FromArgb(94, 240, 246), Color.FromArgb(255, 84, 104) };
            // The seat's and lie's colours, in Wear.Rests' order.
            private static readonly Color[] RestColours = { Color.FromArgb(94, 240, 246), Color.FromArgb(255, 190, 60) };
            // The touch zones' colours, in Wear.Zones' order.
            private static readonly Color[] ZoneColours =
            {
                Color.FromArgb(255, 212, 60), Color.FromArgb(255, 150, 50), Color.FromArgb(240, 80, 90), Color.FromArgb(180, 140, 255),
                Color.FromArgb(94, 240, 246), Color.FromArgb(70, 220, 120), Color.FromArgb(255, 130, 210), Color.FromArgb(245, 245, 245)
            };
            private static readonly string[] Strips = Wear.MainStrips;
            // The groups under More: her standing, perched and lying animations past the main ones, and the pack's moves.
            private static readonly string[] MoreGroups = { "Standing", "Perched", "Lying", "Moves" };

            private readonly Key stripKey, playKey, frontKey, behindKey, prevKey, nextKey, keyKey, unkeyKey, resetDot, resetPack, savePack;
            private readonly Entry turnBox = new Entry(), sizeBox = new Entry();
            private readonly Label heading, countLabel, notice, turnLabel, sizeLabel;
            private readonly FramePicture picture;
            private readonly KeyStrip keyStrip;
            private readonly ScrollPanel list;
            private readonly SlimBar listBar = new SlimBar();
            private readonly ContextMenuStrip stripMenu;
            private readonly HashSet<string> open = new HashSet<string>(StringComparer.Ordinal) { DotsZone };
            private readonly Clock.Ticker player = new Clock.Ticker("anchors play");
            private string model, strip = "idle", dot = "tail";
            private int frame, frames = 1;
            private Bitmap stripArt;
            private WearAnchors fit, pack;
            // Each zone's place under the user's keys, frame by frame, worked out once until the fit or strip changes.
            private readonly Dictionary<string, float[][]> zoneUnder = new Dictionary<string, float[][]>(StringComparer.Ordinal);

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                LeftColumn.Frame(e.Graphics, list, Zoom);
            }

            internal AnchorSheet(Mainframe owner, float zoom) : base(owner, zoom, "Custom colours", "CUSTOM COLOURS >", Wide, Tall)
            {
                Tucks(delegate { player.Stop(); });
                Parts(new[] { "Colours", "Wearables", "Anchors" }, 2, delegate(int part) { player.Stop(); Frame.ShowColourPart(part, this); }, null, null);
                stripKey = Make("", LeftColumn.FrameLeft, 78, LeftColumn.FrameRight - 36 - 6 - LeftColumn.FrameLeft, 26, delegate { ShowStrips(); });
                stripKey.Chevron = true;
                stripKey.AccessibleName = "Strip: which of her animations";
                playKey = Make("▶", LeftColumn.FrameRight - 36, 78, 36, 26, delegate { Play(); });
                playKey.AccessibleName = "Play the strip with its dots";
                stripMenu = owner.Dropdown();
                stripMenu.AccessibleName = "Anchors strips";
                list = new ScrollPanel { BackColor = Ground };
                LeftColumn.Place(list, listBar, 116, ListTall, Zoom);
                list.Scrolled += delegate { listBar.Invalidate(); };
                Controls.Add(list);
                listBar.Watch(list);
                Controls.Add(listBar);
                heading = Words("", Right, 114, 360, 20, Type(10f * Zoom, true), Rose);
                picture = new FramePicture(this) { Bounds = Box(Right, 140, 220, 280), AccessibleName = "The frame with its dots" };
                Controls.Add(picture);
                frontKey = Make("Front", Right + 232, 140, 64, 26, delegate { SetBehind(false); });
                behindKey = Make("Behind", Right + 300, 140, 64, 26, delegate { SetBehind(true); });
                frontKey.AccessibleName = "In front of her on this frame";
                behindKey.AccessibleName = "Behind her on this frame";
                turnLabel = Words("Turn", Right + 232, 176, 120, 16, Small(), Faint);
                turnBox.Bounds = Box(Right + 232, 194, 132, 26);
                turnBox.Box.Font = Type(9.5f * Zoom);
                turnBox.Box.AccessibleName = "Turn, in degrees";
                turnBox.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; SetTurnSize(); } };
                turnBox.Box.Leave += delegate { SetTurnSize(); };
                Controls.Add(turnBox);
                sizeLabel = Words("Size", Right + 232, 228, 120, 16, Small(), Faint);
                sizeBox.Bounds = Box(Right + 232, 246, 132, 26);
                sizeBox.Box.Font = Type(9.5f * Zoom);
                sizeBox.Box.AccessibleName = "Size, 1 is as made";
                sizeBox.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; SetTurnSize(); } };
                sizeBox.Box.Leave += delegate { SetTurnSize(); };
                Controls.Add(sizeBox);
                keyStrip = new KeyStrip(this) { Bounds = Box(Right, 428, 364, 16), AccessibleName = "The strip's frames, its keys marked" };
                Controls.Add(keyStrip);
                prevKey = Make("Prev", Right, 454, 60, 26, delegate { GoTo(frame - 1); });
                countLabel = Words("", Right + 64, 458, 58, 18, Type(9.5f * Zoom), White);
                countLabel.TextAlign = ContentAlignment.MiddleCenter;
                nextKey = Make("Next", Right + 124, 454, 60, 26, delegate { GoTo(frame + 1); });
                keyKey = Make("Key", Right + 190, 454, 84, 26, delegate { KeyHere(); });
                unkeyKey = Make("Unkey", Right + 280, 454, 84, 26, delegate { Unkey(); });
                keyKey.AccessibleName = "Key this frame where the dot is";
                unkeyKey.AccessibleName = "Take this frame's key away";
                resetDot = Make("Reset dot", Right, 494, 114, 26, delegate { ResetDot(); });
                resetPack = Make("Reset to pack", Right + 122, 494, 120, 26, delegate { ResetPack(); });
                savePack = Make("Save into pack", Right + 248, 494, 116, 26, delegate { SaveIntoPack(); });
                resetDot.AccessibleName = "This dot as the pack has it, on this strip";
                resetPack.AccessibleName = "Every dot as the pack has it";
                savePack.AccessibleName = "Write this fit into the model pack";
                notice = Words("", Right, 528, 364, 36, Small(), Cyan);
                player.Interval = 100;
                player.Tick += delegate { if (frames > 1) GoTo((frame + 1) % frames); };
                Disposed += delegate { player.Stop(); player.Dispose(); stripMenu.Dispose(); if (stripArt != null) stripArt.Dispose(); };
                Fill();
                ResumeLayout(false);
            }

            private Mods Mods { get { return Frame.neonApp.ModList; } }

            private string Body { get { return Mods == null || string.Equals(model, Mods.OwnModel, StringComparison.OrdinalIgnoreCase) ? null : Mods.SkinHome(model); } }

            // ---------- the model's strip, its anchors and the user's fit ----------

            internal void Fill()
            {
                if (Mods == null) return;
                model = Mods.ModelNow();
                pack = Wear.PackAnchorsIn(Body);
                fit = Wear.Copy(Wear.FitAnchors(Body));
                LoadStrip();
                FillList();
                Show();
            }

            private void LoadStrip()
            {
                if (stripArt != null) stripArt.Dispose();
                zoneUnder.Clear();
                stripArt = Frame.neonApp.StripArt(Body, strip, out frames);
                frames = Math.Max(1, frames);
                if (frame >= frames) frame = 0;
                stripKey.Text = strip;
            }

            private void ShowStrips()
            {
                foreach (ToolStripItem old in new List<ToolStripItem>(ItemsOf(stripMenu))) { stripMenu.Items.Remove(old); Gone(old); }
                foreach (string one in Strips)
                {
                    string name = one;
                    stripMenu.Items.Add(Choice(name, name == strip, delegate { PickStrip(name); }));
                }
                List<string>[] groups = MoreStrips();
                bool inMore = Array.Exists(groups, one => one.Contains(strip));
                ToolStripMenuItem more = Choice("More", inMore, null);
                more.DropDown = Frame.Dropdown();
                for (int g = 0; g < groups.Length; g++)
                {
                    if (groups[g].Count == 0) continue;
                    ToolStripMenuItem group = Choice(MoreGroups[g], groups[g].Contains(strip), null);
                    group.DropDown = Frame.Dropdown();
                    foreach (string one in groups[g])
                    {
                        string name = one;
                        group.DropDownItems.Add(Choice(name, name == strip, delegate { PickStrip(name); }));
                    }
                    more.DropDownItems.Add(group);
                }
                stripMenu.Items.Add(new ToolStripSeparator());
                stripMenu.Items.Add(more);
                stripMenu.Show(stripKey, new Point(0, stripKey.Height));
            }

            // Her animations past the main ones in MoreGroups' order: standing, perched, lying, then the pack's moves. Her
            // mouth strips are drawn over the others, so they have no place of their own.
            private static List<string>[] MoreStrips()
            {
                List<string>[] groups = { new List<string>(), new List<string>(), new List<string>(), Mods.MoveTitles() };
                foreach (DesktopNeon.Clip one in DesktopNeon.Clip.Every())
                {
                    string title = one.Title;
                    if (Array.IndexOf(Strips, title) >= 0 || title.EndsWith("mouth", StringComparison.Ordinal)) continue;
                    List<string> into = groups[title.StartsWith("perch_", StringComparison.Ordinal) ? 1 : title.StartsWith("laydown_", StringComparison.Ordinal) ? 2 : 0];
                    if (!into.Contains(title)) into.Add(title);
                }
                for (int g = 0; g < 3; g++) groups[g].Sort(StringComparer.Ordinal);
                return groups;
            }

            // An item taken off a menu, with any menu hanging from it.
            private static void Gone(ToolStripItem item)
            {
                ToolStripMenuItem parent = item as ToolStripMenuItem;
                if (parent != null && parent.HasDropDown)
                {
                    foreach (ToolStripItem child in new List<ToolStripItem>(ItemsOf(parent.DropDown))) Gone(child);
                    parent.DropDown.Dispose();
                }
                item.Dispose();
            }

            internal void PickStrip(string name)
            {
                strip = name;
                frame = 0;
                LoadStrip();
                FillList();
                Show();
            }

            private static List<ToolStripItem> ItemsOf(ToolStrip strip)
            {
                List<ToolStripItem> all = new List<ToolStripItem>();
                foreach (ToolStripItem one in strip.Items) all.Add(one);
                return all;
            }

            private WearPoint PackPoint(string name) { return Wear.PointIn(pack, strip, name); }

            private WearPoint FitPoint(string name) { return Wear.PointIn(fit, strip, name); }

            // A dot's place on a frame: the user's keys over the pack's own movement, tweened as offsets so it follows her.
            internal float[] AtFor(int at) { return AtFor(dot, at); }

            private float[] AtFor(string name, int at)
            {
                WearPoint own = FitPoint(name), made = PackPoint(name);
                float[][] under = made == null ? null : made.At;
                if (under == null && Wear.IsZone(name) && !zoneUnder.TryGetValue(name, out under)) zoneUnder[name] = under = ZoneUnder(name);
                return Wear.Fitted(under, own == null ? null : own.At, own == null ? null : own.Keys, frames, at, Home(name));
            }

            private float CellTall { get { return stripArt == null ? 100 : stripArt.Height; } }

            private float CellWide { get { return stripArt == null ? 100 : stripArt.Width / Math.Max(1, frames); } }

            // Where a dot sits when nothing has placed it yet: down her middle, head to feet.
            private float[] Home(string name) { return Wear.DotHome(name, CellWide, CellTall); }

            // A zone the pack has no place for, carried frame by frame by her wearable dots as they are fitted.
            private float[][] ZoneUnder(string name)
            {
                string zone = name.Substring(Wear.ZoneLead.Length);
                float[][] made = new float[frames][];
                for (int i = 0; i < frames; i++)
                {
                    int one = i;
                    made[i] = Wear.ZoneFrom(zone, delegate(string dotName) { return AtFor(dotName, one); }, CellTall);
                }
                return made;
            }

            // A zone's reach on a frame, in the cell's pixels: its own reach there times its size.
            private float ReachFor(string name, int at)
            {
                return Wear.ZoneReach(name.Substring(Wear.ZoneLead.Length), delegate(string dotName) { return AtFor(dotName, at); }, CellTall) * AtFor(name, at)[3];
            }

            internal int[] KeysNow { get { WearPoint own = FitPoint(dot); return own == null || own.Keys == null ? new int[0] : (int[])own.Keys.Clone(); } }

            private bool BehindOn(string name, int at)
            {
                WearPoint own = FitPoint(name) ?? PackPoint(name);
                return own != null && own.Behind != null && Array.IndexOf(own.Behind, at) >= 0;
            }

            // ---------- editing: a key where it drifts, the rest tweened ----------

            internal void PlaceDot(float x, float y)
            {
                float[] now = AtFor(frame);
                SetKey(new[] { x, y, now[2], now[3] });
            }

            private void KeyHere() { SetKey(AtFor(frame)); }

            private void SetKey(float[] value)
            {
                WearPoint own = Wear.EnsurePoint(ref fit, strip, dot);
                Wear.Keyed(own, frame, value, frames);
                SaveFit();
            }

            private void Unkey()
            {
                WearPoint own = FitPoint(dot);
                if (own == null || own.Keys == null || Array.IndexOf(own.Keys, frame) < 0) { notice.Text = "No key on this frame."; return; }
                Wear.Unkeyed(own, frame, frames);
                SaveFit();
            }

            private void SetTurnSize()
            {
                float turn, size;
                float[] now = AtFor(frame);
                if (!float.TryParse(turnBox.Box.Text.TrimEnd('°', ' '), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out turn)) turn = now[2];
                if (!float.TryParse(sizeBox.Box.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out size) || size <= 0 || size > 10) size = now[3];
                if (Math.Abs(turn - now[2]) < 0.01f && Math.Abs(size - now[3]) < 0.001f) return;
                SetKey(new[] { now[0], now[1], turn, size });
            }

            private void SetBehind(bool behind)
            {
                WearPoint own = Wear.EnsurePoint(ref fit, strip, dot);
                if (own.Behind == null) { WearPoint made = PackPoint(dot); own.Behind = made == null || made.Behind == null ? new int[0] : (int[])made.Behind.Clone(); }
                List<int> all = new List<int>(own.Behind);
                all.Remove(frame);
                if (behind) all.Add(frame);
                all.Sort();
                own.Behind = all.ToArray();
                SaveFit();
            }

            private void ResetDot()
            {
                Wear.DropPoint(fit, strip, dot);
                SaveFit();
            }

            private void ResetPack()
            {
                fit = null;
                SaveFit();
            }

            private void SaveIntoPack()
            {
                if (Body == null) { notice.Text = "Her own art has no pack to save into."; return; }
                Bake();
                string error = Wear.SaveIntoPack(Body, fit);
                if (error != null) { notice.Text = error; return; }
                fit = null;
                Wear.WriteFit(Body, null);
                pack = Wear.PackAnchorsIn(Body);
                zoneUnder.Clear();
                Frame.neonApp.ModList.Refit();
                notice.Text = "Saved into " + model + ".";
                FillList();
                Show();
            }

            // Each fitted point of this strip written out frame by frame, as she wears it; one with no keys and no behind
            // frames of its own is dropped, so the pack's shows.
            private void Bake()
            {
                List<string> all = new List<string>(Dots);
                foreach (string zone in Wear.Zones) all.Add(Wear.ZoneLead + zone);
                all.AddRange(Wear.Spots);
                all.AddRange(Wear.Rests);
                foreach (string name in all)
                {
                    WearPoint own = FitPoint(name);
                    if (own == null) continue;
                    bool keyed = own.Keys != null && own.Keys.Length > 0;
                    if (!keyed && own.Behind == null) { Wear.DropPoint(fit, strip, name); continue; }
                    float[][] baked = new float[frames][];
                    for (int i = 0; i < frames; i++) baked[i] = AtFor(name, i);
                    float[][] keptKeys = own.At;
                    own.At = baked;
                    if (keyed) foreach (int key in own.Keys) if (keptKeys != null && key < keptKeys.Length && keptKeys[key] != null) own.At[key] = keptKeys[key];
                }
            }

            private void SaveFit()
            {
                zoneUnder.Clear();
                Bake();
                zoneUnder.Clear();
                string error = Wear.WriteFit(Body, fit);
                notice.Text = error ?? "";
                if (Frame.neonApp.ModList != null) Frame.neonApp.ModList.Refit();
                FillList();
                Show();
            }

            // ---------- the list, the frame and its controls ----------

            private void FillList()
            {
                list.SuspendLayout();
                foreach (Control old in new List<Control>(ControlsOf(list)))
                {
                    Font own = old.Font;
                    list.Controls.Remove(old);
                    old.Dispose();
                    if (!ReferenceEquals(own, list.Font)) own.Dispose();
                }
                list.AutoScrollPosition = Point.Empty;
                int y = 0;
                foreach (string zone in new[] { DotsZone, TouchZone, SitZone, BubbleZone })
                {
                    string name = zone;
                    bool shown = open.Contains(name);
                    FoldHead head = new FoldHead { Text = name.ToUpperInvariant(), Font = Type(10f * Zoom, true), Bounds = new Rectangle(0, Z(y), Z(ListWide), Z(27)), Open = shown };
                    head.AccessibleName = name + (shown ? ", open" : ", folded");
                    head.Click += delegate { if (!open.Remove(name)) Unfold(name); else FillList(); };
                    list.Controls.Add(head);
                    y += 31;
                    if (!shown) continue;
                    bool zones = name == TouchZone, spots = name == BubbleZone, rests = name == SitZone;
                    string[] names = zones ? Wear.Zones : spots ? Wear.Spots : rests ? Wear.Rests : Dots;
                    for (int i = 0; i < names.Length; i++)
                    {
                        string one = zones ? Wear.ZoneLead + names[i] : names[i];
                        WearPoint own = FitPoint(one);
                        string state = own != null && own.Keys != null && own.Keys.Length > 0 ? own.Keys.Length + (own.Keys.Length == 1 ? " key" : " keys") : "tween";
                        DotRow row = new DotRow(names[i], zones ? ZoneColours[i] : spots ? SpotColours[i] : rests ? RestColours[i] : DotColours[i], state) { Font = Type(9.5f * Zoom), Bounds = new Rectangle(Z(6), Z(y), Z(ListWide - 6), Z(26)), Chosen = one == dot };
                        row.Click += delegate { PickDot(one); };
                        list.Controls.Add(row);
                        y += 28;
                    }
                    y += 6;
                }
                list.ResumeLayout();
                listBar.Invalidate();
                Invalidate();
            }

            // One fold open at a time; opening one picks its first row unless what is picked is in it.
            private void Unfold(string name)
            {
                open.Clear();
                open.Add(name);
                bool zone = Wear.IsZone(dot), spot = Wear.IsSpot(dot), rest = Wear.IsRest(dot);
                if (name == TouchZone && !zone) dot = Wear.ZoneLead + Wear.Zones[0];
                else if (name == BubbleZone && !spot) dot = Wear.Spots[0];
                else if (name == SitZone && !rest) dot = Wear.Rests[0];
                else if (name == DotsZone && (zone || spot || rest)) dot = Dots[0];
                FillList();
                Show();
            }

            internal void PickDot(string name)
            {
                dot = name;
                FillList();
                Show();
            }

            internal void GoTo(int at)
            {
                frame = ((at % frames) + frames) % frames;
                Show();
            }

            private void Play()
            {
                if (player.Enabled) { player.Stop(); playKey.Text = "▶"; }
                else { player.Start(); playKey.Text = "■"; }
            }

            private void Show()
            {
                bool zone = Wear.IsZone(dot) || Wear.IsSpot(dot) || Wear.IsRest(dot);
                heading.Text = Title(Wear.IsZone(dot) ? dot.Substring(Wear.ZoneLead.Length) : dot) + " (" + strip + ", frame " + (frame + 1) + ")";
                // A zone, the bubble and the heart have no side or turn: a size takes the top of the column. The bubble, seat
                // and lie have none.
                frontKey.Visible = behindKey.Visible = turnLabel.Visible = turnBox.Visible = !zone;
                sizeLabel.Visible = sizeBox.Visible = dot != Wear.BubblePoint && !Wear.IsRest(dot);
                sizeLabel.Bounds = Box(Right + 232, zone ? 140 : 228, 120, 16);
                sizeBox.Bounds = Box(Right + 232, zone ? 158 : 246, 132, 26);
                countLabel.Text = (frame + 1) + " / " + frames;
                float[] now = AtFor(frame);
                if (!turnBox.Box.Focused) turnBox.Box.Text = Math.Round(now[2]).ToString(System.Globalization.CultureInfo.InvariantCulture) + "°";
                if (!sizeBox.Box.Focused) sizeBox.Box.Text = now[3].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                bool behind = BehindOn(dot, frame);
                frontKey.Accent = behind ? Rose : Cyan;
                behindKey.Accent = behind ? Cyan : Rose;
                bool keyed = Array.IndexOf(KeysNow, frame) >= 0;
                unkeyKey.Enabled = keyed;
                savePack.Enabled = Body != null;
                picture.Invalidate();
                keyStrip.Invalidate();
            }

            private static string Title(string name) { return char.ToUpperInvariant(name[0]) + name.Substring(1); }

            private static List<Control> ControlsOf(Control parent)
            {
                List<Control> all = new List<Control>();
                foreach (Control one in parent.Controls) all.Add(one);
                return all;
            }

            // The frame's cell and the dots on it, the chosen one ringed; a click places the chosen dot there, as a key.
            private void PaintFrame(Graphics graphics, Rectangle area, float s)
            {
                using (Brush back = new SolidBrush(Ground)) graphics.FillRectangle(back, area);
                float line = Math.Max(1f, s);
                using (Pen rim = new Pen(Edge, line)) graphics.DrawRectangle(rim, line / 2, line / 2, area.Width - line, area.Height - line);
                RectangleF cell = CellArea(area);
                if (stripArt != null)
                {
                    int wide = stripArt.Width / frames;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(stripArt, cell, new RectangleF(wide * frame, 0, wide, stripArt.Height), GraphicsUnit.Pixel);
                }
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = CellScale(area);
                if (Wear.IsZone(dot))
                {
                    // The zones as circles of their reach, the chosen one filled deeper and edged brighter.
                    for (int i = 0; i < Wear.Zones.Length; i++)
                    {
                        string name = Wear.ZoneLead + Wear.Zones[i];
                        float[] at = AtFor(name, frame);
                        float x = cell.Left + at[0] * scale, y = cell.Top + at[1] * scale, r = ReachFor(name, frame) * scale;
                        bool chosen = name == dot;
                        using (Brush fill = new SolidBrush(Color.FromArgb(chosen ? 70 : 35, ZoneColours[i]))) graphics.FillEllipse(fill, x - r, y - r, r * 2, r * 2);
                        using (Pen rim = new Pen(Color.FromArgb(chosen ? 230 : 140, ZoneColours[i]), (chosen ? 2f : 1f) * s)) graphics.DrawEllipse(rim, x - r, y - r, r * 2, r * 2);
                    }
                    return;
                }
                if (Wear.IsSpot(dot))
                {
                    PaintSpots(graphics, cell, scale, s);
                    return;
                }
                if (Wear.IsRest(dot))
                {
                    PaintRest(graphics, area, cell, scale, s);
                    return;
                }
                for (int i = 0; i < Dots.Length; i++)
                {
                    float[] at = AtFor(Dots[i], frame);
                    float x = cell.Left + at[0] * scale, y = cell.Top + at[1] * scale, r = 4.5f * s;
                    bool chosen = Dots[i] == dot, behind = BehindOn(Dots[i], frame);
                    using (Brush fill = new SolidBrush(behind ? Color.FromArgb(120, DotColours[i]) : DotColours[i])) graphics.FillEllipse(fill, x - r, y - r, r * 2, r * 2);
                    if (chosen) using (Pen ring = new Pen(White, 1.5f * s)) graphics.DrawEllipse(ring, x - r * 2, y - r * 2, r * 4, r * 4);
                }
            }

            // The seat or lie picked, on a dashed line across the frame where the window's top edge meets it.
            private void PaintRest(Graphics graphics, Rectangle area, RectangleF cell, float scale, float s)
            {
                Color colour = RestColours[Math.Max(0, Array.IndexOf(Wear.Rests, dot))];
                float[] at = AtFor(dot, frame);
                float x = cell.Left + at[0] * scale, y = cell.Top + at[1] * scale, r = 4.5f * s;
                using (Pen edge = new Pen(Color.FromArgb(200, colour), Math.Max(1f, s)) { DashStyle = DashStyle.Dash }) graphics.DrawLine(edge, area.Left + 2 * s, y, area.Right - 2 * s, y);
                using (Brush fill = new SolidBrush(colour)) graphics.FillEllipse(fill, x - r, y - r, r * 2, r * 2);
                using (Pen ring = new Pen(White, 1.5f * s)) graphics.DrawEllipse(ring, x - r * 2, y - r * 2, r * 4, r * 4);
            }

            // The bubble as a bar over its point with a tail down to it, the heart at its size as she shows it; the chosen one ringed.
            private void PaintSpots(Graphics graphics, RectangleF cell, float scale, float s)
            {
                for (int i = 0; i < Wear.Spots.Length; i++)
                {
                    string name = Wear.Spots[i];
                    float[] at = AtFor(name, frame);
                    float x = cell.Left + at[0] * scale, y = cell.Top + at[1] * scale;
                    bool chosen = name == dot;
                    Color colour = SpotColours[i];
                    if (name == Wear.BubblePoint)
                    {
                        // Kept inside the frame when the point is near the top of her cell.
                        float wide = CellTall * 0.28f * scale, tall = Math.Max(8 * s, CellTall * 0.03f * scale), top = Math.Max(cell.Top - 6 * s, y - 10 * s - tall * 2);
                        using (Pen rim = new Pen(Color.FromArgb(chosen ? 230 : 140, colour), (chosen ? 1.5f : 1f) * s))
                        {
                            graphics.DrawRectangle(rim, x - wide / 2, top, wide, tall);
                            graphics.DrawLine(rim, x - wide * 0.3f, top + tall / 2, x + wide * 0.3f, top + tall / 2);
                            if (y - 4 * s > top + tall) graphics.DrawLine(rim, x, top + tall, x, y - 4 * s);
                        }
                        float r = 4.5f * s;
                        using (Brush fill = new SolidBrush(colour)) graphics.FillEllipse(fill, x - r, y - r, r * 2, r * 2);
                        if (chosen) using (Pen ring = new Pen(White, 1.5f * s)) graphics.DrawEllipse(ring, x - r * 2, y - r * 2, r * 4, r * 4);
                    }
                    else
                    {
                        // About as wide beside her as her heart shows: 12 of its units at 3.4 to the 450 of her size.
                        float unit = CellTall * 3.4f / 450f * at[3] * scale;
                        using (GraphicsPath heart = HeartMark.Path(x, y, unit))
                        {
                            using (Brush fill = new SolidBrush(Color.FromArgb(chosen ? 230 : 150, colour))) graphics.FillPath(fill, heart);
                            if (chosen) using (Pen ring = new Pen(White, 1.5f * s)) graphics.DrawPath(ring, heart);
                        }
                    }
                }
            }

            private RectangleF CellArea(Rectangle area)
            {
                if (stripArt == null) return area;
                float scale = CellScale(area), wide = stripArt.Width / frames * scale, tall = stripArt.Height * scale;
                return new RectangleF(area.Left + (area.Width - wide) / 2, area.Top + (area.Height - tall) / 2, wide, tall);
            }

            private float CellScale(Rectangle area)
            {
                if (stripArt == null) return 1;
                int pad = Z(8), wide = stripArt.Width / frames;
                return Math.Min((area.Width - pad * 2) / (float)wide, (area.Height - pad * 2) / (float)stripArt.Height);
            }

            private void ClickFrame(Point at, Rectangle area)
            {
                RectangleF cell = CellArea(area);
                float scale = CellScale(area);
                if (!cell.Contains(at)) return;
                PlaceDot((at.X - cell.Left) / scale, (at.Y - cell.Top) / scale);
            }

            private void PaintKeys(Graphics graphics, Rectangle area, float s)
            {
                using (Brush back = new SolidBrush(Ground)) graphics.FillRectangle(back, area);
                float step = area.Width / (float)frames;
                int[] keys = KeysNow;
                for (int i = 0; i < frames; i++)
                {
                    float x = area.Left + i * step;
                    bool keyed = Array.IndexOf(keys, i) >= 0, here = i == frame;
                    Color colour = here ? White : keyed ? Cyan : Edge;
                    float wide = Math.Max(1f, step - Math.Max(1f, s)), tall = keyed || here ? area.Height : area.Height * 0.5f;
                    using (Brush mark = new SolidBrush(colour)) graphics.FillRectangle(mark, x, area.Top + (area.Height - tall) / 2, wide, tall);
                }
            }

            private void ClickKeys(Point at, Rectangle area) { GoTo((int)(Math.Max(0, at.X - area.Left) / (area.Width / (float)frames))); }

            internal void Press(string name)
            {
                foreach (Control one in Controls) { Key key = one as Key; if (key != null && key.Text == name) { key.PerformClick(); return; } }
            }

            internal string Snapshot
            {
                get
                {
                    StringBuilder all = new StringBuilder(stripKey.Text).Append(" | ");
                    foreach (Control control in list.Controls) all.Append(control.AccessibleName).Append(" | ");
                    return all.Append(heading.Text).Append(" | ").Append(countLabel.Text).Append(" | ").Append(turnBox.Box.Text).Append(" | ").Append(sizeBox.Box.Text).ToString();
                }
            }

#if CHECKS
            internal void OpenFold(string name) { Unfold(name); }

            internal void SizeTo(float size)
            {
                sizeBox.Box.Text = size.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                SetTurnSize();
            }

            internal float ReachNow(int at) { return ReachFor(dot, at); }

            // The strip menu as text: its rows, More's groups and theirs, for the checks.
            internal string StripsShown()
            {
                ShowStrips();
                List<string> rows = new List<string>();
                foreach (ToolStripItem one in ItemsOf(stripMenu))
                {
                    ToolStripMenuItem item = one as ToolStripMenuItem;
                    if (item == null) { rows.Add("-"); continue; }
                    if (!item.HasDropDown) { rows.Add(item.Text); continue; }
                    List<string> groups = new List<string>();
                    foreach (ToolStripItem group in ItemsOf(item.DropDown))
                    {
                        List<string> names = new List<string>();
                        foreach (ToolStripItem name in ItemsOf(((ToolStripMenuItem)group).DropDown)) names.Add(name.Text);
                        groups.Add(group.Text + ": " + string.Join(",", names.ToArray()));
                    }
                    rows.Add(item.Text + " > " + string.Join("; ", groups.ToArray()));
                }
                stripMenu.Close();
                return string.Join(" | ", rows.ToArray());
            }

            // The tab with its strip menu open over it, More open and one of its groups.
            internal void PictureStrips(string path, string group)
            {
                ShowStrips();
                Application.DoEvents();
                List<ToolStripDropDown> open = new List<ToolStripDropDown> { stripMenu };
                ToolStripMenuItem more = (ToolStripMenuItem)stripMenu.Items[stripMenu.Items.Count - 1];
                more.ShowDropDown();
                Application.DoEvents();
                open.Add(more.DropDown);
                foreach (ToolStripItem one in ItemsOf(more.DropDown))
                    if (one.Text == group) { ((ToolStripMenuItem)one).ShowDropDown(); Application.DoEvents(); open.Add(((ToolStripMenuItem)one).DropDown); }
                Rectangle all = RectangleToScreen(ClientRectangle);
                foreach (ToolStripDropDown drop in open) all = Rectangle.Union(all, drop.Bounds);
                using (Bitmap shot = new Bitmap(all.Width + 8, all.Height + 8))
                {
                    using (Graphics graphics = Graphics.FromImage(shot))
                    {
                        graphics.Clear(Color.Black);
                        using (Bitmap tab = new Bitmap(Width, Height))
                        {
                            DrawToBitmap(tab, new Rectangle(Point.Empty, tab.Size));
                            Point at = PointToScreen(Point.Empty);
                            graphics.DrawImage(tab, at.X - all.X, at.Y - all.Y);
                        }
                        foreach (ToolStripDropDown drop in open)
                            using (Bitmap menu = new Bitmap(drop.Width, drop.Height))
                            {
                                drop.DrawToBitmap(menu, new Rectangle(Point.Empty, menu.Size));
                                graphics.DrawImage(menu, drop.Bounds.X - all.X, drop.Bounds.Y - all.Y);
                            }
                    }
                    stripMenu.Close();
                    shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    using (Bitmap cut = Outlined(shot, this)) cut.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
#endif

            private sealed class FramePicture : Control
            {
                private readonly AnchorSheet sheet;
                internal FramePicture(AnchorSheet owner)
                {
                    sheet = owner;
                    SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                    Cursor = Cursors.Cross;
                }
                protected override void OnPaint(PaintEventArgs e) { sheet.PaintFrame(e.Graphics, ClientRectangle, ScaleOf(this)); }
                protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) sheet.ClickFrame(e.Location, ClientRectangle); base.OnMouseDown(e); }
            }

            private sealed class KeyStrip : Control
            {
                private readonly AnchorSheet sheet;
                internal KeyStrip(AnchorSheet owner)
                {
                    sheet = owner;
                    SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                    Cursor = Cursors.Hand;
                }
                protected override void OnPaint(PaintEventArgs e) { sheet.PaintKeys(e.Graphics, ClientRectangle, ScaleOf(this)); }
                protected override void OnMouseDown(MouseEventArgs e) { sheet.ClickKeys(e.Location, ClientRectangle); base.OnMouseDown(e); }
            }
        }

        // A wearable dot's row: its colour, its name in setting-name red, and "tween" or its keys on the right.
        private sealed class DotRow : Control
        {
            private readonly Color colour;
            private readonly string state;
            private bool chosen;

            internal DotRow(string name, Color dot, string shownState)
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                Text = char.ToUpperInvariant(name[0]) + name.Substring(1);
                colour = dot;
                state = shownState;
                BackColor = Ground;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.ListItem;
                AccessibleName = Text + ", " + state;
            }

            internal bool Chosen { get { return chosen; } set { if (chosen != value) { chosen = value; Invalidate(); } } }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.SuppressKeyPress = true; OnClick(EventArgs.Empty); }
                base.OnKeyDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                using (GraphicsPath path = Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                {
                    using (Brush back = new SolidBrush(chosen ? Hover : Ground)) graphics.FillPath(back, path);
                    if (chosen || (Focused && ShowFocusCues)) using (Pen rim = new Pen(chosen ? Hot : Edge, line)) graphics.DrawPath(rim, path);
                }
                float box = 11 * s, left = 12 * s;
                if (chosen) using (Pen ring = new Pen(colour, 1.5f * s)) graphics.DrawEllipse(ring, left, (Height - box) / 2, box, box);
                else using (Brush fill = new SolidBrush(colour)) graphics.FillEllipse(fill, left, (Height - box) / 2, box, box);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                int stateWide = (int)Math.Round(70 * s), textLeft = (int)Math.Round(34 * s);
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(textLeft, 0, Width - textLeft - stateWide - (int)Math.Round(12 * s), Height), Rose, flags);
                TextRenderer.DrawText(graphics, state, Font, new Rectangle(Width - stateWide - (int)Math.Round(8 * s), 0, stateWide, Height), Faint, flags | TextFormatFlags.Right);
            }
        }
    }
}
