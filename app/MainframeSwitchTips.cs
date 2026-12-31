using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace DesktopNeon
{
    // Each switch's tip on her pages: what the switch does, in 25 words or fewer. Her longer help stays for search and asks.
#if !CROSS
    internal sealed partial class Mainframe
    {
        internal const int SwitchTipWords = 25;

        private static readonly Dictionary<string, string> SwitchWords = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Typing sound", "A soft typing sound plays while her text replies appear." },
            { "Listen for Capri", "Wake word: listen for her name instead of every line. Push to talk still needs its key." },
            { "Type / Talk bar", "Show the buttons under her. Hiding them keeps the mic and typing shortcuts working." },
            { "Free voice in games", "With HD voice picked, a full-screen game or video swaps her to the free voice so your graphics card stays free." },
            { "Call mode (beta)", "She hears your call through the app picked on her call panel, and what you ask her in the call uses her tools." },
            { "Her voice in your mic", "Mixes your mic and her voice into a virtual mic, so friends in your call or game hear you both." },
            { "Mini player", "Shows the song playing in Windows with play, pause and skip, and a spot for her to sit." },
            { "Dance to music", "She dances while Windows reports music playing." },
            { "Glitch in at startup", "She glitches onto the screen as DesktopNeon starts, instead of simply appearing." },
            { "Always on top", "Keeps her above your other windows. Exclusive full-screen apps can still cover her." },
            { "Hologram", "Makes her see-through with a cyan tint, and your clicks pass through her body, talk pill and bubble." },
            { "Cognition engine", "Free online brains, no key or account, that grow her lines and let her and her mods think in the background." },
            { "Quiet timer", "She stops talking on her own for a set time, then carries on. She still answers when you talk to her." },
            { "Focus mode", "While an app you added is in front, her timers and chatter slow by the While working amount." },
            { "Check in on me", "Her check-ins: visits, attention, cheers, the busy-PC joke, water, stretch, look away, sleep, meals, game breaks and boredom. Each has its own switch below." },
            { "Water", "She reminds you to drink water, every 60 minutes unless you change the time beside it." },
            { "Stretch", "She reminds you to stretch, every 90 minutes unless you change the time beside it." },
            { "Look away", "She reminds you to look away from the screen for 20 seconds, every 25 minutes unless changed." },
            { "Sleep nudge", "One nudge a night to go to bed, at 1 am unless you change the hour beside it." },
            { "Meals", "She reminds you to eat if you've been at the PC since before noon, every six hours unless changed." },
            { "Game break", "She suggests a break after two hours in a game, or the time you set beside it." },
            { "Chaos when upset", "Insulting her can set her clones loose across your screen; the more upset she is, the likelier it is." },
            { "Jealous of other AIs", "She teases you when another AI app comes to the front, at most once per app every 20 minutes." },
            { "Close other AIs for me", "When another AI app comes up she offers to close it, and only does after you say Yes." },
            { "Watch my screen", "She glances at your screen now and then and comments on what you're doing, at the gap set in Every." },
            { "Remember what she sees", "What she sees in her glances is kept for three hours, so you can ask her about it later." },
            { "Verbosity", "In Code and Husk mode, shows each tool the coding assistant runs, failed tools and compacting." },
            { "Cloud model lock", "Keeps the NVIDIA model you picked when it gets stuck; she tells you instead of switching models." },
            { "Follow-up messages", "Sometimes she adds a second thought in its own bubble after her answer. Typing or talking drops it." },
            { "Online fallback", "If her brain fails, retry online with words, screen and tools. Kilo, LLM7, Pollinations, AI Horde last. Never changes Brain." },
            { "Local fallback", "When the cloud brain fails or gives no answer, the brain picked under Fallback brain answers on this PC instead." },
            { "Game link", "Lets an AI connected by its link command look at and play Factorio through her game pilot, within her limits." },
            { "Start with Windows", "DesktopNeon starts when you sign in to Windows." },
            { "Show on Discord", "Discord shows you playing DesktopNeon, with the time. No songs or job details are shown." },
            { "Use her cursor", "Let her use the pointer for Apple Music and Spotify's volume slider. Web searches and YouTube playback go straight to the browser." },
            { "Remember our chats", "Keeps daily chat transcripts on this PC and folds older chats into her memories of you." },
            { "Keep PC awake for jobs", "Your PC and screen stay awake while she runs a job or waits for your answer, then sleep as normal." },
            { "Hide in full screen", "She hides while a full-screen window is in front and comes back after." },
            { "Mini player over full screen", "Her mini player stays up over borderless full-screen games and videos." },
            { "Explore while I'm away", "After you've been away a while, she scrolls the page under your mouse with her own pointer. She never clicks." },
            { "Chimes", "Her soft chimes: message sent, heard you and listening. Each has its own switch below." },
            { "Message sent", "A soft rising tick when your typed message reaches her." },
            { "Heard you", "A soft falling tick when she's heard you finish talking." },
            { "Listening", "Three soft rising ticks when Hey Capri opens her ears, so you know to start talking." },
            { "Banter", "A running conversation with you about you and what you're doing, at the pace people talk." },
            { "Live reactions", "In full-screen games she reacts out loud to kills, deaths, hits, wins and losses as they happen." },
            { "Game sounds", "A loud burst of game sound counts as a moment for her live reactions and game comments." },
            { "Talk in full screen", "She talks over full-screen games and apps as usual. Off, full screen holds back her check-ins, jokes, news and nudges." },
            { "Gaming Mode", "A game in front starts it: she stays on your desktop and reacts to what happens in the game until it closes." },
            { "Fast hands in games", "Game jobs use a quicker online model from your provider, like Haiku on Claude, so she acts faster." },
            { "Mute her", "She stops talking on her own until you switch this back. She still answers when you talk to her." },
            { "Clip my games", "Keeps the last two minutes of your game's video and sound in memory. Say clip that to save it." },
            { "Save big moments", "She saves a clip on her own when something big happens in your game. Needs Clip my games." },
            { "Weather", "She answers weather questions for your city from Open-Meteo. Only the city is sent." },
            { "Remind me", "She tells you about events from your calendar, from 10 minutes before they start." },
            { "Mood pranks", "A mischievous mood can set off one of the pranks ticked under Mood, now and then." },
            { "Load untested mods", "Code mods not on DesktopNeon's checked list may ask to run. They still ask before they do." },
            { "Conversation brain", "A small brain on this PC answers small talk while an online brain does her jobs. Not wired up yet." },
            { "Screensavers", "A screensaver comes up after the PC is left alone. Each look below has its own switch." },
            { "Terminals", "The Terminals look is one of the screensavers she picks from." },
            { "Hexes", "The Hexes look is one of the screensavers she picks from." },
            { "Code", "The Code look is one of the screensavers she picks from." },
            { "Rain", "The Rain look is one of the screensavers she picks from." }
        };

        // A switch's own words when it has some; null leaves her help on the setting.
        private static string SwitchTip(Control control, string title)
        {
            string words;
            return control is Toggle && title != null && SwitchWords.TryGetValue(title, out words) ? words : null;
        }

#if CHECKS
        // Every switch's tip on her pages says what it does: no more than 25 words, and more than that it switches.
        internal static string SwitchTipFault(string words)
        {
            if (string.IsNullOrEmpty(words)) return "no words";
            if (words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length > SwitchTipWords) return "over " + SwitchTipWords + " words";
            string plain = words.ToLowerInvariant();
            if (plain.Contains("on or off") || plain.Contains("turn this")) return "says only that it switches";
            return null;
        }
#endif
    }
#endif
}
