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
        // Where taking stock last saw each kind of building, so a new one is placed beside it.
        private readonly Dictionary<string, Point> placedAt = new Dictionary<string, Point>();
        private string buildStage, building, fuel;
        private Point buildSpot;
        private int buildFails;

        private static readonly string[] Burners = { "burner mining drill", "stone furnace", "boiler" };

        // Q clears her hand, but with an empty hand over a building it picks that building up. A building
        // named with no status line is one held for placing, not one standing there: a second Q clears it.
        private void EmptyHand(string purpose)
        {
            MapKey("q", 100, purpose);
            if (game != "Factorio") return;
            System.Threading.Thread.Sleep(150);
            if (!HandHolds(ReadNow())) return;
            MapKey("q", 100, purpose + ", again: a building was left in her hand");
            Log("hand", new { cleared = true, purpose });
        }

        private static bool HandHolds(Screen view)
        {
            return Buildings.Any(b => Has(view, @"\b" + Regex.Escape(b) + @"\b")) &&
                !Has(view, @"\b(status|working|no fuel|no ingredients|no power|no input|products finished|amount)\b");
        }

        // A goal that asks for a building she holds is done by hand: pick it up, place it on a
        // green preview beside the building it works with, check it stands there, then fuel it.
        // Burner buildings seen by the last stock read with no fuel, and where.
        private readonly Dictionary<string, Point> unfuelled = new Dictionary<string, Point>();

        private bool HandBuild(Screen view, Size size)
        {
            var g = Goal;
            if (buildStage == null && unfuelled.Count > 0 && buildFails < 2 && World(view))
            {
                var idle = unfuelled.First();
                unfuelled.Remove(idle.Key);
                fuel = inventory.ContainsKey("coal") || Total("coal") > 0 ? "coal" : inventory.ContainsKey("wood") ? "wood" : null;
                if (fuel != null)
                {
                    building = idle.Key;
                    buildSpot = idle.Value;
                    buildStage = "fuel";
                    Log("refuel", new { building, fuel, at = new[] { buildSpot.X, buildSpot.Y } });
                }
            }
            if (buildStage == "fuel")
            {
                try { return Build(view, size); }
                catch (InvalidOperationException e)
                {
                    if (e.Message.StartsWith("Stopped")) throw;
                    buildFails++;
                    buildStage = null;
                    Log("hand-failed", new { step = "fuel " + building, why = e.Message, fails = buildFails });
                    EmptyHand("Empty her hand after a failed fuelling");
                    if (Character(ReadNow())) MapKey("e", 100, "Close the inventory after a failed fuelling");
                    return true;
                }
            }
            if (g == null || buildFails >= 2) return false;
            Match c = Regex.Match(g.check ?? "", @"^placed:(.+?)(?: x\d+)?$");
            if (!c.Success) return false;
            if (buildStage == null)
            {
                if (!inventory.ContainsKey(c.Groups[1].Value) || !World(view)) return false;
                // A drill goes on ore: it waits until a tile of that ore in reach has just been mined.
                string ore = DrillOre(g);
                if (ore != null && !oreAt.ContainsKey(ore)) return false;
                building = c.Groups[1].Value;
                buildStage = "open";
            }
            try { return Build(view, size); }
            catch (InvalidOperationException e)
            {
                if (e.Message.StartsWith("Stopped")) throw;
                buildFails++;
                buildStage = null;
                Log("hand-failed", new { step = "build " + building, why = e.Message, fails = buildFails });
                EmptyHand("Empty her hand after a failed build");
                if (Character(ReadNow())) MapKey("e", 100, "Close the inventory after a failed build");
                return true;
            }
        }

        // An inventory slot holding this item, both rows read.
        private Point FindItem(Screen view, string name)
        {
            var left = view.Items.FirstOrDefault(i => Label(i) == "character");
            var right = view.Items.FirstOrDefault(i => Label(i) == "crafting");
            if (left == null || right == null) throw new InvalidOperationException("Cannot locate inventory panel");
            double pitch = (right.Box.Left - left.Box.Left) / 11.0;
            if (pitch < 20 || pitch > 120) throw new InvalidOperationException("Unexpected inventory layout");
            for (int row = 0; row < 2; row++)
                for (int index = 0; index < 10; index++)
                {
                    Point p = new Point(left.Box.Left + (int)((0.82 + index) * pitch), left.Box.Top + (int)((2.3 + row) * pitch));
                    if (SlotMatches(p, name)) return p;
                }
            throw new InvalidOperationException("Item not verified in inventory: " + name);
        }

        // Spots to try: beside the building this one works with (a furnace in front of a drill, which faces
        // up when placed), else a ring around her.
        // Where a drill goal's ore was last mined, on screen; walking forgets it.
        private readonly Dictionary<string, Point> oreAt = new Dictionary<string, Point>();

        // The ore a drill goal stands on ("place it on coal"), else none.
        private static string DrillOre(GameGoal g)
        {
            if (g == null || !Regex.IsMatch(g.check ?? "", @"^placed:burner mining drill\b")) return null;
            Match m = Regex.Match(g.says ?? "", @"(?i)\bon (coal|stone|iron|copper)\b");
            if (!m.Success) return null;
            string ore = m.Groups[1].Value.ToLowerInvariant();
            return ore == "iron" || ore == "copper" ? ore + " ore" : ore;
        }

        private IEnumerable<Point> BuildSpots(Size size)
        {
            int tile = Math.Max(16, size.Height / 34);
            string ore = DrillOre(Goal);
            Point mined;
            if (building == "burner mining drill" && ore != null && oreAt.TryGetValue(ore, out mined))
            {
                // On the tile just mined, then a tile each way: the drill's two by two still covers ore.
                yield return mined;
                foreach (var d in new[] { new Point(1, 0), new Point(0, 1), new Point(-1, 0), new Point(0, -1) })
                    yield return new Point(mined.X + d.X * tile, mined.Y + d.Y * tile);
                yield break;
            }
            string partner = building == "stone furnace" ? "burner mining drill" : building == "burner mining drill" ? "stone furnace" : null;
            Point near;
            if (partner != null && placedAt.TryGetValue(partner, out near))
            {
                int side = building == "stone furnace" ? -2 : 2;
                yield return new Point(near.X, near.Y + side * tile);
                yield return new Point(near.X + 2 * tile, near.Y);
                yield return new Point(near.X - 2 * tile, near.Y);
                yield return new Point(near.X, near.Y - side * tile);
            }
            foreach (int ring in new[] { 6, 4 })
                foreach (var d in new[] { new Point(1, 0), new Point(0, 1), new Point(-1, 0), new Point(0, -1) })
                    yield return new Point(size.Width / 2 + d.X * size.Height / ring, size.Height / 2 + d.Y * size.Height / ring);
        }

        private bool Build(Screen view, Size size)
        {
            if (Unsafe(view) || Defeat(view)) throw new InvalidOperationException("Build view unclear");
            if (buildStage == "open")
            {
                EmptyHand("Empty her hand before building");
                if (!Character(ReadNow())) MapKey("e", 100, "Open the inventory to pick up " + building);
                if (!Character(ReadNow())) throw new InvalidOperationException("Inventory did not open");
                buildStage = "select";
            }
            else if (buildStage == "select")
            {
                var slot = FindItem(view, building);
                ClickAt(slot, building, false);
                MapKey("e", 100, "Back to the ground holding " + building);
                if (!ConfirmMap(false)) throw new InvalidOperationException("Cannot verify ground for " + building);
                buildStage = "place";
            }
            else if (buildStage == "place")
            {
                if (!World(view)) throw new InvalidOperationException("Ground no longer visible");
                foreach (Point p in BuildSpots(size))
                {
                    if (p.X < 40 || p.Y < 40 || p.X > size.Width - 40 || p.Y > size.Height - 40) continue;
                    bool green;
                    var hint = Hover(p, 430, out green);
                    // A ghost in her hand builds nothing: it is put away and this build fails, never placed.
                    if (Has(hint, @"\bghost\b")) { MapKey("q", 100, "Clear a ghost from her hand"); throw new InvalidOperationException("A ghost was in her hand, not the " + building); }
                    // A drill only goes where ore lies under it: with the drill in hand the game says so as
                    // "Expected resources", over bare ore as its amount.
                    if (!green || building == "burner mining drill" && !Has(hint, @"\b(amount|mined by|expected resources|resources:)")) continue;
                    buildSpot = p;
                    ClickAt(p, "green " + building + " preview", false);
                    EmptyHand("Put the rest back after placing " + building);
                    buildStage = "verify";
                    return true;
                }
                throw new InvalidOperationException("No green " + building + " preview");
            }
            else if (buildStage == "verify")
            {
                // A building snaps to the tile grid, so the click point can fall just beside it: the
                // spots a tile around it are read too before the build is called failed.
                bool ignore;
                int tile = Math.Max(16, size.Height / 34);
                Screen hint = null;
                foreach (var d in new[] { new Point(0, 0), new Point(0, 1), new Point(1, 0), new Point(0, -1), new Point(-1, 0) })
                {
                    hint = Hover(new Point(buildSpot.X + d.X * tile, buildSpot.Y + d.Y * tile), 500, out ignore);
                    if (hint.Items.Any(i => Label(i) == building) && !Has(hint, @"\bstack size\b")) break;
                }
                if (!hint.Items.Any(i => Label(i) == building) || Has(hint, @"\bstack size\b")) throw new InvalidOperationException("No " + building + " at placement");
                // A ghost left there is not a building: never counted as built.
                if (Has(hint, @"\bghost\b")) throw new InvalidOperationException("Only a ghost of " + building + " at placement");
                Learn(building, "pick up, place on green preview", building + " stands there", true);
                placedAt[building] = buildSpot;
                var built = Built();
                built[building] = (built.ContainsKey(building) ? built[building] : 0) + 1;
                File.WriteAllText(FileAt("built.json"), json.Serialize(built), Utf8);
                if (inventory.ContainsKey(building) && --inventory[building] <= 0) inventory.Remove(building);
                // A drill goal is met by this drill, seen standing on the ore it was placed on: a drill elsewhere,
                // out of view, is not needed to count it.
                string ore = DrillOre(Goal);
                if (ore != null && oreAt.ContainsKey(ore)) GoalDone(Goal.id, "Placed on " + ore + " just mined, then seen standing there");
                // Coal she has just mined is fuel too, though the last stock read came before it.
                fuel = inventory.ContainsKey("coal") || Total("coal") > 0 ? "coal" : inventory.ContainsKey("wood") ? "wood" : null;
                buildStage = Burners.Contains(building) && fuel != null ? "fuel" : null;
                if (buildStage == null) Done();
            }
            else if (buildStage == "fuel")
            {
                if (!Character(view)) MapKey("e", 100, "Open the inventory to pick up " + fuel);
                var bag = ReadNow();
                if (!Character(bag)) throw new InvalidOperationException("Inventory did not open for fuel");
                ClickAt(FindItem(bag, fuel), fuel, false);
                MapKey("e", 100, "Back to the ground holding " + fuel);
                if (!ConfirmMap(false)) throw new InvalidOperationException("Cannot verify ground for fuel");
                // Clicking a building with a stack in hand puts it in; read again, and clicked once more if it still has none.
                ClickAt(buildSpot, "Fuel " + building + " with " + fuel, false);
                bool ignore;
                var hint = Hover(buildSpot, 600, out ignore);
                if (Has(hint, @"\bno fuel\b"))
                {
                    ClickAt(buildSpot, "Fuel " + building + " with " + fuel + " again", false);
                    hint = Hover(buildSpot, 600, out ignore);
                }
                EmptyHand("Put the rest of the fuel back");
                bool fuelled = !Has(hint, @"\bno fuel\b");
                Learn(building, "click it holding " + fuel, "fuel taken in", fuelled);
                Log("fuelled", new { building, fuel, fuelled });
                Done();
            }
            return true;
        }

        // Buildings she placed herself, kept across runs, so a placed goal counts them when they are out of view.
        private Dictionary<string, int> Built()
        {
            string file = FileAt("built.json");
            return File.Exists(file) ? json.Deserialize<Dictionary<string, int>>(File.ReadAllText(file)) ?? new Dictionary<string, int>() : new Dictionary<string, int>();
        }

        // A build ends with stock taken again on the next turn, so its goal is checked at once.
        private void Done()
        {
            buildStage = null;
            buildFails = 0;
            stockTaken = false;
        }
    }
}
