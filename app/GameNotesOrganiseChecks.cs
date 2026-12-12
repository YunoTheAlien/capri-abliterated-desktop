#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A saved controls file organised by a stand-in brain: headings, the combination comment and .bak on a good reply;
        // a lost or added word or an empty reply refused; a newer save wins; an unchanged close asks nothing.
        private void SmokeGameControlsOrganise(List<string> checks, string output)
        {
            string folderWas = GameNotes.Folder;
            Func<string, string, int, string> organiserWas = GameNotes.Organiser;
            string folder = Path.Combine(output, "organise-games");
            List<string> wrong = new List<string>();
            try
            {
                Directory.CreateDirectory(folder);
                GameNotes.Folder = folder;
                const string Game = "Lantern Quest";
                string path = GameNotes.OpenControls(Game).Path;
                string saved = "# Controls for Lantern Quest\n\n- Shoot with the left mouse.\n- WASD walks.\n- control+e opens the map.\n- Hold Q for the thing.";
                Action save = () => File.WriteAllText(path, saved + "\n");
                Func<string> read = () => File.ReadAllText(path).Trim();
                int asked = 0;
                string reply = null;
                GameNotes.Organiser = (system, user, limit) => { asked++; return reply; };

                // Organised: headings, the line it can't pair kept with the line under it, CTRL+E, and the comment added.
                save();
                reply = "```\n# Controls for Lantern Quest\n\n## Move\n- WASD walks.\n\n## Hits\n- Shoot with the left mouse.\n\n## Other\n- CTRL+E opens the map.\n- Hold Q for the thing.\n" + GameNotes.CannotPair + "\n```";
                string result = GameNotes.OrganiseNow(Game, saved);
                string now = read();
                if (result != null) wrong.Add("a good organise was refused: " + result);
                else
                {
                    if (!now.Contains("## Move") || !now.Contains("## Hits") || now.Contains("```")) wrong.Add("not organised as replied: " + now);
                    if (!now.Contains("- Hold Q for the thing.\n" + GameNotes.CannotPair)) wrong.Add("the line it couldn't pair lost its place or its note");
                    if (!now.StartsWith("# Controls for Lantern Quest\n" + GameNotes.ComboComment, StringComparison.Ordinal)) wrong.Add("the combination comment isn't under the first line");
                    if (!File.Exists(path + ".bak") || File.ReadAllText(path + ".bak").Trim() != saved) wrong.Add("the old text isn't in .bak");
                }

                // Refused: a word gone, a word added, an empty reply. The file stays as saved.
                foreach (string[] bad in new[]
                {
                    new[] { "a word gone", "# Controls for Lantern Quest\n## Move\n- WASD walks.\n## Hits\n- Shoot with the mouse.\n## Other\n- control+e opens the map.\n- Hold Q for the thing." },
                    new[] { "a word added", "# Controls for Lantern Quest\n## Move\n- WASD walks fast.\n## Hits\n- Shoot with the left mouse.\n## Other\n- control+e opens the map.\n- Hold Q for the thing." },
                    new[] { "an empty reply", "" },
                })
                {
                    save();
                    reply = bad[1];
                    result = GameNotes.OrganiseNow(Game, saved);
                    if (result == null || read() != saved) wrong.Add(bad[0] + " was written: " + (result ?? "no refusal"));
                }

                // A save while her brain works wins over the reply.
                save();
                string newer = saved + "\n- Space jumps.";
                GameNotes.Organiser = (system, user, limit) => { File.WriteAllText(path, newer + "\n"); return "# Controls for Lantern Quest\n## Move\n- WASD walks.\n## Other\n- Shoot with the left mouse.\n- control+e opens the map.\n- Hold Q for the thing."; };
                result = GameNotes.OrganiseNow(Game, saved);
                if (result == null || read() != newer) wrong.Add("a save in between was overwritten: " + (result ?? "written"));

                // An unchanged close asks nothing; a changed one asks once, off her thread, and a brain that throws leaves it as saved.
                save();
                asked = 0;
                reply = null;
                GameNotes.Organiser = (system, user, limit) => { asked++; throw new BrainException("no brain"); };
                if (GameNotes.AfterEdit(Game, saved) || asked != 0) wrong.Add("an unchanged close asked her brain");
                if (!GameNotes.AfterEdit(Game, "# Controls for Lantern Quest")) wrong.Add("a changed close didn't ask her brain");
                for (int waited = 0; asked == 0 && waited < 3000; waited += 20) Thread.Sleep(20);
                Thread.Sleep(100);
                if (asked != 1 || read() != saved) wrong.Add("a changed close asked " + asked + " times, file " + (read() == saved ? "as saved" : "changed"));
            }
            finally
            {
                GameNotes.Folder = folderWas;
                GameNotes.Organiser = organiserWas;
            }
            checks.Add(wrong.Count == 0
                ? "PASS game controls organised: a changed save comes back under headings with the combination comment and its old text in .bak, a line it can't pair keeps its place with the note under it, control+e may be CTRL+E, a lost or added word or an empty reply leaves it as saved, a save in between wins, an unchanged close asks nothing"
                : "FAIL game controls organised: " + string.Join("; ", wrong.ToArray()));
        }
    }
}
#endif
