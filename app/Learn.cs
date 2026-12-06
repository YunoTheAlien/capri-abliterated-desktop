using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // The language learner's book, in learn.json in her folder: the language, level, XP and streak, and each place's
    // cards with when each comes back. A fight takes the place's due cards one by one as foes.
    internal static class Learn
    {
        internal const string FileName = "learn.json";
        internal static string Kept;
        // You have 5 HP, a foe 3, a win is 20 XP, a level 100 XP times it.
        internal const int YourHp = 5, FoeHp = 3, WinXp = 20, LevelXp = 100, NewADay = 10;
        internal static readonly string[] Places = { "Home", "Market", "Station", "Cafe", "School", "Shrine" };

        private static readonly object gate = new object();
        private static LearnBook book;
        private static DateTime readAt = DateTime.MinValue;
        internal static Func<DateTime> Now = delegate { return SimTime.Now; };
        internal static Random Dice = new Random();

        internal static LearnBook Book
        {
            get
            {
                lock (gate)
                {
                    DateTime written = Kept != null && File.Exists(Kept) ? File.GetLastWriteTimeUtc(Kept) : DateTime.MinValue;
                    if (book == null || written != readAt) { book = Read(Kept); readAt = written; }
                    return book;
                }
            }
        }

        internal static void Forget() { lock (gate) { book = null; readAt = DateTime.MinValue; } }

        internal static LearnBook Read(string path)
        {
            LearnBook read = null;
            try
            {
                if (path != null && File.Exists(path))
                    using (FileStream file = File.OpenRead(path))
                        read = (LearnBook)new DataContractJsonSerializer(typeof(LearnBook)).ReadObject(file);
            }
            catch (Exception caughtOne) { Brain.Log("learn", -1, "learn.json couldn't be read, so it was left as it is: " + caughtOne.Message); }
            return Tidy(read ?? new LearnBook());
        }

        private static LearnBook Tidy(LearnBook read)
        {
            if (string.IsNullOrEmpty(read.Language)) read.Language = "Japanese";
            if (read.Level < 1) read.Level = 1;
            if (read.Places == null) read.Places = new List<LearnPlace>();
            read.Places.RemoveAll(one => one == null || string.IsNullOrEmpty(one.Name));
            foreach (string name in Places)
                if (!read.Places.Exists(one => one.Name == name)) read.Places.Add(new LearnPlace { Name = name });
            foreach (LearnPlace place in read.Places) { if (place.Cards == null) place.Cards = new List<LearnCard>(); place.Cards.RemoveAll(one => one == null || string.IsNullOrEmpty(one.Word)); }
            read.Places.Sort((a, b) => Array.IndexOf(Places, a.Name).CompareTo(Array.IndexOf(Places, b.Name)));
            if (read.Stage != LearnDrill.Hiragana && read.Stage != LearnDrill.Katakana && read.Stage != LearnDrill.Words) read.Stage = LearnDrill.Hiragana;
            if (read.Passed == null) read.Passed = new List<string>();
            if (read.WordsSeen == null) read.WordsSeen = new List<string>();
            if (read.Letters == null) read.Letters = new List<LearnLetter>();
            read.Letters.RemoveAll(one => one == null || string.IsNullOrEmpty(one.Kana) || string.IsNullOrEmpty(one.Romaji));
            foreach (string[] set in new[] { new[] { LearnDrill.Hiragana, LearnDrill.HiraganaRow }, new[] { LearnDrill.Katakana, LearnDrill.KatakanaRow } })
                for (int i = 0; i < LearnDrill.Romaji.Length; i++)
                {
                    string kana = set[1].Substring(i, 1);
                    if (!read.Letters.Exists(one => one.Kana == kana)) read.Letters.Add(new LearnLetter { Kana = kana, Romaji = LearnDrill.Romaji[i], Set = set[0] });
                }
            return read;
        }

        // Written whole, one value a line so it reads in any editor.
        internal static void Save()
        {
            lock (gate)
            {
                if (Kept == null || book == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Kept));
                string temporary = Kept + ".new";
                using (FileStream file = File.Create(temporary))
                using (System.Xml.XmlDictionaryWriter writer = JsonReaderWriterFactory.CreateJsonWriter(file, Encoding.UTF8, false, true, "  "))
                {
                    new DataContractJsonSerializer(typeof(LearnBook)).WriteObject(writer, book);
                    writer.Flush();
                }
                if (File.Exists(Kept)) File.Replace(temporary, Kept, null); else File.Move(temporary, Kept);
                readAt = File.GetLastWriteTimeUtc(Kept);
            }
        }

        // A place opens once every card of the one before it is learnt; Home is open from the start.
        internal static bool Open(LearnBook of, LearnPlace place)
        {
            int at = of.Places.IndexOf(place);
            if (at <= 0) return true;
            LearnPlace before = of.Places[at - 1];
            List<LearnCard> cards = CardsOf(before);
            return cards.Count > 0 && cards.TrueForAll(card => card.Learnt);
        }

        internal static int Learnt(LearnPlace place) { return CardsOf(place).FindAll(card => card.Learnt).Count; }

        // A place's cards as they are now, a copy to read while the brains may be adding more.
        internal static List<LearnCard> CardsOf(LearnPlace place) { if (place == null) return new List<LearnCard>(); lock (gate) return new List<LearnCard>(place.Cards); }

        internal static int ToNextLevel(LearnBook of) { return LevelXp * of.Level; }

        // The place's cards due now, longest waiting first, then new ones up to today's count.
        internal static List<LearnCard> Due(LearnBook of, LearnPlace place)
        {
            DateTime now = Now();
            int newLeft = Math.Max(0, NewADay - (of.NewOn == now.Date.ToString("yyyy-MM-dd") ? of.NewToday : 0));
            List<LearnCard> due = new List<LearnCard>(), fresh = new List<LearnCard>();
            foreach (LearnCard card in CardsOf(place))
            {
                if (card.Due == DateTime.MinValue) { if (fresh.Count < newLeft) fresh.Add(card); }
                else if (card.Due <= now) due.Add(card);
            }
            due.Sort((a, b) => a.Due.CompareTo(b.Due));
            due.AddRange(fresh);
            return due;
        }

        // Four answers to a card: its meaning and three others' from the place, in a random order.
        internal static List<string> Answers(LearnPlace place, LearnCard card)
        {
            List<string> others = new List<string>();
            foreach (LearnCard one in CardsOf(place))
                if (one != card && !string.IsNullOrEmpty(one.Meaning) && one.Meaning != card.Meaning && !others.Contains(one.Meaning)) others.Add(one.Meaning);
            List<string> picked = new List<string> { card.Meaning };
            while (picked.Count < 4 && others.Count > 0) { int at = Dice.Next(others.Count); picked.Add(others[at]); others.RemoveAt(at); }
            for (int i = picked.Count - 1; i > 0; i--) { int j = Dice.Next(i + 1); string swap = picked[i]; picked[i] = picked[j]; picked[j] = swap; }
            return picked;
        }

        // An answer in a fight: right takes one off the foe and times the card on; wrong takes one off you and sends the
        // card back. A foe at nought is a win and the next due card steps up; you at nought ends the fight.
        internal static string Answer(LearnFight fight, string said)
        {
            LearnBook of = Book;
            DateTime now = Now();
            LearnCard card = fight.Foe;
            if (card == null) return "none";
            bool right = said == card.Meaning;
            bool fresh = card.Due == DateTime.MinValue;
            if (!fight.Timed || !right)
            {
                // The first answer to a foe times its card; a wrong one later sends it back; the hits after don't move it on.
                LearnCards.Card timing = card.Timing();
                LearnCards.Answered(timing, right ? LearnCards.Answer.Good : LearnCards.Answer.Again, now);
                lock (gate) card.Take(timing);
                fight.Timed = true;
            }
            if (fresh && fight.Counted != card)
            {
                string today = now.Date.ToString("yyyy-MM-dd");
                if (of.NewOn != today) { of.NewOn = today; of.NewToday = 0; }
                of.NewToday++;
                fight.Counted = card;
            }
            if (!right)
            {
                fight.Combo = 0;
                fight.Hp--;
                Save();
                if (fight.Hp <= 0) { fight.Foe = null; return "lost"; }
                return "wrong";
            }
            fight.Combo++;
            fight.FoeHp--;
            if (fight.FoeHp > 0) { Save(); return "hit"; }
            Win(of, now);
            fight.Won++;
            fight.Queue.Remove(card);
            fight.Foe = fight.Queue.Count > 0 ? fight.Queue[0] : null;
            fight.FoeHp = FoeHp;
            fight.Timed = false;
            Save();
            return fight.Foe == null ? "cleared" : "won";
        }

        private static void Win(LearnBook of, DateTime now) { Gain(of, WinXp, now); }

        // XP gained, levels with it, and today counted for the streak.
        internal static void Gain(LearnBook of, int xp, DateTime now)
        {
            of.Xp += xp;
            while (of.Xp >= ToNextLevel(of)) { of.Xp -= ToNextLevel(of); of.Level++; }
            string today = now.Date.ToString("yyyy-MM-dd"), yesterday = now.Date.AddDays(-1).ToString("yyyy-MM-dd");
            if (of.PlayedOn != today) { of.Streak = of.PlayedOn == yesterday ? of.Streak + 1 : 1; of.PlayedOn = today; }
        }

        // A set's cards as rounds take them: the letters of a kana set, or a place's words with a reading.
        internal static List<LearnDrill.Item> DrillItems(string set, LearnPlace place)
        {
            LearnBook of = Book;
            List<LearnDrill.Item> items = new List<LearnDrill.Item>();
            if (set == LearnDrill.Words)
            {
                foreach (LearnCard card in CardsOf(place))
                {
                    string reading = (card.Reading ?? "").Trim().ToLowerInvariant();
                    if (reading.Length == 0) continue;
                    LearnCard one = card;
                    string key = place.Name + "|" + card.Word;
                    items.Add(new LearnDrill.Item
                    {
                        Front = card.Word, English = card.Meaning, Answer = reading, Seen = of.WordsSeen.Contains(key), Known = card.Learnt,
                        Marked = delegate(bool right)
                        {
                            DateTime now = Now();
                            LearnCards.Card timing = one.Timing();
                            LearnCards.Answered(timing, right ? LearnCards.Answer.Good : LearnCards.Answer.Again, now);
                            lock (gate) { one.Take(timing); if (!of.WordsSeen.Contains(key)) of.WordsSeen.Add(key); }
                            if (right) Gain(of, LearnDrill.RightXp, now);
                            Save();
                        }
                    });
                }
                return items;
            }
            foreach (LearnLetter letter in of.Letters)
            {
                if (letter.Set != set) continue;
                LearnLetter one = letter;
                items.Add(new LearnDrill.Item
                {
                    Front = letter.Kana, Answer = letter.Romaji, Seen = letter.Seen, Known = letter.Known,
                    Marked = delegate(bool right)
                    {
                        lock (gate) { one.Seen = true; one.Known = right; if (!right) one.Misses++; }
                        if (right) Gain(of, LearnDrill.RightXp, Now());
                        Save();
                    }
                });
            }
            return items;
        }

        // A test ended: passed, its set is done (hiragana leads on to katakana; words keep their cards learnt); missed
        // any, every card of the set goes back through. The set to go on with, or null to stay.
        internal static string TestEnded(string set, bool passed, LearnPlace place)
        {
            LearnBook of = Book;
            string mark = set == LearnDrill.Words ? LearnDrill.Words + ":" + place.Name : set;
            string next = null;
            lock (gate)
            {
                if (passed)
                {
                    if (!of.Passed.Contains(mark)) of.Passed.Add(mark);
                    if (set == LearnDrill.Words) foreach (LearnCard card in place.Cards) card.Learnt = true;
                    if (set == LearnDrill.Hiragana) next = of.Stage = LearnDrill.Katakana;
                }
                else if (set == LearnDrill.Words) of.WordsSeen.RemoveAll(one => one.StartsWith(place.Name + "|", StringComparison.Ordinal));
                else foreach (LearnLetter letter in of.Letters) if (letter.Set == set) letter.Seen = false;
            }
            if (passed) Gain(of, LearnDrill.TestXp, Now());
            Save();
            return next;
        }

        // Words open once the letters' test is passed (katakana, after hiragana).
        internal static bool WordsOpen(LearnBook of) { return of.Passed.Contains(LearnDrill.Katakana); }

        // Each place's cards, made by the free brains while the Cognition engine is on: common words and baby-style
        // sentences from the ground up, ten at a time, none twice, up to 30 a place; one ask a place at a time.
        internal const int PlaceCards = 30, Batch = 10;
        internal static Func<string, string, string> Ask = delegate(string system, string words) { string who = null; string said = Keyless.On() ? Keyless.AskWith(system, words, out who, reply => reply.IndexOf('{') >= 0) : null; madeBy = said == null ? null : who; return said; };
        // The free brain that made this thread's batch, so the check asks another; the check's own ask.
        [ThreadStatic] private static string madeBy;
        internal static Func<string, string, string> CheckAsk = delegate(string system, string words) { string who; return Keyless.On() ? Keyless.AskWith(system, words, out who, reply => reply.IndexOf("WRONG", StringComparison.OrdinalIgnoreCase) >= 0, madeBy) : null; };
        private static readonly HashSet<string> growing = new HashSet<string>();
        private static readonly Dictionary<string, DateTime> emptyAt = new Dictionary<string, DateTime>();

        internal static bool Grow(LearnPlace place, Action done)
        {
            if (place == null || CardsOf(place).Count >= PlaceCards) return false;
            DateTime last;
            lock (growing)
            {
                if (emptyAt.TryGetValue(place.Name, out last) && DateTime.UtcNow - last < TimeSpan.FromMinutes(2)) return false;
                if (!growing.Add(place.Name)) return false;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { if (Made(place) > 0) { if (done != null) done(); } else lock (growing) emptyAt[place.Name] = DateTime.UtcNow; }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                finally { lock (growing) growing.Remove(place.Name); }
            });
            return true;
        }

        internal static int Made(LearnPlace place)
        {
            LearnBook of = Book;
            List<string> have = CardsOf(place).ConvertAll(card => card.Word);
            string system = "You make first-steps flash cards for someone learning " + of.Language + " from nothing, as a child learns, suitable for all ages: the most common everyday words first, each with one short, simple sentence a small child would say. One JSON object a line, nothing else: {\"word\":\"...\",\"reading\":\"(romaji)\",\"meaning\":\"(English, one or two words)\",\"sentence\":\"...\",\"sentenceMeans\":\"(English)\"}";
            string words = "Place: " + place.Name + ". Make " + Batch + " cards for words met there, simplest first." + (have.Count > 0 ? " Not these: " + string.Join(", ", have.ToArray()) + "." : "");
            string reply = Ask(system, words);
            if (string.IsNullOrEmpty(reply)) return 0;
            List<LearnCard> made = new List<LearnCard>();
            foreach (string line in reply.Split('\n'))
            {
                LearnCard card = Card(line.Trim());
                if (card == null || made.Exists(one => one.Word == card.Word) || CardsOf(place).Exists(one => one.Word == card.Word)) continue;
                made.Add(card);
            }
            if (of.CheckByBrain && made.Count > 0 && !Checked(of, made)) return 0;
            // With JMdict on, a card stays only when its word is there with a meaning that fits; none kept until it is laid.
            if (of.CheckByDictionary && made.Count > 0)
            {
                if (!LearnDictionary.Ready) return 0;
                int before = made.Count;
                made = LearnDictionary.Known(made);
                if (made.Count < before) Brain.Log("learn", -1, "JMdict dropped " + (before - made.Count) + " card(s) it didn't know or whose meaning didn't fit");
            }
            int added = 0;
            foreach (LearnCard card in made)
            {
                lock (gate) { if (place.Cards.Count >= PlaceCards) break; place.Cards.Add(card); }
                added++;
            }
            if (added > 0) { Save(); Brain.Log("learn", -1, added + " cards made for " + place.Name); }
            return added;
        }

        // JMdict on or off: turned on, it is fetched first if it isn't laid yet; done says why not, or null.
        internal static void SetDictionary(bool on, Action<string> done)
        {
            if (!on || LearnDictionary.Ready)
            {
                Book.CheckByDictionary = on;
                Save();
                if (done != null) done(null);
                return;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string why = LearnDictionary.Get();
                if (why == null) { Book.CheckByDictionary = true; Save(); }
                if (done != null) done(why);
            });
        }

        // A second free brain's word on a batch: the ones it calls wrong taken out; false when none answered, so the batch
        // isn't kept unchecked and is asked for again later.
        internal static bool Checked(LearnBook of, List<LearnCard> made)
        {
            List<string> listed = new List<string>();
            for (int i = 0; i < made.Count; i++)
                listed.Add((i + 1) + ". " + made[i].Word + " (" + made[i].Reading + ") = " + made[i].Meaning + (string.IsNullOrEmpty(made[i].Sentence) ? "" : "; " + made[i].Sentence + " = " + made[i].SentenceMeans));
            string reply = CheckAsk("You check " + of.Language + " flash cards for a beginner. A card is wrong if its reading, its meaning or its sentence's English is wrong. Reply on one line and nothing else: WRONG: the numbers of the wrong cards, or WRONG: none", string.Join("\n", listed.ToArray()));
            if (string.IsNullOrEmpty(reply) || reply.IndexOf("WRONG", StringComparison.OrdinalIgnoreCase) < 0) { Brain.Log("learn", -1, "No second brain checked the new cards; asked again later."); return false; }
            string after = reply.Substring(reply.IndexOf("WRONG", StringComparison.OrdinalIgnoreCase) + 5);
            List<LearnCard> wrong = new List<LearnCard>();
            foreach (Match number in Regex.Matches(after.Split('\n')[0], @"\d+"))
            {
                int at;
                if (int.TryParse(number.Value, NumberStyles.None, CultureInfo.InvariantCulture, out at) && at >= 1 && at <= made.Count) wrong.Add(made[at - 1]);
            }
            foreach (LearnCard one in wrong) made.Remove(one);
            if (wrong.Count > 0) Brain.Log("learn", -1, "A second brain dropped " + wrong.Count + " wrong card(s): " + string.Join(", ", wrong.ConvertAll(one => one.Word).ToArray()));
            return true;
        }

        // One card from a JSON line; null unless it has a word, how it reads and what it means.
        internal static LearnCard Card(string line)
        {
            int open = line.IndexOf('{'), close = line.LastIndexOf('}');
            if (open < 0 || close <= open) return null;
            try
            {
                using (MemoryStream bytes = new MemoryStream(Encoding.UTF8.GetBytes(line.Substring(open, close - open + 1))))
                {
                    LearnCard card = (LearnCard)new DataContractJsonSerializer(typeof(LearnCard), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(bytes);
                    if (card == null || string.IsNullOrWhiteSpace(card.Word) || string.IsNullOrWhiteSpace(card.Meaning) || card.Word.Length > 24 || card.Meaning.Length > 40) return null;
                    card.Word = card.Word.Trim(); card.Meaning = card.Meaning.Trim().ToLowerInvariant(); card.Reading = (card.Reading ?? "").Trim();
                    card.Step = 0; card.Learnt = false; card.Ease = LearnCards.StartEase; card.Days = 0; card.Lapses = 0; card.DueAt = null;
                    return card;
                }
            }
            catch (System.Runtime.Serialization.SerializationException) { return null; }
        }

        // The Adventure: a short story at the place in simple English, three things to say or do next; picking one carries
        // it on. Each word whose card is learnt reads in the language instead, so more of it turns as they learn.
        internal static LearnStory Story;
        private static bool telling;

        internal static bool Tell(LearnPlace place, string chosen, Action done)
        {
            if (place == null || telling) return false;
            telling = true;
            LearnStory was = Story;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string system = "You tell a gentle, fun adventure for someone learning " + Book.Language + ", in simple English a child reads, set at the "
                        + place.Name.ToLowerInvariant() + ". Reply only with JSON: {\"lines\":[four short lines of story],\"options\":[three short things the reader could say or do next]}";
                    List<string> words = CardsOf(place).ConvertAll(card => card.Meaning);
                    string asked = (was == null || chosen == null ? "Start the story." : "The story so far: " + string.Join(" ", was.Lines.ToArray()) + " The reader chose: " + chosen + ". Carry it on.")
                        + (words.Count > 0 ? " Use some of these words: " + string.Join(", ", words.ToArray()) + "." : "");
                    LearnStory told = StoryOf(Ask(system, asked));
                    if (told != null) { told.Place = place.Name; Story = told; if (done != null) done(); }
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                finally { telling = false; }
            });
            return true;
        }

        internal static LearnStory StoryOf(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return null;
            int open = reply.IndexOf('{'), close = reply.LastIndexOf('}');
            if (open < 0 || close <= open) return null;
            try
            {
                using (MemoryStream bytes = new MemoryStream(Encoding.UTF8.GetBytes(reply.Substring(open, close - open + 1))))
                {
                    LearnStory story = (LearnStory)new DataContractJsonSerializer(typeof(LearnStory)).ReadObject(bytes);
                    if (story == null || story.Lines == null || story.Options == null) return null;
                    story.Lines.RemoveAll(line => string.IsNullOrWhiteSpace(line));
                    story.Options.RemoveAll(one => string.IsNullOrWhiteSpace(one));
                    if (story.Lines.Count == 0 || story.Options.Count == 0) return null;
                    if (story.Lines.Count > 6) story.Lines.RemoveRange(6, story.Lines.Count - 6);
                    if (story.Options.Count > 3) story.Options.RemoveRange(3, story.Options.Count - 3);
                    return story;
                }
            }
            catch (System.Runtime.Serialization.SerializationException) { return null; }
        }

        // A line as they read it: each learnt card's meaning, as a whole word, in the language instead.
        internal static string Swapped(string line, LearnPlace place)
        {
            string said = line ?? "";
            if (place == null) return said;
            foreach (LearnCard card in CardsOf(place))
                if (card.Learnt && !string.IsNullOrEmpty(card.Meaning))
                    said = System.Text.RegularExpressions.Regex.Replace(said, @"(?<![\p{L}])" + System.Text.RegularExpressions.Regex.Escape(card.Meaning) + @"(?![\p{L}])", card.Word, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return said;
        }

        // The place's cards the story names, in either language.
        internal static List<LearnCard> WordsIn(LearnStory story, LearnPlace place)
        {
            List<LearnCard> found = new List<LearnCard>();
            if (story == null || place == null) return found;
            string all = string.Join(" ", story.Lines.ToArray()) + " " + string.Join(" ", story.Options.ToArray());
            foreach (LearnCard card in CardsOf(place))
                if ((!string.IsNullOrEmpty(card.Meaning) && System.Text.RegularExpressions.Regex.IsMatch(all, @"(?<![\p{L}])" + System.Text.RegularExpressions.Regex.Escape(card.Meaning) + @"(?![\p{L}])", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) || all.Contains(card.Word))
                    found.Add(card);
            return found;
        }

        internal static LearnFight Fight(LearnPlace place)
        {
            List<LearnCard> queue = Due(Book, place);
            return new LearnFight { Place = place, Queue = queue, Foe = queue.Count > 0 ? queue[0] : null, Hp = YourHp, FoeHp = FoeHp };
        }

#if CHECKS
        internal static void Check(List<string> checks, string folder)
        {
            string keptWas = Kept;
            Func<DateTime> nowWas = Now;
            Random diceWas = Dice;
            List<string> wrong = new List<string>();
            try
            {
                Kept = Path.Combine(folder, "learn-check.json");
                if (File.Exists(Kept)) File.Delete(Kept);
                Forget();
                DateTime now = new DateTime(2026, 12, 4, 9, 0, 0);
                Now = delegate { return now; };
                Dice = new Random(3);
                LearnBook of = Book;
                if (of.Places.Count != Places.Length || of.Places[0].Name != "Home" || of.Level != 1) wrong.Add("a new book isn't six places from Home at level 1");
                LearnPlace home = of.Places[0], market = of.Places[1];
                foreach (string[] one in new[] { new[] { "ねこ", "neko", "cat" }, new[] { "いぬ", "inu", "dog" }, new[] { "さかな", "sakana", "fish" }, new[] { "とり", "tori", "bird" } })
                    home.Cards.Add(new LearnCard { Word = one[0], Reading = one[1], Meaning = one[2] });
                market.Cards.Add(new LearnCard { Word = "みせ", Reading = "mise", Meaning = "shop" });
                if (!Open(of, home) || Open(of, market)) wrong.Add("Home isn't open, or the Market is before Home is learnt");
                List<string> four = Answers(home, home.Cards[0]);
                if (four.Count != 4 || !four.Contains("cat") || new HashSet<string>(four).Count != 4) wrong.Add("the four answers: " + string.Join(", ", four.ToArray()));
                LearnFight fight = Fight(home);
                if (fight.Foe != home.Cards[0] || fight.Hp != YourHp || fight.FoeHp != FoeHp || fight.Queue.Count != 4) wrong.Add("a fight didn't start on the first card at full HP");
                string first = Answer(fight, "dog");
                if (first != "wrong" || fight.Hp != YourHp - 1 || fight.Combo != 0) wrong.Add("a wrong answer: " + first + ", HP " + fight.Hp);
                string hit = Answer(fight, "cat");
                if (hit != "hit" || fight.FoeHp != FoeHp - 1) wrong.Add("a right answer didn't hit the foe: " + hit + ", foe " + fight.FoeHp);
                Answer(fight, "cat");
                string won = Answer(fight, "cat");
                if (home.Cards[0].Learnt) wrong.Add("one fight moved a new card past its steps (it should be timed once a foe)");
                if (won != "won" || of.Xp != WinXp || fight.Foe != home.Cards[1] || of.Streak != 1) wrong.Add("three right didn't win: " + won + ", XP " + of.Xp + ", streak " + of.Streak);
                LearnFight losing = Fight(home);
                losing.Foe = home.Cards[1];
                string end = null;
                for (int i = 0; i < YourHp; i++) end = Answer(losing, "nothing");
                if (end != "lost" || losing.Foe != null) wrong.Add("five wrong didn't end the fight: " + end);
                of.Xp = ToNextLevel(of) - 5;
                LearnFight levelling = Fight(home);
                levelling.Foe = home.Cards[2]; levelling.Queue = new List<LearnCard> { home.Cards[2] };
                for (int i = 0; i < FoeHp; i++) Answer(levelling, "fish");
                if (of.Level != 2 || of.Xp != WinXp - 5) wrong.Add("a win past the level didn't level up: level " + of.Level + ", XP " + of.Xp);
                foreach (LearnCard card in home.Cards) { card.Learnt = true; }
                Save();
                if (!Open(of, market)) wrong.Add("the Market didn't open once Home was learnt");
                Forget();
                if (Book.Places[0].Cards.Count != 4 || Book.Level != 2) wrong.Add("learn.json didn't keep the book");
                Func<string, string, string> askWas = Ask;
                try
                {
                    string asked = null;
                    Ask = delegate(string system, string words) { asked = words; return "{\"word\":\"りんご\",\"reading\":\"ringo\",\"meaning\":\"Apple\",\"sentence\":\"りんご を たべる。\",\"sentenceMeans\":\"I eat an apple.\"}\nnot a card\n{\"word\":\"みせ\",\"reading\":\"mise\",\"meaning\":\"shop\"}\n{\"word\":\"りんご\",\"reading\":\"ringo\",\"meaning\":\"apple\"}\n{\"reading\":\"x\"}"; };
                    LearnPlace market2 = Book.Places[1];
                    int made = Made(market2);
                    if (made != 1 || market2.Cards.Count != 2 || market2.Cards.Find(one => one.Word == "りんご").Meaning != "apple" || asked.IndexOf("Not these: みせ", StringComparison.Ordinal) < 0)
                        wrong.Add("cards from the brains: " + made + " made, " + market2.Cards.Count + " in the Market, asked " + asked);
                    Ask = delegate { return null; };
                    if (Made(market2) != 0) wrong.Add("no answer still made cards");
                    Func<string, string, string> checkWas = CheckAsk;
                    try
                    {
                        Book.CheckByBrain = true;
                        string checkedList = null;
                        Ask = delegate { return "{\"word\":\"いえ\",\"reading\":\"ie\",\"meaning\":\"house\"}\n{\"word\":\"みず\",\"reading\":\"mizu\",\"meaning\":\"fire\"}"; };
                        CheckAsk = delegate(string system, string words) { checkedList = words; return "WRONG: 2"; };
                        int kept = Made(market2);
                        CheckAsk = delegate { return null; };
                        Ask = delegate { return "{\"word\":\"くつ\",\"reading\":\"kutsu\",\"meaning\":\"shoe\"}"; };
                        int noChecker = Made(market2);
                        if (kept != 1 || !market2.Cards.Exists(one => one.Word == "いえ") || market2.Cards.Exists(one => one.Word == "みず") || noChecker != 0 || checkedList == null || checkedList.IndexOf("2. みず (mizu) = fire", StringComparison.Ordinal) < 0)
                            wrong.Add("the second brain's check: kept " + kept + ", with no checker " + noChecker + ", asked " + checkedList);
                    }
                    finally { CheckAsk = checkWas; Book.CheckByBrain = false; }
                }
                finally { Ask = askWas; }
                LearnStory story = StoryOf("Sure! {\"lines\":[\"You see a cat by the shop.\",\"The cat wants an apple.\"],\"options\":[\"Say hello\",\"Give it the apple\",\"\"]}");
                LearnPlace home2 = Book.Places[0];
                string swapped = story == null ? "" : Swapped(story.Lines[0], home2);
                if (story == null || story.Lines.Count != 2 || story.Options.Count != 2 || swapped != "You see a ねこ by the shop." || StoryOf("no story here") != null || WordsIn(story, home2).Count != 1)
                    wrong.Add("the Adventure: read " + (story != null) + ", swapped \"" + swapped + "\", words in it " + (story == null ? 0 : WordsIn(story, home2).Count));
            }
            finally { Kept = keptWas; Now = nowWas; Dice = diceWas; Forget(); }
            if (wrong.Count > 0) throw new Exception("The language learner went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the language learner's book and fights: six places from Home, each opening when the one before is learnt; four different answers with the meaning among them; cards from the brains, bad lines and doubles left out, a second brain's wrong ones too when it is on, the ones it has named so none come twice; the Adventure's story read, a learnt word swapped into the language, the words in it found; wrong takes one off you, right one off the foe, three right win 20 XP and bring the next card, a card timed once a fight, five wrong end the fight; a win past the level levels up; learn.json keeps it");
        }
#endif
    }

    [DataContract]
    internal sealed class LearnBook
    {
        [DataMember(Order = 0)] public string Language = "Japanese";
        [DataMember(Order = 1)] public int Level = 1;
        [DataMember(Order = 2)] public int Xp;
        [DataMember(Order = 3)] public int Streak;
        [DataMember(Order = 4)] public string PlayedOn;
        [DataMember(Order = 5)] public string NewOn;
        [DataMember(Order = 6)] public int NewToday;
        [DataMember(Order = 7)] public List<LearnPlace> Places = new List<LearnPlace>();
        // A second free brain reads each new batch of cards and drops a wrong one; off until they turn it on.
        [DataMember(Order = 8)] public bool CheckByBrain;
        // JMdict looks up each new card's word and meaning; off until they turn it on.
        [DataMember(Order = 9)] public bool CheckByDictionary;
        // The cards' stage: hiragana, katakana, then words; the sets whose test was passed; the letters themselves; the
        // word cards ("place|word") that have been through a round.
        [DataMember(Order = 10)] public string Stage;
        [DataMember(Order = 11)] public List<string> Passed;
        [DataMember(Order = 12)] public List<LearnLetter> Letters;
        [DataMember(Order = 13)] public List<string> WordsSeen;
    }

    [DataContract]
    internal sealed class LearnStory
    {
        [DataMember(Order = 0, Name = "lines")] public List<string> Lines;
        [DataMember(Order = 1, Name = "options")] public List<string> Options;
        internal string Place;
    }

    [DataContract]
    internal sealed class LearnPlace
    {
        [DataMember(Order = 0)] public string Name;
        [DataMember(Order = 1)] public List<LearnCard> Cards = new List<LearnCard>();
    }

    // A card: the word, how it reads, what it means, a sentence it is in and who wrote that sentence, and its timing.
    [DataContract]
    internal sealed class LearnCard
    {
        [DataMember(Order = 0, Name = "word")] public string Word;
        [DataMember(Order = 1, Name = "reading")] public string Reading;
        [DataMember(Order = 2, Name = "meaning")] public string Meaning;
        [DataMember(Order = 3, Name = "sentence")] public string Sentence;
        [DataMember(Order = 4, Name = "sentenceMeans")] public string SentenceMeans;
        [DataMember(Order = 5)] public string Credit;
        [DataMember(Order = 6)] public int Step;
        [DataMember(Order = 7)] public bool Learnt;
        [DataMember(Order = 8)] public double Ease = LearnCards.StartEase;
        [DataMember(Order = 9)] public double Days;
        [DataMember(Order = 10)] public int Lapses;
        // When it comes back, kept as text (yyyy-MM-dd HH:mm:ss); empty for a card never shown.
        [DataMember(Order = 11)] public string DueAt;

        internal DateTime Due
        {
            get { DateTime at; return DateTime.TryParseExact(DueAt ?? "", "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out at) ? at : DateTime.MinValue; }
            set { DueAt = value == DateTime.MinValue ? null : value.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); }
        }

        internal LearnCards.Card Timing() { return new LearnCards.Card { Front = Word, Back = Meaning, Step = Step, Learnt = Learnt, Ease = Ease, Days = Days, Lapses = Lapses, Due = Due }; }

        internal void Take(LearnCards.Card timing) { Step = timing.Step; Learnt = timing.Learnt; Ease = timing.Ease; Days = timing.Days; Lapses = timing.Lapses; Due = timing.Due; }
    }

    // One fight: the place, the cards still to beat, the one in front, your HP and the foe's, the combo and wins.
    internal sealed class LearnFight
    {
        internal LearnPlace Place;
        internal List<LearnCard> Queue = new List<LearnCard>();
        internal LearnCard Foe, Counted;
        internal int Hp, FoeHp, Combo, Won;
        // The foe in front has had its card timed this fight.
        internal bool Timed;
    }
}
