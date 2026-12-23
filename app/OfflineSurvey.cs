using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        // A survey before any play: every key the game declares, then each menu opened, read and closed in turn.
        // Reading only: nothing in a menu is clicked, and the world must show twice before the next menu opens.
        private static readonly string[][] FactorioMenus =
        {
            new[] { "e", "Inventory and crafting", @"\b(crafting|character)\b" },
            new[] { "t", "Technology", @"\b(technology tree|research queue)\b" },
            new[] { "m", "Map", @"\b(remote view|add tag)\b" },
        };

        private readonly List<string> surveyKeys = new List<string>();
        private readonly List<string> surveyMenus = new List<string>();

        // Factorio's control settings: each binding as the game names it, the player's own and the defaults alike.
        private void SurveyKeys()
        {
            string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Factorio\config\config.ini");
            if (!File.Exists(settings)) { Log("unconfirmed", "No control settings found. Keys come from the guide."); return; }
            bool controls = false;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string row in File.ReadLines(settings))
            {
                string line = row.Trim();
                if (line.StartsWith("[")) { controls = line.StartsWith("[controls]", StringComparison.OrdinalIgnoreCase); continue; }
                if (!controls) continue;
                Match binding = Regex.Match(line, @"^(;?)\s*([a-z0-9-]+)=(.*)$");
                if (!binding.Success || binding.Groups[3].Value.Trim().Length == 0 || !seen.Add(binding.Groups[2].Value)) continue;
                bound[binding.Groups[2].Value] = binding.Groups[3].Value.Trim();
                // Played with keyboard and mouse: a controller's bindings are left out.
                if (binding.Groups[2].Value.EndsWith("-controller") || binding.Groups[3].Value.Contains("controller-")) continue;
                string keys = binding.Groups[3].Value.Trim().Replace("mouse-button-1", "left click").Replace("mouse-button-2", "right click").Replace("mouse-button-3", "middle click");
                surveyKeys.Add(binding.Groups[2].Value.Replace('-', ' ') + " = " + keys + (binding.Groups[1].Value.Length == 0 ? " (set by the player)" : ""));
            }
            Log("survey-keys", new { count = surveyKeys.Count });
            ChooseStopKey();
        }

        private readonly Dictionary<string, string> bound = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string stopNote = "";

        // A game that binds Esc gets Backspace as her stop key, or Enter when Backspace is bound
        // too, so she can still press Esc for its menus. Kept per game for play to use.
        private void ChooseStopKey()
        {
            // Keys bound only off the play screen (mod lists, the map editor, debug views) don't count.
            Func<string, string[]> users = key => bound.Where(b => !Regex.IsMatch(b.Key, @"(^|-)(mods?|editor|debug)(-|$)") && Regex.IsMatch(b.Value, @"(^|[\s+])(" + key + @")($|[\s+])", RegexOptions.IgnoreCase)).Select(b => b.Key.Replace('-', ' ')).ToArray();
            string[] esc = users("ESCAPE"), back = users("BACKSPACE"), enter = users("RETURN|ENTER");
            // A game's own menu may open only with Esc, so once the game binds Esc it is never the stop key.
            string stop = esc.Length == 0 ? "esc" : back.Length == 0 ? "backspace" : enter.Length == 0 ? "enter" : "backspace";
            File.WriteAllText(FileAt("stopkey.txt"), stop, Utf8);
            UseStopKey(stop);
            stopNote = Computer.StopName + (esc.Length == 0 ? ": the game binds nothing to Esc." :
                back.Length > 0 && enter.Length > 0 ? ": the game binds Esc, Backspace (" + string.Join(", ", back.Take(3)) + ") and Enter, so Backspace stops her and its own use is given up while she plays." :
                ": the game binds Esc to " + string.Join(", ", esc.Take(4)) + ", so she may press Esc and " + Computer.StopName + " stops her.");
            Log("stop-key", new { stop, escUsers = esc, backspaceUsers = back, enterUsers = enter });
        }

        internal static void UseStopKey(string stop)
        {
            Computer.StopKey = stop == "backspace" ? (short)0x08 : stop == "enter" ? (short)0x0D : (short)0x1B;
            Computer.StopName = stop == "backspace" ? "Backspace" : stop == "enter" ? "Enter" : "Esc";
        }

        private void SurveyMenus()
        {
            var menus = FactorioMenus.ToList();
            if (Computer.StopKey != 0x1B) menus.Add(new[] { "esc", "Pause menu", @"\b(save game|exit to menu|quit game|controls)\b" });
            foreach (string[] menu in menus)
            {
                Screen before = ReadNow();
                if (Menu(before))
                {
                    string[] shown = before.Items.Select(Label).Where(x => Regex.IsMatch(x, "[a-z]{3}") && !LooksLikeName(x, PrivateNames())).Distinct().Take(40).ToArray();
                    surveyMenus.Add("### Main menu (on screen at the start)\n\nRead, nothing pressed. Shows: " + string.Join(", ", shown));
                    WriteSurvey();
                    Log("stalled", "The game is at its main menu. A game must be open before its menus are surveyed.");
                    return;
                }
                if (MapOpen(before))
                {
                    MapKey("tab", 100, "Survey: close the map left open");
                    before = ReadNow();
                }
                if (Opening(before))
                {
                    surveyMenus.Add("### Opening message\n\nRead, then closed with Tab: " + OpeningText(before));
                    MapKey("tab", 100, "Survey: close the opening message");
                    before = ReadNow();
                }
                // An opening message hides the world for a while; let it fade
                // before giving up on the survey, senpai.
                for (int waited = 0; !FactoryFloor(before) && waited < 30; waited++) { System.Threading.Thread.Sleep(1500); before = ReadNow(); }
                if (!FactoryFloor(before) || !FactoryFloor(ReadNow())) { Log("stalled", new { issue = "Not in the world before " + menu[1], observed = before.Text }); return; }
                MapKey(menu[0], 100, "Survey: open " + menu[1]);
                Screen first = ReadNow(), second = ReadNow();
                string[] words = second.Items.Select(Label).Where(x => Regex.IsMatch(x, "[a-z]{3}") && !LooksLikeName(x, PrivateNames())).Distinct().Take(80).ToArray();
                bool opened = !FactoryFloor(first) && !FactoryFloor(second) && Has(first, menu[2]) && Has(second, menu[2]);
                Log("survey-menu", new { menu = menu[1], key = menu[0], opened, words });
                surveyMenus.Add("### " + menu[1] + " (" + menu[0] + ")\n\n" + (opened ? "Opened and read. Shows: " + string.Join(", ", words) : "Did not open a steady panel on two reads."));
                if (opened) surveyMenus[surveyMenus.Count - 1] += "\n\n" + Moves(menu[1], menu[0] == "m");
                if (opened || !FactoryFloor(second)) MapKey(menu[0], 100, "Survey: close " + menu[1]);
                Screen a = ReadNow(), b = ReadNow();
                // Esc is never pressed by her hands, so a panel that stays
                // open ends the survey for a person to close, senpai.
                if (!FactoryFloor(a) || !FactoryFloor(b)) { Log("stalled", new { issue = "World not back after " + menu[1], observed = b.Text }); WriteSurvey(); return; }
                Log("survey-closed", menu[1]);
                WriteSurvey();
            }
            surveyMenus.Add("### Game world\n\n" + Moves("Game world", false));
            if (Computer.StopKey == 0x1B) surveyMenus.Add("### Pause menu (esc)\n\nNot opened: Esc is her stop key here, so she never presses it.");
            WriteSurvey();
            Log("finished", "Survey read " + surveyKeys.Count + " keys and " + surveyMenus.Count + " menus and returned to the world");
        }

        // What moves a screen: the wheel, left and right keys and, on a map, W A S D. Each try is
        // undone at once, and only a picture that changed and changed back counts, senpai.
        private string Moves(string where, bool map)
        {
            var found = new List<string>();
            Func<string, Action, Action, bool> tryIt = (name, act, undo) =>
            {
                double[] start = Signature(), after, back;
                act();
                after = Signature();
                undo();
                back = Signature();
                bool moved = Apart(start, after) > 6 && Apart(start, back) < Apart(start, after) / 2;
                Log("survey-move", new { where, name, moved, apart = Math.Round(Apart(start, after), 1), back = Math.Round(Apart(start, back), 1) });
                return moved;
            };
            if (tryIt("wheel", () => MapWheel(-2, "Survey: wheel on " + where), () => MapWheel(2, "Survey: wheel back on " + where))) found.Add("the mouse wheel scrolls or zooms it");
            if (where != "Game world" && tryIt("arrows", () => MapKey("right", 100, "Survey: right key on " + where), () => MapKey("left", 100, "Survey: left key back on " + where))) found.Add("left and right keys move its selection or view");
            if (map && tryIt("wasd", () => MapKey("d", 400, "Survey: pan " + where), () => MapKey("a", 400, "Survey: pan back on " + where))) found.Add("W A S D pans it");
            return "Moves: " + (found.Count == 0 ? "nothing tried moved it" : string.Join("; ", found)) + ".";
        }

        // A coarse grey picture of the game, 32 by 18, to tell whether the screen moved.
        private double[] Signature()
        {
            System.Threading.Thread.Sleep(250);
            using (var frame = Frame())
            {
                var cells = new double[32 * 18];
                for (int cy = 0; cy < 18; cy++)
                for (int cx = 0; cx < 32; cx++)
                {
                    double sum = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = frame.GetPixel((cx * 4 + k % 2 * 2 + 1) * frame.Width / 128, (cy * 4 + k / 2 * 2 + 1) * frame.Height / 72);
                        sum += c.R * 0.3 + c.G * 0.59 + c.B * 0.11;
                    }
                    cells[cy * 32 + cx] = sum / 4;
                }
                return cells;
            }
        }

        private static double Apart(double[] a, double[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i] - b[i]);
            return sum / a.Length;
        }

        // The survey is shared with other players, so this PC's names and the player's game account leave it as it is written.
        private static List<string> PrivateNames()
        {
            var names = new List<string> { Environment.UserName, Environment.MachineName, Environment.UserDomainName };
            try
            {
                string player = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Factorio\player-data.json");
                if (File.Exists(player)) names.Add(Regex.Match(File.ReadAllText(player), "\"service-username\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return names.Where(n => !string.IsNullOrWhiteSpace(n) && n.Length >= 3).Distinct().ToList();
        }

        // A misread copy of a private name still counts as that name: words
        // sharing most letter pairs with one never reach the survey, senpai.
        private static bool LooksLikeName(string word, List<string> names)
        {
            string w = Regex.Replace(word.ToLowerInvariant(), "[^a-z0-9]", "");
            if (w.Length < 4) return false;
            foreach (string name in names)
            {
                string n = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");
                if (n.Length < 4) continue;
                if (w.Contains(n)) return true;
                var pairs = new HashSet<string>(Enumerable.Range(0, n.Length - 1).Select(i => n.Substring(i, 2)));
                int shared = Enumerable.Range(0, w.Length - 1).Count(i => pairs.Contains(w.Substring(i, 2)));
                if (shared * 2.0 / (w.Length - 1 + n.Length - 1) >= 0.45) return true;
            }
            return false;
        }

        private static string Scrubbed(string text)
        {
            var names = PrivateNames();
            text = Regex.Replace(text, @"[A-Za-z]:\\[^\s,]+", "(a path)");
            foreach (string name in names)
                text = Regex.Replace(text, Regex.Escape(name).Replace("\\ ", "\\s*"), "(a name)", RegexOptions.IgnoreCase);
            return text;
        }

        // survey.md: what each key does, what each menu holds, then what hurts her and what she can use, each with its source.
        private void WriteSurvey()
        {
            var text = new StringBuilder("# " + game + " survey\n\nRun " + run + ". Keys come from the game's own settings, menus from the screen. A key is confirmed once pressing it showed what it does.\n\n## Keys\n\n");
            foreach (string key in surveyKeys) text.Append("1. " + key + "\n");
            if (stopNote.Length > 0) text.Append("\n## Stop key\n\n" + stopNote + "\n");
            text.Append("\n## Menus\n\n");
            foreach (string menu in surveyMenus) text.Append(menu + "\n\n");
            // A run that read no menus keeps the menus an earlier run read.
            if (surveyMenus.Count == 0 && File.Exists(FileAt("survey.md")))
            {
                Match kept = Regex.Match(File.ReadAllText(FileAt("survey.md")), @"## Menus\n\n(.*?)(?=## Hazards)", RegexOptions.Singleline);
                if (kept.Success) text.Append(kept.Groups[1].Value);
            }
            text.Append("## Hazards\n\nNot surveyed in play yet. The guide's hazards are hints until a health drop shows one.\n\n## Things to use\n\nNot surveyed in play yet.\n");
            File.WriteAllText(FileAt("survey.md"), Scrubbed(text.ToString()), Utf8);
        }

        // A game's opening message box that closes with Tab, read first.
        private bool Opening(Screen s)
        {
            return game == "Factorio" && Has(s, @"\bwelcome to\b") && s.Text.IndexOf("<Tab>", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Only the message itself, from its greeting to the Tab mark.
        private static string OpeningText(Screen s)
        {
            string flat = Regex.Replace(s.Text, @"(?m)^\d+ ", "").Replace("\n", " ");
            Match m = Regex.Match(flat, @"welcome to.*?(?=<tab>)", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.Trim() : "";
        }
    }
}
