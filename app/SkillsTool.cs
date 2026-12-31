using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    // Image cards reference a small local copy by content. Graphs never choose file paths.
    internal static class SkillsImages
    {
        private const int MaxBytes = 8 * 1024 * 1024, Edge = 128;
        private static readonly object gate = new object();

        private static string Folder(string game)
        {
            if (string.IsNullOrWhiteSpace(SkillsPaths.Data) || string.IsNullOrWhiteSpace(game)) return null;
            return Path.Combine(SkillsPaths.App(SkillsPaths.Data, game), "images");
        }

        private static bool Local(string file)
        {
            if (string.IsNullOrEmpty(file) || !Regex.IsMatch(file, @"\A[A-Za-z]:[\\/]") || file.IndexOf(':', 2) >= 0) return false;
            string path = Path.GetFullPath(file);
            if (new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network) return false;
            for (string part = path; !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
                if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) return false;
            return true;
        }

#if !CROSS
        // Read only an explicit local example. Do not import it as an image
        // card or send its contents or path to the model.
        internal static string ExampleWords(string path)
        {
            using (var screen = ExampleImage(path))
            {
                if (screen == null) return null;
                var words = Ocr.Words(screen, 2, 6000).Select(w => (w.Text ?? "").Trim().ToLowerInvariant())
                    .Where(w => Regex.IsMatch(w, @"\A[a-z][a-z0-9_-]{1,39}\z")).Distinct();
                return string.Join(" ", words);
            }
        }

        internal static Bitmap ExampleImage(string path)
        {
            try
            {
                if (!Local(path) || !Regex.IsMatch(path, @"\.(?:png|jpe?g|bmp)\z", RegexOptions.IgnoreCase)) return null;
                using (var input = File.OpenRead(path))
                {
                    if (input.Length == 0 || input.Length > MaxBytes) return null;
                    using (Image source = Image.FromStream(input, false, false))
                    {
                        if (source.Width > 4096 || source.Height > 4096 ||
                            !(source.RawFormat.Equals(ImageFormat.Png) || source.RawFormat.Equals(ImageFormat.Jpeg) ||
                            source.RawFormat.Equals(ImageFormat.Bmp))) return null;
                        return new Bitmap(source);
                    }
                }
            }
            catch (Exception e) { if (!ImageError(e)) throw; return null; }
        }

#endif
        internal static string Import(string game, string path, out string error)
        {
            error = "Choose a local PNG, JPEG or BMP up to 8 MiB and 4096 pixels on each side.";
            try
            {
                string folder = Folder(game);
                if (folder == null || !Local(path) || !Regex.IsMatch(path, @"\.(?:png|jpe?g|bmp)\z", RegexOptions.IgnoreCase)) return null;
                byte[] png;
                using (var input = File.OpenRead(path))
                {
                    if (input.Length == 0 || input.Length > MaxBytes) return null;
                    using (Image source = Image.FromStream(input, false, false))
                    {
                        if (source.Width > 4096 || source.Height > 4096 ||
                            !(source.RawFormat.Equals(ImageFormat.Png) || source.RawFormat.Equals(ImageFormat.Jpeg) ||
                            source.RawFormat.Equals(ImageFormat.Bmp))) return null;
                        double scale = Math.Min(1, (double)Edge / Math.Max(source.Width, source.Height));
                        using (var copy = new Bitmap(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale))))
                        using (var bytes = new MemoryStream())
                        {
                            using (Graphics paint = Graphics.FromImage(copy))
                            {
                                paint.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                                paint.DrawImage(source, new Rectangle(0, 0, copy.Width, copy.Height));
                            }
                            copy.Save(bytes, ImageFormat.Png);
                            png = bytes.ToArray();
                        }
                    }
                }
                string id = SkillsLessons.Id(Convert.ToBase64String(png));
                lock (gate)
                {
                    Directory.CreateDirectory(folder);
                    if (!Local(folder)) return null;
                    string file = Path.Combine(folder, id + ".png");
                    if (!File.Exists(file))
                    {
                        if (Directory.EnumerateFiles(folder, "*.png").Take(512).Count() >= 512)
                        { error = "This game already has 512 image cards."; return null; }
                        string staging = file + "." + Guid.NewGuid().ToString("N") + ".saving";
                        File.WriteAllBytes(staging, png);
                        File.Move(staging, file);
                    }
                    else if (!Local(file) || new FileInfo(file).Length != png.Length || !File.ReadAllBytes(file).SequenceEqual(png))
                    { error = "The existing copy changed. Check the image folder."; return null; }
                }
                error = null;
                return id;
            }
            catch (Exception e) { if (!ImageError(e)) throw; return null; }
        }

        private static bool ImageError(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                e is OutOfMemoryException || e is System.Runtime.InteropServices.ExternalException || e is NotSupportedException;
        }

        internal static Bitmap Load(string game, string id)
        {
            if (!Regex.IsMatch(id ?? "", @"\A[a-f0-9]{64}\z")) return null;
            try
            {
                string folder = Folder(game);
                if (folder == null) return null;
                string path = Path.Combine(folder, id + ".png");
                if (!Local(path) || new FileInfo(path).Length > 131072) return null;
                byte[] png = File.ReadAllBytes(path);
                if (SkillsLessons.Id(Convert.ToBase64String(png)) != id) return null;
                using (var bytes = new MemoryStream(png))
                using (Image image = Image.FromStream(bytes, false, false))
                    return image.Width <= Edge && image.Height <= Edge ? new Bitmap(image) : null;
            }
            catch (Exception e) { if (!ImageError(e)) throw; return null; }
        }
    }

    // Her brain's reflex tool in a game job: her nodes, this game's reflexes checked and saved, a dry run that never
    // acts, new nodes made of existing ones, and requests for code. All of it is data over the hooks, never code.
    internal static class SkillsTool
    {
        internal const string Name = "reflex";
        internal const int FilesMost = 200, NodesMost = 400, NameMost = 64, FileMost = 256 * 1024, ResultMost = 4096, LongResultMost = 16384;
        internal const double TrySeconds = 3;
        internal const string Off = "Instant reflex is off in Mainframe > GAMES.";
        internal const string Description = "Build reflexes: small node graphs that run on their own while you play, faster than you can think, like pressing a key the moment something shows up. " +
            "action nodes lists what you can build with in this game; list and read show the reflexes saved for it; write saves one, name and its graph JSON in text, after checking it; " +
            "try runs one for 3 seconds of game time without touching anything and tells you what it would do; node saves a new node made from existing ones, its JSON in text; " +
            "request asks for a sense or an action no node can do yet, its JSON in text. A refusal says why, so fix that and write again. " +
            "During authorised play use review with the saved name to inspect the live revision, current goal and last node. Pause before repairing, try the edit, write then run the checked revision. Stop ends that copy. Never override a player hold. " +
            "If you lack a cue or an example after checking, action example with one brief question in text asks the player while keeping this goal. Test the reply against fresh evidence before learning it. " +
            "After a teaching reply, action propose offers a private idea for review. In text return exactly three JSON fields: cue (visible word BEFORE the tap), key (only the single key name), success (visible word AFTER the tap). Copy words from the reply. Follow meaning even if the result comes first in the sentence. If unclear, withdrawn, negative, a question or multiple actions, abstain. Never save or act on it yourself. " +
            "On a visible controls page use action bindings with one action = binding per line in text. Preserve context, holds and combinations. Report only visible rows. " +
            "Keep suggestions tentative. Compare a safe step with its predicted result under current authority. If wrong, stop and check for remaps before retrying. " +
            "Only for a visible labelled list, action sighting offers a private draft for the player under Game controls > Lists. Use JSON in text. " +
            SkillsExamples.ListPrompt + " " +
            "For a single-action reflex only, optional lesson has start, success and failure labels (three detector names or three word: tokens). It waits for the start and checks the result before retrying.";
        internal const string Schema = "{\"type\":\"object\",\"properties\":{\"action\":{\"type\":\"string\",\"description\":\"What to do\",\"enum\":[\"nodes\",\"list\",\"read\",\"write\",\"try\",\"node\",\"request\",\"review\",\"pause\",\"run\",\"stop\",\"example\",\"propose\",\"sighting\",\"bindings\"]}," +
            "\"name\":{\"type\":\"string\",\"description\":\"The reflex, node or request name\"},\"text\":{\"type\":\"string\",\"description\":\"The graph, node or request JSON\"}},\"required\":[\"action\"]}";
        private static readonly object writing = new object();
        private static readonly Regex Plain = new Regex(@"^[\p{L}\p{N}][\p{L}\p{N} _\-()']*$");

        internal static string Do(string game, ToolArguments args, SkillsJob job = null)
        {
            string data = SkillsPaths.Data;
            if (string.IsNullOrEmpty(data)) return "Reflexes aren't set up here.";
            if (string.IsNullOrWhiteSpace(game)) return "Which game are these reflexes for? Open it first.";
            if (args == null) return "Say what to do: nodes, list, read, write, try, node or request.";
            try
            {
                switch (args.Action)
                {
                    case "pause": case "stop": case "run": case "review":
                        return Manage(data, game, args.Action, args.Name, job, false);
                    case "nodes": return Cut(Catalog(data, game).Describe(), LongResultMost);
                    case "list": return List(data, game);
                    case "read": return Read(data, game, args.Name);
                    case "write": return Write(data, game, args.Name, args.Text);
                    case "try": return Try(data, game, args.Name, args.Text);
                    case "node": return Node(data, game, args.Name, args.Text);
                    case "request": return Request(data, game, args.Name, args.Text);
                    default: return "There's no reflex action called " + (args.Action ?? "nothing") + ". Use nodes, list, read, write, try, node or request.";
                }
            }
            catch (IOException) { return "Couldn't reach the reflex files. Try again."; }
            catch (UnauthorizedAccessException) { return "Couldn't reach the reflex files: no access to their folder."; }
        }

        // A name she gives: letters, digits, spaces and - _ ( ) ', 64 at most, no trailing dot or space, never a device.
        internal static string NameProblem(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "bad-name: give it a name";
            if (name.Length > NameMost) return "bad-name: " + NameMost + " characters at most";
            if (name != name.Trim() || name.EndsWith(".", StringComparison.Ordinal)) return "bad-name: no space or dot at either end";
            if (!Plain.IsMatch(name)) return "bad-name: letters, digits, spaces and - _ ( ) ' only";
            if (SkillsPaths.Device(name)) return "bad-name: " + name + " is a name Windows keeps for itself";
            return null;
        }

        // The shipped nodes unless a check brings its own.
        internal static SkillsCatalog Base;

        internal static SkillsCatalog Catalog(string data, string game, string leaving = null)
        {
            return SkillsScreen.Over(Base ?? SkillsScreen.Shipped(), leaving, SkillsPaths.SharedNodes(data), SkillsPaths.AppNodes(data, game));
        }

        // Editing and trying use the full vocabulary even when live input is switched off.
        internal static SkillsCatalog DesktopCatalog(string game)
        {
            string data = SkillsPaths.Data;
            SkillsCatalog nodes = Base ?? SkillsScreen.Shipped(true);
            return string.IsNullOrEmpty(data) ? nodes : SkillsScreen.Over(nodes, null, SkillsPaths.SharedNodes(data), SkillsPaths.AppNodes(data, game));
        }

        internal static string[] GraphNames(string game)
        {
            if (!string.IsNullOrEmpty(SkillsPaths.Data) && !string.IsNullOrWhiteSpace(game))
            try
            {
                string folder = SkillsPaths.AppGraphs(SkillsPaths.Data, game);
                if (Directory.Exists(folder))
                    return Directory.EnumerateFiles(folder, "*.graph.json").Take(FilesMost)
                        .Select(path => Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path)))
                        .Where(n => NameProblem(n) == null).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new string[0];
        }

        internal static string GraphText(string game, string name)
        {
            if (string.IsNullOrEmpty(SkillsPaths.Data) || string.IsNullOrWhiteSpace(game) || NameProblem(name) != null) return null;
            try
            {
                var file = new FileInfo(Path.Combine(SkillsPaths.AppGraphs(SkillsPaths.Data, game), name + ".graph.json"));
                if (file.Exists && file.Length <= FileMost && (file.Attributes & FileAttributes.ReparsePoint) == 0)
                    return File.ReadAllText(file.FullName, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        // Settings only. A successful cue does not establish that a whole procedure works.
        // Keep the owner's choice through further edits, independently of the previous save.
        internal sealed class Versions
        {
            private const int Most = 32;
            private static readonly Dictionary<string, Versions> copies = new Dictionary<string, Versions>(StringComparer.OrdinalIgnoreCase);
            private static int generation;
            private static string profile;
            private static int starting;

            internal readonly string Game, Name, Current, Previous, Kept;
            private readonly int session;
            private readonly string data;
            private string Key { get { return Game + "\n" + Name; } }

            private Versions(string game, string name, string current, string previous, string kept)
            {
                Game = game;
                Name = name;
                Current = current;
                Previous = previous;
                Kept = kept;
                session = generation;
                data = profile;
            }

            // Use the same lock for manual changes and tool saves.
            private static bool Ready(string owner)
            {
                if (generation != SkillsExamples.Generation || profile != SkillsPaths.Data)
                {
                    generation = SkillsExamples.Generation;
                    profile = SkillsPaths.Data;
                    copies.Clear();
                }
                return !string.IsNullOrEmpty(owner) && owner == profile && SkillsExamples.Private;
            }

            internal static Versions Open(string owner, string game, string name, string expected)
            {
                lock (writing)
                {
                    if (!Ready(owner) || expected == null || GraphText(game, name) != expected) return null;
                    Versions item;
                    string key = game + "\n" + name;
                    if (copies.TryGetValue(key, out item) && item.Current == expected) return item;
                    if (item != null) copies.Remove(key);
                    return new Versions(game, name, expected, null, null);
                }
            }

            internal DateTime SavedAt
            {
                get
                {
                    try { return File.GetLastWriteTimeUtc(Path.Combine(SkillsPaths.AppGraphs(data, Game), Name + ".graph.json")); }
                    catch (IOException) { return DateTime.MinValue; }
                    catch (UnauthorizedAccessException) { return DateTime.MinValue; }
                }
            }

            internal bool Available
            {
                get
                {
                    lock (writing)
                    {
                        Versions item;
                        return Ready(data) && session == generation && GraphText(Game, Name) == Current &&
                            (copies.TryGetValue(Key, out item) ? item == this : Previous == null && Kept == null);
                    }
                }
            }

            private bool Store(string text, string previous, string kept)
            {
                if (copies.Count >= Most && !copies.ContainsKey(Key))
                {
                    var free = copies.Values.FirstOrDefault(v => v.Kept == null);
                    if (free == null) return false;
                    copies.Remove(free.Key);
                }
                copies[Key] = new Versions(Game, Name, text, previous, kept);
                return true;
            }

            internal static void Saved(string owner, int before, string game, string name, string old, string text)
            {
                if (!Ready(owner) || before != generation) return;
                string key = game + "\n" + name;
                Versions item;
                if (copies.TryGetValue(key, out item) && item.Current != old)
                {
                    copies.Remove(key);
                    item = null;
                }
                if (old == null || old == text) return;
                if (item == null) item = new Versions(game, name, old, null, null);
                item.Store(text, old, item.Kept);
            }

            // Account for the interval between taking a play snapshot and registering the live job.
            internal static void BeginStart() { lock (writing) starting++; }
            internal static void EndStart() { lock (writing) starting--; }

            internal bool Change(string action, string selected, out string message)
            {
                message = "Versions changed. Reopen this blueprint.";
                try
                {
                    lock (writing)
                    {
                        if (!Available) return false;
                        if (action == "forget")
                        {
                            if (!copies.Remove(Key)) return false;
                            message = "Session copies forgotten. The saved blueprint is unchanged.";
                            return true;
                        }
                        bool keep = action == "keep";
                        if (selected == null || (keep ? selected != Current :
                            action != "restore" || selected == Current || selected != Previous && selected != Kept)) return false;
                        string why;
                        if (Checked(Game, DesktopCatalog(Game), selected, out why) == null)
                        {
                            message = "Can't use this version. " + why;
                            return false;
                        }
                        if (!Available) return false;
                        if (keep)
                        {
                            if (!Store(Current, Previous, Current))
                            {
                                message = "32 blueprints already kept. Forget copies for one first.";
                                return false;
                            }
                            message = "Kept this version for this private session.";
                            return true;
                        }
                        if (starting != 0 || SkillsJobs.RunningCopy(Game, Name))
                        {
                            message = "Wait for play to start and pause this blueprint before restoring.";
                            return false;
                        }
                        string folder = SkillsPaths.AppGraphs(data, Game);
                        if (OwnerState(folder, Name) == "run") Save(folder, Path.Combine(folder, Name + ".state"), "pause");
                        if (!Available) return false;
                        Save(folder, Path.Combine(folder, Name + ".graph.json"), selected);
                        Saved(data, session, Game, Name, Current, selected);
                        ForgetReview(data, Game, Name);
                        message = "Restored and held. Review your controls and use Run when ready.";
                        return true;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                message = "Couldn't update the blueprint. Check the folder and review its pause setting.";
                return false;
            }
        }

        internal static string DesktopSave(string game, string name, string text, string original)
        {
            string data = SkillsPaths.Data;
            if (string.IsNullOrEmpty(data) || string.IsNullOrWhiteSpace(game)) return "Choose a game first.";
            if (NameProblem(name) != null) return "Not saved: " + NameProblem(name);
            try
            {
                lock (writing)
                {
                    string folder = SkillsPaths.AppGraphs(data, game);
                    if (original != GraphText(game, name) || (original == null && File.Exists(Path.Combine(folder, name + ".graph.json"))))
                        return "Not saved: the copy on disk changed. Reopen it or use another name.";
                    return Write(data, game, name, text, true);
                }
            }
            catch (IOException) { return "Couldn't save the blueprint. Check the game folder."; }
            catch (UnauthorizedAccessException) { return "No access to the blueprint folder."; }
        }

        internal static string Desktop(string game, string action, string name, string text)
        {
            string data = SkillsPaths.Data;
            if (string.IsNullOrEmpty(data) || string.IsNullOrWhiteSpace(game)) return "Choose a game first.";
            try
            {
                switch (action)
                {
                    case "try": return Try(data, game, name, text, true);
                    case "nodes": return DesktopCatalog(game).Describe();
                    case "list": return string.Join(", ", GraphNames(game));
                    case "read": return GraphText(game, name) ?? "Can't read this blueprint.";
                    case "pause": case "run": case "stop": case "review":
                        return Manage(data, game, action, name, SkillsJobs.LiveFor(game), true, text);
                    default: return "Choose a blueprint action.";
                }
            }
            catch (IOException) { return "Couldn't reach the blueprint files."; }
            catch (UnauthorizedAccessException) { return "No access to the blueprint folder."; }
        }

        private static readonly Dictionary<string, string> reviews = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static void ForgetReview(string profile, string game, string name)
        {
            lock (reviews) reviews.Remove(profile + "\n" + game + "\n" + name);
        }

        internal static void RecordReview(string profile, string game, string name, string summary)
        {
            lock (reviews)
            {
                if (reviews.Count >= FilesMost) reviews.Remove(reviews.Keys.First());
                reviews[profile + "\n" + game + "\n" + name] = Cut(summary, ResultMost);
            }
        }

        // Manual choices persist. The model can control its own play session only.
        private static string OwnerState(string folder, string name)
        {
            var info = new FileInfo(Path.Combine(folder, name + ".state"));
            try
            {
                if (info.Length > 12 || (info.Attributes & FileAttributes.ReparsePoint) != 0) return "stop";
                string value = File.ReadAllText(info.FullName);
                return value == "run" || value == "pause" ? value : "stop";
            }
            catch (FileNotFoundException) { return "run"; }
            catch (DirectoryNotFoundException) { return "run"; }
        }

        private static string Manage(string data, string game, string action, string name, SkillsJob job, bool owner, string expected = null)
        {
            if (NameProblem(name) != null) return "Choose a saved blueprint.";
            string folder = SkillsPaths.AppGraphs(data, game);
            lock (writing)
            {
                string state = OwnerState(folder, name);
                SkillsGraph replacement = null;
                if (action == "run")
                {
                    if (!owner && state != "run") return "Held by the player in Game controls.";
                    string refused;
                    string saved = GraphText(game, name);
                    if (owner && expected != null && expected != saved) return "The saved blueprint changed. Reopen it before running.";
                    replacement = Checked(game, owner ? DesktopCatalog(game) : Catalog(data, game), saved, out refused);
                    if (replacement == null) return "Can't run: " + refused;
                    replacement.SavedName = name;
                }
                if (owner && action != "review")
                {
                    if (!File.Exists(Path.Combine(folder, name + ".graph.json"))) return "Choose a saved blueprint.";
                    Save(folder, Path.Combine(folder, name + ".state"), action);
                    state = action;
                }
                string status = "Player setting: " + state + ". ";
                if (job == null || !job.Live || !string.Equals(job.App, game, StringComparison.OrdinalIgnoreCase))
                {
                    string summary;
                    if (owner && action == "review")
                        lock (reviews) if (reviews.TryGetValue(data + "\n" + game + "\n" + name, out summary))
                            return status + "Last session. " + summary;
                    return status + (owner && action == "run" ? "Ready for the next authorised play session." : "No active play session.");
                }
                return status + Cut(job.Control(action, name, replacement, owner) ?? "Play ended.", ResultMost);
            }
        }

        private static string List(string data, string game)
        {
            string folder = SkillsPaths.AppGraphs(data, game);
            string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.graph.json") : new string[0];
            if (files.Length == 0) return "No reflexes saved for " + game + " yet.";
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            SkillsCatalog catalog = Catalog(data, game);
            StringBuilder lines = new StringBuilder("Reflexes for " + game + ":\n");
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - ".graph.json".Length);
                string refused = "too-big";
                SkillsGraph graph = new FileInfo(file).Length > catalog.Rules.FileMost ? null : SkillsGraph.Load(File.ReadAllText(file, Encoding.UTF8), catalog, out refused);
                if (graph != null) refused = Problem(graph);
                lines.Append(name + ": " + (graph == null ? 0 : graph.Pages.Sum(p => p.Nodes.Count)) + " nodes" + (refused == null ? "" : ", refused (" + refused + ")") + "\n");
                if (lines.Length > ResultMost) break;
            }
            return Cut(lines.ToString().TrimEnd(), ResultMost);
        }

        private static string Read(string data, string game, string name)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Couldn't read it: " + problem + ".";
            string file = Path.Combine(SkillsPaths.AppGraphs(data, game), name + ".graph.json");
            if (!File.Exists(file)) return "There's no reflex called " + name + " for " + game + ".";
            if (new FileInfo(file).Length > FileMost) return "Couldn't read it: too-big: " + (FileMost / 1024) + " KB at most.";
            return Cut(File.ReadAllText(file, Encoding.UTF8), LongResultMost);
        }

        // Checked against this game's catalog, then saved through a spare file so a half-written one never loads.
        private static string Write(string data, string game, string name, string json, bool desktop = false)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Not saved: " + problem + ".";
            string refused;
            SkillsGraph graph = Checked(game, desktop ? DesktopCatalog(game) : Catalog(data, game), json, out refused);
            if (graph == null) return "Not saved: " + refused + ".";
            string folder = SkillsPaths.AppGraphs(data, game), file = Path.Combine(folder, name + ".graph.json");
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.graph.json") >= FilesMost) return "Not saved: reflexes-full: " + FilesMost + " reflexes is the most for one game; change one instead.";
                if (desktop && !File.Exists(file)) Save(folder, Path.Combine(folder, name + ".state"), "pause");
                int session = SkillsExamples.Generation;
                string old = data == SkillsPaths.Data && SkillsExamples.Private ? GraphText(game, name) : null;
                Save(folder, file, json);
                Versions.Saved(data, session, game, name, old, json);
            }
            return "Saved reflex " + name + " for " + game + ". Use Run to apply it. The next start respects the player setting.";
        }

        // Runs a graph for 3 s of game time outside any job: the guard refuses every act, so it reports what it would do.
        private static string Try(string data, string game, string name, string json, bool desktop = false)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                string problem = NameProblem(name);
                if (problem != null) return "Couldn't try it: " + problem + ".";
                string file = Path.Combine(SkillsPaths.AppGraphs(data, game), name + ".graph.json");
                if (!File.Exists(file)) return "There's no reflex called " + name + " for " + game + ".";
                if (new FileInfo(file).Length > FileMost) return "Couldn't try it: too-big: " + (FileMost / 1024) + " KB at most.";
                json = File.ReadAllText(file, Encoding.UTF8);
            }
            string refused;
            SkillsGraph graph = Checked(game, desktop ? DesktopCatalog(game) : Catalog(data, game), json, out refused);
            if (graph == null) return "Couldn't try it: " + refused + ".";
            SkillsEyes eyes = SkillsJobs.EyesForApp(game);
            int rate = eyes != null ? eyes.Rate : SkillsRunner.Rate;
            SkillsBrain brain = new SkillsBrain(graph, eyes, 7);
            SkillsLists.Load(game).Bind(brain);
            int ticks = (int)Math.Round(TrySeconds * rate);
            Dictionary<string, int> reached = new Dictionary<string, int>(), acts = new Dictionary<string, int>();
            List<string> other = new List<string>();
            // Count at dispatch. A single tick can exceed the log, and a trial needs no full trace.
            brain.Reached = type => { int n; reached.TryGetValue(type, out n); reached[type] = n + 1; };
            brain.TrialAct = hook => { int n; acts.TryGetValue(hook, out n); acts[hook] = n + 1; };
            for (int i = 0; i < ticks && !brain.Stopped; i++)
            {
                brain.Tick(1.0 / rate);
                foreach (string line in brain.Log)
                    if (other.Count < 8 && !other.Contains(line)) other.Add(line);
                brain.Log.Clear();
            }
            StringBuilder said = new StringBuilder("Tried it for " + TrySeconds + " s of game time at " + rate + " a second, " + (eyes == null ? "seeing nothing" : "seeing what the running job sees now") + ", acting on nothing. ");
            if (desktop && graph.Pages.Any(page => page.Nodes.Any(n => n.Type == "holdkey" || n.Type == "holdmouse") &&
                page.Nodes.Any(n => n.Type == "colour" && page.Nodes.Any(stop => stop.Type == "stop" && page.Next(n.Id, "") == stop.Id))))
                said.Append("Game Link waits for release. With Run, holds can overlap. Add Wait for separate moves. ");
            said.Append(brain.Stopped ? "It stopped itself. " : "");
            said.Append("Reached: " + (reached.Count == 0 ? "nothing" : string.Join(", ", reached.OrderByDescending(r => r.Value).Select(r => r.Key + " " + r.Value).ToArray())) + ". ");
            said.Append("Would act: " + (acts.Count == 0 ? "never" : string.Join(", ", acts.Select(a => a.Key + " " + a.Value + " times").ToArray())) + ". ");
            if (brain.Vars.Count > 0) said.Append("Vars at the end: " + string.Join(", ", brain.Vars.Select(v => v.Key + " = " + SkillsData.Shown(v.Value)).ToArray()) + ". ");
            if (other.Count > 0) said.Append("Its log: " + string.Join(" | ", other.Take(8).ToArray()) + ".");
            return Cut(said.ToString().Trim(), ResultMost);
        }

        // A node made from existing nodes and hooks, data only. A game's own is checked against that game's nodes; a shared
        // one against the shared nodes alone, and its name against every game's own, so no game's graphs break.
        private static string Node(string data, string game, string name, string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "Not saved: give the node's JSON in text.";
            if (Encoding.UTF8.GetByteCount(json) > FileMost) return "Not saved: too-big.";
            // Its type names it; "shared": true puts it with every game's nodes and is not part of the node.
            string type = name;
            bool shared = false;
            try
            {
                Dictionary<string, object> fields = new JavaScriptSerializer { MaxJsonLength = FileMost * 2 }.DeserializeObject(json) as Dictionary<string, object>;
                object value;
                if (fields != null && fields.TryGetValue("type", out value)) type = value as string;
                if (fields != null && fields.TryGetValue("shared", out value))
                {
                    shared = value is bool && (bool)value;
                    fields.Remove("shared");
                    json = new JavaScriptSerializer { MaxJsonLength = FileMost * 2 }.Serialize(fields);
                }
            }
            catch (Exception) { }
            string problem = NameProblem(type);
            if (problem != null) return "Not saved: " + problem + ".";
            string folder = shared ? SkillsPaths.SharedNodes(data) : SkillsPaths.AppNodes(data, game), file = Path.Combine(folder, type + ".node.json");
            // Changing a node of hers checks the new one against every other node, not against its old self.
            SkillsCatalog catalog = shared ? SkillsScreen.Over(Base ?? SkillsScreen.Shipped(), file, SkillsPaths.SharedNodes(data)) : Catalog(data, game, file);
            string taken = shared ? TakenBy(data, type) : null;
            if (taken != null) return "Not saved: repeated-name: " + taken + " has its own node called " + type + ".";
            SkillsCatalog with = catalog.With(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(type + ".node.json", json) });
            string refused = with.Refused.FirstOrDefault();
            if (refused != null) return "Not saved: " + refused.Substring(refused.IndexOf(": ", StringComparison.Ordinal) + 2) + ".";
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.node.json") >= FilesMost) return "Not saved: nodes-full: " + FilesMost + " nodes is the most here; change one instead.";
                Save(folder, file, json);
            }
            return "Saved node " + type + (shared ? " for every game" : " for " + game) + ". Reflexes can use it from now on.";
        }

        // A file for the planner to read: what's needed, in her words. Nothing is sent anywhere.
        private static string Request(string data, string game, string name, string json)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Not asked: " + problem + ".";
            if (string.IsNullOrWhiteSpace(json)) return "Not asked: give the request's JSON in text, with need, ins, outs, game and seen.";
            if (Encoding.UTF8.GetByteCount(json) > FileMost) return "Not asked: too-big.";
            string refused = Catalog(data, game).CheckRequest(json);
            if (refused != null) return "Not asked: " + refused + ".";
            string folder = SkillsPaths.RequestFolder(data), file = Path.Combine(folder, SkillsPaths.Folder(game) + " - " + name + ".request.json");
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.request.json") >= FilesMost) return "Not asked: requests-full: " + FilesMost + " requests are waiting already.";
                Save(folder, file, json);
            }
            return "Asked for " + name + ". It needs code, so it comes in a later build; until then, build with the nodes there are.";
        }

        // The graph if it loads against this game's catalog and passes the tool's own limits, or null with why.
        internal static SkillsGraph Checked(string data, string game, string json, out string refused)
        {
            return Checked(game, Catalog(data, game), json, out refused);
        }

        internal static SkillsGraph Checked(string game, SkillsCatalog catalog, string json, out string refused)
        {
            if (string.IsNullOrWhiteSpace(json)) { refused = "unreadable: give the graph's JSON in text"; return null; }
            if (Encoding.UTF8.GetByteCount(json) > catalog.Rules.FileMost) { refused = "too-big: " + (catalog.Rules.FileMost / 1024) + " KB at most"; return null; }
            SkillsGraph graph = SkillsGraph.Load(json, catalog, out refused);
            if (graph == null) return null;
            graph.Revision = SkillsLessons.Id(json);
            refused = Problem(graph) ?? SkillsIdent.Prepare(graph, game) ?? SkillsPlaces.Validate(graph);
            return refused == null ? graph : null;
        }

        // Take one snapshot at game start. A malformed save cannot turn a dry run into a live graph.
        internal static List<SkillsGraph> Saved(string data, string game)
        {
            List<SkillsGraph> graphs = new List<SkillsGraph>();
            if (string.IsNullOrWhiteSpace(data) || string.IsNullOrWhiteSpace(game)) return graphs;
            string folder = SkillsPaths.AppGraphs(data, game);
            if (!Directory.Exists(folder)) return graphs;
            string[] files = Directory.EnumerateFiles(folder, "*.graph.json").Take(FilesMost).ToArray();
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            if (files.Length == 0) return graphs;
            SkillsCatalog catalog = Catalog(data, game);
            int templates = 0;
            foreach (string file in files)
            {
                try
                {
                    FileInfo info = new FileInfo(file);
                    if (info.Length > FileMost || (info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (NameProblem(info.Name.Substring(0, info.Name.Length - ".graph.json".Length)) != null) continue;
                    string refused;
                    SkillsGraph graph = Checked(game, catalog, File.ReadAllText(file, Encoding.UTF8), out refused);
                    string saved = info.Name.Substring(0, info.Name.Length - ".graph.json".Length);
                    if (graph == null || OwnerState(folder, saved) != "run") continue;
                    int count = SkillsIdent.Count(graph);
                    if (templates + count > SkillsIdent.Most) continue;
                    templates += count;
                    graph.SavedName = saved;
                    graphs.Add(graph);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return graphs;
        }

        private static string Problem(SkillsGraph graph)
        {
            // A saved blueprint must reopen in Game controls, even if its first page is blank.
            if (graph.Pages.Count == 0) return "bad-page: add at least one blueprint page";
            int nodes = graph.Pages.Sum(p => p.Nodes.Count);
            if (nodes > NodesMost) return "too-many-nodes: " + nodes + ", " + NodesMost + " at most";
            if (graph.Lesson != null)
            {
                int hands = 0;
                bool trigger = false;
                foreach (SkillsNode node in graph.Pages.SelectMany(p => p.Nodes))
                {
                    string hook = graph.Catalog.Find(node.Type).Hook ?? "";
                    if (hook.StartsWith("hands.", StringComparison.Ordinal) && hook != "hands.letgo") hands++;
                    if (hook == "eyes.seen" && string.Equals(SkillsData.Text(SkillsData.Field(node.Set, "label")),
                        graph.Lesson[0], StringComparison.OrdinalIgnoreCase)) trigger = true;
                }
                if (!trigger || hands != 1) return "bad-lesson: use Seen with the start label and one hand action";
            }
            return SkillsGraph.WaitlessLoop(graph);
        }

        // The first game or app with its own node of this name, or null.
        private static string TakenBy(string data, string type)
        {
            string root = SkillsPaths.Root(data);
            if (!Directory.Exists(root)) return null;
            foreach (string app in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(app);
                if (string.Equals(name, SkillsPaths.Shared, StringComparison.OrdinalIgnoreCase) || string.Equals(name, SkillsPaths.Requests, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(Path.Combine(app, SkillsPaths.Shared, type + ".node.json"))) return name;
            }
            return null;
        }

        private static int Count(string folder, string pattern) { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern).Length : 0; }

        private static void Save(string folder, string file, string text)
        {
            Directory.CreateDirectory(folder);
            string spare = file + ".saving";
            File.WriteAllText(spare, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(spare, file, null);
            else File.Move(spare, file);
        }

        private static string Cut(string text, int most) { return text.Length <= most ? text : text.Substring(0, most - 20) + "\n... (cut short)"; }
    }
}
