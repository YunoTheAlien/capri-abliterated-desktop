using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // When a language card comes back, as Anki's published SM-2 has it: a new or missed card steps through 1 and 10
    // minutes, then a day; a known one waits its gap times its ease, which a miss lowers and an easy answer raises.
    internal static class LearnCards
    {
        internal enum Answer { Again, Hard, Good, Easy }

        internal sealed class Card
        {
            internal string Front, Back;
            internal int Step;
            internal bool Learnt;
            internal double Ease = StartEase, Days;
            internal int Lapses;
            internal DateTime Due;
        }

        internal const double StartEase = 2.5, LeastEase = 1.3, EasyBonus = 1.3, HardTimes = 1.2;
        internal static readonly int[] StepMinutes = { 1, 10 };

        internal static void Answered(Card card, Answer answer, DateTime now)
        {
            if (!card.Learnt)
            {
                // Hard repeats its step, as Anki does: on the first step halfway to the next, after it the same step again.
                card.Step = Math.Max(0, Math.Min(StepMinutes.Length - 1, card.Step));
                if (answer == Answer.Hard) { card.Due = now.AddMinutes(card.Step == 0 && StepMinutes.Length > 1 ? (StepMinutes[0] + StepMinutes[1]) / 2.0 : StepMinutes[card.Step]); return; }
                if (answer == Answer.Again) card.Step = 0;
                else if (answer == Answer.Easy || card.Step + 1 >= StepMinutes.Length) { Learn(card, answer == Answer.Easy ? 4 : 1, now); return; }
                else card.Step++;
                card.Due = now.AddMinutes(StepMinutes[card.Step]);
                return;
            }
            switch (answer)
            {
                case Answer.Again:
                    // A miss: back to the steps, its ease down, its gap starting again from a day.
                    card.Lapses++;
                    card.Ease = Math.Max(LeastEase, card.Ease - 0.2);
                    card.Learnt = false;
                    card.Step = StepMinutes.Length - 1;
                    card.Days = 0;
                    card.Due = now.AddMinutes(StepMinutes[card.Step]);
                    return;
                case Answer.Hard:
                    card.Ease = Math.Max(LeastEase, card.Ease - 0.15);
                    Learn(card, Math.Max(card.Days + 1, Math.Round(card.Days * HardTimes, MidpointRounding.AwayFromZero)), now);
                    return;
                case Answer.Good:
                    Learn(card, Math.Max(card.Days + 1, Math.Round(card.Days * card.Ease, MidpointRounding.AwayFromZero)), now);
                    return;
                default:
                    card.Ease += 0.15;
                    Learn(card, Math.Max(card.Days + 1, Math.Round(card.Days * card.Ease * EasyBonus, MidpointRounding.AwayFromZero)), now);
                    return;
            }
        }

        private static void Learn(Card card, double days, DateTime now)
        {
            card.Learnt = true;
            card.Step = 0;
            card.Days = days;
            card.Due = now.AddDays(days);
        }

        // The ones due now, longest waiting first, then new ones up to how many a day.
        internal static List<Card> DueNow(IEnumerable<Card> all, DateTime now, int newToday)
        {
            List<Card> due = new List<Card>(), fresh = new List<Card>();
            foreach (Card one in all)
            {
                if (one.Due == DateTime.MinValue) { if (fresh.Count < newToday) fresh.Add(one); }
                else if (one.Due <= now) due.Add(one);
            }
            due.Sort((a, b) => a.Due.CompareTo(b.Due));
            due.AddRange(fresh);
            return due;
        }

#if CHECKS
        internal static void Check(List<string> checks)
        {
            List<string> wrong = new List<string>();
            DateTime now = new DateTime(2026, 12, 4, 9, 0, 0);
            Card card = new Card { Front = "neko", Back = "cat" };
            Answered(card, Answer.Good, now);
            if (card.Learnt || card.Due != now.AddMinutes(10)) wrong.Add("a new card right once didn't step to 10 minutes: " + card.Due);
            Answered(card, Answer.Good, now);
            if (!card.Learnt || card.Days != 1) wrong.Add("a new card right twice didn't wait a day: " + card.Days);
            Answered(card, Answer.Good, now);
            if (card.Days != 3) wrong.Add("a day's card right didn't wait 3 days (1 times 2.5, rounded): " + card.Days);
            Answered(card, Answer.Good, now);
            if (card.Days != 8) wrong.Add("a 3 day card right didn't wait 8 days: " + card.Days);
            Answered(card, Answer.Again, now);
            if (card.Learnt || card.Lapses != 1 || Math.Abs(card.Ease - 2.3) > 1e-9 || card.Due != now.AddMinutes(10)) wrong.Add("a miss didn't send it back to 10 minutes with its ease at 2.3: " + card.Ease + " " + card.Due);
            Answered(card, Answer.Good, now);
            if (!card.Learnt || card.Days != 1) wrong.Add("a missed card right again didn't start from a day: " + card.Days);
            for (int i = 0; i < 20; i++) Answered(card, Answer.Again, now);
            if (card.Ease < LeastEase) wrong.Add("its ease went under " + LeastEase + ": " + card.Ease);
            // Hard while learning repeats its step: halfway to the next on the first, the same step after it, never graduating.
            Card hard = new Card();
            Answered(hard, Answer.Hard, now);
            if (hard.Learnt || hard.Step != 0 || hard.Due != now.AddMinutes(5.5)) wrong.Add("hard on a new card didn't repeat its first step at 5.5 minutes: " + hard.Due);
            hard.Step = 1;
            Answered(hard, Answer.Hard, now);
            if (hard.Learnt || hard.Step != 1 || hard.Due != now.AddMinutes(10)) wrong.Add("hard on the last step graduated it: " + hard.Learnt);
            Card easy = new Card();
            Answered(easy, Answer.Easy, now);
            if (!easy.Learnt || easy.Days != 4) wrong.Add("a new card easy didn't wait 4 days: " + easy.Days);
            List<Card> all = new List<Card> { new Card { Due = now.AddMinutes(-5) }, new Card { Due = now.AddMinutes(-50) }, new Card { Due = now.AddDays(1) }, new Card(), new Card(), new Card() };
            List<Card> due = DueNow(all, now, 2);
            if (due.Count != 4 || due[0] != all[1] || due[1] != all[0]) wrong.Add("what's due: " + due.Count + " cards, longest waiting first " + (due.Count > 1 && due[0] == all[1]));
            if (wrong.Count > 0) throw new Exception("The language cards' timing went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the language cards' timing (SM-2): new ones step 1 and 10 minutes then a day, right answers wait 3 then 8 days, a miss goes back to 10 minutes with its ease down and never under 1.3, easy waits 4 days, hard while learning repeats its step; due ones longest waiting first, then new ones up to the day's count");
        }
#endif
    }
}
