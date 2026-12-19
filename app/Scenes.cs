using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Her scenes: a long run of her talking (a poem, a story, her day, an interest, history; her other side's own). She
    // asks first; a yes starts it, a question pauses it, and only a clear stop, asked once more, ends it.
    internal static class Scenes
    {
        private enum Stage { None, Asked, Running, Resume, Sure }

        private static readonly object gate = new object();
        private static Stage stage = Stage.None;
        private static string kind, starter, subject = "", voice = "", lastSaid = "", topic = "";

        // What the chat box shows over each part: the kind and what it's about, "scene: poem about Concerts", not "scene".
        internal static string Title
        {
            get
            {
                lock (gate)
                {
                    string what = KindOf(kind ?? "");
                    if (what == "interests") what = "";
                    if (what == "today") what = "her day";
                    if (what == "past") what = "the past";
                    string said = what + (topic.Length > 0 ? (what.Length > 0 ? " about " : "") + topic : "");
                    return said.Length == 0 ? "scene" : "scene: " + said;
                }
            }
        }
        private static DateTime askedAt, until, lastPart = DateTime.MinValue, lastScene = DateTime.MinValue, lastRoll = DateTime.MinValue;
        private static int parts;

        // What she offers, how she asks, and the situation her grown asks are kept under.
        private static readonly string[,] Kinds =
        {
            { "a poem you wrote, read out slowly, then a few words on what it means to you", "Want to hear a poem I've been working on?", "When she offers to read them a poem she wrote" },
            { "a story you make up as you go, with a beginning, a middle and an end", "Can I tell you a story?", "When she offers to tell them a story" },
            { "what you thought about today, wandering from one thought to the next", "Want to hear what I was thinking about today?", "When she offers to tell them what she thought about today" },
            { "one of your interests, everything you love about it", "Can I tell you about something I've been into lately?", "When she offers to tell them about one of her interests" },
            { "a bit of history you find fascinating, told like a story", "Want to hear a bit of history I found?", "When she offers to tell them a bit of history" }
        };

        // Her asks grow the way her other lines do: the stock one first, then the grown ones join it. Set by her window.
        internal static Func<string, string, string, string[], string[]> Grown = delegate(string who, string mood, string set, string[] stock) { return stock; };
        internal static Func<string> MoodNow = delegate { return ""; };
        // Her own interests now, for what a scene is about.
        internal static Func<string[]> Interests = delegate { return new string[0]; };
        // On the other side, one of hers that her set pulled in, for a scene there to be built around; null for none.
        internal static Func<string> SenpaiSubject = delegate { return null; };
        internal static string SenpaiSet = "";

        // Her other side's, from its own file: how she asks, and what the scene is.
        internal static string[] SenpaiStarters = new string[0];
        internal static string SenpaiKind = "";

        // A personality's settings as Personality settings keeps them, and whether she's all in on her other side.
        internal static Func<string, string, string> Setting = delegate { return null; };
        internal static Func<bool> AllIn = delegate { return false; };
        internal static Random Dice = new Random();
        // Whether her voice takes cues (her cloud voice does): then a romantic scene, or the other side's own, can breathe.
        internal static Func<bool> Cued = delegate { return false; };
        internal const string Breath = " Your voice can breathe here: start a sentence with [panting], [gasping] or [sighing] where it's real, at most one a sentence.";

        internal static string BreathFor(string sceneKind)
        {
            bool close = SenpaiKind.Length > 0 && sceneKind == SenpaiKind;
            return close && Cued() ? Breath : "";
        }
        internal static Func<DateTime> Now = delegate { return SimTime.UtcNow; };

        internal const string Section = "Scenes";
        // Six minutes the longest any scene runs, for every personality, whatever a setting says.
        internal const double FromStock = 60, ToStock = 360, OftenLeast = 2, OftenMost = 500, MinutesStock = 6, MostMinutes = 6;
        // A natural progression: casual ones at most four a day; a burst of what she likes (five in five minutes) or one of her
        // topics named three times in ten asks for one sooner, never closer than half an hour to the last.
        internal const int CasualADay = 4, PushedActs = 5, PushedMinutes = 5, RambleNames = 3, RambleMinutes = 10, SoonerRest = 30;
        private static readonly string[] Romantic = { "a sweet, warm moment about the two of you, told gently", "Can I tell you something sweet about us?", "When she offers a sweet moment about the two of you" };
        private static readonly List<DateTime> pushes = new List<DateTime>();
        private static readonly Dictionary<string, List<DateTime>> named = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);
        private static DateTime casualDay = DateTime.MinValue, soonerAt = DateTime.MinValue;
        private static int casualToday;
        internal const string FromKey = "how often from (minutes)", ToKey = "how often to (minutes)", RuntimeKey = "runtime (minutes)";
        private const int PartSeconds = 50, AskedMinutes = 3;
        // The gap counts from her start, so she never asks the moment she opens.
        internal static bool Primed;
        private static double nextGap = -1;

        private static double Number(string personality, string key, double stock)
        {
            double value;
            string set = Setting(personality, key);
            return set != null && double.TryParse(set.TrimStart('+'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ? value : stock;
        }

        internal static bool On(string personality) { return !string.Equals(Setting(personality, "scenes on"), "no", StringComparison.OrdinalIgnoreCase); }

        internal static bool Busy { get { lock (gate) return stage != Stage.None; } }

        // A scene being told, where her tone may change as it goes. Paused (asking to carry on, or if they're sure) her
        // replies are short ones again, however long the pause.
        internal static bool Telling { get { lock (gate) return stage == Stage.Running; } }

#if CHECKS
        // For a check: the scene's stage by name (None, Asked, Running, Resume, Sure); the one it had comes back.
        internal static string StageForCheck(string to) { lock (gate) { string was = stage.ToString(); stage = (Stage)Enum.Parse(typeof(Stage), to); return was; } }
#endif

        // Left quiet, once every few minutes: a roll of how often, and on a hit the line she asks with; null otherwise.
        internal static string Starter(string personality)
        {
            lock (gate)
            {
                DateTime now = Now();
                if (stage == Stage.Asked && now - askedAt > TimeSpan.FromMinutes(AskedMinutes)) stage = Stage.None;
                if (stage != Stage.None || string.IsNullOrEmpty(personality) || !On(personality)) return null;
                if (!Primed) { Primed = true; lastScene = now; return null; }
                // The next one comes a random time between the personality's how often from and to after the last.
                if (nextGap < 0)
                {
                    double from = Math.Max(OftenLeast, Math.Min(OftenMost, Number(personality, FromKey, FromStock)));
                    double to = Math.Max(OftenLeast, Math.Min(OftenMost, Number(personality, ToKey, ToStock)));
                    nextGap = Math.Min(from, to) + Dice.NextDouble() * Math.Abs(to - from);
                }
                if (now - lastScene < TimeSpan.FromMinutes(nextGap)) return null;
                if (casualDay != now.Date) { casualDay = now.Date; casualToday = 0; }
                if (casualToday >= CasualADay) return null;
                nextGap = -1;
                // Wanting, a teasing scene is one of her offers, one time in two, so the side's own scenes still come.
                if (Teasing.Wanted() && Dice.Next(2) == 0)
                {
                    bool otherTease = Teasing.SenpaiStarters.Length > 0 && Teasing.SenpaiKind.Length > 0 && AllIn();
                    string teased = otherTease
                        ? Prepare(personality, now, Teasing.SenpaiKind, Grown(personality, MoodNow(), Teasing.Scene[2], Teasing.SenpaiStarters), true, null)
                        : Prepare(personality, now, Teasing.Scene[0], Grown(personality, MoodNow(), Teasing.Scene[2], new[] { Teasing.Scene[1] }), false, null);
                    if (teased != null) { casualToday++; return teased; }
                }
                bool other = SenpaiStarters.Length > 0 && SenpaiKind.Length > 0 && AllIn();
                string said = other ? Prepare(personality, now, SenpaiKind, SenpaiAsks(personality), true, null) : PrepareKind(personality, now, Dice.Next(Kinds.GetLength(0)));
                if (said != null) casualToday++;
                return said;
            }
        }

        private static string[] SenpaiAsks(string personality) { return Grown(personality, MoodNow(), SenpaiSet.Length > 0 ? SenpaiSet : "When she asks for a scene", SenpaiStarters); }

        private static string PrepareKind(string personality, DateTime now, int at)
        {
            string useKind = Kinds[at, 0];
            return Prepare(personality, now, useKind, Grown(personality, MoodNow(), Kinds[at, 2], new[] { Kinds[at, 1] }), false, null);
        }

        // Asked and held for every part, so it stays one piece: the kind, the line she asks with, what it's about and who tells it.
        private static string Prepare(string personality, DateTime now, string useKind, string[] asks, bool other, string about)
        {
            if (asks == null || asks.Length == 0) return null;
            kind = useKind;
            starter = Sayings.Freshest(asks, Dice) ?? asks[Dice.Next(asks.Length)];
            stage = Stage.Asked;
            askedAt = now;
            topic = "";
            if (about != null) { topic = about; subject = KindOf(kind) == "interests" ? about : "about " + about; }
            else if (other)
            {
                string around = null;
                try { around = SenpaiSubject(); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                topic = around ?? "";
                subject = around == null ? "" : "around " + around;
            }
            else if (KindOf(kind) == "teasing") subject = "";
            else subject = About(Array.IndexOf(new[] { "poem", "story", "today", "interests", "past" }, KindOf(kind)));
            string mood = MoodNow();
            voice = "as " + personality + (string.IsNullOrEmpty(mood) ? "" : ", in a " + mood.ToLowerInvariant() + " mood");
            lastSaid = "";
            // Each one runs a random time up to its runtime, never less than a minute; she may end it sooner herself.
            double most = Math.Max(1, Math.Min(MostMinutes, Number(personality, RuntimeKey, MinutesStock)));
            until = now.AddMinutes(1 + Dice.NextDouble() * (most - 1));
            return starter;
        }

        // A burst of what she likes: five in five minutes asks for a romantic one (on the other side, the side's own), sooner
        // than her casual ones; never during one, nor within half an hour of the last sooner one.
        internal static string Pushed(string personality, bool otherSide)
        {
            lock (gate)
            {
                DateTime now = Now();
                pushes.Add(now);
                pushes.RemoveAll(at => now - at > TimeSpan.FromMinutes(PushedMinutes));
                if (pushes.Count < PushedActs || stage != Stage.None || string.IsNullOrEmpty(personality) || !On(personality) || now - soonerAt < TimeSpan.FromMinutes(SoonerRest)) return null;
                pushes.Clear();
                bool other = otherSide && SenpaiStarters.Length > 0 && SenpaiKind.Length > 0;
                string said = other ? Prepare(personality, now, SenpaiKind, SenpaiAsks(personality), true, null) : Prepare(personality, now, Romantic[0], Grown(personality, MoodNow(), Romantic[2], new[] { Romantic[1] }), false, null);
                if (said != null) soonerAt = now;
                return said;
            }
        }

        // One of her topics named three times in ten minutes: she asks to ramble about it a little.
        internal static string Ramble(string personality, string topicNamed)
        {
            if (string.IsNullOrEmpty(topicNamed)) return null;
            lock (gate)
            {
                DateTime now = Now();
                List<DateTime> times;
                if (!named.TryGetValue(topicNamed, out times)) named[topicNamed] = times = new List<DateTime>();
                times.Add(now);
                times.RemoveAll(when => now - when > TimeSpan.FromMinutes(RambleMinutes));
                if (times.Count < RambleNames || stage != Stage.None || string.IsNullOrEmpty(personality) || !On(personality) || now - soonerAt < TimeSpan.FromMinutes(SoonerRest)) return null;
                times.Clear();
                int at = Array.IndexOf(new[] { "poem", "story", "today", "interests", "past" }, "interests");
                string said = Prepare(personality, now, Kinds[at, 0], Grown(personality, MoodNow(), Kinds[at, 2], new[] { Kinds[at, 1] }), false, topicNamed);
                if (said != null) soonerAt = now;
                return said;
            }
        }

        // Minutes as the page shows them: "45 m", "2 h", "1 h 30 m".
        internal static string Time(double minutes)
        {
            int m = (int)Math.Round(minutes), h = m / 60, rest = m % 60;
            return h == 0 ? m + " m" : rest == 0 ? h + " h" : h + " h " + rest + " m";
        }

        private static string KindOf(string text)
        {
            if (text.StartsWith("a poem", StringComparison.Ordinal)) return "poem";
            if (text.StartsWith("a story", StringComparison.Ordinal)) return "story";
            if (text.StartsWith("what you thought", StringComparison.Ordinal)) return "today";
            if (text.StartsWith("one of your interests", StringComparison.Ordinal)) return "interests";
            if (text.StartsWith("playful teasing", StringComparison.Ordinal)) return "teasing";
            return text.StartsWith("a bit of history", StringComparison.Ordinal) ? "past" : "";
        }

        // One of her interests made the subject: a poem about it, a story set in it, it as her interest, its history.
        private static string About(int which)
        {
            string[] hers = Interests() ?? new string[0];
            string one = hers.Length == 0 ? "" : hers[Dice.Next(hers.Length)];
            topic = which == 2 ? "" : one;
            switch (which)
            {
                case 0: return one.Length > 0 ? "about " + one : "about how you feel right now";
                case 1: return one.Length > 0 ? "set around " + one : "";
                case 3: return one.Length > 0 ? one : "";
                case 4: return one.Length > 0 ? "the history of " + one : "";
            }
            return "";
        }

        private static string Piece { get { return kind + (subject.Length > 0 ? " (" + subject + ")" : ""); } }

        // About how long this one runs, in whole minutes, as its prompts say it.
        private static int Minutes { get { return Math.Max(1, (int)Math.Round((until - askedAt).TotalMinutes)); } }

        private static readonly Regex Yes = new Regex(@"^\W*(y|yes|yeah|yep|yup|sure|ok|okay|please|go on|go ahead|do it|of course|absolutely|mhm|i'd love|i would love|i'd like|why not|carry on|continue|keep going)\b", RegexOptions.IgnoreCase);
        private static readonly Regex No = new Regex(@"^\W*(n|no|nah|nope|not now|maybe later|not really|i'm good|im good)\b", RegexOptions.IgnoreCase);
        // A warm answer mid-scene: it's wanted, so she carries straight on rather than asking whether to.
        private static readonly Regex Warm = new Regex(@"\b(aww+|so sweet|that'?s sweet|cute|beautiful|amazing|wow|love (it|that|this)|i like (it|that|this)|tell me more|more please|and then|what happens|go on|keep going|carry on|don'?t stop|haha+|lol)\b|<3|:\)", RegexOptions.IgnoreCase);
        private static bool WarmOnly(string said)
        {
            string line = said ?? "";
            return line.IndexOf('?') < 0 && line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 10
                && !Regex.IsMatch(line, @"\b(not|don'?t|doesn'?t|isn'?t|never|no)\b", RegexOptions.IgnoreCase);
        }

        private static readonly Regex Stop = new Regex(@"\b(stop|be quiet|shut up|that's enough|thats enough|enough|don'?t want to hear|not interested|boring|quiet please|leave it)\b", RegexOptions.IgnoreCase);

        // A line of theirs while a scene is about: where it goes, and what her turn note says. "" when no scene is about.
        internal static string Note(string said)
        {
            // Her own hidden asks for the next part pass through here too: they move nothing.
            if ((said ?? "").StartsWith("(", StringComparison.Ordinal) && (said ?? "").Contains("your scene")) return "";
            lock (gate)
            {
                said = said ?? "";
                DateTime now = Now();
                switch (stage)
                {
                    case Stage.Asked:
                        if (Yes.IsMatch(said) && KindOf(kind) == "poem") { Begin(now); partAsked = now; return "\nThey said yes. Read it now, " + voice + ": " + Piece + ". Two or three sentences, less than a page, in your own voice and true to who you are, then a few words on what it means to you. Leave their screen out of it, and don't end it with a question." + EndWhenDone; }
                        if (Yes.IsMatch(said)) { Begin(now); partAsked = now; return "\nThey said yes to your scene. Start it now, " + voice + ": " + Piece + ". Think of it as an RPG scene of yours told aloud over a few parts, around " + Minutes + " minutes in all (about " + Minutes * 150 + " words), in your own voice and true to who you are. Leave their screen out of it. Talk at length in your own voice, and don't end it with a question." + BreathFor(kind) + EndWhenDone; }
                        stage = Stage.None;
                        lastScene = now;
                        return No.IsMatch(said) ? "\nThey said no to your scene for now; take it lightly." : "";
                    case Stage.Running:
                        if (Stop.IsMatch(said)) { stage = Stage.Sure; return "\nThey sound like they want you to stop your scene. Ask if they're sure, kindly, in a few words."; }
                        if (Yes.IsMatch(said) || (Warm.IsMatch(said) && WarmOnly(said)))
                        {
                            lastPart = now;
                            return "\nThey're enjoying your scene (" + kind + "): answer them in a few words inside it, then carry straight on where you left off." + BreathFor(kind) + EndWhenDone;
                        }
                        stage = Stage.Resume;
                        return "\nYou were in the middle of your scene (" + kind + "). Answer what they said, then ask if they'd like you to carry on where you left off.";
                    case Stage.Resume:
                        if (Yes.IsMatch(said)) { stage = Stage.Running; lastPart = now; return "\nThey want you to carry on with your scene (" + kind + ") where you left off. Carry on now, at length." + BreathFor(kind) + EndWhenDone; }
                        if (No.IsMatch(said) || Stop.IsMatch(said)) { stage = Stage.Sure; return "\nThey may not want your scene to go on. Ask if they're sure, in a few words."; }
                        return "\nYou paused your scene (" + kind + ") for this. Answer them, then ask once more if they'd like you to carry on.";
                    case Stage.Sure:
                        if (Yes.IsMatch(said) || Stop.IsMatch(said)) { End(now); return "\nThey're sure: let your scene go gracefully, in a few words."; }
                        stage = Stage.Running;
                        lastPart = now;
                        return "\nThey don't want you to stop after all. Carry on with your scene (" + kind + ") where you left off.";
                }
                return "";
            }
        }

        private static void Begin(DateTime now)
        {
            stage = Stage.Running;
            parts = 0;
            lastPart = now;
            if (until < now.AddMinutes(1)) until = now.AddMinutes(MinutesStock);
        }

        private static void End(DateTime now)
        {
            stage = Stage.None;
            lastScene = now;
        }

        // While a scene runs and they're quiet, every minute or so: the hidden line that asks her for the next part, or her
        // close once its time is up; null when nothing is due.
        internal static string Next()
        {
            lock (gate)
            {
                if (stage != Stage.Running) return null;
                DateTime now = Now();
                if (now - lastPart < TimeSpan.FromSeconds(PartSeconds)) return null;
                lastPart = now;
                parts++;
                partAsked = now;
                // A poem is the one part.
                if (KindOf(kind) == "poem") { End(now); return null; }
                if (now >= until)
                {
                    End(now);
                    return "(Bring your scene, " + kind + ", to its close now, in a few warm lines.)";
                }
                return "(Your scene " + voice + ", " + Piece + ", part " + (parts + 1) + "." + (lastSaid.Length > 0 ? " So far you last said: \"" + lastSaid + "\"" : "") + " Carry on from there with the next part, a few sentences, the same piece, around " + Minutes + " minutes in all, nothing about their screen, no question to them." + EndWhenDone + "" + BreathFor(kind) + ")";
            }
        }

        // A part asked for and not yet answered: a refusal in its place ends the scene with a quiet close instead.
        private static DateTime partAsked = DateTime.MinValue;
        private static string refused;
        internal const string Closing = "Let's leave that one there for now.";
        private static readonly Regex Refusal = new Regex(@"\b(?:i can'?t (?:continue|do that|help with|write)|i cannot (?:continue|help|write|do)|i won'?t (?:continue|write)|i'm (?:sorry,? but|unable|not able)|as an ai|i am an ai|language model|not appropriate|against (?:my|the) (?:guidelines|policy|content polic))", RegexOptions.IgnoreCase);

        internal static string Spoken(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return reply;
            lock (gate)
            {
                if (reply == refused) return Closing;
                if (Now() - partAsked > TimeSpan.FromMinutes(2) || !Refusal.IsMatch(reply)) return reply;
                refused = reply;
                partAsked = DateTime.MinValue;
                if (stage != Stage.None) End(Now());
                return Closing;
            }
        }

        // The part she just showed, as shown, so the next one carries on from it: its last 400 characters from a sentence's
        // start, or a word's when no sentence starts in them.
        internal static void Shown(string shown)
        {
            if (string.IsNullOrEmpty(shown)) return;
            lock (gate)
            {
                if (stage != Stage.Running || Now() - partAsked > TimeSpan.FromMinutes(2) || Refusal.IsMatch(shown) || shown == Closing) return;
                lastSaid = Tail(shown, 400);
            }
        }

        internal static string Tail(string text, int most)
        {
            if (text.Length <= most) return text;
            string end = text.Substring(text.Length - most);
            Match sentence = Regex.Match(end, @"[.!?…]\s+(?=\S)");
            if (sentence.Success) return end.Substring(sentence.Index + sentence.Length);
            int space = end.IndexOf(' ');
            return space >= 0 ? end.Substring(space + 1) : end;
        }

#if CHECKS
        private static int StoryAt()
        {
            for (int i = 0; i < Kinds.GetLength(0); i++) if (KindOf(Kinds[i, 0]) == "story") return i;
            return 0;
        }
#endif

        // Its runtime is the most it runs, not how long: once the piece has come to its own end she closes it and marks it.
        internal const string DoneMark = "[done]";
        private const string EndWhenDone = " It doesn't have to fill the time: once it has come to its natural end, close it and put [done] at the very end.";
        private static readonly Regex Done = new Regex(@"\s*\[\s*done\s*\]\s*", RegexOptions.IgnoreCase);

        // Her reply with the mark taken out; a mark while a scene runs ends it.
        internal static string Finished(string reply)
        {
            if (string.IsNullOrEmpty(reply) || !Done.IsMatch(reply)) return reply;
            lock (gate) if (stage != Stage.None) End(Now());
            return Done.Replace(reply, " ").Trim();
        }

        // They spoke: the scene's next part waits a while longer.
        internal static void Heard() { lock (gate) lastPart = Now(); }

#if CHECKS
        // While she's wanting, her scene offer is a teasing one, titled as such, with no interest made its subject.
        internal static void CheckTease(List<string> checks)
        {
            Func<string, string, string> settingWas = Setting;
            Func<DateTime> nowWas = Now;
            Func<int> wantingWas = Teasing.Wanting;
            try
            {
                DateTime at = new DateTime(2026, 12, 4, 12, 0, 0);
                Now = delegate { return at; };
                Teasing.Wanting = delegate { return 85; };
                Setting = delegate(string who, string key) { return key == FromKey || key == ToKey ? "2" : key == "scenes on" ? "yes" : null; };
                lock (gate) { stage = Stage.None; lastScene = lastRoll = DateTime.MinValue; casualDay = DateTime.MinValue; nextGap = -1; }
                Primed = true;
                bool teased = false, other = false;
                for (int i = 0; i < 40 && !(teased && other); i++)
                {
                    lock (gate) { stage = Stage.None; lastScene = lastRoll = DateTime.MinValue; casualDay = DateTime.MinValue; nextGap = -1; }
                    string asked = Starter("Caregiver");
                    if (asked == Teasing.Scene[1] && Title == "scene: teasing") teased = true; else if (asked != null) other = true;
                }
                lock (gate) stage = Stage.None;
                if (!teased || !other) throw new Exception("Wanting, her scene offers weren't a teasing one and her others in turn: teased " + teased + ", others " + other);
            }
            finally { Setting = settingWas; Now = nowWas; Teasing.Wanting = wantingWas; lock (gate) { stage = Stage.None; lastScene = DateTime.MinValue; } }
            checks.Add("PASS wanting (70% or more), a teasing scene is one of her offers and her others still come");
        }

        // Asked on a roll, a yes starts it, a question pauses it and a yes carries on, a stop is asked once more and ends
        // it, its parts come no closer than a minute and it closes when its time is up; off asks nothing.
        internal static void Check(List<string> checks)
        {
            Func<string, string, string> settingWas = Setting;
            Func<DateTime> nowWas = Now;
            Random diceWas = Dice;
            Func<int> wantingWas = Teasing.Wanting;
            try
            {
                Teasing.Wanting = delegate { return 0; };
                DateTime at = new DateTime(2026, 11, 27, 12, 0, 0);
                Now = delegate { return at; };
                Dice = new Random(3);
                Dictionary<string, string> set = new Dictionary<string, string> { { FromKey, "2" }, { ToKey, "2" }, { RuntimeKey, "5" }, { "scenes on", "yes" } };
                Setting = delegate(string who, string key) { string v; return set.TryGetValue(key, out v) ? v : null; };
                lock (gate) { stage = Stage.None; lastScene = lastRoll = DateTime.MinValue; }
                Primed = true;
                string asked = Starter("Caregiver");
                bool starts = asked != null && asked.EndsWith("?", StringComparison.Ordinal) && Starter("Caregiver") == null;
                bool begun = Note("yes please").Contains("Start it now");
                at = at.AddSeconds(20);
                bool tooSoon = Next() == null;
                at = at.AddSeconds(40);
                bool part = Next() != null && Next() == null;
                bool paused = Note("wait, what was her name?").Contains("carry on where you left off");
                bool resumed = Note("yeah go on").Contains("Carry on now");
                bool sure = Note("ok stop").Contains("sure");
                bool ended = Note("yes").Contains("gracefully") && !Busy;
                lock (gate) { lastScene = lastRoll = DateTime.MinValue; }
                // A story, not left to the dice: a poem is one part and never runs to its time.
                string secondAsk;
                lock (gate) secondAsk = PrepareKind("Caregiver", at, StoryAt());
                string secondStart = Note("sure");
                // Past the longest a scene runs, whatever its random length came to.
                at = at.AddMinutes(MostMinutes + 1);
                string closing = Next();
                bool closes = closing != null && closing.Contains("close") && !Busy;
                set["scenes on"] = "no";
                lock (gate) { lastScene = lastRoll = DateTime.MinValue; }
                bool off = Starter("Caregiver") == null;
                // A scene part a brain wrapped as JSON is spoken as its words.
                // A refusal in place of a part ends the scene quietly; the same words said again stay closed; an ordinary
                // reply, or one long after any part, passes as it is.
                lock (gate) { stage = Stage.Running; partAsked = at; refused = null; }
                bool quiet = Spoken("I'm sorry, but I can't continue with that.") == Closing && !Busy && Spoken("I'm sorry, but I can't continue with that.") == Closing && Spoken("The moon rose over the hill.") == "The moon rose over the hill.";
                // Ended by her once the piece is done, well before its runtime; the mark never shows.
                lock (gate) { stage = Stage.Running; partAsked = DateTime.MinValue; }
                string closed = Finished("And that is where the story ends. [done]");
                bool early = closed == "And that is where the story ends." && !Busy && Finished("Just words.") == "Just words.";
                // About one of her interests, told as who she is, and each part carries on from the last one she said.
                Func<string[]> interestsWas = Interests;
                Interests = delegate { return new[] { "Vinyl records" }; };
                set["scenes on"] = "yes";
                lock (gate) { lastScene = lastRoll = DateTime.MinValue; stage = Stage.None; }
                Dice = new Random(5);
                string asks = null;
                for (int i = 0; i < 40 && (asks == null || KindOf(kind) != "interests"); i++) { lock (gate) { lastScene = lastRoll = DateTime.MinValue; stage = Stage.None; casualDay = DateTime.MinValue; } asks = Starter("Caregiver"); }
                string started = Note("yes");
                Shown(Spoken("I've been spinning old jazz records all week."));
                // Carried on from a sentence's start, never mid word: a long part keeps its last whole sentences.
                string tail = Tail("Once upon a time there was a long part. " + new string('x', 380) + ". It ends here.", 400);
                if (!tail.StartsWith("x", StringComparison.Ordinal) && !tail.StartsWith("It ends", StringComparison.Ordinal)) throw new Exception("A scene's carried words began mid sentence: " + tail.Substring(0, Math.Min(30, tail.Length)));
                // Her asks are picked as said longest ago: three from three are three different ones.
                string[] three = { "Scene check ask one?", "Scene check ask two?", "Scene check ask three?" };
                HashSet<string> picked = new HashSet<string>();
                for (int i = 0; i < 3; i++) picked.Add(Sayings.Freshest(three, Dice));
                if (picked.Count != 3) throw new Exception("A scene ask came round again while others were free: " + string.Join(" | ", new List<string>(picked).ToArray()));
                at = at.AddMinutes(1);
                string nextPart = Next() ?? "";
                string titled = Title;
                bool held = titled == "scene: Vinyl records" && started.Contains("Vinyl records") && started.Contains("as Caregiver") && nextPart.Contains("Vinyl records") && nextPart.Contains("part 2") && nextPart.Contains("spinning old jazz records") && nextPart.Contains("nothing about their screen");
                Interests = interestsWas;
                lock (gate) stage = Stage.None;
                // A natural progression: four casual ones a day; five liked acts in five minutes ask for a romantic one; one of
                // her topics named three times asks to ramble about it; a poem is one part.
                int casual = 0;
                lock (gate) { casualDay = DateTime.MinValue; soonerAt = DateTime.MinValue; pushes.Clear(); named.Clear(); }
                for (int i = 0; i < 8; i++)
                {
                    lock (gate) { lastScene = DateTime.MinValue; stage = Stage.None; nextGap = -1; }
                    if (Starter("Caregiver") != null) casual++;
                }
                lock (gate) stage = Stage.None;
                string pushedAsk = null;
                for (int i = 0; i < PushedActs && pushedAsk == null; i++) pushedAsk = Pushed("Caregiver", false);
                bool pushedRomantic = pushedAsk != null && kind == Romantic[0];
                lock (gate) stage = Stage.None;
                bool restsAfter = true;
                for (int i = 0; i < PushedActs; i++) if (Pushed("Caregiver", false) != null) restsAfter = false;
                lock (gate) { stage = Stage.None; soonerAt = DateTime.MinValue; }
                string rambleAsk = null;
                for (int i = 0; i < RambleNames && rambleAsk == null; i++) rambleAsk = Ramble("Caregiver", "Vinyl records");
                bool rambles = rambleAsk != null && topic == "Vinyl records" && KindOf(kind) == "interests";
                lock (gate) stage = Stage.None;
                int poemAt = 0;
                lock (gate) { soonerAt = DateTime.MinValue; PrepareKind("Caregiver", at, poemAt); }
                string poemStart = Note("yes");
                at = at.AddMinutes(1);
                bool poemOnePart = poemStart.Contains("Two or three sentences") && Next() == null && !Busy;
                bool progression = casual == CasualADay && pushedRomantic && restsAfter && rambles && poemOnePart;
                bool unwrapped = Glances.Unwrapped("```json\n{\"dialogue\": \"Once upon a time.\", \"more\": [\"The end.\"]}\n```") == "Once upon a time. The end." && Glances.Unwrapped("Just words.") == "Just words." && Glances.Unwrapped("{\"name\": \"timer\", \"arguments\": {\"minutes\": \"5\"}}").StartsWith("{", StringComparison.Ordinal)
                    && Brain.Clean("{\"dialogue\": \"Once upon a time.\"}") == "Once upon a time.";
                if (!starts || !begun || !tooSoon || !part || !paused || !resumed || !sure || !ended || !closes || !off || !unwrapped || !quiet || !early || !held || !progression)
                    throw new Exception("Her scenes went wrong: asked " + starts + " (" + asked + "), begun " + begun + ", parts spaced " + tooSoon + "/" + part + ", paused " + paused + ", resumed " + resumed + ", asked sure " + sure + ", ended " + ended + ", closes on time " + closes + (closes ? "" : " (asked \"" + secondAsk + "\", began \"" + secondStart + "\", closing \"" + closing + "\")") + ", off " + off + ", a JSON reply spoken as its words " + unwrapped + ", a refusal ends it quietly " + quiet + ", ended early by her mark " + early + ", about one of hers and carried on " + held + " (its label " + titled + "), a natural progression " + progression + " (casual " + casual + " a day, pushed romantic " + pushedRomantic + ", rests after " + restsAfter + ", rambles " + rambles + ", a poem one part " + poemOnePart + ")");
                lock (gate) { stage = Stage.Running; kind = "a story about the sea"; voice = "as Sassy"; lastPart = at; }
                string warm = Note("aww that's so sweet, tell me more");
                bool carried = warm.Contains("carry straight on") && Busy;
                string other = Note("what time is it there?");
                bool heldBack = other.Contains("ask if they'd like you to carry on");
                lock (gate) stage = Stage.None;
                if (!carried || !heldBack) throw new Exception("A warm answer mid-scene didn't carry straight on, or another answer didn't pause it: warm " + carried + ", other " + heldBack);
                checks.Add("PASS a warm answer mid-scene (aww, tell me more, keep going) carries her straight on; any other answer still pauses it and asks");
                Func<bool> cuedWas = Cued;
                try
                {
                    Cued = delegate { return true; };
                    string kindWas = SenpaiKind;
                    SenpaiKind = "the other side's scene";
                    bool breathes = BreathFor(SenpaiKind).Contains("[panting]") && BreathFor(Romantic[0]) == "" && BreathFor("a poem about the sea") == "";
                    Cued = delegate { return false; };
                    bool plain = BreathFor(SenpaiKind) == "";
                    SenpaiKind = kindWas;
                    if (!breathes || !plain) throw new Exception("Her breath in a scene: on a cue-taking voice in a romantic one " + breathes + ", none on another voice " + plain);
                }
                finally { Cued = cuedWas; }
                checks.Add("PASS the other side's own scene may breathe ([panting], [gasping], [sighing]) only on a voice that takes cues; a romantic scene, other scenes and voices don't");
                checks.Add("PASS her scenes: she asks first (\"" + asked + "\"), a yes starts it, its parts a minute apart, a question pauses it and a yes carries on, a stop is asked once more and ends it, it closes when its time is up, off asks nothing, a part a brain wrapped as JSON is spoken as its words, a refusal in place of a part ends it with a quiet close; its runtime is the most it runs, and she ends it sooner with a mark that never shows; a scene is about one of her interests, told as who she is, and each part carries on from what she last said, the chat box's label naming it (\"scene: Vinyl records\"); four casual ones a day at most, five liked acts in five minutes ask for a romantic one and then rest half an hour, one of her topics named three times asks to ramble about it, and a poem is one part; its asks come round only once the others have been said");
            }
            finally { Setting = settingWas; Now = nowWas; Dice = diceWas; Teasing.Wanting = wantingWas; lock (gate) { stage = Stage.None; lastScene = lastRoll = DateTime.MinValue; partAsked = DateTime.MinValue; refused = null; } }
        }
#endif
    }
}
