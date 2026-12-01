using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace CapriDesktop
{
    // Drive, passion and interest on each of her topics, kept in dpi.txt: drive climbs while it is left and drops as she
    // does it, passion follows her energy and mood, interest grows with it and fades slowly. Rolled once, leaned by her.
    internal static class Dpi
    {
        internal const string FileName = "dpi.txt";
        internal const int Drive = 0, Passion = 1, Interest = 2;
        internal static string Kept;
        // For the checks: the day it is, her energy and her warmth.
        internal static Func<DateTime> Today = delegate { return SimTime.Now.Date; };
        internal static Func<int> Energy = delegate { return PetStats.Level("energy"); };
        internal static Func<int> Warmth = delegate { return Mood.Warmth; };
        private static readonly object gate = new object();
        private static Dictionary<string, Row> rows;
        private static string readFrom;
        private static readonly Random roll = new Random();

        private sealed class Row
        {
            internal string Name;
            internal double Drive, Passion, Interest;
            // The last day it was moved up to, and how many days running it has been left.
            internal int Day, Left;
        }

        // A personality's lean on the three, as it rolls them: drive, passion, interest.
        private static readonly Dictionary<string, int[]> Leans = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Bookworm", new[] { 0, 0, 20 } }, { "Mentor", new[] { 0, -5, 15 } }, { "Genki", new[] { 10, 20, 0 } },
            { "Free spirit", new[] { 15, 5, -5 } }, { "Kuudere", new[] { -5, -15, 10 } }, { "Dandere", new[] { -10, -5, 10 } },
            { "Bratty", new[] { 10, 10, -10 } }, { "Sassy", new[] { 5, 10, 0 } }, { "Emo", new[] { 0, -10, 10 } },
            { "Feral", new[] { 15, 15, -10 } }, { "Caregiver", new[] { 0, 5, 5 } }, { "Devoted", new[] { 0, 5, 5 } },
            { "Welcome Home", new[] { 0, 5, 0 } },
        };

        private static int DayOf(DateTime day) { return (int)(day.Date.Ticks / TimeSpan.TicksPerDay); }

        private static double Clamp(double value) { return Math.Max(0, Math.Min(100, value)); }

        // What her energy and mood add to her passion now: up to 15 either way for energy, 10 for warmth.
        private static double Lift() { return (Energy() - 50) * 0.3 + Math.Max(-10, Math.Min(10, Warmth())); }

        // The three on a topic as they are now, 0 to 100.
        internal static int[] Of(string topic)
        {
            lock (gate)
            {
                Row row = Ready(topic);
                return new[] { (int)Math.Round(row.Drive), (int)Math.Round(Clamp(row.Passion + Lift())), (int)Math.Round(row.Interest) };
            }
        }

        // Set one by hand, as a slider is dragged: it shows that, and moves on from there.
        internal static void Set(string topic, int which, int value)
        {
            lock (gate)
            {
                Row row = Ready(topic);
                if (which == Drive) row.Drive = Clamp(value);
                else if (which == Interest) row.Interest = Clamp(value);
                else row.Passion = Math.Max(-50, Math.Min(150, value - Lift()));
                Save();
            }
        }

        // About one day in fourteen she takes up one of their topics, starting shallow.
        internal const int SpillDays = 14;
        internal static Func<int, int> Chance = delegate(int most) { return roll.Next(most); };

        internal static void Day()
        {
            lock (gate)
            {
                Load();
                int today = DayOf(Today());
                Row mark;
                if (!rows.TryGetValue("~day", out mark)) { rows["~day"] = new Row { Name = "~day", Day = today }; Save(); return; }
                if (mark.Day >= today) return;
                int days = Math.Min(7, today - mark.Day);
                mark.Day = today;
                Save();
                if (Topics.Saved == null || Topics.Save == null) return;
                for (int d = 0; d < days; d++)
                {
                    if (Chance(SpillDays) != 0) continue;
                    List<string> hers = new List<string>(Topics.Saved(Topics.Shared) ?? new string[0]);
                    List<string> theirs = new List<string>(Topics.TheirFlagged());
                    theirs.RemoveAll(one => hers.Exists(h => string.Equals(h, one, StringComparison.OrdinalIgnoreCase)) || Topics.IsDisliked(one));
                    if (theirs.Count == 0) return;
                    string taken = theirs[roll.Next(theirs.Count)];
                    hers.Add(taken);
                    Topics.Save(Topics.Shared, hers.ToArray());
                    Row row = Ready(taken);
                    row.Interest = Math.Min(row.Interest, 10 + roll.Next(11));
                    Save();
                    Brain.Log("topics", -1, "She took up one of their topics: " + taken + ".");
                }
            }
        }

        // Its row, rolled the first time it is asked for and moved on to today.
        private static Row Ready(string topic)
        {
            Load();
            string key = (topic ?? "").Trim().ToLowerInvariant();
            Row row;
            int today = DayOf(Today());
            if (!rows.TryGetValue(key, out row))
            {
                int[] lean;
                if (!Leans.TryGetValue(Personalities.Under ?? Personalities.Chosen ?? "", out lean)) lean = new[] { 0, 0, 0 };
                row = new Row { Name = (topic ?? "").Trim(), Drive = Clamp(30 + roll.Next(41) + lean[0]), Passion = Clamp(30 + roll.Next(41) + lean[1]), Interest = Clamp(15 + roll.Next(31) + lean[2]), Day = today };
                rows[key] = row;
                Save();
                return row;
            }
            if (row.Day < today)
            {
                // Each whole day since: left, drive climbs (interest fades after two weeks); done, drive drops and interest grows.
                for (int day = Math.Max(row.Day, today - 60); day < today; day++)
                {
                    int done = Fields.OnDay(Fields.Topic, Topics.Shared, row.Name, new DateTime(day * TimeSpan.TicksPerDay));
                    if (done == 0) { row.Left++; row.Drive = Clamp(row.Drive + 4); if (row.Left > 14) row.Interest = Math.Max(5, row.Interest - 0.5); }
                    else { row.Left = 0; row.Drive = Clamp(row.Drive - 12 * done); row.Interest = Clamp(row.Interest + 1.5 * done); }
                }
                row.Day = today;
                Save();
            }
            return row;
        }

        private static void Load()
        {
            if (rows != null && readFrom == Kept) return;
            rows = new Dictionary<string, Row>();
            readFrom = Kept;
            try
            {
                if (string.IsNullOrEmpty(Kept) || !File.Exists(Kept)) return;
                foreach (string line in File.ReadAllLines(Kept))
                {
                    string[] p = line.Split('|');
                    double d, pa, i;
                    int day, left;
                    if (p.Length < 6 || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out d) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out pa)
                        || !double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out i) || !int.TryParse(p[4], out day) || !int.TryParse(p[5], out left)) continue;
                    rows[p[0].Trim().ToLowerInvariant()] = new Row { Name = p[0], Drive = Clamp(d), Passion = Math.Max(-50, Math.Min(150, pa)), Interest = Clamp(i), Day = day, Left = left };
                }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        private static void Save()
        {
            if (string.IsNullOrEmpty(Kept)) return;
            List<string> lines = new List<string>();
            foreach (Row one in rows.Values)
                lines.Add(one.Name.Replace("|", "/") + "|" + one.Drive.ToString("0.#", CultureInfo.InvariantCulture) + "|" + one.Passion.ToString("0.#", CultureInfo.InvariantCulture) + "|"
                    + one.Interest.ToString("0.#", CultureInfo.InvariantCulture) + "|" + one.Day + "|" + one.Left);
            try { File.WriteAllText(Kept, string.Join("\n", lines.ToArray()) + "\n"); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }
    }
}
