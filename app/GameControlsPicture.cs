#if CHECKS && !CROSS
using System;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        private static void BlueprintPicture(Form desk, string path, string name = null)
        {
            desk.Refresh();
            using (Bitmap shot = new Bitmap(desk.Width, desk.Height))
            {
                desk.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                if (name != null) path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), name);
                shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Exercise the real editor with an in-memory example. Keep the older optional
        // hit-key mockup separate from the current Game controls window.
        internal void GameControlsPicture(string name, string path, bool rows)
        {
            if (!rows)
            {
                using (var desk = new GameBlueprints(name, true))
                {
                    desk.Show(this);
                    desk.ActiveControl = null;
                    BlueprintPicture(desk, path);
                    desk.CheckDraft();
                    BlueprintPicture(desk, path, "game-blueprints.png");
                    desk.CheckPalette();
                    BlueprintPicture(desk, path, "game-blueprints-colour.png");
                    desk.CheckImage(System.IO.Path.GetDirectoryName(path),
                        form => BlueprintPicture(form, path, "game-blueprints-image.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-visual-trial.png"));
                    desk.CheckVisit();
                    BlueprintPicture(desk, path, "game-blueprints-visit.png");
                    desk.CheckVisitResult();
                    BlueprintPicture(desk, path, "game-blueprints-result.png");
                    desk.CheckExample(form => BlueprintPicture(form, path, "game-blueprints-example.png"));
                    BlueprintPicture(desk, path, "game-blueprints-lesson.png");
                    int resultView = 0;
                    desk.CheckResults(form => {
                        string[] views = { "game-blueprints-results.png", "game-blueprints-results-side.png",
                            "game-blueprints-earlier.png" };
                        BlueprintPicture(form, path, views[resultView++]);
                    });
                    desk.CheckResults(form => BlueprintPicture(form, path, "game-blueprints-practice.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-long-practice.png"));
                    desk.CheckVersions(System.IO.Path.GetDirectoryName(path), form => BlueprintPicture(form, path, "game-blueprints-versions.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-comparison.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-screens.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-contrast.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-trial-details.png"));
                    desk.CheckLists(form => BlueprintPicture(form, path, "game-blueprints-lists.png"));
                    desk.CheckOlderLists(form => BlueprintPicture(form, path, "game-blueprints-history.png"));
                    desk.CheckGameInfo(form => BlueprintPicture(form, path, "game-blueprints-info.png"));
                    desk.CheckGamePages(System.IO.Path.GetDirectoryName(path),
                        form => BlueprintPicture(form, path, "game-blueprints-controls.png"),
                        form => BlueprintPicture(form, path, "game-blueprints-goals.png"));
                    desk.CheckSiteLabels(System.IO.Path.GetDirectoryName(path));
                    BlueprintPicture(desk, path, "game-blueprints-sites.png");
                    desk.CheckStateDraft(checkbox: true);
                    BlueprintPicture(desk, path, "game-blueprints-checkbox.png");
                    desk.CheckStateDraft();
                    BlueprintPicture(desk, path, "game-blueprints-states.png");
                    desk.CheckStateDraft(true);
                    BlueprintPicture(desk, path, "game-blueprints-groups.png");
                    desk.CheckStateDraft(true, true);
                    BlueprintPicture(desk, path, "game-blueprints-panel.png");
                    desk.CheckRecovery(System.IO.Path.GetDirectoryName(path),
                        delegate { BlueprintPicture(desk, path, "game-blueprints-recovery.png"); });
                    desk.Close();
                }
            }
            else
            using (Form dialog = new FramedWindow())
            {
                dialog.Text = "Game controls";
                dialog.AutoScaleMode = AutoScaleMode.Dpi;
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(Left + 48, Top + 48);
                dialog.ShowInTaskbar = false;
                dialog.MaximizeBox = dialog.MinimizeBox = false;
                dialog.BackColor = Ground;
                dialog.ForeColor = White;
                dialog.Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                int down = rows ? 112 : 0;
                dialog.ClientSize = new Size(480, 172 + down);
                Label label = new Label { Text = "Game name", Bounds = new Rectangle(16, 16, 448, 20) };
                ComboBox game = new ComboBox { Bounds = new Rectangle(16, 42, 448, 24), DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = White };
                game.Items.Add(name);
                game.Text = name;
                Label note = new Label { Text = "She reads these controls before each game job.", Bounds = new Rectangle(16, 78, 448, 30), ForeColor = Faint };
                Button edit = DialogButton("Edit controls", 16, 122 + down, 128, Cyan);
                Button add = DialogButton("Add app", 152, 122 + down, 100, Cyan);
                Button close = DialogButton("Close", 364, 122 + down, 100, Edge);
                dialog.Controls.AddRange(new Control[] { label, game, note, edit, add, close });
                if (rows)
                {
                    Func<string, int, Label> named = (text, y) => new Label { Text = text, Bounds = new Rectangle(16, y + 3, 128, 20) };
                    Func<int, string[], ComboBox> choice = (y, items) =>
                    {
                        ComboBox box = new ComboBox { Bounds = new Rectangle(152, y, 312, 24), DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = White };
                        box.Items.AddRange(items);
                        box.SelectedIndex = 0;
                        return box;
                    };
                    CheckBox enter = new CheckBox { Text = "", Bounds = new Rectangle(152, 186, 24, 24), FlatStyle = FlatStyle.Flat, BackColor = Ground, ForeColor = White, Checked = false };
                    dialog.Controls.AddRange(new Control[]
                    {
                        named("Hits", 114), choice(114, new[] { "Left mouse", "Right mouse", "Middle mouse" }),
                        named("Aim", 150), choice(150, new[] { "Middle", "Where the mouse is" }),
                        named("Enter", 186), enter,
                    });
                }
                dialog.Show(this);
                dialog.Refresh();
                System.Diagnostics.Stopwatch drawn = System.Diagnostics.Stopwatch.StartNew();
                while (drawn.ElapsedMilliseconds < 600) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                using (Bitmap shot = new Bitmap(dialog.Width, dialog.Height))
                {
                    dialog.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                dialog.Close();
            }
            if (rows) return;
            string folder = System.IO.Path.GetDirectoryName(path);
            using (var note = new NoteWindow(new WrittenNote(System.IO.Path.Combine(folder,"frame-test.md"),"",new object()),"Game controls"))
            {
                note.Show(this);
                note.Size += new Size(80,40);
                note.Draft = "Temporary draft";
                note.CheckCaption("Close");
                if (note.IsDisposed || note.Status != "Save your changes, or press Discard.")
                    throw new Exception("The frame bypassed the note close guard");
                foreach (Control field in note.Controls)
                    if (!note.ClientRectangle.Contains(field.Bounds)) throw new Exception("Note control outside resized window");
                using (var image = new Bitmap(note.Width,note.Height))
                {
                    note.DrawToBitmap(image,note.ClientRectangle);
                    image.Save(System.IO.Path.Combine(folder,"frame-note.png"));
                }
                note.Draft = "";
                note.Close();
            }
        }
    }
}
#endif
