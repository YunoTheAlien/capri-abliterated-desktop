using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace DesktopNeon
{
    internal sealed class Pick
    {
        internal readonly string Name;
        internal readonly string Ollama;
        internal readonly string File;
        internal readonly string Url;
        internal readonly string Sha256;
        internal readonly long Size;
        internal string EyesFile;
        internal string EyesUrl;
        internal string EyesSha256;
        internal long EyesSize;

        internal Pick(string name, string ollama, string repository, string revision, string file, string sha256, long size)
        {
            Name = name;
            Ollama = ollama;
            File = file;
            Url = "https://huggingface.co/" + repository + "/resolve/" + revision + "/" + file;
            Sha256 = sha256;
            Size = size;
        }

        internal string Download { get { return Engine.Amount(Size); } }

        internal Pick Eyes(string repository, string revision, string file, string sha256, long size)
        {
            EyesFile = file;
            EyesUrl = "https://huggingface.co/" + repository + "/resolve/" + revision + "/" + file;
            EyesSha256 = sha256;
            EyesSize = size;
            return this;
        }
    }

    internal sealed class Machine
    {
        internal long Ram;
        internal long Vram;
        internal string Gpu;

        [StructLayout(LayoutKind.Sequential)]
        private sealed class MemoryStatus
        {
            internal uint Length = 64;
            internal uint Load;
            internal ulong TotalPhysical;
            internal ulong AvailablePhysical;
            internal ulong TotalPageFile;
            internal ulong AvailablePageFile;
            internal ulong TotalVirtual;
            internal ulong AvailableVirtual;
            internal ulong AvailableExtended;
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

        internal static Machine Read()
        {
            Machine machine = new Machine();
            MemoryStatus status = new MemoryStatus();
            if (GlobalMemoryStatusEx(status)) machine.Ram = (long)status.TotalPhysical;
            try
            {
                using (RegistryKey adapters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    if (adapters != null)
                        foreach (string name in adapters.GetSubKeyNames())
                        {
                            if (name.Length != 4) continue;
                            try
                            {
                                using (RegistryKey adapter = adapters.OpenSubKey(name))
                                {
                                    if (adapter == null) continue;
                                    long memory = Bytes(adapter.GetValue("HardwareInformation.qwMemorySize"));
                                    if (memory <= 0) memory = Bytes(adapter.GetValue("HardwareInformation.MemorySize"));
                                    if (memory > machine.Vram) { machine.Vram = memory; machine.Gpu = adapter.GetValue("DriverDesc") as string; }
                                }
                            }
                            catch (System.Security.SecurityException) { }
                            catch (UnauthorizedAccessException) { }
                            // A display driver can remove its registry key while her startup worker reads it.
                            catch (IOException error) { Brain.Log("machine", -1, error.Message); }
                        }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException error) { Brain.Log("machine", -1, error.Message); }
            return machine;
        }

        private static long Bytes(object value)
        {
            if (value is long) return (long)value;
            if (value is int) return (uint)(int)value;
            byte[] raw = value as byte[];
            if (raw != null && raw.Length >= 8) return BitConverter.ToInt64(raw, 0);
            if (raw != null && raw.Length >= 4) return BitConverter.ToUInt32(raw, 0);
            return 0;
        }

        internal string Describe()
        {
            string ram = Math.Round(Ram / (double)(1L << 30)) + " GB RAM";
            if (string.IsNullOrEmpty(Gpu) || Vram < (1L << 30)) return ram;
            return ram + " · " + Gpu.Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ") + " (" + Math.Round(Vram / (double)(1L << 30)) + " GB)";
        }
    }

    internal sealed class Engine
    {
        internal const string Build = "b11669";
        private const string ZipUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b11669/llama-b11669-bin-win-vulkan-x64.zip";
        private const string ZipSha = "2c07574e7bde71321cb785282b20cc821e951132149eeceeea32ddebdbf0598e";
        private const long ZipSize = 32182350;
        // Her own brains by name, so a new one in the list never moves which one Fit or a check means.
        internal static readonly Pick E4B = new Pick("Gemma 4 E4B", "gemma4:e4b-it-qat", "ggml-org/gemma-4-E4B-it-GGUF", "a69f018d7678a2b9f5e705f8903d6fb29b9b25dc", "gemma-4-E4B-it-Q4_0.gguf", "a555b900214b477d8880e7832e0b8925e139b0159640036b09fe472b6f2097f2", 4590807392).Eyes("ggml-org/gemma-4-E4B-it-GGUF", "a69f018d7678a2b9f5e705f8903d6fb29b9b25dc", "mmproj-gemma-4-E4B-it-Q8_0.gguf", "197f49a93027f9843772bd24a6a9e0be2a32a788de5a3def330e9c585d86edd1", 559874816);
        internal static readonly Pick E2B = new Pick("Gemma 4 E2B", "gemma4:e2b-it-qat", "unsloth/gemma-4-E2B-it-GGUF", "0314792d7f1f7e229411f620751375812bb9faf2", "gemma-4-E2B-it-Q4_K_M.gguf", "740185b21d22ceb83a11c3aa62ad5842ef32c70f6096d756bbee85a1e4ec34b8", 3106738272).Eyes("ggml-org/gemma-4-E2B-it-GGUF", "6938c58e698502037401a5f19f6905f2fb2f7dee", "mmproj-gemma-4-E2B-it-Q8_0.gguf", "9406f99c16d68cda4f1f0552192dcc99021ea1fc6d2fd50b1dc3ccf30d04b292", 557368064);
        internal static readonly Pick Qwen4B = new Pick("Qwen3 4B", "qwen3:4b-instruct-2507-q4_K_M", "unsloth/Qwen3-4B-Instruct-2507-GGUF", "a06e946bb6b655725eafa393f4a9745d460374c9", "Qwen3-4B-Instruct-2507-Q4_K_M.gguf", "3605803b982cb64aead44f6c1b2ae36e3acdb41d8e46c8a94c6533bc4c67e597", 2497281120);
        internal static readonly Pick[] Picks = { E4B, E2B, Qwen4B };
        // The conversation brain, never her own brain: pinned like hers, its size and hash checked before use.
        internal static readonly Pick Gemma3 = new Pick("Gemma 3 1B", "gemma3:1b", "ggml-org/gemma-3-1b-it-GGUF", "f9c28bcd85737ffc5aef028638d3341d49869c27", "gemma-3-1b-it-Q4_K_M.gguf", "8ccc5cd1f1b3602548715ae25a66ed73fd5dc68a210412eea643eb20eb75a135", 806058240);

        // How hard a brain is held off repeats, by its row in her brain list: LIQ (1B or fewer), MIQ (to about 4B), HIQ (E4B
        // and up) gently over a longer window. A model it doesn't know keeps its server's own.
        internal sealed class Sampling
        {
            internal string Tier;
            internal double RepeatPenalty, FrequencyPenalty, PresencePenalty;
            internal int RepeatWindow;
        }

        internal static readonly Sampling Liq = new Sampling { Tier = "LIQ", RepeatPenalty = 1.3, RepeatWindow = 256, FrequencyPenalty = 0.5, PresencePenalty = 0.4 };
        internal static readonly Sampling Miq = new Sampling { Tier = "MIQ", RepeatPenalty = 1.15, RepeatWindow = 256, FrequencyPenalty = 0.3, PresencePenalty = 0.2 };
        internal static readonly Sampling Hiq = new Sampling { Tier = "HIQ", RepeatPenalty = 1.05, RepeatWindow = 256, FrequencyPenalty = 0.1, PresencePenalty = 0.1 };

        internal static Sampling SamplingFor(string model)
        {
            string named = (model ?? "").ToLowerInvariant();
            if (Regex.IsMatch(named, @"smollm|tinyllama|granite4|\b(?:270|350|360|500)m\b|[:\-_](?:0\.[56]|1)b\b")) return Liq;
            if (Regex.IsMatch(named, @"[:\-_](?:1\.5|1\.7|2|3|4)b\b|\be2b\b")) return Miq;
            if (Regex.IsMatch(named, @"\be4b\b|[:\-_](?:7|8|9|12|14|27)b\b")) return Hiq;
            return null;
        }
        private readonly string root;
        private readonly object gate = new object();
        private Process server;
        private static IntPtr job;
        private static readonly object jobs = new object();
        private int port;
        private bool serverEyes;
        private bool serverCpu;
        private int serverWindow;
        private int serverLimit;
        internal volatile bool Cancel;
        internal volatile bool CpuOnly;
        // The window an ask is growing her to past 16K, or 0. A load of that size that stops on the graphics card throws without
        // marking her for the CPU, so Brain can put back the size that worked.
        internal volatile int Careful;
        private int loading;
        // Asks in flight, and how long since the last one finished, for her idle stop.
        private int busy;
        private readonly Stopwatch quiet = Stopwatch.StartNew();
        private bool retryGpu;

        internal bool Loading { get { return Interlocked.CompareExchange(ref loading, 0, 0) > 0; } }

        internal Engine(string data)
        {
            root = Path.Combine(data, "brain");
            if (!File.Exists(CpuMark)) return;
            // A marker this version wrote, with its reason, keeps her brain on the CPU. An older or reasonless one gets
            // one more try on the graphics card (Mirit0); an unreadable one keeps the CPU.
            CpuOnly = true;
            try
            {
                string[] lines = File.ReadAllLines(CpuMark);
                bool reasoned = Array.Exists(lines, line => line.StartsWith("Reason:", StringComparison.Ordinal) && line.Substring(7).Trim().Length > 0);
                retryGpu = !reasoned || !Array.Exists(lines, line => line == "Version: " + News.Version);
                CpuOnly = !retryGpu;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string CpuMark { get { return Path.Combine(Folder, "cpu-only.txt"); } }

        internal void KeepCpu(string reason)
        {
            try { if (Directory.Exists(Folder)) File.WriteAllText(CpuMark, "Her brain runs on the CPU because the graphics card failed. After an update she tries the graphics card once more. Delete this file to try it now.\nReason: " + reason + "\nVersion: " + News.Version + "\n"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static Pick Fit(Machine machine)
        {
            const long Gb = 1L << 30;
            if (machine.Vram >= 7 * Gb && machine.Ram >= 12 * Gb) return E4B;
            if (machine.Ram >= 7 * Gb || machine.Vram >= 4 * Gb) return E2B;
            return Qwen4B;
        }

        // Whether this PC carries a local model of this size: its weights on the graphics card with 1 GB to spare, or in
        // half its memory on the CPU. A fallback never loads one that doesn't fit.
        internal static bool Carries(Machine machine, long size)
        {
            const long Gb = 1L << 30;
            return machine != null && size > 0 && (size + Gb <= machine.Vram || size * 2 <= machine.Ram);
        }

        internal static string Amount(long size) { return size < 1e9 ? Math.Round(size / 1e6) + " MB" : (size / 1e9).ToString("0.#") + " GB"; }

        private string Folder { get { return Path.Combine(root, "engine-" + Build); } }
        private string Server { get { return Path.Combine(Folder, "llama-server.exe"); } }
        internal string ModelPath(Pick pick) { return Path.Combine(Path.Combine(root, "models"), pick.File); }

        internal bool Has(Pick pick) { return File.Exists(Server) && File.Exists(ModelPath(pick)); }
        private string EyesPath(Pick pick) { return pick.EyesFile == null ? null : Path.Combine(Path.Combine(root, "models"), pick.EyesFile); }

        internal bool HasEyes(Pick pick) { string path = EyesPath(pick); return path != null && File.Exists(path); }

        internal void InstallEyes(Pick pick, Action<string, long, long> progress)
        {
            if (pick.EyesFile == null || HasEyes(pick)) return;
            Cancel = false;
            string drive = Path.GetPathRoot(root);
            if (new DriveInfo(drive).AvailableFreeSpace < pick.EyesSize + (64L << 20)) throw new IOException("Storage too full: her eyes need " + Amount(pick.EyesSize) + " free on " + drive.TrimEnd('\\') + ".");
            Fetch(pick.EyesUrl, EyesPath(pick), pick.EyesSize, pick.EyesSha256, "her eyes", progress, delegate { return Cancel; });
        }

        internal Pick Installed()
        {
            if (!File.Exists(Server)) return null;
            foreach (Pick pick in Picks) if (File.Exists(ModelPath(pick))) return pick;
            return null;
        }

        internal string Address { get { lock (gate) return "http://127.0.0.1:" + port; } }

        internal bool Crashed { get { lock (gate) return server != null && server.HasExited; } }

        // Details moved to external AV file.
        internal const string ServerGone = "Your antivirus likely took llama-server.exe. Allow it, then try again.";

        // Smart App Control or S mode refusing her engine, said plainly with the free key that needs no engine (Lachu).
        internal static string Refused { get { return "Windows won't let my brain's engine, llama-server.exe, run on this PC. To talk to me, " + Brain.FreeKeyHow + "."; } }

        // Windows' codes for a program its app control or code integrity turned away, at its start or as it loads.
        internal static bool Barred(int code)
        {
            uint status = (uint)code;
            return code == 577 || code == 1260 || code >= 4550 && code < 4600 || status == 0xC0000428 || status >= 0xC0000361 && status <= 0xC0000364 || status == 0xC0000372;
        }

        // What on this PC can turn a program away, for her log: Smart App Control's state, S mode, and a packaged install.
        internal static Func<string> Guards = ReadGuards;

        private static string ReadGuards()
        {
            System.Collections.Generic.List<string> found = new System.Collections.Generic.List<string>();
            if (Packaged.Is) found.Add("packaged");
            try
            {
                using (RegistryKey policy = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy"))
                {
                    object state = policy == null ? null : policy.GetValue("VerifiedAndReputablePolicyState");
                    if (state is int) found.Add("Smart App Control " + ((int)state == 1 ? "on" : (int)state == 2 ? "evaluating" : "off"));
                }
            }
            catch (Exception) { }
            try
            {
                int mode;
                if (WldpQueryWindowsLockdownMode(out mode) == 0 && mode == 2) found.Add("S mode");
            }
            catch (Exception) { }
            return found.Count == 0 ? "" : " (" + string.Join(", ", found.ToArray()) + ")";
        }

        [DllImport("wldp.dll")] private static extern int WldpQueryWindowsLockdownMode(out int mode);

        internal void Install(Pick pick, Action<string, long, long> progress)
        {
            Directory.CreateDirectory(root);
            long needed = (File.Exists(Server) ? 0 : ZipSize * 4) + (File.Exists(ModelPath(pick)) ? 0 : pick.Size) + (256L << 20);
            string drive = Path.GetPathRoot(root);
            if (new DriveInfo(drive).AvailableFreeSpace < needed) throw new IOException("Storage too full: her brain needs " + Amount(needed) + " free on " + drive.TrimEnd('\\') + ".");
            if (!File.Exists(Server))
            {
                string zip = Path.Combine(root, "engine-" + Build + ".zip");
                Fetch(ZipUrl, zip, ZipSize, ZipSha, "the engine", progress, delegate { return Cancel; });
                string staging = Folder + ".new";
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                ZipFile.ExtractToDirectory(zip, staging);
                if (!File.Exists(Path.Combine(staging, "llama-server.exe"))) throw new IOException(ServerGone);
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
                Directory.Move(staging, Folder);
                File.Delete(zip);
            }
            if (!File.Exists(ModelPath(pick)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ModelPath(pick)));
                Fetch(pick.Url, ModelPath(pick), pick.Size, pick.Sha256, pick.Name, progress, delegate { return Cancel; });
            }
        }

        // A download's three ways to fail, in one place, so the lines that shorten them can tell which it was.
        internal static string Stalled(string label) { return "The download of " + label + " keeps stopping. Check your connection and try again."; }
        internal static string WrongSize(string label) { return "The download of " + label + " came out the wrong size. Try again."; }
        internal static string Unmatched(string label) { return "The download of " + label + " didn't match its checksum. Try again."; }

        internal static void Fetch(string url, string target, long size, string sha256, string label, Action<string, long, long> progress, Func<bool> stopped)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            string part = target + ".part";
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have > size) { File.Delete(part); have = 0; }
            bool resumed = have > 0;
            int stalls = 0, logged = 0;
            while (have < size)
            {
                long before = have;
                try
                {
                    HttpWebRequest request = NetPolicy.Open(NetPolicy.Models, url);
                    request.UserAgent = DesktopNeon.Anon.Agent;
                    request.Timeout = 30000;
                    request.ReadWriteTimeout = 60000;
                    if (have > 0) request.AddRange(have);
                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    {
                        if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent) have = 0;
                        using (Stream body = response.GetResponseStream())
                        using (FileStream file = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
                        {
                            byte[] buffer = new byte[1 << 16];
                            long shown = 0;
                            int read;
                            while ((read = body.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (stopped()) throw new OperationCanceledException();
                                file.Write(buffer, 0, read);
                                have += read;
                                if (have - shown >= (4L << 20)) { shown = have; progress("Downloading " + label, have, size); }
                            }
                        }
                    }
                }
                catch (WebException error)
                {
                    using (HttpWebResponse response = error.Response as HttpWebResponse)
                    {
                        if (stopped()) throw new OperationCanceledException();
                        if (have <= before && logged < 8)
                        {
                            Brain.Log(url, -1, "Downloading " + label + ": " + error.Status + (response == null ? "" : " (HTTP " + (int)response.StatusCode + ")"));
                            logged++;
                        }
                    }
                }
                catch (IOException error)
                {
                    if (stopped()) throw new OperationCanceledException();
                    if (have <= before && logged < 8)
                    {
                        Brain.Log(url, -1, "Downloading " + label + ": " + error.GetType().Name + " (0x" + error.HResult.ToString("X8") + ")");
                        logged++;
                    }
                }
                if (have < size)
                {
                    stalls = have > before ? 0 : stalls + 1;
                    if (stalls >= 4) throw new IOException(Stalled(label));
                    Thread.Sleep(1500 * stalls);
                }
            }
            if (have != size) { File.Delete(part); throw new IOException(WrongSize(label)); }
            progress("Checking " + label, size, size);
            if (!string.Equals(Hash(part), sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(part);
                // The part it carried on from may have come from a different file, so it starts clean, once.
                if (resumed) { Fetch(url, target, size, sha256, label, progress, stopped); return; }
                throw new IOException(Unmatched(label));
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(part, target);
        }

        internal static string Hash(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                StringBuilder text = new StringBuilder();
                foreach (byte value in sha.ComputeHash(file)) text.Append(value.ToString("x2"));
                return text.ToString();
            }
        }

        internal static int Threads(int processors) { return Math.Max(1, Math.Min(4, processors / 2)); }

        // Graphics memory she leaves for everything else, in MiB: a fifth of the card, 1 to 4 GiB, so a game beside her
        // keeps room; her eyes are added on top. Zero when the card isn't known.
        internal static int FreeOnCard(long vram, long eyes)
        {
            if (vram <= 0) return 0;
            const long Mib = 1L << 20;
            long free = Math.Max(1024 * Mib, Math.Min(4096 * Mib, vram / 5)) + Math.Max(0, eyes);
            return (int)((free / Mib + 255) / 256 * 256);
        }

        // Keep the server's automatic choice for an incomplete list, a single card or a model needing partial offload.
        internal sealed class Adapter
        {
            internal string Id;
            internal long Bytes, Spare;
            internal bool Integrated;
        }

        private static int Reserve(long bytes, long eyes, int limit)
        {
            if (limit > 0 && bytes >= (1L << 30))
            {
                long capped = (bytes >> 20) - ((long)limit << 10) + (eyes >> 20);
                if (capped > 1024) return (int)Math.Min(int.MaxValue, capped);
            }
            return FreeOnCard(bytes, eyes);
        }

        internal static Adapter ChooseAdapter(string text, long model, long eyes, int limit)
        {
            if (string.IsNullOrEmpty(text) || model <= 0 || limit < 0) return null;
            Adapter best = null;
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (string row in text.Split('\n'))
            {
                Match m = Regex.Match(row.Trim(), @"^((?:Vulkan|CUDA|ROCm)[0-9]{1,3}):\s+(.+?)\s+\(([0-9]{1,7}) MiB,\s*([0-9]{1,7}) MiB free\)$");
                if (!m.Success) continue;
                string id = m.Groups[1].Value;
                long total = long.Parse(m.Groups[3].Value) << 20, free = long.Parse(m.Groups[4].Value) << 20;
                if (total == 0 || free > total) continue;
                if (!ids.Add(id)) return null;
                long spare = free - ((long)Reserve(total, eyes, limit) << 20) - model;
                if (spare < 0) continue;
                bool integrated = Regex.IsMatch(m.Groups[2].Value, @"\b(UHD|Iris|integrated|HD Graphics|Radeon\(TM\) Graphics)\b", RegexOptions.IgnoreCase);
                if (best == null || (best.Integrated != integrated ? best.Integrated : spare > best.Spare))
                    best = new Adapter { Id = id, Bytes = total, Spare = spare, Integrated = integrated };
            }
            return ids.Count > 1 ? best : null;
        }

        // Run on the loader, outside the server lock. Only the bundled executable and a fixed query are used.
        private Adapter ProbeAdapter(Pick pick)
        {
            int limit = Brain.GpuLimit;
            if (CpuOnly || limit < 0 || Running || !Has(pick) || Spawn != Process.Start) return null;
            try
            {
                long model = new FileInfo(ModelPath(pick)).Length;
                long eyes = HasEyes(pick) ? new FileInfo(EyesPath(pick)).Length : 0;
                ProcessStartInfo info = new ProcessStartInfo(Server, "--list-devices") {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Folder,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (Process probe = Process.Start(info))
                {
                    int closed = 0;
                    StringBuilder lines = new StringBuilder();
                    DataReceivedEventHandler read = delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null) Interlocked.Increment(ref closed);
                        else lock (lines) if (lines.Length + e.Data.Length < 32768) lines.AppendLine(e.Data);
                    };
                    probe.OutputDataReceived += read;
                    probe.ErrorDataReceived += read;
                    try
                    {
                        probe.BeginOutputReadLine();
                        probe.BeginErrorReadLine();
                        if (!probe.WaitForExit(2000) || probe.ExitCode != 0) return null;
                        if (!SpinWait.SpinUntil(delegate { return Volatile.Read(ref closed) == 2; }, 250)) return null;
                        lock (lines) return ChooseAdapter(lines.ToString(), model, eyes, limit);
                    }
                    finally { if (!probe.HasExited) probe.Kill(); }
                }
            }
            catch (Exception error) { Brain.Caught(error); return null; }
        }

        private static Machine card;

        // limit: Brain VRAM from her Resources panel, in GB. Auto (0) leaves the margin scaled to the card; a cap
        // leaves everything above it free instead, with her eyes on top as before.
        private string Margin(Pick pick, bool eyes, int limit, Adapter adapter)
        {
            try
            {
                if (adapter == null && card == null) card = Machine.Read();
                long eyesSize = 0;
                if (eyes) { FileInfo file = new FileInfo(EyesPath(pick)); if (file.Exists) eyesSize = file.Length; }
                int free = Reserve(adapter == null ? card.Vram : adapter.Bytes, eyesSize, limit);
                return free <= 0 ? "" : " -fitt " + free.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); return ""; }
        }

        internal ProcessStartInfo StartInfo(Pick pick, bool eyes, bool cpu, int number, int window = 4096, int limit = 0)
        {
            return StartInfo(pick, eyes, cpu, number, window, limit, null);
        }

        private ProcessStartInfo StartInfo(Pick pick, bool eyes, bool cpu, int number, int window, int limit, Adapter adapter)
        {
            int threads = Threads(Environment.ProcessorCount);
            ProcessStartInfo info = new ProcessStartInfo(Server, "-m \"" + ModelPath(pick) + "\"" + (eyes ? " --mmproj \"" + EyesPath(pick) + "\"" : "") + " --host 127.0.0.1 --port " + number + " -c " + window + " -np 1 -a capri --jinja --reasoning off --no-webui --sleep-idle-seconds 900 --log-disable -t " + threads + " -tb " + threads + " -b 256 -ub 128 --poll 0 --poll-batch 0" + (cpu ? " --device none -ngl 0 --no-mmproj-offload" : (adapter == null ? "" : " --device " + adapter.Id) + Margin(pick, eyes, limit, adapter)));
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Folder;
            return info;
        }

#if CHECKS
        internal static void CheckAdapter(string output, Adapter selected)
        {
            Engine engine = new Engine(Path.Combine(output, "gpu-list"));
            string gpu = engine.StartInfo(Qwen4B, false, false, 12000, 4096, 0, selected).Arguments;
            string cpu = engine.StartInfo(Qwen4B, false, true, 12000, 4096, -1, selected).Arguments;
            if (!gpu.Contains(" --device Vulkan1 ") || !gpu.EndsWith(" -fitt 2560", StringComparison.Ordinal)
                || !cpu.Contains(" --device none -ngl 0 --no-mmproj-offload") || cpu.Contains("Vulkan") || cpu.Contains("-fitt"))
                throw new Exception("The chosen card's margin or forced CPU launch changed.");
        }
#endif

        internal static Func<ProcessStartInfo, Process> Spawn = Process.Start;

        internal static int ExitCode(Process process)
        {
            try { return process.ExitCode; }
            catch (InvalidOperationException) { return -1; }
        }

        internal static void Lower(Process child)
        {
            try { child.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        internal void Ensure(Pick pick)
        {
            Interlocked.Increment(ref loading);
            try { Load(pick); }
            finally { lock (gate) quiet.Restart(); Interlocked.Decrement(ref loading); }
        }

        internal void Begin() { Interlocked.Increment(ref busy); }

        internal void End()
        {
            lock (gate) quiet.Restart();
            Interlocked.Decrement(ref busy);
        }

        internal bool Running { get { lock (gate) return server != null && !server.HasExited; } }

        // The server's process, for her Resources panel to tell her own use apart from everything else's.
        internal int ServerId
        {
            get
            {
                lock (gate)
                {
                    try { return server != null && !server.HasExited ? server.Id : 0; }
                    catch (InvalidOperationException) { return 0; }
                }
            }
        }

        internal double Unused { get { lock (gate) return quiet.Elapsed.TotalSeconds; } }

        // Stops the server when nothing has asked it anything for that many seconds, it is not loading, and no ask
        // is in flight. True when it stopped. The next ask starts it again.
        internal bool Rest(double seconds)
        {
            lock (gate)
            {
                if (server == null || Loading || Interlocked.CompareExchange(ref busy, 0, 0) > 0 || quiet.Elapsed.TotalSeconds < seconds) return false;
                Stop();
                return true;
            }
        }

        private void Load(Pick pick, bool choose = true)
        {
            Adapter adapter = choose ? ProbeAdapter(pick) : null;
            int window;
            bool careful;
            lock (gate)
            {
                bool eyes = HasEyes(pick);
                window = Brain.Window;
                careful = window == Careful;
                // RAM only in Brain VRAM is the processor too, and a changed cap reloads her under the new one.
                int limit = Brain.GpuLimit;
                bool cpu = CpuOnly || limit < 0;
                if (server != null && !server.HasExited && serverEyes == eyes && serverCpu == cpu && serverWindow == window && serverLimit == limit) return;
                if (server != null) Stop();
                if (!File.Exists(Server) || !File.Exists(ModelPath(pick))) throw new BrainException("Brain not downloaded. Press Set up her brain.");
                port = FreePort();
                serverEyes = eyes;
                serverCpu = cpu;
                serverWindow = window;
                serverLimit = limit;
                // The try is marked before it starts, so a load that takes DesktopNeon or the PC down with it leaves her on the CPU for
                // this version.
                if (retryGpu && !serverCpu) KeepCpu("trying the graphics card again");
                if (cpu) adapter = null;
                try { server = Spawn(StartInfo(pick, eyes, serverCpu, port, window, limit, adapter)); }
                catch (System.ComponentModel.Win32Exception error)
                {
                    Brain.Log("brain", -1, "llama-server couldn't start: Windows error " + error.NativeErrorCode + Guards());
                    if (Barred(error.NativeErrorCode)) throw new BrainException(Refused, true);
                    throw;
                }
                Lower(server);
                Bind(server);
            }
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed.TotalSeconds < 180)
            {
                Process running;
                bool onGpu;
                lock (gate)
                {
                    running = server; onGpu = !serverCpu;
                    if (window != serverWindow) { window = serverWindow; careful = window == Careful; }
                    else careful = careful || window == Careful;
                }
                if (running == null || running.HasExited)
                {
                    // Its own log is off, so the exit code is the only clue Save log can carry. A graphics driver that crashes it while loading gets one try on the CPU, as a crash mid-chat does.
                    bool retry = running != null && onGpu;
                    int code = running == null ? 0 : ExitCode(running);
                    bool barred = running != null && Barred(code);
                    // A backend rejecting an explicit device gets one normal launch. Driver crashes keep the CPU safety path.
                    if (adapter != null && retry && !barred && code == 1)
                    {
                        Brain.Log("brain", -1, "Retrying the server's automatic graphics choice.");
                        Load(pick, false);
                        return;
                    }
                    string reason = "llama-server stopped while loading " + pick.Name + (onGpu ? "" : " on the CPU") + (running == null ? "" : " with exit code 0x" + ((uint)code).ToString("X8")) + (barred ? Guards() : "") + (retry ? careful ? ", keeping its previous memory size" : ", restarting it on the CPU" : "");
                    Brain.Log("brain", -1, reason);
                    if (barred) throw new BrainException(Refused, true);
                    if (!retry || careful) throw new BrainException("Brain crashed loading. Close games, press Refresh.") { Careful = careful };
                    lock (gate) { KeepCpu(reason); retryGpu = false; CpuOnly = true; }
                    Ensure(pick);
                    return;
                }
                if (Healthy()) { Proven(); return; }
                Thread.Sleep(400);
            }
            throw new BrainException("Brain loaded too slowly. Close games, press Refresh.");
        }

        private bool Healthy()
        {
            try
            {
                HttpWebRequest request = NetPolicy.Open(NetPolicy.Models, Address + "/health");
                request.Proxy = null;
                request.Timeout = 2000;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse()) return response.StatusCode == HttpStatusCode.OK;
            }
            catch (WebException) { return false; }
        }

        // The graphics card loaded her brain or answered on the marked try, so the marker goes and later starts use the card.
        // A load slower than Load's wait still gets here, from Settle or her first reply.
        internal void Proven()
        {
            lock (gate)
            {
                if (!retryGpu || server == null || serverCpu || server.HasExited) return;
                retryGpu = false;
                try { File.Delete(CpuMark); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // An ask that reaches her brain while it's still loading gets llama-server's 503 "Loading model": Ensure lets a second ask
        // through once the server is started, like one sent while another ask restarts it with more memory. It waits for the load.
        internal bool Settle()
        {
            Interlocked.Increment(ref loading);
            try { return Wait(); }
            finally { Interlocked.Decrement(ref loading); }
        }

        private bool Wait()
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed.TotalSeconds < 180)
            {
                Process running;
                lock (gate) running = server;
                if (running == null || running.HasExited) return false;
                if (Healthy()) { Proven(); return true; }
                Thread.Sleep(400);
            }
            return false;
        }

        internal static bool Lost(string problem) { return Regex.IsMatch(problem ?? "", @"ErrorDeviceLost|DEVICE_LOST|device lost|vk::", RegexOptions.IgnoreCase); }

        internal void Stop()
        {
            lock (gate)
            {
                if (server == null) return;
                try { if (!server.HasExited) { server.Kill(); server.WaitForExit(3000); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                server.Dispose();
                server = null;
            }
        }

        internal static int FreePort()
        {
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int value = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            internal long ProcessTime;
            internal long JobTime;
            internal uint Flags;
            internal UIntPtr MinimumWorkingSet;
            internal UIntPtr MaximumWorkingSet;
            internal uint ActiveProcesses;
            internal UIntPtr Affinity;
            internal uint Priority;
            internal uint Scheduling;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            internal BasicLimits Basic;
            internal ulong ReadOperations;
            internal ulong WriteOperations;
            internal ulong OtherOperations;
            internal ulong ReadBytes;
            internal ulong WriteBytes;
            internal ulong OtherBytes;
            internal UIntPtr ProcessMemory;
            internal UIntPtr JobMemory;
            internal UIntPtr PeakProcessMemory;
            internal UIntPtr PeakJobMemory;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits limits, int size);
        [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        internal static void Bind(Process child)
        {
            try
            {
                lock (jobs)
                {
                    if (job == IntPtr.Zero)
                    {
                        IntPtr created = CreateJobObject(IntPtr.Zero, null);
                        ExtendedLimits limits = new ExtendedLimits();
                        limits.Basic.Flags = 0x2000;
                        if (created != IntPtr.Zero && SetInformationJobObject(created, 9, ref limits, Marshal.SizeOf(typeof(ExtendedLimits)))) job = created;
                    }
                    if (job != IntPtr.Zero) AssignProcessToJobObject(job, child.Handle);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
