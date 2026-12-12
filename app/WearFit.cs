using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace CapriDesktop
{
    // A user's own fit of a model's anchors (the Anchors tab), kept in her mods folder's fits over the pack's. A fitted
    // point keeps its keys; between them its offsets from the pack's own movement are tweened, so it follows her.
    internal static partial class Wear
    {
        internal static string FitsFolder;

        // The fit's file for a body: hers (null) or a model pack's skin folder.
        internal static string FitFile(string body)
        {
            if (FitsFolder == null) return null;
            string name = body == null ? "capri" : Path.GetFileName(body.TrimEnd(Path.DirectorySeparatorChar, '/'));
            return Path.Combine(FitsFolder, name + ".anchors.json");
        }

        internal static WearAnchors FitAnchors(string body)
        {
            string file = FitFile(body);
            return file == null ? null : Read<WearAnchors>(file);
        }

        // The fit over the pack: every strip and point of both, a fitted point in place of the pack's of the same name.
        internal static WearAnchors Merged(WearAnchors fit, WearAnchors pack)
        {
            if (fit == null || fit.Strips == null || fit.Strips.Length == 0) return pack;
            if (pack == null || pack.Strips == null) return fit;
            List<WearStrip> strips = new List<WearStrip>();
            foreach (WearStrip one in pack.Strips)
            {
                if (one == null) continue;
                WearStrip mine = Array.Find(fit.Strips, each => each != null && each.Strip == one.Strip);
                if (mine == null || mine.Points == null) { strips.Add(one); continue; }
                List<WearPoint> points = new List<WearPoint>();
                foreach (WearPoint point in one.Points ?? new WearPoint[0])
                    if (point != null && !Array.Exists(mine.Points, each => each != null && each.Name == point.Name)) points.Add(point);
                points.AddRange(Array.FindAll(mine.Points, each => each != null));
                strips.Add(new WearStrip { Strip = one.Strip, Points = points.ToArray() });
            }
            foreach (WearStrip mine in fit.Strips)
                if (mine != null && !strips.Exists(each => each.Strip == mine.Strip)) strips.Add(mine);
            return new WearAnchors { Format = pack.Format, Strips = strips.ToArray() };
        }

        // The pack's own anchors, the user's fit left out.
        internal static WearAnchors PackAnchorsIn(string folder) { return folder == null ? OwnAnchors : Read<WearAnchors>(Path.Combine(folder, AnchorsFile)); }

        internal static WearAnchors Copy(WearAnchors anchors) { return anchors == null ? null : Parse<WearAnchors>(Text(anchors)); }

        internal static WearPoint PointIn(WearAnchors anchors, string strip, string name)
        {
            if (anchors == null || anchors.Strips == null) return null;
            WearStrip found = Array.Find(anchors.Strips, one => one != null && one.Strip == strip);
            return found == null || found.Points == null ? null : Array.Find(found.Points, one => one != null && one.Name == name);
        }

        internal static WearPoint EnsurePoint(ref WearAnchors anchors, string strip, string name)
        {
            if (anchors == null) anchors = new WearAnchors { Format = 1, Strips = new WearStrip[0] };
            if (anchors.Strips == null) anchors.Strips = new WearStrip[0];
            WearStrip found = Array.Find(anchors.Strips, one => one != null && one.Strip == strip);
            if (found == null)
            {
                found = new WearStrip { Strip = strip, Points = new WearPoint[0] };
                List<WearStrip> strips = new List<WearStrip>(anchors.Strips) { found };
                anchors.Strips = strips.ToArray();
            }
            if (found.Points == null) found.Points = new WearPoint[0];
            WearPoint point = Array.Find(found.Points, one => one != null && one.Name == name);
            if (point != null) return point;
            point = new WearPoint { Name = name, At = new float[0][], Keys = new int[0] };
            List<WearPoint> points = new List<WearPoint>(found.Points) { point };
            found.Points = points.ToArray();
            return point;
        }

        internal static void DropPoint(WearAnchors anchors, string strip, string name)
        {
            if (anchors == null || anchors.Strips == null) return;
            WearStrip found = Array.Find(anchors.Strips, one => one != null && one.Strip == strip);
            if (found != null && found.Points != null) found.Points = Array.FindAll(found.Points, one => one != null && one.Name != name);
        }

        // A key: this frame's place set, the frame kept among the keys.
        internal static void Keyed(WearPoint point, int frame, float[] value, int frames)
        {
            float[][] at = new float[frames][];
            for (int i = 0; i < frames; i++) at[i] = point.At != null && i < point.At.Length && point.At[i] != null ? point.At[i] : null;
            at[frame] = new[] { value[0], value[1], value[2], value[3] };
            point.At = at;
            List<int> keys = new List<int>(point.Keys ?? new int[0]);
            if (!keys.Contains(frame)) keys.Add(frame);
            keys.Sort();
            point.Keys = keys.ToArray();
        }

        internal static void Unkeyed(WearPoint point, int frame, int frames)
        {
            List<int> keys = new List<int>(point.Keys ?? new int[0]);
            keys.Remove(frame);
            point.Keys = keys.ToArray();
        }

        // A frame's place of a point, the pack's own movement under the user's keys: the offset of each key from the pack's
        // place there, tweened between keys and held before the first and after the last. home stands in for a pack with no
        // point of its own.
        internal static float[] Fitted(float[][] pack, float[][] fit, int[] keys, int frames, int frame, float[] home)
        {
            Func<int, float[]> under = delegate(int i) { return pack == null || pack.Length == 0 ? new[] { home[0], home[1], home[2], home[3] } : Point(pack, i); };
            List<int> sorted = new List<int>();
            foreach (int key in keys ?? new int[0]) if (key >= 0 && key < frames && fit != null && key < fit.Length && fit[key] != null && !sorted.Contains(key)) sorted.Add(key);
            sorted.Sort();
            float[] here = under(frame);
            if (sorted.Count == 0) return here;
            Func<int, float[]> offset = delegate(int key)
            {
                float[] mine = Point(fit, key), base_ = under(key);
                return new[] { mine[0] - base_[0], mine[1] - base_[1], mine[2] - base_[2], mine[3] - base_[3] };
            };
            float[] off;
            int after = sorted.FindIndex(key => key >= frame);
            if (after < 0) off = offset(sorted[sorted.Count - 1]);
            else if (sorted[after] == frame || after == 0) off = offset(sorted[after]);
            else
            {
                int from = sorted[after - 1], to = sorted[after];
                float[] a = offset(from), b = offset(to);
                float t = (frame - from) / (float)(to - from);
                off = new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t };
            }
            return new[] { here[0] + off[0], here[1] + off[1], here[2] + off[2], Math.Max(0.05f, here[3] + off[3]) };
        }

        internal static float[] Point(float[][] at, int frame)
        {
            if (at == null || at.Length == 0) return new float[] { 0, 0, 0, 1 };
            float[] one = at[Math.Min(Math.Max(0, frame), at.Length - 1)] ?? new float[0];
            return new[] { one.Length > 0 ? one[0] : 0, one.Length > 1 ? one[1] : 0, one.Length > 2 ? one[2] : 0, one.Length > 3 && one[3] > 0 ? one[3] : 1 };
        }

        // The touch zones a fit can place, each a point named "zone " and its name; its size is a share of the zone's own
        // reach, which follows her wearable dots.
        internal static readonly string[] Zones = { "head", "neck", "chest", "waist", "tail", "hands", "legs", "feet" };
        internal const string ZoneLead = "zone ";

        internal static bool IsZone(string name) { return name != null && name.StartsWith(ZoneLead, StringComparison.Ordinal); }

        // Her bubble's place and her heart's, points a fit or pack can place: the bubble where its tail meets her (her text
        // size sets the bubble), the heart its middle, with a size for its scale.
        internal const string BubblePoint = "bubble", HeartPoint = "heart";
        internal static readonly string[] Spots = { BubblePoint, HeartPoint };

        internal static bool IsSpot(string name) { return name == BubblePoint || name == HeartPoint; }

        // Her main strips, first in the Anchors tab's strip menu.
        internal static readonly string[] MainStrips = { "idle", "walk", "grin", "dance", "dangle", "sleep", "perch", "laydown" };

        // The strip a point falls back to where the one shown has none: a perch or lie strip's plain one, a move's later
        // parts its first, and the rest of her standing ones idle; null for a main strip.
        internal static string BaseStrip(string title)
        {
            if (string.IsNullOrEmpty(title)) return null;
            int slash = title.IndexOf('/');
            if (slash > 0) return title.Substring(0, slash);
            if (title.StartsWith("perch_", StringComparison.Ordinal)) return "perch";
            if (title.StartsWith("laydown_", StringComparison.Ordinal)) return "laydown";
            return Array.IndexOf(MainStrips, title) >= 0 ? null : "idle";
        }

        // Her seat and where she lies, points a fit or pack can place: each meets the top edge of the window she is on,
        // the seat while she perches, the other while she lies.
        internal const string SeatPoint = "seat", LiePoint = "lie";
        internal static readonly string[] Rests = { SeatPoint, LiePoint };

        internal static bool IsRest(string name) { return name == SeatPoint || name == LiePoint; }

        // Where a wearable dot sits when nothing has placed it: down her middle, head to feet.
        internal static float[] DotHome(string name, float wide, float tall)
        {
            // The bubble and heart where she has always had them: the bubble over the top of her art, the heart at her top right.
            if (name == BubblePoint) return new[] { wide / 2 + tall * 0.02f, tall * 0.057f, 0f, 1f };
            if (name == HeartPoint) return new[] { wide / 2 + tall * 0.175f, tall * 0.1f, 0f, 1f };
            // The seat and lie where her own art meets the window's edge now.
            if (name == SeatPoint) return new[] { wide / 2, tall * 0.696f, 0f, 1f };
            if (name == LiePoint) return new[] { wide / 2, tall * 0.569f, 0f, 1f };
            string[] dots = { "head", "neck", "chest", "hips", "tail", "left hand", "right hand", "left foot", "right foot" };
            float[] downs = { 0.12f, 0.2f, 0.3f, 0.48f, 0.52f, 0.45f, 0.45f, 0.95f, 0.95f };
            float[] across = { 0.5f, 0.5f, 0.5f, 0.5f, 0.45f, 0.3f, 0.7f, 0.42f, 0.58f };
            int i = Math.Max(0, Array.IndexOf(dots, name));
            return new[] { wide * across[i], tall * downs[i], 0f, 1f };
        }

        // A zone's middle on a frame, from her wearable dots there: the head's above its dot, the hands, legs and feet between theirs.
        internal static float[] ZoneFrom(string zone, Func<string, float[]> dot, float tall)
        {
            Func<string, string, float[]> between = delegate(string one, string two) { float[] p = dot(one), q = dot(two); return new[] { (p[0] + q[0]) / 2, (p[1] + q[1]) / 2, 0f, 1f }; };
            if (zone == "head") { float[] head = dot("head"); return new[] { head[0], head[1] - tall * 0.08f, 0f, 1f }; }
            if (zone == "hands") return between("left hand", "right hand");
            if (zone == "feet") return between("left foot", "right foot");
            if (zone == "legs") { float[] hips = dot("hips"), feet = between("left foot", "right foot"); return new[] { (hips[0] + feet[0]) / 2, (hips[1] + feet[1]) / 2, 0f, 1f }; }
            float[] at = dot(zone == "waist" ? "hips" : zone);
            return new[] { at[0], at[1], 0f, 1f };
        }

        // A zone's reach at size 1, in the cell's pixels.
        internal static float ZoneReach(string zone, Func<string, float[]> dot, float tall)
        {
            Func<string, string, float> apart = delegate(string one, string two) { float[] p = dot(one), q = dot(two); return (float)Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1])); };
            switch (zone)
            {
                case "head": return tall * 0.145f;
                case "neck": return tall * 0.03f;
                case "tail": return tall * 0.035f;
                case "hands": return tall * 0.035f + apart("left hand", "right hand") / 2;
                case "feet": return tall * 0.035f + apart("left foot", "right foot") / 2;
                case "legs":
                    float[] hips = dot("hips"), left = dot("left foot"), right = dot("right foot");
                    float dx = (left[0] + right[0]) / 2 - hips[0], dy = (left[1] + right[1]) / 2 - hips[1];
                    return Math.Max(tall * 0.04f, (float)Math.Sqrt(dx * dx + dy * dy) * 0.35f);
                default: return tall * 0.045f;
            }
        }

        // The placed zone among these that a point in a frame's cell falls in, the smallest when two hold it; null for none.
        internal static string ZoneAt(WearAnchors anchors, string strip, int frame, float wide, float tall, float x, float y, string[] among)
        {
            if (anchors == null || anchors.Strips == null) return null;
            WearStrip found = Array.Find(anchors.Strips, one => one != null && one.Strip == strip);
            if (found == null || found.Points == null) return null;
            Func<string, float[]> dot = delegate(string name)
            {
                WearPoint one = Array.Find(found.Points, each => each != null && each.Name == name);
                return one == null || one.At == null || one.At.Length == 0 ? DotHome(name, wide, tall) : Point(one.At, frame);
            };
            string best = null;
            float bestReach = float.MaxValue;
            foreach (string zone in among)
            {
                WearPoint placed = Array.Find(found.Points, each => each != null && each.Name == ZoneLead + zone);
                if (placed == null || placed.At == null || placed.At.Length == 0) continue;
                float[] at = Point(placed.At, frame);
                float reach = ZoneReach(zone, dot, tall) * at[3], dx = x - at[0], dy = y - at[1];
                if (dx * dx + dy * dy <= reach * reach && reach < bestReach) { best = zone; bestReach = reach; }
            }
            return best;
        }

        // The fit written, or its file taken away when it holds nothing; the reason when it can't be.
        internal static string WriteFit(string body, WearAnchors fit)
        {
            string file = FitFile(body);
            if (file == null) return "Her mods folder isn't ready.";
            try
            {
                bool empty = fit == null || fit.Strips == null || Array.TrueForAll(fit.Strips, one => one == null || one.Points == null || one.Points.Length == 0);
                if (empty) { if (File.Exists(file)) File.Delete(file); return null; }
                Directory.CreateDirectory(FitsFolder);
                File.WriteAllText(file, Text(fit), new UTF8Encoding(false));
                return null;
            }
            catch (IOException error) { return "The fit couldn't be saved: " + error.Message; }
            catch (UnauthorizedAccessException error) { return "The fit couldn't be saved: " + error.Message; }
        }

        // The fit written into the model pack's own anchors.json: each fitted point in place of the pack's, its every frame
        // as fitted, its keys left out. The pack's other points and strips stay.
        internal static string SaveIntoPack(string body, WearAnchors fit)
        {
            if (body == null) return "Her own art has no pack to save into.";
            if (fit == null || fit.Strips == null) return null;
            WearAnchors pack = Copy(PackAnchorsIn(body)) ?? new WearAnchors { Format = 1, Strips = new WearStrip[0] };
            foreach (WearStrip strip in fit.Strips)
            {
                if (strip == null || strip.Points == null) continue;
                foreach (WearPoint point in strip.Points)
                {
                    if (point == null) continue;
                    WearPoint into = EnsurePoint(ref pack, strip.Strip, point.Name);
                    into.At = point.At;
                    into.Keys = null;
                    into.Behind = point.Behind;
                }
            }
            try
            {
                File.WriteAllText(Path.Combine(body, AnchorsFile), Text(pack), new UTF8Encoding(false));
                return null;
            }
            catch (IOException error) { return "The pack couldn't be written: " + error.Message; }
            catch (UnauthorizedAccessException error) { return "The pack couldn't be written: " + error.Message; }
        }
    }

    internal sealed partial class Companion
    {
        // A model's strip for the Anchors tab: the pack's own picture of it, or hers, and how many frames it holds.
        internal Bitmap StripArt(string body, string strip, out int frames)
        {
            int moveFrames;
            string moved = Mods.MoveStrip(strip, out moveFrames);
            if (moved != null)
            {
                Bitmap move = WearStrip(moved);
                frames = Math.Max(1, moveFrames);
                return move;
            }
            string stand = SpriteLead + strip + ".png";
            frames = Mods.OwnFramesOf(stand);
            Bitmap art = body == null ? null : WearStrip(Path.Combine(body, strip + ".png"));
            if (art == null && HasArt(stand))
                using (Stream image = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(Mods.StandArt(stand, LegacyArt)))
                    if (image != null) using (Bitmap read = new Bitmap(image)) art = new Bitmap(read);
            if (art == null) { frames = 1; return null; }
            if (frames <= 0 || art.Width % frames != 0) frames = Math.Max(1, art.Width / Math.Max(1, art.Height));
            return art;
        }

        // The zones a touch answers to by itself; tail and hands answer as the band under them until they have lines.
        private static readonly string[] Answering = { "head", "neck", "chest", "waist", "legs", "feet" };
        private string zonesFor;
        private int zonesRead;
        private WearAnchors zonesAnchors;

        // Her model's anchors as she wears them, read again at most once a second, as a stroke asks on every move and her
        // bubble on every frame.
        private WearAnchors AnchorsNow()
        {
            string body = SkinFolder;
            if (body != zonesFor || unchecked(Environment.TickCount - zonesRead) > 1000) { zonesFor = body; zonesRead = Environment.TickCount; zonesAnchors = Wear.AnchorsIn(body); }
            return zonesAnchors;
        }

        // Her bubble's or heart's point on the frame she shows, on screen, and its size; false when neither the fit nor the
        // pack placed it, which leaves it where it has always been.
        private bool FittedSpot(string name, out PointF screen, out float size)
        {
            screen = PointF.Empty;
            size = 1;
            Clip shown = drawnClip;
            if (shown == null || drawnCell < 0 || closeZoom > 1f) return false;
            // A strip with no point of its own takes its base strip's, as her bubble shows mostly while she talks.
            WearAnchors anchors = AnchorsNow();
            WearPoint placed = null;
            for (string title = shown.Title; title != null && placed == null; title = Wear.BaseStrip(title))
            {
                WearPoint one = Wear.PointIn(anchors, title, name);
                if (one != null && one.At != null && one.At.Length > 0) placed = one;
            }
            if (placed == null) return false;
            Bitmap art = Art(shown);
            if (art == null) return false;
            int width = art.Width / Math.Max(1, shown.Count);
            float tall = preferences.Size * shown.Height, wide = tall * width / art.Height;
            if (tall < 1 || wide < 1) return false;
            // The cell's point about her window's middle, mirrored facing left, as FittedZone reads it the other way.
            float[] at = Wear.Point(placed.At, drawnCell);
            float x = at[0] * wide / width - wide / 2f + shown.ShiftX * preferences.Size, y = at[1] * tall / art.Height - tall / 2f + shown.ShiftY * preferences.Size;
            if (facingLeft) x = -x;
            screen = new PointF(anchor.X + Width / 2f + x, anchor.Y + Height / 2f + y);
            size = at[3];
            return true;
        }

        // The seat or lie point placed on the frame she shows moves her art so it meets the window's top edge; nothing placed
        // leaves her as she has always sat. A strip with no point of its own takes her plain perch's or lie's.
        private void RestOn(Clip shown, int cell, int loopCell)
        {
            shown.Sits = 0;
            // A clip made from another's art (her dance) has no title of its own; it is never a perch or a lie.
            string title = shown.Title ?? "";
            bool sits = title.StartsWith("perch", StringComparison.Ordinal), lies = title.StartsWith("laydown", StringComparison.Ordinal);
            if (!sits && !lies || preferences.Size < 1) return;
            string name = sits ? Wear.SeatPoint : Wear.LiePoint;
            WearAnchors anchors = AnchorsNow();
            WearPoint placed = Wear.PointIn(anchors, shown.Title, name);
            int at = cell;
            if (placed == null || placed.At == null || placed.At.Length == 0) { placed = Wear.PointIn(anchors, sits ? "perch" : "laydown", name); at = loopCell; }
            if (placed == null || placed.At == null || placed.At.Length == 0) return;
            Bitmap art = Art(shown);
            if (art == null) return;
            float tall = preferences.Size * shown.Height;
            float y = Wear.Point(placed.At, at)[1] * tall / art.Height - tall / 2f + shown.ShiftY * preferences.Size;
            float edge = PaddingSize + preferences.Size * SitY - Height / 2f;
            shown.Sits = (edge - y) / preferences.Size;
        }

        // A touch zone placed by the user or the pack on the frame she shows, under a screen point; null leaves her bands.
        private string FittedZone(Point screen)
        {
            Clip shown = drawnClip;
            if (shown == null || drawnCell < 0 || closeZoom > 1f || frame == null) return null;
            WearAnchors anchors = AnchorsNow();
            Bitmap art = anchors == null ? null : Art(shown);
            if (art == null) return null;
            int width = art.Width / Math.Max(1, shown.Count);
            float tall = preferences.Size * shown.Height, wide = tall * width / art.Height;
            if (tall < 1 || wide < 1) return null;
            // Her cell is drawn about her window's middle, mirrored facing left; the plain strip's points fit both.
            Point at = PointToClient(screen);
            float x = at.X - Width / 2f, y = at.Y - Height / 2f;
            if (facingLeft) x = -x;
            float cellX = (x + wide / 2f - shown.ShiftX * preferences.Size) * width / wide, cellY = (y + tall / 2f - shown.ShiftY * preferences.Size) * art.Height / tall;
            switch (Wear.ZoneAt(anchors, shown.Title, drawnCell, width, art.Height, cellX, cellY, Answering))
            {
                case "head": return Touch.Head;
                case "neck": return Touch.Shoulders;
                case "chest": return Brain.SenpaiLive ? Touch.Upper ?? Touch.Unnamed : Touch.Tickled;
                case "waist": return Touch.Middle;
                case "legs": return Touch.Legs;
                case "feet": return Touch.Feet;
                default: return null;
            }
        }
    }
}

#if CHECKS
namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // The Anchors tab: its dots and shut folds; a dot keyed on two frames follows the pack's movement, its offsets
        // tweened; the fit kept apart and worn; Unkey and Reset dot.
        private void SmokeAnchorsTab(List<string> checks, string output)
        {
            if (mainframe == null) { checks.Add("LIMIT the Anchors tab: no Mainframe here"); return; }
            List<string> wrong = new List<string>();
            string fitFile = Wear.FitFile(ModList.ModelNow() == Mods.OwnModel ? null : ModList.SkinHome(ModList.ModelNow()));
            string kept = fitFile != null && File.Exists(fitFile) ? File.ReadAllText(fitFile) : null;
            try
            {
                if (fitFile != null && File.Exists(fitFile)) File.Delete(fitFile);
                mainframe.OpenColours();
                mainframe.ShowColourPart(2, null);
                System.Windows.Forms.Application.DoEvents();
                Mainframe.AnchorSheetForTest tab = mainframe.AnchorsForTest;
                if (tab == null) throw new Exception("The Anchors tab didn't open.");
                string shown = tab.Snapshot;
                if (!shown.StartsWith("idle | Wearable dots, open | Head, tween | Neck, tween |", StringComparison.Ordinal) || shown.IndexOf("Right foot, tween | Touch zones, folded | Sit and lie, folded | Bubble and heart, folded |", StringComparison.Ordinal) < 0)
                    wrong.Add("its list: " + shown);
                tab.Pick("tail");
                float[] before0 = tab.At(0), before5 = tab.At(5), before10 = tab.At(10), before20 = tab.At(20);
                tab.Go(0);
                tab.Place(before0[0] + 10, before0[1]);
                tab.Go(10);
                tab.Place(before10[0] + 30, before10[1] - 20);
                float[] at5 = tab.At(5), at20 = tab.At(20);
                int[] keys = tab.Keys;
                // Halfway between the keys the offset is halfway: 20 across and 10 up from where the pack has it then.
                if (keys.Length != 2 || keys[0] != 0 || keys[1] != 10 || Math.Abs(at5[0] - (before5[0] + 20)) > 0.6f || Math.Abs(at5[1] - (before5[1] - 10)) > 0.6f
                    || Math.Abs(at20[0] - (before20[0] + 30)) > 0.6f || Math.Abs(at20[1] - (before20[1] - 20)) > 0.6f)
                    wrong.Add("the tween between keys: keys " + string.Join(",", Array.ConvertAll(keys, k => k.ToString())) + ", frame 5 " + at5[0] + "," + at5[1] + " (pack " + before5[0] + "," + before5[1] + "), frame 20 " + at20[0] + "," + at20[1]);
                WearAnchors worn = Wear.AnchorsIn(ModList.ModelNow() == Mods.OwnModel ? null : ModList.SkinHome(ModList.ModelNow()));
                WearPoint tail = Wear.PointIn(worn, "idle", "tail");
                if (fitFile == null || !File.Exists(fitFile) || tail == null || tail.At == null || tail.At.Length < 11 || Math.Abs(tail.At[5][0] - at5[0]) > 0.6f)
                    wrong.Add("the fit wasn't kept apart and worn: " + (fitFile != null && File.Exists(fitFile)) + ", " + (tail == null ? "no tail" : tail.At.Length + " frames"));
                tab.Go(10);
                tab.Press("Unkey");
                if (tab.Keys.Length != 1) wrong.Add("Unkey left " + tab.Keys.Length + " keys");
                tab.Go(0);
                tab.Picture(Path.Combine(output, "anchors-tab.png"));
                tab.Press("Reset dot");
                if (tab.Keys.Length != 0 || (fitFile != null && File.Exists(fitFile)) || Math.Abs(tab.At(5)[0] - before5[0]) > 0.6f) wrong.Add("Reset dot didn't put the pack's tail back");
                if (shown.IndexOf("Tail", StringComparison.Ordinal) < 0 && tab.Snapshot.IndexOf("Tail (idle, frame 1)", StringComparison.Ordinal) < 0) wrong.Add("its heading: " + tab.Snapshot);
            }
            finally
            {
                mainframe.CloseAnchors();
                mainframe.CloseColours();
                if (fitFile != null) { if (kept != null) File.WriteAllText(fitFile, kept); else if (File.Exists(fitFile)) File.Delete(fitFile); }
            }
            if (wrong.Count > 0) throw new Exception("The Anchors tab went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the Anchors tab: Colours | Wearables | Anchors, its nine wearable dots under WEARABLE DOTS and the other three folds shut; the tail keyed on frames 1 and 11 follows the pack's movement, its offset tweened between and held after; the fit is kept apart from the pack and worn; Unkey takes a key away and Reset dot puts the pack's back (anchors-tab.png)");
        }

        // Touch zones: the fit worn over the pack keeps the pack's other points; the fold's eight zones; a zone placed and
        // sized is kept in the fit, found under a point in its cell and under her on screen; Reset dot takes it away.
        private void SmokeFitZones(List<string> checks, string output)
        {
            if (mainframe == null) { checks.Add("LIMIT touch zones: no Mainframe here"); return; }
            List<string> wrong = new List<string>();
            WearAnchors pack = new WearAnchors { Format = 1, Strips = new[] { new WearStrip { Strip = "idle", Points = new[] { new WearPoint { Name = "head", At = new[] { new float[] { 1, 2, 0, 1 } } }, new WearPoint { Name = "tail", At = new[] { new float[] { 3, 4, 0, 1 } } } } }, new WearStrip { Strip = "walk", Points = new WearPoint[0] } } };
            WearAnchors fitted = new WearAnchors { Format = 1, Strips = new[] { new WearStrip { Strip = "idle", Points = new[] { new WearPoint { Name = "tail", At = new[] { new float[] { 9, 9, 0, 1 } } } } } } };
            WearAnchors merged = Wear.Merged(fitted, pack);
            WearPoint head = Wear.PointIn(merged, "idle", "head"), tail = Wear.PointIn(merged, "idle", "tail");
            if (head == null || tail == null || tail.At[0][0] != 9 || merged.Strips.Length != 2) wrong.Add("the fit over the pack: head " + (head != null) + ", tail " + (tail == null ? "none" : tail.At[0][0].ToString()) + ", strips " + merged.Strips.Length);
            string body = ModList.ModelNow() == Mods.OwnModel ? null : ModList.SkinHome(ModList.ModelNow());
            string fitFile = Wear.FitFile(body);
            string kept = fitFile != null && File.Exists(fitFile) ? File.ReadAllText(fitFile) : null;
            try
            {
                if (fitFile != null && File.Exists(fitFile)) File.Delete(fitFile);
                mainframe.OpenColours();
                mainframe.ShowColourPart(2, null);
                System.Windows.Forms.Application.DoEvents();
                Mainframe.AnchorSheetForTest tab = mainframe.AnchorsForTest;
                if (tab == null) throw new Exception("The Anchors tab didn't open.");
                tab.Strip("idle");
                tab.Fold("Touch zones");
                tab.Pick("zone chest");
                string shown = tab.Snapshot;
                if (shown.IndexOf("Wearable dots, folded | Touch zones, open | Head, tween | Neck, tween | Chest, tween | Waist, tween | Tail, tween | Hands, tween | Legs, tween | Feet, tween | Sit and lie, folded", StringComparison.Ordinal) < 0 || shown.IndexOf("Chest (idle, frame 1)", StringComparison.Ordinal) < 0)
                    wrong.Add("its fold: " + shown);
                float[] was = tab.At(0);
                float reachWas = tab.Reach(0);
                tab.Go(0);
                tab.Place(was[0] + 4, was[1] + 2);
                tab.SizeTo(1.5f);
                float[] now = tab.At(0);
                float reach = tab.Reach(0);
                if (Math.Abs(now[0] - (was[0] + 4)) > 0.6f || Math.Abs(now[3] - 1.5f) > 0.01f || Math.Abs(reach - reachWas * 1.5f) > 0.6f)
                    wrong.Add("placed and sized: " + now[0] + "," + now[1] + " size " + now[3] + ", reach " + reach + " from " + reachWas);
                WearAnchors worn = Wear.AnchorsIn(body);
                int frames;
                Bitmap art = StripArt(body, "idle", out frames);
                float cellTall = art == null ? 100 : art.Height, cellWide = art == null ? 100 : art.Width / Math.Max(1, frames);
                if (art != null) art.Dispose();
                string inside = Wear.ZoneAt(worn, "idle", 0, cellWide, cellTall, now[0] + reach * 0.5f, now[1], Wear.Zones);
                string outside = Wear.ZoneAt(worn, "idle", 0, cellWide, cellTall, now[0] + reach * 3, now[1], Wear.Zones);
                if (inside != "chest" || outside != null || Wear.PointIn(worn, "idle", "head") == null)
                    wrong.Add("found in its cell: inside " + (inside ?? "nothing") + ", outside " + (outside ?? "nothing") + ", the pack's head kept " + (Wear.PointIn(worn, "idle", "head") != null));
                // On screen: the waist placed on every idle frame answers a touch at its middle as her middle.
                tab.Pick("zone waist");
                tab.Go(0);
                float[] first = tab.At(0);
                tab.Place(first[0], first[1]);
                zonesFor = "-";
                if (drawnClip == idle && drawnCell >= 0 && closeZoom <= 1f)
                {
                    float[] waist = tab.At(drawnCell);
                    Bitmap drawn = Art(idle);
                    int width = drawn.Width / Math.Max(1, idle.Count);
                    float tall = preferences.Size * idle.Height, wide = tall * width / drawn.Height;
                    float x = waist[0] * wide / width - wide / 2f + idle.ShiftX * preferences.Size, y = waist[1] * tall / drawn.Height - tall / 2f + idle.ShiftY * preferences.Size;
                    if (facingLeft) x = -x;
                    Point screen = PointToScreen(new Point((int)Math.Round(x + Width / 2f), (int)Math.Round(y + Height / 2f)));
                    string answer = FittedZone(screen);
                    if (answer != Touch.Middle) wrong.Add("on screen: the waist answered " + (answer ?? "nothing"));
                }
                else checks.Add("LIMIT touch zones on screen: she wasn't standing in idle");
                tab.Pick("zone chest");
                tab.Go(0);
                tab.Picture(Path.Combine(output, "touch-zones.png"));
                tab.Press("Reset dot");
                if (Wear.PointIn(Wear.FitAnchors(body), "idle", "zone chest") != null) wrong.Add("Reset dot left the chest zone in the fit");
            }
            finally
            {
                zonesFor = "-";
                mainframe.CloseAnchors();
                mainframe.CloseColours();
                if (fitFile != null) { if (kept != null) File.WriteAllText(fitFile, kept); else if (File.Exists(fitFile)) File.Delete(fitFile); }
            }
            if (wrong.Count > 0) throw new Exception("Touch zones went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS touch zones: the fit over the pack keeps the pack's other points; TOUCH ZONES opens with its eight zones, WEARABLE DOTS folding; the chest placed and sized 1.5 is kept in the fit, its reach half again, found under a point inside it and not outside; the waist placed under her on screen answers as her middle; Reset dot takes the chest away (touch-zones.png)");
        }

        // A clip shown on its first frame, for a check: her own drawing may have moved on since.
        private bool Shows(Clip clip)
        {
            drawnClip = clip;
            drawnCell = 0;
            return true;
        }

        // Her seat and lie: the fold's two rows; unplaced, her perch and lie art stay as drawn; the seat placed on her perch
        // meets the window's top edge, as the lie placed does lying, and a strip with none takes the plain one's; Reset dot
        // takes it away.
        private void SmokeFitSeat(List<string> checks, string output)
        {
            if (mainframe == null) { checks.Add("LIMIT her seat and lie: no Mainframe here"); return; }
            List<string> wrong = new List<string>();
            string body = ModList.ModelNow() == Mods.OwnModel ? null : ModList.SkinHome(ModList.ModelNow());
            string fitFile = Wear.FitFile(body);
            string kept = fitFile != null && File.Exists(fitFile) ? File.ReadAllText(fitFile) : null;
            Func<Clip, int, string, string> meets = delegate(Clip clip, int cell, string name)
            {
                zonesFor = "-";
                RestOn(clip, cell, cell);
                Bitmap art = Art(clip);
                WearPoint placed = Wear.PointIn(AnchorsNow(), clip.Title, name) ?? Wear.PointIn(AnchorsNow(), clip == perch || clip == perchTalk ? "perch" : "laydown", name);
                if (art == null || placed == null) return "no art or point for " + clip.Title;
                float tall = preferences.Size * clip.Height;
                float y = Wear.Point(placed.At, cell)[1] * tall / art.Height - tall / 2f + clip.ShiftY * preferences.Size;
                float edge = PaddingSize + preferences.Size * SitY - Height / 2f;
                return Math.Abs(y - edge) > 0.5f ? clip.Title + "'s " + name + " sat at " + y + ", the edge at " + edge : null;
            };
            try
            {
                if (fitFile != null && File.Exists(fitFile)) File.Delete(fitFile);
                zonesFor = "-";
                bool packSeat = Wear.PointIn(Wear.PackAnchorsIn(body), "perch", Wear.SeatPoint) != null;
                RestOn(perch, 0, 0);
                if (!packSeat && perch.Sits != 0) wrong.Add("an unplaced seat moved her perch by " + perch.Sits);
                mainframe.OpenColours();
                mainframe.ShowColourPart(2, null);
                System.Windows.Forms.Application.DoEvents();
                Mainframe.AnchorSheetForTest tab = mainframe.AnchorsForTest;
                if (tab == null) throw new Exception("The Anchors tab didn't open.");
                tab.Strip("perch");
                tab.Fold("Sit and lie");
                string shown = tab.Snapshot;
                if (shown.IndexOf("Wearable dots, folded | Touch zones, folded | Sit and lie, open | Seat, tween | Lie, tween | Bubble and heart, folded", StringComparison.Ordinal) < 0 || shown.IndexOf("Seat (perch, frame 1)", StringComparison.Ordinal) < 0)
                    wrong.Add("its fold: " + shown);
                // The seat placed lower on her perch: her art moves up so the point meets the edge.
                tab.Go(0);
                float[] was = tab.At(0);
                tab.Place(was[0], was[1] + 20);
                if (Wear.PointIn(Wear.FitAnchors(body), "perch", Wear.SeatPoint) == null) wrong.Add("the seat wasn't kept in the fit");
                string off = meets(perch, 0, Wear.SeatPoint);
                if (off != null) wrong.Add(off);
                if (perch.Sits >= 0) wrong.Add("a seat placed lower didn't lift her perch: " + perch.Sits);
                if (Art(perchTalk) != null) { off = meets(perchTalk, 0, Wear.SeatPoint); if (off != null) wrong.Add("talking: " + off); }
                tab.Picture(Path.Combine(output, "sit-and-lie.png"));
                tab.Press("Reset dot");
                zonesFor = "-";
                RestOn(perch, 0, 0);
                if (Wear.PointIn(Wear.FitAnchors(body), "perch", Wear.SeatPoint) != null || !packSeat && perch.Sits != 0) wrong.Add("Reset dot left the seat");
                // The lie placed on her laydown meets the edge too.
                tab.Strip("laydown");
                tab.Pick(Wear.LiePoint);
                tab.Go(0);
                float[] lieWas = tab.At(0);
                tab.Place(lieWas[0], lieWas[1] - 12);
                if (Art(laydown) != null) { off = meets(laydown, 0, Wear.LiePoint); if (off != null) wrong.Add(off); }
                else checks.Add("LIMIT her lie on screen: her laydown art wasn't loaded");
                tab.Press("Reset dot");
            }
            finally
            {
                zonesFor = "-";
                perch.Sits = perchTalk.Sits = laydown.Sits = 0;
                mainframe.CloseAnchors();
                mainframe.CloseColours();
                if (fitFile != null) { if (kept != null) File.WriteAllText(fitFile, kept); else if (File.Exists(fitFile)) File.Delete(fitFile); }
            }
            if (wrong.Count > 0) throw new Exception("Sit and lie went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS sit and lie: SIT AND LIE opens with Seat and Lie; unplaced, her perch stays as drawn; the seat placed is kept in the fit and meets the window's top edge, talking too; the lie placed meets it lying; Reset dot takes them away (sit-and-lie.png)");
        }

        // Her bubble and heart: the fold's two rows, the bubble with no size; unplaced they stay where they always were; the
        // bubble placed is where her bubble meets her on screen, the heart placed and sized is kept with its size; Reset dot
        // takes it away.
        private void SmokeFitSpots(List<string> checks, string output)
        {
            if (mainframe == null) { checks.Add("LIMIT her bubble and heart: no Mainframe here"); return; }
            List<string> wrong = new List<string>();
            string body = ModList.ModelNow() == Mods.OwnModel ? null : ModList.SkinHome(ModList.ModelNow());
            string fitFile = Wear.FitFile(body);
            string kept = fitFile != null && File.Exists(fitFile) ? File.ReadAllText(fitFile) : null;
            try
            {
                if (fitFile != null && File.Exists(fitFile)) File.Delete(fitFile);
                zonesFor = "-";
                PointF spot;
                float spotSize;
                bool packBubble = Wear.PointIn(Wear.PackAnchorsIn(body), "idle", Wear.BubblePoint) != null;
                if (!packBubble && drawnClip == idle && FittedSpot(Wear.BubblePoint, out spot, out spotSize)) wrong.Add("an unplaced bubble was placed");
                mainframe.OpenColours();
                mainframe.ShowColourPart(2, null);
                System.Windows.Forms.Application.DoEvents();
                Mainframe.AnchorSheetForTest tab = mainframe.AnchorsForTest;
                if (tab == null) throw new Exception("The Anchors tab didn't open.");
                tab.Strip("idle");
                tab.Fold("Bubble and heart");
                string shown = tab.Snapshot;
                if (shown.IndexOf("Wearable dots, folded | Touch zones, folded | Sit and lie, folded | Bubble and heart, open | Bubble, tween | Heart, tween |", StringComparison.Ordinal) < 0 || shown.IndexOf("Bubble (idle, frame 1)", StringComparison.Ordinal) < 0)
                    wrong.Add("its fold: " + shown);
                // The bubble placed on every idle frame: her bubble meets her there on screen.
                tab.Go(0);
                float[] was = tab.At(0);
                tab.Place(was[0] + 6, was[1] - 4);
                zonesFor = "-";
                if (drawnClip == idle && drawnCell >= 0 && closeZoom <= 1f)
                {
                    float[] bubble = tab.At(drawnCell);
                    Bitmap drawn = Art(idle);
                    int width = drawn.Width / Math.Max(1, idle.Count);
                    float tall = preferences.Size * idle.Height, wide = tall * width / drawn.Height;
                    float x = bubble[0] * wide / width - wide / 2f + idle.ShiftX * preferences.Size, y = bubble[1] * tall / drawn.Height - tall / 2f + idle.ShiftY * preferences.Size;
                    if (facingLeft) x = -x;
                    Point want = Point.Round(new PointF(anchor.X + Width / 2f + x, anchor.Y + Height / 2f + y)), head = Head();
                    if (Math.Abs(head.X - want.X) > 1 || Math.Abs(head.Y - want.Y) > 1) wrong.Add("her bubble met her at " + head + ", not " + want);
                }
                else checks.Add("LIMIT her bubble on screen: she wasn't standing in idle");
                // The heart placed and sized half again.
                tab.Pick(Wear.HeartPoint);
                tab.Go(0);
                float[] heartWas = tab.At(0);
                tab.Place(heartWas[0] - 5, heartWas[1] + 3);
                tab.SizeTo(1.5f);
                float[] heartNow = tab.At(0);
                WearPoint heart = Wear.PointIn(Wear.FitAnchors(body), "idle", Wear.HeartPoint);
                if (heart == null || heart.At == null || heart.At.Length == 0 || Math.Abs(heartNow[3] - 1.5f) > 0.01f || Math.Abs(heartNow[0] - (heartWas[0] - 5)) > 0.6f)
                    wrong.Add("the heart placed and sized: " + heartNow[0] + "," + heartNow[1] + " size " + heartNow[3] + ", in the fit " + (heart != null));
                zonesFor = "-";
                if (drawnClip == idle && drawnCell >= 0 && closeZoom <= 1f && (!FittedSpot(Wear.HeartPoint, out spot, out spotSize) || Math.Abs(spotSize - 1.5f) > 0.01f))
                    wrong.Add("the heart on screen wasn't placed at its size");
                tab.Picture(Path.Combine(output, "bubble-heart.png"));
                // The strip menu: her main strips, then More with her standing, perched and lying animations and the pack's moves.
                string menu = tab.StripsShown;
                if (!menu.StartsWith("idle | walk | grin | dance | dangle | sleep | perch | laydown | - | More > Standing: ", StringComparison.Ordinal) || menu.IndexOf("Perched: perch_arrive,", StringComparison.Ordinal) < 0
                    || menu.IndexOf("perch_talk", StringComparison.Ordinal) < 0 || menu.IndexOf("Lying: laydown_blink", StringComparison.Ordinal) < 0 || menu.IndexOf("mouth", StringComparison.Ordinal) >= 0)
                    wrong.Add("the strip menu: " + menu);
                tab.Strip("perch_talk");
                tab.Pick(Wear.BubblePoint);
                tab.PictureStrips(Path.Combine(output, "bubble-strips.png"), "Perched");
                // A bubble placed on her perch is where it shows while she talks perched; one placed on perch_talk is its own.
                Clip drawnWas = drawnClip;
                int cellWas = drawnCell;
                try
                {
                    perchTalk.Load(false);
                    tab.Strip("perch");
                    tab.Go(0);
                    float[] perchAt = tab.At(0);
                    tab.Place(perchAt[0] + 4, perchAt[1] + 10);
                    zonesFor = "-";
                    drawnClip = perchTalk;
                    drawnCell = 0;
                    PointF fromPerch, ownTalk = PointF.Empty;
                    Bitmap talkArt = Art(perchTalk);
                    int talkHigh = talkArt == null ? 0 : talkArt.Height;
                    if (talkHigh == 0 || closeZoom > 1f) checks.Add("LIMIT her bubble while she talks perched: her perch_talk art wasn't loaded");
                    else if (!Shows(perchTalk) || !FittedSpot(Wear.BubblePoint, out fromPerch, out spotSize)) wrong.Add("talking perched, her bubble didn't take her perch's");
                    else
                    {
                        tab.Strip("perch_talk");
                        tab.Go(0);
                        float[] talkAt = tab.At(0);
                        tab.Place(talkAt[0], talkAt[1] + 20);
                        zonesFor = "-";
                        float want = (talkAt[1] + 20 - (perchAt[1] + 10)) * preferences.Size * perchTalk.Height / talkHigh;
                        if (!Shows(perchTalk) || !FittedSpot(Wear.BubblePoint, out ownTalk, out spotSize) || Math.Abs(ownTalk.Y - fromPerch.Y - want) > 1.5f)
                            wrong.Add("perch_talk's own bubble: " + ownTalk.Y + " from " + fromPerch.Y + ", wanted " + want + " from it");
                        tab.Press("Reset dot");
                    }
                    tab.Strip("perch");
                    tab.Press("Reset dot");
                }
                finally { drawnClip = drawnWas; drawnCell = cellWas; zonesFor = "-"; }
                tab.Strip("idle");
                tab.Pick(Wear.HeartPoint);
                tab.Press("Reset dot");
                if (Wear.PointIn(Wear.FitAnchors(body), "idle", Wear.HeartPoint) != null) wrong.Add("Reset dot left the heart in the fit");
            }
            finally
            {
                zonesFor = "-";
                mainframe.CloseAnchors();
                mainframe.CloseColours();
                if (fitFile != null) { if (kept != null) File.WriteAllText(fitFile, kept); else if (File.Exists(fitFile)) File.Delete(fitFile); }
            }
            if (wrong.Count > 0) throw new Exception("Her bubble and heart went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS her bubble and heart: BUBBLE AND HEART opens with its two rows; unplaced they stay where they always were; the bubble placed is where her bubble meets her on screen; the heart placed and sized 1.5 is kept in the fit and shown at that size; Reset dot takes it away; the strip menu holds her main strips and More with every other animation and the pack's moves; talking perched, her bubble takes her perch's, perch_talk's own over it (bubble-heart.png, bubble-strips.png)");
        }
    }
}
#endif
