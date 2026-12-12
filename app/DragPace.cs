using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    // The mouse bog fix for every window of hers dragged by the mouse: Windows moved it on every mouse step, faster than
    // the screen shows, so moves queued behind her work and held the mouse. Each now waits a frame and goes under the mouse.
    internal sealed class DragPace
    {
        private readonly Form form;
        private Point grabbed;
        private bool dragged;
        internal Func<Point> MouseAt = delegate { return Cursor.Position; };

        internal DragPace(Form window)
        {
            form = window;
#if CHECKS
            Made.Add(window, this);
#endif
        }

        // First in the window's WndProc: true when the message was a move by the mouse, paced and answered.
        // Moved by the keyboard (Alt+Space, Move), the box Windows asked for stands.
        internal bool Moved(ref Message message)
        {
            if (message.Msg == 0x0231) { Point at = MouseAt(); grabbed = new Point(at.X - form.Left, at.Y - form.Top); dragged = true; }
            else if (message.Msg == 0x0232) dragged = false;
            else if (message.Msg == 0x0216 && dragged && Mainframe.LeftHeld()) { Mainframe.Paced(ref message, MouseAt, grabbed); return true; }
            return false;
        }

#if CHECKS
        // Each window's pacer, so the checks can find it.
        internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, DragPace> Made = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, DragPace>();

        // The Mainframe's PaceCheck for this window: a move by the mouse goes under the mouse, a keyboard move stands.
        internal string Check()
        {
            Func<Point> mouseWas = MouseAt;
            Func<bool> heldWas = Mainframe.LeftHeld;
            IntPtr box = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
            try
            {
                Point from = form.Location;
                Mainframe.LeftHeld = delegate { return true; };
                MouseAt = delegate { return new Point(from.X + 50, from.Y + 20); };
                Native.SendMessage(form.Handle, 0x0231, IntPtr.Zero, IntPtr.Zero);
                MouseAt = delegate { return new Point(from.X + 50 + 37, from.Y + 20 + 11); };
                int[] asked = { from.X + 500, from.Y + 500, from.X + 500 + form.Width, from.Y + 500 + form.Height };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                Native.SendMessage(form.Handle, 0x0216, new IntPtr(9), box);
                int[] put = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, put, 0, 4);
                Mainframe.LeftHeld = delegate { return false; };
                System.Runtime.InteropServices.Marshal.Copy(asked, 0, box, 4);
                Native.SendMessage(form.Handle, 0x0216, new IntPtr(9), box);
                int[] keyed = new int[4];
                System.Runtime.InteropServices.Marshal.Copy(box, keyed, 0, 4);
                Native.SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
                if (keyed[0] != asked[0] || keyed[1] != asked[1]) return "a move by the keyboard was put under the mouse at " + keyed[0] + "," + keyed[1];
                return put[0] == from.X + 37 && put[1] == from.Y + 11 && put[2] - put[0] == form.Width && put[3] - put[1] == form.Height ? null : "a move went to " + put[0] + "," + put[1] + ", not under the mouse at " + (from.X + 37) + "," + (from.Y + 11);
            }
            finally
            {
                MouseAt = mouseWas;
                Mainframe.LeftHeld = heldWas;
                System.Runtime.InteropServices.Marshal.FreeHGlobal(box);
            }
        }

        // The window's own pacer's check, or why there is none.
        internal static string CheckOf(Form window)
        {
            DragPace pace;
            return Made.TryGetValue(window, out pace) ? pace.Check() : "no pacing on its drag";
        }
#endif
    }

#if CHECKS
    internal sealed partial class Mainframe
    {
        // Every window of hers dragged by the mouse, made alone: a drag goes under the mouse after the screen's next
        // frame, and a move by the keyboard stands as Windows asked.
        internal void CheckDragPace(List<string> checks)
        {
            List<KeyValuePair<string, Func<Form>>> windows = new List<KeyValuePair<string, Func<Form>>>
            {
                new KeyValuePair<string, Func<Form>>("Provider", delegate { return new ProviderSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Thinking", delegate { return new ThinkingSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Server", delegate { return new ServerSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("SECURITY", delegate { return new SecuritySheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Extras", delegate { return new ExtrasSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Voice settings", delegate { return new LayersSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Mix", delegate { return new MixSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Personality settings", delegate { return new PersonalitySheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Mods directory", delegate { return new ModsSheet(this, 1f); }),
                new KeyValuePair<string, Func<Form>>("Notice", delegate { return new Notice("Check", "Check", false); }),
                new KeyValuePair<string, Func<Form>>("Question", delegate { return new Question("Check", "Check", 1f); }),
                new KeyValuePair<string, Func<Form>>("Call panel", delegate { return new CallPanel(null, null, 1f); }),
                new KeyValuePair<string, Func<Form>>("Setup", delegate { return new CapriSetup.SetupWindow(false); }),
                new KeyValuePair<string, Func<Form>>("First run", delegate { return new FirstRunCard(this, 1f); }),
            };
            Rectangle area = Screen.FromControl(this).WorkingArea;
            List<string> wrong = new List<string>(), paced = new List<string>();
            foreach (KeyValuePair<string, Func<Form>> one in windows)
            {
                Form made = null;
                try
                {
                    made = one.Value();
                    made.StartPosition = FormStartPosition.Manual;
                    made.Location = new Point(area.Left + 40, area.Top + 40);
                    // Its handle is enough for the messages; shown, it would bring the Mainframe up under the test.
                    if (made.Handle == IntPtr.Zero) throw new Exception("no handle");
                    string fault = DragPace.CheckOf(made);
                    if (fault != null) wrong.Add(one.Key + ": " + fault);
                    else paced.Add(one.Key);
                }
                catch (Exception error) { wrong.Add(one.Key + " couldn't be opened: " + error.Message); }
                // Never shown, so let go without closing: First run's close finishes it and brings the Mainframe up.
                finally { if (made != null && !made.IsDisposed) made.Dispose(); }
            }
            if (wrong.Count > 0) throw new Exception("A window's drag isn't paced: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS each window dragged by the mouse goes under the mouse a frame at a time, and a keyboard move stands: " + string.Join(", ", paced.ToArray()));
        }
    }
#endif
}
