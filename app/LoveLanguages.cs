using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // Her love languages on the Topics page: two or three of the five, strongest first, kept per personality with her
    // topics. A personality and a mood lean her picks; one not listed here, the other side's own among them, picks freely.
    // Both sides have them.
    internal static class LoveLanguages
    {
        internal const string Title = "HER LOVE LANGUAGES", TitleYours = "YOUR LOVE LANGUAGES";

        // The five, each with what it means to her.
        internal static readonly string[,] Five =
        {
            { "Words of affirmation", "kind words, praise, being told" },
            { "Quality time", "time together, full attention" },
            { "Receiving gifts", "small gifts, being thought of" },
            { "Acts of service", "doing things for each other" },
            { "Physical touch", "hugs, closeness, holding hands" }
        };

        // Kept beside her topics under these keys: her picks in order, and the ones added by hand.
        internal const string Key = "love:", ByHand = "lovehand:", NotKey = "lovenot:";

        // The rest of the five, rolled once and then fixed: mild, -25% to +25%, now and then one hated (-70% or lower).
        // They never grow or fade; set by hand they go to any zone.
        internal static string[] NotWanted(string personality)
        {
            if (string.IsNullOrEmpty(personality)) return new string[0];
            Hers(personality);
            return Topics.Saved(NotKey + personality) ?? new string[0];
        }

        private static void RollNot(string personality, string[] hers)
        {
            List<string> not = new List<string>();
            bool hated = Dice.Next(10) == 0;
            for (int i = 0; i < Five.GetLength(0); i++)
            {
                string one = Five[i, 0];
                if (Array.IndexOf(hers, one) >= 0) continue;
                not.Add(one);
                Fields.Set(Fields.Love, personality, one, Fields.NotInto(Dice, hated));
                hated = false;
            }
            Topics.Save(NotKey + personality, not.ToArray());
        }

        // Into the ones she doesn't want, at the % given made negative, and out of hers.
        internal static void NotWant(string personality, string name, double level)
        {
            string one = Match(name);
            if (one == null || string.IsNullOrEmpty(personality)) return;
            Remove(personality, one);
            List<string> not = new List<string>(NotWanted(personality));
            if (!not.Contains(one)) { not.Add(one); Topics.Save(NotKey + personality, not.ToArray()); }
            Fields.Set(Fields.Love, personality, one, -Math.Max(1, Math.Abs(level)));
        }

        internal static void Want(string personality, string name)
        {
            List<string> not = new List<string>(NotWanted(personality));
            if (not.RemoveAll(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) > 0) Topics.Save(NotKey + personality, not.ToArray());
        }

        // Where one of hers starts, by its place in her list: the first furthest in.
        internal static double Start(int place) { return Math.Max(30, 80 - 20 * place); }

        // Her % for a language as this personality, or 0 when it's neither hers nor one she doesn't want. Read for the first
        // time, whether an act or her page reads it first, one of hers starts at its place's % and one she doesn't want is
        // rolled mild.
        internal static double Level(string personality, string name)
        {
            if (string.IsNullOrEmpty(personality) || string.IsNullOrEmpty(name)) return 0;
            int place = Array.IndexOf(Hers(personality), name);
            if (place < 0 && Array.IndexOf(NotWanted(personality), name) < 0) return 0;
            if (place < 0 && !Fields.Has(Fields.Love, personality, name)) Fields.Set(Fields.Love, personality, name, Fields.NotInto(Dice, false));
            return Fields.Level(Fields.Love, personality, name, place < 0 ? 0 : Start(place));
        }

        // Before this, an act read one first at nought, and she never grows them, so they stayed at 0%. Once, those kept at
        // nought go back: one of hers to its place's %, one she added by hand to 60% or more, one she doesn't want rolled
        // mild again.
        internal const string Mended = "lovemended:";

        internal static void Mend()
        {
            if (Topics.Saved(Mended) != null) return;
            foreach (KeyValuePair<string, string> one in Fields.AtNought(Fields.Love))
            {
                if (one.Key == Fields.Yours) continue;
                string[] hers = Topics.Saved(Key + one.Key) ?? new string[0], hand = Topics.Saved(ByHand + one.Key) ?? new string[0], not = Topics.Saved(NotKey + one.Key) ?? new string[0];
                int place = Array.FindIndex(hers, t => string.Equals(t, one.Value, StringComparison.OrdinalIgnoreCase));
                bool added = Array.Exists(hand, t => string.Equals(t, one.Value, StringComparison.OrdinalIgnoreCase));
                if (place >= 0 && added) Fields.In(Fields.Love, one.Key, hers[place], Math.Max(60, Start(place)));
                else if (place >= 0) Fields.Set(Fields.Love, one.Key, hers[place], Start(place));
                else if (Array.Exists(not, t => string.Equals(t, one.Value, StringComparison.OrdinalIgnoreCase))) Fields.Set(Fields.Love, one.Key, one.Value, Fields.NotInto(Dice, false));
            }
            Topics.Save(Mended, new[] { "1" });
        }

        // How much each leans to each, by the order of Five; a mood's lean adds to her personality's.
        private static readonly Dictionary<string, int[]> leans = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Caregiver", new[] { 1, 2, 0, 3, 1 } },
            { "Welcome Home", new[] { 1, 2, 0, 3, 1 } },
            { "Devoted", new[] { 2, 3, 0, 1, 2 } },
            { "Emo", new[] { 2, 3, 0, 0, 1 } },
            { "Bratty", new[] { 2, 1, 3, 0, 1 } },
            { "Sassy", new[] { 2, 2, 1, 0, 0 } },
            { "Feral", new[] { 0, 2, 0, 0, 3 } },
            { "Genki", new[] { 1, 3, 1, 0, 2 } },
            { "Kuudere", new[] { 0, 1, 0, 3, 0 } },
            { "Dandere", new[] { 2, 2, 2, 0, 0 } },
            { "Bookworm", new[] { 2, 2, 2, 0, 0 } },
            { "Mentor", new[] { 2, 2, 0, 2, 0 } },
            { "Free spirit", new[] { 0, 3, 0, 0, 1 } },
            { "Needy", new[] { 1, 2, 0, 0, 2 } },
            { "Playful", new[] { 0, 2, 1, 0, 1 } },
            { "Affectionate", new[] { 2, 1, 0, 0, 2 } },
            { "Mischievous", new[] { 0, 1, 1, 0, 0 } },
            { "Melancholy", new[] { 2, 1, 0, 0, 0 } }
        };

        // For the checks: a pick instead of a die.
        internal static Random Dice = new Random();

        internal static string Gloss(string name)
        {
            for (int i = 0; i < Five.GetLength(0); i++) if (string.Equals(Five[i, 0], name, StringComparison.OrdinalIgnoreCase)) return Five[i, 1];
            return null;
        }

        // A typed word to one of the five: its name or any word of it ("touch", "gifts"); null when none.
        internal static string Match(string typed)
        {
            string words = (typed ?? "").Trim();
            if (words.Length == 0) return null;
            for (int i = 0; i < Five.GetLength(0); i++) if (string.Equals(Five[i, 0], words, StringComparison.OrdinalIgnoreCase)) return Five[i, 0];
            for (int i = 0; i < Five.GetLength(0); i++)
                foreach (string part in Five[i, 0].Split(' '))
                    if (part.Length > 2 && (part.StartsWith(words, StringComparison.OrdinalIgnoreCase) || words.StartsWith(part, StringComparison.OrdinalIgnoreCase))) return Five[i, 0];
            if (words.StartsWith("serv", StringComparison.OrdinalIgnoreCase) || words.StartsWith("help", StringComparison.OrdinalIgnoreCase)) return "Acts of service";
            return null;
        }

        // Hers as this personality: kept once picked, so they stay hers.
        internal static string[] Hers(string personality)
        {
            if (string.IsNullOrEmpty(personality)) return new string[0];
            string[] kept = Topics.Saved(Key + personality);
            if (kept == null || kept.Length == 0)
            {
                kept = Roll(personality, null, new List<string>());
                Topics.Save(Key + personality, kept);
            }
            // The ones she doesn't want, rolled once, an install from before them included.
            if (Topics.Saved(NotKey + personality) == null) RollNot(personality, kept);
            return kept;
        }

        // Picked again for a personality and mood: the ones added by hand stay first, the rest fresh.
        internal static string[] Reroll(string personality, string mood)
        {
            if (string.IsNullOrEmpty(personality)) return new string[0];
            string[] picked = Roll(personality, mood, new List<string>(Topics.Saved(ByHand + personality) ?? new string[0]));
            Topics.Save(Key + personality, picked);
            RollNot(personality, picked);
            return picked;
        }

        internal static void Add(string personality, string name)
        {
            string one = Match(name);
            if (one == null || string.IsNullOrEmpty(personality)) return;
            List<string> mine = new List<string>(Hers(personality));
            Want(personality, one);
            // Added by hand she likes it: at least 60%, wherever it was rolled.
            Fields.In(Fields.Love, personality, one, 60);
            if (!mine.Contains(one)) { mine.Add(one); Topics.Save(Key + personality, mine.ToArray()); }
            List<string> hand = new List<string>(Topics.Saved(ByHand + personality) ?? new string[0]);
            if (!hand.Contains(one)) { hand.Add(one); Topics.Save(ByHand + personality, hand.ToArray()); }
        }

        internal static void Remove(string personality, string name)
        {
            if (string.IsNullOrEmpty(personality)) return;
            List<string> mine = new List<string>(Hers(personality));
            mine.RemoveAll(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase));
            Topics.Save(Key + personality, mine.ToArray());
            List<string> hand = new List<string>(Topics.Saved(ByHand + personality) ?? new string[0]);
            if (hand.RemoveAll(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) > 0) Topics.Save(ByHand + personality, hand.ToArray());
        }

        // Two or three by weight, none twice: one each, and three more for each step of lean.
        private static string[] Roll(string personality, string mood, List<string> kept)
        {
            int[] weight = { 1, 1, 1, 1, 1 };
            foreach (string named in new[] { personality, mood })
            {
                int[] lean;
                if (named != null && leans.TryGetValue(named, out lean)) for (int i = 0; i < 5; i++) weight[i] += 3 * lean[i];
            }
            List<string> picked = new List<string>(kept);
            int many = Math.Max(picked.Count, 2 + Dice.Next(2));
            while (picked.Count < many)
            {
                int total = 0;
                for (int i = 0; i < 5; i++) if (!picked.Contains(Five[i, 0])) total += weight[i];
                if (total == 0) break;
                int roll = Dice.Next(total), at = 0;
                for (; at < 5; at++)
                {
                    if (picked.Contains(Five[at, 0])) continue;
                    roll -= weight[at];
                    if (roll < 0) break;
                }
                picked.Add(Five[Math.Min(at, 4), 0]);
            }
            return picked.ToArray();
        }

        // Her turn note: how she most shows and feels love, strongest first.
        internal static string Note(string personality)
        {
            string[] hers = Hers(personality);
            if (hers.Length == 0) return "";
            List<string> said = new List<string>();
            foreach (string one in hers) said.Add(one.ToLowerInvariant() + " (" + Gloss(one) + ")");
            string note = "\nYour love languages, strongest first: " + string.Join(", ", said.ToArray()) + ". Show care that way when it fits, and feel it most when they do.";
            List<string> dislike = new List<string>(), hate = new List<string>();
            foreach (string one in NotWanted(personality))
            {
                int zone = Fields.Zone(Fields.Level(Fields.Love, personality, one, 0));
                if (zone < 0) (zone == -2 ? hate : dislike).Add(one.ToLowerInvariant() + " (" + Gloss(one) + ")");
            }
            if (dislike.Count > 0) note += " You don't like " + string.Join(", ", dislike.ToArray()) + ".";
            if (hate.Count > 0) note += " You hate " + string.Join(", ", hate.ToArray()) + ": say so if they try it.";
            return note;
        }

#if CHECKS
        // Kept once picked, two or three, none twice; a lean pulls; a reroll keeps the ones added by hand; a typed word
        // finds its one; the note names them.
        internal static void Check(List<string> checks)
        {
            Func<string, string[]> savedWas = Topics.Saved;
            Action<string, string[]> saveWas = Topics.Save;
            Random diceWas = Dice;
            try
            {
                Dictionary<string, string[]> kept = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                Topics.Saved = delegate(string who) { string[] had; return kept.TryGetValue(who, out had) ? had : null; };
                Topics.Save = delegate(string who, string[] picked) { kept[who] = picked; };
                Dice = new Random(11);
                string[] first = Hers("Caregiver"), again = Hers("Caregiver");
                bool stays = first.Length >= 2 && first.Length <= 3 && string.Join("|", first) == string.Join("|", again) && new HashSet<string>(first).Count == first.Length;
                int service = 0, tries = 200;
                for (int i = 0; i < tries; i++) if (Array.IndexOf(Reroll("Caregiver", null), "Acts of service") >= 0) service++;
                Add("Caregiver", "touch");
                Remove("Caregiver", "Acts of service");
                Add("Caregiver", "Acts of service");
                string[] rolled = Reroll("Caregiver", "Melancholy");
                bool hand = Array.IndexOf(rolled, "Physical touch") >= 0 && Array.IndexOf(rolled, "Acts of service") >= 0;
                Remove("Caregiver", "Physical touch");
                bool gone = Array.IndexOf(kept[ByHand + "Caregiver"], "Physical touch") < 0 && Array.IndexOf(kept[Key + "Caregiver"], "Physical touch") < 0;
                bool unknown = Hers("Somebody new").Length >= 2 && Match("gifts") == "Receiving gifts" && Match("time") == "Quality time" && Match("pizza") == null;
                string note = Note("Caregiver");
                bool noted = note.IndexOf("love languages", StringComparison.Ordinal) > 0 && note.IndexOf(Gloss(Hers("Caregiver")[0]), StringComparison.Ordinal) > 0;
                if (!stays || service * 10 < tries * 6 || !hand || !gone || !unknown || !noted)
                    throw new Exception("Her love languages went wrong: " + string.Join(", ", first) + ", kept " + stays + ", acts of service in " + service + " of " + tries + ", hand-added kept " + hand + ", unlisted and typed " + unknown + ", note " + noted);
                checks.Add("PASS her love languages: " + first.Length + " kept as picked (" + string.Join(", ", first) + "), a caregiver's lean to acts of service in " + service + " of " + tries + " rerolls, hand-added kept through a reroll and gone once removed, typed words found, her turn note names them");
                // The ones she doesn't want: never among hers, rolled in the mild zone or rarely hated, fixed once rolled; set
                // under nought by hand one moves over, and back over nought it's hers again; the tiers cut 1, 2 and 3.
                int mildOnes = 0, hatedOnes = 0, rolls = 0, over = 0, under = 0;
                bool apart = true;
                for (int i = 0; i < 300; i++)
                {
                    string who = "Stand-in " + i;
                    string[] likes = Hers(who), nots = NotWanted(who);
                    foreach (string one in nots)
                    {
                        rolls++;
                        if (Array.IndexOf(likes, one) >= 0) apart = false;
                        double at = Fields.Level(Fields.Love, who, one, 0);
                        if (Fields.Zone(at) == 0) { mildOnes++; if (at > 0) over++; if (at < 0) under++; }
                        else if (Fields.Zone(at) == -2) hatedOnes++;
                        else apart = false;
                    }
                }
                string[] notsFirst = NotWanted("Caregiver"), notsAgain = NotWanted("Caregiver");
                bool fixedOnce = string.Join("|", notsFirst) == string.Join("|", notsAgain);
                NotWant("Caregiver", "Words of affirmation", -40);
                bool movedOver = Array.IndexOf(NotWanted("Caregiver"), "Words of affirmation") >= 0 && Array.IndexOf(Hers("Caregiver"), "Words of affirmation") < 0 && Level("Caregiver", "Words of affirmation") == -40;
                Add("Caregiver", "Words of affirmation");
                bool back = Array.IndexOf(NotWanted("Caregiver"), "Words of affirmation") < 0 && Array.IndexOf(Hers("Caregiver"), "Words of affirmation") >= 0;
                bool tiers = Fields.Zone(-100) == -2 && Fields.Zone(-70) == -2 && Fields.Zone(-69) == -1 && Fields.Zone(-26) == -1 && Fields.Zone(-25) == 0 && Fields.Zone(25) == 0 && Fields.Zone(26) == 1 && Fields.Zone(69) == 1 && Fields.Zone(70) == 2 && Fields.Zone(100) == 2;
                if (!apart || rolls == 0 || hatedOnes == 0 || hatedOnes * 5 > rolls || over * 3 < mildOnes || under * 3 < mildOnes || !fixedOnce || !movedOver || !back || !tiers)
                    throw new Exception("The love languages she doesn't want went wrong: apart and in their zones " + apart + ", " + mildOnes + " mild (" + over + " over nought, " + under + " under) and " + hatedOnes + " hated of " + rolls + ", fixed " + fixedOnce + ", set under nought moved over " + movedOver + ", back over nought hers again " + back + ", zones " + tiers);
                // One of hers acted on before her page ever showed it starts at its place, and one left at nought is mended.
                string[] fresh = Hers("Stand-in fresh");
                double second = fresh.Length > 1 ? Level("Stand-in fresh", fresh[1]) : -1;
                string[] stuck = Hers("Stand-in stuck"), stuckNot = NotWanted("Stand-in stuck");
                string byHand = stuck[stuck.Length - 1];
                Topics.Save(ByHand + "Stand-in stuck", new[] { byHand });
                foreach (string one in new[] { stuck[0], byHand, stuckNot[0] }) Fields.Set(Fields.Love, "Stand-in stuck", one, 0);
                Mend();
                double mended = Level("Stand-in stuck", stuck[0]), handMended = Level("Stand-in stuck", byHand), notMended = Level("Stand-in stuck", stuckNot[0]);
                Fields.Set(Fields.Love, "Stand-in stuck", stuck[0], 0);
                Mend();
                double once = Level("Stand-in stuck", stuck[0]);
                if (second != 60 || mended != 80 || handMended < 60 || Fields.Zone(notMended) != 0 || once != 0)
                    throw new Exception("Her love languages' starts went wrong: the second read first by an act " + second + " (60 wanted), one at nought mended to " + mended + " (80 wanted), one added by hand " + handMended + " (60 or more wanted), one she doesn't want " + notMended + " (mild wanted), mended again " + once + " (left, 0 wanted)");
                checks.Add("PASS her love languages start where her page puts them: the second of hers read first by an act is 60%; left at nought by the old way, once at start, the first of hers mended to 80%, one added by hand to " + handMended + "%, one she doesn't want rolled mild (" + notMended + "%), and not again");
                checks.Add("PASS the love languages she doesn't want: " + rolls + " rolled over 300 personalities, " + mildOnes + " in the mild zone (-25% to +25%: " + over + " over nought, " + under + " under) and " + hatedOnes + " hated (-70% or lower), never one of hers, fixed once rolled; set to -40% by hand one moves over, added back it's hers; an act in one lands 1, 2 or 3 lower by its zone");
            }
            finally { Topics.Saved = savedWas; Topics.Save = saveWas; Dice = diceWas; }
        }
#endif
    }
}
