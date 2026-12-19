#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mods
    {
        // For the checks: the signed list of our mods read again on its next use.
        internal static void ForgetTrusted() { lock (trustedGate) trustedRead = null; }
    }

    internal sealed partial class Mainframe
    {
        // For the checks: one of a mod's TOOLS tiles, by its name, opened as a click would.
        internal bool OpenModTile(string mod, string name)
        {
            List<Tool> tiles;
            if (!modTiles.TryGetValue(mod, out tiles)) return false;
            Tool tile = tiles.Find(one => one.Short == name);
            if (tile == null) return false;
            tile.Open();
            return true;
        }
    }

    internal sealed partial class Companion
    {
        // Neoni, Neoni Town and BlockPlacer each opened from their own tile in TOOLS, as a click would. BlockPlacer comes from
        // the store's pair laid beside the run (block-placer-package.zip); its game is closed by the id it started with.
        private void SmokeGameTiles(List<string> checks, string output)
        {
            string fresh = Path.Combine(output, "laid-game-tiles");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try { Mods.Stock(fresh); }
            finally { Mods.LayAsShipped = false; }
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            string keyWas = Mods.TrustedKey, keptWas = ModDirectory.KeptFolder;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                mods.Clear();
                if (!File.Exists(town)) checks.Add("LIMIT game tiles: this build doesn't carry Neoni");
                else
                {
                    if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                    for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    if (!mainframe.OpenModTile("neoni", "Neoni")) throw new Exception("Neoni has no Neoni tile in TOOLS");
                    Form house = null;
                    for (int i = 0; i < 200 && house == null; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); house = mainframe.ModPageShown; }
                    if (house == null) throw new Exception("Neoni's tile opened no window");
                    house.Close();
                    if (!mainframe.OpenModTile("neoni", "Neoni Dive")) throw new Exception("Neoni has no Neoni Dive tile in TOOLS");
                    DiveWindow dive = null;
                    for (int i = 0; i < 400 && dive == null; i++)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(25);
                        foreach (Form open in Application.OpenForms) if (open is DiveWindow && open.Visible) dive = (DiveWindow)open;
                    }
                    if (dive == null) throw new Exception("The Neoni Dive tile opened no town window");
                    dive.Close();
                    checks.Add("PASS Neoni's house and Neoni Town open from their tiles in TOOLS");
                }
                mods.Clear();
                string seed = Path.Combine(output, "block-placer-package.zip");
                if (!File.Exists(seed)) { checks.Add("LIMIT game tiles: no BlockPlacer store pair beside this run"); return; }
                string package = Path.Combine(output, "block-placer-package");
                if (Directory.Exists(package)) Directory.Delete(package, true);
                System.IO.Compression.ZipFile.ExtractToDirectory(seed, package);
                string launcher = Path.Combine(package, "block-placer" + Mods.CodeExtension);
                using (RSACryptoServiceProvider key = new RSACryptoServiceProvider(2048))
                {
                    key.PersistKeyInCsp = false;
                    Mods.TrustedKey = key.ToXmlString(false);
                    ModDirectory.KeptFolder = Path.Combine(output, "game-tiles-directory");
                    Directory.CreateDirectory(ModDirectory.Ours.KeptFolder);
                    string row = "block-placer " + Mods.CheckedHash(File.ReadAllBytes(launcher));
                    File.WriteAllBytes(Mods.TrustedPath, Encoding.UTF8.GetBytes(row + "\n" + PluginSettings.Signed + Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(row), "SHA256")) + "\n"));
                    Mods.ForgetTrusted();
                }
                if (!mainframe.ImportMod(launcher)) throw new Exception("BlockPlacer was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && !mainframe.AddsTiles("block-placer"); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                HashSet<int> before = new HashSet<int>();
                foreach (Process one in Process.GetProcessesByName("BlockPlacer")) using (one) before.Add(one.Id);
                if (!mainframe.OpenModTile("block-placer", "BlockPlacer")) throw new Exception("BlockPlacer has no tile in TOOLS");
                string home = Path.GetFullPath(Path.Combine(mods.HomeOf("block-placer"), "block-placer-data"));
                Process game = null;
                for (int i = 0; i < 400 && game == null; i++)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(25);
                    foreach (Process one in Process.GetProcessesByName("BlockPlacer"))
                    {
                        string path = null;
                        try { path = one.MainModule.FileName; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
                        if (game == null && !before.Contains(one.Id) && path != null && path.StartsWith(home, StringComparison.OrdinalIgnoreCase)) game = one;
                        else one.Dispose();
                    }
                }
                if (game == null) throw new Exception("BlockPlacer's tile started no game from " + home);
                using (game)
                {
                    try
                    {
                        bool window = false;
                        for (int i = 0; i < 600 && !window && !game.HasExited; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); game.Refresh(); window = game.MainWindowHandle != IntPtr.Zero; }
                        for (int i = 0; i < 100 && window && !game.HasExited; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                        if (!window || game.HasExited) throw new Exception("BlockPlacer started from its tile but " + (game.HasExited ? "exited with " + game.ExitCode : "showed no window in 30 s"));
                    }
                    finally { if (!game.HasExited) { game.Kill(); game.WaitForExit(5000); } }
                }
                checks.Add("PASS BlockPlacer, installed from the store's pair, starts its game from its tile in TOOLS and stays open with its window");
            }
            finally
            {
                mainframe.ModAsk = askWas;
                Mods.TrustedKey = keyWas;
                ModDirectory.KeptFolder = keptWas;
                Mods.ForgetTrusted();
            }
        }
    }
}
#endif
