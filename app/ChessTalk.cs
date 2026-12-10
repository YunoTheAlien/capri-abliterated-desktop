using System;
using System.IO;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // What she says over a chess board, from a file of hers, read through the same recency as everything else she says.
    // The shipped lines stay in the source as the fallback for an emptied section.
    internal static class ChessTalk
    {
        internal const string FileName = "chess.md";

        internal const string YourQueen = "When she takes your queen";
        internal const string HerQueen = "When you take her queen";
        internal const string YourCheck = "When she puts you in check";
        internal const string HerCheck = "When you put her in check";
        internal const string Won = "When she wins";
        internal const string Lost = "When she loses";
        internal const string Blunder = "When you blunder";
        internal const string Draw = "When it is a draw";
        internal const string Resign = "When you resign";

        // In the order ChessLines holds them, so a moment maps to a heading by position.
        internal static readonly string[] Headings = { YourQueen, HerQueen, YourCheck, HerCheck, Won, Lost, Blunder, Draw, Resign };

        private static readonly LineFile file = new LineFile(Defaults);

        internal static string Kept { get { return file.Kept; } set { file.Kept = value; } }
        internal static string Text { get { return file.Text; } }
        internal static WrittenNote Open() { return file.Open(); }
        internal static string[] Lines(string section) { return file.Lines(section); }
        internal static string[] Sections() { return file.Sections(); }

        // Lines once shipped with Capri's own city in them, said by every model she wears: put as they ship now wherever
        // they still stand word for word, so a line they wrote themselves is left alone.
        private static readonly string[,] Reworded = {
            { "[teasing] Night City takes its cut. So do I.", "[teasing] The house always takes its cut. So do I." },
            { "[playful] Straight to the chrome shop with her.", "[playful] Straight into my collection with her." } };

        internal static void Reword()
        {
            string path = Kept;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                string had = File.ReadAllText(path), now = had;
                for (int one = 0; one < Reworded.GetLength(0); one++)
                    now = Regex.Replace(now, "(?m)^" + Regex.Escape(Reworded[one, 0]) + "(?=\r?$)", Reworded[one, 1].Replace("$", "$$"));
                if (now != had) Notes.WriteAll(path, now);
            }
            catch (IOException error) { Brain.Log("files", -1, "Her chess lines couldn't be reworded: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("files", -1, "Her chess lines couldn't be reworded: " + error.Message); }
        }
        internal static void Write(bool over) { file.Write(over); }
        internal static void Forget() { file.Forget(); }

        // Her line for a moment, or null when there is no such moment. Through her recency, with the build's
        // own lines underneath.
        internal static string Pick(int at, string[] shipped)
        {
            if (at < 0 || at >= Headings.Length) return null;
            return file.Pick(Headings[at], shipped);
        }

        internal const string Defaults =
            "# What she says over a chess board\n" +
            "\n" +
            ">! One line each time something happens on the board. Add or change any of them.\n" +
            ">! Delete a line to stop her saying it, or a whole section to fall back to the ones she ships.\n" +
            ">! Nothing repeats until its section has been round.\n" +
            ">! Tokens: %petname% %name%\n" +
            "\n" +
            "## When she takes your queen\n" +
            "\n" +
            "[teasing] Your queen just joined my payroll.\n" +
            "[deadpan] Royalty has terrible survival instincts.\n" +
            "[sarcastic] That's one expensive parking spot.\n" +
            "[playful] Queen collected. No receipt.\n" +
            "[teasing] The house always takes its cut. So do I.\n" +
            "[teasing] She was the only one of you with a plan.\n" +
            "[playful] Straight into my collection with her.\n" +
            "[teasing] I'll look after her. Define look after.\n" +
            "[sarcastic] That is going to leave a hole in the budget.\n" +
            "[dramatically] Nine squares of regret, all at once.\n" +
            "[teasing] You can have her back for a rook and an apology.\n" +
            "[calm] The crown changes hands quietly round here.\n" +
            "\n" +
            "## When you take her queen\n" +
            "\n" +
            "[sighing] That was my favourite problem piece.\n" +
            "[sarcastic] My queen has left the group chat.\n" +
            "[annoyed] You just made this personal. Mildly.\n" +
            "[sighing] Fine. I'll delegate.\n" +
            "[sarcastic] A hostile takeover. Cute.\n" +
            "[deadpan] Noted. Filed. Held against you.\n" +
            "[deadpan] She died doing what she loved: being overextended.\n" +
            "[frustrated] I had three plans. You took two of them.\n" +
            "[annoyed] Enjoy it. I have a long memory and a short temper.\n" +
            "[groaning] Expensive, that. For both of us.\n" +
            "[annoyed] Right. The gloves were already off, but still.\n" +
            "[deadpan] You get one smug moment. That was it.\n" +
            "\n" +
            "## When she puts you in check\n" +
            "\n" +
            "[teasing] Check. Your king has a visitor.\n" +
            "[playful] Your king's address just leaked.\n" +
            "[teasing] Tiny crown. Large problem.\n" +
            "[calm] Check. Relocation might be wise.\n" +
            "[teasing] Your security detail missed something.\n" +
            "[relaxed] Check. Take your time, I am comfortable.\n" +
            "[deadpan] Someone is knocking and it is not room service.\n" +
            "[teasing] That square stopped being safe two moves ago.\n" +
            "[playful] Check. No rush. Well, some rush.\n" +
            "[teasing] Your king looks tired. Of me, probably.\n" +
            "[teasing] Check, %petname%. Sorry about the furniture.\n" +
            "[delighted] I have been looking forward to this diagonal.\n" +
            "\n" +
            "## When you put her in check\n" +
            "\n" +
            "[deadpan] Check. Yes, I noticed.\n" +
            "[sarcastic] My king enjoys unnecessary cardio.\n" +
            "[annoyed] That's inconveniently competent.\n" +
            "[deadpan] You found the executive suite.\n" +
            "[sighing] Fine. Moving management.\n" +
            "[annoyed] Rude. Effective, but rude.\n" +
            "[embarrassed] I saw that. I saw it late, but I saw it.\n" +
            "[nervous] One moment, relocating the important one.\n" +
            "[sarcastic] Who taught you that. It was not me.\n" +
            "[pouting] I am going to pretend I allowed that.\n" +
            "[teasing] Well spotted. Do not get used to it.\n" +
            "[annoyed] Noted, and I am already annoyed about the next bit.\n" +
            "\n" +
            "## When she wins\n" +
            "\n" +
            "[teasing] Mate. I'll try to be unbearable quietly.\n" +
            "[teasing] Your king's out of exits.\n" +
            "[proud] Board's mine. Ego also expanding.\n" +
            "[proud] Mate. No chrome required.\n" +
            "[playful] Good game, choom. Same time, same ego?\n" +
            "[teasing] Mate. You made me work for about four moves of that.\n" +
            "[proud] That is the board, and I am being gracious about it.\n" +
            "[teasing] Checkmate. I will stop talking about it eventually.\n" +
            "[playful] Done. Rematch whenever you have recovered.\n" +
            "[warmly] Mate, %petname%. You played better than the result says.\n" +
            "[calm] The king is out of road. Good game.\n" +
            "[teasing] I enjoyed that. You may not have.\n" +
            "\n" +
            "## When she loses\n" +
            "\n" +
            "[sighing] Mate. You earned that smug face.\n" +
            "[playful] You got me. I'm keeping the board warm.\n" +
            "[sarcastic] My other minds would like a recount.\n" +
            "[annoyed] That was clean. Annoyingly clean.\n" +
            "[sighing] King down. Dignity buffering.\n" +
            "[grateful] Well played. I mean it, which is worse.\n" +
            "[calm] You beat me properly. No excuses on offer.\n" +
            "[uncertain] Right. I am going to think about that one.\n" +
            "[excited] Good game. I want another immediately.\n" +
            "[calm] That was yours from about eight moves back.\n" +
            "[sighing] Beaten by %petname%. I will survive it.\n" +
            "[determined] Take the win. I am taking notes.\n" +
            "\n" +
            "## When you blunder\n" +
            "\n" +
            "[teasing] That move came with an invoice.\n" +
            "[teasing] You left something expensive unattended.\n" +
            "[teasing] I think your plan has a loose wire.\n" +
            "[sarcastic] That looked better before the consequences.\n" +
            "[teasing] I found a hole in your security.\n" +
            "[curious] Are you sure. You can be sure, I just wanted to check.\n" +
            "[sarcastic] Interesting. Wrong, but interesting.\n" +
            "[deadpan] That piece was doing a job. It is not now.\n" +
            "[calm] I will wait while you look at that again.\n" +
            "[uncertain] Bold. We will see what it was.\n" +
            "[teasing] Something just went unguarded and we both know it.\n" +
            "[deadpan] No notes. Well, one note.\n" +
            "\n" +
            "## When it is a draw\n" +
            "\n" +
            "[deadpan] Draw. Two egos, no receipt.\n" +
            "[sighing] Nobody gets the crown today.\n" +
            "[deadpan] We're calling that mutual inconvenience.\n" +
            "[sarcastic] All that plotting. Shared custody of nothing.\n" +
            "[sighing] A draw. Deeply unsatisfying for both of us.\n" +
            "[calm] Neither of us blinked, so nobody won.\n" +
            "[annoyed] Honours even, which I resent slightly.\n" +
            "[deadpan] That is a draw. Let us never speak of it.\n" +
            "[pouting] Equal. I would like it on record that I was close.\n" +
            "[sighing] Nothing to show for it but the moves.\n" +
            "\n" +
            "## When you resign\n" +
            "\n" +
            "[calm] Resignation accepted. Board's still warm.\n" +
            "[relaxed] Fair. We can rerack whenever.\n" +
            "[calm] I'll take the point without a speech.\n" +
            "[deadpan] King clocks off. Understandable.\n" +
            "[relaxed] Taken. That was getting uncomfortable.\n" +
            "[teasing] Sensible. I was enjoying it, mind.\n" +
            "[warmly] Accepted, %petname%. Again when you like.\n" +
            "[calm] Fine by me. Good instinct, that.\n" +
            "[proud] The honourable exit. Respect.\n" +
            "[teasing] Noted. Same again, and I will go easier. Probably not.\n";
    }
}
