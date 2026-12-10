using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Her first set-up greetings: plain ones until a model is picked on the card, then the worn model's own from its
    // personality.md, or Capri's when she is worn and her file has none. Stock lines, never grown.
    internal static class FirstGreetings
    {
        internal const string Heading = "When she is first set up";
        internal const int Ready = 0, ReadyAgain = 1, Hello = 2, Back = 3;
        // Longest first, so "ready again:" isn't read as "ready:".
        internal static readonly string[] Keys = { "ready", "ready again", "hello", "back" };
        private static readonly int[] KeyOrder = { ReadyAgain, Ready, Hello, Back };

        internal static readonly string[][] Plain =
        {
            new[] { "Hi there. Ready to set me up?", "Hello! Want to set me up now?", "Hi. Shall we get me set up?" },
            new[] { "Hi again. Ready to finish setting me up?", "Hello again. Want to finish setting me up?", "Back for the rest? Let's finish setting me up." },
            new[] { "Hi there. I need a brain before I can talk back. Pick one.", "Hello! Pick a brain and I can talk back.", "Hi. First I need a brain to talk with. Pick one." },
            new[] { "Welcome back. Let's finish setting me up.", "Hello again. Let's pick up where we left off.", "Good to see you again. Let's finish setting me up." },
        };

        internal static readonly string[][] Capri =
        {
            new[] { "Hey, choom. I'm Capri. Ready to set me up?" },
            new[] { "Hey, choom. Ready to finish setting me up?" },
            new[] { "Hey, choom. I'm Capri. I need a brain before I can talk back. Pick one." },
            new[] { "Welcome back, choom. Let's finish setting me up." },
        };

        // Every line of hers here, for translating.
        internal static string[] All
        {
            get
            {
                List<string> all = new List<string>();
                foreach (string[][] set in new[] { Plain, Capri }) foreach (string[] lines in set) all.AddRange(lines);
                return all.ToArray();
            }
        }

        // Capri's own section, laid at the end of her shipped personality.md.
        internal static string Section
        {
            get
            {
                string made = "## " + Heading + "\n\n<!-- Said while she is set up, after her model is picked. Never reaches her brain. -->\n";
                for (int at = 0; at < Keys.Length; at++) foreach (string line in Capri[at]) made += "\n" + Keys[at] + ": " + line;
                return made;
            }
        }

        internal static bool IsHeading(string line)
        {
            string one = (line ?? "").Trim();
            return one.StartsWith("## ", StringComparison.Ordinal) && string.Equals(one.Substring(3).Trim(), Heading, StringComparison.OrdinalIgnoreCase);
        }

        // The section's lines for one greeting, from a personality.md's text; none when it has no section or no such line.
        internal static string[] Written(string file, int greeting)
        {
            List<string> found = new List<string>();
            string text = Regex.Replace((file ?? "").TrimStart((char)0xFEFF).Replace("\r\n", "\n").Replace('\r', '\n'), "<!--.*?(-->|$)", "", RegexOptions.Singleline);
            bool inside = false;
            foreach (string row in text.Split('\n'))
            {
                string line = row.Trim();
                if (line.StartsWith("## ", StringComparison.Ordinal)) { inside = IsHeading(line); continue; }
                if (!inside || line.Length == 0) continue;
                foreach (int key in KeyOrder)
                {
                    if (!line.StartsWith(Keys[key] + ":", StringComparison.OrdinalIgnoreCase)) continue;
                    string said = line.Substring(Keys[key].Length + 1).Trim();
                    if (key == greeting && said.Length > 0) found.Add(said);
                    break;
                }
            }
            return found.ToArray();
        }

        // The lines one greeting is picked from: plain before the pick; after it the worn model's section, else Capri's
        // when she is worn, else plain.
        internal static string[] Options(int greeting, bool picked, bool capriWorn, string personality)
        {
            if (!picked) return Plain[greeting];
            string[] written = Written(personality, greeting);
            if (written.Length > 0) return written;
            return capriWorn ? Capri[greeting] : Plain[greeting];
        }

        internal static Func<int, int> Dice = delegate(int count) { lock (dice) return dice.Next(count); };
        private static readonly Random dice = new Random();

        internal static string Pick(string[] options) { return options[Math.Max(0, Math.Min(options.Length - 1, Dice(options.Length)))]; }
    }

    internal sealed partial class Companion
    {
        // The worn personality.md as it is now, with what packs hold over it.
        private static string WornPersonalityText()
        {
            string path = Brain.PersonalityPath, own = "";
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) own = File.ReadAllText(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return FileSlots.Over(Brain.PersonalityName, own);
        }

        internal string[] GreetingOptions(int greeting)
        {
            return FirstGreetings.Options(greeting, preferences != null && preferences.FirstModelPicked, ModelWorn == Mods.OwnModel, WornPersonalityText());
        }

        internal string Greeting(int greeting) { return FirstGreetings.Pick(GreetingOptions(greeting)); }

        // A model picked on the card, or MAKE ME YOURS left with hers: from here her set-up greetings are its own.
        internal void FirstModelPicked()
        {
            if (preferences == null || preferences.FirstModelPicked) return;
            preferences.FirstModelPicked = true;
            SavePreferences();
        }
    }
}
