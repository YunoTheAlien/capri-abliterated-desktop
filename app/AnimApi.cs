using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // The animation editor's calls on her planner server: her C# keeps the skin's format and art,
    // the page draws and edits. GET /api/anim/skin and /api/anim/strip so far.
    internal sealed partial class Companion
    {
        internal PlannerHost.Reply AnimCall(string method, string path, Dictionary<string, string> args, byte[] body)
        {
            if (method == "GET" && path == "/api/anim/skin") { lock (animGate) { Dictionary<string, object> shown = AnimSkin(); shown["rev"] = animRev; shown["draft"] = Directory.Exists(AnimDraft); return AnimJson(200, shown); } }
            if (method == "GET" && path == "/api/anim/style") return AnimJson(200, AnimStyle());
            if (method == "GET") { PlannerHost.Reply wearing = WearCall(path, args); if (wearing != null) return wearing; }
            if (method == "GET" && path == "/api/anim/strip")
            {
                string name;
                if (!args.TryGetValue("name", out name) || string.IsNullOrEmpty(name)) return AnimJson(400, HuskJson.Map("error", "which strip?", "field", "name"));
                byte[] png = (byte[])Invoke((Func<byte[]>)delegate { return StripPng(name); });
                return png == null ? AnimJson(404, HuskJson.Map("error", "no strip called " + name)) : new PlannerHost.Reply { Type = "image/png", Body = png };
            }
            if (method == "PUT" || method == "POST" || method == "DELETE")
            {
                int rev;
                string given;
                if (!args.TryGetValue("rev", out given) || !int.TryParse(given, out rev)) return AnimJson(400, HuskJson.Map("error", "which revision?", "field", "rev"));
                lock (animGate)
                {
                    if (rev != animRev) return AnimJson(409, HuskJson.Map("error", "stale", "rev", animRev));
                    string trouble = AnimChange(method, path, args, body);
                    if (trouble == null) { animRev++; return AnimJson(200, HuskJson.Map("ok", true, "rev", animRev, "path", animSaved)); }
                    if (trouble == NotHere) return AnimJson(404, HuskJson.Map("error", "not here"));
                    return AnimJson(400, HuskJson.Map("error", trouble, "field", animField));
                }
            }
            return AnimJson(404, HuskJson.Map("error", "not here"));
        }

        // The editor's draft: an editable copy of the worn skin in her folder, its skin.json and strips, kept until it's worn
        // or saved. rev rises on every change; a change from an older rev is refused (409) so two edits never cross.
        private readonly object animGate = new object();
        private int animRev;
        private string animField, animSaved;
        private const string NotHere = "not here";
        private string AnimDraft { get { return Path.Combine(sidesData ?? Path.GetTempPath(), "anim-draft"); } }

        private Dictionary<string, object> DraftDetails()
        {
            string file = Path.Combine(AnimDraft, "skin.json");
            Dictionary<string, object> read = File.Exists(file) ? HuskJson.Read(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object> : null;
            if (read != null) return read;
            Directory.CreateDirectory(AnimDraft);
            // Started from the worn skin: its strips and details copied in, or her own art with a new name.
            string skin = SkinFolder;
            if (skin != null && Directory.Exists(skin))
                foreach (string one in Directory.GetFiles(skin))
                    if (one.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(one) == "skin.json" || Mods.WearAllowed(Path.GetFileName(one))) File.Copy(one, Path.Combine(AnimDraft, Path.GetFileName(one)), true);
            read = File.Exists(file) ? HuskJson.Read(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object> : null;
            return read ?? HuskJson.Map("format", 1, "id", "my-skin", "name", "My model pack");
        }

        private void SaveDetails(Dictionary<string, object> details)
        {
            Directory.CreateDirectory(AnimDraft);
            File.WriteAllText(Path.Combine(AnimDraft, "skin.json"), HuskJson.Write(details), new UTF8Encoding(false));
        }

        private static List<object> Listed(Dictionary<string, object> details, string key)
        {
            List<object> found = HuskJson.List(HuskJson.Get(details, key));
            if (found == null) { found = new List<object>(); details[key] = found; }
            return found;
        }

        // When a move plays and how, as skin.json carries them: one of her states, and in place of her own clip or at random in it.
        internal static readonly string[] MoveWhen = { "sitting", "lying down", "sleeping", "music", "walking", "idle", "bored" };
        private const int MostWorks = 8;

        // A move's when as a list of her states, from a list or a single word.
        private static List<string> WhenOf(Dictionary<string, object> move)
        {
            List<string> found = new List<string>();
            object given = move == null ? null : HuskJson.Get(move, "when");
            if (given is string && ((string)given).Trim().Length > 0) found.Add(((string)given).Trim().ToLowerInvariant());
            List<object> listed = HuskJson.List(given);
            if (listed != null) foreach (object one in listed) if (one is string && ((string)one).Trim().Length > 0 && !found.Contains(((string)one).Trim().ToLowerInvariant())) found.Add(((string)one).Trim().ToLowerInvariant());
            return found;
        }

        // A draft move's files in the order they play, each by the name the page knows it by: wave/in, wave, wave/2, wave/out.
        // His "strip" is its one work when it lists no works.
        private static List<KeyValuePair<string, string>> PartsOf(Dictionary<string, object> move)
        {
            string name = HuskJson.Text(move, "name") ?? "";
            List<KeyValuePair<string, string>> parts = new List<KeyValuePair<string, string>>();
            string stepIn = HuskJson.Text(move, "in"), stepOut = HuskJson.Text(move, "out");
            if (!string.IsNullOrEmpty(stepIn)) parts.Add(new KeyValuePair<string, string>(name + "/in", stepIn));
            List<object> works = HuskJson.List(HuskJson.Get(move, "works"));
            List<string> files = new List<string>();
            if (works != null) foreach (object one in works) if (one is string && ((string)one).Length > 0) files.Add((string)one);
            if (files.Count == 0) files.Add(string.IsNullOrEmpty(HuskJson.Text(move, "strip")) ? name + ".png" : HuskJson.Text(move, "strip"));
            for (int i = 0; i < files.Count; i++) parts.Add(new KeyValuePair<string, string>(i == 0 ? name : name + "/" + (i + 1), files[i]));
            if (!string.IsNullOrEmpty(stepOut)) parts.Add(new KeyValuePair<string, string>(name + "/out", stepOut));
            return parts;
        }

        // The draft file of a move's part by the name the page knows it by, or null when the draft has no such part.
        private static string PartFile(Dictionary<string, object> details, string part)
        {
            int slash = part.IndexOf('/');
            string moveName = slash < 0 ? part : part.Substring(0, slash);
            Dictionary<string, object> move = Listed(details, "moves").Find(one => HuskJson.Text(one as Dictionary<string, object>, "name") == moveName) as Dictionary<string, object>;
            if (move == null) return null;
            KeyValuePair<string, string> found = PartsOf(move).Find(one => one.Key == part);
            return found.Key == null ? null : found.Value;
        }

        // How a picture is opened in their own app; checks swap in a stand-in.
        internal static Action<string> OpenToEdit = delegate(string file) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = file, UseShellExecute = true }); };

        // One of her cells for a strip: her own strip's cell, or a move's.
        private Size ArtCell(string name, Bitmap strip)
        {
            Clip hers = Array.Find(Clip.Every(), one => one.Title == name);
            if (hers != null && hers.Count > 0) return new Size(Math.Max(1, ArtSize("Capri.Sprite." + name + ".png").Width / Math.Max(1, OwnCount(name))), strip.Height);
            return Mods.MoveCell;
        }

        // Her own art's frame count for a strip of hers.
        private int OwnCount(string name)
        {
            Size size = ArtSize("Capri.Sprite." + name + ".png");
            Clip hers = Array.Find(Clip.Every(), one => one.Title == name);
            return hers == null ? 1 : Math.Max(1, Mods.FramesIn(name, size.Width, size.Height, size.Width, size.Height));
        }

        private readonly Dictionary<string, FileSystemWatcher> editWatchers = new Dictionary<string, FileSystemWatcher>();

        // A picture out for editing: when it's saved there, the frame goes back into its cell of the strip (or the strip is
        // taken whole, checked as any strip is), kept in the draft, and rev rises so the page reads it again.
        private void WatchEdit(string file, string name, int frame)
        {
            FileSystemWatcher old;
            if (editWatchers.TryGetValue(file, out old)) { old.EnableRaisingEvents = false; old.Dispose(); }
            FileSystemWatcher watcher = new FileSystemWatcher(Path.GetDirectoryName(file), Path.GetFileName(file)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
            DateTime written = File.GetLastWriteTimeUtc(file);
            watcher.Changed += delegate
            {
                // A picture app writes in steps: read once it has finished and the file is free.
                for (int tries = 0; tries < 20; tries++)
                {
                    System.Threading.Thread.Sleep(150);
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) == written) return;
                        byte[] saved = File.ReadAllBytes(file);
                        written = File.GetLastWriteTimeUtc(file);
                        lock (animGate) { if (TakeEdit(name, frame, saved)) animRev++; }
                        return;
                    }
                    catch (IOException) { }
                }
            };
            watcher.EnableRaisingEvents = true;
            editWatchers[file] = watcher;
        }

        private bool TakeEdit(string name, int frame, byte[] saved)
        {
            Dictionary<string, object> details = DraftDetails();
            byte[] now = StripPng(name);
            if (now == null) return false;
            byte[] made;
            if (frame < 0) made = saved;
            else
                using (MemoryStream was = new MemoryStream(now))
                using (Bitmap strip = new Bitmap(was))
                using (MemoryStream got = new MemoryStream(saved))
                using (Bitmap cell = new Bitmap(got))
                using (Bitmap whole = new Bitmap(strip.Width, strip.Height, PixelFormat.Format32bppArgb))
                {
                    int frames = Math.Max(1, strip.Width / Math.Max(1, ArtCell(name, strip).Width)), cellWidth = strip.Width / frames;
                    if (frame >= frames || cell.Width != cellWidth || cell.Height != strip.Height) { Brain.Log("anim", -1, "An edited frame of " + name + " came back a different size, so it wasn't taken."); return false; }
                    using (Graphics g = Graphics.FromImage(whole))
                    {
                        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                        g.DrawImage(strip, 0, 0, strip.Width, strip.Height);
                        g.DrawImage(cell, frame * cellWidth, 0, cellWidth, strip.Height);
                    }
                    using (MemoryStream png = new MemoryStream()) { whole.Save(png, ImageFormat.Png); made = png.ToArray(); }
                }
            string trouble = AnimChange("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", name } }, made);
            if (trouble != null) { Brain.Log("anim", -1, "An edited " + name + " wasn't taken: " + trouble); return false; }
            return true;
        }

        // Each strip's holds as the draft keeps them in its frames entries, or the worn skin before there is a draft.
        private Dictionary<string, List<object>> HoldsKept()
        {
            Dictionary<string, List<object>> kept = new Dictionary<string, List<object>>();
            string file = Path.Combine(AnimDraft, "skin.json");
            if (!File.Exists(file)) file = SkinFolder == null ? null : Path.Combine(SkinFolder, "skin.json");
            Dictionary<string, object> details = file != null && File.Exists(file) ? HuskJson.Read(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object> : null;
            foreach (object one in (details == null ? null : HuskJson.List(HuskJson.Get(details, "frames"))) ?? new List<object>())
            {
                Dictionary<string, object> entry = one as Dictionary<string, object>;
                List<object> holds = HuskJson.List(HuskJson.Get(entry, "holds"));
                string strip = HuskJson.Text(entry, "strip");
                if (holds != null && !string.IsNullOrEmpty(strip)) kept[strip.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? strip.Substring(0, strip.Length - 4) : strip] = holds;
            }
            return kept;
        }

        // A strip's holds from "1,1,3,1": one count a frame, each 1 to 60, kept in its frames entry; all 1s leave it out.
        private string SetHolds(Dictionary<string, object> details, string name, string given, int frames, double fps)
        {
            string[] cells = given.Split(',');
            if (cells.Length != frames) { animField = "holds"; return "One hold a frame: " + frames + " of them."; }
            List<object> holds = new List<object>();
            bool plain = true;
            foreach (string cell in cells)
            {
                int hold;
                if (!int.TryParse(cell.Trim(), out hold) || hold < 1 || hold > 60) { animField = "holds"; return "Each hold is 1 to 60."; }
                holds.Add(hold);
                if (hold != 1) plain = false;
            }
            List<object> entries = Listed(details, "frames");
            Dictionary<string, object> entry = entries.Find(one => HuskJson.Text(one as Dictionary<string, object>, "strip") == name) as Dictionary<string, object>;
            if (entry == null) { entry = HuskJson.Map("strip", name, "fps", (int)Math.Round(fps)); entries.Add(entry); }
            if (plain) entry.Remove("holds"); else entry["holds"] = holds;
            return null;
        }

        // A move strip's frames from its PNG's size, 0 when there is no file.
        private static int FramesOfPng(string file)
        {
            if (!File.Exists(file)) return 0;
            byte[] head = new byte[24];
            using (FileStream read = File.OpenRead(file)) if (read.Read(head, 0, head.Length) < 24) return 0;
            return Mods.MoveFrames(head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]);
        }

        private string AnimChange(string method, string path, Dictionary<string, string> args, byte[] body)
        {
            animField = null;
            animSaved = null;
            string name;
            args.TryGetValue("name", out name);
            Dictionary<string, object> details = DraftDetails();
            string wearing = WearChange(method, path, args, body);
            if (wearing != NotHere) return wearing;
            if (method == "PUT" && path == "/api/anim/strip")
            {
                if (string.IsNullOrEmpty(name)) { animField = "name"; return "which strip?"; }
                bool hers = Array.Exists(Clip.Every(), one => one.Title == name);
                string partFile = hers ? null : PartFile(details, name);
                bool move = partFile != null;
                if (!hers && !move) { animField = "name"; return "\"" + name + "\" isn't one of her strips or a part of a move in this model pack."; }
                string holdsGiven;
                args.TryGetValue("holds", out holdsGiven);
                if (!string.IsNullOrEmpty(holdsGiven) && (!hers || Array.IndexOf(Mods.FixedFrames, name) >= 0)) { animField = "holds"; return "Holds are for her strips that take a speed of their own."; }
                // Holds alone: the strip as it is now, only how long each frame shows changes.
                if ((body == null || body.Length == 0) && !string.IsNullOrEmpty(holdsGiven))
                {
                    Clip shown = Array.Find(Clip.Every(), one => one.Title == name);
                    byte[] now = StripPng(name);
                    int count = now != null && now.Length >= 24 ? Mods.FramesIn(name, now[16] << 24 | now[17] << 16 | now[18] << 8 | now[19], now[20] << 24 | now[21] << 16 | now[22] << 8 | now[23], ArtSize("Capri.Sprite." + name + ".png").Width, ArtSize("Capri.Sprite." + name + ".png").Height) : shown.Count;
                    string held = SetHolds(details, name, holdsGiven, count, shown.Fps);
                    if (held != null) return held;
                    SaveDetails(details);
                    return null;
                }
                int width, height;
                if (body == null || body.Length < 24 || body[0] != 137 || body[1] != 80) { animField = "png"; return "That isn't a PNG."; }
                width = body[16] << 24 | body[17] << 16 | body[18] << 8 | body[19];
                height = body[20] << 24 | body[21] << 16 | body[22] << 8 | body[23];
                int frames = hers ? Mods.FramesIn(name, width, height, ArtSize("Capri.Sprite." + name + ".png").Width, ArtSize("Capri.Sprite." + name + ".png").Height) : Mods.MoveFrames(width, height);
                if (frames == 0) { animField = "frames"; return hers ? Mods.Misfit(name + ".png", width, height, ArtSize("Capri.Sprite." + name + ".png")) : Mods.MoveMisfit(name + ".png", width, height); }
                string fps;
                int rate = 0;
                if (args.TryGetValue("fps", out fps) && fps.Length > 0 && (!int.TryParse(fps, out rate) || rate < 1 || rate > Mods.FastestFps)) { animField = "fps"; return "A speed from 1 to " + Mods.FastestFps + " frames a second."; }
                if (!string.IsNullOrEmpty(holdsGiven)) { string held = SetHolds(details, name, holdsGiven, frames, rate > 0 ? (double)rate : Array.Find(Clip.Every(), one => one.Title == name).Fps); if (held != null) return held; }
                File.WriteAllBytes(Path.Combine(AnimDraft, hers ? name + ".png" : partFile), body);
                if (hers && rate > 0 && Array.IndexOf(Mods.FixedFrames, name) < 0)
                {
                    List<object> speeds = Listed(details, "frames");
                    speeds.RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "strip") == name);
                    speeds.Add(HuskJson.Map("strip", name, "fps", rate));
                }
                string ofMove = name.IndexOf('/') < 0 ? name : name.Substring(0, name.IndexOf('/'));
                if (move && rate > 0) foreach (object one in Listed(details, "moves")) { Dictionary<string, object> m = one as Dictionary<string, object>; if (HuskJson.Text(m, "name") == ofMove) m["fps"] = rate; }
                SaveDetails(details);
                return null;
            }
            if (method == "PUT" && path == "/api/anim/move")
            {
                Dictionary<string, object> asked = HuskJson.Read(Encoding.UTF8.GetString(body ?? new byte[0])) as Dictionary<string, object>;
                string moveName = asked == null ? "" : HuskJson.Text(asked, "name");
                string trouble = Mods.MoveNameTrouble(moveName);
                if (trouble != null) { animField = "name"; return trouble; }
                object fpsGiven = HuskJson.Get(asked, "fps");
                int rate = Mods.MoveFps;
                HuskNumber number = fpsGiven as HuskNumber;
                if (fpsGiven != null && (number == null || !int.TryParse(number.Text, out rate))) rate = 0;
                if (rate < 1 || rate > Mods.FastestFps) { animField = "fps"; return "A speed from 1 to " + Mods.FastestFps + " frames a second."; }
                List<object> moves = Listed(details, "moves");
                Dictionary<string, object> was = moves.Find(one => HuskJson.Text(one as Dictionary<string, object>, "name") == moveName) as Dictionary<string, object>;
                moves.RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "name") == moveName);
                if (moves.Count >= Mods.MostMoves) { animField = "name"; return "A model pack can add up to " + Mods.MostMoves + " moves."; }
                List<KeyValuePair<string, string>> had = was == null ? new List<KeyValuePair<string, string>>() : PartsOf(was);
                Func<string, bool> has = delegate(string part) { return had.Exists(one => one.Key == part); };
                Func<string, bool, bool> given = delegate(string field, bool otherwise) { object one = HuskJson.Get(asked, field); return one is bool ? (bool)one : otherwise; };
                bool stepIn = given("in", has(moveName + "/in")), stepOut = given("out", has(moveName + "/out")), loops = given("loop", was != null && HuskJson.Get(was, "loop") is bool && (bool)HuskJson.Get(was, "loop"));
                int works = Math.Max(1, had.FindAll(one => !one.Key.EndsWith("/in", StringComparison.Ordinal) && !one.Key.EndsWith("/out", StringComparison.Ordinal)).Count);
                object worksGiven = HuskJson.Get(asked, "works");
                if (worksGiven != null && (!(worksGiven is HuskNumber) || !int.TryParse(((HuskNumber)worksGiven).Text, out works) || works < 1 || works > MostWorks)) { animField = "works"; return "From 1 to " + MostWorks + " works."; }
                // Each part keeps the file it had; a new one is named after the move.
                Func<string, string, string> fileOf = delegate(string part, string fresh) { KeyValuePair<string, string> found = had.Find(one => one.Key == part); return found.Key != null ? found.Value : fresh; };
                List<object> files = new List<object>();
                for (int i = 0; i < works; i++) files.Add(fileOf(i == 0 ? moveName : moveName + "/" + (i + 1), i == 0 ? moveName + ".png" : moveName + "_" + (i + 1) + ".png"));
                Dictionary<string, object> made = HuskJson.Map("name", moveName, "strip", files[0], "fps", rate, "loop", loops);
                if (works > 1) made["works"] = files;
                if (stepIn) made["in"] = fileOf(moveName + "/in", moveName + "_in.png");
                if (stepOut) made["out"] = fileOf(moveName + "/out", moveName + "_out.png");
                List<string> when = WhenOf(HuskJson.Get(asked, "when") != null ? asked : was);
                string unknown = when.Find(state => Array.IndexOf(MoveWhen, state) < 0);
                if (unknown != null) { animField = "when"; return "When it plays is any of: " + string.Join(", ", MoveWhen) + "."; }
                if (when.Count > 0) made["when"] = when.ConvertAll(state => (object)state);
                string mode = HuskJson.Get(asked, "mode") != null ? HuskJson.Text(asked, "mode") ?? "" : was == null ? "" : HuskJson.Text(was, "mode") ?? "";
                if (mode.Length > 0 && mode != "override" && mode != "rotation") { animField = "mode"; return "Override or rotation."; }
                if (mode.Length > 0) made["mode"] = mode;
                moves.Add(made);
                // A part let go of takes its file with it.
                List<KeyValuePair<string, string>> kept = PartsOf(made);
                foreach (KeyValuePair<string, string> part in had)
                    if (!kept.Exists(one => one.Value == part.Value) && File.Exists(Path.Combine(AnimDraft, part.Value))) File.Delete(Path.Combine(AnimDraft, part.Value));
                SaveDetails(details);
                return null;
            }
            if (method == "DELETE" && path == "/api/anim/move")
            {
                Dictionary<string, object> gone = Listed(details, "moves").Find(one => HuskJson.Text(one as Dictionary<string, object>, "name") == name) as Dictionary<string, object>;
                if (gone == null) { animField = "name"; return "No move called " + name + "."; }
                Listed(details, "moves").Remove(gone);
                // Every file of its chain goes with it.
                foreach (KeyValuePair<string, string> part in PartsOf(gone)) if (File.Exists(Path.Combine(AnimDraft, part.Value))) File.Delete(Path.Combine(AnimDraft, part.Value));
                SaveDetails(details);
                return null;
            }
            if (method == "POST" && (path == "/api/anim/own" || path == "/api/anim/undo"))
            {
                if (string.IsNullOrEmpty(name) || !Array.Exists(Clip.Every(), one => one.Title == name)) { animField = "name"; return "\"" + name + "\" isn't one of her strips."; }
                string art = Path.Combine(AnimDraft, name + ".png"), worn = SkinFolder == null ? null : Path.Combine(SkinFolder, name + ".png");
                if (File.Exists(art)) File.Delete(art);
                // Undo puts the worn skin's strip back; Her own leaves her art.
                if (path == "/api/anim/undo" && worn != null && File.Exists(worn)) File.Copy(worn, art, true);
                if (path == "/api/anim/own") Listed(details, "frames").RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "strip") == name);
                SaveDetails(details);
                return null;
            }
            if (method == "POST" && path == "/api/anim/edit-in")
            {
                // A frame, or the whole strip, opened in their own picture app; a save there comes back into the draft.
                bool whole = args.ContainsKey("whole") && args["whole"] == "1";
                string frameGiven;
                int frame = 0;
                if (!whole && (!args.TryGetValue("frame", out frameGiven) || !int.TryParse(frameGiven, out frame) || frame < 0)) { animField = "frame"; return "Which frame?"; }
                byte[] png = string.IsNullOrEmpty(name) ? null : StripPng(name);
                if (png == null) { animField = "name"; return "No strip called " + name + "."; }
                string folder = Path.Combine(sidesData ?? Path.GetTempPath(), "anim-edit");
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, Regex.Replace(name, "[^A-Za-z0-9_]+", "_") + (whole ? "" : "-frame-" + (frame + 1)) + ".png");
                using (MemoryStream read = new MemoryStream(png))
                using (Bitmap strip = new Bitmap(read))
                {
                    int frames = Math.Max(1, strip.Width / Math.Max(1, ArtCell(name, strip).Width));
                    if (!whole && frame >= frames) { animField = "frame"; return "The strip has " + frames + " frames."; }
                    int cellWidth = strip.Width / frames;
                    using (Bitmap part = whole ? new Bitmap(strip) : strip.Clone(new Rectangle(frame * cellWidth, 0, cellWidth, strip.Height), PixelFormat.Format32bppArgb))
                        part.Save(file, ImageFormat.Png);
                }
                WatchEdit(file, name, whole ? -1 : frame);
                OpenToEdit(file);
                return null;
            }
            if (method == "POST" && (path == "/api/anim/save" || path == "/api/anim/wear"))
            {
                Dictionary<string, object> asked = HuskJson.Read(Encoding.UTF8.GetString(body ?? new byte[0])) as Dictionary<string, object>;
                string skinName = asked == null ? "" : HuskJson.Text(asked, "skinName").Trim();
                if (skinName.Length == 0) skinName = HuskJson.Text(details, "name");
                string id = Regex.Replace(skinName.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
                if (id.Length == 0) { animField = "skinName"; return "Give the model pack a name."; }
                details["name"] = skinName;
                details["id"] = id;
                details["format"] = 1;
                SaveDetails(details);
                string made = Path.Combine(sidesData ?? Path.GetTempPath(), "skins-made");
                Directory.CreateDirectory(made);
                string file = Path.Combine(made, id + Mods.SkinExtension);
                if (File.Exists(file)) File.Delete(file);
                using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                    foreach (string one in Directory.GetFiles(AnimDraft))
                        zip.CreateEntryFromFile(one, Path.GetFileName(one));
                animSaved = file;
                if (path == "/api/anim/wear")
                {
                    string worn = file;
                    // Wear it: taken in as a model pack offered, then worn.
                    try { Invoke((Action)delegate { Mod taken = ModList.Import(worn, null); if (taken != null && !taken.File.Accessory) ModList.Wear(taken.File.Id); }); }
                    catch (ModException error) { animField = "png"; return error.Message; }
                    Directory.Delete(AnimDraft, true);
                }
                return null;
            }
            return NotHere;
        }

        private static PlannerHost.Reply AnimJson(int status, object value)
        {
            return new PlannerHost.Reply { Status = status, Body = Encoding.UTF8.GetBytes(HuskJson.Write(value)) };
        }

        // The skin she has on: its name, every strip of hers with its frames and fps (her own art where it has none),
        // and its moves; rev rises whenever her art changes.
        private Dictionary<string, object> AnimSkin()
        {
            string skin = SkinFolder;
            Dictionary<string, List<object>> kept = HoldsKept();
            List<object> strips = new List<object>();
            foreach (Clip one in Clip.Every())
            {
                string named = one.Title;
                bool own = skin == null || !File.Exists(Path.Combine(skin, named + ".png"));
                List<object> held;
                strips.Add(HuskJson.Map("name", named, "frames", one.Count, "fps", one.Fps, "own", own, "holds", kept.TryGetValue(named, out held) ? held : null));
            }
            List<object> moves = new List<object>();
            foreach (Mods.SkinMove move in Mods.MovesNow)
            {
                List<object> works = new List<object>();
                Dictionary<string, object> frames = new Dictionary<string, object>();
                for (int w = 0; w < move.Works.Count; w++) { string part = w == 0 ? move.Name : move.Name + "/" + (w + 1); works.Add(part); frames[part] = move.Works[w].Value; }
                if (move.In.Key != null) frames[move.Name + "/in"] = move.In.Value;
                if (move.Out.Key != null) frames[move.Name + "/out"] = move.Out.Value;
                moves.Add(HuskJson.Map("name", move.Name, "in", move.In.Key != null ? move.Name + "/in" : null, "works", works, "out", move.Out.Key != null ? move.Name + "/out" : null,
                    "fps", move.Fps, "loop", move.Loop, "frames", move.Frames, "parts", frames, "when", new List<object>(move.When ?? new string[0]), "mode", move.Rotation ? "rotation" : "override"));
            }
            // The draft's moves too, over the worn skin's of the same name, so a new move shows before it's worn.
            string draftFile = Path.Combine(AnimDraft, "skin.json");
            Dictionary<string, object> draft = File.Exists(draftFile) ? HuskJson.Read(File.ReadAllText(draftFile, Encoding.UTF8)) as Dictionary<string, object> : null;
            foreach (object one in (draft == null ? null : HuskJson.List(HuskJson.Get(draft, "moves"))) ?? new List<object>())
            {
                Dictionary<string, object> drafted = one as Dictionary<string, object>;
                string moveName = HuskJson.Text(drafted, "name");
                if (string.IsNullOrEmpty(moveName)) continue;
                moves.RemoveAll(other => HuskJson.Text(other as Dictionary<string, object>, "name") == moveName);
                Dictionary<string, object> frames = new Dictionary<string, object>();
                List<object> works = new List<object>();
                string stepIn = null, stepOut = null;
                foreach (KeyValuePair<string, string> part in PartsOf(drafted))
                {
                    frames[part.Key] = FramesOfPng(Path.Combine(AnimDraft, part.Value));
                    if (part.Key.EndsWith("/in", StringComparison.Ordinal)) stepIn = part.Key;
                    else if (part.Key.EndsWith("/out", StringComparison.Ordinal)) stepOut = part.Key;
                    else works.Add(part.Key);
                }
                int rate = Mods.MoveFps;
                HuskNumber fps = HuskJson.Get(drafted, "fps") as HuskNumber;
                if (fps != null) int.TryParse(fps.Text, out rate);
                object loop = HuskJson.Get(drafted, "loop");
                List<string> when = WhenOf(drafted);
                moves.Add(HuskJson.Map("name", moveName, "in", stepIn, "works", works, "out", stepOut, "fps", rate, "loop", loop is bool && (bool)loop, "frames", frames[moveName], "draft", true,
                    "parts", frames, "when", when.ConvertAll(state => (object)state), "mode", HuskJson.Text(drafted, "mode") ?? "override"));
            }
            List<Mod> stack = ModList == null ? new List<Mod>() : ModList.SkinStack;
            string name = stack.Count == 0 ? "Her own" : stack[stack.Count - 1].File.Name;
            return HuskJson.Map("rev", Clip.ArtVersion, "name", name, "strips", strips, "moves", moves);
        }

        // The zoom of the editor's window, set as it opens; her keys on the page are drawn at it.
        internal float AnimZoom = 1;

        // Her look for the page (plan 4.B.7): every colour of her palette as it shows now, theirs over the look, and her
        // keys' size at the editor's zoom, so a change in her Mainframe changes the page.
        private Dictionary<string, object> AnimStyle()
        {
            Dictionary<string, object> palette = new Dictionary<string, object>();
            string[] names = Neon.Names;
            Color[] shown = Neon.Effective();
            for (int one = 0; one < names.Length && one < shown.Length; one++) palette[names[one]] = "#" + shown[one].R.ToString("x2") + shown[one].G.ToString("x2") + shown[one].B.ToString("x2");
            return HuskJson.Map("palette", palette, "key", HuskJson.Map("height", 22, "cut", 5, "rim", 1, "pt", 9, "gap", 8), "zoom", Math.Round(AnimZoom, 3));
        }

        // A strip as it draws now, as PNG: the skin's, or hers.
        // Her strip, a move's name, or one of a move's parts (wave/in, wave/2, wave/out).
        private static bool StripName(string name)
        {
            if (Array.Exists(Clip.Every(), one => one.Title == name)) return true;
            string[] two = (name ?? "").Split('/');
            return two.Length <= 2 && Mods.MoveNameTrouble(two[0]) == null && (two.Length == 1 || Regex.IsMatch(two[1], "^(in|out|[2-8])$"));
        }

        private byte[] StripPng(string name)
        {
            // Only her strips, a move's name and its parts' names are read, never a path given in their place.
            if (!StripName(name)) return null;
            string drafted = Path.Combine(AnimDraft, name + ".png");
            // Not under the gate: this runs on her window's thread, which Wear waits on while holding it. A draft taken away
            // between the look and the read falls back to the strip as it draws.
            try
            {
                if (File.Exists(drafted)) return File.ReadAllBytes(drafted);
                string draftJson = Path.Combine(AnimDraft, "skin.json");
                Dictionary<string, object> details = File.Exists(draftJson) ? HuskJson.Read(File.ReadAllText(draftJson, Encoding.UTF8)) as Dictionary<string, object> : null;
                string part = details == null ? null : PartFile(details, name);
                if (part != null && File.Exists(Path.Combine(AnimDraft, part))) return File.ReadAllBytes(Path.Combine(AnimDraft, part));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Clip found = Array.Find(Clip.Every(), one => one.Title == name) ?? MoveClip(name);
            if (found == null) return null;
            Bitmap art = found.Strip;
            if (art == null) return null;
            using (MemoryStream png = new MemoryStream())
            {
                art.Save(png, ImageFormat.Png);
                return png.ToArray();
            }
        }

#if CHECKS
        // The skin call lists her strips with frames and fps and the worn skin's moves; the strip call gives a PNG of a strip
        // and refuses one that isn't there; anything else under /api/anim/ isn't here.
        private void SmokeAnimApi(List<string> checks)
        {
            List<string> wrong = new List<string>();
            PlannerHost.Reply skin = AnimCall("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]);
            string text = Encoding.UTF8.GetString(skin.Body);
            if (skin.Status != 200 || text.IndexOf("\"strips\"", StringComparison.Ordinal) < 0 || text.IndexOf("\"name\":\"idle\"", StringComparison.Ordinal) < 0 || text.IndexOf("\"moves\"", StringComparison.Ordinal) < 0 || text.IndexOf("\"rev\"", StringComparison.Ordinal) < 0)
                wrong.Add("the skin call: " + skin.Status + " " + (text.Length > 200 ? text.Substring(0, 200) : text));
            PlannerHost.Reply strip = AnimCall("GET", "/api/anim/strip", new Dictionary<string, string> { { "name", "idle" } }, new byte[0]);
            if (strip.Status != 200 || strip.Type != "image/png" || strip.Body.Length < 8 || strip.Body[1] != 'P') wrong.Add("the idle strip didn't come as a PNG: " + strip.Status + " " + strip.Type);
            if (AnimCall("GET", "/api/anim/strip", new Dictionary<string, string> { { "name", "no_such_strip" } }, new byte[0]).Status != 404) wrong.Add("a strip that isn't there wasn't refused");
            if (AnimCall("GET", "/api/anim/strip", new Dictionary<string, string>(), new byte[0]).Status != 400) wrong.Add("a strip call with no name wasn't refused");
            // A picture beside the draft, asked for by a path up out of it or by its whole path: neither is read.
            string outside = Path.Combine(Path.GetDirectoryName(AnimDraft), "outside-strip.png");
            File.WriteAllBytes(outside, strip.Body);
            try
            {
                foreach (string reached in new[] { ".." + Path.DirectorySeparatorChar + "outside-strip", outside.Substring(0, outside.Length - 4) })
                    if (AnimCall("GET", "/api/anim/strip", new Dictionary<string, string> { { "name", reached } }, new byte[0]).Status != 404) wrong.Add("a picture outside the draft was read by its path");
            }
            finally { File.Delete(outside); }
            if (AnimCall("GET", "/api/anim/nothing", new Dictionary<string, string>(), new byte[0]).Status != 404) wrong.Add("an unknown call wasn't refused");
            string style = Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/style", new Dictionary<string, string>(), new byte[0]).Body);
            string rose = "\"rose\":\"#" + Neon.Shown("rose").R.ToString("x2") + Neon.Shown("rose").G.ToString("x2") + Neon.Shown("rose").B.ToString("x2") + "\"";
            if (style.IndexOf(rose, StringComparison.Ordinal) < 0 || style.IndexOf("\"cut\":5", StringComparison.Ordinal) < 0) wrong.Add("the style call didn't give her palette and keys: " + (style.Length > 200 ? style.Substring(0, 200) : style));
            // The writing calls: a strip and a move into the draft, a stale rev and a misfit strip refused, Her own, and a save
            // that packs a skin which wears with its move.
            Mod made = null;
            try
            {
                if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true);
                Func<string, int, byte[]> made8 = delegate(string unused, int count)
                {
                    System.Drawing.Size cell = Mods.MoveCell;
                    using (Bitmap art = new Bitmap(cell.Width * count, cell.Height, PixelFormat.Format32bppArgb))
                    using (MemoryStream png = new MemoryStream()) { using (Graphics g = Graphics.FromImage(art)) g.Clear(Color.FromArgb(255, 200, 0, 200)); art.Save(png, ImageFormat.Png); return png.ToArray(); }
                };
                Func<string, string, Dictionary<string, string>, byte[], PlannerHost.Reply> call = delegate(string verb, string where, Dictionary<string, string> given, byte[] sent) { return AnimCall(verb, where, given, sent); };
                Func<int> revNow = delegate { string t = Encoding.UTF8.GetString(call("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body); Match m = Regex.Match(t, "\"rev\":(\\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) : -1; };
                int at = revNow();
                PlannerHost.Reply putIdle = call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "idle" }, { "fps", "15" }, { "rev", at.ToString() } }, made8("idle", 8));
                if (putIdle.Status != 200) wrong.Add("an 8-frame idle wasn't taken: " + Encoding.UTF8.GetString(putIdle.Body));
                if (call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "idle" }, { "rev", at.ToString() } }, made8("idle", 8)).Status != 409) wrong.Add("a stale revision wasn't refused");
                at = revNow();
                if (call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "idle" }, { "rev", at.ToString() } }, made8("idle", Mods.MostFrames + 1)).Status != 400) wrong.Add("241 frames weren't refused");
                // Holds: kept and listed, one a frame; a wrong count and her fixed strips refused; all 1s take them out again.
                Func<string, string, PlannerHost.Reply> putHolds = delegate(string stripName, string holds) { return call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", stripName }, { "holds", holds }, { "rev", revNow().ToString() } }, new byte[0]); };
                PlannerHost.Reply held = putHolds("idle", "1,1,3,1,1,1,1,2");
                string heldList = Encoding.UTF8.GetString(call("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body);
                PlannerHost.Reply miscounted = putHolds("idle", "1,2"), mouthHeld = putHolds("mouth", "2,2,2,2,2");
                if (held.Status != 200 || !Regex.IsMatch(heldList, "\\{\"name\":\"idle\"[^}]*\"holds\":\\[1,1,3,1,1,1,1,2\\]") || miscounted.Status != 400 || Encoding.UTF8.GetString(miscounted.Body).IndexOf("\"field\":\"holds\"", StringComparison.Ordinal) < 0 || mouthHeld.Status != 400)
                    wrong.Add("holds weren't kept and listed, or a wrong one was taken: " + Encoding.UTF8.GetString(held.Body) + " / " + Encoding.UTF8.GetString(miscounted.Body));
                putHolds("idle", "1,1,1,1,1,1,1,1");
                if (File.ReadAllText(Path.Combine(AnimDraft, "skin.json")).IndexOf("\"holds\"", StringComparison.Ordinal) >= 0) wrong.Add("all 1s left holds in skin.json");
                at = revNow();
                // Edit in: a frame out at her cell's size, a save there taken back into its own cell and rev raised; the whole
                // strip out at its size; a frame past its end refused.
                Action<string> openWas = OpenToEdit;
                string opened = null;
                try
                {
                    OpenToEdit = delegate(string file) { opened = file; };
                    int before = revNow();
                    PlannerHost.Reply editFrame = call("POST", "/api/anim/edit-in", new Dictionary<string, string> { { "name", "idle" }, { "frame", "2" }, { "rev", before.ToString() } }, new byte[0]);
                    Size cellSize = Size.Empty;
                    if (opened != null && File.Exists(opened))
                    {
                        Bitmap edited;
                        using (Bitmap cell = new Bitmap(opened)) { cellSize = cell.Size; edited = new Bitmap(cell.Width, cell.Height, PixelFormat.Format32bppArgb); }
                        using (edited)
                        {
                            using (Graphics g = Graphics.FromImage(edited)) g.Clear(Color.FromArgb(255, 0, 255, 0));
                            System.Threading.Thread.Sleep(50);
                            edited.Save(opened, ImageFormat.Png);
                        }
                    }
                    int after = before;
                    for (int i = 0; i < 100 && after <= before + 1; i++) { System.Threading.Thread.Sleep(50); after = revNow(); }
                    Color third = Color.Empty, first = Color.Empty;
                    using (Bitmap kept = new Bitmap(new MemoryStream(File.ReadAllBytes(Path.Combine(AnimDraft, "idle.png")))))
                    {
                        int w = kept.Width / 8;
                        third = kept.GetPixel(2 * w + w / 2, kept.Height / 2);
                        first = kept.GetPixel(w / 2, kept.Height / 2);
                    }
                    PlannerHost.Reply editWhole = call("POST", "/api/anim/edit-in", new Dictionary<string, string> { { "name", "idle" }, { "whole", "1" }, { "rev", revNow().ToString() } }, new byte[0]);
                    int wholeWidth = 0;
                    if (opened != null && File.Exists(opened)) using (Bitmap whole = new Bitmap(new MemoryStream(File.ReadAllBytes(opened)))) wholeWidth = whole.Width;
                    PlannerHost.Reply pastEnd = call("POST", "/api/anim/edit-in", new Dictionary<string, string> { { "name", "idle" }, { "frame", "8" }, { "rev", revNow().ToString() } }, new byte[0]);
                    if (editFrame.Status != 200 || cellSize.Width != Mods.MoveCell.Width || after <= before + 1 || third.ToArgb() != Color.FromArgb(255, 0, 255, 0).ToArgb() || first.ToArgb() == third.ToArgb()
                        || editWhole.Status != 200 || wholeWidth != Mods.MoveCell.Width * 8 || pastEnd.Status != 400)
                        wrong.Add("Edit in didn't open a frame at her cell's size and take its save back into that cell: " + editFrame.Status + ", cell " + cellSize + ", rev " + before + " to " + after + ", frame 3 " + third + ", whole " + wholeWidth + ", past its end " + pastEnd.Status);
                }
                finally { OpenToEdit = openWas; foreach (FileSystemWatcher watcher in editWatchers.Values) watcher.Dispose(); editWatchers.Clear(); }
                at = revNow();
                PlannerHost.Reply putMove = call("PUT", "/api/anim/move", new Dictionary<string, string> { { "rev", at.ToString() } }, Encoding.UTF8.GetBytes("{\"name\":\"test_bow\",\"fps\":10,\"loop\":false}"));
                at = revNow();
                PlannerHost.Reply putBow = call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "test_bow" }, { "rev", at.ToString() } }, made8("bow", 6));
                if (putMove.Status != 200 || putBow.Status != 200) wrong.Add("a move and its strip weren't taken: " + Encoding.UTF8.GetString(putBow.Body));
                string listed = Encoding.UTF8.GetString(call("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body);
                if (!Regex.IsMatch(listed, "\\{\"name\":\"test_bow\"[^}]*\"frames\":6[^}]*\"draft\":true")) wrong.Add("the skin call didn't list the draft's move with its frames: " + (listed.Length > 300 ? listed.Substring(listed.Length - 300) : listed));
                // A move's chain: a step in, two works and a step out, when it plays and how; a strip for its step in; a later
                // change of one field keeps its parts; parts let go of take their files; a state she hasn't refused.
                Func<string, PlannerHost.Reply> putMoveJson = delegate(string json) { return call("PUT", "/api/anim/move", new Dictionary<string, string> { { "rev", revNow().ToString() } }, Encoding.UTF8.GetBytes(json)); };
                Func<string, string> moveListed = delegate(string named) { string all = Encoding.UTF8.GetString(call("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body); int from = all.IndexOf("{\"name\":\"" + named + "\"", StringComparison.Ordinal); return from < 0 ? "" : all.Substring(from, Math.Min(600, all.Length - from)); };
                PlannerHost.Reply chained = putMoveJson("{\"name\":\"test_fight\",\"fps\":12,\"in\":true,\"out\":true,\"works\":2,\"when\":[\"music\",\"idle\"],\"mode\":\"rotation\"}");
                PlannerHost.Reply stepIn = call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "test_fight/in" }, { "rev", revNow().ToString() } }, made8("in", 3));
                string fight = moveListed("test_fight");
                if (chained.Status != 200 || stepIn.Status != 200 || fight.IndexOf("\"in\":\"test_fight/in\"", StringComparison.Ordinal) < 0 || fight.IndexOf("\"works\":[\"test_fight\",\"test_fight/2\"]", StringComparison.Ordinal) < 0
                    || fight.IndexOf("\"out\":\"test_fight/out\"", StringComparison.Ordinal) < 0 || fight.IndexOf("\"test_fight/in\":3", StringComparison.Ordinal) < 0 || fight.IndexOf("\"when\":[\"music\",\"idle\"]", StringComparison.Ordinal) < 0
                    || fight.IndexOf("\"mode\":\"rotation\"", StringComparison.Ordinal) < 0 || !File.Exists(Path.Combine(AnimDraft, "test_fight_in.png")))
                    wrong.Add("a chained move wasn't taken with its parts: " + Encoding.UTF8.GetString(stepIn.Body) + " / " + fight);
                PlannerHost.Reply loopOnly = putMoveJson("{\"name\":\"test_fight\",\"fps\":12,\"loop\":true}");
                fight = moveListed("test_fight");
                if (loopOnly.Status != 200 || fight.IndexOf("\"in\":\"test_fight/in\"", StringComparison.Ordinal) < 0 || fight.IndexOf("\"loop\":true", StringComparison.Ordinal) < 0 || fight.IndexOf("\"mode\":\"rotation\"", StringComparison.Ordinal) < 0)
                    wrong.Add("changing one field of a move lost its parts: " + fight);
                PlannerHost.Reply fewer = putMoveJson("{\"name\":\"test_fight\",\"fps\":12,\"in\":false,\"works\":1}");
                fight = moveListed("test_fight");
                if (fewer.Status != 200 || File.Exists(Path.Combine(AnimDraft, "test_fight_in.png")) || fight.IndexOf("test_fight/in", StringComparison.Ordinal) >= 0 || fight.IndexOf("test_fight/2", StringComparison.Ordinal) >= 0)
                    wrong.Add("a part let go of kept its file or stayed listed: " + fight);
                PlannerHost.Reply badWhen = putMoveJson("{\"name\":\"test_fight\",\"fps\":12,\"when\":\"swimming\"}");
                if (badWhen.Status != 400 || Encoding.UTF8.GetString(badWhen.Body).IndexOf("\"field\":\"when\"", StringComparison.Ordinal) < 0) wrong.Add("a state she hasn't wasn't refused: " + Encoding.UTF8.GetString(badWhen.Body));
                PlannerHost.Reply dropped = call("DELETE", "/api/anim/move", new Dictionary<string, string> { { "name", "test_fight" }, { "rev", revNow().ToString() } }, new byte[0]);
                if (dropped.Status != 200 || File.Exists(Path.Combine(AnimDraft, "test_fight_out.png")) || moveListed("test_fight").Length > 0) wrong.Add("deleting a move left its files or its listing");
                at = revNow();
                PlannerHost.Reply wear = call("POST", "/api/anim/wear", new Dictionary<string, string> { { "rev", at.ToString() } }, Encoding.UTF8.GetBytes("{\"skinName\":\"Anim Check\"}"));
                RebuildMoves();
                made = ModList.All.Find(one => one.File.Id == "anim-check");
                if (wear.Status != 200 || made == null || !made.On || MoveClip("test_bow") == null || Directory.Exists(AnimDraft)) wrong.Add("wearing the draft didn't install its skin with its move: " + Encoding.UTF8.GetString(wear.Body));
            }
            catch (Exception error) { wrong.Add(error.GetType().Name + ": " + error.Message); }
            finally
            {
                try { if (made != null) ModList.Remove(made); } catch (Exception) { }
                try { if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true); } catch (Exception) { }
                RebuildMoves();
            }
            if (wrong.Count > 0) throw new Exception("The animation editor's calls: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the animation editor's calls: the skin lists her strips with frames and fps, its moves and a revision; the style gives her palette and her keys' size; a chained move with its step in, works, step out, when and mode, kept across a change of one field and its parts' files gone with them, a move in the draft is listed before it's worn; a strip comes as a PNG; a missing or unnamed strip, a path out of the draft and an unknown call are refused; a strip and a move go into the draft, a stale revision and 241 frames are refused, and wearing the draft installs its skin with its move");
        }
#endif
    }
}
