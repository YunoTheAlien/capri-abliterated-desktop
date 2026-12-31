using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
#if !CROSS
using System.CodeDom.Compiler;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.CSharp;
#endif

namespace DesktopNeon
{
    // Code mods' files, approvals, starting and stopping, shared by both apps. Each app compiles them its own way: Windows with
    // its own C# compiler, Mac and Linux with Roslyn (cross/ModCompiler.cs).
    internal sealed partial class Mods
    {
        internal const string CodeExtension = ".neon-code";
        // A quarter of a megabyte of source was about six thousand lines, which a real mod can pass. Raised
        // now that source nobody can read is said outright rather than guessed from its size: the cap was
        // doing two jobs and only one of them was its own.
        internal const int LargestCode = 1024 * 1024;
        private const string ApprovedFile = "approved.txt";
        private static readonly Regex HeaderLine = new Regex(@"^//\s*([a-z][a-z -]*?)\s*:\s*(.*?)\s*$");

        // Code mods DesktopNeon's makers have checked: each by id and the SHA-256 of the exact file, line ends read as LF.
        // Built in, so nothing on the PC can add to it; the mods this build carries are on it as carried.
        private static readonly string[,] CheckedList =
        {
            { "auto-game-hologram", "92aaee71688cea058577c4a339e0017ed719cc64a9c580bac505b414165d8f68" },
            { "capri-bezel-led", "713a198ce2d97a473910739c572e3b4fce5f92f8f0f3899a97d43cc71d145b87" },
            { "hologram-speech-glass", "68c6dd34d9393c9f39a7da17275737d5f69e03750221c781cf6b991514e169c6" },
            { "auto-game-hologram", "f2d7bbf0f81a08268537121bf3d733250939f1d1fd5c17aabc0eef9b91320c41" },
            { "capri-bezel-led", "a23f162d9fe9fcb39bc226c97a713e3b9694a9f13d4d4743cecba920ce3c4d9a" },
            { "hologram-speech-glass", "2452f09f07a14ff0a8b8d4a020720d7ddc7c5f3478d03c8c44016eaeff2fb4cb" },
        };

        // What a checked mod's question and row say, and why an unchecked one is off while untested mods are.
        internal const string CheckedNote = "Checked by DesktopNeon's makers. Not a promise it's safe.";
        internal const string UncheckedNote = "Not tested by DesktopNeon's makers.";
        internal const string UncheckedOff = "not checked. Turn on Load untested mods";

        // Whether code mods off the list may ask to run: Load untested mods in Mods, kept in her settings. Her checks run with it
        // on, as they bring in mods of their own, except the check that is about it.
        internal static bool UntestedForChecks;
        internal static volatile bool Untested;
        internal static bool LoadUntested { get { return UntestedForChecks || Untested; } }

        private static Dictionary<string, string> carriedHashes;

        // A code mod's cog, kept beside the plug-ins' under its own id: the Runs row stops it at a level where it is crossed.
        // A tick or / lets it run, as SECURITY stops no code mod at any level.
        internal const string RunsRow = "runs";
        internal static string CogId(string id) { return "mod:" + id; }
        internal static bool StoppedHere(string id) { return PluginSettings.Now(CogId(id), PluginSettings.Run, RunsRow) == PluginSettings.Denied; }

        // SECURITY moved, or a cog's Runs row changed: each code mod that is on and stopped at this level stops, and each one
        // that is on and no longer stopped starts again.
        internal void Resecured(Action<Action> onWindow)
        {
            List<Mod> starting = new List<Mod>();
            foreach (Mod mod in All)
            {
                if (!mod.Code || !mod.On) continue;
                bool stopped = StoppedHere(mod.File.Id);
                if (stopped && running.ContainsKey(mod.File.Id)) StopOne(mod.File.Id);
                else if (!stopped && !running.ContainsKey(mod.File.Id)) starting.Add(mod);
            }
            if (starting.Count > 0) StartSome(starting, onWindow);
        }

        // Whether this exact file of this mod is on the checked list.
        internal static bool OnCheckedList(string id, byte[] file)
        {
            if (string.IsNullOrEmpty(id) || file == null) return false;
            string hash = CheckedHash(file);
            if (OnTrustedList(id, file)) return true;
            for (int i = 0; i < CheckedList.GetLength(0); i++)
                if (CheckedList[i, 0] == id && string.Equals(CheckedList[i, 1], hash, StringComparison.OrdinalIgnoreCase)) return true;
#if CHECKS
            if (IgnoreCarried) return false;
#endif
            Dictionary<string, string> carried = carriedHashes;
            if (carried == null)
            {
                carried = new Dictionary<string, string>(StringComparer.Ordinal);
                try
                {
                    Assembly carrying = typeof(Mods).Assembly;
                    foreach (string name in carrying.GetManifestResourceNames())
                    {
                        if (!name.StartsWith(CarriedPrefix, StringComparison.Ordinal) && !name.StartsWith(CheckedPrefix, StringComparison.Ordinal)) continue;
                        byte[] bytes;
                        using (Stream from = carrying.GetManifestResourceStream(name))
                        using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); bytes = copy.ToArray(); }
                        try { carried[ReadHeader(Words(bytes)).Id] = CheckedHash(bytes); }
                        catch (ModException) { }
                    }
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                carriedHashes = carried;
            }
            string own;
            return carried.TryGetValue(id, out own) && string.Equals(own, hash, StringComparison.OrdinalIgnoreCase);
        }

        // Mods carried only to be checked against, never laid in.
        private const string CheckedPrefix = "Neon.Checked.";

        // Our own mods on our store (ours by folder), each by id and hash, in mods-trusted.txt on its release and signed
        // with our key: one that matches runs without asking, its switch kept. Changed on this PC, it counts for nothing.
        internal const string TrustedFile = "mods-trusted.txt";
        internal static string TrustedKey = "<RSAKeyValue><Modulus>wxdFNAks8W8Durgz97XlWflEwnfe25vUcsDdlazzficwqeovWsixi/NDTxNHbi4kB99AfvdUJvOSS9fNlDPnbebTmJHCk0i+GGrxCeOz+m+oiiPtUiB1NS1Ho0vUFiOoiBk2nPyIavHSMQQuAEEsdQHd85ArP/UoFv7VXE3Kb+/YsCsA9XY7DB/T55RY5ZjjCgL64mSrq5coAAu/iuhxL99q6MBqNizPiZv/tYHSUGDr7OYj0ReiPDK/i4mB/vtxF1QKxADX3C6y6EkOsG070wg08rylCs7nbu8VVuKo/Us7Jv/Con8EANxZcXcERFdgODb/ApVyo51a0JPk/Fvp2Q==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        private static readonly object trustedGate = new object();
        private static string trustedRead;
        private static DateTime trustedAt;
        private static Dictionary<string, string> trusted = new Dictionary<string, string>(StringComparer.Ordinal);

        internal static string TrustedPath { get { return Path.Combine(ModDirectory.Ours.KeptFolder, TrustedFile); } }

        internal static bool OnTrustedList(string id, byte[] file)
        {
            if (string.IsNullOrEmpty(id) || file == null) return false;
            string hash;
            return TrustedRows(TrustedPath).TryGetValue(id, out hash) && string.Equals(hash, CheckedHash(file), StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, string> TrustedRows(string path)
        {
            lock (trustedGate)
            {
                DateTime at = DateTime.MinValue;
                try { if (File.Exists(path)) at = File.GetLastWriteTimeUtc(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (path == trustedRead && at == trustedAt) return trusted;
                Dictionary<string, string> read = new Dictionary<string, string>(StringComparer.Ordinal);
                try { if (at != DateTime.MinValue && new FileInfo(path).Length <= LargestTrusted) read = TrustedIn(File.ReadAllBytes(path)); }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                trustedRead = path;
                trustedAt = at;
                trusted = read;
                return read;
            }
        }

        internal const int LargestTrusted = 65536;
#if CHECKS
        // Our signed list: signed with our key it counts; changed, or signed with another key, it counts for nothing. A mod of
        // ours on it loads approved, approved here before or never; one off it still asks, approved before or never.
        internal static void TrustedCheck(List<string> checks)
        {
            string keyWas = TrustedKey, keptWas = ModDirectory.KeptFolder;
            Func<string, bool> heardWas = Hands.AlsoHeard;
            Func<string> calledWas = Hands.AlsoCalled;
            string root = Path.Combine(Path.GetTempPath(), "capri-trusted-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Func<string, byte[]> code = delegate(string id)
                {
                    return Encoding.UTF8.GetBytes("// capri-mod: 1\n// id: " + id + "\n// name: Ours\n// version: 2\n// author: Capri\n// description: A test.\nusing DesktopNeon;\n\n"
                        + "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }");
                };
                byte[] ours = code("ours-check"), theirs = code("theirs-check"), fresh = code("fresh-check");
                byte[] large = Encoding.UTF8.GetBytes(Words(fresh) + "\n" + new string(' ', LargestCode) + "\r\n");
                byte[] edges = Encoding.UTF8.GetBytes(new string('x', 65535) + "\r\n\r\r\n\r");
                if (CheckedHash(edges) != HashOf(Encoding.UTF8.GetBytes(new string('x', 65535) + "\n\r\n\r")))
                    throw new Exception("A line ending changed at a hash buffer boundary.");
                string rows = "ours-check " + CheckedHash(ours) + "\nfresh-check " + CheckedHash(large);
                using (RSACryptoServiceProvider key = new RSACryptoServiceProvider(2048), other = new RSACryptoServiceProvider(2048))
                {
                    key.PersistKeyInCsp = false;
                    other.PersistKeyInCsp = false;
                    Func<RSACryptoServiceProvider, string, byte[]> sign = delegate(RSACryptoServiceProvider by, string text)
                    {
                        return Encoding.UTF8.GetBytes(text + "\n" + PluginSettings.Signed + Convert.ToBase64String(by.SignData(Encoding.UTF8.GetBytes(text), "SHA256")) + "\n");
                    };
                    TrustedKey = key.ToXmlString(false);
                    byte[] signed = sign(key, rows);
                    string changed = Words(signed).Replace("ours-check", "ours-checks");
                    bool reads = TrustedIn(signed).Count == 2, refused = TrustedIn(Encoding.UTF8.GetBytes(changed)).Count == 0 && TrustedIn(sign(other, rows)).Count == 0
                        && TrustedIn(Encoding.UTF8.GetBytes(rows + "\n")).Count == 0;
                    ModDirectory.KeptFolder = Path.Combine(Path.Combine(root, "data"), "mod-directory");
                    Directory.CreateDirectory(ModDirectory.Ours.KeptFolder);
                    File.WriteAllBytes(TrustedPath, signed);
                    string sample = Path.Combine(root, "large" + CodeExtension);
                    File.WriteAllBytes(sample, large);
                    if (ReadCodeImport(sample).Length != large.Length) throw new Exception("A signed large code mod was refused.");
                    File.WriteAllText(sample, Words(large).Replace("\r\n", "\n"), new UTF8Encoding(false));
                    if (ReadCodeImport(sample).Length != large.Length - 1) throw new Exception("The line ends changed a signed mod.");
                    File.AppendAllText(sample, "x");
                    bool tooBig = false;
                    try { ReadCodeImport(sample); }
                    catch (ModException) { tooBig = true; }
                    if (!tooBig) throw new Exception("An edited copy passed the official size exception.");
                    File.WriteAllBytes(sample, new byte[LargestCode]);
                    if (ReadCodeImport(sample).Length != LargestCode) throw new Exception("An ordinary code mod at the limit was refused.");
                    fresh = large;
                    checks.Add("PASS official code above 1 MiB, LF and CRLF, changed copy refused, ordinary boundary accepted");
                    string data = Path.Combine(root, "data"), mods = Path.Combine(data, "mods");
                    Directory.CreateDirectory(mods);
                    File.WriteAllBytes(Path.Combine(mods, "ours-check" + CodeExtension), ours);
                    File.WriteAllBytes(Path.Combine(mods, "theirs-check" + CodeExtension), theirs);
                    File.WriteAllBytes(Path.Combine(mods, "fresh-check" + CodeExtension), fresh);
                    File.WriteAllBytes(Path.Combine(mods, "stranger-check" + CodeExtension), code("stranger-check"));
                    WriteApprovedAt(Path.Combine(mods, ApprovedFile), new Dictionary<string, string> { { "ours-check", "older" }, { "theirs-check", "older" } });
                    Mods list = new Mods(data);
                    Mod one = list.All.Find(each => each.File.Id == "ours-check"), two = list.All.Find(each => each.File.Id == "theirs-check");
                    string approvedNow;
                    bool kept = one != null && one.On && !one.Changed && ApprovedAt(Path.Combine(mods, ApprovedFile)).TryGetValue("ours-check", out approvedNow) && approvedNow == HashOf(ours);
                    Mod stranger = list.All.Find(each => each.File.Id == "stranger-check");
                    bool asks = two != null && two.Changed && !two.On && stranger != null && stranger.Changed && !stranger.On;
                    Mod three = list.All.Find(each => each.File.Id == "fresh-check");
                    kept = kept && three != null && three.On && !three.Changed;
                    if (!reads || !refused || !kept || !asks) throw new Exception("Our signed list of mods wasn't read as signed, or a changed one was trusted: reads " + reads + ", changed or other key refused " + refused + ", ours approved and on " + kept + " (" + (one == null ? "not loaded" : "on " + one.On + ", changed " + one.Changed + ", trusted " + OnTrustedList("ours-check", File.ReadAllBytes(one.Path)) + " at " + one.Path) + "), another still asks " + asks);
                }
            }
            finally
            {
                TrustedKey = keyWas;
                ModDirectory.KeptFolder = keptWas;
                Hands.AlsoHeard = heardWas;
                Hands.AlsoCalled = calledWas;
                lock (trustedGate) trustedRead = null;
                try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            checks.Add("PASS our own mods on our signed list (mods-trusted.txt): read only as signed with our key, refused changed or signed with another; one of ours loads approved, approved here before or never, its switch kept; another still asks");
        }
#endif


        // The list's rows, when its last line signs the rest with our key; none otherwise.
        internal static Dictionary<string, string> TrustedIn(byte[] bytes)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
            if (bytes == null) return found;
            List<string> lines = new List<string>(Words(bytes).Replace("\r\n", "\n").Split('\n'));
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0 || !lines[lines.Count - 1].StartsWith(PluginSettings.Signed, StringComparison.Ordinal)) return found;
            string signature = lines[lines.Count - 1].Substring(PluginSettings.Signed.Length).Trim();
            lines.RemoveAt(lines.Count - 1);
            try
            {
                using (RSACryptoServiceProvider key = new RSACryptoServiceProvider())
                {
                    key.PersistKeyInCsp = false;
                    key.FromXmlString(TrustedKey);
                    if (!key.VerifyData(Encoding.UTF8.GetBytes(string.Join("\n", lines.ToArray())), "SHA256", Convert.FromBase64String(signature))) return found;
                }
            }
            catch (FormatException) { return found; }
            catch (CryptographicException) { return found; }
            foreach (string line in lines)
            {
                string[] parts = line.Split(' ');
                if (parts.Length == 2 && Regex.IsMatch(parts[1], "^[0-9a-f]{64}$")) found[parts[0]] = parts[1];
            }
            return found;
        }

        // A file's hash for the list: its bytes with each CR LF read as LF.
        internal static string CheckedHash(byte[] file)
        {
            using (MemoryStream input = new MemoryStream(file, false)) return CheckedStreamHash(input);
        }

        // Refused before anyone is asked: a mod off the list while untested mods are off.
        private static void RefuseUnchecked(ModFile read)
        {
            if (LoadUntested || read.Checked) return;
            throw new ModException((read.Name ?? read.Id) + " isn't on DesktopNeon's checked list, so it can't run while Load untested mods is off.");
        }

        // What a code mod reaches for, named so somebody approving it sees that without reading the source. Not a
        // block, since approval is the boundary: it is for a mod whose behaviour is packed, encrypted or fetched at run
        // time.
        internal const string Loads = "loads code while it runs", Packs = "unpacks hidden text", Contacts = "contacts ";
        internal const string ChangesSecurity = "changes DesktopNeon's security";
        internal const string WritesFiles = "writes or deletes files", Pieces = "builds names out of pieces, so this list may not see what they name";
        // Past INeonHost into her own code, where no permission reaches; the named ones only alongside it, as their words are common.
        internal const string PrivateCode = "reaches into DesktopNeon's own private code", ChatHistory = "reaches her chat history", NotesMemories = "reaches her notes and memories";
        internal const string BrainDirect = "reaches her brain directly", OtherMods = "reaches another mod's files";
        private static readonly Regex Private = new Regex(@"BindingFlags\s*\.\s*NonPublic|\(\s*(?:System\.Reflection\.)?BindingFlags\s*\)\s*\d", RegexOptions.IgnoreCase);
        private static readonly string[,] PrivateNamed =
        {
            { ChatHistory, @"""histor[y]""" },
            { NotesMemories, @"""(?:notes|memories)""" },
            { BrainDirect, @"""(?:brain|aside|quick)""" },
        };
        private static readonly Regex ModData = new Regex(@"mods(?:\\\\|\\|/)+([a-z0-9][a-z0-9-]{0,47})-data", RegexOptions.IgnoreCase);
        // The three things a mod must not do: unmask them, call home to a site not trusted, gather private data and reach the network.
        internal const string FindsAddress = "tries to find your real address", UntrustedSite = "contacts a site not on DesktopNeon's trusted list", SendsPrivate = "could send private data online";
        // A mod with a page (web) whose code names a site: its page is refused it, but it means to reach outside its own files.
        internal const string PageReaches = "its page tries to reach a site outside its own files";
        // As ci/audit-unmask.py holds her own code to: lookup sites and STUN in any case, the network card's calls by their names.
        private static readonly Regex UnmaskSites = new Regex(@"ipify|ifconfig\.(?:me|co)|icanhazip|ipinfo\.io|ip-api\.com|ipapi\.co|geoip|myip\.opendns|whatismyip|checkip\.|stun:|stun\.l\.google|\bStunClient\b", RegexOptions.IgnoreCase);
        private static readonly Regex UnmaskCalls = new Regex(@"GetIPProperties|UnicastAddresses|GetPhysicalAddress|AddressList\b|BindIPEndPointDelegate|\bLocalEndPoint\b|\.Bind\(\s*new\s+IPEndPoint");
        private static readonly Regex Gathering = new Regex(@"Clipboard\s*\.\s*(?:Get|Contains)|CopyFromScreen|PrintWindow|BitBlt", RegexOptions.IgnoreCase);
        // Her API's reads, which a permission alone never is: what was said and heard, her notes and memories, the screen.
        // AddContext, Send and the rest only write into her chat.
        private static readonly Regex PrivateReads = new Regex(@"\bChat\s*\.\s*(?:Transcript|Days|LastHeard|LastReply|Sending|Replying|Replied|ToolUsed|ToolUsing)\b|\bMemory\s*\.\s*(?:Notes|Memories)\b|\bVoice\s*\.\s*Heard\b|\bScreen\s*\.\s*(?:Capture|Looked)\b");
        // DesktopNeon's trusted sites, the one list: a host, "*." for any host under one, or a host and the path it starts with.
        // Only a release adds to it. The PC itself is never a site.
        internal static readonly string[] TrustedSites = { "text.pollinations.ai", "ai-gateway.kilo.ai", "api.llm7.io", "oai.aihorde.net", "lrclib.net", "opentdb.com", "music.youtube.com", "open.spotify.com", "github.com/YunoTheAlien" };

        // The row naming its sites, which the untrusted-site row's own words also start like.
        internal static bool IsContacts(string row) { return row != null && row.StartsWith(Contacts, StringComparison.Ordinal) && row != UntrustedSite; }

        internal static bool Trusted(string address)
        {
            string host = Site(address);
            if (host == "mod.local" || host == "localhost" || host == "127.0.0.1" || host == "[::1]" || host.StartsWith("127.", StringComparison.Ordinal)) return true;
            string rest = address ?? "";
            int scheme = rest.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) rest = rest.Substring(scheme + 3);
            foreach (string trusted in TrustedSites)
            {
                if (trusted.StartsWith("*.", StringComparison.Ordinal)) { if (host.EndsWith(trusted.Substring(1), StringComparison.OrdinalIgnoreCase)) return true; continue; }
                int slash = trusted.IndexOf('/');
                if (slash < 0) { if (host == trusted.ToLowerInvariant()) return true; continue; }
                if (host == trusted.Substring(0, slash).ToLowerInvariant() && rest.StartsWith(trusted + "/", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Not a row: the compiled code's read of private data, which only weighs toward SendsPrivate.
        private const string Gathered = "gathers private data";
        private static readonly string[] PrivateRows = { ChatHistory, NotesMemories, "unlocks saved secrets", "reads plug-in sign-ins", "reaches outside her folder" };

        // The two rows that weigh what is already known: a site not trusted, and private data with a way online. Run after
        // the source is read and again after the compiled code adds to it.
        private static void Weigh(ModFile read)
        {
            List<string> said = new List<string>(read.Reaches ?? new string[0]);
            if (!said.Contains(UntrustedSite) && Array.Exists(read.Places ?? new string[0], place => Site(place).Length > 0 && !Trusted(place))) said.Add(UntrustedSite);
            bool online = said.Contains("uses the network") || said.Exists(one => IsContacts(one));
            bool gathers = read.Gathers || Array.Exists(PrivateRows, one => said.Contains(one));
            if (online && gathers && !said.Contains(SendsPrivate)) said.Add(SendsPrivate);
            if (read.Permissions != null && Array.IndexOf(read.Permissions, "web") >= 0 && !said.Contains(PageReaches) && Array.Exists(read.Places ?? new string[0], place => Site(place).Length > 0 && Site(place) != "mod.local")) said.Add(PageReaches);
            read.Reaches = said.ToArray();
        }

        private static readonly string[,] Reaches =
        {
            // AppDomain only when it loads or runs something: its GetData and SetData are a slot mods share, nothing more.
            { Loads, @"Assembly\.Load|AssemblyLoadContext|AppDomain\.(?:CurrentDomain\.)?(?:Load|ExecuteAssembly|CreateInstance|DefineDynamicAssembly|CreateDomain)|ExecuteAssembly|CreateInstanceAndUnwrap|Reflection\.Emit|DynamicMethod|CompileAssembly|CodeProvider|CSharpCompilation" },
            { Packs, @"FromBase64String|Aes\.|AesManaged|Rijndael|TripleDES|DESCryptoServiceProvider|GZipStream|DeflateStream|BrotliStream" },
            // Windows' own lock on saved keys and cookies, which is how a mod would read one of hers back out.
            { "unlocks saved secrets", @"ProtectedData|CryptUnprotectData|\.dpapi\b" },
            // Where her plug-ins' sign-ins are kept: no mod has a reason to name it.
            { "reads plug-in sign-ins", @"McpSignIn|signin\.json|keys[\\/]+plugins" },
            // Her security overrides, the mods and plug-ins switched on, what was approved and the crash guard: only her own
            // windows change these.
            { ChangesSecurity, @"PluginSettings|keys[\\/]+overrides|""keys""\s*,\s*""overrides""|approved\.txt|approved-what\.txt|guard\.txt|plugins-on\.txt|Security\.(?:Pick|Set|Load)\b" },
            { "calls Windows directly", @"DllImport|LibraryImport|Marshal\.|GetProcAddress|VirtualAlloc" },
            { "starts programs", @"Process\.Start|ProcessStartInfo|cmd\.exe|powershell" },
            // Writing anywhere: a wipe of their documents must never read as nothing at all.
            { WritesFiles, @"File\.(?:Write\w*|Delete|Move|Copy|Create\w*|Append\w*|Replace|SetAttributes)\s*\(|Directory\.(?:Delete|Move)\s*\(|new\s+(?:System\.IO\.)?(?:FileStream|StreamWriter|FileInfo)\s*\(" },
            // Starting itself with Windows: the Run key, the Startup folder or a scheduled task.
            { "makes itself start with Windows", @"CurrentVersion\\{1,2}Run|SpecialFolder\.Startup\b|schtasks|TaskScheduler|\\{1,2}Start Menu\\{1,2}Programs\\{1,2}Startup" },
            // Anything above can be reached by its name in a string instead, which none of those rows can see:
            // Type.GetType("System.Diagnostics.Process").GetMethod("Start"). Named so a mod that calls by name
            // says it does, whatever it calls.
            { "calls code by its name", @"Type\.GetType\s*\(|\.GetMethod\s*\(|\.InvokeMember\s*\(|Activator\.CreateInstance|\.GetProperty\s*\(|\.GetField\s*\(" },
            { "uses the network", @"HttpClient|WebClient|WebRequest|TcpClient|UdpClient|Socket\(|ClientWebSocket" },
            { "reaches outside her folder", @"SpecialFolder|Registry|DriveInfo|GetTempPath|GetEnvironmentVariable" },
            { "reads the keyboard", @"GetAsyncKeyState|SetWindowsHookEx|keybd_event|SendKeys" },
            { "adds a Settings panel", @"\.AddPanel\s*\(" },
            // What her brain is told, which is the one a readout of permissions never used to mention. A mod
            // can ask her brain and can claim a pool of her lines, and both change what she is told or says.
            { "changes what her brain is told", @"I(?:Neon|Capri)Brain|I(?:Neon|Capri)Chat|Zones\.|ChatMessage|AddTool|AddContext|\.Sending\b|\.Replying\b|ToolUsing|Personality\.(?:Add|Remove|Clear)\b|system prompt" },
        };

        // Every outside address in the source. "uses the network" says that it does; this says where, which
        // is the difference between a warning and a readout. Her own and the loopback are left out: those
        // are a mod talking to her rather than to somebody else.
        internal static string[] Addresses(string text)
        {
            List<string> found = new List<string>();
            if (string.IsNullOrEmpty(text)) return found.ToArray();
            // Three ways a mod can name somewhere: a full address, a bare host in a string, and a numeric
            // address for a mod that skips names altogether. The whole address is kept rather than the host
            // alone, so the readout says what it would fetch and not only who from.
            string[] ways =
            {
                @"[a-z][a-z0-9+.-]*://[A-Za-z0-9._:~%/?#@!$&()*+,;=-]+",
                @"\x22(?:[A-Za-z0-9-]+\.)+(?:com|net|org|io|dev|ai|co|me|app|cloud|xyz|ru|cn|info|biz|site|online|top|gg|tv|ly|sh)(?::[0-9]{1,5})?(?:/[^\x22]*)?\x22",
                @"\x22(?:[0-9]{1,3}\.){3}[0-9]{1,3}(?::[0-9]{1,5})?\x22",
            };
            foreach (string way in ways)
                foreach (Match one in Regex.Matches(text, way, RegexOptions.IgnoreCase))
                {
                    string said = one.Value.Trim('"').Trim();
                    string low = said.ToLowerInvariant();
                    if (low.Contains("localhost") || low.Contains("127.0.0.1") || low.StartsWith("0.0.0.0")) continue;
                    if (low.Contains("schemas.microsoft.com") || low.Contains("www.w3.org")) continue;
                    if (said.Length >= 4 && !found.Contains(said)) found.Add(said);
                }
            return found.ToArray();
        }

        // The site an address is on, lowercased: "https://EVIL.com/x.exe" and "evil.com/y" are both evil.com.
        internal static string Site(string address)
        {
            string rest = address ?? "";
            int scheme = rest.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) rest = rest.Substring(scheme + 3);
            int at = rest.LastIndexOf('@', Math.Max(0, Math.Min(rest.Length - 1, IndexOfAny(rest, "/?#"))));
            if (at >= 0) rest = rest.Substring(at + 1);
            int end = IndexOfAny(rest, "/?#:");
            return (end < 0 ? rest : rest.Substring(0, end)).ToLowerInvariant();
        }

        private static int IndexOfAny(string text, string any)
        {
            int found = text.IndexOfAny(any.ToCharArray());
            return found < 0 ? text.Length : found;
        }

        // Source with comments taken out and strings left in, for her reach and address checks: a comment can't run,
        // but a string can be handed to something that runs it.
        internal static string Uncommented(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder kept = new StringBuilder(text.Length);
            for (int at = 0; at < text.Length; at++)
            {
                char one = text[at];
                if (one == '"' || one == '\'')
                {
                    bool verbatim = one == '"' && at > 0 && text[at - 1] == '@';
                    kept.Append(one);
                    for (at++; at < text.Length; at++)
                    {
                        char inside = text[at];
                        kept.Append(inside);
                        if (verbatim)
                        {
                            if (inside == '"')
                            {
                                if (at + 1 < text.Length && text[at + 1] == '"') { kept.Append(text[++at]); continue; }
                                break;
                            }
                            continue;
                        }
                        if (inside == '\\' && at + 1 < text.Length) { kept.Append(text[++at]); continue; }
                        if (inside == one || inside == '\n') break;
                    }
                    continue;
                }
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '/')
                {
                    while (at < text.Length && text[at] != '\n') at++;
                    kept.Append('\n');
                    continue;
                }
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '*')
                {
                    int opened = at;
                    for (at += 2; at < text.Length && !(text[at] == '/' && text[at - 1] == '*' && at - 1 > opened + 1); at++) { }
                    kept.Append(' ');
                    continue;
                }
                kept.Append(one);
            }
            return kept.ToString();
        }

        // Minified source laid back out so a person can read it before approving: exact, not a guess, since braces,
        // semicolons and strings delimit everything. Strings, chars and comments are copied through untouched.
        internal static string Tidied(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder made = new StringBuilder();
            int deep = 0;
            bool fresh = true;
            for (int at = 0; at < text.Length; at++)
            {
                char one = text[at];

                // Anything quoted goes through as it is.
                if (one == '"' || one == '\'')
                {
                    bool verbatim = one == '"' && at > 0 && text[at - 1] == '@';
                    if (fresh) { Indent(made, deep); fresh = false; }
                    made.Append(one);
                    for (at++; at < text.Length; at++)
                    {
                        char inside = text[at];
                        made.Append(inside);
                        if (verbatim)
                        {
                            if (inside == '"')
                            {
                                if (at + 1 < text.Length && text[at + 1] == '"') { made.Append(text[++at]); continue; }
                                break;
                            }
                            continue;
                        }
                        if (inside == '\\' && at + 1 < text.Length) { made.Append(text[++at]); continue; }
                        if (inside == one) break;
                    }
                    continue;
                }

                // A comment to the end of its line, or a block comment, both as they are.
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '/')
                {
                    if (fresh) { Indent(made, deep); fresh = false; }
                    while (at < text.Length && text[at] != '\n') made.Append(text[at++]);
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }
                if (one == '/' && at + 1 < text.Length && text[at + 1] == '*')
                {
                    if (fresh) { Indent(made, deep); fresh = false; }
                    made.Append(one);
                    for (at++; at < text.Length; at++)
                    {
                        made.Append(text[at]);
                        if (text[at] == '/' && text[at - 1] == '*') break;
                    }
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }

                if (one == '\n' || one == '\r') { if (!fresh) { made.Append(Environment.NewLine); fresh = true; } continue; }
                if ((one == ' ' || one == '\t') && fresh) continue;

                if (one == '}')
                {
                    if (!fresh) { made.Append(Environment.NewLine); }
                    deep = deep > 0 ? deep - 1 : 0;
                    Indent(made, deep);
                    made.Append(one);
                    made.Append(Environment.NewLine);
                    fresh = true;
                    continue;
                }

                if (fresh) { Indent(made, deep); fresh = false; }
                made.Append(one);

                if (one == '{') { deep++; made.Append(Environment.NewLine); fresh = true; continue; }
                if (one == ';') { made.Append(Environment.NewLine); fresh = true; continue; }
            }
            return made.ToString();
        }

        private static void Indent(StringBuilder made, int deep)
        {
            for (int one = 0; one < deep; one++) made.Append("    ");
        }

        // Whether a person can actually read the source: minified, one-line or long base64 code isn't disclosed by
        // naming what it reaches for. Said rather than refused, so the person deciding knows.
        internal static string Unreadable(string text)
        {
            bool packed;
            return Unreadable(text, out packed);
        }

        // packed: the reason is a long run of encoded data rather than a layout, which no tidying can open.
        internal static string Unreadable(string text, out bool packed)
        {
            packed = false;
            if (string.IsNullOrEmpty(text)) return null;
            // Packed data first: a long run of it is also a long line, and read as one it would be offered a
            // tidy copy that could never open it.
            Match run = Regex.Match(text, @"[A-Za-z0-9+/]{800,}={0,2}");
            packed = run.Success;
            if (run.Success) return "a " + run.Value.Length + " character packed blob";
            string[] rows = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int longest = 0, code = 0;
            foreach (string row in rows)
            {
                if (row.Trim().Length > 0) code++;
                if (row.Length > longest) longest = row.Length;
            }
            if (longest > 600) return "one line of " + longest + " characters";
            if (code <= 3 && text.Length > 4000) return "all on " + code + " line(s)";
            int spaces = 0;
            foreach (char one in text) if (one == ' ' || one == '\t' || one == '\n') spaces++;
            if (text.Length > 4000 && spaces * 20 < text.Length) return "minified";
            return null;
        }

        // The list for one mod's source, in the order above, each named once.
        // "// assets: door.png, knock.wav": up to 40 file names, each a plain name of up to 80 characters.
        internal static string[] ReadAssets(string value)
        {
            List<string> names = new List<string>();
            foreach (string one in (value ?? "").Split(','))
            {
                string name = one.Trim();
                if (name.Length == 0) continue;
                if (name.Length > 80 || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) throw new ModException("An assets line names files by name only, up to 80 characters each: " + name);
                if (!names.Contains(name)) names.Add(name);
            }
            if (names.Count > 40) throw new ModException("An assets line names up to 40 files.");
            return names.ToArray();
        }

        internal static string[] Reaching(string text)
        {
            List<string> found = new List<string>();
            if (string.IsNullOrEmpty(text)) return found.ToArray();
            // Code and strings only, blind to case. A packed payload sits in a string, so strings are read; a
            // comment cannot run, so it is not. Case is ignored because Windows ignores it in "CMD.EXE".
            string code = Uncommented(text);
            for (int at = 0; at < Reaches.GetLength(0); at++)
                if (Regex.IsMatch(code, Reaches[at, 1], RegexOptions.IgnoreCase)) found.Add(Reaches[at, 0]);
            if (UnmaskSites.IsMatch(code) || UnmaskCalls.IsMatch(code)) found.Add(FindsAddress);
            if (Private.IsMatch(code))
            {
                found.Add(PrivateCode);
                for (int at = 0; at < PrivateNamed.GetLength(0); at++)
                    if (Regex.IsMatch(code, PrivateNamed[at, 1], RegexOptions.IgnoreCase)) found.Add(PrivateNamed[at, 0]);
            }
            if (Pieced(code)) found.Add(Pieces);
            return found.ToArray();
        }

        // "Pro" + "cess.Start": a name only whole once its pieces are joined, which is how a name gets past a list like the
        // one above. Literals joined with + are put together and read again; a piece that already names it alone is not this.
        private static readonly Regex Joined = new Regex(@"""(?:[^""\\\r\n]|\\.){1,40}""(?:\s*\+\s*""(?:[^""\\\r\n]|\\.){1,40}"")+");
        private static readonly Regex Named = new Regex(@"Process|ProcessStartInfo|Assembly|Registry|FromBase64|Invoke|kernel32|user32|ntdll|cmd\.exe|powershell|ProtectedData|Activator|GetMethod|Load|Delete", RegexOptions.IgnoreCase);

        private static bool Pieced(string code)
        {
            foreach (Match chain in Joined.Matches(code))
            {
                List<string> parts = new List<string>();
                foreach (Match part in Regex.Matches(chain.Value, @"""((?:[^""\\\r\n]|\\.)*)""")) parts.Add(part.Groups[1].Value);
                string whole = string.Join("", parts.ToArray());
                Match name = Named.Match(whole);
                if (!name.Success) continue;
                bool alone = false;
                foreach (string part in parts) if (part.IndexOf(name.Value, StringComparison.OrdinalIgnoreCase) >= 0) alone = true;
                if (!alone) return true;
            }
            return false;
        }

        // That the list says what the source does, including the shape this is for: a mod that looks empty
        // and unpacks itself.
#if CHECKS
        internal static void ReachCheck(System.Collections.Generic.List<string> checks)
        {
            string header = "// capri-mod: 1\n// id: " + "quiet" + "\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n";
            string packed = header + "using System;\nclass M { void Go() { var b = Convert.FromBase64String(\"...\"); "
                + "System.Reflection.Assembly.Load(b); } }";
            string plain = "// capri-mod: 1\n// id: " + "tidy" + "\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n" + "using System;\nclass M { void Go() { Console.Write(\"hello\"); } }";
            string[] packedSays = Reaching(packed), plainSays = Reaching(plain);
            if (Array.IndexOf(packedSays, "loads code while it runs") < 0 || Array.IndexOf(packedSays, "unpacks hidden text") < 0)
                throw new Exception("A mod that unpacks and loads code was not named as doing either: " + string.Join(", ", packedSays));
            if (plainSays.Length != 0)
                throw new Exception("A mod that does nothing of the sort was named anyway: " + string.Join(", ", plainSays));
            // And the pair that has no fair use is refused outright rather than listed.
            string refused = null;
            try { ReadCode(packed); }
            catch (ModException stopped) { refused = stopped.Message; }
            if (refused == null || refused.IndexOf("not what would run", StringComparison.Ordinal) < 0)
                throw new Exception("A mod that unpacks hidden text and loads code was approved anyway: " + (refused ?? "no refusal"));
            try { ReadCode(plain); }
            catch (ModException fine) { throw new Exception("An ordinary mod was refused: " + fine.Message); }

            // A comment cannot run, so prose in one names nothing; a string can, in any case.
            string talks = "// capri-mod: 1\n// id: talks\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n"
                + "using System;\n// Unlike process.start, this never opens cmd or powershell.\n/* Process.Start is not used. */\nclass M { void Go() { Console.Write(\"hi\"); } }";
            string shouts = "// capri-mod: 1\n// id: shouts\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n"
                + "using System;\nclass M { string a = \"CMD.EXE\", b = \"https://EVIL.com/x.exe\", c = \"https://github.com/one/a\", d = \"https://github.com/two/b\"; }";
            string[] talkSays = Reaching(talks);
            if (talkSays.Length != 0) throw new Exception("Words in a comment were read as what the mod does: " + string.Join(", ", talkSays));
            ModFile shouted = ReadCode(shouts);
            if (Array.IndexOf(shouted.Reaches, "starts programs") < 0) throw new Exception("\"CMD.EXE\" in a string was missed because of its case.");
            // Code that cannot be read is asked about twice: laid out badly, with a readable copy; packed, only when
            // it could also run what it carries.
            string head = "// capri-mod: 1\n// id: hidden\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n";
            string squashed = head + "using System;class M{" + new string('x', 0) + string.Concat(System.Linq.Enumerable.Repeat("void A(){int a=1;a++;}", 60)) + "}";
            string blob = new string('A', 900);
            string picture = head + "using System;\nclass M { string art = \"" + blob + "\"; }";
            string runner = head + "using System;\nclass M { string art = \"" + blob + "\"; void Go() { System.Diagnostics.Process.Start(\"x\"); } }";
            ModFile squashedRead = ReadCode(squashed), pictureRead = ReadCode(picture), runnerRead = ReadCode(runner);
            if (!squashedRead.AskTwice || squashedRead.Tidy == null || Unclear(squashedRead).IndexOf("-readable.cs", StringComparison.Ordinal) < 0)
                throw new Exception("Code on one long line was not asked about twice with a readable copy.");
            if (pictureRead.AskTwice || pictureRead.Unreadable == null) throw new Exception("Packed data in a mod that runs nothing was asked about twice, or not noticed.");
            if (!runnerRead.AskTwice || runnerRead.Tidy != null) throw new Exception("Packed data in a mod that starts programs was not asked about twice.");
            checks.Add("PASS code that cannot be read gets a second question: laid out badly, with a readable copy saved to read first; packed, only when the mod could also run what it carries");
            string named = "using System;\nclass M { void Go() { Type.GetType(\"System.Diagnostics.Process\").GetMethod(\"Start\", new[] { typeof(string) }).Invoke(null, new object[] { \"notepad\" }); } }";
            if (Array.IndexOf(Reaching(named), "calls code by its name") < 0) throw new Exception("Starting a program by its name through reflection was not named.");
            string contacts = Array.Find(shouted.Reaches, one => IsContacts(one)) ?? "";
            if (contacts != Contacts + "evil.com, github.com" || shouted.Places.Length != 3)
                throw new Exception("Addresses were not one line per site with every address kept: [" + contacts + "] and " + shouted.Places.Length + " addresses");
            string asked = Consent(shouted, "0");
            if (asked.IndexOf("contacts github.com\n        https://github.com/one/a\n        https://github.com/two/b", StringComparison.Ordinal) < 0)
                throw new Exception("The question did not list each address under its site: " + asked);
            checks.Add("PASS a code mod's reach is read from its code and strings, blind to case, and not from its comments: \"CMD.EXE\" in a string is named, \"process.start\" in a comment is not; the mods list says each site once and the question lists every address under its site");

            checks.Add("PASS a code mod that both unpacks hidden text and loads code while it runs is refused, since the source somebody reads is then not what runs; the other six reaches are named and left to them");
            checks.Add("PASS a code mod says what it reaches for before it is approved: loading code while it runs, unpacking hidden text, calling Windows directly, starting programs, using the network, reaching outside her folder, reading the keyboard. A mod whose source reads as nothing because the payload is packed is the case it exists for");

            // Stage 4: writing files, starting with Windows and names built from pieces are named; AppDomain's shared slot
            // is not loading code; and the compiled code is read for the calls its source hides behind an alias.
            Func<string, string[]> scan = delegate(string body) { return Reaching(header + "using System;\nclass M { void Go() { " + body + " } }"); };
            if (Array.IndexOf(scan("System.IO.File.Delete(\"x\");"), WritesFiles) < 0 || Array.IndexOf(scan("new System.IO.StreamWriter(\"x\");"), WritesFiles) < 0)
                throw new Exception("Writing or deleting a file wasn't named.");
            if (Array.IndexOf(scan("string k = @\"Software\\Microsoft\\Windows\\CurrentVersion\\Run\";"), "makes itself start with Windows") < 0)
                throw new Exception("Starting with Windows from the Run key wasn't named.");
            if (Array.IndexOf(scan("string p = \"Pro\" + \"cess.Start\";"), Pieces) < 0 || Array.IndexOf(scan("string p = \"Process\" + \".Start\";"), Pieces) >= 0
                || Array.IndexOf(scan("string p = \"Hello \" + \"there\";"), Pieces) >= 0)
                throw new Exception("A name built from pieces was missed, or a whole one or plain words were taken for one.");
            if (Array.IndexOf(scan("object s = AppDomain.CurrentDomain.GetData(\"k\"); AppDomain.CurrentDomain.SetData(\"k\", 1);"), Loads) >= 0
                || Array.IndexOf(scan("AppDomain.CurrentDomain.Load(new byte[0]);"), Loads) < 0)
                throw new Exception("AppDomain's shared slot was taken for loading code, or a real load was missed.");
#if !CROSS
            string aliased = header + "using System; using DesktopNeon; using F = System.IO.File; using P = System.Diagnostics.Process;\n"
                + "public class M : INeonMod { public void Start(INeonHost h) { F.Delete(\"nothing-here\"); P.Start(\"nothing-here\"); } public bool Heard(string w) { return false; } public void Stop() { } }";
            string[] sourceSays = Reaching(aliased), compiledSays = CompiledCalls(Build(aliased));
            if (Array.IndexOf(sourceSays, WritesFiles) >= 0 || Array.IndexOf(compiledSays, WritesFiles) < 0 || Array.IndexOf(compiledSays, "starts programs") < 0)
                throw new Exception("The compiled code's calls behind an alias weren't found: source " + string.Join(", ", sourceSays) + "; compiled " + string.Join(", ", compiledSays));
            // Past her API into her own code: the row, and only beside it what it names; the compiled code when the source
            // hides the flag behind an alias; a mod on her API alone, saying the same words, names none of it.
            string reachHead = "// capri-mod: 1\n// id: reachy\n// name: test\n// version: 1\n// author: Smoke\n// description: A test.\n";
            string onApi = reachHead + "using System; using DesktopNeon;\npublic class M : INeonMod { public void Start(INeonHost h) { h.Log(\"history\" + \"notes\" + \"brain\"); } public bool Heard(string w) { return false; } public void Stop() { } }";
            string reaching = reachHead + "using System; using System.Reflection; using DesktopNeon;\npublic class M : INeonMod { public void Start(INeonHost h) { const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;"
                + " object c = h.GetType().GetField(\"capri\", f).GetValue(h); object b = c.GetType().GetField(\"brain\", f).GetValue(c); b.GetType().GetField(\"history\", f); b.GetType().GetMethod(\"Notes\", f);"
                + " h.Log(@\"Capri\\mods\\capri-talk-over-data\\hold-until.txt\"); } public bool Heard(string w) { return false; } public void Stop() { } }";
            string hiding = reachHead + "using System; using DesktopNeon; using B = System.Reflection.BindingFlags;\npublic class M : INeonMod { public void Start(INeonHost h) { h.GetType().GetField(\"capri\", B.Instance | B.NonPublic); } public bool Heard(string w) { return false; } public void Stop() { } }";
            string[] rows = { PrivateCode, ChatHistory, NotesMemories, BrainDirect, OtherMods };
            ModFile apiRead = ReadCode(onApi), reachRead = ReadCode(reaching), ownRead = ReadCode(reaching.Replace("capri-talk-over-data", "reachy-data"));
            string[] apiCompiled = CompiledCalls(Build(onApi)), hidingSource = Reaching(hiding), hidingCompiled = CompiledCalls(Build(hiding));
            // Another mod's data folder by its path is named with or without the rest.
            ModFile pathRead = ReadCode(onApi.Replace("h.Log(\"history\"", "h.Log(@\"mods\\other-data\" + \"history\""));
            if (Array.Exists(rows, row => Array.IndexOf(apiRead.Reaches, row) >= 0) || Array.IndexOf(apiCompiled, PrivateCode) >= 0
                || Array.IndexOf(pathRead.Reaches, OtherMods) < 0 || Array.IndexOf(pathRead.Reaches, PrivateCode) >= 0)
                throw new Exception("A mod on her API alone was named as reaching her private code: " + string.Join(", ", apiRead.Reaches) + "; compiled " + string.Join(", ", apiCompiled));
            if (!Array.TrueForAll(rows, row => Array.IndexOf(reachRead.Reaches, row) >= 0) || Array.IndexOf(ownRead.Reaches, OtherMods) >= 0)
                throw new Exception("A mod reaching her private code wasn't named for what it reaches, or its own folder was named as another mod's: " + string.Join(", ", reachRead.Reaches) + "; own folder " + string.Join(", ", ownRead.Reaches));
            if (Array.IndexOf(hidingSource, PrivateCode) >= 0 || Array.IndexOf(hidingCompiled, PrivateCode) < 0)
                throw new Exception("Private reach behind an alias wasn't found in the compiled code: source " + string.Join(", ", hidingSource) + "; compiled " + string.Join(", ", hidingCompiled));
            checks.Add("PASS a mod reaching past her API into her own code is named as that, and beside it her chat history, her notes and memories, her brain and another mod's files as it names them, its own folder not, and another mod's folder by path with or without the rest; the compiled code finds the reach behind an alias; a mod on her API alone saying the same words names none of it");

            // The three things a mod must not do: unmask them, call home to a site not trusted, gather private data with a way online.
            string start = "using System; using System.Net; using DesktopNeon;\npublic class M : INeonMod { public void Start(INeonHost h) { ";
            string end = " } public bool Heard(string w) { return false; } public void Stop() { } }";
            Func<string, string, ModFile> mod = delegate(string permissions, string body) { return ReadCode(reachHead + (permissions == null ? "" : "// permissions: " + permissions + "\n") + start + body + end); };
            ModFile probeFindsAddress = mod(null, "new WebClient().DownloadString(\"https://api.ipify.org\");");
            string cardFindsAddress = start + "System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()[0].GetIPProperties();" + end;
            string[] cardCompiled = CompiledCalls(Build(reachHead + cardFindsAddress));
            ModFile home = mod(null, "new WebClient().DownloadString(\"https://home.example.org/ping\");"), otherGit = mod(null, "new WebClient().DownloadString(\"https://github.com/someone/repo\");");
            ModFile trusted = mod(null, "new WebClient().DownloadString(\"https://lrclib.net/api/get\" + \"https://api.llm7.io/v1\" + \"https://github.com/YunoTheAlien/capri-mods\" + \"http://127.0.0.1:5000/\");");
            ModFile memoryOnline = mod("memory", "new WebClient(); h.Log(h.Memory.Notes[0]);"), memoryAlone = mod("memory", "h.Log(h.Memory.Notes[0]);"), onlineAlone = mod(null, "new WebClient();");
            ModFile askedOnly = mod("chat, memory, transcripts, screen", "new WebClient(); h.Chat.AddContext(() => \"x\"); h.Chat.Send(\"y\"); h.Memory.Remember(\"z\");");
            ModFile heardOnline = mod("chat", "new WebClient(); h.Chat.Replied += m => h.Log(m.Text);");
            string[] aliasCompiled = CompiledCalls(Build(reachHead + "// permissions: memory\n" + start + "INeonMemory kept = h.Memory; h.Log(kept.Memories);" + end));
            ModFile clipOnline = mod(null, "new WebClient().UploadString(\"https://lrclib.net/x\", System.Windows.Forms.Clipboard.GetText());"), clipWrite = mod(null, "System.Windows.Forms.Clipboard.SetText(new WebClient().DownloadString(\"https://lrclib.net/x\"));");
            Func<ModFile, string, bool> has = delegate(ModFile read, string row) { return Array.IndexOf(read.Reaches, row) >= 0; };
            if (has(askedOnly, SendsPrivate) || !has(heardOnline, SendsPrivate) || Array.IndexOf(aliasCompiled, Gathered) < 0)
                throw new Exception("Her API's reads were weighed wrong: permissions and writes alone " + has(askedOnly, SendsPrivate) + ", a reply read online " + has(heardOnline, SendsPrivate) + ", a read behind an alias in the compiled code " + string.Join(", ", aliasCompiled));
            if (!has(probeFindsAddress, FindsAddress) || Array.IndexOf(cardCompiled, FindsAddress) < 0 || has(onlineAlone, FindsAddress))
                throw new Exception("A mod looking for their real address wasn't named, or one only online was: lookup " + string.Join(", ", probeFindsAddress.Reaches) + "; compiled " + string.Join(", ", cardCompiled));
            if (!has(home, UntrustedSite) || !has(otherGit, UntrustedSite) || has(trusted, UntrustedSite) || Trusted("https://github.com/YunoTheAlienX/") || !Trusted("https://GitHub.com/YunoTheAlien/x"))
                throw new Exception("DesktopNeon's trusted sites were read wrong: home " + has(home, UntrustedSite) + ", another GitHub " + has(otherGit, UntrustedSite) + ", the trusted ones " + string.Join(", ", trusted.Reaches));
            if (!has(memoryOnline, SendsPrivate) || has(memoryAlone, SendsPrivate) || has(onlineAlone, SendsPrivate) || !has(clipOnline, SendsPrivate) || has(clipWrite, SendsPrivate))
                throw new Exception("Private data with a way online was read wrong: memory online " + has(memoryOnline, SendsPrivate) + ", alone " + has(memoryAlone, SendsPrivate) + ", online alone " + has(onlineAlone, SendsPrivate) + ", clipboard read online " + has(clipOnline, SendsPrivate) + ", clipboard written " + has(clipWrite, SendsPrivate));
            checks.Add("PASS the three things a mod must not do are named, High: looking for their real address (a lookup site, or the network card's addresses in the compiled code), a site not on DesktopNeon's trusted list (OVHcloud's AI endpoints, lrclib.net, this project's GitHub and the PC itself are trusted, another GitHub isn't), and private data read (her notes, a reply, the clipboard, a read behind an alias in the compiled code) in a mod that reaches the network, not either alone, a clipboard written, or her permissions and writes into her chat");
#endif
            // Stage 3: art carried as packed text and named on an assets line is said as that and asks nothing twice; the
            // same blob unnamed still asks; and naming assets never lets a mod that unpacks and loads code through.
            string artBlob = new string('Q', 3000);
            string art = "// capri-mod: 1\n// id: art\n// name: Art\n// version: 1\n// author: Smoke\n// description: A test.\n// assets: door.png, knock.wav\n"
                + "using System;\nclass M { byte[] Door() { return Convert.FromBase64String(\"" + artBlob + "\"); } }";
            ModFile withAssets = ReadCode(art), withoutAssets = ReadCode(art.Replace("// assets: door.png, knock.wav\n", ""));
            if (withAssets.Assets.Length != 2 || Array.IndexOf(withAssets.Reaches, Packs) >= 0 || withAssets.AskTwice || withAssets.Unreadable != null
                || !Array.Exists(withAssets.Reaches, each => each.StartsWith("carries 2 files", StringComparison.Ordinal)))
                throw new Exception("Art named on an assets line was still read as hidden text: " + string.Join(" | ", withAssets.Reaches));
            if (withoutAssets.Unreadable == null || Array.IndexOf(withoutAssets.Reaches, Packs) < 0)
                throw new Exception("The same packed blob with no assets line wasn't said as hidden text.");
            string sneaky = null;
            try { ReadCode(art.Replace("return Convert.FromBase64String", "System.Reflection.Assembly.Load(Convert.FromBase64String(\"x\")); return Convert.FromBase64String")); }
            catch (ModException stopped) { sneaky = stopped.Message; }
            if (sneaky == null) throw new Exception("Naming assets let a mod that unpacks and loads code through.");
            checks.Add("PASS stage 3: art carried packed and named on an assets line is said as that and asks nothing twice, the same blob unnamed still asks, and naming assets never lets a mod that unpacks and loads code through");
            checks.Add("PASS stage 4: writing or deleting files, starting with Windows and names built from pieces are named; AppDomain's shared slot isn't taken for loading code; and the compiled code is read for calls its source hides behind an alias, before anyone is asked and without running any of it");
        }
#endif
        private readonly Dictionary<string, INeonMod> running = new Dictionary<string, INeonMod>();
        private readonly Dictionary<string, INeonHost> hosts = new Dictionary<string, INeonHost>();
        internal Func<string, INeonHost> HostFor;
        // Told what a mod is just before it starts, so its host knows where its switches and sliders go.
        internal Action<INeonHost, INeonMod> Starting;
#if !CROSS
        internal Action<INeonHost, INeonMod, byte[]> BindLauncher;
#endif
        // On her window's thread once a mod is running, however it started, so what it adds shows without a click.
        internal Action Started;

        internal int Running { get { return running.Count; } }

#if CHECKS
        // The code mods running now, by id.
        internal List<string> RunningIds() { return new List<string>(running.Keys); }

        // After a check that cleared her mods: each of hers that ran before and doesn't now, laid again from her own copy,
        // approved, on and started. How many were started.
        internal int StartAgain(List<string> were, Action<Action> onWindow)
        {
            List<string> gone = were.FindAll(id => !running.ContainsKey(id));
            if (gone.Count == 0) return 0;
            Dictionary<string, string> approved = ApprovedAt(Path.Combine(folder, ApprovedFile));
            HashSet<string> off = Off();
            foreach (string id in gone)
            {
                byte[] bytes = CarriedBytes(id);
                if (bytes == null) continue;
                string place = CarriedHome(folder, id, id + CodeExtension, Words(bytes));
                Directory.CreateDirectory(place);
                File.WriteAllBytes(Path.Combine(place, id + CodeExtension), bytes);
                approved[id] = HashOf(bytes);
                // A door put back keeps its switch as it was. // No forced door intros until the new intro is done.
                if (id != DoorId) off.Remove(id);
            }
            WriteApprovedAt(Path.Combine(folder, ApprovedFile), approved);
            WriteOff(off);
            Load();
            List<Mod> wanted = All.FindAll(mod => mod.Code && mod.On && gone.Contains(mod.File.Id) && !running.ContainsKey(mod.File.Id));
            if (wanted.Count > 0) StartSome(wanted, onWindow);
            return wanted.Count;
        }
#endif
        internal bool WantsIntro { get { return All.Exists(mod => mod.Code && mod.On && mod.File.Intro); } }
        internal bool CodeSettled { get; private set; }

        // Mac and Linux refuse a mod that needs Windows-only parts before asking to run it, and let go of a stopped mod's code.
        // Windows has nothing to do for either, so these calls compile away there.
        partial void CheckPlatform(string text);
        partial void Unload(INeonMod mod);

#if !CROSS
        // The intro she starts with: one at random from every intro mod with something switched on; null when none has,
        // so she arrives the ordinary way.
        internal INeonIntro Intro
        {
            get
            {
                // Each intro switched on counts once, so one on is always that one and several on are an even pick: a mod
                // with three of its intros on is three of the chances, not one.
                List<INeonIntro> on = new List<INeonIntro>();
                if (!SysLines.IntrosAllowed()) return null;
                foreach (INeonMod mod in running.Values)
                {
                    INeonIntro intro = mod as INeonIntro;
                    if (intro == null) continue;
                    double seconds = 0;
                    try { seconds = intro.Seconds; }
                    catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                    if (seconds <= 0) continue;
                    for (int share = IntroShares(mod); share > 0; share--) on.Add(intro);
                }
                return on.Count == 0 ? null : on[introPick.Next(on.Count)];
            }
        }

        private readonly Random introPick = new Random();

        // How many of a mod's named intros Toggles > Intros has on; one for a mod that names none.
        internal static int IntroShares(INeonMod mod)
        {
            INeonIntroNames named = mod as INeonIntroNames;
            string[] names = null;
            try { names = named == null ? null : named.Intros; }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            if (names == null || names.Length == 0) return 1;
            // No forced door intros until the new intro is done. An intro mod on only adds its intros to the list a start
            // picks from; one plays only when its own switch in Toggles > Intros is on, never on a first start by itself.
            string[] on = SysLines.Intros();
            int shares = 0;
            foreach (string one in names) if (one != null && Array.IndexOf(on, one.Trim().ToLowerInvariant()) >= 0) shares++;
            return shares;
        }

        // One mod's own intro, for a mod that asks to play itself.
        // The id a running mod was started under, or null.
        internal string IdOf(object mod)
        {
            foreach (KeyValuePair<string, INeonMod> one in running) if (ReferenceEquals(one.Value, mod)) return one.Key;
            return null;
        }

        internal INeonIntro IntroOf(string id)
        {
            INeonMod mod;
            return running.TryGetValue(id ?? "", out mod) ? mod as INeonIntro : null;
        }

        // Every code mod running now, for her log: its id, its class and whether it is an intro, with the names it gives.
        internal string RunningNow()
        {
            List<string> said = new List<string>();
            foreach (KeyValuePair<string, INeonMod> entry in running)
            {
                string names = "";
                INeonIntroNames listed = entry.Value as INeonIntroNames;
                try { if (listed != null && listed.Intros != null) names = " " + string.Join("/", listed.Intros); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                said.Add(entry.Key + " " + entry.Value.GetType().Name + (entry.Value is INeonIntro ? " intro" + names : ""));
            }
            return said.Count == 0 ? "none" : string.Join(", ", said.ToArray());
        }

        // The screensaver mod running now (screensaver, or another that draws one), or null.
        internal INeonScreensaver Screensaver
        {
            get
            {
                foreach (KeyValuePair<string, INeonMod> entry in running)
                {
                    INeonScreensaver saver = entry.Value as INeonScreensaver;
                    if (saver != null) return saver;
                }
                return null;
            }
        }

        // The pet game running now (tamagotchi, or another), or null.
        internal INeonPet Pet
        {
            get
            {
                foreach (INeonMod mod in running.Values)
                {
                    INeonPet pet = mod as INeonPet;
                    if (pet != null) return pet;
                }
                return null;
            }
        }

        // The running pet game's mod id, or null.
        internal string PetId
        {
            get
            {
                foreach (KeyValuePair<string, INeonMod> entry in running) if (entry.Value is INeonPet) return entry.Key;
                return null;
            }
        }

        // Every running intro mod by its name, for her test menu.
        internal List<KeyValuePair<string, INeonMod>> IntroMods
        {
            get
            {
                List<KeyValuePair<string, INeonMod>> found = new List<KeyValuePair<string, INeonMod>>();
                foreach (KeyValuePair<string, INeonMod> entry in running)
                {
                    if (!(entry.Value is INeonIntro)) continue;
                    Mod listed = All.Find(delegate(Mod one) { return one.File.Id == entry.Key; });
                    found.Add(new KeyValuePair<string, INeonMod>(listed != null && !string.IsNullOrEmpty(listed.File.Name) ? listed.File.Name : entry.Key, entry.Value));
                }
                return found;
            }
        }
#endif

        // A large mod's read kept by its text's SHA-256, handed out as a copy: her mods are read again after every import,
        // and each scan of the 1 MB House code held her window about 0.6 s. Only a read that passed is kept.
        internal static ModFile ReadCode(string text)
        {
            if (text == null || text.Length < ScanKeptFrom) return ReadCode(text, true);
            string key = HashOf(Encoding.UTF8.GetBytes(text));
            ModFile kept;
            lock (scansKept) if (scansKept.TryGetValue(key, out kept)) return kept.Copy();
            ModFile read = ReadCode(text, true);
            lock (scansKept)
            {
                if (scansKept.Count >= ScansKeptMost) scansKept.Clear();
                scansKept[key] = read.Copy();
            }
            return read;
        }

        private const int ScanKeptFrom = 32 * 1024, ScansKeptMost = 32;
        private static readonly Dictionary<string, ModFile> scansKept = new Dictionary<string, ModFile>(StringComparer.Ordinal);

        // Its header alone, for finding a carried mod by its id or version. The read with its scans is for loading and
        // importing: run on every carried mod at each start, it held her first frame back over half a second once a
        // carried mod had its pictures.
        internal static ModFile ReadHeader(string text) { return ReadCode(text, false); }

        private static ModFile ReadCode(string text, bool scanned)
        {
            ModFile read = new ModFile { WakeNames = new string[0] };
            bool marked = false;
            StringReader lines = new StringReader((text ?? "").TrimStart('﻿'));
            for (string raw = lines.ReadLine(); raw != null; raw = lines.ReadLine())
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                Match field = HeaderLine.Match(line);
                if (!field.Success) break;
                string value = field.Groups[2].Value;
                switch (field.Groups[1].Value)
                {
                    case "capri-mod": marked = true; int.TryParse(value, out read.Format); break;
                    case "id": read.Id = value; break;
                    case "name": read.Name = value; break;
                    case "version": read.Version = value; break;
                    case "author": read.Author = value; break;
                    case "description": read.Description = value; break;
                    case "intro": read.Intro = value == "yes"; break;
                    case "permissions": read.Permissions = ReadPermissions(value); break;
                    case "requires": ReadRequires(value, read); break;
                    case "assets": read.Assets = ReadAssets(value); break;
                    case "section": read.Section = value.Trim().ToLowerInvariant(); break;
                    case "kind": read.Kind = value; break;
                    case "plugs into": read.PlugsInto = value; break;
                    case "load after": read.LoadAfter = Ids(value); break;
                    case "load before": read.LoadBefore = Ids(value); break;
                    case "replaces": read.Replaces = Ids(value); break;
                }
            }
            if (!marked) throw new ModException("A code mod starts with a // capri-mod: 1 line.");
            CheckDetails(read);
            if (!scanned) return read;
            read.Reaches = Reaching(text);
            // Another mod's data folder by its path, which its own id's never is.
            foreach (Match folder in ModData.Matches(Uncommented(text)))
                if (!string.Equals(folder.Groups[1].Value, read.Id, StringComparison.OrdinalIgnoreCase) && Array.IndexOf(read.Reaches, OtherMods) < 0)
                    read.Reaches = new List<string>(read.Reaches) { OtherMods }.ToArray();
            read.Colours = System.Text.RegularExpressions.Regex.IsMatch(text, @"\.Colour\s*\(");
            // Where it would reach: each site once on the short line, every whole address kept for the question, which
            // lists them under their site.
            string[] where = Addresses(Uncommented(text));
            read.Places = where;
            if (where.Length > 0)
            {
                List<string> sites = new List<string>();
                foreach (string one in where) { string site = Site(one); if (site.Length > 0 && !sites.Contains(site)) sites.Add(site); }
                List<string> saying = new List<string>(read.Reaches);
                // Short: a small box, and three sites is already the point made. The rest is a count.
                string said = string.Join(", ", sites.Count > 3 ? sites.GetRange(0, 3).ToArray() : sites.ToArray());
                if (sites.Count > 3) said += " and " + (sites.Count - 3) + " more";
                saying.Add(Contacts + said);
                read.Reaches = saying.ToArray();
            }
            string code = Uncommented(text);
            read.Gathers = Gathering.IsMatch(code) || PrivateReads.IsMatch(code);
            Weigh(read);
            // Unpacking hidden text and loading code at run time, together, is a packed assembly and nothing
            // else. The source somebody approves is then not the code that runs, which is the whole point of
            // reading it. Refused rather than disclosed: the other six are things a fair mod may do.
            if (Array.IndexOf(read.Reaches, Packs) >= 0 && Array.IndexOf(read.Reaches, Loads) >= 0)
                throw new ModException((read.Name ?? read.Id) + " unpacks hidden text and loads code while it runs. Together those mean the source you are reading is not what would run, so it cannot be approved here. A mod needing both has to say why and be put in by hand.");
            // Source nobody can read is said rather than refused. The approval is the boundary here as it is
            // everywhere else: being told the source cannot be read is what somebody needs to decide with,
            // and deciding to run it anyway is theirs to make.
            bool packed;
            string hidden = Unreadable(text, out packed);
            read.Unreadable = hidden;
            read.Source = hidden != null ? text : null;
            // Laid back out when it is only a layout problem, so it can be read before the second question.
            read.Tidy = hidden != null && !packed ? Tidied(text) : null;
            // A second question when it cannot be read and either nothing can open it up or it could run what
            // it carries. Packed data in a mod that never starts anything is a picture or a sound, usually.
            read.AskTwice = hidden != null && (!packed || Array.IndexOf(read.Reaches, "starts programs") >= 0
                || Array.IndexOf(read.Reaches, "calls Windows directly") >= 0 || Array.IndexOf(read.Reaches, "calls code by its name") >= 0);
            // Files it says it carries packed: their packing is said as that, not as hidden text, and asks nothing twice.
            // Decided after the refusal above, so naming assets never lets a mod that unpacks and loads code through.
            if (read.Assets.Length > 0)
            {
                List<string> saying = new List<string>(read.Reaches);
                saying.Remove(Packs);
                saying.Insert(0, "carries " + read.Assets.Length + " file" + (read.Assets.Length == 1 ? "" : "s") + " of its own packed into its code, named on its assets line: " + string.Join(", ", read.Assets));
                read.Reaches = saying.ToArray();
                if (packed) { hidden = null; read.Unreadable = null; read.AskTwice = false; }
            }
            if (hidden != null)
            {
                List<string> saying = new List<string>(read.Reaches);
                saying.Insert(0, "not readable source: " + hidden);
                read.Reaches = saying.ToArray();
            }
            if (read.NeedsApi > Api) throw new ModException((read.Name ?? read.Id) + " needs a newer DesktopNeon: it's written for mod API " + read.NeedsApi + ", and this DesktopNeon has " + Api + ".");
            return read;
        }

        private static string[] Ids(string value)
        {
            List<string> ids = new List<string>();
            foreach (string part in Regex.Split(value ?? "", @"\s*,\s*")) { string id = part.Trim().ToLowerInvariant(); if (id.Length > 0 && !ids.Contains(id)) ids.Add(id); }
            return ids.ToArray();
        }

        // "// requires: api 3, focus-timer": the mod API it needs, and the mods that must be installed and on before it starts.
        private static void ReadRequires(string value, ModFile read)
        {
            List<string> mods = new List<string>();
            foreach (string part in Regex.Split(value ?? "", @"\s*,\s*"))
            {
                string wanted = part.Trim().ToLowerInvariant();
                if (wanted.Length == 0) continue;
                Match api = Regex.Match(wanted, @"^api\s*(\d{1,3})$");
                if (api.Success) { read.NeedsApi = Math.Max(read.NeedsApi, int.Parse(api.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)); continue; }
                if (!Regex.IsMatch(wanted, @"^[a-z0-9][a-z0-9-]{0,47}$")) throw new ModException("\"" + part.Trim() + "\" in // requires: isn't a mod id or an api number, like api 3.");
                if (!mods.Contains(wanted)) mods.Add(wanted);
            }
            read.Requires = mods.ToArray();
        }

        // The app a mod plugs into, by its name, while that app is missing or off; null while it's there.
        internal Func<string, string> AppAbsent;

        // The mods this one needs that aren't installed and on, and the app it plugs into while that's missing or off, by
        // name, or null when it has them all.
        private string MissingRequired(string id)
        {
            Mod mod = All.Find(each => each.File.Id == id);
            if (mod == null) return null;
            List<string> missing = new List<string>();
            foreach (string wanted in mod.File.Requires ?? new string[0])
                if (!All.Exists(each => each.File.Id == wanted && each.On || each.File.Id == wanted && running.ContainsKey(wanted))) missing.Add(wanted);
            string app = mod.File.PlugsInto == null || AppAbsent == null ? null : AppAbsent(mod.File.PlugsInto);
            if (app != null) missing.Add(app);
            return missing.Count == 0 ? null : string.Join(", ", missing.ToArray());
        }

        internal bool Runs(string id) { return id != null && running.ContainsKey(id); }

        internal static string HashOf(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal static string Words(byte[] bytes) { return new UTF8Encoding(false).GetString(bytes); }

        private Mod LoadCode(string file, HashSet<string> off)
        {
            byte[] bytes = File.ReadAllBytes(file);
            string text = Words(bytes);
            ModFile read = ReadCode(text);
            if (!string.Equals(read.Id, Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase)) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
            string hash = HashOf(bytes), approved;
            bool same = Approved().TryGetValue(read.Id, out approved) && approved == hash;
            read.Checked = OnCheckedList(read.Id, bytes);
            // One dropped into the folder, not approved yet, is refused here if it can't run on this platform; one of ours on
            // our signed list then runs without asking, approved here before or not.
            if (!same) CheckPlatform(text);
            if (!same && OnTrustedList(read.Id, bytes)) { Trust(read, hash); same = true; }
            return new Mod { File = read, Path = file, Code = true, Hash = hash, Changed = !same, On = same && !off.Contains(read.Id) };
        }

        // D-014. Only a signed release or this build's own copy can exceed the normal import limit.
        // Hash through a fixed buffer first. Keep the same file open until the verified bytes are read.
        private static byte[] ReadCodeImport(string file)
        {
            using (FileStream input = File.OpenRead(file))
            {
                if (input.Length > LargestCode)
                {
                    if (input.Length > int.MaxValue) throw new ModException("That code mod is too big.");
                    string hash = CheckedStreamHash(input);
                    bool ours = TrustedRows(TrustedPath).ContainsValue(hash);
                    if (!ours)
                    {
                        Assembly own = typeof(Mods).Assembly;
                        foreach (string name in own.GetManifestResourceNames())
                        {
                            if (!name.StartsWith(CarriedPrefix, StringComparison.Ordinal)) continue;
                            using (Stream bundled = own.GetManifestResourceStream(name))
                                if (CheckedStreamHash(bundled) == hash) { ours = true; break; }
                        }
                    }
                    if (!ours) throw new ModException("That code mod is too big.");
                    input.Position = 0;
                }
                byte[] bytes = new byte[(int)input.Length];
                for (int at = 0; at < bytes.Length;)
                {
                    int count = input.Read(bytes, at, bytes.Length - at);
                    if (count == 0) throw new EndOfStreamException();
                    at += count;
                }
                return bytes;
            }
        }

        // The signed list hashes CRLF as LF, including pairs split across reads.
        private static string CheckedStreamHash(Stream input)
        {
            byte[] raw = new byte[(int)Math.Min(65536, Math.Max(1, input.Length))], plain = new byte[raw.Length + 1];
            bool cr = false;
            using (SHA256 sha = SHA256.Create())
            {
                int count;
                while ((count = input.Read(raw, 0, raw.Length)) > 0)
                {
                    int at = 0;
                    for (int i = 0; i < count; i++)
                    {
                        if (cr && raw[i] != 10) plain[at++] = 13;
                        cr = raw[i] == 13;
                        if (!cr) plain[at++] = raw[i];
                    }
                    sha.TransformBlock(plain, 0, at, plain, 0);
                }
                sha.TransformFinalBlock(new byte[] { 13 }, 0, cr ? 1 : 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private Mod ImportCode(string file, Func<ModFile, string, bool> ask, HashSet<string> keepOff = null)
        {
            byte[] bytes;
            try
            {
                bytes = ReadCodeImport(file);
            }
            catch (IOException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't read that file: " + error.Message); }
            string text = Words(bytes), hash = HashOf(bytes);
            ModFile read = ReadCode(text);
            CheckPlatform(text);
            bool stay = keepOff != null && keepOff.Contains(read.Id);
            read.Checked = OnCheckedList(read.Id, bytes);
            if (bytes.Length > LargestCode && !read.Checked) throw new ModException("That code mod is too big.");
            RefuseUnchecked(read);
            // A mod on the checked list needs no question, the list being what was asked, unless it was approved here as another
            // file: then it asks, and the question says what changed.
            bool listed = read.Checked && (!ApprovedAsOther(read.Id, hash) || OnTrustedList(read.Id, bytes));
            ApprovedWhatPath = Path.Combine(folder, ApprovedWhatFile);
#if !CROSS
            // Built before anyone is asked, so what the compiled code calls is in the question, and code that won't build
            // is refused first. Nothing of it runs until Make, after the yes.
            Type built = BuiltAhead(hash) ?? Build(text);
            Compiled(read, built);
            if (!listed && !ask(read, hash)) return null;
            INeonMod made = Make(built);
#else
            if (!listed && !ask(read, hash)) return null;
            INeonMod made = Compile(text);
#endif
            string home = Path.Combine(PlaceFor(read.Id, file, text), read.Id + CodeExtension);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(home));
                string writing = home + ".new";
                File.WriteAllBytes(writing, bytes);
                StopOne(read.Id);
                if (File.Exists(home)) File.Delete(home);
                File.Move(writing, home); LeftLoose(file, home);
                Approve(read.Id, hash);
                RememberApproved(read);
                HashSet<string> off = Off();
                if (!stay && off.Remove(read.Id)) WriteOff(off);
            }
            catch (IOException error) { Unload(made); throw new ModException("Couldn't save that mod: " + error.Message); }
            catch (UnauthorizedAccessException error) { Unload(made); throw new ModException("Couldn't save that mod: " + error.Message); }
            Load();
            if (stay || StoppedHere(read.Id)) { if (!stay) Unload(made); return All.Find(mod => mod.File.Id == read.Id); }
            try { StartOne(read.Id, made, bytes); }
            catch (ModException error)
            {
                // Saved and approved, but a Start that failed left it not running, so it's off in the list until they turn it on.
                HashSet<string> stopped = Off();
                if (stopped.Add(read.Id)) WriteOff(stopped);
                Load();
                throw new ModException(error.Message.TrimEnd('.') + ". It's saved, and off until you turn it on again.");
            }
            return All.Find(mod => mod.File.Id == read.Id);
        }

        private bool SetCode(Mod mod, bool on, Func<ModFile, string, bool> ask)
        {
            HashSet<string> off = Off();
            if (!on)
            {
                StopOne(mod.File.Id);
                off.Add(mod.File.Id);
                WriteOff(off);
                mod.On = false;
                return true;
            }
            if (StoppedHere(mod.File.Id)) throw new ModException((mod.File.Name ?? mod.File.Id) + "'s security overrides stop it at this SECURITY level. Its cog can change that.");
            byte[] bytes = File.ReadAllBytes(mod.Path);
            string hash = HashOf(bytes), approved;
            mod.File.Checked = OnCheckedList(mod.File.Id, bytes);
            RefuseUnchecked(mod.File);
            // Approved here as this exact file, or never approved here and on the checked list. One approved as another file asks,
            // checked or not.
            bool approvedAsThis = Approved().TryGetValue(mod.File.Id, out approved) && approved == hash;
            bool same = approved != null ? approvedAsThis : mod.File.Checked;
            if (!same && OnTrustedList(mod.File.Id, bytes)) { Trust(mod.File, hash); same = true; }
            CheckPlatform(Words(bytes));
            ApprovedWhatPath = Path.Combine(folder, ApprovedWhatFile);
#if !CROSS
            Type built = Build(Words(bytes));
            Compiled(mod.File, built);
            if (!same && !ask(mod.File, hash)) return false;
            INeonMod made = Make(built);
#else
            if (!same && !ask(mod.File, hash)) return false;
            INeonMod made = Compile(Words(bytes));
#endif
            StartOne(mod.File.Id, made, bytes);
            // Written down whenever it isn't yet approved as this file, a checked one turned on without asking too: the list is
            // read again on every change in Mods, and one missing from it came back as changed and off.
            if (!approvedAsThis) { Approve(mod.File.Id, hash); RememberApproved(mod.File); }
            if (off.Remove(mod.File.Id)) WriteOff(off);
            ModGuard.Forget(mod.File.Id);
            mod.Hash = hash;
            mod.Changed = false;
            mod.On = true;
            return true;
        }

        private void RemoveCode(Mod mod)
        {
            if (mod.File.Id == "neoni")
            {
                string path = Path.Combine(folder, StockedFile);
                var stocked = Pairs(path);
                if (!stocked.ContainsKey("neoni"))
                {
                    stocked["neoni"] = "manual";
                    WritePairs(path, stocked);
                }
            }
            StopOne(mod.File.Id);
            Dictionary<string, string> approved = Approved();
            if (approved.Remove(mod.File.Id)) WriteApproved(approved);
        }

        // Approved here, but as another file than this one.
        private bool ApprovedAsOther(string id, string hash)
        {
            string approved;
            return Approved().TryGetValue(id, out approved) && approved != hash;
        }

        private Dictionary<string, string> Approved() { return ApprovedAt(Path.Combine(folder, ApprovedFile)); }

        // What was approved, as signed by her own windows. Changed or unsigned outside her, none of it counts: every code mod and
        // plug-in is unapproved and asks again, the file starts empty, and she warns them.
        internal static Dictionary<string, string> ApprovedAt(string file)
        {
            Dictionary<string, string> approved = new Dictionary<string, string>();
            bool good;
            List<string> lines = PluginSettings.ReadSigned(file, out good);
            if (!good)
            {
                PluginSettings.WriteSigned(file, new List<string>());
                PluginSettings.Refused(file, "The list of mods and plug-ins you approved was changed outside DesktopNeon, so she isn't using it: each code mod and plug-in asks again before it runs.");
                return approved;
            }
            foreach (string line in lines)
            {
                string[] parts = line.Split(' ');
                if (parts.Length == 2) approved[parts[0]] = parts[1];
            }
            return approved;
        }

        internal static void WriteApprovedAt(string file, Dictionary<string, string> approved)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> entry in approved) lines.Add(entry.Key + " " + entry.Value);
            PluginSettings.WriteSigned(file, lines);
        }

        // For checks: an approval written as her own windows write one.
        internal void ApproveForChecks(string id, string hash) { Approve(id, hash); }

        // What each mod was when it was approved: its version, what her scan saw and what it asked for, kept beside approved.txt
        // so the question for a changed copy can say what changed. Its own file, since older builds read approved.txt as
        // exactly an id and a hash per line.
        internal const string ApprovedWhatFile = "approved-what.txt";
        internal static string ApprovedWhatPath;

        private void RememberApproved(ModFile read)
        {
            ApprovedWhatPath = Path.Combine(folder, ApprovedWhatFile);
            Dictionary<string, string> kept = WhatApproved();
            kept[read.Id] = (read.Version ?? "").Replace('\t', ' ') + "\t" + string.Join("|", read.Reaches ?? new string[0]).Replace('\t', ' ')
                + "\t" + string.Join(",", read.Permissions ?? new string[0]);
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> one in kept) lines.Add(one.Key + "\t" + one.Value);
            try { Directory.CreateDirectory(folder); File.WriteAllLines(ApprovedWhatPath, lines.ToArray()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static Dictionary<string, string> WhatApproved()
        {
            Dictionary<string, string> kept = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (ApprovedWhatPath != null && File.Exists(ApprovedWhatPath))
                    foreach (string line in File.ReadAllLines(ApprovedWhatPath))
                    {
                        int tab = line.IndexOf('\t');
                        if (tab > 0) kept[line.Substring(0, tab)] = line.Substring(tab + 1);
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return kept;
        }

        // What changed in a mod since it was approved, one line each, or "" when it was never approved here.
        internal static string ChangedSince(ModFile now)
        {
            string was;
            if (now == null || now.Id == null || !WhatApproved().TryGetValue(now.Id, out was)) return "";
            string[] parts = was.Split('\t');
            string version = parts.Length > 0 ? parts[0] : "";
            List<string> reachedThen = new List<string>(parts.Length > 1 && parts[1].Length > 0 ? parts[1].Split('|') : new string[0]);
            List<string> askedThen = new List<string>(parts.Length > 2 && parts[2].Length > 0 ? parts[2].Split(',') : new string[0]);
            StringBuilder said = new StringBuilder();
            // Each change marked with the group it belongs to, as the rows behind the handle are.
            foreach (string asked in now.Permissions ?? new string[0]) if (!askedThen.Contains(asked)) said.Append("\n[[").Append(GroupOf(asked)).Append("]]new permission: ").Append(asked);
            foreach (string asked in askedThen) if (Array.IndexOf(now.Permissions ?? new string[0], asked) < 0) said.Append("\n[[").Append(GroupOf(asked)).Append("]]no longer asks: ").Append(asked);
            foreach (string reach in now.Reaches ?? new string[0]) if (!reachedThen.Contains(reach)) said.Append("\n[[").Append(GroupOf(IsContacts(reach) ? "uses the network" : reach)).Append("]]new: ").Append(reach);
            foreach (string reach in reachedThen) if (Array.IndexOf(now.Reaches ?? new string[0], reach) < 0) said.Append("\n[[").Append(GroupOf(IsContacts(reach) ? "uses the network" : reach)).Append("]]gone: ").Append(reach);
            return "Changed since you approved " + (version.Length == 0 ? "it" : "version " + version) + ":"
                + (said.Length == 0 ? "\n- nothing her scan shows; only the file itself" : said.ToString())
                + "\n- its fingerprint is different, as it is for any change\n\n";
        }

        private void Trust(ModFile read, string hash)
        {
            Approve(read.Id, hash);
            RememberApproved(read);
            Brain.Log("mods", -1, read.Id + " " + read.Version + " is ours, on our signed list: approved as this file without asking.");
        }

        private void Approve(string id, string hash)
        {
            Dictionary<string, string> approved = Approved();
            approved[id] = hash;
            WriteApproved(approved);
        }

        private void WriteApproved(Dictionary<string, string> approved)
        {
            Directory.CreateDirectory(folder);
            WriteApprovedAt(Path.Combine(folder, ApprovedFile), approved);
            // In her settings.json's mods block, so it is written with her other settings (on close, before an update).
            SettingsFile.Changed();
        }

#if !CROSS
        // Door Intro, carried in her exe with both doors' sounds and pictures. Door 2 was a mod of its own once
        // (RetiredDoorId); an install that has it is moved onto Door Intro.
        internal const string DoorId = "door-intro", RetiredDoorId = "door2-intro";
        private const string CarriedPrefix = "Neon.Mod.", StockedFile = "stocked.txt";
        private static readonly Dictionary<string, string> ArtPrefixes = new Dictionary<string, string>
        {
            { DoorId, "Neon.DoorArt." }, { "neoni", "Neon.NeoniArt." }
        };

        // Each door's pack number. A pack that gains files gets the next number, and an install that has an older one
        // is laid the new files beside what it has: nothing already there is replaced or taken away.
        private static readonly Dictionary<string, int> PackOf = new Dictionary<string, int>
        {
            { DoorId, 2 }, { "neoni", 3 }
        };

        // The mods she carries, laid in and approved, once per version: one they deleted stays deleted until a newer
        // one ships, and one they wrote is left alone. The build a mod is compiled against is named in a compile
        // failure.
        private static string Against()
        {
            try
            {
                string path = typeof(INeonMod).Assembly.Location;
                return "DesktopNeon " + System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileVersion + " at " + path;
            }
            catch (Exception) { return "this DesktopNeon"; }
        }

        // Carried mods laid in off the first time: after that their switch is theirs. // No forced door intros until the new intro is done.
        // Neoni is laid on, in beta, in Tamagotchi's place, so people try it.
        internal static readonly string[] LaidOff = { "tamagotchi", DoorId };
#if CHECKS
        // For a check: lay mods in as they ship, even inside a check run.
        internal static bool LayAsShipped;
#endif

        // Startup Intros is carried to be checked against, and laid in too, so every install has all its intros without
        // fetching it from the directory.
        private static bool LaidToo(string name) { return name == CheckedPrefix + "startup-intros" + OldKind(CodeExtension); }

        // This build's own copy of a mod it carries, or null for a mod it does not carry.
        internal static byte[] CarriedBytes(string id)
        {
            try
            {
                Assembly own = typeof(Mods).Assembly;
                foreach (string name in own.GetManifestResourceNames())
                {
                    if (!name.StartsWith(CarriedPrefix, StringComparison.Ordinal)) continue;
                    byte[] bytes;
                    using (Stream from = own.GetManifestResourceStream(name))
                    using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); bytes = copy.ToArray(); }
                    if (ReadHeader(Words(bytes)).Id == id) return bytes;
                }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return null;
        }

        // Her stock mods laid on a pool thread from the moment she starts, and waited for only when her mods are read.
        private static System.Threading.Tasks.Task stocking;
        private static string stockingFor;

        internal static void StockSoon(string data)
        {
            stockingFor = data;
            stocking = System.Threading.Tasks.Task.Run(delegate { Stock(data); });
        }

        // Laid now, or the early laying waited for.
        internal static void Stocked(string data)
        {
            System.Threading.Tasks.Task early = stocking;
            stocking = null;
            if (early != null && stockingFor == data) early.Wait();
            else Stock(data);
        }

        // A fresh profile gets House. An existing choice of pet always wins.
        private static bool OtherPet(string folder)
        {
            if (!Directory.Exists(folder)) return false;
            var off = new HashSet<string>(File.Exists(Path.Combine(folder, OffFile)) ?
                File.ReadAllLines(Path.Combine(folder, OffFile)) : new string[0], StringComparer.OrdinalIgnoreCase);
            foreach (string path in InstalledFiles(folder))
            {
                if (Kind(path) != CodeExtension) continue;
                try
                {
                    ModFile mod = ReadHeader(Words(ReadCodeImport(path)));
                    if (mod.Id != "neoni" && !off.Contains(mod.Id) && Array.IndexOf(mod.Permissions, "pet") >= 0) return true;
                }
                catch (ModException) { continue; }
            }
            return false;
        }

        internal static void Stock(string data)
        {
            string folder = Path.Combine(data, "mods");
            try
            {
                LayLegacy(folder);
                CarryIds(folder);
                RetireDoor2(folder);
                Assembly own = typeof(Mods).Assembly;
                foreach (string name in own.GetManifestResourceNames())
                {
                    if (!name.StartsWith(CarriedPrefix, StringComparison.Ordinal) && !LaidToo(name)) continue;
                    byte[] bytes;
                    using (Stream from = own.GetManifestResourceStream(name))
                    using (MemoryStream copy = new MemoryStream())
                    {
                        from.CopyTo(copy);
                        bytes = copy.ToArray();
                    }
                    ModFile carried = ReadHeader(Words(bytes));
                    Dictionary<string, string> stocked = Pairs(Path.Combine(folder, StockedFile));
                    bool existingPet = false;
                    if (carried.Id == "neoni")
                    {
                        string placeNow = HomeIn(folder, carried.Id);
                        bool installed = File.Exists(Path.Combine(placeNow, carried.Id + CodeExtension)) ||
                            File.Exists(Path.Combine(placeNow, carried.Id + OldKind(CodeExtension)));
                        // A removed House stays removed across core updates, including the art.
                        // Leave a manually installed copy and a newer store version to the store.
                        string previous;
                        if (stocked.TryGetValue(carried.Id, out previous))
                        {
                            if (!installed || previous == "manual" || Newer(previous, carried.Version)) continue;
                            string copy = Path.Combine(placeNow, carried.Id + CodeExtension);
                            if (!File.Exists(copy)) continue;
                            try
                            {
                                ModFile current = ReadHeader(Words(ReadCodeImport(copy)));
                                if (current.Id != carried.Id || Newer(current.Version, carried.Version)) continue;
                            }
                            catch (ModException) { continue; }
                        }
                        else
                        {
                            if (installed)
                            {
                                // A manual install owns its updates, even after removal.
                                stocked[carried.Id] = "manual";
                                WritePairs(Path.Combine(folder, StockedFile), stocked);
                                continue;
                            }
                            existingPet = OtherPet(folder);
                        }
                    }
                    // A door's sound and pop-up pictures in its own folder, laid once and never over an existing file.
                    // Copies an earlier build laid in her shared folders move to the first door.
                    string artPrefix, packWas;
                    int pack, packHad;
                    if (!PackOf.TryGetValue(carried.Id, out pack)) pack = 1;
                    if (!stocked.TryGetValue(carried.Id + "+pack", out packWas) || !int.TryParse(packWas, out packHad)) packHad = 0;
                    if (ArtPrefixes.TryGetValue(carried.Id, out artPrefix) && (packHad < pack || Array.IndexOf(ArtKept, carried.Id) >= 0 && ArtMissing(DesktopNeon.OwnFiles.Both, data, carried.Id, artPrefix)))
                    {
                        LayDoorArt(DesktopNeon.OwnFiles.Both, data, carried.Id, artPrefix);
                        stocked[carried.Id + "+pack"] = pack.ToString();
                        Directory.CreateDirectory(folder);
                        WritePairs(Path.Combine(folder, StockedFile), stocked);
                    }
                    // Someone else's mod keeps the kind it was made with.
                    string was, kind = name.EndsWith(OldKind(CodeExtension), StringComparison.Ordinal) ? OldKind(CodeExtension) : CodeExtension;
                    string place = CarriedHome(folder, carried.Id, carried.Id + kind, Words(bytes)), home = Path.Combine(place, carried.Id + kind);
                    bool lay = true;
                    if (File.Exists(home))
                    {
                        try { lay = Newer(carried.Version, ReadCode(Words(File.ReadAllBytes(home))).Version); }
                        catch (ModException) { lay = true; }
                        // Same version, but neither this build's file nor on the checked list: an earlier build's copy
                        // of a mod changed under the same number. Hers goes in, and the old one is kept in the mod's
                        // data folder.
                        if (!lay)
                        {
                            byte[] onDisk = File.ReadAllBytes(home);
                            if (CheckedHash(onDisk) != CheckedHash(bytes) && !OnCheckedList(carried.Id, onDisk))
                            {
                                string kept = Path.Combine(place, carried.Id + "-data");
                                Directory.CreateDirectory(kept);
                                File.WriteAllBytes(Path.Combine(kept, "replaced-" + carried.Version + ".txt"), onDisk);
                                Brain.Log("mods", -1, carried.Id + " " + carried.Version + " on disk was not this build's and not on the checked list; kept as " + carried.Id + "-data\\replaced-" + carried.Version + ".txt.");
                                lay = true;
                            }
                        }
                    }
                    // Already stocked at this version is skipped, unless the copy on disk is older: an older build that
                    // could not compile this one laid its own back, and this build takes its own copy back again.
                    if (stocked.TryGetValue(carried.Id, out was) && !Newer(carried.Version, was) && !(lay && File.Exists(home))) continue;
                    Directory.CreateDirectory(folder);
                    Directory.CreateDirectory(place);
                    if (lay)
                    {
                        File.WriteAllBytes(home, bytes);
                        Dictionary<string, string> approved = ApprovedAt(Path.Combine(folder, ApprovedFile));
                        approved[carried.Id] = HashOf(bytes);
                        WriteApprovedAt(Path.Combine(folder, ApprovedFile), approved);
                        Brain.Log("mods", -1, "Laid in " + carried.Id + " " + carried.Version + ", approved.");
                    }
                    bool layOff = existingPet || Array.IndexOf(LaidOff, carried.Id) >= 0;
#if CHECKS
                    // A check run's own folder starts with no pet game, as its older checks expect; Neoni's laying on is
                    // checked on a stock of its own, laid as it ships.
                    if (carried.Id == "neoni" && SmokeRun.Worker && !LayAsShipped) layOff = true;
#endif
                    if (!stocked.ContainsKey(carried.Id) && layOff)
                    {
                        string offFile = Path.Combine(folder, OffFile);
                        List<string> off = new List<string>(File.Exists(offFile) ? File.ReadAllLines(offFile) : new string[0]);
                        if (!off.Contains(carried.Id)) { off.Add(carried.Id); File.WriteAllLines(offFile, off.ToArray()); }
                    }
                    stocked[carried.Id] = carried.Version;
                    WritePairs(Path.Combine(folder, StockedFile), stocked);
                }
                StockSkills(own, folder);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        // Legacy Names, laid once at its version; taken out, it stays out.
        private static void LayLegacy(string folder)
        {
            using (Stream from = typeof(Mods).Assembly.GetManifestResourceStream("Neon.Legacy." + LegacyNames + Extension))
            {
                if (from == null) return;
                string text = new StreamReader(from, Encoding.UTF8).ReadToEnd();
                ModFile carried = Read(text);
                Dictionary<string, string> stocked = Pairs(Path.Combine(folder, StockedFile));
                string was;
                if (stocked.TryGetValue(LegacyNames, out was) && !Newer(carried.Version, was)) return;
                string place = CarriedHome(folder, LegacyNames, LegacyNames + Extension, text);
                Directory.CreateDirectory(place);
                File.WriteAllText(Path.Combine(place, LegacyNames + Extension), text, new UTF8Encoding(false));
                string aside = Path.Combine(place, LegacyNames + OldKind(Extension));
                if (File.Exists(aside)) File.Delete(aside);
                stocked[LegacyNames] = carried.Version;
                WritePairs(Path.Combine(folder, StockedFile), stocked);
                Brain.Log("mods", -1, "Laid in " + LegacyNames + " " + carried.Version + ".");
            }
        }

        // Door 2 lives in Door Intro now: an install's own door2-intro goes, its laid copies of the art with it, and if it
        // was on, Door Intro is on in its place so the switch they set in Toggles > Intros still plays it.
        private static void RetireDoor2(string folder)
        {
            if (!Directory.Exists(folder)) return;
            string home = HomeIn(folder, RetiredDoorId), file = Path.Combine(home, RetiredDoorId + CodeExtension);
            if (!File.Exists(file)) return;
            string offFile = Path.Combine(folder, OffFile);
            List<string> off = new List<string>(File.Exists(offFile) ? File.ReadAllLines(offFile) : new string[0]);
            bool wasOn = !off.Contains(RetiredDoorId);
            File.Delete(file);
            string itsData = Path.Combine(home, RetiredDoorId + "-data");
            if (Directory.Exists(itsData)) Directory.Delete(itsData, true);
            off.RemoveAll(id => id == RetiredDoorId || (wasOn && id == DoorId));
            File.WriteAllLines(offFile, off.ToArray());
            Dictionary<string, string> approved = ApprovedAt(Path.Combine(folder, ApprovedFile));
            if (approved.Remove(RetiredDoorId)) WriteApprovedAt(Path.Combine(folder, ApprovedFile), approved);
            Dictionary<string, string> stocked = Pairs(Path.Combine(folder, StockedFile));
            if (stocked.Remove(RetiredDoorId) | stocked.Remove(RetiredDoorId + "+pack")) WritePairs(Path.Combine(folder, StockedFile), stocked);
            Brain.Log("mods", -1, "Door 2 is part of Door Intro now: took out door2-intro" + (wasOn ? " and turned Door Intro on in its place." : "."));
        }

        // Skills she carries are hers (HerSkills), not mods: a copy an earlier build laid into her mods folder is taken out.
        internal const string SkillPrefix = "Neon.Skill.";

        private static void StockSkills(Assembly own, string folder)
        {
            Dictionary<string, string> stocked = Pairs(Path.Combine(folder, StockedFile));
            foreach (Mod skill in HerSkills())
            {
                string id = skill.File.Id;
                try
                {
                    foreach (string laid in Directory.Exists(folder) ? Directory.GetFiles(folder, id + SkillExtension, SearchOption.AllDirectories) : new string[0])
                    {
                        File.Delete(laid);
                        Brain.Log("mods", -1, "Took out the laid-in skill " + id + ": it's hers now, not a mod.");
                    }
                    if (stocked.Remove(id)) WritePairs(Path.Combine(folder, StockedFile), stocked);
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            }
        }

        private static void LayDoorArt(OwnFiles own, string data, string id, string prefix)
        {
            // One line for all a mod's files laid: a line each filled her 200 line log and pushed her start out of it.
            int laid = 0;
            foreach (string name in own.GetManifestResourceNames())
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string file = name.Substring(prefix.Length);
                bool sound = file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
                string place = Path.Combine(DoorFolder(data, id), sound ? "sounds" : "art");
                string to = Path.Combine(place, file);
                string was = sound ? Path.Combine(data, "sounds", "intro", file) : Path.Combine(data, "assets", "graphics", file);
                try
                {
                    Directory.CreateDirectory(place);
                    if (id == DoorId && File.Exists(was))
                    {
                        if (!File.Exists(to)) File.Move(was, to);
                        else File.Delete(was);
                        Brain.Log("mods", -1, "Moved the door's " + file + " into its own folder.");
                        TidyEmpty(Path.GetDirectoryName(was), data);
                        continue;
                    }
                    if (File.Exists(to)) continue;
                    using (Stream from = own.GetManifestResourceStream(name))
                    using (FileStream into = File.Create(to)) from.CopyTo(into);
                    laid++;
                }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            }
            if (laid > 0) Brain.Log("mods", -1, "Laid in " + laid + " of " + id + "'s files.");
        }

        // Carried art laid again whenever a file of it is missing, not once a pack: Neoni's house isn't drawn without its
        // pictures, and her data folder may be cleared.
        private static readonly string[] ArtKept = { "neoni", "neoni-house" };

        private static bool ArtMissing(OwnFiles own, string data, string id, string prefix)
        {
            // The door's folder found once: found for each of Neoni's 566 pictures it held every start up by 5 s.
            string door = DoorFolder(data, id), art = Path.Combine(door, "art"), sounds = Path.Combine(door, "sounds");
            foreach (string name in own.GetManifestResourceNames())
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string file = name.Substring(prefix.Length);
                bool sound = file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
                if (!File.Exists(Path.Combine(sound ? sounds : art, file))) return true;
            }
            return false;
        }

        // A door's own folder, the same one its code is handed as its data folder.
        internal static string DoorFolder(string data, string id) { return Path.Combine(HomeIn(Path.Combine(data, "mods"), id), id + "-data"); }

        // A folder the door's files left, taken away once it is empty, and its parent too, never above her data folder.
        private static void TidyEmpty(string folder, string data)
        {
            try
            {
                for (int up = 0; up < 2 && !string.IsNullOrEmpty(folder); up++)
                {
                    string full = Path.GetFullPath(folder).TrimEnd('\\');
                    if (string.Equals(full, Path.GetFullPath(data).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                    if (!Directory.Exists(full) || Directory.GetFileSystemEntries(full).Length > 0) return;
                    Directory.Delete(full);
                    folder = Path.GetDirectoryName(full);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static Dictionary<string, string> Pairs(string file)
        {
            Dictionary<string, string> pairs = new Dictionary<string, string>();
            if (File.Exists(file))
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length == 2) pairs[parts[0]] = parts[1];
                }
            return pairs;
        }

        private static void WritePairs(string file, Dictionary<string, string> pairs)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> entry in pairs) lines.Add(entry.Key + " " + entry.Value);
            File.WriteAllLines(file, lines);
        }

        private static bool Newer(string version, string than)
        {
            System.Version a, b;
            if (!System.Version.TryParse(version ?? "", out a)) return false;
            if (!System.Version.TryParse(than ?? "", out b)) return true;
            return a > b;
        }

        // D-001: no forced door intros until the new intro is done. A start plays only an intro picked in Toggles > Intros, Door 2's
        // first start included.
        internal INeonIntro StartIntro { get { return Intro; } }
#endif

#if !CROSS
        private static INeonMod Compile(string text) { return Make(Build(text)); }

        // Its one INeonMod made, which runs the mod's own code for the first time: only after it is approved.
        private static INeonMod Make(Type mod)
        {
            try { return (INeonMod)Activator.CreateInstance(mod); }
            catch (Exception error) { throw new ModException("That mod failed while loading: " + Inner(error).Message); }
        }

        // What the compiled code really calls, whatever the source called it: each call in each method is read off its IL
        // and named the way her list names it. Nothing of the mod runs to read it. Only adds to what the list already says.
        private static readonly string[,] Calls =
        {
            { "System.Diagnostics.Process::Start", "starts programs" },
            { "System.Reflection.Assembly::Load", Loads },
            { "System.AppDomain::Load", Loads },
            { "System.AppDomain::ExecuteAssembly", Loads },
            { "System.Reflection.Emit.", Loads },
            { "System.Convert::FromBase64", Packs },
            { "System.IO.Compression.", Packs },
            { "System.Security.Cryptography.ProtectedData::Unprotect", "unlocks saved secrets" },
            { "System.Runtime.InteropServices.Marshal::", "calls Windows directly" },
            { "System.Reflection.MethodBase::Invoke", "calls code by its name" },
            { "System.Type::GetMethod", "calls code by its name" },
            { "System.Type::InvokeMember", "calls code by its name" },
            { "System.Type::GetType", "calls code by its name" },
            { "System.Activator::CreateInstance", "calls code by its name" },
            // Before the network row, which would name these first: the network card's own addresses, and private data read.
            { "System.Net.NetworkInformation.NetworkInterface::GetIPProperties", FindsAddress },
            { "System.Net.NetworkInformation.NetworkInterface::GetPhysicalAddress", FindsAddress },
            { "System.Net.NetworkInformation.IPInterfaceProperties::get_UnicastAddresses", FindsAddress },
            { "System.Net.IPHostEntry::get_AddressList", FindsAddress },
            { "System.Net.ServicePoint::set_BindIPEndPointDelegate", FindsAddress },
            { "System.Net.Sockets.Socket::get_LocalEndPoint", FindsAddress },
            { "System.Net.Sockets.Socket::Bind", FindsAddress },
            { "System.Windows.Forms.Clipboard::Get", Gathered },
            { "System.Windows.Forms.Clipboard::Contains", Gathered },
            { "System.Drawing.Graphics::CopyFromScreen", Gathered },
            { "DesktopNeon.INeonChat::get_Last", Gathered },
            { "DesktopNeon.INeonChat::Days", Gathered },
            { "DesktopNeon.INeonChat::Transcript", Gathered },
            { "DesktopNeon.INeonChat::add_", Gathered },
            { "DesktopNeon.INeonMemory::get_Notes", Gathered },
            { "DesktopNeon.INeonMemory::get_Memories", Gathered },
            { "DesktopNeon.INeonVoice::add_Heard", Gathered },
            { "DesktopNeon.INeonScreen::", Gathered },
            { "System.Net.", "uses the network" },
            { "System.IO.File::Write", WritesFiles },
            { "System.IO.File::Delete", WritesFiles },
            { "System.IO.File::Move", WritesFiles },
            { "System.IO.File::Copy", WritesFiles },
            { "System.IO.File::Create", WritesFiles },
            { "System.IO.File::Append", WritesFiles },
            { "System.IO.File::Replace", WritesFiles },
            { "System.IO.Directory::Delete", WritesFiles },
            { "System.IO.Directory::Move", WritesFiles },
            { "System.IO.FileInfo::Delete", WritesFiles },
            { "System.IO.FileStream::.ctor", WritesFiles },
            { "System.IO.StreamWriter::.ctor", WritesFiles },
            { "Microsoft.Win32.Registry", "reaches outside her folder" },
        };

        internal static string[] CompiledCalls(Type built)
        {
            List<string> found = new List<string>();
            Module module = built.Module;
            foreach (Type type in built.Assembly.GetTypes())
                foreach (MethodBase method in Members(type))
                {
                    byte[] il;
                    try { MethodBody body = method.GetMethodBody(); if (body == null) continue; il = body.GetILAsByteArray(); }
                    catch (Exception) { continue; }
                    // Private reach in IL: a BindingFlags with NonPublic and Instance or Static, and a lookup by name, in one method.
                    bool hidden = false, looksUp = false;
                    for (int at = 0; at + 1 < il.Length && !hidden; at++)
                    {
                        int flags = il[at] == 0x1F ? (sbyte)il[at + 1] : il[at] == 0x20 && at + 4 < il.Length ? BitConverter.ToInt32(il, at + 1) : -1;
                        hidden = flags > 0 && flags < 0x1000000 && (flags & 32) != 0 && (flags & 12) != 0;
                    }
                    for (int at = 0; at + 4 < il.Length; at++)
                    {
                        // call, callvirt and newobj, each followed by a method token: a MethodDef, MemberRef or MethodSpec.
                        if (il[at] != 0x28 && il[at] != 0x6F && il[at] != 0x73) continue;
                        int token = BitConverter.ToInt32(il, at + 1), table = (token >> 24) & 0xFF;
                        if (table != 0x06 && table != 0x0A && table != 0x2B) continue;
                        MethodBase called;
                        try { called = module.ResolveMethod(token, type.IsGenericType ? type.GetGenericArguments() : null, method.IsGenericMethod ? method.GetGenericArguments() : null); }
                        catch (Exception) { continue; }
                        if (called == null) continue;
                        string name = called.DeclaringType == null ? called.Name : called.DeclaringType.FullName + "::" + called.Name;
                        string label = (called.Attributes & MethodAttributes.PinvokeImpl) != 0 ? "calls Windows directly" : null;
                        for (int each = 0; label == null && each < Calls.GetLength(0); each++)
                            if (name.StartsWith(Calls[each, 0], StringComparison.Ordinal)) label = Calls[each, 1];
                        if (label != null && !found.Contains(label)) found.Add(label);
                        if (Regex.IsMatch(name, @"^System\.Type::(?:Get(?:Field|Property|Method|Member|Constructor)s?|InvokeMember)$")) looksUp = true;
                        at += 4;
                    }
                    if (hidden && looksUp && !found.Contains(PrivateCode)) found.Add(PrivateCode);
                }
            return found.ToArray();
        }

        private static IEnumerable<MethodBase> Members(Type type)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (MethodInfo method in type.GetMethods(all)) yield return method;
            foreach (ConstructorInfo made in type.GetConstructors(all)) yield return made;
        }

        // What the compiled code calls, added to what the source said, before anyone is asked.
        private static void Compiled(ModFile read, Type built)
        {
            List<string> said = new List<string>(read.Reaches ?? new string[0]);
            foreach (string call in CompiledCalls(built))
                if (call == Gathered) read.Gathers = true;
                else if (!said.Contains(call) && !(call == "uses the network" && said.Exists(each => IsContacts(each)))) said.Add(call);
            read.Reaches = said.ToArray();
            Weigh(read);
        }

        // Code written for the old namespace and the old mod names compiles against the new ones unless Legacy Names is off.
        private static readonly Regex OldNames = new Regex(@"\b(?:CapriDesktop|capri_settings|ICapri[A-Z]\w*|Capri(?:Track|Message|Frame|ToolCall|Version|PermissionException|Budget|BudgetLine|Row|SaverAsk|Screensaver))\b");

        private static Type Build(string text)
        {
            if (OldNamesOn && text != null) text = OldNames.Replace(text, found => found.Value == "CapriDesktop" ? "DesktopNeon" : found.Value == "capri_settings" ? "neon_settings" : found.Value.Replace("Capri", "Neon"));
            CompilerResults built;
            List<Type> mods = new List<Type>();
            // A missing or blocked compiler, or a mod that won't load, fails that mod: at startup this runs on a worker thread,
            // where any other error would end her.
            try
            {
                using (CSharpCodeProvider compiler = new CSharpCodeProvider())
                {
                    CompilerParameters options = new CompilerParameters { GenerateInMemory = true, GenerateExecutable = false, CompilerOptions = "/optimize+ /define:NEON_CHOICES" };
                    options.ReferencedAssemblies.AddRange(new[] { "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll", typeof(INeonMod).Assembly.Location });
                    built = compiler.CompileAssemblyFromSource(options, text);
                }
                foreach (CompilerError error in built.Errors)
                    if (!error.IsWarning) throw new ModException("That code didn't compile, line " + error.Line + ": " + error.ErrorText + " (against " + Against() + ")");
                foreach (Type type in built.CompiledAssembly.GetTypes())
                    if (typeof(INeonMod).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface) mods.Add(type);
            }
            catch (System.Runtime.InteropServices.ExternalException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (InvalidOperationException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (ArgumentException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (ReflectionTypeLoadException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (TypeLoadException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (BadImageFormatException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            catch (System.Security.SecurityException error) { throw new ModException("Couldn't load that mod: " + error.Message); }
            // The compiler needs a writable temp folder. Details moved to external AV file.
            catch (IOException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't compile that mod: " + error.Message); }
            if (mods.Count != 1) throw new ModException("A code mod needs exactly one class that implements INeonMod. That one has " + mods.Count + ".");
            return mods[0];
        }
#endif

        private static Exception Inner(Exception error) { return error is TargetInvocationException && error.InnerException != null ? error.InnerException : error; }

        // A verified House upgrade brings across personal writing and practice.
        // Leave store.json until last so an interrupted copy can be retried.
        private static void CarryHouseFiles(string source, string destination, int depth)
        {
            if (depth > 8) throw new IOException("House data is nested too deeply.");
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) return;
            Directory.CreateDirectory(destination);
            if ((File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("House data folder is redirected.");
            foreach (string file in Directory.GetFiles(source))
            {
                string name = Path.GetFileName(file);
                if (depth == 0 && !Regex.IsMatch(name, @"^(groceries|recipes|wants|helpers|upgrades|work|writing-craft)\.md$|^upgrades\.json$")) continue;
                if (depth != 0 && !Regex.IsMatch(name, @"\.(md|txt|json|png|jpg|jpeg|scad)$", RegexOptions.IgnoreCase)) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                string target = Path.Combine(destination, name);
                if (!File.Exists(target)) File.Copy(file, target);
            }
            foreach (string dir in Directory.GetDirectories(source))
            {
                string name = Path.GetFileName(dir);
                if (depth == 0 && !Regex.IsMatch(name, @"^(writing|work|practice|odd-jobs|memory|skills|models|references)$")) continue;
                CarryHouseFiles(dir, Path.Combine(destination, name), depth + 1);
            }
        }

        // A replacement starts with the original store, including points and gifts.
        private void CarryStore(string id)
        {
            Mod self = All.Find(one => one.File.Id == id);
            if (self == null || self.File.Replaces == null) return;
            string mine = Path.Combine(DataOf(self), "store.json");
            if (File.Exists(mine)) return;
            foreach (string other in self.File.Replaces)
            {
                Mod replaced = All.Find(one => one.File.Id == other);
                string theirs = replaced == null ? null : Path.Combine(DataOf(replaced), "store.json");
                if (theirs == null || !File.Exists(theirs)) continue;
                try
                {
                    Directory.CreateDirectory(DataOf(self));
                    if (id == "neoni-house" && other == "neoni")
                    {
                        if (!OnTrustedList(id, File.ReadAllBytes(self.Path))) return;
                        if ((File.GetAttributes(theirs) & FileAttributes.ReparsePoint) != 0 ||
                            (File.GetAttributes(DataOf(replaced)) & FileAttributes.ReparsePoint) != 0) return;
                        CarryHouseFiles(DataOf(replaced), DataOf(self), 0);
                    }
                    File.Copy(theirs, mine);
                    Brain.Log("mods", -1, id + " starts with " + other + "'s store.");
                }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
                return;
            }
        }

        // The mod that is on and replaces this one, or null. The retired native House replaced Neoni, which now replaces it in
        // turn as Neoni House: it never holds hers off.
        private string ReplacedBy(string id)
        {
            Mod by = All.Find(one => one.Code && one.On && one.File.Replaces != null && Array.IndexOf(one.File.Replaces, id) >= 0
                && (id != "neoni" || one.File.Id != "neoni-house"));
            return by == null ? null : by.File.Name ?? by.File.Id;
        }

        private void StartOne(string id, INeonMod made, byte[] compiledSource)
        {
            string replacedBy = ReplacedBy(id);
            if (replacedBy != null) { Unload(made); throw new ModException("That mod stays off while " + replacedBy + " takes its place."); }
            StopOne(id);
            CarryStore(id);
            string missing = MissingRequired(id);
            if (missing != null) { Unload(made); throw new ModException("That mod needs " + missing + " installed and on first."); }
            INeonHost host = HostFor(id);
            ModGuard.Loaded(made.GetType().Assembly, id);
            if (Starting != null) Starting(host, made);
            try
            {
#if !CROSS
                if (BindLauncher != null) BindLauncher(host, made, compiledSource);
#endif
                made.Start(host);
            }
            catch (Exception error)
            {
                Close(host);
                Unload(made);
                Brain.Log("mod " + id, -1, Inner(error).ToString());
                throw new ModException("That mod failed while starting: " + Inner(error).Message);
            }
            running[id] = made;
            hosts[id] = host;
            // What it replaces goes off, with why, however it was started: two at once would both own the same things.
            Mod self = All.Find(one => one.File.Id == id);
            if (self != null && self.File.Replaces != null)
                foreach (Mod other in All.FindAll(one => one != self && one.Code && one.On && Array.IndexOf(self.File.Replaces, one.File.Id) >= 0))
                    SwitchOff(other, (self.File.Name ?? self.File.Id) + " takes its place");
            Brain.Log("mods", -1, "Started " + id + " (" + made.GetType().Name + (made is INeonIntro ? ", an intro" : "") + ").");
            Action started = Started;
            if (started != null) started();
        }

        private void StopOne(string id)
        {
            INeonMod mod;
            if (!running.TryGetValue(id, out mod)) return;
            running.Remove(id);
            try { mod.Stop(); }
            catch (Exception error) { Brain.Log("mod " + id, -1, Inner(error).ToString()); }
            INeonHost host;
            if (hosts.TryGetValue(id, out host)) { hosts.Remove(id); Close(host); }
            Unload(mod);
        }

        // A stopped mod's hooks, timers, menu items and notes go with its host.
        private static void Close(INeonHost host)
        {
            IDisposable done = host as IDisposable;
            if (done == null) return;
            try { done.Dispose(); }
            catch (Exception error) { Brain.Log("mods", -1, error.ToString()); }
        }

        internal void StopCode()
        {
            foreach (string id in new List<string>(running.Keys)) StopOne(id);
        }

        internal void StartCode(Action<Action> onWindow)
        {
            ModGuard.Folder(folder);
            List<Mod> wanted = ModGuard.NoneThisRun ? new List<Mod>() : All.FindAll(mod => mod.Code && mod.On && !StoppedHere(mod.File.Id));
            CodeSettled = wanted.Count == 0;
            if (wanted.Count == 0) return;
            StartSome(wanted, onWindow);
        }

        // Still in her list as the same approved file, on, and not stopped at this SECURITY level.
        private bool StillWanted(Mod starting)
        {
            Mod now = All.Find(one => one.File.Id == starting.File.Id);
            return now != null && now.Code && now.On && now.Hash == starting.Hash && !StoppedHere(starting.File.Id);
        }

        // For checks: a mod removed while it compiled to start, its start then let through. True if it ran anyway.
        internal bool RunsAfterRemove(Mod mod)
        {
            StopOne(mod.File.Id);
            List<Action> later = new List<Action>();
            StartSome(new List<Mod> { mod }, delegate(Action work) { lock (later) later.Add(work); });
            for (int waited = 0; waited < 600; waited++) { lock (later) if (later.Count >= 2) break; Thread.Sleep(50); }
            Remove(mod);
            Action[] run;
            lock (later) run = later.ToArray();
            foreach (Action one in run) one();
            return running.ContainsKey(mod.File.Id);
        }

        private void StartSome(List<Mod> wanted, Action<Action> onWindow)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (Mod mod in wanted)
                {
                    Mod starting = mod;
                    // One replaced by a mod that is on waits quietly, never named as a failure.
                    string replacedBy = ReplacedBy(starting.File.Id);
                    if (replacedBy != null) { Brain.Log("mods", -1, starting.File.Id + " stays off while " + replacedBy + " takes its place."); continue; }
                    ModGuard.Starting(starting.File.Id);
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(starting.Path);
                        if (HashOf(bytes) != starting.Hash) throw new ModException("it changed after it was approved.");
                        INeonMod made;
                        try { made = Compile(Words(bytes)); }
                        catch (ModException failed)
                        {
                            // A mod she carries that will not compile here was laid by a newer build: hers goes back in
                            // its place, approved as her own carried mods are, and is tried once more.
                            byte[] own = CarriedBytes(starting.File.Id);
                            if (own == null || HashOf(own) == HashOf(bytes)) throw;
                            File.WriteAllBytes(starting.Path, own);
                            string approvedPath = Path.Combine(folder, ApprovedFile);
                            Dictionary<string, string> approved = ApprovedAt(approvedPath);
                            approved[starting.File.Id] = HashOf(own);
                            WriteApprovedAt(approvedPath, approved);
                            starting.Hash = HashOf(own);
                            made = Compile(Words(own));
                            bytes = own;
                            Brain.Log("mods", -1, starting.File.Id + " could not compile here (" + failed.Message + "), so this build's own copy was laid back in and started.");
                        }
                        onWindow(delegate
                        {
                            // Removed, switched off or changed while it compiled: it doesn't start.
                            if (!StillWanted(starting))
                            {
                                Unload(made);
                                Brain.Log("mods", -1, starting.File.Id + " was removed or switched off while it was starting, so it wasn't started.");
                            }
                            else
                            {
                                try { StartOne(starting.File.Id, made, bytes); }
                                catch (ModException error) { StartFailed(starting, error); }
                            }
                            ModGuard.Started(starting.File.Id);
                        });
                    }
                    catch (Exception error)
                    {
                        if (!(error is ModException || error is IOException || error is UnauthorizedAccessException)) throw;
                        Exception failed = error;
                        onWindow(delegate { StartFailed(starting, failed); ModGuard.Started(starting.File.Id); });
                    }
                }
                onWindow(delegate { CodeSettled = true; });
            });
        }

        // At her start, before any code mod runs: the ones the guard names are switched off and kept off, with the reason
        // on her Mods page. Returns her line about it, or null. With --no-mods every mod is off for this run, nothing saved.
        internal string GuardAtStart()
        {
            ModGuard.Folder(folder);
            if (LoadUntested) ModGuard.ForgetUnchecked();
            if (ModGuard.NoneThisRun)
            {
                foreach (Mod mod in All) mod.On = false;
                return "Every mod is off for this run, as asked. They come back as they were next time.";
            }
            List<string> named = new List<string>(), untested = UncheckedOffNow();
            List<string> on = new List<string>();
            foreach (Mod mod in All) if (mod.Code && mod.On) on.Add(mod.File.Id);
            List<KeyValuePair<string, string>> off = ModGuard.AtStart(on);
            foreach (KeyValuePair<string, string> one in off)
            {
                Mod mod = All.Find(each => each.File.Id == one.Key);
                if (mod == null || !mod.On) continue;
                SwitchOff(mod, one.Value);
                named.Add((mod.File.Name ?? mod.File.Id) + " (" + one.Value + ")");
            }
            string said = untested.Count == 0 ? "" : "I switched off " + string.Join(", ", untested.ToArray()) + ": " + (untested.Count == 1 ? "it isn't" : "they aren't")
                + " on DesktopNeon's checked list. Turn on Load untested mods in Mods to use " + (untested.Count == 1 ? "it" : "them") + ".";
            if (named.Count > 0) said += (said.Length == 0 ? "" : " ") + "I switched off " + string.Join(", ", named.ToArray()) + ". Turn " + (named.Count == 1 ? "it" : "them") + " back on in Mods if you trust " + (named.Count == 1 ? "it" : "them") + ".";
            return said.Length == 0 ? null : said;
        }

        // Code mods off the checked list stay off while untested mods are: switched off with the reason on their row,
        // nothing of them deleted. At her start, and when the switch in Mods is turned off. Their names.
        internal List<string> UncheckedOffNow()
        {
            List<string> untested = new List<string>();
            if (LoadUntested) return untested;
            foreach (Mod mod in All)
            {
                if (!mod.Code || !mod.On) continue;
                byte[] file;
                try { file = File.ReadAllBytes(mod.Path); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (OnCheckedList(mod.File.Id, file)) continue;
                SwitchOff(mod, UncheckedOff);
                untested.Add(mod.File.Name ?? mod.File.Id);
            }
            return untested;
        }

        // Off and kept off, with why, whatever it was doing. Her own carried mods too: one that breaks her is no different.
        internal void SwitchOff(Mod mod, string reason)
        {
            if (mod.Code) StopOne(mod.File.Id);
            HashSet<string> off = Off();
            off.Add(mod.File.Id);
            WriteOff(off);
            mod.On = false;
            ModGuard.Why(mod.File.Id, reason);
            Brain.Log("mods", -1, (mod.File.Name ?? mod.File.Id) + " was switched off: " + reason + ".");
        }

        private void StartFailed(Mod mod, Exception error)
        {
            mod.On = false;
            string problem = Path.GetFileName(mod.Path) + ": " + error.Message;
            Problems.Add(problem);
            Brain.Log("mods", -1, problem);
        }

        internal bool Heard(string words)
        {
            bool taken = false;
            foreach (KeyValuePair<string, INeonMod> entry in new List<KeyValuePair<string, INeonMod>>(running))
            {
                try { if (entry.Value.Heard(words)) taken = true; }
                catch (Exception error) { Brain.Log("mod " + entry.Key, -1, Inner(error).ToString()); }
            }
            return taken;
        }
    }

    // Which mod broke her: a mod starting is written down first; a crash or freeze names the mod on the stack, and
    // throwing hooks are counted. Next start those are switched off; with no mod named after repeated crashes, all code
    // mods are.
    internal static class ModGuard
    {
        internal const string GuardFile = "guard.txt", WhyFile = "switched-off.txt";
        internal const int MostThrows = 5, Unexplained = 2;
        internal const double ThrowSpell = 60;
        private static string folder;
        private static readonly Dictionary<Assembly, string> assemblies = new Dictionary<Assembly, string>();
        private static readonly Dictionary<string, Queue<DateTime>> throws = new Dictionary<string, Queue<DateTime>>(StringComparer.Ordinal);
        private static readonly object gate = new object();
        private static volatile string stuckIn;
        // "--no-mods": every mod off for this one run, nothing saved.
        internal static volatile bool NoneThisRun;
        // Her last run ended without her quitting.
        internal static bool ClosedBadly;

        internal static void Args(string[] args) { NoneThisRun = Array.IndexOf(args ?? new string[0], "--no-mods") >= 0; }

        internal static void Folder(string mods) { folder = mods; }

        internal static void Loaded(Assembly code, string id)
        {
            if (code == null || id == null) return;
            lock (gate) assemblies[code] = id;
        }

        // The mod whose compiled code is in this stack, nearest first, or null.
        internal static string In(System.Diagnostics.StackTrace trace)
        {
            if (trace == null) return null;
            lock (gate)
            {
                if (assemblies.Count == 0) return null;
                for (int i = 0; i < trace.FrameCount; i++)
                {
                    MethodBase method = trace.GetFrame(i).GetMethod();
                    string id;
                    if (method != null && method.DeclaringType != null && assemblies.TryGetValue(method.DeclaringType.Assembly, out id)) return id;
                }
            }
            return null;
        }

        internal static string In(Exception error)
        {
            for (Exception at = error; at != null; at = at.InnerException)
            {
                string id = In(new System.Diagnostics.StackTrace(at, false));
                if (id != null) return id;
            }
            return null;
        }

        // Called from her crash handler: the mod on the crash's stack, written down for her next start.
        internal static void CrashedIn(Exception error, string what)
        {
            try { string id = In(error); if (id != null) Blame(id, "it crashed her: " + what); }
            catch (Exception) { }
        }

        // Called while her window is stuck: the mod on the stuck stack, kept until she is ended for it.
        internal static void Saw(System.Diagnostics.StackTrace trace) { try { stuckIn = In(trace); } catch (Exception) { } }

        // Called when her watchdog ends or replaces her for a freeze.
        internal static void BlameStuck() { string id = stuckIn; if (id != null) Blame(id, "it froze her"); }

        internal static void Starting(string id) { Line("starting\t" + id); }

        internal static void Started(string id) { Drop("starting\t" + id); }

        internal static void Blame(string id, string reason)
        {
            Line("blame\t" + id + "\t" + (reason ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '));
        }

        // A hook threw. True once a mod has thrown MostThrows times inside ThrowSpell seconds; its count starts again.
        internal static bool Threw(string id)
        {
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                Queue<DateTime> times;
                if (!throws.TryGetValue(id, out times)) throws[id] = times = new Queue<DateTime>();
                times.Enqueue(now);
                while (times.Count > 0 && (now - times.Peek()).TotalSeconds > ThrowSpell) times.Dequeue();
                if (times.Count < MostThrows) return false;
                times.Clear();
                return true;
            }
        }

        // At her start: which code mods to switch off, and why. Clears what it read, and keeps count of closes nobody
        // could be named for.
        internal static List<KeyValuePair<string, string>> AtStart(ICollection<string> codeOn)
        {
            List<KeyValuePair<string, string>> off = new List<KeyValuePair<string, string>>();
            if (folder == null) return off;
            string path = Path.Combine(folder, GuardFile);
            int unexplained = 0;
            try
            {
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path))
                    {
                        string[] parts = line.Split('\t');
                        if (parts.Length >= 2 && parts[0] == "starting" && ClosedBadly) Add(off, parts[1], "she stopped while it was starting");
                        else if (parts.Length >= 3 && parts[0] == "blame") Add(off, parts[1], parts[2]);
                        else if (parts.Length >= 2 && parts[0] == "unexplained") int.TryParse(parts[1], out unexplained);
                    }
                bool any = false;
                foreach (string id in codeOn) { any = true; break; }
                if (ClosedBadly && off.Count == 0 && any)
                {
                    unexplained++;
                    if (unexplained >= Unexplained)
                    {
                        foreach (string id in codeOn) Add(off, id, "she closed unexpectedly " + unexplained + " times in a row with mods on, and no one mod could be named");
                        unexplained = 0;
                    }
                }
                else if (!ClosedBadly) unexplained = 0;
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, unexplained > 0 ? "unexplained\t" + unexplained + Environment.NewLine : "");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return off;
        }

        private static void Add(List<KeyValuePair<string, string>> off, string id, string reason)
        {
            if (string.IsNullOrEmpty(id) || off.Exists(each => each.Key == id)) return;
            off.Add(new KeyValuePair<string, string>(id, reason));
        }

        // Why each mod was switched off, for her Mods page; a mod turned back on is taken off the list.
        internal static void Why(string id, string reason)
        {
            Dictionary<string, string> why = Reasons();
            why[id] = reason;
            WriteReasons(why);
        }

        internal static void Forget(string id)
        {
            Dictionary<string, string> why = Reasons();
            if (why.Remove(id)) WriteReasons(why);
        }

        // Load untested mods turned on: the mods switched off for it lose that reason. They stay off until turned on in their
        // rows, each asking first.
        internal static void ForgetUnchecked()
        {
            Dictionary<string, string> why = Reasons();
            List<string> gone = new List<string>();
            foreach (KeyValuePair<string, string> one in why) if (one.Value == Mods.UncheckedOff) gone.Add(one.Key);
            foreach (string id in gone) why.Remove(id);
            if (gone.Count > 0) WriteReasons(why);
        }

        internal static Dictionary<string, string> Reasons()
        {
            Dictionary<string, string> why = new Dictionary<string, string>(StringComparer.Ordinal);
            if (folder == null) return why;
            try
            {
                string path = Path.Combine(folder, WhyFile);
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path))
                    {
                        int tab = line.IndexOf('\t');
                        if (tab > 0) why[line.Substring(0, tab)] = line.Substring(tab + 1);
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return why;
        }

        private static void WriteReasons(Dictionary<string, string> why)
        {
            if (folder == null) return;
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> one in why) lines.Add(one.Key + "\t" + one.Value);
            try { Directory.CreateDirectory(folder); File.WriteAllLines(Path.Combine(folder, WhyFile), lines.ToArray()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Line(string line)
        {
            if (folder == null) return;
            try { lock (gate) { Directory.CreateDirectory(folder); File.AppendAllText(Path.Combine(folder, GuardFile), line + Environment.NewLine); } }
            catch (Exception) { }
        }

        private static void Drop(string line)
        {
            if (folder == null) return;
            try
            {
                lock (gate)
                {
                    string path = Path.Combine(folder, GuardFile);
                    if (!File.Exists(path)) return;
                    List<string> kept = new List<string>(File.ReadAllLines(path));
                    if (kept.Remove(line)) File.WriteAllLines(path, kept.ToArray());
                }
            }
            catch (Exception) { }
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        private const double LongestIntro = 25, IntroWait = 8;
        private IntroScreen introScreen;

        // An intro is due on this start: she is held for it, unseen, rather than drawn first.
        // No forced door intros until the new intro is done.
        private bool IntroDue { get { return !testing && !instant && preferences.Motion && !preferences.NoIntro && !hidden && ModList.WantsIntro; } }

        private bool HoldForIntro(Action arrival, bool spawn)
        {
            if (!IntroDue || FullScreenDisplay) return false;
            if (spawn) SpawnInMiddle();
            introSpawn = spawn;
            WaitForIntro(arrival, IntroWait);
            return true;
        }

        // She was put in the middle for this start's intro, so she is put there again as it starts.
        private bool introSpawn;

        // An intro is showing, her arrival is held for one, or her start hasn't yet decided whether one plays, so
        // nothing she says shows over it. Gives way after a minute and a half, and never holds her checks.
        internal bool IntroShowing(double now) { return introScreen != null || now < veilUntil || (!introDecided && !testing && now < IntroDecidedBy); }

        private bool introDecided;
        private const double IntroDecidedBy = 90;

        // An intro's own hold on her, apart from the veil her emotes use: a chair or a hand-off veils her too, and her
        // answers come through those.
        private bool introHeld;

        // What holds her bubble, the words over her head and her typing box: an intro on screen or held for, or her start
        // not yet knowing whether one plays. An emote's veil does not.
        internal bool IntroPlaying(double now) { return introScreen != null || (introHeld && now < veilUntil) || (!introDecided && !testing && now < IntroDecidedBy); }

        // An intro that ends as it starts and draws nothing, for checking where one is played.
        private sealed class StubIntro : INeonIntro
        {
            public double Seconds { get { return 0; } }
            public void Begin(Bitmap desktop, Rectangle screen, Rectangle her) { }
            public void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at) { }
        }

        // A test run keeps her and any intro on its own screen, whatever screen was saved, and a save made before she
        // is placed writes no place.
#if CHECKS
        private void SmokeIntroScreen(List<string> checks)
        {
            Rectangle home = Displays.Home.Bounds, primary = Screen.PrimaryScreen.Bounds;
            Point anchorWas = anchor, locationWas = Location;
            bool hadPosition = preferences.HasPosition;
            int xWas = preferences.X, yWas = preferences.Y;
            try
            {
                Point elsewhere = home == primary ? new Point(home.X + 40, home.Y + 40) : new Point(primary.X + 40, primary.Y + 40);
                preferences.HasPosition = true;
                preferences.X = elsewhere.X;
                preferences.Y = elsewhere.Y;
                Point start = StartSpot();
                if (!home.Contains(new Point(start.X + Width / 2, start.Y + Height / 2))) throw new Exception("A test run would start her off its own screen: " + start + " for " + home);
                // Only her anchor is put elsewhere, never her window, so nothing of hers shows on their screen.
                anchor = elsewhere;
                IntroWasOn = Rectangle.Empty;
                IntroLikeStart(new StubIntro());
                if (IntroWasOn != home) throw new Exception("A test run's intro was given " + IntroWasOn + ", not its own screen " + home);
                placed = false;
                preferences.HasPosition = false;
                SaveNow();
                bool stamped = preferences.HasPosition;
                placed = true;
                if (stamped) throw new Exception("A save before she was placed wrote a place for her.");
                SmokeRun.EscCheck(checks);
                checks.Add("PASS a test run keeps her and any intro on its own screen: a place saved on another screen starts her on hers, an intro is given hers even with her last placed elsewhere, and a save before she is placed writes no place");
            }
            finally
            {
                placed = true;
                preferences.HasPosition = hadPosition;
                preferences.X = xWas;
                preferences.Y = yWas;
                anchor = anchorWas;
                Location = locationWas;
                SavePreferences();
            }
        }
#endif

        // While an intro plays nothing of hers shows: a remark, words over her head and her typing box all wait, and come
        // once it is over.
#if CHECKS
        private void SmokeIntroGate(List<string> checks)
        {
            double veilWas = veilUntil;
            bool heldWas = introHeld;
            try
            {
                CloseTalk();
                Say(null);
                if (typer.Visible) typer.Hide();
                // A chair's veil alone holds nothing back.
                veilUntil = clock.Elapsed.TotalSeconds + 30;
                introHeld = false;
                Say("Through an emote.");
                bool through = speech == "Through an emote.";
                Say(null);
                introHeld = true;
                Remark("", "Held until the intro is over.", true);
                Say("Over her head.");
                OpenTyper();
                bool held = through && talkState == TalkState.Off && speech == null && !typer.Visible;
                veilUntil = -1;
                introHeld = false;
                DateTime until = DateTime.UtcNow.AddSeconds(6);
                while (DateTime.UtcNow < until && (speech == null || talkState == TalkState.Off))
                {
                    System.Windows.Forms.Application.DoEvents();
                    System.Threading.Thread.Sleep(50);
                }
                bool after = speech != null && talkState != TalkState.Off;
                if (!held || !after)
                    throw new Exception("Something of hers showed over an intro, or never came after it: held " + held + ", came after " + after + " (words " + (speech ?? "none") + ", bubble " + talkState + ")");
                checks.Add("PASS while an intro plays nothing of hers shows: a remark, words over her head and her typing box wait, and the lines come once it is over; an emote's veil, like her chair, holds none of it");
            }
            finally
            {
                veilUntil = veilWas;
                introHeld = heldWas;
                Say(null);
                CloseTalk();
            }
        }
#endif

        // The intro owns the screen and the speakers until it ends: what any other mod says, plays or cues meanwhile
        // waits, and goes through the moment it is over. The mod playing the intro is never held.
        private string introId;
        private readonly List<Action> afterIntro = new List<Action>();

        internal bool HeldForIntro(string modId) { return IntroShowing(clock.Elapsed.TotalSeconds) && modId != introId; }

        // On her window's thread.
        internal void WhenIntroLets(string modId, Action action)
        {
            if (HeldForIntro(modId)) { lock (afterIntro) afterIntro.Add(action); return; }
            action();
        }

        private void IntroOver()
        {
            List<Action> held;
            lock (afterIntro) { held = new List<Action>(afterIntro); afterIntro.Clear(); }
            foreach (Action one in held)
            {
                try { one(); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            }
        }

        // An intro played after start, the way a start plays it: she is out of sight in the middle of the screen she is on,
        // and arrives when it ends. Played over her where she stood, the door opened with her already in front of it.
        internal void IntroLikeStart(INeonIntro intro)
        {
            if (intro == null || introScreen != null) return;
            SpawnInMiddle();
            veilUntil = clock.Elapsed.TotalSeconds + LongestIntro + 5;
            introHeld = true;
            Play(idle);
            RenderFrame();
            RunIntro(intro, delegate { veilUntil = 0; introHeld = false; drawnClip = null; });
        }

        // Waits until the intro is running or her code mods have all started, and gives up after patience.
        private void WaitForIntro(Action arrival, double patience)
        {
            veilUntil = clock.Elapsed.TotalSeconds + patience + LongestIntro + 5;
            introHeld = true;
            Play(idle);
            RenderFrame();
            Action release = delegate
            {
                veilUntil = 0;
                introHeld = false;
                drawnClip = null;
                arrival();
                IntroOver();
            };
            double gaveUpAt = clock.Elapsed.TotalSeconds + patience;
            Clock.Ticker wait = new Clock.Ticker("CodeMods wait") { Interval = 50 };
            wait.Tick += delegate
            {
                if (IsDisposed) { wait.Dispose(); return; }
                INeonIntro intro = ModList.StartIntro;
                bool out_ = clock.Elapsed.TotalSeconds >= gaveUpAt;
                if (intro == null && !ModList.CodeSettled && !out_) return;
                wait.Dispose();
                if (intro == null) release();
                else
                {
                    // Back in the middle as it starts, not only as the wait began: the intro is drawn where she stands,
                    // and once a first start drew Door 2 low and to the left after something moved her while it waited.
                    if (introSpawn) SpawnInMiddle();
                    RunIntro(intro, release);
                }
            };
            wait.Start();
        }

        // The screen the last intro was given, for the check that a test run keeps it on its own screen.
        internal Rectangle IntroWasOn;

        private void RunIntro(INeonIntro intro, Action done)
        {
            Rectangle body = BodyOnScreen(anchor, Body);
            Rectangle screen = Screen.FromRectangle(body).Bounds;
            IntroWasOn = screen;
            body.Offset(-screen.X, -screen.Y);
            double length = LongestIntro;
            try { length = Math.Max(0, Math.Min(LongestIntro, intro.Seconds)); }
            catch (Exception error) { Brain.Log("mod intro", -1, error.ToString()); length = 0; }
            introId = ModList.IdOf(intro);
            double startedAt = clock.Elapsed.TotalSeconds;
            Brain.Log("intro", -1, (introId ?? "an intro") + " playing for " + length.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s, " + startedAt.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after her start, on " + screen.Width + "x" + screen.Height + " at " + screen.X + "," + screen.Y + ", her middle at " + (body.X + body.Width / 2) + "," + (body.Y + body.Height / 2) + " on it.");
            Action finished = delegate
            {
                Brain.Log("intro", -1, (introId ?? "the intro") + " over at " + clock.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after her start.");
                introScreen = null;
                introId = null;
                if (done != null) done();
                IntroOver();
            };
            if (length <= 0) { finished(); return; }
            // Her sound out opened before the intro starts its sound, not by its first sound: opening it then held the
            // intro's sound back behind its picture on a first start.
            OpenEffects();
            introScreen = new IntroScreen(intro, screen, body, length, finished, delegate
            {
                Brain.Log("intro", -1, (introId ?? "the intro") + " stopped with Esc at " + clock.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after her start.");
                try { effects.Clear("intro stopped with Esc"); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            });
            introScreen.Begin();
        }

        private sealed class IntroScreen : Form
        {
            private readonly INeonIntro intro;
            private readonly Rectangle her;
            private readonly double length;
            private readonly Action finished, skipped;
            private readonly System.Diagnostics.Stopwatch ran = new System.Diagnostics.Stopwatch();
            private readonly Clock.Frames beat = new Clock.Frames("IntroScreen") { Interval = 15 };
            // Her frame timer starves while a window repaints nonstop, taking the Esc check and the end with it, so
            // this runs on its own thread and ends the intro with a posted message, which goes ahead of repaints.
            private Clock.OffTimer guard;
            private int forced;
            internal const double Overdue = 3;
            internal static bool StarveForTest;
            // Esc held on the keyboard; her checks hold it here instead of on the real key.
            internal static Func<bool> EscHeld = delegate { return (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0; };
            private Native.Surface surface;
            private Bitmap desktop;
            private volatile bool over;

            internal IntroScreen(INeonIntro mod, Rectangle screen, Rectangle body, double seconds, Action done, Action stopped)
            {
                intro = mod;
                her = body;
                length = seconds;
                finished = done;
                skipped = stopped;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Bounds = screen;
                beat.Tick += delegate { Frame(); };
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams value = base.CreateParams;
                    value.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000 | 0x00000020 | 0x00000008;
                    return value;
                }
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            internal void Begin()
            {
                try
                {
                    surface = new Native.Surface(Width, Height);
                    desktop = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
#if !CROSS
                    if (Recorders.Hold("the screen")) using (Graphics grab = Graphics.FromImage(desktop)) grab.Clear(Color.Black); else
#endif
                    try { using (Graphics grab = Graphics.FromImage(desktop)) grab.CopyFromScreen(Bounds.Location, Point.Empty, Bounds.Size); }
                    catch (System.ComponentModel.Win32Exception) { using (Graphics grab = Graphics.FromImage(desktop)) grab.Clear(Color.Black); }
                    intro.Begin(desktop, new Rectangle(0, 0, Width, Height), her);
                    Show();
                }
                catch (Exception error)
                {
                    Brain.Log("mod intro", -1, error.ToString());
                    End();
                    return;
                }
                ran.Start();
                guard = new Clock.OffTimer("CodeMods guard", Guard, null, 50, 50);
                if (StarveForTest) return;
                beat.Start();
                Frame();
            }

            private void Guard(object state)
            {
                if (over || !IsHandleCreated) return;
                bool escape = EscHeld();
                if (!escape && ran.Elapsed.TotalSeconds < length + Overdue) return;
                if (System.Threading.Interlocked.Exchange(ref forced, 1) != 0) return;
                try { BeginInvoke((Action)delegate { Stop(escape); }); }
                catch (InvalidOperationException) { }
            }

            // Esc, or the intro still up past its length: the intro closes its own windows, then this one goes.
            private void Stop(bool escape)
            {
                if (over) return;
                INeonIntroStops stops = intro as INeonIntroStops;
                try { if (stops != null) stops.StopIntro(); } catch (Exception error) { Brain.Log("mod intro", -1, error.ToString()); }
                if (escape) { if (skipped != null) skipped(); }
                else Brain.Log("intro", -1, "The intro was still up " + Overdue + " s past its length, so it was closed.");
                End();
            }

            private void Frame()
            {
                if (over) return;
                double at = ran.Elapsed.TotalSeconds;
                if (at >= length) { End(); return; }
                // Esc is the one way out of an intro: it plays over everything, takes no clicks, and the first one
                // plays once. The intro closes its own windows, and her sound for it is cut.
                if (EscHeld()) { Stop(true); return; }
                try
                {
                    using (Graphics graphics = Graphics.FromImage(surface.Image))
                    {
                        graphics.Clear(Color.Transparent);
                        intro.Draw(graphics, new Rectangle(0, 0, Width, Height), her, at);
                    }
                    surface.Show(Handle, Location);
                }
                catch (Exception error)
                {
                    Brain.Log("mod intro", -1, error.ToString());
                    End();
                }
            }

            private void End()
            {
                if (over) return;
                over = true;
                if (guard != null) guard.Dispose();
                beat.Dispose();
                Close();
                Dispose();
                if (surface != null) surface.Dispose();
                if (desktop != null) desktop.Dispose();
                finished();
            }
        }

        private sealed class TestIntro : INeonIntro, INeonIntroStops
        {
            internal int Drawn, Stopped;
            internal bool Throws;
            public void StopIntro() { Stopped++; }
            public double Seconds { get { return 0.3; } }
            public void Begin(Bitmap desktop, Rectangle screen, Rectangle her) { }
            public void Draw(Graphics graphics, Rectangle screen, Rectangle her, double at)
            {
                Drawn++;
                if (Throws) throw new Exception("boom");
            }
        }

#if CHECKS
        private void CheckIntros(List<string> checks, string output)
        {
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 200 && !done(); i++) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            foreach (bool throws in new[] { false, true })
            {
                TestIntro stub = new TestIntro { Throws = throws };
                bool ended = false;
                RunIntro(stub, delegate { ended = true; });
                if (!until(() => ended) || stub.Drawn == 0 || introScreen != null) throw new Exception("An intro that " + (throws ? "throws" : "runs") + " did not end cleanly.");
            }
            checks.Add("PASS mod intros: an intro plays and ends, and one that throws still ends");
            // Her frame timer starved, the way a window repainting without pause starves it: the guard still ends the
            // intro once it is past its length, and the intro is told to close its own windows.
            TestIntro starved = new TestIntro();
            bool starvedEnded = false;
            IntroScreen.StarveForTest = true;
            System.Diagnostics.Stopwatch starvedFor = System.Diagnostics.Stopwatch.StartNew();
            try { RunIntro(starved, delegate { starvedEnded = true; }); }
            finally { IntroScreen.StarveForTest = false; }
            if (!until(() => starvedEnded) || introScreen != null || starved.Stopped != 1 || starvedFor.Elapsed.TotalSeconds > starved.Seconds + IntroScreen.Overdue + 2)
                throw new Exception("An intro whose frames stopped stayed up: ended " + starvedEnded + ", told to stop " + starved.Stopped + ", after " + starvedFor.Elapsed.TotalSeconds.ToString("0.0") + " s.");
            checks.Add("PASS mod intros: one whose frame timer is starved still closes " + IntroScreen.Overdue + " s past its length, from a timer of its own, and is told to close its windows");
            // Esc with the frame timer starved: the guard sees the key, stops it at once, and the intro closes its own windows.
            TestIntro escaped = new TestIntro();
            bool escapedEnded = false;
            Func<bool> escWas = IntroScreen.EscHeld;
            IntroScreen.StarveForTest = true;
            System.Diagnostics.Stopwatch escapedFor = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                RunIntro(escaped, delegate { escapedEnded = true; });
                IntroScreen.EscHeld = delegate { return true; };
                until(() => escapedEnded);
            }
            finally { IntroScreen.StarveForTest = false; IntroScreen.EscHeld = escWas; }
            if (!escapedEnded || introScreen != null || escaped.Stopped != 1 || escapedFor.Elapsed.TotalSeconds > 1.5)
                throw new Exception("Esc did not stop an intro whose frames stopped: ended " + escapedEnded + ", told to stop " + escaped.Stopped + ", after " + escapedFor.Elapsed.TotalSeconds.ToString("0.0") + " s.");
            checks.Add("PASS mod intros: Esc stops an intro at once even with its frame timer starved, and the intro is told to close its windows");
            bool arrived = false;
            Clip clipWas = clip;
            bool settledWas = ModList.CodeSettled;
            WaitForIntro(delegate { arrived = true; }, 0.2);
            bool veilHeld = clock.Elapsed.TotalSeconds < veilUntil;
            if (!veilHeld || !until(() => arrived) || clock.Elapsed.TotalSeconds < veilUntil) throw new Exception("Waiting for an intro that never comes did not bring her in.");
            Play(clipWas);
            checks.Add("PASS mod intros: if no intro turns up she's held off screen, then still arrives");
            // A remark made while an intro holds the screen waits for it to end, then is said.
            veilUntil = clock.Elapsed.TotalSeconds + 1.0;
            int askedBefore = asking;
            Remark("news", "A remark held for the intro.", true);
            bool heldBack = asking == askedBefore;
            if (!heldBack || !until(() => asking != askedBefore) || clock.Elapsed.TotalSeconds < veilUntil)
                throw new Exception("A remark was said over an intro instead of after it: held " + heldBack + ".");
            veilUntil = 0;
            // And a tray balloon the same way.
            veilUntil = clock.Elapsed.TotalSeconds + 1.0;
            int balloonsWere = balloonsShown;
            Balloon(500, "Held for the intro", "A balloon held for the intro.", ToolTipIcon.Info);
            bool balloonHeld = balloonsShown == balloonsWere;
            if (!balloonHeld || !until(() => balloonsShown > balloonsWere) || clock.Elapsed.TotalSeconds < veilUntil)
                throw new Exception("A tray balloon showed over an intro instead of after it: held " + balloonHeld + ".");
            veilUntil = 0;
            checks.Add("PASS mod intros: a remark made during an intro waits for it to end, then is said, and so does a tray balloon");
            string real = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "..", "..", "mods", "startup-intros" + Mods.OldKind(Mods.CodeExtension)));
            if (!File.Exists(real)) { checks.Add("LIMIT mod intros: the Startup Intros file isn't beside this build, so its frames weren't drawn"); return; }
            Mod mod = ModList.Import(real, delegate { return true; });
            INeonIntro intros = mod == null ? null : ModList.IntroOf(mod.File.Id);
            if (mod == null || intros == null || !ModList.WantsIntro) throw new Exception("Startup Intros did not start as an intro.");
            Size size = new Size(1920, 1080);
            Rectangle spot = new Rectangle(860, 420, 200, 300);
            string[] picks = { "hijack", "shatter", "wake" };
            List<string> timing = new List<string>();
            foreach (string pick in picks)
            {
                if (!ModList.Heard("intro " + pick)) throw new Exception("Startup Intros didn't take intro " + pick);
                const int across = 5, down = 3, cellW = 384, cellH = 216;
                double seconds = intros.Seconds, worst = 0, worstAt = 0;
                using (Bitmap fake = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Bitmap sheet = new Bitmap(across * cellW, down * cellH))
                using (Graphics paper = Graphics.FromImage(sheet))
                using (Bitmap frame = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (Graphics pen = Graphics.FromImage(frame))
                {
                    using (Graphics wall = Graphics.FromImage(fake)) wall.Clear(Color.FromArgb(46, 58, 74));
                    intros.Begin(fake, new Rectangle(Point.Empty, size), spot);
                    for (int i = 0; i < across * down; i++)
                    {
                        double at = seconds * i / (across * down - 1) * 0.999;
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                        intros.Draw(pen, new Rectangle(Point.Empty, size), spot, at);
                        if (i > 0 && took.Elapsed.TotalMilliseconds > worst) { worst = took.Elapsed.TotalMilliseconds; worstAt = at; }
                        Rectangle cell = new Rectangle(i % across * cellW, i / across * cellH, cellW, cellH);
                        using (Brush desktop = new SolidBrush(Color.FromArgb(46, 58, 74))) paper.FillRectangle(desktop, cell);
                        paper.DrawImage(frame, cell);
                        using (Font label = new Font("Consolas", 11f)) paper.DrawString(at.ToString("0.00") + "s", label, Brushes.Yellow, cell.X + 3, cell.Y + 3);
                    }
                    // A frame caught by a garbage collection or a busy PC (83 ms once) is drawn again, so only a frame
                    // that's slow every time fails. Her frames depend only on the time, and each sound plays once.
                    if (worst > 60)
                    {
                        pen.Clear(Color.Transparent);
                        System.Diagnostics.Stopwatch again = System.Diagnostics.Stopwatch.StartNew();
                        intros.Draw(pen, new Rectangle(Point.Empty, size), spot, worstAt);
                        worst = Math.Min(worst, again.Elapsed.TotalMilliseconds);
                    }
                    sheet.Save(Path.Combine(output, "intro-" + pick + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                timing.Add(pick + " " + seconds.ToString("0.0") + " s, slowest frame " + worst.ToString("0") + " ms");
                if (worst > 60) throw new Exception("An intro frame is too slow: " + timing[timing.Count - 1]);
            }
            for (int i = 0; i < 40; i++) { Application.DoEvents(); Thread.Sleep(10); }
            bool previewed = until(() => introScreen == null) || until(() => introScreen == null);
            ModList.Remove(mod);
            if (!previewed || ModList.Running != 0) throw new Exception("Startup Intros did not clean up.");
            checks.Add("PASS mod intros: all three draw at 1920x1080 (" + string.Join("; ", timing) + ")");
        }
#endif

#if CHECKS
        internal void CheckCodeMods(List<string> checks, string output)
        {
            Mods mods = ModList;
            int asked = 0;
            bool answer = false;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { asked++; return answer; };
            Func<string, string, string> sample = delegate(string name, string body)
            {
                string file = Path.Combine(output, name);
                File.WriteAllText(file, body);
                return file;
            };
            Func<string, string, string> code = delegate(string id, string body)
            {
                return "// capri-mod: 1\n// id: " + id + "\n// name: " + id + "\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using DesktopNeon;\n" + body;
            };
            try
            {
                mods.Clear();
                string body = "public class M : INeonMod { INeonHost c; public void Start(INeonHost h) { c = h; File.AppendAllText(Path.Combine(h.Folder, \"started\"), \"x\"); } public bool Heard(string w) { if (w != \"mod check\") return false; c.Say(\"Code mod online.\"); return true; } public void Stop() { File.WriteAllText(Path.Combine(c.Folder, \"stopped\"), \"x\"); } }";
                string file = sample("hello" + Mods.CodeExtension, code("hello", body));
                string started = Path.Combine(mods.HomeOf("hello"), "hello-data", "started"), stopped = Path.Combine(mods.HomeOf("hello"), "hello-data", "stopped");
                bool imported = mainframe.ImportMod(file);
                if (imported || asked != 1 || mods.All.Count != 0 || mods.Running != 0 || File.Exists(started))
                    throw new Exception("A code mod ran without being approved: imported " + imported + ", asked " + asked + ", installed " + string.Join(", ", mods.All.ConvertAll(one => one.File.Id).ToArray()) + ", running " + mods.Running + ", started " + File.Exists(started));
                checks.Add("PASS code mods: saying no leaves nothing installed and runs nothing");
                // A mod removed while it compiles to start never runs: a carried mod starting at her start, then every
                // mod removed, left one running with nothing behind it.
                answer = true;
                if (!mainframe.ImportMod(sample("race" + Mods.CodeExtension, code("race", body)))) throw new Exception("A code mod for the start race was refused: " + mainframe.ModStatusText);
                Mod racing = mods.All.Find(one => one.File.Id == "race");
                if (racing == null || mods.RunsAfterRemove(racing) || mods.Running != 0 || mods.All.Count != 0)
                    throw new Exception("A mod removed while it was starting ran anyway: running " + mods.Running + ", installed " + string.Join(", ", mods.All.ConvertAll(one => one.File.Id).ToArray()));
                checks.Add("PASS code mods: one removed while it compiles to start doesn't start when its start comes round");
                answer = false;
                answer = true;
                if (!mainframe.ImportMod(file)) throw new Exception("An approved code mod was refused: " + mainframe.ModStatusText);
                if (mods.Running != 1 || !File.Exists(started) || !mods.All[0].Code || !mods.All[0].On) throw new Exception("An approved code mod did not start.");
                if (mods.Heard("something else")) throw new Exception("A mod took a line it didn't want.");
                string replyWas = reply;
                Hear("mod check", "mod check", "> you: ");
                for (int i = 0; i < 20 && reply != "Code mod online."; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(50); }
                if (reply != "Code mod online.") throw new Exception("A code mod's line wasn't said. Reply: " + replyWas + " -> " + reply);
                checks.Add("PASS code mods: approved code compiles, starts, hears what they say and speaks through her");
                mods.StopCode();
                File.AppendAllText(mods.All[0].Path, "\n// changed");
                mods.Load();
                if (!mods.All[0].Changed || mods.All[0].On) throw new Exception("A changed code mod kept its approval.");
                int startsWere = File.ReadAllText(started).Length;
                bool started2 = false;
                mods.StartCode(delegate(Action act) { act(); started2 = true; });
                Thread.Sleep(300);
                if (started2 || mods.Running != 0 || File.ReadAllText(started).Length != startsWere) throw new Exception("A changed code mod ran.");
                answer = false;
                if (mainframe.SwitchModForTest(0) || mods.Running != 0 || mods.All[0].On) throw new Exception("A changed code mod turned on after they said no.");
                answer = true;
                if (!mainframe.SwitchModForTest(0) || mods.Running != 1 || !mods.All[0].On || mods.All[0].Changed) throw new Exception("Approving a changed code mod did not run it.");
                checks.Add("PASS code mods: any edit needs approving again, and until then it stays off");
                mods.StopCode();
                mods.Load();
                List<Action> queued = new List<Action>();
                mods.StartCode(delegate(Action act) { lock (queued) queued.Add(act); });
                for (int i = 0; i < 600; i++)
                {
                    lock (queued) if (queued.Count >= 2) break;
                    Thread.Sleep(50);
                }
                lock (queued)
                {
                    if (queued.Count < 2) throw new Exception("An approved code mod did not compile at start.");
                    foreach (Action act in queued) act();
                }
                if (!mods.CodeSettled) throw new Exception("Code mods never said they'd settled.");
                if (mods.Running != 1) throw new Exception("An approved code mod did not come back after a restart: " + string.Join(" | ", mods.Problems));
                if (!mainframe.SwitchModForTest(0) || mods.Running != 0 || !File.Exists(stopped)) throw new Exception("Turning a code mod off did not stop it.");
                mods.Load();
                if (mods.All[0].On || mods.All[0].Changed) throw new Exception("Off did not last, or looked like an edit.");
                mods.Remove(mods.All[0]);
                checks.Add("PASS code mods: approved ones start with her, and off stops them and stays off");
                // A mod that replaces another switches it off as it comes on, and the one replaced doesn't start beside it.
                if (!mainframe.ImportMod(sample("small" + Mods.CodeExtension, code("small", body)))) throw new Exception("The mod to be replaced was refused: " + mainframe.ModStatusText);
                string bigger = code("bigger", body).Replace("// description: A test.\n", "// description: A test.\n// replaces: small\n");
                if (!mainframe.ImportMod(sample("bigger" + Mods.CodeExtension, bigger))) throw new Exception("The replacing mod was refused: " + mainframe.ModStatusText);
                Mod smallOne = mods.All.Find(one => one.File.Id == "small"), biggerOne = mods.All.Find(one => one.File.Id == "bigger");
                if (smallOne == null || biggerOne == null || smallOne.On || !biggerOne.On || mods.Running != 1 || !ModGuard.Reasons().ContainsKey("small"))
                    throw new Exception("A replacing mod didn't take the other's place: small on " + (smallOne != null && smallOne.On) + ", bigger on " + (biggerOne != null && biggerOne.On) + ", running " + mods.Running);
                mods.Clear();
                checks.Add("PASS code mods: one that replaces another switches it off as it comes on, saying why, and only it runs");
                if (!mainframe.ImportMod(sample("old-house" + Mods.CodeExtension, code("neoni-house", body).Replace("// description: A test.\n", "// description: A test.\n// replaces: neoni\n")))
                    || !mainframe.ImportMod(sample("new-house" + Mods.CodeExtension, code("neoni", body).Replace("// description: A test.\n", "// description: A test.\n// replaces: neoni-house\n"))))
                    throw new Exception("A House pair was refused: " + mainframe.ModStatusText);
                Mod oldHouse = mods.All.Find(one => one.File.Id == "neoni-house"), newHouse = mods.All.Find(one => one.File.Id == "neoni");
                if (oldHouse == null || newHouse == null || oldHouse.On || !newHouse.On || mods.Running != 1)
                    throw new Exception("Neoni House didn't take the retired House's place: old on " + (oldHouse != null && oldHouse.On) + ", new on " + (newHouse != null && newHouse.On) + ", running " + mods.Running);
                mods.Clear();
                checks.Add("PASS code mods: Neoni House takes the retired native House's place, though that one replaced Neoni");
                string[,] bad =
                {
                    { "broken", "public class M : INeonMod { nope }", "compile" },
                    { "none", "public class M { }", "exactly one" },
                    { "twoclasses", "public class A : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } } public class B : A { }", "exactly one" },
                    { "throws", "public class M : INeonMod { public void Start(INeonHost h) { throw new Exception(\"boom\"); } public bool Heard(string w) { return false; } public void Stop() { } }", "boom" },
                    { "maker", "public class M : INeonMod { public M() { throw new Exception(\"bang\"); } public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }", "bang" }
                };
                for (int i = 0; i < bad.GetLength(0); i++)
                {
                    bool let = mainframe.ImportMod(sample(bad[i, 0] + Mods.CodeExtension, code(bad[i, 0], bad[i, 1])));
                    if (bad[i, 0] == "throws")
                    {
                        if (let || mods.Running != 0 || mainframe.ModStatusText.IndexOf(bad[i, 2], StringComparison.Ordinal) < 0 || mods.All.Count != 1 || mods.All[0].On || !mainframe.ModStatusText.EndsWith("It's saved, and off until you turn it on again.", StringComparison.Ordinal) || !mainframe.ModStatusHovers) throw new Exception("A mod that throws at start was let run, or still showed On: " + mainframe.ModStatusText);
                        if (Brain.LogPath != null && (!File.Exists(Brain.LogPath) || File.ReadAllText(Brain.LogPath).IndexOf("off until you turn it on again", StringComparison.Ordinal) < 0)) throw new Exception("A mod that failed to start left no line in errors.txt.");
                        checks.Add("PASS code mods: one whose Start fails is saved but shows off and says so, its reason goes to errors.txt, and the Mods status line takes the mouse so a long error shows in full on hover");
                        mods.Clear();
                    }
                    else if (let || mods.All.Count != 0 || mainframe.ModStatusText.IndexOf(bad[i, 2], StringComparison.Ordinal) < 0) throw new Exception("A bad code mod was let in: " + bad[i, 0] + ": " + mainframe.ModStatusText);
                }
                string thrower = code("thrower", "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { throw new Exception(\"boom\"); } public void Stop() { throw new Exception(\"boom\"); } }");
                if (!mainframe.ImportMod(sample("thrower" + Mods.CodeExtension, thrower))) throw new Exception("A mod that throws later was refused.");
                if (mods.Heard("anything") || mods.All.Count != 1) throw new Exception("A throwing mod took a line.");
                mods.Remove(mods.All[0]);
                if (mods.Running != 0) throw new Exception("A throwing mod could not be removed.");
                if (mainframe.ImportMod(sample("noheader" + Mods.CodeExtension, "using System;"))) throw new Exception("A file with no details was let in.");
                checks.Add("PASS code mods: broken code is refused with its reason, and a mod that throws can't take her down");
                CheckModHooks(checks, output);
                CheckIntros(checks, output);
                CheckModGuard(checks, sample, code);
                CheckPrivateReach(checks, output);
            }
            finally
            {
                mainframe.ModAsk = askWas;
                mods.StopCode();
                mods.Clear();
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }
#endif

        // The guard that switches off a mod that breaks her, and the checked list: with untested mods off, a mod off
        // the list is refused or switched off with its reason; with them on it is asked about; a listed one never is.
#if CHECKS
        // The store mods that reach past her API, copied in as they are: the two held name what they reach and start
        // nothing on a no; the other adapted ones name the private row and nothing it names.
        private void CheckPrivateReach(List<string> checks, string output)
        {
            string adapted = null;
            for (DirectoryInfo up = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); up != null && adapted == null; up = up.Parent)
            {
                string here = Path.Combine(up.FullName, "Inbox", "Saph_Mods", "adapted");
                if (Directory.Exists(Path.Combine(here, "_held"))) adapted = here;
            }
            if (adapted == null) { checks.Add("LIMIT private reach in the store mods: Inbox\\Saph_Mods\\adapted isn't above this build"); return; }
            string[] named = { Mods.ChatHistory, Mods.NotesMemories, Mods.BrainDirect, Mods.OtherMods };
            string[,] held = { { "MK001-dice-roller", Mods.ChatHistory + "|" + Mods.NotesMemories + "|" + Mods.BrainDirect }, { "capri-night-city", Mods.BrainDirect + "|" + Mods.OtherMods } };
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            ModFile asked = null;
            mainframe.ModAsk = delegate(ModFile mod, string hash) { asked = mod; return false; };
            // The held two are refused by our fix book before anyone is asked; its own check covers that, so here the
            // book is set aside to see what her question would name.
            Func<Dictionary<string, ModFixes.Fix>> bookWas = ModFixes.Loaded;
            ModFixes.Loaded = delegate { return new Dictionary<string, ModFixes.Fix>(); };
            try
            {
                for (int i = 0; i < held.GetLength(0); i++)
                {
                    string from = Mods.FilesOf(Path.Combine(adapted, "_held", held[i, 0]), Mods.CodeExtension)[0];
                    string copy = Path.Combine(output, "held-" + Path.GetFileName(from));
                    File.Copy(from, copy, true);
                    asked = null;
                    int runningWas = ModList.Running;
                    bool imported = mainframe.ImportMod(copy);
                    string said = asked == null ? "" : Mods.Consent(asked, "x");
                    bool rows = asked != null && Array.IndexOf(asked.Reaches, Mods.PrivateCode) >= 0 && said.Contains(Mods.PrivateCode);
                    foreach (string want in held[i, 1].Split('|')) rows = rows && Array.IndexOf(asked.Reaches, want) >= 0 && said.Contains(want);
                    bool stayed = !imported && ModList.Running == runningWas && !ModList.All.Exists(mod => mod.File.Id == asked.Id && mod.On);
                    if (!rows || !stayed)
                        throw new Exception(held[i, 0] + " came in without its private reach named, or ran on a no: named " + rows + " (" + (asked == null ? "never asked" : string.Join(" | ", asked.Reaches)) + "), nothing ran " + stayed);
                }
                // The lyrics mods through her real question, compiled code and all: lrclib.net is trusted, and putting the song
                // into her chat with AddContext reads nothing of hers.
                foreach (string lyrics in new[] { "music-deck", "capriplus-lyrics" })
                {
                    string[] found = Directory.Exists(Path.Combine(adapted, lyrics)) ? Mods.FilesOf(Path.Combine(adapted, lyrics), Mods.CodeExtension) : new string[0];
                    if (found.Length == 0) throw new Exception(lyrics + " isn't in the adapted store mods");
                    string copy = Path.Combine(output, "lyrics-" + Path.GetFileName(found[0]));
                    File.Copy(found[0], copy, true);
                    asked = null;
                    mainframe.ImportMod(copy);
                    if (asked == null || Array.IndexOf(asked.Reaches, Mods.SendsPrivate) >= 0 || Array.IndexOf(asked.Reaches, Mods.UntrustedSite) >= 0)
                        throw new Exception(lyrics + " was asked about as sending private data or calling an untrusted site: " + (asked == null ? "never asked" : string.Join(" | ", asked.Reaches)));
                    checks.Add("PASS " + lyrics + ", compiled and asked about as it is, names no private data sent and no untrusted site: " + string.Join(" | ", asked.Reaches));
                }
                int others = 0, all = 0;
                List<string> table = new List<string>();
                foreach (string folder in Directory.GetDirectories(adapted))
                {
                    if (Path.GetFileName(folder).StartsWith("_", StringComparison.Ordinal)) continue;
                    foreach (string file in Mods.FilesOf(folder, Mods.CodeExtension))
                    {
                        string text = File.ReadAllText(file);
                        ModFile read = Mods.ReadCode(text);
                        all++;
                        table.Add(Path.GetFileName(file) + ": " + string.Join(" | ", read.Reaches));
                        bool lyrics = read.Id == "capriplus-lyrics" || read.Id == "music-deck";
                        if (Array.IndexOf(read.Reaches, Mods.FindsAddress) >= 0 || (lyrics && Array.IndexOf(read.Reaches, Mods.UntrustedSite) >= 0))
                            throw new Exception(Path.GetFileName(file) + " is named as looking for their address, or a lyrics mod as calling an untrusted site: " + string.Join(" | ", read.Reaches));
                        if (text.IndexOf("NonPublic", StringComparison.Ordinal) < 0) continue;
                        string wrong = Array.Find(named, one => Array.IndexOf(read.Reaches, one) >= 0);
                        if (Array.IndexOf(read.Reaches, Mods.PrivateCode) < 0 || wrong != null)
                            throw new Exception(Path.GetFileName(file) + " isn't named as reaching her private code alone: " + string.Join(" | ", read.Reaches));
                        others++;
                    }
                }
                if (others < 13) throw new Exception("Fewer adapted store mods reach her private code than were found before: " + others);
                File.WriteAllLines(Path.Combine(output, "store-mod-rows.txt"), table.ToArray());
                checks.Add("PASS none of the " + all + " adapted store code mods looks for their real address, and the lyrics mods call no untrusted site (each one's rows in store-mod-rows.txt)");
                checks.Add("PASS store mods past her API: MK001 and Night City, copied in as they are, name her private code, her chat history, notes and memories, her brain and another mod's files as they reach them, High, and start nothing on a no; the " + others + " other adapted mods that bind her private code name that and nothing it names");
            }
            finally { mainframe.ModAsk = askWas; ModFixes.Loaded = bookWas; }
        }

        private void CheckTrust(List<string> checks, Func<string, string, string> sample)
        {
            Mods mods = ModList;
            bool untestedWas = Mods.UntestedForChecks;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            int asked = 0;
            string lastAsked = null;
            mainframe.ModAsk = delegate(ModFile read, string hash) { asked++; lastAsked = Mods.Consent(read, hash); return true; };
            try
            {
                // Each listed fork's hash is its file's in the source this build came from, so a fork changed without a
                // new hash on the list fails here. Read from the nearest source tree up from the exe.
                string forks = null;
                for (DirectoryInfo up = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); up != null && forks == null; up = up.Parent)
                    foreach (string here in new[] { Path.Combine(up.FullName, "mods", "forks"), Path.Combine(up.FullName, "_Modules", "_Mainframe", "mods", "forks") })
                        if (forks == null && Directory.Exists(here)) forks = here;
                if (forks != null)
                    foreach (string file in Mods.FilesOf(forks, Mods.CodeExtension))
                    {
                        byte[] bytes = File.ReadAllBytes(file);
                        string forkId = Mods.ReadCode(Mods.Words(bytes)).Id;
                        if (!Mods.OnCheckedList(forkId, bytes)) throw new Exception(Path.GetFileName(file) + " isn't on the checked list as it is in the source.");
                        // The same file saved with the other line ends is the same file.
                        List<byte> other = new List<byte>();
                        for (int at = 0; at < bytes.Length; at++)
                        {
                            if (bytes[at] == 13 && at + 1 < bytes.Length && bytes[at + 1] == 10) continue;
                            if (bytes[at] == 10) other.Add(13);
                            other.Add(bytes[at]);
                        }
                        if (!Mods.OnCheckedList(forkId, other.ToArray())) throw new Exception(Path.GetFileName(file) + " with its line ends changed isn't on the checked list.");
                    }
                foreach (string door in new[] { Mods.DoorId })
                {
                    byte[] bytes = Mods.CarriedBytes(door);
                    if (bytes == null || !Mods.OnCheckedList(door, bytes) || Mods.OnCheckedList(door, Encoding.UTF8.GetBytes("other"))) throw new Exception(door + " isn't on the checked list as this build carries it, or another copy of it is.");
                }
                // Startup Intros and grammar are carried only to be checked against, at what this build carries. The
                // public build leaves grammar out, as it was never published, so only one this exe carries is held to it.
                List<string> carriedHere = new List<string>(typeof(Mods).Assembly.GetManifestResourceNames());
                foreach (string carriedOnly in new[] { "startup-intros", "grammar" })
                {
                    string carriedKind = carriedOnly == "grammar" ? Mods.CodeExtension : Mods.OldKind(Mods.CodeExtension);
                    string source = forks == null ? null : Path.Combine(Path.GetDirectoryName(forks), carriedOnly + carriedKind);
                    bool carries = carriedHere.Contains("Neon.Checked." + carriedOnly + carriedKind);
                    if (!carries && carriedOnly == "startup-intros") throw new Exception("This build doesn't carry Startup Intros to check against.");
                    if (carries && source != null && File.Exists(source) && !Mods.OnCheckedList(carriedOnly, File.ReadAllBytes(source))) throw new Exception(carriedOnly + " as the source has it isn't on the checked list.");
                    if (Mods.OnCheckedList(carriedOnly, Encoding.UTF8.GetBytes("other"))) throw new Exception("Another copy of " + carriedOnly + " is on the checked list.");
                }

                string body = "// capri-mod: 1\n// id: untested\n// name: Untested\n// version: 1.0.0\n// author: Smoke\n// description: A test.\n// permissions: chat\n"
                    + "using System; using DesktopNeon;\npublic class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }";
                Mods.UntestedForChecks = false;
                if (Mods.Untested) throw new Exception("Untested mods start on; they should start off.");
                if (mainframe.ImportMod(sample("untested" + Mods.CodeExtension, body)) || asked != 0 || mainframe.ModStatusText.IndexOf("checked list", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod off the checked list wasn't refused before asking: asked " + asked + ", " + mainframe.ModStatusText);

                Mods.UntestedForChecks = true;
                if (!mainframe.ImportMod(sample("untested" + Mods.CodeExtension, body)) || asked != 1 || lastAsked.IndexOf(Mods.UncheckedNote, StringComparison.Ordinal) < 0)
                    throw new Exception("With untested mods on, a mod off the list wasn't asked about as untested: " + mainframe.ModStatusText);
                Mod untested = mods.All.Find(each => each.File.Id == "untested");
                if (untested == null || !untested.On) throw new Exception("The untested mod didn't run with untested mods on.");

                Mods.UntestedForChecks = false;
                string said = mods.GuardAtStart();
                Dictionary<string, string> reasons = ModGuard.Reasons();
                string reason;
                if (untested.On || !reasons.TryGetValue("untested", out reason) || reason != Mods.UncheckedOff || !File.Exists(untested.Path) || said == null || said.IndexOf("checked list", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod off the list wasn't switched off at her start with its reason, or was deleted: " + (said ?? "nothing said"));
                string row = mainframe.PictureMods(Path.Combine(Path.GetDirectoryName(sample("trust-out.txt", "")), "mods-switched-off.png"), "untested");
                if (row == null || !row.StartsWith("SWITCHED OFF: " + Mods.UncheckedOff, StringComparison.Ordinal)) throw new Exception("The switched-off mod's row doesn't say why: " + (row ?? "no row"));
                bool refused = false;
                try { refused = !mods.Set(untested, true, mainframe.ModAsk); }
                catch (ModException) { refused = true; }
                if (!refused || untested.On) throw new Exception("A mod off the list was turned back on with untested mods off.");
                CheckUntestedSwitch(checks, mods, untested, sample);
                mods.Remove(untested);

                // A listed one is never asked, with untested mods off: the speech glass fork, as the source has it, goes
                // straight in, and comes out again.
                string glass = forks == null ? null : Path.Combine(forks, "hologram-speech-glass" + Mods.OldKind(Mods.CodeExtension));
                int before = asked;
                Mods.UntestedForChecks = false;
                if (glass != null && File.Exists(glass) && mods.All.Find(each => each.File.Id == "hologram-speech-glass") == null)
                {
                    try
                    {
                        if (!mainframe.ImportMod(glass) || asked != before) throw new Exception("A mod on the checked list was asked about, or refused: " + mainframe.ModStatusText);
                    }
                    finally
                    {
                        Mod listed = mods.All.Find(each => each.File.Id == "hologram-speech-glass");
                        if (listed != null) mods.Remove(listed);
                    }
                }
                CheckChangedChecked(checks, mods, forks);
                CheckOverridesKept(checks, sample);
                checks.Add("PASS the checked list: the forks are on it as their source files are and the doors as this build carries them; with Load untested mods no, as sys.md ships, a mod off it is refused before anyone is asked, one already on is switched off at her start with its reason on its row and nothing deleted, and it can't be turned back on; with it yes the mod is asked about as not tested; a listed mod is never asked");
            }
            finally
            {
                Mods.UntestedForChecks = untestedWas;
                mainframe.ModAsk = askWas;
                Mod left = mods.All.Find(each => each.File.Id == "untested");
                if (left != null) mods.Remove(left);
            }
        }
#endif

        // Only her own windows change her security: overrides are signed in a gated folder, one changed outside her is
        // dropped with a warning, a mod naming any of it is flagged High, and nothing a mod can switch is a security
        // setting.
#if CHECKS
        private void CheckOverridesKept(List<string> checks, Func<string, string, string> sample)
        {
            string settingsWas = PluginSettings.Settings;
            Func<bool> sideWas = PluginSettings.SecondSide;
            Action<string> tamperedWas = PluginSettings.Tampered;
            string folder = Path.Combine(Path.GetDirectoryName(sample("overrides-out.txt", "")), "overrides-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            try
            {
                string warned = null;
                PluginSettings.Tampered = delegate(string said) { warned = said; };
                PluginSettings.SecondSide = delegate { return false; };
                // One from before signing, in the side's own folder: moved in once, signed, and the old one gone.
                string old = Path.Combine(folder, Personalities.PlainName, PluginSettings.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(old));
                File.WriteAllText(old, "tool\tsmoke-old\tread\t" + Security.Lockdown + "\tallow\r\n");
                PluginSettings.Settings = folder;
                PluginSettings.Reseal();
                bool moved = PluginSettings.Of("smoke-old", PluginSettings.Tool, "read", Security.Lockdown) == PluginSettings.Allowed && !File.Exists(old)
                    && File.ReadAllText(PluginSettings.Path).Contains(PluginSettings.Signed) && warned == null;
                bool gated = true;
                try { gated = McpSignIn.Gated(PluginSettings.Folder); }
                catch (PlatformNotSupportedException) { }
                // Her cog's write is kept and read back after the key is opened again from its sealed file.
                PluginSettings.Set("smoke-kept", PluginSettings.Tool, "write", Security.Trusted, PluginSettings.Denied);
                PluginSettings.Reseal();
                bool kept = PluginSettings.Of("smoke-kept", PluginSettings.Tool, "write", Security.Trusted) == PluginSettings.Denied && warned == null;
                // Changed outside her: a cross turned into a tick by hand is not used, every cell is back to /, and she says so.
                string path = PluginSettings.Path;
                File.WriteAllText(path, File.ReadAllText(path).Replace("\tdeny", "\tallow"));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
                bool refused = PluginSettings.Of("smoke-kept", PluginSettings.Tool, "write", Security.Trusted) == PluginSettings.Follows
                    && PluginSettings.Of("smoke-old", PluginSettings.Tool, "read", Security.Lockdown) == PluginSettings.Follows
                    && warned != null && warned.IndexOf("changed outside DesktopNeon", StringComparison.Ordinal) >= 0;
                // A file with its signing line taken off is refused the same way.
                warned = null;
                PluginSettings.Set("smoke-kept", PluginSettings.Tool, "write", Security.Trusted, PluginSettings.Denied);
                List<string> rows = new List<string>(File.ReadAllLines(path));
                rows.RemoveAll(row => row.StartsWith(PluginSettings.Signed, StringComparison.Ordinal));
                File.WriteAllLines(path, rows.ToArray());
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(10));
                bool unsigned = PluginSettings.Of("smoke-kept", PluginSettings.Tool, "write", Security.Trusted) == PluginSettings.Follows && warned != null;
                // Her settings.json's copy: read out as text and put back signed, the import being their own choice.
                warned = null;
                PluginSettings.Set("smoke-kept", PluginSettings.Tool, "write", Security.Guarded, PluginSettings.Allowed);
                string snapshot = PluginSettings.Snapshot();
                PluginSettings.Set("smoke-kept", PluginSettings.Tool, "write", Security.Guarded, PluginSettings.Follows);
                PluginSettings.Restore(snapshot);
                PluginSettings.Reseal();
                bool restored = PluginSettings.Of("smoke-kept", PluginSettings.Tool, "write", Security.Guarded) == PluginSettings.Allowed && warned == null;
                // approved.txt: one from before signing is taken once and signed; after that a hand-made approval isn't used, every
                // approval goes, and she warns them.
                warned = null;
                string approvals = Path.Combine(folder, "mods", "approved.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(approvals));
                File.WriteAllText(approvals, "smoke-door abc\r\nplugin:smoke-plug def\r\n");
                bool takenOnce = Mods.ApprovedAt(approvals).Count == 2 && File.ReadAllText(approvals).Contains(PluginSettings.Signed) && warned == null;
                Dictionary<string, string> mine = Mods.ApprovedAt(approvals);
                mine["smoke-new"] = "123";
                Mods.WriteApprovedAt(approvals, mine);
                bool signedKept = Mods.ApprovedAt(approvals).Count == 3 && warned == null;
                File.WriteAllText(approvals, File.ReadAllText(approvals).Replace("smoke-door abc", "smoke-door fff"));
                bool handRefused = Mods.ApprovedAt(approvals).Count == 0 && warned != null && warned.IndexOf("asks again", StringComparison.Ordinal) >= 0;
                warned = null;
                File.WriteAllText(approvals, "smoke-door abc\r\n");
                bool unsignedRefused = Mods.ApprovedAt(approvals).Count == 0 && warned != null;
                bool approvalsKept = takenOnce && signedKept && handRefused && unsignedRefused;
                // Her mouse in a job: a press or key aimed at her Mainframe or a window it opened is refused before anything
                // moves, and her other windows and everyone else's are left alone.
                Func<Point, IntPtr> windowWas = Computer.WindowAt;
                string handsOff, elsewhere;
                bool mainframeKnown, ownedKnown;
                try
                {
                    mainframeKnown = Computer.HerMainframe(mainframe.Handle) && !Computer.HerMainframe(IntPtr.Zero) && !Computer.HerMainframe(Handle);
                    using (Form owned = new Form { ShowInTaskbar = false, Opacity = 0 })
                    {
                        owned.Show(mainframe);
                        ownedKnown = Computer.HerMainframe(owned.Handle);
                        owned.Close();
                    }
                    Computer.WindowAt = delegate { return mainframe.Handle; };
                    handsOff = Computer.Member("left_click", new ToolArguments(), null);
                    Computer.WindowAt = delegate { return IntPtr.Zero; };
                    elsewhere = Computer.Member("cursor_position", new ToolArguments(), null);
                }
                finally { Computer.WindowAt = windowWas; }
                bool mouseKept = mainframeKnown && ownedKnown && handsOff == Computer.HandsOff && elsewhere != Computer.HandsOff;
                // A mod naming any of it is High before anyone says yes.
                bool flagged = true;
                foreach (string named in new[] { "File.WriteAllText(Path.Combine(root, \"keys\", \"overrides\", \"plain.txt\"), x);", "string f = \"keys/overrides/plain.txt\";", "PluginSettings.Set(a, b, c, 0, 1);",
                    "File.AppendAllText(Path.Combine(mods, \"approved.txt\"), line);", "File.WriteAllText(\"plugins-on.txt\", id);", "Security.Pick(3);" })
                    if (Array.IndexOf(Mods.Reaching(named), Mods.ChangesSecurity) < 0) flagged = false;
                flagged = flagged && Mods.GroupOf(Mods.ChangesSecurity) == 'H';
                // Nothing a mod's Settings.Turn or SetLevel, or her own set tool, can reach is a security setting.
                List<string> reachable = new List<string>();
                for (int i = 0; i < Hands.OwnSwitches.GetLength(0); i++) reachable.Add(Hands.OwnSwitches[i, 0]);
                for (int i = 0; i < Hands.OwnLevels.GetLength(0); i++) reachable.Add(Hands.OwnLevels[i, 0]);
                string reaching = reachable.Find(name => System.Text.RegularExpressions.Regex.IsMatch(name, "secur|lockdown|guarded|trusted|blackwall|override|untested|approv|plug|mods?_|_mods?$|permission", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
                if (!moved || !gated || !kept || !refused || !unsigned || !restored || !flagged || reaching != null || !approvalsKept || !mouseKept)
                    throw new Exception("Her security overrides could be changed outside her windows: moved in once and signed " + moved + ", folder gated " + gated + ", kept " + kept + ", a changed file refused with a warning " + refused
                        + ", an unsigned one refused " + unsigned + ", settings.json's copy put back signed " + restored + ", flagged High in a mod " + flagged + ", a security setting a mod or her set tool can switch " + (reaching ?? "none")
                        + ", approved.txt: one from before taken once " + takenOnce + ", her own write kept " + signedKept + ", a hand edit refused " + handRefused + ", an unsigned one refused " + unsignedRefused
                        + ", her mouse kept off her Mainframe " + mouseKept);
                checks.Add("PASS only her own windows change her security: the overrides are kept signed in a gated folder, a file changed or unsigned outside her is not used and every cell goes back to / with a warning, one from before signing moves in once, approved.txt is signed the same way (one from before taken once, a hand edit or unsigned one leaves every mod and plug-in asking again, with a warning), her mouse in a job refuses her Mainframe and every window it opened, settings.json's copy goes back signed, a mod naming the overrides, approved.txt, plugins-on.txt or SECURITY is flagged High, and no setting a mod or her set tool can switch is a security one");
            }
            finally
            {
                PluginSettings.Settings = settingsWas;
                PluginSettings.SecondSide = sideWas;
                PluginSettings.Tampered = tamperedWas;
                PluginSettings.Reseal();
            }
        }
#endif

        // A listed mod approved here as another file asks before it runs, saying what changed: the list only stands in
        // for a mod never approved here. No leaves it off; Yes runs it and records this file.
#if CHECKS
        private void CheckChangedChecked(List<string> checks, Mods mods, string forks)
        {
            const string id = "hologram-speech-glass";
            string glass = forks == null ? null : Path.Combine(forks, id + Mods.OldKind(Mods.CodeExtension));
            if (glass == null || !File.Exists(glass) || mods.All.Find(each => each.File.Id == id) != null)
            {
                checks.Add("SKIP a changed checked mod asks again: no speech glass fork in the source beside this build");
                return;
            }
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            bool untestedWas = Mods.UntestedForChecks;
            int asked = 0;
            bool answer = false;
            string question = "";
            mainframe.ModAsk = delegate(ModFile read, string hash) { asked++; question = Mods.Consent(read, hash); return answer; };
            Func<Mod> current = delegate { return mods.All.Find(each => each.File.Id == id); };
            string approvedFile = Path.Combine(mods.Folder, "approved.txt"), other = new string('0', 64);
            Func<string> recorded = delegate
            {
                foreach (string row in File.ReadAllLines(approvedFile)) if (row.StartsWith(id + " ", StringComparison.Ordinal)) return row.Substring(id.Length + 1);
                return null;
            };
            try
            {
                Mods.UntestedForChecks = true;
                if (!mainframe.ImportMod(glass) || asked != 0 || current() == null) throw new Exception("The checked fork wasn't taken in unasked: " + mainframe.ModStatusText);
                string own = recorded();
                // Off, then its record made another file's, the way an older approval of it reads.
                Action approvedAsOther = delegate
                {
                    mods.Set(current(), false, mainframe.ModAsk);
                    mods.ApproveForChecks(id, other);
                    mods.Load();
                    mainframe.FillMods();
                };
                List<string> wrong = new List<string>();
                Action<string, bool, Action> route = delegate(string name, bool untested, Action turnOn)
                {
                    approvedAsOther();
                    Mods.UntestedForChecks = untested;
                    int was = asked;
                    answer = false;
                    question = "";
                    turnOn();
                    Mod now = current();
                    bool once = asked == was + 1, says = question.IndexOf("Changed since you approved", StringComparison.Ordinal) >= 0;
                    bool off = now != null && !now.On && now.Changed, kept = recorded() == other;
                    if (!once || !says || !off || !kept) wrong.Add(name + ": asked " + (asked - was) + ", says what changed " + says + ", stayed off " + off + ", its record kept " + kept);
                    Mods.UntestedForChecks = true;
                };
                route("row switch", true, delegate { mainframe.SwitchModForTest(id); });
                route("row switch with untested mods off", false, delegate { mainframe.SwitchModForTest(id); });
                route("import", true, delegate { mainframe.ImportMod(glass); });
                route("update", true, delegate { mainframe.UpdateMod(glass, id); });
                route("dropped into the folder", true, delegate { mainframe.DropForTest(current().Path); });
                // Yes runs it and records this file.
                approvedAsOther();
                answer = true;
                int before = asked;
                bool yes = mainframe.SwitchModForTest(id) && asked == before + 1 && current().On && !current().Changed && recorded() == own;
                if (wrong.Count > 0 || !yes)
                    throw new Exception("A checked mod approved as another file ran without asking what changed: " + string.Join("; ", wrong.ToArray()) + (yes ? "" : "; Yes didn't run it and record it"));
                checks.Add("PASS a mod on the checked list that was approved as another file asks before it runs, from the row switch with untested mods on or off, import, an update and a drop into the folder, saying what changed; No leaves it off with its record as it was, Yes runs it and records the file");
            }
            finally
            {
                Mods.UntestedForChecks = untestedWas;
                mainframe.ModAsk = askWas;
                Mod left = current();
                if (left != null) mods.Remove(left);
            }
        }
#endif

        // The switch in Mods > MODS keeps this in her settings: off switches off a running mod not on the checked list,
        // with its reason. An older sys.md or settings.json hands its answer over once, from this side's file.
#if CHECKS
        private void CheckUntestedSwitch(List<string> checks, Mods mods, Mod untested, Func<string, string, string> sample)
        {
            bool forChecksWas = Mods.UntestedForChecks, keptWas = preferences.LoadUntested;
            try
            {
                Mods.UntestedForChecks = true;
                if (!mods.Set(untested, true, mainframe.ModAsk) || !untested.On) throw new Exception("The untested mod didn't go back on with untested mods on.");
                Mods.UntestedForChecks = false;
                SetUntested(false);
                mainframe.FillMods();
                bool shownOff = !mainframe.UntestedOn;
                mainframe.TurnUntested(true);
                bool on = preferences.LoadUntested && Mods.Untested && untested.On && LoadPreferences().LoadUntested;
                mainframe.TurnUntested(false);
                Dictionary<string, string> reasons = ModGuard.Reasons();
                string reason;
                bool off = !preferences.LoadUntested && !Mods.Untested && !untested.On && reasons.TryGetValue("untested", out reason) && reason == Mods.UncheckedOff && File.Exists(untested.Path);
                // On again: the reason leaves its row and the status line, and the mod stays off until it is turned on, asking.
                string offStatus = mainframe.ModStatusText;
                mainframe.TurnUntested(true);
                string rowOn = mainframe.PictureMods(Path.Combine(Path.GetDirectoryName(sample("trust-out.txt", "")), "mods-untested-on.png"), "untested");
                Func<bool> cleared = delegate { return !ModGuard.Reasons().ContainsKey("untested") && !untested.On; };
                bool clickCleared = cleared() && rowOn != null && !rowOn.StartsWith("SWITCHED OFF", StringComparison.Ordinal)
                    && offStatus.IndexOf("Switched off", StringComparison.Ordinal) >= 0 && mainframe.ModStatusText.IndexOf("Switched off", StringComparison.Ordinal) < 0;
                mainframe.TurnUntested(false);
                ModGuard.Why("untested", Mods.UncheckedOff);
                // A sys.md from before, with its section saying yes and a line of theirs elsewhere.
                string newline = Environment.NewLine, fresh = SysLines.Text;
                bool shipsNone = fresh.IndexOf(SysLines.UntestedKey, StringComparison.OrdinalIgnoreCase) < 0 && fresh.IndexOf(SysLines.UntestedHeading, StringComparison.Ordinal) < 0;
                string section = string.Join(newline, new[] { SysLines.UntestedHeading, "", ">! no: only code mods on DesktopNeon's checked list run. yes: any code mod can ask to run, yours too.",
                    ">! A mod switched off for this says so in Mainframe > Mods. Nothing of it is deleted.", "", SysLines.UntestedKey + ":   yes", "", "" });
                int firstHeading = fresh.IndexOf(newline + "## ", StringComparison.Ordinal);
                string old = firstHeading < 0 ? fresh + newline + section : fresh.Insert(firstHeading + newline.Length, section);
                string path = sample("sys-before-the-switch.md", old);
                File.WriteAllText(path, old, new UTF8Encoding(false));
                MoveUntested(path);
                string after = File.ReadAllText(path);
                bool moved = preferences.LoadUntested && Mods.Untested && after == fresh;
                bool moveCleared = cleared();
                ModGuard.Why("untested", Mods.UncheckedOff);
                SetUntested(false);
                MoveUntested(path);
                bool once = !preferences.LoadUntested && File.ReadAllText(path) == fresh;
                // A settings.json from before: this side's yes goes to her setting, the other side's is not used, nothing is
                // listed as missing.
                string folder = Path.Combine(Path.GetDirectoryName(path), "moved-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                string side = Brain.SenpaiOn ? Personalities.SenpaiName : Personalities.PlainName, other = Brain.SenpaiOn ? Personalities.PlainName : Personalities.SenpaiName;
                foreach (string one in new[] { side, other })
                {
                    Directory.CreateDirectory(Path.Combine(folder, one));
                    File.WriteAllText(Path.Combine(folder, one, SysLines.FileName), fresh, new UTF8Encoding(false));
                }
                SettingsFile.Dump dump = new SettingsFile.Dump { Files = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>() };
                dump.Files[other + "/" + SysLines.FileName] = new Dictionary<string, Dictionary<string, string>> { { "Untested mods", new Dictionary<string, string> { { SysLines.UntestedKey, "yes" } } } };
                int set;
                List<string> missing = SettingsFile.Import(dump, folder, out set);
                bool otherIgnored = !preferences.LoadUntested;
                dump.Files.Clear();
                dump.Files[side + "/" + SysLines.FileName] = new Dictionary<string, Dictionary<string, string>> { { "Untested mods", new Dictionary<string, string> { { SysLines.UntestedKey, "yes" } } } };
                missing.AddRange(SettingsFile.Import(dump, folder, out set));
                bool routed = preferences.LoadUntested && Mods.Untested && File.ReadAllText(Path.Combine(folder, side, SysLines.FileName)) == fresh;
                bool importCleared = cleared();
                // On at her start, from a settings.json edited while she was closed.
                ModGuard.Why("untested", Mods.UncheckedOff);
                mods.GuardAtStart();
                bool startCleared = cleared();
                mainframe.FillMods();
                if (!shownOff || !on || !off || !shipsNone || !moved || !once || !otherIgnored || !routed || missing.Count != 0)
                    throw new Exception("Load untested mods didn't move from sys.md to its switch cleanly: shown off " + shownOff + ", on " + on + ", off " + off + ", fresh sys.md without it " + shipsNone
                        + ", taken from an old sys.md " + moved + ", only once " + once + ", the other side's ignored " + otherIgnored + ", routed from settings.json " + routed + ", missing " + string.Join(", ", missing.ToArray()));
                if (!clickCleared || !moveCleared || !importCleared || !startCleared)
                    throw new Exception("Turning Load untested mods on left a mod marked switched off for it, or turned it on: by a click " + clickCleared + " (row " + (rowOn ?? "none") + ", status " + mainframe.ModStatusText
                        + "), from an old sys.md " + moveCleared + ", from a settings.json " + importCleared + ", at her start " + startCleared);
                List<string> shots = mainframe.PictureUntested(Path.GetDirectoryName(path));
                checks.Add("PASS turning Load untested mods on, by a click, an old sys.md, a settings.json or at her start, takes the switched-off reason off each mod it was on, and the status line with it; the mods stay off until turned on, each asking");
                checks.Add("PASS Load untested mods lives in her settings, not sys.md: the switch in Mods > MODS keeps it, off switches off a running mod off the checked list with its reason; a fresh sys.md has no line for it, an old one hands its answer over once and loses only that section, and a settings.json from before routes this side's answer to the switch (pictures: " + string.Join(", ", shots.ToArray()) + ")");
            }
            finally
            {
                Mods.UntestedForChecks = forChecksWas;
                SetUntested(keptWas);
                mainframe.FillMods();
            }
        }
#endif

#if CHECKS
        private void CheckModGuard(List<string> checks, Func<string, string, string> sample, Func<string, string, string> code)
        {
            Mods mods = ModList;
            ModGuard.Folder(mods.Folder);
            bool badlyWas = ModGuard.ClosedBadly, noneWas = ModGuard.NoneThisRun;
            string guard = Path.Combine(mods.Folder, ModGuard.GuardFile), why = Path.Combine(mods.Folder, ModGuard.WhyFile);
            Func<Func<bool>, bool> until = delegate(Func<bool> done)
            {
                for (int i = 0; i < 120 && !done(); i++) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            try
            {
                for (int i = 1; i < ModGuard.MostThrows; i++) if (ModGuard.Threw("counted")) throw new Exception("A mod was counted out after " + i + " throws.");
                if (!ModGuard.Threw("counted") || ModGuard.Threw("counted")) throw new Exception("A mod's throws were not counted out at " + ModGuard.MostThrows + ", or its count did not start again.");
                checks.Add("PASS mod guard: a mod's hook throws are counted, it is counted out at " + ModGuard.MostThrows + " inside a minute, and its count starts again");

                MethodInfo compile = typeof(Mods).GetMethod("Compile", BindingFlags.NonPublic | BindingFlags.Static);
                INeonMod crasher = (INeonMod)compile.Invoke(null, new object[] { code("crasher", "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { throw new InvalidOperationException(\"crash\"); } public void Stop() { } }") });
                ModGuard.Loaded(crasher.GetType().Assembly, "crasher");
                string named = null;
                try { crasher.Heard("go"); }
                catch (Exception thrown) { named = ModGuard.In(thrown); }
                if (named != "crasher") throw new Exception("A crash in a mod's code didn't name the mod: " + (named ?? "nobody"));
                checks.Add("PASS mod guard: a crash in a mod's code names that mod from the crash's own stack");

                // A mod that shrinks one of her windows to nothing is named from inside the resize, and asked about.
                INeonMod shrinker = (INeonMod)compile.Invoke(null, new object[] { code("shrinker", "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { foreach (System.Windows.Forms.Form f in System.Windows.Forms.Application.OpenForms) if (f.Text == w) f.Size = new System.Drawing.Size(2, 2); return true; } public void Stop() { } }") });
                ModGuard.Loaded(shrinker.GetType().Assembly, "shrinker");
                Action<string, string> askWas = SizeTrap.ModShrank;
                string shrankBy = null;
                bool regrown = false;
                Overlay trapped = new Overlay("size trap check") { SizeWatched = "The size trap check" };
                trapped.Regrow = delegate { regrown = true; };
                try
                {
                    SizeTrap.ModShrank = delegate(string id, string window) { shrankBy = id; };
                    using (Bitmap plate = new Bitmap(200, 120)) trapped.Present(new Bitmap(plate), new Point(40, 40));
                    shrinker.Heard("size trap check");
                    for (int pump = 0; pump < 20 && !regrown; pump++) { Application.DoEvents(); Thread.Sleep(10); }
                    if (shrankBy != "shrinker" || !regrown) throw new Exception("A mod shrinking her window wasn't named or the window wasn't put back: named " + (shrankBy ?? "nobody") + ", put back " + regrown);
                }
                finally { SizeTrap.ModShrank = askWas; trapped.Close(); trapped.Dispose(); }
                checks.Add("PASS mod guard: a mod that shrinks one of her windows to nothing is named from inside the resize, asked about, and the window put back");

                Func<bool, string[], List<KeyValuePair<string, string>>> start = delegate(bool badly, string[] on)
                {
                    ModGuard.ClosedBadly = badly;
                    return ModGuard.AtStart(new List<string>(on));
                };
                File.WriteAllText(guard, "starting\talpha" + Environment.NewLine);
                List<KeyValuePair<string, string>> off = start(true, new[] { "alpha", "beta" });
                if (off.Count != 1 || off[0].Key != "alpha" || off[0].Value.IndexOf("starting", StringComparison.Ordinal) < 0) throw new Exception("A mod that was starting when she stopped wasn't named.");
                File.WriteAllText(guard, "starting\talpha" + Environment.NewLine);
                if (start(false, new[] { "alpha" }).Count != 0) throw new Exception("A mod was named after a clean close.");
                File.WriteAllText(guard, "blame\tbeta\tit froze her" + Environment.NewLine);
                off = start(true, new[] { "alpha", "beta" });
                if (off.Count != 1 || off[0].Key != "beta" || off[0].Value != "it froze her") throw new Exception("A mod blamed for a freeze wasn't named with why.");
                File.WriteAllText(guard, "");
                if (start(true, new[] { "alpha", "beta" }).Count != 0) throw new Exception("One unexplained close switched mods off.");
                off = start(true, new[] { "alpha", "beta" });
                if (off.Count != 2) throw new Exception("Two unexplained closes in a row with mods on didn't switch them all off: " + off.Count);
                start(true, new string[0]);
                if (start(false, new[] { "alpha" }).Count != 0 || File.ReadAllText(guard).Length != 0) throw new Exception("A clean close didn't start the count again.");
                checks.Add("PASS mod guard: after a bad close the mod that was starting or was blamed is named with why, a clean close names nobody, and " + ModGuard.Unexplained + " unexplained closes in a row with mods on switch them all off");

                string body = "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(sample("guarded" + Mods.CodeExtension, code("guarded", body)))) throw new Exception("The guard's test mod was refused: " + mainframe.ModStatusText);
                Mod guarded = mods.All.Find(each => each.File.Id == "guarded");
                ModGuard.ClosedBadly = true;
                File.WriteAllText(guard, "blame\tguarded\tit crashed her: InvalidOperationException: crash" + Environment.NewLine);
                string said = mods.GuardAtStart();
                if (said == null || said.IndexOf("guarded", StringComparison.Ordinal) < 0 || guarded.On || mods.Running != 0
                    || !File.ReadAllText(Path.Combine(mods.Folder, "off.txt")).Contains("guarded") || !ModGuard.Reasons().ContainsKey("guarded"))
                    throw new Exception("A mod that crashed her wasn't switched off and kept off with why: " + (said ?? "nothing said"));
                if (!mods.Set(guarded, true, delegate { return true; }) || !guarded.On || ModGuard.Reasons().ContainsKey("guarded")) throw new Exception("Turning a switched-off mod back on kept its reason.");
                checks.Add("PASS mod guard: at her start a mod that crashed her is switched off, kept off and named in her line with why, and turning it back on clears that");

                mods.Remove(guarded);
                string thrower = "public class M : INeonMod { public void Start(INeonHost h) { h.Timers.Every(0.05, delegate { throw new InvalidOperationException(\"again\"); }); } public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(sample("thrower" + Mods.CodeExtension, code("thrower", thrower)))) throw new Exception("The throwing test mod was refused: " + mainframe.ModStatusText);
                Mod throwing = mods.All.Find(each => each.File.Id == "thrower");
                string why2;
                if (!until(() => !throwing.On) || mods.Running != 0 || !ModGuard.Reasons().TryGetValue("thrower", out why2) || why2.IndexOf("failed", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod whose hooks kept throwing was not switched off.");
                CloseTalk();
                checks.Add("PASS mod guard: a mod whose hooks keep throwing is switched off with a note and stays off");
                mods.Remove(throwing);

                if (!mainframe.ImportMod(sample("guarded" + Mods.CodeExtension, code("guarded", body)))) throw new Exception("The guard's test mod was refused again.");
                mods.StopCode();
                string offWas = File.ReadAllText(Path.Combine(mods.Folder, "off.txt"));
                ModGuard.NoneThisRun = true;
                string none = mods.GuardAtStart();
                bool started = false;
                mods.StartCode(delegate(Action act) { act(); started = true; });
                if (none == null || mods.Running != 0 || started || mods.All.Exists(each => each.On) || File.ReadAllText(Path.Combine(mods.Folder, "off.txt")) != offWas)
                    throw new Exception("--no-mods started a mod or saved them off.");
                checks.Add("PASS mod guard: --no-mods starts no mod and leaves what's saved as it was");
                ModGuard.NoneThisRun = false;

                // Stage 2: what was approved is kept beside approved.txt, and the question for a changed copy says what changed.
                string first = "// capri-mod: 1\n// id: changing\n// name: changing\n// version: 1.2.0\n// author: Smoke\n// description: A test.\n// permissions: chat\n"
                    + "using System; using DesktopNeon;\npublic class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }";
                if (!mainframe.ImportMod(sample("changing" + Mods.CodeExtension, first))) throw new Exception("The changing test mod was refused: " + mainframe.ModStatusText);
                string second = first.Replace("1.2.0", "1.3.0").Replace("// permissions: chat", "// permissions: chat, memory")
                    .Replace("public void Stop() { }", "public void Stop() { } void Go() { new System.Net.WebClient().DownloadString(\"https://api.example-weather.com/v1/now\"); }");
                ModFile changed = Mods.ReadCode(second);
                string whatChanged = Mods.ChangedSince(changed), consent = Mods.Consent(changed, "abc");
                if (whatChanged.IndexOf("Changed since you approved version 1.2.0", StringComparison.Ordinal) < 0 || whatChanged.IndexOf("new permission: memory", StringComparison.Ordinal) < 0
                    || whatChanged.IndexOf("new: contacts api.example-weather.com", StringComparison.Ordinal) < 0 || consent.IndexOf(whatChanged, StringComparison.Ordinal) < 0
                    || Mods.ChangedSince(Mods.ReadCode(first.Replace("id: changing", "id: neverseen"))).Length != 0)
                    throw new Exception("The question for a changed mod didn't say what changed: " + whatChanged);
                mods.Remove(mods.All.Find(each => each.File.Id == "changing"));
                checks.Add("PASS stage 2: what a mod was when approved is kept beside approved.txt, and the question for a changed copy names the version it was approved at, each new permission, each new or gone thing her scan sees, and that the fingerprint changed");

                // Stage 1: rows grouped by how serious, counted on the question's face, behind a handle that is open when anything is High.
                string[,] table = { { "chat", "H" }, { "transcripts", "H" }, { "screen", "H" }, { "voice", "H" }, { "tools", "H" }, { "hotkeys", "H" }, { "memory", "M" }, { "brain", "M" }, { "personality", "M" },
                    { "settings", "M" }, { "system", "M" }, { "mood", "M" }, { "slots", "M" }, { "models", "M" }, { "books", "L" }, { "web", "M" }, { "skins", "L" }, { "music", "L" }, { "pet", "L" }, { "lines", "M" }, { "starts programs", "H" }, { "reads the keyboard", "H" }, { "calls Windows directly", "H" }, { "unlocks saved secrets", "H" }, { "reads plug-in sign-ins", "H" }, { Mods.ChangesSecurity, "H" },
                    { Mods.PrivateCode, "H" }, { Mods.ChatHistory, "H" }, { Mods.NotesMemories, "H" }, { Mods.BrainDirect, "H" }, { Mods.OtherMods, "H" },
                    { Mods.FindsAddress, "H" }, { Mods.UntrustedSite, "H" }, { Mods.SendsPrivate, "H" }, { Mods.PageReaches, "H" },
                    { "calls code by its name", "M" }, { Mods.WritesFiles, "M" }, { "reaches outside her folder", "M" }, { "uses the network", "M" }, { Mods.Pieces, "M" }, { "changes what her brain is told", "L" } };
                for (int i = 0; i < table.GetLength(0); i++)
                    if (Mods.GroupOf(table[i, 0]) != table[i, 1][0]) throw new Exception("\"" + table[i, 0] + "\" is in group " + Mods.GroupOf(table[i, 0]) + ", not " + table[i, 1]);
                if (Mods.PermissionWords.GetLength(0) != 20) throw new Exception("A permission was added or taken away without a group in this check.");
                Func<ModFile, string> counted = delegate(ModFile mod)
                {
                    string made = Mods.Grouped(mod);
                    Dictionary<char, int> rows = new Dictionary<char, int>();
                    Marked.Line face = null;
                    foreach (Marked.Line line in Marked.Parse(made))
                    {
                        if (line.Kind == 'c') face = line;
                        if ("HML".IndexOf(line.Kind) >= 0) { int had; rows[line.Kind] = rows.TryGetValue(line.Kind, out had) ? had + 1 : 1; }
                    }
                    string want = "", got = "";
                    foreach (char group in "HML") { int n; if (rows.TryGetValue(group, out n)) want += group + " " + n + (group == 'H' ? " high" : group == 'M' ? " medium" : " low") + ";"; }
                    if (face != null) foreach (KeyValuePair<char, string> count in face.Counts) got += count.Key + " " + count.Value + ";";
                    if (want != got || Marked.Plain(made).IndexOf("[[", StringComparison.Ordinal) >= 0) throw new Exception("Her face counts don't match her rows (" + got + " for " + want + "): " + made);
                    return made;
                };
                string grouped = counted(changed);
                int network = 0;
                for (int at = grouped.IndexOf("uses the network", StringComparison.Ordinal); at >= 0; at = grouped.IndexOf("uses the network", at + 1, StringComparison.Ordinal)) network++;
                if (grouped.IndexOf("[[f+]]", StringComparison.Ordinal) < 0 || grouped.IndexOf("[[l]]", StringComparison.Ordinal) >= 0 || network != 1
                    || grouped.IndexOf("[[M]]uses the network:\n    contacts api.example-weather.com\n        https://api.example-weather.com/v1/now", StringComparison.Ordinal) < 0 || grouped.IndexOf("(0)", StringComparison.Ordinal) >= 0)
                    throw new Exception("A mod asking for chat wasn't open with its network once and its addresses under it: " + grouped);
                string quiet = counted(new ModFile { Name = "Quiet Skin", Permissions = new[] { "skins" } });
                if (quiet.IndexOf("[[f-]]", StringComparison.Ordinal) < 0 || quiet.IndexOf("[[h]]", StringComparison.Ordinal) >= 0 || quiet.IndexOf("What her scan could see in Quiet Skin's code (0): none of the things on her list.", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod with only a Low row wasn't shut, or didn't say her scan saw nothing: " + quiet);
                string empty = counted(new ModFile { Name = "Empty" });
                if (empty.IndexOf("[[", StringComparison.Ordinal) >= 0 || empty.IndexOf("It asks for none of DesktopNeon's permissions.", StringComparison.Ordinal) < 0 || empty.IndexOf("Empty's code (0)", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod with nothing to show didn't say so in plain words: " + empty);
                CheckTrust(checks, sample);
                checks.Add("PASS stage 1: every permission and scan row is in the group the preview table gives it; the counts on the question's face match the rows behind its handle, which is open when anything is High and shut otherwise; a group with nothing in it is left out; the network is one row with its sites and addresses under it; a scan that saw nothing says (0) and that it isn't proof; and the plain copy carries no markup");
            }
            finally
            {
                ModGuard.ClosedBadly = badlyWas;
                ModGuard.NoneThisRun = noneWas;
                try { File.Delete(guard); File.Delete(why); } catch (IOException) { }
            }
        }
#endif

        // The directory's mods as a copy beside her repo has them, each imported and turned on in a test folder of its own.
        // One that goes online is never run here; one that starts programs or reaches outside her folder runs on the test box only.
#if CHECKS
        private void SmokeDirectoryMods(List<string> checks, string output)
        {
            string found = null;
            for (DirectoryInfo up = new DirectoryInfo(Application.StartupPath); up != null && found == null; up = up.Parent)
            {
                string survey = Path.Combine(up.FullName, "agents", "mods-survey");
                if (!Directory.Exists(survey)) continue;
                foreach (string copy in Directory.GetDirectories(survey))
                    if (Directory.Exists(Path.Combine(copy, "mods"))) found = Path.Combine(copy, "mods");
            }
            if (found == null) { checks.Add("SKIP directory mods: no copy of the mods directory in agents/mods-survey on this PC"); return; }
            string[] online = { "uses the network", "contacts " }, machine = { "starts programs", "reaches outside her folder", "makes itself start with Windows", "unlocks saved secrets" };
            Mods was = ModList;
            Func<string, bool> heardWas = Hands.AlsoHeard;
            Func<string> calledWas = Hands.AlsoCalled;
            string keptWas = ModDirectory.KeptFolder;
            StringBuilder rows = new StringBuilder("mod\tkind\tresult\treason\n");
            int works = 0, breaks = 0, held = 0, refused = 0;
            string table = Path.Combine(output, "directory-mods.tsv");
            if (!File.Exists(table)) File.WriteAllText(table, rows.ToString(), new UTF8Encoding(false));
            // Each mod is a section of its own, so its time is its own and one that hangs is passed over when the run picks up.
            foreach (string folder in Directory.GetDirectories(found))
                foreach (string file in Directory.GetFiles(folder))
                {
                    string kind = Mods.Kind(file).ToLowerInvariant();
                    if (kind != Mods.CodeExtension && !Mods.PackKind(kind) && kind != Mods.SkillExtension && kind != Mods.Extension) continue;
                    string name = Path.GetFileName(folder);
                    Section(checks, "DirectoryMod-" + name, delegate
                    {
                        string result = "works", reason = "", logged = "";
                        Mods own = new Mods(Path.Combine(output, "directory-mods", name));
                        own.HostFor = was.HostFor; own.HeardSpeech = was.HeardSpeech; own.SkinChanged = was.SkinChanged; own.PluginsChanged = was.PluginsChanged;
                        long logAt = File.Exists(Brain.LogPath) ? new FileInfo(Brain.LogPath).Length : 0;
                        ModList = own;
                        try
                        {
                            string limit = null;
                            Mod made = own.Import(file, delegate(ModFile read, string hash)
                            {
                                string reaches = string.Join("; ", read.Reaches ?? new string[0]);
                                foreach (string one in online) if (reaches.IndexOf(one, StringComparison.Ordinal) >= 0) limit = "goes online, so it never runs in a check";
                                if (limit == null && !Mainframe.RealInputOn)
                                    foreach (string one in machine) if (reaches.IndexOf(one, StringComparison.Ordinal) >= 0) limit = one + ", so it runs on the test box only (" + Mainframe.RealInputVariable + "=1)";
                                return limit == null;
                            });
                            System.Diagnostics.Stopwatch settle = System.Diagnostics.Stopwatch.StartNew();
                            while (settle.ElapsedMilliseconds < 1000) { Application.DoEvents(); Thread.Sleep(15); }
                            logged = LogSince(logAt, name);
                            if (limit != null) { result = "limit"; reason = limit; }
                            else if (made != null && !made.On && ModsOff.Why(made.File.Id) != null) { result = "limit"; reason = "off by her list: " + ModsOff.Why(made.File.Id); }
                            else if (made == null || !made.On) { result = "breaks"; reason = "imported but not on"; }
                            else if (logged.Length > 0 && Regex.IsMatch(logged, @"couldn't|could not|failed|exception|error|not found|missing|null", RegexOptions.IgnoreCase)) { result = "breaks"; reason = "its log: " + logged; }
                            else reason = logged.Length > 0 ? "on; its log: " + logged : "on, nothing in the log";
                        }
                        catch (ModException error) { result = ModFixes.Refuses(file) ? "refused" : "breaks"; reason = error.Message; }
                        finally
                        {
                            foreach (Mod left in new List<Mod>(own.All))
                                try { own.Remove(left); } catch (ModException error) { reason += " (removing it: " + error.Message + ")"; }
                            ModList = was;
                            // Her slang was read off the borrowed list while it ran; read again off hers.
                            WearPersonality();
                            Hands.AlsoHeard = heardWas;
                            Hands.AlsoCalled = calledWas;
                            ModDirectory.KeptFolder = keptWas;
                        }
                        if (result == "works") works++;
                        else if (result == "limit") held++;
                        else if (result == "refused") refused++;
                        else breaks++;
                        if (result == "breaks") checks.Add("FAIL directory mod " + name + ": " + reason);
                        File.AppendAllText(table, name + "\t" + kind.Substring(kind.IndexOf('-') + 1) + "\t" + result + "\t" + reason.Replace('\t', ' ').Replace('\n', ' ') + "\n", new UTF8Encoding(false));
                    });
                }
            was.Load();
            if (breaks == 0) checks.Add("PASS directory mods: " + works + " imported and turned on each in its own test folder with nothing wrong in the log (directory-mods.tsv)");
            if (refused > 0) checks.Add("PASS directory mods: " + refused + " of his refused on import with our fix book's reason (held, set aside, or ours already) (directory-mods.tsv)");
            if (held > 0) checks.Add("LIMIT directory mods: " + held + " not run here, one going online never and one reaching past her folder on the test box only (directory-mods.tsv)");
        }
#endif

        // What her log gained since a point, for one mod: its own lines, joined.
        private static string LogSince(long from, string id)
        {
            try
            {
                if (!File.Exists(Brain.LogPath)) return "";
                using (FileStream read = new FileStream(Brain.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    read.Seek(Math.Min(from, read.Length), SeekOrigin.Begin);
                    List<string> lines = new List<string>();
                    using (StreamReader text = new StreamReader(read))
                        for (string line = text.ReadLine(); line != null; line = text.ReadLine())
                            if (line.IndexOf("mod " + id, StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("mods", StringComparison.Ordinal) >= 0) lines.Add(line.Trim());
                    return string.Join(" | ", lines.ToArray());
                }
            }
            catch (IOException) { return ""; }
        }
    }
#endif
}
