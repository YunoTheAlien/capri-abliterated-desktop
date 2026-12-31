using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    // Only reads text supplied for private review. The caller owns the selected
    // game and save. The two old JSON formats never recorded either of them.
    internal static class SkillsPilotReader
    {
        private static readonly Regex stamp = new Regex(
            @"\ATaken ([0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}), run (?:mcp-)?([0-9]{8}-[0-9]{9}), turn [0-9]{1,10}\.\z");
        private static readonly Regex stock = new Regex(
            @"\A1\. (.{1,80}) ((?:at least ([1-9][0-9]{0,6}) \(slot presence\)|estimated ([1-9][0-9]{0,6}) \((model only|slot digits agree|name confirmed, count uncertain)\)))\z");

        internal static string ConvertBook(string game, string fileName, string text, out string provenance)
        {
            string details;
            return ConvertBook(game, fileName, text, out provenance, out details);
        }

        internal static string ConvertBook(string game, string fileName, string text, out string provenance, out string details)
        {
            provenance = null;
            details = "";
            if (string.IsNullOrWhiteSpace(game) || game != game.Trim() || Regex.IsMatch(game, @"[\p{C}\p{Zl}\p{Zp}]"))
                throw new FormatException("Select a game first.");
            if (string.IsNullOrWhiteSpace(text) || text.Length > 65536 || Encoding.UTF8.GetByteCount(text) > 65536)
                throw new FormatException("Choose a nonempty report up to 64 KiB.");
            if (text[0] == '\uFEFF') text = text.Substring(1);
            string source;
            var lists = new List<object>();
            if (string.Equals(fileName, "inventory.md", StringComparison.OrdinalIgnoreCase))
                source = Inventory(text, game, lists, out details);
            else
            {
                bool recipes = string.Equals(fileName, "recipes.json", StringComparison.OrdinalIgnoreCase);
                if (!recipes && !string.Equals(fileName, "goals.json", StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("Choose inventory.md, recipes.json or goals.json.");
                object root;
                if (!PluginJson.TryParse(text, out root)) throw new FormatException("Check the report's JSON.");
                int fields = 0;
                var items = recipes ? Recipes(PluginJson.Map(root), ref fields) : Goals(PluginJson.List(root), ref fields);
                CheckTokens(text, fields);
                lists.Add(new { name = recipes ? "Recipes" : "Goals", items = items });
                source = recipes ? "Recipe notes from crafting tooltips" : "Goal IDs only, no progress recorded";
            }
            string json = new JavaScriptSerializer().Serialize(new { lists = lists });
            string error = SkillsLists.Validate(json);
            if (error != null) throw new FormatException(error);
            provenance = source;
            return json;
        }

        private static string Inventory(string text, string game, List<object> lists, out string details)
        {
            string[] lines = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (lines.Length < 5 || lines[1] != "" || lines[3] != "" ||
                !string.Equals(lines[0], "# " + game + " inventory", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Check the inventory title, selected game and item rows.");
            Match capture = stamp.Match(lines[2]);
            DateTime when;
            if (!capture.Success ||
                !DateTime.TryParseExact(capture.Groups[1].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out when) ||
                !DateTime.TryParseExact(capture.Groups[2].Value, "yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                throw new FormatException("Expected the original inventory time, run and turn.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rows = new SortedDictionary<string, Match>(StringComparer.Ordinal);
            for (int i = 4; i < lines.Length; i++)
            {
                Match row = stock.Match(lines[i]);
                if (!row.Success) throw new FormatException("Check the name, quantity and evidence on inventory line " + (i + 1) + ".");
                string item = Name(row.Groups[1].Value);
                if (!seen.Add(item)) throw new FormatException("An inventory name appears twice.");
                rows.Add(item, row);
            }

            // Group by evidence so even a full report fits four lists.
            // Keep the original quantity phrases in the private review text.
            var sections = new SortedDictionary<string, List<object>>(StringComparer.Ordinal);
            var notes = new List<string>();
            foreach (var pair in rows)
            {
                var row = pair.Value;
                string evidence = row.Groups[5].Value;
                string section = evidence.Length == 0 ? "Inventory minimum (slot presence)" : "Inventory estimated (" + evidence + ")";
                List<object> items;
                if (!sections.TryGetValue(section, out items)) sections.Add(section, items = new List<object>());
                if (evidence == "slot digits agree")
                    items.Add(new { name = pair.Key, count = int.Parse(row.Groups[4].Value, CultureInfo.InvariantCulture) });
                else items.Add(new { name = pair.Key });
                notes.Add(pair.Key + " " + row.Groups[2].Value);
            }
            foreach (var section in sections) lists.Add(new { name = section.Key, items = section.Value });
            details = string.Join("\r\n", notes);
            return lines[2];
        }

        private static string Name(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text != text.Trim() || text.Length > 80 ||
                !Regex.IsMatch(text, @"\A[\p{L}\p{N}][\p{L}\p{M}\p{N} .,'\u2019()#&+_!%-]*\z"))
                throw new FormatException("Check for a missing, long or invalid item name.");
            return text;
        }

        private static List<object> Recipes(Dictionary<string, object> recipes, ref int fields)
        {
            if (recipes == null || recipes.Count == 0 || recipes.Count > 60)
                throw new FormatException("Expected one to 60 recipes.");
            var items = new List<object>();
            fields = recipes.Count;
            foreach (var recipe in recipes.OrderBy(r => r.Key, StringComparer.Ordinal))
            {
                var parts = PluginJson.Map(recipe.Value);
                if (parts == null || parts.Count == 0 || parts.Count > 8)
                    throw new FormatException("Expected one to eight ingredients per recipe.");
                fields += parts.Count;
                var needs = new List<object>();
                foreach (var part in parts.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (!(part.Value is double)) throw new FormatException("Expected a whole ingredient quantity.");
                    needs.Add(new { name = Name(part.Key), count = (double)part.Value });
                }
                items.Add(new { name = Name(recipe.Key), needs = needs });
            }
            return items;
        }

        private static List<object> Goals(List<object> goals, ref int fields)
        {
            if (goals == null || goals.Count == 0 || goals.Count > 256)
                throw new FormatException("Expected a list of goal IDs.");
            var items = new List<object>();
            foreach (object value in goals)
            {
                var row = PluginJson.Map(value);
                if (row == null || SkillsData.Stranger(row, "id", "says", "check", "how") != null ||
                    !Regex.IsMatch(PluginJson.Str(row, "id") ?? "", @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z"))
                    throw new FormatException("Expected a short goal ID with letters, digits or dashes.");
                foreach (object field in row.Values)
                    if (field != null && !(field is string)) throw new FormatException("Expected plain goal fields.");
                fields += row.Count;
                items.Add(new { name = PluginJson.Str(row, "id") });
            }
            return items;
        }

        // PluginJson accepts repeated fields and number formats the pilot never
        // wrote. Count the original names outside strings, including escaped keys.
        private static void CheckTokens(string text, int fields)
        {
            foreach (Match token in Regex.Matches(text, @"""(?:\\.|[^""\\])*""|:|[^""\s,\[\]{}:]+"))
            {
                if (token.Value == ":") fields--;
                else if (token.Value[0] == '"')
                {
                    if (Regex.IsMatch(token.Value, @"[\x00-\x1f]")) throw new FormatException("Invalid text in the report.");
                }
                else if (!Regex.IsMatch(token.Value, @"\A(?:null|[1-9][0-9]{0,6})\z"))
                    throw new FormatException("Use plain positive whole numbers in recipes.");
            }
            if (fields != 0) throw new FormatException("A report field appears twice.");
        }

#if CHECKS
        internal static void Check(List<string> wrong)
        {
            const string title = "# Meadow inventory\n\n";
            const string time = "Taken 2026-12-29 09:20, run 20261228-222012345, turn 7.";
            const string header = title + time + "\n\n";
            const string bag = header + "1. grain estimated 4 (slot digits agree)\n1. clay at least 2 (slot presence)\n" +
                "1. silk estimated 3 (model only)\n1. sand estimated 6 (name confirmed, count uncertain)\n";
            string source, details;
            string json = ConvertBook("Meadow", "inventory.md", bag.Replace("\n", "\r\n"), out source, out details);
            if (source != time || details != "clay at least 2 (slot presence)\r\ngrain estimated 4 (slot digits agree)\r\n" +
                "sand estimated 6 (name confirmed, count uncertain)\r\nsilk estimated 3 (model only)" ||
                Regex.Matches(json, @"""count"":").Count != 1 || !json.Contains(@"""count"":4")) wrong.Add("Pilot quantity evidence changed.");
            string[] many = Enumerable.Range(1, 60).Select(i => "1. row" + i + " estimated " + i + " (model only)").ToArray();
            string link = header.Replace("run ", "run mcp-");
            string full = ConvertBook("Meadow", "inventory.md", link + string.Join("\n", many), out source, out details);
            string reversed;
            if (source != time.Replace("run ", "run mcp-") || Regex.Matches(full, @"""name"":""row").Count != many.Length ||
                full.Contains(@"""count""") || Regex.Matches(details, "estimated").Count != many.Length ||
                full != ConvertBook("Meadow", "inventory.md", link + string.Join("\n", many.Reverse()), out source, out reversed) ||
                reversed != details) wrong.Add("A large or reordered inventory lost estimates.");
            json = ConvertBook("Meadow", "recipes.json", @"{""cloth"":{""fibre"":3}}", out source);
            if (!json.Contains(@"""needs"":[") || !json.Contains(@"""name"":""fibre""") ||
                !json.Contains(@"""count"":3") || Regex.Matches(json, @"""count"":").Count != 1)
                wrong.Add("Pilot recipe lost ingredients.");
            json = ConvertBook("Meadow", "recipes.json", @"{""b"":{""d"":1,""c"":2},""a"":{""e"":3}}", out source, out details);
            if (details != "" || json != ConvertBook("Meadow", "recipes.json", @"{""a"":{""e"":3},""b"":{""c"":2,""d"":1}}", out source))
                wrong.Add("Reordering recipes or ingredients changed the report.");
            json = ConvertBook("Meadow", "goals.json", @"[{""id"":""reach-pier"",""says"":""discard"",""check"":null,""how"":""discard""},{""id"":""board""}]", out source, out details);
            if (details != "" || !json.Contains("reach-pier") || json.Contains("discard") ||
                json.IndexOf("board", StringComparison.Ordinal) < json.IndexOf("reach-pier", StringComparison.Ordinal))
                wrong.Add("Pilot goal order or instructions changed.");
            Action<string, string> reject = delegate(string file, string input)
            {
                string detail;
                try { ConvertBook("Meadow", file, input, out detail); wrong.Add("Unexpected pilot report accepted " + file); }
                catch (FormatException) { }
            };
            reject("inventory.md", bag.Replace("Meadow", "Elsewhere"));
            reject("inventory.md", bag.Replace("09:20", "27:10"));
            reject("inventory.md", bag.Replace("222012345", "246012345"));
            reject("inventory.md", bag.Replace("clay", "Grain"));
            reject("inventory.md", header + "1. arbitrary 8");
            reject("../recipes.json", @"{""pot"":{""salt"":1}}");
            reject("recipes.json", @"{""pot"":{""salt"":1,""SALT"":2}}");
            reject("recipes.json", @"{""https://example.invalid"":{""salt"":1}}");
            reject("recipes.json", @"{""pot"":{""salt"":1,""\u0073alt"":2}}");
            reject("recipes.json", @"{""pot"":{""salt"":1e2}}");
            reject("recipes.json", @"{""pot"":{""salt"":0}}");
            reject("goals.json", @"[{""id"":""one"",""id"":""two""}]");
            reject("goals.json", @"[{""id"":""one""},{""id"":""one""}]");
            reject("goals.json", @"[{""id"":""one"",""task"":""unexpected""}]");
            reject("goals.json", @"[{""id"":""one"",""check"":{}}]");
        }
#endif
    }
}
