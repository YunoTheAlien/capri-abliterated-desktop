#if CHECKS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Neoni's helpers grow: things for uncovered jobs, then better ones, up to 3 a week, kept only when a second brain
        // agrees; kept ones join her catalogue, and a want can still win her saving. No window; scripted stand-in brains.
        private void SmokeNeoniHelpers(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-helpers");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            if (!File.Exists(town)) { checks.Add("LIMIT neoni helpers: this build doesn't carry Neoni"); return; }
            Func<bool> onWas = Keyless.On;
            Func<string, string, string> ownWas = Keyless.OwnBrain;
            Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            bool checkingWas = Keyless.CheckingModReplies;
            List<Action> restore = new List<Action>();
            Queue<string> named = new Queue<string>(), figures = new Queue<string>();
            List<string> asked = new List<string>();
            Action<Func<bool>, string> settle = delegate(Func<bool> done, string step)
            {
                for (int i = 0; i < 240 && !done(); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                if (!done()) throw new Exception("Neoni's helpers timed out waiting for " + step);
            };
            int windows = Application.OpenForms.Count;
            try
            {
                // Dialogue growth must not spend the reviewers' turns on the mod's scripted answers.
                Keyless.CheckingModReplies = true;
                foreach (Keyless.Engine one in Keyless.Engines)
                {
                    DateTime[] sent;
                    lock (one.Sent) sent = one.Sent.ToArray();
                    int fails = one.Fails;
                    DateTime until = one.WaitUntil;
                    bool held = one.Held, limit = one.LimitSaid;
                    restore.Add(delegate
                    {
                        lock (one.Sent) { one.Sent.Clear(); one.Sent.AddRange(sent); }
                        one.Fails = fails; one.WaitUntil = until; one.Held = held; one.LimitSaid = limit;
                    });
                }
                Keyless.OwnBrain = null;
                string proposedBy = null;
                bool growing = false, sameBrain = false;
                Keyless.Send = delegate(Keyless.Engine one, string system, string words)
                {
                    lock (named)
                    {
                        if (!growing) return "Fine.";
                        if (words.IndexOf("Name one ordinary product", StringComparison.Ordinal) >= 0)
                        {
                            lock (asked) asked.Add(words);
                            if (named.Count == 0) return null;
                            proposedBy = one.Name;
                            return named.Dequeue();
                        }
                        if (words.IndexOf("take off", StringComparison.Ordinal) >= 0)
                        {
                            lock (asked) asked.Add(words);
                            if (one.Name == proposedBy) sameBrain = true;
                            return figures.Count > 0 ? figures.Dequeue() : null;
                        }
                    }
                    return "Fine.";
                };
                Keyless.On = delegate { return true; };
                Mods mods = ModList;
                mainframe.ModAsk = delegate { return true; };
                foreach (Mod old in mods.All.ToArray()) if (old.File.Id == "neoni") mods.Remove(old);
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                settle(() => mods.PetId == "neoni", "the House to start");
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Type kind = pet.GetType();
                INeonHost host = (INeonHost)kind.GetField("neonApp", hidden).GetValue(pet);
                string file = Path.Combine(host.Folder, "helpers.md");
                Func<string> list = delegate { return File.Exists(file) ? File.ReadAllText(file) : ""; };
                Func<bool> houseIdle = delegate
                {
                    return !(bool)kind.GetField("asking", hidden).GetValue(pet) && !(bool)kind.GetField("helperAsking", hidden).GetValue(pet)
                        && (int)kind.GetField("asksOut", hidden).GetValue(pet) == 0;
                };
                Func<string, object> helperFor = delegate(string job) { return kind.GetMethod("HelperFor", hidden).Invoke(pet, new object[] { job }); };
                Func<object, string, object> field = delegate(object one, string name) { return one.GetType().GetField(name).GetValue(one); };
                // One round of hers: the gates opened, her grow step, and its answers waited for.
                Action<string> grow = delegate(string gate)
                {
                    settle(houseIdle, "earlier House answers");
                    foreach (Keyless.Engine one in Keyless.Engines)
                    {
                        lock (one.Sent) one.Sent.Clear();
                        one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Held = false; one.LimitSaid = false;
                    }
                    host.Store.Set(gate, "");
                    lock (named) { proposedBy = null; growing = true; }
                    try
                    {
                        kind.GetMethod("GrowHelpers", hidden).Invoke(pet, null);
                        settle(houseIdle, "the helper answers");
                    }
                    finally { lock (named) growing = false; }
                    if (sameBrain) throw new Exception("A brain reviewed its own helper.");
                    if (figures.Count != 0) throw new Exception("A helper missed its second opinion during " + gate + ".");
                };
                string laid = list();
                if (laid.IndexOf("Dishwasher | Kitchen | dishes | 85% | 9 |", StringComparison.Ordinal) < 0 || laid.IndexOf("| shipped", StringComparison.Ordinal) < 0 || laid.IndexOf("Her jobs: ", StringComparison.Ordinal) < 0)
                    wrong.Add("her helpers list wasn't laid with her shipped rows as the pattern: " + laid);
                // Close: kept with the lower share and the shorter life, among her options, easing her cooking once owned.
                named.Enqueue("Bread maker | Kitchen | cook | 40% | 6");
                figures.Enqueue("35 | 8");
                int before = asked.Count;
                grow("helpers grown");
                string pattern = asked.Count > before ? asked[before] : "";
                if (pattern.IndexOf("Dishwasher | Kitchen | dishes | 85% | 9", StringComparison.Ordinal) < 0 || pattern.IndexOf("helps with yet: ", StringComparison.Ordinal) < 0 || pattern.Substring(pattern.IndexOf("helps with yet: ", StringComparison.Ordinal)).IndexOf("dishes", StringComparison.Ordinal) >= 0)
                    wrong.Add("the ask didn't carry her list as the pattern and only the jobs nothing covers: " + pattern);
                if (list().IndexOf("Bread maker | Kitchen | cook | 35% | 6 | her free brains, the pattern grown: ", StringComparison.Ordinal) < 0 || !list().TrimEnd().EndsWith("| kept", StringComparison.Ordinal))
                    wrong.Add("two brains close (40% and 35%), the bread maker wasn't kept at 35% and 6 years: " + Tail(list()));
                object bread = helperFor("cook");
                if (bread == null || (double)field(bread, "Eases") != 0.35 || (int)field(bread, "LifeWeeks") != 6 * 52) wrong.Add("her cooking had no helper of 35% and 6 years");
                kind.GetMethod("ReadUpgrades", hidden).Invoke(pet, null);
                bool offered = false;
                foreach (object one in (IList)kind.GetField("upgrades", hidden).GetValue(pet)) if ((string)field(one, "Name") == "Bread maker" && (string)field(one, "Spot") == "catalogue") offered = true;
                if (!offered) wrong.Add("the bread maker wasn't among her upgrade options");
                host.Store.Set("helper Bread maker", "owned");
                double eased = (double)kind.GetMethod("EaseOf", hidden).Invoke(pet, new object[] { "cook" });
                if (eased != 0.35) wrong.Add("owned, the bread maker eased her cooking by " + eased);
                // Apart: written as not close, never used.
                named.Enqueue("Shower timer | Bathroom | shower | 50% | 5");
                figures.Enqueue("10 | 5");
                grow("helpers grown");
                if (!list().TrimEnd().EndsWith("| not close", StringComparison.Ordinal) || helperFor("shower") != null) wrong.Add("two brains apart (50% and 10%), the shower timer wasn't left out: " + Tail(list()));
                // A covered job while others have none, and an answer not in the pattern: refused, no second brain asked.
                Func<int> seconds = delegate { lock (asked) return asked.FindAll(one => one.IndexOf("take off", StringComparison.Ordinal) >= 0).Count; };
                named.Enqueue("Better dishwasher | Kitchen | dishes | 90% | 10");
                named.Enqueue("A robot that does it all.");
                int secondsWere = seconds();
                grow("helpers grown");
                if (seconds() != secondsWere || list().IndexOf("Better dishwasher", StringComparison.Ordinal) >= 0) wrong.Add("a covered job or an answer out of pattern went further: " + (seconds() - secondsWere) + " second asks");
                // A row added from outside waits, unused, until her second brain's word.
                File.AppendAllText(file, "Fitted sheet set | Bedroom | make bed | 30 | 4 | a shop's page\n");
                if (helperFor("make bed") != null) wrong.Add("a row added from outside was used before it was checked");
                figures.Enqueue("25 | 5");
                grow("helpers checked");
                object sheets = helperFor("make bed");
                if (sheets == null || (double)field(sheets, "Eases") != 0.25 || (int)field(sheets, "LifeWeeks") != 4 * 52 || list().IndexOf("a shop's page; added 30% and 4 years", StringComparison.Ordinal) < 0)
                    wrong.Add("a row added from outside wasn't checked and kept at 25% and 4 years: " + Tail(list()));
                // Several in one week, at most three, each checked: kept into her catalogue only, what she saves for unchanged.
                kind.GetMethod("ReadUpgrades", hidden).Invoke(pet, null);
                Func<string, object> option = delegate(string name) { foreach (object one in (IList)kind.GetField("upgrades", hidden).GetValue(pet)) if ((string)field(one, "Name") == name) return one; return null; };
                Func<object, bool> open = delegate(object one) { return one != null && (bool)kind.GetMethod("UpgradeOpen", hidden).Invoke(pet, new object[] { one }); };
                string saving = null;
                foreach (object one in (IList)kind.GetField("upgrades", hidden).GetValue(pet)) if (saving == null && (string)field(one, "Spot") != "catalogue" && open(one)) saving = (string)field(one, "Name");
                host.Store.Set("upgrade saving", saving ?? "");
                named.Enqueue("Bin compactor | Kitchen | rubbish | 30% | 8");
                named.Enqueue("Fruit picker pole | Garden | pick | 25% | 6");
                named.Enqueue("Hand tiller | Garden | garden | 20% | 10");
                named.Enqueue("Grocery cart | Shopping | groceries | 15% | 5");
                figures.Enqueue("28 | 8"); figures.Enqueue("20 | 5"); figures.Enqueue("15 | 8");
                grow("helpers grown");
                if (helperFor("rubbish") == null || helperFor("pick") == null || helperFor("garden") == null || helperFor("groceries") != null || named.Count != 1)
                    wrong.Add("three found in one week weren't each kept, the fourth left for another week: " + Tail(list()));
                named.Clear(); figures.Clear();
                kind.GetMethod("ReadUpgrades", hidden).Invoke(pet, null);
                if (!open(option("Bin compactor")) || host.Store.Get("upgrade saving", "") != (saving ?? "")) wrong.Add("the ones found weren't only added to her catalogue: saving for " + host.Store.Get("upgrade saving", ""));
                // Weighed against a want she saves for: either can win.
                kind.GetMethod("ReadWants", hidden).Invoke(pet, new object[] { "Sketchbook | Art | 40 | Craft room\n" });
                host.Store.Set("saving for", "");
                int wantWins = 0, helperWins = 0;
                for (int i = 0; i < 80; i++)
                {
                    host.Store.Set("helper or want", "");
                    if ((bool)kind.GetMethod("WantFirst", hidden).Invoke(pet, new object[] { option("Bin compactor") })) wantWins++; else helperWins++;
                }
                if (wantWins == 0 || helperWins == 0) wrong.Add("a helper and a want weren't weighed as either may win: the want " + wantWins + ", the helper " + helperWins + " of 80");
                // Every job covered: the weekly ask turns to a better one; kept only if both brains put it above, offered, not swapped in.
                foreach (string job in (string[])kind.GetField("HelperJobs", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null))
                    if (helperFor(job) == null) File.AppendAllText(file, char.ToUpperInvariant(job[0]) + job.Substring(1) + " aid | Home | " + job + " | 30% | 5 | a test | kept\n");
                named.Enqueue("Dishwasher Pro | Kitchen | dishes | 95% | 10");
                figures.Enqueue("90 | 10");
                named.Enqueue("Steam mop | Cleaning | tidy | 25% | 3");
                figures.Enqueue("18 | 3");
                before = asked.Count;
                grow("helpers grown");
                string turned = asked.Count > before ? asked[before] : "";
                if (turned.IndexOf("Every job of hers has something now", StringComparison.Ordinal) < 0 || turned.IndexOf("dishes (Dishwasher, 85%)", StringComparison.Ordinal) < 0)
                    wrong.Add("with every job covered, the ask didn't turn to a better one: " + turned);
                kind.GetMethod("ReadUpgrades", hidden).Invoke(pet, null);
                object dishes = helperFor("dishes");
                if (list().IndexOf("Dishwasher Pro | Kitchen | dishes | 90% | 10 |", StringComparison.Ordinal) < 0 || dishes == null || (string)field(dishes, "Name") != "Dishwasher" || !open(option("Dishwasher Pro")))
                    wrong.Add("a better dishwasher both brains backed wasn't kept at 90% and offered beside hers: " + Tail(list()));
                if (!list().TrimEnd().EndsWith("| not better", StringComparison.Ordinal) || option("Steam mop") != null) wrong.Add("a steam mop only one brain put above her mop's 20% wasn't refused: " + Tail(list()));
                if (Application.OpenForms.Count != windows) wrong.Add((Application.OpenForms.Count - windows) + " windows came up");
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " Neoni's helpers grow: her list laid as a file with her shipped rows as its pattern; a brain shown it named a bread maker for her cooking, kept at the lower 35% and shorter 6 years when a second brain came close, among her options and easing her cooking once owned; a shower timer with brains apart left out; a covered job and an answer out of pattern refused; a row added from outside unused until checked, then kept; three found in one week kept into her catalogue only, a fourth left, a want and a helper each winning her weighing; with every job covered a better dishwasher both brains backed kept and offered, not swapped in, a steam mop one brain backed refused; no window" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally
            {
                Keyless.On = onWas;
                Keyless.OwnBrain = ownWas;
                Keyless.Send = sendWas;
                foreach (Action putBack in restore) putBack();
                Keyless.CheckingModReplies = checkingWas;
                mainframe.ModAsk = askWas;
            }
        }

        private static string Tail(string text)
        {
            text = (text ?? "").Replace("\r", "");
            return text.Length <= 400 ? text : "..." + text.Substring(text.Length - 400);
        }
    }
}
#endif
