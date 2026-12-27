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
        // A mod page's corner grip: Neoni's open book dragged half as big again is made again at that size, its pages and
        // their words grown with it; the size is kept for that page and opens with it again; the Mainframe is untouched.
        private void SmokeModPageGrip(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-grip");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT page grip: this build doesn't carry Neoni"); return; }
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            const string title = "Ink & Ember > Cookbooks";
            try
            {
                mods.Clear();
                mods.LayHerPack();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                // Her pages keep one size per kind (API 27): sizes set and read by the group she names for a page.
                System.Reflection.MethodInfo grouped = pet.GetType().GetMethod("SizeGroup", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (grouped == null) wrong.Add("Neoni names no size group for her pages");
                Func<string, string> groupOf = delegate(string page) { return grouped == null ? null : (string)grouped.Invoke(null, new object[] { page }); };
                SetPageSize("neoni", title, groupOf(title), 1f);
                Font font = (Font)pet.GetType().GetMethod("KeyFont", hidden).Invoke(pet, null);
                System.Reflection.MethodInfo bookPage = pet.GetType().GetMethod("BookPage", hidden), open = pet.GetType().GetMethod("Open", hidden);
                Func<Control> make = delegate { return (Control)bookPage.Invoke(pet, new object[] { font, 0 }); };
                Func<Control> shownBook = delegate
                {
                    Form sheet = mainframe.ModPageShown;
                    Queue<Control> next = new Queue<Control>();
                    if (sheet != null) next.Enqueue(sheet);
                    while (next.Count > 0) { Control one = next.Dequeue(); if (one.GetType().Name == "Book") return one; foreach (Control child in one.Controls) next.Enqueue(child); }
                    return null;
                };
                Action<Func<bool>> settle = delegate(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
                open.Invoke(pet, new object[] { title, make });
                settle(() => shownBook() != null);
                Control small = shownBook();
                if (small == null) throw new Exception("Neoni's book didn't open as a page");
                if (!mainframe.ModPageGrips) wrong.Add("her book's page has no corner grip");
                int wideWas = mainframe.ModPageShown.Width, smallLit = Lit(small), bookWas = small.Width;
                // As it stands with her page open: opening a page brings the Mainframe up, and the grip must leave it so.
                Size frameWas = mainframe.Size;
                mainframe.PictureModPage(Path.Combine(output, "grip-100.png"));
                mainframe.DragModPage((int)Math.Round(wideWas * 1.5));
                settle(() => shownBook() != null && shownBook() != small);
                Control big = shownBook();
                if (big == null || big == small) throw new Exception("the page wasn't made again after its grip was let go");
                settle(() => big.IsHandleCreated);
                mainframe.PictureModPage(Path.Combine(output, "grip-150.png"));
                float grew = big.Width / (float)bookWas, kept = PageSize("neoni", title, groupOf(title));
                double lit = Lit(big) / (double)Math.Max(1, smallLit);
                if (grew < 1.35f || grew > 1.65f) wrong.Add("the book grew " + grew.ToString("0.00") + " times, not about 1.5");
                if (Math.Abs(kept - 1.5f) > 0.05f) wrong.Add("the page's size kept as " + kept + ", not 1.5");
                // Its words grown too: what the book lights is about 1.5 squared as much, not only its frame's 1.5.
                if (lit < 1.8) wrong.Add("the book's drawing lit " + lit.ToString("0.00") + " times what it did, so its words didn't grow with it");
                // Opened again from her house, at the size it was left.
                open.Invoke(pet, new object[] { title, make });
                settle(() => shownBook() != null && shownBook() != big);
                Control again = shownBook();
                if (again == null || Math.Abs(again.Width / (float)bookWas - 1.5f) > 0.15f) wrong.Add("opened again, the book wasn't at its kept size: " + (again == null ? "not shown" : again.Width + " wide against " + bookWas));
                if (mainframe.Size != frameWas) wrong.Add("the Mainframe changed size: " + frameWas + " to " + mainframe.Size);
                SetPageSize("neoni", title, groupOf(title), 1f);
                // Her house the same way, pictured at both sizes for a look: its map, keys and the windows joined to it.
                pet.GetType().GetMethod("ShowHouse", hidden).Invoke(pet, null);
                settle(() => mainframe.ModPageTitle == "Neoni House");
                if (mainframe.ModPageTitle != "Neoni House" || groupOf("Neoni House") != "house") wrong.Add("House title or size group");
                Form house = mainframe.ModPageShown;
                if (house == null || !mainframe.ModPageGrips) wrong.Add("her house's page has no corner grip");
                else
                {
                    mainframe.PictureModPage(Path.Combine(output, "grip-house-100.png"));
                    FormWindowState beforeHouse = mainframe.WindowState;
                    mainframe.WindowState = FormWindowState.Minimized;
                    Application.DoEvents();
                    if (house.Owner != null || !house.Visible || !mainframe.ModPageUp("neoni"))
                        wrong.Add("minimising Mainframe hid Neoni House");
                    mainframe.DragModPage((int)Math.Round(house.Width * 1.5));
                    settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != house);
                    Application.DoEvents();
                    if (mainframe.WindowState != FormWindowState.Minimized || !mainframe.ModPageUp("neoni"))
                        wrong.Add("resizing House restored Mainframe or hid the House");
                    mainframe.WindowState = beforeHouse;
                    mainframe.PictureModPage(Path.Combine(output, "grip-house-150.png"));
                    if (Math.Abs(PageSize("neoni", "Neoni", groupOf("Neoni")) - 1.5f) > 0.05f) wrong.Add("her house's size kept as " + PageSize("neoni", "Neoni", groupOf("Neoni")));
                }
                SetPageSize("neoni", "Neoni", groupOf("Neoni"), 1f);
                OneSizePerKind(pet, font, open, groupOf, settle, wrong);
                // Every page of hers at 100%, 150% and 200%, her house with Thinking and Ink & Ember's area open beside and
                // under it: what is laid in later and what is joined to it grow with the page.
                string shots = Path.Combine(output, "pages");
                Directory.CreateDirectory(shots);
                object[][] pages = {
                    new object[] { "Neoni House", null }, new object[] { "Computer > Groceries", "Store" }, new object[] { "Computer > Jobs", "JobsSite" },
                    new object[] { "Computer > Odd jobs", "OddJobs" }, new object[] { "Computer > Wants", "Wants" }, new object[] { "Computer > Workbook", "Workbook", 0 },
                    new object[] { "Coop", "Coop" }, new object[] { "Craft Corner", "CraftCorner", 0 }, new object[] { "Ink & Ember > Cookbooks", "CookbooksPage", -1 },
                    new object[] { "Ink & Ember > Cookbooks", "BookPage", 0 }, new object[] { "Ink & Ember > Her writing", "Shelved", 0 },
                    new object[] { "Ink & Ember > Her journal", "JournalPage" }, new object[] { "Ink & Ember > Her desires", "DesiresPage" } };
                System.Reflection.FieldInfo keysField = pet.GetType().GetField("brainKeys", hidden);
                System.Reflection.MethodInfo think = Array.Find(pet.GetType().GetMethods(hidden), one => one.Name == "Think" && one.GetParameters().Length == 2);
                Dictionary<string, float> grownBy = new Dictionary<string, float>();
                Dictionary<string, string> smallestOn = new Dictionary<string, string>();
                foreach (object[] one in pages)
                {
                    string named = (string)one[0], maker = (string)one[1];
                    string slug = System.Text.RegularExpressions.Regex.Replace((named + (maker == "BookPage" ? " book" : "")).ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
                    foreach (float size in new[] { 1f, 1.5f, 2f })
                    {
                        SetPageSize("neoni", named, groupOf(named), size);
                        Form had = mainframe.ModPageShown;
                        if (maker == null) pet.GetType().GetMethod("ShowHouse", hidden).Invoke(pet, null);
                        else
                        {
                            System.Reflection.MethodInfo made = Array.Find(pet.GetType().GetMethods(hidden), m => m.Name == maker && m.ReturnType == typeof(Control));
                            object[] given = one.Length > 2 ? new object[] { font, one[2] } : new object[] { font };
                            open.Invoke(pet, new object[] { named, (Func<Control>)delegate { return (Control)made.Invoke(pet, given); } });
                        }
                        settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != had && mainframe.ModPageTitle == named);
                        string at = slug + "-" + (int)Math.Round(size * 100);
                        float least = float.MaxValue, pictured = 0;
                        string smallest = "";
                        if (maker == null)
                        {
                            think.Invoke(pet, new object[] { true, false });
                            settle(() => mainframe.JoinedShown("right") != null);
                            Control tiles = Find(mainframe.ModPageShown, typeof(Mainframe.Drawers));
                            // Each of her house's areas opened under it in turn: Ink & Ember's is the one measured.
                            string[] drawers = { "fridge", "computer", "ink-ember", "craft-corner", "coop", "garden", "upgrades" };
                            for (int d = 0; d < drawers.Length; d++)
                            {
                                Form was = mainframe.JoinedShown("below");
                                if (tiles != null) ((Mainframe.Drawers)tiles).Pick(d);
                                settle(() => mainframe.JoinedShown("below") != null && mainframe.JoinedShown("below") != was);
                                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                                mainframe.PictureJoined("below", Path.Combine(shots, at + "-below-" + drawers[d] + ".png"));
                                Sized(mainframe.JoinedShown("below"), ref least, ref pictured, ref smallest);
                                if (d == 2)
                                {
                                    Control held = Held(mainframe.JoinedShown("below"));
                                    grownBy["below " + size] = held == null ? 0 : held.Height;
                                }
                            }
                            Control keys = (Control)keysField.GetValue(pet);
                            grownBy["keys " + size] = keys == null ? 0 : keys.Height;
                            mainframe.PictureJoined("right", Path.Combine(shots, at + "-right.png"));
                        }
                        mainframe.PictureModPage(Path.Combine(shots, at + ".png"));
                        grownBy[slug + " " + size] = mainframe.ModPageShown == null ? 0 : mainframe.ModPageShown.Width;
                        foreach (Form window in new[] { mainframe.ModPageShown, maker == null ? mainframe.JoinedShown("right") : null })
                            Sized(window, ref least, ref pictured, ref smallest);
                        smallestOn[slug] = smallest;
                        grownBy[slug + " type " + size] = least;
                        grownBy[slug + " pictures " + size] = pictured;
                    }
                    SetPageSize("neoni", named, groupOf(named), 1f);
                    // Nothing on it kept its first size: its smallest type and its pictures shown as they are grew too.
                    if (grownBy[slug + " type 1.5"] < grownBy[slug + " type 1"] * 1.35f) wrong.Add(named + " at 150%: its smallest type, " + smallestOn[slug] + ", stayed " + grownBy[slug + " type 1.5"].ToString("0.0") + " against " + grownBy[slug + " type 1"].ToString("0.0"));
                    if (grownBy[slug + " pictures 1"] > 0 && grownBy[slug + " pictures 1.5"] < grownBy[slug + " pictures 1"] * 1.35f) wrong.Add(named + " at 150%: a picture on it kept its first size");
                }
                // On her house grown, the keys laid in after it opened and the area joined under it grew with it.
                foreach (string part in new[] { "keys", "below" })
                    if (grownBy[part + " 1"] <= 0 || grownBy[part + " 1.5"] < grownBy[part + " 1"] * 1.35f) wrong.Add("on her house at 150%, " + (part == "keys" ? "the Thinking and Brain map keys" : "the area under it") + " stayed " + grownBy[part + " 1.5"] + " high against " + grownBy[part + " 1"]);
                if (mainframe.ModPageShown != null) mainframe.ModPageShown.Close();
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " a mod page's corner grip: one size per kind of her pages (her journal stretched, her workbook and a cookbook's page open at its size, her house at its own, sizes kept by title merged into their group, the larger kept); Neoni's book dragged to 1.5 times is made again at that size with its words grown (lit " + lit.ToString("0.00") + " times), the size kept for the page and opened with again, the Mainframe untouched" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally { mainframe.ModAsk = askWas; }
        }

        // One size per kind of page: her journal stretched half as big again, her workbook and a cookbook's page open at that
        // size and her house at its own; a size kept by title from before goes into its group, the larger of its pages'.
        private void OneSizePerKind(object pet, Font font, System.Reflection.MethodInfo open, Func<string, string> groupOf, Action<Func<bool>> settle, List<string> wrong)
        {
            System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Func<string, object[], Func<Control>> maker = delegate(string named, object[] given)
            {
                System.Reflection.MethodInfo made = Array.Find(pet.GetType().GetMethods(hidden), m => m.Name == named && m.ReturnType == typeof(Control));
                return delegate { return (Control)made.Invoke(pet, given); };
            };
            Action<string, Func<Control>> show = delegate(string named, Func<Control> make)
            {
                Form had = mainframe.ModPageShown;
                if (make == null) pet.GetType().GetMethod("ShowHouse", hidden).Invoke(pet, null);
                else open.Invoke(pet, new object[] { named, make });
                settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != had && mainframe.ModPageTitle == named);
            };
            const string journal = "Ink & Ember > Her journal", workbook = "Computer > Workbook", cookbooks = "Ink & Ember > Cookbooks";
            if (groupOf(journal) != groupOf(workbook) || groupOf(journal) != groupOf(cookbooks) || groupOf("Neoni") == groupOf(journal) || groupOf("Computer > Groceries") == groupOf(journal))
                wrong.Add("her size groups: journal " + groupOf(journal) + ", workbook " + groupOf(workbook) + ", cookbooks " + groupOf(cookbooks) + ", house " + groupOf("Neoni") + ", groceries " + groupOf("Computer > Groceries"));
            SetPageSize("neoni", journal, groupOf(journal), 1f);
            SetPageSize("neoni", "Neoni", groupOf("Neoni"), 1f);
            show(journal, maker("JournalPage", new object[] { font }));
            Form small = mainframe.ModPageShown;
            mainframe.DragModPage((int)Math.Round(small.Width * 1.5));
            settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != small);
            float books = PageSize("neoni", journal, groupOf(journal));
            if (Math.Abs(books - 1.5f) > 0.05f) wrong.Add("her journal stretched kept " + books + " for her books, not 1.5");
            show(workbook, maker("Workbook", new object[] { font, 0 }));
            if (Math.Abs(mainframe.ModPageMore - books) > 0.01f) wrong.Add("her workbook opened at " + mainframe.ModPageMore + ", not her journal's " + books);
            show(cookbooks, maker("BookPage", new object[] { font, 0 }));
            if (Math.Abs(mainframe.ModPageMore - books) > 0.01f) wrong.Add("a cookbook's page opened at " + mainframe.ModPageMore + ", not her journal's " + books);
            show("Neoni House", null);
            if (Math.Abs(mainframe.ModPageMore - 1f) > 0.01f) wrong.Add("her house opened at " + mainframe.ModPageMore + " after her journal was stretched");
            SetPageSize("neoni", "Neoni", 1.3f);
            if (Math.Abs(PageSize("neoni", "Neoni House", groupOf("Neoni House")) - 1.3f) > 0.01f || PageSize("neoni", "Neoni") != 1f)
                wrong.Add("her old Neoni size did not move to the House group");
            SetPageSize("neoni", "Neoni House", "house", 1f);
            SetPageSize("neoni", journal, groupOf(journal), 1f);
            // From before groups: groceries kept at 1.4 and jobs at 1.2 by title; her computer's pages open at 1.4 once both have.
            const string groceries = "Computer > Groceries", jobs = "Computer > Jobs";
            SetPageSize("neoni", groceries, groupOf(groceries), 1f);
            SetPageSize("neoni", groceries, 1.4f);
            SetPageSize("neoni", jobs, 1.2f);
            show(jobs, maker("JobsSite", new object[] { font }));
            float first = mainframe.ModPageMore;
            show(groceries, maker("Store", new object[] { font }));
            float second = mainframe.ModPageMore;
            show(jobs, maker("JobsSite", new object[] { font }));
            if (Math.Abs(first - 1.2f) > 0.01f || Math.Abs(second - 1.4f) > 0.01f || Math.Abs(mainframe.ModPageMore - 1.4f) > 0.01f || PageSize("neoni", groceries) != 1f || PageSize("neoni", jobs) != 1f)
                wrong.Add("sizes kept by title into their group: jobs " + first + ", groceries " + second + ", jobs again " + mainframe.ModPageMore + ", left by title " + PageSize("neoni", groceries) + " and " + PageSize("neoni", jobs));
            SetPageSize("neoni", groceries, groupOf(groceries), 1f);
        }

        // A window's smallest type, and how wide the pictures in it shown at their own size are, all added.
        private static void Sized(Control under, ref float least, ref float pictured, ref string smallest)
        {
            if (under == null) return;
            Queue<Control> next = new Queue<Control>();
            next.Enqueue(under);
            while (next.Count > 0)
            {
                Control one = next.Dequeue();
                if (!(one is Form) && one.Visible && one.Font.SizeInPoints < least) { least = one.Font.SizeInPoints; smallest = one.GetType().Name + (one.Text.Length > 0 ? " \"" + (one.Text.Length > 30 ? one.Text.Substring(0, 30) : one.Text) + "\"" : "") + (one.Parent == null ? "" : " in " + one.Parent.GetType().Name); }
                PictureBox picture = one as PictureBox;
                if (picture != null && picture.GetType() == typeof(PictureBox) && picture.Image != null && (picture.SizeMode == PictureBoxSizeMode.Normal || picture.SizeMode == PictureBoxSizeMode.CenterImage)) pictured += picture.Image.Width;
                // A picture that fits itself to its box, as her plans and scenes do: as wide as it is shown.
                System.Reflection.PropertyInfo shown = picture == null || picture.Image == null ? null : picture.GetType().GetProperty("Shown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (shown != null) pictured += picture.Image.Width * (float)shown.GetValue(picture, null);
                foreach (Control child in one.Controls) next.Enqueue(child);
            }
        }

        // What a joined window holds: the mod's own control, the biggest one inside its scrolling box.
        private static Control Held(Form window)
        {
            Control best = null;
            if (window == null) return null;
            foreach (Control box in window.Controls)
                foreach (Control one in box.Controls)
                    if (best == null || one.Width * one.Height > best.Width * best.Height) best = one;
            return best;
        }

        // The first control of a kind under another, or null.
        private static Control Find(Control under, Type kind)
        {
            if (under == null) return null;
            Queue<Control> next = new Queue<Control>();
            next.Enqueue(under);
            while (next.Count > 0) { Control one = next.Dequeue(); if (kind.IsInstanceOfType(one)) return one; foreach (Control child in one.Controls) next.Enqueue(child); }
            return null;
        }

        // How many of a control's pixels its drawing lights, as it draws itself.
        private static int Lit(Control control)
        {
            using (Bitmap shot = new Bitmap(Math.Max(1, control.Width), Math.Max(1, control.Height)))
            {
                control.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                int lit = 0;
                for (int y = 0; y < shot.Height; y++)
                    for (int x = 0; x < shot.Width; x++)
                    {
                        Color one = shot.GetPixel(x, y);
                        if (one.R + one.G + one.B > 300) lit++;
                    }
                return lit;
            }
        }
    }
}
#endif
