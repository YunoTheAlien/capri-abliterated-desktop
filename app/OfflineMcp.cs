using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    // Her game hands as an MCP server over stdio: another AI looks at the game and moves through the
    // pilot's own checks, and every move, goal and lesson is kept in her play folder for her to learn from.
    internal sealed partial class OfflineGame
    {
        // Keys a connected AI may press: movement, panels, her hand and the quick bar. Never the stop
        // key, Enter or the console keys, so chat and menus stay shut to it.
        private static readonly string[] McpKeys = { "w", "a", "s", "d", "e", "t", "tab", "q", "r", "f", "z", "x", "c", "m", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        private TextWriter rpc;
        private bool attached;
        private DateTime pausedUntil;
        private const int McpWidth = 1152;

        private sealed class McpRefused : Exception
        {
            internal McpRefused(string message) : base(message) { }
        }

        internal static int Serve(string[] args)
        {
            // One pilot per desktop session: a connected AI and her own runs never share the game.
            bool owner;
            using (var lease = new Mutex(true, @"Local\DesktopNeon.OfflineGame", out owner))
            {
                if (!owner) { Console.Error.WriteLine("Another offline game session is active"); return 3; }
                try { return new OfflineGame().ServeLines(args); }
                finally { lease.ReleaseMutex(); }
            }
        }

        // The Brain page's Game link: the folder a connected AI plays from, the same one Learn this game keeps for
        // the game, and the command that connects it, copied by Copy link command.
        internal static string LinkFolder(string game)
        {
            string place = GameNotes.Place(game);
            return place == null ? null : Path.Combine(GameNotes.Folder, "learning", Path.GetFileNameWithoutExtension(place));
        }

        internal static string LinkCommand(string exe, string playFolder)
        {
            return "claude mcp add desktopneon-game -- \"" + exe + "\" --game-mcp \"" + playFolder + "\"";
        }

        // Serves only while Game link is on in the settings.json of the install the folder belongs to, the first one
        // found going up from it, no more than five folders up.
        internal static bool LinkAllowed(string playFolder)
        {
            string at = playFolder;
            for (int up = 0; up <= 5 && !string.IsNullOrEmpty(at); up++, at = Path.GetDirectoryName(at))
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
            if (args.Length < 2) { Console.Error.WriteLine("Usage: --game-mcp <play folder> [Factorio|Riftbreaker|StarCraft II]"); return 2; }
            folder = Path.GetFullPath(args[1]);
            game = args.Length > 2 ? args[2] : "Factorio";
            if (new Uri(folder).IsUnc || Array.IndexOf(Names, game) < 0) return 2;
            if (!LinkAllowed(folder)) { Console.Error.WriteLine("Game link is off on her Brain page"); return 4; }
            Directory.CreateDirectory(folder);
            mode = "play";
            run = "mcp-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
            GameNotes.Folder = FileAt("notes");
            goal = File.Exists(FileAt("intent.txt")) ? Short(File.ReadAllText(FileAt("intent.txt")), 800) : "Play " + game + ".";
            freeplay = game == "Factorio" && Regex.IsMatch(goal, @"\bfreeplay\b", RegexOptions.IgnoreCase);
            skillFile = FileAt("skills-" + SkillsLessons.Id(game + "\n" + goal).Substring(0, 16) + ".jsonl");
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
                catch (ArgumentException) { Send(new { jsonrpc = "2.0", id = (object)null, error = new { code = -32700, message = "Parse error" } }); continue; }
                object id;
                if (message == null || !message.TryGetValue("id", out id) || id == null) continue;
                string method = message.ContainsKey("method") ? message["method"] as string : null;
                var parameters = message.ContainsKey("params") ? message["params"] as Dictionary<string, object> : null;
                if (method == "tools/call" && !LinkAllowed(folder))
                {
                    Send(new { jsonrpc = "2.0", id, error = new { code = -32000, message = "Game link is off on her Brain page" } });
                    return 4;
                }
                object result = McpAnswer(method, parameters ?? new Dictionary<string, object>());
                if (result == null) Send(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found: " + method } });
                else Send(new { jsonrpc = "2.0", id, result });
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
                        capabilities = new { tools = new { } },
                        serverInfo = new { name = "desktopneon-game", version = "1" },
                        instructions = "DesktopNeon's game hands for " + game + ". Call game_look first; clicks and holds take coordinates in the picture game_look returns. " +
                            "The game must be in front. Esc in the game, or the player's own mouse or keys, stops every move for 30 seconds. " +
                            "Moves go through her checks and are kept in her play folder; record what worked with game_lesson and finished goals with game_goal_done so she learns from it."
                    };
                case "ping": return new { };
                case "tools/list": return new { tools = McpTools() };
                case "tools/call":
                    string name = p.ContainsKey("name") ? p["name"] as string : null;
                    var arguments = p.ContainsKey("arguments") ? p["arguments"] as Dictionary<string, object> : null;
                    try { return McpCall(name, arguments ?? new Dictionary<string, object>()); }
                    catch (Exception e)
                    {
                        if (!(e is McpRefused || e is InvalidOperationException || e is ArgumentException || e is IOException)) throw;
                        if (e is InvalidOperationException) attached = attached && !Regex.IsMatch(e.Message, @"window|game closed|job ended|minimised");
                        Log("mcp-refused", new { tool = name, why = e.Message });
                        return new { content = new object[] { new { type = "text", text = e.Message } }, isError = true };
                    }
                default: return null;
            }
        }

        private static object McpTool(string name, string description, object properties, params string[] required)
        {
            return new { name, description, inputSchema = new { type = "object", properties, required } };
        }

        private static object[] McpTools()
        {
            var point = new { type = "integer", minimum = 0 };
            var why = new { type = "string", description = "What this move is for, kept in her log" };
            return new[]
            {
                McpTool("game_look", "The game window now: a picture and the text read off it. Coordinates for clicks are in this picture.", new { }),
                McpTool("game_key", "Press or hold a key in the game: w a s d move, e inventory, t technologies, tab map, q clears or picks the hand, r rotates, 0-9 quick bar.",
                    new { key = new { type = "string", @enum = McpKeys }, ms = new { type = "integer", minimum = 50, maximum = 9000, description = "How long to hold it, default 100" }, why }, "key"),
                McpTool("game_click", "Click at a point in the last picture. shift moves a whole stack between panels.",
                    new { x = point, y = point, button = new { type = "string", @enum = new[] { "left", "right" } }, shift = new { type = "boolean" }, why }, "x", "y"),
                McpTool("game_hold", "Hold a mouse button at a point in the last picture, for mining (right) or building in a line (left).",
                    new { x = point, y = point, button = new { type = "string", @enum = new[] { "left", "right" } }, ms = new { type = "integer", minimum = 100, maximum = 6000 }, why }, "x", "y", "ms"),
                McpTool("game_hover", "Move the mouse to a point in the last picture and read the tooltip there.", new { x = point, y = point }, "x", "y"),
                McpTool("game_stock", "Take stock: what she holds and what stands placed around her (Factorio freeplay).", new { }),
                McpTool("game_goals", "Her goal list for this game, in order, with what each needs and how a player does it.", new { }),
                McpTool("game_goal_done", "Mark one of her goals done, once the screen has shown it.",
                    new { id = new { type = "string" }, evidence = new { type = "string", description = "What on screen showed it done" } }, "id", "evidence"),
                McpTool("game_lesson", "Record a lesson for her: what was seen, what was done and what showed it worked or not.",
                    new { cue = new { type = "string" }, action = new { type = "string" }, marker = new { type = "string", description = "What showed the result" }, worked = new { type = "boolean" } }, "cue", "action", "marker", "worked")
            };
        }

        private object McpCall(string tool, Dictionary<string, object> a)
        {
            turn++;
            Log("mcp", new { tool, arguments = a });
            if (tool == "game_goals") return McpText(McpGoals());
            if (tool == "game_lesson")
            {
                Learn(McpString(a, "cue", 120), McpString(a, "action", 200), McpString(a, "marker", 200), a.ContainsKey("worked") && a["worked"] is bool && (bool)a["worked"]);
                return McpText("Kept.");
            }
            if (tool == "game_goal_done")
            {
                Attach();
                string id = McpString(a, "id", 60);
                if (goals == null || !goals.Any(g => g.id == id)) throw new McpRefused("No goal " + id + " on her list. game_goals lists them.");
                GoalDone(id, "Connected AI: " + McpString(a, "evidence", 300));
                return McpText("Goal " + id + " done. " + McpGoals());
            }
            // A key or button she never lets another AI use is refused before the game is even looked at.
            if (tool == "game_key" && !McpKeys.Contains(McpString(a, "key", 8).ToLowerInvariant())) throw new McpRefused("Key " + McpString(a, "key", 8) + " is not one she lets another AI press.");
            if ((tool == "game_click" || tool == "game_hold") && a.ContainsKey("button") && !new[] { "left", "right" }.Contains(McpString(a, "button", 6))) throw new McpRefused("Button is left or right.");
            Ready();
            if (tool == "game_look")
            {
                using (Bitmap frame = Frame())
                {
                    Screen view = Inspect(frame);
                    string where = MapOpen(view) ? "map open" : Character(view) ? "inventory open" : World(view) ? "in the world" : Unsafe(view) ? "a menu is open: nothing will be pressed until it closes" : "unclear";
                    return new
                    {
                        content = new object[]
                        {
                            new { type = "image", data = Convert.ToBase64String(view.Jpeg), mimeType = "image/jpeg" },
                            new { type = "text", text = "Picture " + McpWidth + "x" + (int)Math.Round(McpWidth * (double)frame.Height / frame.Width) + " of the game window, " + where + ". Text read off the screen:\n" + view.Text }
                        }
                    };
                }
            }
            RequireGameScreen(ReadNow());
            if (tool == "game_hover")
            {
                bool green;
                Screen hint = Hover(McpPoint(a), 400, out green);
                return McpText((green ? "A green placing preview is under the mouse.\n" : "") + hint.Text);
            }
            if (tool == "game_stock")
            {
                if (!freeplay || goals == null) throw new McpRefused("Taking stock is for Factorio freeplay.");
                using (Bitmap frame = Frame()) TakeStock(frame.Size);
                return McpText(stockNote);
            }
            string purpose = "Connected AI: " + (a.ContainsKey("why") ? McpString(a, "why", 120) : tool);
            if (tool == "game_key")
            {
                string key = McpString(a, "key", 8).ToLowerInvariant();
                if (!McpKeys.Contains(key)) throw new McpRefused("Key " + key + " is not one she lets another AI press.");
                MapKey(key, McpNumber(a, "ms", 100, 50, 9000), purpose);
                return McpText("Pressed " + key + ".");
            }
            if (tool == "game_click")
            {
                string button = a.ContainsKey("button") ? McpString(a, "button", 6) : "left";
                if (button != "left" && button != "right") throw new McpRefused("Button is left or right.");
                Point at = McpPoint(a);
                bool shift = a.ContainsKey("shift") && a["shift"] is bool && (bool)a["shift"];
                Log("attempt", new { action = shift ? "transfer" : "click", button, x = at.X, y = at.Y, objective = purpose });
                Input(button, at, null, 100, shift);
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
                Input(button, at, null, ms);
                return McpText("Held " + button + " for " + ms + " ms.");
            }
            throw new McpRefused("No tool " + tool + ".");
        }

        // The game is found and set up once, and again whenever its window changes.
        private void Attach()
        {
            if (attached && process != null && !process.HasExited && process.MainWindowHandle == window) return;
            int app = Array.IndexOf(Names, game);
            Process found = Process.GetProcessesByName(Programs[app]).FirstOrDefault(x => x.MainWindowHandle != IntPtr.Zero);
            if (found == null) throw new McpRefused(game + " is not open.");
            process = found;
            exe = process.MainModule.FileName;
            window = process.MainWindowHandle;
            title = process.MainWindowTitle;
            string dir = Path.GetDirectoryName(exe);
            root = (app == 0 ? Path.GetFullPath(Path.Combine(dir, "..", "..")) : dir).TrimEnd('\\') + "\\";
            job = new SkillsJob(game, window);
            if (File.Exists(FileAt("stopkey.txt"))) UseStopKey(File.ReadAllText(FileAt("stopkey.txt")).Trim().ToLowerInvariant());
            Computer.Escape = delegate { return (GetAsyncKeyState(Computer.StopKey) & 0x8000) != 0 && SkillsGuard.Front() == window; };
            Computer.Arm();
            if (!attached)
            {
                StartEyes();
                if (freeplay) { LoadPalette(); SeedEyes(); LoadGoals(); }
            }
            attached = true;
            Log("window", new { game, pid = process.Id, area = Computer.ClientArea(window).ToString(), by = "connected AI" });
        }

        // Before any move: the stop key pauses every move for 30 seconds, and the game must be in front.
        private static void RequireGameScreen(Screen view)
        {
            if (Unsafe(view)) throw new McpRefused("The game screen is unreadable or a menu is open. Nothing was pressed.");
        }

        private void Ready()
        {
            if (DateTime.UtcNow < pausedUntil) throw new McpRefused("Stopped by " + Computer.StopName + " or the player's own input. Moves start again in " + (int)Math.Ceiling((pausedUntil - DateTime.UtcNow).TotalSeconds) + " s.");
            Attach();
            if (Computer.Interrupted)
            {
                pausedUntil = DateTime.UtcNow.AddSeconds(30);
                string why = Computer.Why;
                Computer.Arm();
                throw new McpRefused(why + " Moves start again in 30 s.");
            }
            if (SkillsGuard.Front() != window) { SetForegroundWindow(window); Thread.Sleep(400); }
            if (SkillsGuard.Front() != window) throw new McpRefused(game + " is not in front. The player clicks into it, then call again.");
        }

        private string McpGoals()
        {
            if (goals == null) { if (freeplay) LoadGoals(); if (goals == null) return "No goal list for " + game + " yet."; }
            var text = new StringBuilder();
            foreach (var g in goals)
                text.Append((goalsDone.ContainsKey(g.id) ? "[done] " : Goal == g ? "[current] " : "[open] ") + g.id + ": " + g.says + (string.IsNullOrEmpty(g.how) || goalsDone.ContainsKey(g.id) ? "" : " How: " + g.how) + "\n");
            return text.ToString();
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
