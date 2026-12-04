using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    // D-007: mods that stay off on this Capri, with why: ones built into her now, and ones that break this build. Installed, one
    // is switched off and can't be turned on; in the directory it isn't listed. The mods repo's index can pull more.
    internal static class ModsOff
    {
        internal const string BuiltIn = "it overlaps what Capri does herself";
        internal const string Breaks = "it doesn't work with this Capri";

        private static readonly Dictionary<string, string> carried = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "hearing-log", BuiltIn },
            { "focus-mode", BuiltIn },
            // Her tone comes from her personalities and her vibe, not a mod.
            { "yuno-tone-presets", BuiltIn },
            { "hair-down", Breaks },
            // It reaches into her windows: on a tester's PC it shrank the Mainframe and her mini player to 2 by 2.
            { "better-toolbar-capri", Breaks },
        };

        private static readonly Dictionary<string, string> pulled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object gate = new object();
        private static string keptIn;
        internal const string KeptFile = "pulled.txt";

        // Why it stays off, or null for a mod that may run here.
        internal static string Why(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string why;
            if (carried.TryGetValue(id, out why)) return why;
            lock (gate) if (pulled.TryGetValue(id, out why)) return why;
            // The fix book's refusals by id, so one installed before the book turned it away goes off at her start too.
            try
            {
                ModFixes.Fix fix;
                Dictionary<string, ModFixes.Fix> book = ModFixes.Loaded();
                if (book != null && book.TryGetValue(id, out fix) && fix != null && (fix.Verdict == "rejected" || fix.Verdict == "held"))
                    return string.IsNullOrEmpty(fix.Why) ? Breaks : fix.Why.TrimEnd('.');
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return null;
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

        // From the repo's index: "off" with its reason, for every Capri or for those below "below".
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
