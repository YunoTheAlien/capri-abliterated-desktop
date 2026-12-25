using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.ApplicationModel;

namespace DesktopNeon
{
    // The Microsoft Store copy: the same DesktopNeon in an MSIX package, which Windows installs read-only and updates itself.
    // Whatever has to differ from a normal install asks here, and outside a package none of it changes anything.
    internal static class Packaged
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetCurrentPackageFullName(ref int length, StringBuilder name);

        // Who updates her, in "Update through the Microsoft Store."
        internal const string Store = "the Microsoft Store";
        // The TaskId of the startup task in her package manifest.
        internal const string StartupId = "CapriStartup";
        internal const string StartupRefused = "Windows has DesktopNeon turned off under Startup apps. Turn her on in Settings > Apps > Startup.";
        internal const string StartupStuck = "Windows wouldn't change DesktopNeon's startup task.";
        private const int TooSmall = 122;
        // A call into Windows gets this long, so a stuck one can't hold her window up.
        private const int Patience = 2000;

        // Her package's full name, or null outside a package. The smoke test has no package, so it sets a stand-in.
        internal static string FullName = Read();
        // Windows' switch for starting with Windows. The smoke test swaps these: only a real package has one.
        internal static Func<bool> StartupOn = ReadStartup;
        internal static Func<bool, string> SetStartup = ChangeStartup;

        internal static bool Is { get { return FullName != null; } }

        private static string Read()
        {
            try
            {
                int length = 0;
                if (GetCurrentPackageFullName(ref length, null) != TooSmall) return null;
                StringBuilder name = new StringBuilder(length);
                return GetCurrentPackageFullName(ref length, name) == 0 ? name.ToString() : null;
            }
            catch (EntryPointNotFoundException) { return null; }
            catch (DllNotFoundException) { return null; }
        }

        // name_version_architecture_resource_publisher becomes name_publisher: her folder under Packages and her line in Windows'
        // microphone privacy settings. Null outside a package.
        internal static string Family
        {
            get
            {
                string[] parts = (FullName ?? "").Split('_');
                return parts.Length == 5 ? parts[0] + "_" + parts[4] : null;
            }
        }

        // Her data folder. A Store copy uses the package's private AppData by its real path, so other programs can open it; a
        // website folder is kept. Every other copy follows its own folder (InstallData), never %LOCALAPPDATA%.
        internal static string Home(string local)
        {
            return Home(local, AppDomain.CurrentDomain.BaseDirectory);
        }

        // Outside a package: her own folder when it holds her things; an installed copy's data folder; else its own folder.
        // An old %LOCALAPPDATA%\DesktopNeon stays in use only until the data folder opens to them (InstallData.Settle).
        internal static string Home(string local, string own)
        {
            string usual = Path.Combine(local, "DesktopNeon");
            if (FullName == null && !string.IsNullOrEmpty(own))
            {
                string mine = own.TrimEnd('\\');
                if (Ours(mine) || !NeonSetup.Program.Marked(mine)) return mine;
                string data = InstallData.Of(mine);
                return !InstallData.Open(data) && Ours(usual) ? usual : data;
            }
            string family = Family;
            if (family == null) return usual;
            Directory.CreateDirectory(usual);
            string kept = Path.Combine(local, "Packages", family, "LocalCache", "Local", "Capri");
            return Directory.Exists(kept) ? kept : usual;
        }

        // A folder of this build's, not upstream's: upstream makes personalSettings too, but never its personalities folder.
        internal static bool Ours(string folder)
        {
            return Directory.Exists(Path.Combine(folder, Personalities.SettingsName, Personalities.FolderName));
        }

        // What to start her by. A package's folder changes with every update, so a Store copy goes by the execution alias in her
        // manifest, which stays put and starts her in her package. Everything else starts the file itself.
        internal static string Launcher(string exe)
        {
            return Is ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", Path.GetFileName(exe)) : exe;
        }

        // A package's Run entry goes in its private copy of the registry, where nothing runs it, so a Store copy starts with Windows
        // through her manifest's startup task. These run on a worker thread: her window's thread can't wait on Windows' own.
        private static bool ReadStartup()
        {
            try
            {
                Task<bool> reading = Task.Run(delegate
                {
                    StartupTaskState state = StartupTask.GetAsync(StartupId).AsTask().GetAwaiter().GetResult().State;
                    return state == StartupTaskState.Enabled || state == StartupTaskState.EnabledByPolicy;
                });
                return reading.Wait(Patience) && reading.Result;
            }
            catch (AggregateException) { return false; }
        }

        // Null when it worked, or the line to tell them. Someone who turned her off under Startup apps has to turn her back on there.
        private static string ChangeStartup(bool on)
        {
            try
            {
                Task<string> changing = Task.Run(delegate
                {
                    StartupTask task = StartupTask.GetAsync(StartupId).AsTask().GetAwaiter().GetResult();
                    if (!on) { task.Disable(); return null; }
                    StartupTaskState state = task.RequestEnableAsync().AsTask().GetAwaiter().GetResult();
                    return state == StartupTaskState.Enabled || state == StartupTaskState.EnabledByPolicy ? null : state == StartupTaskState.DisabledByUser ? StartupRefused : StartupStuck;
                });
                return changing.Wait(Patience) ? changing.Result : StartupStuck;
            }
            catch (AggregateException) { return StartupStuck; }
        }
    }
}
