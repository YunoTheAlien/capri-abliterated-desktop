#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    // Her drive, passion and interest on a topic, on a scratch copy of her files and a day of the checks' own.
    internal static class DpiChecks
    {
        private static void Expect(bool good, string problem) { if (!good) throw new Exception(problem); }

        internal static List<string> Run()
        {
            List<string> passed = new List<string>();
            string scratch = Path.Combine(Path.GetTempPath(), "capri-dpi-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            string dpiWas = Dpi.Kept, fieldsWas = Fields.Kept;
            Func<DateTime> dayWas = Dpi.Today, fieldsDayWas = Fields.Today;
            Func<int> energyWas = Dpi.Energy, warmthWas = Dpi.Warmth;
            Func<int, int> chanceWas = Dpi.Chance;
            Func<string, string[]> savedWas = Topics.Saved;
            Action<string, string[]> saveWas = Topics.Save;
            Func<List<string>> theirsWas = Topics.Theirs;
            DateTime day = new DateTime(2026, 3, 2);
            try
            {
                Dpi.Kept = Path.Combine(scratch, Dpi.FileName);
                Fields.Kept = Path.Combine(scratch, Fields.FileName);
                Dpi.Today = delegate { return day; };
                Fields.Today = delegate { return day; };
                Dpi.Energy = delegate { return 50; };
                Dpi.Warmth = delegate { return 0; };
                int[] first = Dpi.Of("Painting");
                Expect(first[Dpi.Drive] >= 10 && first[Dpi.Drive] <= 90 && first[Dpi.Interest] >= 0 && first[Dpi.Interest] <= 65, "A new topic rolled out of reach: " + string.Join(", ", Array.ConvertAll(first, n => n.ToString())));
                Expect(File.Exists(Dpi.Kept), "Her drive, passion and interest weren't kept in " + Dpi.FileName + ".");

                // Three days left alone: her drive for it climbs.
                day = day.AddDays(3);
                int[] left = Dpi.Of("Painting");
                Expect(left[Dpi.Drive] == Math.Min(100, first[Dpi.Drive] + 12), "Three days untouched moved drive " + first[Dpi.Drive] + " to " + left[Dpi.Drive] + ", not up 12.");

                // Done twice one day: by the next, her drive drops and her interest grows.
                Fields.Did(Fields.Topic, Topics.Shared, "Painting", 0);
                Fields.Did(Fields.Topic, Topics.Shared, "Painting", 0);
                day = day.AddDays(1);
                int[] done = Dpi.Of("Painting");
                Expect(done[Dpi.Drive] < left[Dpi.Drive] && done[Dpi.Interest] > left[Dpi.Interest], "Doing it didn't drop her drive and grow her interest: " + left[Dpi.Drive] + "/" + left[Dpi.Interest] + " to " + done[Dpi.Drive] + "/" + done[Dpi.Interest]);

                // Passion follows her energy; a drag sets what shows, and it moves on from there.
                Dpi.Energy = delegate { return 100; };
                int lively = Dpi.Of("Painting")[Dpi.Passion];
                Dpi.Energy = delegate { return 0; };
                int tired = Dpi.Of("Painting")[Dpi.Passion];
                Expect(lively > tired, "Her passion didn't follow her energy: " + lively + " rested, " + tired + " tired.");
                Dpi.Set("Painting", Dpi.Passion, 80);
                Dpi.Set("Painting", Dpi.Drive, 35);
                int[] set = Dpi.Of("Painting");
                Expect(Math.Abs(set[Dpi.Passion] - 80) <= 1 && set[Dpi.Drive] == 35, "A drag didn't set what shows: passion " + set[Dpi.Passion] + ", drive " + set[Dpi.Drive]);
                Expect(Array.Exists(File.ReadAllLines(Dpi.Kept), line => line.StartsWith("Painting|35|")), "A drag wasn't kept.");

                // Their topics spill into hers: on a day the chance falls, one of theirs she hasn't got becomes hers.
                List<string> hers = new List<string> { "Painting" };
                List<string> theirs = new List<string> { "Cosplay|0|0|yes", "Painting|0|0|yes" };
                Topics.Saved = delegate { return hers.ToArray(); };
                Topics.Save = delegate(string whose, string[] names) { hers = new List<string>(names); };
                Topics.Theirs = delegate { return theirs; };
                Dpi.Chance = delegate { return 0; };
                Dpi.Day();
                day = day.AddDays(1);
                Dpi.Day();
                Expect(hers.Contains("Cosplay") && hers.Count == 2, "One of their topics didn't spill into hers: " + string.Join(", ", hers.ToArray()));
                Expect(Dpi.Of("Cosplay")[Dpi.Interest] <= 20, "A topic she took up from theirs started deep: " + Dpi.Of("Cosplay")[Dpi.Interest]);
                passed.Add("PASS her drive, passion and interest: each of her topics rolls the three once and keeps them in dpi.txt; drive climbs while it is left and drops as she does it, interest grows with it, passion follows her energy; a drag sets what shows and it moves on; one of their topics spills into hers on a day the chance falls, starting shallow");
            }
            finally
            {
                Dpi.Kept = dpiWas; Fields.Kept = fieldsWas; Dpi.Today = dayWas; Fields.Today = fieldsDayWas; Dpi.Energy = energyWas; Dpi.Warmth = warmthWas; Dpi.Chance = chanceWas;
                Topics.Saved = savedWas; Topics.Save = saveWas; Topics.Theirs = theirsWas;
                try { Directory.Delete(scratch, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return passed;
        }
    }
}
#endif
