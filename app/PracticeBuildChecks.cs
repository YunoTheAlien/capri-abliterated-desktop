#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Neoni's practice builds: a piece planned in steps and checked before placing; one past its size refused and
        // noted, one that fits placed in her own blueprint world, saved, its notes fed back. Brains and block placer stand in.
        private void SmokeNeoniPractice(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-practice");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT neoni practice: this build doesn't carry Neoni"); return; }
            Mods mods = ModList;
            Func<bool> onWas = Keyless.On;
            Func<string, string, string> ownWas = Keyless.OwnBrain;
            Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            Queue<string> sizes = new Queue<string>(), layers = new Queue<string>();
            List<string> asked = new List<string>();
            Action<Func<bool>> settle = delegate(Func<bool> done) { for (int i = 0; i < 400 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
            int windows = Application.OpenForms.Count;
            Func<string, string> tail = delegate(string text) { text = (text ?? "").Replace("\r", ""); return text.Length <= 400 ? text : "..." + text.Substring(text.Length - 400); };
            try
            {
                mainframe.ModAsk = delegate { return true; };
                foreach (Mod old in mods.All.ToArray()) if (old.File.Id == "neoni" || old.File.Id == "block-placer") mods.Remove(old);
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                settle(() => mods.PetId == "neoni");
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                Keyless.On = delegate { return true; };
                Keyless.OwnBrain = null;
                Keyless.Send = delegate(Keyless.Engine one, string system, string words)
                {
                    lock (asked)
                    {
                        if (words.IndexOf("SIZE wide x high x deep", StringComparison.Ordinal) >= 0) { asked.Add(words); return sizes.Count > 0 ? sizes.Dequeue() : null; }
                        if (words.IndexOf("KEY a = block (part)", StringComparison.Ordinal) >= 0) { asked.Add(words); return layers.Count > 0 ? layers.Dequeue() : null; }
                    }
                    return "Fine.";
                };
                // The stand-in: it notes what it hears and answers each call as the block placer does, its tag echoed.
                string stand = Path.Combine(output, "block-placer" + Mods.CodeExtension);
                File.WriteAllText(stand, string.Join("\n", new[]
                {
                    "// capri-mod: 1", "// id: block-placer", "// name: Block placer", "// version: 0.0.1", "// author: Smoke", "// description: A test.",
                    "using System; using System.IO; using System.Text.RegularExpressions; using CapriDesktop;",
                    "public class M : ICapriMod { ICapriHost h; string At(string f) { return Path.Combine(h.Folder, f); }",
                    "public void Start(ICapriHost host) { h = host; h.Mods.Received += (from, topic, said) => { File.AppendAllText(At(\"heard\"), topic + \" \" + said + \"\\n\");",
                    "if (topic == \"blockplacer open\") h.Mods.SendTo(from, \"blockplacer opened\", \"{\\\"her\\\":true}\");",
                    "if (topic != \"blockplacer do\") return;",
                    "string tag = Regex.Match(said, \"\\\"tag\\\":\\\"([^\\\"]+)\\\"\").Groups[1].Value, call = Regex.Match(said, \"\\\"call\\\":\\\"([^\\\"]+)\\\"\").Groups[1].Value;",
                    "string result = call == \"blocks\" ? \"[{\\\"name\\\":\\\"air\\\"},{\\\"name\\\":\\\"planks\\\"},{\\\"name\\\":\\\"wool\\\"},{\\\"name\\\":\\\"stone\\\"}]\" : call == \"herPractice\" ? \"{\\\"x\\\":100,\\\"y\\\":5,\\\"z\\\":100}\" : call == \"herPlace\" ? \"true\" : call == \"herSave\" ? \"\\\"saved\\\"\" : call == \"herWhere\" ? \"{\\\"on\\\":true,\\\"x\\\":0}\" : \"null\";",
                    "h.Mods.SendTo(from, \"blockplacer did\", \"{\\\"id\\\":\\\"m1\\\",\\\"result\\\":\" + result + (tag.Length > 0 ? \",\\\"tag\\\":\\\"\" + tag + \"\\\"\" : \"\") + \"}\"); }; }",
                    "public bool Heard(string w) { return false; } public void Stop() { } }", ""
                }));
                if (!mainframe.ImportMod(stand)) throw new Exception("The block placer stand-in was refused: " + mainframe.ModStatusText);
                settle(() => mods.All.Exists(one => one.File.Id == "block-placer" && one.On));
                string folder = Path.Combine(mods.HomeOf("block-placer"), "block-placer-data");
                Func<string> heard = delegate { string file = Path.Combine(folder, "heard"); return File.Exists(file) ? File.ReadAllText(file) : ""; };
                Func<string, int> times = delegate(string what) { int count = 0, from = 0; string all = heard(); while ((from = all.IndexOf(what, from, StringComparison.Ordinal)) >= 0) { count++; from += what.Length; } return count; };
                System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Type kind = pet.GetType();
                ICapriHost host = (ICapriHost)kind.GetField("capri", hidden).GetValue(pet);
                string practice = Path.Combine(host.Folder, "practice");
                if (Directory.Exists(practice)) Directory.Delete(practice, true);
                Func<string, string> read = delegate(string name) { string file = Path.Combine(practice, name); return File.Exists(file) ? File.ReadAllText(file) : ""; };
                Func<bool> building = delegate { return kind.GetField("practice", hidden).GetValue(pet) != null; };
                // One visit of hers: free brains rested no longer, her own asks out first, then in, and the try waited for.
                Action visit = delegate
                {
                    foreach (Keyless.Engine one in Keyless.Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
                    settle(() => !(bool)kind.GetField("asking", hidden).GetValue(pet));
                    kind.GetField("blocksIn", hidden).SetValue(pet, false);
                    kind.GetMethod("GoInBlocks", hidden).Invoke(pet, new object[] { true });
                    settle(() => building());
                    settle(() => !building());
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                };
                // Past its size: refused at step 1, nothing placed, noted.
                sizes.Enqueue("SIZE 8 x 2 x 3\nPARTS frame, mattress");
                visit();
                if (read("bed try 1.md").IndexOf("END refused: 8 x 2 x 3 is past its size", StringComparison.Ordinal) < 0 || read("bed.md").IndexOf("- try 1: refused, 8 x 2 x 3 is past its size", StringComparison.Ordinal) < 0)
                    wrong.Add("a bed 8 wide wasn't refused and noted: " + tail(read("bed try 1.md")) + " / " + tail(read("bed.md")));
                if (times("herPractice") != 0 || times("herPlace") != 0) wrong.Add("a piece past its size went on to be placed");
                // Fits: planned a layer a call from her notes, placed in her own world, saved, its best noted.
                int before = asked.Count;
                sizes.Enqueue("SIZE 3 x 2 x 2\nPARTS frame, mattress");
                layers.Enqueue("ppp\nppp\nKEY p = planks (frame)");
                layers.Enqueue("www\nw..\nKEY w = wool (mattress)");
                visit();
                string first = asked.Count > before ? asked[before] : "";
                if (first.IndexOf("Her notes from her tries so far", StringComparison.Ordinal) < 0 || first.IndexOf("refused, 8 x 2 x 3", StringComparison.Ordinal) < 0)
                    wrong.Add("her second try wasn't shown her notes from the first: " + first);
                if (asked.Count - before != 3 || asked[asked.Count - 1].IndexOf("Layer 1: ppp/ppp", StringComparison.Ordinal) < 0)
                    wrong.Add("her layers weren't asked one a call, each shown the ones below: " + (asked.Count - before) + " asks");
                if (times("\"call\":\"herPractice\",\"args\":[\"bed try 2\"]") != 1 || times("herPlace") != 10 || times("\"call\":\"herSave\",\"args\":[\"bed try 2\",\"Practice\"]") != 1 || times("\"call\":\"place\"") != 0)
                    wrong.Add("the bed wasn't placed in her own world (10 blocks) and saved: " + heard().Replace("\n", " / "));
                if (times("\"args\":[100,5,100,\"planks\"]") != 1 || times("\"args\":[100,6,100,\"wool\"]") != 1 || times("\"args\":[101,6,101,\"wool\"]") != 0)
                    wrong.Add("its blocks weren't placed from her world's corner, layer by layer");
                if (read("bed try 2.md").IndexOf("START 3 x 2 x 2 | frame, mattress", StringComparison.Ordinal) < 0 || read("bed try 2.md").IndexOf("- [x] (layer 2) www/w..", StringComparison.Ordinal) < 0 || read("bed try 2.md").IndexOf("END placed and saved as bed try 2", StringComparison.Ordinal) < 0)
                    wrong.Add("her plan wasn't kept in steps: " + tail(read("bed try 2.md")));
                if (read("bed.md").IndexOf("Best: try 2, 3 x 2 x 2, parts 2, 10 blocks", StringComparison.Ordinal) < 0) wrong.Add("her bed notes had no best try: " + tail(read("bed.md")));
                // The next piece, and a block not in the block placer's list: refused, nothing placed.
                sizes.Enqueue("SIZE 2 x 1 x 2\nPARTS top");
                layers.Enqueue("dd\ndd\nKEY d = diamond (top)");
                int placed = times("herPlace");
                visit();
                if (read("table try 1.md").IndexOf("END refused: layer 1 used diamond, not one of the block placer's blocks", StringComparison.Ordinal) < 0 || times("herPlace") != placed)
                    wrong.Add("a block not in its list wasn't refused before placing: " + tail(read("table try 1.md")));
                if (Application.OpenForms.Count != windows) wrong.Add((Application.OpenForms.Count - windows) + " windows came up");
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " Neoni's practice builds: on her visit a bed planned in steps, 8 wide refused at its size and noted, then 3 x 2 x 2 shown her notes, a layer a call, placed in her own blueprint world from its corner, saved as bed try 2 and noted best; her table with a block not in its list refused before placing; no window" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally
            {
                Keyless.On = onWas;
                Keyless.OwnBrain = ownWas;
                Keyless.Send = sendWas;
                mainframe.ModAsk = askWas;
                Mod left = mods.All.Find(one => one.File.Id == "block-placer" && one.File.Author == "Smoke");
                if (left != null) mods.Remove(left);
            }
        }
    }
}
#endif
