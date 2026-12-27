using System;
using System.Collections.Generic;
using System.IO;

namespace DesktopNeon
{
    // What an update sets aside: mods built into her now, ones that break this build, and ones the fix book refuses or
    // holds. Each goes to mods/_old with its folders, so she never reads it; she herself keeps no such list.
    internal static class RetiredMods
    {
        private static readonly string[] Named =
        {
            "hearing-log", "focus-mode",
            // Her tone comes from her personalities and her vibe, not a mod.
            "yuno-tone-presets",
            "hair-down",
            // It reaches into her windows: on a tester's PC it shrank the Mainframe and her mini player to 2 by 2.
            "better-toolbar-capri"
        };

        internal static HashSet<string> Ids()
        {
            HashSet<string> ids = new HashSet<string>(Named, StringComparer.OrdinalIgnoreCase);
            try
            {
                Dictionary<string, ModFixes.Fix> book = ModFixes.Loaded();
                if (book != null)
                    foreach (KeyValuePair<string, ModFixes.Fix> one in book)
                        if (one.Value != null && (one.Value.Verdict == "rejected" || one.Value.Verdict == "held"))
                        {
                            ids.Add(one.Key);
                            if (!string.IsNullOrEmpty(one.Value.File)) ids.Add(Path.GetFileNameWithoutExtension(one.Value.File));
                        }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return ids;
        }

        // The ones in a mods folder moved into its _old, with the folder a mod lives in or its unpacked and data folders
        // beside it; how many were moved.
        internal static int SetAside(string mods)
        {
            if (string.IsNullOrEmpty(mods) || !Directory.Exists(mods)) return 0;
            HashSet<string> ids = Ids();
            string aside = Path.Combine(mods, "_old");
            string asideIn = Path.GetFullPath(aside).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            int moved = 0;
            foreach (string file in Directory.GetFiles(mods, "*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file), id = Path.GetFileNameWithoutExtension(file);
                if (!ext.StartsWith(".neon-", StringComparison.OrdinalIgnoreCase) && !ext.StartsWith(".capri-", StringComparison.OrdinalIgnoreCase)) continue;
                if (!ids.Contains(id) || !File.Exists(file) || Path.GetFullPath(file).StartsWith(asideIn, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    Directory.CreateDirectory(aside);
                    string home = Path.GetDirectoryName(file);
                    if (string.Equals(Path.GetFileName(home), id, StringComparison.OrdinalIgnoreCase) && !string.Equals(Path.GetFullPath(home), Path.GetFullPath(mods), StringComparison.OrdinalIgnoreCase))
                        Directory.Move(home, Free(Path.Combine(aside, Path.GetFileName(home))));
                    else
                    {
                        File.Move(file, Free(Path.Combine(aside, Path.GetFileName(file))));
                        foreach (string beside in new[] { id, id + "-data", id + "-skin" })
                        {
                            string folder = Path.Combine(home, beside);
                            if (Directory.Exists(folder)) Directory.Move(folder, Free(Path.Combine(aside, beside)));
                        }
                    }
                    moved++;
                }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            }
            return moved;
        }

        // A name in _old not yet taken: an earlier one set aside keeps its place.
        private static string Free(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            for (int i = 2; ; i++)
            {
                string next = path + " (" + i + ")";
                if (!File.Exists(next) && !Directory.Exists(next)) return next;
            }
        }
    }

    // D-007: mods the mods repo's index pulls, with why. Installed, one is switched off and can't be turned on; in the
    // directory it isn't listed.
    internal static class ModsOff
    {
        internal const string Breaks = "it doesn't work with this DesktopNeon";

        private static readonly Dictionary<string, string> pulled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object gate = new object();
        private static string keptIn;
        internal const string KeptFile = "pulled.txt";

        // Why it stays off, or null for a mod that may run here.
        // Leave historic installations and their saves where they are. Disable only the retired launchers.
        internal static bool RetiredTown(string id)
        {
            switch ((id ?? "").ToLowerInvariant())
            {
                case "neon-town": case "neoni-town": case "neoni-dive": return true;
                default: return false;
            }
        }

        internal static string Why(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (RetiredTown(id)) return "this town has retired";
            string why;
            lock (gate) return pulled.TryGetValue(id, out why) ? why : null;
        }

        // The repo's pulls from the last directory read, kept in her mods folder so they hold before the next one.
        internal static void Folder(string mods)
        {
            keptIn = string.IsNullOrEmpty(mods) ? null : Path.Combine(mods, KeptFile);
            if (keptIn == null || !File.Exists(keptIn)) return;
            try
            {
                lock (gate)
                    foreach (string line in File.ReadAllLines(keptIn))
                    {
                        string[] parts = line.Split('\t');
                        if (parts.Length == 2 && parts[0].Length > 0) pulled[parts[0]] = parts[1];
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // From the repo's index: "off" with its reason, for every DesktopNeon or for those below "below".
        internal static bool Pulls(string reason, string below)
        {
            if (string.IsNullOrEmpty(reason)) return false;
            Version under, built;
            if (string.IsNullOrEmpty(below) || !Version.TryParse(below, out under)) return true;
            return Version.TryParse(Companion.Built, out built) && built < under;
        }

        internal static void Pulled(Dictionary<string, string> fromIndex)
        {
            lock (gate)
            {
                pulled.Clear();
                foreach (KeyValuePair<string, string> one in fromIndex) pulled[one.Key] = one.Value;
                if (keptIn == null) return;
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> one in pulled) lines.Add(one.Key + "\t" + one.Value.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '));
                try { File.WriteAllLines(keptIn, lines.ToArray()); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
