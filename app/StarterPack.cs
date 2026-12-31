#if !CROSS
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mods
    {
        // The starter pack: House travels with the app. The signed directory still serves it for reinstalls. Fetch
        // missing starters at the next online start. Only classic Tamagotchi starts off. One taken out
        // stays out: stocked.txt keeps it.
        internal static readonly string[] StarterPack = { "screensaver", "tamagotchi", "neoni", "startup-intros" };
        internal static readonly string[] StarterPackOff = { "tamagotchi" };

#if CHECKS
        // For a check: read this build as one carrying none of them.
        internal static bool IgnoreCarried;
#endif

        // Whether this build carries a mod in itself: the test build carries the starters, so its checks need no internet.
        internal static bool Carries(string id)
        {
#if CHECKS
            if (IgnoreCarried) return false;
#endif
            foreach (string name in typeof(Mods).Assembly.GetManifestResourceNames())
                if (name.StartsWith(CarriedPrefix + id + ".", StringComparison.Ordinal) || name.StartsWith(CheckedPrefix + id + ".", StringComparison.Ordinal)) return true;
            return false;
        }

        // The starters this install has never had and this build doesn't carry.
        internal static List<string> StartersNeeded(string data)
        {
            Dictionary<string, string> stocked = Pairs(Path.Combine(data, "mods", StockedFile));
            List<string> needed = new List<string>();
            foreach (string id in StarterPack) if (!stocked.ContainsKey(id) && !Carries(id)) needed.Add(id);
            return needed;
        }

        // Off her window's thread: each needed starter downloaded from the directory and checked against its listing. A
        // directory that can't be reached throws, and nothing is kept.
        internal static List<string> FetchStarters(List<string> needed, string under)
        {
            string trouble;
            List<ModListing> listed = ModDirectory.Browse(out trouble);
            List<string> files = new List<string>();
            foreach (string id in needed)
            {
                ModListing listing = listed.Find(one => one.Id == id);
                if (listing == null) { Brain.Log("mods", -1, "The starter pack: " + id + " isn't in the mods directory."); continue; }
                try { files.Add(ModDirectory.Download(listing, under)); }
                catch (ModException error) { Brain.Log("mods", -1, "The starter pack: " + error.Message); }
            }
            return files;
        }

        // On her window's thread: the fetched starters laid in without asking, as only ours on our signed list are; one
        // that would need asking is left out and tried again next start. start false lays them without starting any.
        internal List<string> LayStarters(List<string> files, bool start)
        {
            List<string> laid = new List<string>();
            string stockedFile = Path.Combine(folder, StockedFile);
            foreach (string file in files)
            {
                try
                {
                    ModFile read = ReadHeader(Words(ReadCodeImport(file)));
                    bool off = Array.IndexOf(StarterPackOff, read.Id) >= 0 ||
                        (read.Id == "neoni" && (Off().Contains(read.Id) || OtherPet(folder)));
                    if (off)
                    {
                        HashSet<string> were = Off();
                        if (were.Add(read.Id)) WriteOff(were);
                    }
                    HashSet<string> keep = new HashSet<string>();
                    if (off || !start) keep.Add(read.Id);
                    if (Import(file, delegate(ModFile asked, string hash) { return false; }, keep) == null)
                    {
                        Brain.Log("mods", -1, "The starter pack: " + read.Id + " isn't on our signed list, so it wasn't laid in.");
                        continue;
                    }
                    Directory.CreateDirectory(folder);
                    Dictionary<string, string> stocked = Pairs(stockedFile);
                    stocked[read.Id] = read.Version;
                    WritePairs(stockedFile, stocked);
                    laid.Add(read.Id);
                    Brain.Log("mods", -1, "The starter pack: laid in " + read.Id + " " + read.Version + (off ? ", off." : "."));
                }
                catch (Exception error)
                {
                    if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                    Brain.Log("mods", -1, "The starter pack: " + Path.GetFileName(file) + ": " + error.Message);
                }
                finally { ModDirectory.Clean(file); }
            }
            return laid;
        }

#if CHECKS
        // The starter pack from a stand-in directory, as a build carrying none: nothing laid offline; then each laid in
        // unasked, on or off, Neoni's pictures beside it keeping one already there; a second start fetches nothing, one
        // taken out stays out, one off our signed list isn't laid.
        internal static void StarterPackCheck(List<string> checks)
        {
            string keyWas = TrustedKey, keptWas = ModDirectory.KeptFolder;
            Func<string, long, byte[]> getWas = ModDirectory.Get;
            bool untestedWas = UntestedForChecks;
            // A list of mods made here takes over the names she hears; hers are put back after.
            Func<string, bool> heardWas = Hands.AlsoHeard;
            Func<string> calledWas = Hands.AlsoCalled;
            string root = Path.Combine(Path.GetTempPath(), "capri-starters-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                var own = DesktopNeon.OwnFiles.Both;
                Func<string, byte[]> resource = delegate(string name)
                {
                    using (Stream from = own.GetManifestResourceStream(name))
                    {
                        if (from == null) return null;
                        using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); return copy.ToArray(); }
                    }
                };
                Dictionary<string, string> fileOf = new Dictionary<string, string>
                {
                    { "screensaver", "screensaver" + CodeExtension }, { "tamagotchi", "tamagotchi" + CodeExtension }, { "neoni", "neoni" + CodeExtension },
                    { "startup-intros", "startup-intros" + OldKind(CodeExtension) }
                };
                Dictionary<string, byte[]> served = new Dictionary<string, byte[]>();
                foreach (KeyValuePair<string, string> one in fileOf)
                {
                    byte[] bytes = resource(CarriedPrefix + one.Value) ?? resource(CheckedPrefix + one.Value);
                    if (bytes == null) { checks.Add("LIMIT The starter pack: this build doesn't carry " + one.Key + " to serve, so it wasn't checked"); return; }
                    served[one.Key] = bytes;
                }
                // Exercise a signed update larger than the normal cap and different from the bundled copy.
                served["neoni"] = System.Text.Encoding.UTF8.GetBytes(Words(served["neoni"]) + "\n// Starter check\n"
                    + new string(' ', Math.Max(1, LargestCode - served["neoni"].Length)));
                // Neoni's pictures zipped as the directory serves them.
                List<string> pictureNames = new List<string>();
                byte[] art;
                using (MemoryStream made = new MemoryStream())
                {
                    using (System.IO.Compression.ZipArchive zipped = new System.IO.Compression.ZipArchive(made, System.IO.Compression.ZipArchiveMode.Create, true))
                        foreach (string name in own.GetManifestResourceNames())
                        {
                            if (!name.StartsWith("Neon.NeoniArt.", StringComparison.Ordinal)) continue;
                            string file = name.Substring("Neon.NeoniArt.".Length);
                            pictureNames.Add(file);
                            using (Stream into = zipped.CreateEntry(file).Open()) into.Write(resource(name), 0, resource(name).Length);
                        }
                    art = made.ToArray();
                }
                if (pictureNames.Count == 0) { checks.Add("LIMIT The starter pack: this build doesn't carry Neoni's pictures, so they weren't checked"); return; }
                string entries = "";
                foreach (KeyValuePair<string, byte[]> one in served)
                    entries += (entries.Length > 0 ? "," : "") + "{\"path\":\"mods/" + one.Key + "/" + fileOf[one.Key] + "\",\"type\":\"blob\",\"size\":" + one.Value.Length + ",\"sha\":\"" + ModDirectory.BlobSha(one.Value) + "\"}";
                Func<byte[], string> digest = delegate(byte[] data)
                {
                    using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                        return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
                };
                List<byte[]> parts = null;
                byte[] manifest = null;
                string tree = null;
                using (System.Security.Cryptography.RSACryptoServiceProvider key = new System.Security.Cryptography.RSACryptoServiceProvider(2048))
                {
                    key.PersistKeyInCsp = false;
                    TrustedKey = key.ToXmlString(false);
                    // Signed: every starter but the pet game, which then has to ask and isn't laid.
                    string rows = "";
                    foreach (string id in new[] { "screensaver", "neoni", "startup-intros" }) rows += (rows.Length > 0 ? "\n" : "") + id + " " + CheckedHash(served[id]);
                    byte[] signed = System.Text.Encoding.UTF8.GetBytes(rows + "\n" + PluginSettings.Signed + Convert.ToBase64String(key.SignData(System.Text.Encoding.UTF8.GetBytes(rows), "SHA256")) + "\n");
                    bool online = false;
                    int asked = 0;
                    ModDirectory.Get = delegate(string url, long most)
                    {
                        if (!online) throw new System.Net.WebException("offline");
                        asked++;
                        if (url.EndsWith("/mods-tree.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"tag\":\"v1.1\",\"tree\":[" + tree + "]}");
                        if (url.EndsWith("/mods-index.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"format\":1,\"mods\":[]}");
                        if (url.EndsWith("/" + TrustedFile, StringComparison.Ordinal)) return signed;
                        if (url.EndsWith("/neoni-art.zip", StringComparison.Ordinal)) return art;
                        if (url.EndsWith("/neoni-art.zip.manifest.json", StringComparison.Ordinal)) return manifest;
                        for (int n = 0; n < parts.Count; n++) if (url.EndsWith("/neoni-art.zip.part" + (n + 1).ToString("D3"), StringComparison.Ordinal)) return parts[n];
                        foreach (KeyValuePair<string, string> one in fileOf) if (url.EndsWith("/" + one.Value, StringComparison.Ordinal)) return served[one.Key];
                        throw new System.Net.WebException("not in the stand-in: " + url);
                    };
                    IgnoreCarried = true;
                    UntestedForChecks = false;
                    List<string> wrong = new List<string>();
                    // The store's parts are 45 MB; a 25 MB manifest made before that is still read, checked once more on its own.
                    foreach (int partSize in new[] { 45000000, 25000000 })
                    {
                        bool legacy = partSize != 45000000;
                        parts = new List<byte[]>();
                        for (int at = 0; art.Length > partSize && at < art.Length; at += partSize)
                        {
                            byte[] part = new byte[Math.Min(partSize, art.Length - at)];
                            Buffer.BlockCopy(art, at, part, 0, part.Length);
                            parts.Add(part);
                        }
                        manifest = System.Text.Encoding.UTF8.GetBytes("{\"format\":1,\"file\":\"neoni-art.zip\",\"size\":" + art.Length + ",\"partSize\":" + partSize
                            + ",\"parts\":[" + string.Join(",", parts.ConvertAll(part => "\"" + digest(part) + "\"").ToArray()) + "]}");
                        tree = entries + ",{\"path\":\"mods/neoni/art.zip\",\"type\":\"" + (parts.Count > 0 ? "multipart" : "blob") + "\",\"size\":" + art.Length + ",\"sha\":\"" + ModDirectory.BlobSha(art) + "\""
                            + (parts.Count > 0 ? ",\"manifest\":\"" + digest(manifest) + "\"" : "") + "}";
                        string run = Path.Combine(root, partSize.ToString());
                        ModDirectory.KeptFolder = Path.Combine(run, "kept");
                        string data = Path.Combine(run, "data"), under = Path.Combine(run, "downloads");
                        Directory.CreateDirectory(Path.Combine(data, "mods"));
                        Mods list = new Mods(data);
                        online = false;
                        if (legacy)
                        {
                            online = true;
                            list.LayStarters(FetchStarters(StartersNeeded(data), under), false);
                            string pictured = Path.Combine(list.HomeOf("neoni"), "neoni-data", "art");
                            if (!list.All.Exists(mod => mod.File.Id == "neoni")) wrong.Add("from 25 MB parts, neoni isn't in the list");
                            else if (!pictureNames.TrueForAll(name => ModWeb.Has(pictured, name))) wrong.Add("from 25 MB parts, Neoni's pictures weren't all laid");
                            if (Directory.Exists(under) && Directory.GetFiles(under, "*", SearchOption.AllDirectories).Length > 0) wrong.Add("from 25 MB parts, downloads were left behind");
                            continue;
                        }
                        // A picture of Neoni's already there (theirs, or kept from before) stays as it is.
                        string pictures = Path.Combine(list.HomeOf("neoni"), "neoni-data", "art"), kept = Path.Combine(pictures, pictureNames[0]);
                        Directory.CreateDirectory(pictures);
                        File.WriteAllText(kept, "theirs");
                        // Offline: nothing laid, all four still wanted.
                        try { FetchStarters(StartersNeeded(data), under); wrong.Add("an offline directory didn't throw"); }
                        catch (Exception) { }
                        if (StartersNeeded(data).Count != 4) wrong.Add("offline, " + StartersNeeded(data).Count + " starters still wanted, not 4");
                        // Online: laid in without asking, the pet game left out as it isn't signed.
                        online = true;
                        List<string> laid = list.LayStarters(FetchStarters(StartersNeeded(data), under), false);
                        string laidSaid = string.Join(", ", laid.ToArray());
                        if (laidSaid != "screensaver, neoni, startup-intros") wrong.Add("laid " + laidSaid + ", not screensaver, neoni and startup-intros");
                        HashSet<string> off = list.Off();
                        if (off.Contains("neoni") || off.Contains("screensaver") || off.Contains("startup-intros")) wrong.Add("off after laying: " + string.Join(", ", new List<string>(off).ToArray()));
                        foreach (string id in new[] { "screensaver", "neoni", "startup-intros" })
                            if (!list.All.Exists(mod => mod.File.Id == id)) wrong.Add(id + " isn't in the list");
                        Dictionary<string, string> stocked = Pairs(Path.Combine(data, "mods", StockedFile));
                        if (!stocked.ContainsKey("neoni") || stocked.ContainsKey("tamagotchi")) wrong.Add("stocked.txt: " + string.Join(", ", new List<string>(stocked.Keys).ToArray()));
                        if (File.ReadAllText(kept) != "theirs") wrong.Add("a picture already there was laid over");
                        foreach (string name in pictureNames) if (!ModWeb.Has(pictures, name)) wrong.Add("Neoni's " + name + " wasn't laid");
                        if (Directory.Exists(under) && Directory.GetFiles(under, "*", SearchOption.AllDirectories).Length > 0) wrong.Add("downloads were left behind");
                        // The next start: only the pet game wanted; one taken out stays out.
                        File.Delete(list.All.Find(mod => mod.File.Id == "screensaver").Path);
                        List<string> next = StartersNeeded(data);
                        if (next.Count != 1 || next[0] != "tamagotchi") wrong.Add("the next start wants " + string.Join(", ", next.ToArray()) + ", not the pet game alone");
                    }
                    if (wrong.Count > 0) throw new Exception("The starter pack: " + string.Join("; ", wrong.ToArray()));
                }
            }
            finally
            {
                IgnoreCarried = false;
                Hands.AlsoHeard = heardWas;
                Hands.AlsoCalled = calledWas;
                UntestedForChecks = untestedWas;
                TrustedKey = keyWas;
                ModDirectory.KeptFolder = keptWas;
                ModDirectory.Get = getWas;
                lock (trustedGate) trustedRead = null;
                try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            checks.Add("PASS the starter pack from our mods directory, as a build carrying none: nothing laid offline; then the screensaver, Neoni and Startup Intros laid in without asking (Neoni on, its pictures beside it, one already there kept), one off our signed list left out; the next start wants only that one, and one taken out stays out; Neoni's pictures come in 45 MB parts, and from 25 MB parts too");
        }
#endif
    }

    internal sealed partial class Companion
    {
        // The starter pack fetched a minute after she starts, so her start isn't slowed; never in a check run, and only for a
        // build that doesn't carry them.
        private void StarterPackSoon(string data)
        {
            if (testing) return;
            List<string> needed = Mods.StartersNeeded(data);
            if (needed.Count == 0) return;
            Thread fetch = new Thread(delegate()
            {
                Thread.Sleep(60000);
                List<string> files;
                try { files = Mods.FetchStarters(needed, Path.Combine(Path.GetTempPath(), "capri-starter-pack")); }
                catch (Exception error)
                {
                    Brain.Log("mods", -1, "The starter pack waits for a start with the mods directory in reach: " + error.Message);
                    return;
                }
                if (files.Count == 0) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (quitting || ModList == null) { files.ForEach(ModDirectory.Clean); return; }
                        ModList.LayStarters(files, true);
                    }));
                }
                catch (InvalidOperationException) { files.ForEach(ModDirectory.Clean); }
            }) { IsBackground = true, Name = "Starter pack" };
            fetch.Start();
        }
    }
}
#endif
