using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DesktopNeon
{
    // A worn model pack's personality.md stands in for hers, their changes kept under that pack; reset to stock gives the
    // pack's own back. With no pack it is hers; a pack without one gets a plain one of its own name, never hers.
    internal sealed partial class Companion
    {
        internal const string PackPersonalities = "model packs";
        // Her own personality.md, whichever side is on; the worn pack's copy, when it has one, sits under it.
        private string ownPersonality;

        private string KeptPersonality(string pack)
        {
            string id = Path.GetFileName(pack.TrimEnd('\\', '/'));
            if (id.EndsWith("-skin", StringComparison.Ordinal)) id = id.Substring(0, id.Length - "-skin".Length);
            return Path.Combine(Path.GetDirectoryName(ownPersonality), PackPersonalities, id, Brain.PersonalityName);
        }

        // Points her at the worn pack's personality, its stock copied in the first time with the reset line; hers otherwise.
        internal void WearPersonality()
        {
            if (string.IsNullOrEmpty(ownPersonality)) return;
            // Her own pack's kept personality is her personality.md, where it always was, edits and all.
            bool hers = ModList != null && ModList.HerPackWorn && (SkinFolder == null || SkinFolder == ModList.SkinHome(Mods.OwnModel));
            string pack = hers ? null : SkinFolder, stock = pack == null ? null : Path.Combine(pack, Brain.PersonalityName);
            // Set first, so a read that fails while a pack is worn falls back to the pack's plain persona, never hers.
            Brain.PackName = pack == null ? null : PackNamed(pack);
            // Her slang is her pack's: with no pack worn, or another, there is none.
            Brain.NeonWorn = hers;
            string use = pack == null ? ownPersonality : null;
            try
            {
                if (stock != null && File.Exists(stock))
                {
                    string kept = KeptPersonality(pack);
                    if (!File.Exists(kept))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(kept));
                        File.WriteAllText(kept, DesktopNeon.Notes.Marked(DesktopNeon.Notes.ReadAll(stock)), new UTF8Encoding(false));
                    }
                    else Renamed(pack, kept, stock);
                    use = kept;
                }
                else if (pack != null) use = PlainPersonality(pack);
            }
            catch (IOException error) { Brain.Log("files", -1, "The model pack's personality couldn't be kept, so its plain one is used: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("files", -1, "The model pack's personality couldn't be kept, so its plain one is used: " + error.Message); }
            // Whose lines grow and who the grow ask says they are: hers with no other pack worn.
            WornModel.Wear(pack ?? (ModList != null ? ModList.SkinHome(Mods.OwnModel) : null), use, pack == null);
            if (Brain.PersonalityPath != use)
            {
                Brain.PersonalityPath = use;
                Brain.Log("personality", -1, use == ownPersonality ? "Her own personality.md." : use == null ? "The model pack's plain personality." : "The model pack's personality.md: " + use);
            }
            WearLore();
        }

        // The worn model's stories: a pack's own lore.md kept under it as its personality is, its stock copied in the first
        // time; none for a pack without one; hers only with no pack.
        private void WearLore()
        {
            string pack = SkinFolder;
            string personality = pack == null ? null : Path.Combine(pack, Brain.PersonalityName), stock = pack == null ? null : Path.Combine(pack, Lore.FileName);
            try
            {
                if (pack == null) { Lore.Wear(null, false); return; }
                if (!File.Exists(stock)) { Lore.Wear(null, true); return; }
                string kept = KeptLore(pack);
                if (!File.Exists(kept))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(kept));
                    File.WriteAllText(kept, DesktopNeon.Notes.Marked(DesktopNeon.Notes.ReadAll(stock)), new UTF8Encoding(false));
                }
                else Renamed(pack, kept, stock);
                Lore.Wear(kept, false);
            }
            catch (IOException error) { Brain.Log("files", -1, "The model pack's stories couldn't be kept, so she tells none: " + error.Message); Lore.Wear(null, true); }
            catch (UnauthorizedAccessException error) { Brain.Log("files", -1, "The model pack's stories couldn't be kept, so she tells none: " + error.Message); Lore.Wear(null, true); }
        }

        // A pack without a personality.md: its name from skin.json (else its folder) and nothing of hers, written once and
        // kept apart from where the pack's own would go.
        private string PlainPersonality(string pack)
        {
            string plain = Path.Combine(Path.GetDirectoryName(KeptPersonality(pack)), "plain", Brain.PersonalityName);
            if (File.Exists(plain)) return plain;
            Directory.CreateDirectory(Path.GetDirectoryName(plain));
            File.WriteAllText(plain, Brain.PlainFor(PackNamed(pack)), new UTF8Encoding(false));
            return plain;
        }

        // A pack's name: skin.json's, else its folder's.
        private static string PackNamed(string pack)
        {
            string name = null, json = Path.Combine(pack, "skin.json");
            try
            {
                System.Text.RegularExpressions.Match named = File.Exists(json) ? System.Text.RegularExpressions.Regex.Match(File.ReadAllText(json), @"""name""\s*:\s*""([^""\\\r\n]{1,40})""") : null;
                if (named != null && named.Success) name = named.Groups[1].Value.Trim();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (string.IsNullOrEmpty(name))
            {
                name = Path.GetFileName(pack.TrimEnd('\\', '/'));
                if (name.EndsWith("-skin", StringComparison.Ordinal)) name = name.Substring(0, name.Length - "-skin".Length);
            }
            return name;
        }

        private string KeptLore(string pack) { return Path.Combine(Path.GetDirectoryName(KeptPersonality(pack)), Lore.FileName); }

        // Packs that shipped under another model's name: pack id, the old name, its own.
        private static readonly string[][] NamedBefore = { new[] { "yuno", "Seeker", "Yuno" } };

        // A kept copy of a renamed pack: each line still as the old stock had it becomes the stock's line, so their own stay.
        private static void Renamed(string pack, string kept, string stock)
        {
            string id = Path.GetFileName(pack.TrimEnd('\\', '/'));
            if (id.EndsWith("-skin", StringComparison.Ordinal)) id = id.Substring(0, id.Length - "-skin".Length);
            foreach (string[] one in NamedBefore)
                if (string.Equals(one[0], id, StringComparison.OrdinalIgnoreCase) && Renamed(kept, stock, one[1], one[2]))
                    Brain.Log("personality", -1, "The model pack's kept " + Path.GetFileName(kept) + " takes its own name: " + one[2] + ".");
        }

        // True when a line changed. A line they wrote or edited is never in the stock, so it is left as it is.
        internal static bool Renamed(string kept, string stock, string was, string now)
        {
            string copy = DesktopNeon.Notes.ReadAll(kept);
            System.Text.RegularExpressions.Regex old = new System.Text.RegularExpressions.Regex(@"\b" + System.Text.RegularExpressions.Regex.Escape(was) + @"\b");
            if (!old.IsMatch(copy)) return false;
            HashSet<string> shipped = new HashSet<string>(DesktopNeon.Notes.ReadAll(stock).Replace("\r", "").Split('\n'), StringComparer.Ordinal);
            string[] rows = copy.Split('\n');
            bool changed = false;
            for (int at = 0; at < rows.Length; at++)
            {
                string row = rows[at].TrimEnd('\r'), made = old.Replace(row, now);
                if (made == row || !shipped.Contains(made)) continue;
                rows[at] = made + rows[at].Substring(row.Length);
                changed = true;
            }
            if (changed) DesktopNeon.Notes.Put(kept, string.Join("\n", rows));
            return changed;
        }

        // Reset to stock on a pack's stories: the worn pack's own lore.md, with the reset line back at 0.
        private bool StockPackLore(string path)
        {
            string pack = SkinFolder;
            if (pack == null || string.IsNullOrEmpty(ownPersonality) || !Same(path, KeptLore(pack))) return false;
            string stock = Path.Combine(pack, Lore.FileName);
            if (File.Exists(stock)) DesktopNeon.Notes.Stock(path, delegate { return DesktopNeon.Notes.Marked(DesktopNeon.Notes.ReadAll(stock)); });
            return true;
        }

        // Her mods' model changes heard from here on, and the model they put on as they loaded worn now: its personality,
        // and with it her name, from her first word rather than only after a model is next picked.
        private void HearSkins()
        {
            ModList.SkinChanged = Reskinned;
            Brain.Unpicked = delegate { return FirstRunShowing && preferences != null && !preferences.FirstModelPicked; };
            WearPersonality();
        }

        // Reset to stock on a pack's copy: the worn pack's own file, with the reset line back at 0.
        private bool StockPackPersonality(string path)
        {
            string pack = SkinFolder;
            if (pack == null || string.IsNullOrEmpty(ownPersonality) || !Same(path, KeptPersonality(pack))) return false;
            string stock = Path.Combine(pack, Brain.PersonalityName);
            if (File.Exists(stock)) DesktopNeon.Notes.Stock(path, delegate { return DesktopNeon.Notes.Marked(DesktopNeon.Notes.ReadAll(stock)); });
            return true;
        }

#if CHECKS
        // A model pack's personality: worn, it is hers for now; a change to it stays with the pack through taking it off and
        // wearing it again; reset to stock gives the pack's own back; a pack without one gets a plain one of its name, never hers.
        private void SmokePackPersonality(List<string> checks, string output)
        {
            string skinWas = SkinFolder, pathWas = Brain.PersonalityPath;
            string pack = Path.Combine(output, "check-wolf-skin"), plain = Path.Combine(output, "check-plain-skin");
            string kept = null, renamed = Path.Combine(output, "check-renamed");
            try
            {
                // A pack that took its own name: kept lines still as shipped take it, CRLF and all; theirs and the reset line stay.
                Directory.CreateDirectory(renamed);
                string oldCopy = Path.Combine(renamed, Brain.PersonalityName), newStock = Path.Combine(renamed, "stock.md");
                Func<string, string> stockCopy = name => string.Join("\r\n", "<!--", "name=" + name, "heard as=" + name, "-->", "",
                    "## How " + name + " got here", "", "[proud] So now " + name + " follows. " + name + "'s hoard too.", "");
                File.WriteAllText(oldCopy, DesktopNeon.Notes.Marked(stockCopy("Seeker")) + "[softly] Seeker wrote this one herself.\r\n");
                File.WriteAllText(newStock, stockCopy("Yuno"));
                bool took = Renamed(oldCopy, newStock, "Seeker", "Yuno"), again = Renamed(oldCopy, newStock, "Seeker", "Yuno");
                string nowCopy = File.ReadAllText(oldCopy), newName;
                string[] newHeard;
                Brain.Named(nowCopy, out newName, out newHeard);
                Func<string, bool> keptLine = line => ("\r\n" + nowCopy).IndexOf("\r\n" + line + "\r\n", StringComparison.Ordinal) >= 0;
                if (!took || again || newName != "Yuno" || Array.IndexOf(newHeard, "Seeker") >= 0 || !keptLine("## How Yuno got here")
                    || !keptLine("[proud] So now Yuno follows. Yuno's hoard too.") || !keptLine("[softly] Seeker wrote this one herself.")
                    || !keptLine(DesktopNeon.Notes.ResetKey + ": 0") || nowCopy.Replace("\r\n", "").IndexOf('\n') >= 0)
                    throw new Exception("A renamed pack's kept copy: took " + took + ", again " + again + ", name " + newName + ", read \"" + nowCopy + "\"");
                checks.Add("PASS a model pack that took its own name: its kept copy's lines still as shipped take the new name and heard as, line ends kept; a line they wrote and the reset line stay; a second pass changes nothing");
                Directory.CreateDirectory(pack);
                Directory.CreateDirectory(plain);
                File.WriteAllText(Path.Combine(pack, Brain.PersonalityName), "# Wolf\r\n\r\nShe is a wolf from the north.\r\n");
                SkinFolder = pack;
                WearPersonality();
                kept = Brain.PersonalityPath;
                string worn = Brain.Personality;
                if (kept != KeptPersonality(pack) || worn.IndexOf("She is a wolf from the north.", StringComparison.Ordinal) < 0 || worn.IndexOf(DesktopNeon.Notes.ResetKey, StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new Exception("A model pack's personality wasn't hers while it was worn: " + kept + " read \"" + worn + "\"");
                // Their change stays with the pack.
                File.WriteAllText(kept, DesktopNeon.Notes.ReadAll(kept).Replace("a wolf from the north", "a grey wolf"));
                SkinFolder = plain;
                WearPersonality();
                bool hersAgain = Brain.PersonalityPath != ownPersonality && Brain.HerName == "check-plain" && Brain.Personality.IndexOf("wolf", StringComparison.Ordinal) < 0 && Brain.Personality.IndexOf("chaos gremlin", StringComparison.Ordinal) < 0 && !Brain.Slangy;
                SkinFolder = pack;
                WearPersonality();
                bool changeBack = Brain.Personality.IndexOf("She is a grey wolf.", StringComparison.Ordinal) >= 0;
                if (!hersAgain || !changeBack) throw new Exception("Taking the pack off and on: a plain one, not hers, with a pack that has none " + hersAgain + ", their change back with the pack " + changeBack);
                // Reset to stock.
                File.WriteAllText(kept, DesktopNeon.Notes.ReadAll(kept).Replace(DesktopNeon.Notes.ResetKey + ": 0", DesktopNeon.Notes.ResetKey + ": 1"));
                StockOne(kept);
                string after = DesktopNeon.Notes.ReadAll(kept);
                if (after.IndexOf("She is a wolf from the north.", StringComparison.Ordinal) < 0 || after.IndexOf(DesktopNeon.Notes.ResetKey + ": 0", StringComparison.Ordinal) < 0 || Brain.Personality.IndexOf("grey", StringComparison.Ordinal) >= 0)
                    throw new Exception("Reset to stock didn't put the pack's own personality back: " + after);
                checks.Add("PASS a model pack's personality.md is hers while it is worn, without its reset line reaching her brain; a change to it stays with that pack through wearing one without a personality (a plain one of its name, never hers) and wearing it again; reset to stock: 1 puts the pack's own file back at 0");
                // Through her mods: a pack file carrying personality.md is taken, worn, and taken off again.
                SkinFolder = skinWas;
                Brain.PersonalityPath = pathWas;
                // With no bundled model, the worn fox needs a real second pack to hand back to.
                bool needPlain = !ModList.All.Exists(one => one.Skin && !one.File.Accessory);
                Func<string, string> makePack = delegate(string id)
                {
                    string file = Path.Combine(output, id + Mods.SkinExtension);
                    using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
                    {
                        Action<string, byte[]> put = delegate(string name, byte[] bytes) { using (Stream into = zip.CreateEntry(name).Open()) into.Write(bytes, 0, bytes.Length); };
                        put("skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + id + "\"}"));
                        using (System.Drawing.Bitmap flat = new System.Drawing.Bitmap(idle.Strip.Width, idle.Strip.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        using (MemoryStream png = new MemoryStream())
                        {
                            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(flat)) g.Clear(System.Drawing.Color.Orange);
                            flat.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                            put("idle.png", png.ToArray());
                        }
                        if (id == "check-fox") put(Brain.PersonalityName, Encoding.UTF8.GetBytes("# Fox\r\n\r\nShe is a quick fox.\r\n"));
                    }
                    return file;
                };
                if (needPlain)
                {
                    Mod plainPack = ModList.Import(makePack("check-second"), null);
                    ModList.Wear(plainPack.File.Id);
                }
                string previousPersonality = Brain.PersonalityPath;
                Mod fox = null;
                try
                {
                    fox = ModList.Import(makePack("check-fox"), null);
                    if (fox != null) ModList.Wear(fox.File.Id);
                    bool foxWorn = fox != null && Brain.Personality.IndexOf("She is a quick fox.", StringComparison.Ordinal) >= 0;
                    if (fox != null) { ModList.Remove(fox); fox = null; }
                    bool hersBack = Brain.PersonalityPath == previousPersonality && !Brain.Personality.Contains("She is a quick fox.");
                    if (!foxWorn || !hersBack) throw new Exception("A model pack file with personality.md: worn with it " + foxWorn + ", hers back once it was removed " + hersBack + " (" + Brain.PersonalityPath + ")");
                }
                finally { if (fox != null) ModList.Remove(fox); }
                checks.Add("PASS a model pack file carrying personality.md is taken by her mods and worn with it, and removing it brings hers back");
            }
            finally
            {
                SkinFolder = skinWas;
                Brain.PersonalityPath = pathWas;
                try { if (kept != null && Directory.Exists(Path.GetDirectoryName(kept))) Directory.Delete(Path.GetDirectoryName(kept), true); } catch (IOException) { }
                try { Directory.Delete(pack, true); Directory.Delete(plain, true); } catch (IOException) { }
                try { if (Directory.Exists(renamed)) Directory.Delete(renamed, true); } catch (IOException) { }
            }
        }
#endif
    }
}
