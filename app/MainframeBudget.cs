using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DesktopNeon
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

        // Her Budget window on the Hers tab, as a mod that keeps her budget opens it.
        internal void OpenHerBudget() { OpenBudget(); BudgetTab(true); }
        internal void BudgetSaving() { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.ShowTab(BudgetSheet.SavingTab); }
        internal void BudgetShow(int tab) { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.ShowTab(tab); }
        internal void BudgetMonths(bool months) { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.ShowMonths(months); }
        internal void BudgetHead() { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.FlipHead(); }
        internal string BudgetCrowded { get { return budgetSheet == null || budgetSheet.IsDisposed ? null : budgetSheet.Crowded(); } }
#if CHECKS
        internal static void CheckBudgetAxis(List<string> wrong)
        {
            foreach (double rough in new[] { 0, .05, .25, .5, 1, 2.5, 20, 24, 2000 })
            {
                double step = BudgetBoard.Nice(rough);
                if (step < rough) wrong.Add("budget axis below range " + rough);
                HashSet<string> labels = new HashSet<string>();
                for (int i = -2; i <= 4; i++)
                    if (!labels.Add(Budget.Money(step * i))) wrong.Add("repeated budget tick for " + rough);
            }
        }

        internal bool BudgetLists(string name) { return budgetSheet != null && !budgetSheet.IsDisposed && budgetSheet.Lists(name); }
#endif
        internal void BudgetPicture(string path) { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.Picture(path); }
        internal void CloseBudget() { if (budgetSheet != null && !budgetSheet.IsDisposed) budgetSheet.Close(); }
        internal bool BudgetRemove(string list, int row) { return budgetSheet != null && !budgetSheet.IsDisposed && budgetSheet.PressRemove(list, row); }

        private sealed class BudgetSheet : ModSheet
        {
            internal const int Wide = 980, Tall = 640, ListLeft = 28, ListWide = 344, RowTall = 44;
            // Each list down the left: its heading's top and its list's top and height; its keys sit under it, off the band.
            private static readonly string[] Names = { "PAY", "BILLS", "SPENDING THIS WEEK" };
            private static readonly int[] HeadTops = { 92, 266, 440 }, ListTops = { 124, 298, 472 }, ListTalls = { 96, 96, 112 };
            private const int KeysUnder = 8;
            // The right: this week's figures, the weeks before and where it went, under headings at the lists' heights.
            private static readonly string[] Rights = { "THIS WEEK", "WEEK BY WEEK", "WHERE IT WENT (4 WEEKS)" };
            internal const int BoardLeft = ListLeft + ListWide + 28;
            private readonly Head[] rightHeads = new Head[3];
            private readonly Key[] tabKeys = new Key[6];
            private readonly Key weeksKey, monthsKey;
            // The tabs in their order: Yours, Plan, Bills, Saving, Accounts, Hers.
            internal const int YoursTab = 0, PlanTab = 1, BillsTab = 2, SavingTab = 3, AccountsTab = 4, HersTab = 5;
            private static readonly string[] TabNames = { "Yours", "Plan", "Bills", "Saving", "Accounts", "Hers" };
            // What each list's Add makes, by tab: null where a list has no Add.
            private static readonly string[][] Adding =
            {
                new[] { "pay", "bill", "spend" }, new[] { "pay", null, "target" }, new[] { null, null, "rule" },
                new[] { "pot", "need", "want" }, new[] { "account", "card", "loan" }, new string[] { null, null, null }
            };
            // Yours' last board: where it went over 4 weeks, or each kind over 6 months.
            internal bool Months;
            private readonly HeadSwitch head;
            private readonly Label weekName;
            // Whether she sees the budget, for the checks; her head on the title line shows it.
            private string says = "";
            private readonly BudgetBoard[] boards = new BudgetBoard[3];
            private readonly Head[] heads = new Head[3];
            private readonly Key[] adds = new Key[3];
            private readonly List<ScrollPanel> lists = new List<ScrollPanel>();
            private readonly SlimBar[] bars = new SlimBar[3];
            private readonly List<Key>[] removes = { new List<Key>(), new List<Key>(), new List<Key>() };
            private int tab;
            private bool onHers { get { return tab == HersTab; } }

            internal BudgetSheet(Mainframe owner, float zoom) : base(owner, zoom, "Budget", "BUDGET >", Wide, Tall)
            {
                ShowInTaskbar = true;
                // Six tabs, then her head, which shows whether she sees the budget, then close.
                for (int i = 0; i < tabKeys.Length; i++) { int which = i; tabKeys[i] = Make(TabNames[i], 190 + i * 94, 17, 92, 24, delegate { ShowTab(which); }); }
                head = new HeadSwitch { Bounds = Box(Wide - 54 - TitleKeysGap - 42, 9, 42, 42), AccessibleName = "Let " + Brain.HerName + " see your budget" };
                head.Click += delegate { FlipHead(); };
                Controls.Add(head);
                weekName = Words("", 24, 54, 250, 22, Type(12f * zoom, true), White);
                string[] adding = { "pay", "bill", "spend" };
                for (int i = 0; i < 3; i++)
                {
                    string kind = adding[i];
                    int at = i;
                    // The band runs the width of its list frame; its Add key under the list.
                    // The band starts on its list frame's left edge, clear of the window's frame.
                    heads[i] = Heading(this, Names[i], new Point(Z(ListLeft + 10), Z(HeadTops[i])), Type(10f * zoom, true), White, ListWide + 17);
                    // Its right edge on the list frame's right edge below it (the frame is 4 out from the list and round its bar).
                    adds[i] = Make("Add", ListLeft + ListWide + 13 - 62, ListTops[i] + ListTalls[i] + KeysUnder, 62, 22, delegate { if (Adding[tab][at] != null) Edit(Adding[tab][at], null); });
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
                for (int i = 0; i < 3; i++) rightHeads[i] = Heading(this, Rights[i], new Point(Z(BoardLeft + 24), Z(HeadTops[i])), Type(10f * zoom, true), White, Wide - 34 - BoardLeft);
                // Yours' WHERE IT WENT: 4 weeks or 6 months, under its board as the lists' Add keys are.
                weeksKey = Make("4 weeks", Wide - 24 - 152, ListTops[2] + ListTalls[2] + KeysUnder, 72, 22, delegate { ShowMonths(false); });
                monthsKey = Make("6 months", Wide - 24 - 76, ListTops[2] + ListTalls[2] + KeysUnder, 72, 22, delegate { ShowMonths(true); });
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

            internal void ShowTab(bool showHers) { ShowTab(showHers ? HersTab : YoursTab); }

            internal void ShowTab(int which)
            {
                tab = which;
                for (int i = 0; i < tabKeys.Length; i++)
                {
                    tabKeys[i].Accent = i == which ? Cyan : Rose;
                    tabKeys[i].Status = i == which ? "Shown" : null;
                    tabKeys[i].Invalidate();
                }
                Refill();
            }

            internal void ShowMonths(bool months)
            {
                Months = months;
                Refill();
            }

            // Their head switch: her brain reads the Yours tab only while it's on; Hers she always sees.
            internal void FlipHead()
            {
                Budget.LetHerSee(!Budget.Book.NeonSees);
                Refill();
            }

            internal void Refill()
            {
                bool sees = Budget.Book.NeonSees;
                head.Off = !sees;
                head.Visible = !onHers;
                says = Brain.HerName + (sees ? ": on" : ": off");
                head.AccessibleName = Brain.HerName + (sees ? " sees your budget" : " doesn't see your budget");
                head.Invalidate();
                string week = Budget.WeekOf(SimTime.Now).ToString("d MMM", CultureInfo.InvariantCulture);
                string[] named = { "Week of " + week, "Plan for the week of " + week, "Bills and what repeats", "Savings, needs and wants", "Accounts and debts", "Her week" };
                weekName.Text = named[tab];
                string[][] lefts =
                {
                    Names, new[] { "THIS WEEK'S PAY", "JOBS FOR IT", "TARGETS" }, new[] { "COMING UP", "FOUND REPEATING", "RULES" },
                    new[] { "SAVINGS POTS", "NEEDS", "WANTS" }, new[] { "ACCOUNTS", "CARDS", "LOANS" }, new[] { "HER POCKET", "HER BILLS", "WHAT SHE BOUGHT" }
                };
                for (int i = 0; i < 3; i++)
                {
                    heads[i].Text = lefts[tab][i];
                    heads[i].Invalidate();
                    adds[i].Visible = Adding[tab][i] != null;
                    adds[i].AccessibleName = "Add " + (Adding[tab][i] ?? "");
                }
                string[][] rights =
                {
                    new[] { Rights[0], Rights[1], Months ? "WHERE IT WENT (6 MONTHS)" : Rights[2] }, new[] { "TO PLAN", "EACH KIND THIS WEEK", "WEEKS AHEAD" },
                    new[] { SimTime.Now.ToString("MMMM", CultureInfo.InvariantCulture).ToUpperInvariant(), "", "THIS MONTH" }, new[] { "THE FUND", "THREE MONTHS FIRST", "IN REACH" },
                    new[] { "WHAT YOU HAVE", "PAYOFF LINE", "NET WORTH BY MONTH" }, new[] { "HER WEEK", "SAVING FOR", "WHERE HER WEEK GOES" }
                };
                for (int i = 0; i < 3; i++) { rightHeads[i].Text = rights[tab][i]; rightHeads[i].Invalidate(); }
                // The Bills tab's month takes the right's top two boards as one.
                bool month = tab == BillsTab;
                boards[0].Bounds = Box(BoardLeft + 10, ListTops[0] - 4, Wide - 24 - BoardLeft - 10, (month ? ListTops[1] + ListTalls[1] - ListTops[0] : ListTalls[0]) + 8);
                boards[1].Visible = rightHeads[1].Visible = !month;
                weeksKey.Visible = monthsKey.Visible = tab == YoursTab;
                weeksKey.Accent = Months ? Rose : Cyan;
                monthsKey.Accent = Months ? Cyan : Rose;
                weeksKey.Invalidate();
                monthsKey.Invalidate();
                switch (tab)
                {
                    case PlanTab: FillPlan(); break;
                    case BillsTab: FillBills(); break;
                    case SavingTab: FillSaving(); break;
                    case AccountsTab: FillAccounts(); break;
                    case HersTab: FillHers(); break;
                    default: FillYours(); break;
                }
                foreach (BudgetBoard board in boards) { board.Tab = tab; board.Invalidate(); }
            }

            // Every dollar a job: this week's pay; the jobs it is given (the bills' weekly share, each kind's target, each
            // dated pot's share); the targets themselves, a kind's weekly cap.
            private void FillPlan()
            {
                BudgetBook book = Budget.Book;
                DateTime now = SimTime.Now, week = Budget.WeekOf(now);
                List<BudgetRow> pay = new List<BudgetRow>(), jobs = new List<BudgetRow>(), targets = new List<BudgetRow>();
                foreach (BudgetPay one in book.Pay)
                {
                    if (one.Often == "whenever" && Budget.WeekOf(Budget.Day(one.From)) != week) continue;
                    if (one.Often != "whenever" && Budget.Day(one.From) >= week.AddDays(7)) continue;
                    double share = one.Often == "whenever" ? one.Amount : Budget.Weekly(one.Amount, one.Often);
                    pay.Add(new BudgetRow { Name = Named(one.Name, "Pay"), Said = one.Often == "fortnightly" ? "fortnightly, its week's share" : one.Often == "whenever" ? "this week" : one.Often + (one.Often == "weekly" ? "" : ", its week's share"), Amount = "+" + Budget.Money(share), Into = true, Kind = "pay", Item = one });
                }
                jobs.Add(new BudgetRow { Name = "Bills", Said = "their weekly share, set aside", Amount = "-" + Budget.Money(Budget.Bills(book, week)) });
                foreach (BudgetTarget one in book.Targets)
                {
                    jobs.Add(new BudgetRow { Name = Title(one.Kind ?? "other"), Said = "target " + Budget.Money(one.Amount) + " a week", Amount = Budget.Money(one.Amount), Colour = Neon.Amber, Kind = "target", Item = one, Kept = true });
                    targets.Add(new BudgetRow { Name = Title(one.Kind ?? "other"), Said = "up to " + Budget.Money(one.Amount) + " a week", Amount = Budget.Money(one.Amount), Colour = Neon.Amber, Kind = "target", Item = one });
                }
                foreach (BudgetPot pot in book.Pots)
                {
                    double weekly = Budget.PotWeekly(pot, now);
                    if (weekly <= 0) continue;
                    jobs.Add(new BudgetRow { Name = "Savings: " + Named(pot.Name, "pot"), Said = "pot, " + Budget.Money(pot.Target - pot.Saved) + " to go", Amount = Budget.Money(weekly), Colour = Neon.Amber, Kind = "pot", Item = pot, Kept = true });
                    targets.Add(new BudgetRow { Name = Named(pot.Name, "Pot"), Said = Budget.Money(pot.Target) + " by " + Short(pot.By), Amount = Budget.Money(weekly) + " a week", Colour = Neon.Amber, Kind = "pot", Item = pot, Kept = true });
                }
                Fill(0, pay);
                Fill(1, jobs);
                Fill(2, targets);
            }

            // The bills due over the coming month, spending seen each month that isn't a bill yet, and their rules.
            private void FillBills()
            {
                BudgetBook book = Budget.Book;
                List<BudgetRow> coming = new List<BudgetRow>(), repeating = new List<BudgetRow>(), rules = new List<BudgetRow>();
                foreach (KeyValuePair<DateTime, BudgetBill> one in Budget.ComingUp(book, SimTime.Now))
                    coming.Add(new BudgetRow { Name = Named(one.Value.Name, "Bill"), Said = one.Key.ToString("ddd d MMM", CultureInfo.InvariantCulture) + ", " + one.Value.Often, Amount = "-" + Budget.Money(one.Value.Amount), Kind = "bill", Item = one.Value, Kept = true });
                foreach (BudgetRepeat one in Budget.Repeating(book))
                    repeating.Add(new BudgetRow { Name = Title(one.Name), Said = "monthly, seen " + one.Times + " times", Amount = "-" + Budget.Money(one.Amount), Kind = "repeat", Item = one, First = "Add" });
                foreach (BudgetRule one in book.Rules)
                    rules.Add(new BudgetRow { Name = Named(one.Word, "Rule"), Said = "goes to " + Title(one.Kind ?? "other"), Amount = Budget.Sorted(book, one) + " sorted", Into = true, Kind = "rule", Item = one });
                Fill(0, coming);
                Fill(1, repeating);
                Fill(2, rules);
            }

            // Their accounts, cards and loans: a balance, a debt's rate and payment.
            private void FillAccounts()
            {
                BudgetBook book = Budget.Book;
                List<BudgetRow>[] rows = { new List<BudgetRow>(), new List<BudgetRow>(), new List<BudgetRow>() };
                foreach (BudgetAccount one in book.Accounts)
                {
                    int at = one.Kind == "card" ? 1 : one.Kind == "loan" ? 2 : 0;
                    string said = at == 0 ? (one.Rate > 0 ? one.Rate.ToString("0.##", CultureInfo.InvariantCulture) + "% a year" : "account")
                        : one.Rate.ToString("0.##", CultureInfo.InvariantCulture) + "%, " + Budget.Money(one.Payment) + " a " + (one.Often == "weekly" ? "week" : one.Often == "fortnightly" ? "fortnight" : "month");
                    rows[at].Add(new BudgetRow { Name = Named(one.Name, at == 0 ? "Account" : at == 1 ? "Card" : "Loan"), Said = said, Amount = (at == 0 ? "" : "-") + Budget.Money(one.Balance), Into = at == 0, Kind = one.Kind, Item = one });
                }
                for (int i = 0; i < 3; i++) Fill(i, rows[i]);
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

            // Their fund, then their needs and wants, each with when it is in reach and the price last found for it.
            private void FillSaving()
            {
                BudgetBook book = Budget.Book;
                DateTime now = SimTime.Now;
                List<BudgetRow>[] rows = { new List<BudgetRow>(), new List<BudgetRow>(), new List<BudgetRow>() };
                rows[0].Add(new BudgetRow { Name = "Savings fund", Said = "three months first", Amount = Budget.Money(book.Savings), Into = true, Kind = "savings", Item = book, Kept = true });
                foreach (BudgetPot pot in book.Pots)
                    rows[0].Add(new BudgetRow { Name = Named(pot.Name, "Pot"), Said = pot.Target > 0 ? Budget.Money(pot.Saved) + " of " + Budget.Money(pot.Target) + (Budget.Day(pot.By) == DateTime.MinValue ? "" : " by " + Short(pot.By)) : "no target", Amount = Budget.Money(pot.Saved), Into = pot.Target <= 0, Colour = pot.Target > 0 ? Neon.Amber : Color.Empty, Kind = "pot", Item = pot });
                foreach (BudgetWant one in book.Wants)
                {
                    int weeks = Budget.WeeksUntil(book, one, now);
                    string when = weeks == 0 ? "in reach now" : weeks < 0 ? "not at this pace" : "in " + weeks + " week" + (weeks == 1 ? "" : "s");
                    string found = one.Found > 0 ? ", found " + Budget.Money(one.Found) + (string.IsNullOrEmpty(one.FoundWhere) ? "" : " on " + one.FoundWhere) : "";
                    rows[one.Need ? 1 : 2].Add(new BudgetRow { Name = Named(one.Name, one.Need ? "Need" : "Want"), Said = when + found, Amount = Budget.Money(Budget.PriceOf(one)), Kind = one.Need ? "need" : "want", Item = one });
                }
                for (int i = 0; i < 3; i++) Fill(i, rows[i]);
            }

            private void FillHers()
            {
                NeonBudget mine = HerBudget.Now();
                List<BudgetRow>[] rows = { new List<BudgetRow>(), new List<BudgetRow>(), new List<BudgetRow>() };
                if (mine != null)
                {
                    string unit = " " + (mine.Unit ?? "points");
                    rows[0].Add(new BudgetRow { Name = "Pocket", Said = "hers now", Amount = Count(mine.Pocket) + unit, Into = true });
                    rows[0].Add(new BudgetRow { Name = "Pay", Said = "about a week", Amount = "+" + Count(mine.PerWeek) + unit, Into = true });
                    foreach (NeonBudgetLine one in mine.Earned) rows[0].Add(new BudgetRow { Name = Title(one.Name), Said = "earned this week", Amount = "+" + Count(one.Amount) + unit, Into = true });
                    if (mine.Given > 0) rows[0].Add(new BudgetRow { Name = "From you", Said = "given this week", Amount = "+" + Count(mine.Given) + unit, Into = true });
                    foreach (NeonBudgetLine one in mine.Bills) rows[1].Add(new BudgetRow { Name = Title(one.Name), Said = "this week", Amount = "-" + Count(one.Amount) + unit });
                    if (mine.Owing > 0) rows[1].Add(new BudgetRow { Name = "Owing", Said = "from weeks before", Amount = "-" + Count(mine.Owing) + unit });
                    foreach (NeonBudgetLine one in mine.Bought) rows[2].Add(new BudgetRow { Name = Title(one.Name), Said = "from her pocket", Amount = "-" + Count(one.Amount) + unit });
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
                // A row without keys in a list with them keeps its amount in the same column.
                bool anyKeys = rows.Exists(one => one.Item != null);
                foreach (BudgetRow row in rows)
                {
                    BudgetRow one = row;
                    bool keys = one.Item != null;
                    int amountRight = anyKeys ? 228 : ListWide - 14;
                    Add(list, new Note { Text = one.Name, Font = Held(9.5f * Zoom), ForeColor = White, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 3), Z(amountRight - 90), Z(20)) });
                    Add(list, new Note { Text = one.Said, Font = HeldSmall(), ForeColor = Faint, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 23), Z(amountRight - 90), Z(17)) });
                    Add(list, new Note { Text = one.Amount, Font = Held(9.5f * Zoom, true), ForeColor = one.Colour != Color.Empty ? one.Colour : one.Into ? Cyan : Hot, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(Z(amountRight - 84), Z(y + 10), Z(84), Z(22)) });
                    if (keys)
                    {
                        Key edit = new Key { Text = one.First ?? "Edit", Font = Held(8.5f * Zoom, true), Bounds = new Rectangle(Z(234), Z(y + 10), Z(46), Z(22)), AccessibleName = (one.First ?? "Edit") + ": " + one.Name };
                        edit.Click += delegate { if (one.Item is BudgetRepeat) MakeBill((BudgetRepeat)one.Item); else Edit(one.Kind, one.Item); };
                        Add(list, edit);
                        // A row that can't be removed here still shows its Remove, greyed, so its Edit doesn't stand alone.
                        Key remove = new Key { Text = "Remove", Font = Held(8.5f * Zoom, true), Bounds = new Rectangle(Z(284), Z(y + 10), Z(ListWide - 290), Z(22)), Accent = one.Kept ? Faint : Hot, Enabled = !one.Kept, AccessibleName = "Remove: " + one.Name };
                        if (!one.Kept)
                        {
                            remove.Click += delegate { Remove(one.Item); };
                            removes[at].Add(remove);
                        }
                        Add(list, remove);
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
                if (item is BudgetWant) book.Wants.Remove((BudgetWant)item);
                if (item is BudgetTarget) book.Targets.Remove((BudgetTarget)item);
                if (item is BudgetPot) book.Pots.Remove((BudgetPot)item);
                if (item is BudgetAccount) book.Accounts.Remove((BudgetAccount)item);
                if (item is BudgetRule) book.Rules.Remove((BudgetRule)item);
                // Spending found repeating, turned down: not offered again.
                if (item is BudgetRepeat) book.NotRepeating.Add(((BudgetRepeat)item).Name);
                Budget.NoteWorth(book, SimTime.Now);
                try { Budget.Save(); }
                catch (Exception caughtOne) { Brain.Log("budget", -1, "budget.json couldn't be saved: " + caughtOne.Message); }
                Refill();
            }

            // Spending found repeating made a monthly bill from its last day, at its last amount.
            private void MakeBill(BudgetRepeat one)
            {
                BudgetBook book = Budget.Book;
                book.Bills.Add(new BudgetBill { Name = Title(one.Name), Amount = one.Amount, Often = "monthly", From = one.Last });
                try { Budget.Save(); }
                catch (Exception caughtOne) { Brain.Log("budget", -1, "budget.json couldn't be saved: " + caughtOne.Message); }
                Refill();
            }

            // For checks: a list's row's Remove key pressed, by the kind of row.
            internal bool PressRemove(string list, int row)
            {
                string[][] lists = { new[] { "pay", "bill", "spend" }, new[] { "pay", "job", "target" }, new[] { "coming", "repeat", "rule" }, new[] { "savings", "need", "want" }, new[] { "account", "card", "loan" }, new[] { "", "", "" } };
                int at = Array.IndexOf(lists[tab], list);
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
                    string rows = " | rows " + Rows(0) + "/" + Rows(1) + "/" + Rows(2);
                    if (tab == SavingTab) return "Saving | " + says + " | fund " + Budget.Money(book.Savings) + " of " + Budget.Money(Budget.Floor(book, SimTime.Now))
                        + " | rows " + Rows(0) + "/" + removes[1].Count + "/" + removes[2].Count;
                    if (tab == PlanTab) return "Plan | in " + Budget.Money(Budget.In(book, week)) + ", given " + Budget.Money(Budget.Given(book, SimTime.Now)) + ", to plan " + Budget.Money(Budget.ToPlan(book, SimTime.Now)) + ", weeks ahead " + Budget.WeeksAhead(book, SimTime.Now) + rows;
                    if (tab == BillsTab) return "Bills | due " + Budget.Money(Budget.DueThisMonth(book, SimTime.Now, false)) + ", paid " + Budget.Money(Budget.DueThisMonth(book, SimTime.Now, true)) + rows;
                    if (tab == AccountsTab) return "Accounts | have " + Budget.Money(Budget.Have(book)) + ", owe " + Budget.Money(Budget.Owe(book)) + ", net worth " + Budget.Money(Budget.NetWorth(book)) + rows;
                    return (onHers ? "Hers" : "Yours") + " | " + says + " | in " + Budget.Money(Budget.In(book, week)) + ", bills " + Budget.Money(Budget.Bills(book, week))
                        + ", spent " + Budget.Money(Budget.Spent(book, week)) + ", left over " + Budget.Money(Budget.LeftOver(book, week))
                        + " | rows " + removes[0].Count + "/" + removes[1].Count + "/" + removes[2].Count + (tab == YoursTab && Months ? " | 6 months" : "");
                }
            }

#if CHECKS
            // A row of that name in any of the three lists.
            internal bool Lists(string name)
            {
                foreach (ScrollPanel list in lists) foreach (Control one in list.Controls) if (one is Note && one.Text == name) return true;
                return false;
            }
#endif

            // A list's rows, each with its name, what it is and its amount.
            private int Rows(int at)
            {
                int notes = 0;
                foreach (Control one in lists[at].Controls) if (one is Note) notes++;
                return notes / 3;
            }

            // Pay, a bill, a spend or the aim, in a small box of hers; null adds a new one.
            internal void Edit(string kind, object row)
            {
                using (BudgetEditor editor = new BudgetEditor(kind, row))
                {
                    if (editor.ShowDialog(this) != DialogResult.OK) return;
                    if (editor.Removed) { Remove(row); return; }
                    editor.Apply(Budget.Book);
                    Budget.NoteWorth(Budget.Book, SimTime.Now);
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
            internal string Name, Said, Amount, Kind, First;
            internal bool Into, Kept;
            internal Color Colour = Color.Empty;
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
            internal int Tab;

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
                switch (Tab)
                {
                    case BudgetSheet.PlanTab: PaintPlan(g, box); break;
                    case BudgetSheet.BillsTab: PaintBills(g, box); break;
                    case BudgetSheet.SavingTab: PaintSaving(g, box); break;
                    case BudgetSheet.AccountsTab: PaintAccounts(g, box); break;
                    case BudgetSheet.HersTab: PaintHers(g, box); break;
                    default: PaintYours(g, box); break;
                }
            }

            private void PaintYours(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                DateTime week = Budget.WeekOf(SimTime.Now);
                double left = Budget.LeftOver(book, week);
                if (part == 1) { Weeks(g, box, book, week); return; }
                if (part == 2 && sheet.Months) { ByMonths(g, box, book); return; }
                if (part == 2) { Went(g, box, Budget.WhereItWent(book, week), "WHERE IT WENT (4 WEEKS)", true); return; }
                Figures(g, box, "THIS WEEK", new[] { "In", "Bills", "Spent", "Left over", "Aim" },
                    new[] { Budget.Money(Budget.In(book, week)), Budget.Money(Budget.Bills(book, week)), Budget.Money(Budget.Spent(book, week)), Budget.Money(left), book.Aim > 0 ? Budget.Money(book.Aim) : "-" },
                    new[] { Cyan, Hot, Hot, left < 0 ? Hot : Neon.Amber, White }, 4, delegate { sheet.Edit("aim", null); });
            }

            // Their fund against three months of their expenses, then each need and want toward what it needs.
            private void PaintSaving(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                DateTime now = SimTime.Now;
                double floor = Budget.Floor(book, now), pace = Budget.Pace(book, now), above = book.Savings - floor;
                if (part == 0)
                {
                    Figures(g, box, "THE FUND", new[] { "Saved", "Three months", "Above it", "A week adds" },
                        new[] { Budget.Money(book.Savings), Budget.Money(floor), Budget.Money(above), Budget.Money(pace) },
                        new[] { Cyan, White, above < 0 ? Hot : Neon.Amber, pace < 0 ? Hot : Cyan }, 0, delegate { sheet.Edit("savings", book); });
                    return;
                }
                if (part == 1)
                {
                    Box(g, box, null);
                    Rectangle inside = new Rectangle(box.X + 14, box.Y + 16, box.Width - 28, 24);
                    Write(g, "Three months of bills and usual spending", Type(10f * S), White, inside, false);
                    Bar(g, new Rectangle(inside.X, inside.Bottom + 8, inside.Width - 150, 16), floor <= 0 ? 1 : book.Savings / floor, above < 0 ? Neon.Amber : Cyan, Budget.Money(book.Savings) + " of " + Budget.Money(floor));
                    string reached = above >= 0 ? "Reached" : pace <= 0.5 ? "Not at this pace" : "In " + (int)Math.Ceiling(-above / pace) + " weeks";
                    Write(g, reached, Display(16f * S), above >= 0 ? Cyan : Neon.Amber, new Rectangle(inside.X, inside.Bottom + 40, inside.Width, 34), false);
                    return;
                }
                List<BudgetWant> all = new List<BudgetWant>(book.Wants);
                all.Sort(delegate(BudgetWant a, BudgetWant b)
                {
                    int x = Budget.WeeksUntil(book, a, now), y = Budget.WeeksUntil(book, b, now);
                    return (x < 0 ? int.MaxValue : x).CompareTo(y < 0 ? int.MaxValue : y);
                });
                Box(g, box, null);
                int top = box.Y + 14;
                for (int i = 0; i < all.Count && top + 24 <= box.Bottom - 6; i++, top += 32)
                {
                    BudgetWant one = all[i];
                    int weeks = Budget.WeeksUntil(book, one, now);
                    Write(g, BudgetSheet.Title(one.Name ?? ""), Type(9.5f * S), White, new Rectangle(box.X + 14, top, 120, 22), false);
                    Bar(g, new Rectangle(box.X + 140, top + 4, box.Width - 260, 14), book.Savings / Math.Max(1, Budget.Needed(book, one, now)), one.Need ? Cyan : Rose,
                        weeks == 0 ? "Now" : weeks < 0 ? "-" : weeks + (weeks == 1 ? " week" : " weeks"));
                }
                foreach (BudgetPot pot in book.Pots)
                {
                    if (pot.Target <= 0 || top + 24 > box.Bottom - 6) continue;
                    double weekly = Budget.PotWeekly(pot, now);
                    DateTime by = Budget.Day(pot.By);
                    string said = pot.Saved >= pot.Target ? "Reached" : by == DateTime.MinValue ? Budget.Money(pot.Target - pot.Saved) + " to go" : by.ToString("MMMM", CultureInfo.InvariantCulture) + ", " + Budget.Money(weekly) + " a week";
                    Write(g, BudgetSheet.Title(pot.Name ?? ""), Type(9.5f * S), White, new Rectangle(box.X + 14, top, 120, 22), false);
                    Bar(g, new Rectangle(box.X + 140, top + 4, box.Width - 260, 14), pot.Saved / pot.Target, Neon.Amber, said);
                    top += 32;
                }
                if (all.Count == 0 && !book.Pots.Exists(pot => pot.Target > 0)) Write(g, "Nothing yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false);
            }

            // Each kind over the last six months, a small bar a month, and its monthly average.
            private void ByMonths(Graphics g, Rectangle box, BudgetBook book)
            {
                Box(g, box, null);
                List<KeyValuePair<string, double[]>> kinds = Budget.ByMonth(book, SimTime.Now, 6);
                Color[] colours = { Rose, Cyan, Neon.Amber, Faint };
                double most = 1;
                foreach (KeyValuePair<string, double[]> kind in kinds) foreach (double v in kind.Value) most = Math.Max(most, v);
                int rows = Math.Min(3, kinds.Count), slot = (box.Width - 280) / 6;
                for (int i = 0; i < rows; i++)
                {
                    int y = box.Y + 8 + i * 36;
                    Write(g, BudgetSheet.Title(kinds[i].Key), Type(9.5f * S), White, new Rectangle(box.X + 14, y + 8, 120, 22), false);
                    double sum = 0;
                    for (int k = 0; k < 6; k++)
                    {
                        sum += kinds[i].Value[k];
                        int tall = (int)Math.Round(26 * kinds[i].Value[k] / most);
                        if (tall > 0) using (Brush fill = new SolidBrush(colours[i % colours.Length])) g.FillRectangle(fill, Scaled(new Rectangle(box.X + 140 + k * slot, y + 28 - tall, slot - 14, tall)));
                    }
                    Write(g, Budget.Money(sum / 6) + " a month", Type(9f * S, true), White, new Rectangle(box.X + 140 + 6 * slot + 4, y + 8, 120, 22), false);
                }
                for (int k = 0; k < 6 && rows > 0; k++)
                    Write(g, SimTime.Now.AddMonths(k - 5).ToString("MMM", CultureInfo.InvariantCulture), Type(8f * S, true), White, new Rectangle(box.X + 140 + k * slot, box.Bottom - 24, slot - 14, 18), true);
                if (kinds.Count == 0) Write(g, "Nothing yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false);
            }

            // To plan, each kind against its target, and how long their money would last.
            private void PaintPlan(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                DateTime now = SimTime.Now, week = Budget.WeekOf(now);
                if (part == 0)
                {
                    double left = Budget.ToPlan(book, now);
                    Figures(g, box, "TO PLAN", new[] { "In this week", "Given jobs", "To plan" }, new[] { Budget.Money(Budget.In(book, week)), Budget.Money(Budget.Given(book, now)), Budget.Money(left) },
                        new[] { Cyan, White, left < 0 ? Hot : Neon.Amber }, -1, null);
                    return;
                }
                Box(g, box, null);
                if (part == 1)
                {
                    int y = box.Y + 14;
                    foreach (BudgetTarget one in book.Targets)
                    {
                        if (y + 24 > box.Bottom - 6) break;
                        double spent = Budget.SpentOn(book, week, one.Kind);
                        Write(g, BudgetSheet.Title(one.Kind ?? "other"), Type(9.5f * S), White, new Rectangle(box.X + 14, y, 120, 22), false);
                        using (Brush under = new SolidBrush(Field)) g.FillRectangle(under, Scaled(new Rectangle(box.X + 140, y + 4, box.Width - 260, 14)));
                        Bar(g, new Rectangle(box.X + 140, y + 4, box.Width - 260, 14), one.Amount <= 0 ? 1 : spent / one.Amount, spent > one.Amount ? Hot : Cyan, Budget.Money(spent) + " of " + Budget.Money(one.Amount), box.X + box.Width - 112);
                        y += 32;
                    }
                    if (book.Targets.Count == 0) Write(g, "No targets yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false);
                    return;
                }
                int weeks = Budget.WeeksAhead(book, now);
                Write(g, "Your money would last", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 170, 22), false);
                Write(g, weeks < 0 ? "-" : weeks + (weeks == 1 ? " week" : " weeks"), Display(20f * S), weeks < 4 ? Hot : Neon.Amber, new Rectangle(box.X + 14, box.Y + 36, 170, 40), false);
                Write(g, "at your usual week out, with no pay coming in", Type(9f * S), Faint, new Rectangle(box.X + 190, box.Y + 14, box.Width - 204, 22), false);
            }

            // The month's calendar with each day's bills, and the month's figures.
            private void PaintBills(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                DateTime now = SimTime.Now;
                if (part == 2)
                {
                    double due = Budget.DueThisMonth(book, now, false), paid = Budget.DueThisMonth(book, now, true);
                    Figures(g, box, "THIS MONTH", new[] { "Due this month", "Paid", "To come", "Set aside" }, new[] { Budget.Money(due), Budget.Money(paid), Budget.Money(due - paid), Budget.Money(Budget.SetAside(book, now)) },
                        new[] { Hot, White, Neon.Amber, Cyan }, -1, null);
                    return;
                }
                if (part != 0) return;
                Box(g, box, null);
                Dictionary<int, double> byDay = new Dictionary<int, double>();
                foreach (BudgetBill bill in book.Bills)
                    foreach (DateTime day in Budget.DueIn(bill, now.Year, now.Month)) { double had; byDay.TryGetValue(day.Day, out had); byDay[day.Day] = had + bill.Amount; }
                string[] days = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
                int cw = (box.Width - 24) / 7, top = box.Y + 26;
                DateTime first = new DateTime(now.Year, now.Month, 1);
                int lead = ((int)first.DayOfWeek + 6) % 7, count = DateTime.DaysInMonth(now.Year, now.Month), weeks = (lead + count + 6) / 7;
                int ch = Math.Max(30, (box.Bottom - 8 - top) / Math.Max(1, weeks));
                for (int i = 0; i < 7; i++) Write(g, days[i], Type(8f * S, true), Faint, new Rectangle(box.X + 12 + i * cw + 4, box.Y + 6, cw, 18), false);
                for (int n = 1; n <= count; n++)
                {
                    int at = lead + n - 1, x = box.X + 12 + (at % 7) * cw, y = top + (at / 7) * ch;
                    Rectangle cell = new Rectangle(x, y, cw - 4, ch - 4);
                    using (Brush fill = new SolidBrush(Field)) g.FillRectangle(fill, Scaled(cell));
                    using (Pen edge = new Pen(n == now.Day ? Cyan : Edge)) g.DrawRectangle(edge, Scaled(cell));
                    Write(g, n.ToString(CultureInfo.InvariantCulture), Type(8f * S, true), n < now.Day ? Faint : White, new Rectangle(x + 4, y + 2, cw - 12, 16), false);
                    double owed;
                    if (byDay.TryGetValue(n, out owed)) Write(g, "-" + Budget.Money(owed), Type(8f * S, true), Hot, new Rectangle(x + 4, y + 18, cw - 12, 16), false);
                }
            }

            // What they have, what they owe and net worth; each debt's payoff; net worth month by month.
            private void PaintAccounts(Graphics g, Rectangle box)
            {
                BudgetBook book = Budget.Book;
                if (part == 0)
                {
                    double net = Budget.NetWorth(book);
                    Figures(g, box, "WHAT YOU HAVE", new[] { "Have", "Owe", "Net worth", "A month pays" }, new[] { Budget.Money(Budget.Have(book)), Budget.Money(Budget.Owe(book)), Budget.Money(net), Budget.Money(Budget.MonthlyPays(book)) },
                        new[] { Cyan, Hot, net < 0 ? Hot : Neon.Amber, White }, -1, null);
                    return;
                }
                Box(g, box, null);
                if (part == 1)
                {
                    int y = box.Y + 14;
                    List<BudgetAccount> debts = book.Accounts.FindAll(one => one.Kind != "account");
                    foreach (BudgetAccount one in debts)
                    {
                        if (y + 24 > box.Bottom - 6) break;
                        int months = Budget.MonthsToPay(one);
                        double paid = one.Started > 0 ? 1 - one.Balance / one.Started : 0;
                        Write(g, BudgetSheet.Title(one.Name ?? ""), Type(9.5f * S), White, new Rectangle(box.X + 14, y, 120, 22), false);
                        using (Brush under = new SolidBrush(Field)) g.FillRectangle(under, Scaled(new Rectangle(box.X + 140, y + 4, box.Width - 260, 14)));
                        Bar(g, new Rectangle(box.X + 140, y + 4, box.Width - 260, 14), paid, Cyan, months < 0 ? "Not at this payment" : months == 0 ? "Paid off" : SimTime.Now.AddMonths(months).ToString("MMMM yyyy", CultureInfo.InvariantCulture), box.X + box.Width - 112);
                        y += 32;
                    }
                    if (debts.Count == 0) Write(g, "No cards or loans", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false);
                    return;
                }
                List<BudgetWorth> worth = book.Worth.GetRange(Math.Max(0, book.Worth.Count - 6), Math.Min(6, book.Worth.Count));
                if (worth.Count == 0) { Write(g, "Nothing yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, 200, 22), false); return; }
                double most = 1;
                foreach (BudgetWorth one in worth) most = Math.Max(most, Math.Abs(one.Value));
                double step = Nice(most / 2);
                Rectangle plot = new Rectangle(box.X + 58, box.Y + 12, box.Width - 76, box.Height - 40);
                int zero = plot.Y + plot.Height / 2;
                using (Pen rule = new Pen(Rule))
                    for (int i = -2; i <= 2; i++)
                    {
                        int y = zero - (int)(plot.Height / 4.0 * i);
                        g.DrawLine(rule, Z(plot.X), Z(y), Z(plot.Right), Z(y));
                        Write(g, Budget.Money(step * i), Type(7.5f * S), Faint, new Rectangle(box.X + 4, y - 9, 52, 18), false);
                    }
                int slot = plot.Width / 6;
                for (int i = 0; i < worth.Count; i++)
                {
                    int tall = (int)Math.Round(plot.Height / 2.0 * Math.Min(1, Math.Abs(worth[i].Value) / (step * 2)));
                    int x = plot.X + slot * i + slot / 4;
                    using (Brush fill = new SolidBrush(worth[i].Value < 0 ? Hot : Cyan)) g.FillRectangle(fill, Scaled(new Rectangle(x, worth[i].Value < 0 ? zero : zero - tall, slot / 2, Math.Max(1, tall))));
                    DateTime month;
                    string named = DateTime.TryParseExact(worth[i].Month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out month) ? month.ToString("MMM", CultureInfo.InvariantCulture) : worth[i].Month;
                    Write(g, named, Type(7.5f * S), White, new Rectangle(plot.X + slot * i, plot.Bottom + 6, slot, 18), true);
                }
            }

            private void PaintHers(Graphics g, Rectangle box)
            {
                NeonBudget hers = HerBudget.Now();
                Rectangle now = box, saving = box, went = box;
                if (hers == null)
                {
                    Box(g, box, null);
                    if (part == 0) Write(g, "Neoni isn't running", Type(11f * S, true), Faint, box, true);
                    return;
                }
                string unit = " " + (hers.Unit ?? "points");
                int billed = 0, spent = 0, earned = 0;
                foreach (NeonBudgetLine one in hers.Bills) billed += one.Amount;
                foreach (NeonBudgetLine one in hers.Bought) spent += one.Amount;
                foreach (NeonBudgetLine one in hers.Earned) earned += one.Amount;
                // In: her pay for your time, what her work earned and what you gave her this week.
                int left = hers.PerWeek + earned + hers.Given - billed - spent;
                if (part == 0) Figures(g, now, "HER WEEK", new[] { "In", "Bills", "Bought", "Left over", "Rainy day" },
                    new[] { Count(hers.PerWeek + earned + hers.Given), Count(billed), Count(spent), Count(left), Count(hers.RainyDay) },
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

            private void HerWeekGoes(Graphics g, Rectangle went, NeonBudget hers)
            {
                List<KeyValuePair<string, double>> kinds = new List<KeyValuePair<string, double>>();
                foreach (NeonBudgetLine one in hers.Bills) kinds.Add(new KeyValuePair<string, double>(BudgetSheet.Title(one.Name), one.Amount));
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

            private void Bar(Graphics g, Rectangle at, double share, Color colour, string said) { Bar(g, at, share, colour, said, -1); }

            // A bar filled to its share, its words after the fill, or at saidAt when given (a bar with its own track).
            private void Bar(Graphics g, Rectangle at, double share, Color colour, string said, int saidAt)
            {
                int filled = Math.Max(4, (int)Math.Round(at.Width * Math.Max(0, Math.Min(1, share))));
                using (Brush fill = new SolidBrush(colour)) g.FillRectangle(fill, Scaled(new Rectangle(at.X, at.Y, filled, at.Height)));
                Write(g, said, Type(9f * S, true), White, new Rectangle(saidAt >= 0 ? saidAt : at.X + filled + 8, at.Y - 3, saidAt >= 0 ? 110 : 170, 20), false);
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

            internal static double Nice(double rough)
            {
                // The axis uses whole dollars. Fractional ticks round to repeated labels.
                if (rough <= 1) return 1;
                double power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
                foreach (double step in new[] { 1, 2, 2.5, 5, 10 })
                    if (step * power >= rough && step * power == Math.Floor(step * power)) return step * power;
                return 10 * power;
            }
        }

        // One pay, bill or spend, or the aim: its fields in rows, Save, Remove for one already there, and Close.
        private sealed class BudgetEditor : FramedWindow
        {
            private readonly string kind;
            private readonly object row;
            private TextBox name, from, ended, note;
            private NumericUpDown amount;
            private ComboBox often, sort;
            private Label status;
            internal bool Removed;

            internal BudgetEditor(string kind, object row)
            {
                this.kind = kind;
                this.row = row;
                Text = kind == "pay" ? "Pay" : kind == "bill" ? "Bill" : kind == "spend" ? "Spending" : kind == "savings" ? "Savings" : kind == "need" ? "Need" : kind == "want" ? "Want"
                    : kind == "target" ? "Target" : kind == "pot" ? "Savings pot" : kind == "account" ? "Account" : kind == "card" ? "Card" : kind == "loan" ? "Loan" : kind == "rule" ? "Rule" : "Aim";
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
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
                BudgetWant wanted = row as BudgetWant;
                string today = Budget.DayText(SimTime.Now);
                if (kind == "target" || kind == "pot" || kind == "account" || kind == "card" || kind == "loan" || kind == "rule")
                {
                    BuildMore(line, today);
                    FinishUp(made, y);
                    return;
                }
                if (kind == "pay" || kind == "bill" || kind == "need" || kind == "want")
                    name = (TextBox)line("Name", Field(pay != null ? pay.Name : bill != null ? bill.Name : wanted != null ? wanted.Name : ""));
                double was = pay != null ? pay.Amount : bill != null ? bill.Amount : spend != null ? spend.Amount : wanted != null ? wanted.Price
                    : kind == "aim" ? Budget.Book.Aim : kind == "savings" ? Budget.Book.Savings : 0;
                amount = (NumericUpDown)line(kind == "aim" ? "Left over to aim for" : kind == "savings" ? "Saved now" : kind == "need" || kind == "want" ? "Price" : "Amount", new NumericUpDown { Minimum = 0, Maximum = 100000000, DecimalPlaces = 2, Value = (decimal)Math.Max(0, Math.Min(100000000, was)), BackColor = Neon.Field, ForeColor = White, AccessibleName = "Amount" });
                if (kind == "pay" || kind == "bill")
                {
                    often = (ComboBox)line("How often", Pick(kind == "pay" ? Budget.Often : Budget.BillOften, pay != null ? pay.Often : bill != null ? bill.Often : kind == "pay" ? "weekly" : "monthly", false));
                    from = (TextBox)line(kind == "pay" ? "From (or on)" : "From", Field(pay != null ? pay.From : bill != null ? bill.From : today));
                }
                if (kind == "bill") ended = (TextBox)line("Ended", Field(bill != null ? bill.Ended : ""));
                if (kind == "spend")
                {
                    // A new one's kind left empty takes its rule's from its note.
                    sort = (ComboBox)line("Kind", Pick(Budget.Kinds, spend != null ? spend.Kind : Budget.Book.Rules.Count > 0 ? "" : "food", true));
                    from = (TextBox)line("Date", Field(spend != null ? spend.Date : today));
                    note = (TextBox)line("Note", Field(spend != null ? spend.Note : ""));
                }
                FinishUp(made, y);
            }

            private NumericUpDown rate, payment;
            private TextBox word;

            // The rows of a target, pot, account, card, loan or rule.
            private void BuildMore(Func<string, Control, Control> line, string today)
            {
                BudgetTarget target = row as BudgetTarget;
                BudgetPot pot = row as BudgetPot;
                BudgetAccount account = row as BudgetAccount;
                BudgetRule rule = row as BudgetRule;
                Func<double, NumericUpDown> number = delegate(double value) { return new NumericUpDown { Minimum = 0, Maximum = 100000000, DecimalPlaces = 2, Value = (decimal)Math.Max(0, Math.Min(100000000, value)), BackColor = Neon.Field, ForeColor = White }; };
                if (kind == "target")
                {
                    sort = (ComboBox)line("Kind", Pick(Budget.Kinds, target != null ? target.Kind : "food", true));
                    amount = (NumericUpDown)line("Up to, a week", number(target != null ? target.Amount : 0));
                    return;
                }
                if (kind == "rule")
                {
                    word = (TextBox)line("A word in the note", Field(rule != null ? rule.Word : ""));
                    sort = (ComboBox)line("Goes to", Pick(Budget.Kinds, rule != null ? rule.Kind : "food", true));
                    return;
                }
                name = (TextBox)line("Name", Field(pot != null ? pot.Name : account != null ? account.Name : ""));
                if (kind == "pot")
                {
                    amount = (NumericUpDown)line("Saved", number(pot != null ? pot.Saved : 0));
                    payment = (NumericUpDown)line("Target", number(pot != null ? pot.Target : 0));
                    from = (TextBox)line("By", Field(pot != null ? pot.By : ""));
                    return;
                }
                amount = (NumericUpDown)line(kind == "account" ? "Balance" : "Owed", number(account != null ? account.Balance : 0));
                rate = (NumericUpDown)line(kind == "account" ? "Interest, % a year" : "Rate, % a year", number(account != null ? account.Rate : 0));
                if (kind == "account") return;
                payment = (NumericUpDown)line("Payment", number(account != null ? account.Payment : 0));
                often = (ComboBox)line("How often", Pick(new[] { "weekly", "fortnightly", "monthly" }, account != null ? account.Often : "monthly", false));
            }

            private void FinishUp(List<Control> made, int y)
            {
                status = new Label { Text = "", Bounds = new Rectangle(16, y, 388, 24), ForeColor = Faint };
                made.Add(status);
                y += 32;
                Button save = DialogButton("Save", 16, y, 96, Cyan);
                Button close = DialogButton("Close", 308, y, 96, Edge);
                save.Click += delegate { if (Check()) { DialogResult = DialogResult.OK; Close(); } };
                close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                made.Add(save);
                made.Add(close);
                if (row != null && kind != "savings")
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
                if (word != null && word.Text.Trim().Length == 0) { status.Text = "A word, like Woolworths."; status.ForeColor = Hot; word.Focus(); return false; }
                foreach (TextBox day in new[] { from, ended })
                {
                    if (day == null || ((day == ended || kind == "pot") && day.Text.Trim().Length == 0)) continue;
                    if (Budget.Day(day.Text.Trim()) == DateTime.MinValue) { status.Text = "Dates are written 2026-12-01."; status.ForeColor = Hot; day.Focus(); return false; }
                }
                // A new spending with no kind takes its rule's, when its note fits one.
                if (sort != null && sort.Text.Trim().Length == 0 && !(kind == "spend" && note != null && Budget.RuleKind(Budget.Book, note.Text) != null)) { status.Text = "A kind, like food or fun."; status.ForeColor = Hot; return false; }
                return true;
            }

            internal void Apply(BudgetBook book)
            {
                double value = (double)amount.Value;
                if (kind == "aim") { book.Aim = value; return; }
                if (kind == "savings") { book.Savings = value; return; }
                if (kind == "target")
                {
                    BudgetTarget one = row as BudgetTarget ?? new BudgetTarget();
                    one.Kind = sort.Text.Trim().ToLowerInvariant();
                    one.Amount = value;
                    if (row == null) book.Targets.Add(one);
                    return;
                }
                if (kind == "rule")
                {
                    BudgetRule one = row as BudgetRule ?? new BudgetRule();
                    one.Word = word.Text.Trim();
                    one.Kind = sort.Text.Trim().ToLowerInvariant();
                    if (row == null) book.Rules.Add(one);
                    return;
                }
                if (kind == "pot")
                {
                    BudgetPot one = row as BudgetPot ?? new BudgetPot();
                    one.Name = name.Text.Trim();
                    one.Saved = value;
                    one.Target = (double)payment.Value;
                    one.By = from.Text.Trim().Length == 0 ? null : from.Text.Trim();
                    if (row == null) book.Pots.Add(one);
                    return;
                }
                if (kind == "account" || kind == "card" || kind == "loan")
                {
                    BudgetAccount one = row as BudgetAccount ?? new BudgetAccount { Kind = kind };
                    one.Name = name.Text.Trim();
                    // A debt's first balance is kept, so its payoff line shows what is paid.
                    if (row == null || value > one.Started) one.Started = value;
                    one.Balance = value;
                    one.Rate = (double)rate.Value;
                    if (payment != null) { one.Payment = (double)payment.Value; one.Often = (string)often.SelectedItem; }
                    if (row == null) book.Accounts.Add(one);
                    return;
                }
                if (kind == "need" || kind == "want")
                {
                    BudgetWant one = row as BudgetWant ?? new BudgetWant();
                    string named = name.Text.Trim();
                    // Renamed, it is another thing: its found price goes and it is checked again.
                    if (!string.Equals(one.Name ?? "", named, StringComparison.Ordinal)) { one.Found = 0; one.FoundWhere = null; one.FoundAt = null; }
                    one.Name = named;
                    one.Price = value;
                    one.Need = kind == "need";
                    if (row == null) book.Wants.Add(one);
                    return;
                }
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
                spend.Kind = sort.Text.Trim().Length > 0 ? sort.Text.Trim().ToLowerInvariant() : Budget.RuleKind(book, note.Text) ?? "other";
                spend.Date = from.Text.Trim();
                spend.Note = note.Text.Trim().Length == 0 ? null : note.Text.Trim();
                if (row == null) book.Spending.Add(spend);
            }
        }
    }
}
