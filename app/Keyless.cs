using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    // Cognition engine: her lines grown by role-play asks to free keyless services in turn, then her own brain. Off until
    // turned on; the ask is in Words. On the switch's side only her own brain is asked.
    internal static class Keyless
    {
        // Its plug-in on the Mods page, laid in off with her other starters: the same setting as its Toggles row.
        internal const string PluginId = "conversations";

        internal sealed class Engine
        {
            internal string Name, Short, Address, Prefer, Key;
            internal bool Agent;
            internal string Model;
            // A model named outright, for a service whose model list isn't the usual one; none means picked from its list.
            internal string Fixed;
            internal int Fails;
            internal DateTime WaitUntil;
            // Held back (resting, or its budget full) since its last ask: its next one waits a moment once it is free.
            internal bool Held;
            // Its budget, a little under what its provider publishes (0 is no limit), and the asks sent inside the last day.
            internal int PerMinute, PerHour, PerDay;
            internal readonly List<DateTime> Sent = new List<DateTime>();
            internal bool LimitSaid;
            // Its model's answers cut off with nothing said, in a row, and the models passed over for it.
            internal int Cut;
            internal readonly List<string> Passed = new List<string>();
        }

        // A provider's own "too many": the time it says to wait, or the length of the budget it ran past.
        internal sealed class Limited : Exception
        {
            internal readonly TimeSpan Reset;
            internal Limited(TimeSpan reset) : base("hit its rate limit") { Reset = reset; }
        }

        // Asked in this order. Each lists its models at /v1/models; the one used is picked by
        // Prefer from that list, so a catalogue that changes never breaks it.
        internal static readonly Engine[] Engines =
        {
            // In OVH's place (it now allows one keyless ask a year): Pollinations' keyless text route, its "openai" model; one
            // reply in 45 seconds for each address, its own refusal says.
            new Engine { Name = "Pollinations.AI", Short = "POLL", Address = "https://text.pollinations.ai/openai", Fixed = "openai", Prefer = @".", PerMinute = 1, PerHour = 60 },
            // Published: 200 an hour for each address on free models (Kilo's Models & Providers page); 200 a day is listed elsewhere.
            new Engine { Name = "Kilo Gateway", Short = "KILO", Address = "https://ai-gateway.kilo.ai/api", Prefer = @"^kilo-auto/free$|:free$", PerMinute = 15, PerHour = 180, PerDay = 180 },
            // Published: 2 a second and 90 a minute for each address on its submit routes (AI Horde's service limits).
            new Engine { Name = "AI Horde", Short = "HORDE", Address = "https://oai.aihorde.net", Prefer = @".", Key = "0000000000", Agent = true, PerMinute = 60 }
        };

        // The one that looks at her pictures: Kilo's free model that sees. OVHcloud left, allowing one keyless ask a week;
        // a look waits on its budget and says nothing back until it answers.
        internal static readonly Engine Seer = new Engine { Name = "Kilo Gateway", Short = "KILO", Address = "https://ai-gateway.kilo.ai/api", Fixed = "nvidia/nemotron-3.5-super-vl:free", Prefer = @"-vl[-:]|vision", PerMinute = 15, PerHour = 180, PerDay = 180 };

        // The switch, her own brain as the last to ask, and how they are reached. Set by her window; checks swap them.
        internal static Func<bool> On = delegate { return false; };
        internal static Func<string, string, string> OwnBrain;
        internal static Func<Engine, string, string, string> Send = Post;
        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };
        // What the Toggles side shows: OK, or the first one resting after a failure, by a short name so it fits its box at any
        // size; the whole of it is in the box's tip.
        internal static string Status
        {
            get
            {
                foreach (Engine one in Engines) if (Now() < one.WaitUntil) return "[" + one.Short + " RESTING]";
                return "[STATUS:OK]";
            }
        }

#if CHECKS
        // The picture model forgotten, so the next look asks for the list again.
        internal static void Unseen() { seeing = null; }

        // Every engine's resting status and the all-clear fit the Toggles status box (170 wide, minus its frame) at 100 and
        // 150%, in the box's own font; the whole sentence is its tip.
        internal static void StatusCheck(List<string> checks)
        {
            Func<DateTime> nowWas = Now;
            DateTime[] waitWas = Array.ConvertAll(Engines, one => one.WaitUntil);
            List<string> wrong = new List<string>();
            try
            {
                Now = delegate { return new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc); };
                List<string> shown = new List<string> { Status };
                for (int i = Engines.Length - 1; i >= 0; i--) { Engines[i].WaitUntil = Now().AddMinutes(5); shown.Add(Status + "|" + StatusTip); }
                foreach (float zoom in new[] { 1f, 1.5f })
                    using (System.Drawing.Font font = Neon.Type(9.5f * zoom))
                        foreach (string one in shown)
                        {
                            string text = one.Split('|')[0];
                            int wide = System.Windows.Forms.TextRenderer.MeasureText(text, font).Width;
                            if (wide > (int)(162 * zoom)) wrong.Add(text + " is " + wide + " px at " + zoom * 100 + "%");
                            if (one.IndexOf('|') > 0 && one.IndexOf(" min", StringComparison.Ordinal) < 0) wrong.Add("no tip for " + text);
                        }
            }
            finally { Now = nowWas; for (int i = 0; i < Engines.Length; i++) Engines[i].WaitUntil = waitWas[i]; }
            if (wrong.Count > 0) throw new Exception("A Cognition engine status does not fit its box: " + string.Join(" | ", wrong.ToArray()));
            checks.Add("PASS every Cognition engine status fits its box at 100 and 150%, a resting service by its short name, the whole sentence in the box's tip");
        }
#endif

#if CHECKS
        // A mod's plain-words ask is kept and rests nothing; her JSON line ask still refuses words with no '{', and a mod's
        // ask refuses an error page.
        internal static void FreeAskCheck(List<string> checks)
        {
            Func<Engine, string, string, string> sendWas = Send;
            Func<bool> onWas = On;
            Func<string, string, string> ownWas = OwnBrain;
            string answer = "TITLE: The Lantern Keeper\nPART: The lamp\nFACT: Mara is twelve";
            List<string> wrong = new List<string>();
            try
            {
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
                On = delegate { return true; };
                OwnBrain = null;
                Send = delegate(Engine one, string system, string words) { return answer; };
                string who, got = AskWith("You plan a piece of writing.", "Plan a novel.", out who);
                if (got != answer) wrong.Add("a mod's plain answer was dropped");
                if (Array.Exists(Engines, one => one.Fails > 0 || one.WaitUntil > DateTime.MinValue)) wrong.Add("a plain answer rested an engine");
                string line = Ask("words", out who);
                if (line != null) wrong.Add("a line ask kept an answer with no '{'");
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                Send = delegate(Engine one, string system, string words) { return "<!DOCTYPE html><html><body>502 Bad Gateway</body></html>"; };
                if (AskWith("You plan a piece of writing.", "Plan a novel.", out who) != null) wrong.Add("a mod's ask kept an error page");
                // The first brain fails outright: a caller's own test never sees its empty answer, and the next brain is asked.
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                Send = delegate(Engine one, string system, string words) { if (one == Engines[0]) throw new Exception("The operation has timed out"); return "{\"ok\":1}"; };
                got = AskWith("You make cards.", "Ten cards.", out who, reply => reply.IndexOf('{') >= 0);
                if (got != "{\"ok\":1}" || Engines[0].Fails != 1 || Engines[0].WaitUntil <= DateTime.MinValue) wrong.Add("a brain that failed outright stopped the asking or wasn't rested");
                // Cut off by its room: asked to carry on with what it said so far, the parts joined; still cut off after the
                // last ask, ended at its last whole sentence.
                Send = sendWas;
                Func<Engine, ChatMessage[], CompletionChoice> exchangeWas = Exchange;
                try
                {
                    List<int> rounds = new List<int>();
                    Func<string, string, CompletionChoice> part = (text, stop) => new CompletionChoice { Message = new CompletionMessage { Content = text }, Stopped = stop };
                    Exchange = delegate(Engine one, ChatMessage[] messages)
                    {
                        rounds.Add(messages.Length);
                        if (messages.Length == 2) return part("Today I drew a sunset. Then came the blog post, fingers twitch", "length");
                        if (messages[2].Content.EndsWith("twitch", StringComparison.Ordinal) && messages[3].Content == CarryOn) return part("ing over the keys. A good day.", "stop");
                        return part("nothing", "stop");
                    };
                    Engine first = Engines[0];
                    string modelWas = first.Model;
                    first.Model = first.Model ?? "stand-in";
                    try
                    {
                        string whole = Post(first, "You write her journal.", "Today.");
                        if (whole != "Today I drew a sunset. Then came the blog post, fingers twitching over the keys. A good day." || rounds.Count != 2) wrong.Add("a cut-off answer wasn't carried on: " + whole);
                        rounds.Clear();
                        Exchange = delegate(Engine one, ChatMessage[] messages) { rounds.Add(messages.Length); return part(messages.Length == 2 ? "One whole line. Then a half" : " and more half", "length"); };
                        whole = Post(first, "You write her journal.", "Today.");
                        if (whole != "One whole line." || rounds.Count != 1 + MostCarryOns) wrong.Add("one cut off every time wasn't ended at its last sentence: " + whole + ", asked " + rounds.Count);
                    }
                    finally { first.Model = modelWas; }
                }
                finally { Exchange = exchangeWas; }
                if (wrong.Count > 0) throw new Exception("The free ask went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS a mod's free ask keeps a plain answer and rests nothing; a line ask still refuses one with no '{'; an error page is refused; a brain that fails outright is rested and the next asked; one cut off by its room is asked to carry on, and ended at its last sentence if it still is");
            }
            finally
            {
                Send = sendWas; On = onWas; OwnBrain = ownWas;
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
            }
        }
#endif

#if CHECKS
        // Online fallback asks AI Horde, then Kilo, then Pollinations, each only when the one before gave nothing; off, none.
        internal static void TalkCheck(List<string> checks)
        {
            Func<Engine, string, string, string> sendWas = Send;
            Func<DateTime> nowWas = Now;
            Func<bool> onWas = On;
            DateTime at = new DateTime(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
            List<string> asked = new List<string>(), wrong = new List<string>();
            try
            {
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
                Now = delegate { at = at.AddMinutes(2); return at; };
                On = delegate { return true; };
                string down = null;
                Send = delegate(Engine one, string system, string words) { asked.Add(one.Name); return one.Name == down ? null : "Hi from " + one.Name; };
                string who;
                string said = Talk("You are her.", "hello", out who);
                if (said != "Hi from AI Horde" || asked.Count != 1) wrong.Add("first ask went to " + string.Join(", ", asked.ToArray()));
                asked.Clear();
                foreach (Engine one in Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; }
                down = "AI Horde";
                said = Talk("You are her.", "hello", out who);
                if (who != "Kilo Gateway" || string.Join(",", asked.ToArray()) != "AI Horde,Kilo Gateway") wrong.Add("with AI Horde down it asked " + string.Join(", ", asked.ToArray()));
                asked.Clear();
                On = delegate { return false; };
                if (Talk("You are her.", "hello", out who) != null || asked.Count > 0) wrong.Add("switched off, it still asked " + string.Join(", ", asked.ToArray()));
            }
            finally
            {
                Send = sendWas; Now = nowWas; On = onWas;
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
            }
            if (wrong.Count > 0) throw new Exception("Online fallback went wrong: " + string.Join(" | ", wrong.ToArray()));
            checks.Add("PASS online fallback asks AI Horde, then Kilo, then Pollinations, the next only when one gives nothing, and none while off");
        }

        // A burst of asks over three simulated hours never sends past any engine's budget in any minute, hour or day; a "too
        // many" that still comes back rests that engine until its reset, said once, and it is not asked before then.
        internal static void BudgetCheck(List<string> checks)
        {
            Func<Engine, string, string, string> sendWas = Send;
            Func<DateTime> nowWas = Now;
            Func<string, string, string> ownWas = OwnBrain;
            DateTime at = new DateTime(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
            Dictionary<Engine, List<DateTime>> sent = new Dictionary<Engine, List<DateTime>>();
            List<string> wrong = new List<string>();
            try
            {
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; sent[one] = new List<DateTime>(); }
                Now = delegate { return at; };
                OwnBrain = null;
                Engine refusing = null;
                DateTime refusedAt = DateTime.MinValue;
                Send = delegate(Engine one, string system, string words)
                {
                    sent[one].Add(at);
                    if (one == refusing && refusedAt == DateTime.MinValue) { refusedAt = at; throw new Limited(TimeSpan.FromMinutes(30)); }
                    return "{\"ok\": [\"fine\"]}";
                };
                // A burst: an ask every half second for three hours, the first engine with room taking each.
                for (int i = 0; i < 21600; i++)
                {
                    at = at.AddMilliseconds(500);
                    if (i == 2000) refusing = Engines[2];
                    string who;
                    Ask("words", out who);
                }
                foreach (KeyValuePair<Engine, List<DateTime>> one in sent)
                {
                    List<DateTime> times = one.Value;
                    for (int i = 0; i < times.Count; i++)
                    {
                        Func<TimeSpan, int> back = span => times.FindAll(t => t <= times[i] && times[i] - t < span).Count;
                        if (one.Key.PerMinute > 0 && back(TimeSpan.FromMinutes(1)) > one.Key.PerMinute) { wrong.Add(one.Key.Short + " past its minute budget"); break; }
                        if (one.Key.PerHour > 0 && back(TimeSpan.FromHours(1)) > one.Key.PerHour) { wrong.Add(one.Key.Short + " past its hour budget"); break; }
                        if (one.Key.PerDay > 0 && back(TimeSpan.FromDays(1)) > one.Key.PerDay) { wrong.Add(one.Key.Short + " past its day budget"); break; }
                    }
                }
                List<DateTime> horde = sent[Engines[2]];
                int during = horde.FindAll(t => t > refusedAt && t < refusedAt.AddMinutes(30)).Count;
                if (refusedAt == DateTime.MinValue || during != 0) wrong.Add("the refused engine was asked " + during + " times before its reset");
                if (!Spent(429) || !Spent(402) || Spent(400) || Gone(402)) wrong.Add("a 402 \"Free limit reached\" not read as a spent limit");
                if (wrong.Count > 0) throw new Exception("The free engines' budgets went wrong: " + string.Join(" | ", wrong.ToArray()));
                checks.Add("PASS a burst of asks over three hours stays inside every free engine's budget (" + Engines[0].Short + " " + sent[Engines[0]].Count + ", Kilo " + sent[Engines[1]].Count + ", Horde " + horde.Count + " sent), and a \"too many\" or Pollinations' 402 rests that engine until its reset, not asked before");
            }
            finally
            {
                Send = sendWas; Now = nowWas; OwnBrain = ownWas;
                foreach (Engine one in Engines) { one.Sent.Clear(); one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.LimitSaid = false; }
            }
        }
#endif

        internal static string StatusTip
        {
            get
            {
                foreach (Engine one in Engines)
                    if (Now() < one.WaitUntil) return one.Name + " is resting after a failure, back in " + Math.Max(1, (int)Math.Ceiling((one.WaitUntil - Now()).TotalMinutes)) + " min; the next one is asked meanwhile.";
                return "Every free service is answering.";
            }
        }

        internal const string Instructions = "You write short dialogue lines for a companion character in a desktop role-playing game. Reply with only the JSON asked for.";
        // Her other side's own role-play instruction, from its file: the free ones grow that side's lines too.
        internal static string SenpaiInstructions = "";
        private static string InstructionsNow { get { return Brain.SenpaiLive && SenpaiInstructions.Length > 0 ? SenpaiInstructions : Instructions; } }

        // Each in turn while it isn't resting; on a drop, a refusal or a limit, the next. One that fails rests 1 minute, then
        // 2, 4 and on to an hour, and says so in her log as a PROBLEM line. Null when nobody gave a usable reply.
        internal static string Ask(string words, out string who)
        {
            who = null;
#if CHECKS
            // Dialogue growth cannot use a mod check's scripted replies or put its engines to rest.
            if (CheckingModReplies) return null;
#endif
            // Both sides go to the free ones; her other side only with its own instruction.
            if (!Brain.SenpaiLive || SenpaiInstructions.Length > 0)
                foreach (Engine one in Engines)
                {
                    if (!Ready(one)) continue;
                    string reply = null, why = null;
                    try { reply = Send(one, InstructionsNow, words); }
                    catch (SwitchedOff) { Unslot(one); break; }
                    catch (Limited limit) { Rested(one, limit); continue; }
                    catch (Exception bad) { why = bad.Message; }
                    if (Usable(reply)) { one.Fails = 0; one.LimitSaid = false; who = one.Name; return reply; }
                    one.Fails++;
                    one.WaitUntil = Now().AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, one.Fails - 1))));
                    Brain.Log("PROBLEM", -1, "Cognition engine: " + one.Name + " " + (why ?? (reply == null ? "gave nothing back" : "sent nothing usable")) + "; asking the next.");
                }
            Func<string, string, string> own = OwnBrain;
            if (own == null) return null;
            try
            {
                string reply = own(InstructionsNow, words);
                if (Usable(reply)) { who = "her own brain"; return reply; }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return null;
        }

        // A mod's background work through the free ones (when their switch is on), then her own brain; never a paid one.
        // Plain words are kept unless the caller says what it needs. Null when nobody answered; a failure rests as above.
        internal static string AskWith(string system, string words, out string who) { return AskWith(system, words, out who, null); }

        internal static string AskWith(string system, string words, out string who, Func<string, bool> usable) { return AskWith(system, words, out who, usable, null); }

        // The same, skipping the free brain named, for a second brain's word on what that one made.
        internal static string AskWith(string system, string words, out string who, Func<string, bool> usable, string besides)
        {
            who = null;
            Func<string, bool> kept = usable ?? Plain;
            if (On())
                foreach (Engine one in Engines)
                {
                    if (one.Name == besides || !Ready(one)) continue;
                    string reply = null, why = null;
                    longer = true;
                    try { reply = Send(one, system, words); }
                    catch (SwitchedOff) { Unslot(one); break; }
                    catch (Limited limit) { Rested(one, limit); continue; }
                    catch (Exception bad) { why = bad.Message; }
                    finally { longer = false; }
                    if (reply != null && kept(reply)) { one.Fails = 0; one.LimitSaid = false; who = one.Name; return reply; }
                    one.Fails++;
                    one.WaitUntil = Now().AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, one.Fails - 1))));
                    Brain.Log("PROBLEM", -1, "A mod's free ask: " + one.Name + " " + (why ?? (reply == null ? "gave nothing back" : "sent nothing usable")) + "; asking the next.");
                }
            Func<string, string, string> own = OwnBrain;
            // Her own brain never gives a second word on what it made itself.
            if (own == null || besides == "her own brain") return null;
            try
            {
                string reply = own(system, words);
                if (reply != null && kept(reply)) { who = "her own brain"; return reply; }
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); }
            return null;
        }

        // The last stop, after Online fallback's free brain: a plain chat line from AI Horde, then Kilo, then Pollinations.
        // With Online fallback or the Cognition engine on; null when none of them answered.
        internal static readonly string[] TalkOrder = { "AI Horde", "Kilo Gateway", "Pollinations.AI" };
        internal static Func<bool> FallbackOn = delegate { return false; };
        [ThreadStatic] private static bool talking;

        internal static string Talk(string system, string words, out string who)
        {
            who = null;
            if (!On() && !FallbackOn()) return null;
            bool talkingWas = talking;
            talking = true;
            try { return TalkEach(system, words, out who); }
            finally { talking = talkingWas; }
        }

        private static string TalkEach(string system, string words, out string who)
        {
            who = null;
            foreach (string name in TalkOrder)
            {
                Engine one = Array.Find(Engines, delegate(Engine each) { return each.Name == name; });
                if (one == null || !Ready(one)) continue;
                string reply = null, why = null;
                longer = true;
                try { reply = Send(one, system, words); }
                catch (SwitchedOff) { Unslot(one); break; }
                catch (Limited limit) { Rested(one, limit); continue; }
                catch (Exception bad) { why = bad.Message; }
                finally { longer = false; }
                if (Plain(reply)) { one.Fails = 0; one.LimitSaid = false; who = one.Name; return reply; }
                one.Fails++;
                one.WaitUntil = Now().AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, one.Fails - 1))));
                Brain.Log("PROBLEM", -1, "Online fallback: " + one.Name + " " + (why ?? (reply == null ? "gave nothing back" : "sent nothing usable")) + "; asking the next.");
            }
            return null;
        }

        // A mod's answer worth keeping: words, not nothing and not a server's error page.
        internal static bool Plain(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply)) return false;
            string start = reply.TrimStart();
            return !start.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) && !start.StartsWith("<html", StringComparison.OrdinalIgnoreCase)
                && !start.StartsWith("{\"error\"", StringComparison.OrdinalIgnoreCase);
        }

        // A mod's ask, which wants a longer answer than one of her lines: room for it, and for a model that thinks first.
        [ThreadStatic] private static bool longer;

        // The free ones in turn on either side, for a line of hers only (smoothing): a role-play ask carries the line and
        // nothing of theirs. Null when none gave a usable reply; a failure rests as above.
        internal static string AskAny(string system, string words)
        {
            foreach (Engine one in Engines)
            {
                if (!Ready(one)) continue;
                string reply = null;
                try { reply = Send(one, system, words); }
                catch (SwitchedOff) { Unslot(one); return null; }
                catch (Limited limit) { Rested(one, limit); continue; }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                if (Usable(reply)) { one.Fails = 0; one.LimitSaid = false; return reply; }
                one.Fails++;
                one.WaitUntil = Now().AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, one.Fails - 1))));
            }
            return null;
        }

        // Free to ask now: off its rest and a slot taken in its budget. One just free again after being held back tells the
        // pace, so its next ask waits a moment rather than going the instant it can.
        private static bool Ready(Engine one)
        {
            if (one.WaitUntil > DateTime.MinValue && Now() >= one.WaitUntil) { one.WaitUntil = DateTime.MinValue; one.Held = true; }
            if (Now() < one.WaitUntil || !Slot(one)) { one.Held = true; return false; }
            if (one.Held) { one.Held = false; DesktopNeon.AskPace.Readied(one.Address); }
            return true;
        }

        // A slot in the engine's budget, taken when one is free: then the ask may go. With none free it waits its turn and the
        // next engine is asked, so an ask is never sent only to come back "too many".
        internal static bool Slot(Engine one)
        {
            DateTime now = Now();
            lock (one.Sent)
            {
                one.Sent.RemoveAll(at => now - at >= TimeSpan.FromDays(1));
                Func<TimeSpan, int> within = span => one.Sent.FindAll(at => now - at < span).Count;
                if (one.PerMinute > 0 && within(TimeSpan.FromMinutes(1)) >= one.PerMinute) return false;
                if (one.PerHour > 0 && within(TimeSpan.FromHours(1)) >= one.PerHour) return false;
                if (one.PerDay > 0 && one.Sent.Count >= one.PerDay) return false;
                one.Sent.Add(now);
                return true;
            }
        }

        // A "too many" that still came back: the engine rests until its reset, said once in her log, not asked every tick.
        private static void Rested(Engine one, Limited limit)
        {
            one.WaitUntil = Now() + limit.Reset;
            if (one.LimitSaid) return;
            one.LimitSaid = true;
            Brain.Log("PROBLEM", -1, "Cognition engine: " + one.Name + " hit its rate limit; resting until " + one.WaitUntil.ToLocalTime().ToString("HH:mm") + ".");
        }

        // The reset a spent tier's refusal names, or the length of the budget it ran past.
        private static TimeSpan ResetOf(Engine one, WebResponse response)
        {
            int seconds;
            string after = response == null ? null : response.Headers["Retry-After"];
            if (after != null && int.TryParse(after.Trim(), out seconds) && seconds > 0) return TimeSpan.FromSeconds(Math.Min(seconds, 86400));
            return one.PerDay > 0 && one.Sent.Count >= one.PerDay ? TimeSpan.FromHours(24) : one.PerHour > 0 ? TimeSpan.FromHours(1) : TimeSpan.FromMinutes(1);
        }

        private static bool Usable(string reply) { return !string.IsNullOrWhiteSpace(reply) && reply.IndexOf('{') >= 0; }

        // The model it lists that matches what is wanted from it, or its first.
        internal static string Pick(string[] models, string prefer) { return Pick(models, prefer, null); }

        // The same, leaving out the models passed over; with every one passed, the list is tried afresh.
        internal static string Pick(string[] models, string prefer, List<string> passed)
        {
            if (models == null || models.Length == 0) return null;
            string[] left = models;
            if (passed != null)
                lock (passed)
                {
                    left = Array.FindAll(models, one => !passed.Contains(one));
                    if (left.Length == 0) { passed.Clear(); left = models; }
                }
            foreach (string one in left) if (Regex.IsMatch(one ?? "", prefer, RegexOptions.IgnoreCase)) return one;
            return left[0];
        }

        // An answer cut off with nothing said: the second in a row passes its model over. True when it was passed.
        internal static bool Cutoff(Engine one)
        {
            if (++one.Cut < 2 || one.Model == null) return false;
            lock (one.Passed) if (!one.Passed.Contains(one.Model)) one.Passed.Add(one.Model);
            one.Model = null;
            one.Cut = 0;
            return true;
        }

        // A service turning a model away (bad ask, refused, not found): the model is picked again from its list.
        internal static bool Gone(int status) { return status == 400 || status == 403 || status == 404; }

        // A spent free tier: 429, or Pollinations' 402 "Free limit reached".
        internal static bool Spent(int status) { return status == 429 || status == 402; }

        // How often an answer cut off by its room is asked to carry on before what it has is ended at its last sentence.
        internal const int MostCarryOns = 2;
        internal const string CarryOn = "You were cut off. Carry on from exactly where you stopped, without repeating anything.";

        // The model list asked for as any ask is: the person's wait first (a gap when the engine is ready again), nothing if
        // they were switched off meanwhile. Checks swap in a stand-in list.
        internal static Func<string, string, string[]> Models = delegate(string address, string key) { return Brain.ServerModels(address, key); };
        private static string[] Listed(Engine one)
        {
            DesktopNeon.AskPace.Before(one.Address);
            if (DesktopNeon.Brain.Off || !On() && !talking) { DesktopNeon.Brain.TurnAway(one.Address); throw new SwitchedOff(); }
            return Models(one.Address, one.Key);
        }

        // One answer, and while it stops for room, the rest asked for, so a piece of writing never ends mid-sentence.
        private static string Post(Engine one, string system, string words)
        {
            if (one.Model == null) one.Model = one.Fixed ?? Pick(Listed(one), one.Prefer, one.Passed);
            if (one.Model == null) throw new Exception("lists no model to use");
            StringBuilder whole = new StringBuilder();
            for (int round = 0; ; round++)
            {
                ChatMessage[] messages = round == 0
                    ? new[] { new ChatMessage("system", system), new ChatMessage("user", words) }
                    : new[] { new ChatMessage("system", system), new ChatMessage("user", words), new ChatMessage("assistant", whole.ToString()), new ChatMessage("user", CarryOn) };
                CompletionChoice first;
                // Switched off before a carry-on: what already came back is kept, and so is the slot it used.
                try { first = Exchange(one, messages); }
                catch (SwitchedOff) { if (round == 0) throw; return Ended(whole.ToString()); }
                string said = first != null && first.Message != null ? first.Message.Content : null;
                if (string.IsNullOrWhiteSpace(said))
                {
                    if (round > 0) return Ended(whole.ToString());
                    // Nothing said: why, for her log (a model that spent its room thinking stops at "length"). Cut off twice in
                    // a row, the model is passed over and the next it lists is picked.
                    if (first != null)
                    {
                        bool thought = first.Message != null && (!string.IsNullOrEmpty(first.Message.Thinking) || !string.IsNullOrEmpty(first.Message.Reasoning));
                        if (first.Stopped == "length" && Cutoff(one)) Brain.Log("PROBLEM", -1, "A mod's free ask: " + one.Name + " keeps thinking past its room, so its next model is used.");
                        throw new Exception("answered with nothing" + (first.Stopped != null ? ", stopped by " + first.Stopped : "") + (thought ? " after thinking" : ""));
                    }
                    return said;
                }
                one.Cut = 0;
                whole.Append(said);
                if (first.Stopped != "length") return whole.ToString();
                if (round >= MostCarryOns) return Ended(whole.ToString());
            }
        }

        // An answer still cut off, ended after its last whole sentence; one with none is kept as it is.
        internal static string Ended(string text)
        {
            Match last = Regex.Match(text ?? "", @"[.!?\u2026][""'\u201D\u2019)*_\]]*(?=\s|$)", RegexOptions.RightToLeft);
            return last.Success ? text.Substring(0, last.Index + last.Length) : text;
        }

        // One request to a service and its first choice; stood in by the checks.
        internal static Func<Engine, ChatMessage[], CompletionChoice> Exchange = Once;

        // Switched off (No AI, or these brains) while an ask waited: not a failure, the free ones are asked no further.
        internal sealed class SwitchedOff : Exception
        {
            internal SwitchedOff() : base("switched off while it waited") { }
        }

        // Waits at a person's pace; switched off while it waits, the ask is not sent.
        private static void Paced(string address, HttpWebRequest request, bool picture = false)
        {
            DesktopNeon.AskPace.Before(address);
            if (picture ? !CanReviewPicture() : DesktopNeon.Brain.Off || !On() && !talking)
            {
                DesktopNeon.Brain.TurnAway(address);
                request.Abort();
                throw new SwitchedOff();
            }
        }

        // The budget slot of an ask that never went out, given back.
        private static void Unslot(Engine one)
        {
            lock (one.Sent) if (one.Sent.Count > 0) one.Sent.RemoveAt(one.Sent.Count - 1);
        }

        private static CompletionChoice Once(Engine one, ChatMessage[] messages)
        {
            CompletionRequest body = new CompletionRequest
            {
                Model = one.Model,
                Messages = messages,
                Limit = longer ? 2400 : 900,
                Temperature = 0.9
            };
            HttpWebRequest request = NetPolicy.Open(NetPolicy.Models, one.Address + "/v1/chat/completions");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = request.ReadWriteTimeout = 60000;
            request.AllowAutoRedirect = false;
            request.UserAgent = DesktopNeon.Anon.Agent;
            if (one.Key != null) request.Headers["Authorization"] = "Bearer " + one.Key;
            Paced(one.Address, request);
            // AI Horde asks each app to name itself: a made-up name, kept through a burst of asks and new at least hourly, so nothing ties her asks together.
            if (one.Agent) request.Headers["Client-Agent"] = DesktopNeon.Anon.Client();
            using (Stream into = request.GetRequestStream()) new DataContractJsonSerializer(typeof(CompletionRequest)).WriteObject(into, body);
            WebResponse answered;
            try { answered = request.GetResponse(); }
            catch (WebException failed)
            {
                // Its answer is closed whatever it was, so a run of failures never holds her connections open.
                using (WebResponse failedWith = failed.Response)
                {
                    HttpWebResponse said = failedWith as HttpWebResponse;
                    if (said != null && Spent((int)said.StatusCode)) throw new Limited(ResetOf(one, said));
                    // A model the service no longer takes is picked again on the next ask.
                    if (said != null && Gone((int)said.StatusCode)) one.Model = null;
                }
                throw;
            }
            using (WebResponse response = answered)
            using (Stream back = response.GetResponseStream())
            {
                CompletionReply reply = (CompletionReply)new DataContractJsonSerializer(typeof(CompletionReply)).ReadObject(back);
                return reply != null && reply.Choices != null && reply.Choices.Length > 0 ? reply.Choices[0] : null;
            }
        }

        // With a stand-in, nothing sent: her picture and the question are what go, the answer comes back with who said it,
        // nothing goes while her free brains are off, and a spent minute waits for the next instead of failing.
#if CHECKS
        internal static void SeeCheck(List<string> checks)
        {
            Func<bool> onWas = On;
            Func<bool> fallbackWas = FallbackOn;
            Func<string, byte[], string> seeWas = SeeWith;
            Func<DateTime> nowWas = Now;
            List<string> wrong = new List<string>();
            try
            {
                Engine one = Seer;
                lock (one.Sent) one.Sent.Clear();
                one.Fails = 0;
                one.WaitUntil = DateTime.MinValue;
                string asked = null;
                int sent = 0;
                SeeWith = delegate(string question, byte[] png) { asked = question; sent = png.Length; return "WORST: the lid floats\nCHANGE: sink it in by a millimetre"; };
                On = delegate { return false; };
                string who;
                FallbackOn = delegate { return true; };
                if (See("How does it look?", new byte[] { 1, 2, 3 }, out who) != null || asked != null) wrong.Add("it looked while Cognition was off");
                On = delegate { return true; };
                FallbackOn = delegate { return false; };
                if (See("How does it look?", new byte[] { 1 }, out who) != null || asked != null) wrong.Add("Cognition alone sent a picture");
                FallbackOn = delegate { return true; };
                string said = See("How does it look?", new byte[] { 1, 2, 3 }, out who);
                if (said == null || !said.StartsWith("WORST: the lid floats", StringComparison.Ordinal) || who != one.Name || asked != "How does it look?" || sent != 3) wrong.Add("the answer was " + (said ?? "none") + " from " + (who ?? "none"));
                // Her text asks spent the minute: the look waits for the next one rather than failing.
                DateTime clock = DateTime.UtcNow;
                Now = delegate { return clock; };
                lock (one.Sent) { one.Sent.Clear(); for (int i = 0; i < Math.Max(1, one.PerMinute); i++) one.Sent.Add(clock); }
                System.Threading.Thread moves = new System.Threading.Thread(delegate() { System.Threading.Thread.Sleep(200); clock = clock.AddSeconds(61); });
                moves.Start();
                said = See("Again?", new byte[] { 4 }, out who);
                moves.Join();
                if (said == null) wrong.Add("a spent minute made it fail instead of wait");
                if (wrong.Count > 0) throw new Exception("Her look at a picture went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS her picture looked at by a free model that sees, with a stand-in: only the picture and the question go, the answer and who said it come back, nothing while her free brains are off, and a spent minute waits for the next");
            }
            finally { On = onWas; FallbackOn = fallbackWas; SeeWith = seeWas; Now = nowWas; lock (Seer.Sent) Seer.Sent.Clear(); }
        }
#endif

        // Cognition alone is text only. A mod's separate free picture reviewer isn't their chosen Brain.
        private static bool CanReviewPicture() { return !Brain.Off && On() && FallbackOn() && !Brain.SenpaiLive; }

        // Her own picture put to a free model that sees (Kilo's, keyless) with a question: its answer, or null. Only the
        // picture and the question go out, inside that engine's own budget, waited for up to two and a half minutes.
        internal static string See(string question, byte[] png, out string who)
        {
            who = null;
            if (!CanReviewPicture() || png == null) return null;
            Engine one = Seer;
            DateTime until = Now().AddSeconds(150);
            while (!Ready(one))
            {
                if (!CanReviewPicture() || Now() > until) return null;
                System.Threading.Thread.Sleep(SeeWith == SeeLive ? 5000 : 10);
            }
            try
            {
                string said = SeeWith(question, png);
                if (!string.IsNullOrWhiteSpace(said)) { who = one.Name; return said.Trim(); }
                Brain.Log("PROBLEM", -1, "A look at her picture: " + one.Name + " said nothing.");
            }
            catch (SwitchedOff) { Unslot(one); }
            catch (Limited limit) { Rested(one, limit); }
            catch (Exception bad) { Brain.Log("PROBLEM", -1, "A look at her picture: " + one.Name + " " + bad.Message); }
            return null;
        }

        // How a picture is sent; checks swap in a stand-in so nothing goes out.
        internal static readonly Func<string, byte[], string> SeeLive = SeePost;
        internal static Func<string, byte[], string> SeeWith = SeeLive;
        private static string seeing;

        private static string SeePost(string question, byte[] png)
        {
            Engine one = Seer;
            if (seeing == null) seeing = one.Fixed ?? Array.Find(Listed(one) ?? new string[0], model => Regex.IsMatch(model ?? "", @"(?i)qwen2\.5-vl|qwen3-vl|-vl-|vision"));
            if (seeing == null) throw new Exception("lists no model that sees pictures");
            string body = "{\"model\":" + Quoted(seeing) + ",\"max_tokens\":600,\"temperature\":0.4,\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":"
                + Quoted(question) + "},{\"type\":\"image_url\",\"image_url\":{\"url\":\"data:image/png;base64," + Convert.ToBase64String(png) + "\"}}]}]}";
            HttpWebRequest request = NetPolicy.Open(NetPolicy.Models, one.Address + "/v1/chat/completions");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = request.ReadWriteTimeout = 90000;
            request.AllowAutoRedirect = false;
            request.UserAgent = DesktopNeon.Anon.Agent;
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            Paced(one.Address, request, true);
            using (Stream into = request.GetRequestStream()) into.Write(bytes, 0, bytes.Length);
            WebResponse answered;
            try { answered = request.GetResponse(); }
            catch (WebException failed)
            {
                using (WebResponse failedWith = failed.Response)
                {
                    HttpWebResponse said = failedWith as HttpWebResponse;
                    if (said != null && Spent((int)said.StatusCode)) throw new Limited(ResetOf(one, said));
                    if (said != null && Gone((int)said.StatusCode)) seeing = null;
                }
                throw;
            }
            using (WebResponse response = answered)
            using (Stream back = response.GetResponseStream())
            {
                CompletionReply reply = (CompletionReply)new DataContractJsonSerializer(typeof(CompletionReply)).ReadObject(back);
                CompletionChoice first = reply != null && reply.Choices != null && reply.Choices.Length > 0 ? reply.Choices[0] : null;
                return first != null && first.Message != null ? first.Message.Content : null;
            }
        }

        private static string Quoted(string text)
        {
            StringBuilder made = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') made.Append('\\').Append(c);
                else if (c == '\n') made.Append("\\n");
                else if (c < ' ') made.Append(' ');
                else made.Append(c);
            }
            return made.Append('"').ToString();
        }

        // The ask: personality, mood, wanting, the moment and a few of its lines, plus the worn model's background and talk
        // style; never the model's name, which a shown line carries as %herName%.
        internal static string Words(string personality, string mood, int band, string set, string[] lines, int many = 8, WornModel.Sheet who = null)
        {
            StringBuilder words = new StringBuilder();
            words.Append("The character: ").Append(personality).Append(".\n");
            if (who != null && who.Background != null) words.Append("Who they are: ").Append(who.Background).Append('\n');
            if (who != null && who.Talk != null) words.Append("How they talk: ").Append(who.Talk).Append('\n');
            words.Append("Their mood: ").Append(string.IsNullOrEmpty(mood) ? "calm" : mood).Append(".\n");
            words.Append("How much they want the player's attention: ").Append(band * 2).Append(" out of 10.\n\n");
            words.Append("For the situation below, write ").Append(many).Append(" new short lines this character would say, in their own voice coloured by this mood. ");
            words.Append("Keep any word in percent signs, like %petname%, exactly as it is, and use only the ones shown. One or two sentences each, no quotes, no emoji, no stage directions").Append(Brain.SenpaiLive ? ".\n" : ", all of it wholesome.\n");
            // Each line is picked alone, so none may lean on another or run on.
            words.Append("Each line stands alone: never open one with And, Or or But, end it with . ! or ?, and keep a word in percent signs apart from the words around it with a space or a comma.\n");
            // A talk style of their own decides how they speak of themselves; without one, first person.
            words.Append(who != null && who.Talk != null
                ? "%herName% is the character's own name: speak of themselves as their way of talking above does, in first person unless it has them call themselves by name, and never as she or he.\n"
                : "%herName% is the character's own name: use it rarely, only where they would name themselves, and keep every line in first person.\n");
            words.Append("Start every line with one tone cue in square brackets, chosen from: ").Append(CueList).Append(".\n");
            words.Append("\nSituation: ").Append(Expansion.Unmodded(set)).Append('\n');
            // What the moment is, said from her side, so a bare name isn't guessed the wrong way round.
            string meaning = Meaning(set);
            if (meaning != null) words.Append("What it means: ").Append(meaning).Append('\n');
            List<string> shown = Blends.Sample(lines);
            if (who != null) shown = shown.ConvertAll(who.Unnamed);
            if (shown.Count > 0) words.Append("Usually they say: ").Append(string.Join(" | ", shown.ToArray())).Append('\n');
            words.Append("\nReply with only a JSON object and nothing else: the situation's name as the key, and an array of its lines as the value.\n");
            return words.ToString();
        }

        // The cues a grown line may open with: Voice.cs's feelings and tones, the common ones.
        internal const string CueList = "[happy], [sad], [calm], [excited], [curious], [proud], [nervous], [grateful], [worried], [determined], [playful], [teasing], [smug], [flirty], [cheeky], [deadpan], [sleepy], [softly], [sweetly], [warmly], [gently], [laughing], [sighing], [whispering]";

        // A moment's meaning for the grow ask: the plain ones from their heading, the one read the wrong way round said outright.
        internal static string Meaning(string set)
        {
            if (string.Equals(set, "dodging", StringComparison.OrdinalIgnoreCase)) return "she is sulking and pulls away when the player reaches for her; she is the one dodging, not them.";
            string heading = Personalities.SetHeading(set);
            return heading == null ? null : heading.Replace("you", "the player") + ".";
        }

        // D-010: her lines for a reaction, hers and the grown ones together from the start, as a new roll needs growing into.
        // Thin ones ask for more, one ask a minute, the most used pair first; how thin, how many and how often follow Growth.cs.
        private static readonly object gate = new object();
        private static readonly Dictionary<string, int> used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> asked = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Action> waiting = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, double> waitingShare = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static DateTime lastAsk = DateTime.MinValue;
        private static bool asking;

        internal static string[] Grown(string personality, string mood, string set, string[] hers)
        {
            if (hers == null || hers.Length == 0 || string.IsNullOrEmpty(set) || !On()) return hers;
            int band = Expansion.Band(Blends.Percent());
            string model = WornModel.Id;
            string key = Key(personality, mood, band, set, model);
            int times;
            lock (gate)
            {
                used.TryGetValue(key, out times); used[key] = ++times;
                if (model != stockModel) { stockOf.Clear(); stockModel = model; }
                stockOf[set] = hers; lastUse = Now();
            }
            string[] grown = Expansion.Lines(personality, mood, band, set, model);
            if (grown.Length < Growth.Thin(personality, mood)) Start(personality, mood, band, set, hers, model);
            Expansion.TidyWhenDue();
            if (grown.Length == 0) return hers;
            List<string> both = new List<string>(hers);
            foreach (string one in grown) if (!both.Contains(one)) both.Add(one);
            return both.ToArray();
        }

        // Idle top-ups: while she is idle, one ask at most every 10 minutes, mostly for the pairs and moments in use and,
        // slower, for those near them: her drift-joined personalities, the moods hers sours into, the bands either side.
        private static readonly Dictionary<string, string[]> stockOf = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        // Whose lines stockOf holds: none for hers. Another model worn starts it again, so no ask shows one model's lines for another.
        private static string stockModel;

        // A pair and moment's key; another model's carries its id after, so each model's asks are counted apart.
        private static string Key(string personality, string mood, int band, string set, string model)
        {
            return personality + "|" + mood + "|" + band + "|" + set + (string.IsNullOrEmpty(model) ? "" : "|" + model);
        }
        private static DateTime lastUse = DateTime.MinValue, lastIdle = DateTime.MinValue;
        internal static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(10), IdleEvery = TimeSpan.FromMinutes(10);
        // Set by her window: no game, call or job going. Nothing said for 10 minutes is counted here.
        internal static Func<bool> Free = delegate { return false; };
        internal static Func<string, List<string>> Near = Personalities.DriftsInto;
        internal static Func<List<string>> NearMoods = Personalities.SoursInto;

        internal static string IdleTopUp(string personality, string mood)
        {
            if (!On() || !Free() || string.IsNullOrEmpty(personality)) return null;
            lock (gate) if (Now() - lastUse < IdleAfter || Now() - lastIdle < IdleEvery || asking) return null;
            string model = WornModel.Id;
            lock (gate) if (model != stockModel) return null;
            string key = IdlePick(personality, mood, Expansion.Band(Blends.Percent()));
            if (key == null) return null;
            string[] parts = key.Split('|');
            string[] hers;
            lock (gate) { lastIdle = Now(); stockOf.TryGetValue(parts[3], out hers); }
            Start(parts[0], parts[1], int.Parse(parts[2]), parts[3], hers ?? new string[0], model);
            return key;
        }

        // A weighted pick among the thin ones still under their asks: weight is how much it was used, plus one, over the
        // square of one plus how far it is (another personality or mood one each, a band one each step).
        internal static string IdlePick(string personality, string mood, int band)
        {
            List<KeyValuePair<string, int>> people = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(personality, 0) };
            foreach (string one in Near(personality) ?? new List<string>()) if (!people.Exists(p => string.Equals(p.Key, one, StringComparison.OrdinalIgnoreCase))) people.Add(new KeyValuePair<string, int>(one, 1));
            List<KeyValuePair<string, int>> moods = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(mood ?? "", 0) };
            foreach (string one in NearMoods() ?? new List<string>()) if (!moods.Exists(m => string.Equals(m.Key, one, StringComparison.OrdinalIgnoreCase))) moods.Add(new KeyValuePair<string, int>(one, 1));
            List<string> sets;
            string model;
            lock (gate) { sets = new List<string>(stockOf.Keys); model = stockModel; }
            List<KeyValuePair<string, double>> weighed = new List<KeyValuePair<string, double>>();
            double total = 0;
            foreach (KeyValuePair<string, int> who in people)
                foreach (KeyValuePair<string, int> feel in moods)
                    for (int b = 1; b <= 5; b++)
                        foreach (string set in sets)
                        {
                            string key = Key(who.Key, feel.Key, b, set, model);
                            int uses, times;
                            lock (gate) { used.TryGetValue(key, out uses); asked.TryGetValue(key, out times); }
                            if (times >= Growth.Asks(who.Key, feel.Key) || Expansion.Lines(who.Key, feel.Key, b, set, model).Length >= Growth.Thin(who.Key, feel.Key)) continue;
                            int far = who.Value + feel.Value + Math.Abs(b - band);
                            double weight = (1 + uses) / Math.Pow(1 + far, 2);
                            weighed.Add(new KeyValuePair<string, double>(key, weight));
                            total += weight;
                        }
            if (weighed.Count == 0) return null;
            double roll;
            lock (gate) roll = idleDice.NextDouble() * total;
            foreach (KeyValuePair<string, double> one in weighed) { roll -= one.Value; if (roll <= 0) return one.Key; }
            return weighed[weighed.Count - 1].Key;
        }

        internal static Random idleDice = new Random();

        // Another model worn: asks waiting for any other model are let go.
        internal static void WornChanged(string model)
        {
            lock (gate)
                foreach (string key in new List<string>(waiting.Keys))
                {
                    string[] parts = key.Split('|');
                    if (!string.Equals(parts.Length > 4 ? parts[4] : null, model, StringComparison.Ordinal)) { waiting.Remove(key); waitingShare.Remove(key); }
                }
        }

        // An ask for the model worn now; one that is no longer worn when its turn comes is dropped. Files are read on the
        // ask's own thread.
        private static void Start(string personality, string mood, int band, string set, string[] hers, string model)
        {
            if (WornModel.Id != model) return;
            string key = Key(personality, mood, band, set, model);
            double share = Growth.Share(personality, mood);
            int times, most = Growth.Asks(personality, mood), many = Growth.Lines(personality, mood);
            Action ask = delegate
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
#if CHECKS
                        Action before = BeforeAsk;
                        if (before != null) before();
#endif
                        WornModel.Sheet who = WornModel.Now();
                        if (who.Id == model) Grow(personality, mood, band, set, Words(personality, mood, band, set, hers, many, who), model);
                        // Dropped: its model came off before it went, so it is not counted and holds no minute.
                        else lock (gate) { int had; if (asked.TryGetValue(key, out had) && had > 0) asked[key] = had - 1; lastAsk = DateTime.MinValue; }
                    }
                    catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                    finally { lock (gate) asking = false; }
                });
            };
            Action next = null;
            lock (gate)
            {
                asked.TryGetValue(key, out times);
                if (times < most) { waiting[key] = ask; waitingShare[key] = share; }
                if (asking || waiting.Count == 0 || Now() - lastAsk < TimeSpan.FromMinutes(1)) return;
                // The most used pair among those due goes first.
                string first = null;
                foreach (KeyValuePair<string, double> one in waitingShare) if (first == null || one.Value > waitingShare[first]) first = one.Key;
                next = waiting[first];
                waiting.Remove(first);
                waitingShare.Remove(first);
                asked.TryGetValue(first, out times);
                asked[first] = times + 1;
                asking = true;
                lastAsk = Now();
            }
            next();
        }

        // One ask and what it kept, written to her expansionLines. How many lines were new.
        internal static int Grow(string personality, string mood, int band, string set, string words, string model = null)
        {
            string who;
            string reply = Ask(words, out who);
            if (reply == null) return 0;
            string[] lines;
            // A mod's set is asked by its situation alone; the mod's mark stays in the key it is kept under.
            string named = Expansion.Unmodded(set);
            if (!Blends.Kept(reply, new List<string> { named }).TryGetValue(named, out lines) || lines.Length == 0)
            {
                Brain.Log("PROBLEM", -1, "Cognition engine: " + who + " sent no lines that could be kept for " + set + ".");
                return 0;
            }
            return Expansion.Add(personality, mood, band, set, lines, model);
        }

#if CHECKS
        // For a check: no ask counted, waiting or under way, and no stock held; whether one is under way.
        internal static void ForgetAsks()
        {
            lock (gate) { used.Clear(); asked.Clear(); waiting.Clear(); waitingShare.Clear(); stockOf.Clear(); stockModel = null; lastAsk = DateTime.MinValue; }
        }

        internal static bool Asking { get { lock (gate) return asking; } }

        // A check's step run on the ask's thread before it reads the worn model; how many times a key was asked; the last ask.
        internal static Action BeforeAsk;
        internal static volatile bool CheckingModReplies;
        internal static int AskedFor(string personality, string mood, int band, string set, string model) { int times; lock (gate) asked.TryGetValue(Key(personality, mood, band, set, model), out times); return times; }
        internal static DateTime LastAsk { get { lock (gate) return lastAsk; } }

        // With stand-in services, nothing sent: the order, the next on a failure, resting longer each time, her own brain
        // last; what the ask holds; lines kept once, rolled over, read back, and joining hers from the start when on.
        internal static void Check(List<string> checks, string folder)
        {
            Func<Engine, string, string, string> sendWas = Send;
            Func<DateTime> nowWas = Now;
            Func<bool> onWas = On;
            Func<string, string, string> ownWas = OwnBrain;
            Func<string> folderWas = Expansion.Folder;
            DateTime clock = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
            List<string> calls = new List<string>();
            string good = "{\"petted\": [\"Fine, that was nice.\", \"Again, if you must.\", \"Mm. Acceptable work.\"]}";
            try
            {
                Now = delegate { return clock; };
                foreach (Engine one in Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                Send = delegate(Engine one, string system, string asked)
                {
                    calls.Add(one.Name);
                    if (one == Engines[0]) throw new WebException("The remote server returned an error: (429) Too Many Requests.");
                    if (one == Engines[1]) return null;
                    return good;
                };
                OwnBrain = delegate { calls.Add("own"); return good; };
                string who;
                if (Ask("x", out who) != good || who != Engines[2].Name || string.Join(",", calls.ToArray()) != Engines[0].Name + "," + Engines[1].Name + "," + Engines[2].Name)
                    throw new Exception("The services weren't asked in turn, the next on a failure: " + string.Join(",", calls.ToArray()));
                if (Engines[0].WaitUntil != clock.AddMinutes(1) || Engines[1].WaitUntil != clock.AddMinutes(1) || !Status.Contains("RESTING"))
                    throw new Exception("A failed service didn't rest a minute, or the status didn't say so.");
                calls.Clear();
                clock = clock.AddSeconds(30);
                Ask("x", out who);
                if (calls.Count != 1 || calls[0] != Engines[2].Name) throw new Exception("A resting service was asked: " + string.Join(",", calls.ToArray()));
                clock = clock.AddMinutes(1);
                calls.Clear();
                Ask("x", out who);
                if (Engines[0].WaitUntil != clock.AddMinutes(2)) throw new Exception("A service failing again didn't rest longer.");
                Send = delegate(Engine one, string system, string asked) { calls.Add(one.Name); return "I can't help with that."; };
                calls.Clear();
                foreach (Engine one in Engines) { one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                if (Ask("x", out who) != good || who != "her own brain" || calls.Count != 4) throw new Exception("Her own brain wasn't asked last when every service failed.");
                foreach (Engine one in Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                if (Status != "[STATUS:OK]") throw new Exception("The status didn't go back to OK once nothing was resting.");

                // The ask: the names, the band and tokens as tokens; a gated or odd line never goes.
                string words = Words("Sassy", "Playful", 3, "petted", new[] { "Hi, %petname%.", "Thanks, %name%.", "Nice one." });
                if (!words.Contains("Sassy") || !words.Contains("Playful") || !words.Contains("6 out of 10") || !words.Contains("%petname%") || !words.Contains("Situation: petted"))
                    throw new Exception("The ask is missing what it should hold.");
                if (Pick(new[] { "mistral-7b", "nvidia/nemotron-3.5-super-vl:free" }, Seer.Prefer) != "nvidia/nemotron-3.5-super-vl:free" || Pick(new[] { "x/y", "z:free" }, Engines[1].Prefer) != "z:free" || Pick(new string[0], ".") != null)
                    throw new Exception("A service's model wasn't picked from its list as wanted.");
                // A model cut off twice in a row is passed over for the next; with all passed, the list starts again.
                Engine trial = new Engine { Name = "trial", Prefer = "think", Model = "a-think" };
                bool once = Cutoff(trial), twice = Cutoff(trial);
                string after = Pick(new[] { "a-think", "b-think", "plain" }, trial.Prefer, trial.Passed);
                trial.Passed.Add("b-think"); trial.Passed.Add("plain");
                if (once || !twice || trial.Model != null || after != "b-think" || Pick(new[] { "a-think", "b-think", "plain" }, trial.Prefer, trial.Passed) != "a-think" || trial.Passed.Count != 0)
                    throw new Exception("A model cut off twice running wasn't passed over, or the list didn't start again once all were passed.");

                // The files: grown, kept once, read back, rolled over.
                string root = Path.Combine(folder, "expansion-check");
                if (Directory.Exists(root)) Directory.Delete(root, true);
                Expansion.Folder = delegate { return root; };
                if (Expansion.Band(0) != 1 || Expansion.Band(20) != 1 || Expansion.Band(21) != 2 || Expansion.Band(100) != 5) throw new Exception("Wanting isn't in five bands.");
                if (Expansion.Add("Sassy", "Playful", 3, "petted", new[] { "One.", "Two.", "two.", "Three." }) != 3 || Expansion.Add("Sassy", "Playful", 3, "petted", new[] { "One.", "Four." }) != 1)
                    throw new Exception("Grown lines weren't kept once each.");
                string[] back = Expansion.Lines("Sassy", "Playful", 3, "petted");
                if (back.Length != 4 || back[3] != "Four.") throw new Exception("Grown lines didn't read back in their section: " + string.Join("|", back));
                // Cased when kept and when read: a capital on each sentence and on a lone "i", tokens and cues untouched.
                string fixedLine = Expansion.Cased("[sigh] welcome back. i'm here, %name%... i think. is it me i see?");
                if (fixedLine != "[sigh] Welcome back. I'm here, %name%... I think. Is it me I see?") throw new Exception("A grown line wasn't cased: " + fixedLine);
                File.AppendAllText(Path.Combine(root, "Sassy Playful wanting 3.txt"), "well, i'd say so. you did it." + Environment.NewLine);
                string[] cased = Expansion.Lines("Sassy", "Playful", 3, "petted");
                if (Expansion.Add("Sassy", "Playful", 3, "petted", new[] { "hi. i'll stay", "Hi. I'll stay." }) != 1 || Array.IndexOf(Expansion.Lines("Sassy", "Playful", 3, "petted"), "Hi. I'll stay.") < 0 || Array.IndexOf(cased, "Well, I'd say so. You did it.") < 0)
                    throw new Exception("Grown lines weren't cased when kept or read: " + string.Join("|", cased));
                // A grown line that reads broken alone is mended or left out, kept or read: a cut-off row, their name glued on, a
                // question without its mark, a line leaning on one before; the same line under another cue is one line.
                string[,] mended = {
                    { "Hello%petname% though I'm tired", "Hello, %petname%, though I'm tired." }, { "More%petname% please", "More, %petname%, please." },
                    { "Am I being bad again%petname%?", "Am I being bad again, %petname%?" }, { "My heart is racing.%petname%", "My heart is racing, %petname%." },
                    { "Did I make you sad%petname%", "Did I make you sad, %petname%?" }, { "[happy] are we almost there now %petname%", "[happy] Are we almost there now %petname%?" },
                    { "How do I look", "How do I look?" }, { "What more could I want", "What more could I want." },
                    { "m glad you're here... Don't leave, please?", "" }, { "Hands off, I'm already fra{", "" }, { ": [", "" },
                    { "[teasing] But only if you promise to stay.", "" }, { "Or will you just ignore me?", "" }, { "And when you look, will my eyes shine?", "" },
                    { "And so the day began.", "And so the day began." }, { "[excited] And now, the main event!", "[excited] And now, the main event!" },
                    { "So tired... but you're here.", "So tired... but you're here." },
                };
                List<string> unmended = new List<string>();
                for (int i = 0; i < mended.GetLength(0); i++) { string got = Expansion.Reaction(mended[i, 0]); if (got != mended[i, 1]) unmended.Add(mended[i, 0] + " -> " + got); }
                File.WriteAllText(Path.Combine(root, "Sassy Bored wanting 2.txt"), "# Sassy Bored wanting 2\n\n## petted\n\n[deadpan] Same old line.\n[softly] Same old line.\nNew one.\n");
                string[] oneOf = Expansion.Lines("Sassy", "Bored", 2, "petted");
                if (oneOf.Length != 2) unmended.Add("the same line under another cue read twice: " + string.Join(" | ", oneOf));
                if (Expansion.Add("Sassy", "Bored", 2, "petted", new[] { "[happy] Same old line." }) != 0) unmended.Add("the same line under another cue kept again");
                if (words.IndexOf("never open one with And, Or or But", StringComparison.Ordinal) < 0) unmended.Add("the grow ask doesn't ask for lines that stand alone");
                if (unmended.Count > 0) throw new Exception("A grown line that reads broken alone wasn't mended or left out: " + string.Join("; ", unmended.ToArray()));
                string first = Path.Combine(root, "Sassy Playful wanting 3.txt");
                File.AppendAllText(first, new string('x', Expansion.Roll));
                Expansion.Add("Sassy", "Playful", 3, "petted", new[] { "Five." });
                if (!File.Exists(Path.Combine(root, "Sassy Playful wanting 3_1.txt"))) throw new Exception("A full file didn't roll over into _1.");
                // The weekly cleanup: a line both files have stays in the older one only.
                File.AppendAllText(Path.Combine(root, "Sassy Playful wanting 3_1.txt"), "Two." + Environment.NewLine + "Six." + Environment.NewLine);
                if (Expansion.Tidy(root) != 1 || File.ReadAllText(Path.Combine(root, "Sassy Playful wanting 3_1.txt")).Contains("Two.") || !File.ReadAllText(first).Contains("Two.") || !File.Exists(Path.Combine(root, Expansion.StampFile)))
                    throw new Exception("The cleanup didn't keep a repeated line in the oldest file only, or didn't stamp its time.");
                // A retired section moves out once, kept under retired, the rest of its file left as it was; the ask says what a
                // moment means, dodging from her side.
                File.WriteAllText(Path.Combine(root, "Sassy Calm wanting 2.txt"), "# Sassy Calm wanting 2\n\n## petted\n\nStays.\n\n## dodging\n\nYou dodged me.\nCaught you dodging.\n\n## kissed\n\nAlso stays.\n");
                int retired = Expansion.Retire(root), again = Expansion.Retire(root);
                string left = File.ReadAllText(Path.Combine(root, "Sassy Calm wanting 2.txt"));
                string kept = File.Exists(Path.Combine(root, "retired", "dodging.txt")) ? File.ReadAllText(Path.Combine(root, "retired", "dodging.txt")) : "";
                if (retired != 2 || again != 0 || left.Contains("dodging") || !left.Contains("Stays.") || !left.Contains("Also stays.") || !kept.Contains("You dodged me.") || !kept.Contains("Sassy Calm wanting 2.txt"))
                    throw new Exception("The dodging section wasn't retired once and kept: moved " + retired + " then " + again + ", left \"" + left + "\", kept \"" + kept + "\"");
                File.Delete(Path.Combine(root, "Sassy Calm wanting 2.txt"));
                string meant = Words("Sassy", "Calm", 2, "dodging", new[] { "Not now." });
                if (meant.IndexOf("she is the one dodging", StringComparison.Ordinal) < 0 || Words("Sassy", "Calm", 2, "petted", new[] { "Hi." }).IndexOf("What it means: When the player pet her.", StringComparison.Ordinal) < 0)
                    throw new Exception("The grow ask didn't say what its moment means: " + meant);
                string modAsk = Words("Sassy", "Calm", 2, Expansion.ModSet("When she offers to help", "neoni"), new[] { "I can help." });
                if (modAsk.IndexOf("Situation: When she offers to help\n", StringComparison.Ordinal) < 0 || modAsk.IndexOf("(mod ", StringComparison.Ordinal) >= 0)
                    throw new Exception("A mod's grow ask showed its mark: " + modAsk);

                // Hers first; with the switch off nothing joins.
                On = delegate { return false; };
                string[] hers = { "Mine one.", "Mine two." };
                for (int i = 0; i < 4; i++) if (Grown("Sassy", "Playful", "petted", hers).Length != 2) throw new Exception("Grown lines joined with the switch off.");
                On = delegate { return true; };
                lock (gate) { used.Clear(); asked.Clear(); waiting.Clear(); waitingShare.Clear(); }
                Func<KeyValuePair<int, int>> feelingWas = Blends.Feeling;
                try
                {
                    Blends.Feeling = delegate { return new KeyValuePair<int, int>(5, 0); };
                    int band = Expansion.Band(Blends.Percent());
                    Expansion.Add("Sassy", "Focused", band, "petted", new[] { "Grown one.", "Grown two.", "Grown three." });
                    if (Grown("Sassy", "Focused", "petted", hers).Length != 5) throw new Exception("Grown lines didn't join hers from the start.");
                }
                finally { Blends.Feeling = feelingWas; }
                checks.Add("PASS Cognition engine with stand-in services: asked in turn, the next on a refusal, a drop or a limit, a failed one resting 1 then 2 minutes and the status saying so, her own brain last; the ask holds only the names, the band and her tokens; grown lines kept once, read back, a line broken alone mended or left out (a cut-off row, a name glued on, a question without its mark, one leaning on a line before, the same line under another cue), rolled into _1 at the size, repeats cleaned out of the newer file, and joining hers from the start with the switch on; a retired section (dodging, written the wrong way round) moved into retired once; the ask says what its moment means");
                // The weekly meme search: one ask a week, its lines filtered, joining her funny lines after hers have gone round.
                Send = delegate(Engine one, string system, string asked) { return "{\"funny\": [\"Touch grass, choom.\", \"see https://x.com/meme\", \"ok\", \"Skill issue, honestly.\"]}"; };
                foreach (Engine one in Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                On = delegate { return true; };
                Func<DateTime> memeClockWas = Expansion.Clock;
                try
                {
                    Expansion.Clock = delegate { return clock; };
                    bool dueFirst = Memes.Due();
                    int memesKept = Memes.Ask();
                    bool dueAfter = Memes.Due();
                    string[] memes = Expansion.LinesNamed(Memes.Name, Memes.Section);
                    Memes.Forget();
                    int early = 0, later = 0;
                    for (int i = 0; i < 3; i++) if (Memes.Next(3) != null) early++;
                    for (int i = 0; i < 60; i++) if (Memes.Next(3) != null) later++;
                    clock = clock.AddDays(8);
                    bool dueWeek = Memes.Due();
                    if (!dueFirst || memesKept != 2 || dueAfter || !dueWeek || memes.Length != 2 || Array.Exists(memes, one => one.Contains("http") || one == "ok") || early != 0 || later == 0)
                        throw new Exception("The weekly meme search went wrong: due " + dueFirst + "/" + dueAfter + "/" + dueWeek + ", kept " + memesKept + " (" + string.Join(" | ", memes) + "), said before hers went round " + early + ", after " + later);
                }
                finally { Expansion.Clock = memeClockWas; Memes.Forget(); }
                // Idle top-ups: mostly what is in use, slower near it, far ones still now and then.
                Func<string, List<string>> nearWas = Near;
                Func<List<string>> nearMoodsWas = NearMoods;
                Random idleDiceWas = idleDice;
                try
                {
                    Near = delegate { return new List<string> { "Bratty" }; };
                    NearMoods = delegate { return new List<string> { "Grumpy" }; };
                    idleDice = new Random(7);
                    lock (gate) { used.Clear(); asked.Clear(); stockOf.Clear(); stockOf["idle one"] = hers; stockOf["idle two"] = hers; used["Sassy|Playful|3|idle one"] = 20; }
                    Dictionary<string, int> picks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < 4000; i++)
                    {
                        string key = IdlePick("Sassy", "Playful", 3);
                        int had;
                        picks.TryGetValue(key ?? "", out had);
                        picks[key ?? ""] = had + 1;
                    }
                    Func<string, int> got = delegate(string key) { int n; return picks.TryGetValue(key, out n) ? n : 0; };
                    int inUse = got("Sassy|Playful|3|idle one"), unused = got("Sassy|Playful|3|idle two"), band = got("Sassy|Playful|4|idle one"), nearOne = got("Bratty|Playful|3|idle one"), far = got("Bratty|Grumpy|5|idle two");
                    if (!(inUse > band && band > far && inUse > nearOne && nearOne > far && inUse > unused && far > 0))
                        throw new Exception("Idle top-ups didn't follow use, then nearness: in use " + inUse + ", unused moment " + unused + ", next band " + band + ", near personality " + nearOne + ", far " + far);
                    checks.Add("PASS idle top-ups pick mostly what is in use (" + inUse + " of 4000), less for the next band (" + band + ") and a near personality (" + nearOne + "), and a far one still now and then (" + far + ")");
                }
                finally { Near = nearWas; NearMoods = nearMoodsWas; idleDice = idleDiceWas; lock (gate) stockOf.Clear(); }
                checks.Add("PASS the weekly meme search: asked once a week through the same services, a link or a too-short line left out, kept in expansionLines' memes.txt, and said among her funny lines only once hers have gone round");
            }
            finally
            {
                Send = sendWas; Now = nowWas; On = onWas; OwnBrain = ownWas; Expansion.Folder = folderWas;
                foreach (Engine one in Engines) { one.Fails = 0; one.WaitUntil = DateTime.MinValue; one.Sent.Clear(); }
                lock (gate) { used.Clear(); asked.Clear(); waiting.Clear(); waitingShare.Clear(); }
            }
        }
#endif
    }

    // The worn model for the grow ask: its id (none for hers) and two sections, who it is and how it talks, from its kept
    // personality copy, else its pack's. Never its name: a section naming it or gated is left out.
    internal static class WornModel
    {
        internal const string BackgroundHeading = "Model background", TalkHeading = "Talk style";
        internal const string LaidFile = "model-sections.txt";
        private static readonly string[] SourceKeys = { "name", "id", "author", "credit", "credits", "source", "origin", "franchise", "artist", "by" };
        // Short words a name is split on that are never guarded alone.
        private static readonly string[] Small = { "of", "the", "and", "an", "in", "on", "at", "to", "de", "la", "le", "el", "von", "van", "da", "di", "du", "no" };

        internal sealed class Sheet
        {
            internal string Id, Background, Talk;
            internal string[] Guard = new string[0];

            private static string Whole(string word) { return @"(?i)(?<![\w])" + Regex.Escape(word) + @"(?![\w])"; }

            // True when the text holds any guarded word, whole, any case.
            internal bool Names(string text)
            {
                if (string.IsNullOrEmpty(text)) return false;
                foreach (string word in Guard) if (Regex.IsMatch(text, Whole(word))) return true;
                return false;
            }

            // A shown line with each guarded word as %herName%; in its opening cue a word that is itself a cue word stays.
            internal string Unnamed(string line)
            {
                string said = line ?? "";
                Match cue = Regex.Match(said, @"^\s*\[[^\]]*\]");
                string head = cue.Success ? cue.Value : "", rest = said.Substring(head.Length);
                foreach (string word in Guard)
                {
                    if (!IsCueWord(word)) head = Regex.Replace(head, Whole(word), "%herName%");
                    rest = Regex.Replace(rest, Whole(word), "%herName%");
                }
                return head + rest;
            }

            private static bool IsCueWord(string word)
            {
                Match known = Voice.Cue.Match("[" + word + "]");
                return known.Success && known.Index == 0 && known.Length == word.Length + 2;
            }
        }

        private static readonly object gate = new object();
        private static string id, pack, kept;
        private static string readKey;
        private static Sheet read;

        internal static string Id { get { lock (gate) return id; } }

        // Set as a model is worn, with no disk read: the pack folder, the personality file used, and whether it is hers.
        // Another pack's missing sections are laid into its kept copy once, on a pool thread.
        internal static void Wear(string packFolder, string keptFile, bool isHers)
        {
            string model = isHers || string.IsNullOrEmpty(packFolder) ? null : Regex.Replace(FolderName(packFolder).ToLowerInvariant(), @"[^\w\-]", "");
            if (model != null && model.Length == 0) model = null;
            lock (gate)
            {
                id = string.IsNullOrEmpty(model) ? null : model;
                pack = packFolder;
                kept = keptFile;
                readKey = null;
            }
            Keyless.WornChanged(model);
            if (!isHers && !string.IsNullOrEmpty(packFolder) && !string.IsNullOrEmpty(keptFile))
                ThreadPool.QueueUserWorkItem(delegate { LayIn(keptFile, Path.Combine(packFolder, Brain.PersonalityName)); });
        }

        internal static string FolderName(string folder)
        {
            string name = Path.GetFileName((folder ?? "").TrimEnd('\\', '/'));
            return name.EndsWith("-skin", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - "-skin".Length) : name;
        }

        // A section the pack has and its kept copy lacks is added to the copy once: a heading listed in model-sections.txt
        // beside it is never added again, so one they took out stays out.
        internal static void LayIn(string keptFile, string stockFile)
        {
            try
            {
                if (!File.Exists(keptFile) || !File.Exists(stockFile)) return;
                string stock = File.ReadAllText(stockFile), copy = DesktopNeon.Notes.ReadAll(keptFile);
                string marker = Path.Combine(Path.GetDirectoryName(keptFile), LaidFile);
                List<string> laid = File.Exists(marker) ? new List<string>(File.ReadAllLines(marker)) : new List<string>();
                string newline = copy.Contains("\r\n") ? "\r\n" : "\n";
                StringBuilder added = new StringBuilder();
                foreach (string heading in new[] { BackgroundHeading, TalkHeading })
                {
                    bool found;
                    string block = Block(stock, heading);
                    if (block == null || laid.Contains(heading)) continue;
                    Section(copy, heading, out found);
                    laid.Add(heading);
                    if (!found) added.Append(newline).Append("## ").Append(heading).Append(newline).Append(newline).Append(block.Replace("\n", newline)).Append(newline);
                }
                if (added.Length > 0) DesktopNeon.Notes.Put(keptFile, copy.TrimEnd('\r', '\n') + newline + added.ToString());
                File.WriteAllLines(marker, laid.ToArray());
            }
            catch (IOException caughtOne) { Brain.Caught(caughtOne); }
            catch (UnauthorizedAccessException caughtOne) { Brain.Caught(caughtOne); }
        }

        // The worn model now, read again when a file it comes from or her name changes. Called on the ask's thread.
        internal static Sheet Now()
        {
            string whose, folder, copy;
            lock (gate) { whose = id; folder = pack; copy = kept; }
            string stockFile = folder == null ? null : Path.Combine(folder, Brain.PersonalityName), skin = folder == null ? null : Path.Combine(folder, "skin.json");
            string marker = string.IsNullOrEmpty(copy) ? null : Path.Combine(Path.GetDirectoryName(copy), LaidFile);
            string key = (whose ?? "") + "|" + Stamps.Of(copy) + "|" + Stamps.Of(stockFile) + "|" + Stamps.Of(skin) + "|" + Stamps.Of(marker) + "|" + string.Join(",", Brain.CalledBy);
            lock (gate) if (key == readKey && read != null && read.Id == whose) return read;
            string copyText = Read(copy), stockText = Read(stockFile), laidText = whose == null ? null : Read(marker);
            List<string> laid = new List<string>((laidText ?? "").Replace("\r", "").Split('\n'));
            Sheet sheet = new Sheet { Id = whose, Guard = GuardOf(folder, whose, Read(skin), copyText, stockText) };
            sheet.Background = Pick(sheet, BackgroundHeading, copyText, stockText, laid);
            sheet.Talk = Pick(sheet, TalkHeading, copyText, stockText, laid);
            lock (gate) if (id == whose) { read = sheet; readKey = key; }
            return sheet;
        }

        private static string Read(string path)
        {
            try { return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : File.ReadAllText(path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // The kept copy's section when it has the heading, else the pack's unless one laid in was taken out; left out,
        // logged by pack id, when it names the model or holds a gated word.
        private static string Pick(Sheet sheet, string heading, string copyText, string stockText, List<string> laid)
        {
            bool found;
            string text = Section(copyText, heading, out found);
            if (!found && laid.Contains(heading)) return null;
            if (!found) text = Section(stockText, heading, out found);
            if (text == null) return null;
            Func<string, bool> gated = Blends.Gated;
            bool named = sheet.Names(text), held = gated != null && gated(text);
            if (!named && !held) return text;
            Brain.Log("PROBLEM", -1, "Cognition engine: model " + (sheet.Id ?? "her own") + "'s " + heading + (named ? " names it" : " has a gated word") + ", so it is left out of the grow ask.");
            return null;
        }

        // The guarded words: the id, folder, name and heard as whole and by their parts, skin.json's root source fields
        // whole, and her name now; two letters or more, a stop word never alone as a part.
        private static string[] GuardOf(string folder, string model, string skinJson, string copyText, string stockText)
        {
            List<string> words = new List<string>();
            Action<string, bool> add = delegate(string one, bool part)
            {
                one = (one ?? "").Trim();
                if (one.Length < 2 || !Regex.IsMatch(one, @"\p{L}") || (part && Array.IndexOf(Small, one.ToLowerInvariant()) >= 0)) return;
                if (!words.Exists(w => string.Equals(w, one, StringComparison.OrdinalIgnoreCase))) words.Add(one);
            };
            Action<string> parts = delegate(string one)
            {
                add(one, false);
                foreach (string piece in Regex.Split(one ?? "", @"[-_ .,']+")) add(piece, true);
            };
            Action<string, string> field = delegate(string name, string value)
            {
                name = name.ToLowerInvariant();
                if (Array.IndexOf(SourceKeys, name) < 0) return;
                if (name == "name" || name == "id") parts(value); else add(value, false);
            };
            parts(model);
            if (!string.IsNullOrEmpty(folder)) parts(FolderName(folder));
            if (!string.IsNullOrEmpty(skinJson))
            {
                Dictionary<string, object> root = null;
                try { root = HuskJson.Read(skinJson) as Dictionary<string, object>; }
                catch (Exception) { root = null; }
                if (root != null)
                    foreach (KeyValuePair<string, object> one in root)
                    {
                        if (one.Value is string) field(one.Key, (string)one.Value);
                        List<object> many = one.Value as List<object>;
                        if (many != null) foreach (object each in many) if (each is string) field(one.Key, (string)each);
                    }
                else
                {
                    // Not strict JSON: the same root fields read loosely, strings and lists of strings, nothing nested.
                    Brain.Log("PROBLEM", -1, "Cognition engine: model " + (model ?? "her own") + "'s skin.json isn't strict JSON, so its names are read loosely.");
                    LooseRoot(skinJson, field);
                }
            }
            foreach (string text in new[] { copyText, stockText })
            {
                string name;
                string[] heard;
                Brain.Named(text, out name, out heard);
                parts(name);
                foreach (string one in heard) parts(one);
            }
            foreach (string one in Brain.CalledBy) parts(one);
            return words.ToArray();
        }

        // A JSON object's root string fields and string lists, read past trailing commas, comments and bad escapes; never throws.
        internal static void LooseRoot(string json, Action<string, string> field)
        {
            int depth = 0, at = 0;
            string key = null, list = null;
            bool value = false;
            while (at < json.Length)
            {
                char c = json[at];
                if (c == '/' && at + 1 < json.Length && json[at + 1] == '/') { int end = json.IndexOf('\n', at); at = end < 0 ? json.Length : end; continue; }
                if (c == '/' && at + 1 < json.Length && json[at + 1] == '*') { int end = json.IndexOf("*/", at + 2, StringComparison.Ordinal); at = end < 0 ? json.Length : end + 2; continue; }
                if (c == '"')
                {
                    string text = JsonString(json, ref at);
                    if (depth == 2 && list != null) field(list, text);
                    else if (depth == 1 && value) { field(key, text); value = false; }
                    else if (depth == 1)
                    {
                        int next = at;
                        while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                        if (next < json.Length && json[next] == ':') { key = text; value = true; at = next + 1; }
                    }
                    continue;
                }
                if (c == '{' || c == '[')
                {
                    depth++;
                    if (c == '[' && depth == 2 && value) list = key;
                    value = false;
                }
                else if (c == '}' || c == ']') { if (depth == 2) list = null; depth--; }
                else if (c == ',' && depth == 1) value = false;
                at++;
            }
        }

        // A quoted JSON string from at (on its opening quote) to past its close; an escape it doesn't know is kept as written.
        private static string JsonString(string json, ref int at)
        {
            StringBuilder text = new StringBuilder();
            at++;
            while (at < json.Length && json[at] != '"')
            {
                char c = json[at++];
                if (c != '\\' || at >= json.Length) { text.Append(c); continue; }
                char e = json[at++];
                int code;
                if (e == 'u' && at + 4 <= json.Length && int.TryParse(json.Substring(at, 4), System.Globalization.NumberStyles.HexNumber, null, out code)) { text.Append((char)code); at += 4; }
                else if (e == 'n') text.Append('\n');
                else if (e == 't') text.Append('\t');
                else if (e == 'r') text.Append('\r');
                else if (e == 'b') text.Append('\b');
                else if (e == 'f') text.Append('\f');
                else if (e == '"' || e == '\\' || e == '/') text.Append(e);
                else text.Append('\\').Append(e);
            }
            at++;
            return text.ToString();
        }

        // A section's raw lines, notes and all, blank lines at either end trimmed; null when it is missing or empty.
        private static string Block(string text, string heading)
        {
            if (string.IsNullOrEmpty(text)) return null;
            List<string> rows = new List<string>();
            bool under = false;
            foreach (string raw in text.TrimStart((char)0xFEFF).Replace("\r\n", "\n").Split('\n'))
            {
                if (raw.Trim().StartsWith("## ", StringComparison.Ordinal)) { if (under) break; under = string.Equals(raw.Trim().Substring(3).Trim(), heading, StringComparison.OrdinalIgnoreCase); continue; }
                if (under) rows.Add(raw.TrimEnd());
            }
            string block = string.Join("\n", rows.ToArray()).Trim('\n');
            return block.Trim().Length == 0 ? null : block;
        }

        // A section's words as one line, notes taken out: found says the heading is there, null when it has no words.
        internal static string Section(string text, string heading, out bool found)
        {
            found = false;
            if (string.IsNullOrEmpty(text)) return null;
            text = Regex.Replace(text.TrimStart((char)0xFEFF).Replace("\r\n", "\n"), "<!--.*?(-->|$)", "", RegexOptions.Singleline);
            List<string> kept = new List<string>();
            bool under = false;
            foreach (string raw in text.Split('\n'))
            {
                string row = raw.Trim();
                if (row.StartsWith("## ", StringComparison.Ordinal))
                {
                    under = string.Equals(row.Substring(3).Trim(), heading, StringComparison.OrdinalIgnoreCase);
                    found |= under;
                    continue;
                }
                // A kept copy's reset line sits under its first heading; it is for them, not the ask.
                bool reset = Regex.IsMatch(row, "(?i)^" + Regex.Escape(DesktopNeon.Notes.ResetKey) + "[ \\t]*:");
                if (under && row.Length > 0 && !reset && !row.StartsWith(">", StringComparison.Ordinal)) kept.Add(row);
            }
            string joined = string.Join(" ", kept.ToArray()).Trim();
            return joined.Length == 0 ? null : joined;
        }
    }

    // Lines that grow by themselves (expansionLines): .txt files per personality, mood and wanting band, a "## section" per
    // moment, in the side's own folder. A file rolls into "_1", "_2" at about 100 KB; a read rolls a file and falls back
    // when its section is thin.
    internal static class Expansion
    {
        internal const string FolderName = "expansionLines";
        internal const int Roll = 100 * 1024, Thin = 3;
        // The side's folder for them. Set by her window; checks swap it.
        internal static Func<string> Folder;
        private static readonly Random dice = new Random();
        private static readonly object gate = new object();

        // Wanting in five bands of two points; nought goes with the lowest.
        internal static int Band(int percent) { return Math.Max(1, Math.Min(5, (int)Math.Ceiling(Math.Max(0, Math.Min(100, percent)) / 20.0))); }

        // Another model's lines are its own pile: "<personality> model-<id> <mood> wanting <n>". Hers keep their old names.
        private static string Stem(string personality, string mood, int band, string model = null)
        {
            Func<string> folder = Folder;
            string root = folder == null ? null : folder();
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(personality)) return null;
            string whose = string.IsNullOrEmpty(model) ? "" : " model-" + model;
            string name = Regex.Replace(personality + whose + " " + (string.IsNullOrEmpty(mood) ? "calm" : mood) + " wanting " + band, @"[^\w\- ]", "");
            return Path.Combine(root, name);
        }

        // The combination's files, oldest first.
        private static List<string> Files(string stem)
        {
            List<string> found = new List<string>();
            if (stem == null) return found;
            if (File.Exists(stem + ".txt")) found.Add(stem + ".txt");
            for (int n = 1; File.Exists(stem + "_" + n + ".txt"); n++) found.Add(stem + "_" + n + ".txt");
            return found;
        }

        // A reaction is picked on its own. Named files also hold facts, memes
        // and other non-sentence text, so retain their existing casing rules.
        internal static string Reaction(string raw)
        {
            string line = (raw ?? "").Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == '>') return "";
            // A cut-off row: a word missing its start ("m glad"), or a brace or bracket left open.
            if (Regex.IsMatch(Regex.Replace(line, @"^(?:\[[^\]]+\]\s*)+", ""), @"^(?:m|s|t|d|ll|re|ve)\s") || line.IndexOfAny(new[] { '{', '}' }) >= 0 || Regex.IsMatch(line, @"[\[(]\s*$")) return "";
            // Their name glued on: moved inside the end mark it followed, set apart by commas from a word it touched.
            line = Regex.Replace(line, @"([.!?…]+)(" + Called + @")\s*$", ", $2$1");
            line = Regex.Replace(line, @"(?<=[\p{L}\p{N}])(" + Called + @")(?=\s+[\p{L}])", ", $1,");
            line = Regex.Replace(line, @"(?<=[\p{L}\p{N}])(" + Called + ")", ", $1");
            line = Regex.Replace(line, "(" + Called + @")(?=[\p{L}\p{N}])", "$1, ");
            if (line.IndexOf('*') >= 0)
            {
                line = Regex.Replace(line, @"\*{1,2}([^*\r\n]{1,80})\*{1,2}", delegate(Match mark)
                {
                    string word = mark.Groups[1].Value.Trim();
                    return word.IndexOf(' ') >= 0 || Brain.ActedWord(word) ? " " : word;
                });
                line = Regex.Replace(line.Replace("*", ""), @"\s+", " ").Trim();
                line = Regex.Replace(line, @" +([,.!?])", "$1");
            }
            line = Cased(line);
            string words = Regex.Replace(line, @"^(?:\[[^\]]+\]\s*)+", "");
            if (!Regex.IsMatch(words, @"[\p{L}\p{N}]") || SheOfHerself(line)) return "";
            // A line leaning on one before it ("But only if...", "Or will you...") goes, questions too; story and stock
            // openings stand alone ("And so the day began.", "And now, the main event!"), as does a "Mostly" that isn't a tail.
            if (Regex.IsMatch(words, @"^(?:Or|But)\b|^And\b(?!\s+(?:so|lo|now|here|we're|for my next|the crowd)\b)|^Mostly\s+[\p{L}]+ing[.!…]*$", RegexOptions.IgnoreCase)) return "";
            int end = line.TrimEnd('"', '\u201d', '\u2019', '\'', ')').Length;
            if (end == 0) return "";
            char last = line[end - 1];
            if (last == ',' || last == ';' || last == ':') return "";
            if (char.IsLetterOrDigit(last) || last == '%') line = line.Insert(end, Asked(line.Substring(0, end)) ? "?" : ".");
            return line;
        }

        // The words they're called by, which a grown line sometimes glued to the word before or after it.
        private const string Called = "%(?:petname|userPetName|mate|name)%";

        // Whether a line's last sentence asks: a helper verb before who it asks about, or a question word and then one.
        private static bool Asked(string line)
        {
            string[] said = Regex.Split(line, @"(?<=[.!?…])\s+");
            string last = Regex.Replace(said[said.Length - 1], @"^(?:\[[^\]]+\]\s*)+", "");
            return Regex.IsMatch(last, @"^(?:(?:do|does|did|is|are|am|was|were|can|could|will|would|should|shall|have|has|may|might|don't|doesn't|didn't|isn't|aren't|won't|can't)\s+(?:I|you|we|they|he|she|it|this|that|there|my|your)\b|(?:who|what|where|when|why|how|which)\s+(?:do|does|did|is|are|am|was|were|can|could|will|would|should|have|has)\b)", RegexOptions.IgnoreCase);
        }

        // A reaction's words without its cues, so the same line under another cue counts as a repeat.
        private static string Said(string line) { return Regex.Replace(Regex.Replace(Regex.Replace(line ?? "", @"\[[^\]]*\]", " "), @"[^\p{L}\p{N} ]", ""), @"\s+", " ").Trim().ToLowerInvariant(); }

        private static string[] Section(string text, string section, bool reactions)
        {
            List<string> lines = new List<string>();
            HashSet<string> seen = reactions ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : null;
            bool under = false;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string row = raw.Trim();
                if (row.StartsWith("## ", StringComparison.Ordinal)) { under = string.Equals(row.Substring(3).Trim(), section, StringComparison.OrdinalIgnoreCase); continue; }
                if (!under || row.Length == 0 || row[0] == '>' || row[0] == '#') continue;
                if (!reactions) { if (!SheOfHerself(row)) lines.Add(Cased(row)); continue; }
                string one = Reaction(row);
                if (one.Length > 0 && seen.Add(Said(one))) lines.Add(one);
            }
            return lines.ToArray();
        }

        // A grown line reads as sentences: a capital starts each one, and a lone "i" is "I". %tokens% and [cues]
        // stay as written; after "..." the sentence goes on.
        private static readonly Regex LoneI = new Regex(@"(?<![\w'\u2019%])i(?=(?:['\u2019](?:m|ll|ve|d))?(?![\w'\u2019]))");
        internal static string Cased(string line)
        {
            if (string.IsNullOrEmpty(line)) return line ?? "";
            line = LoneI.Replace(line, "I");
            StringBuilder cased = new StringBuilder(line.Length);
            bool start = true;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                int shut = c == '%' ? line.IndexOf('%', i + 1) : c == '[' ? line.IndexOf(']', i + 1) : -1;
                if (shut > i + 1 && (c == '[' || Regex.IsMatch(line.Substring(i + 1, shut - i - 1), @"^\w+$")))
                { cased.Append(line, i, shut - i + 1); if (c == '%') start = false; i = shut; continue; }
                if (char.IsLetterOrDigit(c)) { cased.Append(start ? char.ToUpperInvariant(c) : c); start = false; continue; }
                cased.Append(c);
                if ((c == '.' || c == '!' || c == '?') && i + 1 < line.Length && char.IsWhiteSpace(line[i + 1]) && !(c == '.' && i >= 2 && line[i - 1] == '.' && line[i - 2] == '.')) start = true;
            }
            return cased.ToString();
        }

        // A mod's set: its situation marked with the mod's id, so no mod's set is one of hers or another mod's.
        internal static string ModSet(string situation, string mod) { return situation.Trim() + " (mod " + (mod ?? "").Trim() + ")"; }

        // A set's situation without a mod's mark, as a grow ask shows it.
        internal static string Unmodded(string set) { return Regex.Replace(set ?? "", @"\s*\(mod [^)]*\)$", ""); }

        // A line that names her and then calls her "she": her name is hers to use for herself, "she" never is. Kept out when
        // grown and when read.
        internal static bool SheOfHerself(string line) { return line.IndexOf("%herName%", StringComparison.Ordinal) >= 0 && SheOpens.IsMatch(line); }

        private static readonly Regex SheOpens = new Regex(@"(^|[.!?…]\s+|\]\s*)(She|Her)\b");

        // A file of its own in the folder, by name: memes.txt and its overflow.
        private static string Named(string name)
        {
            Func<string> folder = Folder;
            string root = folder == null ? null : folder();
            return string.IsNullOrEmpty(root) ? null : Path.Combine(root, name);
        }

        internal static string[] Lines(string personality, string mood, int band, string section, string model = null) { return LinesAt(Stem(personality, mood, band, model), section, true); }

        internal static string[] LinesNamed(string name, string section) { return LinesAt(Named(name), section); }

        // A named file put aside (renamed .set-aside, kept, no longer read); how many files.
        internal static int SetAsideNamed(string name)
        {
            string stem = Named(name);
            if (stem == null) return 0;
            int moved = 0;
            foreach (string file in Files(stem))
            {
                try { File.Move(file, file + ".set-aside"); moved++; }
                catch (IOException caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                catch (UnauthorizedAccessException caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
            }
            return moved;
        }

        private static string[] LinesAt(string stem, string section, bool reactions = false)
        {
            try
            {
                List<string> files = Files(stem);
                if (files.Count == 0) return new string[0];
                int first;
                lock (gate) first = dice.Next(files.Count);
                string[] best = new string[0];
                for (int i = 0; i < files.Count; i++)
                {
                    string[] lines = Section(File.ReadAllText(files[i == 0 ? first : (i <= first ? i - 1 : i)], Encoding.UTF8), section, reactions);
                    if (lines.Length >= Thin) return lines;
                    if (lines.Length > best.Length) best = lines;
                }
                return best;
            }
            catch (Exception caughtOne) { Brain.Caught(caughtOne); return new string[0]; }
        }

        // The weekly duplicate cleanup: a line stays in the oldest of a combination's files and leaves the newer ones, so
        // the one filling up stays small. Runs when grown lines are next used a week after cleaned.txt's time.
        internal const string StampFile = "cleaned.txt";
        internal static Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        private static bool tidying;

        internal static void TidyWhenDue()
        {
            Func<string> folder = Folder;
            string root = folder == null ? null : folder();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            try { Retire(root); }
            catch (IOException error) { Brain.Log("conversations", -1, "expansionLines: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("conversations", -1, "expansionLines: " + error.Message); }
            lock (gate) { if (tidying) return; tidying = true; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { if (Due(root)) Tidy(root); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                finally { lock (gate) tidying = false; }
            });
        }

        private static bool Due(string root)
        {
            long last;
            string stamp = Path.Combine(root, StampFile);
            long now = (long)(Clock() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            return !File.Exists(stamp) || !long.TryParse(File.ReadAllText(stamp).Trim(), out last) || now - last >= 7 * 24 * 3600;
        }

        // Sections grown before their meaning was asked with them, once: the dodging lines were written as if the player
        // dodged her. Moved into retired\<section>.txt with the file each came from, never deleted.
        internal static readonly string[] Retired = { "dodging" };
        internal const string RetiredMark = "retired.txt";

        internal static int Retire(string root)
        {
            string mark = Path.Combine(root, RetiredMark);
            List<string> done = File.Exists(mark) ? new List<string>(File.ReadAllLines(mark)) : new List<string>();
            int moved = 0;
            lock (gate)
                foreach (string section in Retired)
                {
                    if (done.Contains(section)) continue;
                    StringBuilder kept = new StringBuilder();
                    foreach (string file in Directory.GetFiles(root, "*.txt"))
                    {
                        string name = Path.GetFileName(file);
                        if (string.Equals(name, StampFile, StringComparison.OrdinalIgnoreCase) || string.Equals(name, RetiredMark, StringComparison.OrdinalIgnoreCase)) continue;
                        List<string> rows = new List<string>(File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n").Split('\n'));
                        int at = rows.FindIndex(row => string.Equals(row.Trim(), "## " + section, StringComparison.OrdinalIgnoreCase));
                        if (at < 0) continue;
                        int end = at + 1;
                        while (end < rows.Count && !rows[end].TrimStart().StartsWith("## ", StringComparison.Ordinal)) end++;
                        kept.Append("# from ").Append(name).Append(Environment.NewLine);
                        for (int i = at + 1; i < end; i++) if (rows[i].Trim().Length > 0) { kept.Append(rows[i].Trim()).Append(Environment.NewLine); moved++; }
                        rows.RemoveRange(at, end - at);
                        File.WriteAllText(file, string.Join(Environment.NewLine, rows.ToArray()).TrimEnd() + Environment.NewLine, new UTF8Encoding(false));
                    }
                    if (kept.Length > 0)
                    {
                        Directory.CreateDirectory(Path.Combine(root, "retired"));
                        File.AppendAllText(Path.Combine(root, "retired", section + ".txt"), kept.ToString(), new UTF8Encoding(false));
                    }
                    done.Add(section);
                    File.WriteAllLines(mark, done.ToArray());
                }
            if (moved > 0) Brain.Log("conversations", -1, "expansionLines: " + moved + " grown lines from retired sections moved into retired");
            return moved;
        }

        internal static int Tidy(string root)
        {
            int gone = 0;
            lock (gate)
            {
                Dictionary<string, SortedDictionary<int, string>> groups = new Dictionary<string, SortedDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (string file in Directory.GetFiles(root, "*.txt"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.Equals(Path.GetFileName(file), StampFile, StringComparison.OrdinalIgnoreCase)) continue;
                    Match rolled = Regex.Match(name, @"^(.*)_(\d+)$");
                    string stem = rolled.Success ? rolled.Groups[1].Value : name;
                    if (!groups.ContainsKey(stem)) groups[stem] = new SortedDictionary<int, string>();
                    groups[stem][rolled.Success ? int.Parse(rolled.Groups[2].Value) : 0] = file;
                }
                foreach (SortedDictionary<int, string> files in groups.Values)
                {
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files.Values)
                    {
                        List<string> rows = new List<string>(File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n").Split('\n'));
                        int before = rows.Count;
                        rows.RemoveAll(row =>
                        {
                            string one = row.Trim();
                            if (one.Length == 0 || one.StartsWith("#", StringComparison.Ordinal) || one.StartsWith(">", StringComparison.Ordinal)) return false;
                            return !seen.Add(one);
                        });
                        if (rows.Count == before) continue;
                        gone += before - rows.Count;
                        File.WriteAllText(file, string.Join(Environment.NewLine, rows.ToArray()), new UTF8Encoding(false));
                    }
                }
                File.WriteAllText(Path.Combine(root, StampFile), ((long)(Clock() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString());
            }
            if (gone > 0) Brain.Log("conversations", -1, "expansionLines: the weekly cleanup took out " + gone + " repeated lines");
            return gone;
        }

        // New lines under the section, in the newest file or a new one past the roll size; a line any of its files has is
        // left out. How many went in.
        internal static int Add(string personality, string mood, int band, string section, IEnumerable<string> lines, string model = null) { return AddAt(Stem(personality, mood, band, model), section, lines, true); }

        internal static int AddNamed(string name, string section, IEnumerable<string> lines) { return AddAt(Named(name), section, lines); }

        private static int AddAt(string stem, string section, IEnumerable<string> lines, bool reactions = false)
        {
            if (stem == null) return 0;
            lock (gate)
            {
                List<string> files = Files(stem);
                HashSet<string> had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                    foreach (string row in File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n").Split('\n'))
                        if (row.Trim().Length > 0) had.Add(reactions ? Said(Reaction(row)) : row.Trim());
                List<string> fresh = new List<string>();
                foreach (string line in lines)
                {
                    string one = reactions ? Reaction(line) : Cased((line ?? "").Trim());
                    if (one.Length > 0 && !one.StartsWith("#", StringComparison.Ordinal) && !SheOfHerself(one) && had.Add(reactions ? Said(one) : one)) fresh.Add(one);
                }
                if (fresh.Count == 0) return 0;
                string path = files.Count == 0 ? stem + ".txt" : files[files.Count - 1];
                if (File.Exists(path) && new FileInfo(path).Length >= Roll) path = stem + "_" + files.Count + ".txt";
                string text = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n")
                    : "# " + Path.GetFileName(stem) + "\n\n>! Lines grown by Cognition engine. Edit or delete any.\n";
                List<string> rows = new List<string>(text.TrimEnd('\n').Split('\n'));
                int at = rows.FindIndex(row => string.Equals(row.Trim(), "## " + section, StringComparison.OrdinalIgnoreCase));
                if (at < 0) { rows.Add(""); rows.Add("## " + section); rows.Add(""); rows.AddRange(fresh); }
                else
                {
                    int end = at + 1;
                    while (end < rows.Count && !rows[end].TrimStart().StartsWith("## ", StringComparison.Ordinal)) end++;
                    while (end > at + 1 && rows[end - 1].Trim().Length == 0) end--;
                    rows.InsertRange(end, fresh);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, string.Join(Environment.NewLine, rows.ToArray()) + Environment.NewLine, new UTF8Encoding(false));
                return fresh.Count;
            }
        }
    }

    // The weekly meme search, on the same files: once a week, with Cognition engine on, the services in turn are asked
    // for new meme lines; what is kept goes in memes.txt under funny, and joins her funny lines once hers have gone round.
    internal static class Memes
    {
        internal const string Name = "memes", Section = "funny", StampFile = "memes-asked.txt";
        private static readonly Regex Link = new Regex(@"https?://|www\.|\.com\b|#\w", RegexOptions.IgnoreCase);
        private static readonly Random dice = new Random();
        private static readonly object gate = new object();
        private static bool asking;
        private static int said;

        // A new session's count, and the checks'.
        internal static void Forget() { lock (gate) said = 0; }

        internal const string Words =
            "Write ten short funny meme lines people are saying online this month, the way a cheeky gamer girl would say them " +
            "out loud. One line each, no links, no hashtags, no emoji, nothing rude, keep it clean, no quotes around them.\n\n" +
            "Reply with only a JSON object and nothing else: \"funny\" as the key, and an array of the lines as the value.\n";

        // One of the grown memes now and then once her own funny lines have gone round, or null: never on air, never off.
        internal static string Next(int hers)
        {
            if (!Keyless.On() || Brain.OnAir) return null;
            AskWhenDue();
            string[] grown = Expansion.LinesNamed(Name, Section);
            string picked;
            // Her dice and count under the gate: asked from more than one thread, a shared Random goes wrong for good.
            lock (gate)
            {
                said++;
                if (grown.Length == 0 || said <= hers || dice.Next(3) != 0) return null;
                picked = Sayings.Longest(grown, dice);
            }
            Sayings.Rested(picked, 0, true, Name + ": " + Section);
            return picked;
        }

        internal static bool Due()
        {
            Func<string> folder = Expansion.Folder;
            string root = folder == null ? null : folder();
            if (string.IsNullOrEmpty(root)) return false;
            string stamp = Path.Combine(root, StampFile);
            long last, now = (long)(Expansion.Clock() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            return !File.Exists(stamp) || !long.TryParse(File.ReadAllText(stamp).Trim(), out last) || now - last >= 7 * 24 * 3600;
        }

        internal static void AskWhenDue()
        {
            lock (gate) { if (asking || !Due()) return; asking = true; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Ask(); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                finally { lock (gate) asking = false; }
            });
        }

        // The week's ask: the time is written first, so a failure waits a week like a success. How many lines were new.
        internal static int Ask()
        {
            Func<string> folder = Expansion.Folder;
            string root = folder == null ? null : folder();
            if (string.IsNullOrEmpty(root)) return 0;
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, StampFile), ((long)(Expansion.Clock() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString());
            string who;
            string reply = Keyless.Ask(Words, out who);
            if (reply == null) return 0;
            string[] lines;
            if (!Blends.Kept(reply, new List<string> { Section }).TryGetValue(Section, out lines) || lines.Length == 0)
            {
                Brain.Log("PROBLEM", -1, "Cognition engine: " + who + " sent no meme lines that could be kept this week.");
                return 0;
            }
            List<string> kept = new List<string>();
            foreach (string one in lines) if (one.Length >= 4 && one.Length <= 120 && !Link.IsMatch(one) && one.IndexOf('\n') < 0) kept.Add(one);
            int added = Expansion.AddNamed(Name, Section, kept);
            Brain.Log("conversations", -1, "expansionLines: the weekly meme search kept " + added + " new line(s) from " + who);
            return added;
        }
    }
}
