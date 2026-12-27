using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // The game's own recipe and technology files, read once: what each item is made of and what
        // each technology is researched by, so needs and research never rest on a guess.
        private Dictionary<string, Dictionary<string, int>> recipeData;
        private Dictionary<string, int> recipeMakes;
        private Dictionary<string, string> researchedBy;

        private static readonly string[] Smelted = { "iron plate", "copper plate", "stone brick", "steel plate" };
        private static readonly string[] Burning = { "burner mining drill", "stone furnace", "boiler" };

        private static string Spaced(string name) { return name.Replace('-', ' '); }

        private static IEnumerable<string> Entries(string text, string type)
        {
            var starts = Regex.Matches(text, "\\btype\\s*=\\s*\"" + type + "\"").Cast<Match>().Select(m => m.Index).ToList();
            for (int i = 0; i < starts.Count; i++)
                yield return text.Substring(starts[i], (i + 1 < starts.Count ? starts[i + 1] : text.Length) - starts[i]);
        }

        private static Dictionary<string, int> Items(string block)
        {
            var found = new Dictionary<string, int>();
            foreach (Match m in Regex.Matches(block, "\\{\\s*type\\s*=\\s*\"item\"\\s*,\\s*name\\s*=\\s*\"([a-z0-9-]+)\"\\s*,\\s*amount\\s*=\\s*(\\d+)"))
                found[Spaced(m.Groups[1].Value)] = int.Parse(m.Groups[2].Value);
            return found;
        }

        private void LoadData()
        {
            if (recipeData != null || game != "Factorio") return;
            recipeData = new Dictionary<string, Dictionary<string, int>>();
            recipeMakes = new Dictionary<string, int>();
            researchedBy = new Dictionary<string, string>();
            string prototypes = Path.Combine(root, @"data\base\prototypes");
            try
            {
                foreach (string entry in Entries(File.ReadAllText(Path.Combine(prototypes, "recipe.lua")), "recipe"))
                {
                    Match name = Regex.Match(entry, "\\bname\\s*=\\s*\"([a-z0-9-]+)\"");
                    int split = entry.IndexOf("results", StringComparison.Ordinal);
                    if (!name.Success || split < 0) continue;
                    var made = Items(entry.Substring(split));
                    string product = Spaced(name.Groups[1].Value);
                    if (recipeData.ContainsKey(product)) continue;
                    recipeData[product] = Items(entry.Substring(0, split));
                    recipeMakes[product] = made.ContainsKey(product) ? Math.Max(1, made[product]) : 1;
                }
                foreach (string entry in Entries(File.ReadAllText(Path.Combine(prototypes, "technology.lua")), "technology"))
                {
                    Match name = Regex.Match(entry, "\\bname\\s*=\\s*\"([a-z0-9-]+)\"");
                    if (!name.Success) continue;
                    Match trigger = Regex.Match(entry, "research_trigger\\s*=\\s*\\{[^}]*?type\\s*=\\s*\"([a-z-]+)\"(?:[^}]*?(?:item|entity)\\s*=\\s*\"([a-z0-9-]+)\")?(?:[^}]*?count\\s*=\\s*(\\d+))?");
                    Match unit = Regex.Match(entry, "\\bunit\\s*=\\s*\\{[\\s\\S]*?count\\s*=\\s*(\\d+)[\\s\\S]*?ingredients\\s*=\\s*\\{([\\s\\S]*?)\\}\\s*,?\\s*time");
                    string by = trigger.Success ? Spaced(trigger.Groups[1].Value) + (trigger.Groups[2].Success ? " " + Spaced(trigger.Groups[2].Value) : "") + (trigger.Groups[3].Success ? " x" + trigger.Groups[3].Value : "") :
                        unit.Success ? unit.Groups[1].Value + " of each: " + string.Join(", ", Regex.Matches(unit.Groups[2].Value, "\"([a-z0-9-]+)\"").Cast<Match>().Select(m => Spaced(m.Groups[1].Value))) + " in a lab" : null;
                    if (by != null) researchedBy[Spaced(name.Groups[1].Value)] = by;
                }
                Log("game-data", new { recipes = recipeData.Count, technologies = researchedBy.Count });
            }
            catch (Exception e) { Log("issue", "Game data not read: " + Short(e.Message, 120)); }
        }

        // What a goal's item breaks down to, stopping at plates and raw ore, with fuel for a burner.
        // An item name the game's own recipe data knows, as a product or a part; any name
        // passes for a game whose data is not read.
        private bool KnownItem(string name)
        {
            LoadData();
            if (recipeData == null || recipeData.Count == 0) return true;
            return Raw.Contains(name) || recipeData.ContainsKey(name) || recipeData.Values.Any(parts => parts.ContainsKey(name));
        }

        private Dictionary<string, int> DataNeeds(GameGoal g)
        {
            LoadData();
            Match c = Regex.Match(g.check ?? "", @"^(held|placed):(.+?)(?: x(\d+))?$");
            if (!c.Success || recipeData == null || recipeData.Count == 0) return null;
            string thing = c.Groups[2].Value;
            int count = c.Groups[3].Success ? int.Parse(c.Groups[3].Value) : 1;
            if (!recipeData.ContainsKey(thing) || Smelted.Contains(thing) || Raw.Contains(thing)) return null;
            var list = new Dictionary<string, int>();
            Expand(thing, count, list, 0);
            if (Burning.Contains(thing)) list["coal"] = (list.ContainsKey("coal") ? list["coal"] : 0) + 5;
            return list;
        }

        private void Expand(string item, int count, Dictionary<string, int> list, int depth)
        {
            Dictionary<string, int> parts;
            if (depth > 6 || Smelted.Contains(item) || Raw.Contains(item) || !recipeData.TryGetValue(item, out parts) || parts.Count == 0)
            {
                list[item] = (list.ContainsKey(item) ? list[item] : 0) + count;
                return;
            }
            int batches = (count + recipeMakes[item] - 1) / recipeMakes[item];
            foreach (var p in parts) Expand(p.Key, p.Value * batches, list, depth + 1);
        }

        // What the open research goal's technology is researched by, from the game's own file.
        private string ResearchNote()
        {
            LoadData();
            var g = Goal;
            Match c = Regex.Match(g == null ? "" : g.check ?? "", @"^researched:(.+)$");
            string by;
            if (!c.Success || researchedBy == null || !researchedBy.TryGetValue(c.Groups[1].Value, out by)) return "";
            return " " + c.Groups[1].Value + " is researched by: " + by + (by.Contains(" in a lab") ? "." : "; no lab or Start research needed, it unlocks by itself.");
        }
    }
}
