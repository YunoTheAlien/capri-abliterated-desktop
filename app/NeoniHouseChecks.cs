#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Neoni's pictures laid again when her data folder lost them, never over one of hers; a door's deleted art stays
        // deleted; and her house's plan drawn on her painted house, not the bare floor of her walk boxes.
        private void SmokeNeoniHouse(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-house");
            if (Directory.Exists(fresh)) throw new IOException("House needs fresh smoke output");
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try
            {
                Mods.Stock(fresh);
                string art = Path.Combine(Mods.DoorFolder(fresh, "neoni"), "art");
                if (!File.Exists(Path.Combine(art, "house.jpg"))) { checks.Add("LIMIT Neoni's house: this build doesn't carry her pictures"); return; }
                if (Directory.GetFiles(art, "dive-*").Length != 0 || File.Exists(Path.Combine(art, "ui-craft-dive.png")))
                    wrong.Add("retired town art bundled in House");
                string[] paneIcons = {
                    "ui-house-fridge.png", "ui-house-computer.png", "ui-house-ink-ember.png", "ui-house-craft-corner.png", "ui-house-coop.png", "ui-house-garden.png", "ui-house-upgrades.png",
                    "ui-computer-groceries.png", "ui-computer-jobs.png", "ui-computer-workbook.png", "ui-computer-odd-jobs.png", "ui-computer-circuits.png", "ui-computer-budget.png",
                    "ui-ink-cookbooks.png", "ui-ink-writing.png", "ui-ink-journal.png", "ui-ink-dreams.png", "ui-craft-crafts.png", "ui-craft-block-placer.png",
                    "ui-coop-hens.png", "ui-coop-feed.png", "ui-coop-eggs.png", "ui-coop-treats.png", "ui-hen-brown.png", "ui-hen-cream.png", "ui-hen-speckled.png", "ui-hen-charcoal.png",
                    "ui-garden-empty.png", "ui-garden-workshop.png", "ui-wants.png", "ui-wants-shelf.png"
                };
                foreach (string name in paneIcons)
                {
                    string path = Path.Combine(art, name);
                    if (!File.Exists(path)) { wrong.Add(name + " not laid"); continue; }
                    try
                    {
                        using (Bitmap picture = new Bitmap(path))
                        {
                            bool clearEdge = Image.IsAlphaPixelFormat(picture.PixelFormat);
                            int clear = 0;
                            for (int y = 0; y < picture.Height; y++)
                                for (int x = 0; x < picture.Width; x++)
                                {
                                    int alpha = picture.GetPixel(x, y).A;
                                    if (alpha == 0) clear++;
                                    if ((x == 0 || y == 0 || x == picture.Width - 1 || y == picture.Height - 1) && alpha != 0) clearEdge = false;
                                }
                            if (!clearEdge || clear * 10 < picture.Width * picture.Height) wrong.Add(name + " has an opaque background or edge");
                        }
                    }
                    catch (Exception error) { wrong.Add(name + " didn't open: " + error.Message); }
                }
                string doorArt = Path.Combine(Mods.DoorFolder(fresh, Mods.DoorId), "art");
                string[] doorFiles = Directory.Exists(doorArt) ? Directory.GetFiles(doorArt) : new string[0];
                string dishes = Path.Combine(art, "dishes.png");
                if (File.Exists(Path.Combine(art, "house-her.png"))) wrong.Add("retired House character bundled in the mod");
                string[] restock = { "house.jpg", "house-parts.png", "house-birds.png", "house-birds-side.png", "house-coop.png", "house-coop-fence.png", "house-coop-divider.png", "ui-house-fridge.png" };
                foreach (string gone in restock) File.Move(Path.Combine(art, gone), Path.Combine(fresh, gone));
                File.WriteAllBytes(dishes, new byte[] { 1, 2, 3 });
                if (doorFiles.Length > 0) File.Move(doorFiles[0], Path.Combine(fresh, "prior-door-art"));
                Mods.Stock(fresh);
                foreach (string back in restock)
                    if (!File.Exists(Path.Combine(art, back))) wrong.Add(back + " not laid again");
                if (new FileInfo(dishes).Length != 3) wrong.Add("dishes.png laid over the one there");
                if (doorFiles.Length > 0 && File.Exists(doorFiles[0])) wrong.Add("a door's deleted " + Path.GetFileName(doorFiles[0]) + " laid again");
            }
            finally { Mods.LayAsShipped = false; }
            // Her own Neoni with its pictures gone, as after her data was cleared: stocked again at start, then her plan.
            Mods mods = ModList;
            string root = Path.GetDirectoryName(mods.Folder);
            string hers = Path.Combine(Mods.DoorFolder(root, "neoni"), "art");
            if (Directory.Exists(hers)) Directory.Move(hers, Path.Combine(fresh, "prior-art"));
            string legacy = Path.GetDirectoryName(hers);
            Directory.CreateDirectory(hers);
            string[] kept = { "dive-v1.json", "dive-v1.json.bak", "dive-v1.json.new", "dive-v1.json.recover", "art/dive-layout.txt" };
            foreach (string key in kept) File.WriteAllText(Path.Combine(legacy, key), "preserve " + key);
            Mods.Stock(root);
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                mods.Clear();
                mods.LayHerPack();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                string data = Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                if (!string.Equals(Path.GetFullPath(data), Path.GetFullPath(Mods.DoorFolder(root, "neoni")), StringComparison.OrdinalIgnoreCase))
                    wrong.Add("her Neoni's data folder " + data + " isn't where her pictures are laid");
                string painted = Path.Combine(Path.Combine(data, "art"), "house.jpg");
                CheckKitchenArt(pet,output);
                const System.Reflection.BindingFlags privateMember = System.Reflection.BindingFlags.NonPublic;
                var walk = (Bitmap)pet.GetType().GetProperty("HerSheet", privateMember | System.Reflection.BindingFlags.Instance).GetValue(pet, null);
                if (walk == null || walk.Size != new Size(512, 2048)) throw new Exception("Default House chibi missing or cropped");
                checks.Add("PASS House uses the default model pack's four chibi facings");
                checks.Add("PASS Neoni grocery, cookbook and kept meal pictures");
                CheckCoopArt(pet, output);
                checks.Add("PASS House flock: six hens including one hatchling, rooster, both views and movement");
                List<Mainframe.Tool> tools = mainframe.Tools();
                if (tools.FindIndex(t => t.Id == "tile:neoni:neoni house") < 0 || tools.Exists(t => t.Short == "Neoni Dive"))
                    throw new Exception("Neoni House isn't in TOOLS alone, without a Dive tile");
                INeonDive compat = Array.Find(LiveHosts(), one => one.Id == "neoni");
                compat.Prepare(delegate { throw new Exception("Retired town requested a sheet"); });
                compat.OpenDive();
                if (compat.HasTown || compat.Visiting || typeof(Companion).Assembly.GetType("DesktopNeon.DiveWorld") != null)
                    wrong.Add("retired native town available");
                foreach (string key in kept)
                    if (File.ReadAllText(Path.Combine(legacy, key)) != "preserve " + key) wrong.Add("House changed " + key);
                if (wrong.Count == 0) checks.Add("PASS House only, town calls dormant and old saves, recovery copies and layout preserved");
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
            checks.Add("PASS Neoni's house and 31 transparent pane icons missing from her data are laid again at start, every pane icon has a clear background and edge, a picture there is kept and a door's deleted art left deleted, and her house's plan is drawn on house.jpg, not the bare floor");
        }

        private static void CheckCoopArt(object pet, string output)
        {
            var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Type type = pet.GetType();
            var store = ((INeonHost)type.GetField("neonApp", hidden).GetValue(pet)).Store;
            string[] keys = { "hens", "bought wants", "chick since" };
            string[] saved = Array.ConvertAll(keys, key => store.Get(key, ""));
            try
            {
                store.Set(keys[0], "Ash;Fern;Poppy;Sage;Snow;Dot");
                store.Set(keys[1], "Rooster|Coop");
                store.Set(keys[2], DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var draw = type.GetMethod("CoopScene", hidden);
                using (Bitmap first = (Bitmap)draw.Invoke(pet, null))
                using (Bitmap plan = (Bitmap)type.GetMethod("Plan", hidden).Invoke(pet, null))
                {
                    foreach (string key in new[] { "houseBirds", "coopBirds", "coopFloor", "coopFence" })
                        if (type.GetField(key, hidden).GetValue(pet) == null) throw new Exception("Missing art: " + key);
                    var flock = (System.Collections.IList)type.GetField("flock", hidden).GetValue(pet);
                    if (flock.Count != 7) throw new Exception("Flock drawn twice or cut off: " + flock.Count);
                    var step = type.GetMethod("Step", hidden);
                    int moved = 0;
                    for (int tick = 0; tick < 20; tick++) if ((bool)step.Invoke(pet, null)) moved++;
                    if (moved == 0) throw new Exception("Flock never moved");
                    plan.Save(Path.Combine(output, "house-flock.png"), System.Drawing.Imaging.ImageFormat.Png);
                    first.Save(Path.Combine(output, "coop-first.png"), System.Drawing.Imaging.ImageFormat.Png);
                    using (Bitmap next = (Bitmap)draw.Invoke(pet, null))
                    {
                        int changes = 0;
                        for (int y = 0; y < next.Height; y += 3)
                            for (int x = 0; x < next.Width; x += 3)
                                if (first.GetPixel(x, y) != next.GetPixel(x, y)) changes++;
                        if (changes < 50) throw new Exception("Stationary coop picture");
                        next.Save(Path.Combine(output, "coop-later.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
            }
            finally { for (int i = 0; i < keys.Length; i++) store.Set(keys[i], saved[i]); }
        }

        private static void CheckKitchenArt(object pet,string output)
        {
            var hidden=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Type type=pet.GetType();
            var icon=type.GetMethod("Icon",hidden);
            var recipeIcon=type.GetMethod("RecipeIcon",hidden);
            var constants=System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var starters=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string list in new[]{"RecipesStock","MoreRecipesStock"})
                foreach (string line in ((string)type.GetField(list,constants).GetRawConstantValue()).Split('\n'))
                    if (line.StartsWith("## ")) starters.Add("meal: "+line.Substring(3).Trim());
            var stock=(System.Collections.IDictionary)type.GetField("groceries",hidden).GetValue(pet);
            var recipes=(System.Collections.IList)type.GetField("recipes",hidden).GetValue(pet);
            if (stock.Count<107 || recipes.Count<29) throw new Exception("Missing starter groceries or recipes");
            var names=new List<string>();
            foreach (string key in stock.Keys) names.Add(key);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            var plates=(System.Collections.IDictionary)type.GetField("bookPlates",hidden).GetValue(pet);
            foreach (object recipe in recipes)
                names.Add("meal: "+recipe.GetType().GetField("Title").GetValue(recipe));
            using (var panel=new Bitmap(960,((names.Count+7)/8)*76))
            using (var g=Graphics.FromImage(panel))
            {
                g.Clear(Neon.Ground);
                for(int i=0;i<names.Count;i++)
                {
                    string name=names[i];
                    // SmokeNeoniMod also inserts a discovered recipe. Exercise the same fallback as the book.
                    Bitmap picture=i<stock.Count ? (Bitmap)icon.Invoke(pet,new object[]{name}) :
                        (Bitmap)recipeIcon.Invoke(pet,new object[]{recipes[i-stock.Count]});
                    if (picture==null || picture.Width!=48 || picture.Height!=48 ||
                        (starters.Contains(name) && !plates.Contains(name))) throw new Exception("Missing picture for "+name);
                    int pixels=0;
                    for(int y=0;y<48;y+=2) for(int x=0;x<48;x+=2)
                        if (picture.GetPixel(x,y).A>128) pixels++;
                    if (pixels<36) throw new Exception("Empty picture for "+name);
                    int left=i%8*120,top=i/8*76;
                    g.DrawImageUnscaled(picture,left+36,top);
                    using (var style = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                        FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                        g.DrawString(name.Replace("meal: ",""), Neon.Type(12, true, GraphicsUnit.Pixel), Brushes.White, new Rectangle(left, top+48, 120, 25), style);
                }
                panel.Save(Path.Combine(output,"neoni-pantry.png"));
                if(starters.Count<29 || !starters.IsSubsetOf(names)) throw new Exception("Missing starter dishes");
            }
            foreach (string page in new[]{"CookbooksPage","Store"})
            {
                object[] args=page=="Store" ? new object[]{SystemFonts.MessageBoxFont} :
                    new object[]{SystemFonts.MessageBoxFont,recipes.Count-1};
                using (Control view=(Control)type.GetMethod(page,hidden).Invoke(pet,args))
                using (Bitmap image=new Bitmap(view.Width,view.Height))
                {
                    view.BackColor=Neon.Ground;
                    view.DrawToBitmap(image,view.ClientRectangle);
                    image.Save(Path.Combine(output,"neoni-"+page+".png"));
                }
            }
        }
    }
}
#endif
