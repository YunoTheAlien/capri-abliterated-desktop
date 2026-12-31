using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace DesktopNeon
{
    // Watches the game in front for moments worth reacting to, with no brain: a burst of its sound, a flash, a red screen edge, a
    // health bar dropping. Her live reactions, her comments and her HUD react to them, and a hit makes a game she's playing
    // herself look up.
    internal sealed partial class Companion
    {
        private const int WatchWidth = 240, WatchHeight = 135;
        private Thread gameWatch;

        private void WatchGames()
        {
            if (gameWatch != null) return;
            gameWatch = new Thread(GameWatching) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Game watch" };
            gameWatch.Start();
        }

        // What each thing GameSense notices means to her comments.
        internal static string WatchKind(string noticed)
        {
            return noticed == "hurt" || noticed == "bar_drop" ? "hit" : noticed == "cut" ? "scene" : noticed;
        }

        internal static string SignalTrace(double peak, int sensitivity, bool enabled)
        {
            return "burst peak01=" + peak.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                + " sensitivity=" + sensitivity + " comments=" + (enabled ? "on" : "off");
        }

        internal enum WatchFrame { None, Grab, Clips }

        internal static WatchFrame WatchCapture(GameCapture frames, bool on, bool clipping, IntPtr window, out Rectangle area, Func<IntPtr, Rectangle> look = null, Func<bool> full = null)
        {
            area = on && window != IntPtr.Zero ? (look ?? GameFinder.Frame)(window) : Rectangle.Empty;
            bool ready = frames.Update(on && !clipping, window, area, on && window != IntPtr.Zero && (full ?? Native.Exclusive)());
            if (!on || window == IntPtr.Zero || frames.Foreground != window) return WatchFrame.None;
            return ready ? WatchFrame.Grab : WatchFrame.Clips;
        }

        private void GameWatching()
        {
            GameSense sense = new GameSense();
            GameEars ears = null;
            GameCapture frames = new GameCapture("watch");
            Rectangle covers = Rectangle.Empty;
            int listening = 0;
            double heard = 0, lastSignal = -10;
            IntPtr watchedWindow = IntPtr.Zero;
            byte[] before = null, after = null;
            Bitmap current = null;
            SkillsEyes seeing = null;
            long captureStart = 0;
            Stopwatch watch = Stopwatch.StartNew();
            double kept = 0, checkedFront = -1, bannerAt = -10;
            bool live = false;
            // Each moment goes to her reactions and comments; while reactions run it also gets a look, at most every
            // 1.5 s, for a game's big win, lose, die or kill words, read on a worker so the frames keep coming.
            Action<string> noticed = delegate(string kind)
            {
                byte[] was = before, now = after;
                Bitmap middle = null;
                if (current != null && Reactions.Running && watch.Elapsed.TotalSeconds - bannerAt >= 1.5 && Ocr.Ready)
                {
                    bannerAt = watch.Elapsed.TotalSeconds;
                    middle = Banners.Middle(current);
                }
                if (middle == null) { Commentary.Moment(kind, null, was, now); return; }
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string said = null, read = null;
                    try { using (middle) read = Banners.Read(middle, 500, out said); }
                    catch (Exception) { read = null; }
                    if (read != null && Banners.Fresh(read, Environment.TickCount)) Commentary.Moment(read, "The screen says " + said, was, now);
                    else Commentary.Moment(kind, null, was, now);
                });
            };
            // Carry only the foreground game's unit peak to the watch thread.
            // It is neither the Windows volume slider nor acoustic loudness.
            Action sound = delegate
            {
                double peak = Interlocked.Exchange(ref heard, 0);
                if (peak <= 0 || watchedWindow == IntPtr.Zero || Native.GetForegroundWindow() != watchedWindow) return;
                if (watch.Elapsed.TotalSeconds - lastSignal >= 5)
                {
                    lastSignal = watch.Elapsed.TotalSeconds;
                    Brain.Log("game signal", -1, SignalTrace(peak, ears.Sensitivity, GameSoundsOn));
                }
                noticed("sound");
            };
            sense.Noticed += delegate(string kind, double strength)
            {
                if (watchedWindow == IntPtr.Zero || Native.GetForegroundWindow() != watchedWindow) return;
                if (seeing != null) seeing.NoticeCapture(kind, strength, captureStart);
                if (kind == "cut" || kind == "dark") Computer.GameReset(watchedWindow);
                string moment = WatchKind(kind);
                if (moment == "hit")
                {
                    if (docked) GameHud.Mood(HudMood.Hit);
                    Job running = job;
                    if (running != null) running.Hurt();
                }
                noticed(moment);
            };
            string failedWith = null;
            SkillsPace pace = new SkillsPace();
            try
            {
                while (!quitting)
                {
                    try
                    {
                        double began = watch.Elapsed.TotalSeconds;
                        bool skills = SkillsJobs.Count > 0;
                        bool watching = GamePace != Commentary.Off || job != null || skills;
                        IFrameGrab previous = frames.Grab;
                        if (watch.Elapsed.TotalSeconds - checkedFront >= 1)
                        {
                            checkedFront = watch.Elapsed.TotalSeconds;
                            Commentary.Pace = GamePace;
                            Sight front = Commentary.Pace != Commentary.Off || job != null ? Computer.Glimpse() : null;
                            if (GameAhead(front) == null) front = null;
                            // A skills job's window is watched whether or not it's a game.
                            if (front == null && skills && SkillsJobs.EyesFor(Native.GetForegroundWindow()) != null) front = Computer.Glimpse();
                            Computer.NoteGame(front);
                            int owner = 0;
                            if (front != null && front.Window != IntPtr.Zero) Native.GetWindowThreadProcessId(front.Window, out owner);
                            live = owner > 0;
                            if (live)
                            {
                                if (watchedWindow != front.Window) { Interlocked.Exchange(ref heard, 0); before = after = null; sense.Reset(); }
                                watchedWindow = front.Window;
                                covers = front.Bounds;
                                ReactionGame = front.Bounds;
                                if (owner != listening)
                                {
                                    before = after = null;
                                    sense.Reset();
                                    if (ears != null) ears.Dispose();
                                    Interlocked.Exchange(ref heard, 0);
                                    ears = new GameEars(owner) { Sensitivity = preferences.GameSoundSensitivity ?? 100 };
                                    int soundOwner = owner;
                                    // A burst of sound is taken up with the next frame, on this thread, so it can look for a banner too.
                                    ears.Loud += delegate(double level) { if (listening == soundOwner && watchedWindow != IntPtr.Zero && Native.GetForegroundWindow() == watchedWindow) Interlocked.Exchange(ref heard, level); };
                                    ears.Start();
                                    listening = owner;
                                }
                            }
                            else
                            {
                                watchedWindow = IntPtr.Zero;
                                covers = Rectangle.Empty;
                                ReactionGame = Rectangle.Empty;
                                before = after = null;
                                Interlocked.Exchange(ref heard, 0);
                                if (ears != null) { ears.Dispose(); ears = null; listening = 0; }
                                sense.Reset();
                            }
                        }
                        Rectangle area;
                        WatchFrame source = WatchCapture(frames, watching, clips.Enabled, watchedWindow, out area);
                        IFrameGrab grab = frames.Grab;
                        if (previous != grab) { before = after = null; sense.Reset(); }
                        if (!live)
                        {
                            Thread.Sleep(1000);
                            continue;
                        }
                        if (source != WatchFrame.None) covers = area;
                        bool keepFrame = watch.Elapsed.TotalSeconds - kept >= 1;
                        // A skills job's eyes take every frame at its rate, 640 wide; GameSense keeps its 10 a second by time.
                        SkillsEyes eyes = SkillsJobs.EyesFor(watchedWindow);
                        // A frame can wait in the clip buffer or in Next while a blueprint sends input.
                        // Use the start of capture on both paths, before either copy or hand-off.
                        Bitmap seen = null;
                        if (source == WatchFrame.Clips) seen = clips.Glimpse(watchedWindow, covers, out captureStart);
                        else if (source == WatchFrame.Grab)
                        {
                            captureStart = Stopwatch.GetTimestamp();
                            if (grab.Next(120)) seen = grab.Copy(keepFrame ? 1280 : eyes != null ? SkillsEyes.Wide : 480);
                        }
                        if (seen != null)
                            using (Bitmap frame = seen)
                            {
                                PaintOut(frame, covers, ReactionBubble);
                                current = frame;
                                try
                                {
                                    if (eyes != null && eyes.OfferCapture(frame, covers, captureStart)) seeing = eyes;
                                    byte[] pixels = pace.Sense(watch.Elapsed.TotalSeconds) ? GameSense.Bgra(frame, WatchWidth, WatchHeight) : null;
                                    if (keepFrame)
                                    {
                                        kept = watch.Elapsed.TotalSeconds;
                                        before = after;
                                        after = Jpeg(frame, 1280);
                                    }
                                    if (pixels != null) sense.Feed(pixels, WatchWidth, WatchHeight, watch.Elapsed.TotalSeconds);
                                    sound();
                                }
                                finally { current = null; seeing = null; }
                            }
                        else sound();
                        Thread.Sleep(eyes == null ? WatchGap : Math.Max(1, (int)((1.0 / eyes.RateNow - (watch.Elapsed.TotalSeconds - began)) * 1000)));
                    }
                    catch (Exception error)
                    {
                        try { frames.Close("error"); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                        if (error.Message != failedWith) Brain.Log("game watch", -1, error.GetType().Name + " 0x" + error.HResult.ToString("X8"));
                        failedWith = error.Message;
                        watchedWindow = IntPtr.Zero;
                        covers = Rectangle.Empty;
                        ReactionGame = Rectangle.Empty;
                        current = null;
                        before = after = null;
                        live = false;
                        listening = 0;
                        if (ears != null) { try { ears.Dispose(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); } ears = null; }
                        sense.Reset();
                        Thread.Sleep(1000);
                        try { frames.Release(); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                    }
                }
            }
            finally
            {
                frames.Close("switched off");
                if (ears != null) ears.Dispose();
            }
        }
    }
}
