#if CHECKS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mods
    {
        // A running code mod's object, for the checks.
        internal ICapriMod RunningMod(string id)
        {
            ICapriMod mod;
            return running.TryGetValue(id ?? "", out mod) ? mod : null;
        }
    }

    internal sealed partial class Companion
    {
        // Dice that land where a check says: each roll takes the next number given, kept inside the die's sides.
        private sealed class SetDice : Random
        {
            private readonly Queue<int> next;
            internal SetDice(params int[] rolls) { next = new Queue<int>(rolls); }
            public override int Next(int least, int beyond) { int value = next.Count > 0 ? next.Dequeue() : least; return Math.Max(least, Math.Min(beyond - 1, value)); }
        }

        // DragonStory from the test build: the free rules' sums in code, its library found by a turn's words, her turns as
        // game master through a stand-in brain, a fight and a talk, then her area, its save, and its page.
        private void SmokeDragonStory(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "dragon-story");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "dragon-story" + Mods.CodeExtension);
            using (Stream carried = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.CheckMod.dragon-story.neon-code"))
            {
                if (carried == null) { checks.Add("LIMIT DragonStory: this build doesn't carry it"); return; }
                using (FileStream laid = File.Create(file)) carried.CopyTo(laid);
            }
            using (Stream page = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.CheckMod.dragon-story-web.zip"))
                if (page != null) using (FileStream laid = File.Create(Path.Combine(folder, Mods.WebZip))) page.CopyTo(laid);
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            Func<bool> freeWas = Keyless.On;
            Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
            Func<string, string, string> ownWas = Keyless.OwnBrain;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                if (!mainframe.ImportMod(file)) throw new Exception("DragonStory was refused: " + mainframe.ModStatusText);
                ICapriMod story = null;
                for (int i = 0; i < 400 && (story = mods.RunningMod("dragon-story")) == null; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                if (story == null) throw new Exception("DragonStory didn't start: " + mainframe.ModStatusText);
                Type type = story.GetType();
                BindingFlags every = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                Func<string, object[], object> call = (name, args) => type.GetMethod(name, every).Invoke(story, args);
                Type creatureType = type.GetNestedType("Creature", every), weaponType = type.GetNestedType("Weapon", every);
                Func<string, bool, int, int, object> creature = delegate(string name, bool character, int hp, int ac)
                {
                    object made = Activator.CreateInstance(creatureType, true);
                    creatureType.GetField("Name").SetValue(made, name);
                    creatureType.GetField("Character").SetValue(made, character);
                    creatureType.GetField("MaxHp").SetValue(made, hp);
                    creatureType.GetField("Hp").SetValue(made, hp);
                    creatureType.GetField("Ac").SetValue(made, ac);
                    return made;
                };
                Func<object, string, object> get = (one, field) => creatureType.GetField(field).GetValue(one);
                Action<object, string, object> set = (one, field, value) => creatureType.GetField(field).SetValue(one, value);
                List<string> wrong = new List<string>();

                // Dice.
                object[] roll = { "2d6+3", new SetDice(4, 5), false, null };
                int total = (int)call("Roll", roll);
                if (total != 12 || (string)roll[3] != "2d6 (4, 5) + 3 = 12") wrong.Add("2d6+3 rolled " + total + " as " + roll[3]);
                roll = new object[] { "2d20kh1", new SetDice(7, 15), false, null };
                if ((int)call("Roll", roll) != 15) wrong.Add("advantage didn't keep the higher die: " + roll[3]);
                roll = new object[] { "2d20kl1", new SetDice(7, 15), false, null };
                if ((int)call("Roll", roll) != 7) wrong.Add("disadvantage didn't keep the lower die: " + roll[3]);
                roll = new object[] { "1d8+2", new SetDice(3, 6), true, null };
                if ((int)call("Roll", roll) != 11 || ((string)roll[3]).IndexOf("2d8", StringComparison.Ordinal) < 0) wrong.Add("a critical hit didn't double the dice: " + roll[3]);
                roll = new object[] { "rm -rf", new SetDice(), false, null };
                if ((int)call("Roll", roll) != 0 || (string)roll[3] != "no roll") wrong.Add("words were rolled as dice: " + roll[3]);
                if ((int)call("Modifier", new object[] { 15 }) != 2 || (int)call("Modifier", new object[] { 8 }) != -1 || (int)call("Proficiency", new object[] { 5 }) != 3 || (int)call("Proficiency", new object[] { 17 }) != 6)
                    wrong.Add("ability modifiers or proficiency are off");

                // Checks and saves: Stealth is Dexterity plus proficiency when proficient.
                object aria = creature("Aria", true, 12, 16);
                set(aria, "Scores", new[] { 16, 14, 14, 10, 12, 8 });
                ((List<string>)get(aria, "Skills")).Add("Stealth");
                ((List<string>)get(aria, "Saves")).Add("Strength");
                object[] test = { aria, "Stealth", false, 15, 0, new SetDice(11), false };
                string said = (string)call("Test", test);
                if (!(bool)test[6] || said.IndexOf("= 15 against DC 15, passed", StringComparison.Ordinal) < 0) wrong.Add("a Stealth check went wrong: " + said);
                test = new object[] { aria, "Wisdom", true, 12, 0, new SetDice(10), false };
                said = (string)call("Test", test);
                if ((bool)test[6] || said.IndexOf("= 11 against DC 12, failed", StringComparison.Ordinal) < 0) wrong.Add("a save without proficiency went wrong: " + said);

                // Attacks: a natural 20 hits and doubles the dice; a natural 1 misses whatever the sum.
                object sword = Activator.CreateInstance(weaponType, true);
                weaponType.GetField("Name").SetValue(sword, "Longsword");
                weaponType.GetField("Damage").SetValue(sword, "1d8");
                weaponType.GetField("Type").SetValue(sword, "Slashing");
                object goblin = creature("Goblin", false, 7, 15);
                said = (string)call("Attack", new object[] { aria, sword, goblin, 0, new SetDice(20, 4, 5) });
                if (said.IndexOf("a critical hit", StringComparison.Ordinal) < 0 || said.IndexOf("2d8 (4, 5) + 3 = 12", StringComparison.Ordinal) < 0 || !(bool)get(goblin, "Dead")) wrong.Add("a critical hit went wrong: " + said);
                object ogre = creature("Ogre", false, 59, 5);
                said = (string)call("Attack", new object[] { aria, sword, ogre, 0, new SetDice(1) });
                if (said.IndexOf("a natural 1, a miss", StringComparison.Ordinal) < 0 || (int)get(ogre, "Hp") != 59) wrong.Add("a natural 1 hit: " + said);

                // Damage in the rules' order.
                object fire = creature("Ember", true, 20, 10);
                ((List<string>)get(fire, "Resist")).Add("Fire");
                call("Damage", new object[] { fire, 7, "Fire", false, new SetDice() });
                if ((int)get(fire, "Hp") != 17) wrong.Add("resistance didn't halve, rounding down: " + get(fire, "Hp"));
                object ice = creature("Frost", true, 20, 10);
                ((List<string>)get(ice, "Vulnerable")).Add("Fire");
                ((List<string>)get(ice, "Immune")).Add("Cold");
                call("Damage", new object[] { ice, 5, "Fire", false, new SetDice() });
                call("Damage", new object[] { ice, 9, "Cold", false, new SetDice() });
                if ((int)get(ice, "Hp") != 10) wrong.Add("vulnerability or immunity went wrong: " + get(ice, "Hp"));
                object shield = creature("Ward", true, 20, 10);
                set(shield, "TempHp", 5);
                call("Damage", new object[] { shield, 7, "", false, new SetDice() });
                if ((int)get(shield, "Hp") != 18 || (int)get(shield, "TempHp") != 0) wrong.Add("temporary hit points weren't lost first");
                object hero = creature("Bram", true, 12, 10);
                set(hero, "Hp", 6);
                call("Damage", new object[] { hero, 18, "", false, new SetDice() });
                if (!(bool)get(hero, "Dead")) wrong.Add("massive damage didn't kill: 18 on 6 of 12");
                object down = creature("Cass", true, 12, 10);
                set(down, "Hp", 6);
                call("Damage", new object[] { down, 7, "", false, new SetDice() });
                bool fell = (bool)get(down, "Unconscious") && !(bool)get(down, "Dead");
                call("Damage", new object[] { down, 2, "", true, new SetDice() });
                if (!fell || (int)get(down, "DeathFails") != 2) wrong.Add("falling to 0 or a critical hit at 0 went wrong: fell " + fell + ", failures " + get(down, "DeathFails"));
                said = (string)call("DeathSave", new object[] { down, new SetDice(14) });
                if ((int)get(down, "DeathOks") != 1) wrong.Add("a death save of 14 wasn't a success: " + said);
                call("Heal", new object[] { down, 3 });
                if ((int)get(down, "Hp") != 3 || (bool)get(down, "Unconscious") || (int)get(down, "DeathFails") != 0) wrong.Add("healing at 0 didn't wake her and clear her saves");
                set(down, "Hp", 0);
                set(down, "Unconscious", true);
                said = (string)call("DeathSave", new object[] { down, new SetDice(20) });
                if ((int)get(down, "Hp") != 1) wrong.Add("a natural 20 death save didn't bring back 1 hit point: " + said);

                // Rests: a short rest spends Hit Point Dice (die plus Constitution); a long rest brings all back.
                object tired = creature("Dain", true, 20, 10);
                set(tired, "Scores", new[] { 10, 10, 14, 10, 10, 10 });
                set(tired, "Level", 3);
                set(tired, "HitDie", "d10");
                set(tired, "HitDiceLeft", 3);
                set(tired, "Hp", 5);
                call("Rest", new object[] { tired, false, new SetDice(6, 6, 6) });
                if ((int)get(tired, "Hp") != 20 || (int)get(tired, "HitDiceLeft") != 1) wrong.Add("a short rest spent its dice wrong: " + get(tired, "Hp") + " hit points, " + get(tired, "HitDiceLeft") + " dice left");
                set(tired, "Hp", 4);
                call("Rest", new object[] { tired, true, new SetDice() });
                if ((int)get(tired, "Hp") != 20 || (int)get(tired, "HitDiceLeft") != 3) wrong.Add("a long rest didn't bring everything back");

                // Initiative: highest first, a tie to the higher Dexterity.
                object quick = creature("Quick", true, 10, 10), slow = creature("Slow", true, 10, 10);
                set(quick, "Scores", new[] { 10, 16, 10, 10, 10, 10 });
                set(slow, "Scores", new[] { 10, 10, 10, 10, 10, 10 });
                IList party = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(creatureType));
                party.Add(slow);
                party.Add(quick);
                List<string> order = (List<string>)call("Initiative", new object[] { party, new SetDice(13, 10), new List<string>() });
                if (string.Join(",", order.ToArray()) != "Quick,Slow") wrong.Add("initiative order went wrong: " + string.Join(",", order.ToArray()));
                if (wrong.Count > 0) throw new Exception("DragonStory's rules went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS DragonStory's rules: dice with advantage, disadvantage and critical doubling, modifiers and proficiency, checks and saves, attacks with natural 20s and 1s, damage through resistance, vulnerability, immunity and temporary hit points, falling, massive damage and death saves, healing, short and long rests, initiative");

                // The library: the free rules cut into sections, a turn's words finding the ones it needs.
                string srd = null;
                for (DirectoryInfo up = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); up != null && srd == null; up = up.Parent)
                {
                    string tried = Path.Combine(up.FullName, "_Modules", "DragonStory", "srd", "srd-plain.txt");
                    if (File.Exists(tried)) srd = File.ReadAllText(tried);
                }
                Type libraryType = type.GetNestedType("Library", every);
                if (srd == null) checks.Add("LIMIT DragonStory's library: the free rules' text isn't on this PC");
                else
                {
                    object library = libraryType.GetMethod("FromText", every).Invoke(null, new object[] { srd, "free rules" });
                    IList sections = (IList)libraryType.GetField("Sections", every).GetValue(library);
                    IList found = (IList)libraryType.GetMethod("Find", every).Invoke(library, new object[] { "my friend is dying, death saving throws", 3, 3000 });
                    string first = found.Count > 0 ? ((KeyValuePair<string, string>)found[0]).Key : "none";
                    if (sections.Count < 300 || first.IndexOf("Death Saving Throws", StringComparison.OrdinalIgnoreCase) < 0) throw new Exception("DragonStory's library went wrong: " + sections.Count + " sections, first found " + first);
                    type.GetField("rules", every).SetValue(story, library);
                    checks.Add("PASS DragonStory's library: the free rules cut into " + sections.Count + " sections, \"death saving throws\" finding " + first);
                }

                // Her turns: a fight (a foe joins, an attack rolled in code and told) and a talk (story only, no rolls).
                object game = type.GetField("game", every).GetValue(story);
                Type gameType = game.GetType();
                object hers = creature("Aria", true, 12, 16);
                set(hers, "Scores", new[] { 16, 14, 14, 10, 12, 8 });
                IList attacks = (IList)creatureType.GetField("Attacks").GetValue(hers);
                attacks.Add(sword);
                ((IList)gameType.GetField("Party").GetValue(game)).Clear();
                ((IList)gameType.GetField("Foes").GetValue(game)).Clear();
                ((IList)gameType.GetField("Party").GetValue(game)).Add(hers);
                type.GetField("dice", every).SetValue(story, new SetDice(18, 6));
                List<string> asked = new List<string>();
                Keyless.On = delegate { return true; };
                Keyless.OwnBrain = null;
                foreach (Keyless.Engine one in Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                Keyless.Send = delegate(Keyless.Engine one, string system, string words)
                {
                    lock (asked) asked.Add(system.StartsWith("You are Capri, the game master of", StringComparison.Ordinal) ? "turn" : "told");
                    if (system.StartsWith("You are Capri, the game master. Tell", StringComparison.Ordinal)) return "Aria's blade bites deep, and the goblin crumples.";
                    if (words.IndexOf("innkeeper", StringComparison.Ordinal) >= 0) return "The innkeeper grins. \"Rooms are two silver a night, love.\"\nSCENE: the Lantern Inn";
                    return "A goblin leaps from the brush, blade raised!\nFOE: Goblin | 7 | 15 | Scimitar | 4 | 1d6+2 | Slashing\nATTACK: Aria | Longsword | Goblin";
                };
                string fight = null, talk = null;
                bool fought = false, talked = false;
                type.GetMethod("Turn", every).Invoke(story, new object[] { "I swing at whatever moves in the bushes", (Action<string>)delegate(string end) { fight = end; fought = true; } });
                for (int i = 0; i < 400 && !fought; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                type.GetMethod("Turn", every).Invoke(story, new object[] { "I greet the innkeeper", (Action<string>)delegate(string end) { talk = end; talked = true; } });
                for (int i = 0; i < 400 && !talked; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object foe = ((IList)gameType.GetField("Foes").GetValue(game)).Count > 0 ? ((IList)gameType.GetField("Foes").GetValue(game))[0] : null;
                string scene = (string)gameType.GetField("Scene").GetValue(game);
                if (fight == null || foe == null || fight.IndexOf("Aria attacks Goblin with Longsword: 1d20 (18) + 5 = 23 against AC 15, a hit", StringComparison.Ordinal) < 0
                    || fight.IndexOf("Goblin takes 9 damage and dies", StringComparison.Ordinal) < 0 || fight.IndexOf("crumples", StringComparison.Ordinal) < 0 || fight.IndexOf("ATTACK:", StringComparison.Ordinal) >= 0)
                    throw new Exception("Her fight turn went wrong: " + (fight ?? "nothing told"));
                if (talk == null || talk.IndexOf("two silver", StringComparison.Ordinal) < 0 || talk.IndexOf("SCENE", StringComparison.Ordinal) >= 0 || scene != "the Lantern Inn" || string.Join(",", asked.ToArray()) != "turn,told,turn")
                    throw new Exception("Her talk turn went wrong: " + (talk ?? "nothing told") + ", scene " + scene + ", asked " + string.Join(",", asked.ToArray()));
                checks.Add("PASS DragonStory's turns: a fight where a goblin joins, her attack is rolled in code (18 + 5 against AC 15, 9 damage) and told as the story, and a talk that is story only and moves the scene");
                DragonStoryArea(checks, story, game, folder);
                DragonStoryPage(checks, output);
            }
            finally
            {
                mainframe.ModAsk = askWas;
                Keyless.On = freeWas;
                Keyless.Send = sendWas;
                Keyless.OwnBrain = ownWas;
                mainframe.CloseModWeb("dragon-story");
                Mod laid = mods.All.Find(one => one.File.Id == "dragon-story");
                if (laid != null) mods.Remove(laid);
            }
        }

        // Her area laid by seed and reached throughout; her AREA, ROOM, TRAP and CHOICE; a save loaded the same; the
        // page's state with its credit; the page adding one to the party and writing their sheet.
        private void DragonStoryArea(List<string> checks, ICapriMod story, object game, string folder)
        {
            Type type = story.GetType(), gameType = game.GetType();
            BindingFlags every = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type areaType = type.GetNestedType("Area", every), trapType = type.GetNestedType("Trap", every), creatureType = type.GetNestedType("Creature", every);
            Func<int, int, int, int, object> lay = (seed, count, bosses, trapped) => type.GetMethod("Make", every).Invoke(null, new object[] { seed, count, bosses, trapped });
            Func<object, string> written = delegate(object laidOut)
            {
                List<string> lines = new List<string>();
                gameType.GetMethod("WriteArea", every).Invoke(null, new object[] { laidOut, lines });
                return string.Join("\n", lines.ToArray());
            };
            Func<object, string, object> field = (one, name) => one.GetType().GetField(name, every).GetValue(one);
            List<string> wrong = new List<string>();

            object first = lay(48213, 6, 1, 3), again = lay(48213, 6, 1, 3), other = lay(48214, 6, 1, 3);
            IList rooms = (IList)field(first, "Rooms"), traps = (IList)field(first, "Traps"), props = (IList)field(first, "Props");
            int width = (int)field(first, "Width"), height = (int)field(first, "Height");
            char[] cells = (char[])field(first, "Cells");
            bool[] reached = new bool[cells.Length];
            Queue<int> next = new Queue<int>();
            int[] start = (int[])rooms[0];
            int from = (start[1] + start[3] / 2) * width + start[0] + start[2] / 2;
            reached[from] = true;
            next.Enqueue(from);
            while (next.Count > 0)
            {
                int at = next.Dequeue(), x = at % width, y = at / width;
                foreach (int[] step in new[] { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } })
                {
                    int nx = x + step[0], ny = y + step[1], near = ny * width + nx;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height || reached[near] || cells[near] == '.') continue;
                    reached[near] = true;
                    next.Enqueue(near);
                }
            }
            int unreached = 0, boss = 0, firstRoomTraps = 0;
            foreach (int[] room in rooms) if (!reached[(room[1] + room[3] / 2) * width + room[0] + room[2] / 2]) unreached++;
            foreach (char cell in cells) if (cell == 'w') boss++;
            foreach (object trap in traps) if ((int)trapType.GetField("Room").GetValue(trap) == 0) firstRoomTraps++;
            if (written(first) != written(again) || written(first) == written(other)) wrong.Add("one seed didn't lay one area, or two seeds laid the same");
            if (rooms.Count != 6 || traps.Count != 3 || (int)field(first, "Bosses") != 1 || boss == 0 || firstRoomTraps > 0) wrong.Add("asked 6 rooms, 1 boss room, 3 traps, laid " + rooms.Count + ", " + field(first, "Bosses") + " (" + boss + " boss cells), " + traps.Count + " (" + firstRoomTraps + " in the first room)");
            if (props.Count < 5 || written(first).IndexOf("\nprop\t", StringComparison.Ordinal) < 0) wrong.Add("the shared MapMaker props weren't laid and saved: " + props.Count);
            if (unreached > 0) wrong.Add(unreached + " rooms not reached from the first");

            // Her shapes: an area, a room, a trap, a choice.
            Func<string, string> request = line => (string)type.GetMethod("Request", every).Invoke(story, new object[] { line });
            type.GetField("dice", every).SetValue(story, new Random(5));
            string laid = request("AREA: 4 | 1 | 2");
            object area = gameType.GetField("Area").GetValue(game);
            request("ROOM: 4");
            string sprung = request("TRAP: sprung"), choice = request("CHOICE: Search the shelves");
            List<string> choices = (List<string>)gameType.GetField("Choices").GetValue(game);
            if (area == null || laid.IndexOf("4 rooms, 1 boss room, 2 traps", StringComparison.Ordinal) < 0) wrong.Add("AREA: " + laid);
            else
            {
                List<int> seen = (List<int>)field(area, "Seen");
                IDictionary tokens = (IDictionary)field(area, "Tokens");
                if ((int)field(area, "Room") != 3 || !seen.Contains(3) || !tokens.Contains("Aria")) wrong.Add("ROOM: 4 left the party in room " + field(area, "Room") + ", seen " + string.Join(",", seen.ConvertAll(one => one.ToString()).ToArray()));
                if (sprung.IndexOf("springs.", StringComparison.Ordinal) < 0) wrong.Add("TRAP: " + sprung);
            }
            if (choice != "" || choices.Count == 0 || choices[choices.Count - 1] != "Search the shelves") wrong.Add("CHOICE: " + choice + ", choices " + string.Join("; ", choices.ToArray()));

            // Saved and loaded: the same lines both ways.
            object aria = ((IList)gameType.GetField("Party").GetValue(game))[0];
            Dictionary<string, string> sheet = (Dictionary<string, string>)creatureType.GetField("Sheet").GetValue(aria);
            sheet["class"] = "Fighter";
            sheet["spells1"] = "Bless*; Cure Wounds";
            gameType.GetField("Story").SetValue(game, "The lid gives way.");
            string once = Path.Combine(folder, "campaign-once.txt"), twice = Path.Combine(folder, "campaign-twice.txt");
            gameType.GetMethod("Save", every).Invoke(game, new object[] { once });
            object back = gameType.GetMethod("Load", every).Invoke(null, new object[] { once });
            if (back == null) wrong.Add("the saved game didn't load");
            else
            {
                gameType.GetMethod("Save", every).Invoke(back, new object[] { twice });
                string a = File.ReadAllText(once), b = File.ReadAllText(twice);
                if (a != b || a.IndexOf("\narea\t", StringComparison.Ordinal) < 0 || a.IndexOf("sheet\tAria\tclass=Fighter\tspells1=Bless*; Cure Wounds", StringComparison.Ordinal) < 0 || a.IndexOf("story\tThe lid gives way.", StringComparison.Ordinal) < 0)
                    wrong.Add("the game saved and loaded differently, or without its area, sheet or story");
            }

            // The page's state, and what the page writes.
            string state = (string)type.GetMethod("PageState", every).Invoke(story, null);
            if (state.IndexOf("\"credit\":\"This work includes material from the System Reference Document 5.2.1", StringComparison.Ordinal) < 0 || state.IndexOf("\"area\":{\"seed\":", StringComparison.Ordinal) < 0
                || state.IndexOf("\"props\":[{\"name\":", StringComparison.Ordinal) < 0 || state.IndexOf("\"choices\":[\"Search the shelves\"]", StringComparison.Ordinal) < 0 || state.IndexOf("\"words\":{\"class\":\"Fighter\"", StringComparison.Ordinal) < 0)
                wrong.Add("the page's state lacks its credit, area props, choices or sheet: " + (state.Length > 300 ? state.Substring(0, 300) : state));
            Action<string> fromPage = json => type.GetMethod("FromPage", every).Invoke(story, new object[] { json });
            fromPage("{\"add\":\"Bram\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"str\",\"value\":\"17\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"skill:stealth\",\"value\":\"1\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"save:CON\",\"value\":\"1\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"attacks\",\"value\":\"Warhammer | 1d8 | Bludgeoning | STR; Sling | 1d4 | Piercing | DEX\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"level\",\"value\":\"25\"}");
            fromPage("{\"sheet\":\"Bram\",\"field\":\"bogus\",\"value\":\"x\"}");
            fromPage("{\"sheet\":\"Goblin\",\"field\":\"class\",\"value\":\"x\"}");
            fromPage("{\"roll\":\"rm -rf\"}");
            fromPage("{\"roll\":\"2d6+1\"}");
            object bram = gameType.GetMethod("Find", every).Invoke(game, new object[] { "Bram" }), goblin = gameType.GetMethod("Find", every).Invoke(game, new object[] { "Goblin" });
            List<string> rolls = (List<string>)gameType.GetField("Rolls").GetValue(game);
            if (bram == null) wrong.Add("the page didn't add Bram to the party");
            else
            {
                IList attacks = (IList)field(bram, "Attacks");
                Dictionary<string, string> written2 = (Dictionary<string, string>)field(bram, "Sheet");
                if (((int[])field(bram, "Scores"))[0] != 17 || !((List<string>)field(bram, "Skills")).Contains("Stealth") || !((List<string>)field(bram, "Saves")).Contains("Constitution")
                    || attacks.Count != 2 || (string)field(attacks[1], "Ability") != "Dexterity" || (string)field(attacks[0], "Damage") != "1d8" || (int)field(bram, "Level") != 1 || written2.ContainsKey("bogus"))
                    wrong.Add("the page's writes to Bram's sheet went wrong");
                if (!((IDictionary)field(area, "Tokens")).Contains("Bram")) wrong.Add("Bram wasn't put in the room");
            }
            if (goblin != null && ((Dictionary<string, string>)field(goblin, "Sheet")).Count > 0) wrong.Add("the page wrote a foe's sheet");
            if (rolls.Count == 0 || !rolls[rolls.Count - 1].StartsWith("Rolled 2d6 (", StringComparison.Ordinal) || rolls.Exists(one => one.IndexOf("rm", StringComparison.Ordinal) >= 0)) wrong.Add("the page's rolls: " + string.Join("; ", rolls.ToArray()));
            if (wrong.Count > 0) throw new Exception("DragonStory's area went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS DragonStory's area: one seed lays one area of 6 rooms, 1 boss room and 3 traps with shared MapMaker props, every room reached from the first and none trapped; her AREA, ROOM, TRAP and CHOICE lay an area, move the party in, spring a trap and offer a choice; the game saves and loads the same with its area, props, sheet and story; the page's state carries the free rules' credit; the page adds Bram and writes his scores, skills, saves and attacks, and refuses a level past 20, an unknown field and a foe's sheet");
        }

        // Its page: the tile opens it, it shows the area, the party with a place to add one, her choice, the credit and
        // a sheet, and nothing it loads is refused (dragon-story.png).
        private void DragonStoryPage(List<string> checks, string output)
        {
            if (!PlannerWeb.Ready()) { checks.Add("LIMIT DragonStory's page: no WebView2 here, so only the mod was checked"); return; }
            Func<Func<bool>, int, bool> until = delegate(Func<bool> done, int ms)
            {
                Stopwatch waited = Stopwatch.StartNew();
                while (!done() && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            Func<string, string> page = delegate(string script)
            {
                System.Threading.Tasks.Task<string> asked = mainframe.ModWebRun("dragon-story", script);
                if (asked == null) return null;
                Stopwatch waited = Stopwatch.StartNew();
                while (!asked.IsCompleted && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(5); }
                return asked.IsCompleted && asked.Exception == null ? asked.Result : null;
            };
            lock (ModWeb.Refused) ModWeb.Refused.Clear();
            if (!until(() => mainframe.AddsTiles("dragon-story"), 10000) || !mainframe.OpenModTile("dragon-story")) throw new Exception("DragonStory has no tile to open its page");
            if (!until(() => mainframe.ModWebShown("dragon-story"), 20000)) { checks.Add("LIMIT DragonStory's page: WebView2 didn't show it in 20 s"); return; }
            const string shown = "(function(){var c=document.getElementById('map');return [c.width>0?1:0,document.querySelectorAll('#picks .pk').length,document.querySelectorAll('#choices .ch').length,"
                + "document.getElementById('credit').textContent.indexOf('SRD 5.2.1')>=0?1:0,document.querySelectorAll('#sheet .ab div').length].join('|');})()";
            string seen = null;
            until(() => { seen = page(shown); return seen == "\"1|3|1|1|6\""; }, 10000);
            List<string> wrong = new List<string>();
            if (seen != "\"1|3|1|1|6\"") wrong.Add("the page didn't show the area, the party of two and a place to add one, her choice, the credit and a sheet: " + seen);
            if (mainframe.ModWebTitle("dragon-story") != "DesktopNeon DragonStory") wrong.Add("its window is titled " + mainframe.ModWebTitle("dragon-story"));
            Thread.Sleep(500);
            mainframe.PictureModWeb("dragon-story", Path.Combine(output, "dragon-story.png"));
            lock (ModWeb.Refused) if (ModWeb.Refused.Exists(one => one.StartsWith("dragon-story:", StringComparison.Ordinal))) wrong.Add("its page had something refused: " + string.Join("; ", ModWeb.Refused.ToArray()));
            if (wrong.Count > 0) throw new Exception("DragonStory's page went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS DragonStory's page: its tile opens DesktopNeon DragonStory showing her area drawn from the map maker's grounds and pieces, the party of two with a place to add one, her choice, the free rules' credit and a sheet, and nothing it loads is refused (dragon-story.png)");
        }
    }
}
#endif
