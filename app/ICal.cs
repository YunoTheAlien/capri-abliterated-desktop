using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CapriDesktop
{
    // One event start from a calendar file: its id, its words and when it starts on this PC's clock. A whole-day one starts
    // at midnight of its day.
    internal sealed class CalEvent
    {
        internal string Uid, Summary;
        internal DateTime Start;
        internal bool AllDay;
    }

    // An iCalendar (.ics) reader: events, their time zones, repeats (daily, weekly, monthly, yearly, with BYDAY, BYMONTHDAY,
    // BYMONTH, INTERVAL, COUNT, UNTIL), dates left out (EXDATE), moved ones (RECURRENCE-ID) and cancelled ones.
    internal static class ICal
    {
        private sealed class Prop
        {
            internal string Name, Value;
            internal Dictionary<string, string> Params = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class Block
        {
            internal string Kind;
            internal readonly List<Prop> Props = new List<Prop>();
            internal readonly List<Block> Inner = new List<Block>();

            internal Prop First(string name) { return Props.Find(one => string.Equals(one.Name, name, StringComparison.OrdinalIgnoreCase)); }
            internal string Text(string name) { Prop one = First(name); return one == null ? null : one.Value; }
        }

        private const int Most = 5000;

        // Every start in [from, to) on this PC's clock, soonest first.
        internal static List<CalEvent> Between(string text, DateTime from, DateTime to)
        {
            List<CalEvent> found = new List<CalEvent>();
            Block root = Read(text);
            Dictionary<string, Block> zones = new Dictionary<string, Block>(StringComparer.OrdinalIgnoreCase);
            List<Block> events = new List<Block>();
            Gather(root, zones, events);
            // Moved or changed single starts, by their id and the start they replace.
            HashSet<string> replaced = new HashSet<string>(StringComparer.Ordinal);
            foreach (Block one in events)
            {
                Prop moved = one.First("RECURRENCE-ID");
                if (moved == null) continue;
                bool day;
                DateTime? was = When(moved, zones, out day);
                if (was != null) replaced.Add((one.Text("UID") ?? "") + "|" + Key(was.Value));
            }
            foreach (Block one in events)
            {
                if (string.Equals((one.Text("STATUS") ?? "").Trim(), "CANCELLED", StringComparison.OrdinalIgnoreCase)) continue;
                Prop start = one.First("DTSTART");
                if (start == null) continue;
                string uid = one.Text("UID") ?? Guid.NewGuid().ToString("N");
                string summary = Unescape(one.Text("SUMMARY") ?? "");
                bool allDay;
                if (one.First("RECURRENCE-ID") != null)
                {
                    DateTime? at = When(start, zones, out allDay);
                    if (at != null) Add(found, uid, summary, at.Value, allDay, from, to);
                    continue;
                }
                string rule = one.Text("RRULE");
                HashSet<string> skipped = new HashSet<string>(StringComparer.Ordinal);
                foreach (Prop left in one.Props)
                {
                    if (!string.Equals(left.Name, "EXDATE", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (string each in left.Value.Split(','))
                    {
                        Prop single = new Prop { Name = "EXDATE", Value = each.Trim(), Params = left.Params };
                        bool day;
                        DateTime? gone = When(single, zones, out day);
                        if (gone != null) skipped.Add(Key(gone.Value));
                    }
                }
                foreach (DateTime wall in Starts(start.Value, rule, to))
                {
                    Prop dated = new Prop { Name = "DTSTART", Value = Stamp(wall, start.Value), Params = start.Params };
                    DateTime? at = When(dated, zones, out allDay);
                    if (at == null) continue;
                    string key = Key(at.Value);
                    if (skipped.Contains(key) || replaced.Contains(uid + "|" + key)) continue;
                    Add(found, uid, summary, at.Value, allDay, from, to);
                }
            }
            found.Sort(delegate(CalEvent a, CalEvent b) { return a.Start.CompareTo(b.Start); });
            return found;
        }

        private static void Add(List<CalEvent> found, string uid, string summary, DateTime at, bool allDay, DateTime from, DateTime to)
        {
            bool inside = allDay ? at.Date >= from.Date && at.Date < to : at >= from && at < to;
            if (inside) found.Add(new CalEvent { Uid = uid, Summary = summary, Start = at, AllDay = allDay });
        }

        private static string Key(DateTime at) { return at.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture); }

        // ---------- Reading the file ----------

        private static Block Read(string text)
        {
            Block root = new Block { Kind = "ROOT" };
            Stack<Block> open = new Stack<Block>();
            open.Push(root);
            foreach (string line in Unfold(text ?? ""))
            {
                Prop one = Parse(line);
                if (one == null) continue;
                if (one.Name.Equals("BEGIN", StringComparison.OrdinalIgnoreCase))
                {
                    Block made = new Block { Kind = one.Value.Trim().ToUpperInvariant() };
                    open.Peek().Inner.Add(made);
                    open.Push(made);
                }
                else if (one.Name.Equals("END", StringComparison.OrdinalIgnoreCase)) { if (open.Count > 1) open.Pop(); }
                else open.Peek().Props.Add(one);
            }
            return root;
        }

        private static IEnumerable<string> Unfold(string text)
        {
            StringBuilder line = null;
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t') && line != null) { line.Append(raw.Substring(1)); continue; }
                if (line != null) yield return line.ToString();
                line = new StringBuilder(raw);
            }
            if (line != null) yield return line.ToString();
        }

        // NAME;PARAM=value;PARAM="quoted:value":VALUE, the first colon outside quotes ending the name and its params.
        private static Prop Parse(string line)
        {
            int colon = -1;
            bool quoted = false;
            for (int at = 0; at < line.Length; at++)
            {
                if (line[at] == '"') quoted = !quoted;
                else if (line[at] == ':' && !quoted) { colon = at; break; }
            }
            if (colon <= 0) return null;
            string[] head = line.Substring(0, colon).Split(';');
            Prop made = new Prop { Name = head[0].Trim(), Value = line.Substring(colon + 1) };
            for (int at = 1; at < head.Length; at++)
            {
                int equals = head[at].IndexOf('=');
                if (equals > 0) made.Params[head[at].Substring(0, equals).Trim()] = head[at].Substring(equals + 1).Trim().Trim('"');
            }
            return made;
        }

        private static void Gather(Block block, Dictionary<string, Block> zones, List<Block> events)
        {
            foreach (Block one in block.Inner)
            {
                if (one.Kind == "VTIMEZONE") { string id = one.Text("TZID"); if (!string.IsNullOrEmpty(id)) zones[id.Trim()] = one; }
                else if (one.Kind == "VEVENT") events.Add(one);
                else Gather(one, zones, events);
            }
        }

        private static string Unescape(string text)
        {
            StringBuilder made = new StringBuilder();
            for (int at = 0; at < text.Length; at++)
            {
                if (text[at] != '\\' || at + 1 >= text.Length) { made.Append(text[at]); continue; }
                char next = text[++at];
                made.Append(next == 'n' || next == 'N' ? ' ' : next);
            }
            return made.ToString().Trim();
        }

        // ---------- Times ----------

        // A date or date-time as written, with no zone applied: its wall time, and whether it was a date alone or UTC.
        private static bool Wall(string value, out DateTime wall, out bool dateOnly, out bool utc)
        {
            string said = (value ?? "").Trim();
            utc = said.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
            if (utc) said = said.Substring(0, said.Length - 1);
            dateOnly = said.Length == 8;
            return DateTime.TryParseExact(said, dateOnly ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out wall);
        }

        private static string Stamp(DateTime wall, string like)
        {
            string said = (like ?? "").Trim();
            if (said.Length == 8 || said.Length == 9 && !said.EndsWith("Z", StringComparison.Ordinal)) return wall.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            return wall.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture) + (said.EndsWith("Z", StringComparison.OrdinalIgnoreCase) ? "Z" : "");
        }

        // A date or date-time on this PC's clock: UTC moved to it, a named zone from the file's own VTIMEZONE, Windows'
        // zones or a common IANA name, and one with no zone left as written.
        private static DateTime? When(Prop one, Dictionary<string, Block> zones, out bool allDay)
        {
            DateTime wall;
            bool dateOnly, utc;
            allDay = false;
            if (!Wall(one.Value, out wall, out dateOnly, out utc)) return null;
            string kind;
            if (dateOnly || one.Params.TryGetValue("VALUE", out kind) && kind.Equals("DATE", StringComparison.OrdinalIgnoreCase)) { allDay = true; return wall.Date; }
            if (utc) return DateTime.SpecifyKind(wall, DateTimeKind.Utc).ToLocalTime();
            string tzid;
            if (!one.Params.TryGetValue("TZID", out tzid) || string.IsNullOrEmpty(tzid)) return wall;
            Block zone;
            if (zones.TryGetValue(tzid.Trim(), out zone))
            {
                TimeSpan? offset = Offset(zone, wall);
                if (offset != null) return DateTime.SpecifyKind(wall - offset.Value, DateTimeKind.Utc).ToLocalTime();
            }
            TimeZoneInfo known = Zone(tzid.Trim());
            if (known == null) return wall;
            try { return TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(wall, DateTimeKind.Unspecified), known, TimeZoneInfo.Local); }
            catch (ArgumentException) { return wall; }
        }

        // Common IANA names to Windows' own, for a file whose zone isn't written out in it.
        private static readonly string[,] Iana =
        {
            { "UTC", "UTC" }, { "Etc/UTC", "UTC" }, { "GMT", "GMT Standard Time" }, { "Europe/London", "GMT Standard Time" }, { "Europe/Dublin", "GMT Standard Time" },
            { "Europe/Lisbon", "GMT Standard Time" }, { "Europe/Paris", "Romance Standard Time" }, { "Europe/Brussels", "Romance Standard Time" },
            { "Europe/Madrid", "Romance Standard Time" }, { "Europe/Berlin", "W. Europe Standard Time" }, { "Europe/Amsterdam", "W. Europe Standard Time" },
            { "Europe/Rome", "W. Europe Standard Time" }, { "Europe/Vienna", "W. Europe Standard Time" }, { "Europe/Stockholm", "W. Europe Standard Time" },
            { "Europe/Zurich", "W. Europe Standard Time" }, { "Europe/Warsaw", "Central European Standard Time" }, { "Europe/Prague", "Central Europe Standard Time" },
            { "Europe/Athens", "GTB Standard Time" }, { "Europe/Helsinki", "FLE Standard Time" }, { "Europe/Kiev", "FLE Standard Time" }, { "Europe/Kyiv", "FLE Standard Time" },
            { "Europe/Istanbul", "Turkey Standard Time" }, { "Europe/Moscow", "Russian Standard Time" }, { "America/New_York", "Eastern Standard Time" },
            { "America/Toronto", "Eastern Standard Time" }, { "America/Detroit", "Eastern Standard Time" }, { "America/Chicago", "Central Standard Time" },
            { "America/Winnipeg", "Central Standard Time" }, { "America/Denver", "Mountain Standard Time" }, { "America/Edmonton", "Mountain Standard Time" },
            { "America/Phoenix", "US Mountain Standard Time" }, { "America/Los_Angeles", "Pacific Standard Time" }, { "America/Vancouver", "Pacific Standard Time" },
            { "America/Anchorage", "Alaskan Standard Time" }, { "Pacific/Honolulu", "Hawaiian Standard Time" }, { "America/Halifax", "Atlantic Standard Time" },
            { "America/Sao_Paulo", "E. South America Standard Time" }, { "America/Mexico_City", "Central Standard Time (Mexico)" },
            { "America/Bogota", "SA Pacific Standard Time" }, { "America/Buenos_Aires", "Argentina Standard Time" }, { "America/Argentina/Buenos_Aires", "Argentina Standard Time" },
            { "Asia/Tokyo", "Tokyo Standard Time" }, { "Asia/Seoul", "Korea Standard Time" }, { "Asia/Shanghai", "China Standard Time" }, { "Asia/Hong_Kong", "China Standard Time" },
            { "Asia/Taipei", "Taipei Standard Time" }, { "Asia/Singapore", "Singapore Standard Time" }, { "Asia/Kolkata", "India Standard Time" }, { "Asia/Calcutta", "India Standard Time" },
            { "Asia/Dubai", "Arabian Standard Time" }, { "Asia/Jakarta", "SE Asia Standard Time" }, { "Asia/Bangkok", "SE Asia Standard Time" }, { "Asia/Manila", "Singapore Standard Time" },
            { "Australia/Sydney", "AUS Eastern Standard Time" }, { "Australia/Melbourne", "AUS Eastern Standard Time" }, { "Australia/Brisbane", "E. Australia Standard Time" },
            { "Australia/Perth", "W. Australia Standard Time" }, { "Australia/Adelaide", "Cen. Australia Standard Time" }, { "Pacific/Auckland", "New Zealand Standard Time" },
            { "Africa/Johannesburg", "South Africa Standard Time" }, { "Africa/Cairo", "Egypt Standard Time" }, { "Africa/Lagos", "W. Central Africa Standard Time" }
        };

        private static TimeZoneInfo Zone(string id)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
            for (int at = 0; at < Iana.GetLength(0); at++)
            {
                if (!string.Equals(Iana[at, 0], id, StringComparison.OrdinalIgnoreCase)) continue;
                try { return TimeZoneInfo.FindSystemTimeZoneById(Iana[at, 1]); }
                catch (TimeZoneNotFoundException) { return null; }
                catch (InvalidTimeZoneException) { return null; }
            }
            return null;
        }

        // The offset a VTIMEZONE gives a wall time: of its STANDARD and DAYLIGHT parts, the one that began last before it.
        private static TimeSpan? Offset(Block zone, DateTime wall)
        {
            DateTime best = DateTime.MinValue;
            TimeSpan? found = null;
            foreach (Block part in zone.Inner)
            {
                if (part.Kind != "STANDARD" && part.Kind != "DAYLIGHT") continue;
                TimeSpan to;
                if (!Hours(part.Text("TZOFFSETTO"), out to)) continue;
                DateTime first;
                bool dateOnly, utc;
                if (!Wall(part.Text("DTSTART"), out first, out dateOnly, out utc)) continue;
                string rule = part.Text("RRULE");
                List<DateTime> onsets = new List<DateTime>();
                if (string.IsNullOrEmpty(rule)) onsets.Add(first);
                else foreach (DateTime one in Starts(part.Text("DTSTART"), rule, new DateTime(wall.Year + 1, 1, 1))) if (one.Year >= wall.Year - 1) onsets.Add(one);
                foreach (DateTime onset in onsets)
                    if (onset <= wall && onset > best) { best = onset; found = to; }
            }
            return found;
        }

        // "+0100", "-0530" or "+010000" as a span.
        private static bool Hours(string said, out TimeSpan span)
        {
            span = TimeSpan.Zero;
            string one = (said ?? "").Trim();
            if (one.Length < 5 || (one[0] != '+' && one[0] != '-')) return false;
            int hours, minutes;
            if (!int.TryParse(one.Substring(1, 2), out hours) || !int.TryParse(one.Substring(3, 2), out minutes)) return false;
            span = new TimeSpan(hours, minutes, 0);
            if (one[0] == '-') span = -span;
            return true;
        }

        // ---------- Repeats ----------

        private static readonly string[] Days = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

        // Each wall start of a DTSTART and its RRULE up to the end, the first one included; COUNT counts from the first.
        private static IEnumerable<DateTime> Starts(string dtstart, string rule, DateTime end)
        {
            DateTime first;
            bool dateOnly, utc;
            if (!Wall(dtstart, out first, out dateOnly, out utc)) yield break;
            if (string.IsNullOrEmpty(rule)) { yield return first; yield break; }
            Dictionary<string, string> parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string piece in rule.Split(';'))
            {
                int equals = piece.IndexOf('=');
                if (equals > 0) parts[piece.Substring(0, equals).Trim()] = piece.Substring(equals + 1).Trim();
            }
            string freq;
            if (!parts.TryGetValue("FREQ", out freq)) { yield return first; yield break; }
            freq = freq.ToUpperInvariant();
            int interval = Number(parts, "INTERVAL", 1), count = Number(parts, "COUNT", 0);
            DateTime until = DateTime.MaxValue;
            string untilSaid;
            if (parts.TryGetValue("UNTIL", out untilSaid))
            {
                DateTime last;
                bool lastDate, lastUtc;
                if (Wall(untilSaid, out last, out lastDate, out lastUtc)) until = lastDate ? last.Date.AddDays(1).AddTicks(-1) : lastUtc ? DateTime.SpecifyKind(last, DateTimeKind.Utc).ToLocalTime() : last;
            }
            string byDay, byMonthDay, byMonth;
            parts.TryGetValue("BYDAY", out byDay);
            parts.TryGetValue("BYMONTHDAY", out byMonthDay);
            parts.TryGetValue("BYMONTH", out byMonth);
            int made = 0, steps = 0;
            for (DateTime period = first; steps < Most; steps++)
            {
                List<DateTime> inPeriod = Period(freq, period, first, byDay, byMonthDay, byMonth);
                inPeriod.Sort();
                foreach (DateTime one in inPeriod)
                {
                    if (one < first) continue;
                    if (one > until || one >= end || (count > 0 && made >= count)) yield break;
                    made++;
                    yield return one;
                }
                if (period > end || period > until) yield break;
                switch (freq)
                {
                    case "DAILY": period = period.AddDays(interval); break;
                    case "WEEKLY": period = period.AddDays(7 * interval); break;
                    case "MONTHLY": period = period.AddMonths(interval); break;
                    case "YEARLY": period = period.AddYears(interval); break;
                    default: yield break;
                }
            }
        }

        private static int Number(Dictionary<string, string> parts, string name, int stock)
        {
            string said;
            int value;
            return parts.TryGetValue(name, out said) && int.TryParse(said, out value) && value > 0 ? value : stock;
        }

        // The starts within one period of a repeat, at the first start's time of day.
        private static List<DateTime> Period(string freq, DateTime period, DateTime first, string byDay, string byMonthDay, string byMonth)
        {
            List<DateTime> found = new List<DateTime>();
            TimeSpan time = first.TimeOfDay;
            if (freq == "DAILY") { found.Add(period); return found; }
            if (freq == "WEEKLY")
            {
                if (string.IsNullOrEmpty(byDay)) { found.Add(period); return found; }
                // The week the period falls in, from its Monday.
                DateTime monday = period.Date.AddDays(-(((int)period.DayOfWeek + 6) % 7));
                foreach (string day in byDay.Split(','))
                {
                    int at = Array.IndexOf(Days, day.Trim().ToUpperInvariant());
                    if (at >= 0) found.Add(monday.AddDays((at + 6) % 7) + time);
                }
                return found;
            }
            if (freq == "YEARLY")
            {
                int month = first.Month, set;
                if (!string.IsNullOrEmpty(byMonth) && int.TryParse(byMonth.Split(',')[0], out set) && set >= 1 && set <= 12) month = set;
                if (string.IsNullOrEmpty(byDay) && string.IsNullOrEmpty(byMonthDay))
                {
                    if (first.Day <= DateTime.DaysInMonth(period.Year, month)) found.Add(new DateTime(period.Year, month, first.Day) + time);
                    return found;
                }
                InMonth(found, period.Year, month, time, byDay, byMonthDay);
                return found;
            }
            // Monthly: BYDAY ("2TU", "-1FR") or BYMONTHDAY, else the first start's day of the month.
            if (string.IsNullOrEmpty(byDay) && string.IsNullOrEmpty(byMonthDay))
            {
                if (first.Day <= DateTime.DaysInMonth(period.Year, period.Month)) found.Add(new DateTime(period.Year, period.Month, first.Day) + time);
                return found;
            }
            InMonth(found, period.Year, period.Month, time, byDay, byMonthDay);
            return found;
        }

        private static void InMonth(List<DateTime> found, int year, int month, TimeSpan time, string byDay, string byMonthDay)
        {
            int length = DateTime.DaysInMonth(year, month);
            if (!string.IsNullOrEmpty(byMonthDay))
                foreach (string one in byMonthDay.Split(','))
                {
                    int day;
                    if (!int.TryParse(one.Trim(), out day) || day == 0) continue;
                    if (day < 0) day = length + day + 1;
                    if (day >= 1 && day <= length) found.Add(new DateTime(year, month, day) + time);
                }
            if (string.IsNullOrEmpty(byDay)) return;
            foreach (string one in byDay.Split(','))
            {
                string said = one.Trim().ToUpperInvariant();
                if (said.Length < 2) continue;
                int weekday = Array.IndexOf(Days, said.Substring(said.Length - 2));
                if (weekday < 0) continue;
                int nth = 0;
                if (said.Length > 2 && !int.TryParse(said.Substring(0, said.Length - 2), out nth)) continue;
                List<DateTime> days = new List<DateTime>();
                for (int day = 1; day <= length; day++)
                {
                    DateTime date = new DateTime(year, month, day);
                    if ((int)date.DayOfWeek == weekday) days.Add(date + time);
                }
                if (nth == 0) found.AddRange(days);
                else if (nth > 0 && nth <= days.Count) found.Add(days[nth - 1]);
                else if (nth < 0 && -nth <= days.Count) found.Add(days[days.Count + nth]);
            }
        }
    }
}
