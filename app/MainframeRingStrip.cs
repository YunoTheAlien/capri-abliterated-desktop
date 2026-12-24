using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Her six needs above MAIN whenever the Tamagotchi pet game is on, each its picture over five boxes, under a divider
    // and a heading with its points; a need clicked opens what fills it. Off, the tiles reach MAIN as before.
    internal sealed partial class Mainframe
    {
        // The strip's room above MAIN: its heading and divider, then the rings.
        // A need cell PetRing wide, as tall as the Tamagotchi page's need column scaled to it, so no picture's top is cut.
        private const int StripRoom = 92, StripRingsBelow = 26, StripNeedTall = (PetNeedTall * PetRing + PetNeedWide - 1) / PetNeedWide;
        private readonly List<PetRingControl> stripRings = new List<PetRingControl>();
        private readonly List<KeyValuePair<Control, int>> stripLeft = new List<KeyValuePair<Control, int>>();
        private Head stripHead;
        // The heading's points kept current while the strip shows.
        private readonly Clock.Ticker stripClock = new Clock.Ticker("ring strip") { Interval = 5000 };
        // For the checks: the strip shown or not whatever the pet game is doing.
        internal Func<bool> RingStripFor;

        private bool RingStripShown
        {
            get
            {
                Func<bool> standIn = RingStripFor;
                if (standIn != null) return standIn();
                // While she loads her pet game hasn't started: the strip shows as it did when last seen.
                if (Loading && neonApp.Pet == null) return Boot.Kept("pet") == 1;
                return neonApp.Pet != null;
            }
        }

        private int StripTop { get { return NeonTop - StripRoom; } }

        // Where the tiles' room ends: the strip's divider while it shows, else CAPRI.
        private int ToolsBottom { get { return RingStripShown ? StripTop : NeonTop; } }

        private void BuildRingStrip()
        {
            int from = Controls.Count;
            stripHead = Section("TAMAGOTCHI", 0, StripTop);
            stripHead.RightWords = "";
            int gap = (328 - PetStats.Names.Length * PetRing) / Math.Max(1, PetStats.Names.Length - 1);
            for (int i = 0; i < PetStats.Names.Length; i++)
            {
                string need = PetStats.Names[i];
                PetRingControl ring = new PetRingControl { Need = need, Bounds = new Rectangle(28 + i * (PetRing + gap), StripTop + StripRingsBelow, PetRing, StripNeedTall) };
                ring.AccessibleName = Cap(need);
                ring.Click += delegate { RingChoices(ring); };
                stripRings.Add(ring);
                Controls.Add(ring);
            }
            for (int i = from; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                stripLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                toolTop[control] = control.Top;
                control.Left += Far;
            }
            PetStats.Changed += delegate { if (!petShown && RingStripShown && IsHandleCreated && !IsDisposed) Clock.PostTo(this, "FillRingStrip", FillRingStrip); };
            stripClock.Tick += delegate { if (Visible && !petShown && RingStripShown) StripHeading(); };
            stripClock.Start();
            Disposed += delegate { stripClock.Dispose(); };
        }

        // TAMAGOTCHI and the pet game's points beside it, as its heading in her menu has them; at its right end her mood
        // and, in brackets, her wanting: how much she loves and wants you, out of 10.
        private void StripHeading()
        {
            if (stripHead == null) return;
            string points = neonApp.PetHeading;
            string text = points.Length == 0 ? "TAMAGOTCHI" : "TAMAGOTCHI   " + points;
            string mood = StripMood();
            if (stripHead.Text == text && stripHead.RightWords == mood) return;
            stripHead.Text = text;
            stripHead.RightWords = mood;
            stripHead.Invalidate();
        }

        // Her mood as one word and her wanting as its number, "clingy (8)"; nothing while she has no mood set.
        private static string StripMood()
        {
            string mood = Personalities.Attitude ?? "";
            return mood.Length == 0 ? "" : mood.ToLowerInvariant() + " (" + Math.Max(0, Math.Min(10, Blends.Percent() / 10)) + ")";
        }

        // What fills a ring's need, under it, as the Tamagotchi page's tiles open theirs: food, gifts, her games, a wash,
        // her rest, her Touch list.
        private void RingChoices(PetRingControl ring)
        {
            Point under = new Point(0, ring.Height);
            if (ring.Need == "stimulation") { PetDropped(MiniChoices(), null).Show(ring, under); return; }
            IDisposable made;
            List<ToolStripItem> items = RingItems(ring.Need, out made);
            if (items.Count > 0) ListOf(items, ring, under, made);
            else if (made != null) made.Dispose();
        }

        // Social's is her right-click menu's Touch: each place on her with what is done there and how, in a list made for
        // it and handed back to be let go.
        private List<ToolStripItem> RingItems(string need, out IDisposable made)
        {
            made = null;
            if (need != "social") return neonApp.NeedItems(need);
            ToolStripMenuItem touch = neonApp.TouchList();
            made = touch;
            List<ToolStripItem> places = new List<ToolStripItem>();
            foreach (ToolStripItem one in touch.DropDownItems) places.Add(one);
            return places;
        }

        // For the checks: the heading as it reads, and a ring's choices as its list would show them.
        internal string StripHeadText { get { StripHeading(); return stripHead == null ? null : stripHead.Text; } }
        internal string StripMoodText { get { StripHeading(); return stripHead == null ? null : stripHead.RightWords; } }

        internal string RingListFor(string need)
        {
            if (need == "stimulation") return "games";
            List<string> said = new List<string>();
            IDisposable made;
            foreach (ToolStripItem one in RingItems(need, out made)) if (one.Available && !(one is ToolStripSeparator)) said.Add(Said(one));
            if (made != null) made.Dispose();
            return string.Join(", ", said.ToArray());
        }

        // An item as a list reads it, a place with what is done there: "Head (Pat, Kiss, High five)".
        internal static string Said(ToolStripItem one)
        {
            ToolStripMenuItem folder = one as ToolStripMenuItem;
            if (folder == null || !folder.HasDropDownItems) return one.Text;
            List<string> acts = new List<string>();
            foreach (ToolStripItem act in folder.DropDownItems) if (act.Available && !(act is ToolStripSeparator)) acts.Add(act.Text);
            return one.Text + " (" + string.Join(", ", acts.ToArray()) + ")";
        }

#if CHECKS
        // A ring pressed, for the checks.
        internal void RingPress(string need)
        {
            PetRingControl ring = stripRings.Find(one => one.Need == need);
            if (ring != null) RingChoices(ring);
        }
#endif

        // The strip at its place above MAIN, its rings at their levels; hidden with the rest of the front page.
        private void FillRingStrip()
        {
            if (stripHead == null) return;
            // Kept once her mods have started, so a layout early in her start never forgets the strip she had.
            if (neonApp.Pet != null) Boot.Keep("pet", 1);
            else if (!Loading && neonApp.ModList != null && neonApp.ModList.CodeSettled) Boot.Keep("pet", 0);
            StripHeading();
            toolTop[stripHead] = StripTop;
            stripHead.Top = Scaled(StripTop);
            StripMoved();
            foreach (PetRingControl ring in stripRings)
            {
                toolTop[ring] = StripTop + StripRingsBelow;
                ring.Top = Scaled(StripTop + StripRingsBelow);
                int level = PetStats.Level(ring.Need);
                bool low = PetStats.Low(ring.Need);
                // Only a ring whose level changed is drawn again: the Mainframe is one composited picture, and any redraw
                // in it redraws all of it.
                if (level != ring.Level || low != ring.Low) { ring.Level = level; ring.Low = low; ring.Invalidate(); }
                SettingHint hint;
                if (hints.TryGetValue(ring, out hint)) hint.Exact = NeedFacts(ring.Need);
            }
        }

        // Placed again on every lay-out: CAPRI moves (a hearing note, a call row), and the strip stays just above it.
        private void PlaceRingStrip(bool main)
        {
            bool shown = main && !petShown && RingStripShown;
            if (shown && stripHead != null)
            {
                toolTop[stripHead] = StripTop;
                stripHead.Top = Scaled(StripTop);
                foreach (PetRingControl ring in stripRings) { toolTop[ring] = StripTop + StripRingsBelow; ring.Top = Scaled(StripTop + StripRingsBelow); }
            }
            foreach (KeyValuePair<Control, int> entry in stripLeft) entry.Key.Left = Scaled(entry.Value) + (shown ? 0 : Far);
            foreach (PetRingControl ring in stripRings) Reachable(ring, shown);
            StripMoved();
        }

        // CAPRI's block grows and shrinks (her interests note, her own builds' row, a hearing note): the strip's place is
        // taken from where CAPRI is now on every lay-out, not from where it was when the strip was last filled.
        private void KeepStripTop()
        {
            if (stripHead == null) return;
            toolTop[stripHead] = StripTop;
            foreach (PetRingControl ring in stripRings) toolTop[ring] = StripTop + StripRingsBelow;
        }

        // Each control paints the heading bands behind it, so when the strip's heading moves every one repaints at once;
        // left alone, the old band and divider stayed under the rings until something else repainted there.
        private Rectangle stripWas;

        private void StripMoved()
        {
            Rectangle now = stripHead == null ? Rectangle.Empty : stripHead.Bounds;
            if (now == stripWas) return;
            stripWas = now;
            if (IsHandleCreated) Invalidate(true);
        }

#if CHECKS
        // For the checks: CAPRI's band looked at with the ring strip shown, as a pet game shows it, after a lay-out.
        internal string RemoteBandWithRings(string path)
        {
            Func<bool> was = RingStripFor;
            RingStripFor = delegate { return true; };
            try { Place(); FillRingStrip(); return RemoteBand(path); }
            finally { RingStripFor = was; Place(); }
        }
#endif

        // For the checks: the strip's rings as they show, or null while it is hidden.
        internal string RingStripText
        {
            get
            {
                if (stripRings.Count == 0 || stripRings[0].Left >= Far / 2) return null;
                List<string> rings = new List<string>();
                foreach (PetRingControl ring in stripRings) rings.Add(ring.Need + " " + ring.Level);
                return string.Join(", ", rings.ToArray());
            }
        }
    }
}
