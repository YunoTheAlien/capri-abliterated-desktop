#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A model worn when she starts is hers from her first word: put on as her mods load, before her start listens for a
        // change of model, its personality and name are still worn. Neoni's pages then name her as worn, never "by Capri".
        private void SmokeWornAtStart(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string skinWas = SkinFolder, pathWas = Brain.PersonalityPath;
            string pack = Path.Combine(output, "check-delta-skin"), kept = null;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            try
            {
                Directory.CreateDirectory(pack);
                File.WriteAllText(Path.Combine(pack, Brain.PersonalityName), "<!--\r\nname=Delta\r\n-->\r\n\r\n# Delta\r\n\r\nShe is Delta, from the north.\r\n");
                // Neoni, as her pages and their bylines have her.
                string fresh = Path.Combine(output, "laid-worn-name");
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                Directory.CreateDirectory(fresh);
                Mods.LayAsShipped = true;
                try { Mods.Stock(fresh); }
                finally { Mods.LayAsShipped = false; }
                string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
                string byline = null;
                if (!File.Exists(town)) checks.Add("LIMIT worn name: this build doesn't carry Neoni");
                else
                {
                    Mods mods = ModList;
                    mainframe.ModAsk = delegate { return true; };
                    foreach (Mod old in mods.All.ToArray()) if (old.File.Id == "neoni") mods.Remove(old);
                    if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                    for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    object pet = mods.Pet;
                    if (pet == null) throw new Exception("Neoni didn't start");
                }
                // Taking Neoni in put on the model her mods want, so the start is set up after it.
                // As her start finds it: the model put on with nothing listening, her own personality file still the one read.
                SkinFolder = pack;
                Brain.PersonalityPath = ownPersonality;
                if (Brain.HerName == "Delta") wrong.Add("the start was not as it is: her name was already Delta");
                HearSkins();
                kept = Brain.PersonalityPath;
                if (Brain.HerName != "Delta") wrong.Add("with Delta worn at her start, her name is " + Brain.HerName);
                if (kept != KeptPersonality(pack)) wrong.Add("with Delta worn at her start, her personality is read from " + kept);
                if (File.Exists(town))
                {
                    object pet = ModList.Pet;
                    byline = "by " + (string)pet.GetType().GetProperty("Me", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(pet, null);
                    if (byline != "by Delta") wrong.Add("with Delta worn, Neoni's bylines read \"" + byline + "\"");
                }
                checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " a model worn when she starts is hers from her first word: Delta's personality read and her name Delta before any model is picked, and Neoni's pages say \"" + (byline ?? "by Delta") + "\", not \"by Capri\"" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
            }
            finally
            {
                mainframe.ModAsk = askWas;
                SkinFolder = skinWas;
                Brain.PersonalityPath = pathWas;
                try { if (kept != null && kept != ownPersonality && Directory.Exists(Path.GetDirectoryName(kept))) Directory.Delete(Path.GetDirectoryName(kept), true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
#endif
