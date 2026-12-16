using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    // Her side of a pet game, which is a mod (tamagotchi, laid in off). With one running she gets hungry and it
    // prices her food; without one, Feed is a free kindness like a headpat and nothing is kept.
    internal sealed partial class Companion
    {
        internal const string TamagotchiMod = "tamagotchi";

        private ToolStripMenuItem tamagotchiItem, pointsLine, nuggiesItem;
        private ToolStripSeparator pointsRule;
        private int feedsSinceNudge;
        // For the checks: a pet game without a mod.
        private ICapriPet petStandIn;

        // The food only Emo and Bratty are offered, in their own lower case.
        internal const string Nuggies = "chimpken nuggies";

        // The pet game running now, or null.
        private ICapriPet RunningPet { get { return petStandIn ?? (ModList == null ? null : ModList.Pet); } }

        // A question to the pet game; its own fault counts as no answer.
        private T AskPet<T>(Func<ICapriPet, T> ask, T otherwise)
        {
            ICapriPet pet = RunningPet;
            if (pet == null) return otherwise;
            try { return ask(pet); }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); return otherwise; }
        }

        // Her hunger counts only while a pet game runs with its feeding on.
        internal bool HungerOn { get { return AskPet(pet => pet.Feeding, false); } }

        // Feed is in Interactions unless a pet game has turned its feeding off.
        internal bool FeedingOn { get { return RunningPet == null || HungerOn; } }

        // Food in the act list's order of cost, so her menu reads cheapest first.
        private static int FoodCost(string named)
        {
            foreach (Acts.Act food in Acts.Of("food"))
                foreach (Acts.Offer offer in food.Offers) if (offer.Label == named) return offer.Cost;
            return 10;
        }

        // Her hunger nag: her personality's own when it has them (Emo and Bratty ask for nuggies), else the shared lines.
        private string[] HungerPool(bool hungry)
        {
            string[] shared = hungry ? Moments.WornPool(Moments.Hungry, HungryLines) : Moments.WornPool(Moments.Peckish, PeckishLines), hers = null;
            try { hers = Personalities.Lines(hungry ? "hungry" : "peckish", shared); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            return hers != null && hers.Length > 0 ? hers : shared;
        }

        // Nuggies are on the menu only while she is Emo or Bratty underneath.
        private static bool NuggiesFor(string under) { return under == "Emo" || under == "Bratty"; }

        // The price sits in the menu's shortcut column, so every price lines up on the right whatever the name's length.
        private static void Costed(ToolStripMenuItem item, string named, int cost)
        {
            item.Text = named;
            item.ShortcutKeyDisplayString = cost > 0 ? cost.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            item.ShowShortcutKeys = cost > 0;
        }

        // Her right-click menu's Tamagotchi: the pet game's slot, built once, filled as the menu opens.
        private void MakeTamagotchi()
        {
            tamagotchiItem = new ToolStripMenuItem("Tamagotchi");
            pointsLine = new ToolStripMenuItem("");
            pointsRule = new ToolStripSeparator();
            tamagotchiItem.DropDownItems.Add(pointsLine);
            tamagotchiItem.DropDownItems.Add(pointsRule);
            nuggiesItem = new ToolStripMenuItem(Nuggies, null, delegate { FeedPaid("nuggies", Nuggies); }) { Tag = Nuggies };
            feedItem.DropDownItems.Add(nuggiesItem);
            LikeMenu(tamagotchiItem);
            LikeMenu(feedItem);
            List<ToolStripItem> foods = new List<ToolStripItem>();
            foreach (ToolStripItem one in feedItem.DropDownItems) foods.Add(one);
            List<ToolStripItem> sorted = new List<ToolStripItem>(foods);
            sorted.Sort(delegate(ToolStripItem a, ToolStripItem b)
            {
                string x = a.Tag as string, y = b.Tag as string;
                int byCost = (x == null ? int.MaxValue : FoodCost(x)).CompareTo(y == null ? int.MaxValue : FoodCost(y));
                return byCost != 0 ? byCost : foods.IndexOf(a).CompareTo(foods.IndexOf(b));
            });
            feedItem.DropDownItems.Clear();
            foreach (ToolStripItem one in sorted) feedItem.DropDownItems.Add(one);
        }

        // What each food costs, as her menu opens.
        private void ShowTamagotchi()
        {
            if (tamagotchiItem == null || feedItem == null) return;
            bool on = RunningPet != null;
            // Feed is in Interactions either way; a pet game prices it and may name its dishes. Its points come up on the
            // Mainframe strip; its gifts also show as Give gift in Interactions; its Tamagotchi item stays off her menu.
            tamagotchiItem.Visible = false;
            string heading = on ? AskPet(pet => pet.Heading, "") ?? "" : "";
            pointsLine.Visible = pointsRule.Visible = heading.Length > 0;
            pointsLine.Text = heading;
            pointsLine.ForeColor = AskPet(pet => pet.HeadingColour, Neon.Points);
            feedItem.Visible = FeedingOn;
            foreach (ToolStripItem one in feedItem.DropDownItems)
            {
                ToolStripMenuItem food = one as ToolStripMenuItem;
                string named = food == null ? null : food.Tag as string;
                if (named == null) continue;
                Costed(food, named, on ? AskPet(pet => pet.Cost(named), 0) : 0);
                food.Enabled = !on || AskPet(pet => pet.CanPay(named), true);
            }
            nuggiesItem.Visible = NuggiesFor(Personalities.Under);
            Dishes(on);
        }

        // A pet game's dishes (its Meals, API 21) in Feed in place of a snack, a proper meal and something sweet: nuggies first
        // for the personalities that have them, the dishes by price, then a drink and a treat. With none named, as before.
        private readonly List<ToolStripMenuItem> dishItems = new List<ToolStripMenuItem>();
        private static readonly string[] DishesReplace = { "A snack", "A proper meal", "Something sweet" };

        private void Dishes(bool on)
        {
            foreach (ToolStripMenuItem gone in dishItems) feedItem.DropDownItems.Remove(gone);
            dishItems.Clear();
            string[] meals = on ? AskPet(pet => { ICapriPetDishes dishes = pet as ICapriPetDishes; return dishes == null ? null : dishes.Meals; }, null) : null;
            List<string[]> named = new List<string[]>();
            foreach (string meal in meals ?? new string[0])
            {
                string[] parts = (meal ?? "").Split('|');
                int price;
                if (parts.Length == 3 && parts[0].Trim().Length > 0 && int.TryParse(parts[2], out price) && price >= 0) named.Add(new[] { parts[0].Trim(), parts[1].Trim(), price.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
            foreach (ToolStripItem one in feedItem.DropDownItems)
                if (Array.IndexOf(DishesReplace, one.Tag as string) >= 0) one.Visible = named.Count == 0;
            if (named.Count == 0) return;
            named.Sort((a, b) => int.Parse(a[2]).CompareTo(int.Parse(b[2])));
            feedItem.DropDownItems.Remove(nuggiesItem);
            feedItem.DropDownItems.Insert(0, nuggiesItem);
            int at = 1;
            foreach (string[] dish in named)
            {
                string title = dish[0], act = dish[1] == "snack" ? "snack" : "meal";
                ToolStripMenuItem item = new ToolStripMenuItem(title, null, delegate { FeedPaid(act, title); }) { Tag = title };
                Costed(item, title, int.Parse(dish[2]));
                item.Enabled = AskPet(pet => pet.CanPay(title), true);
                feedItem.DropDownItems.Insert(at++, item);
                dishItems.Add(item);
            }
        }

        // Interactions on her menu: Touch (a folder for each place on her), Feed, Give gift while a pet game has gifts,
        // Rest (Sleep or Wake as she is, switching her) and Wash while a pet game has it.
        private ToolStripMenuItem interactionsItem, touchItem, giftItem, restItem, washItem;

        private void MakeInteractions()
        {
            interactionsItem = new ToolStripMenuItem("Interactions");
            touchItem = new ToolStripMenuItem("Touch");
            FillTouch();
            touchItem.DropDownOpening += delegate { TimedFill("touch menu", FillTouch); };
            restItem = new ToolStripMenuItem("Sleep", null, delegate { Nap(!napAsked && !Asleep); });
            washItem = new ToolStripMenuItem("Wash", null, delegate { ToolStripMenuItem pets = PetWash(); if (pets != null) pets.PerformClick(); });
            giftItem = new ToolStripMenuItem("Give gift");
            giftItem.DropDownOpening += delegate { FillGifts(); };
            foreach (ToolStripItem one in new ToolStripItem[] { touchItem, feedItem, giftItem, restItem, washItem }) interactionsItem.DropDownItems.Add(one);
            LikeMenu(giftItem);
        }

        // Give gift's items: the Mainframe Gifts list's own, copied as her menu opens so names, prices and greying match;
        // each pick presses the pet game's item. Hidden with no gifts.
        private void FillGifts()
        {
            Dropped(giftItem);
            ToolStripMenuItem from = PetList("gift");
            if (from != null) foreach (ToolStripItem one in from.DropDownItems) { ToolStripMenuItem gift = one as ToolStripMenuItem; if (gift != null && gift.Available) giftItem.DropDownItems.Add(GiftCopy(gift)); }
            giftItem.Visible = giftItem.DropDownItems.Count > 0;
        }

        private ToolStripMenuItem GiftCopy(ToolStripMenuItem hers)
        {
            ToolStripMenuItem copy = new ToolStripMenuItem(hers.Text, null, hers.HasDropDownItems ? (EventHandler)null : delegate { hers.PerformClick(); });
            copy.Enabled = hers.Enabled;
            copy.ShortcutKeyDisplayString = hers.ShortcutKeyDisplayString;
            copy.ShowShortcutKeys = hers.ShowShortcutKeys;
            copy.ToolTipText = hers.ToolTipText;
            foreach (ToolStripItem inner in hers.DropDownItems) { ToolStripMenuItem sub = inner as ToolStripMenuItem; if (sub != null && sub.Available) copy.DropDownItems.Add(GiftCopy(sub)); }
            if (copy.HasDropDownItems) LikeMenu(copy);
            return copy;
        }

        // Touch's places, made again as it opens so a side switched shows its own; each folder dressed as it is made.
        private void FillTouch()
        {
            Dropped(touchItem);
            using (ToolStripMenuItem list = TouchList())
            {
                ToolStripItem[] made = new ToolStripItem[list.DropDownItems.Count];
                list.DropDownItems.CopyTo(made, 0);
                foreach (ToolStripItem one in made)
                {
                    touchItem.DropDownItems.Add(one);
                    ToolStripMenuItem folder = one as ToolStripMenuItem;
                    if (folder != null) LikeMenu(folder);
                }
            }
        }

        // A refilled list's old items, disposed as they go: each folder's list is a window of its own, held for good if
        // only cleared.
        private static void Dropped(ToolStripMenuItem parent)
        {
            ToolStripItem[] old = new ToolStripItem[parent.DropDownItems.Count];
            parent.DropDownItems.CopyTo(old, 0);
            parent.DropDownItems.Clear();
            foreach (ToolStripItem one in old) one.Dispose();
        }

        // The pet game's Wash her, when it has one.
        private ToolStripMenuItem PetWash()
        {
            if (tamagotchiItem == null || RunningPet == null) return null;
            foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Text == "Wash her" && one.Available) return one as ToolStripMenuItem;
            return null;
        }

        private void ShowInteractions()
        {
            if (interactionsItem == null) return;
            restItem.Text = napAsked || Asleep ? "Wake" : "Sleep";
            washItem.Visible = PetWash() != null;
            FillGifts();
        }

        // Her rest items as her state names them: lie down or sit up, sleep or wake.
        private void RestLabels()
        {
            lieItem.Text = lying ? "Sit up" : "Lie down";
            lieItem.Enabled = lying || (clip == perch && LieWay() != null);
            sleepItem.Text = napAsked || Asleep ? "Wake up" : "Go to sleep";
        }

        // The old Tamagotchi window's lines, now in the food and gift rings' tips: when she was fed; what she was given and
        // her favourite, from the Tamagotchi mod's store. Empty without a pet game.
        internal string PetFacts(string need)
        {
            if (RunningPet == null) return "";
            if (need == "fullness")
            {
                double hours = SinceFed;
                if (hours < 0) return "Not fed yet.";
                return "Fed " + (hours < 1 ? "under an hour" : Math.Round(hours).ToString(System.Globalization.CultureInfo.InvariantCulture) + " h") + " ago.";
            }
            if (need != "comfort" || ModList == null || ModList.PetId != TamagotchiMod) return "";
            ModHost host = Array.Find(LiveHosts(), one => one.Id == TamagotchiMod);
            string gifts = host == null ? "" : ((ICapriHost)host).Store.Get("gifts", "") ?? "";
            List<string> said = new List<string>();
            string favourite = null;
            int bestWorth = 0, bestCount = 0;
            foreach (string part in gifts.Split(';'))
            {
                int colon = part.LastIndexOf(':'), count;
                if (colon <= 0 || !int.TryParse(part.Substring(colon + 1), out count) || count <= 0) continue;
                string act = part.Substring(0, colon);
                said.Add(act + " " + count);
                int worth = Worth(act);
                if (worth > 0 && (worth > bestWorth || worth == bestWorth && count > bestCount)) { favourite = act; bestWorth = worth; bestCount = count; }
            }
            if (said.Count == 0) return "";
            return favourite == null ? "" : "Favourite gift: " + favourite + ".";
        }

        // The pet game's heading, its points, while one runs; empty without.
        internal string PetHeading { get { return RunningPet != null ? AskPet(pet => pet.Heading, "") ?? "" : ""; } }

        // Where a pet game's own items go in her Tamagotchi menu: last, under its points.
        internal int PetItemsAt { get { return tamagotchiItem.DropDownItems.Count; } }

        // A food from her menu: paid to the pet game first when one runs, and free without one.
        private void FeedPaid(string act, string named)
        {
            bool pet = RunningPet != null;
            if (pet && !AskPet(game => game.Pay(named), false)) return;
            Feed(act);
            if (pet) FedForward();
        }

        // Her forwardness, while it is set to drift and a pet game runs, goes up by steps: a step for a gift she likes,
        // and a step every third feed.
        private void ForwardSteps(int steps)
        {
            if (Personalities.SpecialInterestOverride == Personalities.Drifting) Dynamics.NudgeForward(steps);
        }

        private void FedForward()
        {
            if (++feedsSinceNudge < 3) return;
            feedsSinceNudge = 0;
            ForwardSteps(1);
        }

        // Her line for a gift, for a pet game: one she likes from her personality's own and the "likes it" pool in lines.md,
        // one she doesn't from the "dislikes it" pool, since her own lines for a gift are glad ones.
        private string GiftLine(string act, bool liked)
        {
            string[] hers = liked ? Personalities.Lines(act, new string[0]) : new string[0];
            string line = Sayings.For(act, liked, hers) ?? Lines.Pick(hers);
            // A gift is never food, so given while she is hungry it may get the meme for it instead.
            Acts.Act listed = Acts.Find(act);
            if (listed != null && listed.Kind == "gift" && HungerWord == "hungry") line = MemeInContext("you give her a gift while hungry") ?? line;
            return line;
        }

        // A mod's act as it lands: a gift she likes, from a pet game, nudges her forwardness a step.
        internal void PetGave(string act)
        {
            Acts.Act listed = Acts.Find(act);
            if (RunningPet == null || listed == null || listed.Kind != "gift" || Worth(act) <= 0) return;
            ForwardSteps(1);
        }

        // Once, from settings that held the built-in game: its points, gifts and parts go to the mod's own store, the mod
        // is turned on if the game was, and the old settings are cleared. A value the store already has is kept.
        private void MovePetGame(string data)
        {
            Preferences was = preferences;
            if (!was.TamagotchiPlugin && was.Points <= 0 && string.IsNullOrEmpty(was.Gifts) && !was.NoFeeding && !was.NoPoints && !was.NoGifts) return;
            try
            {
                string folder = Path.Combine(Mods.HomeIn(Path.Combine(data, "mods"), TamagotchiMod), TamagotchiMod + "-data");
                Directory.CreateDirectory(folder);
                ModStore store = new ModStore(delegate { return folder; }, TamagotchiMod);
                if (was.Points > 0 && store.Get("points") == null) store.Set("points", (double)Math.Min(999, was.Points));
                if (!string.IsNullOrEmpty(was.Gifts) && store.Get("gifts") == null) store.Set("gifts", was.Gifts);
                if (was.NoFeeding && store.Get("no feeding") == null) store.Set("no feeding", true);
                if (was.NoPoints && store.Get("no points") == null) store.Set("no points", true);
                if (was.NoGifts && store.Get("no gifts") == null) store.Set("no gifts", true);
                if (was.TamagotchiPlugin) Mods.TurnOnLaid(data, TamagotchiMod);
                Brain.Log("pet", -1, "Her Tamagotchi moved into its mod: " + was.Points + " points, gifts " + (was.Gifts ?? "none") + (was.TamagotchiPlugin ? ", turned on." : ", left off."));
                was.TamagotchiPlugin = was.NoFeeding = was.NoPoints = was.NoGifts = false;
                was.Points = 0;
                was.Gifts = null;
                SavePreferences();
            }
            catch (IOException caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
        }

        // ---------- Checks ----------

#if CHECKS
        // A pet game for the checks: food at its act list's price from 50 points, feeding on or off.
        private sealed class StandInPet : ICapriPet, ICapriPetDishes
        {
            // Its dishes for Feed, "name|size|price"; none by default, as a pet game with no cookbook.
            internal string[] Named;
            public string[] Meals { get { return Named; } }
            internal int Left = 50;
            internal bool Fed = true;
            public string Heading { get { return "Points: " + Left; } }
            public Color HeadingColour { get { return Color.Gold; } }
            public int Cost(string food)
            {
                foreach (string one in Named ?? new string[0]) { string[] parts = one.Split('|'); if (parts[0] == food) return int.Parse(parts[2]); }
                return FoodCost(food);
            }
            public bool Pay(string food) { if (!CanPay(food)) return false; Left -= Cost(food); return true; }
            public bool CanPay(string food) { return Left >= Cost(food); }
            public bool Feeding { get { return Fed; } }
        }

        // With no pet game a day passes and nothing of hunger shows: no nag, no plain worth added, a plain label, Feed
        // free and no fed time kept. With one, all of it comes back and food is paid to it.
        private void SmokePetOff(List<string> checks)
        {
            long fedWas = preferences.FedAt, treatedWas = preferences.TreatedAt;
            ICapriPet standInWas = petStandIn;
            try
            {
                petStandIn = null;
                if (ModList != null && ModList.Pet != null) throw new Exception("A pet game mod was running before the pet game check.");
                preferences.FedAt = SimTime.UtcNow.AddHours(-30).Ticks;
                // Asked fresh: an ask from a check before isn't this one's.
                preferences.HungerAskedAt = 0;
                hungerSaidAt = -1;
                ShowTamagotchi();
                ShowFeedMenu();
                int add;
                string nag = HungerLine(clock.Elapsed.TotalSeconds, false), worth = Hunger("snack", out add);
                ShowInteractions();
                bool label = feedItem.Text == "Feed", onMenu = feedItem.Owner == interactionsItem.DropDown && feedItem.Available && menu.Items.IndexOf(interactionsItem) >= 0 && !washItem.Available;
                ToolStripMenuItem snack = null;
                foreach (ToolStripItem one in feedItem.DropDownItems) if ((one.Tag as string) == "A snack") snack = one as ToolStripMenuItem;
                bool free = snack != null && snack.ShortcutKeyDisplayString == null && snack.Enabled;
                preferences.FedAt = 0;
                FeedPaid("snack", "A snack");
                bool kept = preferences.FedAt != 0;
                Func<bool> petRow = delegate
                {
                    if (mainframe == null) return false;
                    mainframe.OpenWorkApps();
                    bool shown = mainframe.WorkRowsShown.Contains(Working.Pet);
                    mainframe.CloseWorkApps();
                    return shown;
                };
                bool rowGone = !petRow();
                if (nag != null || worth != null || add != 0 || !label || !onMenu || !free || kept || !rowGone)
                    throw new Exception("With no pet game, hunger still showed: a nag " + (nag ?? "none") + ", worth " + (worth ?? "none") + " +" + add + ", label " + feedItem.Text + ", Feed under Interactions " + onMenu + ", free " + free
                        + ", fed time kept " + kept + ", While working's Tamagotchi row gone " + rowGone);
                checks.Add("PASS with no pet game, a day without food brings no hunger: no nag, nothing added to a food's worth, a plain Feed under Interactions, free, no fed time kept and no Tamagotchi row in While working");

                StandInPet pet = new StandInPet();
                petStandIn = pet;
                preferences.FedAt = SimTime.UtcNow.AddHours(-30).Ticks;
                // Asked fresh: an ask from a check before isn't this one's.
                preferences.HungerAskedAt = 0;
                hungerSaidAt = -1;
                ShowTamagotchi();
                ShowFeedMenu();
                nag = HungerLine(clock.Elapsed.TotalSeconds, false);
                worth = Hunger("snack", out add);
                bool hungryLabel = feedItem.Text == "Feed (hungry)", underIt = feedItem.Owner == interactionsItem.DropDown && pointsLine.Text == "Points: 50" && pointsLine.Available;
                bool priced = snack != null && snack.ShortcutKeyDisplayString == FoodCost("A snack").ToString(System.Globalization.CultureInfo.InvariantCulture);
                FeedPaid("snack", "A snack");
                bool paid = pet.Left == 50 - FoodCost("A snack") && preferences.FedAt > 0;
                pet.Left = 0;
                ShowTamagotchi();
                bool greyed = !snack.Enabled;
                long fedThen = preferences.FedAt;
                FeedPaid("snack", "A snack");
                bool refused = greyed && preferences.FedAt == fedThen;
                bool rowBack = mainframe == null || petRow();
                pet.Fed = false;
                ShowTamagotchi();
                bool feedingOff = !feedItem.Available && !HungerOn;
                if (nag == null || worth != "hungry" || add != 2 || !hungryLabel || !underIt || !priced || !paid || !refused || !feedingOff || !rowBack)
                    throw new Exception("With a pet game, hunger didn't come back: a nag " + (nag ?? "none") + ", worth " + (worth ?? "none") + " +" + add + ", label " + feedItem.Text + ", under Tamagotchi with its heading " + underIt
                        + ", priced " + priced + ", paid " + paid + ", greyed and refused when short " + refused + ", its feeding off hides Feed " + feedingOff + ", While working's row back " + rowBack);
                checks.Add("PASS with a pet game, hunger comes back: her nag, a hungry food worth 2 more and Feed (hungry), under Interactions; food is priced and paid to it, greyed and refused when it can't be, While working's Tamagotchi row is back, and its Feeding off hides Feed");
                // Its dishes: nuggies first where she has them, the dishes by price in place of a snack, a meal and something
                // sweet, then a drink and a treat; one fed paid at its price; none named, today's foods back.
                pet.Fed = true;
                pet.Left = 50;
                pet.Named = new[] { "Beef tacos|big meal|19", "Cheese toastie|snack|10" };
                ShowTamagotchi();
                List<string> shownFoods = new List<string>();
                foreach (ToolStripItem one in feedItem.DropDownItems) if (one.Available && one != nuggiesItem) shownFoods.Add(one.Text + " " + ((ToolStripMenuItem)one).ShortcutKeyDisplayString);
                bool nuggiesFirst = feedItem.DropDownItems.IndexOf(nuggiesItem) == 0;
                ToolStripMenuItem toastie = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.Cast<ToolStripItem>(feedItem.DropDownItems), one => one.Text == "Cheese toastie") as ToolStripMenuItem;
                if (toastie != null) toastie.PerformClick();
                bool dishPaid = pet.Left == 40;
                pet.Named = null;
                ShowTamagotchi();
                bool snackBack = false, toastieGone = true;
                foreach (ToolStripItem one in feedItem.DropDownItems) { if ((one.Tag as string) == "A snack" && one.Available) snackBack = true; if (one.Text == "Cheese toastie") toastieGone = false; }
                bool stockBack = snackBack && toastieGone;
                if (string.Join(", ", shownFoods.ToArray()) != "Cheese toastie 10, Beef tacos 19, Something to drink 10, A treat 20" || !nuggiesFirst || !dishPaid || !stockBack)
                    throw new Exception("A pet game's dishes in Feed: " + string.Join(", ", shownFoods.ToArray()) + ", nuggies first " + nuggiesFirst + ", paid " + dishPaid + ", today's back after " + stockBack);
                checks.Add("PASS a pet game's dishes in Feed: nuggies first, its dishes by price in place of a snack, a meal and something sweet, then a drink and a treat; one fed is paid at its price; with none named today's foods come back");
            }
            finally
            {
                petStandIn = standInWas;
                preferences.FedAt = fedWas;
                preferences.TreatedAt = treatedWas;
                hungerSaidAt = -1;
                ShowTamagotchi();
                ShowFeedMenu();
                SavePreferences();
                ownLines.Clear();
                for (int i = 0; i < 100 && LineBusy; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                ownLines.Clear();
                heard = "";
            }
        }
#endif

        // Hungry as Emo and as Bratty, her nag comes from her own lines and some ask for nuggies; as Caregiver it is the
        // shared lines, none about nuggies. Null when right. Asked with no mood on, as a mood's own hunger lines speak first.
        private string HungerAsks()
        {
            string moodWas = Personalities.Attitude;
            Personalities.Attitude = "";
            try { return HungerAsksPlain(); }
            finally { Personalities.Attitude = moodWas; }
        }

        private string HungerAsksPlain()
        {
            foreach (string named in new[] { "Emo", "Bratty", "Caregiver" })
            {
                Personalities.Chosen = named;
                bool own = named != "Caregiver";
                foreach (bool hungry in new[] { false, true })
                {
                    string[] pool = HungerPool(hungry), shared = hungry ? HungryLines : PeckishLines;
                    bool nuggies = false;
                    foreach (string line in pool) if (line.IndexOf("nuggie", StringComparison.OrdinalIgnoreCase) >= 0) nuggies = true;
                    if (own && (pool == shared || !nuggies)) return named + " " + (hungry ? "hungry" : "peckish") + " lines aren't her own nuggies asks: " + string.Join(" / ", pool);
                    if (!own && nuggies) return named + " asked for nuggies: " + string.Join(" / ", pool);
                }
                preferences.FedAt = SimTime.UtcNow.AddHours(-8).Ticks;
                // Each personality asked fresh: the last one's ask, a moment ago, would count toward her three hours.
                preferences.HungerAskedAt = 0;
                hungerSaidAt = -1;
                string said = HungerLine(clock.Elapsed.TotalSeconds, false);
                if (said == null) return named + " said nothing when hungry";
                if (own)
                {
                    bool hers = false;
                    foreach (string line in HungerPool(true))
                        if (said.IndexOf(line.Trim().TrimEnd('.', '!', '?').Substring(0, Math.Min(12, line.Trim().Length)), StringComparison.OrdinalIgnoreCase) >= 0) hers = true;
                    if (!hers) return named + " said a hunger line not her own: " + said;
                }
            }
            return null;
        }

        // Nuggies only for Emo and Bratty, every pack's gift sections and nuggies lines, and her hunger asks, with a pet
        // game running; peckish while switching between work and anything else, she asks once.
#if CHECKS
        private void SmokeTamagotchi(List<string> checks)
        {
            long fedWas = preferences.FedAt, treatedWas = preferences.TreatedAt;
            string chosenWas = Personalities.Chosen;
            ICapriPet standInWas = petStandIn;
            // Hunger here is by the clock throughout: the fullness ring, filled by the feeds checked on the way, is fed
            // whatever the clock says, and that rule has its own check.
            Func<bool> ringHeld = PetStats.Running;
            try
            {
                PetStats.Running = delegate { return false; };
                petStandIn = new StandInPet { Left = 500 };
                Personalities.Chosen = "Emo";
                ShowTamagotchi();
                bool emo = nuggiesItem.Available;
                Personalities.Chosen = "Caregiver";
                ShowTamagotchi();
                bool caregiver = nuggiesItem.Available;
                Personalities.Chosen = "Bratty";
                ShowTamagotchi();
                bool bratty = nuggiesItem.Available;
                preferences.FedAt = 0;
                FeedPaid("nuggies", Nuggies);
                bool fed = preferences.FedAt > 0 && ((StandInPet)petStandIn).Left == 500 - FoodCost(Nuggies);
                if (!emo || caregiver || !bratty || !fed)
                    throw new Exception("Nuggies went wrong: Emo " + emo + ", Caregiver " + caregiver + ", Bratty " + bratty + ", fed and paid " + fed);
                string packs = Personalities.GiftSections();
                if (packs != null) throw new Exception(packs);
                // Hunger by the clock: the nuggies just fed filled her fullness ring, and a full ring is fed whatever the
                // clock says (that rule has its own check).
                Func<bool> ringWas = PetStats.Running;
                PetStats.Running = delegate { return false; };
                string asks;
                try { asks = HungerAsks(); }
                finally { PetStats.Running = ringWas; }
                if (asks != null) throw new Exception(asks);
                bool attached;
                string second = Personalities.SecondSideNuggies(out attached);
                if (second != null) throw new Exception(second);
                string shared = Sayings.Text;
                if (shared.IndexOf(Personalities.OtherSpelling, StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("lines.md spells it " + Personalities.OtherSpelling);
                foreach (string pool in new[] { "## trinket likes it", "## flowers likes it", "## plushie likes it", "## gift likes it", "## gift remembered" })
                    if (shared.IndexOf(pool, StringComparison.Ordinal) < 0) throw new Exception("lines.md has no " + pool);
                checks.Add("PASS chimpken nuggies are on Feed only while she is Emo or Bratty, and feed her paid to the pet game; every pack ships its gift sections and likes, Emo and Bratty their nuggies, and lines.md the shared gift pools");
                checks.Add("PASS Emo and Bratty ask for nuggies when hungry, in their own peckish and hungry lines, and joke about stolen nuggies; the villain origin line is under their nuggies; chimpken is the only spelling in any pack or lines.md; Caregiver keeps the shared hunger lines");
                checks.Add(attached ? "PASS Emo and Bratty on the second side keep every nuggies line, in their own copies there, all spelled chimpken"
                    : "LIMIT Emo and Bratty on the second side: nothing attached in this build to check against");

                // Peckish and switching between work and anything else: one ask, not one per switch. A feed starts over.
                double at = clock.Elapsed.TotalSeconds;
                preferences.FedAt = SimTime.UtcNow.AddHours(-4).Ticks;
                // By the clock, and fresh: the ring set aside as above, and the asks just checked not counted.
                preferences.HungerAskedAt = 0;
                hungerSaidAt = -1;
                bool first, afterFeed;
                int again = 0;
                PetStats.Running = delegate { return false; };
                try
                {
                    first = HungerLine(at, false) != null;
                    for (int flip = 1; flip <= 12; flip++) if (HungerLine(at + flip * 15, flip % 2 == 1) != null) again++;
                    // A feed, as one lands: her ask before it no longer counts.
                    preferences.FedAt = SimTime.UtcNow.AddHours(-4).AddSeconds(1).Ticks;
                    preferences.HungerAskedAt = 0;
                    afterFeed = HungerLine(at + 200, false) != null;
                }
                finally { PetStats.Running = ringWas; }
                if (!first || again != 0 || !afterFeed)
                    throw new Exception("Her hunger ask didn't hold across work switches: first " + first + ", asked again " + again + " times in 12 switches, after a feed " + afterFeed);
                checks.Add("PASS peckish while switching between work and anything else, she asks once, not once per switch; only a feed lets her ask again before three hours");
                SmokePetOff(checks);
            }
            finally
            {
                PetStats.Running = ringHeld;
                petStandIn = standInWas;
                Personalities.Chosen = chosenWas;
                preferences.FedAt = fedWas;
                preferences.TreatedAt = treatedWas;
                hungerSaidAt = -1;
                ShowTamagotchi();
                SavePreferences();
                ownLines.Clear();
                for (int i = 0; i < 100 && LineBusy; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                ownLines.Clear();
                if (talkState != TalkState.Off) CloseTalk();
                heard = "";
            }
        }
#endif
    }
}
