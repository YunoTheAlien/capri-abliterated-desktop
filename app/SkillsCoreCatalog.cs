using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Nodes as data, past the built-ins: one a host ships, or one made of other nodes, loaded with no new build.
    // Refusals start with a code (unknown-node: ...) so a check reads the code, not the wording.
    internal sealed class SkillsCatalog
    {
        private static readonly Regex TypeName = new Regex(@"^[a-z][a-z0-9_]{0,31}$"), PinName = new Regex(@"^[a-z0-9 ]{0,24}$");
        // Catalog and request files hold names, pins, settings and wires only: never a path, a command or an address.
        private static readonly Regex Outside = new Regex(@"://|www\.|\\\\|[a-z]:[\\/]|\.(exe|bat|cmd|ps1|dll|sh|js|vbs)\b", RegexOptions.IgnoreCase);
        internal readonly SkillsRules Rules;
        internal readonly Dictionary<string, SkillsDef> Nodes = new Dictionary<string, SkillsDef>();
        internal readonly List<string> Refused = new List<string>();

        internal SkillsCatalog(SkillsRules rules) { Rules = rules; }

        internal SkillsDef Find(string type)
        {
            SkillsDef def;
            if (type == null) return null;
            if (SkillsNodes.BuiltIn.TryGetValue(type, out def)) return def;
            return Nodes.TryGetValue(type, out def) ? def : null;
        }

        // The same rules and shipped nodes, plus these files.
        internal SkillsCatalog With(List<KeyValuePair<string, string>> files)
        {
            SkillsCatalog made = new SkillsCatalog(Rules);
            foreach (KeyValuePair<string, SkillsDef> node in Nodes) made.Nodes[node.Key] = node.Value;
            made.AddAll(files, false);
            return made;
        }

        private sealed class Pending
        {
            internal string Source, Type;
            internal Dictionary<string, object> Read;
            internal readonly HashSet<string> Uses = new HashSet<string>();
        }

        // Adds files in any order: a node goes in once every node it uses is known. What is left uses itself or something missing.
        internal void AddAll(List<KeyValuePair<string, string>> files, bool ship)
        {
            List<Pending> waiting = new List<Pending>();
            foreach (KeyValuePair<string, string> file in files)
            {
                string refused;
                Pending pending = Parse(file.Key, file.Value, waiting, out refused);
                if (refused != null) Refused.Add(file.Key + ": " + refused);
                else waiting.Add(pending);
            }
            bool moved = true;
            while (moved && waiting.Count > 0)
            {
                moved = false;
                for (int i = 0; i < waiting.Count; i++)
                {
                    Pending pending = waiting[i];
                    bool ready = true;
                    foreach (string used in pending.Uses) if (Find(used) == null) { ready = false; break; }
                    if (!ready) continue;
                    string refused = Finish(pending, ship);
                    if (refused != null) Refused.Add(pending.Source + ": " + refused);
                    waiting.RemoveAt(i--);
                    moved = true;
                }
            }
            foreach (Pending pending in waiting)
            {
                string loop = Loop(pending, waiting, new List<string>());
                if (loop != null) { Refused.Add(pending.Source + ": uses-itself: " + loop); continue; }
                foreach (string used in pending.Uses)
                {
                    if (Find(used) != null) continue;
                    Refused.Add(pending.Source + (waiting.Exists(other => other.Type == used) ? ": uses-refused: " : ": unknown-node: ") + used);
                    break;
                }
            }
        }

        private string Loop(Pending from, List<Pending> waiting, List<string> path)
        {
            if (path.Contains(from.Type)) return string.Join(" > ", path.ToArray()) + " > " + from.Type;
            if (path.Count > Rules.Deepest) return null;
            path.Add(from.Type);
            foreach (string used in from.Uses)
            {
                Pending next = waiting.Find(other => other.Type == used);
                if (next == null) continue;
                string loop = Loop(next, waiting, path);
                if (loop != null && loop.StartsWith(path[0] + " ", StringComparison.Ordinal)) return loop;
            }
            path.RemoveAt(path.Count - 1);
            return null;
        }

        private Pending Parse(string source, string json, List<Pending> waiting, out string refused)
        {
            Dictionary<string, object> read = SkillsData.Read(json, Rules.FileMost, out refused);
            if (read == null) { refused = "unreadable: " + refused; return null; }
            string stranger = SkillsData.Stranger(read, "type", "title", "group", "about", "ins", "outs", "set", "uses", "body");
            if (stranger != null) { refused = "unknown-key: " + stranger; return null; }
            string type = SkillsData.Text(SkillsData.Field(read, "type"));
            if (!TypeName.IsMatch(type)) { refused = "bad-name: " + type; return null; }
            if (SkillsNodes.BuiltIn.ContainsKey(type) || Rules.Elsewhere.ContainsKey(type)) { refused = "builtin-name: " + type; return null; }
            SkillsDef there;
            if (Nodes.TryGetValue(type, out there)) { refused = (there.Shipped ? "shipped-name: " : "repeated-name: ") + type; return null; }
            if (waiting.Exists(other => other.Type == type)) { refused = "repeated-name: " + type; return null; }
            if (read.ContainsKey("uses") == read.ContainsKey("body")) { refused = "uses-or-body: needs one of them"; return null; }
            refused = Outsider(read);
            if (refused != null) return null;
            Pending pending = new Pending { Source = source, Type = type, Read = read };
            foreach (object node in SkillsData.Items(SkillsData.Field(SkillsData.Fields(SkillsData.Field(read, "body")), "nodes")))
            {
                string used = SkillsData.Text(SkillsData.Field(SkillsData.Fields(node), "type"));
                if (used.Length > 0 && !SkillsNodes.BuiltIn.ContainsKey(used)) pending.Uses.Add(used);
            }
            return pending;
        }

        // Any text in the file that looks like a path, a command or an address.
        private static string Outsider(object value)
        {
            string text = value as string;
            if (text != null) return Outside.IsMatch(text) || text.Length > 400 ? "outside-text: not a name or a short note" : null;
            Dictionary<string, object> fields = value as Dictionary<string, object>;
            if (fields != null)
            {
                foreach (KeyValuePair<string, object> field in fields) { string inside = Outsider(field.Key) ?? Outsider(field.Value); if (inside != null) return inside; }
                return null;
            }
            foreach (object item in value as object[] ?? new object[0]) { string inside = Outsider(item); if (inside != null) return inside; }
            return null;
        }

        private string Finish(Pending pending, bool ship)
        {
            Dictionary<string, object> read = pending.Read;
            SkillsDef def = new SkillsDef { Type = pending.Type, Shipped = ship, Group = SkillsData.Text(SkillsData.Field(read, "group")) };
            def.Title = SkillsData.Text(SkillsData.Field(read, "title"));
            def.About = SkillsData.Text(SkillsData.Field(read, "about"));
            if (def.Title.Length == 0 || def.Title.Length > 40 || def.Group.Length > 24 || def.About.Length > 300) return "bad-text: title, group or about";
            string[][] ins = SkillsData.PinList(SkillsData.Field(read, "ins")), outs = SkillsData.PinList(SkillsData.Field(read, "outs"));
            if (ins == null || outs == null) return "bad-pins: not [name, type] pairs";
            string refused = CheckPins(Rules, ins) ?? CheckPins(Rules, outs) ?? ReadSettings(def, SkillsData.Field(read, "set"));
            if (refused != null) return refused;
            refused = read.ContainsKey("uses") ? FromHook(def, SkillsData.Text(read["uses"]), ins, outs) : FromBody(def, SkillsData.Fields(read["body"]), ins, outs);
            if (refused != null) return refused;
            foreach (SkillsDef other in Nodes.Values) if (other.Canon == def.Canon) return "same-as: " + other.Type;
            Nodes[def.Type] = def;
            return null;
        }

        private static string CheckPins(SkillsRules rules, string[][] pins)
        {
            HashSet<string> names = new HashSet<string>();
            foreach (string[] pin in pins)
            {
                if (pin[0].Length == 0 || !PinName.IsMatch(pin[0]) || !names.Add(pin[0])) return "bad-pins: name " + pin[0];
                if (!rules.Known(pin[1])) return "unknown-type: " + pin[1];
            }
            return null;
        }

        private string ReadSettings(SkillsDef def, object rows)
        {
            foreach (object row in SkillsData.Items(rows))
            {
                Dictionary<string, object> fields = SkillsData.Fields(row);
                if (fields == null) return "bad-setting: not an object";
                string stranger = SkillsData.Stranger(fields, "key", "type", "def", "min", "max", "unit");
                if (stranger != null) return "unknown-key: " + stranger;
                string key = SkillsData.Text(SkillsData.Field(fields, "key")), type = SkillsData.Text(SkillsData.Field(fields, "type"));
                object value = Rules.As(type, SkillsData.Plain(SkillsData.Field(fields, "def")));
                SkillsType known;
                if (key.Length == 0 || !PinName.IsMatch(key) || def.Defaults.ContainsKey(key)) return "bad-setting: name " + key;
                if (!Rules.Types.TryGetValue(type, out known)) return "unknown-type: " + type;
                if (fields.ContainsKey("def") && fields["def"] != null && (value == null || !known.Holds(value))) return "bad-setting: " + key + " is not a " + type;
                def.Defaults[key] = value;
                def.Settings.Add(new[] { key, type });
                if (fields.ContainsKey("min") || fields.ContainsKey("max"))
                    def.Clamps[key] = new[] { fields.ContainsKey("min") ? SkillsData.Zeroed(fields["min"]) : double.MinValue, fields.ContainsKey("max") ? SkillsData.Zeroed(fields["max"]) : double.MaxValue };
            }
            return null;
        }

        private static bool SamePins(string[][] a, string[][] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i][0] != b[i][0] || a[i][1] != b[i][1]) return false;
            return true;
        }

        private string FromHook(SkillsDef def, string name, string[][] ins, string[][] outs)
        {
            SkillsHook hook;
            if (!Rules.Hooks.TryGetValue(name, out hook)) return "no-hook: " + name;
            if (!SamePins(ins, hook.Ins) || !SamePins(outs, hook.Outs)) return "hook-pins: pins differ from " + name;
            foreach (string[] need in hook.Needs)
            {
                string[] row = def.Settings.Find(s => s[0] == need[0]);
                if (row == null || row[1] != need[1]) return "hook-setting: " + name + " needs " + need[0] + " " + need[1];
            }
            def.Hook = name;
            if (hook.Kind == "sense") { def.Kind = "event"; def.Event = name; def.Outs = SkillsData.With(SkillsData.Exec, outs); }
            else
            {
                def.Kind = "action";
                def.Ins = SkillsData.With(SkillsData.Exec, ins);
                def.Outs = SkillsData.With(SkillsData.Exec, outs);
                def.Run = c => c.Brain.Act(c);
            }
            List<string> parts = new List<string>();
            foreach (string[] row in def.Settings) parts.Add(row[0] + "=" + SkillsData.Shown(def.Defaults[row[0]]));
            parts.Sort(StringComparer.Ordinal);
            def.Canon = "hook " + name + "|" + string.Join(";", parts.ToArray());
            return null;
        }

        private string FromBody(SkillsDef def, Dictionary<string, object> body, string[][] ins, string[][] outs)
        {
            if (body == null) return "bad-body: not an object";
            string stranger = SkillsData.Stranger(body, "nodes", "wires");
            if (stranger != null) return "unknown-key: " + stranger;
            string refused;
            SkillsPage page = SkillsGraph.ReadPage(body, "function", def.Type, out refused);
            if (refused != null) return refused;
            page.Ins = ins; page.Outs = outs;
            int fnin = 0, fnout = 0, expanded = 0, deepest = 0;
            foreach (SkillsNode node in page.Nodes)
            {
                SkillsDef used = Find(node.Type);
                if (used == null) return "unknown-node: " + node.Type;
                if (used.Kind == "event" || used.Kind == "state" || used.Kind == "var" || node.Type == "callfn") return "body-node: a body cannot hold " + node.Type;
                if (node.Type == "fnin") fnin++;
                if (node.Type == "fnout") fnout++;
                expanded += used.Body != null ? used.Expanded : 1;
                deepest = Math.Max(deepest, Depth(used));
            }
            if (fnin != 1 || fnout != 1) return "body-ends: one Inputs and one Outputs";
            if (expanded > Rules.Widest) return "too-wide: " + expanded + " nodes opened up";
            if (deepest + 1 > Rules.Deepest) return "too-deep: nested " + (deepest + 1);
            refused = SkillsGraph.CheckWires(page, null, this);
            if (refused != null) return refused;
            def.Kind = "action";
            def.Ins = SkillsData.With(SkillsData.Exec, ins);
            def.Outs = SkillsData.With(SkillsData.Exec, outs);
            def.Body = page;
            def.Expanded = expanded;
            def.Run = c => new SkillsStep { Call = c.Def.Body };
            def.Canon = Canon(page);
            return null;
        }

        private int Depth(SkillsDef def)
        {
            if (def.Body == null) return 0;
            int deepest = 0;
            foreach (SkillsNode node in def.Body.Nodes) { SkillsDef used = Find(node.Type); if (used != null && used.Body != null) deepest = Math.Max(deepest, Depth(used)); }
            return deepest + 1;
        }

        // A body as text with its ids renumbered by wire order and its places dropped, so bodies equal up to ids match.
        internal static string Canon(SkillsPage page)
        {
            Dictionary<int, SkillsNode> byId = new Dictionary<int, SkillsNode>();
            foreach (SkillsNode node in page.Nodes) byId[node.Id] = node;
            List<SkillsWire> wires = new List<SkillsWire>(page.Wires);
            List<int> order = new List<int>();
            List<KeyValuePair<string, int>> keyed = new List<KeyValuePair<string, int>>();
            for (int i = 0; i < wires.Count; i++) keyed.Add(new KeyValuePair<string, int>(byId[wires[i].From].Type + "." + wires[i].FromPin + ">" + byId[wires[i].To].Type + "." + wires[i].ToPin, i));
            keyed.Sort((a, b) => { int by = string.CompareOrdinal(a.Key, b.Key); return by != 0 ? by : a.Value.CompareTo(b.Value); });
            foreach (KeyValuePair<string, int> key in keyed)
            {
                SkillsWire wire = wires[key.Value];
                if (!order.Contains(wire.From)) order.Add(wire.From);
                if (!order.Contains(wire.To)) order.Add(wire.To);
            }
            List<SkillsNode> loose = page.Nodes.FindAll(node => !order.Contains(node.Id));
            loose.Sort((a, b) => string.CompareOrdinal(a.Type + Settings(a), b.Type + Settings(b)));
            foreach (SkillsNode node in loose) order.Add(node.Id);
            StringBuilder text = new StringBuilder(SkillsData.PinsText(page.Ins) + "|" + SkillsData.PinsText(page.Outs) + "|");
            foreach (int id in order) text.Append(order.IndexOf(id)).Append(':').Append(byId[id].Type).Append(Settings(byId[id])).Append(';');
            List<string> joins = new List<string>();
            foreach (SkillsWire wire in wires) joins.Add(order.IndexOf(wire.From) + "." + wire.FromPin + ">" + order.IndexOf(wire.To) + "." + wire.ToPin);
            joins.Sort(StringComparer.Ordinal);
            return text.Append('|').Append(string.Join(";", joins.ToArray())).ToString();
        }

        private static string Settings(SkillsNode node)
        {
            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, object> set in node.Set) parts.Add(set.Key + "=" + SkillsData.Shown(set.Value));
            parts.Sort(StringComparer.Ordinal);
            return "{" + string.Join(",", parts.ToArray()) + "}";
        }

        // Every node, built-in and catalog, one line each, for a brain to read before it makes a new one.
        internal string Describe()
        {
            StringBuilder text = new StringBuilder();
            List<SkillsDef> all = new List<SkillsDef>(SkillsNodes.BuiltIn.Values);
            List<SkillsDef> mine = new List<SkillsDef>(Nodes.Values);
            mine.Sort((a, b) => string.CompareOrdinal(a.Type, b.Type));
            all.AddRange(mine);
            foreach (SkillsDef def in all)
            {
                text.Append(def.Type).Append(" | ").Append(def.Title).Append(" | ").Append(def.Group);
                if (def.Pins != null) text.Append(" | pins from its settings");
                else text.Append(" | in: ").Append(SkillsData.PinsText(def.Ins)).Append(" | out: ").Append(SkillsData.PinsText(def.Outs));
                List<string> settings = new List<string>();
                foreach (string[] row in def.Settings) settings.Add(row[0] + " " + row[1] + "=" + SkillsData.Shown(def.Defaults[row[0]]));
                if (settings.Count > 0) text.Append(" | set: ").Append(string.Join(", ", settings.ToArray()));
                SkillsHook hook;
                if (def.Hook != null && Rules.Hooks.TryGetValue(def.Hook, out hook)) text.Append(" | hook ").Append(def.Hook).Append(' ').Append(hook.Kind);
                if (def.Body != null)
                {
                    List<string> used = new List<string>();
                    foreach (SkillsNode node in def.Body.Nodes) if (node.Type != "fnin" && node.Type != "fnout" && !used.Contains(node.Type)) used.Add(node.Type);
                    text.Append(" | uses: ").Append(string.Join(", ", used.ToArray()));
                }
                if (def.About.Length > 0) text.Append(" | ").Append(def.About);
                text.Append('\n');
            }
            return text.ToString();
        }

        // A request for a node no hook can make yet: it needs code, so it waits for a build.
        internal string CheckRequest(string json)
        {
            string refused;
            Dictionary<string, object> read = SkillsData.Read(json, Rules.FileMost, out refused);
            if (read == null) return "unreadable: " + refused;
            string stranger = SkillsData.Stranger(read, "need", "ins", "outs", "game", "seen");
            if (stranger != null) return "unknown-key: " + stranger;
            if (!(SkillsData.Field(read, "need") is string) || ((string)read["need"]).Trim().Length == 0) return "no-need: a request says what it needs";
            foreach (string key in new[] { "game", "seen" }) if (read.ContainsKey(key) && !(read[key] is string)) return "bad-text: " + key;
            string[][] ins = SkillsData.PinList(SkillsData.Field(read, "ins")), outs = SkillsData.PinList(SkillsData.Field(read, "outs"));
            if (ins == null || outs == null) return "bad-pins: not [name, type] pairs";
            return CheckPins(Rules, ins) ?? CheckPins(Rules, outs) ?? Outsider(read);
        }
    }
}
