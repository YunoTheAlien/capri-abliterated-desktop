using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        private Point worksite;
        private string stage;
        private string[] ingredients;


        private static bool Character(Screen s)
        {
            return !Unsafe(s) && Has(s, @"\bcharacter\b") && Has(s, @"\bcrafting\b");
        }

        private static bool SameStockSlot(Rectangle original, Rectangle current, Point expected, Point actual)
        {
            return original == current && current.Contains(actual) &&
                Math.Abs(expected.X - actual.X) <= 2 && Math.Abs(expected.Y - actual.Y) <= 2;
        }

        private Screen Hover(Point p, int delay, out bool green, Action<Screen, Bitmap, Action> inspectSlot = null)
        {
            Guard(true);
            var area = Computer.ClientArea(window);
            Point pos = new Point(area.X + p.X, area.Y + p.Y);
            if (!area.Contains(pos) || Computer.WindowAt(pos) != window || Computer.TheirButton()) throw new InvalidOperationException("Hover blocked");
            try
            {
                Computer.ReflexBorrow(pos);
                Thread.Sleep(delay);
                Action requireSlot = () => {
                    Guard(true);
                    var actual = Computer.CursorAt();
                    if (!SameStockSlot(area, Computer.ClientArea(window), pos, actual) ||
                        Computer.WindowAt(actual) != window || Computer.TheirButton())
                        throw new InvalidOperationException("Stopped: inventory slot or cursor changed");
                };
                if (inspectSlot != null) requireSlot();
                using (var frame = Frame())
                {
                    if (inspectSlot != null) requireSlot();
                    int count = 0;
                    for (int x = Math.Max(0, p.X - 80); x < Math.Min(p.X + 80, frame.Width); x += 2)
                    for (int y = Math.Max(0, p.Y - 80); y < Math.Min(p.Y + 80, frame.Height); y += 2)
                    {
                        Color c = frame.GetPixel(x, y);
                        if (c.G > 100 && c.G > c.R * 1.4 && c.G > c.B * 1.45) count++;
                    }
                    green = count >= 24;
                    Screen read = Inspect(frame);
                    Log("hover", new { x = p.X, y = p.Y, count, observed = read.Text });
                    if (inspectSlot != null) inspectSlot(read, frame, requireSlot);
                    return read;
                }
            }
            finally { Computer.GiveBack(); }
        }

        private static bool Machine(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && Has(s, @"\bstone furnace\b") &&
                Has(s, @"\b(no fuel|last user|working|no ingredients|no input)\b") && !Character(s);
        }

        private bool SlotMatches(Point p, string name)
        {
            bool ignore;
            Screen hint = Hover(p, 720, out ignore);
            return !Unsafe(hint) && !Defeat(hint) && hint.Items.Any(i => Label(i) == name && i.Box.Top > p.Y - 90 &&
                Math.Abs(i.Box.Left - p.X) < 420 && Math.Abs(i.Box.Top - p.Y) < 290);
        }

        private Point FindSlot(Screen screen, string name)
        {
            var left = screen.Items.FirstOrDefault(i => Label(i) == "character");
            var right = screen.Items.FirstOrDefault(i => Label(i) == "crafting");
            if (left == null || right == null) throw new InvalidOperationException("Cannot locate inventory panel");
            double pitch = (right.Box.Left - left.Box.Left) / 11.0;
            Log("panel", new { left = left.Box.ToString(), right = right.Box.ToString(), pitch });
            if (pitch < 20 || pitch > 120 || Math.Abs(left.Box.Top - right.Box.Top) > pitch / 2)
                throw new InvalidOperationException("Unexpected inventory layout");
            for (int index = 0; index < 10; index++)
            {
                Point p = new Point(left.Box.Left + (int)((0.82 + index) * pitch), left.Box.Top + (int)(2.3 * pitch));
                if (SlotMatches(p, name)) return p;
            }
            throw new InvalidOperationException("Item not verified in inventory: " + name);
        }

        private void ClickAt(Point p, string name, bool transfer)
        {
            Log("attempt", new { action = transfer ? "transfer" : "click", target = name, x = p.X, y = p.Y });
            Input("left", p, null, 100, transfer);
            Thread.Sleep(430);
        }

        private static bool FurnacePanel(Screen view)
        {
            return !Unsafe(view) && !Defeat(view) && view.Items.Any(i => Label(i) == "stone furnace")
                && view.Items.Any(i => Label(i) == "character");
        }

        private static Point FurnaceSlot(Screen view, int column, bool output)
        {
            var title = view.Items.First(i => Label(i) == "stone furnace").Box;
            var bag = view.Items.First(i => Label(i) == "character").Box;
            double pitch = bag.Top - title.Top;
            if (pitch < 20 || pitch > 120 || Math.Abs(title.Left - bag.Left) > pitch || Math.Abs(title.Width / pitch - 2.7) > 0.4)
                throw new InvalidOperationException("Furnace panel changed");
            pitch = Math.Round((pitch + title.Width / 2.7) / 2);
            return output ? new Point(title.Left + (int)(pitch * 20.65), title.Top + (int)(pitch * 7.3)) :
                new Point(bag.Left + (int)(pitch * (column + 0.5)), bag.Top + (int)pitch);
        }

        private bool FurnaceItem(Point p, string name)
        {
            bool ignore;
            Screen hint = Hover(p, 650, out ignore);
            return !Unsafe(hint) && !Defeat(hint) && hint.Items.Any(i => Label(i) == name &&
                i.Box.Left > p.X - 15 && i.Box.Left < p.X + 320 && i.Box.Top > p.Y - 65 && i.Box.Top < p.Y + 230);
        }

        private Point FindMaterial(Screen view, string name)
        {
            for (int i = 0; i < 9; i++)
            {
                var slot = FurnaceSlot(view, i, false);
                if (FurnaceItem(slot, name) && FurnaceItem(slot, name)) return slot;
            }
            throw new InvalidOperationException("Could not verify " + name + " in player inventory");
        }

        private void Feed(Screen view)
        {
            if (!FurnacePanel(view)) throw new InvalidOperationException("Furnace inventory closed");
            string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Factorio\config\config.ini");
            if (!File.Exists(settings) || !File.ReadLines(settings).Where(s => Regex.IsMatch(s, @"^;?\s*stack-transfer="))
                .All(s => s.EndsWith("=SHIFT + mouse-button-1", StringComparison.OrdinalIgnoreCase)) ||
                !File.ReadLines(settings).Any(s => s.Contains("stack-transfer=SHIFT + mouse-button-1")))
                throw new InvalidOperationException("No matching transfer binding");
            Log("machine", new { observed = view.Text });
            string needed = ingredients.FirstOrDefault(name => name == "coal" ? Has(view, @"\bno\s*fuel\b") : Has(view, @"\bno recipe set\b"));
            if (needed != null)
            {
                if (!transferred.Add(needed))
                {
                    if (!rechecked.Add(needed)) throw new InvalidOperationException("No confirmation of " + needed + " transfer");
                    Thread.Sleep(500);
                    Screen check = ReadNow();
                    if (!FurnacePanel(check)) throw new InvalidOperationException("Verify machine before retry");
                    if (!Has(check, needed == "coal" ? @"\bno\s*fuel\b" : @"\bno recipe set\b")) return;
                    Log("issue", "Retry once after stable missing input and a fresh item check");
                }
                var slot = FindMaterial(view, needed);
                if (!FurnacePanel(ReadNow()) || !FurnaceItem(slot, needed)) throw new InvalidOperationException("Input slot changed");
                ClickAt(slot, "Load " + needed, true);
                return;
            }
            if (!Has(view, @"\biron plate\b|\bworking\b|\bno ingredients\b")) throw new InvalidOperationException("Unknown recipe state");
            Log("wait", "Allow furnace cycle to finish");
            for (int i = 0; i < 17 && !Has(view, @"\bno ingredients\b"); i++)
            {
                Thread.Sleep(500);
                Guard(true);
            }
            Screen ready = ReadNow();
            if (!FurnacePanel(ready)) { Log("issue", ready.Text); throw new InvalidOperationException("Lost machine"); }
            Point output = FurnaceSlot(ready, 0, true);
            if (!FurnaceItem(output, "iron plate") || !FurnaceItem(output, "iron plate")) throw new InvalidOperationException("Cannot verify output");
            Learn("Stone furnace", "load " + string.Join(" and ", ingredients), "Iron plate at output", true);
            ClickAt(output, "Collect iron plate", true);
            stage = "collect";
        }

        private readonly HashSet<string> transferred = new HashSet<string>(), rechecked = new HashSet<string>();
        private bool produced, pickedUp;

        private void FinishFirstPlate()
        {
            // Placing the furnace and loading its slots invalidated the pre-smelt bag.
            // Make the next goal wait for stock even when the normal interval has not elapsed.
            stage = null;
            produced = collectingStone = auditInventory = false;
            inventory.Clear();
            recentHarvest.Clear();
            stockNote = "";
            stockTaken = false;
        }

        private bool WaitingForStock()
        {
            return !stockTaken && goalsDone != null && goalsDone.ContainsKey("first-plate");
        }
        private bool collectingStone, furnaceCraftRequested, usingPlacedFurnace;
        private bool recoveryCraft;
        private int furnaceSearches;

        // The starter furnace may have been placed before this run began.
        private enum FurnaceStep { Select, Inspect, GatherStone, Craft, Recheck }

        private static FurnaceStep FurnacePlan(bool held, bool nearby, int stone, bool attempted)
        {
            if (nearby) return FurnaceStep.Inspect;
            if (held) return FurnaceStep.Select;
            if (attempted) return FurnaceStep.Recheck;
            return stone >= 5 ? FurnaceStep.Craft : FurnaceStep.GatherStone;
        }

        private bool FirstPlateStock()
        {
            return Goal != null && Goal.id == "first-plate" && stockTaken && inventory != null;
        }

        private bool CanCraftFurnace(Screen view)
        {
            return FirstPlateStock() && !inventory.ContainsKey("stone furnace") && !placedAt.ContainsKey("stone furnace") &&
                !furnaceCraftRequested && Held("stone") >= 5 && World(view);
        }

        private bool PrepareFurnace(Screen view)
        {
            if (!FirstPlateStock() || FurnacePanel(view)) return false;
            Point spot;
            int stone = Held("stone");
            FurnaceStep next = FurnacePlan(inventory.ContainsKey("stone furnace"),
                placedAt.TryGetValue("stone furnace", out spot), stone, furnaceCraftRequested);
            if (next == FurnaceStep.Select) return false;
            if (next == FurnaceStep.Recheck)
                throw new InvalidDataException("Craft attempted but furnace missing on stock check. Check inventory before retrying.");
            if (Character(view))
            {
                MapKey("e", 100, "Return to the world before checking the missing furnace");
                return true;
            }
            if (!World(view)) throw new InvalidDataException("Cannot confirm ground for furnace recovery.");
            if (next == FurnaceStep.Inspect)
            {
                worksite = spot;
                usingPlacedFurnace = true;
                return false;
            }
            if (next == FurnaceStep.Craft)
            {
                if (++furnaceSearches > 2) throw new InvalidDataException("Furnace recipe still unconfirmed after checking stock.");
                recoveryCraft = true;
                crafting = "stone furnace";
                craftStage = "open";
                Log("smelt", new { step = "craft missing starter furnace", stone });
                return true;
            }
            if (collectingStone || !palette.ContainsKey("stone"))
                throw new InvalidDataException("No verified stone supply for a furnace.");
            collectingStone = true;
            route = new[] { new Gather { resource = "stone", quantity = Total("stone") + 5 - stone, purpose = "craft the missing starter furnace" } };
            lastDistance = walks = blocked = 0;
            triedMap = auditInventory = false;
            NextResource(new Dictionary<string, Point>());
            Log("gather-for", new { goal = Goal.id, route });
            return true;
        }
        private int handFails;

        // A fixed hand step that fails is logged and counted, not fatal: after two the goal
        // goes to the model to work out from the screen, so a run never loops on one failure.
        private bool HandProduction(Screen view, Size size)
        {
            try { return Production(view, size); }
            catch (InvalidOperationException e)
            {
                if (e.Message.StartsWith("Stopped")) throw;
                handFails++;
                Log("hand-failed", new { step = "production", why = e.Message, fails = handFails });
                return true;
            }
        }

        private bool Production(Screen view, Size size)
        {
            if (goals != null && (Goal == null || Goal.id != "first-plate")) return false;
            if (stage == null)
            {
                if (!File.Exists(skillFile + ".gather.json")) return false;
                bool holding = World(view) && (FirstPlateStock() || File.Exists(skillFile + ".production.json"));
                if (!Character(view) && !holding && !Machine(view) && !FurnacePanel(view)) return false;
                string proof = skillFile + ".gather.json." + process.StartTime.ToUniversalTime().Ticks + ".progress";
                if (!File.Exists(proof)) return false;
                NextResource(new Dictionary<string, Point>());
                if (resource != null || !mined.ContainsKey("coal") || !mined.ContainsKey("iron ore")) return false;
                if (PrepareFurnace(view)) return true;
                string file = skillFile + ".production.json";
                string recipePath = Path.Combine(root, @"data\base\prototypes\recipe.lua");
                var recipe = Regex.Match(File.ReadAllText(recipePath), "(?m)^[ \\t]*name\\s*=\\s*\"iron-plate\",[\\s\\S]{1,480}?^[ \\t]*\\},");
                if (!recipe.Success || !recipe.Value.Contains("\"iron-ore\"") || !recipe.Value.Contains("\"smelting\""))
                    throw new InvalidDataException("Smelting recipe unavailable");
                if (File.Exists(file) && !Regex.IsMatch(Field(json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)), "product"), "^iron plates?$", RegexOptions.IgnoreCase))
                {
                    Log("revision", new { previous = Short(File.ReadAllText(file), 300), evidence = Short(recipe.Value, 320) });
                    File.Move(file, file + ".rejected-" + run);
                }
                if (!File.Exists(file))
                {
                    var schema = new { type = "object", properties = new {
                        first = new { type = "string", @enum = new[] { "iron ore", "coal" } },
                        method = new { type = "string" }, product = new { type = "string", @enum = new[] { "iron plate" } } },
                        required = new[] { "first", "method", "product" } };
                    var plan = Ask("Prepare a short smelting skill for the current offline Factorio map using the starting stone furnace. Choose which input goes in first. State the method in one sentence, product is the English item name in singular. Use this installed recipe as evidence: " + recipe.Value + " Mined: " + json.Serialize(mined), null, schema);
                    File.WriteAllText(file, json.Serialize(plan), Utf8);
                    GameNotes.Learn(game, "Production draft. " + Short(Field(plan, "method"), 200));
                }
                var design = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
                Log("production", design);
                string first = Field(design, "first");
                if (!Regex.IsMatch(Field(design, "product"), "^iron plates?$", RegexOptions.IgnoreCase) || first != "coal" && first != "iron ore")
                    throw new InvalidDataException("Smelting recipe needs review");
                ingredients = new[] { first, first == "coal" ? "iron ore" : "coal" };
                stage = FurnacePanel(view) ? "feed" : usingPlacedFurnace ? "inspect" : holding || Machine(view) ? "place" : "select";
            }
            if (Unsafe(view) || Defeat(view)) throw new InvalidOperationException("Production view unclear");
            // Taking stock empties her hand, so a world view does not mean she holds the furnace:
            // with no green preview she opens the inventory once and picks it up herself.
            if (stage == "open")
            {
                if (!Character(view)) MapKey("e", 100, "Open the inventory to pick up the furnace");
                if (!Character(ReadNow())) throw new InvalidOperationException("Inventory did not open");
                stage = "select";
            }
            else if (stage == "select")
            {
                var slot = FindSlot(view, "stone furnace");
                if (!Character(ReadNow()) || !SlotMatches(slot, "stone furnace")) throw new InvalidOperationException("Furnace moved");
                ClickAt(slot, "stone furnace", false);
                stage = "close";
            }
            else if (stage == "close")
            {
                if (Character(view)) MapKey("e", 100, "Return to ground holding furnace");
                if (!ConfirmMap(false)) throw new InvalidOperationException("Cannot verify ground for furnace");
                stage = "place";
            }
            else if (stage == "place")
            {
                if (!World(view) && !Machine(view)) throw new InvalidOperationException("Ground no longer visible");
                // The cursor shows the held item's preview, not its name, so green alone picks the spot;
                // the inspect stage then confirms a furnace really stands there.
                foreach (int ring in new[] { 6, 4 })
                foreach (var direction in new[] { new Point(1, 0), new Point(0, 1), new Point(-1, 0), new Point(0, -1) })
                {
                    var p = new Point(size.Width / 2 + direction.X * size.Height / ring, size.Height / 2 + direction.Y * size.Height / ring);
                    bool green;
                    var hint = Hover(p, 430, out green);
                    if (!green && Machine(hint))
                    {
                        worksite = p;
                        stage = "inspect";
                        return true;
                    }
                    if (!green || Has(hint, @"\b(amount|mined by)\b") && !Has(hint, @"\bstone furnace\b")) continue;
                    worksite = p;
                    ClickAt(p, "green placement preview", false);
                    stage = "inspect";
                    return true;
                }
                if (!pickedUp) { pickedUp = true; stage = "open"; Log("hand", "No furnace in hand, so she picks it up from the inventory"); return true; }
                throw new InvalidOperationException("No green furnace preview");
            }
            else if (stage == "inspect")
            {
                bool ignore;
                var hint = Hover(worksite, 500, out ignore);
                if (ignore || !Machine(hint) || !Machine(Hover(worksite, 260, out ignore)) || ignore) throw new InvalidOperationException("No furnace at placement");
                if (!usingPlacedFurnace) Learn("green furnace preview", "place", "Stone furnace", true);
                ClickAt(worksite, "Open stone furnace", false);
                stage = "feed";
            }
            else if (stage == "feed") Feed(view);
            else if (stage == "collect")
            {
                if (!FurnacePanel(view)) throw new InvalidOperationException("Inventory no longer visible");
                Point slot = FindMaterial(view, "iron plate");
                Log("checkpoint", new { product = "iron plate", slot = slot.ToString() });
                Learn("Output iron plate", "transfer", "Iron plate in character inventory", true);
                produced = true;
            }
            return true;
        }
    }
}
