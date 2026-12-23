using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    // One look at the PC while a game is in front: what is free, how busy it is, and the game's own share. -1 is unknown.
    internal sealed class LoadRead
    {
        internal double Cpu = -1, Card = -1, GameCpu = -1, GameCard = -1;
        internal long RamFree = -1, CardFree = -1, CardTotal = -1, GameVram = -1, GameRam = -1;
    }

    // A game's profile from its peaks over all of its play: what it leans on and the most it took. Quiet reads never lower it.
    [DataContract]
    internal sealed class LoadProfile
    {
        [DataMember] public string Game;
        [DataMember] public string Kind = LoadFit.Light;
        [DataMember] public double PeakCpu, PeakCard;
        [DataMember] public long PeakVram, PeakRam;
        [DataMember] public int Reads;
    }

    // Her load fitted to the PC while a game is in front and Power saver works: steps taken lightest first when the PC
    // runs short, undone last first as it clears. Its numbers are in <data>\load\numbers.txt, a profile per game beside it.
    // No step quiets her.
    internal static class LoadFit
    {
        internal const string Light = "light", Card = "card", Processor = "processor", Both = "both";
        internal const string Frames = "frames", Eyes = "eyes", Watching = "watching", Paused = "paused", BrainStep = "brain";
        // The processor's steps first for a processor-heavy game or one that is short of the processor or RAM; the card's
        // first for a card-heavy game or one short of card memory.
        internal static readonly string[] ProcessorOrder = { Frames, Eyes, Watching, Paused, BrainStep };
        internal static readonly string[] CardOrder = { BrainStep, Watching, Paused, Eyes, Frames };
        internal const string NumbersFile = "numbers.txt";

        internal static string Folder;

        internal static string Said(string step)
        {
            switch (step)
            {
                case Frames: return "her frames to 15 a second";
                case Eyes: return "a skills job's eyes at half rate";
                case Watching: return "game watching at 5 a second";
                case Paused: return "game clips paused";
                case BrainStep: return "her local brain let go once unused";
                default: return step;
            }
        }

        internal static readonly string[,] Defaults =
        {
            { "card free least MB", "1024" },
            { "RAM free least MB", "2048" },
            { "CPU most", "90" },
            { "card free clear MB", "1536" },
            { "RAM free clear MB", "3072" },
            { "CPU clear", "75" },
            { "card busy high", "95" },
            { "CPU high", "90" },
            { "card-heavy game card", "70" },
            { "card-heavy game VRAM share", "60" },
            { "processor-heavy game CPU", "50" },
            { "processor-heavy PC CPU", "85" },
            { "first minutes", "5" },
            { "early read seconds", "30" },
            { "passive read minutes", "10" }
        };

        // The numbers as numbers.txt has them, written with the defaults when missing; a line that can't be read, or a
        // name it doesn't know, leaves that number at its default.
        internal static Dictionary<string, double> Numbers(string folder)
        {
            Dictionary<string, double> numbers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Defaults.GetLength(0); i++) numbers[Defaults[i, 0]] = double.Parse(Defaults[i, 1], CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(folder)) return numbers;
            string file = Path.Combine(folder, NumbersFile);
            try
            {
                if (!File.Exists(file))
                {
                    Directory.CreateDirectory(folder);
                    StringBuilder text = new StringBuilder("# Her load in games: free memory kept, when a read is short or clear, and what makes a game card- or processor-heavy.\r\n");
                    for (int i = 0; i < Defaults.GetLength(0); i++) text.Append(Defaults[i, 0]).Append(": ").Append(Defaults[i, 1]).Append("\r\n");
                    File.WriteAllText(file, text.ToString());
                    return numbers;
                }
                foreach (string line in File.ReadAllLines(file))
                {
                    int colon = line.LastIndexOf(':');
                    if (line.TrimStart().StartsWith("#", StringComparison.Ordinal) || colon <= 0) continue;
                    string name = line.Substring(0, colon).Trim();
                    double value;
                    if (numbers.ContainsKey(name) && double.TryParse(line.Substring(colon + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0) numbers[name] = value;
                }
            }
            catch (IOException error) { Brain.Log("load", -1, "Its numbers weren't read: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("load", -1, "Its numbers weren't read: " + error.Message); }
            return numbers;
        }

        internal static double Number(Dictionary<string, double> numbers, string name)
        {
            double value;
            return numbers.TryGetValue(name, out value) ? value : 0;
        }

        // The Resources sheet's line under her clock: what is trimmed, then what cost her most of late.
        internal static string SheetLine(string trimmed, string[] dearest)
        {
            string costly = dearest == null || dearest.Length == 0 ? "" : string.Join(", ", dearest);
            if (string.IsNullOrEmpty(trimmed)) return costly.Length == 0 ? "" : "Costliest: " + costly;
            return "Trimmed: " + trimmed + (costly.Length == 0 ? "" : " \u00b7 costliest: " + costly);
        }

        private const long Mb = 1L << 20;

        // Why a read is short of room, or null: card memory, RAM or the processor past its mark.
        internal static string Short(LoadRead read, Dictionary<string, double> numbers)
        {
            if (read.CardFree >= 0 && read.CardFree < Number(numbers, "card free least MB") * Mb) return "card memory free " + read.CardFree / Mb + " MB";
            if (read.RamFree >= 0 && read.RamFree < Number(numbers, "RAM free least MB") * Mb) return "RAM free " + read.RamFree / Mb + " MB";
            if (read.Cpu >= Number(numbers, "CPU most")) return "the PC's CPU at " + Math.Round(read.Cpu) + "%";
            return null;
        }

        // Every known number past its clear mark, so a step can be undone without it being needed again at once.
        internal static bool Clear(LoadRead read, Dictionary<string, double> numbers)
        {
            return (read.CardFree < 0 || read.CardFree >= Number(numbers, "card free clear MB") * Mb)
                && (read.RamFree < 0 || read.RamFree >= Number(numbers, "RAM free clear MB") * Mb)
                && read.Cpu < Number(numbers, "CPU clear");
        }

        // A busy read, worth another look soon.
        internal static bool High(LoadRead read, Dictionary<string, double> numbers)
        {
            return read.Card >= Number(numbers, "card busy high") || read.Cpu >= Number(numbers, "CPU high");
        }

        // A read into the game's profile: its peaks, and its kind only ever going up.
        internal static void Took(LoadProfile profile, LoadRead read, Dictionary<string, double> numbers)
        {
            profile.Reads++;
            profile.PeakCpu = Math.Max(profile.PeakCpu, read.GameCpu);
            profile.PeakCard = Math.Max(profile.PeakCard, read.GameCard);
            profile.PeakVram = Math.Max(profile.PeakVram, read.GameVram);
            profile.PeakRam = Math.Max(profile.PeakRam, read.GameRam);
            bool card = read.GameCard >= Number(numbers, "card-heavy game card") || (read.CardTotal > 0 && read.GameVram > 0 && 100.0 * read.GameVram / read.CardTotal >= Number(numbers, "card-heavy game VRAM share"));
            bool processor = read.GameCpu >= Number(numbers, "processor-heavy game CPU") || read.Cpu >= Number(numbers, "processor-heavy PC CPU");
            profile.Kind = Rank(profile.Kind, card, processor);
        }

        internal static string Rank(string kind, bool card, bool processor)
        {
            bool onCard = card || kind == Card || kind == Both, onProcessor = processor || kind == Processor || kind == Both;
            return onCard && onProcessor ? Both : onCard ? Card : onProcessor ? Processor : Light;
        }

        internal static string[] Order(string kind, string why)
        {
            if (kind == Card) return CardOrder;
            if (kind == Processor) return ProcessorOrder;
            return why != null && why.StartsWith("card", StringComparison.Ordinal) ? CardOrder : ProcessorOrder;
        }

        // One read's call: "+step" to take, "-step" to undo the last taken, or null; why says what the read found.
        internal static string Decide(LoadRead read, string kind, IList<string> taken, Dictionary<string, double> numbers, out string why)
        {
            why = Short(read, numbers);
            if (why != null)
            {
                foreach (string step in Order(kind, why)) if (!taken.Contains(step)) return "+" + step;
                return null;
            }
            if (taken.Count > 0 && Clear(read, numbers)) { why = "the PC clear"; return "-" + taken[taken.Count - 1]; }
            return null;
        }

        // Seconds to the next read: soon through a game's first minutes, after a busy read and while anything is trimmed;
        // otherwise a passive read now and then in case a scene gets heavy.
        internal static double ReadAfter(double sinceGame, bool high, bool trimmed, Dictionary<string, double> numbers)
        {
            if (high || trimmed || sinceGame < Number(numbers, "first minutes") * 60) return Number(numbers, "early read seconds");
            return Number(numbers, "passive read minutes") * 60;
        }

        // A read from two samples a second apart: the PC's whole, and the game's own row by its program's name.
        internal static LoadRead From(UseView view, string game, long cardTotal)
        {
            LoadRead read = new LoadRead();
            read.Cpu = view.Cpu;
            read.Card = view.GpuKnown ? view.Gpu : -1;
            if (view.RamTotal > 0) read.RamFree = Math.Max(0, view.RamTotal - view.RamUsed);
            read.CardTotal = view.VramTotal > 0 ? view.VramTotal : cardTotal;
            if (read.CardTotal > 0 && view.VramUsed >= 0) read.CardFree = Math.Max(0, read.CardTotal - view.VramUsed);
            foreach (UseRow row in view.Others)
            {
                if (!string.Equals(row.Name, game, StringComparison.OrdinalIgnoreCase)) continue;
                read.GameCpu = row.Cpu;
                read.GameCard = row.Gpu;
                read.GameVram = row.Vram;
                read.GameRam = row.Ram;
            }
            return read;
        }

        private static string FileOf(string game)
        {
            StringBuilder name = new StringBuilder();
            foreach (char c in game ?? "") name.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_');
            return Path.Combine(Folder ?? "", (name.Length == 0 ? "game" : name.ToString()) + ".json");
        }

        // The game's profile as kept, or a fresh one when there is none or it can't be read.
        internal static LoadProfile Load(string game)
        {
            string file = FileOf(game);
            try
            {
                if (!string.IsNullOrEmpty(Folder) && File.Exists(file))
                    using (FileStream stream = File.OpenRead(file))
                    {
                        LoadProfile kept = new DataContractJsonSerializer(typeof(LoadProfile)).ReadObject(stream) as LoadProfile;
                        if (kept != null && string.Equals(kept.Game, game, StringComparison.OrdinalIgnoreCase)) { kept.Kind = Rank(kept.Kind, false, false); return kept; }
                    }
            }
            catch (IOException error) { Brain.Log("load", -1, "A game's profile wasn't read: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("load", -1, "A game's profile wasn't read: " + error.Message); }
            catch (SerializationException error) { Brain.Log("load", -1, "A game's profile wasn't read: " + error.Message); }
            return new LoadProfile { Game = game };
        }

        internal static void Save(LoadProfile profile)
        {
            if (string.IsNullOrEmpty(Folder) || profile == null) return;
            try
            {
                Directory.CreateDirectory(Folder);
                using (MemoryStream bytes = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(LoadProfile)).WriteObject(bytes, profile);
                    File.WriteAllBytes(FileOf(profile.Game), bytes.ToArray());
                }
            }
            catch (IOException error) { Brain.Log("load", -1, "A game's profile wasn't saved: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("load", -1, "A game's profile wasn't saved: " + error.Message); }
        }
    }

    internal sealed partial class Companion
    {
        private readonly List<string> loadSteps = new List<string>();
        private string loadGame;
        private LoadProfile loadProfile;
        private double loadSince = -1, loadDueAt = -1;
        private long loadReadTicks, loadCardTotal = -1;

        // Game watching's pause between frames: 100 ms, 200 while trimmed.
        internal static volatile int WatchGap = 100;

        internal bool LoadStepped(string step) { lock (loadSteps) return loadSteps.Contains(step); }

        // What is trimmed now, for the Resources sheet; empty when nothing is.
        internal string LoadTrimmed { get { lock (loadSteps) return string.Join(", ", loadSteps.ToArray()); } }

        // Her frames at most 15 a second while trimmed; thrown, she keeps her own pace.
        private int FitFrames(int interval) { return LoadStepped(LoadFit.Frames) && !Flying ? Math.Max(interval, 61) : interval; }

        // A game in front with Power saver working: a read when one is due, two samples a second apart, off her window.
        private void CheckLoadFit(double now)
        {
            IntPtr front = Native.GetForegroundWindow();
            if (!ForGame || front == IntPtr.Zero)
            {
                if (loadGame != null) { loadGame = null; loadProfile = null; LoadUndoAll("no game in front"); }
                return;
            }
            if (now < loadDueAt) return;
            // One reader: the quiet-PC read for mods waits for this one and takes its numbers.
            if (Interlocked.CompareExchange(ref busyReading, 1, 0) != 0) return;
            loadDueAt = now + 30;
            int brainId = BrainServerId;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string game = null;
                LoadRead read = null;
                try
                {
                    int owner;
                    Native.GetWindowThreadProcessId(front, out owner);
                    using (Process current = Process.GetCurrentProcess()) if (owner <= 0 || owner == current.Id) return;
                    using (Process process = Process.GetProcessById(owner)) game = process.ProcessName;
                    if (loadCardTotal < 0) loadCardTotal = Math.Max(0, Machine.Read().Vram);
                    quietUse.Sample(brainId, true);
                    Thread.Sleep(1000);
                    UseView view = quietUse.Sample(brainId, true);
                    FeedBusy(view);
                    Interlocked.Exchange(ref loadReadTicks, DateTime.UtcNow.Ticks);
                    read = LoadFit.From(view, game, loadCardTotal);
                }
                catch (ArgumentException) { read = null; }
                catch (InvalidOperationException) { read = null; }
                catch (System.ComponentModel.Win32Exception) { read = null; }
                catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); read = null; }
                finally { Interlocked.Exchange(ref busyReading, 0); }
                if (read != null) Post(delegate { if (ForGame) LoadDecide(game, read, clock.Elapsed.TotalSeconds); });
            });
        }

        // A read's numbers kept for the quiet-PC read too, so the PC isn't read twice.
        private void FeedBusy(UseView view)
        {
            double cpu = view.OthersTotal.Cpu, gpu = view.GpuKnown ? view.OthersTotal.Gpu : -1;
            if (!ForGame) FrameGrab.SpareCpu(view.Cpu >= 0 && view.Cpu < LoadFit.Number(LoadFit.Numbers(null), "CPU clear"), 25);
            busyBefore = busyNow;
            busyNow = Math.Max(Math.Max(0, cpu), gpu);
        }

        private bool LoadReadLately { get { return DateTime.UtcNow.Ticks - Interlocked.Read(ref loadReadTicks) < TimeSpan.FromSeconds(25).Ticks; } }

        // A read taken in: the game's profile, then a step taken or undone, and when to read next.
        internal void LoadDecide(string game, LoadRead read, double now)
        {
            if (game != loadGame || loadProfile == null)
            {
                if (loadSteps.Count > 0) LoadUndoAll("another game in front");
                loadGame = game;
                loadSince = now;
                loadProfile = LoadFit.Load(game);
            }
            Dictionary<string, double> numbers = LoadFit.Numbers(LoadFit.Folder);
            string was = loadProfile.Kind;
            LoadFit.Took(loadProfile, read, numbers);
            if (loadProfile.Kind != was) Brain.Log("load", -1, game + " reads as " + loadProfile.Kind + " (was " + was + ")");
            LoadProfile keep = loadProfile;
            if (!testing) ThreadPool.QueueUserWorkItem(delegate { LoadFit.Save(keep); });
            string why, call;
            lock (loadSteps) call = LoadFit.Decide(read, loadProfile.Kind, loadSteps.ToArray(), numbers, out why);
            if (call != null) LoadStep(call.Substring(1), call[0] == '+', why);
            loadDueAt = now + LoadFit.ReadAfter(now - loadSince, LoadFit.High(read, numbers), loadSteps.Count > 0, numbers);
            FrameGrab.SpareCpu(read.Cpu >= 0 && LoadFit.Clear(read, numbers) && loadSteps.Count == 0, loadDueAt - now);
        }

        // One step taken or undone, and said in her log with its reason.
        internal void LoadStep(string step, bool take, string why)
        {
            lock (loadSteps)
            {
                if (take == loadSteps.Contains(step)) return;
                if (take) loadSteps.Add(step); else loadSteps.Remove(step);
            }
            if (step == LoadFit.Eyes) SkillsEyes.Halved = take;
            if (step == LoadFit.Watching) WatchGap = take ? 200 : 100;
            if (step == LoadFit.Paused) clips.Enable(!take && !testing && preferences.ClipGames);
            Brain.Log("load", -1, (take ? "Trimmed: " : "Back: ") + LoadFit.Said(step) + " (" + why + ")");
        }

        private void LoadUndoAll(string why)
        {
            string[] taken;
            lock (loadSteps) taken = loadSteps.ToArray();
            for (int i = taken.Length - 1; i >= 0; i--) LoadStep(taken[i], false, why);
        }
    }
}
