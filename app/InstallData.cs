using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace DesktopNeon
{
    // An installed copy's files: data inside her install folder, the one part the installing Windows user can write.
    // Her programs stay administrator-only, so nothing running as them can swap what updates run as administrator.
    internal static class InstallData
    {
        internal const string Name = "data", Old = "DesktopNeon";
        // Stand-ins for the checks: whether this Windows user can write a folder, and Windows' admin prompt.
        internal static Func<string, bool> CanWrite = NeonSetup.Program.Writable;
        internal static Func<string, string, string, bool> AskRights = RightsAsAdmin;
        private static readonly Dictionary<string, bool> open = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        // Settled 1002 B: one folder per Windows user inside data, named for them, opened only to them.
        internal static string Of(string install) { return Of(install, MyName()); }
        internal static string Of(string install, string user) { return Path.Combine(Root(install), Folder(user)); }
        internal static string Root(string install) { return Path.Combine(install.TrimEnd('\\'), Name); }

        // A Windows user name as a folder name: characters a folder can't hold become _, never empty or a dot name.
        internal static string Folder(string user)
        {
            char[] name = (user ?? "").Trim().Trim('.').ToCharArray();
            char[] bad = Path.GetInvalidFileNameChars();
            for (int i = 0; i < name.Length; i++) if (Array.IndexOf(bad, name[i]) >= 0) name[i] = '_';
            string folder = new string(name);
            return folder.Length == 0 ? "user" : folder;
        }

        internal static string MyName() { return Environment.UserName; }

        // Whether this Windows user can write the folder, asked of Windows once per folder per run.
        internal static bool Open(string folder)
        {
            lock (open)
            {
                bool known;
                if (open.TryGetValue(folder, out known)) return known;
                bool now = CanWrite(folder);
                open[folder] = now;
                return now;
            }
        }

        internal static void Forget() { lock (open) open.Clear(); }

        // One Windows user's data folder made and opened to them alone: Modify for them, full control for SYSTEM and
        // Administrators, nothing inherited, so other Windows users can't read it. Run as administrator by the setup's copy
        // that lays her files and by the start that asks for it.
        internal static void Grant(string install, string sid, string user)
        {
            string data = Of(install, user);
            Directory.CreateDirectory(data);
            if (string.IsNullOrEmpty(sid)) return;
            const InheritanceFlags all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            DirectorySecurity rules = new DirectorySecurity();
            rules.SetAccessRuleProtection(true, false);
            rules.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
            rules.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
            rules.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid), FileSystemRights.Modify | FileSystemRights.Synchronize, all, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(data, rules);
        }

        internal static string Me()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return me.User == null ? "" : me.User.Value;
        }

        // Windows asks them for administrator once; turned down, she keeps her old folder this run and asks again next start.
        private static bool RightsAsAdmin(string install, string sid, string user)
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                using (Process granting = Process.Start(new ProcessStartInfo(exe, "--data-rights \"" + install.TrimEnd('\\') + "\" " + sid + " \"" + user + "\"") { Verb = "runas", UseShellExecute = true }))
                {
                    granting.WaitForExit();
                    return granting.ExitCode == 0;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        // An installed copy starting: data opened to this Windows user if shut, then an old %LOCALAPPDATA% folder moved in
        // once (copied, checked, removed). Says what went wrong, for her log, or null.
        internal static string Settle(string local, string own)
        {
            if (Packaged.Is || string.IsNullOrEmpty(own)) return null;
            string install = own.TrimEnd('\\');
            if (Packaged.Ours(install) || !NeonSetup.Program.Marked(install)) return null;
            string data = Of(install), old = Path.Combine(local, Old);
            if (!Open(data))
            {
                if (!AskRights(install, Me(), MyName())) return "data folder not open to this Windows user; " + old + " kept this run";
                Forget();
                if (!Open(data)) return "data folder still not open after asking";
            }
            if (!Directory.Exists(old) || Packaged.Ours(data)) return null;
            return Move(old, data) ? null : "couldn't move " + old + "; kept it this run";
        }

        // Every file copied and its size checked before the old folder goes; any failure takes the copy back out.
        internal static bool Move(string from, string into)
        {
            List<string> laid = new List<string>();
            try
            {
                foreach (string folder in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
                    Directory.CreateDirectory(Path.Combine(into, folder.Substring(from.TrimEnd('\\').Length + 1)));
                foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    string to = Path.Combine(into, file.Substring(from.TrimEnd('\\').Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (File.Exists(to)) continue;
                    File.Copy(file, to);
                    laid.Add(to);
                    if (new FileInfo(to).Length != new FileInfo(file).Length) throw new IOException("A copy came out short: " + to);
                }
            }
            catch (Exception caughtOne)
            {
                Brain.Caught(caughtOne);
                foreach (string one in laid) try { File.Delete(one); } catch (Exception) { }
                return false;
            }
            try { Directory.Delete(from, true); }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return true;
        }
    }
}
