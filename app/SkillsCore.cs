using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;

namespace DesktopNeon
{
    // The Skills core: graphs as Blueprinting saves them, run with its rules. It knows no screen, window or folder;
    // a host brings its own value types, hooks and limits through SkillsRules.

    internal sealed class SkillsType
    {
        internal string Name;
        internal Func<object, bool> Holds;
        // A value read from a file, made into what this type holds; null when it can't be.
        internal Func<object, object> From;
    }

    // One thing a host can sense or do, which catalog nodes are built on. A sense gives what it senses now, or null for
    // nothing; it fires as a thing comes in, or as it goes. An act does its thing and gives a way out, or true / false.
    internal sealed class SkillsHook
    {
        internal string Name, Kind = "act";
        internal bool FiresAsItGoes;
        // An act that only stops its own graph: the guard never holds it back.
        internal bool Safe;
        internal string[][] Ins = new string[0][], Outs = new string[0][], Needs = new string[0][];
        internal Func<SkillsContext, Dictionary<string, object>> Sense;
        internal Func<SkillsContext, string, object, object> ReadCurrent;
        internal Func<SkillsContext, Dictionary<string, object>, object> Act;
    }

    // What a host lets its graphs use, and the limits on its files.
    internal sealed class SkillsRules
    {
        internal int GraphMost = 1 << 20, FileMost = 256 * 1024, Deepest = 16, Widest = 400;
        internal readonly Dictionary<string, SkillsType> Types = new Dictionary<string, SkillsType>();
        internal readonly Dictionary<string, SkillsHook> Hooks = new Dictionary<string, SkillsHook>();
        // Node types that belong to another host, and which: a graph using one is refused with that name.
        internal readonly Dictionary<string, string> Elsewhere = new Dictionary<string, string>();
        // Asked before each tick (acting false) and each act (acting true): null to go, "stop: why" ends the graph,
        // "pause: why" holds it and drops its runs, anything else refuses that one act.
        internal Func<SkillsBrain, bool, string> Guard;

        internal SkillsRules()
        {
            Type("number", v => v is double, v => { double n = SkillsData.Num(v); return double.IsNaN(n) ? null : (object)n; });
            Type("true/false", v => v is bool, v => v is bool ? v : null);
            Type("text", v => v is string, v => v as string);
            Type("list", v => v is List<object>, v => v as List<object>);
        }

        internal void Type(string name, Func<object, bool> holds, Func<object, object> from) { Types[name] = new SkillsType { Name = name, Holds = holds, From = from }; }
        internal void Hook(SkillsHook hook) { Hooks[hook.Name] = hook; }
        internal bool Known(string type) { return type == "any" || Types.ContainsKey(type); }

        internal object As(string type, object value)
        {
            SkillsType known;
            return value != null && Types.TryGetValue(type, out known) ? known.From(value) : null;
        }
    }

    internal sealed class SkillsNode
    {
        internal int Id;
        internal string Type;
        internal Dictionary<string, object> Set = new Dictionary<string, object>();
    }

    internal sealed class SkillsWire
    {
        internal int From, To;
        internal string FromPin, ToPin;
    }

    internal sealed class SkillsPage
    {
        private static long made;
        internal readonly long Serial = System.Threading.Interlocked.Increment(ref made);
        internal string Kind = "state", Name = "";
        internal string[][] Ins = new string[0][], Outs = new string[0][];
        internal readonly List<SkillsNode> Nodes = new List<SkillsNode>();
        internal readonly List<SkillsWire> Wires = new List<SkillsWire>();
        private readonly Dictionary<int, SkillsNode> byId = new Dictionary<int, SkillsNode>();
        private readonly Dictionary<string, SkillsWire> into = new Dictionary<string, SkillsWire>(), outOf = new Dictionary<string, SkillsWire>();

        internal void Index()
        {
            byId.Clear(); into.Clear(); outOf.Clear();
            foreach (SkillsNode node in Nodes) byId[node.Id] = node;
            // The first wire wins, as Blueprinting's own finder does.
            foreach (SkillsWire wire in Wires)
            {
                string to = wire.To + "|" + wire.ToPin, from = wire.From + "|" + wire.FromPin;
                if (!into.ContainsKey(to)) into[to] = wire;
                if (!outOf.ContainsKey(from)) outOf[from] = wire;
            }
        }

        internal SkillsNode Node(int id) { SkillsNode node; return byId.TryGetValue(id, out node) ? node : null; }
        internal SkillsWire Into(int id, string pin) { SkillsWire wire; return into.TryGetValue(id + "|" + pin, out wire) ? wire : null; }
        internal int Next(int id, string pin) { SkillsWire wire; return outOf.TryGetValue(id + "|" + pin, out wire) ? wire.To : -1; }
        internal long Key(int id) { return (Serial << 32) | (uint)id; }
    }

    // What a node does when a run reaches it, past a plain way out: wait, loop, call or come back.
    internal sealed class SkillsStep
    {
        internal static readonly string Holding = new string('.', 1);
        internal Func<string> Wait;
        internal double Until = double.NaN;
        internal int Loop = -1;
        internal Func<int, string> LoopAt;
        internal string LoopDone;
        internal SkillsPage Call;
        internal bool Back;
    }

    internal sealed class SkillsDef
    {
        internal string Type, Title, Group, Kind, Event, Hook, About = "", Canon;
        internal string[][] Ins = new string[0][], Outs = new string[0][];
        internal readonly Dictionary<string, object> Defaults = new Dictionary<string, object>();
        internal readonly List<string[]> Settings = new List<string[]>();
        internal readonly Dictionary<string, double[]> Clamps = new Dictionary<string, double[]>();
        internal Func<SkillsContext, object> Run;
        internal Func<SkillsContext, string, object> Value;
        internal Func<SkillsNode, SkillsGraph, SkillsPage, string[][][]> Pins;
        internal SkillsPage Body;
        internal bool Shipped;
        internal int Expanded = 1;
    }

    internal sealed class SkillsContext
    {
        internal SkillsBrain Brain;
        internal SkillsRun Run;
        internal SkillsPage Page;
        internal SkillsNode Node;
        internal SkillsDef Def;
        internal int Depth;

        internal object Set(string key)
        {
            object value;
            if (Node.Set.TryGetValue(key, out value) && value != null) return value;
            return Def.Defaults.TryGetValue(key, out value) ? value : null;
        }

        internal double Number(string key)
        {
            double value = SkillsData.Num(Set(key));
            double[] clamp;
            return Def.Clamps.TryGetValue(key, out clamp) ? Math.Max(clamp[0], Math.Min(clamp[1], value)) : value;
        }

        // A pin's value: what is wired into it, else its setting of the same name.
        internal object In(string key)
        {
            SkillsWire wire = Page.Into(Node.Id, key);
            return wire != null ? Brain.ValueOf(Run, Page, wire.From, wire.FromPin, Depth + 1) : Set(key);
        }

        internal void Out(string key, object value) { Brain.Put(Run, Page, Node.Id, key, value); }
        internal string[][] Outs() { return Brain.PinsOf(Node, Page)[1]; }
    }

    internal sealed class SkillsRun
    {
        internal SkillsPage Page;
        internal int At = -1, Cur = -1;
        internal Dictionary<long, Dictionary<string, object>> Out = new Dictionary<long, Dictionary<string, object>>();
        internal List<SkillsLoop> Loops = new List<SkillsLoop>();
        internal readonly List<SkillsCall> Calls = new List<SkillsCall>();
        internal Func<string> Wait;
        internal Func<bool> VisitCurrent;
        internal object RoutePick, LessonTarget;
        internal Func<bool> RouteCurrent;
        internal long? Objective;
        internal double Until = double.NaN;
        internal string State;
        internal bool Done;
    }

    internal sealed class SkillsLoop
    {
        internal int Id, I, N;
        internal SkillsPage Page;
        internal Func<int, string> At;
        internal string Done;
    }

    internal sealed class SkillsCall
    {
        internal SkillsPage Page;
        internal int Id;
        internal Dictionary<long, Dictionary<string, object>> Out;
        internal List<SkillsLoop> Loops;
    }

    internal static class SkillsData
    {
        internal static readonly string[] Exec = { "", "exec" };

        // Adds a line and drops the oldest past most, so a long run keeps its latest lines.
        internal static void Keep(List<string> log, string line, int most)
        {
            log.Add(line);
            if (log.Count > most) log.RemoveRange(0, log.Count - most);
        }

        internal static double Num(object value)
        {
            if (value == null) return 0;
            if (value is double) return (double)value;
            if (value is bool) return (bool)value ? 1 : 0;
            string text = value as string;
            if (text != null)
            {
                double parsed;
                if (text.Trim().Length == 0) return 0;
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ? parsed : double.NaN;
            }
            if (value is IConvertible) { try { return Convert.ToDouble(value, CultureInfo.InvariantCulture); } catch (Exception) { return double.NaN; } }
            return double.NaN;
        }

        // A number as the graph's own maths takes it: anything not a number counts as 0.
        internal static double Zeroed(object value) { double number = Num(value); return double.IsNaN(number) ? 0 : number; }

        internal static bool Truthy(object value)
        {
            if (value == null || value is bool && !(bool)value) return false;
            if (value is double) return (double)value != 0 && !double.IsNaN((double)value);
            if (value is string) return ((string)value).Length > 0;
            List<object> list = value as List<object>;
            return list == null || list.Count > 0;
        }

        internal static string Shown(object value)
        {
            if (value == null) return "none";
            double[] numbers = value as double[];
            if (numbers != null) return string.Join(", ", Array.ConvertAll(numbers, n => Rounded(n, 1)));
            List<object> list = value as List<object>;
            if (list != null) return list.Count + (list.Count == 1 ? " item" : " items");
            if (value is bool) return (bool)value ? "true" : "false";
            if (value is double) return Rounded((double)value, 2);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string Rounded(double value, int places) { return Math.Round(value, places, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture); }

        // A value read from JSON: numbers as doubles, arrays as lists, objects refused as null.
        internal static object Plain(object value)
        {
            if (value == null || value is string || value is bool) return value;
            object[] array = value as object[];
            if (array != null)
            {
                List<object> list = new List<object>();
                foreach (object item in array) list.Add(Plain(item));
                return list;
            }
            return value is int || value is long || value is decimal || value is double || value is float ? (object)Num(value) : null;
        }

        internal static bool Fits(string from, string to) { return (from == "exec") == (to == "exec") && (from == to || from == "any" || to == "any"); }

        internal static Dictionary<string, object> Read(string json, int most, out string refused)
        {
            refused = null;
            if (json == null || json.Length > most) { refused = "too big or empty"; return null; }
            try
            {
                JavaScriptSerializer reader = new JavaScriptSerializer { MaxJsonLength = most, RecursionLimit = 64 };
                Dictionary<string, object> read = reader.DeserializeObject(json) as Dictionary<string, object>;
                if (read == null) refused = "not a JSON object";
                return read;
            }
            catch (Exception) { refused = "unreadable JSON"; return null; }
        }

        internal static string Text(object value) { return value as string ?? ""; }
        internal static object[] Items(object value) { return value as object[] ?? new object[0]; }
        internal static Dictionary<string, object> Fields(object value) { return value as Dictionary<string, object>; }
        internal static object Field(Dictionary<string, object> fields, string key) { object value; return fields != null && fields.TryGetValue(key, out value) ? value : null; }

        // The first key not on the list, or null.
        internal static string Stranger(Dictionary<string, object> read, params string[] allowed)
        {
            foreach (string key in read.Keys) if (Array.IndexOf(allowed, key) < 0) return key;
            return null;
        }

        // Pins as [name, type] pairs, or null when one is malformed.
        internal static string[][] PinList(object value)
        {
            List<string[]> pins = new List<string[]>();
            foreach (object item in Items(value))
            {
                object[] pair = item as object[];
                if (pair == null || pair.Length != 2 || !(pair[0] is string) || !(pair[1] is string)) return null;
                pins.Add(new[] { (string)pair[0], (string)pair[1] });
            }
            return pins.ToArray();
        }

        internal static string[][] With(string[] first, string[][] rest)
        {
            string[][] all = new string[rest.Length + 1][];
            all[0] = first;
            Array.Copy(rest, 0, all, 1, rest.Length);
            return all;
        }

        internal static string[] Pin(string[][] pins, string name)
        {
            foreach (string[] pin in pins) if (pin[0] == name) return pin;
            return null;
        }

        internal static string PinsText(string[][] pins)
        {
            List<string> parts = new List<string>();
            foreach (string[] pin in pins) if (pin[1] != "exec") parts.Add((pin[0].Length == 0 ? "value" : pin[0]) + " " + pin[1]);
            return string.Join(", ", parts.ToArray());
        }
    }

    // The nodes every graph can use, the same as Blueprinting's of the same type.
    internal static class SkillsNodes
    {
        internal static readonly Dictionary<string, SkillsDef> BuiltIn = new Dictionary<string, SkillsDef>();

        private static SkillsDef N(string type, string title, string group, string kind)
        {
            SkillsDef def = new SkillsDef { Type = type, Title = title, Group = group, Kind = kind };
            BuiltIn[type] = def;
            return def;
        }

        private static string[] P(string name, string type) { return new[] { name, type }; }

        private static void S(SkillsDef def, string key, string type, object value, double min = double.NaN, double max = double.NaN)
        {
            def.Defaults[key] = value;
            def.Settings.Add(new[] { key, type });
            if (!double.IsNaN(min) || !double.IsNaN(max)) def.Clamps[key] = new[] { double.IsNaN(min) ? double.MinValue : min, double.IsNaN(max) ? double.MaxValue : max };
        }

        private static string[][] Numbered(string prefix, SkillsNode node, string key)
        {
            object set;
            int count = (int)Math.Max(1, Math.Min(8, Math.Round(SkillsData.Num(node.Set.TryGetValue(key, out set) && set != null ? set : 2))));
            string[][] outs = new string[count][];
            for (int i = 0; i < count; i++) outs[i] = new[] { prefix + (i + 1), "exec" };
            return outs;
        }

        internal static string VarType(SkillsGraph graph, SkillsNode node)
        {
            object name;
            string type;
            return node.Set.TryGetValue("var", out name) && graph != null && graph.VarTypes.TryGetValue(SkillsData.Text(name), out type) ? type : "any";
        }

        internal static SkillsPage FunctionPage(SkillsGraph graph, SkillsNode node)
        {
            object name;
            if (graph == null || !node.Set.TryGetValue("fn", out name)) return null;
            foreach (SkillsPage page in graph.Pages) if (page.Kind == "function" && page.Name == SkillsData.Text(name)) return page;
            return null;
        }

        static SkillsNodes()
        {
            string[] X = SkillsData.Exec;
            SkillsDef def;
            def = N("start", "On start", "Events", "event"); def.Outs = new[] { X }; def.Event = "start";
            def = N("tick", "Every tick", "Events", "event"); def.Outs = new[] { X, P("seconds", "number") }; def.Event = "tick";
            def = N("timer", "Timer", "Events", "event"); def.Outs = new[] { X }; def.Event = "timer"; S(def, "every", "number", 2.0, 0.1);
            def = N("state", "State", "States", "state"); def.Outs = new[] { X, P("time in", "number") };
            S(def, "loop", "true/false", true); S(def, "timer", "number", 0.0, 0); S(def, "flag", "text", "");
            def = N("enter", "Enter state", "States", "state"); def.Ins = new[] { X }; def.Outs = new[] { X, P("entered", "true/false") };
            S(def, "state", "text", ""); S(def, "timer", "number", 0.0, 0);
            def.Run = c => { bool ok = c.Brain.Enter(SkillsData.Text(c.Set("state")), c.Number("timer")); c.Out("entered", ok); return ""; };

            def = N("branch", "Branch", "Flow", "flow"); def.Ins = new[] { X, P("if", "true/false") }; def.Outs = new[] { P("true", "exec"), P("false", "exec") };
            def.Run = c => SkillsData.Truthy(c.In("if")) ? "true" : "false";
            def = N("sequence", "Sequence", "Flow", "flow"); def.Ins = new[] { X }; S(def, "steps", "number", 2.0, 1, 8);
            def.Pins = (n, g, p) => new[] { BuiltIn["sequence"].Ins, Numbered("then ", n, "steps") };
            def.Run = c => new SkillsStep { Loop = c.Outs().Length, LoopAt = i => "then " + (i + 1) };
            def = N("loop", "Loop", "Flow", "flow"); def.Ins = new[] { X, P("times", "number") }; def.Outs = new[] { P("body", "exec"), P("index", "number"), P("done", "exec") };
            S(def, "times", "number", 3.0, 0);
            def.Run = c => new SkillsStep { Loop = (int)Math.Max(0, Math.Floor(SkillsData.Zeroed(c.In("times")))), LoopAt = i => { c.Out("index", (double)i); return "body"; }, LoopDone = "done" };
            def = N("foreach", "For each", "Flow", "flow"); def.Ins = new[] { X, P("list", "list") };
            def.Outs = new[] { P("body", "exec"), P("item", "any"), P("index", "number"), P("done", "exec") };
            def.Run = c =>
            {
                List<object> items = new List<object>(c.In("list") as List<object> ?? new List<object>());
                return new SkillsStep { Loop = items.Count, LoopAt = i => { c.Out("item", items[i]); c.Out("index", (double)i); return "body"; }, LoopDone = "done" };
            };
            def = N("random", "Random", "Flow", "flow"); def.Ins = new[] { X }; S(def, "ways", "number", 2.0, 1, 8);
            def.Pins = (n, g, p) => new[] { BuiltIn["random"].Ins, Numbered("way ", n, "ways") };
            def.Run = c => "way " + (1 + (int)Math.Floor(c.Brain.Rand() * c.Outs().Length));
            def = N("wait", "Wait", "Flow", "flow"); def.Ins = new[] { X }; def.Outs = new[] { X }; S(def, "for", "number", 1.0, 0);
            def.Run = c =>
            {
                double until = c.Brain.Time + c.Number("for");
                SkillsBrain brain = c.Brain;
                return new SkillsStep { Until = until, Wait = () => brain.Time >= until ? "" : SkillsStep.Holding };
            };

            def = N("maths", "Maths", "Values", "value"); def.Ins = new[] { P("a", "number"), P("b", "number") }; def.Outs = new[] { P("", "number") };
            S(def, "op", "text", "+"); S(def, "a", "number", 0.0); S(def, "b", "number", 0.0);
            def.Value = (c, pin) =>
            {
                double a = SkillsData.Zeroed(c.In("a")), b = SkillsData.Zeroed(c.In("b"));
                switch (SkillsData.Text(c.Set("op")))
                {
                    case "+": return a + b;
                    case "-": return a - b;
                    case "x": return a * b;
                    case "/": return b != 0 ? a / b : 0.0;
                    case "min": return Math.Min(a, b);
                    case "max": return Math.Max(a, b);
                    default: return 0.0;
                }
            };
            def = N("compare", "Compare", "Values", "value"); def.Ins = new[] { P("a", "any"), P("b", "any") }; def.Outs = new[] { P("", "true/false") };
            S(def, "op", "text", "<"); S(def, "b", "number", 0.0);
            def.Value = (c, pin) => Compare(c.In("a"), c.In("b"), SkillsData.Text(c.Set("op")));
            def = N("and", "and", "Values", "value"); def.Ins = new[] { P("a", "true/false"), P("b", "true/false") }; def.Outs = new[] { P("", "true/false") };
            def.Value = (c, pin) => SkillsData.Truthy(c.In("a")) && SkillsData.Truthy(c.In("b"));
            def = N("or", "or", "Values", "value"); def.Ins = new[] { P("a", "true/false"), P("b", "true/false") }; def.Outs = new[] { P("", "true/false") };
            def.Value = (c, pin) => SkillsData.Truthy(c.In("a")) || SkillsData.Truthy(c.In("b"));
            def = N("not", "not", "Values", "value"); def.Ins = new[] { P("a", "true/false") }; def.Outs = new[] { P("", "true/false") };
            def.Value = (c, pin) => !SkillsData.Truthy(c.In("a"));
            def = N("rand", "Random in range", "Values", "value"); def.Ins = new[] { P("min", "number"), P("max", "number") }; def.Outs = new[] { P("", "number") };
            S(def, "min", "number", 0.0); S(def, "max", "number", 1.0); S(def, "whole", "true/false", false);
            def.Value = (c, pin) =>
            {
                double low = SkillsData.Zeroed(c.In("min")), high = SkillsData.Zeroed(c.In("max"));
                return SkillsData.Truthy(c.Set("whole")) ? Math.Floor(low + c.Brain.Rand() * (high - low + 1)) : low + c.Brain.Rand() * (high - low);
            };
            def = N("textval", "Text", "Values", "value"); def.Outs = new[] { P("", "text") }; S(def, "text", "text", "");
            def.Value = (c, pin) => SkillsData.Text(c.Set("text"));
            def = N("numval", "Number", "Values", "value"); def.Outs = new[] { P("", "number") }; S(def, "value", "number", 0.0);
            def.Value = (c, pin) => c.Number("value");

            def = N("get", "Get", "Variables", "var"); S(def, "var", "text", "");
            def.Pins = (n, g, p) => new[] { new string[0][], new[] { P("", VarType(g, n)) } };
            def.Value = (c, pin) => { object value; return c.Brain.Vars.TryGetValue(SkillsData.Text(c.Set("var")), out value) ? value : null; };
            def = N("set", "Set", "Variables", "var"); S(def, "var", "text", "");
            def.Pins = (n, g, p) => new[] { new[] { X, P("value", VarType(g, n)) }, new[] { X, P("", VarType(g, n)) } };
            def.Run = c => { object value = c.In("value"); c.Brain.SetVar(SkillsData.Text(c.Set("var")), value); c.Out("", value); return ""; };

            def = N("listadd", "Add", "Lists", "value"); def.Ins = new[] { X, P("list", "list"), P("item", "any") }; def.Outs = new[] { X, P("list", "list") };
            def.Run = c => { List<object> list = new List<object>(c.In("list") as List<object> ?? new List<object>()); list.Add(c.In("item")); c.Out("list", list); return ""; };
            def = N("listremove", "Remove", "Lists", "value"); def.Ins = new[] { X, P("list", "list"), P("item", "any") }; def.Outs = new[] { X, P("list", "list") };
            def.Run = c =>
            {
                string item = SkillsData.Shown(c.In("item"));
                List<object> list = new List<object>(c.In("list") as List<object> ?? new List<object>());
                list.RemoveAll(value => SkillsData.Shown(value) == item);
                c.Out("list", list);
                return "";
            };
            def = N("count", "Count", "Lists", "value"); def.Ins = new[] { P("list", "list") }; def.Outs = new[] { P("", "number") };
            def.Value = (c, pin) => { List<object> list = c.In("list") as List<object>; return (double)(list == null ? 0 : list.Count); };
            def = N("itemat", "Item at", "Lists", "value"); def.Ins = new[] { P("list", "list"), P("index", "number") }; def.Outs = new[] { P("", "any") };
            S(def, "index", "number", 0.0);
            def.Value = (c, pin) =>
            {
                List<object> list = c.In("list") as List<object>;
                double at = Math.Floor(SkillsData.Zeroed(c.In("index")));
                return list != null && at >= 0 && at < list.Count ? list[(int)at] : null;
            };

            def = N("fnin", "Inputs", "Functions", "function"); def.Pins = (n, g, p) => new[] { new string[0][], SkillsData.With(X, p == null ? new string[0][] : p.Ins) };
            def = N("fnout", "Outputs", "Functions", "function"); def.Pins = (n, g, p) => new[] { SkillsData.With(X, p == null ? new string[0][] : p.Outs), new string[0][] };
            def.Run = c => new SkillsStep { Back = true };
            def = N("callfn", "Call", "Functions", "function"); S(def, "fn", "text", "");
            def.Pins = (n, g, p) => { SkillsPage page = FunctionPage(g, n); return new[] { SkillsData.With(X, page == null ? new string[0][] : page.Ins), SkillsData.With(X, page == null ? new string[0][] : page.Outs) }; };
            def.Run = c => new SkillsStep { Call = FunctionPage(c.Brain.Graph, c.Node) };
        }

        // As Blueprinting's Compare: = and not = by how values show, the rest as numbers, or as text when both are text.
        internal static bool Compare(object a, object b, string op)
        {
            if (op == "=") return SkillsData.Shown(a) == SkillsData.Shown(b);
            if (op == "not =") return SkillsData.Shown(a) != SkillsData.Shown(b);
            int order;
            if (a is string && b is string) order = string.CompareOrdinal((string)a, (string)b);
            else
            {
                double x = SkillsData.Num(a), y = SkillsData.Num(b);
                if (double.IsNaN(x) || double.IsNaN(y)) return false;
                order = x.CompareTo(y);
            }
            return op == "<" ? order < 0 : op == ">" ? order > 0 : op == "<=" ? order <= 0 : op == ">=" && order >= 0;
        }
    }

    // A Blueprinting graph as it is saved.
    internal sealed class SkillsGraph
    {
        internal string Name = "", Kind = "";
        internal string[] Lesson;
        internal string Revision, SavedName;
        internal readonly Dictionary<string, string> VarTypes = new Dictionary<string, string>();
        internal readonly Dictionary<string, object> VarValues = new Dictionary<string, object>();
        internal readonly List<SkillsPage> Pages = new List<SkillsPage>();
        internal SkillsCatalog Catalog;

        // A chain back into itself with no Wait, which would spin until the 400 a tick cap: null, or "no-wait-loop" with
        // the page and the nodes round it. With every Wait taken out, any exec loop left has none.
        internal static string WaitlessLoop(SkillsGraph graph)
        {
            foreach (SkillsPage page in graph.Pages)
            {
                Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
                Dictionary<int, string> types = new Dictionary<int, string>();
                foreach (SkillsNode node in page.Nodes)
                {
                    types[node.Id] = node.Type;
                    List<int> to = next[node.Id] = new List<int>();
                    SkillsDef def = graph.Catalog.Find(node.Type);
                    if (def == null) continue;
                    foreach (string[] pin in PinsOf(def, node, graph, page)[1])
                    {
                        if (pin[1] != "exec") continue;
                        int at = page.Next(node.Id, pin[0]);
                        if (at >= 0) to.Add(at);
                    }
                }
                Dictionary<int, int> state = new Dictionary<int, int>();
                List<int> path = new List<int>();
                foreach (SkillsNode start in page.Nodes)
                {
                    string loop = Round(start.Id, next, types, state, path);
                    if (loop != null) return "no-wait-loop: page " + page.Name + ": " + loop;
                }
            }
            return null;
        }

        private static string Round(int id, Dictionary<int, List<int>> next, Dictionary<int, string> types, Dictionary<int, int> state, List<int> path)
        {
            int seen;
            state.TryGetValue(id, out seen);
            if (seen == 2 || types[id] == "wait") return null;
            if (seen == 1)
            {
                List<int> round = path.GetRange(path.IndexOf(id), path.Count - path.IndexOf(id));
                round.Add(id);
                return string.Join(" > ", round.ConvertAll(n => n + " " + types[n]).ToArray());
            }
            state[id] = 1;
            path.Add(id);
            List<int> to;
            if (next.TryGetValue(id, out to))
                foreach (int n in to)
                {
                    string loop = Round(n, next, types, state, path);
                    if (loop != null) return loop;
                }
            path.RemoveAt(path.Count - 1);
            state[id] = 2;
            return null;
        }

        // The graph, or null with the reason. Never throws: a bad graph is a refusal.
        internal static SkillsGraph Load(string json, SkillsCatalog catalog, out string refused)
        {
            try { return Loaded(json, catalog, out refused); }
            catch (Exception caught) { refused = "unreadable: " + caught.GetType().Name; return null; }
        }

        private static SkillsGraph Loaded(string json, SkillsCatalog catalog, out string refused)
        {
            SkillsRules rules = catalog.Rules;
            Dictionary<string, object> read = SkillsData.Read(json, rules.GraphMost, out refused);
            if (read == null) { refused = "unreadable: " + refused; return null; }
            string stranger = SkillsData.Stranger(read, "name", "kind", "vars", "events", "pages", "hidden", "lesson");
            if (stranger != null) { refused = "unknown-key: " + stranger; return null; }
            SkillsGraph graph = new SkillsGraph { Catalog = catalog, Name = SkillsData.Text(SkillsData.Field(read, "name")), Kind = SkillsData.Text(SkillsData.Field(read, "kind")) };
            if (read.ContainsKey("lesson"))
            {
                var lesson = SkillsData.Fields(read["lesson"]);
                var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                graph.Lesson = new string[3];
                string[] fields = { "start", "success", "failure" };
                if (lesson == null || SkillsData.Stranger(lesson, fields) != null)
                { refused = "bad-lesson: expected start, success and failure"; return null; }
                for (int i = 0; i < fields.Length; i++)
                {
                    string label = SkillsData.Text(SkillsData.Field(lesson, fields[i]));
                    if (!System.Text.RegularExpressions.Regex.IsMatch(label, @"\A(?:word:)?[a-zA-Z0-9_-]{1,40}\z") ||
                        !labels.Add(label) || (i > 0 && label.StartsWith("word:", StringComparison.Ordinal) != graph.Lesson[0].StartsWith("word:", StringComparison.Ordinal)))
                    { refused = "bad-lesson: use three distinct detector labels or three word: labels"; return null; }
                    graph.Lesson[i] = label;
                }
            }
            List<object[]> vars = new List<object[]>();
            foreach (object item in SkillsData.Items(SkillsData.Field(read, "vars")))
            {
                Dictionary<string, object> v = SkillsData.Fields(item);
                string name = SkillsData.Text(SkillsData.Field(v, "name")), type = Upgraded(SkillsData.Text(SkillsData.Field(v, "type")));
                if (name.Length == 0) { refused = "bad-var: no name"; return null; }
                graph.VarTypes[name] = type;
                vars.Add(new[] { name, type, SkillsData.Plain(SkillsData.Field(v, "value")) });
            }
            foreach (object item in SkillsData.Items(SkillsData.Field(read, "pages")))
            {
                Dictionary<string, object> fields = SkillsData.Fields(item);
                if (fields == null) { refused = "bad-page: not an object"; return null; }
                stranger = SkillsData.Stranger(fields, "kind", "name", "nodes", "wires", "ins", "outs", "io", "hidden");
                if (stranger != null) { refused = "unknown-key: " + stranger; return null; }
                string kind = SkillsData.Text(SkillsData.Field(fields, "kind"));
                SkillsPage page = ReadPage(fields, kind.Length == 0 ? "state" : kind, SkillsData.Text(SkillsData.Field(fields, "name")), out refused);
                if (page == null) return null;
                Dictionary<string, object> io = SkillsData.Fields(SkillsData.Field(fields, "io")) ?? fields;
                string[][] ins = SkillsData.PinList(SkillsData.Field(io, "ins")), outs = SkillsData.PinList(SkillsData.Field(io, "outs"));
                if (ins == null || outs == null) { refused = "bad-pins: page " + page.Name; return null; }
                foreach (string[] pin in ins) pin[1] = Upgraded(pin[1]);
                foreach (string[] pin in outs) pin[1] = Upgraded(pin[1]);
                page.Ins = ins; page.Outs = outs;
                graph.Pages.Add(page);
            }
            foreach (SkillsPage page in graph.Pages)
            {
                if (page.Kind != "state" && page.Kind != "function") { refused = "bad-page: " + page.Name + " is a " + page.Kind; return null; }
                foreach (SkillsNode node in page.Nodes)
                {
                    string where;
                    if (rules.Elsewhere.TryGetValue(node.Type, out where)) { refused = "elsewhere: needs " + where + ": page " + page.Name + " node " + node.Id + " " + node.Type; return null; }
                    if (catalog.Find(node.Type) == null) { refused = "unknown-node: page " + page.Name + " node " + node.Id + " " + node.Type; return null; }
                    if (node.Type == "callfn" && SkillsNodes.FunctionPage(graph, node) == null) { refused = "no-function: page " + page.Name + " node " + node.Id; return null; }
                }
                foreach (string[][] pins in new[] { page.Ins, page.Outs })
                    foreach (string[] pin in pins) if (!rules.Known(pin[1])) { refused = "unknown-type: page " + page.Name + " pin " + pin[0] + " " + pin[1]; return null; }
                UpgradeWires(page);
                refused = CheckWires(page, graph, catalog);
                if (refused != null) return null;
            }
            foreach (object[] v in vars)
            {
                string name = (string)v[0], type = (string)v[1];
                if (!rules.Types.ContainsKey(type)) { refused = "unknown-type: variable " + name + " " + type; return null; }
                graph.VarValues[name] = rules.As(type, v[2]) ?? Blank(type);
            }
            return graph;
        }

        private static string Upgraded(string type) { return type == "yes/no" ? "true/false" : type; }

        // Old graphs said yes / no: a Branch's ways out read as true / false, the same as Blueprinting turns them over.
        private static void UpgradeWires(SkillsPage page)
        {
            foreach (SkillsWire wire in page.Wires)
            {
                SkillsNode from = page.Node(wire.From);
                if (from != null && from.Type == "branch" && (wire.FromPin == "yes" || wire.FromPin == "no")) wire.FromPin = wire.FromPin == "yes" ? "true" : "false";
            }
            page.Index();
        }

        internal static object Blank(string type)
        {
            switch (type)
            {
                case "number": return 0.0;
                case "true/false": return false;
                case "text": return "";
                case "list": return new List<object>();
                default: return null;
            }
        }

        internal static SkillsPage ReadPage(Dictionary<string, object> fields, string kind, string name, out string refused)
        {
            refused = null;
            SkillsPage page = new SkillsPage { Kind = kind, Name = name };
            HashSet<int> ids = new HashSet<int>();
            foreach (object item in SkillsData.Items(SkillsData.Field(fields, "nodes")))
            {
                Dictionary<string, object> node = SkillsData.Fields(item);
                if (node == null) { refused = "bad-node: page " + name; return null; }
                string stranger = SkillsData.Stranger(node, "id", "type", "x", "y", "set", "capture", "logFolded");
                if (stranger != null) { refused = "unknown-key: " + stranger; return null; }
                double id = SkillsData.Num(SkillsData.Field(node, "id"));
                if (!(node.ContainsKey("id") && id >= 0 && id <= int.MaxValue && id == Math.Floor(id)) || !ids.Add((int)id)) { refused = "bad-id: page " + name; return null; }
                SkillsNode made = new SkillsNode { Id = (int)id, Type = SkillsData.Text(SkillsData.Field(node, "type")) };
                Dictionary<string, object> set = SkillsData.Fields(SkillsData.Field(node, "set"));
                if (set != null) foreach (KeyValuePair<string, object> row in set)
                    {
                        if (row.Value is Dictionary<string, object>) { refused = "bad-setting: node " + made.Id; return null; }
                        made.Set[row.Key] = SkillsData.Plain(row.Value);
                    }
                page.Nodes.Add(made);
            }
            foreach (object item in SkillsData.Items(SkillsData.Field(fields, "wires")))
            {
                Dictionary<string, object> wire = SkillsData.Fields(item);
                object[] from = SkillsData.Field(wire, "from") as object[], to = SkillsData.Field(wire, "to") as object[];
                if (from == null || to == null || from.Length != 2 || to.Length != 2 || !(from[1] is string) || !(to[1] is string) || SkillsData.Stranger(wire, "from", "to") != null)
                { refused = "bad-wire: page " + name; return null; }
                page.Wires.Add(new SkillsWire { From = (int)SkillsData.Zeroed(from[0]), FromPin = (string)from[1], To = (int)SkillsData.Zeroed(to[0]), ToPin = (string)to[1] });
            }
            page.Index();
            return page;
        }

        // Every wire joins real pins of a type that fits, exec only to exec.
        internal static string CheckWires(SkillsPage page, SkillsGraph graph, SkillsCatalog catalog)
        {
            foreach (SkillsWire wire in page.Wires)
            {
                SkillsNode from = page.Node(wire.From), to = page.Node(wire.To);
                string where = "page " + page.Name + " wire " + wire.From + "." + wire.FromPin + " to " + wire.To + "." + wire.ToPin;
                if (from == null || to == null) return "missing-node: " + where;
                SkillsDef fromDef = catalog.Find(from.Type), toDef = catalog.Find(to.Type);
                if (fromDef == null || toDef == null) return "unknown-node: " + where;
                string[] outPin = SkillsData.Pin(PinsOf(fromDef, from, graph, page)[1], wire.FromPin), inPin = SkillsData.Pin(PinsOf(toDef, to, graph, page)[0], wire.ToPin);
                if (outPin == null || inPin == null) return "missing-pin: " + where;
                if (!SkillsData.Fits(outPin[1], inPin[1])) return "type-mismatch: " + where;
            }
            return null;
        }

        internal static string[][][] PinsOf(SkillsDef def, SkillsNode node, SkillsGraph graph, SkillsPage page)
        {
            return def.Pins != null ? def.Pins(node, graph, page) : new[] { def.Ins, def.Outs };
        }
    }

    // A graph running: the same rules as Blueprinting's runs, states, waits, loops and calls. Host is whatever its hooks
    // read and act through; Memo holds what they worked out this tick.
    internal sealed class SkillsBrain
    {
        internal const int RunMost = 400, Deepest = 64, LogMost = 50;
        internal readonly SkillsGraph Graph;
        internal readonly object Host;
        internal Func<bool> LessonReady;
        internal Func<SkillsRun, string, bool> LessonWaiting;
        internal Func<SkillsNode, Dictionary<string, object>, object> LessonTarget;
        // The graph clock owns goals. A return to the same text starts a new objective too.
        internal long ObjectiveVersion;
        internal double ObjectiveAt = double.NegativeInfinity;
        internal Action ObjectiveChanged, ActivityEnded;
        internal readonly Dictionary<string, object> Memo = new Dictionary<string, object>();
        // What a host's hooks keep for this brain across ticks: where a label was last seen, her objectives.
        internal readonly Dictionary<string, object> Kept = new Dictionary<string, object>();
        internal double Time;
        internal string State;
        private double stateAt, stateTimer, restarted = double.NaN;
        private long stateObjective;
        internal readonly Dictionary<string, object> Vars = new Dictionary<string, object>();
        private List<SkillsRun> runs = new List<SkillsRun>();
        private readonly Dictionary<long, Dictionary<string, object>> lastOut = new Dictionary<long, Dictionary<string, object>>();
        private readonly HashSet<long> edges = new HashSet<long>();
        private readonly Dictionary<long, double> timers = new Dictionary<long, double>();
        private bool started;
        private long seed;
        // The states a higher one broke into, newest last: when it ends, the one it broke into goes on.
        private readonly List<string> brokenInto = new List<string>();
        internal volatile bool Stopped;
        internal bool Suspended;
        internal int LastNode;
        internal string LastType, LastCue, LastInput, Outcome;
        internal int CueCount, Sent, RefusedCount;

        // Only between ticks. A delayed input from before the pause is no longer justified.
        internal void Suspend()
        {
            if (!Suspended && ActivityEnded != null) ActivityEnded();
            Suspended = true;
            runs.Clear();
            lastOut.Clear();
            Memo.Clear();
        }
        // Why the guard holds this graph, or null while it runs.
        internal string Paused;
        internal readonly List<string> Log = new List<string>();
        // Each node as a run reaches it and each event as it fires, as tick:id:type, while a check watches.
        internal List<string> Trace;
        internal Action<string> Reached, TrialAct;
        internal Action<SkillsNode, Dictionary<string, object>> Noticed;
        internal volatile string Match;
        // Index the immutable graph once. Keep page and node order within each phase.
        private readonly List<KeyValuePair<SkillsPage, SkillsNode>> starts = new List<KeyValuePair<SkillsPage, SkillsNode>>();
        private readonly List<KeyValuePair<SkillsPage, SkillsNode>> ticks = new List<KeyValuePair<SkillsPage, SkillsNode>>();
        private readonly List<KeyValuePair<SkillsPage, SkillsNode>> timed = new List<KeyValuePair<SkillsPage, SkillsNode>>();
        private readonly List<KeyValuePair<SkillsPage, SkillsNode>> senses = new List<KeyValuePair<SkillsPage, SkillsNode>>();
        internal int Ticks;

        internal SkillsBrain(SkillsGraph graph, object host, int seed)
        {
            Graph = graph;
            Host = host;
            this.seed = 1 + Math.Abs((long)seed * 7919) % 2147483646;
            foreach (KeyValuePair<string, object> v in graph.VarValues) Vars[v.Key] = Copy(v.Value);
            foreach (SkillsPage page in graph.Pages)
                foreach (SkillsNode node in page.Nodes)
                {
                    SkillsDef def = graph.Catalog.Find(node.Type);
                    var entry = new KeyValuePair<SkillsPage, SkillsNode>(page, node);
                    if (def.Event == "start") starts.Add(entry);
                    if (def.Event == "tick") ticks.Add(entry);
                    if (def.Event == "timer") timed.Add(entry);
                    if (def.Hook != null && def.Kind == "event") senses.Add(entry);
                }
        }

        private static object Copy(object value)
        {
            List<object> list = value as List<object>;
            if (list != null) return new List<object>(list.ConvertAll(Copy));
            double[] numbers = value as double[];
            return numbers != null ? numbers.Clone() : value;
        }

        internal double Rand() { seed = seed * 16807 % 2147483647; return (seed - 1) / 2147483646.0; }
        internal void SetVar(string name, object value) { if (Vars.ContainsKey(name)) Vars[name] = value; }
        internal int Running { get { return Stopped ? 0 : runs.Count; } }

        internal string[][][] PinsOf(SkillsNode node, SkillsPage page) { return SkillsGraph.PinsOf(Graph.Catalog.Find(node.Type), node, Graph, page); }

        private SkillsContext Context(SkillsRun run, SkillsPage page, SkillsNode node, int depth)
        {
            return new SkillsContext { Brain = this, Run = run, Page = page, Node = node, Def = Graph.Catalog.Find(node.Type), Depth = depth };
        }

        internal object ValueOf(SkillsRun run, SkillsPage page, int id, string pin, int depth)
        {
            if (depth > Deepest) return null;
            SkillsNode node = page.Node(id);
            if (node == null) return null;
            SkillsDef def = Graph.Catalog.Find(node.Type);
            if (def.Value != null) { try { return def.Value(Context(run, page, node, depth), pin); } catch (Exception) { return null; } }
            Dictionary<string, object> outs;
            object value;
            if (!(run != null && run.Out.TryGetValue(page.Key(id), out outs)) && !lastOut.TryGetValue(page.Key(id), out outs)) return null;
            if (!outs.TryGetValue(pin, out value)) return null;
            SkillsHook hook;
            if (def.Hook != null && Graph.Catalog.Rules.Hooks.TryGetValue(def.Hook, out hook) && hook.ReadCurrent != null)
                return hook.ReadCurrent(Context(run, page, node, depth), pin, value);
            return value;
        }

        internal void Put(SkillsRun run, SkillsPage page, int id, string pin, object value)
        {
            long key = page.Key(id);
            Dictionary<string, object> outs, made = new Dictionary<string, object>();
            if (run != null && run.Out.TryGetValue(key, out outs)) foreach (KeyValuePair<string, object> kept in outs) made[kept.Key] = kept.Value;
            made[pin] = value;
            if (run != null) run.Out[key] = made;
            lastOut[key] = made;
        }

        private SkillsRun Start(SkillsPage page, int id, string pin, Dictionary<string, object> outs, string state)
        {
            SkillsRun run = new SkillsRun { Page = page, At = page.Next(id, pin), Cur = id, State = state };
            if (LessonTarget != null) run.LessonTarget = LessonTarget(page.Node(id), outs);
            if (outs != null) run.Out[page.Key(id)] = outs;
            if (run.At >= 0) runs.Add(run);
            return run;
        }

        // One node of a run; false once the run has ended or is waiting.
        private bool Step(SkillsRun run)
        {
            // An unrelated goal change cancels an old continuation, including
            // its waiting callback. Returning to identical words is a new task.
            if (!run.Objective.HasValue) run.Objective = ObjectiveVersion;
            if (run.Objective.Value != ObjectiveVersion)
            {
                run.Done = true;
                Note("Goal changed. Dropped an earlier branch.");
                return false;
            }
            if (run.RouteCurrent != null && !run.RouteCurrent())
            {
                run.Done = true;
                return false;
            }
            if (run.Wait != null)
            {
                string pin = run.Wait();
                if (ReferenceEquals(pin, SkillsStep.Holding)) return false;
                run.Wait = null; run.Until = double.NaN;
                return Follow(run, pin);
            }
            if (run.At < 0) return Ended(run);
            SkillsNode node = run.Page.Node(run.At);
            if (node == null) { run.At = -1; return Ended(run); }
            // A state is an independent run and may loop. It cannot
            // inherit a single-gesture selection from the branch entering it.
            if (run.RoutePick != null && node.Type == "enter")
            {
                Note("Choose route needs a direct action. Cannot enter a state here.");
                run.Done = true;
                return false;
            }
            SkillsDef def = Graph.Catalog.Find(node.Type);
            if (LessonWaiting != null && LessonWaiting(run, def.Hook)) return false;
            Record(node);
            object result;
            try { result = def.Run != null ? def.Run(Context(run, run.Page, node, 0)) : ""; }
            catch (Exception caught) { Note(def.Title + ": " + caught.Message); result = null; }
            if (Stopped) { run.Done = true; return false; }
            SkillsStep step = result as SkillsStep;
            if (step != null)
            {
                if (step.Wait != null) { run.Cur = node.Id; run.Wait = step.Wait; run.Until = step.Until; return false; }
                if (step.Loop >= 0) { run.Loops.Add(new SkillsLoop { Id = node.Id, Page = run.Page, N = step.Loop, At = step.LoopAt, Done = step.LoopDone }); return LoopOn(run); }
                if (step.Back) return CallBack(run, node);
                run.Cur = node.Id;
                return step.Call != null ? CallIn(run, node, step.Call) : Follow(run, "");
            }
            run.Cur = node.Id;
            return Follow(run, result as string);
        }

        private void Note(string line) { SkillsData.Keep(Log, line, LogMost); }

        // A hook that turned its act down itself, logged as the guard's refusals are.
        internal void Refused(string hook, string why)
        {
            if (TrialAct != null && why == "refused: no job runs it") TrialAct(hook);
            else Note("refused " + hook + ": " + why);
        }

        private bool Follow(SkillsRun run, string pin)
        {
            if (pin == null) { run.At = -1; return Ended(run); }
            run.At = run.Page.Next(run.Cur, pin);
            return run.At < 0 ? Ended(run) : true;
        }

        // The end of a chain: back into the loop it is inside, or the run is over.
        private bool Ended(SkillsRun run)
        {
            SkillsLoop top = run.Loops.Count > 0 ? run.Loops[run.Loops.Count - 1] : null;
            if (top != null && top.Page == run.Page) { top.I++; return LoopOn(run); }
            run.Done = true;
            return false;
        }

        private bool LoopOn(SkillsRun run)
        {
            SkillsLoop top = run.Loops[run.Loops.Count - 1];
            run.Cur = top.Id;
            if (top.I < top.N) { string pin = top.At(top.I); run.At = run.Page.Next(top.Id, pin); return run.At < 0 ? Ended(run) : true; }
            run.Loops.RemoveAt(run.Loops.Count - 1);
            return top.Done != null ? Follow(run, top.Done) : Ended(run);
        }

        private bool CallIn(SkillsRun run, SkillsNode node, SkillsPage page)
        {
            SkillsNode inputs = page.Nodes.Find(n => n.Type == "fnin");
            if (inputs == null) return Follow(run, "");
            SkillsContext context = Context(run, run.Page, node, 0);
            Dictionary<string, object> values = new Dictionary<string, object>();
            foreach (string[] pin in page.Ins) values[pin[0]] = context.In(pin[0]);
            run.Calls.Add(new SkillsCall { Page = run.Page, Id = node.Id, Out = run.Out, Loops = run.Loops });
            run.Page = page;
            run.Out = new Dictionary<long, Dictionary<string, object>> { { page.Key(inputs.Id), values } };
            run.Loops = new List<SkillsLoop>();
            run.Cur = inputs.Id;
            lastOut[page.Key(inputs.Id)] = values;
            return Follow(run, "");
        }

        private bool CallBack(SkillsRun run, SkillsNode node)
        {
            SkillsContext context = Context(run, run.Page, node, 0);
            Dictionary<string, object> values = new Dictionary<string, object>();
            foreach (string[] pin in run.Page.Outs) values[pin[0]] = context.In(pin[0]);
            if (run.Calls.Count == 0) { run.Done = true; return false; }
            SkillsCall back = run.Calls[run.Calls.Count - 1];
            run.Calls.RemoveAt(run.Calls.Count - 1);
            run.Page = back.Page; run.Out = back.Out; run.Loops = back.Loops;
            run.Out[back.Page.Key(back.Id)] = values;
            lastOut[back.Page.Key(back.Id)] = values;
            run.Cur = back.Id;
            return Follow(run, "");
        }

        private List<SkillsPage> States() { return Graph.Pages.FindAll(page => page.Kind == "state"); }

        // A higher state (earlier in the list) or the same takes over; back to the normal (last) one on its timer or flag.
        internal bool Enter(string name, double timer)
        {
            List<SkillsPage> list = States();
            int at = list.FindIndex(page => page.Name == name), now = list.FindIndex(page => page.Name == State);
            if (at < 0 || now >= 0 && at > now) return false;
            if (now >= 0 && at < now) { brokenInto.Remove(State); brokenInto.Add(State); }
            SwitchTo(list[at], timer, true);
            return true;
        }

        private void SwitchTo(SkillsPage page, double timer, bool selected = false)
        {
            foreach (SkillsRun run in runs) if (run.State != null) run.Done = true;
            runs = runs.FindAll(run => run.State == null);
            State = page == null ? null : page.Name;
            stateAt = Time;
            stateObjective = ObjectiveVersion;
            SkillsNode head = page == null ? null : page.Nodes.Find(n => n.Type == "state");
            object set;
            stateTimer = timer > 0 ? timer : head != null && head.Set.TryGetValue("timer", out set) ? SkillsData.Zeroed(set) : 0;
            if (head != null)
            {
                SkillsRun run = Start(page, head.Id, "", new Dictionary<string, object> { { "time in", 0.0 } }, page.Name);
                // An explicit entry or hand-back belongs to the goal which
                // selected it. The default state can start after initial setup.
                if (selected) run.Objective = stateObjective;
            }
            restarted = Time;
        }

        private void StateTick()
        {
            List<SkillsPage> list = States();
            if (list.Count == 0) return;
            SkillsPage page = list.Find(p => p.Name == State), normal = list[list.Count - 1];
            if (page == null || page != normal && stateObjective != ObjectiveVersion)
            {
                // A looping interrupt must not start another run on behalf of
                // the old objective. Re-evaluate the graph's normal state.
                brokenInto.Clear();
                SwitchTo(normal, 0);
                return;
            }
            SkillsNode head = page.Nodes.Find(n => n.Type == "state");
            if (head != null) lastOut[page.Key(head.Id)] = new Dictionary<string, object> { { "time in", Time - stateAt } };
            object flag, loop;
            if (page != normal)
            {
                string name = head != null && head.Set.TryGetValue("flag", out flag) ? SkillsData.Text(flag) : "";
                object value;
                if (stateTimer > 0 && Time - stateAt >= stateTimer || name.Length > 0 && !(Vars.TryGetValue(name, out value) && SkillsData.Truthy(value)))
                {
                    SkillsPage back = HandBack(list, page);
                    SwitchTo(back ?? normal, 0, back != null);
                    return;
                }
            }
            // A loop starts again once its run has ended, at most once a tick.
            bool looping = head == null || !head.Set.TryGetValue("loop", out loop) || !(loop is bool) || (bool)loop;
            if (head != null && looping && !runs.Exists(run => run.State == page.Name) && restarted != Time)
            {
                SkillsRun run = Start(page, head.Id, "", null, page.Name);
                if (page != normal) run.Objective = stateObjective;
                restarted = Time;
            }
        }

        // The state an ending interrupt broke into, when it is still below the one ending; else none.
        private SkillsPage HandBack(List<SkillsPage> list, SkillsPage ending)
        {
            int from = list.IndexOf(ending);
            while (brokenInto.Count > 0)
            {
                string name = brokenInto[brokenInto.Count - 1];
                brokenInto.RemoveAt(brokenInto.Count - 1);
                SkillsPage back = list.Find(p => p.Name == name);
                if (back != null && list.IndexOf(back) > from) return back;
            }
            return null;
        }

        private void Fire(SkillsPage page, SkillsNode node, Dictionary<string, object> outs)
        {
            if (Graph.Catalog.Find(node.Type).Hook != null)
            {
                if (Noticed != null) Noticed(node, outs);
                LastCue = node.Type;
                CueCount++;
            }
            lastOut[page.Key(node.Id)] = outs;
            Record(node);
            SkillsRun run = Start(page, node.Id, "", outs, null);
            // A visual event already has evidence before its first step.
            if (Graph.Catalog.Find(node.Type).Hook != null) run.Objective = ObjectiveVersion;
        }

        private void Record(SkillsNode node)
        {
            LastNode = node.Id;
            LastType = node.Type;
            if (Reached != null) Reached(node.Type);
            if (Trace != null) Trace.Add(Ticks + ":" + node.Id + ":" + node.Type);
        }

        private void Senses()
        {
            foreach (var timer in timed)
            {
                double every = Math.Max(0.1, Context(null, timer.Key, timer.Value, 0).Number("every")), at;
                long key = timer.Key.Key(timer.Value.Id);
                if (!timers.TryGetValue(key, out at)) at = 0;
                if (Time - at >= every) { timers[key] = Time; Fire(timer.Key, timer.Value, new Dictionary<string, object>()); }
            }
            // A sense hook fires once as what it senses comes in and again only after it has gone, or once as it goes.
            foreach (var entry in senses)
            {
                SkillsPage page = entry.Key;
                SkillsNode node = entry.Value;
                SkillsDef def = Graph.Catalog.Find(node.Type);
                SkillsHook hook;
                if (!Graph.Catalog.Rules.Hooks.TryGetValue(def.Hook, out hook)) continue;
                Dictionary<string, object> sensed;
                try { sensed = hook.Sense(Context(null, page, node, 0)); }
                catch (Exception caught) { Note(def.Title + ": " + caught.Message); sensed = null; }
                long key = page.Key(node.Id);
                bool was = edges.Contains(key);
                if (sensed != null && !was) { edges.Add(key); if (!hook.FiresAsItGoes) Fire(page, node, sensed); }
                else if (sensed == null && was) { edges.Remove(key); if (hook.FiresAsItGoes) Fire(page, node, new Dictionary<string, object>()); }
            }
        }

        // An act hook with its pins and settings; a true / false answer goes out on its done pin when it has one.
        internal object Act(SkillsContext context)
        {
            SkillsHook hook = Graph.Catalog.Rules.Hooks[context.Def.Hook];
            string why = hook.Safe ? null : Ask(true);
            if (why != null)
            {
                Refused(hook.Name, why);
                if (why.StartsWith("stop", StringComparison.Ordinal)) Stop();
                else if (why.StartsWith("pause", StringComparison.Ordinal)) Paused = why;
                return null;
            }
            Dictionary<string, object> values = new Dictionary<string, object>();
            foreach (string[] pin in context.Def.Ins) if (pin[1] != "exec") values[pin[0]] = context.In(pin[0]);
            foreach (string[] row in context.Def.Settings) if (!values.ContainsKey(row[0])) values[row[0]] = context.Set(row[0]);
            object result = hook.Act(context, values);
            if (!(result is bool)) return result;
            if (SkillsData.Pin(context.Def.Outs, "done") != null) context.Out("done", result);
            return "";
        }

        // Ends every run; nothing runs again until a new brain is made. Safe from any thread: the ticking one clears the runs.
        internal void Stop()
        {
            if (!Stopped && ActivityEnded != null) ActivityEnded();
            Stopped = true;
        }

        private string Ask(bool acting)
        {
            Func<SkillsBrain, bool, string> guard = Graph.Catalog.Rules.Guard;
            if (guard == null) return null;
            try { return guard(this, acting); }
            catch (Exception caught) { return "stop: the guard failed, " + caught.Message; }
        }

        // A tick: senses, the state, then every run until it waits, at most 400 nodes a run so a loop with no wait can't hang.
        internal void Tick(double seconds)
        {
            if (Stopped || Suspended) { runs.Clear(); return; }
            string why = Ask(false);
            if (why != null && why.StartsWith("stop", StringComparison.Ordinal)) { Note(why); Stop(); runs.Clear(); return; }
            if (why != null && why.StartsWith("pause", StringComparison.Ordinal))
            {
                if (Paused == null || runs.Count > 0) Note(why + (runs.Count > 0 ? ", " + runs.Count + " runs dropped" : ""));
                Paused = why;
                runs.Clear();
                return;
            }
            if (Paused != null) { Note("going again"); Paused = null; }
            Time += seconds;
            Ticks++;
            Memo.Clear();
            if (!started)
            {
                started = true;
                foreach (var start in starts) Fire(start.Key, start.Value, new Dictionary<string, object>());
            }
            foreach (var tick in ticks) Fire(tick.Key, tick.Value, new Dictionary<string, object> { { "seconds", seconds } });
            Senses();
            StateTick();
            foreach (SkillsRun run in runs.ToArray())
            {
                int steps = 0;
                while (!run.Done && !Stopped && Paused == null && steps++ < RunMost && Step(run)) { }
                if (Stopped || Paused != null) break;
            }
            if (Stopped || Paused != null) runs.Clear();
            else runs.RemoveAll(run => run.Done);
        }
    }
}
