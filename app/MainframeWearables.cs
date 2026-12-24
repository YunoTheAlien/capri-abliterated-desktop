using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Custom colours' Wearables part: a model picked (hers or a model pack), what it wears and the other wearables installed,
    // her wearing the one picked, and Take it off or Put it on. What a model wears is kept per model (Mods.WornBy, SetWorn).
    internal sealed partial class Mainframe
    {
        private WearSheet wearSheet;
        internal const string WearOthersZone = WearSheet.OthersZone;

        // Custom colours, Wearables and Anchors share one window: the part picked opens where this one stood and this one goes.
        internal void ShowColourPart(int part, Form from)
        {
            Point at = from != null && !from.IsDisposed && from.Visible ? from.Location : Point.Empty;
            if (part == 1) OpenWearables(); else if (part == 2) OpenAnchors(); else OpenColourSheet();
            Form shown = part == 1 ? (Form)wearSheet : part == 2 ? (Form)anchorSheet : colourSheet;
            if (shown != null && !shown.IsDisposed && at != Point.Empty) shown.Location = at;
            if (from != null && !from.IsDisposed && from != shown) from.Hide();
        }

        internal void OpenWearables()
        {
            if (wearSheet != null && !wearSheet.IsDisposed && wearSheet.Zoom != zoom) wearSheet.Close();
            if (wearSheet == null || wearSheet.IsDisposed) wearSheet = new WearSheet(this, SheetZoom(WearSheet.Wide, WearSheet.Tall));
            else wearSheet.Fill();
            if (!wearSheet.Visible) wearSheet.Show(this);
            wearSheet.Activate();
        }

        internal void CloseWearables() { if (wearSheet != null && !wearSheet.IsDisposed) wearSheet.Close(); }

        internal string WearSheetShown { get { return wearSheet == null || wearSheet.IsDisposed || !wearSheet.Visible ? null : wearSheet.Snapshot; } }

#if CHECKS
        internal void PressWearRow(string name) { if (wearSheet != null) wearSheet.PressRow(name); }

        internal void PressWearFold(string zone) { if (wearSheet != null) wearSheet.PressFold(zone); }

        internal void PressWearTake() { if (wearSheet != null) wearSheet.PressTake(); }

        internal void PictureWearables(string path) { if (wearSheet != null && !wearSheet.IsDisposed) wearSheet.Picture(path); }

        // How many pixels of one colour the preview's picture holds.
        internal int WearPictureCount(Color colour) { return wearSheet == null || wearSheet.IsDisposed ? -1 : wearSheet.PictureCount(colour); }

        // Which part of Custom colours shows, and where.
        internal string ColourPartShown
        {
            get
            {
                bool colours = colourSheet != null && !colourSheet.IsDisposed && colourSheet.Visible, wear = wearSheet != null && !wearSheet.IsDisposed && wearSheet.Visible;
                return (colours ? "Colours at " + colourSheet.Location : "") + (colours && wear ? " + " : "") + (wear ? "Wearables at " + wearSheet.Location : "");
            }
        }

        internal void ShowColourPartFromShown(bool wear) { ShowColourPart(wear ? 1 : 0, wear ? (Form)colourSheet : wearSheet); }
#endif

        private sealed class WearSheet : ModSheet
        {
            internal const int Wide = 720, Tall = 580, ListWide = LeftColumn.Wide, ListTall = 408, Right = LeftColumn.Side;
            internal const string WearingZone = "Wearing", OthersZone = "Other wearables";
            private readonly Key modelKey, plusKey, takeKey;
            private readonly Label pickedName, notice;
            private readonly WornPicture picture = new WornPicture();
            private readonly ScrollPanel list;
            private readonly SlimBar listBar = new SlimBar();
            private readonly ContextMenuStrip modelMenu;
            private readonly HashSet<string> open = new HashSet<string>(StringComparer.Ordinal) { WearingZone };
            private string model, selected;

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                LeftColumn.Frame(e.Graphics, list, Zoom);
            }

            internal WearSheet(Mainframe owner, float zoom) : base(owner, zoom, "Custom colours", "CUSTOM COLOURS >", Wide, Tall)
            {
                Tucks(null);
                Parts(new[] { "Colours", "Wearables", "Anchors" }, 1, delegate(int part) { Frame.ShowColourPart(part, this); }, null, null);
                Words("", 28, 52, Wide - 56, 18, Small(), Faint);
                // The model row spans the list's frame below it, as the preset row does on Colours.
                modelKey = Make("Capri", LeftColumn.FrameLeft, 78, LeftColumn.FrameRight - 36 - 6 - LeftColumn.FrameLeft, 26, delegate { ShowModels(); });
                modelKey.Chevron = true;
                modelKey.AccessibleName = "Model: whose wearables these are";
                plusKey = Make("+", LeftColumn.FrameRight - 36, 78, 36, 26, delegate { AddWearable(); });
                plusKey.AccessibleName = "Add a wearable from a file";
                Font small = plusKey.Font;
                plusKey.Font = Type(13f * Zoom, true);
                small.Dispose();
                modelMenu = owner.Dropdown();
                modelMenu.AccessibleName = "Wearables models";
                list = new ScrollPanel { BackColor = Ground };
                LeftColumn.Place(list, listBar, 116, ListTall, Zoom);
                list.Scrolled += delegate { listBar.Invalidate(); };
                Controls.Add(list);
                listBar.Watch(list);
                Controls.Add(listBar);
                pickedName = Words("", Right, 114, 260, 20, Type(10f * Zoom, true), Rose);
                // Her wearing it, in the box the colour square has on Colours.
                picture.Bounds = Box(Right, 160, 220, 220);
                picture.AccessibleName = "Her wearing it";
                Controls.Add(picture);
                takeKey = Make("Take it off", Right, 392, 252, 26, delegate { Toggle(); });
                takeKey.AccessibleName = "Take it off or put it on";
                notice = Words("", Right, 428, 348, 40, Small(), Cyan);
                Words("", 28, 546, Wide - 56, 18, Small(), Faint);
                Disposed += delegate { modelMenu.Dispose(); picture.Shown = null; };
                Fill();
                ResumeLayout(false);
            }

            private Mods Mods { get { return Frame.neonApp.ModList; } }

            // Each model: hers first, then the model packs installed.
            private List<KeyValuePair<string, string>> Models()
            {
                List<KeyValuePair<string, string>> all = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(Mods.OwnModel, "Capri") };
                if (Mods != null)
                    foreach (Mod one in Mods.Offered) all.Add(new KeyValuePair<string, string>(one.File.Id, string.IsNullOrEmpty(one.File.Name) ? one.File.Id : one.File.Name));
                return all;
            }

            private string ModelName(string id)
            {
                foreach (KeyValuePair<string, string> one in Models()) if (string.Equals(one.Key, id, StringComparison.OrdinalIgnoreCase)) return one.Value;
                return id;
            }

            // The wearables packs installed, each with its pieces' names, the slots they cover and its first picture.
            private List<Mod> Packs()
            {
                return Mods == null ? new List<Mod>() : Mods.All.FindAll(one => one.Skin && one.File.Wearable);
            }

            private void ShowModels()
            {
                foreach (ToolStripItem old in new List<ToolStripItem>(ItemsOf(modelMenu))) { modelMenu.Items.Remove(old); old.Dispose(); }
                foreach (KeyValuePair<string, string> one in Models())
                {
                    string id = one.Key;
                    modelMenu.Items.Add(Choice(one.Value, string.Equals(id, model, StringComparison.OrdinalIgnoreCase), delegate { PickModel(id); }));
                }
                modelMenu.Show(modelKey, new Point(0, modelKey.Height));
            }

            private static List<ToolStripItem> ItemsOf(ToolStrip strip)
            {
                List<ToolStripItem> all = new List<ToolStripItem>();
                foreach (ToolStripItem one in strip.Items) all.Add(one);
                return all;
            }

            internal void PickModel(string id)
            {
                model = id;
                selected = null;
                Fill();
            }

            private void AddWearable()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Add a wearable";
                    dialog.Filter = "Wearables (*" + Mods.WearExtension + ")|*" + Mods.WearExtension;
                    if (dialog.ShowDialog(this) == DialogResult.OK && Frame.ImportMod(dialog.FileName)) Fill();
                }
            }

            // The list again: WEARING (what the model has on) and OTHER WEARABLES (the rest), each a fold.
            internal void Fill()
            {
                if (Mods == null) return;
                if (model == null || !Models().Exists(one => string.Equals(one.Key, model, StringComparison.OrdinalIgnoreCase))) model = Mods.ModelNow();
                modelKey.Text = ModelName(model);
                List<string> worn = Mods.WornBy(model);
                List<Mod> packs = Packs(), wearing = packs.FindAll(one => worn.Exists(id => string.Equals(id, one.File.Id, StringComparison.OrdinalIgnoreCase))), others = packs.FindAll(one => !wearing.Contains(one));
                if (selected != null && !packs.Exists(one => one.File.Id == selected)) selected = null;
                if (selected == null && wearing.Count > 0) selected = wearing[0].File.Id;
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
                foreach (KeyValuePair<string, List<Mod>> zone in new[] { new KeyValuePair<string, List<Mod>>(WearingZone, wearing), new KeyValuePair<string, List<Mod>>(OthersZone, others) })
                {
                    string name = zone.Key;
                    bool shown = open.Contains(name);
                    FoldHead head = new FoldHead { Text = name.ToUpperInvariant(), Font = Type(10f * Zoom, true), Bounds = new Rectangle(0, Z(y), Z(ListWide), Z(27)), Open = shown };
                    head.AccessibleName = name + ", " + zone.Value.Count + (shown ? ", open" : ", folded");
                    head.Click += delegate { if (!open.Remove(name)) open.Add(name); Fill(); };
                    list.Controls.Add(head);
                    y += 31;
                    if (!shown) continue;
                    foreach (Mod pack in zone.Value)
                    {
                        string id = pack.File.Id;
                        WearRow row = new WearRow(id, PackName(pack), Slots(pack), Thumb(pack)) { Font = Type(9.5f * Zoom), Bounds = new Rectangle(Z(6), Z(y), Z(ListWide - 6), Z(26)), Chosen = id == selected };
                        row.Click += delegate { selected = id; Fill(); };
                        list.Controls.Add(row);
                        y += 28;
                    }
                    y += 6;
                }
                list.ResumeLayout();
                listBar.Invalidate();
                Show(selected, worn);
                Invalidate();
            }

            private string PackName(Mod pack)
            {
                WearList items = Wear.ListIn(Mods.SkinHome(pack.File.Id));
                if (items != null && items.Items != null && items.Items.Length == 1 && items.Items[0] != null && !string.IsNullOrEmpty(items.Items[0].Name)) return items.Items[0].Name;
                return string.IsNullOrEmpty(pack.File.Name) ? pack.File.Id : pack.File.Name;
            }

            private string Slots(Mod pack)
            {
                WearList items = Wear.ListIn(Mods.SkinHome(pack.File.Id));
                List<string> slots = new List<string>();
                if (items != null && items.Items != null)
                    foreach (WearItem item in items.Items)
                        if (item != null) foreach (string slot in item.Covers) if (!slots.Contains(slot)) slots.Add(slot);
                return string.Join(", ", slots.ToArray());
            }

            // Its first piece's picture, its first cell.
            private Bitmap Thumb(Mod pack)
            {
                WearList items = Wear.ListIn(Mods.SkinHome(pack.File.Id));
                if (items == null || items.Items == null) return null;
                foreach (WearItem item in items.Items)
                    if (item != null && item.Parts != null)
                        foreach (WearPart part in item.Parts)
                        {
                            if (part == null || string.IsNullOrEmpty(part.Picture)) continue;
                            try
                            {
                                string file = Path.Combine(Mods.SkinHome(pack.File.Id), part.Picture);
                                if (!File.Exists(file)) continue;
                                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                                using (Bitmap read = new Bitmap(bytes))
                                {
                                    int cells = Math.Max(1, part.Cells), wide = read.Width / cells;
                                    if (wide < 1) continue;
                                    Bitmap first = new Bitmap(wide, read.Height);
                                    using (Graphics paint = Graphics.FromImage(first)) paint.DrawImage(read, new Rectangle(0, 0, wide, read.Height), new Rectangle(0, 0, wide, read.Height), GraphicsUnit.Pixel);
                                    return first;
                                }
                            }
                            catch (IOException) { }
                            catch (ArgumentException) { }
                            catch (UnauthorizedAccessException) { }
                        }
                return null;
            }

            private void Show(string id, List<string> worn)
            {
                Mod pack = id == null ? null : Packs().Find(one => one.File.Id == id);
                pickedName.Text = pack == null ? "" : PackName(pack) + " (" + ModelName(model) + ")";
                bool on = pack != null && worn.Exists(one => string.Equals(one, id, StringComparison.OrdinalIgnoreCase));
                takeKey.Text = on || pack == null ? "Take it off" : "Put it on";
                takeKey.Enabled = pack != null;
                picture.Shown = pack == null ? null : Frame.neonApp.WearingPicture(model, id);
            }

            private void Toggle()
            {
                if (selected == null || Mods == null) return;
                bool on = Mods.WornBy(model).Exists(one => string.Equals(one, selected, StringComparison.OrdinalIgnoreCase));
                try { Mods.SetWorn(model, selected, !on); }
                catch (ModException error) { notice.Text = error.Message; return; }
                notice.Text = "";
                Frame.FillMods();
                Fill();
            }

            private static List<Control> ControlsOf(Control parent)
            {
                List<Control> all = new List<Control>();
                foreach (Control one in parent.Controls) all.Add(one);
                return all;
            }

            internal string Snapshot
            {
                get
                {
                    StringBuilder all = new StringBuilder(modelKey.Text).Append(" | ");
                    foreach (Control control in list.Controls)
                    {
                        WearRow row = control as WearRow;
                        if (row != null) all.Append(row.Text).Append(" ").Append(row.Slot).Append(row.Chosen ? " (selected)" : "").Append(" | ");
                        else all.Append(control.AccessibleName).Append(" | ");
                    }
                    return all.Append(pickedName.Text).Append(" | ").Append(takeKey.Text).Append(picture.Shown != null ? " | pictured" : "").ToString();
                }
            }

#if CHECKS
            internal void PressRow(string name) { foreach (Control one in list.Controls) if (one is WearRow && one.Text == name) { selected = ((WearRow)one).Id; Fill(); return; } }

            internal void PressFold(string zone) { if (!open.Remove(zone)) open.Add(zone); Fill(); }

            internal void PressTake() { takeKey.PerformClick(); }

            internal int PictureCount(Color colour)
            {
                Bitmap shown = picture.Shown;
                if (shown == null) return 0;
                int count = 0;
                for (int y = 0; y < shown.Height; y++)
                    for (int x = 0; x < shown.Width; x++) { Color one = shown.GetPixel(x, y); if (one.A > 200 && one.R == colour.R && one.G == colour.G && one.B == colour.B) count++; }
                return count;
            }
#endif
        }

        // A wearable's row: its picture in the swatch's place, its name in setting-name red, the slots it covers on the right.
        private sealed class WearRow : Control
        {
            internal readonly string Id, Slot;
            private readonly Bitmap thumb;
            private bool chosen;

            internal WearRow(string id, string shown, string slot, Bitmap picture)
            {
                Id = id;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                Text = shown;
                Slot = slot;
                thumb = picture;
                BackColor = Ground;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.ListItem;
                AccessibleName = shown + (slot.Length > 0 ? ", " + slot : "");
            }

            internal bool Chosen { get { return chosen; } set { if (chosen != value) { chosen = value; Invalidate(); } } }

            protected override void OnMouseEnter(EventArgs e) { CutWords.Enter(this, Slot.Length > 0 ? Text + "\n" + Slot : Text); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { CutWords.Leave(this); base.OnMouseLeave(e); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.SuppressKeyPress = true; OnClick(EventArgs.Empty); }
                base.OnKeyDown(e);
            }

            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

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
                int box = (int)Math.Round(16 * s), tall = Height;
                Rectangle swatch = new Rectangle((int)Math.Round(10 * s), (tall - box) / 2, box, box);
                if (thumb != null)
                {
                    float fit = Math.Min((float)box / thumb.Width, (float)box / thumb.Height);
                    int w = Math.Max(1, (int)(thumb.Width * fit)), h = Math.Max(1, (int)(thumb.Height * fit));
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(thumb, new Rectangle(swatch.X + (box - w) / 2, swatch.Y + (box - h) / 2, w, h));
                }
                else using (Pen rim = new Pen(Edge, line)) graphics.DrawRectangle(rim, swatch);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                int slotWide = (int)Math.Round(90 * s), left = (int)Math.Round(34 * s);
                CutWords.Draw(graphics, this, Text, Font, new Rectangle(left, 0, Width - left - slotWide - (int)Math.Round(12 * s), tall), Rose, flags);
                TextRenderer.DrawText(graphics, Slot, Font, new Rectangle(Width - slotWide - (int)Math.Round(8 * s), 0, slotWide, tall), White, flags | TextFormatFlags.Right);
            }

            protected override void Dispose(bool disposing) { if (disposing && thumb != null) thumb.Dispose(); base.Dispose(disposing); }
        }

        // Her wearing the one picked, fitted whole in a framed box on her ground.
        private sealed class WornPicture : Control
        {
            private Bitmap shown;

            internal WornPicture()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
            }

            internal Bitmap Shown { get { return shown; } set { if (shown != null && shown != value) shown.Dispose(); shown = value; Invalidate(); } }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                using (Brush back = new SolidBrush(Ground)) graphics.FillRectangle(back, ClientRectangle);
                float line = Math.Max(1f, s);
                using (Pen rim = new Pen(Edge, line)) graphics.DrawRectangle(rim, line / 2, line / 2, Width - line, Height - line);
                if (shown == null) return;
                int pad = (int)Math.Round(8 * s);
                float fit = Math.Min((float)(Width - pad * 2) / shown.Width, (float)(Height - pad * 2) / shown.Height);
                int w = Math.Max(1, (int)(shown.Width * fit)), h = Math.Max(1, (int)(shown.Height * fit));
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(shown, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h));
            }
        }
    }
}
