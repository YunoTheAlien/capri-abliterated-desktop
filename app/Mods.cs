using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace DesktopNeon
{
    [DataContract]
    internal sealed class ModFile
    {
        [DataMember(Name = "format")] public int Format;
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "version")] public string Version;
        [DataMember(Name = "author")] public string Author;
        [DataMember(Name = "description")] public string Description;
        [DataMember(Name = "wake_names")] public string[] WakeNames;
        [DataMember(Name = "heard_as")] public string[] HeardAs;
        [DataMember(Name = "sounds_like")] public bool SoundsLike;
        [DataMember(Name = "hearing_log")] public bool HearingLog;
        [DataMember(Name = "colors")] public ModColors Colors;
        [DataMember(Name = "accessory")] public bool Accessory;
        // Imported from a wearables pack (.neon-wear), never read from its file.
        [IgnoreDataMember] internal bool Wearable;
        // What accessories were called before they had a name of their own.
        [DataMember(Name = "overlay")] public bool Overlay;
        // His skin format (Lachy, 0.9.7): a strip's own frame count and speed, and named moves she plays when asked.
        [DataMember(Name = "frames", EmitDefaultValue = false)] public ModFrames[] Frames;
        [DataMember(Name = "moves", EmitDefaultValue = false)] public ModMove[] Moves;
        // A model pack's seat: the row of its perch cells she sits on, in her cell's 384 rows; 0 is hers.
        [DataMember(Name = "seat", EmitDefaultValue = false)] public int Seat;
        // Strips a model pack draws the same as another, read from that one's picture so the pack carries one copy:
        // {"laydown_talk": "laydown"}.
        [DataMember(Name = "same", EmitDefaultValue = false)] public Dictionary<string, string> Same;
        // Personalities and moods the mod brings, each a name and the text of its .md file. One marked senpai is
        // only written with the switch at the bottom of sys.md on, into the senpai folder, like her own.
        [DataMember(Name = "personalities")] public ModPack[] Personalities;
        [DataMember(Name = "moods")] public ModPack[] Moods;
        // Format 2, a drop-in pack: slots it takes over, acts and mood terms it adds, and a name with wake names.
        [DataMember(Name = "overrides")] public ModOverride[] Overrides;
        [DataMember(Name = "adds")] public ModAdds Adds;
        [DataMember(Name = "names")] public ModNames Names;
        // "// kind: app" ("kind": "app" in a pack): software, an app or plug-in, with a tile on TOOLS and a row in its section.
        // Anything else is a mod.
        [DataMember(Name = "kind")] public string Kind;
        // "// plugs into: email": the app it needs, by id or name. Its switches sit in that app's row in Toggles, and it waits
        // off while that app is missing or off.
        [DataMember(Name = "plugs_into")] public string PlugsInto;
        // "// load after: night-owl" / "// load before: x": where it goes in the order when it is first added; their drag
        // moves it after that.
        [DataMember(Name = "load_after")] public string[] LoadAfter;
        [DataMember(Name = "load_before")] public string[] LoadBefore;
        // "// replaces: tamagotchi": a bigger mod that takes another's place. On, it switches that one off, and that
        // one never starts while it is on.
        [DataMember(Name = "replaces")] public string[] Replaces;
        // Numbers and switches for her personalities and moods, by name, laid over her stock and their own while it is on.
        [DataMember(Name = "personality_settings")] public ModSetting[] PersonalitySettings;
        // Her right-click menu laid out, one tree line each, root "menu" (moddingLogic 8.3).
        [DataMember(Name = "menu")] public string[] Menu;
        // Its Settings panels as tree lines, read as a .capri-tree file's are (plan-panel-trees 9.1).
        [DataMember(Name = "tree")] public string[] TreeLines;
        // "old > new": an id or a file kind carried to its new name, while the mod is in and on (Legacy Names).
        [DataMember(Name = "renames")] public string[] Renames;
        internal bool App { get { return Kind == "app"; } }
        internal bool Intro;
        internal string[] Permissions = new string[0];
        // A code mod's // requires: line: the mod API it needs, and other mods that must be installed and on.
        internal int NeedsApi;
        // A code mod that names colours of its own through Ui.Colour, said on its approval and its Mods row so people know.
        internal bool Colours;
        internal string[] Requires = new string[0];
        // "// section: fun": the section its switches sit in, by id; none or an unknown one, Uncategorised.
        internal string Section;
        internal string[] Games;
        // The programs a skill is for, so it is offered when one of them is in front.
        internal string[] Apps = new string[0];
        internal string Know;
        // What a code mod reaches for, read off its source when the file is read. Shown where it is approved.
        internal string[] Reaches = new string[0];
        // On DesktopNeon's checked list, as this exact file (CodeMods.cs).
        internal bool Checked;
        // Every outside address in its code, whole. Reaches names only each site; these go under it.
        internal string[] Places = new string[0];
        // Reads the clipboard or captures the screen, which have no row of their own but count as private data.
        internal bool Gathers;
        // Why its source cannot be read, or null; that source laid back out when it can be; and whether that
        // is worth a second question before it runs.
        internal string Unreadable;
        // The source itself, kept only when it can't be read, for her brain to lay out if they ask (ModReadout).
        internal string Source;
        internal string Tidy;
        internal bool AskTwice;
        // The files it carries packed into its code, from its "// assets:" line, so their packing isn't read as hidden text.
        internal string[] Assets = new string[0];
        // Pools of hers this mod says instead, by zone name. Read apart from the rest, since a JSON object
        // with names of its own does not fit a contract with fixed fields.
        internal Dictionary<string, string[]> Zones;

        // A copy for a read kept by its text: its lists are replaced, never changed in place, so they are shared.
        internal ModFile Copy() { return (ModFile)MemberwiseClone(); }
    }

    [DataContract]
    internal sealed class ModPack
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "senpai")] public bool Senpai;
        [DataMember(Name = "text")] public string Text;
    }

    // One slot a pack takes over: a heading ("lines.md > openers warm") or, with whole, a file. Senpai parts wait for
    // the switch.
    [DataContract]
    internal sealed class ModOverride
    {
        [DataMember(Name = "slot")] public string Slot;
        [DataMember(Name = "text")] public string Text;
        [DataMember(Name = "whole")] public bool Whole;
        [DataMember(Name = "senpai")] public bool Senpai;
    }

    [DataContract]
    internal sealed class ModAdds
    {
        [DataMember(Name = "acts")] public ModAct[] Acts;
        [DataMember(Name = "mood")] public ModTerm[] Mood;
    }

    // A new act: its name, kind and the like she starts with.
    [DataContract]
    internal sealed class ModAct
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "kind")] public string Kind;
        [DataMember(Name = "like")] public int Like;
    }

    // A term added to an act's worth while the pack is on, named after the pack in her mood log.
    [DataContract]
    internal sealed class ModTerm
    {
        [DataMember(Name = "act")] public string Act;
        [DataMember(Name = "add")] public int Add;
        // The personalities and moods it counts for ("Emo", "mood sleepy"); none, everyone.
        [DataMember(Name = "who")] public string[] Who;
    }

    [DataContract]
    internal sealed class ModNames
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "wake")] public string[] Wake;
    }

    [DataContract]
    internal sealed class ModFrames
    {
        [DataMember(Name = "strip")] public string Strip;
        [DataMember(Name = "fps")] public int Fps;
        // Ours over his: how many ticks each frame shows, one a frame; left out when every frame shows once.
        [DataMember(Name = "holds", EmitDefaultValue = false)] public int[] Holds;
    }

    [DataContract]
    internal sealed class ModMove
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "strip")] public string Strip;
        [DataMember(Name = "fps")] public int Fps;
        [DataMember(Name = "loop")] public bool Loop;
        // Ours over his: a step in before it, works picked at random each time, a step out after it.
        [DataMember(Name = "in", EmitDefaultValue = false)] public string In;
        [DataMember(Name = "works", EmitDefaultValue = false)] public string[] Works;
        [DataMember(Name = "out", EmitDefaultValue = false)] public string Out;
        // When it plays: her states it fills, and whether it always does (override) or takes turns with hers (rotation).
        [DataMember(Name = "when", EmitDefaultValue = false)] public string[] When;
        [DataMember(Name = "mode", EmitDefaultValue = false)] public string Mode;
        [DataMember(Name = "seated", EmitDefaultValue = false)] public bool Seated;
        [DataMember(Name = "talk", EmitDefaultValue = false)] public string Talk;
    }

    [DataContract]
    internal sealed class ModColors
    {
        [DataMember(Name = "hair")] public string Hair;
        [DataMember(Name = "accent")] public string Accent;
        [DataMember(Name = "eyes")] public string Eyes;
        [DataMember(Name = "edges")] public string Edges;
        [DataMember(Name = "body")] public string Body;
        internal string[] AsSlots() { return new[] { Hair, Accent, Eyes, Edges, Body }; }
    }

    internal sealed class Mod
    {
        internal ModFile File;
        internal string Path;
        internal bool On;
        // Own: a skill she was taught here, kept in her own skills folder rather than installed as a mod.
        internal bool Code, Changed, Skin, Skill, Own, Tree;
        // Hers: a skill she carries as her own know-how, on everywhere and never on the Mods list.
        internal bool Hers;
        internal string Hash;
        // A skill a plug-in carries: the plug-in's id and name, the skill's folder, and the other files in it read_skill opens.
        internal string Owner, From, Folder;
        internal string[] Extra = new string[0];
        // A plug-in on its own row in Mods > INSTALLED: the row's name, its cog and Remove are the plug-in's.
        internal PluginInfo Plugin;
    }

    internal sealed class ModException : Exception
    {
        internal ModException(string message) : base(message) { }
    }

    internal sealed partial class Mods
    {
        internal const string Extension = ".neon-mod";
        // Mods from before DesktopNeon, other people's among them, keep their .capri- kinds: each read as the same kind.
        internal static string Kind(string path)
        {
            string ext = Path.GetExtension(path ?? "") ?? "";
            return ext.StartsWith(".capri-", StringComparison.OrdinalIgnoreCase) ? ".neon-" + ext.Substring(7) : ext;
        }

        // The translating mod, Legacy Names: its renames, read while it is in and on, carry our old ids and our
        // files of an old kind to their new names; one whose new copy is already there is set aside in _old.
        internal const string LegacyNames = "legacy-names";

        private static List<KeyValuePair<string, string>> oldIds = new List<KeyValuePair<string, string>>(), oldKinds = new List<KeyValuePair<string, string>>();
        private static string legacyVersion;

        // Old code names carried too, so other people's mods keep compiling; on unless Legacy Names is switched off.
        internal static bool OldNamesOn = true;

        // Its renames read from her mods folder; none while it is out or off.
        internal static bool Translating(string modsFolder)
        {
            List<KeyValuePair<string, string>> ids = new List<KeyValuePair<string, string>>(), kinds = new List<KeyValuePair<string, string>>();
            string version = null;
            bool switchedOff = false;
            try
            {
                string place = Directory.Exists(modsFolder) ? Located(modsFolder, LegacyNames) : null, file = null;
                if (place != null)
                    foreach (string kind in new[] { Extension, OldKind(Extension) })
                        if (File.Exists(Path.Combine(place, LegacyNames + kind))) { file = Path.Combine(place, LegacyNames + kind); break; }
                string offFile = Path.Combine(modsFolder, OffFile);
                bool off = File.Exists(offFile) && Array.IndexOf(File.ReadAllLines(offFile), LegacyNames) >= 0;
                switchedOff = off;
                ModFile read = file != null && !off ? Read(File.ReadAllText(file)) : null;
                if (read != null)
                    foreach (string one in read.Renames ?? new string[0])
                    {
                        string[] pair = one.Split(new[] { " > " }, StringSplitOptions.None);
                        (pair[0].StartsWith(".") ? kinds : ids).Add(new KeyValuePair<string, string>(pair[0], pair[1]));
                    }
                if (read != null) version = read.Version;
            }
            catch (ModException caughtOne) { Brain.Caught(caughtOne); }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            oldIds = ids;
            oldKinds = kinds;
            legacyVersion = version;
            OldNamesOn = !switchedOff;
            return ids.Count + kinds.Count > 0;
        }

        // Ours only: other people's mods keep their names. Her plug-in packages are hers, whoever made the app inside.
        private static readonly HashSet<string> OurNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "screensaver", "tamagotchi", "neoni", "grammar", "door-intro", "menu-layout", "night-owl", "night-owl-switch",
            "settings-panel", "settings-panel-code"
        };

        // A row of a list keyed by a mod's id ("id", "id tab ...", "id space ...") under its new id.
        internal static string NewId(string row)
        {
            if (string.IsNullOrEmpty(row)) return row;
            foreach (KeyValuePair<string, string> pair in oldIds)
            {
                string old = pair.Key;
                if (row == old) return pair.Value;
                if (row.StartsWith(old, StringComparison.Ordinal) && (row[old.Length] == '\t' || row[old.Length] == ' ')) return pair.Value + row.Substring(old.Length);
            }
            return row;
        }

        internal static bool NewIdsIn(List<string> rows)
        {
            if (rows == null) return false;
            bool changed = false;
            for (int i = 0; i < rows.Count; i++) { string now = NewId(rows[i]); if (now != rows[i]) { rows[i] = now; changed = true; } }
            return changed;
        }

        // Our old ids carried once, before her mods are stocked or read: done is marked so it isn't walked again.
        internal const string IdsCarriedMark = "ids-carried.txt";

        internal static int CarryIds(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root) || !Translating(root)) return 0;
            string mark = Path.Combine(root, IdsCarriedMark), done = "carried for " + LegacyNames + " " + legacyVersion;
            try { if (File.Exists(mark) && File.ReadAllText(mark).StartsWith(done, StringComparison.Ordinal)) return 0; }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); return 0; }
            int moved = RenamedIds(root);
            try { File.WriteAllText(mark, done + ", " + moved + " moved\r\n"); }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            if (moved > 0) Brain.Log("mods", -1, "old mod ids: " + moved + " file(s) and list(s) carried to the new ids");
            return moved;
        }

        // A row carried onto an id the list already has is dropped; the row that was already new stays.
        private static bool CarriedRows(List<string> rows)
        {
            List<string> before = new List<string>(rows);
            if (!NewIdsIn(rows)) return false;
            HashSet<string> had = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < rows.Count; i++) if (rows[i] == before[i]) had.Add(RowId(rows[i]));
            for (int i = rows.Count - 1; i >= 0; i--) if (rows[i] != before[i] && had.Contains(RowId(rows[i]))) rows.RemoveAt(i);
            return true;
        }

        private static string RowId(string row)
        {
            int cut = row.IndexOfAny(new[] { ' ', '\t' });
            return cut < 0 ? row : row.Substring(0, cut);
        }

        private static int RenamedIds(string root)
        {
            int moved = 0;
            foreach (KeyValuePair<string, string> pair in oldIds)
            {
                string old = pair.Key, now = pair.Value;
                foreach (string dir in Directory.GetDirectories(root, old + "*", SearchOption.AllDirectories))
                {
                    if (InSharedApp(root, dir)) continue;
                    string name = Path.GetFileName(dir);
                    if (name != old && name != old + "-data") continue;
                    string to = Path.Combine(Path.GetDirectoryName(dir), now + name.Substring(old.Length));
                    try { if (!Directory.Exists(to)) { Directory.Move(dir, to); moved++; } }
                    catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                    catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                }
                foreach (string file in Directory.GetFiles(root, old + ".*", SearchOption.AllDirectories))
                {
                    if (InSharedApp(root, file)) continue;
                    if (file.IndexOf(Path.DirectorySeparatorChar + "_old" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    string to = Path.Combine(Path.GetDirectoryName(file), now + Path.GetFileName(file).Substring(old.Length));
                    try
                    {
                        if (!File.Exists(to)) File.Move(file, to);
                        else
                        {
                            string aside = Path.Combine(Path.Combine(root, "_old"), Path.GetFileName(file));
                            Directory.CreateDirectory(Path.GetDirectoryName(aside));
                            if (File.Exists(aside)) File.Delete(aside);
                            File.Move(file, aside);
                        }
                        moved++;
                    }
                    catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                    catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                }
            }
            foreach (string list in Directory.GetFiles(root, "*.txt"))
            {
                try
                {
                    List<string> rows = new List<string>(File.ReadAllLines(list));
                    // A signed list (approved.txt, plugins-on.txt) is read and signed again by her, never rewritten as text.
                    if (rows.Exists(row => row.StartsWith(PluginSettings.Signed, StringComparison.Ordinal)))
                    {
                        bool good;
                        rows = PluginSettings.ReadSigned(list, out good, false);
                        if (good && CarriedRows(rows)) { PluginSettings.WriteSigned(list, rows); moved++; }
                    }
                    else if (CarriedRows(rows)) { File.WriteAllLines(list, rows.ToArray()); moved++; }
                }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            }
            return moved;
        }

        internal static int Renamed(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root) || !Translating(root)) return 0;
            int moved = 0;
            foreach (KeyValuePair<string, string> renaming in oldKinds)
                foreach (string old in Directory.GetFiles(root, "*" + renaming.Key, SearchOption.AllDirectories))
                {
                    if (InSharedApp(root, old)) continue;
                    string kind = renaming.Value;
                    if (!string.Equals(Path.GetExtension(old), renaming.Key, StringComparison.OrdinalIgnoreCase) || old.IndexOf(Path.DirectorySeparatorChar + "_old" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (kind != PluginExtension && !OurNames.Contains(Path.GetFileNameWithoutExtension(old))) continue;
                    string renamed = Path.ChangeExtension(old, kind);
                    try
                    {
                        if (!File.Exists(renamed)) File.Move(old, renamed);
                        else
                        {
                            string aside = Path.Combine(Path.Combine(root, "_old"), Path.GetFileName(old));
                            Directory.CreateDirectory(Path.GetDirectoryName(aside));
                            if (File.Exists(aside)) File.Delete(aside);
                            File.Move(old, aside);
                        }
                        moved++;
                    }
                    catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                    catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                }
            if (moved > 0) Brain.Log("mods", -1, "legacy-names: " + moved + " mod file(s) renamed to their new kind");
            return moved;
        }

#if CHECKS
        // The translating pass renames our old-kind files only; other people's keep their names, and a file whose new copy
        // is already there goes to _old.
        internal static void LegacyCheck(List<string> checks)
        {
            string root = Path.Combine(Path.GetTempPath(), "capri-legacy-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "other"));
                LayLegacy(root);
                foreach (string name in new[] { "neoni.capri-code", "grammar.capri-code", @"other\hello-code.capri-code", "email.capri-plugin" }) File.WriteAllText(Path.Combine(root, name), name);
                File.WriteAllText(Path.Combine(root, "grammar.neon-code"), "laid anew");
                int moved = Renamed(root);
                bool ours = File.Exists(Path.Combine(root, "neoni.neon-code")) && File.Exists(Path.Combine(root, "email.neon-plugin")) && File.Exists(Path.Combine(root, @"_old\grammar.capri-code"));
                bool theirs = File.Exists(Path.Combine(root, @"other\hello-code.capri-code")) && !File.Exists(Path.Combine(root, @"other\hello-code.neon-code"));
                File.WriteAllText(Path.Combine(root, "tear.capri-code"), "tear");
                File.WriteAllLines(Path.Combine(root, OffFile), new[] { LegacyNames });
                bool stops = Renamed(root) == 0 && File.Exists(Path.Combine(root, "tear.capri-code"));
                Translating(root);
                bool codeOff = !OldNamesOn;
                File.Delete(Path.Combine(root, OffFile));
                if (!stops) throw new Exception("Legacy Names switched off still carried a file to its new name.");
                Translating(root);
                Type oldCode = OldNamesOn ? Build("using System; using CapriDesktop;\npublic class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }") : null;
                if (!codeOff || oldCode == null) throw new Exception("Mod code naming the old namespace didn't compile with Legacy Names on, or the switch didn't reach it: off " + codeOff);
                if (new ToolFunction { Name = "capri_settings" }.Name != "neon_settings" || new CompletionFunction { Name = "capri_settings" }.Name != "neon_settings")
                    throw new Exception("Her settings tool asked for by its old name wasn't read as neon_settings.");
                if (moved != 3 || !ours || !theirs) throw new Exception("The translating pass renamed someone else's mod, or not ours: moved " + moved + ", ours " + ours + ", theirs kept " + theirs);
            }
            finally { try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            // Our old ids carried once: the file, its data folder, her lists and her settings' rows.
            string idTop = Path.Combine(Path.GetTempPath(), "capri-ids-" + Guid.NewGuid().ToString("N").Substring(0, 8)), idRoot = Path.Combine(idTop, "mods");
            try
            {
                Directory.CreateDirectory(Path.Combine(idRoot, @"screensavers\capri-screensaver-data"));
                LayLegacy(idRoot);
                File.WriteAllText(Path.Combine(idRoot, @"screensavers\capri-screensaver.neon-code"), "old");
                File.WriteAllLines(Path.Combine(idRoot, "off.txt"), new[] { "capri-tamagotchi", "someone-else" });
                File.WriteAllLines(Path.Combine(idRoot, "stocked.txt"), new[] { "tamagotchi 1.3.1", "capri-tamagotchi 1.3.0" });
                WriteApprovedAt(Path.Combine(idRoot, "approved.txt"), new Dictionary<string, string> { { "capri-screensaver", "14ff" }, { "talia-capri", "9aa4" } });
                int carried = CarryIds(idRoot), again = CarryIds(idRoot);
                Dictionary<string, string> kept = ApprovedAt(Path.Combine(idRoot, "approved.txt"));
                string[] stockRows = File.ReadAllLines(Path.Combine(idRoot, "stocked.txt"));
                bool once = carried > 0 && again == 0 && stockRows.Length == 1 && stockRows[0] == "tamagotchi 1.3.1";
                List<string> colours = new List<string> { "capri-screensaver\tColour\t\t#5ef0f6", "capri-tear\tRed\t\t#e82440", "better-chat-capri\tX\t\t#000000" };
                bool listed = NewIdsIn(colours) && colours[0].StartsWith("screensaver\t") && colours[1].StartsWith("tear\t") && colours[2].StartsWith("better-chat-capri\t");
                bool moved = File.Exists(Path.Combine(idRoot, @"screensavers\screensaver.neon-code")) && Directory.Exists(Path.Combine(idRoot, @"screensavers\screensaver-data"))
                    && File.ReadAllLines(Path.Combine(idRoot, "off.txt"))[0] == "tamagotchi";
                bool signed = kept.Count == 2 && kept.ContainsKey("screensaver") && kept.ContainsKey("talia-capri") && kept["screensaver"] == "14ff";
                if (!listed || !moved || !signed || !once) throw new Exception("Our old mod ids weren't carried once, or someone else's was: rows " + listed + ", files " + moved + ", approvals kept signed " + signed + ", once " + once);
            }
            finally { try { Directory.Delete(idTop, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            checks.Add("PASS our old mod ids (capri-screensaver, capri-tamagotchi, the pranks) carried once to their new ones before anything reads them: files, data folders, her mods lists, the signed approvals signed again, her settings' rows; other people's ids untouched");
            checks.Add("PASS the translating pass (Legacy Names, its renames read from its own mod file, nothing carried while it is off; mod code naming the old namespace compiles against the new one, and her settings tool's old name is read as the new one): our old-kind mod files and her plug-in packages renamed to the new kinds once, one whose new copy is there set aside in _old, and other people's mods left with their own names");
        }
#endif

        // A copy read in another's place goes to her mods folder's _old, never deleted.
        internal void Aside(string file)
        {
            try
            {
                string aside = Path.Combine(Path.Combine(folder, "_old"), Path.GetFileName(file));
                Directory.CreateDirectory(Path.GetDirectoryName(aside));
                if (File.Exists(aside)) File.Delete(aside);
                File.Move(file, aside);
            }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
        }

        internal static string OldKind(string kind) { return ".capri-" + (kind ?? "").Substring(Math.Min((kind ?? "").Length, 6)); }

        internal static string[] FilesOf(string folder, string kind, SearchOption how = SearchOption.TopDirectoryOnly)
        {
            List<string> found = new List<string>(Directory.GetFiles(folder, "*" + kind, how));
            foreach (string old in Directory.GetFiles(folder, "*" + OldKind(kind), how)) if (!found.Contains(old)) found.Add(old);
            return found.ToArray();
        }
        // Skills, code mods and skins are format 1. A settings mod's JSON can be format 2, a drop-in pack with overrides,
        // adds and names; a format 1 one reads as it always has.
        internal const int Format = 1, PackFormat = 2;
        private const int Largest = 256 * 1024;
        private const int MostNames = 20;
        private const int MostSpellings = 60;
        private const int LogLines = 300;
        private const string LogFile = "hearing-log.txt";
        internal const string OffFile = "off.txt";
        private static readonly Regex GoodId = new Regex(@"^[a-z0-9][a-z0-9-]{0,47}$");
        private static readonly Regex GoodName = new Regex(@"^[\p{L}\p{M}\p{N}]+(?:[ '-][\p{L}\p{M}\p{N}]+)*$");
        private readonly string folder;
        private volatile Regex called;
        private volatile string note = "";
        // What running code mods add to her personality, after her own rules.
        internal volatile string ModNotes = "";
        // What running code mods tell her fresh each message, like the weather or a timer's time left.
        internal Func<string> ModContext;
        private volatile SoundsLike sounds;

        internal Mods(string data)
        {
            folder = Path.Combine(data, "mods");
            ownFolder = Path.Combine(data, OwnFolderName);
            // The directory's last good list lives with her data, where a temp-folder clean cannot take it.
            ModDirectory.KeptFolder = Path.Combine(data, "mod-directory");
            DesktopNeon.Wear.FitsFolder = Path.Combine(folder, "fits");
            if (WithStarters) AddStarters();
            All = new List<Mod>();
            Problems = new List<string>();
            Hands.AlsoHeard = delegate(string words)
            {
                Regex names = called;
                SoundsLike like = sounds;
                return names != null && names.IsMatch(words ?? "") || like != null && like.Hears(words);
            };
            Hands.AlsoCalled = delegate
            {
                Func<string> context = ModContext;
                return note + ModNotes + (context == null ? "" : context());
            };
            Settle();
            Load();
        }

        internal string Folder { get { return folder; } }
        internal List<Mod> All { get; private set; }
        internal List<string> Problems { get; private set; }

        internal string[] WakeNames
        {
            get
            {
                List<string> names = new List<string>();
                foreach (Mod mod in All)
                    if (mod.On)
                        foreach (string name in mod.File.WakeNames ?? new string[0])
                            if (!names.Exists(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase))) names.Add(name);
                return names.ToArray();
            }
        }

        internal void Load()
        {
            All.Clear();
            Problems.Clear();
            Problems.AddRange(sortProblems);
            HashSet<string> off;
            string[] files, own = new string[0];
            try
            {
                CarryIds(folder);
                Renamed(folder);
                off = Off();
                files = new string[0];
                own = OwnFiles();
                if (Directory.Exists(folder))
                {
                    files = ModFiles().ToArray();
                }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException)) throw;
                Problems.Add("the mods folder: " + error.Message);
                Brain.Log("mods", -1, Problems[0]);
                off = new HashSet<string>();
                files = new string[0];
            }
            {
                foreach (string file in files)
                {
                    try
                    {
                        if (string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase)) { All.Add(LoadCode(file, off)); continue; }
                        if (PackKind(Mods.Kind(file))) { All.Add(LoadSkin(file, off)); continue; }
                        if (string.Equals(Mods.Kind(file), SkillExtension, StringComparison.OrdinalIgnoreCase)) { All.Add(LoadSkill(file, off)); continue; }
                        if (string.Equals(Mods.Kind(file), TreeExtension, StringComparison.OrdinalIgnoreCase)) { All.Add(LoadTree(file, off)); continue; }
                        ModFile read = Read(File.ReadAllText(file));
                        if (!string.Equals(read.Id, Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase)) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
                        All.Add(new Mod { File = read, Path = file, On = !off.Contains(read.Id) });
                    }
                    catch (Exception error)
                    {
                        if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                        string problem = Path.GetFileName(file) + ": " + error.Message;
                        Problems.Add(problem);
                        // Once a run: her mods are read again often, and the same line every few seconds buried her log.
                        if (problemsSaid.Add(problem)) Brain.Log("mods", -1, problem);
                    }
                }
                // Skills she was taught here, after the installed ones.
                foreach (string file in own)
                {
                    try
                    {
                        Mod mine = LoadOwn(file, off);
                        if (mine != null) All.Add(mine);
                    }
                    catch (Exception error)
                    {
                        if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                        string problem = Path.GetFileName(file) + ": " + error.Message;
                        Problems.Add(problem);
                        // Once a run: her mods are read again often, and the same line every few seconds buried her log.
                        if (problemsSaid.Add(problem)) Brain.Log("mods", -1, problem);
                    }
                }
            }
            // One that stays off on this DesktopNeon is switched off where it was on, and Mods says why; her log, once.
            if (folder != null && !pulledRead) { ModsOff.Folder(folder); pulledRead = true; }
            foreach (Mod one in All)
            {
                string why = ModsOff.Why(one.File.Id);
                if (why == null) continue;
                if (one.On)
                {
                    one.On = false;
                    off.Add(one.File.Id);
                    try { WriteOff(off); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                string said = Path.GetFileName(one.Path) + ": switched off, " + why + ".";
                Problems.Add(said);
                if (problemsSaid.Add(said)) Brain.Log("mods", -1, said);
            }
            plugged = PluginSkills();
            Apply();
        }

        private bool pulledRead;

        // How the last import came in, when it was one of upstream's store mods: translated, or untested on this build.
        internal string LastMark;

        internal Mod Import(string file, Func<ModFile, string, bool> ask, HashSet<string> keepOff = null)
        {
            LastMark = null;
            ModFixes.Outcome fixedUp = ModFixes.Apply(file);
            // A page mod's web.zip beside the file it came in (from the directory): checked before the mod goes in, then kept
            // whole as web.zip in its data folder and read from there, never unpacked: one file written, not hundreds.
            string zip = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), WebZip);
            // Validate artwork before installing either file.
            string art = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), ArtZip);
            bool page = false, pictures = false;
            try
            {
                if (File.Exists(zip) && string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase))
                {
                    if (ModListing.NativeGameId(Path.GetFileNameWithoutExtension(file)))
                        throw new ModException("This game needs its native release, not a web page.");
                    CheckWeb(zip);
                    page = true;
                }
                if (File.Exists(art)) { CheckArt(art); pictures = true; }
                string gameId = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                if (ModsOff.RetiredTown(gameId)) throw new ModException("This town has retired. Your saves are unchanged.");
                if (gameId == "neoni-house" && string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase))
                {
                    var pin = Regex.Match(File.ReadAllText(fixedUp.File), @"(?m)^// house-art: ([a-f0-9]{64})\r?$");
                    if (!pin.Success || !pictures || !IntactArt(art, pin.Groups[1].Value))
                        throw new ModException("Missing or changed House interface. Refresh Mods and download again.");
                }
                if (ModListing.GameApp(gameId) != null && string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase))
                    InstallGame(gameId, fixedUp.File, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), GameZip));
                Mod made = Importing(fixedUp.File, ask, keepOff);
                if (made != null) LastMark = fixedUp.Mark;
                if (made != null && page && made.Code && made.File.Permissions != null && Array.IndexOf(made.File.Permissions, "web") >= 0)
                {
                    string web = Path.Combine(HomeOf(made.File.Id), made.File.Id + "-data", "web");
                    Directory.CreateDirectory(Path.GetDirectoryName(web));
                    File.Copy(zip, ModWeb.ZipOf(web), true);
                    // Stamped with the time it was laid, not the source's: a zip made with fixed times keeps one, so a
                    // reader by time would take a new one for the old. Its page is read again from the new zip.
                    File.SetLastWriteTimeUtc(ModWeb.ZipOf(web), DateTime.UtcNow);
                    ModWeb.Forget(web);
                    // An older install's loose page goes, so the zip is what is read.
                    if (Directory.Exists(web)) Directory.Delete(web, true);
                    // Its data files (.json) laid loose as well, a handful at most: a mod's own code may read them from its
                    // web folder (MapMaker's library).
                    LayData(zip, web);
                }
                if (made != null && pictures)
                {
                    string to = Path.Combine(HomeOf(made.File.Id), made.File.Id + "-data", "art");
                    if (!TookArtAhead(art, to, made.File.Id)) LayArt(art, to, made.File.Id);
                }
                return made;
            }
            finally
            {
                ModFixes.Done(fixedUp);
                DropArtAhead(art);
            }
        }

        internal const string WebZip = "web.zip", ArtZip = "art.zip";
        internal const string GameZip = "game.zip";

        // The signed launcher pins the exact native archive. A tree hash alone cannot authorize code.
        private void InstallGame(string id, string launcher, string archive)
        {
            byte[] code = File.ReadAllBytes(launcher);
            string text = Words(code);
            Dictionary<string, string> art;
            string digest = GameChecks(id, code, text, archive, out art);
            string home = Path.Combine(PlaceFor(id, launcher, text), id + "-data");
            if (TookAhead(archive, code, digest, home)) return;
            using (FileStream stream = File.OpenRead(archive))
                LayGame(stream, home, digest, art, id);
        }

        // The launcher pins its archive, names its game and is on the signed list; the archive is there and in size. The
        // archive's digest back, its pictures in art.
        private static string GameChecks(string id, byte[] code, string text, string archive, out Dictionary<string, string> art)
        {
            Match pin = Regex.Match(text, @"(?m)^// game: ([a-f0-9]{64})\r?$");
            if (!pin.Success || ReadHeader(text).Id != id) throw new ModException("Matching native launcher and game.zip required.");
            if (!OnTrustedList(id, code))
                throw new ModException("Refresh the official Mods directory to verify " + id + ".");
            art = BlockPlacerArt(text);
            long limit = art.Count == 0 ? ModDirectory.LargestWeb : ModDirectory.LargestGame;
            if (!File.Exists(archive) || new FileInfo(archive).Length > limit)
                throw new ModException("The native game archive is missing or too large.");
            return pin.Groups[1].Value;
        }

        // A native game laid by the worker that downloaded it, by the archive's path (each download has its own folder):
        // the launcher's hash, the archive's digest and where it was laid.
        private sealed class LaidAhead { internal string Launcher, Digest, Home; }
        private readonly Dictionary<string, LaidAhead> laidAhead = new Dictionary<string, LaidAhead>(StringComparer.OrdinalIgnoreCase);

        // The slow part of an import, laid by the worker that downloaded it (a native game held her window 6.6 s). The
        // import there checks it all again and lays the game unless this laid it from that archive. Listed: her mods then.
        internal void Ahead(string file, List<Mod> listed)
        {
            try
            {
                if (!string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase)) return;
                byte[] code = File.ReadAllBytes(file);
                string text = Words(code);
                try { ReadCode(text); }
                catch (ModException) { return; }
                BuildAhead(code, text);
                string id = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                string beside = Path.GetDirectoryName(Path.GetFullPath(file));
                ArtAhead(id, file, text, Path.Combine(beside, ArtZip), listed);
                string archive = Path.Combine(beside, GameZip);
                if (ModListing.GameApp(id) == null || !File.Exists(archive) || File.Exists(Path.Combine(beside, WebZip))) return;
                Dictionary<string, string> art;
                string digest = GameChecks(id, code, text, archive, out art);
                string home = Path.Combine(PlaceFor(id, file, text, listed), id + "-data");
                using (FileStream stream = File.OpenRead(archive))
                    LayGame(stream, home, digest, art, id);
                lock (laidAhead)
                {
                    if (laidAhead.Count >= 16) laidAhead.Clear();
                    laidAhead[Path.GetFullPath(archive)] = new LaidAhead { Launcher = HashOf(code), Digest = digest, Home = Path.GetFullPath(home) };
                }
            }
            catch (Exception error)
            {
                // Said by the import on her window, which tries again.
                if (!(error is ModException || error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)) throw;
            }
        }

        // A code mod compiled by the download worker (Neoni's took her window about 270 ms), by the file's hash: the import
        // takes it only for those exact bytes and runs nothing of it sooner. A few at most are kept.
        private readonly Dictionary<string, Type> builtAhead = new Dictionary<string, Type>(StringComparer.Ordinal);

        private void BuildAhead(byte[] code, string text)
        {
#if !CROSS
            try
            {
                CheckPlatform(text);
                Type built = Build(text);
                lock (builtAhead)
                {
                    if (builtAhead.Count >= 4) builtAhead.Clear();
                    builtAhead[HashOf(code)] = built;
                }
            }
            catch (ModException) { }
#endif
        }

        private Type BuiltAhead(string hash)
        {
            Type built;
            lock (builtAhead)
            {
                if (!builtAhead.TryGetValue(hash, out built)) return null;
                builtAhead.Remove(hash);
            }
            return built;
        }

        // Pictures read and copied by the download worker (Neoni's 623 MB art.zip held her window about 1.4 s), with the
        // zip's digest then: the import takes the copy only while the file is unchanged and goes to the same place.
        private sealed class ArtStaged { internal long Length; internal DateTime Written; internal string Digest, To, Staged; }
        private readonly Dictionary<string, ArtStaged> artAhead = new Dictionary<string, ArtStaged>(StringComparer.OrdinalIgnoreCase);
        private const string StagedEnd = ".ahead";

        private void ArtAhead(string id, string file, string text, string art, List<Mod> listed)
        {
            if (!(id == "neoni" || id == "neoni-house") || !File.Exists(art)) return;
            try
            {
                CheckArt(art);
                if ((File.GetAttributes(art) & FileAttributes.ReparsePoint) != 0) return;
                FileInfo seen = new FileInfo(art);
                string digest;
                using (var stream = File.OpenRead(art))
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    digest = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                string to = Path.GetFullPath(Path.Combine(PlaceFor(id, file, text, listed), id + "-data", "art"));
                Directory.CreateDirectory(to);
                string staged = ModWeb.ZipOf(to) + StagedEnd;
                File.Copy(art, staged, true);
                ArtStaged had = null;
                lock (artAhead)
                {
                    artAhead.TryGetValue(Path.GetFullPath(art), out had);
                    artAhead[Path.GetFullPath(art)] = new ArtStaged { Length = seen.Length, Written = seen.LastWriteTimeUtc, Digest = digest, To = to, Staged = staged };
                }
                if (had != null && !string.Equals(had.Staged, staged, StringComparison.OrdinalIgnoreCase)) DeleteStaged(had.Staged);
            }
            catch (Exception error)
            {
                // The import on her window does it all itself.
                if (!(error is ModException || error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)) throw;
            }
        }

        // The staged record, only while the art.zip is the same size and time as when it was read.
        private ArtStaged StagedFor(string art)
        {
            ArtStaged ahead;
            lock (artAhead)
                if (!artAhead.TryGetValue(Path.GetFullPath(art), out ahead)) return null;
            try
            {
                FileInfo now = new FileInfo(art);
                if (!now.Exists || now.Length != ahead.Length || now.LastWriteTimeUtc != ahead.Written ||
                    (now.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            }
            catch (IOException) { return null; }
            return ahead;
        }

        private bool IntactArt(string art, string digest)
        {
            ArtStaged ahead = StagedFor(art);
            return ahead != null ? ahead.Digest == digest : IntactAsset(art, digest);
        }

        private bool TookArtAhead(string art, string to, string id)
        {
            if (!(id == "neoni" || id == "neoni-house")) return false;
            ArtStaged ahead = StagedFor(art);
            if (ahead == null || !string.Equals(ahead.To, Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase) || !File.Exists(ahead.Staged)) return false;
            string laid = ModWeb.ZipOf(to);
            try
            {
                if (File.Exists(laid)) File.Delete(laid);
                File.Move(ahead.Staged, laid);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            ModWeb.Forget(to);
            return true;
        }

        // A staged copy not taken (the import refused, asked no, or laid it itself) goes, so 600 MB is never left behind.
        private void DropArtAhead(string art)
        {
            ArtStaged ahead;
            lock (artAhead)
            {
                string key = Path.GetFullPath(art);
                if (!artAhead.TryGetValue(key, out ahead)) return;
                artAhead.Remove(key);
            }
            DeleteStaged(ahead.Staged);
        }

        private static void DeleteStaged(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
        }

        private bool TookAhead(string archive, byte[] code, string digest, string home)
        {
            LaidAhead ahead;
            lock (laidAhead)
            {
                string key = Path.GetFullPath(archive);
                if (!laidAhead.TryGetValue(key, out ahead)) return false;
                laidAhead.Remove(key);
            }
            return ahead.Launcher == HashOf(code) && ahead.Digest == digest && string.Equals(ahead.Home, Path.GetFullPath(home), StringComparison.OrdinalIgnoreCase);
        }

        // Only the trusted launcher may extend the fixed runtime list. Paths in the zip grant no permissions.
        internal static Dictionary<string, string> BlockPlacerArt(string text)
        {
            var art = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var lines = new StringReader(text))
                for (string line; (line = lines.ReadLine()) != null; )
                {
                    if (!line.StartsWith("// game-art:", StringComparison.Ordinal)) continue;
                    Match row = Regex.Match(line, @"\A// game-art: ((?:Novel|Sheets)/[a-z][a-z0-9-]{0,62}\.png|" +
                        @"Portraits/[a-z][a-z0-9-]{0,62}\.(?:jpg|alpha|png)|Models/[a-z]{2,20}(?:\.street)?\.town|" +
                        @"World/(?:BoundaryStock\.gz|NeoniHouse\.txt)|Residents/(?:agency|censored|interests)\.json) ([a-f0-9]{64})\z");
                    string name = row.Groups[1].Value;
                    if (!row.Success || art.Count >= 512 || art.ContainsKey(name) ||
                        Regex.IsMatch(name, @"/(con|prn|aux|nul|com[1-9]|lpt[1-9])\."))
                        throw new ModException("Invalid BlockPlacer artwork manifest.");
                    art.Add(name, row.Groups[2].Value);
                }
            return art;
        }

        internal static void LayBlockPlacer(Stream stream, string home, string digest, Dictionary<string, string> art)
        {
            LayGame(stream, home, digest, art, "block-placer");
        }

        // Signed data only. Game binaries, launchers, save files and mod settings
        // never enter this tree. Different revisions of a picture may coexist.

        private static bool IntactAsset(string path, string digest)
        {
            if (!File.Exists(path)) return false;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new ModException("Shared asset cannot be redirected.");
            using (var stream = File.OpenRead(path))
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() == digest;
        }

        // Check the enabled signed House package. Never select by folder date
        // or fall back to an old executable next to DesktopNeon.
        internal string HouseGame()
        {
            const string id = "neoni-house";
            Mod mod = All.Find(one => one.Code && one.On && !one.Changed && one.File.Id == id);
            if (mod == null) return null;
            try
            {
                byte[] script = File.ReadAllBytes(mod.Path);
                if (!OnTrustedList(id, script)) return null;
                string text = Words(script);
                Match pin = Regex.Match(text, @"(?m)^// game: ([a-f0-9]{64})\r?$");
                if (!pin.Success || ReadHeader(text).Id != id) return null;
                var root = Path.Combine(DataOf(mod),"game-" + pin.Groups[1].Value.Substring(0,20));
                string app = ModListing.GameApp(id);
                if (!Directory.Exists(root) || Directory.GetFiles(root).Length != 6 ||
                    (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) return null;
                foreach (string file in new[] {app+".exe",app+".dll",app+".deps.json",app+".runtimeconfig.json",
                                            "Neoni.Scene.dll","SharedAssets.txt"})
                {
                    var match = Regex.Match(text, "Matches\\(root, \"" + Regex.Escape(file) + "\", \"([0-9A-F]{64})\"\\)");
                    if (!match.Success || !IntactAsset(Path.Combine(root,file), match.Groups[1].Value.ToLowerInvariant())) return null;
                }
                var art = BlockPlacerArt(text);
                if (!ValidNeoniAssets(id, art)) return null;
                var assets = Path.Combine(Directory.GetParent(DataOf(mod)).Parent.FullName,SharedAppFolder,"assets");
                foreach (var pair in art)
                {
                    string path = Path.Combine(assets,AssetGroup(pair.Key),pair.Value.Substring(0,20),Path.GetFileName(pair.Key));
                    if (!IntactAsset(path,pair.Value)) return null;
                }
                return root;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ModException) { return null; }
        }

        // House shares the building and player, never the Town cast. World has its own 3D models.
        private static bool ValidNeoniAssets(string id, Dictionary<string,string> art)
        {
            bool home = art.ContainsKey("World/NeoniHouse.txt") && art.ContainsKey("World/BoundaryStock.gz") &&
                art.ContainsKey("Models/player.town") && art.ContainsKey("Models/player.street.town");
            if (id == "neoni-house") return home && art.Count == 4;
            if (!art.ContainsKey("Novel/lucy.png") || !art.ContainsKey("Residents/agency.json") ||
                !art.ContainsKey("Residents/censored.json") || !art.ContainsKey("Residents/interests.json")) return false;
            if (id != "neoni-world") return false;
            foreach (string key in art.Keys)
                if (!key.StartsWith("Novel/",StringComparison.Ordinal) &&
                    !key.StartsWith("Residents/",StringComparison.Ordinal)) return false;
            return true;
        }

        private static string AssetGroup(string name)
        {
            if (name.StartsWith("Novel/", StringComparison.Ordinal)) return "CharacterPortraits";
            if (name.StartsWith("Portraits/", StringComparison.Ordinal)) return "CharacterBadges";
            if (name.StartsWith("Sheets/", StringComparison.Ordinal)) return "CharacterSheets";
            if (name.StartsWith("Models/", StringComparison.Ordinal)) return "CharacterModels";
            if (name.StartsWith("Residents/", StringComparison.Ordinal)) return "Residents";
            if (name.StartsWith("World/", StringComparison.Ordinal)) return "World";
            throw new ModException("Unknown shared asset group.");
        }

        private static string AssetDirectory(string parent, string part)
        {
            string path = Path.Combine(parent, part);
            Directory.CreateDirectory(path);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new ModException("Shared asset folder cannot be redirected.");
            return path;
        }

        // Incoming files are verified in the private install stage. Leave a damaged
        // copy there until the replacement succeeds, so a failed move can roll back.
        internal static void InstallSharedFile(string incoming, string path, string digest)
        {
            string aside = incoming + ".previous";
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (IntactAsset(path, digest)) return;
                    if (File.Exists(path)) File.Move(path, aside);
                    try { File.Move(incoming, path); }
                    catch
                    {
                        if (!File.Exists(path) && File.Exists(aside)) File.Move(aside, path);
                        throw;
                    }
                    if (IntactAsset(path, digest)) return;
                    throw new ModException("Shared asset verification failed.");
                }
                catch (IOException) { if (attempt >= 5) throw; }
                catch (UnauthorizedAccessException) { if (attempt >= 5) throw; }
                System.Threading.Thread.Sleep(40 * (attempt + 1));
            }
        }

        private static void ShareAssets(string apps, string stage, string runtime, Dictionary<string,string> art)
        {
            var assets = AssetDirectory(AssetDirectory(apps, SharedAppFolder), "assets");
            var index = new System.Text.StringBuilder();
            foreach (var pair in new SortedDictionary<string,string>(art, StringComparer.Ordinal))
            {
                string incoming = Path.Combine(stage, pair.Key);
                string group = AssetGroup(pair.Key), revision = pair.Value.Substring(0,20);
                var folder = AssetDirectory(AssetDirectory(assets, group), revision);
                string path = Path.Combine(folder, Path.GetFileName(pair.Key));
                InstallSharedFile(incoming, path, pair.Value);
                index.Append(pair.Key).Append(' ').Append(group).Append('/').Append(revision).Append('\n');
            }
            File.WriteAllText(Path.Combine(runtime,"SharedAssets.txt"),index.ToString(),new System.Text.UTF8Encoding(false));
        }

        private static void LayGame(Stream stream, string home, string digest, Dictionary<string, string> art, string id)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != digest)
                    throw new ModException("Game does not match the signed launcher.");
            stream.Position = 0;
            string target = Path.Combine(home, "game-" + digest.Substring(0, 20));
            string stage = Path.Combine(home, "install-" + Guid.NewGuid().ToString("N").Substring(0,20));
            var remaining = new HashSet<string>(StringComparer.Ordinal) {
                "BlockPlacer.exe", "BlockPlacer.dll", "BlockPlacer.Gameplay.dll", "BlockPlacer.View.dll",
                "BlockPlacer.runtimeconfig.json", "BlockPlacer.deps.json",
                "Credits/Baunilha-License.txt", "Credits/CREDITS.txt", "Credits/License.txt",
                "samples/Dragon sweep.bpclip", "samples/Fox lookout.bpclip" };
            if (id != "block-placer")
            {
                string app = ModListing.GameApp(id);
                if (app == null || !ValidNeoniAssets(id, art))
                    throw new ModException("Invalid native game contents.");
                remaining = new HashSet<string>(StringComparer.Ordinal) { app + ".exe", app + ".dll",
                    app + ".runtimeconfig.json", app + ".deps.json",
                    id == "neoni-world" ? "THIRD-PARTY-NOTICES.txt" : "Neoni.Scene.dll" };
            }
            remaining.UnionWith(art.Keys);
            long limit = art.Count == 0 ? ModDirectory.LargestWeb : ModDirectory.LargestGame;
            var installed = Directory.GetParent(home);
            bool shared = id != "block-placer" || art.ContainsKey("Residents/agency.json");
            if (shared && (installed == null || installed.Parent == null || installed.Name != id || installed.Parent.Name != PluginsApps))
                throw new ModException("Shared games require a PluginsApps installation.");
            string runtime = Path.Combine(stage,"run");
            Directory.CreateDirectory(runtime);
            try
            {
                long total = 0;
                using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, true))
                    foreach (var entry in zip.Entries)
                    {
                        if (!remaining.Remove(entry.FullName) || entry.Length > limit - total)
                            throw new ModException("Unexpected file in the BlockPlacer game.");
                        total += entry.Length;
                        string path = Path.Combine(shared && art.ContainsKey(entry.FullName) ? stage : runtime, entry.FullName);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, path);
                        string expected;
                        if (art.TryGetValue(entry.FullName, out expected))
                            using (var picture = File.OpenRead(path))
                            using (var sha = System.Security.Cryptography.SHA256.Create())
                                if (BitConverter.ToString(sha.ComputeHash(picture)).Replace("-", "").ToLowerInvariant() != expected)
                                    throw new ModException("BlockPlacer artwork did not match the signed launcher.");
                    }
                if (remaining.Count != 0) throw new ModException("Incomplete native game.");
                if (shared) ShareAssets(installed.Parent.FullName, stage, runtime, art);
                // Reinstall can repair a damaged copy. Keep the previous game intact on failure.
                string previous = stage + "-previous";
                if (Directory.Exists(target)) Directory.Move(target, previous);
                try { Directory.Move(runtime, target); }
                catch
                {
                    if (Directory.Exists(previous)) Directory.Move(previous, target);
                    throw;
                }
                if (Directory.Exists(previous))
                {
                    try { Directory.Delete(previous, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }

        // Neoni can read the archive directly. Older mods still expect loose pictures.
        private static void LayArt(string zip, string to, string id)
        {
            if (id == "neoni" || id == "neoni-house")
            {
                Directory.CreateDirectory(to);
                File.Copy(zip, ModWeb.ZipOf(to), true);
                ModWeb.Forget(to);
                return;
            }
            int laid = 0;
            DateTime laidAt = DateTime.UtcNow;
            string root = Path.GetFullPath(to).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (System.IO.Compression.ZipArchive read = System.IO.Compression.ZipFile.OpenRead(zip))
                foreach (System.IO.Compression.ZipArchiveEntry entry in read.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                    string into = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (!into.StartsWith(root, StringComparison.OrdinalIgnoreCase) || File.Exists(into)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(into));
                    System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, into, false);
                    File.SetLastWriteTimeUtc(into, laidAt);
                    laid++;
                }
            if (laid > 0) Brain.Log("mods", -1, "Laid in " + laid + " of " + id + "'s pictures.");
        }
        // Each laid file takes the time it was laid, as LayArt's do, not its entry's fixed one.
        private static void LayData(string zip, string web)
        {
            DateTime laidAt = DateTime.UtcNow;
            string root = Path.GetFullPath(web).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (System.IO.Compression.ZipArchive read = System.IO.Compression.ZipFile.OpenRead(zip))
                foreach (System.IO.Compression.ZipArchiveEntry entry in read.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    string into = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (!into.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(into));
                    System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, into, true);
                    File.SetLastWriteTimeUtc(into, laidAt);
                }
        }

        private const int MostWebFiles = 5000;
        private const long MostWebUnpacked = 200L * 1024 * 1024;
        // A mod's own pictures: as large as the directory takes in parts, and a picture zip barely shrinks them.
        private const long MostArtUnpacked = ModDirectory.LargestArt + ModDirectory.LargestArt / 4;

        // A page's zip read through before it is kept: no entry may climb out of it, start at a drive or a root, or name a
        // stream; the zip and what it would unpack to are capped. Nothing is written.
        internal static void CheckWeb(string zip) { CheckZip(zip, ModDirectory.LargestWeb, MostWebUnpacked); }

        internal static void CheckArt(string zip) { CheckZip(zip, ModDirectory.LargestArt, MostArtUnpacked); }

        private static void CheckZip(string zip, long most, long mostUnpacked)
        {
            if (new FileInfo(zip).Length > most) throw new ModException("That mod's page is too big.");
            try
            {
                long total = 0;
                using (System.IO.Compression.ZipArchive read = System.IO.Compression.ZipFile.OpenRead(zip))
                {
                    if (read.Entries.Count > MostWebFiles) throw new ModException("That mod's page has too many files.");
                    foreach (System.IO.Compression.ZipArchiveEntry entry in read.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/');
                        if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                        bool climbs = name.StartsWith("/", StringComparison.Ordinal) || name.IndexOf(':') >= 0 || Array.Exists(name.Split('/'), part => part == ".." || part == "." || part.Length == 0);
                        if (climbs) throw new ModException("That mod's page has a file reaching outside its folder: " + name);
                        total += entry.Length;
                        if (total > mostUnpacked) throw new ModException("That mod's page unpacks too big.");
                    }
                }
            }
            catch (InvalidDataException error) { throw new ModException("That mod's page couldn't be read: " + error.Message); }
        }

        private Mod Importing(string file, Func<ModFile, string, bool> ask, HashSet<string> keepOff)
        {
            if (string.Equals(Mods.Kind(file), CodeExtension, StringComparison.OrdinalIgnoreCase)) return ImportCode(file, ask, keepOff);
            if (PackKind(Mods.Kind(file))) return ImportSkin(file, keepOff == null);
            if (string.Equals(Mods.Kind(file), SkillExtension, StringComparison.OrdinalIgnoreCase)) return ImportSkill(file);
            if (string.Equals(Mods.Kind(file), TreeExtension, StringComparison.OrdinalIgnoreCase)) return ImportTree(file);
            string text;
            try
            {
                if (!string.Equals(Mods.Kind(file), Extension, StringComparison.OrdinalIgnoreCase)) throw new ModException("That isn't a " + Extension + ", " + CodeExtension + ", " + SkinExtension + ", " + WearExtension + " or " + SkillExtension + " file.");
                if (new FileInfo(file).Length > Largest) throw new ModException("That mod is too big. A mod is a small settings file.");
                text = File.ReadAllText(file);
            }
            catch (IOException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            ModFile read = Read(text);
            string home = Path.Combine(PlaceFor(read.Id, file, text), read.Id + Extension);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(home));
                string writing = home + ".new";
                File.WriteAllText(writing, text, new UTF8Encoding(false));
                if (File.Exists(home)) File.Delete(home);
                File.Move(writing, home); LeftLoose(file, home);
                HashSet<string> off = Off();
                bool changed = off.Remove(read.Id);
                if (read.Colors != null) { OnlyColours(read.Id, off); changed = true; }
                if (changed) WriteOff(off);
            }
            catch (IOException error) { throw new ModException("Couldn't save that mod: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't save that mod: " + error.Message); }
            Load();
            return All.Find(mod => mod.File.Id == read.Id);
        }

        // A newer copy from the mods directory, through the normal import so a code mod still asks; every mod is then
        // left on or off as it was, since an import would switch skins and colour sets.
        internal Mod Update(string file, Func<ModFile, string, bool> ask)
        {
            HashSet<string> before = Off();
            Mod made = Import(file, ask, before);
            if (made == null) return null;
            string id = made.File.Id;
            if (Off().SetEquals(before)) return made;
            WriteOff(before);
            Load();
            Reskin();
            return All.Find(mod => mod.File.Id == id);
        }

        internal bool Set(Mod mod, bool on, Func<ModFile, string, bool> ask)
        {
            string stays = on ? ModsOff.Why(mod.File.Id) : null;
            if (stays != null) throw new ModException((mod.File.Name ?? mod.File.Id) + " stays off: " + stays + ".");
            if (mod.Code) return SetCode(mod, on, ask);
            if (mod.Skin) { SetSkin(mod, on); return true; }
            HashSet<string> off = Off();
            if (on)
            {
                off.Remove(mod.File.Id);
                ModGuard.Forget(mod.File.Id);
                if (mod.File.Colors != null)
                {
                    OnlyColours(mod.File.Id, off);
                    foreach (Mod other in All) if (other != mod && other.File.Colors != null) other.On = false;
                }
            }
            else off.Add(mod.File.Id);
            WriteOff(off);
            mod.On = on;
            Apply();
            return true;
        }

        // A mod's own saved data, the "<id>-data" folder a code mod keeps between runs. Removing the mod asks about it;
        // turning one off never does, so turning it back on finds everything as it was.
        internal string DataOf(Mod mod) { return System.IO.Path.Combine(string.IsNullOrEmpty(mod.Path) ? HomeOf(mod.File.Id) : System.IO.Path.GetDirectoryName(mod.Path), mod.File.Id + "-data"); }

        internal bool HasData(Mod mod) { return Directory.Exists(DataOf(mod)); }

        internal void DropData(Mod mod)
        {
            string data = DataOf(mod);
            if (Directory.Exists(data)) Directory.Delete(data, true);
        }

#if CHECKS
        // Every mod taken away, hers too, for a check that starts from none; laid in again after its section, as on a start.
        internal void Clear()
        {
            clearing = true;
            try { foreach (Mod one in All.ToArray()) Remove(one); }
            finally { clearing = false; }
        }
#endif

        // Set only while a check clears the list; false in the build that ships.
        private bool clearing = false;

        internal void Remove(Mod mod)
        {
            bool needed = mod.Skin && !mod.File.Accessory && !clearing && Needed(mod);
            Mod next = needed ? Successor(mod) : null;
            string none = needed && next == null ? NoneTakes(mod) : null;
            if (none != null && Hers(mod) && !HerPulled) throw new ModException(none);
            if (mod.Code) RemoveCode(mod);
            if (mod.Skin) RemoveSkin(mod);
            File.Delete(mod.Path);
            HashSet<string> off = Off();
            if (off.Remove(mod.File.Id)) WriteOff(off);
            Load();
            if (needed)
            {
                TakeOver(next == null ? null : All.Find(one => string.Equals(one.File.Id, next.File.Id, StringComparison.OrdinalIgnoreCase)));
                Apply();
                // Removed, and hers laid in again, or her own art when hers is pulled: said after the removal is done, so
                // callers finish theirs first.
                if (none != null) throw new ModException(none);
            }
            else if (Hers(mod)) Apply();
        }

        private const int MostZones = 40, MostZoneLines = 400, LongestZoneLine = 400;

        // The zones a mod claims, read straight from its text. A JSON object whose names are the zones does
        // not fit a contract with fixed fields, so it is read the way her other loose JSON is.
        internal static Dictionary<string, string[]> ReadZones(string text)
        {
            Dictionary<string, string[]> found = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text) || text.IndexOf("\"zones\"", StringComparison.OrdinalIgnoreCase) < 0) return found;
            XmlDocument whole = new XmlDocument();
            using (XmlDictionaryReader reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(text), XmlDictionaryReaderQuotas.Max)) whole.Load(reader);
            XmlNode zones = whole.SelectSingleNode("/root/zones");
            if (zones == null) return found;
            if (zones.Attributes == null || zones.Attributes["type"] == null || zones.Attributes["type"].Value != "object")
                throw new ModException("zones has to be a list of zone names, each with its lines.");
            foreach (XmlNode one in zones.ChildNodes)
            {
                // A JSON name that isn't a legal XML name becomes an element called item carrying the real name in an
                // attribute, as every zone name does with its space and colon.
                string named = (one.Attributes != null && one.Attributes["item"] != null
                    ? one.Attributes["item"].Value
                    : XmlConvert.DecodeName(one.LocalName) ?? "").Trim();
                if (named.Length == 0) continue;
                if (one.Attributes == null || one.Attributes["type"] == null || one.Attributes["type"].Value != "array")
                    throw new ModException("The zone " + named + " needs a list of lines.");
                List<string> lines = new List<string>();
                foreach (XmlNode row in one.ChildNodes)
                {
                    string said = (row.InnerText ?? "").Trim();
                    if (said.Length == 0) continue;
                    if (said.Length > LongestZoneLine) throw new ModException("A line in the zone " + named + " is too long. " + LongestZoneLine + " characters at most.");
                    lines.Add(said);
                }
                if (lines.Count == 0) continue;
                if (lines.Count > MostZoneLines) throw new ModException("The zone " + named + " has too many lines. " + MostZoneLines + " at most.");
                found[named] = lines.ToArray();
                if (found.Count > MostZones) throw new ModException("A mod can take over " + MostZones + " zones at most.");
            }
            return found;
        }

        internal static ModFile Read(string text)
        {
            ModFile read = ReadJson(text);
            read.Zones = ReadZones(text);
            CheckDetails(read, PackFormat);
            read.WakeNames = read.WakeNames ?? new string[0];
            read.HeardAs = read.HeardAs ?? new string[0];
            CheckPack(read);
            if (read.WakeNames.Length == 0 && read.HeardAs.Length == 0 && !read.SoundsLike && !read.HearingLog && read.Colors == null && (read.Zones == null || read.Zones.Count == 0)
                && (read.Personalities == null || read.Personalities.Length == 0) && (read.Moods == null || read.Moods.Length == 0)
                && read.Overrides.Length == 0 && read.Adds.Acts.Length == 0 && read.Adds.Mood.Length == 0 && (read.PersonalitySettings == null || read.PersonalitySettings.Length == 0)
                && (read.Menu == null || read.Menu.Length == 0) && (read.Renames == null || read.Renames.Length == 0))
                throw new ModException("That mod doesn't change anything. It needs wake_names, heard_as, sounds_like, hearing_log, colors, zones, personalities, moods, overrides, adds, menu or renames.");
            if (read.Renames != null)
                foreach (string one in read.Renames)
                    if (!Regex.IsMatch(one ?? "", @"^\.?[a-z0-9][a-z0-9-]* > \.?[a-z0-9][a-z0-9-]*$")) throw new ModException("A rename is \"old > new\", an id or a file kind each.");
            if (read.Menu != null && read.Menu.Length > MostMenuLines) throw new ModException("A menu layout can have " + MostMenuLines + " lines at most.");
            if (read.Colors != null) CheckColours(read.Colors);
            if (read.WakeNames.Length > MostNames) throw new ModException("A mod can add up to " + MostNames + " names.");
            if (read.HeardAs.Length > MostSpellings) throw new ModException("A mod can add up to " + MostSpellings + " spellings.");
            CheckNames(read.WakeNames);
            CheckNames(read.HeardAs);
            return read;
        }

        private static ModFile ReadJson(string text)
        {
            ModFile read;
            try
            {
                using (MemoryStream body = new MemoryStream(Encoding.UTF8.GetBytes((text ?? "").TrimStart('﻿'))))
                    read = (ModFile)new DataContractJsonSerializer(typeof(ModFile), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(body);
            }
            catch (SerializationException) { throw new ModException("That file isn't valid mod JSON."); }
            if (read == null) throw new ModException("That file isn't valid mod JSON.");
            return read;
        }

        internal const int MostOverrides = 60, LongestOverride = 20000, MostAdds = 40, MostTerm = 3;

        // A pack's parts, each checked against her slots and acts, with the pack's names joining its wake names.
        private static void CheckPack(ModFile read)
        {
            read.Overrides = read.Overrides ?? new ModOverride[0];
            read.Adds = read.Adds ?? new ModAdds();
            read.Adds.Acts = read.Adds.Acts ?? new ModAct[0];
            read.Adds.Mood = read.Adds.Mood ?? new ModTerm[0];
            if (read.Overrides.Length > MostOverrides) throw new ModException("A pack can take over " + MostOverrides + " slots at most.");
            if (read.Adds.Acts.Length + read.Adds.Mood.Length > MostAdds) throw new ModException("A pack can add " + MostAdds + " acts and mood terms at most.");
            List<string> named = new List<string>();
            foreach (ModOverride one in read.Overrides)
            {
                string slot = (one == null ? "" : one.Slot ?? "").Trim();
                if (slot.Length == 0) throw new ModException("An override needs a slot, like \"lines.md > openers warm\". slots.md in the mods folder lists them.");
                if ((one.Text ?? "").Length > LongestOverride) throw new ModException("The override for " + slot + " is too long. " + LongestOverride + " characters at most.");
                bool heading = slot.IndexOf(" > ", StringComparison.Ordinal) > 0;
                if (one.Whole == heading) throw new ModException(one.Whole ? "\"whole\" takes a whole file, so " + slot + " should be just its file name." : slot + " is a file: add \"whole\": true to take it all, or name a heading.");
                if (named.Contains(slot.ToLowerInvariant())) throw new ModException("The pack takes over " + slot + " twice.");
                string file = heading ? slot.Substring(0, slot.IndexOf(" > ", StringComparison.Ordinal)).Trim() : slot;
                if (!FileSlots.Knows(file)) throw new ModException(file + " isn't one of her files. slots.md in the mods folder lists them.");
                named.Add(slot.ToLowerInvariant());
                one.Slot = slot;
            }
            foreach (ModAct one in read.Adds.Acts)
            {
                if (one == null || string.IsNullOrWhiteSpace(one.Name) || !GoodId.IsMatch(one.Name.Replace(' ', '-'))) throw new ModException("An added act needs a name of lowercase letters, numbers and dashes.");
                if (DesktopNeon.Acts.Find(one.Name) != null && !DesktopNeon.Acts.Added(one.Name)) throw new ModException(one.Name + " is one of her own acts; add to it with a mood term instead.");
                if (one.Like < -5 || one.Like > 5) throw new ModException("An act's like is from -5 to 5.");
                one.Kind = string.IsNullOrWhiteSpace(one.Kind) ? "other" : one.Kind.Trim().ToLowerInvariant();
            }
            foreach (ModTerm one in read.Adds.Mood)
            {
                if (one == null || string.IsNullOrWhiteSpace(one.Act) || Math.Abs(one.Add) > MostTerm) throw new ModException("A mood term needs an act and an add from -" + MostTerm + " to " + MostTerm + ".");
                try { one.Who = DesktopNeon.Acts.WhoOf(one.Who); }
                catch (ArgumentException error) { throw new ModException(error.Message); }
            }
            if (read.Names != null && read.Names.Wake != null)
            {
                List<string> wake = new List<string>(read.WakeNames ?? new string[0]);
                foreach (string one in read.Names.Wake) if (!wake.Contains(one)) wake.Add(one);
                read.WakeNames = wake.ToArray();
            }
        }

        private static void CheckNames(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string name = (names[i] ?? "").Trim();
                if (name.Length < 2 || name.Length > 32 || !GoodName.IsMatch(name)) throw new ModException("\"" + names[i] + "\" can't be a name. Use 2 to 32 letters or numbers, with single spaces, dashes or apostrophes between them.");
                names[i] = name;
            }
        }

        private static void CheckDetails(ModFile read, int newest = Format)
        {
            if (read.Format < 1 || read.Format > newest) throw new ModException("That mod needs format " + read.Format + ", and this DesktopNeon reads " + (newest == 1 ? "format 1" : "up to format " + newest) + ".");
            if (read.Id == null || !GoodId.IsMatch(read.Id)) throw new ModException("A mod's id must be lowercase letters, numbers and dashes.");
            if (string.IsNullOrWhiteSpace(read.Name) || read.Name.Length > 40) throw new ModException("A mod needs a name of up to 40 characters.");
            if (read.Version != null && read.Version.Length > 20) throw new ModException("A mod's version can be up to 20 characters.");
            if (read.Author != null && read.Author.Length > 40) throw new ModException("A mod's author can be up to 40 characters.");
            read.Kind = string.IsNullOrWhiteSpace(read.Kind) ? null : read.Kind.Trim().ToLowerInvariant();
            if (read.Kind != null && read.Kind != "app" && read.Kind != "mod") throw new ModException("A mod's kind is app or mod.");
            read.PlugsInto = string.IsNullOrWhiteSpace(read.PlugsInto) ? null : read.PlugsInto.Trim().ToLowerInvariant();
            if (read.PlugsInto != null && (read.PlugsInto.Length > 40 || read.PlugsInto == read.Id)) throw new ModException("A mod plugs into one app other than itself, named in up to 40 characters.");
            // A description past 200 characters is cut at a word to fit where it shows, rather than the mod refused.
            if (read.Description != null && read.Description.Length > 200)
            {
                string cut = read.Description.Substring(0, 197);
                int space = cut.LastIndexOf(' ');
                read.Description = (space > 150 ? cut.Substring(0, space) : cut).TrimEnd(' ', ',', ';', ':', '.') + "...";
            }
        }

        internal static string Pattern(string[] names)
        {
            string[] longestFirst = (string[])names.Clone();
            Array.Sort(longestFirst, (one, other) => other.Length.CompareTo(one.Length));
            return @"(?<![\p{L}\p{M}\p{N}_])(?:" + string.Join("|", Array.ConvertAll(longestFirst, delegate(string name) { return Regex.Escape(name).Replace(@"\ ", @"\s+"); })) + @")(?![\p{L}\p{M}\p{N}_])";
        }

        // Laid again after a choice in the conflict box.
        internal void Reapply() { Apply(); }

        internal const int MostMenuLines = 400;

        // Each pack's menu layout that is on, by its name, in the collection's order: the later lays over the earlier. None
        // with Stock in use.
        internal List<KeyValuePair<string, string>> MenuLayouts()
        {
            List<KeyValuePair<string, string>> made = new List<KeyValuePair<string, string>>();
            bool core = false;
            try { core = CoreOnly != null && CoreOnly(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            if (core || All == null) return made;
            foreach (Mod mod in Layered()) if (mod.File.Menu != null && mod.File.Menu.Length > 0) made.Add(new KeyValuePair<string, string>(mod.File.Name ?? mod.File.Id, string.Join("\n", mod.File.Menu)));
            return made;
        }

        // The collection in use: its mods' order (ids, first laid first), and whether it is Stock, her core with no pack laid
        // over it. Null leaves the order they were installed in.
        internal Func<List<string>> Order;
        internal Func<bool> CoreOnly;

        // The packs that take over parts of her, on, in the collection's order: listed ones first as it lists them, the rest after
        // in the order they were installed.
        internal List<Mod> Layered()
        {
            List<Mod> packs = All.FindAll(mod => mod.On && (!mod.Code || mod.File.Overrides != null && mod.File.Overrides.Length > 0));
            List<string> order = null;
            try { order = Order == null ? null : Order(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            if (order == null || order.Count == 0) return packs;
            List<Mod> made = new List<Mod>(packs);
            made.Sort(delegate(Mod one, Mod other)
            {
                int a = order.IndexOf(one.File.Id), b = order.IndexOf(other.File.Id);
                if (a < 0) a = int.MaxValue;
                if (b < 0) b = int.MaxValue;
                return a != b ? a.CompareTo(b) : packs.IndexOf(one).CompareTo(packs.IndexOf(other));
            });
            return made;
        }

        // Told after the mods on and off change, for what lays them as a whole (tree mods' panels).
        internal Action Applied;

        private void Apply()
        {
            try { if (Applied != null) Applied(); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            string[] names = WakeNames;
            List<string> exact = new List<string>(names);
            List<string> soundsLike = new List<string>(names);
            soundsLike.Add(DesktopNeon.Brain.HerName);
            bool wantSounds = false;
            foreach (Mod mod in All)
            {
                if (!mod.On) continue;
                exact.AddRange(mod.File.HeardAs ?? new string[0]);
                wantSounds |= mod.File.SoundsLike;
            }
            // The pools a mod has taken over. Rebuilt whole from the mods that are on, so turning one off is
            // enough to give her own lines back and nothing can be left behind.
            Zones.DropAll();
            foreach (Mod mod in All) if (mod.On && mod.File.Zones != null && mod.File.Zones.Count > 0) Zones.Claim(mod.File.Name ?? mod.File.Id, mod.File.Zones);
            Zones.Write();
            // Packs' slots, acts and mood terms, rebuilt whole from the packs that are on, in the collection's order; with Stock
            // in use, none, so she is her core alone.
            List<KeyValuePair<string, ModFile>> packs = new List<KeyValuePair<string, ModFile>>();
            bool core = false;
            try { core = CoreOnly != null && CoreOnly(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            List<Mod> packMods = core ? new List<Mod>() : Layered();
            foreach (Mod mod in packMods) packs.Add(new KeyValuePair<string, ModFile>(mod.File.Name ?? mod.File.Id, mod.File));
            FileSlots.Hold(packMods);
            DesktopNeon.Acts.Hold(packs);
            FileSlots.Write();
            called = exact.Count == 0 ? null : new Regex(Pattern(exact.ToArray()), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            sounds = wantSounds ? new SoundsLike(soundsLike) : null;
            ApplySkin();
            LayPacks();
            SetSkills();
            note = names.Length == 0 ? "" : "\nThey can also call you " + Listed(names) + ". Those are nicknames for you, so answer to them like your own name.";
        }

        // ---------- Personalities and moods from mods ----------

        private const string LaidFile = "laid-packs.txt";
        private const int LongestPack = 200000, LongestPackName = 40;

        // Packs the active mods bring, written into her folders and taken away again when a mod stops bringing them.
        // laid-packs.txt notes what was written, so edited or older files are left alone; senpai ones only with the
        // switch on.
        internal void LayPacks()
        {
            try
            {
                string ledger = Path.Combine(folder, LaidFile);
                Dictionary<string, string> laid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(ledger))
                    foreach (string row in File.ReadAllLines(ledger))
                    {
                        int tab = row.IndexOf('\t');
                        if (tab > 0) laid[row.Substring(tab + 1)] = row.Substring(0, tab);
                    }
                Dictionary<string, string> wanted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> senpai = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Mod mod in All)
                {
                    if (!mod.On) continue;
                    Want(wanted, senpai, mod.File.Personalities, true);
                    Want(wanted, senpai, mod.File.Moods, false);
                }
                bool changed = false;
                foreach (KeyValuePair<string, string> one in new List<KeyValuePair<string, string>>(laid))
                {
                    if (wanted.ContainsKey(one.Key)) continue;
                    try { if (File.Exists(one.Key) && Fingerprint(File.ReadAllText(one.Key)) == one.Value) File.Delete(one.Key); }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    laid.Remove(one.Key);
                    changed = true;
                }
                foreach (KeyValuePair<string, string> one in wanted)
                {
                    if (senpai.Contains(one.Key) && !Brain.SenpaiOn) continue;
                    string print = Fingerprint(one.Value), had;
                    bool ours = laid.TryGetValue(one.Key, out had);
                    try
                    {
                        if (File.Exists(one.Key) && (!ours || had == print || Fingerprint(File.ReadAllText(one.Key)) != had)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(one.Key));
                        File.WriteAllText(one.Key, one.Value, new UTF8Encoding(false));
                        laid[one.Key] = print;
                        changed = true;
                    }
                    catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                    catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
                }
                if (!changed) return;
                List<string> rows = new List<string>();
                foreach (KeyValuePair<string, string> one in laid) rows.Add(one.Value + "\t" + one.Key);
                Directory.CreateDirectory(folder);
                File.WriteAllLines(ledger, rows.ToArray());
                Personalities.Forget();
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        private static void Want(Dictionary<string, string> wanted, HashSet<string> senpai, ModPack[] packs, bool personality)
        {
            if (packs == null) return;
            foreach (ModPack pack in packs)
            {
                if (pack == null || string.IsNullOrWhiteSpace(pack.Name) || string.IsNullOrWhiteSpace(pack.Text) || pack.Text.Length > LongestPack) continue;
                string name = Regex.Replace(pack.Name.Trim(), @"[^\p{L}\p{N} _-]", "").Trim();
                if (name.Length == 0 || name.Length > LongestPackName) continue;
                string path = personality
                    ? (pack.Senpai ? Personalities.SenpaiPathOf(name) : Personalities.PlainPathOf(name))
                    : (pack.Senpai ? Dynamics.SenpaiPathOf(name) : Dynamics.PlainPathOf(name));
                if (string.IsNullOrEmpty(path) || wanted.ContainsKey(path)) continue;
                // Her packs open with their name as a title, which is how a file in the senpai folder is known.
                string text = pack.Text.Replace("\r\n", "\n").Trim();
                if (!text.StartsWith("# ", StringComparison.Ordinal)) text = "# " + name + "\n\n" + text;
                wanted[path] = text.Replace("\n", Environment.NewLine) + Environment.NewLine;
                if (pack.Senpai) senpai.Add(path);
            }
        }

        private static string Fingerprint(string text)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] sum = sha.ComputeHash(Encoding.UTF8.GetBytes((text ?? "").Replace("\r\n", "\n")));
                StringBuilder hex = new StringBuilder();
                foreach (byte b in sum) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        internal string LogPath { get { return Path.Combine(folder, LogFile); } }

        internal Action<string, bool> HeardSpeech;

        // Her hearing log, kept like her other logs: what her ears heard and whether it was for her, the last LogLines lines.
        internal void LogHearing(string heard, bool forHer)
        {
            Action<string, bool> tell = HeardSpeech;
            if (tell != null) tell(heard, forHer);
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + (forHer ? " | FOR HER | " : " | ignored | ") + heard + Environment.NewLine);
                if (new FileInfo(LogPath).Length < LogLines * 120) return;
                string[] lines = File.ReadAllLines(LogPath);
                if (lines.Length <= LogLines) return;
                string[] kept = new string[LogLines];
                Array.Copy(lines, lines.Length - LogLines, kept, 0, LogLines);
                File.WriteAllLines(LogPath, kept);
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        internal static string Listed(string[] names)
        {
            if (names.Length < 2) return string.Join("", names);
            string[] front = new string[names.Length - 1];
            Array.Copy(names, front, front.Length);
            return string.Join(", ", front) + " or " + names[names.Length - 1];
        }

        private readonly HashSet<string> problemsSaid = new HashSet<string>();

        private HashSet<string> Off()
        {
            string file = Path.Combine(folder, OffFile);
            return new HashSet<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
        }

        // Earlier builds laid both doors in on. // No forced door intros until the new intro is done. Once, each door goes off unless its intro
        // is picked in Toggles > Intros; after that its switch is theirs. Returns the doors turned off.
        internal const string DoorsOffMark = "doors-off-once.txt";

        internal static List<string> DoorsOffOnce(string data, string intros)
        {
            List<string> turned = new List<string>();
            string folder = Path.Combine(data, "mods"), mark = Path.Combine(folder, DoorsOffMark);
            try
            {
                if (!Directory.Exists(folder) || File.Exists(mark)) return turned;
                List<string> picked = new List<string>((intros ?? "").ToLowerInvariant().Split(','));
                string file = Path.Combine(folder, OffFile);
                List<string> off = new List<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
                // Door Intro holds both doors: off unless one of them is picked.
                if (!off.Contains(DoorId) && !picked.Contains("door") && !picked.Contains("door2")) { off.Add(DoorId); turned.Add(DoorId); }
                File.WriteAllLines(file, off.ToArray());
                File.WriteAllText(mark, "Both doors were turned off once here; picked in Toggles > Intros, a door stays on." + Environment.NewLine);
                if (turned.Count > 0) Brain.Log("mods", -1, "Turned off " + string.Join(" and ", turned.ToArray()) + ": no door intro starts by itself.");
            }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            return turned;
        }

        // A mod laid in off, turned on once from outside, like an old setting that had its game on.
        internal static void TurnOnLaid(string data, string id)
        {
            string file = Path.Combine(data, "mods", OffFile);
            if (!File.Exists(file)) return;
            List<string> off = new List<string>(File.ReadAllLines(file));
            if (off.RemoveAll(delegate(string one) { return one == id; }) == 0) return;
            File.WriteAllLines(file, off.ToArray());
        }

        private void WriteOff(HashSet<string> off)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, OffFile), off);
            // In her settings.json's mods block, so it is written with her other settings (on close, before an update).
            SettingsFile.Changed();
        }
    }
}
