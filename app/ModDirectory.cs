using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
#if !CROSS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
#endif
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed class ModListing
    {
        internal string Folder, FileName, Sha, PreviewSha;
        internal string ManifestSha;
        // A page mod's web.zip beside it (API 24): its git hash and size, or null when the directory lists none.
        internal string WebSha, WebManifest;
        internal long WebSize;
        // Pictures of a mod's own in an art.zip beside it (Neoni's dishes): its git hash and size, or null when none is listed.
        internal string ArtSha, ArtManifest;
        internal long ArtSize;
        internal string GameSha, GameManifest;
        internal long GameSize;
        // The directory it came from, and the release its list named: its files come from that release only.
        internal ModSource Source;
        internal string Tag;
        // The README in its folder, as the tree spells it (readme.md and README.md are different files on GitHub), or null.
        internal string ReadmeName;
        internal string Name = "", Author = "", About = "";
        // A checked download of this listing, kept from looking for updates so getting it doesn't download it again.
        internal string Fetched;
        internal long Size;
        // A colour set, like Colors: Bubblegum: a settings mod the index files with skins, so it shows under Skins (Lachy).
        internal bool Colours;
        internal string Title
        {
            get
            {
                if (Name.Length > 0) return Name;
                string[] words = Folder.Split(new[] { '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < words.Length; i++) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
                return string.Join(" ", words);
            }
        }
        internal string Kind
        {
            get
            {
                string extension = Mods.Kind(FileName);
                return string.Equals(extension, Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) ? "RUNS CODE." : string.Equals(extension, Mods.WearExtension, StringComparison.OrdinalIgnoreCase) ? "WEARABLE." : string.Equals(extension, Mods.SkinExtension, StringComparison.OrdinalIgnoreCase) ? "MODEL PACK." : string.Equals(extension, Mods.SkillExtension, StringComparison.OrdinalIgnoreCase) ? "SKILL." : Colours ? "COLOURS." : "SETTINGS.";
            }
        }
        internal string Id { get { return Path.GetFileNameWithoutExtension(FileName); } }
        // Applies equally to a live tree, the saved tree and an already selected update.
        // The v1.9 browser package was signed too. Trust alone cannot distinguish it.
        internal bool SupportedGame
        {
            get
            {
                if (ModsOff.RetiredTown(Folder) || ModsOff.RetiredTown(Id)) return false;
                if (NativeGameId(Folder) || NativeGameId(Id))
                {
                    if (WebSha != null || WebSize != 0 || WebManifest != null) return false;
                    if (GameApp((Folder ?? "").ToLowerInvariant()) != null || GameApp((Id ?? "").ToLowerInvariant()) != null)
                        return GameApp(Folder) != null && FileName == Folder + ".neon-code" &&
                            Tag != null && GameSha != null && GameSize > 0;
                }
                return true;
            }
        }

        internal static string GameApp(string id)
        {
            switch (id)
            {
                case "block-placer": return "BlockPlacer";
                case "neoni-house": return "NeoniHouse";
                case "neoni-world": return "neoniWorld";
                default: return null;
            }
        }

        internal static bool NativeGameId(string id)
        {
            if (GameApp((id ?? "").ToLowerInvariant()) != null) return true;
            switch ((id ?? "").ToLowerInvariant())
            {
                case "block-placer": case "neoni": case "neon-town": case "neoni-town": case "neoni-dive": return true;
                default: return false;
            }
        }
        internal int KindIndex
        {
            get
            {
                string extension = Mods.Kind(FileName);
                return string.Equals(extension, Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) ? 2 : Mods.PackKind(extension) ? 3 : string.Equals(extension, Mods.SkillExtension, StringComparison.OrdinalIgnoreCase) ? 4 : Colours ? 3 : 1;
            }
        }
    }

    // Our mods directory: the mods on our latest release. mods-tree.json lists mods/<folder>/<file> with size, git hash
    // and the release's tag; mods-index.json their names. Each is an asset: a mod file by its name, others <folder>-<name>.
    internal sealed class ModSource
    {
        internal readonly string Owner, Repo, Name, Kept;
        internal bool Live;

        internal ModSource(string owner, string repo, string name, string kept)
        {
            Owner = owner; Repo = repo; Name = name; Kept = kept;
        }

        internal string Page { get { return "https://github.com/" + Owner + "/" + Repo; } }
        internal string Latest { get { return Page + "/releases/latest/download/"; } }
        internal string Tagged(string tag) { return tag == null ? Latest : Page + "/releases/download/" + tag + "/"; }
        internal string TagPage(string tag) { return tag == null ? Page + "/releases/latest" : Page + "/releases/tag/" + tag; }
        internal string KeptFolder { get { return Kept == null ? ModDirectory.KeptFolder : Path.Combine(ModDirectory.KeptFolder, Kept); } }
    }

    internal static class ModDirectory
    {
        internal static readonly string[] Kinds = { "All", "Settings", "Code", "Model packs", "Skills" };
        private const long Largest = 96L * 1024 * 1024;
        // A mod's own pictures sent in parts may be larger: Neoni's are about 553 MB, with room to grow to twice that.
        internal const long LargestArt = 1024L * 1024 * 1024;
        // Only multipart native games can exceed the normal download limit.
        internal const long LargestGame = 192L * 1024 * 1024;
        private const int LargestPart = 45000000; // Decimal MB, shared with the store splitter.
        private const int ManifestLimit = 10000;
        private static readonly Regex PartHash = new Regex(@"\A[a-f0-9]{64}\z");
        private const long LargestList = 16L * 1024 * 1024;
        private const long LargestPreview = 2L * 1024 * 1024;
        private const long LargestIndex = 2L * 1024 * 1024;
        private const long LargestReadme = 256L * 1024;
        private const int WidestPreview = 4096, PreviewWide = 444;
        // The last list that arrived whole, so a failed refresh shows that one, dated, rather than nothing.
        internal static string KeptFolder = Path.Combine(Path.GetTempPath(), "capri-mod-directory");
        // Mods fetched from the store land beside her data, on the drive her mods go to, not in the temp folder.
        internal static string DownloadsFolder { get { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(KeptFolder)), "mod-downloads"); } }
        private static readonly byte[] PngStart = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly Regex PreviewFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/preview\.png$");
        private static readonly Regex WebFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/web\.zip$");
        private static readonly Regex ArtFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/art\.zip$");
        private static readonly Regex GameFile = new Regex(@"^mods/(block-placer|neoni-house|neoni-world)/game\.zip$");
        internal const long LargestWeb = Largest;
        private static readonly Regex ReadmeFile = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/((?i:README\.md))$");
        // The README lines View has read this session, by folder. Reads finish on worker threads, so it's locked.
        private static readonly Dictionary<string, List<string>> Readmes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal static string PreviewFolder = Path.Combine(Path.GetTempPath(), "capri-mod-previews");
        private static readonly Regex Listed = new Regex(@"^mods/([A-Za-z0-9][A-Za-z0-9._-]{0,63})/([A-Za-z0-9][A-Za-z0-9._-]{0,63}\.(?:capri|neon)-(?:mod|code|skin|skill)|neon-wear)$");
        private static readonly Regex Blob = new Regex(@"^[0-9a-f]{40}$");
        private static readonly Regex ReleaseTag = new Regex(@"^v\d{1,6}(\.\d{1,6}){1,3}$");
        internal static Func<string, long, byte[]> Get = delegate(string url, long most) { return Fetch(url, most, 15000, 30000); };

        // Ours only, from our mods repository's latest release: ours and the mods of his we cleared, our fix written into
        // each file. No other host is asked. A mod of his from anywhere else comes in by Import or a drop, translated
        // there by our fix (ModFixes.cs).
        internal const string ModsRepo = "YunoTheAlien/desktopNeon-Mods";
        internal static readonly ModSource Ours = new ModSource("YunoTheAlien", "desktopNeon-Mods", "Ours", "release") { Live = true };
        internal static Func<ModSource[]> Sources = delegate { return new[] { Ours }; };
        internal static string Page { get { return Ours.Page; } }
        // Publish mod: a new issue on our own repository with the mod-submission form and the mod attached; never a fork or
        // a pull request, and nothing goes in without our yes.
        internal const string PublishOwner = "YunoTheAlien", PublishRepo = "capri-abliterated-desktop";
        internal static string PublishForm { get { return "https://github.com/" + PublishOwner + "/" + PublishRepo + "/issues/new?template=mod-submission.yml"; } }
        // View's README waits 4 seconds at most, so a slow connection gets the mod's description instead of a long wait.
        internal static Func<string, long, byte[]> GetSoon = delegate(string url, long most) { return Fetch(url, most, 4000, 4000); };

        [DataContract]
        private sealed class Tree
        {
            [DataMember(Name = "tree")] public TreeEntry[] Entries;
            [DataMember(Name = "tag")] public string Tag;
        }

        [DataContract]
        private sealed class TreeEntry
        {
            [DataMember(Name = "path")] public string Path;
            [DataMember(Name = "type")] public string Type;
            [DataMember(Name = "sha")] public string Sha;
            [DataMember(Name = "size")] public long Size;
            [DataMember(Name = "manifest")] public string Manifest;
        }

        [DataContract]
        private sealed class PackManifest
        {
            [DataMember(Name = "format")] public int Format;
            [DataMember(Name = "file")] public string File;
            [DataMember(Name = "size")] public long Size;
            [DataMember(Name = "partSize")] public int PartSize;
            [DataMember(Name = "parts")] public string[] Parts;
        }

        [DataContract]
        private sealed class IndexBody
        {
            [DataMember(Name = "format")] public int Format;
            [DataMember(Name = "mods")] public IndexEntry[] Mods;
        }

        [DataContract]
        private sealed class IndexEntry
        {
            [DataMember(Name = "folder")] public string Folder;
            [DataMember(Name = "file")] public string File;
            [DataMember(Name = "name")] public string Name;
            [DataMember(Name = "author")] public string Author;
            [DataMember(Name = "about")] public string About;
            [DataMember(Name = "kind")] public string Kind;
            // Pulled from this DesktopNeon: why, and the version it works again from (none for every version).
            [DataMember(Name = "off")] public string Off;
            [DataMember(Name = "below")] public string Below;
        }

        internal static List<ModListing> Browse()
        {
            string trouble;
            return Browse(out trouble);
        }

        // For an update check, where an old list is no answer: the failure is thrown rather than covered.
        internal static List<ModListing> BrowseNow()
        {
            string trouble;
            List<ModListing> found = Browse(out trouble);
            if (trouble != null) throw new ModException(trouble);
            return found;
        }

        // Every live directory: a mod two list shows the first one's. trouble says why a list is old or missing, and only
        // when every directory failed is nothing shown.
        internal static List<ModListing> Browse(out string trouble)
        {
            trouble = null;
            List<ModListing> found = new List<ModListing>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> troubles = new List<string>();
            Exception last = null;
            int read = 0;
            ModSource[] sources = Sources();
            int live = 0;
            foreach (ModSource source in sources) if (source.Live) live++;
            foreach (ModSource source in sources)
            {
                if (!source.Live) continue;
                List<ModListing> listed;
                string old;
                try { listed = Browse(source, out old); }
                catch (ModException error) { last = error; troubles.Add(live > 1 ? source.Name + " directory: " + error.Message : error.Message); continue; }
                read++;
                if (old != null) troubles.Add(live > 1 ? source.Name + " directory: " + old : old);
                foreach (ModListing listing in listed)
                {
                    if (!seen.Add(listing.Folder)) continue;
                    listing.Source = source;
                    found.Add(listing);
                }
            }
            if (read == 0 && last != null) throw new ModException(string.Join(" ", troubles.ToArray()));
            if (troubles.Count > 0) trouble = string.Join(" ", troubles.ToArray());
            found.Sort(delegate(ModListing a, ModListing b) { return Named(a, b); });
            return found;
        }

        // One directory: its latest release's list, then the last one kept. old says why a kept one is showing.
        private static List<ModListing> Browse(ModSource source, out string trouble)
        {
            trouble = null;
            byte[] tree = null;
            List<ModListing> found = null;
            Exception failed = null;
            try
            {
                tree = Get(source.Latest + "mods-tree.json", LargestList);
                found = Parse(tree);
            }
            catch (Exception error)
            {
                tree = null;
                failed = error;
            }
            byte[] index = null;
            if (found != null)
            {
                // The names from the same release as the list.
                try { index = Get(source.Tagged(found.Count > 0 ? found[0].Tag : null) + "mods-index.json", LargestIndex); }
                catch (Exception) { }
                Keep(source.KeptFolder, tree, index);
                // Our own mods' signed list, from the same release; kept only when it reads as signed.
                if (source == Ours)
                    try
                    {
                        byte[] signed = Get(source.Tagged(found.Count > 0 ? found[0].Tag : null) + Mods.TrustedFile, Mods.LargestTrusted);
                        if (Mods.TrustedIn(signed).Count > 0) Save(Path.Combine(source.KeptFolder, Mods.TrustedFile), signed);
                    }
                    catch (Exception) { }
            }
            else
            {
                DateTime when;
                if (!Kept(source.KeptFolder, out tree, out index, out when)) throw new ModException(Trouble(failed));
                try { found = Parse(tree); }
                catch (ModException) { throw new ModException(Trouble(failed)); }
                trouble = Trouble(failed) + " Showing the list from " + Ago(when) + ".";
            }
            try { ReadIndex(found, index); }
            catch (Exception) { }
            // What stays off on this DesktopNeon isn't offered.
            found.RemoveAll(listing => ModsOff.Why(Path.GetFileNameWithoutExtension(listing.FileName)) != null);
            return found;
        }

        private static void Keep(string kept, byte[] tree, byte[] index)
        {
            try
            {
                Directory.CreateDirectory(kept);
                Save(Path.Combine(kept, "tree.json"), tree);
                if (index != null && index.Length <= LargestIndex) Save(Path.Combine(kept, "index.json"), index);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Save(string path, byte[] bytes)
        {
            string fresh = path + ".new";
            File.WriteAllBytes(fresh, bytes);
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
        }

        private static bool Kept(string kept, out byte[] tree, out byte[] index, out DateTime when)
        {
            tree = index = null;
            when = DateTime.MinValue;
            try
            {
                string treeFile = Path.Combine(kept, "tree.json"), indexFile = Path.Combine(kept, "index.json");
                if (!File.Exists(treeFile) || new FileInfo(treeFile).Length > LargestList) return false;
                tree = File.ReadAllBytes(treeFile);
                when = File.GetLastWriteTime(treeFile);
                if (File.Exists(indexFile) && new FileInfo(indexFile).Length <= LargestIndex) index = File.ReadAllBytes(indexFile);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            tree = index = null;
            return false;
        }

        internal static string Ago(DateTime when)
        {
            TimeSpan gone = DateTime.Now - when;
            if (gone < TimeSpan.FromMinutes(2)) return "a moment ago";
            if (gone < TimeSpan.FromHours(2)) return (int)gone.TotalMinutes + " minutes ago";
            if (gone < TimeSpan.FromDays(2)) return (int)gone.TotalHours + " hours ago";
            return (int)gone.TotalDays + " days ago";
        }

        // Why the directory could not be read, in words: GitHub's hourly limit with when it resets, an answer
        // GitHub gave, a timeout, or no connection.
        internal static string Trouble(Exception error)
        {
            if (error == null) return "Couldn't reach the mods directory.";
            if (error is ModException) return error.Message;
            WebException web = error as WebException;
            HttpWebResponse answer = web != null ? web.Response as HttpWebResponse : null;
            if (answer != null)
            {
                int code = (int)answer.StatusCode;
                string left = answer.Headers["x-ratelimit-remaining"], reset = answer.Headers["x-ratelimit-reset"];
                if (code == 429 || code == 403 && left == "0")
                {
                    long at;
                    string again = long.TryParse(reset, NumberStyles.None, CultureInfo.InvariantCulture, out at) && at > 0 && at < 32503680000L
                        ? " It resets at " + DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + "." : " It resets within the hour.";
                    return "GitHub's hourly limit for the mods directory is used up on your network." + again;
                }
                return "The mods directory couldn't be reached: GitHub answered " + code + " " + answer.StatusDescription + ".";
            }
            if (web != null && web.Status == WebExceptionStatus.Timeout) return "The mods directory took too long to answer.";
            if (web != null && (web.Status == WebExceptionStatus.NameResolutionFailure || web.Status == WebExceptionStatus.ConnectFailure || web.Status == WebExceptionStatus.ProxyNameResolutionFailure))
                return "Couldn't reach GitHub for the mods directory. Check your internet connection.";
            return "Couldn't reach the mods directory: " + error.Message;
        }

        private static void ReadIndex(List<ModListing> listings, byte[] json)
        {
            if (json == null || json.Length > LargestIndex) return;
            IndexBody index;
            using (MemoryStream body = new MemoryStream(json)) index = (IndexBody)new DataContractJsonSerializer(typeof(IndexBody)).ReadObject(body);
            if (index == null || index.Format != 1) return;
            Dictionary<string, ModListing> listed = new Dictionary<string, ModListing>(StringComparer.Ordinal);
            foreach (ModListing listing in listings) listed[listing.Folder + "/" + listing.FileName] = listing;
            Dictionary<string, string> pulls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (IndexEntry entry in index.Mods ?? new IndexEntry[0])
                if (entry != null && entry.File != null && ModsOff.Pulls(entry.Off, entry.Below)) pulls[Path.GetFileNameWithoutExtension(entry.File)] = Plain(entry.Off, 200);
            ModsOff.Pulled(pulls);
            foreach (IndexEntry entry in index.Mods ?? new IndexEntry[0])
            {
                if (entry == null || entry.Folder == null || entry.File == null) continue;
                ModListing listing;
                if (!listed.TryGetValue(entry.Folder + "/" + entry.File, out listing)) continue;
                listing.Name = Plain(entry.Name, 120);
                listing.Author = Plain(entry.Author, 80);
                listing.About = Plain(entry.About, 600);
                // Only a settings mod can move, and only to Skins: the index never makes code or a skill look like something else.
                listing.Colours = entry.Kind == "skin" && string.Equals(Mods.Kind(listing.FileName), Mods.Extension, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string Plain(string value, int most)
        {
            string line = Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}\s]+", " ").Trim();
            if (line.Length > most) line = line.Substring(0, char.IsHighSurrogate(line[most - 1]) ? most - 1 : most).TrimEnd();
            return line;
        }

        internal static List<ModListing> Parse(byte[] json)
        {
            Tree tree;
            try
            {
                using (MemoryStream body = new MemoryStream(json)) tree = (Tree)new DataContractJsonSerializer(typeof(Tree)).ReadObject(body);
            }
            catch (SerializationException) { throw new ModException("The mods directory sent something I can't read."); }
            List<ModListing> found = new List<ModListing>();
            string tag = tree.Tag != null && ReleaseTag.IsMatch(tree.Tag) ? tree.Tag : null;
            Dictionary<string, string> previews = new Dictionary<string, string>();
            Dictionary<string, string> readmes = new Dictionary<string, string>();
            Dictionary<string, TreeEntry> webs = new Dictionary<string, TreeEntry>(), arts = new Dictionary<string, TreeEntry>();
            var games = new Dictionary<string, TreeEntry>(StringComparer.Ordinal);
            HashSet<string> incomplete = new HashSet<string>();
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Path == null) continue;
                Match web = WebFile.Match(entry.Path);
                Match match = web.Success ? web : ArtFile.Match(entry.Path);
                bool native = !match.Success;
                if (native) match = GameFile.Match(entry.Path);
                if (!match.Success) continue;
                string folder = match.Groups[1].Value;
                Dictionary<string, TreeEntry> files = native ? games : web.Success ? webs : arts;
                bool valid = entry.Type == "multipart" ? tag != null && PartHash.IsMatch(entry.Manifest ?? "")
                    : entry.Type == "blob" && entry.Manifest == null;
                long most = entry.Type != "multipart" || web.Success ? LargestWeb : native ? LargestGame : LargestArt;
                if (!valid || entry.Size <= 0 || entry.Size > most || !Blob.IsMatch(entry.Sha ?? "") || files.ContainsKey(folder))
                    incomplete.Add(folder);
                else files[folder] = entry;
            }
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Type != "blob" || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > LargestPreview || !Blob.IsMatch(entry.Sha)) continue;
                Match picture = PreviewFile.Match(entry.Path);
                if (picture.Success && !picture.Groups[1].Value.Contains("..")) previews[picture.Groups[1].Value] = entry.Sha;
            }
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Type != "blob" || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > LargestReadme || !Blob.IsMatch(entry.Sha)) continue;
                Match readme = ReadmeFile.Match(entry.Path);
                if (!readme.Success || readme.Groups[1].Value.Contains("..")) continue;
                string folder = readme.Groups[1].Value, name = readme.Groups[2].Value;
                if (!readmes.ContainsKey(folder) || name == "README.md") readmes[folder] = name;
            }
            foreach (TreeEntry entry in tree.Entries ?? new TreeEntry[0])
            {
                if (entry == null || entry.Path == null || entry.Sha == null || entry.Size <= 0 || entry.Size > Largest || !Blob.IsMatch(entry.Sha)) continue;
                // Older clients skip multipart-only files rather than offering a missing archive.
                if (entry.Type != "blob" && entry.Type != "multipart") continue;
                if (entry.Type == "multipart" || entry.Manifest != null)
                    if (tag == null || !PartHash.IsMatch(entry.Manifest ?? "")) continue;
                Match match = Listed.Match(entry.Path);
                if (!match.Success || match.Groups[1].Value.Contains("..") || match.Groups[2].Value.Contains("..")) continue;
                if (incomplete.Contains(match.Groups[1].Value)) continue;
                string previewSha, readmeName;
                previews.TryGetValue(match.Groups[1].Value, out previewSha);
                readmes.TryGetValue(match.Groups[1].Value, out readmeName);
                TreeEntry page, pictures;
                webs.TryGetValue(match.Groups[1].Value, out page);
                arts.TryGetValue(match.Groups[1].Value, out pictures);
                TreeEntry payload;
                games.TryGetValue(match.Groups[1].Value, out payload);
                found.Add(new ModListing { Folder = match.Groups[1].Value, FileName = match.Groups[2].Value, Sha = entry.Sha, Size = entry.Size, PreviewSha = previewSha, ReadmeName = readmeName, Tag = tag,
                    GameSha = payload == null ? null : payload.Sha, GameSize = payload == null ? 0 : payload.Size, GameManifest = payload == null ? null : payload.Manifest,
                    ManifestSha = entry.Manifest, WebSha = page == null ? null : page.Sha, WebSize = page == null ? 0 : page.Size, WebManifest = page == null ? null : page.Manifest,
                    ArtSha = pictures == null ? null : pictures.Sha, ArtSize = pictures == null ? 0 : pictures.Size, ArtManifest = pictures == null ? null : pictures.Manifest });
            }
            // A folder holding a mod in both kinds (a store carrying ours under their old names for older builds): the new
            // kind is listed, the old one left for the builds that read only it.
            HashSet<string> newKind = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModListing one in found) if (one.FileName.IndexOf(".neon-", StringComparison.OrdinalIgnoreCase) > 0) newKind.Add(one.Folder);
            found.RemoveAll(one => !one.SupportedGame || newKind.Contains(one.Folder) && one.FileName.IndexOf(".capri-", StringComparison.OrdinalIgnoreCase) > 0);
            found.Sort(delegate(ModListing a, ModListing b) { return Named(a, b); });
            return found;
        }

        // The first useful lines of a mod's README for View, from its release (no rate limit), once a session. Null with no README; a failed read keeps nothing, so View tries again; a README with nothing useful
        // keeps no lines.
        internal static List<string> Readme(ModListing listing)
        {
            if (listing.ReadmeName == null) return null;
            List<string> kept = ReadmeKept(listing);
            if (kept != null) return kept;
            List<string> lines = ReadmeLines(Encoding.UTF8.GetString(GetSoon(FileAt(listing, listing.ReadmeName), LargestReadme)));
            lock (Readmes)
            {
                if (Readmes.TryGetValue(listing.Folder, out kept)) return kept;
                Readmes[listing.Folder] = lines;
            }
            return lines;
        }

        internal static List<string> ReadmeKept(ModListing listing)
        {
            lock (Readmes)
            {
                List<string> kept;
                return Readmes.TryGetValue(listing.Folder, out kept) ? kept : null;
            }
        }

        internal static void ForgetReadmes()
        {
            lock (Readmes) Readmes.Clear();
        }

        // A README's opening as at most 5 plain lines and 400 characters: paragraphs and items one line each, headings
        // only with a line under them. Badges, pictures, HTML, code, tables, its title and the template's Kind and Made
        // by lines are dropped.
        internal static List<string> ReadmeLines(string text)
        {
            List<string> lines = new List<string>();
            text = text ?? "";
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string paragraph = "", heading = null;
            bool comment = false, titleSeen = false;
            char fenced = '\0';
            int fenceLength = 0;
            using (StringReader read = new StringReader(text))
            {
                string source;
                while ((source = read.ReadLine()) != null)
                {
                    // Only a line's start is read, so one giant line can't stall the patterns below.
                    if (source.Length > 1000) source = source.Substring(0, 1000);
                    bool skip = fenced != '\0';
                    if (skip)
                    {
                        // Code ends at a fence like the one that opened it, in a quote too.
                        Match end = Regex.Match(source, @"^\s*(?:>\s*)*(`{3,}|~{3,})\s*$");
                        if (end.Success && end.Groups[1].Value[0] == fenced && end.Groups[1].Length >= fenceLength) fenced = '\0';
                    }
                    else
                    {
                        StringBuilder outside = new StringBuilder();
                        int at = 0;
                        while (at < source.Length)
                        {
                            int mark = source.IndexOf(comment ? "-->" : "<!--", at, StringComparison.Ordinal);
                            if (mark < 0)
                            {
                                if (!comment) outside.Append(source, at, source.Length - at);
                                break;
                            }
                            if (!comment) outside.Append(source, at, mark - at);
                            at = mark + (comment ? 3 : 4);
                            comment = !comment;
                        }
                        source = Regex.Replace(outside.ToString(), @"^\s*(?:>\s*)+", "");
                        Match fence = Regex.Match(source, @"^\s*(`{3,}|~{3,})");
                        if (fence.Success)
                        {
                            fenced = fence.Groups[1].Value[0];
                            fenceLength = fence.Groups[1].Length;
                            // A "<!--" after the fence is code, not the start of a comment.
                            comment = false;
                            skip = true;
                        }
                    }
                    if (skip) source = "";
                    Match item = Regex.Match(source, @"^\s*(?:([-*+])|(\d+)[.)])\s+");
                    string prefix = "";
                    if (item.Success)
                    {
                        source = Regex.Replace(source.Substring(item.Length), @"^\[[ xX]\]\s*", "");
                        prefix = item.Groups[1].Success ? "\u2022 " : item.Groups[2].Value + ". ";
                    }
                    Match head = Regex.Match(source, @"^\s*(#{1,6})(?:\s+|$)(.*)$");
                    if (head.Success) source = Regex.Replace(head.Groups[2].Value, @"\s+#+\s*$", "");
                    skip = skip || Regex.IsMatch(source, @"^\s*\||^\s*\[[^\]]+\]:|^(?:\s*[-=*_]){3,}\s*$");
                    string clean = "";
                    if (!skip)
                    {
                        // With its links, addresses and tags taken out, a line needs words of its own: badges, pictures and
                        // lines like [Website](..) | [Discord](..) don't have any.
                        string words = ReadmeLinks(source, false);
                        words = Regex.Replace(words, @"<?https?://[^\s<>]+>?|</?[A-Za-z][^>]*>", "", RegexOptions.IgnoreCase);
                        clean = ReadmeText(source);
                        skip = !Regex.IsMatch(words, @"[\p{L}\p{N}]") || !Regex.IsMatch(clean, @"[\p{L}\p{N}]")
                            || (item.Success && Regex.IsMatch(clean, @"^(?:Kind|Made by)\s*:", RegexOptions.IgnoreCase));
                    }
                    if ((skip || item.Success || head.Success) && paragraph.Length > 0)
                    {
                        if (!KeepReadme(lines, heading, paragraph)) return lines;
                        paragraph = "";
                        heading = null;
                    }
                    if (skip)
                    {
                        // A heading with no words, or only a link, still ends the section before it.
                        if (head.Success) heading = null;
                        continue;
                    }
                    if (head.Success)
                    {
                        // Its first # heading before any line is the README's title, the mod's name, which the window shows.
                        bool title = head.Groups[1].Length == 1 && !titleSeen && lines.Count == 0;
                        if (head.Groups[1].Length == 1) titleSeen = true;
                        heading = title ? null : clean;
                        continue;
                    }
                    paragraph += (paragraph.Length > 0 ? " " : prefix) + clean;
                    // It can't fit whole anyway, so a giant paragraph isn't read any further.
                    if (paragraph.Length > 400)
                    {
                        KeepReadme(lines, heading, paragraph);
                        return lines;
                    }
                }
            }
            if (paragraph.Length > 0) KeepReadme(lines, heading, paragraph);
            return lines;
        }

        private static string ReadmeLinks(string text, bool words)
        {
            text = Regex.Replace(text, @"!\[[^\]]*\](?:\((?:[^()]|\([^()]*\))*\)|\[[^\]]*\])", "");
            return Regex.Replace(text, @"\[([^\]]*)\](?:\((?:[^()]|\([^()]*\))*\)|\[[^\]]*\])", words ? "$1" : "");
        }

        private static string ReadmeText(string text)
        {
            text = ReadmeLinks(text, true);
            text = Regex.Replace(text, @"<(https?://[^<>\s]+)>", "$1", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<br\b[^>]*>", " ", RegexOptions.IgnoreCase);
            // Only tags: "1 < 2 and 3 > 2" stays as it is.
            text = Regex.Replace(text, @"</?[A-Za-z][^>]*>", "");
            text = WebUtility.HtmlDecode(text).Replace("**", "").Replace("__", "").Replace("~~", "").Replace("`", "");
            text = Regex.Replace(text, @"(?<![\w*])[*_](\S(?:.*?\S)?)[*_](?![\w*])", "$1");
            text = Regex.Replace(text, @"\\([\p{P}\p{S}])", "$1");
            text = Regex.Replace(text, @"\p{Cf}", "");
            return Regex.Replace(text, @"[\p{Cc}\s]+", " ").Trim();
        }

        // Adds a finished paragraph or item, with the heading above it, and says whether there's room for more. A line that
        // doesn't fit is cut after a word and ends in "...", unless fewer than 40 characters are left; a heading only goes in
        // with its line.
        private static bool KeepReadme(List<string> lines, string heading, string text)
        {
            int left = 400;
            foreach (string line in lines) left -= line.Length;
            if (heading != null)
            {
                int under = left - heading.Length;
                if (lines.Count >= 4 || under <= 0 || (text.Length > under && under < 40)) return false;
                lines.Add(heading);
                left = under;
            }
            if (text.Length > left)
            {
                if (left >= 40)
                {
                    string cut = text.Substring(0, left - 3);
                    int space = cut.LastIndexOf(' ');
                    if (space > 0) cut = cut.Substring(0, space);
                    cut = cut.TrimEnd();
                    if (cut.Length > 0 && char.IsHighSurrogate(cut[cut.Length - 1])) cut = cut.Substring(0, cut.Length - 1);
                    lines.Add(cut + "...");
                }
                return false;
            }
            lines.Add(text);
            return lines.Count < 5 && text.Length < left;
        }

        private static int Named(ModListing a, ModListing b)
        {
            return StringComparer.OrdinalIgnoreCase.Compare(a.Folder + "/" + a.FileName, b.Folder + "/" + b.FileName);
        }

        internal static List<ModListing> Filter(List<ModListing> listings, string search, int kind)
        {
            string[] words = (search ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return listings.FindAll(delegate(ModListing listing)
            {
                if (kind != 0 && listing.KindIndex != kind) return false;
                string named = listing.Folder + " " + listing.FileName + " " + listing.Title + " " + listing.Author + " " + listing.About;
                foreach (string word in words) if (named.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            });
        }

        // Directory listings for installed mods it has a different file for: same id and kind, different git
        // fingerprint. Settings and skill mods compare without a byte order mark; mods not in the directory or
        // unreadable are left out.
        internal static List<ModListing> Updates(List<ModListing> listings, List<Mod> installed)
        {
            List<ModListing> found = new List<ModListing>();
            byte[] mark = { 0xEF, 0xBB, 0xBF };
            foreach (Mod mod in installed)
            {
                if (mod == null || mod.File == null || mod.Path == null) continue;
                ModListing listing = listings.Find(delegate(ModListing each)
                {
                    return string.Equals(each.Id, mod.File.Id, StringComparison.OrdinalIgnoreCase) && string.Equals(Mods.Kind(each.FileName), Mods.Kind(mod.Path), StringComparison.OrdinalIgnoreCase);
                });
                if (listing == null) continue;
                byte[] bytes;
                try
                {
                    if (!File.Exists(mod.Path) || new FileInfo(mod.Path).Length > Largest) continue;
                    bytes = File.ReadAllBytes(mod.Path);
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (BlobSha(bytes) == listing.Sha) continue;
                bool text = !string.Equals(Mods.Kind(mod.Path), Mods.CodeExtension, StringComparison.OrdinalIgnoreCase) && !Mods.PackKind(Mods.Kind(mod.Path));
                if (text && listing.Size == bytes.Length + mark.Length)
                {
                    byte[] marked = new byte[bytes.Length + mark.Length];
                    Array.Copy(mark, marked, mark.Length);
                    Array.Copy(bytes, 0, marked, mark.Length, bytes.Length);
                    if (BlobSha(marked) == listing.Sha) continue;
                }
                found.Add(listing);
            }
            found.Sort(Named);
            return found;
        }

        // Of those listings, the ones really newer: each downloaded and checked, dropped unless its version beats the
        // installed copy's, as when someone's own mod shares an id. With no version either side, a different file
        // counts as newer. Kept ones hold their download.
        internal static List<ModListing> Newer(List<ModListing> candidates, List<Mod> installed, string under)
        {
            List<ModListing> newer = new List<ModListing>();
            foreach (ModListing listing in candidates)
            {
                if (!listing.SupportedGame) continue;
                Mod mine = installed.Find(mod => mod != null && mod.File != null && string.Equals(mod.File.Id, listing.Id, StringComparison.OrdinalIgnoreCase));
                string file;
                try { file = Download(listing, under); }
                catch (Exception error)
                {
                    if (!(error is ModException || error is IOException || error is UnauthorizedAccessException || error is WebException)) throw;
                    // Getting it will try again and say what went wrong.
                    newer.Add(listing);
                    continue;
                }
                int? order = Compare(Mods.VersionIn(file), mine != null ? mine.File.Version : null);
                if (order.HasValue && order.Value <= 0)
                {
                    Clean(file);
                    continue;
                }
                listing.Fetched = file;
                newer.Add(listing);
            }
            return newer;
        }

        // Which of two versions like 1.10.2 is higher, by their numbers in order, or null when either has no numbers.
        internal static int? Compare(string theirs, string mine)
        {
            MatchCollection a = Regex.Matches(theirs ?? "", @"\d+"), b = Regex.Matches(mine ?? "", @"\d+");
            if (a.Count == 0 || b.Count == 0) return null;
            for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
            {
                decimal x = i < a.Count ? decimal.Parse(a[i].Value.Length > 20 ? a[i].Value.Substring(0, 20) : a[i].Value, CultureInfo.InvariantCulture) : 0;
                decimal y = i < b.Count ? decimal.Parse(b[i].Value.Length > 20 ? b[i].Value.Substring(0, 20) : b[i].Value, CultureInfo.InvariantCulture) : 0;
                if (x != y) return x > y ? 1 : -1;
            }
            return 0;
        }

        // Deletes the downloads kept for listings that won't be used now.
        internal static void Forget(List<ModListing> listings)
        {
            if (listings == null) return;
            foreach (ModListing listing in listings)
                if (listing.Fetched != null)
                {
                    Clean(listing.Fetched);
                    listing.Fetched = null;
                }
        }

        // "Galaxy", "Galaxy and Ember", "Galaxy, Ember and 3 more".
        internal static string Names(List<ModListing> listings)
        {
            List<string> titles = listings.ConvertAll(listing => listing.Title);
            if (titles.Count <= 2) return string.Join(" and ", titles.ToArray());
            if (titles.Count == 3) return titles[0] + ", " + titles[1] + " and " + titles[2];
            return titles[0] + ", " + titles[1] + " and " + (titles.Count - 2) + " more";
        }

        // A file of a listed mod, from the release its list named, so a mod changed since cannot arrive in place of the
        // one that was listed; the latest when the list names none. Release assets sit side by side, so only the mod file
        // keeps its own name.
        internal static string FileAt(ModListing listing, string name)
        {
            ModSource from = listing.Source ?? Ours;
            return from.Tagged(listing.Tag) + (name == listing.FileName ? name : listing.Folder + "-" + name);
        }

        // The size and git hash the list gave; a copy that differs is refused.
        private static bool Matches(byte[] bytes, ModListing listing)
        {
            return bytes != null && bytes.Length == listing.Size && BlobSha(bytes) == listing.Sha;
        }

        // A download that says how much is in as it comes, for a bar; the checks swap it for a stand-in.
        internal static Func<string, long, Action<long>, byte[]> GetTold = delegate(string url, long most, Action<long> got) { return Fetch(url, most, 15000, 30000, got); };

        internal static string Download(ModListing listing, string under) { return Download(listing, under, null); }

        private static string PartDigest(byte[] data)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        // The manifest the directory pinned for a file sent in parts, checked against the file's name, size and the most it may be.
        private static PackManifest ReadManifest(string url, string file, long size, string digest, long most)
        {
            byte[] raw = Get(url + ".manifest.json", ManifestLimit);
            if (raw == null || raw.Length > ManifestLimit || PartDigest(raw) != digest)
                throw new ModException("The mod manifest did not match the directory.");
            PackManifest manifest;
            try
            {
                using (MemoryStream stream = new MemoryStream(raw))
                    manifest = (PackManifest)new DataContractJsonSerializer(typeof(PackManifest)).ReadObject(stream);
            }
            catch (SerializationException) { throw new ModException("The mod manifest could not be read."); }
            if (manifest == null || manifest.Format != 1 || manifest.File != file ||
                manifest.Size != size || size < 1 || size > most ||
                manifest.PartSize <= 0 || manifest.PartSize > LargestPart || manifest.Parts == null || manifest.Parts.Length < 2 || manifest.Parts.Length > 128 ||
                (size - 1) / manifest.PartSize + 1 != manifest.Parts.Length)
                throw new ModException("The mod manifest has an invalid file name, size or part count.");
            foreach (string hash in manifest.Parts)
                if (!PartHash.IsMatch(hash ?? "")) throw new ModException("The mod manifest has an invalid part hash.");
            return manifest;
        }

        // One part, tried three times, held to its manifest's length and hash.
        private static byte[] GetPart(string url, string file, PackManifest manifest, int i, int length, Func<string, int, byte[]> fetch)
        {
            string part = url + ".part" + (i + 1).ToString("D3", CultureInfo.InvariantCulture);
            byte[] chunk;
            for (int attempt = 0; ; attempt++)
            {
                try { chunk = fetch(part, length); break; }
                catch (WebException) { if (attempt >= 2) throw; }
                catch (IOException) { if (attempt >= 2) throw; }
            }
            if (chunk == null || chunk.Length != length || PartDigest(chunk) != manifest.Parts[i])
                throw new ModException("Part " + (i + 1) + " of " + file + " did not match the manifest.");
            return chunk;
        }

        private static byte[] JoinParts(string url, string file, long size, string digest, Action<long> got)
        {
            PackManifest manifest = ReadManifest(url, file, size, digest, Largest);
            // Only the listing supplies the address. Array order determines the numeric suffix.
            byte[] joined = new byte[(int)size];
            int offset = 0;
            for (int i = 0; i < manifest.Parts.Length; i++)
            {
                int length = Math.Min(manifest.PartSize, joined.Length - offset);
                byte[] chunk = GetPart(url, file, manifest, i, length, delegate(string part, int most)
                    { return got == null ? Get(part, most) : GetTold(part, most, delegate(long count) { got(offset + count); }); });
                Buffer.BlockCopy(chunk, 0, joined, offset, length);
                offset += length;
            }
            return joined;
        }

        // Parts written to the file as each arrives, never the whole in memory; the git hash is taken as they go and a file
        // that ends up different is deleted.
        private static void JoinPartsTo(string url, string file, long size, string digest, string sha, string into, long limit)
        {
            PackManifest manifest = ReadManifest(url, file, size, digest, limit);
            bool whole = false;
            try
            {
                using (FileStream write = new FileStream(into, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (SHA1 blob = SHA1.Create())
                {
                    byte[] head = Encoding.ASCII.GetBytes("blob " + size.ToString(CultureInfo.InvariantCulture) + "\0");
                    blob.TransformBlock(head, 0, head.Length, null, 0);
                    long offset = 0;
                    for (int i = 0; i < manifest.Parts.Length; i++)
                    {
                        int length = (int)Math.Min(manifest.PartSize, size - offset);
                        byte[] chunk = GetPart(url, file, manifest, i, length, delegate(string part, int most) { return Get(part, most); });
                        write.Write(chunk, 0, length);
                        blob.TransformBlock(chunk, 0, length, null, 0);
                        offset += length;
                    }
                    blob.TransformFinalBlock(new byte[0], 0, 0);
                    whole = offset == size && BitConverter.ToString(blob.Hash).Replace("-", "").ToLowerInvariant() == sha;
                }
            }
            finally { if (!whole) try { File.Delete(into); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            if (!whole) throw new ModException(file + " did not match the directory.");
        }

        internal static string Download(ModListing listing, string under, Action<long> got)
        {
            if (!listing.SupportedGame) throw new ModException("This game needs its native release. Refresh the Mods directory.");
            byte[] bytes = null;
            if (listing.ManifestSha != null) bytes = JoinParts(FileAt(listing, listing.FileName), listing.FileName, listing.Size, listing.ManifestSha, got);
            else bytes = got == null ? Get(FileAt(listing, listing.FileName), Largest) : GetTold(FileAt(listing, listing.FileName), Largest, got);
            if (!Matches(bytes, listing)) throw new ModException(listing.FileName + " didn't match what the directory listed, so it wasn't installed.");
            byte[] web = Extra(listing, Mods.WebZip, listing.WebSize, listing.WebSha, listing.WebManifest);
            // Stream multipart pictures and games directly into the download folder.
            bool parted = listing.ArtSha != null && listing.ArtManifest != null;
            byte[] art = parted ? null : Extra(listing, Mods.ArtZip, listing.ArtSize, listing.ArtSha, listing.ArtManifest);
            bool partedGame = listing.GameSha != null && listing.GameManifest != null;
            byte[] game = partedGame ? null : Extra(listing, Mods.GameZip, listing.GameSize, listing.GameSha, null);
            string folder = Path.Combine(under, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Path.GetFileName(listing.FileName));
            try
            {
                File.WriteAllBytes(file, bytes);
                if (web != null) File.WriteAllBytes(Path.Combine(folder, Mods.WebZip), web);
                if (art != null) File.WriteAllBytes(Path.Combine(folder, Mods.ArtZip), art);
                if (game != null) File.WriteAllBytes(Path.Combine(folder, Mods.GameZip), game);
                if (partedGame)
                    JoinPartsTo(FileAt(listing, Mods.GameZip), listing.Folder + "-" + Mods.GameZip, listing.GameSize,
                        listing.GameManifest, listing.GameSha, Path.Combine(folder, Mods.GameZip), LargestGame);
                if (parted)
                {
                    try { JoinPartsTo(FileAt(listing, Mods.ArtZip), listing.Folder + "-" + Mods.ArtZip, listing.ArtSize, listing.ArtManifest, listing.ArtSha, Path.Combine(folder, Mods.ArtZip), LargestArt); }
                    catch (ModException) { throw new ModException(listing.Title + " could not be installed because " + Mods.ArtZip + " did not match the directory."); }
                }
            }
            catch { Clean(file); throw; }
            return file;
        }

        private static byte[] Extra(ModListing listing, string name, long size, string sha, string manifest)
        {
            if (sha == null) return null;
            string url = FileAt(listing, name);
            if (size > Largest) throw new ModException(listing.Title + " could not be installed because " + name + " is too big.");
            byte[] data = manifest == null ? Get(url, size) : JoinParts(url, listing.Folder + "-" + name, size, manifest, null);
            if (data == null || data.Length != size || BlobSha(data) != sha)
                throw new ModException(listing.Title + " could not be installed because " + name + " did not match the directory.");
            return data;
        }

        internal static byte[] Preview(ModListing listing, string cache)
        {
            if (listing.PreviewSha == null) return null;
            string kept = Path.Combine(cache, listing.PreviewSha + ".png");
            try
            {
                if (File.Exists(kept))
                {
                    byte[] saved = File.ReadAllBytes(kept);
                    if (saved.Length <= LargestPreview && BlobSha(saved) == listing.PreviewSha) return saved;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            byte[] bytes = Get(FileAt(listing, "preview.png"), LargestPreview);
            if (BlobSha(bytes) != listing.PreviewSha || !IsPng(bytes)) throw new ModException(listing.Folder + "'s preview didn't match what the directory listed.");
            try
            {
                Directory.CreateDirectory(cache);
                File.WriteAllBytes(kept, bytes);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return bytes;
        }

        internal static bool IsPng(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 24) return false;
            for (int i = 0; i < PngStart.Length; i++) if (bytes[i] != PngStart[i]) return false;
            return true;
        }

        internal static long BigEndian(byte[] bytes, int at)
        {
            return ((long)bytes[at] << 24) | ((long)bytes[at + 1] << 16) | ((long)bytes[at + 2] << 8) | bytes[at + 3];
        }

#if !CROSS
        internal static Image Picture(byte[] bytes)
        {
            if (!IsPng(bytes)) return null;
            long wide = BigEndian(bytes, 16), tall = BigEndian(bytes, 20);
            if (wide < 1 || tall < 1 || wide > WidestPreview || tall > WidestPreview) return null;
            try
            {
                using (MemoryStream body = new MemoryStream(bytes))
                using (Image read = Image.FromStream(body))
                {
                    int width = Math.Min(PreviewWide, read.Width), height = Math.Max(1, (int)Math.Round(read.Height * (double)width / read.Width));
                    Bitmap small = new Bitmap(width, height);
                    using (Graphics paint = Graphics.FromImage(small))
                    {
                        paint.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        paint.DrawImage(read, 0, 0, width, height);
                    }
                    return small;
                }
            }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }
#else
        internal static Avalonia.Media.Imaging.Bitmap Picture(byte[] bytes)
        {
            if (!IsPng(bytes)) return null;
            long wide = BigEndian(bytes, 16), tall = BigEndian(bytes, 20);
            if (wide < 1 || tall < 1 || wide > WidestPreview || tall > WidestPreview) return null;
            try
            {
                using (MemoryStream body = new MemoryStream(bytes))
                    return Avalonia.Media.Imaging.Bitmap.DecodeToWidth(body, (int)Math.Min(PreviewWide, wide));
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (NotSupportedException) { return null; }
        }
#endif

        // Her directory is our latest release alone: every address is our release's, files from the release the list names;
        // a file that doesn't match is refused, a bad tag falls back to the latest, the release down shows the kept list.
#if CHECKS
        private static void MultipartCheck(string under, string at, List<string> checks)
        {
            Func<string, long, byte[]> before = Get;
            Func<string, long, Action<long>, byte[]> told = GetTold;
            try
            {
                byte[] full = { 1, 2, 3, 4, 5 }, first = { 1, 2, 3 }, second = { 4, 5 };
                string file = "test.neon-skin";
                string body = "{\"format\":1,\"file\":\"test.neon-skin\",\"size\":5,\"partSize\":3,\"parts\":[\"" + PartDigest(first) + "\",\"" + PartDigest(second) + "\"]}";
                byte[] manifest = Encoding.UTF8.GetBytes(body);
                string tree = "{\"tag\":\"v9.9.1\",\"tree\":[{\"type\":\"multipart\",\"path\":\"mods/test/test.neon-skin\",\"size\":5,\"sha\":\"" + BlobSha(full) + "\",\"manifest\":\"" + PartDigest(manifest) + "\"}]}";
                ModListing item = Parse(Encoding.UTF8.GetBytes(tree))[0];
                if (Parse(Encoding.UTF8.GetBytes(tree.Replace("v9.9.1", "../"))).Count != 0) throw new Exception("Unpinned parts accepted");
                int firstCalls = 0, lastCalls = 0;
                bool missing = false;
                Get = delegate(string url, long most)
                {
                    if (url == at + file + ".manifest.json" && most == ManifestLimit) return manifest;
                    if (url == at + file + ".part001" && most == 3) { firstCalls++; return first; }
                    if (url != at + file + ".part002" || most != 2) throw new Exception("Unexpected part address or size");
                    if (++lastCalls == 1 || missing) throw new WebException("missing");
                    return second;
                };
                GetTold = delegate(string url, long most, Action<long> progress)
                {
                    byte[] part = Get(url, most);
                    progress(part.Length);
                    return part;
                };
                long seen = 0;
                string path = Download(item, under, delegate(long position) { seen = position; });
                if (seen != 5 || firstCalls != 1 || lastCalls != 2 || !Matches(File.ReadAllBytes(path), item))
                    throw new Exception("Multipart progress, retry or reconstruction failed");
                Clean(path);
                for (int test = 0; test < 6; test++)
                {
                    item = Parse(Encoding.UTF8.GetBytes(tree))[0];
                    missing = test == 0;
                    second = test == 1 ? new byte[] { 4, 6 } : new byte[] { 4, 5 };
                    manifest = Encoding.UTF8.GetBytes(test == 2 ? body.Replace("test.neon-skin", "../x") : body);
                    if (test == 2) item.ManifestSha = PartDigest(manifest);
                    if (test == 3) item.Sha = new string('0', 40);
                    if (test == 4) manifest = new byte[ManifestLimit + 1];
                    if (test == 5) manifest[2] ^= 1;
                    try { Download(item, under); throw new Exception("Bad multipart download accepted " + test); }
                    catch (ModException) { if (missing) throw; }
                    catch (WebException) { if (!missing || lastCalls != 5) throw; }
                }
                checks.Add("PASS multipart mods reassemble in order, retry one failed part and refuse missing, changed, unpinned or oversized data");
            }
            finally { Get = before; GetTold = told; }
        }

        // A mod's pictures in parts: listed past the usual limit only when parted, written to the file part by part, and
        // refused, with nothing left behind, when a part or the whole differs or a part is too large.
        private static void PartedArtCheck(string under, string at, List<string> checks)
        {
            Func<string, long, byte[]> before = Get;
            try
            {
                byte[] mod = Encoding.UTF8.GetBytes("// id: pics\n"), art = { 9, 8, 7, 6, 5, 4, 3 };
                byte[][] parts = { new byte[] { 9, 8, 7 }, new byte[] { 6, 5, 4 }, new byte[] { 3 } };
                string body = "{\"format\":1,\"file\":\"pics-art.zip\",\"size\":7,\"partSize\":3,\"parts\":[\"" + PartDigest(parts[0]) + "\",\"" + PartDigest(parts[1]) + "\",\"" + PartDigest(parts[2]) + "\"]}";
                byte[] manifest = Encoding.UTF8.GetBytes(body);
                Func<string, long, string, string> tree = delegate(string kind, long size, string sha)
                {
                    return "{\"tag\":\"v9.9.1\",\"tree\":[{\"type\":\"blob\",\"path\":\"mods/pics/pics.neon-code\",\"size\":" + mod.Length + ",\"sha\":\"" + BlobSha(mod) + "\"},"
                        + "{\"type\":\"" + kind + "\",\"path\":\"mods/pics/art.zip\",\"size\":" + size.ToString(CultureInfo.InvariantCulture) + ",\"sha\":\"" + sha + "\""
                        + (kind == "multipart" ? ",\"manifest\":\"" + PartDigest(manifest) + "\"" : "") + "}]}";
                };
                Func<string, long, string, int> listed = delegate(string kind, long size, string sha) { return Parse(Encoding.UTF8.GetBytes(tree(kind, size, sha))).Count; };
                if (listed("multipart", Largest + 1, BlobSha(art)) != 1 || listed("multipart", LargestArt + 1, BlobSha(art)) != 0 || listed("blob", Largest + 1, BlobSha(art)) != 0)
                    throw new Exception("Pictures in parts weren't held to their own limit, or whole pictures were let past the usual one");
                int fetched = 0;
                Get = delegate(string url, long most)
                {
                    if (url == at + "pics.neon-code") return mod;
                    if (url == at + "pics-art.zip.manifest.json" && most == ManifestLimit) return manifest;
                    for (int i = 0; i < parts.Length; i++)
                        if (url == at + "pics-art.zip.part" + (i + 1).ToString("D3", CultureInfo.InvariantCulture) && most == parts[i].Length) { fetched++; return parts[i]; }
                    throw new Exception("Unexpected address or size " + url + " " + most);
                };
                ModListing item = Parse(Encoding.UTF8.GetBytes(tree("multipart", art.Length, BlobSha(art))))[0];
                string path = Download(item, under);
                byte[] laid = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path), Mods.ArtZip));
                if (fetched != 3 || BlobSha(laid) != BlobSha(art)) throw new Exception("Pictures in parts weren't joined on disk in order");
                Clean(path);
                int folders = Directory.GetDirectories(under).Length;
                for (int test = 0; test < 3; test++)
                {
                    item = Parse(Encoding.UTF8.GetBytes(tree("multipart", art.Length, BlobSha(art))))[0];
                    parts[1] = test == 0 ? new byte[] { 6, 5, 0 } : new byte[] { 6, 5, 4 };
                    if (test == 1) item.ArtSha = new string('0', 40);
                    if (test == 2)
                    {
                        long large = 2L * LargestPart + 2;
                        manifest = Encoding.UTF8.GetBytes("{\"format\":1,\"file\":\"pics-art.zip\",\"size\":" + large + ",\"partSize\":" + (LargestPart + 1) + ",\"parts\":[\"" + PartDigest(parts[0]) + "\",\"" + PartDigest(parts[1]) + "\"]}");
                        item = Parse(Encoding.UTF8.GetBytes(tree("multipart", large, BlobSha(art))))[0];
                        fetched = 0;
                    }
                    try { Download(item, under); throw new Exception("Bad pictures in parts accepted " + test); }
                    catch (ModException) { }
                    if (test == 2 && fetched != 0) throw new Exception("A part over the part limit was fetched");
                    if (Directory.GetDirectories(under).Length != folders) throw new Exception("A refused download left files behind " + test);
                }
                checks.Add("PASS a mod's pictures in parts are listed past the usual limit, joined on disk part by part and refused whole, leaving nothing, when a part, the whole or the part size is wrong");
            }
            finally { Get = before; }
        }

        private static void NativeGamesCheck(List<string> checks, string under)
        {
            Func<string,string> entry = path => "{\"path\":\"mods/" + path +
                "\",\"type\":\"blob\",\"size\":8,\"sha\":\"" + new string('a', 40) + "\"}";
            Func<string,string,string> pair = (id, zip) => entry(id + "/" + id + ".neon-code") + "," + entry(id + "/" + zip);
            Func<string,List<ModListing>> read = rows => Parse(Encoding.UTF8.GetBytes("{\"tag\":\"v1.9\",\"tree\":[" + rows + "]}"));
            string game = pair("block-placer", "game.zip");
            string old = pair("block-placer", "web.zip");
            List<ModListing> native = read(game + "," + pair("neoni", "art.zip"));
            if (native.Count != 2 || !native.Exists(r => r.Id == "block-placer" && r.GameSize == 8) ||
                !native.Exists(r => r.Id == "neoni" && r.ArtSize == 8))
                throw new Exception("Native game listings were lost");
            if (read(old + "," + pair("neoni", "web.zip") + "," + pair("neon-town", "web.zip") +
                     "," + pair("neoni-town", "web.zip") + "," + pair("neoni-dive", "web.zip")).Count != 0 ||
                read(game + "," + entry("block-placer/web.zip")).Count != 0 ||
                read(pair("neoni-town", "game.zip") + "," + entry("neoni-dive/neoni-dive.neon-code")).Count != 0 ||
                read(pair("neoni-world", "game.zip")).Count != 1 ||
                read(entry("block-placer/block-placer.neon-code")).Count != 0 ||
                read(pair("ordinary", "web.zip")).Count != 1)
                throw new Exception("Unexpected game or web listing");
            ModListing stale = new ModListing { Folder="block-placer", FileName="block-placer.neon-code", WebSize=8 };
            if (Newer(new List<ModListing> { stale }, new List<Mod>(), under).Count != 0)
                throw new Exception("Stale game offered as update");
            try { Download(stale, under); throw new Exception("Downloaded the browser game"); }
            catch (ModException) { }
            checks.Add("PASS native BlockPlacer and Neoni only; old, missing and mixed game packages refused, ordinary page mods kept");
        }

        internal static void SourcesCheck(List<string> checks, string folder)
        {
            Func<string, long, byte[]> getWas = Get;
            string keptWas = KeptFolder;
            List<string> asked = new List<string>();
            List<string> wrong = new List<string>();
            byte[] mod = Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"shared\",\"name\":\"Shared\"}");
            string sha = BlobSha(mod);
            string tag = "v9.9.1";
            Func<string, string> tree = delegate(string named)
            {
                return "{\"tag\":\"" + named + "\",\"tree\":[{\"path\":\"mods/shared/shared.capri-mod\",\"type\":\"blob\",\"sha\":\"" + sha + "\",\"size\":" + mod.Length + "}"
                    + ",{\"path\":\"mods/shared/preview.png\",\"type\":\"blob\",\"sha\":\"" + sha + "\",\"size\":10}"
                    + ",{\"path\":\"mods/other/other.capri-mod\",\"type\":\"blob\",\"sha\":\"" + new string('a', 40) + "\",\"size\":10}]}";
            };
            string served = tree(tag);
            bool down = false, bent = false;
            try
            {
                KeptFolder = Path.Combine(folder, "kept-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                ModSource[] sources = Sources();
                if (sources.Length != 1 || sources[0] != Ours || Ours.Page != "https://github.com/" + ModsRepo) wrong.Add("her directory isn't our mods repository alone");
                Get = delegate(string url, long most)
                {
                    lock (asked) asked.Add(url);
                    if (down) throw new WebException("stand-in");
                    if (url == Ours.Latest + "mods-tree.json") return Encoding.UTF8.GetBytes(served);
                    if (url.EndsWith("/mods-index.json", StringComparison.Ordinal)) return Encoding.UTF8.GetBytes("{\"format\":1,\"mods\":[{\"folder\":\"shared\",\"file\":\"shared.capri-mod\",\"name\":\"Shared Name\"}]}");
                    if (url.EndsWith("/shared.capri-mod", StringComparison.Ordinal)) return bent ? Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"shared\",\"name\":\"Bent\"}") : mod;
                    throw new WebException("stand-in");
                };
                NativeGamesCheck(checks, folder);
                if (asked.Count != 0) throw new Exception("Stale game made a network request");
                string trouble;
                List<ModListing> found = Browse(out trouble);
                ModListing shared = found.Find(one => one.Folder == "shared");
                if (found.Count != 2 || trouble != null || shared == null || shared.Tag != tag || shared.Title != "Shared Name" || shared.PreviewSha != sha)
                    wrong.Add("the release's list read wrong: " + found.Count + " listed, tag " + (shared == null ? "none" : shared.Tag) + ", trouble " + trouble);
                string at = Ours.Page + "/releases/download/" + tag + "/";
                if (shared != null && (FileAt(shared, shared.FileName) != at + "shared.capri-mod" || FileAt(shared, "preview.png") != at + "shared-preview.png"))
                    wrong.Add("a file's address isn't its release's asset: " + FileAt(shared, shared.FileName));
                lock (asked)
                    if (!asked.Contains(at + "mods-index.json")) wrong.Add("the names weren't read from the list's own release");
                string under = Path.Combine(folder, "release-downloads");
                MultipartCheck(under, at, checks);
                PartedArtCheck(under, at, checks);
                if (shared != null)
                {
                    string got = Download(shared, under);
                    if (BlobSha(File.ReadAllBytes(got)) != sha) wrong.Add("a matching download came out different");
                    Clean(got);
                    bent = true;
                    int before;
                    lock (asked) before = asked.Count;
                    bool refused = false;
                    try { Download(shared, under); }
                    catch (ModException) { refused = true; }
                    bent = false;
                    lock (asked) if (!refused || asked.Count != before + 1) wrong.Add("a file that didn't match was kept, or another place was tried");
                }
                served = tree("../../evil");
                List<ModListing> untagged = Browse(out trouble);
                ModListing loose = untagged.Find(one => one.Folder == "shared");
                if (loose == null || loose.Tag != null || !FileAt(loose, loose.FileName).StartsWith(Ours.Latest, StringComparison.Ordinal)) wrong.Add("a bad tag wasn't dropped for the latest release");
                served = tree(tag);
                down = true;
                List<ModListing> kept = Browse(out trouble);
                if (kept.Count != 2 || trouble == null || trouble.IndexOf("Showing the list from", StringComparison.Ordinal) < 0) wrong.Add("the release down didn't show the list kept: " + trouble);
                try { Directory.Delete(KeptFolder, true); } catch (IOException) { }
                bool nothing = false;
                try { Browse(out trouble); }
                catch (ModException) { nothing = true; }
                down = false;
                if (!nothing) wrong.Add("the release down with nothing kept still listed something");
                lock (asked)
                    foreach (string url in asked)
                        if (!url.StartsWith(Ours.Page + "/releases/", StringComparison.Ordinal)) { wrong.Add("it asked " + url); break; }
                if (wrong.Count > 0) throw new Exception("Her mods directory went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS her mods directory is our latest release alone: the list, its names and each file come from our release's addresses, the files from the release the list names; a file that doesn't match is refused with nowhere else tried, a bad tag falls back to the latest, and the release down shows the list kept, or nothing");
            }
            finally
            {
                Get = getWas;
                KeptFolder = keptWas;
            }
        }
#endif

        internal static string PublishSteps(Mod mod)
        {
            string file = Path.GetFileName(mod.Path);
            return "1. Press Show my mod file and zip " + file + ", with a preview.png around 16:9 if you have one.\n\n"
                + "2. Press Send it and fill in the form on " + PublishOwner + "/" + PublishRepo + ". You'll need a free GitHub account.\n\n"
                + "3. Drop the zip into the form and send it.\n\n"
                + "4. It's checked before it goes in the mods directory, and nothing goes in without our yes. She flags what she "
                + "catches when a mod is installed or run."
                + (mod.Code ? "\n\nThis is a code mod, so DesktopNeon will ask people before running it." : "");
        }

        internal static string BlobSha(byte[] bytes)
        {
            byte[] head = Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0");
            using (SHA1 sha = SHA1.Create())
            {
                sha.TransformBlock(head, 0, head.Length, null, 0);
                sha.TransformFinalBlock(bytes, 0, bytes.Length);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private static byte[] Fetch(string url, long most, int wait, int readWait) { return Fetch(url, most, wait, readWait, null); }

        private static byte[] Fetch(string url, long most, int wait, int readWait, Action<long> got)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            HttpWebRequest request = NetPolicy.Open(NetPolicy.Mods, url);
            request.UserAgent = DesktopNeon.Anon.Agent;
            request.Accept = "application/octet-stream";
            request.Timeout = wait;
            request.ReadWriteTimeout = readWait;
            using (WebResponse response = request.GetResponse())
            using (Stream body = response.GetResponseStream())
            using (MemoryStream kept = new MemoryStream())
            {
                byte[] chunk = new byte[81920];
                int read;
                while ((read = body.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (kept.Length + read > most) throw new ModException("That's too big to come from the mods directory.");
                    kept.Write(chunk, 0, read);
                    if (got != null) got(kept.Length);
                }
                return kept.ToArray();
            }
        }

        internal static void Clean(string file)
        {
            try { Directory.Delete(Path.GetDirectoryName(file), true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
