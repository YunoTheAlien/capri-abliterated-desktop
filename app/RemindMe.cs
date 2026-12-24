using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Preferences
    {
        // Remind me: she reminds them of their calendar's events. Off by default; off, nothing is read.
        [DataMember] public bool RemindMe;
        // The starts already reminded of, "yyyyMMddHHmm|id", kept two days so a restart never says one twice.
        [DataMember] public List<string> RemindSaid;
    }

    // Where My calendar points, read again as it changes: an .ics file on this PC when it changes, an https iCal address
    // every 15 minutes, an app or site name never. Nothing is sent but the address's own request.
    internal sealed class CalendarSource
    {
        internal const int FetchMinutes = 15;
        internal const int LeadMinutes = 10;
        internal const int AllDayHour = 9;

        internal Func<string, string> Fetch = Weather.Download;
        private string named, text;
        private DateTime fileTime = DateTime.MinValue, fetchedAt = DateTime.MinValue;
        private long fileLength = -1;
        private int fetching;

        internal string Text { get { return text; } }

        internal static bool IsFile(string said) { return !string.IsNullOrEmpty(said) && said.Trim().EndsWith(".ics", StringComparison.OrdinalIgnoreCase) && !IsAddress(said); }

        internal static bool IsAddress(string said)
        {
            string one = (said ?? "").Trim();
            return one.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || one.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase);
        }

        // Read again if due. A fetch runs off her window's thread; the text it gets is used from the next look.
        internal void Refresh(string said, DateTime now)
        {
            string one = (said ?? "").Trim();
            if (one != named) { named = one; text = null; fileTime = DateTime.MinValue; fileLength = -1; fetchedAt = DateTime.MinValue; }
            if (IsFile(one))
            {
                try
                {
                    FileInfo about = new FileInfo(Environment.ExpandEnvironmentVariables(one.Trim('"')));
                    if (!about.Exists) { text = null; return; }
                    if (about.LastWriteTimeUtc == fileTime && about.Length == fileLength) return;
                    if (about.Length > 8000000) return;
                    text = File.ReadAllText(about.FullName);
                    fileTime = about.LastWriteTimeUtc;
                    fileLength = about.Length;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return;
            }
            if (!IsAddress(one) || (now - fetchedAt).TotalMinutes < FetchMinutes || Interlocked.CompareExchange(ref fetching, 1, 0) != 0) return;
            fetchedAt = now;
            // webcal:// is the same address over https.
            string address = one.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase) ? "https://" + one.Substring(9) : one;
            Func<string, string> fetch = Fetch;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { string got = fetch(address); if (named == one && !string.IsNullOrEmpty(got)) text = got; }
                catch (Exception caughtOne) { Brain.Log("remind", -1, "My calendar's address couldn't be read: " + caughtOne.Message); }
                finally { Interlocked.Exchange(ref fetching, 0); }
            });
        }

        // The starts due a reminder now: a timed one from 10 minutes before it until it starts, a whole-day one from 9:00
        // on its day (or her start after that) to its end; none already said.
        internal static List<CalEvent> Due(string text, DateTime now, ICollection<string> said)
        {
            List<CalEvent> due = new List<CalEvent>();
            if (string.IsNullOrEmpty(text)) return due;
            List<CalEvent> all;
            try { all = ICal.Between(text, now.Date, now.Date.AddDays(2)); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); return due; }
            foreach (CalEvent one in all)
            {
                bool now_ = one.AllDay ? one.Start.Date == now.Date && now.Hour >= AllDayHour : now >= one.Start.AddMinutes(-LeadMinutes) && now < one.Start;
                if (now_ && !said.Contains(SaidKey(one))) due.Add(one);
            }
            return due;
        }

        // What she says when one is due: a timed one with its start in the PC's own clock format.
        internal static string Line(CalEvent one)
        {
            return "Reminder: " + one.Summary + (one.AllDay ? "" : " at " + one.Start.ToString("t", System.Globalization.CultureInfo.CurrentCulture));
        }

        internal static string SaidKey(CalEvent one) { return one.Start.ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture) + "|" + one.Uid; }
    }

    internal sealed partial class Companion
    {
        private const string RemindJob = "remind me";
        private readonly CalendarSource calendar = new CalendarSource();
        // For a check: what is done with a due one instead of her saying it.
        internal Action<CalEvent> RemindLine;
        internal Func<DateTime> RemindNow = delegate { return SimTime.Now; };

        internal bool RemindMeOn { get { return preferences.RemindMe; } }

        internal void ToggleRemindMe()
        {
            preferences.RemindMe = !preferences.RemindMe;
            SavePreferences();
            StartRemindMe();
            if (mainframe != null) mainframe.Sync();
        }

        // On: one look a minute on her clock. Off: the look comes off and nothing is read.
        private void StartRemindMe()
        {
            if (!preferences.RemindMe) { Clock.Stop(RemindJob); return; }
            if (!Clock.Has(RemindJob)) Clock.Every(RemindJob, TimeSpan.FromMinutes(1), CheckRemindMe, true);
        }

        internal void CheckRemindMe()
        {
            try
            {
                if (preferences == null || !preferences.RemindMe) return;
                DateTime now = RemindNow();
                calendar.Refresh(MyCalendar, now);
                List<string> said = preferences.RemindSaid ?? (preferences.RemindSaid = new List<string>());
                // Kept two days, so the list stays short.
                string oldest = now.AddDays(-2).ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture);
                int dropped = said.RemoveAll(one => string.CompareOrdinal(one, 0, oldest, 0, 12) < 0);
                List<CalEvent> due = CalendarSource.Due(calendar.Text, now, new HashSet<string>(said));
                foreach (CalEvent one in due)
                {
                    said.Add(CalendarSource.SaidKey(one));
                    if (RemindLine != null) RemindLine(one);
                    else reminders.Say(CalendarSource.Line(one));
                }
                if (due.Count > 0 || dropped > 0) SavePreferences();
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

#if CHECKS
        // Remind me: the reader on zones, repeats, left-out and moved dates; when each is due; once across a restart; off
        // reads nothing; an address fetched every 15 minutes and a file read again when it changes.
        private void SmokeRemindMe(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string nl = "\r\n";
            Func<string[], string> cal = delegate(string[] events) { return string.Join(nl, new[] { "BEGIN:VCALENDAR", "VERSION:2.0" }) + nl + string.Join(nl, events) + nl + "END:VCALENDAR" + nl; };
            DateTime day = new DateTime(2026, 12, 14);
            // A timed start in UTC, one in a zone written out in the file, one in Windows' and one in an IANA name.
            DateTime utcAt = DateTime.SpecifyKind(new DateTime(2026, 12, 14, 15, 0, 0), DateTimeKind.Utc).ToLocalTime();
            string zones = cal(new[] {
                "BEGIN:VTIMEZONE", "TZID:Test/Plus2", "BEGIN:STANDARD", "DTSTART:19700101T000000", "TZOFFSETFROM:+0200", "TZOFFSETTO:+0200", "END:STANDARD", "END:VTIMEZONE",
                "BEGIN:VEVENT", "UID:u1", "SUMMARY:Standup", "DTSTART:20261214T150000Z", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u2", "SUMMARY:Written zone", "DTSTART;TZID=Test/Plus2:20261214T170000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u3", "SUMMARY:Windows zone", "DTSTART;TZID=Tokyo Standard Time:20261215T000000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u4", "SUMMARY:IANA zone", "DTSTART;TZID=Asia/Tokyo:20261215T000000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u5", "SUMMARY:Dentist\\, then lunch", "DTSTART;VALUE=DATE:20261214", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u6", "STATUS:CANCELLED", "SUMMARY:Gone", "DTSTART:20261214T100000Z", "END:VEVENT" });
            List<CalEvent> read = ICal.Between(zones, day, day.AddDays(2));
            DateTime tokyo = DateTime.SpecifyKind(new DateTime(2026, 12, 14, 15, 0, 0), DateTimeKind.Utc).ToLocalTime();
            Func<string, CalEvent> find = delegate(string uid) { return read.Find(one => one.Uid == uid); };
            if (find("u1") == null || find("u1").Start != utcAt) wrong.Add("a UTC start: " + (find("u1") == null ? "none" : find("u1").Start.ToString("o")));
            if (find("u2") == null || find("u2").Start != utcAt) wrong.Add("a start in the file's own zone isn't the same moment as 15:00 UTC");
            if (find("u3") == null || find("u3").Start != tokyo || find("u4") == null || find("u4").Start != tokyo) wrong.Add("Windows' or an IANA zone read wrong");
            if (find("u5") == null || !find("u5").AllDay || find("u5").Start != day || find("u5").Summary != "Dentist, then lunch") wrong.Add("a whole-day event or its words");
            if (find("u6") != null) wrong.Add("a cancelled event was read");
            // Repeats: weekly on two days with one left out and one moved, monthly on the last Friday, daily for three.
            string repeats = cal(new[] {
                "BEGIN:VEVENT", "UID:r1", "SUMMARY:Gym", "DTSTART:20261130T180000", "RRULE:FREQ=WEEKLY;BYDAY=MO,WE", "EXDATE:20261209T180000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:r1", "SUMMARY:Gym moved", "RECURRENCE-ID:20261214T180000", "DTSTART:20261214T190000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:r2", "SUMMARY:Review", "DTSTART:20261030T090000", "RRULE:FREQ=MONTHLY;BYDAY=-1FR", "END:VEVENT",
                "BEGIN:VEVENT", "UID:r3", "SUMMARY:Course", "DTSTART:20261212T080000", "RRULE:FREQ=DAILY;COUNT=3", "END:VEVENT",
                "BEGIN:VEVENT", "UID:r4", "SUMMARY:Until", "DTSTART:20261201T070000", "RRULE:FREQ=DAILY;UNTIL=20261213", "END:VEVENT" });
            List<CalEvent> dec = ICal.Between(repeats, new DateTime(2026, 12, 1), new DateTime(2027, 1, 1));
            string gym = string.Join(",", dec.FindAll(one => one.Uid == "r1").ConvertAll(one => one.Start.ToString("dd HH", System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            if (gym != "02 18,07 18,14 19,16 18,21 18,23 18,28 18,30 18") wrong.Add("weekly with a date left out and one moved: " + gym);
            string review = string.Join(",", dec.FindAll(one => one.Uid == "r2").ConvertAll(one => one.Start.ToString("dd", System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            if (review != "25") wrong.Add("monthly on the last Friday: " + review);
            string course = string.Join(",", dec.FindAll(one => one.Uid == "r3").ConvertAll(one => one.Start.ToString("dd", System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            if (course != "12,13,14") wrong.Add("daily for three: " + course);
            if (dec.FindAll(one => one.Uid == "r4").Count != 13) wrong.Add("daily until the 13th: " + dec.FindAll(one => one.Uid == "r4").Count);
            // When each is due, on starts in this PC's own time.
            string local = cal(new[] { "BEGIN:VEVENT", "UID:l1", "SUMMARY:Call", "DTSTART:20261214T150000", "END:VEVENT",
                "BEGIN:VEVENT", "UID:u5", "SUMMARY:Dentist", "DTSTART;VALUE=DATE:20261214", "END:VEVENT" });
            DateTime callAt = day.AddHours(15);
            HashSet<string> none = new HashSet<string>();
            Func<DateTime, string> dueAt = delegate(DateTime now) { return string.Join(",", CalendarSource.Due(local, now, none).ConvertAll(one => one.Uid).ToArray()); };
            if (dueAt(callAt.AddMinutes(-11)).Contains("l1") || !dueAt(callAt.AddMinutes(-10)).Contains("l1") || !dueAt(callAt.AddMinutes(-1)).Contains("l1") || dueAt(callAt).Contains("l1"))
                wrong.Add("a timed start is due from 10 minutes before until it starts");
            if (dueAt(day.AddHours(8).AddMinutes(59)).Contains("u5") || !dueAt(day.AddHours(9)).Contains("u5") || !dueAt(day.AddHours(20)).Contains("u5") || dueAt(day.AddDays(1).AddHours(10)).Contains("u5"))
                wrong.Add("a whole-day event is due from 9:00 on its day only");
            // Through her: once, and not again after a restart; off reads nothing.
            string folder = Path.Combine(output, "remind-me");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "my.ics");
            File.WriteAllText(file, local);
            bool onWas = preferences.RemindMe;
            string calWas = preferences.MyCalendar;
            List<string> saidWas = preferences.RemindSaid == null ? null : new List<string>(preferences.RemindSaid);
            Func<DateTime> nowWas = RemindNow;
            Action<CalEvent> lineWas = RemindLine;
            Func<string, string> fetchWas = calendar.Fetch;
            List<string> heard = new List<string>();
            int fetches = 0;
            try
            {
                RemindLine = delegate(CalEvent one) { heard.Add(one.Uid); };
                preferences.RemindSaid = null;
                preferences.MyCalendar = file;
                preferences.RemindMe = false;
                DateTime clock = callAt.AddMinutes(-5);
                RemindNow = delegate { return clock; };
                CheckRemindMe();
                if (heard.Count != 0 || calendar.Text != null) wrong.Add("off, the calendar was read or a reminder came");
                preferences.RemindMe = true;
                CheckRemindMe();
                CheckRemindMe();
                if (string.Join(",", heard.ToArray()) != "u5,l1") wrong.Add("once each, the ones due: " + string.Join(",", heard.ToArray()));
                // A restart: her settings read back, the same moment, nothing again.
                preferences.RemindSaid = new List<string>(LoadPreferences().RemindSaid ?? new List<string>());
                CheckRemindMe();
                if (heard.Count != 2) wrong.Add("a restart said one again: " + string.Join(",", heard.ToArray()));
                // A file changed is read again.
                File.WriteAllText(file, cal(new[] { "BEGIN:VEVENT", "UID:n1", "SUMMARY:New", "DTSTART:" + clock.AddMinutes(3).ToString("yyyyMMdd'T'HHmmss", System.Globalization.CultureInfo.InvariantCulture), "END:VEVENT" }));
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
                CheckRemindMe();
                if (heard.Count != 3 || heard[2] != "n1") wrong.Add("a changed file wasn't read again: " + string.Join(",", heard.ToArray()));
                // An address: fetched once, again only after 15 minutes.
                calendar.Fetch = delegate(string address) { Interlocked.Increment(ref fetches); return address == "https://example.test/cal.ics" ? local : null; };
                preferences.MyCalendar = "webcal://example.test/cal.ics";
                CheckRemindMe();
                for (int wait = 0; wait < 50 && calendar.Text == null; wait++) Thread.Sleep(20);
                CheckRemindMe();
                clock = clock.AddMinutes(14);
                CheckRemindMe();
                if (fetches != 1) wrong.Add("an address was fetched " + fetches + " times in 14 minutes");
                clock = clock.AddMinutes(2);
                CheckRemindMe();
                for (int wait = 0; wait < 50 && fetches < 2; wait++) Thread.Sleep(20);
                if (fetches != 2) wrong.Add("an address wasn't fetched again after 15 minutes: " + fetches);
                // Said as her other reminders are: the line waits with them, a timed one with its start.
                RemindLine = null;
                File.WriteAllText(file, cal(new[] { "BEGIN:VEVENT", "UID:s1", "SUMMARY:Standup", "DTSTART:" + clock.AddMinutes(4).ToString("yyyyMMdd'T'HHmmss", System.Globalization.CultureInfo.InvariantCulture), "END:VEVENT" }));
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(2));
                preferences.MyCalendar = file;
                CheckRemindMe();
                string want = "Reminder: Standup at " + clock.AddMinutes(4).ToString("t", System.Globalization.CultureInfo.CurrentCulture), got = reminders.Waiting(clock) ? reminders.Take(clock) : null;
                string whole = CalendarSource.Line(new CalEvent { Summary = "Holiday", Start = clock.Date, AllDay = true });
                if (got != want || whole != "Reminder: Holiday") wrong.Add("her line: " + got + " for " + want + ", a whole day " + whole);
                RemindLine = delegate(CalEvent one) { heard.Add(one.Uid); };
                // An app name is never read.
                preferences.MyCalendar = "Outlook";
                CheckRemindMe();
                if (calendar.Text != null) wrong.Add("an app name was read as a calendar");
                ToggleRemindMe();
                if (preferences.RemindMe || Clock.Has(RemindJob)) wrong.Add("Remind me off left her look on the clock");
                ToggleRemindMe();
                if (!preferences.RemindMe || !Clock.Has(RemindJob) || !mainframe.RemindShown) wrong.Add("Remind me on: not on her clock or its switch");
            }
            finally
            {
                preferences.RemindMe = onWas;
                preferences.MyCalendar = calWas;
                preferences.RemindSaid = saidWas;
                RemindNow = nowWas;
                RemindLine = lineWas;
                calendar.Fetch = fetchWas;
                SavePreferences();
                StartRemindMe();
                if (mainframe != null) mainframe.Sync();
            }
            if (wrong.Count > 0) throw new Exception("Remind me went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS Remind me: her calendar read from an .ics file or an https or webcal address, never an app name, nothing read while off; UTC, written, Windows and IANA zones, whole days, cancelled, weekly, monthly, daily, COUNT, UNTIL, EXDATE and moved starts; due from 10 minutes before a start and from 9:00 for a whole day, once each, also after a restart; a changed file read again, an address every 15 minutes; said as Reminder: <event> at its start in the PC's clock format, a whole day without a time");
        }
#endif
    }

    internal sealed partial class Mainframe
    {
        private Toggle remindMe;

        private void BuildRemindMe(Dictionary<string, Control> rows)
        {
            remindMe = (Toggle)rows["Remind me"];
            remindMe.AccessibleName = "Remind me: she reminds you of your calendar's events, read from My calendar";
        }

        private void SyncRemindMe() { remindMe.Checked = neonApp.RemindMeOn; }

        internal bool RemindShown { get { return remindMe.Checked; } }
    }
}
