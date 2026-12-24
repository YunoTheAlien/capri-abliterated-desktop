using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DesktopNeon
{
    // Their pay, bills and spending, in budget.json in her folder only. A week runs from Monday; pay and bills count at
    // their weekly share, a one-off and spending in their own week. Her brain sees a line only with her head switch on.
    internal static class Budget
    {
        internal const string FileName = "budget.json";
        internal static string Kept;
        internal static readonly string[] Often = { "weekly", "fortnightly", "monthly", "whenever" };
        internal static readonly string[] BillOften = { "weekly", "fortnightly", "monthly", "yearly" };
        internal static readonly string[] Kinds = { "food", "fun", "transport", "other" };

        private static readonly object gate = new object();
        private static BudgetBook book;
        // Read again when the file changes under her, so their own edit counts.
        private static DateTime readAt = DateTime.MinValue;

        internal static BudgetBook Book
        {
            get
            {
                lock (gate)
                {
                    DateTime written = Kept != null && File.Exists(Kept) ? File.GetLastWriteTimeUtc(Kept) : DateTime.MinValue;
                    if (book == null || written != readAt) { book = Read(Kept); readAt = written; }
                    return book;
                }
            }
        }

        // Read again on the next look, for the checks that point Kept somewhere else.
        internal static void Forget() { lock (gate) { book = null; readAt = DateTime.MinValue; } }

        internal static BudgetBook Read(string path)
        {
            BudgetBook read = null;
            try
            {
                if (path != null && File.Exists(path))
                    using (FileStream file = File.OpenRead(path))
                        read = (BudgetBook)new DataContractJsonSerializer(typeof(BudgetBook)).ReadObject(file);
            }
            catch (Exception caughtOne) { Brain.Log("budget", -1, "budget.json couldn't be read, so it was left as it is: " + caughtOne.Message); }
            return Tidy(read ?? new BudgetBook());
        }

        private static BudgetBook Tidy(BudgetBook book)
        {
            if (book.Pay == null) book.Pay = new List<BudgetPay>();
            if (book.Bills == null) book.Bills = new List<BudgetBill>();
            if (book.Spending == null) book.Spending = new List<BudgetSpend>();
            if (book.Wants == null) book.Wants = new List<BudgetWant>();
            book.Wants.RemoveAll(one => one == null);
            book.Pay.RemoveAll(one => one == null);
            book.Bills.RemoveAll(one => one == null);
            book.Spending.RemoveAll(one => one == null);
            if (book.Targets == null) book.Targets = new List<BudgetTarget>();
            if (book.Pots == null) book.Pots = new List<BudgetPot>();
            if (book.Accounts == null) book.Accounts = new List<BudgetAccount>();
            if (book.Rules == null) book.Rules = new List<BudgetRule>();
            if (book.NotRepeating == null) book.NotRepeating = new List<string>();
            if (book.Worth == null) book.Worth = new List<BudgetWorth>();
            book.Targets.RemoveAll(one => one == null);
            book.Pots.RemoveAll(one => one == null);
            book.Accounts.RemoveAll(one => one == null);
            book.Rules.RemoveAll(one => one == null);
            book.Worth.RemoveAll(one => one == null);
            return book;
        }

        // Written whole, laid out one value a line so it reads in any editor.
        internal static void Save()
        {
            lock (gate)
            {
                if (Kept == null || book == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Kept));
                string temporary = Kept + ".new";
                using (FileStream file = File.Create(temporary))
                using (System.Xml.XmlDictionaryWriter writer = JsonReaderWriterFactory.CreateJsonWriter(file, Encoding.UTF8, false, true, "  "))
                {
                    new DataContractJsonSerializer(typeof(BudgetBook)).WriteObject(writer, book);
                    writer.Flush();
                }
                if (File.Exists(Kept)) File.Replace(temporary, Kept, null); else File.Move(temporary, Kept);
                readAt = File.GetLastWriteTimeUtc(Kept);
            }
        }

        internal static DateTime WeekOf(DateTime day)
        {
            DateTime date = day.Date;
            return date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        }

        internal static DateTime Day(string text)
        {
            DateTime day;
            return DateTime.TryParseExact(text ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day) ? day : DateTime.MinValue;
        }

        internal static string DayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        // A regular amount's share of one week.
        internal static double Weekly(double amount, string often)
        {
            switch (often)
            {
                case "fortnightly": return amount / 2;
                case "monthly": return amount * 12 / 52;
                case "yearly": return amount / 52;
                default: return amount;
            }
        }

        // What came in the week starting on week.
        internal static double In(BudgetBook book, DateTime week)
        {
            double sum = 0;
            DateTime end = week.AddDays(7);
            foreach (BudgetPay pay in book.Pay)
            {
                DateTime from = Day(pay.From);
                if (pay.Often == "whenever") { if (from >= week && from < end) sum += pay.Amount; continue; }
                if (from != DateTime.MinValue && from >= end) continue;
                sum += Weekly(pay.Amount, pay.Often);
            }
            return sum;
        }

        // What the bills running in that week take, each until it ended.
        internal static double Bills(BudgetBook book, DateTime week)
        {
            double sum = 0;
            DateTime end = week.AddDays(7);
            foreach (BudgetBill bill in book.Bills)
            {
                DateTime from = Day(bill.From), ended = Day(bill.Ended);
                if (from != DateTime.MinValue && from >= end) continue;
                if (ended != DateTime.MinValue && ended <= week) continue;
                sum += Weekly(bill.Amount, bill.Often);
            }
            return sum;
        }

        internal static List<BudgetSpend> SpentIn(BudgetBook book, DateTime week)
        {
            DateTime end = week.AddDays(7);
            return book.Spending.FindAll(one => { DateTime on = Day(one.Date); return on >= week && on < end; });
        }

        internal static double Spent(BudgetBook book, DateTime week)
        {
            double sum = 0;
            foreach (BudgetSpend one in SpentIn(book, week)) sum += one.Amount;
            return sum;
        }

        internal static double LeftOver(BudgetBook book, DateTime week) { return In(book, week) - Bills(book, week) - Spent(book, week); }

        // Spending by kind over the four weeks to the end of this one, biggest first.
        internal static List<KeyValuePair<string, double>> WhereItWent(BudgetBook book, DateTime week)
        {
            Dictionary<string, double> kinds = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            DateTime from = week.AddDays(-21), end = week.AddDays(7);
            foreach (BudgetSpend one in book.Spending)
            {
                DateTime on = Day(one.Date);
                if (on < from || on >= end) continue;
                string kind = string.IsNullOrWhiteSpace(one.Kind) ? "other" : one.Kind.Trim().ToLowerInvariant();
                double had;
                kinds.TryGetValue(kind, out had);
                kinds[kind] = had + one.Amount;
            }
            List<KeyValuePair<string, double>> all = new List<KeyValuePair<string, double>>(kinds);
            all.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            return all;
        }

        // Their savings fund: three months of their bills and usual spending kept first (Moneysmart's emergency fund); past
        // it a need may use what's above it and a want only half, so a buy never empties the fund.
        internal const int FloorWeeks = 13, PriceDays = 7;

        // Their usual week out: the bills running now and their spending over the last four weeks, a week's share.
        internal static double Expenses(BudgetBook book, DateTime now)
        {
            DateTime week = WeekOf(now);
            double spent = 0;
            for (int back = 0; back < 4; back++) spent += Spent(book, week.AddDays(-7 * back));
            return Bills(book, week) + spent / 4;
        }

        internal static double Floor(BudgetBook book, DateTime now) { return FloorWeeks * Expenses(book, now); }

        // Their usual left over, the last four weeks' average, what the fund grows by.
        internal static double Pace(BudgetBook book, DateTime now)
        {
            DateTime week = WeekOf(now);
            double left = 0;
            for (int back = 0; back < 4; back++) left += LeftOver(book, week.AddDays(-7 * back));
            return left / 4;
        }

        internal static double PriceOf(BudgetWant want) { return want.Found > 0 ? want.Found : want.Price; }

        // What the fund must hold before this one is buyable: the floor, its price, and for a want its price again kept.
        internal static double Needed(BudgetBook book, BudgetWant want, DateTime now) { return Floor(book, now) + PriceOf(want) * (want.Need ? 1 : 2); }

        // Weeks until it is buyable at their usual left over: 0 now, -1 not at this pace.
        internal static int WeeksUntil(BudgetBook book, BudgetWant want, DateTime now)
        {
            double short_ = Needed(book, want, now) - book.Savings;
            if (short_ <= 0) return 0;
            double pace = Pace(book, now);
            return pace <= 0.5 ? -1 : (int)Math.Ceiling(short_ / pace);
        }

        // A free engine asked what a want costs now where they live, shipping in, and where it's commonly bought; their
        // country and currency from Windows. Only the item's name, country and currency are sent.
        internal static Func<string, string, string> AskPrice = delegate(string system, string words) { string who; return Keyless.AskWith(system, words, out who); };
        internal static Func<bool> CanAsk = delegate { return Keyless.On(); };
        private static int pricing;

        internal const string PriceAsk = "You estimate what an item costs to buy new today in the country given, in its currency, shipping to them included, "
            + "from the sites people there commonly buy from (eBay, Amazon, Gumtree and the like where they serve that country). "
            + "Reply with only a JSON object and nothing else: \"price\" a number, \"where\" two or three site names.";

        internal static string WordsFor(string item)
        {
            RegionInfo here = RegionInfo.CurrentRegion;
            return "Item: " + item + ".\nCountry: " + here.EnglishName + ".\nCurrency: " + here.ISOCurrencySymbol + ".";
        }

        // One due want's price, oldest check first; false when none was due or none could be asked.
        internal static bool CheckPrice(DateTime now)
        {
            BudgetBook kept = Book;
            if (!kept.NeonSees || !CanAsk() || System.Threading.Interlocked.Exchange(ref pricing, 1) == 1) return false;
            try
            {
                BudgetWant due = null;
                lock (gate)
                    foreach (BudgetWant one in kept.Wants)
                    {
                        DateTime at = Day(one.FoundAt);
                        if (string.IsNullOrWhiteSpace(one.Name) || (at != DateTime.MinValue && (now - at).TotalDays < PriceDays)) continue;
                        if (due == null || at < Day(due.FoundAt)) due = one;
                    }
                if (due == null) return false;
                string reply = AskPrice(PriceAsk, WordsFor(due.Name));
                double price;
                string where;
                if (!PriceIn(reply, out price, out where))
                {
                    Brain.Log("budget", -1, "the price check for one of their wants came back unreadable; tried again next week");
                    lock (gate) due.FoundAt = DayText(now);
                    Save();
                    return false;
                }
                // The book read again while the price was asked (their own edit): the price goes on that one's want.
                BudgetBook latest = Book;
                lock (gate)
                {
                    BudgetWant on = ReferenceEquals(latest, kept) ? due : latest.Wants.Find(one => one.Name == due.Name);
                    if (on == null) return false;
                    on.Found = price; on.FoundWhere = where; on.FoundAt = DayText(now);
                }
                Save();
                return true;
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); return false; }
            finally { System.Threading.Interlocked.Exchange(ref pricing, 0); }
        }

        internal static bool PriceIn(string reply, out double price, out string where)
        {
            price = 0;
            where = null;
            if (string.IsNullOrEmpty(reply)) return false;
            System.Text.RegularExpressions.Match number = System.Text.RegularExpressions.Regex.Match(reply, "\"price\"\\s*:\\s*\"?\\$?([0-9][0-9,]*(\\.[0-9]+)?)");
            if (!number.Success || !double.TryParse(number.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out price)) return false;
            if (price <= 0 || price > 10000000) { price = 0; return false; }
            System.Text.RegularExpressions.Match sites = System.Text.RegularExpressions.Regex.Match(reply, "\"where\"\\s*:\\s*(\\[[^\\]]*\\]|\"[^\"]*\")");
            if (sites.Success) where = System.Text.RegularExpressions.Regex.Replace(sites.Groups[1].Value, "[\\[\\]\"]", "").Trim();
            if (where != null && where.Length > 80) where = where.Substring(0, 80);
            return true;
        }

        internal static string Money(double amount)
        {
            string shown = "$" + Math.Abs(Math.Round(amount)).ToString("N0", CultureInfo.InvariantCulture);
            return amount < -0.5 ? "-" + shown : shown;
        }

        // What her brain is told, only with her head switch on: this week's left over against their aim, no lists.
        internal static string Line(DateTime now)
        {
            // Asked from her brain's thread: her price check changes lists under the gate, their window on its own thread, so
            // a list changed while it is read gives no line this once.
            try { lock (gate) return LineOf(Book, now); }
            catch (InvalidOperationException) { return null; }
        }

        private static string LineOf(BudgetBook kept, DateTime now)
        {
            if (!kept.NeonSees || (kept.Pay.Count == 0 && kept.Bills.Count == 0 && kept.Spending.Count == 0)) return null;
            DateTime week = WeekOf(now);
            string line = "They let you see their budget: this week about " + Money(LeftOver(kept, week)) + " is left over";
            line += kept.Aim > 0 ? ", against their aim of " + Money(kept.Aim) + "." : ".";
            if (kept.Savings <= 0 && kept.Wants.Count == 0) return line;
            line += " Their savings fund is " + Money(kept.Savings) + " of the " + Money(Floor(kept, now)) + " three months of expenses kept first.";
            BudgetWant nearest = null;
            int soonest = int.MaxValue;
            foreach (BudgetWant one in kept.Wants)
            {
                int weeks = WeeksUntil(kept, one, now);
                if (weeks >= 0 && weeks < soonest) { soonest = weeks; nearest = one; }
            }
            if (nearest != null) line += " " + (nearest.Name ?? "Their want") + " (" + Money(PriceOf(nearest)) + ") is " + (soonest == 0 ? "within reach now." : "about " + soonest + " week" + (soonest == 1 ? "" : "s") + " away.");
            return line;
        }

        // Every dollar a job: this week's pay handed to the bills' weekly share, each kind's weekly target and each
        // dated pot's share of what it still needs; what is left is to plan.
        internal static List<KeyValuePair<string, double>> Jobs(BudgetBook book, DateTime now)
        {
            DateTime week = WeekOf(now);
            List<KeyValuePair<string, double>> jobs = new List<KeyValuePair<string, double>>();
            jobs.Add(new KeyValuePair<string, double>("Bills", Bills(book, week)));
            foreach (BudgetTarget one in book.Targets) jobs.Add(new KeyValuePair<string, double>(one.Kind ?? "other", one.Amount));
            foreach (BudgetPot pot in book.Pots)
            {
                double weekly = PotWeekly(pot, now);
                if (weekly > 0) jobs.Add(new KeyValuePair<string, double>("Savings: " + (pot.Name ?? "pot"), weekly));
            }
            return jobs;
        }

        internal static double Given(BudgetBook book, DateTime now)
        {
            double sum = 0;
            foreach (KeyValuePair<string, double> job in Jobs(book, now)) sum += job.Value;
            return sum;
        }

        internal static double ToPlan(BudgetBook book, DateTime now) { return In(book, WeekOf(now)) - Given(book, now); }

        // A pot with a target and a date: what it still needs, spread over the weeks left; 0 with no date or once reached.
        internal static double PotWeekly(BudgetPot pot, DateTime now)
        {
            DateTime by = Day(pot.By);
            double short_ = pot.Target - pot.Saved;
            if (pot.Target <= 0 || short_ <= 0 || by == DateTime.MinValue) return 0;
            double weeks = Math.Max(1, Math.Ceiling((by - now.Date).TotalDays / 7));
            return short_ / weeks;
        }

        // A kind's spending this week against its weekly target.
        internal static double SpentOn(BudgetBook book, DateTime week, string kind)
        {
            double sum = 0;
            foreach (BudgetSpend one in SpentIn(book, week)) if (string.Equals((one.Kind ?? "other").Trim(), (kind ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) sum += one.Amount;
            return sum;
        }

        // Weeks ahead: what they have (their accounts, or the savings fund and pots with none written) at their
        // usual week out, with no pay coming in; -1 with nothing going out.
        internal static double Have(BudgetBook book)
        {
            double sum = 0;
            bool any = false;
            foreach (BudgetAccount one in book.Accounts) if (one.Kind == "account") { sum += one.Balance; any = true; }
            if (any) return sum;
            sum = book.Savings;
            foreach (BudgetPot pot in book.Pots) sum += pot.Saved;
            return sum;
        }

        internal static int WeeksAhead(BudgetBook book, DateTime now)
        {
            double out_ = Expenses(book, now);
            return out_ <= 0.5 ? -1 : (int)Math.Floor(Math.Max(0, Have(book)) / out_);
        }

        // Accounts and debts: what they owe, net worth, a month's payments, and the month a debt is paid off at its
        // payment and rate; null when the payment never clears it.
        internal static double Owe(BudgetBook book)
        {
            double sum = 0;
            foreach (BudgetAccount one in book.Accounts) if (one.Kind != "account") sum += one.Balance;
            return sum;
        }

        internal static double NetWorth(BudgetBook book) { return Have(book) - Owe(book); }

        internal static double MonthlyPays(BudgetBook book)
        {
            double sum = 0;
            foreach (BudgetAccount one in book.Accounts) if (one.Kind != "account") sum += Weekly(one.Payment, one.Often ?? "monthly") * 52 / 12;
            return sum;
        }

        internal static int MonthsToPay(BudgetAccount debt)
        {
            double monthly = Weekly(debt.Payment, debt.Often ?? "monthly") * 52 / 12, rate = debt.Rate / 100 / 12, left = debt.Balance;
            if (left <= 0) return 0;
            if (monthly <= 0 || monthly <= left * rate + 0.005) return -1;
            if (rate <= 0) return (int)Math.Ceiling(left / monthly);
            return (int)Math.Ceiling(-Math.Log(1 - rate * left / monthly) / Math.Log(1 + rate));
        }

        // This month's net worth kept, so the months before stay as they were.
        internal static void NoteWorth(BudgetBook book, DateTime now)
        {
            if (book.Accounts.Count == 0) return;
            string month = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            BudgetWorth one = book.Worth.Find(w => w.Month == month);
            double worth = Math.Round(NetWorth(book), 2);
            if (one != null && Math.Abs(one.Value - worth) < 0.005) return;
            if (one == null) book.Worth.Add(new BudgetWorth { Month = month, Value = worth }); else one.Value = worth;
            book.Worth.Sort((a, b) => string.CompareOrdinal(a.Month, b.Month));
            while (book.Worth.Count > 24) book.Worth.RemoveAt(0);
        }

        // Rules: a word in a spending's note sends it to a kind; the first rule that fits.
        internal static string RuleKind(BudgetBook book, string note)
        {
            if (string.IsNullOrWhiteSpace(note)) return null;
            foreach (BudgetRule rule in book.Rules)
                if (!string.IsNullOrWhiteSpace(rule.Word) && note.IndexOf(rule.Word.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) return rule.Kind;
            return null;
        }

        internal static int Sorted(BudgetBook book, BudgetRule rule)
        {
            if (string.IsNullOrWhiteSpace(rule.Word)) return 0;
            return book.Spending.FindAll(one => one.Note != null && one.Note.IndexOf(rule.Word.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).Count;
        }

        // A bill's days due in a month: weekly and fortnightly from its first day, monthly on its day of the month (the
        // month's last when shorter), yearly on its date; none before it starts or after it ended.
        internal static List<DateTime> DueIn(BudgetBill bill, int year, int month)
        {
            List<DateTime> due = new List<DateTime>();
            DateTime from = Day(bill.From), ended = Day(bill.Ended), first = new DateTime(year, month, 1), last = first.AddMonths(1).AddDays(-1);
            if (from == DateTime.MinValue || from > last) return due;
            if (bill.Often == "weekly" || bill.Often == "fortnightly")
            {
                int step = bill.Often == "weekly" ? 7 : 14;
                DateTime at = from;
                if (at < first) at = at.AddDays(Math.Ceiling((first - at).TotalDays / step) * step);
                for (; at <= last; at = at.AddDays(step)) due.Add(at);
            }
            else if (bill.Often == "yearly") { if (from.Month == month) due.Add(new DateTime(year, month, Math.Min(from.Day, last.Day))); }
            else due.Add(new DateTime(year, month, Math.Min(from.Day, last.Day)));
            due.RemoveAll(day => day < from || (ended != DateTime.MinValue && day >= ended));
            return due;
        }

        // The bills due from today over the coming month, soonest first.
        internal static List<KeyValuePair<DateTime, BudgetBill>> ComingUp(BudgetBook book, DateTime now)
        {
            List<KeyValuePair<DateTime, BudgetBill>> coming = new List<KeyValuePair<DateTime, BudgetBill>>();
            DateTime today = now.Date, end = today.AddDays(31);
            foreach (BudgetBill bill in book.Bills)
                for (DateTime month = new DateTime(today.Year, today.Month, 1); month <= end; month = month.AddMonths(1))
                    foreach (DateTime day in DueIn(bill, month.Year, month.Month))
                        if (day >= today && day < end) coming.Add(new KeyValuePair<DateTime, BudgetBill>(day, bill));
            coming.Sort((a, b) => a.Key.CompareTo(b.Key));
            return coming;
        }

        // Recurring spending found by itself: the same note in three or more different months, not a bill already
        // and not one they turned down; its latest amount and how many times it was seen.
        internal static List<BudgetRepeat> Repeating(BudgetBook book)
        {
            Dictionary<string, BudgetRepeat> seen = new Dictionary<string, BudgetRepeat>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<string>> months = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (BudgetSpend one in book.Spending)
            {
                string note = (one.Note ?? "").Trim();
                DateTime on = Day(one.Date);
                if (note.Length == 0 || on == DateTime.MinValue) continue;
                BudgetRepeat had;
                if (!seen.TryGetValue(note, out had)) { had = new BudgetRepeat { Name = note }; seen[note] = had; months[note] = new HashSet<string>(); }
                had.Times++;
                months[note].Add(on.ToString("yyyy-MM", CultureInfo.InvariantCulture));
                if (on >= Day(had.Last)) { had.Last = one.Date; had.Amount = one.Amount; had.Kind = one.Kind; }
            }
            List<BudgetRepeat> found = new List<BudgetRepeat>();
            foreach (KeyValuePair<string, BudgetRepeat> one in seen)
            {
                if (months[one.Key].Count < 3) continue;
                if (book.NotRepeating.Exists(n => string.Equals(n, one.Key, StringComparison.OrdinalIgnoreCase))) continue;
                if (book.Bills.Exists(b => string.Equals((b.Name ?? "").Trim(), one.Key, StringComparison.OrdinalIgnoreCase))) continue;
                found.Add(one.Value);
            }
            found.Sort((a, b) => b.Times.CompareTo(a.Times));
            return found;
        }

        // A month's bills: due in it, already past today, and its weeks' shares set aside.
        internal static double DueThisMonth(BudgetBook book, DateTime now, bool paidOnly)
        {
            double sum = 0;
            foreach (BudgetBill bill in book.Bills)
                foreach (DateTime day in DueIn(bill, now.Year, now.Month))
                    if (!paidOnly || day < now.Date) sum += bill.Amount;
            return sum;
        }

        internal static double SetAside(BudgetBook book, DateTime now)
        {
            double sum = 0;
            DateTime first = new DateTime(now.Year, now.Month, 1);
            for (DateTime week = WeekOf(first); week <= now.Date; week = week.AddDays(7)) sum += Bills(book, week);
            return sum;
        }

        // Spending by kind over the last six months, a month at a time, oldest first, the kinds biggest first.
        internal static List<KeyValuePair<string, double[]>> ByMonth(BudgetBook book, DateTime now, int months)
        {
            DateTime first = new DateTime(now.Year, now.Month, 1).AddMonths(1 - months);
            Dictionary<string, double[]> kinds = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
            foreach (BudgetSpend one in book.Spending)
            {
                DateTime on = Day(one.Date);
                if (on < first || on >= first.AddMonths(months)) continue;
                string kind = string.IsNullOrWhiteSpace(one.Kind) ? "other" : one.Kind.Trim().ToLowerInvariant();
                double[] each;
                if (!kinds.TryGetValue(kind, out each)) { each = new double[months]; kinds[kind] = each; }
                each[(on.Year - first.Year) * 12 + on.Month - first.Month] += one.Amount;
            }
            List<KeyValuePair<string, double[]>> all = new List<KeyValuePair<string, double[]>>(kinds);
            Func<double[], double> total = delegate(double[] each) { double sum = 0; foreach (double v in each) sum += v; return sum; };
            all.Sort((a, b) => total(b.Value).CompareTo(total(a.Value)));
            return all;
        }

        // Their head switch: whether her brain sees the Yours tab.
        internal static void LetHerSee(bool on)
        {
            Book.NeonSees = on;
            Save();
        }
    }

    [DataContract]
    internal sealed class BudgetBook
    {
        [DataMember(Order = 0)] public double Aim;
        [DataMember(Name = "NeonSees", Order = 1)] public bool NeonSees;
        [DataMember(Order = 2)] public List<BudgetPay> Pay = new List<BudgetPay>();
        [DataMember(Order = 3)] public List<BudgetBill> Bills = new List<BudgetBill>();
        [DataMember(Order = 4)] public List<BudgetSpend> Spending = new List<BudgetSpend>();
        [DataMember(Order = 5)] public double Savings;
        [DataMember(Order = 6)] public List<BudgetWant> Wants = new List<BudgetWant>();
        [DataMember(Order = 7)] public List<BudgetTarget> Targets = new List<BudgetTarget>();
        [DataMember(Order = 8)] public List<BudgetPot> Pots = new List<BudgetPot>();
        [DataMember(Order = 9)] public List<BudgetAccount> Accounts = new List<BudgetAccount>();
        [DataMember(Order = 10)] public List<BudgetRule> Rules = new List<BudgetRule>();
        [DataMember(Order = 11)] public List<string> NotRepeating = new List<string>();
        [DataMember(Order = 12)] public List<BudgetWorth> Worth = new List<BudgetWorth>();
    }

    // A kind's weekly target: up to this much a week on food, fun and so on.
    [DataContract]
    internal sealed class BudgetTarget
    {
        [DataMember(Order = 0)] public string Kind;
        [DataMember(Order = 1)] public double Amount;
    }

    // A named savings pot, with or without a target and the day it is wanted by.
    [DataContract]
    internal sealed class BudgetPot
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public double Saved;
        [DataMember(Order = 2)] public double Target;
        [DataMember(Order = 3)] public string By;
    }

    // An account ("account"), a card ("card") or a loan ("loan"): its balance, a debt's yearly rate and its payment.
    [DataContract]
    internal sealed class BudgetAccount
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public string Kind = "account";
        [DataMember(Order = 2)] public double Balance;
        [DataMember(Order = 3)] public double Rate;
        [DataMember(Order = 4)] public double Payment;
        [DataMember(Order = 5)] public string Often = "monthly";
        [DataMember(Order = 6)] public double Started;
    }

    // A word in a spending's note and the kind it sends it to.
    [DataContract]
    internal sealed class BudgetRule
    {
        [DataMember(Order = 0)] public string Word;
        [DataMember(Order = 1)] public string Kind;
    }

    [DataContract]
    internal sealed class BudgetWorth
    {
        [DataMember(Order = 0)] public string Month;
        [DataMember(Order = 1)] public double Value;
    }

    // Spending seen again and again under one note, not saved.
    internal sealed class BudgetRepeat
    {
        internal string Name, Last, Kind;
        internal double Amount;
        internal int Times;
    }

    // Something they want or need: their price, and the price last found for it with where and when.
    [DataContract]
    internal sealed class BudgetWant
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public double Price;
        [DataMember(Order = 2)] public bool Need;
        [DataMember(Order = 3)] public double Found;
        [DataMember(Order = 4)] public string FoundWhere;
        [DataMember(Order = 5)] public string FoundAt;
    }

    // Pay: how much and how often; From is the first payday, or the day of a one-off ("whenever").
    [DataContract]
    internal sealed class BudgetPay
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public double Amount;
        [DataMember(Order = 2)] public string Often = "weekly";
        [DataMember(Order = 3)] public string From;
    }

    // A bill runs from From until Ended, so a new bill is a decision with a start date.
    [DataContract]
    internal sealed class BudgetBill
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public double Amount;
        [DataMember(Order = 2)] public string Often = "monthly";
        [DataMember(Order = 3)] public string From;
        [DataMember(Order = 4)] public string Ended;
    }

    [DataContract]
    internal sealed class BudgetSpend
    {
        [DataMember(Order = 0)] public double Amount;
        [DataMember(Order = 1)] public string Kind = "other";
        [DataMember(Order = 2)] public string Date;
        [DataMember(Order = 3)] public string Note;
    }
}
