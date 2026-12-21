using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // PackDesktopNeon replaces groups of resources with indexes named for the SHA-256 of each resource DLL.
    // Ordinary builds have no indexes and continue to use their embedded resources.
    internal sealed class OwnFiles
    {
        internal static readonly OwnFiles Both = new OwnFiles();
        private static readonly Assembly[] From = Find();
        private readonly Dictionary<string, Assembly> assets = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        private const long Limit = 45000000;

        internal static bool AssetName(string name)
        {
            return name != null && Regex.IsMatch(name, @"\ADesktopNeonAssets-[0-9a-f]{64}\.dll\z");
        }

        private static bool Verified(Stream file, string name)
        {
            if (file.Length == 0 || file.Length > Limit) return false;
            using (SHA256 sha = SHA256.Create())
                return name == "DesktopNeonAssets-" + BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant() + ".dll";
        }

        // A new release may share a DLL with the running version. Never replace a good copy.
        internal static string Acquire(string name, string home, string cache, Updater reader, string url)
        {
            if (!AssetName(name)) throw new InvalidDataException("Invalid resource file name.");
            string beside = Path.Combine(home, name), path = Path.Combine(cache, name);
            foreach (string candidate in new[] { beside, path })
                if (File.Exists(candidate))
                    using (FileStream existing = File.OpenRead(candidate))
                        if (Verified(existing, name)) return candidate;
            if (reader == null) throw new FileNotFoundException("Missing or damaged DesktopNeon resources. Restore " + name);
            Directory.CreateDirectory(cache);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                using (FileStream output = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    reader.Copy(url, output, Limit, -1);
                    output.Position = 0;
                    if (!Verified(output, name)) throw new InvalidDataException("Resource checksum mismatch for " + name);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return path;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // Older updaters and the two-file setup ZIP only carry the core. Fetch exactly the files it names,
        // from its own tag. The per-user cache also works when the program lives in Program Files.
        internal void PrepareAssets(string data, bool offline)
        {
            Assembly core = typeof(OwnFiles).Assembly;
            string home = Path.GetDirectoryName(core.Location);
            offline = offline || core.GetManifestResourceInfo("DesktopNeonAssets.offline") != null;
            foreach (string name in core.GetManifestResourceNames())
            {
                if (!AssetName(name)) continue;
                Updater reader = new Updater(data, core.Location, false);
                string url = "https://github.com/" + Updater.Repo + "/releases/download/v" + Companion.Built + "/" + name;
                string path = Acquire(name, home, reader.Folder, offline || reader.Package() != null ? null : reader, url);
                // Reflection-only assemblies can supply data but cannot execute any code.
                Assembly part = Assembly.ReflectionOnlyLoadFrom(path);
                using (StreamReader index = new StreamReader(core.GetManifestResourceStream(name)))
                {
                    string resource;
                    while ((resource = index.ReadLine()) != null) assets.Add(resource, part);
                }
            }
        }

        internal static void CopyAssets(string destination)
        {
            Assembly core = typeof(OwnFiles).Assembly;
            foreach (string name in core.GetManifestResourceNames())
            {
                if (!AssetName(name)) continue;
                string source = Path.Combine(Path.GetDirectoryName(core.Location), name), target = Path.Combine(destination, name);
                if (!File.Exists(source))
                {
                    if (core.GetManifestResourceInfo("DesktopNeonAssets.offline") != null)
                        throw new FileNotFoundException("Missing local resource DLL " + name);
                    continue;
                }
                if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(target))
                    using (FileStream existing = File.OpenRead(target))
                        if (Verified(existing, name)) continue;
                using (FileStream file = File.OpenRead(source))
                {
                    if (!Verified(file, name)) throw new InvalidDataException("Resource checksum mismatch for " + name);
                    string temp = target + "." + Guid.NewGuid().ToString("N") + ".new";
                    try
                    {
                        file.Position = 0;
                        using (FileStream output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) file.CopyTo(output);
                        if (File.Exists(target)) File.Replace(temp, target, null);
                        else File.Move(temp, target);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
            }
        }

        private static Assembly[] Find()
        {
            Assembly core = typeof(OwnFiles).Assembly, entry = Assembly.GetEntryAssembly();
            return entry == null || entry == core ? new[] { core } : new[] { core, entry };
        }

        internal Stream GetManifestResourceStream(string name)
        {
            Assembly part;
            if (assets.TryGetValue(name, out part)) return part.GetManifestResourceStream(name);
            foreach (Assembly one in From)
            {
                Stream found = one.GetManifestResourceStream(name);
                if (found != null) return found;
            }
            return null;
        }

        internal ManifestResourceInfo GetManifestResourceInfo(string name)
        {
            Assembly part;
            if (assets.TryGetValue(name, out part)) return part.GetManifestResourceInfo(name);
            foreach (Assembly one in From)
            {
                ManifestResourceInfo found = one.GetManifestResourceInfo(name);
                if (found != null) return found;
            }
            return null;
        }

        internal string[] GetManifestResourceNames()
        {
            List<string> all = new List<string>();
            foreach (Assembly one in From) all.AddRange(one.GetManifestResourceNames());
            all.AddRange(assets.Keys);
            return all.ToArray();
        }
    }
}
