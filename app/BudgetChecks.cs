#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // The Budget window: its week maths, its file, her head switch gating her line, both tabs drawn without overlaps.
        private void SmokeBudget(List<string> checks, string output)
        {
            string keptWas = Budget.Kept;
            List<string> wrong = new List<string>();
            try
            {
                Budget.Kept = Path.Combine(output, "budget-check.json");
                if (File.Exists(Budget.Kept)) File.Delete(Budget.Kept);
                Budget.Forget();
                DateTime week = Budget.WeekOf(SimTime.Now), long_ago = week.AddDays(-70);
                BudgetBook book = Budget.Book;
                book.Pay.Add(new BudgetPay { Name = "Work", Amount = 1000, Often = "weekly", From = Budget.DayText(long_ago) });
                book.Pay.Add(new BudgetPay { Name = "Second job", Amount = 1840, Often = "fortnightly", From = Budget.DayText(long_ago) });
                book.Pay.Add(new BudgetPay { Name = "Side job", Amount = 120, Often = "whenever", From = Budget.DayText(week.AddDays(2)) });
                book.Pay.Add(new BudgetPay { Name = "Last week's", Amount = 500, Often = "whenever", From = Budget.DayText(week.AddDays(-3)) });
                book.Bills.Add(new BudgetBill { Name = "Rent", Amount = 420, Often = "weekly", From = Budget.DayText(long_ago) });
                book.Bills.Add(new BudgetBill { Name = "Power", Amount = 520, Often = "monthly", From = Budget.DayText(long_ago) });
                book.Bills.Add(new BudgetBill { Name = "Gym", Amount = 30, Often = "weekly", From = Budget.DayText(long_ago), Ended = Budget.DayText(week.AddDays(-7)) });
                book.Bills.Add(new BudgetBill { Name = "Streaming", Amount = 18, Often = "weekly", From = Budget.DayText(week.AddDays(7)) });
                book.Spending.Add(new BudgetSpend { Amount = 96, Kind = "food", Date = Budget.DayText(week), Note = "groceries" });
                book.Spending.Add(new BudgetSpend { Amount = 32, Kind = "fun", Date = Budget.DayText(week.AddDays(1)) });
                book.Spending.Add(new BudgetSpend { Amount = 60, Kind = "transport", Date = Budget.DayText(week.AddDays(-2)) });
                book.Aim = 250;
                Budget.Save();
                // In: 1000 + 920 + 120 (this week's one-off); bills: 420 + 120 (520 a month), the ended gym and the
                // streaming not yet started left out; spent: 96 + 32.
                double into = Budget.In(book, week), billed = Budget.Bills(book, week), spent = Budget.Spent(book, week), left = Budget.LeftOver(book, week);
                if (Math.Abs(into - 2040) > 0.01 || Math.Abs(billed - 540) > 0.01 || Math.Abs(spent - 128) > 0.01 || Math.Abs(left - 1372) > 0.01)
                    wrong.Add("this week's maths: in " + into + ", bills " + billed + ", spent " + spent + ", left over " + left);
                List<KeyValuePair<string, double>> went = Budget.WhereItWent(book, week);
                if (went.Count != 3 || went[0].Key != "food" || went[2].Key != "fun") wrong.Add("where it went: " + string.Join(", ", went.ConvertAll(one => one.Key + " " + one.Value).ToArray()));
                Budget.Forget();
                BudgetBook again = Budget.Book;
                if (again.Pay.Count != 4 || again.Bills.Count != 4 || again.Spending.Count != 3 || again.Aim != 250 || Math.Abs(Budget.LeftOver(again, week) - 1372) > 0.01) wrong.Add("budget.json didn't read back as written");
                string text = File.ReadAllText(Budget.Kept);
                if (text.IndexOf("\n", StringComparison.Ordinal) < 0 || text.IndexOf("\"Rent\"", StringComparison.Ordinal) < 0) wrong.Add("budget.json isn't laid out to read");
                if (Budget.Line(SimTime.Now) != null) wrong.Add("her brain had their budget with her head switch off");
                Budget.LetHerSee(true);
                string line = Budget.Line(SimTime.Now);
                if (line == null || line.IndexOf("$1,372", StringComparison.Ordinal) < 0 || line.IndexOf("$250", StringComparison.Ordinal) < 0) wrong.Add("her line with the switch on: " + (line ?? "none"));
                Budget.LetHerSee(false);

                if (!mainframe.Tools().Exists(tool => tool.Id == "budget" && tool.Section == "productivity")) wrong.Add("no Budget tile in Productivity");
                mainframe.OpenBudget();
                Application.DoEvents();
                string state = mainframe.BudgetState ?? "";
                if (!state.StartsWith("Yours | Capri: off | in $2,040, bills $540, spent $128, left over $1,372", StringComparison.Ordinal)) wrong.Add("the window: " + state);
                if (!state.EndsWith("rows 4/4/2", StringComparison.Ordinal)) wrong.Add("the lists' rows with their Remove keys: " + state);
                // Last week's one-off, the fourth pay row: its Remove key takes it out of the file and this week stays as it was.
                if (!mainframe.BudgetRemove("pay", 3) || Budget.Book.Pay.Count != 3 || Budget.Read(Budget.Kept).Pay.Count != 3 || !(mainframe.BudgetState ?? "").EndsWith("rows 3/4/2", StringComparison.Ordinal)
                    || (mainframe.BudgetState ?? "").IndexOf("in $2,040", StringComparison.Ordinal) < 0) wrong.Add("a pay row's Remove key: " + mainframe.BudgetState);
                mainframe.BudgetHead();
                Application.DoEvents();
                if (!Budget.Book.CapriSees || Budget.Line(SimTime.Now) == null || (mainframe.BudgetState ?? "").IndexOf("Capri: on", StringComparison.Ordinal) < 0) wrong.Add("her head switch didn't let her see it: " + mainframe.BudgetState);
                mainframe.BudgetHead();
                Application.DoEvents();
                if (Budget.Book.CapriSees || Budget.Line(SimTime.Now) != null) wrong.Add("her head switch didn't take it away again");
                string crowded = mainframe.BudgetCrowded;
                if (crowded != null) wrong.Add("Yours: " + crowded);
                mainframe.BudgetPicture(Path.Combine(output, "budget-yours.png"));
                HerBudget.Set("budget-check", delegate
                {
                    CapriBudget hers = new CapriBudget { Pocket = 640, PerWeek = 300, Owing = 0, RainyDay = 158, SavingFor = "a new lamp", SavingPrice = 900 };
                    hers.Bills.Add(new CapriBudgetLine("rent", 400));
                    hers.Bills.Add(new CapriBudgetLine("power", 39));
                    hers.Bills.Add(new CapriBudgetLine("water", 3));
                    hers.Bought.Add(new CapriBudgetLine("groceries", 24));
                    return hers;
                });
                mainframe.BudgetTab(true);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").StartsWith("Hers", StringComparison.Ordinal)) wrong.Add("Hers didn't show: " + mainframe.BudgetState);
                crowded = mainframe.BudgetCrowded;
                if (crowded != null) wrong.Add("Hers: " + crowded);
                mainframe.BudgetPicture(Path.Combine(output, "budget-hers.png"));
                HerBudget.Drop("budget-check");
                if (HerBudget.Now() != null) wrong.Add("a stopped mod's budget stayed");
                if (wrong.Count > 0) throw new Exception("The Budget window: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS the Budget window in Productivity: pay at its weekly share (a fortnight's halved, a one-off in its week), bills from their start until ended, spending in its week, left over and where it went by kind; budget.json laid out to read and read back; each row's Remove key takes it out of the file; her brain sees a line of it only with her head switch on; Yours and Hers drawn without overlaps (budget-yours.png, budget-hers.png)");
            }
            finally
            {
                HerBudget.Drop("budget-check");
                mainframe.CloseBudget();
                Budget.Kept = keptWas;
                Budget.Forget();
            }
        }
    }
}
#endif
