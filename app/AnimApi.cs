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
                    if (one.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(one) == "skin.json") File.Copy(one, Path.Combine(AnimDraft, Path.GetFileName(one)), true);
            read = File.Exists(file) ? HuskJson.Read(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object> : null;
            return read ?? HuskJson.Map("format", 1, "id", "my-skin", "name", "My skin");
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

        private string AnimChange(string method, string path, Dictionary<string, string> args, byte[] body)
        {
            animField = null;
            animSaved = null;
            string name;
            args.TryGetValue("name", out name);
            Dictionary<string, object> details = DraftDetails();
            if (method == "PUT" && path == "/api/anim/strip")
            {
                if (string.IsNullOrEmpty(name)) { animField = "name"; return "which strip?"; }
                bool hers = Array.Exists(Clip.Every(), one => one.Title == name);
                bool move = Listed(details, "moves").Exists(one => HuskJson.Text(one as Dictionary<string, object>, "name") == name);
                if (!hers && !move) { animField = "name"; return "\"" + name + "\" isn't one of her strips or a move in this skin."; }
                int width, height;
                if (body == null || body.Length < 24 || body[0] != 137 || body[1] != 80) { animField = "png"; return "That isn't a PNG."; }
                width = body[16] << 24 | body[17] << 16 | body[18] << 8 | body[19];
                height = body[20] << 24 | body[21] << 16 | body[22] << 8 | body[23];
                int frames = hers ? Mods.FramesIn(name, width, height, ArtSize("Capri.Sprite." + name + ".png").Width, ArtSize("Capri.Sprite." + name + ".png").Height) : Mods.MoveFrames(width, height);
                if (frames == 0) { animField = "frames"; return hers ? Mods.Misfit(name + ".png", width, height, ArtSize("Capri.Sprite." + name + ".png")) : Mods.MoveMisfit(name + ".png", width, height); }
                string fps;
                int rate = 0;
                if (args.TryGetValue("fps", out fps) && fps.Length > 0 && (!int.TryParse(fps, out rate) || rate < 1 || rate > Mods.FastestFps)) { animField = "fps"; return "A speed from 1 to " + Mods.FastestFps + " frames a second."; }
                File.WriteAllBytes(Path.Combine(AnimDraft, name + ".png"), body);
                if (hers && rate > 0 && Array.IndexOf(Mods.FixedFrames, name) < 0)
                {
                    List<object> speeds = Listed(details, "frames");
                    speeds.RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "strip") == name);
                    speeds.Add(HuskJson.Map("strip", name, "fps", rate));
                }
                if (move && rate > 0) foreach (object one in Listed(details, "moves")) { Dictionary<string, object> m = one as Dictionary<string, object>; if (HuskJson.Text(m, "name") == name) m["fps"] = rate; }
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
                moves.RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "name") == moveName);
                if (moves.Count >= Mods.MostMoves) { animField = "name"; return "A skin can add up to " + Mods.MostMoves + " moves."; }
                moves.Add(HuskJson.Map("name", moveName, "strip", moveName + ".png", "fps", rate, "loop", HuskJson.Get(asked, "loop") is bool && (bool)HuskJson.Get(asked, "loop")));
                SaveDetails(details);
                return null;
            }
            if (method == "DELETE" && path == "/api/anim/move")
            {
                if (Listed(details, "moves").RemoveAll(one => HuskJson.Text(one as Dictionary<string, object>, "name") == name) == 0) { animField = "name"; return "No move called " + name + "."; }
                string art = Path.Combine(AnimDraft, (name ?? "") + ".png");
                if (File.Exists(art)) File.Delete(art);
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
            if (method == "POST" && (path == "/api/anim/save" || path == "/api/anim/wear"))
            {
                Dictionary<string, object> asked = HuskJson.Read(Encoding.UTF8.GetString(body ?? new byte[0])) as Dictionary<string, object>;
                string skinName = asked == null ? "" : HuskJson.Text(asked, "skinName").Trim();
                if (skinName.Length == 0) skinName = HuskJson.Text(details, "name");
                string id = Regex.Replace(skinName.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
                if (id.Length == 0) { animField = "skinName"; return "Give the skin a name."; }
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
                    try { Invoke((Action)delegate { ModList.Import(worn, null); }); }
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
            List<object> strips = new List<object>();
            foreach (Clip one in Clip.Every())
            {
                string named = one.Title;
                bool own = skin == null || !File.Exists(Path.Combine(skin, named + ".png"));
                strips.Add(HuskJson.Map("name", named, "frames", one.Count, "fps", one.Fps, "own", own));
            }
            List<object> moves = new List<object>();
            foreach (Mods.SkinMove move in Mods.MovesNow)
                moves.Add(HuskJson.Map("name", move.Name, "works", new List<object> { move.Name }, "fps", move.Fps, "loop", move.Loop, "frames", move.Frames));
            List<Mod> stack = ModList == null ? new List<Mod>() : ModList.SkinStack;
            string name = stack.Count == 0 ? "Her own" : stack[stack.Count - 1].File.Name;
            return HuskJson.Map("rev", Clip.ArtVersion, "name", name, "strips", strips, "moves", moves);
        }

        // A strip as it draws now, as PNG: the skin's, or hers.
        private byte[] StripPng(string name)
        {
            // Only her strips and a move's name are read, never a path given in their place.
            if (!Array.Exists(Clip.Every(), one => one.Title == name) && Mods.MoveNameTrouble(name) != null) return null;
            string drafted = Path.Combine(AnimDraft, name + ".png");
            // Not under the gate: this runs on her window's thread, which Wear waits on while holding it. A draft taken away
            // between the look and the read falls back to the strip as it draws.
            try { if (File.Exists(drafted)) return File.ReadAllBytes(drafted); }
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
                PlannerHost.Reply putMove = call("PUT", "/api/anim/move", new Dictionary<string, string> { { "rev", at.ToString() } }, Encoding.UTF8.GetBytes("{\"name\":\"test_bow\",\"fps\":10,\"loop\":false}"));
                at = revNow();
                PlannerHost.Reply putBow = call("PUT", "/api/anim/strip", new Dictionary<string, string> { { "name", "test_bow" }, { "rev", at.ToString() } }, made8("bow", 6));
                if (putMove.Status != 200 || putBow.Status != 200) wrong.Add("a move and its strip weren't taken: " + Encoding.UTF8.GetString(putBow.Body));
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
            checks.Add("PASS the animation editor's calls (chapter 49): the skin lists her strips with frames and fps, its moves and a revision; a strip comes as a PNG; a missing or unnamed strip, a path out of the draft and an unknown call are refused; a strip and a move go into the draft, a stale revision and 241 frames are refused, and wearing the draft installs its skin with its move");
        }
#endif
    }
}
