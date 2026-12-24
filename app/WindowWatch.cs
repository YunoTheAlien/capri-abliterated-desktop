using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    // One of her windows sized to almost nothing while up (seen on a tester's PC: the Mainframe and her mini player at
    // 2 by 2): said once with what did it, from inside the resize, and put back to its own size.
    internal static class SizeTrap
    {
        private static readonly HashSet<string> said = new HashSet<string>();
        private const int Least = 40;
        // Asked when a mod's code is on the resize's stack: the mod's id and the window.
        internal static Action<string, string> ModShrank;

        internal static void Check(Form window, string name, Action regrow)
        {
            if (window.IsDisposed || !window.Visible || window.WindowState != FormWindowState.Normal || (window.Width >= Least && window.Height >= Least)) return;
            System.Diagnostics.StackTrace trace = new System.Diagnostics.StackTrace(1, false);
            string mod = ModGuard.In(trace);
            if (said.Add(name + "|" + mod))
            {
                List<string> frames = new List<string>();
                foreach (System.Diagnostics.StackFrame frame in trace.GetFrames() ?? new System.Diagnostics.StackFrame[0])
                {
                    System.Reflection.MethodBase method = frame.GetMethod();
                    if (method != null && frames.Count < 14) frames.Add((method.DeclaringType == null ? "" : method.DeclaringType.Name + ".") + method.Name);
                }
                Brain.Log("frames", -1, name + " was sized to " + window.Bounds + " while up, " + (mod != null ? "by the mod " + mod : "by no mod") + " (" + string.Join(" < ", frames.ToArray()) + "); put back to its own size.");
                Action<string, string> ask = ModShrank;
                if (mod != null && ask != null) ask(mod, name);
            }
            try { window.BeginInvoke(regrow); }
            catch (InvalidOperationException) { }
        }
    }

    // D-008: the Mainframe and her mini player, watched with her body: one left on another of Windows' desktops, on no screen,
    // or cut to nothing while it is up is said once in her log and brought back to her.
    internal sealed partial class Companion
    {
        [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IVirtualDesktopManager
        {
            [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr window, out bool onCurrent);
            [PreserveSig] int GetWindowDesktopId(IntPtr window, out Guid desktop);
            [PreserveSig] int MoveWindowToDesktop(IntPtr window, ref Guid desktop);
        }

        private static IVirtualDesktopManager desktops;
        private static bool desktopsTried;
        private readonly HashSet<string> windowMissSaid = new HashSet<string>();

        // Windows' desktops, where this Windows has them; null where it doesn't.
        private static IVirtualDesktopManager Desktops()
        {
            if (desktopsTried) return desktops;
            desktopsTried = true;
            try { desktops = (IVirtualDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a"))); }
            catch (Exception) { desktops = null; }
            return desktops;
        }

        // A mod that shrank one of her windows: asked once a run whether to switch it off.
        private void AskOffForShrink(string modId, string window)
        {
            Post(delegate
            {
                Mod mod = ModList.All.Find(each => each.File.Id == modId);
                if (mod == null || !mod.On) return;
                string named = mod.File.Name ?? modId;
                if (!Question.Ask(mainframe != null && mainframe.Visible ? (IWin32Window)mainframe : this, named + " shrank " + window.ToLowerInvariant() + " to almost nothing, so it seemed to vanish. Switch the mod off?", "DesktopNeon", "Switch it off", "Keep it")) return;
                ModList.SwitchOff(mod, "it shrank " + window.ToLowerInvariant() + " to almost nothing");
                if (mainframe != null) mainframe.ModsChanged();
            });
        }

        private void WindowWatch()
        {
            if (SizeTrap.ModShrank == null) SizeTrap.ModShrank = AskOffForShrink;
            if (quitting || IsDisposed || !IsHandleCreated || hidden) return;
            Watched(mainframe, "the Mainframe", mainframe.WindowState == FormWindowState.Normal);
            Watched(player, "her mini player", true);
        }

        // What was wrong with it, or null; put right as it is found.
        private string Watched(Form window, string name, bool placed)
        {
            if (window == null || window.IsDisposed || !window.IsHandleCreated || !window.Visible || window.WindowState == FormWindowState.Minimized) return null;
            string wrong = null;
            IVirtualDesktopManager manager = Desktops();
            if (manager != null)
            {
                bool theirs, hers;
                Guid desktop;
                if (manager.IsWindowOnCurrentVirtualDesktop(window.Handle, out theirs) == 0 && !theirs
                    && manager.IsWindowOnCurrentVirtualDesktop(Handle, out hers) == 0 && hers
                    && manager.GetWindowDesktopId(Handle, out desktop) == 0 && desktop != Guid.Empty)
                {
                    wrong = "on another of Windows' desktops";
                    manager.MoveWindowToDesktop(window.Handle, ref desktop);
                }
            }
            if (wrong == null && placed)
            {
                bool seen = false;
                foreach (Screen one in Screen.AllScreens) if (one.WorkingArea.IntersectsWith(window.Bounds)) { seen = true; break; }
                if (!seen)
                {
                    wrong = "off every screen at " + window.Bounds;
                    Rectangle area = Screen.FromRectangle(BodyOnScreen(anchor, Body)).WorkingArea;
                    window.Location = new Point(area.Left + Math.Max(0, (area.Width - window.Width) / 2), area.Top + Math.Max(0, (area.Height - window.Height) / 2));
                }
            }
            if (wrong == null && window.Region != null)
                using (Graphics measure = window.CreateGraphics())
                    if (window.Region.IsEmpty(measure)) wrong = "cut to nothing";
            if (wrong != null && windowMissSaid.Add(name + wrong))
                Brain.Log("frames", -1, Capitalised(name) + " was " + wrong + " while up, so it was brought back to her; she is at " + Location + ".");
            return wrong;
        }

        private static string Capitalised(string text) { return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1); }
    }
}
