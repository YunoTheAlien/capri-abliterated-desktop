using System;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // What she says when they answer a question of hers, from answers.md: "<her question> / yes", "/ no" and "/ other".
    // With none written for it, her brain is told what she asked, so a "yes" never reaches it alone.
    internal static class Answers
    {
        internal const string FileName = "answers.md";
        internal const string Yes = "yes";
        internal const string No = "no";
        internal const string Other = "other";

        // How long a question of hers waits for its answer.
        internal const double Waits = 600;

        private static readonly LineFile file = new LineFile(delegate { return Defaults; });

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        internal static string Text { get { return file.Text; } }
        internal static WrittenNote Open() { return file.Open(); }
        internal static void Write(bool over) { file.Write(over); }
        internal static void Forget() { file.Forget(); }

        // A line of hers that asks something: it ends in a question mark once her cues and marks are off it.
        internal static bool Asks(string said)
        {
            string text = (said ?? "").Trim().TrimEnd('"', '\'', ')', ' ');
            return text.Length > 1 && text.EndsWith("?", StringComparison.Ordinal);
        }

        // Their message read as an answer to it: yes, no, or a short something else. Null for a message that is its own
        // thing, long enough to be more than an answer.
        internal static string Kind(string answer)
        {
            string text = (answer ?? "").Trim();
            if (text.Length == 0) return null;
            if (Security.Agrees(text)) return Yes;
            if (Security.Declines(text) || Regex.IsMatch(text, @"^(not really|not now|maybe later|no thanks|no thank you|i'?m good|i'?m ok(ay)?)\b", RegexOptions.IgnoreCase)) return No;
            return Regex.Matches(text, @"[\p{L}\p{N}']+").Count <= 6 ? Other : null;
        }

        // Her own line for that answer to that question, or null when she has none written. Its own section first, else a
        // family's: "## ...Again? / no" answers every question of hers ending "Again?", the longest ending that fits.
        internal static string For(string question, string kind)
        {
            if (string.IsNullOrEmpty(question) || string.IsNullOrEmpty(kind)) return null;
            string own = file.Pick(Section(question, kind), null);
            if (own != null) return own;
            string asked = question.Trim(), family = null, ending = " / " + kind;
            // Another model asked it without Capri's slang: a heading with slang matches as it was asked.
            if (!Brain.Slangy)
                foreach (string section in file.Sections())
                {
                    if (!section.EndsWith(ending, StringComparison.OrdinalIgnoreCase) || !Brain.SlangIn(section)) continue;
                    string head = section.Substring(0, section.Length - ending.Length);
                    if (string.Equals(Brain.Unslanged(head, Brain.Nickname), asked, StringComparison.OrdinalIgnoreCase) || string.Equals(Brain.Unslanged(head, ""), asked, StringComparison.OrdinalIgnoreCase))
                        return file.Pick(section, null);
                }
            int longest = 0;
            foreach (string section in file.Sections())
            {
                if (!section.StartsWith(Family, StringComparison.Ordinal) || !section.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) continue;
                string tail = section.Substring(Family.Length, section.Length - Family.Length - ending.Length).Trim();
                if (tail.Length > longest && asked.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) { family = section; longest = tail.Length; }
            }
            return family == null ? null : file.Pick(family, null);
        }

        internal const string Family = "...";

        internal static string Section(string question, string kind) { return question.Trim() + " / " + kind; }

        // What her brain is told with their answer when she has no line of her own for it: a yes to something she offered
        // is her cue to do it now, and a no is taken without asking again.
        internal static string Note(string question, string kind = null)
        {
            string then = kind == Yes ? " If you offered to do something, do it now instead of asking again." : kind == No ? " Take the no and move on; don't ask it again." : "";
            return "\n(You just asked them: \"" + question.Trim() + "\". This message is their answer to it." + then + ")";
        }

        internal static string Defaults { get { return
            "# What she says when you answer her\n" +
            "\n" +
            ">! When she asks you something and you answer it, she says one of these. Each question has three sections: its\n" +
            ">! words then / yes, / no or / other (any other short answer). With none for a question, her brain answers,\n" +
            ">! told what she asked. Add a question's sections to give her own answers to it. A section starting ... answers\n" +
            ">! every question ending with the rest, like ...Again? for each of hers that ends Again?.\n" +
            ">! Tokens: %petname% %name%\n" +
            AnswerLines.Offers + AnswerLines.Families + AnswerLines.Invites + AnswerLines.Checks + AnswerLines.Asks1 + AnswerLines.Asks2 + AnswerLines.Open1 + AnswerLines.Asks3 + AnswerLines.Asks4 + AnswerLines.Asks5 + AnswerLines.Asks6; } }
    }
}
