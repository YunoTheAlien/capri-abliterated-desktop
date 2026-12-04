using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // OpenSCAD for a mod's 3D models: fetched only when someone switches it on, from its own site, its
    // size and sha256 checked, unpacked into her folder; a model made from a script with no window.
    internal static class Modeler
    {
        internal const string Url = "https://files.openscad.org/OpenSCAD-2021.01-x86-64.zip";
        internal const long Size = 21884613;
        internal const string Sha256 = "fb0caabf5bbc89f8f2f80c10b79ae64d697aaff6efd58b2756f5d6270edb7ba7";
        // Its longest run; a check shortens it.
        internal static int MostSeconds = 120;
        private static readonly object gate = new object();
        private static bool getting;

        // Where it lives; the checks point it elsewhere.
        internal static string Folder = Path.Combine(Logs.DataOf(Brain.LogPath), "OpenSCAD");

        private static string Program { get { return Path.Combine(Folder, "openscad-2021.01", "openscad.com"); } }

        internal static bool Ready { get { return File.Exists(Program); } }

        // Fetched and laid once; null when ready, else why not.
        internal static string Get()
        {
            lock (gate)
            {
                if (Ready) return null;
                if (getting) return "OpenSCAD is already on its way.";
                getting = true;
            }
            string zip = Path.Combine(Folder, "openscad.zip");
            try
            {
                Directory.CreateDirectory(Folder);
                Engine.Fetch(Url, zip, Size, Sha256, "OpenSCAD", delegate { }, delegate { return false; });
                return Lay(zip);
            }
            catch (Exception error) { Brain.Log("openscad", -1, "OpenSCAD couldn't be fetched: " + error.Message); return "OpenSCAD couldn't be fetched: " + error.Message; }
            finally
            {
                lock (gate) getting = false;
                try { if (File.Exists(zip)) File.Delete(zip); } catch (IOException) { }
            }
        }

        // The zip unpacked into her folder, each entry kept inside it; its hash checked again first.
        internal static string Lay(string zip)
        {
            if (!string.Equals(Engine.Hash(zip), Sha256, StringComparison.OrdinalIgnoreCase)) return "OpenSCAD's download didn't match its checksum.";
            string root = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar;
            using (ZipArchive read = ZipFile.OpenRead(zip))
                foreach (ZipArchiveEntry entry in read.Entries)
                {
                    string to = Path.GetFullPath(Path.Combine(Folder, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (entry.Name.Length == 0) { Directory.CreateDirectory(to); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    entry.ExtractToFile(to, true);
                }
            Brain.Log("openscad", -1, "OpenSCAD 2021.01 laid in " + Folder + ".");
            return Ready ? null : "OpenSCAD's zip had no openscad.com.";
        }

        private static readonly Regex Named = new Regex("[^a-z0-9-]+");

        // A model from a script, in a folder of the mod's: its .scad, .stl and picture under the name; the .stl's path, or
        // null with the reason in why.
        internal static string Make(string script, string name, string into, out string why)
        {
            why = null;
            if (!Ready) { why = "OpenSCAD isn't switched on."; return null; }
            string reaching = Reaching(script);
            if (reaching != null) { why = "A script can't read files (" + reaching + "), so it wasn't made."; return null; }
            string safe = Named.Replace((name ?? "").ToLowerInvariant(), "-").Trim('-');
            if (safe.Length == 0) safe = "model";
            if (safe.Length > 60) safe = safe.Substring(0, 60);
            Directory.CreateDirectory(into);
            string scad = Path.Combine(into, safe + ".scad"), stl = Path.Combine(into, safe + ".stl"), png = Path.Combine(into, safe + ".png");
            File.WriteAllText(scad, script ?? "");
            why = Run("-o \"" + stl + "\" \"" + scad + "\"") ?? Run("-o \"" + png + "\" --render --autocenter --viewall --imgsize=512,512 \"" + scad + "\"");
            if (why != null) return null;
            if (!File.Exists(stl) || new FileInfo(stl).Length == 0) { why = "OpenSCAD made no model from that script."; return null; }
            return stl;
        }

        // OpenSCAD reads files through import, surface, include, use and old DXF calls, and a picture of one could go online.
        // Read as written and again without comments, so none hides a call; a quoted path counts too.
        private static readonly Regex Reaches = new Regex(@"\b(import\w*|surface|dxf_dim|dxf_cross)\s*\(|\b(include|use)\s*<|""[^""]*([/\\:]|\.[A-Za-z0-9]{2,4}\b)[^""]*""", RegexOptions.IgnoreCase);

        internal static string Reaching(string script)
        {
            string read = script ?? "";
            Match found = Reaches.Match(read);
            if (!found.Success) found = Reaches.Match(Regex.Replace(read, @"/\*.*?\*/|//[^\n]*", " ", RegexOptions.Singleline));
            return found.Success ? found.Value.Trim() : null;
        }

        private static void EndTree(Process run)
        {
            try
            {
                ProcessStartInfo end = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + run.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true };
                using (Process ending = Process.Start(end)) ending.WaitForExit(10000);
            }
            catch (Exception error) { Brain.Log("models", -1, "OpenSCAD's run couldn't be ended whole: " + error.Message); }
            try { if (!run.HasExited) run.Kill(); } catch (InvalidOperationException) { }
        }

        // Her OpenSCAD's own processes still running, by where they run from.
        internal static int Running()
        {
            int found = 0;
            string home = Path.GetFullPath(Folder);
            foreach (Process one in Process.GetProcessesByName("openscad"))
                using (one)
                    try { if (one.MainModule.FileName.StartsWith(home, StringComparison.OrdinalIgnoreCase)) found++; }
                    catch (Exception) { }
            return found;
        }

        // A model's pieces, size and base from its .stl (text or binary), as words; null when it can't be read. Pieces are
        // the parts that share no corner with each other; it stands when its lowest point is within half a millimetre of 0.
        internal static string Look(string stl)
        {
            List<float[]> corners = new List<float[]>();
            byte[] bytes = File.ReadAllBytes(stl);
            string head = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 512));
            if (head.TrimStart().StartsWith("solid", StringComparison.Ordinal) && head.Contains("facet"))
            {
                foreach (Match one in Regex.Matches(System.Text.Encoding.ASCII.GetString(bytes), @"vertex\s+(\S+)\s+(\S+)\s+(\S+)"))
                    corners.Add(new[] { Number(one.Groups[1].Value), Number(one.Groups[2].Value), Number(one.Groups[3].Value) });
            }
            else if (bytes.Length >= 84)
            {
                long count = BitConverter.ToUInt32(bytes, 80);
                if (84 + count * 50 > bytes.Length) return null;
                for (long t = 0; t < count; t++)
                    for (int v = 0; v < 3; v++)
                    {
                        int at = (int)(84 + t * 50 + 12 + v * 12);
                        corners.Add(new[] { BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8) });
                    }
            }
            if (corners.Count < 3 || corners.Count % 3 != 0) return null;
            // Corners joined through the triangles they share.
            Dictionary<string, int> named = new Dictionary<string, int>();
            int[] root = new int[corners.Count];
            Func<int, int> find = null;
            find = delegate(int i) { while (root[i] != i) { root[i] = root[root[i]]; i = root[i]; } return i; };
            float[] low = { float.MaxValue, float.MaxValue, float.MaxValue }, high = { float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < corners.Count; i++)
            {
                // Written the same on every PC: with a comma for the decimal point, 1.5,2 and 1,5.2 read alike.
                string key = string.Join("|", Array.ConvertAll(corners[i], at => Math.Round(at, 3).ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                int was;
                root[i] = i;
                if (named.TryGetValue(key, out was)) root[find(i)] = find(was); else named[key] = i;
                if (i % 3 == 2) { root[find(i - 2)] = find(i); root[find(i - 1)] = find(i); }
                for (int a = 0; a < 3; a++) { low[a] = Math.Min(low[a], corners[i][a]); high[a] = Math.Max(high[a], corners[i][a]); }
            }
            HashSet<int> pieces = new HashSet<int>();
            for (int i = 0; i < corners.Count; i++) pieces.Add(find(i));
            Func<float, string> mm = delegate(float value) { return Math.Round(value).ToString(System.Globalization.CultureInfo.InvariantCulture); };
            string size = mm(high[0] - low[0]) + " x " + mm(high[1] - low[1]) + " x " + mm(high[2] - low[2]) + " mm";
            string stands = Math.Abs(low[2]) <= 0.5 ? "standing on its base" : low[2] > 0 ? "floating " + mm(low[2]) + " mm above its base" : "reaching " + mm(-low[2]) + " mm below its base";
            return (pieces.Count == 1 ? "1 piece" : pieces.Count + " separate pieces") + ", " + size + ", " + stands;
        }

        private static float Number(string text)
        {
            float value;
            return float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        // OpenSCAD run once with no window, ended if it runs past its time; null when it went well.
        private static string Run(string arguments)
        {
            ProcessStartInfo start = new ProcessStartInfo(Program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = Folder };
            using (Process run = Process.Start(start))
            {
                // OpenSCAD says its errors on its output as well as its error stream.
                System.Threading.Tasks.Task<string> output = run.StandardOutput.ReadToEndAsync(), errors = run.StandardError.ReadToEndAsync();
                if (!run.WaitForExit(MostSeconds * 1000))
                {
                    // openscad.com is a console wrapper for openscad.exe: the whole tree is ended, not only the wrapper.
                    EndTree(run);
                    return "OpenSCAD ran past " + MostSeconds + " seconds.";
                }
                if (run.ExitCode == 0) return null;
                string[] lines = (output.Result + "\n" + errors.Result).Replace("\r\n", "\n").Split('\n');
                string last = Array.Find(lines, one => one.StartsWith("ERROR", StringComparison.Ordinal)) ?? Array.FindLast(lines, one => one.Trim().Length > 0) ?? "";
                return "OpenSCAD stopped: " + (last.Length > 200 ? last.Substring(0, 200) : last);
            }
        }
    }

    internal sealed partial class Companion
    {
        private sealed partial class ModHost : ICapriModels
        {
            ICapriModels ICapriHost.Models { get { Need("models"); return this; } }

            bool ICapriModels.Ready { get { return Modeler.Ready; } }

            private string modelWhy;

            string ICapriModels.Why { get { return modelWhy; } }

            string ICapriModels.Look(string stl)
            {
                if (string.IsNullOrWhiteSpace(stl) || stl.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
                string kept = Path.GetFullPath(Path.Combine(Folder, "models")), asked = Path.GetFullPath(stl);
                // Only the mod's own models are read.
                if (!asked.StartsWith(kept + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(asked)) return null;
                try { return Modeler.Look(asked); }
                catch (Exception error) { Brain.Log("mod " + id, -1, "A model couldn't be read: " + error.Message); return null; }
            }

            void ICapriModels.Get(Action<string> done)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    // A check run never fetches it: its checks lay it from a copy beside the source.
                    string why = capri.Testing ? "A check run doesn't fetch OpenSCAD." : Modeler.Get();
                    capri.Post(delegate
                    {
                        if (over || done == null) return;
                        try { done(why); }
                        catch (Exception error) { Failed(error); }
                    });
                });
            }

            void ICapriModels.Make(string script, string name, Action<string, Image> made)
            {
                string into = Path.Combine(Folder, "models");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string why = null, stl = null;
                    Image picture = null;
                    try
                    {
                        stl = Modeler.Make(script, name, into, out why);
                        string png = stl == null ? null : Path.ChangeExtension(stl, ".png");
                        if (png != null && File.Exists(png)) using (Image read = Image.FromFile(png)) picture = new Bitmap(read);
                    }
                    catch (Exception error) { why = error.Message; }
                    if (why != null) Brain.Log("mod " + id, -1, "A model wasn't made: " + why);
                    capri.Post(delegate
                    {
                        modelWhy = why;
                        if (over || made == null) { if (picture != null) picture.Dispose(); return; }
                        try { made(stl, picture); }
                        catch (Exception error) { Failed(error); }
                    });
                });
            }
        }

#if CHECKS
        // OpenSCAD laid from a copy beside the source (its hash checked), a script made into a model and its picture with
        // no window, and a script it can't read refused with its reason.
        private void SmokeModels(List<string> checks, string output)
        {
            string kept = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)), "..", "_tools", "dl", "openscad-2021.01", "openscad.zip");
            if (!File.Exists(kept)) { checks.Add("LIMIT OpenSCAD: no copy of its zip in _tools here, so nothing was laid or made"); return; }
            string was = Modeler.Folder;
            try
            {
                Modeler.Folder = Path.Combine(output, "openscad");
                string laid = Modeler.Lay(kept);
                if (laid != null) throw new Exception("OpenSCAD wasn't laid: " + laid);
                string why, into = Path.Combine(output, "models");
                string stl = Modeler.Make("difference() { cylinder(h = 30, r = 18); translate([0, 0, 3]) cylinder(h = 30, r = 15); }", "Test cup", into, out why);
                if (stl == null || !File.Exists(Path.ChangeExtension(stl, ".png"))) throw new Exception("OpenSCAD made no model and picture: " + why);
                string bad = Modeler.Make("cylinder(h = 30 r = 18);", "Broken", into, out why);
                if (bad != null || why == null) throw new Exception("A script OpenSCAD can't read wasn't refused.");
                // A script reaching for files is refused before OpenSCAD runs, each way it can.
                foreach (string reaching in new[] { "import(\"C:/Users/someone/part.stl\");", "surface(file = \"C:/Users/someone/Pictures/me.png\");", "include <C:/x/lib.scad>\ncube(5);",
                    "use <lib.scad>\ncube(5);", "dxf_dim(file = \"plan.dxf\", name = \"a\");", "// just a comment\nsurface(file=\"C://Users/someone/me.png\");", "echo(\"../../secret.txt\");\ncube(5);",
                    "import/* x */(str(97));", "surface//\n(file = str(47));", "include/**/<lib.scad>\ncube(5);" })
                {
                    string refused = Modeler.Make(reaching, "Reaching", into, out why);
                    if (refused != null || why == null || !why.StartsWith("A script can't read files", StringComparison.Ordinal)) throw new Exception("A script reaching for files wasn't refused: " + reaching + " / " + (why ?? "made"));
                }
                if (File.Exists(Path.Combine(into, "reaching.scad"))) throw new Exception("A refused script was still written down.");
                // Past its time a run is ended whole: the wrapper and the openscad.exe it started.
                int mostWas = Modeler.MostSeconds;
                string slow;
                try
                {
                    Modeler.MostSeconds = 3;
                    Modeler.Make("$fn = 160;\nminkowski() { sphere(r = 20); rotate([30, 30, 0]) cube(15); }\n", "Slow", into, out slow);
                }
                finally { Modeler.MostSeconds = mostWas; }
                System.Threading.Thread.Sleep(1500);
                int left = Modeler.Running();
                if (slow == null || !slow.StartsWith("OpenSCAD ran past", StringComparison.Ordinal) || left != 0) throw new Exception("A run past its time wasn't ended whole: " + (slow ?? "it finished") + ", " + left + " of hers still running.");
                // Read back from the .stl: the cup is one piece on its base; a ball apart from a block is two, one floating.
                string cup = Modeler.Look(stl), apart = Modeler.Look(Modeler.Make("cube(10); translate([30, 0, 5]) sphere(r = 4);", "Apart", into, out why) ?? stl);
                if (cup != "1 piece, 36 x 36 x 30 mm, standing on its base" || apart == null || !apart.StartsWith("2 separate pieces", StringComparison.Ordinal))
                    throw new Exception("A model wasn't read right from its .stl: " + cup + " / " + apart);
                checks.Add("PASS OpenSCAD for a mod's models: laid from its zip with its hash checked, a script made into a model (" + new FileInfo(stl).Length / 1024 + " KB .stl) and its picture with no window, read back as \"" + Modeler.Look(stl) + "\", two apart read as two, a broken script refused, a script reaching for files (import, surface, include, use, DXF, a quoted path, past a comment) refused before it runs, and one past its time ended with every process it started");
            }
            finally { Modeler.Folder = was; }
        }
#endif
    }
}
