using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        // Plates a goal's building needs, smelted by her own hand: a stone furnace she holds or crafts is placed and
        // fuelled, the ore she mined goes in, and the plates are taken out once they are made.
        private string smeltStage;
        private Point smeltAt;
        private int smeltFails;
        private static readonly Dictionary<string, string> OreFor = new Dictionary<string, string> { { "iron plate", "iron ore" }, { "copper plate", "copper ore" } };

        // The plates missing for one of this item, by kind, after what she holds is used.
        private void PlatesShort(string item, int count, Dictionary<string, int> stock, Dictionary<string, int> missing, int depth)
        {
            int have = stock.ContainsKey(item) ? stock[item] : 0, use = Math.Min(have, count);
            stock[item] = have - use;
            count -= use;
            if (count == 0) return;
            if (OreFor.ContainsKey(item)) { missing[item] = (missing.ContainsKey(item) ? missing[item] : 0) + count; return; }
            Dictionary<string, int> parts;
            if (depth > 6 || recipeData == null || Raw.Contains(item) || !recipeData.TryGetValue(item, out parts)) return;
            foreach (var p in parts) PlatesShort(p.Key, p.Value * count, stock, missing, depth + 1);
        }

        // The plate kind and count the current goal's building waits on, or null.
        private KeyValuePair<string, int>? GoalPlates()
        {
            var g = Goal;
            if (g == null) return null;
            Match c = Regex.Match(g.check ?? "", @"^placed:(.+?)(?: x\d+)?$");
            if (!c.Success || inventory.ContainsKey(c.Groups[1].Value)) return null;
            var missing = new Dictionary<string, int>();
            PlatesShort(c.Groups[1].Value, 1, new Dictionary<string, int>(inventory), missing, 0);
            if (missing.Count == 0) return null;
            var first = missing.First();
            return new KeyValuePair<string, int>(first.Key, first.Value);
        }

        // A deposit change can guide a slot search until the next stock check. Lifetime
        // route progress includes materials already spent, even after restarting the pilot.
        private readonly Dictionary<string, int> recentHarvest = new Dictionary<string, int>();
        private int Held(string item)
        {
            int stock, fresh;
            inventory.TryGetValue(item, out stock);
            recentHarvest.TryGetValue(item, out fresh);
            return Math.Max(stock, fresh);
        }

        private string AvailableFuel()
        {
            return Held("coal") > 0 ? "coal" : Held("wood") > 0 ? "wood" : null;
        }

        private bool SmeltReady(Screen view, string ore, string fuelNow)
        {
            // Once the furnace is loaded, the bag can be empty. OpenFurnace still
            // checks the machine and the output is checked before transfer.
            return World(view) && (smeltStage == "collect" || Held(ore) > 0 && fuelNow != null);
        }

        private bool HandSmelt(Screen view, Size size)
        {
            if (smeltFails >= 2 || buildStage != null || craftStage != null) return false;
            var plates = GoalPlates();
            if (plates == null) { smeltStage = null; return false; }
            string ore = OreFor[plates.Value.Key];
            string fuelNow = AvailableFuel();
            // Ore and fuel come first, from the gather route.
            if (!SmeltReady(view, ore, fuelNow)) return false;
            try
            {
                if (smeltStage == null)
                {
                    Point seen;
                    if (placedAt.TryGetValue("stone furnace", out seen)) { smeltAt = seen; smeltStage = "load"; }
                    else if (inventory.ContainsKey("stone furnace"))
                    {
                        // Placed and fuelled by the build routine; the stock read after it shows where it stands.
                        building = "stone furnace";
                        buildStage = "open";
                        Log("smelt", new { step = "place a furnace", plates = plates.Value.Key, need = plates.Value.Value });
                        return true;
                    }
                    else if (Held("stone") >= 5)
                    {
                        crafting = "stone furnace";
                        craftStage = "open";
                        Log("smelt", new { step = "craft a furnace", plates = plates.Value.Key, need = plates.Value.Value });
                        return true;
                    }
                    else return false;
                }
                if (smeltStage == "load")
                {
                    OpenFurnace();
                    var panel = ReadNow();
                    if (Has(panel, @"\bno\s*fuel\b")) ClickAt(FindMaterial(panel, fuelNow), "Fuel the furnace with " + fuelNow, true);
                    ClickAt(FindMaterial(ReadNow(), ore), "Load " + ore, true);
                    MapKey("e", 100, "Close the furnace while " + ore + " smelts");
                    int count = Math.Min(Held(ore), 50);
                    // A stone furnace makes a plate every 3.2 seconds.
                    int wait = Math.Min(40000, (int)(count * 3200 / 1.0) + 1500);
                    Log("smelt", new { step = "loaded", ore, count, waitMs = wait });
                    for (int waited = 0; waited < wait; waited += 500) { Thread.Sleep(500); Guard(true); }
                    smeltStage = "collect";
                    return true;
                }
                if (smeltStage == "collect")
                {
                    OpenFurnace();
                    var panel = ReadNow();
                    Point output = FurnaceSlot(panel, 0, true);
                    if (!FurnaceItem(output, plates.Value.Key)) throw new InvalidOperationException("No " + plates.Value.Key + " at the furnace output");
                    ClickAt(output, "Collect " + plates.Value.Key, true);
                    MapKey("e", 100, "Close the furnace after collecting");
                    Log("smelted", new { plates = plates.Value.Key });
                    Learn("stone furnace", "load " + ore + " and fuel, wait, take the output", plates.Value.Key + " in her inventory", true);
                    smeltStage = null;
                    smeltFails = 0;
                    stockTaken = false;
                    return true;
                }
            }
            catch (InvalidOperationException e)
            {
                if (e.Message.StartsWith("Stopped")) throw;
                smeltFails++;
                smeltStage = null;
                Log("hand-failed", new { step = "smelt " + plates.Value.Key, why = e.Message, fails = smeltFails });
                if (!World(ReadNow())) MapKey("e", 100, "Close the furnace after a failed smelt");
                return true;
            }
            return false;
        }

        // A click on the furnace with an empty hand opens it; the panel must show it and her inventory.
        private void OpenFurnace()
        {
            EmptyHand("Empty her hand before opening the furnace");
            ClickAt(smeltAt, "Open the stone furnace", false);
            if (!FurnacePanel(ReadNow())) throw new InvalidOperationException("The stone furnace did not open");
        }
    }
}
