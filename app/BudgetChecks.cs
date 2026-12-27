#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Their savings fund: three months of expenses first, a need may use what is above it, a want twice its price; weeks
        // to buyable at their usual left over; a want's price checked once a week only with her head switch on, the reply read.
        private void SmokeBudgetSavings(List<string> checks, string output)
        {
            string keptWas = Budget.Kept;
            Func<string, string, string> askWas = Budget.AskPrice;
            Func<bool> canWas = Budget.CanAsk;
            List<string> wrong = new List<string>();
            try
            {
                Budget.Kept = Path.Combine(output, "budget-savings.json");
                if (File.Exists(Budget.Kept)) File.Delete(Budget.Kept);
                Budget.Forget();
                DateTime now = SimTime.Now, long_ago = Budget.WeekOf(now).AddDays(-70);
                BudgetBook book = Budget.Book;
                book.Pay.Add(new BudgetPay { Name = "Work", Amount = 1000, Often = "weekly", From = Budget.DayText(long_ago) });
                book.Bills.Add(new BudgetBill { Name = "Rent", Amount = 400, Often = "weekly", From = Budget.DayText(long_ago) });
                // 100 a week spent over the last four weeks: expenses 500 a week, the floor 6,500, left over 500 a week.
                for (int back = 0; back < 4; back++) book.Spending.Add(new BudgetSpend { Amount = 100, Kind = "food", Date = Budget.DayText(Budget.WeekOf(now).AddDays(-7 * back)) });
                book.Savings = 7000;
                BudgetWant car = new BudgetWant { Name = "A car for work", Price = 500, Need = true }, statue = new BudgetWant { Name = "A statue", Price = 2500 };
                book.Wants.Add(car);
                book.Wants.Add(statue);
                Budget.Save();
                double floor = Budget.Floor(book, now);
                if (Math.Abs(floor - 6500) > 0.01) wrong.Add("the floor: " + floor);
                int carWeeks = Budget.WeeksUntil(book, car, now), statueWeeks = Budget.WeeksUntil(book, statue, now);
                // The car: 6,500 + 500 = 7,000, held now. The statue: 6,500 + 5,000 = 11,500, 4,500 short at 500 a week.
                if (carWeeks != 0 || statueWeeks != 9) wrong.Add("weeks to buyable: the need " + carWeeks + ", the want " + statueWeeks);
                if (Budget.Line(now) != null) wrong.Add("her brain had their savings with her head switch off");
                List<string> asked = new List<string>();
                Budget.AskPrice = delegate(string system, string words) { asked.Add(words); return words.IndexOf("statue", StringComparison.Ordinal) >= 0 ? "{\"price\": \"$2,840.50\", \"where\": [\"eBay\", \"Amazon\"]}" : "{\"price\": 480}"; };
                Budget.CanAsk = delegate { return true; };
                if (Budget.CheckPrice(now) || asked.Count > 0) wrong.Add("a price was checked with her head switch off");
                Budget.LetHerSee(true);
                bool first = Budget.CheckPrice(now), second = Budget.CheckPrice(now), third = Budget.CheckPrice(now);
                if (!first || !second || third || asked.Count != 2) wrong.Add("each want checked once: " + first + ", " + second + ", a third " + third + ", asked " + asked.Count);
                if (asked.Count > 0 && (asked[0].IndexOf("Item: ", StringComparison.Ordinal) < 0 || asked[0].IndexOf("Currency: ", StringComparison.Ordinal) < 0 || asked[0].IndexOf("7000", StringComparison.Ordinal) >= 0))
                    wrong.Add("what was sent: " + asked[0]);
                Budget.Forget();
                BudgetBook again = Budget.Book;
                BudgetWant read = again.Wants.Find(one => one.Name == "A statue");
                if (read == null || Math.Abs(read.Found - 2840.5) > 0.01 || read.FoundWhere != "eBay, Amazon" || Budget.Day(read.FoundAt) == DateTime.MinValue) wrong.Add("the found price kept: " + (read == null ? "none" : read.Found + " at " + read.FoundWhere));
                // Found 2,840.50: 6,500 + 5,681 = 12,181, 5,181 short, 11 weeks.
                if (read != null && Budget.WeeksUntil(again, read, now) != 11) wrong.Add("weeks with the found price: " + Budget.WeeksUntil(again, read, now));
                if (Budget.CheckPrice(now.AddDays(8)) != true) wrong.Add("not checked again a week on");
                double price;
                string where;
                if (Budget.PriceIn("no idea", out price, out where) || Budget.PriceIn("{\"price\": 0}", out price, out where) || !Budget.PriceIn("{\"price\": 1200, \"where\": \"Gumtree\"}", out price, out where) || price != 1200 || where != "Gumtree")
                    wrong.Add("reading a reply");
                string line = Budget.Line(now) ?? "";
                if (line.IndexOf("savings fund is $7,000 of the $6,500", StringComparison.Ordinal) < 0 || line.IndexOf("A car for work ($480) is within reach now", StringComparison.Ordinal) < 0) wrong.Add("her line: " + line);
                // The window's Saving tab: the fund, a need and a want each with its Remove key, drawn for a picture.
                mainframe.OpenBudget();
                mainframe.BudgetSaving();
                Application.DoEvents();
                string state = mainframe.BudgetState ?? "";
                if (!state.StartsWith("Saving | " + Brain.HerName + ": on | fund $7,000 of $6,500", StringComparison.Ordinal) || !state.EndsWith("rows 1/1/1", StringComparison.Ordinal)) wrong.Add("the Saving tab: " + state);
                mainframe.BudgetPicture(Path.Combine(output, "budget-saving.png"));
                mainframe.BudgetTab(false);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").StartsWith("Yours", StringComparison.Ordinal)) wrong.Add("back to Yours: " + mainframe.BudgetState);
                mainframe.CloseBudget();
                Budget.LetHerSee(false);
                if (wrong.Count > 0) throw new Exception("Their savings fund: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS their savings fund (477): three months of expenses kept first, a need may use what's above it and a want twice its price, weeks to buyable at their usual left over, each want's price checked once a week only with her head switch on (its name, country and currency sent, nothing of their money), her line names the fund and the nearest want; the Budget window's Saving tab shows the fund, needs and wants with their Edit and Remove keys");
            }
            finally
            {
                Budget.AskPrice = askWas;
                Budget.CanAsk = canWas;
                Budget.Kept = keptWas;
                Budget.Forget();
            }
        }

        // The Budget window: its week maths, its file, her head switch gating her line, both tabs drawn without overlaps.
        private void SmokeBudget(List<string> checks, string output)
        {
            string keptWas = Budget.Kept;
            List<string> wrong = new List<string>();
            try
            {
                Mainframe.CheckBudgetAxis(wrong);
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
                if (!state.StartsWith("Yours | " + Brain.HerName + ": off | in $2,040, bills $540, spent $128, left over $1,372", StringComparison.Ordinal)) wrong.Add("the window: " + state);
                if (!state.EndsWith("rows 4/4/2", StringComparison.Ordinal)) wrong.Add("the lists' rows with their Remove keys: " + state);
                // Last week's one-off, the fourth pay row: its Remove key takes it out of the file and this week stays as it was.
                if (!mainframe.BudgetRemove("pay", 3) || Budget.Book.Pay.Count != 3 || Budget.Read(Budget.Kept).Pay.Count != 3 || !(mainframe.BudgetState ?? "").EndsWith("rows 3/4/2", StringComparison.Ordinal)
                    || (mainframe.BudgetState ?? "").IndexOf("in $2,040", StringComparison.Ordinal) < 0) wrong.Add("a pay row's Remove key: " + mainframe.BudgetState);
                mainframe.BudgetHead();
                Application.DoEvents();
                if (!Budget.Book.NeonSees || Budget.Line(SimTime.Now) == null || (mainframe.BudgetState ?? "").IndexOf(Brain.HerName + ": on", StringComparison.Ordinal) < 0) wrong.Add("her head switch didn't let her see it: " + mainframe.BudgetState);
                mainframe.BudgetHead();
                Application.DoEvents();
                if (Budget.Book.NeonSees || Budget.Line(SimTime.Now) != null) wrong.Add("her head switch didn't take it away again");
                string crowded = mainframe.BudgetCrowded;
                if (crowded != null) wrong.Add("Yours: " + crowded);
                mainframe.BudgetPicture(Path.Combine(output, "budget-yours.png"));
                HerBudget.Set("budget-check", delegate
                {
                    NeonBudget hers = new NeonBudget { Pocket = 640, PerWeek = 300, Owing = 0, RainyDay = 158, SavingFor = "a new lamp", SavingPrice = 900 };
                    hers.Bills.Add(new NeonBudgetLine("rent", 400));
                    hers.Bills.Add(new NeonBudgetLine("power", 39));
                    hers.Bills.Add(new NeonBudgetLine("water", 3));
                    hers.Bought.Add(new NeonBudgetLine("groceries", 24));
                    hers.Given = 50;
                    return hers;
                });
                mainframe.BudgetTab(true);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").StartsWith("Hers", StringComparison.Ordinal)) wrong.Add("Hers didn't show: " + mainframe.BudgetState);
                NeonBudget read = HerBudget.Now();
                if (read == null || read.Given != 50 || !mainframe.BudgetLists("From you")) wrong.Add("what was given her: " + (read == null ? "none" : read.Given + ", From you row " + mainframe.BudgetLists("From you")));
                crowded = mainframe.BudgetCrowded;
                if (crowded != null) wrong.Add("Hers: " + crowded);
                mainframe.BudgetPicture(Path.Combine(output, "budget-hers.png"));
                HerBudget.Drop("budget-check");
                if (HerBudget.Now() != null) wrong.Add("a stopped mod's budget stayed");
                string amount = mainframe.CheckAmount(output);
                if (amount != null) wrong.Add("the amount box: " + amount);
                if (wrong.Count > 0) throw new Exception("The Budget window: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS the Budget window in Productivity: pay at its weekly share (a fortnight's halved, a one-off in its week), bills from their start until ended, spending in its week, left over and where it went by kind; budget.json laid out to read and read back; each row's Remove key takes it out of the file; her brain sees a line of it only with her head switch on; Yours and Hers drawn without overlaps (budget-yours.png, budget-hers.png); what was given her shows as From you; a mod's amount box takes digits only, lights Give from 1 to the most, fills All, gives on Enter and closes on Esc (amount-empty.png, amount-typed.png)");
            }
            finally
            {
                HerBudget.Drop("budget-check");
                mainframe.CloseBudget();
                Budget.Kept = keptWas;
                Budget.Forget();
            }
        }

        // The Budget's upgrades: jobs and to plan, targets, rules, bills by day, repeating spending, accounts and payoff, net
        // worth, pots, months, weeks ahead; each tab drawn without overlaps.
        private void SmokeBudgetUpgrades(List<string> checks, string output)
        {
            string keptWas = Budget.Kept;
            List<string> wrong = new List<string>();
            try
            {
                Budget.Kept = Path.Combine(output, "budget-upgrades.json");
                if (File.Exists(Budget.Kept)) File.Delete(Budget.Kept);
                Budget.Forget();
                DateTime now = SimTime.Now, week = Budget.WeekOf(now), long_ago = week.AddDays(-210);
                BudgetBook book = Budget.Book;
                book.Pay.Add(new BudgetPay { Name = "Work", Amount = 1000, Often = "weekly", From = Budget.DayText(long_ago) });
                book.Bills.Add(new BudgetBill { Name = "Rent", Amount = 420, Often = "weekly", From = Budget.DayText(long_ago) });
                book.Bills.Add(new BudgetBill { Name = "Power", Amount = 520, Often = "monthly", From = Budget.DayText(long_ago) });
                book.Spending.Add(new BudgetSpend { Amount = 96, Kind = "food", Date = Budget.DayText(week), Note = "Woolworths groceries" });
                DateTime thisMonth = new DateTime(now.Year, now.Month, 1);
                for (int back = 1; back <= 3; back++) book.Spending.Add(new BudgetSpend { Amount = 17, Kind = "fun", Date = Budget.DayText(thisMonth.AddMonths(-back).AddDays(4)), Note = "Netflix" });
                book.Targets.Add(new BudgetTarget { Kind = "food", Amount = 150 });
                book.Pots.Add(new BudgetPot { Name = "Car", Saved = 300, Target = 1500, By = Budget.DayText(now.Date.AddDays(84)) });
                book.Pots.Add(new BudgetPot { Name = "New phone", Saved = 210 });
                book.Rules.Add(new BudgetRule { Word = "woolworths", Kind = "food" });
                book.Accounts.Add(new BudgetAccount { Name = "Everyday", Kind = "account", Balance = 1240 });
                book.Accounts.Add(new BudgetAccount { Name = "Credit card", Kind = "card", Balance = 1450, Started = 2200, Rate = 18.9, Payment = 120, Often = "monthly" });
                book.Accounts.Add(new BudgetAccount { Name = "Car loan", Kind = "loan", Balance = 6200, Started = 7800, Rate = 7.5, Payment = 95, Often = "weekly" });
                Budget.NoteWorth(book, now);
                Budget.Save();
                // Jobs: bills 420 + 520 a month (120 a week), food at 150, the car pot 1,200 to go over 12 weeks; 210 to plan.
                double given = Budget.Given(book, now), toPlan = Budget.ToPlan(book, now);
                if (Math.Abs(given - 790) > 0.01 || Math.Abs(toPlan - 210) > 0.01 || Math.Abs(Budget.PotWeekly(book.Pots[0], now) - 100) > 0.01 || Budget.PotWeekly(book.Pots[1], now) != 0)
                    wrong.Add("every dollar a job: given " + given + ", to plan " + toPlan + ", the car pot " + Budget.PotWeekly(book.Pots[0], now));
                if (Math.Abs(Budget.SpentOn(book, week, "Food") - 96) > 0.01) wrong.Add("food against its target: " + Budget.SpentOn(book, week, "Food"));
                if (Budget.RuleKind(book, "At WOOLWORTHS today") != "food" || Budget.RuleKind(book, "Shell") != null || Budget.Sorted(book, book.Rules[0]) != 1) wrong.Add("rules: " + Budget.RuleKind(book, "At WOOLWORTHS today") + ", sorted " + Budget.Sorted(book, book.Rules[0]));
                if (Math.Abs(Budget.Have(book) - 1240) > 0.01 || Math.Abs(Budget.Owe(book) - 7650) > 0.01 || Math.Abs(Budget.NetWorth(book) + 6410) > 0.01 || Math.Abs(Budget.MonthlyPays(book) - (120 + 95 * 52 / 12.0)) > 0.01)
                    wrong.Add("accounts: have " + Budget.Have(book) + ", owe " + Budget.Owe(book) + ", net worth " + Budget.NetWorth(book) + ", a month pays " + Budget.MonthlyPays(book));
                // The card: 1,450 at 18.9% a year paying 120 a month is clear in 14 months; a payment under the interest never.
                if (Budget.MonthsToPay(book.Accounts[1]) != 14 || Budget.MonthsToPay(new BudgetAccount { Kind = "card", Balance = 5000, Rate = 24, Payment = 50 }) != -1 || Budget.MonthsToPay(new BudgetAccount { Kind = "loan", Balance = 1000, Payment = 100 }) != 10
                    || Budget.MonthsToPay(new BudgetAccount { Kind = "loan", Balance = 1000, Rate = -5, Payment = 0 }) != -1)
                    wrong.Add("payoff months: " + Budget.MonthsToPay(book.Accounts[1]));
                if (book.Worth.Count != 1 || Math.Abs(book.Worth[0].Value + 6410) > 0.01) wrong.Add("net worth kept by month: " + book.Worth.Count);
                if (Budget.WeeksAhead(book, now) != (int)Math.Floor(1240 / Budget.Expenses(book, now))) wrong.Add("weeks ahead: " + Budget.WeeksAhead(book, now));
                // Due days: monthly on its day (the month's last when shorter), yearly in its month, weekly on its weekday, none once ended.
                List<DateTime> april = Budget.DueIn(new BudgetBill { Often = "monthly", From = "2026-01-31" }, 2026, 4), march = Budget.DueIn(new BudgetBill { Often = "yearly", From = "2025-03-10" }, 2026, 3);
                List<DateTime> rents = Budget.DueIn(book.Bills[0], now.Year, now.Month), ended = Budget.DueIn(new BudgetBill { Often = "weekly", From = "2026-01-05", Ended = "2026-02-01" }, 2026, 2);
                if (april.Count != 1 || april[0] != new DateTime(2026, 4, 30) || march.Count != 1 || march[0].Day != 10 || Budget.DueIn(new BudgetBill { Often = "yearly", From = "2025-03-10" }, 2026, 4).Count != 0
                    || rents.Count < 4 || rents.Exists(day => day.DayOfWeek != long_ago.DayOfWeek) || ended.Count != 0)
                    wrong.Add("due days: april " + april.Count + ", march " + march.Count + ", rents " + rents.Count + ", ended " + ended.Count);
                List<BudgetRepeat> found = Budget.Repeating(book);
                if (found.Count != 1 || found[0].Name != "Netflix" || found[0].Times != 3 || Math.Abs(found[0].Amount - 17) > 0.01) wrong.Add("repeating found: " + found.Count);
                List<KeyValuePair<string, double[]>> months = Budget.ByMonth(book, now, 6);
                KeyValuePair<string, double[]> fun = months.Find(one => one.Key == "fun"), food = months.Find(one => one.Key == "food");
                if (fun.Value == null || food.Value == null || fun.Value[2] != 17 || fun.Value[4] != 17 || fun.Value[5] != 0 || food.Value[week.Month == now.Month ? 5 : 4] != 96) wrong.Add("by month: " + months.Count);
                // The window, each tab.
                mainframe.OpenBudget();
                string[] pictures = { null, "budget-plan.png", "budget-bills.png", "budget-saving-pots.png", "budget-accounts.png" };
                string[] starts = { null, "Plan | in $1,000, given $790, to plan $210", "Bills | due ", "Saving | ", "Accounts | have $1,240, owe $7,650, net worth -$6,410" };
                for (int tab = 1; tab <= 4; tab++)
                {
                    mainframe.BudgetShow(tab);
                    Application.DoEvents();
                    string state = mainframe.BudgetState ?? "";
                    if (!state.StartsWith(starts[tab], StringComparison.Ordinal)) wrong.Add("tab " + tab + ": " + state);
                    string crowded = mainframe.BudgetCrowded;
                    if (crowded != null) wrong.Add("tab " + tab + ": " + crowded);
                    mainframe.BudgetPicture(Path.Combine(output, pictures[tab]));
                }
                mainframe.BudgetShow(1);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").EndsWith("rows 1/3/2", StringComparison.Ordinal)) wrong.Add("the Plan tab's rows: " + mainframe.BudgetState);
                mainframe.BudgetShow(3);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").EndsWith("rows 3/0/0", StringComparison.Ordinal)) wrong.Add("the Saving tab's pots: " + mainframe.BudgetState);
                mainframe.BudgetShow(0);
                mainframe.BudgetMonths(true);
                Application.DoEvents();
                if (!(mainframe.BudgetState ?? "").EndsWith("| 6 months", StringComparison.Ordinal) || mainframe.BudgetCrowded != null) wrong.Add("the 6 months view: " + mainframe.BudgetState + " " + mainframe.BudgetCrowded);
                mainframe.BudgetPicture(Path.Combine(output, "budget-months.png"));
                mainframe.BudgetMonths(false);
                // Spending turned down as repeating isn't offered again; a target's Remove takes it out.
                mainframe.BudgetShow(2);
                Application.DoEvents();
                if (!mainframe.BudgetRemove("repeat", 0) || Budget.Read(Budget.Kept).NotRepeating.Count != 1 || Budget.Repeating(Budget.Book).Count != 0) wrong.Add("a repeating row's Remove");
                mainframe.BudgetShow(1);
                Application.DoEvents();
                if (!mainframe.BudgetRemove("target", 0) || Budget.Read(Budget.Kept).Targets.Count != 0) wrong.Add("a target's Remove");
                if (wrong.Count > 0) throw new Exception("The Budget's upgrades: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS the Budget's upgrades (516): every dollar a job (the bills' share, each kind's target, a dated pot's share) and what is left to plan; a kind against its target; a word in a note sends spending to its kind; bills due by day (a month's last day for a short month, yearly in its month, none once ended) and spending seen in three months found; accounts, cards and loans with net worth, a month's payments and the month each debt is clear; net worth kept by month; savings pots; each kind over six months; weeks ahead; Plan, Bills, Saving, Accounts and the 6 months view drawn without overlaps; a repeating row turned down and a target removed");
            }
            finally
            {
                mainframe.CloseBudget();
                Budget.Kept = keptWas;
                Budget.Forget();
            }
        }
    }
}
#endif
