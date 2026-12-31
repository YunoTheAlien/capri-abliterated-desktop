using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DesktopNeon
{
    // Her game hands as an MCP server over stdio: another AI looks at the game and moves through the
    // pilot's own checks, and every move, goal and lesson is kept in her play folder for her to learn from.
    internal sealed partial class OfflineGame
    {
        private TextWriter rpc;
        private DateTime pausedUntil;
        private const int McpWidth = 1152;

        // A response is an editable event graph, scoped to one MCP request.
        // It cannot grant a key or start a background job.
        private sealed class Response
        {
            internal string Key, Threat, Tactic, Expected;
            internal int Ms;
        }

        private Dictionary<string, object> interruptedCue;
        private long reflexUntil = -1;
        private Response attemptedResponse;
        private double beforeResponse;

        private static string ResponseNote(Dictionary<string, object> data, string field)
        {
            object raw;
            if (!data.TryGetValue(field, out raw) || !(raw is string) || string.IsNullOrWhiteSpace((string)raw) ||
                ((string)raw).Length > 160 || ((string)raw).Any(char.IsControl))
                throw new McpRefused("Give a short " + field + " for this report.");
            return ((string)raw).Trim();
        }

        private Response ReadResponse(object raw, Dictionary<string, object> stop)
        {
            var data = raw as Dictionary<string, object>;
            object source;
            if (data == null || data.Count != 4 || !data.TryGetValue("graph", out source) ||
                !(source is string) || ((string)source).Length > 8192 || stop == null || KeysForLink.Length == 0)
                throw new McpRefused("A response needs a monitored cue, a small graph and a permitted key.");
            string why;
            var graph = SkillsGraph.Load((string)source, SkillsScreen.Shipped(true), out why);
            Response response = ResponseMove(graph, stop);
            response.Threat = ResponseNote(data, "threat");
            response.Tactic = ResponseNote(data, "tactic");
            response.Expected = ResponseNote(data, "expected");
            return response;
        }

        private Response ResponseMove(SkillsGraph graph, Dictionary<string, object> stop)
        {
            if (graph == null || graph.Pages.Count != 1 || graph.Pages[0].Kind != "state" ||
                graph.Lesson != null || graph.VarTypes.Count != 0)
                throw new McpRefused("Use one plain response page.");
            var page = graph.Pages[0];
            var trigger = page.Nodes.FirstOrDefault(n => n.Type == "colour");
            var move = trigger == null ? null : page.Node(page.Next(trigger.Id, ""));
            if (page.Nodes.Count != 2 || page.Wires.Count != 1 || move == null || page.Wires[0].ToPin != "" ||
                move.Type != "press" && move.Type != "holdkey" || SkillsCue.StopOn(trigger.Set) == null ||
                !SameCue(trigger.Set, stop))
                throw new McpRefused("Connect the same Colour in area cue directly to one Press or Hold key.");
            object name, duration;
            if (!move.Set.TryGetValue("key", out name) || !(name is string) ||
                !KeysForLink.Contains(((string)name).ToLowerInvariant()) || move.Set.Count != (move.Type == "press" ? 1 : 2))
                throw new McpRefused("Use one permitted response key.");
            double seconds = .1;
            if (move.Type == "holdkey")
            {
                if (!move.Set.TryGetValue("for", out duration) ||
                    !(duration is double || duration is int || duration is decimal))
                    throw new McpRefused("Give the hold length in seconds.");
                seconds = Convert.ToDouble(duration);
            }
            if (!(seconds >= .05 && seconds <= 1)) throw new McpRefused("Use a response of 50 to 1000 ms.");
            return new Response { Key = ((string)name).ToLowerInvariant(), Ms = (int)Math.Round(1000 * seconds) };
        }

        private string Respond(Response response, SkillsCue cue, long until)
        {
            // The foreground caller owns all sends. The interrupted Input has
            // already released its holds and returned any borrowed pointer.
            Guard(true);
            if (job.Hands.Held != 0 || !SameScreen()) throw new McpRefused("Controls or view changed before response.", true);
            RequireGameScreen(ReadNow());
            LinkWatch watch = WatchCue(cue, true);
            watch.Check();
            Guard(true);
            if (!CurrentView(until, seenSize) || !SameScreen() || !KeysForLink.Contains(response.Key))
                throw new McpRefused("Response view expired or controls changed.", true);
            attemptedResponse = response;
            beforeResponse = cue.Share;
            Log("response-attempt", new { response.Key, response.Ms, response.Threat, response.Tactic, response.Expected,
                beforeResponse, verified = false });
            Input(null, null, response.Key, response.Ms, false, false, watch);
            return "Response attempted. Look again to compare the result. Outcome unknown.";
        }

        // Keep a stopped cue through failed reads, secondary studies and menus.
        // Only a fresh ordinary view of that cue can clear the interruption.
        private bool Reassess(Dictionary<string, object> stop, bool matched, bool current, double share, ref string observation)
        {
            if (interruptedCue != null && (stop == null || !SameCue(stop, interruptedCue)))
            {
                observation += " Another cue interrupted the task. Use a plain look to recheck it.";
                return false;
            }
            if (inspectOnReconnect) observation += ReconnectNote;
            observation += lastInterruption;
            if (!current) return false;
            if (matched) interruptedCue = stop;
            if (attemptedResponse != null)
            {
                var r = attemptedResponse;
                var comparison = new { r.Key, r.Ms, r.Threat, r.Tactic, r.Expected, beforeResponse, now = share, matched, verified = false };
                if (folder != null) Log("response-review", comparison);
                observation += " Prior response data " + json.Serialize(comparison) +
                    " Compare the expected result with the scene. Check for recovery or reinforcements. Change tactics if ineffective.";
                attemptedResponse = null;
            }
            if (matched)
            {
                observation += " Ordinary moves stopped. Reassess the cue before continuing.";
                return false;
            }
            interruptedCue = null;
            lastInterruption = null;
            unresolvedInput = false;
            if (!inspectOnReconnect) return true;
            inspectOnReconnect = false;
            observation += " Inspection only. Use another fresh look before input.";
            return false;
        }

        // Session notes from comparable sightings. Only compare a player's
        // or model's reports, never grant input or credit a win from them.
        private sealed class Sighting
        {
            internal string Area, Target, Source;
            internal int Count, Peak;
            internal int? Health;
            internal long At;
        }
        private readonly List<Sighting> sightings = new List<Sighting>();

        private object CompareSightings(Dictionary<string, object> args, long at)
        {
            string area = ResponseNote(args, "area");
            object count, hp;
            if (!args.TryGetValue("count", out count) || !(count is int) || (int)count < 0 ||
                args.ContainsKey("target") != args.ContainsKey("health"))
                throw new McpRefused("Give the visible count. Pair a trackable individual with its health percentage or omit both.");
            var now = new Sighting { Area = area, Count = (int)count, At = at };
            if (args.TryGetValue("health", out hp))
            {
                if (!(hp is int) || (int)hp < 0 || (int)hp > 100 || now.Count == 0)
                    throw new McpRefused("Check the visible target and its health percentage.");
                now.Target = ResponseNote(args, "target");
                now.Health = (int)hp;
            }
            if (args.ContainsKey("source")) now.Source = ResponseNote(args, "source");
            var prior = sightings.Find(s => s.Area == area);
            // A long gap or a different area starts a new comparison.
            if (prior != null) sightings.Remove(prior);
            if (prior != null && (at <= prior.At || at - prior.At > 300000)) prior = null;
            now.Peak = prior == null ? now.Count : Math.Max(now.Count, prior.Peak);
            sightings.Add(now);
            if (sightings.Count > 16) sightings.RemoveAt(0);
            int? change = prior == null ? (int?)null : now.Count - prior.Count;
            int? healthChange = prior == null || prior.Target != now.Target ? null : now.Health - prior.Health;
            var report = new { area, visible = now.Count, peakVisible = now.Peak, countChange = change,
                elapsedMs = prior == null ? (long?)null : at - prior.At, target = now.Target, health = now.Health,
                healthChange, sourceObservation = now.Source, previousSource = prior == null ? null : prior.Source,
                possibleHealing = healthChange.HasValue ? (bool?)(healthChange > 0) : null,
                moreVisible = change.HasValue ? (bool?)(change > 0) : null,
                cause = "unknown", verified = false,
                next = "Check line of sight, identity, returning groups and new arrivals near the source. Use the recent peak to prepare. Recheck the exit before exposure." };
            if (folder != null) Log("reported-threat", report);
            return McpText(json.Serialize(report));
        }

        private string lastInterruption;
        // The selected profile can outlive a process or a save. Restore only a
        // reason to inspect. No old instructions, targets, cue or input grant.
        private bool unresolvedInput, inspectOnReconnect;
        private const string ReconnectNote = " Prior input may have changed the game. Outcome unknown. " +
            "Check the active save, position and inventory before planning again. Discard old steps.";

        private static bool NeedsInspection(string path)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (file.Length > 32768) return true;
                    using (var reader = new StreamReader(file, Utf8))
                    {
                        var status = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 32768, RecursionLimit = 12 }
                            .Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
                        if (status == null) return true;
                        object bit, kind, detail, sent;
                        if (status.TryGetValue("unresolvedInput", out bit) && !false.Equals(bit)) return true;
                        // Read the previous log format as well.
                        if (!status.TryGetValue("kind", out kind) || !object.Equals(kind, "mcp-refused")) return false;
                        var refusal = status.TryGetValue("detail", out detail) ? detail as Dictionary<string, object> : null;
                        return refusal != null && refusal.TryGetValue("inputSent", out sent) && true.Equals(sent);
                    }
                }
            }
            catch (FileNotFoundException) { return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
            catch (ArgumentException) { return true; }
            catch (InvalidOperationException) { return true; }
        }

        private string RecordInterruption(string name, string message, bool stopCue, bool sent)
        {
            if (sent) unresolvedInput = true;
            if (!stopCue && !sent) return message;
            string advice = sent ? " Input was sent and may already have changed the game. Check the new scene and inventory before retrying." :
                " Recheck the cue and choose a response from current evidence.";
            lastInterruption = " Previous " + name + " interrupted or withheld. " + message + " Outcome unknown." + advice;
            return message + advice;
        }

        private sealed class McpRefused : Exception
        {
            internal readonly bool StopCue, Matched;
            internal McpRefused(string message, bool stopCue = false, bool matched = false) : base(message)
            {
                StopCue = stopCue;
                Matched = matched;
            }
        }

        internal static int Serve(string[] args)
        {
            // One pilot per desktop session: a connected AI and her own runs never share the game.
            bool owner;
            using (var lease = new Mutex(true, @"Local\DesktopNeon.OfflineGame", out owner))
            {
                if (!owner) { Console.Error.WriteLine("Another offline game session is active"); return 3; }
                var session = new OfflineGame();
                try { return session.ServeLines(args); }
                finally
                {
                    try
                    {
                        if (session.job != null) session.job.Stop("Game link closed");
                        session.StopEyes();
                        if (session.process != null) session.process.Dispose();
                    }
                    finally { lease.ReleaseMutex(); }
                }
            }
        }

        // A server launch command usable by any stdio MCP client. No client
        // registration command and no implicit game, even if only one is open.
        internal static string LinkCommand(string exe, string learning)
        {
            return "\"" + exe + "\" --game-mcp \"" + learning + "\"";
        }

        private string linkRoot;
        private GameLinkProfiles.Entry selected;
        private bool changedTools;
        private Size seenSize;
        private Point seenCursor;
        private Rectangle seenArea;
        private long viewUntil = -1;
        private Dictionary<string, object> viewStop;
        private string[] KeysForLink { get { return selected.Allowed; } }

        // A safe observation is good for one attempt only. A failed look,
        // rejected action or takeover cannot leave an older picture armed.
        private void NoteView(bool safe, Size size, long now, Dictionary<string, object> stop = null)
        {
            viewStop = safe ? stop : null;
            seenSize = size;
            viewUntil = safe ? now + 5000 : -1;
        }

        private long TakeView()
        {
            long until = viewUntil;
            viewUntil = reflexUntil = -1;
            viewStop = null;
            return until;
        }

        private bool CurrentView(long until, Size size)
        {
            return timer.ElapsedMilliseconds <= until && size == seenSize;
        }

        private bool SelectProfile(string id)
        {
            if (game != null || linkRoot == null) return false;
            var profile = GameLinkProfiles.Enabled(linkRoot, id);
            if (profile == null) return false;
            string target = Path.Combine(linkRoot, "sessions", profile.Id);
            if (!GameLinkProfiles.Local(target)) return false;
            Directory.CreateDirectory(target);
            string intent = Path.Combine(target, "intent.txt");
            foreach (string file in new[] { "intent.txt", "events.jsonl", "status.json", "stopkey.txt" })
                if (!GameLinkProfiles.Local(Path.Combine(target, file))) return false;
            string objective = File.Exists(intent) ? Short(File.ReadAllText(intent), 800) : "Play " + profile.Game + ".";
            unresolvedInput = inspectOnReconnect = NeedsInspection(Path.Combine(target, "status.json"));
            folder = target;
            game = profile.Game;
            selected = profile;
            GameNotes.Folder = FileAt("notes");
            goal = objective;
            skillFile = FileAt("skills-" + SkillsLessons.Id(game + "\n" + goal).Substring(0, 16) + ".jsonl");
            return true;
        }

        private bool Permitted()
        {
            return linkRoot != null && LinkAllowed(linkRoot) && (selected == null || GameLinkProfiles.Current(linkRoot, selected));
        }

        // The Brain toggle writes Preferences in the data root. The separate
        // personalSettings file is a different document and cannot grant or
        // revoke the link. Other layouts keep the nearest-file rule.
        internal static bool LinkAllowed(string playFolder)
        {
            string at = playFolder;
            int depth = 5;
            if (!string.IsNullOrEmpty(at) && string.Equals(Path.GetFileName(at), "learning", StringComparison.OrdinalIgnoreCase))
            {
                string games = Path.GetDirectoryName(at);
                string personal = string.IsNullOrEmpty(games) ? null : Path.GetDirectoryName(games);
                if (string.Equals(Path.GetFileName(games), "games", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetFileName(personal), Personalities.SettingsName, StringComparison.OrdinalIgnoreCase))
                {
                    at = Path.GetDirectoryName(personal);
                    depth = 0;
                }
            }
            for (int up = 0; up <= depth && !string.IsNullOrEmpty(at); up++, at = Path.GetDirectoryName(at))
            {
                string settings = Path.Combine(at, "settings.json");
                if (!File.Exists(settings)) continue;
                // Read without touching the settings file. Only a top-level boolean enables the link.
                try
                {
                    var reader = new System.Web.Script.Serialization.JavaScriptSerializer();
                    var values = reader.Deserialize<Dictionary<string, object>>(File.ReadAllText(settings));
                    object value;
                    return values != null && values.TryGetValue("GameLink", out value) && true.Equals(value);
                }
                catch (ArgumentException) { return false; }
                catch (InvalidOperationException) { return false; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
            return false;
        }

        private int ServeLines(string[] args)
        {
            if (args.Length != 2 && (args.Length != 4 || args[2] != "--profile")) return 2;
            string start = Path.GetFullPath(args[1]).TrimEnd('\\');
            if (!GameLinkProfiles.Local(start)) return 2;
            if (!LinkAllowed(start)) { Console.Error.WriteLine("Game link is off on the Brain page."); return 4; }
            mode = "play";
            run = "mcp-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
            if (!Path.GetFileName(start).Equals("learning", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("Copy a new Game link command from the Brain page. A game folder alone does not select a game.");
                return 2;
            }
            linkRoot = start;
            if (args.Length == 4 && !SelectProfile(args[3])) return 4;
            // The protocol owns standard output; her own log lines go to standard error.
            rpc = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            Console.SetOut(Console.Error);
            var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            string line;
            while ((line = input.ReadLine()) != null)
            {
                if (line.Trim().Length == 0) continue;
                Dictionary<string, object> message;
                try { message = json.Deserialize<Dictionary<string, object>>(line); }
                catch (ArgumentException) { TakeView(); detailTrial = null; Send(new { jsonrpc = "2.0", id = (object)null, error = new { code = -32700, message = "Parse error" } }); continue; }
                object id;
                if (message == null || !message.TryGetValue("id", out id) || id == null) continue;
                string method = message.ContainsKey("method") ? message["method"] as string : null;
                var parameters = message.ContainsKey("params") ? message["params"] as Dictionary<string, object> : null;
                if (!Permitted())
                {
                    Send(new { jsonrpc = "2.0", id, error = new { code = -32000, message = "Game link is off or game setup changed. Reconnect after review." } });
                    return 4;
                }
                object result = McpAnswer(method, parameters ?? new Dictionary<string, object>());
                if (result == null) Send(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found: " + method } });
                else Send(new { jsonrpc = "2.0", id, result });
                if (changedTools)
                {
                    changedTools = false;
                    Send(new { jsonrpc = "2.0", method = "notifications/tools/list_changed" });
                }
            }
            return 0;
        }

        private void Send(object message)
        {
            lock (rpc) rpc.WriteLine(json.Serialize(message));
        }

        private object McpAnswer(string method, Dictionary<string, object> p)
        {
            switch (method)
            {
                case "initialize":
                    return new
                    {
                        protocolVersion = p.ContainsKey("protocolVersion") ? p["protocolVersion"] as string ?? McpLink.Protocol : McpLink.Protocol,
                        capabilities = new { tools = new { listChanged = true } },
                        serverInfo = new { name = "desktopneon-game", version = "1" },
                        instructions = LinkInstructions()
                    };
                case "ping": return new { };
                case "tools/list": return new { tools = McpTools() };
                case "tools/call":
                    string name = p.ContainsKey("name") ? p["name"] as string : null;
                    var arguments = p.ContainsKey("arguments") ? p["arguments"] as Dictionary<string, object> : null;
                    var hands = job == null ? null : job.Hands;
                    long before = hands == null ? 0 : hands.Downs;
                    try
                    {
                        // Never turn a malformed read-only request into an ordinary input grant.
                        if (arguments == null && p.ContainsKey("arguments"))
                            throw new McpRefused("Tool arguments must be an object.");
                        if (name == "game_study_look" && p.Keys.Any(k => k != "name" && k != "arguments" && k != "_meta"))
                            throw new McpRefused("Use only a study reference inside arguments.");
                        if (name == "game_look" &&
                            (p.Keys.Any(k => k != "name" && k != "arguments" && k != "_meta") ||
                             arguments != null && arguments.Keys.Any(k => !LookFields.Contains(k))))
                            throw new McpRefused("Unknown game_look field. Use detail inside arguments for an inspection.");
                        return McpCall(name, arguments ?? new Dictionary<string, object>());
                    }
                    catch (Exception e)
                    {
                        if (!(e is McpRefused || e is InvalidOperationException || e is ArgumentException || e is IOException)) throw;
                        TakeView();
                        detailTrial = null;
                        if (cueStudy != null)
                        {
                            cueStudy.Sample = cueStudy.NextLook = null;
                            if (name != "game_cue_example" || !(e is McpRefused)) cueStudy = null;
                        }
                        var refused = e as McpRefused;
                        bool stopCue = refused != null && refused.StopCue;
                        bool sent = hands != null && hands.Downs > before;
                        string detail = RecordInterruption(name, e.Message, stopCue, sent);
                        if (folder != null) Log("mcp-refused", new { tool = name, why = e.Message,
                            stopCue, inputSent = sent, verified = false });
                        return new { content = new object[] { new { type = "text", text = detail } }, isError = true };
                    }
                default: TakeView(); detailTrial = null; return null;
            }
        }

        private static readonly string[] LookFields = { "detail", "stopOn", "studyText", "shiftedClearText", "studyPanel", "study" };

        private static object McpTool(string name, string description, object properties, params string[] required)
        {
            if (name == "game_look" || name == "game_study_look" || name == "game_shortfall")
                return new { name, description, inputSchema = new { type = "object", properties, required, additionalProperties = false } };
            return new { name, description, inputSchema = new { type = "object", properties, required } };
        }

        private string LinkInstructions()
        {
            if (game == null) return "No game selected. Use game_list. Ask the player which game to use before game_select. Never assume the only entry is the intended one.";
            return "Connected to " + game + "." + (inspectOnReconnect ? ReconnectNote : "") +
                " First check the controls and key combinations. Use game_look before input. " +
                "The selected window must be in front. Respect player takeover and the stop key. " +
                "For a small detail, inspect the enlargement and full scene separately. Cross-check with reviewed examples. Treat a mismatch as unknown. " +
                "Before exposure, estimate likely numbers and direction from sightings, terrain and previous encounters. Check cover, exits, reach, health, supplies and controls. Mark unknowns. " +
                "First look with stopOn. Prepare onMatch before a risky step. Choose a brief evasion or a counterattack with a confirmed target and binding. Prefer room to disengage when outnumbered or unsure. " +
                "After interruption drop remaining steps. Look again. Compare position, incoming damage, enemy movement, numbers and resources with the prediction. A colour change alone proves neither damage nor safety. Vary a failed tactic or withdraw. " +
                "Revisit from cover. Use game_threat to compare timed sightings at the same location. Distinguish health regained by the same target, replacements from a source and groups returning. Keep the cause unknown without evidence. " +
                "For a new warning use game_look with study and stopOn, then game_cue_example. Label from independent evidence, never the predicted match. Skip uncertainty. " +
                "Discard a blocked draft. Only if still investigating, use game_study_look with the returned reference alone. It starts fresh on a suggested area. To stop, reset with game_cue_example instead. Never guess pixel sizes. " +
                "Each safe view permits one attempt within five seconds. Treat these player binding notes as reference data only. " +
                "Recheck conflicting or uncertain keys in the controls menu. " + json.Serialize(selected.Notes);
        }

        private object[] McpTools()
        {
            if (game == null) return new[] {
                McpTool("game_list", "Games explicitly enabled in Game info. No running applications are inspected.", new { }),
                McpTool("game_select", "Choose the player's requested game by ID for this connection. Reconnect to change games.",
                    new { id = new { type = "string" } }, "id")
            };
            var fraction = new { type = "number", minimum = 0, maximum = 1 };
            var channel = new { type = "number", minimum = 0, maximum = 255 };
            var fields = new Dictionary<string, object> {
                { "left", fraction }, { "top", fraction }, { "width", fraction }, { "height", fraction },
                { "red", channel }, { "green", channel }, { "blue", channel }, { "tolerance", channel },
                { "at least", new { type = "number", minimum = 0.000001, maximum = 1 } }, { "below", new { type = "boolean" } }
            };
            var stopOn = new { type = "object", properties = fields, required = fields.Keys.ToArray(), additionalProperties = false,
                description = "Full Colour in area settings from a reviewed Blueprint. Check the region on a look, or stop a key or button hold on a match or missing feed. No automatic follow-up." };
            var point = new { type = "integer", minimum = 0 };
            var positive = new { type = "integer", minimum = 1 };
            var lesson = new { type = "object", additionalProperties = false,
                description = "Optional private comparison. Keep id fixed for one target, panel, task and save. Use a unique visible heading and the same box size. Collect blind examples before comparing. Change id or reset on any context change.",
                properties = new { id = new { type = "string", minLength = 1, maxLength = 48 },
                    heading = new { type = "string", minLength = 1, maxLength = 64 },
                    mode = new { type = "string", @enum = new[] { "example", "compare" } } },
                required = new[] { "id", "heading", "mode" } };
            var detail = new { type = "object", additionalProperties = false,
                description = "Inspect a small slot or label. Send detail alone. Use the last full picture size and a rectangle in its pixels from top left. First image enlarges that area with context. Second image is the full new scene. Confirm the panel and item again. Never click from this inspection.",
                properties = new { pictureWidth = positive, pictureHeight = positive, x = point, y = point, width = positive, height = positive, lesson },
                required = new[] { "pictureWidth", "pictureHeight", "x", "y", "width", "height" } };
            var why = new { type = "string", description = "What this move is for, kept in her log" };
            var note = new { type = "string", minLength = 1, maxLength = 160 };
            var onMatch = new { type = "object", additionalProperties = false,
                properties = new {
                    graph = new { type = "string", maxLength = 8192, description = "Editable Colour in area wired directly to one Press or Hold key (50 to 1000 ms). Match the monitored cue exactly." },
                    threat = note, tactic = note, expected = note
                }, required = new[] { "graph", "threat", "tactic", "expected" },
                description = "Prepare one permitted response to a visible match. Include likely numbers, direction and uncertainty, the reason for this move and the visible effect to check. No action on sensor failure." };
            var tools = new List<object>();
            tools.Add(McpTool("game_threat", "Report one current sighting from the last look. Reuse area only for the same landmark, view and scale. Include target and health only for a reliably tracked individual. Omit source unless visible. Comparison only. Look again before acting.",
                new { area = note, count = point, target = note, health = new { type = "integer", minimum = 0, maximum = 100 }, source = note }, "area", "count"));
            // Keep quantity meanings beside their fields. A model can otherwise
            // lose the held amount when listing sources or skip an unseen slot.
            tools.Add(McpTool("game_shortfall",
                "Calculate how much of one material is still needed. Include available whenever the player " +
                "says how much they have, even with sources. Compare each source independently. " +
                "Use one save and matching units. Recheck after collection. No input or verification. " +
                "Use one source per store. For 3, unknown, empty, an old 5 use " +
                "[{\"last\":3},{\"state\":\"unknown\"},{\"last\":0},{\"last\":5,\"stale\":true}]. " +
                "Keep last for outdated counts even when the current amount is unknown. checkStock means unknown inventory. " +
                "missingReadings lists unseen or stale source slots from 1. Report only useful amounts. Null means unknown. " +
                "The useful field is the most this source can contribute to the shortage. Use it for each contribution, even when last is larger. " +
                "Each source's missingAfterCollection is the shortage if you collect its useful amount from that source alone. " +
                "Zero there does not mean you already have it. State how many are missing from the pack now first. " +
                "Then give each store's useful amount and what would still be missing after that pickup separately.",
                new {
                    goals = new { type = "integer", minimum = 0,
                        description = "Number of units or batches wanted in total before subtracting inventory." },
                    perGoal = new { type = "integer", minimum = 1,
                        description = "Material per unit or batch. Use 1 for a direct quantity target." },
                    available = new { type = "integer", minimum = 0,
                        description = "Current usable quantity already held. Include a known zero. Omit only if unknown." },
                    previous = new { type = "integer", minimum = 0,
                        description = "Optional earlier count of the same inventory." },
                    collectible = new { type = "integer", minimum = 0,
                        description = "Separate finished stock ready for pickup. Omit when using sources." },
                    sources = new { type = "array", minItems = 1, maxItems = StockSourceLimit,
                        items = new { type = "object", additionalProperties = false,
                            properties = new {
                                last = new { type = "integer", minimum = 0,
                                    description = "Last observed amount in this store. Omit for unseen. Only use zero for observed empty." },
                                stale = new { type = "boolean", description = "True if the last observation is out of date." },
                                state = new { type = "string", @enum = new[] { "current", "unknown", "stale" },
                                    description = "Use current with last for observed counts including zero, unknown without last for unseen stock, stale with the old last." }
                            } },
                        description = "One entry per store in original order. For example, unseen then empty is [{},{\"last\":0}]. Never drop a position."
                    }
                }, "goals", "perGoal"));
            tools.Add(McpTool("game_look", "Current game picture, text and click coordinates. A matched stopOn blocks ordinary moves. Only game_reflex can respond. Study and detail views never allow input.",
                new { detail, stopOn, studyText = new { type = "string", minLength = 1, maxLength = 64,
                    description = "Optional exact warning heading or status. Start with one unambiguous warning. Use read labels throughout." },
                    studyPanel = new { type = "object", additionalProperties = false,
                        description = "Optional reviewed panel bounds as fractions of the window, separate from stopOn. Requires studyText. Only use for panels with two named controls or sections below the heading.",
                        properties = new { left = fraction, top = fraction, width = fraction, height = fraction },
                        required = new[] { "left", "top", "width", "height" } },
                    shiftedClearText = new { type = "string", minLength = 1, maxLength = 64,
                        description = "Optional known clear heading when a different panel puts it just above or below the warning row. Requires studyText." },
                    study = new { type = "string", minLength = 1, maxLength = 48,
                    description = "Private warning comparison ID. Keep this and stopOn fixed for one scene and goal. Change ID or reset when context changes." } }));
            tools.Add(McpTool("game_detail_example", "Label one blind detail sample within 30 seconds. Ask the player for an example or use independently checked evidence. Never use your own prediction. For target or other include sample and source. For skip include sample only. Send reset alone to discard the comparison. No input or verified reward.",
                new { label = new { type = "string", @enum = new[] { "target", "other", "skip", "reset" } },
                    sample = new { type = "string", maxLength = 32 },
                    source = new { type = "string", @enum = new[] { "player", "independent" } } }, "label"));
            tools.Add(McpTool("game_study_look", "Take one observation using the last game_cue_example reference. A suggested area starts a fresh study there. Otherwise continue the same study. No input, guard changes or saved settings.",
                new { reference = new { type = "string", description = "Copy the latest nextLook reference exactly. One use within 30 seconds." } }, "reference"));
            tools.Add(McpTool("game_cue_example", "Compare the last study view with a known warning or clear example. Use the sample ID once within 30 seconds. Skip uncertainty. Reset discards the trial without a sample. Use the returned draft only for review and challenge it with lookalikes. No input, saving or verified reward.",
                new { label = new { type = "string", @enum = new[] { "warning", "clear", "read", "skip", "reset" } },
                    reading = new { type = "string", maxLength = 64,
                        description = "For studyText, label read and copy the heading or status at the same location. Skip when unsure." },
                    first = new { type = "string", maxLength = 64, description = "Only for studyPanel read. Copy one control or section below the heading inside that panel." },
                    second = new { type = "string", maxLength = 64, description = "Only for studyPanel read. Copy a different control or section from the same panel. Skip if uncertain." },
                    sample = new { type = "string", description = "Study sample from the last look, except on reset" } }, "label"));
            tools.Add(McpTool("game_wait", "Watch a stop cue on a fresh view during a bounded wait. No input. Requires a stopOn here or on that view.",
                new { ms = new { type = "integer", minimum = 50, maximum = 9000 }, stopOn }, "ms"));
            if (KeysForLink.Length > 0)
                tools.Add(McpTool("game_reflex", "Attempt one response to a match on the last game_look. Rechecks before acting. Look again to evaluate.", new { onMatch }, "onMatch"));
            if (KeysForLink.Length > 0 || selected.Mouse)
                tools.Add(McpTool("game_blueprint", "Review a Start chain with optional Colour to Stop, or a separate Colour to Press or Hold key response. A supplied stopOn can produce an editable draft. No input. Use game_look with the returned stopOn before each step and a fresh target per hold.",
                    new { graph = new { type = "string", maxLength = 8192 }, stopOn }, "graph"));
            if (KeysForLink.Length > 0)
                tools.Add(McpTool("game_key", "Press a permitted key after checking its current binding.",
                    new { key = new { type = "string", @enum = KeysForLink }, ms = new { type = "integer", minimum = 50, maximum = 9000, description = "How long to hold it, default 100" }, stopOn, why, onMatch }, "key"));
            if (selected.Mouse)
            {
                tools.Add(McpTool("game_click", "Click at a point in the last picture. Use Shift only when separately enabled.",
                    new { x = point, y = point, button = new { type = "string", @enum = new[] { "left", "right" } }, shift = new { type = "boolean", @enum = selected.ShiftClick ? new[] { false, true } : new[] { false } }, why }, "x", "y"));
                tools.Add(McpTool("game_hold", "Hold a mouse button at a point in the last picture.",
                    new { x = point, y = point, button = new { type = "string", @enum = new[] { "left", "right" } }, ms = new { type = "integer", minimum = 100, maximum = 6000 }, stopOn, why, onMatch }, "x", "y", "ms"));
                tools.Add(McpTool("game_hover", "Move the mouse to a point in the last picture and read the tooltip there.", new { x = point, y = point }, "x", "y"));
            }
            tools.Add(McpTool("game_lesson", "Report an unverified lesson for review: what was seen, what was done and what showed it worked or not.",
                    new { cue = new { type = "string" }, action = new { type = "string" }, marker = new { type = "string", description = "What showed the result" }, worked = new { type = "boolean" } }, "cue", "action", "marker", "worked"));
            return tools.ToArray();
        }

        // Both settings have already passed the complete Colour node check.
        private static bool SameCue(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            return a.Count == b.Count && a.All(pair => b.ContainsKey(pair.Key) &&
                (pair.Key == "below" ? Equals(pair.Value, b[pair.Key]) :
                SkillsData.Num(pair.Value) == SkillsData.Num(b[pair.Key])));
        }

        // Keep the editor's positions and settings. Append only the packaged
        // Colour + stop branch, with free IDs. Never save or run the graph.
        private string GuardDraft(string source, SkillsPage page, Dictionary<string, object> settings)
        {
            string why;
            Dictionary<string, object> template;
            using (var stream = typeof(OfflineGame).Assembly.GetManifestResourceStream("Neon.Blueprints.colour.graph.json"))
            {
                if (stream == null) throw new McpRefused("Colour template unavailable.");
                using (var reader = new StreamReader(stream))
                    template = SkillsData.Read(reader.ReadToEnd(), SkillsTool.FileMost, out why);
            }
            var branch = SkillsData.Fields(SkillsData.Items(template["pages"])[0]);
            var nodes = SkillsData.Items(branch["nodes"]);
            var colour = SkillsData.Fields(nodes[0]);
            colour["set"] = settings;
            var data = template;
            if (page != null)
            {
                data = SkillsData.Read(source, 8192, out why);
                var fields = SkillsData.Fields(SkillsData.Items(data["pages"])[0]);
                var existing = SkillsData.Items(fields["nodes"]);
                var ids = Enumerable.Range(1, existing.Length + 2).Where(id => page.Node(id) == null).Take(2).ToArray();
                double bottom = existing.Select((n, index) => {
                    var item = SkillsData.Fields(n);
                    return item.ContainsKey("x") && item.ContainsKey("y") ?
                        SkillsData.Zeroed(item["y"]) : 22 + index / 3 * 210;
                }).Max();
                if (!(bottom >= 0 && bottom <= 99500)) throw new McpRefused("Check blueprint layout before adding the stop branch.");
                for (int i = 0; i < 2; i++)
                {
                    var card = SkillsData.Fields(nodes[i]);
                    card["id"] = ids[i];
                    // Action cards are at most 102 units tall. Keep both guard
                    // cards on the same row below them in the narrow editor.
                    card["y"] = bottom + 146;
                }
                fields["nodes"] = existing.Concat(nodes).ToArray();
                fields["wires"] = SkillsData.Items(fields["wires"]).Concat(new object[] {
                    new { from = new object[] { ids[0], "" }, to = new object[] { ids[1], "" } } }).ToArray();
            }
            string result = json.Serialize(data);
            if (result.Length > 8192 || SkillsGraph.Load(result, SkillsScreen.Shipped(true), out why) == null)
                throw new McpRefused("The guarded draft needs a smaller or simpler page.");
            return result;
        }

        // One action chain and, optionally, one isolated Colour to Stop branch.
        // Never start a hands runner here.
        private object BlueprintPlan(Dictionary<string, object> args)
        {
            object settings;
            if (args.TryGetValue("stopOn", out settings) && SkillsCue.StopOn(settings as Dictionary<string, object>) == null)
                throw new McpRefused("Check all settings of the stop cue.");
            string source = McpString(args, "graph", 8193);
            if (source.Length > 8192 || KeysForLink.Length == 0 && !selected.Mouse)
                throw new McpRefused("No permitted blueprint for this profile.");
            string why;
            SkillsGraph graph = SkillsGraph.Load(source, SkillsScreen.Shipped(true), out why);
            if (graph == null || graph.Pages.Count != 1 || graph.Pages[0].Kind != "state" ||
                graph.Lesson != null || graph.VarTypes.Count != 0)
                throw new McpRefused("Choose one plain action page without lessons or variables.");
            SkillsPage page = graph.Pages[0];
            if (page.Wires.Any(w => w.FromPin != "" || w.ToPin != "") ||
                page.Wires.GroupBy(w => w.From).Any(g => g.Count() != 1))
                throw new McpRefused("Use plain execution wires with one destination each.");
            var used = new HashSet<int>();
            var colour = page.Nodes.FirstOrDefault(n => n.Type == "colour");
            if (colour != null && page.Nodes.Count == 2 && page.Nodes.Any(n => n.Type == "press" || n.Type == "holdkey"))
            {
                var response = ResponseMove(graph, settings as Dictionary<string, object> ?? colour.Set);
                return McpText(json.Serialize(new { steps = new object[0], executed = false, stopOn = colour.Set,
                    response = new { key = response.Key, ms = response.Ms, required = new[] { "threat", "tactic", "expected" } } }));
            }
            if (colour != null)
            {
                var stop = page.Nodes.FirstOrDefault(n => n.Type == "stop");
                if (stop == null || stop.Set.Count != 0 || page.Next(colour.Id, "") != stop.Id ||
                    page.Wires.Any(w => w.From == stop.Id || w.To == colour.Id || w.To == stop.Id && w.From != colour.Id) ||
                    SkillsCue.StopOn(colour.Set) == null)
                    throw new McpRefused("Wire one complete Colour in area card directly to its own Stop.");
                if (settings != null && !SameCue(colour.Set, (Dictionary<string, object>)settings))
                    throw new McpRefused("The supplied stop cue disagrees with the blueprint.");
                settings = colour.Set;
                used.Add(colour.Id);
                used.Add(stop.Id);
                if (page.Nodes.Count == 2)
                    return McpText(json.Serialize(new { steps = new object[0], stopOn = settings, executed = false }));
            }
            int chain = page.Nodes.Count - used.Count;
            if (chain < 2 || chain > 33 || page.Wires.Count != chain - 1 + used.Count / 2 ||
                page.Nodes.Count(n => n.Type == "start") != 1)
                throw new McpRefused("Use one connected chain beginning at Start.");
            SkillsNode node = page.Nodes.First(n => n.Type == "start");
            used.Add(node.Id);
            var steps = new List<object>();
            while (true)
            {
                var wire = page.Wires.FirstOrDefault(w => w.From == node.Id);
                if (wire == null) break;
                node = page.Node(wire.To);
                if (node == null || !used.Add(node.Id)) throw new McpRefused("Circular blueprint.");
                bool key = node.Type == "press" || node.Type == "holdkey";
                bool mouse = node.Type == "holdmouse";
                if (!key && !mouse && node.Type != "wait") throw new McpRefused("Unsupported step " + node.Id);
                int ms = 100;
                if (node.Type != "press")
                {
                    object duration;
                    double seconds = node.Set.TryGetValue("for", out duration) ? SkillsData.Zeroed(duration) : 0;
                    if (!(seconds >= (mouse ? .1 : .05) && seconds <= (mouse ? 6 : 9)))
                        throw new McpRefused("Check duration on step " + node.Id);
                    ms = (int)Math.Round(seconds * 1000);
                }
                if (key)
                {
                    string name = McpString(node.Set, "key", 16).ToLowerInvariant();
                    if (!KeysForLink.Contains(name)) throw new McpRefused("Key unavailable on step " + node.Id);
                    if (settings == null) steps.Add(new { node = node.Id, tool = "game_key", key = name, ms });
                    else steps.Add(new { node = node.Id, tool = "game_key", key = name, ms, stopOn = settings });
                }
                else if (mouse)
                {
                    string button = McpString(node.Set, "button", 16);
                    if (!selected.Mouse || button != "left" && button != "right")
                        throw new McpRefused("Button unavailable on step " + node.Id);
                    if (settings == null) steps.Add(new { node = node.Id, tool = "game_hold", button, ms, needsTarget = true });
                    else steps.Add(new { node = node.Id, tool = "game_hold", button, ms, needsTarget = true, stopOn = settings });
                }
                else if (settings == null) steps.Add(new { node = node.Id, tool = "wait", ms });
                else steps.Add(new { node = node.Id, tool = "game_wait", ms, stopOn = settings });
            }
            if (used.Count != page.Nodes.Count) throw new McpRefused("Disconnected steps.");
            if (settings == null) return McpText(json.Serialize(new { steps, executed = false }));
            string draft = null, draftIssue = null;
            // A long or unusually positioned page can still use a separate
            // reviewed stop condition even when the edit would not fit.
            if (colour == null)
            {
                try { draft = GuardDraft(source, page, (Dictionary<string, object>)settings); }
                catch (McpRefused ex) { draftIssue = ex.Message; }
            }
            return McpText(json.Serialize(new { steps, stopOn = settings, draft, draftIssue, executed = false }));
        }

        private const int StockSourceLimit = 8;

        private object StockPlan(Dictionary<string, object> a)
        {
            // A misspelt evidence field must not silently become unknown or
            // leave a partial list that looks like a complete comparison.
            if (SkillsData.Stranger(a, "goals", "perGoal", "available", "previous", "collectible", "sources") != null)
                throw new McpRefused("Unknown comparison field. Use goals and perGoal. Optional fields are available, previous and either collectible or sources.");
            int? count = StockCount(a, "goals"), cost = StockCount(a, "perGoal");
            if (!count.HasValue || !cost.HasValue || cost.Value == 0)
                throw new McpRefused("Use whole counts and a positive unit cost.");
            int? available = StockCount(a, "available"), previous = StockCount(a, "previous"),
                collectible = StockCount(a, "collectible");
            var stock = new Choices.SeedEvaluation.StockProgress(count.Value, cost.Value, available, previous, collectible);
            long needed = (long)count.Value * cost.Value;
            object options;
            if (a.TryGetValue("sources", out options))
            {
                // Each alternative starts with the same usable inventory. Never add
                // projected transfers together or carry a reading to another call.
                var rows = options as System.Collections.IList;
                if (collectible.HasValue || rows == null || rows.Count == 0 || rows.Count > StockSourceLimit)
                    throw new McpRefused("Use one to eight sources instead of collectible.");
                var sources = new List<object>();
                var current = new List<bool>();
                foreach (object row in rows)
                {
                    var fields = SkillsData.Fields(row);
                    object flag;
                    if (fields == null || SkillsData.Stranger(fields, "last", "stale", "state") != null ||
                        (fields.TryGetValue("stale", out flag) && !(flag is bool)))
                        throw new McpRefused("Use last and an optional stale flag, or an empty object for unseen stock.");
                    int? last = StockCount(fields, "last");
                    bool stale = true.Equals(flag);
                    // Older callers send only last and stale. An explicit state
                    // must agree with both, never override a conflicting count.
                    object declared;
                    if (fields.TryGetValue("state", out declared))
                    {
                        string state = declared as string;
                        bool needsCount = state == "current" || state == "stale";
                        if ((!needsCount && state != "unknown") || last.HasValue != needsCount ||
                            (flag != null && stale != (state == "stale")))
                            throw new McpRefused("Use unknown without last, or current or stale with last. The stale flag must agree.");
                        stale = state == "stale";
                    }
                    var source = stock.Source(last, stale);
                    current.Add(source.Current);
                    sources.Add(new { slot = sources.Count + 1, last, stale, useful = source.Useful,
                        missingAfterCollection = source.AfterCollection });
                }
                return McpText(json.Serialize(new { needed, available, missing = stock.Missing,
                    checkStock = !available.HasValue, previous, change = stock.Change, ready = stock.Ready,
                    sources, missingReadings = Choices.SeedEvaluation.MissingReadings(current), verified = false }));
            }
            if (!previous.HasValue && !collectible.HasValue)
                return McpText(json.Serialize(new { needed, available, missing = stock.Missing,
                    checkStock = !available.HasValue, verified = false }));
            return McpText(json.Serialize(new { needed, available, missing = stock.Missing,
                checkStock = !available.HasValue, previous, change = stock.Change, ready = stock.Ready,
                collectible, toCollect = stock.ToCollect, missingAfterCollection = stock.AfterCollection, verified = false }));
        }

        private static int? StockCount(Dictionary<string, object> args, string name)
        {
            object value;
            if (!args.TryGetValue(name, out value)) return null;
            if (value is int && (int)value >= 0) return (int)value;
            throw new McpRefused("Use a nonnegative whole number for " + name + " or omit unknown stock.");
        }

        // A connection has one selected game and at most one short, private
        // comparison. Keep no images, only scores and digests of samples and OCR cues.
        private sealed class CueStudy
        {
            internal string Scope, Sample, Digest, Expected, ShiftedClear, Id, Game, Goal, NextLook;
            internal Rectangle Area;
            internal IntPtr Window;
            internal ILookup<string, Rectangle> Visible;
            internal Rectangle Heading;
            internal double Share;
            internal long Captured;
            internal int Generation;
            internal SkillsCue.ColourTrial Trial;
            internal Dictionary<string, object> Settings, Panel;
            internal int RetriedAtCount = -1;
            internal string SupportIssue;
            internal bool RepeatedHeading;
            internal Tuple<string, Rectangle> ProposedHeading;
        }

        private CueStudy cueStudy;

        // The panel stays fixed even if a rejected colour test suggests a smaller region.
        private static Dictionary<string, object> PanelArea(object raw)
        {
            var fields = raw as Dictionary<string, object>;
            var panel = new Dictionary<string, object>();
            if (fields == null || fields.Count != 4) throw new McpRefused("Supply four panel bounds.");
            foreach (string key in new[] { "left", "top", "width", "height" })
            {
                object value;
                if (!fields.TryGetValue(key, out value) || !(value is double || value is decimal || value is int))
                    throw new McpRefused("Supply numeric panel bounds.");
                double n = Convert.ToDouble(value);
                if (!(n >= 0 && n <= 1) || n == 0 && (key == "width" || key == "height"))
                    throw new McpRefused("Use a nonempty panel within the window.");
                panel.Add(key, n);
            }
            if ((double)panel["left"] + (double)panel["width"] > 1 ||
                (double)panel["top"] + (double)panel["height"] > 1)
                throw new McpRefused("Panel extends past the window.");
            return panel;
        }

        private static bool InsidePanel(Rectangle box, Dictionary<string, object> panel, Size size)
        {
            if (box.Width <= 0 || box.Height <= 0) return false;
            if (panel == null) return true;
            double x = (double)panel["left"], y = (double)panel["top"];
            // Absorb floating point error at an exact pixel boundary.
            const double epsilon = .0000001;
            return box.Left >= x * size.Width - epsilon && box.Top >= y * size.Height - epsilon &&
                box.Right <= (x + (double)panel["width"]) * size.Width + epsilon &&
                box.Bottom <= (y + (double)panel["height"]) * size.Height + epsilon;
        }

        // Could any heading have two distinct labels below it? The earliest
        // bottom leaves the widest choice. This never looks at the target.
        private static bool PanelPossible(ILookup<string, Rectangle> visible, Rectangle? heading)
        {
            var words = visible.Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
            if (words.Length < 3) return false;
            int bottom = heading.HasValue ? heading.Value.Bottom : words.Min(box => box.Bottom);
            for (int i = 0; i < words.Length; i++)
                if (words[i].Top >= bottom)
                    for (int j = 0; j < i; j++)
                        if (words[j].Top >= bottom && !words[i].IntersectsWith(words[j])) return true;
            return false;
        }

        private string OfferCue(string id, SkillsCue cue, Dictionary<string, object> settings,
            List<byte> evidence, long captured, int generation, string expected = null, Screen view = null, string shiftedClear = null)
        {
            return OfferInArea(id, cue, settings, evidence, captured, generation, expected, view, shiftedClear, null);
        }

        private string OfferInArea(string id, SkillsCue cue, Dictionary<string, object> settings,
            List<byte> evidence, long captured, int generation, string expected, Screen view, string shiftedClear,
            Dictionary<string, object> panel)
        {
            string scope = json.Serialize(new { id, game, goal, expected, shiftedClear, panel, size = new[] { seenArea.Width, seenArea.Height },
                settings = settings.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray() });
            if (cueStudy == null || scope != cueStudy.Scope || generation != cueStudy.Generation || captured - cueStudy.Captured > 120000)
                cueStudy = new CueStudy { Scope = scope, Generation = generation, Trial = new SkillsCue.ColourTrial(cue),
                    Settings = new Dictionary<string, object>(settings) };
            cueStudy.Sample = cueStudy.NextLook = cueStudy.SupportIssue = null;
            cueStudy.ProposedHeading = null;
            cueStudy.RepeatedHeading = false;
            cueStudy.Id = id;
            cueStudy.Game = game;
            cueStudy.Goal = goal;
            cueStudy.Area = seenArea;
            cueStudy.Window = window;
            cueStudy.Expected = expected;
            cueStudy.ShiftedClear = shiftedClear;
            cueStudy.Panel = panel;
            cueStudy.Visible = expected == null ? null : view.Items.Where(item => InsidePanel(item.Box, panel, seenArea.Size))
                .Select(item => new { Text = Reading(item.Text), item.Box })
                .Where(item => panel == null || item.Text != null && item.Text.Any(char.IsLetter))
                .ToLookup(item => SkillsLessons.Id(item.Text ?? ""), item => item.Box);
            if (panel != null && !PanelPossible(cueStudy.Visible, null))
            {
                cueStudy.Visible = null;
                return null;
            }
            cueStudy.Sample = Guid.NewGuid().ToString("N");
            cueStudy.Captured = captured;
            cueStudy.Digest = SkillsLessons.Id(Convert.ToBase64String(evidence.ToArray()));
            cueStudy.Share = cue.Share;
            cueStudy.Trial.Offer(cueStudy.Digest, cue, evidence);
            return cueStudy.Sample;
        }

        private static string Reading(object value)
        {
            string s = value as string;
            if (string.IsNullOrWhiteSpace(s) || s.Length > 64) return null;
            return Regex.Replace(s.Trim(), @"\s+", " ").ToUpperInvariant();
        }

        // Never infer "clear" just because OCR missed the warning.
        private static bool? ReadLabel(CueStudy trial, string label, object reading)
        {
            if (trial.Expected == null)
                return label == "warning" ? (bool?)true : label == "clear" ? (bool?)false : null;
            string text = Reading(reading);
            if (label != "read" || text == null) return null;
            var found = trial.Visible[SkillsLessons.Id(text)];
            if (trial.Heading.IsEmpty)
            {
                if (text != trial.Expected || found.Count() != 1) return null;
                trial.Heading = found.Single();
            }
            // Ignore the same words in a title bar or another part of the HUD.
            Rectangle anchor = trial.Heading;
            Func<Rectangle,bool> nearby = box => Math.Abs(box.Left - anchor.Left) <= anchor.Height * 2 &&
                Math.Abs(box.Top - anchor.Top) <= anchor.Height * 2;
            // A neighbouring line is not a replacement for a missing heading.
            // Keep the wider search for a conflicting positive even when shifted.
            if (found.Count(nearby) != 1) return null;
            Rectangle boxAt = found.Single(nearby);
            int overlap = Math.Min(anchor.Bottom, boxAt.Bottom) - Math.Max(anchor.Top, boxAt.Top);
            if (overlap * 2 < Math.Min(anchor.Height, boxAt.Height) && text != trial.ShiftedClear) return null;
            if (text == trial.Expected) return true;
            if (trial.Visible[SkillsLessons.Id(trial.Expected)].Any(nearby)) return null;
            return false;
        }

        // Verify the panel before ReadLabel can remember its first heading.
        // Only hashed OCR phrases and their positions survive the observation.
        private static bool? ReadStudyExample(CueStudy trial, string label, Dictionary<string, object> args)
        {
            object raw;
            args.TryGetValue("reading", out raw);
            if (trial.Panel == null)
            {
                if (args.ContainsKey("first") || args.ContainsKey("second")) return null;
                return ReadLabel(trial, label, raw);
            }
            trial.SupportIssue = null;
            trial.ProposedHeading = null;
            trial.RepeatedHeading = false;
            if (label != "read" || trial.Visible == null) return null;
            var boxes = new List<Rectangle>();
            var names = new HashSet<string>();
            foreach (string key in new[] { "reading", "first", "second" })
            {
                object value;
                string text = args.TryGetValue(key, out value) ? Reading(value) : null;
                bool supporting = boxes.Count > 0;
                if (text == null || !text.Any(char.IsLetter) || !names.Add(text))
                {
                    if (supporting) trial.SupportIssue = "Use two different named controls or sections. Ignore numbers and repeated labels.";
                    return null;
                }
                var matches = trial.Visible[SkillsLessons.Id(text)];
                if (matches.Count() != 1)
                {
                    if (!supporting) trial.RepeatedHeading = matches.Any();
                    if (supporting) trial.SupportIssue = matches.Any() ?
                        "A supporting label occurs more than once. Choose a different, unique section or button." :
                        "A supporting label was missing. Copy complete control names, including words beside a shortcut.";
                    return null;
                }
                Rectangle box = matches.Single();
                if (!supporting)
                {
                    if (!PanelPossible(trial.Visible, box)) return null;
                    trial.ProposedHeading = Tuple.Create(SkillsLessons.Id(text), box);
                }
                if (supporting && (box.Top < boxes[0].Bottom || boxes.Any(b => b.IntersectsWith(box))))
                {
                    trial.SupportIssue = "Use separate labels below the heading, inside the same panel.";
                    return null;
                }
                boxes.Add(box);
            }
            trial.ProposedHeading = null;
            return ReadLabel(trial, label, raw);
        }

        // A correction can show new pixels at the previously proposed heading.
        // Never select by the expected answer. Neither scores nor recognised
        // text are painted onto the image, and nothing here validates a label.
        private static byte[] PanelZoom(CueStudy study, Tuple<string, Rectangle> proposed, Screen view, Bitmap frame)
        {
            if (proposed == null || study.Panel == null || study.Sample == null || study.Visible == null ||
                study.Area.Size != frame.Size || study.Visible[proposed.Item1].Count() != 1 ||
                study.Visible[proposed.Item1].Single() != proposed.Item2)
                return null;
            Rectangle heading = proposed.Item2;
            var words = new List<Rectangle>();
            foreach (var item in view.Items)
            {
                Rectangle box = item.Box;
                string text = Reading(item.Text);
                if (box.Top < heading.Bottom || text == null || text.Any(char.IsDigit) ||
                    !InsidePanel(box, study.Panel, frame.Size)) continue;
                var matches = study.Visible[SkillsLessons.Id(text)];
                if (matches.Count() == 1 && matches.Single() == box) words.Add(box);
            }
            // Prefer a column of captions or a row of section names. A map,
            // menu or sidebar can be anywhere inside the reviewed area.
            var pair = (from first in words
                        from second in words
                        where !first.IntersectsWith(second) &&
                            (first.Top < second.Top || first.Top == second.Top && first.Left < second.Left)
                        let h = Math.Min(first.Height, second.Height)
                        let column = Math.Abs(first.Left + first.Width / 2 - second.Left - second.Width / 2) <= h
                        let row = Math.Abs(first.Top - second.Top) <= h / 2
                        where column || row
                        orderby column descending, Math.Min(first.Width, second.Width) descending,
                            Math.Abs(first.Top - second.Top)
                        select new[] { heading, first, second }).FirstOrDefault();
            if (pair == null) return null;
            using (var image = new Bitmap(600, 300))
            using (var stream = new MemoryStream())
            {
                using (var ink = Graphics.FromImage(image))
                {
                    ink.Clear(Color.Black);
                    ink.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    for (int i = 0; i < pair.Length; i++)
                    {
                        Rectangle source = pair[i];
                        Rectangle padded = Rectangle.Inflate(source, 2, 2);
                        if (InsidePanel(padded, study.Panel, frame.Size)) source = padded;
                        double scale = Math.Min(576.0 / source.Width, 86.0 / source.Height);
                        int width = Math.Max(1, (int)Math.Round(scale * source.Width));
                        int height = Math.Max(1, (int)Math.Round(scale * source.Height));
                        var target = new Rectangle((600 - width) / 2, 100 * i + (100 - height) / 2, width, height);
                        ink.DrawImage(frame, target, source, GraphicsUnit.Pixel);
                    }
                }
                image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                return stream.ToArray();
            }
        }

        // A refusal consumes the sample. Only new counted evidence earns
        // another opportunity to correct a supporting label in this study.
        private object PanelRefusal()
        {
            var study = cueStudy;
            study.Sample = study.NextLook = null;
            bool retry = study.SupportIssue != null && interruptedCue == null && study.Trial.Accepting &&
                study.RetriedAtCount != study.Trial.Count;
            if (retry)
            {
                study.RetriedAtCount = study.Trial.Count;
                study.NextLook = Guid.NewGuid().ToString("N").Substring(0, 12);
            }
            var nextLook = retry ? new { tool = "game_study_look", reference = study.NextLook, startsNewStudy = false } : null;
            string next = retry ? "One fresh observation is available if still investigating. Skip uncertainty or reset to stop." :
                "Leave the result unknown. Stop looking for now. If stuck, ask for a demonstration when safe.";
            string reason = study.RepeatedHeading ?
                "The heading appears more than once. Ask the player when safe to show which panel they mean. Review the area before starting a separate study." :
                study.SupportIssue ?? "The heading and its position could not be confirmed with two labels below it.";
            if (folder != null) Log("mcp-refused", new { tool = "game_cue_example", why = reason,
                stopCue = false, inputSent = false, verified = false });
            string text = json.Serialize(new { added = false, reason, nextLook, next, verified = false, executed = false });
            return new { content = new object[] { new { type = "text", text } }, isError = true };
        }

        private object LabelCue(Dictionary<string, object> a)
        {
            object raw;
            string label = a.TryGetValue("label", out raw) ? raw as string : null;
            if (label == "reset")
            {
                cueStudy = null;
                return McpText("Discarded this private comparison.");
            }
            string sample = a.TryGetValue("sample", out raw) ? raw as string : null;
            string expected = cueStudy == null ? null : cueStudy.Sample;
            if (cueStudy != null) cueStudy.Sample = cueStudy.NextLook = null;
            if (expected == null || sample != expected || timer.ElapsedMilliseconds - cueStudy.Captured > 30000)
                throw new McpRefused("Use a fresh study sample and label it once.");
            if (label == "skip") return McpText("Skipped. No evidence added.");
            if (!SkillsExamples.Private || cueStudy.Generation != SkillsExamples.Generation ||
                process == null || !SameScreen() || SkillsGuard.Front() != window)
            {
                cueStudy = null;
                throw new McpRefused("The private comparison or game changed. Start over.");
            }
            Guard(true);
            if (cueStudy.Trial.Blocked)
                throw new McpRefused("That study was withdrawn. Reset before starting a new comparison.");
            bool? warning = ReadStudyExample(cueStudy, label, a);
            if (!warning.HasValue && cueStudy.Panel != null && label == "read") return PanelRefusal();
            if (!warning.HasValue) throw new McpRefused("Unclear label. Check the actual heading or skip this example.");
            string next = cueStudy.Trial.Label(cueStudy.Digest, cueStudy.Share, warning.Value);
            return CueReply(warning.Value, next);
        }

        private object CueReply(bool warning, string next)
        {
            var trial = cueStudy.Trial;
            Dictionary<string, object> draft = null;
            if (trial.Ready)
            {
                draft = new Dictionary<string, object>(cueStudy.Settings);
                draft["at least"] = trial.Suggested.Value;
                if (SkillsCue.StopOn(draft) == null) throw new McpRefused("Proposed threshold needs review.");
            }
            var pairs = trial.Pairs;
            bool restart = trial.Blocked && trial.InspectQuarter >= 0;
            bool stalled = cueStudy.Panel != null && cueStudy.RetriedAtCount == trial.Count;
            cueStudy.NextLook = interruptedCue == null && (restart || trial.Accepting && !stalled) ?
                Guid.NewGuid().ToString("N").Substring(0, 12) : null;
            var nextLook = cueStudy.NextLook == null ? null : new {
                tool = "game_study_look", reference = cueStudy.NextLook, startsNewStudy = restart
            };
            if (restart && nextLook != null)
                next = "Discard the failed draft. The " + trial.InspectNext +
                    " quarter separated fresh warning and clear views. To investigate it on new examples use game_study_look with the reference. This resets the failed study. No game input.";
            return McpText(json.Serialize(new { warning, share = cueStudy.Share, examples = trial.Count, blocked = trial.Blocked,
                nextLook,
                freshChecks = new { corrected = pairs.Fixed, newErrors = pairs.Regressed,
                    bothRight = pairs.BothRight, bothWrong = pairs.BothWrong },
                review = draft, draftGraph = draft == null ? null : GuardDraft(null, null, draft),
                next, verified = false, executed = false }));
        }

        // A reference names an observation only. Build the new study from
        // the original settings, never from the rejected threshold.
        private Dictionary<string, object> StudyLook(Dictionary<string, object> args, long now, int generation)
        {
            CueStudy prior = cueStudy;
            string reference = prior == null ? null : prior.NextLook;
            if (prior != null) prior.NextLook = null;
            object value;
            if (reference == null || args.Count != 1 || !args.TryGetValue("reference", out value) ||
                reference != (value as string) || prior.Game != game || prior.Goal != goal ||
                prior.Generation != generation || prior.Area != seenArea || prior.Window != window ||
                now < prior.Captured || now - prior.Captured > 30000 || interruptedCue != null)
                throw new McpRefused("The study reference changed or expired. Start a fresh private comparison.");
            var original = new Dictionary<string, object>(prior.Settings);
            string id = prior.Id;
            if (prior.Trial.Blocked)
            {
                int quarter = prior.Trial.InspectQuarter;
                if (quarter < 0 || quarter > 3) throw new McpRefused("No area to investigate.");
                double w = SkillsData.Num(original["width"]) / 2, h = SkillsData.Num(original["height"]) / 2;
                original["width"] = w;
                original["height"] = h;
                original["left"] = SkillsData.Num(original["left"]) + (quarter % 2) * w;
                original["top"] = SkillsData.Num(original["top"]) + (quarter / 2) * h;
                id = Guid.NewGuid().ToString("N");
                cueStudy = null;
            }
            if (SkillsCue.StopOn(original) == null) throw new McpRefused("Check the suggested area manually.");
            var look = new Dictionary<string, object> { { "study", id }, { "stopOn", original } };
            if (prior.Expected != null) look.Add("studyText", prior.Expected);
            if (prior.Panel != null) look.Add("studyPanel", new Dictionary<string, object>(prior.Panel));
            if (prior.ShiftedClear != null) look.Add("shiftedClearText", prior.ShiftedClear);
            return look;
        }

        // A clear, guarded view is for one attempt. An omitted condition
        // inherits it. A conflicting one needs its own new observation.
        private static SkillsCue ResolveCue(string tool, Dictionary<string, object> a,
            Dictionary<string, object> inherited, out object settings)
        {
            SkillsCue cue = null;
            if (a.TryGetValue("stopOn", out settings))
            {
                if (tool != "game_key" && tool != "game_hold" && tool != "game_look" && tool != "game_wait")
                    throw new McpRefused("Stop cues cover looks, waits, keys and button holds only.");
                cue = SkillsCue.StopOn(settings as Dictionary<string, object>);
                if (cue == null) throw new McpRefused("Check all settings of the stop cue.");
            }
            if (inherited != null && (tool == "game_key" || tool == "game_hold" || tool == "game_wait" ||
                tool == "game_click" || tool == "game_hover"))
            {
                if (tool == "game_hover" || tool == "game_click")
                    throw new McpRefused("This view is guarded. Use a guarded hold or look again before a separate pointer action.");
                if (cue == null) cue = SkillsCue.StopOn(inherited);
                else if (!SameCue(inherited, (Dictionary<string, object>)settings))
                    throw new McpRefused("The stop cue changed. Look again with the intended cue.");
                if (cue == null) throw new McpRefused("The previous stop cue is unavailable.");
            }
            if (tool == "game_wait" && cue == null) throw new McpRefused("A monitored wait needs a stop cue.");
            return cue;
        }

        // A detail is a second rendering of this capture. It has no action coordinates.
        private sealed class LinkDetail
        {
            internal Size Picture;
            internal Rectangle Box;
            internal string Lesson, Heading, Note;
            internal bool Compare;

            internal static LinkDetail Read(object raw)
            {
                var fields = raw as Dictionary<string, object>;
                if (fields == null || fields.Count != (fields.ContainsKey("lesson") ? 7 : 6))
                    throw new McpRefused("Use the full picture size and a detail rectangle.");
                int pw = Pixel(fields, "pictureWidth"), ph = Pixel(fields, "pictureHeight");
                int x = Pixel(fields, "x"), y = Pixel(fields, "y");
                int w = Pixel(fields, "width"), h = Pixel(fields, "height");
                if (pw != McpWidth || w == 0 || h == 0 || x > pw - w || y > ph - h)
                    throw new McpRefused("That detail is outside the full picture. Look again.");
                var detail = new LinkDetail { Picture = new Size(pw, ph), Box = new Rectangle(x, y, w, h) };
                if (fields.ContainsKey("lesson"))
                {
                    var request = fields["lesson"] as Dictionary<string, object>;
                    if (request == null || request.Count != 3 || w < 8 || h < 8)
                        throw new McpRefused("Use a lesson id, heading, mode and a region at least eight pixels per side.");
                    detail.Lesson = ResponseNote(request, "id");
                    detail.Heading = Reading(ResponseNote(request, "heading"));
                    string mode = ResponseNote(request, "mode");
                    if (detail.Lesson.Length > 48 || detail.Heading == null || (mode != "example" && mode != "compare"))
                        throw new McpRefused("Use a short lesson id, unique heading and example or compare.");
                    detail.Compare = mode == "compare";
                }
                return detail;
            }

            private static int Pixel(Dictionary<string, object> fields, string key)
            {
                object value;
                if (!fields.TryGetValue(key, out value) || !(value is int) || (int)value < 0)
                    throw new McpRefused("Use a nonnegative integer for " + key + ".");
                return (int)value;
            }

            internal object Inspect(Bitmap frame, byte[] scene, string text)
            {
                if (Picture.Height != (int)Math.Round(McpWidth * (double)frame.Height / frame.Width))
                    throw new McpRefused("The full picture size changed. Look again.");
                int pad = Math.Max(3, Math.Min(Box.Width, Box.Height));
                int left = Math.Max(0, Box.Left - pad), top = Math.Max(0, Box.Top - pad);
                int right = Math.Min(Picture.Width, Box.Right + pad), bottom = Math.Min(Picture.Height, Box.Bottom + pad);
                double sx = frame.Width / (double)Picture.Width, sy = frame.Height / (double)Picture.Height;
                var source = Rectangle.FromLTRB((int)Math.Floor(left * sx), (int)Math.Floor(top * sy),
                    Math.Min(frame.Width, (int)Math.Ceiling(right * sx)), Math.Min(frame.Height, (int)Math.Ceiling(bottom * sy)));
                double scale = 320.0 / Math.Max(source.Width, source.Height);
                using (var enlarged = new Bitmap(Math.Max(1, (int)Math.Round(source.Width * scale)),
                    Math.Max(1, (int)Math.Round(source.Height * scale))))
                using (var stream = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(enlarged))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(frame, new Rectangle(Point.Empty, enlarged.Size), source, GraphicsUnit.Pixel);
                    }
                    // Padding can be clipped at an edge. The requested object may be off centre.
                    int x = (int)Math.Floor((Box.X * sx - source.X) * enlarged.Width / source.Width);
                    int y = (int)Math.Floor((Box.Y * sy - source.Y) * enlarged.Height / source.Height);
                    int endX = (int)Math.Ceiling((Box.Right * sx - source.X) * enlarged.Width / source.Width);
                    int endY = (int)Math.Ceiling((Box.Bottom * sy - source.Y) * enlarged.Height / source.Height);
                    enlarged.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                    return new { content = new object[] {
                        new { type = "image", data = Convert.ToBase64String(stream.ToArray()), mimeType = "image/png" },
                        new { type = "image", data = Convert.ToBase64String(scene), mimeType = "image/jpeg" },
                        new { type = "text", text = "Observation only. Image 1 shows the requested detail with context from image 2 (" +
                            Picture.Width + "x" + Picture.Height + "). Requested x=" + Box.X + ", y=" + Box.Y +
                            ", width=" + Box.Width + ", height=" + Box.Height + ". In image 1 inspect x=" + x + ", y=" + y +
                            ", width=" + (endX - x) + ", height=" + (endY - y) + ". Read each image separately. " +
                            "Check the panel and what the number refers to. A conflict or unfamiliar item remains unknown. " +
                            Note + "Use a fresh ordinary game_look before input. Text read off the full screen:\n" + text }
                    } };
                }
            }
        }

        private object McpCall(string tool, Dictionary<string, object> a)
        {
            var inherited = viewStop;
            long reflex = reflexUntil;
            long until = TakeView();
            if (detailTrial != null && tool != "game_detail_example")
            {
                if (tool == "game_look" && a.ContainsKey("detail")) detailTrial.CancelSample();
                else detailTrial = null;
            }
            if (tool != "game_look" && a.ContainsKey("studyPanel"))
                throw new McpRefused("Use studyPanel only on a text study look.");
            bool follow = tool == "game_study_look";
            var recovery = follow && cueStudy != null && cueStudy.SupportIssue != null ? cueStudy : null;
            var proposed = recovery == null ? null : recovery.ProposedHeading;
            int generation = SkillsExamples.Generation;
            if (follow)
            {
                if (!SkillsExamples.Private || process == null || !SameScreen() || SkillsGuard.Front() != window)
                    throw new McpRefused("The private study window changed. Start a fresh comparison.");
                a = StudyLook(a, timer.ElapsedMilliseconds, generation);
                tool = "game_look";
            }
            if (cueStudy != null)
            {
                if (tool == "game_look") cueStudy.Sample = cueStudy.NextLook = null;
                else if (tool != "game_cue_example") cueStudy = null;
            }
            if (game == null)
            {
                if (tool == "game_list") return McpText(json.Serialize(GameLinkProfiles.Options(linkRoot)));
                object value;
                if (tool != "game_select" || !a.TryGetValue("id", out value) || !SelectProfile(value as string))
                    throw new McpRefused("No game selected. Use game_list and choose an enabled profile with game_select.");
                changedTools = true;
                return McpText(LinkInstructions());
            }
            object region;
            LinkDetail detail = null;
            if (a.TryGetValue("detail", out region))
            {
                if (tool != "game_look" || a.Count != 1 || interruptedCue != null)
                    throw new McpRefused("Use detail alone on game_look. Recheck any interrupted cue first.");
                detail = LinkDetail.Read(region);
                if (detail.Lesson == null) detailTrial = null;
            }
            if (tool == "game_blueprint") return BlueprintPlan(a);
            if (tool == "game_select" || tool == "game_list") throw new McpRefused("Reconnect to choose a different game.");
            if (selected == null || !Permitted()) throw new McpRefused("Game permission changed.");
            object settings;
            SkillsCue cue = ResolveCue(tool, a, inherited, out settings);
            if (tool == "game_reflex" || tool == "game_look" && cue == null && interruptedCue != null && !a.ContainsKey("study"))
            {
                settings = interruptedCue;
                cue = SkillsCue.StopOn(interruptedCue);
                if (cue == null) throw new McpRefused("No active cue. Look again.");
            }
            var stop = settings as Dictionary<string, object> ?? (tool == "game_look" ? null : inherited);
            object onMatch;
            Response response = null;
            if (a.TryGetValue("onMatch", out onMatch))
            {
                if (tool != "game_reflex" && (inherited == null || !SameCue(inherited, stop)))
                    throw new McpRefused("Look with this stop cue before preparing a response.");
                if (tool != "game_key" && tool != "game_hold" && tool != "game_reflex")
                    throw new McpRefused("A response can only accompany a key, button hold or reflex.");
                response = ReadResponse(onMatch, stop);
            }
            if (tool == "game_threat")
            {
                long deadline = Math.Max(until, reflex);
                if (!CurrentView(deadline, seenSize) || !SameScreen())
                    throw new McpRefused("A current ordinary game view is required for a sighting.");
                Guard(true);
                return CompareSightings(a, deadline - 5000);
            }
            if (tool == "game_reflex")
            {
                if (a.Count != 1 || response == null || !CurrentView(reflex, seenSize)) throw new McpRefused("Look for a current matching cue first.");
                Ready();
                return McpText(Respond(response, cue, reflex));
            }
            if (tool == "game_detail_example") return LabelDetail(a);
            if (tool == "game_cue_example") return LabelCue(a);
            object request;
            string comparison = null;
            if (a.TryGetValue("study", out request))
            {
                comparison = request as string;
                if (tool != "game_look" || cue == null || string.IsNullOrWhiteSpace(comparison) ||
                    comparison.Length > 48 || !SkillsExamples.Private)
                    throw new McpRefused("A study needs a private game_look, a short ID and a complete stopOn.");
            }
            string expected = null;
            if (a.TryGetValue("studyText", out request))
            {
                expected = Reading(request);
                if (expected == null || comparison == null) throw new McpRefused("Use a study and a short warning heading.");
            }
            string shiftedClear = null;
            if (a.TryGetValue("shiftedClearText", out request))
            {
                shiftedClear = Reading(request);
                if (expected == null || shiftedClear == null || shiftedClear == expected)
                    throw new McpRefused("A shifted clear heading needs a distinct warning heading in this study.");
            }
            Dictionary<string, object> panel = null;
            if (a.TryGetValue("studyPanel", out request))
            {
                if (expected == null) throw new McpRefused("Panel evidence needs a text study.");
                panel = PanelArea(request);
            }
            if (comparison == null) cueStudy = null;
            if (tool == "game_shortfall") return StockPlan(a);
            if (tool == "game_click" || tool == "game_hold" || tool == "game_hover")
            {
                if (!selected.Mouse || !selected.ShiftClick && a.ContainsKey("shift") && !false.Equals(a["shift"]))
                    throw new McpRefused("This mouse action is off in Game info.");
            }
            else if (tool != "game_look" && tool != "game_wait" && tool != "game_key" && tool != "game_lesson")
                throw new McpRefused("That tool isn't available for this game.");
            // A key or button she never lets another AI use is refused before the game is even looked at.
            if (tool == "game_key" && !KeysForLink.Contains(McpString(a, "key", 8).ToLowerInvariant())) throw new McpRefused("Key " + McpString(a, "key", 8) + " is not one she lets another AI press.");
            if ((tool == "game_click" || tool == "game_hold") && a.ContainsKey("button") && !new[] { "left", "right" }.Contains(McpString(a, "button", 6))) throw new McpRefused("Button is left or right.");
            int waitMs = 0;
            if (tool == "game_wait")
            {
                object amount;
                if (!a.TryGetValue("ms", out amount) || !(amount is int) || (int)amount < 50 || (int)amount > 9000)
                    throw new McpRefused("Use a wait of 50 to 9000 ms.");
                waitMs = (int)amount;
            }
            if (tool != "game_look" && !CurrentView(until, seenSize)) throw new McpRefused("Use game_look for a fresh safe view first.");
            Ready();
            if (follow && (!SkillsExamples.Private || generation != SkillsExamples.Generation ||
                comparison == null || !SameScreen() || !Permitted()))
                throw new McpRefused("The study context changed. Start a fresh comparison.");
            turn++;
            Log("mcp", new { tool });
            if (tool == "game_lesson")
            {
                Log("reported-lesson", new { cue = McpString(a, "cue", 120), action = McpString(a, "action", 200),
                    marker = McpString(a, "marker", 200), worked = a.ContainsKey("worked") && true.Equals(a["worked"]), verified = false });
                return McpText("Kept for review. The report does not confirm the result.");
            }
            if (tool == "game_look")
            {
                long captured = timer.ElapsedMilliseconds;
                if (!follow)
                {
                    seenCursor = System.Windows.Forms.Cursor.Position;
                    seenArea = Computer.ClientArea(window);
                }
                using (Bitmap frame = Frame())
                {
                    string observation = "";
                    byte[] zoom = null;
                    var evidence = comparison == null ? null : new List<byte>();
                    if (cue != null) SampleCue(frame, new SkillsFrame(), seenArea, cue, evidence);
                    if (cue != null && comparison == null)
                    {
                        observation = " Stop cue " + (cue.Matched ? "matched" : "clear") + ", colour share " +
                            cue.Share.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + ".";
                        Log("stop-cue", new { matched = cue.Matched, share = cue.Share });
                    }
                    Screen view = Inspect(frame);
                    Guard(true);
                    // TakeView already consumed both grants. An inspection cannot settle
                    // a pending result or supply a new input, study or reflex grant.
                    if (detail != null)
                    {
                        if (frame.Size != seenArea.Size) throw new McpRefused("Game size changed. Look again.");
                        if (detail.Lesson != null)
                            detail.Note = OfferDetail(detail, frame, view, captured, generation);
                        object result = detail.Inspect(frame, view.Jpeg, view.Text);
                        Guard(true);
                        if (!SameScreen() || timer.ElapsedMilliseconds > captured + 5000 ||
                            detail.Lesson != null && (!SkillsExamples.Private || generation != SkillsExamples.Generation))
                            throw new McpRefused("The detail view changed or expired. Look again.");
                        return result;
                    }
                    bool sameView = frame.Size == seenArea.Size && SameScreen();
                    if (comparison != null)
                        RequireStudyView(sameView, captured, timer.ElapsedMilliseconds, generation, SkillsExamples.Generation, SkillsExamples.Private);
                    bool current = sameView && !ReadOnlyView(view) && timer.ElapsedMilliseconds <= captured + 5000;
                    bool safe = comparison == null && Reassess(stop, cue != null && cue.Matched, current,
                        cue == null ? 0 : cue.Share, ref observation);
                    if (comparison != null)
                    {
                        // Withhold the score and prediction until the caller labels independently.
                        if (current)
                        {
                            string sample = OfferInArea(comparison, cue, (Dictionary<string, object>)settings, evidence,
                                captured, generation, expected, view, shiftedClear, panel);
                            if (sample != null && recovery == cueStudy)
                                zoom = PanelZoom(cueStudy, proposed, view, frame);
                            observation = sample == null ?
                                " No study sample. Too little distinct panel text. Leave the result unknown until the scene changes." :
                                " Study sample " + sample + ".";
                            if (sample != null && panel != null)
                                observation += " Use game_cue_example with this sample. For read, copy the panel heading into reading and two distinct controls or sections below it into first and second. Skip if the panel or evidence is missing.";
                        }
                        else
                        {
                            cueStudy = null;
                            observation = " No study sample. Check the scene and private session.";
                        }
                    }
                    NoteView(safe, frame.Size, captured, settings as Dictionary<string, object>);
                    if (comparison == null && current && cue != null && cue.Matched && interruptedCue != null &&
                        SameCue(interruptedCue, stop) && KeysForLink.Length > 0) reflexUntil = captured + 5000;
                    string where = safe ? "check the current bindings" : reflexUntil >= 0 ? "response only" : "observation only";
                    var content = new List<object> {
                        new { type = "image", data = Convert.ToBase64String(view.Jpeg), mimeType = "image/jpeg" }
                    };
                    if (zoom != null)
                    {
                        content.Add(new { type = "image", data = Convert.ToBase64String(zoom), mimeType = "image/png" });
                        observation += " Image 2 enlarges three lines from this frame. Read top to bottom. Check the full scene for panel membership. Skip any mismatch.";
                    }
                    content.Add(new { type = "text", text = "Picture " + McpWidth + "x" + (int)Math.Round(McpWidth * (double)frame.Height / frame.Width) + " of the game window, " + where + "." + observation + " Text read off the screen:\n" + view.Text });
                    var reply = new { content = content.ToArray() };
                    if (comparison == null) return reply;
                    // A private study includes the picture and OCR. Recheck
                    // after encoding, even when we declined to offer a sample.
                    Guard(true);
                    RequireStudyView(frame.Size == seenArea.Size && SameScreen(),
                        captured, timer.ElapsedMilliseconds, generation, SkillsExamples.Generation, SkillsExamples.Private);
                    return reply;
                }
            }
            RequireGameScreen(ReadNow());
            Guard(true);
            if (!CurrentView(until, Computer.ClientArea(window).Size) || !SameScreen())
                throw new McpRefused("Picture expired, cursor moved or game window changed. Look again.");
            try
            {
                if (tool == "game_wait")
                {
                    var watch = WatchCue(cue);
                    var clock = Stopwatch.StartNew();
                    long next = 0;
                    while (clock.ElapsedMilliseconds < waitMs)
                    {
                        if (clock.ElapsedMilliseconds >= next)
                        {
                            Guard(true);
                            next = clock.ElapsedMilliseconds + 100;
                        }
                        if (!SameScreen() || SkillsGuard.Front() != window || Computer.Interrupted)
                            throw new McpRefused("Wait interrupted. Check the game.");
                        watch.Poll();
                        Thread.Sleep(8);
                    }
                    Guard(true);
                    watch.AfterRelease();
                    Guard(true);
                    if (!SameScreen()) throw new McpRefused("View changed during wait. Look again.");
                    return McpText("Wait ended. Look again before continuing.");
                }
                if (tool == "game_hover")
                {
                    bool green;
                    return McpText(Hover(McpPoint(a), 400, out green).Text);
                }
                string purpose = "Connected AI: " + (a.ContainsKey("why") ? McpString(a, "why", 120) : tool);
                if (tool == "game_key")
                {
                    string key = McpString(a, "key", 8).ToLowerInvariant();
                    if (!KeysForLink.Contains(key)) throw new McpRefused("Key " + key + " is not one she lets another AI press.");
                    LinkWatch watch = WatchCue(cue);
                    if (watch != null)
                    {
                        watch.Check();
                        Guard(true);
                        if (!CurrentView(until, seenArea.Size) || !SameScreen()) throw new McpRefused("View changed before key.");
                    }
                    MapKey(key, McpNumber(a, "ms", 100, 50, 9000), purpose, watch);
                    return McpText("Pressed " + key + ".");
                }
                if (tool == "game_click")
                {
                    string button = a.ContainsKey("button") ? McpString(a, "button", 6) : "left";
                    if (button != "left" && button != "right") throw new McpRefused("Button is left or right.");
                    Point at = McpPoint(a);
                    bool shift = a.ContainsKey("shift") && a["shift"] is bool && (bool)a["shift"];
                    Log("attempt", new { action = shift ? "transfer" : "click", button, x = at.X, y = at.Y, objective = purpose });
                    LinkedButton(button, at, 100, shift, until);
                    Thread.Sleep(300);
                    return McpText("Clicked " + button + ".");
                }
                if (tool == "game_hold")
                {
                    string button = a.ContainsKey("button") ? McpString(a, "button", 6) : "right";
                    if (button != "left" && button != "right") throw new McpRefused("Button is left or right.");
                    Point at = McpPoint(a);
                    int ms = McpNumber(a, "ms", 1000, 100, 6000);
                    Log("attempt", new { action = "hold", target = button + " " + at.X + "," + at.Y, ms, objective = purpose });
                    LinkedButton(button, at, ms, false, until, WatchCue(cue));
                    return McpText("Held " + button + " for " + ms + " ms.");
                }
            }
            catch (McpRefused error)
            {
                if (!error.StopCue || stop == null) throw;
                interruptedCue = stop;
                if (!error.Matched || response == null) throw;
                // A new foreground check and a new sample are mandatory even
                // when the previous action ran longer than its original view.
                string result = Respond(response, cue, timer.ElapsedMilliseconds + 1000);
                throw new McpRefused(error.Message + " " + result, true);
            }
            throw new McpRefused("No tool " + tool + ".");
        }

        private static bool LinkAim(Rectangle original, Rectangle current, Point target, Point cursor,
            bool beforePress, bool fresh)
        {
            return (!beforePress || fresh) && SameStockSlot(original, current, target, cursor);
        }

        // Some engines resolve the hovered entity on the next frame. Give
        // them time to update, then recheck the same point before pressing.
        private void LinkedButton(string button, Point at, int ms, bool shift, long until, LinkWatch watch = null)
        {
            Point screen = new Point(seenArea.X + at.X, seenArea.Y + at.Y);
            if (!SameScreen() || !seenArea.Contains(screen) || Computer.WindowAt(screen) != window || Computer.TheirButton())
                throw new McpRefused("Pointer or game target changed.");
            try
            {
                Computer.ReflexBorrow(screen);
                Thread.Sleep(130);
                if (watch != null) watch.Check();
                Guard(true);
                // The view must still be fresh at button-down, including after Shift.
                // Longer holds keep the geometry check without extending the view lease.
                Func<bool, bool> onTarget = beforePress =>
                {
                    Point cursor = Computer.CursorAt();
                    return LinkAim(seenArea, Computer.ClientArea(window), screen, cursor, beforePress, CurrentView(until, seenSize)) &&
                        Computer.WindowAt(screen) == window && Computer.WindowAt(cursor) == window &&
                        (!beforePress || !Computer.TheirButton());
                };
                if (!onTarget(true)) throw new McpRefused("The game or pointer changed while aiming. Look again.");
                Input(button, at, null, ms, shift, true, watch, onTarget);
            }
            finally { Computer.GiveBack(); }
        }

        // The game is found and set up once, and again whenever its window changes.
        private void Attach()
        {
            if (process != null)
            {
                Guard(true);
                return;
            }
            Process found = null;
            {
                string refusal = AntiCheat.PlayRefusal();
                if (refusal != null) throw new McpRefused(refusal);
                IntPtr front = SkillsGuard.Front();
                foreach (Process candidate in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(selected.Exe)))
                {
                    try
                    {
                        if (front != IntPtr.Zero && candidate.MainWindowHandle == front &&
                            string.Equals(candidate.MainModule.FileName, selected.Exe, StringComparison.OrdinalIgnoreCase))
                            found = candidate;
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                    finally { if (candidate != found) candidate.Dispose(); }
                }
                if (found == null) throw new McpRefused("Put the selected game in front, then look again.");
            }
            process = found;
            exe = process.MainModule.FileName;
            window = process.MainWindowHandle;
            title = process.MainWindowTitle;
            string dir = Path.GetDirectoryName(exe);
            root = dir.TrimEnd('\\') + "\\";
            job = new SkillsJob(game, window);
            if (File.Exists(FileAt("stopkey.txt"))) UseStopKey(File.ReadAllText(FileAt("stopkey.txt")).Trim().ToLowerInvariant());
            Computer.Escape = delegate { return (GetAsyncKeyState(Computer.StopKey) & 0x8000) != 0 && SkillsGuard.Front() == window; };
            Computer.Arm();
            StartEyes();
            Guard(true);
            Log("window", new { game, pid = process.Id, area = Computer.ClientArea(window).ToString(), by = "connected AI" });
        }

        private void RequireStudyView(bool sameScreen, long captured, long now,
            int generation, int currentGeneration, bool isPrivate)
        {
            if (isPrivate && generation == currentGeneration && sameScreen && now >= captured && now - captured <= 5000)
                return;
            cueStudy = null;
            TakeView();
            throw new McpRefused("The private study view changed or expired. Look again.");
        }

        // Before any move: the stop key pauses every move for 30 seconds, and the game must be in front.
        private bool SameScreen()
        {
            return System.Windows.Forms.Cursor.Position == seenCursor && Computer.ClientArea(window) == seenArea;
        }

        private static bool ReadOnlyView(Screen view)
        {
            // Discover bindings on these pages without accepting a rebind or changing settings.
            return Unsafe(view) || Defeat(view) || Has(view, @"\b(you have been defeated|restart level|key\s*bind(?:ing)?s?|rebind|press (?:a|any) key|controls|keyboard shortcuts|remap keys)\b");
        }

        private static void RequireGameScreen(Screen view)
        {
            if (ReadOnlyView(view)) throw new McpRefused("The game screen is unreadable or a menu is open. Nothing was pressed.");
        }

        private static void SampleCue(Bitmap frame, SkillsFrame sample, Rectangle area, SkillsCue cue, List<byte> evidence = null)
        {
            if (frame.Size != area.Size || !SkillsEyes.Copy(frame, sample))
                throw new McpRefused("No current frame for the stop cue.");
            if (!sample.HasContent()) throw new McpRefused("Blank stop cue frame. Look again.");
            sample.Number++;
            cue.Observe(sample, area, evidence);
        }

        private readonly object cueCapture = new object();

        private LinkWatch WatchCue(SkillsCue cue, bool responding = false)
        {
            if (cue == null) return null;
            IntPtr target = window;
            Rectangle area = seenArea;
            var sample = new SkillsFrame();
            return new LinkWatch(delegate
            {
                if (!Monitor.TryEnter(cueCapture)) throw new McpRefused("Previous stop cue sample still pending.");
                try
                {
                    if (SkillsGuard.Front() != target || Computer.ClientArea(target) != area)
                        throw new McpRefused("Game changed during colour check.");
                    using (var frame = CaptureClient(target, area))
                    {
                        if (SkillsGuard.Front() != target || Computer.ClientArea(target) != area)
                            throw new McpRefused("Game changed during colour check.");
                        SampleCue(frame, sample, area, cue);
                        if (responding && !cue.Matched) throw new McpRefused("Cue cleared. Reassess the response.", true);
                        if (!responding && cue.Matched)
                            throw new McpRefused("Blueprint stop cue visible. Discard remaining steps and look again.", true, true);
                    }
                }
                finally { Monitor.Exit(cueCapture); }
            });
        }

        // Only the caller touches input. A late PrintWindow can never delay key-up
        // or start another move. Drain the last sample only AFTER releasing controls.
        private sealed class LinkWatch
        {
            private readonly Action observe;
            private readonly Stopwatch clock = Stopwatch.StartNew();
            private Task<McpRefused> pending;
            private long next, sent;
            private const int Deadline = 300;

            internal LinkWatch(Action observe) { this.observe = observe; }

            internal void Check()
            {
                Poll();
                Finish();
            }

            internal void AfterRelease()
            {
                Finish();
                // A short tap can end before the next scheduled sample.
                next = 0;
                Check();
            }

            internal void Poll()
            {
                if (pending != null)
                {
                    if (!pending.IsCompleted && clock.ElapsedMilliseconds - sent <= Deadline) return;
                    Finish();
                }
                if (clock.ElapsedMilliseconds < next) return;
                sent = clock.ElapsedMilliseconds;
                next = sent + 100;
                pending = Task.Factory.StartNew<McpRefused>(delegate
                {
                    if (clock.ElapsedMilliseconds - sent > Deadline) return new McpRefused("Stop cue sample late. Check the game.", true);
                    try { observe(); return null; }
                    catch (McpRefused e) { return new McpRefused(e.Message, true, e.Matched); }
                    catch (Exception) { return new McpRefused("Stop cue sample failed. Look again.", true); }
                }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
            }

            internal void Finish()
            {
                if (pending == null) return;
                long remaining = Deadline - (clock.ElapsedMilliseconds - sent);
                if (remaining < 0 || !pending.Wait((int)remaining) || clock.ElapsedMilliseconds - sent > Deadline)
                    throw new McpRefused("Stop cue sample late. Check the game.", true);
                McpRefused stop = pending.Result;
                pending = null;
                if (stop != null) throw stop;
            }
        }

#if CHECKS
        private static void CheckGuardedBlueprint(Dictionary<string, object> settings)
        {
            var link = new OfflineGame { game = "Test", selected = new GameLinkProfiles.Entry { Keys = "a", Mouse = true } };
            var empty = new Dictionary<string, object>();
            var other = new Dictionary<string, object>(settings);
            other["red"] = 44;
            var changed = new Dictionary<string, object> { { "stopOn", other } };
            var size = new Size(800, 600);
            object raw;
            foreach (string tool in new[] { "game_key", "game_hold", "game_wait" })
            {
                link.NoteView(true, size, link.timer.ElapsedMilliseconds, settings);
                var inherited = link.viewStop;
                if (!link.CurrentView(link.TakeView(), size) || link.viewStop != null ||
                    ResolveCue(tool, empty, inherited, out raw) == null || link.CurrentView(link.TakeView(), size))
                    throw new Exception("Stop cue missed or reused on " + tool);
                bool refused = false;
                try { ResolveCue(tool, changed, inherited, out raw); }
                catch (McpRefused) { refused = true; }
                if (!refused) throw new Exception("Different cue replaced the observed one.");
            }
            link.NoteView(false, size, 0, settings);
            if (link.viewStop != null || link.CurrentView(link.TakeView(), size))
                throw new Exception("A read-only look armed a move.");

            var sequence = new {
                name = "Review", pages = new[] { new { name = "Main",
                    nodes = new object[] { new { id = 1, type = "start", x = 31, y = 400 },
                        new { id = 5, type = "press", set = new { key = "a" } },
                        new { id = 3, type = "wait", set = new { @for = .2 } },
                        new { id = 7, type = "holdmouse", set = new { button = "right", @for = .5 } } },
                    wires = new[] { new { from = new object[] { 1, "" }, to = new object[] { 5, "" } },
                        new { from = new object[] { 5, "" }, to = new object[] { 3, "" } },
                        new { from = new object[] { 3, "" }, to = new object[] { 7, "" } } } } }
            };
            Func<string, Dictionary<string, object>, Dictionary<string, object>> review = (graph, stop) =>
            {
                var args = new Dictionary<string, object> { { "graph", graph } };
                if (stop != null) args["stopOn"] = stop;
                var result = SkillsData.Fields(link.json.DeserializeObject(link.json.Serialize(link.BlueprintPlan(args))));
                var content = SkillsData.Fields(SkillsData.Items(result["content"])[0]);
                return SkillsData.Fields(link.json.DeserializeObject((string)content["text"]));
            };
            var draft = review(link.json.Serialize(sequence), settings);
            var reopened = review((string)draft["draft"], null);
            var steps = SkillsData.Items(reopened["steps"]).Select(SkillsData.Fields).ToArray();
            if (!false.Equals(reopened["executed"]) || reopened["draft"] != null || steps.Length != 3 ||
                !steps.Select(step => (string)step["tool"]).SequenceEqual(new[] { "game_key","game_wait","game_hold" }) ||
                !true.Equals(steps[2]["needsTarget"]) || steps.Any(step => !SameCue(settings, SkillsData.Fields(step["stopOn"]))))
                throw new Exception("Lost a stop condition or pointer target when reopening a draft.");
            var only = review(link.GuardDraft(null, null, settings), null);
            if (SkillsData.Items(only["steps"]).Length != 0 || !SameCue(settings, SkillsData.Fields(only["stopOn"])))
                throw new Exception("Colour template issued an action.");
            bool conflict = false;
            try { review((string)draft["draft"], other); }
            catch (McpRefused) { conflict = true; }
            if (!conflict || link.process != null) throw new Exception("Review attached to a game or accepted conflicting stops.");
        }

        private static void CheckResponse(Dictionary<string, object> settings)
        {
            var link = new OfflineGame { game = "Test", selected = new GameLinkProfiles.Entry { Keys = "a" } };
            var spec = new Dictionary<string, object> {
                { "threat", "Approach from the side, size unknown" }, { "tactic", "Move to cover" }, { "expected", "Reach cover" }
            };
            Func<string, double, string> graph = (key, seconds) => link.json.Serialize(new {
                name = "React", pages = new[] { new { name = "Main",
                    nodes = new object[] { new { id = 1, type = "colour", set = settings },
                        new { id = 2, type = "holdkey", set = new { key, @for = seconds } } },
                    wires = new[] { new { from = new object[] { 1, "" }, to = new object[] { 2, "" } } } } }
            });
            spec["graph"] = graph("a", .35);
            Response result = link.ReadResponse(spec, settings);
            if (result.Key != "a" || result.Ms != 350) throw new Exception("Incorrect response binding.");
            var review = link.json.Serialize(link.BlueprintPlan(new Dictionary<string, object> { { "graph", spec["graph"] } }));
            if (!review.Contains("response") || !review.Contains("350")) throw new Exception("No response preview.");
            Action<Action> deny = attempt =>
            {
                try { attempt(); }
                catch (McpRefused) { return; }
                throw new Exception("Invalid response or sighting accepted.");
            };
            foreach (string bad in new[] { graph("b", .2), graph("a", .01), graph("a", 1.01),
                graph("a", .1).Replace("holdkey", "holdmouse"), graph("a", .1).Replace("colour", "start") })
            {
                spec["graph"] = bad;
                deny(() => link.ReadResponse(spec, settings));
            }
            spec["graph"] = graph("a", .2);
            var other = new Dictionary<string, object>(settings);
            other["red"] = 10;
            deny(() => link.ReadResponse(spec, other));
            spec["expected"] = " ";
            deny(() => link.ReadResponse(spec, settings));
            string report = "";
            if (link.Reassess(settings, true, true, .98, ref report)) throw new Exception("Matched cue armed ordinary input.");
            link.attemptedResponse = result;
            if (link.Reassess(other, false, true, 0, ref report) || link.Reassess(settings, false, false, 0, ref report) ||
                link.attemptedResponse != result || link.interruptedCue != settings)
                throw new Exception("Response lost on another region or a menu.");
            if (link.Reassess(settings, true, true, .96, ref report) || !report.Contains(result.Expected) ||
                link.attemptedResponse != null || link.interruptedCue == null)
                throw new Exception("Persistent cue lost its comparison.");
            if (!link.Reassess(settings, false, true, .01, ref report) || link.interruptedCue != null)
                throw new Exception("Fresh clear view did not release the stop.");
            string timeout = "Held input timed out";
            string note = link.RecordInterruption("game_hold", timeout, false, true);
            if (!note.Contains("may already") || link.RecordInterruption("game_key", "Denied", false, false) != "Denied")
                throw new Exception("Confused an issued input and a denied attempt.");
            report = "";
            if (link.Reassess(null, false, false, 0, ref report) || link.lastInterruption == null)
                throw new Exception("Menu consumed a delivery reminder.");
            report = "";
            if (!link.Reassess(null, false, true, 0, ref report) || link.lastInterruption != null ||
                !report.Contains("game_hold") || !report.Contains(timeout) || !report.Contains("Outcome unknown"))
                throw new Exception("No recovery context on the next fresh view.");
            if (link.unresolvedInput) throw new Exception("Fresh view kept the delivery flag.");
            link.inspectOnReconnect = link.unresolvedInput = true;
            report = "";
            if (link.Reassess(null, false, false, 0, ref report) || !link.inspectOnReconnect ||
                link.Reassess(settings, true, true, .9, ref report) || !link.unresolvedInput ||
                link.Reassess(other, false, true, 0, ref report) || !link.inspectOnReconnect)
                throw new Exception("Restricted view consumed the reconnect check.");
            report = "";
            if (link.Reassess(settings, false, true, 0, ref report) || !report.Contains(ReconnectNote) ||
                link.inspectOnReconnect || link.unresolvedInput)
                throw new Exception("First reconnect inspection did not stop ordinary input.");
            report = "";
            if (!link.Reassess(null, false, true, 0, ref report) || report.Contains(ReconnectNote))
                throw new Exception("Reconnect reminder persisted into a second fresh view.");
            link.reflexUntil = 5000;
            if (link.TakeView() >= 0 || link.reflexUntil >= 0) throw new Exception("Reflex authorised another action.");
            Func<string, int, string, int, long, Dictionary<string, object>> compare = (area, count, target, health, time) =>
            {
                var args = new Dictionary<string, object> { { "area", area }, { "count", count } };
                if (target != null) { args.Add("target", target); args.Add("health", health); }
                var envelope = SkillsData.Fields(link.json.DeserializeObject(link.json.Serialize(link.CompareSightings(args, time))));
                return link.json.Deserialize<Dictionary<string, object>>((string)SkillsData.Fields(SkillsData.Items(envelope["content"])[0])["text"]);
            };
            if (compare("west", 5, "one", 60, 1)["possibleHealing"] != null ||
                !true.Equals(compare("west", 2, "one", 70, 1001)["possibleHealing"]) ||
                compare("east", 2, "one", 90, 2001)["countChange"] != null) throw new Exception("Sighting scope failed.");
            var more = compare("west", 4, "two", 100, 3001);
            if (!true.Equals(more["moreVisible"]) || more["possibleHealing"] != null || !5.Equals(more["peakVisible"]) ||
                !"unknown".Equals(more["cause"]) || !false.Equals(more["verified"]) ||
                compare("west", 7, null, 0, 304000)["countChange"] != null || link.process != null)
                throw new Exception("Arrival misread as healing or stale sighting reused.");
            deny(() => compare("west", 0, "two", 90, 305000));
            deny(() => compare("west", -1, null, 0, 305000));
        }

        private static void CheckStudyFocus(Dictionary<string, object> settings, bool below)
        {
            // Four quarters of 64 samples each. Only the selected quarter
            // stays clear on the last lookalike. No screen access.
            foreach (int area in new[] { 0, 1, 2, 3 })
            foreach (string test in new[] { "distinct", "repeat", "failed", "tie", "late repeat", "missing" })
            foreach (bool scoped in new[] { false, true })
            {
                var link = new OfflineGame { seenArea = new Rectangle(0, 0, 16, 16) };
                var panel = scoped ? PanelArea(new Dictionary<string, object> {
                    { "left", .1 }, { "top", .2 }, { "width", .8 }, { "height", .6 } }) : null;
                var view = new Screen { Items = new List<ReadWord> {
                    new ReadWord { Text = "OPEN", Box = new Rectangle(3,4,5,2) },
                    new ReadWord { Text = "One", Box = new Rectangle(3,8,3,2) },
                    new ReadWord { Text = "Two", Box = new Rectangle(9,8,3,2) }
                } };
                int step = 0;
                Func<int, int, bool, string> add = (inside, rest, warning) =>
                {
                    var cue = SkillsCue.StopOn(settings);
                    var frame = new SkillsFrame { Width = 16, Height = 16, Stride = 64, Bgra = new byte[1024] };
                    for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        int index = (y / 8) * 2 + x / 8;
                        int amount = index == area || test == "tie" && index == (area ^ 1) ? inside : rest;
                        if (((y % 8) * 8 + x % 8 < amount) != below)
                            frame.Bgra[y * frame.Stride + x * 4 + 2] = 200;
                    }
                    var bytes = new List<byte>();
                    cue.Observe(frame, link.seenArea, bytes);
                    link.OfferInArea("check", cue, settings, bytes, ++step, 1, scoped ? "OPEN" : null, view, null, panel);
                    var study = link.cueStudy;
                    string digest = test == "missing" && step == 4 ? "stale" : study.Digest;
                    return study.Trial.Label(digest, study.Share, warning);
                };
                add(58, 35, true);
                add(54, 34, true);
                add(5, 16, false);
                add(test == "repeat" ? 58 : 56, 36, true);
                add(test == "failed" ? 61 : 6, 17, false);
                var trial = link.cueStudy.Trial;
                if (!trial.Ready || trial.InspectNext != null)
                    throw new Exception("A regional hypothesis changed the whole-area draft.");
                // Both matching quarters raise the fitted whole-area cutoff
                // in the tie case. Cross that cutoff on the final challenge too.
                string next = add(test == "late repeat" ? 6 : test == "tie" ? 50 : 7, 60, false);
                string name = new[] { "top left", "top right", "bottom left", "bottom right" }[area];
                bool expected = test == "distinct";
                if (!trial.Blocked || trial.Suggested != null || (trial.InspectNext != null) != expected ||
                    expected && (trial.InspectNext != name || !next.Contains(name) || !next.Contains("new study")))
                    throw new Exception("Unjustified or lost observation advice. " + test + " " + name + " " + next);
                link.CueReply(false, next);
                var previous = link.cueStudy;
                if ((previous.NextLook != null) != expected) throw new Exception("Missing or unsolicited observation reference.");
                if (!expected) continue;
                var request = new Dictionary<string, object> { { "reference", previous.NextLook } };
                var plan = link.StudyLook(request, step + 1, 1);
                var region = (Dictionary<string, object>)plan["stopOn"];
                var wanted = new Dictionary<string, object>(settings);
                wanted["left"] = area % 2 * .5;
                wanted["top"] = area / 2 * .5;
                wanted["width"] = wanted["height"] = .5;
                if (plan.Count != (scoped ? 4 : 2) ||
                    scoped && ((string)plan["studyText"] != "OPEN" ||
                        link.json.Serialize(plan["studyPanel"]) != link.json.Serialize(panel)) ||
                    (string)plan["study"] == "check" || !SameCue(region, wanted) ||
                    !SameCue(previous.Settings, settings) || link.cueStudy != null || previous.NextLook != null ||
                    link.viewUntil >= 0 || link.reflexUntil >= 0)
                    throw new Exception("Study changed the original, lost the area or granted input.");
                try { link.StudyLook(request, step + 2, 1); throw new Exception("Reused an observation reference."); }
                catch (McpRefused) { }
            }
        }

        private static void CheckPanelRecovery(Dictionary<string, object> settings)
        {
            var link = new OfflineGame { game = "demo", seenArea = new Rectangle(0, 0, 640, 360) };
            var area = PanelArea(new Dictionary<string, object> { { "left", 0 }, { "top", 0 }, { "width", 1 }, { "height", 1 } });
            var cue = SkillsCue.StopOn(settings);
            var view = new Screen { Items = new List<ReadWord> {
                new ReadWord { Text = "Heading", Box = new Rectangle(20,20,80,12) },
                new ReadWord { Text = "Left side", Box = new Rectangle(20,75,78,12) },
                new ReadWord { Text = "1", Box = new Rectangle(160,75,30,12) }
            } };
            Func<string> offer = () => link.OfferInArea("study", cue, settings, new List<byte> { 1 }, 1, 1, "HEADING", view, null, area);
            if (offer() != null) throw new Exception("Numeric hint supplied missing panel evidence.");
            view.Items[2].Text = "Right";
            var sample = offer();
            var study = link.cueStudy;
            if (sample == null) throw new Exception("Lost a plausible panel.");
            var args = new Dictionary<string, object> { { "reading", "Heading" }, { "first", "Left" }, { "second", "Right" } };
            if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Truncated phrase recognised.");
            string reply = link.json.Serialize(link.PanelRefusal());
            if (study.NextLook == null || !reply.Contains(study.NextLook) || !reply.Contains("isError") ||
                reply.Contains("Left") || reply.Contains(sample) || reply.Contains("share") || reply.Contains("warning") ||
                !study.Heading.IsEmpty || study.Trial.Count != 0 || study.Sample != null)
                throw new Exception("An unsupported claim leaked evidence or lost recovery.");
            var proposed = study.ProposedHeading;
            var next = link.StudyLook(new Dictionary<string, object> { { "reference", study.NextLook } }, 2, 1);
            if ((string)next["study"] != "study" || !next.ContainsKey("studyPanel") ||
                link.json.Serialize(next["studyPanel"]) != link.json.Serialize(area) || sample == offer())
                throw new Exception("Panel recovery changed scope or reused the sample.");
            using (var picture = new Bitmap(640, 360))
            {
                using (var ink = Graphics.FromImage(picture))
                {
                    ink.Clear(Color.Black);
                    ink.FillRectangle(Brushes.Red, view.Items[0].Box);
                    ink.FillRectangle(Brushes.Green, view.Items[1].Box);
                    ink.FillRectangle(Brushes.Blue, view.Items[2].Box);
                }
                var zoom = PanelZoom(study, proposed, view, picture);
                if (zoom == null || study.ProposedHeading != null || PanelZoom(study, null, view, picture) != null)
                    throw new Exception("Missing, unsolicited or retained panel detail.");
                using (var stream = new MemoryStream(zoom))
                using (var bitmap = new Bitmap(stream))
                    if (bitmap.GetPixel(300, 50).R != 255 || bitmap.GetPixel(300, 150).G != 128 ||
                        bitmap.GetPixel(300, 250).B != 255) throw new Exception("Mixed panel regions.");
                view.Items[0].Box = new Rectangle(60,20,80,12);
                offer();
                if (PanelZoom(study, proposed, view, picture) != null) throw new Exception("Stale heading position.");
                view.Items[0].Box = new Rectangle(20,20,80,12);
                view.Items[0].Text = "Changed";
                offer();
                if (PanelZoom(study, proposed, view, picture) != null) throw new Exception("Different heading.");
                view.Items[0].Text = "Heading";
                offer();
            }
            if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Repeated guess counted.");
            if (!link.json.Serialize(link.PanelRefusal()).Contains("demonstration") || study.NextLook != null)
                throw new Exception("Repeated failures kept requesting observations.");
            offer();
            args["first"] = "Left side";
            if (ReadStudyExample(study, "read", args) != true) throw new Exception("Valid recovery was refused.");
            study.Trial.Label(study.Digest, .6, true);
            offer();
            args["first"] = "Right";
            if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Repeated phrase counted.");
            link.PanelRefusal();
            if (study.NextLook == null) throw new Exception("New evidence did not allow a new correction.");
            view.Items[2].Text = "Left side";
            if (offer() != null || study.Sample != null || study.NextLook != null || study.Trial.Count != 1)
                throw new Exception("Impossible view kept a token or lost progress.");
            view.Items[2].Text = "Right";
            offer();
            args["reading"] = "Elsewhere";
            if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Ghost heading counted.");
            link.PanelRefusal();
            if (study.NextLook != null) throw new Exception("Retried an absent heading.");
            link.cueStudy = null;
            view.Items.Add(new ReadWord { Text = "Heading", Box = new Rectangle(32,165,80,12) });
            view.Items.Add(new ReadWord { Text = "Another", Box = new Rectangle(20,45,80,12) });
            offer();
            args["reading"] = "Heading";
            if (ReadStudyExample(link.cueStudy, "read", args).HasValue ||
                !link.json.Serialize(link.PanelRefusal()).Contains("more than once") ||
                link.cueStudy.NextLook != null || link.cueStudy.Panel != area || !link.cueStudy.Heading.IsEmpty)
                throw new Exception("Resolved a repeated heading without review.");
            view.Items[3].Text = "Footer";
            offer();
            if (ReadStudyExample(link.cueStudy, "read", args).HasValue)
                throw new Exception("Accepted duplicate supporting words.");
            link.interruptedCue = settings;
            link.PanelRefusal();
            if (link.cueStudy.NextLook != null) throw new Exception("Offered recovery during an interruption.");
        }

        private static void CheckPanelArea(Dictionary<string, object> settings)
        {
            CheckPanelRecovery(settings);
            var link = new OfflineGame { game = "demo", seenArea = new Rectangle(90, 50, 640, 360) };
            var cue = SkillsCue.StopOn(settings);
            var region = new Dictionary<string, object> { { "left", .1 }, { "top", .2 }, { "width", .8 }, { "height", .6 } };
            foreach (object bad in new object[] { null, "1", true, double.NaN, -1, 0, 1, .95 })
            {
                var request = new Dictionary<string, object>(region);
                request["width"] = bad;
                try { PanelArea(request); throw new Exception("Accepted malformed panel bounds."); }
                catch (McpRefused) { }
            }
            var area = PanelArea(region);
            if (!InsidePanel(new Rectangle(20, 14, 70, 42), area, new Size(100, 70)) ||
                InsidePanel(new Rectangle(20, 14, 71, 42), area, new Size(100, 70)))
                throw new Exception("Panel boundary crossed a pixel.");
            var view = new Screen { Items = new List<ReadWord> {
                new ReadWord { Text = "OPEN", Box = new Rectangle(80,10,40,12) },
                new ReadWord { Text = "OPEN", Box = new Rectangle(80,82,40,12) },
                new ReadWord { Text = "Tools", Box = new Rectangle(80,124,60,15) },
                new ReadWord { Text = "Search", Box = new Rectangle(250,124,60,15) },
                new ReadWord { Text = "Edge", Box = new Rectangle(550,124,40,15) },
                new ReadWord { Text = "1", Box = new Rectangle(250,185,10,14) }
            } };
            Action offer = () => link.OfferInArea("study", cue, settings, new List<byte> { 1 }, 1, 1, "OPEN", view, null, area);
            offer();
            var study = link.cueStudy;
            var skip = new Dictionary<string, object> { { "label", "skip" }, { "sample", study.Sample } };
            link.LabelCue(skip);
            try { link.LabelCue(skip); throw new Exception("Reused a skipped panel sample."); }
            catch (McpRefused) { }
            if (study.Trial.Count != 0 || study.Sample != null) throw new Exception("A skip counted as panel evidence.");
            offer();
            var args = new Dictionary<string, object> { { "reading", "open" }, { "first", "Tools" }, { "second", "Search" } };
            foreach (string bad in new[] { null, "Unknown", "tools", "OPEN", "Edge", "1" })
            {
                args["second"] = bad;
                if (ReadStudyExample(study, "read", args).HasValue || !study.Heading.IsEmpty)
                    throw new Exception("Unsupported phrase established a panel heading.");
            }
            args["second"] = "Search";
            Rectangle original = view.Items[3].Box;
            foreach (var invalid in new[] { view.Items[2].Box, new Rectangle(230,80,40,12), new Rectangle(230,300,40,12) })
            {
                view.Items[3].Box = invalid;
                offer();
                if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Overlapping or outside panel label.");
            }
            view.Items[3].Box = original;
            view.Items.Add(new ReadWord { Text = "Search", Box = new Rectangle(190,166,40,12) });
            offer();
            if (ReadStudyExample(study, "read", args).HasValue) throw new Exception("Ambiguous panel label.");
            view.Items[6].Text = "Other";
            offer();
            if (ReadStudyExample(study, "read", args) != true || study.Heading != view.Items[1].Box)
                throw new Exception("Lost panel under matching window title.");
            view.Items[1].Text = "CLOSED";
            args["reading"] = "closed";
            offer();
            if (ReadStudyExample(study, "read", args) != false) throw new Exception("Lost a supported clear panel.");
            study.NextLook = "once";
            var next = link.StudyLook(new Dictionary<string, object> { { "reference", "once" } }, 2, 1);
            if (link.json.Serialize(next["studyPanel"]) != link.json.Serialize(area))
                throw new Exception("Panel moved with follow-up.");
            region["left"] = .15;
            area = PanelArea(region);
            offer();
            if (link.cueStudy == study || ReadStudyExample(link.cueStudy, "read", args).HasValue)
                throw new Exception("Transferred a panel heading to a different area.");
            study = link.cueStudy;
            link.OfferCue("study", cue, settings, new List<byte> { 1 }, 1, 1, "OPEN", view);
            if (study == link.cueStudy || ReadStudyExample(link.cueStudy, "read", args).HasValue)
                throw new Exception("Lost panel requirement on a previous comparison.");
        }

        private static void CheckStudyReference(Dictionary<string, object> settings)
        {
            CheckPanelArea(settings);
            var gate = new OfflineGame();
            gate.RequireStudyView(true, 10, 5010, 1, 1, true);
            foreach (string stale in new[] { "moved", "expired", "generation", "privacy" })
            {
                gate.viewUntil = gate.reflexUntil = 100;
                gate.cueStudy = new CueStudy();
                try
                {
                    gate.RequireStudyView(stale != "moved", 10, stale == "expired" ? 5011 : 200,
                        1, stale == "generation" ? 2 : 1, stale != "privacy");
                    throw new Exception("Returned private image or text after " + stale);
                }
                catch (McpRefused) { }
                if (gate.cueStudy != null || gate.reflexUntil >= 0 || gate.viewUntil >= 0)
                    throw new Exception("Failed study kept its scope or grants.");
            }
            foreach (string change in new[] { "continue", "time", "generation", "goal", "game", "window",
                "area", "interrupted", "mixed", "wrong", "reset", "unattached" })
            {
                var link = new OfflineGame { game = "private", goal = "inspect", seenArea = new Rectangle(0, 0, 640, 360) };
                var cue = SkillsCue.StopOn(settings);
                link.OfferCue("same", cue, settings, new List<byte> { 1 }, 1, 1);
                var prior = link.cueStudy;
                prior.Expected = "GO";
                prior.ShiftedClear = "WAIT";
                link.CueReply(true, prior.Trial.Label("a", .65, true));
                var args = new Dictionary<string, object> { { "reference", prior.NextLook } };
                if (change == "continue")
                {
                    var look = link.StudyLook(args, 2, 1);
                    if (look.Count != 4 || (string)look["study"] != "same" || (string)look["studyText"] != "GO" ||
                        (string)look["shiftedClearText"] != "WAIT" || link.cueStudy != prior ||
                        !SameCue((Dictionary<string, object>)look["stopOn"], settings))
                        throw new Exception("Further observation lost its original meaning.");
                }
                if (change == "goal") link.goal = "different";
                if (change == "game") link.game = "changed";
                if (change == "window") link.window = new IntPtr(2);
                if (change == "area") link.seenArea.Width++;
                if (change == "interrupted") link.interruptedCue = settings;
                if (change == "mixed") args.Add("stopOn", settings);
                if (change == "wrong") args["reference"] = "another";
                if (change == "reset") link.LabelCue(new Dictionary<string, object> { { "label", "reset" } });
                if (change == "unattached")
                {
                    link.viewUntil = link.reflexUntil = 100;
                    var result = link.McpAnswer("tools/call", new Dictionary<string, object> {
                        { "name", "game_study_look" }, { "arguments", args } });
                    if (!link.json.Serialize(result).Contains("isError") || link.cueStudy != null ||
                        link.process != null || link.viewUntil >= 0 || link.reflexUntil >= 0)
                        throw new Exception("Unattached follow-up carried an input grant.");
                    continue;
                }
                try
                {
                    link.StudyLook(args, change == "time" ? 30002 : 10, change == "generation" ? 2 : 1);
                    throw new Exception("Accepted invalid study reference " + change);
                }
                catch (McpRefused) { }
                if (link.cueStudy != null && prior.NextLook != null)
                    throw new Exception("Study reference survived use.");
            }
        }

        internal static void CheckCueStudy()
        {
            var settings = new Dictionary<string, object> {
                { "left", 0 }, { "top", 0 }, { "width", 1 }, { "height", 1 },
                { "red", 200 }, { "green", 10 }, { "blue", 20 }, { "tolerance", 22 },
                { "at least", .9 }, { "below", false }
            };
            CheckGuardedBlueprint(settings);
            CheckResponse(settings);
            CheckStudyReference(settings);
            foreach (bool below in new[] { false, true })
            {
                settings["below"] = below;
                settings["at least"] = below ? .1 : .9;
                CheckStudyFocus(settings, below);
                var cue = SkillsCue.StopOn(settings);
                Func<double,double> score = n => below ? 1 - n : n;
                Func<SkillsCue.ColourTrial> start = delegate
                {
                    var trial = new SkillsCue.ColourTrial(cue);
                    trial.Label("a", score(.8), true);
                    trial.Label("a", score(.8), true);
                    trial.Label("b", score(.7), true);
                    if (trial.Count != 2 || trial.Suggested.HasValue) throw new Exception("Repeated warning counted.");
                    return trial;
                };
                var test = start();
                test.Label("c", score(.2), false);
                test.Label("d", score(.72), true);
                if (test.Suggested.HasValue) throw new Exception("Skipped the clear check.");
                test.Label("e", score(.3), false);
                if (!test.Ready || Math.Abs(test.Suggested.Value - score(.69)) > .000001 ||
                    test.Pairs.Fixed != 1 || test.Pairs.BothRight != 1 || test.Pairs.Regressed != 0)
                    throw new Exception("Wrong reviewed threshold.");
                test.Label("extra", score(.94), true);
                test.Label("extra", score(.94), true);
                if (test.Count != 6 || test.Pairs.BothRight != 2) throw new Exception("Duplicate warning changed the comparison.");
                test.Label("lookalike", score(.85), false);
                if (!test.Blocked || test.Suggested.HasValue || test.Pairs.Regressed != 1 || test.Pairs.Fixed != 1)
                    throw new Exception("Late counterexample kept an edit.");
                test = start();
                test.Label("c", score(.2), false);
                test.Label("d", score(.98), true);
                test.Label("e", score(.25), false);
                if (!test.Ready || test.Pairs.Fixed != 0 || test.Pairs.BothRight != 2)
                    throw new Exception("Agreement earned a gain.");
                for (int j = 0; j < 7; j++) test.Label("later" + j, score(.96), true);
                if (!test.Ready || test.Count != 10 || test.Pairs.BothRight != 7)
                    throw new Exception("Warning checks exceeded the example budget.");
                test.Label("over", score(.85), false);
                if (!test.Blocked || test.Suggested.HasValue || test.Count != 10)
                    throw new Exception("A full warning book ignored a contradiction.");
                test = start();
                test.Label("a", score(.8), false);
                if (!test.Blocked || test.Suggested.HasValue) throw new Exception("Contradiction kept an edit.");
                test = start();
                test.Label("c", score(.695), false);
                if (!test.Blocked) throw new Exception("Weak contrast accepted.");
                test = start();
                test.Label("c", score(.1), false);
                test.Label("d", score(.65), true);
                if (!test.Blocked) throw new Exception("Failed fresh check trained a new threshold.");
                test = start();
                test.Label("c", double.NaN, false);
                if (!test.Blocked) throw new Exception("Missing evidence counted as clear.");
                test = new SkillsCue.ColourTrial(cue);
                test.Label("empty", score(0), true);
                if (!test.Blocked) throw new Exception("Impossible warning encouraged more examples.");
                test = new SkillsCue.ColourTrial(cue);
                test.Label("full", score(1), false);
                if (!test.Blocked) throw new Exception("Impossible clear view encouraged more examples.");
                var link = new OfflineGame { seenArea = new Rectangle(0,0,1280,800) };
                var evidence = new List<byte> { 1, 2, 3 };
                string sample = link.OfferCue("bar", cue, settings, evidence, 0, 1);
                var before = link.cueStudy;
                if (link.OfferCue("bar", cue, settings, evidence, 1, 1) == sample || before != link.cueStudy)
                    throw new Exception("Changed study or reused sample.");
                link.OfferCue("bar", cue, settings, evidence, 2, 2);
                if (link.cueStudy == before) throw new Exception("Private session carried over.");
                before = link.cueStudy;
                link.OfferCue("other", cue, settings, evidence, 3, 2);
                if (link.cueStudy == before) throw new Exception("Different comparison inherited examples.");
                before = link.cueStudy;
                link.OfferCue("other", cue, settings, evidence, 120004, 2);
                if (link.cueStudy == before) throw new Exception("Expired examples carried over.");
                var panel = new Screen { Items = new List<ReadWord> {
                    new ReadWord { Text = "Danger", Box = new Rectangle(60,110,68,16) },
                    new ReadWord { Text = "Normal", Box = new Rectangle(60,440,68,16) }
                } };
                link.OfferCue("bar", cue, settings, evidence, 120005, 2, "DANGER", panel);
                if (ReadLabel(link.cueStudy, "read", "Normal").HasValue ||
                    ReadLabel(link.cueStudy, "read", " danger ") != true ||
                    ReadLabel(link.cueStudy, "read", "Normal").HasValue ||
                    ReadLabel(link.cueStudy, "warning", "Danger").HasValue)
                    throw new Exception("Ambiguous text or caller guess counted.");
                panel.Items[0].Text = "Normal";
                link.OfferCue("bar", cue, settings, evidence, 120006, 2, "DANGER", panel);
                if (ReadLabel(link.cueStudy, "read", "Normal") != false ||
                    ReadLabel(link.cueStudy, "read", "Danger").HasValue ||
                    ReadLabel(link.cueStudy, "read", "Missing").HasValue)
                    throw new Exception("Absent text treated as evidence.");
                panel.Items[0] = new ReadWord { Text = "Row 2", Box = new Rectangle(60,135,68,16) };
                link.OfferCue("bar", cue, settings, evidence, 120007, 2, "DANGER", panel);
                if (ReadLabel(link.cueStudy, "read", "Row 2").HasValue)
                    throw new Exception("A row below a missing warning counted as clear.");
                link.OfferCue("bar", cue, settings, evidence, 120008, 2, "DANGER", panel, "NORMAL");
                if (!link.cueStudy.Heading.IsEmpty || ReadLabel(link.cueStudy, "read", "Row 2").HasValue)
                    throw new Exception("Changing the alternative reused an anchor.");
                panel.Items[0] = new ReadWord { Text = "Danger", Box = new Rectangle(60,110,68,16) };
                link.OfferCue("bar", cue, settings, evidence, 120009, 2, "DANGER", panel, "NORMAL");
                if (ReadLabel(link.cueStudy, "read", "Danger") != true)
                    throw new Exception("Missing warning anchor.");
                panel.Items[0] = new ReadWord { Text = "Normal", Box = new Rectangle(60,135,68,16) };
                link.OfferCue("bar", cue, settings, evidence, 120010, 2, "DANGER", panel, "NORMAL");
                if (ReadLabel(link.cueStudy, "read", "Normal") != false)
                    throw new Exception("Explicit alternative lost.");
                panel.Items.Add(new ReadWord { Text = "Danger", Box = new Rectangle(60,110,68,16) });
                link.OfferCue("bar", cue, settings, evidence, 120011, 2, "DANGER", panel, "NORMAL");
                if (ReadLabel(link.cueStudy, "read", "Normal").HasValue)
                    throw new Exception("An alternative hid a visible warning.");
                link.LabelCue(new Dictionary<string, object> { { "label", "reset" } });
                if (link.cueStudy != null) throw new Exception("Comparison survived reset.");
            }
        }

        private static void CheckLinkDetail()
        {
            var link = new OfflineGame { game = "Test", selected = new GameLinkProfiles.Entry { Keys = "a" } };
            var tools = SkillsData.Items(link.json.DeserializeObject(link.json.Serialize(link.McpTools())))
                .Select(SkillsData.Fields).ToArray();
            var study = SkillsData.Fields(tools.Single(t => (string)t["name"] == "game_study_look")["inputSchema"]);
            if (!false.Equals(study["additionalProperties"]) ||
                SkillsData.Fields(study["properties"]).Keys.Single() != "reference" ||
                (string)SkillsData.Items(study["required"]).Single() != "reference")
                throw new Exception("Study look must accept only a reference.");
            var schema = SkillsData.Fields(tools.Single(t => (string)t["name"] == "game_look")["inputSchema"]);
            if (!false.Equals(schema["additionalProperties"]) ||
                !new HashSet<string>(LookFields).SetEquals(SkillsData.Fields(schema["properties"]).Keys))
                throw new Exception("Look fields and schema disagree.");
            // With no selected profile, only a well-formed request should reach the permission check.
            var locked = new OfflineGame { game = "Test" };
            Action<Dictionary<string, object>, string> verify = (fields, message) =>
            {
                fields.Add("name", "game_look");
                locked.NoteView(true, new Size(800, 600), 0);
                locked.reflexUntil = 5000;
                string answer = locked.json.Serialize(locked.McpAnswer("tools/call", fields));
                if (!answer.Contains(message) || locked.viewUntil >= 0 || locked.reflexUntil >= 0)
                    throw new Exception("Unexpected inspection response: " + answer);
            };
            verify(new Dictionary<string, object>(), "Game permission changed");
            verify(new Dictionary<string, object> { { "arguments", new Dictionary<string, object>() },
                { "_meta", new Dictionary<string, object>() } }, "Game permission changed");
            foreach (object invalid in new object[] { null, "{}", 1, new object[0] })
                verify(new Dictionary<string, object> { { "arguments", invalid } }, "arguments must be an object");
            foreach (string key in new[] { "x", "Detail", "details", "detail " })
                verify(new Dictionary<string, object> { { "arguments", new Dictionary<string, object> { { key, 1 } } } },
                    "Unknown game_look field");
            verify(new Dictionary<string, object> { { "detail", 1 } }, "Unknown game_look field");
            var box = new Dictionary<string, object> { { "pictureWidth", 1152 }, { "pictureHeight", 648 },
                { "x", 1151 }, { "y", 647 }, { "width", 1 }, { "height", 1 } };
            var detail = LinkDetail.Read(box);
            using (var frame = new Bitmap(1920, 1080))
            {
                using (var ink = Graphics.FromImage(frame)) ink.FillRectangle(Brushes.Red, 1913, 1073, 7, 7);
                var message = detail.Inspect(frame, new byte[] { 9 }, "full text");
                var parts = SkillsData.Items(SkillsData.Fields(link.json.DeserializeObject(link.json.Serialize(message)))["content"]);
                if (parts.Length != 3 || (string)SkillsData.Fields(parts[1])["data"] != "CQ==" ||
                    !((string)SkillsData.Fields(parts[2])["text"]).Contains("image 1 inspect x=243, y=243") ||
                    !((string)SkillsData.Fields(parts[2])["text"]).Contains("full text"))
                    throw new Exception("Detail lost its source or full text.");
                using (var bytes = new MemoryStream(Convert.FromBase64String((string)SkillsData.Fields(parts[0])["data"])))
                using (var crop = new Bitmap(bytes))
                    if (crop.Width != 320 || crop.Height != 320 || crop.GetPixel(160, 160).R < 240)
                        throw new Exception("Detail missed the scaled corner.");
                box["pictureHeight"] = 649;
                try { LinkDetail.Read(box).Inspect(frame, new byte[0], ""); throw new Exception("Changed picture accepted."); }
                catch (McpRefused) { }
                box["pictureHeight"] = 648;
            }
            foreach (var invalid in new object[] { 0, -1, 2, int.MaxValue, "1", true, 1.5, null })
            {
                box["width"] = invalid;
                try { LinkDetail.Read(box); throw new Exception("Invalid detail width accepted."); }
                catch (McpRefused) { }
            }
            box["width"] = 1;
            var args = new Dictionary<string, object> { { "detail", box } };
            foreach (string mode in new[] { "study", "key", "interrupted" })
            {
                link.inspectOnReconnect = link.unresolvedInput = true;
                link.interruptedCue = mode == "interrupted" ? new Dictionary<string, object>() : null;
                if (mode == "study") args.Add("study", "sample");
                link.NoteView(true, detail.Picture, 0);
                link.reflexUntil = 5000;
                try { link.McpCall(mode == "key" ? "game_key" : "game_look", args); throw new Exception("Mixed inspection accepted."); }
                catch (McpRefused e) { if (!e.Message.Contains("detail alone")) throw; }
                args.Remove("study");
                if (link.viewUntil >= 0 || link.reflexUntil >= 0 || !link.inspectOnReconnect || !link.unresolvedInput)
                    throw new Exception("Detail kept input permission or cleared recovery.");
            }
        }

        // Exercise the scheduler without attaching to a game or owning input.
        internal static void CheckLinkWatch()
        {
            CheckLinkDetail();
            CheckDetailExamples();
            var area = new Rectangle(20, 10, 800, 600);
            var moved = new Rectangle(24, 10, 800, 600);
            var point = new Point(225, 114);
            foreach (bool before in new[] { true, false })
            {
                if (!LinkAim(area, area, point, point, before, true) ||
                    LinkAim(area, moved, point, point, before, true) ||
                    LinkAim(area, area, point, new Point(228, 114), before, true) ||
                    LinkAim(area, area, point, point, before, false) == before)
                    throw new Exception("Borrowed target lost geometry or freshness checks.");
            }
            using (var blank = new Bitmap(area.Width, area.Height))
            {
                bool refusedBlank = false;
                try { SampleCue(blank, new SkillsFrame(), area, null); }
                catch (McpRefused) { refusedBlank = true; }
                if (!refusedBlank) throw new Exception("Blank stop cue frame accepted.");
            }
            int calls = 0;
            var watch = new LinkWatch(delegate { calls++; });
            watch.Check();
            if (calls != 1) throw new Exception("Stop cue preflight missing.");
            watch.AfterRelease();
            if (calls != 2) throw new Exception("No final look for a short tap.");
            Action<LinkWatch, string> refused = (probe, reason) =>
            {
                try { probe.Finish(); }
                catch (McpRefused e) { if (e.StopCue && !e.Matched && e.Message.Contains(reason)) return; throw; }
                throw new Exception("Stop cue failure lost at end of hold.");
            };
            var match = new LinkWatch(delegate { throw new McpRefused("visible", true, true); });
            bool triggered = false;
            try { match.Check(); }
            catch (McpRefused error) { triggered = error.Matched && error.StopCue; }
            if (!triggered) throw new Exception("No match passed to response.");
            var final = new LinkWatch(delegate { throw new McpRefused("visible"); });
            final.Poll();
            refused(final, "visible");
            var missing = new LinkWatch(delegate { throw new InvalidOperationException(); });
            missing.Poll();
            refused(missing, "failed");
            var slow = new LinkWatch(delegate { Thread.Sleep(600); });
            slow.Poll();
            refused(slow, "late");
        }
#endif

        private void Ready()
        {
            if (DateTime.UtcNow < pausedUntil) throw new McpRefused("Stopped by " + Computer.StopName + " or the player's own input. Moves start again in " + (int)Math.Ceiling((pausedUntil - DateTime.UtcNow).TotalSeconds) + " s.");
            if (process != null && Computer.Interrupted)
            {
                pausedUntil = DateTime.UtcNow.AddSeconds(30);
                string why = Computer.Why;
                Computer.Arm();
                throw new McpRefused(why + " Moves start again in 30 s.");
            }
            Attach();
            if (SkillsGuard.Front() != window) throw new McpRefused(game + " is not in front. The player clicks into it, then call again.");
        }

        private static object McpText(string text)
        {
            return new { content = new object[] { new { type = "text", text } } };
        }

        private static string McpString(Dictionary<string, object> a, string name, int most)
        {
            object value;
            string text = a.TryGetValue(name, out value) && value != null ? value.ToString().Trim() : "";
            if (text.Length == 0) throw new McpRefused(name + " is needed.");
            return text.Length > most ? text.Substring(0, most) : text;
        }

        private static int McpNumber(Dictionary<string, object> a, string name, int otherwise, int least, int most)
        {
            object value;
            int number;
            if (!a.TryGetValue(name, out value) || value == null) return otherwise;
            if (!int.TryParse(value.ToString(), out number)) throw new McpRefused(name + " is a whole number.");
            return Math.Max(least, Math.Min(most, number));
        }

        // A point in the picture game_look gave, scaled to the game window.
        private Point McpPoint(Dictionary<string, object> a)
        {
            var area = Computer.ClientArea(window);
            double scale = area.Width / (double)McpWidth;
            int x = McpNumber(a, "x", -1, -1, 100000), y = McpNumber(a, "y", -1, -1, 100000);
            var p = new Point((int)Math.Round(x * scale), (int)Math.Round(y * scale));
            if (x < 0 || y < 0 || p.X >= area.Width || p.Y >= area.Height) throw new McpRefused("That point is outside the picture.");
            return p;
        }
    }
}
