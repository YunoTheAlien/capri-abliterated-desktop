using System.Windows;
using BlockPlacer.Workshop;

namespace Neoni;

// Both entry points own their runtime. Dive can supply a save over its existing pipe.
public static class Standalone
{
    public static int Run(bool house)
    {
        string[] args = Environment.GetCommandLineArgs();
        bool linked = args.Contains("--dive-link");
        bool verify = args.Contains("--verify-neoni");
        bool isolated = Guid.TryParseExact(Environment.GetEnvironmentVariable("DESKTOPNEON_STORE_CHECK"), "N", out var test);
        if (verify && !isolated) return 2;
        string name = house ? "Neoni House" : "Neoni Town";
        string profile = isolated ? "Check-" + test.ToString("N") : "TimberRoad01";
        // Settled 999 A: DesktopNeon's data folder, never %LOCALAPPDATA%.
        string home = isolated ? Path.Combine(Path.GetTempPath(), "DesktopNeon") : BlockPlacer.DataHome.Folder;
        string folder = Path.Combine(home, "Neoni", profile);
        string save = Path.Combine(folder, "days.json");
        using var guard = new Mutex(true, @"Local\DesktopNeon.Neoni." + (linked ? "Dive." : "") + profile, out bool first);
        try
        {
            if (!first)
            {
                if (!verify && !linked) MessageBox.Show("Neoni is already open.", name);
                return 3;
            }
            var app = new Application();
            if (!linked && !isolated && !File.Exists(save))
            {
                // A previous standalone day is optional. Leave the original intact.
                string old = Path.Combine(home, "DesktopNeon", "BlockPlacer", profile, "days.json");
                if (File.Exists(old))
                {
                    Directory.CreateDirectory(folder);
                    File.Copy(old, save, false);
                }
            }
            var window = linked ? ForestWalk.OpenTown() : new ForestWalk(new ForestDistrict(), save);
            if (house)
            {
                window.BeginAtHouse();
                window.Title = name;
            }
            if (verify)
            {
                window.VerifyStandalone(house, linked);
                return 0;
            }
            return app.Run(window);
        }
        catch (Exception error)
        {
            if (verify || linked) Console.Error.WriteLine(error);
            else MessageBox.Show(error.Message, name);
            return 1;
        }
    }
}
