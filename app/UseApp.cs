using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CapriDesktop
{
    // "use <app>": that app is the one she works in until "use" another, "release <app>", Esc, or it closes; meanwhile every
    // line goes to her main brain as an instruction to carry out in it, never answered as chat alone.
    internal sealed partial class Companion
    {
        private string usingApp, usingProgram;
        private const string UsingJob = "the app in use";
        private double usingLooked;
        private static readonly Regex UseWords = new Regex(@"^\W*use\s+(?<app>[^.!?,;]{2,40}?)\W*$", RegexOptions.IgnoreCase);
        private static readonly Regex ReleaseWords = new Regex(@"^\W*(?:release|stop using)(?:\s+(?<app>[^.!?,;]{1,40}?))?\W*$", RegexOptions.IgnoreCase);
        internal static Func<string, List<OpenWindow>> UseFind = delegate(string app) { return Hands.WindowsNamed(app, 2); };
        private static readonly string[] Browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "iexplore" };

        // Windows that are the app they named: by its program's name, or a window that isn't a browser whose title starts
        // with it; while one is in use, by program name only.
        private List<OpenWindow> AppsNamed(string asked)
        {
            string plain = Regex.Replace(asked.ToLowerInvariant(), @"^(?:the|my) ", "").Trim();
            string word = Regex.Replace(plain, @"[^a-z0-9]", "");
            return UseFind(asked).FindAll(delegate(OpenWindow window)
            {
                string program = (window.Program ?? "").ToLowerInvariant();
                if (word.Length >= 3 && Regex.Replace(program, @"[^a-z0-9]", "").Contains(word)) return true;
                if (usingApp != null || Array.IndexOf(Browsers, program) >= 0) return false;
                return (window.Title ?? "").ToLowerInvariant().StartsWith(plain, StringComparison.Ordinal);
            });
        }
        internal static Func<bool> EscHeld = delegate { return KeyHeld((int)Keys.Escape); };

        internal string UsingApp { get { return usingApp; } }

        // A use or a release said: handled here, with her line back; null when it wasn't one, so it goes on as usual. "use"
        // with no open app of that name ("use the red one") isn't one.
        private string UseAsked(string input)
        {
            Match release = ReleaseWords.Match(input ?? "");
            if (release.Success && usingApp != null)
            {
                string named = release.Groups["app"].Value.Trim();
                if (named.Length == 0 || UseFind(named).Exists(window => window.Program == usingProgram) || string.Equals(named, usingApp, StringComparison.OrdinalIgnoreCase))
                {
                    string was = usingApp;
                    StopUsing();
                    return "Released " + was + ".";
                }
            }
            Match use = UseWords.Match(input ?? "");
            if (!use.Success) return null;
            string asked = use.Groups["app"].Value.Trim();
            List<OpenWindow> found = AppsNamed(asked);
            if (found.Count == 0) return null;
            usingApp = Regex.Replace(asked, @"^(?:the|my) ", "", RegexOptions.IgnoreCase);
            usingApp = char.ToUpperInvariant(usingApp[0]) + usingApp.Substring(1);
            usingProgram = found[0].Program;
            try { Hands.Front(found[0].Handle); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            Relabel();
            Brain.Log("hands", -1, "Using " + usingApp + " (" + usingProgram + ") until it's released.");
            return "Using " + usingApp + ".";
        }

        private void StopUsing()
        {
            if (usingApp == null) return;
            Brain.Log("hands", -1, "Released " + usingApp + ".");
            usingApp = usingProgram = null;
            Relabel();
        }

        private void Relabel()
        {
            // Looked at only while there is one: polled all the time it woke her ten times a second for nothing.
            if (usingApp != null) Clock.Every(UsingJob, TimeSpan.FromMilliseconds(100), delegate { if (usingApp != null) LookAtUsing(clock.Elapsed.TotalSeconds); });
            else Clock.Stop(UsingJob);
            TalkPill.Using = usingApp == null ? null : usingApp.ToUpperInvariant();
            try { pill.SetChat(pill.Chatting, pill.Muted); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
        }

        // Looked at often while an app is in use: Esc pressed by them (not one of her own presses) or the app gone lets go.
        private void LookAtUsing(double now)
        {
            if (usingApp == null) return;
            if (InControl.Holds == 0 && EscHeld()) { string was = usingApp; StopUsing(); Remark("Released " + was + ".", "Released " + was + "."); return; }
            if (now - usingLooked < 2) return;
            usingLooked = now;
            string program = usingProgram;
            if (!UseFind(usingApp).Exists(window => window.Program == program)) StopUsing();
        }

        // What her main brain is told while an app is in use.
        private string UsingNote()
        {
            string app = usingApp;
            return app == null ? "" : "\nThey told you to use " + app + ": everything they say now is an instruction to carry out in " + app
                + " with your tools, in its window. Act on it; don't only reply.";
        }

#if CHECKS
        // Use an open app, a "use" that isn't an app passes on, her pill and brain told, released by name, by Esc and by the
        // app closing.
        private void SmokeUseApp(List<string> checks)
        {
            Func<string, List<OpenWindow>> findWas = UseFind;
            Func<bool> escWas = EscHeld;
            List<string> wrong = new List<string>();
            bool open = true, esc = false;
            try
            {
                UseFind = delegate(string app) { return open && Regex.IsMatch(app, "minecraft|blender", RegexOptions.IgnoreCase) ? new List<OpenWindow> { new OpenWindow(IntPtr.Zero, "Minecraft 26.3", app.ToLowerInvariant().Contains("blender") ? "blender" : "javaw") } : new List<OpenWindow>(); };
                EscHeld = delegate { return esc; };
                if (UseAsked("use the red one") != null) wrong.Add("a use that names no open app was taken");
                string said = UseAsked("use Minecraft");
                if (said != "Using Minecraft." || UsingApp != "Minecraft" || TalkPill.Using != "MINECRAFT" || UsingNote().IndexOf("instruction to carry out in Minecraft", StringComparison.Ordinal) < 0)
                    wrong.Add("use Minecraft: " + said + ", " + UsingApp + ", pill " + TalkPill.Using);
                UseAsked("use Blender");
                if (UsingApp != "Blender") wrong.Add("another use didn't take over: " + UsingApp);
                if (UseAsked("release Minecraft") != null || UsingApp != "Blender") wrong.Add("releasing an app not in use let this one go");
                if (UseAsked("release Blender") != "Released Blender." || UsingApp != null || TalkPill.Using != null) wrong.Add("release by name didn't let go");
                UseAsked("use Minecraft");
                esc = true;
                LookAtUsing(1000);
                esc = false;
                if (UsingApp != null) wrong.Add("Esc didn't let go");
                UseAsked("use Minecraft");
                open = false;
                LookAtUsing(2000);
                if (UsingApp != null || UsingNote() != "") wrong.Add("the app closing didn't let go");
            }
            finally { UseFind = findWas; EscHeld = escWas; StopUsing(); }
            if (wrong.Count > 0) throw new Exception("Using an app: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS \"use <app>\" (508): an open app's name makes it the one she works in, her pill shows it and her brain is told every line is an instruction in it; another use takes over; \"release\" with its name, Esc or the app closing lets go; a use naming no open app goes on as usual");
        }
#endif
    }
}
