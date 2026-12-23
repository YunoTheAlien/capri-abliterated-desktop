#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    // Her load in games: numbers.txt with its defaults and hand edits, a game's kind from its peaks, the ladder by kind,
    // when reads come, a profile saved and read back, and one step taken on her and undone.
    internal sealed partial class Companion
    {
        private void SmokeLoadFit(List<string> checks)
        {
            List<string> wrong = new List<string>();
            string folderWas = LoadFit.Folder, folder = Path.Combine(Path.GetTempPath(), "neon-load-" + Guid.NewGuid().ToString("N"));
            try
            {
                LoadFit.Folder = folder;
                Dictionary<string, double> numbers = LoadFit.Numbers(folder);
                if (!File.Exists(Path.Combine(folder, LoadFit.NumbersFile)) || LoadFit.Number(numbers, "card free least MB") != 1024) wrong.Add("numbers.txt not written with its defaults");
                File.WriteAllText(Path.Combine(folder, LoadFit.NumbersFile), "CPU most: 80\r\ncard free least MB: lots\r\nnot a number: 3\r\n");
                numbers = LoadFit.Numbers(folder);
                if (LoadFit.Number(numbers, "CPU most") != 80 || LoadFit.Number(numbers, "card free least MB") != 1024) wrong.Add("numbers.txt edited by hand not read, or a broken line not at its default");
                numbers = LoadFit.Numbers(null);
                const long mb = 1L << 20;
                LoadRead cardShort = new LoadRead { Cpu = 40, Card = 97, CardFree = 600 * mb, CardTotal = 8192 * mb, RamFree = 8192 * mb, GameCpu = 20, GameCard = 90, GameVram = 6000 * mb, GameRam = 3000 * mb };
                LoadRead cpuShort = new LoadRead { Cpu = 95, Card = 30, CardFree = 4096 * mb, CardTotal = 8192 * mb, RamFree = 8192 * mb, GameCpu = 60, GameCard = 20 };
                LoadRead clear = new LoadRead { Cpu = 20, Card = 20, CardFree = 4096 * mb, CardTotal = 8192 * mb, RamFree = 8192 * mb, GameCpu = 5, GameCard = 5 };
                LoadRead between = new LoadRead { Cpu = 80, Card = 50, CardFree = 1200 * mb, CardTotal = 8192 * mb, RamFree = 8192 * mb };
                LoadProfile profile = new LoadProfile { Game = "TestGame" };
                LoadFit.Took(profile, clear, numbers);
                string light = profile.Kind;
                LoadFit.Took(profile, cardShort, numbers);
                string card = profile.Kind;
                LoadFit.Took(profile, clear, numbers);
                string stays = profile.Kind;
                LoadFit.Took(profile, cpuShort, numbers);
                if (light != LoadFit.Light || card != LoadFit.Card || stays != LoadFit.Card || profile.Kind != LoadFit.Both || profile.PeakCard != 90 || profile.PeakVram != 6000 * mb || profile.Reads != 4)
                    wrong.Add("a game's kind from its peaks: " + light + ", " + card + ", " + stays + ", " + profile.Kind);
                string why;
                string cardFirst = LoadFit.Decide(cardShort, LoadFit.Card, new List<string>(), numbers, out why);
                string cpuFirst = LoadFit.Decide(cpuShort, LoadFit.Processor, new List<string>(), numbers, out why);
                string lightCard = LoadFit.Decide(cardShort, LoadFit.Light, new List<string>(), numbers, out why);
                string nextOne = LoadFit.Decide(cpuShort, LoadFit.Processor, new List<string> { LoadFit.Frames }, numbers, out why);
                string undo = LoadFit.Decide(clear, LoadFit.Processor, new List<string> { LoadFit.Frames, LoadFit.Eyes }, numbers, out why);
                string held = LoadFit.Decide(between, LoadFit.Processor, new List<string> { LoadFit.Frames }, numbers, out why);
                if (cardFirst != "+brain" || cpuFirst != "+frames" || lightCard != "+brain" || nextOne != "+eyes" || undo != "-eyes" || held != null)
                    wrong.Add("the ladder: " + cardFirst + ", " + cpuFirst + ", " + lightCard + ", " + nextOne + ", " + undo + ", " + (held ?? "none"));
                double early = LoadFit.ReadAfter(60, false, false, numbers), passive = LoadFit.ReadAfter(600, false, false, numbers), busy = LoadFit.ReadAfter(600, true, false, numbers), trimming = LoadFit.ReadAfter(600, false, true, numbers);
                if (early != 30 || passive != 600 || busy != 30 || trimming != 30) wrong.Add("when reads come: " + early + ", " + passive + ", " + busy + ", " + trimming);
                // Saved and read back; another game never takes its file.
                LoadFit.Save(profile);
                LoadProfile back = LoadFit.Load("TestGame"), other = LoadFit.Load("OtherGame");
                if (back.Kind != LoadFit.Both || back.PeakVram != profile.PeakVram || back.Reads != 4 || other.Reads != 0 || other.Kind != LoadFit.Light) wrong.Add("a profile saved and read back: " + back.Kind + " " + back.Reads + ", the other " + other.Reads);
                // One step on her: a short read trims her frames to 15 a second with its line on the Resources sheet, a clear one
                // puts them back; the eyes and the pause go in and out too, and the pause stops clips but never her comments.
                double now = clock.Elapsed.TotalSeconds;
                string gameWas = loadGame;
                LoadProfile profileWas = loadProfile;
                double sinceWas = loadSince, dueWas = loadDueAt;
                try
                {
                    loadGame = null;
                    LoadDecide("TestGame", cpuShort, now);
                    bool cut = LoadStepped(LoadFit.Frames) && FitFrames(33) == 61 && LoadTrimmed == LoadFit.Frames && LoadFit.SheetLine(LoadTrimmed, new string[0]) == "Trimmed: frames" && loadDueAt == now + 30;
                    LoadStep(LoadFit.Eyes, true, "check");
                    bool halved = SkillsEyes.Halved;
                    int paceWas = GamePace;
                    LoadStep(LoadFit.Paused, true, "check");
                    bool paused = !clips.Enabled && GamePace == paceWas;
                    LoadStep(LoadFit.Paused, false, "check");
                    LoadStep(LoadFit.Eyes, false, "check");
                    LoadDecide("TestGame", clear, now + 30);
                    bool restored = !LoadStepped(LoadFit.Frames) && FitFrames(33) == 33 && LoadTrimmed.Length == 0 && !SkillsEyes.Halved && LoadFit.SheetLine(LoadTrimmed, new string[0]).Length == 0;
                    if (!cut || !halved || !paused || !restored) wrong.Add("a step on her: frames trimmed " + cut + ", eyes halved " + halved + ", clips paused with her comments kept " + paused + ", all back " + restored);
                }
                finally
                {
                    LoadUndoAll("check");
                    loadGame = gameWas;
                    loadProfile = profileWas;
                    loadSince = sinceWas;
                    loadDueAt = dueWas;
                }
            }
            finally
            {
                LoadFit.Folder = folderWas;
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { }
            }
            if (wrong.Count > 0) throw new Exception("Her load in games: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS her load in games: numbers.txt written with its defaults and read when edited, a game's kind from its peaks and never lowered, the ladder by kind lightest first and undone last first, reads every 30 s early, busy or trimmed and every 10 minutes after, a profile saved and read back, and her frames trimmed to 15 a second with its line on the Resources sheet, then back");
        }
    }
}
#endif
