using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe
    {
        private readonly Dictionary<Control, SettingHint> hints = new Dictionary<Control, SettingHint>();
        private readonly List<SettingHint> hintRows = new List<SettingHint>();
        internal bool HuskTip { get { return hints.ContainsKey(huskMode); } }
        internal bool SuggestionHints { get { return hints.ContainsKey(notesKey) && hints.ContainsKey(memoriesKey) && hints.ContainsKey(popTimes) && hints.ContainsKey(gameNotes) && hints.ContainsKey(miniGames); } }
        internal string SpeakerTip { get { return speakers.AccessibleDescription; } }
        internal string ScreenTip { get { return screens.AccessibleDescription; } }
        private string screenNote;
        internal string ScreenNoteText { get { return screenNote; } }

        internal void ScreenNote(string text)
        {
            if (screenNote == text) return;
            screenNote = text;
            DescribeHints();
            if (waitingHint != null && waitingHint.Control == screens) DismissHint();
        }

        // A tip's first sentence, for a tip that adds one of its own and must stay within six lines.
        private static string FirstSentence(string text)
        {
            int end = text.IndexOf(". ", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end + 1);
        }

        // Her Hide or Show key's tip: its whole words as the title (HintFacts puts her name in its facts).
        private void NameHint()
        {
            SettingHint hint;
            if (!hints.TryGetValue(showHide, out hint) || hint.Topic == null) return;
            hint.Title = showHide.Text;
            using (Font ink = HintCard.Ink(Unit()))
                hint.Text = HintCard.Brief(HintFacts(hint), ink, Math.Max(1, Scaled(332)), 6);
            DescribeHint(hint);
        }

        private string HintFacts(SettingHint hint)
        {
            // Her shown name in every tip, never the source's Capri.
            if (hint.Exact != null) return Brain.AsHer(hint.Exact);
            if (hint.Control == showHide) return Brain.AsHer(hint.Topic.Facts);
            return Brain.AsHer(hint.Control == screens && screenNote != null ? screenNote + " " + HintCard.Unpathed(hint.Topic.Facts) : hint.Topic.Facts);
        }

        private readonly Clock.Ticker hintDelay = new Clock.Ticker("tip delay") { Interval = 400 };
        private HintCard hintCard;
        private SettingHint waitingHint, overHint, dismissedHint;
        private bool mouseHint, nonClientHint;
        // While the tips smoke runs, only the pointer moves it sends count: a real pointer resting over the Mainframe would open the
        // tip under it instead.
        private bool tipsDriven, tipSent;
        // While a check drives the tips, what last put one away, so a tip that never shows says why.
        private string hintDropped, hintRefused;
        private IntPtr hintMouseWindow;

        [StructLayout(LayoutKind.Sequential)]
        private struct HintMouseTrack
        {
            internal int Size, Flags;
            internal IntPtr Window;
            internal int Time;
        }

        [DllImport("user32.dll")]
        private static extern bool TrackMouseEvent(ref HintMouseTrack track);

        private sealed class SettingHint
        {
            internal Control Control, Label;
            internal SelfKnow.Topic Topic;
            internal string Title, Text;
            // A tip that's exactly these words, with no heading, instead of her help on the setting.
            internal string Exact;

            internal Rectangle Bounds
            {
                get
                {
                    Rectangle bounds = Control.RectangleToScreen(Control.ClientRectangle);
                    return Label != null && Label.Visible ? Rectangle.Union(bounds, Label.RectangleToScreen(Label.ClientRectangle)) : bounds;
                }
            }
        }

        private void Explain(Control control, string label, string file = "Mainframe.cs", Control name = null, string title = null)
        {
            SelfKnow.Topic topic = SelfKnow.Setting(file, label);
            if (topic == null) return;
            SettingHint hint;
            if (!hints.TryGetValue(control, out hint))
            {
                hint = new SettingHint { Control = control, Label = name };
                hintRows.Add(hint);
                WatchHint(control, hint);
            }
            if (name != null) { hint.Label = name; hints[name] = hint; }
            hint.Topic = topic;
            hint.Title = title ?? (control.Text.Length > 0 ? control.Text : topic.Name);
            // By its source name too: a row showing her name, such as Listen for Neon, keeps its own words.
            string own = SwitchTip(control, hint.Title) ?? SwitchTip(control, label);
            if (own != null) hint.Exact = own;
            // While she starts, a tip's words are fitted later, a few at a time once she is up: fitted here, the
            // Mainframe's 377 tips held her start up by a second.
            if (Boot.Running) { hint.Text = null; DescribeLater(hint); return; }
            using (Font ink = HintCard.Ink(Unit()))
                hint.Text = HintCard.Brief(HintFacts(hint), ink, Math.Max(1, Scaled(332)), 6);
            DescribeHint(hint);
        }

        // A tip that's exactly these words instead of her help on the setting; nothing changes without words.
        private void ExactTip(Control control, string words)
        {
            SettingHint hint;
            if (string.IsNullOrEmpty(words) || !hints.TryGetValue(control, out hint)) return;
            hint.Exact = words;
            hint.Text = null;
            if (!Boot.Running) HintText(hint);
        }

#if CHECKS
        // For the checks: every switch's tip on her pages, its title and words, to be read against what the switch does.
        internal List<string> SwitchTips()
        {
            List<string> rows = new List<string>();
            foreach (SettingHint hint in hintRows)
                if (hint.Control is Toggle && hint.Topic != null) rows.Add("page\t" + Brain.AsHer(hint.Title) + "\t\t" + HintFacts(hint));
            return rows;
        }
#endif

        private readonly Queue<SettingHint> undescribed = new Queue<SettingHint>();

        // Tips whose words are still to be fitted, for the shots run to see they all were.
        internal int TipsWaiting { get { int waiting = 0; foreach (SettingHint hint in hintRows) if (hint.Text == null && hint.Topic != null) waiting++; return waiting; } }
        private Clock.Ticker describing;

        private void DescribeLater(SettingHint hint)
        {
            undescribed.Enqueue(hint);
            if (describing != null) return;
            describing = new Clock.Ticker("tips fitted") { Interval = 40 };
            describing.Tick += delegate
            {
                if (Boot.Running) return;
                for (int done = 0; done < 8 && undescribed.Count > 0; done++) HintText(undescribed.Dequeue());
                if (undescribed.Count > 0) return;
                describing.Dispose();
                describing = null;
            };
            describing.Start();
        }

        // A tip's words, fitted now if they are still waiting.
        private string HintText(SettingHint hint)
        {
            if (hint.Text != null || hint.Topic == null) return hint.Text;
            using (Font ink = HintCard.Ink(Unit()))
                hint.Text = HintCard.Brief(HintFacts(hint), ink, Math.Max(1, Scaled(332)), 6);
            DescribeHint(hint);
            return hint.Text;
        }

        private void WatchHint(Control control, SettingHint hint)
        {
            hints[control] = hint;
            control.GotFocus += delegate
            {
                if (Control.MouseButtons != MouseButtons.None) return;
                dismissedHint = null;
                QueueHint(hint, false);
            };
            control.Leave += delegate { if (waitingHint == hint && !mouseHint) DismissHint(); };
            control.Click += delegate { dismissedHint = hint; DismissHint(); };
            control.VisibleChanged += delegate { if (!control.Visible && waitingHint == hint) DismissHint(); };
            control.LocationChanged += delegate { if (waitingHint == hint) DismissHint(); };
            foreach (Control child in control.Controls) WatchHint(child, hint);
        }

        private void ForgetOptionHint(Control control)
        {
            SettingHint hint;
            if (!hints.TryGetValue(control, out hint)) return;
            if (waitingHint == hint) DismissHint();
            if (overHint == hint) overHint = null;
            if (dismissedHint == hint) dismissedHint = null;
            hintRows.Remove(hint);
            foreach (Control key in new List<Control>(hints.Keys))
                if (hints[key] == hint) hints.Remove(key);
        }

        private void PrepareHints()
        {
            Explain(minimize, "Minimize");
            Explain(close, "Close");
            Explain(more, "Settings", "Mainframe.cs", null, "Settings / Back");
            Explain(advancedKey, "Setup", "Mainframe.cs", null, "Setup");
            Explain(models, "Brain model", "Mainframe.cs", null, "Brain model");
            Explain(refresh, "Refresh");
            Explain(provider, "Provider", "Mainframe.cs", null, "Provider");
            Explain(refreshAll, "Refresh providers", "Mainframe.cs", null, "Refresh providers");
            ExplainTools();
            Explain(convoPick, "Conversation brain", "Mainframe.cs", null, "Conversation brain");
            Explain(convoGet, "Conversation brain", "Mainframe.cs", null, "Get it");
            Explain(convoSwitch, "Conversation brain", "Mainframe.cs", null, "Conversation brain");
            Explain(freeKey, "Free key", "Mainframe.cs", null, "Free key providers");
            Explain(planKey, "My plan", "Mainframe.cs", null, "My plan");
            Explain(setup, "Set up her brain", "Mainframe.cs", hint, "Set up her brain");
            for (int i = 0; i < rungs.Length; i++) Explain(rungs[i], i == 2 ? "MAX INTELLIGENCE" : i == 1 ? "MEDIUM INTELLIGENCE" : "NORMAL");
            Explain(offRung, "No AI");
            Explain(textEntry, "NVIDIA, Google AI Studio (Gemini) or OpenRouter API key", "Mainframe.cs", null, "Brain API key");
            Explain(textConnect, "NVIDIA, Google AI Studio (Gemini) or OpenRouter API key", "Mainframe.cs", null, "Connect / Forget brain key");
            Explain(movePaid, "Move key to MAX INTELLIGENCE");
            for (int i = 0; i < voiceRungs.Length; i++) Explain(voiceRungs[i], i == 0 ? "OFF" : i == 1 ? "PREBUILT LOCAL" : i == 2 ? "CUSTOM LOCAL" : "Cloud voice service");
            Explain(setUpModel, "CUSTOM LOCAL", "Mainframe.cs", null, "Set up your voice model");
            Explain(customVoice, "CUSTOM LOCAL", "Mainframe.cs", null, "Your voice model");
            Explain(keyHelp, "Setup guide");
            Explain(cloudPick, "Cloud voice service", "Mainframe.cs", null, "Cloud voice service");
            Explain(cloudVoice, "Cloud voice service", "Mainframe.cs", null, "Cloud voice setup");
            Explain(keyEntry, "ElevenLabs API key", "Mainframe.cs", null, "ElevenLabs API key");
            Explain(connect, "ElevenLabs API key", "Mainframe.cs", null, "Connect / Forget voice key");
            Explain(voiceEntry, "ElevenLabs voice ID", "Mainframe.cs", null, "Voice ID");
            Explain(speechModels, "Default model", "Mainframe.cs", null, "Speech model");
            Explain(freeVoices, "Free voice: Her own", "Mainframe.cs", null, "Free voice style");
            Explain(freeSetup, "Get free voice");
            Explain(mics, "Mic: default", "Mainframe.cs", null, "Microphone");
            Explain(speakers, "Her speaker", "Mainframe.cs", null, "Her speaker");
            Explain(screens, "Screens", "Mainframe.cs", FindHintLabel("Screens"), "Screens to watch");
            Explain(shortcut, "KEYS >", "Mainframe.cs", null, "Talk key");
            Explain(muteShortcut, "Mic: default", "Mainframe.cs", null, "Mute mic key");
            Explain(voiceNote, "Mic: default", "Mainframe.cs", null, "Voice status");
            foreach (Key fix in hearingFixes) Explain(fix, "Hearing status", "Mainframe.cs", null, "Hearing fix");
            Explain(hearingChoice, "Hearing engine", "Mainframe.cs", null, "Hearing");
            Explain(answers, "She answers in", "Mainframe.cs", null, "She answers in");
            Explain(micLoudness, "Her voice in your mic: loudness", "Mainframe.cs", micLoudnessName, "Her voice in your mic: loudness");
            Explain(micMeter, "Mic sensitivity", "Mainframe.cs", micMeterName, "Mic sensitivity");
            Explain(micAuto, "Mic sensitivity", "Mainframe.cs", null, "Mic sensitivity: Auto");
            Explain(micModeKey, "Mic mode", "Mainframe.cs", null, "Mic mode");
            Explain(mixInput, "Her voice in your mic", "Mainframe.cs", null, "Mic input");
            Explain(mixOutput, "Her voice in your mic", "Mainframe.cs", null, "Mic output");
            Explain(showHide, "Hide DesktopNeon", "Mainframe.cs", null, "Hide / Show DesktopNeon");
            NameHint();
            Explain(perch, "Ride cursor", "Mainframe.cs", null, "Ride cursor / Hop off");
            Explain(notesKey, "MD editor");
            Explain(filesKey, "MD editor", "Mainframe.cs", null, "Her folder");
            Explain(memoriesKey, "Remember our chats", "Mainframe.cs", null, "Her memories");
            Explain(gifsKey, "Her GIFs", "Mainframe.cs", null, "Her GIFs");
            Explain(popTimes, "Pop-ins", "Mainframe.cs", null, "Pop-in times");
            Explain(dangerAsk, "Uninstall DesktopNeon", "Mainframe.cs", null, "Uninstall DesktopNeon");
            Explain(dangerConfirm, "Uninstall DesktopNeon", "Mainframe.cs", null, "Confirm");
            Explain(gameNotes, "game_notes", "Hands.cs", null, "Game controls");
            Explain(miniGames, "mini_game", "Hands.cs", null, "Mini-games");
            Explain(languages, "I speak", "Mainframe.cs", FindHintLabel("I speak"), "I speak");
            Explain(nickname, "What should she call you?", "Mainframe.cs", FindHintLabel("What should she call you?"), "What should she call you?");
            Explain(pronouns, "Pronouns", "Mainframe.cs", null, "Pronouns");
            Explain(layersKey, "Voice layers", "Mainframe.cs", null, "Layers");
            layersKey.StateValue = true;
            Explain(remoteKey, "Remote", "MainframeRemote.cs", null, "DesktopNeon Remote");
            Explain(personalityKey, "Personality editor", "Mainframe.cs", null, "Her personality");
            Explain(huskMode, "Code/Husk Mode", "Mainframe.cs", FindHintLabel("Code/Husk Mode"), "Code/Husk Mode");
            Explain(thinkingLevel, "Thinking", "Mainframe.cs", FindHintLabel("Thinking"), "Thinking");
            Explain(thinkingExtra, "Extra request JSON", "Mainframe.cs", FindHintLabel("Extra request JSON"), "Extra request JSON");
            Control[] bindings = { talkKeys, muteKeys, typeKeys, hideKeys, pushKeys, gameKeys, confirmKeys, cancelKeys, clearKeys };
            string[] names = { "Talk key", "Mic toggle key", "Type key", "Hide / Show key", "Push to talk key", "Gaming Mode key", "Confirm keys", "Cancel keys", "Turn this key off" };
            for (int i = 0; i < bindings.Length; i++) Explain(bindings[i], i == 4 ? "Push to talk: not set" : "KEYS >", "Mainframe.cs", null, names[i]);
            Explain(quietKeys, "Quiet: Ctrl + Alt + P", "Mainframe.cs", null, "Quiet key");
            Explain(frameKeys, "Mainframe: Ctrl + Alt + M", "Mainframe.cs", null, "Mainframe key");
            Explain(custom, "Custom model name", "Mainframe.cs", null, "Custom model name");
            Explain(resourcesKey, "Resources", "MainframeSystem.cs", null, "Resources");
            Explain(abliterated, "Abliterated updates");
            Explain(onlineFallback, "Online fallback", "Mainframe.cs", null, "Online fallback");
            Explain(localFallback, "Local fallback", "Mainframe.cs", null, "Local fallback");
            Explain(fallbackRefresh, "Fallback list", "Mainframe.cs", FindHintLabel("Fallback list"), "Fallback list");
            Explain(fallbackBrain, "Fallback brain", "Mainframe.cs", FindHintLabel("Fallback brain"), "Fallback brain");
            Explain(cloudLight, "Brains in use", "Mainframe.cs", FindHintLabel("Brains in use"), "Brains in use");
            Explain(localLight, "Brains in use", "Mainframe.cs", null, "Brains in use");
            Explain(cloudPriority, "Local priority", "Mainframe.cs", FindHintLabel("Local priority"), "Local priority");
            Explain(localPriority, "Local priority", "Mainframe.cs", null, "Local priority");
            Explain(security, "SECURITY >", "Mainframe.cs", null, "Security");
            Explain(checkIns, "Check in on me");
            Explain(jealousAIs, "Jealous of other AIs");
            Explain(closeAIs, "Close other AIs for me");
            Explain(jealousApps, "Apps she may close");
            for (int i = 0; i < careTimes.Length; i++) Explain(careTimes[i], Care.Names[i], "Care.cs", null, Care.Names[i] + " time");
            Explain(clipChoose, "Save folder", "Mainframe.cs", FindHintLabel("Save folder"), "Save folder");
            Explain(clipsFolder, "Save folder", "Mainframe.cs", null, "Open clips folder");
            foreach (Group group in pickGroups) Explain(group.Pick, group.Name, "SettingsGroups.cs", null, group.Name + " settings");
            // Lachy's line is the whole tip here. What the setting does is in SelfKnow, for when they ask her.
            hints[legacyStand].Exact = Mods.LegacyTip;
            hints[legacyStand].Title = "";
            // One sentence is the whole tip for Save Mainframe position; what it does is in SelfKnow.
            hints[rememberPanel].Exact = PanelTip;
            hints[rememberPanel].Title = "";
            // Instant reflex's tip is its alt text word for word; what it does is in SelfKnow.
            hints[instantReflex].Exact = instantReflex.AccessibleName;
            // Perch's cost past 30 fps is in its tip, after what it does.
            SettingHint perchTip;
            if (hints.TryGetValue(perchFps, out perchTip) && perchTip.Topic != null) perchTip.Exact = FirstSentence(HintCard.Unpathed(perchTip.Topic.Facts)) + " " + PerchCost;
            // VB-CABLE's credit is in Get VB-CABLE's own tip, after what the key does.
            SettingHint cableTip;
            if (hints.TryGetValue(cableKey, out cableTip)) cableTip.Exact = (Packaged.Is ? "Opens VB-Audio's page to get VB-CABLE." : "Opens VB-Audio's setup for VB-CABLE; click Install Driver in it.") + " " + CableSetup.Credit;
            Explain(customColours, "Custom colours");
            hintDelay.Tick += delegate { ShowHint(); };
            // Words cut short show whole in her tip card while the pointer stays on them, in every window of hers.
            CutWords.Tip = delegate(Control control, string text) { TipAt(control, "", text); };
            CutWords.Untip = DismissHint;
            Deactivate += delegate { DismissHint(); };
            VisibleChanged += delegate { if (!Visible) DismissHint(); };
            Resize += delegate { DismissHint(); };
            DescribeHints();
        }

        private Control FindHintLabel(string text)
        {
            foreach (Control control in Controls) if (control is Label && control.Text == text) return control;
            return null;
        }

        private void DescribeHint(SettingHint hint)
        {
            foreach (KeyValuePair<Control, SettingHint> entry in hints)
                if (entry.Value == hint) entry.Key.AccessibleDescription = hint.Text;
        }

        private void DescribeHints()
        {
            // At the first layout while she starts, refitted after she is up like the rest.
            if (Boot.Running)
            {
                foreach (SettingHint hint in hintRows) if (hint.Topic != null) { hint.Text = null; DescribeLater(hint); }
                return;
            }
            using (Font ink = HintCard.Ink(Unit()))
                foreach (SettingHint hint in hintRows)
                {
                    hint.Text = HintCard.Brief(HintFacts(hint), ink, Math.Max(1, Scaled(332)), 6);
                    DescribeHint(hint);
                }
        }

        private bool HintShows(SettingHint hint)
        {
            return hint.Control.Visible && !Hidden(hint.Control) && ClientRectangle.IntersectsWith(hint.Control.Bounds) && Visible && WindowState != FormWindowState.Minimized;
        }

        private SettingHint HintAt(Point point)
        {
            foreach (SettingHint hint in hintRows) if (HintShows(hint) && hint.Bounds.Contains(point)) return hint;
            return null;
        }

        private void HoverHint(Point point)
        {
            SettingHint over = HintAt(point);
            if (over != overHint)
            {
                overHint = over;
                dismissedHint = null;
            }
            if (over == null) { DismissHint(); return; }
            QueueHint(over, true);
        }

        private void QueueHint(SettingHint hint, bool mouse)
        {
            if (hint == dismissedHint || !HintShows(hint) || Control.MouseButtons != MouseButtons.None) return;
            if (waitingHint == hint && mouseHint == mouse) return;
            DismissHint();
            waitingHint = hint;
            mouseHint = mouse;
            hintDelay.Start();
        }

        private void ShowHint()
        {
            hintDelay.Stop();
            SettingHint hint = waitingHint;
            if (hint == null || !HintShows(hint) || Control.MouseButtons != MouseButtons.None || (mouseHint ? overHint != hint : !hint.Control.ContainsFocus))
            {
                if (tipsDriven) hintRefused = hint == null ? "no tip waiting" : !HintShows(hint) ? "its control not showing" : Control.MouseButtons != MouseButtons.None ? "a button held" : "the pointer or focus moved off";
                DismissHint();
                return;
            }
            if (hintCard == null || hintCard.IsDisposed) hintCard = new HintCard();
            Rectangle area = Screen.FromRectangle(hint.Bounds).WorkingArea;
            if (!hintCard.Place(Brain.AsHer(hint.Title), HintFacts(hint), Unit(), hint.Bounds, area))
            {
                if (tipsDriven) hintRefused = "no room beside " + hint.Bounds + " in " + area;
                DismissHint();
                return;
            }
            hint.Text = hintCard.Body;
            DescribeHint(hint);
            hintCard.Show(this);
        }

        // Her tip card beside a control with these words: a tip about the thing shown there rather than a setting of hers.
        internal void TipAt(Control control, string title, string facts)
        {
            DismissHint();
            if (hintCard == null || hintCard.IsDisposed) hintCard = new HintCard();
            if (!hintCard.Place(title, string.IsNullOrEmpty(facts) ? title : facts, Unit(), control.RectangleToScreen(control.ClientRectangle), Fits.Area(control))) return;
            hintCard.Show(this);
        }

        // Whether a hint card is on screen, so Esc closes that before it steps back out of the Mainframe.
        private bool HintUp { get { return hintCard != null && !hintCard.IsDisposed && hintCard.Visible; } }

        private void DismissHint()
        {
            if (tipsDriven && (waitingHint != null || HintUp))
            {
                System.Diagnostics.StackTrace trail = new System.Diagnostics.StackTrace(1, false);
                List<string> callers = new List<string>();
                for (int i = 0; i < Math.Min(3, trail.FrameCount); i++) callers.Add(trail.GetFrame(i).GetMethod().Name);
                hintDropped = string.Join(" < ", callers.ToArray());
            }
            hintDelay.Stop();
            waitingHint = null;
            if (hintCard != null && !hintCard.IsDisposed) hintCard.Hide();
        }

        private void FilterHints(ref Message message)
        {
            if (tipsDriven && !tipSent && (message.Msg == 0x0200 || message.Msg == 0x00A0 || message.Msg == 0x02A3 || message.Msg == 0x02A2)) return;
            if (message.Msg == 0x0200 || message.Msg == 0x00A0)
            {
                Control control = Control.FromChildHandle(message.HWnd);
                if (control != null && control.FindForm() == this)
                {
                    hintMouseWindow = message.HWnd;
                    nonClientHint = message.Msg == 0x00A0;
                    long at = message.LParam.ToInt64();
                    Point point = new Point((short)(at & 0xFFFF), (short)((at >> 16) & 0xFFFF));
                    if (message.Msg == 0x00A0)
                    {
                        HintMouseTrack track = new HintMouseTrack { Size = Marshal.SizeOf(typeof(HintMouseTrack)), Flags = 0x12, Window = message.HWnd };
                        TrackMouseEvent(ref track);
                    }
                    HoverHint(message.Msg == 0x00A0 ? point : control.PointToScreen(point));
                }
                else if (mouseHint) { overHint = null; DismissHint(); }
            }
            else if (message.Msg == 0x02A3 || message.Msg == 0x02A2)
            {
                if (message.HWnd != hintMouseWindow || (message.Msg == 0x02A2) != nonClientHint) return;
                overHint = null;
                DismissHint();
            }
            else if (message.Msg == 0x0201 || message.Msg == 0x0204 || message.Msg == 0x0207 || message.Msg == 0x020B || message.Msg == 0x00A1 || message.Msg == 0x00A4 || message.Msg == 0x00A7 || message.Msg == 0x00AB || message.Msg == 0x020A || message.Msg == 0x020E || ((message.Msg == 0x0100 || message.Msg == 0x0104) && (Keys)message.WParam.ToInt32() == Keys.Escape))
            {
                dismissedHint = waitingHint ?? overHint;
                DismissHint();
            }
        }

        private void DisposeHints()
        {
            hintDelay.Dispose();
            if (hintCard != null) hintCard.Dispose();
        }

        internal sealed class HintCard : Form, LookWindow
        {
            private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;
            private Font titleFont, bodyFont;
            private float scale;
            private Rectangle titleBox, bodyBox;
            private string title;
            internal string Body;
            internal string Heading { get { return title; } }

            internal HintCard()
            {
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                AutoScaleMode = AutoScaleMode.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                BackColor = Neon.Ground;
                AccessibleRole = AccessibleRole.ToolTip;
                DoubleBuffered = true;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams value = base.CreateParams;
                    value.ExStyle |= 0x08000080;
                    return value;
                }
            }

            internal static Font Ink(float scale)
            {
                using (Font font = Type(9.5f)) return new Font(font.FontFamily, font.SizeInPoints * 96f / 72f * scale, font.Style, GraphicsUnit.Pixel);
            }

            private static Size Measure(string text, Font font, int width)
            {
                return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), Wrap);
            }

            // Her answers lead with where a setting lives, like "Mainframe > Settings > VOICE > Volume ...", which a tip beside
            // that setting doesn't need.
            private static readonly Regex Breadcrumb = new Regex(@"^Mainframe(?: > (?:Settings|Simple Settings|Advanced Settings|[A-Z][A-Z &-]+))* > ");

            internal static string Unpathed(string facts)
            {
                string text = Breadcrumb.Replace(facts ?? "", "", 1);
                return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
            }

            internal static string Brief(string facts, Font font, int width, int lines)
            {
                facts = Unpathed(facts);
                int height = font.Height * Math.Max(1, lines);
                if (Measure(facts, font, width).Height <= height) return facts;
                const string more = " Ask her for more";
                string kept = "";
                foreach (Match sentence in Regex.Matches(facts, @".+?(?:[.!?](?=\s+[A-Z]|$)|$)"))
                {
                    string next = facts.Substring(0, sentence.Index + sentence.Length).Trim();
                    if (Measure(next + more, font, width).Height > height) break;
                    kept = next;
                }
                if (kept.Length == 0)
                {
                    foreach (Match word in Regex.Matches(facts, @"\S+"))
                    {
                        string next = facts.Substring(0, word.Index + word.Length).TrimEnd();
                        if (Measure(next + "..." + more, font, width).Height > height) break;
                        kept = next;
                    }
                    if (kept.Length > 0) kept += "...";
                }
                return kept.Length > 0 ? kept + more : more.TrimStart();
            }

            private bool Fit(string name, string facts, float unit, Size room)
            {
                scale = unit;
                if (titleFont != null) titleFont.Dispose();
                if (bodyFont != null) bodyFont.Dispose();
                bodyFont = Ink(unit);
                using (Font font = Type(10f, true)) titleFont = new Font(font.FontFamily, font.SizeInPoints * 96f / 72f * unit, font.Style, GraphicsUnit.Pixel);
                int padding = (int)Math.Ceiling(14 * unit), gap = (int)Math.Ceiling(7 * unit);
                int width = Math.Min((int)Math.Round(360 * unit), room.Width), inside = width - padding * 2;
                if (inside < bodyFont.Height * 3) return false;
                title = name;
                bool headed = name.Length > 0;
                if (!headed) gap = 0;
                int titleHeight = headed ? Measure(name, titleFont, inside).Height : 0;
                int lines = Math.Min(6, (room.Height - padding * 2 - gap - titleHeight) / bodyFont.Height);
                if (lines < 1) return false;
                Body = Brief(facts, bodyFont, inside, lines);
                if (Body == "Ask her for more") return false;
                int bodyHeight = Measure(Body, bodyFont, inside).Height;
                if (bodyHeight + titleHeight + gap + padding * 2 > room.Height) return false;
                titleBox = new Rectangle(padding, padding, inside, titleHeight);
                bodyBox = new Rectangle(padding, titleBox.Bottom + gap, inside, bodyHeight);
                // A card with no heading is only as wide as its words.
                ClientSize = new Size(headed ? width : Math.Min(width, Measure(Body, bodyFont, inside).Width + padding * 2), bodyBox.Bottom + padding);
                AccessibleName = headed ? title : Body;
                AccessibleDescription = Body;
                Neon.Clip(this, 9 * unit, 3 * unit);
                return true;
            }

            internal bool Place(string name, string facts, float unit, Rectangle control, Rectangle area)
            {
                int gap = Math.Max(4, (int)Math.Round(8 * unit));
                Rectangle[] rooms =
                {
                    Rectangle.FromLTRB(Math.Min(area.Right, control.Right + gap), area.Top, area.Right, area.Bottom),
                    Rectangle.FromLTRB(area.Left, area.Top, Math.Max(area.Left, control.Left - gap), area.Bottom),
                    Rectangle.FromLTRB(area.Left, Math.Min(area.Bottom, control.Bottom + gap), area.Right, area.Bottom),
                    Rectangle.FromLTRB(area.Left, area.Top, area.Right, Math.Max(area.Top, control.Top - gap))
                };
                for (int pass = 0; pass < 2; pass++)
                    for (int side = 0; side < rooms.Length; side++)
                    {
                        Rectangle room = rooms[side];
                        if (pass == 0 && room.Width < Math.Min((int)Math.Round(360 * unit), area.Width)) continue;
                        if (!Fit(name, facts, unit, room.Size)) continue;
                        int x = side == 0 ? room.Left : side == 1 ? room.Right - Width : Math.Max(room.Left, Math.Min(control.Left, room.Right - Width));
                        int y = side == 2 ? room.Top : side == 3 ? room.Bottom - Height : Math.Max(room.Top, Math.Min(control.Top, room.Bottom - Height));
                        Location = new Point(x, y);
                        if (area.Contains(Bounds) && !Bounds.IntersectsWith(control)) return true;
                    }
                return false;
            }

            internal bool Place(string name, float unit, Rectangle control, Rectangle area)
            {
                scale = unit;
                if (titleFont != null) titleFont.Dispose();
                if (bodyFont != null) bodyFont.Dispose();
                titleFont = Neon.Type(10f * 96f / 72f * unit, true, GraphicsUnit.Pixel);
                bodyFont = Ink(unit);
                title = name;
                Body = "";
                int pad = (int)Math.Ceiling(12 * unit), gap = (int)Math.Ceiling(8 * unit);
                // Measured with no width, a title wraps after every letter, which squashed the call panel's tips (Lachy).
                Size words = Measure(name, titleFont, Math.Min((int)Math.Round(360 * unit), area.Width) - pad * 2);
                titleBox = new Rectangle(pad, pad, words.Width, words.Height);
                bodyBox = Rectangle.Empty;
                ClientSize = new Size(words.Width + pad * 2, words.Height + pad * 2);
                int x = Math.Max(area.Left, Math.Min(control.Left, area.Right - Width));
                int y = control.Bottom + gap;
                if (y + Height > area.Bottom) y = control.Top - gap - Height;
                Location = new Point(x, Math.Max(area.Top, y));
                AccessibleName = title;
                AccessibleDescription = title;
                Neon.Clip(this, 9 * unit, 3 * unit);
                return area.Contains(Bounds) && !Bounds.IntersectsWith(control);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; }
                if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Neon.Ground);
                Neon.Frame(e.Graphics, ClientSize, scale, 9 * scale, 3 * scale, 12 * scale, 5 * scale);
                TextRenderer.DrawText(e.Graphics, title, titleFont, titleBox, Neon.Rose, Wrap);
                TextRenderer.DrawText(e.Graphics, Body, bodyFont, bodyBox, Neon.White, Wrap);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (titleFont != null) titleFont.Dispose();
                    if (bodyFont != null) bodyFont.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
