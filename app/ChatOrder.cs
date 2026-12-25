using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DesktopNeon
{
    // The rows of Chat order (todo 156), each a set of her talkers. None is everything outside the list: their typing,
    // mic and calls, her reply to a line, the intro and her system lines, which always go first.
    internal enum ChatRow { None, Stream, Quiet, Reminders, CheckIns, Banter, Screen, Chatty, Mood }

    // Her own lines waiting for her voice: the higher row first, first come first served within a row. A row on hold
    // waits in place without holding up the rest.
    internal sealed class OwnLineQueue
    {
        private sealed class Waiting { internal ChatRow Row; internal Action Say; }
        private readonly List<Waiting> waiting = new List<Waiting>();

        internal int Count { get { return waiting.Count; } }
        internal void Enqueue(Action say) { Enqueue(ChatRow.None, say); }
        internal void Enqueue(ChatRow row, Action say) { waiting.Add(new Waiting { Row = row, Say = say }); }
        internal void Clear() { waiting.Clear(); }
        internal Action[] ToArray() { return waiting.ConvertAll(one => one.Say).ToArray(); }
        internal ChatRow[] Rows { get { return waiting.ConvertAll(one => one.Row).ToArray(); } }

        // The next line to say, or null when every waiting line is on hold.
        internal Action Dequeue(Func<ChatRow, int> rank, Func<ChatRow, bool> held)
        {
            int best = -1;
            for (int i = 0; i < waiting.Count; i++)
            {
                if (held(waiting[i].Row)) continue;
                if (best < 0 || rank(waiting[i].Row) < rank(waiting[best].Row)) best = i;
            }
            if (best < 0) return null;
            Action say = waiting[best].Say;
            waiting.RemoveAt(best);
            return say;
        }
    }

    internal sealed partial class Companion
    {
        internal static readonly ChatRow[] ChatOrderStock = { ChatRow.Stream, ChatRow.Quiet, ChatRow.Reminders, ChatRow.CheckIns, ChatRow.Banter, ChatRow.Screen, ChatRow.Chatty, ChatRow.Mood };
        // By ChatRow: the saved key and the row's name in the box.
        internal static readonly string[] ChatRowKeys = { "", "stream", "quiet", "reminders", "check_ins", "banter", "screen", "chatty", "mood" };
        internal static readonly string[] ChatRowNames = { "", "Stream and mods", "Quiet and Focus", "Reminders and alerts", "Check-ins", "Banter", "Screen comments", "Chatty lines", "Mood and pranks" };

        // A row by its key, its name or a word of it, as typed or asked for; None for anything else.
        internal static ChatRow ChatRowNamed(string said)
        {
            string plain = Regex.Replace((said ?? "").ToLowerInvariant(), @"[^a-z]", "");
            if (plain.Length == 0) return ChatRow.None;
            for (int i = 1; i < ChatRowKeys.Length; i++)
                if (plain == ChatRowKeys[i].Replace("_", "") || plain == Regex.Replace(ChatRowNames[i].ToLowerInvariant(), @"[^a-z]", "")) return (ChatRow)i;
            if (Regex.IsMatch(plain, @"^(twitch|streaming|mods|redeems)$")) return ChatRow.Stream;
            if (Regex.IsMatch(plain, @"^(focus|quietandfocus|focusandquiet|focusquiet|quietfocus)$")) return ChatRow.Quiet;
            if (Regex.IsMatch(plain, @"^(reminder|alerts|alert|weather)$")) return ChatRow.Reminders;
            if (Regex.IsMatch(plain, @"^(checkin|popins|care)$")) return ChatRow.CheckIns;
            if (Regex.IsMatch(plain, @"^(gamecomments|comments)$")) return ChatRow.Banter;
            if (Regex.IsMatch(plain, @"^(screenlooks|watching|watchalong)$")) return ChatRow.Screen;
            if (Regex.IsMatch(plain, @"^(chatty|followups|annoying)$")) return ChatRow.Chatty;
            if (Regex.IsMatch(plain, @"^(moodlines|pranks|moodpranks)$")) return ChatRow.Mood;
            return ChatRow.None;
        }

        // The order as saved: rows it names in that order, a row it leaves out at its stock place.
        internal static List<ChatRow> ChatOrderOf(IEnumerable<string> named)
        {
            List<ChatRow> order = new List<ChatRow>();
            foreach (string one in named ?? new string[0])
            {
                ChatRow row = ChatRowNamed(one);
                if (row != ChatRow.None && !order.Contains(row)) order.Add(row);
            }
            for (int i = 0; i < ChatOrderStock.Length; i++)
                if (!order.Contains(ChatOrderStock[i])) order.Insert(Math.Min(i, order.Count), ChatOrderStock[i]);
            return order;
        }

        private static List<ChatRow> ChatOrderOf(string saved) { return ChatOrderOf((saved ?? "").Split(',')); }

        // Each row's place, top 0; read on every hold check, so kept while the saved order is the one it was made from.
        private int[] chatRanks;
        private string chatRanksFor;

        internal int ChatRank(ChatRow row)
        {
            if (row == ChatRow.None) return -1;
            int[] ranks = chatRanks;
            if (ranks == null || !string.Equals(chatRanksFor, preferences.ChatOrder, StringComparison.Ordinal))
            {
                chatRanksFor = preferences.ChatOrder;
                ranks = new int[ChatRowKeys.Length];
                List<ChatRow> order = ChatOrderOf(preferences.ChatOrder);
                for (int i = 0; i < order.Count; i++) ranks[(int)order[i]] = i;
                chatRanks = ranks;
            }
            return ranks[(int)row];
        }

        internal List<ChatRow> ChatOrderNow { get { return ChatOrderOf(preferences.ChatOrder); } }

        internal string ChatOrderShown { get { return string.Join(", ", ChatOrderNow.ConvertAll(row => ChatRowNames[(int)row]).ToArray()); } }

        // The rows named go to the top in that order, the rest keep theirs under them; the stock order saves as nothing.
        internal void SetChatOrder(IEnumerable<string> named)
        {
            List<ChatRow> order = new List<ChatRow>();
            foreach (string one in named ?? new string[0])
            {
                ChatRow row = ChatRowNamed(one);
                if (row != ChatRow.None && !order.Contains(row)) order.Add(row);
            }
            foreach (ChatRow row in ChatOrderNow) if (!order.Contains(row)) order.Add(row);
            bool stock = true;
            for (int i = 0; i < order.Count; i++) stock &= order[i] == ChatOrderStock[i];
            preferences.ChatOrder = stock ? null : string.Join(",", order.ConvertAll(row => ChatRowKeys[(int)row]).ToArray());
            chatRanks = null;
            SavePreferences();
            if (mainframe != null && !mainframe.IsDisposed) mainframe.Sync();
        }

        internal void ResetChatOrder() { SetChatOrder(Array.ConvertAll(ChatOrderStock, row => ChatRowKeys[(int)row])); }

        // Her settings hand's set chat_order: rows top first in any words, or default; null when it took.
        private string SetChatOrderText(string text)
        {
            string said = (text ?? "").Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(said.ToLowerInvariant(), @"^(default|reset|stock|normal|back to default)$")) { ResetChatOrder(); return null; }
            List<string> named = new List<string>();
            foreach (string part in System.Text.RegularExpressions.Regex.Split(said, @"\s*(?:,|;|>|\r?\n|\bthen\b)\s*", RegexOptions.IgnoreCase))
                if (ChatRowNamed(part) != ChatRow.None) named.Add(part);
            if (named.Count == 0) return "Its rows are " + string.Join(", ", Array.ConvertAll(ChatOrderStock, one => ChatRowNames[(int)one])) + ".";
            SetChatOrder(named);
            return null;
        }

        // Quiet and Focus as one hold: the quiet key or timer, Focus mode, auto quiet and quiet games.
        private bool QuietHold { get { return shushed || (Focused && !focusLets) || autoQuiet != null || quietGameNow; } }

        // Sleep, naps and an intro on screen: holds no order moves.
        private bool NapHold { get { return napAsked || napping || Asleep || ownNap || IntroShowing(clock.Elapsed.TotalSeconds); } }

        // A row under Quiet and Focus waits while it holds; a row over it speaks through it. The one place the order is read.
        internal bool HeldFor(ChatRow row) { return row != ChatRow.None && row != ChatRow.Quiet && ChatRank(row) > ChatRank(ChatRow.Quiet) && QuietHold; }

        // What each talker checks in place of Hushed: naps always, quiet by the order.
        private bool HushedFor(ChatRow row) { return NapHold || HeldFor(row); }

        // The row a line of hers belongs to, by what it is shown as; a talker with no tag of its own names it (RemarkIn).
        private ChatRow rowSaying;

        internal static ChatRow RowOfShown(string shown)
        {
            string tag = shown ?? "";
            if (tag == AloudShown) return ChatRow.None;
            if (tag.StartsWith("twitch", StringComparison.Ordinal) || tag == "(mod)") return ChatRow.Stream;
            if (tag == "lookout" || tag == "reminder") return ChatRow.Reminders;
            if (tag == "check-in" || tag == "doomscroll") return ChatRow.CheckIns;
            if (tag == "banter") return ChatRow.Banter;
            if (tag == "watching" || tag == "watching with you" || tag == "closeup") return ChatRow.Screen;
            if (tag == "follow-up") return ChatRow.Chatty;
            return ChatRow.None;
        }

        private void RemarkIn(ChatRow row, Action said)
        {
            ChatRow was = rowSaying;
            rowSaying = row;
            try { said(); }
            finally { rowSaying = was; }
        }

        // Lines that wait in her queue while their row is held: only the stream's, whose talkers say them as they come.
        private bool QueueHeld(ChatRow row) { return row == ChatRow.Stream && HeldFor(row); }

        // When each row last showed a line of hers, None's included.
        private readonly double[] rowShownAt = { -OwnGap, -OwnGap, -OwnGap, -OwnGap, -OwnGap, -OwnGap, -OwnGap, -OwnGap, -OwnGap };

        // Her own timers' minute gap, counting only lines of rows at or above theirs: banter never keeps a check-in waiting.
        private bool PacedFor(double now, ChatRow row)
        {
            int rank = ChatRank(row);
            for (int i = 0; i < rowShownAt.Length; i++)
                if ((i == 0 || ChatRank((ChatRow)i) <= rank) && now - rowShownAt[i] < OwnGap) return false;
            return true;
        }
#if CHECKS
        // Settings, Chat with the real Chat order box, pictured when named.
        internal void SmokeChatOrderShots(List<string> checks, string output)
        {
            string folder = Path.Combine(output, "chat-order");
            Directory.CreateDirectory(folder);
            bool shownWas = mainframe.Visible;
            FormWindowState stateWas = mainframe.WindowState;
            List<string> made;
            try
            {
                mainframe.Restore();
                made = mainframe.ChatOrderShots(folder);
            }
            finally
            {
                if (mainframe.WindowState != stateWas) mainframe.WindowState = stateWas;
                if (!shownWas && mainframe.Visible) mainframe.Hide();
            }
            checks.Add("PASS chat order pictures: " + string.Join(", ", made.ToArray()) + " in " + folder);
        }

        // The order saved and read back, the box's drag and Reset order, her hand, each row's hold under a hush, banter
        // over Quiet and Focus speaking in Focus mode, the queue by rows and the check-ins' gap.
        private void SmokeChatOrder(List<string> checks)
        {
            Preferences prefsWas = preferences;
            bool shushWas = shushed, napWas = napAsked, nappingWas = napping, ownWas = ownNap, quietGameWas = quietGameNow, letsWas = focusLets;
            double focusWas = focusUntil, shownWas = ownShownAt;
            double[] rowsWas = (double[])rowShownAt.Clone();
            string autoWas = autoQuiet;
            Action[] linesWas = ownLines.ToArray();
            ChatRow[] lineRowsWas = ownLines.Rows;
            Func<string, string, string> standWas = BanterAsideFor;
            List<string> wrong = new List<string>();
            string stockShown = string.Join(", ", Array.ConvertAll(ChatOrderStock, one => ChatRowNames[(int)one]));
            int passes = 0;
            Action<bool, string> must = delegate(bool ok, string problem) { if (ok) passes++; else wrong.Add(problem); };
            try
            {
                preferences = new Preferences { Silent = true, Quiet = true, NoGaming = true, CheckIns = true, FollowUps = true };
                shushed = napAsked = napping = ownNap = quietGameNow = focusLets = false;
                focusUntil = -1;
                autoQuiet = null;
                ownLines.Clear();
                CloseTalk();

                must(preferences.ChatOrder == null && ChatOrderShown == stockShown && ChatRank(ChatRow.Stream) == 0 && ChatRank(ChatRow.Mood) == 7, "the stock order: " + ChatOrderShown);
                SetChatOrder(new[] { "banter", "quiet" });
                const string swapped = "banter,quiet,stream,reminders,check_ins,screen,chatty,mood";
                must(preferences.ChatOrder == swapped, "saved as " + preferences.ChatOrder);
                Preferences back;
                using (MemoryStream json = new MemoryStream())
                {
                    new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).WriteObject(json, preferences);
                    json.Position = 0;
                    back = (Preferences)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).ReadObject(json);
                }
                preferences = back;
                must(back.ChatOrder == swapped && ChatRank(ChatRow.Banter) == 0 && ChatRank(ChatRow.Quiet) == 1 && ChatRank(ChatRow.Stream) == 2, "read back as " + back.ChatOrder + ", banter at " + ChatRank(ChatRow.Banter));
                ResetChatOrder();
                must(preferences.ChatOrder == null && ChatOrderShown == stockShown, "Reset order left " + ChatOrderShown);
                List<ChatRow> odd = ChatOrderOf("chatty,nonsense,chatty,stream");
                must(odd.Count == 8 && odd.FindAll(one => one == ChatRow.Chatty).Count == 1 && odd.IndexOf(ChatRow.Chatty) < odd.IndexOf(ChatRow.Stream), "a saved order with an unknown or repeated row: " + string.Join(",", odd.ConvertAll(one => ChatRowKeys[(int)one]).ToArray()));

                bool built = mainframe != null && mainframe.ChatOrderBuilt;
                must(built, "no Chat order box in Settings");
                if (built)
                {
                    must(mainframe.ChatOrderBoxShown.StartsWith("1 Stream and mods | 2 Quiet and Focus | 3 Reminders and alerts", StringComparison.Ordinal), "the box at rest: " + mainframe.ChatOrderBoxShown);
                    mainframe.ChatOrderDrop("banter", "quiet", false);
                    must(preferences.ChatOrder == "stream,banter,quiet,reminders,check_ins,screen,chatty,mood", "a drag in the box saved " + preferences.ChatOrder);
                    must(mainframe.ChatOrderBoxShown.Contains("2 Banter | 3 Quiet and Focus"), "the box after a drag: " + mainframe.ChatOrderBoxShown);
                    mainframe.PressChatOrderReset();
                    must(preferences.ChatOrder == null && mainframe.ChatOrderBoxShown.Contains("2 Quiet and Focus | 3 Reminders and alerts"), "Reset order in the box: " + preferences.ChatOrder + " / " + mainframe.ChatOrderBoxShown);
                }

                string handSet = Hands.Do("neon_settings", new ToolArguments { Action = "set", Name = "chat_order", Level = "Mood and pranks, check-ins" });
                must(ChatRank(ChatRow.Mood) == 0 && ChatRank(ChatRow.CheckIns) == 1 && handSet.Contains("Mood and pranks, Check-ins, Stream and mods"), "her hand's set: " + handSet);
                string handList = Hands.Do("neon_settings", new ToolArguments { Action = "list", Name = "chat_order" });
                must(handList.Contains("Chat order, top first: Mood and pranks"), "her hand's list: " + handList);
                string handBad = Hands.Do("neon_settings", new ToolArguments { Action = "set", Name = "chat_order", Level = "pizza" });
                must(handBad.StartsWith("Couldn't", StringComparison.Ordinal) && ChatRank(ChatRow.Mood) == 0, "a row that isn't one: " + handBad);
                Hands.Do("neon_settings", new ToolArguments { Action = "set", Name = "chat_order", Level = "default" });
                must(preferences.ChatOrder == null, "her hand's default left " + preferences.ChatOrder);
                must(mainframe == null || mainframe.FindSettings("chat order").Count > 0, "Settings search found no Chat order");

                // Each talker's gate: free with nothing held, held by a hush when its row is under Quiet and Focus,
                // free again with its row dragged over it.
                double now = clock.Elapsed.TotalSeconds;
                KeyValuePair<ChatRow, Func<bool>>[] gates =
                {
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Stream, delegate { return !QueueHeld(ChatRow.Stream); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Reminders, delegate { return LookoutFree() && !HeldFor(ChatRow.Reminders); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.CheckIns, delegate { return PopFree(now, 0); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Banter, delegate { return CommentFree(); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Screen, delegate { return WatchFree(); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Chatty, delegate { return FollowUpAllowed(); }),
                    new KeyValuePair<ChatRow, Func<bool>>(ChatRow.Mood, delegate { return !HushedFor(ChatRow.Mood); }),
                };
                foreach (KeyValuePair<ChatRow, Func<bool>> gate in gates)
                {
                    string named = ChatRowNames[(int)gate.Key];
                    ResetChatOrder();
                    shushed = false;
                    bool free = gate.Value();
                    must(free, named + " was not free with nothing held");
                    shushed = true;
                    bool under = gate.Value();
                    must(gate.Key == ChatRow.Stream ? under : !under, named + (gate.Key == ChatRow.Stream ? " was held by a hush from over it" : " spoke through a hush from under it"));
                    SetChatOrder(gate.Key == ChatRow.Stream ? new[] { "quiet", "stream" } : new[] { ChatRowKeys[(int)gate.Key], "quiet" });
                    bool moved = gate.Value();
                    must(gate.Key == ChatRow.Stream ? !moved : moved, named + (gate.Key == ChatRow.Stream ? " was not held once dragged under Quiet and Focus" : " was still held once dragged over Quiet and Focus"));
                    shushed = false;
                }
                // Sleep and naps hold every row, whatever the order.
                SetChatOrder(new[] { "mood", "banter", "quiet" });
                napAsked = true;
                must(HushedFor(ChatRow.Mood) && HushedFor(ChatRow.Banter) && !HeldFor(ChatRow.Mood), "a nap let a row over Quiet and Focus through");
                napAsked = false;

                // A stream line under Quiet and Focus waits in her queue and goes once the hold ends.
                SetChatOrder(new[] { "quiet", "stream" });
                shushed = true;
                Remark("twitch smoke", "[smoke] held line", true);
                must(ownLines.Count == 1 && ownLines.Rows[0] == ChatRow.Stream && ownLines.Dequeue(ChatRank, QueueHeld) == null, "a held stream line: " + ownLines.Count + " waiting");
                shushed = false;
                must(ownLines.Dequeue(ChatRank, QueueHeld) != null && ownLines.Count == 0, "a held stream line didn't go once the hush ended");
                ResetChatOrder();

                // Banter in Focus mode: held under Quiet and Focus, speaking once dragged over it.
                List<string> asks = new List<string>();
                BanterAsideFor = delegate(string system, string user) { lock (asks) asks.Add(user); return "Still on it?"; };
                preferences.Banter = true;
                focusUntil = now + 600;
                Func<int, bool> spoke = delegate(int said)
                {
                    System.Diagnostics.Stopwatch waiting = System.Diagnostics.Stopwatch.StartNew();
                    while (waiting.ElapsedMilliseconds < 5000)
                    {
                        Application.DoEvents();
                        if (BanterSaid > said) return true;
                        lock (asks) if (asks.Count > 0 && System.Threading.Volatile.Read(ref banterBusy) == 0 && waiting.ElapsedMilliseconds > 500) return false;
                        System.Threading.Thread.Sleep(5);
                    }
                    return false;
                };
                banterGap = BanterMinDefault;
                banterBusyAt = ownShownAt = now - 30;
                CheckBanter(now, 0);
                must(asks.Count == 0, "banter under Quiet and Focus asked her brain in Focus mode");
                SetChatOrder(new[] { "banter", "quiet" });
                int was = BanterSaid;
                banterGap = BanterMinDefault;
                banterBusyAt = ownShownAt = now - 30;
                CheckBanter(now, 0);
                must(spoke(was), "banter over Quiet and Focus said nothing in Focus mode; asks " + asks.Count + ", busy " + LineBusy + ", state " + talkState);
                CloseTalk();
                focusUntil = -1;
                preferences.Banter = false;
                ResetChatOrder();

                // The queue: lines outside the list first, then by row, first come first served within one.
                List<string> order = new List<string>();
                ownLines.Clear();
                foreach (ChatRow row in new[] { ChatRow.Mood, ChatRow.None, ChatRow.CheckIns, ChatRow.Stream, ChatRow.Banter, ChatRow.CheckIns })
                {
                    string tag = ChatRowKeys[(int)row] + (order.Count + ownLines.Count);
                    ownLines.Enqueue(row, delegate { order.Add(tag); });
                }
                for (Action next = ownLines.Dequeue(ChatRank, QueueHeld); next != null; next = ownLines.Dequeue(ChatRank, QueueHeld)) next();
                must(string.Join(" ", order.ToArray()) == "1 stream3 check_ins2 check_ins5 banter4 mood0", "the queue by rows: " + string.Join(" ", order.ToArray()));
                order.Clear();
                SetChatOrder(new[] { "mood" });
                ownLines.Enqueue(ChatRow.CheckIns, delegate { order.Add("check_ins"); });
                ownLines.Enqueue(ChatRow.Mood, delegate { order.Add("mood"); });
                for (Action next = ownLines.Dequeue(ChatRank, QueueHeld); next != null; next = ownLines.Dequeue(ChatRank, QueueHeld)) next();
                must(string.Join(" ", order.ToArray()) == "mood check_ins", "the queue after a drag: " + string.Join(" ", order.ToArray()));
                ResetChatOrder();

                // Check-ins' minute gap counts lines of their row and over it, and lines outside the list.
                for (int i = 0; i < rowShownAt.Length; i++) rowShownAt[i] = now - 2 * OwnGap;
                rowShownAt[(int)ChatRow.Banter] = rowShownAt[(int)ChatRow.Screen] = now;
                must(PacedFor(now, ChatRow.CheckIns), "a banter line kept check-ins waiting");
                rowShownAt[(int)ChatRow.Stream] = now;
                must(!PacedFor(now, ChatRow.CheckIns), "a stream line didn't count toward the check-ins' gap");
                rowShownAt[(int)ChatRow.Stream] = now - 2 * OwnGap;
                rowShownAt[(int)ChatRow.None] = now;
                must(!PacedFor(now, ChatRow.CheckIns), "a line outside the list didn't count toward the check-ins' gap");
            }
            finally
            {
                BanterAsideFor = standWas;
                preferences = prefsWas;
                Brain.Banter = prefsWas.Banter;
                shushed = shushWas; napAsked = napWas; napping = nappingWas; ownNap = ownWas; quietGameNow = quietGameWas; focusLets = letsWas;
                focusUntil = focusWas; autoQuiet = autoWas; ownShownAt = shownWas;
                Array.Copy(rowsWas, rowShownAt, rowShownAt.Length);
                ownLines.Clear();
                for (int i = 0; i < linesWas.Length; i++) ownLines.Enqueue(lineRowsWas[i], linesWas[i]);
                SavePreferences();
                if (mainframe != null && !mainframe.IsDisposed) mainframe.Sync();
            }
            if (wrong.Count > 0) throw new Exception("Chat order: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS chat order (" + passes + " checks): the stock order, a saved order read back, Reset order, a drag in the Settings box saving, her hand's set, list and default, Settings search; under a hush Stream and mods speaks and Reminders and alerts, Check-ins, Banter, Screen comments, Chatty lines and Mood and pranks are held, each speaking once dragged over Quiet and Focus and Stream held once dragged under it; naps hold every row; a held stream line waits and goes after; banter over Quiet and Focus speaks in Focus mode; the queue by rows; banter never holds check-ins' gap");
        }
#endif
    }

    internal sealed partial class Mainframe
    {
        internal const string ChatOrderTitle = "CHAT ORDER";
        private const string ChatOrderMod = "chat-order";
        private OrderList chatOrderBox;
        private Key chatOrderReset;

        // Settings, Chat, first: its name on the left, its own list box and the Reset order key in the value column
        // (184 in, 172 wide). Fixed rows, a fixed height; a drag saves at once.
        private void BuildChatOrder()
        {
            const int valueAt = 184, valueWide = 172, rowAt = 26;
            int laid = layout.Count;
            float at = Unit();
            Head head = Section(ChatOrderTitle + " >", 0, 0);
            Label name = Named("Chat order", 0, rowAt);
            name.AccessibleName = "Chat order";
            OrderList order = new OrderList(at) { Font = Font };
            order.Pinned = new string[0];
            order.CountRoom = 26;
            order.Width = (int)Math.Round(valueWide * at);
            order.Fill(ChatOrderRows(), null);
            int tall = (int)Math.Round(order.Height / at);
            order.Bounds = new Rectangle(valueAt, rowAt + 3, valueWide, tall);
            order.AccessibleName = "Chat order: drag a row up to win over the rows below it";
            order.Resize += delegate { order.Zoom(Unit()); order.Fill(null, null); };
            order.Moved += delegate(List<string> now) { neonApp.SetChatOrder(now); };
            Controls.Add(order);
            Key reset = Make("Reset order", valueAt, rowAt + 3 + tall + 8, valueWide, 28, delegate { neonApp.ResetChatOrder(); });
            reset.AccessibleName = "Reset order: " + string.Join(", ", Array.ConvertAll(Companion.ChatOrderStock, row => Companion.ChatRowNames[(int)row]));
            Explain(reset, "Chat order", "ChatOrder.cs", name);
            Panel panel = new Panel { Id = ChatOrderTitle, Head = head, Built = 0, Column = 0, Mod = ChatOrderMod, Slot = 99 };
            panel.Offsets[head] = 0;
            panel.Offsets[name] = rowAt + 6;
            panel.Offsets[order] = rowAt + 3;
            panel.Offsets[reset] = rowAt + 3 + tall + 8;
            panel.Span = rowAt + 3 + tall + 8 + 28 + panelGap;
            InstallModPanel(panel, laid);
            chatOrderBox = order;
            chatOrderReset = reset;
        }

        private List<OrderList.Row> ChatOrderRows()
        {
            List<OrderList.Row> rows = new List<OrderList.Row>();
            foreach (ChatRow row in neonApp.ChatOrderNow) rows.Add(new OrderList.Row { Id = Companion.ChatRowKeys[(int)row], Name = Companion.ChatRowNames[(int)row] });
            return rows;
        }

        // The box again from her settings, unless a row is in their hand.
        private void SyncChatOrder()
        {
            if (chatOrderBox == null || chatOrderBox.Busy) return;
            chatOrderBox.Fill(ChatOrderRows(), null);
        }

        private sealed partial class OrderList
        {
            internal bool Busy { get { return dragging != null; } }

            internal void Zoom(float zoomed) { if (zoomed > 0) zoom = zoomed; }
        }

#if CHECKS
        internal bool ChatOrderBuilt { get { return chatOrderBox != null && chatOrderReset != null; } }
        // A drag in the box without the mouse, as the checks make it.
        internal void ChatOrderDrop(string what, string onto, bool below) { chatOrderBox.DropBy(what, onto, below); }
        internal string ChatOrderBoxShown { get { return chatOrderBox == null ? "" : chatOrderBox.Shown; } }
        internal void PressChatOrderReset() { if (chatOrderReset != null) InvokeOnClick(chatOrderReset, EventArgs.Empty); }

        // Settings, Chat as it is now, pictured for the records.
        internal List<string> ChatOrderShots(string folder)
        {
            List<string> made = new List<string>();
            Group chat = pickGroups.Find(one => one.Name == "Chat");
            if (chat == null) throw new Exception("no Chat group in Settings");
            bool panelsWas = PanelsView;
            try
            {
                PanelsView = false;
                ShowSettings(true);
                PickGroup(chat);
                Application.DoEvents();
                made.Add(ChatOrderShot(folder, "settings-chat.png"));
                // The band sits last in Chat, so the page is scrolled to its end for it.
                ScrollPage(int.MaxValue);
                made.Add(ChatOrderShot(folder, "settings-chat-end.png"));
            }
            finally
            {
                PickGroup(pickGroups[0]);
                ShowSettings(false);
                PanelsView = panelsWas;
            }
            return made;
        }

        private string ChatOrderShot(string folder, string name)
        {
            Settle();
            Invalidate(true);
            Application.DoEvents();
            using (Bitmap picture = WindowShot(this))
            {
                CutToShape(picture, this);
                picture.Save(Path.Combine(folder, name), System.Drawing.Imaging.ImageFormat.Png);
            }
            return name;
        }
#endif
    }
}
