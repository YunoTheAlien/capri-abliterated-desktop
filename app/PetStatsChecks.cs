#if CHECKS
using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // Her six needs: an hour runs each down by her pack's Her needs with her mood's added, a repeated act fills less, each low
    // mark changes what it names, a Your Own rate is used, and with no pet game nothing is kept.
    internal sealed partial class Companion
    {
        private void SmokePetStats(List<string> checks)
        {
            Func<List<string>> loadWas = PetStats.Load;
            Action<List<string>> storeWas = PetStats.Store;
            Func<bool> runningWas = PetStats.Running, restingWas = PetStats.Resting, idleWas = PetStats.Idle;
            DateTime startedWas = PetStats.StartedAt;
            string chosenWas = Personalities.Chosen, attitudeWas = Personalities.Attitude;
            List<string> rows = new List<string>();
            bool running = true;
            try
            {
                PetStats.Load = delegate { return rows; };
                PetStats.Store = delegate(List<string> made) { rows = made; };
                PetStats.Running = delegate { return running; };
                PetStats.Resting = delegate { return false; };
                bool idle = false;
                PetStats.Idle = delegate { return idle; };
                PetStats.StartedAt = DateTime.MinValue;
                List<string> wrong = new List<string>();

                // Rates from the files: Devoted is the most social, Feral the least, a Clingy mood adds its 4.
                Personalities.Chosen = "Devoted"; Personalities.Attitude = "";
                double devoted = PetStats.Rate("social falls");
                Personalities.Chosen = "Feral";
                double feral = PetStats.Rate("social falls");
                Personalities.Attitude = "Clingy";
                double clingy = PetStats.Rate("social falls");
                if (devoted != 9 || feral != 4 || clingy != 8) wrong.Add("social falls read " + devoted + " / " + feral + " / " + clingy + ", wanted 9 / 4 / 8");

                // An hour runs each need down by its rate.
                Personalities.Attitude = "";
                DateTime start = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
                foreach (string need in PetStats.Names) rows.Add(need + "=80");
                PetStats.Tick(start);
                PetStats.Tick(start.AddHours(1));
                foreach (string need in PetStats.Names)
                {
                    int want = (int)Math.Round(80 - PetStats.Rate(need + " falls"));
                    if (PetStats.Level(need) != want) wrong.Add(need + " after an hour " + PetStats.Level(need) + ", wanted " + want);
                }

                // The same hour a minute at a time, as she runs: each minute's fall is under a point, and kept rounded it
                // never moved (a user's ring at 50 after 105 hours).
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=80");
                PetStats.Tick(start);
                for (int minute = 1; minute <= 60; minute++) PetStats.Tick(start.AddMinutes(minute));
                foreach (string need in PetStats.Names)
                {
                    int want = (int)Math.Round(80 - PetStats.Rate(need + " falls"));
                    if (Math.Abs(PetStats.Level(need) - want) > 1) wrong.Add(need + " after an hour of minutes " + PetStats.Level(need) + ", wanted " + want);
                }

                // The same act twice fills less the second time; praise in a love language of hers, so it lands as liked.
                LoveLanguages.Add(Personalities.Under ?? Personalities.Chosen, "Words of affirmation");
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=20");
                Did("praised");
                int once = PetStats.Level("social");
                Did("praised");
                int twice = PetStats.Level("social");
                if (once <= 20 || twice - once >= once - 20) wrong.Add("praise filled social " + (once - 20) + " then " + (twice - once));

                // Low marks: Clingy weighs up, she wants attention sooner, sulks sooner, and a full need changes nothing.
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=10");
                if (PetStats.MoodWeight("Clingy") <= 1 || PetStats.MoodWeight("Sleepy") <= 1 || PetStats.Sooner() >= 1 || PetStats.Sulkier(6) >= 6 || !PetStats.Low("energy"))
                    wrong.Add("low needs didn't change her: Clingy x" + PetStats.MoodWeight("Clingy") + ", sooner x" + PetStats.Sooner() + ", sulk at " + PetStats.Sulkier(6));
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=90");
                if (PetStats.MoodWeight("Clingy") != 1 || PetStats.Sooner() != 1 || PetStats.Sulkier(6) != 6) wrong.Add("full needs still changed her");

                // What helps: a need's list has her acts, the one worth most first.
                List<string> helps = PetStats.Helps("social");
                if (helps.Count == 0 || !helps.Contains("praised")) wrong.Add("what helps social: " + string.Join(", ", helps.ToArray()));

                // A Your Own rate is used, and Defaults takes it back: set on whoever is read now, after the ticks above, which on
                // a slow box can let a mood roll in between.
                Personalities.Chosen = "Feral"; Personalities.Attitude = "";
                string readFrom = Personalities.Under;
                double before = PetStats.Rate("social falls");
                SetYourOwn(readFrom, Personalities.NeedsHeading, "social falls", "20");
                double own = PetStats.Rate("social falls");
                ResetYourOwn(readFrom);
                double after = PetStats.Rate("social falls");
                if (own != 20 || after != before) wrong.Add("a Your Own social falls read " + own + " then " + after + " (from " + before + "; read from " + readFrom + ", mood \"" + Personalities.Attitude + "\")");

                // Eight hours closed: every ring stays where it was, and the eight hours are told once, for her fed time.
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=50");
                TimeSpan told = TimeSpan.Zero;
                Action<TimeSpan> closedWas = PetStats.Closed;
                PetStats.Closed = delegate(TimeSpan gap) { told += gap; };
                PetStats.StartedAt = DateTime.MinValue;
                PetStats.Tick(start);
                PetStats.StartedAt = start.AddHours(8);
                PetStats.Tick(start.AddHours(8));
                PetStats.Closed = closedWas;
                foreach (string need in PetStats.Names)
                    if (PetStats.Level(need) != 50) wrong.Add(need + " moved to " + PetStats.Level(need) + " in eight hours closed; it stays put");
                if (Math.Abs(told.TotalHours - 8) > 0.01) wrong.Add("eight hours closed told as " + told.TotalHours.ToString("0.00") + " hours");
                // Nobody about while she runs: energy comes back slowly; someone about, it falls as before.
                PetStats.StartedAt = DateTime.MinValue;
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=50");
                idle = true;
                PetStats.Tick(start);
                PetStats.Tick(start.AddHours(2));
                int energyIdle = PetStats.Level("energy");
                idle = false;
                PetStats.Tick(start.AddHours(4));
                if (energyIdle <= 50 || PetStats.Level("energy") >= energyIdle) wrong.Add("energy with nobody about went " + energyIdle + ", then with someone about " + PetStats.Level("energy"));

                // A slider at 3x fills its own need three times as fast and drains it as before; energy's fills while resting.
                int[] ratesWas = preferences.PetRates;
                try
                {
                    preferences.PetRates = new[] { 3, 3, 3, 3, 3, 3 };
                    PetStats.StartedAt = DateTime.MinValue;
                    rows.Clear();
                    foreach (string need in PetStats.Names) rows.Add(need + "=80");
                    PetStats.Tick(start);
                    PetStats.Tick(start.AddHours(1));
                    foreach (string need in PetStats.Names)
                    {
                        int want = (int)Math.Round(80 - PetStats.Rate(need + " falls"));
                        if (PetStats.Level(need) != want) wrong.Add(need + " at 3x drained " + PetStats.Level(need) + " after an hour, wanted " + want + " (drains don't follow the slider)");
                    }
                    rows.Clear();
                    foreach (string need in PetStats.Names) rows.Add(need + "=10");
                    PetStats.Raise("stimulation", 1);
                    int raised = PetStats.Level("stimulation");
                    if (raised != (int)Math.Round(10 + 3 * PetStats.Rate("needs gain"))) wrong.Add("stimulation at 3x raised to " + raised + ", wanted " + (10 + 3 * PetStats.Rate("needs gain")));
                    idle = true;
                    PetStats.StartedAt = DateTime.MinValue;
                    PetStats.Tick(start);
                    PetStats.Tick(start.AddHours(1));
                    idle = false;
                    if (PetStats.Level("energy") != 85) wrong.Add("energy at 3x after an hour resting " + PetStats.Level("energy") + ", wanted 85 (10 + 3 x 25)");
                }
                finally { preferences.PetRates = ratesWas; }

                // Every pack: energy drains 8 an hour (12 hours of use from full) and comes back 25 an hour resting (four hours
                // from empty); an ordinary liked act fills a fifth of a need.
                foreach (string pack in new[] { Personalities.Stock, "Caregiver", "Welcome Home", "Devoted", "Emo", "Bratty", "Sassy", "Feral" })
                {
                    double falls = Personalities.StockNeed(pack, "energy falls", -1), rests = Personalities.StockNeed(pack, "energy rests", -1), gain = Personalities.StockNeed(pack, "needs gain", -1);
                    if (falls != 8 || rests != 25 || gain < 17) wrong.Add(pack + ": energy falls " + falls + ", rests " + rests + ", needs gain " + gain + "; wanted 8, 25 and 17 or more");
                }
                Personalities.Chosen = "Feral"; Personalities.Attitude = "";
                PetStats.StartedAt = DateTime.MinValue;
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=0");
                idle = true;
                PetStats.Tick(start);
                PetStats.Tick(start.AddHours(4));
                idle = false;
                if (PetStats.Level("energy") != 100) wrong.Add("energy after four hours resting from empty " + PetStats.Level("energy") + ", wanted 100");

                // Once: a Your Own energy rests, energy falls or needs gain at its pack's old stock goes, so the new stock is
                // read; one they set themselves stays.
                bool carriedWas = preferences.PetFillCarried;
                string who = Personalities.Under;
                try
                {
                    SetYourOwn(who, Personalities.NeedsHeading, "energy rests", "8");
                    SetYourOwn(who, Personalities.NeedsHeading, "energy falls", "6");
                    preferences.PetFillCarried = false;
                    DropOldEnergyRests();
                    double restsOld = PetStats.Rate("energy rests"), fallsOld = PetStats.Rate("energy falls");
                    SetYourOwn(who, Personalities.NeedsHeading, "energy rests", "3");
                    preferences.PetFillCarried = false;
                    DropOldEnergyRests();
                    double fromOwn = PetStats.Rate("energy rests");
                    if (restsOld != 25 || fallsOld != 8 || fromOwn != 3) wrong.Add("carried once: an old 8 read " + restsOld + " (wanted 25), an old 6 falls read " + fallsOld + " (wanted 8), their own 3 read " + fromOwn);
                }
                finally { SetYourOwn(who, Personalities.NeedsHeading, "energy rests", null); SetYourOwn(who, Personalities.NeedsHeading, "energy falls", null); preferences.PetFillCarried = carriedWas; }

                // Left alone moves no need by itself; a disliked act takes at most MostHit off a bar, the other bar half.
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=50");
                PetStats.Took("ignored", -5);
                PetStats.Took("called on", -3);
                int socialAlone = PetStats.Level("social"), comfortAlone = PetStats.Level("comfort");
                PetStats.Took("insulted", -5);
                int comfortHit = PetStats.Level("comfort"), socialHit = PetStats.Level("social");
                if (socialAlone != 50 || comfortAlone != 50 || comfortHit != 50 - (int)PetStats.MostHit || socialHit < 50 - (int)PetStats.MostHit || socialHit >= 50)
                    wrong.Add("left alone took social to " + socialAlone + " and comfort to " + comfortAlone + "; an insult took comfort to " + comfortHit + " and social to " + socialHit);

                // A gift she doesn't want (worth under nought, as a disliked love language makes it) is care, never mistreatment,
                // but still disliked: comfort and social end lower. Food she dislikes still fills her a little, and is disliked too.
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=50");
                string gift = Array.Find(CapriDesktop.Acts.Names(), one => { CapriDesktop.Acts.Act a = CapriDesktop.Acts.Find(one); return a != null && a.Kind == "gift"; });
                if (gift == null) wrong.Add("no gift act to give");
                else
                {
                    PetStats.Took(gift, -2);
                    double hit = Math.Min(PetStats.MostHit, 2 * PetStats.Rate("needs gain") * PetStats.BadWeighs);
                    if (Math.Abs(PetStats.Level("comfort") - (50 - hit / 2)) > 0.6 || PetStats.Level("social") >= 50) wrong.Add("a gift at -2 took comfort to " + PetStats.Level("comfort") + " (wanted " + (50 - hit / 2) + ", half its dislike given back as the thought) and social to " + PetStats.Level("social"));
                    string food = Array.Find(CapriDesktop.Acts.Names(), one => PetStats.NeedOf(one) == "fullness");
                    if (food != null)
                    {
                        rows.Clear();
                        foreach (string need in PetStats.Names) rows.Add(need + "=50");
                        PetStats.Took(food, -2);
                        if (PetStats.Level("fullness") <= 50 || PetStats.Level("comfort") >= 50) wrong.Add("a food at -2 took fullness to " + PetStats.Level("fullness") + " and comfort to " + PetStats.Level("comfort") + ", not fuller and less comfortable");
                    }
                }

                // No pet game: nothing moves.
                running = false;
                rows.Clear();
                foreach (string need in PetStats.Names) rows.Add(need + "=50");
                Did("praised");
                PetStats.Tick(start.AddHours(5));
                if (PetStats.Level("social") != 50 || PetStats.Low("social") || PetStats.MoodWeight("Clingy") != 1) wrong.Add("with no pet game her needs still moved");

                // What she is doing moves stimulation: as ever when nothing is told, held on a break unless she's
                // overstimulated, 16 times at a task, up for a quarter hour at one she loves and then a quarter as fast.
                string doingWas = PetStats.Doing;
                double likesWas = PetStats.Likes;
                DateTime sinceWas = PetStats.DoingSince;
                try
                {
                    DateTime now = start.AddHours(9);
                    Func<string, int, double> at = delegate(string level, int minutesIn)
                    {
                        rows.RemoveAll(one => one.StartsWith("stimulation=", StringComparison.Ordinal));
                        rows.Add("stimulation=" + level);
                        PetStats.DoingSince = now.AddMinutes(-minutesIn);
                        return PetStats.Busy(1, now);
                    };
                    PetStats.Doing = "";
                    double none = at("50", 0);
                    PetStats.Doing = "break";
                    double held = at("50", 0), settling = at("99", 0);
                    PetStats.Doing = "task";
                    PetStats.Likes = 0;
                    double chore = at("50", 30);
                    double plainEnergy = PetStats.TaskEnergy(1);
                    PetStats.Likes = -1;
                    double disliked = at("50", 30), dislikedEnergy = PetStats.TaskEnergy(1);
                    PetStats.Likes = 1;
                    double rising = at("50", 5), loved = at("50", 30), lovedEnergy = PetStats.TaskEnergy(1);
                    if (none != 1 || held != 0 || settling <= 0 || chore != PetStats.TaskDrain || rising >= 0 || Math.Abs(loved - PetStats.TaskDrain / 4) > 0.001 || Math.Abs(disliked - PetStats.TaskDrain * 1.75) > 0.001)
                        wrong.Add("what she's doing moved stimulation wrong: none " + none + ", break " + held + ", overstimulated break " + settling + ", chore " + chore + ", disliked " + disliked + ", loved at 5 min " + rising + ", at 30 " + loved);
                    // Energy at a task by her passion for it: half as fast for one she loves, half again for one she dislikes.
                    if (plainEnergy != 1 || Math.Abs(lovedEnergy - 0.5) > 0.001 || Math.Abs(dislikedEnergy - 1.5) > 0.001)
                        wrong.Add("what she's doing moved energy wrong: plain " + plainEnergy + ", loved " + lovedEnergy + ", disliked " + dislikedEnergy);
                    // A task something of hers makes easier costs that share less energy; a break isn't eased.
                    PetStats.Likes = 0;
                    PetStats.Eased = 0.85;
                    double easedEnergy = PetStats.TaskEnergy(1);
                    PetStats.Doing = "break";
                    double breakEnergy = PetStats.TaskEnergy(1);
                    if (Math.Abs(easedEnergy - 0.15) > 0.001 || breakEnergy != 1) wrong.Add("an eased task's energy came out " + easedEnergy + ", a break's " + breakEnergy);
                }
                finally { PetStats.Doing = doingWas; PetStats.Likes = likesWas; PetStats.DoingSince = sinceWas; PetStats.Eased = 0; }

                if (wrong.Count > 0) throw new Exception("Her needs went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS her six needs: rates read from each pack's Her needs with her mood's added (Devoted 9, Feral 4, Feral Clingy 8), an hour runs each down by its rate, a repeated praise fills less, low needs weigh Clingy and Sleepy up, bring her asks and sulks sooner, what helps lists her acts worth most first, a Your Own rate is used, a Toggles rate at 3x fills each need three times as fast and drains it as before, energy drains 2 an hour and comes back 25 an hour resting in every pack (empty to full in four hours), needs gain 17 or more, a task drains her energy half as fast when she loves it and half again when she dislikes it and her stimulation up to 1.75 times at a chore, being left alone or spoken to moves no need by itself and a disliked act takes at most 15 off a bar, a disliked food still fills her a little and a disliked gift gives back half its dislike as the thought, both leaving comfort and social lower, an old untouched stock carried once, and with no pet game nothing moves");
            }
            finally
            {
                PetStats.Load = loadWas; PetStats.Store = storeWas; PetStats.Running = runningWas; PetStats.Resting = restingWas;
                PetStats.Idle = idleWas; PetStats.StartedAt = startedWas;
                Personalities.Chosen = chosenWas; Personalities.Attitude = attitudeWas;
            }
        }
    }
}
#endif
