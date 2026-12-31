using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed partial class SkillsLists
    {
        // Only the private Lists dialog opens these snapshots. Never join an old
        // pilot's save to the current world, player references or model context.
        internal sealed class PilotHistory
        {
            private const int Capacity = 16 * Limit;
            private readonly string game, profile, path;
            private readonly int generation;
            private string original;
            private readonly List<Snapshot> saved = new List<Snapshot>();
            private Snapshot preview;
            private string selectedPath, fingerprint;

            internal sealed class Snapshot
            {
                internal string Save, FileName, Provenance, Imported, Book, Details;
                internal string Display()
                {
                    var text = new StringBuilder(Provenance);
                    if (Imported != null) text.Append("   /   Imported ").Append(Imported);
                    if (!string.IsNullOrEmpty(Details)) return text.AppendLine().AppendLine().Append(Details).ToString();
                    foreach (object list in Parse(Book).lists)
                    {
                        text.AppendLine().AppendLine();
                        foreach (object item in PluginJson.List(PluginJson.Get(list, "items")))
                        {
                            text.Append(PluginJson.Str(item, "name"));
                            var needs = PluginJson.List(PluginJson.Get(item, "needs"));
                            if (needs != null)
                                text.Append(" needs ").Append(string.Join(", ", needs.ConvertAll(n =>
                                    Convert.ToString(PluginJson.Get(n, "count"), CultureInfo.InvariantCulture) + " " +
                                    PluginJson.Str(n, "name")).ToArray()));
                            text.AppendLine();
                        }
                    }
                    return text.ToString();
                }

                internal string Encode()
                {
                    return PluginJson.Write(new List<object> { Save, FileName, Provenance, Imported, Book, Details });
                }

                internal static Snapshot Decode(string line)
                {
                    var fields = PluginJson.List(PluginJson.Parse(line));
                    if (fields == null || fields.Count != 6) throw new FormatException();
                    var row = new Snapshot { Save = fields[0] as string, FileName = fields[1] as string,
                        Provenance = fields[2] as string, Imported = fields[3] as string, Book = fields[4] as string, Details = fields[5] as string };
                    DateTime time;
                    if (!Named(row.Save) || !KnownFile(row.FileName) || string.IsNullOrWhiteSpace(row.Provenance) ||
                        row.Provenance.Length > 200 || Regex.IsMatch(row.Provenance, @"\p{C}") ||
                        !DateTime.TryParseExact(row.Imported, "u", CultureInfo.InvariantCulture, DateTimeStyles.None, out time) ||
                        row.Details == null || row.Details.Length > Limit || Regex.IsMatch(row.Details, @"[\p{Cf}\x00-\x09\x0b\x0c\x0e-\x1f]") ||
                        row.Encode() != line || Parse(row.Book).lists.Count == 0) throw new FormatException();
                    return row;
                }

                public override string ToString() { return Save + "   /   " + FileName + "   /   " + Imported; }
            }

            private PilotHistory(string name)
            {
                game = name;
                profile = SkillsPaths.Data;
                generation = SkillsExamples.Generation;
                string reference = PathFor(game);
                if (reference == null) throw new IOException();
                path = Path.Combine(Path.GetDirectoryName(reference),
                    "pilot-lists-" + SkillsLessons.Id(game.Trim().ToUpperInvariant()) + ".jsonl");
            }

            internal bool Current
            {
                get { return SkillsExamples.Private && generation == SkillsExamples.Generation && profile == SkillsPaths.Data; }
            }

            internal Snapshot[] Saved { get { return saved.ToArray(); } }
            internal Snapshot Preview { get { return preview; } }

            internal static PilotHistory Open(string game)
            {
                try
                {
                    lock (gate)
                    {
                        var history = new PilotHistory(game);
                        if (!history.Current) return null;
                        history.original = ReadFile(history.path, Capacity, "");
                        if (history.original.Length > 0)
                            foreach (string line in history.original.Split('\n'))
                            {
                                if (history.saved.Count >= 32) return null;
                                history.saved.Add(Snapshot.Decode(line));
                            }
                        return history.Current ? history : null;
                    }
                }
                catch (Exception e) { if (!FileError(e) && !(e is FormatException)) throw; return null; }
            }

            private static bool KnownFile(string file)
            {
                return file == "inventory.md" || file == "recipes.json" || file == "goals.json";
            }

            private static string Source(string file)
            {
                if (string.IsNullOrEmpty(file) || !Regex.IsMatch(file, @"\A[A-Za-z]:[\\/][^:]*\z") ||
                    !KnownFile(Path.GetFileName(file).ToLowerInvariant())) throw new IOException();
                var drive = new DriveInfo(file.Substring(0, 3));
                if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) throw new IOException();
                string text = ReadFile(file, Limit, null);
                if (string.IsNullOrWhiteSpace(text)) throw new IOException();
                return text;
            }

            internal string Inspect(string file)
            {
                preview = null;
                if (!Current) return "Reopen Lists in private.";
                try
                {
                    string text = Source(file), provenance, details;
                    string name = Path.GetFileName(file).ToLowerInvariant();
                    string book = SkillsPilotReader.ConvertBook(game, name, text, out provenance, out details);
                    if (!Current) return "The private session changed.";
                    selectedPath = file;
                    fingerprint = SkillsLessons.Id(text);
                    preview = new Snapshot { FileName = name, Book = book, Provenance = provenance, Details = details };
                    return null;
                }
                catch (FormatException e) { return e.Message; }
                catch (Exception e) { if (!FileError(e)) throw; return "Choose a local pilot file up to 64 KiB."; }
            }

            // Save the exact preview. A stale window cannot put back a withdrawn snapshot.
            internal string Change(string save, Snapshot withdraw)
            {
                lock (gate)
                {
                    try
                    {
                        if (!Current) return "Reopen Lists in private.";
                        var next = new List<Snapshot>(saved);
                        if (withdraw != null)
                        {
                            if (!next.Remove(withdraw)) return "Select a saved copy first.";
                        }
                        else
                        {
                            save = (save ?? "").Trim();
                            if (!Named(save)) return "Give this save or campaign a short name.";
                            if (preview == null || fingerprint != SkillsLessons.Id(Source(selectedPath)))
                                return "The source changed. Preview it again.";
                            if (next.Exists(s => string.Equals(s.Save, save, StringComparison.OrdinalIgnoreCase) &&
                                s.FileName == preview.FileName && s.Provenance == preview.Provenance && s.Book == preview.Book && s.Details == preview.Details))
                                return "Already kept for this save.";
                            if (next.Count >= 32) return "Withdraw an older copy first. You can keep 32 per game.";
                            next.Insert(0, new Snapshot { Save = save, FileName = preview.FileName, Provenance = preview.Provenance,
                                Book = preview.Book, Details = preview.Details, Imported = DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture) });
                        }
                        string text = string.Join("\n", next.ConvertAll(s => s.Encode()).ToArray());
                        if (utf8.GetByteCount(text) > Capacity) return "History is full. Withdraw an older copy first.";
                        if (ReadFile(path, Capacity, "") != original) return "History changed. Reopen Older lists.";
                        if (!Current) return "The private session changed.";
                        Write(path, text);
                        original = text;
                        saved.Clear();
                        saved.AddRange(next);
                        preview = null;
                        return null;
                    }
                    catch (Exception e) { if (!FileError(e)) throw; return "Couldn't update history. Recheck your files."; }
                }
            }
        }

#if CHECKS
        internal static void CheckPilotHistory(List<string> wrong, string profile)
        {
            const string game = "Meadow";
            string folder = Directory.CreateDirectory(Path.Combine(profile, "old-notes")).FullName;
            string source = Path.Combine(folder, "inventory.md");
            string recipe = Path.Combine(folder, "recipes.json");
            string goal = Path.Combine(folder, "goals.json");
            const string report = "# Meadow inventory\n\nTaken 2026-12-29 09:20, run 20261228-222012345, turn 7.\n\n" +
                "1. grain estimated 4 (slot digits agree)\n1. clay at least 2 (slot presence)\n";
            File.WriteAllText(source, report);
            File.WriteAllText(recipe, "{\"treat\":{\"grain\":3}}");
            File.WriteAllText(goal, "[{\"id\":\"treat\",\"how\":\"do not copy this\"}]");
            var history = PilotHistory.Open(game);
            if (history == null || history.Saved.Length != 0 || history.Inspect(source) != null ||
                history.Change("", null) == null || history.Change("Orchard", null) != null)
            { wrong.Add("pilot inventory import"); return; }
            if (history.Inspect(source) != null || history.Change("orchard", null) == null ||
                history.Change("River", null) != null || history.Saved.Length != 2 ||
                PilotHistory.Open("Other").Inspect(source) == null)
                wrong.Add("pilot save separation");
            var stale = PilotHistory.Open(game);
            if (stale == null || stale.Saved.Length != 2 || stale.Saved[1].Save != "Orchard" ||
                !stale.Saved[1].Display().Contains("turn 7") || !stale.Saved[1].Display().Contains("clay at least 2 (slot presence)"))
            { wrong.Add("pilot reopen"); return; }
            if (history.Change(null, history.Saved[1]) != null || stale.Change(null, stale.Saved[0]) == null ||
                PilotHistory.Open(game).Saved.Length != 1 || PilotHistory.Open(game).Saved[0].Save != "River")
                wrong.Add("stale pilot withdrawal");
            if (history.Inspect(recipe) != null) wrong.Add("pilot recipe preview");
            File.WriteAllText(recipe, "{\"treat\":{\"grain\":5}}");
            if (history.Change("River", null) == null || history.Inspect(recipe) != null ||
                history.Change("River", null) != null || history.Inspect(goal) != null ||
                history.Change("River", null) != null || history.Saved[0].Book.Contains("do not copy") ||
                history.Saved[1].Book.IndexOf("grain", StringComparison.Ordinal) < 0 ||
                !history.Saved[1].Display().Contains("treat needs 5 grain") || PilotHistory.Open(game).Saved.Length != 3)
                wrong.Add("pilot source changed or goal instructions copied");
            if (Read(game) != Empty || Review(game) != "" || Load(game).lists.Count != 0 ||
                File.ReadAllText(source) != report || history.Inspect(Path.Combine(folder, "other.md")) == null ||
                history.Preview != null || history.Inspect(source) != null)
                wrong.Add("pilot isolation");
            try
            {
                SkillsPaths.Data = Path.Combine(profile, "other");
                if (history.Change("Other", null) == null || PilotHistory.Open(game).Saved.Length != 0)
                    wrong.Add("pilot changed profile");
            }
            finally { SkillsPaths.Data = profile; }
            SkillsExamples.EndPrivateReview();
            if (history.Change(null, history.Saved[0]) == null || history.Inspect(goal) == null)
                wrong.Add("pilot changed session");
            history = PilotHistory.Open(game);
            foreach (var row in history.Saved)
                if (history.Change(null, row) != null) wrong.Add("pilot withdrawal");
            if (PilotHistory.Open(game).Saved.Length != 0) wrong.Add("pilot copies survived withdrawal");
        }
#endif
    }
}
