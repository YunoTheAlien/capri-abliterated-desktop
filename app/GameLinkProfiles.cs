using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    // Only Game info writes these local grants. Game notes, watched examples
    // and the MCP client cannot create one or promote a discovery to input.
    internal static class GameLinkProfiles
    {
        internal sealed class Entry
        {
            public Entry() { }
            public string Game = "", Exe = "", Keys = "", Notes = "";
            public bool Enabled, Mouse, ShiftClick;
            internal string Id { get { return SkillsLessons.Id(Game.ToUpperInvariant()); } }
            internal string[] Allowed { get { return Keys.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); } }
        }

        internal static string Root
        {
            get { return string.IsNullOrEmpty(GameNotes.Folder) ? null : Path.Combine(GameNotes.Folder, "learning"); }
        }

        private static readonly object gate = new object();
        private static string Folder(string root) { return Path.Combine(root, "game-links"); }
        private static string FileFor(string root, string id) { return Path.Combine(Folder(root), id + ".json"); }
        private static string Json(Entry entry) { return new JavaScriptSerializer().Serialize(entry); }

        internal static bool Local(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"\A[A-Za-z]:\\") ||
                path.IndexOf(':', 2) >= 0 || path.IndexOf('"') >= 0 || path != Path.GetFullPath(path)) return false;
            if (new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed) return false;
            for (string here = path; !string.IsNullOrEmpty(here); here = Path.GetDirectoryName(here))
                if ((Directory.Exists(here) || File.Exists(here)) && (File.GetAttributes(here) & FileAttributes.ReparsePoint) != 0)
                    return false;
            return true;
        }

        internal static bool ValidId(string id) { return Regex.IsMatch(id ?? "", @"\A[a-f0-9]{64}\z"); }

        private static string Problem(Entry e, bool installing)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.Game) || e.Game.Length > 120 || e.Game.Trim() != e.Game ||
                e.Game.Any(char.IsControl) || e.Exe == null || e.Keys == null || e.Notes == null)
                return "Choose a game first.";
            if (e.Notes.Length > 1000 || e.Keys.Length > 160 || e.ShiftClick && !e.Mouse)
                return "Check the binding notes, allowed keys and mouse options.";
            if (e.Enabled && (!e.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !Local(e.Exe) ||
                installing && !File.Exists(e.Exe))) return "Choose the game's local executable before enabling its link.";
            if (e.Enabled && (e.Exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.Exe, System.Windows.Forms.Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
                return "Select the game itself.";
            if (e.Enabled)
            {
                short code;
                foreach (string key in e.Allowed)
                    if (!Regex.IsMatch(key, @"\A([a-z0-9]|tab|space)\z") || SkillsHands.KeyProblem(key, out code) != null)
                        return "Use separate letters, digits, Tab or Space. Leave the stop key free.";
            }
            return null;
        }

        private static Entry Read(string path)
        {
            if (!Local(path)) throw new IOException();
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > 16384) throw new IOException();
            string text = File.ReadAllText(path);
            var entry = new JavaScriptSerializer { RecursionLimit = 4, MaxJsonLength = 16384 }.Deserialize<Entry>(text);
            if (Problem(entry, false) != null || Path.GetFileNameWithoutExtension(path) != entry.Id || Json(entry) != text)
                throw new IOException();
            return entry;
        }

        internal static Entry Load(string game, out string error)
        {
            error = null;
            try
            {
                lock (gate) return Read(FileFor(Root, new Entry { Game = game }.Id));
            }
            catch (Exception) { error = "Cannot read the saved game setup. Check your local game folder."; return null; }
        }

        internal static string Save(Entry updated, Entry previous)
        {
            try
            {
                lock (gate)
                {
                    string problem = Problem(updated, true);
                    if (problem != null) return problem;
                    string path = FileFor(Root, updated.Id);
                    if (Json(Read(path)) != Json(previous)) return "Game setup changed. Reopen it before saving.";
                    Directory.CreateDirectory(Folder(Root));
                    string temp = path + "." + Guid.NewGuid().ToString("N") + ".saving";
                    File.WriteAllText(temp, Json(updated));
                    if (previous != null) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    if (suggestedRoot == Root && string.Equals(suggestedGame, updated.Game, StringComparison.OrdinalIgnoreCase))
                        suggested = null;
                    return null;
                }
            }
            catch (Exception) { return "Could not save the game setup. Check your game folder."; }
        }

        internal static string Command(string exe, Entry saved)
        {
            return saved == null || !saved.Enabled || Root == null ? null :
                OfflineGame.LinkCommand(exe, Root) + " --profile " + saved.Id;
        }

        internal static Entry Enabled(string root, string id)
        {
            try
            {
                if (!ValidId(id)) return null;
                var entry = Read(FileFor(root, id));
                return entry != null && entry.Enabled && File.Exists(entry.Exe) ? entry : null;
            }
            catch (Exception) { return null; }
        }

        internal static bool Current(string root, Entry expected)
        {
            return expected != null && Json(expected) == Json(Enabled(root, expected.Id));
        }

        internal static object[] Options(string root)
        {
            var result = new List<object>();
            try
            {
                string dir = Folder(root);
                if (Local(dir) && Directory.Exists(dir))
                    foreach (string file in Directory.EnumerateFiles(dir, "*.json").Take(256))
                    {
                        var e = Enabled(root, Path.GetFileNameWithoutExtension(file));
                        if (e != null) result.Add(new { game = e.Game, id = e.Id });
                    }
            }
            catch (Exception) { result.Clear(); }
            return result.ToArray();
        }

        internal static string Executable(string game) { return GameControlDiscovery.Executable(game); }

        // Only a pending, local transcription. A model report is never a grant.
        private static string suggested, suggestedGame, suggestedRoot;
        private static object suggestedOwner;
        private static int suggestedSession;
        private static string suggestedProfile;
        private static readonly System.Diagnostics.Stopwatch age = new System.Diagnostics.Stopwatch();

        internal static string Offer(object owner, string game, string text)
        {
            int session = SkillsExamples.Generation;
            string profile = SkillsPaths.Data, root = Root;
            if (!SkillsExamples.Private || string.IsNullOrWhiteSpace(profile) || string.IsNullOrEmpty(root))
                return "Open this game's controls privately.";
            text = GameControlDiscovery.MenuRows(text);
            if (string.IsNullOrWhiteSpace(text) || text.Length > 800 || string.IsNullOrWhiteSpace(game))
                return "Give only visible controls as action = binding, one per line.";
            string[] rows = Regex.Split(text.Trim(), @"\r?\n");
            if (rows.Length > 16 || rows.Any(line => !Regex.IsMatch(line,
                @"\A[\p{L}\p{N} ()_,.'/-]{1,70} *= *[\p{L}\p{N} +(),./_-]{1,60}\z") ||
                line.Split('=').Any(string.IsNullOrWhiteSpace))) return "Use one visible action = binding per line. Keep chords together.";
            lock (gate)
            {
                if (session != SkillsExamples.Generation || profile != SkillsPaths.Data || root != Root || !SkillsExamples.Private)
                    return "The private session changed.";
                suggestedSession = session;
                suggestedProfile = profile;
                suggestedGame = game;
                suggestedRoot = root;
                suggestedOwner = owner;
                suggested = string.Join("\r\n", rows);
                age.Restart();
            }
            return "Unverified menu readings (" + rows.Length + "). Review in Game info within ten minutes. Some rows may be missing. No keys enabled.";
        }

        internal static void BeginReading(string game)
        {
            lock (gate)
                if (Root == suggestedRoot && SkillsPaths.Data == suggestedProfile &&
                    string.Equals(game, suggestedGame, StringComparison.OrdinalIgnoreCase)) suggested = null;
        }

        internal static void Withdraw(object owner)
        {
            lock (gate) if (suggestedOwner == owner) suggested = null;
        }

        internal static string Suggest(string game)
        {
            string known = GameControlDiscovery.Suggest(game) ?? "";
            lock (gate)
            {
                if (Root != suggestedRoot || age.Elapsed.TotalMinutes >= 10 || suggestedSession != SkillsExamples.Generation ||
                    suggestedProfile != SkillsPaths.Data || !SkillsExamples.Private) suggested = null;
                if (suggested == null || !string.Equals(game, suggestedGame, StringComparison.OrdinalIgnoreCase)) return known;
                string menu = "Unverified menu reading\r\n" + suggested;
                var rows = Regex.Split(known, @"\r?\n");
                var result = new List<string>();
                int left = 1000;
                foreach (string row in rows.Where(r => r.StartsWith("Player: ")).Concat(menu.Split('\n'))
                    .Concat(rows.Where(r => !r.StartsWith("Player: "))))
                {
                    string clean = row.Trim();
                    if (clean.Length == 0 || clean.Length + 2 > left) continue;
                    result.Add(clean);
                    left -= clean.Length + 2;
                }
                return string.Join("\r\n", result);
            }
        }

        internal static string Brief(string game)
        {
            string error;
            Entry entry = Load(game, out error);
            return GameControlDiscovery.ForPlay(game, entry == null ? "" : entry.Notes, error);
        }
    }
}
