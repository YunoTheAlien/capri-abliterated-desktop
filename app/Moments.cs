using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CapriDesktop
{
    // The lines she says on her own: popping in, wanting attention, waking to her name, noticing the PC struggling.
    // From a file, through the same recency as her other lines; a personality or mood with its own lines speaks first.
    internal static class Moments
    {
        internal const string FileName = "moments.md";

        internal const string PopIn = "When she pops in";
        internal const string Attention = "When she wants attention";
        internal const string CameBack = "When you come back to her";
        internal const string Ignored = "When you keep ignoring her";
        internal const string Woken = "When she wakes to her name";
        internal const string Struggling = "When the PC is struggling";
        internal const string HerGame = "When a game she knows is on";
        internal const string HerSong = "When a song she knows is on";
        internal const string KeepAway = "When she is playing keep away";
        internal const string WantsUp = "When she wants picking up";
        internal const string WantsPat = "When she wants a pat";
        internal const string Lonely = "When she is lonely";
        internal const string MissesYou = "When she misses you";
        internal const string Peckish = "When she is peckish";
        internal const string Hungry = "When she is hungry";
        internal const string BrainEmpty = "When her brain sends nothing";
        internal const string Pipe = "When she drops the pipe";
        internal const string ScrollTooLong = "When you have been scrolling too long";
        internal const string ScrollPerch = "When she sits on your scroll";
        internal const string ScrollSulk = "When you keep scrolling past her";
        internal const string ScrollPout = "When you still keep scrolling";
        internal const string ScrollTimeUp = "When your five more minutes of scrolling are up";
        internal const string ScrollSnooze = "When you ask for five more minutes of scrolling";
        internal const string ScrollSnoozeAgain = "When you ask for five more scrolling again";
        internal const string ScrollRefused = "When she says no to more scrolling";
        internal const string ScrollFree = "When you put the scroll down";
        internal const string SwarmNote = "When her copies leave you a note";
        internal const string SwarmFake = "When her copies fake a scare";
        internal const string SwarmHaul = "When her copies haul your things";
        internal const string OtherAi = "When you talk to another AI";
        internal const string WantsWash = "When she wants a wash";
        internal const string Bookmark = "When she offers your bookmarks";
        internal const string Halloween = "On Halloween";
        internal const string SwarmOwned = "When her copies own up to the scare";
        internal const string SwarmSorry = "When her copies want a sorry";
        // A worn pack's own sections for her silly lines and her flirty openers: no plain set, so a pack without them says none.
        internal const string Funny = "When she says something silly";
        internal const string FlirtFirst = "When she opens with a flirt";
        // Her hello and goodbye for a personality with none of its own.
        internal const string StartUp = "When she starts up";
        internal const string Goodbye = "When she says goodbye";

        internal static readonly string[] Headings = { PopIn, Attention, CameBack, Ignored, Woken, Struggling, HerGame, HerSong, KeepAway, WantsUp, WantsPat, Lonely, MissesYou, Peckish, Hungry, BrainEmpty, Pipe, ScrollTooLong, ScrollPerch, ScrollSulk, ScrollPout, ScrollTimeUp, ScrollSnooze, ScrollSnoozeAgain, ScrollRefused, ScrollFree, SwarmNote, SwarmFake, SwarmHaul, OtherAi, WantsWash, Bookmark, Halloween, SwarmOwned, SwarmSorry, StartUp, Goodbye };

        // The machinery is shared with her other line files, so this one is its names, its lines, and nothing
        // else. See LineFile for what every one of them does.
        private static readonly LineFile file = new LineFile(Defaults);

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        internal static string Text { get { return file.Text; } }
        internal static WrittenNote Open() { return file.Open(); }
        // Her personality's and mood's own lines for the moment come first, and grown ones join, as for her reactions.
        internal static string Pick(string section, string[] stock) { return file.Pick(section, stock, Personalities.Lines); }
        internal static string[] Lines(string section) { return file.Lines(section); }
        internal static string[] Sections() { return file.Sections(); }
        internal static void Write(bool over) { file.Write(over); }
        internal static void Forget() { file.Forget(); }

        internal static string Defaults { get { return LinePools.Get("Moments", "Defaults"); } }

        // Words only Capri says: grown lines with any of them are not passed to another model.
        internal static readonly System.Text.RegularExpressions.Regex HersOnly = new System.Text.RegularExpressions.Regex(@"(?i)\b(choom\w*|preem|gonk\w*|eddies|nova|Night\s+City|corpo\w*|gremlin\w*|Capri)\b");

        // The plain check-in lines for a worn model with none of its own, by heading: her moments and check-ins.md headings.
        private static Dictionary<string, string[]> plain;
        private static readonly object plainGate = new object();

        internal static string[] Plain(string heading)
        {
            lock (plainGate)
                if (plain == null)
                {
                    plain = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                    try { foreach (KeyValuePair<string, string[]> one in LineFile.Parsed(LinePools.Get("WornLines", "Plain"))) plain[one.Key] = one.Value; }
                    catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                }
            string[] lines;
            return plain.TryGetValue(heading ?? "", out lines) ? lines : new string[0];
        }

        // The worn pack's own lines for a heading, from its personality.md, read again only when the file changes.
        private static string packPath;
        private static long packStamp;
        private static Dictionary<string, string[]> packLines = new Dictionary<string, string[]>();

        internal static string[] PackOwn(string heading)
        {
            string path = Brain.PersonalityPath;
            try
            {
                long stamp = Stamps.Of(path);
                lock (plainGate)
                {
                    if (path != packPath || stamp != packStamp)
                    {
                        Dictionary<string, string[]> found = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                        if (stamp != 0)
                            foreach (KeyValuePair<string, string[]> one in LineFile.Parsed(FileSlots.Over(Brain.PersonalityName, File.ReadAllText(path))))
                                found[one.Key] = Array.ConvertAll(one.Value, line => line.StartsWith("- ", StringComparison.Ordinal) ? line.Substring(2).Trim() : line);
                        packLines = found;
                        packPath = path;
                        packStamp = stamp;
                    }
                    string[] lines;
                    return packLines.TryGetValue(heading ?? "", out lines) ? lines : new string[0];
                }
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); return new string[0]; }
        }

        // A check-in's pool: hers while Capri is worn; under another model the pack's own lines or the plain set, with the
        // personality's and mood's shared ones first as for her.
        internal static string[] WornPool(string heading, string[] hers)
        {
            if (Brain.CapriWorn) return hers;
            string[] own = PackOwn(heading), under = own.Length > 0 ? own : Plain(heading), shared = null;
            try { shared = Personalities.Lines(heading, under); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            return shared != null && shared.Length > 0 ? shared : under;
        }

        // One check-in line: hers, picked her usual way, while Capri is worn; under another model one from WornPool.
        internal static string WornPick(string heading, Func<string> hers)
        {
            if (Brain.CapriWorn) return hers();
            string said = Sayings.OneOf(WornPool(heading, null));
            return said == null ? null : Them.Fill(said);
        }
    }
}
