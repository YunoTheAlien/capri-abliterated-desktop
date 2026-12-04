using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // Teasing when she's wanting: now and then a teasing line of her own, and the scene she offers is a
    // teasing one. Playful and romantic here; her other side's own comes from its own file.
    internal static class Teasing
    {
        internal const int From = 70;
        internal static Func<int> Wanting = delegate { return Blends.Percent(); };
        internal static Func<DateTime> Clock = delegate { return SimTime.UtcNow; };
        internal static Func<bool> Other = delegate { return false; };
        internal static Func<string, string, string, string[], string[]> Grown = delegate(string who, string mood, string set, string[] stock) { return stock; };
        internal static Random Dice = new Random();
        // A teasing line comes a random 30 to 90 minutes after the last.
        internal const int LeastMinutes = 30, MostMinutes = 90;

        internal const string Set = "When she teases them playfully because she likes them";
        internal static readonly string[] Stock =
        {
            "You're kind of cute when you're focused, you know that?",
            "I could watch you all day. Don't let it go to your head.",
            "Are you ignoring me on purpose? Because it's working.",
            "Keep smiling like that and I'll think it's for me.",
            "Bet you can't go five minutes without looking over here.",
            "I was going to say something nice, but you'd only get smug about it."
        };

        // The scene she offers instead while wanting: what it is, how she asks, and where her grown asks are kept.
        internal static readonly string[] Scene = { "playful teasing aimed at them, flirty and warm, a little bold, never mean", "Can I tease you a little?", "When she offers to tease them a little" };

        // Her other side's own, set from its own file.
        internal static string[] SenpaiStock = new string[0], SenpaiStarters = new string[0];
        internal static string SenpaiSet = "", SenpaiKind = "";

        private static readonly object gate = new object();
        private static DateTime nextAt = DateTime.MinValue;

        // Teased a lot puts her in the mood too: tickles, kisses, touches and warm words, 10 within 20 minutes.
        internal const int TeasedTimes = 10, TeasedMinutes = 20;
        private static readonly List<DateTime> teased = new List<DateTime>();

        internal static bool IsTease(string act) { return act == "tickled" || act == "kissed" || act == "petted" || act == "praised" || (act ?? "").StartsWith("touched ", StringComparison.Ordinal); }

        internal static void Teased(string act)
        {
            if (!IsTease(act)) return;
            DateTime now = Clock();
            lock (gate) { teased.Add(now); teased.RemoveAll(at => now - at > TimeSpan.FromMinutes(TeasedMinutes)); }
        }

        internal static bool TeasedALot()
        {
            DateTime now = Clock();
            lock (gate) return teased.FindAll(at => now - at <= TimeSpan.FromMinutes(TeasedMinutes)).Count >= TeasedTimes;
        }

        internal static bool Wanted() { return Wanting() >= From || TeasedALot(); }

        private static bool OtherSide() { return SenpaiStock.Length > 0 && SenpaiSet.Length > 0 && Other(); }

        // A teasing line of hers while she's wanting and it's time, or null.
        internal static string Line(string personality, string mood)
        {
            if (string.IsNullOrEmpty(personality) || !Wanted()) return null;
            DateTime now = Clock();
            lock (gate)
            {
                if (nextAt == DateTime.MinValue) { nextAt = now.AddMinutes(LeastMinutes); return null; }
                if (now < nextAt) return null;
                nextAt = now.AddMinutes(LeastMinutes + Dice.Next(MostMinutes - LeastMinutes + 1));
            }
            bool other = OtherSide();
            string[] lines = Grown(personality, mood, other ? SenpaiSet : Set, other ? SenpaiStock : Stock);
            return lines == null || lines.Length == 0 ? null : lines[Dice.Next(lines.Length)];
        }

        internal static void Reset() { lock (gate) { nextAt = DateTime.MinValue; teased.Clear(); } }

#if CHECKS
        // Not below 70% wanting; at it, a line once its gap is up and not again before the next; the other side's own when
        // she's all in on it.
        internal static void Check(List<string> checks)
        {
            Func<int> wantingWas = Wanting;
            Func<DateTime> clockWas = Clock;
            Func<bool> otherWas = Other;
            string[] stockWas = SenpaiStock;
            string setWas = SenpaiSet;
            List<string> wrong = new List<string>();
            try
            {
                DateTime at = new DateTime(2026, 12, 4, 12, 0, 0);
                int wanting = 40;
                bool other = false;
                Clock = delegate { return at; };
                Wanting = delegate { return wanting; };
                Other = delegate { return other; };
                Reset();
                if (Line("Caregiver", "") != null) wrong.Add("a tease below 70% wanting");
                wanting = 80;
                if (Line("Caregiver", "") != null) wrong.Add("a tease the moment she reached it");
                at = at.AddMinutes(LeastMinutes);
                string first = Line("Caregiver", "");
                if (first == null || Array.IndexOf(Stock, first) < 0) wrong.Add("no tease once its gap was up: " + first);
                at = at.AddMinutes(LeastMinutes - 1);
                if (Line("Caregiver", "") != null) wrong.Add("a tease inside its gap");
                SenpaiStock = new[] { "stand-in tease" };
                SenpaiSet = "stand-in set";
                other = true;
                at = at.AddMinutes(MostMinutes + 1);
                if (Line("Caregiver", "") != "stand-in tease") wrong.Add("the other side's own wasn't used when all in");
                // Teased a lot: 9 in 20 minutes isn't enough below 70%, the 10th is, and they wear off past 20 minutes.
                wanting = 40;
                other = false;
                Reset();
                for (int i = 0; i < 9; i++) { Teased(i % 2 == 0 ? "tickled" : "touched shoulders"); at = at.AddMinutes(1); }
                Teased("thrown");
                bool nine = Wanted();
                Teased("praised");
                bool ten = Wanted();
                at = at.AddMinutes(TeasedMinutes + 1);
                if (nine || !ten || Wanted()) wrong.Add("teased a lot: after 9 " + nine + ", after 10 " + ten + ", 21 minutes on " + Wanted());
            }
            finally { Wanting = wantingWas; Clock = clockWas; Other = otherWas; SenpaiStock = stockWas; SenpaiSet = setWas; Reset(); }
            if (wrong.Count > 0) throw new Exception("Teasing: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS teasing (502): none below 70% wanting, a line of hers once its 30 to 90 minute gap is up and none inside it, her other side's own when she's all in; teased 10 times in 20 minutes (tickles, kisses, touches, warm words) puts her in the mood below 70%");
        }
#endif
    }
}
