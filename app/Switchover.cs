using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace CapriDesktop
{
    // Capri to DesktopNeon: DesktopNeon-Setup over an old install moves her things and shortcuts into her new
    // folder, and the old starter, core and folder go; nothing is named for Capri in a release.
    internal static class Switchover
    {
        internal const string Pending = "moving-from.txt";

        // The old starter and core left in her folder, removed once nothing holds them. An old Capri folder is never looked
        // at any more, so a move from one is never carried on.
        internal static bool Run(ref string[] args)
        {
            try
            {
                string own = typeof(Updater).Assembly.Location, home = Path.GetDirectoryName(own);
                if (!CapriSetup.Program.Marked(home)) return false;
                // Started as CapriCore.dll by her old starter, after its update: she becomes DesktopNeon in the same folder.
                if (string.Equals(Path.GetFileName(own), Updater.OldCore, StringComparison.OrdinalIgnoreCase)) return Bridge(own, home, args);
                Tidy(home);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return false;
        }

        // Where the bridge reads the latest release; a check's stand-in sets it, and its files come over loopback only.
        internal static Func<Release> Releases;

        // An old install's own start, or a bench of it: today's starter fetched and checked, her core copied beside it under
        // today's name, her shortcuts and entries pointed at it, and she starts again as DesktopNeon. On a failure she runs
        // on as she is and tries next start.
        private static bool Bridge(string own, string home, string[] args)
        {
            if (!(args.Length == 0 || args.Length == 2 && args[0] == "--bench") || Updater.Elevated()) return false;
#if CHECKS
            string standIn = Environment.GetEnvironmentVariable("CAPRI_BRIDGE_RELEASE");
            if (Releases == null && !string.IsNullOrEmpty(standIn)) Releases = delegate { using (FileStream body = File.OpenRead(standIn)) return Companion.ParseRelease(body); };
#endif
            string exe = Path.Combine(home, CapriSetup.Program.AppFile), core = Path.Combine(home, Updater.Core), oldExe = Path.Combine(home, CapriSetup.Program.OldAppFile);
            bool mine;
            using (Mutex gate = new Mutex(true, "Local\\DesktopNeon-bridge", out mine))
            {
                if (!mine) return false;
                try
                {
                    if (!File.Exists(exe))
                    {
                        Updater updater = new Updater(home, oldExe, Releases != null);
                        if (updater.Package() != null) return false;
                        if (Releases != null) updater.Latest = Releases;
                        string taken = updater.Starter(updater.Latest());
                        if (taken == null) { Brain.Log("switchover", -1, "the latest release has no " + CapriSetup.Program.AppFile + " to cross over with"); return false; }
                        Lay(taken, exe);
                    }
                    // Her core is the release's, checked by the old updater as it took it; DesktopNeonCore.dll is the same file.
                    CrossOver(home, null, own, args);
                    return true;
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        // An old install becomes DesktopNeon where it is: today's starter and core laid in its folder, her install marker,
        // Uninstall.exe, shortcuts and entries pointed at DesktopNeon.exe, which starts once this program has gone.
        internal static void CrossOver(string home, string starter, string core, string[] args)
        {
            string exe = Path.Combine(home, CapriSetup.Program.AppFile), oldExe = Path.Combine(home, CapriSetup.Program.OldAppFile);
            if (starter != null) Lay(starter, exe);
            Lay(core, Path.Combine(home, Updater.Core));
            if (!CapriSetup.Program.Marked(home)) File.WriteAllText(Path.Combine(home, CapriSetup.Program.Marker), "Capri desktop companion " + Companion.Built);
            try { File.Copy(exe, Path.Combine(home, "Uninstall.exe"), true); }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            Pointed(oldExe, exe, home, home);
            Brain.Log("switchover", -1, "an old install in " + home + " crossed over to " + CapriSetup.Program.AppFile);
            List<string> passed = new List<string> { "--after-update", Process.GetCurrentProcess().Id.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            foreach (string one in args) passed.Add(one.IndexOf(' ') >= 0 ? "\"" + one + "\"" : one);
            using (Process.Start(new ProcessStartInfo(exe, string.Join(" ", passed.ToArray())) { UseShellExecute = false, WorkingDirectory = home })) { }
        }

        // A file laid whole or not at all: copied beside its place first, then moved in.
        private static void Lay(string from, string to)
        {
            string partial = to + ".partial";
            File.Copy(from, partial, true);
            if (File.Exists(to)) File.Delete(to);
            File.Move(partial, to);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        // Her things from one folder into another, the old starter, core and uninstaller left to go; what couldn't move
        // (held by something still running) is named and tried again on her next start.
        internal static List<string> MoveOver(string from, string home)
        {
            List<string> held = new List<string>();
            if (Same(from, home) || !Directory.Exists(from)) return held;
            foreach (string entry in Directory.GetFileSystemEntries(from))
            {
                string name = Path.GetFileName(entry), to = Path.Combine(home, name);
                if (Left(name) || File.Exists(to) || Directory.Exists(to)) continue;
                try { if (Directory.Exists(entry)) Directory.Move(entry, to); else File.Move(entry, to); }
                catch (IOException) { held.Add(name); }
                catch (UnauthorizedAccessException) { held.Add(name); }
            }
            return held;
        }

        // In DesktopNeon's folder, the old Capri gone: her things moved over, her uninstaller the new starter, her
        // shortcuts, start-with-Windows and uninstall entry pointed here, the old files removed.
        internal static void Moved(string from, string home, string program = null)
        {
            string oldExe = Path.Combine(from, CapriSetup.Program.OldAppFile), exe = Path.Combine(program ?? home, CapriSetup.Program.AppFile), was = from;
            // An old folder they linked to another drive stays there: the new folder becomes a link to it instead.
            string linked = LinkedTo(from);
            if (linked != null && Relinked(from, linked, home)) from = home;
            List<string> held = MoveOver(from, home);
            string waiting = Path.Combine(home, Pending);
            try
            {
                if (held.Count > 0) File.WriteAllText(waiting, from);
                else if (File.Exists(waiting)) File.Delete(waiting);
            }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            try { if (program == null && File.Exists(exe)) File.Copy(exe, Path.Combine(home, "Uninstall.exe"), true); }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            Pointed(oldExe, exe, was, home);
            Tidy(home);
            if (!Same(from, home) && held.Count == 0)
            {
                Tidy(from, true);
                try { if (Directory.Exists(from) && Directory.GetFileSystemEntries(from).Length == 0) Directory.Delete(from); }
                catch (IOException caughtOne) { Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
            }
            try { Brain.Log("switchover", -1, "from " + from + " to " + home + (held.Count == 0 ? ", all moved" : ", left to try again: " + string.Join(", ", held.ToArray()))); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(IntPtr handle, StringBuilder path, uint size, uint flags);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        // Where a linked folder really is, or null for a plain one.
        internal static string LinkedTo(string folder)
        {
            try
            {
                if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0) return null;
                IntPtr handle = CreateFileW(folder, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
                if (handle == new IntPtr(-1)) return null;
                try
                {
                    StringBuilder path = new StringBuilder(1024);
                    uint length = GetFinalPathNameByHandleW(handle, path, (uint)path.Capacity, 0);
                    if (length == 0 || length >= path.Capacity) return null;
                    string real = path.ToString();
                    if (real.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) return @"\\" + real.Substring(8);
                    return real.StartsWith(@"\\?\", StringComparison.Ordinal) ? real.Substring(4) : real;
                }
                finally { CloseHandle(handle); }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // A folder link, made by Windows' own mklink, which needs no administrator.
        private static bool Link(string at, string to)
        {
            // cmd reads %...% as a variable even in quotes; such a path isn't linked and the usual move runs instead.
            if (at.IndexOfAny(new[] { '%', '"' }) >= 0 || to.IndexOfAny(new[] { '%', '"' }) >= 0) return false;
            ProcessStartInfo making = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c mklink /J \"" + at.TrimEnd('\\') + "\" \"" + to.TrimEnd('\\') + "\"")
                { CreateNoWindow = true, UseShellExecute = false };
            using (Process made = Process.Start(making)) return made.WaitForExit(10000) && made.ExitCode == 0;
        }

        // The setup's new files go into the linked folder, the new folder becomes a link to it, and the old link (only the
        // link) goes. False when it couldn't, and the usual move runs.
        private static bool Relinked(string from, string linked, string home)
        {
            try
            {
                if (Same(linked, home) || LinkedTo(home) != null) return false;
                if (Directory.Exists(home))
                {
                    if (Directory.GetDirectories(home).Length > 0) return false;
                    foreach (string file in Directory.GetFiles(home)) { File.Copy(file, Path.Combine(linked, Path.GetFileName(file)), true); File.Delete(file); }
                    Directory.Delete(home);
                }
                if (!Link(home, linked) || !Same(LinkedTo(home) ?? "", linked)) return false;
                Directory.Delete(from);
                return true;
            }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); return false; }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); return false; }
            catch (System.ComponentModel.Win32Exception caughtOne) { Brain.Caught(caughtOne); return false; }
        }

        // The old starter and core, and what the new ones replace; left behind when moving, removed after.
        private static bool Left(string name)
        {
            return string.Equals(name, CapriSetup.Program.OldAppFile, StringComparison.OrdinalIgnoreCase) || string.Equals(name, CapriSetup.Program.AppFile, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Uninstall.exe", StringComparison.OrdinalIgnoreCase) || string.Equals(name, Pending, StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("CapriCore", StringComparison.OrdinalIgnoreCase) || name.StartsWith("DesktopNeonCore", StringComparison.OrdinalIgnoreCase);
        }

        private static void Pointed(string oldExe, string exe, string from, string home)
        {
            try { if (Startup.On(oldExe)) Startup.Set(exe, true); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            try
            {
                foreach (string menu in new[] { Path.Combine(CapriSetup.Program.StartFolder(), CapriSetup.Program.MenuFolder, CapriSetup.Program.AppLink), Path.Combine(CapriSetup.Program.StartFolder(), CapriSetup.Program.OldMenuFolder, CapriSetup.Program.OldAppLink) })
                    if (File.Exists(menu) && Same(CapriSetup.Program.LinkTarget(menu) ?? menu, oldExe)) { CapriSetup.Program.StartMenu(home); break; }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            try
            {
                string desk = Path.Combine(CapriSetup.Program.Desktop(), CapriSetup.Program.AppLink), oldDesk = Path.Combine(CapriSetup.Program.Desktop(), CapriSetup.Program.OldAppLink);
                if (File.Exists(desk) && Same(CapriSetup.Program.LinkTarget(desk) ?? desk, oldExe)) CapriSetup.Program.Shortcut(desk, exe);
                else if (File.Exists(oldDesk) && Same(CapriSetup.Program.LinkTarget(oldDesk) ?? oldDesk, oldExe) && CapriSetup.Program.Shortcut(desk, exe) == null) File.Delete(oldDesk);
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            try
            {
                using (RegistryKey entry = Registry.CurrentUser.OpenSubKey(CapriSetup.Program.EntryPath, true))
                {
                    if (entry == null || !Same(entry.GetValue("InstallLocation") as string ?? "", from)) return;
                    foreach (string value in entry.GetValueNames())
                    {
                        string text = entry.GetValue(value) as string;
                        if (text == null) continue;
                        string moved = Regex.Replace(text, Regex.Escape(oldExe), exe.Replace("$", "$$"), RegexOptions.IgnoreCase);
                        moved = Regex.Replace(moved, Regex.Escape(from.TrimEnd('\\')), home.TrimEnd('\\').Replace("$", "$$"), RegexOptions.IgnoreCase);
                        if (moved != text) entry.SetValue(value, moved);
                    }
                }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
        }

        // The old starter and core in a folder of hers, removed once nothing holds them; in the folder she left, its old
        // uninstaller too, which would only look for a core that is gone.
        private static void Tidy(string folder, bool leaving = false)
        {
            if (!Directory.Exists(folder)) return;
            List<string> old = new List<string> { CapriSetup.Program.OldAppFile, Updater.OldCore, "CapriCore.next.dll", "CapriCore.old.dll" };
            if (leaving) old.AddRange(new[] { "Uninstall.exe", CapriSetup.Program.AppFile, Updater.Core });
            foreach (string name in old)
            {
                string file = Path.Combine(folder, name);
                try { if (File.Exists(file)) File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            try { foreach (string stale in Directory.GetFiles(folder, "CapriCore.old-*.dll")) File.Delete(stale); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

#if CHECKS
        // An old install moved over: its things in the new folder, the old one gone; one held back is named, tried again,
        // and moved once free.
        internal static void Check(List<string> checks)
        {
            string root = Path.Combine(Path.GetTempPath(), "capri-switch-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string from = Path.Combine(root, "Capri"), home = Path.Combine(root, "DesktopNeon");
            FileStream holding = null;
            try
            {
                Directory.CreateDirectory(Path.Combine(from, "brain"));
                Directory.CreateDirectory(home);
                foreach (string name in new[] { "settings.json", CapriSetup.Program.Marker, "Capri.exe", "CapriCore.dll", "Uninstall.exe", "held.txt" }) File.WriteAllText(Path.Combine(from, name), name);
                File.WriteAllText(Path.Combine(from, "brain", "model.bin"), "m");
                File.WriteAllText(Path.Combine(home, CapriSetup.Program.AppFile), "starter");
                holding = new FileStream(Path.Combine(from, "held.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);
                Moved(from, home);
                bool waits = File.Exists(Path.Combine(home, Pending)) && Directory.Exists(from) && File.Exists(Path.Combine(home, "settings.json")) && Directory.Exists(Path.Combine(home, "brain"));
                holding.Dispose();
                holding = null;
                Moved(File.ReadAllText(Path.Combine(home, Pending)).Trim(), home);
                bool done = !File.Exists(Path.Combine(home, Pending)) && !Directory.Exists(from) && File.Exists(Path.Combine(home, "held.txt")) && File.Exists(Path.Combine(home, "Uninstall.exe")) && !File.Exists(Path.Combine(home, "Capri.exe"));
                if (!waits || !done) throw new Exception("An old install wasn't moved over, one held file tried again, and the old folder removed: waits " + waits + ", done " + done);
            }
            finally
            {
                if (holding != null) holding.Dispose();
                try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            checks.Add("PASS the switchover: an old install's things move to the new folder, its old starter, core and uninstaller go with the folder, and one held back is named and moved on a later start");
            // An old folder linked elsewhere: its files stay where they are, the new folder links there, the old link goes.
            string linkedRoot = Path.Combine(Path.GetTempPath(), "capri-linked-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string real = Path.Combine(linkedRoot, "real"), oldLink = Path.Combine(linkedRoot, "Capri"), newHome = Path.Combine(linkedRoot, "DesktopNeon");
            try
            {
                Directory.CreateDirectory(Path.Combine(real, "brain"));
                foreach (string name in new[] { "settings.json", CapriSetup.Program.Marker, "Capri.exe", "CapriCore.dll" }) File.WriteAllText(Path.Combine(real, name), name);
                Directory.CreateDirectory(newHome);
                File.WriteAllText(Path.Combine(newHome, CapriSetup.Program.AppFile), "starter");
                if (!Link(oldLink, real) || !Same(LinkedTo(oldLink) ?? "", real)) throw new Exception("The check's link wasn't made or read: " + LinkedTo(oldLink));
                Moved(oldLink, newHome);
                bool kept = File.Exists(Path.Combine(real, "settings.json")) && Directory.Exists(Path.Combine(real, "brain")) && File.Exists(Path.Combine(real, CapriSetup.Program.AppFile)) && !File.Exists(Path.Combine(real, "Capri.exe"));
                bool relinked = Same(LinkedTo(newHome) ?? "", real) && File.Exists(Path.Combine(newHome, "settings.json")) && !Directory.Exists(oldLink);
                if (!kept || !relinked) throw new Exception("A linked old folder wasn't kept where it is with the new folder linked to it: kept " + kept + ", relinked " + relinked);
            }
            finally
            {
                foreach (string link in new[] { newHome, oldLink })
                {
                    try { if (LinkedTo(link) != null) Directory.Delete(link); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                try { Directory.Delete(linkedRoot, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            checks.Add("PASS the switchover with an old folder linked to another drive: her files stay where they are, DesktopNeon links there, and only the old link is removed");
        }
#endif
    }
}
