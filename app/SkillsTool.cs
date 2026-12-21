using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace CapriDesktop
{
    // Her brain's reflex tool in a game job: her nodes, this game's reflexes checked and saved, a dry run that never
    // acts, new nodes made of existing ones, and requests for code. All of it is data over the hooks, never code.
    internal static class SkillsTool
    {
        internal const string Name = "reflex";
        internal const int FilesMost = 200, NodesMost = 400, NameMost = 64, FileMost = 256 * 1024, ResultMost = 4096, LongResultMost = 16384;
        internal const double TrySeconds = 3;
        internal const string Off = "Instant reflex is off in Mainframe > GAMES.";
        internal const string Description = "Build reflexes: small node graphs that run on their own while you play, faster than you can think, like pressing a key the moment something shows up. " +
            "action nodes lists what you can build with in this game; list and read show the reflexes saved for it; write saves one, name and its graph JSON in text, after checking it; " +
            "try runs one for 3 seconds of game time without touching anything and tells you what it would do; node saves a new node made from existing ones, its JSON in text; " +
            "request asks for a sense or an action no node can do yet, its JSON in text. A refusal says why, so fix that and write again. " +
            "For a single-action reflex only, optional lesson has start, success and failure labels (three detector names or three word: tokens). It waits for the start and checks the result before retrying.";
        internal const string Schema = "{\"type\":\"object\",\"properties\":{\"action\":{\"type\":\"string\",\"description\":\"What to do\",\"enum\":[\"nodes\",\"list\",\"read\",\"write\",\"try\",\"node\",\"request\"]}," +
            "\"name\":{\"type\":\"string\",\"description\":\"The reflex, node or request name\"},\"text\":{\"type\":\"string\",\"description\":\"The graph, node or request JSON\"}},\"required\":[\"action\"]}";
        private static readonly object writing = new object();
        private static readonly Regex Plain = new Regex(@"^[\p{L}\p{N}][\p{L}\p{N} _\-()']*$");

        internal static string Do(string game, ToolArguments args)
        {
            string data = SkillsPaths.Data;
            if (string.IsNullOrEmpty(data)) return "Reflexes aren't set up here.";
            if (string.IsNullOrWhiteSpace(game)) return "Which game are these reflexes for? Open it first.";
            if (args == null) return "Say what to do: nodes, list, read, write, try, node or request.";
            try
            {
                switch (args.Action)
                {
                    case "nodes": return Cut(Catalog(data, game).Describe(), LongResultMost);
                    case "list": return List(data, game);
                    case "read": return Read(data, game, args.Name);
                    case "write": return Write(data, game, args.Name, args.Text);
                    case "try": return Try(data, game, args.Name, args.Text);
                    case "node": return Node(data, game, args.Name, args.Text);
                    case "request": return Request(data, game, args.Name, args.Text);
                    default: return "There's no reflex action called " + (args.Action ?? "nothing") + ". Use nodes, list, read, write, try, node or request.";
                }
            }
            catch (IOException) { return "Couldn't reach the reflex files. Try again."; }
            catch (UnauthorizedAccessException) { return "Couldn't reach the reflex files: no access to their folder."; }
        }

        // A name she gives: letters, digits, spaces and - _ ( ) ', 64 at most, no trailing dot or space, never a device.
        internal static string NameProblem(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "bad-name: give it a name";
            if (name.Length > NameMost) return "bad-name: " + NameMost + " characters at most";
            if (name != name.Trim() || name.EndsWith(".", StringComparison.Ordinal)) return "bad-name: no space or dot at either end";
            if (!Plain.IsMatch(name)) return "bad-name: letters, digits, spaces and - _ ( ) ' only";
            if (SkillsPaths.Device(name)) return "bad-name: " + name + " is a name Windows keeps for itself";
            return null;
        }

        // The shipped nodes unless a check brings its own.
        internal static SkillsCatalog Base;

        internal static SkillsCatalog Catalog(string data, string game, string leaving = null)
        {
            return SkillsScreen.Over(Base ?? SkillsScreen.Shipped(), leaving, SkillsPaths.SharedNodes(data), SkillsPaths.AppNodes(data, game));
        }

        private static string List(string data, string game)
        {
            string folder = SkillsPaths.AppGraphs(data, game);
            string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.graph.json") : new string[0];
            if (files.Length == 0) return "No reflexes saved for " + game + " yet.";
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            SkillsCatalog catalog = Catalog(data, game);
            StringBuilder lines = new StringBuilder("Reflexes for " + game + ":\n");
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - ".graph.json".Length);
                string refused = "too-big";
                SkillsGraph graph = new FileInfo(file).Length > catalog.Rules.FileMost ? null : SkillsGraph.Load(File.ReadAllText(file, Encoding.UTF8), catalog, out refused);
                if (graph != null) refused = Problem(graph);
                lines.Append(name + ": " + (graph == null ? 0 : graph.Pages.Sum(p => p.Nodes.Count)) + " nodes" + (refused == null ? "" : ", refused (" + refused + ")") + "\n");
                if (lines.Length > ResultMost) break;
            }
            return Cut(lines.ToString().TrimEnd(), ResultMost);
        }

        private static string Read(string data, string game, string name)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Couldn't read it: " + problem + ".";
            string file = Path.Combine(SkillsPaths.AppGraphs(data, game), name + ".graph.json");
            if (!File.Exists(file)) return "There's no reflex called " + name + " for " + game + ".";
            if (new FileInfo(file).Length > FileMost) return "Couldn't read it: too-big: " + (FileMost / 1024) + " KB at most.";
            return Cut(File.ReadAllText(file, Encoding.UTF8), LongResultMost);
        }

        // Checked against this game's catalog, then saved through a spare file so a half-written one never loads.
        private static string Write(string data, string game, string name, string json)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Not saved: " + problem + ".";
            string refused;
            SkillsGraph graph = Checked(data, game, json, out refused);
            if (graph == null) return "Not saved: " + refused + ".";
            string folder = SkillsPaths.AppGraphs(data, game), file = Path.Combine(folder, name + ".graph.json");
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.graph.json") >= FilesMost) return "Not saved: reflexes-full: " + FilesMost + " reflexes is the most for one game; change one instead.";
                Save(folder, file, json);
            }
            return "Saved reflex " + name + " for " + game + ". A job already running it keeps the one it started with; this one is used from its next start.";
        }

        // Runs a graph for 3 s of game time outside any job: the guard refuses every act, so it reports what it would do.
        private static string Try(string data, string game, string name, string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                string problem = NameProblem(name);
                if (problem != null) return "Couldn't try it: " + problem + ".";
                string file = Path.Combine(SkillsPaths.AppGraphs(data, game), name + ".graph.json");
                if (!File.Exists(file)) return "There's no reflex called " + name + " for " + game + ".";
                if (new FileInfo(file).Length > FileMost) return "Couldn't try it: too-big: " + (FileMost / 1024) + " KB at most.";
                json = File.ReadAllText(file, Encoding.UTF8);
            }
            string refused;
            SkillsGraph graph = Checked(data, game, json, out refused);
            if (graph == null) return "Couldn't try it: " + refused + ".";
            SkillsEyes eyes = SkillsJobs.EyesForApp(game);
            int rate = eyes != null ? eyes.Rate : SkillsRunner.Rate;
            SkillsBrain brain = new SkillsBrain(graph, eyes, 7);
            int ticks = (int)Math.Round(TrySeconds * rate);
            Dictionary<string, int> reached = new Dictionary<string, int>(), acts = new Dictionary<string, int>();
            List<string> other = new List<string>();
            // Count at dispatch. A single tick can exceed the log, and a trial needs no full trace.
            brain.Reached = type => { int n; reached.TryGetValue(type, out n); reached[type] = n + 1; };
            brain.TrialAct = hook => { int n; acts.TryGetValue(hook, out n); acts[hook] = n + 1; };
            for (int i = 0; i < ticks && !brain.Stopped; i++)
            {
                brain.Tick(1.0 / rate);
                foreach (string line in brain.Log)
                    if (other.Count < 8 && !other.Contains(line)) other.Add(line);
                brain.Log.Clear();
            }
            StringBuilder said = new StringBuilder("Tried it for " + TrySeconds + " s of game time at " + rate + " a second, " + (eyes == null ? "seeing nothing" : "seeing what the running job sees now") + ", acting on nothing. ");
            said.Append(brain.Stopped ? "It stopped itself. " : "");
            said.Append("Reached: " + (reached.Count == 0 ? "nothing" : string.Join(", ", reached.OrderByDescending(r => r.Value).Select(r => r.Key + " " + r.Value).ToArray())) + ". ");
            said.Append("Would act: " + (acts.Count == 0 ? "never" : string.Join(", ", acts.Select(a => a.Key + " " + a.Value + " times").ToArray())) + ". ");
            if (brain.Vars.Count > 0) said.Append("Vars at the end: " + string.Join(", ", brain.Vars.Select(v => v.Key + " = " + SkillsData.Shown(v.Value)).ToArray()) + ". ");
            if (other.Count > 0) said.Append("Its log: " + string.Join(" | ", other.Take(8).ToArray()) + ".");
            return Cut(said.ToString().Trim(), ResultMost);
        }

        // A node made from existing nodes and hooks, data only. A game's own is checked against that game's nodes; a shared
        // one against the shared nodes alone, and its name against every game's own, so no game's graphs break.
        private static string Node(string data, string game, string name, string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "Not saved: give the node's JSON in text.";
            if (Encoding.UTF8.GetByteCount(json) > FileMost) return "Not saved: too-big.";
            // Its type names it; "shared": true puts it with every game's nodes and is not part of the node.
            string type = name;
            bool shared = false;
            try
            {
                Dictionary<string, object> fields = new JavaScriptSerializer { MaxJsonLength = FileMost * 2 }.DeserializeObject(json) as Dictionary<string, object>;
                object value;
                if (fields != null && fields.TryGetValue("type", out value)) type = value as string;
                if (fields != null && fields.TryGetValue("shared", out value))
                {
                    shared = value is bool && (bool)value;
                    fields.Remove("shared");
                    json = new JavaScriptSerializer { MaxJsonLength = FileMost * 2 }.Serialize(fields);
                }
            }
            catch (Exception) { }
            string problem = NameProblem(type);
            if (problem != null) return "Not saved: " + problem + ".";
            string folder = shared ? SkillsPaths.SharedNodes(data) : SkillsPaths.AppNodes(data, game), file = Path.Combine(folder, type + ".node.json");
            // Changing a node of hers checks the new one against every other node, not against its old self.
            SkillsCatalog catalog = shared ? SkillsScreen.Over(Base ?? SkillsScreen.Shipped(), file, SkillsPaths.SharedNodes(data)) : Catalog(data, game, file);
            string taken = shared ? TakenBy(data, type) : null;
            if (taken != null) return "Not saved: repeated-name: " + taken + " has its own node called " + type + ".";
            SkillsCatalog with = catalog.With(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(type + ".node.json", json) });
            string refused = with.Refused.FirstOrDefault();
            if (refused != null) return "Not saved: " + refused.Substring(refused.IndexOf(": ", StringComparison.Ordinal) + 2) + ".";
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.node.json") >= FilesMost) return "Not saved: nodes-full: " + FilesMost + " nodes is the most here; change one instead.";
                Save(folder, file, json);
            }
            return "Saved node " + type + (shared ? " for every game" : " for " + game) + ". Reflexes can use it from now on.";
        }

        // A file for the planner to read: what's needed, in her words. Nothing is sent anywhere.
        private static string Request(string data, string game, string name, string json)
        {
            string problem = NameProblem(name);
            if (problem != null) return "Not asked: " + problem + ".";
            if (string.IsNullOrWhiteSpace(json)) return "Not asked: give the request's JSON in text, with need, ins, outs, game and seen.";
            if (Encoding.UTF8.GetByteCount(json) > FileMost) return "Not asked: too-big.";
            string refused = Catalog(data, game).CheckRequest(json);
            if (refused != null) return "Not asked: " + refused + ".";
            string folder = SkillsPaths.RequestFolder(data), file = Path.Combine(folder, SkillsPaths.Folder(game) + " - " + name + ".request.json");
            lock (writing)
            {
                if (!File.Exists(file) && Count(folder, "*.request.json") >= FilesMost) return "Not asked: requests-full: " + FilesMost + " requests are waiting already.";
                Save(folder, file, json);
            }
            return "Asked for " + name + ". It needs code, so it comes in a later build; until then, build with the nodes there are.";
        }

        // The graph if it loads against this game's catalog and passes the tool's own limits, or null with why.
        internal static SkillsGraph Checked(string data, string game, string json, out string refused)
        {
            return Checked(Catalog(data, game), json, out refused);
        }

        private static SkillsGraph Checked(SkillsCatalog catalog, string json, out string refused)
        {
            if (string.IsNullOrWhiteSpace(json)) { refused = "unreadable: give the graph's JSON in text"; return null; }
            if (Encoding.UTF8.GetByteCount(json) > catalog.Rules.FileMost) { refused = "too-big: " + (catalog.Rules.FileMost / 1024) + " KB at most"; return null; }
            SkillsGraph graph = SkillsGraph.Load(json, catalog, out refused);
            if (graph == null) return null;
            if (graph.Lesson != null) graph.Revision = SkillsLessons.Id(json);
            refused = Problem(graph);
            return refused == null ? graph : null;
        }

        // Take one snapshot at game start. A malformed save cannot turn a dry run into a live graph.
        internal static List<SkillsGraph> Saved(string data, string game)
        {
            List<SkillsGraph> graphs = new List<SkillsGraph>();
            if (string.IsNullOrWhiteSpace(data) || string.IsNullOrWhiteSpace(game)) return graphs;
            string folder = SkillsPaths.AppGraphs(data, game);
            if (!Directory.Exists(folder)) return graphs;
            string[] files = Directory.EnumerateFiles(folder, "*.graph.json").Take(FilesMost).ToArray();
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            if (files.Length == 0) return graphs;
            SkillsCatalog catalog = Catalog(data, game);
            foreach (string file in files)
            {
                try
                {
                    FileInfo info = new FileInfo(file);
                    if (info.Length > FileMost || (info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (NameProblem(info.Name.Substring(0, info.Name.Length - ".graph.json".Length)) != null) continue;
                    string refused;
                    SkillsGraph graph = Checked(catalog, File.ReadAllText(file, Encoding.UTF8), out refused);
                    if (graph != null) graphs.Add(graph);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return graphs;
        }

        private static string Problem(SkillsGraph graph)
        {
            int nodes = graph.Pages.Sum(p => p.Nodes.Count);
            if (nodes > NodesMost) return "too-many-nodes: " + nodes + ", " + NodesMost + " at most";
            if (graph.Lesson != null)
            {
                int hands = 0;
                bool trigger = false;
                foreach (SkillsNode node in graph.Pages.SelectMany(p => p.Nodes))
                {
                    string hook = graph.Catalog.Find(node.Type).Hook ?? "";
                    if (hook.StartsWith("hands.", StringComparison.Ordinal) && hook != "hands.letgo") hands++;
                    if (hook == "eyes.seen" && string.Equals(SkillsData.Text(SkillsData.Field(node.Set, "label")),
                        graph.Lesson[0], StringComparison.OrdinalIgnoreCase)) trigger = true;
                }
                if (!trigger || hands != 1) return "bad-lesson: use Seen with the start label and one hand action";
            }
            return SkillsGraph.WaitlessLoop(graph);
        }

        // The first game or app with its own node of this name, or null.
        private static string TakenBy(string data, string type)
        {
            string root = SkillsPaths.Root(data);
            if (!Directory.Exists(root)) return null;
            foreach (string app in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(app);
                if (string.Equals(name, SkillsPaths.Shared, StringComparison.OrdinalIgnoreCase) || string.Equals(name, SkillsPaths.Requests, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(Path.Combine(app, SkillsPaths.Shared, type + ".node.json"))) return name;
            }
            return null;
        }

        private static int Count(string folder, string pattern) { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern).Length : 0; }

        private static void Save(string folder, string file, string text)
        {
            Directory.CreateDirectory(folder);
            string spare = file + ".saving";
            File.WriteAllText(spare, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(spare, file, null);
            else File.Move(spare, file);
        }

        private static string Cut(string text, int most) { return text.Length <= most ? text : text.Substring(0, most - 20) + "\n... (cut short)"; }
    }
}
