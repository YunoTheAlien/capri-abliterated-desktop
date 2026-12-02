using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CapriDesktop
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
            book.Pay.RemoveAll(one => one == null);
            book.Bills.RemoveAll(one => one == null);
            book.Spending.RemoveAll(one => one == null);
            return book;
        }

        // Written whole, laid out one value a line so it reads in any editor.
        internal static void Save()
        {
            lock (gate)
            {
                if (Kept == null || book == null) return;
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

        internal static string Money(double amount)
        {
            string shown = "$" + Math.Abs(Math.Round(amount)).ToString("N0", CultureInfo.InvariantCulture);
            return amount < -0.5 ? "-" + shown : shown;
        }

        // What her brain is told, only with her head switch on: this week's left over against their aim, no lists.
        internal static string Line(DateTime now)
        {
            BudgetBook kept = Book;
            if (!kept.CapriSees || (kept.Pay.Count == 0 && kept.Bills.Count == 0 && kept.Spending.Count == 0)) return null;
            DateTime week = WeekOf(now);
            string line = "They let you see their budget: this week about " + Money(LeftOver(kept, week)) + " is left over";
            return line + (kept.Aim > 0 ? ", against their aim of " + Money(kept.Aim) + "." : ".");
        }

        // Their head switch: whether her brain sees the Yours tab.
        internal static void LetHerSee(bool on)
        {
            Book.CapriSees = on;
            Save();
        }
    }

    [DataContract]
    internal sealed class BudgetBook
    {
        [DataMember(Order = 0)] public double Aim;
        [DataMember(Order = 1)] public bool CapriSees;
        [DataMember(Order = 2)] public List<BudgetPay> Pay = new List<BudgetPay>();
        [DataMember(Order = 3)] public List<BudgetBill> Bills = new List<BudgetBill>();
        [DataMember(Order = 4)] public List<BudgetSpend> Spending = new List<BudgetSpend>();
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
