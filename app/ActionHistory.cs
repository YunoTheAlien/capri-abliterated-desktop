using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Local session only. Keep operation names, never arguments, mail, credentials, filenames or transcripts.
    internal static class ActionHistory
    {
        private sealed class Entry
        {
            internal int Id, Before, After;
            internal string Label, Setting, FileId;
            internal bool Slider, Busy, Spent;
            internal DateTime When = DateTime.UtcNow;
            internal FileKeeper Owner;
        }

        private static readonly List<Entry> recent = new List<Entry>();
        private static int sequence;
        private static int Add(Entry item)
        {
            lock (recent)
            {
                item.Id = ++sequence;
                recent.Add(item);
                if (recent.Count > 80) recent.RemoveAt(0);
                return item.Id;
            }
        }

        internal static void Tool(string name)
        {
            switch (name)
            {
                case "open_app": case "open_website": case "app_window": case "media": case "play_music":
                case "playlist": case "app_volume": case "shortcut": case "power": case "gaming_mode":
                case "mod": case "plugin": case "workspace": case "use_computer": case "remind": case "routine":
                case "clip": case "remember": case "desktop_icons":
                    Add(new Entry { Label = name.Replace('_', ' ') + " request" });
                    break;
            }
        }

        internal static int File(FileKeeper owner, string id)
        {
            return Add(new Entry { Label = "file change", Owner = owner, FileId = id });
        }

        internal static int Setting(string name, int before, int after, bool slider)
        {
            // Only simple settings with a reliable read-back. Do not offer to reopen capture, revive timers,
            // re-enable external services or change security as a side effect of undo.
            bool reversible = slider
                ? Regex.IsMatch(name, @"^(size|wander|pop_ins|volume|voice_speed|replies|bubble|voice_pitch|sounds|reply_limit|game_comments|chime_volume|mic_sensitivity)$")
                : Regex.IsMatch(name, @"^(head_pats|sit_on_windows|always_on_top|legacy_stand|dance_to_music|follow_ups|glitch_in|chimes|chime_sent|chime_heard|chime_listening)$");
            return Add(new Entry { Label = name.Replace('_', ' ') + (slider ? " " + before + " → " + after : after == 1 ? " on" : " off"),
                Setting = reversible ? name : null, Slider = slider, Before = before, After = after });
        }

        internal static string List(int before)
        {
            List<string> lines = new List<string>();
            lock (recent)
            {
                for (int i = recent.Count - 1; i >= 0 && lines.Count < 3; i--)
                {
                    Entry row = recent[i];
                    if (before > 0 && row.Id >= before) continue;
                    string status = row.Spent ? " · closed" : row.Busy ? " · busy" : row.Setting != null || row.FileId != null ? " · undo" : "";
                    lines.Add("#" + row.Id + " " + row.When.ToLocalTime().ToString("HH:mm") + " " + row.Label + status);
                }
            }
            return lines.Count == 0 ? "No more actions" : string.Join("\n", lines.ToArray());
        }

        internal static bool IsFile(int number)
        {
            lock (recent) return recent.Exists(e => e.Id == number && e.FileId != null);
        }

        internal static string Undo(int number, FileKeeper keeper)
        {
            Entry row;
            lock (recent)
            {
                row = recent.Find(e => e.Id == number);
                if (row == null || row.Busy || row.Spent || row.FileId == null && row.Setting == null) return "Undo unavailable";
                row.Busy = true;
            }
            bool spent = false;
            try
            {
                if (RunSeal.On || Security.Holding != null) return "Undo unavailable";
                if (row.FileId != null)
                {
                    if (!Hands.Filing() || keeper == null || keeper != row.Owner || Security.Asks("files", new ToolArguments { Action = "undo" })) return "Undo unavailable";
                    string result = keeper.Undo(row.FileId);
                    spent = true;
                    return result;
                }
                string name = row.Setting;
                ToolArguments restore = new ToolArguments { Name = name, Action = row.Slider ? "set" : row.Before == 1 ? "on" : "off" };
                if (Security.Asks("capri_settings", restore)) return "Undo unavailable";
                if (row.Slider)
                {
                    if (Hands.LevelOf(name) != row.After) return "Setting changed since";
                    Hands.SetLevel(name, row.Before);
                    spent = Hands.LevelOf(name) == row.Before;
                }
                else
                {
                    if (Hands.SettingOn(name) != (row.After == 1)) return "Setting changed since";
                    Hands.SetSetting(name, row.Before == 1);
                    spent = Hands.SettingOn(name) == (row.Before == 1);
                }
                return spent ? "Undid #" + row.Id : "Setting unchanged";
            }
            catch (Exception error) { Brain.Caught(error); return "Undo unavailable"; }
            finally { lock (recent) { row.Spent = spent; row.Busy = false; } }
        }

#if CHECKS
        internal static void Check(List<string> checks)
        {
            Func<string, bool?> read = Hands.SettingOn;
            Func<string, bool, string> set = Hands.SetSetting;
            Func<string, int> level = Hands.LevelOf;
            Func<string, int, string> slide = Hands.SetLevel;
            bool pats = false;
            int size = 2;
            try
            {
                Hands.SettingOn = delegate { return pats; };
                Hands.SetSetting = delegate(string name, bool value) { pats = value; return null; };
                Hands.LevelOf = delegate { return size; };
                Hands.SetLevel = delegate(string name, int value) { size = value; return null; };
                Hands.Do("capri_settings", new ToolArguments { Name = "head_pats", Action = "on" });
                int id = sequence;
                if (!pats || !List(0).Contains("head pats on")) throw new Exception("Missing action");
                Hands.Do("capri_settings", new ToolArguments { Name = "size", Action = "set", Level = "up" });
                int second = sequence;
                if (size != 3 || second == id || !List(second).Contains("head pats")) throw new Exception("History order");
                if (!Undo(id, null).StartsWith("Undid") || pats || size != 3 || Undo(id, null) != "Undo unavailable") throw new Exception("Selective switch undo");
                size = 4;
                if (Undo(second, null) != "Setting changed since" || size != 4) throw new Exception("Newer choice overwritten");
                size = 3;
                if (!Undo(second, null).StartsWith("Undid") || size != 2) throw new Exception("Slider undo");
                if (Undo(Setting("watch_my_screen", 1, 0, false), null) != "Undo unavailable") throw new Exception("Capture re-enabled");
                checks.Add("PASS action history records verified settings, selective undo, duplicate undo, newer choice and privacy guards");
            }
            finally { Hands.SettingOn = read; Hands.SetSetting = set; Hands.LevelOf = level; Hands.SetLevel = slide; }
        }
#endif
    }
}
