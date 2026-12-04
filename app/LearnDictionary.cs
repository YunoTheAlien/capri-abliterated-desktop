using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // JMdict (EDRDG, CC BY-SA 4.0) for the learner's check: fetched once when turned on, from our release's pinned copy,
    // kept as a short index; a new card stays only when its word is there with a meaning that fits.
    internal static class LearnDictionary
    {
        internal const string Url = "https://github.com/YunoTheAlien/capri-abliterated-desktop/releases/latest/download/JMdict_e.gz";
        internal const long Size = 10632218;
        internal const string Sha256 = "9a0fbebe91ca64bb8bc8ddc20be059de62c4cc30df5964b41318f9cbd14d2ec5";
        internal const string Credit = "JMdict (c) the Electronic Dictionary Research and Development Group, CC BY-SA 4.0.";

        // Her folder for it, beside learn.json.
        internal static string Folder { get { return Learn.Kept == null ? null : Path.Combine(Path.GetDirectoryName(Learn.Kept), "jmdict"); } }
        private static string Index { get { return Folder == null ? null : Path.Combine(Folder, "jmdict-index.tsv"); } }
        internal static bool Ready { get { return Index != null && File.Exists(Index); } }

        private static readonly object gate = new object();
        private static bool getting;
        internal static bool Getting { get { lock (gate) return getting; } }

        // Fetched, checked and made into the index; null when ready, else why not. Stood in by the checks.
        internal static Func<string, string> Fetch = delegate(string target) { Engine.Fetch(Url, target, Size, Sha256, "JMdict", delegate { }, delegate { return false; }); return target; };

        internal static string Get()
        {
            lock (gate)
            {
                if (Ready) return null;
                if (getting) return "JMdict is already on its way.";
                getting = true;
            }
            string gz = null;
            try
            {
                if (Folder == null) return "Her language files aren't set up yet.";
                gz = Path.Combine(Folder, "JMdict_e.gz");
                Directory.CreateDirectory(Folder);
                Fetch(gz);
                if (!string.Equals(Engine.Hash(gz), Sha256, StringComparison.OrdinalIgnoreCase)) return "JMdict's download didn't match its checksum.";
                int words = Make(gz, Index);
                Brain.Log("learn", -1, "JMdict laid: " + words + " words");
                return words > 0 ? null : "JMdict read as empty.";
            }
            catch (Exception error) { Brain.Log("learn", -1, "JMdict couldn't be fetched: " + error.Message); return "JMdict couldn't be fetched: " + error.Message; }
            finally
            {
                lock (gate) getting = false;
                try { if (gz != null && File.Exists(gz)) File.Delete(gz); } catch (IOException) { }
            }
        }

        private static readonly Regex Field = new Regex("<(keb|reb|gloss)(?: [^>]*)?>([^<]*)</\\1>", RegexOptions.Compiled);

        // The index: a line a word (each spelling and reading of an entry), then its meanings, read line by line from the
        // dictionary's own tags; its entities are never expanded.
        internal static int Make(string gz, string index)
        {
            int words = 0;
            string temporary = index + ".new";
            using (Stream file = File.OpenRead(gz))
            using (GZipStream unzip = new GZipStream(file, CompressionMode.Decompress))
            using (StreamReader read = new StreamReader(unzip, Encoding.UTF8))
            using (StreamWriter write = new StreamWriter(temporary, false, new UTF8Encoding(false)))
            {
                List<string> spelled = new List<string>(), meant = new List<string>();
                string line;
                while ((line = read.ReadLine()) != null)
                {
                    if (line.StartsWith("</entry>", StringComparison.Ordinal))
                    {
                        string means = string.Join("|", meant.ToArray());
                        foreach (string one in spelled) { write.Write(one); write.Write('\t'); write.WriteLine(means); words++; }
                        spelled.Clear();
                        meant.Clear();
                        continue;
                    }
                    Match tag = Field.Match(line);
                    if (!tag.Success) continue;
                    string text = System.Net.WebUtility.HtmlDecode(tag.Groups[2].Value).Replace("|", "/").Replace("\t", " ").Trim();
                    if (text.Length == 0) continue;
                    if (tag.Groups[1].Value == "gloss") meant.Add(text.ToLowerInvariant()); else spelled.Add(text);
                }
            }
            if (File.Exists(index)) File.Delete(index);
            File.Move(temporary, index);
            return words;
        }

        // The cards whose word JMdict has with a meaning that fits; the index read through once for the batch.
        internal static List<LearnCard> Known(List<LearnCard> cards)
        {
            List<LearnCard> kept = new List<LearnCard>();
            if (!Ready || cards.Count == 0) return kept;
            Dictionary<string, List<LearnCard>> wanted = new Dictionary<string, List<LearnCard>>(StringComparer.Ordinal);
            foreach (LearnCard card in cards) { List<LearnCard> same; if (card == null || card.Word == null) continue; if (!wanted.TryGetValue(card.Word, out same)) wanted[card.Word] = same = new List<LearnCard>(); same.Add(card); }
            // Read while it is laid again, the index can be gone for a moment: none kept this time, the cards asked again later.
            try
            {
                foreach (string line in File.ReadLines(Index, Encoding.UTF8))
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    List<LearnCard> those;
                    if (!wanted.TryGetValue(line.Substring(0, tab), out those)) continue;
                    string[] means = line.Substring(tab + 1).Split('|');
                    foreach (LearnCard card in those) if (!kept.Contains(card) && Fits(card.Meaning, means)) kept.Add(card);
                }
            }
            catch (IOException) { kept.Clear(); }
            return kept;
        }

        // A meaning fits when it is one of the dictionary's, or one holds the other as whole words ("cat" in "cat (animal)").
        internal static bool Fits(string meaning, string[] means)
        {
            string ours = Plain(meaning);
            if (ours.Length == 0) return false;
            foreach (string one in means)
            {
                string theirs = Plain(one);
                if (theirs.Length == 0) continue;
                if (theirs == ours || Regex.IsMatch(theirs, "\\b" + Regex.Escape(ours) + "\\b") || Regex.IsMatch(ours, "\\b" + Regex.Escape(theirs) + "\\b")) return true;
            }
            return false;
        }

        private static string Plain(string text)
        {
            string plain = Regex.Replace((text ?? "").ToLowerInvariant(), "\\([^)]*\\)", " ");
            plain = Regex.Replace(plain, "[^a-z0-9' ]+", " ");
            plain = Regex.Replace(plain, "^\\s*(to|a|an|the)\\s+", "");
            return Regex.Replace(plain, "\\s+", " ").Trim();
        }

#if CHECKS
        // A stand-in JMdict, fetched and checked as the real one would be: the index made from its tags, a card whose word
        // is there with a fitting meaning kept, a wrong meaning or an unknown word dropped, a wrong checksum refused.
        internal static void Check(List<string> checks, string output)
        {
            string keptWas = Learn.Kept;
            Func<string, string> fetchWas = Fetch;
            List<string> wrong = new List<string>();
            try
            {
                Learn.Kept = Path.Combine(output, "learn-dictionary", "learn.json");
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
                string xml = "<JMdict>\n<entry>\n<k_ele>\n<keb>猫</keb>\n</k_ele>\n<r_ele>\n<reb>ねこ</reb>\n</r_ele>\n<sense>\n<pos>&n;</pos>\n<gloss>cat (esp. the domestic cat)</gloss>\n</sense>\n</entry>\n"
                    + "<entry>\n<r_ele>\n<reb>みず</reb>\n</r_ele>\n<sense>\n<gloss>water</gloss>\n<gloss>fluid</gloss>\n</sense>\n</entry>\n</JMdict>\n";
                Fetch = delegate(string target)
                {
                    using (FileStream file = File.Create(target))
                    using (GZipStream zip = new GZipStream(file, CompressionLevel.Optimal))
                    { byte[] bytes = Encoding.UTF8.GetBytes(xml); zip.Write(bytes, 0, bytes.Length); }
                    return target;
                };
                string refused = Get();
                if (refused == null || refused.IndexOf("checksum", StringComparison.Ordinal) < 0 || Ready) wrong.Add("a download that didn't match its checksum was taken: " + refused);
                Directory.CreateDirectory(Folder);
                string gz = Path.Combine(Folder, "stand-in.gz");
                Fetch(gz);
                int words = Make(gz, Index);
                List<LearnCard> cards = new List<LearnCard>
                {
                    new LearnCard { Word = "ねこ", Meaning = "cat" }, new LearnCard { Word = "猫", Meaning = "Cat" }, new LearnCard { Word = "みず", Meaning = "fire" },
                    new LearnCard { Word = "みず", Meaning = "to water" }, new LearnCard { Word = "いぬ", Meaning = "dog" }
                };
                List<LearnCard> known = Known(cards);
                if (words != 3 || known.Count != 3 || !known.Contains(cards[0]) || !known.Contains(cards[1]) || !known.Contains(cards[3]))
                    wrong.Add("the stand-in dictionary: " + words + " words, kept " + string.Join(", ", known.ConvertAll(card => card.Word + " " + card.Meaning).ToArray()));
            }
            finally { Fetch = fetchWas; Learn.Kept = keptWas; }
            if (wrong.Count > 0) throw new Exception("JMdict: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS JMdict for the learner (546 B, 554): a download whose checksum doesn't match refused, the index made from the dictionary's own tags (its entities never expanded), a card kept when its word is there with a fitting meaning and dropped for a wrong meaning or an unknown word");
        }
#endif
    }
}
