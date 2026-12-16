#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // D-012: her lines live in her .md pools, where they grow. Sets still in code are held to the rule's day: none new,
        // none longer. Setup and tutorial lines stay in code.
        private static readonly string[] SetupSets = { "FirstRun.", "CableSetup.", "Setup.", "Tutorial." };

        // Not lines she says: a check's stand-in brain, a setting's tips, heading names, the voice preview's sample.
        private static readonly string[] NotSpoken = { "ReactRig.Lines", "Security.Lines", "Personalities.NotLines", "Companion.StyleLines" };

        // Each set still in code, as "Type.Field count"; taken off as it moves to her pools.
        private const string LinesInCodeAtRule = LinesInCodeBaseline.Text;

        private void SmokeLinesInCode(List<string> checks, string output)
        {
            Dictionary<string, int> allowed = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string row in LinesInCodeAtRule.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int space = row.LastIndexOf(' ');
                int count;
                if (space > 0 && int.TryParse(row.Substring(space + 1), out count)) allowed[row.Substring(0, space).Trim()] = count;
            }
            List<string> now = new List<string>(), wrong = new List<string>();
            int total = 0;
            Type[] types;
            try { types = typeof(Companion).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException partly) { types = Array.FindAll(partly.Types, one => one != null); }
            foreach (Type type in types)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    // A field whose type lives in a library a check run never loads (the page host's) is no line set.
                    Type kind;
                    try { kind = field.FieldType; }
                    catch (FileNotFoundException) { continue; }
                    catch (FileLoadException) { continue; }
                    catch (TypeLoadException) { continue; }
                    if (kind != typeof(string[]) || field.Name.IndexOf("Lines", StringComparison.Ordinal) < 0 || field.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                    string name = type.Name + "." + field.Name;
                    if (Array.Exists(SetupSets, one => name.StartsWith(one, StringComparison.Ordinal)) || Array.IndexOf(NotSpoken, name) >= 0) continue;
                    string[] lines = field.GetValue(null) as string[];
                    if (lines == null || lines.Length == 0) continue;
                    now.Add(name + " " + lines.Length);
                    total += lines.Length;
                    int most;
                    if (!allowed.TryGetValue(name, out most)) wrong.Add(name + " is a new line set in code (" + lines.Length + ")");
                    else if (lines.Length > most) wrong.Add(name + " grew from " + most + " to " + lines.Length);
                }
            now.Sort(StringComparer.Ordinal);
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, "lines-in-code.txt"), now.ToArray());
            if (wrong.Count > 0) throw new Exception("Lines went into code where her pools should hold them (D-012): " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS no line set in code is new or longer than when the rule was set (D-012): " + now.Count + " sets, " + total + " lines still to move to her pools");
        }

        // D-013: every pool of hers holds 500 lines at least. Pools still short are held where they were when the rule was
        // set, so one can only grow until it gets there; a pool that reaches 500 leaves the list and stays at 500 or more.
        private const int PoolAtLeast = 500;

        private void SmokePoolSizes(List<string> checks)
        {
            Dictionary<string, int> held = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string row in PoolSizesBaseline.Text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int space = row.LastIndexOf(' ');
                int count;
                if (space > 0 && int.TryParse(row.Substring(space + 1), out count)) held[row.Substring(0, space)] = count;
            }
            List<string> wrong = new List<string>();
            int pools = 0, under = 0, toGo = 0;
            // Not WornLines.txt: its plain pools are a fallback when a pack has no section of its own, 3 to 8 lines each.
            foreach (KeyValuePair<string, string> one in new[] { new KeyValuePair<string, string>("Moments", Moments.Defaults),
                new KeyValuePair<string, string>("ActLines", ActLines.Defaults), new KeyValuePair<string, string>("Touch", Touch.Defaults) })
                foreach (KeyValuePair<string, int> pool in PoolCounts(one.Value))
                {
                    if (pool.Key.IndexOf(LineFile.SenpaiMark, StringComparison.Ordinal) >= 0) continue;
                    string name = one.Key + "|" + pool.Key;
                    pools++;
                    int most;
                    bool listed = held.TryGetValue(name, out most);
                    if (pool.Value < PoolAtLeast) { under++; toGo += PoolAtLeast - pool.Value; }
                    if (!listed && pool.Value < PoolAtLeast) wrong.Add(name + " has " + pool.Value + " lines, under " + PoolAtLeast);
                    else if (listed && pool.Value < most) wrong.Add(name + " shrank from " + most + " to " + pool.Value);
                }
            if (wrong.Count > 0) throw new Exception("A pool of hers is short (D-013): " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS every pool of hers holds " + PoolAtLeast + " lines or is growing toward it (D-013): " + pools + " pools, " + under + " still short by " + toGo + " lines");
        }

        // Lines under each ## heading of a line file's text, notes and blank rows left out.
        private static List<KeyValuePair<string, int>> PoolCounts(string text)
        {
            List<KeyValuePair<string, int>> found = new List<KeyValuePair<string, int>>();
            string heading = null;
            int count = 0;
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string row = raw.Trim();
                if (row.StartsWith("##", StringComparison.Ordinal))
                {
                    if (heading != null) found.Add(new KeyValuePair<string, int>(heading, count));
                    heading = row.TrimStart('#').Trim();
                    count = 0;
                }
                else if (heading != null && row.Length > 0 && !row.StartsWith(">", StringComparison.Ordinal) && !row.StartsWith("#", StringComparison.Ordinal)) count++;
            }
            if (heading != null) found.Add(new KeyValuePair<string, int>(heading, count));
            return found;
        }
    }

    // Each pool still under 500, as "File|heading count", when D-013 was set; taken off as it reaches 500. Hello and
    // goodbye stay at about 10 lines, sized so on purpose; they are not grown.
    internal static class PoolSizesBaseline
    {
        internal const string Text =
            "Moments|When you have been scrolling too long 5\n" +
            "Moments|When she sits on your scroll 5\n" +
            "Moments|When you keep scrolling past her 4\n" +
            "Moments|When you still keep scrolling 3\n" +
            "Moments|When your five more minutes of scrolling are up 2\n" +
            "Moments|When you ask for five more minutes of scrolling 2\n" +
            "Moments|When you ask for five more scrolling again 2\n" +
            "Moments|When she says no to more scrolling 2\n" +
            "Moments|When you put the scroll down 3\n" +
            "Moments|When she offers your bookmarks 2\n" +
            "Moments|On Halloween 3\n" +
            "Moments|When her copies own up to the scare 1\n" +
            "Moments|When her copies want a sorry 1\n" +
            "ActLines|When she dodges you the first time 1\n" +
            "Moments|When she starts up 10\n" +
            "Moments|When she says goodbye 10\n";
    }

    internal static class LinesInCodeBaseline
    {
        internal const string Text = "";
    }
}
#endif
