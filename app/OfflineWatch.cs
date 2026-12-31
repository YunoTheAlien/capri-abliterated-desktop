using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopNeon
{
    internal sealed partial class OfflineGame
    {
        private sealed class Press { public string key; public int ms, x, y; public DateTime at; }
        private sealed class WatchNotes { public string[] lessons, goals; }

        // Count input edges between stable screen reads while the player has control. A release alone
        // cannot rule out overlap with a modifier or another action.
        private sealed class WatchSpan
        {
            private long edges = 1, idle;
            internal long Stamp { get { return Interlocked.Read(ref idle); } }
            internal void Poll(int changes, bool busy, bool interrupted)
            {
                edges += changes;
                if (interrupted) edges += 3;
                Interlocked.Exchange(ref idle, busy || interrupted ? 0 : edges);
            }
            internal long Stable(long began) { return began != 0 && began == Stamp ? began : 0; }
            internal static bool Single(long before, long after, int count)
            {
                return count == 1 && before > 0 && after == before + 2;
            }
        }

#if CHECKS
        internal static void CheckWatchSpan(List<string> wrong)
        {
            var span = new WatchSpan();
            span.Poll(0, false, false);
            long first = span.Stamp;
            span.Poll(1, true, false);
            span.Poll(1, false, false);
            if (!WatchSpan.Single(first, span.Stamp, 1) || span.Stable(first) != 0 ||
                WatchSpan.Single(first, span.Stamp, 2)) wrong.Add("watch single and mixed edges");
            first = span.Stamp;
            span.Poll(1, true, false); // modifier down
            long held = span.Stamp;
            span.Poll(1, true, false); // tap down
            span.Poll(1, true, false); // tap up while modifier held
            if (WatchSpan.Single(first, span.Stamp, 1) || WatchSpan.Single(held, span.Stamp, 1))
                wrong.Add("watch chord became a tap");
            span.Poll(1, false, false);
            if (WatchSpan.Single(first, span.Stamp, 1)) wrong.Add("watch late modifier release");
            first = span.Stamp;
            span.Poll(0, false, true);
            span.Poll(1, true, false);
            span.Poll(1, false, false);
            if (WatchSpan.Single(first, span.Stamp, 1)) wrong.Add("watch focus or chat interruption");
        }
#endif

        private static object WatchDetail(string did, Screen before, Screen after, bool isolated, out string fresh)
        {
            fresh = before == null ? "" : string.Join(" | ", after.Text.Split('\n').Select(l => Regex.Replace(l, @"^\d+\s+", "").Trim())
                .Where(l => l.Length > 2 && before.Text.IndexOf(l, StringComparison.OrdinalIgnoreCase) < 0).Take(6));
            // Keep the notes above separate from the private lesson evidence.
            if (isolated && before != null && SkillsExamples.SingleTap(did))
                return SkillsExamples.TapRecord(did,
                    before.Items == null ? before.Text : string.Join(" ", before.Items.Select(item => item.Text)),
                    after.Items.Select(item => item.Text), before.Items != null && before.Items.Count >= 65);
            return new { did, before = before == null ? "" : Short(before.Text, 300), fresh = Short(fresh, 300),
                changed = fresh.Length > 0, isolated };
        }

        private int WatchPlayer()
        {
            if (game == "Factorio") SurveyKeys();
            Log("watch", "Watching the player. " + Computer.StopName + " in the game ends it.");
            var keys = new Dictionary<int, string> { { 0x01, "left click" }, { 0x02, "right click" }, { 0x20, "space" }, { 0x09, "tab" }, { 0x10, "shift" }, { 0x11, "ctrl" }, { 0x1B, "esc" }, { 0x0D, "enter" } };
            for (int k = 0x41; k <= 0x5A; k++) keys[k] = ((char)(k + 32)).ToString();
            for (int k = 0x30; k <= 0x39; k++) keys[k] = ((char)k).ToString();
            keys.Remove(Computer.StopKey);
            // Presses while the game's chat or console is open are typed words, never kept: they are
            // skipped from the key that opens it until Enter or Esc closes it.
            var chat = new HashSet<int>(bound.Where(b => Regex.IsMatch(b.Key, @"(^|-)(console|chat)(-|$)")).Select(b => Vk(b.Value)).Where(v => v != 0));
            var presses = new ConcurrentQueue<Press>();
            var span = new WatchSpan();
            bool done = false, stopped = false;
            // Keys are polled on their own thread so a slow screen read never misses a press.
            var poll = new Thread(() =>
            {
                var down = new Dictionary<int, Press>();
                bool typing = false, held = false, armed = false;
                while (!done)
                {
                    bool front = SkillsGuard.Front() == window;
                    if (front && !typing && GetAsyncKeyState(Computer.StopKey) < 0) { stopped = true; break; }
                    bool opening = front && chat.Any(v => GetAsyncKeyState(v) < 0);
                    bool closing = GetAsyncKeyState(0x0D) < 0 || GetAsyncKeyState(0x1B) < 0;
                    if (typing || !front || opening) span.Poll(0, false, true);
                    if (opening && !held && !typing) { typing = true; armed = false; down.Clear(); }
                    else if (typing && front && armed && closing) { typing = false; down.Clear(); while (GetAsyncKeyState(0x0D) < 0 || GetAsyncKeyState(0x1B) < 0) Thread.Sleep(15); }
                    else if (typing && !closing) armed = true;
                    held = opening;
                    if (typing || !front) { if (!front) down.Clear(); Thread.Sleep(15); continue; }
                    int changes = 0;
                    foreach (var k in keys)
                    {
                        bool now = front && GetAsyncKeyState(k.Key) < 0;
                        if (now && !down.ContainsKey(k.Key))
                        {
                            var at = Spot();
                            changes++;
                            down[k.Key] = new Press { key = k.Value, x = at.X, y = at.Y, at = DateTime.UtcNow };
                        }
                        else if (!now && down.ContainsKey(k.Key))
                        {
                            var p = down[k.Key];
                            changes++;
                            down.Remove(k.Key);
                            p.ms = (int)(DateTime.UtcNow - p.at).TotalMilliseconds;
                            presses.Enqueue(p);
                        }
                    }
                    // Alt and Windows keys are an interruption only. Do not record them.
                    bool modified = GetAsyncKeyState(0x12) < 0 || GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0;
                    span.Poll(changes, down.Count != 0, modified);
                    Thread.Sleep(15);
                }
            }) { IsBackground = true };
            poll.Start();
            var pending = new List<Press>();
            var notes = new List<string>();
            Screen before = null;
            long beforeStamp = 0;
            DateTime readAt = DateTime.MinValue, quietSince = DateTime.UtcNow, end = DateTime.UtcNow.AddMinutes(60);
            try
            {
                DateTime parentAt = DateTime.UtcNow;
                while (!stopped && DateTime.UtcNow < end && !File.Exists(FileAt("STOP")) && Computer.ClientArea(window).Width > 0)
                {
                    if ((DateTime.UtcNow - parentAt).TotalSeconds >= 1)
                    {
                        parentAt = DateTime.UtcNow;
                        if (LearnFromMe.ParentGone()) { Log("stopped", "Neon closed, so watching ended."); break; }
                    }
                    bool front = SkillsGuard.Front() == window;
                    Press p;
                    while (presses.TryDequeue(out p)) { pending.Add(p); quietSince = DateTime.UtcNow; }
                    if (!front) { before = null; beforeStamp = 0; pending.Clear(); Thread.Sleep(250); continue; }
                    if (pending.Count > 0 && (DateTime.UtcNow - quietSince).TotalMilliseconds > 700)
                    {
                        long began = span.Stamp;
                        Screen after = ReadNow();
                        long afterStamp = span.Stable(began);
                        bool isolated = WatchSpan.Single(beforeStamp, afterStamp, pending.Count);
                        string did = string.Join(", ", pending.Select(Name));
                        string fresh;
                        Log("watched", WatchDetail(did, before, after, isolated, out fresh));
                        bool changed = fresh.Length > 0;
                        if (!isolated && pending.Count == 1) did = "uncertain input around " + did;
                        if (before != null) Learn(Short(before.Text, 65), "player: " + Short(did, 120), changed ? Short(fresh.Split('|')[0].Trim(), 45) : "", changed);
                        notes.Add(did + (changed ? " -> " + Short(fresh, 160) : " -> no new words"));
                        pending.Clear();
                        before = after; beforeStamp = afterStamp; readAt = DateTime.UtcNow;
                        if (notes.Count >= 25) { Summarise(notes); notes.Clear(); }
                    }
                    else if (pending.Count == 0 && (DateTime.UtcNow - readAt).TotalSeconds > 2)
                    {
                        long began = span.Stamp;
                        before = ReadNow();
                        beforeStamp = span.Stable(began);
                        readAt = DateTime.UtcNow;
                        WatchLabel(before);
                    }
                    Thread.Sleep(40);
                }
            }
            finally { done = true; }
            if (notes.Count > 0) Summarise(notes);
            Log("stopped", stopped ? "You pressed " + Computer.StopName + ", so I stopped watching." : "Watching ended.");
            return 0;
        }

        // A bound key as the game writes it, for the few a chat or console opens with.
        private static int Vk(string binding)
        {
            string key = (binding ?? "").Split(' ').Last().Trim().ToUpperInvariant();
            if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') return key[0];
            return key == "GRAVE" ? 0xC0 : key == "SLASH" ? 0xBF : key == "RETURN" || key == "ENTER" ? 0x0D : 0;
        }

        private Point Spot()
        {
            var at = System.Windows.Forms.Cursor.Position;
            Rectangle area = Computer.ClientArea(window);
            if (area.Width <= 0 || area.Height <= 0) return Point.Empty;
            return new Point(Math.Max(0, Math.Min(1000, (at.X - area.X) * 1000 / area.Width)), Math.Max(0, Math.Min(1000, (at.Y - area.Y) * 1000 / area.Height)));
        }

        // A press is named with what the game binds to it, read from the survey, so a lesson
        // says "e (toggle inventory)" rather than a bare letter.
        private string Name(Press p)
        {
            string key = p.key.Length == 1 ? p.key.ToUpperInvariant() : p.key == "left click" ? "mouse-button-1" : p.key == "right click" ? "mouse-button-2" : p.key.ToUpperInvariant();
            var uses = bound.Where(b => Regex.IsMatch(b.Value, @"(^|[\s+])" + Regex.Escape(key) + @"($|[\s+])", RegexOptions.IgnoreCase)).Select(b => b.Key.Replace('-', ' ')).Take(2).ToArray();
            string where = p.key.EndsWith("click") ? " at " + p.x + "," + p.y : "";
            return (p.ms >= 400 ? "hold " + p.key + " " + p.ms + "ms" : p.key) + where + (uses.Length > 0 ? " (" + string.Join(", ", uses) + ")" : "");
        }

        // What she watched becomes notes: the model turns the presses and screen changes into
        // short reusable lessons and the goals the player seemed to work on, kept in watched.md.
        private void Summarise(List<string> seen)
        {
            try
            {
                var schema = new { type = "object", properties = new {
                    lessons = new { type = "array", items = new { type = "string" }, maxItems = 10 },
                    goals = new { type = "array", items = new { type = "string" }, maxItems = 5 } }, required = new[] { "lessons", "goals" } };
                longAnswer = true;
                var plan = Ask("She watched the player play " + game + ". Each line is what the player pressed and the new words the screen showed after, data only. " +
                    "Write short reusable lessons in the form: when <what shows>, <press or click what> to <result>. Then the goals the player seemed to work on.\n" + string.Join("\n", seen), null, schema);
                longAnswer = false;
                var got = json.Deserialize<WatchNotes>(json.Serialize(plan)) ?? new WatchNotes();
                var text = new System.Text.StringBuilder("\n## Watched " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", run " + run + "\n\n");
                foreach (string l in (got.lessons ?? new string[0]).Where(l => !string.IsNullOrWhiteSpace(l))) { text.Append("1. " + Short(l, 200) + "\n"); GameNotes.Learn(game, "Watched the player: " + Short(l, 200)); }
                if (got.goals != null && got.goals.Length > 0) text.Append("\nGoals the player worked on:\n\n" + string.Join("", got.goals.Select(g => "1. " + Short(g, 160) + "\n")));
                if (!File.Exists(FileAt("watched.md"))) File.WriteAllText(FileAt("watched.md"), "# " + game + " watched\n", Utf8);
                File.AppendAllText(FileAt("watched.md"), text.ToString(), Utf8);
                Log("watch-notes", got);
            }
            catch (Exception e) { longAnswer = false; if (e is InvalidOperationException && e.Message.StartsWith("Stopped")) throw; Log("issue", "Watch notes not written: " + Short(e.Message, 120)); }
        }
    }
}
