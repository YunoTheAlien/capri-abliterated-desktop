#if CHECKS
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Under checks her notices and asks never take the screen or make a sound: in a section they go to it and an ask
        // is No; in a test run outside one, to her log, an ask still No.
        private void SmokeNoticeHush(List<string> checks)
        {
            List<string> wrong = new List<string>(), caught = new List<string>();
            Action<string> heardWas = Notice.Heard;
            Func<int> shown = delegate
            {
                int count = 0;
                foreach (Form one in Application.OpenForms) if (one is Question || one is Notice) count++;
                return count;
            };
            int before = shown();
            try
            {
                Notice.Heard = delegate(string said) { caught.Add(said); };
                bool yes = Question.Ask(this, "Clear her memory?", "Check ask", "Clear memory", "Cancel");
                Notice.Tell(this, "Done.", "Check tell", false);
                if (yes) wrong.Add("in a section, an ask came back Yes");
                if (caught.Count != 2 || caught[0].IndexOf("Check ask: Clear her memory? (Clear memory or Cancel, Cancel taken)", StringComparison.Ordinal) < 0 || caught[1] != "Check tell: Done.")
                    wrong.Add("in a section, the ask and the notice weren't handed to it: " + string.Join(" | ", caught.ToArray()));
                // Outside a section, a test run's own: still no window, the ask No.
                Notice.Heard = null;
                if (SmokeRun.Worker || Recorders.On)
                {
                    if (Question.Ask(this, "Install it?", "Check ask")) wrong.Add("outside a section, an ask came back Yes");
                    Notice.Tell(this, "Done.", "Check tell", true);
                }
                if (shown() != before) wrong.Add((shown() - before) + " notice or question windows were left open");
            }
            finally { Notice.Heard = heardWas; }
            checks.Add((wrong.Count == 0 ? "PASS" : "FAIL") + " notices under checks: an ask in a section is handed to it and answered No, a notice too, and in a test run outside one neither shows a window or makes a sound" + (SmokeRun.Worker || Recorders.On ? "" : " (outside a section not tried: not a test run)") + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.ToArray())));
        }
    }
}
#endif
