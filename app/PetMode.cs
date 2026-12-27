using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Her side of Tamagotchi mode: docked into her Mainframe's well the way Gaming Mode docks her on a game's
    // display, except that she keeps drawing, into the well rather than onto the desktop. Gaming Mode wins over it.
    internal sealed partial class Companion
    {
        private bool petDocked;
        // Hidden while in Tamagotchi mode: she stays drawn in the well and comes back hidden once it closes.
        private bool petHidden;

        internal bool PetDocked { get { return petDocked; } }

        internal bool GamingDocked { get { return docked; } }

        // One of her steady loops, not a glitch, an arrival or a leave: only these set how big she is drawn in the well.
        private bool PetSteady { get { return clip == idle || clip == perch || clip == laydown || clip == laydownSleep || clip == dance || clip == perchDance || clip == grin || clip == perchTalk || clip == laydownTalk; } }

        // The pet game running, for Tamagotchi mode's points.
        internal INeonPet Pet { get { return RunningPet; } }

        // Into the well, or back out where she was.
        internal void PetDock(bool on)
        {
            if (on == petDocked || quitting || IsDisposed) return;
            if (on)
            {
                if (docked) return;
                StopRide();
                LeavePanel(true);
                EndWalk();
                falling = false;
                dropAfter = false;
                petHidden = hidden;
                hidden = false;
                petDocked = true;
                drawnClip = null; // The well needs a first frame even when the desktop pose is unchanged.
                if (box.Visible) box.Hide();
                pill.Hide();
                Hide();
                frames.Start();
                RenderFrame();
                Brain.Log("pet", -1, "Tamagotchi mode: she's in the Mainframe.");
            }
            else
            {
                petDocked = false;
                drawnClip = null;
                if (petHidden) { petHidden = false; ApplyHidden(true); }
                else if (!hidden && !docked)
                {
                    if (seat == null && !hanging) anchor = KeepOnScreen(anchor);
                    Location = anchor;
                    Show();
                    RenderFrame();
                    UpdateAnimation();
                }
                Brain.Log("pet", -1, "Tamagotchi mode: she's back on the desktop.");
            }
            mainframe.Sync();
        }

        // Gaming Mode wins over Tamagotchi mode: the Mainframe can't be seen over the game.
        private void PetGivesWay() { if (petDocked) mainframe.ShowPetMode(false); }

        // Touches done from the menu, for the checks.
        internal int MenuTouches;

        // Touch her from a menu: a folder a place, each with what is done there and how, picking one doing it. The senpai
        // side's come only from what attaches.
        internal ToolStripMenuItem TouchList()
        {
            ToolStripMenuItem list = new ToolStripMenuItem("Touch her");
            Func<string, string, Action, ToolStripMenuItem> one = delegate(string text, string how, Action run)
            {
                ToolStripMenuItem made = new ToolStripMenuItem(text, null, delegate { MenuTouches++; WakeRest(true); run(); });
                made.ShortcutKeyDisplayString = how;
                made.ShowShortcutKeys = true;
                return made;
            };
            bool senpai = Brain.SenpaiLive;
            foreach (string zone in TouchOrder(senpai))
            {
                string place = Touch.Part(zone), at = zone;
                ToolStripMenuItem folder = new ToolStripMenuItem(char.ToUpperInvariant(place[0]) + place.Substring(1));
                if (zone == Touch.Upper || zone == Touch.Lower)
                {
                    folder.DropDownItems.Add(one("Touch", "stroke", delegate { Touched(at); }));
                    AddSenpaiTouches(folder, zone, one);
                    list.DropDownItems.Add(folder);
                    continue;
                }
                if (zone == Touch.Head)
                {
                    folder.DropDownItems.Add(one("Pat", "stroke", delegate { Petted(); }));
                    if (!senpai || !Extended.Has("hold.order")) folder.DropDownItems.Add(one("Kiss", "hold", delegate { Kiss(); }));
                }
                else folder.DropDownItems.Add(one("Touch", senpai && !Extended.Has("click") ? "stroke, Ctrl+click" : "stroke", delegate { Touched(at); }));
                // Live, no tickle and no high five: the senpai side has neither.
                if (senpai) AddSenpaiTouches(folder, zone, one);
                // The plain side's ctrl click: a high five on her head, a tickle from her shoulders down.
                else if (zone == Touch.Head) folder.DropDownItems.Add(one("High five", "Ctrl+click", delegate { HighFive(clock.Elapsed.TotalSeconds); }));
                else folder.DropDownItems.Add(one("Tickle", zone == Touch.Middle ? "stroke, Ctrl+click" : "Ctrl+click", delegate { Tickle(clock.Elapsed.TotalSeconds); }));
                list.DropDownItems.Add(folder);
            }
            return list;
        }

        // Her places head to toe, one order on both sides; the senpai side's two only while it is live and they are named.
        internal static List<string> TouchOrder(bool senpai)
        {
            List<string> order = new List<string>();
            foreach (string zone in new[] { Touch.Head, Touch.Shoulders, Touch.Upper, Touch.Middle, Touch.Lower, Touch.Legs, Touch.Feet })
            {
                bool other = zone == null || zone == Touch.Upper || zone == Touch.Lower;
                if (zone != null && (!other || senpai && !string.IsNullOrEmpty(Touch.Part(zone)))) order.Add(zone);
            }
            return order;
        }

        // On the senpai side, a place's Ctrl+click and hold acts as attached, named as attached; none named in code.
        private void AddSenpaiTouches(ToolStripMenuItem folder, string zone, Func<string, string, Action, ToolStripMenuItem> one)
        {
            string part = Touch.Part(zone), at = zone;
            string click = Extended.Get("click.at." + part) ?? Extended.Get("click"), also = Extended.Get("click.also." + part);
            if (click != null) folder.DropDownItems.Add(one(ActName("click", click, part), "Ctrl+click", delegate { ClickAt(at, clock.Elapsed.TotalSeconds, click); }));
            // With no click act attached a ctrl click is the place's own touch (PlaceTouch, through ClickAt as on her): her
            // head's has a row of its own, the other places' Touch row says it.
            else if (zone == Touch.Head) folder.DropDownItems.Add(one("Touch", "Ctrl+click", delegate { ClickAt(at, clock.Elapsed.TotalSeconds); }));
            // The place's other act, now and then by a ctrl click, picked here outright.
            if (click != null && also != null && also != click) folder.DropDownItems.Add(one(ActName("click", also, part), "Ctrl+click", delegate { ClickAt(at, clock.Elapsed.TotalSeconds, also); }));
            foreach (string held in new[] { part, part == "shoulders" ? "neck" : null })
            {
                string act = held == null ? null : Extended.Get("hold.at." + held), of = held;
                if (act != null) folder.DropDownItems.Add(one(ActName("hold", act, of) + (of != part ? " (" + of + ")" : ""), "hold", delegate { HoldPart(of, clock.Elapsed.TotalSeconds); }));
            }
        }

        private static string Named(string act) { return string.IsNullOrEmpty(act) ? act : char.ToUpperInvariant(act[0]) + act.Substring(1); }

        // An act's name on her menu as attached: for that place ("click.name.<act>.<place>"), for the act ("click.name.<act>",
        // "hold.name.<act>"), its own key otherwise.
        private static string ActName(string kind, string act, string place) { return Extended.Get(kind + ".name." + act + "." + place) ?? Extended.Get(kind + ".name." + act) ?? Named(act); }

        // A need ring's list on the Mainframe's strip: her own items that fill it, named and priced as her menu has them as
        // it opens. Food, gifts, a pet game's wash, her rest.
        internal System.Collections.Generic.List<ToolStripItem> NeedItems(string need)
        {
            RestLabels();
            ShowFeedMenu();
            ShowTamagotchi();
            ModsMenuOpening();
            System.Collections.Generic.List<ToolStripItem> items = new System.Collections.Generic.List<ToolStripItem>();
            ToolStripMenuItem from = need == "fullness" ? PetList("feed") : need == "comfort" ? PetList("gift") : null;
            if (from != null) foreach (ToolStripItem one in from.DropDownItems) items.Add(one);
            if (need == "cleanliness" && tamagotchiItem != null) foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Text == "Wash her") items.Add(one);
            if (need == "energy") { items.Add(sleepItem); items.Add(lieItem); }
            return items;
        }

        // Tamagotchi mode's Feed and Gifts: her own lists' items, for the Mainframe to show from the tile.
        internal ToolStripMenuItem PetList(string which)
        {
            ToolStripMenuItem from = which == "feed" ? feedItem : null;
            if (which == "gift" && tamagotchiItem != null)
                foreach (ToolStripItem one in tamagotchiItem.DropDownItems) if (one.Text == "Give gift") from = one as ToolStripMenuItem;
            return from != null && from.HasDropDownItems ? from : null;
        }

#if CHECKS
        // Which of a frame's top, left and right edges have her drawing on them, or null when none do.
        private static string LitEdges(Bitmap drawn)
        {
            Rectangle lit = Mainframe.PetWell.Lit(drawn);
            if (lit.IsEmpty) return null;
            System.Collections.Generic.List<string> touched = new System.Collections.Generic.List<string>();
            if (lit.Top <= 0) touched.Add("top");
            if (lit.Left <= 0) touched.Add("left");
            if (lit.Right >= drawn.Width) touched.Add("right");
            return touched.Count == 0 ? null : string.Join(" and ", touched.ToArray()) + " (" + lit + " in " + drawn.Size + ")";
        }

        // Tamagotchi mode start to end: the well, rings, tips, her line; Back, Bring here, Hide her and full screen in it,
        // Gaming Mode winning both ways, no tile with no pet game.
        private void SmokePetMode(System.Collections.Generic.List<string> checks, string output)
        {
            INeonPet petWas = petStandIn;
            Func<System.Collections.Generic.List<string>> loadWas = PetStats.Load;
            Action<System.Collections.Generic.List<string>> storeWas = PetStats.Store;
            Func<bool> runningWas = PetStats.Running;
            System.Collections.Generic.List<string> rows = new System.Collections.Generic.List<string>();
            foreach (string need in PetStats.Names) rows.Add(need + "=" + (need == "social" ? "10" : "70"));
            System.Collections.Generic.List<string> wrong = new System.Collections.Generic.List<string>();
            Action settle = delegate { for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); } };
            try
            {
                petStandIn = new StandInPet();
                PetStats.Load = delegate { return rows; };
                PetStats.Store = delegate(System.Collections.Generic.List<string> made) { rows = made; };
                PetStats.Running = delegate { return true; };
                if (hidden && !docked) SetHidden(false);
                // Her glitch as every surface draws it (her window, the well, the stream): at full strength over twelve seeds,
                // drawn on a canvas as wide as her window gives it, nothing reaches the canvas's top or sides; a picture of four.
                Bitmap idleArt = idle.Strip;
                int cellWide = idleArt.Width / idle.Count;
                string underEdges = Shatter.UnderEdges(idleArt, new Rectangle(0, 0, cellWide, idleArt.Height), System.IO.Path.Combine(output, "glitch-desktop.png"));
                if (underEdges != null) wrong.Add("her glitch reaches the edge of where it's drawn: " + underEdges);
                mainframe.WindowState = FormWindowState.Normal;
                mainframe.Show();
                mainframe.ShowSettings(false);
                mainframe.ShowPetMode(true);
                settle();
                if (!petDocked || Visible || !mainframe.PetShown) wrong.Add("Tamagotchi mode didn't take her off the desktop: docked " + petDocked + ", her window shown " + Visible);
                if (mainframe.PetFramesTaken == 0) wrong.Add("nothing was drawn into the well");
                if (WanderHeld(clock.Elapsed.TotalSeconds, 0) != "Tamagotchi mode" && WanderHeld(clock.Elapsed.TotalSeconds, 0) == null) wrong.Add("she could wander off in Tamagotchi mode");
                string rings = mainframe.PetRingsShown;
                if (rings.IndexOf("social 10 low", StringComparison.Ordinal) < 0 || rings.IndexOf("energy 70,", StringComparison.Ordinal) < 0) wrong.Add("rings read " + rings);
                // Praise leads it unless she rolled words of affirmation as hated (1 in 10), which leaves it worth nothing.
                string socialTip = mainframe.NeedTip("social");
                if (socialTip.Length == 0 || (Worth("praised") > 0 && socialTip.IndexOf("praised", StringComparison.Ordinal) < 0)) wrong.Add("social's tip: " + socialTip);
                Remark("", "Hello from the well.", true);
                settle();
                if (box.Visible || !mainframe.PetBubbleShown) wrong.Add("her bubble wasn't drawn in the well: desktop bubble " + box.Visible + ", in the well " + mainframe.PetBubbleShown);
                // All of her drawing, hair, glow and notes, inside what the well shows, and the well's placing inside its border.
                string cut = mainframe.PetCut(frame);
                if (cut != null) wrong.Add("her drawing is cut in the well: " + cut);
                // Feed, Gifts and Play each open their list at their tile.
                for (int tile = 0; tile < 5; tile++)
                {
                    // Wash has no list, and with the stand-in pet there is no pet game to give gifts.
                    if (tile == 2 || tile == 1 && PetList("gift") == null) continue;
                    mainframe.PetPress(tile);
                    settle();
                    ToolStripDropDown shown = tile == 4 ? null : mainframe.PetListShown;
                    if (tile != 4)
                    {
                        // Feed's first food, pressed from the tile's list, fills her and moves the ring.
                        if (tile == 0 && shown != null)
                        {
                            int before = PetStats.Level("fullness");
                            ToolStripMenuItem food = null;
                            foreach (ToolStripItem one in shown.Items) { food = one as ToolStripMenuItem; if (food != null && food.Enabled) break; }
                            if (food != null) food.PerformClick();
                            settle();
                            int after = PetStats.Level("fullness");
                            if (after <= before || mainframe.PetRingsShown.IndexOf("fullness " + after, StringComparison.Ordinal) < 0)
                                wrong.Add("feeding from the tile didn't fill her or move the ring: " + before + " to " + after + ", rings " + mainframe.PetRingsShown);
                            mainframe.PetPress(tile);
                            settle();
                            shown = mainframe.PetListShown;
                        }
                        // Touch: a folder for each place on her, the head's holding Pat, Kiss and High five with how each is done on
                        // her, Tickle below it; Pat from it pats her.
                        if (tile == 3 && shown != null)
                        {
                            System.Collections.Generic.List<string> places = new System.Collections.Generic.List<string>(), head = new System.Collections.Generic.List<string>();
                            foreach (ToolStripItem one in shown.Items) places.Add(one.Text);
                            ToolStripMenuItem headFolder = shown.Items.Count > 0 ? shown.Items[0] as ToolStripMenuItem : null;
                            if (headFolder != null) foreach (ToolStripItem one in headFolder.DropDownItems) head.Add(one.Text + "|" + ((ToolStripMenuItem)one).ShortcutKeyDisplayString);
                            if (string.Join(",", places.ToArray()) != "Head,Shoulders,Middle,Legs,Feet" || string.Join(",", head.ToArray()) != "Pat|stroke,Kiss|hold,High five|Ctrl+click")
                                wrong.Add("Touch's list: " + string.Join(",", places.ToArray()) + "; its head: " + string.Join(",", head.ToArray()));
                            // Its head folder open beside it, pictured as her menus are.
                            if (headFolder != null)
                            {
                                headFolder.Select();
                                headFolder.ShowDropDown();
                                settle();
                                try
                                {
                                    Rectangle area = Rectangle.Union(shown.Bounds, headFolder.DropDown.Bounds);
                                    using (Bitmap sheet = new Bitmap(area.Width + 16, area.Height + 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                                    {
                                        using (Graphics paper = Graphics.FromImage(sheet))
                                        {
                                            paper.Clear(Color.Transparent);
                                            foreach (ToolStripDropDown drop in new ToolStripDropDown[] { shown, headFolder.DropDown }) Snapped(paper, drop, drop.Left - area.Left + 8, drop.Top - area.Top + 8);
                                        }
                                        System.IO.Directory.CreateDirectory(output);
                                        sheet.Save(System.IO.Path.Combine(output, "pet-touch.png"), System.Drawing.Imaging.ImageFormat.Png);
                                    }
                                }
                                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                            }
                            int touchesWas = MenuTouches;
                            if (headFolder != null && headFolder.DropDownItems.Count > 0) headFolder.DropDownItems[0].PerformClick();
                            settle();
                            if (MenuTouches != touchesWas + 1) wrong.Add("Pat from Touch's list didn't pat her");
                            // The plain side's ctrl click: High five under her head only, Tickle in each place from her shoulders down;
                            // done on her, a high five on her head, a tickle below it, nothing off her.
                            if (!Brain.SenpaiLive)
                            {
                                System.Collections.Generic.List<string> lower = new System.Collections.Generic.List<string>();
                                for (int i = 1; i < shown.Items.Count; i++)
                                {
                                    ToolStripMenuItem place = shown.Items[i] as ToolStripMenuItem;
                                    if (place == null) continue;
                                    System.Collections.Generic.List<string> acts = new System.Collections.Generic.List<string>();
                                    foreach (ToolStripItem one in place.DropDownItems) acts.Add(one.Text + "|" + ((ToolStripMenuItem)one).ShortcutKeyDisplayString);
                                    lower.Add(place.Text + ": " + string.Join(",", acts.ToArray()));
                                }
                                string lowerSaid = string.Join("; ", lower.ToArray());
                                if (lowerSaid != "Shoulders: Touch|stroke,Tickle|Ctrl+click; Middle: Touch|stroke,Tickle|stroke, Ctrl+click; Legs: Touch|stroke,Tickle|Ctrl+click; Feet: Touch|stroke,Tickle|Ctrl+click")
                                    wrong.Add("Touch's places below her head: " + lowerSaid);
                                double clickAt = clock.Elapsed.TotalSeconds + 10;
                                double fivedWas = highFivedAt;
                                int ticklesWas = touchTicket;
                                PlainClick(Touch.Head, clickAt);
                                bool fived = highFivedAt != fivedWas, fivedTickled = touchTicket != ticklesWas;
                                PlainClick(Touch.Feet, clickAt + 1);
                                bool tickled = touchTicket == ticklesWas + 1, feetFived = highFivedAt != clickAt;
                                PlainClick(null, clickAt + 2);
                                bool offHer = touchTicket == ticklesWas + 1 && highFivedAt == clickAt;
                                if (!fived || fivedTickled || !tickled || feetFived || !offHer)
                                    wrong.Add("the ctrl click by place: head high five " + fived + " (tickled " + fivedTickled + "), feet tickle " + tickled + " (high five " + feetFived + "), off her nothing " + offHer);
                            }
                            mainframe.PetPress(tile);
                            settle();
                            shown = mainframe.PetListShown;
                        }
                        Rectangle near = Rectangle.Inflate(mainframe.PetTileOnScreen(tile), 2, 2);
                        if (shown == null || !shown.Visible || !shown.Bounds.IntersectsWith(near)) wrong.Add("tile " + tile + "'s list opened at " + (shown == null ? "nowhere" : shown.Bounds.ToString()) + ", not at " + near);
                        if (shown != null) shown.Close();
                    }
                }
                try
                {
                    System.IO.Directory.CreateDirectory(output);
                    using (Bitmap picture = new Bitmap(mainframe.ClientSize.Width, mainframe.ClientSize.Height))
                    {
                        mainframe.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                        picture.Save(System.IO.Path.Combine(output, "pet-mode.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }

                // Each ring has her tip card with its own words.
                if (mainframe.RingTips != PetStats.Names.Length) wrong.Add("rings with her tip card: " + mainframe.RingTips + " of " + PetStats.Names.Length);
                // Her canvas in the well holds only this frame: across a glitch, an idle and a walk, no pixel lies outside what the
                // frame drew, so nothing from an earlier frame smears in the well. (Sitting and lying never draw in the well:
                // she stands there, so they aren't asked.)
                foreach (Clip moving in new[] { glitch, idle, walk })
                {
                    Play(moving);
                    for (int tick = 0; tick < 12; tick++)
                    {
                        for (int i = 0; i < 3; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                        Bitmap now = frame;
                        if (now == null) continue;
                        Rectangle lit = Mainframe.PetWell.Lit(now), drew = Rectangle.Inflate(drawnBounds, 6, 6);
                        if (!lit.IsEmpty && !drew.Contains(lit)) { wrong.Add("the well's canvas kept an earlier frame: lit " + lit + " past what " + moving.Title + " drew, " + drawnBounds); break; }
                    }
                }
                Play(idle);
                settle();
                // Her glitch reaches further than she does: it shows whole in the well too.
                Play(glitch);
                settle();
                string glitchCut = mainframe.PetCut(frame);
                // A picture of the well mid-glitch, drawn from the window, for an eye on where her streaks end.
                try
                {
                    using (Bitmap picture = new Bitmap(mainframe.ClientSize.Width, mainframe.ClientSize.Height))
                    {
                        mainframe.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                        picture.Save(System.IO.Path.Combine(output, "pet-mode-glitch.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                if (glitchCut != null) wrong.Add("her glitch is cut in the well: " + glitchCut);
                Play(idle);
                settle();

                // Back: she's on the desktop again and nothing more is drawn into the well.
                mainframe.ShowPetMode(false);
                int taken = mainframe.PetFramesTaken;
                settle();
                if (petDocked || !Visible || mainframe.PetShown) wrong.Add("Back didn't put her back: docked " + petDocked + ", shown " + Visible);
                if (mainframe.PetFramesTaken != taken) wrong.Add("the well was still drawn into after Back");

                // Bring here from Tamagotchi mode closes it: one of her, on the desktop, at the cursor's screen's corner.
                mainframe.ShowPetMode(true);
                settle();
                Rectangle bringArea = Screen.FromPoint(Cursor.Position).WorkingArea;
                anchor = new Point(bringArea.Left + 10, bringArea.Top + 10);
                BringHere();
                int bringX = Left;
                settle();
                if (petDocked || mainframe.PetShown || !Visible) wrong.Add("Bring here left Tamagotchi mode open: docked " + petDocked + ", Tamagotchi mode " + mainframe.PetShown + ", her window shown " + Visible);
                if (bringX != bringArea.Right - Width - 28 || !bringArea.IntersectsWith(Bounds)) wrong.Add("Bring here didn't land her by the cursor: at " + Bounds + ", the cursor's screen " + bringArea);
                // Hidden in Tamagotchi mode, Bring here shows her without cutting her line or voice chat.
                mainframe.ShowPetMode(true);
                settle();
                ToggleHidden();
                settle();
                int turnWas = answerTurn;
                BringHere();
                bool lineCut = answerTurn != turnWas;
                settle();
                if (petDocked || !Visible || hidden || lineCut) wrong.Add("Bring here while hidden in Tamagotchi mode: docked " + petDocked + ", her window shown " + Visible + ", hidden " + hidden + ", her line cut " + lineCut);
                // Hidden for full screen in Tamagotchi mode, Bring here closes it with her window kept off the full-screen app.
                bool bringFullWas = preferences.HideFullScreen;
                int flashes = 0;
                EventHandler flash = delegate { if (Visible) flashes++; };
                try
                {
                    preferences.HideFullScreen = true;
                    mainframe.ShowPetMode(true);
                    settle();
                    CheckFullScreen(true);
                    VisibleChanged += flash;
                    BringHere();
                    VisibleChanged -= flash;
                    if (petDocked || Visible || !hidden || flashes > 0) wrong.Add("Bring here while hidden for full screen in Tamagotchi mode: docked " + petDocked + ", her window shown " + Visible + " and flashed " + flashes + " times");
                }
                finally
                {
                    VisibleChanged -= flash;
                    if (fullScreenHidden) CheckFullScreen(false);
                    preferences.HideFullScreen = bringFullWas;
                }
                settle();
                if (!Visible || hidden) wrong.Add("once full screen ended after Bring here, she wasn't shown");
                // Hide her and Show her in Tamagotchi mode leave her in the well, drawn; hidden, closing it leaves her hidden.
                mainframe.ShowPetMode(true);
                settle();
                // No glitch on hiding there and no scan on showing: Motion on and her scan let run, so either would play.
                bool instantWas = instant, motionWas = preferences.Motion, noScanWas = preferences.NoScanWave;
                Func<bool> fullWas = FullScreen;
                try
                {
                    instant = false;
                    preferences.Motion = true;
                    preferences.NoScanWave = false;
                    scanChecking = true;
                    FullScreen = delegate { return false; };
                    if (scanWave != null) scanWave.Stop();
                    ToggleHidden();
                    bool glitched = outro != null || veiled;
                    taken = mainframe.PetFramesTaken;
                    settle();
                    if (!petDocked || !mainframe.PetShown || Visible || !IsHidden || glitched || mainframe.PetFramesTaken == taken) wrong.Add("Hide her changed Tamagotchi mode: docked " + petDocked + ", her window shown " + Visible + ", hidden " + IsHidden + ", glitched " + glitched + ", a frame drawn into the well " + (mainframe.PetFramesTaken != taken));
                    ToggleHidden();
                    bool scanned = scanWave != null && scanWave.Running;
                    settle();
                    if (!petDocked || Visible || IsHidden || scanned) wrong.Add("Show her in Tamagotchi mode put her on the desktop too: docked " + petDocked + ", her window shown " + Visible + ", her scan played " + scanned);
                }
                finally
                {
                    if (scanWave != null) scanWave.Stop();
                    instant = instantWas; preferences.Motion = motionWas; preferences.NoScanWave = noScanWas; scanChecking = false; FullScreen = fullWas;
                }
                ToggleHidden();
                mainframe.ShowPetMode(false);
                settle();
                if (Visible || !hidden) wrong.Add("closing Tamagotchi mode while she was hidden showed her");
                // Hidden before it opens: she is drawn in the well all the same, and stays hidden once it closes.
                taken = mainframe.PetFramesTaken;
                mainframe.ShowPetMode(true);
                settle();
                if (!petDocked || Visible || mainframe.PetFramesTaken == taken) wrong.Add("Tamagotchi mode opened while she was hidden drew nothing into the well");
                mainframe.ShowPetMode(false);
                settle();
                if (Visible || !hidden) wrong.Add("closing Tamagotchi mode opened while she was hidden showed her");
                SetHidden(false);
                settle();
                // Full screen in Tamagotchi mode, with Hide for full screen on: hidden while it lasts, shown once it ends; the
                // same when the mode opens while she is hidden for it.
                bool hideFullWas = preferences.HideFullScreen;
                try
                {
                    preferences.HideFullScreen = true;
                    mainframe.ShowPetMode(true);
                    settle();
                    CheckFullScreen(true);
                    bool hidFull = IsHidden;
                    CheckFullScreen(false);
                    if (!hidFull || IsHidden || !petDocked) wrong.Add("full screen in Tamagotchi mode: hidden while it lasted " + hidFull + ", hidden after " + IsHidden + ", docked " + petDocked);
                    mainframe.ShowPetMode(false);
                    settle();
                    if (!Visible || hidden) wrong.Add("after full screen in Tamagotchi mode, closing it left her hidden");
                    CheckFullScreen(true);
                    mainframe.ShowPetMode(true);
                    CheckFullScreen(false);
                    bool stillHid = IsHidden;
                    mainframe.ShowPetMode(false);
                    settle();
                    if (stillHid || !Visible || hidden) wrong.Add("opened while hidden for full screen, she stayed hidden once it ended: hidden in the mode " + stillHid + ", shown after " + Visible);
                }
                finally
                {
                    if (fullScreenHidden) CheckFullScreen(false);
                    preferences.HideFullScreen = hideFullWas;
                }
                // A reminder due while she is hidden in Tamagotchi mode: its line plays in the well's voice box, as her talk does,
                // and brings nothing out of it.
                Reminders remindersWas = reminders;
                Func<string, byte[]> speakWas = Speak, freeSpeakWas = FreeSpeak;
                bool silentWas = preferences.Silent, quietWas = preferences.Quiet, hdWas = preferences.HdVoice, servedWas = preferences.ServerVoice, voiceTestWas = voiceInTest, shushedWas = shushed;
                int remindVoices = 0;
                byte[] remindWav = Voice.Wave(new short[8000], 16000);
                DateTime remindAt = SimTime.Now;
                string remindFolder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(settingsPath), "reminders-pet-" + Guid.NewGuid().ToString("N"));
                try
                {
                    mainframe.ShowPetMode(true);
                    settle();
                    ToggleHidden();
                    settle();
                    reminders = new Reminders(remindFolder, remindAt);
                    reminders.Now = delegate { return remindAt; };
                    reminders.Remind(new ToolArguments { Text = "pet timer", When = "in an hour" });
                    Speak = FreeSpeak = delegate { System.Threading.Interlocked.Increment(ref remindVoices); return remindWav; };
                    preferences.Silent = preferences.Quiet = preferences.HdVoice = preferences.ServerVoice = voiceInTest = shushed = false;
                    CloseTalk();
                    bool early = CheckReminders(remindAt.AddMinutes(59));
                    bool reminded = CheckReminders(remindAt.AddMinutes(62));
                    System.Diagnostics.Stopwatch voiceWait = System.Diagnostics.Stopwatch.StartNew();
                    while (!(voiceUntil > 0 && remindVoices > 0) && voiceWait.ElapsedMilliseconds < 4500) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                    UpdateTalk(clock.Elapsed.TotalSeconds);
                    if (early || !reminded || reply == null || !reply.StartsWith("Reminder: pet timer", StringComparison.Ordinal) || !mainframe.PetBubbleShown || voiceUntil <= 0 || remindVoices == 0 || !petDocked || !mainframe.PetShown || Visible || box.Visible || !IsHidden)
                        wrong.Add("a reminder while hidden in Tamagotchi mode: said early " + early + ", said " + reminded + " (" + reply + "), in the well " + mainframe.PetBubbleShown + ", voiced " + remindVoices + ", docked " + petDocked + ", her window shown " + Visible + ", her bubble out " + box.Visible + ", hidden " + IsHidden);
                }
                finally
                {
                    CloseTalk();
                    Speak = speakWas; FreeSpeak = freeSpeakWas;
                    preferences.Silent = silentWas; preferences.Quiet = quietWas; preferences.HdVoice = hdWas; preferences.ServerVoice = servedWas; voiceInTest = voiceTestWas; shushed = shushedWas;
                    reminders = remindersWas;
                    try { if (System.IO.Directory.Exists(remindFolder)) System.IO.Directory.Delete(remindFolder, true); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                }
                mainframe.ShowPetMode(false);
                settle();
                SetHidden(false);
                settle();

                // Another page puts Tamagotchi mode away and her back on the desktop, as Back does.
                mainframe.ShowPetMode(true);
                settle();
                mainframe.ShowSettings(true);
                settle();
                bool pagedDocked = petDocked, pagedShown = Visible;
                mainframe.ShowSettings(false);
                settle();
                if (pagedDocked || mainframe.PetShown || !pagedShown) wrong.Add("another page left Tamagotchi mode open: docked " + pagedDocked + ", her window shown " + pagedShown);

                // Gaming Mode wins: docked on a game, the tile doesn't dock her twice; in Tamagotchi mode, Gaming Mode taking her ends it.
                docked = true;
                mainframe.ShowPetMode(true);
                if (petDocked || mainframe.PetShown) wrong.Add("Tamagotchi mode docked her over Gaming Mode");
                docked = false;
                mainframe.ShowPetMode(true);
                PetGivesWay();
                if (petDocked || mainframe.PetShown) wrong.Add("Gaming Mode didn't end Tamagotchi mode");

                // With no pet game the tile isn't shown.
                petStandIn = null;
                Mainframe.Tool pet = mainframe.Tools().Find(one => one.Id == "pet");
                if (pet != null && pet.On != null && pet.On() && (ModList == null || ModList.Pet == null)) wrong.Add("the Tamagotchi tile shows with no pet game");
            }
            finally
            {
                if (mainframe.PetShown) mainframe.ShowPetMode(false);
                docked = false;
                petStandIn = petWas;
                PetStats.Load = loadWas; PetStats.Store = storeWas; PetStats.Running = runningWas;
            }
            if (wrong.Count > 0) throw new Exception("Tamagotchi mode went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS Tamagotchi mode: she leaves the desktop and is drawn into the well, held from wandering; six rings at their levels with a low one red; a need's tip lists what raises it; her line shows in the well, not her bubble; Back puts her back with nothing more drawn into the well; Bring here closes it with one of her by the cursor, shown with her line kept when hidden, kept off a full-screen app when hidden for it; Hide her and Show her leave her in the well with no glitch or scan, and hidden she stays hidden once it closes; full screen hides and shows her there; a reminder while hidden there plays its line and voice in the well; another page puts it away; Gaming Mode wins both ways; no tile with no pet game");
        }
#endif
    }
}
