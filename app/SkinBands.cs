using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Her head and shoulder bands for the skin she wears: her own art's measured by hand; a skin's from "chin" and
    // "shoulders" in skin.json, or measured from its standing art, the neck being the first narrow row under the head.
    internal sealed partial class Companion
    {
        private PointF[] drawnCorners;

        // Project a touch onto the frame that was painted. Its corners include the turn and mirror.
        // Packs can supply the two visible ends of each cell, measured when the art was exported.
        private string ImageBand(Point screen)
        {
            if (drawnClip == null || drawnArt == null || drawnCorners == null || drawnCell < 0 ||
                drawnVeil || closeZoom > 1f || Pulsing || docked || drawnClip == dance || drawnClip == perchDance) return null;
            string key = drawnClip.Title;
            if (drawnClip == idle && idle.Old) key = "idle_legacy";
            PackBands bands = PackBandsFor(key);
            if (bands == null || bands.Edges == null || bands.Edges.Length != drawnClip.Count * 2 || drawnCell >= drawnClip.Count) return null;
            int span = bands.Head == null ? drawnArt.Height : drawnArt.Width / drawnClip.Count;
            float share;
            if (!bands.Project(PointToClient(screen), drawnCorners, span, drawnCell, out share)) return null;
            return Band(share, bands);
        }

        private string bandsFor = "";
        private float skinChin = ChinAt, skinShoulders = ShouldersAt;
        // How far under her chin her shoulders end, as on her own art.
        private const float ShoulderDrop = 0.06f;
        private const float NeckUnderChin = 0.02f;

        private string SkinBand(float share)
        {
            string skin = SkinFolder ?? "";
            if (skin != bandsFor)
            {
                bandsFor = skin;
                float chin, shoulders;
                if (skin.Length == 0 || !SkinBands(skin, out chin, out shoulders)) { chin = ChinAt; shoulders = ShouldersAt; }
                skinChin = chin;
                skinShoulders = shoulders;
            }
            PackBands own = PackBandsFor((clip ?? idle).Title) ?? PackBandsFor("stand");
            return own != null ? Band(share, own) : Band(share, skinChin, skinShoulders);
        }

        // A model pack's own bands for a pose ("stand", "sit", "lie"), read from its skin.json once per pack; null for
        // hers or a pack without them, so her own proportions stay.
        private string packBandsFor;
        private Dictionary<string, PackBands> packBands = new Dictionary<string, PackBands>();

        private PackBands PackBandsFor(string pose)
        {
            string skin = SkinFolder ?? "";
            if (skin != packBandsFor)
            {
                packBandsFor = skin;
                packBands = skin.Length == 0 ? new Dictionary<string, PackBands>() : ReadPackBands(Path.Combine(skin, "skin.json"));
            }
            PackBands one;
            return pose != null && packBands.TryGetValue(pose, out one) ? one : null;
        }

        // "bands": {chin, shoulders, chest, middle, lower, legs} for standing, or one per pose ("stand", "sit", "lie") or per
        // animation by its strip's name ("laydown", "perch", "dance"), the animation's own used before its pose's.
        internal static Dictionary<string, PackBands> ReadPackBands(string file)
        {
            Dictionary<string, PackBands> made = new Dictionary<string, PackBands>();
            try
            {
                if (!File.Exists(file)) return made;
                string text = File.ReadAllText(file);
                string bands = ObjectAfter(text, "bands");
                if (bands == null) return made;
                bool posed = false;
                foreach (Match key in Regex.Matches(bands, "\"([a-z_]+)\"\\s*:\\s*\\{"))
                {
                    string pose = key.Groups[1].Value;
                    string one = ObjectAfter(bands, pose);
                    if (one == null) continue;
                    posed = true;
                    PackBands read = PackBands.Parse(one);
                    if (read != null) made[pose] = read;
                }
                if (!posed) { PackBands flat = PackBands.Parse(bands); if (flat != null) made["stand"] = flat; }
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            return made;
        }

        // The {...} after "name": in text, braces matched; null when there is none.
        private static string ObjectAfter(string text, string name)
        {
            Match key = Regex.Match(text, "\"" + Regex.Escape(name) + "\"\\s*:\\s*\\{");
            if (!key.Success) return null;
            int start = key.Index + key.Length - 1, depth = 0;
            for (int i = start; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}' && --depth == 0) return text.Substring(start, i - start + 1);
            }
            return null;
        }

        // A skin's bands: declared in its skin.json, else measured from its idle strip. False leaves hers.
        internal static bool SkinBands(string folder, out float chin, out float shoulders)
        {
            chin = ChinAt;
            shoulders = ShouldersAt;
            try
            {
                string details = Path.Combine(folder, "skin.json");
                if (File.Exists(details))
                {
                    string text = File.ReadAllText(details);
                    Match said = Regex.Match(text, "\"chin\"\\s*:\\s*([0-9.]+)"), down = Regex.Match(text, "\"shoulders\"\\s*:\\s*([0-9.]+)");
                    float declared, lower;
                    if (said.Success && float.TryParse(said.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out declared) && declared > 0.05f && declared < 0.6f)
                    {
                        chin = declared;
                        shoulders = down.Success && float.TryParse(down.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out lower) && lower > declared && lower < 0.7f ? lower : declared + ShoulderDrop;
                        return true;
                    }
                }
                string idle = Path.Combine(folder, "idle.png");
                if (!File.Exists(idle)) return false;
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(idle)))
                using (Bitmap art = new Bitmap(bytes))
                {
                    float neck = Chin(Widths(art));
                    if (neck < 0) return false;
                    chin = neck;
                    shoulders = neck + ShoulderDrop;
                    return true;
                }
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); return false; }
        }

        // How much is drawn on each row of a strip, every frame together, as shares of her drawn height (the rows above
        // ArtTop are the empty top of her cell, the same way Zone counts).
        private static int[] Widths(Bitmap art)
        {
            int[] widths = new int[art.Height];
            Rectangle all = new Rectangle(0, 0, art.Width, art.Height);
            BitmapData data = art.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[art.Width * 4];
                for (int y = 0; y < art.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    int drawn = 0;
                    for (int x = 3; x < row.Length; x += 4) if (row[x] >= 128) drawn++;
                    widths[y] = drawn;
                }
            }
            finally { art.UnlockBits(data); }
            return widths;
        }

        // Her chin, as a share of her drawn height: under the widest row of her head, the first row narrower than 85% of
        // it that is narrower than the rows just under it is the foot of her neck. -1 when there is none between 0.12 and
        // 0.45.
        internal static float Chin(int[] widths)
        {
            int tall = widths.Length;
            if (tall < 40) return -1;
            Func<int, float> share = delegate(int y) { return (y - tall * ArtTop) / (tall * (1 - ArtTop)); };
            int widest = 0, step = Math.Max(1, tall / 96);
            for (int y = 0; y < tall; y++)
            {
                float at = share(y);
                if (at < 0.05f) continue;
                if (at > 0.45f) break;
                widest = Math.Max(widest, widths[y]);
                if (at < 0.12f || widths[y] >= widest * 0.85f) continue;
                bool narrowest = true;
                for (int look = y + 1; look <= Math.Min(tall - 1, y + step * 2); look++) if (widths[look] < widths[y]) { narrowest = false; break; }
                if (!narrowest) continue;
                // That row is the foot of her neck, a little under her chin on every art measured (hers 0.32 for a chin at
                // 0.30, Talia's 0.22 for 0.20).
                return (float)Math.Round(at - NeckUnderChin, 3);
            }
            return -1;
        }

        // A skin's bands on her own art, Talia's and the northern lights, read only from where they are kept.
#if CHECKS
        private void SmokeSkinBands(List<string> checks)
        {
            float chin, shoulders;
            string own = Path.Combine(Path.GetTempPath(), "capri-bands-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(own);
            try
            {
                using (Stream strip = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Sprite.idle.png"))
                using (FileStream file = File.Create(Path.Combine(own, "idle.png"))) strip.CopyTo(file);
                if (!SkinBands(own, out chin, out shoulders) || Math.Abs(chin - ChinAt) > 0.02f) throw new Exception("Her own art measured as a skin put her chin at " + chin + ", not about " + ChinAt + ".");
                File.WriteAllText(Path.Combine(own, "skin.json"), "{\"format\":1,\"id\":\"bands\",\"name\":\"bands\",\"chin\":0.22,\"shoulders\":0.27}");
                if (!SkinBands(own, out chin, out shoulders) || chin != 0.22f || shoulders != 0.27f) throw new Exception("A skin's declared bands weren't used: " + chin + " " + shoulders);
            }
            finally { try { Directory.Delete(own, true); } catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); } }
            if (Band(0.25f, 0.22f, 0.27f) != Touch.Shoulders || Band(0.21f, 0.22f, 0.27f) != Touch.Head || Band(0.25f, ChinAt, ShouldersAt) != Touch.Head)
                throw new Exception("The bands didn't follow the skin's chin and shoulders.");
            checks.Add("PASS a skin's head and shoulder bands come from its skin.json or are measured from its idle art, her own art measuring at her chin; a pat under a high-headed skin's chin is her shoulders there and her head on hers");
        }
#endif
    }

    // A model pack's touch bands: where each ends, as a share of her drawn height, each below the one before.
#if CHECKS
    internal sealed partial class Companion
    {
        // A model pack's own bands: its chest, legs and feet where its art has them standing, sitting and lying; a pack
        // without them keeps hers.
        private void SmokePackBands(List<string> checks, string output)
        {
            string with = Path.Combine(output, "pack-bands"), without = Path.Combine(output, "pack-no-bands");
            Directory.CreateDirectory(with); Directory.CreateDirectory(without);
            File.WriteAllText(Path.Combine(with, "skin.json"), "{\"format\":1,\"id\":\"bands-test\",\"bands\":{\"stand\":{\"chin\":0.2,\"shoulders\":0.25,\"chest\":0.35,\"middle\":0.45,\"lower\":0.5,\"legs\":0.9},"
                + "\"sit\":{\"chin\":0.3,\"shoulders\":0.36,\"chest\":0.5,\"middle\":0.62,\"lower\":0.7,\"legs\":0.8},\"lie\":{\"chin\":0.15,\"shoulders\":0.2,\"chest\":0.3,\"middle\":0.4,\"lower\":0.5,\"legs\":0.92},"
                + "\"laydown\":{\"head\":\"left\",\"chin\":0.1,\"shoulders\":0.15,\"chest\":0.25,\"middle\":0.35,\"lower\":0.45,\"legs\":0.85}}}");
            File.WriteAllText(Path.Combine(without, "skin.json"), "{\"format\":1,\"id\":\"no-bands-test\"}");
            string skinWas = SkinFolder;
            try
            {
                SkinFolder = with;
                if (SkinBand(0.47f) != Touch.Unnamed && SkinBand(0.47f) != Touch.Lower) throw new Exception("A pack's own standing bands weren't used: 0.47 was " + SkinBand(0.47f));
                if (SkinBand(0.6f) != Touch.Legs || SkinBand(0.95f) != Touch.Feet || SkinBand(0.4f) != Touch.Middle) throw new Exception("A pack's standing legs, feet or middle aren't where its bands put them: " + SkinBand(0.6f) + ", " + SkinBand(0.95f) + ", " + SkinBand(0.4f));
                PackBands sit = PackBandsFor("sit"), lie = PackBandsFor("lie");
                if (sit == null || lie == null || Band(0.75f, sit) != Touch.Legs || Band(0.85f, sit) != Touch.Feet || Band(0.55f, sit) != Touch.Middle) throw new Exception("A pack's sitting bands weren't read or used.");
                if (Band(0.6f, lie) != Touch.Legs || Band(0.95f, lie) != Touch.Feet) throw new Exception("A pack's lying bands weren't read or used.");
                PackBands laid = PackBandsFor("laydown");
                if (laid == null || laid.Head != "left" || lie.Head != null || Band(0.12f, laid) != Touch.Shoulders) throw new Exception("An animation's own bands or its head end weren't read.");
                SkinFolder = without;
                foreach (float share in new[] { 0.1f, 0.32f, 0.4f, 0.6f, 0.8f, 0.95f })
                    if (SkinBand(share) != Band(share, ChinAt, ShouldersAt)) throw new Exception("A pack without bands didn't keep her own at " + share);
                if (PackBandsFor("sit") != null || PackBandsFor("lie") != null) throw new Exception("A pack without bands had some.");
                File.WriteAllText(Path.Combine(with, "skin.json"), "{\"bands\":{\"chin\":0.4,\"shoulders\":0.3,\"chest\":0.5,\"middle\":0.6,\"lower\":0.7,\"legs\":0.8}}");
                if (ReadPackBands(Path.Combine(with, "skin.json")).Count != 0) throw new Exception("Bands out of order were taken.");
                PackBands pictured = PackBands.Parse("{\"head\":\"left\",\"chin\":0.2,\"shoulders\":0.3,\"chest\":0.4,\"middle\":0.5,\"lower\":0.6,\"legs\":0.9,\"edges\":[4,95,20,80]}");
                PointF[] mirror = { new PointF(200, 0), new PointF(0, 0), new PointF(200, 200) };
                float fraction;
                if (pictured == null || pictured.Edges == null || !pictured.Project(new Point(157, 10), mirror, 100, 1, out fraction) ||
                    Band(fraction, pictured) != Touch.Head || !pictured.Project(new Point(41, 10), mirror, 100, 1, out fraction) ||
                    Band(fraction, pictured) != Touch.Feet || pictured.Project(new Point(41, 10), mirror, 70, 1, out fraction))
                    throw new Exception("Her mirrored frame lost its measured head or feet.");
            }
            finally { SkinFolder = skinWas; }
            checks.Add("PASS a model pack's own touch bands: its chest, middle, legs and feet where its skin.json puts them, standing, sitting and lying, an animation's own before its pose's, a lying head end as the pack says; a pack without them keeps hers; bands out of order are refused");
        }
    }
#endif

    internal sealed class PackBands
    {
        internal float Chin, Shoulders, Chest, Middle, Lower, Legs;
        // Lying: which end of the art her head is at, "left" or "right", as drawn facing right; null to find it.
        internal string Head;
        internal int[] Edges;
        internal float GripY;

        internal bool Project(Point at, PointF[] corners, int span, int cell, out float share)
        {
            share = 0;
            int start = Edges[2 * cell], end = Edges[2 * cell + 1];
            if (start < 0 || end >= span || end <= start) return false;
            PointF a = corners[0], b = corners[Head == null ? 2 : 1];
            float x = b.X - a.X, y = b.Y - a.Y, length = x * x + y * y;
            if (length < 1) return false;
            float p = ((at.X - a.X) * x + (at.Y - a.Y) * y) * span / length - 0.5f;
            share = (p - start) / (end - start);
            if (Head == "right") share = 1 - share;
            return true;
        }

        private static int[] ReadEdges(string text)
        {
            Match values = Regex.Match(text, @"""edges""\s*:\s*\[([0-9,\s]+)\]");
            if (!values.Success) return null;
            string[] parts = values.Groups[1].Value.Split(',');
            if (parts.Length > 480 || parts.Length % 2 != 0) return null;
            int[] result = new int[parts.Length];
            for (int i = 0; i < result.Length; i++)
                if (!int.TryParse(parts[i], out result[i])) return null;
            return result;
        }

        internal static PackBands Parse(string text)
        {
            float[] got = new float[6];
            string[] names = { "chin", "shoulders", "chest", "middle", "lower", "legs" };
            for (int i = 0; i < names.Length; i++)
            {
                Match one = Regex.Match(text, "\"" + names[i] + "\"\\s*:\\s*([0-9.]+)");
                if (!one.Success || !float.TryParse(one.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out got[i])) return null;
                if (got[i] <= 0 || got[i] >= 1 || (i > 0 && got[i] <= got[i - 1])) return null;
            }
            Match head = Regex.Match(text, "\"head\"\\s*:\\s*\"(left|right)\"");
            float grip;
            Match hand = Regex.Match(text, @"""gripY""\s*:\s*([0-9.]+)\s*[,}]");
            if (!float.TryParse(hand.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out grip) || grip <= 0 || grip >= 1) grip = 0;
            return new PackBands { GripY = grip, Edges = ReadEdges(text), Chin = got[0], Shoulders = got[1], Chest = got[2], Middle = got[3], Lower = got[4], Legs = got[5], Head = head.Success ? head.Groups[1].Value : null };
        }
    }
}
