using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;

namespace CapriDesktop
{
    // What she wears, in slots: items pinned to a body's anchors (anchors.json), each frame, behind her or in front.
    // Put together once as a strip loads, so an outfit costs her no more per tick than a plain skin.
    [DataContract]
    internal sealed class WearAnchors
    {
        [DataMember(Name = "format")] public int Format;
        [DataMember(Name = "strips")] public WearStrip[] Strips;
    }

    [DataContract]
    internal sealed class WearStrip
    {
        [DataMember(Name = "strip")] public string Strip;
        [DataMember(Name = "points")] public WearPoint[] Points;
    }

    // One anchor through a strip: x, y in the cell's pixels, angle in degrees (clockwise), size; one entry a frame, the last
    // kept for the frames after it, so a point that never moves is one entry.
    [DataContract]
    internal sealed class WearPoint
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "at")] public float[][] At;
        // The frames an editor keyed by hand; the frames between are tweened from them. Not read when she wears it.
        [DataMember(Name = "keys", EmitDefaultValue = false)] public int[] Keys;
        // The frames where this point is behind her, another part of her covering it: a piece pinned there goes under her
        // on those frames, and in its own layer on the rest.
        [DataMember(Name = "behind", EmitDefaultValue = false)] public int[] Behind;
        // A guide: a path of straight lines drawn for this point, which its tweens follow between keys. Not read when she wears it.
        [DataMember(Name = "guide", EmitDefaultValue = false)] public float[][] Guide;
    }

    [DataContract]
    internal sealed class WearList
    {
        [DataMember(Name = "format")] public int Format;
        [DataMember(Name = "items")] public WearItem[] Items;
    }

    [DataContract]
    internal sealed class WearItem
    {
        [DataMember(Name = "slot")] public string Slot;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "parts")] public WearPart[] Parts;
        // Every slot it covers when it covers more than one (a dress over top and pants), each part at its own anchor.
        [DataMember(Name = "slots", EmitDefaultValue = false)] public string[] Slots;
        // Its layer within a slot: two items in one slot at different orders are both worn, the lower under the higher (a
        // singlet under a vest); at the same order the later takes it over.
        [DataMember(Name = "order", EmitDefaultValue = false)] public int Order;

        internal string[] Covers
        {
            get
            {
                List<string> all = new List<string>();
                foreach (string one in Slots ?? new string[0]) if (!string.IsNullOrEmpty(one) && !all.Contains(one)) all.Add(one);
                if (!string.IsNullOrEmpty(Slot) && !all.Contains(Slot)) all.Insert(0, Slot);
                return all.ToArray();
            }
        }
    }

    // A piece of an item and where it hangs. One with swap changes layer when she faces the other way, as a far ear does.
    [DataContract]
    internal sealed class WearPart
    {
        [DataMember(Name = "picture")] public string Picture;
        [DataMember(Name = "anchor")] public string Anchor;
        [DataMember(Name = "layer")] public string Layer;
        [DataMember(Name = "pivot")] public float[] Pivot;
        [DataMember(Name = "angle")] public float Angle;
        [DataMember(Name = "scale")] public float Scale;
        [DataMember(Name = "sway")] public float Sway;
        [DataMember(Name = "swap")] public bool Swap;
        [DataMember(Name = "cells")] public int Cells;
        [DataMember(Name = "strips")] public string[] Strips;
        [IgnoreDataMember] internal string Folder;
    }

    internal static partial class Wear
    {
        internal const string AnchorsFile = Mods.WearAnchorsFile, ListFile = Mods.WearListFile;
        internal const int LargestSide = 2048;

        private static readonly Dictionary<string, object> read = new Dictionary<string, object>();

        private static T Read<T>(string file) where T : class
        {
            string key;
            try { if (!File.Exists(file)) return null; key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            lock (read) { object kept; if (read.TryGetValue(key, out kept)) return kept as T; }
            T made = null;
            try
            {
                // Saved by an editor that marks UTF-8 at its start, which the reader doesn't skip.
                byte[] all = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(File.ReadAllBytes(file)).TrimStart('﻿'));
                using (MemoryStream bytes = new MemoryStream(all))
                    made = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(T)).ReadObject(bytes) as T;
            }
            catch (Exception error)
            {
                if (!(error is SerializationException || error is IOException || error is UnauthorizedAccessException)) throw;
                Brain.Log("mods", -1, "Wearables: " + Path.GetFileName(file) + " can't be read: " + error.Message);
            }
            lock (read) read[key] = made;
            return made;
        }

        // A body's anchors as she wears them: the pack's, each point the user fitted (the Anchors tab) in place of its own.
        internal static WearAnchors AnchorsIn(string folder) { return Merged(FitAnchors(folder), PackAnchorsIn(folder)); }

        internal static WearList ListIn(string folder) { return folder == null ? null : Read<WearList>(Path.Combine(folder, ListFile)); }

        // A wearables pack's pieces drawn over her whatever their layer or her points' behind frames, for a preview that must
        // show the piece picked; the same picture when nothing applies.
        internal static Bitmap OverHer(Bitmap original, string name, string body, string folder, int cellWidth)
        {
            if (original == null || cellWidth <= 0 || original.Width % cellWidth != 0) return original;
            string strip = Mods.StripOf(name);
            WearList list = ListIn(folder);
            WearAnchors anchors = AnchorsIn(body);
            WearStrip points = anchors == null || anchors.Strips == null ? null : Array.Find(anchors.Strips, each => each != null && each.Strip == strip);
            if (list == null || list.Items == null || points == null || points.Points == null) return original;
            List<WearPart> parts = new List<WearPart>();
            foreach (WearItem item in list.Items)
                if (item != null && item.Parts != null)
                    foreach (WearPart part in item.Parts)
                        if (part != null && (part.Strips == null || part.Strips.Length == 0 || Array.IndexOf(part.Strips, strip) >= 0))
                            parts.Add(new WearPart { Picture = part.Picture, Anchor = part.Anchor, Layer = "front", Pivot = part.Pivot, Angle = part.Angle, Scale = part.Scale, Sway = part.Sway, Cells = part.Cells, Strips = part.Strips, Folder = folder });
            if (parts.Count == 0) return original;
            WearPoint[] front = Array.ConvertAll(points.Points, one => one == null ? null : new WearPoint { Name = one.Name, At = one.At });
            Bitmap made = Compose(original, cellWidth, false, front, parts, LoadPart);
            if (made != original) original.Dispose();
            return made;
        }

        // Her own art's anchors, carried in her build, so wearables fit her with no model pack on; null until there are some.
        private static WearAnchors ownAnchors;
        private static bool ownRead;

        internal static WearAnchors OwnAnchors
        {
            get
            {
                if (ownRead) return ownAnchors;
                ownRead = true;
                try
                {
                    using (Stream carried = typeof(Wear).Assembly.GetManifestResourceStream("Capri.Anchors.json"))
                        if (carried != null) using (StreamReader text = new StreamReader(carried)) ownAnchors = Parse<WearAnchors>(text.ReadToEnd());
                }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                return ownAnchors;
            }
        }

        // What is worn, bottom first: the body's own items, then each skin over it; a later item in a slot takes it over.
        internal static List<WearItem> Worn(string body, string[] over)
        {
            // Bottom first; an item takes over any earlier one sharing a slot at its order, then all are drawn lowest order first.
            List<WearItem> worn = new List<WearItem>();
            List<string> folders = new List<string>();
            if (body != null) folders.Add(body);
            foreach (string entry in over ?? new string[0]) folders.Add(entry.TrimStart('=', '~'));
            foreach (string folder in folders)
            {
                WearList list = Read<WearList>(Path.Combine(folder, ListFile));
                if (list == null || list.Items == null) continue;
                foreach (WearItem item in list.Items)
                {
                    string[] covers = item == null ? new string[0] : item.Covers;
                    if (covers.Length == 0 || item.Parts == null) continue;
                    foreach (WearPart part in item.Parts) if (part != null) part.Folder = folder;
                    worn.RemoveAll(earlier => earlier.Order == item.Order && Array.Exists(earlier.Covers, slot => Array.Exists(covers, mine => string.Equals(mine, slot, StringComparison.OrdinalIgnoreCase))));
                    worn.Add(item);
                }
            }
            List<WearItem> layered = new List<WearItem>();
            foreach (int order in worn.ConvertAll(item => item.Order).Distinct().OrderBy(one => one)) layered.AddRange(worn.FindAll(item => item.Order == order));
            return layered;
        }

        // Her strip picture with what she wears put on it, or the same picture when nothing applies. name is the resource
        // name ("Capri.Sprite.idle_flipped.png"); a new picture replaces original, which is then let go.
        internal static Bitmap On(Bitmap original, string name, string body, string[] over, int cellWidth)
        {
            if (original == null || cellWidth <= 0 || original.Width % cellWidth != 0) return original;
            string strip = Mods.StripOf(name);
            bool flipped = name.EndsWith("_flipped.png", StringComparison.Ordinal);
            List<WearItem> worn = Worn(body, over);
            if (worn.Count == 0) return original;
            WearAnchors anchors = AnchorsIn(body);
            // A _flipped strip is her left art the same way round, mirrored as she is drawn, so the plain strip's points fit it;
            // one drawn differently can have its own entry ("idle_flipped").
            WearStrip points = anchors == null || anchors.Strips == null ? null : (flipped ? Array.Find(anchors.Strips, each => each != null && each.Strip == strip + "_flipped") : null)
                ?? Array.Find(anchors.Strips, each => each != null && each.Strip == strip);
            if (points == null || points.Points == null) return original;
            List<WearPart> parts = new List<WearPart>();
            foreach (WearItem item in worn)
                foreach (WearPart part in item.Parts)
                    if (part != null && (part.Strips == null || part.Strips.Length == 0 || Array.IndexOf(part.Strips, strip) >= 0)) parts.Add(part);
            if (parts.Count == 0) return original;
            Bitmap made = Compose(original, cellWidth, flipped, points.Points, parts, LoadPart);
            if (made == original) return original;
            original.Dispose();
            return made;
        }

        private static Bitmap LoadPart(WearPart part)
        {
            if (part.Folder == null || part.Picture == null || !Mods.WearPicture.IsMatch(part.Picture)) return null;
            string file = Path.Combine(part.Folder, part.Picture);
            try
            {
                if (!File.Exists(file)) return null;
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                using (Bitmap picture = new Bitmap(bytes))
                {
                    if (picture.Width > LargestSide * 8 || picture.Height > LargestSide) return null;
                    return new Bitmap(picture);
                }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is OutOfMemoryException || error is System.Runtime.InteropServices.ExternalException)) throw;
                Brain.Log("mods", -1, "Wearables: " + part.Picture + " can't be read: " + error.Message);
                return null;
            }
        }

        internal static bool Behind(WearPart part, bool flipped)
        {
            bool behind = string.Equals(part.Layer, "behind", StringComparison.OrdinalIgnoreCase);
            return part.Swap && flipped ? !behind : behind;
        }

        // Each frame: what goes behind her, then her own cell, then what goes in front, each piece turned and sized by its
        // anchor in that frame. Pure: the pictures come from load, so the checks can feed their own.
        internal static Bitmap Compose(Bitmap body, int cellWidth, bool flipped, WearPoint[] points, List<WearPart> parts, Func<WearPart, Bitmap> load)
        {
            int cells = body.Width / cellWidth, high = body.Height;
            Dictionary<WearPart, Bitmap> pictures = new Dictionary<WearPart, Bitmap>();
            try
            {
                foreach (WearPart part in parts)
                {
                    WearPoint point = Array.Find(points, each => each != null && each.Name == part.Anchor && each.At != null && each.At.Length > 0);
                    if (point == null) continue;
                    Bitmap picture = load(part);
                    if (picture != null) pictures[part] = picture;
                }
                if (pictures.Count == 0) return body;
                Bitmap made = new Bitmap(body.Width, high, PixelFormat.Format32bppArgb);
                using (Graphics paper = Graphics.FromImage(made))
                {
                    paper.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    paper.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    paper.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int cell = 0; cell < cells; cell++)
                    {
                        Rectangle box = new Rectangle(cell * cellWidth, 0, cellWidth, high);
                        paper.SetClip(box);
                        foreach (bool behindPass in new[] { true, false })
                        {
                            if (!behindPass) paper.DrawImage(body, box, box, GraphicsUnit.Pixel);
                            foreach (WearPart part in parts)
                            {
                                Bitmap picture;
                                if (!pictures.TryGetValue(part, out picture)) continue;
                                WearPoint point = Array.Find(points, each => each != null && each.Name == part.Anchor && each.At != null && each.At.Length > 0);
                                bool under = point.Behind != null && Array.IndexOf(point.Behind, cell) >= 0 || Behind(part, flipped);
                                if (under != behindPass) continue;
                                float[] at = point.At[Math.Min(cell, point.At.Length - 1)];
                                if (at == null || at.Length < 2) continue;
                                float angle = (at.Length > 2 ? at[2] : 0) + part.Angle + (float)(part.Sway * Math.Sin(2 * Math.PI * cell / Math.Max(1, cells)));
                                float size = (at.Length > 3 && at[3] > 0 ? at[3] : 1) * (part.Scale > 0 ? part.Scale : 1);
                                int pieces = Math.Max(1, part.Cells), wide = picture.Width / pieces;
                                if (wide <= 0) continue;
                                Rectangle from = new Rectangle(cell % pieces * wide, 0, wide, picture.Height);
                                float pivotX = part.Pivot != null && part.Pivot.Length > 1 ? part.Pivot[0] : wide / 2f, pivotY = part.Pivot != null && part.Pivot.Length > 1 ? part.Pivot[1] : 0;
                                GraphicsState saved = paper.Save();
                                paper.TranslateTransform(box.Left + at[0], at[1]);
                                paper.RotateTransform(angle);
                                paper.ScaleTransform(size, size);
                                paper.DrawImage(picture, new RectangleF(-pivotX, -pivotY, wide, picture.Height), from, GraphicsUnit.Pixel);
                                paper.Restore(saved);
                            }
                        }
                    }
                    paper.ResetClip();
                }
                return made;
            }
            finally { foreach (Bitmap picture in pictures.Values) picture.Dispose(); }
        }
    }
}

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A model's first idle frame wearing its outfit, the wearable given drawn over her so it shows even where it sits
        // behind her: for the Wearables tab, null when there is no art. model is a model pack's id, or hers (Mods.OwnModel).
        internal Bitmap WearingPicture(string model, string wearable)
        {
            Mods mods = ModList;
            if (mods == null) return null;
            const string stand = "Capri.Sprite.idle.png";
            int frames = Mods.OwnFramesOf(stand);
            if (frames <= 0 || !HasArt(stand)) return null;
            int cell = ArtSize(stand).Width / frames;
            string body = string.Equals(model, Mods.OwnModel, StringComparison.OrdinalIgnoreCase) ? null : mods.SkinHome(model);
            List<string> over = new List<string>();
            foreach (string id in mods.WornBy(model)) if (!string.Equals(id, wearable, StringComparison.OrdinalIgnoreCase)) over.Add("=" + mods.SkinHome(id));
            Bitmap strip = body == null ? null : WearStrip(Path.Combine(body, stand.Substring(SpriteLead.Length)));
            if (strip == null)
                using (Stream image = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(Mods.StandArt(stand, LegacyArt)))
                    if (image != null) using (Bitmap read = new Bitmap(image)) strip = new Bitmap(read);
            if (strip == null || strip.Width < cell) { if (strip != null) strip.Dispose(); return null; }
            Bitmap dressed = Wear.On(strip, stand, body, over.ToArray(), cell);
            if (wearable != null) dressed = Wear.OverHer(dressed, stand, body, mods.SkinHome(wearable), cell);
            using (Bitmap worn = dressed)
            {
                Bitmap first = new Bitmap(cell, worn.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics paint = Graphics.FromImage(first)) paint.DrawImage(worn, new Rectangle(0, 0, cell, worn.Height), new Rectangle(0, 0, cell, worn.Height), GraphicsUnit.Pixel);
                return first;
            }
        }

        private static Bitmap WearStrip(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                using (Bitmap read = new Bitmap(bytes))
                    return new Bitmap(read);
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}

#if CHECKS
namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Custom colours' Wearables part: a wearable on her listed under WEARING with its slot and pictured on her; Take it off
        // and Put it on; another model's outfit kept apart; Colours and Wearables opening in one place.
        private void SmokeWearablesTab(List<string> checks, string output)
        {
            if (mainframe == null) { checks.Add("LIMIT the Wearables tab: no Mainframe here"); return; }
            string root = Path.Combine(output, "wear-tab");
            Directory.CreateDirectory(root);
            string file = Path.Combine(root, "check-tail" + Mods.WearExtension);
            using (Bitmap tail = new Bitmap(12, 30, PixelFormat.Format32bppArgb))
            using (MemoryStream png = new MemoryStream())
            {
                using (Graphics g = Graphics.FromImage(tail)) g.Clear(Color.FromArgb(255, 0, 255));
                tail.Save(png, ImageFormat.Png);
                if (File.Exists(file)) File.Delete(file);
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
                {
                    Action<string, byte[]> put = delegate(string name, byte[] bytes) { using (Stream into = zip.CreateEntry(name).Open()) into.Write(bytes, 0, bytes.Length); };
                    put("skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"check-tail\",\"name\":\"Check tail\"}"));
                    put(Wear.ListFile, Encoding.UTF8.GetBytes("{\"format\":1,\"items\":[{\"slot\":\"tail\",\"name\":\"Wolf tail\",\"parts\":[{\"picture\":\"wear-tail.png\",\"anchor\":\"tail\",\"layer\":\"behind\",\"pivot\":[6,0],\"scale\":1}]}]}"));
                    put("wear-tail.png", png.ToArray());
                }
            }
            List<string> wrong = new List<string>();
            Mod pack = null;
            string model = ModList.ModelNow(), modelName = model == Mods.OwnModel ? "Capri" : model;
            try
            {
                pack = ModList.Import(file, null);
                if (pack == null || !pack.On) throw new Exception("The check's wearable wasn't put on: " + (pack == null ? "not taken" : "off"));
                mainframe.OpenColours();
                mainframe.ShowColourPartFromShown(true);
                System.Windows.Forms.Application.DoEvents();
                string shown = mainframe.WearSheetShown ?? "nothing";
                if (shown.IndexOf("Wearing, ", StringComparison.Ordinal) < 0 || shown.IndexOf("| Wolf tail tail (selected) |", StringComparison.Ordinal) < 0 || !shown.EndsWith("Wolf tail (" + modelName + ") | Take it off | pictured", StringComparison.Ordinal))
                    wrong.Add("the tab with it on: " + shown);
                if (mainframe.ColourPartShown.StartsWith("Wearables at ", StringComparison.Ordinal) == false) wrong.Add("Wearables didn't take Colours' place: " + mainframe.ColourPartShown);
                // Its tail point is behind her on every frame; the preview still shows the piece.
                int seen = mainframe.WearPictureCount(Color.FromArgb(255, 0, 255));
                if (seen < 50) wrong.Add("the piece didn't show in the preview: " + seen + " of its pixels");
                mainframe.PictureWearables(Path.Combine(output, "wearables-tab.png"));
                mainframe.PressWearTake();
                System.Windows.Forms.Application.DoEvents();
                mainframe.PressWearFold(Mainframe.WearOthersZone);
                string off = mainframe.WearSheetShown ?? "nothing";
                bool offHer = !pack.On && !ModList.WornBy(model).Contains(pack.File.Id);
                if (!offHer || off.IndexOf("| Wolf tail tail (selected) |", StringComparison.Ordinal) < 0 || !off.EndsWith("| Put it on | pictured", StringComparison.Ordinal) || off.IndexOf("Other wearables, 1, open", StringComparison.Ordinal) < 0)
                    wrong.Add("Take it off: " + off + " (on her " + pack.On + ")");
                mainframe.PressWearTake();
                System.Windows.Forms.Application.DoEvents();
                if (!pack.On || (mainframe.WearSheetShown ?? "").IndexOf("Take it off", StringComparison.Ordinal) < 0) wrong.Add("Put it on: " + mainframe.WearSheetShown + " (on her " + pack.On + ")");
                // Another model's outfit: kept in its own line, her wearing left as it is.
                ModList.SetWorn("check-model", pack.File.Id, true);
                bool kept = ModList.WornBy("check-model").Contains(pack.File.Id) && pack.On;
                ModList.SetWorn("check-model", pack.File.Id, false);
                if (!kept || ModList.WornBy("check-model").Count != 0 || !pack.On) wrong.Add("another model's outfit wasn't kept apart");
                string at = mainframe.ColourPartShown;
                mainframe.ShowColourPartFromShown(false);
                System.Windows.Forms.Application.DoEvents();
                string back = mainframe.ColourPartShown;
                if (!back.StartsWith("Colours at ", StringComparison.Ordinal) || back.Substring("Colours at ".Length) != at.Substring("Wearables at ".Length)) wrong.Add("Colours didn't open in Wearables' place: " + at + ", then " + back);
            }
            finally
            {
                mainframe.CloseColours();
                if (pack != null) ModList.Remove(pack);
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
            if (wrong.Count > 0) throw new Exception("The Wearables tab went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the Wearables tab: a wearable on her is listed under WEARING with its slot, picked, with her wearing it and Take it off, the piece shown over her though its point is behind her (wearables-tab.png); Take it off takes it off her and lists it under OTHER WEARABLES with Put it on, which puts it back; another model's outfit is kept apart from hers; Colours and Wearables open each other in one place");
        }

        // The composer on pictures made here: a pinned piece follows its anchor across frames, a behind piece goes under her,
        // a front one over her, a swapping one changes sides on the flipped strip; and a skin folder's files are read and worn.
        private void SmokeWearables(List<string> checks, string output)
        {
            Func<int, int, Color, Bitmap> solid = delegate(int w, int h, Color colour)
            {
                Bitmap made = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (Graphics paper = Graphics.FromImage(made)) paper.Clear(colour);
                return made;
            };
            using (Bitmap body = new Bitmap(120, 40, PixelFormat.Format32bppArgb))
            {
                using (Graphics paper = Graphics.FromImage(body)) for (int cell = 0; cell < 3; cell++) paper.FillRectangle(Brushes.Red, cell * 40 + 15, 15, 10, 10);
                WearPoint[] points =
                {
                    new WearPoint { Name = "pin", At = new[] { new float[] { 10, 20 }, new float[] { 20, 20 }, new float[] { 30, 20 } } },
                    new WearPoint { Name = "still", At = new[] { new float[] { 20, 20, 0, 1 } }, Behind = new[] { 1 } },
                    new WearPoint { Name = "side", At = new[] { new float[] { 17, 17 } } }
                };
                WearPart behind = new WearPart { Anchor = "pin", Layer = "behind", Pivot = new float[] { 3, 3 }, Picture = "blue" };
                WearPart front = new WearPart { Anchor = "still", Layer = "front", Pivot = new float[] { 2, 2 }, Picture = "green" };
                WearPart side = new WearPart { Anchor = "side", Layer = "behind", Swap = true, Pivot = new float[] { 1, 1 }, Picture = "yellow" };
                List<WearPart> parts = new List<WearPart> { behind, front, side };
                Func<WearPart, Bitmap> load = part => solid(part == behind ? 6 : part == front ? 4 : 2, part == behind ? 6 : part == front ? 4 : 2, part == behind ? Color.Blue : part == front ? Color.Lime : Color.Yellow);
                Func<Color, Color, bool> same = (a, b) => a.A > 200 && Math.Abs(a.R - b.R) < 40 && Math.Abs(a.G - b.G) < 40 && Math.Abs(a.B - b.B) < 40;
                using (Bitmap made = Wear.Compose(body, 40, false, points, parts, load))
                using (Bitmap turned = Wear.Compose(body, 40, true, points, parts, load))
                {
                    made.Save(Path.Combine(output, "wear-composed.png"), ImageFormat.Png);
                    if (!same(made.GetPixel(10, 20), Color.Blue) || !same(made.GetPixel(40 + 20 - 5, 20), Color.Red) || !same(made.GetPixel(80 + 30, 20), Color.Blue))
                        throw new Exception("A pinned piece didn't follow its anchor across the frames.");
                    if (made.GetPixel(30, 20).A != 0) throw new Exception("A pinned piece was drawn where its anchor wasn't in that frame.");
                    if (!same(made.GetPixel(40 + 17, 17), Color.Red) || !same(made.GetPixel(40 + 22, 22), Color.Red)) throw new Exception("A piece behind her was drawn over her.");
                    for (int cell = 0; cell < 3; cell += 2) if (!same(made.GetPixel(cell * 40 + 20, 20), Color.Lime)) throw new Exception("A piece in front of her was drawn under her (frame " + cell + ").");
                    if (!same(made.GetPixel(40 + 20, 20), Color.Red) || !same(turned.GetPixel(40 + 20, 20), Color.Red)) throw new Exception("A piece on a point behind her in that frame was drawn over her.");
                    if (!same(made.GetPixel(17, 17), Color.Red) || !same(turned.GetPixel(17, 17), Color.Yellow)) throw new Exception("A swapping piece didn't change sides when she faces the other way.");
                }
                checks.Add("PASS wearables: a pinned piece follows its anchor, behind goes under her, front over, a swapping one changes sides facing the other way, and a front one goes under her on the frames its point is behind her");
                // From a skin folder: anchors.json, wear.json and a wear- picture, worn on her idle strip.
                string folder = Path.Combine(output, "wear-skin");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, Wear.AnchorsFile), "{\"format\":1,\"strips\":[{\"strip\":\"idle\",\"points\":[{\"name\":\"tail\",\"at\":[[10,20,0,1],[20,20,0,1],[30,20,0,1]]}]}]}", Encoding.UTF8);
                File.WriteAllText(Path.Combine(folder, Wear.ListFile), "{\"format\":1,\"items\":[{\"slot\":\"tail\",\"name\":\"Test tail\",\"parts\":[{\"picture\":\"wear-tail.png\",\"anchor\":\"tail\",\"layer\":\"behind\",\"pivot\":[3,3]}]}]}", Encoding.UTF8);
                using (Bitmap tail = solid(6, 6, Color.Blue)) tail.Save(Path.Combine(folder, "wear-tail.png"), ImageFormat.Png);
                Bitmap copy = new Bitmap(body);
                using (Bitmap worn = Wear.On(copy, "Capri.Sprite.idle.png", folder, new string[0], 40))
                {
                    if (worn == copy || !same(worn.GetPixel(10, 20), Color.Blue) || !same(worn.GetPixel(80 + 30, 20), Color.Blue)) throw new Exception("A skin's wear.json and anchors.json weren't worn on her strip.");
                }
                // A _flipped strip takes its own entry when there is one, the plain strip's otherwise.
                File.WriteAllText(Path.Combine(folder, Wear.AnchorsFile), "{\"format\":1,\"strips\":[{\"strip\":\"idle\",\"points\":[{\"name\":\"tail\",\"at\":[[10,20]]}]},{\"strip\":\"idle_flipped\",\"points\":[{\"name\":\"tail\",\"at\":[[30,20]]}]}]}", Encoding.UTF8);
                using (Bitmap left = Wear.On(new Bitmap(body), "Capri.Sprite.idle_flipped.png", folder, new string[0], 40))
                    if (!same(left.GetPixel(30, 20), Color.Blue) || left.GetPixel(10, 20).A != 0) throw new Exception("A _flipped strip didn't take its own anchors.");
                using (Bitmap still = Wear.On(new Bitmap(body), "Capri.Sprite.perch_flipped.png", folder, new string[0], 40))
                    if (still.GetPixel(10, 20).A != 0) throw new Exception("A strip with no anchors of its own or its plain strip's was changed.");
                Bitmap other = new Bitmap(body);
                using (Bitmap plain = Wear.On(other, "Capri.Sprite.walk.png", folder, new string[0], 40))
                    if (plain != other) throw new Exception("A strip with no anchors was changed.");
                if (!Mods.WearAllowed("wear-tail.png") || !Mods.WearAllowed(Mods.HouseSheet) || !Mods.WearAllowed("anchors.json") || !Mods.WearAllowed("wear.json") || Mods.WearAllowed("wear-../x.png") || Mods.WearAllowed("wear-Tail.png") || Mods.WearAllowed("notes.txt"))
                    throw new Exception("A skin's wearable file names aren't checked as they should be.");
                checks.Add("PASS wearables: a skin's anchors.json and wear.json are read and worn on the strip they name, others left alone; only their own file names pass");
                // Her own art carries anchors of its own, so a wearable fits her with no model pack on.
                WearAnchors own = Wear.AnchorsIn(null);
                WearStrip idle = own == null || own.Strips == null ? null : System.Array.Find(own.Strips, each => each != null && each.Strip == "idle");
                if (idle == null || idle.Points == null || !System.Array.Exists(idle.Points, p => p != null && p.Name == "tail" && p.At != null && p.At.Length == 60))
                    throw new Exception("Her own art has no anchors carried in her build: " + (own == null ? "none" : own.Strips.Length + " strips"));
                checks.Add("PASS wearables: her own art's anchors are carried in her build, her idle's tail point on all 60 frames");
            }
        }
    }
}
#endif
