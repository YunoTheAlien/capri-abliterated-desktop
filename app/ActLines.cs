using System;

namespace CapriDesktop
{
    // What she says when they do something to her: picked up, kissed, patted, a high five, fed, a treat, thrown, dizzy, a
    // sorry. Her lines live here, in reactions.md, where they can be read, changed and grown, not in her code (D-012).
    internal static class ActLines
    {
        internal const string FileName = "reactions.md";

        internal const string PickedUp = "When you pick her up";
        internal const string Kissed = "When you kiss her";
        internal const string Patted = "When you pat her";
        internal const string PatMakesUp = "When a pat makes up for it";
        internal const string HighFive = "When you high five her";
        internal const string Fed = "When you feed her";
        internal const string Treated = "When you give her a treat";
        internal const string TreatMakesUp = "When a treat makes up for it";
        internal const string Thrown = "When you throw her";
        internal const string Dizzy = "When she is dizzy";
        internal const string Sorry = "When you say sorry";
        internal const string ThrownAgain = "When you throw her again";
        internal const string Sulking = "When she sulks";
        internal const string Pouting = "When you leave her alone too long";
        internal const string Dodging = "When she dodges your hand";
        internal const string MissedYou = "When you come back to her sulk";
        internal const string OverIt = "When she gets over a sulk";
        internal const string FirstDodge = "When she dodges you the first time";

        internal static readonly string[] Headings = { PickedUp, Kissed, Patted, PatMakesUp, HighFive, Fed, Treated, TreatMakesUp, Thrown, Dizzy, Sorry, ThrownAgain, Sulking, Pouting, Dodging, MissedYou, OverIt, FirstDodge };

        private static readonly LineFile file = new LineFile(delegate { return Defaults; });

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        internal static string Text { get { return file.Text; } }
        internal static WrittenNote Open() { return file.Open(); }
        internal static string[] Lines(string section) { return file.Lines(section) ?? new string[0]; }
        internal static void Write(bool over) { file.Write(over); }
        internal static void Forget() { file.Forget(); }

        internal static string Defaults { get { return LinePools.Get("ActLines", "Defaults"); } }
    }
}
