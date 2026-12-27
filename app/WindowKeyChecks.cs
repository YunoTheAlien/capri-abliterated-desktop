#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Title lines by the close key, Personality's page keys, Mic mode, You's file keys, Listen for's hint and the Brain
    // page's note, with pictures in window-keys/.
    internal sealed partial class Mainframe
    {
        internal void CheckWindowKeys(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "window-keys");
            Directory.CreateDirectory(folder);
            List<string> wrong = new List<string>();
            KeyValuePair<string, Action>[] openers =
            {
                new KeyValuePair<string, Action>("Memory", OpenMemory),
                new KeyValuePair<string, Action>("Gifs", OpenGifs),
                new KeyValuePair<string, Action>("Log", OpenLog),
                new KeyValuePair<string, Action>("Growth", OpenGrowth),
                new KeyValuePair<string, Action>("Personality", OpenPersonalitySettings),
                new KeyValuePair<string, Action>("Colours", OpenColours),
                new KeyValuePair<string, Action>("Wearables", OpenWearables),
                new KeyValuePair<string, Action>("Anchors", OpenAnchors),
                new KeyValuePair<string, Action>("Learn", OpenLearn),
                new KeyValuePair<string, Action>("ModHelper", OpenModHelper),
                new KeyValuePair<string, Action>("Conflicts", OpenConflicts),
                new KeyValuePair<string, Action>("Budget", OpenBudget),
                new KeyValuePair<string, Action>("Remote", OpenRemote),
                new KeyValuePair<string, Action>("Provider", OpenProvider),
                new KeyValuePair<string, Action>("Thinking", OpenThinkingExtra),
            };
            int lined = 0;
            foreach (KeyValuePair<string, Action> one in openers)
            {
                HashSet<Form> before = new HashSet<Form>();
                foreach (Form open in Application.OpenForms) if (open.Visible) before.Add(open);
                one.Value();
                for (int i = 0; i < 8; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                List<Form> opened = new List<Form>();
                foreach (Form open in Application.OpenForms) if (open.Visible && !before.Contains(open) && open != this) opened.Add(open);
                if (opened.Count == 0) wrong.Add(one.Key + ": no window opened");
                foreach (Form open in opened)
                {
                    string problem = TitleKeysEven(open) ?? BandsOffWalls(open);
                    if (problem != null) wrong.Add(one.Key + ": " + problem);
                    else lined++;
                    PersonalitySheet people = open as PersonalitySheet;
                    if (people != null) { string keys = people.PageKeysRight(); if (keys != null) wrong.Add("Personality: " + keys); }
                    using (Bitmap shot = new Bitmap(Math.Max(1, open.Width), Math.Max(1, open.Height)))
                    {
                        open.DrawToBitmap(shot, new Rectangle(Point.Empty, open.Size));
                        shot.Save(Path.Combine(folder, one.Key + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                foreach (Form open in opened) open.Close();
            }
            bool pagedWas = paged, panelsWas = PanelsView;
            string personalityWas = personalityKey.Text;
            try
            {
                Restore();
                PanelsView = false;
                ShowSettings(true);
                PickGroupNamed("Keys");
                if (ShowsInGroup(micModeKey)) wrong.Add("Mic mode shows in Keys");
                PickGroupNamed("Voice");
                if (!ShowsInGroup(micModeKey)) wrong.Add("Mic mode is gone from Voice");
                if (!string.IsNullOrEmpty(listenNeon.Hint)) wrong.Add("Listen for still has a hint beside it: " + listenNeon.Hint);
                personalityKey.Text = "Your personality";
                PickGroupNamed("You");
                Application.DoEvents();
                foreach (Control key in new Control[] { personalityKey, notesKey, filesKey })
                    if (!ShowsInGroup(key)) wrong.Add("You lost " + key.Text + " once her personality is theirs");
                Shoot(folder, "Settings-You-YourPersonality");
                PickGroupNamed("Keys");
                Application.DoEvents();
                Shoot(folder, "Settings-Keys");
            }
            finally
            {
                personalityKey.Text = personalityWas;
                PanelsView = panelsWas;
                ShowSettings(pagedWas);
            }
            string noteWas = brainNote.Text;
            bool setupWas = setuped;
            try
            {
                Restore();
                ShowSetupPage(true);
                Application.DoEvents();
                brainNote.Text = Brain.NoCredits;
                Application.DoEvents();
                if (brainNote.Height < Scaled(24)) wrong.Add("the no credits note did not wrap, so the check proves nothing: " + brainNote.Bounds);
                if (models.Visible && models.Top < brainNote.Bottom) wrong.Add("the Brain page's model list " + models.Bounds + " sits under its note " + brainNote.Bounds);
                Shoot(folder, "Brain-NoCredits");
            }
            finally
            {
                brainNote.Text = noteWas;
                ShowSetupPage(setupWas);
            }
            File.WriteAllLines(Path.Combine(folder, "wrong.txt"), wrong.ToArray());
            if (wrong.Count > 0) throw new Exception("Window keys: " + string.Join(" | ", wrong.ToArray()));
            checks.Add("PASS window keys: " + lined + " windows' title keys end next to their minimise or close key, evenly apart; Personality settings' Hear her, Defaults and Default all end on its box's edge; Mic mode in Voice, not Keys; no hint beside Listen for; You keeps Her personality, MD editor and Her folder once it reads Your personality; the Brain page's model list moves under a two-line note");
        }

        private void Shoot(string folder, string name)
        {
            using (Bitmap shot = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
            {
                DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                shot.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Null when a window's title keys end one gap left of its leftmost minimise or close key and sit one gap apart.
        private static string TitleKeysEven(Form window)
        {
            Key shut = null;
            foreach (Control one in window.Controls) { Key key = one as Key; if (key != null && key.Glyph == 2 && (shut == null || key.Left > shut.Left)) shut = key; }
            if (shut == null) return null;
            int edge = shut.Left;
            List<Key> line = new List<Key>();
            foreach (Control one in window.Controls)
            {
                Key key = one as Key;
                if (one == shut || !one.Visible || one.Bottom <= shut.Top || one.Top >= shut.Bottom) continue;
                if (key == null) continue;
                if (key.Glyph != 0) edge = Math.Min(edge, key.Left);
                else line.Add(key);
            }
            int middle = shut.Top + shut.Height / 2;
            foreach (Control one in window.Controls)
            {
                Head title = one as Head;
                int inkTop, inkBottom;
                if (title == null || title.Span != 0 || title.Left > window.ClientSize.Width / 2 || title.Top > shut.Bottom || !Ink(title, out inkTop, out inkBottom)) continue;
                if (Math.Abs(title.Top + (inkTop + inkBottom + 1) / 2 - middle) > 1) return "its title " + title.Shown + " is not on the close key's line";
            }
            if (line.Count == 0) return null;
            line.Sort(delegate(Key a, Key b) { return a.Left.CompareTo(b.Left); });
            int gap = edge - line[line.Count - 1].Right;
            if (gap < 1 || gap > Math.Max(12, shut.Width / 2)) return "its last title key ends " + gap + " px from the close key";
            foreach (Key key in line) if (Math.Abs(key.Top + key.Height / 2 - middle) > 1) return key.Text + " is not on the close key's line";
            for (int i = 1; i < line.Count; i++)
                if (Math.Abs(line[i].Left - line[i - 1].Right - gap) > 1) return line[i - 1].Text + " and " + line[i].Text + " are " + (line[i].Left - line[i - 1].Right) + " px apart, not " + gap;
            return null;
        }

        // Null when every section band keeps the Mainframe's gap from both walls.
        private static string BandsOffWalls(Form window)
        {
            float s = ScaleOf(window), rail = Armour.Inside * s;
            foreach (Control one in window.Controls)
            {
                Head head = one as Head;
                if (head == null || head.Span <= 0 || head.Plateless || !head.Visible) continue;
                RectangleF band = head.Band(s);
                if (band.Left < rail - 1 || band.Right > window.ClientSize.Width - rail + 1) return "its band " + head.Shown + " " + band + " reaches the wall";
            }
            return null;
        }
    }
}
#endif
