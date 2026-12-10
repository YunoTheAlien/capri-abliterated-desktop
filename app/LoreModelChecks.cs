#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her stories are the worn model's: a pack's own lore.md, kept under it with its own place, a reset bringing it
        // back; one naming another model or a pack without one tells none. With Delta worn, no ask carries Capri's life.
        private void SmokeLoreModel(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string skinWas = SkinFolder, pathWas = Brain.PersonalityPath;
            string pack = Path.Combine(output, "check-delta-lore-skin"), bare = Path.Combine(output, "check-bare-skin");
            List<string> keptFolders = new List<string>();
            Func<bool> onWas = Keyless.On;
            Func<string, string, string> ownWas = Keyless.OwnBrain;
            Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            List<string> asks = new List<string>();
            int told = 0;
            try
            {
                foreach (string folder in new[] { pack, bare })
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, Brain.PersonalityName), "<!--\r\nname=Delta\r\n-->\r\n\r\n# Delta\r\n\r\nYou are Delta, a wolf from the north.\r\n");
                }
                File.WriteAllText(Path.Combine(pack, Lore.FileName), "<!--\r\n# What she tells you about herself\r\nreset to stock: 0\r\nname=Delta\r\nheard as=Delta\r\n>! Set that to 1 and this file goes back to the one she ships with.\r\n-->\r\n\r\n## The long winter\r\n\r\n[calm] The snow came early that year.\r\n[softly] I followed the river south.\r\n");
                // Worn: the pack's own stories, told from its kept copy.
                SkinFolder = pack;
                WearPersonality();
                string kept = KeptLore(pack);
                keptFolders.Add(Path.GetDirectoryName(kept));
                if (Lore.Worn != kept || !File.Exists(kept)) wrong.Add("the pack's stories weren't kept and worn: " + Lore.Worn);
                List<string> said = new List<string>();
                for (int i = 0; i < 4; i++) { string one = Lore.Next(); if (one != null) said.Add(one); }
                told = said.Count;
                string all = string.Join(" / ", said.ToArray());
                if (all.IndexOf("The snow came early that year.", StringComparison.Ordinal) < 0 || all.IndexOf("I followed the river south.", StringComparison.Ordinal) < 0) wrong.Add("Delta's stories weren't told: " + all);
                if (Regex.IsMatch(all, @"(?i)arasaka|kyoko|king's crew|night city|name=|reset to stock")) wrong.Add("her notes or Capri's life were told: " + all);
                Lore.Settle();
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(kept), Lore.MarkName))) wrong.Add("her place in Delta's stories wasn't kept beside them");
                // Named for another model: not told.
                string had = CapriDesktop.Notes.ReadAll(kept);
                File.WriteAllText(kept, had.Replace("name=Delta", "name=Megi"));
                Lore.Wear(null, false);
                WearPersonality();
                if (Lore.Next() != null) wrong.Add("a lore.md naming Megi was told with Delta worn");
                // Reset to stock: the pack's own back, not Capri's.
                File.WriteAllText(kept, had.Replace("The snow came early that year.", "Their own line.").Replace("reset to stock: 0", "reset to stock: 1"));
                StockOne(kept);
                string after = CapriDesktop.Notes.ReadAll(kept);
                if (after.IndexOf("The snow came early that year.", StringComparison.Ordinal) < 0 || Regex.IsMatch(after, @"(?i)night city|arasaka|How she got here")) wrong.Add("reset to stock didn't bring back the pack's own stories: " + after);
                // A pack with a personality and no stories: none told.
                SkinFolder = bare;
                WearPersonality();
                keptFolders.Add(Path.GetDirectoryName(KeptPersonality(bare)));
                if (!Lore.Untold || Lore.Next() != null) wrong.Add("a pack with no stories still told some");
                // Taken off: hers again.
                SkinFolder = null;
                WearPersonality();
                if (Lore.Untold || Lore.Worn != null) wrong.Add("with no pack, her own stories weren't hers again");
                // Her chess lines once shipped with Capri's city in them: put generic where they stand word for word, theirs left.
                string chessWas = ChessTalk.Kept, chess = Path.Combine(output, "check-chess.md");
                File.WriteAllText(chess, "## When she takes your queen\r\n\r\n[teasing] Night City takes its cut. So do I.\r\n[teasing] Night City takes its cut. So do I, choom.\r\n[playful] Straight to the chrome shop with her.\r\n");
                try { ChessTalk.Kept = chess; ChessTalk.Reword(); }
                finally { ChessTalk.Kept = chessWas; }
                string reworded = File.ReadAllText(chess);
                if (reworded.IndexOf("[teasing] The house always takes its cut. So do I.\r\n", StringComparison.Ordinal) < 0 || reworded.IndexOf("[playful] Straight into my collection with her.", StringComparison.Ordinal) < 0 || reworded.IndexOf("Night City takes its cut. So do I, choom.", StringComparison.Ordinal) < 0)
                    wrong.Add("her chess lines weren't reworded as shipped, or one of theirs was: " + reworded);
                // With Delta worn, every ask: her reply's instructions, her voice, who she is, the free brains and Neoni's.
                SkinFolder = pack;
                WearPersonality();
                asks.Add(Brain.Persona);
                asks.Add(Agent.Prompt);
                asks.Add(Brain.WhoSheIs);
                Keyless.On = delegate { return true; };
                Keyless.OwnBrain = null;
                Keyless.Send = delegate(Keyless.Engine one, string system, string words) { lock (asks) asks.Add(system + "\n" + words); return "Fine."; };
                string fresh = Path.Combine(output, "laid-lore-model");
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                Directory.CreateDirectory(fresh);
                Mods.LayAsShipped = true;
                try { Mods.Stock(fresh); }
                finally { Mods.LayAsShipped = false; }
                string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
                int before = asks.Count;
                List<string> stepsSkipped = new List<string>();
                if (File.Exists(town))
                {
                    Mods mods = ModList;
                    mainframe.ModAsk = delegate { return true; };
                    foreach (Mod old in mods.All.ToArray()) if (old.File.Id == "neoni") mods.Remove(old);
                    if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                    for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    object pet = mods.Pet;
                    if (pet == null) throw new Exception("Neoni didn't start");
                    // Taking a mod in puts on the model her mods want: Delta again, as she would be.
                    SkinFolder = pack;
                    WearPersonality();
                    System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    foreach (string step in new[] { "WriteJournal", "WriteDesire", "StartSession", "Write", "Article", "Adoptables", "UpgradeIdeas", "LookForWork" })
                    {
                        System.Reflection.MethodInfo method = pet.GetType().GetMethod(step, hidden, null, Type.EmptyTypes, null);
                        if (method == null) { stepsSkipped.Add(step + " not found"); continue; }
                        try { method.Invoke(pet, null); }
                        catch (System.Reflection.TargetInvocationException error) { stepsSkipped.Add(step + ": " + error.InnerException.Message); }
                        int asked = asks.Count;
                        for (int i = 0; i < 160 && asks.Count == asked; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    }
                    for (int i = 0; i < 80; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (asks.Count == before) wrong.Add("no ask of Neoni's was seen, so hers went unchecked (" + string.Join(", ", stepsSkipped.ToArray()) + ")");
                }
                // The free brains growing her lines, last: an answer they can't use rests them.
                string who;
                Keyless.Ask("Write one line she says when they come back.", out who);
                List<string> carried = new List<string>();
                lock (asks)
                    foreach (string one in asks)
                    {
                        Match found = Regex.Match(one ?? "", @"(?i)arasaka|kyoko|king's crew|(?<![-/.\w])capri(?![-_/.\w])");
                        if (found.Success) carried.Add("\"" + found.Value + "\" in: " + Excerpt(one, found.Index));
                    }
                if (carried.Count > 0) wrong.Add(carried.Count + " of " + asks.Count + " asks carry Capri: " + string.Join(" | ", carried.GetRange(0, Math.Min(4, carried.Count)).ToArray()));
            }
            finally
            {
                Keyless.On = onWas;
                Keyless.OwnBrain = ownWas;
                Keyless.Send = sendWas;
                mainframe.ModAsk = askWas;
                SkinFolder = skinWas;
                WearPersonality();
                Brain.PersonalityPath = pathWas;
                foreach (string folder in keptFolders)
                    try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
            }
            checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " her stories are the worn model's: Delta's pack told its own (" + told + " lines) from a copy kept under it with its own place, one naming Megi went untold, a reset brought the pack's back, a pack with no stories told none, her chess lines generic, and none of " + asks.Count + " asks with Delta worn carried Arasaka, Kyoko, King's Crew or Capri" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
        }

        private static string Excerpt(string text, int at)
        {
            int from = Math.Max(0, at - 60), to = Math.Min(text.Length, at + 60);
            return text.Substring(from, to - from).Replace("\r", " ").Replace("\n", " ");
        }
    }
}
#endif
