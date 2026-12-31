using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    // Watch and learn: her own program runs again as a pilot that only watches the game, never pressing
    // a key. Her windows let clicks through while it runs, and what it learned joins the game's notes.
    internal static class LearnFromMe
    {
        private static readonly object gate = new object();
        private static Process pilot;
        private static string watching, watchFolder, stopName;

        // What holds her task panel while she watches, and the line she says when watching ends.
        internal static readonly object Token = new object();
        internal static Action<string> Finished = delegate { };

        // Asked how it is going while she watches, she says so instead of chatting.
        private static readonly Regex StatusAsk = new Regex(@"^(?:(?:hey |ok |okay )?(?:neon|capri)[,!]?\s+)?(?:are you (?:still )?(?:learning|watching|recording|taking notes)(?: (?:me|this game|the game|it))?|(?:still|you still) (?:learning|watching|recording)|what are you (?:doing|learning)(?: now)?|how(?:'s| is) (?:the )?(?:learning|watching) going|how many notes(?: do you have)?)[.!?]*$", RegexOptions.IgnoreCase);

        internal static string Watching { get { lock (gate) return pilot != null ? watching : null; } }

        // How many things she has noted in this watch, from the newest section of her watched file.
        private static int Noted(string folder)
        {
            try
            {
                string file = Path.Combine(folder ?? "", "watched.md");
                if (folder == null || !File.Exists(file)) return 0;
                string text = File.ReadAllText(file);
                int last = text.LastIndexOf("\n## Watched", StringComparison.Ordinal);
                return Regex.Matches(last < 0 ? text : text.Substring(last), @"(?m)^1\. ").Count;
            }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }

        internal static string Status()
        {
            string game, folder, stop;
            lock (gate) { if (pilot == null) return null; game = watching; folder = watchFolder; stop = stopName; }
            int noted = Noted(folder);
            return "Still watching you play " + game + ": " + (noted == 1 ? "1 thing" : noted + " things") + " noted so far." + (stop == null ? "" : " " + stop + " in the game stops me.");
        }

        // Her windows' click-through is checked again when a pilot starts or ends.
        internal static Action Changed = delegate { };
        internal static Func<Process, bool> Begin = child => child.Start();

        private static readonly Regex Asked = new Regex(@"^(?:(?:hey |ok |okay )?(?:neon|capri)[,!]?\s+)?(?:(?:can|could|would|will) you\s+|please\s+)?" +
            @"(?:learn (?:this|the|my) game|learn (?:from|off|by watching) me|watch (?:me|how i) play(?: (?:this game|the game|this|it))?|watch and learn|" +
            @"take notes (?:on|while|as) (?:i|me) play(?:ing)?(?: (?:this game|this|it))?)(?:,? please)?[.!?]*$", RegexOptions.IgnoreCase);

        internal static ToolArguments Request(string text)
        {
            string asked = (text ?? "").Trim();
            return Asked.IsMatch(asked) || Running && StatusAsk.IsMatch(asked) ? new ToolArguments { Action = "learn" } : null;
        }

        internal const string ParentVariable = "DESKTOPNEON_WATCH_PARENT";

        internal static bool Running { get { lock (gate) return pilot != null; } }

        internal static string Start()
        {
            if (Running) return Status() ?? "I'm not watching anything now.";
            if (GameNotes.Folder == null) return "My game notes aren't ready yet. Ask me again in a moment.";
            string game, root;
            int pid;
            if (!GameInFront(out game, out pid, out root))
                return "Open " + string.Join(", ", OfflineGame.Names.Take(OfflineGame.Names.Length - 1)) + " or " + OfflineGame.Names.Last() + ", then ask me to watch you play.";
            string folder = Path.Combine(GameNotes.Folder, "learning", Path.GetFileNameWithoutExtension(GameNotes.Place(game)));
            try
            {
                Directory.CreateDirectory(folder);
                string intent = Path.Combine(folder, "intent.txt"), free = Path.Combine(folder, "free-brains.on");
                if (!File.Exists(intent)) File.WriteAllText(intent, "Watch the player play " + game + " and learn from them.\n");
                if (Keyless.On()) { if (!File.Exists(free)) File.WriteAllText(free, ""); }
                else if (File.Exists(free)) File.Delete(free);
                GameNotes.Add(game);
            }
            catch (IOException) { return "I couldn't make my notes for " + game + "."; }
            catch (UnauthorizedAccessException) { return "I couldn't make my notes for " + game + "."; }

            string self, parent;
            using (Process own = Process.GetCurrentProcess()) { self = own.MainModule.FileName; parent = own.Id + " " + own.StartTime.ToUniversalTime().Ticks; }
            Process child = new Process { EnableRaisingEvents = true, StartInfo = new ProcessStartInfo(self,
                "--offline-game observe " + Quote(game) + " " + Quote(root) + " " + pid + " " + Quote(folder) + " 1")
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(self) } };
            // The pilot ends itself once she is gone, so a quit or an update never leaves it recording.
            child.StartInfo.EnvironmentVariables[ParentVariable] = parent;
            child.Exited += delegate { Ended(child, game, folder, root); };
            DateTime asked = DateTime.UtcNow;
            lock (gate) { SkillsExamples.EndPrivateReview(); pilot = child; watching = game; watchFolder = folder; stopName = null; }
            // Her reflexes stand down while she watches, so only the player's moves are on the game.
            SkillsJobs.StopEvery("Watching the player");
            Changed();
            bool began;
            try { began = Begin(child); }
            catch (Exception error) { if (!(error is InvalidOperationException || error is System.ComponentModel.Win32Exception)) throw; began = false; }
            if (!began) { Ended(child, game, folder, root); return "I couldn't start watching " + game + "."; }
            string stop = StopKey(child, folder, game, asked);
            if (stop == null) return "I couldn't start watching " + game + ".";
            lock (gate) if (pilot == child) stopName = stop;
            Changed();
            return "Watching you play " + game + ". " + stop + " in the game stops me.";
        }

        // The pilot picks its stop key from the game's own bindings and writes it down; Factorio's comes from its settings.
        private static string StopKey(Process child, string folder, string game, DateTime asked)
        {
            string file = Path.Combine(folder, "stopkey.txt");
            // Her window's own thread never waits: it says the key the last watch used, or the usual one.
            if (System.Windows.Forms.Application.MessageLoop)
            {
                try { return File.Exists(file) ? Named(File.ReadAllText(file).Trim()) : game == "Factorio" ? "Backspace" : "Esc"; }
                catch (IOException) { return game == "Factorio" ? "Backspace" : "Esc"; }
            }
            for (int waited = 0; game == "Factorio" && waited < 8000; waited += 100)
            {
                if (Exited(child)) return null;
                try { if (File.Exists(file) && File.GetLastWriteTimeUtc(file) >= asked.AddSeconds(-1)) return Named(File.ReadAllText(file).Trim()); }
                catch (IOException) { }
                Thread.Sleep(100);
            }
            return Exited(child) ? null : game == "Factorio" ? "Backspace" : "Esc";
        }

        // In the pilot: whether the program that started it is still running, the same one by its start time.
        internal static bool ParentGone()
        {
            string[] parent = (Environment.GetEnvironmentVariable(ParentVariable) ?? "").Split(' ');
            int pid;
            long started;
            if (parent.Length != 2 || !int.TryParse(parent[0], out pid) || !long.TryParse(parent[1], out started)) return false;
            try { using (Process her = Process.GetProcessById(pid)) return her.HasExited || her.StartTime.ToUniversalTime().Ticks != started; }
            catch (Exception error) { if (!(error is ArgumentException || error is InvalidOperationException || error is System.ComponentModel.Win32Exception)) throw; return true; }
        }

        private static string Named(string stop) { return stop == "backspace" ? "Backspace" : stop == "enter" ? "Enter" : "Esc"; }

        private static bool Exited(Process child)
        {
            try { return child.HasExited; }
            catch (InvalidOperationException) { return true; }
        }

        // Ended runs once whichever way the pilot stops, so a crash or a kill gives her windows back too.
        private static void Ended(Process child, string game, string folder, string root)
        {
            bool began;
            lock (gate)
            {
                if (pilot != child) return;
                // Only a watch whose stop key she told them really began; a failed start says so itself.
                began = stopName != null;
                pilot = null;
                watching = watchFolder = stopName = null;
            }
            Changed();
            try { Keep(game, folder, root); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (!began) return;
            int noted = Noted(folder);
            Finished("I stopped watching you play " + game + ". " + (noted == 1 ? "1 thing" : noted + " things") + " noted, and they're in my " + game + " notes.");
        }

        // The pilot's lessons from watching join the game's own notes, which every later game job reads.
        private static void Keep(string game, string folder, string root)
        {
            string notes = Path.Combine(folder, "notes", Path.GetFileName(GameNotes.Place(game)));
            if (!File.Exists(notes)) return;
            Dictionary<string, string> recipes = Recipes(game, root);
            foreach (string line in File.ReadAllLines(notes))
                if (line.StartsWith("- Watched the player: ", StringComparison.Ordinal))
                {
                    string kept = Checked(line.Substring(2), recipes);
                    if (kept != null) GameNotes.Learn(game, kept);
                }
        }

        // The game's own recipes, read only from its data, by a name with no spaces or dashes, each
        // as "5x stone". Empty for a game without readable recipe data.
        internal static Dictionary<string, string> Recipes(string game, string root)
        {
            var found = new Dictionary<string, string>();
            string file = root == null || game != "Factorio" ? null : Path.Combine(root, @"data\base\prototypes\recipe.lua");
            if (file == null || !File.Exists(file)) return found;
            string text;
            try { text = File.ReadAllText(file); }
            catch (IOException) { return found; }
            catch (UnauthorizedAccessException) { return found; }
            foreach (Match recipe in Regex.Matches(text, @"type\s*=\s*""recipe"",\s*name\s*=\s*""([^""]+)""[^{}]*?ingredients\s*=\s*\{\s*((?:\{[^{}]*\}\s*,?\s*)*)\}"))
            {
                var parts = Regex.Matches(recipe.Groups[2].Value, @"name\s*=\s*""([^""]+)""\s*,\s*amount\s*=\s*(\d+)").Cast<Match>()
                    .Select(m => m.Groups[2].Value + "x " + m.Groups[1].Value.Replace('-', ' ')).ToList();
                if (parts.Count > 0) found[Key(recipe.Groups[1].Value)] = string.Join(" and ", parts);
            }
            return found;
        }

        private static string Key(string name) { return Regex.Replace((name ?? "").ToLowerInvariant(), @"[^a-z0-9]", ""); }

        // A watched line that says what a craft takes is checked against the game's recipe: right
        // as it is, put right from the recipe, or kept as it was when the game has no such recipe.
        internal static string Checked(string line, Dictionary<string, string> recipes)
        {
            Match claim = Regex.Match(line, @"craft ([A-Za-z][A-Za-z \-]*?) using ([^>]+)");
            if (claim.Success && recipes != null && recipes.Count > 0)
            {
                string product = claim.Groups[1].Value.Trim(), real;
                if (!recipes.TryGetValue(Key(product), out real) && !recipes.TryGetValue(Key(product).TrimEnd('s'), out real)) return line;
                var said = Regex.Matches(claim.Groups[2].Value, @"(\d+)\s*x\s*([A-Za-z][A-Za-z \-]*?)(?=\s+and\b|\s*[,(]|\s*$)").Cast<Match>().Select(m => m.Groups[1].Value + Key(m.Groups[2].Value)).OrderBy(x => x);
                var truth = Regex.Matches(real, @"(\d+)x ([a-z0-9 ]+)").Cast<Match>().Select(m => m.Groups[1].Value + Key(m.Groups[2].Value)).OrderBy(x => x);
                if (said.SequenceEqual(truth)) return line;
                return line.Substring(0, claim.Groups[2].Index) + real + line.Substring(claim.Groups[2].Index + claim.Groups[2].Length);
            }
            return line;
        }

        // The game nearest the front that she has a pilot for, by its program's own name.
        private static bool GameInFront(out string game, out int pid, out string root)
        {
            game = root = null;
            pid = 0;
            int own;
            using (Process self = Process.GetCurrentProcess()) own = self.Id;
            foreach (OpenWindow window in Hands.Windows())
            {
                int process;
                if (window.Handle == IntPtr.Zero || !IsWindow(window.Handle) || GetWindowThreadProcessId(window.Handle, out process) == 0 || process == own || process == 0) continue;
                string exe;
                try { using (Process found = Process.GetProcessById(process)) exe = found.MainModule.FileName; }
                catch (Exception error) { if (!(error is ArgumentException || error is InvalidOperationException || error is System.ComponentModel.Win32Exception)) throw; continue; }
                int app = Array.FindIndex(OfflineGame.Programs, one => string.Equals(one, Path.GetFileNameWithoutExtension(exe), StringComparison.OrdinalIgnoreCase));
                if (app < 0) { if (Computer.IsGame(window)) return false; continue; }
                game = OfflineGame.Names[app];
                pid = process;
                root = Path.GetDirectoryName(exe);
                // The install folder, not its bin\x64 or Versions\Base folder the program runs from.
                while (Path.GetDirectoryName(root) != null && Regex.IsMatch(Path.GetFileName(root), @"^(?:bin|binaries|x64|x86|win64|win32|release|versions|base\d+|support64)$", RegexOptions.IgnoreCase)) root = Path.GetDirectoryName(root);
                return true;
            }
            return false;
        }

        private static string Quote(string text) { return "\"" + text.TrimEnd('\\') + "\""; }

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    }
}
