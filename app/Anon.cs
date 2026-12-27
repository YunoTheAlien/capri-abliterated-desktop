using System;
using System.Collections.Generic;
using System.Net;

namespace DesktopNeon
{
    // What every request she sends calls itself: a common browser, so none names her, her version or her home page.
    internal static class Anon
    {
        internal const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";

        // Asks this close together are one burst and keep one name; a name never lasts past the hour.
        internal static readonly System.TimeSpan Burst = System.TimeSpan.FromMinutes(5), Longest = System.TimeSpan.FromHours(1);

        private static readonly System.Random pick = new System.Random();
        private static string name;
        private static System.DateTime named, asked;

        // A made-up app name and version for a service that asks for one: letters only, nothing of hers.
        internal static string Client() { return Client(System.DateTime.UtcNow); }

        internal static string Client(System.DateTime now)
        {
            lock (pick)
            {
                if (name == null || now - asked > Burst || now - named >= Longest || now < asked)
                {
                    char[] letters = new char[pick.Next(5, 10)];
                    for (int i = 0; i < letters.Length; i++) letters[i] = (char)('a' + pick.Next(26));
                    name = new string(letters) + ":" + pick.Next(1, 10);
                    named = now;
                }
                asked = now;
                return name;
            }
        }
    }

    // An ask to a keyless outside brain (her free ones, AI Horde, a hub link with no key) waits a moment first, as a person
    // would: briefly while the user waits, longer for her own asks, spaced per host, never the instant one is ready again.
    internal static class AskPace
    {
        internal const int LiveLeast = 150, LiveMost = 900, OwnLeast = 1500, OwnMost = 6000, GapLeast = 2000, GapMost = 5000;
        internal const int CheckLeast = 7000, CheckMost = 14000;

        [ThreadStatic] private static int live;
        private static readonly Random roll = new Random();
        private static readonly Dictionary<string, DateTime> lastOwn = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> readied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A check's stand-ins for the wait and the clock.
        internal static Action<int> Sleep = System.Threading.Thread.Sleep;
        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };

        // The asks made inside it are live (the user waiting on her answer) when waiting is true.
        internal static IDisposable Live(bool waiting = true) { return new Mark(waiting); }

        internal static bool IsLive { get { return live > 0; } }

        private sealed class Mark : IDisposable
        {
            private bool on;
            internal Mark(bool waiting) { on = waiting; if (on) live++; }
            public void Dispose() { if (on) { on = false; live--; } }
        }

        // A person's spread: two even rolls added, most near the middle, least to most.
        internal static int Roll(int least, int most)
        {
            lock (roll) { int half = (most - least) / 2; return least + roll.Next(half + 1) + roll.Next(most - least - half + 1); }
        }

        // How long an ask to this address waits now, rolled afresh each time.
        internal static int WaitFor(string address, bool waiting)
        {
            string host = Outside(address);
            if (host == null) return 0;
            // Just ready again (off its rest, its budget back, a picture done): not the instant it is.
            int held = 0;
            lock (lastOwn) if (readied.Remove(host)) held = Roll(GapLeast, GapMost);
            if (waiting) return Math.Max(held, Roll(LiveLeast, LiveMost));
            int wait = Math.Max(held, Roll(OwnLeast, OwnMost));
            lock (lastOwn)
            {
                // After the last one set for this host, sent or still waiting, by a gap of its own: asks at once go one by one.
                DateTime now = Now(), last;
                if (lastOwn.TryGetValue(host, out last)) wait = (int)Math.Max(wait, (last - now).TotalMilliseconds + Roll(GapLeast, GapMost));
                lastOwn[host] = now.AddMilliseconds(wait);
            }
            return wait;
        }

        // Waits before an ask to this address goes out; live as marked on this thread unless said.
        internal static void Before(string address) { Before(address, IsLive); }

        internal static void Before(string address, bool waiting)
        {
            int wait = WaitFor(address, waiting);
            if (wait > 0) Sleep(wait);
        }

        // Between an outside picture's status checks.
        internal static int CheckWait() { return Roll(CheckLeast, CheckMost); }

        // This host is ready for asks again: its next one waits a rolled gap first.
        internal static void Readied(string address)
        {
            string host = Outside(address);
            if (host != null) lock (lastOwn) readied.Add(host);
        }

        // Names only her own network gives out, and her private links across the internet (Tailscale, NetBird).
        private static readonly string[] HomeEnds = { ".local", ".lan", ".home", ".home.arpa", ".internal", ".localhost", ".localdomain", ".ts.net", ".netbird.cloud", ".netbird.selfhosted" };

#if CHECKS
        // A check's stand-in: addresses it says are outside are asked as outside brains, its stand-in servers included.
        internal static Func<string, bool> CountsOutside;

        // A check leaves the spacing as it found it: empty.
        internal static void Forget() { lock (lastOwn) { lastOwn.Clear(); readied.Clear(); } }
#endif

        // The host of an address outside her PC and network, or null for one inside them.
        internal static string Outside(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out uri)) return null;
            string host = uri.Host.Trim('[', ']').ToLowerInvariant();
#if CHECKS
            Func<string, bool> counts = CountsOutside;
            if (counts != null && counts(address)) return host.Length == 0 ? "stand-in" : host;
#endif
            if (host.Length == 0) return null;
            IPAddress ip;
            if (!IPAddress.TryParse(host, out ip))
            {
                // One label (a PC's own name on the network) or a home network's ending.
                if (host.IndexOf('.') < 0) return null;
                foreach (string end in HomeEnds) if (host.EndsWith(end, StringComparison.Ordinal)) return null;
                return host;
            }
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.IPv6None) || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal) return null;
            byte[] b = ip.GetAddressBytes();
            // 100.64/10 is where Tailscale and NetBird put her own machines.
            if (b.Length == 4 && (b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && (b[1] & 0xc0) == 64))) return null;
            if (b.Length == 16 && (b[0] & 0xfe) == 0xfc) return null;
            return host;
        }
    }
}

#if CHECKS
namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // Asks to outside brains: every wait inside its range and spread out, none for her own PC and network, her own asks
        // spaced per host, live marked only inside its mark; the announce as it was.
        private static void SmokeAskPace(List<string> checks)
        {
            List<string> wrong = new List<string>();
            Action<int> sleep = AskPace.Sleep;
            Func<DateTime> now = AskPace.Now;
            DateTime clock = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            List<int> slept = new List<int>();
            AskPace.Sleep = delegate(int ms) { slept.Add(ms); };
            AskPace.Now = delegate { return clock; };
            try
            {
                Func<string, Func<int>, int, int, string> spread = delegate(string kind, Func<int> one, int least, int most)
                {
                    HashSet<int> seen = new HashSet<int>();
                    double sum = 0;
                    int low = int.MaxValue, high = int.MinValue;
                    for (int i = 0; i < 2000; i++)
                    {
                        int w = one();
                        if (w < least || w > most) return kind + " " + w + " outside " + least + " to " + most;
                        seen.Add(w); sum += w; low = Math.Min(low, w); high = Math.Max(high, w);
                    }
                    double mean = sum / 2000, middle = (least + most) / 2.0;
                    if (seen.Count < 200 || high - low < (most - least) * 0.7 || Math.Abs(mean - middle) > (most - least) * 0.1)
                        return kind + " not spread: " + seen.Count + " values, " + low + " to " + high + ", mean " + (int)mean;
                    return null;
                };
                string outside = "https://openrouter.ai/api/v1/chat/completions";
                foreach (string bad in new[] {
                    spread("live", delegate { return AskPace.WaitFor(outside, true); }, AskPace.LiveLeast, AskPace.LiveMost),
                    spread("her own", delegate { clock = clock.AddMinutes(1); return AskPace.WaitFor(outside, false); }, AskPace.OwnLeast, AskPace.OwnMost),
                    spread("picture check", AskPace.CheckWait, AskPace.CheckLeast, AskPace.CheckMost) })
                    if (bad != null) wrong.Add(bad);
                foreach (string inside in new[] { "http://127.0.0.1:11434/api/chat", "http://localhost:1234/v1", "http://[::1]:11434", "http://192.168.1.5:8080",
                    "http://10.0.0.2:5000", "http://172.20.1.1", "http://nas.local:8000", "not an address", "http://nas:8000", "http://box.lan", "http://router.home.arpa",
                    "http://host.docker.internal:11434", "http://app.localhost", "http://0.0.0.0:8080", "http://[::]:8080", "http://[::ffff:192.168.1.9]:8080",
                    "http://[::ffff:127.0.0.1]:11434", "http://169.254.10.1", "http://[fe80::1]:11434", "http://[fd00::5]", "http://127.0.0.2:1234", "http://100.64.0.1",
                    "http://100.127.255.254:11434", "http://pc.tail1234.ts.net:11434", "http://pc.netbird.cloud", "http://pc.netbird.selfhosted" })
                    if (AskPace.WaitFor(inside, false) != 0 || AskPace.WaitFor(inside, true) != 0) wrong.Add(inside + " waited");
                foreach (string far in new[] { outside, "http://100.128.0.1", "http://100.63.255.1", "http://8.8.8.8", "http://[2001:4860::8888]", "https://ts.net.example.com", "https://netbird.io" })
                    if (AskPace.Outside(far) == null) wrong.Add(far + " counted as home");
                // Her own asks at once to one host go one by one, each a gap after the last set; another host and live asks not held.
                clock = clock.AddHours(1);
                int[] burst = new int[6];
                for (int i = 0; i < burst.Length; i++) burst[i] = AskPace.WaitFor("https://text.pollinations.ai/openai", false);
                for (int i = 1; i < burst.Length; i++)
                    if (burst[i] < burst[i - 1] + AskPace.GapLeast || burst[i] > Math.Max(AskPace.OwnMost, burst[i - 1] + AskPace.GapMost))
                        wrong.Add("not spaced one by one: " + string.Join(", ", Array.ConvertAll(burst, x => x.ToString())));
                int other = AskPace.WaitFor("https://api.example.org/v1", false), quick = AskPace.WaitFor("https://text.pollinations.ai/openai", true);
                if (other > AskPace.OwnMost || quick > AskPace.LiveMost) wrong.Add("held by another host's asks: " + other + ", live " + quick);
                // Once the last has gone, a new one waits only its own wait again.
                clock = clock.AddMilliseconds(burst[burst.Length - 1] + AskPace.GapMost);
                int after = AskPace.WaitFor("https://text.pollinations.ai/openai", false);
                if (after > AskPace.OwnMost) wrong.Add("held after the burst had gone: " + after);
                // Ready again: its next ask waits a gap first, even a live one; then the live pace again. Home: never.
                AskPace.Readied(outside);
                AskPace.Readied("http://192.168.1.5:8080");
                int readyHeld = AskPace.WaitFor(outside, true), readyNext = AskPace.WaitFor(outside, true), readyHome = AskPace.WaitFor("http://192.168.1.5:8080", true);
                if (readyHeld < AskPace.GapLeast || readyHeld > AskPace.GapMost || readyNext > AskPace.LiveMost || readyHome != 0) wrong.Add("ready again waited " + readyHeld + ", then " + readyNext + ", home " + readyHome);
                // Before sleeps the wait; live only inside its mark.
                slept.Clear();
                clock = clock.AddHours(1);
                bool before = AskPace.IsLive, within, offMark;
                using (AskPace.Live()) { within = AskPace.IsLive; AskPace.Before(outside); }
                using (AskPace.Live(false)) offMark = AskPace.IsLive;
                AskPace.Before("http://127.0.0.1:11434/api/chat");
                if (before || !within || offMark || AskPace.IsLive) wrong.Add("live marked wrong: " + before + " " + within + " " + offMark + " " + AskPace.IsLive);
                if (slept.Count != 1 || slept[0] < AskPace.LiveLeast || slept[0] > AskPace.LiveMost) wrong.Add("Before slept " + string.Join(",", slept.ConvertAll(x => x.ToString()).ToArray()));
                // The announce: one common browser, and a made-up client name.
                if (Anon.Agent != "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36") wrong.Add("the User-Agent changed: " + Anon.Agent);
                string client = Anon.Client();
                if (!System.Text.RegularExpressions.Regex.IsMatch(client, "^[a-z]{5,9}:[1-9]$")) wrong.Add("the client name changed form: " + client);
            }
            finally { AskPace.Sleep = sleep; AskPace.Now = now; AskPace.Forget(); }
            if (wrong.Count > 0) throw new Exception("Asks to outside brains: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS asks to outside brains wait like a person: live " + AskPace.LiveLeast + " to " + AskPace.LiveMost + " ms, her own " + AskPace.OwnLeast + " to "
                + AskPace.OwnMost + " ms spaced per host, picture checks " + AskPace.CheckLeast + " to " + AskPace.CheckMost + " ms, a gap of " + AskPace.GapLeast + " to " + AskPace.GapMost + " ms when one is ready again, none at home; the announce as it was");
        }

        // Through each hookup to a stand-in counted as outside: her keyed brains never wait; her free brains, a keyless hub
        // link and outside pictures at their pace, a gap once ready again; switched off while one waits, nothing goes out.
        private void SmokeAskPaceHookups(List<string> checks)
        {
            List<string> wrong = new List<string>();
            List<int> slept = new List<int>();
            List<System.Net.Sockets.TcpListener> servers = new List<System.Net.Sockets.TcpListener>();
            List<string> standIns = new List<string>();
            Action during = null;
            bool freeOn = true, offWas = Brain.Off;
            Action<int> sleepWas = AskPace.Sleep;
            Func<bool> onWas = Keyless.On;
            Func<Keyless.Engine, string, string, string> sendWas = Keyless.Send;
            string hordeWas = HordePictures.Api, anthropicWas = Brain.Anthropic, modelWas = brain.Model;
            Cloud remoteWas = brain.Remote;
            Func<string, string> thinkWas = Think;
            Func<string, byte[]> speakWas = Speak, freeWas = FreeSpeak;
            Func<string, List<string>, string> serve = delegate(string reply, List<string> asked)
            {
                System.Net.Sockets.TcpListener listener;
                string at = FakeServer(new[] { reply, reply, reply, reply }, asked, out listener);
                lock (standIns) { servers.Add(listener); standIns.Add(at); }
                return at;
            };
            Func<string, int, int, Func<int>, string> paced = delegate(string what, int least, int most, Func<int> sent)
            {
                int[] got; lock (slept) { got = slept.ToArray(); slept.Clear(); }
                if (got.Length != 1 || got[0] < least || got[0] > most) return what + " waited " + string.Join(",", Array.ConvertAll(got, x => x.ToString())) + ", not one wait " + least + " to " + most;
                return sent() == 1 ? null : what + " sent " + sent() + " asks, not 1";
            };
            // This check's own thread is her window thread, which pumps her ticks while it waits on her answer: the stand-ins
            // are its own, her other work keeps the real wait (but for the Hear step, where no thread waits), and her free
            // brains send nothing anywhere.
            System.Threading.Thread own = System.Threading.Thread.CurrentThread;
            bool anyThread = false;
            int freeSends = 0;
            AskPace.Sleep = delegate(int ms)
            {
                if (System.Threading.Thread.CurrentThread != own && !anyThread) { sleepWas(ms); return; }
                lock (slept) slept.Add(ms);
                Action then = during;
                if (then != null && System.Threading.Thread.CurrentThread == own) then();
            };
            AskPace.CountsOutside = delegate(string address) { lock (standIns) foreach (string at in standIns) if (address.StartsWith(at, StringComparison.OrdinalIgnoreCase)) return true; return false; };
            Keyless.On = delegate { return freeOn && System.Threading.Thread.CurrentThread == own; };
            Keyless.Send = delegate { System.Threading.Interlocked.Increment(ref freeSends); throw new Keyless.SwitchedOff(); };
            try
            {
                AskPace.Forget();
                Brain.Off = false;
                // Her own brains with their keys, on a host counted as outside: never paced (an aside, one marked live, a call).
                List<string> keyedAsked = new List<string>();
                Brain keyed = new Brain { Model = "pace-check", Remote = new Cloud(0, "pace-check", serve(LocalReply("Fine."), keyedAsked)) };
                keyed.Aside("You check.", "Say fine.", 40);
                using (AskPace.Live()) keyed.Aside("You check.", "Say fine.", 40);
                CallSession session = new CallSession();
                session.Change(true);
                keyed.AskCall("what are you up to", session, session.Generation);
                lock (slept) { if (slept.Count != 0) wrong.Add("her keyed brain waited " + string.Join(",", slept.ConvertAll(x => x.ToString()).ToArray())); slept.Clear(); }
                lock (keyedAsked) if (keyedAsked.Count != 3) wrong.Add("her keyed brain sent " + keyedAsked.Count + " asks, not 3");

                // Her free brains: her own pace; switched off while it waits, not sent.
                List<string> freeAsked = new List<string>(), freeOffAsked = new List<string>();
                Keyless.Engine free = new Keyless.Engine { Name = "Stand-in", Short = "TEST", Address = serve(LocalReply("Fine."), freeAsked), Fixed = "pace-check", Model = "pace-check", Prefer = "." };
                ChatMessage[] words = { new ChatMessage("system", "You check."), new ChatMessage("user", "Say fine.") };
                AskPace.Forget();
                Keyless.Exchange(free, words);
                wrong.Add(paced("a free brain", AskPace.OwnLeast, AskPace.OwnMost, delegate { lock (freeAsked) return freeAsked.Count; }));
                AskPace.Forget();
                free.Address = serve(LocalReply("Fine."), freeOffAsked);
                during = delegate { freeOn = false; };
                try { Keyless.Exchange(free, words); wrong.Add("a free brain switched off while it waited did not stop"); }
                catch (Keyless.SwitchedOff) { }
                catch (Exception bad) { wrong.Add("a free brain switched off while it waited failed instead: " + bad.GetType().Name + " " + bad.Message); }
                during = null;
                freeOn = true;
                lock (slept) slept.Clear();
                System.Threading.Thread.Sleep(200);
                lock (freeOffAsked) if (freeOffAsked.Count != 0) wrong.Add("a free brain's ask went out after they were switched off while it waited");
                // Switched off while one waits, the free ones are asked no further (none rested, its slot given back) and her
                // own brain answers, as when they were off from the start.
                int[] fails = Array.ConvertAll(Keyless.Engines, e => e.Fails), slots = Array.ConvertAll(Keyless.Engines, e => { lock (e.Sent) return e.Sent.Count; });
                int sendsBefore = freeSends;
                Func<string, string, string> ownWas = Keyless.OwnBrain;
                Keyless.OwnBrain = delegate { return "Fine, from her own."; };
                string who, kept;
                try { kept = Keyless.AskWith("You check.", "Say fine.", out who); }
                finally { Keyless.OwnBrain = ownWas; }
                int tried = freeSends - sendsBefore;
                for (int i = 0; i < Keyless.Engines.Length; i++)
                {
                    Keyless.Engine e = Keyless.Engines[i];
                    int now; lock (e.Sent) now = e.Sent.Count;
                    if (e.Fails != fails[i] || now != slots[i]) wrong.Add(e.Name + " rested or kept its slot after a switched-off ask");
                }
                if (kept != "Fine, from her own." || who != "her own brain" || tried != 1) wrong.Add("a switched-off ask went on to " + tried + " engines, gave " + (kept ?? "null") + " from " + who);
                // The model list, for words or for a look: asked only after her wait, a gap when the engine is ready again;
                // switched off meanwhile, not asked. The stand-in list is empty, so nothing goes out.
                Func<string, string, string[]> modelsWas = Keyless.Models;
                int listed = 0, sleptAtList = -1;
                Keyless.Models = delegate { listed++; lock (slept) sleptAtList = slept.Count; return new string[0]; };
                string seerAddressWas = Keyless.Seer.Address, seerFixedWas = Keyless.Seer.Fixed;
                try
                {
                    Keyless.Engine unlisted = new Keyless.Engine { Name = "Stand-in", Short = "TEST", Address = serve(LocalReply("Fine."), new List<string>()), Prefer = "." };
                    Action<string, Action> listedAfter = delegate(string what, Action ask)
                    {
                        listed = 0; sleptAtList = -1;
                        try { ask(); } catch (Exception) { }
                        int[] got; lock (slept) { got = slept.ToArray(); slept.Clear(); }
                        if (listed != 1 || sleptAtList != 1 || got.Length != 1 || got[0] < AskPace.GapLeast || got[0] > Math.Max(AskPace.GapMost, AskPace.OwnMost))
                            wrong.Add(what + " model list: asked " + listed + " times after " + sleptAtList + " waits, waited " + string.Join(",", Array.ConvertAll(got, x => x.ToString())));
                    };
                    AskPace.Forget(); lock (slept) slept.Clear();
                    AskPace.Readied(unlisted.Address);
                    listedAfter("a free brain's", delegate { sendWas(unlisted, "You check.", "Say fine."); });
                    // A pinned model skips discovery. Exercise the empty list on a local server.
                    List<string> lookAsked = new List<string>();
                    Keyless.Seer.Address = serve(LocalReply("Fine."), lookAsked);
                    Keyless.Seer.Fixed = null;
                    Keyless.Unseen(); AskPace.Forget();
                    AskPace.Readied(Keyless.Seer.Address);
                    listedAfter("a free look's", delegate { Keyless.SeeLive("Fine?", new byte[1]); });
                    lock (lookAsked) if (lookAsked.Count != 0) wrong.Add("a picture was requested after an empty model list");
                    listed = 0; AskPace.Forget();
                    during = delegate { freeOn = false; };
                    try { sendWas(unlisted, "You check.", "Say fine."); wrong.Add("a model list switched off while it waited did not stop"); }
                    catch (Keyless.SwitchedOff) { }
                    catch (Exception bad) { wrong.Add("a model list switched off while it waited failed instead: " + bad.GetType().Name + " " + bad.Message); }
                    during = null; freeOn = true;
                    if (listed != 0) wrong.Add("a model list was asked for after her free brains were switched off while it waited");
                }
                finally
                {
                    during = null; freeOn = true; Keyless.Models = modelsWas; Keyless.Unseen();
                    Keyless.Seer.Address = seerAddressWas;
                    Keyless.Seer.Fixed = seerFixedWas;
                    lock (slept) slept.Clear(); AskPace.Forget();
                }
                // Ready again (off its rest, or its budget back): its next ask waits a gap first, even a live one. The stand-in
                // sends nothing; it reads the wait each ask would have.
                Keyless.Engine first = Keyless.Engines[0];
                Func<DateTime> keylessNow = Keyless.Now;
                DateTime clock = DateTime.UtcNow;
                DateTime[] restWas = Array.ConvertAll(Keyless.Engines, e => e.WaitUntil);
                List<string> readyWaits = new List<string>();
                Keyless.Now = delegate { return clock; };
                Keyless.Send = delegate(Keyless.Engine one, string system, string asked) { lock (readyWaits) readyWaits.Add(one.Short + " " + AskPace.WaitFor(one.Address, true)); return "Fine."; };
                try
                {
                    AskPace.Forget();
                    foreach (Keyless.Engine e in Keyless.Engines) lock (e.Sent) e.Sent.Clear();
                    first.WaitUntil = clock.AddSeconds(-1);
                    first.Held = false;
                    Keyless.AskWith("You check.", "Say fine.", out who);
                    Keyless.AskWith("You check.", "Say fine.", out who);
                    clock = clock.AddSeconds(30);
                    Keyless.AskWith("You check.", "Say fine.", out who);
                    clock = clock.AddSeconds(61);
                    Keyless.AskWith("You check.", "Say fine.", out who);
                    string[] got; lock (readyWaits) got = readyWaits.ToArray();
                    Func<int, int> waitOf = delegate(int i) { return i < got.Length && got[i].StartsWith(first.Short + " ") ? int.Parse(got[i].Substring(first.Short.Length + 1)) : -1; };
                    // First off its rest: a gap. Second at once: its budget is full, the next engine asked. Then its minute up: a gap again.
                    if (got.Length != 4 || waitOf(0) < AskPace.GapLeast || waitOf(1) != -1 || waitOf(2) != -1 || waitOf(3) < AskPace.GapLeast)
                        wrong.Add("a free brain ready again went at once: " + string.Join(", ", got));
                }
                finally
                {
                    Keyless.Now = keylessNow;
                    Keyless.Send = delegate { System.Threading.Interlocked.Increment(ref freeSends); throw new Keyless.SwitchedOff(); };
                    for (int i = 0; i < Keyless.Engines.Length; i++) { Keyless.Engines[i].WaitUntil = restWas[i]; Keyless.Engines[i].Held = false; lock (Keyless.Engines[i].Sent) Keyless.Engines[i].Sent.Clear(); }
                    AskPace.Forget();
                }

                // The hub: a link with a key never paced; one with none, the live pace, as another program waits on it.
                List<string> hubAsked = new List<string>(), hubKeyedAsked = new List<string>();
                BrainHub.PostFor(serve(LocalReply("Fine."), hubKeyedAsked) + "/v1/chat/completions", "{\"model\":\"pace-check\",\"messages\":[]}", "sk-pace-check");
                lock (slept) { if (slept.Count != 0 || hubKeyedAsked.Count != 1) wrong.Add("the hub's keyed link waited " + slept.Count + " times, sent " + hubKeyedAsked.Count); slept.Clear(); }
                BrainHub.PostFor(serve(LocalReply("Fine."), hubAsked) + "/v1/chat/completions", "{\"model\":\"pace-check\",\"messages\":[]}");
                wrong.Add(paced("the hub's keyless link", AskPace.LiveLeast, AskPace.LiveMost, delegate { lock (hubAsked) return hubAsked.Count; }));

                // Outside pictures: her own pace for the ask, the picture check's wait between looks, a gap once it is done;
                // switched off while the ask waits, nothing goes out.
                List<string> hordeAsked = new List<string>(), hordeOffAsked = new List<string>();
                System.Net.Sockets.TcpListener horde;
                HordePictures.Api = FakeServer(new[] { "{\"id\":\"0123-abcd\"}", "{\"done\":true}", "{\"generations\":[]}" }, hordeAsked, out horde);
                lock (standIns) { servers.Add(horde); standIns.Add(HordePictures.Api); }
                AskPace.Forget();
                HordePictures.Make("a lighthouse at dusk");
                int[] looked; lock (slept) { looked = slept.ToArray(); slept.Clear(); }
                if (looked.Length != 3 || looked[0] < AskPace.OwnLeast || looked[0] > AskPace.OwnMost || looked[1] < AskPace.CheckLeast || looked[1] > AskPace.CheckMost
                    || looked[2] < AskPace.GapLeast || looked[2] > AskPace.GapMost)
                    wrong.Add("outside pictures waited " + string.Join(",", Array.ConvertAll(looked, x => x.ToString())));
                lock (hordeAsked) if (hordeAsked.Count != 3) wrong.Add("outside pictures sent " + hordeAsked.Count + " asks, not 3");
                HordePictures.Api = serve("{\"id\":\"0123-abcd\"}", hordeOffAsked);
                AskPace.Forget();
                during = delegate { freeOn = false; };
                HordePictures.Make("a lighthouse at dusk");
                during = null;
                freeOn = true;
                lock (slept) slept.Clear();
                System.Threading.Thread.Sleep(200);
                lock (hordeOffAsked) if (hordeOffAsked.Count != 0) wrong.Add("an outside picture was asked after her free brains were switched off while it waited");
                // Switched off between its looks: it stops looking.
                List<string> hordeStopAsked = new List<string>();
                HordePictures.Api = serve("{\"id\":\"0123-abcd\"}", hordeStopAsked);
                AskPace.Forget();
                int waits = 0;
                during = delegate { if (++waits == 2) freeOn = false; };
                System.Diagnostics.Stopwatch looking = System.Diagnostics.Stopwatch.StartNew();
                HordePictures.Make("a lighthouse at dusk");
                during = null;
                freeOn = true;
                lock (slept) slept.Clear();
                lock (hordeStopAsked) if (hordeStopAsked.Count != 1 || waits != 2 || looking.ElapsedMilliseconds > 5000)
                    wrong.Add("outside pictures kept looking after her free brains were switched off: " + hordeStopAsked.Count + " asks, " + waits + " waits");

                // Her hands on a game with her Claude key: never paced, fast hands or slow.
                List<string> driveAsked = new List<string>();
                string driven = "{\"content\":[{\"type\":\"text\",\"text\":\"Done.\"}],\"stop_reason\":\"end_turn\"}";
                Brain.Anthropic = serve(driven, driveAsked);
                Brain hands = new Brain { Model = "claude-haiku-5-5", Remote = new Cloud("sk-ant-test", "claude-haiku-5-5") };
                hands.Drive("Tools", "[]", "[]", true, true);
                hands.Drive("Tools", "[]", "[]", true, false);
                lock (slept) { if (slept.Count != 0) wrong.Add("a game turn on her Claude key waited " + slept.Count + " times"); slept.Clear(); }
                lock (driveAsked) if (driveAsked.Count != 2) wrong.Add("game turns sent " + driveAsked.Count + " asks, not 2");

                // Her answer to what was said, from her keyed brain: never paced.
                List<string> heardAsked = new List<string>();
                string answered = "Morning, mostly.";
                CloseTalk();
                job = null; working = null; agent = null; dictation = null;
                Think = null;
                Speak = FreeSpeak = delegate { return null; };
                brain.Model = "pace-check";
                brain.Remote = new Cloud(0, "pace-check", serve(LocalReply(answered), heardAsked));
                AskPace.Forget();
                anyThread = true;
                Hear("when do you like to wake up");
                System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
                while (reply != answered && waited.ElapsedMilliseconds < 10000) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                if (reply != answered) wrong.Add("her answer never came: " + reply);
                else lock (slept) { if (slept.Count != 0) wrong.Add("her answer waited " + string.Join(",", slept.ConvertAll(x => x.ToString()).ToArray())); slept.Clear(); }
                CloseTalk();
            }
            finally
            {
                during = null;
                AskPace.Sleep = sleepWas; AskPace.CountsOutside = null; AskPace.Forget();
                Keyless.On = onWas; Keyless.Send = sendWas; HordePictures.Api = hordeWas; Brain.Anthropic = anthropicWas; Brain.Off = offWas;
                brain.Model = modelWas; brain.Remote = remoteWas; Think = thinkWas; Speak = speakWas; FreeSpeak = freeWas;
                foreach (System.Net.Sockets.TcpListener server in servers) server.Stop();
            }
            wrong.RemoveAll(x => x == null);
            if (wrong.Count > 0) throw new Exception("Asks through their hookups: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS asks through their hookups: her keyed brains (her answer, a call, asides, game turns, a keyed hub link) never wait; her free brains (their model lists too) and"
                + " outside pictures at her own pace, a keyless hub link live, each a gap once ready again; No AI or her free brains switched off while one waits, nothing goes out and the asking or looking stops");
        }
    }
}
#endif
