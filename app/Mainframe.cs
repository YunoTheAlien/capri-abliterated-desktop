using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Mainframe : Form, IMessageFilter, LookWindow
    {
        // Her Mainframe's look (Lachy): near black with a wine glow, sections on dark bands under a teal rule, names in
        // red, values in cyan, boxes with clipped corners. Colours come from Neon, shared with her menus, type box,
        // installer and notices.
        private static Color Ground { get { return Neon.Ground; } }
        private static Color Glow { get { return Neon.Glow; } }
        private static Color Band { get { return Neon.Band; } }
        private static Color Rule { get { return Neon.Rule; } }
        private static Color Rose { get { return Neon.Rose; } }
        private static Color White { get { return Neon.White; } }
        private static Color Faint { get { return Neon.Faint; } }
        private static Color Field { get { return Neon.Field; } }
        private static Color Hover { get { return Neon.Hover; } }
        private static Color Pressed { get { return Neon.Pressed; } }
        private static Color Edge { get { return Neon.Edge; } }
        private static Color Hot { get { return Neon.Hot; } }
        private static Color Cyan { get { return Neon.Cyan; } }
        private static Color Deep { get { return Neon.Deep; } }
        private static Color DeepEdge { get { return Neon.DeepEdge; } }
        private static Color OnInk { get { return Neon.OnInk; } }
        private static Color Dash { get { return Neon.Dash; } }
        private static Color Lit { get { return Neon.Lit; } }
        private static Color Brim { get { return Neon.Brim; } }
        private static Color Well { get { return Neon.Well; } }
        private static Color WellEdge { get { return Neon.WellEdge; } }
        // Bahnschrift, Windows' own DIN-style face, in its semi-condensed cuts and the condensed bold of her title. Windows
        // before 10's 2017 update doesn't have it, so there she keeps her Share Tech Mono.
        private static readonly FontFamily Plain = Family("Bahnschrift SemiCondensed");
        private static readonly FontFamily Heavy = Family("Bahnschrift SemiBold SemiConden");
        private static readonly FontFamily Narrow = Family("Bahnschrift SemiBold Condensed");
        private const int Wide = 380;
        private const int Tall = 788;
        private static readonly int[] Gaps = { 10, 15, 30, 60, 90, 120, 180, 300, 600 };
        private static readonly string[] GapNames = { "10 s", "15 s", "30 s", "1 min", "1.5 min", "2 min", "3 min", "5 min", "10 min" };
        private const int SetupHeight = 118;
        // The left column is the taller one, and CLIPS' note at its foot sets this, with Free voice in games showing.
        private const int PageTall = 2048;
        // Settings scrolls at this height rather than filling a tall screen (Lachy).
        private const int MostView = 820;
        // Settings opens a second column to the right, so every setting shows at once.
        private const int Column = 380;
        private const int Far = 30000;
        private static readonly string[] PerchNames = Array.ConvertAll(Companion.PerchRates, rate => rate + " fps");
        // Her voice's pitch in semitones, and her speed.
        private static readonly string[] PitchNames = { "-6", "-5", "-4", "-3", "-2", "-1", "Normal", "+1", "+2", "+3", "+4", "+5", "+6" };
        private static readonly int[] Paces = { 70, 80, 90, 100, 110, 120, 130, 140, 150 };
        private static readonly string[] PaceNames = { "0.7x", "0.8x", "0.9x", "Normal", "1.1x", "1.2x", "1.3x", "1.4x", "1.5x" };
        // Her robot and glitch, with small steps at the subtle end.
        private static readonly int[] Amounts = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        private static readonly string[] AmountNames = { "Off", "5%", "10%", "15%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private static readonly int[] Volumes = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 125, 150 };
        private static readonly string[] VolumeNames = { "Mute", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%" };
        private static readonly string[] MicLevels = { "50%", "60%", "70%", "80%", "90%", "100%", "110%", "120%", "130%", "140%", "150%", "160%", "170%", "180%", "190%", "200%" };
        // These two are read by index against each other and the slider is built from the names, so they
        // must stay the same length. Adding a step without a name stopped the slider at the old last one
        // and threw on any size past it.
        private static readonly int[] SizeSteps = { 140, 170, 200, 240, 280, 320, 380, 440, 500, 560, 692, 1038 };
        private static readonly string[] SizeNames = { "Tiny", "Small", "Small+", "Medium", "Medium+", "Large", "Large+", "Huge", "Huge+", "Giant", "Double", "Triple" };
        private static readonly int[] Sleeps = { 0, 60, 120, 300, 600, 1800 };
        private static readonly string[] SleepNames = { "Never", "1 min", "2 min", "5 min", "10 min", "30 min" };
        private static readonly string[] PopNames = { "Rarely", "Sometimes", "Often" };
        private static readonly string[] SaverNames = { "Off", "In games", "Always" };
        private static readonly string[] BubbleNames = { "Quick", "Normal", "Long" };
        private static readonly string[] ListenWindowNames = { "5 s", "10 s", "15 s", "20 s", "30 s", "45 s", "1 min" };
        private Slider listenWindow;
        private Readout listenWindowName;
        private static readonly string[] SoundNames = { "Off", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" };
        private static readonly string[] WanderNames = { "Off", "Rarely", "Sometimes", "Often", "Restless" };
        private static readonly string[] Lengths = { "Short", "Medium", "Long" };
        private static readonly int[] Recalls = { 8, 16, 32 };
        private static readonly string[] MemoryNames = { "Auto", "4K", "8K", "16K", "32K", "64K" };
        private static readonly string[] ReplyNames = { "Auto", "256", "2K", "8K" };
        private const int VoiceHeight = 392;
        // Resources sits in its own row under BRAIN, and VOICE and everything after it sit that row lower.
        private const int ResourcesAt = 181, ResourcesRow = 32;
        // While her free voice or ears download, a row with the brain setup's dotted bar opens here and pushes the rest down.
        private const int InstallAt = 535;
        // The talk key's line, under the mute key's and over the free voice's note.
        private const int TalkKeyAt = 521;
        private const int InstallRow = 40;
        // CLOUD VOICE's row: its service, then ElevenLabs' key or the other service's panel. Unless ElevenLabs is picked with a
        // key saved, one row under it folds away and the rest moves up; under the other rows, this one folds away instead.
        private const int KeyAt = 310;
        // The four voice sliders that moved into the voice window, and the room they used to take.
        private const int KeyFold = 36;
        private const int HearingFixAt = 474;
        private const int HearingFixRow = 35;
        // BRAIN's rungs and key row spaced as one block: rungs 24 apart from RungTop, a clear gap under them for the
        // key box, a smaller one above its warning. KeyRow follows whichever rows show, and the panel grows to match.
        private const int RungTop = 184;
        private const int RungTall = 24;
        private const int RungsEnd = RungTop + RungTall * 3;
        private const int KeyBoxAt = RungsEnd + 14;
        private const int KeyBoxTall = 28;
        private const int FreeWarnAt = KeyBoxAt + KeyBoxTall + 10;
        private const int FreeWarnTall = 16;
        private const int PaidNoteAt = FreeWarnAt + 21;
        private const int MovePaidAt = FreeWarnAt + 56;
        private const int MovePaidTall = 24;
        // The gap every section of the Mainframe leaves above the next one's heading.
        private const int SectionGap = 22;
        private int hearingFold;
        private Key abliterated;
        private int abliteratedFold;
        // One seen gap on the main page: above and under a band and between rows of keys. A key's face ends KeyFoot
        // above its box, so rows step by its height less that. A check fails shown keys closer than it.
        internal const int RowGap = 6, KeyFoot = 3;
        // MAIN's band grows up and down by these, so Remote, the version and Support sit inside its plate with room.
        private const int MainBandTaller = 5, MainBandDeeper = 16;
        // Remote and Support: the band's two keys, one size, as tall as the rows' keys so their words sit alike.
        internal const int BandKeyWide = 96, BandKeyTall = 28;
        // With its plate off, MAIN's keys are a row like the rest, one even gap under the bars and over the next row.
        private const bool MainPlate = false;
        private const int MainKeysAt = MainPlate ? 180 + MainBandDeeper / 2 : 176, MainRowAt = MainPlate ? 208 + MainBandDeeper : MainKeysAt + 28 - KeyFoot + RowGap, UpdatesRowAt = MainRowAt + 28 - KeyFoot + RowGap;
        // The row that button sits on, so the fold below it is measured rather than guessed.
        private const int AbliteratedAt = UpdatesRowAt + 28 - KeyFoot + RowGap;
        private const int AbliteratedRow = 28 - KeyFoot + RowGap;
        private float voiceFilled = -1;
        private readonly Label installNote;
        private readonly Companion neonApp;
        private readonly Label brainName;
        private readonly Label brainNote;
        private readonly Key models;
        private readonly ContextMenuStrip modelMenu;
        private readonly Key refresh;
        private readonly Key provider;
        private ProviderSheet providerSheet;
        private readonly Label[] steps = new Label[3];
        private readonly string[] stepText = new string[3];
        private readonly Key setup;
        private readonly Label hint;
        private readonly Label tierNote;
        private readonly Rung[] rungs = new Rung[3];
        // BRAIN's OFF row, No AI. The smoke test hides it to compare BRAIN with and without it.
        private Rung offRung;
        private bool noAi;
        internal bool NoAiRowShown = true;
        private int tier;
        private readonly Entry nickname;
        private readonly Key pronouns;
        private readonly ContextMenuStrip pronounMenu;
        private static readonly string[] PronounNames = { "He/him", "She/her", "They/them", "Any" };
        private static readonly string[] PronounValues = { "he/him", "she/her", "they/them", "any" };
        private readonly Key showHide;
        private readonly Key perch;
        private readonly Slider sizeSlider;
        private readonly Readout sizeName;
        private readonly Toggle checkIns;
        private readonly Toggle onTop;
        private readonly Slider patStroke;
        private readonly Toggle upsetChaos;
        private readonly Toggle hologram;
        private readonly Toggle betterTalk;
        private readonly Toggle legacyStand;
        private readonly Toggle jealousAIs, closeAIs;
        private readonly Key jealousApps;
        private readonly ContextMenuStrip jealousMenu;
        private readonly Toggle startup;
        private readonly Toggle discord;
        private readonly Toggle cursor;
        private readonly Key security;
        private readonly Key talkKeys;
        private readonly Key muteKeys;
        private readonly Key typeKeys;
        private readonly Key hideKeys;
        private readonly Key quietKeys;
        private readonly Key pushKeys;
        private readonly Key micModeKey;
        private readonly ContextMenuStrip micModeMenu;
        private readonly Key gameKeys;
        private readonly Key frameKeys;
        private readonly Toggle gamingMode;
        private readonly Key confirmKeys;
        private readonly Key cancelKeys;
        private readonly Key clearKeys;
        // The keys pressed so far while one of her keys is being picked: -1 until a real key comes, then its modifiers.
        private int pendingMods = -1;
        private int pendingVk;
        private int heldMods;
        private readonly Toggle watch;
        private readonly Key screens;
        private readonly ContextMenuStrip screenMenu;
        private readonly Toggle caughtUp;
        private readonly Toggle followUps;
        private readonly Key huskMode;
        private readonly ContextMenuStrip huskMenu;
        private readonly Key thinkingLevel;
        private readonly ContextMenuStrip thinkingMenu;
        private readonly Key thinkingExtra;
        private ThinkingSheet thinkingSheet;
        private readonly Slider watchMemory;
        private readonly Readout watchMemoryName;
        private static readonly int[] WatchLines = { 8, 16, 24, 48, 96 };
        private static readonly string[] WatchLineNames = { "8 lines", "16 lines", "24 lines", "48 lines", "96 lines" };
        private readonly Toggle stayOnModel;
        private readonly Toggle huskVerbosity;
        private readonly Toggle remembering;
        private readonly Toggle keepAwake, hideFullScreen, playerFullScreen, exploreAway;
        private Key clipsFolder;
        private Key clipChoose;
        private Label clipPath;
        private Head clipHead;
        private Slider clipLength, clipRate, clipSize, clipBits;
        private readonly Slider exploreAfter;
        private readonly Readout exploreAfterName;
        private static readonly int[] AwayTimes = { 60, 120, 300, 600, 900, 1800 };
        private static readonly string[] AwayNames = { "1 min", "2 min", "5 min", "10 min", "15 min", "30 min" };
        // The check-ins with a row of their own; Bored isn't one, it's a personality's own setting now.
        private readonly Toggle[] careToggles = new Toggle[6];
        private readonly Key[] careTimes = new Key[6];
        private readonly Key careEdit;
        private readonly ContextMenuStrip careMenu;
        private readonly Toggle liveReactions;
        private readonly Toggle gameSounds, talkFullScreen;
        private readonly Toggle clipGames;
        private readonly Toggle clipMoments;
        private readonly Toggle fastHands, instantReflex;
        private readonly Toggle gameMute;
        private readonly Label voiceHead;
        // OFF, PREBUILT LOCAL (her own voices), CUSTOM LOCAL (a voice model they set up on their PC) and CLOUD VOICE.
        private readonly Rung[] voiceRungs = new Rung[4];
        private int voiceRow = 1;
        private bool off;
        private bool eleven;
        private bool wantEleven;
        // Fish Audio or OpenAI, picked under CLOUD VOICE before it's set up: the row and its menu stay up until another row is picked.
        private string wantCloud;
        private const string Eleven = Companion.ElevenLabs;
        // Fish Audio comes first: its free tier needs no credits.
        private static readonly string[] Clouds = { "Fish Audio", Eleven, "OpenAI" };
        private string cloudName = Clouds[0];
        private readonly Key cloudPick;
        private readonly ContextMenuStrip cloudMenu;
        private readonly Key cloudVoice;
        private readonly Key customVoice;
        private readonly Key setUpModel;
        private int arrangedFold = -1;
        private readonly Key freeVoices;
        private readonly ContextMenuStrip freeMenu;
        private readonly Key freeSetup;
        private bool freeReady;
        private bool yoursShown;
        private ServerSheet sheet;
        private SecuritySheet guard;
        private ExtrasSheet extras;
        private LayersSheet layered;
        private Key layersKey;
        private Key personalityKey;
        private ContextMenuStrip personalityMenu;
        private Label styleNote;
        private readonly Slider gap;
        private readonly Readout gapName;
        private readonly Entry keyEntry;
        private readonly Key connect;
        private readonly Entry voiceEntry;
        private readonly ContextMenuStrip voiceMenu;
        private readonly Key speechModels;
        private readonly ContextMenuStrip speechModelMenu;
        private readonly Label voiceNote;
        private readonly Label hearingNote;
        private readonly Key[] hearingFixes = new Key[2];
        private HearingAction[] hearingActions = new HearingAction[0];
        private readonly Key hearingChoice;
        private readonly ContextMenuStrip hearingMenu;
        private bool speechFix;
        private readonly Label keysNote;
        private readonly Label blackwallNote;
        private readonly Label updateNote;
        private readonly Label senpaiNote;
        private readonly Key keyHelp;
        private readonly Label shortcut;
        private bool shortcutReady;
        private bool muteReady = true;
        private int capturing;
        private string talkName = "Ctrl + Alt + V";
        private string muteName = "Ctrl + Alt + N";
        private string typeName = "Ctrl + Alt + T";
        private string hideName = "Ctrl + Alt + H";
        private string quietName = "Ctrl + Alt + P";
        private string pushName = "not set";
        private string gameName = "Ctrl + Alt + G";
        private bool typeReady = true;
        private bool hideReady = true;
        private bool quietReady = true;
        private bool gameReady = true;
        private string frameName = "Ctrl + Alt + M";
        private bool frameReady = true;
        private readonly Label muteShortcut;
        private readonly Key mics;
        private readonly Key micTest;
        private readonly ContextMenuStrip micMenu;
        private readonly Key speakers;
        private readonly ContextMenuStrip speakerMenu;
        private bool keySaved;
        private readonly Entry textEntry;
        private readonly Key textConnect;
        private readonly Key freeKey;
        private readonly ContextMenuStrip freeKeyMenu;
        private readonly Key planKey;
        private readonly ContextMenuStrip planMenu;
        // The other of the pair under MAX INTELLIGENCE, when there is one: her plan while a key is in use,
        // or the key while her plan is. Hidden until there is something to go back to.
        private readonly ToolStripMenuItem spareBrain;
        private readonly Label freeWarning;
        private readonly Label paidNote;
        private readonly Key movePaid;
        private string paidTextKey;
        internal const string NvidiaNote = "NVIDIA's free API is often slow, especially at busy times.";
        private bool textSaved;
        private readonly List<KeyValuePair<Control, int>> lower = new List<KeyValuePair<Control, int>>();
        private string[] lastInstalled;
        private List<Cloud> lastServers = new List<Cloud>();
        private Pick lastLocal;
        private float filled;
        private bool expanded = true;
        private bool loaded;
        private bool syncing;
        internal bool Quitting;
        private readonly Key more;
        private readonly Key minimize;
        // The lock beside minimise: locked, Settings' panels stay where they are; open, their headings can be dragged.
        private readonly Key lockKey;
        private readonly Key close;
        private readonly Label build;
        private readonly List<KeyValuePair<Control, int>> mainLeft = new List<KeyValuePair<Control, int>>();
        private readonly List<KeyValuePair<Control, int>> pageLeft = new List<KeyValuePair<Control, int>>();
        // SETUP, a page of its own behind the Setup key: her brain and its fallback on the left, the conversation brain and
        // her voice on the right, one Refresh providers on top. The main page keeps CAPRI.
        private bool setuped;
        private readonly List<KeyValuePair<Control, int>> setupLeft = new List<KeyValuePair<Control, int>>();
        private readonly Dictionary<Control, int> setupTop = new Dictionary<Control, int>(), fallbackTop = new Dictionary<Control, int>(), brainTop = new Dictionary<Control, int>(), customTop = new Dictionary<Control, int>();
        // The custom model's two rows on SETUP, between BRAIN's last row and FALLBACK's heading.
        private const int CustomBlock = 64;
        private readonly HashSet<Control> voicePart = new HashSet<Control>(), neonPart = new HashSet<Control>();
        private Key refreshAll, convoPick, convoGet;
        private Toggle convoSwitch;
        private ContextMenuStrip convoMenu;
        private readonly Clock.Frames pulse = new Clock.Frames("refresh pulse") { Interval = FadeMs };
        private const int RefreshRow = 44, ConvoTop = 58, VoiceRight = 262;
        private readonly Dictionary<Control, bool> stops = new Dictionary<Control, bool>();
        private bool paged;
        // On a screen too short for Settings, the whole page, header too, scrolls a row per turn of the wheel.
        private const int ScrollRow = 36;
        private readonly List<Control> scrolled = new List<Control>();
        private readonly Dictionary<Control, int> tops = new Dictionary<Control, int>();
        private int pageView = PageTall;
        private int pageScroll;
        private const int KeysNoteRow = 22;
        // The offsets every row added above Settings' right column moves it by (SettingsDrop, Hologram's row, QuietRows).
        private const int QuietRows = 3;
        // The key in CAPRI and the title of the window it opens; her help and settings search use it too.
        internal const string FocusLabel = "Focus / Quiet settings";
        private readonly Dictionary<Control, int> built = new Dictionary<Control, int>();
        private Key advancedKey;
        // Settings' own key on the page bar, lit while Settings shows.
        private Key settingsPageKey;
        private int PageNow { get { return Math.Max(PageTall, pageTall); } }
        // How far the page scrolls: a Settings group runs only as far as its own rows or the pick list, so a short
        // group does not scroll on into empty page.
        private int ScrollNow { get { return GroupsOn && paged ? Math.Min(PageNow, Math.Max(pageTall, PicksPinned ? 0 : PicksBottom + 24)) : PageNow; } }
        // How far the page actually runs, measured off what was built. It was a number by hand, so a row added past
        // the old bottom could not be scrolled to at all. Never shorter than the number it replaces.
        private int pageTall;
        private int wheel;
        // The band under TOOLS that holds her own keys.
        private Head mainBand;
        // A wheel turn glides the page to where it's headed over a few frames, instead of jumping a row at a time (Lachy).
        private const double GlideMs = 140;
        private readonly Clock.Frames glide = new Clock.Frames("settings glide") { Interval = Clock.PanelMs };
        private readonly System.Diagnostics.Stopwatch glideClock = new System.Diagnostics.Stopwatch();
        private int glideFrom, glideTo;
        // Support's heart beats twice every 7 seconds while her main page shows, and its rim lights with it (Lachy).
        // It holds still with her moves off.
        private const double BeatMs = 7000, BeatMoves = 0.22;
        private readonly Clock.Frames heartbeat = new Clock.Frames("support heartbeat") { Interval = Clock.PanelMs };
        private readonly System.Diagnostics.Stopwatch beatClock = System.Diagnostics.Stopwatch.StartNew();
        private Key support;
        private readonly Rim topRim = new Rim();
        // Her title bar stays at the top while Settings scrolls under it: this band, in her own ground and edge, sits over
        // the page and under the title's keys. TitleTall is its height in design px.
        private readonly Rim titleBand = new Rim { Still = true };
        private const int TitleTall = 48;
        // Her title plate's keys and words, mid plate, the plate one row gap under the window's top rail.
        internal const int TitleKeysTop = 23, TitleWordsTop = 18;
        // A window's own keys on its title line end next to its minimise or close key, one even gap apart, in their
        // order, centred on the close key's line as its title is.
        internal const int TitleKeysGap = 6;

        private static void KeysByClose(Control window, float zoom)
        {
            Key shut = null;
            foreach (Control one in window.Controls) { Key key = one as Key; if (key != null && key.Glyph == 2 && (shut == null || key.Left > shut.Left)) shut = key; }
            if (shut == null) return;
            int edge = shut.Left, middle = shut.Top + shut.Height / 2;
            List<Control> line = new List<Control>();
            foreach (Control one in window.Controls)
            {
                Key key = one as Key;
                if (one == shut || one.Bottom <= shut.Top || one.Top >= shut.Bottom) continue;
                // A picture on the title line's right half, like Budget's head, goes left of the keys.
                if (key == null) { if (!(one is Label) && one.Left > window.ClientSize.Width / 2) line.Add(one); continue; }
                if (key.Glyph != 0) edge = Math.Min(edge, key.Left);
                else line.Add(key);
            }
            line.Sort(delegate(Control a, Control b)
            {
                bool keyA = a is Key, keyB = b is Key;
                return keyA != keyB ? (keyA ? 1 : -1) : a.Left.CompareTo(b.Left);
            });
            int gap = (int)Math.Round(TitleKeysGap * zoom), right = edge - gap;
            for (int i = line.Count - 1; i >= 0; i--)
            {
                line[i].Left = right - line[i].Width;
                line[i].Top = middle - line[i].Height / 2;
                right = line[i].Left - gap;
            }
            // The window's big title, its letters as drawn centred on the close key's middle.
            foreach (Control one in window.Controls)
            {
                Head title = one as Head;
                if (title == null || title.Span != 0 || title.Left > window.ClientSize.Width / 2 || title.Top > shut.Bottom) continue;
                int inkTop, inkBottom;
                if (!Ink(title, out inkTop, out inkBottom)) continue;
                title.Top = middle - (inkTop + inkBottom + 1) / 2;
            }
            BandsInside(window, zoom);
        }

        // A section band keeps the Mainframe's gap from the window's walls, its words moved in with it, its right end kept.
        private static void BandsInside(Control window, float zoom)
        {
            float rail = Armour.Inside * zoom, wall = window.ClientSize.Width - rail;
            foreach (Control one in window.Controls)
            {
                Head head = one as Head;
                if (head == null || head.Span <= 0 || head.Plateless) continue;
                float left = head.Left - 14 * zoom;
                if (left < rail)
                {
                    int shift = (int)Math.Ceiling(rail - left);
                    head.Left += shift;
                    head.Span -= (int)Math.Ceiling(shift / zoom);
                    left += shift;
                }
                if (left + head.Span * zoom > wall) head.Span = (int)Math.Floor((wall - left) / zoom);
            }
        }

        private static bool InkApart(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 96; }

        // The rows a title's words cover when it draws itself, as its own paint lays them.
        private static bool Ink(Head title, out int top, out int bottom)
        {
            top = int.MaxValue;
            bottom = -1;
            if (title.Width < 1 || title.Height < 1 || string.IsNullOrEmpty(title.Shown)) return false;
            using (Bitmap drawn = new Bitmap(title.Width, title.Height))
            {
                using (Graphics g = Graphics.FromImage(drawn))
                {
                    g.Clear(title.BackColor);
                    TextRenderer.DrawText(g, title.Shown, title.Font, new Rectangle(Point.Empty, drawn.Size), title.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | (title.Titled ? TextFormatFlags.NoPadding : 0));
                }
                for (int y = 0; y < drawn.Height; y++)
                    for (int x = 0; x < drawn.Width; x++)
                        if (InkApart(drawn.GetPixel(x, y), title.BackColor)) { top = Math.Min(top, y); bottom = y; break; }
            }
            return bottom >= 0;
        }

        private readonly List<Control> titleRow = new List<Control>();
        private readonly Rim bottomRim = new Rim();
        // Smoke tests pretend the screen's working area is this many px tall, before scaling; 0 uses the real one.
        internal int ShortScreen;
        private readonly Key languages;
        private readonly Key togglesKey;
        private readonly ContextMenuStrip languageMenu;
        private ToolStripMenuItem languageCurrent;
        private Font languageFont;
        // She answers in, under Hearing in VOICE (Lachu).
        private readonly Key answers;
        private readonly ContextMenuStrip answerMenu;
        private Font answerFont;
        private readonly Slider volume;
        private readonly Readout volumeName;
        private readonly Slider pitchSlider;
        private readonly Readout pitchName;
        private readonly Slider paceSlider;
        private readonly Readout paceName;
        private readonly Slider robotSlider;
        private readonly Readout robotName;
        private readonly Slider glitchSlider;
        private readonly Readout glitchName;
        private readonly Slider sounds;
        private readonly Slider sleepAfter;
        private readonly Slider bubble;
        private readonly Readout bubbleName;
        private readonly Slider comments;
        private readonly Readout commentsName;
        // Banter: one switch, shown in each Settings group that names it (Chat and Games, under Comments).
        private readonly Toggle banter;
        private readonly Slider gapMin, gapMax;
        private readonly Readout gapMinName, gapMaxName;
        private readonly Toggle intro;
        private readonly Toggle typing;
        private readonly Toggle listenNeon;
        private readonly Toggle talkBar;
        private readonly Toggle hdGames;
        // Her voice in your mic: the switch, the line saying to pick CABLE Output, and a line under it that says when it
        // needs VB-CABLE, beside a button to VB-CABLE's page, or what's wrong while it's on. They sit under Free voice in games.
        private readonly Toggle voiceInMic;
        private readonly Label voiceInMicNote;
        private readonly Label voiceInMicState;
        private readonly Key cableKey;
        // Its Input and Output (Lachy), and How to,
        // which opens its setup steps.
        private readonly Key mixInput, mixOutput, mixHow;
        private readonly Slider micLoudness;
        // Mic sensitivity: what her mic hears, live, with the line where talk starts.
        private readonly MicMeter micMeter;
        private readonly Key micAuto;
        private readonly Label micMeterName;
        private readonly Label micLoudnessName;
        private readonly ContextMenuStrip mixInputMenu, mixOutputMenu;
        private MixSheet mixSheet;
        private readonly Toggle callMode;
        // The call app menu moved to her call panel (Lachy), so her voice in your mic sits right under Call mode.
        // She answers in's row under Hearing; every row after it was built one row lower for it.
        private const int AnswerRow = 28;
        private const int MixAt = 422 + AnswerRow;
        // The mic meter's two rows under her voice in your mic, which move everything below VOICE down.
        private const int MeterRows = 54;
        private const int MixRows = 212 + MeterRows + Row;
        private readonly Toggle miniPlayer;
        private readonly Readout sleepName;
        private readonly Readout soundsName;
        private readonly Slider wander;
        private readonly Readout wanderName;
        private readonly Slider pops;
        private readonly Readout popsName;
        private readonly Key popTimes, gameNotes, miniGames;
        private ContextMenuStrip miniMenu;   // kept like the other menus; disposing it in its own Closed crashed WinForms
        private readonly Key notesKey, memoriesKey, vaultKey, filesKey;
        internal void PressFiles() { InvokeOnClick(filesKey, EventArgs.Empty); }
        private readonly Toggle dance;
        private readonly Slider replies;
        private readonly Readout repliesName;
        private readonly Slider recall;
        private readonly Readout recallName;
        private readonly Slider memorySize;
        private readonly Readout memorySizeName;
        private readonly Slider replyLength;
        private readonly Readout replyLengthName;
        private readonly Entry custom;
        private Toggle localFallback, onlineFallback;
        private Key fallbackBrain;
        private ContextMenuStrip fallbackMenu;
        private Key cloudLight, localLight, localPriority, cloudPriority, fallbackRefresh;
        private readonly Label customNote;
        private readonly Slider perchFps;
        private readonly Readout perchFpsName;
        private readonly Slider powerSaver;
        private readonly Readout powerSaverName;
        private readonly Slider musicApp;
        private readonly Readout musicAppName;
        // Her Mainframe size: Auto, or 100% to 200% of the screen's own scale.
        private static readonly int[] FrameSizes = { 0, 100, 125, 150, 175, 200 };
        private static readonly string[] FrameSizeNames = { "Auto", "100%", "125%", "150%", "175%", "200%" };
        private readonly Slider frameSize;
        private readonly Slider frameColours;
        private readonly Readout frameSizeName;
        // Settings' rows: a setting's name from x 28 and its value's box from x 184 to 356, 22 px tall on a 28 px row.
        private const int Row = 28;
        private const int ValueAt = 184;
        private const int ValueWide = 172;

        internal Mainframe(Companion owner, Icon icon, string version)
        {
            glide.Tick += delegate { if (pumpToken == null) Glide(); };
            WireSlide();
            heartbeat.Tick += delegate { Heartbeat(); };
            VisibleChanged += delegate { heartbeat.Enabled = Visible; };
            neonApp = owner;
            Text = "DesktopNeon Mainframe";
            Icon = icon;
            ShowInTaskbar = true;
            FormBorderStyle = FormBorderStyle.None;
            Neon.NeverFullScreen(this);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = Type(9.5f);
            BackColor = Ground;
            ForeColor = White;
            DoubleBuffered = true;
            ClientSize = new Size(Wide, Tall + SetupHeight + KeyRow);
            Font small = Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point);
            // Inside the title plate's face, clear of its bevelled ends.
            // 3 lower than the keys' words: the caps then sit mid face, as far from its top trim as from its bottom one.
            Caption("MAINFRAME", 39, TitleWordsTop + 3, Display(16f), Rose);
            minimize = Make("", 284, TitleKeysTop, 26, 22, delegate { WindowState = FormWindowState.Minimized; });
            minimize.Glyph = 1;
            minimize.AccessibleName = "Minimize";
            close = Make("", 314, TitleKeysTop, 26, 22, delegate { Close(); });
            close.Glyph = 2;
            close.AccessibleName = "Close";
            more = Make("Settings", 152, TitleKeysTop, 62, 22, delegate { if (modded) ShowMods(false); else if (setuped) ShowSettings(true); else ShowSettings(!paged); });
            more.Accent = Cyan;
            more.Loud = true;
            // Mods sits right beside Settings in her title bar (Lachy).
            modsKey = Make("Mods", 218, TitleKeysTop, 62, 22, delegate { ShowMods(!modded); });
            // Cyan as the title bar's other page keys.
            modsKey.Accent = Cyan;
            modsKey.Loud = true;
            lockKey = Make("", 254, TitleKeysTop, 26, 22, delegate { TogglePanelLock(); }, "Panel lock");
            lockKey.Glyph = 3;
            lockKey.AccessibleName = "Panels locked. Open the lock to drag Settings' panels to other places";
            lockKey.Visible = false;
            BuildSearch();
            int header = Controls.Count;
            // Her title bar does not scroll: MAINFRAME, Settings and Mods, the search, the lock, minimise and close.
            for (int i = 0; i < header; i++) titleRow.Add(Controls[i]);
            Section("BRAIN >", 0, 58);
            MakeWorkspaceKey();
            brainName = Caption("", 28, 79, Type(11f, true), White);
            brainName.AutoSize = false;
            brainName.AutoEllipsis = true;
            brainName.Size = new Size(244, 20);
            provider = Make("Provider", 280, 79, 76, 20, delegate { OpenProvider(); });
            provider.AccessibleName = "OpenAI-compatible provider address and key";
            brainNote = Caption("", 28, 101, Font, Faint);
            // A note that comes in later and wraps to another line moves the Brain page's rows under it, as laying it
            // out does.
            brainNote.SizeChanged += delegate { if (setuped && loaded && !arranging) Arrange(expanded); };
            modelMenu = Dropdown();
            models = Make("", 28, 134, 244, 28, delegate { ShowTimed(modelMenu, models, "BRAIN model"); });
            models.Chevron = true;
            models.AccessibleName = "Brain model";
            refresh = Make("Refresh", 280, 134, 76, 28, delegate { neonApp.FindBrain(); });
            for (int i = 0; i < 3; i++) steps[i] = Caption("", 28, 138 + i * 22, Font, Faint);
            setup = Make("Set up her brain", 28, 226, 170, 28, delegate { if (neonApp.SettingUp) neonApp.CancelSetup(); else neonApp.SetUpBrain(); });
            setup.Accent = Cyan;
            setup.Loud = true;
            hint = Caption("", 28, 264, Look.Mono(9f, FontStyle.Italic, GraphicsUnit.Point), Faint);
            tierNote = Caption("", 28, 168, Look.Mono(8.5f, FontStyle.Italic, GraphicsUnit.Point), Faint);
            string[,] tiers = { { "NORMAL", "Free · local model" }, { "MEDIUM INTELLIGENCE", "Free" }, { "MAX INTELLIGENCE", "Key or plan" } };
            for (int i = 0; i < rungs.Length; i++)
            {
                int picked = i;
                Rung rung = new Rung();
                rung.Text = tiers[i, 0];
                rung.Hint = tiers[i, 1];
                rung.Font = Type(9.5f, true);
                rung.HintFont = Type(9f);
                rung.AccessibleName = tiers[i, 0] + ", " + tiers[i, 1];
                rung.Bounds = new Rectangle(28, RungTop + RungTall * i, i > 0 ? 232 : 328, RungTall);
                rung.CheckedChanged += delegate { if (!syncing && rungs[picked].Checked) neonApp.ChooseTier(picked); };
                Controls.Add(rung);
                rungs[i] = rung;
            }
            rungs[0].Flag = "Start with this!";
            rungs[0].FlagFont = Type(9f);
            // No AI (Lachy), drawn like VOICE's OFF row: no brain at all. Picking any brain under it switches one back on.
            offRung = new Rung();
            offRung.AutoCheck = false;
            offRung.TabStop = true;
            offRung.Text = "OFF";
            offRung.Hint = "No AI · no brain at all";
            offRung.Font = Type(9.5f, true);
            offRung.HintFont = Type(9f);
            offRung.AccessibleName = "OFF, No AI · no brain at all";
            offRung.Bounds = new Rectangle(28, RungTop, 328, RungTall);
            offRung.Click += delegate { if (!syncing) neonApp.SetNoAi(true); };
            Controls.Add(offRung);
            freeKeyMenu = Dropdown();
            freeKeyMenu.AccessibleName = "Free key providers";
            ToolStripMenuItem nvidiaKey = Choice("NVIDIA · free · often slow at busy times", false, delegate { neonApp.OpenFreeKeyPage(); });
            nvidiaKey.AccessibleName = "NVIDIA";
            freeKeyMenu.Items.Add(nvidiaKey);
            ToolStripMenuItem geminiKey = Choice("Google AI Studio (Gemini) · free tier · rate limited", false, delegate { neonApp.OpenGeminiKeyPage(); });
            geminiKey.AccessibleName = "Google AI Studio (Gemini)";
            freeKeyMenu.Items.Add(geminiKey);
            ToolStripMenuItem routerKey = Choice("OpenRouter · free models only", false, delegate { neonApp.OpenRouterKeyPage(); });
            routerKey.AccessibleName = "OpenRouter";
            freeKeyMenu.Items.Add(routerKey);
            freeKey = Make("Free key", 266, RungTop + RungTall + 1, 90, 22, delegate { ShowFreeKeys(); });
            freeKey.Chevron = true;
            freeKey.AccessibleName = "Free key: NVIDIA, Google AI Studio (Gemini) or OpenRouter";
            // Their own Claude or ChatGPT plan in place of a key, through Claude Code or Codex on this PC (Lachy).
            planMenu = Dropdown();
            planMenu.AccessibleName = "Your plan";
            ToolStripMenuItem claudePlan = Choice("Claude plan · runs Claude Code on this PC", false, delegate { neonApp.UsePlan("claudecode"); });
            claudePlan.AccessibleName = "Claude plan";
            claudePlan.Tag = "claudecode";
            planMenu.Items.Add(claudePlan);
            ToolStripMenuItem codexPlan = Choice("ChatGPT plan · runs Codex on this PC", false, delegate { neonApp.UsePlan("codex"); });
            codexPlan.AccessibleName = "ChatGPT plan";
            codexPlan.Tag = "codex";
            planMenu.Items.Add(codexPlan);
            spareBrain = Choice("", false, delegate { neonApp.UseSpare(); });
            spareBrain.Tag = "spare";
            spareBrain.Available = false;
            planMenu.Items.Add(spareBrain);
            planKey = Make("My plan", 266, RungTop + RungTall * 2 + 1, 90, 22, delegate { ShowPlans(); });
            planKey.Chevron = true;
            planKey.AccessibleName = "My plan: Claude through Claude Code, or ChatGPT through Codex";
            textEntry = Input(28, KeyBoxAt, 244);
            textEntry.Box.UseSystemPasswordChar = true;
            textEntry.Box.AccessibleName = "NVIDIA, Google AI Studio (Gemini) or OpenRouter API key";
            textEntry.Cue = "NVIDIA / Google AI Studio / OpenRouter";
            textConnect = Make("Connect", 280, KeyBoxAt, 76, KeyBoxTall, delegate { ConnectText(); });
            freeWarning = Caption("", 28, FreeWarnAt, Type(8.5f), Neon.Amber);
            paidNote = Caption("That's a paid key: it goes under MAX INTELLIGENCE.", 28, PaidNoteAt, Font, Neon.Amber);
            paidNote.MaximumSize = new Size(328, 0);
            movePaid = Make("Move to MAX", 28, MovePaidAt, 128, MovePaidTall, delegate { MovePaidText(); });
            movePaid.AccessibleName = "Move key to MAX INTELLIGENCE";
            freeWarning.Visible = paidNote.Visible = movePaid.Visible = false;
            textEntry.Box.TextChanged += delegate { RelabelText(); };
            textEntry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ConnectText(); } };
            voiceHead = Lower(Section("VOICE >", 0, 184));
            // Under the mute key's line, not on VOICE's band: the band's end stays clear.
            shortcut = Caption("Ctrl + Alt + V to talk", 28, TalkKeyAt, small, Faint);
            shortcut.Cursor = Cursors.Hand;
            // Keys are picked in Settings, where Confirm and Cancel sit beside them.
            shortcut.Click += delegate { ShowSettings(true); PickKeys(0); };
            Lower(shortcut);
            string[,] voiceTiers = { { "OFF", "Silent · text only" }, { "PREBUILT LOCAL", "Her voices · free" }, { "CUSTOM LOCAL", "Your own model" }, { "CLOUD VOICE", "Needs a key" } };
            for (int i = 0; i < voiceRungs.Length; i++)
            {
                int row = i;
                Rung rung = new Rung();
                // A set of its own: a self-checking radio button would untick the BRAIN tiers too.
                rung.AutoCheck = false;
                rung.TabStop = true;
                rung.Text = voiceTiers[i, 0];
                rung.Hint = voiceTiers[i, 1];
                rung.Font = Type(9.5f, true);
                rung.HintFont = Type(9f);
                rung.AccessibleName = voiceTiers[i, 0] + ", " + voiceTiers[i, 1];
                rung.Bounds = new Rectangle(28, 208 + 24 * i, i >= 2 ? 246 : 328, 23);
                rung.Click += delegate { if (syncing) return; PickRow(row); };
                Controls.Add(rung);
                voiceRungs[i] = Lower(rung);
            }
            setUpModel = Lower(Make("Set up", 276, 257, 80, 22, delegate { OpenServer(false, null); }));
            setUpModel.AccessibleName = "Set up your own voice model";
            keyHelp = Lower(Make("Setup guide", 276, 281, 80, 22, delegate { CloudGuide(); }));
            cloudMenu = Dropdown();
            foreach (string name in Clouds)
            {
                string each = name;
                cloudMenu.Items.Add(Choice(each, false, delegate { PickCloud(each); }));
            }
            cloudPick = Lower(Make(Clouds[0], 28, KeyAt, 108, 28, delegate { cloudMenu.Show(cloudPick, new Point(0, cloudPick.Height)); }));
            cloudPick.Chevron = true;
            cloudPick.AccessibleName = "Cloud voice service";
            keyEntry = Lower(Input(136, KeyAt, 136));
            keyEntry.Box.UseSystemPasswordChar = true;
            keyEntry.Box.AccessibleName = "ElevenLabs API key";
            connect = Lower(Make("Connect", 280, KeyAt, 76, 28, delegate { Connect(); }));
            keyEntry.Box.TextChanged += delegate { Relabel(); };
            keyEntry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
            // Fish Audio and OpenAI keep their key, voice and model in the voice model panel.
            cloudVoice = Lower(Make("", 144, KeyAt, 212, 28, delegate { OpenServer(true, CloudApi(cloudName)); }));
            voiceMenu = Dropdown();
            voiceEntry = Lower(Input(28, 346, 196));
            voiceEntry.Chevron = true;
            voiceEntry.Cue = "Voice ID";
            voiceEntry.Box.AccessibleName = "ElevenLabs voice ID";
            voiceEntry.Drop += delegate { voiceMenu.Show(voiceEntry, new Point(0, voiceEntry.Height)); };
            voiceEntry.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; neonApp.ChooseVoice(voiceEntry.Box.Text); } };
            voiceEntry.Box.Leave += delegate { neonApp.ChooseVoice(voiceEntry.Box.Text); };
            speechModelMenu = Dropdown();
            speechModels = Lower(Make("Default model", 232, 346, 124, 28, delegate { speechModelMenu.Show(speechModels, new Point(0, speechModels.Height)); }));
            speechModels.Chevron = true;
            freeMenu = Dropdown();
            freeVoices = Lower(Make("Free voice: Her own", 28, 346, 196, 28, delegate { freeMenu.Show(freeVoices, new Point(0, freeVoices.Height)); }));
            freeVoices.Chevron = true;
            freeVoices.Visible = false;
            // CUSTOM LOCAL's model in use. Its panel offers only what runs on their PC.
            customVoice = Lower(Make("Voice model", 28, 346, 328, 28, delegate { OpenServer(false, null); }));
            customVoice.Chevron = true;
            customVoice.AccessibleName = "Your voice model";
            customVoice.Visible = false;
            freeSetup = Lower(Make("Get free voice", 232, 346, 124, 28, delegate { if (neonApp.SettingUpVoice) neonApp.CancelFreeVoice(); else neonApp.SetUpFreeVoice(); }));
            freeSetup.Accent = Cyan;
            freeSetup.Loud = true;
            freeSetup.Visible = false;
            micMenu = Dropdown();
            micMenu.Closed += delegate { micsWaiting = false; };
            mics = Lower(Make("Mic: default", 28, 382, 244, 28, delegate { ShowMics(); }));
            mics.Chevron = true;
            mics.Ellipsis = true;
            mics.AccessibleName = "Microphone";
            micTest = Lower(Make("Test", 280, 382, 76, 28, delegate { neonApp.TestMic(); }));
            micTest.AccessibleName = "Test microphone input";
            speakerMenu = Dropdown();
            speakerMenu.Closed += delegate { speakersWaiting = false; };
            speakers = Lower(Make("Her speaker: Default", 28, 418, 328, 28, delegate { ShowSpeakers(); }, "Her speaker"));
            speakers.Chevron = true;
            speakers.Ellipsis = true;
            speakers.AccessibleName = "Her speaker: Default (follows Windows)";
            hearingNote = Lower(Caption("", 28, 450, Type(9.5f), Faint));
            hearingNote.AutoSize = false;
            hearingNote.AutoEllipsis = true;
            hearingNote.Size = new Size(328, 20);
            hearingNote.AccessibleName = "Hearing status";
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                int at = i;
                hearingFixes[i] = Lower(Make("", 28 + i * 168, 474, 160, 22, delegate { if (at < hearingActions.Length) neonApp.HearingFix(hearingActions[at]); }));
                hearingFixes[i].AccessibleName = "Hearing help";
                hearingFixes[i].Visible = false;
            }
            muteShortcut = Lower(Caption("Ctrl + Alt + N mutes mic", 28, TalkKeyAt - 15, small, Faint));
            muteShortcut.Cursor = Cursors.Hand;
            muteShortcut.Click += delegate { ShowSettings(true); PickKeys(1); };
            Deactivate += delegate { CancelKeys(); };
            // One line, like the hearing line above it: a note that wrapped grew down into CAPRI, which does not move to make
            // room. A longer one ends in "..." and the whole of it shows on hover.
            voiceNote = Lower(Caption("", 28, InstallAt, Font, Faint));
            voiceNote.AutoSize = false;
            voiceNote.AutoEllipsis = true;
            voiceNote.Size = new Size(328, 20);
            ((Note)voiceNote).Hovers = true;
            voiceNote.Click += delegate { if (speechFix) neonApp.OpenSpeechSettings(); };
            installNote = Caption("", 28, InstallAt + 2, Font, White);
            installNote.Visible = false;
            int v = VoiceHeight;
            mainBand = Lower(Section("MAIN >", 0, 184 + v));
            mainBand.Taller = MainBandTaller;
            mainBand.Deeper = MainBandDeeper;
            mainBand.Wordless = true;
            mainBand.Size = mainBand.GetPreferredSize(Size.Empty);
            mainBand.Plateless = !MainPlate;
            // Shorter than a band's other keys, so its lit rim stays off the band's teal rule; in from the band's screw.
            support = Lower(Make("Support", (MainPlate ? 346 : 356) - BandKeyWide, MainKeysAt + v, BandKeyWide, BandKeyTall, delegate { neonApp.OpenSupport(); }));
            support.Heart = true;
            support.AccessibleName = "Support Neon: opens our Ko-fi donation page in your browser";
            MakeRemoteKey(MainKeysAt + v);
            // Her version sits mid band, between Remote at its left end and Support at its right.
            build = Lower(Caption(version, 158, MainKeysAt + v + (BandKeyTall - 18) / 2, small, Faint));
            build.AutoSize = false;
            build.TextAlign = ContentAlignment.MiddleCenter;
            // The Store copy's "Store 0.8.9" is wider; both are centred on the band.
            build.Bounds = Packaged.Is ? new Rectangle(154, MainKeysAt + v + (BandKeyTall - 18) / 2, 76, 18) : new Rectangle(159, MainKeysAt + v + (BandKeyTall - 18) / 2, 66, 18);
            // The caption shrinks to fit its box, so a longer build number never clips the word Store.
            build.Font = Narrowed(version, build.Width - 2, build.Font);
            // Her name takes a little of its neighbours' room, the row's ends where they were; a longer one is cut with ...
            // and read whole in its tip.
            showHide = Lower(Make(Brain.HideShow(false, Gui.T), 28, MainRowAt + v, 112, 28, delegate { neonApp.ToggleHidden(); }));
            showHide.Ellipsis = true;
            Lower(Make("Bring here", 148, MainRowAt + v, 100, 28, delegate { neonApp.BringHere(); }));
            perch = Lower(Make("Ride cursor", 256, MainRowAt + v, 100, 28, delegate { neonApp.TogglePerch(); }));
            Lower(Make("Check for updates", 28, UpdatesRowAt + v, 138, 28, delegate { neonApp.CheckUpdates(); }));
            Key help = Lower(Make("Help", 174, UpdatesRowAt + v, 58, 28, delegate { neonApp.OpenHelp(); }));
            help.AccessibleName = "Help: ask her on the website";
            // Wide enough for Cascadia Mono, the first fallback face, which runs wider than Consolas.
            Key quit = Lower(Make("Quit DesktopNeon", 240, UpdatesRowAt + v, 116, 28, delegate { neonApp.Quit(); }));
            quit.Accent = Hot;
            // The full width of the row above it, from Check for updates to Quit DesktopNeon.
            // Only with the switch on, and gone rather than greyed out when it is off. The rows under it move up
            // by its height.
            abliterated = Lower(Make("Abliterated updates", 28, AbliteratedAt + v, 328, 28, delegate { neonApp.OpenAbliterated(); }));
            abliterated.AccessibleName = "Abliterated updates: opens the releases page where her own builds are published";
            // Says plainly whether the switch is on. The switch itself is in sys.md.
            updateNote = Lower(Caption("", 28, AbliteratedAt + AbliteratedRow + v, small, Faint));
            // Last of everything, and hidden unless the switch is on, so when it is off the space it would have
            // taken reads as padding at the bottom rather than a hole in the middle of the panel.
            senpaiNote = Lower(Caption("", 28, AbliteratedAt + AbliteratedRow + 24 + v, small, Faint));
            senpaiNote.AutoSize = false;
            senpaiNote.Bounds = new Rectangle(28, AbliteratedAt + AbliteratedRow + 24 + v, 328, 16);
            senpaiNote.TextAlign = ContentAlignment.MiddleCenter;
            senpaiNote.Visible = false;
            // Resources under BRAIN: one key that pops the panel out, with the CPU and RAM line beside it.
            MakeResourcesKey(ResourcesAt);
            for (int i = header; i < Controls.Count; i++) mainLeft.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Left));
            foreach (KeyValuePair<Control, int> entry in lower)
            {
                if (entry.Key == resourcesKey || entry.Key == resourcesLine) continue;
                // CAPRI's keys on its band's row sit a px above it, and VOICE's shortcut note on its row too.
                if (entry.Value >= 184 + VoiceHeight - 8) neonPart.Add(entry.Key);
                else if (entry.Value >= 184 - 8) voicePart.Add(entry.Key);
            }
            voicePart.Add(installNote);
            foreach (KeyValuePair<Control, int> entry in mainLeft) if (!voicePart.Contains(entry.Key) && !neonPart.Contains(entry.Key)) brainTop[entry.Key] = entry.Key.Top;
            int first = Controls.Count;
            // Settings: a setting to a row, its name on the left in red and its value in a box on the right, as on Cyberpunk
            // 2077's settings screen (Lachy). A section's own buttons, like Layers, sit at the right of its band.
            const int c = Column;
            // Up by Back and named for what it does, since a small All settings key in the CAPRI band was easy to miss (Lachy).
            // Settings' brain key, in the slot Simple Settings had: it opens SETUP, and on SETUP brings Settings back.
            advancedKey = Make("Brain", 284, TitleKeysTop, 62, 22, delegate { ShowSetupPage(true); });
            advancedKey.Accent = Cyan;
            advancedKey.Loud = true;
            settingsPageKey = Make("Settings", 218, TitleKeysTop, 62, 22, delegate { ShowSettings(true); });
            settingsPageKey.Accent = Cyan;
            settingsPageKey.Loud = true;
            // YOU, from its trees (YouTree, YouRowsTree).
            Dictionary<string, Control> you = HerPanel(YouTree, 0, 58, small);
            notesKey = (Key)you["MD editor"];
            notesKey.AccessibleName = "Open her notes: edit me.md here, or her note in your Obsidian vault";
            filesKey = (Key)you["Her folder"];
            filesKey.AccessibleName = "Her folder: opens the folder in Explorer where every file she has lives";
            // Their personality.md (back in 0.8.0): the key says whose personality she's using, and its menu edits or resets it.
            personalityMenu = Dropdown();
            personalityKey = (Key)you["Her personality"];
            personalityKey.AccessibleName = "Her personality: edit personality.md, or put her default back";
            // Her own font fits all three on this row. Windows' fallback font is wider, so there they end in dots rather than spill.
            personalityKey.Ellipsis = notesKey.Ellipsis = filesKey.Ellipsis = true;
            // YOU's rows were built a row lower. They move up once Hearing is built; VOICE keeps its established place now
            // that YOU has a Pronouns row of its own.
            int youFrom = Controls.Count;
            // A label of its own, so the question still shows once a name is saved in the box.
            Dictionary<string, Control> youRows = HerPanel(YouRowsTree, 0, 58, small, false);
            youRows["Get to know me"].AccessibleName = "Get to know me: she asks what to call you, your pronouns and what you're into, and keeps them in me.md";
            nickname = (Entry)youRows["Your name or a nickname"];
            nickname.Box.AccessibleName = "What should she call you?";
            nickname.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseNickname(); } };
            Explain(youRows["Save"], "What should she call you?");
            pronounMenu = Dropdown();
            pronounMenu.AccessibleName = "Pronouns choices";
            pronouns = (Key)youRows["Pronouns"];
            pronouns.AccessibleName = "Your pronouns, kept in me.md";
            pronouns.Ellipsis = true;
            for (int i = 0; i < PronounNames.Length; i++)
            {
                int choice = i;
                pronounMenu.Items.Add(Choice(PronounNames[i], false, delegate { SetPronouns(choice); }));
            }
            // VOICE, from its trees (VoiceTree, VoiceTalkTree), her Hearing row and hidden voice sliders between the two parts.
            int voiceFrom = Controls.Count;
            Dictionary<string, Control> voiceRows = HerPanel(VoiceTree, 0, 180, small);
            // Her voice window opens from VOICE's band. It holds the layers and a voice per personality and mood,
            // so it is named for what it opens rather than for one of the things inside it.
            layersKey = (Key)voiceRows["Voice settings"];
            layersKey.AccessibleName = "Voice settings: a voice per personality and mood, and the layers under her";
            volume = (Slider)voiceRows["Volume"];
            volume.AccessibleName = "Her voice volume";
            volumeName = new Readout(volume);
            styleNote = Caption("", 88, 178, small, Faint);
            styleNote.AutoSize = false;
            styleNote.TextAlign = ContentAlignment.MiddleRight;
            styleNote.Bounds = new Rectangle(88, 178, 96, 20);
            styleNote.Visible = false;
            // Her voice's sliders change every voice she has as they move, and she says a line once they're let go.
            Label pitchLabel, paceLabel, robotLabel, glitchLabel;
            pitchSlider = Setting("Pitch", PitchNames, 0, 344, "Her voice's pitch", out pitchLabel);
            pitchName = new Readout(pitchSlider);
            pitchSlider.Changed += delegate { if (syncing) return; pitchName.Text = PitchNames[pitchSlider.Value]; neonApp.SetVoicePitch(pitchSlider.Value - VoiceFx.MostPitch); ShowLayers(); };
            pitchSlider.Released += delegate { if (!syncing) neonApp.HearVoiceStyle(); };
            paceSlider = Setting("Speed", PaceNames, 0, 372, "Her voice's speed", out paceLabel);
            paceName = new Readout(paceSlider);
            paceSlider.Changed += delegate { if (syncing) return; paceName.Text = PaceNames[paceSlider.Value]; neonApp.SetVoiceSpeed(Paces[paceSlider.Value]); };
            paceSlider.Released += delegate { if (!syncing) neonApp.HearVoiceStyle(); };
            robotSlider = Setting("Robot", AmountNames, 0, 400, "How robotic her voice sounds", out robotLabel);
            robotName = new Readout(robotSlider);
            robotSlider.Changed += delegate { if (syncing) return; robotName.Text = AmountName(robotSlider.Value); neonApp.SetVoiceRobot(Amounts[robotSlider.Value]); };
            robotSlider.Released += delegate { if (!syncing) neonApp.HearVoiceStyle(); };
            glitchSlider = Setting("Glitch", AmountNames, 0, 316, "How much her voice glitches", out glitchLabel);
            glitchName = new Readout(glitchSlider);
            glitchSlider.Changed += delegate { if (syncing) return; glitchName.Text = AmountName(glitchSlider.Value); neonApp.SetVoiceGlitch(Amounts[glitchSlider.Value]); };
            glitchSlider.Released += delegate { if (!syncing) neonApp.HearVoiceStyle(); };
            // Glitch, Pitch, Speed and Robot live in the voice window, where they sit beside the layers and the
            // voice per personality and mood. They stay built here because her own lines move them, and everything
            // under them was placed four rows higher to take their place.
            foreach (Control gone in new Control[] { pitchLabel, pitchSlider, paceLabel, paceSlider, robotLabel, robotSlider, glitchLabel, glitchSlider })
                gone.Visible = false;
            sounds = (Slider)voiceRows["Sounds"];
            sounds.AccessibleName = "Sound effects volume";
            soundsName = new Readout(sounds);
            typing = (Toggle)voiceRows["Typing sound"];
            typing.Hint = "When she types";
            typing.HintFont = small;
            typing.AccessibleName = "Typing sound. A soft typing sound while her text replies type out";
            listenNeon = (Toggle)voiceRows["Listen for Capri"];
            // How long a chat keeps going without her name, from 5 seconds to a minute. A pixel clear of Hearing's key, so
            // rounding at 175% never lays its slider over it.
            listenWindow = (Slider)voiceRows["Listen window"];
            listenWindow.AccessibleName = "Listen window: how long she keeps hearing you without her name once a chat is going";
            listenWindowName = new Readout(listenWindow);
            Flushed(Caption("Hearing", 28, 342, Type(9.5f), Rose)).AccessibleName = "Hearing";
            hearingMenu = Dropdown();
            hearingMenu.AccessibleName = "Hearing engine choices";
            hearingChoice = Make("Auto", ValueAt, 338, ValueWide, 22, delegate { hearingMenu.Show(hearingChoice, new Point(0, hearingChoice.Height)); });
            hearingChoice.Chevron = true;
            hearingChoice.AccessibleName = "Hearing engine";
            for (int i = 0; i < HearingStatus.Choices.Length; i++)
            {
                int choice = i;
                hearingMenu.Items.Add(Choice(HearingStatus.Choices[i], false, delegate { neonApp.ChooseHearing(choice); }));
                hearingMenu.Items[i].AccessibleName = HearingStatus.Choices[i];
            }
            for (int moved = youFrom; moved < Controls.Count; moved++) Controls[moved].Top -= Row;
            // The language they speak, his I speak: her ears listen for it, her menus show in it, and she answers in it
            // unless She answers in says otherwise (Lachu).
            Dictionary<string, Control> talkRows = HerPanel(VoiceTalkTree, 0, 180, small, false);
            languageMenu = Dropdown();
            languageMenu.AccessibleName = "The language you speak";
            languageMenu.Opened += delegate { KeepLanguageMenu(languageMenu); };
            languages = (Key)talkRows["I speak"];
            languages.AccessibleName = "I speak: the language you speak, which her ears, menus and replies follow";
            // Its rows are made each time it opens (ShowLanguages), so the build makes only the current language's row: the
            // whole menu, sized to the screen, was a tenth of a second of her start.
            languageCurrent = LanguageCurrent();
            // The language of her replies, apart from I speak, which stays what they speak (Lachu).
            answerMenu = Dropdown();
            answerMenu.AccessibleName = "The language she answers in";
            answers = (Key)talkRows["She answers in"];
            answers.Ellipsis = true;
            answers.AccessibleName = "She answers in: the language of her replies. Same as I speak, Auto to match each message, or one of her languages";
            // The row under Listen for Capri, shown only while her HD voice is on (Lachy). On out of the box here, off upstream.
            hdGames = (Toggle)talkRows["Free voice in games"];
            hdGames.AccessibleName = "Free voice in games: while a game or video is full screen, her free voice talks instead of her HD voice, so the game gets the graphics card";
            hdGames.Visible = false;
            callMode = Switch("Call mode (beta)", 0, 394 + AnswerRow, delegate { if (!syncing) neonApp.PressCallMode(); });
            callMode.AccessibleName = "Call mode. Only your mic or typing can confirm requests. Pick what she hears from the call app's name on her call panel";
            voiceInMic = (Toggle)HerPanel(VoiceMixTree, 0, 180, small, false)["Her voice in your mic"];
            voiceInMic.AccessibleName = "Her voice plays into your mic only in call mode; your own mic goes through it all the time. Pick CABLE Output or Steam Streaming Microphone in your call app.";
            voiceInMicNote = Caption(MicMix.PickLine(MicMix.CableEnd), 28, MixAt + 26, small, Faint);
            voiceInMicNote.AutoSize = false;
            voiceInMicNote.AutoEllipsis = true;
            voiceInMicNote.Size = new Size(328, 22);
            ((Note)voiceInMicNote).Hovers = true;
            voiceInMicState = Caption("", 28, MixAt + 50, small, Faint);
            voiceInMicState.AutoSize = false;
            voiceInMicState.AutoEllipsis = true;
            voiceInMicState.Size = new Size(328, 22);
            ((Note)voiceInMicState).Hovers = true;
            folding.Add(voiceInMicState);
            ((Note)voiceInMicState).Folds = true;
            cableKey = Make("Get VB-CABLE", 244, MixAt + 76, 112, 22, delegate { neonApp.SetUpCable(); }, "Her voice in your mic");
            cableKey.AccessibleName = Packaged.Is ? "Get VB-CABLE: opens VB-Audio's page, where you can get it. VB-CABLE is donationware from vb-cable.com" : "Get VB-CABLE: opens VB-Audio's own setup, which Windows asks you to let run. Click Install Driver in it, then restart your PC if she asks. VB-CABLE is donationware from vb-cable.com";
            cableKey.Visible = false;
            mixInputMenu = Dropdown();
            mixInputMenu.Closed += delegate { mixInputsWaiting = false; };
            mixInput = Make("Input: default", 28, MixAt + 76, 328, 22, delegate { ShowMixInputs(mixInput); }, "Her voice in your mic");
            mixInput.Chevron = true;
            // Device names are theirs and any length, so a long one is cut with an ellipsis rather than overflowing.
            mixInput.Ellipsis = true;
            mixInput.AccessibleName = "Her mix's input: the mic that goes in with her voice";
            mixOutputMenu = Dropdown();
            mixOutputMenu.Closed += delegate { mixOutputsWaiting = false; };
            mixOutput = Make("Output: none", 28, MixAt + 104, 244, 22, delegate { ShowMixOutputs(mixOutput); }, "Her voice in your mic");
            mixOutput.Chevron = true;
            mixOutput.Ellipsis = true;
            mixOutput.AccessibleName = "Her mix's output: the virtual mic it plays into, which you pick as your mic in your call app";
            mixHow = Make("How to", 280, MixAt + 104, 76, 22, delegate { OpenMix(); }, "Her voice in your mic");
            mixHow.AccessibleName = "How to set up her voice in your mic for your call app";
            micLoudnessName = Flushed(Caption("Her voice in your mic: loudness", 28, MixAt + 134, Type(9.5f), Rose));
            micLoudness = new Slider(MicLevels);
            micLoudness.Font = Type(9.5f);
            micLoudness.Bounds = new Rectangle(28, MixAt + 158, 328, 22);
            micLoudness.AccessibleName = "Her voice in your mic: loudness";
            Controls.Add(micLoudness);
            micLoudness.Changed += delegate { if (!syncing) neonApp.SetMicLoudness(50 + micLoudness.Value * 10); };
            micMeterName = Flushed(Caption(MicMeterName(0), 28, MixAt + 188, Type(9.5f), Rose));
            micMeter = new MicMeter { Bounds = new Rectangle(28, MixAt + 212, 266, 26), Read = neonApp.MicHeard };
            micMeter.AccessibleName = "Mic sensitivity: drag the line to where your talking starts, above the mountain for the background noise; Auto beside it";
            micMeter.Picked += delegate(int spot) { if (syncing) return; neonApp.SetMicGate(spot); micMeterName.Text = MicMeterName(spot); ShowMicAuto(); };
            // The bar listens while it shows, voice chat on or off, the way a call app's settings page does; minimised, it
            // lets the mic go.
            micMeter.VisibleChanged += delegate { neonApp.MeterEars(MeterSeen); };
            Resize += delegate { neonApp.MeterEars(MeterSeen); };
            Controls.Add(micMeter);
            // Auto in one click, lit while it's on.
            micAuto = Make("Auto", 300, MixAt + 214, 56, 22, delegate { if (!syncing) PressMicAuto(); }, "Mic sensitivity");
            micAuto.AccessibleName = "Mic sensitivity: Auto, the line follows the background noise";
            talkBar = Switch("Type / Talk bar", 0, MixAt + 242, delegate { if (!syncing) neonApp.ToggleTalkBar(); });
            int afterVoice = Controls.Count;
            // MOVES, from its tree (MovesTree): her mini player shows what's playing while music plays, with her perched on it;
            // Pop-ins is how often Check in on me brings her over to say hi.
            Dictionary<string, Control> moves = HerPanel(MovesTree, 0, 442, small);
            popTimes = (Key)moves["Pop-in times"];
            popTimes.AccessibleName = "Pop-in times: set the shortest and longest wait in minutes";
            miniPlayer = (Toggle)moves["Mini player"];
            miniPlayer.AccessibleName = "Mini player. It shows what's playing while music plays, and she sits on it";
            wander = (Slider)moves["Wander"];
            wander.AccessibleName = "How much she wanders";
            wanderName = new Readout(wander);
            sleepAfter = (Slider)moves["Sleep"];
            sleepAfter.AccessibleName = "How long until she falls asleep";
            sleepName = new Readout(sleepAfter);
            pops = (Slider)moves["Pop-ins"];
            pops.AccessibleName = "How often she pops in to say hi";
            popsName = new Readout(pops);
            dance = (Toggle)moves["Dance to music"];
            intro = (Toggle)moves["Glitch in at startup"];
            // KEYS, from its tree (KeysTree).
            Dictionary<string, Control> keyRows = HerPanel(KeysTree, 0, 648, small);
            talkKeys = (Key)keyRows["Talk: Ctrl + Alt + V"];
            talkKeys.AccessibleName = "Her talk key. Click, press new keys, then Confirm";
            muteKeys = (Key)keyRows["Mic toggle: Ctrl + Alt + N"];
            muteKeys.AccessibleName = "Her mic toggle key: each press opens or closes your mic. Click, press new keys, then Confirm, or Off";
            typeKeys = (Key)keyRows["Type: Ctrl + Alt + T"];
            typeKeys.AccessibleName = "Her typing key. Click, press new keys, then Confirm";
            hideKeys = (Key)keyRows["Hide/show: Ctrl + Alt + H"];
            hideKeys.AccessibleName = "Her hide key. Click, press new keys, then Confirm";
            quietKeys = (Key)keyRows["Quiet: Ctrl + Alt + P"];
            quietKeys.AccessibleName = "Her quiet key: she only talks when you talk to her until you press it again. Click, press new keys, then Confirm";
            // Hold to talk, on any key or mouse button. It's read rather than taken, so it still does its own job in a game.
            pushKeys = (Key)keyRows["Push to talk: not set"];
            pushKeys.AccessibleName = "Her push-to-talk key: hold it to talk to her, with a game in front too. Click, press a key or a mouse button, then Confirm";
            // Voice activation: her ears hear by themselves. Push to talk: the mic opens only while the push key is held.
            micModeMenu = Dropdown();
            micModeMenu.AccessibleName = "Mic mode choices";
            micModeKey = (Key)keyRows["Mic mode"];
            micModeKey.AccessibleName = "Mic mode: Voice activation, Push to talk or On demand";
            gameKeys = (Key)keyRows["Gaming Mode: Ctrl + Alt + G"];
            gameKeys.AccessibleName = "Her Gaming Mode key: she reacts to your game until you close it. Click, press new keys, then Confirm";
            frameKeys = (Key)keyRows["Mainframe: Ctrl + Alt + M"];
            frameKeys.AccessibleName = "Her Mainframe key: it opens her Mainframe from anywhere, and closes it when it's in front. Click, press new keys, then Confirm";
            // The first key pressed while picking is always taken, so Enter, Esc and Tab can be her keys too. After that Enter
            // confirms and Esc cancels, but a key that types or moves needs a click on Confirm. Confirm and Cancel show in KEYS'
            // band while one is being picked.
            confirmKeys = (Key)keyRows["Confirm"];
            confirmKeys.Accent = Cyan;
            confirmKeys.Loud = true;
            confirmKeys.AccessibleName = "Confirm her new keys";
            cancelKeys = (Key)keyRows["Cancel"];
            cancelKeys.AccessibleName = "Cancel and keep her old keys";
            clearKeys = (Key)keyRows["Off"];
            clearKeys.AccessibleName = "Turn this key off";
            confirmKeys.Visible = cancelKeys.Visible = clearKeys.Visible = false;
            // One line under the Mainframe key's row, with a row of its own before GAMES (KeysNoteRow): a note that wrapped
            // ran into GAMES' heading. A longer one ends in "..." and the whole of it shows on hover, as the voice note does.
            keysNote = (Label)keyRows["Keys note"];
            keysNote.Text = "";
            keysNote.AutoSize = false;
            keysNote.AutoEllipsis = true;
            keysNote.Size = new Size(328, 20);
            ((Note)keysNote).Hovers = true;
            // Reserve the new row before saving positions for voice changes and scaling.
            for (int i = voiceFrom; i < Controls.Count; i++) Controls[i].Top += Row;
            for (int i = afterVoice; i < Controls.Count; i++)
            {
                Controls[i].Top += Row * 2 + 22 + MixRows - Row * 4 + AnswerRow;
                underVoice.Add(new KeyValuePair<Control, int>(Controls[i], Controls[i].Top));
            }
            foreach (Control mixRow in MixControls) underVoice.Add(new KeyValuePair<Control, int>(mixRow, mixRow.Top));
            underVoice.Add(new KeyValuePair<Control, int>(callMode, callMode.Top));
            underVoice.Add(new KeyValuePair<Control, int>(talkBar, talkBar.Top));
            // SETTINGS, the top of the right column: how the Mainframe itself opens and looks. Built at the column's top, and
            // CAPRI and everything under it moved down below it once the column is built (SettingsDrop).
            // GENERAL SETTINGS, from its tree (GeneralTree).
            Dictionary<string, Control> general = HerPanel(GeneralTree, c, 58, small);
            settingsHead = (Head)general["GENERAL SETTINGS"];
            int settingsRows = Controls.IndexOf(settingsHead) + 1;
            rememberPanel = (Toggle)general["Save Mainframe position"];
            onTop = (Toggle)general["Always on top"];
            // Under Virtual Super Resolution her Mainframe came out tiny (Zenni). Auto grows it by how much bigger
            // the desktop is than the panel showing it; 100% to 200% sizes it by hand.
            frameSize = (Slider)general["Mainframe size"];
            frameSize.AccessibleName = "Mainframe size. Auto makes it bigger when Virtual Super Resolution or DSR shrinks a big desktop onto a smaller screen";
            frameSizeName = new Readout(frameSize);
            frameSize.Released += delegate { if (!syncing) { neonApp.SetMainframeSize(FrameSizes[frameSize.Value]); Rezoom(Wanted()); ShowFrameSize(); } };
            frameColours = (Slider)general["Mainframe colours"];
            frameColours.AccessibleName = "Mainframe colours. Night City is red and cyan; Black, White and Grey change the Mainframe, her menus, the Type box and her notes";
            // Each colour of hers, in a window of its own: zones down the left, a picker, the last colours used and presets.
            customColours = (Key)general["Custom colours..."];
            customColours.AccessibleName = "Custom colours: set each colour of her interface, kept with her settings";
            // Export and Import go right under the title, and the rest of SETTINGS a row lower for them.
            for (int below = settingsRows; below < Controls.Count; below++) Controls[below].Top += Row;
            BuildTransfer(c, 82);
            int neonAt = Controls.Count;
            // CAPRI, from its trees (NeonTree, NeonCareTree, NeonPatsTree). Hologram heads it, and everything else in it sits
            // a row lower for it. It stays reversible here even while clicks pass through her body (Lachy).
            Dictionary<string, Control> capriRows = HerPanel(NeonTree, c, 58, small);
            capriHead = (Head)capriRows["CAPRI"];
            hologram = (Toggle)capriRows["Hologram"];
            // Cognition engine under Hologram, the same setting as its Toggles row (asked twice); its words are its tip.
            betterTalk = (Toggle)capriRows["Cognition engine"];
            hologram.AccessibleName = "Hologram. Clicks pass through her body, talk pill and bubble. Turn this off to give her clicks back";
            // Every switch of hers in one window, a row under Hologram; her right-click menu's Toggles opens it too.
            togglesKey = (Key)capriRows["Toggles..."];
            togglesKey.AccessibleName = "Toggles: every switch of hers in one window, a fold per group";
            // The Quiet timer, Focus mode and Focus / Quiet settings under it; Mute her joins over the Quiet timer.
            BuildQuiet(c, 82 + Row * 3);
            int afterHologram = Controls.Count;
            Dictionary<string, Control> careRows = HerPanel(NeonCareTree, c, 58, small, false);
            sizeSlider = (Slider)careRows["Size"];
            sizeSlider.AccessibleName = "Her size";
            sizeName = new Readout(sizeSlider);
            checkIns = (Toggle)careRows["Check in on me"];
            careMenu = Dropdown();
            for (int careRow = 0; careRow < careToggles.Length; careRow++)
            {
                CareKind careKind = (CareKind)careRow;
                Toggle careToggle = (Toggle)careRows[Care.Names[careRow]];
                careToggle.AccessibleName = "Check in on me: " + Care.Names[careRow] + " check-in" + (careKind == CareKind.Eyes ? ", look away for 20 seconds" : careKind == CareKind.Meal ? ", mealtimes from noon, if you've been here since before lunch" : "");
                careToggles[careRow] = careToggle;
                Key careTime = (Key)careRows[Care.Names[careRow] + " time"];
                careTime.Text = "";
                careTimes[careRow] = careTime;
            }
            careEdit = (Key)careRows["Edit check-in lines"];
            careEdit.AccessibleName = "Check in on me: edit her check-in lines in check-ins.md; remove lines to silence a check-in";
            int afterCare = Controls.Count;
            Dictionary<string, Control> patRows = HerPanel(NeonPatsTree, c, 58, small, false);
            // A longer Interaction stroke keeps the cursor brushing past her from counting as a pat. Head pats are always on.
            patStroke = (Slider)patRows["Interaction stroke"];
            patStroke.AccessibleName = "How long a stroke over her a head pat needs";
            upsetChaos = (Toggle)patRows["Chaos when upset"];
            upsetChaos.AccessibleName = "Chaos when upset. Insulting her can set her clones off until you hold Esc";
            legacyStand = (Toggle)patRows["Legacy stand"];
            legacyStand.AccessibleName = "Legacy stand. She goes back to her old stand";
            jealousAIs = (Toggle)patRows["Jealous of other AIs"];
            jealousAIs.AccessibleName = "Jealous of other AIs. Teases when another AI comes to the front";
            closeAIs = (Toggle)patRows["Close other AIs for me"];
            closeAIs.AccessibleName = "Close other AIs for me. Asks before closing only the apps you choose";
            jealousMenu = Dropdown();
            jealousApps = (Key)patRows["Apps she may close"];
            jealousApps.AccessibleName = "Choose which other AIs she may ask to close";
            foreach (JealousApp app in Jealous.Apps)
            {
                string id = app.Id;
                jealousMenu.Items.Add(Choice(app.Name, false, delegate { neonApp.ChooseJealous(id); }));
            }
            int afterPats = Controls.Count;
            // WATCH, from its tree (WatchTree).
            Dictionary<string, Control> watching = HerPanel(WatchTree, c, 208, small);
            watch = (Toggle)watching["Watch my screen"];
            watch.AccessibleName = "Watch my screen. She comments now and then about the desktop. Game comments have their own Comments setting under GAMES";
            screenMenu = Dropdown();
            screens = (Key)watching["Screens"];
            screens.Ellipsis = true;
            screens.AccessibleName = "Screens to watch: All screens";
            caughtUp = (Toggle)watching["Remember what she sees"];
            caughtUp.AccessibleName = "Remember what she sees. What she saw on your screen stays in her memory for three hours even when she said nothing about it, which uses a little more of your API";
            gap = (Slider)watching["Every"];
            gap.AccessibleName = "Time between glances";
            gapName = new Readout(gap);
            watchMemory = (Slider)watching["Watch-along memory"];
            watchMemory.AccessibleName = "Lines of PC dialogue held in memory while watching together. The oldest half becomes a note when Remember what she sees is on";
            watchMemoryName = new Readout(watchMemory);
            int afterWatchMemory = Controls.Count;
            // BRAIN, from its trees (BrainHuskTree, BrainVerbosityTree, BrainRepliesTree, BrainFallbackTree).
            Dictionary<string, Control> husk = HerPanel(BrainHuskTree, c, 330, small);
            huskMenu = Dropdown();
            huskMenu.AccessibleName = "Code/Husk Mode choices";
            huskMode = (Key)husk["Code/Husk Mode"];
            huskMode.AccessibleName = "Code/Husk Mode";
            for (int i = 0; i < HuskWatch.Names.Length; i++)
            {
                int choice = HuskWatch.Modes[i];
                huskMenu.Items.Add(Choice(HuskWatch.Names[i], false, delegate { neonApp.SetHusk(choice); }));
            }
            thinkingMenu = Dropdown();
            thinkingMenu.AccessibleName = "Thinking choices";
            thinkingMenu.Opening += delegate { FillThinking(); };
            thinkingLevel = (Key)husk["Thinking"];
            thinkingLevel.Text = ThinkingLevels.Names[0];
            thinkingLevel.AccessibleName = "Thinking";
            for (int i = 0; i < ThinkingLevels.Names.Length; i++)
            {
                int level = i;
                thinkingMenu.Items.Add(Choice(ThinkingLevels.Names[i], false, delegate { neonApp.SetThinking(level); }));
            }
            thinkingExtra = (Key)husk["Extra request JSON"];
            thinkingExtra.Chevron = false;
            thinkingExtra.AccessibleName = "Extra request JSON";
            int afterHusk = Controls.Count;
            huskVerbosity = (Toggle)HerPanel(BrainVerbosityTree, c, 330, small, false)["Verbosity"];
            huskVerbosity.AccessibleName = "Verbosity. On shows each tool the coding assistant runs. Off keeps only starts, finishes, questions and crashes";
            int afterVerbosity = Controls.Count;
            Dictionary<string, Control> replyRows = HerPanel(BrainRepliesTree, c, 330, small, false);
            stayOnModel = (Toggle)replyRows["Cloud model lock"];
            stayOnModel.AccessibleName = "Cloud model lock. When an NVIDIA model gets stuck she says so instead of switching to another one";
            replies = (Slider)replyRows["Replies"];
            replies.AccessibleName = "Reply length";
            repliesName = new Readout(replies);
            recall = (Slider)replyRows["Memory"];
            recall.AccessibleName = "How much of the chat she keeps";
            recallName = new Readout(recall);
            memorySize = (Slider)replyRows["Memory size"];
            memorySize.AccessibleName = "Memory size in tokens for Ollama and her built-in brain. Auto grows when an ask needs more";
            memorySizeName = new Readout(memorySize);
            replyLength = (Slider)replyRows["Max reply"];
            replyLength.AccessibleName = "The longest reply she can give, in tokens. Auto keeps to Replies above; 2K or 8K lets her run on. Jobs keep more room when they need it";
            replyLengthName = new Readout(replyLength);
            bubble = (Slider)replyRows["Bubble"];
            bubble.AccessibleName = "How long her replies stay up";
            bubbleName = new Readout(bubble);
            followUps = (Toggle)replyRows["Follow-up messages"];
            followUps.AccessibleName = "Follow-up messages. Sometimes she adds a second thought after her answer. Your typing or speech drops it";
            int afterFollowUps = Controls.Count;
            // D-002: the custom model, from BrainModelTree, goes to SETUP with FALLBACK's rows, at the foot of BRAIN there. Local servers
            // is SETUP's Provider key: the one address book, LM Studio and the rest at their usual addresses.
            int fallbackFrom = Controls.Count;
            Dictionary<string, Control> modelRows = HerPanel(BrainModelTree, c, 330, small, false);
            custom = (Entry)modelRows["Custom model name"];
            custom.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseCustom(); } };
            Explain(modelRows["Use"], "Custom model name");
            customNote = (Label)modelRows["Custom model note"];
            customNote.AutoSize = false;
            customNote.AutoEllipsis = true;
            customNote.Size = new Size(328, 28);
            customNote.Text = "";
            // Shown only with words in it: empty, the spacing guide passes it by, and its box painted the page's ground over
            // whichever FALLBACK row came to sit under it.
            customNote.Visible = false;
            customNote.TextChanged += delegate { customNote.Visible = customNote.Text.Length > 0; };
            // Local fallback: the cloud stays first, and this says whether a local brain answers when it does not.
            // Which one is the dropdown under it, filled from what Refresh can find; with none, it offers to set
            // her own up as the backup.
            Dictionary<string, Control> fallbackRows = HerPanel(BrainFallbackTree, c, 330, small, false);
            // Online fallback is its own switch, apart from the Cognition engine's: on, a free brain takes whole asks.
            onlineFallback = (Toggle)fallbackRows["Online fallback"];
            onlineFallback.AccessibleName = "Online fallback. A free online brain answers in full when no key is in use, or when her brain fails or refuses";
            localFallback = (Toggle)fallbackRows["Local fallback"];
            localFallback.AccessibleName = "Local fallback. When the cloud brain doesn't answer, a local brain on this PC answers instead";
            // The list the dropdown under it shows is a library, made while she finds her brain at start and kept. Only this
            // looks again, so the wait of asking what is on this PC comes when they ask for it and never on opening a list.
            fallbackRefresh = (Key)fallbackRows["Fallback list"];
            fallbackRefresh.Chevron = false;
            fallbackRefresh.AccessibleName = "Fallback list: look again for the brains on this PC";
            fallbackMenu = Dropdown();
            fallbackMenu.AccessibleName = "Fallback brain choices";
            fallbackMenu.Opening += delegate { FillFallback(); };
            fallbackBrain = (Key)fallbackRows["Fallback brain"];
            // A model's name is as long as whoever named it made it, so it trails off like a mic's does.
            fallbackBrain.Ellipsis = true;
            fallbackBrain.AccessibleName = "Fallback brain";
            // Which brains are in use right now, lit when they are, and which of the two goes first. The order only
            // means something with both, so it stays dimmed until there is a cloud brain and a local fallback.
            cloudLight = (Key)fallbackRows["Brains in use 1"];
            localLight = (Key)fallbackRows["Brains in use 2"];
            foreach (Key light in new[] { cloudLight, localLight }) { light.Cursor = Cursors.Default; light.TabStop = false; light.Accent = Cyan; light.Lamp = true; }
            // Two keys, the way the lights above sit: Secondary keeps the cloud first, Primary puts this PC first.
            cloudPriority = (Key)fallbackRows["Secondary"];
            cloudPriority.AccessibleName = "Local priority: Secondary. The cloud first, this PC if it fails";
            localPriority = (Key)fallbackRows["Primary"];
            localPriority.AccessibleName = "Local priority: Primary. This PC first, the cloud if it fails";
            foreach (Key choice in new[] { cloudPriority, localPriority }) choice.StateValue = true;
            int afterFallback = Controls.Count;
            // HABITS, from its tree (HabitsTree).
            Dictionary<string, Control> habits = HerPanel(HabitsTree, c, 656, small);
            vaultKey = (Key)habits["Obsidian vault"];
            vaultKey.AccessibleName = "Obsidian vault: keep her notes in your Obsidian vault";
            memoriesKey = (Key)habits["Open her memories"];
            memoriesKey.AccessibleName = "Open her memories: what she keeps about you, to edit, forget, add to or undo";
            // Her GIFs sits on the heading row with the other two keys; Settings gives the three a row of their own.
            gifsKey = (Key)habits["Her GIFs"];
            gifsKey.AccessibleName = "Her GIFs: add and name GIFs for her to send";
            startup = (Toggle)habits["Start with Windows"];
            discord = (Toggle)habits["Show on Discord"];
            cursor = (Toggle)habits["Use her cursor"];
            remembering = (Toggle)habits["Remember our chats"];
            remembering.AccessibleName = "Remember our chats. She keeps daily transcripts and memories.md on this PC, never uploaded";
            // SECURITY took Blackwall mode's place (Lachy): its button opens her SECURITY window. Blackwall mode is its
            // Blackwall preset now.
            security = (Key)habits["Security"];
            security.Text = "Security: " + Security.PresetName;
            security.AccessibleName = "Security: what she does on your PC without asking first";
            blackwallNote = (Label)habits["Security note"];
            blackwallNote.Text = Security.Short;
            blackwallNote.AutoSize = false;
            blackwallNote.TextAlign = ContentAlignment.MiddleRight;
            blackwallNote.Bounds = new Rectangle(28 + c, 796, 328, 18);
            // The line under the button isn't shown; its words stay for her help and the checks.
            blackwallNote.Visible = false;
            // Power saver: Off, In games or Always.
            powerSaver = (Slider)habits["Power saver"];
            powerSaver.AccessibleName = "Power saver: how lightly she runs in games, or always";
            powerSaverName = new Readout(powerSaver);
            musicApp = (Slider)habits["Music app"];
            musicApp.AccessibleName = "Music app: where she plays music when you don't name an app";
            musicAppName = new Readout(musicApp);
            // Her frames a second, every quiet loop of hers under 30; her sway takes 2 s at every rate; past 30, in-betweens as she sits.
            perchFps = (Slider)habits["Frame rate"];
            // Perch's row onwards: Power saver's and Music app's rows move them down two, below.
            int afterSaver = Controls.IndexOf(perchFps) - 1;
            perchFps.AccessibleName = "Her frames per second";
            perchFpsName = new Readout(perchFps);
            keepAwake = (Toggle)habits["Keep PC awake for jobs"];
            hideFullScreen = (Toggle)habits["Hide in full screen"];
            playerFullScreen = (Toggle)habits["Mini player over full screen"];
            exploreAway = (Toggle)habits["Explore while I'm away"];
            keepAwake.AccessibleName = "Keep PC awake for jobs. Keeps the PC and screen awake while a job runs, waits for your answer or watches for something";
            hideFullScreen.AccessibleName = "Hide in full screen. Gaming Mode takes priority; a manual hide stays hidden";
            playerFullScreen.AccessibleName = "Mini player over full screen. Works over borderless windows; exclusive full screen cannot show overlays";
            exploreAway.AccessibleName = "Explore while I'm away. Scrolls browser or reader pages without moving your mouse; your input stops her";
            exploreAfter = (Slider)habits["Explore after"];
            exploreAfter.AccessibleName = "How long you are away before she scrolls a browser or reader";
            exploreAfterName = new Readout(exploreAfter);
            // Power saver's and Music app's rows move the rest of HABITS down two.
            for (int belowSaver = afterSaver; belowSaver < Controls.Count; belowSaver++)
                if (Controls[belowSaver].Left >= c) Controls[belowSaver].Top += Row * 2;
            BuildSounds(c, exploreAfter.Top - 3);
            int gamesFrom = Controls.Count;
            // GAMES and CLIPS, from their trees (GamesTree, ClipsTree, ClipsRecordTree).
            Dictionary<string, Control> games = HerPanel(GamesTree, 0, 914, small);
            gamesHead = (Head)games["GAMES"];
            miniGames = (Key)games["Play..."];
            NameWords();
            gameNotes = (Key)games["Controls"];
            gameNotes.AccessibleName = "Game controls: teach her the keys before she plays";
            // What she says about a game they're playing, from what happens in it rather than on a timer.
            comments = (Slider)games["Comments"];
            comments.AccessibleName = "How chatty she is. Off stops game comments, in Gaming Mode too; Events only waits for game events. Chatty talks every 0 to 3 minutes and Annoying every minute, outside games too, through Watch my screen or Check in on me";
            commentsName = new Readout(comments);
            gapMin = (Slider)games["Conversation gap min"];
            gapMin.AccessibleName = "Conversation gap min. The shortest pause between her lines while you banter";
            gapMinName = new Readout(gapMin);
            gapMax = (Slider)games["Conversation gap max"];
            gapMax.AccessibleName = "Conversation gap max. The longest pause between her lines while you banter";
            gapMaxName = new Readout(gapMax);
            banter = (Toggle)games["Banter"];
            banter.AccessibleName = "Banter. A running conversation with you about you and what you're doing, at the pace people talk";
            // Her live reactions, on by default, under Comments since they only run while her comments do.
            liveReactions = (Toggle)games["Live reactions"];
            liveReactions.AccessibleName = "Live reactions. Quick game comments in her speech bubble. Mute her keeps them as text";
            // Game sounds, on by default, under Live reactions: off, big bursts of a game's sound stop counting, and hits,
            // deaths and kills still count.
            gameSounds = (Toggle)games["Game sounds"];
            gameSounds.AccessibleName = "Game sounds. Big bursts of your game's sound count as moments for her reactions and comments. Off, she ignores them and still reacts to hits, deaths and kills";
            // Talk in full screen, on by default, under Game sounds: off, full screen holds back the lines she starts on her own.
            talkFullScreen = (Toggle)games["Talk in full screen"];
            talkFullScreen.AccessibleName = "Talk in full screen. On, she talks over full-screen games and apps as usual. Off, full screen holds back her check-ins, jokes, news and nudges";
            gamingMode = (Toggle)games["Gaming Mode"];
            gamingMode.AccessibleName = "Gaming Mode. She reacts to your game until you close it. Asking her to activate gaming mode turns it on. Works best on MAX INTELLIGENCE.";
            fastHands = (Toggle)games["Fast hands in games"];
            instantReflex = (Toggle)games["Instant reflex"];
            instantReflex.AccessibleName = "Uses object recognition with client side blueprints to react within 50ms";
            // Mute her is built here and goes to CAPRI, above the Quiet timer, when the page is regrouped.
            gameMute = (Toggle)games["Mute her"];
            gameMute.AccessibleName = "Mute her. She stops talking on her own until you turn this off, and still answers when you talk to her";
            fastHands.AccessibleName = "Fast hands in games. On a Claude key she plays games on Claude Haiku, which moves about three times faster and costs far less. When she's stuck she asks the brain you picked, or Claude Sonnet if that's Haiku, and chat stays on the brain you picked";
            int clipsFrom = Controls.Count;
            Dictionary<string, Control> clipRows = HerPanel(ClipsTree, 0, 1186, small);
            clipHead = (Head)clipRows["CLIPS"];
            clipGames = (Toggle)clipRows["Clip my games"];
            clipGames.AccessibleName = "Clip my games. Keeps recent game video and PC sound in memory while the game is in front";
            clipMoments = (Toggle)clipRows["Save big moments"];
            clipMoments.AccessibleName = "Save big moments. Turns on Clip my games; her game comments can save a clip using your default length";
            Flushed(Caption("Save folder", 28, 1270, Type(9.5f), Rose));
            clipChoose = Make("Choose folder...", ValueAt, 1266, ValueWide, 22, delegate { PickClipFolder(); });
            clipChoose.AccessibleName = "Choose the folder for future clips";
            clipPath = Caption("", 28, 1294, small, Faint);
            clipPath.AutoSize = false;
            clipPath.AutoEllipsis = true;
            clipPath.Bounds = new Rectangle(28, 1294, 328, 20);
            Dictionary<string, Control> recordRows = HerPanel(ClipsRecordTree, 0, 1186, small, false);
            clipsFolder = (Key)recordRows["Open clips folder"];
            clipsFolder.AccessibleName = "Open your selected clips folder";
            clipLength = (Slider)recordRows["Default length"];
            clipLength.AccessibleName = "Default duration for clip that and automatic clips";
            clipRate = (Slider)recordRows["Frame rate"];
            clipRate.AccessibleName = "Target capture frame rate; may drop under load or the memory budget";
            clipSize = (Slider)recordRows["Resolution"];
            clipSize.AccessibleName = "Maximum clip resolution, keeping the game's shape without upscaling";
            clipBits = (Slider)recordRows["Video bitrate"];
            clipBits.AccessibleName = "H.264 video bitrate target; higher values make larger files";
            BuildWeather(1514);
            BuildDoomscroll(1642);
            // CLIPS, WEATHER and DOOMSCROLL make room for the three Banter rows in GAMES (Conversation gap min and max,
            // Banter); a panel takes the rows between its heading and the next, so GAMES' last rows would land in CLIPS.
            for (int belowGames = clipsFrom; belowGames < Controls.Count; belowGames++) Controls[belowGames].Top += Row * 3;
            int gamesTo = Controls.Count;
            // DANGER ZONE, built below everything else on the left, out of every shift above; its stock place is last.
            BuildDangerZone(2400);
            BuildMdSettings(2470);
            BuildChatRows(2470 + 24 + Row * 8);
            for (int talkSettingAt = afterWatchMemory; talkSettingAt < Controls.Count; talkSettingAt++)
                Controls[talkSettingAt].Top += (talkSettingAt >= afterFollowUps ? 56 : 28) + (Controls[talkSettingAt].Left >= c ? Row : 0);
            for (int huskRow = afterHusk; huskRow < Controls.Count; huskRow++)
                if (Controls[huskRow].Left >= c) Controls[huskRow].Top += Row * 3;
            for (int belowVerbosity = afterVerbosity; belowVerbosity < Controls.Count; belowVerbosity++)
                if (Controls[belowVerbosity].Left >= c) Controls[belowVerbosity].Top += Row;
            // Interaction stroke, Chaos when upset, Legacy stand and the three jealousy rows each take a row under the check-ins.
            for (int belowPats = afterPats; belowPats < Controls.Count; belowPats++)
                if (Controls[belowPats].Left >= c) Controls[belowPats].Top += Row * 6;
            for (int belowCare = afterCare; belowCare < Controls.Count; belowCare++)
                if (Controls[belowCare].Left >= c) Controls[belowCare].Top += Row * 8;
            for (int belowHologram = afterHologram; belowHologram < Controls.Count; belowHologram++)
                if (Controls[belowHologram].Left >= c) Controls[belowHologram].Top += Row * (3 + QuietRows);
            for (int belowSettings = neonAt; belowSettings < Controls.Count; belowSettings++)
                if (Controls[belowSettings].Left >= c) Controls[belowSettings].Top += SettingsDrop;
            // GAMES is measured off the last key row, a section header 42 under the row above it like every other band,
            // so it no longer drifts from the talk settings above.
            int gamesShift = frameKeys.Top + 42 + KeysNoteRow - Controls[gamesFrom].Top;
            for (int gameRow = gamesFrom; gameRow < gamesTo; gameRow++)
            {
                Controls[gameRow].Top += gamesShift;
                underVoice.Add(new KeyValuePair<Control, int>(Controls[gameRow], Controls[gameRow].Top));
            }
            int fallbackBase = onlineFallback.Top - 3;
            for (int i = first; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                if (i >= fallbackFrom && i < afterFallback)
                {
                    // Into SETUP, under BRAIN; its own refresh is Refresh providers now, so the Fallback list row goes.
                    int below = control.Top - fallbackBase;
                    bool listRow = below >= Row * 2 && below < Row * 3;
                    setupLeft.Add(new KeyValuePair<Control, int>(control, control.Left - c));
                    // The custom model's rows, built above Local fallback, sit at the foot of BRAIN over FALLBACK's heading.
                    if (below < 0) customTop[control] = control.Top - (custom.Top - 3);
                    else fallbackTop[control] = below - (below >= Row * 3 ? Row : 0);
                    if (listRow) control.Visible = false;
                    control.Left += Far;
                    Reachable(control, false);
                    continue;
                }
                pageLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                built[control] = control.Top;
                if (control.Top + control.Height + 24 > pageTall) pageTall = control.Top + control.Height + 24;
                Scrolls(control);
                control.Left += Far;
                Reachable(control, false);
                // Clicking into anything else while a key is being picked keeps the old key, so typing in a box is never swallowed.
                control.Enter += delegate { if (capturing != 0 && control != confirmKeys && control != cancelKeys && control != clearKeys && control != PickedKey) CancelKeys(); };
            }
            // The page as built, cut into panels and regrouped; its heights are measured off where its panels stack.
            Carve();
            KeysInPanels();
            Regroup();
            StageThree();
            // Her CAPRI panel reads CHARACTER; its id stays, so saved orders still find it.
            Panel character = FindPanel("CAPRI");
            if (character != null) character.Head.Text = "CHARACTER >";
            Panel chat = FindPanel("WATCH");
            if (chat != null) chat.Head.Text = ChatPanelName + " >";
            ApplyFolds();
            BuildGroups();
            pageTall = PageReachOf();
            BuildMods();
            BuildSetup();
            BuildTools();
            BuildPet();
            // Tamagotchi mode ends with the Mainframe put away or minimised, so nothing keeps drawing into a well no one sees.
            VisibleChanged += delegate { if (!Visible && petShown) ShowPetMode(false); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized && petShown) ShowPetMode(false); };
            // The refresh pulse picks up again when the window comes back on SETUP.
            Resize += delegate { if (setuped && WindowState != FormWindowState.Minimized && !pulse.Enabled) StartPulse(); };
            VisibleChanged += delegate { if (setuped && Visible && !pulse.Enabled) StartPulse(); };
            // Setup is in her title bar, though it is built with the Settings page.
            foreach (Key titled in new[] { advancedKey, settingsPageKey })
            {
                scrolled.Remove(titled);
                pageLeft.RemoveAll(entry => entry.Key == titled);
                Reachable(titled, true);
                titleRow.Add(titled);
            }
            Controls.Add(titleBand);
            TitleToFront();
            Controls.Add(topRim);
            Controls.Add(bottomRim);
            topRim.BringToFront();
            bottomRim.BringToFront();
            PrepareHints();
            RememberLayout(this);
            BuildChatOrder();
            Searching();
            Sync();
            Application.AddMessageFilter(this);
        }

        private static Button DialogButton(string text, int x, int y, int width, Color accent)
        {
            Button button = new Button { Text = text, Bounds = new Rectangle(x, y, width, 30), FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Neon.SheetInk, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = accent;
            return button;
        }

        private void EditNotes(bool memories)
        {
            try
            {
                // me.md is one of her own files, so it opens in her editor on its own tab like the rest. Only her
                // memories still use the plain window, since that one is not in the editor's list.
                if (!memories) { neonApp.OpenFiles("me.md"); return; }
                using (NoteWindow dialog = new NoteWindow(Brain.OpenNote(memories), "Her memories")) dialog.ShowDialog(this);
            }
            catch (System.IO.IOException) { Notice.Tell(this, "Couldn't read this note. Try opening it again.", "Her notes", true); }
            catch (UnauthorizedAccessException) { Notice.Tell(this, "Couldn't read this note. Check access to its folder.", "Her notes", true); }
        }

        private void ShowGameNotes()
        {
            using (Form dialog = new FramedWindow())
            {
                dialog.Text = "Game controls";
                dialog.AutoScaleMode = AutoScaleMode.Dpi;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ShowInTaskbar = false;
                dialog.MaximizeBox = dialog.MinimizeBox = false;
                dialog.BackColor = Ground;
                dialog.ForeColor = White;
                dialog.Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                dialog.ClientSize = new Size(480, 172);
                Label label = new Label { Text = "Game name", Bounds = new Rectangle(16, 16, 448, 20) };
                // Her trained games to pick from; any other game is typed in.
                ComboBox game = new ComboBox { Bounds = new Rectangle(16, 42, 448, 24), DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = White, AccessibleName = "Game name for controls" };
                game.Items.AddRange(GameNotes.Trained().ToArray());
                game.Text = GameNotes.Name(Hands.GameOpen());
                Label note = new Label { Text = "She reads these controls before each game job.", Bounds = new Rectangle(16, 78, 448, 30), ForeColor = Faint };
                Button edit = DialogButton("Edit controls", 16, 122, 128, Cyan);
                Button add = DialogButton("Add app", 152, 122, 100, Cyan);
                Button close = DialogButton("Close", 364, 122, 100, Edge);
                add.Click += delegate
                {
                    if (GameNotes.Name(game.Text).Length == 0) { note.Text = "Enter the game's name first."; return; }
                    try
                    {
                        string named = GameNotes.Add(game.Text);
                        bool listed = false;
                        foreach (object one in game.Items) listed |= string.Equals(one as string, named, StringComparison.OrdinalIgnoreCase);
                        if (!listed) game.Items.Add(named);
                        game.Text = named;
                        note.Text = named + " is on her list.";
                    }
                    catch (System.IO.IOException) { note.Text = "Couldn't add this game. Check its name and folder."; }
                    catch (UnauthorizedAccessException) { note.Text = "Couldn't add this game. Check access to its folder."; }
                };
                edit.Click += delegate
                {
                    if (GameNotes.Name(game.Text).Length == 0) { note.Text = "Enter the game's name first."; return; }
                    try
                    {
                        string before = GameNotes.Controls(game.Text);
                        using (NoteWindow page = new NoteWindow(GameNotes.OpenControls(game.Text), "Game controls")) page.ShowDialog(dialog);
                        // Saved with a change: her brain organises it so she reads it better.
                        GameNotes.AfterEdit(game.Text, before);
                    }
                    catch (System.IO.IOException) { note.Text = "Couldn't read these controls. Check the game's name and folder."; }
                    catch (UnauthorizedAccessException) { note.Text = "Couldn't read these controls. Check access to their folder."; }
                };
                close.Click += delegate { dialog.Close(); };
                dialog.AcceptButton = edit;
                dialog.CancelButton = close;
                dialog.Controls.AddRange(new Control[] { label, game, note, edit, add, close });
                dialog.ShowDialog(this);
            }
        }

        internal ContextMenuStrip MiniChoices()
        {
            ContextMenuStrip games = Dropdown();
            // Her own music sits with the other things she can play, so Play means Play.
            games.Items.Add(Choice("Music", false, delegate { neonApp.PlayMyMusic(); }));
            ToolStripMenuItem stopOrResume = Choice("Stop", false, delegate { neonApp.StopOrResume(); });
            games.Items.Add(stopOrResume);
            games.Items.Add(Choice("Show music player", false, delegate { neonApp.ShowMusicPlayer(); }));
            // Stop while music plays, Resume once it has stopped.
            games.Opening += delegate { stopOrResume.Text = neonApp.MusicStopped ? "Resume" : "Stop"; };
            games.Items.Add(new ToolStripSeparator());
            string[] names = { "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors" };
            string[] titles = { "Chess", "Connect four", "Tic-tac-toe", "Rock, paper, scissors" };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                games.Items.Add(Choice(titles[i], false, delegate { neonApp.PlayMini(name); }));
            }
            return games;
        }

        internal ContextMenuStrip ShowMiniGames()
        {
            if (miniMenu == null) miniMenu = MiniChoices();
            miniMenu.Show(miniGames, new Point(0, miniGames.Height));
            return miniMenu;
        }

        private void SaveClipOptions()
        {
            if (syncing) return;
            neonApp.SetClipOptions(ClipSettings.Lengths[clipLength.Value], ClipSettings.Rates[clipRate.Value], ClipSettings.Sizes[clipSize.Value], ClipSettings.Bitrates[clipBits.Value]);
        }

        private void PickClipFolder()
        {
            // Explorer's own window, as a browser's Save as opens, never the old folder tree.
            string folder = WorkPickers.Folder(this, "Choose where future DesktopNeon clips are saved", neonApp.ClipOptions.Folder);
            if (folder == null) return;
            string problem = neonApp.SetClipFolder(folder);
            if (problem != null) Notice.Tell(this, problem, "Clips", false);
        }

        private static Label Heading(string text, int y) { return new Label { Text = text, Bounds = new Rectangle(16, y, 488, 18), ForeColor = Neon.Amber, Font = Look.Mono(9f, FontStyle.Bold, GraphicsUnit.Point) }; }

        private static Label Hint(string text, int y, int height) { return new Label { Text = text, Bounds = new Rectangle(16, y, 488, height), ForeColor = Neon.SheetDim }; }

        // Memory vault, under HABITS: her notes can live in their Obsidian vault.
        private void ShowMemoryVault()
        {
            using (Form dialog = new FramedWindow())
            {
                dialog.SuspendLayout();
                dialog.AutoScaleMode = AutoScaleMode.None;
                dialog.Text = "Obsidian memory vault";
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.BackColor = Neon.Sheet;
                dialog.ForeColor = Neon.SheetInk;
                dialog.Font = Look.Mono(9f, FontStyle.Regular, GraphicsUnit.Point);
                dialog.ClientSize = new Size(520, 170);
                // Their own Obsidian vaults, read from Obsidian's list on this PC: picking one keeps her memories in its Capri Memories note.
                List<KeyValuePair<string, string>> vaults = Companion.ObsidianVaults();
                List<string> vaultNotes = new List<string> { "" };
                ComboBox vault = new ComboBox { Bounds = new Rectangle(16, 44, 368, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Neon.SheetInk };
                vault.AccessibleName = "Which Obsidian vault her memories go in";
                vault.Items.Add("Her own notes (no vault)");
                foreach (KeyValuePair<string, string> found in vaults) { vault.Items.Add("Vault: " + found.Key); vaultNotes.Add(System.IO.Path.Combine(found.Value, Companion.VaultNote)); }
                Action showVault = delegate
                {
                    string current = Companion.NotesIn(neonApp.Vault);
                    int at = current == null ? 0 : vaultNotes.FindIndex(delegate(string note) { return string.Equals(note, current, StringComparison.OrdinalIgnoreCase); });
                    if (at < 0)
                    {
                        // A note they picked with Browse stays as its own choice.
                        at = vaultNotes.FindIndex(1, delegate(string note) { return note.StartsWith("|", StringComparison.Ordinal); });
                        if (at < 0) { vault.Items.Add(""); vaultNotes.Add(""); at = vaultNotes.Count - 1; }
                        vault.Items[at] = "Note: " + System.IO.Path.GetFileName(current);
                        vaultNotes[at] = "|" + current;
                    }
                    vault.SelectedIndex = at;
                };
                bool showing = true;
                showVault();
                showing = false;
                Button pickVault = DialogButton("Browse", 392, 42, 112, Neon.SheetDim);
                Label vaultNote = Hint(neonApp.Vault.Length > 0 ? neonApp.VaultHere ? "She saves her memories to " + System.IO.Path.GetFileName(Companion.NotesIn(neonApp.Vault)) + "." : "That vault wasn't there when she started, so she's using her own notes." : vaults.Count > 0 ? "Pick one of your Obsidian vaults and her memories go in a note there." : "No Obsidian vaults found on this PC. Open one in Obsidian first, or Browse to a note.", 78, 34);
                Action<string> useVault = delegate(string chosen)
                {
                    vaultNote.Text = neonApp.SetVault(chosen);
                    showing = true;
                    showVault();
                    showing = false;
                };
                vault.SelectedIndexChanged += delegate { if (!showing && vault.SelectedIndex >= 0) useVault(vaultNotes[vault.SelectedIndex].TrimStart('|')); };
                pickVault.Click += delegate
                {
                    // A save box, so they can pick a note already in a vault or type a new one's name.
                    using (SaveFileDialog picker = new SaveFileDialog { Title = "Pick the note her memories go in", Filter = "Notes (*.md)|*.md", DefaultExt = "md", AddExtension = true, OverwritePrompt = false, CheckPathExists = true, FileName = Companion.VaultNote })
                    {
                        string current = Companion.NotesIn(neonApp.Vault);
                        if (current == null && vaults.Count > 0) current = System.IO.Path.Combine(vaults[0].Value, Companion.VaultNote);
                        if (current != null && System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(current))) { picker.InitialDirectory = System.IO.Path.GetDirectoryName(current); picker.FileName = System.IO.Path.GetFileName(current); }
                        if (picker.ShowDialog(dialog) == DialogResult.OK) useVault(picker.FileName);
                    }
                };
                Button close = DialogButton("Close", 404, 124, 100, Neon.SheetDim);
                close.Click += delegate { dialog.Close(); };
                dialog.CancelButton = close;
                dialog.Controls.AddRange(new Control[] { Heading("MEMORY VAULT >", 12), vault, pickVault, vaultNote, close });
                Fit(dialog);
                dialog.ShowDialog(this);
            }
        }

        // A section's band and title. x is 0 for the left column or Column for the right; the band spans the column.
        private Head Section(string title, int x, int y) { return Heading(this, title, new Point(28 + x, y), Type(10f, true), White, 352); }

        // A heading on any of her windows: a section's band and title, or with no span a window's own big red title.
        private static Head Heading(Control window, string text, Point at, Font font, Color colour, int span)
        {
            Head head = new Head();
            head.Text = text;
            head.Font = font;
            head.ForeColor = colour;
            head.BackColor = Ground;
            head.Span = span;
            // On her windows a section reads title, rule, then its rows: no tick, the words where the rows' words start. Her
            // Mainframe, Personality and Thinking keep their bands as they are.
            head.Titled = span > 0 && !(window is Mainframe) && !(window is PersonalitySheet) && !(window is ThinkingSheet);
            head.Location = at;
            window.Controls.Add(head);
            return head;
        }

        // A setting's name, on the left of its row.
        private Label Named(string name, int x, int y) { return Flushed(Caption(name, 28 + x, y + 6, Font, Rose)); }

        // A row's name drawn from its left edge, so it starts where a switch's name does.
        private static Label Flushed(Label name) { ((Note)name).Flush = true; return name; }

        // A setting with a slider: its name on the left of its row and its value's box on the right.
        private Slider Setting(string name, string[] steps, int x, int y, string spoken) { Label ignored; return Setting(name, steps, x, y, spoken, out ignored); }

        private Slider Setting(string name, string[] steps, int x, int y, string spoken, out Label label)
        {
            label = Named(name, x, y);
            Slider slider = new Slider(steps);
            slider.Font = Type(9.5f);
            slider.Bounds = new Rectangle(ValueAt + x, y + 3, ValueWide, 22);
            slider.AccessibleName = spoken;
            Controls.Add(slider);
            Explain(slider, name, "Mainframe.cs", label);
            return slider;
        }

        // An on or off setting's whole row: its name, then OFF and ON.
        private Toggle Switch(string name, int x, int y, EventHandler changed)
        {
            Toggle toggle = new Toggle();
            toggle.Text = name;
            toggle.Font = Font;
            toggle.Bounds = new Rectangle(28 + x, y + 3, 328, 22);
            toggle.CheckedChanged += changed;
            Controls.Add(toggle);
            Explain(toggle, name, Array.IndexOf(Care.Names, name) >= 0 ? "Care.cs" : "Mainframe.cs");
            return toggle;
        }

        private static string CareTimeName(CareKind kind, int time)
        {
            if (kind == CareKind.Late) return (time % 12 == 0 ? 12 : time % 12) + (time < 12 ? " am" : " pm");
            return time % 60 == 0 ? time / 60 + " h" : time + " min";
        }

        private void ChooseCareTime(CareKind kind)
        {
            CareChoices(kind);
            Key careButton = careTimes[(int)kind];
            careMenu.Show(careButton, new Point(0, careButton.Height));
        }

        private void CareChoices(CareKind kind)
        {
            careMenu.Items.Clear();
            int[] choices = kind == CareKind.Late ? new[] { 21, 22, 23, 0, 1, 2, 3, 4, 5 } : kind == CareKind.Meal ? new[] { 180, 240, 300, 360, 480 } : new[] { 15, 25, 30, 45, 60, 90, 120, 180, 240 };
            // Her sleep nudge starts on Auto: the bedtime she learns from when they actually go to bed.
            if (kind == CareKind.Late)
            {
                ToolStripMenuItem auto = new ToolStripMenuItem("Auto: when you usually go to bed (" + CareTimeName(kind, neonApp.BedtimeNow) + " now)");
                auto.Checked = neonApp.BedtimeAuto;
                auto.Click += delegate { neonApp.SetBedtimeAuto(); };
                careMenu.Items.Add(auto);
            }
            foreach (int careChoice in choices)
            {
                int careValue = careChoice;
                ToolStripMenuItem careItem = new ToolStripMenuItem(CareTimeName(kind, careValue));
                careItem.Checked = neonApp.CareTime(kind) == careValue && !(kind == CareKind.Late && neonApp.BedtimeAuto);
                careItem.Click += delegate { neonApp.SetCareTime(kind, careValue); };
                careMenu.Items.Add(careItem);
            }
        }

        private void UseNickname()
        {
            neonApp.SetNickname(nickname.Box.Text);
            nickname.Box.Text = neonApp.Nickname;
        }

        // A missing line stays missing: They/them is the neutral display and prompt fallback, not a choice made for them.
        private string PronounName()
        {
            string kept = Brain.PronounsIn(Brain.Notes());
            if (string.Equals(kept, "any pronouns", StringComparison.OrdinalIgnoreCase)) kept = "any";
            for (int i = 0; i < PronounValues.Length; i++)
                if (string.Equals(kept, PronounValues[i], StringComparison.OrdinalIgnoreCase)) return PronounNames[i];
            return kept.Length == 0 ? PronounNames[2] : kept;
        }

        private long pronounStamp = -1;
        private string pronounPath;

        private void SyncPronouns(bool force = true)
        {
            string path = Brain.MemoryPath;
            long stamp = Stamps.Of(path);
            if (!force && stamp == pronounStamp && path == pronounPath) return;
            pronounPath = path;
            pronounStamp = stamp;
            string shown = PronounName();
            pronouns.Text = shown;
            for (int i = 0; i < pronounMenu.Items.Count; i++)
            {
                ToolStripMenuItem item = pronounMenu.Items[i] as ToolStripMenuItem;
                if (item != null) item.Checked = string.Equals(shown, PronounNames[i], StringComparison.OrdinalIgnoreCase);
            }
        }

        private void ShowPronouns()
        {
            SyncPronouns();
            pronounMenu.Show(pronouns, new Point(0, pronouns.Height));
        }

        private void SetPronouns(int choice)
        {
            if (choice < 0 || choice >= PronounValues.Length) return;
            string problem = Brain.Jot("Pronouns", PronounValues[choice]);
            if (problem != null) { neonApp.Say(problem); return; }
            SyncPronouns();
        }

        internal string NicknameShown { get { return nickname.Box.Text; } }

        internal void TypeNickname(string typed) { nickname.Box.Text = typed; UseNickname(); }

#if CHECKS
        private string PronounsShown { get { return pronouns.Text; } }
        internal void CheckPronouns(List<string> checks, string output)
        {
            System.IO.Directory.CreateDirectory(output);
            string path = System.IO.Path.Combine(output, "me.md");
            string memoryWas = Brain.MemoryPath, watchedWas = Them.Watched;
            List<string> wrong = new List<string>();
            try
            {
                Brain.MemoryPath = path;
                Them.Watch(path);
                System.IO.File.WriteAllText(path, "# What Neon remembers about you\r\n\r\n- Into: games\r\n");
                SyncPronouns();
                if (PronounsShown != "They/them" || Brain.PronounsUnsaid() != Brain.TheyThem || System.IO.File.ReadAllText(path).IndexOf("Pronouns:", StringComparison.OrdinalIgnoreCase) >= 0)
                    wrong.Add("no line showed " + PronounsShown + " or changed the neutral fallback");

                string[] genders = { "boy", "girl", null, null };
                for (int i = 0; i < PronounValues.Length; i++)
                {
                    pronounMenu.Items[i].PerformClick();
                    for (int j = 0; j < PronounValues.Length; j++)
                        if (((ToolStripMenuItem)pronounMenu.Items[j]).Checked != (i == j)) wrong.Add("wrong check mark after " + PronounNames[i]);
                    string notes = System.IO.File.ReadAllText(path), gender = Them.Fill("Good %gender%.");
                    if (PronounsShown != PronounNames[i] || notes.IndexOf("- Pronouns: " + PronounValues[i], StringComparison.OrdinalIgnoreCase) < 0)
                        wrong.Add(PronounNames[i] + " did not save and read back");
                    if (genders[i] != null && gender != "Good " + genders[i] + ".") wrong.Add(PronounNames[i] + " made %gender% " + gender);
                }

                System.IO.File.WriteAllText(path, "# What Neon remembers about you\r\n\r\n- Pronouns: xe/xem\r\n- Into: games\r\n");
                Them.Watch(path);
                SyncPronouns();
                if (PronounsShown != "xe/xem") wrong.Add("custom pronouns read back as " + PronounsShown);
                string tail = "";
                for (int i = 0; i < 45; i++) tail += "\r\n- Into: games";
                System.IO.File.WriteAllText(path, "* Pronoun = xe/xem" + tail);
                SyncPronouns();
                if (PronounsShown != "xe/xem" || Brain.Notes().Split('\n').Length != 41)
                    wrong.Add("older pronouns must remain available alongside all forty recent notes");
                SetPronouns(1);
                if (System.IO.File.ReadAllText(path) != "- Pronouns: she/her" + tail || Them.Fill("Good %gender%.") != "Good girl.")
                    wrong.Add("editing the older key duplicated it or changed another note");

                string fresh = System.IO.Path.Combine(output, "new-profile.md");
                Brain.MemoryPath = fresh;
                Them.Watch(fresh);
                SyncPronouns(false);
                if (PronounsShown != "They/them" || Them.Fill("%he% %is%") != "They are" || System.IO.File.Exists(fresh))
                    wrong.Add("a new profile carried over the previous pronouns or wrote an unasked note");
                pronounMenu.Items[0].PerformClick();
                if (PronounsShown != "He/him" || Them.Fill("%he% %is%") != "He is")
                    wrong.Add("the first save did not update spoken pronouns immediately");
                if (Brain.Jot("Pronouns", Meeting.Pronouns("any")) != null) wrong.Add("could not save the meeting answer");
                SyncPronouns();
                if (PronounsShown != "Any" || !((ToolStripMenuItem)pronounMenu.Items[3]).Checked || Them.Fill("%he% %is%") != "They are")
                    wrong.Add("Get to know me and YOU disagree on Any");
                string merged = "- Pronouns:\r\n* Pronoun = xe/xem" + tail + "\r\n- Pronouns: she/her\r\n";
                System.IO.File.WriteAllText(fresh, merged);
                Them.Watch(fresh);
                SyncPronouns();
                if (PronounsShown != "xe/xem" || Them.Fill("%he% %is%") != "They are" || Brain.Notes().Contains("she/her") ||
                    System.IO.File.ReadAllText(fresh) != merged)
                    wrong.Add("older merged pronouns disagreed or changed on disk");
                if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong.ToArray()));
                checks.Add("PASS Mainframe > YOU pronouns: no line displays They/them without writing one and tells her never to guess; He/him, She/her, They/them and Any each save one me.md line and read back; %gender% is boy or girl only for those choices; custom pronouns remain visible");
            }
            finally
            {
                Brain.MemoryPath = memoryWas;
                Them.Watch(watchedWas);
                SyncPronouns();
            }
        }
#endif

        private void UseCustom()
        {
            customNote.Text = neonApp.ChooseCustomModel(custom.Box.Text, lastInstalled);
        }

        internal void TypeCustomModel(string name) { custom.Box.Text = name; UseCustom(); }

        internal string[] OllamaModelsShown { get { return lastInstalled; } }

        // For her checks: the saved local address, which the address book's local entries now sit beside.
        internal void TypeLocalAddress(string address) { customNote.Text = neonApp.SetLocalAddress(address); }

        internal string LocalAddressShown { get { return neonApp.LocalAddress; } }

        // Whether her settings page shows its advanced settings, and whether her language menu has a language ticked, for her
        // settings tool's check.
        internal bool LanguageIs(string language)
        {
            // The menu is filled when it opens; before that, the language shown on its key is the one picked.
            if (languageMenu.Items.Count == 0)
            {
                for (int row = 0; row < Brain.Languages.GetLength(0); row++) if (Brain.Languages[row, 1] == language) return languages.Text == Brain.Languages[row, 0];
                return false;
            }
            bool found = false;
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items))
                if ((string)item.Tag == language) { if (!item.Checked) return false; found = true; }
            return found;
        }

        // A language's native name, then its English one when they differ, like 日本語 (Japanese).
        internal static string LanguageName(string language)
        {
            for (int row = 0; row < Brain.Languages.GetLength(0); row++) if (Brain.Languages[row, 1] == language) return LanguageName(row);
            return language;
        }

        private static string LanguageName(int row)
        {
            string name = Brain.Languages[row, 0], english = Brain.Languages[row, 1];
            return name == english ? name : name + " (" + english + ")";
        }

        private ToolStripMenuItem LanguageItem(int row)
        {
            string picked = Brain.Languages[row, 1];
            ToolStripMenuItem item = Choice(LanguageName(row), false, delegate { neonApp.SetLanguage(picked); neonApp.ShowFreeVoices(); Sync(); });
            item.Tag = picked;
            return item;
        }

        internal static IEnumerable<ToolStripMenuItem> LanguageItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem entry in items)
            {
                ToolStripMenuItem item = entry as ToolStripMenuItem;
                if (item == null) continue;
                yield return item;
                if (item.HasDropDownItems)
                    foreach (ToolStripMenuItem child in LanguageItems(item.DropDownItems)) yield return child;
            }
        }

        private void FillLanguages(Rectangle area)
        {
            // A group's menu is one of her own dropdowns, which WinForms doesn't dispose with its item. Left behind, it stayed in
            // Dropdowns holding a font FitLanguages had already disposed, and the next look change threw "Parameter is not valid".
            List<ToolStripDropDown> groups = new List<ToolStripDropDown>();
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) if (item.HasDropDownItems) groups.Add(item.DropDown);
            while (languageMenu.Items.Count > 0) languageMenu.Items[0].Dispose();
            foreach (ToolStripDropDown group in groups) group.Dispose();
            languageMenu.Font = Font;
            if (languageFont != null) { languageFont.Dispose(); languageFont = null; }
            languageMenu.Items.Add(LanguageItem(0));
            languageCurrent = LanguageCurrent();
            languageMenu.Items.Add(languageCurrent);
            languageMenu.Items.Add(new ToolStripSeparator());
            List<int> rows = new List<int>();
            for (int i = 1; i < Brain.Languages.GetLength(0); i++) rows.Add(i);
            rows.Sort(delegate(int a, int b) { return StringComparer.OrdinalIgnoreCase.Compare(Brain.Languages[a, 1], Brain.Languages[b, 1]); });
            LanguageRows(languageMenu, rows, area, true);
            SyncLanguages();
            bool current = languageCurrent.Available;
            languageCurrent.Available = true;
            FitLanguages(area);
            languageCurrent.Available = current;
        }

        private ToolStripMenuItem LanguageCurrent()
        {
            return Choice("", true, delegate { neonApp.SetLanguage((string)languageCurrent.Tag); neonApp.ShowFreeVoices(); Sync(); });
        }

        private void LanguageRows(ToolStripDropDown menu, List<int> rows, Rectangle area, bool root)
        {
            if (!root)
            {
                foreach (int row in rows) menu.Items.Add(LanguageItem(row));
                if (menu.GetPreferredSize(Size.Empty).Height <= area.Height - 4 || rows.Count == 1) return;
                while (menu.Items.Count > 0) menu.Items[0].Dispose();
            }
            int count = (rows.Count + 3) / 4;
            for (int start = 0; start < rows.Count; start += count)
            {
                List<int> part = rows.GetRange(start, Math.Min(count, rows.Count - start));
                if (part.Count == 1) { menu.Items.Add(LanguageItem(part[0])); continue; }
                ToolStripMenuItem group = Choice(Brain.Languages[part[0], 1] + " - " + Brain.Languages[part[part.Count - 1], 1], false, null);
                ContextMenuStrip drop = Dropdown();
                drop.Opened += delegate { KeepLanguageMenu(drop); };
                group.DropDown = drop;
                menu.Items.Add(group);
                LanguageRows(drop, part, area, false);
            }
        }

        private void FitLanguages(Rectangle area)
        {
            for (;;)
            {
                Size size = languageMenu.GetPreferredSize(Size.Empty);
                foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items))
                    if (item.HasDropDownItems)
                    {
                        Size child = item.DropDown.GetPreferredSize(Size.Empty);
                        size = new Size(Math.Max(size.Width, child.Width), Math.Max(size.Height, child.Height));
                    }
                if (size.Width <= area.Width - 4 && size.Height <= area.Height - 4 || Points(languageMenu.Font) <= 1f) return;
                float ratio = Math.Min((area.Width - 4f) / size.Width, (area.Height - 4f) / size.Height);
                Font font = new Font(Font.FontFamily, Math.Max(1f, Points(languageMenu.Font) * ratio * 0.9f), Font.Style, GraphicsUnit.Point);
                languageMenu.Font = font;
                foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) if (item.HasDropDownItems) item.DropDown.Font = font;
                if (languageFont != null) languageFont.Dispose();
                languageFont = font;
            }
        }

        private static Point LanguageAt(Point at, Size size, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(at.X, area.Right - size.Width)), Math.Max(area.Top, Math.Min(at.Y, area.Bottom - size.Height)));
        }

        private void KeepLanguageMenu(ToolStripDropDown menu)
        {
            // On the screen of whatever opened it: VOICE's I speak row, or the setup card while the Mainframe is hidden or elsewhere.
            Control under = languageMenu.SourceControl;
            menu.Location = LanguageAt(menu.Location, menu.Size, Screen.FromControl(under == null ? this : under.FindForm() ?? this).WorkingArea);
        }

        internal ContextMenuStrip ShowLanguages()
        {
            return ShowLanguages(languages);
        }

        // The language menu under a button: VOICE's I speak row, or the setup card's.
        internal ContextMenuStrip ShowLanguages(Control under)
        {
            return ShowLanguages(under, Screen.FromControl(under.FindForm() ?? this).WorkingArea);
        }

        // The same with the screen room given, so the smoke can try a 1366 x 768 screen on any PC.
        internal ContextMenuStrip ShowLanguages(Control under, Rectangle area)
        {
            DismissHint();
            languageMenu.Close();
            FillLanguages(area);
            Point at = LanguageAt(under.PointToScreen(new Point(0, under.Height)), languageMenu.GetPreferredSize(Size.Empty), area);
            languageMenu.Show(under, under.PointToClient(at));
            return languageMenu;
        }

        // She answers in's menu: Same as I speak and Auto first, then her languages in groups, as I speak's menu has them.
        internal ContextMenuStrip ShowAnswers() { return ShowAnswers(Screen.FromControl(this).WorkingArea); }

        internal ContextMenuStrip ShowAnswers(Rectangle area)
        {
            DismissHint();
            answerMenu.Close();
            List<ToolStripDropDown> groups = new List<ToolStripDropDown>();
            foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) if (item.HasDropDownItems) groups.Add(item.DropDown);
            while (answerMenu.Items.Count > 0) answerMenu.Items[0].Dispose();
            foreach (ToolStripDropDown group in groups) group.Dispose();
            answerMenu.Font = Font;
            if (answerFont != null) { answerFont.Dispose(); answerFont = null; }
            answerMenu.Items.Add(AnswerItem(LanguagePair.SameName, null));
            answerMenu.Items.Add(AnswerItem(LanguagePair.AutoName, LanguagePair.Auto));
            answerMenu.Items.Add(new ToolStripSeparator());
            List<int> rows = new List<int>();
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) rows.Add(i);
            rows.Sort(delegate(int a, int b) { return StringComparer.OrdinalIgnoreCase.Compare(Brain.Languages[a, 1], Brain.Languages[b, 1]); });
            AnswerRows(answerMenu, rows, area, true);
            SyncAnswers();
            for (;;)
            {
                Size size = answerMenu.GetPreferredSize(Size.Empty);
                foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items))
                    if (item.HasDropDownItems) { Size child = item.DropDown.GetPreferredSize(Size.Empty); size = new Size(Math.Max(size.Width, child.Width), Math.Max(size.Height, child.Height)); }
                if (size.Width <= area.Width - 4 && size.Height <= area.Height - 4 || Points(answerMenu.Font) <= 1f) break;
                float ratio = Math.Min((area.Width - 4f) / size.Width, (area.Height - 4f) / size.Height);
                Font font = new Font(Font.FontFamily, Math.Max(1f, Points(answerMenu.Font) * ratio * 0.9f), Font.Style, GraphicsUnit.Point);
                answerMenu.Font = font;
                foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) if (item.HasDropDownItems) item.DropDown.Font = font;
                if (answerFont != null) answerFont.Dispose();
                answerFont = font;
            }
            Point at = LanguageAt(answers.PointToScreen(new Point(0, answers.Height)), answerMenu.GetPreferredSize(Size.Empty), area);
            answerMenu.Show(answers, answers.PointToClient(at));
            return answerMenu;
        }

        private ToolStripMenuItem AnswerItem(string text, string picked)
        {
            ToolStripMenuItem item = Choice(text, false, delegate { neonApp.SetAnswerLanguage(picked); neonApp.ShowFreeVoices(); Sync(); });
            item.Tag = picked ?? LanguagePair.Same;
            return item;
        }

        private void AnswerRows(ToolStripDropDown menu, List<int> rows, Rectangle area, bool root)
        {
            if (!root)
            {
                foreach (int row in rows) menu.Items.Add(AnswerItem(Brain.Languages[row, 1], Brain.Languages[row, 1]));
                if (menu.GetPreferredSize(Size.Empty).Height <= area.Height - 4 || rows.Count == 1) return;
                while (menu.Items.Count > 0) menu.Items[0].Dispose();
            }
            int count = (rows.Count + 3) / 4;
            for (int start = 0; start < rows.Count; start += count)
            {
                List<int> part = rows.GetRange(start, Math.Min(count, rows.Count - start));
                if (part.Count == 1) { menu.Items.Add(AnswerItem(Brain.Languages[part[0], 1], Brain.Languages[part[0], 1])); continue; }
                ToolStripMenuItem group = Choice(Brain.Languages[part[0], 1] + " - " + Brain.Languages[part[part.Count - 1], 1], false, null);
                ContextMenuStrip drop = Dropdown();
                group.DropDown = drop;
                menu.Items.Add(group);
                AnswerRows(drop, part, area, false);
            }
        }

        internal string AnswerShown { get { return answers.Text; } }

        private void SyncAnswers()
        {
            string answering = neonApp.AnswerLanguage;
            answers.Text = LanguagePair.Shown(answering);
            string tag = answering ?? LanguagePair.Same;
            foreach (ToolStripMenuItem item in LanguageItems(answerMenu.Items)) item.Checked = (string)item.Tag == tag;
            answers.Invalidate();
        }

        private void SyncLanguages()
        {
            string language = neonApp.Language;
            int row = 0;
            for (int i = 0; i < Brain.Languages.GetLength(0); i++) if (Brain.Languages[i, 1] == language) { row = i; break; }
            languages.Text = Brain.Languages[row, 0];
            languageCurrent.Text = LanguageName(row);
            languageCurrent.Tag = Brain.Languages[row, 1];
            languageCurrent.Available = row != 0;
            foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) item.Checked = (string)item.Tag == language;
            languages.Invalidate();
            if (languageMenu.Visible) KeepLanguageMenu(languageMenu);
        }

        internal bool SettingsShown { get { return paged; } }

        internal void ShowFreeKeys()
        {
            DismissHint();
            freeKeyMenu.Show(freeKey, new Point(freeKey.Width, freeKey.Height), ToolStripDropDownDirection.BelowLeft);
            freeKeyMenu.Items[0].Select();
        }

        internal bool FreeKeysShown { get { return freeKeyMenu.Visible; } }

        internal void ShowPlans()
        {
            DismissHint();
            planMenu.Show(planKey, new Point(planKey.Width, planKey.Height), ToolStripDropDownDirection.BelowLeft);
            planMenu.Items[0].Select();
        }

        internal bool PlansShown { get { return planMenu.Visible; } }

        internal void PickPlan(int index) { ((ToolStripMenuItem)planMenu.Items[index]).PerformClick(); planMenu.Close(); }

        internal bool PlanTicked(int index) { return ((ToolStripMenuItem)planMenu.Items[index]).Checked; }

        internal Rectangle PlanBounds { get { return planKey.Bounds; } }

        internal int FreeKeyChoices { get { return freeKeyMenu.Items.Count; } }

        internal void PickFreeKey(int index) { ((ToolStripMenuItem)freeKeyMenu.Items[index]).PerformClick(); freeKeyMenu.Close(); }

        internal void CloseFreeKeys() { freeKeyMenu.Close(); }

        internal string SizeStatus { get { return sizeName.Text; } }

        internal bool TypingShown { get { return typing.Checked; } }

        internal bool ListenNeonShown { get { return listenNeon.Checked; } }

        internal void ShowCallApp()
        {
            bool was = syncing;
            syncing = true;
            callMode.Checked = neonApp.CallModeOn;
            syncing = was;
            if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Sync();
        }

        internal string CallModeFits()
        {
            if (callMode.Left < 0 || callMode.Right > Scaled(356) || callMode.Top < hearingChoice.Bottom || callMode.Bottom > voiceInMic.Top) return "Call mode is outside its space.";
            foreach (Control other in Controls)
                if (callMode != other && other.Visible && other.Left < Scaled(Column) && !(other is Label && other.Text.Length == 0) && callMode.Bounds.IntersectsWith(other.Bounds)) return "Call mode overlaps " + other.AccessibleName + ".";
            if (TextRenderer.MeasureText(callMode.Text, callMode.Font, Size.Empty, TextFormatFlags.NoPadding).Width > callMode.NameRoom) return "Call mode does not fit.";
            return null;
        }

        internal string CallModeAt(float scale)
        {
            float was = Zoom;
            try { Rezoom(scale / DeviceScale() / TextScale()); ShowSettings(true); return CallModeFits(); }
            finally { Rezoom(was); }
        }

        internal void FlipListenNeon() { listenNeon.Checked = !listenNeon.Checked; }

        internal string HdGamesStatus { get { return hdGames.Visible ? (hdGames.Checked ? "on" : "off") : "-"; } }

        // Free voice in games has the row under Listen for Capri, shown only while her HD voice is on. Without it, MOVES and KEYS
        // move up into its row.
        private void ShowHdGames()
        {
            bool was = syncing, hd = neonApp.HdVoiceOn;
            syncing = true;
            hdGames.Visible = hd;
            hdGames.Checked = neonApp.HdGameRest;
            syncing = was;
            int lift = hd ? 0 : Row;
            if (lift == lifted) return;
            lifted = lift;
            int back = ShownScroll;
            ScrollPage(0);
            foreach (KeyValuePair<Control, int> entry in underVoice) entry.Key.Top = Scaled(entry.Value - lift);
            CloseGaps();
            ScrollPage(back);
        }

        // MOVES' and KEYS' controls with their tops as built, and how far up they've moved.
        private readonly List<KeyValuePair<Control, int>> underVoice = new List<KeyValuePair<Control, int>>();
        private int lifted;

        // Without a cable the switch can't go on, and her one line under it states the need; VB-CABLE's credit is in Get
        // VB-CABLE's tip. With Steam's mic only, Get VB-CABLE stays, since it usually sounds better. The switch goes off if the
        // cable goes away.
        internal void ShowVoiceInMic()
        {
            bool was = syncing, cable = neonApp.CableReady, on = neonApp.VoiceInMic;
            bool vb = neonApp.VbCableReady;
            string problem = neonApp.VoiceInMicProblem, setup = neonApp.CableSetupLine;
            syncing = true;
            voiceInMic.Checked = on;
            voiceInMic.Enabled = cable || on;
            micLoudness.Value = (neonApp.MicLoudness - 50) / 10;
            micMeterName.Text = MicMeterName(neonApp.MicGate);
            ShowMicAuto();
            syncing = was;
            string need = setup != null ? setup : problem != null ? problem : !cable ? MicMix.Missing : neonApp.CableFarOff ? MicMix.OffLine(neonApp.CableEnd) : "";
            voiceInMicNote.Text = cable ? MicMix.PickLine(neonApp.CableEnd) : need;
            bool stateWas = voiceInMicState.Text.Length > 0;
            voiceInMicState.Text = cable ? need : "";
            // Its line takes room only while it says something: the rows under it close up when it is empty.
            if (stateWas != (voiceInMicState.Text.Length > 0) && loaded) ArrangeRows();
            // Empty, it goes under Input and Get VB-CABLE, so it never takes their clicks.
            Control.ControlCollection siblings = voiceInMicState.Parent == null ? null : voiceInMicState.Parent.Controls;
            if (voiceInMicState.Text.Length == 0 && siblings != null && mixInput.Parent == voiceInMicState.Parent && cableKey.Parent == voiceInMicState.Parent)
            {
                int under = Math.Max(siblings.GetChildIndex(mixInput), siblings.GetChildIndex(cableKey));
                if (siblings.GetChildIndex(voiceInMicState) < under) siblings.SetChildIndex(voiceInMicState, under);
            }
            voiceInMicState.ForeColor = cable ? Hot : Faint;
            // Visible reads false while Settings isn't on screen, so the width goes by what it was set to.
            cableOffered = !vb && !neonApp.CableSetupOpen;
            cableKey.Visible = cableOffered;
            FitMixInput();
            Retext(mixInput, "Input: " + (neonApp.MixInputName ?? "no mic found"));
            Retext(mixOutput, "Output: " + (cable ? MicMix.EndOf(neonApp.MixOutput) : "none yet"));
            voiceInMic.Invalidate();
            voiceInMicNote.Invalidate();
            voiceInMicState.Invalidate();
            if (mixSheet != null && !mixSheet.IsDisposed && mixSheet.Visible) mixSheet.Sync();
        }

        private bool cableOffered;

        // Where the rows under her voice-in-mic note may start: under its second line while that line says something.
        private int MixLineBottom { get { return voiceInMicState.Text.Length > 0 ? voiceInMicState.Bottom : voiceInMicNote.Bottom; } }

        // While she looks for a brain (two minutes), No local pulses as Refresh providers does, its tip saying so; only with
        // SETUP on screen. The looking ending leaves it steady, and a brain found lights it as usual.
        internal const string SearchTip = "Checking for a local brain for 2 minutes.";
        private bool searchPulsing;
        private readonly Clock.Frames searchPulse = new Clock.Frames("no local pulse") { Interval = FadeMs };
        // A slow colour fade (2.6 s a round) needs no more than 30 a second; 120 is kept for what moves.
        private const int FadeMs = 33;
        private bool searchWired;

        internal void ShowBrainSearch()
        {
            if (localLight == null) return;
            if (!searchWired)
            {
                searchWired = true;
                // Refresh providers' pulse, its look and pace copied here so its own code stays as it is.
                searchPulse.Tick += delegate
                {
                    if (IsDisposed || !SearchShows()) { EndSearchPulse(); return; }
                    double wave = 0.6 + 0.4 * Math.Sin(Environment.TickCount / 2600.0 * 2 * Math.PI);
                    Color lit = Neon.Cyan, dark = Ground;
                    localLight.Accent = Color.FromArgb((int)(dark.R + (lit.R - dark.R) * wave), (int)(dark.G + (lit.G - dark.G) * wave), (int)(dark.B + (lit.B - dark.B) * wave));
                    localLight.Invalidate();
                };
            }
            if (!SearchShows()) { EndSearchPulse(); return; }
            if (!searchPulsing)
            {
                searchPulsing = true;
                localLight.Dimmed = false;
                SettingHint tip;
                if (hints.TryGetValue(localLight, out tip)) tip.Exact = SearchTip;
            }
            searchPulse.Start();
        }

        private bool SearchShows() { return setuped && Visible && WindowState != FormWindowState.Minimized && !neonApp.LocalInUse && neonApp.BrainSearching; }

        private void EndSearchPulse()
        {
            searchPulse.Stop();
            if (!searchPulsing || localLight == null) return;
            searchPulsing = false;
            localLight.Accent = Cyan;
            localLight.Dimmed = !neonApp.LocalInUse;
            SettingHint tip;
            if (hints.TryGetValue(localLight, out tip)) tip.Exact = null;
            localLight.Invalidate();
        }

        internal bool SearchPulsing { get { return searchPulsing; } }

        // Input ends just before Get VB-CABLE (at 244) or runs the whole column. It goes by the built layout, since Settings moves
        // hidden pages' controls off to the side, and a new Mainframe size puts every control back as built, so Rezoom calls
        // this again.
        private void FitMixInput() { mixInput.Width = Scaled(cableOffered ? 208 : 328); }

        private static void Retext(Control control, string text)
        {
            if (control.Text == text) return;
            control.Text = text;
            control.Invalidate();
        }

        private Control[] MixControls { get { return new Control[] { voiceInMic, voiceInMicNote, voiceInMicState, cableKey, mixInput, mixOutput, mixHow, micLoudnessName, micLoudness, micMeterName, micMeter, micAuto }; } }

        // The meter's name says whether the line follows the room or sits where they put it.
        private void ShowMicAuto() { micAuto.Picked = neonApp.MicGate <= 0; micAuto.Invalidate(); }

        // The Auto key as a check sees it: lit, and whether a press puts the line back to Auto.
        internal bool MicAutoLit { get { return micAuto.Picked; } }
        internal void PressMicAuto() { neonApp.SetMicGate(0); micMeterName.Text = MicMeterName(0); ShowMicAuto(); micMeter.Take(); }

        private static string MicMeterName(int spot)
        {
            return spot <= 0 ? "Mic sensitivity: Auto, follows background noise" : "Mic sensitivity: talk starts at " + (int)Math.Round(MicMeter.Decibels(MicMeter.SpotLevel(spot))) + " dB";
        }

        private bool MeterSeen { get { return micMeter != null && micMeter.Visible && WindowState != FormWindowState.Minimized; } }

        internal string MicMeterShown { get { return micMeterName.Text + " | " + micMeter.Said; } }

        // The meter as drawn now, for the checks' picture.
        internal Bitmap MicMeterPicture()
        {
            micMeterName.Text = MicMeterName(neonApp.MicGate);
            ShowMicAuto();
            micMeter.Take();
            Bitmap picture = new Bitmap(Math.Max(1, micMeter.Width), Math.Max(1, micMeter.Height));
            micMeter.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
            return picture;
        }

        internal string MicLoudnessShown { get { return micLoudness.Shown; } }

        internal void SlideMicLoudness(int index) { micLoudness.Slide(index); }

        // Her mix's Input and Output menus open at once and look in the background too, like VOICE's Mic menu.
        private bool mixInputsWaiting, mixOutputsWaiting;
        internal const string CheckingCables = "Still checking your virtual mics...";

        // Her mix's Input: the mic her ears use, or one of its own. Never a cable's far end, which carries her voice.
        private void ShowMixInputs(Control under)
        {
            MixInputChoices(null);
            mixInputMenu.Show(under, new Point(0, under.Height));
            neonApp.LookMics();
        }

        private void MixInputChoices(List<Mic> all)
        {
            string chosen = neonApp.MixInputPick;
            List<Mic> found = all == null ? null : all.FindAll(delegate(Mic mic) { return !MicMix.IsCableOut(mic.Name); });
            mixInputsWaiting = found == null;
            mixInputMenu.Items.Clear();
            mixInputMenu.Items.Add(Choice("Same as her ears (VOICE > Mic)", found == null ? string.IsNullOrEmpty(chosen) : Ears.Find(chosen, found) == null, delegate { mixInputsWaiting = false; neonApp.ChooseMixInput(null); }));
            if (found == null) { mixInputMenu.Items.Add(new ToolStripSeparator()); mixInputMenu.Items.Add(Checking(CheckingMics)); return; }
            if (found.Count > 0) mixInputMenu.Items.Add(new ToolStripSeparator());
            foreach (Mic mic in found)
            {
                string id = mic.Id;
                mixInputMenu.Items.Add(Choice(mic.Name, id == chosen, delegate { mixInputsWaiting = false; neonApp.ChooseMixInput(id); }));
            }
        }

        // Her mix's Output: VB-CABLE's or Steam's virtual mic, by the name Discord lists it under, or VB-CABLE's setup.
        private void ShowMixOutputs(Control under)
        {
            MixOutputItems(null);
            mixOutputMenu.Show(under, new Point(0, under.Height));
            neonApp.LookMixOutputs();
        }

        // Her look at your virtual mics is back, so an Output menu that's still checking fills in.
        internal void ShowMixChoices() { if (mixOutputsWaiting) MixOutputItems(neonApp.MixChoices); }

        private void MixOutputItems(List<Companion.MixChoice> cables)
        {
            string chosen = neonApp.MixOutputPick;
            bool vb = false;
            mixOutputsWaiting = cables == null;
            mixOutputMenu.Items.Clear();
            mixOutputMenu.Items.Add(Choice("Automatic: VB-CABLE, else Steam's", cables == null ? string.IsNullOrEmpty(chosen) : cables.Find(delegate(Companion.MixChoice each) { return each.Cable.Id == chosen; }) == null, delegate { mixOutputsWaiting = false; neonApp.ChooseMixOutput(null); }));
            mixOutputMenu.Items[0].ToolTipText = Brain.ProgramTip("VB-CABLE");
            if (cables == null) { mixOutputMenu.Items.Add(new ToolStripSeparator()); mixOutputMenu.Items.Add(Checking(CheckingCables)); return; }
            if (cables.Count > 0) mixOutputMenu.Items.Add(new ToolStripSeparator());
            foreach (Companion.MixChoice cable in cables)
            {
                string id = cable.Cable.Id;
                vb |= MicMix.IsVb(cable.Cable.Name);
                ToolStripMenuItem row = Choice(cable.Name, id == chosen, delegate { mixOutputsWaiting = false; neonApp.ChooseMixOutput(id); });
                if (MicMix.IsVb(cable.Cable.Name)) row.ToolTipText = Brain.ProgramTip("VB-CABLE");
                mixOutputMenu.Items.Add(row);
            }
            if (!vb)
            {
                mixOutputMenu.Items.Add(new ToolStripSeparator());
                mixOutputMenu.Items.Add(Choice("Get VB-CABLE (free)...", false, delegate { mixOutputsWaiting = false; neonApp.SetUpCable(); }));
                mixOutputMenu.Items[mixOutputMenu.Items.Count - 1].ToolTipText = Brain.ProgramTip("VB-CABLE");
            }
        }

        // Her voice in your mic's setup steps, over the Mainframe like VOICE LAYERS.
        private void OpenMix()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeMix();
            mixSheet.Sync();
            if (!mixSheet.Visible) mixSheet.Show(this);
            mixSheet.Activate();
            Timed(took, "mic mix");
        }

        private void MakeMix()
        {
            if (mixSheet != null && !mixSheet.IsDisposed && mixSheet.Zoom != zoom) { mixSheet.Dispose(); mixSheet = null; }
            if (mixSheet == null || mixSheet.IsDisposed) mixSheet = Kept(new MixSheet(this, SheetZoom(MixSheet.Wide, MixSheet.Tall)));
        }

        // Her voice in your mic's setup window as they'd see it, for the smoke test: what it says, what's crowded, and a picture.
        internal void ShowMixWindow() { OpenMix(); }

        internal string MixShown { get { return mixSheet == null || mixSheet.IsDisposed || !mixSheet.Visible ? null : mixSheet.Showing; } }
        internal string MixCallSteps { get { return mixSheet == null || mixSheet.IsDisposed ? null : mixSheet.CallSteps; } }
        internal static string MixAppName(string process) { return MixSheet.AppName(process); }

        internal void CloseMix() { if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Close(); }

        internal void FlipMix() { if (mixSheet != null && !mixSheet.IsDisposed) mixSheet.Flip(); }

        internal string MixSheetAt(float zoom, string picture, float grow = 1f)
        {
            using (MixSheet drawn = new MixSheet(this, zoom))
            {
                if (grow != 1f) { Grow(drawn, grow); FitText(drawn); }
                drawn.Show(this);
                drawn.Sync();
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        internal string MixRowsShown { get { return mixInput.Text + " | " + mixOutput.Text; } }

        internal string MixOutputChoices()
        {
            ShowMixOutputs(mixOutput);
            List<string> choices = new List<string>();
            foreach (ToolStripItem item in mixOutputMenu.Items) if (item is ToolStripMenuItem) choices.Add(item.Text);
            mixOutputMenu.Close();
            return string.Join(" | ", choices.ToArray());
        }

        // The switch, whether it can be clicked, the line under the note, the button and the note, for the smoke test.
        internal string VoiceInMicStatus { get { return (voiceInMic.Checked ? "on" : "off") + " | " + (voiceInMic.Enabled ? "open" : "locked") + " | " + (voiceInMicState.Text.Length > 0 ? voiceInMicState.Text : "-") + " | " + (cableKey.Visible ? cableKey.Text : "-") + " | " + voiceInMicNote.Text; } }

        internal void FlipVoiceInMic() { voiceInMic.Checked = !voiceInMic.Checked; }

        internal void PressCable() { if (cableKey.Visible && cableKey.Enabled) InvokeOnClick(cableKey, EventArgs.Empty); }

        // Her voice in your mic's rows fit the page with nothing over them: the switch's name in its room, the note and the line
        // inside the column, the button clear of the line, and MOVES or GAMES below them all.
        internal string VoiceInMicFits()
        {
            Rectangle page = PageArea;
            // A pixel past is the rounding of a scaled row against a scaled column (at Auto 142%, 507 against 506).
            int column = Scaled(356) + 1;
            if (TextRenderer.MeasureText(voiceInMic.Text, voiceInMic.Font, Size.Empty, TextFormatFlags.NoPadding).Width > voiceInMic.NameRoom) return "the switch's name doesn't fit";
            foreach (Control row in MixControls)
                if (row.Visible && !(row is Label && row.Text.Length == 0) && (!page.Contains(row.Bounds) || row.Right > column)) return (row.Text.Length > 0 ? row.Text : row.AccessibleName) + " pokes out (" + row.Bounds + " in " + page + ", column ends " + column + ")";
            if (voiceInMicNote.Top < voiceInMic.Bottom || voiceInMicState.Top < voiceInMicNote.Bottom) return "the note or the line overlaps the row above it";
            foreach (Control lifted in new Control[] { mixInput, cableKey })
                if (voiceInMicState.Text.Length == 0 && voiceInMicState.Bounds.IntersectsWith(lifted.Bounds) && Controls.GetChildIndex(voiceInMicState) < Controls.GetChildIndex(lifted)) return "the empty line lies over " + lifted.Text;
            if (cableKey.Visible && (cableKey.Left < mixInput.Right + Scaled(4) || cableKey.Top < MixLineBottom || TextRenderer.MeasureText(cableKey.Text, cableKey.Font).Width + Scaled(12) > cableKey.Width)) return "the button covers Input or doesn't fit";
            if (mixInput.Top < MixLineBottom || mixOutput.Top < Math.Max(mixInput.Bottom, cableKey.Bottom) || mixHow.Top < mixInput.Bottom || mixHow.Left < mixOutput.Right) return "Input, Output or How to overlaps a row";
            List<string> cableLines = new List<string>(CableSetup.Lines);
            cableLines.AddRange(new[] { MicMix.Missing, MicMix.Unopened, MicMix.ListFailed, MicMix.NoMic, MicMix.MicGone, MicMix.MutedLine(MicMix.CableEnd), MicMix.MutedLine(MicMix.SteamEnd), MicMix.OffLine(MicMix.CableEnd), MicMix.OffLine(MicMix.SteamEnd) });
            foreach (string line in cableLines)
                if (voiceInMicState.Left + TextRenderer.MeasureText(line, voiceInMicState.Font).Width > column) return "\"" + line + "\" doesn't fit";
            cableLines.AddRange(new[] { MicMix.PickLine(MicMix.CableEnd), MicMix.PickLine(MicMix.SteamEnd), CableSetup.Better });
            foreach (string note in cableLines)
                if (voiceInMicNote.Left + TextRenderer.MeasureText(note, voiceInMicNote.Font).Width > column) return "\"" + note + "\" doesn't fit";
            int below = int.MaxValue;
            foreach (KeyValuePair<Control, int> entry in underVoice)
                if (entry.Key.Visible && entry.Key.Left < Scaled(Column) && entry.Key.Top > voiceInMic.Top && Array.IndexOf(MixControls, entry.Key) < 0) below = Math.Min(below, entry.Key.Top);
            if (micLoudnessName.Top < Math.Max(mixOutput.Bottom, mixHow.Bottom) || micLoudness.Top < micLoudnessName.Bottom) return "loudness overlaps a row";
            if (TextRenderer.MeasureText(micLoudnessName.Text, micLoudnessName.Font).Width > Scaled(328)) return "the loudness name doesn't fit";
            if (micMeterName.Top < micLoudness.Bottom || micMeter.Top < micMeterName.Bottom) return "the mic meter overlaps a row";
            if (micAuto.Left < micMeter.Right + Scaled(4) || micAuto.Top < micMeterName.Bottom || micAuto.Right > Scaled(28 + 328) + 1) return "the Auto key covers the meter or leaves its column";
            foreach (string named in new[] { MicMeterName(0), MicMeterName(1), MicMeterName(100) })
                if (TextRenderer.MeasureText(named, micMeterName.Font).Width > Scaled(328)) return "the mic meter's name doesn't fit";
            int last = micMeter.Bottom;
            return below - Scaled(5) < last ? "the next section starts on top of it" : null;
        }

        internal bool PlayerShown { get { return miniPlayer.Checked; } }

        internal void FlipPlayer() { miniPlayer.Checked = !miniPlayer.Checked; }

        internal string HabitsStatus { get { return startup.Checked ? "startup" : "-"; } }

        internal bool DiscordShown { get { return discord.Checked; } }

        internal bool UpsetChaosShown { get { return upsetChaos.Checked; } }
        internal bool LegacyStandShown { get { return legacyStand.Checked; } }
        internal bool JealousShown { get { return jealousAIs.Checked; } }
        internal bool CloseAIsShown { get { return closeAIs.Checked; } }
        internal bool JealousChoicesEnabled { get { return closeAIs.Enabled && jealousApps.Enabled; } }
        internal void FlipJealous() { jealousAIs.Checked = !jealousAIs.Checked; }
        internal void FlipCloseAIs() { closeAIs.Checked = !closeAIs.Checked; }
        internal void PickJealousApp(int index) { jealousMenu.Items[index].PerformClick(); }
        internal bool JealousInPage { get { return !Hidden(jealousAIs) && !Hidden(closeAIs) && !Hidden(jealousApps); } }
        // Their names fit and their words are in the tips, with no line under the switches.
        internal bool JealousDescriptions { get { return TextRenderer.MeasureText(jealousAIs.Text, jealousAIs.Font).Width <= jealousAIs.NameRoom && TextRenderer.MeasureText(closeAIs.Text, closeAIs.Font).Width <= closeAIs.NameRoom && !string.IsNullOrEmpty(jealousAIs.AccessibleDescription) && !string.IsNullOrEmpty(closeAIs.AccessibleDescription); } }
        internal string LegacyStandTip { get { return legacyStand.AccessibleDescription; } }
        internal void FlipLegacyStand() { legacyStand.Checked = !legacyStand.Checked; }
        // How far down each column of the Settings page reaches in the view that's open, against the page's height.
        internal string PageReach
        {
            get
            {
                int left = 0, right = 0;
                foreach (KeyValuePair<Control, int> entry in pageLeft)
                {
                    if (Hidden(entry.Key)) continue;
                    if (entry.Value >= Column) right = Math.Max(right, entry.Key.Bottom);
                    else left = Math.Max(left, entry.Key.Bottom);
                }
                int down = Scaled(pageScroll);
                return (left + down) + " | " + (right + down) + " | " + Scaled(PageNow);
            }
        }
        internal bool LegacyStandInPage { get { return !Hidden(legacyStand) && PageArea.Contains(legacyStand.Bounds); } }

        internal string WanderShown { get { return wanderName.Text; } }

        internal string JobsStatus { get { return (cursor.Checked ? "cursor" : "-") + " | " + security.Text; } }

        internal string BlackwallStatus { get { return security.Text + " | " + blackwallNote.Text; } }

        internal string SettingsStatus { get { return languages.Text + " | " + volumeName.Text + " | " + soundsName.Text + " | " + wanderName.Text + " | " + sleepName.Text + " | " + (dance.Checked ? "dance" : "-") + " | " + (intro.Checked ? "intro" : "-") + " | " + repliesName.Text + " | " + recallName.Text + " | " + bubbleName.Text; } }

        internal void ShowSettings(bool on)
        {
            DismissHint();
            if (!on) CancelKeys();
            if (on && modded) ShowMods(false);
            if (on) setuped = false;
            ScrollPage(0);
            paged = on;
            if (on) SyncModOptions();
            Retitle();
            Place();
            ReachMain();
            foreach (KeyValuePair<Control, int> entry in pageLeft) Reachable(entry.Key, on && ShowsInGroup(entry.Key));
            Reachable(modsKey, true);
            if (Hidden(ActiveControl)) more.Focus();
            if (on) Sync();
            wheel = 0;
            CloseGaps();
            Arrange(expanded);
            // Either page kept on its screen, since the taller Settings page or a short screen's main page can hang off
            // the bottom. One not shown yet still has its Settings page placed, so a wheel turn aims at the right spot.
            if (Visible) KeepOnScreen();
            else { Rectangle area = Screen.FromControl(this).WorkingArea; if (on) Location = KeptIn(Bounds, area); }
            if (on) PictureOpened(); else pictureForget.Start();
        }

        // Each page's controls where they belong and the other page's far off to the right, with her title bar's buttons at
        // the right end of whichever page shows.
        private void Place()
        {
            bool main = !paged && !modded && !setuped;
            // TOOLS going off: a glide or swipe on its tiles ends first, so none is left on the page that shows.
            if (!main || petShown) SwipeEnd();
            // Another page puts Tamagotchi mode away and her back on the desktop.
            if (petShown && !main) { petShown = false; neonApp.PetDock(false); if (petWell != null) petWell.Take(null); }
            foreach (KeyValuePair<Control, int> entry in mainLeft)
                entry.Key.Left = neonPart.Contains(entry.Key) ? Scaled(entry.Value) + (main ? 0 : Far) : Scaled(entry.Value + (voicePart.Contains(entry.Key) ? Column : 0)) + (setuped ? 0 : Far);
            foreach (KeyValuePair<Control, int> entry in setupLeft) entry.Key.Left = Scaled(entry.Value) + (setuped ? 0 : Far);
            foreach (KeyValuePair<Control, int> entry in toolLeft) entry.Key.Left = Scaled(entry.Value) + (main && !petShown ? 0 : Far);
            foreach (KeyValuePair<Control, int> entry in petLeft) entry.Key.Left = Scaled(entry.Value) + (main && petShown ? 0 : Far);
            PlaceRingStrip(main);
            foreach (KeyValuePair<Control, int> entry in pageLeft) entry.Key.Left = Scaled(GroupsOn ? GroupLeft(entry.Key, entry.Value) : entry.Value) + (paged && ShowsInGroup(entry.Key) ? 0 : Far);
            if (GroupsOn) PlaceGroups();
            foreach (KeyValuePair<Control, int> entry in modLeft) entry.Key.Left = Scaled(entry.Value) + (modded ? 0 : Far);
            PlaceModRows();
            // The bar never changes on the front page: MAINFRAME, Settings, Mods, minimise, close. Settings and SETUP: Back, then
            // Settings, Brain and Mods together, the page shown lit, then (on Settings) the search and the lock. The Mods page:
            // Back. Minimise and close end every page's bar.
            int edge = modded || main ? 0 : Column;
            bool pageKeys = paged || setuped;
            // The title's page keys are one width, 4 apart, on every page.
            more.Left = Scaled(152);
            more.Width = Scaled(62);
            // Off its pages it is hidden, not only moved aside, so it never sits on the Mods page's own keys out there.
            settingsPageKey.Left = Scaled(218) + (pageKeys ? 0 : Far);
            settingsPageKey.Visible = pageKeys;
            advancedKey.Left = Scaled(284) + (pageKeys ? 0 : Far);
            modsKey.Left = Scaled(pageKeys ? 350 : 218) + (modded ? Far : 0);
            Reachable(advancedKey, pageKeys);
            Reachable(settingsPageKey, pageKeys);
            // How to ends on the column's edge at every scale: its left and width rounded apart could put it a px past.
            mixHow.Width = Scaled(356) - Scaled(280);
            // Minimise, close and the lock end inside the title plate's face, clear of its bevelled right end.
            minimize.Left = Scaled(284 + edge);
            lockKey.Left = Scaled(254 + edge);
            lockKey.Visible = paged;
            PlaceSearch();
            close.Left = Scaled(314 + edge);
            Repaint();
        }

        // Every row where its panel stacks it: up over Free voice in games' row when it's gone, or where it was built.
        private void CloseGaps() { Unscrolled(CloseGapsNow); }

        private void CloseGapsNow()
        {
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                if (!built.ContainsKey(entry.Key) || dropped.Contains(entry.Key)) continue;
                if (GroupsOn && !groupTops.ContainsKey(entry.Key)) continue;
                entry.Key.Top = PlacedTop(entry.Key);
            }
        }

        // A header or settings control moves with the page, and Tab landing on it scrolls it into view.
        private void Scrolls(Control control)
        {
            scrolled.Add(control);
            WatchForPicture(control);
            control.Enter += delegate { Reveal(control); };
        }

        // Scrolls just far enough to show all of a control Tab reached. A click leaves the page where it is.
        private void Reveal(Control control)
        {
            if (!paged || pageView >= ScrollNow || Control.MouseButtons != MouseButtons.None) return;
            EndSlide();
            float s = Unit();
            int edge = Scaled(8), top = Scaled(TitleTall + 8);
            // Under her title bar, which stays put, and on Settings reaches lower to hold Advanced Settings: a row just under
            // 56 sat behind that band, hidden, with its tip the Advanced key's. Near the top it goes all the way up.
            if (titleBand.Visible) top = Math.Max(top, titleBand.Bottom + edge);
            int up = pageScroll - (int)Math.Ceiling((top - control.Top) / s);
            if (control.Top < top) ScrollPage(up < 2 * ScrollRow ? 0 : up);
            else
            {
                int foot = edge + (bottomRim.Visible ? bottomRim.Height : 0);
                if (control.Bottom > ClientSize.Height - foot) ScrollPage(pageScroll + (int)Math.Ceiling((control.Bottom - ClientSize.Height + foot) / s));
            }
        }

        // Her title band over the page, and her title's keys over it.
        private void TitleToFront()
        {
            titleBand.BringToFront();
            foreach (Control control in titleRow) control.BringToFront();
            if (PicksPinned) foreach (Group group in pickGroups) group.Pick.BringToFront();
            if (bottomRim.Visible) bottomRim.BringToFront();
            if (searchList != null && searchList.Visible) searchList.BringToFront();
        }

        // Moves the page up by `to` px under her title bar, as far as the page runs past the screen. Off Settings it's always 0.
        private void ScrollPage(int to)
        {
            glide.Stop();
            EndSlide();
            MovePage(to);
        }

        [DllImport("user32.dll")] private static extern IntPtr BeginDeferWindowPos(int count);
        [DllImport("user32.dll")] private static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] private static extern bool EndDeferWindowPos(IntPtr batch);

        private void MovePage(int to)
        {
            DismissHint();
            int next = paged ? Math.Max(0, Math.Min(ScrollNow - pageView, to)) : 0;
            if (next == pageScroll) return;
            MoveControls(next);
            pictureQuiet = true;
            Invalidate(true);
            pictureQuiet = false;
            Update();
        }

        private void MoveControls(int next)
        {
            if (pageScroll == 0) foreach (Control control in scrolled) tops[control] = control.Top;
            pageScroll = next;
            // The band only covers something once the page has moved under it; at the top it stays out of pictures.
            titleBand.Visible = paged && next > 0;
            int shift = Scaled(next);
            pictureQuiet = true;
            // Every control moves at once, in one batch Windows applies together, and the page paints once after.
            // Moving them one by one sent Windows a few hundred moves for every turn of the wheel.
            SuspendLayout();
            try
            {
                List<Control> batched = scrolled.FindAll(control => control.IsHandleCreated && control.Parent == this);
                IntPtr batch = batched.Count > 0 ? BeginDeferWindowPos(batched.Count) : IntPtr.Zero;
                foreach (Control control in batched)
                {
                    if (batch == IntPtr.Zero) break;
                    batch = DeferWindowPos(batch, control.Handle, IntPtr.Zero, control.Left, tops[control] - Shift(control, shift), 0, 0, 0x0001 | 0x0004 | 0x0008 | 0x0010);
                }
                bool moved = batch != IntPtr.Zero && EndDeferWindowPos(batch);
                foreach (Control control in scrolled) if (!moved || !batched.Contains(control)) control.Top = tops[control] - Shift(control, shift);
            }
            finally { ResumeLayout(false); pictureQuiet = false; }
        }

        private void Glide()
        {
            if (IsDisposed || !paged) { glide.Stop(); EndSlide(); return; }
            if (sliding) { slideCover.Invalidate(); return; }
            double t = Math.Min(1, glideClock.Elapsed.TotalMilliseconds / GlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            MovePage((int)Math.Round(glideFrom + (glideTo - glideFrom) * eased));
            if (t >= 1) glide.Stop();
        }

        private void Heartbeat()
        {
            if (IsDisposed || support == null) { heartbeat.Stop(); return; }
            if (menuRemote != null && menuRemote.Code && brainNote.Text.StartsWith("DesktopNeon code: ", StringComparison.Ordinal) && brainNote.Text != menuRemote.CodeNote)
            {
                brainNote.Text = menuRemote.CodeNote;
                Arrange(expanded);
            }
            float swell = 1, beat = 0;
            bool seen = neonApp.Moves && WindowState != FormWindowState.Minimized && !Hidden(support);
            // 120 a second through the beat while it can be seen; through the rest (the last 78% of each beat) it waits for
            // the next one, and four a second while it can't be seen. Ticking at 120 through the rest woke the clock for nothing.
            double into = beatClock.Elapsed.TotalMilliseconds % BeatMs / BeatMs;
            int pace = !seen ? 250 : into < BeatMoves ? Clock.PanelMs : Math.Max(Clock.PanelMs, (int)((1 - into) * BeatMs));
            if (heartbeat.Interval != pace) heartbeat.Interval = pace;
            if (seen) Pulse(beatClock.Elapsed.TotalMilliseconds, out swell, out beat);
            if (swell == support.Swell && beat == support.Beat) return;
            support.Swell = swell;
            support.Beat = beat;
            support.Invalidate();
        }

        // Where Support is in its beat: two quick swells of the heart, the rim lit across both, then rest.
        private static void Pulse(double ms, out float swell, out float beat)
        {
            double t = ms % BeatMs / BeatMs;
            swell = (float)Between(t, new[] { 0, .04, .08, .12, .16 }, new[] { 1, 1.22, 1, 1.12, 1 });
            beat = (float)Between(t, new[] { 0, .05, .13, .22 }, new[] { 0, 1, 1, 0.0 });
        }

        private static double Between(double t, double[] at, double[] value)
        {
            for (int i = 1; i < at.Length; i++) if (t < at[i]) return value[i - 1] + (value[i] - value[i - 1]) * (t - at[i - 1]) / (at[i] - at[i - 1]);
            return value[value.Length - 1];
        }

        // Ends a glide where it was headed, for checks that read where the page is.
        internal void Settle()
        {
            bool gliding = glide.Enabled;
            glide.Stop();
            if (sliding)
            {
                if (gliding) slideAt = glideTo;
                EndSlide();
            }
            else if (gliding) MovePage(glideTo);
        }

#if CHECKS
        internal void CheckWheelStaysHere(List<string> checks)
        {
            FormWindowState wasState = WindowState;
            bool wasPaged = paged;
            int wasScroll = pageScroll;
            Restore();
            ShowSettings(true);
            Settle();
            Control moving = scrolled.Find(control => control.IsHandleCreated && control.Parent == this && control.Visible);
            if (moving == null) throw new Exception("Settings had nothing to scroll.");
            int moves = 0, gone = 0;
            EventHandler watch = delegate { moves++; if (!Neon.ShownToWindows(this)) gone++; };
            moving.LocationChanged += watch;
            try
            {
                MovePage(ScrollRow);
                MovePage(0);
            }
            finally { moving.LocationChanged -= watch; }
            ShowSettings(wasPaged);
            ScrollPage(wasScroll);
            WindowState = wasState;
            if (moves == 0) throw new Exception("Scrolling Settings did not move its controls.");
            if (gone > 0) throw new Exception("Scrolling Settings hid the Mainframe from Windows for " + gone + " of " + moves + " moves, so a wheel turn could reach the window behind it.");
            checks.Add("PASS Mainframe wheel: Windows still sees the Mainframe while its Settings page scrolls, so a wheel turn can't fall through to the window behind it");
        }
#endif

        // How long one frame of scrolling takes here, painting included, in ms. It leaves the page where it was.
        internal double FrameCost()
        {
            Settle();
            int start = pageScroll;
            int step = start + ScrollRow <= ScrollNow - pageView ? ScrollRow : -ScrollRow;
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 1; frame <= 20; frame++) MovePage(frame % 2 == 1 ? start + step : start);
            return took.Elapsed.TotalMilliseconds / 20;
        }

        // How much of the settings page the screen's working area has room for, before scaling.
        private int Fit()
        {
            int room = ShortScreen > 0 ? ShortScreen : (int)(Screen.FromControl(this).WorkingArea.Height / Unit());
            return Math.Max(4 * ScrollRow, Math.Min(Math.Min(MostView, PageNow), room));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            ScrollWheel(e.Delta);
        }

        private void ScrollWheel(int delta)
        {
            DismissHint();
            if (!paged || pageView >= ScrollNow) return;
            // A notch is a row, and a touchpad's small turns move the page by as much as they turn, so it follows the finger.
            wheel += delta * ScrollRow;
            int by = wheel / 120;
            wheel -= by * 120;
            if (by == 0) return;
            int from = glide.Enabled ? glideTo : ShownScroll;
            int to = Math.Max(0, Math.Min(ScrollNow - pageView, from - by));
            bool turned = sliding && glide.Enabled && (to - from) * (glideTo - slideExact) < 0;
            if (turned)
            {
                from = (int)Math.Round(slideExact);
                to = Math.Max(0, Math.Min(ScrollNow - pageView, from - by));
                slideMiddle = slideExact;
            }
            if (to == from) return;
            slideHold.Stop();
            bool wasMoving = sliding && glide.Enabled;
            if (BeginSlide()) StartFramePump();
            PaceSlide(delta, turned);
            glideFrom = pageScroll;
            glideTo = to;
            if (!wasMoving) glideClock.Restart();
            glide.Start();
            Glide();
        }

        private void Reachable(Control control, bool on)
        {
            if (!stops.ContainsKey(control)) stops[control] = control.TabStop;
            control.TabStop = on && stops[control];
            foreach (Control child in control.Controls) Reachable(child, on);
        }

        private bool Hidden(Control control)
        {
            for (Control top = control; top != null && top != this; top = top.Parent)
                if (OffPage(top)) return true;
            return false;
        }

        // Whether a control is on a page that isn't showing.
        private bool OffPage(Control control)
        {
            bool main = !paged && !modded && !setuped;
            foreach (KeyValuePair<Control, int> entry in mainLeft) if (entry.Key == control) return neonPart.Contains(control) ? !main : !setuped;
            foreach (KeyValuePair<Control, int> entry in pageLeft) if (entry.Key == control) return !paged || !ShowsInGroup(control);
            foreach (KeyValuePair<Control, int> entry in modLeft) if (entry.Key == control) return !modded;
            foreach (KeyValuePair<Control, int> entry in setupLeft) if (entry.Key == control) return !setuped || !control.Visible;
            foreach (KeyValuePair<Control, int> entry in toolLeft) if (entry.Key == control) return !main || petShown || !control.Visible;
            foreach (KeyValuePair<Control, int> entry in petLeft) if (entry.Key == control) return !main || !petShown || !control.Visible;
            return false;
        }

        // Tab reaches only what the page showing holds.
        private void ReachMain()
        {
            bool main = !paged && !modded && !setuped;
            foreach (KeyValuePair<Control, int> entry in mainLeft) Reachable(entry.Key, neonPart.Contains(entry.Key) ? main : setuped);
            foreach (KeyValuePair<Control, int> entry in setupLeft) Reachable(entry.Key, setuped && entry.Key.Visible);
            foreach (KeyValuePair<Control, int> entry in toolLeft) Reachable(entry.Key, main && !petShown && entry.Key.Visible);
            foreach (KeyValuePair<Control, int> entry in petLeft) Reachable(entry.Key, main && petShown && entry.Key.Visible);
        }

        // The title bar's keys named for the page showing.
        private void Retitle()
        {
            advancedKey.Text = "Brain";
            advancedKey.Picked = setuped;
            advancedKey.AccessibleName = setuped ? "Brain, shown" : "Brain: her brain, its fallback, the conversation brain and her voice";
            settingsPageKey.Picked = paged;
            settingsPageKey.AccessibleName = paged ? "Settings, shown" : "Settings";
            settingsPageKey.Invalidate();
            more.Text = paged || modded || setuped ? "Back" : "Settings";
            more.AccessibleName = setuped ? "Back to Settings" : paged || modded ? "Back to the main page" : "Settings";
            advancedKey.Invalidate();
            more.Invalidate();
        }

        // SETUP shows, or the main page comes back.
        internal void ShowSetupPage(bool on)
        {
            DismissHint();
            if (on && paged) ShowSettings(false);
            if (on && modded) ShowMods(false);
            setuped = on;
            Retitle();
            Place();
            ReachMain();
            if (Hidden(ActiveControl)) more.Focus();
            if (on) { Sync(); StartPulse(); }
            Arrange(expanded);
            if (Visible) KeepOnScreen();
        }

        internal bool SetupShown { get { return setuped; } }

        internal string TabWalk()
        {
            Control from = more;
            int reached = 0;
            for (int i = 0; i < 80; i++)
            {
                if (!SelectNextControl(from, true, true, true, true)) break;
                Control at = ActiveControl;
                if (at == null || at == from || at == more) break;
                if (Hidden(at)) return "Tab reached a hidden " + (at.AccessibleName ?? at.Text);
                reached++;
                from = at;
            }
            more.Focus();
            return reached == 0 ? "Tab reached nothing" : null;
        }

        private T Lower<T>(T control) where T : Control
        {
            lower.Add(new KeyValuePair<Control, int>(control, control.Top));
            return control;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams value = base.CreateParams;
                value.Style = (value.Style | 0x00020000 | 0x00080000) & ~0x00010000;
                // Windows paints the page and every control together, so scrolling never shows them half moved.
                value.ExStyle |= 0x02000000;
                return value;
            }
        }

        private int wndDepth;
        private string outerMessage;

        protected override void WndProc(ref Message message)
        {
            // The message a nested restore started from, for RestoredBy in smoke runs.
            if (wndDepth == 0 && SmokeRun.Worker) outerMessage = "0x" + message.Msg.ToString("X4") + " " + message.WParam.ToInt64().ToString("X") + (Native.InSendMessage() ? " sent" : " posted");
            wndDepth++;
            long began = windowMoving ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            try { HandleMessage(ref message); }
            finally
            {
                wndDepth--;
                if (began != 0) DragMessage(message.Msg, System.Diagnostics.Stopwatch.GetTimestamp() - began);
            }
        }

        // A drag moves no faster than its screen. DWM keeps it in step while healthy; a slow DWM answer hands the drag to
        // the screen clock, so the window thread never waits several frames, and DWM gets it back once it keeps up.
        private Point grabbed;
        private readonly FramePace moveFrames = new FramePace();
        internal Func<Point> MouseAt = delegate { return Cursor.Position; };

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MoveBox { public int Left, Top, Right, Bottom; }

        // Whether the left mouse button is down; the checks' drags stand in for it.
        internal static Func<bool> LeftHeld = delegate { return (MouseButtons & MouseButtons.Left) != 0; };

        internal enum DragPacing { Compositor, Clock, Held }

        // Drags and page glides use the compositor while it keeps up with the refresh clock.
        internal sealed class FramePace : IDisposable
        {
            private long period, next;
            private Rectangle screen;
            private Point last;
            private bool began, compositor, used;
            private Func<long> ticks = System.Diagnostics.Stopwatch.GetTimestamp;
            private Func<int> flush;
            private static readonly FrameWait desktop = new FrameWait(Flush);
            private Action<long> doze;
            private Func<Point, long> periodAt = PeriodAt;
            private Func<long> composed = Composed;
            // Clock steps since the compositor was last looked at, and its frame count and time then.
            private int clockSteps, retryGap = 30;
            private long composedFrom, composedAt;
            private bool handedBack, timerFailed;
            private IntPtr timer;

            // A stalled DwmFlush cannot be cancelled. Let one worker finish it while every window uses clock pacing.
            private sealed class FrameWait
            {
                private readonly Func<int> flushFrame;
                private readonly object gate = new object();
                private System.Threading.Tasks.Task<int> pending;

                internal FrameWait(Func<int> flushFrame) { this.flushFrame = flushFrame; }

                internal int TryFrame(int budgetMs)
                {
                    System.Threading.Tasks.Task<int> request;
                    lock (gate)
                    {
                        if (pending != null && !pending.IsCompleted) return -1;
                        pending = request = System.Threading.Tasks.Task.Run(flushFrame);
                    }
                    return request.Wait(budgetMs) ? request.Result : -1;
                }
            }

            internal FramePace()
            {
                doze = Doze;
                flush = delegate { return desktop.TryFrame((int)Math.Ceiling(Milliseconds * 1.5)); };
            }

            internal double Milliseconds { get { return period * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }

            // Beats this movement paced by the clock, for the slide's line.
            internal int ClockBeats { get; private set; }

            internal void Begin(Point at)
            {
                period = periodAt(at);
                screen = Screen.FromPoint(at).Bounds;
                next = 0;
                last = Point.Empty;
                began = compositor = true;
                used = false;
                clockSteps = ClockBeats = 0;
                retryGap = 30;
                handedBack = false;
            }

            // The newest mouse place when a beat is due; extra moves inside a clock beat keep the last box.
            internal Point Move(Func<Point> mouse, Point grabbedAt, out long waited, out DragPacing pacing)
            {
                if (!began) Begin(mouse());
                used = true;
                waited = 0;
                if (compositor)
                {
                    long from = ticks();
                    int answer = flush();
                    long now = ticks();
                    waited = Math.Max(0, now - from);
                    if (Slow(answer, waited)) ToClock(now);
                    pacing = DragPacing.Compositor;
                }
                else
                {
                    long clock = ticks();
                    if (clock < next)
                    {
                        pacing = DragPacing.Held;
                        return last;
                    }
                    Advance(clock);
                    pacing = DragPacing.Clock;
                    Retry(clock);
                }

                // A frame wait can span several mouse reports. Read the pointer when the window can actually move.
                Point at = mouse();
                RefreshPeriod(at);
                last = new Point(at.X - grabbedAt.X, at.Y - grabbedAt.Y);
                return last;
            }

            // A held clock-paced move can be short of the pointer when the button comes up; the final place never is.
            internal bool Finish(Point at, Point grabbedAt, out Point put)
            {
                put = new Point(at.X - grabbedAt.X, at.Y - grabbedAt.Y);
                bool moved = used;
                began = used = handedBack = false;
                retryGap = 30;
                return moved;
            }

            // The page glide has its own thread, so its clock fallback may sleep without holding any window.
            internal void Wait(Point at)
            {
                if (!began) Begin(at);
                RefreshPeriod(at);
                if (compositor)
                {
                    long from = ticks();
                    int answer = flush();
                    long now = ticks(), waited = Math.Max(0, now - from);
                    if (Slow(answer, waited)) ToClock(now);
                    return;
                }
                while (true)
                {
                    long left = next - ticks();
                    if (left <= 0) break;
                    doze(left);
                }
                long beat = ticks();
                Advance(beat);
                ClockBeats++;
                Retry(beat);
            }

            // A compositor answer too late for its beat; the first one after a handback that is late again doubles the gap.
            private bool Slow(int answer, long waited)
            {
                bool slow = answer != 0 || waited > period + period / 2;
                if (handedBack && slow) retryGap = Math.Min(240, retryGap * 2);
                handedBack = false;
                return slow;
            }

            private void ToClock(long now)
            {
                compositor = false;
                next = now + period;
                clockSteps = 0;
                composedFrom = composed();
                composedAt = now;
            }

            // Every retry gap of clock steps the compositor's own count is read, never waited on: frames for most refreshes
            // since means it keeps up again, and the next step is its.
            private void Retry(long now)
            {
                if (++clockSteps < retryGap) return;
                long frames = composed();
                double beats = (double)(now - composedAt) / period;
                if (frames >= 0 && composedFrom >= 0 && beats > 0 && frames - composedFrom >= beats * 0.8) compositor = handedBack = true;
                clockSteps = 0;
                composedFrom = frames;
                composedAt = now;
            }

            // The pump's wait to its beat, on a high-resolution timer: its own thread, never a window's.
            private void Doze(long left)
            {
                long hundreds = Math.Max(1, left * 10000000L / System.Diagnostics.Stopwatch.Frequency);
                if (timer == IntPtr.Zero && !timerFailed)
                {
                    try { timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0x2, 0x1F0003); } catch (EntryPointNotFoundException) { }
                    timerFailed = timer == IntPtr.Zero;
                }
                long due = -hundreds;
                if (timer != IntPtr.Zero && SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false) && WaitForSingleObject(timer, 100) != 0xFFFFFFFF) return;
                System.Threading.Thread.Sleep((int)Math.Max(1, Math.Ceiling(hundreds / 10000.0)));
            }

            public void Dispose()
            {
                if (timer != IntPtr.Zero) CloseHandle(timer);
                timer = IntPtr.Zero;
            }

            // Frames the compositor has put together so far, or -1.
            private static long Composed()
            {
                try
                {
                    Timing timing = new Timing { Size = Marshal.SizeOf(typeof(Timing)) };
                    return DwmGetCompositionTimingInfo(IntPtr.Zero, ref timing) == 0 ? (long)timing.Frame : -1;
                }
                catch (DllNotFoundException) { return -1; }
                catch (EntryPointNotFoundException) { return -1; }
            }

            private void Advance(long now)
            {
                if (next <= 0) next = now + period;
                else
                {
                    next += period;
                    if (next <= now) next += ((now - next) / period + 1) * period;
                }
            }

            private void RefreshPeriod(Point at)
            {
                if (screen.Contains(at)) return;
                screen = Screen.FromPoint(at).Bounds;
                period = periodAt(at);
            }

            private static int Flush()
            {
                try { return DwmFlush(); }
                catch (DllNotFoundException) { return -1; }
                catch (EntryPointNotFoundException) { return -1; }
            }

            private static long PeriodAt(Point at)
            {
                Screen display = Screen.FromPoint(at);
                Mode mode = new Mode { Size = (short)Marshal.SizeOf(typeof(Mode)) };
                double hz = EnumDisplaySettings(display.DeviceName, -1, ref mode) && mode.Frequency > 1 ? mode.Frequency : 60;
                return Math.Max(System.Diagnostics.Stopwatch.Frequency / 1000, (long)Math.Round(System.Diagnostics.Stopwatch.Frequency / hz));
            }

            [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumDisplaySettings(string device, int which, ref Mode mode);
            [DllImport("dwmapi.dll")] private static extern int DwmGetCompositionTimingInfo(IntPtr window, ref Timing timing);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);
            [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr routine, IntPtr argument, [MarshalAs(UnmanagedType.Bool)] bool resume);
            [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
            [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);

#pragma warning disable 649
            // DWM_TIMING_INFO: packed, read only as far as its frame count, but the whole of it is asked for.
            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private struct Timing
            {
                internal int Size;
                internal uint RefreshNum, RefreshDen;
                internal ulong RefreshPeriod;
                internal uint ComposeNum, ComposeDen;
                internal ulong VBlank, Refreshes;
                internal uint DxRefresh;
                internal ulong Composed, Frame;
                internal uint DxPresent;
                internal ulong RefreshFrame, FrameSubmitted;
                internal uint DxPresentSubmitted;
                internal ulong FrameConfirmed;
                internal uint DxPresentConfirmed;
                internal ulong RefreshConfirmed;
                internal uint DxRefreshConfirmed;
                internal ulong FramesLate;
                internal uint FramesOutstanding;
                internal ulong FrameDisplayed, QpcFrameDisplayed, RefreshFrameDisplayed, FrameComplete, QpcFrameComplete, FramePending, QpcFramePending;
                internal ulong FramesDisplayed, FramesComplete, FramesPending, FramesAvailable, FramesDropped, FramesMissed;
                internal ulong RefreshNextDisplayed, RefreshNextPresented, RefreshesDisplayed, RefreshesPresented, RefreshStarted;
                internal ulong PixelsReceived, PixelsDrawn, BuffersEmpty;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct Mode
            {
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Device;
                internal short SpecVersion, DriverVersion, Size, DriverExtra;
                internal int Fields, X, Y, Orientation, FixedOutput;
                internal short Color, Duplex, YResolution, TrueType, Collate;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Form;
                internal short LogPixels;
                internal int Bits, Wide, High, Flags, Frequency, IcmMethod, IcmIntent, Media, Dither, Reserved1, Reserved2, PanningWide, PanningHigh;
            }
#pragma warning restore 649

#if CHECKS
            // A two-frame compositor answer changes this pacer to the clock. One move inside that beat is held, the next
            // beat takes the newest place, and the page pump stays on the clock until a retry is due.
            internal string FallbackCheck()
            {
                Func<long> ticksWas = ticks;
                Func<int> flushWas = flush;
                Action<long> dozeWas = doze;
                Func<Point, long> periodWas = periodAt;
                long now = 1000000, testPeriod = Math.Max(1000, System.Diagnostics.Stopwatch.Frequency / 100);
                int flushed = 0, slept = 0;
                try
                {
                    ticks = delegate { return now; };
                    periodAt = delegate { return testPeriod; };
                    Point pointer = new Point(110, 110);
                    Func<Point> mouse = delegate { return pointer; };
                    flush = delegate { flushed++; now += testPeriod * 2; pointer = new Point(130, 120); return 0; };
                    doze = delegate(long left) { slept++; now += Math.Max(1, left); };
                    Point grip = new Point(10, 10), firstAt = new Point(110, 110), secondAt = new Point(150, 130), thirdAt = new Point(180, 150), lastAt = new Point(210, 170);
                    Begin(firstAt);
                    long waited;
                    DragPacing firstWay, heldWay, clockWay;
                    Point first = Move(mouse, grip, out waited, out firstWay);
                    if (first != new Point(120, 110)) return "the drag used a stale pointer after waiting two frames: " + first;
                    now += testPeriod / 2;
                    pointer = secondAt;
                    Point held = Move(mouse, grip, out waited, out heldWay);
                    now += testPeriod / 2;
                    pointer = thirdAt;
                    Point clocked = Move(mouse, grip, out waited, out clockWay);
                    if (flushed != 1 || firstWay != DragPacing.Compositor || heldWay != DragPacing.Held || clockWay != DragPacing.Clock)
                        return "the slow compositor used " + flushed + " waits and paced " + firstWay + ", " + heldWay + ", " + clockWay;
                    if (held != first || clocked != new Point(170, 140))
                        return "the clock fallback put its moves at " + first + ", " + held + ", " + clocked;
                    now += testPeriod / 2;
                    pointer = lastAt;
                    Move(mouse, grip, out waited, out heldWay);
                    Point finished = Point.Empty;
                    if (heldWay != DragPacing.Held || !Finish(lastAt, grip, out finished) || finished != new Point(200, 160) || slept != 0)
                        return "the clock fallback finished at " + finished + " after " + heldWay + " with " + slept + " sleeps";
                    Begin(firstAt);
                    Wait(firstAt);
                    Wait(firstAt);
                    if (flushed != 2 || slept == 0) return "the page pump used " + flushed + " compositor waits and " + slept + " clock waits";
                    return null;
                }
                finally
                {
                    ticks = ticksWas;
                    flush = flushWas;
                    doze = dozeWas;
                    periodAt = periodWas;
                    began = used = false;
                }
            }

            // Retry the compositor after 30 ticks. Repeated delays double the interval up to 240 ticks.
            internal string RetryCheck()
            {
                Func<long> ticksWas = ticks;
                Func<int> flushWas = flush;
                Action<long> dozeWas = doze;
                Func<Point, long> periodWas = periodAt;
                Func<long> composedWas = composed;
                long now = 1000000, testPeriod = Math.Max(1000, System.Diagnostics.Stopwatch.Frequency / 100), frames = 0;
                int flushed = 0, slept = 0, perBeat = 0;
                try
                {
                    ticks = delegate { return now; };
                    periodAt = delegate { return testPeriod; };
                    composed = delegate { return frames; };
                    doze = delegate(long left) { slept++; now += left; };
                    flush = delegate { flushed++; now += testPeriod * 4; return 0; };
                    Point grip = new Point(10, 10), at = new Point(100, 100);
                    Func<Point> mouse = delegate { return at; };
                    long waited;
                    DragPacing way;
                    Begin(at);
                    Move(mouse, grip, out waited, out way);
                    Func<int, int> beats = delegate(int count)
                    {
                        int clocked = 0;
                        for (int i = 0; i < count; i++) { now += testPeriod; frames += perBeat; Move(mouse, grip, out waited, out way); if (way == DragPacing.Clock) clocked++; }
                        return clocked;
                    };
                    perBeat = 0;
                    if (beats(30) != 30 || flushed != 1) return "a compositor still behind took the pace back after 30 clock steps (" + flushed + " waits)";
                    perBeat = 1;
                    beats(30);
                    flush = delegate { flushed++; now += testPeriod / 2; return 0; };
                    now += testPeriod;
                    Move(mouse, grip, out waited, out way);
                    if (way != DragPacing.Compositor || flushed != 2) return "a compositor keeping up again didn't get the pace back after 30 clock steps (" + way + ", " + flushed + " waits)";
                    for (int i = 0; i < 10; i++) { now += testPeriod; Move(mouse, grip, out waited, out way); if (way != DragPacing.Compositor) return "a compositor keeping to its refresh lost the pace at step " + i; }
                    Func<int> slow = delegate { flushed++; now += testPeriod * 4; return 0; };
                    Func<int, string> handback = delegate(int gap)
                    {
                        int before = flushed;
                        beats(gap - 1);
                        if (flushed != before) return "the compositor was tried again before " + gap + " clock steps";
                        beats(1);
                        now += testPeriod;
                        Move(mouse, grip, out waited, out way);
                        return flushed == before + 1 ? null : "the compositor wasn't tried again after " + gap + " clock steps";
                    };
                    flush = slow;
                    now += testPeriod;
                    Move(mouse, grip, out waited, out way);
                    foreach (int gap in new int[] { 30, 60, 120, 240, 240 })
                    {
                        string fault = handback(gap);
                        if (fault != null) return fault;
                    }
                    Point put;
                    Finish(at, grip, out put);
                    Begin(at);
                    if (retryGap != 30) return "a new movement kept a retry gap of " + retryGap + " clock steps";
                    Move(mouse, grip, out waited, out way);
                    string again = handback(30);
                    if (again != null) return "after a new movement " + again;
                    if (slept != 0) return "a window's drag slept " + slept + " times";
                    return null;
                }
                finally
                {
                    ticks = ticksWas;
                    flush = flushWas;
                    doze = dozeWas;
                    periodAt = periodWas;
                    composed = composedWas;
                    began = used = handedBack = false;
                    retryGap = 30;
                }
            }

            // One compositor call stays blocked past its deadline. The next drag must not queue another behind it.
            internal static string FrameWaitCheck()
            {
                int calls = 0;
                using (var release = new System.Threading.ManualResetEventSlim(false))
                {
                    FrameWait standIn = new FrameWait(delegate
                    {
                        System.Threading.Interlocked.Increment(ref calls);
                        return release.Wait(2000) ? 0 : -1;
                    });
                    try
                    {
                        var elapsed = System.Diagnostics.Stopwatch.StartNew();
                        if (standIn.TryFrame(20) != -1 || standIn.TryFrame(20) != -1 || elapsed.ElapsedMilliseconds >= 500)
                            return "a blocked frame held the drag for " + elapsed.ElapsedMilliseconds + " ms";
                    }
                    finally { release.Set(); }
                    var recovery = System.Diagnostics.Stopwatch.StartNew();
                    while (standIn.TryFrame(100) != 0)
                    {
                        if (recovery.ElapsedMilliseconds > 2000) return "the compositor stayed unavailable after release";
                        System.Threading.Thread.Sleep(1);
                    }
                    return calls == 2 ? null : "a stalled compositor queued extra waits: " + calls;
                }
            }

            // The pump's real wait: 30 clock beats on a thread of their own keep to the screen's refresh through the
            // high-resolution timer.
            internal static string DozeCheck()
            {
                string fault = null;
                System.Threading.Thread beats = new System.Threading.Thread(delegate()
                {
                    using (FramePace pace = new FramePace())
                    {
                        Point at = Screen.PrimaryScreen.Bounds.Location;
                        pace.Begin(at);
                        long from = pace.ticks();
                        pace.ToClock(from);
                        for (int i = 0; i < 30; i++) pace.Wait(at);
                        double ratio = (double)(pace.ticks() - from) / (pace.period * 30);
                        if (pace.timerFailed || pace.timer == IntPtr.Zero) fault = "the pump's high-resolution timer wasn't made, its beats slept";
                        else if (pace.ClockBeats != 30) fault = "30 waits gave " + pace.ClockBeats + " clock beats";
                        else if (ratio < 0.8 || ratio > 1.25) fault = "30 dozed beats took " + ratio.ToString("0.00") + " of the refresh (" + pace.Milliseconds.ToString("0.0") + " ms)";
                    }
                });
                beats.IsBackground = true;
                beats.Name = "Doze check";
                beats.Start();
                if (!beats.Join(5000)) return "30 dozed beats were still waiting after 5 seconds";
                return fault;
            }
#endif
        }

        // WM_MOVING: the box Windows asks for is replaced by this screen-paced drag's latest place.
        private void PaceMove(ref Message message) { Paced(ref message, MouseAt, grabbed, moveFrames); }

        // The same for any window of hers dragged by the mouse, through DragPace.
        internal static void Paced(ref Message message, Func<Point> mouse, Point grabbed, FramePace frames)
        {
            MoveBox asked = (MoveBox)System.Runtime.InteropServices.Marshal.PtrToStructure(message.LParam, typeof(MoveBox));
            long waited;
            DragPacing pacing;
            Point put = frames.Move(mouse, grabbed, out waited, out pacing);
            int left = put.X, top = put.Y;
            DragSteps.Step(waited, put, pacing);
            System.Runtime.InteropServices.Marshal.StructureToPtr(new MoveBox { Left = left, Top = top, Right = left + asked.Right - asked.Left, Bottom = top + asked.Bottom - asked.Top }, message.LParam, false);
            message.Result = new IntPtr(1);
        }

        private readonly VerticalPan pagePan = new VerticalPan();

        private void HandleMessage(ref Message message)
        {
            int panDelta;
            if ((message.Msg == 0x119 || message.Msg == 0x11a) && loaded && paged && pageView < ScrollNow
                && pagePan.Read(ref message, Unit(), out panDelta))
            {
                ScrollPage(ShownScroll + panDelta);
                return;
            }
            if (message.Msg == 0x0231) { Point at = MouseAt(); grabbed = new Point(at.X - Left, at.Y - Top); moveFrames.Begin(at); DragSteps.Begin(); }
            // Only a drag by the mouse is paced: moved by the keyboard (Alt+Space, Move) the box Windows asked for stands.
            if (message.Msg == 0x0216 && windowMoving && LeftHeld()) { PaceMove(ref message); return; }
            if (message.Msg == 0x007E || message.Msg == 0x02E0) Panels.Forget();
            if (message.Msg == 0x02E0 && loaded)
            {
                monitorDpi = (int)(message.WParam.ToInt64() & 0xFFFF);
                Size before = Size;
                Rezoom(Wanted());
                ShowFrameSize();
                // Resized while dragged onto another screen: the point held moves with it, so it stays under the mouse.
                if (windowMoving && before.Width > 0 && before.Height > 0) grabbed = new Point(grabbed.X * Width / before.Width, grabbed.Y * Height / before.Height);
                message.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
            if (message.Msg == 0x0047 && loaded && !sizing) SizeTrap.Check(this, "The Mainframe", Regrow);
            // Her ground moves her, but for the tiles' room on the front page: a press there swipes them.
            if (message.Msg == 0x0084 && message.Result == new IntPtr(1) && !SwipesAt(new Point(unchecked((short)(message.LParam.ToInt64() & 0xFFFF)), unchecked((short)((message.LParam.ToInt64() >> 16) & 0xFFFF)))))
                message.Result = new IntPtr(2);
            if (message.Msg == 0x001A && loaded) { Rezoom(Wanted()); ShowFrameSize(); }
            // A drag let go: the monitor she ended on is checked once, whatever the two-second wait said.
            if (message.Msg == 0x0231) WindowMoving(true);
            if (message.Msg == 0x0232)
            {
                Point put;
                if (moveFrames.Finish(MouseAt(), grabbed, out put) && Location != put) Location = put;
                WindowMoving(false);
            }
            if (message.Msg == 0x0232 && loaded) CheckScreen(true);
        }

        // The monitor her size was last fitted to, looked at no more than every two seconds while she moves.
        private string zoomScreen;
        private readonly System.Diagnostics.Stopwatch screenLooked = System.Diagnostics.Stopwatch.StartNew();

        protected override void OnLocationChanged(EventArgs e)
        {
            if (!windowMoving) DismissHint();
            else { DragMoves++; DragLag(); }
            base.OnLocationChanged(e);
            CheckScreen(false);
        }

        private void CheckScreen(bool now)
        {
            // Closed, it has no screen to look at: asking for one made a new handle on a disposed window and crashed her.
            if (IsDisposed || !IsHandleCreated || !loaded || sizing || (!now && screenLooked.ElapsedMilliseconds < 2000)) return;
            screenLooked.Restart();
            string screen = Screen.FromControl(this).DeviceName;
            if (screen == zoomScreen) return;
            zoomScreen = screen;
            Rezoom(Wanted());
            ShowFrameSize();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            monitorDpi = (int)Math.Round(DeviceScale() * 96);
            loaded = true;
            zoomScreen = Screen.FromControl(this).DeviceName;
            Rezoom(Wanted());
            ShowFrameSize();
            Arrange(expanded);
            if (Loading) PlaceLoading();
            // Her dropdowns' windows are made now, while nothing is waiting on them, so the first click on one does not
            // pay for making it: that first open was most of a dropdown's lag.
            BeginInvoke((MethodInvoker)delegate { neonApp.AfterIntro(WarmDropdowns); });
            // Her mods folder, watched from now, so a mod dropped into it is taken in.
            BeginInvoke((MethodInvoker)WatchMods);
        }

        private void WarmDropdowns()
        {
            if (IsDisposed) return;
            try
            {
                FillFallback();
                // Her windows and dropdowns are made when first opened, not here: each opens well under 100 ms cold
                // (SmokeDropdownOpens), and one never opened holds nothing.
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // Auto's size on the screen she's on, kept for Settings to show.
        private float autoZoom = 1f;

        // Her Mainframe at the size her settings tool just picked, as its own slider does.
        internal void ResizeSettings() { Rezoom(Wanted()); ShowFrameSize(); }

        // Never taller than the screen it is on: a picked size is held to the room too, since a cut panel is worse than
        // a smaller one. Font sizes are worked out at 96 to the inch rather than asked of a screen device, which can
        // throw.
        internal static float Points(Font one)
        {
            if (one == null) return 0;
            switch (one.Unit)
            {
                case GraphicsUnit.Point: return one.Size;
                case GraphicsUnit.Pixel: return one.Size * 72f / 96f;
                case GraphicsUnit.Inch: return one.Size * 72f;
                case GraphicsUnit.Millimeter: return one.Size * 72f / 25.4f;
                case GraphicsUnit.Document: return one.Size * 72f / 300f;
                default: return one.Size;
            }
        }

        // A caption shrunk by half points until it fits its room, 4.5 points at the least (a Store test build's longer version).
        internal static Font Narrowed(string text, int room, Font had)
        {
            if (string.IsNullOrEmpty(text) || room <= 0 || had == null) return had;
            if (TextRenderer.MeasureText(text, had).Width <= room) return had;
            for (float size = Points(had) - 0.5f; size >= 4.5f; size -= 0.5f)
            {
                Font made = Look.Mono(size, FontStyle.Regular, GraphicsUnit.Point);
                if (TextRenderer.MeasureText(text, made).Width <= room) return made;
                made.Dispose();
            }
            return Look.Mono(4.5f, FontStyle.Regular, GraphicsUnit.Point);
        }

        // The screen height Fitted works against, for a check: there is no way to ask Windows for a shorter
        // monitor, and a Mainframe that does not fit a small screen is only findable on one. Nought is the
        // real screen, which is every case but a check.
        internal static int RoomForChecks;

        // What a given screen height allows, so a check can ask without a monitor that size. Public shape of
        // the same arithmetic Fitted does.
        internal float FitsIn(int room, float want)
        {
            int was = RoomForChecks;
            try { RoomForChecks = room; return Fitted(want); }
            finally { RoomForChecks = was; }
        }

        // What her Mainframe needs at 100%, which is what the fit is measured against: the taller of SETUP and the main page.
        internal int NeedsTall { get { return Math.Max(SetupTall(expanded), NeonTall()); } }

        // SETUP's height at 100%: the taller of its two columns, BRAIN and FALLBACK or the conversation brain and VOICE.
        private int SetupTall(bool setupShown)
        {
            int hearing = hearingActions.Length == 0 ? HearingFixRow : 0, rows = 0;
            foreach (int below in fallbackTop.Values) rows = Math.Max(rows, below + 22);
            int left = 184 + (setupShown ? SetupHeight : 0) + KeyRow + ResourcesRow + RefreshRow + CustomBlock + 28 + rows + 18;
            int right = VoiceRight + VoiceHeight + (voiceFilled >= 0 ? InstallRow : 0) - Fold - hearing;
            return Math.Max(left, right);
        }

        // The main page's height at 100%: CAPRI, from the top.
        private int NeonTall()
        {
            return NeonTop + NeonBlock;
        }

        // The LIQ brains offered for conversation: Gemma 3 1B alone, the only one of the eight measured that talks near E4B.
        private static readonly string[] LiqBrains = { Companion.ConvoName };

        private Head fallbackHead;
        private Toggle gameLink;

        // The command for this install, with Factorio's learning folder, on the clipboard.
        private void CopyGameLink()
        {
            string folder = OfflineGame.LinkFolder("Factorio");
            if (folder == null) return;
            try { Clipboard.SetText(OfflineGame.LinkCommand(Application.ExecutablePath, folder)); }
            catch (System.Runtime.InteropServices.ExternalException caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // SETUP's own parts: Refresh providers across the top, FALLBACK's heading over the rows moved from Settings, and the
        // conversation brain, a small brain on this PC for talk beside an online one.
        private void BuildSetup()
        {
            int from = Controls.Count;
            refreshAll = Make("Refresh providers", 28, 58, 328, 30, delegate { RefreshProviders(); });
            refreshAll.Accent = Cyan;
            refreshAll.AccessibleName = "Refresh providers: looks again for her brains, on this PC and online, and fills every list on this page";
            fallbackHead = Section("FALLBACK >", 0, 0);
            Section("CONVERSATION BRAIN >", 0, ConvoTop);
            convoMenu = Dropdown();
            convoMenu.AccessibleName = "Conversation brain choices";
            foreach (string brain in LiqBrains)
            {
                string each = brain;
                convoMenu.Items.Add(Choice(each + " (LIQ)", false, delegate { neonApp.SetConversationBrain(each); }));
            }
            convoPick = Make(LiqBrains[0] + " (LIQ)", 28, ConvoTop + 30, 244, 28, delegate { convoMenu.Show(convoPick, new Point(0, convoPick.Height)); });
            convoPick.Chevron = true;
            convoPick.AccessibleName = "Conversation brain";
            convoGet = Make("Get it", 280, ConvoTop + 30, 76, 28, delegate { neonApp.GetConversationBrain(); });
            convoGet.AccessibleDescription = "Downloads Gemma 3 1B (0.8 GB) from Ollama's library, or from Hugging Face when Ollama isn't on this PC. Gemma's terms apply.";
            Caption("LIQ brains: conversation only, no tools, no eyes.", 28, ConvoTop + 64, Look.Mono(8.5f, FontStyle.Italic, GraphicsUnit.Point), Faint);
            convoSwitch = Switch("Conversation brain", 0, ConvoTop + 86, delegate { if (!syncing) neonApp.ToggleConversationBrain(); });
            convoSwitch.AccessibleName = "Conversation brain: on, Gemma 3 1B answers small talk on this PC and hands anything she should do to her main brain. Only with an online main brain; one local brain loads at a time.";
            Label online = Caption("On an online brain? The conversation brain keeps things interesting at very low cost.", 28, ConvoTop + 118, Font, White);
            online.AutoSize = false;
            online.Size = new Size(328, 36);
            for (int i = from; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                bool right = control != refreshAll && control != fallbackHead;
                setupLeft.Add(new KeyValuePair<Control, int>(control, control.Left + (right ? Column : 0)));
                setupTop[control] = control.Top;
                control.Left += Far;
                Reachable(control, false);
            }
            // MCP LINK, under FALLBACK's last row and moving with it: Game link lets a connected AI play a game through
            // her pilot, and the key under it copies the command that connects one.
            int last = 0;
            foreach (int below in fallbackTop.Values) last = Math.Max(last, below);
            from = Controls.Count;
            Head linkHead = Section("MCP LINK >", 0, 0);
            gameLink = Switch("Game link", 0, 0, delegate { if (!syncing) neonApp.ToggleGameLink(); });
            gameLink.AccessibleName = "Game link: on, an AI connected by its link command can look at and play Factorio through her game pilot";
            Key copyLink = Make("Copy link command", ValueAt, 0, ValueWide, 28, delegate { CopyGameLink(); });
            copyLink.AccessibleName = "Copy link command: copies the command that connects an AI to her game link";
            int[] linkRows = { last + 30, last + 61, last + 91 };
            for (int i = from; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                setupLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                fallbackTop[control] = linkRows[i - from] + control.Top;
                control.Left += Far;
                Reachable(control, false);
            }
            // Refresh providers pulses slowly in her palette until pressed, and again a week later.
            pulse.Tick += delegate
            {
                // Only while it can be seen: minimised or hidden it stops, and comes back as the window does.
                if (IsDisposed || !setuped || !neonApp.RefreshDue || !Visible || WindowState == FormWindowState.Minimized)
                {
                    pulse.Stop();
                    refreshAll.Accent = Neon.Cyan;
                    refreshAll.Invalidate();
                    return;
                }
                double wave = 0.6 + 0.4 * Math.Sin(Environment.TickCount / 2600.0 * 2 * Math.PI);
                Color lit = Neon.Cyan, dark = Ground;
                refreshAll.Accent = Color.FromArgb((int)(dark.R + (lit.R - dark.R) * wave), (int)(dark.G + (lit.G - dark.G) * wave), (int)(dark.B + (lit.B - dark.B) * wave));
                refreshAll.Invalidate();
            };
        }

        private void StartPulse() { if (neonApp.RefreshDue && Visible && WindowState != FormWindowState.Minimized) pulse.Start(); }

        // Both lists at once: her brains and the fallback's. Pressing it stops the pulse for a week.
        private void RefreshProviders()
        {
            neonApp.FindBrain();
            RefreshFallback();
            neonApp.ProvidersRefreshed();
        }

        internal bool Pulsing { get { return pulse.Enabled; } }

        // For checks: the title bar's keys showing, left to right.
        internal string TitleKeys
        {
            get
            {
                List<Key> shown = new List<Key>();
                foreach (Key key in new[] { advancedKey, settingsPageKey, more, modsKey }) if (key.Left < Far / 2) shown.Add(key);
                shown.Sort(delegate(Key x, Key y) { return x.Left.CompareTo(y.Left); });
                return string.Join(" ", shown.ConvertAll(key => key.Text).ToArray());
            }
        }

        // Her main page's height at 100%, the one sum both Arrange and the fit use, so the window is never taller than
        // the room it was fitted to.
        private int MainTall(bool setupShown)
        {
            bool ownBuilds = false;
            try { ownBuilds = Brain.SenpaiOn; } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            int hearing = hearingActions.Length == 0 ? HearingFixRow : 0, locked = ownBuilds ? 0 : AbliteratedRow;
            return Tall + (setupShown ? SetupHeight : 0) + KeyRow + ResourcesRow + (voiceFilled >= 0 ? InstallRow : 0) - Fold - hearing - locked;
        }

        // For checks: shown keys that overlap or whose faces stand closer than the one row gap, above, below or side by side.
        internal List<string> Bunched()
        {
            List<string> found = new List<string>();
            List<Control> keys = new List<Control>();
            foreach (Control control in Controls)
                if (control is Key && control.Visible && control.Left >= 0 && control.Right <= ClientSize.Width && control.Top >= 0 && control.Bottom <= ClientSize.Height) keys.Add(control);
            int gap = Scaled(RowGap - KeyFoot) - 1;
            for (int i = 0; i < keys.Count; i++)
                for (int j = i + 1; j < keys.Count; j++)
                {
                    Rectangle a = keys[i].Bounds, b = keys[j].Bounds;
                    bool across = a.Left < b.Right && b.Left < a.Right, level = a.Top < b.Bottom && b.Top < a.Bottom;
                    int apart = across && level ? -1 : across ? Math.Max(b.Top - a.Bottom, a.Top - b.Bottom) : level ? Math.Max(b.Left - a.Right, a.Left - b.Right) : int.MaxValue;
                    if (apart < gap) found.Add(keys[i].Text + " and " + keys[j].Text + (apart < 0 ? " overlap" : " are " + apart + " px apart"));
                }
            return found;
        }

        // For checks: the main page's space under its lowest shown control, in 100% px, and that control.
        internal KeyValuePair<int, string> MainGap()
        {
            List<Control> shown = new List<Control>();
            foreach (Control control in Controls)
                if (control.Visible && control.Left < ClientSize.Width && control.Right > 0 && control.Bottom <= ClientSize.Height + 2) shown.Add(control);
            shown.Sort(delegate(Control x, Control y) { return y.Bottom.CompareTo(x.Bottom); });
            int lowest = shown.Count == 0 ? 0 : shown[0].Bottom;
            string name = shown.Count == 0 ? "nothing" : shown[0].Text.Length > 0 ? shown[0].Text : "the update line";
            return new KeyValuePair<int, string>((int)Math.Round((ClientSize.Height - lowest) / unit), name);
        }

        // Where a window of these bounds sits to be wholly inside the area: moved up and left only as far as it hangs off, never
        // past the area's top or left. A spot that fits is kept.
        internal static Point KeptIn(Rectangle bounds, Rectangle area)
        {
            int left = bounds.Left, top = bounds.Top;
            if (bounds.Right > area.Right) left = Math.Max(area.Left, area.Right - bounds.Width);
            if (bounds.Bottom > area.Bottom) top = Math.Max(area.Top, area.Bottom - bounds.Height);
            return new Point(left, top);
        }

        // Kept wholly on the screen it is on, after anything that changes its size or brings it up.
        private void KeepOnScreen()
        {
            if (!Visible || WindowState != FormWindowState.Normal) return;
            // Read from Windows directly: a Screen built here took 80 ms just after her first show.
            Point kept = KeptIn(Bounds, Fits.StandIn.IsEmpty ? Ledges.WorkAreaOf(Bounds) : Fits.StandIn);
            if (kept != Location) Location = kept;
        }

        private float Fitted(float want)
        {
            try
            {
                int room = !Fits.StandIn.IsEmpty ? Fits.StandIn.Height - Fits.Margin : RoomForChecks > 0 ? RoomForChecks : Screen.FromControl(this).WorkingArea.Height;
                float per = (Fits.StandInScale > 0 ? Fits.StandInScale : DeviceScale()) * TextScale();
                if (room <= 0 || per <= 0) return want;
                // The same height Arrange sizes the frame from, not the worst case: capping against the worst
                // case would shrink her on an ordinary 1080p screen that has room for her as she is.
                int needs = NeedsTall;
                if (needs <= 0) return want;
                return Math.Max(MainframeFloor, Math.Min(want, room / (float)needs / per));
            }
            catch (Exception) { return want; }
        }

        // Her Mainframe size as picked, or for Auto how much bigger the desktop is than its panel, less Windows' own
        // scaling, to the nearest 5% from 100% to 200%: a 3840 x 2160 desktop on a 1920 x 1080 panel gets 200%.
        private float Wanted()
        {
            // GitHub's virtual screen says its panel is narrower than the desktop her test needs, which isn't a shrunken monitor.
            float shrunk = Companion.OnGitHub ? 1f : Panels.Shrink(Screen.FromControl(this), restoringFullScreen || neonApp.FullScreenDisplay);
            autoZoom = Fitted(Math.Max(1f, Math.Min(2f, (float)Math.Round(shrunk / DeviceScale() * 20) / 20)));
            int picked = neonApp.MainframeSize;
            return Fitted(picked > 0 ? picked / 100f : autoZoom);
        }

        private void ShowFrameSize()
        {
            int auto = (int)Math.Round(autoZoom * 100);
            frameSizeName.Text = frameSize.Value == 0 && auto != 100 ? "Auto · " + auto + "%" : FrameSizeNames[frameSize.Value];
        }

        // Bounds and fonts start from the same 96 DPI layout every time. Pixel fonts already include the monitor and text
        // scales, so Windows must not scale either them or the controls again.
        private void Rezoom(float next)
        {
            float nextUnit = DeviceScale() * TextScale() * next;
            if (!loaded || sizing || (Math.Abs(nextUnit - unit) < 0.005f && Math.Abs(next - zoom) < 0.005f && shownFallback == layoutFallback)) return;
            SwipeEnd();
            DismissHint();
            languageMenu.Close();
            sizing = true;
            SuspendLayout();
            try
            {
                ScrollPage(0);
                zoom = next;
                unit = nextUnit;
                // Last layout's fonts go now, before this one's are made: by here every paint that wanted them
                // has happened.
                LayoutItem.FreeRetired();
                foreach (LayoutItem item in layout) item.Apply(unit, layoutFallback);
                shownFallback = layoutFallback;
                foreach (ContextMenuStrip menu in new[] { modelMenu, freeKeyMenu, planMenu, cloudMenu, voiceMenu, speechModelMenu, freeMenu, micMenu, languageMenu, careMenu, hearingMenu, mixInputMenu, mixOutputMenu }) menu.Font = Font;
                foreach (ToolStripMenuItem item in LanguageItems(languageMenu.Items)) if (item.HasDropDownItems) item.DropDown.Font = Font;
                if (languageFont != null) { languageFont.Dispose(); languageFont = null; }
                foreach (KeyValuePair<Control, int> entry in underVoice) entry.Key.Top = Scaled(entry.Value - lifted);
                CloseGaps();
                freeVoices.Width = Scaled(freeReady && !yoursShown ? 328 : 196);
                customVoice.Width = Scaled(freeReady ? 328 : 196);
                FitMixInput();
                Place();
                Arrange(expanded);
                // Her version caption is fitted to its gap; a layout hands it a fresh font, so it is fitted again.
                if (build != null) build.Font = Narrowed(build.Text, build.Width - 2, build.Font);
                foreach (Control control in Controls) control.PerformLayout();
                Shape();
                DescribeHints();
            }
            finally { ResumeLayout(true); sizing = false; }
            KeepOnScreen();
        }

        private readonly List<LayoutItem> layout = new List<LayoutItem>();
        private bool sizing;
        private float unit;
        private int layoutDpi;
        private int layoutText;
        private int monitorDpi;
        private bool layoutFallback;
        private bool shownFallback;

        private void RememberLayout(Control control)
        {
            layout.Add(new LayoutItem(control));
            foreach (Control child in control.Controls) RememberLayout(child);
        }

        private sealed class LayoutItem : IDisposable
        {
            // Fonts a layout replaced, let go one layout later: a paint already under way still draws with the old
            // font, and one disposed under it ends the process.
            private static readonly List<Font> retired = new List<Font>();

            // Nothing is retired any more: her fonts come from one cache that frees none, so a replaced
            // font is still the same object something else may be holding. Kept as a call so every place
            // that used to hand one over still reads the same.
            private static void Retire(Font font) { }

            // The same holding pen, for a font swapped somewhere other than a layout item.
            internal static void Keep(Font font) { Retire(font); }

            internal static void FreeRetired() { retired.Clear(); }

            private readonly Control control;
            private readonly Rectangle bounds;
            private readonly Size maximum;
            private readonly Font font;
            private readonly Font hint;
            private readonly Font flag;
            // The size each font was designed at, taken once: Font.SizeInPoints builds a screen Graphics for any other
            // unit. Converted here at the same 96 the scaling uses, so the round trip is exact and needs no device.
            private readonly float fontPoints, hintPoints, flagPoints;
            private Font scaledFont, scaledHint, scaledFlag;

            internal Control Control { get { return control; } }

            // Its width as built, before any scaling.
            internal int DesignWidth { get { return bounds.Width; } }

            internal LayoutItem(Control control)
            {
                this.control = control;
                bounds = control.Bounds;
                maximum = control.MaximumSize;
                font = control.Font;
                Rung rung = control as Rung;
                Toggle toggle = control as Toggle;
                hint = rung != null ? rung.HintFont : toggle != null ? toggle.HintFont : null;
                flag = rung != null ? rung.FlagFont : null;
                fontPoints = Points(font);
                hintPoints = Points(hint);
                flagPoints = Points(flag);
            }

            internal void Apply(float scale, bool fallback)
            {
                Refont(scale, fallback);
                control.MaximumSize = new Size(At(maximum.Width, scale), At(maximum.Height, scale));
                if (!(control is Form))
                {
                    Label label = control as Label;
                    if (label != null && label.AutoSize) control.Location = new Point(At(bounds.X, scale), At(bounds.Y, scale));
                    else control.Bounds = Rectangle.FromLTRB(At(bounds.Left, scale), At(bounds.Top, scale), At(bounds.Right, scale), At(bounds.Bottom, scale));
                }
            }

            internal void Refont(float scale, bool fallback)
            {
                Font oldFont = scaledFont, oldHint = scaledHint, oldFlag = scaledFlag;
                scaledFont = Pixels(font, fontPoints, scale, fallback);
                scaledHint = Pixels(hint, hintPoints, scale, fallback);
                scaledFlag = Pixels(flag, flagPoints, scale, fallback);
                control.Font = scaledFont;
                Rung rung = control as Rung;
                Toggle toggle = control as Toggle;
                if (rung != null) { rung.HintFont = scaledHint; rung.FlagFont = scaledFlag; }
                if (toggle != null) toggle.HintFont = scaledHint;
                Retire(oldFont);
                Retire(oldHint);
                Retire(oldFlag);
            }

            private static int At(int value, float scale) { return (int)Math.Round(value * scale); }

            private static Font Pixels(Font original, float points, float scale, bool fallback)
            {
                if (original == null) return null;
                FontStyle style = original.Style;
                if (fallback)
                {
                    bool face = original.Name.StartsWith("Bahnschrift", StringComparison.OrdinalIgnoreCase);
                    if (face) { points -= points >= 15 ? 3f : 0.5f; style = FontStyle.Regular; }
                    return Fonts.Mono(points * 96f / 72f * scale, style, GraphicsUnit.Pixel);
                }
                // From the cache and never freed: a control's font is held by too many things for any one moment to be
                // safe. Fonts drawn with inside a using are still made and freed on the spot.
                return Fonts.Of(original.FontFamily, points * 96f / 72f * scale, style, GraphicsUnit.Pixel);
            }

            // Nothing is freed. These came from the cache and are shared with every other control drawn at
            // the same size, so freeing one here would take it out from under all of them, and the fault
            // would land in whatever painted next rather than here.
            public void Dispose() { }
        }

        private float TextScale()
        {
            if (layoutText > 0) return layoutText / 100f;
            try
            {
                object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100);
                int percent = value is int ? (int)value : 100;
                return percent >= 100 && percent <= 225 ? percent / 100f : 1f;
            }
            catch (System.Security.SecurityException) { return 1f; }
            catch (UnauthorizedAccessException) { return 1f; }
            catch (System.IO.IOException) { return 1f; }
        }

        internal void LayoutScale(int dpi, int text, bool fallback = false)
        {
            layoutDpi = dpi;
            layoutText = text;
            layoutFallback = fallback;
            Rezoom(Wanted());
            ShowFrameSize();
        }

        // Her Mainframe's zoom, and picking its size as they would, for the smoke test.
        internal float Zoom { get { return zoom; } }

        internal string FrameSizeShown { get { return frameSizeName.Text; } }

        internal void PickColours(int look) { frameColours.Slide(look); }

        internal void ShowColours()
        {
            bool was = syncing;
            syncing = true;
            frameColours.Value = neonApp.MainframeColours;
            syncing = was;
        }

        internal string ColoursShown { get { return frameColours.Shown; } }

        internal void SizeMainframe(int size) { frameSize.Slide(Math.Max(0, Array.IndexOf(FrameSizes, size))); }

        // Fitted again to the room there is now: a check that changes the room it is given while the size picked stays the same
        // (Auto, picked already) has nothing else to make it look again.
        internal void Refit() { Rezoom(Wanted()); }

        // Every control's own type grown or shrunk by this much, children first, so each reads its parent's before that changes.
        private static void Grow(Control control, float factor)
        {
            foreach (Control child in control.Controls) Grow(child, factor);
            control.Font = Bigger(control.Font, factor);
            Rung rung = control as Rung;
            if (rung != null) { rung.HintFont = Bigger(rung.HintFont, factor); rung.FlagFont = Bigger(rung.FlagFont, factor); }
            Toggle toggle = control as Toggle;
            if (toggle != null) toggle.HintFont = Bigger(toggle.HintFont, factor);
        }

        private void Fit(Form sheet)
        {
            new Rescaler(sheet, DeviceScale(), TextScale(), layoutFallback);
            FitText(sheet);
            // Its headings once it shows, when what is folded away is known not to be there.
            sheet.VisibleChanged += delegate { if (sheet.Visible) FitHeadings(sheet); };
            sheet.Location = new Point(Left + (Width - sheet.Width) / 2, Top + (Height - sheet.Height) / 2);
        }

        // A heading drawn taller than the gap above the row under it (a denser screen draws its type larger) is drawn a half
        // point smaller until it clears whatever it ran into, as the window's own check sees it: shown, and with words.
        internal static void FitHeadings(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                Head head = control as Head;
                if (head == null || !head.Visible) continue;
                for (int tries = 0; tries < 16 && head.Font.Size > 5.5f; tries++)
                {
                    bool clear = true;
                    foreach (Control other in parent.Controls)
                        if (other != head && other.Visible && !(other is Label && other.Text.Length == 0) && head.Bounds.IntersectsWith(other.Bounds)) { clear = false; break; }
                    if (clear) break;
                    head.Font = new Font(head.Font.FontFamily, head.Font.Size - 0.5f, head.Font.Style, head.Font.Unit);
                }
            }
        }

        // Boxes follow her zoom but text follows the screen's DPI, so on a denser screen a name, word or line too wide
        // for its place is drawn a half point smaller until it fits.
        internal static void FitText(Control parent)
        {
            float s = ScaleOf(parent);
            int right = parent.ClientSize.Width - (int)(16 * s);
            foreach (Control control in parent.Controls)
            {
                if (control.Text.Length == 0) continue;
                Toggle toggle = control as Toggle;
                if (toggle != null) { toggle.Font = Shrunk(toggle.Text, toggle.Font, toggle.NameRoom); continue; }
                Key key = control as Key;
                if (key != null) { key.Font = Shrunk(key.Text, key.Font, key.Width - (int)Math.Ceiling(12 * s)); continue; }
                Label label = control as Label;
                if (label != null && label.AutoSize && label.Right > right) label.Font = Shrunk(label.Text, label.Font, right - label.Left);
            }
        }

        // The font itself when the text fits, else the same face a half point smaller at a time until it does.
        internal static Font Shrunk(string text, Font font, int room)
        {
            if (string.IsNullOrEmpty(text) || room <= 0 || TextRenderer.MeasureText(text, font).Width <= room) return font;
            for (float size = font.Size - 0.5f; size >= 5f; size -= 0.5f)
            {
                Font made = new Font(font.FontFamily, size, font.Style, font.Unit);
                if (TextRenderer.MeasureText(text, made).Width <= room) return made;
                made.Dispose();
            }
            return new Font(font.FontFamily, 5f, font.Style, font.Unit);
        }

        private sealed class Rescaler : NativeWindow
        {
            [StructLayout(LayoutKind.Sequential)] private struct Edges { internal int Left, Top, Right, Bottom; }

            private readonly Form form;
            private readonly float text;
            private readonly bool fallback;
            private readonly List<LayoutItem> items = new List<LayoutItem>();
            // Menus the sheet shows, with the font copy each was last given here.
            private readonly Dictionary<ContextMenuStrip, Font> menus = new Dictionary<ContextMenuStrip, Font>();
            private Size client;
            internal float Unit;

            internal Rescaler(Form form, float screen, float text, bool fallback)
            {
                this.form = form;
                this.text = text;
                this.fallback = fallback;
                Unit = screen * text;
                form.Tag = this;
                Remember(form);
                foreach (LayoutItem item in items) item.Refont(Unit, fallback);
                form.Scale(new SizeF(Unit, Unit));
                client = form.ClientSize;
                form.ResumeLayout(false);
                foreach (Control control in form.Controls) control.PerformLayout();
                if (form.IsHandleCreated) AssignHandle(form.Handle);
                form.HandleCreated += delegate { AssignHandle(form.Handle); Frame(); };
                form.HandleDestroyed += delegate { ReleaseHandle(); };
                form.Disposed += delegate
                {
                    foreach (LayoutItem item in items) item.Dispose();
                    foreach (Font font in menus.Values) font.Dispose();
                };
            }

            // A sheet's menus follow its scale here: each gets its own copy of the sheet's font, now and after a move
            // to a screen with other scaling. Each copy is disposed when replaced or when the sheet goes.
            internal void Follow(params ContextMenuStrip[] strips)
            {
                foreach (ContextMenuStrip strip in strips)
                {
                    Font old;
                    menus.TryGetValue(strip, out old);
                    Font own = new Font(form.Font, form.Font.Style);
                    strip.Font = own;
                    menus[strip] = own;
                    // Let go a layout later, like the rest: a menu painting itself with the one it was handed
                    // is the same race, and the same five words come back from Windows if it has been freed.
                    LayoutItem.Keep(old);
                }
            }

            private void Remember(Control control)
            {
                items.Add(new LayoutItem(control));
                foreach (Control child in control.Controls) Remember(child);
            }

            private void Frame()
            {
                if (form.FormBorderStyle == FormBorderStyle.None || !form.IsHandleCreated) return;
                form.Size = new Size(client.Width + form.Width - form.ClientSize.Width, client.Height + form.Height - form.ClientSize.Height);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg != 0x02E0) { base.WndProc(ref message); return; }
                Edges suggested = (Edges)Marshal.PtrToStructure(message.LParam, typeof(Edges));
                float next = (message.WParam.ToInt64() & 0xFFFF) / 96f * text;
                float ratio = next / Unit;
                message.Result = IntPtr.Zero;
                if (Math.Abs(ratio - 1f) < 0.01f) return;
                Unit = next;
                form.SuspendLayout();
                foreach (LayoutItem item in items) item.Refont(Unit, fallback);
                Follow(new List<ContextMenuStrip>(menus.Keys).ToArray());
                form.Scale(new SizeF(ratio, ratio));
                client = new Size((int)Math.Round(client.Width * ratio), (int)Math.Round(client.Height * ratio));
                form.ResumeLayout(false);
                foreach (Control control in form.Controls) control.PerformLayout();
                form.Location = new Point(suggested.Left, suggested.Top);
                Frame();
            }
        }

        private static Font Bigger(Font font, float factor) { return font == null ? null : new Font(font.FontFamily, Points(font) * factor, font.Style, GraphicsUnit.Point); }

        // How much bigger a screen's desktop is than its panel, from Windows' display paths: 2 for a 3840 x 2160
        // desktop drawn on a 1920 x 1080 screen (VSR, DSR), else 1. The panel's width is the smaller of the picture
        // sent and its preferred mode.
        private static class Panels
        {
            [StructLayout(LayoutKind.Sequential)] private struct Luid { internal uint Low; internal int High; }

            [StructLayout(LayoutKind.Sequential)]
            private struct PathInfo
            {
                internal Luid SourceAdapter;
                internal uint SourceId, SourceMode, SourceFlags;
                internal Luid TargetAdapter;
                internal uint TargetId, TargetMode, Technology, Rotation, Scaling, RefreshNumerator, RefreshDenominator, ScanLines;
                internal int Available;
                internal uint TargetFlags, Flags;
            }

            // A source mode (Kind 1) is a desktop: its size and where it sits. A target mode (Kind 2) is the picture sent to a screen.
            [StructLayout(LayoutKind.Explicit, Size = 64)]
            private struct ModeInfo
            {
                [FieldOffset(0)] internal uint Kind;
                [FieldOffset(16)] internal uint Width;
                [FieldOffset(20)] internal uint Height;
                [FieldOffset(28)] internal int X;
                [FieldOffset(32)] internal int Y;
                [FieldOffset(40)] internal uint ActiveWidth;
            }

            [StructLayout(LayoutKind.Explicit, Size = 80)]
            private struct PreferredMode
            {
                [FieldOffset(0)] internal uint Type;
                [FieldOffset(4)] internal uint Size;
                [FieldOffset(8)] internal Luid Adapter;
                [FieldOffset(16)] internal uint Id;
                [FieldOffset(20)] internal uint Width;
            }

            [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
            [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);
            [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref PreferredMode request);

            // Asking the display driver about a panel while a game runs full screen on it may upset the game, and the answer
            // only changes with the displays, so each screen is asked once until they change (john_sandevistan).
            private static readonly Dictionary<string, float> asked = new Dictionary<string, float>();
            internal static Func<Screen, float> Read = Measure;

            internal static void Forget() { lock (asked) asked.Clear(); }

            internal static float Shrink(Screen screen, bool busy)
            {
                string key = screen.DeviceName + " " + screen.Bounds;
                float known;
                lock (asked) if (asked.TryGetValue(key, out known)) return known;
                // Opening Mainframe over fullscreen must not make a cold display-driver query (john_sandevistan).
                if (busy) return 1f;
                known = Read(screen);
                lock (asked) asked[key] = known;
                return known;
            }

            private static float Measure(Screen screen)
            {
                try
                {
                    uint pathCount, modeCount;
                    if (GetDisplayConfigBufferSizes(2, out pathCount, out modeCount) != 0) return 1f;
                    PathInfo[] paths = new PathInfo[pathCount];
                    ModeInfo[] modes = new ModeInfo[modeCount];
                    if (QueryDisplayConfig(2, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0) return 1f;
                    for (int i = 0; i < pathCount; i++)
                    {
                        PathInfo path = paths[i];
                        if (path.SourceMode >= modeCount || modes[path.SourceMode].Kind != 1) continue;
                        ModeInfo source = modes[path.SourceMode];
                        if (source.X != screen.Bounds.X || source.Y != screen.Bounds.Y) continue;
                        uint panel = path.TargetMode < modeCount && modes[path.TargetMode].Kind == 2 ? modes[path.TargetMode].ActiveWidth : 0;
                        PreferredMode preferred = new PreferredMode { Type = 3, Size = 80, Adapter = path.TargetAdapter, Id = path.TargetId };
                        if (DisplayConfigGetDeviceInfo(ref preferred) == 0 && preferred.Width > 0) panel = panel == 0 ? preferred.Width : Math.Min(panel, preferred.Width);
                        // A screen turned on its side has its desktop's height along the panel's width.
                        uint across = path.Rotation == 2 || path.Rotation == 4 ? source.Height : source.Width;
                        return panel == 0 ? 1f : Math.Max(1f, across / (float)panel);
                    }
                }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                return 1f;
            }
        }

        // What last brought the Mainframe up from minimized in a smoke run, so a section that finds it up can name what did it.
        internal string RestoredBy;
        private FormWindowState sizedState;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (sizedState == FormWindowState.Minimized && WindowState != FormWindowState.Minimized && SmokeRun.Worker) RestoredBy = Callers() + " by message " + outerMessage;
            sizedState = WindowState;
            SlideSizeChanged();
            Shape();
            Invalidate(true);
        }

        private static string Callers()
        {
            List<string> found = new List<string>();
            foreach (string line in Environment.StackTrace.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal)) frame = frame.Substring(3);
                int place = frame.IndexOf(" in ", StringComparison.Ordinal);
                if (place > 0) frame = frame.Substring(0, place);
                if (frame.StartsWith("DesktopNeon.", StringComparison.Ordinal) && frame.IndexOf(".OnSizeChanged", StringComparison.Ordinal) < 0 && frame.IndexOf(".Callers", StringComparison.Ordinal) < 0) found.Add(frame);
                if (found.Count == 6) break;
            }
            return string.Join(" < ", found.ToArray());
        }

        // Where the window has painted, or been asked to paint, since Painted was emptied: for the checks that a swap or a move
        // repainted what it left. A run off the screen gets no paint, so what was asked for is counted too.
        internal Rectangle Painted;

        // The whole window and every control painted again at once, so a list swapped or a page switched or moved leaves
        // no control's old place unpainted.
        internal void Repaint()
        {
            if (!IsHandleCreated || IsDisposed) return;
            Invalidate(true);
        }

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            Painted = Painted.IsEmpty ? e.InvalidRect : Rectangle.Union(Painted, e.InvalidRect);
            base.OnInvalidated(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Painted = Painted.IsEmpty ? e.ClipRectangle : Rectangle.Union(Painted, e.ClipRectangle);
            base.OnPaint(e);
            float s = Unit();
            Graphics graphics = e.Graphics;
            Backdrop(graphics, this, s);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Edging(graphics, this, s);
            if (paged)
            {
                if (pageView >= ScrollNow) return;
                // A thin thumb on her right edge shows how much of the page is on screen, and where. It stops above the hot
                // stroke over her bottom right corner (Edging), so the two never run side by side.
                RectangleF way = ThumbWay(s, new RectangleF(Width - 8 * s, 18 * s, 2 * s, Height - (18 + 16 + 34 + 4) * s));
                float rail = way.Height;
                float thumb = rail * pageView / ScrollNow;
                float at = way.Top + (rail - thumb) * pageScroll / (ScrollNow - pageView);
                using (Brush track = new SolidBrush(Dash)) graphics.FillRectangle(track, way.X, way.Top, way.Width, rail);
                using (Brush lit = new SolidBrush(Cyan)) graphics.FillRectangle(lit, way.X, at, way.Width, thumb);
                return;
            }
            if (!setuped) return;
            int below = voiceFilled >= 0 ? InstallRow : 0;
            if (expanded) Dots(graphics, s, 28, 210 + RefreshRow, filled);
            if (below > 0) Dots(graphics, s, 28 + Column, InstallAt + 24 + VoiceRight - 184 - arrangedFold - hearingFold, voiceFilled);
        }

        // The dotted bar her brain setup and her voice downloads share.
        private static void Dots(Graphics graphics, float s, int x, int y, float share)
        {
            float pitch = 6 * s;
            int count = (int)(328 / 6f);
            int lit = (int)Math.Round(count * share);
            using (Brush on = new SolidBrush(Cyan))
            using (Brush off = new SolidBrush(Dash))
                for (int i = 0; i < count; i++) graphics.FillRectangle(i < lit ? on : off, x * s + i * pitch, y * s, pitch - 2 * s, 5 * s);
        }

        // Whether something of the page sits over a band's right end, as "Ctrl + Alt + V is taken" does on VOICE: the
        // armour's screw there would show through it, so that band goes without.
        private static bool NoteOnEnd(Head head, float s)
        {
            Control window = head == null ? null : head.Parent;
            if (window == null) return false;
            float right = Math.Min(head.Band(s).Right, window.ClientSize.Width - Armour.Inside * s);
            RectangleF end = new RectangleF(right - 24 * s, head.Top - (8 + head.Taller) * s, 24 * s, (27 + head.Taller + head.Deeper) * s);
            foreach (Control other in window.Controls)
                if (!(other is Head) && other.Visible && other.Left < window.ClientSize.Width && end.IntersectsWith(other.Bounds)) return true;
            return false;
        }

        private static void DrawBand(Graphics graphics, RectangleF band, float s, Head head = null)
        {
            bool ruled = head == null || !head.Unruled, banded = head == null || !head.RuleOnly, titled = head != null && head.Titled;
            // The armour's band: one metal plate with its notch, fastener and cyan line in place of the flat band and rule.
            if (Armour.On && banded) { Armour.Band(graphics, band, s, titled, (head == null || !head.Foldable) && !NoteOnEnd(head, s)); return; }
            if (banded) using (Brush fill = new SolidBrush(Band)) graphics.FillRectangle(fill, band);
            float line = Math.Max(1, (int)s);
            if (ruled) using (Brush rule = new SolidBrush(Rule)) graphics.FillRectangle(rule, band.Left, titled ? band.Bottom - line : band.Top, band.Width, line);
            if (banded && !titled) using (Brush tick = new SolidBrush(Hot)) graphics.FillRectangle(tick, band.Left, band.Top + 7 * s, 2.5f * s, band.Height - 13 * s);
        }

        // What's behind a control: her ground, the wine glow at the top of its window and any section band it crosses, all
        // measured from the window, so every control reads as cut out of one panel.
        private static void Backdrop(Graphics graphics, Control control, float s, bool bands = true)
        {
            graphics.Clear(Ground);
            Form window = control as Form ?? control.FindForm();
            if (window == null) return;
            // Inside a box that scrolls, the box's own plain ground is what's behind it.
            for (Control at = control.Parent; at != null && at != window; at = at.Parent) if (at is ScrollPanel) return;
            int x = 0, y = 0;
            for (Control at = control; at != null && at != window; at = at.Parent) { x += at.Left; y += at.Top; }
            GraphicsState state = graphics.Save();
            graphics.TranslateTransform(-x, -y);
            float glow = 210 * s;
            if (y < glow && !picturing)
                using (LinearGradientBrush wine = new LinearGradientBrush(new RectangleF(0, -1, 16, glow + 2), Glow, Ground, LinearGradientMode.Vertical))
                {
                    wine.Blend = Fade;
                    graphics.FillRectangle(wine, x, y, control.Width, Math.Min(control.Height, glow - y));
                }
            // A section's band scrolled up under her title band is covered there: her title's own parts never draw it.
            Mainframe frame = window as Mainframe;
            // The armour's title plate (3452) behind her title bar's words and keys.
            if (Armour.On && frame != null && y < Armour.HeaderTall * s) Armour.Header(graphics, window.ClientSize.Width, s);
            // Settings' plates and wells (2651) behind the pick list and the rows.
            if (Armour.On && frame != null && frame.paged && frame.GroupsOn) frame.SettingsArmour(graphics, s);
            float covered = frame != null && frame.titleBand.Visible ? frame.titleBand.Bottom : float.MinValue;
            foreach (Control child in bands ? (System.Collections.IEnumerable)window.Controls : new Control[0])
            {
                Head head = child as Head;
                if (head == null || head.Span <= 0 || !head.Visible || head.Plateless || head.Left >= window.ClientSize.Width) continue;
                RectangleF band = head.Band(s);
                // The armour's bands stop inside the frame's rails, never under them, the same gap on every window of hers.
                float rail = Armour.Inside * s;
                if (Armour.On) band = RectangleF.FromLTRB(Math.Max(band.Left, rail), band.Top, Math.Min(band.Right, window.ClientSize.Width - rail), band.Bottom);
                if (band.Bottom <= y || band.Top >= y + control.Height || band.Right <= x || band.Left >= x + control.Width || band.Bottom <= covered) continue;
                if (band.Top >= covered) { DrawBand(graphics, band, s, head); continue; }
                GraphicsState under = graphics.Save();
                graphics.IntersectClip(RectangleF.FromLTRB(band.Left, covered, band.Right, band.Bottom));
                DrawBand(graphics, band, s, head);
                graphics.Restore(under);
            }
            graphics.Restore(state);
        }

        private static readonly Blend Fade = Neon.Fade;

        private static GraphicsPath Cut(RectangleF box, float topLeft, float topRight, float bottomRight, float bottomLeft) { return Neon.Cut(box, topLeft, topRight, bottomRight, bottomLeft); }

        // A window's edge: corners clipped big at the top left and bottom right and small at the others, a dark red line round
        // it, and hot red strokes over the two big corners. The rims draw it again over settings scrolled under her edges.
        private static void Edging(Graphics graphics, Control window, float s)
        {
            // The armour's rails (3452) on a window with room for them; a small window keeps the plain edge.
            if (Armour.On && window.Width >= 300 * s && window.Height >= 300 * s) Armour.Frame(graphics, window.Size, s);
            else Neon.Frame(graphics, window.Size, s, 16 * s, 6 * s, 64 * s, 34 * s);
        }

        // Cuts a window to its clipped corners.
        // With the armour's rails (Edging), every corner is cut along its corner piece's outer slope, so nothing shows past it.
        private static void Clip(Form window, float s)
        {
            if (Armour.On && window.Width >= 300 * s && window.Height >= 300 * s) Neon.Clip(window, Armour.CornerCut * s, Armour.CornerCut * s);
            else Neon.Clip(window, 16 * s, 6 * s);
        }

        private void Shape() { Clip(this, Unit()); }

        private static FontFamily Family(string name)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { return null; }
        }

        // Her Mainframe's type: Bahnschrift's semi-condensed cut, or its semi-bold for buttons, titles and switches.
        private static Font Type(float points, bool bold = false)
        {
            FontFamily family = bold ? Heavy : Plain;
            return family != null ? new Font(family, points, FontStyle.Regular, GraphicsUnit.Point) : Look.Mono(points - 0.5f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        // A window's title, like MAINFRAME: Bahnschrift's condensed semi-bold, big.
        private static Font Display(float points)
        {
            return Narrow != null ? new Font(Narrow, points, FontStyle.Regular, GraphicsUnit.Point) : Look.Mono(points - 3f, FontStyle.Bold, GraphicsUnit.Point);
        }

        private float DeviceScale()
        {
            if (layoutDpi > 0) return layoutDpi / 96f;
            if (monitorDpi > 0) return monitorDpi / 96f;
            try
            {
                if (IsHandleCreated)
                {
                    int dpi = Native.GetDpiForWindow(Handle);
                    if (dpi > 0) return dpi / 96f;
                }
            }
            catch (EntryPointNotFoundException) { }
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) return screen.DpiX / 96f;
        }

        // Her Mainframe size on top of the screen's own scale: 1 unless a bigger size is picked, or Auto finds a desktop
        // bigger than the panel showing it.
        private float zoom = 1f;

        private float Unit() { return unit > 0 ? unit : 1f; }

        // Laid out again at its own zoom, as after a scale change: its size comes back from its layout.
        private void Regrow()
        {
            if (IsDisposed || !loaded || sizing) return;
            unit = 0;
            Rezoom(zoom > 0 ? zoom : 1f);
        }

        // The scale of whichever of her windows a control is on: the Mainframe, their voice server's panel or her SECURITY
        // window, which the smoke test also draws at 150% and 200%.
        private static float ScaleOf(Control control)
        {
            Form form = control.FindForm();
            if (form == null) return 1f;
            Mainframe main = form as Mainframe;
            if (main != null) return main.Unit();
            FramedWindow framed = form as FramedWindow;
            if (framed != null) return framed.FrameScale;
            ProviderSheet provider = form as ProviderSheet;
            SecuritySheet guarded = form as SecuritySheet;
            LayersSheet layers = form as LayersSheet;
            MixSheet mix = form as MixSheet;
            ServerSheet server = form as ServerSheet;
            ExtrasSheet extras = form as ExtrasSheet;
            ModSheet mods = form as ModSheet;
            // Every window with a zoom of its own is here, or its bands draw at 1 while the rest of it takes its zoom.
            PersonalitySheet people = form as PersonalitySheet;
            ThinkingSheet thinking = form as ThinkingSheet;
            float zoom = provider != null ? provider.Zoom : guarded != null ? guarded.Zoom : layers != null ? layers.Zoom : mix != null ? mix.Zoom : server != null ? server.Zoom : extras != null ? extras.Zoom : mods != null ? mods.Zoom
                : people != null ? people.Zoom : thinking != null ? thinking.Zoom : 1f;
            Rescaler scaler = form.Tag as Rescaler;
            return (scaler != null ? scaler.Unit : 1f) * zoom;
        }

        private int Scaled(int value) { return loaded ? (int)Math.Round(value * Unit()) : value; }

        private void Arrange(bool setupShown) { Unscrolled(delegate { ArrangeNow(setupShown); }); }

        // Rows laid out where they sit unscrolled, then the page scrolled back where it was: laid out while Settings was
        // scrolled, the rows went to their unscrolled places among scrolled ones and kept them until the next scroll.
        private void Unscrolled(Action place)
        {
            int at = pageScroll;
            if (at == 0) { place(); return; }
            MoveControls(0);
            place();
            MoveControls(Math.Max(0, Math.Min(ScrollNow - pageView, at)));
        }

        private bool arranging;

        private void ArrangeNow(bool setupShown)
        {
            bool was = arranging;
            arranging = true;
            try { ArrangeBrainRows(setupShown); }
            finally { arranging = was; }
        }

        private void ArrangeBrainRows(bool setupShown)
        {
            expanded = setupShown;
            // BRAIN's rows as built, before this pass places what it moves; SETUP lifts the lot under Refresh providers.
            foreach (KeyValuePair<Control, int> entry in brainTop) entry.Key.Top = Scaled(entry.Value);
            int top = setupShown ? SetupHeight : 0, shift = top + KeyRow;
            int off = NoAiRowShown ? 24 : 0;
            top += off;
            tierNote.Top = Scaled(168 + top - off);
            // Each tier row reaches down to the next row's top, so two roundings can't leave a pixel overlap at odd
            // sizes. At 100% every row is 24 px.
            offRung.Top = Scaled(RungTop + top - off);
            offRung.Height = Scaled(RungTop + RungTall + top - off) - offRung.Top;
            offRung.Visible = NoAiRowShown;
            for (int i = 0; i < rungs.Length; i++)
            {
                rungs[i].Top = Scaled(RungTop + RungTall * i + top);
                rungs[i].Height = Scaled(RungTop + RungTall * (i + 1) + top) - rungs[i].Top;
            }
            freeKey.Top = Scaled(RungTop + RungTall + 1 + top);
            planKey.Top = Scaled(RungTop + RungTall * 2 + 1 + top);
            textEntry.Top = Scaled(KeyBoxAt + top);
            textConnect.Top = textEntry.Top;
            textEntry.Visible = textConnect.Visible = tier > 0 && !noAi;
            freeWarning.Top = Scaled(FreeWarnAt + top);
            freeWarning.Visible = tier == 1 && !noAi;
            paidNote.Top = Scaled(PaidNoteAt + top);
            paidNote.MaximumSize = new Size(Scaled(328), 0);
            movePaid.Top = Scaled(MovePaidAt + top);
            paidNote.Visible = movePaid.Visible = tier == 1 && paidTextKey != null && !noAi;
            int below = voiceFilled >= 0 ? InstallRow : 0;
            int fold = arrangedFold = Fold;
            hearingFold = hearingActions.Length == 0 ? HearingFixRow : 0;
            bool ownBuilds = false;
            try { ownBuilds = Brain.SenpaiOn; } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            if (abliterated != null) abliterated.Visible = ownBuilds;
            abliteratedFold = ownBuilds ? 0 : AbliteratedRow;
            int locked = abliteratedFold;
            // VOICE starts its own column on SETUP, under the conversation brain; CAPRI starts the main page.
            foreach (KeyValuePair<Control, int> entry in lower)
            {
                int voiceAt = voicePart.Contains(entry.Key) ? VoiceRight - 184 : shift + (entry.Value >= ResourcesAt && entry.Key != resourcesKey && entry.Key != resourcesLine ? ResourcesRow : 0);
                int at = neonPart.Contains(entry.Key) ? entry.Value - 184 - VoiceHeight + NeonTop : entry.Value + voiceAt + (entry.Value >= InstallAt ? below : 0) - (entry.Value > KeyAt ? fold : 0) - (entry.Value > HearingFixAt ? hearingFold : 0);
                entry.Key.Top = Scaled(at - (entry.Value > AbliteratedAt + VoiceHeight ? locked : 0));
            }
            installNote.Top = Scaled(InstallAt + 2 + VoiceRight - 184 - fold - hearingFold);
            installNote.Visible = below > 0;
            foreach (Label step in steps) step.Visible = setupShown;
            setup.Visible = setupShown;
            refresh.Top = Scaled(setupShown ? 226 : 134);
            // The Ollama hint belongs to the setup block under Set up and Refresh, so it folds away with the block
            // instead of lying across MAX INTELLIGENCE.
            hint.Top = Scaled(264);
            if (!setupShown) hint.Visible = false;
            brainNote.MaximumSize = new Size(Scaled(328), 0);
            updateNote.MaximumSize = new Size(Scaled(328), 0);
            if (senpaiNote != null)
            {
                bool senpai = false;
                try { senpai = Brain.SenpaiOn; } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                // Only ever shown when it is on. Saying OFF tells someone the mode exists, which is the opposite of
                // burying the switch: a panel that advertises it is no better than a menu item.
                senpaiNote.Visible = senpai;
                senpaiNote.Text = senpai ? "INTERESTS ON  ·  sys.md" : "";
                senpaiNote.ForeColor = Hot;
            }
            // SETUP: Refresh providers on top, BRAIN under it, FALLBACK under BRAIN.
            int lift = Scaled(RefreshRow), customAt = 184 + shift + ResourcesRow + RefreshRow, fallbackAt = customAt + CustomBlock;
            foreach (KeyValuePair<Control, int> entry in customTop) entry.Key.Top = Scaled(customAt + entry.Value);
            foreach (KeyValuePair<Control, int> entry in fallbackTop) entry.Key.Top = Scaled(fallbackAt + 28 + entry.Value);
            foreach (KeyValuePair<Control, int> entry in setupTop) entry.Key.Top = Scaled(entry.Key == fallbackHead ? fallbackAt : entry.Value);
            KeepStripTop();
            foreach (KeyValuePair<Control, int> entry in toolTop) entry.Key.Top = Scaled(entry.Value);
            StripMoved();
            if (setuped) foreach (KeyValuePair<Control, int> entry in mainLeft) if (brainTop.ContainsKey(entry.Key)) entry.Key.Top += lift;
            refresh.Visible = setupShown;
            models.Width = Scaled(setupShown ? 244 : 328);
            // SETUP's rows on the one spacing guide, its height from where they end.
            int evenTall = setuped ? EvenSetup() : 0;
            if (paged) pageView = Fit();
            ClientSize = new Size(Scaled(modded || !paged && !setuped ? Wide : Wide + Column), Scaled(paged ? pageView : setuped ? (evenTall > 0 ? evenTall : SetupTall(setupShown)) : modded ? MainTall(setupShown) : NeonTall()));
            ScrollPage(ShownScroll);
            bool scrolls = paged && pageView < ScrollNow;
            titleBand.Bounds = new Rectangle(0, 0, ClientSize.Width, Scaled(SettingsTop));
            titleBand.Visible = paged && pageScroll > 0;
            topRim.Visible = bottomRim.Visible = scrolls;
            if (scrolls)
            {
                topRim.Bounds = new Rectangle(Scaled(14), 0, ClientSize.Width - Scaled(28), Scaled(3));
                int foot = (int)Math.Ceiling(Unit() * (Armour.On ? Armour.Inside : 3));
                bottomRim.Bounds = new Rectangle(Scaled(14), ClientSize.Height - foot, ClientSize.Width - Scaled(28), foot);
            }
            Invalidate(true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!Quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; ClosedByThem(); }
            base.OnFormClosing(e);
        }

        // Closed by them, the Mainframe takes every window of its own with it (Toggles, Custom colours, a mod's options and the
        // rest), so none comes back when it opens again. The Streaming window, an intro and a screensaver aren't its own.
        internal void ClosedByThem()
        {
            if (pageSheet != null && !pageSheet.IsDisposed && IndependentHouse(pageSheet.ModId)) pageSheet.Close();
            foreach (Form owned in OwnedForms)
            {
                try { if (!owned.IsDisposed) owned.Close(); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            }
            WindowState = FormWindowState.Minimized;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && pageSheet != null && !pageSheet.IsDisposed && IndependentHouse(pageSheet.ModId)) pageSheet.Dispose();
            if (disposing) { slideHold.Stop(); slideHold.Dispose(); pictureTimer.Stop(); pictureTimer.Dispose(); pictureForget.Stop(); pictureForget.Dispose(); DropPicture(); }
            if (disposing) { glide.Stop(); glide.Dispose(); pulse.Stop(); pulse.Dispose(); if (languageFont != null) languageFont.Dispose(); if (answerFont != null) answerFont.Dispose(); }
            if (disposing) DisposeHints();
            if (disposing) { speakerMenu.Dispose(); screenMenu.Dispose(); micModeMenu.Dispose(); if (miniMenu != null) miniMenu.Dispose(); }
            if (disposing) { Application.RemoveMessageFilter(this); modelMenu.Dispose(); freeKeyMenu.Dispose(); planMenu.Dispose(); voiceMenu.Dispose(); speechModelMenu.Dispose(); micMenu.Dispose(); languageMenu.Dispose(); freeMenu.Dispose(); careMenu.Dispose(); hearingMenu.Dispose(); pronounMenu.Dispose(); mixInputMenu.Dispose(); mixOutputMenu.Dispose(); }
            if (disposing && languageFont != null) languageFont.Dispose();
            base.Dispose(disposing);
            if (disposing) foreach (LayoutItem item in layout) item.Dispose();
        }

        private bool restoringFullScreen;

        // Where it sits when not minimised. Location of a minimised window is Windows' -32000 spot, and putting that back
        // after leaves it to come up on no screen.
        internal Point Spot { get { return WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location; } }

        // On no screen at all, or brought up there from its spot before it was minimised.
        internal bool Lost
        {
            get
            {
                Rectangle at = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                foreach (Screen screen in Screen.AllScreens) if (screen.WorkingArea.IntersectsWith(at)) return false;
                return true;
            }
        }

        // Her name in the Mainframe's words: set as it is built, and again once her pack is worn, since the Mainframe is
        // built before it while she loads.
        internal void NameWords()
        {
            listenNeon.Text = Brain.Called("Listen for Capri");
            listenNeon.AccessibleName = Brain.Called("Listen for Capri") + ". Keep the mic open; say her name anywhere in your sentence, then just talk until you go quiet. Stop and push to talk still work";
            miniGames.AccessibleName = "Play a mini-game with " + Brain.HerName;
            if (chimeListening != null)
                chimeListening.AccessibleName = Brain.Called("Listening. Three soft rising ticks when Hey Capri opens her ears");
            if (blackwallNote != null) blackwallNote.Text = Brain.Called(Security.Short);
            // Her tips carry her name too: fitted again for the new one.
            if (hintRows.Count > 0) DescribeHints();
        }

        internal void Restore()
        {
            bool busy = restoringFullScreen;
            restoringFullScreen = busy || neonApp.FullScreenDisplay;
            try
            {
                if (!IsHandleCreated && !loaded) LaidOutFirst();
                if (!Visible) Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                // A spot on no screen (a screen unplugged, or one saved while it was minimised) comes up where they are.
                if (WindowState == FormWindowState.Normal && Lost)
                {
                    Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                    Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
                }
                KeepOnScreen();
                Activate();
            }
            finally { restoringFullScreen = busy; }
        }

        // Its first show laid out while its controls have no windows yet, a quarter of the cost. OnLoad reads its screen
        // again once placed and lays it out again only if that screen's scale or room differs.
        private void LaidOutFirst()
        {
            try
            {
                IntPtr made = Handle;
                monitorDpi = (int)Math.Round(DeviceScale() * 96);
                loaded = true;
                try { Rezoom(Wanted()); } finally { loaded = false; monitorDpi = 0; }
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // Her mainframe tool: opens Mainframe at one of its pages (SETUP for her brain, its fallback and her voice) and scrolls
        // to its heading. Nothing on it changes.
        internal bool OpenTool(string name)
        {
            string page = (name ?? "main").Trim().ToLowerInvariant();
            if (page.Length == 0) page = "main";
            if (!Regex.IsMatch(page, @"\A(main|setup|fallback|settings|brain|voice|you|moves|keys|capri|watch|habits|games|clips|security|extras|layers|mixer|personality|memories)\z")) return false;
            bool onSetup = page == "setup" || page == "fallback" || page == "brain" || page == "voice";
            if (onSetup) ShowSetupPage(true);
            else { ShowSetupPage(false); ShowSettings(page != "main"); }
            Restore();
            if (onSetup) return true;
            if (page == "security") { ShowSecurity(); return true; }
            if (page == "extras") { ShowExtras(); return true; }
            if (page == "layers") { ShowLayersWindow(); return true; }
            if (page == "mixer") { OpenMix(); return true; }
            if (page == "main" || page == "settings") return true;
            string heading = page == "personality" || page == "memories" ? "BRAIN >" : page.ToUpperInvariant() + " >";
            foreach (Control control in Controls)
            {
                if (control.Text != heading || control.Left >= Far) continue;
                ScrollPage(pageScroll + (int)Math.Floor((control.Top - Scaled(12)) / Unit()));
                return true;
            }
            return true;
        }

        internal void Sync()
        {
            FillTools();
            syncing = true;
            if (convoPick != null)
            {
                convoPick.Text = neonApp.ConversationBrain + " (LIQ)";
                convoSwitch.Checked = neonApp.ConversationBrainOn;
                // Get it: its size before, its progress while it comes, Ready after; dimmed where this PC can't carry it.
                string state = neonApp.ConvoKey;
                convoGet.Text = state == null ? "Get it" : state.StartsWith("Get it", StringComparison.Ordinal) ? "Get it" : state;
                convoGet.AccessibleName = state ?? "Get it: too big for this PC's memory";
                // Ready lights up, and says since when it has been on this PC.
                convoGet.Dimmed = state == null;
                convoGet.Accent = state == "Ready" ? Cyan : Rose;
                string since = state == "Ready" ? neonApp.ConvoSince : null;
                // Its tip says since when it's been here once Ready, through the tip itself so its card and description agree.
                string convoTip = state == "Ready" ? "Gemma 3 1B is on this PC" + (since != null ? " since " + since : "") + "." : "Downloads Gemma 3 1B (0.8 GB) from Ollama's library, or from Hugging Face when Ollama isn't on this PC. Gemma's terms apply.";
                SettingHint convoHint;
                if (hints.TryGetValue(convoGet, out convoHint)) { if (convoHint.Exact != convoTip) { convoHint.Exact = convoTip; using (Font ink = HintCard.Ink(Unit())) convoHint.Text = HintCard.Brief(convoTip, ink, Math.Max(1, Scaled(332)), 6); DescribeHint(convoHint); } }
                else convoGet.AccessibleDescription = convoTip;
                foreach (ToolStripItem item in convoMenu.Items) { ToolStripMenuItem choice = item as ToolStripMenuItem; if (choice != null) choice.Checked = choice.Text == convoPick.Text; }
            }
            huskMode.Text = HuskWatch.Names[HuskWatch.Choice(neonApp.HuskMode)];
            huskMode.Enabled = !neonApp.HuskChanging;
            for (int i = 0; i < huskMenu.Items.Count; i++)
            {
                ((ToolStripMenuItem)huskMenu.Items[i]).Checked = i == HuskWatch.Choice(neonApp.HuskMode);
                huskMenu.Items[i].Visible = i < HuskWatch.Choices(neonApp.HuskMode).Length;
            }
            huskMode.Invalidate();
            FillThinking();
            hearingChoice.Text = HearingStatus.Choices[neonApp.HearingChoice];
            hearingChoice.AccessibleName = "Hearing: " + hearingChoice.Text;
            for (int i = 0; i < hearingMenu.Items.Count; i++) ((ToolStripMenuItem)hearingMenu.Items[i]).Checked = i == neonApp.HearingChoice;
            string showHideWas = showHide.Text;
            showHide.Text = Brain.HideShow(neonApp.IsHidden, Gui.T);
            if (showHide.Text != showHideWas) NameHint();
            perch.Text = neonApp.Riding ? "Hop off" : "Ride cursor";
            int near = 0;
            for (int i = 0; i < SizeSteps.Length; i++) if (Math.Abs(SizeSteps[i] - neonApp.CharacterSize) < Math.Abs(SizeSteps[near] - neonApp.CharacterSize)) near = i;
            sizeSlider.Value = near;
            sizeName.Text = SizeNames[Math.Max(0, Math.Min(SizeNames.Length - 1, near))];
            checkIns.Checked = neonApp.CheckIns;
            onTop.Checked = neonApp.OnTop;
            rememberPanel.Checked = neonApp.RememberPanel;
            startup.Checked = neonApp.StartsWithWindows;
            discord.Checked = neonApp.OnDiscord;
            cursor.Checked = neonApp.UsesCursor;
            gamingMode.Checked = neonApp.GamingWanted;
            security.Text = "Security: " + Security.PresetName;
            blackwallNote.Text = Security.Short;
            if (guard != null && !guard.IsDisposed) guard.Sync();
            if (extras != null && !extras.IsDisposed) extras.Sync();
            watch.Checked = neonApp.Watching;
            ShowWatchScreen(neonApp.WatchScreenName);
            caughtUp.Checked = neonApp.CaughtUp;
            followUps.Checked = neonApp.FollowUps;
            watchMemory.Value = Math.Max(0, Array.IndexOf(WatchLines, neonApp.WatchMemoryLines));
            watchMemoryName.Text = WatchLineNames[watchMemory.Value];
            stayOnModel.Checked = neonApp.StayOnModel;
            if (listenWindow != null)
            {
                listenWindow.Value = Math.Max(0, Array.IndexOf(Companion.ListenWindows, neonApp.ListenWindow));
                listenWindowName.Text = ListenWindowNames[listenWindow.Value];
                listenWindow.Enabled = neonApp.ListenNeonOn;
            }
            if (localFallback != null) localFallback.Checked = neonApp.LocalFallback;
            if (onlineFallback != null) onlineFallback.Checked = neonApp.OnlineFallbackOn;
            if (gameLink != null) gameLink.Checked = neonApp.GameLinkOn;
            neonApp.NoteLocalBrain();
            if (fallbackBrain != null) fallbackBrain.Text = neonApp.FallbackBrainName;
            ShowFallbackRefresh();
            if (localPriority != null)
            {
                bool cloudOn = neonApp.CloudInUse, localOn = neonApp.LocalInUse;
                cloudLight.Text = cloudOn ? "Cloud" : "No cloud";
                cloudLight.Picked = cloudOn;
                cloudLight.Dimmed = !cloudOn;
                cloudLight.Status = cloudLight.Text;
                localLight.Text = localOn ? "Local" : "No local";
                localLight.Picked = localOn;
                localLight.Dimmed = !localOn;
                localLight.Status = localLight.Text;
                ShowBrainSearch();
                bool both = cloudOn && neonApp.FallbackOn;
                cloudPriority.Pick(!neonApp.LocalFirst);
                localPriority.Pick(neonApp.LocalFirst);
                cloudPriority.Dimmed = localPriority.Dimmed = !both;
            }
            huskVerbosity.Checked = neonApp.HuskVerbosity;
            remembering.Checked = neonApp.Remembers;
            keepAwake.Checked = neonApp.KeepAwake;
            hideFullScreen.Checked = neonApp.HideFullScreen;
            playerFullScreen.Checked = neonApp.PlayerFullScreen;
            exploreAway.Checked = neonApp.ExploreAway;
            exploreAfter.Value = Math.Max(0, Array.IndexOf(AwayTimes, neonApp.ExploreAfter));
            exploreAfterName.Text = AwayNames[exploreAfter.Value];
            for (int careSync = 0; careSync < careToggles.Length; careSync++)
            {
                CareKind careSetting = (CareKind)careSync;
                careToggles[careSync].Checked = neonApp.CareOn(careSetting);
                careToggles[careSync].Dimmed = !neonApp.CheckIns;
                careTimes[careSync].Text = careSetting == CareKind.Late && neonApp.BedtimeAuto ? "Auto " + CareTimeName(careSetting, neonApp.BedtimeNow) : CareTimeName(careSetting, neonApp.CareTime(careSetting));
                careTimes[careSync].Dimmed = !neonApp.CheckIns;
                careTimes[careSync].AccessibleName = "Check in on me: " + Care.Names[careSync] + (careSetting == CareKind.Late ? " after " : " every ") + careTimes[careSync].Text;
            }
            careEdit.Dimmed = !neonApp.CheckIns;
            ShowPersonality();
            liveReactions.Checked = neonApp.ReactionsOn;
            gameSounds.Checked = neonApp.GameSoundsOn;
            talkFullScreen.Checked = neonApp.TalkFullScreenOn;
            clipGames.Checked = neonApp.ClipsOn;
            clipMoments.Checked = neonApp.ClipMomentsOn;
            ClipSettings recording = neonApp.ClipOptions;
            clipLength.Value = Array.IndexOf(ClipSettings.Lengths, recording.Seconds);
            clipRate.Value = Array.IndexOf(ClipSettings.Rates, recording.Fps);
            clipSize.Value = Array.IndexOf(ClipSettings.Sizes, recording.Resolution);
            clipBits.Value = Array.IndexOf(ClipSettings.Bitrates, recording.Mbps);
            clipPath.Text = recording.Folder;
            clipPath.AccessibleName = "Clips saved in " + recording.Folder;
            fastHands.Checked = neonApp.FastHandsOn;
            instantReflex.Checked = neonApp.InstantReflexOn;
            gameMute.Checked = neonApp.MuteOn;
            frameSize.Value = Math.Max(0, Array.IndexOf(FrameSizes, neonApp.MainframeSize));
            ShowFrameSize();
            frameColours.Value = neonApp.MainframeColours;
            VoiceTier();
            int chosen = Array.IndexOf(Gaps, neonApp.GlanceGap);
            gap.Value = chosen < 0 ? 5 : chosen;
            gapName.Text = GapNames[gap.Value];
            if (!nickname.Box.Focused) nickname.Box.Text = neonApp.Nickname;
            SyncPronouns(false);
            SyncLanguages();
            SyncAnswers();
            int loud = 0;
            for (int i = 0; i < Volumes.Length; i++) if (Math.Abs(Volumes[i] - neonApp.Volume) < Math.Abs(Volumes[loud] - neonApp.Volume)) loud = i;
            volume.Value = loud;
            volumeName.Text = VolumeNames[loud];
            pitchSlider.Value = neonApp.VoicePitch + VoiceFx.MostPitch;
            pitchName.Text = PitchNames[pitchSlider.Value];
            ShowLayers();
            int pace = 0;
            for (int i = 0; i < Paces.Length; i++) if (Math.Abs(Paces[i] - neonApp.VoiceSpeed) < Math.Abs(Paces[pace] - neonApp.VoiceSpeed)) pace = i;
            paceSlider.Value = pace;
            paceName.Text = PaceNames[pace];
            sounds.Value = Math.Max(0, Math.Min(10, (neonApp.SoundLevel + 5) / 10));
            soundsName.Text = SoundNames[sounds.Value];
            sleepAfter.Value = Math.Max(0, Array.IndexOf(Sleeps, neonApp.SleepAfter));
            sleepName.Text = SleepNames[sleepAfter.Value];
            wander.Value = neonApp.WanderLevel;
            wanderName.Text = WanderNames[wander.Value];
            pops.Value = Math.Max(0, Math.Min(PopNames.Length - 1, neonApp.PopPace));
            popsName.Text = neonApp.PopRange ? neonApp.PopMin + " to " + neonApp.PopMax + " min" : PopNames[pops.Value];
            dance.Checked = neonApp.Dancing;
            moodPranks.Checked = neonApp.MoodPranksAllowed;
            SyncChatOrder();
            patStroke.Value = neonApp.PatStroke;
            upsetChaos.Checked = neonApp.UpsetChaos;
            legacyStand.Checked = neonApp.LegacyStand;
            jealousAIs.Checked = neonApp.JealousAIs;
            closeAIs.Checked = neonApp.CloseAIs;
            closeAIs.Enabled = neonApp.JealousAIs;
            jealousApps.Enabled = neonApp.JealousAIs && neonApp.CloseAIs;
            for (int jealousPick = 0; jealousPick < Jealous.Apps.Length; jealousPick++) ((ToolStripMenuItem)jealousMenu.Items[jealousPick]).Checked = neonApp.JealousChosen(Jealous.Apps[jealousPick].Id);
            hologram.Checked = neonApp.HologramOn;
            betterTalk.Checked = neonApp.BetterConversationsOn;
            bubble.Value = neonApp.BubbleTime;
            bubbleName.Text = BubbleNames[bubble.Value];
            comments.Value = neonApp.CommentPaceShown;
            commentsName.Text = Commentary.PaceNames[comments.Value];
            banter.Checked = neonApp.BanterOn;
            gapMin.Value = neonApp.BanterMinStep;
            gapMinName.Text = Companion.BanterGapNames[neonApp.BanterMinStep];
            gapMax.Value = neonApp.BanterMaxStep;
            gapMaxName.Text = Companion.BanterGapNames[neonApp.BanterMaxStep];
            intro.Checked = neonApp.Intro;
            typing.Checked = neonApp.TypingSound;
            listenNeon.Checked = neonApp.ListenNeonOn;
            talkBar.Checked = neonApp.TalkBarOn;
            micModeKey.Text = neonApp.MicModeName;
            ShowHdGames();
            ShowCallApp();
            ShowVoiceInMic();
            miniPlayer.Checked = neonApp.PlayerOn;
            replies.Value = neonApp.Wordiness;
            repliesName.Text = Lengths[replies.Value];
            recall.Value = Math.Max(0, Array.IndexOf(Recalls, neonApp.Recall));
            recallName.Text = Lengths[recall.Value];
            memorySize.Value = Math.Max(0, Array.IndexOf(Brain.MemorySizes, neonApp.MemorySize));
            memorySizeName.Text = MemoryNames[memorySize.Value];
            replyLength.Value = neonApp.ReplyLength;
            replyLengthName.Text = ReplyNames[replyLength.Value];
            perchFps.Value = Math.Max(0, Array.IndexOf(Companion.PerchRates, neonApp.PerchFps));
            ShowPerch();
            powerSaver.Value = Math.Max(0, Math.Min(SaverNames.Length - 1, neonApp.PowerSaver));
            powerSaverName.Text = SaverNames[powerSaver.Value];
            musicApp.Value = Math.Max(0, Math.Min(Hands.MusicSteps().Length - 1, neonApp.MusicApp));
            musicAppName.Text = Hands.MusicSteps()[musicApp.Value];
            SyncSounds();
            SyncWeather();
            SyncDoomscroll();
            SyncMdSettings();
            SyncQuiet();
            syncing = false;
        }

        // Past 30 fps she draws her perch more often; Frame rate's tip says it costs more.
        internal const string PerchCost = "Frame rate over 30 fps uses more CPU.";

        private void ShowPerch() { perchFpsName.Text = PerchNames[perchFps.Value]; }

        internal string PerchStatus { get { return perchFpsName.Text; } }

        internal bool PerchTipSaysCost { get { SettingHint tip; return hints.TryGetValue(perchFps, out tip) && HintFacts(tip).EndsWith(PerchCost, StringComparison.Ordinal); } }

        internal string BrainSettings { get { return memorySizeName.Text + " | " + replyLengthName.Text; } }

        internal void SlideMemorySize(int index) { memorySize.Slide(index); }

        internal void SlideReplyLength(int index) { replyLength.Slide(index); }

        internal void SlideComments(int index) { comments.Slide(index); }

        internal void SlidePerch(int steps) { Press(perchFps, steps); }

        internal string PowerSaverShown { get { return powerSaverName.Text; } }

        internal void SlidePowerSaver(int steps) { Press(powerSaver, steps); }

        internal string MusicAppShown { get { return musicAppName.Text; } }


        internal string PopsShown { get { return popsName.Text; } }

        internal void SlidePops(int steps) { Press(pops, steps); }

        // The HABITS row and KEYS fit inside the settings page.
        internal bool PerchFits { get { Rectangle page = PageArea; return page.Contains(perchFpsName.Bounds) && page.Contains(perchFps.Bounds) && page.Contains(hideKeys.Bounds) && page.Contains(quietKeys.Bounds); } }

        internal string Status { get { return brainName.Text + " | " + brainNote.Text; } }

        internal bool WatchShown { get { return watch.Checked; } }

        internal bool CaughtUpShown { get { return caughtUp.Checked; } }
        internal bool FollowUpsShown { get { return followUps.Checked; } }
        internal string HuskShown { get { return huskMode.Text; } }
        internal bool HuskPicker { get { return huskMode.Chevron && huskMenu.Items.Count == 6 && huskMenu.Items[0].Text == "Off" && huskMenu.Items[1].Text == "Claude Code" && huskMenu.Items[2].Text == "Codex" && huskMenu.Items[3].Text == "OpenCode" && huskMenu.Items[4].Text == "All" && huskMenu.Items[5].Text == "Claude Code + Codex"; } }
        internal int WatchMemoryShown { get { return WatchLines[watchMemory.Value]; } }
        internal void FlipFollowUps() { followUps.Checked = !followUps.Checked; }

        internal void FlipCaughtUp() { caughtUp.Checked = !caughtUp.Checked; }

        internal bool StayShown { get { return stayOnModel.Checked; } }
        internal bool HuskVerbosityShown { get { return huskVerbosity.Checked; } }

        internal void FlipStay() { stayOnModel.Checked = !stayOnModel.Checked; }

        internal bool KeepAwakeShown { get { return keepAwake.Checked; } }
        internal void FlipKeepAwake() { keepAwake.Checked = !keepAwake.Checked; }
        internal string DesktopSettingsStatus { get { return hideFullScreen.Checked + " | " + playerFullScreen.Checked + " | " + exploreAway.Checked + " | " + exploreAfterName.Text; } }
        internal void FlipHideFullScreen() { hideFullScreen.Checked = !hideFullScreen.Checked; }
        internal void FlipPlayerFullScreen() { playerFullScreen.Checked = !playerFullScreen.Checked; }
        internal void FlipExploreAway() { exploreAway.Checked = !exploreAway.Checked; }
        internal void SlideExploreAfter(int steps) { Press(exploreAfter, steps); }
        internal bool DesktopSettingsFit
        {
            get
            {
                foreach (Toggle desktopToggle in new[] { keepAwake, hideFullScreen, playerFullScreen, exploreAway })
                    if (TextRenderer.MeasureText(desktopToggle.Text, desktopToggle.Font, Size.Empty, TextFormatFlags.NoPadding).Width > desktopToggle.NameRoom || !PageArea.Contains(desktopToggle.Bounds)) return false;
                return keepAwake.Top >= perchFps.Bottom && keepAwake.Bottom <= hideFullScreen.Top && !string.IsNullOrEmpty(keepAwake.AccessibleName)
                    && PageArea.Contains(exploreAfter.Bounds) && PageArea.Contains(exploreAfterName.Bounds);
            }
        }

        internal bool RemembersShown { get { return remembering.Checked; } }

        internal void FlipRemembering() { remembering.Checked = !remembering.Checked; }

        internal bool CareShown(CareKind kind) { return careToggles[(int)kind].Checked; }

        internal string CareTimeShown(CareKind kind) { return careTimes[(int)kind].Text; }

        internal void FlipCare(CareKind kind) { careToggles[(int)kind].Checked = !careToggles[(int)kind].Checked; }

        internal void FlipCheckIns() { checkIns.Checked = !checkIns.Checked; }

        internal string BrainFits()
        {
            if (!paged) return null;
            Control above = null;
            // Replies, Bubble and Follow-up messages are in Chat & Reactions.
            foreach (Control row in new Control[] { huskMode, thinkingLevel, thinkingExtra, huskVerbosity, stayOnModel, recall, memorySize, replyLength })
            {
                if (Hidden(row) || !row.TabStop) return "a BRAIN row is hidden";
                if (above != null && Math.Abs(row.Top - above.Top - Scaled(Row)) > 1) return "a BRAIN row is out of place";
                above = row;
            }
            if (Hidden(watchMemory) || Hidden(frameColours) || Hidden(patStroke)) return "Settings folds the wrong rows above BRAIN";
            return null;
        }

        internal string CareFits()
        {
            if (!paged) return null;
            if (Hidden(checkIns) || !checkIns.TabStop) return "Check in on me is hidden";
            // Pop-ins and Pop-in times sit between Check in on me and the first check-in.
            Control above = popTimes;
            for (int row = 0; row < careToggles.Length; row++)
            {
                Toggle toggle = careToggles[row];
                Key time = careTimes[row];
                if (Hidden(toggle) || Hidden(time) || !toggle.TabStop || !time.TabStop) return "a care row is hidden";
                if (!toggle.Enabled || !time.Enabled || toggle.Dimmed != !neonApp.CheckIns || time.Dimmed != !neonApp.CheckIns) return "a care row is locked or has the wrong dimming";
                if (!(toggle.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal) || !(time.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal)) return "a care row has lost its parent name";
                if ((Math.Abs(toggle.Top - above.Top - Scaled(Row)) > 1 || Math.Abs(toggle.Top - time.Top) > 1 || toggle.Left != checkIns.Left || toggle.Right > time.Left)) return "a care row is out of place";
                above = toggle;
            }
            if (Hidden(careEdit) || !careEdit.TabStop || !careEdit.Enabled || careEdit.Dimmed != !neonApp.CheckIns) return "Edit check-in lines has the wrong view or dimming";
            if (!(careEdit.AccessibleName ?? "").StartsWith("Check in on me: ", StringComparison.Ordinal)) return "Edit check-in lines has lost its parent name";
            // Mood & Actions' subtitle is the row under the check-ins.
            if ((careEdit.Top < above.Bottom || careEdit.Bottom > moodTitle.Top || careEdit.Left != checkIns.Left)) return "Edit check-in lines is out of place";
            string tip = checkIns.AccessibleDescription ?? "";
            foreach (string kind in new[] { "visits", "attention", "cheers", "busy-PC", "water", "stretch", "look away", "sleep", "meals", "game breaks", "boredom" })
                if (!tip.Contains(kind)) return "Check in on me's tip missed " + kind;
            return null;
        }

        internal long CareLight()
        {
            List<Control> rows = new List<Control>();
            rows.AddRange(careToggles);
            rows.AddRange(careTimes);
            rows.Add(careEdit);
            long light = 0;
            foreach (Control row in rows)
                using (Bitmap paper = new Bitmap(row.Width, row.Height))
                {
                    row.DrawToBitmap(paper, row.ClientRectangle);
                    for (int y = 0; y < paper.Height; y++)
                        for (int x = 0; x < paper.Width; x++)
                        {
                            Color ink = paper.GetPixel(x, y);
                            light += ink.R + ink.G + ink.B;
                        }
                }
            return light;
        }

        internal void PickCareTime(CareKind kind, int time)
        {
            CareChoices(kind);
            foreach (ToolStripMenuItem carePick in careMenu.Items)
                if (carePick.Text == CareTimeName(kind, time)) { carePick.PerformClick(); break; }
            careMenu.Close();
        }
        internal bool ClipsShown { get { return clipGames.Checked; } }

        internal void FlipClips() { clipGames.Checked = !clipGames.Checked; }

        internal bool ReactionsShown { get { return liveReactions.Checked; } }

        internal void FlipReactions() { liveReactions.Checked = !liveReactions.Checked; }

        internal bool GameSoundsShown { get { return gameSounds.Checked; } }

        internal void FlipGameSounds() { gameSounds.Checked = !gameSounds.Checked; }
        internal bool TalkFullScreenShown { get { return talkFullScreen.Checked; } }

        internal bool ClipMomentsShown { get { return clipMoments.Checked; } }

        internal bool ClipsFolderShown { get { return clipsFolder != null && clipsFolder.Parent != null; } }

        internal bool ClipsSectionShown { get { return paged && clipHead.Left < Far; } }

        internal void CheckDisplayDeferral(Action<bool> fullscreen)
        {
            Func<Screen, float> readWas = Panels.Read;
            int queries = 0;
            FormWindowState state = WindowState;
            bool restored = false;
            Screen screen = Screen.FromControl(this);
            EventHandler focused = delegate
            {
                if (WindowState != FormWindowState.Normal) return;
                fullscreen(false);
                Wanted();
                if (!restoringFullScreen || Panels.Shrink(screen, restoringFullScreen || neonApp.FullScreenDisplay) != 1f || queries != 1)
                    throw new Exception("Restoring Mainframe forgot the fullscreen game when focus changed.");
                restored = true;
            };
            try
            {
                Panels.Forget();
                Panels.Read = delegate { queries++; return 1.5f; };
                if (Panels.Shrink(screen, true) != 1f || queries != 0) throw new Exception("Fullscreen Mainframe queried a cold display driver.");
                if (Panels.Shrink(screen, false) != 1.5f || queries != 1 || Panels.Shrink(screen, true) != 1.5f || queries != 1) throw new Exception("Mainframe did not reuse its cached panel scale.");
                Panels.Forget();
                if (Panels.Shrink(screen, true) != 1f || queries != 1) throw new Exception("A display change queried the driver while fullscreen.");
                fullscreen(true);
                WindowState = FormWindowState.Minimized;
                Resize += focused;
                Restore();
                Resize -= focused;
                if (!restored || restoringFullScreen) throw new Exception("Mainframe did not hold and release its fullscreen restore guard.");
                if (Panels.Shrink(screen, neonApp.FullScreenDisplay) != 1.5f || queries != 2) throw new Exception("Mainframe did not resume panel queries after restoring.");
            }
            finally { Resize -= focused; fullscreen(false); WindowState = state; Panels.Read = readWas; Panels.Forget(); }
        }

        internal void PickClipOptions(int seconds, int fps, int resolution, int mbps)
        {
            clipLength.Slide(Array.IndexOf(ClipSettings.Lengths, seconds));
            clipRate.Slide(Array.IndexOf(ClipSettings.Rates, fps));
            clipSize.Slide(Array.IndexOf(ClipSettings.Sizes, resolution));
            clipBits.Slide(Array.IndexOf(ClipSettings.Bitrates, mbps));
        }

        internal void ShowClipSection() { ScrollPage(pageScroll + (int)Math.Floor((clipHead.Top - Scaled(12)) / Unit())); }

        internal void FlipClipMoments() { clipMoments.Checked = !clipMoments.Checked; }

        internal bool ElevenShown { get { return voiceRow == 3 && cloudName == Eleven && voiceRungs[3].Checked && !voiceRungs[0].Checked && !voiceRungs[1].Checked && !voiceRungs[2].Checked; } }

        // The VOICE row picked, what its two rows show and how far the rest folds up, for the smoke test.
        internal string VoiceTierStatus
        {
            get
            {
                string[] names = { "OFF", "PREBUILT LOCAL", "CUSTOM LOCAL", "CLOUD VOICE" };
                bool elevenLabs = voiceRow == 3 && cloudName == Eleven;
                return names[voiceRow] + " | " + (voiceRow != 3 ? "-" : elevenLabs ? "key" : cloudName) + " | " + (voiceRow == 1 ? "free voice" : voiceRow == 2 ? "voice model" : elevenLabs && keySaved ? "voice id" : "-") + " | fold " + arrangedFold;
            }
        }

        // A control as an overlap names it: its text, or its kind and place when it has none.
        private static string Named(Control control) { return (control.Text.Length > 0 ? control.Text : control.GetType().Name) + " (" + control.AccessibleName + ") " + control.Bounds; }

        // Which page list each control is in, read once for a whole pass: the first list holding it, as OffPage reads them.
        private Dictionary<Control, int> PageLists()
        {
            Dictionary<Control, int> of = new Dictionary<Control, int>();
            List<KeyValuePair<Control, int>>[] lists = { mainLeft, pageLeft, modLeft, setupLeft, toolLeft, petLeft };
            for (int k = lists.Length - 1; k >= 0; k--) foreach (KeyValuePair<Control, int> entry in lists[k]) of[entry.Key] = k;
            return of;
        }

        // OffPage and Hidden over that read: one look-up a control, not six lists scanned for it and each of its parents.
        private bool OffPage(Control control, Dictionary<Control, int> of)
        {
            int list;
            if (!of.TryGetValue(control, out list)) return false;
            bool main = !paged && !modded && !setuped;
            switch (list)
            {
                case 0: return neonPart.Contains(control) ? !main : !setuped;
                case 1: return !paged || !ShowsInGroup(control);
                case 2: return !modded;
                case 3: return !setuped || !control.Visible;
                case 4: return !main || petShown || !control.Visible;
                default: return !main || !petShown || !control.Visible;
            }
        }

        private bool Hidden(Control control, Dictionary<Control, int> of)
        {
            for (Control top = control; top != null && top != this; top = top.Parent)
                if (OffPage(top, of)) return true;
            return false;
        }

        // The controls an overlap is looked for among: shown, on the page showing, and not an empty label. Asked once a
        // control, not once a pair, so a page of hundreds of rows is measured in a moment on a slow PC too.
        private List<Control> ShownForOverlap()
        {
            List<Control> shown = new List<Control>();
            Dictionary<Control, int> of = PageLists();
            foreach (Control control in Controls)
                if (control.Visible && !(control is Label && control.Text.Length == 0) && !(control is Head && ((Head)control).Wordless) && !Hidden(control, of)) shown.Add(control);
            return shown;
        }

        // The first two shown controls that overlap, or -1. Each one's box is read once, the title row and the scrolled rows
        // looked up in sets, and a pair's boxes tried before anything else.
        private int[] FirstOverlap(List<Control> shown)
        {
            HashSet<Control> title = new HashSet<Control>(titleRow), rows = new HashSet<Control>(scrolled);
            Rectangle[] box = new Rectangle[shown.Count];
            for (int i = 0; i < shown.Count; i++) box[i] = shown[i].Bounds;
            bool band = titleBand.Visible;
            int bandBottom = titleBand.Bottom;
            for (int i = 0; i < shown.Count; i++)
                for (int j = i + 1; j < shown.Count; j++)
                {
                    if (!box[i].IntersectsWith(box[j])) continue;
                    Control a = shown[i], b = shown[j];
                    // A page row scrolled under her title bar is covered by its band, not overlapping its keys.
                    if (band && title.Contains(a) != title.Contains(b) && (rows.Contains(a) || rows.Contains(b)) && Math.Min(box[i].Top, box[j].Top) < bandBottom) continue;
                    return new[] { i, j };
                }
            return null;
        }

        internal string Overlap()
        {
            List<Control> shown = ShownForOverlap();
            int[] pair = FirstOverlap(shown);
            return pair == null ? null : Named(shown[pair[0]]) + " / " + Named(shown[pair[1]]);
        }

        internal string TextFits()
        {
            using (Bitmap paper = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(paper)) return TextFits(graphics);
        }

        private string TextFits(Graphics graphics)
        {
            List<KeyValuePair<string, Rectangle>> text = new List<KeyValuePair<string, Rectangle>>();
            foreach (Control control in Controls)
            {
                if (Hidden(control)) continue;
                string problem = CheckText(graphics, control, Point.Empty, text, control.Visible);
                if (problem != null) return problem;
            }
            for (int first = 0; first < text.Count; first++)
                for (int second = first + 1; second < text.Count; second++)
                    if (text[first].Value.IntersectsWith(text[second].Value)) return text[first].Key + " " + text[first].Value + " overlaps " + text[second].Key + " " + text[second].Value + " by " + Rectangle.Intersect(text[first].Value, text[second].Value);
            return null;
        }

        private static string CheckText(Graphics graphics, Control control, Point origin, List<KeyValuePair<string, Rectangle>> text, bool shown)
        {
            Point at = new Point(origin.X + control.Left, origin.Y + control.Top);
            string said = control.Text.Replace("\n", " ");
            string name = control.GetType().Name + (said.Length == 0 ? "" : " \"" + (said.Length > 40 ? said.Substring(0, 40) + "..." : said) + "\"") + " at " + at.X + "," + at.Y;
            // A band that keeps its name but shows none, as MAIN's, has no words to fit or overlap.
            if (control is Head && ((Head)control).Wordless) return null;
            List<KeyValuePair<string, Rectangle>> visible = shown ? text : null;
            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            Rectangle area = control.ClientRectangle;
            float scale = ScaleOf(control);
            string problem = null;
            Entry entry = control as Entry;
            Rung rung = control as Rung;
            Toggle toggle = control as Toggle;
            Slider slider = control as Slider;
            Key key = control as Key;
            Label label = control as Label;
            TextBox box = control as TextBox;
            if (entry != null)
            {
                problem = FitsText(graphics, entry.Cue, entry.Box.Font, entry.Box.Bounds, flags, at, name + " cue", visible);
            }
            else if (box != null)
            {
                Size line = TextRenderer.MeasureText(graphics, "Mg", box.Font, Size.Empty, flags);
                if (line.Height > box.Height || !box.Parent.ClientRectangle.Contains(box.Bounds)) problem = name + " clips the input line";
            }
            else if (rung != null)
            {
                int left = (int)(24 * scale);
                problem = FitsText(graphics, rung.Text, rung.Font, new Rectangle(left, 0, rung.Width - left, rung.Height), flags, at, name + " name", visible);
                int rungAfter = left + TextRenderer.MeasureText(graphics, rung.Text, rung.Font, Size.Empty, flags).Width + (int)(8 * scale);
                if (problem == null) problem = FitsText(graphics, rung.Hint, rung.HintFont ?? rung.Font, new Rectangle(rungAfter, 0, Math.Max(0, rung.Width - rungAfter), rung.Height), flags, at, name + " hint", visible);
                if (problem == null) problem = FitsText(graphics, rung.Flag, rung.FlagFont ?? rung.Font, new Rectangle(0, 0, rung.Width - (int)(6 * scale), rung.Height), flags | TextFormatFlags.Right, at, name + " flag", visible);
            }
            else if (toggle != null)
            {
                problem = FitsText(graphics, toggle.Text, toggle.Font, new Rectangle(0, 0, toggle.NameRoom, toggle.Height), flags, at, name + " name", visible);
                float line = Math.Max(1f, scale), wide = toggle.Pair * scale, gap = 4 * scale, half = (wide - gap) / 2, start = toggle.Width - wide;
                using (Font small = toggle.SmallFont())
                {
                    if (problem == null) problem = FitsText(graphics, "OFF", small, Rectangle.Round(new RectangleF(start + line / 2, line / 2, half - line, toggle.Height - line)), flags | TextFormatFlags.HorizontalCenter, at, name + " off", visible);
                    if (problem == null) problem = FitsText(graphics, "ON", small, Rectangle.Round(new RectangleF(start + half + gap + line / 2, line / 2, half - line, toggle.Height - line)), flags | TextFormatFlags.HorizontalCenter, at, name + " on", visible);
                }
                if (toggle.Hint != null && problem == null)
                {
                    int toggleAfter = TextRenderer.MeasureText(graphics, toggle.Text, toggle.Font, Size.Empty, flags).Width + (int)(10 * scale);
                    Font hintFont = toggle.HintFont ?? toggle.Font;
                    if (toggleAfter + TextRenderer.MeasureText(graphics, toggle.Hint, hintFont, Size.Empty, flags).Width <= toggle.NameRoom)
                        problem = FitsText(graphics, toggle.Hint, hintFont, new Rectangle(toggleAfter, 0, toggle.NameRoom - toggleAfter, toggle.Height), flags, at, name + " hint", visible);
                }
            }
            else if (slider != null)
            {
                int reach = slider.Stepper ? (int)(26 * scale) : 0;
                area = new Rectangle(reach, 0, slider.Width - 2 * reach, slider.Stepper ? (int)(slider.Height - 4 * scale) : slider.Height);
                problem = FitsText(graphics, slider.Shown, slider.Font, area, flags | TextFormatFlags.HorizontalCenter, at, name, visible);
                foreach (string choice in slider.Choices)
                {
                    if (problem != null) break;
                    problem = FitsText(graphics, choice, slider.Font, area, flags, at, name + " choice", null);
                }
            }
            else if (key != null)
            {
                if (key.Ellipsis) flags |= TextFormatFlags.EndEllipsis;
                if (key.Chevron) area = new Rectangle((int)(10 * scale), 0, key.Width - (int)(32 * scale), key.Height);
                problem = FitsText(graphics, key.Text, key.Font, area, flags | (key.Chevron ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter), at, name, visible);
            }
            else if (label != null)
            {
                Head head = label as Head;
                string words = head != null ? head.Shown : label.Text;
                TextFormatFlags labelFlags = TextFormatFlags.NoPrefix | (head != null ? TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter : TextFormatFlags.WordBreak);
                if (label.AutoEllipsis) labelFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                if (label.TextAlign == ContentAlignment.MiddleRight) labelFlags |= TextFormatFlags.Right | TextFormatFlags.VerticalCenter;
                problem = FitsText(graphics, words, label.Font, area, labelFlags, at, name, visible);
            }
            if (problem != null) return problem;
            foreach (Control child in control.Controls)
            {
                problem = CheckText(graphics, child, at, text, shown && child.Visible);
                if (problem != null) return problem;
            }
            return null;
        }

        private static string FitsText(Graphics graphics, string words, Font font, Rectangle area, TextFormatFlags flags, Point origin, string name, List<KeyValuePair<string, Rectangle>> text)
        {
            if (string.IsNullOrEmpty(words)) return null;
            Size proposed = (flags & (TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis)) != 0 ? new Size(Math.Max(1, area.Width), int.MaxValue) : Size.Empty;
            Size measured = TextRenderer.MeasureText(graphics, words, font, proposed, flags);
            if ((flags & TextFormatFlags.EndEllipsis) != 0) measured.Width = Math.Min(measured.Width, area.Width);
            if (measured.Width > area.Width || measured.Height > area.Height) return name + " (\"" + (words.Length > 40 ? words.Substring(0, 40) + "..." : words) + "\") needs " + measured.Width + "x" + measured.Height + " in " + area.Width + "x" + area.Height;
            int x = area.X, y = area.Y;
            if ((flags & TextFormatFlags.Right) != 0) x += area.Width - measured.Width;
            else if ((flags & TextFormatFlags.HorizontalCenter) != 0) x += (area.Width - measured.Width) / 2;
            if ((flags & TextFormatFlags.VerticalCenter) != 0) y += (area.Height - measured.Height) / 2;
            if (text != null) text.Add(new KeyValuePair<string, Rectangle>(name, new Rectangle(origin.X + x, origin.Y + y, measured.Width, measured.Height)));
            return null;
        }

        // A settings control that pokes out past the page's edge, or null.
        internal string Outside()
        {
            Rectangle page = PageArea;
            foreach (KeyValuePair<Control, int> entry in pageLeft)
            {
                Control control = entry.Key;
                if (!control.Visible || (control is Label && control.Text.Length == 0)) continue;
                if (!page.Contains(control.Bounds)) return control.Text.Length > 0 ? control.Text : control.AccessibleName;
            }
            return null;
        }

        // The whole settings page, scrolled or not, in the window's own px.
        private Rectangle PageArea { get { return paged ? new Rectangle(0, -Scaled(pageScroll), Math.Max(ClientSize.Width, Scaled(Wide + Column)), Math.Max(ClientSize.Height, Scaled(PageNow))) : ClientRectangle; } }

        // True when Windows made the window narrower than the page it lays out, like a 1024-wide desktop at 150%.
        internal bool PageClamped { get { return ClientSize.Width < Scaled(paged ? Wide + Column : Wide); } }

        // Settings on a short screen: how much shows (or whole) and whether the rims hold her frame together.
        internal string ScrollStatus { get { return (paged && pageView < ScrollNow ? pageView + " tall" : "whole") + " | " + (topRim.Visible && bottomRim.Visible ? "rims" : "-"); } }

        internal int Scrolled { get { return pageScroll; } }

        internal bool Gliding { get { return glide.Enabled; } }

        internal int ScrollMost { get { return Math.Max(0, ScrollNow - pageView); } }

        internal int BackTop { get { return more.Top; } }

        internal bool HideKeyShows { get { return ClientRectangle.Contains(hideKeys.Bounds) && ClientRectangle.Contains(quietKeys.Bounds); } }

        internal int Px(int value) { return Scaled(value); }

        // DrawToBitmap paints child controls bottom to top, so a screenshot draws the rims again over what's under them, as the screen does.
        internal void DrawRims(Bitmap panel)
        {
            foreach (Rim rim in new[] { topRim, bottomRim })
            {
                if (!rim.Visible) continue;
                using (Bitmap strip = new Bitmap(rim.Width, rim.Height))
                using (Graphics graphics = Graphics.FromImage(panel))
                {
                    rim.DrawToBitmap(strip, new Rectangle(Point.Empty, rim.Size));
                    graphics.DrawImageUnscaled(strip, rim.Location);
                }
            }
        }

        // Turns the mouse wheel over the perch slider, so it reaches the page the way a real wheel does.
        internal void Wheel(int notches, bool settle = true)
        {
            Point at = perchFps.PointToScreen(new Point(perchFps.Width / 2, perchFps.Height / 2));
            for (int i = 0; i < Math.Abs(notches); i++)
                Native.SendMessage(perchFps.Handle, 0x020A, new IntPtr((notches > 0 ? 120 : -120) << 16), new IntPtr((at.Y << 16) | (at.X & 0xFFFF)));
            if (settle) Settle();
        }

        // Tabs through Settings from Back and names the first control that gets focus without all of it showing, or null.
        internal string TabShows(out string limit)
        {
            limit = null;
            Restore();
            if (Control.MouseButtons != MouseButtons.None) { limit = "a mouse button is held"; return null; }
            if (!more.Focus() || !more.Focused) { limit = "Windows did not give Settings keyboard focus"; return null; }
            Control from = more;
            bool keys = false;
            for (int i = 0; i < 160; i++)
            {
                if (Control.MouseButtons != MouseButtons.None) { limit = "a mouse button was pressed during the Tab walk"; return null; }
                if (!ContainsFocus) { limit = "Settings lost keyboard focus during the Tab walk"; return null; }
                if (!SelectNextControl(from, true, true, true, true)) break;
                Control at = ActiveControl;
                if (!ContainsFocus) { limit = "Settings lost keyboard focus during the Tab walk"; return null; }
                if (at == null || at == from || at == more) break;
                if (!at.ContainsFocus) return "Tab selected a control without moving keyboard focus";
                Control whole = at;
                while (whole.Parent != this) whole = whole.Parent;
                if (!ClientRectangle.Contains(whole.Bounds)) return "Tab reached " + (whole.AccessibleName ?? whole.Text) + " half off the screen";
                keys = keys || whole == quietKeys;
                from = at;
            }
            if (!more.Focus() || !more.Focused) { limit = "Windows did not return keyboard focus to Back"; return null; }
            return keys ? null : "Tab never reached the quiet key";
        }

        internal string VoiceStyleStatus { get { return pitchName.Text + " | " + paceName.Text + " | " + robotName.Text + " | " + glitchName.Text; } }

        // Drags one of her voice's sliders and lets go there, as they would: 0 pitch, 1 speed, 2 glitch, 3 robot.
        internal void SlideVoice(int which, int index) { (which == 0 ? pitchSlider : which == 1 ? paceSlider : which == 2 ? glitchSlider : robotSlider).Slide(index); }
        // For her checks: where her voice sliders sit, and whether the page is being synced so their moves are ignored.
        internal string VoiceSlidersAt { get { return "pitch at " + pitchSlider.Value + ", pace at " + paceSlider.Value + (syncing ? ", syncing" : ""); } }

        internal string GapShown { get { return gapName.Text; } }

        internal void SlideGap(int steps) { Press(gap, steps); }

        // Arrow keys on a slider, the way they'd press them.
        private static void Press(Slider slider, int steps) { slider.Focus(); for (int i = 0; i < Math.Abs(steps); i++) { KeyEventArgs press = new KeyEventArgs(steps > 0 ? Keys.Right : Keys.Left); typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(slider, new object[] { press }); } }

        internal void Searching()
        {
            brainName.Text = "Looking for a brain...";
            brainNote.Text = "";
            modelMenu.Items.Clear();
            menuRemote = null;
            menuModels = null;
            models.Visible = false;
            hint.Visible = false;
            Arrange(false);
        }

        internal void ShowOllama(string[] installed, string chosen)
        {
            brainName.Text = "Ollama · " + chosen;
            brainNote.Text = "Running on this PC";
            models.Text = chosen;
            models.Visible = true;
            hint.Visible = false;
            lastInstalled = installed;
            LocalMenu(chosen, null);
            Arrange(false);
        }

        internal void ShowServers(List<Cloud> servers, string[] installed, Pick local)
        {
            lastServers = servers;
            lastInstalled = installed;
            lastLocal = local;
        }

        private void LocalMenu(string chosen, Cloud remote)
        {
            menuRemote = null;
            modelMenu.Items.Clear();
            foreach (string name in lastInstalled ?? new string[0])
            {
                string pick = name;
                ToolStripMenuItem item = new ToolStripMenuItem("Ollama · " + name, null, delegate { neonApp.ChooseLocalBrain(null, pick, null); ShowOllama(lastInstalled, pick); });
                item.Checked = remote == null && name == chosen;
                item.ToolTipText = Brain.ProgramTip("Ollama");
                modelMenu.Items.Add(item);
            }
            if (lastLocal != null) modelMenu.Items.Add(Choice("Built-in · " + lastLocal.Name, remote == null && chosen == lastLocal.Name, delegate { neonApp.ChooseLocalBrain(null, lastLocal.Name, lastLocal); ShowLocal(lastLocal); }));
            List<Cloud> listed = new List<Cloud>(lastServers);
            if (remote != null && !listed.Exists(candidate => candidate.Source == remote.Source)) listed.Add(remote);
            foreach (Cloud server in listed)
            {
                Cloud pick = new Cloud(server.Port, server.Model, server.Host);
                ToolStripMenuItem served = Choice(pick.Name + " · " + pick.Model, remote != null && remote.Source == pick.Source, delegate { neonApp.ChooseLocalBrain(pick, pick.Model, null); ShowCloud(pick, null); });
                served.ToolTipText = Brain.ProgramTip(pick.Name);
                modelMenu.Items.Add(served);
            }
        }

        internal string[] BrainChoices { get { List<string> choices = new List<string>(); foreach (ToolStripItem item in modelMenu.Items) choices.Add(item.Text); return choices.ToArray(); } }

        internal static string WindowsTongueChoice { get { return "Windows voice for " + Brain.Language + " (robotic)"; } }

        internal void ShowProvider(string address, bool keyed, string model, string[] found)
        {
            brainName.Text = "My provider" + (model == null ? "" : " · " + model);
            brainNote.Text = keyed ? "Using your provider with a key" : "Using your server with no key";
            models.Text = model;
            models.Visible = model != null;
            hint.Visible = false;
            menuRemote = null;
            menuModels = null;
            List<ToolStripItem> choices = new List<ToolStripItem>();
            foreach (string name in found ?? new string[0])
            {
                string pick = name;
                choices.Add(Choice(pick, pick == model, delegate { neonApp.ChooseProviderModel(address, pick, found); }));
            }
            modelMenu.SuspendLayout();
            modelMenu.Items.Clear();
            modelMenu.Items.AddRange(choices.ToArray());
            modelMenu.ResumeLayout();
            Arrange(false);
        }

        // Made once and kept: closing it hides it, so each open only refills it. A new zoom makes it again at that size.
        internal void OpenProvider()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeProvider();
            providerSheet.Fill();
            if (!providerSheet.Visible) providerSheet.Show(this);
            else providerSheet.Activate();
            if (took.ElapsedMilliseconds > 150) Brain.Log("mainframe", took.ElapsedMilliseconds, "The Brain provider window took " + took.ElapsedMilliseconds + " ms to open.");
        }

        private void MakeProvider()
        {
            if (providerSheet != null && !providerSheet.IsDisposed && providerSheet.Zoom != zoom) { providerSheet.Dispose(); providerSheet = null; }
            if (providerSheet == null || providerSheet.IsDisposed) providerSheet = new ProviderSheet(this, SheetZoom(Wide, 484));
        }

        internal void ProviderProblem(string text)
        {
            if (providerSheet != null && !providerSheet.IsDisposed) providerSheet.Say(text);
            ShowProblem(text);
        }

        internal void TypeProvider(string address, string key) { providerSheet.Type(address, key); }

        internal void ConnectProvider() { providerSheet.Connect(); }

        internal string ProviderNote { get { return providerSheet == null || providerSheet.IsDisposed ? "" : providerSheet.Status; } }

        internal bool ProviderMaskedAndEmpty { get { return providerSheet != null && !providerSheet.IsDisposed && providerSheet.MaskedAndEmpty; } }

        internal bool ProviderSavedEnabled { get { return providerSheet != null && !providerSheet.IsDisposed && providerSheet.SavedEnabled; } }

        internal void PressProvider(string button) { providerSheet.Press(button); }

        internal void CloseProvider() { if (providerSheet != null && !providerSheet.IsDisposed) providerSheet.Hide(); }

        internal string ProviderAt(float zoom)
        {
            using (ProviderSheet drawn = new ProviderSheet(this, zoom))
            {
                drawn.Fill();
                drawn.Show(this);
                foreach (string status in new[] { "Provider forgotten.", "That address doesn't work. Try https://... or http://localhost:1234.", "Use https:// for a provider elsewhere. A key over plain http isn't safe.", "Stopped using it. Couldn't remove the saved provider." })
                {
                    drawn.Say(status);
                    string problem = drawn.Crowded();
                    if (problem != null) return problem;
                }
                return null;
            }
        }

        // For the smoke test, what a 100% screen can still fail: provider and voice sheets grow their boxes and text
        // with this Mainframe size, the voice sheet's menus hold their own fonts, and a 1.5x denser screen grows them.
        // Null when it holds.
        internal string SheetsAt(float zoom)
        {
            using (ServerSheet server = new ServerSheet(this, zoom))
            using (ProviderSheet provider = new ProviderSheet(this, zoom))
            {
                server.Fill(false, null);
                provider.Fill();
                server.Show(this);
                provider.Show(this);
                if (!server.ScaledToScreen) return "The voice panel's boxes didn't grow with the Mainframe's size.";
                if (Math.Abs(((Control)provider.AcceptButton).Width - 104 * ScaleOf(provider)) > 1) return "The provider sheet's Connect didn't grow with the Mainframe's size.";
                string crowded = provider.Crowded();
                if (crowded != null) return "The provider sheet is crowded: " + crowded;
                ContextMenuStrip[] menus = server.Menus;
                float size = Points(server.Font);
                foreach (ContextMenuStrip menu in menus)
                    if (Math.Abs(Points(menu.Font) - size) > 0.1f || ReferenceEquals(menu.Font, server.Font)) return "A voice panel menu doesn't hold its own copy of the panel's font.";
                if (ReferenceEquals(menus[0].Font, menus[1].Font)) return "The voice panel's menus share one font.";
                int dpi = Native.GetDpiForWindow(server.Handle);
                if (dpi <= 0) return "The voice panel has no screen DPI.";
                int denser = (int)Math.Round(dpi * 1.5f);
                IntPtr suggested = Marshal.AllocHGlobal(16);
                try
                {
                    Marshal.Copy(new[] { server.Left, server.Top, server.Left + (int)Math.Round(server.Width * 1.5f), server.Top + (int)Math.Round(server.Height * 1.5f) }, 0, suggested, 4);
                    Native.SendMessage(server.Handle, 0x02E0, new IntPtr(denser | (denser << 16)), suggested);
                }
                finally { Marshal.FreeHGlobal(suggested); }
                if (Math.Abs(Points(server.Font) - size * 1.5f) > 0.1f) return "The voice panel's text didn't follow a denser screen.";
                foreach (ContextMenuStrip menu in menus)
                    if (Math.Abs(Points(menu.Font) - size * 1.5f) > 0.1f) return "A voice panel menu didn't follow a denser screen.";
                return null;
            }
        }

        internal void PickBrain(int index) { ((ToolStripMenuItem)modelMenu.Items[index]).PerformClick(); }

        // Thinking follows the brain she's on, so a new brain or model refills its row. A dropdown under its key; an
        // empty one still opens saying so, and a slow open is logged as filling against drawing.
        private void ShowTimed(ContextMenuStrip menu, Control under, string named)
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            long filled = -1;
            System.ComponentModel.CancelEventHandler opening = null;
            opening = delegate { filled = took.ElapsedMilliseconds; };
            EventHandler opened = null;
            opened = delegate
            {
                menu.Opened -= opened;
                long shown = took.ElapsedMilliseconds;
                if (shown > 150) Brain.Log("mainframe", shown, "The " + named + " list took " + shown + " ms to open, " + (filled < 0 ? "?" : filled.ToString()) + " ms of it before filling, " + menu.Items.Count + " rows.");
            };
            menu.Opening += opening;
            menu.Opened += opened;
            try
            {
                if (menu.Items.Count == 0 && menu != fallbackMenu)
                {
                    ToolStripMenuItem none = new ToolStripMenuItem("Nothing listed yet. Press Refresh.");
                    none.Enabled = false;
                    menu.Items.Add(none);
                }
                menu.Show(under, new Point(0, under.Height));
            }
            finally { menu.Opening -= opening; }
        }

        // The list comes from her library, so it opens at once; opened while Refresh is still looking, it spins and
        // fills in. Rows built from the same library and pick are kept rather than rebuilt.
        private string fallbackRowsFrom;

        private void FillFallback()
        {
            if (neonApp.FallbackLooking)
            {
                fallbackRowsFrom = null;
                fallbackMenu.Items.Clear();
                fallbackMenu.Items.Add(new Spinning("Looking for brains on this PC"));
                return;
            }
            string[] library = neonApp.FallbackLibrary;
            string from = string.Join("\n", library) + "|" + neonApp.FallbackBrain;
            if (from == fallbackRowsFrom && fallbackMenu.Items.Count > 0) return;
            fallbackRowsFrom = from;
            fallbackMenu.SuspendLayout();
            try
            {
                fallbackMenu.Items.Clear();
                FillFallbackRows(library);
            }
            finally { fallbackMenu.ResumeLayout(); }
        }

        private void RefreshFallback()
        {
            if (neonApp.FallbackLooking) return;
            neonApp.RefreshFallbackLibrary();
            ShowFallbackRefresh();
        }

        // Called when a look ends: the key says what it found, and an open list takes the new rows.
        internal void FallbackLooked()
        {
            ShowFallbackRefresh();
            fallbackRowsFrom = null;
            if (fallbackMenu.Visible) ShowFallback(neonApp.FallbackLibrary);
        }

        private void ShowFallbackRefresh()
        {
            if (fallbackRefresh == null) return;
            int found = neonApp.FallbackLibrary.Length;
            fallbackRefresh.Text = neonApp.FallbackLooking ? "Looking..." : found == 0 ? "Refresh" : "Refresh · " + found + " found";
            fallbackRefresh.Invalidate();
            if (refreshAll == null) return;
            refreshAll.Text = neonApp.FallbackLooking ? "Looking..." : found == 0 ? "Refresh providers" : "Refresh providers · " + found + " found";
            refreshAll.Invalidate();
        }

        private void ShowFallback(string[] found)
        {
            fallbackMenu.SuspendLayout();
            List<ToolStripItem> gone = new List<ToolStripItem>();
            foreach (ToolStripItem was in fallbackMenu.Items) gone.Add(was);
            foreach (ToolStripItem was in gone) { fallbackMenu.Items.Remove(was); was.Dispose(); }
            try { FillFallbackRows(found); }
            finally { fallbackMenu.ResumeLayout(); fallbackMenu.PerformLayout(); }
        }

        // All the rows in one go: added one at a time, the menu is laid out again and its corners cut again after each.
        private void FillFallbackRows(string[] found)
        {
            string picked = neonApp.FallbackBrain;
            if (found.Length == 0)
            {
                fallbackMenu.Items.Add(Choice("Install a local backup", false, delegate { neonApp.SetUpBrain(); }));
                return;
            }
            List<ToolStripItem> rows = new List<ToolStripItem>();
            rows.Add(Choice("None", string.IsNullOrEmpty(picked), delegate { neonApp.SetFallbackBrain(null); }));
            foreach (string one in found)
            {
                string brain = one;
                rows.Add(Choice(Companion.FallbackLabel(brain), brain == picked, delegate { neonApp.SetFallbackBrain(brain); }));
            }
            fallbackMenu.Items.AddRange(rows.ToArray());
        }

        private void FillThinking()
        {
            int level = neonApp.ThinkingLevel;
            thinkingLevel.Text = ThinkingLevels.Names[level];
            for (int i = 0; i < thinkingMenu.Items.Count; i++)
            {
                ToolStripMenuItem row = (ToolStripMenuItem)thinkingMenu.Items[i];
                string why = neonApp.ThinkingWhy(i);
                string text = why == null ? ThinkingLevels.Names[i] : ThinkingLevels.Names[i] + " · " + why;
                if (row.Text != text) row.Text = text;
                row.Enabled = why == null;
                row.Checked = i == level;
            }
            thinkingLevel.Invalidate();
            thinkingExtra.Text = neonApp.ThinkingExtra == null ? "Add" : "Edit";
            thinkingExtra.Enabled = neonApp.ThinkingOpen;
            thinkingExtra.Invalidate();
            if (thinkingSheet != null && !thinkingSheet.IsDisposed && thinkingSheet.Source != neonApp.ThinkingSource) thinkingSheet.Fill();
        }

        internal void OpenThinkingExtra()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeThinking();
            thinkingSheet.Fill();
            if (!thinkingSheet.Visible) thinkingSheet.Show(this);
            else thinkingSheet.Activate();
            Timed(took, "Thinking");
        }

        private void MakeThinking()
        {
            if (thinkingSheet != null && !thinkingSheet.IsDisposed && thinkingSheet.Zoom != zoom) { thinkingSheet.Dispose(); thinkingSheet = null; }
            if (thinkingSheet == null || thinkingSheet.IsDisposed) thinkingSheet = Kept(new ThinkingSheet(this, SheetZoom(Wide, 356)));
        }

        internal string ThinkingShown { get { return thinkingLevel.Text; } }
        internal string ThinkingRow(int level) { return thinkingMenu.Items[level].Text; }
        internal bool ThinkingRowOpen(int level) { return thinkingMenu.Items[level].Enabled; }
        internal void PickThinking(int level) { ((ToolStripMenuItem)thinkingMenu.Items[level]).PerformClick(); }
        internal string ThinkingExtraKey { get { return thinkingExtra.Text; } }
        internal bool ThinkingExtraOpen { get { return thinkingExtra.Enabled; } }
        internal bool ThinkingTip { get { return hints.ContainsKey(thinkingLevel) && hints.ContainsKey(thinkingExtra); } }
        internal void TypeThinkingExtra(string text) { thinkingSheet.Type(text); }
        internal void SaveThinkingExtra() { thinkingSheet.Save(); }
        internal string ThinkingExtraNote { get { return thinkingSheet == null || thinkingSheet.IsDisposed ? "" : thinkingSheet.Status; } }
        internal string ThinkingExtraCrowded { get { return thinkingSheet.Crowded(); } }
        internal void CloseThinkingExtra() { if (thinkingSheet != null && !thinkingSheet.IsDisposed) thinkingSheet.Close(); }

        // The cloud brain and list her model menu was last built from.
        private Cloud menuRemote;
        private string[] menuModels;

        internal void ShowCloud(Cloud remote, List<string> found)
        {
            brainName.Text = remote.Name + (remote.Model == null ? "" : " · " + remote.Model);
            brainNote.Text = remote.Code ? remote.CodeNote : remote.Kind == "local" ? "Running on this PC · :" + remote.Port : remote.Kind == "nvidia" ? NvidiaNote
                : remote.Plan ? "Using your " + Plans.Plan(remote.Kind) + " · " + remote.Name + " on this PC" : "Using your " + remote.Company + " key";
            models.Text = remote.Code ? "Claude Haiku 5.5" : remote.Plan ? Plans.Shown(remote.Kind, remote.Model) : remote.Model;
            models.Visible = remote.Model != null;
            hint.Visible = false;
            if (remote.Kind == "local") { LocalMenu(null, remote); Arrange(false); return; }
            // OpenRouter and NVIDIA list hundreds of models, and adding them one at a time relaid the menu each time,
            // freezing it for seconds (NoxEterna, Mika). The same list only moves its tick; a new one goes in all at
            // once.
            string[] listed = (remote.Code ? new List<string> { Brain.Fastest } : found ?? (remote.Model == null ? new List<string>() : new List<string> { remote.Model })).ToArray();
            if (remote == menuRemote && menuModels != null && modelMenu.Items.Count == listed.Length && System.Linq.Enumerable.SequenceEqual(menuModels, listed))
            {
                foreach (ToolStripItem shown in modelMenu.Items)
                {
                    ToolStripMenuItem ticked = shown as ToolStripMenuItem;
                    if (ticked != null) ticked.Checked = (ticked.Tag as string) == remote.Model;
                }
            }
            else
            {
                ToolStripItem[] choices = new ToolStripItem[listed.Length];
                for (int i = 0; i < listed.Length; i++)
                {
                    string pick = listed[i];
                    ToolStripMenuItem choice = Choice(remote.Code ? "Claude Haiku 5.5" : Brain.Shown(remote.Kind, pick), pick == remote.Model, delegate { neonApp.ChooseCloudModel(remote, pick); });
                    choice.Enabled = !remote.Code;
                    choice.Tag = pick;
                    choices[i] = choice;
                }
                modelMenu.SuspendLayout();
                modelMenu.Items.Clear();
                modelMenu.Items.AddRange(choices);
                modelMenu.ResumeLayout();
                menuRemote = remote;
                menuModels = listed;
            }
            Arrange(false);
        }

        // The room BRAIN needs under its heading, which pushes everything below: measured off whatever is showing plus
        // the gap above the next section. No brain picked means no key row; the rungs end it.
        private int KeyRow
        {
            get
            {
                int ends = !(tier > 0 && !noAi) ? RungsEnd
                    : tier != 1 ? KeyBoxAt + KeyBoxTall
                    : paidTextKey != null ? MovePaidAt + MovePaidTall
                    : FreeWarnAt + FreeWarnTall;
                return (NoAiRowShown ? RungTall : 0) + ends + SectionGap - RungTop;
            }
        }

        // paidPlan: MAX INTELLIGENCE runs on their plan, and paidTail names it.
        internal void ShowTiers(int pick, string nvidiaTail, string paidTail, string mediumKind = null, bool paidPlan = false, string spare = null)
        {
            foreach (ToolStripItem item in planMenu.Items)
            {
                ToolStripMenuItem choice = item as ToolStripMenuItem;
                if (choice == null || ReferenceEquals(choice, spareBrain)) continue;
                choice.Checked = paidPlan && paidTail == Plans.Plan((string)choice.Tag);
            }
            // Never ticked: it is not what she is on, it is the way back to what she was on.
            spareBrain.Text = spare == null ? "" : "Back to your " + spare;
            spareBrain.AccessibleName = spare == null ? "" : "Back to your " + spare;
            spareBrain.Available = spare != null;
            int old = tier;
            tier = Math.Max(0, Math.Min(rungs.Length - 1, pick));
            if (old != tier) textEntry.Box.Clear();
            ClearPaidText();
            syncing = true;
            for (int i = 0; i < rungs.Length; i++) rungs[i].Checked = !noAi && i == tier;
            offRung.Checked = noAi;
            syncing = false;
            string tail = tier == 1 ? nvidiaTail : tier == 2 ? paidTail : null;
            textSaved = tail != null;
            textEntry.Box.AccessibleName = tier == 1 ? "NVIDIA, Google AI Studio (Gemini) or OpenRouter API key" : "Google AI, OpenRouter, NVIDIA, OpenAI, Anthropic, DeepSeek or xAI API key";
            textEntry.AccessibleName = textEntry.Box.AccessibleName;
            tierNote.Text = tier == 1 ? mediumKind == "nvidia" ? "Most NVIDIA models can't see your screen." : "NVIDIA, Gemini, OpenRouter" : tier == 2 ? "Gemini, OpenRouter, ChatGPT, Claude, DeepSeek, Grok" : "";
            textEntry.Cue = textSaved ? (tier == 2 && paidPlan ? "Using your " + tail : "Key saved, ends " + tail) : tier == 1 ? "NVIDIA / Google AI Studio / OpenRouter" : "Paste a brain API key";
            RelabelText();
            Arrange(expanded);
        }

        // No AI on or off: OFF picked with no tier or key box beside it, and BRAIN saying so in place of a brain's name.
        internal void ShowNoAi(bool on)
        {
            bool was = noAi;
            noAi = on;
            syncing = true;
            offRung.Checked = on;
            for (int i = 0; i < rungs.Length; i++) rungs[i].Checked = !on && i == tier;
            syncing = false;
            if (!on) { if (was) Arrange(expanded); return; }
            brainName.Text = "No AI";
            brainNote.ForeColor = Faint;
            brainNote.Text = "No brain runs, and nothing is sent anywhere.";
            tierNote.Text = "";
            Arrange(false);
        }

        // A click on BRAIN's OFF row (-1) or one of its tiers, as a mouse gives it, for the smoke test.
        internal void ClickBrainRow(int row)
        {
            if (row < 0) offRung.PerformClick();
            else rungs[row].PerformClick();
        }

        internal bool NoAiShown { get { return offRung.Checked && Array.TrueForAll(rungs, delegate(Rung rung) { return !rung.Checked; }); } }

        internal bool TiersFit { get { return TiersProblem == null; } }

        // What doesn't fit among BRAIN's tiers, in words for the smoke test, or null when it all fits. BRAIN is on SETUP,
        // so it is read there, and the page showing comes back after.
        internal string TiersProblem
        {
            get
            {
                if (setuped) return TiersProblemShown;
                bool pagedWas = paged, moddedWas = modded;
                ShowSetupPage(true);
                try { return TiersProblemShown; }
                finally { ShowSetupPage(false); if (pagedWas) ShowSettings(true); if (moddedWas) ShowMods(true); }
            }
        }

        private string TiersProblemShown
        {
            get
            {
                // With the numbers, since this is read from another machine: an overlap reads the same in words
                // whether too wide, too tall or parked off the page. An empty note draws nothing to sit on.
                if (brainName.Bounds.IntersectsWith(provider.Bounds) || (brainNote.Text.Length > 0 && provider.Bottom > brainNote.Top) || provider.Right > Scaled(356))
                    return "Provider overlaps the brain name or note: name " + brainName.Bounds + ", Provider " + provider.Bounds
                        + ", note top " + brainNote.Top + ", room " + Scaled(356) + (paged ? ", settings showing" : "") + (modded ? ", mods showing" : "");
                Rectangle last = rungs[rungs.Length - 1].Bounds;
                // Breathing room, not overlap: a key box crammed under the rungs reads as broken. Measured as the
                // spacing guide does, from what shows of the last row or the My plan key under it, a row's gap apart.
                int lastSeen = Math.Max(last.Top + last.Height / 2 + Scaled(8), planKey.Visible ? planKey.Bottom - Scaled(KeyFoot) : int.MinValue);
                if (textEntry.Visible && textEntry.Top < lastSeen + Scaled(SpaceBetweenRows)) return "the key box (top " + textEntry.Top + ") is crammed against the last rung (shows to " + lastSeen + "), wanted " + Scaled(SpaceBetweenRows) + " clear";
                if (textEntry.Visible && !Hidden(textConnect) && textConnect.Right > ClientSize.Width) return "Connect (right " + textConnect.Right + ") runs past the Mainframe (" + ClientSize.Width + ")";
                int end = textEntry.Visible ? textEntry.Bottom : last.Bottom;
                if (freeWarning.Visible && freeWarning.Text.Length > 0)
                {
                    if (freeWarning.Top < end + Scaled(6) || freeWarning.Right > Scaled(356)) return "the free-key warning (" + freeWarning.Bounds + ") is crammed against or past the key box (bottom " + end + "), or runs past " + Scaled(356);
                    end = freeWarning.Bottom;
                }
                if (paidNote.Visible)
                {
                    if (paidNote.Top < end || movePaid.Top < paidNote.Bottom || movePaid.Right > Scaled(356)) return "the paid-key offer (" + paidNote.Bounds + ", " + movePaid.Bounds + ") overlaps or runs past " + Scaled(356);
                    end = movePaid.Bottom;
                }
                foreach (Rung brainRung in rungs) if (!brainRung.Fits) return brainRung.Text + " doesn't fit its rung (" + brainRung.Bounds + ")";
                if (tierNote.Right > ClientSize.Width) return "the tier note (right " + tierNote.Right + ") runs past the Mainframe (" + ClientSize.Width + ")";
                if ((tierNote.Text.Length > 0 && rungs[0].Top < tierNote.Bottom) || rungs[1].Top < rungs[0].Bottom || rungs[2].Top < rungs[1].Bottom) return "the rungs overlap the tier note or each other";
                // An empty tier note (her own provider's tier has none) draws nothing, so nothing can sit on it.
                if (NoAiRowShown && ((tierNote.Text.Length > 0 && offRung.Top < tierNote.Bottom) || rungs[0].Top < offRung.Bottom || !offRung.Fits || offRung.Right > ClientSize.Width)) return "OFF (" + offRung.Bounds + ") overlaps the tier note (" + tierNote.Bounds + ") or NORMAL (" + rungs[0].Bounds + "), or doesn't fit (" + offRung.Fits + ")";
                if (freeKey.Left < rungs[1].Right || freeKey.Top < rungs[1].Top || freeKey.Bottom > rungs[1].Bottom) return "Free key (" + freeKey.Bounds + ") overlaps or leaves its rung (" + rungs[1].Bounds + ")";
                if (planKey.Left < rungs[2].Right || planKey.Top < rungs[2].Top || planKey.Bottom > rungs[2].Bottom || planKey.Right > Scaled(356)) return "My plan (" + planKey.Bounds + ") overlaps or leaves its rung (" + rungs[2].Bounds + ")";
                // On SETUP, FALLBACK is what comes under BRAIN; VOICE has a column of its own.
                Control under = setuped ? (Control)fallbackHead : voiceHead;
                if (end > under.Top) return "BRAIN (bottom " + end + ") runs into " + under.Text.TrimEnd('>', ' ') + " (top " + under.Top + ")";
                if (rungs[0].Right > ClientSize.Width) return "the rungs (right " + rungs[0].Right + ") run past the Mainframe (" + ClientSize.Width + ")";
                return null;
            }
        }

        internal string TextStatus { get { return "tier " + tier + " | " + brainName.Text + " | " + brainNote.Text + " | " + (textEntry.Visible ? textEntry.Cue + " | " + textConnect.Text : "no key row"); } }

        private void ConnectText()
        {
            string typed = textEntry.Box.Text.Trim();
            if (typed.Length > 0)
            {
                string kind = Cloud.KindOf(typed);
                if (tier != 1 || kind == null || Cloud.MediumKind(kind)) textEntry.Box.Clear();
                neonApp.ConnectText(typed);
            }
            else if (textSaved) neonApp.ForgetText();
            else textEntry.Box.Focus();
        }

        private void RelabelText()
        {
            string typed = textEntry.Box.Text.Trim(), kind = Cloud.KindOf(typed);
            if (tier == 1 && kind != null && !Cloud.MediumKind(kind)) OfferPaidText(typed);
            else ClearPaidText();
            bool forget = textSaved && textEntry.Box.Text.Trim().Length == 0;
            textConnect.Text = forget ? "Forget" : "Connect";
            textConnect.Accent = forget ? Hot : Rose;
            textConnect.Invalidate();
        }

        internal void OfferPaidText(string key)
        {
            bool wasShown = paidTextKey != null;
            paidTextKey = Voice.Protect(key);
            if (!wasShown) Arrange(expanded);
        }

        private void ClearPaidText()
        {
            bool wasShown = paidTextKey != null;
            paidTextKey = null;
            if (wasShown) Arrange(expanded);
        }

        private void MovePaidText()
        {
            string key = Voice.Unprotect(paidTextKey);
            textEntry.Box.Clear();
            ClearPaidText();
            if (key != null) neonApp.ConnectPaidText(key);
        }

        internal void ShowLocal(Pick pick)
        {
            brainName.Text = "Built-in · " + pick.Name;
            brainNote.Text = "Running on this PC";
            models.Text = pick.Name;
            models.Visible = lastServers.Count > 0 || (lastInstalled != null && lastInstalled.Length > 0);
            LocalMenu(pick.Name, null);
            hint.Visible = false;
            Arrange(false);
        }

        internal void ShowSetup(Machine machine, Pick pick, bool viaOllama, string problem)
        {
            brainName.Text = problem == null ? "No brain yet" : "Setup stopped";
            brainNote.Text = problem ?? "Best fit for this PC: " + pick.Name;
            models.Visible = false;
            Step(0, "✓", machine.Describe(), White);
            Step(1, "2", "Download " + pick.Name + " (" + pick.Download + ")" + (viaOllama ? " with Ollama" : ""), Faint);
            Step(2, "3", "Wake her up", Faint);
            filled = 0;
            setup.Text = problem == null ? "Set up her brain" : "Try again";
            setup.Enabled = true;
            hint.Visible = !viaOllama;
            // Her brain is set up on SETUP, so the main page hands over to it; Settings and Mods are left as they are.
            if (!paged && !modded && !setuped) ShowSetupPage(true);
            Arrange(true);
        }

        internal void ShowProgress(int step, string text, long done, long total)
        {
            Step(1, step > 1 ? "✓" : "2", stepText[1], step == 1 ? Cyan : White);
            Step(2, "3", stepText[2], step == 2 ? Cyan : Faint);
            brainName.Text = step == 1 ? "Setting up her brain" : "Waking her up";
            brainNote.Text = total > 0 ? text + " · " + Engine.Amount(done) + " of " + Engine.Amount(total) : text;
            filled = total > 0 ? Math.Min(1f, done / (float)total) : step == 2 ? 1f : 0f;
            setup.Text = step == 1 ? "Cancel" : "Starting...";
            setup.Enabled = step == 1;
            hint.Visible = false;
            if (!expanded) Arrange(true);
            else Invalidate(new Rectangle(0, Scaled(204), Width, Scaled(18)));
        }

        internal void ShowProblem(string problem) { brainNote.Text = problem; }

        internal void ShowInstall(string text, long done, long total)
        {
            bool opening = voiceFilled < 0;
            installNote.Text = total > 0 ? text + " · " + Engine.Amount(done) + " of " + Engine.Amount(total) : text + "...";
            voiceFilled = total > 0 ? Math.Min(1f, done / (float)total) : 0f;
            if (opening) Arrange(expanded);
            else Invalidate(new Rectangle(0, Scaled(InstallAt + 20 + (expanded ? SetupHeight : 0) + KeyRow - arrangedFold - hearingFold), Width, Scaled(14)));
        }

        internal void HideInstall()
        {
            if (voiceFilled < 0) return;
            voiceFilled = -1;
            installNote.Text = "";
            Arrange(expanded);
        }

        internal string InstallShown { get { return voiceFilled < 0 ? null : installNote.Text + " | " + (int)Math.Round(voiceFilled * 100) + "%"; } }

        internal int NeonRowTop { get { return showHide.Top; } }

        // The highest VOICE row under the download row, on SETUP: the download row pushes it down while it shows.
        internal int UnderInstallTop
        {
            get
            {
                int top = int.MaxValue;
                foreach (KeyValuePair<Control, int> entry in lower) if (voicePart.Contains(entry.Key) && entry.Value >= InstallAt && entry.Key.Visible) top = Math.Min(top, entry.Key.Top);
                return top;
            }
        }

        // OFF folds both rows under the VOICE rows away. PREBUILT LOCAL shows her voice picker and CUSTOM LOCAL their model, in the
        // second row. CLOUD VOICE shows its service in the first, with ElevenLabs' key box, then its Voice ID and model once a key is saved.
        private int Fold { get { return off ? 2 * KeyFold : voiceRow == 3 && cloudName == Eleven && keySaved ? 0 : KeyFold; } }

        private void VoiceTier()
        {
            off = neonApp.Silent;
            eleven = keySaved ? neonApp.Speaking : wantEleven;
            bool served = !off && !eleven && neonApp.ServerPicked, inCloud = served && neonApp.ServerInCloud;
            if (eleven) cloudName = Eleven;
            else if (inCloud) cloudName = neonApp.ServerCloudName;
            else if (wantCloud != null) cloudName = wantCloud;
            else cloudName = neonApp.CloudChoice;
            voiceRow = off ? 0 : eleven || inCloud || wantCloud != null ? 3 : served ? 2 : 1;
            for (int i = 0; i < voiceRungs.Length; i++) voiceRungs[i].Checked = i == voiceRow;
            bool cloud = voiceRow == 3, elevenLabs = cloud && cloudName == Eleven;
            cloudPick.Visible = cloud;
            cloudPick.Text = cloudName;
            foreach (ToolStripMenuItem item in cloudMenu.Items) item.Checked = item.Text == cloudName;
            keyEntry.Visible = elevenLabs;
            connect.Visible = elevenLabs;
            cloudVoice.Visible = cloud && !elevenLabs;
            cloudVoice.Text = inCloud ? "Voice, key and model..." : "Set up " + cloudName + "...";
            voiceEntry.Visible = elevenLabs && keySaved;
            speechModels.Visible = elevenLabs && keySaved;
            freeVoices.Visible = voiceRow == 1;
            customVoice.Visible = voiceRow == 2;
            // A model file runs on her free voice's engine, and her free voice fills in for a server that's down.
            freeSetup.Visible = (voiceRow == 1 || voiceRow == 2) && !freeReady;
            customVoice.Width = Scaled(freeReady ? 328 : 196);
            cloudPick.Invalidate();
            cloudVoice.Invalidate();
            if (Fold != arrangedFold) Arrange(expanded);
            ShowEffects();
        }

        private void PickRow(int row)
        {
            if (row == 0) PickSilent();
            else if (row == 1) { wantEleven = false; wantCloud = null; neonApp.UsePrebuilt(); }
            else if (row == 2) PickModel(false, null);
            else PickCloud(cloudName);
        }

        // ElevenLabs keeps its key, Voice ID and model in the Mainframe; Fish Audio and OpenAI open the voice model panel.
        private void PickCloud(string name)
        {
            cloudName = name;
            if (name == Eleven) PickVoice(true);
            else PickModel(true, CloudApi(name));
        }

        // One they set up before comes back at once. Otherwise the voice model panel opens with this row's choices, and a cloud
        // service stays picked under CLOUD VOICE, so its menu can still switch to ElevenLabs if they close the panel.
        private void PickModel(bool cloud, string api)
        {
            if (neonApp.HasServer(cloud, api))
            {
                wantEleven = false;
                wantCloud = null;
                neonApp.UseSavedServer(cloud);
            }
            else
            {
                wantCloud = cloud ? cloudName : null;
                OpenServer(cloud, api);
                VoiceTier();
            }
        }

        private static string CloudApi(string name) { return name == Clouds[0] ? VoiceServer.Fish : name == Clouds[2] ? VoiceServer.OpenAi : null; }

        // ElevenLabs' setup guide, or the voice model panel, whose note says where Fish Audio's and OpenAI's keys come from.
        private void CloudGuide()
        {
            if (cloudName == Eleven) neonApp.OpenKeyPage();
            else OpenServer(true, CloudApi(cloudName));
        }

        // Her HD voice and their voice server keep their own robot and glitch, so those sliders show the ones for the voice she speaks with.
        private void ShowEffects()
        {
            bool was = syncing;
            syncing = true;
            robotSlider.Value = Nearest(neonApp.VoiceRobot);
            robotName.Text = AmountName(robotSlider.Value);
            glitchSlider.Value = Nearest(neonApp.VoiceGlitch);
            glitchName.Text = AmountName(glitchSlider.Value);
            syncing = was;
        }

        private static int Nearest(int amount)
        {
            int near = 0;
            for (int i = 0; i < Amounts.Length; i++) if (Math.Abs(Amounts[i] - amount) < Math.Abs(Amounts[near] - amount)) near = i;
            return near;
        }

        private string AmountName(int step) { return AmountNames[step] + (neonApp.SpeaksHd ? " · HD" : neonApp.SpeaksServer ? " · server" : ""); }

        internal void PickVoice(bool paid)
        {
            wantEleven = paid;
            wantCloud = null;
            neonApp.ChooseVoiceTier(paid);
            if (paid && !keySaved) keyEntry.Box.Focus();
        }

        internal void PickSilent()
        {
            wantCloud = null;
            neonApp.Silence();
        }

        internal void ShowVoice(string tail, string voiceId, string model, VoiceListing listing)
        {
            keySaved = tail != null;
            // Short, to fit beside CLOUD VOICE's menu, which already says ElevenLabs.
            keyEntry.Cue = keySaved ? "Saved, ends " + tail : "Paste API key";
            Relabel();
            VoiceTier();
            if (!voiceEntry.Box.Focused || voiceEntry.Box.Text.Trim().Length == 0) voiceEntry.Box.Text = voiceId;
            voiceMenu.Items.Clear();
            voiceEntry.Chevron = listing != null && listing.Voices.Count > 0;
            speechModelMenu.Items.Clear();
            speechModelMenu.Items.Add(Choice("Default model", string.IsNullOrEmpty(model), delegate { neonApp.ChooseVoiceModel(null); }));
            speechModels.Text = string.IsNullOrEmpty(model) ? "Default model" : model;
            if (listing != null)
            {
                foreach (VoiceEntry entry in listing.Voices)
                {
                    string id = entry.Id;
                    voiceMenu.Items.Add(Choice(entry.Name ?? id, id == voiceId, delegate { voiceEntry.Box.Text = id; neonApp.ChooseVoice(id); }));
                }
                foreach (VoiceModel option in listing.Models)
                {
                    string id = option.Id;
                    string name = option.Name ?? id;
                    if (id == model) speechModels.Text = name.StartsWith("Eleven ", StringComparison.OrdinalIgnoreCase) ? name.Substring(7) : name;
                    speechModelMenu.Items.Add(Choice(name, id == model, delegate { neonApp.ChooseVoiceModel(id); }));
                }
            }
            speechModels.Invalidate();
        }

        // `yours`: their clip is what her HD voice clones. `kept`: one is saved but she's on her own. `served`: the name of the voice
        // server she speaks through, like Fish Audio, when it's picked.
        internal void ShowFree(bool ready, string chosen, bool busy, Machine machine, bool yours, bool kept, string served = null)
        {
            bool hd = chosen == QwenVoice.Style;
            ShowHdGames();
            freeReady = ready;
            yoursShown = hd && yours;
            freeVoices.Text = "Free voice: " + (yoursShown ? "Your voice" : served ?? chosen);
            customVoice.Text = served != null ? "Voice model: " + served : "Pick a voice model...";
            freeSetup.Text = busy ? "Cancel" : "Get free voice";
            freeSetup.Visible = (voiceRow == 1 || voiceRow == 2) && !ready;
            freeVoices.Width = Scaled(ready && !yoursShown ? 328 : 196);
            customVoice.Width = Scaled(ready ? 328 : 196);
            freeMenu.Items.Clear();
            foreach (FreeStyle style in LocalVoice.Styles)
            {
                string name = style.Name;
                freeMenu.Items.Add(Choice(name, name == chosen, delegate { neonApp.ChooseVoiceStyle(name); }));
            }
            // Her three models, under her styles: the one in use ticked, and what one not here yet costs to get.
            freeMenu.Items.Add(new ToolStripSeparator());
            foreach (string quality in VoiceQuality.All)
            {
                string picked = quality;
                long size = neonApp.HasQuality(quality) ? 0 : VoiceQuality.Download(quality);
                string label = VoiceQuality.Label(quality) + (size > 0 ? " \u00b7 " + (size >> 20) + " MB to get" : "");
                freeMenu.Items.Add(Choice(label, quality == neonApp.FreeQuality && served == null && !hd, delegate { neonApp.ChooseQuality(picked); }));
            }
            // A Latin-script language her free voice has no dictionary for reads in her English voice, unless they want the
            // Windows voice for it, which says it properly but sounds robotic.
            string tongue = Brain.LanguageCode(Brain.Language);
            if (tongue != "en" && VoiceLanguage.LatinScript(tongue) && !VoiceTongues.Knows(tongue))
                freeMenu.Items.Add(Choice(WindowsTongueChoice, neonApp.WindowsTongue, delegate { neonApp.ToggleWindowsTongue(); }));
            freeMenu.Items.Add(new ToolStripSeparator());
            // DesktopNeon ships no voice clip, so HD copies only a clip they pick: before there is one, HD asks for it.
            if (!yours && !kept)
            {
                ToolStripMenuItem own = Choice(QwenVoice.Advice(machine), hd, delegate { PickYourVoice(); });
                freeMenu.Items.Add(own);
            }
            // Only her HD voice clones from a clip; her other styles are set voices.
            if (yours || kept)
            {
                ToolStripMenuItem theirs = Choice("Your voice (HD)", yoursShown, delegate { if (yours) neonApp.ChooseVoiceStyle(QwenVoice.Style); else neonApp.UseKeptVoice(); });
                freeMenu.Items.Add(theirs);
            }
            ToolStripMenuItem pick = Choice(yours || kept ? "Pick a new clip of you..." : "Your voice (HD) · pick a clip of you...", false, delegate { PickYourVoice(); });
            freeMenu.Items.Add(pick);
            freeMenu.Items.Add(Choice(QwenVoice.CpuChoice, neonApp.HdCpu, delegate { neonApp.ToggleHdCpu(); }));
            freeVoices.Invalidate();
            customVoice.Invalidate();
            freeSetup.Invalidate();
            ShowEffects();
        }

        // 5 to 30 seconds of them talking, as a WAV, MP3 or M4A.
        private void PickYourVoice()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Pick 5 to 30 seconds of you talking, or of a voice you have the rights and consent to use";
                dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a)|*.wav;*.mp3;*.m4a|All files (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK) neonApp.UseYourVoice(dialog.FileName);
            }
        }

        internal string YourVoiceStatus
        {
            get
            {
                List<string> items = new List<string>();
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && (choice.Text.StartsWith("HD ", StringComparison.Ordinal) || choice.Text.IndexOf("you", StringComparison.OrdinalIgnoreCase) >= 0)) items.Add(choice.Text + (choice.Checked ? " (picked)" : ""));
                }
                return freeVoices.Text + " | " + string.Join(", ", items.ToArray());
            }
        }

        internal bool HdChoicesEnabled
        {
            get
            {
                foreach (ToolStripItem item in freeMenu.Items) if (item is ToolStripMenuItem && !item.Enabled) return false;
                return true;
            }
        }


        // Clicks the free voice menu's item that starts with this text, as they would. False if it isn't there or can't be clicked.
        internal bool PickFree(string text)
        {
            foreach (ToolStripItem item in freeMenu.Items)
                if (item is ToolStripMenuItem && item.Enabled && item.Text.StartsWith(text, StringComparison.Ordinal)) { item.PerformClick(); return true; }
            return false;
        }

        internal string FreeStatus { get { return (freeVoices.Visible ? freeVoices.Text : "-") + " | " + (freeSetup.Visible ? freeSetup.Text : "-"); } }

        internal string HdChoice
        {
            get
            {
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && choice.Text.StartsWith(QwenVoice.Style + " ", StringComparison.Ordinal)) return choice.Text + (choice.Enabled ? "" : " (off)") + (choice.Checked ? " (picked)" : "");
                }
                return "-";
            }
        }

        // CUSTOM LOCAL's voice model, or CLOUD VOICE's Fish Audio or OpenAI: its address, model, voice and key, in a panel of its own
        // over the Mainframe with only that row's choices.
        private void OpenServer(bool cloud, string api)
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeServer();
            sheet.Fill(cloud, api);
            if (!sheet.Visible) sheet.Show(this);
            sheet.Activate();
            Timed(took, "voice server");
        }

        private void MakeServer()
        {
            if (sheet != null && !sheet.IsDisposed && !sheet.Visible && sheet.Zoom != zoom) { sheet.Dispose(); sheet = null; }
            if (sheet == null || sheet.IsDisposed) sheet = Kept(new ServerSheet(this, SheetZoom(Wide, 420)));
        }

        // Her SECURITY window, over the Mainframe like their voice server's panel.
        private void OpenSecurity()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeSecurity();
            guard.Sync();
            if (!guard.Visible) guard.Show(this);
            guard.Activate();
            Timed(took, "SECURITY");
        }

        private void MakeSecurity()
        {
            if (guard != null && !guard.IsDisposed && guard.Zoom != zoom) { guard.Dispose(); guard = null; }
            if (guard == null || guard.IsDisposed) guard = Kept(new SecuritySheet(this, SheetZoom(SecuritySheet.Wide, SecuritySheet.Tall)));
        }

        // Her EXTRAS window, over the Mainframe like SECURITY. Only a new install's first launch opens it.
        internal void ShowExtras()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeExtras();
            extras.Sync();
            if (!extras.Visible) extras.Show(this);
            extras.Activate();
            Timed(took, "EXTRAS");
        }

        private void MakeExtras()
        {
            if (extras != null && !extras.IsDisposed && extras.Zoom != zoom) { extras.Dispose(); extras = null; }
            if (extras == null || extras.IsDisposed) extras = Kept(new ExtrasSheet(this, SheetZoom(ExtrasSheet.Wide, ExtrasSheet.Tall)));
        }

        // How long a closed window waits hidden before it goes, so a quick reopen is instant; the next open builds it again.
        internal static TimeSpan CloseGrace = TimeSpan.FromMinutes(2);

        // A window made when first opened: closed by them it hides, and a reopen within CloseGrace refills it; after that it
        // is disposed, timers and all. Closed because she is quitting, or by its owner going, it goes at once.
        private T Kept<T>(T sheet) where T : Form
        {
            string job = "let go " + typeof(T).Name;
            sheet.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason != CloseReason.UserClosing || Quitting || IsDisposed) return;
                e.Cancel = true;
                sheet.Hide();
                LetGo(job, sheet);
            };
            sheet.VisibleChanged += delegate { if (sheet.Visible) Clock.Stop(job); };
            sheet.Disposed += delegate { Clock.Stop(job); Forget(sheet); };
            return sheet;
        }

        // A hidden window disposed once its grace is up, unless it came back meanwhile.
        private void LetGo(string job, Form window)
        {
            Clock.After(job, CloseGrace, delegate { if (!window.IsDisposed && !window.Visible) window.Dispose(); });
        }

        // A window that has gone is let go of: the Mainframe field holding it is emptied, so nothing of it stays reachable.
        // Every opener makes it again when its field is empty or disposed.
        internal void Forget(Form gone)
        {
            if (gone == null) return;
            foreach (System.Reflection.FieldInfo field in typeof(Mainframe).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
            {
                if (!field.FieldType.IsInstanceOfType(gone) || field.IsInitOnly) continue;
                if (ReferenceEquals(field.GetValue(this), gone)) field.SetValue(this, null);
            }
        }

        // A mod starting or stopping, or anything else that changes what her windows show: the kept ones that are open
        // refill now, and the hidden ones refill when they next open.
        internal void RefreshKept()
        {
            try
            {
                if (thinkingSheet != null && !thinkingSheet.IsDisposed && thinkingSheet.Visible) thinkingSheet.Fill();
                if (guard != null && !guard.IsDisposed && guard.Visible) guard.Sync();
                if (extras != null && !extras.IsDisposed && extras.Visible) extras.Sync();
                if (providerSheet != null && !providerSheet.IsDisposed && providerSheet.Visible) providerSheet.Fill();
                if (layered != null && !layered.IsDisposed && layered.Visible) layered.Sync();
                if (mixSheet != null && !mixSheet.IsDisposed && mixSheet.Visible) mixSheet.Sync();
            }
            catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
        }

        // Her kept windows for the smoke test: none made before it is opened, each hidden on close, the same window on its
        // second open within CloseGrace and quick to show, in the colours and language picked while it was hidden.
#if CHECKS
        internal void CheckKeptWindows(List<string> checks, Action openWorkspace, Func<Form> workspace)
        {
            string[] names = { "Brain provider", "Thinking", "SECURITY", "EXTRAS", "voice server", "VOICE LAYERS", "mic mix", "Remote", "Mods", "Workspace" };
            Func<Form>[] slots = { () => providerSheet, () => thinkingSheet, () => guard, () => extras, () => sheet, () => layered, () => mixSheet, () => remoteSheet, () => browser, workspace };
            Action[] opens = { OpenProvider, OpenThinkingExtra, OpenSecurity, ShowExtras, () => OpenServer(false, null), OpenLayers, OpenMix, OpenRemote, () => { MakeMods(); if (!browser.Visible) browser.Show(this); browser.Activate(); }, openWorkspace };
            const int made = 10;
            for (int one = 0; one < made; one++)
            {
                Form had = slots[one]();
                if (had != null && !had.IsDisposed) had.Dispose();
            }
            WarmDropdowns();
            List<string> ahead = new List<string>();
            for (int one = 0; one < made; one++)
            {
                Form early = slots[one]();
                if (early != null && !early.IsDisposed) ahead.Add(names[one]);
            }
            if (ahead.Count > 0) throw new Exception("The pass after her first frame made these windows before anyone opened them: " + string.Join(", ", ahead.ToArray()));
            checks.Add("PASS her windows made on open: the pass after her first frame makes none of the " + string.Join(", ", names, 0, made) + " windows");

            int look = Neon.ClampLook(neonApp.MainframeColours), other = look == 0 ? 1 : 0;
            Color[] before = Neon.LookColours(look), after = Neon.LookColours(other);
            string languageWas = Brain.Language;
            Brain.Language = "French";
            bool french = Gui.T("Hide DesktopNeon") != "Hide DesktopNeon";
            Brain.Language = languageWas;
            List<string> times = new List<string>(), slow = new List<string>();
            try
            {
                for (int one = 0; one < names.Length; one++)
                {
                    string name = names[one];
                    opens[one]();
                    Form first = slots[one]();
                    if (first == null || first.IsDisposed || !first.Visible) throw new Exception("The " + name + " window did not open.");
                    Label probe = new Label { Text = "Hide DesktopNeon", Visible = false, AutoSize = false, Size = new Size(1, 1) };
                    first.Controls.Add(probe);
                    Gui.Window(first);
                    int ground = Array.FindIndex(before, colour => colour.ToArgb() == first.BackColor.ToArgb());
                    first.Close();
                    if (first.IsDisposed || first.Visible) throw new Exception("Closing the " + name + " window " + (first.IsDisposed ? "threw it away" : "left it showing") + " rather than hiding it.");
                    try
                    {
                        Neon.Repaint(other);
                        if (french) { Brain.Language = "French"; Gui.Windows(); }
                        System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                        opens[one]();
                        long ms = took.ElapsedMilliseconds;
                        Form second = slots[one]();
                        if (!ReferenceEquals(first, second)) throw new Exception("The " + name + " window was made again on its second open.");
                        if (!second.Visible) throw new Exception("The " + name + " window did not show on its second open.");
                        if (ground >= 0 && second.BackColor.ToArgb() != after[ground].ToArgb()) throw new Exception("The " + name + " window kept the colours it was hidden in.");
                        if (french && probe.Text == "Hide DesktopNeon") throw new Exception("The " + name + " window stayed in the language it was hidden in.");
                        times.Add(name + " " + ms + " ms");
                        if (ms > 150) slow.Add(name + " " + ms + " ms");
                    }
                    finally
                    {
                        Neon.Repaint(look);
                        if (french) { Brain.Language = languageWas; Gui.Windows(); }
                    }
                    if (french && languageWas == null && probe.Text != "Hide DesktopNeon") throw new Exception("The " + name + " window did not come back to English: " + probe.Text);
                    first.Controls.Remove(probe);
                    probe.Dispose();
                    first.Close();
                }
            }
            finally
            {
                Brain.Language = languageWas;
                Neon.Repaint(look);
            }
            if (slow.Count > 0) throw new Exception("A kept window was slow on its second open: " + string.Join(", ", slow.ToArray()));
            checks.Add("PASS her kept windows: each hides on close and is the same window on its second open, in the colours picked while hidden" + (french ? " and in French picked while hidden, English again after" : "") + " (" + string.Join(", ", times.ToArray()) + ")");
            if (!french) checks.Add("LIMIT kept windows' language: this build carries no French file, so there was nothing to read");
        }
#endif

        private static void Timed(System.Diagnostics.Stopwatch took, string named)
        {
            if (took.ElapsedMilliseconds > 150) Brain.Log("mainframe", took.ElapsedMilliseconds, "The " + named + " window took " + took.ElapsedMilliseconds + " ms to open.");
        }

        // Her VOICE LAYERS window, over the Mainframe like SECURITY.
        private void OpenLayers()
        {
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            MakeLayers();
            layered.Sync();
            if (!layered.Visible) layered.Show(this);
            layered.Activate();
            Timed(took, "VOICE LAYERS");
        }

        private void MakeLayers()
        {
            if (layered != null && !layered.IsDisposed && layered.Zoom != zoom) { layered.Dispose(); layered = null; }
            if (layered == null || layered.IsDisposed) layered = Kept(new LayersSheet(this, SheetZoom(LayersSheet.Wide, LayersSheet.Tall)));
        }

        private void ShowLayers()
        {
            bool on = neonApp.VoiceLayers.On;
            if (layersKey.Picked != on) layersKey.Pick(on);
            if (layered != null && !layered.IsDisposed) layered.Sync();
        }

        // Her VOICE LAYERS window as they'd use it, for the smoke test: opened from VOICE, the switch flipped, a slider dragged,
        // what it shows and how it fits at 100%, 150% and 200%.
        internal void ShowLayersWindow() { OpenLayers(); }

        internal string LayersShown { get { return layered == null || layered.IsDisposed || !layered.Visible ? null : layered.Showing; } }

        internal string LayersKeyShown { get { return layersKey.Text + (layersKey.Picked ? " (lit)" : ""); } }

        internal void FlipLayers() { layered.Flip(); }

        // Slider 0 is MAIN's pitch, 1 and 2 Layer 1's pitch and delay, 3 and 4 Layer 2's.
        internal void SlideLayers(int slider, int index) { layered.Slide(slider, index); }

        internal void LayersDefaults() { layered.Defaults(); }

        internal void CloseLayers() { if (layered != null && !layered.IsDisposed) layered.Close(); }

        internal string LayersCrowded { get { return layered == null || layered.IsDisposed ? "not open" : layered.Crowded(); } }

        // VOICE's heading from 100% to 200%: "Applies to every voice" and the Layers button each fit their own text, and
        // they don't meet. Null when they do.
        internal string VoiceHeadingFits()
        {
            if (styleNote.Visible && (styleNote.Bounds.IntersectsWith(layersKey.Bounds) || styleNote.Right > layersKey.Left)) return "the note runs into the Voice settings button";
            // Text is measured at this screen's own scale, so each font is sized for the scale being checked.
            float here = Unit();
            foreach (float zoom in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                using (Font note = new Font(styleNote.Font.FontFamily, Points(styleNote.Font) * zoom / here, styleNote.Font.Style, GraphicsUnit.Point))
                using (Font key = new Font(layersKey.Font.FontFamily, Points(layersKey.Font) * zoom / here, layersKey.Font.Style, GraphicsUnit.Point))
                {
                    int wide = styleNote.Visible ? TextRenderer.MeasureText(styleNote.Text, note).Width : 0, room = (int)(styleNote.Width / here * zoom);
                    if (wide > room) return "\"" + styleNote.Text + "\" is " + wide + " px in " + room + " at " + zoom;
                    foreach (string text in new[] { layersKey.Text })
                    {
                        int size = TextRenderer.MeasureText(text, key).Width + (int)Math.Ceiling(12 * zoom), keyRoom = (int)(layersKey.Width / here * zoom);
                        if (size > keyRoom) return "\"" + text + "\" is " + size + " px in " + keyRoom + " at " + zoom;
                    }
                }
            return null;
        }

        internal string LayersAt(float zoom, string picture, float grow = 1f)
        {
            using (LayersSheet drawn = new LayersSheet(this, zoom))
            {
                if (grow != 1f) { Grow(drawn, grow); FitText(drawn); }
                drawn.Show(this);
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        // Her SECURITY window as they'd use it, for the smoke test: opened from HABITS, a toggle clicked, the slider dragged
        // or clicked, and what it shows.
        internal void ShowSecurity() { OpenSecurity(); }

        internal string SecurityShown { get { return guard == null || guard.IsDisposed || !guard.Visible ? null : guard.Showing; } }

        internal void FlipSecurity(int toggle) { guard.Flip(toggle); }

        internal void SlideSecurity(int preset) { guard.Slide(preset); }

        internal void TapSecurity(int preset) { guard.Tap(preset); }

        internal void CloseSecurity() { if (guard != null && !guard.IsDisposed) guard.Close(); }

        internal string ExtrasShown { get { return extras == null || extras.IsDisposed || !extras.Visible ? null : extras.Showing; } }

        internal void FlipExtra(int row) { extras.Flip(row); }

        internal void CloseExtras() { if (extras != null && !extras.IsDisposed) extras.Close(); }

        internal string ExtrasCrowded { get { return extras == null || extras.IsDisposed ? "not open" : extras.Crowded(); } }

        internal string SecurityCrowded { get { return guard == null || guard.IsDisposed ? "not open" : guard.Crowded(); } }

        // Her SECURITY window drawn at a scale of the screen's own (1.5 for 150% on a 100% screen), checked for
        // overlaps and text that doesn't fit, picture saved; null when it fits. grow: her text that much larger against
        // the same boxes.
        internal string SecurityAt(float zoom, string picture, float grow = 1f)
        {
            using (SecuritySheet drawn = new SecuritySheet(this, zoom))
            {
                if (grow != 1f) { Grow(drawn, grow); drawn.FitText(); }
                drawn.Show(this);
                string crowded = drawn.Crowded(), size = " (" + drawn.ClientSize.Width + " x " + drawn.ClientSize.Height + " at " + zoom + ")";
                if (picture != null) drawn.Picture(picture);
                drawn.Close();
                return crowded == null ? null : crowded + size;
            }
        }

        // The VOICE rows and CLOUD VOICE's service menu as they'd click them, and CUSTOM LOCAL's Set up, for the smoke test.
        internal void PickVoiceRow(int row) { PickRow(row); }

        internal void PickCloudVoice(string name) { PickCloud(name); }

        internal void SetUpCustom() { OpenServer(false, null); }

        internal void SetUpCloud() { OpenServer(true, CloudApi(cloudName)); }

        internal string ServerChoices { get { return sheet.Choices; } }

        internal string CloudPicked { get { return cloudName; } }

        internal string ModelChoices
        {
            get
            {
                List<string> names = new List<string>();
                foreach (ToolStripMenuItem item in modelMenu.Items) names.Add(item.Text + (item.Checked ? " (picked)" : ""));
                return string.Join(", ", names);
            }
        }

        internal string CloudMenu
        {
            get
            {
                List<string> names = new List<string>();
                foreach (ToolStripItem item in cloudMenu.Items) names.Add(item.Text);
                return string.Join(", ", names);
            }
        }

        internal string CloudShown { get { return (cloudPick.Visible ? cloudPick.Text : "-") + " | " + (cloudVoice.Visible ? cloudVoice.Text : "-") + " | " + (customVoice.Visible ? customVoice.Text : "-"); } }

        // Their voice server's panel for the smoke test: what it shows, typing into it, its choices and buttons, and a picture of it.
        internal string ServerShown { get { return sheet == null || sheet.IsDisposed || !sheet.Visible ? "-" : sheet.Showing; } }

        internal void TypeServer(string address, string name, string voice, string secret) { sheet.Type(address, name, voice, secret); }

        internal void PickService(string name) { sheet.Choose(name); }

        internal void TakeModel(string path) { sheet.Take(path); }

        internal string ServerFields { get { return sheet.Fields; } }

        internal string ServerHintPlace { get { return sheet.HintPlace; } }

        internal bool ServerScaledToScreen { get { return sheet.ScaledToScreen; } }

        internal void DropFishVoices() { sheet.DropVoices(); }

        internal string FishVoicesShown { get { return sheet.Voices; } }

        internal void PickFishVoice(string name) { sheet.PickVoice(name); }

        internal void MakeFishVoice(string clip) { sheet.MakeVoice(clip); }

        internal void TakeVoiceClip(string clip) { sheet.TakeClip(clip); }

        internal void PressServer(string button) { sheet.Press(button); }

        internal Form ServerPanel { get { return sheet; } }

        // The free voice menu as it drops down under its button, and where, for the smoke test's picture of it.
        internal Bitmap FreeMenuPicture()
        {
            freeMenu.Show(freeVoices, new Point(0, freeVoices.Height));
            try
            {
                Bitmap picture = new Bitmap(freeMenu.Width, freeMenu.Height);
                freeMenu.DrawToBitmap(picture, new Rectangle(Point.Empty, freeMenu.Size));
                return picture;
            }
            finally { freeMenu.Close(); }
        }

        internal Point FreeMenuAt { get { return new Point(freeVoices.Left, freeVoices.Bottom); } }

        internal string FreeMenuShown
        {
            get
            {
                List<string> items = new List<string>();
                foreach (ToolStripItem item in freeMenu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    items.Add(choice == null ? "-" : choice.Text + (choice.Enabled ? "" : " (off)") + (choice.Checked ? " (picked)" : ""));
                }
                return string.Join(", ", items.ToArray());
            }
        }

        internal void ShowShortcut(bool talk, bool mute)
        {
            shortcutReady = talk;
            muteReady = mute;
            KeyLabels();
        }

        internal void ShowKeys(bool type, bool hide, bool quiet, bool game = true)
        {
            typeReady = type;
            hideReady = hide;
            quietReady = quiet;
            gameReady = game;
            KeyLabels();
        }

        internal void Hotkeys(string talk, string mute, string type, string hide, string quiet, string game)
        {
            gameName = game;
            talkName = talk;
            muteName = mute;
            typeName = type;
            hideName = hide;
            quietName = quiet;
            KeyLabels();
        }

        internal void FrameKey(string name, bool ready)
        {
            frameName = name;
            frameReady = ready;
            KeyLabels();
        }

        internal void PushKey(string name)
        {
            pushName = name;
            KeyLabels();
        }

        // Which of her keys to change: 0 talk, 1 mute mic, 2 type to her, 3 hide or show her, 4 quiet, 5 Gaming Mode, 6 push to talk.
        // Opening another key while one is being picked drops what was pressed, so the old key stays.
        internal void PickKeys(int slot)
        {
            capturing = slot + 1;
            pendingMods = -1;
            heldMods = 0;
            if (keysNote != null) keysNote.Text = "";
            KeyLabels();
        }

        internal void TakeKeys(Keys keys) { TakeKeys(keys, false); }

        // Every press shows in her key's button until Confirm or Cancel is clicked. The latest key with what was held wins.
        internal void TakeKeys(Keys keys, bool win)
        {
            if (capturing == 0) return;
            Keys key = keys & Keys.KeyCode;
            int mods = Companion.HotMods(keys, win || key == Keys.LWin || key == Keys.RWin);
            if (key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.Menu || key == Keys.LMenu || key == Keys.RMenu || key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.LWin || key == Keys.RWin)
            {
                // Push to talk can be Ctrl, Alt or Shift alone, like a game's own push to talk. Any other key can join it.
                if (capturing == Companion.PushSlot + 1 && key != Keys.LWin && key != Keys.RWin)
                {
                    pendingMods = 0;
                    pendingVk = key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey ? 0x11 : key == Keys.Menu || key == Keys.LMenu || key == Keys.RMenu ? 0x12 : 0x10;
                    KeyLabels();
                    KeysNote("Confirm to keep " + Companion.KeyName(pendingMods, pendingVk) + ". It still does its own job in games and apps.", false);
                    return;
                }
                // A modifier on its own only shows until a key joins it, and never counts as her key.
                if (pendingMods < 0) { heldMods = mods; KeyLabels(); }
                return;
            }
            if (!Companion.Bindable(mods, (int)key)) return;
            pendingMods = mods;
            pendingVk = (int)key;
            KeyLabels();
            string name = Companion.KeyName(pendingMods, pendingVk);
            if (capturing == Companion.PushSlot + 1) { KeysNote("Confirm to keep " + name + ". It still does its own job in games and apps.", false); return; }
            KeysNote(Companion.Swallows(pendingMods, pendingVk) ? name + " won't type in other apps while she runs. Confirm to keep it."
                : Companion.ByMouse(pendingVk) ? name + " still does its own job in other apps too. Confirm to keep it." : "Confirm to keep " + name + ", or Cancel.", false);
        }

        internal void ConfirmKeys()
        {
            if (capturing == 0 || pendingMods < 0) return;
            int slot = capturing - 1, mods = pendingMods, vk = pendingVk;
            string problem = neonApp.SetHotkey(slot, mods, vk);
            // A key that's taken or already hers keeps the picking open, so another can be pressed straight away.
            if (problem != null) { KeysNote(problem, true); return; }
            capturing = 0;
            pendingMods = -1;
            KeyLabels();
            if (slot == Companion.PushSlot) { KeysNote("Saved. Hold " + pushName + " to talk to her, with a game in front too.", false); return; }
            if (slot == Companion.FrameSlot) { KeysNote("Saved. " + frameName + " opens her Mainframe." + (Companion.Swallows(mods, vk) ? " It won't type in other apps while she runs." : Companion.ByMouse(vk) ? " It still does its own job in other apps too." : ""), false); return; }
            KeysNote("Saved. " + (slot == 0 ? talkName + " starts voice chat." : slot == 1 ? muteName + " opens or closes your mic." : slot == 2 ? typeName + " opens her typing box." : slot == 3 ? hideName + " hides or shows her." : slot == 5 ? gameName + " turns Gaming Mode on and off." : quietName + " keeps her quiet, and lets her talk again.") + (Companion.Swallows(mods, vk) ? " It won't type in other apps while she runs." : Companion.ByMouse(vk) ? " It still does its own job in other apps too." : ""), false);
        }

        // Push to talk and the mic toggle key are the keys she can do without.
        internal void ClearPush()
        {
            if (!OffShown) return;
            bool push = capturing == Companion.PushSlot + 1;
            neonApp.SetHotkey(push ? Companion.PushSlot : 1, 0, 0);
            capturing = 0;
            pendingMods = -1;
            KeyLabels();
            KeysNote(push ? "Push to talk is off." : "Mic toggle key is off.", false);
        }

        private void ShowMicModes()
        {
            micModeMenu.Items.Clear();
            micModeMenu.Items.Add(Choice("Voice activation", neonApp.AutoListening, delegate { neonApp.SetMicMode(0, true); }));
            micModeMenu.Items.Add(Choice("On demand", !neonApp.PushMode && !neonApp.AutoListening && !neonApp.ListenNeonOn, delegate { neonApp.SetOnDemand(); }));
            micModeMenu.Items.Add(Choice("Push to talk", neonApp.PushMode, delegate { neonApp.SetMicMode(1); }));
            micModeMenu.Show(micModeKey, new Point(0, micModeKey.Height));
        }

        internal string MicModeShown { get { return micModeKey.Text; } }

        internal void CancelKeys()
        {
            if (capturing == 0) return;
            capturing = 0;
            pendingMods = -1;
            if (keysNote != null) keysNote.Text = "";
            KeyLabels();
        }

        internal bool ConfirmReady { get { return confirmKeys.Visible && confirmKeys.Enabled; } }

        // Off shows only while the push-to-talk or mic toggle key is being picked.
        internal bool OffShown { get { return capturing == Companion.PushSlot + 1 || capturing == 2; } }

        private Control PickedKey { get { return capturing == 1 ? talkKeys : capturing == 2 ? muteKeys : capturing == 3 ? typeKeys : capturing == 4 ? hideKeys : capturing == 5 ? quietKeys : capturing == 6 ? gameKeys : capturing == 7 ? pushKeys : capturing == 8 ? frameKeys : null; } }

        private static bool WinHeld() { return (Native.GetKeyState(0x5B) & 0x8000) != 0 || (Native.GetKeyState(0x5C) & 0x8000) != 0; }

        // The keyboard's Ctrl, Alt and Shift, and Win, as a mouse button is picked; the checks hold them up, so a key the
        // person at this PC happens to be pressing doesn't change the button a check picks.
        internal Func<Keys> HeldModifiers = delegate { return ModifierKeys; };
        internal Func<bool> HeldWin = WinHeld;

        // A key change answers where it was made: under the KEYS row in Settings, or under VOICE on the main page.
        private void KeysNote(string text, bool problem)
        {
            if (!paged) { VoiceNote(text, problem); return; }
            keysNote.Text = text;
            keysNote.ForeColor = problem ? Hot : Faint;
        }

        internal string KeysNoteText { get { return keysNote.Text; } }

        private Head gamesHead;

        // Null when the KEYS note, saying the longest it says, keeps to one line on its own row: under the Mainframe key and
        // clear of GAMES' heading and the band behind it.
        internal string KeysNoteFits()
        {
            if (!paged) return null;
            string was = keysNote.Text;
            try
            {
                keysNote.Text = "Saved. Ctrl + Alt + Shift + Scroll Lock keeps her quiet, and lets her talk again. It won't type in other apps while she runs.";
                if (keysNote.Top < frameKeys.Bottom) return "the KEYS note sits on the Mainframe key's row";
                // Into the panel under KEYS in its column, whichever that is; the last panel's note has the page under it.
                Head below = HeadBelow(keysNote);
                if (below != null && keysNote.Bottom > below.Top - Scaled(8)) return "the KEYS note runs into " + PanelId(below) + " (note ends " + keysNote.Bottom + ", " + PanelId(below) + "'s band starts " + (below.Top - Scaled(8)) + ")";
                return null;
            }
            finally { keysNote.Text = was; }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool repeated = (msg.LParam.ToInt64() & 0x40000000) != 0, hinted = HintUp;
            if ((keyData & Keys.KeyCode) == Keys.Escape) DismissHint();
            if (capturing == 0) return (hinted && keyData == Keys.Escape) || Steer(keyData, repeated) || base.ProcessCmdKey(ref msg, keyData);
            if (EndsPicking(keyData, repeated)) return true;
            TakeKeys(keyData, WinHeld());
            return true;
        }

        internal bool Picking { get { return capturing != 0; } }

        // While a key is being picked, middle click or a side mouse button anywhere on the Mainframe is picked like a key press.
        public bool PreFilterMessage(ref Message m)
        {
            FilterHints(ref m);
            if (HeldEnter(m)) return true;
            // An open menu takes the wheel before the page does (Ashy).
            if (MenuLook.Wheel(m)) return true;
            // A wheel turn over Mainframe belongs to it, including at either end of the page (Lachy).
            if (m.Msg == 0x020A || m.Msg == 0x020E)
            {
                Control wheelOver = Control.FromChildHandle(m.HWnd);
                if (wheelOver != null && wheelOver.FindForm() == this)
                {
                    ComboBox choice = wheelOver as ComboBox;
                    if (choice != null && choice.DroppedDown) return false;
                    // On the front page it moves between TOOLS' sections, or tilted turns the page; a control that
                    // scrolls itself keeps it.
                    if (ToolsFront && ScrollsItself(wheelOver)) return false;
                    if (ToolsFront) { WheelTools(unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF)), m.Msg == 0x020E, Environment.TickCount); return true; }
                    if (m.Msg == 0x020E) return false;
                    ScrollWheel(unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF)));
                    return true;
                }
            }
            if (capturing == 0 || (m.Msg != 0x0207 && m.Msg != 0x0209 && m.Msg != 0x020B && m.Msg != 0x020D)) return false;
            Control over = Control.FromChildHandle(m.HWnd);
            if (over == null || over.FindForm() != this) return false;
            Keys button = m.Msg == 0x0207 || m.Msg == 0x0209 ? Keys.MButton : ((m.WParam.ToInt64() >> 16) & 0xFFFF) == 2 ? Keys.XButton2 : Keys.XButton1;
            TakeKeys(button | HeldModifiers(), HeldWin());
            return true;
        }

        private const string Waiting = "Press new keys, then Confirm";

        private void KeyLabels()
        {
            shortcut.Text = capturing == 1 ? Waiting : talkName + (shortcutReady ? " to talk" : " is taken");
            muteShortcut.Text = capturing == 2 ? Waiting : muteName + (muteReady ? " mutes mic" : " is taken");
            if (cancelKeys == null) return;
            talkKeys.Text = capturing == 1 ? PickingText("Talk: ") : "Talk: " + talkName + (shortcutReady ? "" : " (taken)");
            muteKeys.Text = capturing == 2 ? PickingText("Mic toggle: ") : "Mic toggle: " + muteName + (muteReady ? "" : " (taken)");
            typeKeys.Text = capturing == 3 ? PickingText("Type: ") : "Type: " + typeName + (typeReady ? "" : " (taken)");
            hideKeys.Text = capturing == 4 ? PickingText("Hide/show: ") : "Hide/show: " + hideName + (hideReady ? "" : " (taken)");
            quietKeys.Text = capturing == 5 ? PickingText("Quiet: ") : "Quiet: " + quietName + (quietReady ? "" : " (taken)");
            gameKeys.Text = capturing == 6 ? PickingText("Gaming Mode: ") : "Gaming Mode: " + gameName + (gameReady ? "" : " (taken)");
            pushKeys.Text = capturing == 7 ? PickingText("Push to talk: ") : "Push to talk: " + pushName;
            frameKeys.Text = capturing == 8 ? PickingText("Mainframe: ") : "Mainframe: " + frameName + (frameReady ? "" : " (taken)");
            confirmKeys.Visible = cancelKeys.Visible = capturing != 0;
            clearKeys.Visible = OffShown;
            confirmKeys.Enabled = pendingMods >= 0;
            confirmKeys.Invalidate();
        }

        // What the key being picked shows: the keys pressed so far, the modifiers held so far, or what to do.
        private string PickingText(string job)
        {
            if (pendingMods >= 0) return job + Companion.KeyName(pendingMods, pendingVk);
            if (heldMods != 0) return job + Companion.ModNames(heldMods) + "...";
            return Waiting;
        }

        internal string TierNote { get { return tierNote.Text; } }
        internal string KeyStatus { get { return shortcut.Text + " | " + muteShortcut.Text; } }
        internal string KeysShown { get { return talkKeys.Text + " | " + muteKeys.Text + " | " + typeKeys.Text + " | " + hideKeys.Text; } }
        internal string QuietKeyShown { get { return quietKeys.Text; } }
        internal string PushKeyShown { get { return pushKeys.Text; } }
        internal string CommentsShown { get { return commentsName.Text; } }
        internal string GameKeyShown { get { return gameKeys.Text; } }
        internal string FrameKeyShown { get { return frameKeys.Text; } }
        internal bool GamingShown { get { return gamingMode.Checked; } }

        internal void ShowMic(string name)
        {
            mics.Text = "Mic: " + (name ?? "default");
            mics.Invalidate();
            // Her look at your mics is back, so a menu that's still checking fills in.
            if (micsWaiting) MicChoices(neonApp.HearingMics);
            if (mixInputsWaiting) MixInputChoices(neonApp.HearingMics);
        }

        internal void ShowSpeaker(string name)
        {
            speakers.Text = "Her speaker: " + (name ?? "Default");
            speakers.AccessibleName = "Her speaker: " + (name ?? "Default (follows Windows)");
            speakers.Invalidate();
            if (speakersWaiting) SpeakerChoices(neonApp.SpeakerDevices);
        }

        // VOICE's Mic and Her speaker menus open at once and look up your devices in the background. Until that look is
        // back, a menu says she's still checking, and picking from it or closing it stops the wait.
        private bool micsWaiting, speakersWaiting;
        internal const string CheckingSpeakers = "Still checking your speakers...", CheckingMics = "Still checking your mics...";

        private static ToolStripMenuItem Checking(string text) { return new ToolStripMenuItem(text) { Enabled = false }; }

        // Default, then the speakers her last look found, or while she's still looking, a line that says so.
        private void SpeakerChoices(List<Speaker.Output> found)
        {
            speakersWaiting = found == null;
            speakerMenu.Items.Clear();
            speakerMenu.Items.Add(Choice("Default (follows Windows)", string.IsNullOrEmpty(neonApp.SpeakerId), delegate { speakersWaiting = false; neonApp.ChooseSpeaker(null); }));
            if (found == null) { speakerMenu.Items.Add(new ToolStripSeparator()); speakerMenu.Items.Add(Checking(CheckingSpeakers)); return; }
            bool missing = !string.IsNullOrEmpty(neonApp.SpeakerId) && Speaker.Find(neonApp.SpeakerId, found) == null;
            if (found.Count > 0 || missing) speakerMenu.Items.Add(new ToolStripSeparator());
            foreach (Speaker.Output output in found)
            {
                string id = output.Id;
                speakerMenu.Items.Add(Choice(output.Name, string.Equals(id, neonApp.SpeakerId, StringComparison.OrdinalIgnoreCase), delegate { speakersWaiting = false; neonApp.ChooseSpeaker(id); }));
            }
            if (missing) speakerMenu.Items.Add(new ToolStripMenuItem(neonApp.SpeakerName) { Checked = true, Enabled = false });
        }

        private void ShowSpeakers()
        {
            SpeakerChoices(null);
            speakerMenu.Show(speakers, new Point(0, speakers.Height));
            neonApp.LookSpeakers();
        }

        internal void ShowWatchScreen(string name)
        {
            screens.Text = name ?? "All screens";
            screens.AccessibleName = "Screens to watch: " + screens.Text;
            screens.Invalidate();
        }

        private void ScreenChoices()
        {
            neonApp.RefreshWatchScreens();
            screenMenu.Items.Clear();
            screenMenu.Items.Add(Choice("All screens", string.IsNullOrEmpty(neonApp.WatchScreenId), delegate { neonApp.ChooseWatchScreen(null); }));
            List<Companion.WatchScreen> found = neonApp.WatchScreens;
            bool missing = !string.IsNullOrEmpty(neonApp.WatchScreenId) && !found.Exists(delegate(Companion.WatchScreen screen) { return string.Equals(screen.Id, neonApp.WatchScreenId, StringComparison.OrdinalIgnoreCase); });
            if (found.Count > 0 || missing) screenMenu.Items.Add(new ToolStripSeparator());
            foreach (Companion.WatchScreen screen in found)
            {
                string id = screen.Id;
                screenMenu.Items.Add(Choice(screen.Name, string.Equals(id, neonApp.WatchScreenId, StringComparison.OrdinalIgnoreCase), delegate { neonApp.ChooseWatchScreen(id); }));
            }
            if (missing) screenMenu.Items.Add(new ToolStripMenuItem(neonApp.WatchScreenName) { Checked = true, Enabled = false });
        }

        private void ShowScreens() { ScreenChoices(); screenMenu.Show(screens, new Point(0, screens.Height)); }

        internal string SpeakerShown { get { return speakers.Text; } }
        internal string WatchScreenShown { get { return screens.Text; } }

        // Her speaker's choices as a fresh look finds them, for the smoke test.
        internal string SpeakerChoicesShown { get { neonApp.RefreshSpeakers(); SpeakerChoices(neonApp.SpeakerDevices); return PickChoices(speakerMenu); } }
        internal string ScreenChoicesShown { get { ScreenChoices(); return PickChoices(screenMenu); } }

        private static string PickChoices(ContextMenuStrip menu)
        {
            List<string> choices = new List<string>();
            foreach (ToolStripItem item in menu.Items)
            {
                ToolStripMenuItem choice = item as ToolStripMenuItem;
                if (choice != null) choices.Add(choice.Text + (choice.Checked ? " (picked)" : ""));
            }
            return string.Join(" | ", choices.ToArray());
        }

        internal void PickSpeakerChoice(int at) { neonApp.RefreshSpeakers(); SpeakerChoices(neonApp.SpeakerDevices); speakerMenu.Items[at == 0 ? 0 : at + 1].PerformClick(); }

        // The sound page's device menus opened as a click opens them and read as they show now, for the smoke test's slow
        // devices. DeviceMenuOpen goes by number: Her speaker, Mic, her mix's Input, then its Output.
        internal void OpenSpeakerMenu() { ShowSpeakers(); }
        internal void OpenMixInputs() { ShowMixInputs(mixInput); }
        internal void OpenMixOutputs() { ShowMixOutputs(mixOutput); }
        internal string SpeakerMenuShown { get { return PickChoices(speakerMenu); } }
        internal string MicMenuShown { get { return PickChoices(micMenu); } }
        internal string MixInputMenuShown { get { return PickChoices(mixInputMenu); } }
        internal string MixOutputMenuShown { get { return PickChoices(mixOutputMenu); } }
        internal string MicShown { get { return mics.Text; } }
        internal bool DeviceMenuOpen(int which) { return new[] { speakerMenu, micMenu, mixInputMenu, mixOutputMenu }[which].Visible; }
        internal void CloseDeviceMenus() { foreach (ContextMenuStrip menu in new[] { speakerMenu, micMenu, mixInputMenu, mixOutputMenu }) menu.Close(); }
        internal void PickScreenChoice(int at) { ScreenChoices(); screenMenu.Items[at == 0 ? 0 : at + 1].PerformClick(); }

        // On a small desktop Windows clamps the window narrower than its page, so a clamped window skips the inside-the-window checks, like Outside's callers.
        internal string DeviceRowsFit()
        {
            if (!paged)
            {
                if (Hidden(speakers) || !speakers.Visible || !PageClamped && !ClientRectangle.Contains(speakers.Bounds)) return "Her speaker is hidden or outside VOICE";
                if (speakers.Top < Math.Max(mics.Bottom, micTest.Bottom) || hearingNote.Top < speakers.Bottom) return "Her speaker overlaps the mic or hearing row";
                foreach (Control control in Controls)
                    if (control != speakers && control.Visible && !Hidden(control) && control.Bounds.IntersectsWith(speakers.Bounds)) return "Her speaker overlaps " + control.Text;
            }
            else
            {
                if (Hidden(screens) || !screens.Visible || !PageClamped && !PageArea.Contains(screens.Bounds)) return "Screens is hidden or outside WATCH";
                // Remember what she sees went up to Chat & Reactions in the regroup, so it counts only while it sits below Watch.
                if (screens.Top < watch.Bottom || caughtUp.Top > watch.Top && caughtUp.Top < screens.Bottom)
                    return "Screens overlaps a WATCH row (Watch my screen " + watch.Bounds + ", Screens " + screens.Bounds + ", Remember what she sees " + caughtUp.Bounds + ")";
            }
            return TextFits() ?? Overlap() ?? (paged && !PageClamped ? Outside() : null);
        }

        internal void ShowMicTest(bool listening, double level, bool muted)
        {
            micTest.Text = listening ? "Stop" : "Test";
            double db = level <= 0 ? -96 : Math.Max(-96, 20 * Math.Log10(level));
            micTest.Meter = listening ? (db + 96) / 96 : -1;
            micTest.AccessibleName = listening ? "Stop microphone test. " + (muted ? "Mic muted" : "Input level " + db.ToString("0") + " dB") : "Test microphone input";
            micTest.Invalidate();
            if (listening) VoiceNote(muted ? "Your mic is muted. Unmute it to test." : "Mic level: " + (level <= 0 ? "silence" : db.ToString("0") + " dB") + ". Speak now; click Stop when done.", false);
        }

        internal bool MicTesting { get { return micTest.Text == "Stop" && micTest.Meter >= 0; } }

        internal void PickHearingMic() { ShowMics(); }
        internal void PickHearingChoice(int choice) { hearingMenu.Items[choice].PerformClick(); }
        internal bool HearingMicMenuShown { get { return micMenu.Visible; } }
        internal void CloseHearingMicMenu() { micMenu.Close(); }

        private void ShowMics()
        {
            MicChoices(null);
            micMenu.Show(mics, new Point(0, mics.Height));
            neonApp.LookMics();
        }

        // Windows default, then the mics her last look found, or while she's still looking, a line that says so.
        private void MicChoices(List<Mic> found)
        {
            string chosen = neonApp.MicId;
            micsWaiting = found == null;
            micMenu.Items.Clear();
            micMenu.Items.Add(Choice("Windows default", found == null ? string.IsNullOrEmpty(chosen) : Ears.Find(chosen, found) == null, delegate { micsWaiting = false; neonApp.ChooseMic(null); }));
            if (found == null) { micMenu.Items.Add(new ToolStripSeparator()); micMenu.Items.Add(Checking(CheckingMics)); return; }
            if (found.Count > 0) micMenu.Items.Add(new ToolStripSeparator());
            foreach (Mic mic in found)
            {
                string id = mic.Id;
                micMenu.Items.Add(Choice(mic.Name, id == chosen, delegate { micsWaiting = false; neonApp.ChooseMic(id); }));
            }
        }

        internal void ShowHearing(HearingStatus status)
        {
            bool same = hearingNote.Text == status.Text && hearingNote.ForeColor == (status.Problem ? Hot : Faint) && hearingActions.Length == status.Actions.Length;
            if (same) for (int i = 0; i < hearingActions.Length; i++) if (hearingActions[i] != status.Actions[i]) { same = false; break; }
            if (same) return;
            hearingNote.Text = status.Text;
            hearingNote.AccessibleName = status.Text;
            hearingNote.ForeColor = status.Problem ? Hot : Faint;
            bool wasFolded = hearingActions.Length == 0;
            hearingActions = status.Actions;
            for (int i = 0; i < hearingFixes.Length; i++)
            {
                bool shown = i < status.Actions.Length;
                hearingFixes[i].Visible = shown;
                if (shown) hearingFixes[i].AccessibleName = hearingFixes[i].Text = HearingStatus.Name(status.Actions[i]);
            }
            if (loaded && wasFolded != (hearingActions.Length == 0)) Arrange(expanded);
        }

        internal string HearingText { get { return hearingNote.Text; } }
        internal bool HearingTextFits { get { return TextRenderer.MeasureText(hearingNote.Text, hearingNote.Font).Width <= hearingNote.ClientSize.Width; } }
        internal bool HearingWarning { get { return hearingNote.ForeColor == Hot; } }
        internal string HearingButtons { get { return string.Join(" | ", Array.ConvertAll(hearingActions, HearingStatus.Name)); } }
        internal string HearingShown { get { return hearingChoice.Text; } }

        internal void PressHearing(int button) { hearingFixes[button].PerformClick(); }

        internal bool HearingActionsFit { get { return HearingActionsMisfit == null; } }

        // What keeps the hearing note and its fixes from fitting, or null when they do.
        internal string HearingActionsMisfit
        {
            get
            {
                if (string.IsNullOrEmpty(hearingNote.AccessibleName)) return "the note has no name";
                if (hearingNote.Bottom > muteShortcut.Top) return "the note's bottom " + hearingNote.Bottom + " is under the mute key's top " + muteShortcut.Top;
                if (hearingActions.Length > 0 && hearingNote.Bottom > hearingFixes[0].Top) return "the note's bottom " + hearingNote.Bottom + " is under the first fix's top " + hearingFixes[0].Top;
                if (hearingActions.Length > 0 && hearingFixes[0].Bottom > muteShortcut.Top) return "the first fix's bottom " + hearingFixes[0].Bottom + " is under the mute key's top " + muteShortcut.Top;
                for (int i = 0; i < hearingFixes.Length; i++)
                {
                    if (hearingFixes[i].Visible != (i < hearingActions.Length)) return "fix " + i + " shown " + hearingFixes[i].Visible + " with " + hearingActions.Length + " action(s)";
                    if (i < hearingActions.Length && (string.IsNullOrEmpty(hearingFixes[i].AccessibleName) || hearingFixes[i].Text != HearingStatus.Name(hearingActions[i]))) return "fix " + i + " reads " + hearingFixes[i].Text;
                }
                return hearingFixes[0].Bounds.IntersectsWith(hearingFixes[1].Bounds) ? "the two fixes overlap, " + hearingFixes[0].Bounds + " and " + hearingFixes[1].Bounds + " in " + (hearingFixes[0].Parent == null ? "nothing" : hearingFixes[0].Parent.GetType().Name + " " + hearingFixes[0].Parent.Bounds) : null;
            }
        }

        internal bool HearingChoiceFits { get { return !Hidden(hearingChoice) && !string.IsNullOrEmpty(hearingChoice.AccessibleName); } }

        internal string MicStatus { get { return "mic | " + mics.Text + " | " + (keyHelp.Visible ? "help" : "-") + " | " + (shortcut.Visible ? (shortcutReady ? "keys" : "taken") : "-") + " | " + (muteShortcut.Visible ? (muteReady ? "mute" : "taken") : "-"); } }

        // Windows' Online speech recognition switch is hard to find (Baguettboy couldn't), so a note that asks for it opens its page.
        internal void VoiceNote(string text, bool problem)
        {
            speechFix = text != null && text != hearingNote.Text && text.IndexOf("Online speech recognition", StringComparison.Ordinal) >= 0;
            voiceNote.Text = speechFix ? text + OpenSpeech : text;
            voiceNote.ForeColor = problem ? Hot : Faint;
            voiceNote.Cursor = speechFix ? Cursors.Hand : Cursors.Default;
        }

        internal const string OpenSpeech = " Click to open it.";
        internal bool SpeechFixShown { get { return speechFix && voiceNote.Cursor == Cursors.Hand && voiceNote.Text.EndsWith(OpenSpeech, StringComparison.Ordinal); } }

        internal string VoiceNoteText { get { return voiceNote.Text; } }
        internal bool VoiceNoteWarning { get { return voiceNote.ForeColor == Hot; } }

        internal void UpdateNote(string text, bool problem)
        {
            updateNote.Text = text;
            updateNote.ForeColor = problem ? Hot : Faint;
        }

        internal string UpdateStatus { get { return updateNote.Text; } }

        internal string VoiceStatus { get { return voiceNote.Text + " | " + voiceEntry.Box.Text + " | " + speechModels.Text + " | " + connect.Text; } }
        private void Connect()
        {
            string typed = keyEntry.Box.Text.Trim();
            if (typed.Length > 0) { keyEntry.Box.Text = ""; neonApp.ConnectVoice(typed); }
            else if (keySaved) neonApp.ForgetVoice();
            else keyEntry.Box.Focus();
        }

        private void Relabel()
        {
            bool forget = keySaved && keyEntry.Box.Text.Trim().Length == 0;
            connect.Text = forget ? "Forget" : "Connect";
            connect.Accent = forget ? Hot : Rose;
            connect.Invalidate();
        }

        // Says whose personality she's using: theirs once personality.md has something of theirs in it. Skipped lines or a file
        // she can't read turn the key hot.
        internal void ShowPersonality()
        {
            string note = Brain.PersonalityNote;
            personalityKey.Text = Brain.PersonalityYours ? "Your personality" : "Her personality";
            personalityKey.Accent = note.Length > 0 && note != Brain.LongNote ? Hot : Brain.PersonalityYours ? Cyan : Rose;
            personalityKey.Invalidate();
        }

        private void ShowPersonalityMenu()
        {
            personalityMenu.Items.Clear();
            // The same block her right-click menu uses, built once in Companion so the two cannot drift again.
            neonApp.FillPersonality(personalityMenu.Items, false);
            personalityMenu.Items.Add(new ToolStripSeparator());
            // Her Personality settings window; personality.md itself is in the MD editor's Personality files.
            personalityMenu.Items.Add(Choice("Personality editor", false, delegate { OpenPersonalitySettings(); }));
            ToolStripMenuItem reset = Choice("Reset to her default", false, delegate { neonApp.ResetPersonality(); });
            reset.Enabled = Brain.PersonalityPath != null && System.IO.File.Exists(Brain.PersonalityPath);
            personalityMenu.Items.Add(reset);
            string note = Brain.PersonalityNote;
            if (note.Length > 0)
            {
                ToolStripMenuItem told = Choice(note, false, null);
                told.Enabled = false;
                personalityMenu.Items.Add(told);
            }
            personalityMenu.Show(personalityKey, new Point(0, personalityKey.Height));
        }

        // Its personality menu opened, as a click on its key opens it; for pictures.
        internal ContextMenuStrip OpenPersonalityMenu() { ShowPersonalityMenu(); return personalityMenu; }

        // Each time a dropdown opens it takes the Mainframe's text size as it is now, its submenus with it, so a
        // rescale or a row from her own menu never leaves it at another size.
        private readonly Dictionary<ToolStrip, Font> fitted = new Dictionary<ToolStrip, Font>();

        private void FitText(ToolStrip strip)
        {
            if (strip == null || strip.IsDisposed || SizesItself(strip)) return;
            Font now = Font;
            if (Math.Abs(strip.Font.SizeInPoints - now.SizeInPoints) > 0.05f || strip.Font.FontFamily.Name != now.FontFamily.Name)
            {
                // Its own copy: the Mainframe's goes at the next rescale, and a menu holding it throws.
                Font own = new Font(now, now.Style), was;
                bool known = fitted.TryGetValue(strip, out was);
                strip.Font = own;
                fitted[strip] = own;
                if (was != null) was.Dispose();
                if (!known)
                    strip.Disposed += delegate
                    {
                        Font last;
                        if (fitted.TryGetValue(strip, out last)) { fitted.Remove(strip); last.Dispose(); }
                    };
            }
            foreach (ToolStripItem item in strip.Items)
            {
                ToolStripDropDownItem holder = item as ToolStripDropDownItem;
                if (holder != null && holder.HasDropDownItems) FitText(holder.DropDown);
            }
        }

        // The language menu and its groups size their own text to fit the screen, so they keep it.
        private bool SizesItself(ToolStrip strip)
        {
            for (ToolStrip at = strip; at != null; )
            {
                if (at == languageMenu) return true;
                ToolStripDropDown drop = at as ToolStripDropDown;
                at = drop != null && drop.OwnerItem != null ? drop.OwnerItem.Owner : null;
            }
            return false;
        }

        // Every dropdown opened at the scale set now: its text, and its open submenus' text, at the Mainframe's size.
        // Null when they all are, else the first that isn't. The personality menu with its Mood row open is pictured.
#if CHECKS
        internal string DropdownTextAt(int percent, string picture)
        {
            float want = Font.SizeInPoints;
            Func<ToolStrip, string> off = null;
            off = delegate(ToolStrip strip)
            {
                if (Math.Abs(strip.Font.SizeInPoints - want) > 0.05f)
                    return (strip.AccessibleName ?? (strip.Items.Count > 0 ? strip.Items[0].Text : "a dropdown")) + " at " + strip.Font.SizeInPoints.ToString("0.#") + "pt, not " + want.ToString("0.#");
                foreach (ToolStripItem item in strip.Items)
                {
                    ToolStripDropDownItem holder = item as ToolStripDropDownItem;
                    if (holder == null || !holder.HasDropDownItems) continue;
                    string under = off(holder.DropDown);
                    if (under != null) return under + " (under " + item.Text + ")";
                }
                return null;
            };
            ShowPersonalityMenu();
            try
            {
                Application.DoEvents();
                ToolStripMenuItem mood = null;
                foreach (ToolStripItem item in personalityMenu.Items)
                    if (item is ToolStripMenuItem && item.Text.StartsWith("Mood:", StringComparison.Ordinal)) mood = (ToolStripMenuItem)item;
                if (mood != null) { mood.Select(); mood.ShowDropDown(); Application.DoEvents(); }
                if (picture != null)
                {
                    if (mood != null) WindowPicture.Together(picture, this, personalityMenu, mood.DropDown);
                    else WindowPicture.Together(picture, this, personalityMenu);
                }
                string first = off(personalityMenu);
                if (first != null) return first;
            }
            finally { personalityMenu.Close(); }
            foreach (ContextMenuStrip strip in Dropdowns)
            {
                if (SizesItself(strip) || strip == personalityMenu) continue;
                strip.Show(this, Point.Empty);
                Application.DoEvents();
                string wrong = strip.Items.Count == 0 ? null : off(strip);
                strip.Close();
                if (wrong != null) return wrong;
            }
            return null;
        }
#endif

        internal string PersonalityShown { get { return personalityKey.Text + (Brain.PersonalityNote.Length > 0 ? " | " + Brain.PersonalityNote : ""); } }

        // Clicks its menu item that starts with this text, as they would. False if it isn't there or can't be clicked.
        internal bool PickPersonality(string text)
        {
            ShowPersonalityMenu();
            foreach (ToolStripItem item in personalityMenu.Items)
                if (item.Text.StartsWith(text, StringComparison.Ordinal) && item.Enabled) { personalityMenu.Close(); item.PerformClick(); return true; }
            personalityMenu.Close();
            return false;
        }

        // Back from editing personality.md in her editor, her personality key catches up, and she looks at your
        // devices again in the background. It was Notepad when this was written.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (paged) SyncModOptions();
            ShowPersonality();
            if (loaded) neonApp.LookHearingDevices();
        }

        private static ToolStripMenuItem Choice(string text, bool chosen, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text, null, click);
            item.Checked = chosen;
            return item;
        }

        // Her dropdowns aren't the Mainframe's controls, so a new look reaches them through this list. A sheet's go when the
        // sheet does, and a language group's when the item it hung from is rebuilt.
        private readonly List<ContextMenuStrip> dropdowns = new List<ContextMenuStrip>();

        internal ContextMenuStrip[] Dropdowns
        {
            get
            {
                dropdowns.RemoveAll(delegate(ContextMenuStrip strip) { return strip.IsDisposed || (strip.OwnerItem != null && strip.OwnerItem.IsDisposed); });
                return dropdowns.ToArray();
            }
        }

        // Blackwall's red. Black, White and Grey turn it into a grey too dim to read on its box, so they use their Hot.
        internal static Color BlackwallInk { get { return Neon.Mono ? Neon.Hot : Neon.Tone(255, 0, 70); } }

        private ContextMenuStrip Dropdown()
        {
            ContextMenuStrip strip = new ContextMenuStrip();
            strip.Renderer = new MenuLook();
            strip.BackColor = Ground;
            strip.ForeColor = White;
            // Its own copy: rescaling disposes the Mainframe's font, and a menu holding that one throws the next time it draws (nathanZW).
            Font own = new Font(Font, Font.Style);
            strip.Font = own;
            // Gone, it leaves the list at once: its handlers hold the window it belongs to.
            strip.Disposed += delegate { own.Dispose(); dropdowns.Remove(strip); };
            strip.ShowImageMargin = false;
            strip.ShowCheckMargin = true;
            // How long it takes to show, named in her log when slow, so any dropdown's lag can be found.
            System.Diagnostics.Stopwatch took = null;
            strip.Opening += delegate { took = System.Diagnostics.Stopwatch.StartNew(); FitText(strip); };
            strip.Opened += delegate
            {
                FitText(strip);
                if (took != null && took.ElapsedMilliseconds > 150) Brain.Log("mainframe", took.ElapsedMilliseconds, "The " + (strip.AccessibleName ?? "Mainframe") + " dropdown took " + took.ElapsedMilliseconds + " ms to show, " + strip.Items.Count + " rows.");
                took = null;
            };
            dropdowns.RemoveAll(delegate(ContextMenuStrip old) { return old.IsDisposed || (old.OwnerItem != null && old.OwnerItem.IsDisposed); });
            dropdowns.Add(strip);
            return strip;
        }

        private Entry Input(int x, int y, int width, int height = 28)
        {
            Entry entry = new Entry();
            entry.Bounds = new Rectangle(x, y, width, height);
            Controls.Add(entry);
            return entry;
        }

        private void Step(int index, string mark, string text, Color colour)
        {
            stepText[index] = text;
            steps[index].Text = mark + "  " + text;
            steps[index].ForeColor = colour;
        }

        // Her buttons' semi-bold type, shared by every one on the Mainframe.
        private readonly Font strong = Type(9f, true);

        private Label Caption(string text, int x, int y, Font font, Color colour)
        {
            Label label = new Note();
            label.Text = text;
            label.Font = font;
            label.ForeColor = colour;
            label.BackColor = Ground;
            label.AutoSize = true;
            label.Location = new Point(x, y);
            Controls.Add(label);
            return label;
        }

        private Key Make(string text, int x, int y, int width, int height, EventHandler click, string topic = null)
        {
            Key key = new Key();
            key.Text = text;
            key.Font = strong;
            key.Bounds = new Rectangle(x, y, width, height);
            key.Click += click;
            Controls.Add(key);
            Explain(key, topic ?? text);
            return key;
        }

        private sealed class Note : Label
        {
            // A note that takes the mouse, like the Mods status line, shows the rest of a line cut short with "..." on hover.
            internal bool Hovers;
            // A subtitle in a panel: it moves with the row under it.
            internal bool Leads;
            // A name on one line, cut with "..." and its whole words in a tip when it is too long for its place (CutWords).
            internal bool Cuts;
            // A row's name: drawn from its left edge with no padding, as a switch draws its own, so every name starts at one x.
            internal bool Flush;

            // A line that takes no room while it has nothing to say: its height is 0 then, whatever sets its bounds, so it
            // never lies over the row lifted into its place (PanelRows), on screen or off.
            internal bool Folds { get { return folds; } set { folds = value; if (tall > 0) Height = tall; } }
            private bool folds;
            private int tall = -1;

            protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
            {
                if ((specified & BoundsSpecified.Height) != 0 && height > 0) tall = height;
                base.SetBoundsCore(x, y, width, Folds && Text.Length == 0 ? 0 : height, specified);
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                if (Folds && tall > 0) Height = tall;
            }

            // Words set right or centred keep the label's own drawing.
            private bool FlushLeft { get { return TextAlign == ContentAlignment.TopLeft || TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.BottomLeft; } }

            internal Note() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }

            protected override void OnPaintBackground(PaintEventArgs e) { Backdrop(e.Graphics, this, ScaleOf(this)); }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Flush && !Cuts && FlushLeft)
                {
                    TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                    if (TextAlign == ContentAlignment.MiddleLeft) flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
                    else if (TextAlign == ContentAlignment.BottomLeft) flags |= TextFormatFlags.Bottom | TextFormatFlags.SingleLine;
                    else flags |= AutoSize ? TextFormatFlags.SingleLine : TextFormatFlags.WordBreak;
                    if (AutoEllipsis) flags |= TextFormatFlags.EndEllipsis;
                    TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Faint, flags);
                    return;
                }
                if (!Cuts) { base.OnPaint(e); return; }
                CutWords.Draw(e.Graphics, this, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | (Flush ? TextFormatFlags.NoPadding : TextFormatFlags.Default));
            }

            protected override void OnMouseEnter(EventArgs e) { if (Cuts) CutWords.Enter(this, Text); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { if (Cuts) CutWords.Leave(this); base.OnMouseLeave(e); }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084 && !Hovers && !Cuts) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }

        // A section's title on its band: a dark strip under a teal rule, red tick, white title; every control in the
        // row draws the band too. Span is its width in design px from 14 left of the title. A heading's " >" stays in
        // its text, undrawn.
        private sealed class Head : Label
        {
            internal int Span;
            // Unruled: the band without its line at the top, where a divider above already draws one. RuleOnly: that line
            // alone, a divider with no band or title. Titled: the band from the title's left to its column's right, its rule
            // under the title and no tick.
            internal bool Unruled, RuleOnly, Titled;
            // Words at the band's right end, in line with the title (the TAMAGOTCHI strip's mood); when set, even empty,
            // the heading runs the band's width.
            internal string RightWords;

            internal Head()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                AutoSize = true;
            }

            // The band starts 8 above the title and is 27 tall, 14 left of it, so its words sit inside the plate as Settings'
            // do; a titled band is the same plate, its rule under the title and no tick. The armour's plate sits 2 lower.
            internal RectangleF Band(float s) { float up = ((Armour.On ? 3 : 8) + Taller) * s, tall = (27 + Taller + Deeper) * s; return new RectangleF(Left - 14 * s, Top - up, Span * s, tall); }

            // A band grown upward and downward by these: MAIN's, so its keys sit inside its plate. Wordless: the band keeps
            // its name for keys and saved lists but shows none, as MAIN does under its own keys.
            internal int Taller, Deeper;
            internal bool Wordless;
            // Plateless: the band keeps its place and name but draws no plate, its keys a row on the page.
            internal bool Plateless;

            internal string Shown { get { return Text.EndsWith(" >", StringComparison.Ordinal) ? Text.Substring(0, Text.Length - 2) : Text; } }

            // While Settings' panels are unlocked, a heading takes the mouse so its panel can be dragged by it.
            internal bool Draggable;
            // A panel that folds: its heading takes a click and shows Toggles' fold mark after its words, filled while open.
            internal bool Foldable, Folded;

            internal void FoldClick() { OnClick(EventArgs.Empty); }

            public override Size GetPreferredSize(Size proposed)
            {
                Size text = TextRenderer.MeasureText(Shown, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                // A wordless band takes no width: its title's box painted the page over the Remote key under it.
                if (Wordless) return new Size(0, text.Height + Padding.Vertical);
                int wide = text.Width + Padding.Horizontal + (Foldable ? (int)Math.Ceiling(20 * ScaleOf(this)) : 0);
                if (RightWords != null) wide = Math.Max(wide, (int)((Span - 24) * ScaleOf(this)));
                return new Size(wide, text.Height + Padding.Vertical);
            }

            protected override void OnPaintBackground(PaintEventArgs e) { Backdrop(e.Graphics, this, ScaleOf(this)); }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (!Wordless) TextRenderer.DrawText(e.Graphics, Shown, Font, ClientRectangle, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | (Titled ? TextFormatFlags.NoPadding : 0));
                if (!string.IsNullOrEmpty(RightWords)) TextRenderer.DrawText(e.Graphics, RightWords, Font, ClientRectangle, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                if (!Foldable) return;
                float s = ScaleOf(this);
                int words = TextRenderer.MeasureText(Shown, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                FoldMark(e.Graphics, words + 6 * s, Height / 2f, s, Cyan, !Folded);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084 && !Draggable && !Foldable) { message.Result = new IntPtr(-1); return; }
                base.WndProc(ref message);
            }
        }

        // A strip along her top or bottom edge that keeps her frame whole over settings scrolled under it.
        private sealed class Rim : Label
        {
            internal Rim()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                AutoSize = false;
                BackColor = Ground;
                Visible = false;
            }

            // Her title bar's band is drawn once and kept: settings scrolling under it never show through or redraw it,
            // only a new size, scale or colours do.
            internal bool Still;
            private Bitmap still;
            private string stillFor;

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Still) { DrawStill(e.Graphics); return; }
                Backdrop(e.Graphics, this, ((Mainframe)Parent).Unit());
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Still) return;
                Mainframe owner = (Mainframe)Parent;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.TranslateTransform(-Left, -Top);
                Edging(e.Graphics, owner, owner.Unit());
            }

            private void DrawStill(Graphics graphics)
            {
                Mainframe owner = (Mainframe)Parent;
                if (Width <= 0 || Height <= 0) return;
                float s = owner.Unit();
                string drawnFor = Bounds + "|" + owner.Size + "|" + s + "|" + Neon.PaletteStamp + "|" + picturing + "|" + owner.ArmourKey;
                if (still == null || stillFor != drawnFor)
                {
                    Bitmap made = new Bitmap(Width, Height);
                    using (Graphics paint = Graphics.FromImage(made))
                    {
                        Backdrop(paint, this, s, false);
                        paint.SmoothingMode = SmoothingMode.AntiAlias;
                        paint.TranslateTransform(-Left, -Top);
                        Edging(paint, owner, s);
                    }
                    if (still != null) still.Dispose();
                    still = made;
                    stillFor = drawnFor;
                }
                graphics.DrawImageUnscaled(still, 0, 0);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && still != null) { still.Dispose(); still = null; }
                base.Dispose(disposing);
            }

            // Pressed, her title band moves her window as her own ground does. Passed through, a press reached whatever had
            // scrolled under the band, so a drag there clicked that setting instead.
            internal static Action<Form, Point> Drag = delegate(Form form, Point screen) { Native.SendMessage(form.Handle, 0x00A1, new IntPtr(2), new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF))); };

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0084) { message.Result = new IntPtr(Still ? 1 : -1); return; }
                if (Still && message.Msg == 0x0201 && Parent is Form && Parent.IsHandleCreated)
                {
                    long at = message.LParam.ToInt64();
                    Point screen = PointToScreen(new Point(unchecked((short)(at & 0xFFFF)), unchecked((short)((at >> 16) & 0xFFFF))));
                    Capture = false;
                    Drag((Form)Parent, screen);
                    return;
                }
                base.WndProc(ref message);
            }
        }

        // A button: dark box, red rim, clipped corner; cyan for the step to take, solid cyan when picked, red to end
        // something, a chevron for a dropdown. In the voice list the left tab ticks a name and the rest of the row
        // picks only it.
        private sealed class WhoRow : Control
        {
            internal bool Ticked;
            internal bool Mood;
            // A row picked one at a time has no tick box: all of it picks.
            internal bool NoTick;
            // A small picture at its right end, like a recipe's time; a picture before its words and a note after them.
            internal Image Mark, Picture;
            internal string Note, Line;
            internal Color NoteColour = Color.Empty;
            // Done with but kept: its words dim with a line through them.
            internal bool Struck;
            internal event EventHandler Tick, Only;
            private bool hot, onTab;

            internal WhoRow()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Cursor = Cursors.Hand;
                TabStop = true;
            }

            // The width of the part that ticks. Reported as too small to hit at 16, so it is half as wide
            // again and the tick inside it grew with it.
            private int Tab { get { return NoTick ? 0 : Math.Max(18, (int)Math.Round(24 * ScaleOf(this))); } }

            protected override void OnMouseEnter(EventArgs e) { hot = true; CutWords.Enter(this, Text); Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = false; CutWords.Leave(this); Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool over = !NoTick && e.X <= Tab;
                if (over != onTab) { onTab = over; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (!NoTick && e.X <= Tab) { if (Tick != null) Tick(this, EventArgs.Empty); }
                    else if (Only != null) Only(this, EventArgs.Empty);
                }
                base.OnMouseDown(e);
            }

            protected override bool IsInputKey(Keys key) { return key == Keys.Space || key == Keys.Enter || base.IsInputKey(key); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space && Tick != null) { Tick(this, EventArgs.Empty); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter && Only != null) { Only(this, EventArgs.Empty); e.Handled = true; }
                base.OnKeyDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.Clear(Ground);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                Color face = Ticked ? Cyan : hot ? Hover : Field;
                Color rim = Ticked ? Cyan : hot ? Hot : Edge;
                Color ink = Ticked ? OnInk : Mood ? Cyan : Rose;
                using (GraphicsPath plate = Cut(box, 0, 0, 5 * s, 0))
                {
                    using (Brush brush = new SolidBrush(face)) graphics.FillPath(brush, plate);
                    if (Armour.On) Armour.Surface(graphics, plate, face, false, s);
                    using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                }
                // The tab, which is the part that ticks it.
                int tab = Tab;
                RectangleF strip = new RectangleF(line, line, tab, Height - line * 2);
                if (!NoTick) using (Brush brush = new SolidBrush(Ticked ? OnInk : onTab && hot ? Hot : Edge)) graphics.FillRectangle(brush, strip);
                if (Ticked && !NoTick)
                {
                    using (Pen pen = new Pen(Cyan, 2.4f * s))
                    {
                        float x = tab / 2f + line, y = Height / 2f;
                        graphics.DrawLine(pen, x - 4.6f * s, y, x - 0.9f * s, y + 4f * s);
                        graphics.DrawLine(pen, x - 0.9f * s, y + 4f * s, x + 4.8f * s, y - 3.7f * s);
                    }
                }
                int mark = 0, lead = 0;
                if (Mark != null)
                {
                    mark = (int)Math.Min(Height - 6 * s, 20 * s);
                    // At its own width: a mark of two circles is twice as wide as one.
                    int wide = Mark.Height > 0 ? mark * Mark.Width / Mark.Height : mark;
                    graphics.DrawImage(Mark, new Rectangle(Width - wide - (int)(10 * s), (Height - mark) / 2, wide, mark));
                    mark = wide + (int)(8 * s);
                }
                if (Picture != null)
                {
                    lead = (int)(Height - 6 * s);
                    InterpolationMode was = graphics.InterpolationMode;
                    graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    graphics.DrawImage(Picture, new Rectangle(tab + (int)(8 * s), (Height - lead) / 2, lead, lead));
                    graphics.InterpolationMode = was;
                    lead += (int)(8 * s);
                }
                if (!string.IsNullOrEmpty(Note))
                {
                    int noteWide = TextRenderer.MeasureText(Note, Font).Width + (int)(6 * s);
                    TextRenderer.DrawText(graphics, Note, Font, new Rectangle(Width - mark - (int)(12 * s) - noteWide, 0, noteWide, Height), Ticked ? OnInk : NoteColour.IsEmpty ? Cyan : NoteColour, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    mark += noteWide + (int)(8 * s);
                }
                Rectangle area = new Rectangle(tab + (int)(8 * s) + lead, 0, Width - tab - (int)(12 * s) - mark - lead, Height);
                // A second line, dim, under the first: the row's two halves.
                if (!string.IsNullOrEmpty(Line))
                {
                    Rectangle under = new Rectangle(area.X, Height / 2, area.Width, Height - Height / 2 - (int)(3 * s));
                    area = new Rectangle(area.X, (int)(3 * s), area.Width, Height / 2 - (int)(3 * s));
                    using (Font small = new Font(Font.FontFamily, Math.Max(6f, Font.Size - 1), Font.Style & ~FontStyle.Bold, Font.Unit))
                        TextRenderer.DrawText(graphics, Line, small, under, Ticked ? OnInk : Faint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
                if (Struck && !Ticked) ink = Faint;
                CutWords.Draw(graphics, this, Text, Font, area, ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                if (Struck)
                {
                    int wide = Math.Min(area.Width, TextRenderer.MeasureText(graphics, Text, Font, area.Size, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width);
                    float mid = string.IsNullOrEmpty(Line) ? Height / 2f : area.Y + area.Height / 2f;
                    using (Pen pen = new Pen(ink, Math.Max(1f, s))) graphics.DrawLine(pen, area.X, mid, area.X + wide, mid);
                }
                if (Focused && ShowFocusCues) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0);
            }
        }

        private sealed class Key : Button, Tinted
        {
            public void Recolour(Func<Color, Color> swap) { Accent = swap(Accent); }

            internal bool Ellipsis;
            internal Color Accent = Rose;
            private bool dimmed;
            internal bool Dimmed { get { return dimmed; } set { dimmed = value; Invalidate(); } }
            internal bool Loud;
            // Its words while dimmed, when not the usual grey: the amount box's Give stays a dim rose.
            internal Color? DimInk;
            internal bool Picked;
            // A light rather than a button: lit at half strength, like a dashboard lamp, so it never reads as a choice made.
            internal bool Lamp;
            internal bool StateValue;
            // What a screen reader hears as its value, like Remote on, 1 phone, so its description can stay its tip.
            private string status;
            internal string Status
            {
                get { return status; }
                set
                {
                    if (value == status) return;
                    status = value;
                    AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                }
            }
            internal bool Chevron;
            // A key of Settings' pick list: the armour's key with this icon, its words and an arrow.
            internal string Icon;
            internal int Glyph;
            internal double Meter = -1;
            // Heart puts a beating heart before its text, like Support's; Swell is the heart's size and Beat how lit its rim is.
            internal bool Heart;
            internal float Swell = 1, Beat;
            // Phone puts a little phone before its text, like Remote's, in the text's own colour (Lachy).
            internal bool Phone;
            private bool hot;
            private bool down;

            internal Key() : this(false) { }
#if CHECKS
            internal void PressCaption() { OnClick(EventArgs.Empty); }
#endif

            internal Key(bool caption)
            {
                if (caption) SetStyle(ControlStyles.Selectable, false);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Cursors.Hand;
            }

            internal void Pick(bool on) { Picked = on; AccessibilityNotifyClients(AccessibleEvents.StateChange, -1); Invalidate(); }

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            protected override AccessibleObject CreateAccessibilityInstance() { return new KeyAccess(this); }

            private sealed class KeyAccess : ControlAccessibleObject
            {
                private readonly Key key;

                internal KeyAccess(Key owner) : base(owner) { key = owner; }

                public override string Value { get { return key.Status ?? (key.StateValue ? key.Picked ? "On" : "Off" : base.Value); } set { base.Value = value; } }

                public override AccessibleStates State { get { return base.State | (key.StateValue && key.Picked ? AccessibleStates.Checked : AccessibleStates.None); } }
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }

            protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

            private void PaintPick(Graphics graphics, float s)
            {
                // Words and icons centred on the key's face, which sits above its shadow.
                RectangleF all = new RectangleF(0, 0, Width, Height);
                Armour.PickKey(graphics, all, Picked || down, s);
                Color ink = Picked ? Cyan : hot ? White : Rose;
                float icon = 14 * s;
                float face = Height - 3 * s;
                Armour.Symbol(graphics, Icon, 9 * s, (face - icon) / 2, ink, icon);
                Armour.Symbol(graphics, "right", Width - 17 * s, (face - 10 * s) / 2, Picked ? Cyan : Faint, 10 * s);
                TextRenderer.DrawText(graphics, Text, Font, Rectangle.Round(RectangleF.FromLTRB(28 * s, 0, Width - 17 * s, face)), ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                if (Marked) FocusMark(graphics, all, s, 0, 4 * s, 0);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                float x = Width / 2f;
                float y = Height / 2f;
                if (Icon != null && Armour.On) { PaintPick(graphics, s); return; }
                if (Glyph >= 6 && Glyph <= 8)
                {
                    // A plug-in setting's cell: a slash follows SECURITY, a tick allows, a cross denies.
                    Color cellInk = Dimmed ? Neon.Tone(70, 50, 60) : Glyph == 7 ? Cyan : Glyph == 8 ? Hot : hot ? White : Faint;
                    using (GraphicsPath plate = Cut(box, 0, 0, 4 * s, 0)) using (Brush fill = new SolidBrush(hot && !Dimmed ? Hover : Field)) graphics.FillPath(fill, plate);
                    using (Pen cellRim = new Pen(Dimmed ? Neon.Tone(52, 22, 32) : Glyph == 6 ? Edge : cellInk, line)) graphics.DrawRectangle(cellRim, box.X, box.Y, box.Width, box.Height);
                    using (Pen pen = new Pen(cellInk, 1.8f * s))
                    {
                        if (Glyph == 6) graphics.DrawLine(pen, x + 3.5f * s, y - 5.5f * s, x - 3.5f * s, y + 5.5f * s);
                        else if (Glyph == 7) graphics.DrawLines(pen, new[] { new PointF(x - 5f * s, y), new PointF(x - 1.5f * s, y + 4f * s), new PointF(x + 5.5f * s, y - 4.5f * s) });
                        else
                        {
                            graphics.DrawLine(pen, x - 4.5f * s, y - 4.5f * s, x + 4.5f * s, y + 4.5f * s);
                            graphics.DrawLine(pen, x - 4.5f * s, y + 4.5f * s, x + 4.5f * s, y - 4.5f * s);
                        }
                    }
                    if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 4 * s, 0);
                    return;
                }
                if (Glyph != 0)
                {
                    if (hot) using (GraphicsPath plate = Cut(box, 0, 0, 4 * s, 0)) using (Brush fill = new SolidBrush(down ? Pressed : Hover)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(hot || Glyph == 4 ? (Glyph == 2 ? Hot : Cyan) : Faint, 1.5f * s))
                    {
                        if (Glyph == 1) graphics.DrawLine(pen, x - 5 * s, y, x + 5 * s, y);
                        else if (Glyph == 5)
                        {
                            // A cog in a box, the same size as the lock: a plug-in's settings.
                            using (Pen boxPen = new Pen(pen.Color, line)) graphics.DrawRectangle(boxPen, box.X, box.Y, box.Width, box.Height);
                            graphics.DrawEllipse(pen, x - 3.5f * s, y - 3.5f * s, 7 * s, 7 * s);
                            for (int tooth = 0; tooth < 8; tooth++)
                            {
                                double angle = tooth * Math.PI / 4;
                                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                                graphics.DrawLine(pen, x + cos * 3.5f * s, y + sin * 3.5f * s, x + cos * 6f * s, y + sin * 6f * s);
                            }
                        }
                        else if (Glyph == 9)
                            // A window's maximise: one square, as thin as the minimise line.
                            graphics.DrawRectangle(pen, x - 4.5f * s, y - 4.5f * s, 9 * s, 9 * s);
                        else if (Glyph >= 3)
                        {
                            // A padlock in a box: shut while the panels are locked, its shackle up and open while they move.
                            using (Pen boxPen = new Pen(pen.Color, line)) graphics.DrawRectangle(boxPen, box.X, box.Y, box.Width, box.Height);
                            graphics.DrawRectangle(pen, x - 4.5f * s, y - 0.5f * s, 9 * s, 6.5f * s);
                            if (Glyph == 3) graphics.DrawArc(pen, x - 3 * s, y - 6.5f * s, 6 * s, 8 * s, 180, 180);
                            else
                            {
                                graphics.DrawArc(pen, x - 3 * s, y - 8.5f * s, 6 * s, 8 * s, 180, 180);
                                graphics.DrawLine(pen, x - 3 * s, y - 4.5f * s, x - 3 * s, y - 0.5f * s);
                            }
                        }
                        else
                        {
                            graphics.DrawLine(pen, x - 4.5f * s, y - 4.5f * s, x + 4.5f * s, y + 4.5f * s);
                            graphics.DrawLine(pen, x - 4.5f * s, y + 4.5f * s, x + 4.5f * s, y - 4.5f * s);
                        }
                    }
                    if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 4 * s, 0);
                    return;
                }
                bool lit = hot || (Focused && ShowFocusCues);
                Color face, rim, ink;
                if (!Enabled || Dimmed) { face = Field; rim = Neon.Tone(52, 22, 32); ink = DimInk ?? Neon.Tone(112, 94, 104); }
                else if (Picked && Lamp) { face = Toward(Field, Cyan, 0.5f); rim = face; ink = White; }
                else if (Picked) { face = hot ? Neon.Tone(160, 248, 251) : Cyan; rim = face; ink = OnInk; }
                else if (Accent == Cyan) { face = down ? Neon.Tone(18, 62, 67) : hot ? Neon.Tone(13, 45, 49) : Deep; rim = lit ? Cyan : Loud ? DeepEdge : Neon.Tone(28, 84, 92); ink = Cyan; }
                else if (Accent == Hot) { face = down ? Neon.Tone(72, 18, 30) : hot ? Neon.Tone(54, 16, 28) : Neon.Tone(34, 12, 22); rim = lit ? Neon.Tone(255, 124, 122) : Hot; ink = Neon.Tone(255, 166, 162); }
                // Remote while off wears Support's look, so the band's two keys match.
                else if (Heart || (Phone && Accent == Rose)) { face = down ? Pressed : hot ? Neon.Tone(46, 18, 34) : Toward(Neon.Tone(32, 14, 24), Neon.Tone(54, 18, 32), Beat); rim = lit ? Rose : Toward(Neon.Tone(156, 40, 56), Rose, Beat); ink = hot ? Neon.Tone(255, 194, 197) : Neon.Tone(255, 138, 144); }
                else { face = down ? Pressed : hot ? Hover : Field; rim = lit ? Hot : Edge; ink = Chevron ? Cyan : Accent; }
                if (Armour.On && Armour.HasParts)
                {
                    // The 2352 key (2651): steel; a red key keeps its red trim, a cyan one a deep cyan; lit in its colour
                    // under the pointer or while picked, its words then in that colour on the steel.
                    Color edge = Accent == Cyan ? Cyan : Hot;
                    Color? trim = !Enabled || Dimmed ? (Color?)null : Picked ? Cyan : hot || down ? edge : Accent == Hot ? Hot : Accent == Cyan ? Toward(Ground, Cyan, 0.5f) : (Color?)null;
                    Armour.Key(graphics, new RectangleF(0, 0, Width, Height), trim);
                    if (!Enabled || Dimmed) using (Brush shade = new SolidBrush(Color.FromArgb(120, Ground))) graphics.FillRectangle(shade, 0, 0, Width, Height);
                    if (Picked && Enabled && !Dimmed) ink = Lamp ? White : Cyan;
                }
                else
                    using (GraphicsPath plate = Cut(box, 0, 0, 5 * s, 0))
                    {
                        using (Brush brush = new SolidBrush(face)) graphics.FillPath(brush, plate);
                        if (Armour.On) Armour.Surface(graphics, plate, face, false, s);
                        using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                    }
                if (Chevron) Drop(graphics, Width - 19 * s, y, s, Enabled && !Dimmed ? Cyan : ink, hot);
                // On the 2352 key the words sit on its face, above its shadow.
                int faceTall = Armour.On && Armour.HasParts ? Height - (int)(2 * s) : Height;
                Rectangle area = Chevron ? new Rectangle((int)(10 * s), 0, Width - (int)(32 * s), faceTall) : new Rectangle(0, 0, Width, faceTall);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | (Chevron ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
                // In the language picked for her, read as it is drawn, so every key follows it without being told.
                string shown = Gui.T(Text);
                if (Heart && Enabled)
                {
                    // The heart and the text are centred together, 5 px apart.
                    int wide = TextRenderer.MeasureText(graphics, shown, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                    float left = (Width - (17 * s + wide)) / 2;
                    DrawHeart(graphics, left + 6 * s, y, s * Swell);
                    area = new Rectangle((int)(left + 17 * s), 0, Width - (int)(left + 17 * s), Height);
                    flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
                }
                else if (Phone)
                {
                    int wide = TextRenderer.MeasureText(graphics, shown, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                    float left = (Width - (PhoneRoom * s + wide)) / 2;
                    DrawPhone(graphics, left + 4 * s, y, s, ink, face);
                    area = new Rectangle((int)(left + PhoneRoom * s), 0, Width - (int)(left + PhoneRoom * s), Height);
                    flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
                }
                // A translation longer than the English shrinks to fit the key, down to seven tenths of its size,
                // rather than every language needing its own layout. The English is drawn as it always was.
                Font font = Font;
                Font fitted = null;
                if (!ReferenceEquals(shown, Text) && shown != Text && area.Width > 0)
                {
                    int need = TextRenderer.MeasureText(graphics, shown, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                    if (need > area.Width) font = fitted = new Font(font.FontFamily, Math.Max(font.Size * 0.7f, font.Size * area.Width / need), font.Style, font.Unit);
                }
                TextRenderer.DrawText(graphics, shown, font, area, ink, flags);
                if (fitted != null) fitted.Dispose();
                if (Meter >= 0) using (Brush meter = new SolidBrush(Cyan)) graphics.FillRectangle(meter, 3 * s, Height - 4 * s, (float)((Width - 6 * s) * Math.Max(0, Math.Min(1, Meter))), 2 * s);
                if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0);
            }

            private static Color Toward(Color from, Color to, float amount)
            {
                return Color.FromArgb(from.R + (int)((to.R - from.R) * amount), from.G + (int)((to.G - from.G) * amount), from.B + (int)((to.B - from.B) * amount));
            }

            // A 12 by 11 px heart in rose, centred on middle and drawn at size.
            private static void DrawHeart(Graphics graphics, float middleX, float middleY, float size)
            {
                PointF[] points =
                {
                    new PointF(6, 10.4f), new PointF(6, 10.4f), new PointF(0.8f, 7), new PointF(0.8f, 3.8f),
                    new PointF(0.8f, 2), new PointF(2.2f, 0.8f), new PointF(3.7f, 0.8f),
                    new PointF(4.8f, 0.8f), new PointF(5.6f, 1.5f), new PointF(6, 2.3f),
                    new PointF(6.4f, 1.5f), new PointF(7.2f, 0.8f), new PointF(8.3f, 0.8f),
                    new PointF(9.8f, 0.8f), new PointF(11.2f, 2), new PointF(11.2f, 3.8f),
                    new PointF(11.2f, 7), new PointF(6, 10.4f), new PointF(6, 10.4f)
                };
                for (int i = 0; i < points.Length; i++) points[i] = new PointF(middleX + (points[i].X - 6) * size, middleY + (points[i].Y - 5.6f) * size);
                using (GraphicsPath heart = new GraphicsPath())
                using (Brush fill = new SolidBrush(Rose))
                {
                    heart.AddBeziers(points);
                    heart.CloseFigure();
                    graphics.FillPath(fill, heart);
                }
            }

            // The phone and its text are centred together: an 8 px phone, then 6 px to the text, as wide a gap as the heart's.
            internal const float PhoneRoom = 14;

            // An 8 by 12 px phone, centred on middle: a solid body in the text's colour with its screen cut out in the key's face
            // and a home button in its chin. An outline alone read as a 0 at 100%. Snapped to whole pixels so it stays sharp.
            private static void DrawPhone(Graphics graphics, float middleX, float middleY, float s, Color ink, Color face)
            {
                int wide = (int)Math.Round(8 * s), tall = (int)Math.Round(12 * s);
                int left = (int)Math.Round(middleX - wide / 2f), top = (int)Math.Round(middleY - tall / 2f);
                int side = Math.Max(1, (int)Math.Round(1.2f * s)), brow = Math.Max(1, (int)Math.Round(1.5f * s)), chin = (int)Math.Round(3 * s);
                int button = Math.Max(2, (int)Math.Round(2 * s)), buttonTall = Math.Max(1, (int)Math.Round(1 * s));
                using (GraphicsPath body = Cut(new RectangleF(left, top, wide, tall), 1.5f * s, 1.5f * s, 1.5f * s, 1.5f * s))
                using (Brush fill = new SolidBrush(ink))
                    graphics.FillPath(fill, body);
                using (Brush screen = new SolidBrush(face))
                {
                    graphics.FillRectangle(screen, left + side, top + brow, wide - 2 * side, tall - brow - chin);
                    graphics.FillRectangle(screen, left + (wide - button) / 2, top + tall - chin + (chin - buttonTall) / 2, button, buttonTall);
                }
            }
        }

        // A fold's mark in the same place, filled: open it points down, folded it points back at its title.
        internal static void FoldMark(Graphics graphics, float left, float middle, float s, Color colour, bool open)
        {
            if (open) { Drop(graphics, left, middle, s, colour, true); return; }
            PointF[] mark = { new PointF(left + 1.25f * s, middle), new PointF(left + 7.75f * s, middle - 4.5f * s), new PointF(left + 7.75f * s, middle + 4.5f * s) };
            using (Brush brush = new SolidBrush(colour)) graphics.FillPolygon(brush, mark);
            using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
        }

        // A dropdown's ▽, drawn as an outline and filled while the mouse is on it.
        private static void Drop(Graphics graphics, float left, float middle, float s, Color colour, bool filled)
        {
            PointF[] mark = { new PointF(left, middle - 3 * s), new PointF(left + 9 * s, middle - 3 * s), new PointF(left + 4.5f * s, middle + 3.5f * s) };
            if (filled) using (Brush brush = new SolidBrush(colour)) graphics.FillPolygon(brush, mark);
            using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
        }

        private sealed class Entry : Control
        {
            internal readonly TextBox Box = new TextBox();
            internal event EventHandler Drop;
            private bool chevron;
            private string cue = "";
            private bool hot;

            internal Entry()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Cursor = Cursors.IBeam;
                Box.BorderStyle = BorderStyle.None;
                Box.BackColor = Well;
                Box.ForeColor = White;
                Box.GotFocus += delegate { Invalidate(); };
                Box.LostFocus += delegate { Invalidate(); };
                Box.HandleCreated += delegate { ShowCue(); };
                Controls.Add(Box);
            }

            internal string Cue { get { return cue; } set { cue = value ?? ""; ShowCue(); } }

            internal bool Chevron { get { return chevron; } set { chevron = value; PerformLayout(); Invalidate(); } }

            internal bool Marked { get { return Box.Focused && ShowFocusCues; } }

            internal bool Opens { get { return chevron && Drop != null; } }

            internal void Open() { if (Drop != null) Drop(this, EventArgs.Empty); }

            private float Unit() { return ScaleOf(this); }

            private bool OnChevron(int x) { return Chevron && x >= Width - 28 * Unit(); }

            private void ShowCue() { if (Box.IsHandleCreated) Native.SendMessage(Box.Handle, 0x1501, new IntPtr(1), cue); }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                float s = Unit();
                int left = (int)(10 * s);
                int right = (int)((Chevron ? 28 : 10) * s);
                int height = Box.Multiline ? Height - left * 2 : OneLine();
                Box.SetBounds(left, (Height - height) / 2, Math.Max(1, Width - left - right), height);
            }

            // One line's height in this box, from the font's own metrics at a given resolution: a text box's own
            // measurement needs a device, which can throw. Plus what Windows adds: the borders and the gap.
            private int OneLine()
            {
                try { return Box.PreferredHeight; }
                catch (ArgumentException)
                {
                    Font font = Box.Font;
                    float dpi = Box.IsHandleCreated ? Box.DeviceDpi : 96;
                    return (int)Math.Ceiling(font.GetHeight(dpi)) + SystemInformation.BorderSize.Height * 4 + 3;
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool over = OnChevron(e.X);
                Cursor = over ? Cursors.Hand : Cursors.IBeam;
                if (over != hot) { hot = over; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (!OnChevron(e.X)) Box.Focus();
                    else if (Drop != null) Drop(this, EventArgs.Empty);
                }
                base.OnMouseDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = Unit();
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                using (GraphicsPath plate = Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(Well)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(Box.Focused ? Cyan : WellEdge, line)) graphics.DrawPath(pen, plate);
                }
                if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0);
                if (Chevron) Mainframe.Drop(graphics, Width - 19 * s, Height / 2f, s, Cyan, hot);
            }
        }

        internal sealed class NoteWindow : FramedWindow
        {
            private readonly WrittenNote note;
            private readonly TextBox draft;
            private readonly Label status;
            private readonly Button close, reload;
            private bool discard;
            private SlimBar draftBar;

            internal NoteWindow(WrittenNote page, string title) : base(true)
            {
                note = page;
                Text = title;
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                BackColor = Ground;
                ForeColor = White;
                Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                ClientSize = new Size(580, 460);
                MinimumSize = new Size(380, 300);
                Label path = new Label { Text = note.Path, Bounds = new Rectangle(16, 14, 548, 24), AutoEllipsis = true, ForeColor = Faint, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AccessibleName = "Note file" };
                draft = new TextBox { Text = note.Text, Multiline = true, AcceptsReturn = true, AcceptsTab = true, WordWrap = true, ScrollBars = ScrollBars.None, MaxLength = int.MaxValue, Bounds = new Rectangle(16, 44, 540, 324), BorderStyle = BorderStyle.FixedSingle, BackColor = Field, ForeColor = White, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, AccessibleName = title };
                // Her own bar rather than Windows' grey one. The box still scrolls itself by typing, by the
                // wheel and by the arrow keys; this follows it and drives it.
                draftBar = new SlimBar { Bounds = new Rectangle(560, 44, SlimBar.Thin, 324), BackColor = Ground, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right };
                draftBar.Watch(draft);
                Controls.Add(draftBar);
                status = new Label { Bounds = new Rectangle(16, 376, 548, 34), ForeColor = Cyan, Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
                Button save = DialogButton("Save", 16, 414, 100, Cyan);
                reload = DialogButton("Reload", 124, 414, 164, Edge);
                close = DialogButton("Close", 464, 414, 100, Edge);
                save.Anchor = reload.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                save.Click += delegate { SaveDraft(); };
                reload.Click += delegate { ReloadNote(true); };
                close.Click += delegate { discard = true; Close(); };
                draft.TextChanged += delegate { close.Text = Dirty ? "Discard" : "Close"; reload.Text = Dirty ? "Discard + reload" : "Reload"; status.Text = Dirty ? "Unsaved changes." : ""; };
                FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (!discard && Dirty && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; status.Text = "Save your changes, or press Discard."; }
                };
                Controls.AddRange(new Control[] { path, draft, status, save, reload, close });
            }

            private bool Dirty { get { return draft.Text.Replace("\r\n", "\n") != note.Text.Replace("\r\n", "\n"); } }
            internal string Draft { get { return draft.Text; } set { draft.Text = value; } }
            internal string Status { get { return status.Text; } }

            internal bool SaveDraft()
            {
                string problem = note.Save(draft.Text);
                status.Text = problem ?? "Saved.";
                status.ForeColor = problem == null ? Cyan : Hot;
                close.Text = Dirty ? "Discard" : "Close";
                reload.Text = Dirty ? "Discard + reload" : "Reload";
                return problem == null;
            }

            internal void ReloadNote(bool discard = false)
            {
                if (Dirty && !discard) { status.Text = "Save your changes, or press Discard + reload."; return; }
                try { note.Reload(); draft.Text = note.Text; status.Text = "Reloaded."; }
                catch (System.IO.IOException) { status.Text = "Couldn't reload this note. Your changes are still here."; }
                catch (UnauthorizedAccessException) { status.Text = "Couldn't reload this note. Your changes are still here."; }
            }
        }

        internal sealed class PopWindow : FramedWindow
        {
            private readonly Companion neonApp;
            private readonly NumericUpDown low, high;
            private readonly Label status;

            internal PopWindow(Companion owner)
            {
                neonApp = owner;
                Text = "Pop-in times";
                AutoScaleMode = AutoScaleMode.Dpi;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MaximizeBox = MinimizeBox = false;
                BackColor = Ground;
                ForeColor = White;
                Font = Look.Mono(10f, FontStyle.Regular, GraphicsUnit.Point);
                ClientSize = new Size(440, 214);
                Label shortest = new Label { Text = "Shortest wait (minutes)", Bounds = new Rectangle(16, 18, 272, 24) };
                Label longest = new Label { Text = "Longest wait (minutes)", Bounds = new Rectangle(16, 56, 272, 24) };
                low = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = neonApp.PopMin, Bounds = new Rectangle(296, 16, 128, 26), BackColor = Field, ForeColor = White, AccessibleName = "Shortest pop-in wait in minutes" };
                high = new NumericUpDown { Minimum = 1, Maximum = int.MaxValue, Value = neonApp.PopMax, Bounds = new Rectangle(296, 54, 128, 26), BackColor = Field, ForeColor = White, AccessibleName = "Longest pop-in wait in minutes" };
                status = new Label { Text = "Check in on me still decides whether she visits.", Bounds = new Rectangle(16, 94, 408, 64), ForeColor = Faint };
                Button save = DialogButton("Save", 16, 168, 96, Cyan);
                Button preset = DialogButton("Use preset", 120, 168, 128, Edge);
                Button close = DialogButton("Close", 328, 168, 96, Edge);
                save.Click += delegate { if (Apply()) Close(); };
                preset.Click += delegate { neonApp.SetPopPace(neonApp.PopPace); Close(); };
                close.Click += delegate { Close(); };
                AcceptButton = save;
                CancelButton = close;
                Controls.AddRange(new Control[] { shortest, longest, low, high, status, save, preset, close });
            }

            internal int Low { get { return (int)low.Value; } set { low.Value = value; } }
            internal int High { get { return (int)high.Value; } set { high.Value = value; } }
            internal bool Apply()
            {
                if (neonApp.SetPopRange(Low, High)) return true;
                status.Text = "The longest wait must be at least the shortest wait.";
                status.ForeColor = Hot;
                return false;
            }
        }

        private sealed class Readout
        {
            private readonly Slider slider;

            internal Readout(Slider slider) { this.slider = slider; }

            internal string Text { get { return slider.Shown; } set { slider.Shown = value; } }

            internal Color ForeColor { get { return slider.Ink; } set { slider.Ink = value; } }

            internal Rectangle Bounds { get { return slider.Bounds; } }
        }

        // Her dropdowns: a dark wine menu with a red rim round the choice under the mouse.
        private sealed class MenuColors : ProfessionalColorTable
        {
            internal static Color Back { get { return Neon.MenuBack; } }
            public override Color ToolStripDropDownBackground { get { return Back; } }
            public override Color ImageMarginGradientBegin { get { return Back; } }
            public override Color ImageMarginGradientMiddle { get { return Back; } }
            public override Color ImageMarginGradientEnd { get { return Back; } }
            public override Color MenuBorder { get { return Edge; } }
            public override Color MenuItemSelected { get { return Neon.Tone(48, 18, 32); } }
            public override Color MenuItemBorder { get { return Hot; } }
            public override Color CheckBackground { get { return DeepEdge; } }
            public override Color CheckSelectedBackground { get { return Neon.Tone(60, 160, 172); } }
            public override Color CheckPressedBackground { get { return Neon.Tone(60, 160, 172); } }
            public override Color SeparatorDark { get { return Edge; } }
            public override Color SeparatorLight { get { return Back; } }
        }

        // Her menus: a dark wine panel cut at the corners with a red rim and hot strokes. The hovered choice sits on a
        // band with a red tick and cyan words; ticks are small cyan boxes, a submenu has a ▷, and a title is rose.
        internal sealed class MenuLook : ToolStripProfessionalRenderer
        {
            internal static readonly object Title = new object();
            internal static Color Panel { get { return MenuColors.Back; } }
            internal static Color Ink { get { return White; } }
            private static Color Chosen { get { return Neon.Tone(48, 18, 32); } }

            internal MenuLook() : base(new MenuColors()) { RoundedEdges = false; }

            private static float Unit(ToolStrip strip) { return strip.DeviceDpi / 96f; }

            protected override void Initialize(ToolStrip strip)
            {
                base.Initialize(strip);
                // Her colours go on the strip here, since WinForms hands a submenu the manager's renderer. Every menu
                // this renderer touches is dressed, and its submenus come back through here.
                strip.ForeColor = Ink;
                strip.BackColor = Panel;
                Dress(strip);
                strip.ItemAdded += delegate(object sender, ToolStripItemEventArgs added) { Dress(added.Item); };
                ToolStripDropDown drop = strip as ToolStripDropDown;
                if (drop == null) return;
                drop.DropShadowEnabled = false;
                drop.SizeChanged += delegate { Shape(drop); };
                Shape(drop);
                Scrolling(drop as ToolStripDropDownMenu);
            }

            // Her words, when what was asked for would vanish into the panel behind them. Faint on her menu is
            // a long way clear of this, so a disabled item still reads as disabled.
            private static Color Legible(Color ink, Color on)
            {
                return Math.Abs(Grey(ink) - Grey(on)) >= 36 ? ink : Ink;
            }

            private static int Grey(Color one) { return (one.R * 299 + one.G * 587 + one.B * 114) / 1000; }

            private void Dress(ToolStrip strip)
            {
                foreach (ToolStripItem item in strip.Items) Dress(item);
            }

            private void Dress(ToolStripItem item)
            {
                if (item == null) return;
                item.ForeColor = Ink;
                ToolStripMenuItem one = item as ToolStripMenuItem;
                if (one == null || !one.HasDropDownItems || one.DropDown.Renderer == this) return;
                one.DropDown.Renderer = this;
            }

            // Cuts a menu to its clipped corners: big at the top left and bottom right, small at the others.
            private static void Shape(ToolStripDropDown drop)
            {
                if (drop.Width <= 0 || drop.Height <= 0) return;
                float s = Unit(drop);
                Neon.Clip(drop, 10 * s, 4 * s);
            }

            // A menu taller than its screen gets her own scroll arrows, scrolls on the wheel and while the mouse rests
            // on an arrow, and opens with the ticked choice in view (Ashy).
            private const System.Reflection.BindingFlags Inner = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            private static readonly System.Reflection.PropertyInfo NeedsScroll = typeof(ToolStripDropDownMenu).GetProperty("RequiresScrollButtons", Inner);
            private static readonly System.Reflection.PropertyInfo UpButton = typeof(ToolStripDropDownMenu).GetProperty("UpScrollButton", Inner);
            private static readonly System.Reflection.PropertyInfo DownButton = typeof(ToolStripDropDownMenu).GetProperty("DownScrollButton", Inner);
            private static readonly System.Reflection.MethodInfo ScrollOne = typeof(ToolStripDropDownMenu).GetMethod("ScrollInternal", Inner, null, new[] { typeof(bool) }, null);
            private static readonly System.Reflection.MethodInfo PlaceButtons = typeof(ToolStripDropDownMenu).GetMethod("UpdateScrollButtonLocations", Inner, null, System.Type.EmptyTypes, null);
            private static readonly Dictionary<int, Bitmap> blanks = new Dictionary<int, Bitmap>();
            [ThreadStatic] private static HashSet<ToolStripDropDownMenu> scrolling;
            [ThreadStatic] private static List<ToolStripDropDownMenu> open;   // oldest first
            [ThreadStatic] private static Clock.Ticker drift;
            [ThreadStatic] private static Label drifting;
            [ThreadStatic] private static ToolStripDropDownMenu wheeled;
            [ThreadStatic] private static int turned;

            private static bool CanScroll { get { return NeedsScroll != null && UpButton != null && DownButton != null && ScrollOne != null && PlaceButtons != null; } }

            internal static bool HasArrows(ToolStripDropDown drop) { ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu; return menu != null && scrolling != null && scrolling.Contains(menu); }

            internal static bool Scrolls(ToolStripDropDown drop)
            {
                ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu;
                return menu != null && CanScroll && (bool)NeedsScroll.GetValue(menu, null);
            }

            internal static Label Arrow(ToolStripDropDown drop, bool up) { return ((ToolStripControlHost)(up ? UpButton : DownButton).GetValue(drop, null)).Control as Label; }

            private static void Scrolling(ToolStripDropDownMenu menu)
            {
                if (menu == null || !CanScroll) return;
                if (scrolling == null)
                {
                    scrolling = new HashSet<ToolStripDropDownMenu>();
                    open = new List<ToolStripDropDownMenu>();
                    Application.AddMessageFilter(new WheelTaker());
                }
                if (!scrolling.Add(menu)) return;
                menu.Disposed += delegate { if (scrolling != null) { scrolling.Remove(menu); open.Remove(menu); } };
                foreach (bool up in new[] { true, false })
                {
                    bool upward = up;
                    Label arrow = Arrow(menu, up);
                    if (arrow == null) continue;
                    arrow.BackColor = Panel;
                    typeof(Control).GetProperty("DoubleBuffered", Inner).SetValue(arrow, true, null);
                    arrow.Paint += delegate(object sender, PaintEventArgs e) { PaintArrow(e.Graphics, menu, arrow, upward); };
                    arrow.EnabledChanged += delegate { arrow.Invalidate(); };
                    arrow.MouseEnter += delegate { Drift(arrow); };
                    arrow.MouseLeave += delegate { if (drifting == arrow) drifting = null; arrow.Invalidate(); };
                }
                Sized(menu);
                // A submenu WinForms makes for an item uses this look without being handed it, so it's set up as its parent opens.
                menu.Opening += delegate
                {
                    Sized(menu);
                    foreach (ToolStripItem item in menu.Items)
                    {
                        ToolStripMenuItem parent = item as ToolStripMenuItem;
                        if (parent != null && parent.HasDropDownItems) Scrolling(parent.DropDown as ToolStripDropDownMenu);
                    }
                };
                menu.Opened += delegate
                {
                    open.Remove(menu);
                    open.Add(menu);
                    PlaceButtons.Invoke(menu, null);
                    ShowTicked(menu);
                };
                // A menu shown again while it was still open has its Closed come after its Opened, so it is taken off
                // only once it is really closed, or the wheel would lose it.
                menu.Closed += delegate { if (!menu.Visible) open.Remove(menu); };
            }

            // A scroll button is as tall as its picture and 4 px, so a clear picture sizes it to her scale.
            private static void Sized(ToolStripDropDownMenu menu)
            {
                int tall = (int)Math.Round(12 * Unit(menu));
                Bitmap blank;
                lock (blanks) if (!blanks.TryGetValue(tall, out blank)) blanks[tall] = blank = new Bitmap(1, tall);
                foreach (bool up in new[] { true, false })
                {
                    Label arrow = Arrow(menu, up);
                    if (arrow != null && arrow.Image != blank) arrow.Image = blank;
                }
            }

            // Her panel and rim under the button, then a cyan arrow, or a faint outline at the end of the list.
            private static void PaintArrow(Graphics graphics, ToolStripDropDownMenu menu, Label arrow, bool up)
            {
                float s = Unit(menu);
                GraphicsState state = graphics.Save();
                graphics.TranslateTransform(-arrow.Left, -arrow.Top);
                Ground(graphics, menu);
                Neon.Frame(graphics, menu.Size, s, 10 * s, 4 * s, 30 * s, 18 * s);
                graphics.Restore(state);
                if (arrow.Enabled && drifting == arrow)
                    using (Brush band = new SolidBrush(Chosen)) graphics.FillRectangle(band, 4 * s, 1, arrow.Width - 8 * s, arrow.Height - 2);
                float x = arrow.Width / 2f, y = arrow.Height / 2f, half = 6 * s, rise = 3 * s;
                PointF[] mark = up
                    ? new[] { new PointF(x - half, y + rise), new PointF(x, y - rise), new PointF(x + half, y + rise) }
                    : new[] { new PointF(x - half, y - rise), new PointF(x, y + rise), new PointF(x + half, y - rise) };
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (arrow.Enabled) using (Brush fill = new SolidBrush(Cyan)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(arrow.Enabled ? Cyan : Faint, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
                graphics.SmoothingMode = was;
            }

            // Resting the mouse on an arrow keeps scrolling that way, like a Windows menu.
            private static void Drift(Label arrow)
            {
                drifting = arrow;
                arrow.Invalidate();
                if (drift == null)
                {
                    drift = new Clock.Ticker("menu drift") { Interval = 60 };
                    drift.Tick += delegate
                    {
                        Label over = drifting;
                        ToolStripDropDownMenu menu = over == null ? null : over.Parent as ToolStripDropDownMenu;
                        if (menu == null || !menu.Visible || !over.Enabled || !over.ClientRectangle.Contains(over.PointToClient(Cursor.Position))) { drift.Stop(); return; }
                        Step(menu, over == Arrow(menu, false));
                    };
                }
                drift.Start();
            }

            // One row up or down while there's more that way: asked for more, WinForms scrolls past the last row.
            internal static bool Step(ToolStripDropDown drop, bool down)
            {
                ToolStripDropDownMenu menu = drop as ToolStripDropDownMenu;
                if (!Scrolls(menu)) return false;
                ToolStripItem edge = (ToolStripItem)(down ? DownButton : UpButton).GetValue(menu, null);
                if (!edge.Enabled) return false;
                ScrollOne.Invoke(menu, new object[] { !down });
                return true;
            }

            // A long list opens with its tick about halfway down, like her model among hundreds.
            private static void ShowTicked(ToolStripDropDownMenu menu)
            {
                if (!Scrolls(menu)) return;
                ToolStripItem ticked = null;
                foreach (ToolStripItem item in menu.Items)
                {
                    ToolStripMenuItem choice = item as ToolStripMenuItem;
                    if (choice != null && choice.Checked && choice.Available) { ticked = choice; break; }
                }
                if (ticked == null) return;
                for (int rows = menu.Items.Count; rows > 0; rows--)
                {
                    Rectangle view = menu.DisplayRectangle;
                    if (ticked.Bounds.Top < view.Top) { if (!Step(menu, false)) return; }
                    else if (ticked.Bounds.Top > view.Top + view.Height / 2) { if (!Step(menu, true)) return; }
                    else return;
                }
            }

            // While one of her menus is open a wheel turn scrolls it, the one under the mouse or else the newest that scrolls, and
            // never the window behind, the way a Windows menu holds the wheel.
            internal static bool Wheel(Message m)
            {
                if (m.Msg != 0x020A || open == null) return false;
                open.RemoveAll(delegate(ToolStripDropDownMenu menu) { return menu.IsDisposed || !menu.Visible; });
                // Any of hers showing that the list lost track of is taken back in.
                if (scrolling != null)
                    foreach (ToolStripDropDownMenu menu in scrolling)
                        if (!menu.IsDisposed && menu.Visible && !open.Contains(menu)) open.Add(menu);
                if (open.Count == 0) return false;
                long at = m.LParam.ToInt64();
                Point point = new Point(unchecked((short)(at & 0xFFFF)), unchecked((short)((at >> 16) & 0xFFFF)));
                ToolStripDropDownMenu target = null;
                for (int i = open.Count - 1; i >= 0 && target == null; i--) if (open[i].Bounds.Contains(point)) target = open[i];
                for (int i = open.Count - 1; i >= 0 && target == null; i--) if (Scrolls(open[i])) target = open[i];
                if (target == null) return true;
                if (target != wheeled) { wheeled = target; turned = 0; }
                turned += unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF));
                int notches = turned / 120;
                turned -= notches * 120;
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines < 1 || lines > 20) lines = 3;
                for (int row = 0; row < Math.Abs(notches) * lines; row++) if (!Step(target, notches < 0)) break;
                return true;
            }

            private sealed class WheelTaker : IMessageFilter
            {
                public bool PreFilterMessage(ref Message m) { return Wheel(m); }
            }

            private static void Ground(Graphics graphics, ToolStrip strip)
            {
                float s = Unit(strip);
                Size size = strip.Size;
                using (Brush ground = new SolidBrush(Panel)) graphics.FillRectangle(ground, 0, 0, size.Width, size.Height);
                float glow = Math.Min(size.Height, 90 * s);
                using (LinearGradientBrush wine = new LinearGradientBrush(new RectangleF(0, -1, 16, glow + 2), Glow, Panel, LinearGradientMode.Vertical))
                {
                    wine.Blend = Fade;
                    graphics.FillRectangle(wine, 0, 0, size.Width, glow);
                }
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderToolStripBackground(e); return; }
                Ground(e.Graphics, e.ToolStrip);
            }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) base.OnRenderImageMargin(e);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderToolStripBorder(e); return; }
                float s = Unit(e.ToolStrip);
                Neon.Frame(e.Graphics, e.ToolStrip.Size, s, 10 * s, 4 * s, 30 * s, 18 * s);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderMenuItemBackground(e); return; }
                ToolStripItem item = e.Item;
                if (!item.Enabled || !(item.Selected || item.Pressed)) return;
                Graphics graphics = e.Graphics;
                float s = Unit(e.ToolStrip);
                RectangleF band = new RectangleF(4 * s, 1, item.Width - 8 * s, item.Height - 2);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath plate = Cut(band, 0, 0, 5 * s, 0))
                using (Brush fill = new SolidBrush(Chosen))
                    graphics.FillPath(fill, plate);
                graphics.SmoothingMode = was;
                using (Brush tick = new SolidBrush(Hot)) graphics.FillRectangle(tick, band.Left, band.Top + 4 * s, 2.5f * s, Math.Max(1, band.Height - 8 * s));
            }

            // Drawn here rather than by the base, which greys out every disabled item, the menu's rose title too.
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                ToolStripItem item = e.Item;
                Color colour = item.Tag == Title ? Rose : !item.Enabled ? Faint : (item.Selected || item.Pressed) && e.ToolStrip is ToolStripDropDown ? Cyan : e.TextColor;
                // Whatever an item was handed, it is drawn in something readable on her panel: an undressed item
                // arrives in Windows' black, invisible on her dark menu.
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, Legible(colour, Panel), e.TextFormat);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderItemCheck(e); return; }
                Graphics graphics = e.Graphics;
                float s = Unit(e.ToolStrip);
                Rectangle area = e.ImageRectangle;
                float side = Math.Max(6 * s, Math.Min(area.Width, area.Height) - 4 * s);
                RectangleF box = new RectangleF(area.Left + (area.Width - side) / 2f, area.Top + (area.Height - side) / 2f, side, side);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath plate = Cut(box, 0, 0, 3 * s, 0))
                using (Brush fill = new SolidBrush(e.Item.Enabled ? Cyan : Faint))
                    graphics.FillPath(fill, plate);
                using (Pen tick = new Pen(OnInk, 1.6f * s))
                {
                    tick.LineJoin = LineJoin.Miter;
                    graphics.DrawLines(tick, new[] { new PointF(box.Left + side * 0.22f, box.Top + side * 0.52f), new PointF(box.Left + side * 0.42f, box.Top + side * 0.72f), new PointF(box.Left + side * 0.78f, box.Top + side * 0.3f) });
                }
                graphics.SmoothingMode = was;
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                ToolStrip strip = e.Item != null ? e.Item.Owner : null;
                if (!(strip is ToolStripDropDown) || (e.Direction != ArrowDirection.Right && e.Direction != ArrowDirection.Left)) { base.OnRenderArrow(e); return; }
                Graphics graphics = e.Graphics;
                float s = Unit(strip);
                Rectangle area = e.ArrowRectangle;
                float x = area.Left + area.Width / 2f - 3 * s, y = area.Top + area.Height / 2f;
                bool right = e.Direction == ArrowDirection.Right;
                PointF[] mark = right
                    ? new[] { new PointF(x, y - 4 * s), new PointF(x + 6 * s, y), new PointF(x, y + 4 * s) }
                    : new[] { new PointF(x + 6 * s, y - 4 * s), new PointF(x, y), new PointF(x + 6 * s, y + 4 * s) };
                bool lit = e.Item != null && e.Item.Enabled && (e.Item.Selected || e.Item.Pressed);
                SmoothingMode was = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (lit) using (Brush fill = new SolidBrush(Cyan)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(lit ? Cyan : Faint, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
                graphics.SmoothingMode = was;
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                if (!(e.ToolStrip is ToolStripDropDown) || e.Vertical) { base.OnRenderSeparator(e); return; }
                float s = Unit(e.ToolStrip);
                using (Brush line = new SolidBrush(Edge)) e.Graphics.FillRectangle(line, 10 * s, e.Item.Height / 2, e.Item.Width - 20 * s, Math.Max(1, (int)s));
            }
        }

        // A row that says she is looking, with a small circle turning beside it, for a list still being filled.
        private sealed class Spinning : ToolStripMenuItem
        {
            private readonly Clock.Frames turn = new Clock.Frames("menu spinner");
            private int angle;

            internal Spinning(string text) : base(text + "        ")
            {
                Enabled = false;
                turn.Interval = 60;
                turn.Tick += delegate { angle = (angle + 30) % 360; Invalidate(); };
                turn.Start();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                int side = Math.Max(8, Height - 10);
                Rectangle ring = new Rectangle(Width - side - 10, (Height - side) / 2, side, side);
                SmoothingMode was = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen faint = new Pen(Faint, 2)) e.Graphics.DrawEllipse(faint, ring);
                using (Pen lit = new Pen(Cyan, 2)) e.Graphics.DrawArc(lit, ring, angle, 100);
                e.Graphics.SmoothingMode = was;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { turn.Stop(); turn.Dispose(); }
                base.Dispose(disposing);
            }
        }

        private sealed class ProviderSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Entry named;
            private readonly Entry address;
            private readonly Entry key;
            private readonly Key saved;
            private readonly Key ollama;
            private readonly Key book;
            private readonly ContextMenuStrip bookMenu;
            private readonly Label note;
            internal readonly float Zoom;

            internal ProviderSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Brain provider";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                // A row taller than it was, for the Ollama button, and another for the name. Crowded() fails on any overlap,
                // so each gets its own line.
                ClientSize = new Size(Wide, 484);
                Heading(this, "BRAIN PROVIDER >", new Point(24, TitleWordsTop), Display(14f), Rose, 0);
                Key close = Make("", 330, TitleKeysTop, 26, delegate { Close(); });
                close.Height = 22;
                close.Glyph = 2;
                close.AccessibleName = "Close";
                CancelButton = close;
                Caption("", 52, TitleKeysTop, Faint);
                // Her address book: every provider that has connected, so switching is a pick, not typing it all again.
                // Her own dropdown, as every list on the Mainframe is; the book has no ticks.
                bookMenu = owner.Dropdown();
                bookMenu.ShowCheckMargin = false;
                bookMenu.Opening += delegate { FillBook(); };
                book = Make("Saved providers", 28, 80, 328, delegate { bookMenu.Show(book, new Point(0, book.Height)); });
                book.Chevron = true;
                book.AccessibleName = "Saved providers: pick one to connect to it, or an app's usual address to start from";
                // A name of their own, so three keys for one provider are three entries they can tell apart.
                Caption("Name", 116, 18, Rose);
                named = Input(136, "Optional, like LM Studio or Claude work", "Provider name, optional");
                Caption("Address", 172, 18, Rose);
                address = Input(192, "http://localhost:1234/v1", "Provider base URL");
                Caption("Key", 228, 18, Rose);
                key = Input(248, "Optional. Blank means no key.", "Provider API key, optional");
                key.Box.UseSystemPasswordChar = true;
                address.Box.TextChanged += delegate { key.Box.Clear(); Kept(); };
                key.Box.TextChanged += delegate { Kept(); };
                Caption("Keys go only to this address.\nThey stay encrypted on this computer.", 288, 36, Faint);
                Key connect = Make("Connect", 28, 332, 104, delegate { Connect(); });
                connect.Accent = Cyan;
                connect.Loud = true;
                saved = Make("Use saved", 140, 332, 104, delegate { key.Box.Clear(); owner.neonApp.UseSavedProvider(); });
                Key forget = Make("Forget", 252, 332, 104, delegate { key.Box.Clear(); address.Box.Clear(); named.Box.Clear(); owner.neonApp.ForgetProvider(); });
                forget.Accent = Hot;
                // A light, like Brains in use: lit while Ollama runs on this PC. Ollama itself is in the list above,
                // picked like any provider, and she starts it on Refresh when it is installed and not running.
                ollama = Make("Ollama", 28, 368, 328, delegate { });
                ollama.Accent = Cyan;
                ollama.Lamp = true;
                ollama.Cursor = Cursors.Default;
                ollama.TabStop = false;
                ollama.AccessibleName = "Ollama on this PC: lit while it is running";
                note = Caption("", 408, 60, Faint);
                AcceptButton = connect;
                key.Box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
                FormClosed += delegate { key.Box.Clear(); };
                // Closed by them, it is hidden for CloseGrace and then goes, its key box emptied as it goes.
                FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    key.Box.Clear();
                    if (e.CloseReason != CloseReason.UserClosing || owner.Quitting || owner.IsDisposed) return;
                    e.Cancel = true;
                    Hide();
                    owner.LetGo("let go ProviderSheet", this);
                };
                VisibleChanged += delegate { if (Visible) Clock.Stop("let go ProviderSheet"); };
                // Its book's dropdown is in the Mainframe's list and holds this window through its Opening, so it goes too.
                Disposed += delegate { Clock.Stop("let go ProviderSheet"); bookMenu.Dispose(); owner.Forget(this); };
                // Like the other sheets: her Mainframe size first, then the screen it's on, and again on a move to
                // a screen with different scaling. OnLoad still places it under the Mainframe's top edge.
                if (zoom != 1f) { Grow(this, zoom); Scale(new SizeF(zoom, zoom)); }
                owner.Fit(this);
            }

            // The book, the one in use ticked. Picking one connects it with the model it last used.
            private void FillBook()
            {
                System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                try { FillBookNow(); }
                finally { if (took.ElapsedMilliseconds > 150) Brain.Log("mainframe", took.ElapsedMilliseconds, "The saved providers list was slow to fill."); }
            }

            private void FillBookNow()
            {
                bookMenu.Items.Clear();
                List<Companion.BookEntry> entries = owner.neonApp.ProviderBook();
                if (entries.Count == 0)
                {
                    ToolStripMenuItem none = new ToolStripMenuItem("None saved yet: connect one and it is kept here");
                    none.Enabled = false;
                    bookMenu.Items.Add(none);
                }
                string current = owner.neonApp.ProviderAddress, currentName = owner.neonApp.ProviderName;
                foreach (Companion.BookEntry entry in entries)
                {
                    string at = entry.Address;
                    Companion.BookEntry picked = entry;
                    ToolStripMenuItem item = new ToolStripMenuItem(entry.Name + (entry.Model == null ? "" : " · " + entry.Model) + (!entry.HasKey ? "" : " · key"), null, delegate { key.Box.Clear(); address.Box.Text = at; named.Box.Text = picked.Named ?? ""; owner.neonApp.UseBooked(at, picked.Named); });
                    item.Checked = at == current && (picked.Named ?? "") == (currentName ?? "");
                    bookMenu.Items.Add(item);
                }
                AddRunning(entries);
                AddUsual(entries);
            }

            // What is running on this PC right now and not saved: Ollama with its models, and any local server her last
            // look found. Ollama connects the way its own button does; a server fills the boxes and connects.
            private void AddRunning(List<Companion.BookEntry> entries)
            {
                List<ToolStripItem> rows = new List<ToolStripItem>();
                string[] models = owner.OllamaModelsShown;
                if (owner.neonApp.OllamaRunning && models != null && models.Length > 0 && !entries.Exists(one => one.Name == "Ollama"))
                    rows.Add(new ToolStripMenuItem("Ollama · running · " + models.Length + " model" + (models.Length == 1 ? "" : "s"), null, delegate { UseOllama(); }) { ToolTipText = Brain.ProgramTip("Ollama") });
                foreach (Cloud server in owner.neonApp.FoundServers)
                {
                    Cloud found = server;
                    string at = Brain.ServerAddress(found.Host + "/v1");
                    if (at == null || entries.Exists(one => Brain.ServerAddress(one.Address) == at)) continue;
                    rows.Add(new ToolStripMenuItem(found.Name + " · running · " + found.Model, null, delegate
                    {
                        key.Box.Clear();
                        named.Box.Text = found.Name;
                        address.Box.Text = at;
                        Connect();
                    }));
                    rows[rows.Count - 1].ToolTipText = Brain.ProgramTip(found.Name);
                }
                if (rows.Count == 0) return;
                bookMenu.Items.Add(new ToolStripSeparator());
                bookMenu.Items.Add(Title("RUNNING NOW"));
                foreach (ToolStripItem row in rows) bookMenu.Items.Add(row);
            }

            // A dim title over a part of the list, not something to pick.
            private static ToolStripMenuItem Title(string text)
            {
                ToolStripMenuItem title = new ToolStripMenuItem(text);
                title.Enabled = false;
                return title;
            }

            // The apps people run a brain in, at their usual addresses, under the book: picking one fills the boxes rather
            // than connecting, so a port they moved can be changed before Connect.
            private void AddUsual(List<Companion.BookEntry> entries)
            {
                bool first = true;
                foreach (Companion.BookEntry usual in Companion.UsualProviders)
                {
                    if (entries.Exists(one => one.Name == usual.Name)) continue;
                    if (first) { bookMenu.Items.Add(new ToolStripSeparator()); bookMenu.Items.Add(Title("OTHER LOCAL APPS · usual addresses")); first = false; }
                    Companion.BookEntry chosen = usual;
                    bookMenu.Items.Add(new ToolStripMenuItem(usual.Name + " · " + usual.Address, null, delegate
                    {
                        key.Box.Clear();
                        named.Box.Text = chosen.Name;
                        address.Box.Text = chosen.Address;
                        Say("Its usual address. Change the port if you moved it, then Connect.");
                    }));
                    bookMenu.Items[bookMenu.Items.Count - 1].ToolTipText = Brain.ProgramTip(chosen.Name);
                }
            }

            internal void Fill()
            {
                book.Text = "Saved providers";
                address.Box.Text = owner.neonApp.ProviderAddress;
                named.Box.Text = owner.neonApp.ProviderName ?? "";
                key.Box.Clear();
                Light();
                // The key box already says a blank key means none.
                Say(owner.neonApp.ProviderKeySaved ? "Address and key saved. Use saved to reconnect." : "");
            }

            internal void Say(string text)
            {
                note.Text = text;
                Kept();
            }

            private void Kept()
            {
                if (saved == null) return;
                string kept = owner.neonApp.ProviderAddress;
                saved.Enabled = kept.Length > 0 && kept == Brain.ServerAddress(address.Box.Text) && key.Box.Text.Length == 0;
            }

            internal string Status { get { return note.Text; } }

            internal bool MaskedAndEmpty { get { return key.Box.UseSystemPasswordChar && key.Box.Text.Length == 0; } }

            internal bool SavedEnabled { get { return saved.Enabled; } }

            internal void Press(string button)
            {
                foreach (Control control in Controls)
                {
                    Key key = control as Key;
                    if (key != null && key.Text == button) { key.PerformClick(); return; }
                }
                throw new Exception("That provider button was not found.");
            }

            internal void Type(string url, string secret) { address.Box.Text = url; key.Box.Text = secret; }

            internal void Connect()
            {
                string url = address.Box.Text, secret = key.Box.Text;
                key.Box.Clear();
                owner.neonApp.BookingName = named.Box.Text;
                owner.neonApp.UseProvider(url, secret);
            }

            // Ollama in one button: its port is 11434 unless OLLAMA_HOST says otherwise, and /api/tags tells a blank
            // model list from Ollama not running. The light: running with its model count, installed but stopped, or
            // not here.
            private void Light()
            {
                string[] models = owner.OllamaModelsShown;
                bool running = owner.neonApp.OllamaRunning && models != null;
                bool installed = running || OllamaExe() != null;
                ollama.Text = running ? "Ollama detected · " + models.Length + " model" + (models.Length == 1 ? "" : "s")
                    : installed ? "Ollama installed, not running" : "No Ollama on this PC";
                ollama.Picked = running;
                ollama.Dimmed = !running;
                ollama.Status = ollama.Text;
                ollama.Invalidate();
            }

            private void UseOllama()
            {
                string where = OllamaHome();
                note.Text = "Starting Ollama...";
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    string models = null, trouble = null;
                    try { models = Asked(where + "/api/tags"); }
                    catch (Exception bad) { trouble = bad.Message; }

                    // Nothing answered, but it is installed: start it rather than telling them to go and do it.
                    // Found through PATH first, because Ollama puts itself there and people move the install off the
                    // default folder, as this machine does.
                    bool installed = true;
                    if (models == null)
                    {
                        string exe = OllamaExe();
                        installed = exe != null;
                        if (exe != null && Serve(exe))
                        {
                            for (int wait = 0; wait < 24 && models == null; wait++)
                            {
                                System.Threading.Thread.Sleep(500);
                                try { models = Asked(where + "/api/tags"); trouble = null; }
                                catch (Exception bad) { trouble = bad.Message; }
                            }
                        }
                    }
                    string[] named = models == null ? new string[0] : Models(models);
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            Light();
                            if (models == null)
                            {
                                // Telling someone to start a program they have not got is the kind of dead end that
                                // makes people give up on the local brain. OpenOllamaPage has been in here the whole
                                // time with nothing calling it.
                                if (!installed)
                                {
                                    note.Text = "Ollama isn't on this PC. Get it from ollama.com,\nthen press Refresh under BRAIN.";
                                    return;
                                }
                                note.Text = "Nothing answered at " + where + ".\nStart Ollama, then press this again."
                                    + (trouble == null ? "" : "\n" + trouble);
                                return;
                            }
                            address.Box.Text = where + "/v1";
                            this.named.Box.Text = "Ollama";
                            key.Box.Clear();
                            note.Text = named.Length == 0
                                ? "Ollama is running at " + where + " but has no models yet.\nRun: ollama pull qwen2.5:7b"
                                : "Ollama found, " + named.Length + " model" + (named.Length == 1 ? "" : "s") + ": "
                                    + string.Join(", ", named, 0, Math.Min(3, named.Length)) + (named.Length > 3 ? "..." : "");
                            if (named.Length > 0) Connect();
                        });
                    }
                    catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                });
            }

            // OLLAMA_HOST can be "11434", "host:port" or a full address. All three come back as a base URL.
            private static string OllamaHome()
            {
                string set = null;
                try { set = Environment.GetEnvironmentVariable("OLLAMA_HOST"); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                set = (set ?? "").Trim();
                if (set.Length == 0) return "http://127.0.0.1:11434";
                if (set.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || set.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return set.TrimEnd('/');
                if (set.IndexOf(':') < 0) return "http://127.0.0.1:" + set;
                return "http://" + set.TrimEnd('/');
            }

            private static string OllamaExe() { return DesktopNeon.Brain.OllamaExe(); }

            private static bool Serve(string exe) { return DesktopNeon.Brain.ServeOllama(exe); }

            private static string Asked(string url)
            {
                System.Net.HttpWebRequest ask = NetPolicy.Open(NetPolicy.Models, url);
                ask.Method = "GET";
                ask.Timeout = 4000;
                ask.ReadWriteTimeout = 4000;
                ask.Proxy = null;   // a system proxy has no business in a loopback call, and stalls it
                using (System.Net.WebResponse got = ask.GetResponse())
                using (System.IO.StreamReader read = new System.IO.StreamReader(got.GetResponseStream()))
                    return read.ReadToEnd();
            }

            private static string[] Models(string json)
            {
                List<string> found = new List<string>();
                foreach (System.Text.RegularExpressions.Match one in
                    System.Text.RegularExpressions.Regex.Matches(json, "\"name\"\\s*:\\s*\"([^\"]+)\""))
                {
                    string named = one.Groups[1].Value;
                    if (!found.Contains(named)) found.Add(named);
                }
                return found.ToArray();
            }

            internal string Crowded()
            {
                for (int first = 0; first < Controls.Count; first++)
                {
                    Control a = Controls[first];
                    if (!ClientRectangle.Contains(a.Bounds)) return "a provider row leaves the panel";
                    for (int second = first + 1; second < Controls.Count; second++)
                        if (a.Bounds.IntersectsWith(Controls[second].Bounds)) return "provider rows overlap";
                    using (Bitmap paper = new Bitmap(1, 1))
                    using (Graphics graphics = Graphics.FromImage(paper))
                    {
                        string problem = CheckText(graphics, a, Point.Empty, null, a.Visible);
                        if (problem != null) return problem;
                    }
                }
                if (!key.Box.UseSystemPasswordChar) return "the provider key is visible";
                return null;
            }

            private Label Caption(string text, int y, int height, Color colour)
            {
                Label made = new Note { Text = text, ForeColor = colour, BackColor = Ground, Bounds = new Rectangle(28, y, 328, height) };
                if (colour == Rose) ((Note)made).Flush = true;
                Controls.Add(made);
                return made;
            }

            private Entry Input(int y, string cue, string name)
            {
                Entry made = new Entry { Bounds = new Rectangle(28, y, 328, 28), Cue = cue };
                made.Box.AccessibleName = made.AccessibleName = name;
                Controls.Add(made);
                return made;
            }

            private Key Make(string text, int x, int y, int width, EventHandler click)
            {
                Key made = new Key { Text = text, Font = Mainframe.Type(9f, true), Bounds = new Rectangle(x, y, width, 28) };
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                int down = (int)(48 * s);
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Clip(this, ScaleOf(this)); Invalidate(true); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(e.Graphics, this, ScaleOf(this));
                Edging(e.Graphics, this, ScaleOf(this));
            }

            private DragPace dragPace;
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Extra request JSON for the brain she's on, merged into each request it sends.
        private sealed class ThinkingSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Entry extra;
            private SlimBar extraBar;
            private readonly Label note;
            internal readonly float Zoom;
            internal string Source;

            internal ThinkingSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Extra request JSON";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                ClientSize = new Size(Wide, 356);
                Heading(this, "EXTRA REQUEST JSON >", new Point(24, TitleWordsTop), Display(14f), Rose, 0);
                Key close = Make("", 330, TitleKeysTop, 26, delegate { Close(); });
                close.Height = 22;
                close.Glyph = 2;
                close.AccessibleName = "Close";
                CancelButton = close;
                Caption("", 52, 54, Faint);
                extra = new Entry { Bounds = new Rectangle(28, 112, 328, 160) };
                extra.Box.Multiline = true;
                extra.Box.AcceptsReturn = true;
                extra.Box.ScrollBars = ScrollBars.None;
                extraBar = new SlimBar { Bounds = new Rectangle(360, 112, SlimBar.Thin, 160), BackColor = Ground };
                extraBar.Watch(extra.Box);
                Controls.Add(extraBar);
                extra.Box.AccessibleName = extra.AccessibleName = "Extra request JSON";
                Controls.Add(extra);
                Key save = Make("Save", 28, 282, 160, delegate { Save(); });
                save.Accent = Cyan;
                save.Loud = true;
                Key clear = Make("Clear", 196, 282, 160, delegate { extra.Box.Clear(); Save(); });
                clear.Accent = Hot;
                note = Caption("", 316, 34, Faint);
                FormClosed += delegate { extra.Box.Clear(); };
                if (zoom != 1f) { Grow(this, zoom); Scale(new SizeF(zoom, zoom)); }
                owner.Fit(this);
            }

            internal void Fill()
            {
                Source = owner.neonApp.ThinkingSource;
                extra.Box.Text = owner.neonApp.ThinkingExtra ?? "";
                string model = Source.Substring(Source.IndexOf('|') + 1).Trim();
                // No model picked: no line, rather than "For ."
                note.Text = model.Length > 0 ? "For " + model + "." : "";
            }

            internal void Type(string text) { extra.Box.Text = text; }

            internal void Save()
            {
                string problem = owner.neonApp.SetThinkingExtra(extra.Box.Text);
                note.Text = problem ?? (extra.Box.Text.Trim().Length == 0 ? "Cleared." : "Saved.");
            }

            internal string Status { get { return note.Text; } }

            internal string Crowded()
            {
                for (int first = 0; first < Controls.Count; first++)
                {
                    Control a = Controls[first];
                    if (!ClientRectangle.Contains(a.Bounds)) return "an extra JSON row leaves the panel";
                    for (int second = first + 1; second < Controls.Count; second++)
                        if (a.Bounds.IntersectsWith(Controls[second].Bounds)) return "extra JSON rows overlap";
                }
                return null;
            }

            private Label Caption(string text, int y, int height, Color colour)
            {
                Label made = new Note { Text = text, ForeColor = colour, BackColor = Ground, Bounds = new Rectangle(28, y, 328, height) };
                if (colour == Rose) ((Note)made).Flush = true;
                Controls.Add(made);
                return made;
            }

            private Key Make(string text, int x, int y, int width, EventHandler click)
            {
                Key made = new Key { Text = text, Font = Mainframe.Type(9f, true), Bounds = new Rectangle(x, y, width, 28) };
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                int down = (int)(48 * s);
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Clip(this, ScaleOf(this)); Invalidate(true); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(e.Graphics, this, ScaleOf(this));
                Edging(e.Graphics, this, ScaleOf(this));
            }

            private DragPace dragPace;
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // A voice model for CUSTOM LOCAL or CLOUD VOICE: a ready-made choice like Fish Audio, or their own server. Its address, an
        // optional model, voice and key, Test, and Use this server.
        private sealed class ServerSheet : Form, LookWindow
        {
            private readonly Mainframe owner;
            private readonly Label title;
            private readonly Label hint;
            private readonly Label from;
            private readonly Key service;
            private readonly ContextMenuStrip services;
            private readonly ContextMenuStrip voices;
            private readonly Label place;
            private readonly Entry url;
            private readonly Label modelName;
            private readonly Entry model;
            private readonly Label voiceName;
            private readonly Entry speaker;
            private readonly Label keyName;
            private readonly Entry key;
            private readonly Key forget;
            private readonly Key browse;
            private readonly Key test;
            private readonly Label note;
            private VoiceServer.Service picked = VoiceServer.Services[0];
            // The server their saved key belongs to, and its last characters. The key only shows as kept for that server.
            private string savedUrl;
            private string savedApi;
            private string savedTail;
            private bool addressShown = true;
            internal readonly float Zoom;

            internal ServerSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = VoiceServer.Menu;
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Mainframe.Type(9.5f);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                ClientSize = new Size(Wide, 420);
                title = Heading(this, "", new Point(24, TitleWordsTop), Display(15f), Rose, 0);
                Key shut = Make("", 330, TitleKeysTop, 26, 22, delegate { Close(); });
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                hint = Caption("", 28, 52, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                from = Caption("Voice from", 28, 112, Font, Rose);
                services = owner.Dropdown();
                service = Make(picked.Name, 28, 132, 328, 28, delegate { services.Show(service, new Point(0, service.Height)); });
                service.Chevron = true;
                service.AccessibleName = "Voice from";
                place = Caption("Address", 28, 168, Font, Rose);
                url = Input(28, 188, 328, VoiceServer.Address, "Voice server address, or a voice model's folder");
                url.Box.TextChanged += delegate { Kept(); };
                modelName = Caption("Model", 28, 224, Font, Rose);
                model = Input(28, 244, 160, "Optional", "Model name, optional");
                voiceName = Caption("Voice", 196, 224, Font, Rose);
                speaker = Input(196, 244, 160, "Optional", "Voice name or ID, optional");
                // Fish Audio's cloud lists their own voices under the Voice box's arrow. A model file's arrow picks a clip for Pocket TTS.
                voices = owner.Dropdown();
                speaker.Drop += delegate { if (picked.Api == VoiceServer.Files) PickClip(); else ListVoices(); };
                keyName = Caption("Key", 28, 280, Font, Rose);
                key = Input(28, 300, 244, "Optional", "Key. It goes only to this server, as a Bearer key");
                key.Box.UseSystemPasswordChar = true;
                forget = Make("Forget", 280, 300, 76, 28, delegate { owner.neonApp.ForgetServerKey(savedUrl, savedApi); savedTail = null; Kept(); Say("Key forgotten.", false); });
                forget.Accent = Hot;
                // A model file has no key; Browse takes its place.
                browse = Make("Browse...", 28, 300, 150, 28, delegate { Browse(); });
                browse.Visible = false;
                test = Make("Test", 28, 344, 84, 28, delegate { Try(); });
                Key use = Make("Use this server", 120, 344, 150, 28, delegate { Use(); });
                use.Accent = Cyan;
                use.Loud = true;
                AcceptButton = use;
                CancelButton = Make("Cancel", 278, 344, 78, 28, delegate { Close(); });
                note = Caption("", 28, 384, Look.Mono(8.5f, FontStyle.Regular, GraphicsUnit.Point), Faint);
                // Her Mainframe size: every font, then every place and size, before Windows scales it to the screen.
                if (zoom != 1f)
                {
                    Grow(this, zoom);
                    Scale(new SizeF(zoom, zoom));
                }
                owner.Fit(this);
                // Voice from's and Voice's menus grow and shrink with the panel when it moves to another screen.
                ((Rescaler)Tag).Follow(services, voices);
            }

            // CUSTOM LOCAL's choices or CLOUD VOICE's, with what they set up for that row, or else the service asked for ready to go.
            // A saved key shows only its last four characters.
            internal void Fill(bool cloud, string wanted)
            {
                string api, address, name, voice, tail;
                bool saved = owner.neonApp.SavedServer(cloud, out api, out address, out name, out voice, out tail);
                Text = cloud ? "Cloud voice" : "Custom local voice";
                title.Text = (cloud ? "CLOUD VOICE" : "CUSTOM LOCAL") + " >";
                ShowAddress(!cloud);
                for (int i = services.Items.Count - 1; i >= 0; i--) services.Items[i].Dispose();
                foreach (VoiceServer.Service choice in VoiceServer.Services)
                {
                    VoiceServer.Service each = choice;
                    if (Cloudy(each) == cloud) services.Items.Add(Choice(each.Name, false, delegate { Pick(each, true); }));
                }
                savedUrl = saved ? address : null;
                savedApi = api;
                savedTail = tail;
                key.Box.Text = "";
                if (saved && (wanted == null || api == wanted))
                {
                    url.Box.Text = address ?? "";
                    model.Box.Text = name ?? "";
                    speaker.Box.Text = voice ?? "";
                    Pick(VoiceServer.Find(api, address), false);
                }
                else Pick(First(cloud, wanted), true);
                Say("", false);
            }

            private static bool Cloudy(VoiceServer.Service choice) { return choice.Url != null && VoiceServer.InCloud(choice.Url, choice.Api); }

            // Fish Audio's and OpenAI's own servers never change address, so CLOUD VOICE hides the Address row and moves the rest
            // up into its place (Lachy). The address is still filled in underneath. The row is 56 px at 96 DPI, scaled
            // like the boxes in it.
            private void ShowAddress(bool shown)
            {
                if (shown == addressShown) return;
                addressShown = shown;
                int step = (int)Math.Round(56f * url.Height / 28) * (shown ? 1 : -1);
                place.Visible = url.Visible = shown;
                foreach (Control control in Controls) if (control != place && control != url && control.Top >= place.Top) control.Top += step;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + step);
            }

            // A hint over four lines, like Fish Audio's consent line, moves Voice from and the rows under it down by
            // the extra, and a shorter one brings them back. Hints wrap only once OnLoad has set their width.
            private void FitHint()
            {
                int top = Math.Max(hint.Top + (int)Math.Round(64f * url.Height / 28), hint.Bottom + (int)Math.Round(8f * url.Height / 28));
                int line = from.Top, step = top - line;
                if (step == 0) return;
                foreach (Control control in Controls) if (control.Top >= line) control.Top += step;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + step);
            }

            internal ContextMenuStrip[] Menus { get { return new[] { services, voices }; } }

            internal bool ScaledToScreen
            {
                get
                {
                    if (Math.Abs(service.Width - 328 * ScaleOf(this)) > 1 || Math.Abs(service.Height - 28 * ScaleOf(this)) > 1) return false;
                    foreach (Entry entry in new[] { url, model, speaker })
                        if (Math.Abs(entry.Box.Top - (entry.Height - entry.Box.Height) / 2) > 1 || entry.Box.Right > entry.Width) return false;
                    return true;
                }
            }

            // For the smoke test: "fits", or the first two shown controls that cross.
            internal string HintPlace
            {
                get
                {
                    for (int i = 0; i < Controls.Count; i++)
                    {
                        Control a = Controls[i];
                        if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                        for (int j = i + 1; j < Controls.Count; j++)
                        {
                            Control b = Controls[j];
                            if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                            if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                        }
                    }
                    return "fits: hint " + hint.Top + " to " + hint.Bottom + ", Voice from at " + from.Top + ", its box at " + service.Top;
                }
            }

            // The row's first choice, or in the cloud the one with that API.
            private static VoiceServer.Service First(bool cloud, string wanted)
            {
                foreach (VoiceServer.Service choice in VoiceServer.Services)
                    if (Cloudy(choice) == cloud && (wanted == null || choice.Api == wanted)) return choice;
                return VoiceServer.Services[0];
            }

            // A ready-made choice fills in its address, model and voice. The last one, any server, keeps what's typed. A model file
            // asks for its folder, a Kokoro model's language and a speaker number instead, and has no key.
            private void Pick(VoiceServer.Service choice, bool fill)
            {
                bool file = choice.Api == VoiceServer.Files;
                // A key typed for one service never goes to the next one they pick.
                bool dropped = choice != picked && key.Box.Text.Trim().Length > 0;
                if (choice != picked) key.Box.Text = "";
                picked = choice;
                service.Text = choice.Name;
                hint.Text = choice.Hint;
                FitHint();
                place.Text = file ? "Model folder" : "Address";
                url.Cue = file ? "Browse to a voice model" : VoiceServer.Address;
                modelName.Text = file ? "Language" : "Model";
                model.Cue = file ? "Kokoro only, like es" : "Optional";
                voiceName.Text = file ? "Speaker or clip" : "Voice";
                keyName.Visible = key.Visible = !file;
                browse.Visible = file;
                speaker.Cue = choice.VoiceCue;
                speaker.Chevron = file || (choice.Api == VoiceServer.Fish && choice.Url == VoiceServer.FishCloud);
                if (fill && choice.Url != null)
                {
                    url.Box.Text = choice.Url;
                    model.Box.Text = choice.Model;
                    speaker.Box.Text = choice.Speaker;
                }
                foreach (ToolStripItem item in services.Items) ((ToolStripMenuItem)item).Checked = item.Text == choice.Name;
                Kept();
                Say(!dropped ? "" : file ? "Key cleared: a model file needs none." : "Key cleared: paste the key for " + choice.Name + ".", false);
            }

            internal void Choose(string name)
            {
                foreach (ToolStripItem item in services.Items) if (item.Text == name) { item.PerformClick(); return; }
                throw new InvalidOperationException("The voice model panel has no " + name + " to pick: disposed " + IsDisposed + ", visible " + Visible + ", choices " + Choices + ".");
            }

            // Their own Fish Audio voices, listed with the key they typed or the one saved, to pick from.
            private void ListVoices()
            {
                Say("Getting your Fish Audio voices...", false);
                owner.neonApp.FishVoices(url.Box.Text, key.Box.Text, delegate(List<KeyValuePair<string, string>> found, string problem)
                {
                    if (IsDisposed) return;
                    if (problem != null) { Say(problem, true); return; }
                    voices.Items.Clear();
                    foreach (KeyValuePair<string, string> each in found)
                    {
                        string id = each.Key;
                        voices.Items.Add(Choice(each.Value, VoiceServer.FishVoice(speaker.Box.Text) == id, delegate { speaker.Box.Text = id; }));
                    }
                    if (voices.Items.Count > 0) voices.Items.Add(new ToolStripSeparator());
                    voices.Items.Add(Choice(NewFishVoice, false, delegate { MakeVoice(); }));
                    Say("", false);
                    voices.Show(speaker, new Point(0, speaker.Height));
                });
            }

            internal const string NewFishVoice = "New voice from a clip...";

            private void MakeVoice()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick 10 to 30 seconds of a voice you have the rights and consent to use";
                    dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a;*.flac)|*.wav;*.mp3;*.m4a;*.flac|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) MakeVoice(dialog.FileName);
                }
            }

            // A new private Fish Audio voice from the clip; its ID goes in the Voice box.
            internal void MakeVoice(string clip)
            {
                clip = Library.Keep(clip, Library.Voices);
                Say("Making your Fish Audio voice...", false);
                owner.neonApp.MakeFishVoice(url.Box.Text, key.Box.Text, clip, delegate(string id, string problem)
                {
                    if (IsDisposed) return;
                    if (problem != null) { Say(problem, true); return; }
                    speaker.Box.Text = id;
                    Say("Made your Fish Audio voice. Press Test to hear it.", false);
                });
            }

            // Their Fish Audio voices' names in its Voice menu, for the smoke test.
            internal string Voices
            {
                get
                {
                    List<string> names = new List<string>();
                    foreach (ToolStripItem item in voices.Items) names.Add(item is ToolStripMenuItem ? item.Text + (((ToolStripMenuItem)item).Checked ? " (picked)" : "") : "-");
                    return string.Join(", ", names.ToArray());
                }
            }

            internal void PickVoice(string name)
            {
                foreach (ToolStripItem item in voices.Items) if (item.Text == name) { item.PerformClick(); return; }
                throw new InvalidOperationException("Fish Audio's voice menu has no " + name + ".");
            }

            internal void DropVoices() { ListVoices(); }

            // The clip whose voice a Pocket TTS model copies.
            private void PickClip()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick a clip of a voice you have the rights and consent to use";
                    dialog.Filter = "Voice clips (*.wav;*.mp3;*.m4a;*.flac)|*.wav;*.mp3;*.m4a;*.flac|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) TakeClip(dialog.FileName);
                }
            }

            internal void TakeClip(string clip)
            {
                clip = Library.Keep(clip, Library.Voices);
                speaker.Box.Text = clip;
                Say("Pocket TTS models copy this clip's voice. Press Test to hear it.", false);
            }

            private void Browse()
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = "Pick a voice model: its .tar.bz2, or the .onnx in its folder";
                    dialog.Filter = "Voice models (*.tar.bz2;*.zip;*.onnx)|*.tar.bz2;*.zip;*.onnx|All files (*.*)|*.*";
                    if (dialog.ShowDialog(this) == DialogResult.OK) Take(dialog.FileName);
                }
            }

            // An .onnx is used where it is. An archive is unpacked into her models folder first, off the UI thread.
            internal void Take(string path)
            {
                if (path.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase))
                {
                    url.Box.Text = System.IO.Path.GetDirectoryName(path);
                    Say(ModelFile.Kind(url.Box.Text) == null ? ModelFile.Missing : "", ModelFile.Kind(url.Box.Text) == null);
                    return;
                }
                browse.Enabled = false;
                Say("Unpacking " + System.IO.Path.GetFileName(path) + "...", false);
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    string folder = null, problem = null;
                    try { folder = ModelFile.Unpack(path); }
                    catch (VoiceException error) { problem = error.Message; }
                    catch (Exception error) { problem = Voice.Short("Couldn't unpack that: " + error.Message); }
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            browse.Enabled = true;
                            if (folder != null) url.Box.Text = folder;
                            Say(folder != null ? "Unpacked. Press Test to hear it." : problem, folder == null);
                        }));
                    }
                    catch (InvalidOperationException) { }
                });
            }

            private void Kept()
            {
                bool kept = savedTail != null && savedUrl != null && VoiceServer.Same(savedUrl, savedApi, url.Box.Text, picked.Api);
                key.Cue = kept ? "Key saved, ends " + savedTail : picked.KeyCue;
                forget.Visible = kept;
            }

            private void Say(string text, bool problem)
            {
                note.Text = text;
                note.ForeColor = problem ? Hot : Faint;
            }

            private void Try()
            {
                test.Enabled = false;
                Say("Asking your server...", false);
                owner.neonApp.TestVoiceServer(url.Box.Text, model.Box.Text, speaker.Box.Text, key.Box.Text, picked.Api, delegate(string said, bool problem)
                {
                    if (IsDisposed) return;
                    test.Enabled = true;
                    Say(said, problem);
                });
            }

            private void Use()
            {
                owner.wantEleven = false;
                owner.wantCloud = null;
                owner.neonApp.UseVoiceServer(url.Box.Text, model.Box.Text, speaker.Box.Text, key.Box.Text, picked.Api);
                Close();
            }

            internal string Showing { get { return picked.Name + " | " + url.Box.Text + " | " + model.Box.Text + " | " + speaker.Box.Text + " | " + key.Cue + " | " + (forget.Visible ? "Forget" : "-") + " | " + note.Text; } }

            internal string Fields { get { return (addressShown ? place.Text : "no address") + " | " + modelName.Text + " | " + voiceName.Text + " | " + (key.Visible ? "Key" : "no key") + " | " + (browse.Visible ? browse.Text : "-"); } }

            // Its title and the choices in its Voice from menu, for the smoke test.
            internal string Choices
            {
                get
                {
                    List<string> names = new List<string>();
                    foreach (ToolStripItem item in services.Items) names.Add(item.Text);
                    return title.Text + " | " + string.Join(", ", names.ToArray());
                }
            }

            internal void Type(string address, string name, string voice, string secret)
            {
                url.Box.Text = address;
                model.Box.Text = name;
                speaker.Box.Text = voice;
                key.Box.Text = secret;
            }

            // Clicks a button as they would, even while the Mainframe is minimized.
            internal void Press(string button)
            {
                foreach (Control control in Controls)
                    if (control is Key && control.Text == button && control.Visible && control.Enabled) { typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, new object[] { EventArgs.Empty }); return; }
                throw new InvalidOperationException("The voice server panel has no " + button + " button to press: disposed " + IsDisposed + ", visible " + Visible + ", enabled " + Enabled + ", saved key " + (savedTail != null) + ", choices " + Choices + ".");
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                url.Box.Focus();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    services.Dispose();
                    voices.Dispose();
                }
                base.Dispose(disposing);
            }

            // Wrapped notes and a spot over the Mainframe, once Windows has scaled the panel to the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float s = ScaleOf(this);
                foreach (Control control in Controls) if (control is Label) control.MaximumSize = new Size((int)Math.Round(328 * s), 0);
                FitHint();
                int down = (int)(48 * s);
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            private DragPace dragPace;
            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(x, y);
                if (colour == Rose) ((Note)label).Flush = true;
                Controls.Add(label);
                return label;
            }

            private Entry Input(int x, int y, int width, string cue, string name)
            {
                Entry entry = new Entry();
                entry.Bounds = new Rectangle(x, y, width, 28);
                entry.Cue = cue;
                entry.Box.AccessibleName = name;
                Controls.Add(entry);
                return entry;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Mainframe.Type(9f, true);
                made.Bounds = new Rectangle(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }
        }

        // Her SECURITY window (Lachy): four presets on a slider set the toggles under it, one per kind of thing she
        // does on their PC; flipping one makes it Custom. Opens from Settings > HABITS.
        private sealed class SecuritySheet : Form, LookWindow, Tinted
        {
            internal const int Wide = 900, Tall = 636, Column = 410;
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Slider presets;
            public void Recolour(Func<Color, Color> swap) { if (Security.Preset == Security.Blackwall) presets.Ink = BlackwallInk; }
            private readonly Readout presetName;
            private readonly Label presetLine;
            private readonly Toggle[] toggles = new Toggle[Security.Count];
            private readonly Label[] lines = new Label[Security.Count];
            private bool syncing;

            internal SecuritySheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Security";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point);
                Heading(this, "SECURITY >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, TitleKeysTop, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("", 28, 52, small, Faint);
                Caption("Preset", 28, 82, Type(9.5f * zoom), Rose);
                presets = new Slider(new[] { Security.Presets[0], Security.Presets[1], Security.Presets[2], Security.Presets[3] });
                presets.Font = Type(12f * zoom, true);
                presets.Bounds = Box(120, 70, 28 + Column - 120, 36);
                presets.AccessibleName = "Security preset: Lockdown, Guarded, Trusted or Blackwall";
                presets.Changed += delegate { if (!syncing) Security.Pick(presets.Value); };
                presets.MouseUp += delegate { if (!syncing && Security.Preset == Security.Custom) Security.Pick(presets.Value); };
                Controls.Add(presets);
                presetName = new Readout(presets);
                presetLine = Caption("", 28, 110, small, Faint);
                Font head = Type(10f * zoom, true);
                Heading(this, "HER HANDS >", new Point(Z(28), Z(144)), head, White, Column + 14);
                Heading(this, "HER JOBS >", new Point(Z(52 + Column), Z(144)), head, White, Column + 14);
                Heading(this, "LISTENING >", new Point(Z(52 + Column), Z(362)), head, White, Column + 14);
                Heading(this, "HER MEMORY >", new Point(Z(28), Z(454)), head, White, Column + 14);
                Heading(this, "HER MODS >", new Point(Z(52 + Column), Z(488)), head, White, Column + 14);
                for (int i = 0; i < Security.Count; i++)
                {
                    int x = i <= Security.Mouse || i == Security.Personal ? 28 : 52 + Column;
                    int y = i == Security.PluginTools ? 558 : i == Security.ModTools ? 512 : i == Security.Personal ? 478 : i <= Security.Mouse ? 168 + 46 * i : i < Security.Wake ? 168 + 46 * (i - Security.Sends) : 386 + 46 * (i - Security.Wake);
                    int toggle = i;
                    Toggle box = new Toggle();
                    box.Text = Brain.Called(Security.Names[i]);
                    box.Font = Font;
                    box.Switch = 96;
                    box.Bounds = Box(x, y, Column, 22);
                    box.AccessibleName = Brain.Called(Security.Names[i] + ". " + Security.Lines[i]);
                    box.CheckedChanged += delegate { if (!syncing) Security.Set(toggle, toggles[toggle].Checked); };
                    Controls.Add(box);
                    toggles[i] = box;
                    lines[i] = Caption(Security.Lines[i], x, y + 24, small, Faint);
                }
                owner.Fit(this);
                Sync();
                FitText();
            }

            // Each toggle's name and line on its column at the screen's text size: boxes follow zoom but text follows
            // DPI, so a name too long for its room is drawn a half point smaller until it fits.
            internal void FitText()
            {
                Mainframe.FitText(this);
                int column = Z(Column);
                foreach (Label line in lines) line.Font = Shrunk(line.Text, line.Font, column);
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                if (colour == Rose) ((Note)label).Flush = true;
                Controls.Add(label);
                return label;
            }

            // The toggles and preset as they are now. Custom leaves the knob on the nearest preset.
            internal void Sync()
            {
                syncing = true;
                int preset = Security.Preset;
                presets.Value = preset == Security.Custom ? Nearest() : preset;
                presetName.Text = Security.Presets[preset];
                presetName.ForeColor = preset == Security.Custom ? Neon.Amber : Cyan;
                presetLine.Text = Security.PresetLine(preset);
                presets.Torn = preset == Security.Blackwall;
                presets.Storm = preset == Security.Blackwall && owner.neonApp.Moves;
                presets.Ink = preset == Security.Blackwall ? BlackwallInk : Color.Empty;
                for (int i = 0; i < Security.Count; i++) toggles[i].Checked = Security.On(i);
                syncing = false;
            }

            // The preset fewest toggles away from theirs.
            private static int Nearest()
            {
                int bits = Security.Mask, best = Security.Trusted, fewest = int.MaxValue;
                for (int preset = 0; preset < Security.Custom; preset++)
                {
                    int apart = 0, differ = bits ^ Security.MaskOf(preset);
                    for (int i = 0; i < Security.Count; i++) if ((differ & (1 << i)) != 0) apart++;
                    if (apart < fewest) { fewest = apart; best = preset; }
                }
                return best;
            }

            // The preset, where the knob is, each toggle as 1 or 0 and the preset's line, for the smoke test.
            internal string Showing
            {
                get
                {
                    System.Text.StringBuilder bits = new System.Text.StringBuilder();
                    foreach (Toggle box in toggles) bits.Append(box.Checked ? '1' : '0');
                    return presetName.Text + " | " + Security.Presets[presets.Value] + " | " + bits + " | " + presetLine.Text;
                }
            }

            // A click on a toggle, the slider dragged to a preset and a click on the slider, as they'd do them.
            internal void Flip(int toggle) { toggles[toggle].Checked = !toggles[toggle].Checked; }

            internal void Slide(int preset) { presets.Slide(preset); }

            internal void Tap(int preset)
            {
                presets.Slide(preset);
                typeof(Control).GetMethod("OnMouseUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presets, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
            }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    using (Bitmap cut = Outlined(shot, this)) cut.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            // Over the Mainframe, like their voice server's panel, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                int down = (int)(48 * ScaleOf(this));
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            private DragPace dragPace;
            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her EXTRAS window, in SECURITY's look, over the Mainframe on a new install's first launch (Lachy). Each costs
        // something or uses the mic, so they start off as their pick; all four are in Settings too.
        private sealed class ExtrasSheet : Form, LookWindow
        {
            internal const int Wide = 600, Tall = 366;
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Toggle[] toggles = new Toggle[4];
            private bool syncing;

            internal ExtrasSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Extras";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                // She's always on top, and on a new install she arrives in the middle of the screen, right where this opens.
                TopMost = true;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point);
                Heading(this, "EXTRAS >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, TitleKeysTop, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("", 28, 52, small, Faint);
                Extra(0, "Watch my screen", "She glances at your screen and comments. Costs a little on a paid brain.", small, delegate { owner.neonApp.ToggleWatch(); });
                Extra(1, "Comment on my games", "She talks about your game as you play. Costs a little on a paid brain.", small, delegate { owner.neonApp.SetCommentPace(toggles[1].Checked ? 2 : 0); owner.Sync(); });
                Extra(2, "Clip my games", "Keeps the last two minutes of your game in memory. Say clip that to save it.", small, delegate { owner.neonApp.ToggleClips(); });
                Extra(3, "Listen for Capri", "She keeps listening. Say her name, then just talk until you go quiet.", small, delegate { owner.neonApp.ToggleListenNeon(); });
                Key done = new Key();
                done.Text = "Done";
                done.Font = Type(9f * zoom, true);
                done.Accent = Cyan;
                done.Loud = true;
                done.Bounds = Box(Wide - 128, Tall - 42, 100, 22);
                done.Click += delegate { Close(); };
                Controls.Add(done);
                owner.Fit(this);
                Sync();
            }

            private void Extra(int row, string name, string line, Font small, Action changed)
            {
                int y = 84 + 58 * row;
                Toggle box = new Toggle();
                name = Brain.Called(name);
                box.Text = name;
                box.Font = Font;
                box.Switch = 96;
                box.Bounds = Box(28, y, Wide - 56, 22);
                box.AccessibleName = name + ". " + line;
                box.CheckedChanged += delegate { if (!syncing) changed(); };
                Controls.Add(box);
                toggles[row] = box;
                Caption(line, 28, y + 24, small, Faint);
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private void Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                Controls.Add(label);
            }

            internal void Sync()
            {
                syncing = true;
                toggles[0].Checked = owner.neonApp.Watching;
                toggles[1].Checked = owner.neonApp.CommentPace > 0;
                toggles[2].Checked = owner.neonApp.ClipsOn;
                toggles[3].Checked = owner.neonApp.ListenNeonOn;
                syncing = false;
            }

            // Each toggle as 1 or 0, and a click on one as they'd do it, for the smoke test.
            internal string Showing
            {
                get
                {
                    System.Text.StringBuilder bits = new System.Text.StringBuilder();
                    foreach (Toggle box in toggles) bits.Append(box.Checked ? '1' : '0');
                    return bits.ToString();
                }
            }

            internal void Flip(int row) { toggles[row].Checked = !toggles[row].Checked; }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text;
                    for (int j = i + 1; j < Controls.Count; j++)
                        if (Controls[j].Visible && a.Bounds.IntersectsWith(Controls[j].Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (Controls[j].Text.Length > 0 ? Controls[j].Text : Controls[j].AccessibleName);
                }
                return null;
            }

            // Over the Mainframe, like SECURITY, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                int down = (int)(48 * ScaleOf(this));
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            private DragPace dragPace;
            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her VOICE LAYERS window (Lachy): MAIN is her voice, and LAYER 1 and 2 are copies of her under it, each with
        // its own pitch (-12 to +12) and delay (0 to 250 ms). Letting go of a slider has her say a line in it.
        private sealed class LayersSheet : Form, LookWindow
        {
            // Left column picks who, right column is the settings. Everything to do with her voice is in
            // this one window now, so the Mainframe's own band does not have to carry it.
            internal const int Wide = 1000, Tall = 620, Column = 364, DelayStep = 5;
            internal const int Picks = 196, Right = Picks + 44, Panel = Wide - Right - 28;
            internal readonly float Zoom;
            private static readonly string[] PitchSteps = PitchLabels();
            private static readonly string[] DelaySteps = DelayLabels();
            private readonly Mainframe owner;
            private readonly Toggle onOff;
            // Who the settings on the right are being set for. Nothing ticked means her baseline.
            private readonly List<WhoRow> whoRows = new List<WhoRow>();
            private readonly List<string> whoNames = new List<string>();
            // Her own bar rather than Windows' grey one, in her palette, so this list follows the Mainframe
            // colours setting like everything around it.
            private readonly ScrollPanel whoBox = new ScrollPanel();
            private readonly SlimBar whoBar = new SlimBar();
            private Slider volume, pitch, speed, robot, glitch;
            private Readout volumeName, pitchName, speedName, robotName, glitchName;
            private Label applyTo;
            private readonly Slider mainPitch;
            private readonly Readout mainName;
            private readonly Slider[] pitches = new Slider[2];
            private readonly Slider[] delays = new Slider[2];
            private readonly Readout[] pitchNames = new Readout[2];
            private readonly Readout[] delayNames = new Readout[2];
            private bool syncing;

            internal LayersSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Voice settings";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point), head = Type(10f * zoom, true);
                Heading(this, "VOICE SETTINGS >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, TitleKeysTop, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                Caption("", 28, 52, small, Faint);
                onOff = new Toggle();
                onOff.Text = "Voice layers";
                onOff.Font = Font;
                onOff.Switch = 120;
                // In the VOICE LAYERS band at its right end, three above the title as a section's key sits, not on the title.
                onOff.Bounds = Box(Right + Panel - 220, 357, 220, 22);
                onOff.AccessibleName = "Voice layers. Off, she sounds as she always has";
                onOff.CheckedChanged += delegate
                {
                    if (syncing) return;
                    owner.neonApp.SetVoiceLayers(owner.neonApp.VoiceLayers.Turned(onOff.Checked));
                    owner.ShowLayers();
                    owner.neonApp.HearVoiceStyle();
                };
                Controls.Add(onOff);

                Make("Hear her", Wide - 248, 105, 100, 22, delegate { HearPicked(); }).AccessibleName = "Hear her: she says a line in her voice as it is now";
                Make("Defaults", Wide - 128, 105, 100, 22, delegate { Defaults(); }).AccessibleName = "Defaults: Layer 1 " + VoiceFx.Layering.PitchName(VoiceFx.Layering.HigherPitch) + " and Layer 2 " + VoiceFx.Layering.PitchName(VoiceFx.Layering.LowerPitch) + " semitones, both " + VoiceFx.Layering.DelayName(VoiceFx.Layering.Behind) + " behind her";
                Heading(this, "WHO >", new Point(Z(24), Z(108)), head, White, Picks + 14);
                BuildWho();
                BuildSettings();
                Heading(this, "VOICE LAYERS >", new Point(Z(Right), Z(360)), head, White, Panel + 14);
                Heading(this, "MAIN >", new Point(Z(Right), Z(392)), head, White, Panel + 14);
                Caption("Pitch", Right, 422, Font, Rose);
                mainPitch = Bar(PitchNames, Right + 92, 419, Panel - 92, "Her voice's pitch, the same as her baseline above");
                mainName = new Readout(mainPitch);
                mainPitch.Changed += delegate
                {
                    if (syncing) return;
                    owner.neonApp.SetVoicePitch(mainPitch.Value - VoiceFx.MostPitch);
                    mainName.Text = PitchNames[mainPitch.Value];
                    owner.Sync();
                };
                mainPitch.Released += delegate { if (!syncing) owner.neonApp.HearVoiceStyle(); };
                Caption("", Right, 448, small, Faint);
                for (int layer = 1; layer <= 2; layer++)
                {
                    // Two halves of the panel 24 apart, each slider starting where MAIN's does from its own words.
                    int x = layer == 1 ? Right : Right + Panel / 2 + 12, at = layer - 1, which = layer;
                    Heading(this, "LAYER " + layer + " >", new Point(Z(x), Z(478)), head, White, Panel / 2 + 2);
                    Caption("Pitch", x, 508, Font, Rose);
                    pitches[at] = Bar(PitchSteps, x + 92, 505, Panel / 2 - 104, "Layer " + layer + "'s pitch, in semitones from hers");
                    pitches[at].TickEvery = 4;
                    pitchNames[at] = new Readout(pitches[at]);
                    Caption("Delay", x, 536, Font, Rose);
                    delays[at] = Bar(DelaySteps, x + 92, 533, Panel / 2 - 104, "Layer " + layer + "'s delay behind her");
                    delays[at].TickEvery = 10;
                    delayNames[at] = new Readout(delays[at]);
                    Caption(layer == 1 ? "" : "", x, 564, small, Faint);
                    pitches[at].Changed += delegate
                    {
                        if (syncing) return;
                        VoiceFx.Layering now = owner.neonApp.VoiceLayers;
                        owner.neonApp.SetVoiceLayers(now.With(which, pitches[which - 1].Value / 2.0 - VoiceFx.Layering.MostPitch, now.DelayOf(which)));
                        pitchNames[which - 1].Text = VoiceFx.Layering.PitchName(owner.neonApp.VoiceLayers.PitchOf(which));
                    };
                    delays[at].Changed += delegate
                    {
                        if (syncing) return;
                        VoiceFx.Layering now = owner.neonApp.VoiceLayers;
                        owner.neonApp.SetVoiceLayers(now.With(which, now.PitchOf(which), delays[which - 1].Value * DelayStep));
                        delayNames[which - 1].Text = VoiceFx.Layering.DelayName(owner.neonApp.VoiceLayers.DelayOf(which));
                    };
                    pitches[at].Released += delegate { if (!syncing) owner.neonApp.HearVoiceStyle(); };
                    delays[at].Released += delegate { if (!syncing) owner.neonApp.HearVoiceStyle(); };
                }
                owner.Fit(this);
                Sync();
            }

            // Half steps from -12 to +12 semitones: "-12", "-11.5", ... "Same", ... "+12".
            private static string[] PitchLabels()
            {
                string[] names = new string[(int)(VoiceFx.Layering.MostPitch * 4) + 1];
                for (int i = 0; i < names.Length; i++) names[i] = VoiceFx.Layering.PitchName(i / 2.0 - VoiceFx.Layering.MostPitch);
                return names;
            }

            private static string[] DelayLabels()
            {
                string[] names = new string[VoiceFx.Layering.MostDelay / DelayStep + 1];
                for (int i = 0; i < names.Length; i++) names[i] = VoiceFx.Layering.DelayName(i * DelayStep);
                return names;
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                if (colour == Rose) ((Note)label).Flush = true;
                Controls.Add(label);
                return label;
            }

            private Slider Bar(string[] names, int x, int y, int width, string name)
            {
                Slider slider = new Slider(names);
                slider.Font = Font;
                slider.Bounds = Box(x, y, width, 22);
                slider.AccessibleName = name;
                Controls.Add(slider);
                return slider;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Type(9f * Zoom, true);
                made.Bounds = Box(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            // The switch, MAIN's pitch and each layer as they are now. A slider already there is left alone, so one being
            // dragged still says her line when it's let go.
            internal void Sync()
            {
                syncing = true;
                VoiceFx.Layering layers = owner.neonApp.VoiceLayers;
                onOff.Checked = layers.On;
                Put(mainPitch, owner.neonApp.VoicePitch + VoiceFx.MostPitch);
                mainName.Text = PitchNames[mainPitch.Value];
                for (int at = 0; at < 2; at++)
                {
                    Put(pitches[at], (int)Math.Round((layers.PitchOf(at + 1) + VoiceFx.Layering.MostPitch) * 2));
                    pitchNames[at].Text = VoiceFx.Layering.PitchName(layers.PitchOf(at + 1));
                    Put(delays[at], (int)Math.Round(layers.DelayOf(at + 1) / (double)DelayStep));
                    delayNames[at].Text = VoiceFx.Layering.DelayName(layers.DelayOf(at + 1));
                }
                ShowWhose();
                ShowApplyTo();
                syncing = false;
            }

            private static void Put(Slider slider, int value) { if (slider.Value != value) slider.Value = value; }

            // Both layers back to how they come, on or off as they are, and a line in them.

            // Everyone she can be, with the moods under the personalities. Ticking more than one sets them all
            // at once, which is the point: Sassy and Bratty wanting the same voice should take one pass.
            private void BuildWho()
            {
                whoBox.BackColor = Ground;
                whoBox.AutoScroll = true;
                whoBox.Bounds = Box(24, 132, Picks, Tall - 172);
                Controls.Add(whoBox);
                // Beside the list rather than inside it, so nothing in the list has to make room for it.
                whoBar.Bounds = new Rectangle(whoBox.Right + Z(3), whoBox.Top, Z(SlimBar.Thin), whoBox.Height);
                whoBar.BackColor = Ground;
                whoBar.Watch(whoBox);
                whoBox.Scrolled += delegate { whoBar.Invalidate(); };
                Controls.Add(whoBar);
                whoBar.BringToFront();
                int y = 0;
                AddWho("Her baseline", null, ref y, true, false);
                Divider("PERSONALITIES", ref y, false);
                foreach (string named in Personalities.Names)
                {
                    if (named == Personalities.Stock || named == Personalities.Dynamic) continue;
                    AddWho(named, named, ref y, false, false);
                }
                Divider("MOODS", ref y, true);
                foreach (string named in Dynamics.Allowed) AddWho(named, named, ref y, false, true);
            }

            private void AddWho(string shown, string named, ref int y, bool baseline, bool mood)
            {
                WhoRow row = new WhoRow();
                row.Text = shown;
                row.Font = Font;
                row.Mood = mood;
                row.Bounds = new Rectangle(0, Z(y), Z(Picks - 22), Z(22));
                row.Ticked = baseline;
                row.Tag = named;
                row.AccessibleName = (baseline ? "Her baseline voice" : "The voice for " + shown) + ". Space ticks it, Enter switches to it.";
                row.Tick += delegate { Ticked(row); };
                row.Only += delegate { Switch(row); };
                whoBox.Controls.Add(row);
                whoRows.Add(row);
                whoNames.Add(named);
                y += 24;
            }

            // A label between the two kinds so the list doesn't read as one run of names, each with an All to give one
            // voice to every personality or every mood at once.
            private void Divider(string text, ref int y, bool mood)
            {
                y += 6;
                Label head = new Note();
                head.Text = text;
                head.Font = Look.Mono(8f * Zoom, FontStyle.Regular, GraphicsUnit.Point);
                head.ForeColor = Faint;
                head.BackColor = Ground;
                head.AutoSize = false;
                head.Bounds = new Rectangle(Z(2), Z(y), Z(Picks - 70), Z(14));
                whoBox.Controls.Add(head);
                Key all = new Key();
                all.Text = "All";
                all.Font = Look.Mono(8f * Zoom, FontStyle.Regular, GraphicsUnit.Point);
                all.Bounds = new Rectangle(Z(Picks - 68), Z(y - 4), Z(44), Z(22));
                all.AccessibleName = "Tick every " + (mood ? "mood" : "personality") + ", or untick them all";
                all.Click += delegate { Every(mood); };
                whoBox.Controls.Add(all);
                y += 18;
            }

            // Every personality, or every mood: on if any of them is off, and off when they are all on, so the
            // same button both gives and takes away. Her baseline is left out of it, since it is the one thing
            // that cannot be set alongside the others.
            private void Every(bool mood)
            {
                bool turningOn = false;
                foreach (WhoRow one in whoRows) if (one.Tag != null && one.Mood == mood && !one.Ticked) turningOn = true;
                foreach (WhoRow one in whoRows)
                {
                    if (one.Tag == null) { if (turningOn) one.Ticked = false; continue; }
                    if (one.Mood == mood) one.Ticked = turningOn;
                }
                foreach (WhoRow one in whoRows) one.Invalidate();
                ShowApplyTo();
                Sync();
            }

            // The right of a row: this one and nothing else.
            private void Switch(WhoRow row)
            {
                foreach (WhoRow one in whoRows) one.Ticked = one == row;
                foreach (WhoRow one in whoRows) one.Invalidate();
                ShowApplyTo();
                Sync();
            }

            private void Ticked(WhoRow row)
            {
                row.Ticked = !row.Ticked;
                // Her baseline and a named character are different things to be setting, so they never mix.
                if (row.Ticked)
                    foreach (WhoRow one in whoRows)
                        if (one != row && (one.Tag == null) != (row.Tag == null)) one.Ticked = false;
                foreach (WhoRow one in whoRows) one.Invalidate();
                ShowApplyTo();
                Sync();
            }

            private bool AnyTicked()
            {
                foreach (WhoRow one in whoRows) if (one.Ticked) return true;
                return false;
            }

            private List<string> Chosen()
            {
                List<string> found = new List<string>();
                foreach (WhoRow one in whoRows) if (one.Ticked && one.Tag != null) found.Add((string)one.Tag);
                return found;
            }

            private bool OnBaseline
            {
                get { foreach (WhoRow one in whoRows) if (one.Ticked && one.Tag == null) return true; return false; }
            }

            private void ShowApplyTo()
            {
                if (applyTo == null) return;
                List<string> who = Chosen();
                applyTo.Text = OnBaseline ? "Her baseline"
                    : who.Count == 0 ? "Nothing picked"
                    : who.Count == 1 ? "Setting " + who[0] + "."
                    : "Setting " + who.Count + " of them at once.";
            }


            // Pitch in semitones, the same range her slider has. The rest are percentages of her baseline.
            private static string[] ShiftNames(int from, int to, string after)
            {
                string[] names = new string[to - from + 1];
                for (int i = 0; i < names.Length; i++)
                {
                    int value = from + i;
                    names[i] = (value > 0 && after == "" ? "+" : "") + value.ToString(System.Globalization.CultureInfo.InvariantCulture) + after;
                }
                return names;
            }

            private static readonly string[] PitchShift = ShiftNames(-VoiceFx.MostPitch, VoiceFx.MostPitch, "");
            // Each slider covers exactly what its setting accepts, so none moves past a value the setting clamps away.
            private static readonly string[] Loudness = ShiftNames(0, 150, "%");
            private static readonly string[] Pace = ShiftNames(VoiceFx.Slowest, VoiceFx.Fastest, "%");
            private static readonly string[] Amount = ShiftNames(0, 100, "%");

            private void BuildSettings()
            {
                Heading(this, "HER VOICE >", new Point(Z(Right), Z(108)), Type(10f * Zoom, true), White, Panel + 14);
                applyTo = Caption("", Right, 134, Look.Mono(8.5f * Zoom, FontStyle.Regular, GraphicsUnit.Point), Faint);
                applyTo.AutoSize = false;
                applyTo.Bounds = Box(Right, 134, Panel, 18);
                int y = 160;
                volume = Row("Volume", Loudness, ref y, out volumeName, "How loud, against her baseline");
                pitch = Row("Pitch", PitchShift, ref y, out pitchName, "Semitones from her baseline");
                speed = Row("Speed", Pace, ref y, out speedName, "How fast, against her baseline");
                robot = Row("Robot", Amount, ref y, out robotName, "How mechanical she sounds");
                glitch = Row("Glitch", Amount, ref y, out glitchName, "How much her voice tears");
                Caption("",
                    Right, y + 2, Look.Mono(8.5f * Zoom, FontStyle.Regular, GraphicsUnit.Point), Faint);
                // On the VOICE LAYERS line after its title, three above it as a section's keys sit.
                Make("Hear it", Right + 112, 357, 100, 22, delegate { HearPicked(); });
                Make("Back to stock", Right + 224, 357, 130, 22, delegate { StockVoices(); });
            }

            private Slider Row(string label, string[] names, ref int y, out Readout shown, string help)
            {
                Caption(label, Right, y + 3, Font, Rose);
                Slider made = Bar(names, Right + 92, y, Panel - 92, help);
                shown = new Readout(made);
                made.Changed += delegate { if (!syncing) Keep(); };
                made.Released += delegate { if (!syncing) HearPicked(); };
                y += 30;
                return made;
            }

            // What is on the sliders, written to whoever is ticked.
            private void Keep()
            {
                if (syncing) return;
                VoiceProfile made = new VoiceProfile(
                    pitch.Value - VoiceFx.MostPitch, speed.Value + VoiceFx.Slowest, volume.Value, robot.Value, glitch.Value);
                if (OnBaseline)
                {
                    owner.neonApp.SetVolume(made.Volume);
                    owner.neonApp.SetVoicePitch(made.Pitch);
                    owner.neonApp.SetVoiceSpeed(made.Speed);
                    // Robot and glitch too. Without these two the baseline kept three of the five, and the sync
                    // underneath put the other two back to nought the instant they were moved, so the sliders
                    // read as dead: they went up and came straight back down.
                    owner.neonApp.SetVoiceRobot(made.Robot);
                    owner.neonApp.SetVoiceGlitch(made.Glitch);
                    owner.Sync();
                }
                else foreach (string who in Chosen()) VoiceProfiles.Save(who, made);
                owner.neonApp.ApplyVoiceProfile();
                ShowValues();
            }

            private void StockVoices()
            {
                if (OnBaseline) return;
                foreach (string who in Chosen()) VoiceProfiles.Forget(who);
                owner.neonApp.ApplyVoiceProfile();
                Sync();
            }

            // Plays whoever is ticked, not whoever she currently is. Hearing her baseline when you are setting
            // Dom made the button useless for the thing it is next to.
            private void HearPicked()
            {
                if (OnBaseline) { owner.neonApp.HearVoiceStyle(); return; }
                List<string> who = Chosen();
                if (who.Count == 0) { owner.neonApp.HearVoiceStyle(); return; }
                owner.neonApp.HearAs(VoiceProfiles.For(who[0]));
            }

            private void ShowValues()
            {
                if (volumeName != null) volumeName.Text = Loudness[volume.Value];
                if (pitchName != null) pitchName.Text = PitchShift[pitch.Value];
                if (speedName != null) speedName.Text = Pace[speed.Value];
                if (robotName != null) robotName.Text = Amount[robot.Value];
                if (glitchName != null) glitchName.Text = Amount[glitch.Value];
            }

            // The sliders show whoever is ticked. More than one and the first is shown, since they are about to
            // be set to the same thing anyway.
            private void ShowWhose()
            {
                if (volume == null) return;
                VoiceProfile has;
                if (OnBaseline) has = new VoiceProfile(owner.neonApp.BaselinePitch, owner.neonApp.BaselineSpeed, owner.neonApp.BaselineVolume,
                    owner.neonApp.BaselineRobot, owner.neonApp.BaselineGlitch);
                else
                {
                    List<string> who = Chosen();
                    has = who.Count == 0 ? VoiceProfile.Stock : VoiceProfiles.For(who[0]);
                }
                volume.Value = Math.Max(0, Math.Min(Loudness.Length - 1, has.Volume));
                pitch.Value = Math.Max(0, Math.Min(PitchShift.Length - 1, has.Pitch + VoiceFx.MostPitch));
                speed.Value = Math.Max(0, Math.Min(Pace.Length - 1, has.Speed - VoiceFx.Slowest));
                robot.Value = Math.Max(0, Math.Min(Amount.Length - 1, has.Robot));
                glitch.Value = Math.Max(0, Math.Min(Amount.Length - 1, has.Glitch));
                ShowValues();
            }

            internal void Defaults()
            {
                owner.neonApp.SetVoiceLayers(new VoiceFx.Layering(owner.neonApp.VoiceLayers.On, VoiceFx.Layering.HigherPitch, VoiceFx.Layering.Behind, VoiceFx.Layering.LowerPitch, VoiceFx.Layering.Behind));
                Sync();
                owner.neonApp.HearVoiceStyle();
            }

            // "On | Normal | +2, 25 ms | -2.5, 25 ms", as the window shows it, for the smoke test.
            internal string Showing
            {
                get { return (onOff.Checked ? "On" : "Off") + " | " + mainName.Text + " | " + pitchNames[0].Text + ", " + delayNames[0].Text + " | " + pitchNames[1].Text + ", " + delayNames[1].Text; }
            }

            internal void Flip() { onOff.Checked = !onOff.Checked; }

            internal void Slide(int slider, int index) { (slider == 0 ? mainPitch : slider == 1 ? pitches[0] : slider == 2 ? delays[0] : slider == 3 ? pitches[1] : delays[1]).Slide(index); }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    Key key = a as Key;
                    if (key != null && key.Text.Length > 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + (int)Math.Ceiling(12 * s) > key.Width) return "doesn't fit: " + key.Text + " " + TextRenderer.MeasureText(key.Text, key.Font).Width + " in " + key.Width;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                // The widest a value can get, inside its slider's box: "-11.5" and "250 ms".
                foreach (Slider bar in new[] { pitches[0], pitches[1], delays[0], delays[1], mainPitch })
                {
                    string widest = bar == mainPitch ? "Normal" : Array.IndexOf(pitches, bar) >= 0 ? "-11.5" : "250 ms";
                    if (TextRenderer.MeasureText(widest, bar.Font).Width + (int)Math.Ceiling(24 * s) > bar.Width) return "doesn't fit: " + widest + " in " + bar.AccessibleName;
                }
                return null;
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    using (Bitmap cut = Outlined(shot, this)) cut.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            // Over the Mainframe, like SECURITY, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                int down = (int)(48 * ScaleOf(this));
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            private DragPace dragPace;
            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                // A caption double click maximises, and this window is all caption, so it happened by accident.
                // Only her backdrop stretches when it does, so the window comes apart. Dropped before Windows
                // sees it, since afterwards the maximise has already happened.
                if (message.Msg == 0x00A3) { message.Result = IntPtr.Zero; return; }
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // Her voice in your mic's setup in its own window (Lachy): the switch, the mix's Input and Output, Discord's
        // steps with the exact name to pick, and whether Discord hears it yet, read from Windows each second.
        private sealed class MixSheet : Form, LookWindow
        {
            internal const int Wide = 620, Tall = 478;
            internal const string NoCable = "No virtual mic yet. Pick Output, then Get VB-CABLE (free).", NoOutput = "None yet: pick to get VB-CABLE (free)";
            internal const string Off = "Off. Turn on Her voice in your mic above.";
            internal static string NotYet { get { return CallApps.Current.Name + " isn't hearing it yet: do 1 and 2, then join a call."; } }
            internal readonly float Zoom;
            private readonly Mainframe owner;
            private readonly Toggle onOff;
            private readonly Key input, output;
            private readonly Label note, state, pickStep, pick, live, elsewhere;
            private readonly Head callHead;
            private readonly Label[] steps;
            private readonly Clock.Ticker ticks = new Clock.Ticker("mix second");
            private bool syncing;

            internal MixSheet(Mainframe owner, float zoom)
            {
                SuspendLayout();
                this.owner = owner;
                Zoom = zoom;
                Text = "Her voice in your mic";
                Icon = owner.Icon;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Neon.NeverFullScreen(this);
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Font = Type(9.5f * zoom);
                BackColor = Ground;
                ForeColor = White;
                DoubleBuffered = true;
                KeyPreview = true;
                ClientSize = new Size(Z(Wide), Z(Tall));
                Font small = Look.Mono(8.5f * zoom, FontStyle.Regular, GraphicsUnit.Point), head = Type(10f * zoom, true);
                Heading(this, "VOICE IN YOUR MIC >", new Point(Z(24), Z(15)), Display(15f * zoom), Rose, 0);
                Key shut = new Key();
                shut.Bounds = Box(Wide - 54, TitleKeysTop, 26, 22);
                shut.Glyph = 2;
                shut.AccessibleName = "Close";
                shut.Click += delegate { Close(); };
                Controls.Add(shut);
                note = Caption("Call mode only", 28, 52, small, Faint);
                onOff = new Toggle();
                onOff.Text = "Her voice in your mic";
                onOff.Font = Font;
                onOff.Switch = 120;
                onOff.Bounds = Box(28, 76, 300, 22);
                onOff.AccessibleName = "Her voice in your mic";
                // Drawn as every other switch; with no virtual mic yet it springs back off and the line under it says why.
                onOff.CheckedChanged += delegate { if (syncing) return; owner.neonApp.ToggleVoiceInMic(); Sync(); };
                Controls.Add(onOff);
                Caption("Input", 28, 115, Font, Rose);
                input = Make("", 120, 112, Wide - 148, 22, delegate { owner.ShowMixInputs(input); });
                input.Chevron = true;
                input.AccessibleName = "Input: the mic that goes in with her voice";
                Caption("Output", 28, 143, Font, Rose);
                output = Make("", 120, 140, Wide - 148, 22, delegate { owner.ShowMixOutputs(output); });
                output.Chevron = true;
                output.AccessibleName = "Output: the virtual mic she plays into, which your call app hears";
                state = Caption("", 28, 174, Font, Faint);
                state.AutoSize = false;
                state.AutoEllipsis = true;
                state.Size = new Size(Z(Wide - 56), Z(22));
                ((Note)state).Hovers = true;
                callHead = Heading(this, "IN DISCORD >", new Point(Z(28), Z(208)), head, White, Wide - 42);
                steps = new Label[5];
                steps[0] = Caption("", 28, 240, Font, White);
                pickStep = Caption("2   Input Device:", 28, 266, Font, White);
                pick = Caption("", 28, 266, Font, Cyan);
                pick.AutoSize = false;
                pick.AutoEllipsis = true;
                ((Note)pick).Hovers = true;
                steps[1] = Caption("", 28, 292, Font, White);
                steps[2] = Caption("", 28, 318, Font, White);
                steps[3] = Caption("", 28, 344, Font, White);
                steps[4] = Caption("", 28, 370, Font, White);
                live = Caption("", 28, 404, Font, Faint);
                elsewhere = Caption("", 28, 438, Font, Faint);
                elsewhere.AutoSize = false;
                elsewhere.AutoEllipsis = true;
                elsewhere.Size = new Size(Z(Wide - 56), Z(22));
                ((Note)elsewhere).Hovers = true;
                // Every second it asks again who hears her. Her looks at Windows run in the background, so it never waits.
                ticks.Interval = 1000;
                ticks.Tick += delegate { Sync(); };
                owner.Fit(this);
                Sync();
            }

            private int Z(int value) { return (int)Math.Round(value * Zoom); }

            private Rectangle Box(int x, int y, int width, int height) { return new Rectangle(Z(x), Z(y), Z(width), Z(height)); }

            // UseMnemonic off, so Discord's "Voice & Video" keeps its "&".
            private Label Caption(string text, int x, int y, Font font, Color colour)
            {
                Label label = new Note();
                label.UseMnemonic = false;
                label.Text = text;
                label.Font = font;
                label.ForeColor = colour;
                label.BackColor = Ground;
                label.AutoSize = true;
                label.Location = new Point(Z(x), Z(y));
                if (colour == Rose) ((Note)label).Flush = true;
                Controls.Add(label);
                return label;
            }

            private Key Make(string text, int x, int y, int width, int height, EventHandler click)
            {
                Key made = new Key();
                made.Text = text;
                made.Font = Type(9f * Zoom, true);
                made.Bounds = Box(x, y, width, height);
                made.Click += click;
                Controls.Add(made);
                return made;
            }

            // The switch, the mix's devices, what's wrong if anything, the name to pick in Discord, and who hears it now, as her last
            // looks at Windows found them.
            internal void Sync()
            {
                Companion neonApp = owner.neonApp;
                MixDevice there = neonApp.MixOutput;
                bool cable = there != null, on = neonApp.VoiceInMic;
                bool vb = neonApp.VbCableReady;
                string problem = neonApp.VoiceInMicProblem, setup = neonApp.CableSetupLine, far = neonApp.MixFarName;
                CallApp app = CallApps.Current;
                bool isDiscord = app.Name == "Discord";
                Retext(callHead, "IN " + app.Caption + " >");
                string[] lines = isDiscord ? new[] {
                    "1   User Settings (the cog by your name) > Voice & Video",
                    "3   Output Device: your headphones, like before", "4   Echo Cancellation: Off",
                    "5   Noise Suppression: None. Both can cut her voice after the first line.",
                    "6   Mic Test > Let's Check: you'll hear you, and her as she talks"
                } : new[] {
                    "1   Open the call or meeting's audio settings",
                    "3   Speaker: your headphones, like before", "4   If her voice cuts off, turn off noise filtering",
                    "5   Try a mic test in your call app",
                    "6   Join the call and check they hear both of you"
                };
                for (int i = 0; i < steps.Length; i++) Retext(steps[i], lines[i]);
                Retext(pickStep, isDiscord ? "2   Input Device:" : "2   Microphone:");
                syncing = true;
                onOff.Checked = on;
                syncing = false;
                Retext(note, cable && !vb ? CableSetup.Better + " Pick Output to get it." : "Your mic and her voice go into one virtual mic, and " + app.Name + " hears that.");
                Retext(input, neonApp.MixInputName ?? "No mic found");
                Retext(output, cable ? far : NoOutput);
                Retext(pick, far);
                pick.Left = pickStep.Right + (int)Math.Round(4 * ScaleOf(this));
                pick.Size = new Size(Math.Max(1, Z(Wide - 28) - pick.Left), Z(22));
                Retext(elsewhere, "Roblox or any other app: pick " + far + " as its mic.");
                string said;
                Color colour = Hot;
                if (setup != null) said = setup;
                else if (problem != null) said = problem;
                else if (!cable) said = NoCable;
                else if (there.Far == null) said = MicMix.OffLine(MicMix.EndOf(there));
                else if (!on) said = Off;
                else { said = "On: your mic and her voice are going in."; colour = Cyan; }
                Retext(state, said);
                state.Font = StateFont(said);
                state.ForeColor = colour;
                List<string> hearing = cable && on && there.Far != null ? neonApp.MixListeners : new List<string>();
                bool discord = hearing.Exists(delegate(string process) { return app.Has(process); });
                string apps = Apps(hearing), verb = AppNames(hearing).Count > 1 ? " hear" : " hears";
                Retext(live, !cable || !on || there.Far == null ? "" : discord ? apps + verb + " it now." : hearing.Count > 0 ? apps + verb + " it now. " + app.Name + " doesn't yet." : NotYet);
                live.ForeColor = discord ? Cyan : Faint;
            }

            // A program's everyday name: "Discord" for its test builds too, "Roblox" for its player, "OBS" for OBS Studio.
            internal static string AppName(string process)
            {
                string name = (process ?? "").ToLowerInvariant();
                foreach (CallApp app in CallApps.All) if (app.Has(process)) return app.Name;
                if (name.StartsWith("discord", StringComparison.Ordinal)) return "Discord";
                if (name.StartsWith("roblox", StringComparison.Ordinal)) return "Roblox";
                if (name == "obs64" || name == "obs32" || name == "obs") return "OBS";
                return process;
            }

            private static List<string> AppNames(List<string> processes)
            {
                List<string> names = new List<string>();
                foreach (string process in processes) if (!names.Contains(AppName(process))) names.Add(AppName(process));
                return names;
            }

            // "Discord", "Discord and OBS", "Discord, OBS and Roblox".
            internal static string Apps(List<string> processes)
            {
                List<string> names = AppNames(processes);
                if (names.Count < 2) return names.Count == 0 ? "" : names[0];
                return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
            }

            internal void Flip() { onOff.Checked = !onOff.Checked; }

            // "on | Input | Output | the state line | the name to pick | who hears it", as the window shows it, for the smoke test.
            internal string Showing { get { return (onOff.Checked ? "on" : "off") + " | " + input.Text + " | " + output.Text + " | " + state.Text + " | " + pick.Text + " | " + live.Text; } }
            internal string CallSteps { get { return callHead.Text + " | " + note.Text + " | " + steps[0].Text + " | " + pickStep.Text + " | " + steps[4].Text; } }

            // Anything that overlaps, pokes out of the window or doesn't fit its own text, or null.
            internal string Crowded()
            {
                float s = ScaleOf(this);
                // A small desktop clamps the window, so check the size it was drawn for.
                Rectangle area = new Rectangle(0, 0, Math.Max(ClientSize.Width, (int)Math.Round(Wide * s)), Math.Max(ClientSize.Height, (int)Math.Round(Tall * s)));
                for (int i = 0; i < Controls.Count; i++)
                {
                    Control a = Controls[i];
                    if (!a.Visible || (a is Label && a.Text.Length == 0)) continue;
                    if (!area.Contains(a.Bounds) || a.Right > area.Right - (int)(16 * s)) return "pokes out: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " " + a.Bounds + " in " + ClientSize;
                    Toggle box = a as Toggle;
                    if (box != null && TextRenderer.MeasureText(box.Text, box.Font).Width > box.NameRoom) return "doesn't fit: " + box.Text + " " + TextRenderer.MeasureText(box.Text, box.Font).Width + " in " + box.NameRoom;
                    Key key = a as Key;
                    if (key != null && key.Text.Length > 0 && TextRenderer.MeasureText(key.Text, key.Font).Width + (int)Math.Ceiling(12 * s) > key.Width) return "doesn't fit: " + key.Text + " " + TextRenderer.MeasureText(key.Text, key.Font).Width + " in " + key.Width;
                    for (int j = i + 1; j < Controls.Count; j++)
                    {
                        Control b = Controls[j];
                        if (!b.Visible || (b is Label && b.Text.Length == 0)) continue;
                        if (a.Bounds.IntersectsWith(b.Bounds)) return "overlap: " + (a.Text.Length > 0 ? a.Text : a.AccessibleName) + " / " + (b.Text.Length > 0 ? b.Text : b.AccessibleName);
                    }
                }
                // Every line it can show fits too: VB-CABLE's far end by its full name, every state line and every live one.
                string vb = "CABLE Output (VB-Audio Virtual Cable)";
                foreach (string text in new[] { NoOutput, vb, "Microphone (" + MicMix.SteamEnd + ")" })
                    if (TextRenderer.MeasureText(text, output.Font).Width + (int)Math.Ceiling(28 * s) > output.Width) return "doesn't fit: " + text + " in Output";
                // Each line as the state line draws it: in the window's font, made smaller to fit as StateFont does.
                List<string> cableLines = new List<string>(CableSetup.Lines);
                cableLines.AddRange(new[] { "2   Input Device: " + vb, "Roblox or any other app: pick " + vb + " as its mic.", NoCable, MicMix.Missing, MicMix.Unopened, MicMix.ListFailed, MicMix.NoMic, MicMix.MicGone, MicMix.MutedLine(MicMix.CableEnd), MicMix.MutedLine(MicMix.SteamEnd), MicMix.OffLine(MicMix.CableEnd), MicMix.OffLine(MicMix.SteamEnd), Off, "Discord, OBS and Roblox hear it now.", "OBS and Roblox hear it now. Discord doesn't yet.", NotYet });
                foreach (string line in cableLines)
                {
                    Font drawn = StateFont(line);
                    if (state.Left + TextRenderer.MeasureText(line, drawn).Width + (int)(24 * s) > ClientSize.Width - (int)(16 * s)) return "doesn't fit: " + line;
                }
                return null;
            }

            // The state line's type for a line: the window's own, a half point smaller at a time while the line would run past
            // the window's edge (a denser screen draws it larger than its room).
            private Font StateFont(string line)
            {
                float s = ScaleOf(this);
                return Shrunk(line, Font, ClientSize.Width - (int)(16 * s) - (int)(24 * s) - state.Left);
            }

            internal void Picture(string path)
            {
                using (Bitmap shot = new Bitmap(Width, Height))
                {
                    DrawToBitmap(shot, new Rectangle(Point.Empty, Size));
                    using (Bitmap cut = Outlined(shot, this)) cut.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            protected override void OnVisibleChanged(EventArgs e)
            {
                ticks.Enabled = Visible;
                base.OnVisibleChanged(e);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) ticks.Dispose();
                base.Dispose(disposing);
            }

            // Over the Mainframe, like VOICE LAYERS, and on the screen.
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                int down = (int)(48 * ScaleOf(this));
                KeysByClose(this, Zoom);
                WindowPlace.Open(this, delegate { return WindowPlace.Over(this, owner, down); });
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                float s = ScaleOf(this);
                Clip(this, s);
                Invalidate(true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Backdrop(graphics, this, s);
                Edging(graphics, this, s);
            }

            // Esc closes it.
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
                base.OnKeyDown(e);
            }

            private DragPace dragPace;
            // Dragged by any spot that isn't a control, like the Mainframe.
            protected override void WndProc(ref Message message)
            {
                if ((dragPace ?? (dragPace = new DragPace(this))).Moved(ref message)) return;
                base.WndProc(ref message);
                if (message.Msg == 0x0084 && message.Result == new IntPtr(1)) message.Result = new IntPtr(2);
            }
        }

        // A row's value in its own box: up to seven steps a ◁ value ▷ selector with a red dash marking its place, past
        // that a bar with a red sliding handle. Both step with the arrow keys and speak to a screen reader.
        private sealed class Slider : Control, Tinted
        {
            public void Recolour(Func<Color, Color> swap) { ink = swap(ink); }

            private readonly string[] labels;
            private int value;
            private bool hot;
            private bool sliding;
            private int settled;
            // Which of a selector's arrows the mouse is on: -1 left, 1 right, 0 between them, 2 off it.
            private int zone = 2;
            private string shown;
            private Color ink = Color.Empty;
            // A tick under every step, or every few on a slider with many, like her voice layers' pitch and delay.
            internal int TickEvery = 1;
            // Blackwall's preset: red, torn and never quite still while it's picked (Lachy).
            internal bool Torn;
            private Clock.Frames storm;
            private readonly Random tears = new Random();
            internal bool Storm
            {
                get { return storm != null; }
                set
                {
                    if (value == (storm != null)) return;
                    if (value)
                    {
                        storm = new Clock.Frames("slider storm");
                        storm.Interval = 70;
                        storm.Tick += delegate { Invalidate(); };
                        storm.Start();
                    }
                    else { storm.Dispose(); storm = null; }
                    Invalidate();
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Storm = false;
                base.Dispose(disposing);
            }

            // With Motion off it holds one torn frame, always the same.
            private void Tear(Graphics graphics, float s, TextFormatFlags flags, int reach)
            {
                Random rolls = storm != null ? tears : new Random(7);
                Color red = Neon.Tone(255, 0, 70);
                using (Pen rim = new Pen(red, Math.Max(1f, s))) graphics.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
                if (rolls.Next(3) == 0) return;
                int shift = rolls.Next(-3, 4);
                Rectangle band = new Rectangle(0, rolls.Next(0, Math.Max(1, Height - 4)), Width, 2 + rolls.Next((int)(6 * s) + 1));
                graphics.SetClip(band);
                using (Brush dark = new SolidBrush(Neon.Tone(8, 6, 12))) graphics.FillRectangle(dark, band);
                TextRenderer.DrawText(graphics, Shown, Font, new Rectangle(reach + shift, 0, Width - 2 * reach, (int)(Height - 4 * s)), red, flags | TextFormatFlags.PreserveGraphicsClipping);
                graphics.ResetClip();
                using (Brush shard = new SolidBrush(red))
                using (Brush black = new SolidBrush(Neon.Tone(8, 6, 12)))
                    for (int i = 0; i < 3; i++)
                    {
                        int x = rolls.Next(Width), y = rolls.Next(Height), wide = 4 + rolls.Next((int)(22 * s) + 1);
                        graphics.FillRectangle(i == 1 ? black : shard, x, y, wide, Math.Max(1, (int)(1.5f * s)));
                    }
            }

            internal event EventHandler Changed;
            // Once the knob or an arrow key is let go somewhere new.
            internal event EventHandler Released;

            internal Slider(string[] labels)
            {
                this.labels = labels;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.Slider;
            }

            internal int Value
            {
                get { return value; }
                set { Place(value); settled = this.value; }
            }

            // The text in its box: its step's own name unless the Mainframe set another, like Robot's "40% · HD".
            internal string Shown { get { return shown ?? labels[value]; } set { shown = value; AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); Invalidate(); } }

            internal Color Ink { get { return ink.IsEmpty ? Cyan : ink; } set { ink = value; Invalidate(); } }

            internal bool Stepper { get { return labels.Length <= 7; } }

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal string[] Choices { get { return labels; } }

            private void Place(int wanted)
            {
                int next = Math.Max(0, Math.Min(labels.Length - 1, wanted));
                if (next == value) return;
                value = next;
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                Invalidate();
            }

            protected override AccessibleObject CreateAccessibilityInstance() { return new SliderAccess(this); }

            private sealed class SliderAccess : ControlAccessibleObject
            {
                private readonly Slider slider;

                internal SliderAccess(Slider owner) : base(owner) { slider = owner; }

                public override string Value { get { return slider.Shown; } set { } }
            }

            private void Pick(int next)
            {
                int before = value;
                Place(next);
                if (value != before && Changed != null) Changed(this, EventArgs.Empty);
            }

            // For the checks: a step picked as a drag or a key picks it.
            internal void Choose(int next) { Pick(next); }

            private void Settle()
            {
                if (value == settled) return;
                settled = value;
                if (Released != null) Released(this, EventArgs.Empty);
            }

            internal void Slide(int next) { Pick(next); Settle(); }

            private float Unit() { return ScaleOf(this); }

            // The bar's handle, its grip: this wide, and it slides from one end of the box to the other.
            private float Grip { get { return 10 * Unit(); } }

            private int At(int x)
            {
                float s = Unit();
                float travel = Width - 2 * s - Grip;
                return (int)Math.Round((x - s - Grip / 2) / travel * (labels.Length - 1));
            }

            private int Zone(int x)
            {
                float reach = Math.Min(Width / 3f, 36 * Unit());
                return x < reach ? -1 : x > Width - reach ? 1 : 0;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; zone = 2; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                Focus();
                sliding = true;
                if (!Stepper) Pick(At(e.X));
                else if (e.Button == MouseButtons.Left) Pick(value + Zone(e.X));
                base.OnMouseDown(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (sliding && !Stepper) Pick(At(e.X));
                int now = Zone(e.X);
                if (Stepper && now != zone) { zone = now; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseUp(MouseEventArgs e) { bool was = sliding; sliding = false; if (was) Settle(); Invalidate(); base.OnMouseUp(e); }

            protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left) Pick(value - 1);
                else if (e.KeyCode == Keys.Right) Pick(value + 1);
                base.OnKeyDown(e);
            }

            protected override void OnKeyUp(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right) Settle();
                base.OnKeyUp(e);
            }

            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = Unit();
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float line = Math.Max(1f, s);
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                Color rim = Focused && ShowFocusCues ? Cyan : hot || sliding ? Neon.Tone(156, 40, 56) : Edge;
                // Switched off, like SOUNDS' rows with Chimes off, it greys the way a switch does.
                bool live = Enabled;
                Color words = live ? Ink : Neon.Tone(112, 94, 104);
                if (!live) rim = Neon.Tone(52, 22, 32);
                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
                if (Stepper)
                {
                    using (GraphicsPath plate = Cut(box, 0, 5 * s, 5 * s, 0))
                    {
                        using (Brush fill = new SolidBrush(Field)) graphics.FillPath(fill, plate);
                        using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                    }
                    float middle = Height / 2f - 1.5f * s;
                    Arrow(graphics, 11 * s, middle, s, -1, live && value > 0, zone == -1);
                    Arrow(graphics, Width - 11 * s, middle, s, 1, live && value < labels.Length - 1, zone == 1);
                    int reach = (int)(26 * s);
                    TextRenderer.DrawText(graphics, Shown, Font, new Rectangle(reach, 0, Width - 2 * reach, (int)(Height - 4 * s)), words, flags);
                    float dash = (labels.Length <= 4 ? 11 : 8) * s, gap = 3 * s;
                    float left = Width / 2f - (labels.Length * dash + (labels.Length - 1) * gap) / 2;
                    using (Brush off = new SolidBrush(Dash))
                    using (Brush on = new SolidBrush(live ? Lit : Dash))
                        for (int i = 0; i < labels.Length; i++) graphics.FillRectangle(i == value ? on : off, left + i * (dash + gap), Height - 5.5f * s, dash, Math.Max(1, 1.5f * s));
                    if (Torn) Tear(graphics, s, flags, reach);
                    if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 5 * s, 5 * s, 0);
                    return;
                }
                float travel = Width - 2 * s - Grip;
                float knob = s + travel * value / (labels.Length - 1);
                using (GraphicsPath plate = Cut(box, 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(Field)) graphics.FillPath(fill, plate);
                    using (Brush done = new SolidBrush(live ? Neon.Tone(42, 14, 25) : Field)) graphics.FillRectangle(done, line, line, knob - line, Height - 2 * line);
                    using (Brush tick = new SolidBrush(Dash))
                        for (int i = 0; i < labels.Length; i += Math.Max(1, TickEvery)) graphics.FillRectangle(tick, s + Grip / 2 + travel * i / (labels.Length - 1) - 0.5f * s, Height - 5 * s, Math.Max(1, s), 3 * s);
                    using (GraphicsPath grip = Cut(new RectangleF(knob, line, Grip, Height - 2 * line), 0, 0, 4 * s, 0))
                    using (Brush red = new SolidBrush(!live ? Neon.Tone(52, 22, 32) : hot || sliding || Focused ? Lit : Hot))
                        graphics.FillPath(red, grip);
                    using (Pen pen = new Pen(rim, line)) graphics.DrawPath(pen, plate);
                }
                Rectangle area = new Rectangle(0, 0, Width, Height);
                Rectangle handle = Rectangle.Round(new RectangleF(knob, 0, Grip, Height));
                flags |= TextFormatFlags.PreserveGraphicsClipping;
                // The value never under the handle: centred while clear of it, else centred in the wider side beside it
                // when it fits there; only a value too wide for either side is cut by the handle as before.
                int said = TextRenderer.MeasureText(graphics, Shown, Font, area.Size, flags).Width, pad = (int)(6 * s);
                int from = (Width - said) / 2;
                if (from < handle.Right && from + said > handle.Left)
                {
                    Rectangle before = new Rectangle(0, 0, handle.Left, Height), after = new Rectangle(handle.Right, 0, Width - handle.Right, Height);
                    Rectangle side = before.Width >= after.Width ? before : after;
                    if (side.Width >= said + 2 * pad) area = side;
                }
                using (Region bar = new Region(area))
                {
                    bar.Exclude(handle);
                    graphics.SetClip(bar, CombineMode.Replace);
                    TextRenderer.DrawText(graphics, Shown, Font, area, words, flags);
                }
                graphics.SetClip(handle);
                TextRenderer.DrawText(graphics, Shown, Font, area, Neon.Tone(40, 6, 12), flags);
                graphics.ResetClip();
                if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0);
            }

            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

            // A selector's ◁ or ▷: cyan, solid under the mouse, and dark at the end it can't go past.
            private static void Arrow(Graphics graphics, float tip, float middle, float s, int way, bool open, bool over)
            {
                float back = tip - way * 7 * s;
                PointF[] mark = way < 0 ? new[] { new PointF(tip, middle), new PointF(back, middle - 5.5f * s), new PointF(back, middle + 5.5f * s) }
                    : new[] { new PointF(tip, middle), new PointF(back, middle - 5.5f * s), new PointF(back, middle + 5.5f * s) };
                Color colour = open ? Cyan : Dash;
                if (open && over) using (Brush fill = new SolidBrush(colour)) graphics.FillPolygon(fill, mark);
                using (Pen pen = new Pen(colour, 1.3f * s)) { pen.LineJoin = LineJoin.Miter; graphics.DrawPolygon(pen, mark); }
            }
        }

        // A row to pick, like BRAIN's tiers: a diamond, its name and a dim hint. The picked one's diamond and name are cyan,
        // and the one under the mouse gets a cyan box.
        private sealed class Rung : RadioButton
        {
            private bool hot;
            internal string Hint;
            internal Font HintFont;
            internal string Flag;
            internal Font FlagFont;
            internal bool Arriving;

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal bool Fits
            {
                get
                {
                    TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                    return (int)(32 * ScaleOf(this)) + TextRenderer.MeasureText(Text, Font, Size.Empty, flags).Width + TextRenderer.MeasureText(Hint ?? "", HintFont ?? Font, Size.Empty, flags).Width <= Width;
                }
            }

            internal Rung()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }

            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            // A radio button clicks itself when focus arrives by arrow key or from code. The VOICE pair picks on a real click or Space only.
            protected override void OnEnter(EventArgs e) { if (AutoCheck && !Arriving) base.OnEnter(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool lit = hot || (Focused && ShowFocusCues);
                if (lit)
                {
                    float line = Math.Max(1f, s);
                    using (GraphicsPath plate = Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), 0, 0, 5 * s, 0))
                    {
                        using (Brush wash = new SolidBrush(Color.FromArgb(24, Cyan))) graphics.FillPath(wash, plate);
                        using (Pen pen = new Pen(Color.FromArgb(190, Cyan), line)) graphics.DrawPath(pen, plate);
                    }
                }
                if (Marked) FocusMark(graphics, new RectangleF(0, 0, Width, Height), s, 0, 5 * s, 0);
                float x = 12 * s, y = Height / 2f, size = 4.5f * s;
                PointF[] diamond = { new PointF(x, y - size), new PointF(x + size, y), new PointF(x, y + size), new PointF(x - size, y) };
                if (Checked) using (Brush mark = new SolidBrush(Cyan)) graphics.FillPolygon(mark, diamond);
                else using (Pen pen = new Pen(lit ? Cyan : Faint, 1.2f * s)) graphics.DrawPolygon(pen, diamond);
                int left = (int)(24 * s);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left, 0, Width - left, Height), Checked ? Cyan : White, flags);
                int after = left + TextRenderer.MeasureText(graphics, Text, Font, Size.Empty, flags).Width + (int)(8 * s);
                if (Hint != null) TextRenderer.DrawText(graphics, Hint, HintFont ?? Font, new Rectangle(after, 0, Math.Max(0, Width - after), Height), Faint, flags);
                if (Flag != null) TextRenderer.DrawText(graphics, Flag, FlagFont ?? Font, new Rectangle(0, 0, Width - (int)(6 * s), Height), Neon.Amber, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        // An on or off setting: its name on the left, OFF and ON on the right with the set one lit, cyan for ON and red
        // for OFF. A click on either picks it; a click on the name, or Space, flips it.
        private sealed class Toggle : CheckBox
        {
            private bool dimmed;
            internal bool Dimmed { get { return dimmed; } set { dimmed = value; Invalidate(); } }
            // Which part the mouse is on: -1 the name, 0 OFF, 1 ON, 2 off it.
            private int over = 2;
            private Font small;
            internal string Hint;
            internal Font HintFont;
            // The OFF and ON pair's width, in design px: the full width unless something sits beside it on its row, like a
            // dropdown, slider or key, which sets it narrower.
            internal int Switch = Full;
            internal const int Full = 172, Narrow = 68;
            // Kept at the full width whatever its name, for a list where every switch lines up (Toggles); a long name there
            // is drawn smaller to fit instead.
            internal bool AlwaysFull;

            // The width it's drawn at. Every switch on its own is the full width; only a name too long to fit beside it in
            // the font this PC has, like Windows' fallback font, takes the narrow one.
            internal int Pair
            {
                get
                {
                    if (Switch < Full) return Switch;
                    if (AlwaysFull) return Full;
                    return TextRenderer.MeasureText(Text ?? "", Font).Width <= Width - (int)Math.Ceiling((Full + 10) * ScaleOf(this)) ? Full : Narrow;
                }
            }

            internal bool Marked { get { return Focused && ShowFocusCues; } }

            internal Toggle()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                BackColor = Ground;
                Cursor = Cursors.Hand;
                AutoCheck = false;
            }

            internal GraphicsPath MarkPath(float s)
            {
                float wide = Pair * s;
                return FocusPath(new RectangleF(Width - wide, 0, wide, Height), s, 0, 5 * s, 5 * s);
            }

            // The width its name has before the pair, in px.
            internal int NameRoom { get { return Width - (int)Math.Ceiling((Pair + 10) * ScaleOf(this)); } }

            internal Font SmallFont() { return Font.Unit == GraphicsUnit.Pixel ? new Font(Font.FontFamily, Font.Size * 8.75f / 9.5f, Font.Style, GraphicsUnit.Pixel) : Type(Points(Font) - 0.75f, true); }

            private int Part(int x)
            {
                float s = ScaleOf(this), start = Width - Pair * s;
                return x < start ? -1 : x < start + Pair * s / 2 ? 0 : 1;
            }

            protected override void OnFontChanged(EventArgs e)
            {
                if (small != null) small.Dispose();
                small = null;
                base.OnFontChanged(e);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && small != null) small.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int part = Part(e.X);
                if (part != over)
                {
                    if (part < 0) CutWords.Enter(this, Text); else if (over < 0) CutWords.Leave(this);
                    over = part;
                    Invalidate();
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { over = 2; CutWords.Leave(this); Invalidate(); base.OnMouseLeave(e); }

            // A row with more behind it: a click on its name opens that, and only the switch itself turns it on or off.
            internal Action NameOpens;

            protected override void OnClick(EventArgs e)
            {
                MouseEventArgs mouse = e as MouseEventArgs;
                int part = mouse == null ? -1 : Part(mouse.X);
                if (mouse != null && part < 0 && NameOpens != null) { NameOpens(); return; }
                Checked = part < 0 ? !Checked : part == 1;
                base.OnClick(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float s = ScaleOf(this);
                Graphics graphics = e.Graphics;
                Backdrop(graphics, this, s);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (small == null) small = SmallFont();
                float line = Math.Max(1f, s), wide = Pair * s, gap = 4 * s, half = (wide - gap) / 2, start = Width - wide;
                RectangleF off = new RectangleF(start + line / 2, line / 2, half - line, Height - line);
                RectangleF on = new RectangleF(start + half + gap + line / 2, line / 2, half - line, Height - line);
                Color offFill, offRim, offInk, onFill, onRim, onInk;
                if (Checked)
                {
                    offFill = over == 0 ? Neon.Tone(50, 16, 28) : Neon.Tone(32, 12, 19);
                    offRim = over == 0 ? Neon.Tone(120, 36, 50) : Neon.Tone(50, 18, 28);
                    offInk = over == 0 ? Neon.Tone(170, 60, 72) : Neon.Tone(84, 26, 38);
                    onFill = onRim = Cyan;
                    onInk = OnInk;
                }
                else
                {
                    offFill = Neon.Tone(155, 50, 46);
                    offRim = Neon.Tone(222, 69, 63);
                    offInk = Neon.Tone(255, 150, 144);
                    onFill = over == 1 ? Neon.Tone(12, 46, 50) : Neon.Tone(9, 30, 33);
                    onRim = over == 1 ? DeepEdge : Neon.Tone(16, 44, 48);
                    onInk = over == 1 ? Neon.Tone(110, 210, 216) : Neon.Tone(28, 68, 72);
                }
                if (Neon.Mono)
                {
                    offFill = onFill = Field;
                    offRim = Checked ? (over == 0 ? Faint : Brim) : White;
                    offInk = Checked ? (over == 0 ? White : Faint) : White;
                    onRim = Checked ? Cyan : (over == 1 ? Faint : Brim);
                    onInk = Checked ? OnInk : (over == 1 ? White : Faint);
                    if (Checked) onFill = Cyan;
                }
                if (Dimmed)
                {
                    offFill = Checked ? Field : Neon.Tone(52, 22, 32);
                    offRim = Checked ? Neon.Tone(52, 22, 32) : Brim;
                    onFill = Checked ? Deep : Field;
                    onRim = Checked ? DeepEdge : Neon.Tone(52, 22, 32);
                    offInk = onInk = Neon.Tone(112, 94, 104);
                }
                if (!Enabled) { offFill = onFill = Field; offRim = onRim = Neon.Tone(52, 22, 32); offInk = onInk = Neon.Tone(112, 94, 104); }
                TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                using (GraphicsPath plate = Cut(off, 0, 0, 0, 5 * s))
                {
                    using (Brush fill = new SolidBrush(offFill)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(offRim, line)) graphics.DrawPath(pen, plate);
                }
                using (GraphicsPath plate = Cut(on, 0, 0, 5 * s, 0))
                {
                    using (Brush fill = new SolidBrush(onFill)) graphics.FillPath(fill, plate);
                    using (Pen pen = new Pen(onRim, line)) graphics.DrawPath(pen, plate);
                }
                TextRenderer.DrawText(graphics, "OFF", small, Rectangle.Round(off), offInk, centre);
                TextRenderer.DrawText(graphics, "ON", small, Rectangle.Round(on), onInk, centre);
                if (Marked) using (GraphicsPath mark = MarkPath(s)) FocusMark(graphics, mark, s);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                int room = NameRoom;
                CutWords.Draw(graphics, this, Text, Font, new Rectangle(0, 0, room, Height), Enabled && !Dimmed ? Rose : Faint, flags);
                if (Hint == null) return;
                TextFormatFlags measure = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                int after = TextRenderer.MeasureText(graphics, Text, Font, Size.Empty, measure).Width + (int)(10 * s);
                Font hint = HintFont ?? Font;
                if (after + TextRenderer.MeasureText(graphics, Hint, hint, Size.Empty, measure).Width <= room) TextRenderer.DrawText(graphics, Hint, hint, new Rectangle(after, 0, room - after, Height), Faint, flags);
            }
        }
    }
}
