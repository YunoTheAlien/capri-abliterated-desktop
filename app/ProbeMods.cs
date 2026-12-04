using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
#if CHECKS
    internal sealed partial class Companion
    {
        [DllImport("user32.dll", EntryPoint = "PrintWindow")] private static extern bool ProbePrint(IntPtr window, IntPtr dc, uint flags);
        [DllImport("user32.dll", EntryPoint = "EnumWindows")] private static extern bool ProbeEnum(ProbeEach each, IntPtr extra);
        private delegate bool ProbeEach(IntPtr window, IntPtr extra);
        [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")] private static extern uint ProbeOwner(IntPtr window, out uint process);
        [DllImport("user32.dll", EntryPoint = "IsWindowVisible")] private static extern bool ProbeVisible(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "SetWindowPos")] private static extern bool ProbeMove(IntPtr window, IntPtr after, int x, int y, int wide, int high, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowRect")] private static extern bool ProbeRect(IntPtr window, out ProbeBox box);
        [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)] private static extern int ProbeText(IntPtr window, StringBuilder text, int most);
        private struct ProbeBox { public int Left, Top, Right, Bottom; }

        // Each mod in CAPRI_MOD_PROBE's list imported alone: what it says, whether it runs, its options, its windows and her
        // frame, into mod-probe/. Only code mods named in CAPRI_MOD_PROBE_RUN run.
        private void ProbeModLooks(List<string> checks, string output)
        {
            string list = Environment.GetEnvironmentVariable("CAPRI_MOD_PROBE");
            if (string.IsNullOrEmpty(list) || !File.Exists(list)) { checks.Add("SKIP mod probe: CAPRI_MOD_PROBE names no list"); return; }
            HashSet<string> allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string runList = Environment.GetEnvironmentVariable("CAPRI_MOD_PROBE_RUN");
            if (!string.IsNullOrEmpty(runList) && File.Exists(runList)) foreach (string one in File.ReadAllLines(runList)) if (one.Trim().Length > 0) allowed.Add(one.Trim());
            string into = Path.Combine(output, "mod-probe");
            Directory.CreateDirectory(into);
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            Rectangle screens = SystemInformation.VirtualScreen;
            anchor = new Point(screens.Right + 400, screens.Top + 40);
            Location = anchor;
            ProbePump(300);
            List<string> summary = new List<string>();
            int number = 0;
            try
            {
                foreach (string line in File.ReadAllLines(list))
                {
                    string file = line.Trim();
                    if (file.Length == 0 || !File.Exists(file)) continue;
                    number++;
                    string name = Path.GetFileNameWithoutExtension(file);
                    string folder = Path.Combine(into, number.ToString("000") + "-" + name);
                    // A run picked up again after a mod hung: what has its facts is done, the hung one included.
                    if (File.Exists(Path.Combine(folder, "facts.txt"))) { summary.Add(number.ToString("000") + " " + name + ": " + string.Join(" | ", ProbeFacts(folder))); continue; }
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(into, "now.txt"), folder);
                    List<string> facts = new List<string> { "file " + file };
                    try { ProbeOne(file, name, folder, facts, allowed); }
                    catch (Exception error) { facts.Add("THREW " + error.GetType().Name + ": " + error.Message); }
                    File.WriteAllLines(Path.Combine(folder, "facts.txt"), facts.ToArray());
                    summary.Add(number.ToString("000") + " " + name + ": " + string.Join(" | ", facts.GetRange(1, Math.Min(4, facts.Count - 1)).ToArray()));
                }
            }
            finally { mainframe.ModAsk = askWas; }
            File.WriteAllLines(Path.Combine(into, "summary.txt"), summary.ToArray());
            checks.Add("PASS mod probe: " + number + " mods, pictures and facts in mod-probe/");
        }

        private static string[] ProbeFacts(string folder)
        {
            List<string> lines = new List<string>(File.ReadAllLines(Path.Combine(folder, "facts.txt")));
            if (lines.Count > 0) lines.RemoveAt(0);
            return lines.GetRange(0, Math.Min(4, lines.Count)).ToArray();
        }

        private void ProbeOne(string file, string name, string folder, List<string> facts, HashSet<string> allowed)
        {
            Mods mods = ModList;
            foreach (Mod old in mods.All.ToArray()) mods.Remove(old);
            ProbePump(800);
            HashSet<IntPtr> before = new HashSet<IntPtr>(ProbeWindows());
            List<Form> formsBefore = new List<Form>();
            foreach (Form open in Application.OpenForms) formsBefore.Add(open);
            string asked = null;
            mainframe.ModAsk = delegate(ModFile read, string hash)
            {
                asked = (read == null ? name : read.Id) + (read != null && allowed.Contains(read.Id) ? ": run" : ": turned down");
                return read != null && (allowed.Contains(read.Id) || allowed.Contains(name));
            };
            bool imported = mainframe.ImportMod(file);
            ProbeAway(Handle);
            facts.Add("imported " + imported + ": " + mainframe.ModStatusText);
            if (asked != null) facts.Add("asked " + asked);
            Mod mod = mods.All.Count > 0 ? mods.All[mods.All.Count - 1] : null;
            if (mod == null) { facts.Add("nothing installed"); ProbeCloseNew(before, formsBefore); return; }
            string id = mod.File.Id;
            facts.Add("id " + id + ", kind " + (mod.Code ? "code" : mod.Skin ? "skin" : mod.Skill ? "skill" : "settings") + ", on " + mod.On + ", version " + mod.File.Version);
            if (mod.Code)
            {
                DateTime until = DateTime.UtcNow.AddSeconds(25);
                while (!ModRunningNow(id) && DateTime.UtcNow < until) ProbePump(250);
                facts.Add("running " + ModRunningNow(id));
            }
            ProbePump(3000);
            drawnClip = null;
            RenderFrame();
            if (frame != null) frame.Save(Path.Combine(folder, "her.png"), ImageFormat.Png);
            // The Mainframe, front and Mods, wherever it is: pictured from its own window.
            bool shownWas = mainframe.Visible;
            FormWindowState stateWas = mainframe.WindowState;
            if (!shownWas) mainframe.Show();
            mainframe.WindowState = FormWindowState.Normal;
            ProbeAway(mainframe.Handle);
            ProbePump(400);
            facts.Add("mainframe " + mainframe.Width + "x" + mainframe.Height);
            mainframe.ShowMods(false);
            ProbePump(600);
            ProbeSave(mainframe.Handle, Path.Combine(folder, "mainframe.png"), mainframe);
            mainframe.ShowMods(true);
            ProbePump(600);
            ProbeSave(mainframe.Handle, Path.Combine(folder, "mods-page.png"), mainframe);
            if (HasModOptions(id))
            {
                // Her own options sheet for it, opened as a click on its cog opens it.
                MethodInfo shown = typeof(Mainframe).GetMethod("ShownMod", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo open = typeof(Mainframe).GetMethod("OpenModOptions", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(int) }, null);
                bool opened = false;
                for (int row = 0; row < 40 && shown != null && open != null && !opened; row++)
                {
                    Mod at = shown.Invoke(mainframe, new object[] { row }) as Mod;
                    if (at != null && at.File.Id == id) { open.Invoke(mainframe, new object[] { row }); opened = true; }
                }
                facts.Add("options " + (opened ? "opened" : "not opened"));
                ProbePump(1200);
            }
            int k = 0;
            foreach (IntPtr window in ProbeWindows())
            {
                if (before.Contains(window) || window == mainframe.Handle || window == Handle) continue;
                StringBuilder title = new StringBuilder(256);
                ProbeText(window, title, 256);
                ProbeBox box;
                ProbeRect(window, out box);
                k++;
                string label = title.ToString();
                facts.Add("window " + k + " \"" + label + "\" " + (box.Right - box.Left) + "x" + (box.Bottom - box.Top));
                Form form = null;
                foreach (Form one in Application.OpenForms) if (one.Handle == window) form = one;
                ProbeAway(window);
                ProbePump(300);
                ProbeSave(window, Path.Combine(folder, "window-" + k + ".png"), form);
            }
            mods.Remove(mod);
            ProbePump(800);
            ProbeCloseNew(before, formsBefore);
            mainframe.ShowMods(false);
            mainframe.WindowState = stateWas;
            if (!shownWas) mainframe.Hide();
        }

        private void ProbeCloseNew(HashSet<IntPtr> before, List<Form> formsBefore)
        {
            List<Form> extra = new List<Form>();
            foreach (Form open in Application.OpenForms) if (!formsBefore.Contains(open)) extra.Add(open);
            foreach (Form one in extra) { try { one.Close(); } catch (Exception) { } }
            ProbePump(400);
        }

        // Past the right of every screen, so the run doesn't cover theirs; its own picture is the same there.
        private static void ProbeAway(IntPtr window)
        {
            Rectangle all = SystemInformation.VirtualScreen;
            ProbeMove(window, IntPtr.Zero, all.Right + 400, all.Top + 40, 0, 0, 0x0001 | 0x0004 | 0x0010);
        }

        // Pumps her messages, moving any window of hers that has come onto a screen back off it.
        private static void ProbePump(int milliseconds)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds), next = DateTime.MinValue;
            Rectangle all = SystemInformation.VirtualScreen;
            while (DateTime.UtcNow < until)
            {
                Application.DoEvents();
                if (DateTime.UtcNow >= next)
                {
                    next = DateTime.UtcNow.AddMilliseconds(100);
                    foreach (IntPtr window in ProbeWindows())
                    {
                        ProbeBox box;
                        if (ProbeRect(window, out box) && all.IntersectsWith(Rectangle.FromLTRB(box.Left, box.Top, box.Right, box.Bottom))) ProbeAway(window);
                    }
                }
                System.Threading.Thread.Sleep(15);
            }
        }

        private static List<IntPtr> ProbeWindows()
        {
            List<IntPtr> found = new List<IntPtr>();
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            ProbeEnum(delegate(IntPtr window, IntPtr extra)
            {
                uint process;
                ProbeOwner(window, out process);
                if (process == me && ProbeVisible(window)) found.Add(window);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // A window's own picture, through PrintWindow, or the form drawing itself where that comes back empty.
        private static void ProbeSave(IntPtr window, string file, Control form)
        {
            ProbeBox box;
            if (!ProbeRect(window, out box)) return;
            int wide = box.Right - box.Left, high = box.Bottom - box.Top;
            if (wide <= 0 || high <= 0 || wide > 8000 || high > 8000) return;
            using (Bitmap picture = new Bitmap(wide, high, PixelFormat.Format32bppArgb))
            {
                bool drawn;
                using (Graphics paper = Graphics.FromImage(picture))
                {
                    IntPtr dc = paper.GetHdc();
                    try { drawn = ProbePrint(window, dc, 2); }
                    finally { paper.ReleaseHdc(dc); }
                }
                if ((!drawn || ProbeEmpty(picture)) && form != null)
                {
                    try { form.DrawToBitmap(picture, new Rectangle(0, 0, Math.Min(wide, form.Width), Math.Min(high, form.Height))); } catch (Exception) { }
                }
                picture.Save(file, ImageFormat.Png);
            }
        }

        private static bool ProbeEmpty(Bitmap picture)
        {
            for (int y = 0; y < picture.Height; y += 7)
                for (int x = 0; x < picture.Width; x += 7)
                {
                    Color c = picture.GetPixel(x, y);
                    if (c.A > 0 && (c.R > 8 || c.G > 8 || c.B > 8)) return false;
                }
            return true;
        }
    }
#endif
}
