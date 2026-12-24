using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace DesktopNeon
{
    internal static class SetupFiles
    {
        // The package managers that can carry her. A silent install with --package <name> writes the name in Capri.package
        // in her folder, and her updater says to update through that manager instead of updating herself.
        internal static readonly string[] Managers = { "winget", "scoop", "chocolatey", "pacman" };
        internal const string Marker = "Capri.package";

        internal static int Mode(string[] args)
        {
            string package;
            return Mode(args, out package);
        }

        // 0 opens a window, 1 installs silently and 2 removes her silently. --package only goes with a silent install, and
        // anything else beside --silent or --package fails instead of opening a window a package manager can't click.
        internal static int Mode(string[] args, out string package)
        {
            package = null;
            if (Array.IndexOf(args, "--silent") < 0 && Array.IndexOf(args, "--package") < 0) return 0;
            bool silent = false, remove = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--silent") silent = true;
                else if (args[i] == "--uninstall") remove = true;
                else if (args[i] == "--package" && package == null && i + 1 < args.Length)
                {
                    package = args[++i];
                    if (Array.IndexOf(Managers, package) < 0) throw new ArgumentException("DesktopNeon doesn't know the package manager " + package + ". Use winget, scoop, chocolatey or pacman.");
                }
                else throw new ArgumentException("That silent setup command is invalid.");
            }
            if (!silent) throw new ArgumentException("--package goes with --silent.");
            if (remove && package != null) throw new ArgumentException("--package only goes with a silent install.");
            return remove ? 2 : 1;
        }

        // The marker goes in whole or not at all: it's written under a new name nobody can guess, then swapped in, so a
        // failed write leaves the old one as it was.
        internal static void Mark(string folder, string package)
        {
            string marker = Path.Combine(folder, Marker);
            string temporary = marker + "." + Guid.NewGuid().ToString("N") + ".new";
            bool created = false;
            try
            {
                FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created = true;
                using (stream)
                using (StreamWriter writer = new StreamWriter(stream)) writer.Write(package);
                if (File.Exists(marker)) File.Replace(temporary, marker, null);
                else File.Move(temporary, marker);
            }
            finally { if (created && File.Exists(temporary)) File.Delete(temporary); }
        }

        // Once she's removed no package manager carries her, so an install by hand later updates herself again.
        internal static void Unmark(string folder) { Patiently(delegate { File.Delete(Path.Combine(folder, Marker)); }); }

        internal static void ClearOld(string file) { Patiently(delegate { File.Delete(file + ".old"); }); }

        // A program file in use can be renamed but not written over or deleted, so it is parked: in %TEMP% under a name
        // of its own when that is on the same drive, which Windows clears, else beside itself as .old.
        internal static string Park(string file)
        {
            string temp = Path.GetTempPath();
            if (string.Equals(Path.GetPathRoot(Path.GetFullPath(temp)), Path.GetPathRoot(Path.GetFullPath(file)), StringComparison.OrdinalIgnoreCase))
            {
                string away = Path.Combine(temp, "Capri-Parked-" + Guid.NewGuid().ToString("N").Substring(0, 8) + Path.GetExtension(file));
                File.Move(file, away);
                return away;
            }
            string beside = file + ".old";
            try { if (File.Exists(beside)) File.Delete(beside); }
            catch (Exception) { beside = file + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".old"; }
            File.Move(file, beside);
            return beside;
        }

        internal static void RemoveApp(string file)
        {
            Startup.Clear(file);
            Patiently(delegate { File.Delete(file); });
        }

        internal static void Retire(string file, bool running)
        {
            if (running)
            {
                ClearOld(file);
                File.Move(file, file + ".old");
            }
            else Patiently(delegate { File.Delete(file); });
            Gone(file);
        }

        // A removal that fails after the uninstaller retired itself puts it back under its own name, so her uninstall entry
        // can run it again: its old file when there is one, or a copy of the setup that's running, which is the same program.
        internal static void Unretire(string file, string running)
        {
            try
            {
                if (File.Exists(file)) return;
                if (File.Exists(file + ".old")) File.Move(file + ".old", file);
                else File.Copy(running, file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Gone(string file)
        {
            try { File.GetAttributes(file); }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            throw new IOException("The uninstaller is still open. Close it and try removing DesktopNeon again.");
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, System.Text.StringBuilder name, ref int size);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        // A program started as administrator won't show its modules here, but Windows still names its file, so setup can tell
        // it's hers. held says this copy can't close it.
        internal static string FileOf(System.Diagnostics.Process process, out bool held)
        {
            held = false;
            try { return process.MainModule.FileName; }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { return null; }
            catch (NotSupportedException) { return null; }
            IntPtr handle = OpenProcess(0x1000, false, process.Id);
            if (handle == IntPtr.Zero) return null;
            try
            {
                System.Text.StringBuilder name = new System.Text.StringBuilder(1024);
                int size = name.Capacity;
                if (!QueryFullProcessImageName(handle, 0, name, ref size)) return null;
                held = true;
                return name.ToString(0, size);
            }
            finally { CloseHandle(handle); }
        }

        // Only the install marker identifies a folder where setup can close running programs.
        internal static bool Closable(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            return NeonSetup.Program.Marked(folder);
        }

        internal static void Patiently(Action remove)
        {
            for (int tries = 1; ; tries++)
            {
                try { remove(); return; }
                catch (IOException) { if (tries == 10) throw; }
                catch (UnauthorizedAccessException) { if (tries == 10) throw; }
                System.Threading.Thread.Sleep(300);
            }
        }
    }

    // Starting with Windows is her shortcut in the user's Startup folder, which Task Manager's Startup apps turns on and
    // off. A Run key entry from before is still read, and moved to the shortcut once.
    internal static class Startup
    {
        internal static string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        internal static string ApprovedKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";
        internal static string FolderApprovedKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\StartupFolder";
        internal static Func<string> Folder = RealFolder;
        // Name is the Run entry of the oldest installs, read only to move it; OldLinkName the shortcut before the rename.
        internal const string Name = "Capri", LinkName = "DesktopNeon.lnk", OldLinkName = "Capri.lnk";

        private static string RealFolder() { return Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.Create); }

        private static string Link { get { return Path.Combine(Folder(), LinkName); } }
        private static string OldLink { get { return Path.Combine(Folder(), OldLinkName); } }

        internal static bool On(string exe)
        {
            try
            {
                if (LinkStarts(exe)) return Approved(FolderApprovedKey, LinkName);
                if (LinkStarts(OldLink, exe)) return Approved(FolderApprovedKey, OldLinkName);
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey))
                    if (run == null || !Starts(run.GetValue(Name) as string, exe)) return false;
                return Approved(ApprovedKey, Name);
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch (IOException) { return false; }
        }

        // Task Manager's off is a first byte with its lowest bit set; nothing there is on.
        private static bool Approved(string key, string name)
        {
            using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(key))
            {
                byte[] state = approved == null ? null : approved.GetValue(name) as byte[];
                return state == null || state.Length == 0 || (state[0] & 1) == 0;
            }
        }

        private static bool LinkStarts(string exe) { return LinkStarts(Link, exe); }

        private static bool LinkStarts(string link, string exe)
        {
            if (!File.Exists(link)) return false;
            try { return Starts(NeonSetup.Program.LinkTarget(link), exe); }
            catch (Exception) { return false; }
        }

        internal static bool Set(string exe, bool on)
        {
            try
            {
                // Only ever one way in: a Run entry goes whichever way the switch turns.
                DropRun();
                DropOldLink();
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(FolderApprovedKey, true))
                    if (approved != null) approved.DeleteValue(LinkName, false);
                string link = Link;
                if (on) return NeonSetup.Program.Shortcut(link, Path.GetFullPath(exe)) == null;
                if (File.Exists(link)) File.Delete(link);
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch (IOException) { return false; }
        }

        private static void DropRun()
        {
            using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey, true))
                if (run != null) run.DeleteValue(Name, false);
            using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                if (approved != null) approved.DeleteValue(Name, false);
        }

        private static void DropOldLink()
        {
            if (File.Exists(OldLink)) File.Delete(OldLink);
            using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(FolderApprovedKey, true))
                if (approved != null) approved.DeleteValue(OldLinkName, false);
        }

        // A Run entry or old-named shortcut of this copy's becomes the shortcut, kept off if Task Manager had it off. Once,
        // at her start.
        internal static void Moved(string exe)
        {
            try
            {
                if (LinkStarts(OldLink, exe))
                {
                    bool linkOn = Approved(FolderApprovedKey, OldLinkName);
                    if (NeonSetup.Program.Shortcut(Link, Path.GetFullPath(exe)) != null) return;
                    DropOldLink();
                    if (!linkOn)
                        using (RegistryKey approved = Registry.CurrentUser.CreateSubKey(FolderApprovedKey))
                            approved.SetValue(LinkName, new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                }
                string command;
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey))
                    command = run == null ? null : run.GetValue(Name) as string;
                if (!Starts(command, exe)) return;
                bool wasOn = Approved(ApprovedKey, Name);
                if (NeonSetup.Program.Shortcut(Link, Path.GetFullPath(exe)) != null) return;
                DropRun();
                if (!wasOn)
                    using (RegistryKey approved = Registry.CurrentUser.CreateSubKey(FolderApprovedKey))
                        approved.SetValue(LinkName, new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (IOException) { }
        }

        // Removing a DesktopNeon only takes away what starts that DesktopNeon, not another copy.
        internal static void Clear(string exe)
        {
            try
            {
                if (LinkStarts(exe))
                {
                    File.Delete(Link);
                    using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(FolderApprovedKey, true))
                        if (approved != null) approved.DeleteValue(LinkName, false);
                }
                if (LinkStarts(OldLink, exe)) DropOldLink();
                string command;
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey))
                    command = run == null ? null : run.GetValue(Name) as string;
                if (Starts(command, exe)) DropRun();
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (IOException) { }
        }

#if CHECKS
        // For the checks: her keys under a stand-in root and her Startup folder a stand-in one, so no check touches the
        // PC's own; and back.
        internal static void Aside(string root)
        {
            FolderApprovedKey = root + "\\StartupFolder";
            string folder = Path.Combine(Path.GetTempPath(), "Capri startup " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Folder = delegate { return folder; };
        }

        internal static void Back()
        {
            string folder = Folder();
            FolderApprovedKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\StartupFolder";
            Folder = RealFolder;
            try { if (folder != RealFolder()) Directory.Delete(folder, true); } catch (IOException) { }
        }
#endif

        internal static bool Starts(string command, string exe)
        {
            if (string.IsNullOrWhiteSpace(command)) return false;
            string path = command.Trim();
            if (path.StartsWith("\"", StringComparison.Ordinal))
            {
                int end = path.IndexOf('"', 1);
                path = end > 1 ? path.Substring(1, end - 1) : path.Trim('"');
            }
            try { return string.Equals(Path.GetFullPath(path), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase) || SameFile(path, exe); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (IOException) { return false; }
        }

        // One file by two paths, as her install and the link to it in LOCALAPPDATA are: the same volume and file id.
        internal static bool SameFile(string one, string other)
        {
            ulong a, b;
            return FileId(one, out a) && FileId(other, out b) && a == b;
        }

        private static bool FileId(string path, out ulong id)
        {
            id = 0;
            using (SafeFileHandle file = CreateFile(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
            {
                Identity info;
                if (file.IsInvalid || !GetFileInformationByHandle(file, out info)) return false;
                id = ((ulong)info.Volume << 48) ^ ((ulong)info.IndexHigh << 32) ^ info.IndexLow;
                return true;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Identity
        {
            internal uint Attributes, CreatedLow, CreatedHigh, AccessedLow, AccessedHigh, WrittenLow, WrittenHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Identity info);
    }
}
