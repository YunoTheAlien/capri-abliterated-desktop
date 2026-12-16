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
        // The block placer from Neoni: its tile shows only while it runs and opens it with her in; free time enters only
        // an open page, asks where she is without opening it, and leaves when time is up or it closes. A stand-in answers.
        private void SmokeBlockTile(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-block-tile");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT block tile: this build doesn't carry Neoni"); return; }
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            Action<Func<bool>> settle = delegate(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
            float[] wide = new float[3];
            try
            {
                mods.Clear();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                settle(() => mods.PetId == "neoni");
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Type kind = pet.GetType();
                Func<string, object[], object> call = delegate(string name, object[] given) { return kind.GetMethod(name, hidden).Invoke(pet, given); };
                Func<string, bool> flag = delegate(string name) { return (bool)kind.GetField(name, hidden).GetValue(pet); };
                Action<string, bool> setFlag = delegate(string name, bool on) { kind.GetField(name, hidden).SetValue(pet, on); };
                System.Reflection.PropertyInfo busy = kind.GetProperty("BusyUntil", hidden);
                ICapriHost host = (ICapriHost)kind.GetField("capri", hidden).GetValue(pet);
                // Her Craft Corner under her house, its tiles by name, pictured at a size.
                Func<float, string, Control> corner = delegate(float size, string picture)
                {
                    SetPageSize("neoni", "Neoni", size);
                    Form had = mainframe.ModPageShown;
                    call("ShowHouse", null);
                    settle(() => mainframe.ModPageShown != null && mainframe.ModPageShown != had && mainframe.ModPageTitle == "Neoni");
                    Control tiles = Find(mainframe.ModPageShown, typeof(Mainframe.Drawers));
                    if (tiles == null) return null;
                    Form was = mainframe.JoinedShown("below");
                    ((Mainframe.Drawers)tiles).Pick(3);
                    settle(() => mainframe.JoinedShown("below") != null && mainframe.JoinedShown("below") != was);
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (picture != null) mainframe.PictureJoined("below", Path.Combine(output, picture));
                    return mainframe.JoinedShown("below");
                };
                Func<Control, string, Control> namedTile = delegate(Control under, string label)
                {
                    Queue<Control> next = new Queue<Control>();
                    if (under != null) next.Enqueue(under);
                    while (next.Count > 0) { Control one = next.Dequeue(); if (one.AccessibleName == label) return one; foreach (Control child in one.Controls) next.Enqueue(child); }
                    return null;
                };
                Func<Control, Control> tileIn = under => namedTile(under, "Block placer");
                Control without = corner(1f, null);
                if (tileIn(without) != null) wrong.Add("with no block placer, her Craft Corner still had its tile");
                Control diveTile = namedTile(without, "Neoni Dive");
                if (diveTile == null || namedTile(mainframe.ModPageShown, "Follow her") == null) wrong.Add("missing Dive or the house follow pin");
                else
                {
                    typeof(Control).GetMethod("OnClick", hidden).Invoke(diveTile, new object[] { EventArgs.Empty });
                    mainframe.ModPageShown.Close();
                    Application.DoEvents();
                    DiveWindow open = null;
                    foreach (Form f in Application.OpenForms) if (f is DiveWindow) open = (DiveWindow)f;
                    if (open == null || !open.Visible) wrong.Add("Dive did not stay open after leaving the house");
                    else open.Close();
                }
                // The stand-in: it notes what it hears; its page is up while "up" is there, she in it while "in" is.
                string stand = Path.Combine(output, "block-placer" + Mods.CodeExtension);
                File.WriteAllText(stand, "// capri-mod: 1\n// id: block-placer\n// name: Block placer\n// version: 0.0.1\n// author: Smoke\n// description: A test.\n"
                    + "using System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { ICapriHost h; string At(string f) { return Path.Combine(h.Folder, f); }\n"
                    + "public void Start(ICapriHost host) { h = host; h.Mods.Received += (from, topic, said) => { File.AppendAllText(At(\"heard\"), topic + \" \" + said + \"\\n\"); bool up = File.Exists(At(\"up\"));\n"
                    + "if (topic == \"blockplacer do\" && said.Contains(\"herWhere\")) h.Mods.SendTo(from, \"blockplacer did\", up ? \"{\\\"id\\\":\\\"m1\\\",\\\"result\\\":{\\\"on\\\":\" + (File.Exists(At(\"in\")) ? \"true\" : \"false\") + \",\\\"x\\\":0}}\" : \"{\\\"waiting\\\":true,\\\"id\\\":\\\"m1\\\"}\");\n"
                    + "if (topic == \"blockplacer do\" && said.Contains(\"herLeave\")) File.Delete(At(\"in\"));\n"
                    + "if (topic == \"blockplacer open\" && (up || !said.Contains(\"ifOpen\"))) { File.WriteAllText(At(\"up\"), \"\"); File.WriteAllText(At(\"in\"), \"\"); h.Mods.SendTo(from, \"blockplacer opened\", \"{\\\"her\\\":true}\"); } }; }\n"
                    + "public bool Heard(string w) { return false; } public void Stop() { } }\n");
                if (!mainframe.ImportMod(stand)) throw new Exception("The block placer stand-in was refused: " + mainframe.ModStatusText);
                settle(() => mods.All.Exists(one => one.File.Id == "block-placer" && one.On));
                string folder = Path.Combine(mods.HomeOf("block-placer"), "block-placer-data");
                Func<string, string> at = delegate(string file) { return Path.Combine(folder, file); };
                Func<string> heard = delegate { return File.Exists(at("heard")) ? File.ReadAllText(at("heard")) : ""; };
                Func<string, int> times = delegate(string what) { int count = 0, from = 0; string all = heard(); while ((from = all.IndexOf(what, from, StringComparison.Ordinal)) >= 0) { count++; from += what.Length; } return count; };
                // Her tile, pictured at each size; pressed, it opens the block placer with her walking in.
                Control tile = null;
                float[] sizes = { 1f, 1.5f, 2f };
                for (int s = 0; s < sizes.Length; s++)
                {
                    tile = tileIn(corner(sizes[s], "block-tile-" + (int)Math.Round(sizes[s] * 100) + ".png"));
                    PictureBox shown = tile == null ? null : (PictureBox)Find(tile, typeof(PictureBox));
                    wide[s] = shown == null ? 0 : shown.Width;
                }
                SetPageSize("neoni", "Neoni", 1f);
                tile = tileIn(corner(1f, null));
                if (namedTile(mainframe.JoinedShown("below"), "Neoni Dive") == null) wrong.Add("missing Dive beside Block placer");
                if (tile == null) wrong.Add("with the block placer on, her Craft Corner had no tile for it");
                else
                {
                    if (wide[1] < wide[0] * 1.35f || wide[2] < wide[0] * 1.8f) wrong.Add("its tile's picture didn't grow with her house: " + wide[0] + ", " + wide[1] + ", " + wide[2]);
                    bool closedNote = false;
                    foreach (Control part in tile.Controls) if (part is Label && part.Text == "closed") closedNote = true;
                    if (!closedNote) wrong.Add("with its page closed, its tile's note didn't read closed");
                    typeof(Control).GetMethod("OnClick", hidden).Invoke(tile, new object[] { EventArgs.Empty });
                    settle(() => flag("blocksIn"));
                    if (times("blockplacer open {\"her\":true}") != 1 || !flag("blocksIn")) wrong.Add("pressed, its tile didn't open it with her walking in: " + heard().Trim().Replace("\n", " / "));
                }
                // Her free time, from out and the page shut: her place asked once, no window opened, no visit weighed.
                File.Delete(at("up")); File.Delete(at("in"));
                setFlag("blocksIn", false); setFlag("blocksOpen", false); setFlag("blocksAsked", false);
                host.Store.Set("blocks left", "");
                call("Blocks", null);
                settle(() => flag("blocksAsked"));
                call("Blocks", null);
                for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                if (times("herWhere") != 1 || !flag("blocksAsked") || flag("blocksOpen")) wrong.Add("with its page shut, her place was asked " + times("herWhere") + " times (once wanted), and it read as " + (flag("blocksOpen") ? "up" : "shut"));
                if ((bool)call("BlocksCall", new object[] { 80 })) wrong.Add("with its page shut, a visit was weighed");
                // The page up: her place answered, a visit weighed with energy for it, none when tired.
                File.WriteAllText(at("up"), "");
                call("HearBlocks", new object[] { "block-placer", "blockplacer did", "{\"id\":\"m1\",\"result\":{\"on\":false,\"x\":0}}" });
                if (!flag("blocksOpen") || flag("blocksAsked") || !(bool)call("BlocksCall", new object[] { 80 }) || (bool)call("BlocksCall", new object[] { 20 })) wrong.Add("with its page up and her out, a visit wasn't weighed as it should be");
                // Her pick: in only to a page already up, then her time there passes and she comes out.
                call("GoInBlocks", new object[] { true });
                settle(() => flag("blocksIn"));
                if (times("blockplacer open {\"her\":true,\"ifOpen\":true}") != 1 || !flag("blocksIn")) wrong.Add("her own visit didn't ask in only to an open page: " + heard().Trim().Replace("\n", " / "));
                if ((bool)call("BlocksCall", new object[] { 80 })) wrong.Add("in already, another visit was weighed");
                // Her practice piece (its own check) left unasked here: with none going, she comes out on time.
                kind.GetField("practice", hidden).SetValue(pet, null);
                busy.SetValue(pet, DateTime.UtcNow.AddMinutes(-1), null);
                call("Blocks", null);
                settle(() => times("herLeave") > 0);
                if (times("herLeave") != 1 || flag("blocksIn") || File.Exists(at("in"))) wrong.Add("her time up, she didn't come out");
                if ((bool)call("BlocksCall", new object[] { 80 })) wrong.Add("just out, she'd go straight back in, with no hour between");
                // Closed on her mid visit: out and free at once.
                setFlag("blocksIn", true);
                busy.SetValue(pet, DateTime.UtcNow.AddMinutes(30), null);
                call("HearBlocks", new object[] { "block-placer", "blockplacer closed", "{\"her\":true}" });
                if (flag("blocksIn") || flag("blocksOpen") || (DateTime)busy.GetValue(pet, null) > DateTime.UtcNow) wrong.Add("closed on her, she wasn't out and free");
                // Taken away: nothing of it left.
                Mod placer = mods.All.Find(one => one.File.Id == "block-placer");
                if (placer != null) mods.Remove(placer);
                settle(() => !mods.All.Exists(one => one.File.Id == "block-placer"));
                setFlag("blocksOpen", true);
                call("Blocks", null);
                if (flag("blocksOpen") || tileIn(corner(1f, null)) != null) wrong.Add("with the block placer gone, it still read as up or kept its tile");
                if (mainframe.ModPageShown != null) mainframe.ModPageShown.Close();
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " block placer from Neoni: its tile in her Craft Corner only while it runs, the block fox noted closed (block-tile-100/150/200.png, its picture " + wide[0] + " to " + wide[2] + " wide), pressed it opens it with her walking in; in her free time her place is asked once while its page is shut, a visit weighed only with it up, her out and rested, into an open page only, out when her time is up and free when it closes on her" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally
            {
                mainframe.ModAsk = askWas;
                SetPageSize("neoni", "Neoni", 1f);
                Mod left = mods.All.Find(one => one.File.Id == "block-placer" && one.File.Author == "Smoke");
                if (left != null) mods.Remove(left);
            }
        }
    }
}
#endif
