using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Fills her lines' tokens: from me.md %gender% %userPetName% %neonPetName% %he% %them% %their% %is% %name% %mate% %bits%
    // (and old %boy% %petname% %capriPetName%); %herName% is the worn model's name.
    internal static class Them
    {
        private static readonly object gate = new object();
        private static string path;
        private static long wasStamp = -1;
        private static long revision;
        private static string he = "they", them = "them", their = "their", boy = "", isAre = "are", bits = "lower mid b", name = "", awake = "", pets = "";

        // What they wrote for awakeHours in me.md, or empty. Hours prefers this over what it counted.
        internal static string Awake { get { Fresh(); lock (gate) return awake; } }

        // What they are called, from me.md. Used to take their name back out of anything written to a file.
        internal static string Called { get { Fresh(); lock (gate) return name; } }

        private static void ClearProfile()
        {
            name = awake = pets = boy = "";
            he = "they"; them = "them"; their = "their"; isAre = "are"; bits = "lower mid b";
        }

        internal static void Watch(string mePath)
        {
            lock (gate)
            {
                ClearProfile();
                path = mePath;
                wasStamp = -1;
                revision++;
            }
        }

        internal static void Saved(string where)
        {
            lock (gate)
            {
                if (where != path) return;
                wasStamp = -1;
                revision++;
            }
        }

        internal static string Watched { get { lock (gate) return path; } }

        // Replaces the tokens in a line she is about to say, and Capri in it with her personality's name. Another model's
        // line loses Capri's Night City slang before its tokens go in; own is false for someone else's words read out.
        internal static string Fill(string line, bool own = true)
        {
            if (string.IsNullOrEmpty(line)) return line;
            line = Brain.AsHer(line);
            if (own) line = Brain.Unslanged(line, Brain.Nickname);
            return line.IndexOf('%') < 0 ? line : Filled(line);
        }

        // Her own lines as they were last filled: the pet names picked, by the line before, so her transcript and chat history
        // read the same pet name her bubble and voice gave (AsSaid).
        private static readonly List<string[]> picked = new List<string[]>();
        private static string[] given;

        private static string PickedKey(string line) { return Regex.Replace(Regex.Replace(line ?? "", @"^\s*\[[^\]]{1,30}\]\s*", ""), @"\s+", " ").Trim().ToLowerInvariant(); }

        // A line of hers filled with the pet names it was given when she said it; one not said lately is filled afresh.
        internal static string AsSaid(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            // Made ready as Fill makes her own lines ready, so the key is the one Filled kept.
            string ready = Brain.Unslanged(Brain.AsHer(line), Brain.Nickname);
            if (ready.IndexOf('%') < 0) return ready;
            string key = PickedKey(ready);
            lock (gate)
            {
                given = null;
                for (int i = picked.Count - 1; i >= 0; i--) if (picked[i][0] == key) { given = picked[i]; break; }
                try { return Filled(ready); }
                finally { given = null; }
            }
        }

        private static string Filled(string line)
        {
            Fresh();
            lock (gate)
            {
                string key = PickedKey(line);
                string said = line;
                // Boy or girl only; anyone else is called one of their pet names, never "good they".
                string gender = boy.Length > 0 ? boy : Pet;
                said = Swap(said, "%herName%", Brain.HerName);
                said = Swap(said, "%gender%", gender);
                said = Swap(said, "%boy%", gender);
                said = Swap(said, "%neonPetName%", CapriPet);
                said = Swap(said, "%capriPetName%", CapriPet);
                said = Swap(said, "%he%", he);
                said = Swap(said, "%them%", them);
                said = Swap(said, "%their%", their);
                said = Swap(said, "%is%", isAre);
                said = Swap(said, "%bits%", Bits);
                said = Swap(said, "%mate%", Mate);
                if (!CallsByName()) said = Unnamed(said);
                string userPet = given != null ? given[1] : Pet;
                said = Swap(said, "%userPetName%", userPet);
                string pet = given != null ? given[2] : Pet;
                said = Swap(said, "%petname%", pet);
                said = Swap(said, "%name%", name);
                if (given == null) { picked.Add(new[] { key, userPet, pet }); if (picked.Count > 32) picked.RemoveAt(0); }
                return said;
            }
        }

        // Keeps the capital when the token started a sentence, so "%He% is" reads as "He is".
        private static string Swap(string line, string token, string with)
        {
            int at = line.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                string put = with;
                if (put.Length > 0 && ((at + 1 < line.Length && char.IsUpper(line[at + 1])) || Opens(line, at)))
                    put = char.ToUpperInvariant(put[0]) + put.Substring(1);
                line = line.Substring(0, at) + put + line.Substring(at + token.Length);
                at = line.IndexOf(token, at + put.Length, StringComparison.OrdinalIgnoreCase);
            }
            return line;
        }

        // The token begins the line or a sentence: only spaces back to the start or to a full stop, question or exclamation mark.
        private static bool Opens(string line, int at)
        {
            int back = at - 1;
            while (back >= 0 && line[back] == ' ') back--;
            return back < 0 || ((line[back] == '.' || line[back] == '!' || line[back] == '?') && back < at - 1);
        }

        // Ways to address them that work for anyone. Her own "choom" leads, the rest keep it varied without
        // guessing at anyone. Nothing gendered goes in here.
        private static readonly string[] Mates =
        {
            "choom", "mate", "trouble", "pal", "chief", "boss", "gremlin", "menace",
            "nova", "legend", "sunshine", "nerd", "disaster", "champ", "friend", "chum", "scout",
            "choomba", "samurai", "merc", "edgerunner", "netrunner", "solo", "preem one", "wildcard",
            "hotshot", "ace", "captain", "rockstar", "troublemaker", "goblin", "creature", "comrade",
            "partner", "buddy", "tiger", "genius", "weirdo", "menace to society", "chaos engine",
            "problem", "handful", "danger", "trooper", "operator", "ringleader", "firecracker"
        };

        // Her neutral pool without Capri's slang, for another model.
        private static readonly string[] PlainMates = Array.FindAll(Mates, one => one != "choom" && one != "choomba" && one != "preem one");

        private static string Neutral() { string[] from = Brain.Slangy ? Mates : PlainMates; return from[dice.Next(from.Length)]; }

        private static readonly Random dice = new Random();

        // What they asked to be called in me.md, which beats everything: it is the one list they wrote themselves.
        private static string[] Theirs()
        {
            Fresh();
            string said;
            lock (gate) said = pets;
            if (string.IsNullOrWhiteSpace(said)) return null;
            List<string> found = new List<string>();
            foreach (string one in said.Split(',', ';', '/'))
            {
                string name = (one ?? "").Trim();
                if (name.Length > 0 && name.Length < 40 && !IsYou(name)) found.Add(name);
            }
            return found.Count == 0 ? null : found.ToArray();
        }

        // ---------- A fond name on the end, and how it is said ----------
        // A fond tail lands warmer and slower. A voice that acts cues gets "(tender)" before it mid-line; every other
        // voice warms the whole line by half a cue, since a tail can't be voiced apart.
        private static readonly string[] Common =
        {
            "darling", "darlin", "love", "lover", "babe", "baby", "honey", "hun", "sweetheart", "sweetie",
            "sweets", "dear", "cutie", "princess", "prince", "angel", "kitten", "puppy", "pup", "boss",
            "chief", "captain", "choom", "mate", "doll", "treasure", "pumpkin", "bub", "bubba", "handsome",
            "gorgeous", "beautiful", "trouble", "stranger", "champ", "tiger", "sunshine"
        };

        // Praise, which is the other shape of it: the stress belongs on the second word.
        private static readonly Regex Praised = new Regex(
            @"(?:\bsuch\s+a\s+|\bwhat\s+a\s+|\bthere'?s\s+a\s+|\bthat'?s\s+(?:my\s+)?)?\bgood\s+(?:boy|girl|lad|lass|pup|puppy|kitten|one|human|choom|boi|job|work)\b[\s\p{P}]*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Where a fond ending starts in the text, or -1. "my darling" and "you darling" go in whole, since the
        // word in front of it is part of how it is said.
        private static int FondAt(string text)
        {
            string said = text ?? "";
            if (said.Trim().Length == 0) return -1;
            Match praise = Praised.Match(said);
            if (praise.Success) return praise.Index;
            // The last word, with its punctuation and any emote markers off it.
            Match last = Regex.Match(said, @"([\p{L}\p{Nd}'-]+)[\s\p{P}*]*$");
            if (!last.Success) return -1;
            string word = last.Groups[1].Value.Trim(new[] { '\'', '-' }).ToLowerInvariant();
            if (word.Length == 0) return -1;
            bool fond = false;
            foreach (string one in Common) if (word == one) { fond = true; break; }
            if (!fond)
            {
                string[] theirs = Fond;
                if (theirs != null)
                    foreach (string one in theirs)
                        if (word == (one ?? "").Trim().ToLowerInvariant()) { fond = true; break; }
            }
            if (!fond)
                foreach (string one in Mates) if (word == (one ?? "").Trim().ToLowerInvariant()) { fond = true; break; }
            if (!fond) return -1;
            int at = last.Groups[1].Index;
            // The small word in front belongs with it.
            Match lead = Regex.Match(said.Substring(0, at), @"\b(my|you|oh|hey|ah)\s+$", RegexOptions.IgnoreCase);
            return lead.Success ? lead.Index : at;
        }

        // The cue a fond ending wants, or null when the line does not end in one. Praise is proud, which is
        // louder and a touch slower; a pet name is tender, which is softer, slower and a shade higher.
        internal static string TailCue(string said)
        {
            try
            {
                string text = said ?? "";
                if (FondAt(text) < 0) return null;
                return Praised.IsMatch(text) ? "proud" : "tender";
            }
            catch (Exception) { return null; }
        }

        // The same for a voice that acts cues: the cue goes before the fond part, where it can act on it, or at the
        // front of a line that is only the fond name. Left alone when a cue is already there.
        internal static string Shaded(string text, string cue)
        {
            try
            {
                if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(cue)) return text;
                int at = FondAt(text);
                if (at < 0) return text;
                string before = text.Substring(0, at);
                // Already shaded, or her mood or her own cue is sitting there: those win, since one is about
                // this line and this is only about how it ends.
                if (Regex.IsMatch(before, @"[\(\[][^\)\]]*[\)\]][ 	]*$")) return text;
                if (at == 0 && Regex.IsMatch(text, @"^[ 	]*[\(\[]")) return text;
                return before + "(" + cue + ") " + text.Substring(at);
            }
            catch (Exception) { return text; }
        }

        // The fond names in play: theirs from me.md, else her personality's. Her brain needs these as a sentence,
        // because the raw "- petNames=" line in her notes told it nothing and her notes say not to recite them.
        internal static string[] Fond
        {
            get
            {
                try { return Theirs() ?? Personalities.PetNames(); }
                catch (Exception) { return null; }
            }
        }

        // Theirs if they set any, else her personality's own, else nothing. Her neutral pool still gets a turn either
        // way: a fond name every single time stops reading as fond and starts reading as a tic.
        private static string Mate
        {
            get
            {
                string[] fond = null;
                try { fond = Theirs() ?? Personalities.PetNames(); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                lock (gate)
                {
                    if (fond != null && fond.Length > 0 && dice.Next(3) > 0) return fond[dice.Next(fond.Length)];
                    return Neutral();
                }
            }
        }

        // "you" is never a name for them, whoever's list holds it: as one it read oddly ("Please, you. Give me an order.",
        // "Good you."). Theirs and her personality's lists leave it out where they are read.
        internal static bool IsYou(string pet) { return string.Equals((pet ?? "").Trim(), "you", StringComparison.OrdinalIgnoreCase); }

        // Always a fond one: theirs from me.md, else her personality's, and only her neutral pool when neither
        // has any, because a line built around a pet name still has to say something.
        private static string Pet
        {
            get
            {
                string[] fond = null;
                try { fond = Theirs() ?? Personalities.PetNames(); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                lock (gate)
                {
                    if (fond != null && fond.Length > 0) return fond[dice.Next(fond.Length)];
                    return Neutral();
                }
            }
        }

        // Step 3 of her roll chain: how often she calls them by a pet name follows her wanting level, one line in four at
        // 0 to every line at 10, nudged by Words of affirmation. A name that only addresses them drops; a built one stays.
        internal static bool? CallsForCheck;

        private static bool CallsByName()
        {
            if (CallsForCheck.HasValue) return CallsForCheck.Value;
            double odds = 0.25 + 0.075 * Mood.Willing;
            try
            {
                double words = LoveLanguages.Level(Personalities.Chosen, "Words of affirmation");
                if (words > 0) odds += 0.1; else if (words < 0) odds -= 0.15;
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            lock (gate) return dice.NextDouble() < Math.Max(0.1, Math.Min(1, odds));
        }

        // The name taken out where it only addresses them: ", sweetie." at a sentence's end, "Sweetie, " at its start.
        private static readonly Regex NamedLast = new Regex(@",\s*%(userPetName|petname)%(?=\s*[.!?]|\s*$)", RegexOptions.IgnoreCase);
        private static readonly Regex NamedFirst = new Regex(@"(^|(?<=[.!?]\s))%(userPetName|petname)%,\s*(\w)", RegexOptions.IgnoreCase);

        private static string Unnamed(string line)
        {
            line = NamedLast.Replace(line, "");
            return NamedFirst.Replace(line, delegate(Match found) { return found.Groups[1].Value + found.Groups[3].Value.ToUpperInvariant(); });
        }

        // What they call her, for lines where she repeats it: her pool, from which each personality keeps its own.
        internal static string[] CapriPets = { "girl", "kitten", "sweetheart", "princess" };
        private const string OwnPetsKey = "her pet names ";

        // Her own pet names as this personality, rolled once and kept: more of the pool the more she likes Words of
        // affirmation, one if she doesn't want it. Theirs, what she calls them, are never rolled.
        internal static string[] OwnPets(string personality)
        {
            if (string.IsNullOrEmpty(personality)) return CapriPets;
            string[] kept = Topics.Saved(OwnPetsKey + personality);
            if (kept != null && kept.Length > 0) return kept;
            double words = 0;
            try { words = LoveLanguages.Level(personality, "Words of affirmation"); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            int count = words >= 60 ? CapriPets.Length : words > 0 ? 3 : words < 0 ? 1 : 2;
            List<string> pool = new List<string>(CapriPets), picked = new List<string>();
            lock (gate)
                while (picked.Count < Math.Min(count, CapriPets.Length))
                {
                    int at = dice.Next(pool.Count);
                    picked.Add(pool[at]);
                    pool.RemoveAt(at);
                }
            kept = picked.ToArray();
            Topics.Save(OwnPetsKey + personality, kept);
            return kept;
        }
        internal static string[] SenpaiCapriPets = new string[0];

        internal static string[] CapriPetsNow
        {
            get
            {
                bool senpai = false;
                try { senpai = Brain.SenpaiLive; } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                string[] hers = OwnPets(Personalities.Chosen);
                if (!senpai || SenpaiCapriPets.Length == 0) return hers;
                List<string> all = new List<string>(hers);
                all.AddRange(SenpaiCapriPets);
                return all.ToArray();
            }
        }

        private static string CapriPet { get { string[] all = CapriPetsNow; lock (gate) return all[dice.Next(all.Length)]; } }

        // The words for a token in a phrase they might say to her, for matching what they said: her pet names for
        // %neonPetName% (or its old name %capriPetName%), boy and girl for %gender%. Null when the phrase holds neither.
        internal static string[] Heard(string phrase)
        {
            if (string.IsNullOrEmpty(phrase) || phrase.IndexOf('%') < 0) return null;
            List<string> made = new List<string> { phrase.ToLowerInvariant() };
            List<string> next = new List<string>();
            foreach (KeyValuePair<string, string[]> token in new[] {
                new KeyValuePair<string, string[]>("%neonpetname%", CapriPetsNow), new KeyValuePair<string, string[]>("%capripetname%", CapriPetsNow),
                new KeyValuePair<string, string[]>("%gender%", new[] { "boy", "girl" }),
                new KeyValuePair<string, string[]>("%boy%", new[] { "boy", "girl" }) })
            {
                next.Clear();
                foreach (string one in made)
                    if (one.IndexOf(token.Key, StringComparison.Ordinal) < 0) next.Add(one);
                    else foreach (string word in token.Value) next.Add(one.Replace(token.Key, word.ToLowerInvariant()));
                made = new List<string>(next);
            }
            return made.Count == 1 && made[0] == phrase.ToLowerInvariant() ? null : made.ToArray();
        }

#if CHECKS
        // %gender% is boy or girl by their pronouns and one of their pet names otherwise, never "one" or "they"; %boy% the
        // same; %userPetName% and %neonPetName% filled, and %capriPetName% as its old name; a phrase with %neonPetName%
        // matches "good girl".
        internal static void TokensCheck(List<string> checks, string folder)
        {
            string was = Watched;
            string me = Path.Combine(folder, "tokens-me-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".md");
            try
            {
                CallsForCheck = true;
                File.WriteAllText(me, "# Me\r\n\r\n## About you\r\n\r\n- Name: Sam\r\n- Pronouns: she/her\r\n");
                Watch(me);
                string she = Fill("Good %gender%."), old = Fill("Good %boy%.");
                File.WriteAllText(me, "# Me\r\n\r\n## About you\r\n\r\n- Name: Sam\r\n- Pronouns: they/them\r\n");
                File.SetLastWriteTimeUtc(me, DateTime.UtcNow.AddMinutes(1));
                Watch(me);
                string they = Fill("Good %gender%.");
                string hers = Fill("Who's my good %neonPetName%?"), oldName = Fill("Who's my good %capriPetName%?"), theirs = Fill("Hi, %userPetName%.");
                string[] heard = Heard("good %neonPetName%"), heardOld = Heard("good %capriPetName%");
                string[] own = OwnPets(Personalities.Chosen);
                bool right = she == "Good girl." && old == "Good girl." && they.IndexOf('%') < 0 && they != "Good one." && they != "Good they." && they.Length > 6
                    && Array.Exists(CapriPets, n => hers == "Who's my good " + n + "?") && Array.Exists(CapriPets, n => oldName == "Who's my good " + n + "?") && theirs.IndexOf('%') < 0 && theirs.Length > 5
                    && heard != null && Array.IndexOf(heard, "good " + own[0]) >= 0 && heardOld != null && Array.IndexOf(heardOld, "good " + own[0]) >= 0 && Heard("thank you") == null;
                if (!right) throw new Exception("Her tokens went wrong: she/her " + she + " and " + old + ", they/them " + they + ", her pet name " + hers + " (old name " + oldName + "), theirs " + theirs + ", heard " + (heard == null ? "none" : string.Join("|", heard)));
                checks.Add("PASS %gender% is girl for she/her (%boy% the same) and one of their pet names for they/them (\"" + they + "\"), never \"one\" or \"they\"; %userPetName% and %neonPetName% filled, %capriPetName% read as its old name; \"good %neonPetName%\" matches one of hers");
                // No pronouns in me.md: her prompt says they/them and never to guess; a Pronouns line takes its place.
                string notesWas = Brain.MemoryPath, notes = Path.Combine(folder, "pronouns-me-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".md");
                try
                {
                    File.WriteAllText(notes, "# What Capri remembers about you\r\n\r\n- They love Hollow Knight\r\n");
                    Brain.MemoryPath = notes;
                    bool unsaid = Brain.PronounsUnsaid() == Brain.TheyThem && Brain.Remembered().IndexOf(Brain.TheyThem, StringComparison.Ordinal) >= 0;
                    File.WriteAllText(notes, "# What Capri remembers about you\r\n\r\n- They love Hollow Knight\r\n- Pronouns: she/her\r\n");
                    bool said = Brain.PronounsUnsaid() == "" && Brain.Remembered().IndexOf(Brain.TheyThem, StringComparison.Ordinal) < 0;
                    if (!unsaid || !said) throw new Exception("The they/them line went wrong: with none " + unsaid + ", with she/her " + said);
                    checks.Add("PASS with no pronouns in me.md her prompt says they/them and never to guess, and a Pronouns line there takes its place");
                }
                finally { Brain.MemoryPath = notesWas; if (File.Exists(notes)) File.Delete(notes); }
                // Step 3: at the low end of her odds a name that only addresses them goes, one a line is built around stays;
                // her own names are rolled once, kept, and from her pool.
                CallsForCheck = false;
                string last = Fill("Hi, %userPetName%."), first = Fill("Hi. %userPetName%, come here!"), built = Fill("I missed my %userPetName% today.");
                string[] again = OwnPets(Personalities.Chosen);
                bool step3 = last == "Hi." && first == "Hi. Come here!" && built.IndexOf('%') < 0 && built.Length > "I missed my  today.".Length
                    && own.Length >= 1 && own.Length <= CapriPets.Length && string.Join("|", own) == string.Join("|", again) && Array.TrueForAll(own, n => Array.IndexOf(CapriPets, n) >= 0);
                if (!step3) throw new Exception("Her pet names went wrong: dropped " + last + " / " + first + ", kept " + built + ", hers " + string.Join(", ", own) + " then " + string.Join(", ", again));
                // "you" is never one of their names, whoever's list holds it: theirs in me.md, or a personality's own (Sassy's
                // is one of nine that have it). Not for %gender% with they/them, %petname%, %mate%, or what her brain is told.
                string chosenWas = Personalities.Chosen, attitudeWas = Personalities.Attitude;
                bool plainWas = Personalities.HeldPlain;
                try
                {
                    CallsForCheck = true;
                    Personalities.HeldPlain = false;
                    Personalities.Chosen = "Sassy";
                    Personalities.Attitude = "";
                    File.WriteAllText(me, "# Me\r\n\r\n## About you\r\n\r\n- Name: Sam\r\n- Pronouns: they/them\r\n- petNames: you, You\r\n");
                    File.SetLastWriteTimeUtc(me, DateTime.UtcNow.AddMinutes(2));
                    Watch(me);
                    string[] listed = Personalities.PetNames(), fond = Fond ?? new string[0];
                    List<string> wrongs = new List<string>();
                    if (Array.Exists(listed, IsYou) || Array.IndexOf(listed, "trouble") < 0 || Array.Exists(fond, IsYou) || Array.IndexOf(Mates, "you") >= 0)
                        wrongs.Add("lists: Sassy's " + string.Join(", ", listed) + "; fond " + string.Join(", ", fond));
                    for (int i = 0; i < 200 && wrongs.Count < 4; i++)
                    {
                        string good = Fill("Good %gender%."), come = Fill("Come here, %petname%."), mate = Fill("Hey, %mate%.");
                        if (good == "Good you." || come == "Come here, you." || mate == "Hey, you.") wrongs.Add(good + " / " + come + " / " + mate);
                    }
                    Match told = Regex.Match(Brain.Character, @"They like being called ([^.]*)\.");
                    if (!told.Success || Array.Exists(told.Groups[1].Value.Split(','), IsYou)) wrongs.Add("her brain was told: " + (told.Success ? told.Value : "no names"));
                    if (wrongs.Count > 0) throw new Exception("They were called you: " + string.Join(" | ", wrongs.ToArray()));
                    // Lines shaped like her logged ones that called them "you" from a token, filled again and again.
                    string[] logged = { "%userPetName%... I've been so good today. Tell me what's next.", "Please, %petname%. Pick a game. Any game.",
                        "Tell me what to do next, %petname%. I'm all ears.", "Every hello is a promise, %petname%, repeated.",
                        "Let your wish be my plan, %petname%, for I am here to help.", "Did you just? Not like this... please, %petname%, take the last cookie." };
                    int named = 0;
                    foreach (string line in logged)
                    {
                        Regex token = new Regex("^" + Regex.Escape(line).Replace("%userPetName%", "(?<pet>.*?)").Replace("%petname%", "(?<pet>.*?)") + "$", RegexOptions.IgnoreCase);
                        for (int i = 0; i < 200; i++)
                        {
                            string filled = Fill(line);
                            Match got = token.Match(filled);
                            if (got.Success && IsYou(got.Groups["pet"].Value)) throw new Exception("A logged line called them you again: " + filled);
                            if (got.Success) named++;
                        }
                    }
                    if (named < 600) throw new Exception("The logged lines were filled without a name too often to tell: " + named + " of 1200 named.");
                    checks.Add("PASS her pet names: how often she calls them one follows her wanting level, a name that only addresses them dropped cleanly (\"" + first + "\"); her own (" + string.Join(", ", own) + ") rolled once and kept; never \"you\" as their name, from their me.md list or Sassy's (\"" + string.Join(", ", listed) + "\" read), not for %gender% with they/them, %petname% or %mate% (200 fills each, " + logged.Length + " logged lines 200 times each), nor in \"" + told.Value + "\"");
                }
                finally
                {
                    Personalities.Chosen = chosenWas;
                    Personalities.Attitude = attitudeWas;
                    Personalities.HeldPlain = plainWas;
                }
            }
            finally
            {
                CallsForCheck = null;
                Watch(was);
                try { File.Delete(me); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            }
        }
#endif

        //   %petname%  always one of their pet names, for lines written around one
        // Censored keeps it to shins whatever the pronouns say.
        private static string Bits
        {
            get
            {
                bool senpai = false;
                try { senpai = Brain.SenpaiOn; } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
                if (!senpai) return "shins";
                return Extended.Get("bits." + bits) ?? "shins";
            }
        }

        // One keyed line from me.md, however they wrote it: with or without a bullet, dash or star, colon or equals,
        // spaced or camelCased. A ">" line is a note and never matches.
        internal static string Keyed(string notes, string key)
        {
            if (string.IsNullOrEmpty(notes)) return "";
            try
            {
                Match found = Regex.Match(notes, @"^[ \t]*(?:[-*•][ \t]*)?(?:" + key + @")[ \t]*[=:][ \t]*(.+)$",
                    RegexOptions.Multiline | RegexOptions.IgnoreCase);
                return found.Success ? found.Groups[1].Value.Trim() : "";
            }
            catch (Exception) { return ""; }
        }

        private static void Fresh()
        {
            string where;
            long reading;
            lock (gate) { where = path; reading = revision; }
            if (string.IsNullOrEmpty(where)) return;
            try
            {
                // Asked on every tick, so whether it changed comes from memory; it is read again only when it did.
                long stamp = Stamps.Of(where);
                bool first;
                lock (gate)
                {
                    if (reading != revision || stamp == wasStamp) return;
                    first = wasStamp == -1;
                }
                // A first save can arrive before the watcher has seen the new file.
                string notes = stamp != 0 || (first && File.Exists(where)) ? File.ReadAllText(where) : "";
                string said = Brain.PronounsIn(notes).ToLowerInvariant();
                string called = Keyed(notes, @"name|call\s+(?:them|me)|they\s+go\s+by|go\s+by");
                // Their own hours, written as awakeHours in me.md. Read here because this already watches that file
                // and re-reads it only when it changes.
                string up = Keyed(notes, @"awake\s*_?-?\s*hours?");
                // What they would like to be called, same file, same read.
                string fond = Keyed(notes, @"pet\s*_?-?\s*names?");

                lock (gate)
                {
                    // A read from before a profile switch or save must not replace the new values.
                    if (reading != revision) return;
                    revision++;
                    ClearProfile();
                    name = called;
                    awake = up;
                    pets = fond;
                    // "any pronouns" and anything unreadable both land on neutral on purpose.
                    if (Regex.IsMatch(said, @"\bhe\b|\bhim\b|\bhis\b"))
                        { he = "he"; them = "him"; their = "his"; boy = "boy"; isAre = "is"; bits = "lower mid a"; }
                    else if (Regex.IsMatch(said, @"\bshe\b|\bher\b|\bhers\b"))
                        { he = "she"; them = "her"; their = "her"; boy = "girl"; isAre = "is"; bits = "top mid"; }
                    wasStamp = stamp;
                }
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
        }
    }
}
