using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // A goal's building she does not hold, crafted by hand when what she holds covers it: the game makes the
        // parts in between itself (gears, a furnace) when their plates and stone are in her inventory.
        private string craftStage, crafting;
        private readonly Dictionary<string, int> craftTries = new Dictionary<string, int>();
        private sealed class CraftSpot { public int[] tab; public int[] cell; }

        // Enough of this item, or of what makes it, among what she holds; plates and ore are never made here.
        private bool Craftable(string item, int count, Dictionary<string, int> stock, int depth)
        {
            int have = stock.ContainsKey(item) ? stock[item] : 0, use = Math.Min(have, count);
            stock[item] = have - use;
            count -= use;
            if (count == 0) return true;
            Dictionary<string, int> parts;
            if (depth > 6 || recipeData == null || Smelted.Contains(item) || Raw.Contains(item) || !recipeData.TryGetValue(item, out parts) || parts.Count == 0) return false;
            return parts.All(p => Craftable(p.Key, p.Value * count, stock, depth + 1));
        }

        private bool HandCraft(Screen view, Size size)
        {
            if (craftStage == null)
            {
                if (HandSmelt(view, size)) return true;
                var g = Goal;
                if (g == null || buildStage != null || !World(view)) return false;
                Match c = Regex.Match(g.check ?? "", @"^placed:(.+?)(?: x\d+)?$");
                if (!c.Success) return false;
                string item = c.Groups[1].Value;
                int tries;
                if (inventory.ContainsKey(item) || craftTries.TryGetValue(item, out tries) && tries >= 2) return false;
                if (!Craftable(item, 1, new Dictionary<string, int>(inventory), 0)) return false;
                crafting = item;
                craftTries[item] = (craftTries.TryGetValue(item, out tries) ? tries : 0) + 1;
                craftStage = "open";
            }
            if (recoveryCraft && !CanCraftFurnace(view))
                throw new InvalidDataException("Furnace request no longer matches the current goal, stock or screen.");
            try { return Craft(size); }
            catch (InvalidOperationException e)
            {
                if (e.Message.StartsWith("Stopped")) throw;
                Log("hand-failed", new { step = "craft " + crafting, why = e.Message });
                craftStage = null;
                if (recoveryCraft) stockTaken = false;
                var after = ReadNow();
                if (!Unsafe(after) && !Defeat(after) && Character(after)) MapKey("e", 100, "Close the inventory after a failed craft");
                return true;
            }
            finally { recoveryCraft = false; }
        }

        private bool Craft(Size size)
        {
            EmptyHand("Empty her hand before crafting");
            if (!Character(ReadNow())) MapKey("e", 100, "Open the inventory to craft " + crafting);
            var bag = ReadNow();
            if (!Character(bag)) throw new InvalidOperationException("Inventory did not open for crafting");
            var left = bag.Items.FirstOrDefault(i => Label(i) == "character");
            var right = bag.Items.FirstOrDefault(i => Label(i) == "crafting");
            if (left == null || right == null) throw new InvalidOperationException("Cannot locate crafting panel");
            double pitch = (right.Box.Left - left.Box.Left) / 11.0;
            if (pitch < 20 || pitch > 120) throw new InvalidOperationException("Unexpected crafting layout");

            // A spot found in an earlier run is tried first, its tooltip read again before the click.
            var spots = CraftSpots();
            CraftSpot known;
            Point cell = Point.Empty;
            if (spots.TryGetValue(crafting, out known) && known.cell != null && known.cell.Length == 2)
            {
                if (known.tab != null && known.tab.Length == 2) ClickAt(new Point(known.tab[0], known.tab[1]), "recipe tab", false);
                var at = new Point(known.cell[0], known.cell[1]);
                if (RecipeAt(at) == crafting) cell = at;
            }
            Point? tabUsed = null;
            if (cell == Point.Empty)
            {
                var cells = new List<Point>();
                for (int row = 0; row < 6; row++)
                    for (int index = 0; index < 10; index++)
                        cells.Add(new Point(right.Box.Left + (int)((0.5 + index) * pitch), right.Box.Top + (int)((GridTop + row) * pitch)));
                var tabs = new List<Point?> { null };
                tabs.AddRange(RecipeTabs(right, pitch).Select(t => (Point?)t));
                foreach (var tab in tabs)
                {
                    if (tab.HasValue) ClickAt(tab.Value, "recipe tab", false);
                    bool[] full = Filled(cells, pitch);
                    for (int k = 0; k < cells.Count && cell == Point.Empty; k++)
                        if (full[k] && RecipeAt(cells[k]) == crafting) { cell = cells[k]; tabUsed = tab; }
                    if (cell != Point.Empty) break;
                }
                if (cell == Point.Empty) throw new InvalidOperationException("Recipe not found in the crafting panel: " + crafting);
                spots[crafting] = new CraftSpot { tab = tabUsed.HasValue ? new[] { tabUsed.Value.X, tabUsed.Value.Y } : null, cell = new[] { cell.X, cell.Y } };
                File.WriteAllText(FileAt("craft-spots.json"), json.Serialize(spots), Utf8);
            }
            // A left click on a recipe crafts one; the game queues the parts in between.
            if (recoveryCraft)
            {
                var current = ReadNow();
                if (Unsafe(current) || Defeat(current) || !Character(current) || !FirstPlateStock())
                    throw new InvalidDataException("Furnace recipe panel or goal changed before crafting.");
                furnaceCraftRequested = true;
            }
            ClickAt(cell, "Craft " + crafting, false);
            Log("craft", new { item = crafting, at = new[] { cell.X, cell.Y } });
            MapKey("e", 100, "Close the inventory while " + crafting + " is crafted");
            Learn(crafting, "left click its recipe in the crafting panel", "crafting queued", true);
            craftStage = null;
            // The next stock read shows whether it was made.
            stockTaken = false;
            return true;
        }

        // The recipe a crafting slot's tooltip names: its first line, the item's own name.
        private string RecipeAt(Point p)
        {
            bool ignore;
            var hint = Hover(p, 520, out ignore);
            var lines = hint.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim())
                .Where(l => l.Length > 2 && !Regex.IsMatch(l, @"^(press t|character|crafting)\b", RegexOptions.IgnoreCase) && !LooksLikeName(l.TrimStart((char)8226, (char)32), PrivateNames())).ToList();
            if (lines.Count == 0) return null;
            string first = Regex.Replace(lines[0].ToLowerInvariant(), @"\s*\(recipe\)\s*$", "").Trim();
            return recipeData != null && recipeData.ContainsKey(first) ? first : null;
        }

        private Dictionary<string, CraftSpot> CraftSpots()
        {
            string file = FileAt("craft-spots.json");
            try { if (File.Exists(file)) return json.Deserialize<Dictionary<string, CraftSpot>>(File.ReadAllText(file)) ?? new Dictionary<string, CraftSpot>(); }
            catch (Exception) { }
            return new Dictionary<string, CraftSpot>();
        }
    }
}
