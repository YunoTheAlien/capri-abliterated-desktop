using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // The animation editor's Anchors and Layers: a body's pins per strip and frame (anchors.json) and what is worn on them
    // (wear.json, wear- pictures), kept in the editor's draft, and a strip previewed with them on (Wear.Compose).
    internal sealed partial class Companion
    {
        internal const int WearLargest = 4096;
        private static readonly Regex PinName = new Regex(@"\A[a-z0-9][a-z0-9 _-]{0,31}\z", RegexOptions.CultureInvariant);

        // Read calls: the draft's anchors and wear, a wear picture, and a strip with what is worn put on it.
        private PlannerHost.Reply WearCall(string path, Dictionary<string, string> args)
        {
            string name;
            args.TryGetValue("name", out name);
            if (path == "/api/anim/anchors") lock (animGate) return Raw(Wear.Text(DraftAnchors()));
            if (path == "/api/anim/wear") lock (animGate) return Raw(Wear.Text(DraftWear()));
            if (path == "/api/anim/wear-picture")
            {
                if (name == null || !Mods.WearPicture.IsMatch(name)) return AnimJson(400, HuskJson.Map("error", "which picture?", "field", "name"));
                string file = WearFile(name);
                return file == null ? AnimJson(404, HuskJson.Map("error", "no picture called " + name)) : new PlannerHost.Reply { Type = "image/png", Body = File.ReadAllBytes(file) };
            }
            if (path == "/api/anim/worn")
            {
                if (string.IsNullOrEmpty(name)) return AnimJson(400, HuskJson.Map("error", "which strip?", "field", "name"));
                byte[] png = (byte[])Invoke((Func<byte[]>)delegate { return StripPng(name); });
                if (png == null) return AnimJson(404, HuskJson.Map("error", "no strip called " + name));
                bool flipped = args.ContainsKey("flipped") && args["flipped"] == "1";
                WearAnchors anchors;
                WearList list;
                lock (animGate) { anchors = DraftAnchors(); list = DraftWear(); }
                // Items whose layer is switched off on the timeline, by slot, left off the picture.
                string hide;
                if (list != null && list.Items != null && args.TryGetValue("hide", out hide) && !string.IsNullOrEmpty(hide))
                {
                    List<string> off = new List<string>(hide.Split(','));
                    list = new WearList { Format = list.Format, Items = Array.FindAll(list.Items, one => one != null && !off.Contains(one.Slot)) };
                }
                byte[] worn = WornPng(png, name, flipped, anchors, list, WearFile, CellWidthOf(name, png));
                return new PlannerHost.Reply { Type = "image/png", Body = worn ?? png };
            }
            return null;
        }

        // A strip's cell width: her own strip's cells, as she wears it (Worn), or a move's from its picture.
        private static int CellWidthOf(string name, byte[] png)
        {
            int width = png.Length >= 24 ? png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19] : 0, height = png.Length >= 24 ? png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23] : 0;
            string stand = "Capri.Sprite." + name + ".png";
            int own = Array.Exists(Clip.Every(), one => one.Title == name) ? Mods.OwnFramesOf(stand) : 0;
            if (own > 0 && HasArt(stand)) return ArtSize(stand).Width / own;
            int frames = Mods.MoveFrames(width, height);
            return frames > 0 ? width / frames : 0;
        }

        private static PlannerHost.Reply Raw(string json) { return new PlannerHost.Reply { Status = 200, Body = Encoding.UTF8.GetBytes(json) }; }

        // A strip's PNG with the list's parts for that strip put on at its pins; null when nothing applies.
        internal static byte[] WornPng(byte[] png, string strip, bool flipped, WearAnchors anchors, WearList list, Func<string, string> fileOf, int cellWidth)
        {
            WearStrip points = anchors == null || anchors.Strips == null ? null : Array.Find(anchors.Strips, each => each != null && each.Strip == strip);
            if (points == null || points.Points == null || list == null || list.Items == null) return null;
            List<WearPart> parts = new List<WearPart>();
            foreach (WearItem item in list.Items)
                if (item != null && item.Parts != null)
                    foreach (WearPart part in item.Parts)
                        if (part != null && (part.Strips == null || part.Strips.Length == 0 || Array.IndexOf(part.Strips, strip) >= 0)) parts.Add(part);
            if (parts.Count == 0) return null;
            using (MemoryStream read = new MemoryStream(png))
            using (Bitmap loaded = new Bitmap(read))
            using (Bitmap body = new Bitmap(loaded))
            {
                if (cellWidth <= 0 || body.Width % cellWidth != 0) return null;
                Bitmap made = Wear.Compose(body, cellWidth, flipped, points.Points, parts, delegate(WearPart part)
                {
                    string file = part.Picture == null ? null : fileOf(part.Picture);
                    if (file == null) return null;
                    using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                    using (Bitmap picture = new Bitmap(bytes)) return new Bitmap(picture);
                });
                if (made == body) return null;
                using (made)
                using (MemoryStream written = new MemoryStream())
                {
                    made.Save(written, ImageFormat.Png);
                    return written.ToArray();
                }
            }
        }

        // The draft's, or the worn skin's until the draft has its own, or none.
        private WearAnchors DraftAnchors()
        {
            WearAnchors found = Wear.Parse<WearAnchors>(ReadIf(Path.Combine(AnimDraft, Wear.AnchorsFile)) ?? ReadIf(SkinFolder == null ? null : Path.Combine(SkinFolder, Wear.AnchorsFile)));
            return found ?? new WearAnchors { Format = 1, Strips = new WearStrip[0] };
        }

        private WearList DraftWear()
        {
            WearList found = Wear.Parse<WearList>(ReadIf(Path.Combine(AnimDraft, Wear.ListFile)) ?? ReadIf(SkinFolder == null ? null : Path.Combine(SkinFolder, Wear.ListFile)));
            return found ?? new WearList { Format = 1, Items = new WearItem[0] };
        }

        private static string ReadIf(string file)
        {
            try { return file != null && File.Exists(file) ? File.ReadAllText(file, Encoding.UTF8) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // A wear picture by its own name only: the draft's, then the worn skin's.
        private string WearFile(string name)
        {
            if (name == null || !Mods.WearPicture.IsMatch(name)) return null;
            foreach (string folder in new[] { AnimDraft, SkinFolder })
                if (folder != null && File.Exists(Path.Combine(folder, name))) return Path.Combine(folder, name);
            return null;
        }

        // Writing calls, under the editor's gate and revision. NotHere when the path isn't one of them.
        private string WearChange(string method, string path, Dictionary<string, string> args, byte[] body)
        {
            string text = Encoding.UTF8.GetString(body ?? new byte[0]);
            if (method == "PUT" && path == "/api/anim/anchors")
            {
                // One strip's pins, as anchors.json carries them; the other strips are kept.
                WearStrip given = Wear.Parse<WearStrip>(text);
                string trouble = StripTrouble(given);
                if (trouble != null) return trouble;
                WearAnchors anchors = DraftAnchors();
                List<WearStrip> strips = new List<WearStrip>(anchors.Strips ?? new WearStrip[0]);
                strips.RemoveAll(one => one == null || one.Strip == given.Strip);
                if (given.Points.Length > 0) strips.Add(given);
                anchors.Format = 1;
                anchors.Strips = strips.ToArray();
                WriteDraft(Wear.AnchorsFile, Wear.Text(anchors));
                return null;
            }
            if (method == "POST" && path == "/api/anim/anchor-op")
            {
                // On one pin of a strip: copy a frame to the next ones, tween from its keys, or one place for the whole strip.
                Dictionary<string, object> asked = HuskJson.Read(text) as Dictionary<string, object>;
                string strip = HuskJson.Text(asked, "strip"), pin = HuskJson.Text(asked, "pin"), op = HuskJson.Text(asked, "op");
                int frame = (int)Workspace.Number(asked, "frame"), count = (int)Workspace.Number(asked, "count"), frames = (int)Workspace.Number(asked, "frames");
                if (frames < 1 || frames > Mods.MostFrames || frame < 0 || frame >= frames) { animField = "frame"; return "Which frame?"; }
                WearAnchors anchors = DraftAnchors();
                WearStrip shown = Array.Find(anchors.Strips ?? new WearStrip[0], one => one != null && one.Strip == strip);
                WearPoint point = shown == null || shown.Points == null ? null : Array.Find(shown.Points, one => one != null && one.Name == pin);
                if (point == null) { animField = "pin"; return "No pin called " + pin + " on " + strip + "."; }
                if (op == "copy") point.At = CopiedOn(point.At, frame, Math.Max(1, Math.Min(count, frames)), frames);
                else if (op == "tween") point.At = Tweened(point.At, point.Keys, frames, point.Guide);
                else if (op == "same") { point.At = new[] { Frame(point.At, frame) }; point.Keys = new[] { 0 }; }
                else { animField = "op"; return "copy, tween or same?"; }
                WriteDraft(Wear.AnchorsFile, Wear.Text(anchors));
                return null;
            }
            if (method == "PUT" && path == "/api/anim/wear")
            {
                WearList given = Wear.Parse<WearList>(text);
                string trouble = ListTrouble(given);
                if (trouble != null) return trouble;
                given.Format = 1;
                WriteDraft(Wear.ListFile, Wear.Text(given));
                return null;
            }
            if (method == "POST" && path == "/api/anim/edit-in" && args.ContainsKey("wear"))
            {
                // A wear picture opened in their own picture app, from the draft, so a save there is the draft's.
                string name = args["wear"], file = WearFile(name);
                if (file == null) { animField = "wear"; return "No wear picture called " + name + "."; }
                string drafted = Path.Combine(AnimDraft, name);
                if (!string.Equals(file, drafted, StringComparison.OrdinalIgnoreCase)) { Directory.CreateDirectory(AnimDraft); File.Copy(file, drafted, true); }
                OpenToEdit(drafted);
                return null;
            }
            if (method == "PUT" && path == "/api/anim/wear-picture")
            {
                string name;
                if (!args.TryGetValue("name", out name) || name == null || !Mods.WearPicture.IsMatch(name)) { animField = "name"; return "A wear picture is named wear-, small letters, numbers and dashes, then .png."; }
                if (body == null || body.Length < 24 || body[0] != 137 || body[1] != 80) { animField = "png"; return "That isn't a PNG."; }
                int width = body[16] << 24 | body[17] << 16 | body[18] << 8 | body[19], height = body[20] << 24 | body[21] << 16 | body[22] << 8 | body[23];
                if (width < 1 || height < 1 || width > WearLargest || height > Wear.LargestSide) { animField = "png"; return "A wear picture is at most " + WearLargest + " x " + Wear.LargestSide + " pixels."; }
                Directory.CreateDirectory(AnimDraft);
                File.WriteAllBytes(Path.Combine(AnimDraft, name), body);
                return null;
            }
            return NotHere;
        }

        private void WriteDraft(string name, string json)
        {
            Directory.CreateDirectory(AnimDraft);
            File.WriteAllText(Path.Combine(AnimDraft, name), json, new UTF8Encoding(false));
        }

        // A strip's pins as the editor sends them: her strip or a move's, named pins, each frame x, y, angle, size in range.
        private string StripTrouble(WearStrip given)
        {
            if (given == null || string.IsNullOrEmpty(given.Strip) || !StripName(given.Strip)) { animField = "strip"; return "Which of her strips?"; }
            if (given.Points == null) given.Points = new WearPoint[0];
            List<string> named = new List<string>();
            foreach (WearPoint point in given.Points)
            {
                if (point == null || point.Name == null || !PinName.IsMatch(point.Name)) { animField = "name"; return "A pin's name is small letters, numbers, spaces, dashes or underscores, up to 32."; }
                if (named.Contains(point.Name)) { animField = "name"; return "Two pins called " + point.Name + "."; }
                named.Add(point.Name);
                if (point.At == null || point.At.Length == 0 || point.At.Length > Mods.MostFrames) { animField = "at"; return point.Name + " needs a place for 1 to " + Mods.MostFrames + " frames."; }
                foreach (float[] at in point.At)
                {
                    if (at == null || at.Length < 2 || at.Length > 4) { animField = "at"; return point.Name + ": each frame is x, y, angle, size."; }
                    foreach (float one in at) if (float.IsNaN(one) || float.IsInfinity(one)) { animField = "at"; return point.Name + ": a number isn't one."; }
                    if (Math.Abs(at[0]) > WearLargest || Math.Abs(at[1]) > WearLargest || at.Length > 2 && Math.Abs(at[2]) > 720 || at.Length > 3 && (at[3] < 0 || at[3] > 10)) { animField = "at"; return point.Name + ": a place, angle or size is out of range."; }
                }
                if (point.Keys != null)
                    foreach (int key in point.Keys) if (key < 0 || key >= Mods.MostFrames) { animField = "keys"; return point.Name + ": a key frame is out of range."; }
            }
            return null;
        }

        private string ListTrouble(WearList given)
        {
            if (given == null || given.Items == null) { animField = "items"; return "No items."; }
            foreach (WearItem item in given.Items)
            {
                if (item == null || item.Covers.Length == 0 || !Array.TrueForAll(item.Covers, slot => PinName.IsMatch(slot))) { animField = "slot"; return "Each item has a slot or slots (small letters, up to 32)."; }
                if (item.Order < -99 || item.Order > 99) { animField = "order"; return "An item's order is from -99 to 99."; }
                if (string.IsNullOrEmpty(item.Name) || item.Name.Length > 64) { animField = "name"; return "Each item has a name, up to 64."; }
                if (item.Parts == null || item.Parts.Length == 0) { animField = "parts"; return item.Name + " has no parts."; }
                foreach (WearPart part in item.Parts)
                {
                    if (part == null || part.Picture == null || WearFile(part.Picture) == null) { animField = "picture"; return item.Name + ": its picture isn't in the model pack."; }
                    if (part.Anchor == null || !PinName.IsMatch(part.Anchor)) { animField = "anchor"; return item.Name + ": which pin?"; }
                    if (part.Layer != "behind" && part.Layer != "front") { animField = "layer"; return item.Name + ": behind or front."; }
                    if (part.Scale < 0 || part.Scale > 10 || Math.Abs(part.Angle) > 720 || Math.Abs(part.Sway) > 180 || part.Cells < 0 || part.Cells > Mods.MostFrames) { animField = "part"; return item.Name + ": a size, angle, sway or cell count is out of range."; }
                }
            }
            return null;
        }

        // A pin's frames from its keys: a straight step between two keys, or along its guide; the angle turned as keyed, spread
        // over the frames (180 over two flips). Before the first key the first, after the last the last.
        internal static float[][] Tweened(float[][] at, int[] keys, int frames, float[][] guide = null)
        {
            List<PointF> path = new List<PointF>();
            foreach (float[] one in guide ?? new float[0][]) if (one != null && one.Length >= 2) path.Add(new PointF(one[0], one[1]));
            List<int> sorted = new List<int>();
            foreach (int key in keys ?? new int[0]) if (key >= 0 && key < frames && !sorted.Contains(key)) sorted.Add(key);
            sorted.Sort();
            float[][] made = new float[frames][];
            if (sorted.Count == 0) { for (int i = 0; i < frames; i++) made[i] = Frame(at, i); return made; }
            for (int i = 0; i < frames; i++)
            {
                int after = sorted.FindIndex(key => key >= i);
                if (after < 0) { made[i] = Frame(at, sorted[sorted.Count - 1]); continue; }
                if (sorted[after] == i || after == 0) { made[i] = Frame(at, sorted[after]); continue; }
                int from = sorted[after - 1], to = sorted[after];
                float[] a = Frame(at, from), b = Frame(at, to);
                float t = (i - from) / (float)(to - from);
                float x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t;
                if (path.Count >= 2)
                {
                    float start = Along(path, a[0], a[1]), end = Along(path, b[0], b[1]);
                    PointF on = PathAt(path, start + (end - start) * t);
                    x = on.X; y = on.Y;
                }
                made[i] = new[] { x, y, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t };
            }
            return made;
        }

        // How far along a path of straight lines its nearest point to (x, y) lies.
        internal static float Along(List<PointF> path, float x, float y)
        {
            float best = float.MaxValue, at = 0, run = 0;
            for (int i = 1; i < path.Count; i++)
            {
                PointF a = path[i - 1], b = path[i];
                float dx = b.X - a.X, dy = b.Y - a.Y, length = (float)Math.Sqrt(dx * dx + dy * dy);
                float t = length <= 0 ? 0 : Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / (length * length)));
                float px = a.X + dx * t - x, py = a.Y + dy * t - y, far = px * px + py * py;
                if (far < best) { best = far; at = run + length * t; }
                run += length;
            }
            return at;
        }

        // The point a length along a path of straight lines, held at its ends.
        internal static PointF PathAt(List<PointF> path, float distance)
        {
            float run = 0;
            for (int i = 1; i < path.Count; i++)
            {
                PointF a = path[i - 1], b = path[i];
                float dx = b.X - a.X, dy = b.Y - a.Y, length = (float)Math.Sqrt(dx * dx + dy * dy);
                if (distance <= run + length || i == path.Count - 1)
                {
                    float t = length <= 0 ? 0 : Math.Max(0, Math.Min(1, (distance - run) / length));
                    return new PointF(a.X + dx * t, a.Y + dy * t);
                }
                run += length;
            }
            return path.Count == 0 ? PointF.Empty : path[0];
        }

        // A frame's x, y, angle and size, the last entry standing in for the frames after it.
        internal static float[] Frame(float[][] at, int frame)
        {
            if (at == null || at.Length == 0) return new float[] { 0, 0, 0, 1 };
            float[] one = at[Math.Min(Math.Max(0, frame), at.Length - 1)] ?? new float[0];
            return new[] { one.Length > 0 ? one[0] : 0, one.Length > 1 ? one[1] : 0, one.Length > 2 ? one[2] : 0, one.Length > 3 && one[3] > 0 ? one[3] : 1 };
        }

        // A frame's place copied to the next count frames, the rest kept.
        internal static float[][] CopiedOn(float[][] at, int frame, int count, int frames)
        {
            float[][] made = new float[frames][];
            for (int i = 0; i < frames; i++) made[i] = Frame(at, i > frame && i <= frame + count ? frame : i);
            return made;
        }
#if CHECKS
        // Anchors and Layers through the editor's calls: pins tweened, copied, written and refused; an item worn on a pin and
        // previewed; a saved skin carrying all three files.
        private void SmokeAnimWear(List<string> checks)
        {
            List<string> wrong = new List<string>();
            float[][] keyed = { new float[] { 0, 0, 350, 1 }, new float[] { 0, 0, 350, 1 }, new float[] { 0, 0, 350, 1 }, new float[] { 0, 0, 350, 1 }, new float[] { 40, 80, 10, 2 } };
            float[][] tweened = Tweened(keyed, new[] { 0, 4 }, 6);
            // Turned as keyed: 350 to 10 goes back through 180, not the short way.
            if (tweened.Length != 6 || Math.Abs(tweened[2][0] - 20) > 0.01 || Math.Abs(tweened[2][1] - 40) > 0.01 || Math.Abs(tweened[2][2] - 180) > 0.01 || Math.Abs(tweened[2][3] - 1.5) > 0.01 || tweened[5][0] != 40)
                wrong.Add("tweening: " + string.Join(" | ", Array.ConvertAll(tweened, f => string.Join(",", Array.ConvertAll(f, n => n.ToString("0.##"))))));
            // 180 over two frames flips through 90; along a guide the frames between keys follow its straight lines.
            float[][] flipped = Tweened(new[] { new float[] { 0, 0, 0, 1 }, new float[] { 0, 0, 0, 1 }, new float[] { 0, 0, 180, 1 } }, new[] { 0, 2 }, 3);
            float[][] guided = Tweened(new[] { new float[] { 0, 0, 0, 1 }, new float[] { 0, 0, 0, 1 }, new float[] { 0, 0, 0, 1 }, new float[] { 0, 0, 0, 1 }, new float[] { 40, 0, 0, 1 } }, new[] { 0, 4 }, 5,
                new[] { new float[] { 0, 0 }, new float[] { 20, 20 }, new float[] { 40, 0 } });
            if (Math.Abs(flipped[1][2] - 90) > 0.01 || Math.Abs(guided[2][0] - 20) > 0.01 || Math.Abs(guided[2][1] - 20) > 0.01 || Math.Abs(guided[1][0] - 10) > 0.01 || Math.Abs(guided[1][1] - 10) > 0.01 || guided[4][0] != 40)
                wrong.Add("turning or a guide: flip " + flipped[1][2] + ", guided " + string.Join(" | ", Array.ConvertAll(guided, f => f[0].ToString("0.##") + "," + f[1].ToString("0.##"))));
            float[][] copied = CopiedOn(new[] { new float[] { 1, 1 }, new float[] { 2, 2 }, new float[] { 3, 3 }, new float[] { 4, 4 } }, 1, 2, 4);
            if (copied[2][0] != 2 || copied[3][0] != 2 || copied[0][0] != 1) wrong.Add("copying a frame on: " + copied[2][0] + ", " + copied[3][0]);
            Dictionary<string, string> none = new Dictionary<string, string>();
            Func<int> revNow = delegate
            {
                string t = Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body);
                Match m = Regex.Match(t, "\"rev\":(\\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            };
            Func<string, string, string, PlannerHost.Reply> send = delegate(string verb, string where, string json)
            {
                return AnimCall(verb, where, new Dictionary<string, string> { { "rev", revNow().ToString() } }, Encoding.UTF8.GetBytes(json));
            };
            try
            {
                if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true);
                // Pins: two strips, then one tweened, the other kept.
                PlannerHost.Reply idle = send("PUT", "/api/anim/anchors", "{\"strip\":\"idle\",\"points\":[{\"name\":\"tail\",\"at\":[[30,100,0,1],[30,100,0,1],[30,100,0,1],[30,100,0,1],[50,120,40,1]],\"keys\":[0,4]}]}");
                PlannerHost.Reply walk = send("PUT", "/api/anim/anchors", "{\"strip\":\"walk\",\"points\":[{\"name\":\"hat\",\"at\":[[10,10]]}]}");
                if (idle.Status != 200 || walk.Status != 200) wrong.Add("pins weren't taken: " + Encoding.UTF8.GetString(idle.Body) + " " + Encoding.UTF8.GetString(walk.Body));
                if (send("PUT", "/api/anim/anchors", "{\"strip\":\"idle\",\"points\":[{\"name\":\"Bad/Name\",\"at\":[[0,0]]}]}").Status != 400) wrong.Add("a pin with a path in its name wasn't refused");
                if (send("PUT", "/api/anim/anchors", "{\"strip\":\"..\\\\idle\",\"points\":[]}").Status != 400) wrong.Add("a strip named by a path wasn't refused");
                if (AnimCall("PUT", "/api/anim/anchors", new Dictionary<string, string> { { "rev", (revNow() - 1).ToString() } }, Encoding.UTF8.GetBytes("{\"strip\":\"idle\",\"points\":[]}")).Status != 409) wrong.Add("a stale revision wasn't refused");
                if (send("POST", "/api/anim/anchor-op", "{\"strip\":\"idle\",\"pin\":\"tail\",\"op\":\"tween\",\"frame\":0,\"frames\":5}").Status != 200) wrong.Add("tween wasn't taken");
                string read = Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/anchors", none, new byte[0]).Body);
                WearAnchors kept = Wear.Parse<WearAnchors>(read);
                WearStrip idleKept = kept == null || kept.Strips == null ? null : Array.Find(kept.Strips, s => s.Strip == "idle");
                WearStrip walkKept = kept == null || kept.Strips == null ? null : Array.Find(kept.Strips, s => s.Strip == "walk");
                if (idleKept == null || walkKept == null || idleKept.Points[0].At.Length != 5 || Math.Abs(idleKept.Points[0].At[2][0] - 40) > 0.01 || idleKept.Points[0].Keys == null || idleKept.Points[0].Keys.Length != 2)
                    wrong.Add("the pins read back weren't the ones written and tweened: " + read);
                if (send("POST", "/api/anim/anchor-op", "{\"strip\":\"idle\",\"pin\":\"tail\",\"op\":\"copy\",\"frame\":9,\"count\":1,\"frames\":5}").Status != 400) wrong.Add("a frame past the strip wasn't refused");
                // A wear picture and an item on the pin, in front of her.
                byte[] tail;
                using (Bitmap piece = new Bitmap(12, 40, PixelFormat.Format32bppArgb))
                using (MemoryStream png = new MemoryStream())
                {
                    using (Graphics g = Graphics.FromImage(piece)) g.Clear(Color.FromArgb(255, 0, 255, 0));
                    piece.Save(png, ImageFormat.Png);
                    tail = png.ToArray();
                }
                if (AnimCall("PUT", "/api/anim/wear-picture", new Dictionary<string, string> { { "name", "wear-check-tail.png" }, { "rev", revNow().ToString() } }, tail).Status != 200) wrong.Add("a wear picture wasn't taken");
                if (AnimCall("PUT", "/api/anim/wear-picture", new Dictionary<string, string> { { "name", "..\\tail.png" }, { "rev", revNow().ToString() } }, tail).Status != 400) wrong.Add("a wear picture named by a path wasn't refused");
                string item = "{\"format\":1,\"items\":[{\"slot\":\"tail\",\"name\":\"Check tail\",\"parts\":[{\"picture\":\"wear-check-tail.png\",\"anchor\":\"tail\",\"layer\":\"LAYER\",\"pivot\":[6,0],\"angle\":0,\"scale\":1,\"sway\":0,\"swap\":false,\"cells\":1}]}]}";
                if (send("PUT", "/api/anim/wear", item.Replace("LAYER", "middle")).Status != 400) wrong.Add("a layer that isn't behind or front wasn't refused");
                if (send("PUT", "/api/anim/wear", item.Replace("LAYER", "front").Replace("wear-check-tail.png", "wear-missing.png")).Status != 400) wrong.Add("a picture not in the skin wasn't refused");
                PlannerHost.Reply wear = send("PUT", "/api/anim/wear", item.Replace("LAYER", "front"));
                if (wear.Status != 200) wrong.Add("the item wasn't taken: " + Encoding.UTF8.GetString(wear.Body));
                // The preview: green where the item hangs from its pin in frame 0, which the strip alone hasn't.
                PlannerHost.Reply plain = AnimCall("GET", "/api/anim/strip", new Dictionary<string, string> { { "name", "idle" } }, new byte[0]);
                PlannerHost.Reply worn = AnimCall("GET", "/api/anim/worn", new Dictionary<string, string> { { "name", "idle" } }, new byte[0]);
                bool greenPlain, greenWorn;
                using (MemoryStream bytes = new MemoryStream(plain.Body)) using (Bitmap a = new Bitmap(bytes)) { Color c = a.GetPixel(30, 110); greenPlain = c.G == 255 && c.R == 0 && c.B == 0; }
                using (MemoryStream bytes = new MemoryStream(worn.Body)) using (Bitmap a = new Bitmap(bytes)) { Color c = a.GetPixel(30, 110); greenWorn = c.G == 255 && c.R == 0 && c.B == 0; }
                if (worn.Status != 200 || worn.Type != "image/png" || greenPlain || !greenWorn) wrong.Add("the preview didn't put the item on at its pin: " + worn.Status + ", green on the strip " + greenPlain + ", on the preview " + greenWorn);
                if (AnimCall("GET", "/api/anim/wear-picture", new Dictionary<string, string> { { "name", "wear-check-tail.png" } }, new byte[0]).Status != 200) wrong.Add("the wear picture didn't read back");
                // Saved: the skin carries them.
                PlannerHost.Reply saved = send("POST", "/api/anim/save", "{\"skinName\":\"Wear check\"}");
                string file = Path.Combine(sidesData ?? Path.GetTempPath(), "skins-made", "wear-check" + Mods.SkinExtension);
                List<string> inside = new List<string>();
                if (File.Exists(file))
                    using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.OpenRead(file))
                        foreach (System.IO.Compression.ZipArchiveEntry entry in zip.Entries) inside.Add(entry.Name);
                if (saved.Status != 200 || !inside.Contains(Wear.AnchorsFile) || !inside.Contains(Wear.ListFile) || !inside.Contains("wear-check-tail.png")) wrong.Add("the saved skin didn't carry its anchors, list and picture: " + string.Join(", ", inside.ToArray()));
                try { if (File.Exists(file)) File.Delete(file); } catch (IOException) { }
            }
            finally
            {
                try { if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true); } catch (Exception) { }
            }
            if (wrong.Count > 0) throw new Exception("The editor's anchors and layers: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the editor's anchors and layers: a pin tweens between its keys (the angle the short way round) and copies a frame on; one strip's pins are written with the others kept and read back; a path for a name, a stale revision and a frame past the strip are refused; a wear picture and an item on a pin are taken, a layer that isn't behind or front and a picture not in the skin are refused; the preview puts the item on at its pin; a saved skin carries anchors.json, wear.json and the picture");
        }
#endif
#if CHECKS
        // Wearables packs: slots covered, layered by order and drawn so; a .neon-wear laid over her, and bad ones refused.
        private void SmokeWearPack(List<string> checks, string output)
        {
            string root = Path.Combine(output, "wear-pack");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string body = Path.Combine(root, "body"), first = Path.Combine(root, "first"), second = Path.Combine(root, "second");
            foreach (string one in new[] { body, first, second }) Directory.CreateDirectory(one);
            Action<string, Color, int, int> picture = delegate(string file, Color paint, int wide, int high)
            {
                using (Bitmap made = new Bitmap(wide, high, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(made)) g.Clear(paint);
                    made.Save(file, ImageFormat.Png);
                }
            };
            File.WriteAllText(Path.Combine(body, Wear.AnchorsFile), "{\"format\":1,\"strips\":[{\"strip\":\"idle\",\"points\":[{\"name\":\"chest\",\"at\":[[20,30,0,1]]},{\"name\":\"hips\",\"at\":[[20,60,0,1]]}]}]}");
            picture(Path.Combine(body, "wear-shirt.png"), Color.Blue, 10, 10);
            File.WriteAllText(Path.Combine(body, Wear.ListFile), "{\"format\":1,\"items\":[{\"slot\":\"top\",\"name\":\"Shirt\",\"parts\":[{\"picture\":\"wear-shirt.png\",\"anchor\":\"chest\",\"layer\":\"front\",\"pivot\":[5,5],\"scale\":1}]}]}");
            picture(Path.Combine(first, "wear-dress.png"), Color.Red, 16, 16);
            File.WriteAllText(Path.Combine(first, Wear.ListFile), "{\"format\":1,\"items\":[{\"slots\":[\"top\",\"bottom\"],\"name\":\"Dress\",\"parts\":[{\"picture\":\"wear-dress.png\",\"anchor\":\"chest\",\"layer\":\"front\",\"pivot\":[8,8],\"scale\":1},{\"picture\":\"wear-dress.png\",\"anchor\":\"hips\",\"layer\":\"front\",\"pivot\":[8,8],\"scale\":1}]}]}");
            picture(Path.Combine(second, "wear-vest.png"), Color.Lime, 6, 6);
            File.WriteAllText(Path.Combine(second, Wear.ListFile), "{\"format\":1,\"items\":[{\"slot\":\"top\",\"order\":1,\"name\":\"Vest\",\"parts\":[{\"picture\":\"wear-vest.png\",\"anchor\":\"chest\",\"layer\":\"front\",\"pivot\":[3,3],\"scale\":1}]}]}");
            List<WearItem> worn = Wear.Worn(body, new[] { "=" + first, "=" + second });
            string names = string.Join(", ", worn.ConvertAll(item => item.Name).ToArray());
            if (names != "Dress, Vest") throw new Exception("Wearables layered wrong: worn " + names + " (the dress over two slots takes the shirt's, the vest at order 1 goes over the dress)");
            List<WearPart> parts = new List<WearPart>();
            foreach (WearItem item in worn) parts.AddRange(item.Parts);
            WearAnchors anchors = Wear.AnchorsIn(body);
            using (Bitmap strip = new Bitmap(40, 100, PixelFormat.Format32bppArgb))
            using (Bitmap made = Wear.Compose(strip, 40, false, anchors.Strips[0].Points, parts, delegate(WearPart part) { using (Bitmap read = new Bitmap(Path.Combine(part.Folder, part.Picture))) return new Bitmap(read); }))
            {
                Color middle = made.GetPixel(20, 30), edge = made.GetPixel(14, 30), hips = made.GetPixel(20, 60);
                if (middle.G != 255 || middle.R != 0 || edge.R != 255 || hips.R != 255) throw new Exception("Drawn wrong: the vest over the dress at the chest " + middle + ", the dress round it " + edge + ", the dress at the hips " + hips);
            }
            checks.Add("PASS wearables: an item covering two slots takes over the shirt in one of them and is pinned at both its anchors; a vest at order 1 in the same slot is worn too and drawn over it");
            // A .neon-wear through her mods.
            Func<string, Dictionary<string, byte[]>, string> pack = delegate(string id, Dictionary<string, byte[]> files)
            {
                string file = Path.Combine(root, id + Mods.WearExtension);
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
                    foreach (KeyValuePair<string, byte[]> one in files) using (Stream into = zip.CreateEntry(one.Key).Open()) into.Write(one.Value, 0, one.Value.Length);
                return file;
            };
            Dictionary<string, byte[]> good = new Dictionary<string, byte[]>
            {
                { "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"check-hat\",\"name\":\"Check hat\"}") },
                { Wear.ListFile, Encoding.UTF8.GetBytes("{\"format\":1,\"items\":[{\"slot\":\"hat\",\"name\":\"Hat\",\"parts\":[{\"picture\":\"wear-hat.png\",\"anchor\":\"head\",\"layer\":\"front\"}]}]}") },
                { "wear-hat.png", File.ReadAllBytes(Path.Combine(second, "wear-vest.png")) },
            };
            string skinWas = SkinFolder;
            Mod hat = null;
            try
            {
                hat = ModList.Import(pack("check-hat", good), null);
                bool laid = hat != null && hat.Skin && hat.File.Wearable && hat.File.Accessory && ModList.SkinStack.Contains(hat)
                    && Array.Exists(SkinAccessories, one => one.StartsWith("=", StringComparison.Ordinal) && one.EndsWith("check-hat-skin", StringComparison.OrdinalIgnoreCase)) && SkinFolder == skinWas;
                if (!laid) throw new Exception("A wearables pack wasn't laid over her as a wearable: " + (hat == null ? "not taken" : "wearable " + hat.File.Wearable + ", in the stack " + ModList.SkinStack.Contains(hat) + ", over her " + string.Join(" | ", SkinAccessories) + ", her body " + (SkinFolder ?? "hers")));
                if (!hat.Path.EndsWith(Mods.WearExtension, StringComparison.OrdinalIgnoreCase)) throw new Exception("A wearables pack was kept as " + hat.Path);
            }
            finally { if (hat != null) ModList.Remove(hat); }
            Dictionary<string, byte[]> withStrip = new Dictionary<string, byte[]>(good);
            withStrip["skin.json"] = Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"check-strip\",\"name\":\"Check strip\"}");
            withStrip["idle.png"] = good["wear-hat.png"];
            Dictionary<string, byte[]> noList = new Dictionary<string, byte[]>(good);
            noList["skin.json"] = Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"check-nolist\",\"name\":\"Check no list\"}");
            noList.Remove(Wear.ListFile);
            foreach (KeyValuePair<string, Dictionary<string, byte[]>> bad in new Dictionary<string, Dictionary<string, byte[]>> { { "check-strip", withStrip }, { "check-nolist", noList } })
            {
                string said = null;
                Mod taken = null;
                try { taken = ModList.Import(pack(bad.Key, bad.Value), null); }
                catch (ModException error) { said = error.Message; }
                finally { if (taken != null) ModList.Remove(taken); }
                if (said == null) throw new Exception("A wearables pack " + (bad.Key == "check-strip" ? "holding a strip of hers" : "without wear.json") + " was taken.");
            }
            checks.Add("PASS a .neon-wear is taken by her mods, kept as one, and laid over her as a wearable without becoming her body; one holding a strip of hers, or without wear.json, is refused");
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
#endif
#if CHECKS
        // The editor page's Anchors and Layers tabs show the draft's pin and worn part, and send edits back; pictured.
        private void SmokeAnimTabs(List<string> checks, string output)
        {
            string problem;
            PlannerHost host = AnimServer(out problem);
            if (host == null) { checks.Add("LIMIT the editor's tabs: " + problem); return; }
            List<string> wrong = new List<string>();
            Func<int> revNow = delegate
            {
                Match m = Regex.Match(Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/skin", new Dictionary<string, string>(), new byte[0]).Body), "\"rev\":(\\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            };
            try
            {
                if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true);
                AnimCall("PUT", "/api/anim/anchors", new Dictionary<string, string> { { "rev", revNow().ToString() } }, Encoding.UTF8.GetBytes("{\"strip\":\"idle\",\"points\":[{\"name\":\"tail\",\"at\":[[30,200,-10,1],[30,200,-10,1],[30,200,-10,1],[34,204,0,1]],\"keys\":[0,3]}]}"));
                byte[] piece;
                using (Bitmap made = new Bitmap(10, 40, PixelFormat.Format32bppArgb))
                using (MemoryStream png = new MemoryStream())
                {
                    using (Graphics g = Graphics.FromImage(made)) g.Clear(Color.FromArgb(255, 40, 200, 90));
                    made.Save(png, ImageFormat.Png);
                    piece = png.ToArray();
                }
                AnimCall("PUT", "/api/anim/wear-picture", new Dictionary<string, string> { { "name", "wear-check-tail.png" }, { "rev", revNow().ToString() } }, piece);
                AnimCall("PUT", "/api/anim/wear", new Dictionary<string, string> { { "rev", revNow().ToString() } }, Encoding.UTF8.GetBytes("{\"format\":1,\"items\":[{\"slot\":\"tail\",\"name\":\"Check tail\",\"parts\":[{\"picture\":\"wear-check-tail.png\",\"anchor\":\"tail\",\"layer\":\"behind\",\"pivot\":[5,0],\"scale\":1,\"cells\":1}]}]}"));
                mainframe.OpenAnimEditor();
                System.Windows.Forms.Application.DoEvents();
                if (!PlannerWeb.Ready()) { checks.Add("LIMIT the editor's tabs through WebView2: no WebView2 here"); return; }
                string loaded = mainframe.AnimPage("(function(){return document.querySelectorAll('#strip-rows .row-item').length>0&&window.capriWear?'ready':'';})()", 20000, said => said == "ready");
                if (loaded != "ready") { checks.Add("LIMIT the editor's tabs through WebView2: its page didn't load in 20 s (" + PlannerWeb.Stage + ")"); return; }
                const string anchorsProbe = "(function(){if(!window.tabsOpened){window.tabsOpened=1;document.getElementById('ins-tab-anchors').click();}"
                    + "return [document.getElementById('pane-anchors').hidden?0:1,document.querySelectorAll('#pin-rows .row-item').length,document.getElementById('pin-x').value,document.getElementById('pin-angle').value,"
                    + "document.querySelectorAll('#tl-layers .layer[data-layer^=\"pin:\"] .dot, #tl-layers .layer[data-layer^=\"wear:\"] .dot').length,document.querySelectorAll('#tl-layers .layer[data-layer^=\"pin:\"], #tl-layers .layer[data-layer^=\"wear:\"]').length,document.getElementById('preview').dataset.place?1:0].join('|');})()";
                string anchors = mainframe.AnimPage(anchorsProbe, 20000, said => said.StartsWith("1|1|30|", StringComparison.Ordinal) && said.EndsWith("|1|1", StringComparison.Ordinal));
                if (anchors != "1|1|30|-10|2|1|1") wrong.Add("the Anchors tab: " + (anchors ?? "nothing") + " (wanted its pane, 1 pin, X 30, angle -10, 2 keys on its timeline layer, that one layer and pins on the preview)");
                mainframe.PictureAnim(Path.Combine(output, "anim-editor-anchors.png"));
                // A new X for frame 1 from the page reaches the draft, as a key.
                mainframe.AnimPage("(function(){var x=document.getElementById('pin-x');x.value='42';x.dispatchEvent(new Event('change'));return 'sent';})()", 5000, said => said.Length > 0);
                System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
                WearAnchors kept = null;
                while (waited.ElapsedMilliseconds < 10000)
                {
                    System.Windows.Forms.Application.DoEvents();
                    kept = Wear.Parse<WearAnchors>(Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/anchors", new Dictionary<string, string>(), new byte[0]).Body));
                    if (kept != null && kept.Strips.Length > 0 && kept.Strips[0].Points[0].At[0][0] == 42) break;
                    System.Threading.Thread.Sleep(100);
                }
                if (kept == null || kept.Strips.Length == 0 || kept.Strips[0].Points[0].At[0][0] != 42 || kept.Strips[0].Points[0].At.Length < 4) wrong.Add("a new X from the page didn't reach the draft for frame 1");
                const string layersProbe = "(function(){if(!window.layersOpened){window.layersOpened=1;document.getElementById('ins-tab-layers').click();}"
                    + "var on=[].map.call(document.querySelectorAll('#part-cards .chip.on'),function(e){return e.textContent;}).join('/');var s=document.querySelector('#part-cards select');"
                    + "return [document.getElementById('pane-layers').hidden?0:1,document.querySelectorAll('#part-cards .part').length,on,s?s.value:''].join('|');})()";
                string layers = mainframe.AnimPage(layersProbe, 20000, said => said.StartsWith("1|1|", StringComparison.Ordinal));
                if (layers != "1|1|Behind/All|tail") wrong.Add("the Layers tab: " + (layers ?? "nothing") + " (wanted its pane, 1 card, Behind and All lit, on the tail pin)");
                mainframe.PictureAnim(Path.Combine(output, "anim-editor-layers.png"));
                mainframe.AnimPage("(function(){var f=[].filter.call(document.querySelectorAll('#part-cards .chip'),function(e){return e.textContent==='Front';})[0];if(f)f.click();return 'sent';})()", 5000, said => said.Length > 0);
                waited.Restart();
                string layer = "";
                while (waited.ElapsedMilliseconds < 10000 && layer != "front")
                {
                    System.Windows.Forms.Application.DoEvents();
                    WearList list = Wear.Parse<WearList>(Encoding.UTF8.GetString(AnimCall("GET", "/api/anim/wear", new Dictionary<string, string>(), new byte[0]).Body));
                    layer = list != null && list.Items.Length > 0 ? list.Items[0].Parts[0].Layer : "";
                    System.Threading.Thread.Sleep(100);
                }
                if (layer != "front") wrong.Add("Front on the card didn't reach the draft: " + layer);
            }
            finally
            {
                mainframe.ClosePlanner();
                try { if (Directory.Exists(AnimDraft)) Directory.Delete(AnimDraft, true); } catch (Exception) { }
            }
            if (wrong.Count > 0) throw new Exception("The editor's tabs went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the editor's Anchors and Layers tabs: a pin in the draft shows as a row with its place, angle and two keys on its timeline layer and is drawn on the preview (anim-editor-anchors.png); a new X from the page reaches the draft as frame 1's own; a worn part shows as a card, Behind and All lit on its pin, and Front from the card reaches the draft (anim-editor-layers.png)");
        }
#endif
    }

    internal static partial class Wear
    {
        internal static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                using (MemoryStream bytes = new MemoryStream(Encoding.UTF8.GetBytes(json.TrimStart('﻿'))))
                    return new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(T)).ReadObject(bytes) as T;
            }
            catch (System.Runtime.Serialization.SerializationException) { return null; }
        }

        internal static string Text(object value)
        {
            using (MemoryStream bytes = new MemoryStream())
            {
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(value.GetType()).WriteObject(bytes, value);
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }
    }
}
