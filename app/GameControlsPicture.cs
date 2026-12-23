#if CHECKS && !CROSS
using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        // GAMES > Controls as it is, or with a game's hit keys, aim point and Enter added in its own look. Nothing is saved
        // or wired; it is pictured from the window itself and closed.
        internal void GameControlsPicture(string name, string path, bool rows)
        {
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
                game.Items.AddRange(GameNotes.Trained().ToArray());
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
