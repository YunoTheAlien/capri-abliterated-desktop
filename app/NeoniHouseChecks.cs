#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Neoni's pictures laid again when her data folder lost them, never over one of hers; a door's deleted art stays
        // deleted; and her house's plan drawn on her painted house, not the bare floor of her walk boxes.
        private void SmokeNeoniHouse(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-house");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try
            {
                Mods.Stock(fresh);
                string art = Path.Combine(Mods.DoorFolder(fresh, "neoni"), "art");
                if (!File.Exists(Path.Combine(art, "house.jpg"))) { checks.Add("LIMIT Neoni's house: this build doesn't carry her pictures"); return; }
                string doorArt = Path.Combine(Mods.DoorFolder(fresh, Mods.DoorId), "art");
                string[] doorFiles = Directory.Exists(doorArt) ? Directory.GetFiles(doorArt) : new string[0];
                string dishes = Path.Combine(art, "dishes.png");
                foreach (string gone in new[] { "house.jpg", "house-parts.png", "house-her.png" }) File.Delete(Path.Combine(art, gone));
                File.WriteAllBytes(dishes, new byte[] { 1, 2, 3 });
                if (doorFiles.Length > 0) File.Delete(doorFiles[0]);
                Mods.Stock(fresh);
                foreach (string back in new[] { "house.jpg", "house-parts.png", "house-her.png" })
                    if (!File.Exists(Path.Combine(art, back))) wrong.Add(back + " not laid again");
                if (new FileInfo(dishes).Length != 3) wrong.Add("dishes.png laid over the one there");
                if (doorFiles.Length > 0 && File.Exists(doorFiles[0])) wrong.Add("a door's deleted " + Path.GetFileName(doorFiles[0]) + " laid again");
            }
            finally { Mods.LayAsShipped = false; }
            // Her own Neoni with its pictures gone, as after her data was cleared: stocked again at start, then her plan.
            Mods mods = ModList;
            string root = Path.GetDirectoryName(mods.Folder);
            string hers = Path.Combine(Mods.DoorFolder(root, "neoni"), "art");
            if (Directory.Exists(hers)) Directory.Delete(hers, true);
            Mods.Stock(root);
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                string data = Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                if (!string.Equals(Path.GetFullPath(data), Path.GetFullPath(Mods.DoorFolder(root, "neoni")), StringComparison.OrdinalIgnoreCase))
                    wrong.Add("her Neoni's data folder " + data + " isn't where her pictures are laid");
                string painted = Path.Combine(Path.Combine(data, "art"), "house.jpg");
                if (!File.Exists(painted)) wrong.Add("her house.jpg not laid again at start");
                else
                {
                    System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    using (Bitmap plan = (Bitmap)pet.GetType().GetMethod("Plan", hidden).Invoke(pet, null))
                    using (Bitmap house = new Bitmap(painted))
                    using (Bitmap sized = new Bitmap(plan.Width, plan.Height))
                    {
                        using (Graphics g = Graphics.FromImage(sized)) g.DrawImage(house, new Rectangle(0, 0, plan.Width, plan.Height));
                        // Points on a grid over the whole plan: her things and hens cover a few, the painted house the rest.
                        int same = 0, all = 0;
                        for (int y = 8; y < plan.Height; y += plan.Height / 12)
                            for (int x = 8; x < plan.Width; x += plan.Width / 16)
                            {
                                Color a = plan.GetPixel(x, y), b = sized.GetPixel(x, y);
                                all++;
                                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 24) same++;
                            }
                        plan.Save(Path.Combine(output, "neoni-house.png"), System.Drawing.Imaging.ImageFormat.Png);
                        if (same * 10 < all * 8) wrong.Add("her plan's base isn't her painted house: " + same + " of " + all + " points match house.jpg (neoni-house.png)");
                    }
                }
            }
            finally { mainframe.ModAsk = askWas; }
            if (wrong.Count > 0) throw new Exception("Neoni's house pictures went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS Neoni's house pictures missing from her data are laid again at start, a picture there kept and a door's deleted art left deleted, and her house's plan is drawn on house.jpg, not the bare floor");
        }
    }
}
#endif
