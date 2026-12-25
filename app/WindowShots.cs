#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Every window of hers opened in turn and pictured, with any control that runs past its window's edge listed: the GUI
    // sweep looks at them one picture at a time.
    internal sealed partial class Mainframe
    {
        internal int WindowShots(string folder, List<string> notes)
        {
            KeyValuePair<string, Action>[] openers =
            {
                new KeyValuePair<string, Action>("Toggles", OpenToggles),
                new KeyValuePair<string, Action>("Pranks", OpenPranks),
                new KeyValuePair<string, Action>("Provider", OpenProvider),
                new KeyValuePair<string, Action>("Thinking", OpenThinkingExtra),
                new KeyValuePair<string, Action>("Anchors", OpenAnchors),
                new KeyValuePair<string, Action>("Budget", OpenBudget),
                new KeyValuePair<string, Action>("Colours", OpenColours),
                new KeyValuePair<string, Action>("Conflicts", OpenConflicts),
                new KeyValuePair<string, Action>("Gifs", OpenGifs),
                new KeyValuePair<string, Action>("Growth", OpenGrowth),
                new KeyValuePair<string, Action>("Learn", OpenLearn),
                new KeyValuePair<string, Action>("Log", OpenLog),
                new KeyValuePair<string, Action>("Mail", OpenMailSetup),
                new KeyValuePair<string, Action>("Memory", OpenMemory),
                new KeyValuePair<string, Action>("ModHelper", OpenModHelper),
                new KeyValuePair<string, Action>("Personality", OpenPersonalitySettings),
                new KeyValuePair<string, Action>("Wearables", OpenWearables),
                new KeyValuePair<string, Action>("Remote", OpenRemote),
                new KeyValuePair<string, Action>("Resources", ToggleResources),
                new KeyValuePair<string, Action>("Mods", delegate { MakeMods(); browser.Show(this); }),
            };
            int pictures = 0;
            foreach (KeyValuePair<string, Action> one in openers)
            {
                HashSet<Form> before = new HashSet<Form>();
                foreach (Form open in Application.OpenForms) if (open.Visible) before.Add(open);
                try { one.Value(); }
                catch (Exception error) { notes.Add(one.Key + ": opening threw " + error.GetType().Name + ": " + error.Message); continue; }
                for (int i = 0; i < 8; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                List<Form> opened = new List<Form>();
                foreach (Form open in Application.OpenForms) if (open.Visible && !before.Contains(open) && open != this) opened.Add(open);
                if (opened.Count == 0) notes.Add(one.Key + ": no new window");
                foreach (Form open in opened)
                {
                    string name = one.Key + (opened.Count > 1 ? "-" + open.GetType().Name : "");
                    using (Bitmap shot = new Bitmap(Math.Max(1, open.Width), Math.Max(1, open.Height)))
                    {
                        open.DrawToBitmap(shot, new Rectangle(Point.Empty, open.Size));
                        shot.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        pictures++;
                    }
                    Past(open, open, name, notes);
                    notes.Add(name + ": " + open.GetType().Name + " " + open.ClientSize + " \"" + open.Text + "\"");
                }
                foreach (Form open in opened) try { open.Hide(); } catch (Exception error) { notes.Add(one.Key + ": hiding threw " + error.Message); }
            }
            return pictures;
        }

        // Each visible control that reaches past its window's client edge.
        private static void Past(Form window, Control within, string name, List<string> notes)
        {
            foreach (Control one in within.Controls)
            {
                if (!one.Visible) continue;
                Rectangle at = window.RectangleToClient(one.RectangleToScreen(one.ClientRectangle));
                if (at.Right > window.ClientSize.Width + 1 || at.Bottom > window.ClientSize.Height + 1 || at.Left < -1)
                    if (within == window || within is Form) notes.Add(name + ": past the edge: " + one.GetType().Name + " \"" + (one.Text ?? "") + "\" " + at);
                if (!(one is ScrollPanel)) Past(window, one, name, notes);
            }
        }
    }

    internal sealed partial class Companion
    {
        private void SmokeWindowShots(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "windows");
            Directory.CreateDirectory(folder);
            List<string> notes = new List<string>();
            bool shownWas = mainframe.Visible;
            int pictures = 0;
            try
            {
                mainframe.Restore();
                pictures = mainframe.WindowShots(folder, notes);
            }
            finally { if (!shownWas && mainframe.Visible) mainframe.Hide(); }
            File.WriteAllLines(Path.Combine(folder, "notes.txt"), notes.ToArray());
            checks.Add("PASS window shots: " + pictures + " pictures in " + folder);
        }
    }
}
#endif
