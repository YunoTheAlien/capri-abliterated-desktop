#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Neoni's Craft Corner: her crafts beside the house follow pin, no Dive tile, and no block placer tile while no
        // block placer runs.
        private void SmokeCraftCorner(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-craft-corner");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT craft corner: this build doesn't carry Neoni"); return; }
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            Action<Func<bool>> settle = delegate(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
            try
            {
                mods.Clear();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                settle(() => mods.PetId == "neoni");
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Type kind = pet.GetType();
                SetPageSize("neoni", "Neoni", 1f);
                Form had = mainframe.ModPageShown;
                kind.GetMethod("ShowHouse", hidden).Invoke(pet, null);
                settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != had && mainframe.ModPageTitle == "Neoni House");
                Control tiles = Find(mainframe.ModPageShown, typeof(Mainframe.Drawers));
                Control corner = null;
                if (tiles != null)
                {
                    Form was = mainframe.JoinedShown("below");
                    ((Mainframe.Drawers)tiles).Pick(3);
                    settle(() => mainframe.JoinedShown("below") != null && mainframe.JoinedShown("below") != was);
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    corner = mainframe.JoinedShown("below");
                }
                Func<Control, string, Control> namedTile = delegate(Control under, string label)
                {
                    Queue<Control> next = new Queue<Control>();
                    if (under != null) next.Enqueue(under);
                    while (next.Count > 0) { Control one = next.Dequeue(); if (one.AccessibleName == label) return one; foreach (Control child in one.Controls) next.Enqueue(child); }
                    return null;
                };
                if (corner == null) wrong.Add("her Craft Corner didn't open");
                if (namedTile(corner, "Block placer") != null) wrong.Add("with no block placer, her Craft Corner still had its tile");
                if (namedTile(corner, "Her crafts") == null) wrong.Add("her crafts tile missing");
                if (namedTile(corner, "Neoni Dive") != null) wrong.Add("her Craft Corner still has a Dive tile");
                if (namedTile(mainframe.ModPageShown, "Follow her") == null) wrong.Add("the house follow pin missing");
                if (mainframe.ModPageShown != null) mainframe.ModPageShown.Close();
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " craft corner: her crafts and the house follow pin there, no Dive tile, no block placer tile without one running" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally
            {
                mainframe.ModAsk = askWas;
                SetPageSize("neoni", "Neoni", 1f);
            }
        }
    }
}
#endif
