using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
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
                if (DesktopNeon.PetStats.Running()) return fed < 0 || fed >= 6 ? "hungry" : "peckish";
                return fed >= 6 ? "hungry" : fed >= 3 ? "peckish" : "fed";
            }
        }

        // With the pet game on, her fullness ring is what hunger is: over its low mark she is fed, whatever the clock says.
        private static bool FullRing { get { return DesktopNeon.PetStats.Running() && !DesktopNeon.PetStats.Low("fullness"); } }

        private sealed partial class ModHost : INeonPetHost, INeonHouseArt, INeonRequestBook, INeonRequestReplies, INeonRequestActivities, INeonRequestCorrection
        {
            HouseReply INeonRequestReplies.ReplyTo(HouseWish wish, DateTime day)
            {
                Need("requests");
                return neonApp.FromWindow(() => over || Id != "neoni" ? HouseReply.Unknown :
                    neonApp.RecentReply(neonApp.PrivateRequests(), wish, day));
            }

            bool INeonRequestActivities.ActivityStarted(HouseWish wish, DateTime day)
            {
                Need("requests");
                return neonApp.FromWindow(() => !over && Id == "neoni" &&
                    neonApp.RequestActivity(neonApp.PrivateRequests(), wish, day));
            }

            bool INeonRequestCorrection.ActivityUnlinked(HouseWish wish, DateTime day)
            {
                Need("requests");
                return neonApp.FromWindow(() => !over && Id == "neoni" &&
                    neonApp.ActivityRevision(neonApp.PrivateRequests(), wish, day) < 0);
            }

            Control INeonRequestCorrection.ActivityKey(HouseWish wish, DateTime day, Action refresh)
            {
                Need("requests");
                return neonApp.FromWindow<Control>(delegate
                {
                    if (over || Id != "neoni" || refresh == null) return null;
                    long revision = neonApp.ActivityRevision(neonApp.PrivateRequests(), wish, day);
                    if (revision == 0) return null;
                    Func<bool> current = ((INeonRequestBook)this).RequestGuard();
                    Func<string> label = () => revision < 0 ? "Undo unlink" : "Unlink activity";
                    Control key = null;
                    key = neonApp.mainframe.ModButton(label(), delegate
                    {
                        if (over || key.IsDisposed || !key.Visible || !key.Enabled || key.FindForm() == null ||
                            !current()) return;
                        long changed = neonApp.ChangeActivityLink(wish, day, revision);
                        if (changed == 0) return;
                        revision = changed;
                        current = ((INeonRequestBook)this).RequestGuard();
                        key.Text = key.AccessibleName = label();
                        refresh();
                    }, Failed);
                    return key;
                });
            }

            Func<bool> INeonRequestBook.RequestGuard()
            {
                Need("requests");
                return neonApp.FromWindow<Func<bool>>(delegate
                {
                    var book = over ? null : neonApp.PrivateRequests();
                    int generation = SkillsExamples.Generation;
                    var days = book == null ? new DateTime[0] : book.Days();
                    bool house = Id == "neoni";
                    var seen = new HouseReply[days.Length];
                    var versions = new long[days.Length];
                    for (int i = 1; house && i < days.Length; i++)
                    {
                        seen[i] = neonApp.RecentReply(book, (HouseWish)i, days[i]);
                        versions[i] = neonApp.ActivityRevision(book, (HouseWish)i, days[i]);
                    }
                    return delegate
                    {
                        if (over || book == null || generation != SkillsExamples.Generation) return false;
                        return neonApp.FromWindow(delegate
                        {
                            var now = neonApp.PrivateRequests();
                            if (over || now == null || generation != SkillsExamples.Generation || now.PathName != book.PathName) return false;
                            for (int i = 1; house && i < days.Length; i++)
                                if (seen[i] != neonApp.RecentReply(now, (HouseWish)i, days[i]) ||
                                    versions[i] != neonApp.ActivityRevision(now, (HouseWish)i, days[i])) return false;
                            return true;
                        });
                    };
                });
            }

            DateTime[] INeonRequestBook.RequestDays
            {
                get
                {
                    Need("requests");
                    return neonApp.FromWindow(delegate
                    {
                        var book = over ? null : neonApp.PrivateRequests();
                        return book == null ? new DateTime[0] : book.Days();
                    });
                }
            }

            string[] INeonHouseArt.GuestLooks
            {
                get
                {
                    Need("houseart");
                    return neonApp.FromWindow(() => over ? new string[0] : neonApp.ModList.GuestLooks());
                }
            }

            Bitmap INeonHouseArt.GuestSheet(string look)
            {
                Need("houseart");
                return neonApp.FromWindow(() => over ? null : neonApp.ModList.GuestSheet(look));
            }

            internal Action<string> fed;
            internal Action statsChanged;
            private ModMenu petMenu;

            INeonPetHost INeonHost.Pet { get { return this; } }

            double INeonPetHost.SinceFed { get { Need("pet"); return neonApp.FromWindow(() => neonApp.SinceFed); } }

            string INeonPetHost.Hunger { get { Need("pet"); return neonApp.FromWindow(() => neonApp.HungerWord); } }

            event Action<string> INeonPetHost.Fed { add { Need("pet"); fed += value; } remove { fed -= value; } }

            int INeonPetHost.Stat(string need)
            {
                Need("pet");
                if (Array.IndexOf(DesktopNeon.PetStats.Names, need) < 0) throw new ArgumentException(need + " isn't one of her needs.");
                return neonApp.FromWindow(() => DesktopNeon.PetStats.Level(need));
            }

            event Action INeonPetHost.StatsChanged { add { Need("pet"); statsChanged += value; } remove { statsChanged -= value; } }

            void INeonPetHost.Ate(string dish, int fills)
            {
                Need("pet");
                if (string.IsNullOrEmpty(dish) || dish.Length > 80) throw new ArgumentException("A dish is 1 to 80 characters.");
                int filled = Math.Max(1, Math.Min(10, fills));
                neonApp.FromWindow(() => { neonApp.AteOwn(dish, filled); return true; });
            }

            void INeonPetHost.Tended(string need, int fills)
            {
                Need("pet");
                if (need == "fullness" || Array.IndexOf(DesktopNeon.PetStats.Names, need) < 0) throw new ArgumentException(need + " isn't one she tends herself; food is Ate.");
                int filled = Math.Max(-10, Math.Min(10, fills));
                if (filled == 0) return;
                neonApp.OnWindow(delegate { if (!over) DesktopNeon.PetStats.Raise(need, filled); });
            }

            private bool doingSet;

            void INeonPetHost.Doing(string what, double likes) { ((INeonPetHost)this).Doing(what, likes, 0); }

            void INeonPetHost.Doing(string what, double likes, double eased)
            {
                Need("pet");
                double easier = double.IsNaN(eased) ? 0 : Math.Max(0, Math.Min(0.9, eased));
                string doing = what == "break" || what == "task" ? what : "";
                double liked = double.IsNaN(likes) ? 0 : Math.Max(-1, Math.Min(1, likes));
                doingSet = true;
                neonApp.OnWindow(delegate
                {
                    if (over) return;
                    if (doing != DesktopNeon.PetStats.Doing || liked != DesktopNeon.PetStats.Likes) DesktopNeon.PetStats.DoingSince = DateTime.UtcNow;
                    DesktopNeon.PetStats.Doing = doing;
                    DesktopNeon.PetStats.Likes = liked;
                    DesktopNeon.PetStats.Eased = doing == "task" ? easier : 0;
                });
            }

            private bool restSet;

            double INeonPetHost.RestFaster
            {
                get { Need("pet"); return DesktopNeon.PetStats.RestFaster; }
                set { Need("pet"); restSet = true; double to = double.IsNaN(value) ? 1 : Math.Max(1, Math.Min(2, value)); neonApp.OnWindow(delegate { if (!over) DesktopNeon.PetStats.RestFaster = to; }); }
            }

            INeonMenu INeonPetHost.Menu
            {
                get
                {
                    Need("pet");
                    if (petMenu != null) return petMenu;
                    ToolStripMenuItem hers = neonApp.FromWindow(() => neonApp.tamagotchiItem);
                    if (hers == null) throw new InvalidOperationException("Her Tamagotchi menu isn't made yet.");
                    petMenu = new ModMenu(this, hers);
                    return petMenu;
                }
            }

            int INeonActs.Worth(string act)
            {
                Need("mood");
                if (DesktopNeon.Acts.Find(act) == null) throw new ArgumentException(act + " isn't one of her acts.");
                return neonApp.FromWindow(() => neonApp.Worth(act));
            }

            string INeonActs.Line(string act, bool liked)
            {
                Need("mood");
                if (DesktopNeon.Acts.Find(act) == null) throw new ArgumentException(act + " isn't one of her acts.");
                return neonApp.FromWindow(() => neonApp.GiftLine(act, liked)) ?? "";
            }

            string INeonActs.Pool(string heading)
            {
                Need("mood");
                string named = Clean(heading, 60);
                return named.Length == 0 ? "" : Sentence(Sayings.From(named) ?? "");
            }

            private static readonly Random grownDice = new Random();

            string INeonActs.Grown(string situation, string[] lines)
            {
                Need("lines");
                string named = Clean(situation, 80);
                List<string> stock = new List<string>();
                foreach (string one in lines ?? new string[0]) { string line = Clean(one, 200); if (line.Length > 0 && stock.Count < 20 && !stock.Contains(line)) stock.Add(line); }
                if (named.Length == 0 || stock.Count == 0) return "";
                // Under the mod's own name, so a mod's set can never be one of hers or another mod's.
                named = Expansion.ModSet(named, id);
                // Grown and picked on her window, as her own sets are; a name token filled as she would say it.
                string said = neonApp.FromWindow(() => Sayings.Freshest(Keyless.Grown(Personalities.Under ?? Personalities.Chosen, Personalities.Attitude, named, stock.ToArray()), grownDice));
                return Sentence(Them.Fill(said ?? "", false));
            }

            // A pool line said alone: its first letter capital and a stop at its end, as her pools keep some lowercase for
            // joining to an opener or a tail.
            internal static string Sentence(string line)
            {
                line = (line ?? "").Trim();
                if (line.Length == 0) return line;
                int at = line.StartsWith("[", StringComparison.Ordinal) && line.IndexOf(']') > 0 ? line.IndexOf(']') + 1 : 0;
                while (at < line.Length && line[at] == ' ') at++;
                if (at < line.Length && char.IsLower(line[at])) line = line.Substring(0, at) + char.ToUpperInvariant(line[at]) + line.Substring(at + 1);
                return char.IsLetterOrDigit(line[line.Length - 1]) || line.EndsWith("%", StringComparison.Ordinal) ? line + "." : line;
            }

            void INeonUi.ShowOptions()
            {
                if (over) return;
                neonApp.OnWindow(delegate { if (!over) neonApp.mainframe.OpenModOptions(id); });
            }

            // Its items in her Tamagotchi menu, and its feed listener.
            private void LetGoPet()
            {
                fed = null;
                if (petMenu != null) petMenu.Clear();
                if (restSet) neonApp.OnWindow(delegate { DesktopNeon.PetStats.RestFaster = 1; });
                if (doingSet) neonApp.OnWindow(delegate { DesktopNeon.PetStats.Doing = ""; DesktopNeon.PetStats.Eased = 0; });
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
                    + (permissions == null ? "" : "// permissions: " + permissions + "\n") + "using System; using System.IO; using System.Drawing; using System.Windows.Forms; using DesktopNeon;\n" + body);
                return file;
            };
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 120 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                return done();
            };
            try
            {
                mods.Clear();
                // The mod's items: everything in her Tamagotchi menu that isn't one of hers.
                Func<int> modItems = delegate
                {
                    int count = 0;
                    foreach (ToolStripItem one in tamagotchiItem.DropDownItems)
                        if (one != pointsLine && one != pointsRule && one != feedItem) count++;
                    return count;
                };
                string body = "public class M : INeonMod, INeonPet { INeonHost c; int paid;\n"
                    + "void Mark(string n, string t) { File.WriteAllText(Path.Combine(c.Folder, n), t); }\n"
                    + "public string Heading { get { return \"Points: \" + (50 - paid); } } public Color HeadingColour { get { return Color.Gold; } }\n"
                    + "public int Cost(string food) { return food == \"A snack\" ? 10 : 0; } public bool Pay(string food) { paid += Cost(food); return paid <= 50; } public bool CanPay(string food) { return paid + Cost(food) <= 50; } public bool Feeding { get { return true; } }\n"
                    + "public void Start(INeonHost h) { c = h; INeonMenu m = h.Pet.Menu; m.Add(\"Pet window\", () => h.Ui.ShowOptions());\n"
                    + "INeonMenu inner = m.AddMenu(\"Pet gifts\"); INeonMenuItem one = inner.Add(\"Pet flowers\", () => Mark(\"given\", \"x\")); one.Note = \"100\"; one.Colour = Color.Gold;\n"
                    + "h.Pet.Fed += f => Mark(\"fed\", f + \" \" + h.Pet.Hunger + \" \" + (h.Pet.SinceFed >= 0));\n"
                    + "h.Ui.SetOptions(\"Pet options\", () => new Panel { Size = new Size(200, 40) });\n"
                    + "Mark(\"acts\", h.Acts.Worth(\"flowers\") + \"|\" + (h.Acts.Line(\"flowers\", true).Length > 0) + \"|\" + Said(h.Acts.Pool(\"gift remembered\")) + \"|\" + Grew(h)); }\n"
                    + "static bool Said(string line) { return line.Length > 1 && char.IsUpper(line[0]) && \".!?\".IndexOf(line[line.Length - 1]) >= 0; }\n"
                    + "static bool Grew(INeonHost h) { string[] set = { \"i can lend a hand\", \"%herName% can help\" }; string a = h.Acts.Grown(\"When she offers the pet a hand\", set), b = h.Acts.Grown(\"When she offers the pet a hand\", set); return a != b && Said(a) && Said(b) && (a + b).IndexOf('%') < 0; }\n"
                    + "public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(write("pet-hooks", "pet, mood, lines", body))) throw new Exception("An API 9 pet mod was refused: " + mainframe.ModStatusText);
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
                    && order(window) > order(pointsRule) && order(inner) == order(window) + 1 && order(inner) < line;
                bool dressed = innerDrop != null && innerDrop.Renderer == menu.Renderer && innerDrop.BackColor == menu.BackColor;
                bool priced = flowers != null && flowers.ShortcutKeyDisplayString == "100" && flowers.ShowShortcutKeys && flowers.ForeColor.ToArgb() == Color.Gold.ToArgb();
                bool acts = mark("acts") == Worth("flowers") + "|True|True|True";
                // A pool line handed to a mod is said alone: a capital and a stop, its cue and ending kept.
                string[,] sentences = { { "I gave the teddy a little dust earlier", "I gave the teddy a little dust earlier." }, { "still got that teddy you gave me", "Still got that teddy you gave me." },
                    { "[warm] the teddy says hi!", "[warm] The teddy says hi!" }, { "Remember the teddy? I do", "Remember the teddy? I do." } };
                for (int i = 0; i < sentences.GetLength(0); i++) if (ModHost.Sentence(sentences[i, 0]) != sentences[i, 1]) acts = false;
                INeonPet pet = mods.Pet;
                bool found = pet != null && pet.Heading == "Points: 50" && pet.Cost("A snack") == 10 && pet.Pay("A snack") && pet.Heading == "Points: 40";
                Feed("snack");
                bool heard = until(() => mark("fed") == "snack fed True");
                if (window != null) window.PerformClick();
                bool opened = until(() => mainframe.ModOptionsTitle == "Pet options");
                mainframe.CloseModOptions();
                if (!placed || !dressed || !priced || !acts || !found || !heard || !opened)
                    throw new Exception("An API 9 pet mod's parts didn't take hold: in her Tamagotchi menu " + placed + ", its list dressed " + dressed + ", priced " + priced
                        + ", acts " + acts + " (" + mark("acts") + "), found as her pet " + found + ", a feed heard " + heard + " (" + mark("fed") + "), its window " + opened);
                checks.Add("PASS API 9: a pet mod puts items in her Tamagotchi menu under its points line, with a list dressed as hers when made and a price on the right in its colour, hears a feed with her hunger, reads her worth and line for a gift and a pool's line, opens its own window from its item, and is found as her pet with its price and pay");

                mods.Remove(mods.All.Find(mod => mod.File.Id == "pet-hooks"));
                bool gone = until(() => modItems() == 0 && find("Pet window") == null) && mods.Pet == null;
                if (!gone) throw new Exception("Removing an API 9 pet mod left its items in her Tamagotchi menu, or it was still her pet.");
                if (mainframe.ImportMod(write("pet-nope", null, "public class M : INeonMod { public void Start(INeonHost h) { h.Pet.Menu.Add(\"x\", null); } public bool Heard(string w) { return false; } public void Stop() { } }"))
                    && mainframe.ModStatusText.IndexOf("pet permission", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod reached her Tamagotchi menu without the pet permission: " + mainframe.ModStatusText);
                checks.Add("PASS API 9: removing the pet mod takes its items with it and it is no longer her pet; her Tamagotchi menu needs the pet permission");
            }
            finally
            {
                mainframe.ModAsk = askWas;
                mods.Clear();
                preferences.FedAt = fedWas;
                preferences.TreatedAt = treatedWas;
                SavePreferences();
                ShowFeedMenu();
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }
#endif

        // mods/tamagotchi as it ships: laid in off once; old settings move into its store and turn it on; it starts
        // as her pet with those points, fills her Tamagotchi menu, pays for a gift and counts it, free with points off.
#if CHECKS
        // Her right-click menu's Touch as a list reads it, for the strip's social list to match.
        private string TouchSaid()
        {
            FillTouch();
            System.Collections.Generic.List<string> said = new System.Collections.Generic.List<string>();
            foreach (ToolStripItem one in touchItem.DropDownItems) if (one.Available && !(one is ToolStripSeparator)) said.Add(Mainframe.Said(one));
            return string.Join(", ", said.ToArray());
        }

        private void SmokeTamagotchiMod(List<string> checks, string output)
        {
            string file = null;
            for (System.IO.DirectoryInfo up = new System.IO.DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); up != null && file == null; up = up.Parent)
                foreach (string here in new[] { System.IO.Path.Combine(up.FullName, "mods", TamagotchiMod + Mods.CodeExtension), System.IO.Path.Combine(up.FullName, "_Modules", "_Mainframe", "mods", TamagotchiMod + Mods.CodeExtension) })
                    if (file == null && System.IO.File.Exists(here)) file = here;
            if (file == null) { checks.Add("LIMIT the Tamagotchi mod: mods/tamagotchi isn't beside this build, so it wasn't imported"); return; }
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

                mods.Clear();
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
                INeonPet pet = mods.Pet;
                ToolStripMenuItem gifts = find("Give gift");
                if (pet == null || gifts == null || gifts.DropDownItems.Count != 5)
                    throw new Exception("The Tamagotchi mod didn't start as her pet with five gifts: pet " + (pet != null) + ", gifts " + (gifts == null ? 0 : gifts.DropDownItems.Count));
                // Her order: the points, then what the pet game adds (Wash her, Give gift); Feed is under Interactions.
                ToolStripItemCollection order = tamagotchiItem.DropDownItems;
                string said = "";
                // Feed is under Interactions now; the order is what is checked.
                foreach (ToolStripItem one in order) if (one.Available) said += (said.Length == 0 ? "" : " / ") + (one is ToolStripSeparator ? "-" : one.Text);
                if (said != "Points: 321 / - / Wash her / Give gift")
                    throw new Exception("Her Tamagotchi menu isn't points, Wash her and Give gift: " + said);
                // The points the move gave it, a snack paid from them.
                bool survived = pet.Heading == "Points: 321" && pet.Cost("A snack") == 10 && pet.CanPay("A snack") && pet.Pay("A snack") && pet.Heading == "Points: 311" && pet.Feeding;
                ModHost host = Array.Find(LiveHosts(), one => one.Id == TamagotchiMod);
                ((INeonHost)host).Store.Set("points", 200.0);
                // As her menu opening tells it, without a menu on the screen.
                if (host.menuOpening != null) host.menuOpening();
                ToolStripMenuItem trinket = gifts.DropDownItems[0] as ToolStripMenuItem;
                bool priced = until(() => trinket.ShortcutKeyDisplayString == "60" && trinket.Enabled);
                int worth = Worth("trinket");
                trinket.PerformClick();
                bool given = until(() => pet.Heading == "Points: 140") && ((INeonHost)host).Store.Get("gifts", "") == "trinket:3";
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
                    && (rest.Contains("Go to sleep") || rest.Contains("Wake up")) && social == TouchSaid() && social.StartsWith("Head (Pat", StringComparison.Ordinal);
                if (!ringed) throw new Exception("The strip's heading or a ring's list is wrong, or Tamagotchi is still on her right-click menu: " + head + " | " + food + " | " + presents + " | " + wash + " | " + rest + " | " + social + " (her Touch: " + TouchSaid() + ") | her menu's Tamagotchi " + onMenu + " | its items " + after + " | tips " + fedTip + " / " + giftTip);
                // Social's list opened from its cell: Head > Pat in it touches her once, as the same pick on her right-click
                // menu's Touch does.
                mainframe.RingPress("social");
                ToolStripDropDown socialList = until(() => mainframe.PetListShown != null) ? mainframe.PetListShown : null;
                ToolStripMenuItem cellHead = socialList != null && socialList.Items.Count > 0 ? socialList.Items[0] as ToolStripMenuItem : null;
                int cellWas = MenuTouches;
                if (cellHead != null && cellHead.Text == "Head" && cellHead.DropDownItems.Count > 0 && cellHead.DropDownItems[0].Text == "Pat") cellHead.DropDownItems[0].PerformClick();
                int cellTouched = MenuTouches - cellWas;
                if (socialList != null && socialList.Visible) socialList.Close();
                FillTouch();
                ToolStripMenuItem menuHead = touchItem.DropDownItems.Count > 0 ? touchItem.DropDownItems[0] as ToolStripMenuItem : null;
                int menuWas = MenuTouches;
                if (menuHead != null && menuHead.DropDownItems.Count > 0) menuHead.DropDownItems[0].PerformClick();
                if (cellHead == null || cellTouched != 1 || MenuTouches - menuWas != 1)
                    throw new Exception("Head > Pat from social's list didn't touch her as her menu's does: list " + (socialList == null ? "not shown" : socialList.Items.Count + " places, first " + (cellHead == null ? "none" : cellHead.Text)) + ", touches from it " + cellTouched + ", from her menu " + (MenuTouches - menuWas));
                // Her mood and her wanting at the strip heading's right end: "clingy (8)", nothing with no mood.
                string moodWas = Personalities.Attitude;
                try
                {
                    Personalities.Attitude = "Clingy";
                    string clingy = mainframe.StripMoodText, want = "clingy (" + Math.Max(0, Math.Min(10, Blends.Percent() / 10)) + ")";
                    // The Mainframe with it on its strip, for the eye (mainframe-strip-mood.png), when the Mainframe is up.
                    if (mainframe.Visible)
                    {
                        // Laid out at 100% on its main page and drawn as the Mainframe pictures are: its pages share one area, so
                        // the overlap check every other window passes reads the hidden page's keys as covered.
                        bool settingsWas = mainframe.SettingsShown;
                        int sizeWas = preferences.MainframeSize;
                        FormWindowState stateWas = mainframe.WindowState;
                        try
                        {
                            mainframe.WindowState = FormWindowState.Normal;
                            mainframe.LayoutScale(96, 100);
                            mainframe.SizeMainframe(100);
                            mainframe.ShowSettings(false);
                            mainframe.Settle();
                            for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            mainframe.Invalidate(true);
                            using (System.Drawing.Bitmap picture = new System.Drawing.Bitmap(mainframe.ClientSize.Width, mainframe.ClientSize.Height))
                            {
                                mainframe.DrawToBitmap(picture, new System.Drawing.Rectangle(System.Drawing.Point.Empty, picture.Size));
                                picture.Save(System.IO.Path.Combine(output, "mainframe-strip-mood.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        catch (Exception error) { checks.Add("LIMIT the strip's mood picture: " + error.Message); }
                        finally { mainframe.LayoutScale(0, 0); mainframe.SizeMainframe(sizeWas); mainframe.ShowSettings(settingsWas); mainframe.WindowState = stateWas; }
                    }
                    Personalities.Attitude = "";
                    string none = mainframe.StripMoodText;
                    if (clingy != want || none != "") throw new Exception("The strip's mood reads \"" + clingy + "\" (wanted \"" + want + "\") and with no mood \"" + none + "\".");
                }
                finally { Personalities.Attitude = moodWas; }
                bool paid = pet.Pay("A proper meal") && pet.Heading == "Points: 115";
                // The Tamagotchi page's Wash button washes her through the pet game, paid like its menu item.
                mainframe.PetPress(2);
                if (!until(() => pet.Heading == "Points: 100")) throw new Exception("The Tamagotchi page's Wash didn't wash her through the pet game: " + pet.Heading);
                // Her right-click Interactions: Give gift after Feed, the Mainframe Gifts list's own gifts, a pick from it given
                // and paid as the Mainframe's is.
                // In the real order: her menu's own Opening fills Interactions, the mods' hook prices, Give gift opened last.
                menu.Show(new Point(40, 40));
                interactionsItem.ShowDropDown();
                giftItem.ShowDropDown();
                Application.DoEvents();
                string acts = "", priceGaps = "";
                foreach (ToolStripItem one in interactionsItem.DropDownItems) if (one.Available) acts += (acts.Length == 0 ? "" : " / ") + one.Text;
                string wantActs = "Touch / " + feedItem.Text + " / Give gift / " + restItem.Text + " / Wash", giftNames = "";
                foreach (ToolStripItem one in giftItem.DropDownItems) giftNames += (giftNames.Length == 0 ? "" : ", ") + one.Text;
                ToolStripMenuItem giftCopy = giftItem.DropDownItems.Count > 0 ? giftItem.DropDownItems[0] as ToolStripMenuItem : null;
                ToolStripMenuItem petGifts = PetList("gift");
                for (int i = 0; petGifts != null && i < petGifts.DropDownItems.Count && i < giftItem.DropDownItems.Count; i++)
                {
                    ToolStripMenuItem theirs = petGifts.DropDownItems[i] as ToolStripMenuItem, ours = giftItem.DropDownItems[i] as ToolStripMenuItem;
                    if (theirs != null && ours != null && (theirs.ShortcutKeyDisplayString != ours.ShortcutKeyDisplayString || theirs.Enabled != ours.Enabled)) priceGaps += " " + ours.Text;
                }
                int giftCost;
                bool costRead = giftCopy != null && int.TryParse(giftCopy.ShortcutKeyDisplayString, out giftCost) && giftCost > 0;
                giftCost = costRead ? int.Parse(giftCopy.ShortcutKeyDisplayString) : 0;
                if (costRead && giftCopy.Enabled) giftCopy.PerformClick();
                if (menu.Visible) menu.Close();
                bool giftGiven = costRead && until(() => pet.Heading == "Points: " + (100 - giftCost)) && ((INeonHost)host).Store.Get("gifts", "") == "trinket:4";
                if (acts != wantActs || giftNames != mainframe.RingListFor("comfort") || priceGaps.Length > 0 || !giftGiven)
                    throw new Exception("Her Interactions' Give gift went wrong: priced unlike the Mainframe's:" + (priceGaps.Length > 0 ? priceGaps : " none") + ", reads " + acts + " (wanted " + wantActs + "), gifts " + giftNames + " (the Mainframe's " + mainframe.RingListFor("comfort") + "), the first priced " + costRead + ", given and paid " + giftGiven + " (" + pet.Heading + ", " + ((INeonHost)host).Store.Get("gifts", "") + ")");
                checks.Add("PASS her right-click Interactions read Touch, Feed, Give gift, Sleep or Wake, Wash; Give gift, opened after her menu and the mods' hook as for real, lists the Mainframe Gifts list's own gifts at the same prices and greying, and a trinket picked from it is given and paid as the Mainframe's is");
                ((INeonHost)host).Store.Set("points", 20.0);
                bool shortOf = !pet.CanPay("A proper meal") && !pet.Pay("A proper meal") && pet.Heading == "Points: 20";
                ((INeonHost)host).Store.Set("no points", true);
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
                    flips = !giving.Checked && ((INeonHost)host).Store.Flag("no gifts", false) && ModToggle(TamagotchiMod, null, "Gift giving") == "off";
                    giving.PerformClick();
                    flips = flips && giving.Checked && !((INeonHost)host).Store.Flag("no gifts", false) && ModToggle(TamagotchiMod, null, "Gift giving") == "on";
                    // Set turns a row as a click would.
                    ((INeonHost)host).Toggles.Set("Gift giving", false);
                    flips = flips && !giving.Checked && ((INeonHost)host).Store.Flag("no gifts", false) && ModToggle(TamagotchiMod, null, "Gift giving") == "off";
                    ((INeonHost)host).Toggles.Set("Gift giving", true);
                    flips = flips && giving.Checked && !((INeonHost)host).Store.Flag("no gifts", false);
                }
                if (preferences.ModToggles != null) preferences.ModToggles.RemoveAll(one => one != null && one.StartsWith(TamagotchiMod + "\t", StringComparison.Ordinal));
                bool opened = rows && flips && find("Tamagotchi...") == null && !HasModOptions(TamagotchiMod);
                if (!survived || !priced || !given || !paid || !shortOf || !free || !opened)
                    throw new Exception("The Tamagotchi mod went wrong: the moved points kept and spent " + survived + " (" + pet.Heading + "), gifts priced " + priced + ", a trinket given and counted " + given + " (worth " + worth + ")"
                        + ", a meal paid " + paid + ", a meal it can't pay for refused " + shortOf + ", free with points off " + free + ", its Toggles row (Feeding, Gift giving, Points; a flip kept) and no window " + rows + " / " + flips + " / " + opened);
                checks.Add("PASS the Tamagotchi mod as it ships: laid in off the first time only; her Tamagotchi menu reads points, Wash her, Give gift, with no window item; the built-in game's points, gifts and parts move into its store once, turn it on and clear the old settings; it starts as her pet with those points and five gifts in her Tamagotchi menu, its Feeding, Gift giving and Points switches in its Toggles row, a flip reaching its store and kept with her settings, prices her food from its points, washes her from the Tamagotchi page's Wash button, pays for a trinket and counts it, says it can't pay for a meal when short, and is free with points off; the Mainframe strip's heading carries its points and each ring lists what fills its need (food, gifts, a wash, her rest, a pat), the food and gift rings' tips say when she was fed and what she was given, and her right-click menu has no Tamagotchi part");
            }
            finally
            {
                preferences = prefsWas;
                mainframe.ModAsk = askWas;
                mods.Clear();
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }

        private static void CheckHouseHarvest(object pet, INeonHost her, List<string> checks)
        {
            var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            Func<string, object[], object> run = (method, args) => pet.GetType().GetMethod(method, hidden).Invoke(pet, args);
            var backup = new Dictionary<string,string>();
            foreach (string key in new[] { "fridge", "cockerels", "pocket", "no points", "cents carried", "earned this week", "fancy", "coop feed" })
                backup[key] = her.Store.Get(key, null);
            try
            {
                her.Store.Set("pocket", 100);
                her.Store.Set("no points", false);
                her.Store.Set("cents carried", 0);
                her.Store.Set("fancy", "");
                var food = new List<string[]>();
                Action<string, double> pick = (name, number) => run("Harvest", new object[] { food, name, 28, number });
                Action save = () => run("KeepFridge", new object[] { food });
                Func<List<string[]>> read = () => (List<string[]>)run("Fridge", null);
                for (int day = 0; day < 6; day++) { pick("eggs", 1); save(); food = read(); }
                if (her.Store.Number("pocket", 0) != 100) throw new Exception("Her first carton was sold.");
                pick("eggs", 6);
                save();
                if (her.Store.Number("pocket", 0) != 102 || read().Count != 1 || read()[0][2] != "6")
                    throw new Exception("She did not keep six eggs and earn half price on six.");
                food.Add((string[])run("NewRow", new object[] { "eggs", 28, 6.0, 6.0 }));
                save();
                food = read();
                if (food.Count != 2) throw new Exception("Her bought eggs merged with her own laying.");
                pick("eggs", 1);
                if (her.Store.Number("pocket", 0) != 102) throw new Exception("Sold a bought carton or a single egg.");
                if (!food.Exists(row => row[2] == "6" && !row[3].EndsWith("/home"))) throw new Exception("The harvest displaced her bought carton.");
                var dishes = (System.Collections.IList)run("ParseRecipes", new object[] { "## Two eggs\n- eggs: 1\n- eggs: 1\n## Choice\n- carrot or eggs: 1" });
                var oneEgg = new List<string[]> { (string[])run("NewRow", new object[] { "eggs", 28, 1.0, 0.0 }) };
                if (run("PlanGroceries", new object[] { dishes[0], new List<string>(), oneEgg, null }) != null)
                    throw new Exception("She used the same egg twice.");
                var selected = new List<string>();
                var purchases = (Dictionary<string, int>)run("PlanGroceries", new object[] { dishes[1], new List<string> { "eggs" }, new List<string[]>(), selected });
                if (purchases == null || purchases.Count != 1 || purchases["eggs"] != 1 || selected[0] != "eggs")
                    throw new Exception("She chose the ingredient missing from the shop.");
                checks.Add("PASS House kitchen chooses stocked alternatives and counts repeated ingredients once per portion.");
                food.Clear();
                pick("carrot", 2);
                if (her.Store.Number("cents carried", 0) != 0.5) throw new Exception("Lost half a point from her carrots.");
                DateTime now = DateTime.UtcNow;
                string grown = now.AddDays(-113).Ticks.ToString(), young = now.AddDays(-2).Ticks.ToString();
                her.Store.Set("cockerels", grown + ";" + young);
                her.Store.Set("fridge", "chicken|" + now.AddDays(1).Ticks + "|2|2/1");
                run("GrowRoosters", new object[] { now });
                if (her.Store.Get("cockerels", "") != grown + ";" + young) throw new Exception("Full fridge cost her a bird.");
                her.Store.Set("fridge", "");
                run("GrowRoosters", new object[] { now });
                run("GrowRoosters", new object[] { now });
                if (her.Store.Get("cockerels", "") != young || read().Count != 1 || read()[0][2] != "1")
                    throw new Exception("A grown bird must become exactly one portion.");
                checks.Add("PASS House surplus lots, mixed stock, earnings, growing birds and full fridge.");
            }
            finally
            {
                foreach (var entry in backup) if (entry.Value == null) her.Store.Remove(entry.Key); else her.Store.Set(entry.Key, entry.Value);
            }
        }

        // Neoni, Tamagotchi grown into her home: switched on, it takes Tamagotchi's place, and lays and reads her groceries
        // and recipes.
        private void SmokeNeoniMod(List<string> checks, string output, bool settingsOnly = false, bool banterOnly = false)
        {
            string fresh = System.IO.Path.Combine(output, banterOnly ? "laid-house-banter" : settingsOnly ? "laid-house-settings" : "laid-house-practice");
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
            Func<string[]> newsWas = ModHost.NewsStandIn;
            bool checkingWas = Keyless.CheckingModReplies;
            Keyless.CheckingModReplies = true;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                // Her news a fixed list here, so no step waits on the live feeds.
                ModHost.NewsStandIn = () => new[] { "Library opens late: Its doors stay open until nine on weekdays (Stand-in News)", "Bridge repainted: Work finishes ahead of the holidays (Stand-in News)" };
                mods.Clear();
                mods.LayHerPack();
                if (banterOnly) CheckPrivateRequests(checks, output, true);
                if (!mainframe.ImportMod(tama)) throw new Exception("Tamagotchi was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != TamagotchiMod; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                // Points she had in Tamagotchi carry into Neoni as it takes its place.
                ModHost tamaHost = Array.Find(LiveHosts(), one => one.Id == TamagotchiMod);
                if (tamaHost != null) { ((INeonHost)tamaHost).Store.Set("points", 123.0); ((INeonHost)tamaHost).Store.Set("no points", false); }
                // As on an update: Neoni starting for the first time, with no store of its own yet (laid in on, it may have
                // started here before Tamagotchi had any points).
                string previous = System.IO.Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                // Keep the prior smoke's drawing book together with its store. Only reuse the installed art.
                if (System.IO.Directory.Exists(previous))
                {
                    string snapshot = System.IO.Path.Combine(fresh, "previous-house-" + Guid.NewGuid().ToString("N"));
                    System.IO.Directory.Move(previous, snapshot);
                    System.IO.Directory.CreateDirectory(previous);
                    string artWas = System.IO.Path.Combine(snapshot, "art");
                    if (System.IO.Directory.Exists(artWas)) System.IO.Directory.Move(artWas, System.IO.Path.Combine(previous, "art"));
                }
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
                if (banterOnly)
                {
                    CheckVisibleHouseBanter(checks);
                    CheckPrivateRequests(checks, output);
                    return;
                }
                mainframe.CheckInlineOptions("neoni", output);
                checks.Add("PASS Neoni's six need rates appear under its switches in Settings and changing Energy updates the pet");
                if (settingsOnly)
                {
                    object resident = mods.Pet;
                    INeonHost owner = (INeonHost)Array.Find(LiveHosts(), h => h.Id == "neoni");
                    CheckHouseHarvest(resident, owner, checks);
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                    Func<string, object[], object> run = (method, args) => resident.GetType().GetMethod(method, flags).Invoke(resident, args);
                    var busy = resident.GetType().GetField("asking", flags);
                    object oldBusy = busy.GetValue(resident);
                    bool oldFree = CheckFreeOff;
                    try
                    {
                        if (!(bool)run("DrawingDue", null)) throw new Exception("Her first drawing sheet was never due.");
                        CheckFreeOff = true;
                        busy.SetValue(resident, true);
                        run("Practise", null);
                        object book = run("DrawingPractice", null);
                        if ((int)run("DrawingPart", new[] { book }) != 1 || owner.Store.Number("sheets drawn", 0) != 1)
                            throw new Exception("Her first drawing did not persist and unlock lines.");
                        foreach (string stroke in new[] { "contours", "plants", "insects", "animals", "cylinders", "objects" })
                            using (var sheet = (Bitmap)run("DrawSheet", new object[] { "study", stroke, 0.5, 17 }))
                                sheet.Save(System.IO.Path.Combine(output, "practice-" + stroke + ".png"));
                        checks.Add("PASS House first sheet saved, lesson reopened and six later construction studies rendered.");
                    }
                    finally { busy.SetValue(resident, oldBusy); CheckFreeOff = oldFree; }
                    return;
                }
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
                    List<Mainframe.Tool> inFun = mainframe.Tools().FindAll(one => one.Section == "fun" && (one.Short == "Tamagotchi" || one.Short == "Neoni House"));
                    string names = string.Join(", ", inFun.ConvertAll(one => one.Short).ToArray());
                    if (names != "Tamagotchi, Neoni House") throw new Exception("Neoni's tile isn't beside Tamagotchi's in Fun: " + names);
                    using (Bitmap page = new Bitmap(mainframe.Width, mainframe.Height))
                    {
                        mainframe.DrawToBitmap(page, new Rectangle(Point.Empty, page.Size));
                        page.Save(System.IO.Path.Combine(output, "neoni-tiles.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    // A few things in her fridge, so her house shows them as she would.
                    ModHost townHost = Array.Find(LiveHosts(), one => one.Id == "neoni");
                    long soon = DateTime.UtcNow.AddDays(2.5).Ticks, later = DateTime.UtcNow.AddDays(30).Ticks;
                    if (townHost != null) ((INeonHost)townHost).Store.Set("fridge", "eggs|" + later + "|1;milk|" + soon + "|1;rice|" + later + "|8;carrot|" + later + "|1;apple|" + soon + "|1");
                    // A long recipe first on her General shelf, the kind she may find later, to see it fit: its title on two
                    // lines, its steps running on to a second spread.
                    string laidRecipes = System.IO.File.ReadAllText(recipes);
                    int firstBook = laidRecipes.IndexOf("\n## ", StringComparison.Ordinal) + 1;
                    string longOne = "## Slow cooked lemon and garlic chicken with roasted root veggies\n\nshelf: General\nsize: big meal\nserves: 4\ntime: 4 h 30\n\n"
                        + "- chicken: 4 pieces\n- lemon: 2\n- garlic: 6 cloves\n- potato: 4\n- carrot: 3\n- onion: 2\n- olive oil: a good splash\n- fresh herbs: a handful\n\n";
                    for (int step = 1; step <= 9; step++) longOne += step + ". Turn the oven to a steady heat, then work through this long step slowly so the words run well past one line on the page and keep going a while longer.\n";
                    System.IO.File.WriteAllText(recipes, laidRecipes.Substring(0, firstBook) + longOne + "\n" + laidRecipes.Substring(firstBook));
                    Mainframe.Tool neoni = inFun.Find(one => one.Short == "Neoni House");
                    Func<string, Form> shown = delegate(string what)
                    {
                        for (int i = 0; i < 60; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Form now = mainframe.ModPageShown;
                        if (now == null) throw new Exception("Neoni's " + what + " didn't open.");
                        // A Back key sits at its page's top right: level with the top, nothing on the page further right.
                        foreach (Control back in FindAll<Control>(now).FindAll(one => one.Visible && one.Text == "Back" && one.Parent != null))
                        {
                            int right = 0;
                            foreach (Control part in back.Parent.Controls) if (part != back && part.Visible) right = Math.Max(right, part.Right);
                            if (back.Top != 0 || back.Right < right) throw new Exception("Neoni's " + what + " has its Back key at " + back.Bounds + ", not at the top right (content to " + right + ").");
                        }
                        return now;
                    };
                    Func<Form, int, Mainframe.Drawers> slid = delegate(Form window, int key)
                    {
                        Mainframe.Drawers found = FindDrawers(window);
                        if (found == null) throw new Exception("Neoni's window has no drawers.");
                        // Keys whose contents open in a window joined underneath: picked, it's there, nothing slides.
                        if (found.KeysOnly != null)
                        {
                            if (found.Picked == key) found.Pick(key);
                            found.Pick(key);
                            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            if (found.Picked != key || mainframe.JoinedShown("below") == null) throw new Exception("Neoni's key " + key + " didn't open its window underneath.");
                            return found;
                        }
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
                    // A window's controls and those of the windows joined to it.
                    Func<Form, List<Control>> joinedToo = delegate(Form window)
                    {
                        List<Control> all = FindAll<Control>(window);
                        foreach (string side in new[] { "below", "right" }) { Form joined = mainframe.JoinedShown(side); if (joined != null) all.AddRange(FindAll<Control>(joined)); }
                        return all;
                    };
                    Action<Form, string> press = delegate(Form window, string name)
                    {
                        Control cell = joinedToo(window).Find(one => one.Visible && (one.AccessibleName == name || one.Text == name));
                        if (cell == null) throw new Exception("Neoni has no " + name + " to press.");
                        clickOf.Invoke(cell, new object[] { EventArgs.Empty });
                    };
                    // Her house: the plan, then the fridge drawer sliding open and shut as the window grows and shrinks.
                    neoni.Open();
                    Form house = shown("house");
                    string houseFacts = brain.HouseContext();
                    if (!houseFacts.Contains("Activity:") || !houseFacts.Contains("Coop:") || !houseFacts.Contains("Fridge:") || !brain.BanteringSystem().Contains(houseFacts))
                        throw new Exception("Open House facts did not reach chat and Banter: " + houseFacts);
                    Snap(house, System.IO.Path.Combine(output, "neoni-window.png"));
                    // Her at her garden bed, where watering and picking put her, drawn in front of it: neoni-garden-bed.png.
                    {
                        // The Neoni that draws this house: the one its plan asks to draw her.
                        System.Reflection.BindingFlags mine = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                        PictureBox planNow = FindAll<PictureBox>(house).Find(one => one.GetType().Name == "PlanView");
                        if (planNow == null) throw new Exception("Neoni's house has no plan to stand her in.");
                        object atBed = ((Delegate)planNow.GetType().GetField("Over", mine).GetValue(planNow)).Target;
                        Point bedSpot = ((Dictionary<string, Point>)atBed.GetType().GetField("Usables", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null))["garden bed"];
                        Point bedAt = (Point)atBed.GetType().GetMethod("NearestFloor", mine).Invoke(atBed, new object[] { bedSpot });
                        ((List<Point>)atBed.GetType().GetField("route", mine).GetValue(atBed)).Clear();
                        atBed.GetType().GetField("herAt", mine).SetValue(atBed, bedAt);
                        atBed.GetType().GetField("herTarget", mine).SetValue(atBed, bedAt);
                        atBed.GetType().GetField("herLooks", mine).SetValue(atBed, bedSpot);
                        // Her plan drawn again as its quarter-second step draws it, with what stands in front of her where she is.
                        { Image was = planNow.Image; planNow.Image = (Image)atBed.GetType().GetMethod("Plan", mine).Invoke(atBed, null); if (was != null) was.Dispose(); }
                        for (int i = 0; i < 20; i++) { house.Refresh(); Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Point stood = (Point)atBed.GetType().GetField("herAt", mine).GetValue(atBed);
                        Snap(house, System.IO.Path.Combine(output, "neoni-garden-bed.png"));
                        if (stood != bedAt) throw new Exception("Neoni didn't stay at her garden bed for its picture: at " + stood + ", not " + bedAt);
                    }
                    // At 150% too, her window grown with her Mainframe.
                    house.Close();
                    if (brain.HouseContext() != "") throw new Exception("Closed House was still in chat");
                    checks.Add("PASS House facts reach chat and Banter only while open");
                    mainframe.LayoutScale(144, 100);
                    try { neoni.Open(); Form grown = shown("house"); Snap(grown, System.IO.Path.Combine(output, "neoni-window-150.png")); grown.Close(); }
                    finally { mainframe.LayoutScale(0, 0); }
                    neoni.Open();
                    house = shown("house");
                    // Her plan: the mouse wheel zooms it in about the mouse and a left drag moves it about.
                    Control planView = FindAll<Control>(house).Find(one => one.GetType().Name == "PlanView");
                    if (planView == null) throw new Exception("Neoni's house has no plan view.");
                    System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    Func<string, object> read = delegate(string name) { return planView.GetType().GetProperty(name, any).GetValue(planView, null); };
                    planView.GetType().GetMethod("Wheel", any).Invoke(planView, new object[] { new Point(planView.Width / 2, planView.Height / 2), 120 });
                    planView.GetType().GetMethod("Wheel", any).Invoke(planView, new object[] { new Point(planView.Width / 2, planView.Height / 2), 120 });
                    float zoomed = (float)read("Zoom");
                    PointF before = (PointF)read("Offset");
                    planView.GetType().GetMethod("Drag", any).Invoke(planView, new object[] { 40, 25 });
                    PointF after = (PointF)read("Offset");
                    if (zoomed <= 1.2f || after.X <= before.X || after.Y <= before.Y) throw new Exception("Neoni's plan didn't zoom and move: zoom " + zoomed + ", from " + before + " to " + after);
                    for (int i = 0; i < 4; i++) planView.GetType().GetMethod("Wheel", any).Invoke(planView, new object[] { new Point(planView.Width / 2, planView.Height / 2), -120 });
                    if ((float)read("Zoom") != 1f) throw new Exception("Neoni's plan didn't zoom back out to whole: " + read("Zoom"));
                    // Her fridge opens in a window joined under her house, which stays its size; picked again, it shuts.
                    int tallWas = house.Height;
                    Mainframe.Drawers drawers = slid(house, 0);
                    Form below = mainframe.JoinedShown("below");
                    if (house.Height != tallWas || below.Left != house.Left || below.Top != house.Bottom || below.Width != house.Width)
                        throw new Exception("Neoni's fridge didn't open joined under her house: house " + house.Bounds + " (was " + tallWas + " tall), fridge " + below.Bounds);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-drawer.png"));
                    drawers.Pick(0);
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (drawers.Picked != -1 || mainframe.JoinedShown("below") != null) throw new Exception("Neoni's fridge didn't shut: picked " + drawers.Picked);
                    // Without her free brains she isn't fed or hungry: Neoni's Feeding is off until they're back.
                    CheckFreeOff = true;
                    bool feedingWithout = mods.Pet != null && mods.Pet.Feeding;
                    CheckFreeOff = false;
                    if (mods.Pet == null || feedingWithout || !mods.Pet.Feeding) throw new Exception("Neoni's feeding didn't follow her free brains: " + (mods.Pet == null ? "no pet" : "on without them " + feedingWithout + ", with them " + mods.Pet.Feeding));
                    // Her writing sessions: 15 minutes to 4 hours by her passion and energy, ended by hand here.
                    object pet = mods.Pet;
                    System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
                    pet.GetType().GetMethod("StartSession", hidden).Invoke(pet, null);
                    double sessionLong = ((INeonHost)townHost).Store.Number("session minutes", -1);
                    bool sitting = (bool)pet.GetType().GetProperty("InSession", hidden).GetValue(pet, null);
                    string said = (string)pet.GetType().GetMethod("HoursMinutes", hidden).Invoke(null, new object[] { 80.0 });
                    pet.GetType().GetMethod("EndSession", hidden).Invoke(pet, new object[] { "the check" });
                    bool stillSitting = (bool)pet.GetType().GetProperty("InSession", hidden).GetValue(pet, null);
                    if (sessionLong < 15 || sessionLong > 240 || !sitting || stillSitting || said != "1 H 20")
                        throw new Exception("Neoni's writing session went wrong: " + sessionLong + " minutes, in it " + sitting + ", after ending " + stillSitting + ", 80 minutes said " + said);
                    // A worn skin's own walking sheet (house_her.png) is the one her house draws; taken off, hers comes back.
                    string sheetSkin = System.IO.Path.Combine(output, "house-sheet-skin");
                    System.IO.Directory.CreateDirectory(sheetSkin);
                    using (Bitmap sheet = new Bitmap(2048, 2048, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics paper = Graphics.FromImage(sheet)) paper.Clear(Color.FromArgb(255, 250, 10, 240));
                        sheet.Save(System.IO.Path.Combine(sheetSkin, Mods.HouseSheet), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    string skinWas = SkinFolder;
                    string[] layersWas = SkinAccessories;
                    Func<Color> herPixel = delegate
                    {
                        pet.GetType().GetMethod("LookAtHer", hidden).Invoke(pet, null);
                        Bitmap current = (Bitmap)pet.GetType().GetProperty("HerSheet", hidden).GetValue(pet, null);
                        // Without a model pack there is no longer a bundled fallback sheet.
                        return current == null ? Color.Empty : current.GetPixel(40, 40);
                    };
                    Color wornPixel, offPixel;
                    try
                    {
                        SkinFolder = sheetSkin; SkinAccessories = new string[0];
                        wornPixel = herPixel();
                        SkinFolder = null;
                        offPixel = herPixel();
                    }
                    finally { SkinFolder = skinWas; SkinAccessories = layersWas; pet.GetType().GetMethod("LookAtHer", hidden).Invoke(pet, null); }
                    Func<Color, bool> isTest = one => one.A > 200 && one.R > 200 && one.G < 60 && one.B > 190;
                    if (!isTest(wornPixel) || isTest(offPixel)) throw new Exception("Neoni's house didn't draw the worn skin's sheet, or didn't go back to hers: worn " + wornPixel + ", off " + offPixel);
                    // One column of stills, front, back, left and right, is read too.
                    using (Bitmap column = new Bitmap(512, 2048, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics paper = Graphics.FromImage(column)) paper.Clear(Color.FromArgb(255, 250, 10, 240));
                        column.Save(System.IO.Path.Combine(sheetSkin, Mods.HouseSheet), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Color columnPixel;
                    try { SkinFolder = sheetSkin; SkinAccessories = new string[0]; columnPixel = herPixel(); }
                    finally { SkinFolder = skinWas; SkinAccessories = layersWas; pet.GetType().GetMethod("LookAtHer", hidden).Invoke(pet, null); }
                    if (!isTest(columnPixel)) throw new Exception("Neoni's house didn't draw a one-column sheet of stills: " + columnPixel);
                    checks.Add("PASS Neoni House draws worn 2048 walking and 512 by 2048 still sheets and releases them when unworn");
                    // Her thoughts: the Thinking key opens them joined to her house's right; again, they shut. Lonely, it is on
                    // her mind there.
                    DesktopNeon.PetStats.Raise("social", -100);
                    // A thought of hers first, so what she weighed is there too.
                    for (int tries = 0; townHost != null && tries < 20 && ((INeonHost)townHost).Store.Get("weighing", "").Length == 0; tries++)
                    {
                        DesktopNeon.PetStats.Raise("energy", 100);
                        ((INeonHost)townHost).Store.Set("busy until", "");
                        pet.GetType().GetMethod("ThingsToDo", hidden).Invoke(pet, null);
                    }
                    press(house, "Thinking");
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    Form thoughts = mainframe.JoinedShown("right");
                    if (thoughts == null || thoughts.Left != house.Right || thoughts.Top != house.Top || thoughts.Height != house.Height) throw new Exception("Neoni's thoughts didn't open joined to her house's right: " + (thoughts == null ? "none" : thoughts.Bounds.ToString()) + " beside " + house.Bounds);
                    if (!FindAll<Control>(thoughts).Exists(one => one.Text == "NOW") || !FindAll<Control>(thoughts).Exists(one => one.Text == "HER PLAN")) throw new Exception("Neoni's thoughts have no NOW or HER PLAN.");
                    // What she weighed shows whenever she has weighed something (a thought can end before it, busy or chatting).
                    if (townHost != null && ((INeonHost)townHost).Store.Get("weighing", "").Length > 0 && !FindAll<Control>(thoughts).Exists(one => one.Text == "WEIGHING & URGENCY")) throw new Exception("Neoni's thoughts don't show what she weighed.");
                    if (DesktopNeon.PetStats.Running() && DesktopNeon.PetStats.Level("social") < 40 && !FindAll<Control>(thoughts).Exists(one => one.Text == "Lonely")) throw new Exception("Neoni's thoughts don't say she's lonely with her social at " + DesktopNeon.PetStats.Level("social") + ".");
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-thoughts.png"));
                    // Her thoughts' weighing colour and the brain map's two follow her Mainframe palette: each moves when the
                    // palette does, and the palette is put back as it was.
                    {
                        string[] named = { "Weighing", "Brain map rings", "Brain map quiet" };
                        Color[] usual = { Color.FromArgb(5, 217, 232), Color.FromArgb(64, 64, 86), Color.FromArgb(150, 150, 165) };
                        Color[] toned = new Color[3];
                        for (int i = 0; i < 3; i++) toned[i] = AddonColours.Declare("neoni", named[i], usual[i]);
                        string[] entries = Neon.Names;
                        Color?[] kept = new Color?[Neon.MainframeEntries];
                        List<string> stayed = new List<string>();
                        try
                        {
                            for (int i = 0; i < Neon.MainframeEntries; i++) { kept[i] = Neon.TheirOwn(entries[i]); Neon.Theirs(entries[i], Color.FromArgb(255, 200, 120, 20)); }
                            for (int i = 0; i < 3; i++) if (AddonColours.Declare("neoni", named[i], usual[i]).ToArgb() == toned[i].ToArgb()) stayed.Add(named[i]);
                        }
                        finally { for (int i = 0; i < Neon.MainframeEntries; i++) Neon.Theirs(entries[i], kept[i]); }
                        if (stayed.Count > 0) throw new Exception("Neoni's colours didn't follow her palette: " + string.Join(", ", stayed.ToArray()));
                    }
                    // Her keys in front of whatever shares their row: a picture drawn from the window draws siblings in reverse order,
                    // so this reads the real stacking instead.
                    {
                        Control key = FindAll<Control>(house).Find(one => one.Text == "Brain map" && one.Visible);
                        List<string> over = new List<string>();
                        for (Control at = key; at != null && at.Parent != null && !(at.Parent is Form); at = at.Parent)
                            for (int i = 0; i < at.Parent.Controls.GetChildIndex(at); i++)
                            {
                                Control front = at.Parent.Controls[i];
                                if (front.Visible && front.Bounds.IntersectsWith(at.Bounds)) over.Add(front.GetType().Name + " \"" + front.Text + "\"");
                            }
                        if (key == null || over.Count > 0) throw new Exception("Neoni's Brain map key is covered on screen" + (key == null ? ": no key" : " by " + string.Join(", ", over.ToArray())));
                    }
                    // Her brain map in Thinking's place: her eight, the two circles, her asks; Thinking comes back after it. With a task
                    // on, its DPI laid out as her eight are, a blank line before them.
                    ((INeonHost)townHost).Store.Set("picked", "look for work");
                    press(house, "Brain map");
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    Form mapped = mainframe.JoinedShown("right");
                    if (mapped == null || !FindAll<Control>(mapped).Exists(one => one.Text == "HER ASKS") || !FindAll<Control>(mapped).Exists(one => one.Text == "Stress") || FindAll<Control>(mapped).Exists(one => one.Text == "HER PLAN"))
                        throw new Exception("Neoni's brain map didn't open in her thoughts' place with her stats and asks");
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-brain-map.png"));
                    {
                        Func<string, Control> at = delegate(string name) { return FindAll<Control>(mapped).Find(one => one.Text == name && one is Label); };
                        Control drive = at("Drive"), passion = at("Passion"), interest = at("Interest"), energy = at("Energy"), stimulation = at("Stimulation");
                        if (drive == null || passion == null || interest == null || energy == null || stimulation == null || drive.Left != energy.Left || interest.Left != energy.Left
                            || passion.Left != stimulation.Left || passion.Top != drive.Top || interest.Top <= drive.Top || energy.Top - interest.Top < 2 * (interest.Top - drive.Top))
                            throw new Exception("Neoni's brain map DPI isn't laid out as her eight: " + string.Join(", ", Array.ConvertAll(new[] { drive, passion, interest, energy, stimulation }, one => one == null ? "none" : one.Text + " " + one.Location)));
                    }
                    // DPI in every task: a game is Gaming, tidying keeping things neat, each with its three, rolled for her.
                    System.Reflection.MethodInfo topicOf = pet.GetType().GetMethod("TaskTopic", hidden), dpiOf = pet.GetType().GetMethod("TaskDpi", hidden);
                    double[] gaming = dpiOf == null ? null : (double[])dpiOf.Invoke(pet, new object[] { "game" });
                    if (topicOf == null || (string)topicOf.Invoke(pet, new object[] { "game" }) != "Gaming" || (string)topicOf.Invoke(pet, new object[] { "tidy" }) != "Keeping things neat"
                        || gaming == null || gaming.Length != 3 || Array.Exists(gaming, one => one < 0 || one > 1))
                        throw new Exception("Neoni's tasks don't read their DPI: game " + (topicOf == null ? "none" : topicOf.Invoke(pet, new object[] { "game" })) + ", three " + (gaming == null ? "none" : string.Join(",", Array.ConvertAll(gaming, one => one.ToString("0.00")))));
                    // Drive leans every pick: a chore by its drive; one that weighs its drive already, and her journal, as they weighed.
                    System.Reflection.MethodInfo leaned = pet.GetType().GetMethod("Leaned", hidden);
                    double[] neat = (double[])dpiOf.Invoke(pet, new object[] { "tidy" });
                    double tidyLean = leaned == null ? -1 : (double)leaned.Invoke(pet, new object[] { "tidy", 1.0 }), storyLean = leaned == null ? -1 : (double)leaned.Invoke(pet, new object[] { "story", 1.0 }), journalLean = leaned == null ? -1 : (double)leaned.Invoke(pet, new object[] { "journal", 1.0 });
                    if (leaned == null || neat == null || Math.Abs(tidyLean - (0.5 + neat[0])) > 1e-9 || storyLean != 1 || journalLean != 1)
                        throw new Exception("Neoni's picks aren't leaned by their drive: tidy " + tidyLean + " (drive " + (neat == null ? "none" : neat[0].ToString(System.Globalization.CultureInfo.InvariantCulture)) + "), story " + storyLean + ", journal " + journalLean);
                    // Exercise and music are done as the kind she is most driven to; a thing an upgrade added has its own topic.
                    string exercised = (string)topicOf.Invoke(pet, new object[] { "exercise" }), played = (string)topicOf.Invoke(pet, new object[] { "music" });
                    if (Array.IndexOf(new[] { "Gym training", "Yoga", "Calisthenics", "Running" }, exercised) < 0 || Array.IndexOf(new[] { "Pop music", "Lo-fi beats", "Synthwave", "Electronic music", "Karaoke" }, played) < 0)
                        throw new Exception("Neoni's exercise and music aren't the topics that offer them: " + exercised + ", " + played);
                    if (townHost != null)
                    {
                        object addable = null;
                        foreach (object one in (System.Collections.IEnumerable)pet.GetType().GetField("upgrades", hidden).GetValue(pet))
                            if ((int)one.GetType().GetField("Tier").GetValue(one) == 0 && (string)one.GetType().GetField("Spot").GetValue(one) != "garden") { addable = one; break; }
                        if (addable != null)
                        {
                            string thingName = (string)addable.GetType().GetField("Name").GetValue(addable), thingsWere = ((INeonHost)townHost).Store.Get("upgrade things", "");
                            ((INeonHost)townHost).Store.Set("upgrade things", thingName);
                            try
                            {
                                if ((string)topicOf.Invoke(pet, new object[] { thingName }) != (string)addable.GetType().GetField("Topic").GetValue(addable) || (double)pet.GetType().GetMethod("Gives", hidden).Invoke(pet, new object[] { thingName }) <= 0 && ((INeonHost)townHost).Pet.Stat("stimulation") < 70)
                                    throw new Exception("A thing an upgrade added (" + thingName + ") isn't used as her wants are: topic " + topicOf.Invoke(pet, new object[] { thingName }));
                            }
                            finally { ((INeonHost)townHost).Store.Set("upgrade things", thingsWere); }
                            // Her upgrades carry her drive, passion and interest in their topic: drive whole, the other two at a quarter.
                            object crafted = null;
                            foreach (object one in (System.Collections.IEnumerable)pet.GetType().GetField("upgrades", hidden).GetValue(pet))
                                if ((string)one.GetType().GetField("Spot").GetValue(one) == "craft room" && !string.IsNullOrEmpty((string)one.GetType().GetField("Topic").GetValue(one))) { crafted = one; break; }
                            string topic = crafted == null ? null : (string)crafted.GetType().GetField("Topic").GetValue(crafted);
                            int[] three = topic == null ? null : ((INeonHost)townHost).Personality.LifeDpi(topic);
                            int cost = crafted == null ? 0 : (int)pet.GetType().GetMethod("UpgradeCost", hidden).Invoke(pet, new object[] { crafted });
                            double pulled = crafted == null ? -1 : (double)pet.GetType().GetMethod("UpgradePull", hidden).Invoke(pet, new object[] { crafted });
                            double wanted = three == null ? -2 : (0.3 + three[0] / 100.0 + (three[1] + three[2]) / 400.0) / (1 + cost / 1000.0);
                            int tier = crafted == null ? 0 : (int)crafted.GetType().GetField("Tier").GetValue(crafted);
                            if (tier > 0 && tier == (int)pet.GetType().GetMethod("Level", hidden).Invoke(pet, new object[] { "craft room" })) wanted *= 0.5;
                            if (Math.Abs(pulled - wanted) > 1e-9)
                                throw new Exception("An upgrade's pull didn't carry her drive, passion and interest in its topic (" + (topic ?? "no craft room upgrade") + "): " + pulled + " for " + wanted);
                        }
                    }
                    press(house, "Brain map");
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (mainframe.JoinedShown("right") != null) throw new Exception("Neoni's thoughts didn't shut.");
                    // Her computer: its apps, and the groceries she orders from it, a website: kinds on the left, that kind's
                    // stock on the right, her cart under them with today's order.
                    if (townHost != null)
                    {
                        ((INeonHost)townHost).Store.Set("order day", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                        ((INeonHost)townHost).Store.Set("order", "carrot|2|2;garlic|1|1");
                    }
                    slid(house, 1);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-computer.png"));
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
                    // Scrolled to the bottom of one aisle, the next aisle's rows start at its top, with no gap above them to scroll up into.
                    ScrollPanel stockBox = FindAll<ScrollPanel>(stockList)[0];
                    stockBox.AutoScrollPosition = new Point(0, 100000);
                    Application.DoEvents();
                    int scrolledTo = -stockBox.AutoScrollPosition.Y;
                    typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(dairy, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    string firstNow = FindAll<Control>(stockList).Find(one => one.GetType().Name == "WhoRow").Text;
                    if (firstNow == firstWas) throw new Exception("Picking Dairy & eggs left the stock as it was: " + firstNow);
                    Control topRow = FindAll<Control>(stockList).Find(one => one.GetType().Name == "WhoRow");
                    if (scrolledTo <= 0 || topRow.Top + -stockBox.AutoScrollPosition.Y != 0 || stockBox.DisplayRectangle.Height > Math.Max(stockBox.ClientSize.Height, LowestRow(stockList, stockBox) + 4))
                        throw new Exception("Neoni's shop list left a gap above its rows after switching aisles: scrolled " + scrolledTo + ", first row at " + topRow.Top + ", list " + stockBox.DisplayRectangle.Height + " tall");
                    Snap(store, System.IO.Path.Combine(output, "neoni-aisle.png"));
                    // A click puts one in her cart and Buy pays for it from their points, into her fridge (her own buys
                    // come from her pocket).
                    INeonHost shop = (INeonHost)townHost;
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
                    INeonHost her = (INeonHost)townHost;
                    if (her == null) throw new Exception("Neoni isn't running.");
                    her.Store.Set("bought wants", "");
                    her.Store.Set("saving for", "Neon fridge magnets");
                    her.Store.Set("parcel of", "");
                    // Short of her week's bills she doesn't buy it, with food money over.
                    her.Store.Set("owing", 0);
                    her.Store.Set("pocket", 80);
                    // Her minute's food check off while her pocket is counted, so a meal doesn't spend it.
                    her.Store.Set("no feeding", true);
                    her.Store.Set("pocket minutes", 0);
                    // Her jobs site: its tile on her computer opens what job boards showed her and the jobs she has.
                    string jobsFile = System.IO.Path.Combine(her.Folder, "work.md");
                    System.IO.File.WriteAllText(jobsFile, "# Her work\n\n## Openings\n- Pastel creature adoptables | adoptable | 15 | piece | 5 | A small shop wants five pastel creature designs.\n"
                        + "- Local news writer, Adelaide | article | 0.30 | word | 600 | A short piece on a local event.\n\n## Jobs\n- Product catalogue data entry | data entry | 31 | hour | 10 | 0 | A shop's products entered.\n");
                    neoni.Open();
                    house = shown("house for jobs");
                    slid(house, 1);
                    if (joinedToo(house).Find(one => one.AccessibleName == "Jobs") == null) throw new Exception("Neoni's computer has no Jobs.");
                    press(house, "Jobs");
                    Form jobsPage = shown("jobs");
                    Snap(jobsPage, System.IO.Path.Combine(output, "neoni-jobs.png"));
                    Lined(jobsPage, "Neoni's jobs site");
                    jobsPage.Close();
                    // Odd jobs: her text boxes framed with her slim bar, none with Windows' own scrollbar.
                    neoni.Open();
                    house = shown("house for odd jobs");
                    slid(house, 1);
                    press(house, "Odd jobs");
                    Form oddJobs = shown("odd jobs");
                    List<Control> oddParts = FindAll<Control>(oddJobs);
                    if (oddParts.FindAll(one => one is Mainframe.ModTextBox).Count != 2 || oddParts.Exists(one => one is TextBox && ((TextBox)one).ScrollBars != ScrollBars.None) || oddParts.FindAll(one => one is SlimBar && one.Visible).Count < 2)
                        throw new Exception("Neoni's odd jobs aren't two of her text boxes with her slim bars.");
                    Snap(oddJobs, System.IO.Path.Combine(output, "neoni-odd-jobs.png"));
                    // A job given and done: their text in her box, Ask her, and it comes back done, paid, with Copy.
                    {
                        string oddFolder = System.IO.Path.Combine(((INeonHost)townHost).Folder, "odd-jobs");
                        if (System.IO.Directory.Exists(oddFolder)) System.IO.Directory.Delete(oddFolder, true);
                        ((INeonHost)townHost).Store.Set("points", 500.0);
                        TextBox typed = FindAll<TextBox>(oddJobs).Find(one => one.Visible && !one.ReadOnly);
                        if (typed == null) throw new Exception("Neoni's odd jobs have no box to give her text in.");
                        typed.Text = "teh cat sat on the mat and it were happy";
                        for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        press(oddJobs, "Ask her");
                        for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        string[] kept = System.IO.Directory.Exists(oddFolder) ? System.IO.Directory.GetFiles(oddFolder, "*.md") : new string[0];
                        string keptText = kept.Length == 1 ? System.IO.File.ReadAllText(kept[0]) : "";
                        Control copyKey = FindAll<Control>(oddJobs).Find(one => one.Visible && one.Text == "Copy");
                        if (kept.Length != 1 || keptText.IndexOf("state: done", StringComparison.Ordinal) < 0 || copyKey == null)
                            throw new Exception("Neoni's odd job wasn't done and kept with Copy: " + kept.Length + " kept, " + keptText.Replace("\n", " | "));
                        Snap(oddJobs, System.IO.Path.Combine(output, "neoni-odd-jobs-done.png"));
                    }
                    oddJobs.Close();
                    System.IO.File.Delete(jobsFile);
                    neoni.Open();
                    house = shown("house");
                    slid(house, 1);
                    if (joinedToo(house).Find(one => one.AccessibleName == "Wants") == null) throw new Exception("Neoni's computer has no Wants.");
                    press(house, "Wants");
                    Form wantsPage = shown("wants");
                    Snap(wantsPage, System.IO.Path.Combine(output, "neoni-wants.png"));
                    Lined(wantsPage, "Neoni's wants");
                    slid(wantsPage, 0);
                    SnapJoined(wantsPage, mainframe, System.IO.Path.Combine(output, "neoni-wishlist.png"));
                    wantsPage.Close();
                    for (int i = 0; i < 10; i++) townHost.RunTimers(60);
                    if (her.Store.Get("bought wants", "") != "" || her.Store.Number("pocket", -1) < 80)
                        throw new Exception("Neoni bought a want out of her rent money: bought " + her.Store.Get("bought wants", "") + ", pocket " + her.Store.Number("pocket", -1));
                    // Her bills and food money kept back (442 and 40, up to 60 for a careful one) and the want's price over it.
                    her.Store.Set("pocket", 522);
                    for (int i = 0; i < 10; i++) townHost.RunTimers(60);
                    string boughtNow = her.Store.Get("bought wants", ""), today = DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
                    if (!boughtNow.StartsWith("Neon fridge magnets|") || her.Store.Get("parcel of", "") != "Neon fridge magnets" || her.Store.Number("pocket", -1) < 510 || her.Store.Number("pocket", -1) > 514)
                        throw new Exception("Neoni didn't buy the want she saved for with her pocket: bought " + boughtNow + ", parcel " + her.Store.Get("parcel of", "") + ", pocket " + her.Store.Number("pocket", -1));
                    // A want bought makes no gift count more for a while: gifts count as they always do.
                    if (her.Store.Get("glad until", "") != "") throw new Exception("A want bought still makes her gifts count more for a while: until " + her.Store.Get("glad until", ""));
                    // A food she wanted to try: bought from her pocket and eaten, not shelved as a thing.
                    her.Store.Set("saving for", "Dragon fruit");
                    her.Store.Set("pocket", 512);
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
                    try { ((INeonHost)townHost).Pet.Tended("fullness", 3); } catch (ArgumentException) { tendedFood = false; }
                    if (tendedFood) throw new Exception("Pet.Tended took fullness, which only Pet.Ate fills.");
                    // Her news in a check run: the stand-in's list when there is one, else none, the live feeds never read.
                    {
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<string[]> standWas = ModHost.NewsStandIn;
                        string[] given = null, none = null;
                        try
                        {
                            DesktopNeon.Keyless.On = delegate { return true; };
                            ((INeonHost)townHost).Brain.News(delegate(string[] got) { given = got; });
                            for (int i = 0; i < 200 && given == null; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            ModHost.NewsStandIn = null;
                            System.Reflection.FieldInfo fetched = typeof(ModHost).GetField("newsAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                            object fetchedWas = fetched.GetValue(null);
                            DateTime asked = DateTime.UtcNow;
                            ((INeonHost)townHost).Brain.News(delegate(string[] got) { none = got; });
                            for (int i = 0; i < 200 && none == null; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            if (given == null || given.Length != 2 || given[0].IndexOf("Library opens late", StringComparison.Ordinal) < 0 || none == null || none.Length != 0 || !fetched.GetValue(null).Equals(fetchedWas) || DateTime.UtcNow - asked > TimeSpan.FromSeconds(4))
                                throw new Exception("Her news in a check run went wrong: stand-in " + (given == null ? "none" : given.Length.ToString()) + ", without it " + (none == null ? "none" : none.Length.ToString()));
                        }
                        finally { DesktopNeon.Keyless.On = freeWas; ModHost.NewsStandIn = standWas; }
                        checks.Add("PASS her news in a check run: the stand-in's list when there is one, else none, the live feeds never read");
                    }
                    // The news for her articles: a feed's items as "title: summary", markup and spacing gone, untitled ones dropped.
                    string[] news = ModHost.ReadFeed("<rss><channel><item><title>Rain &amp; wind</title><description>&lt;p&gt;Storms  hit &lt;b&gt;today&lt;/b&gt;&lt;/p&gt;</description></item><item><title></title></item><item><title>Fair opens</title></item></channel></rss>");
                    if (news.Length != 2 || news[0] != "Rain & wind: Storms hit today" || news[1] != "Fair opens") throw new Exception("The news feed read wrong: " + string.Join(" | ", news));
                    // An Atom feed (The Conversation's) read the same way.
                    string[] atom = ModHost.ReadFeed("<feed xmlns=\"http://www.w3.org/2005/Atom\"><entry><title>Reef study</title><summary>Corals &lt;i&gt;recover&lt;/i&gt;</summary></entry></feed>");
                    if (atom.Length != 1 || atom[0] != "Reef study: Corals recover") throw new Exception("An Atom news feed read wrong: " + string.Join(" | ", atom));
                    // A gathering feed names the outlet after its titles and in its summaries: neither reaches her.
                    string[] gathered = ModHost.ReadFeed("<rss><channel><item><title>Well-known band plays free - Example News</title><description>&lt;a href=\"x\"&gt;Well-known band plays free&lt;/a&gt;&amp;nbsp;&lt;font&gt;Example News&lt;/font&gt;</description></item></channel></rss>", true);
                    if (gathered.Length != 1 || gathered[0] != "Well-known band plays free") throw new Exception("A gathering feed's outlet was kept: " + string.Join(" | ", gathered));
                    // Her article judged by a brain other than the one that wrote it, her own brain's word beside it, both named in her
                    // jobs row, and what they said kept as a lesson for her next piece, with the news-writing know-how she carries.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        INeonHost me = (INeonHost)townHost;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        string writer = DesktopNeon.Keyless.Engines[0].Name, judgedBy = null, ownAsked = null, judgesFile = null;
                        string judgesStory = "";
                        for (int i = 0; i < 8; i++) judgesStory += "The storm reached the town on Tuesday and neighbours cleaned up the streets together. ";
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (system.StartsWith("You are the editor", StringComparison.Ordinal)) { judgedBy = one.Name; return "ACCURATE: 90\nDECISION: ACCEPT\nPAY: 50\nNOTE: True to the report."; }
                                if (system.Contains("learning to write news articles")) return "LESSON: lead with what happened on Tuesday.";
                                return "Okay.";
                            };
                            DesktopNeon.Keyless.OwnBrain = delegate(string system, string words)
                            {
                                // Her other asks meanwhile can rest every free brain, so her own answers the lesson too.
                                if (system.Contains("learning to write news articles")) return "LESSON: lead with what happened on Tuesday.";
                                if (!system.StartsWith("You are the editor", StringComparison.Ordinal)) return null;
                                ownAsked = words;
                                return "ACCURATE: 80\nDECISION: ACCEPT\nPAY: 0\nNOTE: The day is right.";
                            };
                            Type projectType = pet.GetType().GetNestedType("Project", every);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)pet.GetType().GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            judgesFile = System.IO.Path.Combine(folder, "article-check-judges.md");
                            projectType.GetField("File").SetValue(made, judgesFile);
                            projectType.GetField("Title").SetValue(made, "Storm Tuesday");
                            projectType.GetField("Kind").SetValue(made, "article");
                            projectType.GetField("Topic").SetValue(made, "the news");
                            projectType.GetField("State").SetValue(made, "finished");
                            ((List<string>)projectType.GetField("Facts").GetValue(made)).Add("Storm hits the town: Crews clean up on Tuesday");
                            ((List<string>)projectType.GetField("Parts").GetValue(made)).Add("Article");
                            ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                            ((List<int>)projectType.GetField("Done").GetValue(made)).Add(1);
                            ((List<string>)projectType.GetField("Written").GetValue(made)).Add(judgesStory);
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(made)).Add(0);
                            me.Store.Set("writer " + System.IO.Path.GetFileName(judgesFile), writer);
                            pet.GetType().GetMethod("Pitch", every, null, new[] { projectType }, null).Invoke(pet, new[] { made });
                            string notesFile = System.IO.Path.Combine(me.Folder, "skills", "article.md");
                            for (int i = 0; i < 800 && !(me.Store.Get("editor " + System.IO.Path.GetFileName(judgesFile), "").StartsWith("Accepted", StringComparison.Ordinal)
                                && System.IO.File.Exists(notesFile) && System.IO.File.ReadAllText(notesFile).Contains("lead with what happened on Tuesday")); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            string verdict = me.Store.Get("editor " + System.IO.Path.GetFileName(judgesFile), "");
                            System.Collections.IDictionary work = (System.Collections.IDictionary)pet.GetType().GetMethod("ReadWork", every).Invoke(pet, null);
                            string[] row = ((List<string[]>)work["Done"]).Find(one => one.Length > 4 && one[0] == "Storm Tuesday");
                            string know = (string)pet.GetType().GetMethod("Know", every).Invoke(pet, new object[] { "news-articles" });
                            string notes = System.IO.File.Exists(notesFile) ? System.IO.File.ReadAllText(notesFile) : "";
                            List<string> missed = new List<string>();
                            if (judgedBy == null || judgedBy == writer) missed.Add("judged by " + (judgedBy ?? "nobody") + ", the writer being " + writer);
                            if (ownAsked == null || verdict.IndexOf("her own brain: 80%, The day is right", StringComparison.Ordinal) < 0) missed.Add("her own brain's word missing: " + verdict);
                            if (verdict.IndexOf("(judged by ", StringComparison.Ordinal) < 0 || row == null || row[4].IndexOf("(judged by ", StringComparison.Ordinal) < 0) missed.Add("the judges aren't named in her jobs row");
                            if (notes.IndexOf("lead with what happened on Tuesday", StringComparison.Ordinal) < 0) missed.Add("no lesson kept in her article notes");
                            if (know.IndexOf("The news first", StringComparison.Ordinal) < 0) missed.Add("her news-writing know-how isn't there");
                            if (missed.Count > 0) throw new Exception("Her article's judges went wrong: " + string.Join("; ", missed.ToArray()));
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            if (judgesFile != null) try { System.IO.File.Delete(judgesFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her article over sittings, as her novels are: one on the go is carried on a part at a time from what she wrote,
                    // the brain's lead-in left out; it isn't taken for her novel meanwhile; its close finishes it, the parts one piece.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        string sessionFile = null, heard = "";
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (system.StartsWith("You are the editor", StringComparison.Ordinal)) return "ACCURATE: 90\nDECISION: ACCEPT\nPAY: 40\nNOTE: True to the report.";
                                if (!system.Contains("writing your article")) return "Okay.";
                                lock (this) heard += words + "\n";
                                return system.Contains("Write its close")
                                    ? "Here's the close:\n---\nThat is where the storm leaves us, swept up and still standing together."
                                    : "Okay, here's the next part:\n---\nMy take: the town pulled together, and that matters more than any storm does.";
                            };
                            Type projectType = pet.GetType().GetNestedType("Project", every);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)pet.GetType().GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            sessionFile = System.IO.Path.Combine(folder, "article-check-sessions.md");
                            projectType.GetField("File").SetValue(made, sessionFile);
                            projectType.GetField("Title").SetValue(made, "Storm Week");
                            projectType.GetField("Kind").SetValue(made, "article");
                            projectType.GetField("Topic").SetValue(made, "the news");
                            projectType.GetField("State").SetValue(made, "writing");
                            ((List<string>)projectType.GetField("Facts").GetValue(made)).Add("Storm hits the town: Crews clean up on Tuesday");
                            foreach (string part in new[] { "The report", "My take", "The close" })
                            {
                                ((List<string>)projectType.GetField("Parts").GetValue(made)).Add(part);
                                ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                                ((List<int>)projectType.GetField("Done").GetValue(made)).Add(part == "The report" ? 1 : 0);
                            }
                            ((List<string>)projectType.GetField("Written").GetValue(made)).Add("The storm reached the town on Tuesday and crews cleaned up the streets.");
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(made)).Add(0);
                            pet.GetType().GetMethod("SaveProject", every).Invoke(pet, new[] { made });
                            object novel = pet.GetType().GetMethod("Writing", every).Invoke(pet, null);
                            bool notNovel = novel == null || (string)projectType.GetField("File").GetValue(novel) != sessionFile;
                            Func<object> reread = () => pet.GetType().GetMethod("ReadProject", every).Invoke(pet, new object[] { sessionFile });
                            Func<int> written = () => { object now = reread(); return now == null ? -1 : ((List<string>)projectType.GetField("Written").GetValue(now)).Count; };
                            pet.GetType().GetField("asking", every).SetValue(pet, false);
                            pet.GetType().GetMethod("Article", every).Invoke(pet, null);
                            for (int i = 0; i < 400 && written() < 2; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            object middle = reread();
                            string middleState = middle == null ? "gone" : (string)projectType.GetField("State").GetValue(middle);
                            int middleCount = written();
                            // Before its close it's read whole once, a sitting of its own.
                            for (int sit = 0; sit < 3 && (string)projectType.GetField("State").GetValue(reread()) != "finished"; sit++)
                            {
                                for (int i = 0; i < 400 && (bool)pet.GetType().GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                pet.GetType().GetMethod("Article", every).Invoke(pet, null);
                                for (int i = 0; i < 400 && ((bool)pet.GetType().GetField("asking", every).GetValue(pet) || i < 10); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            }
                            object done = reread();
                            List<string> parts = (List<string>)projectType.GetField("Parts").GetValue(done), body = (List<string>)projectType.GetField("Written").GetValue(done);
                            string whole = body.Count > 0 ? body[0] : "";
                            List<string> missed = new List<string>();
                            if (!notNovel) missed.Add("her article on the go was taken for her novel");
                            if (middleCount != 2 || middleState != "writing") missed.Add("its second part wasn't kept with it still on the go: " + middleCount + " written, " + middleState);
                            if (heard.IndexOf("crews cleaned up the streets", StringComparison.Ordinal) < 0) missed.Add("the next part wasn't asked from what she wrote");
                            if ((string)projectType.GetField("State").GetValue(done) != "finished" || parts.Count != 1 || body.Count != 1) missed.Add("its close didn't finish it as one piece: " + parts.Count + " parts, " + body.Count + " written");
                            if (whole.IndexOf("crews cleaned up", StringComparison.Ordinal) < 0 || whole.IndexOf("pulled together", StringComparison.Ordinal) < 0 || whole.IndexOf("still standing together", StringComparison.Ordinal) < 0) missed.Add("the finished piece lost a part: " + whole);
                            if (whole.IndexOf("Okay", StringComparison.Ordinal) >= 0 || whole.IndexOf("Here's", StringComparison.Ordinal) >= 0 || whole.IndexOf("---", StringComparison.Ordinal) >= 0) missed.Add("the brain's lead-in was kept: " + whole);
                            if (missed.Count > 0) throw new Exception("Her article over sittings went wrong: " + string.Join("; ", missed.ToArray()));
                            checks.Add("PASS her article over sittings: one on the go is carried on a part at a time from what she wrote, without the brain's lead-in, and isn't taken for her novel; its close finishes it as one piece, all three parts in it");
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            if (sessionFile != null) try { System.IO.File.Delete(sessionFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her article made sure of: a part read as needing more gets another passage giving what was missing; read whole
                    // before its close, it gains the part it asked for; finished only when every part is done and the close lands.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        string moreFile = null;
                        int takeReads = 0;
                        string stillNeeds = "";
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (system.StartsWith("You are the editor", StringComparison.Ordinal)) return "ACCURATE: 90\nDECISION: ACCEPT\nPAY: 40\nNOTE: Fine.";
                                if (system.Contains("Read it whole")) return "ADD: Background";
                                if (system.Contains("Read one of its parts")) return words.Contains("\"My take\"") && ++takeReads == 1 ? "MORE: what the neighbours saw" : "DONE";
                                if (!system.Contains("writing your article")) return "Okay.";
                                if (system.Contains("Write its close")) return "That is where the storm leaves us, swept up and still standing together.";
                                if (system.Contains("\"Background\"")) return "Storms like this have come through the town before, and each time it rebuilt.";
                                if (system.Contains("It still needs:")) { stillNeeds = system; return "The neighbours saw crews and families out with brooms at first light, side by side."; }
                                return "My take: the town pulled together, and that matters more than any storm does.";
                            };
                            Type petType = pet.GetType();
                            Type projectType = petType.GetNestedType("Project", every);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)petType.GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            moreFile = System.IO.Path.Combine(folder, "article-check-more.md");
                            projectType.GetField("File").SetValue(made, moreFile);
                            projectType.GetField("Title").SetValue(made, "Storm Week Again");
                            projectType.GetField("Kind").SetValue(made, "article");
                            projectType.GetField("Topic").SetValue(made, "the news");
                            projectType.GetField("State").SetValue(made, "writing");
                            ((List<string>)projectType.GetField("Facts").GetValue(made)).Add("Storm hits the town: Crews clean up on Tuesday");
                            foreach (string part in new[] { "The report", "My take", "The close" })
                            {
                                ((List<string>)projectType.GetField("Parts").GetValue(made)).Add(part);
                                ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                                ((List<int>)projectType.GetField("Done").GetValue(made)).Add(part == "The report" ? 1 : 0);
                            }
                            ((List<string>)projectType.GetField("Written").GetValue(made)).Add("The storm reached the town on Tuesday and crews cleaned up the streets.");
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(made)).Add(0);
                            petType.GetMethod("SaveProject", every).Invoke(pet, new[] { made });
                            INeonHost me = (INeonHost)townHost;
                            me.Store.Remove("read whole article-check-more.md");
                            me.Store.Remove("more article-check-more.md");
                            Func<object> reread = () => petType.GetMethod("ReadProject", every).Invoke(pet, new object[] { moreFile });
                            Func<string> state = () => (string)projectType.GetField("State").GetValue(reread());
                            for (int round = 0; round < 8 && state() != "finished"; round++)
                            {
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                petType.GetMethod("Article", every).Invoke(pet, null);
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            }
                            object done = reread();
                            string whole = ((List<string>)projectType.GetField("Written").GetValue(done)).Count > 0 ? ((List<string>)projectType.GetField("Written").GetValue(done))[0] : "";
                            int take = whole.IndexOf("My take", StringComparison.Ordinal), saw = whole.IndexOf("neighbours saw", StringComparison.Ordinal), background = whole.IndexOf("Storms like this", StringComparison.Ordinal), close = whole.IndexOf("still standing together", StringComparison.Ordinal);
                            if (state() != "finished" || take < 0 || saw < take || background < saw || close < background || stillNeeds.IndexOf("what the neighbours saw", StringComparison.Ordinal) < 0)
                                throw new Exception("Her article made sure of went wrong: " + state() + ", " + whole);
                            checks.Add("PASS her article made sure of: a part read as needing more gets another passage giving what was missing, read whole before its close it gains the part asked for, and it's finished once every part is done and the close lands");
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            if (moreFile != null) try { System.IO.File.Delete(moreFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her story made sure of: each part read against its heading, a part short of it given more, finished once the
                    // last reads done; her timers held meanwhile, so her 90 s pick can't clear asking mid-step.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        string storyFile = null;
                        int middleReads = 0, endReads = 0, wholeReads = 0;
                        bool endNeeds = false, ranHeld = false;
                        INeonHost me = (INeonHost)townHost;
                        try
                        {
                            townHost.TimersHeld = true;
                            me.Timers.After(0.05, delegate { ranHeld = true; });
                            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            if (ranHeld) throw new Exception("Neoni's timers ran while held for her story's step.");
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (system.Contains("Read it whole")) { wholeReads++; return "ADD: The storm"; }
                                if (system.StartsWith("You read a part of a story", StringComparison.Ordinal))
                                {
                                    if (words.Contains("\"The middle\"") && ++middleReads == 1) return "MORE: what the lighthouse looked like";
                                    if (words.Contains("\"The end\"") && ++endReads == 1) return "MORE: how she got home";
                                    return "DONE";
                                }
                                if (!system.Contains("writing your own")) return "Okay.";
                                if (words.Contains("The part still needs: how she got home")) { endNeeds = true; return "Her boots crunched on gravel past the harbour gate until her own green door appeared."; }
                                if (words.Contains("The part still needs: what the lighthouse looked like")) return "Its paint was peeling in long curls, and gulls nested under the rusty railing above.";
                                if (words.Contains("this part, \"The storm\"")) return words.Contains("This step: The storm, 2 of") ? "Rain hammered every pane while thunder rolled across distant hills." : words.Contains("This step: The storm, 3 of") ? "By dawn puddles shone silver, quiet after such noise." : "The storm came in over the bay, and the lamp kept turning all night long.";
                                if (words.Contains("this part, \"The end\"")) return "She walked home along the cliff path as the sun came up over the water.";
                                return "The lighthouse stood white and tall on the rocks, its windows bright with the evening light.";
                            };
                            Type petType = pet.GetType();
                            Type projectType = petType.GetNestedType("Project", every);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)petType.GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            storyFile = System.IO.Path.Combine(folder, "story-check-more.md");
                            projectType.GetField("File").SetValue(made, storyFile);
                            projectType.GetField("Title").SetValue(made, "The Lamp on the Rocks");
                            projectType.GetField("Kind").SetValue(made, "short story");
                            projectType.GetField("Topic").SetValue(made, "the sea");
                            projectType.GetField("Blurb").SetValue(made, "A keeper's night by the sea.");
                            projectType.GetField("State").SetValue(made, "writing");
                            foreach (string part in new[] { "The start", "The middle", "The end" })
                            {
                                ((List<string>)projectType.GetField("Parts").GetValue(made)).Add(part);
                                ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                                ((List<int>)projectType.GetField("Done").GetValue(made)).Add(part == "The start" ? 1 : 0);
                            }
                            ((List<string>)projectType.GetField("Written").GetValue(made)).Add("The keeper climbed the stairs as the evening came in.");
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(made)).Add(0);
                            petType.GetMethod("SaveProject", every).Invoke(pet, new[] { made });
                            me.Store.Remove("read whole story-check-more.md");
                            me.Store.Remove("more story-check-more.md");
                            Func<object> reread = () => petType.GetMethod("ReadProject", every).Invoke(pet, new object[] { storyFile });
                            Func<string> state = () => (string)projectType.GetField("State").GetValue(reread());
                            System.Reflection.MethodInfo next = petType.GetMethod("Next", every, null, new[] { projectType }, null);
                            for (int round = 0; round < 16 && state() != "finished"; round++)
                            {
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                next.Invoke(pet, new[] { reread() });
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            }
                            object done = reread();
                            List<string> parts = (List<string>)projectType.GetField("Parts").GetValue(done);
                            List<int> partNeeds = (List<int>)projectType.GetField("Needs").GetValue(done), doneOf = (List<int>)projectType.GetField("Done").GetValue(done);
                            string storySaid = state() + ", parts " + string.Join("/", parts.ToArray()) + ", needs " + string.Join("/", partNeeds.ConvertAll(x => x.ToString()).ToArray()) + ", done " + string.Join("/", doneOf.ConvertAll(x => x.ToString()).ToArray()) + ", reads " + middleReads + "/" + endReads + "/" + wholeReads;
                            bool allDone = true;
                            for (int i = 0; i < partNeeds.Count && i < doneOf.Count; i++) if (doneOf[i] < partNeeds[i]) allDone = false;
                            if (state() != "finished" || string.Join("/", parts.ToArray()) != "The start/The middle/The storm/The end" || partNeeds[1] != 2 || partNeeds[2] < 1 || partNeeds[2] > 3 || partNeeds[3] != 2
                                || !allDone || wholeReads != 1 || endReads != 2 || !endNeeds)
                                throw new Exception("Her story made sure of went wrong: " + storySaid);
                            // Let go, her timer held meanwhile runs within a few seconds.
                            townHost.TimersHeld = false;
                            for (int i = 0; i < 160 && !ranHeld; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            if (!ranHeld) throw new Exception("Neoni's timers didn't run again once let go after her story's step.");
                            checks.Add("PASS her story made sure of, her timers held for it and running again after: a part read as needing more gets another passage giving what was missing, the last part too, read whole before its last part it gains one part sized by her interest, and it's finished once the last part is read as done (" + storySaid + ")");
                        }
                        finally
                        {
                            townHost.TimersHeld = false;
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            me.Store.Remove("read whole story-check-more.md");
                            me.Store.Remove("more story-check-more.md");
                            if (storyFile != null) try { System.IO.File.Delete(storyFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her writing in steps: places kept by moves, each step asked with its neighbours and place, a passage in the wrong
                    // place set aside, a thin step split, Ahead from the plan, a dropped piece put away, a blog post in steps;
                    // worn Cortani is named and carried.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        Type petType = pet.GetType();
                        string folder = (string)petType.GetProperty("WritingFolder", every).GetValue(pet, null);
                        string stepFile = System.IO.Path.Combine(folder, "the-lantern-walk.md"), heldFile = System.IO.Path.Combine(folder, "held-check.md"), blogFile = null;
                        int calls = 0, placeWrong = 0, splits = 0, storySteps = 0, blogSteps = 0;
                        string heard = "", firstAsk = null, planSystem = null, passageSystem = null;
                        INeonHost me = (INeonHost)townHost;
                        // She wears a model pack's personality, Cortani: every ask her writing makes names Cortani and carries
                        // who Cortani is, never a fixed Capri.
                        string wornWas = DesktopNeon.Brain.PersonalityPath, worn = System.IO.Path.Combine(output, "worn-cortani", DesktopNeon.Brain.PersonalityName);
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(worn));
                        System.IO.File.WriteAllText(worn, "<!--\nname=Cortani\n-->\n\n## Who she is\nYou are Cortani, a small glowing blue hologram who loves stars.\n\n## How she talks\nCalm and dry.\n");
                        DesktopNeon.Brain.PersonalityPath = worn;
                        // A passage of about 90 words no other passage shares, so none reads as a repeat.
                        Func<int, string> passage = delegate(int n)
                        {
                            System.Text.StringBuilder made = new System.Text.StringBuilder("Mina");
                            for (int i = 0; i < 90; i++) made.Append(" w").Append(n).Append('x').Append(i);
                            return made.Append('.').ToString();
                        };
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                lock (this)
                                {
                                    if (system.StartsWith("You plan a piece of writing for Cortani", StringComparison.Ordinal) && (planSystem = system) != null)
                                        return "TITLE: The Lantern Walk\nBLURB: Mina takes her lantern out. It goes on down the river.\nLEAD: Mina\nPOV: third person\nTENSE: past\nPLACE: the kitchen\n"
                                            + "FACT: Mina has a red lantern\nAREA: Morning\nSTART: the kitchen | Mina\nSTEP: (the kitchen) Mina lights the red lantern\nSTEP: (the garden) Mina waters the beans\n"
                                            + "END: she heads for the gate\nAREA: Evening\nSTART: the river | Mina\nSTEP: (the river) Mina floats the lantern\nEND: the lantern drifts away";
                                    if (system.StartsWith("You plan a piece of writing in small steps", StringComparison.Ordinal)) { splits++; return "STEP: (the kitchen) Mina fills the can\nSTEP: (the garden) Mina waters the beans by the fence"; }
                                    if (system.StartsWith("You check a passage of a story", StringComparison.Ordinal))
                                    {
                                        if (words.Contains("\nStep: ") && ++storySteps == 1) return "STEP: WRONG";
                                        return words.Contains("Place: the river") && ++placeWrong <= 3 ? "FACTS: OK\nNAME: OK\nVOICE: OK\nPLACE: WRONG" : "FACTS: OK\nNAME: OK\nVOICE: OK\nPLACE: OK";
                                    }
                                    if (system.StartsWith("Check this passage against its step", StringComparison.Ordinal))
                                        return ++blogSteps == 1 ? "STEP: WRONG" : "STEP: OK";
                                    if (system.StartsWith("Read this finished piece as an editor", StringComparison.Ordinal))
                                        return "LESSON: Link each lantern scene through a change in the light.";
                                    if (system.Contains("Read it whole")) return "WHOLE";
                                    if (system.StartsWith("You read a part of a story", StringComparison.Ordinal)) return "DONE";
                                    if (system.Contains("Plan it before it is written")) return "TITLE: Lantern Tips\nSTEP: picking a lantern\nSTEP: lighting it safely";
                                    if (system.Contains("Write only the part of it the step given covers"))
                                    {
                                        if (blogSteps == 0) return "Turn the telescope toward the farthest planet for a clear view.";
                                        return words.Contains("step 1 of 2") ? "Pick a lantern with a sturdy handle and a glass that sits snugly in its frame." : "Light it outdoors, keep it upright and never leave it burning alone.";
                                    }
                                    if (!system.Contains("writing your own")) return "Okay.";
                                    if (passageSystem == null) passageSystem = system;
                                    heard += words + "\n";
                                    if (firstAsk == null) firstAsk = words;
                                    // The move to the garden comes back thin once, so it is split.
                                    if (words.Contains("This step: Mina waters the beans.") && splits == 0) return "Mina walked out.";
                                    return passage(++calls);
                                }
                            };
                            Type projectType = petType.GetNestedType("Project", every);
                            System.IO.Directory.CreateDirectory(folder);
                            System.IO.File.WriteAllText(heldFile, "# Neon Dreams and the Midnight Snooze-Shift\n\nkind: novel\ntopic: neon\nstate: writing\nblurb: Held.\n\n## Plan\n\n- 0/2 Start\n\n## Set in stone\n\n## Written\n\n");
                            if (System.IO.File.Exists(stepFile)) System.IO.File.Delete(stepFile);
                            me.Store.Remove("read whole the-lantern-walk.md");
                            object onGo = petType.GetMethod("Writing", every).Invoke(pet, null);
                            string droppedTo = System.IO.Path.Combine((string)petType.GetProperty("DroppedFolder", every).GetValue(pet, null), "held-check.md");
                            bool heldPassed = (onGo == null || (string)projectType.GetField("Title").GetValue(onGo) != "Neon Dreams and the Midnight Snooze-Shift") && !System.IO.File.Exists(heldFile) && System.IO.File.Exists(droppedTo);
                            try { System.IO.File.Delete(droppedTo); } catch (System.IO.IOException) { }
                            petType.GetField("asking", every).SetValue(pet, false);
                            petType.GetMethod("PlanPiece", every).Invoke(pet, new object[] { "short story", "lanterns", null });
                            for (int i = 0; i < 400 && !System.IO.File.Exists(stepFile); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            string planned = System.IO.File.Exists(stepFile) ? System.IO.File.ReadAllText(stepFile) : "";
                            Func<object> reread = () => petType.GetMethod("ReadProject", every).Invoke(pet, new object[] { stepFile });
                            Func<string> state = () => { object now = reread(); return now == null ? "gone" : (string)projectType.GetField("State").GetValue(now); };
                            System.Reflection.MethodInfo next = petType.GetMethod("Next", every, null, new[] { projectType }, null);
                            List<string> aheadSeen = new List<string>();
                            for (int round = 0; round < 16 && planned.Length > 0 && state() == "writing"; round++)
                            {
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                next.Invoke(pet, new[] { reread() });
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                object memory = petType.GetMethod("ReadMemory", every).Invoke(pet, new object[] { "book: The Lantern Walk" });
                                aheadSeen.AddRange((List<string>)memory.GetType().GetField("Ahead").GetValue(memory));
                            }
                            string ended = System.IO.File.Exists(stepFile) ? System.IO.File.ReadAllText(stepFile) : "";
                            // A blog post in steps: planned, each step written in turn, shelved as one post.
                            for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            petType.GetMethod("BlogPost", every).Invoke(pet, null);
                            for (int i = 0; i < 400 && (bool)petType.GetField("asking", every).GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            string work = (string)petType.GetProperty("WorkFolder", every).GetValue(pet, null);
                            // A blog post is her own writing, shelved with it, never left in her work.
                            string[] blogs = System.IO.Directory.GetFiles(folder, "blog-lantern-tips*.md");
                            string[] leftInWork = System.IO.Directory.Exists(work) ? System.IO.Directory.GetFiles(work, "blog-lantern-tips*.md") : new string[0];
                            blogFile = blogs.Length > 0 ? blogs[0] : null;
                            string blog = blogFile != null ? System.IO.File.ReadAllText(blogFile) : "";
                            List<string> missed = new List<string>();
                            if (storySteps < 2 || ended.Contains("Mina w1x0 ")) missed.Add("a story passage outside its step stayed");
                            if (blogSteps != 3 || blog.Contains("telescope")) missed.Add("a post step did not get one retry");
                            foreach (string kind in new[] { "books", "blog post" })
                            {
                                string path = (string)petType.GetMethod("SkillFile", every).Invoke(pet, new object[] { kind });
                                for (int i = 0; i < 200 && !System.IO.File.Exists(path); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                if (!System.IO.File.Exists(path) || System.IO.File.ReadAllText(path).Split(new[] { "Link each lantern scene" }, StringSplitOptions.None).Length != 2)
                                    missed.Add("the finished " + kind + " did not teach her once");
                            }
                            if (leftInWork.Length > 0) missed.Add("the blog post was left in her work: " + leftInWork[0]);
                            if (!heldPassed) missed.Add("the dropped piece was taken up or not put away");
                            const string cortaniWho = "Who Cortani is, in her own words: You are Cortani, a small glowing blue hologram who loves stars.";
                            // An ask that has her be "you" carries who she is in the same person.
                            const string cortaniYou = "Who you are, in your own words: You are Cortani, a small glowing blue hologram who loves stars.";
                            if (me.Name != "Cortani" || planSystem == null || planSystem.IndexOf(cortaniWho, StringComparison.Ordinal) < 0 || passageSystem == null
                                || !passageSystem.StartsWith("You are Cortani, writing your own", StringComparison.Ordinal) || passageSystem.IndexOf(cortaniYou, StringComparison.Ordinal) < 0
                                || planSystem.IndexOf("Capri", StringComparison.Ordinal) >= 0 || passageSystem.IndexOf("Capri", StringComparison.Ordinal) >= 0)
                                missed.Add("with Cortani worn, her writing's asks didn't name Cortani and carry who she is: " + me.Name + " / " + planSystem + " / " + passageSystem);
                            if (planned.IndexOf("## Steps", StringComparison.Ordinal) < 0 || planned.IndexOf("## Now", StringComparison.Ordinal) < 0 || planned.IndexOf("- Lead: Mina", StringComparison.Ordinal) < 0) missed.Add("the plan wasn't kept in steps with its lead: " + planned);
                            if (planned.IndexOf("- [ ] MOVE (the garden) Mina waters the beans", StringComparison.Ordinal) < 0) missed.Add("a step somewhere new wasn't made a move");
                            if (planned.IndexOf("MOVE (the river) Mina goes from the garden to the river", StringComparison.Ordinal) < 0) missed.Add("the second area's new start wasn't reached by a move");
                            if (firstAsk == null || firstAsk.IndexOf("The step before: none", StringComparison.Ordinal) < 0 || firstAsk.IndexOf("The step after: Mina waters the beans", StringComparison.Ordinal) < 0 || firstAsk.IndexOf("It takes place at the kitchen", StringComparison.Ordinal) < 0)
                                missed.Add("a step wasn't asked with the steps around it and its place: " + firstAsk);
                            if (heard.IndexOf("This step is a move from the garden to the river", StringComparison.Ordinal) < 0) missed.Add("the move to the river wasn't asked as a move");
                            if (splits != 2 || ended.IndexOf("  - [x] (the river) Mina fills the can", StringComparison.Ordinal) < 0 || ended.IndexOf("  - [x] (the kitchen) Mina fills the can", StringComparison.Ordinal) < 0 || ended.IndexOf("  - [x] MOVE (the garden) Mina waters the beans by the fence", StringComparison.Ordinal) < 0) missed.Add("the thin step wasn't split into smaller ones: " + splits);
                            if (placeWrong < 4) missed.Add("a passage in the wrong place wasn't set aside three times, then its step split: " + placeWrong);
                            if (state() != "finished") missed.Add("it wasn't finished: " + state());
                            if (!aheadSeen.Exists(one => one.IndexOf("Mina floats the lantern", StringComparison.Ordinal) >= 0)) missed.Add("her summary's Ahead wasn't the plan's: " + string.Join(" / ", aheadSeen.ToArray()));
                            if (blog.IndexOf("sturdy handle", StringComparison.Ordinal) < 0 || blog.IndexOf("never leave it burning", StringComparison.Ordinal) < 0) missed.Add("the blog post wasn't written in steps: " + blog);
                            if (missed.Count > 0) throw new Exception("Her writing in steps went wrong: " + string.Join("; ", missed.ToArray()));
                            checks.Add("PASS her writing in steps: a plan kept as areas of steps with its lead, a place change made a move and a new area's start reached by one; each step asked with the steps around it and its place; a passage in the wrong place set aside and asked again; a thin step split into smaller ones; the summary's Ahead from the plan; a dropped piece put away and passed over; a blog post planned and written a step at a time");
                        }
                        finally
                        {
                            DesktopNeon.Brain.PersonalityPath = wornWas;
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            me.Store.Remove("read whole the-lantern-walk.md");
                            me.Store.Remove("set aside the-lantern-walk.md");
                            foreach (string file in new[] { stepFile, heldFile, blogFile })
                                if (file != null) try { System.IO.File.Delete(file); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her journal a passage at a time: an earlier day left open is closed first, from what she wrote that day; then today's
                    // passages as the day goes, the last its close; the brain's lead-in left out.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        INeonHost me = (INeonHost)townHost;
                        string journalFile = null, kept = null, dayWas = me.Store.Get("day", "");
                        string asked = "";
                        int journalPassage = 0;
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (!system.Contains("journal entry")) return "Okay.";
                                lock (this) asked += (system.Contains("Write the close") ? "CLOSE " : "PASSAGE ") + (system.Contains("that day's") ? "EARLIER " : "") + "\n";
                                string line = "I think they treat me well, and my little life feels steady and warm tonight.";
                                if (!system.Contains("Write the close"))
                                {
                                    journalPassage++;
                                    line = journalPassage <= 2 ? "I tidied the coop and we played a game together, which felt lovely."
                                        : journalPassage == 3 ? "I made soup for lunch and saved a bowl for the evening."
                                        : "The garden soaked up every drop while I read under the apple tree.";
                                }
                                return "Here's that passage:\n---\n" + line;
                            };
                            journalFile = (string)pet.GetType().GetProperty("JournalFile", every).GetValue(pet, null);
                            if (System.IO.File.Exists(journalFile)) { kept = journalFile + ".kept"; System.IO.File.Copy(journalFile, kept, true); }
                            Type projectType = pet.GetType().GetNestedType("Project", every);
                            object journal = Activator.CreateInstance(projectType, true);
                            projectType.GetField("File").SetValue(journal, journalFile);
                            projectType.GetField("Title").SetValue(journal, "My journal");
                            projectType.GetField("Kind").SetValue(journal, "journal");
                            projectType.GetField("Topic").SetValue(journal, "my days at home");
                            projectType.GetField("State").SetValue(journal, "writing");
                            ((List<string>)projectType.GetField("Parts").GetValue(journal)).Add("1 January 2001");
                            ((List<int>)projectType.GetField("Needs").GetValue(journal)).Add(3);
                            ((List<int>)projectType.GetField("Done").GetValue(journal)).Add(1);
                            ((List<string>)projectType.GetField("Written").GetValue(journal)).Add("A quiet morning at home with the hens.");
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(journal)).Add(0);
                            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(journalFile));
                            pet.GetType().GetMethod("SaveProject", every).Invoke(pet, new[] { journal });
                            me.Store.Set("day", "clean coop|played a game|cooked");
                            Func<object> reread = () => pet.GetType().GetMethod("ReadProject", every).Invoke(pet, new object[] { journalFile });
                            Func<string, int> doneOn = date => { object now = reread(); List<string> parts = (List<string>)projectType.GetField("Parts").GetValue(now); int at = parts.IndexOf(date); return at < 0 ? -1 : ((List<int>)projectType.GetField("Done").GetValue(now))[at]; };
                            string journalToday = DateTime.Now.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
                            Func<string, int> needsOn = date => { object now = reread(); List<string> parts = (List<string>)projectType.GetField("Parts").GetValue(now); int at = parts.IndexOf(date); return at < 0 ? -1 : ((List<int>)projectType.GetField("Needs").GetValue(now))[at]; };
                            Action journalSitting = delegate
                            {
                                pet.GetType().GetField("asking", every).SetValue(pet, false);
                                int askedBefore = asked.Length;
                                pet.GetType().GetMethod("WriteJournal", every).Invoke(pet, null);
                                for (int i = 0; i < 400 && ((bool)pet.GetType().GetField("asking", every).GetValue(pet) || asked.Length == askedBefore); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            };
                            double pullOpen = (double)pet.GetType().GetMethod("JournalPull", every).Invoke(pet, new object[] { 3, 80 });
                            journalSitting();
                            int earlierDone = doneOn("1 January 2001");
                            journalSitting();
                            int afterFirst = doneOn(journalToday);
                            journalSitting();
                            int afterRepeat = doneOn(journalToday);
                            journalSitting();
                            int afterSecond = doneOn(journalToday);
                            double pullBeforeClose = (double)pet.GetType().GetMethod("JournalPull", every).Invoke(pet, new object[] { 3, 80 }), pullTired = (double)pet.GetType().GetMethod("JournalPull", every).Invoke(pet, new object[] { 3, 20 });
                            // Two more things lived and still up for it: before its close, the entry grows a passage.
                            me.Store.Set("day", "clean coop|played a game|cooked|watered the garden|read");
                            double pullAdding = (double)pet.GetType().GetMethod("JournalPull", every).Invoke(pet, new object[] { 5, 80 });
                            for (int i = 0; i < 5; i++) DesktopNeon.PetStats.Raise("energy", 100);
                            int askedAdding = asked.Length;
                            journalSitting();
                            int afterAdding = doneOn(journalToday), needsAdding = needsOn(journalToday);
                            bool addedPassage = asked.Substring(askedAdding).StartsWith("PASSAGE", StringComparison.Ordinal);
                            // Tired, it closes, however many passages it grew to.
                            for (int i = 0; i < 5; i++) DesktopNeon.PetStats.Raise("energy", -100);
                            journalSitting();
                            int afterClose = doneOn(journalToday);
                            for (int i = 0; i < 5; i++) DesktopNeon.PetStats.Raise("energy", 100);
                            double pullClosed = (double)pet.GetType().GetMethod("JournalPull", every).Invoke(pet, new object[] { 8, 20 });
                            object done = reread();
                            string all = string.Join(" | ", ((List<string>)projectType.GetField("Written").GetValue(done)).ToArray());
                            List<string> missed = new List<string>();
                            if (pullOpen != 3 || earlierDone != 3 || !asked.StartsWith("CLOSE EARLIER", StringComparison.Ordinal)) missed.Add("an earlier day left open wasn't closed first: pull " + pullOpen + ", done " + earlierDone + ", asked " + asked.Replace("\n", "/"));
                            if (afterRepeat != 1 || all.Split(new[] { "I tidied the coop" }, StringSplitOptions.None).Length != 2)
                                missed.Add("a repeated journal passage was kept");
                            if (afterFirst != 1 || afterSecond != 2) missed.Add("today's passages didn't count up: " + afterFirst + ", " + afterSecond);
                            if (pullBeforeClose != 0 || pullTired != 6) missed.Add("its close didn't wait for her to be tired or her day full: " + pullBeforeClose + ", tired " + pullTired);
                            if (pullAdding <= 0 || afterAdding != 3 || needsAdding != 4 || !addedPassage) missed.Add("the entry didn't grow a passage before its close while she was up for it: pull " + pullAdding + ", done " + afterAdding + " of " + needsAdding);
                            if (afterClose != 4 || needsOn(journalToday) != 4 || pullClosed != 0 || !asked.TrimEnd().EndsWith("CLOSE", StringComparison.Ordinal)) missed.Add("today wasn't closed by its close: " + afterClose + ", pull after " + pullClosed);
                            if (all.IndexOf("Here's", StringComparison.Ordinal) >= 0 || all.IndexOf("---", StringComparison.Ordinal) >= 0) missed.Add("the brain's lead-in was kept: " + all);
                            string journalSteps = System.IO.File.ReadAllText(journalFile);
                            if (journalSteps.IndexOf("AREA " + journalToday, StringComparison.Ordinal) < 0 || journalSteps.IndexOf("- [x] (my house) my day: ", StringComparison.Ordinal) < 0 || journalSteps.IndexOf("- [x] (my house) my close: how they treat me", StringComparison.Ordinal) < 0 || journalSteps.IndexOf("END my close", StringComparison.Ordinal) < 0)
                                missed.Add("its days weren't kept in steps through the day to their close: " + journalSteps.Substring(Math.Max(0, journalSteps.IndexOf("## Steps", StringComparison.Ordinal))).Split(new[] { "## Set in stone" }, StringSplitOptions.None)[0].Replace("\n", " / "));
                            if (missed.Count > 0) throw new Exception("Her journal a passage at a time went wrong: " + string.Join("; ", missed.ToArray()));
                            checks.Add("PASS her journal a passage at a time: an earlier day left open is closed first, today's passages count up as her day goes, the entry grows a passage before its close while she is up for more, its close waits until she is tired or her day is full and closes it, without the brain's lead-in");
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            me.Store.Set("day", dayWas);
                            me.Store.Remove("journal lived");
                            me.Store.Remove("journal lived day");
                            if (journalFile != null) try { if (kept != null) { System.IO.File.Copy(kept, journalFile, true); System.IO.File.Delete(kept); } else System.IO.File.Delete(journalFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Urgency, the U of DPIU, from what she keeps: tomatoes a day from going off, hens out of feed, rent short with
                    // openings waiting each make their need, and each is gone once it's done; with rent short and openings
                    // waiting, applying leads what she weighs.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        INeonHost me = (INeonHost)townHost;
                        string[] keys = { "garden", "coop feed", "grass days", "pocket", "owing", "busy until", "weighing", "urgency", "picked", "mess", "clothes", "workshop mess", "led to", "day" };
                        Dictionary<string, string> was = new Dictionary<string, string>();
                        foreach (string key in keys) was[key] = me.Store.Get(key, null);
                        Type petType = pet.GetType();
                        object workWas = petType.GetMethod("ReadWork", every).Invoke(pet, null);
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        try
                        {
                            // Her picks run only with her free brains on; what they're asked meanwhile gets a plain answer.
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words) { return "Okay."; };
                            Func<string, double> need = delegate(string task)
                            {
                                object workNow = petType.GetMethod("ReadWork", every).Invoke(pet, null);
                                System.Collections.IDictionary urgentNeeds = (System.Collections.IDictionary)petType.GetMethod("Needs", every).Invoke(pet, new[] { workNow });
                                return urgentNeeds.Contains(task) ? ((KeyValuePair<double, string>)urgentNeeds[task]).Key : 0;
                            };
                            me.Store.Set("mess", 0.0);
                            me.Store.Set("clothes", 0.0);
                            // A fresh day, so her journal isn't calling from the checks before.
                            me.Store.Set("day", "");
                            me.Store.Set("workshop mess", 0.0);
                            int dayNow = (int)(DateTime.Now.Date.Ticks / TimeSpan.TicksPerDay);
                            Func<string, object[], object> call = (name, args) => petType.GetMethod(name, every).Invoke(pet, args);
                            object tomato = petType.GetMethod("CropOf", every).Invoke(null, new object[] { "tomato" });
                            int grow = (int)call("GrowDays", new[] { tomato });
                            // Ripe nine days of the ten it keeps.
                            me.Store.Set("garden", "tomato|" + (dayNow - grow - 9));
                            double tomatoes = need("pick");
                            me.Store.Set("garden", "");
                            double picked = need("pick");
                            me.Store.Set("coop feed", 0.0);
                            me.Store.Set("grass days", 1.0);
                            double hungry = need("feed hens");
                            me.Store.Set("coop feed", 30.0);
                            me.Store.Set("grass days", 0.0);
                            double fedHens = need("feed hens");
                            // Rent short, no job, two openings: applying is urgent, her side earners half as much.
                            object urgentWork = petType.GetMethod("ReadWork", every).Invoke(pet, null);
                            System.Collections.IDictionary table = (System.Collections.IDictionary)urgentWork;
                            ((List<string[]>)table["Jobs"]).Clear();
                            ((List<string[]>)table["Openings"]).Clear();
                            ((List<string[]>)table["Openings"]).Add(new[] { "Data entry clerk", "data entry", "28", "hour", "10", "Type up forms." });
                            ((List<string[]>)table["Openings"]).Add(new[] { "Proofreader", "copywriting", "0.05", "word", "2000", "Proofread a guide." });
                            petType.GetMethod("SaveWork", every).Invoke(pet, new[] { urgentWork });
                            me.Store.Set("pocket", 0.0);
                            double apply = need("apply"), side = need("adoptables");
                            // With it urgent, applying leads what she weighs, as the brain map shows it.
                            bool led = false;
                            string weighedRows = "";
                            for (int tries = 0; tries < 6 && !led; tries++)
                            {
                                me.Store.Set("busy until", "");
                                me.Store.Set("weighing", "");
                                DesktopNeon.PetStats.Raise("energy", 100);
                                petType.GetMethod("SaveWork", every).Invoke(pet, new[] { urgentWork });
                                petType.GetField("asking", every).SetValue(pet, false);
                                // She picks nothing while she's talking: a line from earlier in the section is let finish.
                                for (int i = 0; i < 200 && me.Chat.Busy; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                if (me.Chat.Busy && job == null) talkState = TalkState.Off;
                                int openBefore = ((List<string[]>)((System.Collections.IDictionary)petType.GetMethod("ReadWork", every).Invoke(pet, null))["Openings"]).Count;
                                petType.GetMethod("ThingsToDo", every).Invoke(pet, null);
                                int openAfter = ((List<string[]>)((System.Collections.IDictionary)petType.GetMethod("ReadWork", every).Invoke(pet, null))["Openings"]).Count;
                                weighedRows = me.Store.Get("weighing", "") + " [openings " + openBefore + " before, " + openAfter + " after, free " + me.Brain.FreeOn + ", chat busy " + me.Chat.Busy + ", energy " + me.Pet.Stat("energy") + ", free off " + CheckFreeOff + ", picked " + me.Store.Get("picked", "") + ", led to " + me.Store.Get("led to", "") + "]";
                                // A clear lead, half as much again as the next: the owner's map had Apply at 17% under three side earners.
                                string[] rowsNow = me.Store.Get("weighing", "").Split(';');
                                Func<int, double> shareAt = at => at < rowsNow.Length && rowsNow[at].Contains("|") ? double.Parse(rowsNow[at].Substring(rowsNow[at].IndexOf('|') + 1), System.Globalization.CultureInfo.InvariantCulture) : 0;
                                led = rowsNow[0].StartsWith("apply|", StringComparison.Ordinal) && shareAt(0) >= 1.5 * shareAt(1);
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                            }
                            string urgencyRows = me.Store.Get("urgency", "");
                            me.Store.Set("pocket", 100000.0);
                            double paid = need("apply");
                            List<string> missed = new List<string>();
                            if (tomatoes < 0.7 || picked != 0) missed.Add("ripe tomatoes " + tomatoes + ", once picked " + picked);
                            if (hungry < 0.4 || fedHens != 0) missed.Add("hens out of feed " + hungry + ", once fed " + fedHens);
                            if (apply <= 0 || paid != 0) missed.Add("rent short " + apply + ", once paid " + paid);
                            if (!led || urgencyRows.IndexOf("apply|", StringComparison.Ordinal) < 0) missed.Add("applying didn't lead what she weighed by a clear margin: " + weighedRows + " (urgency " + urgencyRows + ")");
                            // Short, finding work isn't leaned down by her drive for Work; her side earners take none of it while openings wait.
                            me.Store.Set("pocket", 0.0);
                            double unleaned = (double)petType.GetMethod("Leaned", every).Invoke(pet, new object[] { "apply", 1.0 });
                            if (unleaned != 1.0 || side != 0) missed.Add("short with openings, applying leaned to " + unleaned + " and a side earner took " + side);
                            if (missed.Count > 0) throw new Exception("Her urgency went wrong: " + string.Join("; ", missed.ToArray()));
                            checks.Add("PASS her urgency: tomatoes a day from going off, hens out of feed and rent short with openings waiting each make a need that's gone once done; with rent short and openings waiting, applying leads WEIGHING & URGENCY by half as much again as the next, unleaned by her drive for Work, her side earners taking none of it");
                        }
                        finally
                        {
                            foreach (KeyValuePair<string, string> one in was) { if (one.Value == null) me.Store.Remove(one.Key); else me.Store.Set(one.Key, one.Value); }
                            petType.GetMethod("SaveWork", every).Invoke(pet, new[] { workWas });
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                        }
                    }
                    // Urgency, phase 2: a shift's start, missed once an hour has gone; a gig's deadline, the soonest done first;
                    // gigs counted in what she can still make; short for her bills, an opening weighed by what pays in time.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        INeonHost me = (INeonHost)townHost;
                        const string shiftJob = "Night data entry";
                        string[] keys = { "pocket", "owing", "week from", "worked this week", "work day", "worked today", "start missed", "missed starts|" + shiftJob, "earned this week", "led to" };
                        Dictionary<string, string> was = new Dictionary<string, string>();
                        foreach (string key in keys) was[key] = me.Store.Get(key, null);
                        Type petType = pet.GetType();
                        Func<string, object[], object> call = (name, args) => petType.GetMethod(name, every).Invoke(pet, args);
                        object workWas = call("ReadWork", null);
                        string skill = (string)call("SkillFile", new object[] { "data entry" });
                        string skillWas = System.IO.File.Exists(skill) ? System.IO.File.ReadAllText(skill) : null;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, double> need = delegate(string task)
                        {
                            System.Collections.IDictionary urgentNeeds = (System.Collections.IDictionary)call("Needs", new[] { call("ReadWork", null) });
                            return urgentNeeds.Contains(task) ? ((KeyValuePair<double, string>)urgentNeeds[task]).Key : 0;
                        };
                        Action<string[][], string[][]> lay = delegate(string[][] jobs, string[][] openings)
                        {
                            System.Collections.IDictionary table = (System.Collections.IDictionary)call("ReadWork", null);
                            ((List<string[]>)table["Jobs"]).Clear();
                            ((List<string[]>)table["Openings"]).Clear();
                            ((List<string[]>)table["Jobs"]).AddRange(jobs);
                            ((List<string[]>)table["Openings"]).AddRange(openings);
                            call("SaveWork", new object[] { table });
                        };
                        Func<double, string> dueIn = days => DateTime.Now.AddDays(days).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        try
                        {
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words) { return "Okay."; };
                            me.Store.Set("pocket", 100000.0);
                            me.Store.Set("owing", 0.0);
                            me.Store.Set("week from", DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                            me.Store.Set("worked this week", 0.0);
                            me.Store.Set("work day", "");
                            me.Store.Remove("start missed");
                            me.Store.Remove("missed starts|" + shiftJob);
                            me.Store.Set("earned this week", "");
                            List<string> missed = new List<string>();
                            int minute = (int)DateTime.Now.TimeOfDay.TotalMinutes;
                            Func<int, string> clock = at => (at / 60) + ":" + (at % 60).ToString("00");
                            bool ahead = minute + 30 < 24 * 60, past = minute >= 90;
                            // Half an hour before her start: on its way to 1; ninety minutes past it: overdue, missed once.
                            if (ahead)
                            {
                                lay(new[] { new[] { shiftJob, "data entry", "30", "hour", "16", "0", "Type up forms.", "", clock(minute + 30) } }, new string[0][]);
                                double shiftSoon = need("work");
                                if (shiftSoon < 0.2 || shiftSoon > 0.3 || me.Store.Get("start missed", "") != "") missed.Add("half an hour before her shift " + shiftSoon + ", missed " + me.Store.Get("start missed", ""));
                            }
                            if (past)
                            {
                                lay(new[] { new[] { shiftJob, "data entry", "30", "hour", "16", "0", "Type up forms.", "", clock(minute - 90) } }, new string[0][]);
                                double late = need("work");
                                need("work");
                                double counted = me.Store.Number("missed starts|" + shiftJob, 0);
                                string record = (string)call("Record", null);
                                if (late < 1.9 || counted != 1 || record.IndexOf("missed the start of 1 shift(s) at " + shiftJob, StringComparison.Ordinal) < 0) missed.Add("ninety minutes past her start " + late + ", counted " + counted + ", her record " + record);
                                me.Store.Set("work day", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                                me.Store.Set("worked today", 1.0);
                                if (need("work") != 0) missed.Add("her shift still pressed once she'd worked");
                                me.Store.Set("work day", "");
                            }
                            // Two designs left and due tomorrow: past halfway to due; overdue, over 1; done first over a piece due later.
                            string[] article = { "Garden blog article", "article", "0.1", "word", "800", "0", "A piece on spring planting.", dueIn(10), "" };
                            string[] designs = { "Pastel adoptables", "adoptable", "15", "piece", "3", "1", "Two more designs.", dueIn(1), "" };
                            lay(new[] { article, designs }, new string[0][]);
                            double dueSoon = need("gig");
                            string[] next = (string[])call("NextGig", new[] { call("ReadWork", null) });
                            int toEarn = (int)call("StillToEarn", null);
                            designs[7] = dueIn(-1);
                            lay(new[] { article, designs }, new string[0][]);
                            double overdue = need("gig");
                            if (dueSoon < 0.5 || dueSoon > 0.65 || overdue < 1.2) missed.Add("two designs due tomorrow " + dueSoon + ", a day overdue " + overdue);
                            if (next == null || next[0] != "Pastel adoptables") missed.Add("the soonest due wasn't done first: " + (next == null ? "none" : next[0]));
                            if (toEarn != 110) missed.Add("gigs under way weren't counted in what she can still make: " + toEarn + " of 110");
                            // Bills short by over 1000: the hours she can work this week beat more pieces than her days allow.
                            me.Store.Set("pocket", 0.0);
                            me.Store.Set("owing", 1000.0);
                            lay(new string[0][], new[] { new[] { "Archive scanning", "data entry", "40", "piece", "20", "Scan old forms.", "", "", "14" }, new[] { "Form typing", "data entry", "35", "hour", "20", "Type up forms.", "", "9:00", "" } });
                            petType.GetField("asking", every).SetValue(pet, false);
                            call("Apply", null);
                            for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            petType.GetField("asking", every).SetValue(pet, false);
                            List<string[]> left = (List<string[]>)((System.Collections.IDictionary)call("ReadWork", null))["Openings"];
                            if (left.Count != 1 || left[0][0] != "Archive scanning") missed.Add("short for her bills, she didn't apply for the job that pays in time: left " + (left.Count == 1 ? left[0][0] : left.Count + " openings"));
                            System.Collections.IDictionary sent = (System.Collections.IDictionary)call("ReadWork", null);
                            string[] out1 = ((List<string[]>)sent["Applied"]).Find(row => row[0] == "Form typing" && row.Length > 5 && row[4] == "Waiting");
                            long replyAt = out1 == null ? 0 : long.Parse(out1[5], System.Globalization.CultureInfo.InvariantCulture);
                            if (out1 == null || replyAt < DateTime.UtcNow.AddHours(20).Ticks || replyAt > DateTime.UtcNow.AddDays(3.1).Ticks) missed.Add("her application didn't wait a day or more for its reply: " + (out1 == null ? "no reply out" : new DateTime(replyAt, DateTimeKind.Utc).ToString("u")));
                            // With openings waiting, side earners take none of it; none left and a reply out, the whole of it.
                            double sideWithOpenings = need("adoptables");
                            ((List<string[]>)sent["Openings"]).Clear();
                            call("SaveWork", new object[] { sent });
                            double sideWhileOut = need("adoptables"), applyWhileOut = need("apply");
                            if (sideWithOpenings != 0 || sideWhileOut <= 0 || applyWhileOut != 0 || sideWhileOut < need("gig") - 0.001) missed.Add("a reply out: side earners with openings " + sideWithOpenings + ", with none " + sideWhileOut + " (a gig " + need("gig") + "), applying " + applyWhileOut);
                            // Its reply due, a hirer reads it (a stand-in that says nothing of a yes): not hired, and no longer out.
                            if (out1 != null)
                            {
                                out1[5] = DateTime.UtcNow.AddMinutes(-1).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                                call("SaveWork", new object[] { sent });
                                call("HearBack", null);
                                for (int i = 0; i < 200 && ((List<string[]>)((System.Collections.IDictionary)call("ReadWork", null))["Applied"]).Exists(row => row[0] == "Form typing" && row.Length > 5 && row[4] == "Waiting"); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                petType.GetField("asking", every).SetValue(pet, false);
                                List<string[]> heard = (List<string[]>)((System.Collections.IDictionary)call("ReadWork", null))["Applied"];
                                if (!heard.Exists(row => row[0] == "Form typing" && row.Length == 5 && row[4] == "Not hired") || heard.Exists(row => row[0] == "Form typing" && row.Length > 5)) missed.Add("her reply due wasn't heard: " + string.Join(", ", heard.ConvertAll(row => string.Join("/", row)).ToArray()));
                            }
                            if (missed.Count > 0) throw new Exception("Her urgency, phase 2, went wrong: " + string.Join("; ", missed.ToArray()));
                            checks.Add("PASS her urgency, phase 2: " + (ahead ? "half an hour before a set start her shift presses" : "") + (ahead && past ? "; " : "") + (past ? "an hour past it, it's overdue and missed once, in her record, and gone once she's worked" : "")
                                + "; a gig due tomorrow presses past halfway and overdue past 1; the soonest due is done first; gigs under way count in what she can still make; short for her bills, she applies for the job that pays before they're due, and its reply waits a day or more while her side earners take the need; a reply due is heard");
                        }
                        finally
                        {
                            foreach (KeyValuePair<string, string> one in was) { if (one.Value == null) me.Store.Remove(one.Key); else me.Store.Set(one.Key, one.Value); }
                            call("SaveWork", new[] { workWas });
                            try { if (skillWas == null) { if (System.IO.File.Exists(skill)) System.IO.File.Delete(skill); } else System.IO.File.WriteAllText(skill, skillWas); } catch (System.IO.IOException) { }
                            petType.GetField("asking", every).SetValue(pet, false);
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                        }
                    }
                    // A book's title page, the same for every book of hers: a two-line title and a long blurb never run under its
                    // contents, which start below the blurb's end; pictured.
                    try
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Type petType = pet.GetType();
                        Type projectType = petType.GetNestedType("Project", every);
                        object made = Activator.CreateInstance(projectType, true);
                        projectType.GetField("File").SetValue(made, System.IO.Path.Combine(output, "book-check-not-kept.md"));
                        projectType.GetField("Title").SetValue(made, "What We Know About the Network That Helped a Man Stay Hidden for Months");
                        projectType.GetField("Kind").SetValue(made, "article");
                        projectType.GetField("Topic").SetValue(made, "the news");
                        string longBlurb = "";
                        for (int i = 0; i < 14; i++) longBlurb += "The report says several people helped him stay out of sight for a long while. ";
                        projectType.GetField("Blurb").SetValue(made, longBlurb);
                        foreach (string part in new[] { "The report", "My take", "The close" })
                        {
                            ((List<string>)projectType.GetField("Parts").GetValue(made)).Add(part);
                            ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                            ((List<int>)projectType.GetField("Done").GetValue(made)).Add(0);
                        }
                        petType.GetMethod("SaveProject", every).Invoke(pet, new[] { made });
                        System.Collections.IList list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(projectType));
                        list.Add(made);
                        Control book = (Control)petType.GetMethod("PieceBook", every).Invoke(pet, new object[] { Font, list, 0, "" });
                        Control titlePages = FindAll<Control>(book).Find(one => one.GetType().Name == "Book");
                        Delegate first = titlePages == null ? null : (Delegate)titlePages.GetType().GetField("First", every).GetValue(titlePages);
                        if (first == null) throw new Exception("Her book had no title page to draw.");
                        Color pageText = (Color)petType.GetProperty("PageText", every).GetValue(pet, null), rose = (Color)petType.GetProperty("Rose", every).GetValue(pet, null);
                        Func<Color, Color, bool> near = (a, b) => a.A > 200 && Math.Abs(a.R - b.R) < 30 && Math.Abs(a.G - b.G) < 30 && Math.Abs(a.B - b.B) < 30;
                        using (Bitmap sheet = new Bitmap(320, 466))
                        {
                            using (Graphics paper = Graphics.FromImage(sheet))
                            {
                                paper.Clear(Color.Black);
                                first.DynamicInvoke(paper, new RectangleF(0, 0, 320, 466));
                            }
                            sheet.Save(System.IO.Path.Combine(output, "neoni-book-title-page.png"), System.Drawing.Imaging.ImageFormat.Png);
                            // Run together, a row would carry both the blurb's colour and the contents' rose.
                            int blurbBottom = -1, mixed = -1, contentsBelow = 0;
                            for (int y = 0; y < sheet.Height; y++)
                            {
                                bool text = false, red = false;
                                for (int x = 0; x < sheet.Width; x++) { Color c = sheet.GetPixel(x, y); text |= near(c, pageText); red |= near(c, rose); }
                                if (text) blurbBottom = y;
                                if (text && red && mixed < 0) mixed = y;
                            }
                            for (int y = blurbBottom + 1; y < sheet.Height; y++)
                                for (int x = 0; x < sheet.Width; x++) if (near(sheet.GetPixel(x, y), rose)) { contentsBelow++; break; }
                            if (mixed >= 0 || contentsBelow < 3) throw new Exception("Her book's contents ran into its blurb: blurb and contents on one row at " + mixed + ", " + contentsBelow + " rows of contents below the blurb's end at " + blurbBottom);
                        }
                        checks.Add("PASS a book's title page: a two-line title and a long blurb end above its contents, the blurb cut with \"...\" where it doesn't fit, on every book of hers");
                    }
                    catch (System.Reflection.TargetInvocationException error) { throw new Exception("Her book's title page: " + (error.InnerException ?? error).GetType().Name + ": " + (error.InnerException ?? error).Message + " " + (error.InnerException ?? error).StackTrace); }
                    finally { try { System.IO.File.Delete(System.IO.Path.Combine(output, "book-check-not-kept.md")); } catch (System.IO.IOException) { } }
                    // Her journal's and her desires' Open book: a day or a request opens as a book of its own, holding only what she
                    // wrote in it, never another's, with no count of books and its own date or name and parts at its foot.
                    string journalCheck = System.IO.Path.Combine(output, "journal-check-not-kept.md");
                    try
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Type petType = pet.GetType(), dayProjectType = petType.GetNestedType("Project", every);
                        string daySteps = "START my house | me and them\n- [x] (my house) my day: garden\n- [x] (my house) my close: how they treat me, and how my life is going\nEND my close: how they treat me, and how my life is going\n";
                        System.IO.File.WriteAllText(journalCheck, "# My journal\n\nkind: journal\ntopic: my days at home\nstate: writing\nblurb: My days at home, in my own words.\n\n## Plan\n\n"
                            + "- 2/2 9 December 2026\n- 2/2 11 December 2026\n\n## Steps\n\nAREA 9 December 2026\n" + daySteps + "AREA 11 December 2026\n" + daySteps
                            + "\n## Written\n\n### 0\n\nThe ninth: hens in the garden.\n\n### 0\n\nThe ninth closed.\n\n### 1\n\nThe eleventh: an article job.\n\n### 1\n\nThe eleventh closed.\n");
                        object journal = petType.GetMethod("ReadProject", every).Invoke(null, new object[] { journalCheck });
                        petType.GetMethod("JournalSteps", every).Invoke(null, new[] { journal });
                        object desires = Activator.CreateInstance(dayProjectType, true);
                        dayProjectType.GetField("Title").SetValue(desires, "My desires");
                        dayProjectType.GetField("Kind").SetValue(desires, "desires");
                        foreach (string ask in new[] { "A new scarf", "A day out" }) ((List<string>)dayProjectType.GetField("Parts").GetValue(desires)).Add(ask);
                        foreach (string note in new[] { "The scarf: red, and warm.", "A day out: the river.", "The scarf again." })
                        {
                            ((List<string>)dayProjectType.GetField("Written").GetValue(desires)).Add(note);
                            ((List<int>)dayProjectType.GetField("WrittenIn").GetValue(desires)).Add(note.StartsWith("A day", StringComparison.Ordinal) ? 1 : 0);
                        }
                        List<string> dayWrong = new List<string>();
                        foreach (object whole in new[] { journal, desires })
                        {
                            object alone = petType.GetMethod("NotebookBook", every).Invoke(null, new object[] { whole, ((List<string>)dayProjectType.GetField("Parts").GetValue(whole))[0] });
                            System.Collections.IList dayBooks = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(dayProjectType));
                            dayBooks.Add(alone);
                            Control dayOpened = (Control)petType.GetMethod("PieceBook", every).Invoke(pet, new object[] { Font, dayBooks, 0, "" });
                            Control dayPages = FindAll<Control>(dayOpened).Find(one => one.GetType().Name == "Book");
                            List<KeyValuePair<char, string>> dayFlow = (List<KeyValuePair<char, string>>)dayPages.GetType().GetField("Flow", every).GetValue(dayPages);
                            string dayShown = string.Join(" / ", dayFlow.ConvertAll(one => one.Value).ToArray());
                            string dayPlace = (string)dayPages.GetType().GetField("place", every).GetValue(dayPages), dayFoot = (string)dayPages.GetType().GetField("Foot", every).GetValue(dayPages);
                            // What its first part holds, each passage's paragraphs as her book lays them, and nothing of the other's.
                            List<string> dayParts = (List<string>)dayProjectType.GetField("Parts").GetValue(whole), dayWritten = (List<string>)dayProjectType.GetField("Written").GetValue(whole);
                            List<int> dayWrittenIn = (List<int>)dayProjectType.GetField("WrittenIn").GetValue(whole);
                            List<string> dayMine = new List<string> { "1. " + dayParts[0].ToUpperInvariant() }, dayTheirs = new List<string>();
                            for (int i = 0; i < dayWritten.Count; i++)
                                foreach (string para in dayWritten[i].Replace("\r\n", "\n").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries)) (dayWrittenIn[i] == 0 ? dayMine : dayTheirs).Add(para.Replace("\n", " ").Trim());
                            if (dayTheirs.Count == 0 || dayShown != string.Join(" / ", dayMine.ToArray()) || dayTheirs.Exists(one => dayShown.Contains(one)) || dayPlace.Contains("BOOK") || !dayFoot.StartsWith(dayParts[0].ToUpperInvariant() + "   ", StringComparison.Ordinal) || !dayFoot.EndsWith(" PARTS", StringComparison.Ordinal))
                                dayWrong.Add(dayParts[0] + " showed \"" + dayShown + "\" under \"" + dayPlace + "\", foot \"" + dayFoot + "\"");
                        }
                        if (dayWrong.Count > 0) throw new Exception("Her journal's and desires' Open book: " + string.Join("; ", dayWrong.ToArray()));
                        checks.Add("PASS her journal's and desires' Open book: the 9th of two days, and the first of two requests, each open as a book of its own with only its own entry, no count of books, and its own date or name and parts at its foot");
                    }
                    catch (System.Reflection.TargetInvocationException error) { throw new Exception("Her journal's Open book: " + (error.InnerException ?? error).GetType().Name + ": " + (error.InnerException ?? error).Message); }
                    finally { try { System.IO.File.Delete(journalCheck); } catch (System.IO.IOException) { } }
                    // With her free brains off, her own local brain answers Neoni's asks and its answer is used: a stand-in for it writes
                    // a piece's blurb, kept in the piece, her brain map naming her own brain, and no free brain asked.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        bool freeAsked = false;
                        string ownFile = null, ownAsked = null;
                        try
                        {
                            DesktopNeon.Keyless.On = delegate { return false; };
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words) { freeAsked = true; return null; };
                            DesktopNeon.Keyless.OwnBrain = delegate(string system, string words)
                            {
                                if (!system.StartsWith("You write the back-cover blurb", StringComparison.Ordinal)) return null;
                                ownAsked = words;
                                return "Written offline by her own brain. Her blurb is kept all the same.";
                            };
                            Type projectType = pet.GetType().GetNestedType("Project", every);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)pet.GetType().GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            ownFile = System.IO.Path.Combine(folder, "check-own-brain.md");
                            projectType.GetField("File").SetValue(made, ownFile);
                            projectType.GetField("Title").SetValue(made, "The Quiet Lantern");
                            projectType.GetField("Kind").SetValue(made, "short story");
                            projectType.GetField("Topic").SetValue(made, "lighthouses");
                            ((List<string>)projectType.GetField("Parts").GetValue(made)).Add("The lamp");
                            ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(2);
                            ((List<int>)projectType.GetField("Done").GetValue(made)).Add(0);
                            pet.GetType().GetMethod("SaveProject", every).Invoke(pet, new[] { made });
                            pet.GetType().GetField("asking", every).SetValue(pet, false);
                            pet.GetType().GetMethod("Blurb", every).Invoke(pet, new[] { made });
                            for (int i = 0; i < 400 && !(System.IO.File.Exists(ownFile) && System.IO.File.ReadAllText(ownFile).Contains("Written offline by her own brain")); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            string who = null;
                            foreach (object ask in (System.Collections.IEnumerable)pet.GetType().GetField("asks", every).GetValue(pet))
                                if ((string)ask.GetType().GetField("For", every).GetValue(ask) == "blurb") who = (string)ask.GetType().GetField("Who", every).GetValue(ask);
                            string kept = System.IO.File.Exists(ownFile) ? System.IO.File.ReadAllText(ownFile) : "";
                            if (freeAsked || ownAsked == null || ownAsked.IndexOf("The Quiet Lantern", StringComparison.Ordinal) < 0 || kept.IndexOf("blurb: Written offline by her own brain", StringComparison.Ordinal) < 0 || who != "her own")
                                throw new Exception("With her free brains off, her own brain didn't answer Neoni or its answer wasn't used: free asked " + freeAsked + ", own asked " + (ownAsked != null) + ", brain map " + (who ?? "none") + ", kept " + kept.Length + " chars");
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            if (ownFile != null) try { System.IO.File.Delete(ownFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her memory of a task: a book's second passage written knowing what happened in the first and what could be ahead;
                    // methods that did better rise, ones that keep doing worse go, and one said again is merged, not added.
                    {
                        System.Reflection.BindingFlags every = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        INeonHost me = (INeonHost)townHost;
                        Type neoniKind = pet.GetType();
                        Func<bool> freeWas = DesktopNeon.Keyless.On;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        List<string> passageAsks = new List<string>();
                        string bookFile = null;
                        Func<string, string> memoryOf = delegate(string task) { string file = (string)neoniKind.GetMethod("MemoryFile", every).Invoke(pet, new object[] { task }); return System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : ""; };
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.PerMinute = one.PerMinute; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = delegate(string system, string words) { return system.Contains("'s memory of one of her tasks") ? "SO FAR: Mara found the old lamp in the lighthouse and lit it for the first time.\nAHEAD: She climbs the tower to find who left it." : "{}"; };
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine one, string system, string words)
                            {
                                if (system.Contains("writing your own")) { passageAsks.Add(words); return passageAsks.Count == 1 ? "Mara climbed the stairs of the lighthouse and found a lamp waiting, dusty but whole, and she lit it with shaking hands. The light swept the bay." : "Outside, gulls wheeled over grey waves while fishing boats turned toward harbour, guided home by that sudden beam."; }
                                if (system.Contains("'s memory of one of her tasks")) return "SO FAR: Mara found the old lamp in the lighthouse and lit it for the first time.\nAHEAD: She climbs the tower to find who left it.";
                                return "{}";
                            };
                            Type projectType = neoniKind.GetNestedType("Project", every);
                            object book = Activator.CreateInstance(projectType, true);
                            string folder = (string)neoniKind.GetProperty("WritingFolder", every).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            bookFile = System.IO.Path.Combine(folder, "check-memory-book.md");
                            projectType.GetField("File").SetValue(book, bookFile);
                            projectType.GetField("Title").SetValue(book, "The Lamp Keeper");
                            projectType.GetField("Kind").SetValue(book, "short story");
                            projectType.GetField("Topic").SetValue(book, "lighthouses");
                            projectType.GetField("Blurb").SetValue(book, "A girl finds a lamp that still works.");
                            ((List<string>)projectType.GetField("Parts").GetValue(book)).Add("The lamp");
                            ((List<int>)projectType.GetField("Needs").GetValue(book)).Add(3);
                            ((List<int>)projectType.GetField("Done").GetValue(book)).Add(0);
                            neoniKind.GetMethod("SaveProject", every).Invoke(pet, new[] { book });
                            System.Reflection.FieldInfo askingOut = neoniKind.GetField("asking", every);
                            for (int pass = 0; pass < 2; pass++)
                            {
                                for (int i = 0; i < 400 && (bool)askingOut.GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                object now = neoniKind.GetMethod("ReadProject", every).Invoke(null, new object[] { bookFile });
                                neoniKind.GetMethod("Next", every).Invoke(pet, new[] { now });
                                for (int i = 0; i < 400 && memoryOf("book: The Lamp Keeper").IndexOf("Mara found the old lamp", StringComparison.Ordinal) < 0 || i < 400 && passageAsks.Count < pass + 1; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            }
                            for (int i = 0; i < 400 && memoryOf("book: The Lamp Keeper").Split(new[] { "Part 1," }, StringSplitOptions.None).Length < 3; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            string remembered = memoryOf("book: The Lamp Keeper");
                            // Methods: two given with a try that beat her usual rise; ones that keep falling go; one said again raises its like.
                            System.Reflection.MethodInfo learned = neoniKind.GetMethod("TaskMethod", every), recall = neoniKind.GetMethod("TaskRecall", every), remember = neoniKind.GetMethod("TaskTry", every, null, new[] { typeof(string), typeof(string), typeof(double), typeof(string) }, null);
                            string task = "check task";
                            System.IO.File.Delete((string)neoniKind.GetMethod("MemoryFile", every).Invoke(pet, new object[] { task }));
                            learned.Invoke(pet, new object[] { task, "Measure the shelf twice before cutting the wood." });
                            learned.Invoke(pet, new object[] { task, "Sand every edge before painting it." });
                            learned.Invoke(pet, new object[] { task, "Measure the shelf twice before you cut any wood." });
                            recall.Invoke(pet, new object[] { task });
                            remember.Invoke(pet, new object[] { task, "a first shelf", 0.9, "Lovely." });
                            string risen = memoryOf(task);
                            for (int i = 0; i < 5; i++) { recall.Invoke(pet, new object[] { task }); remember.Invoke(pet, new object[] { task, "a wobbly shelf", 0.1, "It wobbles." }); }
                            string fallen = memoryOf(task);
                            List<string> missed = new List<string>();
                            if (passageAsks.Count < 2 || passageAsks[1].IndexOf("What has happened so far: Mara found the old lamp", StringComparison.Ordinal) < 0 || passageAsks[1].IndexOf("What could be ahead: The lamp, 3 of 3", StringComparison.Ordinal) < 0)
                                missed.Add("her second passage wasn't asked with what happened so far and what could be ahead (" + passageAsks.Count + " asked)");
                            if (remembered.IndexOf("  |", StringComparison.Ordinal) >= 0) missed.Add("her tries' cells grow spaces each time they're kept");
                            if (remembered.IndexOf("## So far", StringComparison.Ordinal) < 0 || remembered.IndexOf("Mara found the old lamp", StringComparison.Ordinal) < 0 || remembered.IndexOf("- She climbs the tower", StringComparison.Ordinal) < 0)
                                missed.Add("her memory of the book has no so far or ahead");
                            if (risen.IndexOf("- 2 | 1 | Measure the shelf twice before cutting the wood.", StringComparison.Ordinal) < 0 || risen.IndexOf("- 1 | 1 | Sand every edge", StringComparison.Ordinal) < 0)
                                missed.Add("methods didn't rise after a better try (a method said again should be merged into its like): " + risen.Replace(Environment.NewLine, " / "));
                            if (fallen.IndexOf("Sand every edge", StringComparison.Ordinal) >= 0 || fallen.IndexOf("Measure the shelf", StringComparison.Ordinal) >= 0)
                                missed.Add("methods that kept doing worse weren't dropped: " + fallen.Replace(Environment.NewLine, " / "));
                            // Eight methods: after one good try with the first six given, the two never given come next.
                            string turns = "check turns";
                            System.IO.File.Delete((string)neoniKind.GetMethod("MemoryFile", every).Invoke(pet, new object[] { turns }));
                            string[] eight = { "Plan the colours before mixing paint.", "Warm up the glue gun first.", "Keep spare screws in a jar.", "Label every drawer clearly.",
                                "Photograph each stage for later.", "Clean brushes straight after use.", "Stretch your hands between sessions.", "Write the measurements on tape." };
                            foreach (string way in eight) learned.Invoke(pet, new object[] { turns, way });
                            string firstGiven = (string)recall.Invoke(pet, new object[] { turns });
                            remember.Invoke(pet, new object[] { turns, "a tidy bench", 0.9, "Good." });
                            string thenGiven = (string)recall.Invoke(pet, new object[] { turns });
                            List<string> notGiven = new List<string>(Array.FindAll(eight, way => firstGiven.IndexOf(way.TrimEnd('.'), StringComparison.Ordinal) < 0));
                            if (notGiven.Count != 2 || notGiven.Exists(way => thenGiven.IndexOf(way.TrimEnd('.'), StringComparison.Ordinal) < 0))
                                missed.Add("the methods past her sixth were never given: first " + firstGiven + " / then " + thenGiven);
                            // A summary's SO FAR over two lines is kept whole, up to the next field.
                            string over = (string)neoniKind.GetMethod("Section", every).Invoke(null, new object[] { "SO FAR:\nMara found the lamp.\nShe kept it lit.\nAHEAD: The tower.", "SO FAR" });
                            if (over != "Mara found the lamp. She kept it lit.") missed.Add("a SO FAR over two lines was cut: " + over);
                            if (missed.Count > 0) throw new Exception("Her memory of a task went wrong: " + string.Join("; ", missed.ToArray()));
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = freeWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            if (bookFile != null) try { System.IO.File.Delete(bookFile); } catch (System.IO.IOException) { }
                        }
                    }
                    // A declined article: rewritten from her editor's reason and pitched again, the jobs site's one row kept up to date,
                    // the report's percent in her editor's word, and no news outlet named to her brains or kept.
                    {
                        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> onWas = DesktopNeon.Keyless.On;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        int pitched = 0;
                        string rewriteAsked = null, firstAsked = null;
                        string story = "";
                        for (int i = 0; i < 8; i++) story += "The storm reached the town on Tuesday and neighbours cleaned up the streets together. ";
                        string file = null;
                        try
                        {
                            // Stand-in free brains, so the one that judges is never the one that wrote it; no local brain here.
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine engine, string system, string words)
                            {
                                if (system.StartsWith("You are the editor", StringComparison.Ordinal))
                                {
                                    pitched++;
                                    if (pitched == 1) firstAsked = words;
                                    return pitched == 1 ? "ACCURATE: 40\nDECISION: DECLINE\nPAY: 0\nNOTE: The storm came on Tuesday, not Monday." : "ACCURATE: 95%\nDECISION: ACCEPT\nPAY: 60\nNOTE: Much better.";
                                }
                                if (system.Contains("Your editor declined")) { rewriteAsked = words; return "Storm Day\n" + story; }
                                // Her other asks meanwhile get an answer they take, so no stand-in is rested as failing.
                                return "{}";
                            };
                            Type projectType = pet.GetType().GetNestedType("Project", flags);
                            object made = Activator.CreateInstance(projectType, true);
                            string folder = (string)pet.GetType().GetProperty("WritingFolder", flags).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(folder);
                            file = System.IO.Path.Combine(folder, "article-check-storm.md");
                            projectType.GetField("File").SetValue(made, file);
                            projectType.GetField("Title").SetValue(made, "Storm Monday");
                            projectType.GetField("Kind").SetValue(made, "article");
                            projectType.GetField("Topic").SetValue(made, "the news");
                            projectType.GetField("State").SetValue(made, "finished");
                            ((List<string>)projectType.GetField("Facts").GetValue(made)).Add("Storm hits the town: Crews clean up on Tuesday (SBS News)");
                            ((List<string>)projectType.GetField("Parts").GetValue(made)).Add("Article");
                            ((List<int>)projectType.GetField("Needs").GetValue(made)).Add(1);
                            ((List<int>)projectType.GetField("Done").GetValue(made)).Add(1);
                            ((List<string>)projectType.GetField("Written").GetValue(made)).Add("The storm hit on Monday. " + story);
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(made)).Add(0);
                            pet.GetType().GetMethod("Pitch", flags, null, new[] { projectType }, null).Invoke(pet, new[] { made });
                            string editorSaid = "";
                            for (int i = 0; i < 400 && !editorSaid.StartsWith("Accepted", StringComparison.Ordinal); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); editorSaid = her.Store.Get("editor " + System.IO.Path.GetFileName(file), ""); }
                            System.Collections.IDictionary work = (System.Collections.IDictionary)pet.GetType().GetMethod("ReadWork", flags).Invoke(pet, null);
                            List<string[]> done = ((List<string[]>)work["Done"]).FindAll(row => row.Length > 1 && row[1] == "article" && (row[0] == "Storm Monday" || row[0] == "Storm Day"));
                            string unsourced = (string)pet.GetType().GetMethod("Unsourced", flags).Invoke(null, new object[] { "Rain: Storms hit (SBS News)" });
                            if (pitched != 2 || rewriteAsked == null || rewriteAsked.IndexOf("Tuesday, not Monday", StringComparison.Ordinal) < 0 || !editorSaid.StartsWith("Accepted, 95% accurate to the report, try 2", StringComparison.Ordinal)
                                || done.Count != 1 || done[0][0] != "Storm Day" || unsourced != "Rain: Storms hit" || (firstAsked + rewriteAsked).IndexOf("SBS", StringComparison.Ordinal) >= 0)
                                throw new Exception("A declined article wasn't rewritten and pitched again as it should be: pitched " + pitched + ", editor " + editorSaid + ", rows " + done.Count + ", unsourced " + unsourced + ", rewrite asked " + (rewriteAsked ?? "never"));
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = onWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            if (file != null) try { System.IO.File.Delete(file); } catch (System.IO.IOException) { }
                        }
                    }
                    // Her work kept going: a desire from a need low two hours today read however the brain dresses it, its cause kept,
                    // an earlier declined article offered again once a day, and what her work earned in the budget she reports.
                    {
                        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        Func<bool> onWas = DesktopNeon.Keyless.On;
                        Func<string, string, string> ownWas = DesktopNeon.Keyless.OwnBrain;
                        Func<DesktopNeon.Keyless.Engine, string, string, string> sendWas = DesktopNeon.Keyless.Send;
                        string folder = (string)pet.GetType().GetProperty("WritingFolder", flags).GetValue(pet, null);
                        string desiresFile = System.IO.Path.Combine(folder, "desires.md"), declinedFile = System.IO.Path.Combine(folder, "article-check-declined.md");
                        string desiresHad = System.IO.File.Exists(desiresFile) ? System.IO.File.ReadAllText(desiresFile) : null;
                        string earnedWas = her.Store.Get("earned this week", "");
                        string[] causeKeys = { "low day", "low comfort", "done desires" };
                        Dictionary<string, string> causesWere = new Dictionary<string, string>();
                        foreach (string key in causeKeys) causesWere[key] = her.Store.Get(key, null);
                        try
                        {
                            foreach (DesktopNeon.Keyless.Engine one in DesktopNeon.Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            DesktopNeon.Keyless.On = delegate { return true; };
                            DesktopNeon.Keyless.OwnBrain = null;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine engine, string system, string words)
                            {
                                if (system.Contains("Write down one thing you would")) return "Here's mine:\n**NEW:** A picnic together - I'd love an afternoon outside with you and some snacks.";
                                return "{}";
                            };
                            if (System.IO.File.Exists(desiresFile)) System.IO.File.Delete(desiresFile);
                            string lowToday = DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
                            her.Store.Set("low day", lowToday);
                            her.Store.Set("low comfort", 130.0);
                            her.Store.Remove("done desires");
                            pet.GetType().GetMethod("WriteDesire", flags).Invoke(pet, null);
                            bool desired = false;
                            for (int i = 0; i < 400 && !desired; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); desired = System.IO.File.Exists(desiresFile) && System.IO.File.ReadAllText(desiresFile).Contains("A picnic together"); }
                            // Her request kept as an area of her desires' plan, its note a step.
                            desired = desired && System.IO.File.ReadAllText(desiresFile).Contains("AREA A picnic together") && System.IO.File.ReadAllText(desiresFile).Contains("- [x] (my house) ")
                                && System.IO.File.ReadAllText(desiresFile).Contains("END wanted need:comfort on " + lowToday);
                            // An article her editor declined before rewrites came in: offered again, and not again the same day.
                            Type projectType = pet.GetType().GetNestedType("Project", flags);
                            object old = Activator.CreateInstance(projectType, true);
                            projectType.GetField("File").SetValue(old, declinedFile);
                            projectType.GetField("Title").SetValue(old, "Old News");
                            projectType.GetField("Kind").SetValue(old, "article");
                            projectType.GetField("Topic").SetValue(old, "the news");
                            projectType.GetField("State").SetValue(old, "finished");
                            ((List<string>)projectType.GetField("Facts").GetValue(old)).Add("Old news: a report");
                            ((List<string>)projectType.GetField("Parts").GetValue(old)).Add("Article");
                            ((List<int>)projectType.GetField("Needs").GetValue(old)).Add(1);
                            ((List<int>)projectType.GetField("Done").GetValue(old)).Add(1);
                            ((List<string>)projectType.GetField("Written").GetValue(old)).Add("The old words of an article, written before rewrites came in.");
                            ((List<int>)projectType.GetField("WrittenIn").GetValue(old)).Add(0);
                            pet.GetType().GetMethod("SaveProject", flags).Invoke(pet, new[] { old });
                            her.Store.Set("editor article-check-declined.md", "Declined, not accurate to the report.");
                            her.Store.Set("rewrite tried article-check-declined.md", "");
                            object offered = pet.GetType().GetMethod("DeclinedArticle", flags).Invoke(pet, null);
                            string offeredFile = offered == null ? null : (string)offered.GetType().GetField("File").GetValue(offered);
                            her.Store.Set("rewrite tried article-check-declined.md", (string)pet.GetType().GetProperty("Today", flags).GetValue(pet, null));
                            object again = pet.GetType().GetMethod("DeclinedArticle", flags).Invoke(pet, null);
                            bool againSame = again != null && (string)again.GetType().GetField("File").GetValue(again) == declinedFile;
                            her.Store.Set("editor article-check-declined.md", "Declined, try 3: still made up.");
                            her.Store.Set("rewrite tried article-check-declined.md", "");
                            object spent = pet.GetType().GetMethod("DeclinedArticle", flags).Invoke(pet, null);
                            bool spentSame = spent != null && (string)spent.GetType().GetField("File").GetValue(spent) == declinedFile;
                            // What her work earned, in the budget she reports.
                            her.Store.Set("earned this week", "art:12;articles:60");
                            NeonBudget reported = (NeonBudget)pet.GetType().GetMethod("ReportBudget", flags).Invoke(pet, null);
                            int earned = 0;
                            foreach (NeonBudgetLine one in reported.Earned) earned += one.Amount;
                            // A day DesktopNeon was closed, lived through: her job by the hour worked a shift (8 hours) and paid, told.
                            string awayWork = System.IO.Path.Combine(her.Folder, "work.md");
                            string awayHad = System.IO.File.Exists(awayWork) ? System.IO.File.ReadAllText(awayWork) : null;
                            System.IO.File.WriteAllText(awayWork, "# Her work\n\n## Jobs\n- Data entry from home | data entry | 25 | hour | 40 | 0 | A check job\n");
                            her.Store.Set("worked this week", 0);
                            her.Store.Set("week from", DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                            her.Store.Set("alive at", DateTime.UtcNow.AddHours(-25).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                            double pocketBefore = her.Store.Number("pocket", 0);
                            pet.GetType().GetMethod("LivedWhileClosed", flags).Invoke(pet, null);
                            double workedAway = her.Store.Number("worked this week", -1), paidAway = her.Store.Number("pocket", 0) - pocketBefore;
                            if (awayHad == null) System.IO.File.Delete(awayWork); else System.IO.File.WriteAllText(awayWork, awayHad);
                            if (workedAway != 8 || paidAway < 199 || paidAway > 201)
                                throw new Exception("A day DesktopNeon was closed wasn't lived through: worked " + workedAway + " hours, paid " + paidAway);
                            // Two adoptables go in line for her store: priced one ask at a time, the first that no brain priced tried again.
                            int pricing = 0, mostPricing = 0, priceAsks = 0;
                            DesktopNeon.Keyless.Send = delegate(DesktopNeon.Keyless.Engine engine, string system, string words)
                            {
                                if (!system.StartsWith("You price handmade art", StringComparison.Ordinal)) return "{}";
                                int now = System.Threading.Interlocked.Increment(ref pricing);
                                mostPricing = Math.Max(mostPricing, now);
                                System.Threading.Thread.Sleep(60);
                                System.Threading.Interlocked.Decrement(ref pricing);
                                return System.Threading.Interlocked.Increment(ref priceAsks) == 1 ? "no idea" : "PRICE: 15\nSHARE: 80";
                            };
                            string storeWork = System.IO.Path.Combine(her.Folder, "work.md");
                            string storeHad = System.IO.File.Exists(storeWork) ? System.IO.File.ReadAllText(storeWork) : null;
                            System.IO.File.WriteAllText(storeWork, "# Her work\n");
                            string queueWas = her.Store.Get("to judge", "");
                            her.Store.Set("to judge", "");
                            her.Store.Set("store swept", DateTime.Now.ToString("yyyyMMddHH", System.Globalization.CultureInfo.InvariantCulture));
                            string workFolder = (string)pet.GetType().GetProperty("WorkFolder", flags).GetValue(pet, null);
                            System.IO.Directory.CreateDirectory(workFolder);
                            List<string> pieceFiles = new List<string>();
                            foreach (string name in new[] { "Check Kitten", "Check Bunny" })
                            {
                                object piece = Activator.CreateInstance(projectType, true);
                                string pieceFile = System.IO.Path.Combine(workFolder, "adoptable-" + name.ToLowerInvariant().Replace(' ', '-') + ".md");
                                pieceFiles.Add(pieceFile);
                                projectType.GetField("File").SetValue(piece, pieceFile);
                                projectType.GetField("Title").SetValue(piece, name);
                                projectType.GetField("Kind").SetValue(piece, "adoptable");
                                projectType.GetField("Topic").SetValue(piece, "adoptable");
                                projectType.GetField("State").SetValue(piece, "finished");
                                ((List<string>)projectType.GetField("Parts").GetValue(piece)).Add("Design");
                                ((List<int>)projectType.GetField("Needs").GetValue(piece)).Add(1);
                                ((List<int>)projectType.GetField("Done").GetValue(piece)).Add(1);
                                ((List<string>)projectType.GetField("Written").GetValue(piece)).Add("A small pastel creature with neon ears.");
                                ((List<int>)projectType.GetField("WrittenIn").GetValue(piece)).Add(0);
                                pet.GetType().GetMethod("SaveProject", flags).Invoke(pet, new[] { piece });
                                her.Store.Set("store tries " + System.IO.Path.GetFileName(pieceFile), 0);
                                pet.GetType().GetMethod("PutInStore", flags).Invoke(pet, new[] { piece });
                            }
                            System.Reflection.MethodInfo judgeNext = pet.GetType().GetMethod("JudgeNext", flags);
                            int stocked = 0;
                            for (int i = 0; i < 400 && stocked < 2; i++)
                            {
                                judgeNext.Invoke(pet, null);
                                Application.DoEvents();
                                System.Threading.Thread.Sleep(25);
                                System.Collections.IDictionary stockWork = (System.Collections.IDictionary)pet.GetType().GetMethod("ReadWork", flags).Invoke(pet, null);
                                stocked = ((List<string[]>)stockWork["Store"]).FindAll(row => row.Length > 0 && (row[0] == "Check Kitten" || row[0] == "Check Bunny")).Count;
                            }
                            her.Store.Set("to judge", queueWas);
                            foreach (string one in pieceFiles) try { System.IO.File.Delete(one); } catch (System.IO.IOException) { }
                            if (storeHad == null) System.IO.File.Delete(storeWork); else System.IO.File.WriteAllText(storeWork, storeHad);
                            if (stocked != 2 || mostPricing != 1 || priceAsks != 3)
                                throw new Exception("Her store's pricing didn't go one at a time and try again: in her store " + stocked + " of 2, most asked at once " + mostPricing + ", asks " + priceAsks);
                            if (!desired || offeredFile != declinedFile || againSame || spentSame || reported.Earned.Count != 2 || earned != 72)
                                throw new Exception("Neoni's work didn't keep going: desire read " + desired + ", declined offered " + (offeredFile ?? "none") + ", again the same day " + againSame + ", past her pitches " + spentSame + ", earned " + reported.Earned.Count + " lines, " + earned);
                            checks.Add("PASS Neoni's work keeps going: a desire the brain dressed in bold after a line of its own is read and kept; an article declined before rewrites came in is offered again, once a day, until her editor has seen it three times; what her work earned this week (art 12, articles 60) is in the budget she reports; a day DesktopNeon was closed is lived through, her hourly job's shift of 8 hours worked and paid; two adoptables priced for her store one ask at a time, the one no brain priced tried again");
                        }
                        finally
                        {
                            DesktopNeon.Keyless.On = onWas;
                            DesktopNeon.Keyless.OwnBrain = ownWas;
                            DesktopNeon.Keyless.Send = sendWas;
                            her.Store.Set("earned this week", earnedWas);
                            her.Store.Set("editor article-check-declined.md", "");
                            try { System.IO.File.Delete(declinedFile); } catch (System.IO.IOException) { }
                            try { if (desiresHad != null) System.IO.File.WriteAllText(desiresFile, desiresHad); else if (System.IO.File.Exists(desiresFile)) System.IO.File.Delete(desiresFile); } catch (System.IO.IOException) { }
                            foreach (KeyValuePair<string, string> one in causesWere) if (one.Value == null) her.Store.Remove(one.Key); else her.Store.Set(one.Key, one.Value);
                        }
                    }
                    // Each clutch produces exactly one bird; the young roosters do not lay.
                    her.Store.Set("cockerels", "");
                    int hensBefore = her.Store.Get("hens", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    her.Store.Set("bought wants", her.Store.Get("bought wants", "") + ";Rooster|" + DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("clutch since", DateTime.UtcNow.AddDays(-22).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("coop day", "");
                    townHost.RunTimers(90);
                    int hensAfter = her.Store.Get("hens", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    int males = her.Store.Get("cockerels", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    if (hensAfter + males != hensBefore + 1 || her.Store.Number("hatched", 0) != 1 - males || her.Store.Get("clutch since", "") != "")
                        throw new Exception("Neoni's clutch did not hatch exactly once.");
                    her.Store.Set("hatched", 0);
                    her.Store.Set("hens", "");
                    her.Store.Set("cockerels", "");
                    CheckHouseHarvest(pet, her, checks);
                    // Her week (seven days by the clock) ends: rent, power and water from her pocket, then what she sells
                    // second-hand, their points covering the rest.
                    her.Store.Set("week from", DateTime.UtcNow.AddDays(-7).AddSeconds(-1).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("owing", 0);
                    her.Store.Set("pocket", 100);
                    her.Store.Set("points", 1000.0);
                    her.Store.Set("no feeding", true);
                    // A book up in her store counts another week at the week's end, kept as it was otherwise.
                    string workFile = System.IO.Path.Combine(her.Folder, "work.md");
                    System.IO.File.WriteAllText(workFile, "# Her work\n\n## Store\n- Test book | novel | 4.99 | 70 | 0 | 0 | test-book.md\n");
                    townHost.RunTimers(60);
                    her.Store.Set("no feeding", false);
                    string billed = her.Store.Get("last bills", "");
                    double pocketAfter = her.Store.Number("pocket", -1), pointsAfter = her.Store.Number("points", -1);
                    // A light globe, fridge or bed can give out in any week, by chance: what it cost is on the bill too.
                    int billedAll = 0;
                    foreach (string line in billed.Split(',')) { int cost; if (int.TryParse(line.Trim().Substring(line.Trim().LastIndexOf(' ') + 1), out cost)) billedAll += cost; }
                    if (!billed.StartsWith("rent 400, power 39, water 3", StringComparison.Ordinal) || pocketAfter > 2 || pointsAfter >= 1000 || pointsAfter < 1000 - (billedAll - 100))
                        throw new Exception("Neoni's week of bills went wrong: " + billed + ", pocket " + pocketAfter + ", their points " + pointsAfter);
                    string workAfter = System.IO.File.ReadAllText(workFile);
                    if (!workAfter.Contains("- Test book | novel | 4.99 | 70 | 1 | 0 | test-book.md")) throw new Exception("Neoni's store didn't count her book's week: " + workAfter);
                    System.IO.File.Delete(workFile);
                    // Her money worry: still owing from last week, it's high from the week's start; with her bills covered, none.
                    her.Store.Set("week from", DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("owing", 200);
                    her.Store.Set("pocket", 0);
                    her.Store.Set("no feeding", true);
                    townHost.RunTimers(60);
                    double owingStress = her.Store.Number("stress", -1);
                    // Covered many times over, so a want bought on the way can't leave her short; her things put back after.
                    string boughtWas = her.Store.Get("bought wants", ""), savingWas = her.Store.Get("saving for", "");
                    her.Store.Set("owing", 0);
                    her.Store.Set("pocket", 20000);
                    townHost.RunTimers(60);
                    double coveredStress = her.Store.Number("stress", -1);
                    her.Store.Set("bought wants", boughtWas);
                    her.Store.Set("saving for", savingWas);
                    her.Store.Set("pocket", pocketAfter);
                    her.Store.Set("no feeding", false);
                    if (owingStress < 0.7 || coveredStress != 0) throw new Exception("Neoni's money worry read wrong: owing " + owingStress + ", covered " + coveredStress);
                    // A want that replaces one she owns: bought, the old one goes second-hand and off her wants.
                    string wantsFile = System.IO.Path.Combine(her.Folder, "wants.md");
                    string wantsWas = System.IO.File.Exists(wantsFile) ? System.IO.File.ReadAllText(wantsFile) : null;
                    string ownedWas = her.Store.Get("bought wants", ""), savingBefore = her.Store.Get("saving for", "");
                    System.IO.File.AppendAllText(wantsFile, "\nOld pen | Drawing | 50 | craft room\nNew pen | Drawing | 60 | craft room | Old pen\n");
                    her.Store.Set("bought wants", "Old pen|20261201");
                    her.Store.Set("saving for", "New pen");
                    her.Store.Set("pocket", 0);
                    her.Store.Set("no feeding", true);
                    townHost.RunTimers(90);
                    her.Store.Set("pocket", 5000);
                    her.Store.Set("pocket minutes", 9);
                    townHost.RunTimers(60);
                    string replacedOwned = her.Store.Get("bought wants", ""), replacedWants = System.IO.File.ReadAllText(wantsFile);
                    double replacedPocket = her.Store.Number("pocket", -1);
                    if (wantsWas == null) System.IO.File.Delete(wantsFile); else System.IO.File.WriteAllText(wantsFile, wantsWas);
                    her.Store.Set("bought wants", ownedWas);
                    her.Store.Set("saving for", savingBefore);
                    if (!replacedOwned.Contains("New pen|") || replacedOwned.Contains("Old pen|") || replacedWants.Contains("Old pen |") || replacedPocket < 4960 || replacedPocket > 4963)
                        throw new Exception("Neoni's new pen didn't replace her old one: owned " + replacedOwned + ", pocket " + replacedPocket);
                    // Her year: with no brain to answer her yearly review, her rent stays and the review waits to be asked again.
                    her.Store.Set("weeks", 51);
                    her.Store.Set("week from", DateTime.UtcNow.AddDays(-7).AddSeconds(-1).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    her.Store.Set("owing", 0);
                    her.Store.Set("pocket", 1000);
                    her.Store.Set("year due", false);
                    her.Store.Set("to judge", "");
                    // What the background asked before has its answer first, so it is free for the review.
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    townHost.RunTimers(60);
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    bool yearDue = her.Store.Flag("year due", false);
                    double rentAfter = her.Store.Number("rent", 400);
                    her.Store.Set("pocket", pocketAfter);
                    her.Store.Set("no feeding", false);
                    if (!yearDue || rentAfter != 400) throw new Exception("Neoni's year with no answer went wrong: due " + yearDue + ", rent " + rentAfter);
                    neoni.Open();
                    house = shown("house again");
                    slid(house, 1);
                    press(house, "Wants");
                    wantsPage = shown("wants again");
                    slid(wantsPage, 1);
                    SnapJoined(wantsPage, mainframe, System.IO.Path.Combine(output, "neoni-shelf.png"));
                    wantsPage.Close();
                    // With nothing picked, a want for one of her own topics comes before cheaper ones: the one she has most
                    // drive for.
                    string[] topicsWas = Topics.Saved(Topics.Shared);
                    // Which case this run met, by her live drives, for its PASS line.
                    string topicCase = "";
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
                        // Food is one pull from her life drive for it: past her topic's drive, a food want comes first instead.
                        int[] foodDrive = her.Personality.LifeDpi("Food"), topicDrive = her.Personality.Dpi(herTopics[0]);
                        bool foodFirst = foodDrive != null && foodDrive[0] > (topicDrive == null ? -1 : topicDrive[0]);
                        string savingFor = her.Store.Get("saving for", "");
                        bool foodWant = false;
                        foreach (object one in (System.Collections.IEnumerable)pet.GetType().GetMethod("AllWants", hidden).Invoke(pet, null))
                            if ((string)one.GetType().GetField("Name").GetValue(one) == savingFor && (string)one.GetType().GetField("Topic").GetValue(one) == "Food") foodWant = true;
                        topicCase = foodFirst ? "a food want, her drive for food above her topic's (" + savingFor + ")" : "the want of her own topic (" + savingFor + "), her topic's drive above food's";
                        if (foodFirst ? !foodWant : savingFor != "A rare find")
                            throw new Exception("Neoni didn't save for the want of her own topic (" + herTopics[0] + ")" + (foodFirst ? " or, her drive for food higher, a food" : "") + ": she saves for " + savingFor);
                    }
                    finally { Topics.Save(Topics.Shared, topicsWas ?? new string[0]); }
                    // Her coop, out the back: two hens to start, its day run as it opens.
                    // Her starting coop, whatever the checks before bought for it with the pockets they gave her.
                    if (townHost != null) { ((INeonHost)townHost).Store.Set("level coop", 1); ((INeonHost)townHost).Store.Set("hens", ""); }
                    if (townHost != null) ((INeonHost)townHost).Store.Set("coop day", "");
                    neoni.Open();
                    house = shown("house");
                    slid(house, 4);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-hens.png"));
                    press(house, "The coop");
                    Form coopWindow = shown("coop");
                    string hens = townHost == null ? "" : ((INeonHost)townHost).Store.Get("hens", ""), coopDay = townHost == null ? "" : ((INeonHost)townHost).Store.Get("coop day", "");
                    if (hens.Split(';').Length != 2 || coopDay != DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)) throw new Exception("Neoni's coop didn't start with two hens and run its day: hens " + hens + ", day " + coopDay);
                    Snap(coopWindow, System.IO.Path.Combine(output, "neoni-coop.png"));
                    Lined(coopWindow, "Neoni's coop");
                    coopWindow.Close();
                    // Her garden: a ripe lettuce (sown 33 days ago, ready at 30) waits in her bed for her to pick it, one left
                    // past its week goes, and the empty slots are sown, as her garden's day runs when its drawer opens.
                    INeonHost garden = (INeonHost)townHost;
                    int sownLong = (int)(DateTime.Now.Date.Ticks / TimeSpan.TicksPerDay) - 33, leftLong = sownLong - 20;
                    garden.Store.Set("garden", "lettuce|" + sownLong + ";lettuce|" + leftLong);
                    garden.Store.Set("fridge", "");
                    garden.Store.Set("garden day", "");
                    // Under glass at her garden's top level, so a winter month on a PC set to the north's half of the world
                    // brings no frost and every slot is sown whatever the season.
                    double gardenWas = garden.Store.Number("level garden", 1);
                    garden.Store.Set("level garden", 4);
                    garden.Store.Set("points", 123.0);
                    garden.Store.Set("pocket", 50);
                    neoni.Open();
                    house = shown("house for the garden");
                    slid(house, 5);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-garden.png"));
                    string bed = garden.Store.Get("garden", ""), fridgeNow = garden.Store.Get("fridge", "");
                    if (bed.Split(';').Length != 24 || !bed.StartsWith("lettuce|" + sownLong + ";") || bed.Contains("lettuce|" + leftLong) || fridgeNow.IndexOf("lettuce|", StringComparison.Ordinal) >= 0)
                        throw new Exception("Neoni's garden didn't keep its ripe lettuce for her to pick, lose the one left too long, and sow the rest: bed " + bed + ", fridge " + fridgeNow);
                    garden.Store.Set("level garden", gardenWas);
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
                    string recipeFile = System.IO.Path.Combine(((INeonHost)townHost).Folder, "recipes.md");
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
                    // Her writing and Craft Corner in the shelf layout: two pieces of hers, each row with its two circles (red the
                    // whole piece, yellow the part she is on), the card's blurb or plan, and a piece opened as a book.
                    string writing = System.IO.Path.Combine(((INeonHost)townHost).Folder, "writing");
                    System.IO.Directory.CreateDirectory(writing);
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "the-lantern-keeper.md"), "# The Lantern Keeper\n\nkind: novel\ntopic: mystery\nstate: writing\n"
                        + "blurb: A lighthouse keeper's apprentice finds the old lamp has been signalling to something out at sea for a hundred years, and only she can read what it says back.\n\n"
                        + "## Plan\n\n- 3/3 The lamp\n- 2/5 Low tide\n- 0/4 What the gulls know\n- 0/3 Signals\n\n## Set in stone\n\n- Mara is twelve\n- The lamp turns only in winter\n\n## Written\n\n"
                        + "### 0\n\nThe lamp had not been lit in eleven years, and yet on the first night of winter Mara saw it turning.\n\n### 0\n\nBy morning the town had an opinion about it, as the town had an opinion about everything.\n\n"
                        + "### 0\n\nOld Mrs Penhallow said nothing at all, and that was what Mara could not stop thinking about.\n\n### 1\n\nThe tide went out further than anyone had seen it go.\n\n### 1\n\nMara walked the wet sand to the rocks and found the first of the marks.\n");
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "salt-and-starlight.md"), "# Salt and Starlight\n\nkind: short story\ntopic: the sea\nstate: finished\n"
                        + "blurb: Two friends row out to count the stars on the water and lose track of the shore.\n\n## Plan\n\n- 2/2 Out\n- 2/2 Back\n\n## Set in stone\n\n- It is summer\n\n## Written\n\n"
                        + "### 0\n\nThey pushed off after supper.\n\n### 0\n\nThe water held the sky.\n\n### 1\n\nThe shore was a line of lamps.\n\n### 1\n\nThey rowed home by them.\n");
                    Func<Form, List<Control>> rowsOf = window => FindAll<Control>(window).FindAll(one => one.GetType().Name == "WhoRow" && one.Visible);
                    Func<Control, Image> markOf = row => (Image)row.GetType().GetField("Mark", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).GetValue(row);
                    neoni.Open();
                    house = shown("house");
                    slid(house, 2);
                    press(house, "Her writing");
                    Form shelfPage = shown("her writing");
                    List<Control> pieces = rowsOf(shelfPage);
                    if (pieces.Count != 2 || pieces.Exists(row => markOf(row) == null || markOf(row).Width != 39)) throw new Exception("Neoni's writing shelf doesn't list her two pieces with two circles each: " + pieces.Count + " rows.");
                    Snap(shelfPage, System.IO.Path.Combine(output, "neoni-writing.png"));
                    press(shelfPage, "Open book");
                    Form pieceBook = shown("her piece as a book");
                    if (FindAll<Control>(pieceBook).Find(one => one.GetType().Name == "Book") == null || FindAll<Control>(pieceBook).Find(one => one.Visible && one.Text == "Read aloud") == null)
                        throw new Exception("Neoni's piece didn't open as a book with Read aloud.");
                    Snap(pieceBook, System.IO.Path.Combine(output, "neoni-writing-book.png"));
                    press(pieceBook, "Back");
                    shown("her writing again").Close();
                    // Craft Corner holds the things she makes and sells, each with its price, and none of her books; her
                    // Computer's Workbook the writing she does for her jobs online, an article on the go and one done, no blog post.
                    string piecesFolder = System.IO.Path.Combine(((INeonHost)townHost).Folder, "work");
                    System.IO.Directory.CreateDirectory(piecesFolder);
                    string fox = System.IO.Path.Combine(piecesFolder, "adoptable-pastel-fox.md"), post = System.IO.Path.Combine(piecesFolder, "five-pantry-swaps.md"), blogPost = System.IO.Path.Combine(piecesFolder, "blog-three-seed-tips.md"), onTheGo = System.IO.Path.Combine(writing, "spring-planting-in-the-hills.md");
                    System.IO.File.WriteAllText(fox, "# Pastel Fox\n\nkind: adoptable\ntopic: adoptable\nstate: finished\n\n## Plan\n\n- 1/1 adoptable\n\n## Written\n\n### 0\n\nA mint and peach fox with a star on its tail and one ear folded, drawn in soft pastels.\n");
                    System.IO.File.WriteAllText(post, "# Five Pantry Swaps That Save Money\n\nkind: article\ntopic: cooking\nstate: finished\n\n## Plan\n\n- 1/1 article\n\n## Written\n\n### 0\n\nSwap one: dried beans for tins. They cost less and keep for months.\n");
                    // A blog post is her own writing, never her work: kept out of the Workbook even when left in her work.
                    System.IO.File.WriteAllText(blogPost, "# Three Seed Tips\n\nkind: blog post\ntopic: gardening\nstate: finished\n\n## Plan\n\n- 1/1 blog post\n\n## Written\n\n### 0\n\nSoak big seeds overnight before they go in.\n");
                    System.IO.File.WriteAllText(onTheGo, "# Spring Planting in the Hills\n\nkind: article\ntopic: gardening\nstate: writing\n\n## Plan\n\n- 1/1 The report in her words\n- 0/1 Her take\n- 0/1 A close\n\n## Set in stone\n\n- Growers are planting two weeks early\n- The late frost spared the vines\n\n## Written\n\n### 0\n\nGrowers across the hills are planting early this year.\n");
                    System.Reflection.MethodInfo readWork = pet.GetType().GetMethod("ReadWork", hidden), saveWork = pet.GetType().GetMethod("SaveWork", hidden);
                    object workBefore = readWork.Invoke(pet, null), withFox = readWork.Invoke(pet, null);
                    ((List<string[]>)((System.Collections.IDictionary)withFox)["Store"]).Add(new[] { "Pastel Fox", "adoptable", "15", "85", "2", "0", "adoptable-pastel-fox.md" });
                    saveWork.Invoke(pet, new[] { withFox });
                    try
                    {
                        neoni.Open();
                        house = shown("house");
                        slid(house, 3);
                        press(house, "Her crafts");
                        Form craft = shown("Craft Corner");
                        List<string> crafts = rowsOf(craft).ConvertAll(one => one.Text);
                        Control foxRow = rowsOf(craft).Find(one => one.Text == "Pastel Fox");
                        if (foxRow == null || crafts.Contains("The Lantern Keeper") || crafts.Contains("Spring Planting in the Hills")) throw new Exception("Neoni's Craft Corner isn't the things she makes and sells: " + string.Join(", ", crafts.ToArray()));
                        typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(foxRow, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                        for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Snap(craft, System.IO.Path.Combine(output, "neoni-craft.png"));
                        craft.Close();
                        neoni.Open();
                        house = shown("house");
                        slid(house, 1);
                        press(house, "Workbook");
                        Form workbook = shown("her Workbook");
                        List<string> work = rowsOf(workbook).ConvertAll(one => one.Text);
                        if (!work.Contains("Spring Planting in the Hills") || !work.Contains("Five Pantry Swaps That Save Money") || work.Contains("Pastel Fox") || work.Contains("The Lantern Keeper") || work.Contains("Three Seed Tips") || work.IndexOf("Spring Planting in the Hills") > work.IndexOf("Five Pantry Swaps That Save Money"))
                            throw new Exception("Neoni's Workbook isn't her work writing, on the go first: " + string.Join(", ", work.ToArray()));
                        Snap(workbook, System.IO.Path.Combine(output, "neoni-workbook.png"));
                        // The card's dates line: started today on the go; started and finished today once done.
                        Func<string> datesShown = () => { Control card = FindAll<Control>(workbook).Find(one => one.GetType().Name == "ShelfCard" && one.Visible); return card == null ? null : (string)card.GetType().GetField("Dates", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).GetValue(card); };
                        string cardDay = DateTime.Now.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(), onTheGoDates = datesShown();
                        if (onTheGoDates != "STARTED " + cardDay) throw new Exception("Neoni's Workbook card on the go doesn't show its start: " + onTheGoDates);
                        // A finished piece's card carries both its dates under the foot.
                        Action<string> pick = title => { typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(rowsOf(workbook).Find(one => one.Text == title), new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) }); for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
                        pick("Five Pantry Swaps That Save Money");
                        Snap(workbook, System.IO.Path.Combine(output, "neoni-workbook-finished.png"));
                        if (datesShown() != "STARTED " + cardDay + "   FINISHED " + cardDay) throw new Exception("Neoni's finished Workbook card doesn't show both dates: " + datesShown());
                        pick("Spring Planting in the Hills");
                        press(workbook, "Read so far");
                        Form workBook = shown("her article as a book");
                        Snap(workBook, System.IO.Path.Combine(output, "neoni-workbook-book.png"));
                        workBook.Close();
                    }
                    finally
                    {
                        saveWork.Invoke(pet, new[] { workBefore });
                        foreach (string made in new[] { fox, post, blogPost, onTheGo }) if (System.IO.File.Exists(made)) System.IO.File.Delete(made);
                    }
                    // Her notebook pages follow her side: her switch (its own step, sys.md agreeing, files left in place) and on
                    // air each close one up and stop its reading; a reading that has ended leaves her next line alone.
                    {
                        INeonPersonality me = ((INeonHost)townHost).Personality;
                        INeonVoice townVoice = ((INeonHost)townHost).Voice;
                        bool senpaiWas = Brain.SenpaiOn, airWas = Brain.OnAir, prefAirWas = preferences.OnAir, prefSenpaiWas = preferences.SenpaiOn;
                        string sidesWas = sidesData;
                        System.Text.StringBuilder longRead = new System.Text.StringBuilder();
                        for (int i = 0; i < 40; i++) longRead.Append("This is sentence " + (i + 1) + " of a long page of her notebook, read out in parts. ");
                        System.Reflection.MethodInfo openPage = pet.GetType().GetMethod("Open", hidden, null, new[] { typeof(string), typeof(Func<Control>) }, null);
                        System.Reflection.FieldInfo reading = pet.GetType().GetField("notebookReading", hidden);
                        Func<Control> blank = delegate { return new Panel(); };
                        Action settle = delegate { for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
                        Func<bool> pageUp = delegate { Form sheet = mainframe.ModPageShown; return sheet != null && sheet.Visible; };
                        List<string> sideWrong = new List<string>();
                        try
                        {
                            // A cleanup ever, read through her host from the mark in her data.
                            string cleanedMark = System.IO.Path.Combine(sidesData, SidesCleanedMark);
                            bool cleanedHad = System.IO.File.Exists(cleanedMark);
                            System.IO.File.WriteAllText(cleanedMark, "");
                            bool cleanedRead = me.SenpaiCleaned;
                            System.IO.File.Delete(cleanedMark);
                            bool cleanedGone = !me.SenpaiCleaned;
                            if (cleanedHad) System.IO.File.WriteAllText(cleanedMark, "");
                            if (!cleanedRead || !cleanedGone) sideWrong.Add("a cleanup read wrong through her host: marked " + cleanedRead + ", unmarked " + !cleanedGone);
                            sidesData = null;
                            Brain.OnAir = false; Brain.SenpaiOn = true;
                            bool liveRead = me.Senpai;
                            Brain.OnAir = true;
                            bool airRead = me.Senpai;
                            Brain.OnAir = false; Brain.SenpaiOn = false;
                            bool offRead = me.Senpai;
                            if (!liveRead || airRead || offRead) sideWrong.Add("her side read wrong: on " + liveRead + ", on air " + airRead + ", off " + offRead);
                            string otherNotes = (string)pet.GetType().GetProperty("OtherNotebooks", hidden).GetValue(pet, null);
                            if (otherNotes != System.IO.Path.Combine(((INeonHost)townHost).Folder, Personalities.SenpaiName, "writing")) sideWrong.Add("her other side's notebooks not in her mod's side folder: " + otherNotes);
                            preferences.OnAir = false; ReadOnAir(); TellSide();
                            openPage.Invoke(pet, new object[] { "Ink & Ember > Her journal", blank }); settle();
                            bool upFirst = pageUp();
                            reading.SetValue(pet, true); townVoice.ReadAloud(longRead.ToString()); settle();
                            bool readFirst = aloudParts != null;
                            SysLines.SetSenpai(true); SwitchedTo(true); settle();
                            bool closedBySwitch = !pageUp(), stoppedBySwitch = !(bool)reading.GetValue(pet) && aloudParts == null;
                            openPage.Invoke(pet, new object[] { "Ink & Ember > Her desires", blank }); settle();
                            bool upAgain = pageUp();
                            reading.SetValue(pet, true); townVoice.ReadAloud(longRead.ToString()); settle();
                            bool readAgain = aloudParts != null;
                            preferences.OnAir = true; ReadOnAir(); settle();
                            bool closedByAir = !pageUp(), stoppedByAir = !(bool)reading.GetValue(pet) && aloudParts == null;
                            if (!upFirst || !readFirst || !closedBySwitch || !stoppedBySwitch || !upAgain || !readAgain || !closedByAir || !stoppedByAir)
                                sideWrong.Add("a notebook page not closed the moment her side changed: up " + upFirst + ", reading " + readFirst + ", closed by her switch " + closedBySwitch + ", reading stopped " + stoppedBySwitch + ", up again " + upAgain + ", reading " + readAgain + ", closed on air " + closedByAir + ", reading stopped " + stoppedByAir);
                            // Her talk closed ends a reading going, so it can't stay live and cut a later line.
                            townVoice.ReadAloud(longRead.ToString()); settle();
                            bool liveBeforeClose = townVoice.Reading && aloudParts != null;
                            CloseTalk();
                            bool endedByClose = !townVoice.Reading && aloudParts == null;
                            if (!liveBeforeClose || !endedByClose) sideWrong.Add("her talk closed didn't end a reading: reading " + liveBeforeClose + ", ended " + endedByClose);
                            // A reading that has ended, then a line of hers, then her switch with the flag left set: the line stays.
                            preferences.OnAir = false; ReadOnAir(); settle();
                            pet.GetType().GetMethod("NotebookReadAloud", hidden).Invoke(pet, new object[] { "A short page of her notebook, read out." });
                            bool shortLive = townVoice.Reading && (bool)reading.GetValue(pet);
                            for (int i = 0; i < 800 && (townVoice.Reading || (bool)reading.GetValue(pet)); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                            bool shortEnded = !townVoice.Reading && !(bool)reading.GetValue(pet);
                            Say("A line of hers after the reading.");
                            reading.SetValue(pet, true);
                            SysLines.SetSenpai(false); SwitchedTo(false);
                            bool lineKept = speech != null;
                            settle();
                            if (!shortLive || !shortEnded || !lineKept) sideWrong.Add("a reading that had ended cut her next line at her switch: reading " + shortLive + ", ended and let go " + shortEnded + ", line kept " + lineKept);
                        }
                        finally
                        {
                            townVoice.Stop();
                            preferences.OnAir = prefAirWas; ReadOnAir();
                            if (preferences.SenpaiOn != prefSenpaiWas) { SysLines.SetSenpai(prefSenpaiWas); SwitchedTo(prefSenpaiWas); }
                            Brain.SenpaiOn = senpaiWas; Brain.OnAir = airWas; TellSide(); settle();
                            sidesData = sidesWas;
                        }
                        if (sideWrong.Count > 0) throw new Exception("Neoni's notebooks didn't follow her side: " + string.Join("; ", sideWrong.ToArray()));
                        checks.Add("PASS Neoni's notebook pages close the moment her side changes, by her switch or on air, their reading aloud stopped; on air reads as her plain side; her other side's notebooks in her mod's side folder");
                    }
                    checks.Add("PASS Neoni's pieces where they live: Her writing in Ink & Ember her books, on the go beside finished; Craft Corner's Her crafts the things she makes and sells, an adoptable with its price and none of her books; her Computer's Workbook her work writing, an article on the go before one done and no blog post, the card's dates line STARTED on the go and STARTED and FINISHED once done (neoni-writing, neoni-craft and neoni-workbook.png)");
                    // Her drawing practice: sittings drawn by her own code and kept, a piece of Craft Corner's with its
                    // own key, her hand for lines growing with each sheet, and the drawing skill she carries readable.
                    {
                        INeonHost me = (INeonHost)townHost;
                        System.Reflection.MethodInfo practise = pet.GetType().GetMethod("Practise", hidden), hand = pet.GetType().GetMethod("Hand", hidden);
                        double handBefore = (double)hand.Invoke(pet, new object[] { "lines" });
                        // Her notes for the lesson she starts, from its videos: stand-in pages and a stand-in brain, nothing sent.
                        string practice = System.IO.Path.Combine(writing, "drawing-practice.md"), sheets = System.IO.Path.Combine(writing, "drawing");
                        Func<string, string> pagesWas = LessonVideos.StandIn;
                        Func<bool> freeWas = Keyless.On;
                        Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
                        Func<string, string, string> ownWas = Keyless.OwnBrain;
                        Func<string, byte[], string> seeWas = Keyless.SeeWith;
                        Func<bool> picturesWas = Keyless.FallbackOn;
                        int perMinuteWas = Keyless.Engines[0].PerMinute, seerWas = Keyless.Seer.PerMinute;
                        string notesAsked = null, sheetAsked = null, sheetDrawn = null;
                        Func<string, Bitmap> hordeWas = HordePictures.StandIn;
                        try
                        {
                            Keyless.Engines[0].PerMinute = 0; Keyless.Seer.PerMinute = 0;
                            HordePictures.StandIn = delegate(string words) { sheetDrawn = sheetDrawn ?? words; Bitmap made = new Bitmap(64, 64); using (Graphics g = Graphics.FromImage(made)) g.Clear(Color.SkyBlue); return made; };
                            Keyless.FallbackOn = delegate { return true; };
                            Keyless.SeeWith = delegate(string question, byte[] png) { sheetAsked = question; return "Lines: weak, they wobble.\nWORST: the lines wobble\nCHANGE: ghost each line first"; };
                            LessonVideos.StandIn = delegate(string address)
                            {
                                if (address.Contains("/results?")) return "{\"videoRenderer\":{\"videoId\":\"lesson00000\",\"title\":{\"runs\":[{\"text\":\"Lesson 0: Getting Ready\"}]}}}";
                                if (address.Contains("watch?")) return "\"captionTracks\":[{\"baseUrl\":\"https://www.youtube.com/api/timedtext?v=lesson00000\",\"languageCode\":\"en\"}]";
                                if (address.Contains("timedtext")) return "<transcript><text start=\"0\" dur=\"3\">Draw from your shoulder, not your wrist.</text></transcript>";
                                throw new System.Net.WebException("not a stand-in page");
                            };
                            foreach (Keyless.Engine one in Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                            Keyless.On = delegate { return true; };
                            Keyless.OwnBrain = null;
                            Keyless.Send = delegate(Keyless.Engine one, string system, string words)
                            {
                                if (words.StartsWith("The lesson:", StringComparison.Ordinal)) notesAsked = words;
                                return "NOTE: shoulder, not wrist\nNOTE: ghost each line first\nI'll watch that my lines stay smooth from one end to the other.";
                            };
                            for (int i = 0; i < 4; i++) practise.Invoke(pet, null);
                            Func<bool> written = delegate { string had = System.IO.File.Exists(practice) ? System.IO.File.ReadAllText(practice) : ""; return had.IndexOf("- shoulder, not wrist", StringComparison.Ordinal) >= 0 && had.IndexOf("Feedback: the lines wobble; next time, ghost each line first.", StringComparison.Ordinal) >= 0; };
                            for (int i = 0; i < 800 && !written(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        }
                        finally { LessonVideos.StandIn = pagesWas; Keyless.On = freeWas; Keyless.Send = sendWas; Keyless.OwnBrain = ownWas; Keyless.SeeWith = seeWas; Keyless.FallbackOn = picturesWas; Keyless.Engines[0].PerMinute = perMinuteWas; Keyless.Seer.PerMinute = seerWas; HordePictures.StandIn = hordeWas; }
                        // Each sheet looked at as a teacher would (a stand-in, nothing sent), the worst point and the change kept under it and in her notes.
                        string drawingNotes = System.IO.Path.Combine(((INeonHost)townHost).Folder, "skills", "drawing-practice.md");
                        if (sheetAsked == null || sheetAsked.IndexOf("my practice sheet of", StringComparison.Ordinal) < 0 || sheetAsked.IndexOf("WORST:", StringComparison.Ordinal) < 0
                            || sheetDrawn == null || sheetDrawn.IndexOf("a drawing practice sheet of", StringComparison.Ordinal) < 0 || sheetAsked.IndexOf("The left is a real picture of a drawing practice sheet of", StringComparison.Ordinal) < 0
                            || System.IO.File.ReadAllText(practice).IndexOf("Feedback: the lines wobble; next time, ghost each line first.", StringComparison.Ordinal) < 0
                            || !System.IO.File.Exists(drawingNotes) || System.IO.File.ReadAllText(drawingNotes).IndexOf("the lines wobble; next time, ghost each line first", StringComparison.Ordinal) < 0)
                            throw new Exception("Her drawing sheets weren't looked at for feedback: asked " + (sheetAsked != null));
                        string notes = System.IO.File.Exists(practice) ? System.IO.File.ReadAllText(practice) : "";
                        if (notesAsked == null || notesAsked.IndexOf("Lesson 0: Getting Ready: Draw from your shoulder, not your wrist.", StringComparison.Ordinal) < 0 || notesAsked.IndexOf("The know-how:", StringComparison.Ordinal) < 0
                            || notes.IndexOf("- shoulder, not wrist", StringComparison.Ordinal) < 0 || notes.IndexOf("lines stay smooth", StringComparison.Ordinal) < 0)
                            throw new Exception("Her lesson notes weren't written from its videos and her skill: asked " + (notesAsked == null ? "nothing" : notesAsked.Substring(0, Math.Min(200, notesAsked.Length))) + "; kept " + notes.Length + " chars");
                        double handAfter = (double)hand.Invoke(pet, new object[] { "lines" });
                        int drawn = System.IO.Directory.Exists(sheets) ? System.IO.Directory.GetFiles(sheets, "sheet-*.png").Length : 0;
                        string kept = System.IO.File.Exists(practice) ? System.IO.File.ReadAllText(practice) : "";
                        string skill = me.Brain.Skill("drawing-practice");
                        if (drawn != 4 || kept.IndexOf("kind: drawing practice", StringComparison.Ordinal) < 0 || kept.IndexOf("AREA Lesson 1: lines", StringComparison.Ordinal) < 0 || kept.IndexOf("- [x] (her desk) ghosted planes", StringComparison.Ordinal) < 0 || kept.IndexOf("- [x] (her desk) my notes for the lesson", StringComparison.Ordinal) < 0 || kept.IndexOf("[sheet] sheet-004.png", StringComparison.Ordinal) < 0 || handAfter <= handBefore || string.IsNullOrEmpty(skill) || skill.IndexOf("ghost", StringComparison.OrdinalIgnoreCase) < 0)
                            throw new Exception("Neoni's drawing practice went wrong: " + drawn + " sheets, hand " + handBefore + " to " + handAfter + ", skill " + (skill == null ? "none" : skill.Length + " chars") + ", kept " + kept.Length + " chars");
                        neoni.Open();
                        house = shown("house");
                        slid(house, 3);
                        press(house, "Her crafts");
                        Form drawCorner = shown("Craft Corner with her drawing");
                        Control drawRow = rowsOf(drawCorner).Find(one => one.Text == "Drawing practice");
                        if (drawRow == null) throw new Exception("Her drawing practice isn't in Craft Corner: " + string.Join(", ", rowsOf(drawCorner).ConvertAll(one => one.Text).ToArray()));
                        typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(drawRow, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                        for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        if (!FindAll<Control>(drawCorner).Exists(one => one.Visible && one.Text == "Her sheets")) throw new Exception("Her drawing practice's key isn't Her sheets.");
                        Snap(drawCorner, System.IO.Path.Combine(output, "neoni-drawing.png"));
                        press(drawCorner, "Her sheets");
                        Form drawBook = shown("her drawing practice as a book");
                        Control drawPages = FindAll<Control>(drawBook).Find(one => one.GetType().Name == "Book");
                        drawPages.GetType().GetMethod("Turn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(drawPages, new object[] { 1 });
                        for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Snap(drawBook, System.IO.Path.Combine(output, "neoni-drawing-book.png"));
                        drawBook.Close();
                    }
                    // The outlet a news item came from never shows: her feeds' six named in brackets go, anywhere, other brackets stay.
                    {
                        System.Reflection.MethodInfo unsourced = pet.GetType().GetMethod("Unsourced", hidden);
                        Func<string, string> cut = delegate(string item) { return (string)unsourced.Invoke(null, new object[] { item }); };
                        if (cut("Secret laws: what are they? (SBS News)") != "Secret laws: what are they?" || cut("Heat (ABC News) and rain (The Guardian) today") != "Heat and rain today"
                            || cut("Lights out (again)") != "Lights out (again)")
                            throw new Exception("Neoni's news items keep their outlet or lose other brackets: " + cut("Heat (ABC News) and rain (The Guardian) today") + " / " + cut("Lights out (again)"));
                    }
                    // OpenSCAD's row in her Toggles fold ships off.
                    {
                        ToolStripMenuItem fold, scadRow = null;
                        if (modFolds.TryGetValue("neoni", out fold)) foreach (ToolStripItem one in fold.DropDownItems) if (one.Text == "OpenSCAD") scadRow = one as ToolStripMenuItem;
                        if (scadRow == null || scadRow.Checked) throw new Exception("Neoni's OpenSCAD row isn't in her Toggles fold, off: " + (scadRow == null ? "none" : "on"));
                    }
                    // Wherever a task takes her she stands by it: each place reached over her floor on the painted plan, every
                    // stretch of the way on it, ending on the floor nearest what she uses or on the place itself; pictured with
                    // her at every place (neoni-places.png).
                    {
                        Type neoniType = pet.GetType();
                        Dictionary<string, Point> usables = (Dictionary<string, Point>)neoniType.GetField("Usables", hidden).GetValue(null), spots = (Dictionary<string, Point>)neoniType.GetField("Spots", hidden).GetValue(null);
                        System.Reflection.FieldInfo routeOf = neoniType.GetField("route", hidden), herAtOf = neoniType.GetField("herAt", hidden);
                        bool[,] floor = (bool[,])neoniType.GetMethod("Walkable", hidden).Invoke(pet, null);
                        System.Reflection.MethodInfo goTo = neoniType.GetMethod("GoTo", hidden), nearestFloor = neoniType.GetMethod("NearestFloor", hidden);
                        List<string> places = new List<string>(usables.Keys), off = new List<string>();
                        foreach (string one in spots.Keys) if (!places.Contains(one)) places.Add(one);
                        // The rooms her wants sit in are places she goes too.
                        foreach (object want in (System.Collections.IEnumerable)neoniType.GetField("wants", hidden).GetValue(pet))
                        {
                            string room = ((string)want.GetType().GetField("Room").GetValue(want) ?? "").Trim().ToLowerInvariant();
                            if (room.Length > 0 && !places.Contains(room)) off.Add(room + " (a want's room she can't go to)");
                        }
                        Func<Point, bool> onFloor = delegate(Point at) { return at.X >= 0 && at.Y >= 0 && at.X < floor.GetLength(0) && at.Y < floor.GetLength(1) && floor[at.X, at.Y]; };
                        Func<Point, Point, bool> clearLine = delegate(Point from, Point to)
                        {
                            int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y))));
                            for (int i = 0; i <= steps; i++)
                                if (!onFloor(new Point((int)Math.Round(from.X + (to.X - from.X) * i / (double)steps), (int)Math.Round(from.Y + (to.Y - from.Y) * i / (double)steps)))) return false;
                            return true;
                        };
                        foreach (KeyValuePair<string, Point> spot in spots) if (!onFloor(spot.Value)) off.Add(spot.Key + " isn't on her floor");
                        Point was = (Point)herAtOf.GetValue(pet), home = spots["living room"];
                        Dictionary<string, Point> stood = new Dictionary<string, Point>();
                        foreach (string place in places)
                        {
                            herAtOf.SetValue(pet, home);
                            goTo.Invoke(pet, new object[] { place });
                            List<Point> route = new List<Point>((List<Point>)routeOf.GetValue(pet));
                            Point end = route.Count > 0 ? route[route.Count - 1] : home;
                            Point thing = usables.ContainsKey(place) ? usables[place] : spots[place];
                            Point stand = (Point)nearestFloor.Invoke(pet, new object[] { thing });
                            bool over = true;
                            Point from = home;
                            foreach (Point at in route) { if (!clearLine(from, at)) over = false; from = at; }
                            stood[place] = end;
                            if (!over || end != stand) off.Add(place + (end != stand ? " ended at " + end + ", the floor nearest it " + stand : "") + (over ? "" : ", not over her floor"));
                        }
                        herAtOf.SetValue(pet, was);
                        ((List<Point>)routeOf.GetValue(pet)).Clear();
                        // Where she stands to use a thing is the floor nearest it by straight distance, not a corner as many steps off.
                        foreach (KeyValuePair<string, Point> thing in usables)
                        {
                            Point stand = (Point)nearestFloor.Invoke(pet, new object[] { thing.Value });
                            int got = (stand.X - thing.Value.X) * (stand.X - thing.Value.X) + (stand.Y - thing.Value.Y) * (stand.Y - thing.Value.Y), best = int.MaxValue;
                            for (int dy = -160; dy <= 160; dy++)
                                for (int dx = -160; dx <= 160; dx++)
                                    if (dx * dx + dy * dy < best && onFloor(new Point(thing.Value.X + dx, thing.Value.Y + dy))) best = dx * dx + dy * dy;
                            if (best != int.MaxValue && got != best) off.Add(thing.Key + " stood " + Math.Round(Math.Sqrt(got), 1) + " off where " + Math.Round(Math.Sqrt(best), 1) + " was free");
                        }
                        // Her floor tinted, a gold line from where she stands to what she uses, her feet at each place.
                        using (Bitmap plan = (Bitmap)neoniType.GetMethod("Plan", hidden).Invoke(pet, null))
                        using (Bitmap placesShown = new Bitmap(floor.GetLength(0), floor.GetLength(1) + 24))
                        using (Graphics g = Graphics.FromImage(placesShown))
                        using (Brush tint = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
                        using (Pen line = new Pen(Color.Gold, 2))
                        using (Font small = new Font("Segoe UI", 8f))
                        {
                            g.Clear(Color.Black);
                            g.DrawImageUnscaled(plan, 0, 0);
                            for (int y = 0; y < floor.GetLength(1); y++)
                                for (int x = 0; x < floor.GetLength(0); x++)
                                {
                                    if (!floor[x, y]) continue;
                                    int run = x;
                                    while (run < floor.GetLength(0) && floor[run, y]) run++;
                                    g.FillRectangle(tint, x, y, run - x, 1);
                                    x = run;
                                }
                            foreach (KeyValuePair<string, Point> one in stood)
                            {
                                Point thing = usables.ContainsKey(one.Key) ? usables[one.Key] : spots[one.Key];
                                g.DrawLine(line, one.Value, thing);
                                g.FillEllipse(Brushes.Cyan, one.Value.X - 4, one.Value.Y - 4, 9, 9);
                                TextRenderer.DrawText(g, one.Key, small, new Point(one.Value.X + 6, one.Value.Y - 7), Color.White, Color.Black);
                            }
                            TextRenderer.DrawText(g, "Cyan: her feet, gold: to what she uses. Lit: her floor. " + (off.Count == 0 ? "Every place stood by." : off.Count + " off."), small, new Point(4, floor.GetLength(1) + 4), Color.White);
                            placesShown.Save(System.IO.Path.Combine(output, "neoni-places.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        if (off.Count > 0) throw new Exception("Neoni doesn't stand by what she uses: " + string.Join("; ", off.ToArray()));
                    }
                    // Her 3D printing: each print kept in its book, a made model's picture under its name; the book's first
                    // entry OpenSCAD's warning, lined up as the book's own text, its key under it on the first spread only.
                    {
                        INeonHost me = (INeonHost)townHost;
                        System.Reflection.MethodInfo keep = pet.GetType().GetMethod("KeepPrint", hidden), scadIn = pet.GetType().GetMethod("ScadIn", hidden);
                        // The fox made by OpenSCAD itself, laid from its zip beside the source into this run's folder; none without it.
                        string models = System.IO.Path.Combine(me.Folder, "models"), stl = null, zip = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(output)), "..", "_tools", "dl", "openscad-2021.01", "openscad.zip");
                        string scadWas = Modeler.Folder;
                        try
                        {
                            Modeler.Folder = System.IO.Path.Combine(output, "openscad");
                            string why = System.IO.File.Exists(zip) ? Modeler.Lay(zip) : "no copy of its zip in _tools";
                            if (why == null) stl = Modeler.Make("$fn = 32;\nscale([1.5, 0.9, 1]) translate([0, 0, 14]) sphere(r = 9);\ntranslate([13, 0, 24]) sphere(r = 7);\n"
                                + "translate([18, 0, 22]) rotate([0, 90, 0]) cylinder(h = 9, r1 = 4, r2 = 1);\ntranslate([12, -4, 28]) rotate([-12, 0, 0]) cylinder(h = 9, r1 = 3, r2 = 0);\n"
                                + "translate([12, 4, 28]) rotate([12, 0, 0]) cylinder(h = 9, r1 = 3, r2 = 0);\nfor (x = [-7, 7]) for (y = [-4, 4]) translate([x, y, 0]) cylinder(h = 10, r = 2);\n"
                                + "translate([-15, 0, 18]) rotate([0, 40, 0]) scale([1.8, 0.7, 0.7]) sphere(r = 7);\ntranslate([-24, 0, 25.5]) sphere(r = 4);\n", "print-001", models, out why);
                            // Before her first print, her book is listed in Craft Corner, so its warning and its Switch on key can be read.
                            pet.GetType().GetMethod("Prints", hidden).Invoke(pet, new object[] { true });
                            bool bookListed = false;
                            foreach (object piece in (System.Collections.IList)pet.GetType().GetMethod("Projects", hidden).Invoke(pet, null))
                                if ((string)piece.GetType().GetField("Title").GetValue(piece) == "3D printing") bookListed = true;
                            if (!bookListed) throw new Exception("Her 3D printing book wasn't listed before her first print.");
                            if (stl == null) checks.Add("LIMIT Neoni's print kept without its model: " + why);
                            else if (!Modeler.Look(stl).StartsWith("1 piece,", StringComparison.Ordinal)) throw new Exception("The check's fox isn't one piece: " + Modeler.Look(stl));
                            keep.Invoke(pet, new object[] { "Neon fox", "A small fox, its tail curled round its paws, painted in neon orange.", stl, stl == null ? null : Modeler.Look(stl) });
                            // How she learns to model: a sitting at her step's exercise made by OpenSCAD, read back, kept in her book
                            // and learned from by a stand-in brain; three whole in a row move her on. Nothing sent.
                            if (stl != null)
                            {
                                Func<bool> freeWas = Keyless.On;
                                Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
                                Func<string, string, string> ownWas = Keyless.OwnBrain;
                                Func<string, byte[], string> seeWas = Keyless.SeeWith;
                                Func<bool> picturesWas = Keyless.FallbackOn;
                                int perMinuteWas = Keyless.Engines[0].PerMinute, seerWas = Keyless.Seer.PerMinute;
                                string modelAsked = null, modelDrawn = null;
                                Func<string, Bitmap> hordeWas = HordePictures.StandIn;
                                string scriptAsked = null, lessonAsked = null, skillFile = System.IO.Path.Combine(me.Folder, "skills", "3d-modelling.md");
                                Dictionary<Keyless.Engine, int[]> limitsWas = new Dictionary<Keyless.Engine, int[]>();
                                try
                                {
                                    // No limits on the stand-in: Neoni's other asks meanwhile (her thoughts, her journal) used up a brain's hour
                                    // or day of slots on a busy run, and the lesson ask then found none to answer it.
                                    foreach (Keyless.Engine one in Keyless.Engines) { limitsWas[one] = new[] { one.PerMinute, one.PerHour, one.PerDay }; one.PerMinute = one.PerHour = one.PerDay = 0; one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                                    Keyless.On = delegate { return true; };
                                    Keyless.OwnBrain = null;
                                    Keyless.Send = delegate(Keyless.Engine one, string system, string words)
                                    {
                                        if (words.StartsWith("Make:", StringComparison.Ordinal)) { scriptAsked = system + "\n" + words; return "```openscad\ncube([20, 20, 20]);\n```"; }
                                        if (words.StartsWith("You made:", StringComparison.Ordinal)) { lessonAsked = words; return "LESSON: round the dice's corners with hull next time."; }
                                        // Her other asks meanwhile get a plain answer, so no stand-in brain is rested as failing.
                                        return "Okay.";
                                    };
                                    Keyless.Engines[0].PerMinute = 0; Keyless.Seer.PerMinute = 0;
                                    Keyless.FallbackOn = delegate { return true; };
                                    Keyless.SeeWith = delegate(string question, byte[] png) { modelAsked = question; return "WORST: its edges are sharp\nCHANGE: round them with hull"; };
                                    HordePictures.StandIn = delegate(string words) { modelDrawn = words; Bitmap made = new Bitmap(64, 64); using (Graphics g = Graphics.FromImage(made)) g.Clear(Color.White); return made; };
                                    // Only a picture in the mod's own folder is looked at: one from elsewhere gets nothing and sends nothing.
                                    string outsideSaid = "waiting";
                                    me.Brain.LookAt(System.IO.Path.Combine(Environment.SystemDirectory, "..", "web", "screen", "img100.jpg"), "What is this?", delegate(string heard) { outsideSaid = heard; });
                                    for (int i = 0; i < 200 && outsideSaid == "waiting"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                                    if (outsideSaid != null || modelAsked != null) throw new Exception("A picture outside Neoni's folder was looked at: " + (outsideSaid ?? "nothing came back") + " / " + (modelAsked ?? "none sent"));
                                    me.Store.Set("openscad", true);
                                    // A sitting waits for her other asks, as her thoughts do.
                                    System.Reflection.FieldInfo askingOut = pet.GetType().GetField("asking", hidden);
                                    for (int i = 0; i < 1200 && (bool)askingOut.GetValue(pet); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                    foreach (Keyless.Engine one in Keyless.Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                                    pet.GetType().GetMethod("ModelPractice", hidden).Invoke(pet, null);
                                    for (int i = 0; i < 2400 && (!System.IO.File.Exists(skillFile) || System.IO.File.ReadAllText(skillFile).IndexOf("round the dice", StringComparison.Ordinal) < 0); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                }
                                finally
                                {
                                    Keyless.On = freeWas; Keyless.Send = sendWas; Keyless.OwnBrain = ownWas; Keyless.SeeWith = seeWas; Keyless.FallbackOn = picturesWas; Keyless.Engines[0].PerMinute = perMinuteWas; Keyless.Seer.PerMinute = seerWas; HordePictures.StandIn = hordeWas; me.Store.Set("openscad", false);
                                    foreach (KeyValuePair<Keyless.Engine, int[]> one in limitsWas) { one.Key.PerMinute = one.Value[0]; one.Key.PerHour = one.Value[1]; one.Key.PerDay = one.Value[2]; }
                                }
                                string practised = System.IO.File.ReadAllText(System.IO.Path.Combine(writing, "3d-printing.md"));
                                System.Reflection.MethodInfo counted = pet.GetType().GetMethod("StepCounted", hidden);
                                counted.Invoke(pet, new object[] { "1 piece, 30 x 30 x 30 mm, standing on its base" });
                                counted.Invoke(pet, new object[] { "1 piece, 30 x 30 x 30 mm, standing on its base" });
                                double stepNow = me.Store.Number("model step", 0);
                                counted.Invoke(pet, new object[] { "2 separate pieces, 30 x 30 x 30 mm, standing on its base" });
                                List<string> missed = new List<string>();
                                string notes = System.IO.File.Exists(skillFile) ? System.IO.File.ReadAllText(skillFile) : "";
                                if (scriptAsked == null) missed.Add("no script asked");
                                else
                                {
                                    if (scriptAsked.IndexOf("You are on the step: Shapes", StringComparison.Ordinal) < 0) missed.Add("no step in the script ask");
                                    if (scriptAsked.IndexOf("Make: a dice", StringComparison.Ordinal) < 0) missed.Add("not the step's exercise");
                                    if (scriptAsked.IndexOf("hull()", StringComparison.Ordinal) < 0) missed.Add("no modelling skill in the script ask");
                                }
                                if (lessonAsked == null || lessonAsked.IndexOf("What came out: 1 piece, 20 x 20 x 20 mm, standing on its base", StringComparison.Ordinal) < 0) missed.Add("no lesson asked from what came out");
                                if (practised.IndexOf("Practice: a dice", StringComparison.Ordinal) < 0 || practised.IndexOf("| 1 piece, 20 x 20 x 20 mm, standing on its base", StringComparison.Ordinal) < 0) missed.Add("the practice isn't in her book with what it came out as");
                                if (notes.IndexOf("round the dice", StringComparison.Ordinal) < 0) missed.Add("the lesson isn't in her notes (" + notes.Length + " chars)");
                                if (stepNow != 1) missed.Add("step " + stepNow + " after three whole");
                                if (modelAsked == null || modelAsked.IndexOf("my model of a dice", StringComparison.Ordinal) < 0) missed.Add("its picture wasn't looked at");
                                if (modelDrawn == null || !modelDrawn.StartsWith("a dice,", StringComparison.Ordinal) || modelAsked == null || modelAsked.IndexOf("The left is a real picture of a dice", StringComparison.Ordinal) < 0
                                    || !System.IO.File.Exists(System.IO.Path.Combine(me.Folder, "references", "a-dice.png"))) missed.Add("no real picture of a dice from AI Horde to grade against");
                                if (practised.IndexOf("Feedback: its edges are sharp; next time, round them with hull.", StringComparison.Ordinal) < 0) missed.Add("the feedback isn't in her book");
                                if (lessonAsked == null || lessonAsked.IndexOf("A teacher who looked at its picture said: Feedback: its edges are sharp", StringComparison.Ordinal) < 0) missed.Add("the feedback didn't go into what she learns from");
                                if (me.Store.Number("whole in a row", 0) != 0) missed.Add("one in pieces didn't start the count again");
                                if (missed.Count > 0) throw new Exception("Neoni didn't learn from her modelling: " + string.Join("; ", missed.ToArray()));
                                me.Store.Set("model step", 0);
                                checks.Add("PASS Neoni learns to model: a sitting at her step's exercise (a dice) written from the skill she carries, made by OpenSCAD, read back as one piece standing on its base, kept in her book and a lesson kept in her notes; three whole in a row move her on a step, one in pieces starts the count again");
                            }
                        }
                        finally { Modeler.Folder = scadWas; }
                        keep.Invoke(pet, new object[] { "Tiny arcade cabinet", "A palm-sized arcade cabinet with a glowing pink screen.", null, null });
                        string fenced = (string)scadIn.Invoke(null, new object[] { "Here it is:\n```openscad\ncube([10, 10, 20]);\n```" }), none = (string)scadIn.Invoke(null, new object[] { "I can't draw that." });
                        string kept = System.IO.File.ReadAllText(System.IO.Path.Combine(writing, "3d-printing.md"));
                        if (fenced != "cube([10, 10, 20]);" || none != null || kept.IndexOf("kind: 3D printing", StringComparison.Ordinal) < 0 || kept.IndexOf("AREA Tiny arcade cabinet", StringComparison.Ordinal) < 0 || kept.IndexOf("- [x] (her craft room) painted", StringComparison.Ordinal) < 0 || stl != null && (kept.IndexOf("[print] print-001.stl | A small fox", StringComparison.Ordinal) < 0 || !System.IO.File.Exists(System.IO.Path.Combine(writing, "3d-printing.png"))))
                            throw new Exception("Neoni's prints weren't kept in her 3D printing book: script " + (fenced ?? "none") + ", " + kept.Length + " chars kept");
                        neoni.Open();
                        house = shown("house");
                        slid(house, 3);
                        press(house, "Her crafts");
                        Form printCorner = shown("Craft Corner with her 3D printing");
                        Control printRow = rowsOf(printCorner).Find(one => one.Text == "3D printing");
                        if (printRow == null) throw new Exception("Her 3D printing isn't in Craft Corner: " + string.Join(", ", rowsOf(printCorner).ConvertAll(one => one.Text).ToArray()));
                        typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(printRow, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 40, 10, 0) });
                        for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        if (!FindAll<Control>(printCorner).Exists(one => one.Visible && one.Text == "Open book")) throw new Exception("Her 3D printing's key isn't Open book.");
                        Snap(printCorner, System.IO.Path.Combine(output, "neoni-3d-printing.png"));
                        press(printCorner, "Open book");
                        Form printBook = shown("her 3D printing as a book");
                        Control printPages = FindAll<Control>(printBook).Find(one => one.GetType().Name == "Book");
                        Control scadKey = FindAll<Control>(printBook).Find(one => one.AccessibleName == "OpenSCAD");
                        if (printPages == null || scadKey == null || scadKey.Text != "Switch on" || !scadKey.Visible || scadKey.Left != printPages.Left + 15)
                            throw new Exception("Her 3D printing book's first entry has no Switch on key lined up with its text: " + (scadKey == null ? "none" : scadKey.Text + " at " + scadKey.Location));
                        // Its hover tip says what OpenSCAD is and what switching it on does, as its Toggles row's does.
                        ToolTip scadTips = pet.GetType().GetField("tips", hidden).GetValue(pet) as ToolTip;
                        string scadTip = scadTips == null ? null : scadTips.GetToolTip(scadKey);
                        if (scadTip == null || !scadTip.StartsWith("OpenSCAD is a free program that builds 3D models", StringComparison.Ordinal))
                            throw new Exception("Her 3D printing book's Switch on key has no tip saying what OpenSCAD is: " + (scadTip ?? "none"));
                        Snap(printBook, System.IO.Path.Combine(output, "neoni-3d-book.png"));
                        System.Reflection.BindingFlags bookFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        int spreadWas = (int)printPages.GetType().GetField("Spread", bookFlags).GetValue(printPages);
                        printPages.GetType().GetMethod("Turn", bookFlags).Invoke(printPages, new object[] { 1 });
                        bool turned = (int)printPages.GetType().GetField("Spread", bookFlags).GetValue(printPages) != spreadWas;
                        for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        // A book of one spread has no page to turn to (on a PC without OpenSCAD her prints are words only), and
                        // its key rightly stays.
                        if (turned && scadKey.Visible) throw new Exception("Her 3D printing book's Switch on key stayed past the first spread.");
                        if (!turned && !scadKey.Visible) throw new Exception("Her 3D printing book's Switch on key went with no page turned.");
                        Snap(printBook, System.IO.Path.Combine(output, "neoni-3d-book-2.png"));
                        printBook.Close();
                    }
                    // A day of hers: full of energy, overstimulated, at whatever hour, rent owed, over many thoughts she gets
                    // round to her work, her writing, her cookbooks and her journal, not only breaks.
                    {
                        INeonHost me = (INeonHost)townHost;
                        DesktopNeon.PetStats.Raise("energy", 100);
                        DesktopNeon.PetStats.Raise("stimulation", 100);
                        me.Store.Set("pocket", 0);
                        me.Store.Set("day", "potter in her garden|look for dinner ideas");
                        me.Store.Set("day of", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
                        me.Store.Set("done today", "");
                        pet.GetType().GetMethod("StartSession", hidden).Invoke(pet, null);
                        System.Reflection.FieldInfo askingField = pet.GetType().GetField("asking", hidden);
                        HashSet<string> picks = new HashSet<string>();
                        System.Reflection.MethodInfo think = pet.GetType().GetMethod("ThingsToDo", hidden);
                        // Each thought as one starts: free, rested, and no ask of hers still out.
                        for (int i = 0; i < 240; i++)
                        {
                            me.Store.Set("busy until", "");
                            me.Store.Set("busy since", "");
                            askingField.SetValue(pet, false);
                            DesktopNeon.PetStats.Raise("energy", 100);
                            think.Invoke(pet, null);
                            picks.Add(me.Store.Get("picked", ""));
                        }
                        // Then with her bills covered, so earning no longer comes first: her groceries, exercise and fun.
                        HashSet<string> covered = new HashSet<string>();
                        me.Store.Set("pocket", 100000);
                        for (int i = 0; i < 160; i++)
                        {
                            me.Store.Set("busy until", "");
                            me.Store.Set("busy since", "");
                            askingField.SetValue(pet, false);
                            DesktopNeon.PetStats.Raise("energy", 100);
                            think.Invoke(pet, null);
                            covered.Add(me.Store.Get("picked", ""));
                        }
                        me.Store.Set("pocket", 0);
                        pet.GetType().GetMethod("EndSession", hidden).Invoke(pet, new object[] { "the check" });
                        askingField.SetValue(pet, false);
                        string[] work = { "work", "article", "offer help", "look for work", "apply", "gig", "adoptables", "blog post", "stream", "patron post", "study", "print", "budget" };
                        bool worked = Array.Exists(work, one => picks.Contains(one)), wrote = picks.Contains("story"), cooked = picks.Contains("find recipe") || picks.Contains("dinner ideas") || picks.Contains("cook"), journaled = picks.Contains("journal");
                        if (!worked || !wrote || !cooked || !journaled)
                            throw new Exception("Neoni's day didn't get round to her things: work " + worked + ", writing " + wrote + ", cookbook " + cooked + ", journal " + journaled + " (" + string.Join(", ", new List<string>(picks).ToArray()) + ")");
                        // Her day's plan set for today, and her groceries, exercise or hobbies among what she did.
                        string[] dayPlan = me.Store.Get("day plan", "").Split('|');
                        bool planned = dayPlan.Length == 2 && dayPlan[0] == DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture) && dayPlan[1].Length > 0;
                        bool newer = Array.Exists(new[] { "groceries", "exercise", "music", "game" }, one => picks.Contains(one) || covered.Contains(one));
                        if (!planned || !newer)
                            throw new Exception("Neoni's day had no plan or none of her groceries, exercise and hobbies: plan " + me.Store.Get("day plan", "") + " (" + string.Join(", ", new List<string>(picks).ToArray()) + "; bills covered: " + string.Join(", ", new List<string>(covered).ToArray()) + ")");
                        // Each task she picked is a try in its own memory with its score once it's done, its summary written at most once today.
                        {
                            pet.GetType().GetMethod("TaskDone", hidden).Invoke(pet, null);
                            string[] todays = me.Store.Get("tasks today", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                            List<string> unkept = new List<string>();
                            foreach (string task in todays)
                            {
                                // Her articles, drawing, modelling and book keep their own scored memory; they aren't tried again by name.
                                if ((bool)pet.GetType().GetMethod("OwnMemory", hidden).Invoke(pet, new object[] { task })) continue;
                                string file = (string)pet.GetType().GetMethod("MemoryFile", hidden).Invoke(pet, new object[] { task });
                                string kept = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : "";
                                string activity = (string)pet.GetType().GetMethod("HerDoing", hidden).Invoke(null, new object[] { task });
                                if (kept.IndexOf("## Tries", StringComparison.Ordinal) < 0 || !System.Text.RegularExpressions.Regex.IsMatch(kept, @"\| [01]\.\d\d \| She " + System.Text.RegularExpressions.Regex.Escape(activity)) || me.Store.Get("summed " + task, "") != DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)) unkept.Add(task);
                            }
                            if (todays.Length < 3 || unkept.Count > 0) throw new Exception("Neoni's tasks today weren't each kept in her memory with a score: " + todays.Length + " tasks, not kept " + string.Join(", ", unkept.ToArray()));
                            // Its score: praise lifts it over a complaint, a tidy house over a messy one, and with nothing said
                            // it is its effect and her mood alone.
                            System.Reflection.MethodInfo score = pet.GetType().GetMethod("TaskScore", hidden);
                            Func<string, double, int, double> scored = delegate(string task, double praise, int heard) { return (double)score.Invoke(pet, new object[] { task, 50, praise, heard }); };
                            double messWas = me.Store.Number("mess", 0), dishesWas = me.Store.Number("dishes", 0), clothesWas = me.Store.Number("clothes", 0), rubbishWas = me.Store.Number("rubbish", 0);
                            try
                            {
                                foreach (string one in new[] { "mess", "dishes", "clothes", "rubbish" }) me.Store.Set(one, 0.0);
                                double praised = scored("tidy", 5, 1), complained = scored("tidy", -5, 1), tidy = scored("tidy", 0, 0);
                                me.Store.Set("mess", 20.0); me.Store.Set("dishes", 12.0); me.Store.Set("clothes", 14.0); me.Store.Set("rubbish", 20.0);
                                double messy = scored("tidy", 0, 0);
                                if (!(praised > complained) || !(tidy > messy) || tidy < 0 || tidy > 1 || messy < 0)
                                    throw new Exception("An everyday task's score didn't follow its effect and what was said: praised " + praised + ", complained " + complained + ", tidy " + tidy + ", messy " + messy);
                            }
                            finally { me.Store.Set("mess", messWas); me.Store.Set("dishes", dishesWas); me.Store.Set("clothes", clothesWas); me.Store.Set("rubbish", rubbishWas); }
                            // Their praise while she is at one counts toward it; none once it's done.
                            me.Store.Set("task now", "tidy|50|She tidy.");
                            me.Store.Set("task praise", 0.0);
                            me.Store.Set("task heard", 0.0);
                            pet.GetType().GetMethod("TaskHeard", hidden).Invoke(pet, new object[] { "praised", 3 });
                            pet.GetType().GetMethod("TaskHeard", hidden).Invoke(pet, new object[] { "petted", 2 });
                            if (me.Store.Number("task praise", 0) != 3 || me.Store.Number("task heard", 0) != 1) throw new Exception("Praise while she tidied wasn't counted toward it, or a pat was.");
                            pet.GetType().GetMethod("TaskDone", hidden).Invoke(pet, null);
                            pet.GetType().GetMethod("TaskHeard", hidden).Invoke(pet, new object[] { "praised", 3 });
                            if (me.Store.Get("task now", "").Length > 0 || me.Store.Number("task praise", 0) != 3) throw new Exception("Praise after her task was done still counted toward it.");
                        }
                        // Things that make her life easier: owned, a dishwasher takes its 85% off the dishes and nothing off
                        // tidying; microfiber is renewed at its price once its 500 uses are spent; half wear out by their
                        // usual life. Nothing is bought for her.
                        {
                            Type neoniOf = pet.GetType();
                            Array helpers = (Array)neoniOf.GetField("ShippedHelpers", hidden).GetValue(null);
                            Func<string, object> helper = delegate(string named) { foreach (object one in helpers) if ((string)one.GetType().GetField("Name").GetValue(one) == named) return one; return null; };
                            System.Reflection.MethodInfo easeOf = neoniOf.GetMethod("EaseOf", hidden), bought = neoniOf.GetMethod("BoughtHelper", hidden), used = neoniOf.GetMethod("UsedHelper", hidden);
                            object washer = helper("Dishwasher"), cloths = helper("Microfiber mop and cloths");
                            List<string> off = new List<string>();
                            if ((double)easeOf.Invoke(pet, new object[] { "dishes" }) != 0) off.Add("the dishes were eased with no dishwasher bought");
                            string[] keys = { "helper Dishwasher", "helper price Dishwasher", "helper since Dishwasher", "helper uses Dishwasher", "helper Microfiber mop and cloths", "helper price Microfiber mop and cloths", "helper since Microfiber mop and cloths", "helper uses Microfiber mop and cloths" };
                            Dictionary<string, string> kept = new Dictionary<string, string>();
                            foreach (string key in keys) kept[key] = me.Store.Get(key, "");
                            double pocketWas = me.Store.Number("pocket", 0);
                            try
                            {
                                bought.Invoke(pet, new object[] { washer, 400 });
                                if (Math.Abs((double)easeOf.Invoke(pet, new object[] { "dishes" }) - 0.85) > 0.001 || (double)easeOf.Invoke(pet, new object[] { "tidy" }) != 0)
                                    off.Add("an owned dishwasher didn't ease the dishes by 85%, or eased tidying");
                                bought.Invoke(pet, new object[] { cloths, 30 });
                                me.Store.Set("helper uses Microfiber mop and cloths", 499.0);
                                me.Store.Set("pocket", 1000.0);
                                used.Invoke(pet, new object[] { "tidy" });
                                bool pointsOn = (bool)neoniOf.GetProperty("PointsOn", hidden).GetValue(pet, null);
                                if (me.Store.Number("helper uses Microfiber mop and cloths", -1) != 0 || pointsOn && me.Store.Number("pocket", 0) >= 1000) off.Add("microfiber wasn't renewed at its price once its 500 uses were spent");
                                double odds = (double)neoniOf.GetMethod("HelperOdds", hidden).Invoke(null, new object[] { 468 });
                                double kept9 = Math.Exp(-odds * (468 + 468.0 * 468 / 52));
                                if (Math.Abs(kept9 - 0.5) > 0.01) off.Add("half of dishwashers didn't last their 9 years: " + kept9);
                            }
                            finally
                            {
                                foreach (KeyValuePair<string, string> one in kept) me.Store.Set(one.Key, one.Value);
                                me.Store.Set("pocket", pocketWas);
                            }
                            // Her catalogue among her upgrade options, never in upgrades.json; saved for and bought, it is hers and eases its job.
                            string[] robotKeys = { "helper Robot vacuum", "helper price Robot vacuum", "helper since Robot vacuum", "helper uses Robot vacuum", "price up Robot vacuum", "upgrade saving", "helper or want" };
                            Dictionary<string, string> robotKept = new Dictionary<string, string>();
                            foreach (string key in robotKeys) robotKept[key] = me.Store.Get(key, "");
                            double pocketThen = me.Store.Number("pocket", 0);
                            try
                            {
                                neoniOf.GetMethod("ReadUpgrades", hidden).Invoke(pet, null);
                                System.Collections.IList options = (System.Collections.IList)neoniOf.GetField("upgrades", hidden).GetValue(pet);
                                object robot = null;
                                foreach (object one in options) if ((string)one.GetType().GetField("Name").GetValue(one) == "Robot vacuum") robot = one;
                                if (robot == null || (string)robot.GetType().GetField("Spot").GetValue(robot) != "catalogue" || !(bool)neoniOf.GetMethod("UpgradeOpen", hidden).Invoke(pet, new object[] { robot }))
                                    off.Add("the robot vacuum isn't among her open options under the catalogue");
                                if (((string)neoniOf.GetMethod("TaskTopic", hidden).Invoke(pet, new object[] { "vacuum" })) != "Keeping things neat") off.Add("vacuuming isn't a chore of keeping things neat");
                                if ((bool)neoniOf.GetProperty("PointsOn", hidden).GetValue(pet, null))
                                {
                                    me.Store.Set("upgrade saving", "Robot vacuum");
                                    me.Store.Set("price up Robot vacuum", 300.0);
                                    me.Store.Set("pocket", 5000.0);
                                    // Her pick between the helper and her want settled as the helper, so the roll can't skip the buy.
                                    object wanted = neoniOf.GetMethod("SavingWant", hidden).Invoke(pet, null);
                                    if (wanted != null) me.Store.Set("helper or want", "Robot vacuum|" + (string)wanted.GetType().GetField("Name").GetValue(wanted) + "|helper");
                                    neoniOf.GetMethod("MaybeUpgrade", hidden).Invoke(pet, null);
                                    if (me.Store.Get("helper Robot vacuum", "") != "owned" || Math.Abs((double)easeOf.Invoke(pet, new object[] { "vacuum" }) - 0.6) > 0.001)
                                        off.Add("a robot vacuum saved for wasn't bought, or didn't ease vacuuming by 60%");
                                }
                                string file = (string)neoniOf.GetProperty("UpgradeFile", hidden).GetValue(pet, null);
                                if (System.IO.File.Exists(file) && System.IO.File.ReadAllText(file).Contains("Robot vacuum")) off.Add("a catalogue thing was written into upgrades.json");
                            }
                            finally
                            {
                                foreach (KeyValuePair<string, string> one in robotKept) me.Store.Set(one.Key, one.Value);
                                me.Store.Set("pocket", pocketThen);
                            }
                            // Her hens let out from 6 and shut in from dusk by her season, each once a day; an owned coop door
                            // eases that job by 85% and not cleaning the coop.
                            string[] doorKeys = { "hens out", "hens in", "helper Automatic coop door", "helper price Automatic coop door", "helper since Automatic coop door", "helper uses Automatic coop door" };
                            Dictionary<string, string> doorKept = new Dictionary<string, string>();
                            foreach (string key in doorKeys) doorKept[key] = me.Store.Get(key, "");
                            try
                            {
                                System.Reflection.MethodInfo due = neoniOf.GetMethod("CoopDoorDue", hidden);
                                DateTime day = new DateTime(2026, 6, 1);
                                string dayKey = day.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
                                Func<int, string, string> at = delegate(int hour, string season) { return (string)due.Invoke(pet, new object[] { day.AddHours(hour), season }); };
                                me.Store.Set("hens out", "");
                                me.Store.Set("hens in", "");
                                if (at(5, "summer") != null || at(7, "summer") != "hens out") off.Add("the hens weren't due out from 6");
                                me.Store.Set("hens out", dayKey);
                                if (at(8, "summer") != null || at(12, "summer") != null) off.Add("the hens were due out again once let out, or at midday");
                                if (at(19, "summer") != null || at(20, "summer") != "hens in" || at(17, "winter") != "hens in" || at(18, "spring") != null || at(19, "autumn") != "hens in")
                                    off.Add("the hens weren't due in at dusk by her season");
                                me.Store.Set("hens in", dayKey);
                                if (at(21, "summer") != null || at(23, "winter") != null) off.Add("the hens were due in again once shut in");
                                if (((string)neoniOf.GetMethod("TaskTopic", hidden).Invoke(pet, new object[] { "coop door" })) != "Hens") off.Add("the coop door isn't a hens job");
                                // Her chores offer it now exactly when it's due now. Hens() never comes back empty (two to start), so
                                // the gate on having hens is held by Hens() itself, the same as cleaning the coop.
                                me.Store.Set("hens out", "");
                                me.Store.Set("hens in", "");
                                List<string> offered = new List<string>();
                                Action<string, double, Action, string[]> collect = delegate(string name, double weight, Action act, string[] next) { offered.Add(name); };
                                neoniOf.GetMethod("Chores", hidden).Invoke(pet, new object[] { collect, new Dictionary<string, string>(), 80 });
                                string seasonNow = (string)neoniOf.GetMethod("Season", hidden).Invoke(null, null);
                                bool dueNow = due.Invoke(pet, new object[] { DateTime.Now, seasonNow }) != null;
                                if (offered.Contains("coop door") != dueNow) off.Add("her chores offered the coop door " + (dueNow ? "not " : "") + "while it was " + (dueNow ? "" : "not ") + "due");
                                if (((System.Collections.IList)neoniOf.GetMethod("Hens", hidden).Invoke(pet, null)).Count == 0) off.Add("she had no hens");
                                object door = helper("Automatic coop door");
                                if (door == null) off.Add("no automatic coop door in her catalogue");
                                else
                                {
                                    if ((double)easeOf.Invoke(pet, new object[] { "coop door" }) != 0) off.Add("the coop door was eased with none bought");
                                    bought.Invoke(pet, new object[] { door, 150 });
                                    if (Math.Abs((double)easeOf.Invoke(pet, new object[] { "coop door" }) - 0.85) > 0.001 || (double)easeOf.Invoke(pet, new object[] { "clean coop" }) != 0)
                                        off.Add("an owned coop door didn't ease letting the hens out and in by 85%, or eased cleaning the coop");
                                }
                            }
                            finally
                            {
                                foreach (KeyValuePair<string, string> one in doorKept) me.Store.Set(one.Key, one.Value);
                            }
                            if (off.Count > 0) throw new Exception("Things that make her life easier went wrong: " + string.Join("; ", off.ToArray()));
                        }
                        // Her upgrades, hers to choose: a thing of its own added, a bigger fridge, then a larger one swapped
                        // in with the old sold second-hand, all from upgrades.md.
                        System.Reflection.MethodInfo upgrade = pet.GetType().GetMethod("MaybeUpgrade", hidden);
                        me.Store.Set("pocket", 5000);
                        me.Store.Set("level fridge", 1);
                        me.Store.Set("has fridge", "");
                        me.Store.Set("upgrade things", "");
                        me.Store.Set("upgrade saving", "an easel");
                        upgrade.Invoke(pet, null);
                        me.Store.Set("upgrade saving", "a bigger fridge, about 400 litres");
                        upgrade.Invoke(pet, null);
                        double fridgeLevel = me.Store.Number("level fridge", 0);
                        me.Store.Set("upgrade saving", "a large fridge with a freezer drawer");
                        upgrade.Invoke(pet, null);
                        bool laid = System.IO.File.Exists(System.IO.Path.Combine(me.Folder, "upgrades.json")) && !System.IO.File.Exists(System.IO.Path.Combine(me.Folder, "upgrades.md"));
                        if (!laid || me.Store.Get("upgrade things", "") != "an easel" || fridgeLevel != 2 || me.Store.Number("level fridge", 0) != 3 || me.Store.Get("has fridge", "") != "a large fridge with a freezer drawer")
                            throw new Exception("Neoni's upgrades weren't hers to choose: upgrades.json " + laid + ", things " + me.Store.Get("upgrade things", "") + ", fridge " + fridgeLevel + " then " + me.Store.Number("level fridge", 0) + " (" + me.Store.Get("has fridge", "") + ")");
                        neoni.Open();
                        house = shown("house");
                        Mainframe.Drawers upgradesDrawer = slid(house, 6);
                        SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-upgrades.png"));
                        upgradesDrawer.Pick(6);
                        for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        me.Store.Set("level fridge", 1);
                        me.Store.Set("has fridge", "");
                        me.Store.Set("upgrade things", "");
                        me.Store.Set("pocket", 0);
                        me.Store.Set("upgrade saving", "");
                        // Her yard's plot as a workshop: nothing sown there, the workshop drawn on her plan in its place.
                        string bedWas = me.Store.Get("garden", "");
                        me.Store.Set("yard", "an outdoor woodworking workshop");
                        me.Store.Set("garden", "");
                        me.Store.Set("garden day", "");
                        pet.GetType().GetMethod("GardenDay", hidden).Invoke(pet, null);
                        bool unsown = me.Store.Get("garden", "") == "";
                        neoni.Open();
                        house = shown("house");
                        for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Snap(house, System.IO.Path.Combine(output, "neoni-yard.png"));
                        // Her little dance with glowsticks while her music is on: a cyan stick in her hand, facing out.
                        me.Store.Set("picked", "music");
                        me.Store.Set("busy until", DateTime.UtcNow.AddMinutes(20).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        System.Reflection.FieldInfo ticksField = pet.GetType().GetField("ticks", hidden), herAtField = pet.GetType().GetField("herAt", hidden);
                        object routeList = pet.GetType().GetField("route", hidden).GetValue(pet);
                        routeList.GetType().GetMethod("Clear").Invoke(routeList, null);
                        ticksField.SetValue(pet, 0);
                        // On her living room spot, where her music sends her.
                        Point danceAt = ((Dictionary<string, Point>)pet.GetType().GetField("Spots", hidden).GetValue(null))["living room"];
                        herAtField.SetValue(pet, danceAt);
                        // A clean install has no bundled character. Wear the fixture for this animation check.
                        try
                        {
                            if (pet.GetType().GetProperty("HerSheet", hidden).GetValue(pet, null) == null)
                            {
                                SkinFolder = sheetSkin; SkinAccessories = new string[0];
                                herPixel();
                            }
                            using (Bitmap danced = (Bitmap)pet.GetType().GetMethod("Plan", hidden).Invoke(pet, null))
                        {
                            // Her house window draws her over its plan at its zoom; laid on here as it does.
                            using (Graphics over = Graphics.FromImage(danced)) pet.GetType().GetMethod("HerOver", hidden).Invoke(pet, new object[] { over });
                            bool stick = false;
                            for (int y = Math.Max(0, danceAt.Y - 110); y < Math.Min(danced.Height, danceAt.Y + 10) && !stick; y++)
                                for (int x = Math.Max(0, danceAt.X - 60); x < Math.Min(danced.Width, danceAt.X + 60) && !stick; x++)
                                {
                                    Color one = danced.GetPixel(x, y);
                                    stick = one.R == 5 && one.G == 217 && one.B == 232;
                                }
                            if (!stick) throw new Exception("Neoni didn't dance with her glowsticks while her music was on, at " + danceAt + ".");
                            danced.Save(System.IO.Path.Combine(output, "neoni-dance.png"));
                        }
                        }
                        finally { SkinFolder = skinWas; SkinAccessories = layersWas; herPixel(); }
                        me.Store.Set("picked", "nothing");
                        me.Store.Set("busy until", "");
                        me.Store.Set("yard", "");
                        me.Store.Set("garden", bedWas);
                        if (!unsown) throw new Exception("Neoni sowed her plot while it was a workshop: " + me.Store.Get("garden", ""));
                    }
                    // Her journal, its own window in Ink & Ember: its dates down the left, an entry on the card, opened as a book.
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "journal.md"), "# My journal\n\nkind: journal\ntopic: my days at home\nstate: writing\nblurb: My days at home, in my own words.\n\n"
                        + "## Plan\n\n- 1/1 3 December 2026\n- 1/1 4 December 2026\n\n## Set in stone\n\n- Written by me, a day at a time\n\n## Written\n\n"
                        + "### 0\n\nPottered in the garden this morning and the basil finally came up. They were warm with me all day, and that made the pasta taste even better.\n\n"
                        + "### 1\n\nRent is due and I'm short, so I spent the afternoon looking for work. I think I'm getting the hang of looking after myself here, slowly.\n");
                    neoni.Open();
                    house = shown("house");
                    slid(house, 2);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-ink.png"));
                    press(house, "Her journal");
                    Form journalPage = shown("her journal");
                    List<Control> journalDays = rowsOf(journalPage);
                    if (journalDays.Count != 2 || journalDays[0].Text != "4 December 2026") throw new Exception("Neoni's journal doesn't list its days newest first: " + string.Join(", ", journalDays.ConvertAll(one => one.Text).ToArray()));
                    if (rowsOf(shelfPage).Exists(one => one.Text == "My journal")) throw new Exception("Neoni's journal is still on Her writing.");
                    // Her journal is a notebook, not a piece she has on the go.
                    object writingNow = pet.GetType().GetMethod("Writing", hidden).Invoke(pet, null);
                    if (writingNow != null && (string)writingNow.GetType().GetField("Kind").GetValue(writingNow) == "journal") throw new Exception("Neoni counts her journal as a piece on the go.");
                    Snap(journalPage, System.IO.Path.Combine(output, "neoni-journal.png"));
                    // A longer day runs past a page: its arrows at the foot turn it, on and back.
                    System.Text.StringBuilder longer = new System.Text.StringBuilder("# My journal\n\nkind: journal\ntopic: my days at home\nstate: writing\nblurb: My days at home, in my own words.\n\n## Plan\n\n");
                    for (int d = 1; d <= 8; d++) longer.Append("- 1/1 " + d + " December 2026\n");
                    longer.Append("\n## Set in stone\n\n- Written by me, a day at a time\n\n## Written\n\n");
                    for (int d = 0; d < 8; d++) longer.Append("### 3\n\nAnother day at home. I tidied up, cooked something simple, wrote a little and thought about how they treat me, which is kindly most days, and how I want my little house to feel by the end of the month.\n\n");
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "journal.md"), longer.ToString());
                    press(journalPage, "Open book");
                    Form journalBook = shown("her journal as a book");
                    Control journalPages = FindAll<Control>(journalBook).Find(one => one.GetType().Name == "Book");
                    System.Reflection.FieldInfo spreadField = journalPages.GetType().GetField("Spread", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    mouseClick.Invoke(journalPages, new object[] { new MouseEventArgs(MouseButtons.Left, 1, journalPages.Width - 30, journalPages.Height - 16, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    int onward = (int)spreadField.GetValue(journalPages);
                    Snap(journalBook, System.IO.Path.Combine(output, "neoni-journal-book.png"));
                    mouseClick.Invoke(journalPages, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 30, journalPages.Height - 16, 0) });
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (onward != 1 || (int)spreadField.GetValue(journalPages) != 0) throw new Exception("Neoni's journal arrows didn't turn its pages on and back: on to " + onward + ", back to " + spreadField.GetValue(journalPages) + ".");
                    press(journalBook, "Back");
                    shown("her journal again").Close();
                    // Her desires, its own window in Ink & Ember: her requests down the left, newest first, their notes on the card, a met
                    // one kept, dim and struck, marked MET.
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "desires.md"), "# Her desires\n\nkind: desires\ntopic: what she would like from them\nstate: writing\nblurb: What I would like from them, in my own words.\n\n"
                        + "## Plan\n\n- 2/2 Cook together one evening\n- 2/2 A long walk by the river\n- 1/1 A window box for herbs\n\n## Steps\n\n"
                        + "AREA Cook together one evening\nSTART my house | me and them\n- [x] (my house) I made pasta on my own again tonight\n- [x] (my house) They were warm with me all day, so maybe this weekend\nEND what I would like from them: Cook together one evening\n"
                        + "AREA A long walk by the river\nSTART my house | me and them\n- [x] (my house) Two days and not a word from them\n- [x] (my house) We had time together again, and that was all I wanted\nEND met on 20261210, wanted alone:them on 20261208\n"
                        + "AREA A window box for herbs\nSTART my house | me and them\n- [x] (my house) My basil keeps getting knocked over in the garden\nEND wanted need:comfort on 20261211\n\n"
                        + "## Set in stone\n\n- Written by me, added to over time\n\n## Written\n\n"
                        + "### 0\n\nI made pasta on my own again tonight. It would be lovely to make something with them, even if they only pick the recipe.\n\n"
                        + "### 0\n\nThey were warm with me all day, so maybe this weekend. I'd let them choose dessert.\n\n"
                        + "### 1\n\nTwo days and not a word from them. A long walk by the river would clear my head, with them beside me.\n\n"
                        + "### 1\n\nWe had time together again, and that was all I wanted.\n\n"
                        + "### 2\n\nMy basil keeps getting knocked over in the garden. A little box on the kitchen window would keep it close while I cook.\n");
                    // Her dreams, a book of its own beside her desires: her dreams down the left, newest first.
                    System.IO.File.WriteAllText(System.IO.Path.Combine(writing, "dreams.md"), "# Her dreams\n\nkind: dreams\ntopic: what she dreams of for her future\nstate: writing\nblurb: My dreams for my own future, in my own words.\n\n"
                        + "## Plan\n\n- 1/1 A cottage with a big garden\n- 1/1 Learn to bake my own bread\n\n## Steps\n\n"
                        + "AREA A cottage with a big garden\nSTART my house | me\n- [x] (my house) One day a cottage with a garden that runs down to a stream\nEND what I dream of: A cottage with a big garden\n"
                        + "AREA Learn to bake my own bread\nSTART my house | me\n- [x] (my house) Warm bread every Sunday morning\nEND what I dream of: Learn to bake my own bread\n\n"
                        + "## Set in stone\n\n- Written by me, added to over time\n\n## Written\n\n"
                        + "### 0\n\nOne day a cottage with a garden that runs down to a stream, beds of herbs and a bench to read on.\n\n"
                        + "### 1\n\nWarm bread every Sunday morning, crusty on the outside, made by my own hands.\n");
                    neoni.Open();
                    house = shown("house");
                    slid(house, 2);
                    SnapJoined(house, mainframe, System.IO.Path.Combine(output, "neoni-ink-tiles.png"));
                    press(house, "Her desires");
                    Form desiresPage = shown("her desires");
                    List<Control> asks = rowsOf(desiresPage);
                    Func<Control, string> rowState = delegate(Control row)
                    {
                        System.Reflection.BindingFlags inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        System.Reflection.FieldInfo struckField = row.GetType().GetField("Struck", inside), noteField = row.GetType().GetField("Note", inside);
                        return (struckField != null && (bool)struckField.GetValue(row) ? "struck " : "") + (noteField == null ? "" : noteField.GetValue(row) as string);
                    };
                    if (asks.Count != 3 || asks[0].Text != "A window box for herbs" || asks[1].Text != "A long walk by the river" || rowState(asks[1]) != "struck MET" || rowState(asks[0]) != "" || rowState(asks[2]) != "")
                        throw new Exception("Neoni's desires don't list her requests newest first, a met one struck with MET: " + string.Join(", ", asks.ConvertAll(one => one.Text + " " + rowState(one)).ToArray()));
                    press(desiresPage, "Cook together one evening");
                    Snap(desiresPage, System.IO.Path.Combine(output, "neoni-desires.png"));
                    desiresPage.Close();
                    neoni.Open();
                    house = shown("house");
                    slid(house, 2);
                    press(house, "Her dreams");
                    Form dreamsPage = shown("her dreams");
                    List<Control> dreamt = rowsOf(dreamsPage);
                    if (dreamt.Count != 2 || dreamt[0].Text != "Learn to bake my own bread" || rowState(dreamt[0]) != "")
                        throw new Exception("Neoni's dreams don't list her dreams newest first in their own window: " + string.Join(", ", dreamt.ConvertAll(one => one.Text).ToArray()));
                    Snap(dreamsPage, System.IO.Path.Combine(output, "neoni-dreams.png"));
                    dreamsPage.Close();
                    checks.Add("PASS Neoni: one tile beside Tamagotchi's opens her house; her brain map opens in her thoughts' place (neoni-brain-map.png); every task a topic with its DPI (a game is Gaming, tidying keeping things neat) and every pick leaned by its drive; its fridge opens in a window joined under it, her house keeping its size, and shuts; without her free brains she isn't fed; a writing session runs 15 minutes to 4 hours and ends; her plan zooms with the mouse wheel and moves with a drag; her keys open what they hold in a window joined under her house and her brain key her thoughts joined to its right, a lonely day on her mind there and what she weighed, its colours and the brain map's following her palette (pictured in neoni-drawer and neoni-thoughts.png); her odd jobs in her jobs site's shape, a job given, done, paid and kept with Copy, its text boxes with her slim bar (neoni-odd-jobs and -odd-jobs-done.png); her computer opens her jobs site (pictured in neoni-jobs.png) and her groceries as a website, kinds, stock and her cart, and saves first for " + topicCase + "; her garden picks into her fridge and sows again; and her wants, the one she saves for bought from her own pocket when she has enough; her week's bills paid and a book in her store counted a week more; her money worry high while she still owes, none with her bills covered; a want that replaces one she owns sends the old one second-hand and off her wants; her yearly review with no answer keeps her rent and waits; the coop starts with two hens and runs its day; her cookbooks, her own search, Filters key and list, find by name, by diet and by ingredient, each with its time, open a book and Back returns; her writing and Craft Corner in the shelf layout, each piece with its two circles, her drawing practice drawn and kept there with Her sheets, a piece opened as a book with Read aloud ; a day of hers gets round to her work, writing, cookbooks and journal, with a plan for it and groceries, exercise or a hobby among them; her upgrades hers to choose from her own upgrades.json, a thing of its own added and a fridge swapped for a bigger one; her yard's plot as a workshop, nothing sown there; an Atom news feed read as RSS is; her little dance with glowsticks while her music is on; her journal its own window, days down the left; her desires its own window, her requests down the left, a met one struck with MET; her dreams its own book and window beside it (pictured in neoni-ink, neoni-ink-tiles, -desires, -dreams, neoni-upgrades, neoni-writing, -writing-book, -craft, -journal and -journal-book.png, neoni-tiles, -window, -drawer, -computer, -store, -aisle, -wants, -wishlist, -shelf, -hens, -coop, -books, -books-filter and -book.png)");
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
                ModHost.NewsStandIn = newsWas;
                Keyless.CheckingModReplies = checkingWas;
                foreach (Mod one in mods.All.ToArray()) { try { mods.Remove(one); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); } }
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

        // How far down a list's rows reach, scrolled or not.
        private static int LowestRow(Control list, ScrollPanel box)
        {
            int lowest = 0;
            foreach (Control one in FindAll<Control>(list)) if (one.GetType().Name == "WhoRow") lowest = Math.Max(lowest, one.Bottom - box.AutoScrollPosition.Y);
            return lowest;
        }

        // A window and the windows joined to it in one picture, each drawn by itself where it stands.
        private static void SnapJoined(Form window, Mainframe mainframe, string path)
        {
            List<Form> forms = new List<Form> { window };
            foreach (string side in new[] { "below", "right" }) { Form joined = mainframe.JoinedShown(side); if (joined != null && joined.Visible) forms.Add(joined); }
            List<string> covered = new List<string>();
            foreach (Form one in forms) covered.AddRange(Covered(one));
            if (covered.Count > 0) throw new Exception(System.IO.Path.GetFileNameWithoutExtension(path) + " covers its own: " + string.Join("; ", covered.ToArray()));
            Rectangle all = window.Bounds;
            foreach (Form one in forms) all = Rectangle.Union(all, one.Bounds);
            using (Bitmap picture = new Bitmap(Math.Max(1, all.Width), Math.Max(1, all.Height)))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.Clear(Color.Black);
                    foreach (Form one in forms)
                        using (Bitmap part = new Bitmap(Math.Max(1, one.Width), Math.Max(1, one.Height)))
                        {
                            one.DrawToBitmap(part, new Rectangle(Point.Empty, part.Size));
                            g.DrawImage(part, one.Left - all.Left, one.Top - all.Top);
                        }
                }
                picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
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
