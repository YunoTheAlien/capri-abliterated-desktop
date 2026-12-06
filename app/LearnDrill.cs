using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    // The learner's cards as rounds of three: each with its romaji, then matched to it without; a test of every card
    // passes a set (hiragana, katakana), then words, matched to their romaji.
    internal sealed class LearnDrill
    {
        internal const string Hiragana = "hiragana", Katakana = "katakana", Words = "words";
        internal const int RoundSize = 3, RightXp = 2, TestXp = 20;

        // The kana with their romaji, in the gojuon's order.
        internal static readonly string[] Romaji = { "a", "i", "u", "e", "o", "ka", "ki", "ku", "ke", "ko", "sa", "shi", "su", "se", "so", "ta", "chi", "tsu", "te", "to", "na", "ni", "nu", "ne", "no", "ha", "hi", "fu", "he", "ho", "ma", "mi", "mu", "me", "mo", "ya", "yu", "yo", "ra", "ri", "ru", "re", "ro", "wa", "wo", "n" };
        internal const string HiraganaRow = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん";
        internal const string KatakanaRow = "アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヲン";

        // One card of a round: what it shows, the English under a word, and the romaji it is matched to.
        internal sealed class Item
        {
            internal string Front, English, Answer;
            internal bool Seen, Known;
            internal Action<bool> Marked;
        }

        internal string Set { get; private set; }
        // "learn" (the three with their romaji), "match" (without, the romaji below), "result".
        internal string Phase { get; private set; }
        internal bool Testing { get; private set; }
        internal List<Item> Round = new List<Item>();
        internal List<string> Choices = new List<string>();
        // The romaji matched to each card of the round, by its place; null until matched.
        internal string[] Matched = new string[RoundSize];
        internal int Picked = -1;
        // How the last test went: null before one, else how many it missed.
        internal int? TestMissed;
        private readonly List<Item> testLeft = new List<Item>();
        private int testMisses;
        private readonly Random chance;
        private readonly Func<string, List<Item>> itemsOf;

        internal LearnDrill(string set, Func<string, List<Item>> items, Random random)
        {
            Set = set;
            itemsOf = items;
            chance = random ?? new Random();
            NextRound();
        }

        internal List<Item> Items { get { return itemsOf(Set); } }
        internal int Seen { get { return Items.FindAll(one => one.Seen).Count; } }
        internal int Known { get { return Items.FindAll(one => one.Known).Count; } }
        internal int Missed { get { int missed = 0; for (int i = 0; i < Round.Count; i++) if (Matched[i] != null && Matched[i] != Round[i].Answer) missed++; return missed; } }
        // Once every card has been through a round.
        internal bool TestReady { get { List<Item> all = Items; return all.Count > 0 && all.TrueForAll(one => one.Seen); } }

        // Three cards: unseen ones first, now and then one already known among them; in a test, the next three of all.
        internal void NextRound()
        {
            Round.Clear();
            Matched = new string[RoundSize];
            Picked = -1;
            List<Item> all = Items;
            if (Testing)
            {
                while (Round.Count < RoundSize && testLeft.Count > 0) { Round.Add(testLeft[0]); testLeft.RemoveAt(0); }
                Phase = "match";
                Picked = Round.Count > 0 ? 0 : -1;
            }
            else
            {
                List<Item> fresh = all.FindAll(one => !one.Seen), shaky = all.FindAll(one => one.Seen && !one.Known), known = all.FindAll(one => one.Known);
                Shuffle(fresh); Shuffle(shaky); Shuffle(known);
                List<Item> pool = new List<Item>(fresh);
                pool.AddRange(shaky);
                bool oldOne = known.Count > 0 && chance.Next(3) == 0;
                int newOnes = RoundSize - (oldOne ? 1 : 0);
                foreach (Item one in pool) { if (Round.Count >= newOnes) break; Round.Add(one); }
                foreach (Item one in known) { if (Round.Count >= RoundSize) break; Round.Add(one); }
                Shuffle(Round);
                Phase = "learn";
            }
            Choices = Round.ConvertAll(one => one.Answer);
            Shuffle(Choices);
        }

        // Next: from the cards with their romaji to the match; from a result to three more.
        internal void Next()
        {
            if (Phase == "learn") { Phase = "match"; Picked = 0; return; }
            if (Phase == "result" && Testing && testLeft.Count == 0) { EndTest(); return; }
            if (Phase == "result") NextRound();
        }

        // A card picked, then a romaji for it; once all three are matched, the round's result.
        internal void PickCard(int at) { if (Phase == "match" && at >= 0 && at < Round.Count) Picked = at; }

        internal void PickRomaji(string romaji)
        {
            if (Phase != "match" || Picked < 0) return;
            for (int i = 0; i < Matched.Length; i++) if (Matched[i] == romaji) Matched[i] = null;
            Matched[Picked] = romaji;
            int next = -1;
            for (int i = 0; i < Round.Count; i++) if (Matched[i] == null) { next = i; break; }
            Picked = next;
            if (next >= 0) return;
            Phase = "result";
            for (int i = 0; i < Round.Count; i++)
            {
                bool right = Matched[i] == Round[i].Answer;
                if (Testing && !right) testMisses++;
                Round[i].Marked(right);
            }
        }

        // Every card of the set in rounds of three, matched straight away; all right passes it.
        internal void StartTest()
        {
            if (!TestReady || Testing || Phase == "match") return;
            Testing = true;
            testMisses = 0;
            testLeft.Clear();
            testLeft.AddRange(Items);
            Shuffle(testLeft);
            NextRound();
        }

        // Passed, the set is done; missed any, every card of it goes back through.
        internal Func<string, bool, string> Ended = delegate { return null; };

        private void EndTest()
        {
            Testing = false;
            TestMissed = testMisses;
            string next = Ended(Set, testMisses == 0);
            if (next != null) Set = next;
            NextRound();
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = chance.Next(i + 1); T kept = list[i]; list[i] = list[j]; list[j] = kept; }
        }
    }

    // One kana of the book's letters: which set, its romaji, and how it has gone.
    [DataContract]
    internal sealed class LearnLetter
    {
        [DataMember(Order = 0, Name = "kana")] public string Kana;
        [DataMember(Order = 1, Name = "romaji")] public string Romaji;
        [DataMember(Order = 2, Name = "set")] public string Set;
        [DataMember(Order = 3, Name = "seen")] public bool Seen;
        [DataMember(Order = 4, Name = "known")] public bool Known;
        [DataMember(Order = 5, Name = "misses")] public int Misses;
    }
}
