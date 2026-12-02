using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace CapriDesktop
{
    // The Budget window, under TOOLS > Productivity: their pay, bills and spending down the left, this week, the weeks
    // before and where it went on the right. Hers is her own, from the mod that keeps one.
    internal sealed partial class Mainframe
    {
        private BudgetSheet budgetSheet;

        internal void OpenBudget()
        {
            if (budgetSheet == null || budgetSheet.IsDisposed) budgetSheet = Kept(new BudgetSheet(this, SheetZoom(BudgetSheet.Wide, BudgetSheet.Tall)));
            budgetSheet.Refill();
            if (!budgetSheet.Visible) budgetSheet.Show();
            if (budgetSheet.WindowState == FormWindowState.Minimized) budgetSheet.WindowState = FormWindowState.Normal;
            budgetSheet.Activate();
        }

        // For checks: the tab shown, her switch and what the window reads now.
        internal string BudgetState { get { return budgetSheet == null || budgetSheet.IsDisposed ? null : budgetSheet.State; } }
        internal void BudgetTab(bool hers) { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.ShowTab(hers); }
        internal void BudgetHead() { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.FlipHead(); }
        internal string BudgetCrowded { get { return budgetSheet == null || budgetSheet.IsDisposed ? null : budgetSheet.Crowded(); } }
        internal void BudgetPicture(string path) { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.Picture(path); }
        internal void CloseBudget() { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.Close(); }
        internal bool BudgetRemove(string list, int row) { return budgetSheet != null && !budgetSheet.IsDisposed && budgetSheet.PressRemove(list, row); }

        private sealed class BudgetSheet : ModSheet
        {
            internal const int Wide = 980, Tall = 640, ListLeft = 28, ListWide = 344, RowTall = 44;
            // Each list down the left: its heading's top and its list's top and height.
            private static readonly string[] Names = { "PAY", "BILLS", "SPENDING THIS WEEK" };
            private static readonly int[] HeadTops = { 92, 266, 440 }, ListTops = { 124, 298, 472 }, ListTalls = { 124, 124, 140 };
            // The right: this week's figures, the weeks before and where it went, under headings at the lists' heights.
            private static readonly string[] Rights = { "THIS WEEK", "WEEK BY WEEK", "WHERE IT WENT (4 WEEKS)" };
            internal const int BoardLeft = ListLeft + ListWide + 28;
            private readonly Head[] rightHeads = new Head[3];
            private readonly Key yours, hers;
            private readonly HeadSwitch head;
            private readonly Label says, weekName;
            private readonly BudgetBoard[] boards = new BudgetBoard[3];
            private readonly Head[] heads = new Head[3];
            private readonly Key[] adds = new Key[3];
            private readonly List<ScrollPanel> lists = new List<ScrollPanel>();
            private readonly SlimBar[] bars = new SlimBar[3];
            private readonly List<Key>[] removes = { new List<Key>(), new List<Key>(), new List<Key>() };
            private bool onHers;

            internal BudgetSheet(Mainframe owner, float zoom) : base(owner, zoom, "Budget", "BUDGET >", Wide, Tall)
            {
                ShowInTaskbar = true;
                Tucks(null);
                yours = Make("Yours", 200, 17, 110, 24, delegate { ShowTab(false); });
                hers = Make("Hers", 316, 17, 110, 24, delegate { ShowTab(true); });
                says = Words("", Wide - 244, 21, 96, 18, Small(), Faint);
                says.TextAlign = ContentAlignment.MiddleRight;
                head = new HeadSwitch { Bounds = Box(Wide - 140, 9, 42, 42), AccessibleName = "Let Capri see your budget" };
                head.Click += delegate { FlipHead(); };
                Controls.Add(head);
                weekName = Words("", 24, 54, 400, 22, Type(12f * zoom, true), White);
                string[] adding = { "pay", "bill", "spend" };
                for (int i = 0; i < 3; i++)
                {
                    string kind = adding[i];
                    // The band runs the width of its list, its Add key on the band's right end.
                    heads[i] = Heading(this, Names[i], new Point(Z(ListLeft), Z(HeadTops[i])), Type(10f * zoom, true), White, ListLeft + ListWide + 12 - (ListLeft - 14));
                    adds[i] = Make("Add", ListLeft + ListWide + 12 - 66, HeadTops[i] - 4, 62, 22, delegate { Edit(kind, null); });
                    adds[i].AccessibleName = "Add " + (i == 0 ? "pay" : i == 1 ? "a bill" : "spending");
                    ScrollPanel list = new ScrollPanel { BackColor = Ground, Bounds = Box(ListLeft, ListTops[i], ListWide, ListTalls[i]) };
                    SlimBar bar = new SlimBar { Bounds = new Rectangle(list.Right + Z(3), list.Top + Z(2), Z(SlimBar.Thin), list.Height - Z(4)), BackColor = Ground };
                    list.Scrolled += delegate { bar.Invalidate(); };
                    Controls.Add(list);
                    bar.Watch(list);
                    Controls.Add(bar);
                    lists.Add(list);
                    bars[i] = bar;
                }
                for (int i = 0; i < 3; i++) rightHeads[i] = Heading(this, Rights[i], new Point(Z(BoardLeft + 14), Z(HeadTops[i])), Type(10f * zoom, true), White, Wide - 24 - BoardLeft);
                // Each panel framed under its heading, its top and bottom level with the list's frame beside it.
                for (int i = 0; i < 3; i++)
                {
                    boards[i] = new BudgetBoard(this, i) { Bounds = Box(BoardLeft + 10, ListTops[i] - 4, Wide - 24 - BoardLeft - 10, ListTalls[i] + 8), Font = Type(9.5f * zoom) };
                    Controls.Add(boards[i]);
                }
                Frame.Fit(this);
                ResumeLayout(false);
                ShowTab(false);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                foreach (ScrollPanel list in lists) LeftColumn.Frame(e.Graphics, list, Zoom);
            }

            internal float Z1 { get { return Zoom; } }

            internal void ShowTab(bool showHers)
            {
                onHers = showHers;
                yours.Accent = showHers ? Rose : Cyan;
                yours.Status = showHers ? null : "Shown";
                hers.Accent = showHers ? Cyan : Rose;
                hers.Status = showHers ? "Shown" : null;
                yours.Invalidate();
                hers.Invalidate();
                Refill();
            }

            // Their head switch: her brain reads the Yours tab only while it's on; Hers she always sees.
            internal void FlipHead()
            {
                Budget.LetHerSee(!Budget.Book.CapriSees);
                Refill();
            }

            internal void Refill()
            {
                bool sees = Budget.Book.CapriSees;
                head.Off = !sees;
                head.Visible = says.Visible = !onHers;
                says.Text = sees ? "Capri: on" : "Capri: off";
                head.AccessibleName = sees ? "Capri sees your budget" : "Capri doesn't see your budget";
                head.Invalidate();
                weekName.Text = onHers ? "Her week" : "Week of " + Budget.WeekOf(SimTime.Now).ToString("d MMM", CultureInfo.InvariantCulture);
                string[] titles = onHers ? new[] { "HER POCKET", "HER BILLS", "WHAT SHE BOUGHT" } : Names;
                for (int i = 0; i < 3; i++)
                {
                    heads[i].Text = titles[i];
                    heads[i].Invalidate();
                    adds[i].Visible = !onHers;
                }
                string[] rights = onHers ? new[] { "HER WEEK", "SAVING FOR", "WHERE HER WEEK GOES" } : Rights;
                for (int i = 0; i < 3; i++) { rightHeads[i].Text = rights[i]; rightHeads[i].Invalidate(); }
                if (onHers) FillHers(); else FillYours();
                foreach (BudgetBoard board in boards) { board.Hers = onHers; board.Invalidate(); }
            }

            private void FillYours()
            {
                BudgetBook book = Budget.Book;
                DateTime week = Budget.WeekOf(SimTime.Now);
                List<BudgetRow> pay = new List<BudgetRow>(), bills = new List<BudgetRow>(), spent = new List<BudgetRow>();
                foreach (BudgetPay one in book.Pay)
                    pay.Add(new BudgetRow { Name = Named(one.Name, "Pay"), Said = one.Often + When(one.Often == "whenever" ? ", on " : ", from ", one.From), Amount = "+" + Budget.Money(one.Amount), Into = true, Kind = "pay", Item = one });
                foreach (BudgetBill one in book.Bills)
                    bills.Add(new BudgetRow { Name = Named(one.Name, "Bill"), Said = one.Often + When(", from ", one.From) + When(", ended ", one.Ended), Amount = "-" + Budget.Money(one.Amount), Kind = "bill", Item = one });
                foreach (BudgetSpend one in Budget.SpentIn(book, week))
                    spent.Add(new BudgetRow { Name = Title(string.IsNullOrWhiteSpace(one.Kind) ? "other" : one.Kind), Said = (string.IsNullOrWhiteSpace(one.Note) ? "" : one.Note + ", ") + Short(one.Date), Amount = "-" + Budget.Money(one.Amount), Kind = "spend", Item = one });
                Fill(0, pay);
                Fill(1, bills);
                Fill(2, spent);
            }

            private void FillHers()
            {
                CapriBudget mine = HerBudget.Now();
                List<BudgetRow>[] rows = { new List<BudgetRow>(), new List<BudgetRow>(), new List<BudgetRow>() };
                if (mine != null)
                {
                    string unit = " " + (mine.Unit ?? "points");
                    rows[0].Add(new BudgetRow { Name = "Pocket", Said = "hers now", Amount = Count(mine.Pocket) + unit, Into = true });
                    rows[0].Add(new BudgetRow { Name = "Pay", Said = "about a week", Amount = "+" + Count(mine.PerWeek) + unit, Into = true });
                    foreach (CapriBudgetLine one in mine.Bills) rows[1].Add(new BudgetRow { Name = Title(one.Name), Said = "this week", Amount = "-" + Count(one.Amount) + unit });
                    if (mine.Owing > 0) rows[1].Add(new BudgetRow { Name = "Owing", Said = "from weeks before", Amount = "-" + Count(mine.Owing) + unit });
                    foreach (CapriBudgetLine one in mine.Bought) rows[2].Add(new BudgetRow { Name = Title(one.Name), Said = "from her pocket", Amount = "-" + Count(one.Amount) + unit });
                }
                for (int i = 0; i < 3; i++) Fill(i, rows[i]);
            }

            // A list's rows: its name over what it is, the amount, and her Edit and Remove keys on their own rows.
            private void Fill(int at, List<BudgetRow> rows)
            {
                ScrollPanel list = lists[at];
                list.SuspendLayout();
                list.AutoScrollPosition = Point.Empty;
                for (int i = list.Controls.Count - 1; i >= 0; i--) { Control gone = list.Controls[i]; list.Controls.RemoveAt(i); gone.Dispose(); }
                removes[at].Clear();
                int y = 0;
                foreach (BudgetRow row in rows)
                {
                    BudgetRow one = row;
                    bool keys = one.Item != null;
                    int amountRight = keys ? 228 : ListWide - 14;
                    Add(list, new Note { Text = one.Name, Font = Type(9.5f * Zoom), ForeColor = White, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 3), Z(amountRight - 90), Z(20)) });
                    Add(list, new Note { Text = one.Said, Font = Small(), ForeColor = Faint, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 23), Z(amountRight - 90), Z(17)) });
                    Add(list, new Note { Text = one.Amount, Font = Type(9.5f * Zoom, true), ForeColor = one.Into ? Cyan : Hot, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(Z(amountRight - 84), Z(y + 10), Z(84), Z(22)) });
                    if (keys)
                    {
                        Key edit = new Key { Text = "Edit", Font = Type(8.5f * Zoom, true), Bounds = new Rectangle(Z(234), Z(y + 10), Z(46), Z(22)), AccessibleName = "Edit: " + one.Name };
                        edit.Click += delegate { Edit(one.Kind, one.Item); };
                        Add(list, edit);
                        Key remove = new Key { Text = "Remove", Font = Type(8.5f * Zoom, true), Bounds = new Rectangle(Z(284), Z(y + 10), Z(ListWide - 290), Z(22)), Accent = Hot, AccessibleName = "Remove: " + one.Name };
                        remove.Click += delegate { Remove(one.Item); };
                        Add(list, remove);
                        removes[at].Add(remove);
                    }
                    y += RowTall;
                }
                list.ResumeLayout(true);
                bars[at].Invalidate();
            }

            private static void Add(ScrollPanel list, Control row) { list.Controls.Add(row); }

            private void Remove(object item)
            {
                BudgetBook book = Budget.Book;
                if (item is BudgetPay) book.Pay.Remove((BudgetPay)item);
                if (item is BudgetBill) book.Bills.Remove((BudgetBill)item);
                if (item is BudgetSpend) book.Spending.Remove((BudgetSpend)item);
                try { Budget.Save(); }
                catch (Exception caughtOne) { Brain.Log("budget", -1, "budget.json couldn't be saved: " + caughtOne.Message); }
                Refill();
            }

            // For checks: a list's row's Remove key pressed, 0 pay, 1 bills, 2 spending.
            internal bool PressRemove(string list, int row)
            {
                int at = Array.IndexOf(new[] { "pay", "bill", "spend" }, list);
                if (at < 0 || row < 0 || row >= removes[at].Count) return false;
                removes[at][row].PerformClick();
                return true;
            }

            internal string State
            {
                get
                {
                    BudgetBook book = Budget.Book;
                    DateTime week = Budget.WeekOf(SimTime.Now);
                    return (onHers ? "Hers" : "Yours") + " | " + says.Text + " | in " + Budget.Money(Budget.In(book, week)) + ", bills " + Budget.Money(Budget.Bills(book, week))
                        + ", spent " + Budget.Money(Budget.Spent(book, week)) + ", left over " + Budget.Money(Budget.LeftOver(book, week))
                        + " | rows " + removes[0].Count + "/" + removes[1].Count + "/" + removes[2].Count;
                }
            }

            // Pay, a bill, a spend or the aim, in a small box of hers; null adds a new one.
            internal void Edit(string kind, object row)
            {
                using (BudgetEditor editor = new BudgetEditor(kind, row))
                {
                    if (editor.ShowDialog(this) != DialogResult.OK) return;
                    if (editor.Removed) { Remove(row); return; }
                    editor.Apply(Budget.Book);
                    try { Budget.Save(); }
                    catch (Exception caughtOne) { Brain.Log("budget", -1, "budget.json couldn't be saved: " + caughtOne.Message); }
                }
                Refill();
            }

            private static string Count(int value) { return value.ToString("N0", CultureInfo.InvariantCulture); }
            private static string Named(string name, string fallback) { return string.IsNullOrWhiteSpace(name) ? fallback : name.Trim(); }

            internal static string Title(string text)
            {
                text = (text ?? "").Trim();
                return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
            }

            private static string Short(string day)
            {
                DateTime on = Budget.Day(day);
                return on == DateTime.MinValue ? "" : on.ToString("d MMM", CultureInfo.InvariantCulture);
            }

            private static string When(string lead, string day)
            {
                string shown = Short(day);
                return shown.Length == 0 ? "" : lead + shown;
            }
        }

        private sealed class BudgetRow
        {
            internal string Name, Said, Amount, Kind;
            internal bool Into;
            internal object Item;
        }

        // Her own face, as on her call pill, with a no-entry circle over it while she can't see their budget.
        private sealed class HeadSwitch : Control
        {
            internal bool Off = true;

            internal HeadSwitch()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                Cursor = Cursors.Hand;
                // The title bar's band shows round her face.
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float s = Math.Min(Width, Height);
                RectangleF art = new RectangleF(s * 0.08f, s * 0.08f, s * 0.84f, s * 0.84f);
                Bitmap face = Takeover.Face;
                using (GraphicsPath circle = new GraphicsPath())
                {
                    circle.AddEllipse(art);
                    GraphicsState state = g.Save();
                    g.SetClip(circle, CombineMode.Intersect);
                    if (face != null) g.DrawImage(face, art, new RectangleF(face.Width * 0.25f, face.Height * 0.25f, face.Width * 0.525f, face.Height * 0.525f), GraphicsUnit.Pixel);
                    else using (Brush fill = new SolidBrush(Field)) g.FillEllipse(fill, art);
                    g.Restore(state);
                    if (Off) using (Brush shade = new SolidBrush(Color.FromArgb(50, Neon.Well))) g.FillEllipse(shade, art);
                }
                float w = Math.Max(1.5f, s / 13f);
                if (!Off) { using (Pen ring = new Pen(Cyan, w * 0.7f)) g.DrawEllipse(ring, art); return; }
                using (Pen no = new Pen(Hot, w))
                {
                    g.DrawEllipse(no, art);
                    float inset = art.Width * 0.146f;
                    g.DrawLine(no, art.Left + inset, art.Top + inset, art.Right - inset, art.Bottom - inset);
                }
            }
        }

        // The right of the window: this week's figures, the weeks before and where it went, drawn as her panels.
        private sealed class BudgetBoard : Control
        {
            private const int Gap = 14;
            private readonly BudgetSheet sheet;
            private readonly int part;
            private readonly List<KeyValuePair<Rectangle, Action>> hits = new List<KeyValuePair<Rectangle, Action>>();
            internal bool Hers;

            internal BudgetBoard(BudgetSheet owner, int part)
            {
                sheet = owner;
                this.part = part;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                AccessibleName = "Budget";
            }

            private float S { get { return sheet.Z1; } }
            private int Z(float value) { return (int)Math.Round(value * S); }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                Cursor = hits.Exists(hit => hit.Key.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button != MouseButtons.Left) return;
                foreach (KeyValuePair<Rectangle, Action> hit in hits.ToArray()) if (hit.Key.Contains(e.Location)) { hit.Value(); return; }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Ground);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                hits.Clear();
                int full = (int)Math.Round(Height / S), wide = (int)Math.Round(Width / S);
                Rectangle box = new Rectangle(0, 0, wide, full);
                if (Hers) PaintHers(g, box); else PaintYours(g, box);
            }

            private void PaintYours(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                DateTime week = Budget.WeekOf(SimTime.Now);
                double left = Budget.LeftOver(book, week);
                if (part == 1) { Weeks(g, box, book, week); return; }
                if (part == 2) { Went(g, box, Budget.WhereItWent(book, week), "WHERE IT WENT (4 WEEKS)", true); return; }
                Figures(g, box, "THIS WEEK", new[] { "In", "Bills", "Spent", "Left over", "Aim" },
                    new[] { Budget.Money(Budget.In(book, week)), Budget.Money(Budget.Bills(book, week)), Budget.Money(Budget.Spent(book, week)), Budget.Money(left), book.Aim > 0 ? Budget.Money(book.Aim) : "-" },
                    new[] { Cyan, Hot, Hot, left < 0 ? Hot : Neon.Amber, White }, 4, delegate { sheet.Edit("aim", null); });
            }

            private void PaintHers(Graphics g, Rectangle box)
            {
                CapriBudget hers = HerBudget.Now();
                Rectangle now = box, saving = box, went = box;
                if (hers == null)
                {
                    Box(g, box, null);
                    if (part == 0) Write(g, "Neoni isn't running", Type(11f * S, true), Faint, box, true);
                    return;
                }
                string unit = " " + (hers.Unit ?? "points");
                int billed = 0, spent = 0;
                foreach (CapriBudgetLine one in hers.Bills) billed += one.Amount;
                foreach (CapriBudgetLine one in hers.Bought) spent += one.Amount;
                int left = hers.PerWeek - billed - spent;
                if (part == 0) Figures(g, now, "HER WEEK", new[] { "In", "Bills", "Bought", "Left over", "Rainy day" },
                    new[] { Count(hers.PerWeek), Count(billed), Count(spent), Count(left), Count(hers.RainyDay) },
                    new[] { Cyan, Hot, Hot, left < 0 ? Hot : Neon.Amber, White }, -1, null);
                if (part == 2) { HerWeekGoes(g, went, hers); return; }
                if (part != 1) return;
                Box(g, saving, "SAVING FOR");
                Rectangle inside = new Rectangle(saving.X + 14, saving.Y + 10, saving.Width - 28, 30);
                if (string.IsNullOrEmpty(hers.SavingFor) || hers.SavingPrice <= 0) Write(g, "Nothing right now", Type(10f * S), Faint, inside, false);
                else
                {
                    int saved = Math.Min(hers.Pocket, hers.SavingPrice);
                    Write(g, BudgetSheet.Title(hers.SavingFor), Type(10.5f * S, true), White, inside, false);
                    Bar(g, new Rectangle(inside.X, inside.Bottom + 6, inside.Width - 150, 16), saved / (double)hers.SavingPrice, Neon.Amber, Count(saved) + " of " + Count(hers.SavingPrice) + unit);
                }
                Write(g, "Rainy day", Type(10f * S), White, new Rectangle(inside.X, inside.Bottom + 32, 200, 24), false);
                Bar(g, new Rectangle(inside.X, inside.Bottom + 60, inside.Width - 150, 16), hers.RainyDay / (double)Math.Max(1, hers.RainyDay + billed), Cyan, Count(hers.RainyDay) + unit);
            }

            private void HerWeekGoes(Graphics g, Rectangle went, CapriBudget hers)
            {
                List<KeyValuePair<string, double>> kinds = new List<KeyValuePair<string, double>>();
                foreach (CapriBudgetLine one in hers.Bills) kinds.Add(new KeyValuePair<string, double>(BudgetSheet.Title(one.Name), one.Amount));
                kinds.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
                Went(g, went, kinds, "WHERE HER WEEK GOES", false);
            }

            private void Figures(Graphics g, Rectangle box, string heading, string[] names, string[] values, Color[] colours, int clickable, Action click)
            {
                Box(g, box, heading);
                int each = (box.Width - 28) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    Rectangle cell = new Rectangle(box.X + 14 + each * i, box.Y + 28, each - 8, 70);
                    Write(g, names[i], Type(9f * S), Faint, new Rectangle(cell.X, cell.Y, cell.Width, 18), false);
                    Write(g, values[i], Display(20f * S), colours[i], new Rectangle(cell.X, cell.Y + 20, cell.Width, 40), false);
                    if (i == clickable && click != null) hits.Add(new KeyValuePair<Rectangle, Action>(Scaled(cell), click));
                }
            }

            // Six weeks to this one: what came in beside bills with spending on top.
            private void Weeks(Graphics g, Rectangle box, BudgetBook book, DateTime week)
            {
                Box(g, box, "WEEK BY WEEK");
                string[] keys = { "In", "Bills", "Spending" };
                Color[] keyColours = { Cyan, Hot, Neon.Amber };
                for (int i = 0; i < keys.Length; i++)
                {
                    Rectangle swatch = new Rectangle(box.Right - 270 + i * 86, box.Y + 11, 10, 10);
                    using (Brush b = new SolidBrush(keyColours[i])) g.FillRectangle(b, Scaled(swatch));
                    Write(g, keys[i], Type(8f * S), Faint, new Rectangle(swatch.Right + 6, box.Y + 6, 70, 18), false);
                }
                double[] ins = new double[6], outs = new double[6], spends = new double[6];
                double most = 1;
                for (int i = 0; i < 6; i++)
                {
                    DateTime at = week.AddDays(-7 * (5 - i));
                    ins[i] = Budget.In(book, at);
                    outs[i] = Budget.Bills(book, at);
                    spends[i] = Budget.Spent(book, at);
                    most = Math.Max(most, Math.Max(ins[i], outs[i] + spends[i]));
                }
                double step = Nice(most / 4), top = step * 4;
                Rectangle plot = new Rectangle(box.X + 58, box.Y + 30, box.Width - 76, box.Height - 56);
                using (Pen rule = new Pen(Rule))
                    for (int i = 0; i <= 4; i++)
                    {
                        int y = plot.Bottom - (int)(plot.Height * i / 4.0);
                        g.DrawLine(rule, Z(plot.X), Z(y), Z(plot.Right), Z(y));
                        Write(g, Budget.Money(step * i), Type(7.5f * S), Faint, new Rectangle(box.X + 6, y - 9, 50, 18), false);
                    }
                int slot = plot.Width / 6, bar = Math.Max(6, slot / 3);
                for (int i = 0; i < 6; i++)
                {
                    int x = plot.X + slot * i + (slot - bar * 2 - 4) / 2;
                    Column(g, x, plot, ins[i] / top, 0, bar, Cyan);
                    Column(g, x + bar + 4, plot, outs[i] / top, 0, bar, Hot);
                    Column(g, x + bar + 4, plot, spends[i] / top, outs[i] / top, bar, Neon.Amber);
                    Write(g, week.AddDays(-7 * (5 - i)).ToString("d MMM", CultureInfo.InvariantCulture), Type(7.5f * S), Faint, new Rectangle(plot.X + slot * i, plot.Bottom + 6, slot, 18), true);
                }
            }

            private void Column(Graphics g, int x, Rectangle plot, double share, double under, int wide, Color colour)
            {
                if (share <= 0) return;
                int bottom = plot.Bottom - (int)(plot.Height * under), tall = (int)Math.Round(plot.Height * Math.Min(1, share));
                using (Brush fill = new SolidBrush(colour)) g.FillRectangle(fill, Scaled(new Rectangle(x, bottom - tall, wide, tall)));
            }

            // A bar a kind, longest first, with its amount after it.
            private void Went(Graphics g, Rectangle box, List<KeyValuePair<string, double>> kinds, string heading, bool money)
            {
                Box(g, box, heading);
                Color[] colours = { Rose, Cyan, Neon.Amber, Faint, Hot, Neon.Points };
                double most = 1;
                foreach (KeyValuePair<string, double> kind in kinds) most = Math.Max(most, kind.Value);
                int y = box.Y + 14;
                for (int i = 0; i < kinds.Count && y + 24 <= box.Bottom - 6; i++, y += 32)
                {
                    Write(g, BudgetSheet.Title(kinds[i].Key), Type(9.5f * S), White, new Rectangle(box.X + 14, y, 120, 22), false);
                    Bar(g, new Rectangle(box.X + 140, y + 4, box.Width - 260, 14), kinds[i].Value / most, colours[i % colours.Length], money ? Budget.Money(kinds[i].Value) : Count((int)kinds[i].Value));
                }
                if (kinds.Count == 0) Write(g, "Nothing yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false);
            }

            private void Bar(Graphics g, Rectangle at, double share, Color colour, string said)
            {
                int filled = Math.Max(4, (int)Math.Round(at.Width * Math.Max(0, Math.Min(1, share))));
                using (Brush fill = new SolidBrush(colour)) g.FillRectangle(fill, Scaled(new Rectangle(at.X, at.Y, filled, at.Height)));
                Write(g, said, Type(9f * S, true), White, new Rectangle(at.X + filled + 8, at.Y - 3, 110, 20), false);
            }

            // A panel as her lists are framed: her edge colour round it, its heading as her headings are.
            private void Box(Graphics g, Rectangle box, string heading)
            {
                using (Pen edge = new Pen(Edge)) g.DrawRectangle(edge, Scaled(new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1)));
            }

            private void Write(Graphics g, string text, Font font, Color colour, Rectangle at, bool centred)
            {
                using (font)
                using (Brush ink = new SolidBrush(colour))
                using (StringFormat format = new StringFormat { Alignment = centred ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(text ?? "", font, ink, Scaled(at), format);
            }

            private Rectangle Scaled(Rectangle r) { return new Rectangle(Z(r.X), Z(r.Y), Z(r.Width), Z(r.Height)); }

            private static string Count(int value) { return value.ToString("N0", CultureInfo.InvariantCulture); }

            private static double Nice(double rough)
            {
                if (rough <= 0) return 1;
                double power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
                foreach (double step in new[] { 1, 2, 2.5, 5, 10 }) if (step * power >= rough) return step * power;
                return 10 * power;
            }
        }

        // One pay, bill or spend, or the aim: its fields in rows, Save, Remove for one already there, and Close.
        private sealed class BudgetEditor : Form, LookWindow
        {
            private readonly string kind;
            private readonly object row;
            private readonly TextBox name, from, ended, note;
            private readonly NumericUpDown amount;
            private readonly ComboBox often, sort;
            private readonly Label status;
            internal bool Removed;

            internal BudgetEditor(string kind, object row)
            {
                this.kind = kind;
                this.row = row;
                Text = kind == "pay" ? "Pay" : kind == "bill" ? "Bill" : kind == "spend" ? "Spending" : "Aim";
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = MinimizeBox = false;
                BackColor = Ground;
                ForeColor = White;
                Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                List<Control> made = new List<Control>();
                int y = 16;
                Func<string, Control, Control> line = delegate(string label, Control field)
                {
                    made.Add(new Label { Text = label, Bounds = new Rectangle(16, y + 2, 140, 24) });
                    field.Bounds = new Rectangle(164, y, 240, 26);
                    made.Add(field);
                    y += 36;
                    return field;
                };
                BudgetPay pay = row as BudgetPay;
                BudgetBill bill = row as BudgetBill;
                BudgetSpend spend = row as BudgetSpend;
                string today = Budget.DayText(SimTime.Now);
                if (kind == "pay" || kind == "bill")
                    name = (TextBox)line("Name", Field(pay != null ? pay.Name : bill != null ? bill.Name : ""));
                double was = pay != null ? pay.Amount : bill != null ? bill.Amount : spend != null ? spend.Amount : kind == "aim" ? Budget.Book.Aim : 0;
                amount = (NumericUpDown)line(kind == "aim" ? "Left over to aim for" : "Amount", new NumericUpDown { Minimum = 0, Maximum = 100000000, DecimalPlaces = 2, Value = (decimal)Math.Max(0, Math.Min(100000000, was)), BackColor = Neon.Field, ForeColor = White, AccessibleName = "Amount" });
                if (kind == "pay" || kind == "bill")
                {
                    often = (ComboBox)line("How often", Pick(kind == "pay" ? Budget.Often : Budget.BillOften, pay != null ? pay.Often : bill != null ? bill.Often : kind == "pay" ? "weekly" : "monthly", false));
                    from = (TextBox)line(kind == "pay" ? "From (or on)" : "From", Field(pay != null ? pay.From : bill != null ? bill.From : today));
                }
                if (kind == "bill") ended = (TextBox)line("Ended", Field(bill != null ? bill.Ended : ""));
                if (kind == "spend")
                {
                    sort = (ComboBox)line("Kind", Pick(Budget.Kinds, spend != null ? spend.Kind : "food", true));
                    from = (TextBox)line("Date", Field(spend != null ? spend.Date : today));
                    note = (TextBox)line("Note", Field(spend != null ? spend.Note : ""));
                }
                status = new Label { Text = "", Bounds = new Rectangle(16, y, 388, 24), ForeColor = Faint };
                made.Add(status);
                y += 32;
                Button save = DialogButton("Save", 16, y, 96, Cyan);
                Button close = DialogButton("Close", 308, y, 96, Edge);
                save.Click += delegate { if (Check()) { DialogResult = DialogResult.OK; Close(); } };
                close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                made.Add(save);
                made.Add(close);
                if (row != null)
                {
                    Button remove = DialogButton("Remove", 120, y, 112, Hot);
                    remove.Click += delegate { Removed = true; DialogResult = DialogResult.OK; Close(); };
                    made.Add(remove);
                }
                AcceptButton = save;
                CancelButton = close;
                ClientSize = new Size(420, y + 46);
                Controls.AddRange(made.ToArray());
            }

            private static TextBox Field(string text) { return new TextBox { Text = text ?? "", BackColor = Neon.Field, ForeColor = White, BorderStyle = BorderStyle.FixedSingle }; }

            private static ComboBox Pick(string[] choices, string chosen, bool open)
            {
                ComboBox box = new ComboBox { DropDownStyle = open ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList, BackColor = Neon.Field, ForeColor = White, FlatStyle = FlatStyle.Flat };
                box.Items.AddRange(choices);
                if (open) box.Text = chosen ?? "";
                else box.SelectedIndex = Math.Max(0, Array.IndexOf(choices, chosen));
                return box;
            }

            // Dates as year-month-day; Ended may be left empty for a bill still running.
            private bool Check()
            {
                foreach (TextBox day in new[] { from, ended })
                {
                    if (day == null || (day == ended && day.Text.Trim().Length == 0)) continue;
                    if (Budget.Day(day.Text.Trim()) == DateTime.MinValue) { status.Text = "Dates are written 2026-12-01."; status.ForeColor = Hot; day.Focus(); return false; }
                }
                if (sort != null && sort.Text.Trim().Length == 0) { status.Text = "A kind, like food or fun."; status.ForeColor = Hot; return false; }
                return true;
            }

            internal void Apply(BudgetBook book)
            {
                double value = (double)amount.Value;
                if (kind == "aim") { book.Aim = value; return; }
                if (kind == "pay")
                {
                    BudgetPay pay = row as BudgetPay ?? new BudgetPay();
                    pay.Name = name.Text.Trim();
                    pay.Amount = value;
                    pay.Often = (string)often.SelectedItem;
                    pay.From = from.Text.Trim();
                    if (row == null) book.Pay.Add(pay);
                    return;
                }
                if (kind == "bill")
                {
                    BudgetBill bill = row as BudgetBill ?? new BudgetBill();
                    bill.Name = name.Text.Trim();
                    bill.Amount = value;
                    bill.Often = (string)often.SelectedItem;
                    bill.From = from.Text.Trim();
                    bill.Ended = ended.Text.Trim().Length == 0 ? null : ended.Text.Trim();
                    if (row == null) book.Bills.Add(bill);
                    return;
                }
                BudgetSpend spend = row as BudgetSpend ?? new BudgetSpend();
                spend.Amount = value;
                spend.Kind = sort.Text.Trim().ToLowerInvariant();
                spend.Date = from.Text.Trim();
                spend.Note = note.Text.Trim().Length == 0 ? null : note.Text.Trim();
                if (row == null) book.Spending.Add(spend);
            }
        }
    }
}
