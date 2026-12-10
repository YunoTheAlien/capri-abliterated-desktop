using System;
using System.Collections.Generic;

#if CHECKS
namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // The stock personalities, for the checks on their own lines.
        private static readonly string[] StockPersonalities =
        {
            "Caregiver", "Welcome Home", "Devoted", "Genki", "Mentor", "Bratty", "Sassy",
            "Kuudere", "Dandere", "Bookworm", "Emo", "Free spirit", "Feral"
        };

        // Each touch on the plain side reads her personality's own section of its heading, the shared pool for it
        // otherwise: with her own lines for an action she is given those and says one, without them the shared ones.
        private void SmokeOwnTouchLines(List<string> checks)
        {
            if (Brain.SenpaiLive) { checks.Add("LIMIT her own touch lines: the switch is on"); return; }
            // The set, the place for a touch (null for the pat, kiss and high five) and the act it is scored as.
            string[,] actions =
            {
                { "petted", null, "petted" }, { "kissed", null, "kissed" }, { "high five", null, "praised" }, { "tickled", Touch.Tickled, null },
                { "touched shoulders", Touch.Shoulders, null }, { "touched middle", Touch.Middle, null }, { "touched legs", Touch.Legs, null },
                { "touched feet", Touch.Feet, null }
            };
            List<string> wrong = new List<string>();
            List<string> owned = new List<string>();
            int shared = 0;
            string chosenWas = Personalities.Chosen;
            Func<string, string> core = delegate(string line) { return line.Trim().TrimEnd('.', '!', '?', ' ').ToLowerInvariant(); };
            try
            {
                for (int i = 0; i < actions.GetLength(0); i++)
                    if (actions[i, 1] != null && Personalities.SetOf(actions[i, 1]) != actions[i, 0]) wrong.Add(actions[i, 1] + " found set " + (Personalities.SetOf(actions[i, 1]) ?? "none"));
                foreach (string who in StockPersonalities)
                {
                    PickPersonality(who);
                    if (Personalities.Chosen != who) { wrong.Add(who + " couldn't be picked"); continue; }
                    Dictionary<string, string[]> carried = Personalities.Library(who);
                    for (int i = 0; i < actions.GetLength(0); i++)
                    {
                        string set = actions[i, 0], zone = actions[i, 1];
                        string[] stock = set == "petted" ? PetLines : set == "kissed" ? KissLines : zone == null ? HighFiveLines : Touch.Lines(zone), own;
                        bool has = carried != null && carried.TryGetValue(set, out own) && own != null && own.Length > 0;
                        string[] pool = Personalities.Lines(set, stock);
                        HashSet<string> inPool = new HashSet<string>(Array.ConvertAll(pool ?? new string[0], one => one ?? ""), StringComparer.Ordinal);
                        if (!has)
                        {
                            // A few of her own in her personality's pack (the thin pats and kisses) answer in place of the shared.
                            if (pool != null && pool.Length > 0 && stock.Length > 0 && !inPool.Contains(stock[0])) { owned.Add(who + " " + set + " (pack, " + pool.Length + ")"); continue; }
                            if (stock.Length > 0 && !inPool.Contains(stock[0])) wrong.Add(who + " " + set + ": no own lines, and not the shared ones");
                            shared++;
                            continue;
                        }
                        carried.TryGetValue(set, out own);
                        HashSet<string> mine = new HashSet<string>(own, StringComparer.Ordinal);
                        string plain = Array.Find(own, one => one.IndexOf('%') < 0), theirs = Array.Find(stock, one => !mine.Contains(one));
                        if (plain != null && !inPool.Contains(plain)) wrong.Add(who + " " + set + ": her own lines weren't given");
                        if (theirs != null && inPool.Contains(theirs)) wrong.Add(who + " " + set + ": the shared lines came with hers");
                        // A pat takes its line from her pool by a shuffle (NextPetLine), so the pool is the whole of it.
                        if (set == "petted") { owned.Add(who + " " + set); continue; }
                        // A touch says one of hers within 30 tries: her lines share each answer with the act's shared pools
                        // (Sayings.For gives hers a quarter to two thirds of them), so one try alone can miss.
                        string said = null;
                        bool hers = false;
                        for (int tries = 0; tries < 30 && !hers; tries++)
                        {
                            said = Says(actions[i, 2] ?? TouchAct(zone) ?? "touched", set, stock);
                            string saidCore = said == null ? "" : said.ToLowerInvariant();
                            hers = said != null && Array.Exists(pool, one => !string.IsNullOrEmpty(one) && saidCore.IndexOf(core(one), StringComparison.Ordinal) >= 0);
                        }
                        if (!hers) wrong.Add(who + " " + set + ": 30 touches said none of hers, last \"" + (said ?? "nothing") + "\"");
                        owned.Add(who + " " + set);
                    }
                }
            }
            finally { PickPersonality(chosenWas); }
            if (wrong.Count > 0) throw new Exception("Her own touch lines went wrong: " + string.Join("; ", wrong.GetRange(0, Math.Min(12, wrong.Count)).ToArray()));
            checks.Add("PASS her own touch lines: her pat, kiss, high five, tickle and her shoulders, middle, legs and feet each read her personality's own section of the shared pool's heading, the shared pool otherwise; " + owned.Count + " own pools given and said (" + string.Join(", ", owned.ToArray()) + "), " + shared + " on the shared pools");
        }

        // The same check for the other side's touches, on the build that has them.
        partial void LocalOwnTouch(List<string> checks);
    }
}
#endif
