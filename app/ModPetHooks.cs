using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    // API 9: a pet game as a mod. She keeps feeding and hunger and tells it each feed; it prices her food, fills her
    // Tamagotchi menu and opens its own window. What it adds goes when it stops.
    internal sealed partial class Companion
    {
        // Each feed as it lands, to the mods listening.
        private void ModsFed(string act)
        {
            if (!ModsListen(host => host.fed != null)) return;
            Post(delegate { ModsFire(delegate(ModHost host) { if (host.fed != null) host.fed(act); }); });
        }

        // Her needs moved, to the mods listening.
        private void ModsStats()
        {
            if (!ModsListen(host => host.statsChanged != null)) return;
            Post(delegate { ModsFire(delegate(ModHost host) { if (host.statsChanged != null) host.statsChanged(); }); });
        }

        // Hours since she was fed, time at a desk counting for less; -1 when she never has been.
        private double SinceFed
        {
            get
            {
                double fed = Since(preferences.FedAt);
                return fed < 0 ? -1 : fed * Working.Rate(Working.Pet, Working.Now(SimTime.UtcNow));
            }
        }

        // Her ring low with the pet game on, she is at least peckish, and hungry when she was never fed: a ring at 0
        // with no feed on record read as fed and she never cooked.
        private string HungerWord
        {
            get
            {
                double fed = SinceFed;
                if (FullRing) return "fed";
                if (CapriDesktop.PetStats.Running()) return fed < 0 || fed >= 6 ? "hungry" : "peckish";
                return fed >= 6 ? "hungry" : fed >= 3 ? "peckish" : "fed";
            }
        }

        // With the pet game on, her fullness ring is what hunger is: over its low mark she is fed, whatever the clock says.
        private static bool FullRing { get { return CapriDesktop.PetStats.Running() && !CapriDesktop.PetStats.Low("fullness"); } }

        private sealed partial class ModHost : ICapriPetHost
        {
            internal Action<string> fed;
            internal Action statsChanged;
            private ModMenu petMenu;

            ICapriPetHost ICapriHost.Pet { get { return this; } }

            double ICapriPetHost.SinceFed { get { Need("pet"); return capri.FromWindow(() => capri.SinceFed); } }

            string ICapriPetHost.Hunger { get { Need("pet"); return capri.FromWindow(() => capri.HungerWord); } }

            event Action<string> ICapriPetHost.Fed { add { Need("pet"); fed += value; } remove { fed -= value; } }

            int ICapriPetHost.Stat(string need)
            {
                Need("pet");
                if (Array.IndexOf(CapriDesktop.PetStats.Names, need) < 0) throw new ArgumentException(need + " isn't one of her needs.");
                return capri.FromWindow(() => CapriDesktop.PetStats.Level(need));
            }

            event Action ICapriPetHost.StatsChanged { add { Need("pet"); statsChanged += value; } remove { statsChanged -= value; } }

            void ICapriPetHost.Ate(string dish, int fills)
            {
                Need("pet");
                if (string.IsNullOrEmpty(dish) || dish.Length > 80) throw new ArgumentException("A dish is 1 to 80 characters.");
                int filled = Math.Max(1, Math.Min(10, fills));
                capri.FromWindow(() => { capri.AteOwn(dish, filled); return true; });
            }

            void ICapriPetHost.Tended(string need, int fills)
            {
                Need("pet");
                if (need == "fullness" || Array.IndexOf(CapriDesktop.PetStats.Names, need) < 0) throw new ArgumentException(need + " isn't one she tends herself; food is Ate.");
                int filled = Math.Max(-10, Math.Min(10, fills));
                if (filled == 0) return;
                capri.OnWindow(delegate { if (!over) CapriDesktop.PetStats.Raise(need, filled); });
            }

            private bool doingSet;

            void ICapriPetHost.Doing(string what, double likes)
            {
                Need("pet");
                string doing = what == "break" || what == "task" ? what : "";
                double liked = double.IsNaN(likes) ? 0 : Math.Max(-1, Math.Min(1, likes));
                doingSet = true;
                capri.OnWindow(delegate
                {
                    if (over) return;
                    if (doing != CapriDesktop.PetStats.Doing || liked != CapriDesktop.PetStats.Likes) CapriDesktop.PetStats.DoingSince = DateTime.UtcNow;
                    CapriDesktop.PetStats.Doing = doing;
                    CapriDesktop.PetStats.Likes = liked;
                });
            }

            private bool restSet;

            double ICapriPetHost.RestFaster
            {
                get { Need("pet"); return CapriDesktop.PetStats.RestFaster; }
                set { Need("pet"); restSet = true; double to = double.IsNaN(value) ? 1 : Math.Max(1, Math.Min(2, value)); capri.OnWindow(delegate { if (!over) CapriDesktop.PetStats.RestFaster = to; }); }
            }

            ICapriMenu ICapriPetHost.Menu
            {
                get
                {
                    Need("pet");
                    if (petMenu != null) return petMenu;
                    ToolStripMenuItem hers = capri.FromWindow(() => capri.tamagotchiItem);
                    if (hers == null) throw new InvalidOperationException("Her Tamagotchi menu isn't made yet.");
                    petMenu = new ModMenu(this, hers);
                    return petMenu;
                }
            }

            int ICapriActs.Worth(string act)
            {
                Need("mood");
                if (CapriDesktop.Acts.Find(act) == null) throw new ArgumentException(act + " isn't one of her acts.");
                return capri.FromWindow(() => capri.Worth(act));
            }

            string ICapriActs.Line(string act, bool liked)
            {
                Need("mood");
                if (CapriDesktop.Acts.Find(act) == null) throw new ArgumentException(act + " isn't one of her acts.");
                return capri.FromWindow(() => capri.GiftLine(act, liked)) ?? "";
            }

            string ICapriActs.Pool(string heading)
            {
                Need("mood");
                string named = Clean(heading, 60);
                return named.Length == 0 ? "" : Sayings.From(named) ?? "";
            }

            void ICapriUi.ShowOptions()
            {
                if (over) return;
                capri.OnWindow(delegate { if (!over) capri.mainframe.OpenModOptions(id); });
            }

            // Its items in her Tamagotchi menu, and its feed listener.
            private void LetGoPet()
            {
                fed = null;
                if (petMenu != null) petMenu.Clear();
                if (restSet) capri.OnWindow(delegate { CapriDesktop.PetStats.RestFaster = 1; });
                if (doingSet) capri.OnWindow(delegate { CapriDesktop.PetStats.Doing = ""; });
            }
        }

        // API 9 by a test mod: its items and a dressed list in her Tamagotchi menu, a price in its colour, a feed heard,
        // her worth and lines read, its window opened; found as her pet, gone with it, refused without the permission.
#if CHECKS
        private void SmokeModPet(List<string> checks, string output)
        {
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            long fedWas = preferences.FedAt, treatedWas = preferences.TreatedAt;
            Func<string, string, string, string> write = delegate(string id, string permissions, string body)
            {
                string file = System.IO.Path.Combine(output, id + Mods.CodeExtension);
                System.IO.Directory.CreateDirectory(output);
                System.IO.File.WriteAllText(file, "// capri-mod: 1\n// id: " + id + "\n// name: " + id + "\n// version: 1\n// author: Smoke\n// description: A test.\n// requires: api 9\n"
                    + (permissions == null ? "" : "// permissions: " + permissions + "\n") + "using System; using System.IO; using System.Drawing; using System.Windows.Forms; using CapriDesktop;\n" + body);
                return file;
            };
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 120 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                return done();
            };
            try
            {
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                // The mod's items: everything in her Tamagotchi menu that isn't one of hers.
                Func<int> modItems = delegate
                {
                    int count = 0;
                    foreach (ToolStripItem one in tamagotchiItem.DropDownItems)
                        if (one != pointsLine && one != pointsRule && one != feedItem) count++;
                    return count;
                };
                string body = "public class M : ICapriMod, ICapriPet { ICapriHost c; int paid;\n"
                    + "void Mark(string n, string t) { File.WriteAllText(Path.Combine(c.Folder, n), t); }\n"
                    + "public string Heading { get { return \"Points: \" + (50 - paid); } } public Color HeadingColour { get { return Color.Gold; } }\n"
                    + "public int Cost(string food) { return food == \"A snack\" ? 10 : 0; } public bool Pay(string food) { paid += Cost(food); return paid <= 50; } public bool CanPay(string food) { return paid + Cost(food) <= 50; } public bool Feeding { get { return true; } }\n"
                    + "public void Start(ICapriHost h) { c = h; ICapriMenu m = h.Pet.Menu; m.Add(\"Pet window\", () => h.Ui.ShowOptions());\n"
                    + "ICapriMenu inner = m.AddMenu(\"Pet gifts\"); ICapriMenuItem one = inner.Add(\"Pet flowers\", () => Mark(\"given\", \"x\")); one.Note = \"100\"; one.Colour = Color.Gold;\n"
                    + "h.Pet.Fed += f => Mark(\"fed\", f + \" \" + h.Pet.Hunger + \" \" + (h.Pet.SinceFed >= 0));\n"
                    + "h.Ui.SetOptions(\"Pet options\", () => new Panel { Size = new Size(200, 40) });\n"
                    + "Mark(\"acts\", h.Acts.Worth(\"flowers\") + \"|\" + (h.Acts.Line(\"flowers\", true).Length > 0) + \"|\" + (h.Acts.Pool(\"gift remembered\").Length > 0)); }\n"
                    + "public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(write("pet-hooks", "pet, mood", body))) throw new Exception("An API 9 pet mod was refused: " + mainframe.ModStatusText);
                string data = System.IO.Path.Combine(mods.HomeOf("pet-hooks"), "pet-hooks-data");
                Func<string, string> mark = delegate(string n) { string f = System.IO.Path.Combine(data, n); return System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f) : null; };
                Func<string, ToolStripMenuItem> find = delegate(string text)
                {
                    foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Text == text) return one as ToolStripMenuItem;
                    return null;
                };
                Func<ToolStripItem, int> order = delegate(ToolStripItem one) { return tamagotchiItem.DropDownItems.IndexOf(one); };
                until(() => mark("acts") != null && find("Pet gifts") != null && find("Pet gifts").DropDownItems.Count == 1);
                ToolStripMenuItem window = find("Pet window"), inner = find("Pet gifts");
                ToolStripMenuItem flowers = inner == null || inner.DropDownItems.Count == 0 ? null : inner.DropDownItems[0] as ToolStripMenuItem;
                ToolStripDropDownMenu innerDrop = inner == null ? null : inner.DropDown as ToolStripDropDownMenu;
                ShowTamagotchi();
                int line = PetItemsAt;
                bool placed = window != null && inner != null && modItems() == 2
                    && order(window) > order(feedItem) && order(inner) == order(window) + 1 && order(inner) < line;
                bool dressed = innerDrop != null && innerDrop.Renderer == menu.Renderer && innerDrop.BackColor == menu.BackColor;
                bool priced = flowers != null && flowers.ShortcutKeyDisplayString == "100" && flowers.ShowShortcutKeys && flowers.ForeColor.ToArgb() == Color.Gold.ToArgb();
                bool acts = mark("acts") == Worth("flowers") + "|True|True";
                ICapriPet pet = mods.Pet;
                bool found = pet != null && pet.Heading == "Points: 50" && pet.Cost("A snack") == 10 && pet.Pay("A snack") && pet.Heading == "Points: 40";
                Feed("snack");
                bool heard = until(() => mark("fed") == "snack fed True");
                if (window != null) window.PerformClick();
                bool opened = until(() => mainframe.ModOptionsTitle == "Pet options");
                mainframe.CloseModOptions();
                if (!placed || !dressed || !priced || !acts || !found || !heard || !opened)
                    throw new Exception("An API 9 pet mod's parts didn't take hold: in her Tamagotchi menu " + placed + ", its list dressed " + dressed + ", priced " + priced
                        + ", acts " + acts + " (" + mark("acts") + "), found as her pet " + found + ", a feed heard " + heard + " (" + mark("fed") + "), its window " + opened);
                checks.Add("PASS API 9: a pet mod puts items in her Tamagotchi menu under Feed her, with a list dressed as hers when made and a price on the right in its colour, hears a feed with her hunger, reads her worth and line for a gift and a pool's line, opens its own window from its item, and is found as her pet with its price and pay");

                mods.Remove(mods.All.Find(mod => mod.File.Id == "pet-hooks"));
                bool gone = until(() => modItems() == 0 && find("Pet window") == null) && mods.Pet == null;
                if (!gone) throw new Exception("Removing an API 9 pet mod left its items in her Tamagotchi menu, or it was still her pet.");
                if (mainframe.ImportMod(write("pet-nope", null, "public class M : ICapriMod { public void Start(ICapriHost h) { h.Pet.Menu.Add(\"x\", null); } public bool Heard(string w) { return false; } public void Stop() { } }"))
                    && mainframe.ModStatusText.IndexOf("pet permission", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod reached her Tamagotchi menu without the pet permission: " + mainframe.ModStatusText);
                checks.Add("PASS API 9: removing the pet mod takes its items with it and it is no longer her pet; her Tamagotchi menu needs the pet permission");
            }
            finally
            {
                mainframe.ModAsk = askWas;
                foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
                preferences.FedAt = fedWas;
                preferences.TreatedAt = treatedWas;
                SavePreferences();
                ShowFeedMenu();
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }
#endif

        // mods/capri-tamagotchi as it ships: laid in off once; old settings move into its store and turn it on; it starts
        // as her pet with those points, fills her Tamagotchi menu, pays for a gift and counts it, free with points off.
#if CHECKS
        private void SmokeTamagotchiMod(List<string> checks, string output)
        {
            string file = null;
            for (System.IO.DirectoryInfo up = new System.IO.DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); up != null && file == null; up = up.Parent)
                foreach (string here in new[] { System.IO.Path.Combine(up.FullName, "mods", TamagotchiMod + Mods.CodeExtension), System.IO.Path.Combine(up.FullName, "CapriSourceFiles", "mods", TamagotchiMod + Mods.CodeExtension) })
                    if (file == null && System.IO.File.Exists(here)) file = here;
            if (file == null) { checks.Add("LIMIT the Tamagotchi mod: mods/capri-tamagotchi isn't beside this build, so it wasn't imported"); return; }
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            Preferences prefsWas = preferences;
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 120 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                return done();
            };
            string fresh = System.IO.Path.Combine(output, "laid");
            try
            {
                // Laid in off on a new install; once turned on, a later lay leaves it on.
                if (System.IO.Directory.Exists(fresh)) System.IO.Directory.Delete(fresh, true);
                System.IO.Directory.CreateDirectory(fresh);
                Mods.Stock(fresh);
                string offFile = System.IO.Path.Combine(fresh, "mods", "off.txt");
                Func<bool> laidOff = delegate { return System.IO.File.Exists(offFile) && Array.IndexOf(System.IO.File.ReadAllLines(offFile), TamagotchiMod) >= 0; };
                bool laid = System.IO.File.Exists(System.IO.Path.Combine(Mods.HomeIn(System.IO.Path.Combine(fresh, "mods"), TamagotchiMod), TamagotchiMod + Mods.CodeExtension)) && laidOff();
                // The built-in game's old settings move into its store, turn it on and are cleared.
                preferences = new Preferences { Points = 321, Gifts = "trinket:2", NoGifts = true, TamagotchiPlugin = true };
                MovePetGame(fresh);
                Preferences moved = preferences;
                preferences = prefsWas;
                string store = System.IO.Path.Combine(Mods.HomeIn(System.IO.Path.Combine(fresh, "mods"), TamagotchiMod), TamagotchiMod + "-data");
                ModStore kept = new ModStore(delegate { return store; }, TamagotchiMod);
                bool carried = kept.Number("points", 0) == 321 && kept.Get("gifts", "") == "trinket:2" && kept.Flag("no gifts", false) && !laidOff()
                    && moved.Points == 0 && moved.Gifts == null && !moved.NoGifts && !moved.TamagotchiPlugin;
                Mods.Stock(fresh);
                bool stays = !laidOff();
                if (!laid || !carried || !stays)
                    throw new Exception("The Tamagotchi mod wasn't laid in off, or the old game didn't move into it: laid off " + laid + ", moved and turned on " + carried + " (" + string.Join(", ", kept.Keys) + "), left on by a later lay " + stays);

                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                string data = System.IO.Path.Combine(mods.HomeOf(TamagotchiMod), TamagotchiMod + "-data");
                if (System.IO.Directory.Exists(data)) System.IO.Directory.Delete(data, true);
                // Its store as the move left it, with gift giving back on so its menu can be checked.
                kept.Remove("no gifts");
                System.IO.Directory.CreateDirectory(data);
                System.IO.File.Copy(System.IO.Path.Combine(store, "store.json"), System.IO.Path.Combine(data, "store.json"));
                // The copy this build carries and lays in, rather than one found up the folders, which can be another branch's.
                string carriedFile = System.IO.Path.Combine(fresh, "mods", TamagotchiMod + Mods.CodeExtension);
                if (System.IO.File.Exists(carriedFile)) file = carriedFile;
                // A mod running after its start in the background tells her, so the Mainframe is laid out again for it.
                int told = 0;
                Action toldWas = mods.Started;
                mods.Started = delegate { told++; if (toldWas != null) toldWas(); };
                try { if (!mainframe.ImportMod(file)) throw new Exception("The Tamagotchi mod was refused: " + mainframe.ModStatusText); until(() => mods.Pet != null && told > 0); }
                finally { mods.Started = toldWas; }
                if (told == 0) throw new Exception("The Tamagotchi mod started without telling her, so the Mainframe's rings would wait for a click.");
                Func<string, ToolStripMenuItem> find = delegate(string text)
                {
                    foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Text == text) return one as ToolStripMenuItem;
                    return null;
                };
                until(() => mods.Pet != null && find("Give gift") != null);
                ShowTamagotchi();
                ICapriPet pet = mods.Pet;
                ToolStripMenuItem gifts = find("Give gift");
                if (pet == null || gifts == null || gifts.DropDownItems.Count != 5)
                    throw new Exception("The Tamagotchi mod didn't start as her pet with five gifts: pet " + (pet != null) + ", gifts " + (gifts == null ? 0 : gifts.DropDownItems.Count));
                // Her order: the points, Feed her, then what the pet game adds (Wash her, Give gift).
                ToolStripItemCollection order = tamagotchiItem.DropDownItems;
                string said = "";
                // Feed her carries her hunger in brackets when she has one, "Feed her (peckish)"; the order is what is checked.
                foreach (ToolStripItem one in order) if (one.Available) said += (said.Length == 0 ? "" : " / ") + (one is ToolStripSeparator ? "-" : System.Text.RegularExpressions.Regex.Replace(one.Text, @"^(Feed her) \([^)]*\)$", "$1"));
                if (said != "Points: 321 / - / Feed her / Wash her / Give gift")
                    throw new Exception("Her Tamagotchi menu isn't points, Feed her, Wash her and Give gift: " + said);
                // The points the move gave it, a snack paid from them.
                bool survived = pet.Heading == "Points: 321" && pet.Cost("A snack") == 10 && pet.CanPay("A snack") && pet.Pay("A snack") && pet.Heading == "Points: 311" && pet.Feeding;
                ModHost host = Array.Find(LiveHosts(), one => one.Id == TamagotchiMod);
                ((ICapriHost)host).Store.Set("points", 200.0);
                // As her menu opening tells it, without a menu on the screen.
                if (host.menuOpening != null) host.menuOpening();
                ToolStripMenuItem trinket = gifts.DropDownItems[0] as ToolStripMenuItem;
                bool priced = until(() => trinket.ShortcutKeyDisplayString == "60" && trinket.Enabled);
                int worth = Worth("trinket");
                trinket.PerformClick();
                bool given = until(() => pet.Heading == "Points: 140") && ((ICapriHost)host).Store.Get("gifts", "") == "trinket:3";
                // The Mainframe strip: its points on the heading, each ring's list what fills its need; her right-click menu
                // without the Tamagotchi item (374, 375).
                string head = mainframe.StripHeadText, food = mainframe.RingListFor("fullness"), presents = mainframe.RingListFor("comfort"), wash = mainframe.RingListFor("cleanliness"), rest = mainframe.RingListFor("energy"), social = mainframe.RingListFor("social");
                ShowTamagotchi();
                string onMenu = tamagotchiItem.Available ? "shown" : "none";
                string fedTip = mainframe.NeedFacts("fullness"), giftTip = mainframe.NeedFacts("comfort");
                bool menuShort = !tamagotchiItem.Available && (fedTip.Contains(". Fed ") || fedTip.Contains(". Not fed yet.")) && giftTip.Length <= 90 && (giftTip.IndexOf(". Best: ", StringComparison.Ordinal) < 0 || giftTip.Substring(giftTip.IndexOf(". Best: ", StringComparison.Ordinal)).Split(',').Length <= 3);
                string after = "";
                foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Available) after += (after.Length == 0 ? "" : " / ") + (one is ToolStripSeparator ? "-" : one.Text);
                bool ringed = menuShort && after.EndsWith(" / Wash her / Give gift", StringComparison.Ordinal) && head == "TAMAGOTCHI   Points: 140" && food.Contains("A snack") && presents == "Trinket, Flowers, Plushie, Gift, Pet rock" && wash == "Wash her"
                    && (rest.Contains("Go to sleep") || rest.Contains("Wake up")) && social == "Head pats";
                if (!ringed) throw new Exception("The strip's heading or a ring's list is wrong, or Tamagotchi is still on her right-click menu: " + head + " | " + food + " | " + presents + " | " + wash + " | " + rest + " | " + social + " | her menu's Tamagotchi " + onMenu + " | its items " + after + " | tips " + fedTip + " / " + giftTip);
                bool paid = pet.Pay("A proper meal") && pet.Heading == "Points: 115";
                // The Tamagotchi page's Wash button washes her through the pet game, paid like its menu item.
                mainframe.PetPress(2);
                if (!until(() => pet.Heading == "Points: 100")) throw new Exception("The Tamagotchi page's Wash didn't wash her through the pet game: " + pet.Heading);
                ((ICapriHost)host).Store.Set("points", 20.0);
                bool shortOf = !pet.CanPay("A proper meal") && !pet.Pay("A proper meal") && pet.Heading == "Points: 20";
                ((ICapriHost)host).Store.Set("no points", true);
                bool free = pet.Heading == "" && pet.Cost("A proper meal") == 0 && pet.CanPay("A proper meal");
                // Its parts' switches in its Toggles row: a flip reaches its store and is kept with her settings.
                Func<string, ToolStripMenuItem> part = delegate(string named)
                {
                    ToolStripMenuItem row;
                    if (!modFolds.TryGetValue(TamagotchiMod, out row)) return null;
                    foreach (ToolStripItem one in row.DropDownItems) if (one.Text == named) return one as ToolStripMenuItem;
                    return null;
                };
                bool rows = until(() => part("Feeding") != null && part("Gift giving") != null && part("Points") != null) && part("Feeding").Checked && part("Gift giving").Checked;
                ToolStripMenuItem giving = part("Gift giving");
                bool flips = false;
                if (giving != null)
                {
                    giving.PerformClick();
                    flips = !giving.Checked && ((ICapriHost)host).Store.Flag("no gifts", false) && ModToggle(TamagotchiMod, null, "Gift giving") == "off";
                    giving.PerformClick();
                    flips = flips && giving.Checked && !((ICapriHost)host).Store.Flag("no gifts", false) && ModToggle(TamagotchiMod, null, "Gift giving") == "on";
                }
                if (preferences.ModToggles != null) preferences.ModToggles.RemoveAll(one => one != null && one.StartsWith(TamagotchiMod + "\t", StringComparison.Ordinal));
                bool opened = rows && flips && find("Tamagotchi...") == null && !HasModOptions(TamagotchiMod);
                if (!survived || !priced || !given || !paid || !shortOf || !free || !opened)
                    throw new Exception("The Tamagotchi mod went wrong: the moved points kept and spent " + survived + " (" + pet.Heading + "), gifts priced " + priced + ", a trinket given and counted " + given + " (worth " + worth + ")"
                        + ", a meal paid " + paid + ", a meal it can't pay for refused " + shortOf + ", free with points off " + free + ", its Toggles row (Feeding, Gift giving, Points; a flip kept) and no window " + rows + " / " + flips + " / " + opened);
                checks.Add("PASS the Tamagotchi mod as it ships: laid in off the first time only; her Tamagotchi menu reads points, Feed her, Wash her, Give gift, with no window item; the built-in game's points, gifts and parts move into its store once, turn it on and clear the old settings; it starts as her pet with those points and five gifts in her Tamagotchi menu, its Feeding, Gift giving and Points switches in its Toggles row, a flip reaching its store and kept with her settings, prices her food from its points, washes her from the Tamagotchi page's Wash button, pays for a trinket and counts it, says it can't pay for a meal when short, and is free with points off; the Mainframe strip's heading carries its points and each ring lists what fills its need (food, gifts, a wash, her rest, a pat), the food and gift rings' tips say when she was fed and what she was given, and her right-click menu has no Tamagotchi part");
            }
            finally
            {
                preferences = prefsWas;
                mainframe.ModAsk = askWas;
                foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }

        // Neoni, Tamagotchi grown into her home: switched on, it takes Tamagotchi's place, and lays and reads her groceries
        // and recipes.
        private void SmokeNeoniMod(List<string> checks, string output)
        {
            string fresh = System.IO.Path.Combine(output, "laid-town");
            if (System.IO.Directory.Exists(fresh)) System.IO.Directory.Delete(fresh, true);
            System.IO.Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string laidIn = System.IO.Path.Combine(fresh, "mods");
            string tama = System.IO.Path.Combine(Mods.HomeIn(laidIn, TamagotchiMod), TamagotchiMod + Mods.CodeExtension), town = System.IO.Path.Combine(Mods.HomeIn(laidIn, "neoni"), "neoni" + Mods.CodeExtension);
            if (!System.IO.File.Exists(town)) { checks.Add("LIMIT Neoni: this build doesn't carry it"); return; }
            // Laid in on, in beta, where Tamagotchi is laid in off: people try Neoni first.
            string offList = System.IO.Path.Combine(laidIn, Mods.OffFile);
            string[] laidOff = System.IO.File.Exists(offList) ? System.IO.File.ReadAllLines(offList) : new string[0];
            if (Array.IndexOf(laidOff, "neoni") >= 0 || Array.IndexOf(laidOff, TamagotchiMod) < 0) throw new Exception("Neoni wasn't laid in on with Tamagotchi off: off are " + string.Join(", ", laidOff));
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                if (!mainframe.ImportMod(tama)) throw new Exception("Tamagotchi was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != TamagotchiMod; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                // Points she had in Tamagotchi carry into Neoni as it takes its place.
                ModHost tamaHost = Array.Find(LiveHosts(), one => one.Id == TamagotchiMod);
                if (tamaHost != null) { ((ICapriHost)tamaHost).Store.Set("points", 123.0); ((ICapriHost)tamaHost).Store.Set("no points", false); }
                // As on an update: Neoni starting for the first time, with no store of its own yet (laid in on, it may have
                // started here before Tamagotchi had any points).
                string townStore = System.IO.Path.Combine(System.IO.Path.Combine(mods.HomeOf("neoni"), "neoni-data"), "store.json");
                if (System.IO.File.Exists(townStore)) System.IO.File.Delete(townStore);
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                Mod tamaMod = mods.All.Find(one => one.File.Id == TamagotchiMod), townMod = mods.All.Find(one => one.File.Id == "neoni");
                string data = System.IO.Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                string groceries = System.IO.Path.Combine(data, "groceries.md"), recipes = System.IO.Path.Combine(data, "recipes.md");
                int rows = System.IO.File.Exists(groceries) ? Array.FindAll(System.IO.File.ReadAllLines(groceries), line => line.Split('|').Length == 7).Length : 0;
                int books = System.IO.File.Exists(recipes) ? Array.FindAll(System.IO.File.ReadAllLines(recipes), line => line.StartsWith("## ")).Length : 0;
                string points = mods.Pet == null ? "no pet" : mods.Pet.Heading;
                if (tamaMod == null || tamaMod.On || townMod == null || !townMod.On || mods.PetId != "neoni" || rows < 60 || books < 20 || points != "Points: 123")
                    throw new Exception("Neoni didn't take Tamagotchi's place with her groceries and recipes: Tamagotchi on " + (tamaMod != null && tamaMod.On) + ", Neoni on " + (townMod != null && townMod.On) + ", pet " + mods.PetId + ", groceries " + rows + ", recipes " + books + ", " + points);
                checks.Add("PASS Neoni takes Tamagotchi's place as her pet game, with Tamagotchi's points carried over, and lays her groceries (" + rows + ") and recipes (" + books + ") as files of hers");
                // Its tile beside Tamagotchi's in TOOLS > Fun, and the window it opens, pictured as her code draws them.
                string sectionWas = preferences.ToolSection;
                bool shownWas = mainframe.Visible;
                FormWindowState stateWas = mainframe.WindowState;
                try
                {
                    mainframe.WindowState = FormWindowState.Normal;
                    mainframe.Show();
                    mainframe.LayoutScale(96, 100);
                    mainframe.SizeMainframe(100);
                    mainframe.ShowSettings(false);
                    preferences.ToolSection = "fun";
                    mainframe.FillTools();
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    List<Mainframe.Tool> inFun = mainframe.Tools().FindAll(one => one.Section == "fun" && (one.Short == "Tamagotchi" || one.Short == "Neoni"));
                    string names = string.Join(", ", inFun.ConvertAll(one => one.Short).ToArray());
                    if (names != "Tamagotchi, Neoni") throw new Exception("Neoni's tile isn't beside Tamagotchi's in Fun: " + names);
                    using (Bitmap page = new Bitmap(mainframe.Width, mainframe.Height))
                    {
                        mainframe.DrawToBitmap(page, new Rectangle(Point.Empty, page.Size));
                        page.Save(System.IO.Path.Combine(output, "neoni-tiles.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    // A few things in her fridge, so her house shows them as she would.
                    ModHost townHost = Array.Find(LiveHosts(), one => one.Id == "neoni");
                    long soon = DateTime.UtcNow.AddDays(2.5).Ticks, later = DateTime.UtcNow.AddDays(30).Ticks;
                    if (townHost != null) ((ICapriHost)townHost).Store.Set("fridge", "eggs|" + later + "|1;milk|" + soon + "|1;rice|" + later + "|8;carrot|" + later + "|1;apple|" + soon + "|1");
                    // A long recipe first on her General shelf, the kind she may find later, to see it fit: its title on two
                    // lines, its steps running on to a second spread.
                    string laidRecipes = System.IO.File.ReadAllText(recipes);
                    int firstBook = laidRecipes.IndexOf("\n## ", StringComparison.Ordinal) + 1;
                    string longOne = "## Slow cooked lemon and garlic chicken with roasted root veggies\n\nshelf: General\nsize: big meal\nserves: 4\ntime: 4 h 30\n\n"
                        + "- chicken: 4 pieces\n- lemon: 2\n- garlic: 6 cloves\n- potato: 4\n- carrot: 3\n- onion: 2\n- olive oil: a good splash\n- fresh herbs: a handful\n\n";
                    for (int step = 1; step <= 9; step++) longOne += step + ". Turn the oven to a steady heat, then work through this long step slowly so the words run well past one line on the page and keep going a while longer.\n";
                    System.IO.File.WriteAllText(recipes, laidRecipes.Substring(0, firstBook) + longOne + "\n" + laidRecipes.Substring(firstBook));
                    Mainframe.Tool neoni = inFun.Find(one => one.Short == "Neoni");
                    Func<string, Form> shown = delegate(string what)
                    {
                        for (int i = 0; i < 60; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Form now = mainframe.ModPageShown;
                        if (now == null) throw new Exception("Neoni's " + what + " didn't open.");
                        return now;
                    };
                    Func<Form, int, Mainframe.Drawers> slid = delegate(Form window, int key)
                    {
                        Mainframe.Drawers found = FindDrawers(window);
                        if (found == null) throw new Exception("Neoni's window has no drawers.");
                        found.Pick(key);
                        // Her window takes its height once, as it starts; only the drawer moves while it slides.
                        int tallAtStart = window.Height;
                        List<int> tallWhile = new List<int>();
                        for (int i = 0; i < 200 && found.Moving; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); tallWhile.Add(window.Height); }
                        if (found.Picked != key) throw new Exception("Neoni's drawer " + key + " didn't slide open.");
                        if (tallWhile.Exists(one => one != tallAtStart)) throw new Exception("Neoni's window kept resizing while its drawer slid: " + tallAtStart + " then " + string.Join(", ", tallWhile.ConvertAll(one => one.ToString()).ToArray()));
                        return found;
                    };
                    System.Reflection.MethodInfo clickOf = typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Action<Form, string> press = delegate(Form window, string name)
                    {
                        Control cell = FindAll<Control>(window).Find(one => one.Visible && (one.AccessibleName == name || one.Text == name));
                        if (cell == null) throw new Exception("Neoni has no " + name + " to press.");
                        clickOf.Invoke(cell, new object[] { EventArgs.Empty });
                    };
                    // Her house: the plan, then the fridge drawer sliding open and shut as the window grows and shrinks.
                    neoni.Open();
                    Form house = shown("house");
                    Snap(house, System.IO.Path.Combine(output, "neoni-window.png"));
                    int tallWas = house.Height;
                    Mainframe.Drawers drawers = slid(house, 0);
                    if (house.Height <= tallWas) throw new Exception("Neoni's window didn't grow with its fridge drawer: " + tallWas + " to " + house.Height);
                    Snap(house, System.IO.Path.Combine(output, "neoni-drawer.png"));
                    drawers.Pick(0);
                    for (int i = 0; i < 200 && drawers.Moving; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                    if (drawers.Picked != -1 || house.Height != tallWas) throw new Exception("Neoni's fridge drawer didn't slide shut: picked " + drawers.Picked + ", window " + house.Height + " of " + tallWas);
                    // Her computer: its apps, and the groceries she orders from it, a website: kinds on the left, that kind's
                    // stock on the right, her cart under them with today's order.
                    if (townHost != null)
                    {
                        ((ICapriHost)townHost).Store.Set("order day", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                        ((ICapriHost)townHost).Store.Set("order", "carrot|2|2;garlic|1|1");
                    }
                    slid(house, 1);
                    Snap(house, System.IO.Path.Combine(output, "neoni-computer.png"));
                    press(house, "Groceries");
                    Form store = shown("groceries");
                    Snap(store, System.IO.Path.Combine(output, "neoni-store.png"));
                    Lined(store, "Neoni's groceries");
                    List<Mainframe.ModListBox> shopLists = FindAll<Mainframe.ModListBox>(store);
                    if (shopLists.Count != 3 || shopLists[2].Count != 0) throw new Exception("Neoni's shop isn't kinds, stock and an empty cart: " + shopLists.Count + " lists" + (shopLists.Count == 3 ? ", cart " + shopLists[2].Count : ""));
                    Mainframe.ModListBox kindsList = shopLists.Find(one => one.Left < 50), stockList = shopLists.Find(one => one.Left >= 50 && one.Top < 200);
                    string firstWas = FindAll<Control>(stockList).Find(one => one.GetType().Name == "WhoRow").Text;
                    Control dairy = FindAll<Control>(kindsList).Find(one => one.GetType().Name == "WhoRow" && one.Text == "Dairy & eggs");
                    if (dairy == null) throw new Exception("Neoni's shop has no Dairy & eggs.");
                    typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(dairy, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    string firstNow = FindAll<Control>(stockList).Find(one => one.GetType().Name == "WhoRow").Text;
                    if (firstNow == firstWas) throw new Exception("Picking Dairy & eggs left the stock as it was: " + firstNow);
                    Snap(store, System.IO.Path.Combine(output, "neoni-aisle.png"));
                    // A click puts one in her cart and Buy pays for it from their points, into her fridge (448: her own buys
                    // come from her pocket).
                    ICapriHost shop = (ICapriHost)townHost;
                    shop.Store.Set("points", 100.0);
                    shop.Store.Set("fridge", "");
                    Control firstRow = FindAll<Control>(stockList).Find(one => one.GetType().Name == "WhoRow");
                    typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(firstRow, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    // In her cart, not paid yet; Buy pays it.
                    if (shop.Store.Number("points", -1) != 100 || shop.Store.Get("fridge", "") != "") throw new Exception("A click on " + firstNow + " paid before Buy: points " + shop.Store.Number("points", -1));
                    Form cartPage = mainframe.ModPageShown ?? store;
                    Control buyKey = FindAll<Control>(cartPage).Find(one => one.Visible && one.Text == "Buy");
                    if (buyKey == null || !buyKey.Enabled) throw new Exception("Neoni's cart has no Buy key to press.");
                    clickOf.Invoke(buyKey, new object[] { EventArgs.Empty });
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    string boughtItem = firstNow.ToLowerInvariant();
                    double pointsLeft = shop.Store.Number("points", -1);
                    bool inFridge = shop.Store.Get("fridge", "").StartsWith(boughtItem + "|", StringComparison.Ordinal), onOrder = shop.Store.Get("order", "").Contains(boughtItem + "|1|");
                    if (pointsLeft >= 100 || !inFridge || !onOrder)
                        throw new Exception("A click on " + firstNow + " didn't buy it for her: points " + pointsLeft + ", fridge " + shop.Store.Get("fridge", "") + ", order " + shop.Store.Get("order", ""));
                    if (mainframe.ModPageShown != null) store = mainframe.ModPageShown;
                    store.Close();
                    // Her wants: her own pocket, apart from their points; with enough saved she buys the want she saves for,
                    // the cheapest she hasn't got, and it goes on her shelf and comes as a parcel.
                    ICapriHost her = (ICapriHost)townHost;
                    if (her == null) throw new Exception("Neoni isn't running.");
                    her.Store.Set("bought wants", "");
                    her.Store.Set("saving for", "Neon fridge magnets");
                    her.Store.Set("parcel of", "");
                    // Her food money kept back (40, up to 60 for a careful one) and the want's price over it.
                    her.Store.Set("pocket", 80);
                    // Her minute's food check off while her pocket is counted, so a meal doesn't spend it.
                    her.Store.Set("no feeding", true);
                    her.Store.Set("pocket minutes", 0);
                    neoni.Open();
                    house = shown("house");
                    slid(house, 1);
                    if (FindAll<Control>(house).Find(one => one.AccessibleName == "Wants") == null) throw new Exception("Neoni's computer has no Wants.");
                    press(house, "Wants");
                    Form wantsPage = shown("wants");
                    Snap(wantsPage, System.IO.Path.Combine(output, "neoni-wants.png"));
                    Lined(wantsPage, "Neoni's wants");
                    slid(wantsPage, 0);
                    Snap(wantsPage, System.IO.Path.Combine(output, "neoni-wishlist.png"));
                    wantsPage.Close();
                    for (int i = 0; i < 10; i++) townHost.RunTimers(60);
                    string boughtNow = her.Store.Get("bought wants", ""), today = DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
                    if (!boughtNow.StartsWith("Neon fridge magnets|") || her.Store.Get("parcel of", "") != "Neon fridge magnets" || her.Store.Number("pocket", -1) < 68 || her.Store.Number("pocket", -1) > 72)
                        throw new Exception("Neoni didn't buy the want she saved for with her pocket: bought " + boughtNow + ", parcel " + her.Store.Get("parcel of", "") + ", pocket " + her.Store.Number("pocket", -1));
                    // A food she wanted to try: bought from her pocket and eaten, not shelved as a thing.
                    her.Store.Set("saving for", "Dragon fruit");
                    her.Store.Set("pocket", 70);
                    her.Store.Set("pocket minutes", 9);
                    townHost.RunTimers(60);
                    if (!her.Store.Get("bought wants", "").Contains("Dragon fruit|")) throw new Exception("Neoni didn't buy the food she saved to try: " + her.Store.Get("bought wants", ""));
                    her.Store.Set("no feeding", false);
                    // What she might do, looked over for a few hours of checks: she picks something or nothing, one thought
                    // sometimes leading to another, and Neoni keeps running.
                    for (int i = 0; i < 16; i++) townHost.RunTimers(90);
                    if (mods.PetId != "neoni") throw new Exception("Neoni stopped while she looked over what to do.");
                    // Her own shower goes through Pet.Tended; food never does, it's Ate.
                    bool tendedFood = true;
                    try { ((ICapriHost)townHost).Pet.Tended("fullness", 3); } catch (ArgumentException) { tendedFood = false; }
                    if (tendedFood) throw new Exception("Pet.Tended took fullness, which only Pet.Ate fills.");
                    // The news for her articles: a feed's items as "title: summary", markup and spacing gone, untitled ones dropped.
                    string[] news = ModHost.ReadFeed("<rss><channel><item><title>Rain &amp; wind</title><description>&lt;p&gt;Storms  hit &lt;b&gt;today&lt;/b&gt;&lt;/p&gt;</description></item><item><title></title></item><item><title>Fair opens</title></item></channel></rss>");
                    if (news.Length != 2 || news[0] != "Rain & wind: Storms hit today" || news[1] != "Fair opens") throw new Exception("The news feed read wrong: " + string.Join(" | ", news));
                    // With a rooster of hers, a clutch let sit 22 days hatches on her coop's next day: one more hen, named.
                    int hensBefore = her.Store.Get("hens", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    her.Store.Set("bought wants", her.Store.Get("bought wants", "") + ";Rooster|" + DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("clutch since", DateTime.UtcNow.AddDays(-22).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("coop day", "");
                    townHost.RunTimers(90);
                    int hensAfter = her.Store.Get("hens", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    if (hensAfter != hensBefore + 1 || her.Store.Get("clutch since", "x") != "") throw new Exception("Neoni's clutch didn't hatch into a hen: hens " + hensBefore + " to " + hensAfter + ", clutch " + her.Store.Get("clutch since", ""));
                    // Back to her starting coop for the checks after.
                    her.Store.Set("hatched", 0);
                    her.Store.Set("hens", "");
                    // Her week (40 open hours) ends: rent, power and water from her pocket, then what she sells second-hand,
                    // their points covering the rest.
                    her.Store.Set("week minutes", 40 * 60 - 1);
                    her.Store.Set("owing", 0);
                    her.Store.Set("pocket", 100);
                    her.Store.Set("points", 1000.0);
                    her.Store.Set("no feeding", true);
                    townHost.RunTimers(60);
                    her.Store.Set("no feeding", false);
                    string billed = her.Store.Get("last bills", "");
                    double pocketAfter = her.Store.Number("pocket", -1), pointsAfter = her.Store.Number("points", -1);
                    if (!billed.StartsWith("rent 400, power 39, water 3", StringComparison.Ordinal) || pocketAfter > 2 || pointsAfter >= 1000 || pointsAfter < 1000 - 342)
                        throw new Exception("Neoni's week of bills went wrong: " + billed + ", pocket " + pocketAfter + ", their points " + pointsAfter);
                    neoni.Open();
                    house = shown("house again");
                    slid(house, 1);
                    press(house, "Wants");
                    wantsPage = shown("wants again");
                    slid(wantsPage, 1);
                    Snap(wantsPage, System.IO.Path.Combine(output, "neoni-shelf.png"));
                    wantsPage.Close();
                    // With nothing picked, a want for one of her own topics comes before cheaper ones: the one she has most
                    // drive for.
                    string[] topicsWas = Topics.Saved(Topics.Shared);
                    List<string> withPottery = new List<string>(topicsWas ?? new string[0]) { "Pottery" };
                    Topics.Save(Topics.Shared, withPottery.ToArray());
                    string[] herTopics = { "Pottery" };
                    try
                    {
                        string wantFile = System.IO.Path.Combine(her.Folder, "wants.md");
                        System.IO.File.AppendAllText(wantFile, "\nA rare find | " + herTopics[0] + " | 500 | bedroom\n");
                        her.Store.Set("saving for", "");
                        neoni.Open();
                        house = shown("house for her topic");
                        slid(house, 1);
                        press(house, "Wants");
                        wantsPage = shown("wants for her topic");
                        wantsPage.Close();
                        if (her.Store.Get("saving for", "") != "A rare find")
                            throw new Exception("Neoni didn't save for the want of her own topic (" + herTopics[0] + "): she saves for " + her.Store.Get("saving for", ""));
                    }
                    finally { Topics.Save(Topics.Shared, topicsWas ?? new string[0]); }
                    // Her coop, out the back: two hens to start, its day run as it opens.
                    if (townHost != null) ((ICapriHost)townHost).Store.Set("coop day", "");
                    neoni.Open();
                    house = shown("house");
                    slid(house, 4);
                    Snap(house, System.IO.Path.Combine(output, "neoni-hens.png"));
                    press(house, "The coop");
                    Form coopWindow = shown("coop");
                    string hens = townHost == null ? "" : ((ICapriHost)townHost).Store.Get("hens", ""), coopDay = townHost == null ? "" : ((ICapriHost)townHost).Store.Get("coop day", "");
                    if (hens.Split(';').Length != 2 || coopDay != DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)) throw new Exception("Neoni's coop didn't start with two hens and run its day: hens " + hens + ", day " + coopDay);
                    Snap(coopWindow, System.IO.Path.Combine(output, "neoni-coop.png"));
                    Lined(coopWindow, "Neoni's coop");
                    coopWindow.Close();
                    // Her garden: a lettuce sown forty days ago is picked into her fridge and grows again, and the empty slot
                    // is sown, as her garden's day runs when its drawer opens.
                    ICapriHost garden = (ICapriHost)townHost;
                    int sownLong = (int)(DateTime.Now.Date.Ticks / TimeSpan.TicksPerDay) - 40;
                    garden.Store.Set("garden", "lettuce|" + sownLong);
                    garden.Store.Set("garden day", "");
                    garden.Store.Set("points", 123.0);
                    garden.Store.Set("pocket", 50);
                    neoni.Open();
                    house = shown("house for the garden");
                    slid(house, 5);
                    Snap(house, System.IO.Path.Combine(output, "neoni-garden.png"));
                    string bed = garden.Store.Get("garden", ""), fridgeNow = garden.Store.Get("fridge", "");
                    if (bed.Split(';').Length != 24 || !bed.StartsWith("lettuce|") || bed.StartsWith("lettuce|" + sownLong) || fridgeNow.IndexOf("lettuce|", StringComparison.Ordinal) < 0)
                        throw new Exception("Neoni's garden didn't pick its lettuce into her fridge, grow it again and sow its other 23 slots: bed " + bed + ", fridge " + fridgeNow);
                    // Ink & Ember, her shelf: the cookbooks, then one opened as a book, and Back to them.
                    neoni.Open();
                    house = shown("house");
                    slid(house, 2);
                    press(house, "Cookbooks");
                    Form cookbooks = shown("cookbooks");
                    Snap(cookbooks, System.IO.Path.Combine(output, "neoni-books.png"));
                    press(cookbooks, "Open book");
                    Form opened = shown("book");
                    Snap(opened, System.IO.Path.Combine(output, "neoni-book.png"));
                    Lined(opened, "Neoni's book");
                    // Its steps go on to a second spread: the chevrons at the foot turn to it.
                    Control pages = FindAll<Control>(opened).Find(one => one.GetType().Name == "Book");
                    if (pages == null) throw new Exception("Neoni's book has no pages.");
                    System.Reflection.MethodInfo mouseClick = typeof(Control).GetMethod("OnMouseClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    mouseClick.Invoke(pages, new object[] { new MouseEventArgs(MouseButtons.Left, 1, pages.Width - 30, pages.Height - 16, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    Snap(opened, System.IO.Path.Combine(output, "neoni-book-2.png"));
                    press(opened, "Back");
                    Form backTo = shown("cookbooks again");
                    // A stock recipe with its own picture, laid beside Neoni as art/dishes.png: the second chapter, opened.
                    string dishFile = System.IO.Path.Combine(System.IO.Path.Combine(data, "art"), "dishes.png");
                    if (!System.IO.File.Exists(dishFile)) throw new Exception("Neoni's dish pictures weren't laid beside it: " + dishFile);
                    string recipeFile = System.IO.Path.Combine(((ICapriHost)townHost).Folder, "recipes.md");
                    if (!System.IO.File.Exists(recipeFile) || !System.IO.File.ReadAllText(recipeFile).Contains("time: 10 min")) throw new Exception("Neoni's recipes have no times: " + recipeFile);
                    // Her chapters are her own list (Ui.List): the second picked as a row of hers is.
                    System.Reflection.MethodInfo mouseDown = typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Func<Form, List<Mainframe.ModListBox>> lists = window => FindAll<Mainframe.ModListBox>(window).FindAll(one => one.Visible);
                    if (lists(backTo).Count != 1 || lists(backTo)[0].Count < 10) throw new Exception("Neoni's cookbooks have no list of chapters as hers: " + lists(backTo).Count + " lists.");
                    Mainframe.ModListBox chapters = lists(backTo)[0];
                    int allChapters = chapters.Count;
                    Control second = FindAll<Control>(chapters).FindAll(one => one.GetType().Name == "WhoRow")[1];
                    mouseDown.Invoke(second, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    Snap(backTo, System.IO.Path.Combine(output, "neoni-books-dish.png"));
                    // A slow cooker's hours on its card: the long one, 4 h 30.
                    Control slow = FindAll<Control>(chapters).Find(one => one.GetType().Name == "WhoRow" && one.Text.StartsWith("Slow cooked"));
                    if (slow == null) throw new Exception("Neoni's cookbooks lost the slow-cooked recipe.");
                    mouseDown.Invoke(slow, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    Snap(backTo, System.IO.Path.Combine(output, "neoni-books-slow.png"));
                    mouseDown.Invoke(second, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    // Searching narrows the chapters; the Filters key puts the diets, a break, and every grocery in the card's
                    // place, and a tick keeps only the recipes that fit it.
                    Control search = FindAll<Control>(backTo).Find(one => one.AccessibleName == "Search recipes" && one.Controls.Count > 0);
                    if (search == null) throw new Exception("Neoni's cookbooks have no search.");
                    ((TextBox)search.Controls[0]).Text = "soup";
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (chapters.Count < 1 || chapters.Count >= allChapters) throw new Exception("Searching Neoni's cookbooks for soup left " + chapters.Count + " of " + allChapters + " chapters.");
                    ((TextBox)search.Controls[0]).Text = "";
                    press(backTo, "Filters");
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (lists(backTo).Count != 2) throw new Exception("Neoni's Filters key didn't show the filters: " + lists(backTo).Count + " lists shown.");
                    Mainframe.ModListBox needs = lists(backTo).Find(one => one != chapters);
                    Control eggs = FindAll<Control>(needs).Find(one => one.GetType().Name == "WhoRow" && one.Text == "Eggs");
                    if (eggs == null) throw new Exception("Neoni's filters have no eggs.");
                    List<Control> filterRows = FindAll<Control>(needs).FindAll(one => one.GetType().Name == "WhoRow");
                    int lastDiet = filterRows.FindIndex(one => one.Text == "Vegetarian");
                    bool broken = false;
                    for (int i = 0; i + 1 < filterRows.Count; i++) if (filterRows[i + 1].Top - filterRows[i].Bottom >= 8) { broken = i >= lastDiet; break; }
                    if (filterRows.Count < 4 || filterRows[0].Text != "Vegan" || lastDiet != 1 || !broken)
                        throw new Exception("Neoni's filters don't start with the diets and a break: " + string.Join(", ", filterRows.GetRange(0, Math.Min(4, filterRows.Count)).ConvertAll(one => one.Text + "@" + one.Top).ToArray()));
                    mouseDown.Invoke(eggs, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 8, 10, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (chapters.Count < 1 || chapters.Count >= allChapters) throw new Exception("Ticking eggs left " + chapters.Count + " of " + allChapters + " chapters.");
                    Snap(backTo, System.IO.Path.Combine(output, "neoni-books-filter.png"));
                    Lined(backTo, "Neoni's cookbooks");
                    press(backTo, "Clear");
                    press(backTo, "Filters");
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    press(backTo, "Open book");
                    Form dished = shown("a dish's book");
                    Snap(dished, System.IO.Path.Combine(output, "neoni-book-dish.png"));
                    dished.Close();
                    checks.Add("PASS Neoni: one tile beside Tamagotchi's opens her house; its fridge drawer slides open and shut as the window grows and shrinks; her computer opens her groceries as a website, kinds, stock and her cart, and saves first for a want of her own topics; her garden picks into her fridge and sows again; and her wants, the one she saves for bought from her own pocket when she has enough; the coop starts with two hens and runs its day; her cookbooks, her own search, Filters key and list, find by name, by diet and by ingredient, each with its time, open a book and Back returns (pictured in neoni-tiles, -window, -drawer, -computer, -store, -aisle, -wants, -wishlist, -shelf, -hens, -coop, -books, -books-filter and -book.png)");
                }
                finally
                {
                    preferences.ToolSection = sectionWas;
                    mainframe.LayoutScale(0, 0);
                    mainframe.SizeMainframe(preferences.MainframeSize);
                    mainframe.FillTools();
                    mainframe.WindowState = stateWas;
                    if (!shownWas) mainframe.Hide();
                }
            }
            finally
            {
                mainframe.ModAsk = askWas;
                foreach (Mod one in mods.All.ToArray()) { try { mods.Remove(one); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); } }
            }
        }

        // Every control of a kind inside a window, however deep.
        private static List<T> FindAll<T>(Control under) where T : Control
        {
            List<T> found = new List<T>();
            foreach (Control child in under.Controls)
            {
                T one = child as T;
                if (one != null) found.Add(one);
                found.AddRange(FindAll<T>(child));
            }
            return found;
        }

        // Every Back key in a window is on top and lines up with the content beside it: a key on the right ends where that
        // content ends, one on the left starts where it starts. Words are left out, as they wrap inside a wider box.
        private static void Lined(Control window, string where)
        {
            foreach (Control key in FindAll<Control>(window))
            {
                if (key.Text != "Back" || key.Parent == null) continue;
                int left = int.MaxValue, right = 0;
                foreach (Control other in key.Parent.Controls)
                {
                    if (other == key || !other.Visible || other is Label) continue;
                    left = Math.Min(left, other.Left);
                    right = Math.Max(right, other.Right);
                }
                foreach (Control other in key.Parent.Controls)
                    if (other != key && other.Visible && other.Bounds.IntersectsWith(key.Bounds) && key.Parent.Controls.GetChildIndex(other) < key.Parent.Controls.GetChildIndex(key))
                        throw new Exception(where + "'s Back key is covered by " + other.GetType().Name + ".");
                if (right == 0) continue;
                bool onRight = key.Left + key.Width / 2 > key.Parent.Width / 2;
                if (onRight ? key.Right != right : key.Left != left)
                    throw new Exception(where + "'s Back key doesn't line up: it runs " + key.Left + " to " + key.Right + ", the content beside it " + left + " to " + right);
            }
        }

        // A window's drawers, wherever they sit inside it.
        private static Mainframe.Drawers FindDrawers(Control under)
        {
            foreach (Control child in under.Controls)
            {
                Mainframe.Drawers found = child as Mainframe.Drawers ?? FindDrawers(child);
                if (found != null) return found;
            }
            return null;
        }
#endif
    }
}
